using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    internal sealed class PreviewLinearProjectileFx : MonoBehaviour
    {
        private Vector3 _vel;
        private float _life;
        private Material _ownedMat;

        public void Init(Vector3 velocity, float lifetime, Material ownedMat)
        {
            _vel = velocity;
            _life = lifetime;
            _ownedMat = ownedMat;
        }

        private void Update()
        {
            transform.position += _vel * Time.deltaTime;
            _life -= Time.deltaTime;
            if (_life <= 0f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_ownedMat != null) Destroy(_ownedMat);
        }
    }
}
