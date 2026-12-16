using System;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    public enum PvpDuelPhase
    {
        Countdown = 0,
        Fighting = 1,
        RoundOver = 2,
        MatchOver = 3
    }

    /// <summary>
    /// Dedicated 1v1 PvP Duel Arena ("ĐẤU TRƯỜNG HUYẾT NGUYỆT GOTHIC"):
    /// - Builds a symmetric 28m octagonal Gothic Colosseum with 4 tactical cover pillars,
    ///   8 corner braziers, glowing countdown barriers, and a contested center Restoration Rune.
    /// - Runs Host-Authoritative BO1/BO3/BO5 match state machine (Countdown -> Fighting -> RoundOver -> MatchOver),
    ///   supporting both Online/LAN 1v1 (via existing Azure VPS Relay) and Offline 1v1 vs Rival AI Bot.
    /// </summary>
    public class PvpDuelArenaController : MonoBehaviour
    {
        public static PvpDuelArenaController Instance { get; private set; }

        public PvpDuelPhase Phase { get; private set; } = PvpDuelPhase.Countdown;
        public int CurrentRound { get; private set; } = 1;
        public int BestOf { get; private set; } = 3;
        public int WinsNeeded => (BestOf / 2) + 1;
        public int Score0 { get; private set; } = 0;
        public int Score1 { get; private set; } = 0;
        public float PhaseTimer { get; private set; } = 3.2f;
        public int LastRoundWinnerSlot { get; private set; } = -1;
        public int MatchWinnerSlot { get; private set; } = -1;
        public bool CenterRuneReady { get; private set; } = false;

        public ActorUnit Fighter0 { get; private set; }
        public ActorUnit Fighter1 { get; private set; }

        public event Action OnMatchStateChanged;

        public static readonly Vector3 SpawnPos0 = new Vector3(0f, 0f, -10.2f);
        public static readonly Vector3 SpawnPos1 = new Vector3(0f, 0f, 10.2f);
        public const float RoundDurationSec = 90f;
        private const float CountdownDurationSec = 3.4f;
        private const float RoundOverDurationSec = 3.6f;
        private const float CenterRuneFirstDelay = 30f;
        private const float CenterRuneRespawnDelay = 28f;

        private DungeonWorldBuilder _dw;
        [SerializeField] private bool _isPrebaked;
        [SerializeField] private GameObject _arenaRoot;
        [SerializeField] private GameObject _barrier0;
        [SerializeField] private GameObject _barrier1;
        [SerializeField] private GameObject _centerRuneVisual;
        [SerializeField] private Light _centerRuneLight;
        private float _centerRuneCooldown;
        private int _lastCountdownInt = -1;
        private float _stateSyncTimer;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void InitializeArena(DungeonWorldBuilder dw, ActorUnit f0, ActorUnit f1)
        {
            _dw = dw;
            Fighter0 = f0;
            Fighter1 = f1;
            BestOf = Mathf.Clamp(GameSession.I != null ? GameSession.I.PvpBestOf : 3, 1, 5);
            Score0 = 0;
            Score1 = 0;
            CurrentRound = 1;
            LastRoundWinnerSlot = -1;
            MatchWinnerSlot = -1;

            if (_isPrebaked && _arenaRoot != null)
            {
                _arenaRoot.SetActive(true);
                AttachRuntimeArenaBrazierVfx();
            }
            else
            {
                BuildGothicColosseumGeometry();
            }
            BeginRound(1, isHostTrigger: true);
        }

        public GameObject BuildGeometryForPrebake()
        {
            _isPrebaked = true;
            BuildGothicColosseumGeometry();
            return _arenaRoot;
        }

        private void AttachRuntimeArenaBrazierVfx()
        {
            if (!Application.isPlaying || _arenaRoot == null) return;
            var vfxMgr = VFXManager.EnsureInstance();
            if (vfxMgr == null) return;
            for (int i = 0; i < 8; i++)
            {
                Transform b = _arenaRoot.transform.Find("Brazier_" + i);
                if (b == null) continue;
                vfxMgr.SpawnLoopingVFX(VFXType.Env_BrazierFire, b, new Vector3(0f, 1.56f, 0f), Quaternion.identity, new Color(1.0f, 0.56f, 0.24f), 0.9f);
                vfxMgr.SpawnLoopingVFX(VFXType.Env_RisingEmbers, b, new Vector3(0f, 1.72f, 0f), Quaternion.identity, new Color(1.0f, 0.65f, 0.28f), 0.85f);
            }
        }

        // =====================================================================
        // GOTHIC BLOOD-MOON COLOSSEUM 3D MAP GEOMETRY (28m OCTAGON + 4 PILLARS)
        // =====================================================================
        private void BuildGothicColosseumGeometry()
        {
            var arenaRoot = new GameObject("GothicPvpColosseumMap");
            arenaRoot.transform.SetParent(transform, false);
            _arenaRoot = arenaRoot;

            Material floorMat = PbrMaterialLibrary.CathedralFloor();
            Material wallMat = PbrMaterialLibrary.GothicStone();
            Material pillarMat = PbrMaterialLibrary.GothicStone(new Color(0.74f, 0.69f, 0.65f));
            Material darkIron = PbrMaterialLibrary.WroughtIron();
            Material goldTrim = PbrMaterialLibrary.RunicGold();
            Material crimsonGlow = PbrMaterialLibrary.AbyssalCrystal(new Color(0.88f, 0.16f, 0.14f), new Color(1.0f, 0.28f, 0.18f), 2.2f);
            Material goldGlow = PbrMaterialLibrary.AbyssalCrystal(new Color(0.96f, 0.76f, 0.24f), new Color(1.0f, 0.85f, 0.32f), 2.4f);

            // 1. Main Stone Cathedral Floor Slab (34x34m, crisp brick tile UV scale)
            var floorGo = CharacterVisualFactory.Prim(PrimitiveType.Cube, "ArenaStoneFloor", arenaRoot.transform,
                new Vector3(0f, -0.5f, 0f), new Vector3(34f, 1.0f, 34f), floorMat, Quaternion.identity, keepCollider: true);
            var fRend = floorGo.GetComponent<Renderer>();
            if (fRend != null && fRend.sharedMaterial != null)
            {
                var instFloorMat = new Material(floorMat);
                instFloorMat.mainTextureScale = new Vector2(11f, 11f);
                if (instFloorMat.HasProperty("_BaseMap")) instFloorMat.SetTextureScale("_BaseMap", new Vector2(11f, 11f));
                fRend.sharedMaterial = instFloorMat;
            }

            // 2. Center Runic Dais + Concentric Bronze Inlay Rings
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "CenterDaisStone", arenaRoot.transform,
                new Vector3(0f, 0.015f, 0f), new Vector3(6.6f, 0.03f, 6.6f), pillarMat);
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "CenterDaisTrim", arenaRoot.transform,
                new Vector3(0f, 0.032f, 0f), new Vector3(6.85f, 0.015f, 6.85f), goldTrim);
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "CenterInnerSigil", arenaRoot.transform,
                new Vector3(0f, 0.038f, 0f), new Vector3(2.4f, 0.012f, 2.4f), darkIron);

            // Center East-West Combat Line Divider
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "MidlineGoldStrip", arenaRoot.transform,
                new Vector3(0f, 0.018f, 0f), new Vector3(27.5f, 0.016f, 0.16f), goldTrim);

            // 3. North & South Starting Platforms (Fighter 0 Gold South, Fighter 1 Crimson North)
            BuildSpawnPlatform(arenaRoot.transform, SpawnPos0, goldGlow, goldTrim, "SpawnDais_South_P1");
            BuildSpawnPlatform(arenaRoot.transform, SpawnPos1, crimsonGlow, goldTrim, "SpawnDais_North_P2");

            // 4. Countdown Force Barriers (translucent bronze-crimson gates released at FIGHT!)
            Material barMat0 = CharacterVisualFactory.MakeTransparentMat(new Color(0.95f, 0.78f, 0.25f, 0.32f), new Color(1f, 0.82f, 0.30f) * 0.7f);
            Material barMat1 = CharacterVisualFactory.MakeTransparentMat(new Color(0.95f, 0.22f, 0.20f, 0.32f), new Color(1f, 0.28f, 0.22f) * 0.7f);
            _barrier0 = BuildCountdownBarrier(arenaRoot.transform, SpawnPos0 + new Vector3(0f, 0f, 2.4f), barMat0, goldTrim, "CountdownBarrier_P1");
            _barrier1 = BuildCountdownBarrier(arenaRoot.transform, SpawnPos1 + new Vector3(0f, 0f, -2.4f), barMat1, goldTrim, "CountdownBarrier_P2");

            // 5. 4 Symmetric Tactical Stone Cover Pillars (create real LOS & flanking play!)
            Vector3[] pillarCoords =
            {
                new Vector3(-5.8f, 0f, -5.2f),
                new Vector3( 5.8f, 0f, -5.2f),
                new Vector3(-5.8f, 0f,  5.2f),
                new Vector3( 5.8f, 0f,  5.2f),
            };
            for (int i = 0; i < pillarCoords.Length; i++)
            {
                BuildTacticalCoverPillar(arenaRoot.transform, pillarCoords[i], pillarMat, goldTrim, darkIron, "ArenaPillar_" + i);
            }

            // 6. Octagonal Colosseum Perimeter Walls (radius = 15.0m, 8 walls + 8 corner watch-pillars + 8 fiery braziers)
            const float octRadius = 15.2f;
            const int sides = 8;
            float sideLen = 2f * octRadius * Mathf.Tan(Mathf.PI / sides) + 0.55f;
            const float wallH = 7.6f;

            var vfxMgr = Application.isPlaying ? VFXManager.EnsureInstance() : null;

            for (int s = 0; s < sides; s++)
            {
                float angleDeg = s * (360f / sides);
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 wallPos = dir * octRadius;
                Quaternion wallRot = Quaternion.Euler(0f, angleDeg, 0f);

                // Solid Gothic Colosseum Wall
                var wObj = CharacterVisualFactory.Prim(PrimitiveType.Cube, "OctWall_" + s, arenaRoot.transform,
                    wallPos + Vector3.up * (wallH * 0.5f), new Vector3(sideLen, wallH, 1.35f), wallMat, wallRot, keepCollider: true);
                var wRend = wObj.GetComponent<Renderer>();
                if (wRend != null)
                {
                    var wm = new Material(wallMat);
                    wm.mainTextureScale = new Vector2(4.2f, 2.2f);
                    if (wm.HasProperty("_BaseMap")) wm.SetTextureScale("_BaseMap", new Vector2(4.2f, 2.2f));
                    wRend.sharedMaterial = wm;
                }

                // Upper Stone Battlement Crenellations + Gold Trim Ledge
                CharacterVisualFactory.Prim(PrimitiveType.Cube, "OctTrim_" + s, arenaRoot.transform,
                    wallPos + Vector3.up * (wallH - 0.35f) - dir * 0.55f, new Vector3(sideLen, 0.28f, 0.35f), goldTrim, wallRot);
                CharacterVisualFactory.Prim(PrimitiveType.Cube, "OctBasePlinth_" + s, arenaRoot.transform,
                    wallPos + Vector3.up * 0.45f - dir * 0.65f, new Vector3(sideLen, 0.9f, 0.45f), darkIron, wallRot);

                // Tall Gothic Corner Buttress + Burning Brazier Bowl
                float cornerAng = (angleDeg + 22.5f) * Mathf.Deg2Rad;
                Vector3 cDir = new Vector3(Mathf.Sin(cornerAng), 0f, Mathf.Cos(cornerAng));
                Vector3 cornerPos = cDir * (octRadius * 1.04f);
                CharacterVisualFactory.Prim(PrimitiveType.Cube, "CornerButtress_" + s, arenaRoot.transform,
                    cornerPos + Vector3.up * (wallH * 0.55f), new Vector3(1.85f, wallH * 1.12f, 1.85f), pillarMat,
                    Quaternion.Euler(0f, angleDeg + 22.5f, 0f), keepCollider: true);

                Vector3 brazierPos = cDir * (octRadius - 1.35f);
                BuildArenaBrazier(arenaRoot.transform, brazierPos, darkIron, goldTrim, s % 2 == 0, vfxMgr, "Brazier_" + s);
            }

            // 7. Contested Center Soul Restoration Rune Beacon (activated at 30s into each round)
            BuildCenterRuneVisual(arenaRoot.transform, goldGlow, goldTrim);

            // 8. Dramatic Overhead Moonlit Key Light for sharp character silhouette readability
            var moonGo = new GameObject("ColosseumMoonKey");
            moonGo.transform.SetParent(arenaRoot.transform, false);
            moonGo.transform.position = new Vector3(0f, 16f, 0f);
            var ml = moonGo.AddComponent<Light>();
            ml.type = LightType.Point;
            ml.color = new Color(0.76f, 0.80f, 1.0f);
            ml.range = 42f;
            ml.intensity = 1.85f;
            ml.shadows = LightShadows.None;
        }

        private static void BuildSpawnPlatform(Transform parent, Vector3 pos, Material glowMat, Material trimMat, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "Pad", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(3.6f, 0.04f, 3.6f), trimMat);
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "Sigil", root.transform, new Vector3(0f, 0.045f, 0f), new Vector3(2.9f, 0.015f, 2.9f), glowMat);
        }

        private static GameObject BuildCountdownBarrier(Transform parent, Vector3 pos, Material energyMat, Material trimMat, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "EnergyWall", go.transform, new Vector3(0f, 1.7f, 0f), new Vector3(6.4f, 3.4f, 0.14f), energyMat, Quaternion.identity, keepCollider: true);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "PostL", go.transform, new Vector3(-3.2f, 1.7f, 0f), new Vector3(0.32f, 3.5f, 0.32f), trimMat);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "PostR", go.transform, new Vector3( 3.2f, 1.7f, 0f), new Vector3(0.32f, 3.5f, 0.32f), trimMat);
            return go;
        }

        private static void BuildTacticalCoverPillar(Transform parent, Vector3 pos, Material stoneMat, Material goldTrim, Material ironMat, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            // Solid base & column with collider (blocks arrows, spells & gives tactical melee cover)
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "Base", go.transform, new Vector3(0f, 0.38f, 0f), new Vector3(1.85f, 0.76f, 1.85f), ironMat, Quaternion.identity, keepCollider: true);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "Shaft", go.transform, new Vector3(0f, 3.2f, 0f), new Vector3(1.42f, 5.4f, 1.42f), stoneMat, Quaternion.identity, keepCollider: true);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "RingMid", go.transform, new Vector3(0f, 2.4f, 0f), new Vector3(1.60f, 0.24f, 1.60f), goldTrim);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "Capital", go.transform, new Vector3(0f, 6.0f, 0f), new Vector3(1.95f, 0.55f, 1.95f), stoneMat);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "CrownTrim", go.transform, new Vector3(0f, 6.32f, 0f), new Vector3(2.05f, 0.18f, 2.05f), goldTrim);
        }

        private static void BuildArenaBrazier(Transform parent, Vector3 pos, Material ironMat, Material goldTrim, bool withLight, VFXManager vfxMgr, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "Stand", go.transform, new Vector3(0f, 0.65f, 0f), new Vector3(0.55f, 0.65f, 0.55f), ironMat, Quaternion.identity, keepCollider: true);
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "Bowl", go.transform, new Vector3(0f, 1.38f, 0f), new Vector3(0.95f, 0.22f, 0.95f), goldTrim);

            if (withLight)
            {
                var lGo = new GameObject("BrazierLight");
                lGo.transform.SetParent(go.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
                var pl = lGo.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = new Color(1.0f, 0.56f, 0.24f);
                pl.range = 17f;
                pl.intensity = 2.65f;
                pl.shadows = LightShadows.None;
            }

            if (vfxMgr != null)
            {
                vfxMgr.SpawnLoopingVFX(VFXType.Env_TorchFire, go.transform, new Vector3(0f, 1.55f, 0f), Quaternion.identity, new Color(1f, 0.52f, 0.14f), 1.35f);
            }
        }

        private void BuildCenterRuneVisual(Transform parent, Material glowMat, Material trimMat)
        {
            _centerRuneVisual = new GameObject("CenterRestorationRune");
            _centerRuneVisual.transform.SetParent(parent, false);
            _centerRuneVisual.transform.position = Vector3.zero;

            CharacterVisualFactory.Prim(PrimitiveType.Cube, "CrystalCore", _centerRuneVisual.transform,
                new Vector3(0f, 1.25f, 0f), new Vector3(0.46f, 0.82f, 0.46f), glowMat, Quaternion.Euler(45f, 45f, 45f));
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "RuneHalo", _centerRuneVisual.transform,
                new Vector3(0f, 0.08f, 0f), new Vector3(3.4f, 0.02f, 3.4f), trimMat);

            var lGo = new GameObject("RuneLight");
            lGo.transform.SetParent(_centerRuneVisual.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            _centerRuneLight = lGo.AddComponent<Light>();
            _centerRuneLight.type = LightType.Point;
            _centerRuneLight.color = new Color(1f, 0.84f, 0.34f);
            _centerRuneLight.range = 9f;
            _centerRuneLight.intensity = 2.8f;
            _centerRuneLight.shadows = LightShadows.None;

            _centerRuneVisual.SetActive(false);
        }

        // =====================================================================
        // MATCH FLOW (HOST AUTHORITATIVE + CLIENT MIRROR)
        // =====================================================================
        private void BeginRound(int roundNum, bool isHostTrigger)
        {
            CurrentRound = roundNum;
            Phase = PvpDuelPhase.Countdown;
            PhaseTimer = CountdownDurationSec;
            _lastCountdownInt = -1;
            LastRoundWinnerSlot = -1;
            SetCenterRuneActive(false);
            _centerRuneCooldown = CenterRuneFirstDelay;

            ClearArenaEntities();

            if (Fighter0 != null)
            {
                Fighter0.ResetForPvpRound(SpawnPos0, 0f);
                Fighter0.MovementLocked = true;
            }
            if (Fighter1 != null)
            {
                Fighter1.ResetForPvpRound(SpawnPos1, 180f);
                Fighter1.MovementLocked = true;
            }

            SetBarriersActive(true);
            AlignCameraTowardOpponent();

            if (OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.UIBlockingCursor = false;

            _dw?.ShowBanner($"HIỆP {CurrentRound} / BO{BestOf} — CHUẨN BỊ CHIẾN ĐẤU!", 2.5f);
            GameAudio.I.PlayMusic(GameMusic.Boss);

            if (isHostTrigger) BroadcastPvpState();
            OnMatchStateChanged?.Invoke();
        }

        private void ClearArenaEntities()
        {
            var traps = FindObjectsOfType<PlacedTrap>();
            for (int i = 0; i < traps.Length; i++) Destroy(traps[i].gameObject);

            var projs = FindObjectsOfType<SkillProjectile>();
            for (int i = 0; i < projs.Length; i++) Destroy(projs[i].gameObject);

            for (int i = ActorUnit.AllUnits.Count - 1; i >= 0; i--)
            {
                var u = ActorUnit.AllUnits[i];
                if (u != null && u.IsSummon) Destroy(u.gameObject);
            }
        }

        private void AlignCameraTowardOpponent()
        {
            var cam = OrbitCamera3D.Instance;
            if (cam == null || _dw == null || _dw.LocalHero == null) return;
            cam.Yaw = (_dw.LocalHero == Fighter0) ? 0f : 180f;
            cam.Pitch = 20f;
        }

        private void SetBarriersActive(bool active)
        {
            if (_barrier0 != null) _barrier0.SetActive(active);
            if (_barrier1 != null) _barrier1.SetActive(active);
        }

        private void SetCenterRuneActive(bool active)
        {
            CenterRuneReady = active;
            if (_centerRuneVisual != null) _centerRuneVisual.SetActive(active);
        }

        private void Update()
        {
            if (Fighter0 == null || Fighter1 == null) return;

            float dt = Time.deltaTime;

            // Animate center Restoration Rune crystal
            if (CenterRuneReady && _centerRuneVisual != null)
            {
                var core = _centerRuneVisual.transform.Find("CrystalCore");
                if (core != null)
                {
                    core.Rotate(0f, 85f * dt, 0f, Space.World);
                    core.localPosition = new Vector3(0f, 1.25f + Mathf.Sin(Time.time * 3.2f) * 0.16f, 0f);
                }
            }

            // Clients passively animate countdown & timers from Host-synced state
            if (CoopDungeonSync.IsClient)
            {
                if (Phase == PvpDuelPhase.Countdown || Phase == PvpDuelPhase.Fighting)
                    PhaseTimer = Mathf.Max(0f, PhaseTimer - dt);
                return;
            }

            // HOST-AUTHORITATIVE STATE MACHINE
            _stateSyncTimer -= Time.unscaledDeltaTime;
            if (_stateSyncTimer <= 0f)
            {
                _stateSyncTimer = 0.25f;
                BroadcastPvpState();
            }

            switch (Phase)
            {
                case PvpDuelPhase.Countdown:
                    {
                        PhaseTimer -= dt;
                        int sec = Mathf.CeilToInt(PhaseTimer);
                        if (sec != _lastCountdownInt && sec >= 1 && sec <= 3)
                        {
                            _lastCountdownInt = sec;
                            GameAudio.I.PlaySfx(GameSfx.Click, 0.75f);
                        }
                        if (PhaseTimer <= 0f)
                        {
                            Phase = PvpDuelPhase.Fighting;
                            PhaseTimer = RoundDurationSec;
                            if (Fighter0 != null) Fighter0.MovementLocked = false;
                            if (Fighter1 != null) Fighter1.MovementLocked = false;
                            SetBarriersActive(false);
                            CharacterVisualFactory.SpawnBurst(SpawnPos0 + new Vector3(0f, 1.2f, 2.4f), new Color(1f, 0.82f, 0.3f), 2.5f, 0.35f);
                            CharacterVisualFactory.SpawnBurst(SpawnPos1 + new Vector3(0f, 1.2f, -2.4f), new Color(1f, 0.3f, 0.24f), 2.5f, 0.35f);
                            GameAudio.I.PlaySfx(GameSfx.BossRoar, 0.85f);
                            _dw?.ShowBanner("CHIẾN ĐẤU!", 1.8f);
                            BroadcastPvpState();
                            OnMatchStateChanged?.Invoke();
                        }
                        break;
                    }

                case PvpDuelPhase.Fighting:
                    {
                        PhaseTimer = Mathf.Max(0f, PhaseTimer - dt);

                        // Center Restoration Rune spawn & claim check
                        if (!CenterRuneReady)
                        {
                            _centerRuneCooldown -= dt;
                            if (_centerRuneCooldown <= 0f)
                            {
                                SetCenterRuneActive(true);
                                GameAudio.I.PlaySfx(GameSfx.LevelUp, 0.7f);
                                CharacterVisualFactory.SpawnBurst(Vector3.up * 0.8f, new Color(1f, 0.86f, 0.35f), 2.6f, 0.45f);
                                _dw?.ShowBanner("CỔ NGỮ HỒI PHỤC ĐÃ XUẤT HIỆN GIỮA ĐẤU TRƯỜNG!", 3.0f);
                                BroadcastPvpState();
                            }
                        }
                        else
                        {
                            CheckCenterRunePickup(Fighter0);
                            if (CenterRuneReady) CheckCenterRunePickup(Fighter1);
                        }

                        // Check KO or Timeout
                        bool f0Dead = Fighter0.IsDead || Fighter0.Hp <= 0.1f;
                        bool f1Dead = Fighter1.IsDead || Fighter1.Hp <= 0.1f;
                        if (f0Dead || f1Dead || PhaseTimer <= 0f)
                        {
                            int winSlot;
                            if (f0Dead && !f1Dead) winSlot = 1;
                            else if (f1Dead && !f0Dead) winSlot = 0;
                            else
                            {
                                float p0 = Fighter0.Hp / Mathf.Max(1f, Fighter0.MaxHp);
                                float p1 = Fighter1.Hp / Mathf.Max(1f, Fighter1.MaxHp);
                                winSlot = p0 >= p1 ? 0 : 1;
                            }
                            FinishRound(winSlot, byTimeout: !f0Dead && !f1Dead);
                        }
                        break;
                    }

                case PvpDuelPhase.RoundOver:
                    {
                        PhaseTimer -= dt;
                        if (PhaseTimer <= 0f)
                        {
                            if (Score0 >= WinsNeeded || Score1 >= WinsNeeded)
                            {
                                Phase = PvpDuelPhase.MatchOver;
                                MatchWinnerSlot = Score0 >= WinsNeeded ? 0 : 1;
                                if (OrbitCamera3D.Instance != null)
                                    OrbitCamera3D.Instance.UIBlockingCursor = true;
                                bool localWon = _dw != null && _dw.LocalHero != null && _dw.LocalHero.PartySlotIndex == MatchWinnerSlot;
                                GameAudio.I.PlayMusic(localWon ? GameMusic.Victory : GameMusic.Defeat);
                                BroadcastPvpState();
                                OnMatchStateChanged?.Invoke();
                            }
                            else
                            {
                                BeginRound(CurrentRound + 1, isHostTrigger: true);
                            }
                        }
                        break;
                    }
            }
        }

        private void CheckCenterRunePickup(ActorUnit f)
        {
            if (f == null || f.IsDead) return;
            Vector3 p = f.transform.position;
            p.y = 0f;
            if (p.magnitude <= 2.15f)
            {
                SetCenterRuneActive(false);
                _centerRuneCooldown = CenterRuneRespawnDelay;
                f.ReceiveHeal(f.MaxHp * 0.25f, f, true);
                f.Mana = Mathf.Min(f.MaxMana, f.Mana + f.MaxMana * 0.35f);
                f.AddShield(f.MaxHp * 0.15f);
                GameAudio.I.PlaySfx(GameSfx.Heal, 0.9f);
                CharacterVisualFactory.SpawnBurst(f.transform.position + Vector3.up, new Color(1f, 0.88f, 0.38f), 2.8f, 0.45f);
                _dw?.ShowBanner($"[{f.DisplayName}] ĐÃ CHIẾM CỔ NGỮ HỒI PHỤC (+25% HP / +15% KHIÊN)!", 3.2f);
                BroadcastPvpState();
            }
        }

        private void FinishRound(int winSlot, bool byTimeout)
        {
            Phase = PvpDuelPhase.RoundOver;
            PhaseTimer = RoundOverDurationSec;
            LastRoundWinnerSlot = winSlot;
            if (winSlot == 0) Score0++;
            else Score1++;

            if (Fighter0 != null) Fighter0.MovementLocked = true;
            if (Fighter1 != null) Fighter1.MovementLocked = true;

            ActorUnit winner = winSlot == 0 ? Fighter0 : Fighter1;
            string winName = winner != null ? winner.DisplayName : $"Đấu sĩ {winSlot + 1}";
            string cause = byTimeout ? "HẾT GIỜ (NHIỀU MÁU HƠN)" : "HẠ GỤC!";
            _dw?.ShowBanner($"{cause}  {winName} THẮNG HIỆP {CurrentRound}  ({Score0} — {Score1})", 3.4f);

            if (!byTimeout)
                CombatFeelManager.I.TriggerHitStop(0.14f, 0.12f);
            GameAudio.I.PlaySfx(GameSfx.LevelUp, 0.95f);

            BroadcastPvpState();
            OnMatchStateChanged?.Invoke();
        }

        public void RequestRematch()
        {
            if (CoopDungeonSync.IsClient)
            {
                CoopDungeonSync.Instance?.SendPvpRematchRequest();
                _dw?.ShowBanner("Đã gửi yêu cầu Tái Đấu tới Chủ phòng...", 2.5f);
                return;
            }
            StartFullRematchAsHost();
        }

        public void StartFullRematchAsHost()
        {
            if (CoopDungeonSync.IsClient) return;
            Score0 = 0;
            Score1 = 0;
            MatchWinnerSlot = -1;
            LastRoundWinnerSlot = -1;
            BeginRound(1, isHostTrigger: true);
        }

        private void BroadcastPvpState()
        {
            if (!LanRoomBridge.IsLanActive || !LanRoomBridge.I.IsHosting) return;
            CoopDungeonSync.Instance?.HostBroadcastPvpState(
                (int)Phase, CurrentRound, BestOf, Score0, Score1, PhaseTimer,
                Phase == PvpDuelPhase.MatchOver ? MatchWinnerSlot : LastRoundWinnerSlot,
                CenterRuneReady);
        }

        public void ApplyClientPvpState(int phaseInt, int round, int bestOf, int s0, int s1, float timer, int winnerSlot, bool runeReady)
        {
            PvpDuelPhase nextPhase = (PvpDuelPhase)Mathf.Clamp(phaseInt, 0, 3);
            bool phaseChanged = (nextPhase != Phase || round != CurrentRound);

            BestOf = Mathf.Clamp(bestOf <= 0 ? 3 : bestOf, 1, 5);
            Score0 = s0;
            Score1 = s1;
            PhaseTimer = timer;
            SetCenterRuneActive(runeReady);

            if (nextPhase == PvpDuelPhase.Countdown && phaseChanged)
            {
                BeginRound(round, isHostTrigger: false);
                PhaseTimer = timer;
            }
            else if (nextPhase == PvpDuelPhase.Fighting && phaseChanged)
            {
                Phase = PvpDuelPhase.Fighting;
                if (Fighter0 != null) Fighter0.MovementLocked = false;
                if (Fighter1 != null) Fighter1.MovementLocked = false;
                SetBarriersActive(false);
                GameAudio.I.PlaySfx(GameSfx.BossRoar, 0.85f);
                _dw?.ShowBanner("CHIẾN ĐẤU!", 1.8f);
            }
            else if (nextPhase == PvpDuelPhase.RoundOver && phaseChanged)
            {
                Phase = PvpDuelPhase.RoundOver;
                LastRoundWinnerSlot = winnerSlot;
                if (Fighter0 != null) Fighter0.MovementLocked = true;
                if (Fighter1 != null) Fighter1.MovementLocked = true;
                ActorUnit w = winnerSlot == 0 ? Fighter0 : Fighter1;
                string wName = w != null ? w.DisplayName : $"Đấu sĩ {winnerSlot + 1}";
                _dw?.ShowBanner($"HIỆP {CurrentRound}: {wName} CHIẾN THẮNG!  ({Score0} — {Score1})", 3.4f);
                GameAudio.I.PlaySfx(GameSfx.LevelUp, 0.9f);
            }
            else if (nextPhase == PvpDuelPhase.MatchOver && phaseChanged)
            {
                Phase = PvpDuelPhase.MatchOver;
                MatchWinnerSlot = winnerSlot;
                if (Fighter0 != null) Fighter0.MovementLocked = true;
                if (Fighter1 != null) Fighter1.MovementLocked = true;
                if (OrbitCamera3D.Instance != null)
                    OrbitCamera3D.Instance.UIBlockingCursor = true;
                bool localWon = _dw != null && _dw.LocalHero != null && _dw.LocalHero.PartySlotIndex == MatchWinnerSlot;
                GameAudio.I.PlayMusic(localWon ? GameMusic.Victory : GameMusic.Defeat);
            }
            else
            {
                Phase = nextPhase;
                CurrentRound = round;
                if (nextPhase == PvpDuelPhase.RoundOver) LastRoundWinnerSlot = winnerSlot;
                if (nextPhase == PvpDuelPhase.MatchOver) MatchWinnerSlot = winnerSlot;
            }

            OnMatchStateChanged?.Invoke();
        }
    }
}
