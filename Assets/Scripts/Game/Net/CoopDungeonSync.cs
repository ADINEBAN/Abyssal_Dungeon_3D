using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssGame
{
    public enum NetHeroActionKind
    {
        None = 0,
        BasicAttack = 1,
        HeavyAttack = 2,
        Dodge = 3,
        Jump = 4,
        Skill = 5,
        Potion = 6,
        MonsterAttack = 7,
        Cleanse = 8,
        BlockStart = 9,
        BlockEnd = 10
    }

    /// <summary>
    /// Host-Authoritative Real-Time Co-op Dungeon Synchronizer (Phase 10 Online Co-op).
    /// - Host runs AI for non-human party slots + all Monsters/Bosses, room triggers, authoritative damage/HP/loot, and broadcasts 15 Hz snapshots.
    /// - Clients control their own assigned hero slot (LocalSlotIndex), mirror all other heroes & Host monsters via RemoteActorMirror,
    ///   and forward combat actions (Attack/Heavy/Dodge/Jump/Skills/Puzzle Interact) cleanly to Host.
    /// - Zero overhead in offline single-player mode.
    /// </summary>
    public class CoopDungeonSync : MonoBehaviour
    {
        public static CoopDungeonSync Instance { get; private set; }
        public static bool SuppressNetworkBroadcast { get; private set; }

        private DungeonWorldBuilder _dw;
        private readonly Dictionary<int, ActorUnit> _netMonsters = new Dictionary<int, ActorUnit>(64);
        private readonly Dictionary<ActorUnit, int> _monsterToNetId = new Dictionary<ActorUnit, int>(64);
        private int _nextMonsterNetId = 1;
        private float _syncTimer;
        private float _lastImmediateSnapTime;
        private bool _dirtySnapshotPending;

        public void RequestImmediateSnapshot()
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            _dirtySnapshotPending = true;
        }

        private readonly List<NetHeroSnap> _heroSnapScratch = new List<NetHeroSnap>(4);
        private readonly List<NetMonsterSnap> _monsterSnapScratch = new List<NetMonsterSnap>(32);

        public static bool IsActive => Instance != null && LanRoomBridge.IsLanActive;
        public static bool IsHost => !LanRoomBridge.IsLanActive || LanRoomBridge.I.IsHosting;
        public static bool IsClient => LanRoomBridge.IsLanActive && LanRoomBridge.I.IsConnectedClient;

        private void Awake()
        {
            Instance = this;
            _dw = GetComponent<DungeonWorldBuilder>();
        }

        private void OnEnable()
        {
            if (LanRoomBridge.I != null)
                LanRoomBridge.I.OnCoopMessage += OnCoopMessage;
        }

        private void OnDisable()
        {
            if (LanRoomBridge.I != null)
                LanRoomBridge.I.OnCoopMessage -= OnCoopMessage;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public int RegisterHostMonster(ActorUnit unit)
        {
            if (unit == null) return -1;
            if (_monsterToNetId.TryGetValue(unit, out int existing)) return existing;
            int id = _nextMonsterNetId++;
            _netMonsters[id] = unit;
            _monsterToNetId[unit] = id;
            return id;
        }

        public void RegisterClientMonster(int netId, ActorUnit unit)
        {
            if (unit == null || netId <= 0) return;
            _netMonsters[netId] = unit;
            _monsterToNetId[unit] = netId;
        }

        public int GetMonsterNetId(ActorUnit unit)
        {
            return (unit != null && _monsterToNetId.TryGetValue(unit, out int id)) ? id : -1;
        }

        // =====================================================================
        // OUTGOING BROADCASTS (HOST & CLIENT)
        // =====================================================================

        public void NotifyLocalHeroAction(ActorUnit hero, NetHeroActionKind kind, int skillSlot, Vector3 aimDir, Vector3 aimPoint)
        {
            if (!LanRoomBridge.IsLanActive || SuppressNetworkBroadcast || hero == null) return;
            if (!hero.IsLocalPlayer && !LanRoomBridge.I.IsHosting) return;

            var msg = new LobbyNetMsg
            {
                op = "hero_act",
                slot = hero.PartySlotIndex,
                actKind = (int)kind,
                skillSlot = skillSlot,
                dx = aimDir.x,
                dz = aimDir.z,
                ax = aimPoint.x,
                ay = aimPoint.y,
                az = aimPoint.z,
                px = hero.transform.position.x,
                py = hero.transform.position.y,
                pz = hero.transform.position.z,
                yaw = hero.transform.eulerAngles.y
            };

            if (LanRoomBridge.I.IsHosting)
                LanRoomBridge.I.SendPacketFromHost(msg);
            else
                LanRoomBridge.I.SendToHost(msg);
        }

        public void HostBroadcastMonsterAttack(ActorUnit monster, Vector3 aimDir, Vector3 aimPoint)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting || monster == null) return;
            int id = GetMonsterNetId(monster);
            if (id <= 0) return;
            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "hero_act",
                actKind = (int)NetHeroActionKind.MonsterAttack,
                netId = id,
                dx = aimDir.x,
                dz = aimDir.z,
                ax = aimPoint.x,
                ay = aimPoint.y,
                az = aimPoint.z
            });
        }

        public void HostBroadcastRoomActivated(int roomIdx, List<ActorUnit> spawnedMonsters)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            var list = new List<NetMonsterSpawn>();
            if (spawnedMonsters != null)
            {
                for (int i = 0; i < spawnedMonsters.Count; i++)
                {
                    var m = spawnedMonsters[i];
                    if (m == null || m.MonsterDef == null) continue;
                    int id = RegisterHostMonster(m);
                    list.Add(new NetMonsterSpawn
                    {
                        netId = id,
                        enemyId = m.MonsterDef.id,
                        x = m.transform.position.x,
                        z = m.transform.position.z,
                        elite = m.IsElite,
                        miniBoss = m.IsMiniBoss,
                        isBoss = m.IsBoss,
                        maxHp = m.MaxHp
                    });
                }
            }

            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "room_activate",
                roomIdx = roomIdx,
                spawns = list.ToArray()
            });
        }

        public void HostBroadcastRoomCleared(int roomIdx)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "room_clear",
                roomIdx = roomIdx
            });
        }

        public void BroadcastPuzzlePillarActivated(int roomIdx, int pillarIdx)
        {
            if (!LanRoomBridge.IsLanActive || SuppressNetworkBroadcast) return;
            var msg = new LobbyNetMsg
            {
                op = "puzzle_pillar",
                roomIdx = roomIdx,
                pillarIdx = pillarIdx
            };
            if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.SendPacketFromHost(msg);
            else LanRoomBridge.I.SendToHost(msg);
        }

        public void HostBroadcastMonsterKilled(ActorUnit monster, int exp, int gold, int dropCount, int minRarity, bool isBoss)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting || monster == null) return;
            int id = GetMonsterNetId(monster);
            if (id <= 0) return;

            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "monster_kill",
                netId = id,
                exp = exp,
                gold = gold,
                dropCount = dropCount,
                minRarity = minRarity,
                isBoss = isBoss,
                px = monster.transform.position.x,
                py = monster.transform.position.y,
                pz = monster.transform.position.z
            });
        }

        public void HostBroadcastTelegraph(Vector3 pos, float radius, float delay, Color col)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "telegraph_fx",
                px = pos.x,
                py = pos.y,
                pz = pos.z,
                radius = radius,
                delay = delay,
                cr = col.r,
                cg = col.g,
                cb = col.b
            });
        }

        public void HostBroadcastRunFinished(bool victory)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "run_end",
                victory = victory
            });
        }

        public void HostBroadcastPvpState(int phase, int round, int bestOf, int score0, int score1, float timer, int winnerSlot, bool runeReady)
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "pvp_state",
                pvpMode = true,
                pvpPhase = phase,
                pvpRound = round,
                pvpBestOf = bestOf,
                pvpScore0 = score0,
                pvpScore1 = score1,
                pvpTimer = timer,
                pvpWinnerSlot = winnerSlot,
                ready = runeReady
            });
        }

        public void SendPvpRematchRequest()
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsConnectedClient) return;
            LanRoomBridge.I.SendToHost(new LobbyNetMsg { op = "pvp_rematch" });
        }

        // =====================================================================
        // REALTIME STATE SNAPSHOT PUMP (25 Hz IN PVP / 16 Hz IN CO-OP + EVENT-DRIVEN)
        // =====================================================================

        private void Update()
        {
            if (!LanRoomBridge.IsLanActive || _dw == null) return;

            float interval = _dw.IsPvpDuelMode ? 0.040f : 0.062f; // 25 Hz in PvP for crisp realtime duels
            _syncTimer -= Time.unscaledDeltaTime;

            if (LanRoomBridge.I.IsHosting)
            {
                bool immediateDue = _dirtySnapshotPending && (Time.unscaledTime - _lastImmediateSnapTime) >= 0.025f;
                if (_syncTimer > 0f && !immediateDue) return;
                _syncTimer = interval;
                _dirtySnapshotPending = false;
                _lastImmediateSnapTime = Time.unscaledTime;
                SendHostWorldSnapshot();
            }
            else if (LanRoomBridge.I.IsConnectedClient)
            {
                if (_syncTimer > 0f) return;
                _syncTimer = interval;
                SendClientLocalHeroState();
            }
        }

        private void SendHostWorldSnapshot()
        {
            _heroSnapScratch.Clear();
            for (int i = 0; i < _dw.PartyUnits.Count; i++)
            {
                var h = _dw.PartyUnits[i];
                if (h == null) continue;
                _heroSnapScratch.Add(PackHeroSnap(h));
            }

            NetMonsterSnap[] monsterArr = null;
            if (!_dw.IsPvpDuelMode && _netMonsters.Count > 0)
            {
                _monsterSnapScratch.Clear();
                foreach (var kv in _netMonsters)
                {
                    var m = kv.Value;
                    if (m == null) continue;
                    int phase = 1;
                    if (m.IsBoss && AbyssalBossAI.ActiveBoss != null)
                        phase = AbyssalBossAI.ActiveBoss.Phase;
                    int fl = (m.IsDead ? 1 : 0) | (m.IsStaggered ? 2 : 0);
                    _monsterSnapScratch.Add(new NetMonsterSnap
                    {
                        id = kv.Key,
                        x = m.transform.position.x,
                        y = m.transform.position.y,
                        z = m.transform.position.z,
                        yaw = m.transform.eulerAngles.y,
                        hp = m.Hp,
                        maxHp = m.MaxHp,
                        phase = phase,
                        flags = fl
                    });
                }
                monsterArr = _monsterSnapScratch.ToArray();
            }

            int roundTag = (_dw.IsPvpDuelMode && PvpDuelArenaController.Instance != null)
                ? PvpDuelArenaController.Instance.CurrentRound
                : 0;

            LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
            {
                op = "world_snap",
                pvpRound = roundTag,
                heroSnaps = _heroSnapScratch.ToArray(),
                monsterSnaps = monsterArr
            });
        }

        private void SendClientLocalHeroState()
        {
            var h = _dw.LocalHero;
            if (h == null) return;
            int fl = PackHeroFlags(h);
            float spd = h.Anim != null ? h.Anim.GetFloat("Speed") * h.MoveSpeed : 0f;

            LanRoomBridge.I.SendToHost(new LobbyNetMsg
            {
                op = "hero_state",
                slot = h.PartySlotIndex,
                px = h.transform.position.x,
                py = h.transform.position.y,
                pz = h.transform.position.z,
                yaw = h.transform.eulerAngles.y,
                spd = spd,
                hp = h.Hp,
                maxHp = h.MaxHp,
                shield = h.Shield,
                mana = h.Mana,
                flags = fl
            });
        }

        private static NetHeroSnap PackHeroSnap(ActorUnit h)
        {
            float spd = h.Anim != null ? h.Anim.GetFloat("Speed") * h.MoveSpeed : 0f;
            return new NetHeroSnap
            {
                slot = h.PartySlotIndex,
                x = h.transform.position.x,
                y = h.transform.position.y,
                z = h.transform.position.z,
                yaw = h.transform.eulerAngles.y,
                spd = spd,
                hp = h.Hp,
                maxHp = h.MaxHp,
                shield = h.Shield,
                mana = h.Mana,
                flags = PackHeroFlags(h)
            };
        }

        private static int PackHeroFlags(ActorUnit h)
        {
            int healsBits = Mathf.Clamp(h.PvpHealsRemaining, 0, 3) << 8;
            return (h.IsDead ? 1 : 0)
                 | (h.IsDowned ? 2 : 0)
                 | (h.IsWalking ? 4 : 0)
                 | (h.IsSprinting ? 8 : 0)
                 | (h.InBearForm ? 16 : 0)
                 | (h.IsBlocking ? 32 : 0)
                 | (h.IsStaggered ? 64 : 0)
                 | (h.IsCcImmune ? 128 : 0)
                 | healsBits;
        }

        // =====================================================================
        // INCOMING PACKET DISPATCH
        // =====================================================================

        private void OnCoopMessage(LobbyNetMsg msg, string rawJson)
        {
            if (_dw == null || msg == null) return;

            if (LanRoomBridge.I.IsHosting)
                HandleOnHost(msg, rawJson);
            else if (LanRoomBridge.I.IsConnectedClient)
                HandleOnClient(msg);
        }

        private void HandleOnHost(LobbyNetMsg msg, string rawJson)
        {
            switch (msg.op)
            {
                case "hero_state":
                    {
                        ActorUnit u = FindHeroBySlot(msg.slot);
                        if (u == null || u.IsLocalPlayer) return;
                        var mirror = u.GetComponent<RemoteActorMirror>();
                        if (mirror != null)
                            mirror.SetTargetState(new Vector3(msg.px, msg.py, msg.pz), msg.yaw, msg.spd);
                        u.IsWalking = (msg.flags & 4) != 0;
                        u.IsSprinting = (msg.flags & 8) != 0;
                        bool clientBlocking = (msg.flags & 32) != 0;
                        if (u.IsBlocking != clientBlocking)
                            u.SetBlocking(clientBlocking, fromNetwork: true);
                        break;
                    }

                case "hero_act":
                    {
                        ActorUnit u = FindHeroBySlot(msg.slot);
                        if (u == null || u.IsLocalPlayer) return;

                        // Snap hero cleanly to exact reported cast position BEFORE authoritative hit detection!
                        var mirror = u.GetComponent<RemoteActorMirror>();
                        Vector3 castPos = new Vector3(msg.px, msg.py, msg.pz);
                        if (mirror != null)
                            mirror.SnapPositionForAction(castPos, msg.yaw);

                        ExecuteMirroredHeroAction(u, (NetHeroActionKind)msg.actKind, msg.skillSlot,
                            new Vector3(msg.dx, 0f, msg.dz), new Vector3(msg.ax, msg.ay, msg.az));

                        // Cleanly re-broadcast to all clients (never forwards stale client peerId / targetPeerId)
                        LanRoomBridge.I.SendPacketFromHost(new LobbyNetMsg
                        {
                            op = "hero_act",
                            slot = msg.slot,
                            actKind = msg.actKind,
                            skillSlot = msg.skillSlot,
                            dx = msg.dx,
                            dz = msg.dz,
                            ax = msg.ax,
                            ay = msg.ay,
                            az = msg.az,
                            px = msg.px,
                            py = msg.py,
                            pz = msg.pz,
                            yaw = msg.yaw
                        });
                        RequestImmediateSnapshot();
                        break;
                    }

                case "puzzle_pillar":
                    {
                        ApplyRemotePuzzlePillar(msg.roomIdx, msg.pillarIdx);
                        LanRoomBridge.I.SendPacketFromHost(msg);
                        break;
                    }

                case "pvp_rematch":
                    {
                        PvpDuelArenaController.Instance?.StartFullRematchAsHost();
                        break;
                    }

                case "peer_left":
                    {
                        // Hand disconnected human player's hero smoothly back to Host AI Hunter!
                        ActorUnit u = FindHeroBySlot(msg.slot);
                        if (u != null && !u.IsLocalPlayer)
                        {
                            var mirror = u.GetComponent<RemoteActorMirror>();
                            if (mirror != null) Destroy(mirror);
                            if (u.GetComponent<HeroPartyAI>() == null)
                                u.gameObject.AddComponent<HeroPartyAI>();
                            _dw.ShowBanner($"{u.DisplayName} đã rời mạng — AI Hunter tiếp quản!", 3.5f);
                        }
                        break;
                    }
            }
        }

        private void HandleOnClient(LobbyNetMsg msg)
        {
            switch (msg.op)
            {
                case "world_snap":
                    {
                        // Drop stale in-flight snapshots from a previous PvP round so round transitions never ghost-kill!
                        if (_dw.IsPvpDuelMode && PvpDuelArenaController.Instance != null)
                        {
                            if (msg.pvpRound > 0 && msg.pvpRound != PvpDuelArenaController.Instance.CurrentRound)
                                break;
                        }

                        if (msg.heroSnaps != null)
                        {
                            for (int i = 0; i < msg.heroSnaps.Length; i++)
                            {
                                var hs = msg.heroSnaps[i];
                                ActorUnit u = FindHeroBySlot(hs.slot);
                                if (u == null) continue;

                                bool hostDead = (hs.flags & 1) != 0;
                                bool hostDown = (hs.flags & 2) != 0;
                                bool hostBlocking = (hs.flags & 32) != 0;
                                bool hostStaggered = (hs.flags & 64) != 0;
                                int hostPvpHeals = (hs.flags >> 8) & 3;

                                if (u.IsPvpFighter)
                                    u.SyncPvpHealsFromNetwork(hostPvpHeals);

                                if (u.IsLocalPlayer)
                                {
                                    // Accept authoritative HP/Shield/Death/Revive/Stagger updates from Host while keeping crisp local movement!
                                    if (hs.maxHp > 1f) u.MaxHp = hs.maxHp;
                                    u.Hp = Mathf.Clamp(hs.hp, 0f, u.MaxHp);
                                    u.Shield = Mathf.Max(0f, hs.shield);
                                    u.IsStaggered = hostStaggered;
                                    if (hostDead && !u.IsDead)
                                        u.ForceNetworkDeath();
                                    else if (!hostDown && !hostDead && (u.IsDowned || u.IsDead))
                                        u.Revive(Mathf.Clamp01(u.Hp / Mathf.Max(1f, u.MaxHp)));
                                    continue;
                                }

                                var mirror = u.GetComponent<RemoteActorMirror>();
                                if (mirror != null)
                                    mirror.SetTargetState(new Vector3(hs.x, hs.y, hs.z), hs.yaw, hs.spd);

                                if (hs.maxHp > 1f) u.MaxHp = hs.maxHp;
                                u.Hp = Mathf.Clamp(hs.hp, 0f, u.MaxHp);
                                u.Shield = Mathf.Max(0f, hs.shield);
                                u.Mana = Mathf.Clamp(hs.mana, 0f, u.MaxMana);
                                u.IsWalking = (hs.flags & 4) != 0;
                                u.IsSprinting = (hs.flags & 8) != 0;
                                u.IsStaggered = hostStaggered;
                                if (u.IsBlocking != hostBlocking)
                                    u.SetBlocking(hostBlocking, fromNetwork: true);

                                if (hostDead && !u.IsDead)
                                    u.ForceNetworkDeath();
                                else if (!hostDead && u.IsDead)
                                    u.Revive(Mathf.Clamp01(u.Hp / Mathf.Max(1f, u.MaxHp)));
                                else
                                    u.IsDowned = hostDown;
                            }
                        }

                        if (msg.monsterSnaps != null)
                        {
                            for (int i = 0; i < msg.monsterSnaps.Length; i++)
                            {
                                var ms = msg.monsterSnaps[i];
                                if (!_netMonsters.TryGetValue(ms.id, out ActorUnit m) || m == null) continue;
                                var mirror = m.GetComponent<RemoteActorMirror>();
                                if (mirror != null)
                                    mirror.SetTargetState(new Vector3(ms.x, ms.y, ms.z), ms.yaw, 0f);
                                if (ms.maxHp > 1f) m.MaxHp = ms.maxHp;
                                m.Hp = Mathf.Clamp(ms.hp, 0f, m.MaxHp);
                                m.IsStaggered = (ms.flags & 2) != 0;
                                if ((ms.flags & 1) != 0 && !m.IsDead)
                                    m.ForceNetworkDeath();
                            }
                        }
                        break;
                    }

                case "hero_act":
                    {
                        var kind = (NetHeroActionKind)msg.actKind;
                        if (kind == NetHeroActionKind.MonsterAttack)
                        {
                            if (_netMonsters.TryGetValue(msg.netId, out ActorUnit m) && m != null && !m.IsDead)
                            {
                                SuppressNetworkBroadcast = true;
                                try
                                {
                                    m.BasicAttackCd = 0f;
                                    m.TryBasicAttack(new Vector3(msg.dx, 0f, msg.dz), new Vector3(msg.ax, msg.ay, msg.az));
                                }
                                finally { SuppressNetworkBroadcast = false; }
                            }
                            return;
                        }

                        ActorUnit u = FindHeroBySlot(msg.slot);
                        if (u == null || u.IsLocalPlayer) return;
                        var mirror = u.GetComponent<RemoteActorMirror>();
                        if (mirror != null && (Mathf.Abs(msg.px) > 0.001f || Mathf.Abs(msg.pz) > 0.001f))
                            mirror.SnapPositionForAction(new Vector3(msg.px, msg.py, msg.pz), msg.yaw);
                        ExecuteMirroredHeroAction(u, kind, msg.skillSlot,
                            new Vector3(msg.dx, 0f, msg.dz), new Vector3(msg.ax, msg.ay, msg.az));
                        break;
                    }

                case "room_activate":
                    {
                        _dw.ApplyClientRoomActivated(msg.roomIdx, msg.spawns);
                        break;
                    }

                case "room_clear":
                    {
                        _dw.ApplyClientRoomCleared(msg.roomIdx);
                        break;
                    }

                case "puzzle_pillar":
                    {
                        ApplyRemotePuzzlePillar(msg.roomIdx, msg.pillarIdx);
                        break;
                    }

                case "monster_kill":
                    {
                        if (_netMonsters.TryGetValue(msg.netId, out ActorUnit m) && m != null && !m.IsDead)
                            m.ForceNetworkDeath();
                        _dw.ApplyClientMonsterKillRewards(
                            new Vector3(msg.px, msg.py, msg.pz),
                            msg.exp, msg.gold, msg.dropCount, msg.minRarity, msg.isBoss);
                        break;
                    }

                case "telegraph_fx":
                    {
                        CharacterVisualFactory.SpawnGroundTelegraph(
                            new Vector3(msg.px, msg.py, msg.pz),
                            msg.radius,
                            msg.delay,
                            new Color(msg.cr, msg.cg, msg.cb),
                            null);
                        break;
                    }

                case "run_end":
                    {
                        _dw.CompleteRun(msg.victory);
                        break;
                    }

                case "pvp_state":
                    {
                        PvpDuelArenaController.Instance?.ApplyClientPvpState(
                            msg.pvpPhase, msg.pvpRound, msg.pvpBestOf,
                            msg.pvpScore0, msg.pvpScore1, msg.pvpTimer,
                            msg.pvpWinnerSlot, msg.ready);
                        break;
                    }
            }
        }

        private void ExecuteMirroredHeroAction(ActorUnit u, NetHeroActionKind kind, int skillSlot, Vector3 aimDir, Vector3 aimPoint)
        {
            if (u == null || u.IsDead || u.IsDowned) return;
            if (aimDir.sqrMagnitude < 0.001f) aimDir = u.transform.forward;
            aimDir.y = 0f;
            aimDir.Normalize();

            SuppressNetworkBroadcast = true;
            try
            {
                switch (kind)
                {
                    case NetHeroActionKind.BasicAttack:
                        u.BasicAttackCd = 0f;
                        u.TryBasicAttack(aimDir, aimPoint);
                        break;
                    case NetHeroActionKind.HeavyAttack:
                        u.HeavyAttackCd = 0f;
                        u.TryHeavyAttack(aimDir, aimPoint);
                        break;
                    case NetHeroActionKind.Dodge:
                        u.DodgeCd = 0f;
                        u.TryDodge(aimDir);
                        break;
                    case NetHeroActionKind.Jump:
                        u.TryJump();
                        break;
                    case NetHeroActionKind.Skill:
                        if (skillSlot >= 0 && skillSlot < 4)
                        {
                            u.SkillCds[skillSlot] = 0f;
                            u.Mana = Mathf.Max(u.Mana, u.MaxMana * 0.5f);
                            u.TryUseSkill(skillSlot, aimPoint);
                        }
                        break;
                    case NetHeroActionKind.Potion:
                        if (!u.IsPvpFighter || u.TryConsumePvpHealCharge(showWarning: false))
                        {
                            float healPct = u.IsPvpFighter ? 0.38f : 0.42f;
                            u.ReceiveHeal(u.MaxHp * healPct, u, true);
                        }
                        break;
                    case NetHeroActionKind.Cleanse:
                        u.CleanseCd = 0f;
                        u.TryCleanseCC();
                        break;
                    case NetHeroActionKind.BlockStart:
                        u.SetBlocking(true, fromNetwork: true);
                        break;
                    case NetHeroActionKind.BlockEnd:
                        u.SetBlocking(false, fromNetwork: true);
                        break;
                }
            }
            finally
            {
                SuppressNetworkBroadcast = false;
            }
        }

        private void ApplyRemotePuzzlePillar(int roomIdx, int pillarIdx)
        {
            if (_dw == null || roomIdx < 0 || roomIdx >= _dw.Rooms.Count) return;
            var rm = _dw.Rooms[roomIdx];
            if (pillarIdx < 0 || pillarIdx >= rm.puzzlePillars.Count) return;
            var p = rm.puzzlePillars[pillarIdx];
            if (p != null && !p.Activated)
            {
                SuppressNetworkBroadcast = true;
                try { p.Interact(_dw.LocalHero); }
                finally { SuppressNetworkBroadcast = false; }
            }
        }

        private ActorUnit FindHeroBySlot(int slotIdx)
        {
            if (_dw == null) return null;
            for (int i = 0; i < _dw.PartyUnits.Count; i++)
            {
                var u = _dw.PartyUnits[i];
                if (u != null && u.PartySlotIndex == slotIdx) return u;
            }
            return null;
        }
    }
}
