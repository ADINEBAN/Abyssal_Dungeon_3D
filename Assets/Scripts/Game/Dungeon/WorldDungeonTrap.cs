using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    public class WorldDungeonTrap : MonoBehaviour
    {
        [SerializeField] private bool _fireTrap;
        [SerializeField] private float _timer;
        [SerializeField] private Transform _hazardVisual;
        private bool _telegraphTriggered;

        public static WorldDungeonTrap Create(Transform parent, Vector3 pos, bool fireTrap)
        {
            var go = new GameObject(fireTrap ? "FireTrap" : "SpikeTrap");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            ObjMeshLoader.SpawnPiece("SpikeTrapPlate", go.transform,
                Vector3.zero, Quaternion.identity, Vector3.one,
                PbrMaterialLibrary.WroughtIron(), addBoxCollider: false);

            var hazardHolder = new GameObject("Hazard");
            hazardHolder.transform.SetParent(go.transform, false);

            if (fireTrap)
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = (i % 2 == 0) ? -0.58f : 0.58f;
                    float z = (i < 2) ? -0.58f : 0.58f;
                    ModularDungeonArchitect.SpawnFlameVisual(hazardHolder.transform,
                        new Vector3(x, 0.42f, z), new Vector3(0.65f, 1.05f, 0.65f),
                        new Color(1f, 0.38f, 0.08f), new Color(1f, 0.90f, 0.45f));
                }
            }
            else
            {
                ObjMeshLoader.SpawnPiece("SpikeCluster", hazardHolder.transform,
                    Vector3.zero, Quaternion.identity, Vector3.one,
                    PbrMaterialLibrary.WroughtIron(), addBoxCollider: false);
            }
            hazardHolder.SetActive(false);

            var tr = go.AddComponent<WorldDungeonTrap>();
            tr._fireTrap = fireTrap;
            tr._hazardVisual = hazardHolder.transform;
            tr._timer = UnityEngine.Random.Range(0f, 3f);
            return tr;
        }

        private void Update()
        {
            _timer += Time.deltaTime;
            float cycle = _timer % 3.6f;

            if (cycle < 2.0f)
            {
                _telegraphTriggered = false;
            }
            else if (!_telegraphTriggered && cycle >= 2.05f && cycle <= 2.60f)
            {
                _telegraphTriggered = true;
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    Color warnCol = _fireTrap ? new Color(1f, 0.48f, 0.14f, 1f) : EnvironmentVfxFactory.AntiqueGold;
                    mgr.SpawnVFX(VFXType.Env_TrapActivation, transform.position + Vector3.up * 0.04f, Quaternion.identity, 0.85f, warnCol, null, 1.0f);
                }
            }

            bool active = cycle > 2.6f;
            if (_hazardVisual != null && _hazardVisual.gameObject.activeSelf != active)
            {
                _hazardVisual.gameObject.SetActive(active);
                if (active)
                {
                    SpawnTrapTriggerVfx();
                    TriggerTrapDamage();
                }
            }
        }

        private void SpawnTrapTriggerVfx()
        {
            var mgr = VFXManager.EnsureInstance();
            if (mgr == null) return;
            Vector3 p = transform.position + Vector3.up * 0.06f;
            if (_fireTrap)
            {
                mgr.SpawnVFX(VFXType.Env_FireExplosion, p, Quaternion.identity, 1.9f, null, null, 0.72f);
                mgr.SpawnVFX(VFXType.Env_TrapFire, p, Quaternion.identity, 1.05f, null, null, 0.95f);
                mgr.SpawnVFX(VFXType.Env_BlackFireSmoke, p + Vector3.up * 0.35f, Quaternion.identity, 1.8f, null, null, 0.75f);
            }
            else
            {
                mgr.SpawnVFX(VFXType.Env_EnvironmentalImpact, p, Quaternion.identity, 1.6f, null, null, 0.65f);
                mgr.SpawnVFX(VFXType.Env_StoneDebris, p + Vector3.up * 0.12f, Quaternion.identity, 1.8f, null, null, 0.75f);
                mgr.SpawnVFX(VFXType.Env_GroundDustBurst, p, Quaternion.identity, 1.4f, null, null, 0.85f);
            }
        }

        private void TriggerTrapDamage()
        {
            for (int i = ActorUnit.AllUnits.Count - 1; i >= 0; i--)
            {
                var u = ActorUnit.AllUnits[i];
                if (u != null && u.Team == Team.Hero && !u.IsDead && !u.IsDowned)
                {
                    Vector2 flatTrap = new Vector2(transform.position.x, transform.position.z);
                    Vector2 flatHero = new Vector2(u.transform.position.x, u.transform.position.z);
                    if (Vector2.Distance(flatTrap, flatHero) <= 1.55f)
                    {
                        if (u.transform.position.y >= 0.52f)
                        {
                            CharacterVisualFactory.SpawnFloatingText(u.transform.position + Vector3.up * 1.9f, "NHẢY QUA!", new Color(0.55f, 1f, 0.78f), 0.85f);
                            continue;
                        }
                        u.ReceiveHit(u.MaxHp * 0.10f, false, null);
                        if (_fireTrap) u.ApplyStatus(StatusType.Burn, 3f, 12f, null);
                    }
                }
            }
        }
    }
}
