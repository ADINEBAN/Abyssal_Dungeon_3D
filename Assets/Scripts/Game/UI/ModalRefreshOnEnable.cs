using System;
using UnityEngine;

namespace AbyssGame
{
    /// <summary>
    /// Invokes a bound UI refresh callback whenever a modal GameObject becomes active in Play Mode.
    /// Top-level MonoBehaviour in matching filename for clean Unity scene & prefab serialization.
    /// </summary>
    public sealed class ModalRefreshOnEnable : MonoBehaviour
    {
        public Action OnOpened;

        private void OnEnable()
        {
            if (Application.isPlaying) OnOpened?.Invoke();
        }
    }
}
