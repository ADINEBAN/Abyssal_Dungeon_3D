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

        public ActorUnit Fighter0 => Team0Fighters.Count > 0 ? Team0Fighters[0] : null;
        public ActorUnit Fighter1 => Team1Fighters.Count > 0 ? Team1Fighters[0] : null;
        public readonly List<ActorUnit> Team0Fighters = new List<ActorUnit>(2);
        public readonly List<ActorUnit> Team1Fighters = new List<ActorUnit>(2);
        public bool Is2v2 => Team0Fighters.Count > 1 || Team1Fighters.Count > 1;

        public event Action OnMatchStateChanged;

        public static readonly Vector3 SpawnPos0 = new Vector3(0f, 0f, -10.2f);
        public static readonly Vector3 SpawnPos1 = new Vector3(0f, 0f, 10.2f);
        public static readonly Vector3[] SpawnPos2v2Team0 = { new Vector3(-2.15f, 0f, -10.2f), new Vector3(2.15f, 0f, -10.2f) };
        public static readonly Vector3[] SpawnPos2v2Team1 = { new Vector3(-2.15f, 0f, 10.2f), new Vector3(2.15f, 0f, 10.2f) };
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
        private bool _brazierVfxAttached;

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
            var t0 = new List<ActorUnit>(1);
            var t1 = new List<ActorUnit>(1);
            if (f0 != null) t0.Add(f0);
            if (f1 != null) t1.Add(f1);
            InitializeArena(dw, t0, t1);
        }

        public void InitializeArena(DungeonWorldBuilder dw, List<ActorUnit> team0, List<ActorUnit> team1)
        {
            _dw = dw;
            Team0Fighters.Clear();
            Team1Fighters.Clear();
            if (team0 != null) for (int i = 0; i < team0.Count; i++) if (team0[i] != null) Team0Fighters.Add(team0[i]);
            if (team1 != null) for (int i = 0; i < team1.Count; i++) if (team1[i] != null) Team1Fighters.Add(team1[i]);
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

        public string GetTeamDisplayName(int teamIdx)
        {
            var list = teamIdx == 0 ? Team0Fighters : Team1Fighters;
            if (list.Count <= 0) return teamIdx == 0 ? "ĐỘI XANH" : "ĐỘI ĐỎ";
            if (!Is2v2) return list[0] != null ? list[0].DisplayName : $"Đấu sĩ {teamIdx + 1}";
            return teamIdx == 0 ? "ĐỘI XANH" : "ĐỘI ĐỎ";
        }

        public string GetTeamRosterLine(int teamIdx)
        {
            var list = teamIdx == 0 ? Team0Fighters : Team1Fighters;
            if (list.Count == 0) return "";
            var names = new List<string>(list.Count);
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null) names.Add(list[i].DisplayName);
            return string.Join(" & ", names);
        }

        public int GetTeamAliveCount(int teamIdx)
        {
            var list = teamIdx == 0 ? Team0Fighters : Team1Fighters;
            int alive = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && !list[i].IsDead && list[i].Hp > 0.1f) alive++;
            return alive;
        }

        private static bool AreAllDead(List<ActorUnit> list)
        {
            if (list == null || list.Count == 0) return true;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && !list[i].IsDead && list[i].Hp > 0.1f) return false;
            return true;
        }

        private static float GetTeamHpRatio(List<ActorUnit> list)
        {
            if (list == null || list.Count == 0) return 0f;
            float hpSum = 0f, maxSum = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                hpSum += u.IsDead ? 0f : Mathf.Max(0f, u.Hp);
                maxSum += Mathf.Max(1f, u.MaxHp);
            }
            return hpSum / Mathf.Max(1f, maxSum);
        }

        private void SetAllFightersMovementLocked(bool locked)
        {
            for (int i = 0; i < Team0Fighters.Count; i++) if (Team0Fighters[i] != null) Team0Fighters[i].MovementLocked = locked;
            for (int i = 0; i < Team1Fighters.Count; i++) if (Team1Fighters[i] != null) Team1Fighters[i].MovementLocked = locked;
        }

        public GameObject BuildGeometryForPrebake()
        {
            _isPrebaked = true;
            BuildGothicColosseumGeometry();
            return _arenaRoot;
        }

        private void AttachRuntimeArenaBrazierVfx()
        {
            if (_brazierVfxAttached || !Application.isPlaying || _arenaRoot == null) return;
            _brazierVfxAttached = true;
            var vfxMgr = VFXManager.EnsureInstance();
            if (vfxMgr == null) return;
            // Attach lightweight fire VFX only to the 4 lit braziers (cuts GPU particle load by 75% in 2v2!)
            for (int i = 0; i < 8; i += 2)
            {
                Transform b = _arenaRoot.transform.Find("Brazier_" + i);
                if (b == null) continue;
                vfxMgr.SpawnLoopingVFX(VFXType.Env_BrazierFire, b, new Vector3(0f, 1.56f, 0f), Quaternion.identity, new Color(1.0f, 0.56f, 0.24f), 0.85f);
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
            Material emeraldGlow = PbrMaterialLibrary.AbyssalCrystal(new Color(0.16f, 0.84f, 0.36f), new Color(0.28f, 0.96f, 0.48f), 2.2f);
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

            // 3. North & South Starting Platforms (Team 0 Green South, Team 1 Crimson North)
            BuildSpawnPlatform(arenaRoot.transform, SpawnPos0, emeraldGlow, goldTrim, "SpawnDais_South_P1");
            BuildSpawnPlatform(arenaRoot.transform, SpawnPos1, crimsonGlow, goldTrim, "SpawnDais_North_P2");

            // 4. Countdown Force Barriers (translucent emerald-crimson gates released at FIGHT!)
            Material barMat0 = CharacterVisualFactory.MakeTransparentMat(new Color(0.20f, 0.86f, 0.40f, 0.32f), new Color(0.28f, 0.95f, 0.46f) * 0.7f);
            Material barMat1 = CharacterVisualFactory.MakeTransparentMat(new Color(0.95f, 0.20f, 0.20f, 0.32f), new Color(1f, 0.28f, 0.22f) * 0.7f);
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

            bool is2v2 = Is2v2;
            for (int i = 0; i < Team0Fighters.Count; i++)
            {
                var f = Team0Fighters[i];
                if (f == null) continue;
                Vector3 sp = is2v2 ? SpawnPos2v2Team0[Mathf.Clamp(i, 0, 1)] : SpawnPos0;
                f.ResetForPvpRound(sp, 0f);
                f.MovementLocked = true;
            }
            for (int i = 0; i < Team1Fighters.Count; i++)
            {
                var f = Team1Fighters[i];
                if (f == null) continue;
                Vector3 sp = is2v2 ? SpawnPos2v2Team1[Mathf.Clamp(i, 0, 1)] : SpawnPos1;
                f.ResetForPvpRound(sp, 180f);
                f.MovementLocked = true;
            }

            SetBarriersActive(true);
            AlignCameraTowardOpponent();

            if (OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.UIBlockingCursor = false;

            string modeLbl = is2v2 ? "ĐẤU ĐỘI 2v2" : "SOLO 1v1";
            _dw?.ShowBanner($"{modeLbl} • HIỆP {CurrentRound} / BO{BestOf} — HỒI MÁU TỐI ĐA 3 LẦN/HIỆP!", 2.8f);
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
            cam.Yaw = (_dw.LocalHero.CombatFaction == 0) ? 0f : 180f;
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
            if (Team0Fighters.Count == 0 || Team1Fighters.Count == 0) return;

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
                            SetAllFightersMovementLocked(false);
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
                            for (int i = 0; i < Team0Fighters.Count && CenterRuneReady; i++)
                                CheckCenterRunePickup(Team0Fighters[i]);
                            for (int i = 0; i < Team1Fighters.Count && CenterRuneReady; i++)
                                CheckCenterRunePickup(Team1Fighters[i]);
                        }

                        // Check Team Elimination or Timeout
                        bool t0Dead = AreAllDead(Team0Fighters);
                        bool t1Dead = AreAllDead(Team1Fighters);
                        if (t0Dead || t1Dead || PhaseTimer <= 0f)
                        {
                            int winTeam;
                            if (t0Dead && !t1Dead) winTeam = 1;
                            else if (t1Dead && !t0Dead) winTeam = 0;
                            else
                            {
                                float p0 = GetTeamHpRatio(Team0Fighters);
                                float p1 = GetTeamHpRatio(Team1Fighters);
                                winTeam = p0 >= p1 ? 0 : 1;
                            }
                            FinishRound(winTeam, byTimeout: !t0Dead && !t1Dead);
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
                                bool localWon = _dw != null && _dw.LocalHero != null && _dw.LocalHero.CombatFaction == MatchWinnerSlot;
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
                bool healedHp = f.PvpHealsRemaining > 0 && f.TryConsumePvpHealCharge(showWarning: false);
                if (healedHp)
                    f.ReceiveHeal(f.MaxHp * 0.25f, f, true);
                f.Mana = Mathf.Min(f.MaxMana, f.Mana + f.MaxMana * 0.35f);
                f.AddShield(f.MaxHp * 0.15f);
                GameAudio.I.PlaySfx(GameSfx.Heal, 0.9f);
                CharacterVisualFactory.SpawnBurst(f.transform.position + Vector3.up, new Color(1f, 0.88f, 0.38f), 2.8f, 0.45f);
                string runeMsg = healedHp
                    ? $"[{f.DisplayName}] CHIẾM CỔ NGỮ (+25% HP / +15% KHIÊN — Còn {f.PvpHealsRemaining}/3 lượt hồi)!"
                    : $"[{f.DisplayName}] CHIẾM CỔ NGỮ (+15% KHIÊN & MANA — Đã hết 3/3 lượt hồi HP)!";
                _dw?.ShowBanner(runeMsg, 3.2f);
                BroadcastPvpState();
            }
        }

        private void FinishRound(int winTeam, bool byTimeout)
        {
            Phase = PvpDuelPhase.RoundOver;
            PhaseTimer = RoundOverDurationSec;
            LastRoundWinnerSlot = winTeam;
            if (winTeam == 0) Score0++;
            else Score1++;

            SetAllFightersMovementLocked(true);

            string winName = GetTeamDisplayName(winTeam);
            string cause = byTimeout ? "HẾT GIỜ (NHIỀU MÁU HƠN)" : (Is2v2 ? "QUÉT SẠCH ĐỐI THỦ!" : "HẠ GỤC!");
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
                SetAllFightersMovementLocked(false);
                SetBarriersActive(false);
                GameAudio.I.PlaySfx(GameSfx.BossRoar, 0.85f);
                _dw?.ShowBanner("CHIẾN ĐẤU!", 1.8f);
            }
            else if (nextPhase == PvpDuelPhase.RoundOver && phaseChanged)
            {
                Phase = PvpDuelPhase.RoundOver;
                LastRoundWinnerSlot = winnerSlot;
                SetAllFightersMovementLocked(true);
                string wName = GetTeamDisplayName(winnerSlot);
                _dw?.ShowBanner($"HIỆP {CurrentRound}: {wName} CHIẾN THẮNG!  ({Score0} — {Score1})", 3.4f);
                GameAudio.I.PlaySfx(GameSfx.LevelUp, 0.9f);
            }
            else if (nextPhase == PvpDuelPhase.MatchOver && phaseChanged)
            {
                Phase = PvpDuelPhase.MatchOver;
                MatchWinnerSlot = winnerSlot;
                SetAllFightersMovementLocked(true);
                if (OrbitCamera3D.Instance != null)
                    OrbitCamera3D.Instance.UIBlockingCursor = true;
                bool localWon = _dw != null && _dw.LocalHero != null && _dw.LocalHero.CombatFaction == MatchWinnerSlot;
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
