using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    public class WorldRunePillar : MonoBehaviour, IWorldInteractable
    {
        public Vector3 Position => transform.position;
        public float InteractRadius => 3.0f;
        public bool Activated { get; private set; }
        [SerializeField] private int _index;
        [SerializeField] private Renderer _crystal;
        private Action<WorldRunePillar> _onActivated;
        private GameObject _idleGlowVfx;
        private GameObject _idleRunesVfx;

        public void BindCallback(Action<WorldRunePillar> cb)
        {
            _onActivated = cb;
            if (Application.isPlaying && !HeroPlayerInput.Interactables.Contains(this))
                HeroPlayerInput.Interactables.Add(this);
        }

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
            if (Application.isPlaying && !Activated && _idleGlowVfx == null)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    Color coldBlue = new Color(0.35f, 0.65f, 1.0f, 1f);
                    _idleGlowVfx = mgr.SpawnLoopingVFX(VFXType.Env_CrystalGlow, transform, new Vector3(0f, 1.92f, 0f), Quaternion.identity, coldBlue, 0.8f);
                    _idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, transform, new Vector3(0f, 1.15f, 0f), Quaternion.identity, coldBlue, 0.8f);
                }
            }
        }

        public static WorldRunePillar Create(Transform parent, Vector3 pos, int idx, Action<WorldRunePillar> cb)
        {
            var go = new GameObject("RunePillar_" + idx);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var stone = PbrMaterialLibrary.GothicStone(new Color(0.68f, 0.66f, 0.80f));
            var unlitRune = PbrMaterialLibrary.AbyssalCrystal(new Color(0.20f, 0.48f, 0.95f), new Color(0.38f, 0.68f, 1.0f), 2.4f);

            ObjMeshLoader.SpawnPiece("RunicPillarAltar", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, stone, addBoxCollider: true);
            var crys = ObjMeshLoader.SpawnPiece("AbyssalCrystalCluster", go.transform, new Vector3(0f, 1.92f, 0f), Quaternion.identity, Vector3.one * 0.36f, unlitRune, addBoxCollider: false);

            var rp = go.AddComponent<WorldRunePillar>();
            rp._index = idx;
            rp._crystal = crys.GetComponentInChildren<Renderer>();
            rp._onActivated = cb;

            if (Application.isPlaying)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    Color coldBlue = new Color(0.35f, 0.65f, 1.0f, 1f);
                    rp._idleGlowVfx = mgr.SpawnLoopingVFX(VFXType.Env_CrystalGlow, go.transform, new Vector3(0f, 1.92f, 0f), Quaternion.identity, coldBlue, 0.8f);
                    rp._idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, go.transform, new Vector3(0f, 1.15f, 0f), Quaternion.identity, coldBlue, 0.8f);
                }
            }

            if (Application.isPlaying && !HeroPlayerInput.Interactables.Contains(rp))
                HeroPlayerInput.Interactables.Add(rp);
            return rp;
        }

        private void Update()
        {
            if (_crystal != null) _crystal.transform.Rotate(0f, 65f * Time.deltaTime, 0f, Space.World);
        }

        public bool CanInteract() => !Activated;
        public string GetPrompt() => $"[F] Thắp sáng Trụ Ấn Phong #{_index}";

        public void Interact(ActorUnit user)
        {
            if (Activated) return;
            Activated = true;
            if (_crystal != null)
            {
                var litMat = PbrMaterialLibrary.AbyssalCrystal(new Color(1f, 0.78f, 0.22f), new Color(1f, 0.90f, 0.35f), 3.6f);
                foreach (var r in _crystal.transform.root == transform ? GetComponentsInChildren<Renderer>() : new[] { _crystal })
                {
                    if (r.gameObject.name != "RunicPillarAltar" && r.transform.parent != transform)
                        r.sharedMaterial = litMat;
                }
                _crystal.sharedMaterial = litMat;
            }

            var mgr = VFXManager.EnsureInstance();
            if (mgr != null)
            {
                if (_idleGlowVfx != null) { mgr.ReleaseVFX(VFXType.Env_CrystalGlow, _idleGlowVfx); _idleGlowVfx = null; }
                if (_idleRunesVfx != null) { mgr.ReleaseVFX(VFXType.Env_FloatingRunes, _idleRunesVfx); _idleRunesVfx = null; }
                mgr.SpawnVFX(VFXType.Env_AncientAltarActivation, transform.position, Quaternion.identity, 2.2f, EnvironmentVfxFactory.AntiqueGold, null, 0.95f);
                mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, transform, new Vector3(0f, 1.4f, 0f), Quaternion.identity, EnvironmentVfxFactory.AntiqueGold, 0.9f);
            }

            if (user != null) user.AddShield(user.MaxHp * 0.15f);
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up * 1.8f, new Color(1f, 0.85f, 0.25f), 2.5f, 0.5f);
            _onActivated?.Invoke(this);
        }
    }
}
