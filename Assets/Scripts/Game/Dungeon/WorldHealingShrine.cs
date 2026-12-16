using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    public class WorldHealingShrine : MonoBehaviour, IWorldInteractable
    {
        public Vector3 Position => transform.position;
        public float InteractRadius => 3.2f;
        private bool _used = false;
        [SerializeField] private Transform _orb;
        private GameObject _idleEnergyVfx;
        private GameObject _idleRunesVfx;

        private void OnEnable()
        {
            if (Application.isPlaying && !HeroPlayerInput.Interactables.Contains(this))
                HeroPlayerInput.Interactables.Add(this);
        }

        private void OnDisable()
        {
            HeroPlayerInput.Interactables.Remove(this);
        }

        private void Start()
        {
            if (Application.isPlaying && !_used && _idleEnergyVfx == null)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    Color healTint = new Color(0.26f, 0.92f, 0.56f, 1f);
                    _idleEnergyVfx = mgr.SpawnLoopingVFX(VFXType.Env_MagicalEnergy, transform, new Vector3(0f, 1.1f, 0f), Quaternion.identity, healTint, 0.85f);
                    _idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity, healTint, 0.85f);
                }
            }
        }

        public static WorldHealingShrine Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("HealingShrine");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var stone = PbrMaterialLibrary.GothicStone(new Color(0.76f, 0.84f, 0.78f));
            var heal = PbrMaterialLibrary.AbyssalCrystal(new Color(0.16f, 0.85f, 0.46f), new Color(0.32f, 1.0f, 0.62f), 2.8f);

            ObjMeshLoader.SpawnPiece("HealingShrinePedestal", go.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f, stone, addBoxCollider: true);
            var orb = ObjMeshLoader.SpawnPiece("AbyssalCrystalCluster", go.transform, new Vector3(0f, 2.15f, 0f), Quaternion.identity, Vector3.one * 0.32f, heal, addBoxCollider: false);

            var sh = go.AddComponent<WorldHealingShrine>();
            sh._orb = orb.transform;

            if (Application.isPlaying)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    Color healTint = new Color(0.26f, 0.92f, 0.56f, 1f);
                    sh._idleEnergyVfx = mgr.SpawnLoopingVFX(VFXType.Env_MagicalEnergy, go.transform, new Vector3(0f, 1.1f, 0f), Quaternion.identity, healTint, 0.85f);
                    sh._idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, go.transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity, healTint, 0.85f);
                }
            }

            if (Application.isPlaying && !HeroPlayerInput.Interactables.Contains(sh))
                HeroPlayerInput.Interactables.Add(sh);
            return sh;
        }

        private void Update()
        {
            if (_orb != null && !_used)
            {
                _orb.localPosition = new Vector3(0f, 2.15f + Mathf.Sin(Time.time * 2.8f) * 0.10f, 0f);
                _orb.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
            }
        }

        public bool CanInteract() => !_used;
        public string GetPrompt() => "[F] Cầu nguyện Đài Hồi Phục (+70% HP & Mana cả đội)";

        public void Interact(ActorUnit user)
        {
            if (_used) return;
            _used = true;
            if (_orb != null) _orb.gameObject.SetActive(false);

            var mgr = VFXManager.EnsureInstance();
            if (mgr != null)
            {
                if (_idleEnergyVfx != null) { mgr.ReleaseVFX(VFXType.Env_MagicalEnergy, _idleEnergyVfx); _idleEnergyVfx = null; }
                if (_idleRunesVfx != null) { mgr.ReleaseVFX(VFXType.Env_FloatingRunes, _idleRunesVfx); _idleRunesVfx = null; }
                mgr.SpawnVFX(VFXType.Env_AncientAltarActivation, transform.position, Quaternion.identity, 2.2f, new Color(0.32f, 1.0f, 0.62f, 1f), null, 1.0f);
                mgr.SpawnVFX(VFXType.Env_GroundDustBurst, transform.position + Vector3.up * 0.05f, Quaternion.identity, 1.5f, null, null, 0.85f);
            }

            GameAudio.I.PlaySfx(GameSfx.Heal, 1f);

            foreach (var u in ActorUnit.AllUnits)
            {
                if (u.Team == Team.Hero && !u.IsDead)
                {
                    if (u.IsDowned) u.Revive(0.7f);
                    else
                    {
                        u.ReceiveHeal(u.MaxHp * 0.7f, user);
                        u.Mana = Mathf.Min(u.MaxMana, u.Mana + u.MaxMana * 0.7f);
                        u.CleanseDebuffs();
                    }
                }
            }
            GameSession.I.Profile.potions = Mathf.Min(8, GameSession.I.Profile.potions + 1);
            GameSession.I.NotifyProfileChanged();
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up, new Color(0.25f, 1f, 0.55f), 4f, 0.6f);
        }
    }
}
