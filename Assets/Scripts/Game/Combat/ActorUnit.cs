using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssGame
{
    public class ActiveStatus
    {
        public StatusType type;
        public float remaining;
        public float power;
        public float tickTimer;
        public ActorUnit source;
    }

    /// <summary>
    /// Core 3D combatant used by Local Player, AI Party Members, Summons, 10 Monster types, Mini-Boss, and 3-Phase Boss.
    /// </summary>
    [DefaultExecutionOrder(0)]
    public class ActorUnit : MonoBehaviour
    {
        public static readonly List<ActorUnit> AllUnits = new List<ActorUnit>();

        public Team Team;
        public int CombatFaction = 0; // 0 = Hero/PvP Side A, 1 = Monster/PvP Side B
        public bool IsPvpFighter;
        public bool MovementLocked;
        public string DisplayName = "Unit";
        public bool IsLocalPlayer;
        public bool IsSummon;
        public bool IsElite;
        public bool IsMiniBoss;
        public bool IsBoss;
        public int PartySlotIndex = -1;

        public ClassDef HeroClass;
        public int BuildIndex;
        public EnemyDef MonsterDef;
        public int Level = 1;

        // Computed stats
        public float MaxHp = 500f;
        public float Hp = 500f;
        public float Shield = 0f;
        public float MaxMana = 200f;
        public float Mana = 200f;
        public float Atk = 50f;
        public float Def = 20f;
        public float AtkSpeed = 1f;
        public float CritChance = 0.1f;
        public float CritDamage = 1.85f;
        public float MoveSpeed = 5f;
        public float Lifesteal = 0f;
        public float CooldownReduction = 0f;
        public float HealBonus = 0f;
        public float AttackRange = 2.5f;
        public bool IsRanged = false;

        // State & Phase 2 Locomotion / Stamina
        public float MaxStamina = 100f;
        public float Stamina = 100f;
        public bool IsSprinting;
        public bool IsWalking;
        public float VisualBaseScale = 1f;
        public Vector3 VisualBaseScaleVec = Vector3.one;
        public WeaponRigController WeaponRig;
        public bool IsDead;
        public bool IsDowned;
        public bool IsNetworkMirrored;
        public float ReviveProgress;
        public bool IsInvincible;
        public bool InBearForm;
        private float _bearFormTimer;
        private float _summonLifeTimer;
        private float _staminaRegenDelay;
        private float _coyoteTimer;
        private float _jumpCooldown;
        public const float JumpMaxCd = 0.55f;
        private CharacterMotionPolisher _motionPolisher;

        public float VerticalVelocity => _velocity.y;
        public float JumpCd => _jumpCooldown;
        public bool IsGroundedUnit => IsDead || Controller == null || !Controller.enabled
            || ((Controller.isGrounded || transform.position.y <= 0.04f) && _velocity.y <= 0.1f);

        // Cooldowns & Phase 3 Core Combat State (Combo Chain, Heavy Attack, Poise/Stagger, Knockback)
        public float BasicAttackCd;
        public float HeavyAttackCd;
        public float DodgeCd;
        public float CleanseCd;
        public const float CleanseMaxCd = 16f;
        public float CcImmuneTimer;
        public bool IsCcImmune => CcImmuneTimer > 0f;
        public bool IsBlocking { get; private set; }
        public float GuardBreakLockTimer { get; private set; }
        public const float GuardBreakMaxLock = 2.5f;
        public const float PerfectParryWindowSec = 0.28f;
        private float _blockElapsed;
        private float _timedBlockRemaining;
        private GameObject _guardWardVisual;
        private Material _guardWardMat;
        private Material _guardWardRimMat;
        public bool IsPerfectParryWindow => IsBlocking && _blockElapsed <= PerfectParryWindowSec;

        // PvP 3-Heal Limit (per round)
        public const int MaxPvpHealsPerRound = 3;
        public int PvpHealsRemaining { get; private set; } = MaxPvpHealsPerRound;

        public readonly float[] SkillCds = new float[4];
        public readonly float[] SkillMaxCds = new float[4];

        public int ComboStep;
        private float _comboWindowTimer;
        public float MaxPoise = 60f;
        public float Poise = 60f;
        public bool IsStaggered;
        private float _staggerTimer;
        private float _poiseRegenDelay;
        private Vector3 _knockbackVel;
        private Vector3 _lungeVel;
        private Vector3 _pendingPlanarMove;
        private float _allyIgnoreSyncTimer;

        private WeaponHitboxSweep3D _hitboxSweep;
        private WeaponBladeTrail3D[] _weaponTrails;

        // Statuses
        public readonly List<ActiveStatus> Statuses = new List<ActiveStatus>();
        public ActorUnit TauntTarget;

        // Visuals & Physics
        public CharacterController Controller;
        public Animator Anim;
        public GameObject MainVisual;
        public GameObject BearVisual;
        [SerializeField] private bool _hasPrebakedVisual;
        [SerializeField] private int _bakedClassId = -1;
        [SerializeField] private int _bakedBuildId = 0;
        [SerializeField] private string _bakedEnemyId = "";
        public string BakedEnemyId => _bakedEnemyId;
        public int BakedClassId => _bakedClassId;
        private float _swingAnimTimer;
        private Vector3 _velocity;
        private Transform _hpBarFill;
        private Transform _hpBarRoot;
        private Transform _overheadHeadBone;
        private float _overheadBaseY = 2.15f;
        private TextMesh _nameLabel;

        // Events
        public event Action<ActorUnit, ActorUnit, float, bool> OnDamaged; // victim, attacker, dmg, crit
        public event Action<ActorUnit> OnKilled;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashAttack = Animator.StringToHash("Attack");
        private static readonly int HashCast = Animator.StringToHash("Cast");
        private static readonly int HashDodge = Animator.StringToHash("Dodge");
        private static readonly int HashDead = Animator.StringToHash("IsDead");

        private void OnEnable()
        {
            if (!AllUnits.Contains(this)) AllUnits.Add(this);
        }

        private void OnDisable()
        {
            AllUnits.Remove(this);
        }

        private void OnDestroy()
        {
            if (_guardWardMat != null) Destroy(_guardWardMat);
            if (_guardWardRimMat != null) Destroy(_guardWardRimMat);
        }

        public bool IsEnemyOf(ActorUnit other)
        {
            return other != null && other != this && CombatFaction != other.CombatFaction;
        }

        public bool IsAllyOf(ActorUnit other)
        {
            return other != null && CombatFaction == other.CombatFaction;
        }

        public void InitHero(int classId, int buildId, int level, string displayName, bool isLocal, int partySlot)
        {
            Team = Team.Hero;
            CombatFaction = 0;
            IsPvpFighter = false;
            MovementLocked = false;
            HeroClass = GameDB.GetClass(classId);
            BuildIndex = Mathf.Clamp(buildId, 0, 2);
            Level = Mathf.Max(1, level);
            DisplayName = displayName;
            IsLocalPlayer = isLocal;
            PartySlotIndex = partySlot;
            gameObject.tag = isLocal ? "Player" : "Untagged";

            EnsureController(0.45f, 1.9f);
            bool reuseBaked = MainVisual != null && _hasPrebakedVisual && _bakedClassId == classId && _bakedBuildId == buildId;
            if (reuseBaked)
            {
                Anim = MainVisual.GetComponentInChildren<Animator>();
                if (Anim != null) Anim.applyRootMotion = false;
            }
            else
            {
                if (MainVisual != null) CharacterVisualFactory.SafeDestroy(MainVisual);
                MainVisual = CharacterVisualFactory.BuildHeroVisual(HeroClass, transform, out Anim, BuildIndex);
                _hasPrebakedVisual = MainVisual != null;
                _bakedClassId = classId;
                _bakedBuildId = buildId;
            }
            VisualBaseScaleVec = MainVisual != null ? MainVisual.transform.localScale : Vector3.one;
            VisualBaseScale = VisualBaseScaleVec.x;
            WeaponRig = MainVisual != null ? MainVisual.GetComponent<WeaponRigController>() : null;
            if (HeroClass.id == 8 && BearVisual == null) // Druid has Bear Form mesh ready
            {
                BearVisual = CharacterVisualFactory.BuildBearFormMesh();
                BearVisual.transform.SetParent(transform, false);
                BearVisual.SetActive(false);
            }

            MaxStamina = 100f;
            Stamina = MaxStamina;
            MaxPoise = HeroClass.id <= 2 ? 125f : 85f;
            Poise = MaxPoise;
            RecalculateStats(true);
            if (Application.isPlaying)
            {
                // Display the player's login username right above EVERY Hero's head in the Dungeon & Town!
                // Local player gets a clean username nameplate (no redundant HP bar); teammates get username + compact ally HP bar.
                if (_hpBarRoot != null) Destroy(_hpBarRoot.gameObject);
                _hpBarRoot = null;
                _hpBarFill = null;
                _nameLabel = null;
                if (isLocal) BuildLocalOverheadNameplate(2.26f);
                else BuildOverheadBar(new Color(0.25f, 0.85f, 0.45f), 2.26f);

                SetupCombatAttachments(0.45f, 1.9f);
                _motionPolisher = GetComponent<CharacterMotionPolisher>();
                if (_motionPolisher == null) _motionPolisher = gameObject.AddComponent<CharacterMotionPolisher>();
                _motionPolisher.Bind(this);
            }
        }

        public void RebuildHeroVisualForBuild()
        {
            if (Team != Team.Hero || HeroClass == null) return;
            if (MainVisual != null) Destroy(MainVisual);
            MainVisual = CharacterVisualFactory.BuildHeroVisual(HeroClass, transform, out Anim, BuildIndex);
            MainVisual.SetActive(!InBearForm);
            VisualBaseScaleVec = MainVisual.transform.localScale;
            VisualBaseScale = VisualBaseScaleVec.x;
            WeaponRig = MainVisual.GetComponent<WeaponRigController>();
            RefreshWeaponTrailsCache();
            RefreshOverheadHeadBone();
            if (_motionPolisher != null) _motionPolisher.Bind(this);
        }

        public void InitMonster(EnemyDef def, int floor, float hpMult, float atkMult, bool elite, bool miniBoss = false)
        {
            Team = Team.Monster;
            CombatFaction = 1;
            IsPvpFighter = false;
            MovementLocked = false;
            MonsterDef = def;
            Level = Mathf.Max(1, floor);
            IsElite = elite || def.archetype == Archetype.Elite;
            IsMiniBoss = miniBoss || def.archetype == Archetype.MiniBoss;
            IsBoss = def.archetype == Archetype.Boss;
            DisplayName = IsBoss ? def.name : (IsMiniBoss ? "[Mini Boss] " + def.name : (IsElite ? "[Tinh Anh] " + def.name : def.name));

            float rad = IsBoss ? 0.95f : (def.model == ModelKind.Golem ? 0.8f : 0.48f);
            float h = IsBoss ? 3.2f : 2.0f;
            EnsureController(rad, h);

            bool reuseBaked = MainVisual != null && _hasPrebakedVisual && _bakedEnemyId == def.id;
            if (reuseBaked)
            {
                Anim = MainVisual.GetComponentInChildren<Animator>();
                if (Anim != null) Anim.applyRootMotion = false;
            }
            else
            {
                if (MainVisual != null) CharacterVisualFactory.SafeDestroy(MainVisual);
                MainVisual = CharacterVisualFactory.BuildMonsterVisual(def, IsElite || IsMiniBoss, transform, out Anim);
                if (IsMiniBoss && !IsBoss) MainVisual.transform.localScale *= 1.32f;
                else if (IsElite && def.archetype != Archetype.Elite && !IsBoss) MainVisual.transform.localScale *= 1.18f;
                _hasPrebakedVisual = MainVisual != null;
                _bakedEnemyId = def.id;
            }
            VisualBaseScaleVec = MainVisual != null ? MainVisual.transform.localScale : Vector3.one;
            VisualBaseScale = VisualBaseScaleVec.x;

            float floorScale = 1f + (floor - 1) * 0.28f;
            // Compounding floor + co-op party + over-level HP scaling so mobs, elites, mini-bosses & bosses stay tanky at high floors
            float hpFloorScale = Mathf.Pow(1.36f, Mathf.Max(0, floor - 1));
            int partyCount = Application.isPlaying && GameSession.HasLiveInstance ? Mathf.Max(1, GameSession.I.ActivePartyCount()) : 4;
            float partyHpMult = 1f + (partyCount - 1) * 0.45f;
            var safeProf = GameSession.SafeProfile;
            int playerLvl = safeProf != null ? Mathf.Max(1, safeProf.level) : floor;
            int expectedLvl = Mathf.Max(1, floor * 2 - 1);
            float levelGapMult = playerLvl > expectedLvl ? (1f + (playerLvl - expectedLvl) * 0.12f) : 1f;

            float tierHp = IsBoss ? 1.85f : (IsMiniBoss ? 4.5f : (IsElite && def.archetype != Archetype.Elite ? 2.6f : 1f));
            float tierAtk = (IsMiniBoss ? 1.35f : (IsElite && def.archetype != Archetype.Elite ? 1.22f : 1f));

            MaxHp = Mathf.Round(def.hp * hpFloorScale * partyHpMult * levelGapMult * tierHp * hpMult);
            Hp = MaxHp;
            MaxMana = 100f;
            Mana = 100f;
            MaxPoise = IsBoss ? 620f : (IsMiniBoss ? 320f : (IsElite ? 165f : 68f));
            Poise = MaxPoise;
            Atk = Mathf.Round(def.atk * floorScale * tierAtk * atkMult);
            Def = Mathf.Round(def.def * (1f + (floor - 1) * 0.20f));
            MoveSpeed = def.speed;
            AtkSpeed = 1f / Mathf.Max(0.4f, def.attackCd);
            AttackRange = def.attackRange;
            IsRanged = (def.archetype == Archetype.Ranged || def.archetype == Archetype.Mage);
            CritChance = IsBoss ? 0.15f : 0.05f;

            if (Anim != null && Mathf.Abs(def.animSpeed - 1f) > 0.02f) Anim.speed = def.animSpeed;
            if (Application.isPlaying)
            {
                if (!IsBoss)
                {
                    if (_hpBarRoot != null) Destroy(_hpBarRoot.gameObject);
                    _hpBarRoot = null;
                    _hpBarFill = null;
                    _nameLabel = null;
                    Color barCol = IsMiniBoss ? new Color(1f, 0.5f, 0.1f) : (IsElite ? new Color(0.95f, 0.75f, 0.15f) : new Color(0.9f, 0.22f, 0.22f));
                    BuildOverheadBar(barCol, (IsMiniBoss ? 3.1f : 2.25f) * def.scale);
                }

                SetupCombatAttachments(rad, h);
                _motionPolisher = GetComponent<CharacterMotionPolisher>();
                if (_motionPolisher == null) _motionPolisher = gameObject.AddComponent<CharacterMotionPolisher>();
                _motionPolisher.Bind(this);
            }
        }

        public void InitSummon(ActorUnit summoner, float duration)
        {
            Team = summoner.Team;
            CombatFaction = summoner.CombatFaction;
            IsPvpFighter = summoner.IsPvpFighter;
            IsSummon = true;
            DisplayName = "Tiểu Quỷ Hồn";
            Level = summoner.Level;
            _summonLifeTimer = duration;

            EnsureController(0.35f, 1.4f);
            MainVisual = CharacterVisualFactory.BuildSoulMinionMesh();
            MainVisual.transform.SetParent(transform, false);
            VisualBaseScale = MainVisual != null ? MainVisual.transform.localScale.x : 1f;
            Anim = MainVisual != null ? MainVisual.GetComponentInChildren<Animator>() : null;
            if (Anim != null) Anim.applyRootMotion = false;

            MaxHp = summoner.MaxHp * 0.45f;
            Hp = MaxHp;
            Atk = summoner.Atk * 0.55f;
            Def = summoner.Def * 0.5f;
            MoveSpeed = 6.2f;
            AtkSpeed = 1.2f;
            AttackRange = 10f;
            IsRanged = true;
            MaxPoise = 40f;
            Poise = MaxPoise;
            BuildOverheadBar(new Color(0.65f, 0.35f, 1f), 1.85f);
            SetupCombatAttachments(0.35f, 1.4f);
            _motionPolisher = GetComponent<CharacterMotionPolisher>();
            if (_motionPolisher == null) _motionPolisher = gameObject.AddComponent<CharacterMotionPolisher>();
            _motionPolisher.Bind(this);
        }

        public void RefreshWeaponTrailsCache()
        {
            _weaponTrails = GetComponentsInChildren<WeaponBladeTrail3D>(true);
        }

        public void PulseWeaponTrails(float duration, Color customCol = default)
        {
            if (_weaponTrails == null || _weaponTrails.Length == 0)
                _weaponTrails = GetComponentsInChildren<WeaponBladeTrail3D>(true);
            if (_weaponTrails == null) return;
            for (int i = 0; i < _weaponTrails.Length; i++)
                if (_weaponTrails[i] != null) _weaponTrails[i].Activate(duration, customCol);
        }

        private void SetupCombatAttachments(float radius, float height)
        {
            ActorHurtbox.AttachTo(this, radius, height);
            _hitboxSweep = WeaponHitboxSweep3D.EnsureOn(this);
            StatusVisualAttachment.AttachTo(this);
            RefreshWeaponTrailsCache();
        }

        private void EnsureController(float radius, float height)
        {
            Controller = GetComponent<CharacterController>();
            if (Controller == null) Controller = gameObject.AddComponent<CharacterController>();
            Controller.radius = radius;
            Controller.height = height;
            Controller.center = new Vector3(0f, height * 0.5f, 0f);
            Controller.stepOffset = Mathf.Min(0.42f, height * 0.25f);
            Controller.skinWidth = 0.03f;
            Controller.minMoveDistance = 0f;
            Controller.slopeLimit = 45f;
            SyncFriendlyControllerCollisions();
        }

        private void SyncFriendlyControllerCollisions()
        {
            if (Controller == null || !Controller.enabled || Team != Team.Hero) return;
            for (int i = 0; i < AllUnits.Count; i++)
            {
                var u = AllUnits[i];
                if (u == null || u == this || u.Team != Team.Hero || u.Controller == null || !u.Controller.enabled)
                    continue;
                Physics.IgnoreCollision(Controller, u.Controller, true);
            }
        }

        public void ConfigureForPvpDuel(int faction, bool balancedStats, bool isEnemyOfLocal)
        {
            CombatFaction = faction;
            IsPvpFighter = true;
            PvpHealsRemaining = MaxPvpHealsPerRound;
            if (balancedStats && HeroClass != null)
            {
                Level = 20;
                float lvlMult = 1f + (Level - 1) * 0.11f;
                float hp = HeroClass.hp * lvlMult;
                float mp = HeroClass.mana * (1f + (Level - 1) * 0.06f);
                float atk = HeroClass.atk * lvlMult;
                float def = HeroClass.def + (Level - 1) * 3.5f;
                float aspd = HeroClass.atkSpeed;
                float crit = HeroClass.crit;
                float crd = 1.75f;
                float spd = HeroClass.moveSpeed;
                float ls = (HeroClass.id == 6) ? 0.04f : 0f;
                float cdr = 0.08f;
                float healB = (HeroClass.id == 9) ? 0.15f : 0f;

                ClassSpecializationSystem.ApplyBuildStatModifiers(
                    HeroClass.id, BuildIndex,
                    ref hp, ref mp, ref atk, ref def,
                    ref aspd, ref crit, ref crd, ref spd,
                    ref ls, ref cdr, ref healB);

                // PvP Arena pacing: 3.1x HP pool + slightly tuned ATK so 1v1 duels have crisp combos, dodges & skill outplays
                MaxHp = Mathf.Round(hp * 3.15f);
                Hp = MaxHp;
                MaxMana = Mathf.Round(mp * 1.25f);
                Mana = MaxMana;
                Atk = Mathf.Round(atk * 0.76f);
                Def = Mathf.Round(def * 1.12f);
                AtkSpeed = Mathf.Clamp(aspd, 0.55f, 3.0f);
                CritChance = Mathf.Clamp(crit, 0f, 0.55f);
                CritDamage = crd;
                MoveSpeed = spd;
                Lifesteal = Mathf.Clamp(ls, 0f, 0.30f);
                CooldownReduction = Mathf.Clamp(cdr, 0f, 0.45f);
                HealBonus = healB * 0.70f;
                MaxPoise = HeroClass.id <= 2 ? 140f : 95f;
                Poise = MaxPoise;

                for (int i = 0; i < 4; i++)
                    SkillMaxCds[i] = HeroClass.skills[i].cooldown * (1f - CooldownReduction);
            }
            else
            {
                MaxHp = Mathf.Round(MaxHp * 2.4f);
                Hp = MaxHp;
            }

            if (Application.isPlaying)
            {
                if (_hpBarRoot != null) Destroy(_hpBarRoot.gameObject);
                _hpBarRoot = null;
                _hpBarFill = null;
                _nameLabel = null;
                _nameShadowLabel = null;
                if (isEnemyOfLocal)
                {
                    BuildOverheadBar(new Color(0.95f, 0.14f, 0.18f, 0.98f), 2.28f, forceEnemyStyle: true);
                    if (_nameLabel != null) _nameLabel.color = new Color(1.0f, 0.44f, 0.42f, 0.98f);
                }
                else
                {
                    BuildOverheadBar(new Color(0.18f, 0.84f, 0.38f, 0.98f), 2.28f, forceEnemyStyle: false);
                    if (_nameLabel != null) _nameLabel.color = IsLocalPlayer
                        ? new Color(0.68f, 1.0f, 0.72f, 0.98f)
                        : new Color(0.48f, 0.96f, 0.60f, 0.98f);
                }
            }
        }

        public void ResetForPvpRound(Vector3 spawnPos, float yaw)
        {
            StopAllCoroutines();
            if (_hitboxSweep != null) _hitboxSweep.CancelAllSweeps();
            if (InBearForm) SetBearForm(false);

            IsDead = false;
            IsDowned = false;
            IsStaggered = false;
            IsInvincible = false;
            IsSprinting = false;
            ReviveProgress = 0f;
            Statuses.Clear();
            TauntTarget = null;
            _knockbackVel = Vector3.zero;
            _lungeVel = Vector3.zero;
            _pendingPlanarMove = Vector3.zero;
            _velocity = Vector3.zero;
            BasicAttackCd = 0f;
            HeavyAttackCd = 0f;
            DodgeCd = 0f;
            CleanseCd = 0f;
            CcImmuneTimer = 0f;
            GuardBreakLockTimer = 0f;
            _timedBlockRemaining = 0f;
            SetBlocking(false, fromNetwork: true);
            PvpHealsRemaining = MaxPvpHealsPerRound;
            _jumpCooldown = 0f;
            ComboStep = 0;
            for (int i = 0; i < 4; i++) SkillCds[i] = 0f;

            Hp = MaxHp;
            Mana = MaxMana;
            Stamina = MaxStamina;
            Poise = MaxPoise;
            Shield = 0f;

            if (Controller != null) Controller.enabled = false;
            transform.position = spawnPos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Controller != null) Controller.enabled = true;

            var mirror = GetComponent<RemoteActorMirror>();
            if (mirror != null) mirror.SnapImmediate(spawnPos, yaw);

            if (_motionPolisher != null) _motionPolisher.SetDeadBool(false);
            else if (Anim != null) Anim.SetBool(HashDead, false);

            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(true);
        }

        public void RecalculateStats(bool refillVitals = false)
        {
            if (HeroClass == null) return;
            float hpRatio = MaxHp > 0 ? Hp / MaxHp : 1f;
            float mpRatio = MaxMana > 0 ? Mana / MaxMana : 1f;

            float lvlMult = 1f + (Level - 1) * 0.11f;
            float hp = HeroClass.hp * lvlMult;
            float mp = HeroClass.mana * (1f + (Level - 1) * 0.06f);
            float atk = HeroClass.atk * lvlMult;
            float def = HeroClass.def + (Level - 1) * 3.5f;
            float aspd = HeroClass.atkSpeed;
            float crit = HeroClass.crit;
            float crd = 1.85f;
            float spd = HeroClass.moveSpeed;
            float ls = (HeroClass.id == 6) ? 0.04f : 0f; // Warlock passive
            float cdr = 0f;
            float healB = (HeroClass.id == 9) ? 0.15f : 0f; // Cleric passive

            // Local profile bonuses & equipment (AI party scales proportionally with player's level/gear)
            var prof = GameSession.SafeProfile;
            if (IsLocalPlayer)
            {
                hp += prof.bonusHpPts * 45f;
                atk += prof.bonusAtkPts * 8f;
                def += prof.bonusDefPts * 5f;
                cdr += prof.bonusHastePts * 0.02f;
                crit += prof.bonusHastePts * 0.01f;

                foreach (var eq in prof.equipped)
                {
                    if (eq == null) continue;
                    if (!ClassSpecializationSystem.EvaluateCompatibility(HeroClass.id, eq, out float eqMult, out _))
                        continue;
                    hp += eq.hp * eqMult;
                    mp += eq.mana * eqMult;
                    atk += eq.atk * eqMult;
                    def += eq.def * eqMult;
                    aspd += eq.atkSpeed * eqMult;
                    crit += eq.crit * eqMult;
                    ls += eq.lifesteal * eqMult;
                    cdr += eq.cdr * eqMult;
                }
            }
            else
            {
                // AI teammates get automatic gear scaling matching current floor
                float gearScale = (prof.selectedFloor - 1) * 0.18f;
                hp *= (1f + gearScale);
                atk *= (1f + gearScale);
                def += (prof.selectedFloor - 1) * 6f;
            }

            // Phase 4: 30 Authentic Build Specialization Modifiers across all 10 Classes
            ClassSpecializationSystem.ApplyBuildStatModifiers(
                HeroClass.id, BuildIndex,
                ref hp, ref mp, ref atk, ref def,
                ref aspd, ref crit, ref crd, ref spd,
                ref ls, ref cdr, ref healB);

            if (InBearForm)
            {
                def *= 1.60f;
                atk *= 1.20f;
                IsRanged = false;
                AttackRange = 2.8f;
            }
            else
            {
                IsRanged = HeroClass.ranged;
                AttackRange = HeroClass.attackRange;
            }

            MaxHp = Mathf.Max(100f, Mathf.Round(hp));
            MaxMana = Mathf.Max(50f, Mathf.Round(mp));
            Atk = Mathf.Max(10f, atk);
            Def = Mathf.Max(0f, def);
            AtkSpeed = Mathf.Clamp(aspd, 0.5f, 3.5f);
            CritChance = Mathf.Clamp(crit, 0f, 0.85f);
            CritDamage = crd;
            MoveSpeed = spd;
            Lifesteal = Mathf.Clamp(ls, 0f, 0.5f);
            CooldownReduction = Mathf.Clamp(cdr, 0f, 0.55f);
            HealBonus = healB;

            for (int i = 0; i < 4; i++)
            {
                int rank = ClassSpecializationSystem.GetSkillRank(this, i);
                float rankCdMult = ClassSpecializationSystem.GetSkillCooldownMultiplier(rank);
                SkillMaxCds[i] = HeroClass.skills[i].cooldown * rankCdMult * (1f - CooldownReduction);
            }

            if (refillVitals)
            {
                Hp = MaxHp;
                Mana = MaxMana;
            }
            else
            {
                Hp = Mathf.Clamp(MaxHp * hpRatio, 1f, MaxHp);
                Mana = Mathf.Clamp(MaxMana * mpRatio, 0f, MaxMana);
            }

            if (IsLocalPlayer)
            {
                EnemyVisualArmorKit.RefreshHeroLegendaryEquipmentVisuals(this);
            }
        }

        private static Mesh _sharedBarCubeMesh;
        private static Material _sharedBarBorderMat;
        private static Material _sharedBarBgMat;
        private static readonly Dictionary<Color32, Material> _sharedBarFillMats = new Dictionary<Color32, Material>();

        private static GameObject CreateSharedBarQuad(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            if (_sharedBarCubeMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _sharedBarCubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = _sharedBarCubeMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static Material GetSharedBarFillMat(Color col)
        {
            Color32 key = col;
            if (_sharedBarFillMats.TryGetValue(key, out Material cached) && cached != null)
                return cached;
            Material m = CharacterVisualFactory.MakeTransparentMat(col, col * 0.28f);
            _sharedBarFillMats[key] = m;
            return m;
        }

        private static Font _sharedOverheadFont;
        private TextMesh _nameShadowLabel;

        private static Font GetOverheadFont()
        {
            if (_sharedOverheadFont != null) return _sharedOverheadFont;
            _sharedOverheadFont = Resources.Load<Font>("UI/Fonts/AncientDisplay")
                                  ?? Resources.Load<Font>("UI/Fonts/GothicTitle");
            return _sharedOverheadFont;
        }

        private void SetupOverheadNameLabel(Transform parent, float yPos, bool isAlly, bool isHumanPlayer)
        {
            Font f = GetOverheadFont();
            int fSize = isHumanPlayer ? 34 : (isAlly ? 30 : 30);
            float cSize = isHumanPlayer ? 0.027f : (isAlly ? 0.024f : 0.032f);
            Color mainCol = isHumanPlayer
                ? new Color(0.99f, 0.89f, 0.56f, 0.98f)
                : (isAlly ? new Color(0.92f, 0.85f, 0.68f, 0.92f) : new Color(0.98f, 0.80f, 0.74f, 0.96f));

            var lblObj = new GameObject("Name");
            lblObj.transform.SetParent(parent, false);
            lblObj.transform.localPosition = new Vector3(0f, yPos, 0f);
            _nameLabel = lblObj.AddComponent<TextMesh>();
            var mainRend = lblObj.GetComponent<MeshRenderer>();
            if (f != null)
            {
                _nameLabel.font = f;
                if (mainRend != null && f.material != null) mainRend.sharedMaterial = f.material;
            }
            _nameLabel.text = DisplayName;
            _nameLabel.fontSize = fSize;
            _nameLabel.characterSize = cSize;
            _nameLabel.anchor = TextAnchor.MiddleCenter;
            _nameLabel.fontStyle = FontStyle.Bold;
            _nameLabel.color = mainCol;
            if (mainRend != null) mainRend.sortingOrder = 16;

            // Crisp dark drop-shadow behind overhead name for razor legibility over torches & stone
            var shObj = new GameObject("NameShadow");
            shObj.transform.SetParent(lblObj.transform, false);
            shObj.transform.localPosition = new Vector3(0.015f, -0.016f, 0.010f);
            _nameShadowLabel = shObj.AddComponent<TextMesh>();
            var shRend = shObj.GetComponent<MeshRenderer>();
            if (f != null)
            {
                _nameShadowLabel.font = f;
                if (shRend != null && f.material != null) shRend.sharedMaterial = f.material;
            }
            _nameShadowLabel.text = DisplayName;
            _nameShadowLabel.fontSize = fSize;
            _nameShadowLabel.characterSize = cSize;
            _nameShadowLabel.anchor = TextAnchor.MiddleCenter;
            _nameShadowLabel.fontStyle = FontStyle.Bold;
            _nameShadowLabel.color = new Color(0.03f, 0.02f, 0.01f, 0.92f);
            if (shRend != null) shRend.sortingOrder = 15;
        }

        private void RefreshOverheadHeadBone()
        {
            _overheadHeadBone = null;
            if (MainVisual == null) return;
            if (Anim != null && Anim.isHuman)
                _overheadHeadBone = Anim.GetBoneTransform(HumanBodyBones.Head);
            if (_overheadHeadBone != null) return;

            var all = MainVisual.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (string.Equals(n, "Bip001 Head", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "HP_Head", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "Head", StringComparison.OrdinalIgnoreCase))
                {
                    _overheadHeadBone = all[i];
                    return;
                }
            }
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _overheadHeadBone = all[i];
                    return;
                }
            }
        }

        private void AttachOverheadFollower(GameObject root, float yOffset)
        {
            _overheadBaseY = yOffset;
            RefreshOverheadHeadBone();
            var follower = root.GetComponent<OverheadNameplateFollower>();
            if (follower == null) follower = root.AddComponent<OverheadNameplateFollower>();
            follower.Bind(this);
        }

        private void BuildLocalOverheadNameplate(float yOffset)
        {
            var root = new GameObject("OverheadBar");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, yOffset, 0f);
            _hpBarRoot = root.transform;
            _hpBarFill = null;
            SetupOverheadNameLabel(root.transform, 0.04f, isAlly: true, isHumanPlayer: true);
            AttachOverheadFollower(root, yOffset);
        }

        private void BuildOverheadBar(Color fillColor, float yOffset, bool forceEnemyStyle = false)
        {
            var root = new GameObject("OverheadBar");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, yOffset, 0f);
            _hpBarRoot = root.transform;
            AttachOverheadFollower(root, yOffset);

            bool isAlly = Team == Team.Hero && !forceEnemyStyle;
            bool isHumanTeammate = isAlly && PartySlotIndex >= 0 && PartySlotIndex < 4
                && GameSession.I != null && GameSession.I.Party != null
                && GameSession.I.Party[PartySlotIndex] != null && GameSession.I.Party[PartySlotIndex].isHuman;

            float barW = IsPvpFighter ? (forceEnemyStyle ? 0.86f : 0.80f)
                : (isAlly ? 0.64f : (IsBoss ? 1.45f : (IsElite || IsMiniBoss ? 1.12f : 0.88f)));
            float barH = IsPvpFighter ? (forceEnemyStyle ? 0.074f : 0.066f)
                : (isAlly ? 0.052f : (IsBoss ? 0.11f : 0.078f));

            // Reuse shared static materials & cube mesh (0 Material allocations & 0 Collider destroys per monster!)
            if (_sharedBarBorderMat == null)
                _sharedBarBorderMat = CharacterVisualFactory.MakeTransparentMat(new Color(0.55f, 0.42f, 0.22f, 0.78f));
            if (_sharedBarBgMat == null)
                _sharedBarBgMat = CharacterVisualFactory.MakeTransparentMat(new Color(0.06f, 0.05f, 0.07f, 0.88f));

            CreateSharedBarQuad("Border", root.transform, new Vector3(0f, 0f, 0.004f), new Vector3(barW + 0.05f, barH + 0.04f, 0.014f), _sharedBarBorderMat);
            CreateSharedBarQuad("Bg", root.transform, Vector3.zero, new Vector3(barW, barH, 0.018f), _sharedBarBgMat);

            Color tonedFill = forceEnemyStyle
                ? fillColor
                : (IsPvpFighter ? new Color(0.18f, 0.84f, 0.38f, 0.98f) : (isAlly ? new Color(0.24f, 0.64f, 0.36f, 0.92f) : fillColor));
            var fMat = GetSharedBarFillMat(tonedFill);
            var fillHolder = new GameObject("FillPivot");
            fillHolder.transform.SetParent(root.transform, false);
            float halfFill = barW * 0.485f;
            fillHolder.transform.localPosition = new Vector3(-halfFill, 0f, -0.01f);
            CreateSharedBarQuad("Fill", fillHolder.transform, new Vector3(halfFill, 0f, 0f), new Vector3(halfFill * 2f, barH * 0.78f, 0.022f), fMat);
            _hpBarFill = fillHolder.transform;

            SetupOverheadNameLabel(root.transform, barH * 1.45f + 0.08f, isAlly, isHumanTeammate);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (BasicAttackCd > 0f) BasicAttackCd -= dt;
            if (HeavyAttackCd > 0f) HeavyAttackCd -= dt;
            if (DodgeCd > 0f) DodgeCd -= dt;
            if (CleanseCd > 0f) CleanseCd = Mathf.Max(0f, CleanseCd - dt);
            if (CcImmuneTimer > 0f) CcImmuneTimer = Mathf.Max(0f, CcImmuneTimer - dt);
            if (GuardBreakLockTimer > 0f) GuardBreakLockTimer = Mathf.Max(0f, GuardBreakLockTimer - dt);
            if (_jumpCooldown > 0f) _jumpCooldown -= dt;
            UpdateGuardState(dt);
            if (_comboWindowTimer > 0f)
            {
                _comboWindowTimer -= dt;
                if (_comboWindowTimer <= 0f) ComboStep = 0;
            }
            if (IsStaggered)
            {
                _staggerTimer -= dt;
                if (_staggerTimer <= 0f)
                {
                    IsStaggered = false;
                    Poise = MaxPoise;
                }
            }
            else if (Poise < MaxPoise)
            {
                if (_poiseRegenDelay > 0f) _poiseRegenDelay -= dt;
                else Poise = Mathf.Min(MaxPoise, Poise + MaxPoise * 0.22f * dt);
            }
            for (int i = 0; i < 4; i++) if (SkillCds[i] > 0f) SkillCds[i] = Mathf.Max(0f, SkillCds[i] - dt);

            if (IsSummon && !IsDead)
            {
                _summonLifeTimer -= dt;
                if (_summonLifeTimer <= 0f) { ForceKill(); return; }
            }

            if (InBearForm)
            {
                _bearFormTimer -= dt;
                if (_bearFormTimer <= 0f) SetBearForm(false);
            }

            // Passive mana, stamina & Druid out-of-combat regen (disabled in PvP to strictly honor 3-heal PvP cap)
            if (!IsDead && !IsDowned && Team == Team.Hero)
            {
                Mana = Mathf.Min(MaxMana, Mana + (8f + MaxMana * 0.025f) * dt);
                if (HeroClass != null && HeroClass.id == 8 && !IsPvpFighter)
                    Hp = Mathf.Min(MaxHp, Hp + MaxHp * 0.008f * dt);

                if (_staminaRegenDelay > 0f)
                {
                    _staminaRegenDelay = Mathf.Max(0f, _staminaRegenDelay - dt);
                }
                else if (!IsSprinting && !IsBlocking)
                {
                    Stamina = Mathf.Min(MaxStamina, Stamina + 30f * dt);
                }
            }

            // Co-op revive proximity check when downed (disabled in 1v1 PvP)
            if (IsDowned && !IsDead && !IsPvpFighter)
            {
                bool helperNear = false;
                foreach (var u in AllUnits)
                {
                    if (u != this && IsAllyOf(u) && !u.IsDead && !u.IsDowned && !u.IsSummon)
                    {
                        if (Vector3.Distance(transform.position, u.transform.position) <= 2.8f)
                        {
                            helperNear = true;
                            break;
                        }
                    }
                }
                if (helperNear)
                {
                    ReviveProgress += dt / 2.5f;
                    if (ReviveProgress >= 1f) Revive(0.5f);
                }
                else ReviveProgress = Mathf.Max(0f, ReviveProgress - dt * 0.3f);
            }

            UpdateStatuses(dt);
            UpdateGravityAndVisuals(dt);
        }

        private void UpdateStatuses(float dt)
        {
            for (int i = Statuses.Count - 1; i >= 0; i--)
            {
                var st = Statuses[i];
                st.remaining -= dt;
                st.tickTimer -= dt;
                if (st.tickTimer <= 0f)
                {
                    st.tickTimer = 1f;
                    if (st.type == StatusType.Burn || st.type == StatusType.Poison)
                    {
                        float dot = Mathf.Max(5f, st.power);
                        ReceiveTrueDot(dot, st.source, st.type == StatusType.Burn ? new Color(1f, 0.5f, 0.1f) : new Color(0.4f, 0.95f, 0.3f));
                    }
                    else if (st.type == StatusType.Regen && !IsDead && !IsDowned)
                    {
                        ReceiveHeal(Mathf.Max(12f, MaxHp * 0.04f), st.source);
                    }
                }
                if (st.remaining <= 0f)
                {
                    if (st.type == StatusType.Taunted) TauntTarget = null;
                    Statuses.RemoveAt(i);
                }
            }
        }

        private void UpdateGravityAndVisuals(float dt)
        {
            if (Team == Team.Hero)
            {
                _allyIgnoreSyncTimer -= dt;
                if (_allyIgnoreSyncTimer <= 0f)
                {
                    _allyIgnoreSyncTimer = 0.75f;
                    SyncFriendlyControllerCollisions();
                }
            }

            if (Controller != null && Controller.enabled && !IsDead && !IsNetworkMirrored)
            {
                bool groundedNow = (Controller.isGrounded || transform.position.y <= 0.05f) && _velocity.y <= 0.05f;
                if (groundedNow)
                {
                    _coyoteTimer = 0.12f;
                    _velocity.y = -2.4f;
                }
                else
                {
                    _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);
                    _velocity.y -= 20f * dt;
                }

                Vector3 planarImpulse = _knockbackVel + _lungeVel;
                Vector3 impulseDelta = Vector3.zero;
                if (planarImpulse.sqrMagnitude > 0.002f)
                {
                    impulseDelta = new Vector3(planarImpulse.x, 0f, planarImpulse.z) * dt;
                    _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, 1f - Mathf.Exp(-11f * dt));
                    _lungeVel = Vector3.Lerp(_lungeVel, Vector3.zero, 1f - Mathf.Exp(-15f * dt));
                }
                else
                {
                    _knockbackVel = Vector3.zero;
                    _lungeVel = Vector3.zero;
                }

                // Single unified CharacterController.Move per frame — zero double-step jitter, zero CCT teleport conflict!
                Vector3 totalMove = _pendingPlanarMove + impulseDelta;
                _pendingPlanarMove = Vector3.zero;
                bool wantMove = totalMove.sqrMagnitude > 0.0000005f || !groundedNow || _velocity.y > 0.05f;
                if (wantMove)
                {
                    totalMove.y = _velocity.y * dt;
                    Controller.Move(totalMove);
                }
            }
            else
            {
                _pendingPlanarMove = Vector3.zero;
                if (IsNetworkMirrored)
                {
                    _knockbackVel = Vector3.zero;
                    _lungeVel = Vector3.zero;
                }
            }

            if (_swingAnimTimer > 0f)
            {
                _swingAnimTimer -= dt;
                if (Anim == null && MainVisual != null)
                {
                    float s = Mathf.Sin(_swingAnimTimer * 24f) * 14f;
                    MainVisual.transform.localRotation = Quaternion.Euler(s, 0f, 0f);
                }
            }
            else if (Anim == null && MainVisual != null)
            {
                MainVisual.transform.localRotation = Quaternion.identity;
            }
        }

        internal void SyncOverheadNameplatePostCamera()
        {
            if (_hpBarRoot == null) return;

            if (!InBearForm && _overheadHeadBone != null && _overheadHeadBone.gameObject.activeInHierarchy)
            {
                Vector3 hp = _overheadHeadBone.position;
                float targetY;
                if (IsDead || IsDowned)
                    targetY = hp.y + 0.52f;
                else if (Team == Team.Hero)
                    targetY = Mathf.Max(transform.position.y + 1.92f, hp.y + 0.44f);
                else
                    targetY = Mathf.Max(transform.position.y + _overheadBaseY * 0.72f, hp.y + 0.46f);

                _hpBarRoot.position = new Vector3(hp.x, targetY, hp.z);
            }
            else
            {
                _hpBarRoot.position = transform.position + Vector3.up * _overheadBaseY;
            }

            Camera cam = Camera.main;
            if (cam != null)
                _hpBarRoot.rotation = cam.transform.rotation;

            if (_hpBarFill != null)
                _hpBarFill.localScale = new Vector3(Mathf.Clamp01(Hp / Mathf.Max(1f, MaxHp)), 1f, 1f);

            string finalLabel = IsDowned
                ? $"{DisplayName} [GỤC - Đứng gần cứu {(int)(ReviveProgress * 100)}%]"
                : DisplayName;
            if (_nameLabel != null && _nameLabel.text != finalLabel)
                _nameLabel.text = finalLabel;
            if (_nameShadowLabel != null && _nameShadowLabel.text != finalLabel)
                _nameShadowLabel.text = finalLabel;
        }

        public bool IsCrowdControlled()
        {
            return IsStaggered || HasStatus(StatusType.Stun) || HasStatus(StatusType.Freeze);
        }

        public void ApplyKnockback(Vector3 worldDir, float impulseSpeed)
        {
            if (IsDead || impulseSpeed <= 0.05f) return;
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 0.001f) worldDir = -transform.forward;
            worldDir.Normalize();

            float resist = IsBoss ? 0.08f : (IsMiniBoss ? 0.28f : (IsElite ? 0.52f : (Team == Team.Hero ? 0.45f : 1.0f)));
            if (InBearForm) resist *= 0.4f;
            _knockbackVel += worldDir * (impulseSpeed * resist);
            _knockbackVel = Vector3.ClampMagnitude(_knockbackVel, 14f);
        }

        public bool ApplyPoiseDamage(float poiseDmg, ActorUnit attacker)
        {
            if (IsDead || IsDowned || IsStaggered || IsCcImmune || poiseDmg <= 0f || MaxPoise <= 0f) return false;
            // Heroes only stagger from massive Boss/MiniBoss blows in PvE; in 1v1 PvP both fighters can break each other's guard!
            if (Team == Team.Hero && !IsPvpFighter) return false;

            _poiseRegenDelay = 3.4f;
            Poise = Mathf.Max(0f, Poise - poiseDmg);
            if (Poise > 0.01f) return false;

            IsStaggered = true;
            _staggerTimer = IsBoss ? 1.15f : (IsMiniBoss ? 1.75f : 2.15f);
            if (_hitboxSweep != null) _hitboxSweep.CancelAllSweeps();

            GameAudio.I.PlaySfx(GameSfx.GuardBreak, 0.9f);
            Vector3 breakPos = transform.position + Vector3.up * (Controller != null ? Controller.height * 0.65f : 1.15f);
            CombatFeelManager.I.SpawnHitImpact(breakPos, Vector3.up, new Color(1f, 0.84f, 0.28f), true, this, false);
            CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * (Controller != null ? Controller.height + 0.45f : 2.15f), "PHÁ GIÁP!", new Color(1f, 0.86f, 0.24f), 0.92f);

            if (attacker != null && attacker.IsLocalPlayer)
            {
                CombatFeelManager.I.TriggerHitStop(0.065f, 0.04f);
                if (OrbitCamera3D.Instance != null) OrbitCamera3D.Instance.Shake(0.28f, 0.24f);
                if (ScreenCombatFeedbackUI.Instance != null)
                    ScreenCombatFeedbackUI.Instance.NotifyCombatSurge(new Color(1f, 0.84f, 0.28f), 0.38f);
            }
            return true;
        }

        public bool CanAct()
        {
            return !MovementLocked && !IsDead && !IsDowned && !IsCrowdControlled();
        }

        public bool HasStatus(StatusType t)
        {
            for (int i = 0; i < Statuses.Count; i++) if (Statuses[i].type == t) return true;
            return false;
        }

        public void ApplyStatus(StatusType type, float duration, float power = 0f, ActorUnit source = null)
        {
            if (type == StatusType.None || IsDead) return;
            bool isCcType = type == StatusType.Stun || type == StatusType.Freeze || type == StatusType.Slow || type == StatusType.Taunted;
            if (isCcType && IsCcImmune)
            {
                CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.15f, "MIỄN KHỐNG!", new Color(0.55f, 0.96f, 1f), 0.72f);
                return;
            }
            if (isCcType && IsBlocking)
            {
                return;
            }
            if (HeroClass != null && source != null && source.HeroClass != null && source.HeroClass.id == 5 && source.BuildIndex == 1)
            {
                // Mage Frost build: +50% freeze/slow duration
                if (type == StatusType.Freeze || type == StatusType.Slow) duration *= 1.5f;
            }
            if (IsBoss && (type == StatusType.Stun || type == StatusType.Freeze)) duration *= 0.4f;

            var existing = Statuses.Find(s => s.type == type);
            if (existing != null)
            {
                existing.remaining = Mathf.Max(existing.remaining, duration);
                existing.power = Mathf.Max(existing.power, power);
                existing.source = source;
            }
            else
            {
                Statuses.Add(new ActiveStatus { type = type, remaining = duration, power = power, tickTimer = 0.9f, source = source });
                string label = GameDB.StatusName(type);
                if (!string.IsNullOrEmpty(label))
                    CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.1f, label, GameDB.IsDebuff(type) ? new Color(1f, 0.65f, 0.25f) : new Color(0.45f, 1f, 0.7f), 0.75f);
            }
            if (type == StatusType.Taunted && source != null) TauntTarget = source;
        }

        public void CleanseDebuffs()
        {
            Statuses.RemoveAll(s => GameDB.IsDebuff(s.type));
            TauntTarget = null;
        }

        public bool HasAnyCrowdControlOrDebuff()
        {
            if (IsStaggered) return true;
            for (int i = 0; i < Statuses.Count; i++)
                if (GameDB.IsDebuff(Statuses[i].type)) return true;
            return false;
        }

        public void SyncPvpHealsFromNetwork(int remaining)
        {
            PvpHealsRemaining = Mathf.Clamp(remaining, 0, MaxPvpHealsPerRound);
        }

        public bool TryConsumePvpHealCharge(bool showWarning = true)
        {
            if (!IsPvpFighter) return true;
            if (PvpHealsRemaining <= 0)
            {
                if (showWarning && IsLocalPlayer)
                {
                    GameAudio.I.PlaySfx(GameSfx.Click, 0.7f);
                    CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.25f, "HẾT 3/3 LƯỢT HỒI MÁU PVP!", new Color(1f, 0.36f, 0.30f), 0.88f);
                }
                return false;
            }
            PvpHealsRemaining = Mathf.Max(0, PvpHealsRemaining - 1);
            return true;
        }

        /// <summary>
        /// Crowd-Control Cleanse Skill [C / 6]: usable EVEN WHILE Stunned, Frozen, or Staggered.
        /// Strips all CC & debuffs, restores Poise, grants 1.5s Unstoppable CC Immunity + brief Speed burst.
        /// </summary>
        public bool TryCleanseCC()
        {
            if (IsDead || IsDowned || MovementLocked || CleanseCd > 0f) return false;

            float effCd = Mathf.Max(11f, CleanseMaxCd * (1f - CooldownReduction * 0.5f));
            CleanseCd = effCd;
            IsStaggered = false;
            _staggerTimer = 0f;
            Poise = MaxPoise;
            _knockbackVel = Vector3.zero;
            CleanseDebuffs();
            CcImmuneTimer = 1.55f;
            ApplyStatus(StatusType.SpeedUp, 1.35f, 0f, this);

            Vector3 burstPos = transform.position + Vector3.up * 1.15f;
            Color cleanseCol = new Color(0.45f, 0.96f, 1.0f);
            CharacterVisualFactory.SpawnBurst(burstPos, cleanseCol, 2.5f, 0.42f);
            CharacterVisualFactory.SpawnBurst(burstPos, new Color(1f, 0.90f, 0.45f), 1.65f, 0.30f);
            CombatFeelManager.I.SpawnShieldAegisBlock(burstPos, transform.rotation, cleanseCol, 1.15f);
            GameAudio.I.PlaySfx(GameSfx.Shield, 0.88f);
            GameAudio.I.PlaySfx(GameSfx.LevelUp, 0.52f);
            CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.35f, "GIẢI KHỐNG CHẾ!", cleanseCol, 0.98f);

            if (IsLocalPlayer && OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.PunchFov(2.4f, 0.22f);
            if (Team == Team.Hero)
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.Cleanse, -1, transform.forward, transform.position);
            return true;
        }

        /// <summary>
        /// Active Guard / Perfect Parry Stance [Hold G]:
        /// - First 0.28s = Perfect Parry (92% DR, +18 Stamina refund, staggers melee attacker!)
        /// - Sustained Hold = Guard (65% DR, 75% KB resist, CC immune, drains 14 Stamina/s + stamina on hit)
        /// </summary>
        public void SetBlocking(bool active, bool fromNetwork = false)
        {
            if (active)
            {
                if (IsBlocking) return;
                if (!fromNetwork)
                {
                    if (!CanAct() || GuardBreakLockTimer > 0f || IsInvincible) return;
                    if (IsLocalPlayer && Stamina < 10f)
                    {
                        CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.15f, "KHÔNG ĐỦ THỂ LỰC ĐỠ!", new Color(1f, 0.55f, 0.35f), 0.72f);
                        return;
                    }
                }
                IsBlocking = true;
                IsSprinting = false;
                _blockElapsed = 0f;
                EnsureGuardWardVisual();
                if (_guardWardVisual != null) _guardWardVisual.SetActive(true);
                UpdateGuardWardVisualTint();
                if (!fromNetwork && Team == Team.Hero)
                {
                    GameAudio.I.PlaySfxVaried(GameSfx.Shield, 0.48f, 0.05f, 1.18f);
                    CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.BlockStart, -1, transform.forward, transform.position);
                }
            }
            else
            {
                if (!IsBlocking) return;
                IsBlocking = false;
                _blockElapsed = 0f;
                _timedBlockRemaining = 0f;
                if (_guardWardVisual != null) _guardWardVisual.SetActive(false);
                if (!fromNetwork && Team == Team.Hero)
                    CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.BlockEnd, -1, transform.forward, transform.position);
            }
        }

        public void TriggerTimedGuard(float duration = 1.25f)
        {
            if (!CanAct() || GuardBreakLockTimer > 0f) return;
            _timedBlockRemaining = Mathf.Max(_timedBlockRemaining, duration);
            SetBlocking(true);
        }

        private void UpdateGuardState(float dt)
        {
            if (!IsBlocking) return;

            if (IsDead || IsDowned || MovementLocked || IsCrowdControlled() || IsInvincible)
            {
                SetBlocking(false);
                return;
            }

            _blockElapsed += dt;
            if (_timedBlockRemaining > 0f)
            {
                _timedBlockRemaining -= dt;
                if (_timedBlockRemaining <= 0f)
                {
                    SetBlocking(false);
                    return;
                }
            }

            if (!IsNetworkMirrored)
            {
                DrainStaminaContinuous(14f * dt);
                if (Stamina <= 0.5f)
                {
                    SetBlocking(false);
                    GuardBreakLockTimer = 1.2f;
                    if (IsLocalPlayer)
                        CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.2f, "CẠN THỂ LỰC ĐỠ!", new Color(1f, 0.62f, 0.30f), 0.80f);
                    return;
                }
            }

            UpdateGuardWardVisualTint();
        }

        private void EnsureGuardWardVisual()
        {
            if (_guardWardVisual != null) return;
            _guardWardVisual = new GameObject("GothicGuardWard");
            _guardWardVisual.transform.SetParent(transform, false);
            _guardWardVisual.transform.localPosition = new Vector3(0f, 1.08f, 0.64f);
            _guardWardVisual.transform.localRotation = Quaternion.identity;

            _guardWardMat = CharacterVisualFactory.MakeTransparentMat(
                new Color(0.32f, 0.78f, 1.0f, 0.28f),
                new Color(0.38f, 0.82f, 1.0f) * 0.85f);
            _guardWardRimMat = CharacterVisualFactory.MakeTransparentMat(
                new Color(1.0f, 0.84f, 0.36f, 0.72f),
                new Color(1.0f, 0.86f, 0.40f) * 1.25f);

            // Curved translucent Gothic Aegis kite-shield ward (center plate + diamond emblem + bronze-gold trim bars)
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "WardPlate", _guardWardVisual.transform,
                Vector3.zero, new Vector3(1.12f, 1.28f, 0.05f), _guardWardMat, Quaternion.identity, keepCollider: false);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "WardTopRim", _guardWardVisual.transform,
                new Vector3(0f, 0.65f, 0.02f), new Vector3(1.18f, 0.07f, 0.07f), _guardWardRimMat, Quaternion.identity, keepCollider: false);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "WardBotRim", _guardWardVisual.transform,
                new Vector3(0f, -0.65f, 0.02f), new Vector3(0.92f, 0.07f, 0.07f), _guardWardRimMat, Quaternion.identity, keepCollider: false);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "WardCrossV", _guardWardVisual.transform,
                new Vector3(0f, 0f, 0.03f), new Vector3(0.08f, 1.18f, 0.06f), _guardWardRimMat, Quaternion.identity, keepCollider: false);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "WardCrossH", _guardWardVisual.transform,
                new Vector3(0f, 0.12f, 0.03f), new Vector3(0.98f, 0.08f, 0.06f), _guardWardRimMat, Quaternion.identity, keepCollider: false);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "WardCrest", _guardWardVisual.transform,
                new Vector3(0f, 0.12f, 0.045f), new Vector3(0.30f, 0.30f, 0.06f), _guardWardRimMat, Quaternion.Euler(0f, 0f, 45f), keepCollider: false);
            _guardWardVisual.SetActive(false);
        }

        private void UpdateGuardWardVisualTint()
        {
            if (_guardWardVisual == null || _guardWardMat == null) return;
            bool parry = IsPerfectParryWindow;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (parry ? 28f : 7f));
            Color plate = parry
                ? new Color(1.0f, 0.88f, 0.36f, 0.46f * pulse)
                : new Color(0.30f, 0.78f, 1.0f, 0.28f * pulse);
            if (_guardWardMat.HasProperty("_BaseColor")) _guardWardMat.SetColor("_BaseColor", plate);
            _guardWardMat.color = plate;
            float s = parry ? 1.09f : 1.0f;
            _guardWardVisual.transform.localScale = Vector3.one * s;
        }

        private void TriggerGuardBreak(ActorUnit attacker, Vector3 hitPt)
        {
            SetBlocking(false);
            GuardBreakLockTimer = GuardBreakMaxLock;
            IsStaggered = true;
            _staggerTimer = 1.35f;
            Poise = 0f;
            if (_hitboxSweep != null) _hitboxSweep.CancelAllSweeps();

            GameAudio.I.PlaySfx(GameSfx.GuardBreak, 0.95f);
            CombatFeelManager.I.SpawnPoiseShatter(hitPt, new Color(1f, 0.52f, 0.22f));
            CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.35f, "VỠ THẾ ĐỠ!", new Color(1f, 0.38f, 0.24f), 1.02f);

            if (IsLocalPlayer && OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.Shake(0.30f, 0.24f);
            if (attacker != null && attacker.IsLocalPlayer)
                CombatFeelManager.I.TriggerHitStop(0.065f, 0.05f);
        }

        public float EffectiveMoveSpeed()
        {
            float m = MoveSpeed;
            if (IsBlocking) m *= 0.42f;
            if (HasStatus(StatusType.Slow)) m *= 0.58f;
            if (HasStatus(StatusType.SpeedUp) || HasStatus(StatusType.Rage)) m *= 1.25f;
            return m;
        }

        public float EffectiveAttack()
        {
            float a = Atk;
            if (HeroClass != null && HeroClass.id == 2)
            {
                // Berserker passive: up to +60% damage as HP drops
                float missing = 1f - Mathf.Clamp01(Hp / Mathf.Max(1f, MaxHp));
                a *= (1f + missing * 0.60f);
            }
            if (HasStatus(StatusType.AtkUp)) a *= 1.25f;
            if (HasStatus(StatusType.Rage)) a *= 1.40f;
            return a;
        }

        public float EffectiveDefense()
        {
            float d = Def;
            if (HasStatus(StatusType.DefUp)) d *= 1.45f;
            return d;
        }

        public bool ConsumeStamina(float amount)
        {
            if (Stamina < amount) return false;
            Stamina = Mathf.Max(0f, Stamina - amount);
            _staminaRegenDelay = 0.55f;
            return true;
        }

        public void DrainStaminaContinuous(float amount)
        {
            Stamina = Mathf.Max(0f, Stamina - amount);
            _staminaRegenDelay = 0.45f;
        }

        public void MoveWorld(Vector3 worldDelta)
        {
            if (!CanAct()) return;
            worldDelta.y = 0f;
            float mag = worldDelta.magnitude;
            if (Controller != null && Controller.enabled && mag > 0.00005f)
            {
                _pendingPlanarMove += worldDelta;
            }
            if (_motionPolisher == null && Anim != null)
            {
                Anim.SetFloat(HashSpeed, Mathf.Clamp01(mag / Mathf.Max(0.01f, EffectiveMoveSpeed() * Time.deltaTime)), 0.1f, Time.deltaTime);
            }
        }

        public void StopMovingAnim()
        {
            IsSprinting = false;
            if (_motionPolisher == null && Anim != null) Anim.SetFloat(HashSpeed, 0f, 0.12f, Time.deltaTime);
        }

        public void FaceDirection(Vector3 dir, float turnSpeed = 14f)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
        }

        public bool TryJump()
        {
            if (!CanAct() || _jumpCooldown > 0f) return false;
            if (!IsGroundedUnit && _coyoteTimer <= 0f) return false;
            if (IsLocalPlayer && Stamina < 8f) return false;
            if (IsBlocking) SetBlocking(false);

            if (IsLocalPlayer) ConsumeStamina(8f);
            _jumpCooldown = JumpMaxCd;
            _coyoteTimer = 0f;
            _velocity.y = 7.9f;

            GameAudio.I.PlaySfx(GameSfx.Jump, 0.72f);
            if (_motionPolisher != null) _motionPolisher.NotifyJumpTakeoff();
            if (Team == Team.Hero)
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.Jump, -1, transform.forward, transform.position);
            return true;
        }

        public bool TryDodge(Vector3 moveDir)
        {
            if (!CanAct() || DodgeCd > 0f) return false;
            if (IsLocalPlayer && !ConsumeStamina(18f)) return false;
            if (IsBlocking) SetBlocking(false);

            IsSprinting = false;
            DodgeCd = 1.15f;
            Vector3 dir = moveDir.sqrMagnitude > 0.02f ? moveDir.normalized : transform.forward;
            dir.y = 0f;
            transform.rotation = Quaternion.LookRotation(dir);
            if (_motionPolisher != null) _motionPolisher.TriggerAction("Dodge");
            else if (Anim != null) Anim.SetTrigger(HashDodge);
            GameAudio.I.PlaySfx(GameSfx.Dodge, 0.7f);
            if (IsLocalPlayer && OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.PunchFov(3.2f, 0.24f);
            StartCoroutine(DodgeCoroutine(dir, 5.8f, 0.26f));
            if (Team == Team.Hero)
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.Dodge, -1, dir, transform.position);
            return true;
        }

        private IEnumerator DodgeCoroutine(Vector3 dir, float dist, float dur)
        {
            IsInvincible = true;
            float t = 0f;
            float spd = dist / dur;
            int ghostsSpawned = 0;
            while (t < dur)
            {
                if (_motionPolisher != null && ghostsSpawned < 4 && t >= ghostsSpawned * 0.064f)
                {
                    float ghostOpacity = Mathf.Lerp(0.74f, 0.96f, ghostsSpawned / 3f);
                    _motionPolisher.SpawnDodgeGhost(ghostOpacity);
                    ghostsSpawned++;
                }
                // Feed into unified _pendingPlanarMove instead of calling Controller.Move twice per frame!
                if (Controller != null && Controller.enabled)
                    _pendingPlanarMove += dir * (spd * Time.deltaTime);
                t += Time.deltaTime;
                yield return null;
            }
            IsInvincible = false;
        }

        private Vector3 GetWeaponProjectileOrigin(Vector3 aimDir)
        {
            Vector3 fallback = transform.position + Vector3.up * 1.25f + aimDir * 0.55f;
            if (WeaponRig != null)
            {
                WeaponRig.EnsureWeaponsVisible();
                return WeaponRig.GetProjectileSpawnWorldPos(transform.position + Vector3.up * 1.25f, aimDir);
            }
            return fallback;
        }

        private void GetCombatTiming(out float basicWindup, out float basicActive, out float heavyWindup, out float heavyActive, out float skillWindup)
        {
            if (WeaponRig != null && WeaponRig.Loadout != null)
            {
                basicWindup = WeaponRig.Loadout.BasicWindup;
                basicActive = WeaponRig.Loadout.BasicActive;
                heavyWindup = WeaponRig.Loadout.HeavyWindup;
                heavyActive = WeaponRig.Loadout.HeavyActive;
                skillWindup = WeaponRig.Loadout.SkillCastWindup;
                return;
            }
            if (HeroClass != null)
            {
                switch (HeroClass.id)
                {
                    case 0: basicWindup = 0.09f; basicActive = 0.14f; heavyWindup = 0.16f; heavyActive = 0.18f; skillWindup = 0.14f; return; // Knight
                    case 1: basicWindup = 0.13f; basicActive = 0.16f; heavyWindup = 0.20f; heavyActive = 0.20f; skillWindup = 0.16f; return; // Guardian
                    case 2: basicWindup = 0.15f; basicActive = 0.18f; heavyWindup = 0.22f; heavyActive = 0.22f; skillWindup = 0.18f; return; // Berserker
                    case 3: basicWindup = 0.05f; basicActive = 0.11f; heavyWindup = 0.11f; heavyActive = 0.14f; skillWindup = 0.10f; return; // Assassin
                    case 4: basicWindup = 0.12f; basicActive = 0.10f; heavyWindup = 0.20f; heavyActive = 0.12f; skillWindup = 0.16f; return; // Ranger
                    case 5: basicWindup = 0.13f; basicActive = 0.10f; heavyWindup = 0.20f; heavyActive = 0.12f; skillWindup = 0.16f; return; // Mage
                    case 6: basicWindup = 0.12f; basicActive = 0.12f; heavyWindup = 0.18f; heavyActive = 0.15f; skillWindup = 0.16f; return; // Warlock
                    case 7: basicWindup = 0.05f; basicActive = 0.12f; heavyWindup = 0.12f; heavyActive = 0.15f; skillWindup = 0.11f; return; // Monk
                    case 8: basicWindup = 0.12f; basicActive = 0.12f; heavyWindup = 0.18f; heavyActive = 0.14f; skillWindup = 0.16f; return; // Druid
                    case 9: basicWindup = 0.11f; basicActive = 0.14f; heavyWindup = 0.18f; heavyActive = 0.16f; skillWindup = 0.15f; return; // Cleric
                }
            }
            basicWindup = 0.07f; basicActive = 0.12f; heavyWindup = 0.15f; heavyActive = 0.17f; skillWindup = 0.12f;
        }

        private IEnumerator DelayedRangedBasicShot(float windup, int step, bool isFinisher, Vector3 aimDir, float rawAtk, Color accent, float poiseDmg, float kbForce, float bonusCrit)
        {
            if (WeaponRig != null) WeaponRig.TriggerBowDraw(windup);
            if (windup > 0.01f) yield return new WaitForSeconds(windup);
            if (this == null || IsDead || IsDowned || IsCrowdControlled()) yield break;

            if (HeroClass != null)
            {
                AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.PlayComboOrHeavy(
                    HeroClass.id, step, false, transform.position, transform.rotation, accent, IsLocalPlayer);
            }
            PulseWeaponTrails(0.20f, accent);
            Vector3 muzzle = GetWeaponProjectileOrigin(aimDir);

            if (isFinisher)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 shotDir = Quaternion.Euler(0f, i * 11f, 0f) * aimDir;
                    SkillProjectile.Spawn(this, muzzle + shotDir * 0.12f, shotDir,
                        24f, AttackRange + 4.5f, rawAtk * (i == 0 ? 1.0f : 0.58f), i == 0, StatusType.None, 0f, 0f,
                        i == 0 ? 1.6f : 0f, accent, poiseDmg * 0.6f, kbForce * 0.7f, bonusCrit);
                }
            }
            else
            {
                SkillProjectile.Spawn(this, muzzle, aimDir,
                    21f + step * 2f, AttackRange + 4f, rawAtk, false, StatusType.None, 0f, 0f, 0f, accent, poiseDmg, kbForce, 0f);
            }
        }

        public bool TryBasicAttack(Vector3 aimDir, Vector3 aimPoint)
        {
            if (!CanAct() || BasicAttackCd > 0f) return false;
            if (IsBlocking) SetBlocking(false);
            IsSprinting = false;

            int step = (_comboWindowTimer > 0f) ? (ComboStep % 3) : 0;
            bool isFinisher = (step == 2) && (Team == Team.Hero);
            ComboStep = (step + 1) % 3;
            _comboWindowTimer = 1.45f;

            float effAspd = AtkSpeed;
            if (HeroClass != null && HeroClass.id == 2 && BuildIndex == 0)
            {
                // Berserker Blood Frenzy: up to +35% bonus attack speed below 50% HP
                float lowRatio = Mathf.Clamp01((0.50f - Hp / Mathf.Max(1f, MaxHp)) * 2f);
                effAspd *= (1f + lowRatio * 0.35f);
            }
            float baseInterval = 1f / Mathf.Max(0.35f, effAspd);
            BasicAttackCd = isFinisher ? baseInterval * 1.16f : baseInterval * (step == 1 ? 0.92f : 0.96f);

            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.001f) aimDir = transform.forward;
            aimDir.Normalize();
            transform.rotation = Quaternion.LookRotation(aimDir);

            if (_motionPolisher != null) _motionPolisher.TriggerComboAttack(step);
            else if (Anim != null) Anim.SetTrigger(HashAttack);
            _swingAnimTimer = isFinisher ? 0.34f : 0.24f;

            Color accent = HeroClass != null
                ? ClassSpecializationSystem.GetBuildAccentColor(HeroClass.id, BuildIndex, HeroClass.color)
                : (MonsterDef != null ? MonsterDef.projColor : new Color(1f, 0.42f, 0.3f));

            // Monk passive: +4 mana per basic combo strike
            if (HeroClass != null && HeroClass.id == 7) Mana = Mathf.Min(MaxMana, Mana + 4f);

            float[] comboDmgMults = { 1.00f, 1.18f, 1.52f };
            float dmgMult = Team == Team.Hero ? comboDmgMults[step] : 1.0f;
            float rawAtk = EffectiveAttack() * dmgMult;
            float poiseDmg = Team == Team.Hero ? (step == 0 ? 18f : (step == 1 ? 24f : 38f)) : 12f;
            float kbForce = isFinisher ? 5.6f : (step == 1 ? 2.2f : 1.4f);
            float bonusCrit = isFinisher ? 0.12f : 0f;
            GetCombatTiming(out float basicWindup, out float basicActive, out _, out _, out _);
            float windupScaled = Mathf.Clamp(basicWindup / Mathf.Max(0.65f, effAspd), 0.04f, 0.22f);

            if (IsRanged)
            {
                if (HeroClass != null)
                {
                    GameAudio.I.PlayWeaponAttack(HeroClass.id, step, isHeavy: false, isFinisher: isFinisher, IsLocalPlayer ? (isFinisher ? 0.84f : 0.70f) : 0.20f);
                }
                else
                {
                    float pitch = 0.96f + step * 0.07f;
                    GameAudio.I.PlaySfxVaried(isFinisher ? GameSfx.ComboFinisher : GameSfx.Magic, 0.45f, 0.04f, pitch);
                }
                StartCoroutine(DelayedRangedBasicShot(windupScaled, step, isFinisher, aimDir, rawAtk, accent, poiseDmg, kbForce, bonusCrit));
            }
            else
            {
                // Responsive forward micro-lunge on Hero melee combos
                if (Team == Team.Hero)
                {
                    float lungeSpeed = step == 0 ? 4.2f : (step == 1 ? 5.4f : 7.2f);
                    _lungeVel = aimDir * lungeSpeed;
                }

                if (HeroClass != null)
                {
                    GameAudio.I.PlayWeaponAttack(HeroClass.id, step, isHeavy: false, isFinisher: isFinisher, IsLocalPlayer ? (isFinisher ? 0.88f : 0.74f) : 0.22f);
                }
                else
                {
                    float pitch = 0.94f + step * 0.08f;
                    GameAudio.I.PlaySfxVaried(isFinisher ? GameSfx.ComboFinisher : GameSfx.Attack, 0.48f, 0.05f, pitch);
                }

                float reach = AttackRange + (isFinisher ? 0.50f : 0.25f);
                float arc = isFinisher ? 155f : 126f;
                float tilt = step == 0 ? -20f : (step == 1 ? 24f : 0f);
                bool reverseSlash = (step == 1);

                var sweep = _hitboxSweep != null ? _hitboxSweep : WeaponHitboxSweep3D.EnsureOn(this);
                sweep.BeginSweep(
                    windupDelay: windupScaled,
                    activeDuration: isFinisher ? basicActive + 0.04f : basicActive,
                    reachRadius: reach,
                    arcDegrees: arc,
                    onWindupComplete: () =>
                    {
                        if (this == null || IsDead) return;
                        PulseWeaponTrails(isFinisher ? 0.30f : 0.20f, accent);
                        if (HeroClass != null)
                        {
                            AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.PlayComboOrHeavy(
                                HeroClass.id, step, false, transform.position, transform.rotation, accent, IsLocalPlayer);
                        }
                        Color edgeAccent = GetCalligraphicEdgeAccent(HeroClass != null ? HeroClass.id : -1, accent);
                        Color razorCore = Color.Lerp(new Color(0.95f, 0.98f, 1.0f), edgeAccent, 0.14f);
                        int cid = HeroClass != null ? HeroClass.id : -1;
                        float wpnWidth = GetWeaponSlashWidth(cid, isHeavy: false, isFinisher: isFinisher);
                        float wpnArc = GetWeaponSlashArc(cid, arc);
                        float slashScale = IsLocalPlayer ? 1.0f : 0.72f;
                        Vector3 slashOrigin = transform.position + Vector3.up * 1.04f + transform.forward * 0.14f;
                        float slashRadius = Mathf.Clamp(reach * 0.60f, 1.12f, 2.15f) * slashScale;

                        bool isBladed = (cid == 0 || cid == 2 || cid == 3 || cid == 6);
                        if (isFinisher && isBladed && IsLocalPlayer)
                        {
                            // Combo Step 3 Finisher: intersecting Tsubame Gaeshi calligraphic cross-slash!
                            CombatFeelManager.I.SpawnTsubameCrossSlash(
                                slashOrigin,
                                transform.rotation,
                                slashRadius * 1.06f,
                                Mathf.Clamp(wpnArc * 1.12f, 130f, 195f),
                                edgeAccent,
                                0.26f,
                                wpnWidth * slashScale,
                                tripleCross: (cid == 3 || cid == 0));
                        }
                        else
                        {
                            // Step 1 (Kaze) / Step 2 (Mukaikaze): crisp razor-white calligraphic crescent
                            CombatFeelManager.I.SpawnSlashArc(
                                slashOrigin,
                                transform.rotation,
                                slashRadius,
                                Mathf.Clamp(wpnArc * 1.08f, 118f, 185f),
                                tilt,
                                razorCore,
                                edgeAccent,
                                isFinisher ? 0.24f : 0.20f,
                                wpnWidth * slashScale,
                                reverseSlash);
                        }
                    },
                    onHitVictim: (victim, contactPt) =>
                    {
                        DealDamageTo(victim, rawAtk, StatusType.None, 0f, 0f, bonusCrit, poiseDmg, kbForce, contactPt, isFinisher);
                    });
            }
            if (Team == Team.Hero)
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.BasicAttack, -1, aimDir, aimPoint);
            else if (Team == Team.Monster)
                CoopDungeonSync.Instance?.HostBroadcastMonsterAttack(this, aimDir, aimPoint);
            return true;
        }

        /// <summary>
        /// Charged Heavy Attack [RMB / X] (Phase 3 - Section 3.2):
        /// High-impact guard-breaking blow with Stamina cost, overhead/piercing VFX, heavy knockback, and Hit-Stop.
        /// </summary>
        public bool TryHeavyAttack(Vector3 aimDir, Vector3 aimPoint)
        {
            if (!CanAct() || HeavyAttackCd > 0f || BasicAttackCd > 0.25f) return false;
            if (IsLocalPlayer && !ConsumeStamina(20f)) return false;
            if (IsBlocking) SetBlocking(false);

            IsSprinting = false;
            ComboStep = 0;
            _comboWindowTimer = 0f;

            float cdBase = 1.62f / Mathf.Max(0.45f, AtkSpeed);
            HeavyAttackCd = cdBase;
            BasicAttackCd = Mathf.Max(BasicAttackCd, 0.52f);

            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.001f) aimDir = transform.forward;
            aimDir.Normalize();
            transform.rotation = Quaternion.LookRotation(aimDir);

            if (_motionPolisher != null) _motionPolisher.TriggerAction("HeavyAttack");
            else if (Anim != null) Anim.SetTrigger(HashAttack);
            _swingAnimTimer = 0.42f;

            Color accent = HeroClass != null ? HeroClass.color : new Color(1f, 0.55f, 0.2f);
            Color goldCore = Color.Lerp(accent, new Color(1f, 0.92f, 0.48f), 0.65f);
            float rawHeavy = EffectiveAttack() * 2.15f;
            const float heavyPoise = 58f;
            const float heavyKb = 8.4f;
            GetCombatTiming(out _, out _, out float heavyWindup, out float heavyActive, out _);

            if (HeroClass != null)
                GameAudio.I.PlayWeaponAttack(HeroClass.id, 2, isHeavy: true, isFinisher: true, IsLocalPlayer ? 0.92f : 0.26f);
            else
                GameAudio.I.PlaySfxVaried(GameSfx.HeavyAttack, 0.88f, 0.04f, 0.96f);
            if (IsLocalPlayer && OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.PunchFov(-2.4f, 0.26f);

            if (IsRanged)
            {
                if (WeaponRig != null) WeaponRig.TriggerBowDraw(heavyWindup);
                StartCoroutine(DelayedHeavyRangedShot(heavyWindup, aimDir, rawHeavy, accent, heavyPoise, heavyKb));
            }
            else
            {
                _lungeVel = aimDir * 7.2f;
                float reach = AttackRange + 0.65f;
                var sweep = _hitboxSweep != null ? _hitboxSweep : WeaponHitboxSweep3D.EnsureOn(this);
                sweep.BeginSweep(
                    windupDelay: heavyWindup,
                    activeDuration: heavyActive,
                    reachRadius: reach,
                    arcDegrees: 145f,
                    onWindupComplete: () =>
                    {
                        if (this == null || IsDead) return;
                        PulseWeaponTrails(0.38f, goldCore);
                        if (HeroClass != null)
                        {
                            AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.PlayComboOrHeavy(
                                HeroClass.id, 2, true, transform.position, transform.rotation, accent, IsLocalPlayer);
                        }
                        // Calligraphic Hayate / Tsubame heavy blade cleave (razor white core + vivid inked class fringe)
                        int cid = HeroClass != null ? HeroClass.id : -1;
                        Color edgeAccent = GetCalligraphicEdgeAccent(cid, accent);
                        Color razorCore = Color.Lerp(new Color(0.95f, 0.98f, 1.0f), edgeAccent, 0.14f);
                        float hWidth = GetWeaponSlashWidth(cid, isHeavy: true, isFinisher: true);
                        float hArc = GetWeaponSlashArc(cid, 156f);
                        float hScale = IsLocalPlayer ? 1.0f : 0.72f;
                        Vector3 hOrigin = transform.position + Vector3.up * 1.12f + transform.forward * 0.18f;
                        float hRadius = Mathf.Clamp(reach * 0.64f, 1.25f, 2.30f) * hScale;

                        if (IsLocalPlayer && (cid == 0 || cid == 2 || cid == 3 || cid == 6))
                        {
                            CombatFeelManager.I.SpawnTsubameCrossSlash(
                                hOrigin,
                                transform.rotation,
                                hRadius,
                                Mathf.Clamp(hArc * 1.10f, 145f, 200f),
                                edgeAccent,
                                0.30f,
                                hWidth * hScale,
                                tripleCross: (cid == 3 || cid == 2));
                        }
                        else
                        {
                            CombatFeelManager.I.SpawnSlashArc(
                                hOrigin,
                                transform.rotation,
                                hRadius,
                                hArc,
                                72f,
                                razorCore,
                                edgeAccent,
                                0.26f,
                                hWidth * hScale,
                                false);
                        }
                        // Compact ground shock glint ONLY for heavy blunt weapons (Guardian Mace / Cleric Hammer / Berserker Greatsword)
                        if (IsLocalPlayer && (cid == 1 || cid == 2 || cid == 9))
                        {
                            Vector3 smashPt = WeaponRig != null ? WeaponRig.GetImpactWorldPos(transform.position + transform.forward * (reach * 0.44f) + Vector3.up * 0.12f) : (transform.position + transform.forward * (reach * 0.44f) + Vector3.up * 0.12f);
                            CharacterVisualFactory.SpawnBurst(new Vector3(smashPt.x, transform.position.y + 0.12f, smashPt.z), accent, 0.85f, 0.22f);
                        }
                        if (IsLocalPlayer && OrbitCamera3D.Instance != null)
                            OrbitCamera3D.Instance.Shake(0.14f, 0.15f);
                    },
                    onHitVictim: (victim, contactPt) =>
                    {
                        DealDamageTo(victim, rawHeavy, StatusType.None, 0f, 0f, 0.15f, heavyPoise, heavyKb, contactPt, true);
                    });
            }
            if (Team == Team.Hero)
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.HeavyAttack, -1, aimDir, aimPoint);
            return true;
        }

        private IEnumerator DelayedHeavyRangedShot(float delay, Vector3 aimDir, float rawHeavy, Color accent, float poiseDmg, float kb)
        {
            yield return new WaitForSeconds(delay);
            if (IsDead || IsDowned) yield break;
            PulseWeaponTrails(0.32f, accent);
            if (HeroClass != null)
            {
                AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.PlayComboOrHeavy(
                    HeroClass.id, 2, true, transform.position, transform.rotation, accent, IsLocalPlayer);
            }
            Vector3 muzzle = GetWeaponProjectileOrigin(aimDir);
            SkillProjectile.Spawn(this, muzzle, aimDir,
                27f, AttackRange + 6f, rawHeavy * 0.95f, true, StatusType.Slow, 1.8f, 0f, 2.2f, accent, poiseDmg * 0.85f, kb * 0.75f, 0.15f);
        }

        public bool TryUseSkill(int slot, Vector3 aimPoint)
        {
            if (HeroClass == null || slot < 0 || slot >= 4 || !CanAct()) return false;
            SkillDef sk = HeroClass.skills[slot];
            if (SkillCds[slot] > 0f) return false;
            float cost = (HeroClass.id == 5) ? sk.mana * 0.9f : sk.mana; // Mage passive -10% mana
            if (Mana < cost) return false;

            // Enforce strict PvP 3-heal cap on healing skills as well as potions
            bool isHealSkill = sk.kind == SkillKind.HealAll || sk.kind == SkillKind.HealTarget || sk.kind == SkillKind.Revive || sk.status == StatusType.Regen;
            if (IsPvpFighter && isHealSkill)
            {
                if (!TryConsumePvpHealCharge(showWarning: true)) return false;
            }

            if (IsBlocking) SetBlocking(false);
            IsSprinting = false;
            Mana -= cost;
            SkillCds[slot] = SkillMaxCds[slot];

            Vector3 dir = aimPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();
            transform.rotation = Quaternion.LookRotation(dir);

            if (Team == Team.Hero)
                CoopDungeonSync.Instance?.NotifyLocalHeroAction(this, NetHeroActionKind.Skill, slot, dir, aimPoint);

            if (_motionPolisher != null) _motionPolisher.TriggerSkillAction(slot, sk.useCastAnim);
            else if (Anim != null) Anim.SetTrigger(sk.useCastAnim ? HashCast : HashAttack);
            _swingAnimTimer = 0.3f;

            if (sk.selfStatus != StatusType.None)
                ApplyStatus(sk.selfStatus, sk.selfStatusDur, 0f, this);

            int rank = ClassSpecializationSystem.GetSkillRank(this, slot);
            float rankPow = ClassSpecializationSystem.GetSkillPowerMultiplier(rank);
            float areaMult = ClassSpecializationSystem.GetSkillAreaMultiplier(rank);
            // Synchronize Q / 2 / E / R colors cleanly to the character's unified weapon identity color
            Color fxCol = CombatFeelManager.GetUnifiedClassVfxColor(HeroClass.id, sk.color);

            float rawPow = EffectiveAttack() * sk.power * rankPow;
            float effRadius = sk.radius * areaMult;
            float effRange = sk.range * areaMult;

            Vector3 vfxAim = (sk.kind == SkillKind.GroundAoE || sk.kind == SkillKind.Trap)
                ? ClampRange(transform.position, aimPoint, effRange)
                : aimPoint;

            AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.PlayClassSkill(
                HeroClass.id, slot, sk.kind, transform.position, vfxAim, transform.rotation, fxCol, effRadius, IsLocalPlayer);

            PulseWeaponTrails(0.36f, fxCol);
            GameAudio.I.PlayWeaponSkill(HeroClass.id, sk, slot, IsLocalPlayer ? 0.90f : 0.24f);
            if (IsLocalPlayer && sk.ultimate && ScreenCombatFeedbackUI.Instance != null)
                ScreenCombatFeedbackUI.Instance.NotifyCombatSurge(fxCol, 0.36f);

            switch (sk.kind)
            {
                case SkillKind.MeleeArc:
                    int hits = Mathf.Max(1, sk.count);
                    // Monk Windwalker Build: Flurry hits 5 times
                    if (HeroClass.id == 7 && BuildIndex == 0 && slot == 0) hits = 5;
                    StartCoroutine(MultiArcRoutine(hits, rawPow, sk, effRadius, fxCol));
                    break;

                case SkillKind.Projectile:
                    int cnt = Mathf.Max(1, sk.count);
                    bool pierce = sk.pierce || (HeroClass.id == 6 && BuildIndex == 2 && slot == 0);
                    GetCombatTiming(out _, out _, out _, out _, out float projWindup);
                    if (WeaponRig != null) WeaponRig.TriggerBowDraw(projWindup);
                    StartCoroutine(DelayedSkillProjectileVolley(projWindup, cnt, dir, effRange, rawPow, pierce, sk, rankPow, effRadius, fxCol));
                    break;

                case SkillKind.GroundAoE:
                    Vector3 clampedAim = ClampRange(transform.position, aimPoint, effRange);
                    CharacterVisualFactory.SpawnGroundTelegraph(clampedAim, effRadius, sk.ultimate ? 0.65f : 0.35f, fxCol, () =>
                    {
                        if (this == null) return;
                        DealCircleDamage(clampedAim, effRadius, rawPow, sk.status, sk.statusDur, EffectiveAttack() * sk.statusPower * rankPow, fxCol);
                    });
                    break;

                case SkillKind.SelfAoE:
                    DealCircleDamage(transform.position, effRadius, rawPow, sk.status, sk.statusDur, EffectiveAttack() * sk.statusPower * rankPow, fxCol);
                    // Knight Radiant Paladin Judgement heals allies; Druid Nature's Wrath heals allies
                    if ((HeroClass.id == 0 && BuildIndex == 1 && sk.ultimate) || (HeroClass.id == 8 && sk.ultimate))
                        HealAlliesAround(transform.position, 14f, EffectiveAttack() * 1.8f * rankPow);
                    break;

                case SkillKind.Dash:
                    GameAudio.I.PlaySfx(GameSfx.Dodge, 0.9f);
                    StartCoroutine(DashAttackRoutine(dir, effRange, rawPow, effRadius, fxCol));
                    break;

                case SkillKind.HealAll:
                    GameAudio.I.PlaySfx(GameSfx.Heal, 0.85f);
                    HealAlliesAround(transform.position, effRadius, rawPow * (1f + HealBonus), sk.status, sk.statusDur);
                    break;

                case SkillKind.HealTarget:
                    GameAudio.I.PlaySfx(GameSfx.Heal, 0.85f);
                    ActorUnit weakest = FindWeakestAlly(effRange);
                    if (weakest != null)
                    {
                        weakest.ReceiveHeal(rawPow * (1f + HealBonus), this);
                        if (sk.status != StatusType.None) weakest.ApplyStatus(sk.status, sk.statusDur, 0f, this);
                        CharacterVisualFactory.SpawnBurst(weakest.transform.position + Vector3.up, fxCol, 1.1f, 0.30f);
                    }
                    break;

                case SkillKind.ShieldSelf:
                    GameAudio.I.PlaySfx(GameSfx.Shield, 0.8f);
                    AddShield(MaxHp * sk.power * rankPow * (1f + HealBonus));
                    break;

                case SkillKind.ShieldAll:
                    GameAudio.I.PlaySfx(GameSfx.Shield, 0.85f);
                    foreach (var u in AllUnits)
                        if (IsAllyOf(u) && !u.IsDead && !u.IsDowned && Vector3.Distance(transform.position, u.transform.position) <= effRadius)
                            u.AddShield(u.MaxHp * sk.power * rankPow * (1f + HealBonus));
                    break;

                case SkillKind.BuffSelf:
                    GameAudio.I.PlaySfx(GameSfx.Shield, 0.8f);
                    ApplyStatus(sk.status, sk.statusDur, 0f, this);
                    break;

                case SkillKind.BuffAll:
                    GameAudio.I.PlaySfx(GameSfx.Shield, 0.85f);
                    foreach (var u in AllUnits)
                        if (IsAllyOf(u) && !u.IsDead && !u.IsDowned && Vector3.Distance(transform.position, u.transform.position) <= effRadius)
                            u.ApplyStatus(sk.status, sk.statusDur, 0f, this);
                    break;

                case SkillKind.Taunt:
                    GameAudio.I.PlaySfx(GameSfx.BossRoar, 0.7f);
                    if (sk.power > 0.05f) AddShield(MaxHp * sk.power * rankPow);
                    foreach (var u in AllUnits)
                        if (IsEnemyOf(u) && !u.IsDead && Vector3.Distance(transform.position, u.transform.position) <= effRadius)
                            u.ApplyStatus(StatusType.Taunted, sk.statusDur, 0f, this);
                    break;

                case SkillKind.Summon:
                    GameAudio.I.PlaySfx(GameSfx.Magic, 0.85f);
                    var minGo = new GameObject("SoulMinion");
                    minGo.transform.position = transform.position + transform.right * 1.4f;
                    var minUnit = minGo.AddComponent<ActorUnit>();
                    minUnit.InitSummon(this, sk.statusDur + (rank - 1) * 2.5f);
                    var minAi = minGo.AddComponent<HeroPartyAI>();
                    minAi.IsMinion = true;
                    minAi.IsPvpDuelBot = IsPvpFighter;
                    CharacterVisualFactory.SpawnBurst(minGo.transform.position + Vector3.up, fxCol, 1.6f, 0.4f);
                    break;

                case SkillKind.Revive:
                    GameAudio.I.PlaySfx(GameSfx.LevelUp, 0.9f);
                    foreach (var u in AllUnits)
                    {
                        if (IsAllyOf(u) && !u.IsSummon)
                        {
                            if (!IsPvpFighter && (u.IsDowned || u.IsDead)) u.Revive(Mathf.Min(1f, 0.65f + (rank - 1) * 0.08f));
                            else if (!u.IsDead && !u.IsDowned) u.ReceiveHeal(rawPow * (1f + HealBonus), this);
                        }
                    }
                    CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up, fxCol, 4.5f, 0.6f);
                    break;

                case SkillKind.Trap:
                    GameAudio.I.PlaySfx(GameSfx.Trap, 0.75f);
                    Vector3 trapPos = ClampRange(transform.position, aimPoint, effRange);
                    PlacedTrap.Spawn(this, trapPos, effRadius, rawPow, sk.status, sk.statusDur, fxCol);
                    break;

                case SkillKind.Transform:
                    GameAudio.I.PlaySfx(GameSfx.BossRoar, 0.75f);
                    float bearDur = (HeroClass.id == 8 && BuildIndex == 1) ? 18f : sk.statusDur;
                    SetBearForm(!InBearForm, bearDur + (rank - 1) * 1.5f);
                    break;

                case SkillKind.Cleanse:
                    GameAudio.I.PlaySfx(GameSfx.Heal, 0.8f);
                    foreach (var u in AllUnits)
                    {
                        if (IsAllyOf(u) && !u.IsDead && !u.IsDowned && Vector3.Distance(transform.position, u.transform.position) <= effRadius)
                        {
                            u.CleanseDebuffs();
                            u.AddShield(u.MaxHp * sk.power * rankPow * (1f + HealBonus));
                        }
                    }
                    break;
            }

            // Execute Build-Specific Active Skill Augmentations across all 10 Classes!
            ClassSpecializationSystem.ExecuteBuildSkillAugment(this, slot, sk, aimPoint, dir, rawPow);
            return true;
        }

        public void SetBearForm(bool bear, float duration = 12f)
        {
            InBearForm = bear;
            _bearFormTimer = duration;
            if (MainVisual != null) MainVisual.SetActive(!bear);
            if (BearVisual != null) BearVisual.SetActive(bear);
            Anim = (bear && BearVisual != null)
                ? BearVisual.GetComponentInChildren<Animator>()
                : (MainVisual != null ? MainVisual.GetComponentInChildren<Animator>() : null);
            if (Anim != null) Anim.applyRootMotion = false;
            if (_motionPolisher != null) _motionPolisher.Bind(this);

            if (bear)
            {
                float shieldPct = (HeroClass != null && HeroClass.id == 8 && BuildIndex == 1) ? 0.45f : 0.25f;
                AddShield(MaxHp * shieldPct);
            }
            RecalculateStats(false);
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up, new Color(0.3f, 0.9f, 0.45f), 2.2f, 0.4f);
        }

        private IEnumerator MultiArcRoutine(int hits, float rawPow, SkillDef sk, float effRadius = -1f, Color overrideCol = default)
        {
            float rad = effRadius > 0f ? effRadius : sk.radius;
            Color fxCol = overrideCol != default ? overrideCol : sk.color;
            int cid = HeroClass != null ? HeroClass.id : -1;
            float slashScale = IsLocalPlayer ? 1.0f : 0.72f;
            float wpnWidth = GetWeaponSlashWidth(cid, isHeavy: true, isFinisher: true) * slashScale;
            for (int i = 0; i < hits; i++)
            {
                if (IsDead || IsDowned) yield break;
                PulseWeaponTrails(0.22f, fxCol);
                if (sk.arc >= 260f)
                {
                    CombatFeelManager.I.SpawnWhirlwindSlash(
                        transform.position + Vector3.up * 0.45f,
                        transform.rotation,
                        Mathf.Clamp(rad * 0.64f, 1.30f, 2.65f) * slashScale,
                        fxCol);
                }
                else
                {
                    Color edgeAccent = GetCalligraphicEdgeAccent(cid, fxCol);
                    CombatFeelManager.I.SpawnSlashArc(
                        transform.position + Vector3.up * 1.04f + transform.forward * 0.16f,
                        transform.rotation,
                        Mathf.Clamp(rad * 0.64f, 1.20f, 2.40f) * slashScale,
                        Mathf.Clamp(sk.arc * 1.08f, 110f, 195f),
                        (i % 2 == 0) ? -22f : 26f,
                        Color.Lerp(new Color(0.95f, 0.98f, 1.0f), edgeAccent, 0.14f),
                        edgeAccent,
                        0.24f,
                        wpnWidth,
                        i % 2 == 1);
                }
                DealConeDamage(rawPow, rad, sk.arc, sk.status, sk.statusDur, EffectiveAttack() * sk.statusPower, fxCol);
                if (i < hits - 1) yield return new WaitForSeconds(0.11f);
            }
        }

        private IEnumerator DelayedSkillProjectileVolley(float windup, int cnt, Vector3 dir, float effRange, float rawPow, bool pierce, SkillDef sk, float rankPow, float effRadius, Color fxCol)
        {
            if (windup > 0.01f) yield return new WaitForSeconds(windup);
            if (this == null || IsDead || IsDowned) yield break;
            Vector3 muzzle = GetWeaponProjectileOrigin(dir);
            for (int i = 0; i < cnt; i++)
            {
                float ang = cnt == 1 ? 0f : Mathf.Lerp(-22f, 22f, (float)i / (cnt - 1));
                Vector3 shotDir = Quaternion.Euler(0f, ang, 0f) * dir;
                SkillProjectile.Spawn(this, muzzle + shotDir * 0.10f, shotDir,
                    22f, effRange, rawPow, pierce, sk.status, sk.statusDur, EffectiveAttack() * sk.statusPower * rankPow,
                    effRadius > 1.5f && cnt == 1 ? effRadius : 0f, fxCol);
            }
        }

        private IEnumerator DashAttackRoutine(Vector3 dir, float dist, float rawDmg, float hitRadius, Color col)
        {
            IsInvincible = true;
            CombatFeelManager.I.SpawnThrustPierce(
                transform.position + Vector3.up * 1.05f + dir * 0.45f,
                Quaternion.LookRotation(dir),
                col,
                1.12f);
            var hitSet = new HashSet<ActorUnit>();
            float dur = 0.22f, t = 0f;
            float spd = dist / dur;
            int dashGhosts = 0;
            while (t < dur)
            {
                if (_motionPolisher != null && dashGhosts < 3 && t >= dashGhosts * 0.072f)
                {
                    _motionPolisher.SpawnDodgeGhost(Mathf.Lerp(0.76f, 0.94f, dashGhosts / 2f));
                    dashGhosts++;
                }
                if (Controller != null && Controller.enabled) _pendingPlanarMove += dir * (spd * Time.deltaTime);
                for (int i = AllUnits.Count - 1; i >= 0; i--)
                {
                    var u = AllUnits[i];
                    if (u != null && IsEnemyOf(u) && !u.IsDead && !hitSet.Contains(u))
                    {
                        if (Vector3.Distance(transform.position, u.transform.position) <= hitRadius)
                        {
                            hitSet.Add(u);
                            DealDamageTo(u, rawDmg, StatusType.None, 0f, 0f);
                        }
                    }
                }
                t += Time.deltaTime;
                yield return null;
            }
            IsInvincible = false;
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up, col, hitRadius, 0.35f);
        }

        private static Color GetCalligraphicEdgeAccent(int classId, Color fallback)
        {
            return CombatFeelManager.GetUnifiedClassVfxColor(classId, fallback);
        }

        private static float GetWeaponSlashWidth(int classId, bool isHeavy, bool isFinisher)
        {
            switch (classId)
            {
                case 0: return isHeavy ? 0.58f : (isFinisher ? 0.52f : 0.40f); // Knight Longsword: crisp steel ribbon
                case 1: return isHeavy ? 0.62f : (isFinisher ? 0.54f : 0.44f); // Guardian Mace: solid blunt arc
                case 2: return isHeavy ? 0.80f : (isFinisher ? 0.72f : 0.58f); // Berserker Greatsword: bold heavy cleave
                case 3: return isHeavy ? 0.44f : (isFinisher ? 0.40f : 0.30f); // Assassin Dual Daggers: razor thin
                case 6: return isHeavy ? 0.58f : (isFinisher ? 0.50f : 0.40f); // Warlock Dark Sword: sleek shadow crescent
                case 7: return isHeavy ? 0.46f : (isFinisher ? 0.42f : 0.34f); // Monk Gauntlets: tight fist arc
                case 9: return isHeavy ? 0.60f : (isFinisher ? 0.52f : 0.42f); // Cleric Holy Hammer: compact holy swing
                default: return isHeavy ? 0.62f : (isFinisher ? 0.52f : 0.42f);
            }
        }

        private static float GetWeaponSlashArc(int classId, float fallbackArc)
        {
            switch (classId)
            {
                case 3: return Mathf.Min(fallbackArc, 112f); // Assassin Daggers: sharp tight cut
                case 7: return Mathf.Min(fallbackArc, 98f);  // Monk Fists: focused strike arc
                case 1:
                case 9: return Mathf.Min(fallbackArc, 118f); // Mace / Warhammer: compact smash arc
                case 2: return Mathf.Min(fallbackArc, 162f); // Greatsword: wide cleave
                default: return Mathf.Min(fallbackArc, 134f); // Longsword / Dark Sword
            }
        }

        public void DealConeDamage(float rawDamage, float radius, float arcDeg, StatusType status, float statusDur, float statusPow, Color fxCol)
        {
            // Clean weapon melee cone: swing arc is already rendered by MultiArcRoutine (no blinding orb burst!)
            float cosHalf = Mathf.Cos(arcDeg * 0.5f * Mathf.Deg2Rad);
            for (int i = AllUnits.Count - 1; i >= 0; i--)
            {
                var u = AllUnits[i];
                if (u == null || !IsEnemyOf(u) || u.IsDead || u.IsDowned) continue;
                Vector3 to = u.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d <= radius + (u.Controller != null ? u.Controller.radius : 0.4f))
                {
                    if (d < 0.6f || Vector3.Dot(transform.forward, to.normalized) >= cosHalf)
                    {
                        DealDamageTo(u, rawDamage, status, statusDur, statusPow, 0f, 26f, 3.2f, u.transform.position + Vector3.up * 1.05f, false);
                    }
                }
            }
        }

        public void DealCircleDamage(Vector3 center, float radius, float rawDamage, StatusType status, float statusDur, float statusPow, Color fxCol)
        {
            CharacterVisualFactory.SpawnBurst(center + Vector3.up * 0.35f, fxCol, Mathf.Clamp(radius * 0.52f, 0.9f, 2.2f), 0.30f);
            for (int i = AllUnits.Count - 1; i >= 0; i--)
            {
                var u = AllUnits[i];
                if (u == null || !IsEnemyOf(u) || u.IsDead || u.IsDowned) continue;
                Vector3 a = center; a.y = 0f;
                Vector3 b = u.transform.position; b.y = 0f;
                float rExtra = u.Controller != null ? u.Controller.radius : 0.4f;
                if (Vector3.Distance(a, b) <= radius + rExtra)
                {
                    DealDamageTo(u, rawDamage, status, statusDur, statusPow, 0f, 30f, 3.6f, u.transform.position + Vector3.up * 1.05f, false);
                }
            }
        }

        public void DealDamageTo(
            ActorUnit target,
            float rawDamage,
            StatusType status,
            float statusDur,
            float statusPow,
            float bonusCrit = 0f,
            float poiseDmg = 20f,
            float knockbackForce = 2.0f,
            Vector3 contactPoint = default,
            bool isHeavyOrFinisher = false)
        {
            if (target == null || target.IsDead || target.IsDowned) return;
            if (target.IsInvincible)
            {
                CharacterVisualFactory.SpawnFloatingText(target.transform.position + Vector3.up * 1.8f, "NÉ!", new Color(0.6f, 0.9f, 1f), 0.9f);
                return;
            }

            // Positional Backstab Detection: striking from behind target (+20% damage + +10% crit)
            Vector3 attackVector = target.transform.position - transform.position;
            attackVector.y = 0f;
            bool backstab = false;
            if (Team == Team.Hero && attackVector.sqrMagnitude > 0.04f)
            {
                float backDot = Vector3.Dot(target.transform.forward, attackVector.normalized);
                if (backDot > 0.42f) backstab = true;
            }

            // Ranger passive "Mắt Ưng": +10% Crit (+20% on Deadeye Sniper) vs targets >= 8m away
            float rangerRangeCrit = 0f;
            if (HeroClass != null && HeroClass.id == 4 && attackVector.sqrMagnitude >= 64f)
                rangerRangeCrit = (BuildIndex == 0) ? 0.20f : 0.10f;

            float effectiveCrit = Mathf.Clamp01(CritChance + bonusCrit + rangerRangeCrit + (backstab ? 0.10f : 0f));
            bool crit = UnityEngine.Random.value < effectiveCrit;

            // Organic +/-5% RPG damage roll + Stagger/Stun punish multiplier
            float variance = UnityEngine.Random.Range(0.95f, 1.05f);
            float dmg = rawDamage * variance * (crit ? CritDamage : 1f);
            if (backstab) dmg *= 1.20f;
            if (target.IsStaggered) dmg *= 1.25f;
            else if (target.HasStatus(StatusType.Stun)) dmg *= 1.15f;

            // Assassin passive: +50% execute damage on targets below 30% HP
            if (HeroClass != null && HeroClass.id == 3 && target.Hp / Mathf.Max(1f, target.MaxHp) < 0.30f)
                dmg *= 1.50f;

            Vector3 hitPt = contactPoint != default
                ? contactPoint
                : (target.transform.position + Vector3.up * (target.Controller != null ? target.Controller.height * 0.56f : 1.05f));
            Vector3 pushDir = attackVector.sqrMagnitude > 0.01f ? attackVector.normalized : transform.forward;

            // Active Guard / Perfect Parry Resolution (blocks frontal & side attacks; backstabs bypass guard)
            bool guardActive = target.IsBlocking && !backstab;
            bool perfectParry = guardActive && target.IsPerfectParryWindow;
            bool brokeGuard = false;
            bool blockPreventedStatus = false;

            if (perfectParry)
            {
                dmg *= 0.08f; // 92% damage reduction on Perfect Parry!
                crit = false;
                blockPreventedStatus = true;
                target.Stamina = Mathf.Min(target.MaxStamina, target.Stamina + 18f);
                target.Poise = target.MaxPoise;

                Color parryGold = new Color(1.0f, 0.88f, 0.34f);
                CombatFeelManager.I.SpawnShieldAegisBlock(hitPt, Quaternion.LookRotation(-pushDir), parryGold, 1.35f);
                GameAudio.I.PlaySfxVaried(GameSfx.Shield, 0.92f, 0.04f, 1.38f);
                CharacterVisualFactory.SpawnFloatingText(target.transform.position + Vector3.up * 2.35f, "PHẢN ĐÒN HOÀN HẢO!", parryGold, 1.02f);

                // Counter-stagger melee attacker!
                if (attackVector.magnitude <= 4.8f && !IsDead && !IsCcImmune)
                {
                    ApplyKnockback(-pushDir, 5.2f);
                    ApplyPoiseDamage(45f, target);
                    ApplyStatus(StatusType.Stun, 1.05f, 0f, target);
                }
                if (target.IsLocalPlayer || IsLocalPlayer)
                {
                    CombatFeelManager.I.TriggerHitStop(0.055f, 0.04f);
                    if (OrbitCamera3D.Instance != null) OrbitCamera3D.Instance.Shake(0.20f, 0.16f);
                }
            }
            else if (guardActive)
            {
                float blockedPortion = dmg * 0.65f;
                dmg *= 0.35f; // 65% damage reduction while holding Guard
                crit = false;
                blockPreventedStatus = true;

                float staCost = Mathf.Clamp((blockedPortion / Mathf.Max(1f, target.MaxHp)) * 95f, 10f, 28f)
                    * (isHeavyOrFinisher ? 1.45f : 1.0f);
                target.DrainStaminaContinuous(staCost);

                Color guardCol = new Color(0.45f, 0.86f, 1.0f);
                CombatFeelManager.I.SpawnShieldAegisBlock(hitPt, Quaternion.LookRotation(-pushDir), guardCol, 1.05f);
                GameAudio.I.PlaySfxVaried(GameSfx.Shield, 0.78f, 0.06f, 0.96f);

                if (knockbackForce > 0.05f)
                    target.ApplyKnockback(pushDir, knockbackForce * 0.25f);

                if (target.Stamina <= 0.5f)
                {
                    brokeGuard = true;
                    blockPreventedStatus = false;
                    target.TriggerGuardBreak(this, hitPt);
                }
                else
                {
                    CharacterVisualFactory.SpawnFloatingText(target.transform.position + Vector3.up * 2.25f, "ĐỠ ĐÒN!", guardCol, 0.84f);
                }
            }
            else
            {
                // Apply Knockback & Poise/Stagger Break
                if (knockbackForce > 0.05f)
                    target.ApplyKnockback(pushDir, knockbackForce * (crit ? 1.25f : 1.0f));

                if (poiseDmg > 0f)
                    brokeGuard = target.ApplyPoiseDamage(poiseDmg * (crit ? 1.25f : 1.0f), this);
            }

            bool hadShield = target.Shield > 0.5f;
            bool emphatic = !guardActive && (isHeavyOrFinisher || backstab || brokeGuard || target.IsStaggered);
            target.ReceiveHit(dmg, crit, this, emphatic, hitPt, alreadyGuardProcessed: true);

            // 3D Razor X-Cross Hit Cut + Directional Flying Sparks + Poise Shatter & Hit-Stop Juice
            Color sparkCol = HeroClass != null
                ? CombatFeelManager.GetUnifiedClassVfxColor(HeroClass.id, HeroClass.color)
                : new Color(1f, 0.55f, 0.3f);
            bool stillShielded = hadShield && target.Shield > 0.5f;
            CombatFeelManager.I.SpawnHitImpact(hitPt, pushDir, sparkCol, crit || isHeavyOrFinisher || brokeGuard, target, stillShielded);
            AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.PlayHitVfx(
                HeroClass != null ? HeroClass.id : -1, crit || isHeavyOrFinisher, hitPt, Quaternion.LookRotation(pushDir), IsLocalPlayer);
            if (brokeGuard)
                CombatFeelManager.I.SpawnPoiseShatter(hitPt, new Color(1f, 0.82f, 0.28f));

            if (IsLocalPlayer)
            {
                CombatFeelManager.I.RecordPlayerHit(crit, isHeavyOrFinisher, brokeGuard);
                if (ScreenCombatFeedbackUI.Instance != null)
                    ScreenCombatFeedbackUI.Instance.NotifyEnemyStruck(target);

                if (!brokeGuard && (crit || isHeavyOrFinisher))
                {
                    CombatFeelManager.I.TriggerHitStop(isHeavyOrFinisher ? 0.048f : 0.032f, 0.06f);
                    if (OrbitCamera3D.Instance != null)
                        OrbitCamera3D.Instance.Shake(isHeavyOrFinisher ? 0.22f : 0.14f, 0.16f);
                }
                if (backstab && HeroClass != null && HeroClass.id == 3)
                {
                    CharacterVisualFactory.SpawnFloatingText(target.transform.position + Vector3.up * 2.15f, "ĐÁNH LÉN!", new Color(0.85f, 0.45f, 1f), 0.85f);
                    AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                        AbyssalDungeon.VFX.VFXType.Wpn_Asn_BackstabImpact,
                        hitPt,
                        Quaternion.LookRotation(pushDir),
                        0.52f,
                        null,
                        null,
                        1.05f);
                }
            }

            if (status != StatusType.None && !target.IsDead && !blockPreventedStatus)
            {
                float sp = statusPow;
                // Mage Fire build: stronger Burn
                if (HeroClass != null && HeroClass.id == 5 && BuildIndex == 0 && status == StatusType.Burn) sp *= 1.5f;
                target.ApplyStatus(status, statusDur, sp, this);
                if (status == StatusType.Poison && HeroClass != null && HeroClass.id == 3)
                {
                    AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                        AbyssalDungeon.VFX.VFXType.Wpn_Asn_PoisonImpact,
                        target.transform.position + Vector3.up * 0.1f,
                        Quaternion.LookRotation(pushDir),
                        0.60f,
                        null,
                        null,
                        1.0f);
                }
            }
        }

        public void ReceiveHit(float incomingRaw, bool crit, ActorUnit attacker, bool emphaticPopup = false, Vector3 hitPoint = default, bool alreadyGuardProcessed = false)
        {
            if (IsDead || IsDowned || IsInvincible) return;

            if (!alreadyGuardProcessed && IsBlocking)
            {
                Vector3 hitPtG = hitPoint != default ? hitPoint : (transform.position + Vector3.up * 1.1f);
                if (IsPerfectParryWindow)
                {
                    incomingRaw *= 0.08f;
                    crit = false;
                    Stamina = Mathf.Min(MaxStamina, Stamina + 18f);
                    CombatFeelManager.I.SpawnShieldAegisBlock(hitPtG, transform.rotation, new Color(1f, 0.88f, 0.34f), 1.3f);
                    GameAudio.I.PlaySfxVaried(GameSfx.Shield, 0.90f, 0.04f, 1.38f);
                    CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.35f, "PHẢN ĐÒN HOÀN HẢO!", new Color(1f, 0.88f, 0.34f), 1.0f);
                }
                else
                {
                    float blockedPortion = incomingRaw * 0.65f;
                    incomingRaw *= 0.35f;
                    crit = false;
                    float staCost = Mathf.Clamp((blockedPortion / Mathf.Max(1f, MaxHp)) * 90f, 10f, 26f);
                    DrainStaminaContinuous(staCost);
                    CombatFeelManager.I.SpawnShieldAegisBlock(hitPtG, transform.rotation, new Color(0.45f, 0.86f, 1f), 1.0f);
                    GameAudio.I.PlaySfxVaried(GameSfx.Shield, 0.76f, 0.06f, 0.96f);
                    if (Stamina <= 0.5f) TriggerGuardBreak(attacker, hitPtG);
                    else CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.25f, "ĐỠ ĐÒN!", new Color(0.45f, 0.86f, 1f), 0.84f);
                }
            }

            // Defense mitigation formula (smooth armor curve: 100 / (100 + DEF))
            float def = EffectiveDefense();
            float mult = 100f / (100f + Mathf.Max(0f, def));
            float mitigated = Mathf.Max(1f, incomingRaw * mult);

            // Curse increases damage taken by 25%
            if (HasStatus(StatusType.Curse)) mitigated *= 1.25f;

            // Knight passive -10% damage taken
            if (HeroClass != null && HeroClass.id == 0) mitigated *= 0.90f;

            // Guardian aura: nearby allies take 8% less damage
            if (Team == Team.Hero)
            {
                foreach (var u in AllUnits)
                {
                    if (IsAllyOf(u) && !u.IsDead && !u.IsDowned && u.HeroClass != null && u.HeroClass.id == 1)
                    {
                        if (Vector3.Distance(transform.position, u.transform.position) <= 10f) { mitigated *= 0.92f; break; }
                    }
                }
            }

            float postMitigation = Mathf.Max(1f, Mathf.Round(mitigated));
            float finalDmg = postMitigation;
            float absorbed = 0f;
            bool brokeShield = false;

            // Absorb with Shield first + track exact absorbed amount so damage popups NEVER display "0"
            if (Shield > 0.5f)
            {
                absorbed = Mathf.Round(Mathf.Min(Shield, postMitigation));
                Shield = Mathf.Max(0f, Shield - absorbed);
                finalDmg = Mathf.Max(0f, Mathf.Round(postMitigation - absorbed));
                brokeShield = Shield <= 0.5f;

                Vector3 toAttacker = attacker != null ? (attacker.transform.position - transform.position) : transform.forward;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude < 0.001f) toAttacker = transform.forward;
                toAttacker.Normalize();
                Color shieldCol = HeroClass != null ? HeroClass.color : new Color(0.95f, 0.82f, 0.36f);
                CombatFeelManager.I.SpawnShieldAegisBlock(
                    transform.position + Vector3.up * 1.1f + toAttacker * 0.55f,
                    Quaternion.LookRotation(toAttacker),
                    shieldCol,
                    0.95f);
            }

            float effectiveTotalDmg = absorbed + finalDmg;

            // On Clients, Host owns authoritative Monster, remote Hero, and ALL PvP Fighter HP/deaths;
            // Clients still display crisp hit popups/flashes/SFX locally without HP desync/rubberbanding.
            bool clientVisualOnly = CoopDungeonSync.IsClient && (Team == Team.Monster || !IsLocalPlayer || IsPvpFighter);
            if (!clientVisualOnly && finalDmg > 0f)
            {
                Hp = Mathf.Max(0f, Hp - finalDmg);
                if (IsPvpFighter && CoopDungeonSync.IsHost)
                    CoopDungeonSync.Instance?.RequestImmediateSnapshot();
            }

            // Lifesteal for attacker
            if (attacker != null && !attacker.IsDead && !attacker.IsDowned)
            {
                float ls = attacker.Lifesteal + (attacker.HasStatus(StatusType.Rage) ? 0.15f : 0f);
                if (ls > 0.001f && finalDmg > 0f)
                    attacker.ReceiveHeal(finalDmg * ls, attacker, false);

                // Guardian "Thorns Templar" Build (Build 1): reflect 35% melee damage back to attacker!
                if (HeroClass != null && HeroClass.id == 1 && BuildIndex == 1 && IsEnemyOf(attacker))
                {
                    if (Vector3.Distance(transform.position, attacker.transform.position) <= 4.4f)
                    {
                        float thorns = Mathf.Max(4f, Mathf.Round(effectiveTotalDmg * 0.35f));
                        attacker.ReceiveTrueDot(thorns, this, new Color(1f, 0.56f, 0.18f));
                    }
                }
            }

            // Record Director stats (include shield damage so DPS accuracy stays true)
            if (AbyssDirectorAI.Instance != null)
            {
                if (Team == Team.Monster && attacker != null && attacker.Team == Team.Hero)
                    AbyssDirectorAI.Instance.RecordDamageDealt(effectiveTotalDmg);
                else if (Team == Team.Hero && !IsSummon)
                    AbyssDirectorAI.Instance.RecordDamageTaken(effectiveTotalDmg);
            }

            // Accurate, crisp, outlined floating damage display anchored to target height
            float unitTopY = transform.position.y + (Controller != null ? Controller.height * 0.88f : 1.72f);
            if (IsBoss) unitTopY += 0.35f;
            float popY = hitPoint != default ? Mathf.Max(hitPoint.y + 0.45f, unitTopY - 0.15f) : unitTopY;
            Vector3 popAnchor = new Vector3(transform.position.x, popY, transform.position.z);

            bool fromLocal = (attacker != null && attacker.IsLocalPlayer) || IsLocalPlayer;

            if (finalDmg <= 0.5f && absorbed > 0.5f)
            {
                // Fully absorbed by Shield: display real absorbed value instead of misleading "0"
                string shieldTxt = $"{absorbed:N0} Khiên";
                Color shPopCol = new Color(0.68f, 0.90f, 1.00f);
                CharacterVisualFactory.SpawnFloatingText(popAnchor, shieldTxt, shPopCol, fromLocal ? 0.78f : 0.62f);
            }
            else if (finalDmg >= 0.5f)
            {
                bool treatAsIncomingFriendly = Team == Team.Hero && (!IsPvpFighter || IsLocalPlayer);
                string numStr = treatAsIncomingFriendly
                    ? $"-{finalDmg:N0}"
                    : ((crit || emphaticPopup) ? $"{finalDmg:N0}!" : $"{finalDmg:N0}");

                Color popCol;
                float popScale;
                if (treatAsIncomingFriendly)
                {
                    popCol = new Color(1.00f, 0.32f, 0.32f);
                    popScale = IsLocalPlayer ? (crit ? 0.96f : 0.82f) : 0.64f;
                }
                else if (crit)
                {
                    popCol = new Color(1.00f, 0.85f, 0.22f); // Molten Antique Gold for Crits
                    popScale = fromLocal ? 1.08f : 0.72f;
                }
                else if (emphaticPopup)
                {
                    popCol = new Color(1.00f, 0.64f, 0.26f); // Ember Orange for Heavy / Backstab / Stagger-Punish
                    popScale = fromLocal ? 0.94f : 0.68f;
                }
                else
                {
                    popCol = fromLocal ? new Color(0.99f, 0.96f, 0.88f) : new Color(0.84f, 0.80f, 0.73f);
                    popScale = fromLocal ? 0.82f : 0.62f;
                }

                CharacterVisualFactory.SpawnFloatingText(popAnchor, numStr, popCol, popScale);
            }

            if (brokeShield && absorbed > 0.5f)
            {
                CharacterVisualFactory.SpawnFloatingText(popAnchor + Vector3.up * 0.38f, "VỠ KHIÊN!", new Color(0.76f, 0.94f, 1.0f), 0.80f);
            }

            GameAudio.I.PlaySfxVaried(crit ? GameSfx.CritHit : GameSfx.Hit, 0.46f, 0.07f);

            bool heavyHit = crit || emphaticPopup || finalDmg >= MaxHp * 0.12f;
            if (_motionPolisher != null) _motionPolisher.NotifyTakeDamage(attacker, heavyHit);
            if (IsLocalPlayer)
            {
                if (OrbitCamera3D.Instance != null)
                    OrbitCamera3D.Instance.Shake(heavyHit ? 0.26f : 0.14f, heavyHit ? 0.22f : 0.14f);
                if (ScreenCombatFeedbackUI.Instance != null)
                    ScreenCombatFeedbackUI.Instance.NotifyPlayerDamaged(finalDmg / Mathf.Max(1f, MaxHp));
            }

            if (Team == Team.Monster)
            {
                var proc = GetComponentInChildren<EnemyProceduralAnimator>();
                if (proc != null) proc.TriggerHitReaction();
            }

            OnDamaged?.Invoke(this, attacker, effectiveTotalDmg, crit);

            if (!clientVisualOnly && Hp <= 0f)
            {
                HandleZeroHp();
            }
        }

        private void ReceiveTrueDot(float amount, ActorUnit source, Color col)
        {
            if (IsDead || IsDowned) return;
            float dmg = Mathf.Round(amount);
            if (dmg < 1f) return;
            bool clientVisualOnly = CoopDungeonSync.IsClient && (Team == Team.Monster || !IsLocalPlayer || IsPvpFighter);
            if (!clientVisualOnly)
            {
                Hp = Mathf.Max(0f, Hp - dmg);
                if (IsPvpFighter && CoopDungeonSync.IsHost)
                    CoopDungeonSync.Instance?.RequestImmediateSnapshot();
            }
            if (AbyssDirectorAI.Instance != null && Team == Team.Monster)
                AbyssDirectorAI.Instance.RecordDamageDealt(dmg);
            float dotY = Controller != null ? Controller.height * 0.82f : 1.65f;
            CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * dotY, $"{dmg:N0}", col, 0.66f);
            if (!clientVisualOnly && Hp <= 0f) HandleZeroHp();
        }

        public void ReceiveHeal(float amount, ActorUnit healer, bool popup = true)
        {
            if (IsDead || IsDowned || amount <= 0.5f) return;
            bool clientVisualOnly = CoopDungeonSync.IsClient && IsPvpFighter;
            float before = Hp;
            float actual = clientVisualOnly ? Mathf.Min(amount, Mathf.Max(0f, MaxHp - Hp)) : 0f;
            if (!clientVisualOnly)
            {
                Hp = Mathf.Min(MaxHp, Hp + amount);
                actual = Hp - before;
                if (IsPvpFighter && CoopDungeonSync.IsHost && actual > 0.5f)
                    CoopDungeonSync.Instance?.RequestImmediateSnapshot();
            }
            if (actual > 0.5f)
            {
                if (AbyssDirectorAI.Instance != null && Team == Team.Hero && !IsSummon)
                    AbyssDirectorAI.Instance.RecordHealing(actual);
                if (popup)
                    CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 1.9f, $"+{actual:0}", new Color(0.35f, 1f, 0.5f), 0.95f);
            }
        }

        public void AddShield(float amount)
        {
            if (IsDead || IsDowned || amount <= 0f) return;
            Shield = Mathf.Min(MaxHp * 0.8f, Shield + amount);
            CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.0f, $"+Khiên {amount:0}", new Color(0.55f, 0.85f, 1f), 0.85f);
        }

        public void Revive(float hpPercent)
        {
            IsDowned = false;
            IsDead = false;
            ReviveProgress = 0f;
            Hp = Mathf.Max(50f, MaxHp * hpPercent);
            Mana = Mathf.Max(Mana, MaxMana * 0.4f);
            Stamina = MaxStamina;
            if (_motionPolisher != null) _motionPolisher.SetDeadBool(false);
            else if (Anim != null) Anim.SetBool(HashDead, false);
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(true);
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up, new Color(1f, 0.92f, 0.5f), 2.2f, 0.5f);
            CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.2f, "HỒI SINH!", new Color(1f, 0.92f, 0.4f), 1.2f);
        }

        private void HandleZeroHp()
        {
            if (Team == Team.Hero && !IsSummon && !IsPvpFighter)
            {
                if (AbyssDirectorAI.Instance != null) AbyssDirectorAI.Instance.RecordPlayerDeath();
                // Check if any non-summon hero ally is still standing
                bool anyStanding = false;
                foreach (var u in AllUnits)
                    if (u != this && IsAllyOf(u) && !u.IsSummon && !u.IsDead && !u.IsDowned)
                        anyStanding = true;

                if (anyStanding)
                {
                    IsDowned = true;
                    IsSprinting = false;
                    ReviveProgress = 0f;
                    if (_motionPolisher != null) _motionPolisher.SetDeadBool(true);
                    else if (Anim != null) Anim.SetBool(HashDead, true);
                    CharacterVisualFactory.SpawnFloatingText(transform.position + Vector3.up * 2.2f, "GỤC NGÃ!", new Color(1f, 0.3f, 0.3f), 1.15f);
                    return;
                }
            }
            ForceKill();
        }

        public void ForceNetworkDeath()
        {
            if (IsDead) return;
            if (IsBlocking) SetBlocking(false, fromNetwork: true);
            IsDead = true;
            IsDowned = false;
            IsSprinting = false;
            Hp = 0f;
            if (Controller != null) Controller.enabled = false;
            if (_motionPolisher != null) _motionPolisher.SetDeadBool(true);
            else if (Anim != null) Anim.SetBool(HashDead, true);
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);
            if (Team == Team.Monster || IsSummon)
            {
                var proc = GetComponentInChildren<EnemyProceduralAnimator>();
                if (proc != null) proc.TriggerDeathCollapse();
                Destroy(gameObject, Anim != null ? 1.8f : 1.05f);
            }
        }

        public void ForceKill()
        {
            if (IsDead) return;
            if (IsBlocking) SetBlocking(false, fromNetwork: true);
            IsDead = true;
            IsDowned = false;
            IsSprinting = false;
            Hp = 0f;
            if (Controller != null) Controller.enabled = false;
            if (_motionPolisher != null) _motionPolisher.SetDeadBool(true);
            else if (Anim != null) Anim.SetBool(HashDead, true);
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);

            // Assassin "Venom Alchemist" Build (Build 2): poisoned enemies explode in a toxic miasma cloud on death!
            if (Team == Team.Monster)
            {
                for (int i = 0; i < Statuses.Count; i++)
                {
                    var st = Statuses[i];
                    if (st.type == StatusType.Poison && st.source != null && !st.source.IsDead
                        && st.source.HeroClass != null && st.source.HeroClass.id == 3 && st.source.BuildIndex == 2)
                    {
                        ActorUnit alch = st.source;
                        alch.DealCircleDamage(transform.position, 4.0f, alch.EffectiveAttack() * 1.15f,
                            StatusType.Poison, 5f, alch.EffectiveAttack() * 0.35f, new Color(0.28f, 0.96f, 0.38f));
                        break;
                    }
                }
            }

            OnKilled?.Invoke(this);

            if (Team == Team.Monster || IsSummon)
            {
                var proc = GetComponentInChildren<EnemyProceduralAnimator>();
                if (proc != null) proc.TriggerDeathCollapse();
                Destroy(gameObject, Anim != null ? 1.8f : 1.05f);
            }
        }

        private void HealAlliesAround(Vector3 center, float radius, float amount, StatusType bonusStatus = StatusType.None, float dur = 0f)
        {
            foreach (var u in AllUnits)
            {
                if (IsAllyOf(u) && !u.IsDead && !u.IsDowned && Vector3.Distance(center, u.transform.position) <= radius)
                {
                    u.ReceiveHeal(amount, this);
                    if (bonusStatus != StatusType.None) u.ApplyStatus(bonusStatus, dur, 0f, this);
                }
            }
        }

        public ActorUnit FindWeakestAlly(float maxRange)
        {
            ActorUnit best = this;
            float bestPct = Hp / Mathf.Max(1f, MaxHp);
            foreach (var u in AllUnits)
            {
                if (IsAllyOf(u) && !u.IsDead && !u.IsDowned && !u.IsSummon && Vector3.Distance(transform.position, u.transform.position) <= maxRange)
                {
                    float pct = u.Hp / Mathf.Max(1f, u.MaxHp);
                    if (pct < bestPct) { bestPct = pct; best = u; }
                }
            }
            return best;
        }

        private static Vector3 ClampRange(Vector3 origin, Vector3 target, float maxRange)
        {
            Vector3 d = target - origin;
            d.y = 0f;
            if (d.magnitude > maxRange) d = d.normalized * maxRange;
            return new Vector3(origin.x + d.x, 0f, origin.z + d.z);
        }
    }

    public class SkillProjectile : MonoBehaviour
    {
        private ActorUnit _owner;
        private Team _team;
        private int _faction;
        private Vector3 _dir;
        private float _speed, _maxDist, _traveled, _rawDmg, _aoeRadius, _statusDur, _statusPow;
        private float _poiseDmg, _kbForce, _bonusCrit;
        private bool _pierce;
        private bool _isArrow;
        private ActorUnit _homingTarget;
        private StatusType _status;
        private Color _color;
        private TrailRenderer _trail;
        private Material _trailMat;
        private readonly HashSet<ActorUnit> _hit = new HashSet<ActorUnit>();

        public static void Spawn(ActorUnit owner, Vector3 startPos, Vector3 dir, float speed, float range, float rawDmg,
            bool pierce, StatusType status, float statusDur, float statusPow, float aoeRadius, Color color,
            float poiseDmg = 20f, float kbForce = 2.0f, float bonusCrit = 0f)
        {
            var go = new GameObject("SkillProjectile");
            go.transform.position = startPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();
            go.transform.rotation = Quaternion.LookRotation(dir);

            bool isArrow = owner != null && (
                (owner.HeroClass != null && owner.HeroClass.id == 4) ||
                (owner.MonsterDef != null && owner.MonsterDef.weapon == WeaponKind.Bow));
            bool empowered = pierce || aoeRadius > 1.2f || bonusCrit > 0.05f;

            // Subtle cast glint ONLY on local player / empowered magic bolts (never muzzle explosions on arrows!)
            bool isLocal = owner != null && owner.IsLocalPlayer;
            if (!isArrow && (isLocal || empowered))
            {
                AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                    AbyssalDungeon.VFX.VFXType.Wpn_MuzzleCastBurst,
                    startPos,
                    go.transform.rotation,
                    0.22f,
                    color,
                    null,
                    empowered ? 0.56f : 0.42f);
            }

            int ownerCid = (owner != null && owner.HeroClass != null) ? owner.HeroClass.id : -1;
            Color projCol = ownerCid >= 0 ? CombatFeelManager.GetUnifiedClassVfxColor(ownerCid, color) : color;
            TrailRenderer tr = AbyssalDungeon.VFX.WeaponVfxFactory.BuildProjectile3DVisual(
                go, isArrow, projCol, empowered, out Material tMat, ownerCid, isLocal);
            if (isArrow)
            {
                GameObject arrowMeshPrefab = (owner != null && owner.WeaponRig != null && owner.WeaponRig.Loadout != null && owner.WeaponRig.Loadout.ProjectileVisualPrefab != null)
                    ? owner.WeaponRig.Loadout.ProjectileVisualPrefab
                    : Resources.Load<GameObject>("Weapons/Prefabs/Ranger_Arrow");
                if (arrowMeshPrefab != null)
                {
                    var arrowMesh = Instantiate(arrowMeshPrefab, go.transform, false);
                    arrowMesh.name = "GothicArrowMesh";
                    arrowMesh.transform.localPosition = new Vector3(0f, 0f, -0.32f);
                    arrowMesh.transform.localRotation = Quaternion.identity;
                    arrowMesh.transform.localScale = Vector3.one * (empowered ? 0.96f : 0.84f);
                }
            }
            AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.AttachProjectileCore(
                go.transform, owner, status, isArrow);

            var p = go.AddComponent<SkillProjectile>();
            p._owner = owner;
            p._team = owner != null ? owner.Team : Team.Hero;
            p._faction = owner != null ? owner.CombatFaction : 0;
            p._dir = dir;
            p._speed = speed;
            p._maxDist = range;
            p._rawDmg = rawDmg;
            p._pierce = pierce;
            p._isArrow = isArrow;
            p._status = status;
            p._statusDur = statusDur;
            p._statusPow = statusPow;
            p._aoeRadius = aoeRadius;
            p._color = color;
            p._poiseDmg = poiseDmg;
            p._kbForce = kbForce;
            p._bonusCrit = bonusCrit;
            p._trail = tr;
            p._trailMat = tMat;

            // Ranged Target Lock tracking: projectiles aimed at the locked target gently curve into moving enemies
            if (owner != null && owner.IsLocalPlayer && CameraTargetLockSystem.IsRangedLockClass(owner.HeroClass))
            {
                var lockSys = CameraTargetLockSystem.Instance;
                if (lockSys != null && lockSys.IsLocked && lockSys.LockedTarget != null)
                {
                    Vector3 toLocked = lockSys.LockedTarget.transform.position - startPos;
                    toLocked.y = 0f;
                    if (toLocked.sqrMagnitude > 0.25f && Vector3.Angle(dir, toLocked.normalized) <= 14f)
                        p._homingTarget = lockSys.LockedTarget;
                }
            }
        }

        private void TerminateCleanly()
        {
            // Detach child TrailRenderer on impact so ribbon decays naturally instead of snapping or leaking
            if (_trail != null)
            {
                Transform tTrans = _trail.transform;
                tTrans.SetParent(null, true);
                _trail.emitting = false;
                float wait = Mathf.Max(0.05f, _trail.time + 0.05f);
                Destroy(tTrans.gameObject, wait);
                if (_trailMat != null)
                {
                    Destroy(_trailMat, wait + 0.02f);
                    _trailMat = null;
                }
                _trail = null;
            }
            Destroy(gameObject);
        }

        private void SpawnImpactBurst(Vector3 pos)
        {
            bool isLocal = _owner != null && _owner.IsLocalPlayer;
            float baseScale = _aoeRadius > 1.0f ? 0.78f : (_isArrow ? 0.48f : 0.58f);
            AbyssalDungeon.VFX.VFXManager.EnsureInstance()?.SpawnVFX(
                _isArrow ? AbyssalDungeon.VFX.VFXType.Wpn_ArrowImpact : AbyssalDungeon.VFX.VFXType.Wpn_SpellImpact,
                pos,
                Quaternion.LookRotation(-_dir),
                0.30f,
                _color,
                null,
                baseScale * (isLocal ? 1.0f : 0.65f));
        }

        private void OnDestroy()
        {
            if (_trailMat != null) Destroy(_trailMat);
        }

        private static readonly RaycastHit[] _wallRayHits = new RaycastHit[12];

        private bool HitSolidEnvironmentWall(Vector3 origin, Vector3 dir, float dist, out Vector3 hitPoint)
        {
            hitPoint = origin + dir * dist;
            int count = Physics.RaycastNonAlloc(origin, dir, _wallRayHits, dist, 1 << 0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool hitWall = false;
            for (int i = 0; i < count; i++)
            {
                var h = _wallRayHits[i];
                if (h.collider == null) continue;
                // Never treat character controllers, hurtboxes, or floor colliders as projectile-blocking walls!
                if (h.collider.GetComponentInParent<ActorUnit>() != null) continue;
                if (Mathf.Abs(h.normal.y) > 0.72f) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    hitPoint = h.point;
                    hitWall = true;
                }
            }
            return hitWall;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_homingTarget != null && !_homingTarget.IsDead && !_homingTarget.IsDowned && !_hit.Contains(_homingTarget))
            {
                float h = _homingTarget.Controller != null ? _homingTarget.Controller.height * 0.56f : 1.05f;
                Vector3 toTarget = (_homingTarget.transform.position + Vector3.up * h) - transform.position;
                if (toTarget.sqrMagnitude > 0.04f)
                {
                    _dir = Vector3.RotateTowards(_dir, toTarget.normalized, 9.5f * dt, 0f).normalized;
                    transform.rotation = Quaternion.LookRotation(_dir);
                }
            }

            float step = _speed * dt;
            // Wall check (ignores caster & allied CharacterControllers on Layer 0 so ranged projectiles never self-detonate!)
            if (HitSolidEnvironmentWall(transform.position, _dir, step, out Vector3 wallHitPt))
            {
                transform.position = wallHitPt;
                SpawnImpactBurst(wallHitPt);
                ExplodeIfNeeded();
                TerminateCleanly();
                return;
            }

            transform.position += _dir * step;
            _traveled += step;

            for (int i = ActorUnit.AllUnits.Count - 1; i >= 0; i--)
            {
                var u = ActorUnit.AllUnits[i];
                if (u == null || (_owner != null ? !_owner.IsEnemyOf(u) : u.CombatFaction == _faction) || u.IsDead || u.IsDowned || _hit.Contains(u)) continue;
                Vector3 upos = u.transform.position + Vector3.up * 1.0f;
                float hitR = (u.Controller != null ? u.Controller.radius : 0.45f) + 0.4f;
                if (Vector3.Distance(transform.position, upos) <= hitR)
                {
                    _hit.Add(u);
                    SpawnImpactBurst(transform.position);
                    if (_aoeRadius > 0.5f && _owner != null)
                    {
                        _owner.DealCircleDamage(u.transform.position, _aoeRadius, _rawDmg, _status, _statusDur, _statusPow, _color);
                    }
                    else if (_owner != null)
                    {
                        _owner.DealDamageTo(u, _rawDmg, _status, _statusDur, _statusPow, _bonusCrit, _poiseDmg, _kbForce, transform.position, _bonusCrit > 0.1f);
                    }
                    else
                    {
                        u.ReceiveHit(_rawDmg, false, null);
                    }

                    if (!_pierce)
                    {
                        TerminateCleanly();
                        return;
                    }
                }
            }

            if (_traveled >= _maxDist)
            {
                ExplodeIfNeeded();
                TerminateCleanly();
            }
        }

        private void ExplodeIfNeeded()
        {
            if (_aoeRadius > 0.5f && _owner != null)
                _owner.DealCircleDamage(transform.position, _aoeRadius, _rawDmg, _status, _statusDur, _statusPow, _color);
        }
    }

    public class PlacedTrap : MonoBehaviour
    {
        private ActorUnit _owner;
        private float _radius, _dmg, _dur, _life = 14f;
        private StatusType _status;
        private Color _col;

        public static void Spawn(ActorUnit owner, Vector3 pos, float radius, float dmg, StatusType status, float dur, Color col)
        {
            var go = new GameObject("HuntingTrap_GnG");
            go.transform.position = new Vector3(pos.x, 0.02f, pos.z);
            ObjMeshLoader.SpawnPiece("SpikeCluster", go.transform, Vector3.zero, Quaternion.identity,
                Vector3.one * 0.95f, PbrMaterialLibrary.WroughtIron(), addBoxCollider: false, castShadows: false);
            AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance()?.SpawnGnG(
                "GnG_Archer_Trap", go.transform.position, Quaternion.identity, 1.15f, 0.85f);
            var t = go.AddComponent<PlacedTrap>();
            t._owner = owner; t._radius = radius; t._dmg = dmg; t._status = status; t._dur = dur; t._col = col;
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f) { Destroy(gameObject); return; }
            for (int i = ActorUnit.AllUnits.Count - 1; i >= 0; i--)
            {
                var u = ActorUnit.AllUnits[i];
                if (u != null && _owner != null && _owner.IsEnemyOf(u) && !u.IsDead)
                {
                    if (Vector3.Distance(transform.position, u.transform.position) <= _radius * 0.65f)
                    {
                        GameAudio.I.PlaySfx(GameSfx.Explosion, 0.7f);
                        _owner.DealCircleDamage(transform.position, _radius, _dmg, _status, _dur, 0f, _col);
                        Destroy(gameObject);
                        return;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Runs strictly AFTER Animator, CharacterMotionPolisher (40), and OrbitCamera3D (100)
    /// so every Hero/Enemy overhead nameplate stays rigidly locked right above the Head bone
    /// with zero movement detachment and zero 1-frame camera billboard lag.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class OverheadNameplateFollower : MonoBehaviour
    {
        private ActorUnit _owner;

        public void Bind(ActorUnit owner)
        {
            _owner = owner;
        }

        private void LateUpdate()
        {
            if (_owner == null) return;
            _owner.SyncOverheadNameplatePostCamera();
        }
    }
}

