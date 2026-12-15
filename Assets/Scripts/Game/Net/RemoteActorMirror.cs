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
        private float _targetYaw;
        private float _targetSpeed;
        private bool _hasTarget;
        private float _smoothSpeed;

        private void Awake()
        {
            _unit = GetComponent<ActorUnit>();
            if (_unit != null) _unit.IsNetworkMirrored = true;
            _enemyProc = GetComponentInChildren<EnemyProceduralAnimator>();
            _targetPos = transform.position;
            _targetYaw = transform.eulerAngles.y;
        }

        private void OnDestroy()
        {
            if (_unit != null) _unit.IsNetworkMirrored = false;
        }

        public void SetTargetState(Vector3 pos, float yaw, float moveSpeed, bool snapIfFar = true)
        {
            if (!_hasTarget || (snapIfFar && Vector3.Distance(transform.position, pos) > 7.5f))
            {
                SnapImmediate(pos, yaw);
                _targetSpeed = moveSpeed;
                return;
            }
            _targetPos = pos;
            _targetYaw = yaw;
            _targetSpeed = moveSpeed;
        }

        public void SnapImmediate(Vector3 pos, float yaw)
        {
            _hasTarget = true;
            _targetPos = pos;
            _targetYaw = yaw;
            if (_unit != null && _unit.Controller != null) _unit.Controller.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (_unit != null && _unit.Controller != null) _unit.Controller.enabled = true;
        }

        private void Update()
        {
            if (!_hasTarget || _unit == null) return;
            if (_unit.IsDead)
            {
                if (_enemyProc != null) _enemyProc.TriggerDeathCollapse();
                return;
            }

            float dt = Time.deltaTime;
            float lerpK = 1f - Mathf.Exp(-14f * dt);

            Vector3 prev = transform.position;
            Vector3 next = Vector3.Lerp(prev, _targetPos, lerpK);
            Vector3 delta = next - prev;

            if (_unit.Controller != null && _unit.Controller.enabled)
            {
                _unit.Controller.enabled = false;
                transform.position = next;
                _unit.Controller.enabled = true;
            }
            else
            {
                transform.position = next;
            }

            float curYaw = transform.eulerAngles.y;
            float newYaw = Mathf.LerpAngle(curYaw, _targetYaw, 1f - Mathf.Exp(-16f * dt));
            transform.rotation = Quaternion.Euler(0f, newYaw, 0f);

            // Drive locomotion animator smoothly from network displacement
            float planarVel = dt > 0.0001f ? new Vector2(delta.x, delta.z).magnitude / dt : 0f;
            float desiredSpd = Mathf.Max(planarVel, _targetSpeed);
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, desiredSpd, 1f - Mathf.Exp(-12f * dt));

            if (_unit.Anim != null)
            {
                float norm = _smoothSpeed / Mathf.Max(1f, _unit.MoveSpeed);
                _unit.Anim.SetFloat("Speed", _smoothSpeed < 0.12f ? 0f : Mathf.Clamp(norm, 0f, 1.5f));
            }
        }
    }
}
