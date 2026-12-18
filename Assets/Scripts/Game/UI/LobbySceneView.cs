using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// Section 4.2 Multiplayer Lobby & Party Management Scene UI (PHASE 4):
    /// - 3–4 3D Heroes standing on carved Gothic stone & antique bronze pedestals
    /// - Left Ornate Lobby Command Panel (Create Room, Party Size, LAN Host/Join, 4 Tactical Presets, Floor Difficulty, Start Dungeon)
    /// - 4 Ornate Gothic Party Member Cards with framed Class Portrait, Level/Role badge, Class arrows, and Ready Seal
    /// </summary>
    public class LobbySceneView : MonoBehaviour
    {
        [SerializeField] private Canvas _canvas;
        [SerializeField] private Text _roomHeaderTxt;
        [SerializeField] private Text _netStatusTxt;
        [SerializeField] private Text _floorTxt;
        [SerializeField] private Text _onlineCodeTxt;
        [SerializeField] private Button _startDungeonBtn;
        [SerializeField] private InputField _roomCodeInput;
        [SerializeField] private InputField _relayUrlInput;
        [SerializeField] private InputField _ipInput;
        [SerializeField] private GameObject _accountModal;
        [SerializeField] private GameObject _updateModalGo;
        private GameUIKit.UpdateModalHandle _updateModal;
        [SerializeField] private GameObject _joinNoticeBox;
        [SerializeField] private Text _joinNoticeTxt;
        private float _joinNoticeTimer;
        [SerializeField] private Button _btnModeCoop;
        [SerializeField] private Button _btnModePvp;
        [SerializeField] private Button _btnModePvp2v2;
        [SerializeField] private Text _pvpMapTitleTxt;
        [SerializeField] private Text _pvpMapDescTxt;
        [SerializeField] private Text _pvpVsBadgeTxt;
        [SerializeField] private Button _btnSwapTeams2v2;
        [SerializeField] private GameObject _coopSectionGroup;
        [SerializeField] private GameObject _pvpSectionGroup;
        [SerializeField] private Button _btnBo1, _btnBo3, _btnBo5, _btnPvpBalance;
        [SerializeField] private GameObject _pvpVsBadge;
        [SerializeField] private GameObject[] _slotCards = new GameObject[4];
        [SerializeField] private Image[] _slotPortraits = new Image[4];
        [SerializeField] private Text[] _slotTitleTxts = new Text[4];
        [SerializeField] private Text[] _slotSubTxts = new Text[4];
        [SerializeField] private Button[] _readyBtns = new Button[4];
        [SerializeField] private Image[] _readyIcons = new Image[4];
        [SerializeField] private Button[] _prevClassBtns = new Button[4];
        [SerializeField] private Button[] _nextClassBtns = new Button[4];
        [SerializeField] private Button[] _swapTeamBtns = new Button[4];
        [SerializeField] private Transform _stageRoot;
        [SerializeField] private GameObject[] _stageModels = new GameObject[4];
        [SerializeField] private int[] _stageBakedClassIds = new int[] { -1, -1, -1, -1 };
        [SerializeField] private int[] _stageBakedBuildIds = new int[] { -1, -1, -1, -1 };
        [SerializeField] private bool _stageBakedPvp = false;

        [SerializeField] private Button _btnLobbyAcc;
        [SerializeField] private Button _btnBackMenu;
        [SerializeField] private Button _btnHostOnline;
        [SerializeField] private Button _btnCopyCode;
        [SerializeField] private Button _btnLeaveNet;
        [SerializeField] private Button _btnJoinOnline;
        [SerializeField] private Button _btnHostLan;
        [SerializeField] private Button _btnJoinLan;
        [SerializeField] private Button _btnToggleSize;
        [SerializeField] private Button[] _presetBtns = new Button[4];
        [SerializeField] private Button _btnFloorMinus;
        [SerializeField] private Button _btnFloorPlus;
        [SerializeField] private Button _btnCustomizeClass;

        public void Build()
        {
            if (Application.isPlaying) GameAudio.I.PlayMusic(GameMusic.MainMenu);
            Build3DLobbyStage();

            _canvas = GameUIKit.CreateCanvas("LobbyCanvas");
            var root = _canvas.transform;
            GameUIKit.MakeSanctuaryAtmosphericVignette(root);

            // Top Ornate Gothic Header Bar
            var top = GameUIKit.MakeStyledPanel("TopBar", root, UIPanelStyle.Ornate,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -84f), new Vector2(-24f, -12f));

            GameUIKit.MakeIcon("TopCrest", top.transform, GameUIKit.GetIcon("crown"),
                new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(18f, 0f), new Vector2(64f, 0f));

            _roomHeaderTxt = GameUIKit.MakeText("RoomTitle", top.transform, "", 22, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.46f, 1f), new Vector2(74f, 0f), Vector2.zero);

            _netStatusTxt = GameUIKit.MakeText("NetStatus", top.transform, "", 13, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleRight,
                new Vector2(0.44f, 0f), new Vector2(0.73f, 1f), Vector2.zero, new Vector2(-12f, 0f));

            _btnLobbyAcc = GameUIKit.MakeStyledButton("BtnLobbyAcc", top.transform, "TÀI KHOẢN", 13, UIButtonStyle.Primary,
                new Vector2(0.74f, 0.16f), new Vector2(0.845f, 0.84f), Vector2.zero, Vector2.zero, null);

            _btnBackMenu = GameUIKit.MakeStyledButton("BackMenu", top.transform, "← MAIN MENU", 14, UIButtonStyle.Secondary,
                new Vector2(0.855f, 0.16f), new Vector2(0.985f, 0.84f), Vector2.zero, Vector2.zero, null);

            // Prominent Top-Center Join/Leave Notification Toast Banner
            var noticeImg = GameUIKit.MakeStyledPanel("LobbyJoinNotice", root, UIPanelStyle.Notification,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-310f, -152f), new Vector2(310f, -96f),
                null, GameUIKit.ColGoldBright);
            noticeImg.raycastTarget = false;
            _joinNoticeBox = noticeImg.gameObject;
            _joinNoticeTxt = GameUIKit.MakeText("NoticeTxt", noticeImg.transform, "", 16, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(20f, 10f), new Vector2(-20f, -10f));
            _joinNoticeTxt.raycastTarget = false;
            _joinNoticeBox.SetActive(false);

            // Left Party & Room Command Panel (UI_Panel_Lobby)
            var left = GameUIKit.MakeStyledPanel("LeftControls", root, UIPanelStyle.Lobby,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(24f, 24f), new Vector2(464f, -96f));

            GameUIKit.MakeText("Sec1", left.transform, "CHƠI ONLINE (MÃ PHÒNG) & LAN CO-OP", 14, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -46f), new Vector2(-20f, -18f));

            // Row 1: Host Online Room (6-char Join Code) + Copy Code / Disconnect
            _btnHostOnline = GameUIKit.MakeStyledButton("HostOnline", left.transform, "Tạo Phòng Online", 13, UIButtonStyle.Primary,
                new Vector2(0.045f, 1f), new Vector2(0.515f, 1f), new Vector2(0f, -90f), new Vector2(0f, -50f), null);

            _btnCopyCode = GameUIKit.MakeStyledButton("CopyCode", left.transform, "Copy Mã", 12, UIButtonStyle.Secondary,
                new Vector2(0.535f, 1f), new Vector2(0.755f, 1f), new Vector2(0f, -90f), new Vector2(0f, -50f), null);

            _btnLeaveNet = GameUIKit.MakeStyledButton("LeaveNet", left.transform, "Ngắt", 12, UIButtonStyle.Secondary,
                new Vector2(0.770f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -90f), new Vector2(0f, -50f), null);

            // Row 2: Active Online Code Display + Join by 6-digit numeric Code
            var codeBg = GameUIKit.MakeStyledPanel("RoomCodeBox", left.transform, UIPanelStyle.Inventory,
                new Vector2(0.045f, 1f), new Vector2(0.545f, 1f), new Vector2(0f, -136f), new Vector2(0f, -96f));
            var codePh = GameUIKit.MakeText("Placeholder", codeBg.transform, "Nhập mã số (VD: 482916)", 12, FontStyle.Italic, new Color(0.65f, 0.60f, 0.50f, 0.72f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            var codeTxt = GameUIKit.MakeText("Text", codeBg.transform, "", 15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            _roomCodeInput = codeBg.gameObject.AddComponent<InputField>();
            _roomCodeInput.textComponent = codeTxt;
            _roomCodeInput.placeholder = codePh;
            _roomCodeInput.contentType = InputField.ContentType.IntegerNumber;
            _roomCodeInput.characterLimit = 6;

            _btnJoinOnline = GameUIKit.MakeStyledButton("JoinOnline", left.transform, "Vào Phòng Online", 13, UIButtonStyle.Primary,
                new Vector2(0.560f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -136f), new Vector2(0f, -96f), null);

            // Row 3: Relay Server URL (editable wss:// or ws://, persisted in PlayerPrefs)
            string initRelayUrl = Application.isPlaying ? LanRoomBridge.I.RelayUrl : "wss://abyssal-relay.azure.local";
            GameUIKit.MakeText("RelayLbl", left.transform, "Relay:", 12, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0.048f, 1f), new Vector2(0.195f, 1f), new Vector2(2f, -176f), new Vector2(0f, -142f));
            var relayBg = GameUIKit.MakeStyledPanel("RelayBox", left.transform, UIPanelStyle.Inventory,
                new Vector2(0.20f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -176f), new Vector2(0f, -142f));
            relayBg.gameObject.AddComponent<RectMask2D>().padding = new Vector4(10f, 4f, 10f, 4f);
            var relayTxt = GameUIKit.MakeText("Text", relayBg.transform, initRelayUrl, 11, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
            relayTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            _relayUrlInput = relayBg.gameObject.AddComponent<InputField>();
            _relayUrlInput.lineType = InputField.LineType.SingleLine;
            _relayUrlInput.textComponent = relayTxt;
            _relayUrlInput.text = initRelayUrl;

            // Row 4: LAN IP Direct Fallback + Party Size 3/4
            _btnHostLan = GameUIKit.MakeStyledButton("HostLan", left.transform, "Host LAN", 12, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.285f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f), null);

            var ipBg = GameUIKit.MakeStyledPanel("IpBox", left.transform, UIPanelStyle.Inventory,
                new Vector2(0.300f, 1f), new Vector2(0.560f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f));
            var ipTxt = GameUIKit.MakeText("Text", ipBg.transform, "127.0.0.1", 12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
            _ipInput = ipBg.gameObject.AddComponent<InputField>();
            _ipInput.textComponent = ipTxt;
            _ipInput.text = "127.0.0.1";

            _btnJoinLan = GameUIKit.MakeStyledButton("JoinLan", left.transform, "Join LAN", 12, UIButtonStyle.Secondary,
                new Vector2(0.575f, 1f), new Vector2(0.775f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f), null);

            _btnToggleSize = GameUIKit.MakeStyledButton("ToggleSize", left.transform, "3/4", 12, UIButtonStyle.Secondary,
                new Vector2(0.790f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f), null);

            _onlineCodeTxt = GameUIKit.MakeText("OnlineBanner", left.transform, "", 12, FontStyle.Bold, new Color(0.65f, 0.88f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -244f), new Vector2(0f, -220f));

            GameUIKit.MakeGothicDivider("Div1", left.transform,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -258f), new Vector2(0f, -246f));

            // Section 2: 3-Way Mode Selector (Co-op 4P vs Solo 1v1 vs Team 2v2 PvP Arena)
            _btnModeCoop = GameUIKit.MakeStyledButton("ModeCoop", left.transform, "CO-OP (4P)", 11, UIButtonStyle.Selected,
                new Vector2(0.045f, 1f), new Vector2(0.335f, 1f), new Vector2(0f, -296f), new Vector2(0f, -260f), null);

            _btnModePvp = GameUIKit.MakeStyledButton("ModePvp", left.transform, "SOLO 1v1", 11, UIButtonStyle.Secondary,
                new Vector2(0.352f, 1f), new Vector2(0.648f, 1f), new Vector2(0f, -296f), new Vector2(0f, -260f), null);

            _btnModePvp2v2 = GameUIKit.MakeStyledButton("ModePvp2v2", left.transform, "ĐỘI 2v2", 11, UIButtonStyle.Secondary,
                new Vector2(0.665f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -296f), new Vector2(0f, -260f), null);

            // CO-OP Section Container (Tactical Presets + Floor Difficulty)
            var coopGrpRt = GameUIKit.MakeRect("CoopSectionGroup", left.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 148f), new Vector2(0f, -302f));
            _coopSectionGroup = coopGrpRt.gameObject;

            GameUIKit.MakeText("Sec2", coopGrpRt, "ĐỘI HÌNH CHIẾN THUẬT MẪU:", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -26f), new Vector2(-20f, -2f));

            string[] presetNames =
            {
                "Tổ đội Cân bằng (Knight + Mage + Ranger + Cleric)",
                "Tổ đội Công Kích (Berserker + Assassin + Mage + Ranger)",
                "Tổ đội Thành Trì (Knight + Guardian + Druid + Cleric)",
                "Tổ đội Khống Chế (Guardian + Mage + Warlock + Ranger)"
            };
            for (int i = 0; i < 4; i++)
            {
                float topY = -30f - i * 40f;
                _presetBtns[i] = GameUIKit.MakeStyledButton("Preset" + i, coopGrpRt, presetNames[i], 12, UIButtonStyle.Secondary,
                    new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, topY - 35f), new Vector2(0f, topY), null);
            }

            GameUIKit.MakeGothicDivider("Div2", coopGrpRt,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -206f), new Vector2(0f, -194f));

            // Section 3: Dungeon Floor Difficulty Selector
            GameUIKit.MakeText("Sec3", coopGrpRt, "ĐỘ KHÓ TẦNG HẦM NGỤC:", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -234f), new Vector2(-20f, -208f));

            _btnFloorMinus = GameUIKit.MakeStyledButton("FloorMinus", coopGrpRt, "-", 22, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.20f, 1f), new Vector2(0f, -280f), new Vector2(0f, -238f), null);

            var floorFrame = GameUIKit.MakeStyledPanel("FloorBadge", coopGrpRt, UIPanelStyle.Inventory,
                new Vector2(0.22f, 1f), new Vector2(0.78f, 1f), new Vector2(0f, -280f), new Vector2(0f, -238f));
            _floorTxt = GameUIKit.MakeText("FloorLbl", floorFrame.transform, "", 14, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

            _btnFloorPlus = GameUIKit.MakeStyledButton("FloorPlus", coopGrpRt, "+", 22, UIButtonStyle.Secondary,
                new Vector2(0.80f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -280f), new Vector2(0f, -238f), null);

            // PVP 1v1 Section Container (Arena Rules, BO1/BO3/BO5, Balanced Stats)
            var pvpGrpRt = GameUIKit.MakeRect("PvpSectionGroup", left.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 148f), new Vector2(0f, -302f));
            _pvpSectionGroup = pvpGrpRt.gameObject;

            var pvpCard = GameUIKit.MakeStyledPanel("PvpArenaInfoCard", pvpGrpRt, UIPanelStyle.Notification,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -126f), new Vector2(0f, -6f),
                null, GameUIKit.ColDanger);
            _pvpMapTitleTxt = GameUIKit.MakeText("PvpMapTitle", pvpCard.transform, "ĐẤU TRƯỜNG HUYẾT NGUYỆT GOTHIC (1 vs 1)", 14, FontStyle.Bold, new Color(1f, 0.72f, 0.45f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.64f), new Vector2(1f, 0.94f), new Vector2(14f, 0f), new Vector2(-14f, 0f));
            _pvpMapDescTxt = GameUIKit.MakeText("PvpMapDesc", pvpCard.transform,
                "• Sân đấu bát giác đối xứng 28m + 4 trụ đá chiến thuật\n" +
                "• Giới hạn tối đa 3 lần hồi máu/hiệp • [G] Đỡ Đòn • [C] Giải CC\n" +
                "• Tạo Phòng Online lấy mã 6 số, hoặc vào đấu tập với Bot AI",
                12, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.64f), new Vector2(18f, 4f), new Vector2(-16f, 0f));

            GameUIKit.MakeText("PvpBoLbl", pvpGrpRt, "THỂ THỨC TRẬN ĐẤU:", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -158f), new Vector2(-20f, -134f));

            _btnBo1 = GameUIKit.MakeStyledButton("PvpBo1", pvpGrpRt, "BO1 (1 Hiệp)", 12, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.335f, 1f), new Vector2(0f, -200f), new Vector2(0f, -162f), null);
            _btnBo3 = GameUIKit.MakeStyledButton("PvpBo3", pvpGrpRt, "BO3 (Thắng 2)", 12, UIButtonStyle.Selected,
                new Vector2(0.355f, 1f), new Vector2(0.645f, 1f), new Vector2(0f, -200f), new Vector2(0f, -162f), null);
            _btnBo5 = GameUIKit.MakeStyledButton("PvpBo5", pvpGrpRt, "BO5 (Thắng 3)", 12, UIButtonStyle.Secondary,
                new Vector2(0.665f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -200f), new Vector2(0f, -162f), null);

            _btnPvpBalance = GameUIKit.MakeStyledButton("PvpBalanceToggle", pvpGrpRt, "Cân bằng Chỉ số PvP (Lv.20): BẬT", 13, UIButtonStyle.Selected,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -252f), new Vector2(0f, -212f), null);

            _btnSwapTeams2v2 = GameUIKit.MakeStyledButton("PvpSwapTeams2v2", pvpGrpRt, "ĐẢO VỊ TRÍ ĐỒNG ĐỘI ↔ ĐỐI THỦ (2v2)", 12, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -296f), new Vector2(0f, -258f), null);

            // Center 3D VS Plaque shown ONLY in PvP (1v1 or 2v2)
            var vsPanel = GameUIKit.MakeStyledPanel("LobbyVsBadge", root, UIPanelStyle.Notification,
                new Vector2(0.62f, 0.50f), new Vector2(0.62f, 0.50f), new Vector2(-78f, -38f), new Vector2(78f, 38f),
                null, GameUIKit.ColDanger);
            vsPanel.raycastTarget = false;
            _pvpVsBadgeTxt = GameUIKit.MakeText("VsTxt", vsPanel.transform, "1 vs 1", 28, FontStyle.Bold, new Color(1f, 0.80f, 0.36f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _pvpVsBadgeTxt.raycastTarget = false;
            _pvpVsBadge = vsPanel.gameObject;
            _pvpVsBadge.SetActive(false);

            // Bottom Action Buttons
            _btnCustomizeClass = GameUIKit.MakeStyledButton("CustomizeClass", left.transform,
                "CHỌN CLASS & BUILD CHI TIẾT →", 15, UIButtonStyle.Tab,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 88f), new Vector2(0f, 140f),
                null, GameUIKit.GetIcon("crown"));

            _startDungeonBtn = GameUIKit.MakeStyledButton("StartDungeon", left.transform,
                "VÀO PHÓ BẢN (START DUNGEON)", 18, UIButtonStyle.Primary,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 18f), new Vector2(0f, 78f),
                null, GameUIKit.GetIcon("crossed_swords"));

            // Bottom-Right: 4 Ornate Gothic Party Member Cards
            for (int i = 0; i < 4; i++)
            {
                float xMin = 0.25f + i * 0.184f;
                float xMax = xMin + 0.174f;

                var card = GameUIKit.MakeStyledPanel("SlotCard" + i, root, UIPanelStyle.Character,
                    new Vector2(xMin, 0f), new Vector2(xMax, 0f), new Vector2(0f, 24f), new Vector2(0f, 304f));
                _slotCards[i] = card.gameObject;

                // Portrait Frame
                var pFrame = GameUIKit.MakeStyledPanel("PortraitFrame", card.transform, UIPanelStyle.Inventory,
                    new Vector2(0.07f, 0.56f), new Vector2(0.42f, 0.90f), Vector2.zero, Vector2.zero);

                var pImg = GameUIKit.MakePanel("Ic", pFrame.transform,
                    new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero, Color.white);
                pImg.preserveAspect = true;
                _slotPortraits[i] = pImg;

                _slotTitleTxts[i] = GameUIKit.MakeText("SlotTitle", card.transform, "", 15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0.45f, 0.56f), new Vector2(0.93f, 0.90f), Vector2.zero, Vector2.zero);

                _slotSubTxts[i] = GameUIKit.MakeText("SlotSub", card.transform, "", 12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.07f, 0.37f), new Vector2(0.93f, 0.54f), Vector2.zero, Vector2.zero);

                _prevClassBtns[i] = GameUIKit.MakeStyledButton("PrevCls", card.transform, "◄", 14, UIButtonStyle.Secondary,
                    new Vector2(0.07f, 0.21f), new Vector2(0.28f, 0.35f), Vector2.zero, Vector2.zero, null);

                GameUIKit.MakeText("CycleHint", card.transform, "Đổi Class", 12, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                    new Vector2(0.28f, 0.21f), new Vector2(0.72f, 0.35f), Vector2.zero, Vector2.zero);

                _nextClassBtns[i] = GameUIKit.MakeStyledButton("NextCls", card.transform, "►", 14, UIButtonStyle.Secondary,
                    new Vector2(0.72f, 0.21f), new Vector2(0.93f, 0.35f), Vector2.zero, Vector2.zero, null);

                _readyBtns[i] = GameUIKit.MakeStyledButton("ReadyBtn", card.transform, "SẴN SÀNG", 13, UIButtonStyle.Selected,
                    new Vector2(0.07f, 0.06f), new Vector2(0.93f, 0.19f), Vector2.zero, Vector2.zero,
                    null, GameUIKit.GetIcon("check_seal"));

                var btnIc = _readyBtns[i].transform.Find("BtnIcon")?.GetComponent<Image>();
                _readyIcons[i] = btnIc;

                // Dedicated per-card Team Swap button shown above card in 2v2 mode (both Host & Online Client can switch teams!)
                _swapTeamBtns[i] = GameUIKit.MakeStyledButton("SwapTeamBtn", card.transform, "⇄ ĐỔI PHE", 11, UIButtonStyle.Tab,
                    new Vector2(0.14f, 1.015f), new Vector2(0.86f, 1.135f), Vector2.zero, Vector2.zero, null);
                _swapTeamBtns[i].gameObject.SetActive(false);
            }

            _accountModal = GameUIKit.BuildAccountModal(root, RefreshUI, allowSkipClose: true);
            _updateModal = GameUIKit.BuildUpdateModal(root);
            _updateModalGo = _updateModal != null ? _updateModal.Root : null;

            if (Application.isPlaying)
            {
                WireLobbyCallbacksAndEvents();
            }
            RefreshUI();
        }

        public void BindPrebaked()
        {
            GameAudio.I.PlayMusic(GameMusic.MainMenu);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

            if (_stageRoot != null)
            {
                ModularDungeonArchitect.AttachRuntimeStageAmbientVfx(_stageRoot, new Vector3(0.95f, 0f, 0.0f));
                ModularDungeonArchitect.AttachRuntimeLightFixtureVfx(_stageRoot);
            }

            if (_accountModal != null) GameUIKit.BindAccountModal(_accountModal, RefreshUI, allowSkipClose: true);
            if (_updateModalGo != null) _updateModal = GameUIKit.BindUpdateModal(_updateModalGo);
            if (_relayUrlInput != null) _relayUrlInput.text = LanRoomBridge.I.RelayUrl;

            EnsurePvp2v2ControlsForPrebaked();
            WireLobbyCallbacksAndEvents();
            RefreshUI();
        }

        /// <summary>
        /// Upgrades already-prebaked Lobby.unity hierarchy cleanly at runtime if 2v2 button/refs were not yet serialized.
        /// </summary>
        private void EnsurePvp2v2ControlsForPrebaked()
        {
            if (_btnModeCoop != null)
            {
                var rt = _btnModeCoop.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.045f, 1f);
                    rt.anchorMax = new Vector2(0.335f, 1f);
                    rt.offsetMin = new Vector2(0f, -296f);
                    rt.offsetMax = new Vector2(0f, -260f);
                }
                var lbl = _btnModeCoop.transform.Find("Label")?.GetComponent<Text>();
                if (lbl != null) { lbl.text = "CO-OP (4P)"; lbl.fontSize = 11; }
            }
            if (_btnModePvp != null)
            {
                var rt = _btnModePvp.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.352f, 1f);
                    rt.anchorMax = new Vector2(0.648f, 1f);
                    rt.offsetMin = new Vector2(0f, -296f);
                    rt.offsetMax = new Vector2(0f, -260f);
                }
                var lbl = _btnModePvp.transform.Find("Label")?.GetComponent<Text>();
                if (lbl != null) { lbl.text = "SOLO 1v1"; lbl.fontSize = 11; }
            }
            if (_btnModePvp2v2 == null && _btnModePvp != null)
            {
                Transform leftParent = _btnModePvp.transform.parent;
                var existing = leftParent != null ? leftParent.Find("ModePvp2v2")?.GetComponent<Button>() : null;
                _btnModePvp2v2 = existing != null
                    ? existing
                    : GameUIKit.MakeStyledButton("ModePvp2v2", leftParent, "ĐỘI 2v2", 11, UIButtonStyle.Secondary,
                        new Vector2(0.665f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -296f), new Vector2(0f, -260f), null);
            }
            if (_pvpSectionGroup != null)
            {
                if (_pvpMapTitleTxt == null)
                    _pvpMapTitleTxt = _pvpSectionGroup.transform.Find("PvpArenaInfoCard/PvpMapTitle")?.GetComponent<Text>();
                if (_pvpMapDescTxt == null)
                    _pvpMapDescTxt = _pvpSectionGroup.transform.Find("PvpArenaInfoCard/PvpMapDesc")?.GetComponent<Text>();
                if (_btnSwapTeams2v2 == null)
                {
                    var existingSwap = _pvpSectionGroup.transform.Find("PvpSwapTeams2v2")?.GetComponent<Button>();
                    _btnSwapTeams2v2 = existingSwap != null
                        ? existingSwap
                        : GameUIKit.MakeStyledButton("PvpSwapTeams2v2", _pvpSectionGroup.transform, "ĐẢO VỊ TRÍ ĐỒNG ĐỘI ↔ ĐỐI THỦ (2v2)", 12, UIButtonStyle.Secondary,
                            new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -296f), new Vector2(0f, -258f), null);
                }
            }
            if (_pvpVsBadge != null && _pvpVsBadgeTxt == null)
                _pvpVsBadgeTxt = _pvpVsBadge.transform.Find("VsTxt")?.GetComponent<Text>();

            if (_swapTeamBtns == null || _swapTeamBtns.Length != 4)
                _swapTeamBtns = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                if (_swapTeamBtns[i] == null && _slotCards[i] != null)
                {
                    var existingSwapBtn = _slotCards[i].transform.Find("SwapTeamBtn")?.GetComponent<Button>();
                    _swapTeamBtns[i] = existingSwapBtn != null
                        ? existingSwapBtn
                        : GameUIKit.MakeStyledButton("SwapTeamBtn", _slotCards[i].transform, "⇄ ĐỔI PHE", 11, UIButtonStyle.Tab,
                            new Vector2(0.14f, 1.015f), new Vector2(0.86f, 1.135f), Vector2.zero, Vector2.zero, null);
                    _swapTeamBtns[i].gameObject.SetActive(false);
                }
            }
        }

        private void WireLobbyCallbacksAndEvents()
        {
            GameUIKit.RebindButton(_btnLobbyAcc, () =>
            {
                if (_accountModal != null)
                {
                    _accountModal.transform.SetAsLastSibling();
                    _accountModal.SetActive(true);
                }
            });
            GameUIKit.RebindButton(_btnBackMenu, () => GameSession.GoToScene("MainMenu"));
            GameUIKit.RebindButton(_btnHostOnline, () =>
            {
                LanRoomBridge.I.HostOnlineRoom(_relayUrlInput != null ? _relayUrlInput.text : null);
                RefreshStatusTextOnly();
            });
            GameUIKit.RebindButton(_btnCopyCode, () =>
            {
                string code = !string.IsNullOrEmpty(LanRoomBridge.I.OnlineRoomCode) ? LanRoomBridge.I.OnlineRoomCode : GameSession.I.RoomCode;
                GUIUtility.systemCopyBuffer = code;
                LanRoomBridge.I.StatusText = $"Đã copy mã phòng [{code}] — gửi cho bạn bè!";
                RefreshStatusTextOnly();
            });
            GameUIKit.RebindButton(_btnLeaveNet, () =>
            {
                LanRoomBridge.I.StopNetwork();
                GameSession.I.CreateDefaultRoom();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnJoinOnline, () =>
            {
                LanRoomBridge.I.JoinOnlineRoom(_roomCodeInput != null ? _roomCodeInput.text : "", _relayUrlInput != null ? _relayUrlInput.text : null);
                RefreshStatusTextOnly();
            });
            if (_relayUrlInput != null)
            {
                _relayUrlInput.onEndEdit.RemoveAllListeners();
                _relayUrlInput.onEndEdit.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) LanRoomBridge.I.RelayUrl = v; });
            }
            GameUIKit.RebindButton(_btnHostLan, () =>
            {
                LanRoomBridge.I.StartHost(7777);
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnJoinLan, () =>
            {
                LanRoomBridge.I.JoinHost(_ipInput != null ? _ipInput.text : "127.0.0.1", 7777);
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnToggleSize, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                int next = GameSession.I.ActivePartyCount() == 4 ? 3 : 4;
                GameSession.I.SetPartySize(next);
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnModeCoop, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.SetPvpMode(false, 1);
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnModePvp, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.SetPvpMode(true, 1);
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnModePvp2v2, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.SetPvpMode(true, 2);
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnSwapTeams2v2, () =>
            {
                if (!GameSession.I.IsPvp2v2) return;
                LanRoomBridge.I.RequestSwapSlotTeam(LanRoomBridge.I.LocalSlotIndex);
                RefreshUI();
            });
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                GameUIKit.RebindButton(_presetBtns[i], () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.ApplyPartyPreset(idx);
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });
            }
            GameUIKit.RebindButton(_btnFloorMinus, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.Profile.selectedFloor = Mathf.Max(1, GameSession.I.Profile.selectedFloor - 1);
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnFloorPlus, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                int maxUnlock = Mathf.Max(3, GameSession.I.Profile.highestFloor + 1);
                GameSession.I.Profile.selectedFloor = Mathf.Min(maxUnlock, GameSession.I.Profile.selectedFloor + 1);
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnBo1, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.PvpBestOf = 1;
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnBo3, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.PvpBestOf = 3;
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnBo5, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.PvpBestOf = 5;
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnPvpBalance, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient) return;
                GameSession.I.PvpBalancedStats = !GameSession.I.PvpBalancedStats;
                if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                RefreshUI();
            });
            GameUIKit.RebindButton(_btnCustomizeClass, () =>
            {
                GameSession.I.ReturnSceneAfterClassSelect = "Lobby";
                GameSession.GoToScene("ClassSelection");
            });
            GameUIKit.RebindButton(_startDungeonBtn, () =>
            {
                if (LanRoomBridge.I.IsConnectedClient)
                {
                    LanRoomBridge.I.StatusText = "Đang chờ Chủ phòng bấm Bắt đầu Phó Bản...";
                    RefreshStatusTextOnly();
                    return;
                }
                if (!GameSession.I.AllPartyReady())
                {
                    foreach (var m in GameSession.I.Party) m.ready = true;
                }
                if (LanRoomBridge.I.IsHosting)
                    LanRoomBridge.I.BroadcastStartDungeon();
                GameSession.GoToScene("Dungeon");
            });

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                GameUIKit.RebindButton(_prevClassBtns[i], () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient && slot != LanRoomBridge.I.LocalSlotIndex) return;
                    var m = GameSession.I.Party[slot];
                    m.classId = (m.classId + 9) % 10;
                    m.buildId = 0;
                    if (slot == LanRoomBridge.I.LocalSlotIndex) GameSession.I.SelectLocalClass(m.classId, 0);
                    if (LanRoomBridge.I.IsConnectedClient) LanRoomBridge.I.NotifyClientSlotUpdate(m.ready);
                    else if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });
                GameUIKit.RebindButton(_nextClassBtns[i], () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient && slot != LanRoomBridge.I.LocalSlotIndex) return;
                    var m = GameSession.I.Party[slot];
                    m.classId = (m.classId + 1) % 10;
                    m.buildId = 0;
                    if (slot == LanRoomBridge.I.LocalSlotIndex) GameSession.I.SelectLocalClass(m.classId, 0);
                    if (LanRoomBridge.I.IsConnectedClient) LanRoomBridge.I.NotifyClientSlotUpdate(m.ready);
                    else if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });
                GameUIKit.RebindButton(_readyBtns[i], () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient && slot != LanRoomBridge.I.LocalSlotIndex) return;
                    var m = GameSession.I.Party[slot];
                    m.ready = !m.ready;
                    if (LanRoomBridge.I.IsConnectedClient && slot == LanRoomBridge.I.LocalSlotIndex)
                        LanRoomBridge.I.NotifyClientSlotUpdate(m.ready);
                    else if (LanRoomBridge.I.IsHosting)
                        LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });
                if (_swapTeamBtns != null && i < _swapTeamBtns.Length && _swapTeamBtns[i] != null)
                {
                    GameUIKit.RebindButton(_swapTeamBtns[i], () =>
                    {
                        if (!GameSession.I.IsPvp2v2) return;
                        LanRoomBridge.I.RequestSwapSlotTeam(slot);
                        RefreshUI();
                    });
                }
            }

            GameSession.I.OnPartyChanged -= RefreshUI;
            GameSession.I.OnPartyChanged += RefreshUI;
            LanRoomBridge.I.OnStatusChanged -= RefreshStatusTextOnly;
            LanRoomBridge.I.OnStatusChanged += RefreshStatusTextOnly;
            LanRoomBridge.I.OnRoomNotice -= ShowJoinNotice;
            LanRoomBridge.I.OnRoomNotice += ShowJoinNotice;
            LanRoomBridge.I.OnVersionMismatch -= HandleVersionMismatch;
            LanRoomBridge.I.OnVersionMismatch += HandleVersionMismatch;
        }

        private void HandleVersionMismatch(string clientVer, string hostVer)
        {
            GameAudio.I?.PlaySfx(GameSfx.Loot, 0.85f);
            _updateModal?.ShowVersionMismatch(clientVer, hostVer);
        }

        private void OnDestroy()
        {
            _updateModal?.Dispose();
            if (GameSession.I != null)
                GameSession.I.OnPartyChanged -= RefreshUI;
            if (LanRoomBridge.LiveInstance != null)
            {
                LanRoomBridge.LiveInstance.OnStatusChanged -= RefreshStatusTextOnly;
                LanRoomBridge.LiveInstance.OnRoomNotice -= ShowJoinNotice;
                LanRoomBridge.LiveInstance.OnVersionMismatch -= HandleVersionMismatch;
            }
        }

        private void ShowJoinNotice(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg) || _joinNoticeBox == null || _joinNoticeTxt == null) return;
            _joinNoticeTxt.text = msg;
            _joinNoticeBox.transform.SetAsLastSibling();
            _joinNoticeBox.SetActive(true);
            _joinNoticeTimer = 4.5f;
            GameAudio.I?.PlaySfx(GameSfx.Loot, 0.85f);
        }

        private void Update()
        {
            if (_joinNoticeTimer > 0f)
            {
                _joinNoticeTimer -= Time.unscaledDeltaTime;
                if (_joinNoticeTimer <= 0f && _joinNoticeBox != null)
                    _joinNoticeBox.SetActive(false);
            }
        }

        private void RefreshStatusTextOnly()
        {
            bool playing = Application.isPlaying;
            if (_netStatusTxt != null)
                _netStatusTxt.text = playing ? $"Mạng: {LanRoomBridge.I.StatusText}" : "Mạng: Offline (Solo + AI)";
            if (_onlineCodeTxt != null)
                _onlineCodeTxt.text = playing ? LanRoomBridge.I.GetCoopModeBanner() : "Sẵn sàng tạo Phòng Online hoặc LAN Co-op";
            if (_roomHeaderTxt != null)
            {
                if (!playing)
                {
                    _roomHeaderTxt.text = $"PHÒNG: 100001  •  v{GameAutoUpdater.CurrentVersion}  •  Thành viên: 4/4 (1 Người Thật)";
                }
                else
                {
                    var s = GameSession.I;
                    string code = !string.IsNullOrEmpty(LanRoomBridge.I.OnlineRoomCode) ? LanRoomBridge.I.OnlineRoomCode : s.RoomCode;
                    if (s.IsPvp2v2)
                        _roomHeaderTxt.text = $"ĐẤU ĐỘI 2v2: {code}  •  BO{s.PvpBestOf}  •  {LanRoomBridge.I.ConnectedHumanCount}/4 Người  •  v{GameAutoUpdater.CurrentVersion}";
                    else if (s.IsPvpDuelMode)
                        _roomHeaderTxt.text = $"ĐẤU TRƯỜNG 1v1: {code}  •  BO{s.PvpBestOf}  •  v{GameAutoUpdater.CurrentVersion}";
                    else
                        _roomHeaderTxt.text = $"PHÒNG: {code}  •  v{GameAutoUpdater.CurrentVersion}  •  Thành viên: {s.ActivePartyCount()}/4 ({LanRoomBridge.I.ConnectedHumanCount} Người Thật)";
                }
            }
            if (_startDungeonBtn != null)
            {
                var lbl = _startDungeonBtn.transform.Find("Label")?.GetComponent<Text>();
                if (lbl != null)
                {
                    if (playing && LanRoomBridge.I.IsConnectedClient)
                        lbl.text = "CHỜ CHỦ PHÒNG BẮT ĐẦU...";
                    else if (playing && GameSession.I.IsPvp2v2)
                        lbl.text = "VÀO ĐẤU TRƯỜNG ĐỘI 2v2";
                    else
                        lbl.text = (playing && GameSession.I.IsPvpDuelMode) ? "VÀO ĐẤU TRƯỜNG SOLO 1v1" : "VÀO PHÓ BẢN (START DUNGEON)";
                }
            }
        }

        private void Build3DLobbyStage()
        {
            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            if (!Application.isPlaying) atmo.ConfigureForPrebake(DungeonBiome.AncientDungeon);
            else atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.024f, 0.025f, 0.042f);
                Camera.main.transform.position = new Vector3(-0.65f, 2.15f, -6.2f);
                Camera.main.transform.rotation = Quaternion.Euler(8.5f, 5f, 0f);
            }

            _stageRoot = new GameObject("Lobby3DStage").transform;
            _stageRoot.SetParent(transform, false);

            ModularDungeonArchitect.BuildGothicSanctuaryStage(_stageRoot, new Vector3(0.95f, 0f, 0.0f), wideForParty: true);

            var keyGo = new GameObject("LobbyStageKeyLight");
            keyGo.transform.SetParent(_stageRoot, false);
            keyGo.transform.position = new Vector3(0.85f, 3.2f, -3.1f);
            var kl = keyGo.AddComponent<Light>();
            kl.type = LightType.Point;
            kl.color = new Color(1.0f, 0.82f, 0.56f);
            kl.range = 17f;
            kl.intensity = 2.35f;
            kl.shadows = LightShadows.None;

            var rimGo = new GameObject("LobbyStageMoonRimLight");
            rimGo.transform.SetParent(_stageRoot, false);
            rimGo.transform.position = new Vector3(1.2f, 3.3f, 2.8f);
            var rl = rimGo.AddComponent<Light>();
            rl.type = LightType.Point;
            rl.color = new Color(0.48f, 0.60f, 0.94f);
            rl.range = 15f;
            rl.intensity = 1.65f;
            rl.shadows = LightShadows.None;
        }

        private void RefreshUI()
        {
            bool playing = Application.isPlaying;
            var prof = GameSession.SafeProfile;
            var party = GameSession.SafeParty;
            RefreshStatusTextOnly();
            int maxUnlock = Mathf.Max(3, prof.highestFloor + 1);
            if (_floorTxt != null) _floorTxt.text = $"Tầng {prof.selectedFloor} (Mở khóa: {maxUnlock})";

            bool isPvp = playing && GameSession.I.IsPvpDuelMode;
            bool is2v2 = playing && GameSession.I.IsPvp2v2;
            int pvpBo = playing ? GameSession.I.PvpBestOf : 3;
            bool pvpBal = !playing || GameSession.I.PvpBalancedStats;

            if (_btnModeCoop != null) GameUIKit.SetButtonStyle(_btnModeCoop, !isPvp ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnModePvp != null) GameUIKit.SetButtonStyle(_btnModePvp, (isPvp && !is2v2) ? UIButtonStyle.Primary : UIButtonStyle.Secondary);
            if (_btnModePvp2v2 != null) GameUIKit.SetButtonStyle(_btnModePvp2v2, is2v2 ? UIButtonStyle.Primary : UIButtonStyle.Secondary);
            if (_coopSectionGroup != null) _coopSectionGroup.SetActive(!isPvp);
            if (_pvpSectionGroup != null) _pvpSectionGroup.SetActive(isPvp);
            if (_btnSwapTeams2v2 != null) _btnSwapTeams2v2.gameObject.SetActive(is2v2);
            if (_pvpVsBadge != null) _pvpVsBadge.SetActive(isPvp);
            if (_pvpVsBadgeTxt != null) _pvpVsBadgeTxt.text = is2v2 ? "2 vs 2" : "1 vs 1";
            if (_pvpMapTitleTxt != null)
                _pvpMapTitleTxt.text = is2v2 ? "ĐẤU TRƯỜNG HUYẾT NGUYỆT GOTHIC (2 vs 2)" : "ĐẤU TRƯỜNG HUYẾT NGUYỆT GOTHIC (1 vs 1)";
            if (_pvpMapDescTxt != null)
            {
                _pvpMapDescTxt.text = is2v2
                    ? "• Đấu đội 2 vs 2: Slot 1-2 [ĐỘI XANH] vs Slot 3-4 [ĐỘI ĐỎ]\n" +
                      "• Bấm [⇄ ĐỔI PHE] trên thẻ nhân vật để tự đổi đội bất cứ lúc nào\n" +
                      "• Giới hạn 3 lần hồi máu/hiệp • [G] Đỡ Đòn • [C] Giải Khống Chế"
                    : "• Sân đấu bát giác đối xứng 28m + 4 trụ đá chiến thuật\n" +
                      "• Giới hạn 3 lần hồi máu/hiệp • [G] Đỡ Đòn • [C] Giải Khống Chế\n" +
                      "• Tạo Phòng Online lấy mã 6 số, hoặc vào đấu tập với Bot AI";
            }
            if (_btnSwapTeams2v2 != null)
            {
                var swLbl = _btnSwapTeams2v2.transform.Find("Label")?.GetComponent<Text>();
                if (swLbl != null)
                    swLbl.text = (playing && LanRoomBridge.I.LocalSlotIndex < 2)
                        ? "⇄ CHUYỂN TÔI SANG ĐỘI ĐỎ (2v2)"
                        : "⇄ CHUYỂN TÔI SANG ĐỘI XANH (2v2)";
            }
            if (_btnBo1 != null) GameUIKit.SetButtonStyle(_btnBo1, pvpBo == 1 ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnBo3 != null) GameUIKit.SetButtonStyle(_btnBo3, pvpBo == 3 ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnBo5 != null) GameUIKit.SetButtonStyle(_btnBo5, pvpBo == 5 ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnPvpBalance != null)
            {
                GameUIKit.SetButtonStyle(_btnPvpBalance, pvpBal ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
                var bLbl = _btnPvpBalance.transform.Find("Label")?.GetComponent<Text>();
                if (bLbl != null) bLbl.text = pvpBal ? "Cân bằng Chỉ số PvP (Lv.20): BẬT" : "Cân bằng Chỉ số PvP: TẮT (Dùng Lv thật)";
            }

            for (int i = 0; i < 4; i++)
            {
                var m = party[i];
                bool active = m != null && m.active && (!isPvp || is2v2 || i < 2);
                if (_slotCards[i] != null) _slotCards[i].SetActive(active);

                if (!active)
                {
                    if (_stageModels[i] != null) _stageModels[i].SetActive(false);
                    continue;
                }

                // Position slot cards symmetrically for 1v1 Duel vs 2v2 Teams vs 4-card Co-op row
                var cardRt = _slotCards[i] != null ? _slotCards[i].GetComponent<RectTransform>() : null;
                if (cardRt != null)
                {
                    if (isPvp && !is2v2)
                    {
                        float xMin = (i == 0) ? 0.30f : 0.67f;
                        cardRt.anchorMin = new Vector2(xMin, 0f);
                        cardRt.anchorMax = new Vector2(xMin + 0.27f, 0f);
                    }
                    else if (is2v2)
                    {
                        // Team Gold [0, 1] left pair, clear center gap, Team Crimson [2, 3] right pair
                        float[] x2v2 = { 0.248f, 0.422f, 0.628f, 0.802f };
                        cardRt.anchorMin = new Vector2(x2v2[i], 0f);
                        cardRt.anchorMax = new Vector2(x2v2[i] + 0.168f, 0f);
                    }
                    else
                    {
                        float xMin = 0.25f + i * 0.184f;
                        cardRt.anchorMin = new Vector2(xMin, 0f);
                        cardRt.anchorMax = new Vector2(xMin + 0.174f, 0f);
                    }
                }

                ClassDef cls = GameDB.GetClass(m.classId);
                string buildName = cls.builds[Mathf.Clamp(m.buildId, 0, cls.builds.Length - 1)];

                if (_slotPortraits[i] != null)
                    _slotPortraits[i].sprite = GameUIKit.GetClassIcon(m.classId);

                string sideTag = is2v2
                    ? (i < 2 ? "<color=#54F07C>[ĐỘI XANH]</color> " : "<color=#FF5854>[ĐỘI ĐỎ]</color> ")
                    : (isPvp
                        ? (i == 0 ? "<color=#54F07C>[PHE XANH]</color> " : "<color=#FF5854>[PHE ĐỎ]</color> ")
                        : "");
                bool isMine = playing && i == LanRoomBridge.I.LocalSlotIndex;
                string meTag = isMine ? " <color=#FFE478>(BẠN)</color>" : "";
                int dispLvl = (isPvp && pvpBal) ? 20 : m.level;
                if (_slotTitleTxts[i] != null) _slotTitleTxts[i].text = $"{sideTag}{m.playerName}{meTag}\n<size=13><color=#EDE0BA>Cấp {dispLvl}</color></size>";
                if (_slotSubTxts[i] != null) _slotSubTxts[i].text = $"<color=#F8DC85>{cls.name} — {buildName}</color>\n<size=12><color=#BDA685>{cls.roleText}</color></size>";

                if (_swapTeamBtns != null && i < _swapTeamBtns.Length && _swapTeamBtns[i] != null)
                {
                    bool canSwapThis = is2v2 && (!playing || !LanRoomBridge.I.IsConnectedClient || i == LanRoomBridge.I.LocalSlotIndex);
                    _swapTeamBtns[i].gameObject.SetActive(canSwapThis);
                    if (canSwapThis)
                    {
                        var stLbl = _swapTeamBtns[i].transform.Find("Label")?.GetComponent<Text>();
                        if (stLbl != null)
                            stLbl.text = i < 2 ? "⇄ SANG ĐỘI ĐỎ" : "⇄ SANG ĐỘI XANH";
                    }
                }

                if (_readyBtns[i] != null)
                {
                    var rLbl = _readyBtns[i].transform.Find("Label")?.GetComponent<Text>();
                    if (rLbl != null)
                        rLbl.text = m.ready ? "ĐÃ SẴN SÀNG (READY)" : "CHƯA SẴN SÀNG";
                    GameUIKit.SetButtonStyle(_readyBtns[i], m.ready ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
                }
                if (_readyIcons[i] != null)
                    _readyIcons[i].sprite = GameUIKit.GetIcon(m.ready ? "check_seal" : "lock_iron");

                // Reuse pre-baked 3D hero if class/build match; position face-to-face for 1v1 and 2v2!
                float xPos;
                float zPos;
                float yawRot;
                if (is2v2)
                {
                    float[] x2 = { -1.30f, -0.25f, 2.15f, 3.20f };
                    float[] z2 = { -0.45f,  0.30f, 0.30f, -0.45f };
                    xPos = x2[i];
                    zPos = z2[i];
                    yawRot = (i < 2) ? 122f : -122f;
                }
                else if (isPvp)
                {
                    xPos = (i == 0 ? -0.45f : 2.35f);
                    zPos = -0.25f;
                    yawRot = (i == 0 ? 118f : -118f);
                }
                else
                {
                    xPos = -1.2f + i * 1.45f;
                    zPos = (i % 2 == 0) ? -0.35f : 0.25f;
                    yawRot = 180f + (i - 1.5f) * -8f;
                }

                bool canReuse = _stageModels[i] != null
                                && _stageBakedClassIds != null && _stageBakedClassIds.Length == 4
                                && _stageBakedClassIds[i] == m.classId && _stageBakedBuildIds[i] == m.buildId;
                GameObject model = _stageModels[i];
                Animator anim = null;
                if (canReuse)
                {
                    model.SetActive(true);
                    anim = model.GetComponentInChildren<Animator>();
                }
                else
                {
                    if (model != null) GameUIKit.SafeDestroy(model);
                    model = CharacterVisualFactory.BuildHeroVisual(cls, _stageRoot, out anim, m.buildId);
                    _stageModels[i] = model;
                    if (_stageBakedClassIds != null && _stageBakedClassIds.Length == 4)
                    {
                        _stageBakedClassIds[i] = m.classId;
                        _stageBakedBuildIds[i] = m.buildId;
                    }
                }
                model.transform.position = new Vector3(xPos, 0.02f, zPos);
                model.transform.rotation = Quaternion.Euler(0f, yawRot, 0f);
                MainMenuSceneView.SetSafeLobbyBool(anim, true);
            }
            _stageBakedPvp = isPvp;
        }
    }
}
