using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AbyssGame
{
    /// <summary>
    /// Zero-GC Pooled Transparent Glass-Phantom Afterimage System.
    /// Faithfully bakes the exact real-time SkinnedMeshRenderer pose & static equipped weapon meshes
    /// of ANY character class (all 10 heroes + enemies/bosses) into crystal-clear translucent glass silhouettes.
    /// </summary>
    public sealed class GlassAfterimagePool : MonoBehaviour
    {
        private static GlassAfterimagePool _instance;
        private static Material _sharedGlassMat;
        private static readonly Dictionary<int, Material[]> _matArrays = new Dictionary<int, Material[]>(8);

        private static readonly int PropFade = Shader.PropertyToID("_Fade");
        private static readonly int PropGlassTint = Shader.PropertyToID("_GlassTint");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropBaseY = Shader.PropertyToID("_BaseY");
        private static readonly int PropCharHeight = Shader.PropertyToID("_CharHeight");

        private sealed class GhostPart
        {
            public GameObject Go;
            public Transform Tr;
            public MeshFilter Mf;
            public MeshRenderer Mr;
            public Mesh DynamicMesh; // Owned pooled mesh used for SkinnedMeshRenderer.BakeMesh
            public bool UsesDynamicMesh;
        }

        private sealed class ActiveGhost
        {
            public readonly List<GhostPart> Parts = new List<GhostPart>(8);
            public float Elapsed;
            public float Duration;
            public float BaseOpacity;
            public Color GlassTint;
            public Color RimColor;
            public float BaseY;
            public float CharHeight;
            public Vector3 OriginPos;
            public Vector3 DriftVel;
        }

        private readonly Queue<GhostPart> _partPool = new Queue<GhostPart>(64);
        private readonly Stack<ActiveGhost> _ghostPool = new Stack<ActiveGhost>(16);
        private readonly List<ActiveGhost> _activeGhosts = new List<ActiveGhost>(16);
        private readonly List<SkinnedMeshRenderer> _smrScratch = new List<SkinnedMeshRenderer>(8);
        private readonly List<MeshRenderer> _mrScratch = new List<MeshRenderer>(12);
        private MaterialPropertyBlock _mpb;
        private Transform _inactiveRoot;

        public static GlassAfterimagePool EnsureInstance()
        {
            if (_instance != null) return _instance;
            if (!Application.isPlaying) return null;

            _instance = FindObjectOfType<GlassAfterimagePool>();
            if (_instance == null)
            {
                var go = new GameObject("[GlassAfterimagePool]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<GlassAfterimagePool>();
            }
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            _mpb = new MaterialPropertyBlock();

            var rootGo = new GameObject("InactiveParts");
            rootGo.transform.SetParent(transform, false);
            rootGo.SetActive(false);
            _inactiveRoot = rootGo.transform;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            for (int i = 0; i < _activeGhosts.Count; i++)
            {
                var parts = _activeGhosts[i].Parts;
                for (int p = 0; p < parts.Count; p++)
                    if (parts[p].DynamicMesh != null) Destroy(parts[p].DynamicMesh);
            }
            while (_partPool.Count > 0)
            {
                var pt = _partPool.Dequeue();
                if (pt.DynamicMesh != null) Destroy(pt.DynamicMesh);
            }
        }

        private static Material GetSharedGlassMaterial()
        {
            if (_sharedGlassMat != null) return _sharedGlassMat;

            Shader sh = Resources.Load<Shader>("Shaders/AbyssalGlassAfterimage")
                        ?? Shader.Find("AbyssalDungeon/GlassAfterimage")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Sprites/Default");

            _sharedGlassMat = new Material(sh)
            {
                name = "M_AbyssalGlassAfterimage",
                enableInstancing = true
            };
            return _sharedGlassMat;
        }

        private static Material[] GetMaterialArray(int subMeshCount)
        {
            int count = Mathf.Clamp(subMeshCount, 1, 16);
            if (_matArrays.TryGetValue(count, out Material[] arr) && arr != null && arr[0] != null)
                return arr;

            Material mat = GetSharedGlassMaterial();
            arr = new Material[count];
            for (int i = 0; i < count; i++) arr[i] = mat;
            _matArrays[count] = arr;
            return arr;
        }

        /// <summary>
        /// Captures the exact animated character pose + held weapons of <paramref name="characterRoot"/>
        /// and spawns a translucent crystal-glass silhouette that fades out cleanly in place.
        /// </summary>
        public static void SpawnCharacterGlassAfterimage(
            Transform characterRoot,
            Color? classAccent = null,
            float duration = 0.44f,
            float baseOpacity = 0.92f,
            Vector3 driftVelocity = default)
        {
            if (characterRoot == null || !Application.isPlaying) return;
            var pool = EnsureInstance();
            if (pool == null) return;
            pool.SpawnInternal(characterRoot, classAccent, duration, baseOpacity, driftVelocity);
        }

        private void SpawnInternal(
            Transform characterRoot,
            Color? classAccent,
            float duration,
            float baseOpacity,
            Vector3 driftVelocity)
        {
            // Keep peak concurrent glass ghosts smooth on modest GPUs (oldest fades out cleanly if exceeded)
            if (_activeGhosts.Count >= 14)
                RecycleGhostAt(0);

            ActiveGhost ghost = _ghostPool.Count > 0 ? _ghostPool.Pop() : new ActiveGhost();
            ghost.Parts.Clear();
            ghost.Elapsed = 0f;
            ghost.Duration = Mathf.Max(0.16f, duration);
            ghost.BaseOpacity = Mathf.Clamp01(baseOpacity);
            ghost.OriginPos = characterRoot.position;
            ghost.DriftVel = driftVelocity;

            // Pure translucent crystal glass palette with a subtle whisper (16%) of class tint so it reads like real clear glass!
            Color pureGlassCore = new Color(0.82f, 0.91f, 1.00f, 1f);
            Color pureGlassRim = new Color(0.95f, 0.99f, 1.00f, 1f);
            if (classAccent.HasValue)
            {
                Color acc = classAccent.Value;
                pureGlassCore = Color.Lerp(pureGlassCore, acc, 0.16f);
                pureGlassRim = Color.Lerp(pureGlassRim, Color.Lerp(acc, Color.white, 0.62f), 0.22f);
            }
            ghost.GlassTint = new Color(pureGlassCore.r, pureGlassCore.g, pureGlassCore.b, 0.11f);
            ghost.RimColor = new Color(pureGlassRim.r, pureGlassRim.g, pureGlassRim.b, 0.78f);

            float minY = float.MaxValue;
            float maxY = float.MinValue;

            // 1. Bake EVERY active SkinnedMeshRenderer in the character's exact live mid-dodge pose
            _smrScratch.Clear();
            characterRoot.GetComponentsInChildren(false, _smrScratch);
            for (int i = 0; i < _smrScratch.Count; i++)
            {
                SkinnedMeshRenderer smr = _smrScratch[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                if (IsIgnoredAuxiliaryName(smr.gameObject.name)) continue;

                GhostPart part = AcquirePart(needsDynamicMesh: true);
                part.DynamicMesh.Clear(false);

                // BakeMesh(mesh, true) bakes lossyScale directly into vertices (handles 0.01 FBX rig scales like Hero_Mage!)
                smr.BakeMesh(part.DynamicMesh, true);
                if (part.DynamicMesh.normals == null || part.DynamicMesh.normals.Length == 0)
                    part.DynamicMesh.RecalculateNormals();
                part.DynamicMesh.RecalculateBounds();

                part.Mf.sharedMesh = part.DynamicMesh;
                part.Mr.sharedMaterials = GetMaterialArray(part.DynamicMesh.subMeshCount);
                part.Tr.SetParent(null, false);
                part.Tr.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                part.Tr.localScale = Vector3.one;
                part.Go.SetActive(true);

                Bounds wb = part.Mr.bounds;
                if (wb.min.y < minY) minY = wb.min.y;
                if (wb.max.y > maxY) maxY = wb.max.y;

                ghost.Parts.Add(part);
            }

            // 2. Capture active static equipped weapon/shield/helm meshes (skip VFX/particles/auras/decals!)
            _mrScratch.Clear();
            characterRoot.GetComponentsInChildren(false, _mrScratch);
            for (int i = 0; i < _mrScratch.Count; i++)
            {
                MeshRenderer mr = _mrScratch[i];
                if (mr == null || !mr.enabled) continue;
                if (mr.GetComponent<ParticleSystem>() != null || mr.GetComponent<TextMesh>() != null) continue;
                if (IsIgnoredAuxiliaryHierarchy(mr.transform, characterRoot)) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                GhostPart part = AcquirePart(needsDynamicMesh: false);
                part.Mf.sharedMesh = mf.sharedMesh;
                part.Mr.sharedMaterials = GetMaterialArray(mf.sharedMesh.subMeshCount);
                part.Tr.SetParent(null, false);
                part.Tr.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
                part.Tr.localScale = mr.transform.lossyScale;
                part.Go.SetActive(true);

                Bounds wb = part.Mr.bounds;
                if (wb.min.y < minY) minY = wb.min.y;
                if (wb.max.y > maxY) maxY = wb.max.y;

                ghost.Parts.Add(part);
            }

            if (ghost.Parts.Count == 0)
            {
                _ghostPool.Push(ghost);
                return;
            }

            ghost.BaseY = minY < float.MaxValue * 0.5f ? minY : characterRoot.position.y;
            ghost.CharHeight = (maxY > minY + 0.1f) ? (maxY - minY) : 1.9f;

            ApplyGhostProperties(ghost, 1.0f);
            _activeGhosts.Add(ghost);
        }

        private GhostPart AcquirePart(bool needsDynamicMesh)
        {
            GhostPart part = null;
            if (_partPool.Count > 0)
            {
                part = _partPool.Dequeue();
            }
            else
            {
                var go = new GameObject("GlassGhostPart");
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                part = new GhostPart
                {
                    Go = go,
                    Tr = go.transform,
                    Mf = mf,
                    Mr = mr
                };
            }

            part.UsesDynamicMesh = needsDynamicMesh;
            if (needsDynamicMesh && part.DynamicMesh == null)
            {
                part.DynamicMesh = new Mesh { name = "PooledGlassBakedPose" };
                part.DynamicMesh.MarkDynamic();
            }
            return part;
        }

        private void Update()
        {
            if (_activeGhosts.Count == 0) return;

            float dt = Time.deltaTime;
            for (int i = _activeGhosts.Count - 1; i >= 0; i--)
            {
                ActiveGhost g = _activeGhosts[i];
                g.Elapsed += dt;
                float u = Mathf.Clamp01(g.Elapsed / g.Duration);

                if (u >= 1f)
                {
                    RecycleGhostAt(i);
                    continue;
                }

                if (g.DriftVel.sqrMagnitude > 0.0001f)
                {
                    Vector3 step = g.DriftVel * dt;
                    for (int p = 0; p < g.Parts.Count; p++)
                        g.Parts[p].Tr.position += step;
                }

                ApplyGhostProperties(g, 1f - u);
            }
        }

        private void ApplyGhostProperties(ActiveGhost g, float lifeRemaining)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.Clear();
            _mpb.SetFloat(PropFade, Mathf.Clamp01(lifeRemaining * g.BaseOpacity));
            _mpb.SetColor(PropGlassTint, g.GlassTint);
            _mpb.SetColor(PropRimColor, g.RimColor);
            _mpb.SetFloat(PropBaseY, g.BaseY);
            _mpb.SetFloat(PropCharHeight, g.CharHeight);

            for (int p = 0; p < g.Parts.Count; p++)
            {
                if (g.Parts[p].Mr != null)
                    g.Parts[p].Mr.SetPropertyBlock(_mpb);
            }
        }

        private void RecycleGhostAt(int index)
        {
            ActiveGhost g = _activeGhosts[index];
            _activeGhosts.RemoveAt(index);

            for (int p = 0; p < g.Parts.Count; p++)
            {
                GhostPart part = g.Parts[p];
                if (part.Go != null)
                {
                    part.Go.SetActive(false);
                    if (_inactiveRoot != null)
                        part.Tr.SetParent(_inactiveRoot, false);
                    part.Mf.sharedMesh = null;
                    _partPool.Enqueue(part);
                }
            }
            g.Parts.Clear();
            _ghostPool.Push(g);
        }

        private static bool IsIgnoredAuxiliaryHierarchy(Transform t, Transform root)
        {
            Transform cur = t;
            while (cur != null && cur != root)
            {
                if (IsIgnoredAuxiliaryName(cur.name)) return true;
                cur = cur.parent;
            }
            return false;
        }

        private static bool IsIgnoredAuxiliaryName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            return name.IndexOf("VFX", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Aura", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Sheath", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Trail", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("ContactShadow", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("ShadowDecal", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Telegraph", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Canvas", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Reticle", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Spark", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
