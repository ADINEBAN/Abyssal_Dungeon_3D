using UnityEngine;
using UnityEngine.EventSystems;

namespace AbyssGame
{
    public interface IWorldInteractable
    {
        Vector3 Position { get; }
        float InteractRadius { get; }
        string GetPrompt();
        bool CanInteract();
        void Interact(ActorUnit user);
    }

    /// <summary>
    /// Responsive Third-Person Action-RPG Input Controller (Phase 2 - Section 3.1):
    /// - Named action abstraction + radial deadzone + 180ms HeroInputBuffer
    /// - Idle / Walk [CapsLock] / Run [WASD] / Jump [LeftShift / RightShift / V] / Dodge [Space]
    /// - Target Lock-On [Tab / MMB] + Left/Right Target Cycling [~ / Alt+Q / Alt+E] + Lock-On Combat Strafe.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    [RequireComponent(typeof(ActorUnit))]
    public class HeroPlayerInput : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<IWorldInteractable> Interactables = new System.Collections.Generic.List<IWorldInteractable>();

        public ActorUnit Unit { get; private set; }
        public float PotionCooldown;
        public IWorldInteractable NearestInteractable { get; private set; }

        public static System.Action OnToggleInventory;
        public static System.Action OnToggleSkills;
        public static System.Action OnTogglePause;

        private HeroInputBuffer _inputBuffer;
        private float _rmbDownTime;
        private float _rmbMouseTravel;
        private bool _guardKeyHeld;

        private void Awake()
        {
            Unit = GetComponent<ActorUnit>();
        }

        private void Start()
        {
            if (Unit != null && Unit.IsLocalPlayer)
                CameraTargetLockSystem.Ensure(Unit);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                OnTogglePause?.Invoke();
                return;
            }
            if (Input.GetKeyDown(KeyCode.I))
            {
                OnToggleInventory?.Invoke();
            }
            if (Input.GetKeyDown(KeyCode.K))
            {
                OnToggleSkills?.Invoke();
            }

            if (Time.timeScale < 0.01f || Unit == null || Unit.IsDead) return;
            float dt = Time.deltaTime;
            if (PotionCooldown > 0f) PotionCooldown -= dt;

            UpdateNearestInteractable();

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool uiBlocking = OrbitCamera3D.Instance != null && OrbitCamera3D.Instance.UIBlockingCursor;

