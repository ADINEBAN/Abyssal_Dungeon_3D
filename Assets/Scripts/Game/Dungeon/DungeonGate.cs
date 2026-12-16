using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    public class DungeonGate : MonoBehaviour
    {
        [SerializeField] private Transform _bars;
        [SerializeField] private BoxCollider _blocker;
        [SerializeField] private bool _open = true;
        private bool _pendingSlamDust = false;

        public static DungeonGate Create(Transform parent, Vector3 pos, float width, float yRot = 0f)
        {
            var go = new GameObject("DungeonGate");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yRot, 0f);

            var g = go.AddComponent<DungeonGate>();
            g._blocker = go.AddComponent<BoxCollider>();
            g._blocker.center = new Vector3(0f, 2f, 0f);
            g._blocker.size = new Vector3(width, 4f, 0.5f);

            var barsRoot = new GameObject("Bars");
            barsRoot.transform.SetParent(go.transform, false);
            g._bars = barsRoot.transform;

            ObjMeshLoader.SpawnPiece("IronPortcullis", barsRoot.transform,
                Vector3.zero, Quaternion.identity, new Vector3(width / 5.05f, 1f, 1f),
                PbrMaterialLibrary.WroughtIron(), addBoxCollider: false);

            g.SetOpen(true, instant: true);
            return g;
        }

        public bool IsOpen => _open;

        public void SetOpen(bool open, bool instant = false)
        {
            _open = open;
            if (!open && !instant)
                _pendingSlamDust = true;
            else if (open)
                _pendingSlamDust = false;

            if (_blocker != null) _blocker.enabled = !open;
            if (instant && _bars != null)
                _bars.localPosition = new Vector3(0f, open ? 3.85f : 0f, 0f);
        }

        private void Update()
        {
            if (_bars == null) return;
            Vector3 target = new Vector3(0f, _open ? 3.85f : 0f, 0f);
            _bars.localPosition = Vector3.MoveTowards(_bars.localPosition, target, 7.5f * Time.deltaTime);

            if (_pendingSlamDust && !_open && _bars.localPosition.y <= 0.05f)
            {
                _pendingSlamDust = false;
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    mgr.SpawnVFX(VFXType.Env_GroundDustBurst, transform.position + Vector3.up * 0.05f, Quaternion.identity, 1.5f, null, null, 1.0f);
                    mgr.SpawnVFX(VFXType.Env_EnvironmentalImpact, transform.position + Vector3.up * 0.04f, Quaternion.identity, 1.4f, null, null, 0.65f);
                }
            }
        }
    }
}
