using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace AbyssGame
{
    [Serializable]
    public class NetHeroSnap
    {
        public int slot;
        public float x, y, z, yaw, spd;
        public float hp, maxHp, shield, mana;
        public int flags; // bit0=dead, bit1=downed, bit2=walking, bit3=sprinting, bit4=bearForm
    }

    [Serializable]
    public class NetMonsterSpawn
    {
        public int netId;
        public string enemyId;
        public float x, z;
        public bool elite, miniBoss, isBoss;
        public float maxHp;
    }

    [Serializable]
    public class NetMonsterSnap
    {
        public int id;
        public float x, y, z, yaw;
        public float hp, maxHp;
        public int phase;
        public int flags; // bit0=dead, bit1=staggered
    }

    [Serializable]
    public class LobbyNetMsg
    {
        // Control & Lobby ops:
        // "relay_host", "relay_hosted", "relay_join", "relay_joined", "relay_error", "relay_host_left", "peer_left"
        // "join", "slot_assign", "slot", "sync", "start"
        // Dungeon Co-op ops:
        // "hero_state", "hero_act", "world_snap", "room_activate", "room_clear", "puzzle_pillar",
        // "monster_kill", "telegraph_fx", "run_end"
        public string op;
        public string code;
        public string version;
        public string reason;
        public int peerId;
        public int targetPeerId = -1;

        public int slot;
        public string name;
        public int classId;
        public int buildId;
        public int level = 1;
        public bool ready;
        public int floor = 1;
        public int seed = 0;
        public PartySlotInfo[] party;

        // Action / Combat / World payloads
        public float px, py, pz, yaw, spd;
        public float hp, maxHp, shield, mana;
        public int flags;
        public int actKind;   // 1=Basic, 2=Heavy, 3=Dodge, 4=Jump, 5=Skill, 6=Potion, 7=MonsterAttack
        public int skillSlot = -1;
        public float ax, ay, az; // aim point
        public float dx, dz;     // aim dir

        public int roomIdx = -1;
        public int pillarIdx = -1;
        public int netId = -1;
        public float radius;
        public float delay;
        public float cr, cg, cb;
        public int exp;
        public int gold;
        public int dropCount;
        public int minRarity;
        public bool isBoss;
        public bool victory;

        // 1v1 & 2v2 PvP Duel Arena fields
        public bool pvpMode;
        public int pvpTeamSize = 1;
        public int pvpBestOf = 3;
        public bool pvpBalanced = true;
        public int pvpPhase;
        public int pvpRound;
        public int pvpScore0;
        public int pvpScore1;
        public float pvpTimer;
        public int pvpWinnerSlot = -1;

        public NetHeroSnap[] heroSnaps;
        public NetMonsterSpawn[] spawns;
        public NetMonsterSnap[] monsterSnaps;
    }

    /// <summary>
    /// Dual-Transport Co-op Room Bridge supporting:
    /// 1) Online Internet Co-op via 6-character Room Code through WebSocket Relay (ws:// or wss://)
    /// 2) Direct TCP LAN Co-op (port 7777) for same-Wi-Fi play without external server
    /// 3) Seamless offline Single-Player + AI Hunter Party fallback.
    /// </summary>
    public class LanRoomBridge : MonoBehaviour
    {
        public const string RelayUrlPrefKey = "Abyssal_OnlineRelayUrl";
        private const string RelayUrlVerPrefKey = "Abyssal_OnlineRelayUrlVer";
        private const int CurrentRelayDefaultVer = 1;
        public const string DefaultRelayUrl = "ws://toeic-trainer-api.koreacentral.cloudapp.azure.com:8787";

        private static LanRoomBridge _inst;
        public static LanRoomBridge LiveInstance => _inst;
        public static LanRoomBridge I
        {
            get
            {
                if (_inst == null)
                {
                    _inst = FindObjectOfType<LanRoomBridge>();
                    if (_inst == null)
                    {
                        var go = new GameObject("[LanRoomBridge]");
                        DontDestroyOnLoad(go);
                        _inst = go.AddComponent<LanRoomBridge>();
                    }
                }
                return _inst;
            }
        }

        public bool IsHosting { get; private set; }
        public bool IsConnectedClient { get; private set; }
        public bool IsOnlineRelay { get; private set; }
        public bool IsConnectingOnline { get; private set; }
        public static bool IsLanActive => _inst != null && (_inst.IsHosting || _inst.IsConnectedClient);
        public static bool IsAuthoritativeHost => _inst == null || !_inst.IsConnectedClient;
        public static bool IsRemoteClient => _inst != null && _inst.IsConnectedClient;

        public int LocalSlotIndex { get; private set; } = 0;
        public int LocalPeerId { get; private set; } = 0;
        public string OnlineRoomCode { get; private set; } = "";
        public int DungeonSeed { get; private set; } = 0;
        public string StatusText = "Chế độ: Tổ đội Local + AI Hunter (Sẵn sàng)";

        public event Action OnStatusChanged;
        public event Action<string> OnRoomNotice;
        public event Action<string, string> OnVersionMismatch;
        public event Action<LobbyNetMsg, string> OnCoopMessage;

        private void EmitRoomNotice(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            OnRoomNotice?.Invoke(message);
        }

        // Direct TCP LAN state
        private TcpListener _listener;
        private readonly Dictionary<int, TcpClient> _lanClients = new Dictionary<int, TcpClient>();
        private int _nextLanPeerId = 1;
        private TcpClient _lanClientConn;
        private StreamWriter _lanClientWriter;

        // Online WebSocket Relay state
        private OnlineRelayClient _relay;

        // Shared peer->slot mapping on Host (slots 1..3)
        private readonly Dictionary<int, int> _peerToSlot = new Dictionary<int, int>();
        private readonly ConcurrentQueue<string> _inbox = new ConcurrentQueue<string>();
        private volatile bool _running;

        public string RelayUrl
        {
            get
            {
                string saved = PlayerPrefs.GetString(RelayUrlPrefKey, DefaultRelayUrl);
                if (PlayerPrefs.GetInt(RelayUrlVerPrefKey, 0) < CurrentRelayDefaultVer)
                {
                    if (string.IsNullOrWhiteSpace(saved) ||
                        saved.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        saved.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        saved.IndexOf("192.168.", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        saved = DefaultRelayUrl;
                        PlayerPrefs.SetString(RelayUrlPrefKey, saved);
                    }
                    PlayerPrefs.SetInt(RelayUrlVerPrefKey, CurrentRelayDefaultVer);
                    PlayerPrefs.Save();
                }
                return string.IsNullOrWhiteSpace(saved) ? DefaultRelayUrl : saved;
            }
            set
            {
                string norm = OnlineRelayClient.NormalizeWsUrl(value);
                PlayerPrefs.SetString(RelayUrlPrefKey, norm);
                PlayerPrefs.SetInt(RelayUrlVerPrefKey, CurrentRelayDefaultVer);
                PlayerPrefs.Save();
            }
        }

        public int ConnectedHumanCount
        {
            get
            {
                int n = 0;
                if (GameSession.I != null && GameSession.I.Party != null)
                {
                    for (int i = 0; i < GameSession.I.Party.Length; i++)
                        if (GameSession.I.Party[i] != null && GameSession.I.Party[i].active && GameSession.I.Party[i].isHuman)
                            n++;
                }
                return Mathf.Max(1, n);
            }
        }

        private void Awake()
        {
            if (_inst != null && _inst != this) { Destroy(gameObject); return; }
            _inst = this;
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
        }

        private void OnApplicationQuit() => StopNetwork();
        private void OnDestroy() { if (_inst == this) StopNetwork(); }

        private void SetStatus(string s)
        {
            StatusText = s;
            OnStatusChanged?.Invoke();
        }

        // =====================================================================
        // MODE 1: ONLINE INTERNET ROOM CODE (WEBSOCKET RELAY)
        // =====================================================================

        public void HostOnlineRoom(string relayUrl = null)
        {
            StopNetwork();
            if (!string.IsNullOrWhiteSpace(relayUrl)) RelayUrl = relayUrl;
            string targetUrl = RelayUrl;

            Application.runInBackground = true;
            IsOnlineRelay = true;
            IsConnectingOnline = true;
            LocalSlotIndex = 0;
            LocalPeerId = 0;
            _running = true;

            GameSession.I.EnsureDefaultParty();
            ResetHostSlotOwnership();
            SetStatus($"Đang kết nối máy chủ Online ({targetUrl})...");

            _relay = new OnlineRelayClient();
            string hostReq = JsonUtility.ToJson(new LobbyNetMsg
            {
                op = "relay_host",
                version = GameAutoUpdater.CurrentVersion,
                name = GameSession.I.Profile.heroName,
                classId = GameSession.I.Profile.selectedClass,
                buildId = GameSession.I.Profile.selectedBuild,
                level = GameSession.I.Profile.level,
                floor = GameSession.I.Profile.selectedFloor
            });

            _relay.ConnectAsync(
                targetUrl,
                hostReq,
                onOpened: null,
                onFailed: err => _inbox.Enqueue(JsonUtility.ToJson(new LobbyNetMsg { op = "relay_error", reason = "Không kết nối được Relay: " + err }))
            );
        }

        public void JoinOnlineRoom(string roomCode, string relayUrl = null)
        {
            string raw = (roomCode ?? "").Trim();
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
                if (char.IsDigit(raw[i])) sb.Append(raw[i]);
            string cleanCode = sb.Length > 0 ? sb.ToString() : raw.ToUpperInvariant();
            if (cleanCode.Length < 4)
            {
                SetStatus("Mã phòng không hợp lệ (cần mã 6 chữ số từ Chủ phòng).");
                return;
            }

            StopNetwork();
            if (!string.IsNullOrWhiteSpace(relayUrl)) RelayUrl = relayUrl;
            string targetUrl = RelayUrl;

            Application.runInBackground = true;
            IsOnlineRelay = true;
            IsConnectingOnline = true;
            OnlineRoomCode = cleanCode;
            _running = true;
            SetStatus($"Đang vào phòng Online [{cleanCode}]...");

            _relay = new OnlineRelayClient();
            string joinReq = JsonUtility.ToJson(new LobbyNetMsg
            {
                op = "relay_join",
                code = cleanCode,
                version = GameAutoUpdater.CurrentVersion,
                name = GameSession.I.Profile.heroName,
                classId = GameSession.I.Profile.selectedClass,
                buildId = GameSession.I.Profile.selectedBuild,
                level = GameSession.I.Profile.level,
                ready = true
            });

            _relay.ConnectAsync(
                targetUrl,
                joinReq,
                onOpened: null,
                onFailed: err => _inbox.Enqueue(JsonUtility.ToJson(new LobbyNetMsg { op = "relay_error", reason = "Không kết nối được Relay: " + err }))
            );
        }

        // =====================================================================
        // MODE 2: DIRECT TCP LAN FALLBACK (PORT 7777)
        // =====================================================================

        public bool StartHost(int port = 7777)
        {
            StopNetwork();
            try
            {
                Application.runInBackground = true;
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();
                _running = true;
                IsHosting = true;
                IsOnlineRelay = false;
                LocalSlotIndex = 0;
                LocalPeerId = 0;
                ResetHostSlotOwnership();
                SetStatus($"LAN Host đang mở cổng {port} (IP: {GetLocalIPv4()})");
                ThreadPool.QueueUserWorkItem(_ => AcceptLanLoop());
                return true;
            }
            catch (Exception e)
            {
                SetStatus("Không thể mở cổng LAN: " + e.Message);
                return false;
            }
        }

        public bool JoinHost(string hostIp, int port = 7777)
        {
            StopNetwork();
            try
            {
                Application.runInBackground = true;
                _lanClientConn = new TcpClient { NoDelay = true };
                var ar = _lanClientConn.BeginConnect(hostIp.Trim(), port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(2.5)))
                {
                    _lanClientConn.Close();
                    SetStatus($"Không tìm thấy phòng LAN tại {hostIp}:{port}");
                    return false;
                }
                _lanClientConn.EndConnect(ar);
                _running = true;
                IsConnectedClient = true;
                IsOnlineRelay = false;
                var stream = _lanClientConn.GetStream();
                _lanClientWriter = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                ThreadPool.QueueUserWorkItem(_ => ReadLanStreamLoop(stream, -1));

                SendToHost(new LobbyNetMsg
                {
                    op = "join",
                    version = GameAutoUpdater.CurrentVersion,
                    name = GameSession.I.Profile.heroName,
                    classId = GameSession.I.Profile.selectedClass,
                    buildId = GameSession.I.Profile.selectedBuild,
                    level = GameSession.I.Profile.level,
                    ready = true
                });
                SetStatus($"Đã kết nối LAN {hostIp}:{port}");
                return true;
            }
            catch (Exception e)
            {
                SetStatus("Lỗi kết nối LAN: " + e.Message);
                return false;
            }
        }

        public void StopNetwork()
        {
            _running = false;
            IsHosting = false;
            IsConnectedClient = false;
            IsOnlineRelay = false;
            IsConnectingOnline = false;
            LocalSlotIndex = 0;
            LocalPeerId = 0;
            OnlineRoomCode = "";
            _peerToSlot.Clear();

            if (_relay != null)
            {
                try { _relay.Dispose(); } catch { }
                _relay = null;
            }

            try { _listener?.Stop(); } catch { }
            _listener = null;
            lock (_lanClients)
            {
                foreach (var kv in _lanClients) { try { kv.Value.Close(); } catch { } }
                _lanClients.Clear();
            }
            try { _lanClientConn?.Close(); } catch { }
            _lanClientConn = null;
            _lanClientWriter = null;
            while (_inbox.TryDequeue(out _)) { }
            SetStatus("Chế độ: Tổ đội Local + AI Hunter");
        }

        private void ResetHostSlotOwnership()
        {
            _peerToSlot.Clear();
            GameSession.I.EnsureDefaultParty();
            for (int i = 0; i < 4; i++)
            {
                if (GameSession.I.Party[i] != null)
                {
                    GameSession.I.Party[i].isHuman = (i == 0);
                    if (i == 0)
                        GameSession.I.Party[i].playerName = GameSession.I.Profile.heroName;
                }
            }
        }

        private void AcceptLanLoop()
        {
            while (_running && _listener != null)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    client.NoDelay = true;
                    int peerId = Interlocked.Increment(ref _nextLanPeerId);
                    lock (_lanClients) _lanClients[peerId] = client;
                    var stream = client.GetStream();
                    ThreadPool.QueueUserWorkItem(_ => ReadLanStreamLoop(stream, peerId));
                }
                catch { break; }
            }
        }

        private void ReadLanStreamLoop(NetworkStream stream, int lanPeerId)
        {
            try
            {
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    while (_running)
                    {
                        string line = reader.ReadLine();
                        if (line == null) break;
                        if (lanPeerId > 0)
                        {
                            // Stamp peerId for LAN clients on Host
                            try
                            {
                                var m = JsonUtility.FromJson<LobbyNetMsg>(line);
                                if (m != null)
                                {
                                    m.peerId = lanPeerId;
                                    line = JsonUtility.ToJson(m);
                                }
                            }
                            catch { }
                        }
                        _inbox.Enqueue(line);
                    }
                }
            }
            catch { }
            finally
            {
                if (lanPeerId > 0)
                {
                    lock (_lanClients) _lanClients.Remove(lanPeerId);
                    _inbox.Enqueue(JsonUtility.ToJson(new LobbyNetMsg { op = "peer_left", peerId = lanPeerId }));
                }
            }
        }

        // =====================================================================
        // PUBLIC MESSAGING API (SHARED BY LOBBY + DUNGEON CO-OP SYNC)
        // =====================================================================

        public void BroadcastFromHost()
        {
            if (!IsHosting) return;
            var msg = new LobbyNetMsg
            {
                op = "sync",
                code = OnlineRoomCode,
                floor = GameSession.I.Profile.selectedFloor,
                pvpMode = GameSession.I.IsPvpDuelMode,
                pvpTeamSize = GameSession.I.PvpTeamSize,
                pvpBestOf = GameSession.I.PvpBestOf,
                pvpBalanced = GameSession.I.PvpBalancedStats,
                party = GameSession.I.Party
            };
            SendPacketFromHost(msg);
        }

        public void BroadcastStartDungeon()
        {
            if (!IsHosting) return;
            DungeonSeed = UnityEngine.Random.Range(1000, 999999);
            var msg = new LobbyNetMsg
            {
                op = "start",
                code = OnlineRoomCode,
                floor = GameSession.I.Profile.selectedFloor,
                seed = DungeonSeed,
                pvpMode = GameSession.I.IsPvpDuelMode,
                pvpTeamSize = GameSession.I.PvpTeamSize,
                pvpBestOf = GameSession.I.PvpBestOf,
                pvpBalanced = GameSession.I.PvpBalancedStats,
                party = GameSession.I.Party
            };
            SendPacketFromHost(msg);
        }

        public void NotifyClientSlotUpdate(bool ready)
        {
            if (!IsConnectedClient) return;
            SendToHost(new LobbyNetMsg
            {
                op = "slot",
                slot = LocalSlotIndex,
                name = GameSession.I.Profile.heroName,
                classId = GameSession.I.Profile.selectedClass,
                buildId = GameSession.I.Profile.selectedBuild,
                level = GameSession.I.Profile.level,
                ready = ready
            });
        }

        public void BroadcastHeroSkill(int slotIdx, int skillIndex)
        {
            if (!IsLanActive) return;
            var msg = new LobbyNetMsg
            {
                op = "hero_act",
                slot = slotIdx,
                actKind = 5,
                skillSlot = skillIndex
            };
            if (IsHosting) SendPacketFromHost(msg);
            else SendToHost(msg);
        }

        public void SendToHost(LobbyNetMsg m)
        {
            if (m == null) return;
            string json = JsonUtility.ToJson(m);
            if (IsOnlineRelay)
            {
                _relay?.EnqueueText(json);
            }
            else
            {
                try { _lanClientWriter?.WriteLine(json); } catch { }
            }
        }

        public void SendPacketFromHost(LobbyNetMsg m, int targetPeerId = -1)
        {
            if (!IsHosting || m == null) return;
            m.targetPeerId = targetPeerId;
            BroadcastRaw(JsonUtility.ToJson(m), targetPeerId);
        }

        public void BroadcastRaw(string json, int targetPeerId = -1)
        {
            if (!IsHosting || string.IsNullOrEmpty(json)) return;
            if (IsOnlineRelay)
            {
                _relay?.EnqueueText(json);
                return;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(json + "\n");
            lock (_lanClients)
            {
                var dead = new List<int>();
                foreach (var kv in _lanClients)
                {
                    if (targetPeerId > 0 && kv.Key != targetPeerId) continue;
                    try { kv.Value.GetStream().Write(bytes, 0, bytes.Length); }
                    catch { dead.Add(kv.Key); }
                }
                for (int i = 0; i < dead.Count; i++) _lanClients.Remove(dead[i]);
            }
        }

        public string GetCoopModeBanner()
        {
            bool isPvp = GameSession.I != null && GameSession.I.IsPvpDuelMode;
            bool is2v2 = GameSession.I != null && GameSession.I.IsPvp2v2;
            int maxP = isPvp ? (is2v2 ? 4 : 2) : 4;
            string modeTag = isPvp ? (is2v2 ? "ĐẤU ĐỘI 2v2" : "SOLO 1v1") : "CO-OP";
            if (IsHosting)
            {
                if (IsOnlineRelay && !string.IsNullOrEmpty(OnlineRoomCode))
                    return $"{modeTag} HOST • MÃ: {OnlineRoomCode} ({ConnectedHumanCount}/{maxP} Người)";
                return $"{modeTag} LAN HOST • IP {GetLocalIPv4()}:7777 ({ConnectedHumanCount}/{maxP} Người)";
            }
            if (IsConnectedClient)
            {
                string teamLabel = is2v2 ? (LocalSlotIndex < 2 ? "Đội Xanh" : "Đội Đỏ") : $"Đấu sĩ #{LocalSlotIndex + 1}";
                if (IsOnlineRelay && !string.IsNullOrEmpty(OnlineRoomCode))
                    return $"{modeTag} CLIENT • PHÒNG {OnlineRoomCode} ({teamLabel})";
                return $"{modeTag} LAN CLIENT (Slot #{LocalSlotIndex + 1})";
            }
            if (is2v2)
                return "ĐẤU ĐỘI 2v2 (ĐỘI XANH vs ĐỘI ĐỎ — BẤM [ĐỔI PHE] TRÊN THẺ ĐỂ CHUYỂN ĐỘI)";
            return isPvp
                ? "SOLO 1v1 (ĐẤU TẬP VỚI BOT AI — HOẶC TẠO PHÒNG ONLINE)"
                : $"SINGLE-PLAYER + AI PARTY ({GameSession.I.ActivePartyCount()} Hunters)";
        }

        // =====================================================================
        // MAIN-THREAD MESSAGE PUMP
        // =====================================================================

        private readonly List<(LobbyNetMsg msg, string raw)> _frameQueueScratch = new List<(LobbyNetMsg, string)>(64);
        private readonly Dictionary<int, int> _latestHeroStateIdx = new Dictionary<int, int>(4);

        private void Update()
        {
            if (_relay != null)
            {
                while (_relay.Inbox.TryDequeue(out string wsMsg))
                    _inbox.Enqueue(wsMsg);

                while (_relay.Errors.TryDequeue(out string err))
                {
                    IsConnectingOnline = false;
                    if (IsOnlineRelay)
                    {
                        IsHosting = false;
                        IsConnectedClient = false;
                        SetStatus("Mất kết nối Online: " + err);
                    }
                }
            }

            _frameQueueScratch.Clear();
            _latestHeroStateIdx.Clear();
            int latestWorldSnapIdx = -1;

            int pulled = 0;
            while (pulled < 160 && _inbox.TryDequeue(out string json))
            {
                pulled++;
                try
                {
                    var msg = JsonUtility.FromJson<LobbyNetMsg>(json);
                    if (msg == null || string.IsNullOrEmpty(msg.op)) continue;
                    int idx = _frameQueueScratch.Count;
                    _frameQueueScratch.Add((msg, json));
                    if (msg.op == "world_snap")
                        latestWorldSnapIdx = idx;
                    else if (msg.op == "hero_state")
                        _latestHeroStateIdx[msg.slot] = idx;
                }
                catch { }
            }

            // Coalesce stale movement snapshots within the same frame while delivering EVERY reliable event in order!
            for (int i = 0; i < _frameQueueScratch.Count; i++)
            {
                var item = _frameQueueScratch[i];
                if (item.msg.op == "world_snap" && i != latestWorldSnapIdx) continue;
                if (item.msg.op == "hero_state" && _latestHeroStateIdx.TryGetValue(item.msg.slot, out int newest) && i != newest) continue;
                HandleIncomingMessage(item.msg, item.raw);
            }
        }

        private void HandleIncomingMessage(LobbyNetMsg msg, string rawJson)
        {
            // 1. Relay Control Handshakes
            if (msg.op == "relay_hosted")
            {
                IsConnectingOnline = false;
                IsHosting = true;
                IsConnectedClient = false;
                LocalSlotIndex = 0;
                LocalPeerId = 0;
                OnlineRoomCode = msg.code ?? "";
                GameSession.I.RoomCode = OnlineRoomCode;
                GameSession.I.RoomCreated = true;
                SetStatus($"ONLINE HOST • Mã phòng: {OnlineRoomCode} (Gửi mã này cho bạn!)");
                GameSession.I.NotifyPartyChanged();
                return;
            }

            if (msg.op == "relay_joined")
            {
                IsConnectingOnline = false;
                IsHosting = false;
                IsConnectedClient = true;
                LocalPeerId = msg.peerId;
                OnlineRoomCode = msg.code ?? OnlineRoomCode;
                GameSession.I.RoomCode = OnlineRoomCode;
                SetStatus($"Đã vào phòng Online [{OnlineRoomCode}] • Đang đồng bộ tổ đội...");
                return;
            }

            if (msg.op == "relay_error")
            {
                IsConnectingOnline = false;
                IsHosting = false;
                IsConnectedClient = false;
                string errText = string.IsNullOrEmpty(msg.reason) ? "Không kết nối được" : msg.reason;
                SetStatus("Lỗi Online: " + errText);
                if (string.Equals(msg.code, "version_mismatch", StringComparison.OrdinalIgnoreCase))
                {
                    OnVersionMismatch?.Invoke(GameAutoUpdater.CurrentVersion, msg.version ?? "");
                }
                return;
            }

            if (msg.op == "relay_host_left")
            {
                StopNetwork();
                SetStatus("Chủ phòng đã thoát — đã chuyển về chế độ Local + AI.");
                return;
            }

            // 2. Host Lobby & Peer Management
            if (IsHosting)
            {
                if (msg.op == "join")
                {
                    if (!IsOnlineRelay && !string.IsNullOrEmpty(msg.version) &&
                        !string.Equals(msg.version.Trim(), GameAutoUpdater.CurrentVersion, StringComparison.OrdinalIgnoreCase))
                    {
                        SendPacketFromHost(new LobbyNetMsg
                        {
                            op = "relay_error",
                            code = "version_mismatch",
                            version = GameAutoUpdater.CurrentVersion,
                            reason = $"Phiên bản game không khớp (Bạn: v{msg.version} · Chủ phòng: v{GameAutoUpdater.CurrentVersion}). Vui lòng cập nhật bản mới!"
                        }, msg.peerId);
                        return;
                    }
                    int targetSlot = FindFreeHumanSlot();
                    if (targetSlot < 0)
                    {
                        bool isPvpFull = GameSession.I != null && GameSession.I.IsPvpDuelMode;
                        bool is2v2Full = GameSession.I != null && GameSession.I.IsPvp2v2;
                        string fullMsg = isPvpFull
                            ? (is2v2Full ? "Phòng Đấu Đội 2v2 đã đủ 4/4 đấu sĩ!" : "Phòng Solo 1v1 đã đủ 2/2 đấu sĩ!")
                            : "Phòng đã đủ 4/4 người chơi!";
                        SendPacketFromHost(new LobbyNetMsg { op = "relay_error", reason = fullMsg }, msg.peerId);
                        return;
                    }

                    _peerToSlot[msg.peerId] = targetSlot;
                    string joinedName = string.IsNullOrWhiteSpace(msg.name) ? $"Hunter #{targetSlot + 1}" : msg.name.Trim();
                    GameSession.I.Party[targetSlot] = new PartySlotInfo
                    {
                        active = true,
                        isHuman = true,
                        playerName = joinedName,
                        classId = Mathf.Clamp(msg.classId, 0, 9),
                        buildId = Mathf.Clamp(msg.buildId, 0, 2),
                        level = Mathf.Max(1, msg.level),
                        ready = true
                    };
                    GameSession.I.NotifyPartyChanged();

                    // Explicit slot assignment prevents name-collision bugs!
                    SendPacketFromHost(new LobbyNetMsg
                    {
                        op = "slot_assign",
                        slot = targetSlot,
                        code = OnlineRoomCode
                    }, msg.peerId);
                    BroadcastFromHost();

                    string joinNotice = $"[{joinedName}] đã tham gia phòng! ({ConnectedHumanCount}/4 Người)";
                    EmitRoomNotice(joinNotice);
                    SendPacketFromHost(new LobbyNetMsg { op = "notice", name = joinedName, reason = joinNotice });

                    SetStatus(IsOnlineRelay
                        ? $"ONLINE HOST • Mã: {OnlineRoomCode} ({ConnectedHumanCount}/4 Người)"
                        : $"LAN HOST • IP {GetLocalIPv4()}:7777 ({ConnectedHumanCount}/4 Người)");
                    return;
                }

                if (msg.op == "peer_left")
                {
                    if (_peerToSlot.TryGetValue(msg.peerId, out int leftSlot))
                    {
                        _peerToSlot.Remove(msg.peerId);
                        string leftName = $"Slot #{leftSlot + 1}";
                        if (leftSlot >= 0 && leftSlot < 4 && leftSlot != LocalSlotIndex && GameSession.I.Party[leftSlot] != null)
                        {
                            var s = GameSession.I.Party[leftSlot];
                            leftName = s.playerName;
                            s.isHuman = false;
                            if (!s.playerName.EndsWith("(AI)")) s.playerName += " (AI)";
                            GameSession.I.NotifyPartyChanged();
                            BroadcastFromHost();
                        }
                        string leftNotice = $"[{leftName}] đã rời khỏi phòng.";
                        EmitRoomNotice(leftNotice);
                        SendPacketFromHost(new LobbyNetMsg { op = "notice", name = leftName, reason = leftNotice });

                        OnCoopMessage?.Invoke(new LobbyNetMsg { op = "peer_left", slot = leftSlot, peerId = msg.peerId }, rawJson);
                        SetStatus(IsOnlineRelay
                            ? $"ONLINE HOST • Mã: {OnlineRoomCode} ({ConnectedHumanCount}/4 Người)"
                            : $"LAN HOST • IP {GetLocalIPv4()}:7777 ({ConnectedHumanCount}/4 Người)");
                    }
                    return;
                }

                if (msg.op == "slot")
                {
                    int assignedSlot = _peerToSlot.TryGetValue(msg.peerId, out int mapped) ? mapped : msg.slot;
                    if (assignedSlot >= 0 && assignedSlot < 4 && assignedSlot != LocalSlotIndex && GameSession.I.Party[assignedSlot] != null)
                    {
                        var s = GameSession.I.Party[assignedSlot];
                        s.isHuman = true;
                        if (!string.IsNullOrWhiteSpace(msg.name)) s.playerName = msg.name.Trim();
                        s.classId = Mathf.Clamp(msg.classId, 0, 9);
                        s.buildId = Mathf.Clamp(msg.buildId, 0, 2);
                        s.level = Mathf.Max(1, msg.level);
                        s.ready = msg.ready;
                        GameSession.I.NotifyPartyChanged();
                        BroadcastFromHost();
                    }
                    return;
                }

                if (msg.op == "swap_team")
                {
                    int reqSlot = _peerToSlot.TryGetValue(msg.peerId, out int mapped) ? mapped : -1;
                    if (reqSlot >= 0 && reqSlot < 4)
                    {
                        SwapSlotToOppositeTeamAsHost(reqSlot);
                    }
                    return;
                }

                // Forward remaining Dungeon packets to CoopDungeonSync
                OnCoopMessage?.Invoke(msg, rawJson);
                return;
            }

            // 3. Connected Client Lobby & Dungeon Messages
            if (IsConnectedClient)
            {
                if (msg.op == "slot_assign")
                {
                    LocalSlotIndex = Mathf.Clamp(msg.slot, 0, 3);
                    if (!string.IsNullOrEmpty(msg.code)) OnlineRoomCode = msg.code;
                    string teamDesc = (GameSession.I != null && GameSession.I.IsPvp2v2)
                        ? (LocalSlotIndex < 2 ? "Đội Xanh" : "Đội Đỏ")
                        : $"Slot #{LocalSlotIndex + 1}";
                    SetStatus(IsOnlineRelay
                        ? $"ONLINE CLIENT • Phòng {OnlineRoomCode} • Bạn là {teamDesc}"
                        : $"LAN CLIENT • Bạn là {teamDesc}");
                    EmitRoomNotice($"Vị trí của bạn: {teamDesc}!");
                    GameSession.I.NotifyPartyChanged();
                    return;
                }

                if (msg.op == "notice" && !string.IsNullOrWhiteSpace(msg.reason))
                {
                    EmitRoomNotice(msg.reason);
                    return;
                }

                if (msg.op == "sync" && msg.party != null && msg.party.Length == 4)
                {
                    GameSession.I.Party = msg.party;
                    GameSession.I.Profile.selectedFloor = Mathf.Max(1, msg.floor);
                    GameSession.I.IsPvpDuelMode = msg.pvpMode;
                    GameSession.I.PvpTeamSize = msg.pvpMode ? Mathf.Clamp(msg.pvpTeamSize <= 0 ? 1 : msg.pvpTeamSize, 1, 2) : 1;
                    GameSession.I.PvpBestOf = Mathf.Clamp(msg.pvpBestOf <= 0 ? 3 : msg.pvpBestOf, 1, 5);
                    GameSession.I.PvpBalancedStats = msg.pvpBalanced;
                    if (!string.IsNullOrEmpty(msg.code))
                    {
                        OnlineRoomCode = msg.code;
                        GameSession.I.RoomCode = msg.code;
                    }
                    GameSession.I.NotifyPartyChanged();
                    return;
                }

                if (msg.op == "start")
                {
                    if (msg.party != null && msg.party.Length == 4) GameSession.I.Party = msg.party;
                    GameSession.I.Profile.selectedFloor = Mathf.Max(1, msg.floor);
                    GameSession.I.IsPvpDuelMode = msg.pvpMode;
                    GameSession.I.PvpTeamSize = msg.pvpMode ? Mathf.Clamp(msg.pvpTeamSize <= 0 ? 1 : msg.pvpTeamSize, 1, 2) : 1;
                    GameSession.I.PvpBestOf = Mathf.Clamp(msg.pvpBestOf <= 0 ? 3 : msg.pvpBestOf, 1, 5);
                    GameSession.I.PvpBalancedStats = msg.pvpBalanced;
                    DungeonSeed = msg.seed;
                    GameSession.GoToScene("Dungeon");
                    return;
                }

                // Forward Dungeon packets to CoopDungeonSync
                OnCoopMessage?.Invoke(msg, rawJson);
            }
        }

        public void ResetLocalSlotToZero()
        {
            if (!IsConnectedClient) LocalSlotIndex = 0;
        }

        private int FindFreeHumanSlot()
        {
            if (GameSession.I != null && GameSession.I.IsPvpDuelMode)
            {
                if (GameSession.I.IsPvp2v2)
                {
                    // Prefer opposing team from Host first, then Host's partner, then remaining slot
                    int[] order2v2 = LocalSlotIndex < 2 ? new[] { 2, 1, 3, 0 } : new[] { 0, 3, 1, 2 };
                    for (int k = 0; k < order2v2.Length; k++)
                    {
                        int s = order2v2[k];
                        if (s == LocalSlotIndex) continue;
                        if (GameSession.I.Party[s] == null || !GameSession.I.Party[s].active || !GameSession.I.Party[s].isHuman)
                            return s;
                    }
                    return -1;
                }
                int opp = LocalSlotIndex == 0 ? 1 : 0;
                return (GameSession.I.Party[opp] == null || !GameSession.I.Party[opp].active || !GameSession.I.Party[opp].isHuman) ? opp : -1;
            }
            for (int i = 0; i < 4; i++)
            {
                if (i == LocalSlotIndex) continue;
                if (GameSession.I.Party[i] == null || !GameSession.I.Party[i].active || !GameSession.I.Party[i].isHuman)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Moves any lobby slot (0..3) to the opposite team in 2v2 (Slots 0,1 = Đội Xanh <-> Slots 2,3 = Đội Đỏ).
        /// Works for Host/Offline on any card, and for Connected Clients on their own card via swap_team RPC!
        /// </summary>
        public void RequestSwapSlotTeam(int slot)
        {
            if (GameSession.I == null || !GameSession.I.IsPvp2v2) return;
            if (slot < 0 || slot > 3) return;
            if (IsConnectedClient)
            {
                if (slot != LocalSlotIndex) return;
                SendToHost(new LobbyNetMsg { op = "swap_team", slot = LocalSlotIndex });
                return;
            }
            SwapSlotToOppositeTeamAsHost(slot);
        }

        public bool SwapSlotToOppositeTeamAsHost(int slot)
        {
            if (IsConnectedClient || slot < 0 || slot > 3) return false;
            var party = GameSession.I.Party;
            int candA = slot < 2 ? 2 : 0;
            int candB = slot < 2 ? 3 : 1;

            // Prefer swapping with an AI Bot slot on the opposite team first so humans can team up freely!
            int targetSlot;
            bool aIsBot = party[candA] == null || !party[candA].isHuman;
            bool bIsBot = party[candB] == null || !party[candB].isHuman;
            if (aIsBot) targetSlot = candA;
            else if (bIsBot) targetSlot = candB;
            else targetSlot = (slot % 2 == 0) ? candA : candB;

            return SwapLobbySlotsAsHost(slot, targetSlot);
        }

        /// <summary>Host/Offline: swaps any two lobby slots (0..3) and updates Host LocalSlotIndex + peer mappings cleanly.</summary>
        public bool SwapLobbySlotsAsHost(int slotA, int slotB)
        {
            if (IsConnectedClient || slotA == slotB) return false;
            if (slotA < 0 || slotA > 3 || slotB < 0 || slotB > 3) return false;
            var party = GameSession.I.Party;
            var tmp = party[slotA];
            party[slotA] = party[slotB];
            party[slotB] = tmp;

            if (LocalSlotIndex == slotA) LocalSlotIndex = slotB;
            else if (LocalSlotIndex == slotB) LocalSlotIndex = slotA;

            if (IsHosting)
            {
                int peerA = -1, peerB = -1;
                foreach (var kv in _peerToSlot)
                {
                    if (kv.Value == slotA) peerA = kv.Key;
                    else if (kv.Value == slotB) peerB = kv.Key;
                }
                if (peerA > 0)
                {
                    _peerToSlot[peerA] = slotB;
                    SendPacketFromHost(new LobbyNetMsg { op = "slot_assign", slot = slotB, code = OnlineRoomCode }, peerA);
                }
                if (peerB > 0)
                {
                    _peerToSlot[peerB] = slotA;
                    SendPacketFromHost(new LobbyNetMsg { op = "slot_assign", slot = slotA, code = OnlineRoomCode }, peerB);
                }
                BroadcastFromHost();
            }
            GameSession.I.NotifyPartyChanged();
            return true;
        }

        public static string GetLocalIPv4()
        {
            try
            {
                foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
            }
            catch { }
            return "127.0.0.1";
        }
    }
}
