using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AbyssGame
{
    /// <summary>
    /// AAA Combat Juice, Hit-Stop, Pooled 3D Curved Slash Ribbons, Pooled Directional Hit Sparks,
    /// Renderer Flash, Stylish Combo Counter, and 3D Status Effect Auras (Phase 3 Scalable VFX & game-feel skill).
    /// </summary>
    public class CombatFeelManager : MonoBehaviour
    {
        private static CombatFeelManager _inst;
        public static CombatFeelManager I
        {
            get
            {
                if (_inst == null)
                {
                    _inst = FindObjectOfType<CombatFeelManager>();
                    if (_inst == null)
                    {
                        var go = new GameObject("[CombatFeelManager]");
                        DontDestroyOnLoad(go);
                        _inst = go.AddComponent<CombatFeelManager>();
                    }
                }
                return _inst;
            }
        }

        // Stylish Live Combo Counter for Local Player
        public int ComboCount { get; private set; }
        public int MaxRunCombo { get; private set; }
        public float ComboTimer { get; private set; }
        public const float ComboDecayDuration = 4.2f;

        private int _hitStopToken;
        private bool _inHitStop;
        private Shader _slashShader;

        private void Awake()
        {
            if (_inst != null && _inst != this) { Destroy(gameObject); return; }
            _inst = this;
            DontDestroyOnLoad(gameObject);
        }

        public void ResetRunCombo()
        {
            ComboCount = 0;
            MaxRunCombo = 0;
            ComboTimer = 0f;
        }

        public void RecordPlayerHit(bool crit, bool heavyOrFinisher, bool staggerBreak)
        {
            ComboCount += staggerBreak ? 3 : (heavyOrFinisher ? 2 : 1);
            if (ComboCount > MaxRunCombo) MaxRunCombo = ComboCount;
            ComboTimer = ComboDecayDuration;
        }

        public string GetComboRankLabel(out Color rankColor)
        {
            if (ComboCount >= 35) { rankColor = new Color(1f, 0.32f, 0.58f); return "SS • ABYSSAL SLAYER!"; }
            if (ComboCount >= 22) { rankColor = new Color(1f, 0.78f, 0.22f); return "S • HUYỀN THOẠI"; }
            if (ComboCount >= 14) { rankColor = new Color(0.75f, 0.42f, 1.0f); return "A • TÀN KHỐC"; }
            if (ComboCount >= 8)  { rankColor = new Color(0.32f, 0.85f, 1.0f); return "B • ĐIÊU LUYỆN"; }
            if (ComboCount >= 4)  { rankColor = new Color(0.45f, 0.95f, 0.55f); return "C • LIÊN KÍCH"; }
            rankColor = new Color(0.88f, 0.88f, 0.92f);
            return "ĐÒN ĐÁNH";
        }

        private void Update()
        {
            if (ComboTimer > 0f && Time.timeScale > 0.01f)
            {
                ComboTimer -= Time.unscaledDeltaTime;
                if (ComboTimer <= 0f)
                {
                    ComboTimer = 0f;
                    ComboCount = 0;
                }
            }
        }

        /// <summary>
        /// Safe Realtime Hit-Stop (game-feel Pattern 2):
        /// Freezes simulation briefly on WaitForSecondsRealtime using a monotonic token so overlapping crits
        /// never get stuck at slow-mo and Pause (Time.timeScale == 0) is strictly respected.
        /// </summary>
        public void TriggerHitStop(float duration = 0.042f, float slowScale = 0.05f)
        {
            if (Time.timeScale < 0.005f && !_inHitStop) return;
            duration = Mathf.Clamp(duration, 0.018f, 0.095f);
            _hitStopToken++;
            StartCoroutine(HitStopRoutine(_hitStopToken, duration, Mathf.Clamp(slowScale, 0.02f, 0.25f)));
        }

        private IEnumerator HitStopRoutine(int token, float duration, float slowScale)
        {
            _inHitStop = true;
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(duration);
            if (token == _hitStopToken)
            {
                _inHitStop = false;
                if (Time.timeScale > 0.001f)
                    Time.timeScale = 1f;
            }
        }

        /// <summary>
        /// Single authoritative signature VFX color per hero class so Basic, Heavy, Q, 2, E, R, Trails,
        /// and Projectiles share 100% cohesive class color identity across all 10 classes.
        /// </summary>
        public static Color GetUnifiedClassVfxColor(int classId, Color fallback = default)
        {
            switch (classId)
            {
                case 0: return new Color(0.45f, 0.78f, 1.00f); // Knight: icy Kaze steel-azure
                case 1: return new Color(0.32f, 0.76f, 1.00f); // Guardian: royal steel-cyan
                case 2: return new Color(0.98f, 0.16f, 0.18f); // Berserker: Hayate blood-crimson
                case 3: return new Color(0.80f, 0.24f, 1.00f); // Assassin: Tsubame amethyst-crimson
                case 4: return new Color(0.26f, 0.96f, 0.62f); // Ranger: emerald-jade wind
                case 5: return new Color(0.24f, 0.72f, 1.00f); // Mage: starlight sapphire-azure
                case 6: return new Color(0.84f, 0.18f, 0.96f); // Warlock: abyssal magenta-violet
                case 7: return new Color(1.00f, 0.68f, 0.18f); // Monk: radiant martial chi amber-gold
                case 8: return new Color(0.38f, 0.96f, 0.26f); // Druid: sunlit forest-lime emerald
                case 9: return new Color(1.00f, 0.84f, 0.34f); // Cleric: sacred cathedral gold
                default: return fallback != default ? fallback : new Color(0.85f, 0.88f, 0.95f);
            }
        }

        /// <summary>
        /// Spawns clean, color-synchronized calligraphic 360-degree cyclone slash ribbons for E / R / SelfAoE skills
        /// (replaces hardcoded-gold meshes so every class's E & R stay crisp, readable, and color-matched in 4-player combat!).
        /// </summary>
        public void SpawnCalligraphicWhirlwind(
            Vector3 worldOrigin,
            Quaternion facingRot,
            float radius,
            Color edgeColor,
            bool isUltimate = false,
            float scaleMult = 1.0f)
        {
            Color razorWhite = Color.Lerp(new Color(0.95f, 0.98f, 1.0f, 1f), edgeColor, 0.14f);
            float r = Mathf.Clamp(radius, 1.35f, 3.4f) * scaleMult;
            float w = (isUltimate ? 0.82f : 0.66f) * scaleMult;
            float dur = isUltimate ? 0.36f : 0.28f;

            // Primary wide sweeping calligraphic arc
            SpawnSlashArc(worldOrigin, facingRot, r, 235f, -12f, razorWhite, edgeColor, dur, w, false);
            // Opposing staggered reverse ribbon completing full 360 sweep cleanly
            StartCoroutine(SpawnDelayedCrossArc(0.045f, worldOrigin + Vector3.up * 0.16f, facingRot * Quaternion.Euler(0f, 155f, 0f),
                r * 1.06f, 235f, 16f, razorWhite, edgeColor, dur * 1.08f, w * 0.88f, true));
            if (isUltimate)
            {
                // Elevated razor accent crescent on Ultimate R only (high drama, zero screen clutter!)
                StartCoroutine(SpawnDelayedCrossArc(0.090f, worldOrigin + Vector3.up * 0.36f, facingRot * Quaternion.Euler(0f, -75f, 0f),
                    r * 1.14f, 245f, -24f, razorWhite, edgeColor, dur * 1.16f, w * 0.78f, false));
            }
        }

        /// <summary>
        /// Spawns a pooled calligraphic 3D razor-steel crescent slash ribbon (Kaze / Mukaikaze / Hayate style)
        /// driven by AbyssalSwordSlash.shader (white-steel cutting core + class-accent fringe + dark ink shadow wake).
        /// </summary>
        public void SpawnSlashArc(
            Vector3 worldOrigin,
            Quaternion facingRot,
            float radius,
            float arcDegrees,
            float tiltDegrees,
            Color coreColor,
            Color edgeColor,
            float duration = 0.22f,
            float ribbonWidth = 0.68f,
            bool reverseSweep = false)
        {
            if (_slashShader == null)
            {
                _slashShader = Resources.Load<Shader>("Shaders/AbyssalSwordSlash");
                if (_slashShader == null) _slashShader = Shader.Find("AbyssalDungeon/SwordSlash");
                if (_slashShader == null) _slashShader = Resources.Load<Shader>("Shaders/AbyssalWeaponTrail");
                if (_slashShader == null) _slashShader = Shader.Find("AbyssalDungeon/WeaponTrail");
            }

            Quaternion rot = facingRot * Quaternion.Euler(0f, 0f, tiltDegrees);
            var fx = GameObjectPool.GetSlashArc(worldOrigin, rot);
            fx.Init(_slashShader, radius, arcDegrees, ribbonWidth, coreColor, edgeColor, duration, reverseSweep);
        }

        /// <summary>
        /// Spawns intersecting multi-angle calligraphic razor sword arcs (Tsubame Gaeshi / Hayate finisher style):
        /// 2 or 3 crisp overlapping ribbons at contrasting diagonal angles with staggered whip-reveal timing.
        /// </summary>
        public void SpawnTsubameCrossSlash(
            Vector3 worldOrigin,
            Quaternion facingRot,
            float radius,
            float arcDegrees,
            Color edgeColor,
            float duration = 0.26f,
            float ribbonWidth = 0.72f,
            bool tripleCross = false)
        {
            Color razorWhite = Color.Lerp(new Color(0.95f, 0.98f, 1.0f, 1f), edgeColor, 0.14f);
            // Primary sweeping diagonal arc
            SpawnSlashArc(worldOrigin, facingRot, radius, arcDegrees, -24f, razorWhite, edgeColor, duration, ribbonWidth, false);
            // Intersecting opposing diagonal razor arc (Tsubame Gaeshi cross-cut!)
            StartCoroutine(SpawnDelayedCrossArc(0.032f, worldOrigin + Vector3.up * 0.08f, facingRot,
                radius * 1.06f, arcDegrees * 1.04f, 32f, razorWhite, edgeColor, duration * 1.06f, ribbonWidth * 0.90f, true));
            if (tripleCross)
            {
                // Third sleek horizontal wind-cut filament binding the X-cross cleanly
                StartCoroutine(SpawnDelayedCrossArc(0.062f, worldOrigin + Vector3.up * 0.03f, facingRot,
                    radius * 1.12f, Mathf.Min(215f, arcDegrees * 1.14f), 2f, razorWhite, edgeColor, duration * 1.12f, ribbonWidth * 0.70f, false));
            }
        }

        private IEnumerator SpawnDelayedCrossArc(
            float delay,
            Vector3 pos,
            Quaternion rot,
            float radius,
            float arcDeg,
            float tiltDeg,
            Color core,
            Color edge,
            float dur,
            float width,
            bool reverse)
        {
            yield return new WaitForSeconds(delay);
            SpawnSlashArc(pos, rot, radius, arcDeg, tiltDeg, core, edge, dur, width, reverse);
        }

        /// <summary>
        /// Spawns a color-synced calligraphic 360-degree cyclone slash (replaces hardcoded-gold meshes for clean readability).
        /// </summary>
        public void SpawnWhirlwindSlash(Vector3 worldOrigin, Quaternion facingRot, float radius, Color accent)
        {
            SpawnCalligraphicWhirlwind(worldOrigin + Vector3.up * 0.55f, facingRot, Mathf.Clamp(radius, 1.4f, 3.2f), accent, isUltimate: false, scaleMult: 1.0f);
        }

        /// <summary>
        /// Spawns a pooled 3D Blender rifled thrust lance cone (SM_Vfx_WpnThrustSpearCone) for lunges, dashes, and stabs.
        /// </summary>
        public void SpawnThrustPierce(Vector3 worldOrigin, Quaternion facingRot, Color accent, float scale = 1.0f)
        {
            AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                AbyssalDungeon.VFX.VFXType.Wpn_ThrustPierce, worldOrigin, facingRot, 0.35f, accent, null, scale);
        }

        /// <summary>
        /// Spawns a pooled 3D Blender Gothic Aegis barrier dome (SM_Vfx_WpnShieldAegis) on shield block or ward absorption.
        /// </summary>
        public void SpawnShieldAegisBlock(Vector3 worldOrigin, Quaternion facingRot, Color accent, float scale = 1.0f)
        {
            AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                AbyssalDungeon.VFX.VFXType.Wpn_ShieldBlockAegis, worldOrigin, facingRot, 0.42f, accent, null, scale);
        }

        /// <summary>
        /// Spawns a pooled 3D poise/guard shatter burst when an enemy or boss is staggered.
        /// </summary>
        public void SpawnPoiseShatter(Vector3 worldOrigin, Color accent)
        {
            AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                AbyssalDungeon.VFX.VFXType.Wpn_PoiseShatter, worldOrigin, Quaternion.identity, 0.75f, accent, null, 1.0f);
        }

        /// <summary>
        /// Spawns pooled directional 3D impact sparks + shockwave ring at the exact hurtbox contact point,
        /// plus a crisp 90ms MaterialPropertyBlock emission flash on the struck unit.
        /// </summary>
        public void SpawnHitImpact(Vector3 contactPoint, Vector3 hitDir, Color accent, bool heavyOrCrit, ActorUnit victim = null, bool shieldedHit = false)
        {
            if (hitDir.sqrMagnitude < 0.001f) hitDir = Vector3.up;
            var burst = GameObjectPool.GetSparkBurst(contactPoint, Quaternion.LookRotation(hitDir.normalized));
            burst.Init(accent, heavyOrCrit, shieldedHit);

            if (victim != null && victim.MainVisual != null && !victim.IsDead)
            {
                Color flashCol = shieldedHit
                    ? new Color(0.75f, 0.92f, 1.0f)
                    : (heavyOrCrit ? new Color(1.0f, 0.88f, 0.52f) : new Color(0.92f, 0.82f, 0.78f));
                StartCoroutine(FlashVictimRenderersRoutine(victim, flashCol, shieldedHit ? 0.065f : 0.085f));
            }
        }

        private IEnumerator FlashVictimRenderersRoutine(ActorUnit victim, Color flashEmission, float dur)
        {
            if (victim == null || victim.MainVisual == null) yield break;
            var renderers = victim.MainVisual.GetComponentsInChildren<Renderer>(false);
            var block = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is TrailRenderer || r is ParticleSystemRenderer) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", flashEmission * 1.65f);
                r.SetPropertyBlock(block);
            }

            yield return new WaitForSeconds(dur);

            if (victim == null || victim.MainVisual == null) yield break;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is TrailRenderer || r is ParticleSystemRenderer) continue;
                r.SetPropertyBlock(null);
            }
        }
    }

    /// <summary>
    /// Pooled 32-segment Calligraphic 3D Crescent Sword Slash Ribbon (Kaze / Mukaikaze / Tsubame Gaeshi / Hayate style).
    /// Renders a razor-sharp white-steel cutting blade core + inked class-accent fringe + dark charcoal-indigo shadow wake
    /// with rapid leading-tip whip reveal and wispy wind-strand trailing erosion.
    /// </summary>
    public class SlashArcRibbonFx : MonoBehaviour
    {
        private static Material _sharedCalligraphicMat;

        private static readonly int PropMainColor = Shader.PropertyToID("_MainColor");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropInkColor  = Shader.PropertyToID("_InkColor");
        private static readonly int PropProgress  = Shader.PropertyToID("_Progress");
        private static readonly int PropOpacity   = Shader.PropertyToID("_Opacity");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

        private Mesh _mesh;
        private MeshFilter _mf;
        private MeshRenderer _mr;
        private Material _fallbackMat;
        private MaterialPropertyBlock _mpb;
        private Vector3[] _verts;
        private Vector2[] _uvs;
        private Color[] _cols;
        private int[] _tris;
        private float _dur;
        private float _t;
        private float _alphaScale = 1f;
        private Color _coreCol;
        private Color _edgeCol;
        private Color _inkCol;
        private Vector3 _baseScale = Vector3.one;

        public void Init(Shader shader, float radius, float arcDeg, float width, Color coreCol, Color edgeCol, float duration, bool reverse)
        {
            _dur = Mathf.Max(0.14f, duration);
            _t = 0f;
            // Always keep the cutting blade core blinding razor silver-white with only a subtle whisper of class tint!
            Color brightSteel = Color.Lerp(new Color(0.96f, 0.98f, 1.0f, 1f), coreCol, 0.16f);
            _coreCol = brightSteel;
            _edgeCol = edgeCol;
            _inkCol = new Color(
                Mathf.Lerp(0.03f, edgeCol.r * 0.14f, 0.35f),
                Mathf.Lerp(0.03f, edgeCol.g * 0.10f, 0.35f),
                Mathf.Lerp(0.08f, edgeCol.b * 0.18f, 0.40f),
                0.76f);

            VfxTierRules rules = VfxQualitySystem.CurrentRules;
            _alphaScale = Mathf.Clamp(rules.transparencyAlphaScale, 0.85f, 1.15f);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            if (_mf == null)
            {
                _mf = gameObject.GetComponent<MeshFilter>();
                if (_mf == null) _mf = gameObject.AddComponent<MeshFilter>();
            }

            if (_mr == null)
            {
                _mr = gameObject.GetComponent<MeshRenderer>();
                if (_mr == null) _mr = gameObject.AddComponent<MeshRenderer>();
                _mr.shadowCastingMode = ShadowCastingMode.Off;
                _mr.receiveShadows = false;
            }

            // Generous UV ribbon band so our razor-thin blade + parallel wind filament + dark ink wake read crisply
            float effWidth = Mathf.Clamp(width * 1.48f, 0.55f, 1.55f);
            float effRadius = Mathf.Max(1.05f, radius * 1.06f);
            UpdateCrescentMesh(effRadius, Mathf.Clamp(arcDeg, 65f, 260f), effWidth, reverse);
            _mf.sharedMesh = _mesh;
            _baseScale = Vector3.one;

            if (_sharedCalligraphicMat == null && shader != null)
            {
                _sharedCalligraphicMat = new Material(shader)
                {
                    name = "M_CalligraphicSwordSlash",
                    enableInstancing = true
                };
                var tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_CalligraphicSlash")
                          ?? Resources.Load<Texture2D>("VFX/Textures/T_Vfx_SlashCrescent");
                if (tex != null)
                {
                    tex.wrapMode = TextureWrapMode.Clamp;
                    if (_sharedCalligraphicMat.HasProperty("_MainTex"))
                        _sharedCalligraphicMat.SetTexture("_MainTex", tex);
                    _sharedCalligraphicMat.mainTexture = tex;
                }
            }

            if (_sharedCalligraphicMat != null)
            {
                _mr.sharedMaterial = _sharedCalligraphicMat;
            }
            else
            {
                if (_fallbackMat == null)
                    _fallbackMat = CharacterVisualFactory.MakeTransparentMat(new Color(edgeCol.r, edgeCol.g, edgeCol.b, 0.85f), brightSteel * 2.2f);
                _mr.sharedMaterial = _fallbackMat;
            }

            ApplySlashPropertyBlock(0f, 1.08f * _alphaScale);
            transform.localScale = _baseScale * 0.90f;
        }

        private void ApplySlashPropertyBlock(float progress, float opacity)
        {
            if (_mr == null) return;
            _mpb.Clear();
            _mpb.SetColor(PropMainColor, new Color(_coreCol.r * 2.15f, _coreCol.g * 2.25f, _coreCol.b * 2.40f, 1f));
            _mpb.SetColor(PropEdgeColor, new Color(_edgeCol.r * 1.65f, _edgeCol.g * 1.65f, _edgeCol.b * 1.65f, 1f));
            _mpb.SetColor(PropInkColor, _inkCol);
            _mpb.SetFloat(PropProgress, progress);
            _mpb.SetFloat(PropOpacity, opacity);
            _mpb.SetColor(PropBaseColor, new Color(_coreCol.r, _coreCol.g, _coreCol.b, opacity));
            _mr.SetPropertyBlock(_mpb);
        }

        private void UpdateCrescentMesh(float outerR, float arcDeg, float width, bool reverse)
        {
            const int segs = 32;
            int vCount = (segs + 1) * 2;
            bool firstBuild = (_mesh == null);

            if (firstBuild)
            {
                _mesh = new Mesh { name = "PooledCalligraphicSlash" };
                _mesh.MarkDynamic();
                _verts = new Vector3[vCount];
                _uvs = new Vector2[vCount];
                _cols = new Color[vCount];
                _tris = new int[segs * 6];
            }

            float halfRad = arcDeg * 0.5f * Mathf.Deg2Rad;
            float waveSign = reverse ? -1f : 1f;
            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float uSweep = reverse ? (1f - u) : u;
                float ang = Mathf.Lerp(-halfRad, halfRad, uSweep);

                // Asymmetric calligraphic taper: whip-thin tail -> proud sweeping swell near cutting head -> needle tip
                float swell = Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(u), 0.80f));
                float localW = width * (0.28f + 0.84f * Mathf.Pow(Mathf.Clamp01(swell), 0.72f));
                // Slight outward spiral flare toward the cutting apex for dynamic Hayate / Mukaikaze momentum
                float rOut = outerR * (0.90f + 0.14f * Mathf.Pow(u, 0.85f));
                float rIn = Mathf.Max(0.16f, rOut - localW);

                float s = Mathf.Sin(ang);
                float c = Mathf.Cos(ang);

                // Graceful 3D S-lift along the slash arc so it reads dramatically from third-person camera
                float yLift = Mathf.Sin(u * Mathf.PI * 1.12f) * (width * 0.14f) * waveSign;

                _verts[i * 2 + 0] = new Vector3(s * rIn,  yLift * 0.55f, c * rIn);
                _verts[i * 2 + 1] = new Vector3(s * rOut, yLift,         c * rOut);

                if (firstBuild)
                {
                    _uvs[i * 2 + 0] = new Vector2(u, 0f);
                    _uvs[i * 2 + 1] = new Vector2(u, 1f);

                    _cols[i * 2 + 0] = Color.white;
                    _cols[i * 2 + 1] = Color.white;

                    if (i < segs)
                    {
                        int b = i * 2;
                        int t = i * 6;
                        _tris[t + 0] = b + 0;
                        _tris[t + 1] = b + 1;
                        _tris[t + 2] = b + 3;
                        _tris[t + 3] = b + 0;
                        _tris[t + 4] = b + 3;
                        _tris[t + 5] = b + 2;
                    }
                }
            }

            _mesh.vertices = _verts;
            if (firstBuild)
            {
                _mesh.uv = _uvs;
                _mesh.colors = _cols;
                _mesh.triangles = _tris;
            }
            _mesh.RecalculateBounds();
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / _dur);
            float easeOut = 1f - Mathf.Pow(1f - u, 3f);
            transform.localScale = _baseScale * Mathf.Lerp(0.90f, 1.09f, easeOut);
            ApplySlashPropertyBlock(u, _alphaScale * 1.08f);

            if (_t >= _dur)
                GameObjectPool.ReleaseSlashArc(this);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_fallbackMat != null) Destroy(_fallbackMat);
        }
    }

    /// <summary>
    /// Pooled Dark-Fantasy Weapon Hit Contact VFX:
    /// - Razor-sharp Sekiro/Dark Souls X-Cross slash cut flash (2 crossed needle blades, zero blurry blobs)
    /// - True 3D crossed-ribbon directional metallic/crimson sparks oriented along their flight vector
    /// - Distinct Shield-Deflection (steel-cyan sparks) vs Flesh-Cut (white-gold core + crimson/class rim) feedback
    /// </summary>
    public class DirectionalSparkBurstFx : MonoBehaviour
    {
        private const int MaxPooledSparks = 14;

        private static Mesh _sharedNeedleMesh;
        private static Mesh _sharedSlashCutMesh;
        private static Material _sharedSparkMat;
        private static Material _sharedCutMat;

        private Transform[] _sparks;
        private Renderer[] _sparkRenderers;
        private Vector3[] _vels;
        private float[] _baseLens;
        private float[] _baseWidths;

        private Transform _cutPrimary;
        private Renderer _cutPrimaryRend;
        private Transform _cutCross;
        private Renderer _cutCrossRend;

        private MaterialPropertyBlock _sparkMpb;
        private MaterialPropertyBlock _cutMpb;

        private int _activeCount;
        private float _dur;
        private float _t;
        private bool _heavy;
        private bool _shielded;
        private Color _coreColor;
        private Color _rimColor;
        private float _cutBaseLen;
        private float _cutBaseWidth;

        private static Mesh GetNeedleMesh()
        {
            if (_sharedNeedleMesh != null) return _sharedNeedleMesh;
            // Two perpendicular elongated diamond ribbons along local +Z so sparks read sharply from EVERY camera angle
            _sharedNeedleMesh = new Mesh { name = "HitSparkNeedle3D" };
            _sharedNeedleMesh.vertices = new[]
            {
                // Horizontal diamond (X-Z)
                new Vector3( 0.00f,  0.00f, -0.50f),
                new Vector3( 0.50f,  0.00f,  0.10f),
                new Vector3( 0.00f,  0.00f,  0.50f),
                new Vector3(-0.50f,  0.00f,  0.10f),
                // Vertical diamond (Y-Z)
                new Vector3( 0.00f,  0.00f, -0.50f),
                new Vector3( 0.00f,  0.50f,  0.10f),
                new Vector3( 0.00f,  0.00f,  0.50f),
                new Vector3( 0.00f, -0.50f,  0.10f)
            };
            _sharedNeedleMesh.uv = new[]
            {
                new Vector2(0.5f, 0f), new Vector2(1f, 0.6f), new Vector2(0.5f, 1f), new Vector2(0f, 0.6f),
                new Vector2(0.5f, 0f), new Vector2(1f, 0.6f), new Vector2(0.5f, 1f), new Vector2(0f, 0.6f)
            };
            _sharedNeedleMesh.triangles = new[]
            {
                0, 1, 2,  0, 2, 3,
                4, 5, 6,  4, 6, 7
            };
            _sharedNeedleMesh.RecalculateNormals();
            _sharedNeedleMesh.RecalculateBounds();
            return _sharedNeedleMesh;
        }

        private static Mesh GetSlashCutMesh()
        {
            if (_sharedSlashCutMesh != null) return _sharedSlashCutMesh;
            // Razor-tapered 2-plane crossed needle slash centered at origin along local X (camera-angle invariant!)
            _sharedSlashCutMesh = new Mesh { name = "HitRazorCut3D" };
            _sharedSlashCutMesh.vertices = new[]
            {
                // XY plane blade
                new Vector3(-0.50f,  0.00f,  0.00f),
                new Vector3( 0.00f,  0.50f,  0.00f),
                new Vector3( 0.50f,  0.00f,  0.00f),
                new Vector3( 0.00f, -0.50f,  0.00f),
                // XZ plane blade
                new Vector3(-0.50f,  0.00f,  0.00f),
                new Vector3( 0.00f,  0.00f,  0.50f),
                new Vector3( 0.50f,  0.00f,  0.00f),
                new Vector3( 0.00f,  0.00f, -0.50f)
            };
            _sharedSlashCutMesh.uv = new[]
            {
                new Vector2(0f, 0.5f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0.5f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0f)
            };
            _sharedSlashCutMesh.triangles = new[]
            {
                0, 1, 2,  0, 2, 3,
                4, 5, 6,  4, 6, 7
            };
            _sharedSlashCutMesh.RecalculateNormals();
            _sharedSlashCutMesh.RecalculateBounds();
            return _sharedSlashCutMesh;
        }

        private static Material CreateAdditiveUnlitMat(string matName)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = matName, enableInstancing = true };
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            mat.renderQueue = 3120;
            return mat;
        }

        private void EnsureAllocated()
        {
            if (_sparks != null) return;

            _sparkMpb = new MaterialPropertyBlock();
            _cutMpb = new MaterialPropertyBlock();

            if (_sharedSparkMat == null) _sharedSparkMat = CreateAdditiveUnlitMat("M_HitSparkNeedle_Add");
            if (_sharedCutMat == null) _sharedCutMat = CreateAdditiveUnlitMat("M_HitRazorCut_Add");

            Mesh needleMesh = GetNeedleMesh();
            Mesh cutMesh = GetSlashCutMesh();

            _sparks = new Transform[MaxPooledSparks];
            _sparkRenderers = new Renderer[MaxPooledSparks];
            _vels = new Vector3[MaxPooledSparks];
            _baseLens = new float[MaxPooledSparks];
            _baseWidths = new float[MaxPooledSparks];

            for (int i = 0; i < MaxPooledSparks; i++)
            {
                var sp = new GameObject("HitSparkNeedle_" + i);
                sp.transform.SetParent(transform, false);
                sp.AddComponent<MeshFilter>().sharedMesh = needleMesh;
                var mr = sp.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sharedSparkMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _sparks[i] = sp.transform;
                _sparkRenderers[i] = mr;
                sp.SetActive(false);
            }

            // Primary Razor Slash Cut Flash
            var cut1 = new GameObject("HitRazorCut_Primary");
            cut1.transform.SetParent(transform, false);
            cut1.AddComponent<MeshFilter>().sharedMesh = cutMesh;
            _cutPrimaryRend = cut1.AddComponent<MeshRenderer>();
            _cutPrimaryRend.sharedMaterial = _sharedCutMat;
            _cutPrimaryRend.shadowCastingMode = ShadowCastingMode.Off;
            _cutPrimaryRend.receiveShadows = false;
            _cutPrimary = cut1.transform;

            // Intersecting Cross-Cut Flash (creates crisp Sekiro-style X-impact silhouette)
            var cut2 = new GameObject("HitRazorCut_Cross");
            cut2.transform.SetParent(transform, false);
            cut2.AddComponent<MeshFilter>().sharedMesh = cutMesh;
            _cutCrossRend = cut2.AddComponent<MeshRenderer>();
            _cutCrossRend.sharedMaterial = _sharedCutMat;
            _cutCrossRend.shadowCastingMode = ShadowCastingMode.Off;
            _cutCrossRend.receiveShadows = false;
            _cutCross = cut2.transform;
        }

        public void Init(Color accent, bool heavyOrCrit, bool shieldedHit = false)
        {
            EnsureAllocated();

            _heavy = heavyOrCrit;
            _shielded = shieldedHit;
            _dur = heavyOrCrit ? 0.28f : 0.20f;
            _t = 0f;

            VfxTierRules rules = VfxQualitySystem.CurrentRules;
            if (shieldedHit)
            {
                _coreColor = new Color(0.92f, 0.98f, 1.0f, 1f);
                _rimColor = new Color(0.55f, 0.85f, 1.0f, 1f);
            }
            else if (heavyOrCrit)
            {
                _coreColor = new Color(1.0f, 0.96f, 0.80f, 1f);
                _rimColor = Color.Lerp(accent, new Color(1.0f, 0.62f, 0.20f, 1f), 0.55f);
            }
            else
            {
                _coreColor = new Color(1.0f, 0.95f, 0.86f, 1f);
                _rimColor = Color.Lerp(accent, new Color(0.95f, 0.28f, 0.16f, 1f), 0.45f);
            }

            int baseCount = shieldedHit ? 9 : (heavyOrCrit ? 12 : 7);
            _activeCount = Mathf.Clamp(Mathf.RoundToInt(baseCount * rules.particleCountMultiplier), 4, MaxPooledSparks);

            // Spawn fast directional razor sparks spraying outward from the contact angle
            for (int i = 0; i < MaxPooledSparks; i++)
            {
                bool active = i < _activeCount;
                _sparks[i].gameObject.SetActive(active);
                if (!active) continue;

                float coneYaw = Random.Range(-72f, 72f);
                float conePitch = Random.Range(-50f, 45f);
                Vector3 localDir = Quaternion.Euler(conePitch, coneYaw, 0f) * Vector3.forward;
                float spd = Random.Range(heavyOrCrit ? 7.2f : 5.2f, heavyOrCrit ? 15.0f : 10.2f);

                // First 2 sparks rebound sharply backward like steel-on-armor ricochet
                if (i < 2)
                {
                    localDir = Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(125f, 235f), 0f) * Vector3.forward;
                    spd *= 0.85f;
                }

                _vels[i] = transform.TransformDirection(localDir) * spd + Vector3.up * Random.Range(1.2f, 3.4f);
                _baseLens[i] = Random.Range(heavyOrCrit ? 0.36f : 0.24f, heavyOrCrit ? 0.68f : 0.44f);
                _baseWidths[i] = Random.Range(heavyOrCrit ? 0.032f : 0.022f, heavyOrCrit ? 0.055f : 0.038f);

                _sparks[i].position = transform.position + _vels[i].normalized * 0.04f;
                _sparks[i].rotation = Quaternion.LookRotation(_vels[i].normalized);
                _sparks[i].localScale = new Vector3(_baseWidths[i], _baseWidths[i], _baseLens[i]);
            }

            // Configure crisp intersecting X-Cross Razor Cut Flash aligned toward the camera / strike plane
            float slashRoll = Random.Range(-38f, 38f);
            _cutBaseLen = shieldedHit ? 0.92f : (heavyOrCrit ? 1.55f : 0.98f);
            _cutBaseWidth = shieldedHit ? 0.075f : (heavyOrCrit ? 0.125f : 0.082f);

            if (_cutPrimary != null)
            {
                _cutPrimary.gameObject.SetActive(true);
                _cutPrimary.localPosition = Vector3.zero;
                _cutPrimary.localRotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(-22f, 22f), slashRoll + 28f);
                _cutPrimary.localScale = new Vector3(_cutBaseLen * 0.35f, _cutBaseWidth, _cutBaseWidth);
            }
            if (_cutCross != null)
            {
                _cutCross.gameObject.SetActive(heavyOrCrit || shieldedHit || Random.value < 0.65f);
                _cutCross.localPosition = Vector3.zero;
                _cutCross.localRotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(-22f, 22f), slashRoll - 44f);
                _cutCross.localScale = new Vector3(_cutBaseLen * 0.25f, _cutBaseWidth * 0.78f, _cutBaseWidth * 0.78f);
            }

            ApplyMpbColors(1f, 1f);
        }

        private void ApplyMpbColors(float sparkAlpha, float cutAlpha)
        {
            Color spCol = Color.Lerp(_rimColor, _coreColor, Mathf.Clamp01(sparkAlpha * 0.75f));
            spCol.a = Mathf.Clamp01(sparkAlpha);
            _sparkMpb.Clear();
            _sparkMpb.SetColor("_BaseColor", spCol * 1.45f);
            _sparkMpb.SetColor("_Color", spCol * 1.45f);

            for (int i = 0; i < _activeCount; i++)
            {
                if (_sparkRenderers[i] != null)
                    _sparkRenderers[i].SetPropertyBlock(_sparkMpb);
            }

            Color cCol = Color.Lerp(_rimColor, _coreColor, Mathf.Clamp01(cutAlpha * 0.85f));
            cCol.a = Mathf.Clamp01(cutAlpha);
            _cutMpb.Clear();
            _cutMpb.SetColor("_BaseColor", cCol * 1.85f);
            _cutMpb.SetColor("_Color", cCol * 1.85f);

            if (_cutPrimaryRend != null && _cutPrimary.gameObject.activeSelf)
                _cutPrimaryRend.SetPropertyBlock(_cutMpb);
            if (_cutCrossRend != null && _cutCross.gameObject.activeSelf)
                _cutCrossRend.SetPropertyBlock(_cutMpb);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            float u = Mathf.Clamp01(_t / _dur);

            // Drag + gravity on flying razor sparks
            float drag = Mathf.Exp(-6.2f * dt);
            for (int i = 0; i < _activeCount; i++)
            {
                if (_sparks[i] == null) continue;
                _vels[i] *= drag;
                _vels[i] += Vector3.down * (14.5f * dt);
                _sparks[i].position += _vels[i] * dt;
                if (_vels[i].sqrMagnitude > 0.04f)
                    _sparks[i].rotation = Quaternion.LookRotation(_vels[i].normalized);

                float len = Mathf.Lerp(_baseLens[i], 0.03f, u * u);
                float w = Mathf.Lerp(_baseWidths[i], 0.005f, u);
                _sparks[i].localScale = new Vector3(w, w, len);
            }

            // Razor X-Cross Cut Flash: explosive 45ms slice extension, then razor-thin fade out by 135ms
            float cutLife = _heavy ? 0.145f : 0.105f;
            float cu = Mathf.Clamp01(_t / cutLife);
            if (cu >= 1f)
            {
                if (_cutPrimary != null && _cutPrimary.gameObject.activeSelf) _cutPrimary.gameObject.SetActive(false);
                if (_cutCross != null && _cutCross.gameObject.activeSelf) _cutCross.gameObject.SetActive(false);
            }
            else
            {
                float stretch = Mathf.Lerp(0.45f, 1.25f, 1f - Mathf.Pow(1f - cu, 3f));
                float thin = Mathf.Lerp(1.15f, 0.04f, cu * cu);
                if (_cutPrimary != null && _cutPrimary.gameObject.activeSelf)
                    _cutPrimary.localScale = new Vector3(_cutBaseLen * stretch, _cutBaseWidth * thin, _cutBaseWidth * thin);
                if (_cutCross != null && _cutCross.gameObject.activeSelf)
                    _cutCross.localScale = new Vector3(_cutBaseLen * 0.72f * stretch, _cutBaseWidth * 0.78f * thin, _cutBaseWidth * 0.78f * thin);
            }

            ApplyMpbColors(1f - u * u, 1f - cu);

            if (_t >= _dur)
                GameObjectPool.ReleaseSparkBurst(this);
        }
    }

    /// <summary>
    /// Real-time 3D Status Visual Attachments for ActorUnit:
    /// - Sculpted Dark-Fantasy Stun/Stagger Daze Crown (3 orbiting sharp golden diamond shards with delicate curved trails on a precessing halo — zero ugly cubes!)
    /// - Rising Gothic Flame Shards for Burn status (zero clunky spheres!)
    /// </summary>
    public class StatusVisualAttachment : MonoBehaviour
    {
        private static Mesh _sharedShardMesh;
        private static Mesh _sharedTrailArcMesh;
        private static Material _sharedStunShardMat;
        private static Material _sharedStunTrailMat;
        private static Material _sharedBurnShardMat;

        private ActorUnit _unit;
        private GameObject _shieldDome;
        private Transform _staggerCrown;
        private Transform _staggerOrbitRing;
        private readonly Transform[] _stunShards = new Transform[3];
        private GameObject _freezeCrystal;
        private Transform _burnWisps;
        private readonly Transform[] _burnShards = new Transform[4];
        private GameObject _poisonRing;
        private GameObject _curseHex;
        private float _crownBaseHeight;

        public static StatusVisualAttachment AttachTo(ActorUnit unit)
        {
            if (unit == null) return null;
            var comp = unit.GetComponent<StatusVisualAttachment>();
            if (comp == null) comp = unit.gameObject.AddComponent<StatusVisualAttachment>();
            comp._unit = unit;
            return comp;
        }

        private static Mesh GetDiamondShardMesh()
        {
            if (_sharedShardMesh != null) return _sharedShardMesh;
            // Crisp 8-face elongated gothic crystal diamond shard (replaces ugly blocky PrimitiveType.Cube!)
            _sharedShardMesh = new Mesh { name = "GothicDazeShard3D" };
            _sharedShardMesh.vertices = new[]
            {
                new Vector3( 0.00f,  0.14f,  0.00f), // 0 top tip
                new Vector3( 0.00f, -0.10f,  0.00f), // 1 bottom tip
                new Vector3( 0.055f, 0.01f,  0.00f), // 2 +X
                new Vector3( 0.00f,  0.01f,  0.055f),// 3 +Z
                new Vector3(-0.055f, 0.01f,  0.00f), // 4 -X
                new Vector3( 0.00f,  0.01f, -0.055f) // 5 -Z
            };
            _sharedShardMesh.triangles = new[]
            {
                0, 3, 2,  0, 4, 3,  0, 5, 4,  0, 2, 5,
                1, 2, 3,  1, 3, 4,  1, 4, 5,  1, 5, 2
            };
            _sharedShardMesh.RecalculateNormals();
            _sharedShardMesh.RecalculateBounds();
            return _sharedShardMesh;
        }

        private static Mesh GetStunTrailArcMesh()
        {
            if (_sharedTrailArcMesh != null) return _sharedTrailArcMesh;
            // Sleek tapered curved comet ribbon trailing 82 degrees behind each orbiting daze shard
            const int segs = 12;
            const float radius = 0.44f;
            const float arcRad = 82f * Mathf.Deg2Rad;
            var verts = new Vector3[(segs + 1) * 2];
            var cols = new Color[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs; // 0 = head at angle 0, 1 = tail trailing behind
                float ang = -u * arcRad;
                float halfW = Mathf.Lerp(0.036f, 0.002f, u);
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                float yWave = Mathf.Sin(u * Mathf.PI) * 0.025f;

                verts[i * 2 + 0] = new Vector3(c * (radius - halfW), yWave, s * (radius - halfW));
                verts[i * 2 + 1] = new Vector3(c * (radius + halfW), yWave, s * (radius + halfW));

                float alpha = Mathf.Pow(1f - u, 1.65f) * 0.85f;
                Color col = Color.Lerp(new Color(1.0f, 0.92f, 0.56f, alpha), new Color(0.88f, 0.52f, 0.14f, alpha), u);
                cols[i * 2 + 0] = col;
                cols[i * 2 + 1] = col;

                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b + 0; tris[t + 1] = b + 1; tris[t + 2] = b + 3;
                    tris[t + 3] = b + 0; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                }
            }

            _sharedTrailArcMesh = new Mesh { name = "GothicStunTrailArc" };
            _sharedTrailArcMesh.vertices = verts;
            _sharedTrailArcMesh.colors = cols;
            _sharedTrailArcMesh.triangles = tris;
            _sharedTrailArcMesh.RecalculateNormals();
            _sharedTrailArcMesh.RecalculateBounds();
            return _sharedTrailArcMesh;
        }

        private static Material EnsureTransparentShardMat(ref Material cache, string name, Color col, bool additive)
        {
            if (cache != null) return cache;
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            cache = new Material(sh) { name = name, enableInstancing = true };
            cache.SetOverrideTag("RenderType", "Transparent");
            cache.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (cache.HasProperty("_Surface")) cache.SetFloat("_Surface", 1f);
            if (cache.HasProperty("_Blend")) cache.SetFloat("_Blend", additive ? 2f : 0f);
            if (cache.HasProperty("_SrcBlend")) cache.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (cache.HasProperty("_DstBlend")) cache.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (cache.HasProperty("_ZWrite")) cache.SetFloat("_ZWrite", 0f);
            if (cache.HasProperty("_Cull")) cache.SetFloat("_Cull", (float)CullMode.Off);
            if (cache.HasProperty("_BaseColor")) cache.SetColor("_BaseColor", col);
            if (cache.HasProperty("_Color")) cache.SetColor("_Color", col);
            cache.renderQueue = 3100;
            return cache;
        }

        private void BuildStunCrown()
        {
            var crownGo = new GameObject("VfxGothicStunCrown");
            crownGo.transform.SetParent(transform, false);
            _crownBaseHeight = _unit.Controller != null ? (_unit.Controller.height + 0.30f) : 2.18f;
            if (_unit.IsBoss) _crownBaseHeight += 0.45f;
            crownGo.transform.localPosition = new Vector3(0f, _crownBaseHeight, 0f);
            _staggerCrown = crownGo.transform;

            var orbitGo = new GameObject("OrbitRing");
            orbitGo.transform.SetParent(_staggerCrown, false);
            _staggerOrbitRing = orbitGo.transform;

            var shardMat = EnsureTransparentShardMat(ref _sharedStunShardMat, "M_GothicStunShard", new Color(1.0f, 0.86f, 0.38f, 0.96f), additive: true);
            var trailMat = EnsureTransparentShardMat(ref _sharedStunTrailMat, "M_GothicStunTrail", new Color(1.0f, 0.78f, 0.30f, 0.75f), additive: true);
            Mesh shardMesh = GetDiamondShardMesh();
            Mesh trailMesh = GetStunTrailArcMesh();

            float scaleMul = _unit.IsBoss ? 1.45f : 1.0f;
            _staggerCrown.localScale = Vector3.one * scaleMul;

            for (int i = 0; i < 3; i++)
            {
                float deg = i * 120f;
                float rad = deg * Mathf.Deg2Rad;

                // Faceted golden daze diamond shard
                var sGo = new GameObject("DazeShard_" + i);
                sGo.transform.SetParent(_staggerOrbitRing, false);
                sGo.transform.localPosition = new Vector3(Mathf.Cos(rad) * 0.44f, 0f, Mathf.Sin(rad) * 0.44f);
                sGo.transform.localRotation = Quaternion.Euler(18f, -deg, 12f);
                sGo.transform.localScale = new Vector3(0.95f, 1.15f, 0.95f);
                sGo.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                var smr = sGo.AddComponent<MeshRenderer>();
                smr.sharedMaterial = shardMat;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
                _stunShards[i] = sGo.transform;

                // Delicate trailing amber comet ribbon behind each shard
                var tGo = new GameObject("DazeTrail_" + i);
                tGo.transform.SetParent(_staggerOrbitRing, false);
                tGo.transform.localPosition = Vector3.zero;
                tGo.transform.localRotation = Quaternion.Euler(0f, -deg, 0f);
                tGo.AddComponent<MeshFilter>().sharedMesh = trailMesh;
                var tmr = tGo.AddComponent<MeshRenderer>();
                tmr.sharedMaterial = trailMat;
                tmr.shadowCastingMode = ShadowCastingMode.Off;
                tmr.receiveShadows = false;
            }
        }

        private void BuildBurnWisps()
        {
            var burnGo = new GameObject("VfxBurnWisps");
            burnGo.transform.SetParent(transform, false);
            burnGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            _burnWisps = burnGo.transform;

            var burnMat = EnsureTransparentShardMat(ref _sharedBurnShardMat, "M_GothicBurnShard", new Color(1.0f, 0.46f, 0.12f, 0.92f), additive: true);
            Mesh shardMesh = GetDiamondShardMesh();
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                var eGo = new GameObject("FlameWisp_" + i);
                eGo.transform.SetParent(_burnWisps, false);
                eGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.42f, (i % 2) * 0.25f, Mathf.Sin(ang) * 0.42f);
                eGo.transform.localScale = new Vector3(0.70f, 1.45f, 0.70f);
                eGo.AddComponent<MeshFilter>().sharedMesh = shardMesh;
                var mr = eGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = burnMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _burnShards[i] = eGo.transform;
            }
        }

        private void LateUpdate()
        {
            if (_unit == null || _unit.IsDead)
            {
                SetAllInactive();
                return;
            }

            float t = Time.time;
            float dt = Time.deltaTime;

            if (_shieldDome != null) _shieldDome.SetActive(false);

            bool dazed = _unit.IsStaggered || _unit.HasStatus(StatusType.Stun);
            if (dazed && _staggerCrown == null)
                BuildStunCrown();

            if (_staggerCrown != null)
            {
                _staggerCrown.gameObject.SetActive(dazed);
                if (dazed)
                {
                    // Gentle concussive halo precession wobble + crisp orbital spin
                    float wobbleX = Mathf.Sin(t * 4.2f) * 14f;
                    float wobbleZ = Mathf.Cos(t * 3.6f) * 14f;
                    _staggerCrown.localPosition = new Vector3(0f, _crownBaseHeight + Mathf.Sin(t * 5.2f) * 0.055f, 0f);
                    _staggerCrown.localRotation = Quaternion.Euler(wobbleX, 0f, wobbleZ);
                    if (_staggerOrbitRing != null)
                        _staggerOrbitRing.Rotate(0f, 245f * dt, 0f, Space.Self);

                    for (int i = 0; i < 3; i++)
                    {
                        if (_stunShards[i] == null) continue;
                        float pulse = 0.88f + 0.22f * Mathf.Sin(t * 9.5f + i * 2.1f);
                        _stunShards[i].localScale = new Vector3(0.95f * pulse, 1.22f * pulse, 0.95f * pulse);
                        _stunShards[i].Rotate(0f, 190f * dt, 0f, Space.Self);
                    }
                }
            }

            if (_freezeCrystal != null) _freezeCrystal.SetActive(false);

            bool burning = _unit.HasStatus(StatusType.Burn);
            if (burning && _burnWisps == null)
                BuildBurnWisps();

            if (_burnWisps != null)
            {
                _burnWisps.gameObject.SetActive(burning);
                if (burning)
                {
                    _burnWisps.Rotate(0f, -155f * dt, 0f);
                    for (int i = 0; i < 4; i++)
                    {
                        if (_burnShards[i] == null) continue;
                        float rise = Mathf.Repeat(t * 1.45f + i * 0.25f, 1f);
                        float ang = i * 90f * Mathf.Deg2Rad;
                        float rad = Mathf.Lerp(0.46f, 0.26f, rise);
                        _burnShards[i].localPosition = new Vector3(Mathf.Cos(ang) * rad, rise * 0.85f, Mathf.Sin(ang) * rad);
                        float s = Mathf.Sin(rise * Mathf.PI);
                        _burnShards[i].localScale = new Vector3(0.65f * s, 1.55f * s, 0.65f * s);
                    }
                }
            }

            if (_poisonRing != null) _poisonRing.SetActive(false);
            if (_curseHex != null) _curseHex.SetActive(false);
        }

        private void SetAllInactive()
        {
            if (_shieldDome != null) _shieldDome.SetActive(false);
            if (_staggerCrown != null) _staggerCrown.gameObject.SetActive(false);
            if (_freezeCrystal != null) _freezeCrystal.SetActive(false);
            if (_burnWisps != null) _burnWisps.gameObject.SetActive(false);
            if (_poisonRing != null) _poisonRing.SetActive(false);
            if (_curseHex != null) _curseHex.SetActive(false);
        }
    }
}