            // [C / 6]: Crowd-Control Cleanse ("Giải Khống Chế") — ALWAYS responsive even while Stunned/Frozen/Staggered!
            if (!uiBlocking && (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Alpha6)))
            {
                Unit.TryCleanseCC();
            }

            // [Hold G]: Active Guard / Perfect Parry ("Đỡ Đòn")
            if (!uiBlocking)
            {
                if (Input.GetKeyDown(KeyCode.G))
                {
                    _guardKeyHeld = true;
                    Unit.SetBlocking(true);
                }
                else if (Input.GetKeyUp(KeyCode.G))
                {
                    _guardKeyHeld = false;
                    Unit.SetBlocking(false);
                }
                else if (_guardKeyHeld && Input.GetKey(KeyCode.G))
                {
                    if (Unit.GuardBreakLockTimer > 0f)
                        _guardKeyHeld = false;
                    else if (!Unit.IsBlocking && Unit.CanAct() && !Unit.IsInvincible && Unit.BasicAttackCd <= 0.05f && Unit.Stamina >= 14f)
                        Unit.SetBlocking(true);
                }
            }
            else if (Unit.IsBlocking || _guardKeyHeld)
            {
                _guardKeyHeld = false;
                Unit.SetBlocking(false);
            }

            // Target Lock-On Toggle [Tab / Middle Mouse] & Target Cycling [~ / Alt+Q / Alt+E]
            var lockSys = CameraTargetLockSystem.Ensure(Unit);
            if (!uiBlocking && PressedLockToggle())
            {
                lockSys.ToggleLockOn(showEmptyFeedback: Unit != null && CameraTargetLockSystem.IsRangedLockClass(Unit.HeroClass));
            }
            if (!uiBlocking && lockSys.IsLocked)
            {
                bool holdAlt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                if (Input.GetKeyDown(KeyCode.BackQuote)) lockSys.CycleTarget(1);
                else if (holdAlt && Input.GetKeyDown(KeyCode.Q)) lockSys.CycleTarget(-1);
                else if (holdAlt && Input.GetKeyDown(KeyCode.E)) lockSys.CycleTarget(1);
            }

            // Walk / Run Gait Toggle [CapsLock]
            if (!uiBlocking && Input.GetKeyDown(KeyCode.CapsLock))
            {
                Unit.IsWalking = !Unit.IsWalking;
                CharacterVisualFactory.SpawnFloatingText(
                    transform.position + Vector3.up * 2.15f,
                    Unit.IsWalking ? "CHẾ ĐỘ: ĐI BỘ" : "CHẾ ĐỘ: CHẠY",
                    new Color(0.82f, 0.9f, 1f), 0.72f);
            }

            if (Input.GetKeyDown(KeyCode.F) && NearestInteractable != null)
            {
                NearestInteractable.Interact(Unit);
            }

            if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.Alpha5))
            {
                TryUseHealthPotion();
            }

            // Poll movement vector with radial deadzone (supports WASD, Arrow Keys, and Gamepad Left Stick)
            Vector2 moveStick = ApplyRadialDeadzone(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 0.15f);
            float camYaw = OrbitCamera3D.Instance != null
                ? OrbitCamera3D.Instance.Yaw
                : (Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f);
            Vector3 moveDir = Quaternion.Euler(0f, camYaw, 0f) * new Vector3(moveStick.x, 0f, moveStick.y);
            bool hasMove = moveDir.sqrMagnitude > 0.005f;

            Vector3 aimPoint = GetAimPointOnGround(out Vector3 aimDir);

            // Capture discrete combat/evasion inputs into 180ms Action Buffer even if briefly recovering
            CaptureDiscreteActionsToBuffer(moveDir, aimDir, aimPoint, pointerOverUi, uiBlocking, dt, hasMove);

            if (!Unit.CanAct())
            {
                Unit.StopMovingAnim();
                return;
            }

            // 1. Consume highest-priority buffered action on the exact frame Hero becomes ready
            if (_inputBuffer.HasBufferedAction && TryExecuteBufferedAction(moveDir, aimDir, aimPoint))
            {
                return;
            }

            // 2. Locomotion: Walk (0.52x) / Run (1.0x) / Sprint (1.38x) + Lock-On Combat Strafe
            if (hasMove)
            {
                float gaitMult = Unit.IsSprinting ? 1.38f : (Unit.IsWalking ? 0.52f : 1.0f);
                float moveSpd = Unit.EffectiveMoveSpeed() * gaitMult * moveStick.magnitude;

                if (lockSys != null && lockSys.IsLocked && !Unit.IsSprinting && lockSys.LockedTarget != null)
                {
                    // Combat strafe: keep facing locked enemy while moving freely in any direction
                    Vector3 toLocked = lockSys.LockedTarget.transform.position - transform.position;
                    Unit.FaceDirection(toLocked, 16f);
                }
                else
                {
                    Unit.FaceDirection(moveDir, Unit.IsSprinting ? 18f : 15f);
                }

                Unit.MoveWorld(moveDir.normalized * (moveSpd * dt));
            }
            else
            {
                Unit.StopMovingAnim();
            }

            // 3. Held Basic Attack (continuous auto-combo while holding LMB)
            if (!pointerOverUi && !uiBlocking && Input.GetMouseButton(0))
            {
                Unit.TryBasicAttack(aimDir, aimPoint);
            }
        }

        private void CaptureDiscreteActionsToBuffer(Vector3 moveDir, Vector3 aimDir, Vector3 aimPoint, bool pointerOverUi, bool uiBlocking, float dt, bool hasMove)
        {
            if (uiBlocking) return;

            // [Space]: immediate Dodge
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (!Unit.TryDodge(moveDir))
                    _inputBuffer.Enqueue(BufferedActionType.Dodge, moveDir, aimPoint);
            }

            // [LeftShift / RightShift / V]: Jump skill with tucked-knee leap & trap evasion (180ms input buffer + Coyote Time)
            Unit.IsSprinting = false;
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.V))
            {
                if (!Unit.TryJump())
                    _inputBuffer.Enqueue(BufferedActionType.Jump, moveDir, aimPoint);
            }

            // [LMB Down]: Buffered Basic Attack (3-Hit Combo Chain)
            if (!pointerOverUi && Input.GetMouseButtonDown(0))
            {
                if (!Unit.TryBasicAttack(aimDir, aimPoint))
                    _inputBuffer.Enqueue(BufferedActionType.BasicAttack, aimDir, aimPoint);
            }

            // [X] or [RMB Quick Click]: Buffered Heavy Attack (Guard-Break Overhead / Piercing Shot)
            if (Input.GetKeyDown(KeyCode.X))
            {
                if (!Unit.TryHeavyAttack(aimDir, aimPoint))
                    _inputBuffer.Enqueue(BufferedActionType.HeavyAttack, aimDir, aimPoint);
            }

            if (!pointerOverUi && Input.GetMouseButtonDown(1))
            {
                _rmbDownTime = Time.unscaledTime;
                _rmbMouseTravel = 0f;
            }
            if (Input.GetMouseButton(1))
            {
                _rmbMouseTravel += Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y"));
            }
            if (!pointerOverUi && Input.GetMouseButtonUp(1))
            {
                bool quickClick = (Time.unscaledTime - _rmbDownTime) <= 0.26f && _rmbMouseTravel < 1.8f;
                if (quickClick || Cursor.lockState == CursorLockMode.Locked)
                {
                    if (quickClick)
                    {
                        if (!Unit.TryHeavyAttack(aimDir, aimPoint))
                            _inputBuffer.Enqueue(BufferedActionType.HeavyAttack, aimDir, aimPoint);
                    }
                }
            }

            // Skills 1..4 (ignore Alt+Q / Alt+E which cycle Lock-On targets; Skill 2 supports [2], [Z], [Mouse4], [Ctrl+W])
            bool holdAlt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if ((!holdAlt && Input.GetKeyDown(KeyCode.Q)) || Input.GetKeyDown(KeyCode.Alpha1))
                TryOrBufferSkill(0, aimPoint);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Mouse4) || (Input.GetKey(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.W)))
                TryOrBufferSkill(1, aimPoint);
            if ((!holdAlt && Input.GetKeyDown(KeyCode.E)) || Input.GetKeyDown(KeyCode.Alpha3))
                TryOrBufferSkill(2, aimPoint);
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Alpha4))
                TryOrBufferSkill(3, aimPoint);
        }

        private void TryOrBufferSkill(int slot, Vector3 aimPoint)
        {
            if (!Unit.TryUseSkill(slot, aimPoint))
            {
                BufferedActionType t = BufferedActionType.Skill0 + slot;
                _inputBuffer.Enqueue(t, Vector3.zero, aimPoint);
            }
        }

        private bool TryExecuteBufferedAction(Vector3 currentMoveDir, Vector3 currentAimDir, Vector3 currentAimPoint)
        {
            if (!_inputBuffer.TryConsume(out BufferedActionType action, out Vector3 qDir, out Vector3 qAim))
                return false;

            bool fired = false;
            switch (action)
            {
                case BufferedActionType.Dodge:
                    fired = Unit.TryDodge(currentMoveDir.sqrMagnitude > 0.01f ? currentMoveDir : qDir);
                    break;
                case BufferedActionType.Jump:
                    fired = Unit.TryJump();
                    break;
                case BufferedActionType.BasicAttack:
                    fired = Unit.TryBasicAttack(currentAimDir, currentAimPoint);
                    break;
                case BufferedActionType.HeavyAttack:
                    fired = Unit.TryHeavyAttack(currentAimDir, currentAimPoint);
                    break;
                case BufferedActionType.Skill0:
                case BufferedActionType.Skill1:
                case BufferedActionType.Skill2:
                case BufferedActionType.Skill3:
                    fired = Unit.TryUseSkill((int)(action - BufferedActionType.Skill0), currentAimPoint);
                    break;
            }

            // If still on final frames of cooldown (<180ms remaining), re-queue briefly without resetting expire time
            if (!fired)
            {
                bool almostReady =
                    (action == BufferedActionType.Dodge && Unit.DodgeCd <= HeroInputBuffer.DefaultBufferWindow) ||
                    (action == BufferedActionType.Jump && Unit.JumpCd <= HeroInputBuffer.DefaultBufferWindow) ||
                    (action == BufferedActionType.BasicAttack && Unit.BasicAttackCd <= HeroInputBuffer.DefaultBufferWindow) ||
                    (action == BufferedActionType.HeavyAttack && Unit.HeavyAttackCd <= HeroInputBuffer.DefaultBufferWindow) ||
                    (action >= BufferedActionType.Skill0 && action <= BufferedActionType.Skill3 && Unit.SkillCds[(int)(action - BufferedActionType.Skill0)] <= HeroInputBuffer.DefaultBufferWindow);

                if (almostReady)
                    _inputBuffer.Enqueue(action, qDir, qAim, 0.08f);
            }

            return fired && action == BufferedActionType.Dodge;
        }

        private static bool PressedLockToggle()
        {
            return Input.GetKeyDown(KeyCode.Tab) || Input.GetMouseButtonDown(2);
        }

        private static Vector2 ApplyRadialDeadzone(Vector2 stick, float deadzone)
        {
            float mag = stick.magnitude;
            if (mag < deadzone) return Vector2.zero;
            float scaled = Mathf.Min(1f, (mag - deadzone) / Mathf.Max(0.01f, 1f - deadzone));
            return (stick / mag) * scaled;
        }

        public void TriggerSkillFromUIOrKey(int slot)
        {
            if (Unit == null) return;
            Vector3 aimPoint = GetAimPointOnGround(out _);
            TryOrBufferSkill(slot, aimPoint);
        }

        public void TriggerBasicAttackFromUI()
        {
            if (Unit == null) return;
            Vector3 aimPoint = GetAimPointOnGround(out Vector3 aimDir);
            if (!Unit.TryBasicAttack(aimDir, aimPoint))
                _inputBuffer.Enqueue(BufferedActionType.BasicAttack, aimDir, aimPoint);
        }

        public void TriggerHeavyAttackFromUI()
        {
            if (Unit == null) return;
            Vector3 aimPoint = GetAimPointOnGround(out Vector3 aimDir);
            if (!Unit.TryHeavyAttack(aimDir, aimPoint))
                _inputBuffer.Enqueue(BufferedActionType.HeavyAttack, aimDir, aimPoint);
        }

        public void TriggerDodgeFromUI()
        {
            if (Unit == null) return;
            Vector3 aimPoint = GetAimPointOnGround(out Vector3 aimDir);
            if (!Unit.TryDodge(aimDir))
                _inputBuffer.Enqueue(BufferedActionType.Dodge, aimDir, aimPoint);
        }

        public void TriggerJumpFromUI()
        {
            if (Unit == null) return;
            if (!Unit.TryJump())
                _inputBuffer.Enqueue(BufferedActionType.Jump, Vector3.zero, transform.position);
        }

        public void TriggerCleanseFromUI()
        {
            if (Unit == null) return;
            Unit.TryCleanseCC();
        }

        public void TriggerGuardFromUI()
        {
            if (Unit == null) return;
            if (Unit.IsBlocking) Unit.SetBlocking(false);
            else Unit.TriggerTimedGuard(1.35f);
        }

        public void TryUseHealthPotion()
        {
            if (PotionCooldown > 0f || Unit == null || Unit.IsDead || Unit.IsDowned || Unit.MovementLocked) return;
            if (Unit.Hp >= Unit.MaxHp - 1f && Unit.Mana >= Unit.MaxMana - 1f) return;

            if (Unit.IsPvpFighter)
            {
                // Strict PvP Healing Cap: 3 heals max per round (never consumes PvE bag potions)
                if (!Unit.TryConsumePvpHealCharge(showWarning: true)) return;
                PotionCooldown = 6f;
                Unit.ReceiveHeal(Unit.MaxHp * 0.38f, Unit);
                Unit.Mana = Mathf.Min(Unit.MaxMana, Unit.Mana + Unit.MaxMana * 0.25f);
                GameAudio.I.PlaySfx(GameSfx.Heal, 0.9f);
                CharacterVisualFactory.SpawnBurst(Unit.transform.position + Vector3.up, new Color(0.25f, 1f, 0.55f), 1.6f, 0.4f);
                CharacterVisualFactory.SpawnFloatingText(Unit.transform.position + Vector3.up * 2.35f,
                    $"HỒI MÁU ({Unit.PvpHealsRemaining}/{ActorUnit.MaxPvpHealsPerRound} CÒN LẠI)", new Color(0.45f, 1f, 0.62f), 0.78f);
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(Unit, NetHeroActionKind.Potion, -1, Unit.transform.forward, Unit.transform.position);
                return;
            }

            var prof = GameSession.I.Profile;
            if (prof.potions <= 0) return;

            prof.potions--;
            PotionCooldown = 6f;
            Unit.ReceiveHeal(Unit.MaxHp * 0.42f, Unit);
            Unit.Mana = Mathf.Min(Unit.MaxMana, Unit.Mana + Unit.MaxMana * 0.30f);
            GameAudio.I.PlaySfx(GameSfx.Heal, 0.9f);
            CharacterVisualFactory.SpawnBurst(Unit.transform.position + Vector3.up, new Color(0.25f, 1f, 0.55f), 1.6f, 0.4f);
            CoopDungeonSync.Instance?.NotifyLocalHeroAction(Unit, NetHeroActionKind.Potion, -1, Unit.transform.forward, Unit.transform.position);
            GameSession.I.SaveProfile();
            GameSession.I.NotifyProfileChanged();
        }

        private void UpdateNearestInteractable()
        {
            NearestInteractable = null;
            float best = float.MaxValue;
            for (int i = Interactables.Count - 1; i >= 0; i--)
            {
                var it = Interactables[i];
                if (it == null || (it as Object) == null) { Interactables.RemoveAt(i); continue; }
                if (!it.CanInteract()) continue;
                float d = Vector3.Distance(transform.position, it.Position);
                if (d <= it.InteractRadius && d < best)
                {
                    best = d;
                    NearestInteractable = it;
                }
            }
        }

        public Vector3 GetAimPointOnGround(out Vector3 aimDir)
        {
            Vector3 pos = transform.position;

            // 1. Hard Lock-On Priority: skills & ranged shots track the locked enemy directly!
            var lockSys = CameraTargetLockSystem.Instance;
            if (lockSys != null && lockSys.IsLocked && lockSys.LockedTarget != null)
            {
                Vector3 lockedPos = lockSys.LockedTarget.transform.position;
                aimDir = lockedPos - pos;
                aimDir.y = 0f;
                if (aimDir.sqrMagnitude < 0.01f) aimDir = transform.forward;
                aimDir.Normalize();
                return lockedPos;
            }

            Camera cam = Camera.main;

            // 2. Soft-assist toward closest monster in front of camera
            ActorUnit bestTarget = null;
            float bestScore = float.MaxValue;
            Vector3 camFwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : transform.forward;
            if (camFwd.sqrMagnitude < 0.01f) camFwd = transform.forward;

            foreach (var u in ActorUnit.AllUnits)
            {
                if (u == null || !Unit.IsEnemyOf(u) || u.IsDead || u.IsDowned) continue;
                Vector3 to = u.transform.position - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > 22f) continue;
                float angle = Vector3.Angle(camFwd, to);
                if (angle < 42f)
                {
                    float score = dist + angle * 0.18f;
                    if (score < bestScore) { bestScore = score; bestTarget = u; }
                }
            }

            if (bestTarget != null)
            {
                Vector3 tp = bestTarget.transform.position;
                aimDir = (tp - pos); aimDir.y = 0f;
                if (aimDir.sqrMagnitude < 0.01f) aimDir = camFwd;
                aimDir.Normalize();
                return tp;
            }

            if (cam != null)
            {
                Ray ray = new Ray(cam.transform.position, cam.transform.forward);
                Plane ground = new Plane(Vector3.up, Vector3.zero);
                if (ground.Raycast(ray, out float enter) && enter > 0f && enter < 45f)
                {
                    Vector3 hit = ray.GetPoint(enter);
                    aimDir = hit - pos; aimDir.y = 0f;
                    if (aimDir.sqrMagnitude > 0.01f) { aimDir.Normalize(); return hit; }
                }
            }

            aimDir = camFwd;
            return pos + aimDir * 8f;
        }
    }
}
