using System;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    /// <summary>
    /// Phase 6: Seeded Deterministic Dungeon Layout & Pacing Generator + Environmental Events.
    /// Follows `level-design` (sawtooth tension/rest pacing curve) and `procedural-gen` (seeded RNG + graph reachability validation).
    /// </summary>
    public static class ProceduralDungeonGenerator
    {
        public struct RoomNodeSpec
        {
            public int index;
            public RoomType type;
            public DungeonBiome biome;
            public float width;
            public float length;
            public float wallHeight;
            public bool isSideBranch;
            public int branchFromIndex;
            public bool coolArcaneAccent;
            public float tensionTarget;
            public bool hasEnvironmentalEvent;
            public string eventTitle;
        }

        /// <summary>
        /// Generates a deterministic 8-room (7-purpose) Ancient Gothic Cathedral dungeon graph:
        /// Main critical path (0 Entrance -> 1 Combat Hub -> 3 Puzzle -> 4 Elite -> 5 MiniBoss -> 6 Combat -> 7 Boss Arena)
        /// PLUS an East-branching side path (1 Combat Hub -> East Vaulted Corridor -> 2 Treasure Vault).
        /// Validates full graph reachability (main + branch) via BFS.
        /// </summary>
        public static RoomNodeSpec[] GenerateSeededDungeon(int floor, int seedOffset, out bool graphValid)
        {
            int seed = (floor * 7919) ^ (seedOffset * 104729) ^ 0x5A17C3;
            var rng = new System.Random(seed);

            // Distinct widths, lengths, ceiling heights, and warm/cool lighting across all 7 purposeful zones
            var specs = new RoomNodeSpec[]
            {
                new RoomNodeSpec
                {
                    index = 0, type = RoomType.Entrance, biome = DungeonBiome.ForgottenTemple,
                    width = 20f, length = 18f, wallHeight = 7.8f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = true,
                    tensionTarget = 0.10f, hasEnvironmentalEvent = false, eventTitle = ""
                },
                new RoomNodeSpec
                {
                    index = 1, type = RoomType.Combat, biome = DungeonBiome.AncientDungeon,
                    width = 24f + rng.Next(0, 2) * 2f, length = 24f, wallHeight = 7.2f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = false,
                    tensionTarget = 0.50f, hasEnvironmentalEvent = true, eventTitle = "Tế Đàn Huyết Nguyệt"
                },
                new RoomNodeSpec
                {
                    index = 2, type = RoomType.Treasure, biome = DungeonBiome.ForgottenTemple,
                    width = 16f, length = 16f, wallHeight = 6.8f,
                    isSideBranch = true, branchFromIndex = 1, coolArcaneAccent = true,
                    tensionTarget = 0.35f, hasEnvironmentalEvent = false, eventTitle = "Hầm Bảo Vật Cổ"
                },
                new RoomNodeSpec
                {
                    index = 3, type = RoomType.Puzzle, biome = DungeonBiome.AbyssalCave,
                    width = 24f, length = 22f, wallHeight = 7.8f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = true,
                    tensionTarget = 0.48f, hasEnvironmentalEvent = false, eventTitle = "Ấn Phong Cổ Tự"
                },
                new RoomNodeSpec
                {
                    index = 4, type = RoomType.Elite, biome = DungeonBiome.UndergroundFortress,
                    width = 28f, length = 26f, wallHeight = 8.2f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = false,
                    tensionTarget = 0.85f, hasEnvironmentalEvent = true, eventTitle = "Lõi Năng Lượng Cổ Đại"
                },
                new RoomNodeSpec
                {
                    index = 5, type = RoomType.MiniBoss, biome = DungeonBiome.CrystalChamber,
                    width = 28f, length = 26f, wallHeight = 8.6f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = true,
                    tensionTarget = 0.90f, hasEnvironmentalEvent = false, eventTitle = ""
                },
                new RoomNodeSpec
                {
                    index = 6, type = RoomType.Combat, biome = DungeonBiome.CursedForest,
                    width = 26f, length = 24f, wallHeight = 7.6f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = false,
                    tensionTarget = 0.68f, hasEnvironmentalEvent = true, eventTitle = "Giếng Hồn Vực Thẳm"
                },
                new RoomNodeSpec
                {
                    index = 7, type = RoomType.Boss, biome = DungeonBiome.BossArena,
                    width = 36f, length = 36f, wallHeight = 9.4f,
                    isSideBranch = false, branchFromIndex = -1, coolArcaneAccent = true,
                    tensionTarget = 1.00f, hasEnvironmentalEvent = false, eventTitle = ""
                }
            };

            graphValid = ValidateDungeonGraphReachability(specs);
            return specs;
        }

        /// <summary>
        /// Validates that every room (both main critical path and side-branch Treasure Room) is reachable from Entrance (0) via BFS.
        /// </summary>
        public static bool ValidateDungeonGraphReachability(RoomNodeSpec[] specs)
        {
            if (specs == null || specs.Length < 2) return false;
            var adj = new List<int>[specs.Length];
            for (int i = 0; i < specs.Length; i++) adj[i] = new List<int>();

            int prevMain = -1;
            for (int i = 0; i < specs.Length; i++)
            {
                if (specs[i].isSideBranch && specs[i].branchFromIndex >= 0 && specs[i].branchFromIndex < specs.Length)
                {
                    adj[specs[i].branchFromIndex].Add(i);
                    adj[i].Add(specs[i].branchFromIndex);
                }
                else
                {
                    if (prevMain >= 0)
                    {
                        adj[prevMain].Add(i);
                        adj[i].Add(prevMain);
                    }
                    prevMain = i;
                }
            }

            var visited = new bool[specs.Length];
            var queue = new Queue<int>();
            queue.Enqueue(0);
            visited[0] = true;
            int reached = 0;

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                reached++;
                foreach (int nb in adj[cur])
                {
                    if (!visited[nb])
                    {
                        visited[nb] = true;
                        queue.Enqueue(nb);
                    }
                }
            }
            return reached == specs.Length && visited[specs.Length - 1];
        }

        public static bool ValidateDungeonGraphReachability(int roomCount) => roomCount >= 2;
    }

    /// <summary>
    /// Interactive Environmental Event in Dungeon rooms (e.g., Blood Moon Altar, Ancient Energy Core, Abyssal Soul Well).
    /// Interacting triggers an arcane shockwave + optional ambush guardian and grants Party Buffs + Rare/Epic Loot.
    /// </summary>
    public class WorldEnvironmentalEvent : MonoBehaviour, IWorldInteractable
    {
        public Vector3 Position => transform.position;
        public float InteractRadius => 3.2f;
        public bool Completed { get; private set; }

        private string _eventName;
        private int _roomIndex;
        private Transform _floatingCore;
        private Light _eventLight;
        private GameObject _idleRunesVfx;
        private GameObject _idleEnergyVfx;
        private Color _themeCol;

        public static WorldEnvironmentalEvent Create(Transform parent, Vector3 pos, string eventName, int roomIndex)
        {
            var go = new GameObject($"EnvEvent_{roomIndex}_{eventName}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            Color themeCol = roomIndex == 1
                ? new Color(0.95f, 0.22f, 0.32f)
                : (roomIndex == 2 ? new Color(0.25f, 0.78f, 1.0f) : new Color(0.72f, 0.28f, 1.0f));

            var stoneMat = PbrMaterialLibrary.GothicStone(new Color(0.52f, 0.48f, 0.62f));
            var crystalMat = PbrMaterialLibrary.AbyssalCrystal(themeCol, themeCol * 1.3f, 3.2f);

            ObjMeshLoader.SpawnPiece("RunicPillarAltar", go.transform, Vector3.zero, Quaternion.identity, new Vector3(1.1f, 0.85f, 1.1f), stoneMat, addBoxCollider: true);
            var core = ObjMeshLoader.SpawnPiece("Equip_Amulet_Talisman", go.transform, new Vector3(0f, 1.75f, 0f), Quaternion.identity, Vector3.one * 2.2f, crystalMat, addBoxCollider: false);

            var lightGo = new GameObject("EventLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = themeCol;
            l.range = 8.5f;
            l.intensity = 2.2f;

            var ev = go.AddComponent<WorldEnvironmentalEvent>();
            ev._eventName = string.IsNullOrEmpty(eventName) ? "Tế Đàn Cổ Đại" : eventName;
            ev._roomIndex = roomIndex;
            ev._floatingCore = core.transform;
            ev._eventLight = l;
            ev._themeCol = themeCol;

            if (Application.isPlaying)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    ev._idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, go.transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity, themeCol, 0.95f);
                    ev._idleEnergyVfx = mgr.SpawnLoopingVFX(VFXType.Env_MagicalEnergy, go.transform, new Vector3(0f, 0.6f, 0f), Quaternion.identity, themeCol, 0.9f);
                }
            }

            HeroPlayerInput.Interactables.Add(ev);
            return ev;
        }

        private void Update()
        {
            if (_floatingCore != null && !Completed)
            {
                _floatingCore.localPosition = new Vector3(0f, 1.75f + Mathf.Sin(Time.time * 3.2f) * 0.12f, 0f);
                _floatingCore.Rotate(0f, 75f * Time.deltaTime, 0f, Space.World);
            }
        }

        public bool CanInteract() => !Completed;
        public string GetPrompt() => $"[F] Kích hoạt Sự Kiện: {_eventName} (Thử thách & Buff Tổ Đội)";

        public void Interact(ActorUnit user)
        {
            if (Completed) return;
            Completed = true;

            if (_eventLight != null) _eventLight.intensity = 0.5f;
            if (_floatingCore != null) _floatingCore.localScale *= 0.65f;

            var mgr = VFXManager.EnsureInstance();
            if (mgr != null)
            {
                if (_idleRunesVfx != null) { mgr.ReleaseVFX(VFXType.Env_FloatingRunes, _idleRunesVfx); _idleRunesVfx = null; }
                if (_idleEnergyVfx != null) { mgr.ReleaseVFX(VFXType.Env_MagicalEnergy, _idleEnergyVfx); _idleEnergyVfx = null; }
                mgr.SpawnVFX(VFXType.Env_AncientAltarActivation, transform.position, Quaternion.identity, 2.2f, _themeCol, null, 1.0f);
                mgr.SpawnVFX(VFXType.Env_GroundDustBurst, transform.position + Vector3.up * 0.05f, Quaternion.identity, 1.6f, null, null, 0.9f);
            }

            GameAudio.I.PlaySfx(GameSfx.Heal, 1f);
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up * 1.4f, new Color(1f, 0.65f, 0.22f), 4.2f, 0.65f);

            var dw = DungeonWorldBuilder.Instance;
            if (dw != null)
            {
                // Grant Party-wide Haste + Shield + Empower buff
                foreach (var h in dw.PartyUnits)
                {
                    if (h != null && !h.IsDead)
                    {
                        h.AddShield(h.MaxHp * 0.25f);
                        h.ApplyStatus(StatusType.Rage, 14f, 0.25f, user);
                        h.ReceiveHeal(h.MaxHp * 0.25f, user);
                        CharacterVisualFactory.SpawnFloatingText(h.transform.position + Vector3.up * 2.3f,
                            $"PHƯỚC LÀNH {_eventName.ToUpper()}!", new Color(1f, 0.86f, 0.32f), 1.05f);
                    }
                }

                int floor = GameSession.I.Profile.selectedFloor;
                dw.AwardExpAndGold(60 * floor, 55 * floor);
                EquipItem reward = LootRoller.RollItem(floor, 2, 0.35f);
                LootOrbPickup.Spawn(transform.position + new Vector3(0f, 0f, -1.1f), reward);
                dw.ShowBanner($"SỰ KIỆN HOÀN TẤT: {_eventName} — Toàn đội nhận Lá Chắn, Tốc Độ & Trang Bị Hiếm!", 3.6f);
            }
        }
    }

    /// <summary>
    /// Ancient Gothic Dark Fantasy arcane energy conduit connecting activated Rune Pillars
    /// up to the North Gate archway keystone in the Puzzle Room.
    /// Multi-layered URP additive beam: arched Bezier core + scrolling runes, spiraling plasma tendril,
    /// Bezier-guided flowing gold sparks, billboard endpoint flares, ignite sweep & room-clear dissolve.
    /// </summary>
    public class RuneSealEnergyBeam : MonoBehaviour
    {
        private const int CoreSegments = 28;
        private const int HelixSegments = 36;
        private const int MaxSparks = 16;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int PropTileU = Shader.PropertyToID("_TileU");
        private static readonly int PropFlowSpeed = Shader.PropertyToID("_FlowSpeed");
        private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
        private static readonly int PropCoreSharpness = Shader.PropertyToID("_CoreSharpness");
        private static readonly int PropHaloPower = Shader.PropertyToID("_HaloPower");
        private static readonly int PropRuneStrength = Shader.PropertyToID("_RuneStrength");
        private static readonly int PropReveal = Shader.PropertyToID("_Reveal");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");
        private static readonly int PropSurge = Shader.PropertyToID("_Surge");

        private static Shader _cachedBeamShader;
        private static Shader _cachedEnvAdditiveShader;
        private static Texture2D _cachedRuneTex;
        private static Texture2D _cachedFlareTex;
        private static Texture2D _cachedSparkTex;
        private static Material _cachedFlareMat;
        private static Material _cachedSparkMat;

        private Vector3 _start;
        private Vector3 _end;
        private Vector3 _baseControl;
        private Vector3 _axisRight;
        private Vector3 _axisUp;
        private float _dist;
        private float _phase;
        private float _age;
        private float _igniteDuration = 0.52f;
        private float _reveal;
        private float _surge;
        private bool _arrived;

        private bool _dissipating;
        private float _dissipateHoldTimer;
        private float _dissipateProgress;
        private bool _shatterBurstPlayed;

        private LineRenderer _coreLine;
        private LineRenderer _helixLine;
        private Material _coreMat;
        private Material _helixMat;
        private Transform _startFlare;
        private Transform _endFlare;
        private ParticleSystem _sparks;

        // Zero-GC pre-allocated buffers for Update()
        private readonly Vector3[] _corePoints = new Vector3[CoreSegments];
        private readonly Vector3[] _helixPoints = new Vector3[HelixSegments];
        private readonly ParticleSystem.Particle[] _sparkBuf = new ParticleSystem.Particle[MaxSparks];

        public static RuneSealEnergyBeam SpawnConnectorBeam(Transform parent, Vector3 fromPos, Vector3 toPos, Color color)
        {
            // Anchor from the floating crystal cluster atop WorldRunePillar (y ~ 2.12m)
            // up into the Gothic archway keystone lock above the Iron Portcullis (y ~ 3.85m).
            Vector3 start = fromPos + Vector3.up * 2.12f;
            Vector3 end = toPos + Vector3.up * 3.85f;
            Vector3 diff = end - start;
            float dist = diff.magnitude;
            if (dist < 0.25f) return null;

            var root = new GameObject("RuneSealArcaneBeam");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = start;

            var beam = root.AddComponent<RuneSealEnergyBeam>();
            beam.Initialize(start, end, color);
            return beam;
        }

        /// <summary>
        /// Triggers the climactic golden seal-shatter surge and smooth fiery dissolve once the Puzzle Room clears.
        /// </summary>
        public void BeginDissipate(float holdDelay = 0.50f)
        {
            if (_dissipating) return;
            _dissipating = true;
            _dissipateHoldTimer = Mathf.Max(0.15f, holdDelay);
        }

        private void Initialize(Vector3 start, Vector3 end, Color color)
        {
            _start = start;
            _end = end;
            _dist = Vector3.Distance(start, end);
            _phase = UnityEngine.Random.Range(0f, 6.283f);

            // Graceful Gothic cathedral arch control point (lifted overhead + subtle outward bow for side pillars)
            Vector3 mid = (start + end) * 0.5f;
            float archLift = Mathf.Clamp(_dist * 0.145f, 0.90f, 1.95f);
            float lateralX = start.x - end.x;
            float sideBow = Mathf.Abs(lateralX) > 0.75f
                ? Mathf.Sign(lateralX) * Mathf.Clamp(_dist * 0.075f, 0.32f, 0.90f)
                : 0f;
            _baseControl = new Vector3(mid.x + sideBow, Mathf.Max(start.y, end.y) + archLift, mid.z);

            Vector3 fwd = (end - start).normalized;
            _axisRight = Vector3.Cross(Vector3.up, fwd);
            if (_axisRight.sqrMagnitude < 0.001f) _axisRight = Vector3.right;
            else _axisRight.Normalize();
            _axisUp = Vector3.Cross(fwd, _axisRight).normalized;

            EnsureSharedAssets();

            // 1. Primary Arched Core + Runic Veil Ribbon
            _coreMat = CreateBeamMaterial(color, isHelix: false, _dist);
            _coreLine = CreateRibbon("CoreEnergyRibbon", CoreSegments, _coreMat, BuildCoreWidthCurve());

            // 2. Spiraling Arcane Plasma Filament (3D volumetric silhouette from every angle)
            _helixMat = CreateBeamMaterial(color, isHelix: true, _dist);
            _helixLine = CreateRibbon("HelixArcaneFilament", HelixSegments, _helixMat, BuildHelixWidthCurve());

            // 3. Soft Billboard Endpoint Glow Flares (zero hard cutoffs at crystal & archway keystone)
            _startFlare = CreateEndpointFlare("CrystalOriginFlare", _start, 0.92f);
            _endFlare = CreateEndpointFlare("GateKeystoneFlare", _end, 0.01f);

            // 4. Bezier-Guided Flowing Golden Sparks (skipped when secondary sparks are disabled on Low quality)
            var rules = VfxQualitySystem.CurrentRules;
            bool spawnSparks = rules.enableSecondarySparks && rules.qualityLevel != VfxQualityOption.Low;
            if (spawnSparks)
                _sparks = CreateBezierSparkSystem(color);

            UpdateGeometry(0f, 1f);
        }

        private static void EnsureSharedAssets()
        {
            if (_cachedBeamShader == null)
            {
                _cachedBeamShader = Resources.Load<Shader>("Shaders/AbyssalRuneBeam");
                if (_cachedBeamShader == null) _cachedBeamShader = Shader.Find("AbyssalDungeon/RuneBeam");
            }
            if (_cachedEnvAdditiveShader == null)
            {
                _cachedEnvAdditiveShader = Resources.Load<Shader>("Shaders/AbyssalEnvAdditive");
                if (_cachedEnvAdditiveShader == null) _cachedEnvAdditiveShader = Shader.Find("AbyssalDungeon/EnvAdditive");
                if (_cachedEnvAdditiveShader == null) _cachedEnvAdditiveShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            }
            if (_cachedRuneTex == null)
                _cachedRuneTex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_WpnRuneStreak");
            if (_cachedFlareTex == null)
                _cachedFlareTex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_StarFlare");
            if (_cachedSparkTex == null)
                _cachedSparkTex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_EmberSpark");

            if (_cachedFlareMat == null && _cachedEnvAdditiveShader != null)
            {
                _cachedFlareMat = new Material(_cachedEnvAdditiveShader)
                {
                    name = "M_RuneBeam_EndpointFlare",
                    enableInstancing = true
                };
                if (_cachedFlareTex != null) _cachedFlareMat.SetTexture("_MainTex", _cachedFlareTex);
                if (_cachedFlareMat.HasProperty("_CoreColor"))
                    _cachedFlareMat.SetColor("_CoreColor", new Color(2.5f, 2.2f, 1.45f, 1f));
                if (_cachedFlareMat.HasProperty("_OuterColor"))
                    _cachedFlareMat.SetColor("_OuterColor", new Color(1.45f, 0.78f, 0.16f, 1f));
                if (_cachedFlareMat.HasProperty("_Intensity")) _cachedFlareMat.SetFloat("_Intensity", 1.25f);
                if (_cachedFlareMat.HasProperty("_RadialFade")) _cachedFlareMat.SetFloat("_RadialFade", 1.0f);
                if (_cachedFlareMat.HasProperty("_FadeEnds")) _cachedFlareMat.SetFloat("_FadeEnds", 0.0f);
                if (_cachedFlareMat.HasProperty("_PulseSpeed")) _cachedFlareMat.SetFloat("_PulseSpeed", 4.5f);
            }

            if (_cachedSparkMat == null && _cachedEnvAdditiveShader != null)
            {
                _cachedSparkMat = new Material(_cachedEnvAdditiveShader)
                {
                    name = "M_RuneBeam_Sparks",
                    enableInstancing = true
                };
                if (_cachedSparkTex != null) _cachedSparkMat.SetTexture("_MainTex", _cachedSparkTex);
                if (_cachedSparkMat.HasProperty("_CoreColor"))
                    _cachedSparkMat.SetColor("_CoreColor", new Color(2.6f, 2.35f, 1.55f, 1f));
                if (_cachedSparkMat.HasProperty("_OuterColor"))
                    _cachedSparkMat.SetColor("_OuterColor", new Color(1.5f, 0.75f, 0.14f, 1f));
                if (_cachedSparkMat.HasProperty("_Intensity")) _cachedSparkMat.SetFloat("_Intensity", 1.35f);
                if (_cachedSparkMat.HasProperty("_RadialFade")) _cachedSparkMat.SetFloat("_RadialFade", 1.0f);
                if (_cachedSparkMat.HasProperty("_FadeEnds")) _cachedSparkMat.SetFloat("_FadeEnds", 0.0f);
                if (_cachedSparkMat.HasProperty("_PulseSpeed")) _cachedSparkMat.SetFloat("_PulseSpeed", 0.0f);
            }
        }

        private static Material CreateBeamMaterial(Color baseCol, bool isHelix, float dist)
        {
            Shader sh = _cachedBeamShader != null ? _cachedBeamShader : _cachedEnvAdditiveShader;
            if (sh == null) sh = Shader.Find("Sprites/Default");

            var mat = new Material(sh) { name = isHelix ? "M_RuneBeam_Helix" : "M_RuneBeam_Core" };
            if (_cachedRuneTex != null && mat.HasProperty(PropMainTex))
                mat.SetTexture(PropMainTex, _cachedRuneTex);

            if (mat.HasProperty(PropCoreColor))
            {
                if (!isHelix)
                {
                    mat.SetColor(PropCoreColor, new Color(2.55f, 2.30f, 1.62f, 1f));
                    mat.SetColor(PropMidColor, new Color(baseCol.r * 1.75f, baseCol.g * 1.32f, baseCol.b * 0.95f, 1f));
                    mat.SetColor(PropOuterColor, new Color(baseCol.r * 1.05f, baseCol.g * 0.44f, baseCol.b * 0.20f, 1f));
                    mat.SetFloat(PropTileU, Mathf.Clamp(dist * 0.25f, 1.8f, 4.2f));
                    mat.SetFloat(PropFlowSpeed, 1.55f);
                    mat.SetFloat(PropPulseSpeed, 1.15f);
                    mat.SetFloat(PropCoreSharpness, 5.4f);
                    mat.SetFloat(PropHaloPower, 1.60f);
                    mat.SetFloat(PropRuneStrength, 0.72f);
                    mat.SetFloat(PropOpacity, 1.05f);
                }
                else
                {
                    mat.SetColor(PropCoreColor, new Color(2.75f, 2.48f, 1.85f, 1f));
                    mat.SetColor(PropMidColor, new Color(baseCol.r * 1.45f, baseCol.g * 1.18f, baseCol.b * 0.75f, 1f));
                    mat.SetColor(PropOuterColor, new Color(baseCol.r * 0.85f, baseCol.g * 0.36f, baseCol.b * 0.14f, 1f));
                    mat.SetFloat(PropTileU, Mathf.Clamp(dist * 0.34f, 2.2f, 5.4f));
                    mat.SetFloat(PropFlowSpeed, 2.45f);
                    mat.SetFloat(PropPulseSpeed, 1.65f);
                    mat.SetFloat(PropCoreSharpness, 6.8f);
                    mat.SetFloat(PropHaloPower, 1.95f);
                    mat.SetFloat(PropRuneStrength, 0.22f);
                    mat.SetFloat(PropOpacity, 0.74f);
                }
                mat.SetFloat(PropReveal, 0.01f);
                mat.SetFloat(PropDissolve, 0f);
                mat.SetFloat(PropSurge, 0f);
            }
            return mat;
        }

        private LineRenderer CreateRibbon(string goName, int count, Material mat, AnimationCurve widthCurve)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = count;
            lr.sharedMaterial = mat;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.widthCurve = widthCurve;
            lr.widthMultiplier = 1f;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            lr.generateLightingData = false;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.96f, 0.82f), 0f),
                    new GradientColorKey(Color.white, 0.5f),
                    new GradientColorKey(new Color(1f, 0.95f, 0.78f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(1f, 0.14f),
                    new GradientAlphaKey(1f, 0.86f),
                    new GradientAlphaKey(0.92f, 1f)
                });
            lr.colorGradient = grad;
            return lr;
        }

        private static AnimationCurve BuildCoreWidthCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f, 0.24f),
                new Keyframe(0.14f, 0.44f),
                new Keyframe(0.50f, 0.36f),
                new Keyframe(0.86f, 0.48f),
                new Keyframe(1.00f, 0.28f));
        }

        private static AnimationCurve BuildHelixWidthCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f, 0.05f),
                new Keyframe(0.16f, 0.16f),
                new Keyframe(0.50f, 0.14f),
                new Keyframe(0.84f, 0.18f),
                new Keyframe(1.00f, 0.06f));
        }

        private Transform CreateEndpointFlare(string goName, Vector3 worldPos, float initialScale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = goName;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;
            go.transform.localScale = Vector3.one * initialScale;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _cachedFlareMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            return go.transform;
        }

        private ParticleSystem CreateBezierSparkSystem(Color color)
        {
            var go = new GameObject("FlowingRuneSparks");
            go.transform.SetParent(transform, false);
            go.transform.position = _start;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = MaxSparks;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.76f, 0.95f),
                new Color(color.r, color.g * 0.85f, color.b * 0.55f, 0.90f));

            var em = ps.emission;
            em.rateOverTime = VfxQualitySystem.CurrentRules.qualityLevel == VfxQualityOption.Medium ? 7f : 11f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.98f, 0.82f), 0f),
                    new GradientColorKey(new Color(1f, 0.82f, 0.30f), 0.55f),
                    new GradientColorKey(new Color(0.95f, 0.45f, 0.12f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.16f),
                    new GradientAlphaKey(0.9f, 0.82f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.25f, 1.0f),
                new Keyframe(0.80f, 0.82f),
                new Keyframe(1f, 0.10f)));

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.sharedMaterial = _cachedSparkMat;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
            return ps;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _age += dt;

            // Phase 1: Smooth Pillar -> Gate Ignition Sweep
            if (!_arrived)
            {
                float norm = Mathf.Clamp01(_age / _igniteDuration);
                _reveal = Mathf.SmoothStep(0f, 1f, norm);
                if (norm >= 1f)
                {
                    _arrived = true;
                    _reveal = 1f;
                    _surge = 1.35f;
                    CharacterVisualFactory.SpawnBurst(_end, new Color(1f, 0.88f, 0.34f), 1.55f, 0.42f);
                }
            }

            // Phase 3: Climactic Seal-Break Surge & Smooth Dissolve after Room Cleared
            float widthScale = 1f;
            float dissolveVal = 0f;
            if (_dissipating && _arrived)
            {
                if (_dissipateHoldTimer > 0f)
                {
                    _dissipateHoldTimer -= dt;
                    // Build golden seal-shatter energy just before dissolving
                    _surge = Mathf.Max(_surge, 1.15f);
                    if (_dissipateHoldTimer <= 0f && !_shatterBurstPlayed)
                    {
                        _shatterBurstPlayed = true;
                        _surge = 1.75f;
                        if (_sparks != null)
                        {
                            var em = _sparks.emission;
                            em.enabled = false;
                        }
                        CharacterVisualFactory.SpawnBurst(_end, new Color(1f, 0.90f, 0.38f), 2.15f, 0.55f);
                    }
                }
                else
                {
                    _dissipateProgress += dt / 1.10f;
                    dissolveVal = Mathf.Clamp01(_dissipateProgress);
                    widthScale = Mathf.Lerp(1.12f, 0.15f, dissolveVal * dissolveVal);
                    if (_dissipateProgress >= 1.05f)
                    {
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            _surge = Mathf.MoveTowards(_surge, 0f, dt * 2.1f);

            // Apply shader animation parameters
            UpdateShaderParams(_coreMat, _reveal, dissolveVal, _surge);
            UpdateShaderParams(_helixMat, _reveal, dissolveVal, _surge * 0.85f);

            if (_coreLine != null) _coreLine.widthMultiplier = widthScale;
            if (_helixLine != null) _helixLine.widthMultiplier = widthScale;

            // Update Bezier curve + spiraling plasma tendril (0 GC allocations)
            UpdateGeometry(_age, 1f - dissolveVal);

            // Update Bezier-guided sparks
            if (_sparks != null && _reveal > 0.15f)
                UpdateSparksAlongBezier(_age);

            // Orient and pulse endpoint glow flares cleanly toward active camera
            UpdateEndpointFlares(_age, dissolveVal);
        }

        private static void UpdateShaderParams(Material mat, float reveal, float dissolve, float surge)
        {
            if (mat == null || !mat.HasProperty(PropReveal)) return;
            mat.SetFloat(PropReveal, reveal);
            mat.SetFloat(PropDissolve, dissolve);
            mat.SetFloat(PropSurge, surge);
        }

        private Vector3 SampleBezier(float t, Vector3 control)
        {
            float inv = 1f - t;
            return (inv * inv) * _start + (2f * inv * t) * control + (t * t) * _end;
        }

        private void UpdateGeometry(float time, float lifeScale)
        {
            // Gentle living cathedral breeze sway on the apex so the beam feels suspended in arcane power
            float swayY = Mathf.Sin(time * 2.1f + _phase) * 0.085f;
            float swaySide = Mathf.Cos(time * 1.45f + _phase * 0.7f) * 0.065f;
            Vector3 ctrl = _baseControl + _axisUp * swayY + _axisRight * swaySide;

            if (_coreLine != null)
            {
                for (int i = 0; i < CoreSegments; i++)
                {
                    float t = i / (float)(CoreSegments - 1);
                    _corePoints[i] = SampleBezier(t, ctrl);
                }
                _coreLine.SetPositions(_corePoints);
            }

            if (_helixLine != null)
            {
                float turns = Mathf.Clamp(_dist * 0.24f, 1.6f, 3.2f);
                float maxRadius = 0.115f * Mathf.Clamp01(lifeScale + 0.25f);
                float spin = time * 3.4f + _phase;

                for (int i = 0; i < HelixSegments; i++)
                {
                    float t = i / (float)(HelixSegments - 1);
                    Vector3 center = SampleBezier(t, ctrl);
                    float envelope = Mathf.Sin(t * Mathf.PI); // Smooth 0-pinch at both crystal & keystone
                    float angle = t * turns * Mathf.PI * 2f - spin;
                    Vector3 offset = (_axisRight * Mathf.Cos(angle) + _axisUp * Mathf.Sin(angle)) * (maxRadius * envelope);
                    _helixPoints[i] = center + offset;
                }
                _helixLine.SetPositions(_helixPoints);
            }
        }

        private void UpdateSparksAlongBezier(float time)
        {
            int count = _sparks.GetParticles(_sparkBuf);
            if (count <= 0) return;

            Vector3 ctrl = _baseControl + _axisUp * (Mathf.Sin(time * 2.1f + _phase) * 0.085f);
            float maxU = Mathf.Clamp01(_reveal);

            for (int i = 0; i < count; i++)
            {
                float startLife = Mathf.Max(0.05f, _sparkBuf[i].startLifetime);
                float age01 = Mathf.Clamp01(1f - (_sparkBuf[i].remainingLifetime / startLife));
                float u = age01 * maxU;
                Vector3 p = SampleBezier(u, ctrl);

                uint seed = _sparkBuf[i].randomSeed;
                float seedPhase = (seed & 0xFF) * 0.02454f; // 0..2PI
                float radius = (0.07f + ((seed >> 8) & 0x3F) * 0.0022f) * Mathf.Sin(u * Mathf.PI);
                float angle = u * 10.5f - time * 3.8f + seedPhase;
                float dissolveScatter = _dissipateProgress > 0f ? (_dissipateProgress * 0.65f) : 0f;

                _sparkBuf[i].position = p + (_axisRight * Mathf.Cos(angle) + _axisUp * Mathf.Sin(angle)) * (radius + dissolveScatter);
            }
            _sparks.SetParticles(_sparkBuf, count);
        }

        private void UpdateEndpointFlares(float time, float dissolveVal)
        {
            Camera cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, dissolveVal);
            float pulse = 0.90f + 0.12f * Mathf.Sin(time * 5.2f + _phase);

            if (_startFlare != null)
            {
                _startFlare.rotation = camRot * Quaternion.Euler(0f, 0f, time * 24f + _phase * 20f);
                float s = (0.86f * pulse + _surge * 0.16f) * fadeOut;
                _startFlare.localScale = Vector3.one * Mathf.Max(0.001f, s);
            }

            if (_endFlare != null)
            {
                float arriveScale = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, _reveal));
                _endFlare.rotation = camRot * Quaternion.Euler(0f, 0f, -time * 32f - _phase * 15f);
                float s = (1.38f * pulse + _surge * 0.55f) * arriveScale * fadeOut;
                _endFlare.localScale = Vector3.one * Mathf.Max(0.001f, s);
            }
        }

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
            if (_helixMat != null) Destroy(_helixMat);
        }
    }
}
