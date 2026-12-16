using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// Section 4.7 End Game Summary Scene (Screen H: Victory / Defeat Screen):
    /// - Victory uses Antique Gold & Warm Bronze (UI_Panel_Ornate)
    /// - Defeat uses Dark Bronze & Blood Red (UI_Panel_Dialog)
    /// - Displays Dungeon Rewards (EXP, Gold, Boss Status), Combat Statistics, Items Obtained with Icons, and 4 Navigation Buttons
    /// </summary>
    public class EndGameSceneView : MonoBehaviour
    {
        [SerializeField] private Canvas _canvas;
        [SerializeField] private Light _endLight;
        [SerializeField] private Image _summaryPanel;
        [SerializeField] private Image _resultCrestImg;
        [SerializeField] private Text _headlineTxt;
        [SerializeField] private Text _expTxt;
        [SerializeField] private Text _goldTxt;
        [SerializeField] private Text _bossTxt;
        [SerializeField] private Text _statsTxt;
        [SerializeField] private Text _lootTitleTxt;
        [SerializeField] private Transform _lootListRoot;
        [SerializeField] private Button _btnTown;
        [SerializeField] private Button _btnReplay;
        [SerializeField] private Button _btnMenu;
        [SerializeField] private Button _btnQuit;

        public void Build()
        {
            RunReport rep = Application.isPlaying && GameSession.I.LastRun != null
                ? GameSession.I.LastRun
                : new RunReport { victory = true, floor = 1, roomsCleared = 7, totalRooms = 7, monstersKilled = 24, expGained = 620, goldGained = 480, startLevel = 1, endLevel = 2, elapsedTime = 245f, directorVerdict = "Cân bằng" };
            if (Application.isPlaying) GameAudio.I.PlayMusic(rep.victory ? GameMusic.Victory : GameMusic.Defeat);
            Build3DPodium(rep.victory);

            _canvas = GameUIKit.CreateCanvas("EndGameCanvas");
            var root = _canvas.transform;

            Color themeBorder = rep.victory ? GameUIKit.ColGoldBright : GameUIKit.ColDanger;
            Color themeTint   = rep.victory ? new Color(1f, 0.98f, 0.92f, 0.98f) : new Color(0.95f, 0.82f, 0.80f, 0.98f);

            var panel = GameUIKit.MakeStyledPanel("SummaryCard", root,
                rep.victory ? UIPanelStyle.Ornate : UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-640f, -410f), new Vector2(640f, 410f),
                themeTint, themeBorder);
            _summaryPanel = panel;

            // Top Crest & Headline
            _resultCrestImg = GameUIKit.MakeIcon("ResultCrest", panel.transform,
                GameUIKit.GetIcon(rep.victory ? "crown" : "skull_boss"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-28f, -66f), new Vector2(28f, -12f));

            _headlineTxt = GameUIKit.MakeText("Headline", panel.transform, "", 30, FontStyle.Bold,
                rep.victory ? GameUIKit.ColGoldBright : new Color(0.95f, 0.32f, 0.28f), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -108f), new Vector2(-24f, -62f));

            GameUIKit.MakeGothicDivider("TopDiv", panel.transform,
                new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -122f), new Vector2(0f, -104f));

            // 3 Top Reward Plaques (EXP Gained, Gold Gained, Boss Status)
            var expBadge = GameUIKit.MakeStyledPanel("ExpReward", panel.transform, UIPanelStyle.Notification,
                new Vector2(0.03f, 0.74f), new Vector2(0.33f, 0.84f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("Ic", expBadge.transform, GameUIKit.GetIcon("exp"),
                new Vector2(0.05f, 0.18f), new Vector2(0.22f, 0.82f), Vector2.zero, Vector2.zero);
            _expTxt = GameUIKit.MakeText("Txt", expBadge.transform, "", 12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.25f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero);

            var goldBadge = GameUIKit.MakeStyledPanel("GoldReward", panel.transform, UIPanelStyle.Notification,
                new Vector2(0.35f, 0.74f), new Vector2(0.65f, 0.84f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("Ic", goldBadge.transform, GameUIKit.GetIcon("gold"),
                new Vector2(0.05f, 0.18f), new Vector2(0.22f, 0.82f), Vector2.zero, Vector2.zero);
            _goldTxt = GameUIKit.MakeText("Txt", goldBadge.transform, "", 12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.25f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero);

            var bossBadge = GameUIKit.MakeStyledPanel("BossReward", panel.transform, UIPanelStyle.Notification,
                new Vector2(0.67f, 0.74f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("Ic", bossBadge.transform, GameUIKit.GetIcon("skull_boss"),
                new Vector2(0.05f, 0.18f), new Vector2(0.22f, 0.82f), Vector2.zero, Vector2.zero);
            _bossTxt = GameUIKit.MakeText("Txt", bossBadge.transform, "", 12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.25f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero);

            // Left: Combat & Director Statistics (UI_Panel_Character)
            var left = GameUIKit.MakeStyledPanel("StatsBox", panel.transform, UIPanelStyle.Character,
                new Vector2(0.03f, 0.17f), new Vector2(0.49f, 0.72f), Vector2.zero, Vector2.zero);
            _statsTxt = GameUIKit.MakeText("StatsTxt", left.transform, "", 15, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(22f, 18f), new Vector2(-22f, -18f));

            // Right: Looted Items Obtained (UI_Panel_Inventory)
            var right = GameUIKit.MakeStyledPanel("LootBox", panel.transform, UIPanelStyle.Inventory,
                new Vector2(0.51f, 0.17f), new Vector2(0.97f, 0.72f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeIcon("LootIc", right.transform, GameUIKit.GetIcon("bag"),
                new Vector2(0.04f, 0.84f), new Vector2(0.11f, 0.94f), Vector2.zero, Vector2.zero);

            _lootTitleTxt = GameUIKit.MakeText("LootTitle", right.transform, "", 15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0.13f, 0.83f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);

            _lootListRoot = GameUIKit.MakeRect("LootRows", right.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 4 Bottom Gothic Action Buttons
            _btnTown = GameUIKit.MakeStyledButton("BtnTown", panel.transform, "VỀ THỊ TRẤN (TOWN)", 16, UIButtonStyle.Secondary,
                new Vector2(0.03f, 0.035f), new Vector2(0.26f, 0.135f), Vector2.zero, Vector2.zero, null, GameUIKit.GetIcon("anvil"));

            _btnReplay = GameUIKit.MakeStyledButton("BtnReplay", panel.transform, "CHƠI LẠI PHÓ BẢN", 16, UIButtonStyle.Primary,
                new Vector2(0.275f, 0.035f), new Vector2(0.535f, 0.135f), Vector2.zero, Vector2.zero, null, GameUIKit.GetIcon("crossed_swords"));

            _btnMenu = GameUIKit.MakeStyledButton("BtnMenu", panel.transform, "MAIN MENU", 16, UIButtonStyle.Secondary,
                new Vector2(0.55f, 0.035f), new Vector2(0.76f, 0.135f), Vector2.zero, Vector2.zero, null, GameUIKit.GetIcon("crown"));

            _btnQuit = GameUIKit.MakeStyledButton("BtnQuit", panel.transform, "THOÁT GAME", 16, UIButtonStyle.Danger,
                new Vector2(0.775f, 0.035f), new Vector2(0.97f, 0.135f), Vector2.zero, Vector2.zero, null, GameUIKit.GetIcon("skull_boss"));

            ApplyReportAndWireButtons(rep);
        }

        public void BindPrebaked()
        {
            RunReport rep = GameSession.I.LastRun ?? new RunReport();
            GameAudio.I.PlayMusic(rep.victory ? GameMusic.Victory : GameMusic.Defeat);
            ApplyReportAndWireButtons(rep);
        }

        private void ApplyReportAndWireButtons(RunReport rep)
        {
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = rep.victory ? new Color(0.08f, 0.055f, 0.03f) : new Color(0.09f, 0.025f, 0.025f);
            }
            if (_endLight != null)
                _endLight.color = rep.victory ? new Color(1f, 0.86f, 0.52f) : new Color(0.92f, 0.28f, 0.24f);
            if (_summaryPanel != null)
                _summaryPanel.color = rep.victory ? new Color(1f, 0.98f, 0.92f, 0.98f) : new Color(0.95f, 0.82f, 0.80f, 0.98f);
            if (_resultCrestImg != null)
                _resultCrestImg.sprite = GameUIKit.GetIcon(rep.victory ? "crown" : "skull_boss");

            if (_headlineTxt != null)
            {
                _headlineTxt.text = rep.victory
                    ? $"VICTORY — KHẢI HOÀN CHINH PHỤC TẦNG {rep.floor}!"
                    : $"DEFEAT — NGÃ XUỐNG TẠI HẦM NGỤC TẦNG {rep.floor}";
                _headlineTxt.color = rep.victory ? GameUIKit.ColGoldBright : new Color(0.95f, 0.32f, 0.28f);
            }

            if (_expTxt != null)
                _expTxt.text = $"KINH NGHIỆM ĐẠT ĐƯỢC\n<color=#F8DC85>+{rep.expGained} EXP</color> (Lv.{rep.startLevel} → Lv.{rep.endLevel})";
            if (_goldTxt != null)
                _goldTxt.text = $"VÀNG CHIẾN LỢI PHẨM\n<color=#F8DC85>+{rep.goldGained} Gold</color> (Tổng: {GameSession.SafeProfile.gold} G)";
            if (_bossTxt != null)
            {
                string bossStatus = rep.victory ? "<color=#68E878>ĐÃ TIÊU DIỆT CHÚA TỂ</color>" : "<color=#F06868>CHƯA HẠ GỤC BOSS</color>";
                _bossTxt.text = $"CHÚA TỂ HẦM NGỤC (BOSS)\n{bossStatus}";
            }

            int mins = Mathf.FloorToInt(rep.elapsedTime / 60f);
            int secs = Mathf.FloorToInt(rep.elapsedTime % 60f);
            if (_statsTxt != null)
            {
                _statsTxt.text =
                    $"<color=#F8DC85>BIÊN NIÊN SỬ CHIẾN ĐẤU:</color>\n\n" +
                    $"• Thời gian hoàn thành: <color=#F8DC85>{mins:00}:{secs:00}</color>\n" +
                    $"• Số khu vực vượt qua: <color=#F8DC85>{rep.roomsCleared} / {rep.totalRooms}</color>\n" +
                    $"• Quái vật tiêu diệt: <color=#F8DC85>{rep.monstersKilled}</color>\n" +
                    $"• Tổng sát thương gây ra: <color=#F8DC85>{rep.damageDealt:0}</color>\n" +
                    $"• Tổng sát thương gánh chịu: <color=#EDE0BA>{rep.damageTaken:0}</color>\n" +
                    $"• Tổng lượng hồi phục: <color=#8EE89E>{rep.healingDone:0}</color>\n" +
                    $"• Phán quyết AI Abyss Director: <color=#D9B057>{rep.directorVerdict}</color>";
            }

            if (_lootTitleTxt != null)
                _lootTitleTxt.text = $"DI VẬT & TRANG BỊ THU ĐƯỢC ({rep.lootedItems.Count}):";

            if (_lootListRoot != null)
            {
                for (int i = _lootListRoot.childCount - 1; i >= 0; i--)
                    GameUIKit.SafeDestroy(_lootListRoot.GetChild(i).gameObject);

                if (rep.lootedItems.Count == 0)
                {
                    GameUIKit.MakeText("NoLoot", _lootListRoot,
                        "Chưa thu thập được di vật nào trong lượt viễn chinh này.",
                        15, FontStyle.Italic, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                        new Vector2(0.05f, 0.1f), new Vector2(0.95f, 0.82f), Vector2.zero, Vector2.zero);
                }
                else
                {
                    int show = Mathf.Min(6, rep.lootedItems.Count);
                    for (int i = 0; i < show; i++)
                    {
                        EquipItem it = rep.lootedItems[i];
                        float top = 0.83f - i * 0.132f;
                        Color rc = GameDB.RarityColors[(int)it.rarity];
                        var row = GameUIKit.MakeStyledPanel("LootRow" + i, _lootListRoot, UIPanelStyle.Standard,
                            new Vector2(0.03f, top - 0.118f), new Vector2(0.97f, top), Vector2.zero, Vector2.zero, null, rc);

                        GameUIKit.MakeIcon("ItIc", row.transform, GameUIKit.GetSlotIcon(it.slot),
                            new Vector2(0.02f, 0.12f), new Vector2(0.11f, 0.88f), Vector2.zero, Vector2.zero);

                        GameUIKit.MakeText("Txt", row.transform,
                            $"[{GameDB.RarityNames[(int)it.rarity]}] {it.name} — <color=#EDE0BA>{it.Summary()}</color>",
                            13, FontStyle.Bold, rc, TextAnchor.MiddleLeft,
                            new Vector2(0.13f, 0f), new Vector2(0.98f, 1f), Vector2.zero, Vector2.zero);
                    }
                }
            }

            if (_btnReplay != null)
            {
                var rLbl = _btnReplay.transform.Find("Label")?.GetComponent<Text>();
                if (rLbl != null) rLbl.text = rep.victory ? $"TIẾP TỤC TẦNG {rep.floor + 1}" : "CHƠI LẠI PHÓ BẢN";
            }

            if (Application.isPlaying)
            {
                GameUIKit.RebindButton(_btnTown, () => GameSession.GoToScene("Town"));
                GameUIKit.RebindButton(_btnReplay, () =>
                {
                    if (rep.victory)
                    {
                        GameSession.I.Profile.selectedFloor = rep.floor + 1;
                        GameSession.I.SaveProfile();
                    }
                    GameSession.GoToScene("Dungeon");
                });
                GameUIKit.RebindButton(_btnMenu, () => GameSession.GoToScene("MainMenu"));
                GameUIKit.RebindButton(_btnQuit, () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });
            }
        }

        private void Build3DPodium(bool victory)
        {
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = victory ? new Color(0.08f, 0.055f, 0.03f) : new Color(0.09f, 0.025f, 0.025f);
                Camera.main.transform.position = new Vector3(0f, 2.2f, -6.5f);
                Camera.main.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
            }
            var l = new GameObject("EndLight").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.position = new Vector3(0f, 4f, -3f);
            l.type = LightType.Point;
            l.range = 16f;
            l.intensity = 2.4f;
            l.color = victory ? new Color(1f, 0.86f, 0.52f) : new Color(0.92f, 0.28f, 0.24f);
            _endLight = l;
        }
    }
}
