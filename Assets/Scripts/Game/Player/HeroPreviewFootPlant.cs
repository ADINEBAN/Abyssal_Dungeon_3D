using UnityEngine;

namespace AbyssGame
{
    /// <summary>
    /// Lightweight post-Animator foot-plant lock for non-gameplay hero preview stages (Main Menu, Lobby, Class Select).
    /// Keeps preview heroes' feet completely planted during Idle while allowing preview Attack/Skill/Dodge clips to move freely.
    /// </summary>
    [DefaultExecutionOrder(45)]
    public class HeroPreviewFootPlant : MonoBehaviour
    {
        private static readonly int HashLocomotion = Animator.StringToHash("Locomotion");
        private static readonly int HashLobbyShowcase = Animator.StringToHash("LobbyShowcase");

        private Animator _anim;
        private Transform _animRootNode;
        private readonly HeroLowerBodyPoseRig _rig = new HeroLowerBodyPoseRig();

        public void Bind(Animator anim)
        {
            _anim = anim;
            _animRootNode = transform.Find("Root");
            _rig.Bind(transform, anim);
        }

        private void LateUpdate()
        {
            if (_animRootNode != null)
            {
                Vector3 rlp = _animRootNode.localPosition;
                if (Mathf.Abs(rlp.x) > 0.0001f || Mathf.Abs(rlp.z) > 0.0001f)
                    _animRootNode.localPosition = new Vector3(0f, rlp.y, 0f);
            }
            if (_anim == null) _anim = GetComponentInChildren<Animator>();
            if (_anim == null || !_rig.IsBound) return;

            bool inIdle = !_anim.IsInTransition(0);
            if (inIdle)
            {
                var st = _anim.GetCurrentAnimatorStateInfo(0);
                inIdle = st.shortNameHash == HashLocomotion || st.shortNameHash == HashLobbyShowcase;
            }
            _rig.UpdateIdleFootPlant(inIdle, Time.deltaTime);
        }
    }
}
