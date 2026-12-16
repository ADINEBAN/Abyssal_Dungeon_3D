using UnityEngine;

namespace AbyssGame
{
    /// <summary>
    /// Ensures every Enemy 3D model (both Humanoid FBX and custom Golem/Treant rigs)
    /// exhibits distinct Idle, Walk/Run, Attack, Hit Reaction, and Death animations (Section 2.4.2).
    /// </summary>
    public class EnemyProceduralAnimator : MonoBehaviour
    {
        [SerializeField] private Transform _root;
        [SerializeField] private Animator _animator;
        [SerializeField] private bool _customConstruct;
        [SerializeField] private Vector3 _baseLocalPos;
        [SerializeField] private Quaternion _baseLocalRot = Quaternion.identity;
        private ActorUnit _unit;
        private Vector3 _lastPos;
        private float _phase;
        private float _attackPulse;
        private float _hitPulse;
        private float _stunBlend;
        private bool _dead;
        private float _deathProgress;

        private void Awake()
        {
            if (_root == null) _root = transform;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            _unit = GetComponentInParent<ActorUnit>();
            _lastPos = _root != null ? _root.position : Vector3.zero;
            _phase = Random.Range(0f, 6.28f);
        }

        public void Initialize(Transform root, Animator anim, bool customConstruct)
        {
            _root = root;
            _animator = anim;
            _unit = GetComponentInParent<ActorUnit>();
            _customConstruct = customConstruct;
            _baseLocalPos = root != null ? root.localPosition : Vector3.zero;
            _baseLocalRot = root != null ? root.localRotation : Quaternion.identity;
            _lastPos = root != null ? root.position : Vector3.zero;
            _phase = Random.Range(0f, 6.28f);
        }

        public void TriggerAttackPulse() => _attackPulse = 1f;
        public void TriggerHitReaction() => _hitPulse = 1f;
        public void TriggerDeathCollapse() => _dead = true;

        private void LateUpdate()
        {
            if (_root == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            if (_dead)
            {
                _deathProgress = Mathf.MoveTowards(_deathProgress, 1f, dt * 2.4f);
                if (_customConstruct || _animator == null)
                {
                    _root.localRotation = _baseLocalRot * Quaternion.Euler(-82f * _deathProgress, 0f, 0f);
                    _root.localPosition = _baseLocalPos + new Vector3(0f, -0.35f * _deathProgress, 0f);
                }
                return;
            }

            if (_unit == null) _unit = GetComponentInParent<ActorUnit>();
            bool stunned = _unit != null && (_unit.IsStaggered || _unit.HasStatus(StatusType.Stun));
            _stunBlend = Mathf.MoveTowards(_stunBlend, stunned ? 1f : 0f, dt * 6.5f);

            Vector3 delta = _root.position - _lastPos;
            delta.y = 0f;
            float planarSpeed = delta.magnitude / dt;
            _lastPos = _root.position;

            _phase += dt * (planarSpeed > 0.25f ? 9.5f : 2.4f);
            _attackPulse = Mathf.MoveTowards(_attackPulse, 0f, dt * 3.8f);
            _hitPulse = Mathf.MoveTowards(_hitPulse, 0f, dt * 5.2f);

            float dazePitch = _stunBlend * (13f + Mathf.Sin(Time.time * 4.2f) * 3.5f);
            float dazeRoll = _stunBlend * Mathf.Sin(Time.time * 5.6f) * 8.5f;

            if (_customConstruct || _animator == null)
            {
                float bob = planarSpeed > 0.25f ? Mathf.Abs(Mathf.Sin(_phase)) * 0.09f : Mathf.Sin(_phase) * 0.03f;
                float pitch = _attackPulse * 24f - _hitPulse * 18f + dazePitch;
                float roll = (planarSpeed > 0.25f ? Mathf.Sin(_phase) * 5.5f : 0f) + dazeRoll;
                _root.localPosition = _baseLocalPos + new Vector3(0f, bob - _stunBlend * 0.08f, 0f);
                _root.localRotation = _baseLocalRot * Quaternion.Euler(pitch, 0f, roll);
            }
            else if (_hitPulse > 0.01f || _stunBlend > 0.01f)
            {
                _root.localRotation = _baseLocalRot * Quaternion.Euler(-_hitPulse * 11f + dazePitch, 0f, dazeRoll);
            }
            else
            {
                _root.localRotation = _baseLocalRot;
            }
        }
    }
}
