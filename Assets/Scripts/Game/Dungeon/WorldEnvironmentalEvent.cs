using System;
using System.Collections.Generic;
using UnityEngine;
using AbyssalDungeon.VFX;

namespace AbyssGame
{
    /// <summary>
    /// Interactive Environmental Event in Dungeon rooms (e.g., Blood Moon Altar, Ancient Energy Core, Abyssal Soul Well).
    /// Interacting triggers an arcane shockwave + optional ambush guardian and grants Party Buffs + Rare/Epic Loot.
    /// </summary>
    public class WorldEnvironmentalEvent : MonoBehaviour, IWorldInteractable
    {
        public Vector3 Position => transform.position;
        public float InteractRadius => 3.2f;
        public bool Completed { get; private set; }

        [SerializeField] private string _eventName;
        [SerializeField] private int _roomIndex;
        [SerializeField] private Transform _floatingCore;
        [SerializeField] private Light _eventLight;
        private GameObject _idleRunesVfx;
        private GameObject _idleEnergyVfx;
        [SerializeField] private Color _themeCol;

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
            if (Application.isPlaying && !Completed && _idleRunesVfx == null)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    _idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity, _themeCol, 0.95f);
                    _idleEnergyVfx = mgr.SpawnLoopingVFX(VFXType.Env_MagicalEnergy, transform, new Vector3(0f, 0.6f, 0f), Quaternion.identity, _themeCol, 0.9f);
                }
            }
        }

        public static WorldEnvironmentalEvent Create(Transform parent, Vector3 pos, string eventName, int roomIndex)
        {
            var go = new GameObject($"EnvEvent_{roomIndex}_{eventName}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            Color themeCol = roomIndex == 1
                ? new Color(0.95f, 0.22f, 0.32f)
                : (roomIndex == 2 ? new Color(0.25f, 0.78f, 1.0f) : new Color(0.72f, 0.28f, 1.0f));

            var stoneMat = PbrMaterialLibrary.GothicStone(new Color(0.52f, 0.48f, 0.62f));
            var crystalMat = PbrMaterialLibrary.AbyssalCrystal(themeCol, themeCol * 1.3f, 3.2f);

            ObjMeshLoader.SpawnPiece("RunicPillarAltar", go.transform, Vector3.zero, Quaternion.identity, new Vector3(1.1f, 0.85f, 1.1f), stoneMat, addBoxCollider: true);
            var core = ObjMeshLoader.SpawnPiece("Equip_Amulet_Talisman", go.transform, new Vector3(0f, 1.75f, 0f), Quaternion.identity, Vector3.one * 2.2f, crystalMat, addBoxCollider: false);

            var lightGo = new GameObject("EventLight");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = themeCol;
            l.range = 8.5f;
            l.intensity = 2.2f;

            var ev = go.AddComponent<WorldEnvironmentalEvent>();
            ev._eventName = string.IsNullOrEmpty(eventName) ? "Tế Đàn Cổ Đại" : eventName;
            ev._roomIndex = roomIndex;
            ev._floatingCore = core.transform;
            ev._eventLight = l;
            ev._themeCol = themeCol;

            if (Application.isPlaying)
            {
                var mgr = VFXManager.EnsureInstance();
                if (mgr != null)
                {
                    ev._idleRunesVfx = mgr.SpawnLoopingVFX(VFXType.Env_FloatingRunes, go.transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity, themeCol, 0.95f);
                    ev._idleEnergyVfx = mgr.SpawnLoopingVFX(VFXType.Env_MagicalEnergy, go.transform, new Vector3(0f, 0.6f, 0f), Quaternion.identity, themeCol, 0.9f);
                }
            }

            if (Application.isPlaying && !HeroPlayerInput.Interactables.Contains(ev))
                HeroPlayerInput.Interactables.Add(ev);
            return ev;
        }

        private void Update()
        {
            if (_floatingCore != null && !Completed)
            {
                _floatingCore.localPosition = new Vector3(0f, 1.75f + Mathf.Sin(Time.time * 3.2f) * 0.12f, 0f);
                _floatingCore.Rotate(0f, 75f * Time.deltaTime, 0f, Space.World);
            }
        }

        public bool CanInteract() => !Completed;
        public string GetPrompt() => $"[F] Kích hoạt Sự Kiện: {_eventName} (Thử thách & Buff Tổ Đội)";

        public void Interact(ActorUnit user)
        {
            if (Completed) return;
            Completed = true;

            if (_eventLight != null) _eventLight.intensity = 0.5f;
            if (_floatingCore != null) _floatingCore.localScale *= 0.65f;

            var mgr = VFXManager.EnsureInstance();
            if (mgr != null)
            {
                if (_idleRunesVfx != null) { mgr.ReleaseVFX(VFXType.Env_FloatingRunes, _idleRunesVfx); _idleRunesVfx = null; }
                if (_idleEnergyVfx != null) { mgr.ReleaseVFX(VFXType.Env_MagicalEnergy, _idleEnergyVfx); _idleEnergyVfx = null; }
                mgr.SpawnVFX(VFXType.Env_AncientAltarActivation, transform.position, Quaternion.identity, 2.2f, _themeCol, null, 1.0f);
                mgr.SpawnVFX(VFXType.Env_GroundDustBurst, transform.position + Vector3.up * 0.05f, Quaternion.identity, 1.6f, null, null, 0.9f);
            }

            GameAudio.I.PlaySfx(GameSfx.Heal, 1f);
            CharacterVisualFactory.SpawnBurst(transform.position + Vector3.up * 1.4f, new Color(1f, 0.65f, 0.22f), 4.2f, 0.65f);

            var dw = DungeonWorldBuilder.Instance;
            if (dw != null)
            {
                // Grant Party-wide Haste + Shield + Empower buff
                foreach (var h in dw.PartyUnits)
                {
                    if (h != null && !h.IsDead)
                    {
                        h.AddShield(h.MaxHp * 0.25f);
                        h.ApplyStatus(StatusType.Rage, 14f, 0.25f, user);
                        h.ReceiveHeal(h.MaxHp * 0.25f, user);
                        CharacterVisualFactory.SpawnFloatingText(h.transform.position + Vector3.up * 2.3f,
                            $"PHƯỚC LÀNH {_eventName.ToUpper()}!", new Color(1f, 0.86f, 0.32f), 1.05f);
                    }
                }

                int floor = GameSession.I.Profile.selectedFloor;
                dw.AwardExpAndGold(60 * floor, 55 * floor);
                EquipItem reward = LootRoller.RollItem(floor, 2, 0.35f);
                LootOrbPickup.Spawn(transform.position + new Vector3(0f, 0f, -1.1f), reward);
                dw.ShowBanner($"SỰ KIỆN HOÀN TẤT: {_eventName} — Toàn đội nhận Lá Chắn, Tốc Độ & Trang Bị Hiếm!", 3.6f);
            }
        }
    }
}
