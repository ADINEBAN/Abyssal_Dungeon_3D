using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    [Serializable]
    public class DungeonRoomRuntime
    {
        public int index;
        public RoomType type;
        public DungeonBiome biome;
        public string title;
        public Vector3 center;
        public float width;
        public float length;
        public float wallHeight = 7.4f;
        public bool isSideBranch;
        public bool discovered;
        public bool activated;
        public bool spawningInProgress;
        public bool cleared;
        public Transform roomRoot;
        public Light[] cachedColonnadeLights;
        public DungeonGate entryGate;
        public DungeonGate exitGate;
        public DungeonGate sideGate;
        public WorldTreasureChest rewardChest;
        public WorldTreasureChest bonusChest;
        public List<ActorUnit> prebakedMonsters = new List<ActorUnit>();
        public List<WorldEnvironmentalEvent> envEvents = new List<WorldEnvironmentalEvent>();
        public List<WorldHealingShrine> shrines = new List<WorldHealingShrine>();
        public List<WorldDungeonTrap> traps = new List<WorldDungeonTrap>();
        [NonSerialized] public readonly List<ActorUnit> activeMonsters = new List<ActorUnit>();
        public List<WorldRunePillar> puzzlePillars = new List<WorldRunePillar>();
        [NonSerialized] public readonly List<RuneSealEnergyBeam> puzzleBeams = new List<RuneSealEnergyBeam>();
    }

    /// <summary>
    /// Builds the 7-room 3D Abyssal Dungeon, spawns the 3-4 Hunter party, runs room encounters,
    /// Puzzle room, Traps, Chests, Healing Shrines, Loot Orbs, Abyss Director adjustments, and Boss completion.
    /// </summary>
    public class DungeonWorldBuilder : MonoBehaviour
    {
        public static DungeonWorldBuilder Instance { get; private set; }

        public List<DungeonRoomRuntime> Rooms = new List<DungeonRoomRuntime>();
        public List<ActorUnit> PartyUnits = new List<ActorUnit>();
        [SerializeField] private ActorUnit _localHero;
        public ActorUnit LocalHero { get => _localHero; private set => _localHero = value; }

        [SerializeField] private bool _isPrebaked;
        [SerializeField] private GameObject _dungeonMapRoot;
        [SerializeField] private GameObject _partyRoot;
        [SerializeField] private GameObject _pvpPartyRoot;
        [SerializeField] private PvpDuelArenaController _prebakedPvpArena;
        [SerializeField] private List<ActorUnit> _pvpFighters = new List<ActorUnit>();
        [SerializeField] private AbyssDirectorAI _director;

        public int CurrentRoomIndex = 0;
        public string CurrentObjective = "Tiến vào Phó Bản Vực Thẳm";
        public string BannerMessage = "";
        public float BannerTimer = 0f;
        public bool RunFinished = false;
        public bool SoulAnchorRespawnAvailable = true;
        public bool IsPvpDuelMode => Application.isPlaying && GameSession.HasLiveInstance && GameSession.I.IsPvpDuelMode;

        // Tracked run rewards
        public int RunGoldGained = 0;
        public int RunExpGained = 0;
        public int RunStartLevel = 1;
        public readonly List<EquipItem> RunLootItems = new List<EquipItem>();

        public event Action<string> OnLootNotification;

        private Material _floorMat, _wallMat, _pillarMat, _trimMat;

        private void Awake()
        {
            Instance = this;
            HeroPlayerInput.Interactables.RemoveAll(x => x == null || (x is MonoBehaviour mb && mb == null));
            GroundTelegraphFx.ActiveHazards.Clear();

            // Put pre-baked room monsters dormant before their first Update() so they only wake on ActivateRoom(idx)
            if (_isPrebaked && Application.isPlaying)
            {
                for (int i = 0; i < Rooms.Count; i++)
                {
                    var rm = Rooms[i];
                    if (rm == null || rm.prebakedMonsters == null) continue;
                    for (int j = 0; j < rm.prebakedMonsters.Count; j++)
                    {
                        if (rm.prebakedMonsters[j] != null)
                            rm.prebakedMonsters[j].gameObject.SetActive(false);
                    }
                }
                if (_prebakedPvpArena != null && !IsPvpDuelMode)
                    _prebakedPvpArena.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Edit-Mode pre-bake entry point: builds the deterministic 8-room Gothic Cathedral,
        /// all encounter monsters & Boss, 4 default Heroes, and the inactive 1v1 PvP Colosseum
        /// as real GameObjects in Dungeon.unity without StaticBatchingUtility or runtime-only singletons.
        /// </summary>
        public void BuildForPrebake()
        {
            Instance = this;
            _isPrebaked = true;
            Rooms.Clear();
            PartyUnits.Clear();
            _pvpFighters.Clear();

            var dirGo = new GameObject("AbyssDirectorAI");
            dirGo.transform.SetParent(transform, false);
            _director = dirGo.AddComponent<AbyssDirectorAI>();

            _dungeonMapRoot = new GameObject("DungeonRoomsRoot");
            _dungeonMapRoot.transform.SetParent(transform, false);

            _partyRoot = new GameObject("PartyHeroesRoot");
            _partyRoot.transform.SetParent(transform, false);

            SetupEnvironmentLighting(forPrebake: true);
            CreateDungeonMaterials();
            ConstructRoomsGeometry(forPrebake: true);
            SpawnPrebakedRoomMonsters();
            SpawnHeroParty(forPrebake: true);
            BuildPrebakedPvpArenaAndFighters();
        }

        /// <summary>
        /// Play-Mode entry point called by SceneBootstrap when UsePrebakedSceneObjects is true.
        /// Binds directly to pre-baked rooms, interactables, party heroes, and dormant monsters (or PvP Colosseum)
        /// without regenerating map geometry or duplicating characters.
        /// </summary>
        public void BindPrebakedAndStart()
        {
            Instance = this;
            GameSession.I.EnsureDefaultParty();
            RunStartLevel = GameSession.I.Profile.level;
            SoulAnchorRespawnAvailable = true;
            RunFinished = false;
            CombatFeelManager.I.ResetRunCombo();

            if (IsPvpDuelMode)
            {
                BindPrebakedPvpArena();
                return;
            }

            // Ensure Co-op dungeon hierarchy active & PvP arena hidden/disabled
            if (_dungeonMapRoot != null) _dungeonMapRoot.SetActive(true);
            if (_partyRoot != null) _partyRoot.SetActive(true);
            if (_pvpPartyRoot != null) _pvpPartyRoot.SetActive(false);
            if (_prebakedPvpArena != null)
            {
                _prebakedPvpArena.enabled = false;
                Transform pvpMap = transform.Find("GothicPvpColosseumMap");
                if (pvpMap != null) pvpMap.gameObject.SetActive(false);
            }

            if (LanRoomBridge.IsLanActive && GetComponent<CoopDungeonSync>() == null)
                gameObject.AddComponent<CoopDungeonSync>();

            if (_director == null)
            {
                var dirGo = new GameObject("AbyssDirectorAI");
                dirGo.transform.SetParent(transform, false);
                _director = dirGo.AddComponent<AbyssDirectorAI>();
            }
            _director.AnalyzePartyComposition();
            _director.OnDirectorAdjusted += msg => ShowBanner(msg, 4.5f);

            SetupEnvironmentLighting(forPrebake: false);
            PrewarmEnvironmentVfx();
            CreateDungeonMaterials();

            // Attach runtime ambient/fixture VFX & rebind room interactables + reset runtime state
            for (int i = 0; i < Rooms.Count; i++)
            {
                var rm = Rooms[i];
                if (rm == null) continue;
                rm.discovered = (i == 0);
                rm.activated = false;
                rm.spawningInProgress = false;
                rm.cleared = false;
                rm.activeMonsters.Clear();
                rm.puzzleBeams.Clear();

                if (rm.roomRoot != null)
                {
                    ModularDungeonArchitect.AttachRuntimeAmbientVfxForPrebakedRoom(rm.roomRoot, rm.center, rm.width, rm.length, rm.biome);
                    ModularDungeonArchitect.AttachRuntimeLightFixtureVfx(rm.roomRoot);

                    if (rm.type == RoomType.Entrance)
                    {
                        Transform decorPortal = rm.roomRoot.Find("AbyssPortalDecor");
                        if (decorPortal != null)
                        {
                            var vfxMgr = VFXManager.EnsureInstance();
                            if (vfxMgr != null)
                                vfxMgr.SpawnLoopingVFX(VFXType.Env_PortalParticles, decorPortal, new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Color(0.45f, 0.55f, 1f), 0.9f);
                        }
                    }
                }

                if (rm.puzzlePillars != null)
                {
                    for (int p = 0; p < rm.puzzlePillars.Count; p++)
                    {
                        if (rm.puzzlePillars[p] != null)
                            rm.puzzlePillars[p].BindCallback(OnPuzzleRuneActivated);
                    }
                }

                if (rm.prebakedMonsters != null)
                {
                    for (int m = 0; m < rm.prebakedMonsters.Count; m++)
                    {
                        if (rm.prebakedMonsters[m] != null)
                            rm.prebakedMonsters[m].gameObject.SetActive(false);
                    }
                }
            }

            BindPrebakedHeroParty();

            ActivateRoom(0);
            ApplyRoomDistanceCulling(0);
            StartCoroutine(PrewarmDungeonAssetsGradual());
            ShowBanner($"TẦNG {GameSession.I.Profile.selectedFloor}: ABYSSAL DUNGEON — {_director.CompositionTag}", 4f);
            GameAudio.I.PlayMusic(GameMusic.Dungeon);
        }

        public void BuildAndStartDungeon()
        {
            HeroPlayerInput.Interactables.Clear();
            GameSession.I.EnsureDefaultParty();
            RunStartLevel = GameSession.I.Profile.level;
            SoulAnchorRespawnAvailable = true;
            CombatFeelManager.I.ResetRunCombo();

            if (IsPvpDuelMode)
            {
                BuildAndStartPvpArena();
                return;
            }

            // Setup Abyss Director & Online/LAN Co-op Synchronizer
            if (LanRoomBridge.IsLanActive && GetComponent<CoopDungeonSync>() == null)
                gameObject.AddComponent<CoopDungeonSync>();

            var dirGo = new GameObject("AbyssDirectorAI");
            dirGo.transform.SetParent(transform, false);
            var director = dirGo.AddComponent<AbyssDirectorAI>();
            _director = director;
            director.AnalyzePartyComposition();
            director.OnDirectorAdjusted += msg => ShowBanner(msg, 4.5f);

            SetupEnvironmentLighting(forPrebake: false);
            PrewarmEnvironmentVfx();
            CreateDungeonMaterials();
            ConstructRoomsGeometry(forPrebake: false);
            SpawnHeroParty(forPrebake: false);

            // Activate Entrance Room immediately & cull distant room props/VFX/lights for iGPU smoothness
            ActivateRoom(0);
            ApplyRoomDistanceCulling(0);
            StartCoroutine(PrewarmDungeonAssetsGradual());
            ShowBanner($"TẦNG {GameSession.I.Profile.selectedFloor}: ABYSSAL DUNGEON — {director.CompositionTag}", 4f);
            GameAudio.I.PlayMusic(GameMusic.Dungeon);
        }

        /// <summary>
        /// Spreads enemy/boss prefab loads, combat VFX warmups, and Boss/Biome audio loads across frames
        /// while the party is in the Entrance Hall so crossing into Combat/Elite/Boss rooms causes zero freeze spikes.
        /// </summary>
        private IEnumerator PrewarmDungeonAssetsGradual()
        {
            yield return null;

            // 1. Preload all 11 enemy & boss prefabs (1 per frame so Entrance Hall stays 60 FPS)
            for (int i = 0; i < CharacterVisualFactory.AllEnemyResourceKeys.Length; i++)
            {
                CharacterVisualFactory.GetOrLoadEnemyPrefab(CharacterVisualFactory.AllEnemyResourceKeys[i]);
                yield return null;
            }
            ObjMeshLoader.GetMesh("Enemy_Elite_AffixCrownBanner");
            yield return null;

            // 2. Prewarm core combat & boss VFX pools (1 per frame)
            var mgr = VFXManager.EnsureInstance();
            if (mgr != null)
            {
                VFXType[] combatTypes =
                {
                    VFXType.Wpn_LightSlash, VFXType.Wpn_HeavyCleave, VFXType.Wpn_SpinWhirlwind,
                    VFXType.Wpn_SpellImpact, VFXType.Wpn_MuzzleCastBurst, VFXType.Wpn_ArrowImpact,
                    VFXType.Wpn_ShieldBlockAegis, VFXType.Wpn_PoiseShatter, VFXType.DodgeTrail
                };
                for (int i = 0; i < combatTypes.Length; i++)
                {
                    int prewarmCount = combatTypes[i] == VFXType.DodgeTrail ? 4 : 2;
                    mgr.Prewarm(combatTypes[i], prewarmCount);
                    yield return null;
                }
            }

            // 3. Prewarm core GnG hit & party attack prefabs (1 per frame)
            var gng = GnGSkillVfxDispatcher.EnsureInstance();
            if (gng != null)
            {
                string[] gngKeys =
                {
                    "GnG_Hit_Sword", "GnG_Hit_Metal", "GnG_Hit_HolyHammer",
                    "GnG_Archer_TriShoot", "GnG_Wizard_ArcaneMissile", "GnG_Cleric_HolySkill",
                    "GnG_Warrior_RapidStrike", "GnG_Berserker_Slash", "GnG_Rogue_Slash1"
                };
                for (int i = 0; i < gngKeys.Length; i++)
                {
                    gng.PrewarmKey(gngKeys[i]);
                    yield return null;
                }
            }

            // 4. Preload Boss BGM, Boss Roar, Explosion & Room Biome Ambiences
            if (GameAudio.I != null)
            {
                GameAudio.I.PrewarmMusic(GameMusic.Boss);
                yield return null;
                GameAudio.I.PrewarmSfx(GameSfx.BossRoar);
                GameAudio.I.PrewarmSfx(GameSfx.Explosion);
                yield return null;
                string[] ambs =
                {
                    "amb_ancient_dungeon", "amb_abyssal_cave", "amb_underground_fortress",
                    "amb_crystal_chamber", "amb_cursed_forest", "amb_boss_arena"
                };
                for (int i = 0; i < ambs.Length; i++)
                {
                    GameAudio.I.PrewarmAmbience(ambs[i]);
                    yield return null;
                }
            }
        }

        private void PrewarmEnvironmentVfx()
        {
            var mgr = VFXManager.EnsureInstance();
            if (mgr == null) return;
            mgr.Prewarm(VFXType.Env_TrapActivation, 4);
            mgr.Prewarm(VFXType.Env_FireExplosion, 3);
            mgr.Prewarm(VFXType.Env_GroundDustBurst, 4);
            mgr.Prewarm(VFXType.Env_StoneDebris, 4);
            mgr.Prewarm(VFXType.Env_EnvironmentalImpact, 3);
            mgr.Prewarm(VFXType.Env_AncientAltarActivation, 2);
        }

        private void SetupEnvironmentLighting(bool forPrebake = false)
        {
            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            if (forPrebake || !Application.isPlaying)
                atmo.ConfigureForPrebake(DungeonBiome.ForgottenTemple);
            else
                atmo.ApplyBiome(DungeonBiome.ForgottenTemple, instant: true);
        }

        private void CreateDungeonMaterials()
        {
            _floorMat = PbrMaterialLibrary.CathedralFloor();
            _wallMat = PbrMaterialLibrary.GothicStone();
            _pillarMat = PbrMaterialLibrary.GothicStone(new Color(0.76f, 0.72f, 0.68f));
            _trimMat = PbrMaterialLibrary.RunicGold();
        }

        private void ConstructRoomsGeometry(bool forPrebake = false)
        {
            int floor = forPrebake ? 1 : GameSession.I.Profile.selectedFloor;
            int netSeed = (!forPrebake && LanRoomBridge.IsLanActive) ? LanRoomBridge.I.DungeonSeed : 0;
            var specs = ProceduralDungeonGenerator.GenerateSeededDungeon(floor, netSeed, out bool graphValid);
            if (!graphValid)
                Debug.LogWarning("[DungeonWorldBuilder] Dungeon graph reachability check failed!");

            Transform roomsParent = _dungeonMapRoot != null ? _dungeonMapRoot.transform : transform;

            const float corridorLen = 8f;
            const float corridorW = 6f;
            float cursorZ = 0f;

            // Pre-identify which main-path rooms spawn an East side branch
            var hasEastBranch = new bool[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                if (specs[i].isSideBranch && specs[i].branchFromIndex >= 0 && specs[i].branchFromIndex < specs.Length)
                    hasEastBranch[specs[i].branchFromIndex] = true;
            }

            // Identify last non-branch room for North doorway check
            int lastMainIdx = specs.Length - 1;
            for (int i = specs.Length - 1; i >= 0; i--)
            {
                if (!specs[i].isSideBranch) { lastMainIdx = i; break; }
            }

            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                float w = sp.width;
                float len = sp.length;
                float wallH = Mathf.Max(6.6f, sp.wallHeight);
                Vector3 center;

                bool hasSouthDoor = false;
                bool hasNorthDoor = false;
                bool hasEastDoor = false;
                bool hasWestDoor = false;

                if (sp.isSideBranch && sp.branchFromIndex >= 0 && sp.branchFromIndex < Rooms.Count)
                {
                    var host = Rooms[sp.branchFromIndex];
                    float westEdge = host.center.x + host.width * 0.5f + corridorLen;
                    center = new Vector3(westEdge + w * 0.5f, 0f, host.center.z);
                    hasWestDoor = true;
                }
                else
                {
                    center = new Vector3(0f, 0f, cursorZ + len * 0.5f);
                    hasSouthDoor = (i > 0);
                    hasNorthDoor = (i < lastMainIdx);
                    hasEastDoor = hasEastBranch[i];
                }

                var room = new DungeonRoomRuntime
                {
                    index = i,
                    type = sp.type,
                    biome = sp.biome,
                    title = sp.isSideBranch
                        ? $"Khu Phụ: {GameDB.RoomName(sp.type)}"
                        : $"Khu {i + 1}/{specs.Length}: {GameDB.RoomName(sp.type)}",
                    center = center,
                    width = w,
                    length = len,
                    wallHeight = wallH,
                    isSideBranch = sp.isSideBranch,
                    discovered = (i == 0)
                };
                Rooms.Add(room);

                var rRoot = new GameObject($"Room_{i}_{sp.type}_{sp.biome}");
                rRoot.transform.SetParent(roomsParent, false);
                room.roomRoot = rRoot.transform;

                // Modular 3D Ancient Gothic Cathedral Shell (High Ribbed Vaults, Blind-Arch Walls, Volumetric Shafts, Warm/Cool Contrast)
                ModularDungeonArchitect.BuildModularRoomShell(
                    rRoot.transform, center, w, len, wallH, sp.biome,
                    openSouthDoor: hasSouthDoor, openNorthDoor: hasNorthDoor, doorwayWidth: corridorW,
                    openEastDoor: hasEastDoor, openWestDoor: hasWestDoor, sideDoorwayWidth: corridorW,
                    coolArcaneAccent: sp.coolArcaneAccent);

                // Biome & Zone Prop Storytelling (Fallen Angel & Warrior Statues, Coffins, Barrels/Crates, Tactical Cover, Boss Altar)
                ModularDungeonArchitect.DressBiomeEnvironmentProps(rRoot.transform, center, w, len, sp.biome, sp.type);

                if (sp.isSideBranch)
                {
                    float westDoorX = center.x - w * 0.5f;
                    room.entryGate = DungeonGate.Create(rRoot.transform, new Vector3(westDoorX, 0f, center.z), corridorW, yRot: 90f);
                }
                else
                {
                    float southZ = cursorZ;
                    if (hasSouthDoor)
                        room.entryGate = DungeonGate.Create(rRoot.transform, new Vector3(0f, 0f, southZ), corridorW, yRot: 0f);

                    float northZ = cursorZ + len;
                    if (hasNorthDoor)
                    {
                        room.exitGate = DungeonGate.Create(rRoot.transform, new Vector3(0f, 0f, northZ), corridorW, yRot: 0f);
                        ModularDungeonArchitect.BuildModularCorridor(rRoot.transform, northZ, corridorLen, corridorW, wallH, sp.biome);
                    }

                    if (hasEastDoor)
                    {
                        float eastEdgeX = center.x + w * 0.5f;
                        room.sideGate = DungeonGate.Create(rRoot.transform, new Vector3(eastEdgeX, 0f, center.z), corridorW, yRot: 90f);
                        room.sideGate.SetOpen(false, instant: true); // Unlocks when Hub Combat Room is cleared!
                        ModularDungeonArchitect.BuildModularSideCorridor(rRoot.transform, eastEdgeX, corridorLen, center.z, corridorW, wallH, sp.biome);
                    }

                    cursorZ = northZ + corridorLen;
                }

                DecorateRoom(room, rRoot.transform, wallH, sp.eventTitle);

                // Runtime Static Batching ONLY during dynamic runtime construction (Edit Mode uses StaticEditorFlags instead!)
                if (!forPrebake && Application.isPlaying)
                {
                    CombineStaticSubtree(rRoot.transform.Find("ModularFloorTiles"));
                    CombineStaticSubtree(rRoot.transform.Find("ModularPerimeterWalls"));
                    CombineStaticSubtree(rRoot.transform.Find("GothicVaults"));
                }

                // Cache colonnade lights once at build time (0 runtime GetComponentsInChildren allocations on room transition!)
                Transform colonnade = rRoot.transform.Find("GothicColonnade");
                room.cachedColonnadeLights = colonnade != null ? colonnade.GetComponentsInChildren<Light>(true) : Array.Empty<Light>();
            }
        }

        private void SpawnPrebakedRoomMonsters()
        {
            for (int i = 0; i < Rooms.Count; i++)
            {
                var room = Rooms[i];
                if (room == null || room.type == RoomType.Entrance || room.roomRoot == null) continue;

                var monsterRoot = new GameObject("EncounterMonsters");
                monsterRoot.transform.SetParent(room.roomRoot, false);

                var orders = BuildEncounterOrders(room, forPrebake: true);
                for (int j = 0; j < orders.Count; j++)
                {
                    var o = orders[j];
                    var unit = SpawnMonsterAt(o.def, o.pos, floor: 1, o.elite, o.miniBoss, o.isBoss, parent: monsterRoot.transform, forPrebake: true);
                    if (o.isBoss)
                    {
                        var bossAi = unit.GetComponent<AbyssalBossAI>();
                        if (bossAi != null)
                        {
                            bossAi.ArenaCenter = room.center;
                            bossAi.ArenaRadius = room.width * 0.5f - 1.2f;
                        }
                    }
                    room.prebakedMonsters.Add(unit);
                }
            }
        }

        private static void CombineStaticSubtree(Transform t)
        {
            if (t == null) return;
            StaticBatchingUtility.Combine(t.gameObject);
        }

        private void DecorateRoom(DungeonRoomRuntime room, Transform root, float wallH, string eventTitle = "")
        {
            Vector3 c = room.center;
            float hl = room.length * 0.5f - 2.4f;

            switch (room.type)
            {
                case RoomType.Entrance:
                    // Entry abyssal portal behind party + starter Healing Shrine
                    BuildDecorativePortal(root, c + new Vector3(0f, 0f, -5.8f), new Color(0.45f, 0.55f, 1f));
                    room.shrines.Add(WorldHealingShrine.Create(root, c + new Vector3(4.6f, 0f, 1.5f)));
                    break;

                case RoomType.Combat:
                    room.traps.Add(WorldDungeonTrap.Create(root, c + new Vector3(-3.6f, 0f, 0f), false));
                    room.traps.Add(WorldDungeonTrap.Create(root, c + new Vector3(3.6f, 0f, 0f), room.index >= 5));
                    room.rewardChest = WorldTreasureChest.Create(root, c + new Vector3(0f, 0f, hl - 1.2f), room.index >= 5 ? 2 : 1);
                    room.envEvents.Add(WorldEnvironmentalEvent.Create(root, c + new Vector3(-6.2f, 0f, -2.5f),
                        string.IsNullOrEmpty(eventTitle) ? (room.index == 1 ? "Tế Đàn Huyết Nguyệt" : "Giếng Hồn Vực Thẳm") : eventTitle, room.index));
                    if (room.index >= 5)
                        room.shrines.Add(WorldHealingShrine.Create(root, c + new Vector3(-6.5f, 0f, hl - 1.6f)));
                    break;

                case RoomType.Treasure:
                    // Gilded Gothic Treasure Vault: Dual High-Rarity Reliquary Chests + Sanctuary Healing Shrine
                    room.rewardChest = WorldTreasureChest.Create(root, c + new Vector3(1.8f, 0f, 2.4f), 2);
                    room.bonusChest = WorldTreasureChest.Create(root, c + new Vector3(1.8f, 0f, -2.4f), 3);
                    room.shrines.Add(WorldHealingShrine.Create(root, c + new Vector3(-2.6f, 0f, 3.8f)));
                    break;

                case RoomType.Elite:
                    room.traps.Add(WorldDungeonTrap.Create(root, c + new Vector3(0f, 0f, -2.8f), true));
                    room.envEvents.Add(WorldEnvironmentalEvent.Create(root, c + new Vector3(-7.0f, 0f, 0f),
                        string.IsNullOrEmpty(eventTitle) ? "Lõi Năng Lượng Cổ Đại" : eventTitle, room.index));
                    room.rewardChest = WorldTreasureChest.Create(root, c + new Vector3(0f, 0f, hl - 1.2f), 2);
                    break;

                case RoomType.Puzzle:
                    // 3 Ancient Rune Pillars that must be activated + Spike Trap around center
                    Vector3[] runePos =
                    {
                        c + new Vector3(-6.0f, 0f, -2.2f),
                        c + new Vector3(6.0f, 0f, -2.2f),
                        c + new Vector3(0f, 0f, 4.6f)
                    };
                    for (int r = 0; r < 3; r++)
                    {
                        var pillar = WorldRunePillar.Create(root, runePos[r], r + 1, OnPuzzleRuneActivated);
                        room.puzzlePillars.Add(pillar);
                    }
                    room.traps.Add(WorldDungeonTrap.Create(root, c, false));
                    room.rewardChest = WorldTreasureChest.Create(root, c + new Vector3(0f, 0f, hl - 1.2f), 3);
                    break;

                case RoomType.MiniBoss:
                    room.shrines.Add(WorldHealingShrine.Create(root, c + new Vector3(6.8f, 0f, hl - 1.6f)));
                    room.rewardChest = WorldTreasureChest.Create(root, c + new Vector3(-6.8f, 0f, hl - 1.6f), 3);
                    break;

                case RoomType.Boss:
                    ObjMeshLoader.SpawnPiece("EscapeFloorPortal", root,
                        c + Vector3.up * 0.018f, Quaternion.identity, new Vector3(2.4f, 0.65f, 2.4f),
                        PbrMaterialLibrary.AbyssalCrystal(new Color(0.42f, 0.24f, 0.85f), new Color(0.65f, 0.42f, 1.0f), 2.1f),
                        addBoxCollider: false, castShadows: false);
                    break;
            }
        }

        private void SpawnTorch(Transform parent, Vector3 pos, Color col)
        {
            var t = new GameObject("Torch");
            t.transform.SetParent(parent, false);
            t.transform.position = pos;
            var flameMat = CharacterVisualFactory.MakeMat(col, 0.9f, 0f, col * 3f);
            CharacterVisualFactory.Prim(PrimitiveType.Sphere, "Flame", t.transform, Vector3.zero, new Vector3(0.26f, 0.36f, 0.26f), flameMat);
            var light = t.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = col;
            light.range = 16f;
            light.intensity = 2.1f;
            light.shadows = LightShadows.None;
        }

        private void BuildDecorativePortal(Transform parent, Vector3 pos, Color col)
        {
            var p = new GameObject("AbyssPortalDecor");
            p.transform.SetParent(parent, false);
            p.transform.position = pos;
            ObjMeshLoader.SpawnPiece("AbyssalPortal", p.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f, PbrMaterialLibrary.GothicStone());
            ObjMeshLoader.SpawnPiece("EscapeFloorPortal", p.transform, new Vector3(0f, 0.02f, 0f), Quaternion.identity, Vector3.one * 0.9f,
                PbrMaterialLibrary.AbyssalCrystal(col * 0.8f, col * 1.4f, 2.4f), addBoxCollider: false);
            var pl = p.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = col;
            pl.range = 10f;
            pl.intensity = 2.0f;
            pl.shadows = LightShadows.None;

            if (Application.isPlaying)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                    mgr.SpawnLoopingVFX(VFXType.Env_PortalParticles, p.transform, new Vector3(0f, 0.05f, 0f), Quaternion.identity, col, 0.9f);
            }
        }

        private void SpawnHeroParty(bool forPrebake = false)
        {
            Vector3 startCenter = Rooms[0].center + new Vector3(0f, 0f, -1.5f);
            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(-2.4f, 0f, -1.6f),
                new Vector3(2.4f, 0f, -1.6f),
                new Vector3(0f, 0f, -2.8f)
            };

            bool netActive = !forPrebake && LanRoomBridge.IsLanActive;
            int targetLocalSlot = netActive ? LanRoomBridge.I.LocalSlotIndex : 0;
            bool assignedLocal = false;

            var partySlots = forPrebake ? GameSession.SafeParty : GameSession.I.Party;
            var prof = forPrebake ? GameSession.SafeProfile : GameSession.I.Profile;
            Transform partyParent = _partyRoot != null ? _partyRoot.transform : transform;

            int spawned = 0;
            for (int i = 0; i < 4; i++)
            {
                var slot = partySlots[i];
                if (slot == null || !slot.active) continue;

                var heroGo = new GameObject($"Hero_{i}_{slot.playerName}");
                heroGo.transform.SetParent(partyParent, false);
                heroGo.transform.position = startCenter + offsets[Mathf.Clamp(spawned, 0, 3)];
                var unit = heroGo.AddComponent<ActorUnit>();
                bool isLocal = netActive ? (i == targetLocalSlot) : (spawned == 0);
                if (isLocal) assignedLocal = true;
                int heroLvl = isLocal ? prof.level : Mathf.Max(1, slot.level > 0 ? slot.level : prof.level);
                string heroDisplayName = isLocal
                    ? (string.IsNullOrWhiteSpace(prof.heroName) ? slot.playerName : prof.heroName)
                    : slot.playerName;
                unit.InitHero(slot.classId, slot.buildId, heroLvl, heroDisplayName, isLocal, i);

                if (isLocal)
                {
                    LocalHero = unit;
                    heroGo.AddComponent<HeroPlayerInput>();
                    if (Camera.main != null)
                    {
                        var cam = Camera.main.GetComponent<OrbitCamera3D>();
                        if (cam == null) cam = Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                        cam.Target = heroGo.transform;
                        if (forPrebake || !Application.isPlaying)
                        {
                            Camera.main.transform.position = heroGo.transform.position + new Vector3(0f, 4.8f, -6.8f);
                            Camera.main.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
                        }
                    }
                }
                else if (netActive)
                {
                    // Host runs AI ONLY for non-human slots; remote humans & all non-local heroes on Clients use RemoteActorMirror!
                    if (LanRoomBridge.I.IsHosting && !slot.isHuman)
                        heroGo.AddComponent<HeroPartyAI>();
                    else
                        heroGo.AddComponent<RemoteActorMirror>();
                }
                else
                {
                    heroGo.AddComponent<HeroPartyAI>();
                }

                PartyUnits.Add(unit);
                spawned++;
            }

            if (!assignedLocal && PartyUnits.Count > 0)
            {
                var fallback = PartyUnits[0];
                fallback.IsLocalPlayer = true;
                LocalHero = fallback;
                var rem = fallback.GetComponent<RemoteActorMirror>();
                if (rem != null) CharacterVisualFactory.SafeDestroy(rem);
                var ai = fallback.GetComponent<HeroPartyAI>();
                if (ai != null) CharacterVisualFactory.SafeDestroy(ai);
                if (fallback.GetComponent<HeroPlayerInput>() == null)
                    fallback.gameObject.AddComponent<HeroPlayerInput>();
                if (Camera.main != null)
                {
                    var cam = Camera.main.GetComponent<OrbitCamera3D>();
                    if (cam == null) cam = Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                    cam.Target = fallback.transform;
                }
            }
        }

        private void BindPrebakedHeroParty()
        {
            Vector3 startCenter = Rooms.Count > 0 ? Rooms[0].center + new Vector3(0f, 0f, -1.5f) : new Vector3(0f, 0f, -1.5f);
            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(-2.4f, 0f, -1.6f),
                new Vector3(2.4f, 0f, -1.6f),
                new Vector3(0f, 0f, -2.8f)
            };

            bool netActive = LanRoomBridge.IsLanActive;
            int targetLocalSlot = netActive ? LanRoomBridge.I.LocalSlotIndex : 0;
            var prof = GameSession.I.Profile;

            var existingSlots = new List<ActorUnit>(PartyUnits);
            PartyUnits.Clear();
            LocalHero = null;

            int activeCount = 0;
            for (int i = 0; i < 4; i++)
            {
                var slot = GameSession.I.Party[i];
                ActorUnit unit = i < existingSlots.Count ? existingSlots[i] : null;
                if (slot == null || !slot.active)
                {
                    if (unit != null) unit.gameObject.SetActive(false);
                    continue;
                }

                if (unit == null)
                {
                    var heroGo = new GameObject($"Hero_{i}_{slot.playerName}");
                    if (_partyRoot != null) heroGo.transform.SetParent(_partyRoot.transform, false);
                    unit = heroGo.AddComponent<ActorUnit>();
                }
                else
                {
                    unit.gameObject.SetActive(true);
                }

                bool isLocal = netActive ? (i == targetLocalSlot) : (activeCount == 0);
                int heroLvl = isLocal ? prof.level : Mathf.Max(1, slot.level > 0 ? slot.level : prof.level);
                string heroDisplayName = isLocal
                    ? (string.IsNullOrWhiteSpace(prof.heroName) ? slot.playerName : prof.heroName)
                    : slot.playerName;

                if (unit.Controller != null) unit.Controller.enabled = false;
                unit.transform.position = startCenter + offsets[Mathf.Clamp(activeCount, 0, 3)];
                if (unit.Controller != null) unit.Controller.enabled = true;
                unit.InitHero(slot.classId, slot.buildId, heroLvl, heroDisplayName, isLocal, i);

                var oldInp = unit.GetComponent<HeroPlayerInput>();
                var oldAi = unit.GetComponent<HeroPartyAI>();
                var oldRem = unit.GetComponent<RemoteActorMirror>();

                if (isLocal)
                {
                    LocalHero = unit;
                    if (oldAi != null) Destroy(oldAi);
                    if (oldRem != null) Destroy(oldRem);
                    var inp = oldInp != null ? oldInp : unit.gameObject.AddComponent<HeroPlayerInput>();
                    inp.enabled = true;
                    if (Camera.main != null)
                    {
                        var cam = Camera.main.GetComponent<OrbitCamera3D>() ?? Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                        cam.enabled = true;
                        cam.Target = unit.transform;
                    }
                }
                else if (netActive)
                {
                    if (oldInp != null) Destroy(oldInp);
                    if (LanRoomBridge.I.IsHosting && !slot.isHuman)
                    {
                        if (oldRem != null) Destroy(oldRem);
                        var ai = oldAi != null ? oldAi : unit.gameObject.AddComponent<HeroPartyAI>();
                        ai.enabled = true;
                    }
                    else
                    {
                        if (oldAi != null) Destroy(oldAi);
                        var rem = oldRem != null ? oldRem : unit.gameObject.AddComponent<RemoteActorMirror>();
                        rem.enabled = true;
                    }
                }
                else
                {
                    if (oldInp != null) Destroy(oldInp);
                    if (oldRem != null) Destroy(oldRem);
                    var ai = oldAi != null ? oldAi : unit.gameObject.AddComponent<HeroPartyAI>();
                    ai.enabled = true;
                }

                PartyUnits.Add(unit);
                activeCount++;
            }

            if (LocalHero == null && PartyUnits.Count > 0)
            {
                var fallback = PartyUnits[0];
                fallback.IsLocalPlayer = true;
                LocalHero = fallback;
                var rem = fallback.GetComponent<RemoteActorMirror>();
                if (rem != null) Destroy(rem);
                var ai = fallback.GetComponent<HeroPartyAI>();
                if (ai != null) Destroy(ai);
                var fbInp = fallback.GetComponent<HeroPlayerInput>() ?? fallback.gameObject.AddComponent<HeroPlayerInput>();
                fbInp.enabled = true;
                if (Camera.main != null)
                {
                    var cam = Camera.main.GetComponent<OrbitCamera3D>() ?? Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                    cam.enabled = true;
                    cam.Target = fallback.transform;
                }
            }
        }

        private void BuildPrebakedPvpArenaAndFighters()
        {
            _prebakedPvpArena = GetComponent<PvpDuelArenaController>();
            if (_prebakedPvpArena == null)
                _prebakedPvpArena = gameObject.AddComponent<PvpDuelArenaController>();
            var arenaMap = _prebakedPvpArena.BuildGeometryForPrebake();
            if (arenaMap != null) arenaMap.SetActive(false);

            _pvpPartyRoot = new GameObject("PvpFightersRoot");
            _pvpPartyRoot.transform.SetParent(transform, false);

            Vector3[] spawnPts = { PvpDuelArenaController.SpawnPos0, PvpDuelArenaController.SpawnPos1 };
            float[] spawnYaws = { 0f, 180f };
            int[] defaultClasses = { 0, 2 };
            string[] defaultNames = { "Đấu Sĩ 1", "Đấu Sĩ Bóng Đêm (Bot)" };

            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject($"PvpFighter_{i}_{defaultNames[i]}");
                go.transform.SetParent(_pvpPartyRoot.transform, false);
                go.transform.position = spawnPts[i];
                go.transform.rotation = Quaternion.Euler(0f, spawnYaws[i], 0f);
                var unit = go.AddComponent<ActorUnit>();
                unit.InitHero(defaultClasses[i], 0, 20, defaultNames[i], i == 0, i);
                _pvpFighters.Add(unit);
            }
            _pvpPartyRoot.SetActive(false);
        }

        private void BindPrebakedPvpArena()
        {
            if (_dungeonMapRoot != null) _dungeonMapRoot.SetActive(false);
            if (_partyRoot != null) _partyRoot.SetActive(false);
            HeroPlayerInput.Interactables.Clear();

            if (LanRoomBridge.IsLanActive && GetComponent<CoopDungeonSync>() == null)
                gameObject.AddComponent<CoopDungeonSync>();

            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.BossArena, instant: true);
            PrewarmEnvironmentVfx();

            bool is2v2 = GameSession.I != null && GameSession.I.IsPvp2v2;
            int fighterCount = is2v2 ? 4 : 2;
            bool netActive = LanRoomBridge.IsLanActive;
            int localSlot = LanRoomBridge.LiveInstance != null
                ? Mathf.Clamp(LanRoomBridge.LiveInstance.LocalSlotIndex, 0, fighterCount - 1)
                : 0;
            int localTeam = is2v2 ? (localSlot < 2 ? 0 : 1) : localSlot;
            bool balanced = GameSession.I.PvpBalancedStats;

            if (_pvpPartyRoot != null) _pvpPartyRoot.SetActive(true);
            // Hide any unused prebaked PvP fighter slots
            for (int k = fighterCount; k < _pvpFighters.Count; k++)
                if (_pvpFighters[k] != null) _pvpFighters[k].gameObject.SetActive(false);

            PartyUnits.Clear();
            var team0 = new List<ActorUnit>(2);
            var team1 = new List<ActorUnit>(2);
            string[] defaultBotNames = { "Đồng Đội Xanh (Bot)", "Đồng Đội Xanh (Bot)", "Đấu Sĩ Đỏ 1 (Bot)", "Đấu Sĩ Đỏ 2 (Bot)" };

            for (int i = 0; i < fighterCount; i++)
            {
                var slot = GameSession.I.Party[i];
                if (slot == null)
                {
                    slot = new PartySlotInfo
                    {
                        active = true,
                        isHuman = (i == 0),
                        playerName = is2v2 ? defaultBotNames[i] : (i == 0 ? GameSession.I.Profile.heroName : "Đấu Sĩ Bóng Đêm (Bot)"),
                        classId = (GameSession.I.Profile.selectedClass + i * 2) % 10,
                        buildId = 0,
                        level = 20,
                        ready = true
                    };
                    GameSession.I.Party[i] = slot;
                }

                int teamIdx = is2v2 ? (i < 2 ? 0 : 1) : i;
                Vector3 spawnPos = is2v2
                    ? (teamIdx == 0 ? PvpDuelArenaController.SpawnPos2v2Team0[i] : PvpDuelArenaController.SpawnPos2v2Team1[i - 2])
                    : (teamIdx == 0 ? PvpDuelArenaController.SpawnPos0 : PvpDuelArenaController.SpawnPos1);
                float spawnYaw = teamIdx == 0 ? 0f : 180f;

                bool isLocal = (i == localSlot);
                string dispName = isLocal
                    ? (string.IsNullOrWhiteSpace(GameSession.I.Profile.heroName) ? slot.playerName : GameSession.I.Profile.heroName)
                    : slot.playerName;
                int lvl = isLocal ? GameSession.I.Profile.level : Mathf.Max(1, slot.level);

                ActorUnit unit = (i < _pvpFighters.Count && _pvpFighters[i] != null) ? _pvpFighters[i] : null;
                if (unit == null)
                {
                    var go = new GameObject($"PvpFighter_{i}_{dispName}");
                    if (_pvpPartyRoot != null) go.transform.SetParent(_pvpPartyRoot.transform, false);
                    unit = go.AddComponent<ActorUnit>();
                    while (_pvpFighters.Count <= i) _pvpFighters.Add(null);
                    _pvpFighters[i] = unit;
                }
                else
                {
                    unit.gameObject.SetActive(true);
                }

                if (unit.Controller != null) unit.Controller.enabled = false;
                unit.transform.position = spawnPos;
                unit.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
                if (unit.Controller != null) unit.Controller.enabled = true;

                unit.InitHero(slot.classId, slot.buildId, lvl, dispName, isLocal, i);
                unit.ConfigureForPvpDuel(faction: teamIdx, balancedStats: balanced, isEnemyOfLocal: teamIdx != localTeam);

                var oldInp = unit.GetComponent<HeroPlayerInput>();
                var oldAi = unit.GetComponent<HeroPartyAI>();
                var oldRem = unit.GetComponent<RemoteActorMirror>();

                if (isLocal)
                {
                    LocalHero = unit;
                    if (oldAi != null) Destroy(oldAi);
                    if (oldRem != null) Destroy(oldRem);
                    var inp = oldInp != null ? oldInp : unit.gameObject.AddComponent<HeroPlayerInput>();
                    inp.enabled = true;
                    if (Camera.main != null)
                    {
                        var cam = Camera.main.GetComponent<OrbitCamera3D>() ?? Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                        cam.enabled = true;
                        cam.Target = unit.transform;
                    }
                }
                else if (netActive)
                {
                    if (oldInp != null) Destroy(oldInp);
                    if (LanRoomBridge.I.IsHosting && !slot.isHuman)
                    {
                        if (oldRem != null) Destroy(oldRem);
                        var botAi = oldAi ?? unit.gameObject.AddComponent<HeroPartyAI>();
                        botAi.enabled = true;
                        botAi.IsPvpDuelBot = true;
                    }
                    else
                    {
                        if (oldAi != null) Destroy(oldAi);
                        var rem = oldRem != null ? oldRem : unit.gameObject.AddComponent<RemoteActorMirror>();
                        rem.enabled = true;
                    }
                }
                else
                {
                    if (oldInp != null) Destroy(oldInp);
                    if (oldRem != null) Destroy(oldRem);
                    var botAi = oldAi ?? unit.gameObject.AddComponent<HeroPartyAI>();
                    botAi.enabled = true;
                    botAi.IsPvpDuelBot = true;
                }

                PartyUnits.Add(unit);
                if (teamIdx == 0) team0.Add(unit);
                else team1.Add(unit);
            }

            CurrentObjective = is2v2
                ? "ĐẤU TRƯỜNG HUYẾT NGUYỆT 2 vs 2 — ĐÁNH BẠI ĐỘI ĐỐI THỦ!"
                : "ĐẤU TRƯỜNG HUYẾT NGUYỆT 1 vs 1 — HẠ GỤC ĐỐI THỦ!";
            if (_prebakedPvpArena == null)
                _prebakedPvpArena = gameObject.AddComponent<PvpDuelArenaController>();
            _prebakedPvpArena.enabled = true;
            _prebakedPvpArena.InitializeArena(this, team0, team1);
        }

        private void BuildAndStartPvpArena()
        {
            if (LanRoomBridge.IsLanActive && GetComponent<CoopDungeonSync>() == null)
                gameObject.AddComponent<CoopDungeonSync>();

            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.BossArena, instant: true);
            PrewarmEnvironmentVfx();

            bool is2v2 = GameSession.I != null && GameSession.I.IsPvp2v2;
            int fighterCount = is2v2 ? 4 : 2;
            bool netActive = LanRoomBridge.IsLanActive;
            int localSlot = LanRoomBridge.LiveInstance != null
                ? Mathf.Clamp(LanRoomBridge.LiveInstance.LocalSlotIndex, 0, fighterCount - 1)
                : 0;
            int localTeam = is2v2 ? (localSlot < 2 ? 0 : 1) : localSlot;
            bool balanced = GameSession.I.PvpBalancedStats;

            var team0 = new List<ActorUnit>(2);
            var team1 = new List<ActorUnit>(2);
            string[] defaultBotNames = { "Đồng Đội Xanh (Bot)", "Đồng Đội Xanh (Bot)", "Đấu Sĩ Đỏ 1 (Bot)", "Đấu Sĩ Đỏ 2 (Bot)" };

            for (int i = 0; i < fighterCount; i++)
            {
                var slot = GameSession.I.Party[i];
                if (slot == null)
                {
                    slot = new PartySlotInfo
                    {
                        active = true,
                        isHuman = (i == 0),
                        playerName = is2v2 ? defaultBotNames[i] : (i == 0 ? GameSession.I.Profile.heroName : "Đấu Sĩ Bóng Đêm (Bot)"),
                        classId = (GameSession.I.Profile.selectedClass + i * 2) % 10,
                        buildId = 0,
                        level = 20,
                        ready = true
                    };
                    GameSession.I.Party[i] = slot;
                }

                int teamIdx = is2v2 ? (i < 2 ? 0 : 1) : i;
                Vector3 spawnPos = is2v2
                    ? (teamIdx == 0 ? PvpDuelArenaController.SpawnPos2v2Team0[i] : PvpDuelArenaController.SpawnPos2v2Team1[i - 2])
                    : (teamIdx == 0 ? PvpDuelArenaController.SpawnPos0 : PvpDuelArenaController.SpawnPos1);
                float spawnYaw = teamIdx == 0 ? 0f : 180f;

                bool isLocal = (i == localSlot);
                string dispName = isLocal
                    ? (string.IsNullOrWhiteSpace(GameSession.I.Profile.heroName) ? slot.playerName : GameSession.I.Profile.heroName)
                    : slot.playerName;
                int lvl = isLocal ? GameSession.I.Profile.level : Mathf.Max(1, slot.level);

                var go = new GameObject($"PvpFighter_{i}_{dispName}");
                go.transform.position = spawnPos;
                go.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
                var unit = go.AddComponent<ActorUnit>();
                unit.InitHero(slot.classId, slot.buildId, lvl, dispName, isLocal, i);
                unit.ConfigureForPvpDuel(faction: teamIdx, balancedStats: balanced, isEnemyOfLocal: teamIdx != localTeam);

                if (isLocal)
                {
                    LocalHero = unit;
                    go.AddComponent<HeroPlayerInput>();
                    if (Camera.main != null)
                    {
                        var cam = Camera.main.GetComponent<OrbitCamera3D>();
                        if (cam == null) cam = Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                        cam.enabled = true;
                        cam.Target = go.transform;
                    }
                }
                else if (netActive)
                {
                    if (LanRoomBridge.I.IsHosting && !slot.isHuman)
                    {
                        var botAi = go.AddComponent<HeroPartyAI>();
                        botAi.IsPvpDuelBot = true;
                    }
                    else
                    {
                        go.AddComponent<RemoteActorMirror>();
                    }
                }
                else
                {
                    var botAi = go.AddComponent<HeroPartyAI>();
                    botAi.IsPvpDuelBot = true;
                }

                PartyUnits.Add(unit);
                if (teamIdx == 0) team0.Add(unit);
                else team1.Add(unit);
            }

            CurrentObjective = is2v2
                ? "ĐẤU TRƯỜNG HUYẾT NGUYỆT 2 vs 2 — ĐÁNH BẠI ĐỘI ĐỐI THỦ!"
                : "ĐẤU TRƯỜNG HUYẾT NGUYỆT 1 vs 1 — HẠ GỤC ĐỐI THỦ!";
            var arena = gameObject.AddComponent<PvpDuelArenaController>();
            arena.InitializeArena(this, team0, team1);
        }

        private void Update()
        {
            if (BannerTimer > 0f) BannerTimer -= Time.deltaTime;
            if (IsPvpDuelMode) return;
            if (RunFinished) return;

            bool isRemoteClient = CoopDungeonSync.IsClient;

            // Check total party wipe (Host-authoritative in Co-op)
            if (!isRemoteClient)
            {
                bool anyAliveHero = false;
                foreach (var h in PartyUnits)
                    if (h != null && !h.IsDead && !h.IsDowned) anyAliveHero = true;

                if (!anyAliveHero && PartyUnits.Count > 0)
                {
                    if (SoulAnchorRespawnAvailable)
                    {
                        TriggerSoulAnchorPartyRespawn();
                        return;
                    }
                    CompleteRun(false);
                    return;
                }
            }

            // Detect local hero entering any room for culling/biome + trigger activation on Host
            if (LocalHero != null && !LocalHero.IsDead)
            {
                Vector3 hp = LocalHero.transform.position;
                for (int i = 0; i < Rooms.Count; i++)
                {
                    var rm = Rooms[i];
                    if (IsPointInsideRoom(hp, rm, inset: 1.35f))
                    {
                        if (CurrentRoomIndex != i)
                        {
                            CurrentRoomIndex = i;
                            rm.discovered = true;
                            ApplyRoomDistanceCulling(i);
                            if (BiomeAtmosphereController.Instance != null)
                                BiomeAtmosphereController.Instance.ApplyBiome(rm.biome, instant: false);
                        }
                        if (!isRemoteClient && !rm.activated) ActivateRoom(i);
                        break;
                    }
                }
            }

            // On Host in Online/LAN Co-op: any remote human hero entering a room also activates it!
            if (!isRemoteClient && LanRoomBridge.IsLanActive)
            {
                for (int p = 0; p < PartyUnits.Count; p++)
                {
                    var h = PartyUnits[p];
                    if (h == null || h.IsLocalPlayer || h.IsDead) continue;
                    int sIdx = h.PartySlotIndex;
                    if (sIdx < 0 || sIdx >= 4 || GameSession.I.Party[sIdx] == null || !GameSession.I.Party[sIdx].isHuman) continue;
                    for (int i = 1; i < Rooms.Count; i++)
                    {
                        var rm = Rooms[i];
                        if (!rm.activated && IsPointInsideRoom(h.transform.position, rm, inset: 1.35f))
                        {
                            ActivateRoom(i);
                            break;
                        }
                    }
                }
            }

            // Check active room completion across ALL activated rooms (so even if a trailing Host hasn't stepped into
            // the room activated by a forward teammate yet, clearing monsters still unlocks the room cleanly!)
            DungeonRoomRuntime objectiveRoom = (CurrentRoomIndex >= 0 && CurrentRoomIndex < Rooms.Count) ? Rooms[CurrentRoomIndex] : null;
            for (int rIdx = 0; rIdx < Rooms.Count; rIdx++)
            {
                var rm = Rooms[rIdx];
                if (!rm.activated || rm.cleared || rm.spawningInProgress) continue;

                rm.activeMonsters.RemoveAll(m => m == null || m.IsDead);
                if (objectiveRoom == null || objectiveRoom.cleared || !objectiveRoom.activated)
                    objectiveRoom = rm;

                if (rm.type == RoomType.Puzzle)
                {
                    int lit = 0;
                    foreach (var p in rm.puzzlePillars) if (p.Activated) lit++;
                    if (rm == objectiveRoom)
                        CurrentObjective = $"{rm.title} — Kích hoạt Ấn Phong Cổ ({lit}/3) [Phím F]";
                    if (!isRemoteClient && lit >= 3 && rm.activeMonsters.Count == 0)
                        MarkRoomCleared(rm);
                }
                else if (rm.type == RoomType.Boss)
                {
                    if (rm == objectiveRoom)
                        CurrentObjective = "ĐÁNH BẠI BOSS CUỐI: ABYSSAL KNIGHT!";
                    if (!isRemoteClient && rm.activeMonsters.Count == 0)
                        MarkRoomCleared(rm);
                }
                else
                {
                    if (rm == objectiveRoom)
                        CurrentObjective = $"{rm.title} — Tiêu diệt quái còn lại: {rm.activeMonsters.Count}";
                    if (!isRemoteClient && rm.activeMonsters.Count == 0)
                        MarkRoomCleared(rm);
                }
            }
        }

        private void ActivateRoom(int idx)
        {
            var room = Rooms[idx];
            room.discovered = true;
            if (room.activated) return;
            room.activated = true;

            if (room.type == RoomType.Entrance)
            {
                room.cleared = true;
                if (room.exitGate != null) room.exitGate.SetOpen(true);
                if (idx + 1 < Rooms.Count) Rooms[idx + 1].discovered = true;
                CurrentObjective = "Tiến về phía Bắc qua Cổng Sắt để bắt đầu vượt Phó Bản!";
                return;
            }

            // NEVER slam entryGate shut on activation so trailing co-op teammates can ALWAYS walk right into the fight!
            // Only lock forward exitGate and sideGate until the room's encounter is cleared.
            if (room.entryGate != null) room.entryGate.SetOpen(true);
            if (room.exitGate != null) room.exitGate.SetOpen(false);
            if (room.sideGate != null) room.sideGate.SetOpen(false);

            // Pull ONLY AI teammates inside room (never yank human co-op players teleporting on their own screen)
            foreach (var h in PartyUnits)
            {
                if (h != null && !h.IsLocalPlayer && !h.IsDead)
                {
                    bool isHumanRemote = LanRoomBridge.IsLanActive && h.PartySlotIndex >= 0 && h.PartySlotIndex < 4
                        && GameSession.I.Party[h.PartySlotIndex] != null && GameSession.I.Party[h.PartySlotIndex].isHuman;
                    if (isHumanRemote) continue;
                    if (!IsPointInsideRoom(h.transform.position, room, inset: 0.55f))
                    {
                        if (h.Controller != null) h.Controller.enabled = false;
                        Vector3 pullDir = (room.center - LocalHero.transform.position);
                        pullDir.y = 0f;
                        if (pullDir.sqrMagnitude > 0.01f) pullDir.Normalize();
                        h.transform.position = LocalHero.transform.position + pullDir * 0.9f + new Vector3(UnityEngine.Random.Range(-1.6f, 1.6f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f));
                        if (h.Controller != null) h.Controller.enabled = true;
                    }
                }
            }

            StartCoroutine(SpawnEncounterStaggeredRoutine(room, idx));
        }

        private struct PendingMonsterOrder
        {
            public EnemyDef def;
            public Vector3 pos;
            public bool elite;
            public bool miniBoss;
            public bool isBoss;
        }

        private IEnumerator SpawnEncounterStaggeredRoutine(DungeonRoomRuntime room, int idx)
        {
            room.spawningInProgress = true;
            int floor = GameSession.I.Profile.selectedFloor;
            const int batchPerFrame = 2;

            if (_isPrebaked && room.prebakedMonsters != null && room.prebakedMonsters.Count > 0)
            {
                var dir = AbyssDirectorAI.Instance;
                float hpM = dir != null ? dir.HpMultiplier : 1f;
                float atkM = dir != null ? dir.AtkMultiplier : 1f;

                if (dir != null && dir.SpawnBonusHealingShrine && room.type != RoomType.Entrance)
                    WorldHealingShrine.Create(room.roomRoot != null ? room.roomRoot : transform, room.center + new Vector3(-room.width * 0.32f, 0f, -room.length * 0.28f));

                ShowRoomEncounterBanner(room);

                int activatedCount = 0;
                for (int i = 0; i < room.prebakedMonsters.Count; i++)
                {
                    var unit = room.prebakedMonsters[i];
                    if (unit == null) continue;

                    string enemyId = unit.BakedEnemyId;
                    EnemyDef def = (unit.IsBoss || enemyId == GameDB.Boss.id)
                        ? GameDB.Boss
                        : (!string.IsNullOrEmpty(enemyId) && GameDB.Enemies.ContainsKey(enemyId)
                            ? GameDB.Enemies[enemyId]
                            : GameDB.Enemies["Skeleton"]);

                    unit.gameObject.SetActive(true);
                    unit.InitMonster(def, floor, hpM, atkM, unit.IsElite, unit.IsMiniBoss);
                    if (unit.IsBoss)
                    {
                        var bossAi = unit.GetComponent<AbyssalBossAI>() ?? unit.gameObject.AddComponent<AbyssalBossAI>();
                        bossAi.enabled = true;
                        bossAi.ArenaCenter = room.center;
                        bossAi.ArenaRadius = room.width * 0.5f - 1.2f;
                    }
                    else
                    {
                        var ai = unit.GetComponent<MonsterAI>() ?? unit.gameObject.AddComponent<MonsterAI>();
                        ai.enabled = true;
                        ai.SpawnHome = unit.transform.position;
                    }

                    unit.OnKilled -= HandleMonsterKilled;
                    unit.OnKilled += HandleMonsterKilled;
                    room.activeMonsters.Add(unit);
                    activatedCount++;

                    if (activatedCount % batchPerFrame == 0 && i + 1 < room.prebakedMonsters.Count)
                        yield return null;
                }

                // Honor Abyss Director dynamic extra mob delta if active
                int extraDelta = dir != null ? dir.ExtraMonsterDelta : 0;
                if (extraDelta > 0 && (room.type == RoomType.Combat || room.type == RoomType.Elite))
                {
                    string extraId = room.type == RoomType.Elite ? "GoblinArcher" : "Skeleton";
                    for (int e = 0; e < extraDelta; e++)
                    {
                        var extra = SpawnMonsterAt(GameDB.Enemies[extraId], RandomPointInRoom(room, 3.8f), floor, false, false, false,
                            parent: room.roomRoot != null ? room.roomRoot : transform);
                        room.activeMonsters.Add(extra);
                    }
                }

                room.spawningInProgress = false;
                CoopDungeonSync.Instance?.HostBroadcastRoomActivated(idx, room.activeMonsters);
                yield break;
            }

            var orders = BuildEncounterOrders(room, forPrebake: false);

            // Spawn at most 2 monsters per frame so entering a 6-9 mob room never freezes a single frame!
            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                var unit = SpawnMonsterAt(o.def, o.pos, floor, o.elite, o.miniBoss, o.isBoss);
                if (o.isBoss)
                {
                    var bossAi = unit.GetComponent<AbyssalBossAI>();
                    if (bossAi != null)
                    {
                        bossAi.ArenaCenter = room.center;
                        bossAi.ArenaRadius = room.width * 0.5f - 1.2f;
                    }
                }
                room.activeMonsters.Add(unit);

                if ((i + 1) % batchPerFrame == 0 && i + 1 < orders.Count)
                    yield return null;
            }

            room.spawningInProgress = false;
            CoopDungeonSync.Instance?.HostBroadcastRoomActivated(idx, room.activeMonsters);
        }

        private void ShowRoomEncounterBanner(DungeonRoomRuntime room)
        {
            switch (room.type)
            {
                case RoomType.Treasure:
                    ShowBanner("PHÒNG KHO BÁU CỔ ĐẠI! Đánh bại Hộ Vệ Hầm Mộ để mở 2 Rương Cổ Vật!", 3.8f);
                    break;
                case RoomType.Elite:
                    ShowBanner("CHẠM TRÁN QUÁI TINH ANH: DARK KNIGHT & DEMON!", 3.2f);
                    break;
                case RoomType.Puzzle:
                    ShowBanner("PHÒNG GIẢI ĐỐ: Thắp sáng cả 3 Trụ Ấn Phong Cổ [Phím F] & tiêu diệt Kẻ Canh Giữ!", 4f);
                    break;
                case RoomType.MiniBoss:
                    ShowBanner("MINI BOSS XUẤT HIỆN: ANCIENT CRYSTAL GOLEM!", 3.5f);
                    break;
                case RoomType.Boss:
                    ShowBanner("BOSS CUỐI: ABYSSAL KNIGHT — CHIẾN BINH VỰC THẲM!", 4.5f);
                    break;
            }
        }

        public void ApplyClientRoomActivated(int idx, NetMonsterSpawn[] spawns)
        {
            if (idx < 0 || idx >= Rooms.Count) return;
            var room = Rooms[idx];
            room.discovered = true;
            if (room.activated) return;
            room.activated = true;
            CurrentRoomIndex = idx;
            ApplyRoomDistanceCulling(idx);
            if (BiomeAtmosphereController.Instance != null)
                BiomeAtmosphereController.Instance.ApplyBiome(room.biome, instant: false);

            if (room.type == RoomType.Entrance)
            {
                room.cleared = true;
                if (room.exitGate != null) room.exitGate.SetOpen(true);
                return;
            }

            // Keep entryGate OPEN on clients too so trailing players are never trapped outside behind closed iron bars!
            if (room.entryGate != null) room.entryGate.SetOpen(true);
            if (room.exitGate != null) room.exitGate.SetOpen(false);
            if (room.sideGate != null) room.sideGate.SetOpen(false);

            int floor = GameSession.I.Profile.selectedFloor;
            if (spawns != null)
            {
                for (int i = 0; i < spawns.Length; i++)
                {
                    var sp = spawns[i];
                    EnemyDef def = sp.isBoss ? GameDB.Boss : (GameDB.Enemies.ContainsKey(sp.enemyId) ? GameDB.Enemies[sp.enemyId] : GameDB.Enemies["Skeleton"]);
                    var go = new GameObject("NetMonster_" + sp.netId + "_" + def.id);
                    go.transform.position = new Vector3(sp.x, 0f, sp.z);
                    var unit = go.AddComponent<ActorUnit>();
                    unit.InitMonster(def, floor, 1f, 1f, sp.elite, sp.miniBoss);
                    if (sp.maxHp > 1f) { unit.MaxHp = sp.maxHp; unit.Hp = sp.maxHp; }
                    var mirror = go.AddComponent<RemoteActorMirror>();
                    mirror.IsRemoteMonster = true;
                    mirror.NetMonsterId = sp.netId;
                    CoopDungeonSync.Instance?.RegisterClientMonster(sp.netId, unit);
                    room.activeMonsters.Add(unit);
                }
            }

            if (room.type == RoomType.Boss)
            {
                GameAudio.I.PlayMusic(GameMusic.Boss);
                GameAudio.I.PlaySfx(GameSfx.BossRoar, 1f);
                ShowBanner("BOSS CUỐI: ABYSSAL KNIGHT — CHIẾN BINH VỰC THẲM!", 4.5f);
            }
            else if (room.type == RoomType.MiniBoss)
                ShowBanner("MINI BOSS XUẤT HIỆN: ANCIENT CRYSTAL GOLEM!", 3.5f);
            else if (room.type == RoomType.Elite)
                ShowBanner("CHẠM TRÁN QUÁI TINH ANH: DARK KNIGHT & DEMON!", 3.2f);
            else if (room.type == RoomType.Puzzle)
                ShowBanner("PHÒNG GIẢI ĐỐ: Thắp sáng cả 3 Trụ Ấn Phong Cổ [Phím F] & tiêu diệt Kẻ Canh Giữ!", 4f);
        }

        public void ApplyClientRoomCleared(int idx)
        {
            if (idx < 0 || idx >= Rooms.Count) return;
            var room = Rooms[idx];
            if (!room.cleared) MarkRoomCleared(room);
        }

        public void ApplyClientMonsterKillRewards(Vector3 pos, int exp, int gold, int dropCount, int minRarity, bool isBoss)
        {
            int floor = GameSession.I.Profile.selectedFloor;
            if (AbyssDirectorAI.Instance != null) AbyssDirectorAI.Instance.RecordKill();
            AwardExpAndGold(exp, gold);
            for (int i = 0; i < dropCount; i++)
            {
                EquipItem item = LootRoller.RollItem(floor, minRarity, isBoss ? 0.9f : 0f);
                Vector3 offset = new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f));
                LootOrbPickup.Spawn(pos + offset, item);
            }
        }

        private static bool IsPointInsideRoom(Vector3 pos, DungeonRoomRuntime rm, float inset)
        {
            float hx = rm.width * 0.5f - inset;
            float hz = rm.length * 0.5f - inset;
            return pos.x >= rm.center.x - hx && pos.x <= rm.center.x + hx
                && pos.z >= rm.center.z - hz && pos.z <= rm.center.z + hz;
        }

        private List<PendingMonsterOrder> BuildEncounterOrders(DungeonRoomRuntime room, bool forPrebake = false)
        {
            var orders = new List<PendingMonsterOrder>(10);
            var dir = forPrebake ? null : AbyssDirectorAI.Instance;
            int delta = dir != null ? dir.ExtraMonsterDelta : 0;

            if (!forPrebake && dir != null && dir.SpawnBonusHealingShrine && room.type != RoomType.Entrance)
            {
                WorldHealingShrine.Create(transform, room.center + new Vector3(-room.width * 0.32f, 0f, -room.length * 0.28f));
            }

            switch (room.type)
            {
                case RoomType.Combat:
                    {
                        string[] pool = room.index == 1
                            ? new[] { "Goblin", "GoblinArcher", "Skeleton", "Zombie" }
                            : new[] { "Skeleton", "GoblinArcher", "SkeletonMage", "ForestMonster", "Zombie", "Demon" };
                        int count = Mathf.Clamp((room.index == 1 ? 5 : 6) + delta, 3, 9);
                        for (int i = 0; i < count; i++)
                        {
                            string id = pool[i % pool.Length];
                            bool bonusElite = (dir != null && dir.PromoteBonusElite && i == count - 1);
                            Vector3 pos = forPrebake ? DeterministicCombatPointInRoom(room, i, count) : RandomPointInRoom(room, 3.5f);
                            orders.Add(new PendingMonsterOrder { def = GameDB.Enemies[id], pos = pos, elite = bonusElite });
                        }
                        break;
                    }

                case RoomType.Treasure:
                    {
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["SkeletonWarrior"], pos = room.center + new Vector3(1.5f, 0f, 0f), elite = true });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["SkeletonMage"], pos = room.center + new Vector3(4.0f, 0f, 2.2f) });
                        if (!forPrebake) ShowBanner("PHÒNG KHO BÁU CỔ ĐẠI! Đánh bại Hộ Vệ Hầm Mộ để mở 2 Rương Cổ Vật!", 3.8f);
                        break;
                    }

                case RoomType.Elite:
                    {
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["DarkKnight"], pos = room.center + new Vector3(-2.5f, 0f, 3f), elite = true });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["Demon"], pos = room.center + new Vector3(2.5f, 0f, 3f), elite = true });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["SkeletonWarrior"], pos = room.center + new Vector3(0f, 0f, 0.5f) });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["SkeletonMage"], pos = room.center + new Vector3(0f, 0f, 5.5f) });
                        if (delta > 0)
                            orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["GoblinArcher"], pos = RandomPointInRoom(room, 4f) });
                        if (!forPrebake) ShowBanner("CHẠM TRÁN QUÁI TINH ANH: DARK KNIGHT & DEMON!", 3.2f);
                        break;
                    }

                case RoomType.Puzzle:
                    {
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["ForestMonster"], pos = room.center + new Vector3(-4f, 0f, 2f) });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["ForestMonster"], pos = room.center + new Vector3(4f, 0f, 2f) });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["SkeletonMage"], pos = room.center + new Vector3(0f, 0f, 5f) });
                        if (!forPrebake) ShowBanner("PHÒNG GIẢI ĐỐ: Thắp sáng cả 3 Trụ Ấn Phong Cổ [Phím F] & tiêu diệt Kẻ Canh Giữ!", 4f);
                        break;
                    }

                case RoomType.MiniBoss:
                    {
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["CrystalGolem"], pos = room.center + new Vector3(0f, 0f, 3.5f), elite = true, miniBoss = true });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["GoblinArcher"], pos = room.center + new Vector3(-5.5f, 0f, 4.5f) });
                        orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["GoblinArcher"], pos = room.center + new Vector3(5.5f, 0f, 4.5f) });
                        if (delta >= 0)
                            orders.Add(new PendingMonsterOrder { def = GameDB.Enemies["SkeletonWarrior"], pos = room.center + new Vector3(0f, 0f, 0.5f) });
                        if (!forPrebake) ShowBanner("MINI BOSS XUẤT HIỆN: ANCIENT CRYSTAL GOLEM!", 3.5f);
                        break;
                    }

                case RoomType.Boss:
                    {
                        orders.Add(new PendingMonsterOrder { def = GameDB.Boss, pos = room.center + new Vector3(0f, 0f, 5f), elite = true, isBoss = true });
                        if (!forPrebake) ShowBanner("BOSS CUỐI: ABYSSAL KNIGHT — CHIẾN BINH VỰC THẲM!", 4.5f);
                        break;
                    }
            }
            return orders;
        }

        private static Vector3 DeterministicCombatPointInRoom(DungeonRoomRuntime r, int slotIdx, int total)
        {
            float angle = (slotIdx / (float)Mathf.Max(1, total)) * Mathf.PI * 2f + 0.35f;
            float rx = Mathf.Min(4.8f, r.width * 0.24f);
            float rz = Mathf.Min(4.5f, r.length * 0.24f);
            return r.center + new Vector3(Mathf.Cos(angle) * rx, 0f, Mathf.Sin(angle) * rz + 1.2f);
        }

        public ActorUnit SpawnMonsterAt(EnemyDef def, Vector3 pos, int floor, bool elite, bool miniBoss, bool isBoss = false, Transform parent = null, bool forPrebake = false)
        {
            var dir = forPrebake ? null : AbyssDirectorAI.Instance;
            float hpM = dir != null ? dir.HpMultiplier : 1f;
            float atkM = dir != null ? dir.AtkMultiplier : 1f;

            var go = new GameObject("Monster_" + def.id);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, 0f, pos.z);
            var unit = go.AddComponent<ActorUnit>();
            unit.InitMonster(def, floor, hpM, atkM, elite, miniBoss);

            if (isBoss || def.archetype == Archetype.Boss)
            {
                go.AddComponent<AbyssalBossAI>();
            }
            else
            {
                var ai = go.AddComponent<MonsterAI>();
                ai.SpawnHome = go.transform.position;
            }

            if (!forPrebake) unit.OnKilled += HandleMonsterKilled;
            return unit;
        }

        private void HandleMonsterKilled(ActorUnit m)
        {
            if (m == null || m.MonsterDef == null) return;
            if (AbyssDirectorAI.Instance != null) AbyssDirectorAI.Instance.RecordKill();

            int floor = GameSession.I.Profile.selectedFloor;
            float mult = (m.IsBoss ? 1f : (m.IsMiniBoss ? 2.2f : (m.IsElite ? 1.6f : 1f))) * (1f + (floor - 1) * 0.2f);
            int exp = Mathf.RoundToInt(m.MonsterDef.exp * mult);
            int gold = Mathf.RoundToInt(m.MonsterDef.gold * mult);

            AwardExpAndGold(exp, gold);

            // Loot drop roll (Section 3.8)
            float dropChance = m.IsBoss ? 1f : (m.IsMiniBoss ? 1f : (m.IsElite ? 0.78f : 0.35f));
            int drops = 0;
            int minRarity = m.IsBoss ? 3 : (m.IsMiniBoss ? 2 : (m.IsElite ? 1 : 0));
            if (UnityEngine.Random.value <= dropChance)
            {
                drops = m.IsBoss ? 3 : (m.IsMiniBoss ? 2 : 1);
                for (int i = 0; i < drops; i++)
                {
                    EquipItem item = LootRoller.RollItem(floor, minRarity, m.IsBoss ? 0.9f : 0f);
                    Vector3 offset = new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f));
                    LootOrbPickup.Spawn(m.transform.position + offset, item);
                }
            }
            CoopDungeonSync.Instance?.HostBroadcastMonsterKilled(m, exp, gold, drops, minRarity, m.IsBoss);
        }

        public void AwardExpAndGold(int exp, int gold)
        {
            RunExpGained += exp;
            RunGoldGained += gold;
            GameSession.I.Profile.gold += gold;
            bool leveled = GameSession.I.AddExp(exp);
            if (leveled)
            {
                GameAudio.I.PlaySfx(GameSfx.LevelUp, 1f);
                foreach (var h in PartyUnits)
                {
                    if (h != null && !h.IsDead)
                    {
                        h.Level = GameSession.I.Profile.level;
                        h.RecalculateStats(true);
                        CharacterVisualFactory.SpawnBurst(h.transform.position + Vector3.up, new Color(1f, 0.88f, 0.3f), 2.5f, 0.6f);
                        CharacterVisualFactory.SpawnFloatingText(h.transform.position + Vector3.up * 2.4f, $"LEVEL UP! Lv.{h.Level}", new Color(1f, 0.9f, 0.3f), 1.3f);
                    }
                }
                ShowBanner($"THĂNG CẤP! Đạt Level {GameSession.I.Profile.level} (+2 Điểm Chỉ Số, +1 Điểm Kỹ Năng [Phím I])", 3.5f);
            }
        }

        public void CollectLootItem(EquipItem item)
        {
            if (item == null) return;
            RunLootItems.Add(item);
            GameSession.I.AddItemToBag(item, autoEquipIfBetter: true);
            if (LocalHero != null) LocalHero.RecalculateStats(false);
            GameAudio.I.PlaySfx(GameSfx.Loot, 0.85f);
            string msg = $"Nhặt [{GameDB.RarityNames[(int)item.rarity]}] {item.name} ({item.Summary()})";
            OnLootNotification?.Invoke(msg);
        }

        private void OnPuzzleRuneActivated(WorldRunePillar pillar)
        {
            GameAudio.I.PlaySfx(GameSfx.Heal, 0.9f);
            AwardExpAndGold(35, 20);
            int lit = 0;
            var room = Rooms.Find(r => r.type == RoomType.Puzzle);
            if (room != null)
            {
                int pIdx = room.puzzlePillars.IndexOf(pillar);
                if (pIdx >= 0)
                    CoopDungeonSync.Instance?.BroadcastPuzzlePillarActivated(room.index, pIdx);
                foreach (var p in room.puzzlePillars) if (p.Activated) lit++;
                if (pillar != null && room.exitGate != null)
                {
                    var beamParent = room.roomRoot != null ? room.roomRoot : transform;
                    var beam = RuneSealEnergyBeam.SpawnConnectorBeam(beamParent, pillar.Position, room.exitGate.transform.position, new Color(1f, 0.85f, 0.28f));
                    if (beam != null)
                    {
                        room.puzzleBeams.Add(beam);
                        if (room.cleared) beam.BeginDissipate(0.85f);
                    }
                }
            }
            ShowBanner($"Đã thắp sáng Ấn Phong Cổ ({lit}/3)!", 2.5f);
        }

        private void MarkRoomCleared(DungeonRoomRuntime room)
        {
            room.cleared = true;
            CoopDungeonSync.Instance?.HostBroadcastRoomCleared(room.index);
            if (room.entryGate != null) room.entryGate.SetOpen(true);
            if (room.exitGate != null) room.exitGate.SetOpen(true);
            if (room.sideGate != null) room.sideGate.SetOpen(true);
            if (room.rewardChest != null) room.rewardChest.UnlockChest();
            if (room.bonusChest != null) room.bonusChest.UnlockChest();

            if (room.puzzleBeams.Count > 0)
            {
                for (int b = 0; b < room.puzzleBeams.Count; b++)
                {
                    if (room.puzzleBeams[b] != null)
                        room.puzzleBeams[b].BeginDissipate(0.55f);
                }
                room.puzzleBeams.Clear();
            }

            // Reveal adjacent connected rooms on minimap Fog-of-War
            for (int i = 0; i < Rooms.Count; i++)
            {
                if (Vector3.Distance(Rooms[i].center, room.center) <= 44f)
                    Rooms[i].discovered = true;
            }

            // Revive any downed teammates automatically on clearing a room!
            foreach (var h in PartyUnits)
                if (h != null && h.IsDowned) h.Revive(0.5f);

            GameAudio.I.PlaySfx(GameSfx.Door, 0.85f);

            if (room.type == RoomType.Boss)
            {
                CurrentObjective = "BOSS ĐÃ BỊ HẠ GỤC! Nhặt chiến lợi phẩm & bước vào Cổng Chiến Thắng [Phím F]!";
                ShowBanner("CHIẾN THẮNG! ABYSSAL KNIGHT ĐÃ BỊ TIÊU DIỆT!", 6f);
                GameAudio.I.PlayMusic(GameMusic.Victory);
                AwardExpAndGold(250 * GameSession.I.Profile.selectedFloor, 200 * GameSession.I.Profile.selectedFloor);

                WorldExitPortal.Create(transform, room.center + new Vector3(0f, 0f, 8f), "HOÀN THÀNH PHÓ BẢN [Phím F]", () => CompleteRun(true));
                StartCoroutine(AutoCompleteAfterDelay(9f));
            }
            else if (room.type == RoomType.Treasure)
            {
                AwardExpAndGold(85 * GameSession.I.Profile.selectedFloor, 120 * GameSession.I.Profile.selectedFloor);
                CurrentObjective = "Đã chiếm Kho Báu Cổ! Mở cả 2 Rương [F] rồi quay lại lối chính tiến về phía Bắc.";
                ShowBanner("KHO BÁU MỞ KHÓA! Thu thập chiến lợi phẩm Hiếm & tiếp tục tiến công!", 3.6f);
            }
            else
            {
                if (AbyssDirectorAI.Instance != null)
                    AbyssDirectorAI.Instance.EvaluateAndAdjustNextEncounter(room.index);

                string sideNote = room.sideGate != null ? " (Lối phụ phía Đông dẫn đến Kho Báu đã mở!)" : "";
                CurrentObjective = $"Đã dọn sạch {GameDB.RoomName(room.type)}! Mở Rương [F] và tiến sang khu vực tiếp theo.{sideNote}";
            }
        }

        private IEnumerator AutoCompleteAfterDelay(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (!RunFinished) CompleteRun(true);
        }

        public void CompleteRun(bool victory)
        {
            if (RunFinished) return;
            RunFinished = true;
            CoopDungeonSync.Instance?.HostBroadcastRunFinished(victory);

            var dir = AbyssDirectorAI.Instance;
            int clearedCount = 0;
            foreach (var r in Rooms) if (r.cleared && r.type != RoomType.Entrance) clearedCount++;

            if (victory)
            {
                var prof = GameSession.I.Profile;
                if (prof.selectedFloor >= prof.highestFloor)
                    prof.highestFloor = prof.selectedFloor + 1;
                prof.potions = Mathf.Max(prof.potions, 5);
                GameSession.I.SaveProfile();
            }

            GameSession.I.LastRun = new RunReport
            {
                victory = victory,
                floor = GameSession.I.Profile.selectedFloor,
                elapsedTime = dir != null ? dir.RunElapsed : 0f,
                monstersKilled = dir != null ? dir.TotalKills : 0,
                roomsCleared = clearedCount,
                totalRooms = Rooms.Count - 1,
                playerDeaths = dir != null ? dir.TotalDeaths : 0,
                damageDealt = dir != null ? dir.TotalDamageDealt : 0f,
                damageTaken = dir != null ? dir.TotalDamageTaken : 0f,
                healingDone = dir != null ? dir.TotalHealing : 0f,
                expGained = RunExpGained,
                goldGained = RunGoldGained,
                startLevel = RunStartLevel,
                endLevel = GameSession.I.Profile.level,
                directorScore = dir != null ? dir.PerformanceScore : 50f,
                directorVerdict = dir != null ? dir.GetVerdictLabel() : "Cân bằng",
                lootedItems = new List<EquipItem>(RunLootItems)
            };

            StartCoroutine(TransitionToEndGameRoutine(victory ? 1.2f : 2.2f));
        }

        private IEnumerator TransitionToEndGameRoutine(float delay)
        {
            if (!GameSession.I.LastRun.victory)
            {
                ShowBanner("TỔ ĐỘI ĐÃ GỤC NGÃ TRONG VỰC THẲM...", 2.5f);
                GameAudio.I.PlayMusic(GameMusic.Defeat);
            }
            yield return new WaitForSeconds(delay);
            GameSession.GoToScene("EndGame");
        }

        public void ShowBanner(string text, float duration = 3.2f)
        {
            BannerMessage = text;
            BannerTimer = duration;
        }

        private void TriggerSoulAnchorPartyRespawn()
        {
            SoulAnchorRespawnAvailable = false;
            Vector3 safeAnchor = (CurrentRoomIndex >= 0 && CurrentRoomIndex < Rooms.Count)
                ? (Rooms[CurrentRoomIndex].center + new Vector3(0f, 0f, -Rooms[CurrentRoomIndex].length * 0.30f))
                : Vector3.zero;

            GameAudio.I.PlaySfx(GameSfx.LevelUp, 1f);
            for (int i = 0; i < PartyUnits.Count; i++)
            {
                var h = PartyUnits[i];
                if (h == null) continue;
                Vector3 respawnPos = safeAnchor + new Vector3((i - 1.5f) * 1.6f, 0f, 0f);
                if (h.Controller != null) h.Controller.enabled = false;
                h.transform.position = respawnPos;
                if (h.Controller != null) h.Controller.enabled = true;
                h.Revive(0.75f);
                h.AddShield(h.MaxHp * 0.35f);
                h.ApplyStatus(StatusType.DefUp, 4.0f, 0f, h);
            }

            // Push nearby enemies back from the Soul Anchor respawn zone
            if (LocalHero != null)
            {
                foreach (var u in ActorUnit.AllUnits)
                {
                    if (u != null && u.Team == Team.Monster && !u.IsDead)
                    {
                        float d = Vector3.Distance(safeAnchor, u.transform.position);
                        if (d < 7.5f) u.ApplyKnockback(u.transform.position - safeAnchor, 9f);
                    }
                }
            }

            if (ScreenCombatFeedbackUI.Instance != null)
                ScreenCombatFeedbackUI.Instance.NotifyCombatSurge(new Color(1f, 0.88f, 0.35f), 0.48f);
            ShowBanner("MỎ NEO LINH HỒN KÍCH HOẠT — HỒI SINH TỔ ĐỘI (1 LẦN/TẦNG)!", 4.5f);
        }

        /// <summary>
        /// Keeps decorative props, ambient particle systems, and point lights active ONLY in CurrentRoomIndex +/- 1.
        /// Structural colliders & walls remain intact while distant rooms cost ~0 GPU draw calls / overdraw on laptop iGPUs.
        /// </summary>
        private void ApplyRoomDistanceCulling(int activeIdx)
        {
            Vector3 activeCenter = (activeIdx >= 0 && activeIdx < Rooms.Count) ? Rooms[activeIdx].center : Vector3.zero;
            for (int i = 0; i < Rooms.Count; i++)
            {
                Transform rr = Rooms[i].roomRoot;
                if (rr == null) continue;
                float dist = Vector3.Distance(Rooms[i].center, activeCenter);
                bool near = Mathf.Abs(i - activeIdx) <= 1 || dist <= 50f;
                bool visibleGeo = near || dist <= 68f;

                for (int c = 0; c < rr.childCount; c++)
                {
                    Transform ch = rr.GetChild(c);
                    string cn = ch.name;
                    if (cn.StartsWith("EnvironmentVfx", StringComparison.Ordinal) ||
                        cn.StartsWith("BiomeProps_", StringComparison.Ordinal) ||
                        cn.StartsWith("FloorStoryDecals", StringComparison.Ordinal) ||
                        cn == "VolumetricLightShafts" ||
                        cn == "WallRunes")
                    {
                        if (ch.gameObject.activeSelf != near)
                            ch.gameObject.SetActive(near);
                    }
                    else if (cn == "ModularFloorTiles" || cn == "GothicVaults")
                    {
                        if (ch.gameObject.activeSelf != visibleGeo)
                            ch.gameObject.SetActive(visibleGeo);
                    }
                    else if (cn == "GothicColonnade")
                    {
                        var lights = Rooms[i].cachedColonnadeLights;
                        if (lights != null)
                        {
                            for (int l = 0; l < lights.Length; l++)
                                if (lights[l] != null && lights[l].enabled != near)
                                    lights[l].enabled = near;
                        }
                    }
                }
            }
        }

        private static Vector3 RandomPointInRoom(DungeonRoomRuntime r, float margin)
        {
            float safeM = Mathf.Min(margin, Mathf.Min(r.width, r.length) * 0.35f);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float x = UnityEngine.Random.Range(-r.width * 0.5f + safeM, r.width * 0.5f - safeM);
                float z = UnityEngine.Random.Range(-r.length * 0.5f + safeM, r.length * 0.5f - safeM);
                Vector3 candidate = r.center + new Vector3(x, 0f, z);
                // Verify obstacle-free clearance so enemies never spawn inside pillars, statues, coffins, or barrels
                if (!Physics.CheckSphere(candidate + Vector3.up * 0.95f, 0.80f, 1 << 0, QueryTriggerInteraction.Ignore))
                    return candidate;
            }
            return r.center + new Vector3(0f, 0f, 1.5f);
        }
    }

    public class LootOrbPickup : MonoBehaviour
    {
        public EquipItem Item;
        private float _t;

        public static void Spawn(Vector3 pos, EquipItem item)
        {
            var go = new GameObject("LootOrb_" + item.rarity);
            go.transform.position = new Vector3(pos.x, 0.55f, pos.z);
            Color col = GameDB.RarityColors[(int)item.rarity];
            var orbMat = CharacterVisualFactory.MakeMat(col, 0.9f, 0.1f, col * 2.4f);
            var beamMat = CharacterVisualFactory.MakeTransparentMat(new Color(col.r, col.g, col.b, 0.32f), col);

            string pieceName = EnemyVisualArmorKit.GetEquipmentMeshPieceName(item.slot);
            ObjMeshLoader.SpawnPiece(pieceName, go.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f, orbMat, addBoxCollider: false);
            CharacterVisualFactory.Prim(PrimitiveType.Cylinder, "Beam", go.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.14f, 1.1f, 0.14f), beamMat);

            var p = go.AddComponent<LootOrbPickup>();
            p.Item = item;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            transform.position = new Vector3(transform.position.x, 0.55f + Mathf.Sin(_t * 3.5f) * 0.12f, transform.position.z);
            transform.Rotate(0f, 95f * Time.deltaTime, 0f);

            var dw = DungeonWorldBuilder.Instance;
            if (dw != null && dw.LocalHero != null && !dw.LocalHero.IsDead)
            {
                float d = Vector3.Distance(transform.position, dw.LocalHero.transform.position);
                if (d < 4.5f)
                    transform.position = Vector3.MoveTowards(transform.position, dw.LocalHero.transform.position + Vector3.up * 0.9f, 12f * Time.deltaTime);
                if (d < 1.5f)
                {
                    dw.CollectLootItem(Item);
                    Destroy(gameObject);
                }
            }
        }
    }
}
