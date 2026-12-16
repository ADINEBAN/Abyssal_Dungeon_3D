using UnityEngine;
using UnityEngine.Rendering;

namespace AbyssGame
{
    /// <summary>
    /// Attaches a sleek URP additive blade ribbon TrailRenderer to any melee weapon tip.
    /// Emits only during active attack swings, Heavy Attacks, and Dash skills.
    /// </summary>
    public class WeaponBladeTrail3D : MonoBehaviour
    {
        [SerializeField] private TrailRenderer _trail;
        [SerializeField] private Color _defaultColor = Color.white;
        private Material _runtimeMat;
        private float _emitTimer;

        public static WeaponBladeTrail3D Attach(Transform weaponParent, Vector3 localTipOffset, float bladeWidth, Color accentColor)
        {
            if (weaponParent == null) return null;
            var tipGo = new GameObject("BladeTrailTip");
            tipGo.transform.SetParent(weaponParent, false);
            tipGo.transform.localPosition = localTipOffset;

            var comp = tipGo.AddComponent<WeaponBladeTrail3D>();
            comp.Setup(bladeWidth, accentColor);
            return comp;
        }

        private void Setup(float width, Color accent)
        {
            _defaultColor = accent;
            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.22f;
            _trail.minVertexDistance = 0.02f;
            _trail.numCornerVertices = 4;
            _trail.numCapVertices = 4;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.alignment = LineAlignment.View;
            _trail.emitting = false;
            _trail.textureMode = LineTextureMode.Stretch;

            var curve = new AnimationCurve(
                new Keyframe(0f, width * 1.15f),
                new Keyframe(0.35f, width * 0.95f),
                new Keyframe(1f, 0.0f));
            _trail.widthCurve = curve;

            Material mat;
            Shader sh = Resources.Load<Shader>("Shaders/AbyssalWeaponTrail");
            if (sh == null) sh = Shader.Find("AbyssalDungeon/WeaponTrail");
            if (sh != null)
            {
                mat = new Material(sh) { name = "M_WeaponBladeTrail" };
                var tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_WpnRuneStreak");
                if (tex == null) tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_EnergyTrail");
                if (tex == null) tex = Resources.Load<Texture2D>("VFX/Textures/T_Vfx_BladeSlash");
                if (tex != null) mat.SetTexture("_MainTex", tex);

                mat.SetColor("_MainColor", Color.Lerp(accent, Color.white, 0.65f));
                mat.SetColor("_EdgeColor", accent);
                mat.SetFloat("_Progress", 0.05f);
                mat.SetFloat("_Opacity", 1.35f);
            }
            else
            {
                mat = CharacterVisualFactory.MakeTransparentMat(new Color(accent.r, accent.g, accent.b, 0.85f), accent * 2.5f);
            }
            _trail.sharedMaterial = mat;
            if (Application.isPlaying) _runtimeMat = mat;
        }

        public void Activate(float duration, Color customColor = default)
        {
            if (_trail == null) _trail = GetComponent<TrailRenderer>();
            if (_trail == null) return;
            Color c = customColor.a > 0.01f ? customColor : _defaultColor;
            if (_runtimeMat == null && _trail.sharedMaterial != null)
            {
                _runtimeMat = new Material(_trail.sharedMaterial);
                _trail.sharedMaterial = _runtimeMat;
            }
            if (_runtimeMat != null)
            {
                if (_runtimeMat.HasProperty("_MainColor")) _runtimeMat.SetColor("_MainColor", Color.Lerp(c, Color.white, 0.48f));
                if (_runtimeMat.HasProperty("_EdgeColor")) _runtimeMat.SetColor("_EdgeColor", c);
                if (_runtimeMat.HasProperty("_BaseColor")) _runtimeMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.78f));
            }
            if (!_trail.emitting) _trail.Clear();
            _trail.emitting = true;
            _emitTimer = Mathf.Max(_emitTimer, duration);
        }

        private void Update()
        {
            if (_emitTimer > 0f)
            {
                _emitTimer -= Time.deltaTime;
                if (_emitTimer <= 0f && _trail != null)
                    _trail.emitting = false;
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null && Application.isPlaying)
                Destroy(_runtimeMat);
        }
    }
}
