using UnityEngine;

namespace AbyssGame
{
    /// <summary>
    /// Smoothly interpolates network-replicated Heroes (other players & Host AI on Clients)
    /// and Host-authoritative Monsters/Bosses on Clients without fighting CharacterController or AI scripts.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public class RemoteActorMirror : MonoBehaviour
    {
        public bool IsRemoteMonster;
        public int NetMonsterId = -1;

        private ActorUnit _unit;
        private EnemyProceduralAnimator _enemyProc;
        private Vector3 _targetPos;
        private Vector3 _estVelocity;
        private float _targetYaw;
        private float _targetSpeed;
        private float _lastRecvTime;
        private bool _hasTarget;
        private float _smoothSpeed;

        private void Awake()
        {
            _unit = GetComponent<ActorUnit>();
            if (_unit != null)
            {
                _unit.IsNetworkMirrored = true;
                // Disable CharacterController ONCE for mirrored units so we NEVER teardown/rebuild PhysX capsules every frame!
                if (_unit.Controller != null && _unit.Controller.enabled)
                    _unit.Controller.enabled = false;
            }
            _enemyProc = GetComponentInChildren<EnemyProceduralAnimator>();
            _targetPos = transform.position;
            _targetYaw = transform.eulerAngles.y;
            _lastRecvTime = Time.unscaledTime;
        }

        private void OnDestroy()
        {
            if (_unit != null)
            {
                _unit.IsNetworkMirrored = false;
                if (_unit.Controller != null && !_unit.IsDead)
                    _unit.Controller.enabled = true;
            }
        }

        public void SetTargetState(Vector3 pos, float yaw, float moveSpeed, bool snapIfFar = true)
        {
            float now = Time.unscaledTime;
            if (!_hasTarget || (snapIfFar && Vector3.Distance(transform.position, pos) > 5.2f))
            {
                SnapImmediate(pos, yaw);
                _targetSpeed = moveSpeed;
                return;
            }

            float sampleDt = now - _lastRecvTime;
            if (sampleDt > 0.008f && sampleDt < 0.35f)
            {
                Vector3 rawVel = (pos - _targetPos) / sampleDt;
                rawVel.y = 0f;
                _estVelocity = Vector3.ClampMagnitude(rawVel, 14f);
            }
            else if (sampleDt >= 0.35f)
            {
                _estVelocity = Vector3.zero;
            }

            _lastRecvTime = now;
            _targetPos = pos;
            _targetYaw = yaw;
            _targetSpeed = moveSpeed;
        }

        /// <summary>
        /// Immediately moves the mirrored actor to its reported cast/swing position before executing
        /// authoritative combat hit detection or synced VFX so attacks never whiff due to interpolation lag.
        /// </summary>
        public void SnapPositionForAction(Vector3 pos, float yaw)
        {
            if (Vector3.Distance(transform.position, pos) <= 4.5f)
            {
                transform.position = pos;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                _targetPos = pos;
                _targetYaw = yaw;
                _lastRecvTime = Time.unscaledTime;
                _hasTarget = true;
            }
        }

        public void SnapImmediate(Vector3 pos, float yaw)
        {
            _hasTarget = true;
            _targetPos = pos;
            _targetYaw = yaw;
            _estVelocity = Vector3.zero;
            _lastRecvTime = Time.unscaledTime;
            if (_unit != null && _unit.Controller != null && _unit.Controller.enabled)
                _unit.Controller.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void Update()
        {
            if (!_hasTarget || _unit == null) return;
            if (_unit.Controller != null && _unit.Controller.enabled)
                _unit.Controller.enabled = false;

            if (_unit.IsDead)
            {
                if (_enemyProc != null) _enemyProc.TriggerDeathCollapse();
                return;
            }

            float dt = Time.deltaTime;
            // Short velocity lead (max 80ms) compensates for one-way relay latency without overshooting
            float sinceRecv = Mathf.Clamp(Time.unscaledTime - _lastRecvTime, 0f, 0.08f);
            Vector3 desiredPos = _targetPos + (_estVelocity * sinceRecv);

            float lerpK = 1f - Mathf.Exp(-22f * dt);
            Vector3 prev = transform.position;
            Vector3 next = Vector3.Lerp(prev, desiredPos, lerpK);
            Vector3 delta = next - prev;
            transform.position = next;

            float curYaw = transform.eulerAngles.y;
            float newYaw = Mathf.LerpAngle(curYaw, _targetYaw, 1f - Mathf.Exp(-24f * dt));
            transform.rotation = Quaternion.Euler(0f, newYaw, 0f);

            // Drive locomotion animator smoothly from network displacement
            float planarVel = dt > 0.0001f ? new Vector2(delta.x, delta.z).magnitude / dt : 0f;
            float desiredSpd = Mathf.Max(planarVel, _targetSpeed);
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, desiredSpd, 1f - Mathf.Exp(-14f * dt));

            if (_unit.Anim != null)
            {
                float norm = _smoothSpeed / Mathf.Max(1f, _unit.MoveSpeed);
                _unit.Anim.SetFloat("Speed", _smoothSpeed < 0.12f ? 0f : Mathf.Clamp(norm, 0f, 1.5f));
            }
        }
    }
}
