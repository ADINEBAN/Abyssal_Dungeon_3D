using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// Redesigned Ancient Gothic Dark Fantasy Dungeon HUD:
    /// - Top-Left Party Panel (up to 4 hunters: Avatar, Name/Class/Level, Crimson HP + Sapphire MP bars, Alive/Downed/Dead & Party Status)
    /// - Top-Center Animated Quest Notification (Antique Bronze-Gold frame, dynamic icon, title + description, smooth fade/slide) + 3-Phase Boss Bar
    /// - Top-Right Ornate Gothic Minimap (Fog-of-War explored/unexplored rooms, corridors, locked/open doors, boss/treasure/objective markers, clickable to expand [M])
    /// - Right-Side Gothic Menu ([I] Hành Trang & Build, [M] Bản Đồ Chiến Thuật, [K] Kỹ Năng, [Esc] Tạm Dừng)
    /// - Bottom-Left Player Status (Portrait + Level badge, Class, Gold plaque, Crimson HP + Gold Shield edge, Sapphire MP, Emerald Stamina, EXP)
    /// - Bottom-Center Skill Hotbar (LMB, RMB/X, Q/1, 2/Z, E/3, R/4 with Radial360 cooldowns, Insufficient-Mana state, Ready pulse, Space Dodge, H Potion)
    /// </summary>
    public class DungeonHUDView : MonoBehaviour
    {
        private static Sprite _whiteFillSprite;

        private RectTransform _hpFill, _shieldFill, _mpFill, _staFill, _expFill;
        private Text _hpTxt, _mpTxt, _staTxt, _expTxt, _heroMetaTxt, _goldTxt, _levelBadgeTxt, _statusTxt;

        // Skill Hotbar (4 Class Skills + Basic/Heavy + Dodge + Potion)
        private readonly Image[] _skillIcons = new Image[4];
        private readonly Image[] _skillCdOverlays = new Image[4];
        private readonly Image[] _skillOomOverlays = new Image[4];
        private readonly Image[] _skillReadyGlows = new Image[4];
        private readonly Text[] _skillCdTexts = new Text[4];
        private readonly Text[] _skillRankTexts = new Text[4];
        private readonly Text[] _skillCostTexts = new Text[4];
        private readonly bool[] _skillWasOnCd = new bool[4];
        private readonly float[] _skillReadyFlash = new float[4];

        private Image _basicWpnCdOverlay, _heavyWpnCdOverlay, _heavyOomOverlay, _jumpCdOverlay, _jumpOomOverlay, _dodgeCdOverlay, _potionCdOverlay;
        private Text _basicWpnCdTxt, _basicWpnComboTxt, _heavyWpnCdTxt;
        private Text _jumpCdTxt, _dodgeCdTxt, _potionCountTxt, _potionCdTxt;
        private Image _bowLockActiveGlow, _bowLockIcon;
        private Text _bowLockStatusTxt;
        private GameObject _bowCycleTargetBtn;

        // Party Panel (up to 4 members with HP + MP + Alive/Dead + Role status)
        private Transform _partyListRoot;
        private Text _partyStatusTagTxt;
        private struct PartyMemberWidget
        {
            public Image portrait;
            public RectTransform hpFill;
            public RectTransform mpFill;
            public Text nameTxt;
            public Text statusTxt;
            public Text hpTxt;
        }
        private readonly List<PartyMemberWidget> _partyWidgets = new List<PartyMemberWidget>();

        // Animated Quest Notification + Banner + Interact + Loot
        private RectTransform _questRect;
        private CanvasGroup _questCg;
        private Image _questIconImg;
        private Text _objectiveTxt, _directorTxt;
        private string _lastObjectiveStr = "";
        private float _questAnimTimer;

        private RectTransform _bannerRect;
        private CanvasGroup _bannerCg;
        private GameObject _bannerBox, _interactBox, _lootBox;
        private Text _bannerTxt, _interactTxt, _lootFeedTxt;

        // Boss UI
        private GameObject _bossPanel;
        private RectTransform _bossHpFill;
        private Text _bossTitleTxt, _bossSkillTxt;

        // Minimap (256x256 Hand-Inked Antique Parchment Catacomb Map + Compass Rose + Portcullis/Boss/Treasure Sigils)
        private Texture2D _mapTex;
        private Color32[] _mapPixels;
        private Color32[] _mapBasePixels;
        private const int MapSize = 256;
        private float _mapRefreshTimer;

        // 1v1 PvP Arena HUD (VS Scoreboard, Countdown & Match-Over Rematch Modal)
        private GameObject _pvpScoreboardRoot;
        private Image _pvpP0Portrait, _pvpP1Portrait;
        private Text _pvpP0NameTxt, _pvpP1NameTxt, _pvpP0HpTxt, _pvpP1HpTxt;
        private RectTransform _pvpP0HpFill, _pvpP1HpFill;
        private Text _pvpRoundTxt, _pvpScoreTxt, _pvpTimerTxt;
        private GameObject _pvpCountdownBox;
        private Text _pvpCountdownTxt;
        private GameObject _pvpMatchOverModal;
        private Text _pvpResultTitleTxt, _pvpResultSubTxt;

        // Modals
        private GameObject _charModal;
        private GameObject _skillsModal;
        private GameObject _pauseModal;
        private GameObject _settingsModal;
        private GameObject _fullMapModal;
        private readonly List<string> _lootLogs = new List<string>();
        private float _lootLogTimer;

        private static Sprite GetWhiteFillSprite()
        {
            if (_whiteFillSprite != null) return _whiteFillSprite;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var cols = new Color32[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
            tex.SetPixels32(cols);
            tex.Apply(false, false);
            _whiteFillSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            return _whiteFillSprite;
        }

        public void Build()
        {
            var canvas = GameUIKit.CreateCanvas("DungeonHUDCanvas");
            var root = canvas.transform;
            ScreenCombatFeedbackUI.Attach(root);

            Color panelUmberTint = new Color(0.96f, 0.90f, 0.84f, 0.96f);
            Color hpCrimson = new Color(0.76f, 0.14f, 0.15f, 1f);
            Color mpSapphire = new Color(0.15f, 0.43f, 0.84f, 1f);
            Color staEmerald = new Color(0.23f, 0.62f, 0.33f, 1f);
            Color expGold = new Color(0.80f, 0.60f, 0.22f, 1f);

            bool isPvpDuel = GameSession.I != null && GameSession.I.IsPvpDuelMode;

            // =========================================================================
            // 1. TOP-CENTER: QUEST NOTIFICATION (Animated Bronze-Gold Gothic Frame)
            // =========================================================================
            var objBox = GameUIKit.MakeStyledPanel("HUD_QuestNotification", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-396f, -100f), new Vector2(396f, -12f),
                panelUmberTint, GameUIKit.ColGold);
            _questRect = objBox.rectTransform;
            _questCg = objBox.gameObject.AddComponent<CanvasGroup>();
            _questCg.alpha = 1f;
            if (isPvpDuel) objBox.gameObject.SetActive(false);

            _questIconImg = GameUIKit.MakeIcon("QuestIcon", objBox.transform, GameUIKit.GetIcon("crown"),
                new Vector2(0f, 0.22f), new Vector2(0f, 0.78f), new Vector2(18f, 0f), new Vector2(56f, 0f));

            _objectiveTxt = GameUIKit.MakeText("QuestTitle", objBox.transform, "TIẾN VÀO ĐẠI THÁNH ĐƯỜNG VỰC THẲM", 15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.48f), new Vector2(1f, 0.84f), new Vector2(64f, 0f), new Vector2(-64f, 0f));

            _directorTxt = GameUIKit.MakeText("QuestDesc", objBox.transform, "Khám phá các khu vực hầm ngục, thu thập cổ vật và tiêu diệt Abyssal Knight.", 12, FontStyle.Italic, GameUIKit.ColParchment, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.15f), new Vector2(1f, 0.47f), new Vector2(64f, 0f), new Vector2(-64f, 0f));

            // 2. Boss 3-Phase Health Bar (Engraved Dark Bronze & Blood-Crimson Frame below Quest Notification)
            var bossImg = GameUIKit.MakeStyledPanel("BossHealthPanel", root, UIPanelStyle.Ornate,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-436f, -196f), new Vector2(436f, -106f),
                new Color(1f, 0.90f, 0.86f, 0.98f), GameUIKit.ColDanger);
            _bossPanel = bossImg.gameObject;

            GameUIKit.MakeIcon("BossSkull", bossImg.transform, GameUIKit.GetIcon("skull_boss"),
                new Vector2(0f, 0.48f), new Vector2(0f, 0.85f), new Vector2(18f, 0f), new Vector2(54f, 0f));

            _bossTitleTxt = GameUIKit.MakeText("BossTitle", bossImg.transform, "ABYSSAL KNIGHT — PHASE 1", 15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.48f), new Vector2(0.62f, 0.86f), new Vector2(62f, 0f), Vector2.zero);

            _bossSkillTxt = GameUIKit.MakeText("BossSkill", bossImg.transform, "", 13, FontStyle.Bold, new Color(1f, 0.55f, 0.48f), TextAnchor.MiddleRight,
                new Vector2(0.52f, 0.48f), new Vector2(1f, 0.86f), Vector2.zero, new Vector2(-20f, 0f));

            var bossBar = GameUIKit.MakeBar("BossHpBar", bossImg.transform, hpCrimson,
                new Vector2(0.028f, 0.16f), new Vector2(0.972f, 0.45f), Vector2.zero, Vector2.zero);
            _bossHpFill = bossBar.fill;

            for (int pTick = 1; pTick <= 2; pTick++)
            {
                float nx = pTick / 3f;
                var tick = GameUIKit.MakeRect("PhaseTick_" + pTick, bossBar.bg.transform,
                    new Vector2(nx, 0f), new Vector2(nx, 1f), new Vector2(-1.5f, 2f), new Vector2(1.5f, -2f));
                tick.gameObject.AddComponent<Image>().color = GameUIKit.ColGoldBright;
            }
            _bossPanel.SetActive(false);

            // =========================================================================
            // 3. TOP-LEFT: PARTY PANEL (Up to 4 Players, Avatar, Class, Lv, HP + MP, Status)
            // =========================================================================
            var partyBox = GameUIKit.MakeStyledPanel("HUD_PartyPanel", root, UIPanelStyle.Lobby,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -366f), new Vector2(372f, -12f),
                panelUmberTint, GameUIKit.ColBronze);

            GameUIKit.MakeIcon("PartyIc", partyBox.transform, GameUIKit.GetIcon("shield"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -42f), new Vector2(38f, -20f));

            GameUIKit.MakeText("PartyHeader", partyBox.transform, "TỔ ĐỘI THỢ SĂN", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.60f, 1f), new Vector2(44f, -44f), new Vector2(0f, -18f));

            _partyStatusTagTxt = GameUIKit.MakeText("PartyStatusTag", partyBox.transform, "CO-OP 4/4", 11, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleRight,
                new Vector2(0.56f, 1f), new Vector2(1f, 1f), new Vector2(0f, -44f), new Vector2(-18f, -18f));

            _partyListRoot = GameUIKit.MakeRect("Members", partyBox.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(14f, 14f), new Vector2(-14f, -48f));
            if (isPvpDuel) partyBox.gameObject.SetActive(false);

            // =========================================================================
            // 4. TOP-RIGHT: ANTIQUE PARCHMENT CATACOMB MINIMAP + 4-BUTTON RIGHT-SIDE MENU
            // =========================================================================
            var mapFrame = GameUIKit.MakeStyledPanel("HUD_MinimapPanel", root, UIPanelStyle.Ornate,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-266f, -278f), new Vector2(-18f, -12f),
                panelUmberTint, GameUIKit.ColGold);

            var mapTitleTxt = GameUIKit.MakeText("MapTitle", mapFrame.transform, $"BẢN ĐỒ HẦM NGỤC • TẦNG {GameSession.I.Profile.selectedFloor}", 11, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -38f), new Vector2(-14f, -15f));
            mapTitleTxt.resizeTextForBestFit = true;
            mapTitleTxt.resizeTextMinSize = 9;
            mapTitleTxt.resizeTextMaxSize = 11;

            var rawGo = GameUIKit.MakeRect("Radar", mapFrame.transform, Vector2.zero, Vector2.one, new Vector2(16f, 34f), new Vector2(-16f, -40f));
            var rawImg = rawGo.gameObject.AddComponent<RawImage>();
            _mapTex = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _mapPixels = new Color32[MapSize * MapSize];
            BuildAntiqueParchmentBackdrop();
            rawImg.texture = _mapTex;

            var radarOutline = rawGo.gameObject.AddComponent<Outline>();
            radarOutline.effectColor = new Color(0.32f, 0.22f, 0.11f, 0.92f);
            radarOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Carved antique bronze compass rose cardinal markings tucked along the parchment rim
            Color compassCol = new Color(0.86f, 0.72f, 0.42f, 0.85f);
            var nLbl = GameUIKit.MakeText("CompN", rawGo, "B", 10, FontStyle.Bold, compassCol, TextAnchor.UpperCenter,
                new Vector2(0.4f, 0.88f), new Vector2(0.6f, 1f), new Vector2(0f, 0f), new Vector2(0f, -2f));
            nLbl.raycastTarget = false;
            var sLbl = GameUIKit.MakeText("CompS", rawGo, "N", 10, FontStyle.Bold, compassCol, TextAnchor.LowerCenter,
                new Vector2(0.4f, 0f), new Vector2(0.6f, 0.12f), new Vector2(0f, 2f), new Vector2(0f, 0f));
            sLbl.raycastTarget = false;
            var wLbl = GameUIKit.MakeText("CompW", rawGo, "T", 10, FontStyle.Bold, compassCol, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.42f), new Vector2(0.12f, 0.58f), new Vector2(4f, 0f), new Vector2(0f, 0f));
            wLbl.raycastTarget = false;
            var eLbl = GameUIKit.MakeText("CompE", rawGo, "Đ", 10, FontStyle.Bold, compassCol, TextAnchor.MiddleRight,
                new Vector2(0.88f, 0.42f), new Vector2(1f, 0.58f), new Vector2(0f, 0f), new Vector2(-4f, 0f));
            eLbl.raycastTarget = false;

            // Click minimap directly to expand into Tactical Map [M]
            var mapExpandBtn = rawGo.gameObject.AddComponent<Button>();
            mapExpandBtn.targetGraphic = rawImg;
            mapExpandBtn.onClick.AddListener(() => { GameAudio.I?.PlaySfx(GameSfx.Click, 0.5f); ToggleFullMapModal(); });

            var mapHintTxt = GameUIKit.MakeText("MapHint", mapFrame.transform, "Vàng: Bạn • Đỏ: Khóa • [M]", 10, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 14f), new Vector2(-14f, 32f));
            mapHintTxt.resizeTextForBestFit = true;
            mapHintTxt.resizeTextMinSize = 8;
            mapHintTxt.resizeTextMaxSize = 10;

            // Right-Side Menu (4 Forged Medieval Plaques directly below Minimap — shifted to top-right in 1v1 PvP)
            if (isPvpDuel) mapFrame.gameObject.SetActive(false);
            var rightMenu = GameUIKit.MakeRect("HUD_RightMenuPanel", root,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                isPvpDuel ? new Vector2(-266f, -186f) : new Vector2(-266f, -456f),
                isPvpDuel ? new Vector2(-18f, -14f) : new Vector2(-18f, -284f));

            GameUIKit.MakeStyledButton("BtnInv", rightMenu, "Hành Trang & Build [I]", 12, UIButtonStyle.Primary,
                new Vector2(0f, 0.76f), new Vector2(1f, 1.00f), Vector2.zero, Vector2.zero,
                ToggleCharacterModal, GameUIKit.GetIcon("bag"));

            GameUIKit.MakeStyledButton("BtnFullMap", rightMenu, "Bản Đồ Chiến Thuật [M]", 12, UIButtonStyle.Secondary,
                new Vector2(0f, 0.51f), new Vector2(1f, 0.74f), Vector2.zero, Vector2.zero,
                ToggleFullMapModal, GameUIKit.GetIcon("portal"));

            GameUIKit.MakeStyledButton("BtnSkills", rightMenu, "Kỹ Năng [K]", 12, UIButtonStyle.Secondary,
                new Vector2(0f, 0.26f), new Vector2(1f, 0.49f), Vector2.zero, Vector2.zero,
                ToggleSkillsModal, GameUIKit.GetIcon("skill_tree"));

            GameUIKit.MakeStyledButton("BtnPause", rightMenu, "Tạm Dừng [Esc]", 12, UIButtonStyle.Secondary,
                new Vector2(0f, 0.00f), new Vector2(1f, 0.24f), Vector2.zero, Vector2.zero,
                TogglePauseModal, GameUIKit.GetIcon("settings"));

            if (isPvpDuel)
                BuildPvpDuelHudOverlays(root, panelUmberTint, hpCrimson);

            // =========================================================================
            // 5. CENTER CROSSHAIR + ANIMATED BANNER TOAST + INTERACT PROMPT + LOOT FEED
            // =========================================================================
            var ch = GameUIKit.MakeRect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-3.5f, -3.5f), new Vector2(3.5f, 3.5f));
            var chImg = ch.gameObject.AddComponent<Image>();
            chImg.color = new Color(0.95f, 0.84f, 0.52f, 0.60f);
            chImg.raycastTarget = false;

            var banImg = GameUIKit.MakeStyledPanel("Banner", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.76f), new Vector2(-440f, -30f), new Vector2(440f, 30f),
                panelUmberTint, GameUIKit.ColGoldBright);
            banImg.raycastTarget = false;
            _bannerBox = banImg.gameObject;
            _bannerRect = banImg.rectTransform;
            _bannerCg = _bannerBox.AddComponent<CanvasGroup>();
            _bannerCg.blocksRaycasts = false;
            _bannerTxt = GameUIKit.MakeText("Txt", banImg.transform, "", 16, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(26f, 12f), new Vector2(-26f, -12f));
            _bannerTxt.raycastTarget = false;
            _bannerBox.SetActive(false);

            var intImg = GameUIKit.MakeStyledPanel("InteractPrompt", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 0.23f), new Vector2(0.5f, 0.23f), new Vector2(-280f, -26f), new Vector2(280f, 26f),
                panelUmberTint, GameUIKit.ColGoldBright);
            intImg.raycastTarget = false;
            _interactBox = intImg.gameObject;
            _interactTxt = GameUIKit.MakeText("Txt", intImg.transform, "[F] Tương tác", 14, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(20f, 10f), new Vector2(-20f, -10f));
            _interactTxt.raycastTarget = false;
            _interactBox.SetActive(false);

            var lootPanel = GameUIKit.MakeStyledPanel("LootNotificationPanel", root, UIPanelStyle.Notification,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-470f, 150f), new Vector2(-18f, 286f),
                panelUmberTint, GameUIKit.ColBronze);
            lootPanel.raycastTarget = false;
            _lootBox = lootPanel.gameObject;
            _lootFeedTxt = GameUIKit.MakeText("LootFeed", lootPanel.transform, "", 12, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleRight,
                Vector2.zero, Vector2.one, new Vector2(18f, 14f), new Vector2(-18f, -14f));
            _lootFeedTxt.raycastTarget = false;
            _lootBox.SetActive(false);

            // =========================================================================
            // 6. BOTTOM-LEFT: PLAYER STATUS (Portrait, Class, Lv, Gold, HP, MP, Stamina, EXP)
            // =========================================================================
            var playerBox = GameUIKit.MakeStyledPanel("HUD_PlayerStatusPanel", root, UIPanelStyle.Ornate,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 16f), new Vector2(474f, 204f),
                panelUmberTint, GameUIKit.ColGold);

            ClassDef cls = GameDB.GetClass(GameSession.I.Profile.selectedClass);
            var portraitFrame = GameUIKit.MakeStyledPanel("PortraitBox", playerBox.transform, UIPanelStyle.Inventory,
                new Vector2(0f, 0.24f), new Vector2(0f, 0.88f), new Vector2(16f, 0f), new Vector2(102f, 0f),
                null, GameUIKit.ColGold);
            Sprite clsIcon = GameUIKit.GetClassIcon(cls.id);
            if (clsIcon != null)
            {
                GameUIKit.MakeIcon("ClsIcon", portraitFrame.transform, clsIcon,
                    new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero);
            }

            // Engraved Level Medallion tucked neatly at bottom-right of portrait
            var lvBadge = GameUIKit.MakePanel("LvBadge", portraitFrame.transform,
                new Vector2(0.46f, 0.02f), new Vector2(0.98f, 0.28f), Vector2.zero, Vector2.zero,
                new Color(0.08f, 0.06f, 0.05f, 0.96f), GameUIKit.ColGoldBright);
            _levelBadgeTxt = GameUIKit.MakeText("LvTxt", lvBadge.transform, "Lv.1", 10, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _heroMetaTxt = GameUIKit.MakeText("HeroMeta", playerBox.transform, "", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.72f), new Vector2(0.68f, 0.89f), new Vector2(110f, 0f), Vector2.zero);

            // Dedicated Gold Plaque with Gold Coin Icon
            GameUIKit.MakeIcon("GoldIc", playerBox.transform, GameUIKit.GetIcon("gold"),
                new Vector2(0.69f, 0.73f), new Vector2(0.75f, 0.88f), Vector2.zero, Vector2.zero);
            _goldTxt = GameUIKit.MakeText("GoldTxt", playerBox.transform, "0 G", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleRight,
                new Vector2(0.74f, 0.72f), new Vector2(1f, 0.89f), Vector2.zero, new Vector2(-18f, 0f));

            // HP Bar (Crimson Red) + Top-Edge Gold Shield Strip (never obscures HP text!)
            var hpBar = GameUIKit.MakeBar("HpBar", playerBox.transform, hpCrimson,
                new Vector2(0f, 0.53f), new Vector2(1f, 0.70f), new Vector2(110f, 0f), new Vector2(-18f, 0f), 11);
            _hpFill = hpBar.fill;
            _hpTxt = hpBar.label;

            _shieldFill = GameUIKit.MakeRect("ShieldStrip", hpBar.bg.transform, new Vector2(0f, 0.74f), new Vector2(0f, 1f), new Vector2(4f, 0f), new Vector2(-4f, -2f));
            var shImg = _shieldFill.gameObject.AddComponent<Image>();
            shImg.color = new Color(0.96f, 0.85f, 0.48f, 0.92f);
            shImg.raycastTarget = false;
            hpBar.label.transform.SetAsLastSibling();

            // MP Bar (Sapphire Blue)
            var mpBar = GameUIKit.MakeBar("MpBar", playerBox.transform, mpSapphire,
                new Vector2(0f, 0.37f), new Vector2(1f, 0.51f), new Vector2(110f, 0f), new Vector2(-18f, 0f), 11);
            _mpFill = mpBar.fill;
            _mpTxt = mpBar.label;

            // Stamina Bar (Emerald Green)
            var staBar = GameUIKit.MakeBar("StaBar", playerBox.transform, staEmerald,
                new Vector2(0f, 0.22f), new Vector2(1f, 0.35f), new Vector2(110f, 0f), new Vector2(-18f, 0f), 11);
            _staFill = staBar.fill;
            _staTxt = staBar.label;

            // EXP Bar (Antique Gold)
            var expBar = GameUIKit.MakeBar("ExpBar", playerBox.transform, expGold,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.20f), new Vector2(16f, 0f), new Vector2(-18f, 0f), 10);
            _expFill = expBar.fill;
            _expTxt = expBar.label;

            _statusTxt = GameUIKit.MakeText("Statuses", root, "", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 208f), new Vector2(540f, 234f));

            // =========================================================================
            // 7. BOTTOM-CENTER: SKILL HOTBAR (LMB, RMB/X, Q/1, 2/Z, E/3, R/4, Shift, Space, H)
            // =========================================================================
            var skillBox = GameUIKit.MakeStyledPanel("HUD_SkillHotbarPanel", root, UIPanelStyle.Ornate,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-452f, 16f), new Vector2(508f, 128f),
                panelUmberTint, GameUIKit.ColGold);

            GameUIKit.GetWeaponSkillNames(cls.id, out string basicWpnName, out string heavyWpnName);
            const float slotW = 0.099f;
            const float slotStep = 0.1072f;
            const float startX = 0.018f;
            Sprite radialSp = GetWhiteFillSprite();

            // Slot 0: [LMB] Weapon Basic Attack
            {
                float x0 = startX;
                var wpnBasicBtn = GameUIKit.MakeStyledButton("WpnBasicSlot", skillBox.transform, "", 12, UIButtonStyle.Secondary,
                    new Vector2(x0, 0.13f), new Vector2(x0 + slotW, 0.87f), Vector2.zero, Vector2.zero, () =>
                    {
                        var inp = DungeonWorldBuilder.Instance?.LocalHero?.GetComponent<HeroPlayerInput>();
                        inp?.TriggerBasicAttackFromUI();
                    });

                GameUIKit.MakeIcon("WpnBasicIcon", wpnBasicBtn.transform, GameUIKit.GetWeaponAttackIcon(cls.id, false),
                    new Vector2(0.18f, 0.24f), new Vector2(0.82f, 0.78f), Vector2.zero, Vector2.zero,
                    new Color(1f, 1f, 1f, 0.96f));

                GameUIKit.MakeText("Key", wpnBasicBtn.transform, "LMB", 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                    Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));
                _basicWpnComboTxt = GameUIKit.MakeText("Combo", wpnBasicBtn.transform, "Đòn 1", 8, FontStyle.Bold, new Color(0.98f, 0.84f, 0.48f), TextAnchor.UpperRight,
                    Vector2.zero, Vector2.one, new Vector2(7f, 5f), new Vector2(-8f, -6f));
                GameUIKit.MakeText("Name", wpnBasicBtn.transform, basicWpnName, 9, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerCenter,
                    Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -5f));

                _basicWpnCdOverlay = MakeRadialCooldownOverlay(wpnBasicBtn.transform, radialSp, out _basicWpnCdTxt, 15);
            }

            // Slot 1: [RMB / X] Weapon Heavy Technique (20 Stamina)
            {
                float x1 = startX + slotStep;
                var wpnHeavyBtn = GameUIKit.MakeStyledButton("WpnHeavySlot", skillBox.transform, "", 12, UIButtonStyle.Primary,
                    new Vector2(x1, 0.13f), new Vector2(x1 + slotW, 0.87f), Vector2.zero, Vector2.zero, () =>
                    {
                        var inp = DungeonWorldBuilder.Instance?.LocalHero?.GetComponent<HeroPlayerInput>();
                        inp?.TriggerHeavyAttackFromUI();
                    });

                GameUIKit.MakeIcon("WpnHeavyIcon", wpnHeavyBtn.transform, GameUIKit.GetWeaponAttackIcon(cls.id, true),
                    new Vector2(0.18f, 0.24f), new Vector2(0.82f, 0.78f), Vector2.zero, Vector2.zero,
                    new Color(1f, 1f, 1f, 0.96f));

                GameUIKit.MakeText("Key", wpnHeavyBtn.transform, "RMB/X", 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                    Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));
                GameUIKit.MakeText("Cost", wpnHeavyBtn.transform, "20TL", 8, FontStyle.Bold, new Color(0.55f, 0.94f, 0.64f), TextAnchor.UpperRight,
                    Vector2.zero, Vector2.one, new Vector2(7f, 5f), new Vector2(-8f, -6f));
                GameUIKit.MakeText("Name", wpnHeavyBtn.transform, heavyWpnName, 9, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerCenter,
                    Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -5f));

                _heavyOomOverlay = MakeTintOverlay("LowStaOverlay", wpnHeavyBtn.transform, new Color(0.08f, 0.14f, 0.12f, 0.56f));
                _heavyWpnCdOverlay = MakeRadialCooldownOverlay(wpnHeavyBtn.transform, radialSp, out _heavyWpnCdTxt, 16);
            }

            // Slots 2..5: Class Active & Ultimate Skills (Accurate Hotkeys: Q/1, 2/Z, E/3, R/4)
            string[] hotkeys = { "Q / 1", "2 / Z", "E / 3", "R / 4" };
            for (int s = 0; s < 4; s++)
            {
                int slot = s;
                SkillDef sk = cls.skills[s];
                bool isUlt = sk.ultimate || s == 3;
                float xMin = startX + (s + 2) * slotStep;

                var btn = GameUIKit.MakeStyledButton("SkSlot" + s, skillBox.transform, "", 12,
                    isUlt ? UIButtonStyle.Primary : UIButtonStyle.Secondary,
                    new Vector2(xMin, 0.13f), new Vector2(xMin + slotW, 0.87f), Vector2.zero, Vector2.zero, () =>
                    {
                        var inp = DungeonWorldBuilder.Instance?.LocalHero?.GetComponent<HeroPlayerInput>();
                        inp?.TriggerSkillFromUIOrKey(slot);
                    });

                // Subtle antique-gold ready-pulse highlight border
                var readyRt = GameUIKit.MakeRect("ReadyGlow", btn.transform, Vector2.zero, Vector2.one, new Vector2(-2f, -2f), new Vector2(2f, 2f));
                var readyImg = readyRt.gameObject.AddComponent<Image>();
                readyImg.color = new Color(0.98f, 0.85f, 0.45f, 0f);
                readyImg.raycastTarget = false;
                var readyOl = readyRt.gameObject.AddComponent<Outline>();
                readyOl.effectColor = new Color(1f, 0.88f, 0.48f, 0.85f);
                readyOl.effectDistance = new Vector2(2f, -2f);
                _skillReadyGlows[s] = readyImg;

                _skillIcons[s] = GameUIKit.MakeIcon("SkIcon", btn.transform, GameUIKit.GetSkillIcon(sk),
                    new Vector2(0.18f, 0.25f), new Vector2(0.82f, 0.77f), Vector2.zero, Vector2.zero,
                    new Color(1f, 1f, 1f, 0.96f));

                GameUIKit.MakeText("Key", btn.transform, hotkeys[s], 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                    Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));

                _skillRankTexts[s] = GameUIKit.MakeText("Rank", btn.transform, "Lv.1", 8, FontStyle.Bold, new Color(0.70f, 0.94f, 0.74f), TextAnchor.UpperRight,
                    Vector2.zero, Vector2.one, new Vector2(7f, 5f), new Vector2(-8f, -6f));

                GameUIKit.MakeText("Name", btn.transform, sk.name, 8, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerLeft,
                    Vector2.zero, Vector2.one, new Vector2(8f, 6f), new Vector2(-34f, -5f));

                _skillCostTexts[s] = GameUIKit.MakeText("Cost", btn.transform, $"{sk.mana:0}MP", 8, FontStyle.Bold, new Color(0.54f, 0.84f, 1f), TextAnchor.LowerRight,
                    Vector2.zero, Vector2.one, new Vector2(7f, 6f), new Vector2(-8f, -5f));

                // Insufficient Mana Overlay (deep cool-indigo tint)
                _skillOomOverlays[s] = MakeTintOverlay("OomOverlay", btn.transform, new Color(0.08f, 0.14f, 0.30f, 0.62f));

                // Radial 360 Cooldown Sweep Overlay
                _skillCdOverlays[s] = MakeRadialCooldownOverlay(btn.transform, radialSp, out _skillCdTexts[s], 17);
            }

            // Slot 6: [Shift] Jump Skill Slot (leaps over traps with tucked knees)
            float xJump = startX + 6 * slotStep;
            var jumpCard = GameUIKit.MakeStyledButton("JumpSlot", skillBox.transform, "", 11, UIButtonStyle.Secondary,
                new Vector2(xJump, 0.13f), new Vector2(xJump + slotW, 0.87f), Vector2.zero, Vector2.zero, () =>
                {
                    var inp = DungeonWorldBuilder.Instance?.LocalHero?.GetComponent<HeroPlayerInput>();
                    inp?.TriggerJumpFromUI();
                });
            GameUIKit.MakeIcon("JumpIc", jumpCard.transform, GameUIKit.GetIcon("kind_Dash") ?? GameUIKit.GetIcon("dodge"),
                new Vector2(0.18f, 0.25f), new Vector2(0.82f, 0.77f), Vector2.zero, Vector2.zero, new Color(0.68f, 0.96f, 0.84f, 0.95f));
            GameUIKit.MakeText("JumpKey", jumpCard.transform, "Shift", 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));
            GameUIKit.MakeText("JumpCost", jumpCard.transform, "8TL", 8, FontStyle.Bold, new Color(0.55f, 0.94f, 0.64f), TextAnchor.UpperRight,
                Vector2.zero, Vector2.one, new Vector2(7f, 5f), new Vector2(-8f, -6f));
            GameUIKit.MakeText("JumpLbl", jumpCard.transform, "Nhảy", 9, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -5f));
            _jumpOomOverlay = MakeTintOverlay("JumpLowStaOverlay", jumpCard.transform, new Color(0.08f, 0.14f, 0.12f, 0.56f));
            _jumpCdOverlay = MakeRadialCooldownOverlay(jumpCard.transform, radialSp, out _jumpCdTxt, 15);

            // Slot 7: [Space] Dodge Slot (clean icon + non-overlapping footer)
            float xDodge = startX + 7 * slotStep;
            var dodgeCard = GameUIKit.MakeStyledButton("DodgeSlot", skillBox.transform, "", 11, UIButtonStyle.Secondary,
                new Vector2(xDodge, 0.13f), new Vector2(xDodge + slotW, 0.87f), Vector2.zero, Vector2.zero, () =>
                {
                    var inp = DungeonWorldBuilder.Instance?.LocalHero?.GetComponent<HeroPlayerInput>();
                    inp?.TriggerDodgeFromUI();
                });
            GameUIKit.MakeIcon("DodgeIc", dodgeCard.transform, GameUIKit.GetIcon("dodge"),
                new Vector2(0.18f, 0.25f), new Vector2(0.82f, 0.77f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.92f));
            GameUIKit.MakeText("DodgeKey", dodgeCard.transform, "Space", 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));
            GameUIKit.MakeText("DodgeLbl", dodgeCard.transform, "Né Đòn", 9, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -5f));
            _dodgeCdOverlay = MakeRadialCooldownOverlay(dodgeCard.transform, radialSp, out _dodgeCdTxt, 16);

            // Slot 8: [H] Consumable Health Potion Slot (clear icon + golden count badge + cooldown sweep)
            float xPot = startX + 8 * slotStep;
            var potBtn = GameUIKit.MakeStyledButton("PotionSlot", skillBox.transform, "", 11, UIButtonStyle.Danger,
                new Vector2(xPot, 0.13f), new Vector2(xPot + slotW, 0.87f), Vector2.zero, Vector2.zero, () =>
                {
                    var inp = DungeonWorldBuilder.Instance?.LocalHero?.GetComponent<HeroPlayerInput>();
                    inp?.TryUseHealthPotion();
                });
            GameUIKit.MakeIcon("PotIc", potBtn.transform, GameUIKit.GetIcon("potion"),
                new Vector2(0.18f, 0.24f), new Vector2(0.82f, 0.77f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.95f));
            GameUIKit.MakeText("PotKey", potBtn.transform, "H", 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));
            GameUIKit.MakeText("PotLbl", potBtn.transform, "Bình Máu", 8, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -5f));
            _potionCountTxt = GameUIKit.MakeText("PotCount", potBtn.transform, "x5", 10, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperRight,
                Vector2.zero, Vector2.one, new Vector2(7f, 5f), new Vector2(-8f, -6f));
            _potionCdOverlay = MakeRadialCooldownOverlay(potBtn.transform, radialSp, out _potionCdTxt, 16);

            GameUIKit.MakeText("ControlHint", root,
                "WASD: Di chuyển | LMB: Liên kích | RMB/X: Phá Giáp | Shift: Nhảy | Space: Né | Tab: Khóa mục tiêu | Q, 2/Z, E, R: Kỹ năng | H: Bình máu | I / K / M",
                11, FontStyle.Normal, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-470f, 130f), new Vector2(510f, 150f));

            // Dedicated Target Lock HUD Button for all Ranged / Marksman / Caster classes (Ranger, Mage, Druid, Warlock)
            if (CameraTargetLockSystem.IsRangedLockClass(cls))
            {
                var lockBox = GameUIKit.MakeStyledPanel("HUD_RangedTargetLockPanel", root, UIPanelStyle.Ornate,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(518f, 16f), new Vector2(624f, 128f),
                    panelUmberTint, GameUIKit.ColGold);

                var lockBtn = GameUIKit.MakeStyledButton("RangedTargetLockBtn", lockBox.transform, "", 11, UIButtonStyle.Secondary,
                    new Vector2(0.11f, 0.13f), new Vector2(0.89f, 0.87f), Vector2.zero, Vector2.zero, () =>
                    {
                        var heroUnit = DungeonWorldBuilder.Instance?.LocalHero;
                        if (heroUnit != null && !heroUnit.IsDead)
                            CameraTargetLockSystem.Ensure(heroUnit).ToggleLockOn(showEmptyFeedback: true);
                    });

                var glowRt = GameUIKit.MakeRect("LockActiveGlow", lockBtn.transform, Vector2.zero, Vector2.one, new Vector2(-2f, -2f), new Vector2(2f, 2f));
                _bowLockActiveGlow = glowRt.gameObject.AddComponent<Image>();
                _bowLockActiveGlow.color = new Color(1f, 0.22f, 0.18f, 0f);
                _bowLockActiveGlow.raycastTarget = false;
                var glowOl = glowRt.gameObject.AddComponent<Outline>();
                glowOl.effectColor = new Color(1f, 0.28f, 0.22f, 0.92f);
                glowOl.effectDistance = new Vector2(2f, -2f);
                _bowLockActiveGlow.gameObject.SetActive(false);

                _bowLockIcon = GameUIKit.MakeIcon("LockCrosshairIc", lockBtn.transform, CameraTargetLockSystem.GetReticleIconSprite(),
                    new Vector2(0.18f, 0.25f), new Vector2(0.82f, 0.80f), Vector2.zero, Vector2.zero,
                    new Color(0.96f, 0.88f, 0.68f, 0.96f));

                GameUIKit.MakeText("LockKey", lockBtn.transform, "Tab", 9, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                    Vector2.zero, Vector2.one, new Vector2(8f, 5f), new Vector2(-7f, -6f));

                _bowLockStatusTxt = GameUIKit.MakeText("LockLbl", lockBtn.transform, "Khóa Địch", 9, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.LowerCenter,
                    Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -5f));

                // Compact Target Cycle button ([~] Đổi mục tiêu) shown cleanly above Target Lock while active
                var cycleBtn = GameUIKit.MakeStyledButton("RangedCycleTargetBtn", root, "[~] Đổi Mục Tiêu", 10, UIButtonStyle.Secondary,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(518f, 132f), new Vector2(624f, 160f), () =>
                    {
                        var ls = CameraTargetLockSystem.Instance;
                        if (ls != null && ls.IsLocked) ls.CycleTarget(1);
                    });
                _bowCycleTargetBtn = cycleBtn.gameObject;
                _bowCycleTargetBtn.SetActive(false);
            }

            // Modals (Preserve all existing modals + new dedicated Skills [K] modal)
            _settingsModal = GameUIKit.BuildSettingsModal(root);
            _charModal = GameUIKit.BuildCharacterSheetModal(root, () => DungeonWorldBuilder.Instance?.LocalHero, SyncCursorLockState);
            _skillsModal = DungeonOverlayPanelsUI.BuildSkillTreeQuickModal(root, () => DungeonWorldBuilder.Instance?.LocalHero, SyncCursorLockState);
            _fullMapModal = DungeonOverlayPanelsUI.BuildFullDungeonMapModal(root, SyncCursorLockState);
            _pauseModal = BuildPauseModal(root);

            HeroPlayerInput.OnToggleInventory = ToggleCharacterModal;
            HeroPlayerInput.OnToggleSkills = ToggleSkillsModal;
            HeroPlayerInput.OnTogglePause = TogglePauseModal;

            if (DungeonWorldBuilder.Instance != null)
            {
                DungeonWorldBuilder.Instance.OnLootNotification += msg =>
                {
                    _lootLogs.Add("• " + msg);
                    if (_lootLogs.Count > 4) _lootLogs.RemoveAt(0);
                    _lootLogTimer = 6f;
                };
            }

            RebuildPartyWidgets();
            LanRoomBridge.I.OnRoomNotice += HandleRoomNoticeInDungeon;
        }

        private void HandleRoomNoticeInDungeon(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return;
            DungeonWorldBuilder.Instance?.ShowBanner(msg, 4.0f);
            GameAudio.I?.PlaySfx(GameSfx.Loot, 0.8f);
        }

        private static Image MakeTintOverlay(string name, Transform parent, Color col)
        {
            var rt = GameUIKit.MakeRect(name, parent, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            img.gameObject.SetActive(false);
            return img;
        }

        private static Image MakeRadialCooldownOverlay(Transform parent, Sprite fillSprite, out Text cdTxt, int fontSize)
        {
            var cdRt = GameUIKit.MakeRect("CdOverlay", parent, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var cdOv = cdRt.gameObject.AddComponent<Image>();
            cdOv.sprite = fillSprite;
            cdOv.type = Image.Type.Filled;
            cdOv.fillMethod = Image.FillMethod.Radial360;
            cdOv.fillOrigin = (int)Image.Origin360.Top;
            cdOv.fillClockwise = false;
            cdOv.fillAmount = 1f;
            cdOv.color = new Color(0.05f, 0.03f, 0.02f, 0.80f);
            cdOv.raycastTarget = false;

            cdTxt = GameUIKit.MakeText("CdTxt", cdOv.transform, "", fontSize, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            cdTxt.raycastTarget = false;
            cdOv.gameObject.SetActive(false);
            return cdOv;
        }

        private void OnDestroy()
        {
            HeroPlayerInput.OnToggleInventory = null;
            HeroPlayerInput.OnToggleSkills = null;
            HeroPlayerInput.OnTogglePause = null;
            if (LanRoomBridge.I != null)
                LanRoomBridge.I.OnRoomNotice -= HandleRoomNoticeInDungeon;
            if (_mapTex != null) Destroy(_mapTex);
        }

        private void RebuildPartyWidgets()
        {
            _partyWidgets.Clear();
            var dw = DungeonWorldBuilder.Instance;
            if (dw == null || _partyListRoot == null) return;

            for (int i = _partyListRoot.childCount - 1; i >= 0; i--)
                Destroy(_partyListRoot.GetChild(i).gameObject);

            Color hpCrimson = new Color(0.76f, 0.14f, 0.15f, 1f);
            Color mpSapphire = new Color(0.15f, 0.43f, 0.84f, 1f);

            int maxSlots = Mathf.Min(4, dw.PartyUnits.Count);
            for (int i = 0; i < maxSlots; i++)
            {
                var u = dw.PartyUnits[i];
                float top = 1f - i * 0.25f;
                var row = GameUIKit.MakeStyledPanel("Member" + i, _partyListRoot, UIPanelStyle.Character,
                    new Vector2(0f, top - 0.238f), new Vector2(1f, top - 0.008f), Vector2.zero, Vector2.zero,
                    new Color(0.96f, 0.90f, 0.84f, 0.96f), i == 0 ? GameUIKit.ColGold : GameUIKit.ColBronze);

                int cid = u != null && u.HeroClass != null ? u.HeroClass.id : 0;
                Image pImg = null;
                Sprite pIc = GameUIKit.GetClassIcon(cid);
                if (pIc != null)
                {
                    pImg = GameUIKit.MakeIcon("Portrait", row.transform, pIc,
                        new Vector2(0.045f, 0.17f), new Vector2(0.195f, 0.83f), Vector2.zero, Vector2.zero);
                }

                var nameLbl = GameUIKit.MakeText("Name", row.transform, "", 11, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0.22f, 0.58f), new Vector2(0.72f, 0.86f), Vector2.zero, Vector2.zero);

                var statusLbl = GameUIKit.MakeText("Status", row.transform, "", 10, FontStyle.Bold, new Color(0.72f, 0.92f, 0.72f), TextAnchor.MiddleRight,
                    new Vector2(0.70f, 0.58f), new Vector2(0.955f, 0.86f), Vector2.zero, Vector2.zero);

                var hpBar = GameUIKit.MakeBar("Hp", row.transform, hpCrimson,
                    new Vector2(0.22f, 0.35f), new Vector2(0.955f, 0.57f), Vector2.zero, Vector2.zero, 10);

                var mpBar = GameUIKit.MakeBar("Mp", row.transform, mpSapphire,
                    new Vector2(0.22f, 0.14f), new Vector2(0.955f, 0.32f), Vector2.zero, Vector2.zero, 9);
                mpBar.label.text = "";

                _partyWidgets.Add(new PartyMemberWidget
                {
                    portrait = pImg,
                    hpFill = hpBar.fill,
                    mpFill = mpBar.fill,
                    nameTxt = nameLbl,
                    statusTxt = statusLbl,
                    hpTxt = hpBar.label
                });
            }
        }

        private GameObject BuildPauseModal(Transform root)
        {
            var ov = GameUIKit.MakeRect("PauseModal", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = ov.gameObject.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.025f, 0.015f, 0.80f);

            var box = GameUIKit.MakeStyledPanel("Box", ov.transform, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280f, -260f), new Vector2(280f, 260f));

            GameUIKit.MakeIcon("PauseCrest", box.transform, GameUIKit.GetIcon("crown"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-22f, -54f), new Vector2(22f, -14f));

            GameUIKit.MakeText("Title", box.transform, "TẠM DỪNG CUỘC VIỄN CHINH", 24, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -92f), new Vector2(-16f, -52f));

            GameUIKit.MakeGothicDivider("PauseDiv", box.transform,
                new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0f, -106f), new Vector2(0f, -90f));

            GameUIKit.MakeStyledButton("Resume", box.transform, "TIẾP TỤC CHIẾN ĐẤU", 17, UIButtonStyle.Primary,
                new Vector2(0.10f, 0.66f), new Vector2(0.90f, 0.78f), Vector2.zero, Vector2.zero,
                TogglePauseModal, GameUIKit.GetIcon("crossed_swords"));

            GameUIKit.MakeStyledButton("Settings", box.transform, "CÀI ĐẶT ĐỒ HỌA & ÂM THANH", 16, UIButtonStyle.Secondary,
                new Vector2(0.10f, 0.50f), new Vector2(0.90f, 0.62f), Vector2.zero, Vector2.zero,
                () =>
                {
                    if (_settingsModal != null)
                    {
                        _settingsModal.transform.SetAsLastSibling();
                        _settingsModal.SetActive(true);
                    }
                }, GameUIKit.GetIcon("settings"));

            GameUIKit.MakeStyledButton("Town", box.transform, "RÚT VỀ THỊ TRẤN (AETHER HAVEN)", 16, UIButtonStyle.Secondary,
                new Vector2(0.10f, 0.34f), new Vector2(0.90f, 0.46f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("Town"), GameUIKit.GetIcon("anvil"));

            GameUIKit.MakeStyledButton("MainMenu", box.transform, "VỀ MÀN HÌNH CHÍNH (MAIN MENU)", 16, UIButtonStyle.Danger,
                new Vector2(0.10f, 0.18f), new Vector2(0.90f, 0.30f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("MainMenu"), GameUIKit.GetIcon("skull_boss"));

            GameUIKit.MakeText("DebugHint", box.transform,
                "Phím Kiểm Thử: F5 (+Level) | F6 (Rớt Đồ) | F7 (Đến Phòng Boss) | F8 (Dọn Phòng)",
                11, FontStyle.Italic, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.15f), Vector2.zero, Vector2.zero);

            ov.gameObject.SetActive(false);
            return ov.gameObject;
        }

        private void ToggleCharacterModal()
        {
            if (_charModal == null) return;
            bool next = !_charModal.activeSelf;
            if (next && _skillsModal != null) _skillsModal.SetActive(false);
            if (next && _fullMapModal != null) _fullMapModal.SetActive(false);
            _charModal.SetActive(next);
            SyncCursorLockState();
        }

        private void ToggleSkillsModal()
        {
            if (_skillsModal == null) return;
            bool next = !_skillsModal.activeSelf;
            if (next && _charModal != null) _charModal.SetActive(false);
            if (next && _fullMapModal != null) _fullMapModal.SetActive(false);
            _skillsModal.SetActive(next);
            SyncCursorLockState();
        }

        private void ToggleFullMapModal()
        {
            if (_fullMapModal == null) return;
            bool next = !_fullMapModal.activeSelf;
            if (next && _charModal != null) _charModal.SetActive(false);
            if (next && _skillsModal != null) _skillsModal.SetActive(false);
            _fullMapModal.SetActive(next);
            SyncCursorLockState();
        }

        private void TogglePauseModal()
        {
            if (_pauseModal == null) return;
            if (_charModal != null && _charModal.activeSelf) { _charModal.SetActive(false); SyncCursorLockState(); return; }
            if (_skillsModal != null && _skillsModal.activeSelf) { _skillsModal.SetActive(false); SyncCursorLockState(); return; }
            if (_fullMapModal != null && _fullMapModal.activeSelf) { _fullMapModal.SetActive(false); SyncCursorLockState(); return; }
            bool next = !_pauseModal.activeSelf;
            _pauseModal.SetActive(next);
            Time.timeScale = next ? 0f : 1f;
            SyncCursorLockState();
        }

        private void BuildPvpDuelHudOverlays(Transform root, Color panelTint, Color hpCrimson)
        {
            // 1. Top-Center 1v1 VS Scoreboard (P1 Gold vs P2 Crimson + BO3 Score + Round Clock)
            var sb = GameUIKit.MakeStyledPanel("HUD_PvpVsScoreboard", root, UIPanelStyle.Ornate,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-460f, -114f), new Vector2(460f, -10f),
                panelTint, GameUIKit.ColGoldBright);
            _pvpScoreboardRoot = sb.gameObject;

            // Left Fighter (Slot 0 - Gold/Emerald Side)
            var p0Frame = GameUIKit.MakeStyledPanel("P0PortFrame", sb.transform, UIPanelStyle.Inventory,
                new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Vector2(16f, 0f), new Vector2(86f, 0f));
            _pvpP0Portrait = GameUIKit.MakeIcon("P0Ic", p0Frame.transform, GameUIKit.GetIcon("crossed_swords"),
                new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero);

            _pvpP0NameTxt = GameUIKit.MakeText("P0Name", sb.transform, "Đấu Sĩ 1", 14, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.56f), new Vector2(0.40f, 0.88f), new Vector2(96f, 0f), Vector2.zero);
            var p0Bar = GameUIKit.MakeBar("P0HpBar", sb.transform, new Color(0.24f, 0.68f, 0.36f, 1f),
                new Vector2(0f, 0.20f), new Vector2(0.40f, 0.54f), new Vector2(96f, 0f), Vector2.zero, 12);
            _pvpP0HpFill = p0Bar.fill;
            _pvpP0HpTxt = p0Bar.label;

            // Center Round / Score / Timer Plaque
            var midBox = GameUIKit.MakeStyledPanel("PvpCenterScore", sb.transform, UIPanelStyle.Inventory,
                new Vector2(0.415f, 0.12f), new Vector2(0.585f, 0.88f), Vector2.zero, Vector2.zero);
            _pvpRoundTxt = GameUIKit.MakeText("PvpRound", midBox.transform, "HIỆP 1 • BO3", 11, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.68f), new Vector2(1f, 0.96f), new Vector2(6f, 0f), new Vector2(-6f, 0f));
            _pvpScoreTxt = GameUIKit.MakeText("PvpScore", midBox.transform, "0  —  0", 22, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.28f), new Vector2(1f, 0.72f), new Vector2(6f, 0f), new Vector2(-6f, 0f));
            _pvpTimerTxt = GameUIKit.MakeText("PvpClock", midBox.transform, "01:30", 13, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.04f), new Vector2(1f, 0.32f), new Vector2(6f, 0f), new Vector2(-6f, 0f));

            // Right Fighter (Slot 1 - Crimson Side)
            var p1Frame = GameUIKit.MakeStyledPanel("P1PortFrame", sb.transform, UIPanelStyle.Inventory,
                new Vector2(1f, 0.14f), new Vector2(1f, 0.86f), new Vector2(-86f, 0f), new Vector2(-16f, 0f));
            _pvpP1Portrait = GameUIKit.MakeIcon("P1Ic", p1Frame.transform, GameUIKit.GetIcon("skull_boss"),
                new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero);

            _pvpP1NameTxt = GameUIKit.MakeText("P1Name", sb.transform, "Đấu Sĩ 2", 14, FontStyle.Bold, new Color(1f, 0.52f, 0.46f), TextAnchor.MiddleRight,
                new Vector2(0.60f, 0.56f), new Vector2(1f, 0.88f), Vector2.zero, new Vector2(-96f, 0f));
            var p1Bar = GameUIKit.MakeBar("P1HpBar", sb.transform, hpCrimson,
                new Vector2(0.60f, 0.20f), new Vector2(1f, 0.54f), Vector2.zero, new Vector2(-96f, 0f), 12);
            _pvpP1HpFill = p1Bar.fill;
            _pvpP1HpTxt = p1Bar.label;

            // 2. Dramatic Center 3-2-1 Countdown Plaque
            var cdPanel = GameUIKit.MakeStyledPanel("PvpCountdownBox", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(-180f, -66f), new Vector2(180f, 66f),
                panelTint, GameUIKit.ColGoldBright);
            cdPanel.raycastTarget = false;
            _pvpCountdownBox = cdPanel.gameObject;
            _pvpCountdownTxt = GameUIKit.MakeText("CdNum", cdPanel.transform, "3", 52, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 8f), new Vector2(-12f, -8f));
            _pvpCountdownTxt.raycastTarget = false;
            _pvpCountdownBox.SetActive(false);

            // 3. Post-Match Gothic Victory / Defeat + Rematch Modal
            var dimRt = GameUIKit.MakeRect("PvpMatchOverDim", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dimRt.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.02f, 0.015f, 0.76f);
            _pvpMatchOverModal = dimRt.gameObject;

            var modal = GameUIKit.MakeStyledPanel("PvpMatchOverBox", dimRt, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, -195f), new Vector2(330f, 195f));

            _pvpResultTitleTxt = GameUIKit.MakeText("ResTitle", modal.transform, "CHIẾN THẮNG!", 30, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -86f), new Vector2(0f, -24f));

            GameUIKit.MakeGothicDivider("ResDiv", modal.transform,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0f, -104f), new Vector2(0f, -88f));

            _pvpResultSubTxt = GameUIKit.MakeText("ResSub", modal.transform, "", 16, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.72f), new Vector2(12f, 0f), new Vector2(-12f, 0f));

            GameUIKit.MakeStyledButton("BtnPvpRematch", modal.transform, "TÁI ĐẤU NGAY (REMATCH)", 15, UIButtonStyle.Primary,
                new Vector2(0.06f, 0f), new Vector2(0.94f, 0f), new Vector2(0f, 84f), new Vector2(0f, 134f), () =>
                {
                    PvpDuelArenaController.Instance?.RequestRematch();
                }, GameUIKit.GetIcon("crossed_swords"));

            GameUIKit.MakeStyledButton("BtnPvpLobby", modal.transform, "ĐỔI CLASS / VỀ LOBBY", 14, UIButtonStyle.Secondary,
                new Vector2(0.06f, 0f), new Vector2(0.49f, 0f), new Vector2(0f, 24f), new Vector2(0f, 72f), () =>
                {
                    Time.timeScale = 1f;
                    GameSession.GoToScene("Lobby");
                });

            GameUIKit.MakeStyledButton("BtnPvpMenu", modal.transform, "VỀ MAIN MENU", 14, UIButtonStyle.Danger,
                new Vector2(0.51f, 0f), new Vector2(0.94f, 0f), new Vector2(0f, 24f), new Vector2(0f, 72f), () =>
                {
                    Time.timeScale = 1f;
                    GameSession.GoToScene("MainMenu");
                });

            _pvpMatchOverModal.SetActive(false);
        }

        private void UpdatePvpDuelHud(DungeonWorldBuilder dw)
        {
            var arena = PvpDuelArenaController.Instance;
            if (arena == null) return;

            var f0 = arena.Fighter0;
            var f1 = arena.Fighter1;
            if (f0 != null && _pvpP0NameTxt != null)
            {
                if (_pvpP0Portrait != null && f0.HeroClass != null)
                    _pvpP0Portrait.sprite = GameUIKit.GetClassIcon(f0.HeroClass.id);
                _pvpP0NameTxt.text = $"{f0.DisplayName}  <size=11><color=#D2C4A8>({f0.HeroClass?.name})</color></size>";
                GameUIKit.SetBarRatio(_pvpP0HpFill, f0.Hp / Mathf.Max(1f, f0.MaxHp));
                _pvpP0HpTxt.text = f0.Shield > 1f ? $"{f0.Hp:0}/{f0.MaxHp:0} (+{f0.Shield:0})" : $"{f0.Hp:0} / {f0.MaxHp:0}";
            }
            if (f1 != null && _pvpP1NameTxt != null)
            {
                if (_pvpP1Portrait != null && f1.HeroClass != null)
                    _pvpP1Portrait.sprite = GameUIKit.GetClassIcon(f1.HeroClass.id);
                _pvpP1NameTxt.text = $"<size=11><color=#D2C4A8>({f1.HeroClass?.name})</color></size>  {f1.DisplayName}";
                GameUIKit.SetBarRatio(_pvpP1HpFill, f1.Hp / Mathf.Max(1f, f1.MaxHp));
                _pvpP1HpTxt.text = f1.Shield > 1f ? $"{f1.Hp:0}/{f1.MaxHp:0} (+{f1.Shield:0})" : $"{f1.Hp:0} / {f1.MaxHp:0}";
            }

            if (_pvpRoundTxt != null)
                _pvpRoundTxt.text = $"HIỆP {arena.CurrentRound} • BO{arena.BestOf}";
            if (_pvpScoreTxt != null)
                _pvpScoreTxt.text = $"{arena.Score0}  —  {arena.Score1}";

            if (_pvpTimerTxt != null)
            {
                if (arena.Phase == PvpDuelPhase.Fighting)
                {
                    int totalSec = Mathf.CeilToInt(arena.PhaseTimer);
                    _pvpTimerTxt.text = $"{totalSec / 60:00}:{totalSec % 60:00}";
                    _pvpTimerTxt.color = totalSec <= 15 ? new Color(1f, 0.36f, 0.32f) : GameUIKit.ColParchment;
                }
                else if (arena.Phase == PvpDuelPhase.Countdown)
                {
                    _pvpTimerTxt.text = "CHUẨN BỊ";
                    _pvpTimerTxt.color = GameUIKit.ColGoldBright;
                }
                else
                {
                    _pvpTimerTxt.text = arena.Phase == PvpDuelPhase.MatchOver ? "KẾT THÚC" : "HẾT HIỆP";
                    _pvpTimerTxt.color = GameUIKit.ColGoldBright;
                }
            }

            if (_pvpCountdownBox != null)
            {
                bool showCd = arena.Phase == PvpDuelPhase.Countdown;
                _pvpCountdownBox.SetActive(showCd);
                if (showCd && _pvpCountdownTxt != null)
                {
                    int n = Mathf.CeilToInt(arena.PhaseTimer);
                    _pvpCountdownTxt.text = n >= 1 ? n.ToString() : "CHIẾN ĐẤU!";
                }
            }

            if (_pvpMatchOverModal != null)
            {
                bool showOver = arena.Phase == PvpDuelPhase.MatchOver;
                if (_pvpMatchOverModal.activeSelf != showOver)
                {
                    _pvpMatchOverModal.SetActive(showOver);
                    if (showOver) _pvpMatchOverModal.transform.SetAsLastSibling();
                    SyncCursorLockState();
                }
                if (showOver)
                {
                    bool localWon = dw.LocalHero != null && dw.LocalHero.PartySlotIndex == arena.MatchWinnerSlot;
                    ActorUnit winner = arena.MatchWinnerSlot == 0 ? f0 : f1;
                    string winName = winner != null ? winner.DisplayName : "Đấu Sĩ";
                    _pvpResultTitleTxt.text = localWon ? "CHIẾN THẮNG TUYỆT ĐỐI!" : "BẠN ĐÃ THẤT BẠI!";
                    _pvpResultTitleTxt.color = localWon ? GameUIKit.ColGoldBright : new Color(1f, 0.38f, 0.34f);
                    _pvpResultSubTxt.text =
                        $"Người chiến thắng: <color=#F8DC85>{winName}</color> ({winner?.HeroClass?.name})\n\n" +
                        $"Tỉ số chung cuộc (BO{arena.BestOf}):  <color=#8CFF98>{f0?.DisplayName}</color>  <b>{arena.Score0} — {arena.Score1}</b>  <color=#FF7868>{f1?.DisplayName}</color>";
                }
            }
        }

        private void SyncCursorLockState()
        {
            bool anyModal = (_charModal != null && _charModal.activeSelf)
                         || (_skillsModal != null && _skillsModal.activeSelf)
                         || (_fullMapModal != null && _fullMapModal.activeSelf)
                         || (_pauseModal != null && _pauseModal.activeSelf)
                         || (_settingsModal != null && _settingsModal.activeSelf)
                         || (_pvpMatchOverModal != null && _pvpMatchOverModal.activeSelf);
            if (OrbitCamera3D.Instance != null)
                OrbitCamera3D.Instance.UIBlockingCursor = anyModal;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.M)) ToggleFullMapModal();
            HandleLabTestShortcuts();

            var dw = DungeonWorldBuilder.Instance;
            if (dw == null) return;

            var prof = GameSession.I.Profile;
            ActorUnit hero = dw.LocalHero;
            float dt = Time.deltaTime;

            // =========================================================================
            // 1. PLAYER STATUS & SKILL HOTBAR UPDATES
            // =========================================================================
            if (hero != null)
            {
                string formTag = hero.InBearForm ? " [DẠNG GẤU]" : "";
                string displayUser = !string.IsNullOrWhiteSpace(prof.heroName) ? prof.heroName : hero.HeroClass.name;
                _heroMetaTxt.text = $"{displayUser} • {hero.HeroClass.name}{formTag}";
                if (_levelBadgeTxt != null) _levelBadgeTxt.text = $"Lv.{prof.level}";
                if (_goldTxt != null) _goldTxt.text = $"{prof.gold:N0} G";

                GameUIKit.SetBarRatio(_hpFill, hero.Hp / Mathf.Max(1f, hero.MaxHp));
                GameUIKit.SetBarRatio(_shieldFill, hero.Shield / Mathf.Max(1f, hero.MaxHp));
                _hpTxt.text = hero.Shield > 1f
                    ? $"HP: {hero.Hp:0} / {hero.MaxHp:0} <color=#F8DC85>(+{hero.Shield:0} Khiên)</color>"
                    : $"HP: {hero.Hp:0} / {hero.MaxHp:0}";

                GameUIKit.SetBarRatio(_mpFill, hero.Mana / Mathf.Max(1f, hero.MaxMana));
                _mpTxt.text = $"MP: {hero.Mana:0} / {hero.MaxMana:0}";

                if (_staFill != null)
                {
                    GameUIKit.SetBarRatio(_staFill, hero.Stamina / Mathf.Max(1f, hero.MaxStamina));
                    string gait = hero.IsSprinting ? " [CHẠY NHANH]" : (hero.IsWalking ? " [ĐI BỘ]" : "");
                    _staTxt.text = $"Thể lực: {hero.Stamina:0} / {hero.MaxStamina:0}{gait}";
                }

                float reqExp = GameDB.ExpToNext(prof.level);
                GameUIKit.SetBarRatio(_expFill, prof.exp / Mathf.Max(1f, reqExp));
                int totalPts = prof.statPoints + prof.skillPoints;
                _expTxt.text = $"EXP: {prof.exp:0} / {reqExp:0}" + (totalPts > 0 ? $"  <color=#F8DC85>(+{totalPts} Điểm [I/K])</color>" : "");

                // Active Statuses + Lock-On Target HUD Indicator
                var parts = new List<string>();
                var lockSys = CameraTargetLockSystem.Instance;
                if (lockSys != null && lockSys.IsLocked && lockSys.LockedTarget != null)
                {
                    ActorUnit lt = lockSys.LockedTarget;
                    parts.Add($"[MỤC TIÊU: {lt.DisplayName} ({lt.Hp:0}/{lt.MaxHp:0})]");
                }
                foreach (var st in hero.Statuses) parts.Add($"{GameDB.StatusName(st.type)} ({st.remaining:0.0}s)");
                _statusTxt.text = parts.Count > 0 ? string.Join("  •  ", parts) : "";

                // Ranger Bow Target Lock HUD Button active highlight & status sync
                if (_bowLockStatusTxt != null)
                {
                    bool locked = lockSys != null && lockSys.IsLocked;
                    _bowLockStatusTxt.text = locked ? "ĐANG KHÓA" : "Khóa Địch";
                    _bowLockStatusTxt.color = locked ? new Color(1f, 0.42f, 0.36f) : GameUIKit.ColParchment;
                    if (_bowLockIcon != null)
                        _bowLockIcon.color = locked ? new Color(1f, 0.28f, 0.24f, 1f) : new Color(0.96f, 0.88f, 0.68f, 0.92f);
                    if (_bowLockActiveGlow != null)
                    {
                        _bowLockActiveGlow.gameObject.SetActive(locked);
                        if (locked)
                        {
                            float a = 0.14f + 0.10f * Mathf.Sin(Time.unscaledTime * 5.2f);
                            _bowLockActiveGlow.color = new Color(1f, 0.22f, 0.18f, a);
                        }
                    }
                    if (_bowCycleTargetBtn != null && _bowCycleTargetBtn.activeSelf != locked)
                        _bowCycleTargetBtn.SetActive(locked);
                }

                // Weapon Basic & Heavy Cooldowns (Radial 360)
                if (_basicWpnComboTxt != null) _basicWpnComboTxt.text = $"Đòn {(hero.ComboStep % 3) + 1}";
                if (_basicWpnCdOverlay != null)
                {
                    bool bCd = hero.BasicAttackCd > 0.08f;
                    _basicWpnCdOverlay.gameObject.SetActive(bCd);
                    if (bCd)
                    {
                        _basicWpnCdOverlay.fillAmount = Mathf.Clamp01(hero.BasicAttackCd / 0.85f);
                        if (_basicWpnCdTxt != null) _basicWpnCdTxt.text = $"{hero.BasicAttackCd:0.0}";
                    }
                }
                if (_heavyWpnCdOverlay != null)
                {
                    bool hCd = hero.HeavyAttackCd > 0.05f;
                    _heavyWpnCdOverlay.gameObject.SetActive(hCd);
                    if (hCd)
                    {
                        _heavyWpnCdOverlay.fillAmount = Mathf.Clamp01(hero.HeavyAttackCd / 2.2f);
                        if (_heavyWpnCdTxt != null) _heavyWpnCdTxt.text = $"{hero.HeavyAttackCd:0.0}s";
                    }
                    if (_heavyOomOverlay != null)
                        _heavyOomOverlay.gameObject.SetActive(!hCd && hero.Stamina < 20f);
                }

                // Class Skills 0..3: Cooldown Radial Sweep + Insufficient Mana State + Skill Ready Pulse
                for (int s = 0; s < 4; s++)
                {
                    SkillDef sk = hero.HeroClass.skills[s];
                    int rnk = ClassSpecializationSystem.GetSkillRank(hero, s);
                    if (_skillRankTexts[s] != null) _skillRankTexts[s].text = $"Lv.{rnk}";

                    float cd = hero.SkillCds[s];
                    bool onCd = cd > 0.05f;
                    bool lowMana = hero.Mana < sk.mana;
                    bool isUlt = sk.ultimate || s == 3;

                    // Trigger Ready-Pulse flash on transition from Cooldown -> Ready!
                    if (_skillWasOnCd[s] && !onCd)
                        _skillReadyFlash[s] = 0.85f;
                    _skillWasOnCd[s] = onCd;
                    if (_skillReadyFlash[s] > 0f) _skillReadyFlash[s] = Mathf.Max(0f, _skillReadyFlash[s] - dt);

                    _skillCdOverlays[s].gameObject.SetActive(onCd);
                    if (onCd)
                    {
                        float maxCd = Mathf.Max(0.5f, sk.cooldown * (1f - hero.CooldownReduction));
                        _skillCdOverlays[s].fillAmount = Mathf.Clamp01(cd / maxCd);
                        _skillCdTexts[s].text = $"{cd:0.0}s";
                    }

                    // Insufficient Mana visual state
                    if (_skillOomOverlays[s] != null)
                        _skillOomOverlays[s].gameObject.SetActive(!onCd && lowMana);
                    if (_skillIcons[s] != null)
                        _skillIcons[s].color = (!onCd && lowMana) ? new Color(0.42f, 0.48f, 0.68f, 0.85f) : new Color(1f, 1f, 1f, 0.96f);
                    if (_skillCostTexts[s] != null)
                        _skillCostTexts[s].color = lowMana ? new Color(1f, 0.42f, 0.46f) : new Color(0.54f, 0.84f, 1f);

                    // Skill Ready shimmer (flash when ready + subtle breathing gold rim on ready Ultimate)
                    if (_skillReadyGlows[s] != null)
                    {
                        float flashA = _skillReadyFlash[s] > 0f ? Mathf.Sin((_skillReadyFlash[s] / 0.85f) * Mathf.PI) * 0.42f : 0f;
                        float ultBreath = (isUlt && !onCd && !lowMana) ? (0.06f + 0.06f * Mathf.Sin(Time.unscaledTime * 3.4f)) : 0f;
                        float glowA = Mathf.Max(flashA, ultBreath);
                        _skillReadyGlows[s].gameObject.SetActive(glowA > 0.005f);
                        _skillReadyGlows[s].color = new Color(0.98f, 0.86f, 0.48f, glowA);
                    }
                }

                // Jump [Shift] Radial Cooldown + Low Stamina Tint
                if (_jumpCdOverlay != null)
                {
                    bool jCd = hero.JumpCd > 0.05f;
                    _jumpCdOverlay.gameObject.SetActive(jCd);
                    if (jCd)
                    {
                        _jumpCdOverlay.fillAmount = Mathf.Clamp01(hero.JumpCd / ActorUnit.JumpMaxCd);
                        if (_jumpCdTxt != null) _jumpCdTxt.text = $"{hero.JumpCd:0.0}s";
                    }
                    if (_jumpOomOverlay != null)
                        _jumpOomOverlay.gameObject.SetActive(!jCd && hero.Stamina < 8f);
                }

                // Dodge [Space] Radial Cooldown
                if (_dodgeCdOverlay != null)
                {
                    bool dCd = hero.DodgeCd > 0.05f;
                    _dodgeCdOverlay.gameObject.SetActive(dCd);
                    if (dCd)
                    {
                        _dodgeCdOverlay.fillAmount = Mathf.Clamp01(hero.DodgeCd / 1.4f);
                        _dodgeCdTxt.text = $"{hero.DodgeCd:0.0}s";
                    }
                }

                // Potion [H] Count & Radial Cooldown
                var inp = hero.GetComponent<HeroPlayerInput>();
                float potCd = inp != null ? inp.PotionCooldown : 0f;
                if (_potionCountTxt != null)
                {
                    _potionCountTxt.text = $"x{prof.potions}";
                    _potionCountTxt.color = prof.potions > 0 ? GameUIKit.ColGoldBright : GameUIKit.ColMuted;
                }
                if (_potionCdOverlay != null)
                {
                    bool pCd = potCd > 0.05f;
                    _potionCdOverlay.gameObject.SetActive(pCd);
                    if (pCd)
                    {
                        _potionCdOverlay.fillAmount = Mathf.Clamp01(potCd / 6.0f);
                        _potionCdTxt.text = $"{potCd:0.0}s";
                    }
                }

                // Interact prompt
                if (inp != null && inp.NearestInteractable != null)
                {
                    _interactBox.SetActive(true);
                    _interactTxt.text = inp.NearestInteractable.GetPrompt();
                }
                else _interactBox.SetActive(false);
            }

            if (dw.IsPvpDuelMode)
            {
                UpdatePvpDuelHud(dw);
                if (_bannerBox != null)
                {
                    bool show = dw.BannerTimer > 0f && !string.IsNullOrEmpty(dw.BannerMessage);
                    _bannerBox.SetActive(show);
                    if (show)
                    {
                        _bannerTxt.text = dw.BannerMessage;
                        if (_bannerCg != null) _bannerCg.alpha = Mathf.Clamp01(dw.BannerTimer * 2.2f);
                    }
                }
                return;
            }

            // =========================================================================
            // 2. PARTY PANEL UPDATES (4 Slots: HP, MP, Level, Alive/Downed/Dead, Party Tag)
            // =========================================================================
            int partyTarget = Mathf.Min(4, dw.PartyUnits.Count);
            if (_partyWidgets.Count != partyTarget) RebuildPartyWidgets();

            int aliveCount = 0;
            for (int i = 0; i < partyTarget && i < _partyWidgets.Count; i++)
            {
                var u = dw.PartyUnits[i];
                if (u == null) continue;
                var w = _partyWidgets[i];
                if (!u.IsDead) aliveCount++;

                GameUIKit.SetBarRatio(w.hpFill, u.Hp / Mathf.Max(1f, u.MaxHp));
                GameUIKit.SetBarRatio(w.mpFill, u.Mana / Mathf.Max(1f, u.MaxMana));

                w.nameTxt.text = $"{u.DisplayName} <size=10><color=#C9B89A>{u.HeroClass.name} Lv.{u.Level}</color></size>";
                bool slotHuman = u.PartySlotIndex >= 0 && u.PartySlotIndex < 4 && GameSession.I.Party[u.PartySlotIndex] != null && GameSession.I.Party[u.PartySlotIndex].isHuman;
                string roleTag = u.IsLocalPlayer
                    ? (LanRoomBridge.I.IsConnectedClient ? "Bạn" : "Đội trưởng")
                    : (slotHuman ? (LanRoomBridge.I.IsOnlineRelay ? "Online" : "LAN") : "AI");
                if (u.IsDead)
                {
                    w.statusTxt.text = "<color=#F05858>TỬ TRẬN</color>";
                    w.hpTxt.text = "0 / " + u.MaxHp.ToString("0");
                    if (w.portrait != null) w.portrait.color = new Color(0.45f, 0.38f, 0.38f, 0.72f);
                }
                else if (u.IsDowned)
                {
                    w.statusTxt.text = "<color=#F8DC85>GỤC • CỨU!</color>";
                    w.hpTxt.text = "GỤC NGÃ";
                    if (w.portrait != null) w.portrait.color = new Color(0.88f, 0.65f, 0.55f, 0.90f);
                }
                else
                {
                    w.statusTxt.text = $"<color=#96D696>{roleTag}</color>";
                    w.hpTxt.text = $"{u.Hp:0}/{u.MaxHp:0}  •  <color=#8CC6FF>{u.Mana:0}MP</color>";
                    if (w.portrait != null) w.portrait.color = Color.white;
                }
            }
            if (_partyStatusTagTxt != null)
            {
                string mode = LanRoomBridge.IsLanActive
                    ? (LanRoomBridge.I.IsOnlineRelay && !string.IsNullOrEmpty(LanRoomBridge.I.OnlineRoomCode)
                        ? $"ONLINE {LanRoomBridge.I.OnlineRoomCode}"
                        : "LAN CO-OP")
                    : "TỔ ĐỘI";
                _partyStatusTagTxt.text = $"{mode} {aliveCount}/{partyTarget}";
            }

            // =========================================================================
            // 3. ANIMATED QUEST NOTIFICATION & EVENT BANNER
            // =========================================================================
            if (_lastObjectiveStr != dw.CurrentObjective)
            {
                _lastObjectiveStr = dw.CurrentObjective;
                _objectiveTxt.text = dw.CurrentObjective;
                _questAnimTimer = 0.55f;
                UpdateQuestRoomIcon(dw);
            }
            if (_questAnimTimer > 0f && _questRect != null && _questCg != null)
            {
                _questAnimTimer = Mathf.Max(0f, _questAnimTimer - Time.unscaledDeltaTime);
                float p = 1f - (_questAnimTimer / 0.55f);
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                _questCg.alpha = Mathf.Lerp(0.35f, 1f, ease);
                float ySlide = Mathf.Lerp(14f, 0f, ease);
                _questRect.offsetMin = new Vector2(-390f, -92f + ySlide);
                _questRect.offsetMax = new Vector2(390f, -12f + ySlide);
            }

            if (AbyssDirectorAI.Instance != null && !string.IsNullOrEmpty(AbyssDirectorAI.Instance.LastDecision))
                _directorTxt.text = AbyssDirectorAI.Instance.LastDecision;

            // Smooth fade-in / fade-out Banner Notification
            if (dw.BannerTimer > 0f && !string.IsNullOrEmpty(dw.BannerMessage))
            {
                if (!_bannerBox.activeSelf) _bannerBox.SetActive(true);
                _bannerTxt.text = dw.BannerMessage;
                if (_bannerCg != null)
                {
                    float fadeOut = Mathf.Clamp01(dw.BannerTimer / 0.45f);
                    _bannerCg.alpha = Mathf.MoveTowards(_bannerCg.alpha, fadeOut, Time.unscaledDeltaTime * 4.5f);
                }
            }
            else if (_bannerBox.activeSelf)
            {
                if (_bannerCg != null && _bannerCg.alpha > 0.02f)
                    _bannerCg.alpha = Mathf.MoveTowards(_bannerCg.alpha, 0f, Time.unscaledDeltaTime * 4.0f);
                else
                    _bannerBox.SetActive(false);
            }

            // Loot feed
            if (_lootLogTimer > 0f && _lootLogs.Count > 0)
            {
                _lootLogTimer -= dt;
                _lootBox.SetActive(true);
                _lootFeedTxt.text = "<color=#D9B057>CHIẾN LỢI PHẨM THU ĐƯỢC:</color>\n" + string.Join("\n", _lootLogs);
            }
            else if (_lootBox != null)
            {
                _lootBox.SetActive(false);
            }

            // Boss 3-Phase Health Bar
            var boss = AbyssalBossAI.ActiveBoss;
            if (boss != null && boss.GetComponent<ActorUnit>() is ActorUnit bu && !bu.IsDead)
            {
                _bossPanel.SetActive(true);
                _bossTitleTxt.text = $"ABYSSAL KNIGHT — PHASE {boss.Phase}/3 ({bu.Hp:0} / {bu.MaxHp:0})";
                _bossSkillTxt.text = boss.CurrentSkillAnnouncement;
                GameUIKit.SetBarRatio(_bossHpFill, bu.Hp / Mathf.Max(1f, bu.MaxHp));
            }
            else _bossPanel.SetActive(false);

            // Minimap refresh at 12 Hz
            _mapRefreshTimer -= dt;
            if (_mapRefreshTimer <= 0f)
            {
                _mapRefreshTimer = 0.08f;
                RenderMinimap(dw);
            }
        }

        private void UpdateQuestRoomIcon(DungeonWorldBuilder dw)
        {
            if (_questIconImg == null || dw == null || dw.CurrentRoomIndex < 0 || dw.CurrentRoomIndex >= dw.Rooms.Count) return;
            var rm = dw.Rooms[dw.CurrentRoomIndex];
            string key = rm.type == RoomType.Boss ? "skull_boss"
                       : (rm.type == RoomType.Treasure ? "gold"
                       : (rm.type == RoomType.Puzzle ? "portal"
                       : (rm.type == RoomType.Entrance ? "crown" : "crossed_swords")));
            Sprite sp = GameUIKit.GetIcon(key);
            if (sp != null) _questIconImg.sprite = sp;
        }

        private void BuildAntiqueParchmentBackdrop()
        {
            _mapBasePixels = new Color32[MapSize * MapSize];

            // Prefer pre-baked high-craft antique parchment sprite if imported readable at matching size
            Texture2D parchmentTex = Resources.Load<Texture2D>("UI/Decor/Minimap_Ancient_Parchment");
            if (parchmentTex != null && parchmentTex.isReadable && parchmentTex.width == MapSize && parchmentTex.height == MapSize)
            {
                Color32[] src = parchmentTex.GetPixels32();
                if (src != null && src.Length == _mapBasePixels.Length)
                {
                    System.Array.Copy(src, _mapBasePixels, src.Length);
                    return;
                }
            }

            // Procedural fallback: weathered dark smoked calfskin parchment + subtle compass rose + survey ink grid
            float half = (MapSize - 1) * 0.5f;
            for (int y = 0; y < MapSize; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < MapSize; x++)
                {
                    float nx = (x - half) / half;
                    float rad = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // Layered Perlin parchment mottling + fine calfskin fiber grain
                    float n1 = Mathf.PerlinNoise(x * 0.025f + 3.1f, y * 0.025f + 7.4f);
                    float n2 = Mathf.PerlinNoise(x * 0.085f + 19.3f, y * 0.085f + 11.7f);
                    float n3 = Mathf.PerlinNoise(x * 0.24f + 41.2f, y * 0.24f + 29.8f);
                    float grain = n1 * 0.54f + n2 * 0.30f + n3 * 0.16f;

                    float vig = Mathf.Clamp01(1f - Mathf.SmoothStep(0.32f, 1.22f, rad));
                    float r = Mathf.Lerp(26f, 74f, vig) * (0.76f + 0.48f * grain);
                    float g = Mathf.Lerp(19f, 56f, vig) * (0.76f + 0.48f * grain);
                    float b = Mathf.Lerp(12f, 36f, vig) * (0.76f + 0.48f * grain);

                    // Faint hand-inked cartographer's square grid every 32px
                    if ((x % 32 == 0 || y % 32 == 0) && vig > 0.15f)
                    {
                        float gw = 0.18f * vig;
                        r = Mathf.Lerp(r, 18f, gw);
                        g = Mathf.Lerp(g, 13f, gw);
                        b = Mathf.Lerp(b, 8f, gw);
                    }

                    // Faint antique compass rose watermark
                    float spoke = Mathf.Exp(-Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 4f)) * rad / 0.012f, 2f)) * (rad > 0.08f && rad < 0.85f ? 0.16f : 0f);
                    float ring = Mathf.Exp(-Mathf.Pow((rad - 0.80f) / 0.009f, 2f)) * 0.18f;
                    float comp = Mathf.Clamp01(spoke + ring);
                    if (comp > 0.01f)
                    {
                        r = Mathf.Lerp(r, 148f, comp);
                        g = Mathf.Lerp(g, 114f, comp);
                        b = Mathf.Lerp(b, 62f, comp);
                    }

                    // Double-ruled dark charred parchment rim
                    int ed = Mathf.Min(Mathf.Min(x, MapSize - 1 - x), Mathf.Min(y, MapSize - 1 - y));
                    if (ed == 5 || ed == 8)
                    {
                        r *= 0.58f; g *= 0.58f; b *= 0.58f;
                    }
                    else if (ed < 14)
                    {
                        float ef = Mathf.Lerp(0.45f, 1f, ed / 14f);
                        r *= ef; g *= ef; b *= ef;
                    }

                    _mapBasePixels[y * MapSize + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                        255);
                }
            }
        }

        private void RenderMinimap(DungeonWorldBuilder dw)
        {
            if (_mapTex == null || dw.LocalHero == null) return;
            if (_mapBasePixels == null || _mapBasePixels.Length != _mapPixels.Length)
                BuildAntiqueParchmentBackdrop();

            // Zero-GC blit of aged smoked-parchment cartographer backdrop
            System.Array.Copy(_mapBasePixels, _mapPixels, _mapPixels.Length);

            Vector3 focus = dw.LocalHero.transform.position;
            const float worldSpan = 104f;

            int WorldToPxX(float wx) => Mathf.RoundToInt(((wx - focus.x) / worldSpan + 0.5f) * (MapSize - 1));
            int WorldToPxY(float wz) => Mathf.RoundToInt(((wz - focus.z) / worldSpan + 0.5f) * (MapSize - 1));

            // 1. Hand-Inked Stone Corridors connecting adjacent chambers
            Color32 corExplored   = new Color32(104, 82, 54, 155);
            Color32 corUnexplored = new Color32(42, 32, 22, 115);
            Color32 wallInkDark   = new Color32(18, 12, 8, 245);
            Color32 wallBronze    = new Color32(158, 122, 68, 225);
            Color32 wallGoldHi    = new Color32(226, 186, 102, 245);
            Color32 wallGhostInk  = new Color32(102, 80, 48, 175);

            for (int i = 0; i < dw.Rooms.Count; i++)
            {
                var r = dw.Rooms[i];
                if (r.exitGate != null)
                {
                    Vector3 gp = r.exitGate.transform.position;
                    DrawParchmentRoom(WorldToPxX(gp.x - 3.2f), WorldToPxY(gp.z), WorldToPxX(gp.x + 3.2f), WorldToPxY(gp.z + 8.4f),
                        r.discovered ? corExplored : corUnexplored, wallInkDark, r.discovered ? wallBronze : wallGhostInk,
                        dashedBorder: !r.discovered, addPillars: false, addFlagstones: false);
                }
                if (r.sideGate != null)
                {
                    Vector3 sp = r.sideGate.transform.position;
                    DrawParchmentRoom(WorldToPxX(sp.x), WorldToPxY(sp.z - 3.2f), WorldToPxX(sp.x + 8.4f), WorldToPxY(sp.z + 3.2f),
                        r.discovered ? corExplored : corUnexplored, wallInkDark, r.discovered ? wallBronze : wallGhostInk,
                        dashedBorder: !r.discovered, addPillars: false, addFlagstones: false);
                }
            }

            // 2. Architectural Hand-Inked Medieval Chambers (translucent wash so parchment grain stays visible!)
            Color32 unexploredFill = new Color32(26, 20, 14, 130);
            Color32 exploredFill   = new Color32(118, 92, 58, 150);
            Color32 clearedFill    = new Color32(76, 98, 64, 145);
            Color32 activeFill     = new Color32(146, 114, 68, 168);
            Color32 treasureFill   = new Color32(154, 122, 46, 165);
            Color32 bossFill       = new Color32(126, 42, 40, 168);

            for (int i = 0; i < dw.Rooms.Count; i++)
            {
                var r = dw.Rooms[i];
                bool isCurrent = (i == dw.CurrentRoomIndex);
                bool explored = r.discovered || r.activated || r.cleared || isCurrent;

                int x0 = WorldToPxX(r.center.x - r.width * 0.5f);
                int x1 = WorldToPxX(r.center.x + r.width * 0.5f);
                int y0 = WorldToPxY(r.center.z - r.length * 0.5f);
                int y1 = WorldToPxY(r.center.z + r.length * 0.5f);

                Color32 fill = !explored ? unexploredFill
                    : (isCurrent ? activeFill
                    : (r.type == RoomType.Boss ? bossFill
                    : (r.type == RoomType.Treasure ? treasureFill
                    : (r.cleared ? clearedFill : exploredFill))));

                Color32 innerTrim = !explored ? wallGhostInk : (isCurrent ? wallGoldHi : wallBronze);
                DrawParchmentRoom(x0, y0, x1, y1, fill, wallInkDark, innerTrim,
                    dashedBorder: !explored, addPillars: explored, addFlagstones: explored);

                // Hand-inked Room Landmark Sigils (Boss Skull-Diamond, Treasure Coffer)
                int cx = WorldToPxX(r.center.x);
                int cy = WorldToPxY(r.center.z);
                if (r.type == RoomType.Boss)
                {
                    StampOutlinedDiamond(cx, cy, 6, new Color32(226, 68, 64, 255), wallInkDark);
                    StampOutlinedDiamond(cx, cy, 2, new Color32(250, 214, 122, 255), wallInkDark);
                }
                else if (r.type == RoomType.Treasure && !r.cleared)
                {
                    StampOutlinedDiamond(cx, cy, 5, new Color32(246, 206, 86, 255), wallInkDark);
                }

                // Draw Portcullis / Iron Gates (Crimson Iron Bars = Locked, Antique Gold Arch = Open)
                DrawGateMarker(r.entryGate, WorldToPxX, WorldToPxY, horizontal: true);
                DrawGateMarker(r.exitGate, WorldToPxX, WorldToPxY, horizontal: true);
                DrawGateMarker(r.sideGate, WorldToPxX, WorldToPxY, horizontal: false);
            }

            // 3. Draw Units (Outlined Ally Diamonds, Crimson Monster Pips, Rotating Carved Golden Player Arrowhead)
            ActorUnit localPlayer = null;
            foreach (var u in ActorUnit.AllUnits)
            {
                if (u == null || u.IsDead) continue;
                if (u.IsLocalPlayer) { localPlayer = u; continue; }
                int px = WorldToPxX(u.transform.position.x);
                int py = WorldToPxY(u.transform.position.z);
                if (u.Team == Team.Hero)
                {
                    StampOutlinedDiamond(px, py, 3, new Color32(112, 214, 134, 255), wallInkDark);
                }
                else
                {
                    int rad = u.IsBoss ? 5 : 3;
                    Color32 foeCol = u.IsBoss ? new Color32(248, 86, 56, 255) : new Color32(216, 58, 52, 255);
                    StampOutlinedDiamond(px, py, rad, foeCol, wallInkDark);
                }
            }

            // Draw Local Player last on top so compass chevron is never obscured by allies!
            if (localPlayer != null)
            {
                int px = WorldToPxX(localPlayer.transform.position.x);
                int py = WorldToPxY(localPlayer.transform.position.z);
                StampPlayerArrow(px, py, localPlayer.transform.forward, new Color32(252, 222, 118, 255));
            }

            _mapTex.SetPixels32(_mapPixels);
            _mapTex.Apply(false);
        }

        private void BlendPx(int x, int y, Color32 src)
        {
            if (x < 0 || y < 0 || x >= MapSize || y >= MapSize) return;
            int idx = y * MapSize + x;
            if (src.a >= 250) { _mapPixels[idx] = src; return; }
            Color32 dst = _mapPixels[idx];
            int a = src.a;
            int inv = 255 - a;
            _mapPixels[idx] = new Color32(
                (byte)((src.r * a + dst.r * inv) >> 8),
                (byte)((src.g * a + dst.g * inv) >> 8),
                (byte)((src.b * a + dst.b * inv) >> 8),
                255);
        }

        private void DrawGateMarker(DungeonGate gate, System.Func<float, int> toX, System.Func<float, int> toY, bool horizontal)
        {
            if (gate == null) return;
            int gx = toX(gate.transform.position.x);
            int gy = toY(gate.transform.position.z);
            Color32 darkInk = new Color32(18, 12, 8, 255);
            if (gate.IsOpen)
            {
                // Open antique golden archway jambs
                Color32 jamb = new Color32(222, 184, 96, 255);
                if (horizontal)
                {
                    StampOutlinedDiamond(gx - 5, gy, 2, jamb, darkInk);
                    StampOutlinedDiamond(gx + 5, gy, 2, jamb, darkInk);
                }
                else
                {
                    StampOutlinedDiamond(gx, gy - 5, 2, jamb, darkInk);
                    StampOutlinedDiamond(gx, gy + 5, 2, jamb, darkInk);
                }
            }
            else
            {
                // Locked crimson-iron portcullis bar with dark ink casing
                Color32 lockedCol = new Color32(226, 62, 52, 255);
                if (horizontal)
                {
                    DrawRectSolid(gx - 6, gy - 2, gx + 6, gy + 2, darkInk);
                    DrawRectSolid(gx - 5, gy - 1, gx + 5, gy + 1, lockedCol);
                }
                else
                {
                    DrawRectSolid(gx - 2, gy - 6, gx + 2, gy + 6, darkInk);
                    DrawRectSolid(gx - 1, gy - 5, gx + 1, gy + 5, lockedCol);
                }
            }
        }

        private void DrawRectSolid(int x0, int y0, int x1, int y1, Color32 col)
        {
            int cx0 = Mathf.Clamp(x0, 0, MapSize - 1);
            int cx1 = Mathf.Clamp(x1, 0, MapSize - 1);
            int cy0 = Mathf.Clamp(y0, 0, MapSize - 1);
            int cy1 = Mathf.Clamp(y1, 0, MapSize - 1);
            for (int y = cy0; y <= cy1; y++)
                for (int x = cx0; x <= cx1; x++)
                    _mapPixels[y * MapSize + x] = col;
        }

        private void DrawParchmentRoom(int x0, int y0, int x1, int y1, Color32 fillWash, Color32 outerInk, Color32 innerTrim,
            bool dashedBorder = false, bool addPillars = false, bool addFlagstones = false)
        {
            if (x1 < 0 || y1 < 0 || x0 >= MapSize || y0 >= MapSize) return;
            int cx0 = Mathf.Clamp(x0, 0, MapSize - 1);
            int cx1 = Mathf.Clamp(x1, 0, MapSize - 1);
            int cy0 = Mathf.Clamp(y0, 0, MapSize - 1);
            int cy1 = Mathf.Clamp(y1, 0, MapSize - 1);

            Color32 stoneLine = new Color32(28, 20, 14, 58);

            for (int y = cy0; y <= cy1; y++)
            {
                for (int x = cx0; x <= cx1; x++)
                {
                    int dx = Mathf.Min(x - x0, x1 - x);
                    int dy = Mathf.Min(y - y0, y1 - y);
                    int dEdge = Mathf.Min(dx, dy);

                    if (dEdge == 0 || dEdge == 1)
                    {
                        if (!dashedBorder || (((x + y) >> 2) & 1) == 0)
                            BlendPx(x, y, dEdge == 0 ? outerInk : innerTrim);
                    }
                    else
                    {
                        BlendPx(x, y, fillWash);
                        // Subtle hand-inked masonry flagstone drafting lines inside explored chambers
                        if (addFlagstones && dEdge > 3 && (((x - x0) % 11 == 0) || ((y - y0) % 11 == 0)))
                            BlendPx(x, y, stoneLine);
                    }
                }
            }

            // Carved Gothic stone corner pillars at all 4 chamber corners
            if (addPillars && (x1 - x0) >= 12 && (y1 - y0) >= 12)
            {
                Color32 pillarFill = innerTrim;
                StampCornerPillar(x0 + 1, y0 + 1, pillarFill, outerInk);
                StampCornerPillar(x1 - 1, y0 + 1, pillarFill, outerInk);
                StampCornerPillar(x0 + 1, y1 - 1, pillarFill, outerInk);
                StampCornerPillar(x1 - 1, y1 - 1, pillarFill, outerInk);
            }
        }

        private void StampCornerPillar(int cx, int cy, Color32 fill, Color32 ink)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    bool edge = Mathf.Abs(dx) == 2 || Mathf.Abs(dy) == 2;
                    BlendPx(cx + dx, cy + dy, edge ? ink : fill);
                }
            }
        }

        private void StampOutlinedDiamond(int cx, int cy, int r, Color32 fill, Color32 outline)
        {
            int ro = r + 1;
            for (int dy = -ro; dy <= ro; dy++)
            {
                int y = cy + dy;
                if (y < 0 || y >= MapSize) continue;
                int span = ro - Mathf.Abs(dy);
                for (int dx = -span; dx <= span; dx++)
                {
                    int x = cx + dx;
                    if (x < 0 || x >= MapSize) continue;
                    int manhattan = Mathf.Abs(dx) + Mathf.Abs(dy);
                    _mapPixels[y * MapSize + x] = (manhattan > r) ? outline : fill;
                }
            }
        }

        private void StampPlayerArrow(int cx, int cy, Vector3 fwd, Color32 col)
        {
            // Rotating carved golden Gothic compass chevron with dark obsidian ink outline
            Vector2 dir = new Vector2(fwd.x, fwd.z);
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;
            dir.Normalize();
            Vector2 right = new Vector2(dir.y, -dir.x);

            Color32 ink = new Color32(18, 12, 8, 255);
            Color32 tipHi = new Color32(255, 246, 204, 255);

            // Rasterize sleek arrowhead chevron (tip at +7, side wings at -4.5 +/- 4.8, inner notch at -1.8)
            for (int dy = -8; dy <= 8; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= MapSize) continue;
                for (int dx = -8; dx <= 8; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= MapSize) continue;
                    float f = dx * dir.x + dy * dir.y;
                    float s = Mathf.Abs(dx * right.x + dy * right.y);

                    // Outer dark ink silhouette
                    float maxHalfWOut = (7.8f - f) * 0.44f;
                    bool inOutline = f <= 7.8f && f >= -5.2f && s <= maxHalfWOut && (f >= -2.4f + s * 0.52f);
                    if (!inOutline) continue;

                    // Inner burnished antique-gold arrowhead fill
                    float maxHalfWIn = (6.3f - f) * 0.40f;
                    bool inFill = f <= 6.3f && f >= -4.0f && s <= maxHalfWIn && (f >= -1.4f + s * 0.56f);
                    if (inFill)
                        _mapPixels[py * MapSize + px] = (f > 2.2f && s < 1.2f) ? tipHi : col;
                    else
                        _mapPixels[py * MapSize + px] = ink;
                }
            }
        }

        private void HandleLabTestShortcuts()
        {
            var dw = DungeonWorldBuilder.Instance;
            if (dw == null || dw.LocalHero == null) return;

            if (Input.GetKeyDown(KeyCode.F5))
                dw.AwardExpAndGold(Mathf.RoundToInt(GameDB.ExpToNext(GameSession.I.Profile.level)), 100);

            if (Input.GetKeyDown(KeyCode.F6))
                LootOrbPickup.Spawn(dw.LocalHero.transform.position + dw.LocalHero.transform.forward * 2f, LootRoller.RollItem(GameSession.I.Profile.selectedFloor, 4, 1f));

            if (Input.GetKeyDown(KeyCode.F7) && dw.Rooms.Count > 0)
            {
                var bossRoom = dw.Rooms.Find(r => r.type == RoomType.Boss) ?? dw.Rooms[dw.Rooms.Count - 1];
                Vector3 bossEntry = bossRoom.center + new Vector3(0f, 0f, -bossRoom.length * 0.35f);
                foreach (var h in dw.PartyUnits)
                {
                    if (h == null) continue;
                    if (h.Controller != null) h.Controller.enabled = false;
                    h.transform.position = bossEntry + new Vector3(Random.Range(-2f, 2f), 0f, 0f);
                    if (h.Controller != null) h.Controller.enabled = true;
                }
            }

            if (Input.GetKeyDown(KeyCode.F8))
            {
                for (int i = ActorUnit.AllUnits.Count - 1; i >= 0; i--)
                    if (ActorUnit.AllUnits[i].Team == Team.Monster && !ActorUnit.AllUnits[i].IsDead)
                        ActorUnit.AllUnits[i].ForceKill();
            }
        }
    }

    /// <summary>
    /// Section 4.7 End Game Summary Scene (Screen H: Victory / Defeat Screen):
    /// - Victory uses Antique Gold & Warm Bronze (UI_Panel_Ornate)
    /// - Defeat uses Dark Bronze & Blood Red (UI_Panel_Dialog)
    /// - Displays Dungeon Rewards (EXP, Gold, Boss Status), Combat Statistics, Items Obtained with Icons, and 4 Navigation Buttons
    /// </summary>
    public class EndGameSceneView : MonoBehaviour
    {
        public void Build()
        {
            RunReport rep = GameSession.I.LastRun ?? new RunReport();
            GameAudio.I.PlayMusic(rep.victory ? GameMusic.Victory : GameMusic.Defeat);
            Build3DPodium(rep.victory);

            var canvas = GameUIKit.CreateCanvas("EndGameCanvas");
            var root = canvas.transform;

            Color themeBorder = rep.victory ? GameUIKit.ColGoldBright : GameUIKit.ColDanger;
            Color themeTint   = rep.victory ? new Color(1f, 0.98f, 0.92f, 0.98f) : new Color(0.95f, 0.82f, 0.80f, 0.98f);

            var panel = GameUIKit.MakeStyledPanel("SummaryCard", root,
                rep.victory ? UIPanelStyle.Ornate : UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-640f, -410f), new Vector2(640f, 410f),
                themeTint, themeBorder);

            // Top Crest & Headline
            GameUIKit.MakeIcon("ResultCrest", panel.transform,
                GameUIKit.GetIcon(rep.victory ? "crown" : "skull_boss"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-28f, -66f), new Vector2(28f, -12f));

            string headline = rep.victory
                ? $"VICTORY — KHẢI HOÀN CHINH PHỤC TẦNG {rep.floor}!"
                : $"DEFEAT — NGÃ XUỐNG TẠI HẦM NGỤC TẦNG {rep.floor}";
            GameUIKit.MakeText("Headline", panel.transform, headline, 30, FontStyle.Bold,
                rep.victory ? GameUIKit.ColGoldBright : new Color(0.95f, 0.32f, 0.28f), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -108f), new Vector2(-24f, -62f));

            GameUIKit.MakeGothicDivider("TopDiv", panel.transform,
                new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -122f), new Vector2(0f, -104f));

            // 3 Top Reward Plaques (EXP Gained, Gold Gained, Boss Status)
            var expBadge = GameUIKit.MakeStyledPanel("ExpReward", panel.transform, UIPanelStyle.Notification,
                new Vector2(0.03f, 0.74f), new Vector2(0.33f, 0.84f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("Ic", expBadge.transform, GameUIKit.GetIcon("exp"),
                new Vector2(0.05f, 0.18f), new Vector2(0.22f, 0.82f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeText("Txt", expBadge.transform,
                $"KINH NGHIỆM ĐẠT ĐƯỢC\n<color=#F8DC85>+{rep.expGained} EXP</color> (Lv.{rep.startLevel} → Lv.{rep.endLevel})",
                12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.25f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero);

            var goldBadge = GameUIKit.MakeStyledPanel("GoldReward", panel.transform, UIPanelStyle.Notification,
                new Vector2(0.35f, 0.74f), new Vector2(0.65f, 0.84f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("Ic", goldBadge.transform, GameUIKit.GetIcon("gold"),
                new Vector2(0.05f, 0.18f), new Vector2(0.22f, 0.82f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeText("Txt", goldBadge.transform,
                $"VÀNG CHIẾN LỢI PHẨM\n<color=#F8DC85>+{rep.goldGained} Gold</color> (Tổng: {GameSession.I.Profile.gold} G)",
                12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.25f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero);

            var bossBadge = GameUIKit.MakeStyledPanel("BossReward", panel.transform, UIPanelStyle.Notification,
                new Vector2(0.67f, 0.74f), new Vector2(0.97f, 0.84f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("Ic", bossBadge.transform, GameUIKit.GetIcon("skull_boss"),
                new Vector2(0.05f, 0.18f), new Vector2(0.22f, 0.82f), Vector2.zero, Vector2.zero);
            string bossStatus = rep.victory ? "<color=#68E878>ĐÃ TIÊU DIỆT CHÚA TỂ</color>" : "<color=#F06868>CHƯA HẠ GỤC BOSS</color>";
            GameUIKit.MakeText("Txt", bossBadge.transform,
                $"CHÚA TỂ HẦM NGỤC (BOSS)\n{bossStatus}",
                12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.25f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero);

            int mins = Mathf.FloorToInt(rep.elapsedTime / 60f);
            int secs = Mathf.FloorToInt(rep.elapsedTime % 60f);

            // Left: Combat & Director Statistics (UI_Panel_Character)
            var left = GameUIKit.MakeStyledPanel("StatsBox", panel.transform, UIPanelStyle.Character,
                new Vector2(0.03f, 0.17f), new Vector2(0.49f, 0.72f), Vector2.zero, Vector2.zero);

            string statsBody =
                $"<color=#F8DC85>BIÊN NIÊN SỬ CHIẾN ĐẤU:</color>\n\n" +
                $"• Thời gian hoàn thành: <color=#F8DC85>{mins:00}:{secs:00}</color>\n" +
                $"• Số khu vực vượt qua: <color=#F8DC85>{rep.roomsCleared} / {rep.totalRooms}</color>\n" +
                $"• Quái vật tiêu diệt: <color=#F8DC85>{rep.monstersKilled}</color>\n" +
                $"• Tổng sát thương gây ra: <color=#F8DC85>{rep.damageDealt:0}</color>\n" +
                $"• Tổng sát thương gánh chịu: <color=#EDE0BA>{rep.damageTaken:0}</color>\n" +
                $"• Tổng lượng hồi phục: <color=#8EE89E>{rep.healingDone:0}</color>\n" +
                $"• Phán quyết AI Abyss Director: <color=#D9B057>{rep.directorVerdict}</color>";

            GameUIKit.MakeText("StatsTxt", left.transform, statsBody, 15, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(22f, 18f), new Vector2(-22f, -18f));

            // Right: Looted Items Obtained (UI_Panel_Inventory)
            var right = GameUIKit.MakeStyledPanel("LootBox", panel.transform, UIPanelStyle.Inventory,
                new Vector2(0.51f, 0.17f), new Vector2(0.97f, 0.72f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeIcon("LootIc", right.transform, GameUIKit.GetIcon("bag"),
                new Vector2(0.04f, 0.84f), new Vector2(0.11f, 0.94f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeText("LootTitle", right.transform,
                $"DI VẬT & TRANG BỊ THU ĐƯỢC ({rep.lootedItems.Count}):",
                15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0.13f, 0.83f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);

            if (rep.lootedItems.Count == 0)
            {
                GameUIKit.MakeText("NoLoot", right.transform,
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
                    var row = GameUIKit.MakeStyledPanel("LootRow" + i, right.transform, UIPanelStyle.Standard,
                        new Vector2(0.03f, top - 0.118f), new Vector2(0.97f, top), Vector2.zero, Vector2.zero, null, rc);

                    GameUIKit.MakeIcon("ItIc", row.transform, GameUIKit.GetSlotIcon(it.slot),
                        new Vector2(0.02f, 0.12f), new Vector2(0.11f, 0.88f), Vector2.zero, Vector2.zero);

                    GameUIKit.MakeText("Txt", row.transform,
                        $"[{GameDB.RarityNames[(int)it.rarity]}] {it.name} — <color=#EDE0BA>{it.Summary()}</color>",
                        13, FontStyle.Bold, rc, TextAnchor.MiddleLeft,
                        new Vector2(0.13f, 0f), new Vector2(0.98f, 1f), Vector2.zero, Vector2.zero);
                }
            }

            // 4 Bottom Gothic Action Buttons
            GameUIKit.MakeStyledButton("BtnTown", panel.transform, "VỀ THỊ TRẤN (TOWN)", 16, UIButtonStyle.Secondary,
                new Vector2(0.03f, 0.035f), new Vector2(0.26f, 0.135f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("Town"), GameUIKit.GetIcon("anvil"));

            string replayLabel = rep.victory ? $"TIẾP TỤC TẦNG {rep.floor + 1}" : "CHƠI LẠI PHÓ BẢN";
            GameUIKit.MakeStyledButton("BtnReplay", panel.transform, replayLabel, 16, UIButtonStyle.Primary,
                new Vector2(0.275f, 0.035f), new Vector2(0.535f, 0.135f), Vector2.zero, Vector2.zero, () =>
                {
                    if (rep.victory)
                    {
                        GameSession.I.Profile.selectedFloor = rep.floor + 1;
                        GameSession.I.SaveProfile();
                    }
                    GameSession.GoToScene("Dungeon");
                }, GameUIKit.GetIcon("crossed_swords"));

            GameUIKit.MakeStyledButton("BtnMenu", panel.transform, "MAIN MENU", 16, UIButtonStyle.Secondary,
                new Vector2(0.55f, 0.035f), new Vector2(0.76f, 0.135f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("MainMenu"), GameUIKit.GetIcon("crown"));

            GameUIKit.MakeStyledButton("BtnQuit", panel.transform, "THOÁT GAME", 16, UIButtonStyle.Danger,
                new Vector2(0.775f, 0.035f), new Vector2(0.97f, 0.135f), Vector2.zero, Vector2.zero, () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }, GameUIKit.GetIcon("skull_boss"));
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
        }
    }

    /// <summary>
    /// 3D Town Hub ("Aether Haven") with Ancient Gothic HUD & Interactive Forging/Alchemy Stations.
    /// </summary>
    public class TownSceneBuilder : MonoBehaviour
    {
        private ActorUnit _hero;
        private Text _topInfoTxt;
        private Text _interactPrompt;
        private GameObject _interactBox;
        private GameObject _charModal;
        private GameObject _toastBox;
        private Text _toastTxt;
        private float _toastTimer;

        public void Build()
        {
            HeroPlayerInput.Interactables.Clear();
            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.ForgottenTemple, instant: true);
            GameAudio.I.PlayMusic(GameMusic.Town);

            ModularDungeonArchitect.BuildModularRoomShell(
                transform, Vector3.zero, width: 32f, length: 32f, wallHeight: 5.8f,
                biome: DungeonBiome.ForgottenTemple, openSouthDoor: false, openNorthDoor: false);

            Material stoneMat = PbrMaterialLibrary.GothicStone();
            Material crystalMat = PbrMaterialLibrary.AbyssalCrystal(new Color(0.88f, 0.68f, 0.28f), new Color(1.0f, 0.84f, 0.42f), 2.2f);

            ObjMeshLoader.SpawnPiece("RunicPillarAltar", transform, Vector3.zero, Quaternion.identity, new Vector3(1.8f, 1.05f, 1.8f), stoneMat, addBoxCollider: true);
            ObjMeshLoader.SpawnPiece("AbyssalCrystalCluster", transform, new Vector3(0f, 1.85f, 0f), Quaternion.identity, Vector3.one * 0.95f, crystalMat, addBoxCollider: false);
            ObjMeshLoader.SpawnPiece("GuardianStatue_Gothic", transform, new Vector3(-3.8f, 0f, 12.2f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.15f, stoneMat, addBoxCollider: true);
            ObjMeshLoader.SpawnPiece("GuardianStatue_Gothic", transform, new Vector3(3.8f, 0f, 12.2f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.15f, stoneMat, addBoxCollider: true);

            // Walkable Aged-Oak Wooden Plank Decks & Iron Forge Grate in Town for distinct Stone vs Wood vs Metal footsteps
            ModularDungeonArchitect.BuildWoodenPlankDeck(transform, "TownCenterBridge", new Vector3(0f, 0f, -3.2f), 4.2f, 4.4f);
            ModularDungeonArchitect.BuildWoodenPlankDeck(transform, "BlacksmithWoodDeck", new Vector3(-8f, 0f, 3f), 5.6f, 5.6f);
            ModularDungeonArchitect.BuildWoodenPlankDeck(transform, "AlchemistWoodDeck", new Vector3(8f, 0f, 3f), 5.6f, 5.6f);
            ModularDungeonArchitect.BuildIronGrateDeck(transform, "ForgeIronGrate", new Vector3(-4.2f, 0f, 3f), 3.2f, 4.2f);

            // Blacksmith Station (West)
            CreateTownStation(new Vector3(-8f, 0f, 3f), "Thợ Rèn Cổ Ngữ", new Color(1f, 0.68f, 0.24f),
                "[F] Rèn Trang Bị Cổ Ngữ Mới (80 Gold)", () =>
                {
                    var p = GameSession.I.Profile;
                    if (p.gold < 80) { ShowToast("Không đủ Vàng trong kho (cần 80 Gold)!"); return; }
                    p.gold -= 80;
                    EquipItem item = LootRoller.RollItem(p.highestFloor, 2, 0.45f);
                    GameSession.I.AddItemToBag(item, autoEquipIfBetter: true);
                    _hero.RecalculateStats(true);
                    GameAudio.I.PlaySfx(GameSfx.Loot, 1f);
                    ShowToast($"Đã rèn thành công: [{GameDB.RarityNames[(int)item.rarity]}] {item.name} ({item.Summary()})!");
                });

            // Alchemist Station (East)
            CreateTownStation(new Vector3(8f, 0f, 3f), "Giả Kim Thuật Sư", new Color(0.38f, 0.88f, 0.48f),
                "[F] Điều Chế 2 Bình Hồi Máu (25 Gold)", () =>
                {
                    var p = GameSession.I.Profile;
                    if (p.gold < 25) { ShowToast("Không đủ Vàng trong kho (cần 25 Gold)!"); return; }
                    p.gold -= 25;
                    p.potions += 2;
                    GameSession.I.SaveProfile();
                    GameAudio.I.PlaySfx(GameSfx.Heal, 0.9f);
                    ShowToast($"Đã nhận +2 Bình Máu Cổ Ngữ (Hiện có: {p.potions})!");
                });

            // North Abyssal Dungeon Portal
            WorldExitPortal.Create(transform, new Vector3(0f, 0f, 11.5f),
                "[F] BƯỚC VÀO CỔNG HẦM NGỤC ABYSSAL DUNGEON", () => GameSession.GoToScene("Dungeon"));

            // Spawn Player Hero
            var heroGo = new GameObject("TownHero");
            heroGo.transform.position = new Vector3(0f, 0f, -6f);
            _hero = heroGo.AddComponent<ActorUnit>();
            _hero.InitHero(GameSession.I.Profile.selectedClass, GameSession.I.Profile.selectedBuild,
                GameSession.I.Profile.level, GameSession.I.Profile.heroName, true, 0);
            heroGo.AddComponent<HeroPlayerInput>();

            if (Camera.main != null)
            {
                var cam = Camera.main.GetComponent<OrbitCamera3D>();
                if (cam == null) cam = Camera.main.gameObject.AddComponent<OrbitCamera3D>();
                cam.Target = heroGo.transform;
                cam.AllowCursorLock = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            BuildTownHUD();
        }

        private void CreateTownStation(Vector3 pos, string title, Color glowCol, string prompt, System.Action onUse)
        {
            var st = new GameObject(title);
            st.transform.SetParent(transform, false);
            st.transform.position = pos;

            var baseMat = PbrMaterialLibrary.GothicStone();
            var orbMat = CharacterVisualFactory.MakeMat(glowCol, 0.85f, 0.1f, glowCol * 2f);
            CharacterVisualFactory.Prim(PrimitiveType.Cube, "Anvil", st.transform, new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 1.6f), baseMat, default, true);
            CharacterVisualFactory.Prim(PrimitiveType.Sphere, "Beacon", st.transform, new Vector3(0f, 1.85f, 0f), Vector3.one * 0.55f, orbMat);

            var lbl = new GameObject("Sign").AddComponent<TextMesh>();
            lbl.transform.SetParent(st.transform, false);
            lbl.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            lbl.text = title;
            lbl.fontSize = 40;
            lbl.characterSize = 0.08f;
            lbl.anchor = TextAnchor.MiddleCenter;
            lbl.fontStyle = FontStyle.Bold;
            lbl.color = glowCol;

            WorldExitPortal.Create(st.transform, Vector3.zero, prompt, onUse);
        }

        private void BuildTownHUD()
        {
            var canvas = GameUIKit.CreateCanvas("TownHUD");
            var root = canvas.transform;

            var top = GameUIKit.MakeStyledPanel("TopBar", root, UIPanelStyle.Ornate,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -82f), new Vector2(-24f, -12f));

            GameUIKit.MakeIcon("TownCrest", top.transform, GameUIKit.GetIcon("anvil"),
                new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(18f, 0f), new Vector2(62f, 0f));

            _topInfoTxt = GameUIKit.MakeText("Info", top.transform, "", 18, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.54f, 1f), new Vector2(72f, 0f), Vector2.zero);

            GameUIKit.MakeStyledButton("BtnBag", top.transform, "Hành Trang & Cổ Ngữ [I]", 14, UIButtonStyle.Primary,
                new Vector2(0.55f, 0.16f), new Vector2(0.71f, 0.84f), Vector2.zero, Vector2.zero,
                () => _charModal.SetActive(!_charModal.activeSelf), GameUIKit.GetIcon("bag"));

            GameUIKit.MakeStyledButton("BtnLobby", top.transform, "Sảnh Tổ Đội (Lobby)", 14, UIButtonStyle.Secondary,
                new Vector2(0.72f, 0.16f), new Vector2(0.86f, 0.84f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("Lobby"), GameUIKit.GetIcon("crossed_swords"));

            GameUIKit.MakeStyledButton("BtnMenu", top.transform, "Main Menu", 14, UIButtonStyle.Secondary,
                new Vector2(0.87f, 0.16f), new Vector2(0.985f, 0.84f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("MainMenu"), GameUIKit.GetIcon("crown"));

            var intImg = GameUIKit.MakeStyledPanel("InteractPrompt", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 0.16f), new Vector2(0.5f, 0.16f), new Vector2(-280f, -26f), new Vector2(280f, 26f));
            _interactBox = intImg.gameObject;
            _interactPrompt = GameUIKit.MakeText("Txt", intImg.transform, "", 17, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _interactBox.SetActive(false);

            var toastImg = GameUIKit.MakeStyledPanel("ToastBanner", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.25f), new Vector2(-440f, -26f), new Vector2(440f, 26f));
            _toastBox = toastImg.gameObject;
            _toastTxt = GameUIKit.MakeText("Toast", toastImg.transform, "", 17, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f));
            _toastBox.SetActive(false);

            _charModal = GameUIKit.BuildCharacterSheetModal(root, () => _hero, null);
            HeroPlayerInput.OnToggleInventory = () => _charModal.SetActive(!_charModal.activeSelf);
        }

        private void ShowToast(string msg)
        {
            if (_toastBox != null) _toastBox.SetActive(true);
            _toastTxt.text = msg;
            _toastTimer = 3.5f;
        }

        private void Update()
        {
            var p = GameSession.I.Profile;
            ClassDef cls = GameDB.GetClass(p.selectedClass);
            if (_topInfoTxt != null)
                _topInfoTxt.text = $"THÁNH ĐỊA AETHER HAVEN  •  {cls.name} Lv.{p.level}  •  Vàng: <color=#F8DC85>{p.gold} G</color>  •  Bình máu: {p.potions}  •  Tầng: {p.selectedFloor}";

            var inp = _hero != null ? _hero.GetComponent<HeroPlayerInput>() : null;
            if (inp != null && inp.NearestInteractable != null)
            {
                _interactBox.SetActive(true);
                _interactPrompt.text = inp.NearestInteractable.GetPrompt();
            }
            else if (_interactBox != null) _interactBox.SetActive(false);

            if (_toastTimer > 0f) _toastTimer -= Time.deltaTime;
            else if (_toastBox != null && _toastBox.activeSelf) _toastBox.SetActive(false);
        }
    }
}
