using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// AAA Action-RPG Target Lock-On System:
    /// - Toggle Lock-On via [Tab], [Middle Mouse Button (MMB)], or the Ranger Bow Target Lock HUD button
    /// - Switch targets Left/Right in screen space via [~], [Alt+Q / Alt+E], or sharp mouse flick
    /// - Automatically transfers Lock-On to nearest visible enemy on target death
    /// - Renders a crisp glowing crimson 4-arrow screen-space crosshair reticle right over the locked enemy's torso.
    /// </summary>
    public class CameraTargetLockSystem : MonoBehaviour
    {
        public static CameraTargetLockSystem Instance { get; private set; }

        public ActorUnit OwnerHero;
        public ActorUnit LockedTarget { get; private set; }
        public float MaxLockDistance = 24f;
        public float BreakLockDistance = 28f;

        private GameObject _reticleCanvasGo;
        private RectTransform _reticleGroup;
        private Image _mainReticleImg;
        private float _lockAnimTimer;
        private float _losLostTimer;
        private float _flickCooldown;
        private readonly List<ActorUnit> _candidates = new List<ActorUnit>(32);

        private static Sprite _cachedMainReticleSprite;

        public static bool IsRangedLockClass(ClassDef cls)
        {
            return cls != null && (cls.ranged || cls.role == Role.RangedDPS);
        }

        public static CameraTargetLockSystem Ensure(ActorUnit ownerHero)
        {
            if (Instance != null)
            {
                Instance.OwnerHero = ownerHero;
                Instance.ApplyClassLockDistances();
                return Instance;
            }
            var go = new GameObject("CameraTargetLockSystem");
            if (ownerHero != null && ownerHero.transform.parent != null)
                go.transform.SetParent(ownerHero.transform.parent, false);
            Instance = go.AddComponent<CameraTargetLockSystem>();
            Instance.OwnerHero = ownerHero;
            Instance.ApplyClassLockDistances();
            Instance.BuildReticleVisuals();
            return Instance;
        }

        private void ApplyClassLockDistances()
        {
            bool isRanged = OwnerHero != null && IsRangedLockClass(OwnerHero.HeroClass);
            MaxLockDistance = isRanged ? 28f : 22f;
            BreakLockDistance = isRanged ? 33f : 26f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_reticleCanvasGo != null) Destroy(_reticleCanvasGo);
        }

        public bool IsLocked => LockedTarget != null && !LockedTarget.IsDead && !LockedTarget.IsDowned;

        public bool ToggleLockOn(bool showEmptyFeedback = false)
        {
            if (IsLocked)
            {
                ClearLock();
                GameAudio.I.PlaySfx(GameSfx.Click, 0.55f);
                return false;
            }

            ApplyClassLockDistances();
            ActorUnit best = FindBestCandidate();
            if (best != null)
            {
                SetLockedTarget(best);
                GameAudio.I.PlaySfx(GameSfx.LockOn, 0.80f);
                return true;
            }

            if (showEmptyFeedback && OwnerHero != null)
            {
                CharacterVisualFactory.SpawnFloatingText(
                    OwnerHero.transform.position + Vector3.up * 2.05f,
                    "Không có mục tiêu trong tầm",
                    new Color(0.95f, 0.55f, 0.45f), 0.72f);
            }
            return false;
        }

        public void CycleTarget(int screenDirection)
        {
            if (!IsLocked || OwnerHero == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            GatherValidCandidates();
            if (_candidates.Count <= 1) return;

            Vector3 curVp = cam.WorldToViewportPoint(LockedTarget.transform.position + Vector3.up * 1.1f);
            ActorUnit bestNext = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _candidates.Count; i++)
            {
                ActorUnit c = _candidates[i];
                if (c == LockedTarget) continue;

                Vector3 vp = cam.WorldToViewportPoint(c.transform.position + Vector3.up * 1.1f);
                if (vp.z <= 0.1f) continue;

                float dx = vp.x - curVp.x;
                if (screenDirection != 0 && Mathf.Sign(dx) != Mathf.Sign(screenDirection))
                    continue;

                float distScore = Mathf.Abs(dx) * 2.2f + Mathf.Abs(vp.y - curVp.y) * 0.8f;
                if (distScore < bestScore)
                {
                    bestScore = distScore;
                    bestNext = c;
                }
            }

            // Fallback wrap-around if none strictly in that direction
            if (bestNext == null)
            {
                for (int i = 0; i < _candidates.Count; i++)
                {
                    if (_candidates[i] != LockedTarget)
                    {
                        bestNext = _candidates[i];
                        break;
                    }
                }
            }

            if (bestNext != null && bestNext != LockedTarget)
            {
                SetLockedTarget(bestNext);
                GameAudio.I.PlaySfx(GameSfx.LockOn, 0.68f);
            }
        }

        public void ClearLock()
        {
            LockedTarget = null;
            _losLostTimer = 0f;
            if (_reticleGroup != null) _reticleGroup.gameObject.SetActive(false);
        }

        private void SetLockedTarget(ActorUnit target)
        {
            LockedTarget = target;
            _losLostTimer = 0f;
            _lockAnimTimer = 0f;
            if (_reticleCanvasGo == null) BuildReticleVisuals();
            if (_reticleGroup != null)
                _reticleGroup.gameObject.SetActive(target != null);
        }

        private void Update()
        {
            if (_flickCooldown > 0f) _flickCooldown -= Time.deltaTime;

            if (OwnerHero == null || OwnerHero.IsDead)
            {
                if (LockedTarget != null) ClearLock();
                return;
            }

            if (LockedTarget != null)
            {
                // Auto-switch when locked enemy dies
                if (LockedTarget.IsDead || LockedTarget.IsDowned)
                {
                    ActorUnit next = FindBestCandidate(maxRangeOverride: MaxLockDistance * 0.85f);
                    if (next != null) SetLockedTarget(next);
                    else ClearLock();
                    return;
                }

                float dist = Vector3.Distance(OwnerHero.transform.position, LockedTarget.transform.position);
                if (dist > BreakLockDistance)
                {
                    ClearLock();
                    return;
                }

                if (!HasLineOfSight(OwnerHero.transform.position + Vector3.up * 1.4f, LockedTarget.transform.position + Vector3.up * 1.2f))
                {
                    _losLostTimer += Time.deltaTime;
                    if (_losLostTimer > 2.2f)
                    {
                        ClearLock();
                        return;
                    }
                }
                else
                {
                    _losLostTimer = 0f;
                }

                // Sharp mouse horizontal flick switches target cleanly while locked
                float mx = Input.GetAxis("Mouse X");
                if (_flickCooldown <= 0f && Mathf.Abs(mx) > 3.6f && Cursor.lockState == CursorLockMode.Locked)
                {
                    _flickCooldown = 0.35f;
                    CycleTarget(mx > 0f ? 1 : -1);
                }
            }
        }

        private void LateUpdate()
        {
            UpdateReticleOverlay();
        }

        private void UpdateReticleOverlay()
        {
            if (_reticleGroup == null) return;
            if (!IsLocked)
            {
                if (_reticleGroup.gameObject.activeSelf)
                    _reticleGroup.gameObject.SetActive(false);
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            float dt = Time.unscaledDeltaTime > 0.0001f ? Mathf.Min(0.05f, Time.unscaledDeltaTime) : 0.016f;
            _lockAnimTimer += dt;

            float bodyHeight = LockedTarget.Controller != null ? LockedTarget.Controller.height : 1.9f;
            Vector3 chestWorld = LockedTarget.transform.position + Vector3.up * (bodyHeight * 0.56f);
            Vector3 screenPos = cam.WorldToScreenPoint(chestWorld);

            if (screenPos.z <= 0.15f)
            {
                if (_reticleGroup.gameObject.activeSelf)
                    _reticleGroup.gameObject.SetActive(false);
                return;
            }

            if (!_reticleGroup.gameObject.activeSelf)
                _reticleGroup.gameObject.SetActive(true);

            _reticleGroup.position = new Vector3(screenPos.x, screenPos.y, 0f);

            // Distance-aware reticle diameter proportional to target height & screen height
            float screenScale = Screen.height / 1080f;
            float dist = Mathf.Max(2.5f, screenPos.z);
            float basePx = Mathf.Clamp((1150f / dist) * (bodyHeight / 1.9f), 84f, 195f) * screenScale;

            // Crisp snap-in lock animation (1.58x -> 1.0x over 0.16s) + subtle breathing pulse
            float snap = _lockAnimTimer < 0.16f
                ? Mathf.Lerp(1.58f, 1.0f, 1f - Mathf.Pow(1f - (_lockAnimTimer / 0.16f), 3f))
                : 1.0f;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5.2f) * 0.045f;
            float finalSize = basePx * snap * pulse;

            _reticleGroup.sizeDelta = new Vector2(finalSize, finalSize);

            if (_mainReticleImg != null)
            {
                float flash = _lockAnimTimer < 0.15f ? Mathf.Lerp(1.0f, 0.0f, _lockAnimTimer / 0.15f) : 0f;
                Color lockRed = new Color(1.0f, 0.24f, 0.20f, 0.96f);
                Color snapWhite = new Color(1.0f, 0.94f, 0.82f, 1.0f);
                _mainReticleImg.color = Color.Lerp(lockRed, snapWhite, flash);
            }
        }

        private ActorUnit FindBestCandidate(float maxRangeOverride = -1f)
        {
            GatherValidCandidates(maxRangeOverride > 0f ? maxRangeOverride : MaxLockDistance);
            if (_candidates.Count == 0) return null;

            Camera cam = Camera.main;
            Vector3 heroPos = OwnerHero.transform.position;
            Vector3 camFwd = cam != null ? cam.transform.forward : OwnerHero.transform.forward;

            ActorUnit best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _candidates.Count; i++)
            {
                ActorUnit c = _candidates[i];
                Vector3 targetCenter = c.transform.position + Vector3.up * 1.1f;
                float dist = Vector3.Distance(heroPos, c.transform.position);

                float angle = cam != null
                    ? Vector3.Angle(camFwd, (targetCenter - cam.transform.position).normalized)
                    : Vector3.Angle(OwnerHero.transform.forward, (c.transform.position - heroPos).normalized);

                if (angle > 72f) continue;

                float priorityBonus = c.IsBoss ? -8f : (c.IsMiniBoss ? -5f : (c.IsElite ? -2.5f : 0f));
                float score = dist * 0.60f + angle * 0.34f + priorityBonus;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best != null ? best : _candidates[0];
        }

        private void GatherValidCandidates(float maxDist = -1f)
        {
            _candidates.Clear();
            if (OwnerHero == null) return;
            float limit = maxDist > 0f ? maxDist : MaxLockDistance;
            Vector3 origin = OwnerHero.transform.position + Vector3.up * 1.4f;

            for (int i = 0; i < ActorUnit.AllUnits.Count; i++)
            {
                ActorUnit u = ActorUnit.AllUnits[i];
                if (u == null || u.Team == OwnerHero.Team || u.IsDead || u.IsDowned) continue;
                float d = Vector3.Distance(OwnerHero.transform.position, u.transform.position);
                if (d > limit) continue;
                if (!HasLineOfSight(origin, u.transform.position + Vector3.up * 1.2f)) continue;
                _candidates.Add(u);
            }
        }

        private static bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.25f) return true;
            if (Physics.Raycast(from, dir / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<ActorUnit>() == null)
                    return false;
            }
            return true;
        }

        private void BuildReticleVisuals()
        {
            if (_reticleCanvasGo != null) Destroy(_reticleCanvasGo);

            _reticleCanvasGo = new GameObject("TargetLockReticleOverlay");
            DontDestroyOnLoad(_reticleCanvasGo);

            var canvas = _reticleCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // Cleanly above 3D world enemies, below HUD panels/modals

            var groupGo = new GameObject("ReticleRoot");
            groupGo.transform.SetParent(_reticleCanvasGo.transform, false);
            _reticleGroup = groupGo.AddComponent<RectTransform>();
            _reticleGroup.anchorMin = Vector2.zero;
            _reticleGroup.anchorMax = Vector2.zero;
            _reticleGroup.pivot = new Vector2(0.5f, 0.5f);
            _reticleGroup.sizeDelta = new Vector2(132f, 132f);

            // Crisp 4 inward-pointing triangles reticle (zero circular rings!)
            var mainGo = new GameObject("FourTriangleCrosshair");
            mainGo.transform.SetParent(_reticleGroup, false);
            var mainRt = mainGo.AddComponent<RectTransform>();
            mainRt.anchorMin = Vector2.zero;
            mainRt.anchorMax = Vector2.one;
            mainRt.offsetMin = Vector2.zero;
            mainRt.offsetMax = Vector2.zero;
            _mainReticleImg = mainGo.AddComponent<Image>();
            _mainReticleImg.sprite = GetReticleIconSprite();
            _mainReticleImg.raycastTarget = false;

            _reticleGroup.gameObject.SetActive(false);
        }

        /// <summary>
        /// Procedural 256x256 SDF crisp 4 inward-pointing equilateral triangles reticle (N, S, E, W, zero rings).
        /// Tintable white core + soft glow edge, shared by both the live on-enemy lock reticle and the Ranged Target Lock HUD button.
        /// </summary>
        public static Sprite GetReticleIconSprite()
        {
            if (_cachedMainReticleSprite != null) return _cachedMainReticleSprite;

            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "T_TargetLock_FourTriangleReticle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[N * N];
            float inv = 2f / (N - 1);

            // Canonical inward-pointing triangle on +Y axis: apex pointing down toward center, flat base outward
            Vector2 pApex = new Vector2(0f, 0.22f);
            Vector2 pBaseR = new Vector2(0.30f, 0.78f);
            Vector2 pBaseL = new Vector2(-0.30f, 0.78f);

            for (int py = 0; py < N; py++)
            {
                float y = py * inv - 1f;
                for (int px = 0; px < N; px++)
                {
                    float x = px * inv - 1f;

                    float dTop   = SdTriangle(new Vector2(x,  y), pApex, pBaseR, pBaseL);
                    float dBot   = SdTriangle(new Vector2(x, -y), pApex, pBaseR, pBaseL);
                    float dRight = SdTriangle(new Vector2(y,  x), pApex, pBaseR, pBaseL);
                    float dLeft  = SdTriangle(new Vector2(y, -x), pApex, pBaseR, pBaseL);

                    float d = Mathf.Min(Mathf.Min(dTop, dBot), Mathf.Min(dRight, dLeft));

                    // Razor-sharp solid triangle core + tight clean halo for contrast on dark Gothic walls
                    float core = 1f - SmoothStep(-0.010f, 0.012f, d);
                    float halo = Mathf.Exp(-Mathf.Max(0f, d) * 20f) * 0.42f;
                    float alpha = Mathf.Clamp01(core + halo);

                    pixels[py * N + px] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _cachedMainReticleSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            return _cachedMainReticleSprite;
        }

        private static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0,  v1 = p - p1,  v2 = p - p2;

            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));

            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d0 = new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x));
            Vector2 d1 = new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x));
            Vector2 d2 = new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x));

            float minDistSq = Mathf.Min(d0.x, Mathf.Min(d1.x, d2.x));
            float minSign = Mathf.Min(d0.y, Mathf.Min(d1.y, d2.y));
            return -Mathf.Sqrt(minDistSq) * Mathf.Sign(minSign);
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / Mathf.Max(1e-5f, e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
