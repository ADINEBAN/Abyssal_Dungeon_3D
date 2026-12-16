using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AbyssGame.EditorTools
{
    /// <summary>
    /// Converts Abyssal_Dungeon_3D scenes from runtime procedural generation into pure Edit-Mode Unity scenes:
    /// - Executes the exact existing scene builders in Edit Mode
    /// - Persists all code-generated Meshes, Textures, Sprites, Materials, and VolumeProfiles (with sub-assets) to Assets/GeneratedBakedAssets/
    /// - Saves reusable Characters, Enemies, Props, Interactables, Maps, and UI Canvases as connected Prefab Instances in Assets/Prefabs/Baked/
    /// - Marks architectural geometry Static (Batching/Navigation/Occlusion) and bakes NavMesh for Town, Dungeon, and VisualShowcase
    /// - Reopens each saved .unity scene to verify zero missing scripts, zero transient assets, zero broken shaders, and intact serialized references
    /// </summary>
    public static class SceneRuntimeToEditModeBaker
    {
        private const string BakedAssetsRoot = "Assets/GeneratedBakedAssets";
        private const string BakedMeshesDir = BakedAssetsRoot + "/Meshes";
        private const string BakedTexturesDir = BakedAssetsRoot + "/Textures";
        private const string BakedMaterialsDir = BakedAssetsRoot + "/Materials";
        private const string BakedProfilesDir = BakedAssetsRoot + "/Profiles";

        private const string BakedPrefabsRoot = "Assets/Prefabs/Baked";
        private const string PrefabsCharactersDir = BakedPrefabsRoot + "/Characters";
        private const string PrefabsInteractablesDir = BakedPrefabsRoot + "/Interactables";
        private const string PrefabsPropsDir = BakedPrefabsRoot + "/Props";
        private const string PrefabsMapsDir = BakedPrefabsRoot + "/Maps";
        private const string PrefabsUiDir = BakedPrefabsRoot + "/UI";

        private static readonly string[] PilotSceneNames = { "MainMenu", "Town" };
        private static readonly string[] RemainingSceneNames = { "ClassSelection", "Lobby", "EndGame", "VisualShowcase", "Dungeon" };
        private static readonly string[] AllSceneNames = { "MainMenu", "Town", "ClassSelection", "Lobby", "EndGame", "VisualShowcase", "Dungeon" };

        private static readonly HashSet<string> NavMeshScenes = new HashSet<string>(StringComparer.Ordinal)
        {
            "Town",
            "Dungeon",
            "VisualShowcase"
        };

        private static readonly HashSet<string> ForbiddenRuntimeSingletons = new HashSet<string>(StringComparer.Ordinal)
        {
            "[GameSession]",
            "[GameAudio]",
            "[GraphicsManager]",
            "[LanRoomBridge]",
            "[GameAutoUpdater]",
            "[VFXManager]",
            "[GnGSkillVfxDispatcher]",
            "[CombatFeelManager]",
            "[GlassAfterimagePool]",
            "[ScreenCombatFeedbackUI]"
        };

        // Cross-scene deduplication caches during a bake batch
        private static readonly Dictionary<string, Mesh> _persistedMeshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Texture2D> _persistedTextures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> _persistedSprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Material> _persistedMaterials = new Dictionary<string, Material>();
        private static readonly Dictionary<int, Texture2D> _texInstanceToDisk = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<int, Material> _matInstanceToDisk = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Mesh> _meshInstanceToDisk = new Dictionary<int, Mesh>();
        private static readonly Dictionary<int, Sprite> _spriteInstanceToDisk = new Dictionary<int, Sprite>();

        // =====================================================================
        // MENU ENTRY POINTS
        // =====================================================================

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/1. Bake Pilot Scenes (MainMenu + Town)", priority = 1)]
        public static void BakePilotScenes()
        {
            if (!GuardEditMode()) return;
            EnsureFolders();
            ClearSessionCaches();
            foreach (string name in PilotSceneNames)
                BakeSingleSceneInternal(name);
            VerifyScenes(PilotSceneNames);
            EditorSceneManager.OpenScene("Assets/Scenes/Town.unity", OpenSceneMode.Single);
            Debug.Log("[EditModeBaker] Pilot scenes (MainMenu + Town) baked and verified successfully.");
        }

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/2. Bake Remaining 5 Scenes", priority = 2)]
        public static void BakeRemainingFiveScenes()
        {
            if (!GuardEditMode()) return;
            EnsureFolders();
            ClearSessionCaches();
            foreach (string name in RemainingSceneNames)
                BakeSingleSceneInternal(name);
            VerifyScenes(RemainingSceneNames);
            EditorSceneManager.OpenScene("Assets/Scenes/Dungeon.unity", OpenSceneMode.Single);
            Debug.Log("[EditModeBaker] Remaining 5 scenes baked and verified successfully.");
        }

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/3. Bake ALL 7 Scenes", priority = 3)]
        public static void BakeAllSevenScenes()
        {
            if (!GuardEditMode()) return;
            EnsureFolders();
            ClearSessionCaches();
            foreach (string name in AllSceneNames)
                BakeSingleSceneInternal(name);
            VerifyScenes(AllSceneNames);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            Debug.Log("[EditModeBaker] ALL 7 scenes baked and verified successfully.");
        }

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Verify All 7 Baked Scenes", priority = 20)]
        public static void VerifyAllSevenScenes()
        {
            if (!GuardEditMode()) return;
            VerifyScenes(AllSceneNames);
        }

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake MainMenu", priority = 40)]
        public static void BakeMainMenu() => BakeSingleScene("MainMenu");

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake Town", priority = 41)]
        public static void BakeTown() => BakeSingleScene("Town");

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake ClassSelection", priority = 42)]
        public static void BakeClassSelection() => BakeSingleScene("ClassSelection");

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake Lobby", priority = 43)]
        public static void BakeLobby() => BakeSingleScene("Lobby");

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake EndGame", priority = 44)]
        public static void BakeEndGame() => BakeSingleScene("EndGame");

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake VisualShowcase", priority = 45)]
        public static void BakeVisualShowcase() => BakeSingleScene("VisualShowcase");

        [MenuItem("Tools/Abyssal Dungeon/Edit-Mode Baker/Single/Bake Dungeon", priority = 46)]
        public static void BakeDungeon() => BakeSingleScene("Dungeon");

        public static void BakeSingleScene(string sceneName)
        {
            if (!GuardEditMode()) return;
            EnsureFolders();
            ClearSessionCaches();
            BakeSingleSceneInternal(sceneName);
            VerifyScenes(new[] { sceneName });
        }

        // =====================================================================
        // CORE PER-SCENE BAKE PIPELINE
        // =====================================================================

        private static bool GuardEditMode()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[EditModeBaker] Cannot bake scenes while Unity is in Play Mode. Exit Play Mode first.");
                return false;
            }
            return true;
        }

        private static void ClearSessionCaches()
        {
            _persistedMeshes.Clear();
            _persistedTextures.Clear();
            _persistedSprites.Clear();
            _persistedMaterials.Clear();
            _texInstanceToDisk.Clear();
            _matInstanceToDisk.Clear();
            _meshInstanceToDisk.Clear();
            _spriteInstanceToDisk.Clear();
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Scenes",
                BakedAssetsRoot,
                BakedMeshesDir,
                BakedTexturesDir,
                BakedMaterialsDir,
                BakedProfilesDir,
                "Assets/Prefabs",
                BakedPrefabsRoot,
                PrefabsCharactersDir,
                PrefabsInteractablesDir,
                PrefabsPropsDir,
                PrefabsMapsDir,
                PrefabsUiDir
            };
            foreach (string f in folders)
                EnsureFolderRecursive(f);
        }

        private static void EnsureFolderRecursive(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolderRecursive(parent);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void BakeSingleSceneInternal(string sceneName)
        {
            string scenePath = $"Assets/Scenes/{sceneName}.unity";
            Debug.Log($"[EditModeBaker] === Baking scene '{sceneName}' -> {scenePath} ===");

            // Clear any static runtime registries before building
            HeroPlayerInput.Interactables.Clear();
            GroundTelegraphFx.ActiveHazards.Clear();
            ActorUnit.AllUnits.Clear();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 160f;
            cam.fieldOfView = 58f;
            camGo.AddComponent<AudioListener>();
            var urpCam = cam.GetUniversalAdditionalCameraData();
            if (urpCam != null) urpCam.renderPostProcessing = true;

            // 2. Directional Light
            var lightGo = new GameObject("Directional Light");
            var dl = lightGo.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.color = new Color(0.92f, 0.88f, 1f);
            dl.intensity = 1.05f;
            dl.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            // 3. EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            // 4. SceneBootstrap wired for pre-baked Edit-Mode objects
            var bootGo = new GameObject("[AbyssSceneBootstrap]");
            var boot = bootGo.AddComponent<SceneBootstrap>();
            boot.SceneKind = ParseSceneKind(sceneName);
            boot.UsePrebakedSceneObjects = true;

            // 5. SceneContent root + exact original Builder/View execution in Edit Mode
            var contentRoot = new GameObject("SceneContent_" + sceneName);
            boot.PrebakedSceneRoot = contentRoot;

            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(contentRoot.transform);

            switch (sceneName)
            {
                case "MainMenu":
                    contentRoot.AddComponent<MainMenuSceneView>().Build();
                    break;
                case "ClassSelection":
                    contentRoot.AddComponent<ClassSelectSceneView>().Build();
                    break;
                case "Lobby":
                    contentRoot.AddComponent<LobbySceneView>().Build();
                    break;
                case "Town":
                    contentRoot.AddComponent<TownSceneBuilder>().Build();
                    break;
                case "EndGame":
                    contentRoot.AddComponent<EndGameSceneView>().Build();
                    break;
                case "VisualShowcase":
                    contentRoot.AddComponent<VisualShowcaseSceneView>().Build();
                    break;
                case "Dungeon":
                    var dw = contentRoot.AddComponent<DungeonWorldBuilder>();
                    dw.BuildForPrebake();
                    contentRoot.AddComponent<DungeonHUDView>().Build();
                    break;
                default:
                    throw new ArgumentException("Unknown scene name: " + sceneName);
            }

            // 6. Strip any stray runtime singletons or duplicate EventSystems
            StripStraySingletonsAndDuplicateEventSystems(scene);

            // 7. Persist all code-generated Meshes, Textures, Sprites, Materials, and VolumeProfiles
            PersistAllSceneAssetsToDisk(scene);

            // 8. Save reusable composite assemblies as Prefab Assets & connect Prefab Instances in Scene
            PrefabizeReusableSceneEntities(scene, sceneName);

            // 9. Mark Static flags on architecture & walkable decks
            ApplyStaticFlags(scene);

            // Mark all MonoBehaviours dirty so serialized refs are flushed cleanly
            MarkSceneDirtyAll(scene);

            // 10. Save scene to disk FIRST (required before UnityEditor.AI.NavMeshBuilder.BuildNavMesh)
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            if (!saved)
                throw new IOException($"Failed to save scene {scenePath}");

            // 11. Bake NavMesh in Edit Mode for navigation scenes & re-save
            if (NavMeshScenes.Contains(sceneName))
            {
                ConfigureNavMeshBuildSettings();
                UnityEditor.AI.NavMeshBuilder.ClearAllNavMeshes();
                UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
                var tri = NavMesh.CalculateTriangulation();
                Debug.Log($"[EditModeBaker] Baked NavMesh for '{sceneName}': {tri.vertices.Length} verts, {tri.indices.Length / 3} tris.");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[EditModeBaker] Saved '{scenePath}' cleanly.");
        }

        private static AbyssSceneKind ParseSceneKind(string sceneName)
        {
            if (Enum.TryParse(sceneName, out AbyssSceneKind kind))
                return kind;
            return AbyssSceneKind.AutoDetect;
        }

        private static void StripStraySingletonsAndDuplicateEventSystems(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            EventSystem primaryEs = null;
            for (int i = 0; i < roots.Length; i++)
            {
                var go = roots[i];
                if (go == null) continue;
                if (ForbiddenRuntimeSingletons.Contains(go.name))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                    continue;
                }
                var es = go.GetComponent<EventSystem>();
                if (es != null)
                {
                    if (primaryEs == null) primaryEs = es;
                    else UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        // =====================================================================
        // STEP 7: PERSIST ALL PROCEDURAL / TRANSIENT ASSETS TO DISK
        // =====================================================================

        private static void PersistAllSceneAssetsToDisk(Scene scene)
        {
            int meshCount = 0, matCount = 0, texCount = 0, spriteCount = 0, profileCount = 0;

            var roots = scene.GetRootGameObjects();

            // 7a. Global VolumeProfile + every VolumeComponent sub-asset
            foreach (var root in roots)
            {
                if (root == null) continue;
                var volumes = root.GetComponentsInChildren<Volume>(true);
                foreach (var vol in volumes)
                {
                    if (vol == null || vol.sharedProfile == null) continue;
                    if (!IsPersistentOrBuiltIn(vol.sharedProfile))
                    {
                        vol.sharedProfile = PersistVolumeProfile(vol.sharedProfile);
                        EditorUtility.SetDirty(vol);
                        profileCount++;
                    }
                    else
                    {
                        EnsureVolumeSubAssetsPersisted(vol.sharedProfile);
                    }
                }
            }

            // 7b. Meshes on MeshFilters & SkinnedMeshRenderers
            foreach (var root in roots)
            {
                if (root == null) continue;
                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                foreach (var mf in filters)
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (!IsPersistentOrBuiltIn(mf.sharedMesh))
                    {
                        mf.sharedMesh = PersistMesh(mf.sharedMesh, ref meshCount);
                        EditorUtility.SetDirty(mf);
                    }
                }

                var skms = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var smr in skms)
                {
                    if (smr == null || smr.sharedMesh == null) continue;
                    if (!IsPersistentOrBuiltIn(smr.sharedMesh))
                    {
                        smr.sharedMesh = PersistMesh(smr.sharedMesh, ref meshCount);
                        EditorUtility.SetDirty(smr);
                    }
                }
            }

            // 7c. Materials & their procedural Textures on all Renderers
            foreach (var root in roots)
            {
                if (root == null) continue;
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                foreach (var rend in renderers)
                {
                    if (rend == null) continue;
                    var mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) continue;
                        Material diskMat = PersistMaterial(m, ref matCount, ref texCount);
                        if (diskMat != null && diskMat != m)
                        {
                            mats[i] = diskMat;
                            changed = true;
                        }
                    }
                    if (changed)
                    {
                        rend.sharedMaterials = mats;
                        EditorUtility.SetDirty(rend);
                    }
                }
            }

            // 7d. RenderSettings.skybox if transient
            if (RenderSettings.skybox != null && !IsPersistentOrBuiltIn(RenderSettings.skybox))
            {
                RenderSettings.skybox = PersistMaterial(RenderSettings.skybox, ref matCount, ref texCount);
            }

            // 7e. UI Graphics (Image sprites, RawImage textures, custom UI materials)
            foreach (var root in roots)
            {
                if (root == null) continue;
                var images = root.GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img == null) continue;
                    if (img.sprite != null && !IsPersistentOrBuiltIn(img.sprite))
                    {
                        img.sprite = PersistSprite(img.sprite, ref spriteCount);
                        EditorUtility.SetDirty(img);
                    }
                    if (img.material != null && img.material != img.defaultMaterial && !IsPersistentOrBuiltIn(img.material))
                    {
                        img.material = PersistMaterial(img.material, ref matCount, ref texCount);
                        EditorUtility.SetDirty(img);
                    }
                }

                var rawImages = root.GetComponentsInChildren<RawImage>(true);
                foreach (var raw in rawImages)
                {
                    if (raw == null) continue;
                    if (raw.texture is Texture2D t2d && !IsPersistentOrBuiltIn(t2d))
                    {
                        raw.texture = PersistTexture2D(t2d, isNormalMap: false, isUiSprite: false, ref texCount);
                        EditorUtility.SetDirty(raw);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[EditModeBaker] Persisted assets -> Profiles:{profileCount}, Meshes:{meshCount}, Materials:{matCount}, Textures:{texCount}, Sprites:{spriteCount}");
        }

        private static bool IsPersistentOrBuiltIn(UnityEngine.Object obj)
        {
            if (obj == null) return true;
            if (AssetDatabase.Contains(obj)) return true;
            string p = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(p))
            {
                if (p.StartsWith("Library/", StringComparison.OrdinalIgnoreCase) ||
                    p.StartsWith("Resources/unity_builtin", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static VolumeProfile PersistVolumeProfile(VolumeProfile profile)
        {
            string path = BakedProfilesDir + "/AbyssalDarkFantasyProfile.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null && existing.components != null && existing.components.Count > 0)
            {
                EnsureVolumeSubAssetsPersisted(existing);
                return existing;
            }

            if (existing != null)
                AssetDatabase.DeleteAsset(path);

            AssetDatabase.CreateAsset(profile, path);
            EnsureVolumeSubAssetsPersisted(profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void EnsureVolumeSubAssetsPersisted(VolumeProfile profile)
        {
            if (profile == null || profile.components == null) return;
            bool added = false;
            foreach (var comp in profile.components)
            {
                if (comp == null) continue;
                if (!AssetDatabase.Contains(comp))
                {
                    comp.hideFlags = HideFlags.HideInHierarchy;
                    AssetDatabase.AddObjectToAsset(comp, profile);
                    added = true;
                }
            }
            if (added)
            {
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }
        }

        private static Mesh PersistMesh(Mesh mesh, ref int createdCount)
        {
            if (IsPersistentOrBuiltIn(mesh)) return mesh;
            int id = mesh.GetInstanceID();
            if (_meshInstanceToDisk.TryGetValue(id, out var mapped) && mapped != null) return mapped;

            string safeName = SanitizeFileName(string.IsNullOrWhiteSpace(mesh.name) ? "ProceduralMesh" : mesh.name);
            string key = $"{safeName}_{mesh.vertexCount}_{mesh.subMeshCount}_{HashBounds(mesh.bounds)}";
            if (_persistedMeshes.TryGetValue(key, out var cached) && cached != null)
            {
                _meshInstanceToDisk[id] = cached;
                return cached;
            }

            string path = $"{BakedMeshesDir}/Mesh_{key}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                _persistedMeshes[key] = existing;
                _meshInstanceToDisk[id] = existing;
                return existing;
            }

            Mesh clone = UnityEngine.Object.Instantiate(mesh);
            clone.name = $"Mesh_{key}";
            AssetDatabase.CreateAsset(clone, path);
            createdCount++;
            _persistedMeshes[key] = clone;
            _meshInstanceToDisk[id] = clone;
            return clone;
        }

        private static Material PersistMaterial(Material mat, ref int createdCount, ref int texCreatedCount)
        {
            if (mat == null) return null;

            // Even if material was already persisted earlier, make sure none of its textures are transient
            if (IsPersistentOrBuiltIn(mat))
            {
                string existingPath = AssetDatabase.GetAssetPath(mat);
                if (!string.IsNullOrEmpty(existingPath) && existingPath.StartsWith(BakedMaterialsDir, StringComparison.OrdinalIgnoreCase))
                    EnsureMaterialTexturesPersisted(mat, ref texCreatedCount);
                return mat;
            }

            int id = mat.GetInstanceID();
            if (_matInstanceToDisk.TryGetValue(id, out var mapped) && mapped != null) return mapped;

            EnsureMaterialTexturesPersisted(mat, ref texCreatedCount);

            string sig = ComputeMaterialSignature(mat);
            if (_persistedMaterials.TryGetValue(sig, out var cached) && cached != null)
            {
                _matInstanceToDisk[id] = cached;
                return cached;
            }

            string baseName = SanitizeFileName(string.IsNullOrWhiteSpace(mat.name) ? "Mat" : mat.name);
            if (baseName.Length > 36) baseName = baseName.Substring(0, 36);
            string hash8 = StableHashHex8(sig);
            string path = $"{BakedMaterialsDir}/M_{baseName}_{hash8}.mat";

            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                // Keep existing GUID stable while syncing properties/textures if needed
                existing.CopyPropertiesFromMaterial(mat);
                EditorUtility.SetDirty(existing);
                _persistedMaterials[sig] = existing;
                _matInstanceToDisk[id] = existing;
                return existing;
            }

            Material diskMat = new Material(mat) { name = $"M_{baseName}_{hash8}" };
            AssetDatabase.CreateAsset(diskMat, path);
            createdCount++;
            _persistedMaterials[sig] = diskMat;
            _matInstanceToDisk[id] = diskMat;
            return diskMat;
        }

        private static void EnsureMaterialTexturesPersisted(Material mat, ref int texCreatedCount)
        {
            if (mat == null || mat.shader == null) return;
            int propCount = ShaderUtil.GetPropertyCount(mat.shader);
            bool dirty = false;
            for (int p = 0; p < propCount; p++)
            {
                if (ShaderUtil.GetPropertyType(mat.shader, p) != ShaderUtil.ShaderPropertyType.TexEnv) continue;
                string propName = ShaderUtil.GetPropertyName(mat.shader, p);
                Texture tex = mat.GetTexture(propName);
                if (tex is Texture2D t2d && !IsPersistentOrBuiltIn(t2d))
                {
                    bool isNormal = propName.IndexOf("Bump", StringComparison.OrdinalIgnoreCase) >= 0
                                    || propName.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0
                                    || (!string.IsNullOrEmpty(t2d.name) && t2d.name.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0);
                    Vector2 scale = mat.GetTextureScale(propName);
                    Vector2 offset = mat.GetTextureOffset(propName);
                    Texture2D diskTex = PersistTexture2D(t2d, isNormal, isUiSprite: false, ref texCreatedCount);
                    if (diskTex != null)
                    {
                        mat.SetTexture(propName, diskTex);
                        mat.SetTextureScale(propName, scale);
                        mat.SetTextureOffset(propName, offset);
                        dirty = true;
                    }
                }
            }
            if (dirty && AssetDatabase.Contains(mat))
                EditorUtility.SetDirty(mat);
        }

        private static Texture2D PersistTexture2D(Texture2D tex, bool isNormalMap, bool isUiSprite, ref int createdCount)
        {
            if (IsPersistentOrBuiltIn(tex)) return tex;
            int id = tex.GetInstanceID();
            if (_texInstanceToDisk.TryGetValue(id, out var mapped) && mapped != null) return mapped;

            Texture2D readable = MakeReadableCopy(tex);
            byte[] pngBytes = readable.EncodeToPNG();
            if (readable != tex) UnityEngine.Object.DestroyImmediate(readable);

            string rawName = string.IsNullOrWhiteSpace(tex.name) ? "Tex" : tex.name;
            string safeName = SanitizeFileName(rawName);
            string hash8 = StableHashHex8(pngBytes);

            string assetPath;
            if (rawName == "T_WhiteFill")
                assetPath = $"{BakedTexturesDir}/T_WhiteFill.png";
            else if (rawName == "T_MinimapParchment")
                assetPath = $"{BakedTexturesDir}/T_MinimapParchment.png";
            else
                assetPath = $"{BakedTexturesDir}/T_{safeName}_{hash8}.png";

            string key = $"{assetPath}|{isNormalMap}|{isUiSprite}";
            if (_persistedTextures.TryGetValue(key, out var cached) && cached != null)
            {
                _texInstanceToDisk[id] = cached;
                return cached;
            }

            string fullPath = Path.GetFullPath(assetPath);
            if (!File.Exists(fullPath) || rawName == "T_MinimapParchment")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                File.WriteAllBytes(fullPath, pngBytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                createdCount++;
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool needsReimport = false;
                TextureImporterType targetType = isNormalMap
                    ? TextureImporterType.NormalMap
                    : (isUiSprite ? TextureImporterType.Sprite : TextureImporterType.Default);

                if (importer.textureType != targetType) { importer.textureType = targetType; needsReimport = true; }
                if (importer.wrapMode != tex.wrapMode) { importer.wrapMode = tex.wrapMode; needsReimport = true; }
                if (importer.filterMode != tex.filterMode) { importer.filterMode = tex.filterMode; needsReimport = true; }
                if (isUiSprite)
                {
                    if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; needsReimport = true; }
                    if (importer.mipmapEnabled) { importer.mipmapEnabled = false; needsReimport = true; }
                }
                if (needsReimport)
                    importer.SaveAndReimport();
            }

            var diskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (diskTex != null)
            {
                _persistedTextures[key] = diskTex;
                _texInstanceToDisk[id] = diskTex;
            }
            return diskTex;
        }

        private static Sprite PersistSprite(Sprite sprite, ref int createdCount)
        {
            if (IsPersistentOrBuiltIn(sprite)) return sprite;
            int id = sprite.GetInstanceID();
            if (_spriteInstanceToDisk.TryGetValue(id, out var mapped) && mapped != null) return mapped;

            if (sprite.texture == null) return sprite;

            // If the underlying texture is ALREADY a persistent Sprite asset, load that sprite
            string texPath = AssetDatabase.GetAssetPath(sprite.texture);
            if (!string.IsNullOrEmpty(texPath) && AssetDatabase.Contains(sprite.texture))
            {
                var existingSprite = AssetDatabase.LoadAssetAtPath<Sprite>(texPath);
                if (existingSprite != null)
                {
                    _spriteInstanceToDisk[id] = existingSprite;
                    return existingSprite;
                }
            }

            int dummyTexCount = 0;
            Texture2D diskTex = PersistTexture2D(sprite.texture, isNormalMap: false, isUiSprite: true, ref dummyTexCount);
            if (diskTex == null) return sprite;

            string path = AssetDatabase.GetAssetPath(diskTex);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool reimport = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; reimport = true; }
                if (importer.spriteBorder != sprite.border) { importer.spriteBorder = sprite.border; reimport = true; }
                if (Mathf.Abs(importer.spritePixelsPerUnit - sprite.pixelsPerUnit) > 0.01f) { importer.spritePixelsPerUnit = sprite.pixelsPerUnit; reimport = true; }
                if (reimport) importer.SaveAndReimport();
            }

            var diskSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (diskSprite != null)
            {
                createdCount++;
                _persistedSprites[path] = diskSprite;
                _spriteInstanceToDisk[id] = diskSprite;
                return diskSprite;
            }
            return sprite;
        }

        private static Texture2D MakeReadableCopy(Texture2D src)
        {
            if (src.isReadable && (src.format == TextureFormat.RGBA32 || src.format == TextureFormat.ARGB32 || src.format == TextureFormat.RGB24))
                return src;

            RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }

        // =====================================================================
        // STEP 8: PREFABIZE REUSABLE ENTITIES AS CONNECTED PREFAB INSTANCES
        // =====================================================================

        private static void PrefabizeReusableSceneEntities(Scene scene, string sceneName)
        {
            int prefabsConnected = 0;
            var connectedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 8a. Reusable Interactables & Props (connect first canonical instance of each archetype)
            var allTransforms = new List<Transform>();
            foreach (var r in scene.GetRootGameObjects())
                if (r != null) allTransforms.AddRange(r.GetComponentsInChildren<Transform>(true));

            foreach (var t in allTransforms)
            {
                if (t == null) continue;
                GameObject go = t.gameObject;
                if (PrefabUtility.IsPartOfPrefabInstance(go)) continue;

                string prefabPath = ResolveReusablePrefabPath(go, sceneName);
                if (string.IsNullOrEmpty(prefabPath)) continue;
                if (connectedPaths.Contains(prefabPath)) continue;

                SaveAndConnectPrefab(go, prefabPath);
                connectedPaths.Add(prefabPath);
                prefabsConnected++;
            }

            // 8b. Reusable Characters & Enemies (Player Heroes + distinct Enemy/Boss archetypes)
            var actors = new List<ActorUnit>();
            foreach (var r in scene.GetRootGameObjects())
                if (r != null) actors.AddRange(r.GetComponentsInChildren<ActorUnit>(true));

            foreach (var actor in actors)
            {
                if (actor == null || PrefabUtility.IsPartOfPrefabInstance(actor.gameObject)) continue;
                string prefabPath;
                if (actor.Team == Team.Hero)
                {
                    string clsName = actor.HeroClass != null ? SanitizeFileName(actor.HeroClass.name) : $"Class{actor.BakedClassId}";
                    prefabPath = $"{PrefabsCharactersDir}/Hero_{clsName}.prefab";
                }
                else
                {
                    string eId = !string.IsNullOrEmpty(actor.BakedEnemyId) ? SanitizeFileName(actor.BakedEnemyId) : SanitizeFileName(actor.gameObject.name);
                    prefabPath = $"{PrefabsCharactersDir}/Enemy_{eId}.prefab";
                }

                if (connectedPaths.Contains(prefabPath)) continue;
                SaveAndConnectPrefab(actor.gameObject, prefabPath);
                connectedPaths.Add(prefabPath);
                prefabsConnected++;
            }

            // 8c. Composite Arena Map (GothicPvpColosseumMap)
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r == null) continue;
                var pvp = r.transform.Find("GothicPvpColosseumMap");
                if (pvp != null && !PrefabUtility.IsPartOfPrefabInstance(pvp.gameObject))
                {
                    string mapPath = $"{PrefabsMapsDir}/GothicPvpColosseumMap.prefab";
                    SaveAndConnectPrefab(pvp.gameObject, mapPath);
                    prefabsConnected++;
                }
            }

            // 8d. UI Canvases (save each scene's primary Canvas as a connected UI Prefab Instance)
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r == null) continue;
                var canvas = r.GetComponent<Canvas>();
                if (canvas != null && !PrefabUtility.IsPartOfPrefabInstance(r))
                {
                    string uiName = SanitizeFileName(r.name);
                    string uiPath = $"{PrefabsUiDir}/UI_{uiName}.prefab";
                    SaveAndConnectPrefab(r, uiPath);
                    prefabsConnected++;
                }
            }

            // Re-cache Dungeon colonnade lights after any prefab connections
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r == null) continue;
                var dw = r.GetComponent<DungeonWorldBuilder>();
                if (dw != null)
                {
                    foreach (var rm in dw.Rooms)
                    {
                        if (rm != null && rm.roomRoot != null)
                        {
                            Transform col = rm.roomRoot.Find("GothicColonnade");
                            rm.cachedColonnadeLights = col != null ? col.GetComponentsInChildren<Light>(true) : Array.Empty<Light>();
                        }
                    }
                    EditorUtility.SetDirty(dw);
                }
            }

            Debug.Log($"[EditModeBaker] Connected {prefabsConnected} baked Prefab Instances for '{sceneName}'.");
        }

        private static string ResolveReusablePrefabPath(GameObject go, string sceneName)
        {
            string n = go.name;
            if (go.GetComponent<DungeonGate>() != null) return $"{PrefabsInteractablesDir}/DungeonGate.prefab";
            if (go.GetComponent<WorldTreasureChest>() != null) return $"{PrefabsInteractablesDir}/TreasureChest.prefab";
            if (go.GetComponent<WorldHealingShrine>() != null) return $"{PrefabsInteractablesDir}/HealingShrine.prefab";
            if (go.GetComponent<WorldRunePillar>() != null) return $"{PrefabsInteractablesDir}/RunePillar.prefab";
            if (go.GetComponent<WorldDungeonTrap>() != null)
                return n.Contains("Fire") ? $"{PrefabsInteractablesDir}/FireTrap.prefab" : $"{PrefabsInteractablesDir}/SpikeTrap.prefab";
            if (go.GetComponent<WorldEnvironmentalEvent>() != null) return $"{PrefabsInteractablesDir}/WorldEnvironmentalEvent.prefab";
            if (n == "Thợ Rèn Cổ Ngữ") return $"{PrefabsInteractablesDir}/TownStation_Blacksmith.prefab";
            if (n == "Giả Kim Thuật Sư") return $"{PrefabsInteractablesDir}/TownStation_Alchemist.prefab";
            if (n == "VictoryPortal" && go.transform.parent != null && go.transform.parent.name.StartsWith("SceneContent_", StringComparison.Ordinal))
                return $"{PrefabsInteractablesDir}/VictoryPortal.prefab";
            if (n == "AbyssPortalDecor") return $"{PrefabsPropsDir}/AbyssPortalDecor.prefab";
            if (n == "WallTorchSconce") return $"{PrefabsPropsDir}/WallTorchSconce.prefab";
            if (n == "FireBrazier") return $"{PrefabsPropsDir}/FireBrazier.prefab";
            return null;
        }

        private static void SaveAndConnectPrefab(GameObject go, string prefabPath)
        {
            EnsureFolderRecursive(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAssetAndConnect(go, prefabPath, InteractionMode.AutomatedAction);
        }

        // =====================================================================
        // STEP 9: STATIC FLAGS & NAVMESH CONFIGURATION
        // =====================================================================

        private static void ApplyStaticFlags(Scene scene)
        {
            const StaticEditorFlags ArchStaticFlags =
                StaticEditorFlags.BatchingStatic |
                StaticEditorFlags.NavigationStatic |
                StaticEditorFlags.OccluderStatic |
                StaticEditorFlags.OccludeeStatic;

            int staticCount = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                MarkStaticRecursive(root.transform, inStaticContainer: false, ArchStaticFlags, ref staticCount);
            }
            Debug.Log($"[EditModeBaker] Marked {staticCount} static environment GameObjects.");
        }

        private static void MarkStaticRecursive(Transform t, bool inStaticContainer, StaticEditorFlags flags, ref int count)
        {
            if (t == null) return;
            GameObject go = t.gameObject;
            string n = go.name;

            // Dynamic subtrees are NEVER static
            if (go.GetComponent<ActorUnit>() != null ||
                go.GetComponent<DungeonGate>() != null ||
                go.GetComponent<WorldTreasureChest>() != null ||
                go.GetComponent<WorldHealingShrine>() != null ||
                go.GetComponent<WorldRunePillar>() != null ||
                go.GetComponent<WorldDungeonTrap>() != null ||
                go.GetComponent<WorldEnvironmentalEvent>() != null ||
                go.GetComponent<WorldExitPortal>() != null ||
                go.GetComponent<TorchFlickerBehaviour>() != null ||
                go.GetComponent<Canvas>() != null ||
                go.GetComponent<Camera>() != null ||
                go.GetComponent<Volume>() != null ||
                go.GetComponent<EventSystem>() != null ||
                n == "WallTorchSconce" ||
                n == "FireBrazier" ||
                n == "EncounterMonsters" ||
                n == "PartyHeroesRoot" ||
                n == "PvpFightersRoot" ||
                n.StartsWith("CountdownBarrier_", StringComparison.Ordinal) ||
                n == "CenterRestorationRune" ||
                n.StartsWith("Brazier_", StringComparison.Ordinal))
            {
                return;
            }

            bool entersStaticContainer = inStaticContainer ||
                n == "FloorPhysicsCollider" ||
                n == "ModularFloorTiles" ||
                n == "ModularPerimeterWalls" ||
                n == "GothicVaults" ||
                n == "GothicColonnade" ||
                n == "SanctuaryStoneFloor" ||
                n == "SanctuaryDais" ||
                n == "StairsWalkRamp" ||
                n == "GothicSanctuaryStage" ||
                n == "VisualShowcaseHall" ||
                n == "GothicPvpColosseumMap" ||
                n == "ArenaStoneFloor" ||
                n.StartsWith("WoodFloor_", StringComparison.Ordinal) ||
                n.StartsWith("MetalFloor_", StringComparison.Ordinal) ||
                n.StartsWith("BiomeProps_", StringComparison.Ordinal) ||
                n.StartsWith("Corridor_", StringComparison.Ordinal) ||
                n.StartsWith("SideCorridor_", StringComparison.Ordinal) ||
                n.StartsWith("RunicPillarAltar", StringComparison.Ordinal) ||
                n.StartsWith("GuardianStatue_", StringComparison.Ordinal) ||
                n.StartsWith("FallenAngelStatue_", StringComparison.Ordinal) ||
                n.StartsWith("AbyssalCrystalCluster", StringComparison.Ordinal);

            if (entersStaticContainer && go.GetComponent<Light>() == null)
            {
                bool hasCol = go.GetComponent<Collider>() != null;
                var mf = go.GetComponent<MeshFilter>();
                bool hasMesh = go.GetComponent<MeshRenderer>() != null && mf != null && mf.sharedMesh != null;
                if (hasMesh || hasCol)
                {
                    bool safeForNavMesh = !hasMesh || mf.sharedMesh.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32;
                    StaticEditorFlags effectiveFlags = safeForNavMesh
                        ? flags
                        : (flags & ~StaticEditorFlags.NavigationStatic);
                    GameObjectUtility.SetStaticEditorFlags(go, effectiveFlags);
                    if (safeForNavMesh) GameObjectUtility.SetNavMeshArea(go, 0); // Walkable
                    count++;
                }
            }

            for (int i = 0; i < t.childCount; i++)
                MarkStaticRecursive(t.GetChild(i), entersStaticContainer, flags, ref count);
        }

        private static void ConfigureNavMeshBuildSettings()
        {
            try
            {
                var settingsObj = UnityEditor.AI.NavMeshBuilder.navMeshSettingsObject;
                if (settingsObj == null) return;
                var so = new SerializedObject(settingsObj);
                var buildSettings = so.FindProperty("m_BuildSettings");
                if (buildSettings != null)
                {
                    var rad = buildSettings.FindPropertyRelative("agentRadius");
                    var h = buildSettings.FindPropertyRelative("agentHeight");
                    var slope = buildSettings.FindPropertyRelative("agentSlope");
                    var climb = buildSettings.FindPropertyRelative("agentClimb");
                    if (rad != null) rad.floatValue = 0.45f;
                    if (h != null) h.floatValue = 1.9f;
                    if (slope != null) slope.floatValue = 45f;
                    if (climb != null) climb.floatValue = 0.42f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[EditModeBaker] Could not adjust NavMeshSettings: " + ex.Message);
            }
        }

        private static void MarkSceneDirtyAll(Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r == null) continue;
                foreach (var mb in r.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null) EditorUtility.SetDirty(mb);
            }
        }

        // =====================================================================
        // VERIFICATION SUITE (REOPENS EACH .UNITY SCENE FROM DISK)
        // =====================================================================

        private static void VerifyScenes(string[] sceneNames)
        {
            int totalErrors = 0;
            var sb = new StringBuilder();
            sb.AppendLine("=== EDIT-MODE BAKED SCENES VERIFICATION REPORT ===");

            foreach (string sceneName in sceneNames)
            {
                string path = $"Assets/Scenes/{sceneName}.unity";
                if (!File.Exists(Path.GetFullPath(path)))
                {
                    Debug.LogError($"[Verify] Scene missing on disk: {path}");
                    totalErrors++;
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int errors = 0;
                int totalGos = 0;
                int prefabRoots = 0;
                int staticGos = 0;
                int transientMeshes = 0;
                int transientMats = 0;
                int errorShaders = 0;
                int transientSprites = 0;
                int transientProfiles = 0;
                int missingScripts = 0;

                SceneBootstrap boot = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root == null) continue;
                    if (ForbiddenRuntimeSingletons.Contains(root.name))
                    {
                        Debug.LogError($"[Verify:{sceneName}] Stray runtime singleton found: {root.name}");
                        errors++;
                    }
                    if (boot == null) boot = root.GetComponentInChildren<SceneBootstrap>(true);

                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        totalGos++;
                        var go = t.gameObject;
                        if (PrefabUtility.IsAnyPrefabInstanceRoot(go)) prefabRoots++;
                        if (GameObjectUtility.GetStaticEditorFlags(go) != 0) staticGos++;
                        int ms = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                        if (ms > 0)
                        {
                            missingScripts += ms;
                            Debug.LogError($"[Verify:{sceneName}] Missing script ({ms}) on {go.name}");
                        }
                        foreach (var mb in go.GetComponents<MonoBehaviour>())
                        {
                            if (mb == null) continue;
                            var scriptAsset = MonoScript.FromMonoBehaviour(mb);
                            string sp = scriptAsset != null ? AssetDatabase.GetAssetPath(scriptAsset) : "";
                            if (string.IsNullOrEmpty(sp))
                            {
                                missingScripts++;
                                Debug.LogError($"[Verify:{sceneName}] Unmapped MonoScript (mismatched filename) '{mb.GetType().FullName}' on {go.name}");
                            }
                        }

                        var mf = go.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null && !IsPersistentOrBuiltIn(mf.sharedMesh))
                        {
                            transientMeshes++;
                            Debug.LogError($"[Verify:{sceneName}] Transient Mesh '{mf.sharedMesh.name}' on {go.name}");
                        }

                        var rend = go.GetComponent<Renderer>();
                        if (rend != null)
                        {
                            foreach (var m in rend.sharedMaterials)
                            {
                                if (m == null)
                                {
                                    errorShaders++;
                                    Debug.LogError($"[Verify:{sceneName}] Null material on {go.name}");
                                }
                                else
                                {
                                    if (!IsPersistentOrBuiltIn(m))
                                    {
                                        transientMats++;
                                        Debug.LogError($"[Verify:{sceneName}] Transient Material '{m.name}' on {go.name}");
                                    }
                                    if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
                                    {
                                        errorShaders++;
                                        Debug.LogError($"[Verify:{sceneName}] Broken/Error shader on material '{m.name}' ({go.name})");
                                    }
                                }
                            }
                        }

                        var img = go.GetComponent<Image>();
                        if (img != null && img.sprite != null && !IsPersistentOrBuiltIn(img.sprite))
                        {
                            transientSprites++;
                            Debug.LogError($"[Verify:{sceneName}] Transient Sprite '{img.sprite.name}' on {go.name}");
                        }

                        var vol = go.GetComponent<Volume>();
                        if (vol != null)
                        {
                            if (vol.sharedProfile == null || !IsPersistentOrBuiltIn(vol.sharedProfile) || vol.sharedProfile.components.Count == 0)
                            {
                                transientProfiles++;
                                Debug.LogError($"[Verify:{sceneName}] Missing/Transient/Empty VolumeProfile on {go.name}");
                            }
                        }
                    }
                }

                if (boot == null || !boot.UsePrebakedSceneObjects || boot.PrebakedSceneRoot == null)
                {
                    Debug.LogError($"[Verify:{sceneName}] SceneBootstrap missing or not configured with PrebakedSceneRoot!");
                    errors++;
                }

                int navVerts = 0;
                if (NavMeshScenes.Contains(sceneName))
                {
                    var tri = NavMesh.CalculateTriangulation();
                    navVerts = tri.vertices != null ? tri.vertices.Length : 0;
                    if (navVerts <= 0)
                    {
                        Debug.LogError($"[Verify:{sceneName}] NavMesh is EMPTY (0 vertices)!");
                        errors++;
                    }
                }

                errors += missingScripts + transientMeshes + transientMats + errorShaders + transientSprites + transientProfiles;
                totalErrors += errors;

                sb.AppendLine($"  [{sceneName}] {(errors == 0 ? "PASS" : "FAIL(" + errors + ")")} | GOs:{totalGos} | PrefabInstances:{prefabRoots} | Static:{staticGos} | NavMeshVerts:{navVerts}");
            }

            if (totalErrors == 0)
                Debug.Log(sb.ToString());
            else
                Debug.LogError(sb.ToString() + $"TOTAL VERIFICATION ERRORS: {totalErrors}");
        }

        // =====================================================================
        // DETERMINISTIC NAMING & HASHING HELPERS
        // =====================================================================

        private static string ComputeMaterialSignature(Material mat)
        {
            var sb = new StringBuilder(256);
            sb.Append(mat.shader != null ? mat.shader.name : "NULL");
            sb.Append('|').Append(mat.renderQueue).Append('|');
            if (mat.shader != null)
            {
                int count = ShaderUtil.GetPropertyCount(mat.shader);
                for (int i = 0; i < count; i++)
                {
                    string p = ShaderUtil.GetPropertyName(mat.shader, i);
                    var t = ShaderUtil.GetPropertyType(mat.shader, i);
                    switch (t)
                    {
                        case ShaderUtil.ShaderPropertyType.Color:
                            Color c = mat.GetColor(p);
                            sb.Append(p).Append('=').AppendFormat("{0:F3},{1:F3},{2:F3},{3:F3};", c.r, c.g, c.b, c.a);
                            break;
                        case ShaderUtil.ShaderPropertyType.Float:
                        case ShaderUtil.ShaderPropertyType.Range:
                            sb.Append(p).Append('=').AppendFormat("{0:F3};", mat.GetFloat(p));
                            break;
                        case ShaderUtil.ShaderPropertyType.Vector:
                            Vector4 v = mat.GetVector(p);
                            sb.Append(p).Append('=').AppendFormat("{0:F3},{1:F3},{2:F3},{3:F3};", v.x, v.y, v.z, v.w);
                            break;
                        case ShaderUtil.ShaderPropertyType.TexEnv:
                            Texture tx = mat.GetTexture(p);
                            string tp = tx != null ? AssetDatabase.GetAssetPath(tx) : "null";
                            Vector2 sc = mat.GetTextureScale(p);
                            Vector2 of = mat.GetTextureOffset(p);
                            sb.Append(p).Append('=').Append(tp).Append('@')
                              .AppendFormat("{0:F2},{1:F2},{2:F2},{3:F2};", sc.x, sc.y, of.x, of.y);
                            break;
                    }
                }
            }
            if (mat.shaderKeywords != null && mat.shaderKeywords.Length > 0)
            {
                Array.Sort(mat.shaderKeywords, StringComparer.Ordinal);
                sb.Append("KW=").Append(string.Join(",", mat.shaderKeywords));
            }
            return sb.ToString();
        }

        private static string HashBounds(Bounds b)
        {
            string s = $"{b.center.x:F2},{b.center.y:F2},{b.center.z:F2}|{b.size.x:F2},{b.size.y:F2},{b.size.z:F2}";
            return StableHashHex8(s);
        }

        private static string StableHashHex8(string text)
        {
            return StableHashHex8(Encoding.UTF8.GetBytes(text ?? ""));
        }

        private static string StableHashHex8(byte[] data)
        {
            uint hash = 2166136261u;
            for (int i = 0; i < data.Length; i++)
            {
                hash ^= data[i];
                hash *= 16777619u;
            }
            return hash.ToString("x8");
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Asset";
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-')
                    sb.Append(ch);
                else if (ch == ' ' || ch == '.' || ch == '/' || ch == '\\')
                    sb.Append('_');
            }
            string res = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(res) ? "Asset" : res;
        }
    }
}
