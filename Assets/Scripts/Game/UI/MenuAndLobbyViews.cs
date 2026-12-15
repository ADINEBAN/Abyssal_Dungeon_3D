using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// Section 4.1 Main Menu Scene UI (ANCIENT GOTHIC – ANTIQUE GOLD & DARK BROWN):
    /// - Left Ornate Gothic Command Monument with engraved crest, Current Hunter Relic Plaque, and 7 antique metal buttons
    /// - Right/Center 3D Gothic Sanctuary Stage with warm torchlight, fog, and live 3D Hero preview
    /// - Ornate Dialog Modals for Instructions & Settings
    /// </summary>
    public class MainMenuSceneView : MonoBehaviour
    {
        private GameObject _howToModal;
        private GameObject _settingsModal;
        private GameObject _accountModal;
        private GameUIKit.UpdateModalHandle _updateModal;
        private Button _updateCheckBtn;
        private Text _updateCheckBtnLbl;
        private Text _heroInfoTitleTxt;
        private Text _heroInfoSubTxt;
        private Image _heroPortraitImg;
        private Transform _stageRoot;
        private GameObject _heroPreview;
        private Animator _heroAnim;

        public void Build()
        {
            GameAudio.I.PlayMusic(GameMusic.MainMenu);
            Build3DMenuStage();

            var canvas = GameUIKit.CreateCanvas("MainMenuCanvas");
            var root = canvas.transform;
            GameUIKit.MakeSanctuaryAtmosphericVignette(root);

            // Left Ancient Gothic Command Monument
            var leftCard = GameUIKit.MakeStyledPanel(
                "LeftColumn", root, UIPanelStyle.Ornate,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(44f, 36f), new Vector2(610f, -36f));

            // Top Crest & Game Logo
            GameUIKit.MakeIcon("LogoCrest", leftCard.transform, GameUIKit.GetIcon("crossed_swords"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -90f), new Vector2(84f, -34f));

            GameUIKit.MakeText("LogoTitle", leftCard.transform, "ABYSSAL DUNGEON", 34, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(96f, -72f), new Vector2(-24f, -24f));

            GameUIKit.MakeText("Subtitle", leftCard.transform,
                "BIÊN NIÊN SỬ HẦM NGỤC CỔ ĐẠI • 3D CO-OP ACTION RPG",
                12, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(96f, -96f), new Vector2(-24f, -70f));

            GameUIKit.MakeGothicDivider("LogoDiv", leftCard.transform,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -114f), new Vector2(0f, -98f));

            // Current Character Relic Plaque (Requirement 5.A: Thông tin nhân vật hiện tại)
            var p = GameSession.I.Profile;
            ClassDef curCls = GameDB.GetClass(p.selectedClass);
            string curBuildName = curCls.builds[Mathf.Clamp(p.selectedBuild, 0, curCls.builds.Length - 1)];

            var charPlaque = GameUIKit.MakeStyledPanel(
                "CurrentHeroPlaque", leftCard.transform, UIPanelStyle.Character,
                new Vector2(0.055f, 1f), new Vector2(0.945f, 1f),
                new Vector2(0f, -218f), new Vector2(0f, -120f));

            Sprite curIcon = GameUIKit.GetClassIcon(p.selectedClass);
            if (curIcon != null)
            {
                _heroPortraitImg = GameUIKit.MakeIcon("HeroPortrait", charPlaque.transform, curIcon,
                    new Vector2(0.035f, 0.16f), new Vector2(0.205f, 0.84f), Vector2.zero, Vector2.zero);
            }

            _heroInfoTitleTxt = GameUIKit.MakeText("HeroInfoTitle", charPlaque.transform,
                $"TÀI KHOẢN: <color=#F8DC85>{p.heroName}</color> (Lv.{p.level})",
                14, FontStyle.Bold, GameUIKit.ColGold, TextAnchor.MiddleLeft,
                new Vector2(0.23f, 0.54f), new Vector2(0.75f, 0.84f), Vector2.zero, Vector2.zero);

            _heroInfoSubTxt = GameUIKit.MakeText("HeroInfoSub", charPlaque.transform,
                $"Hệ phái: <color=#EDE0BA>{curCls.name} — {curBuildName}</color>\n" +
                $"Kho ngân: <color=#F8DC85>{p.gold:N0} Gold</color>  •  Tầng sâu nhất: <color=#F8DC85>Tầng {p.highestFloor}</color>",
                12, FontStyle.Normal, GameUIKit.ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0.23f, 0.14f), new Vector2(0.76f, 0.54f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeStyledButton("BtnAccount", charPlaque.transform, "Tài Khoản", 12, UIButtonStyle.Primary,
                new Vector2(0.76f, 0.22f), new Vector2(0.96f, 0.78f), Vector2.zero, Vector2.zero, () =>
                {
                    if (_accountModal != null)
                    {
                        _accountModal.transform.SetAsLastSibling();
                        _accountModal.SetActive(true);
                    }
                });

            // 7 Antique Metal Command Buttons
            float btnTop = -232f;
            float btnStep = 72f;

            GameUIKit.MakeStyledButton("BtnPlay", leftCard.transform,
                "KHỞI HÀNH — SẢNH CO-OP & SOLO 1v1", 17, UIButtonStyle.Primary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - 58f), new Vector2(0f, btnTop),
                () => GameSession.GoToScene("Lobby"),
                GameUIKit.GetIcon("crossed_swords"));

            GameUIKit.MakeStyledButton("BtnClasses", leftCard.transform,
                "ĐỀN CHỌN LỚP NHÂN VẬT (10 CLASSES)", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep - 58f), new Vector2(0f, btnTop - btnStep),
                () =>
                {
                    GameSession.I.ReturnSceneAfterClassSelect = "MainMenu";
                    GameSession.GoToScene("ClassSelection");
                },
                GameUIKit.GetIcon("crown"));

            GameUIKit.MakeStyledButton("BtnTown", leftCard.transform,
                "THỊ TRẤN AETHER HAVEN (RÈN & NÂNG CẤP)", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 2 - 58f), new Vector2(0f, btnTop - btnStep * 2),
                () => GameSession.GoToScene("Town"),
                GameUIKit.GetIcon("anvil"));

            GameUIKit.MakeStyledButton("BtnShowcase", leftCard.transform,
                "PHÒNG TRƯNG BÀY DI VẬT 3D (SHOWCASE)", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 3 - 58f), new Vector2(0f, btnTop - btnStep * 3),
                () => GameSession.GoToScene("VisualShowcase"),
                GameUIKit.GetIcon("portal"));

            GameUIKit.MakeStyledButton("BtnHowTo", leftCard.transform,
                "CỔ THƯ HƯỚNG DẪN & ĐIỀU KHIỂN", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 4 - 58f), new Vector2(0f, btnTop - btnStep * 4),
                () => _howToModal.SetActive(true),
                GameUIKit.GetIcon("exp"));

            GameUIKit.MakeStyledButton("BtnSettings", leftCard.transform,
                "CÀI ĐẶT ÂM THANH & ĐỒ HỌA", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 5 - 58f), new Vector2(0f, btnTop - btnStep * 5),
                () => _settingsModal.SetActive(true),
                GameUIKit.GetIcon("settings"));

            GameUIKit.MakeStyledButton("BtnQuit", leftCard.transform,
                "THOÁT KHỎI HẦM NGỤC (QUIT GAME)", 16, UIButtonStyle.Danger,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 6 - 58f), new Vector2(0f, btnTop - btnStep * 6),
                () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                },
                GameUIKit.GetIcon("skull_boss"));

            GameUIKit.MakeText("FooterVer", leftCard.transform,
                $"ANCIENT GOTHIC EDITION • v{GameAutoUpdater.CurrentVersion} • 10 CLASSES • ONLINE CO-OP",
                12, FontStyle.Italic, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0f), new Vector2(0.95f, 0f), new Vector2(0f, 14f), new Vector2(0f, 38f));

            // Top-Right Compact Version & Update Check Button
            _updateCheckBtn = GameUIKit.MakeStyledButton("BtnCheckUpdate", root,
                $"Phiên bản v{GameAutoUpdater.CurrentVersion}  •  Kiểm tra cập nhật", 12, UIButtonStyle.Secondary,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -72f), new Vector2(-36f, -30f), () =>
                {
                    _updateModal?.OpenManualCheck();
                },
                GameUIKit.GetIcon("portal"));
            _updateCheckBtnLbl = _updateCheckBtn.transform.Find("Label")?.GetComponent<Text>();

            // Bottom-Right 3D Hero Stage Plaque
            var stageBanner = GameUIKit.MakeStyledPanel(
                "HeroStagePlaque", root, UIPanelStyle.Notification,
                new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-560f, 36f), new Vector2(-44f, 128f));

            GameUIKit.MakeIcon("StageCrest", stageBanner.transform, GameUIKit.GetIcon("shield"),
                new Vector2(0.03f, 0.16f), new Vector2(0.15f, 0.84f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeText("StageHeroTxt", stageBanner.transform,
                $"<color=#F8DC85>{curCls.name.ToUpper()} — {curBuildName}</color>\n" +
                $"<size=13>{curCls.roleText}  •  Nội tại: {curCls.passive}</size>",
                15, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.17f, 0.10f), new Vector2(0.97f, 0.90f), Vector2.zero, Vector2.zero);

            BuildHowToModal(root);
            BuildSettingsModal(root);
            _accountModal = GameUIKit.BuildAccountModal(root, RefreshHeroSummaryAfterAuth, allowSkipClose: true);
            _updateModal = GameUIKit.BuildUpdateModal(root);

            if (!GameSession.I.HasLoggedInAccount && _accountModal != null)
            {
                _accountModal.transform.SetAsLastSibling();
                _accountModal.SetActive(true);
            }

            // Silent background update check on MainMenu entry; auto-pops Gothic Update Modal once if newer version exists
            GameAutoUpdater.I.CheckForUpdate(force: false, res =>
            {
                if (this == null || res == null || !res.HasUpdate) return;
                if (_updateCheckBtn != null)
                    GameUIKit.SetButtonStyle(_updateCheckBtn, UIButtonStyle.Primary);
                if (_updateCheckBtnLbl != null)
                    _updateCheckBtnLbl.text = $"CẬP NHẬT MỚI: v{res.LatestVersion}!";

                if (!GameAutoUpdater.I.AutoPopupShownThisSession && _updateModal != null &&
                    (_accountModal == null || !_accountModal.activeSelf))
                {
                    GameAutoUpdater.I.AutoPopupShownThisSession = true;
                    _updateModal.ShowForUpdate(res);
                }
            });
        }

        private void OnDestroy()
        {
            _updateModal?.Dispose();
        }

        private void RefreshHeroSummaryAfterAuth()
        {
            var p = GameSession.I.Profile;
            ClassDef curCls = GameDB.GetClass(p.selectedClass);
            string curBuildName = curCls.builds[Mathf.Clamp(p.selectedBuild, 0, curCls.builds.Length - 1)];
            if (_heroInfoTitleTxt != null)
                _heroInfoTitleTxt.text = $"TÀI KHOẢN: <color=#F8DC85>{p.heroName}</color> (Lv.{p.level})";
            if (_heroInfoSubTxt != null)
                _heroInfoSubTxt.text = $"Hệ phái: <color=#EDE0BA>{curCls.name} — {curBuildName}</color>\n" +
                    $"Kho ngân: <color=#F8DC85>{p.gold:N0} Gold</color>  •  Tầng sâu nhất: <color=#F8DC85>Tầng {p.highestFloor}</color>";
            if (_heroPortraitImg != null)
                _heroPortraitImg.sprite = GameUIKit.GetClassIcon(p.selectedClass);

            if (_stageRoot != null)
            {
                if (_heroPreview != null) Destroy(_heroPreview);
                _heroPreview = CharacterVisualFactory.BuildHeroVisual(curCls, _stageRoot, out _heroAnim, p.selectedBuild);
                _heroPreview.transform.position = new Vector3(1.35f, 0.02f, -0.55f);
                _heroPreview.transform.rotation = Quaternion.Euler(0f, -162f, 0f);
                SetSafeLobbyBool(_heroAnim, true);
            }

            var cachedUp = GameAutoUpdater.I.LastResult;
            if (cachedUp != null && cachedUp.HasUpdate && !GameAutoUpdater.I.AutoPopupShownThisSession && _updateModal != null)
            {
                GameAutoUpdater.I.AutoPopupShownThisSession = true;
                _updateModal.ShowForUpdate(cachedUp);
            }
        }

        private void Build3DMenuStage()
        {
            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.024f, 0.025f, 0.042f);
                Camera.main.transform.position = new Vector3(-0.75f, 1.72f, -4.85f);
                Camera.main.transform.rotation = Quaternion.Euler(6f, 13f, 0f);
            }

            _stageRoot = new GameObject("Menu3DStage").transform;
            _stageRoot.SetParent(transform, false);

            ModularDungeonArchitect.BuildGothicSanctuaryStage(_stageRoot, new Vector3(1.35f, 0f, -0.45f), wideForParty: false);

            // Gloomy Gothic dual-tone lighting: warm flickering torch key + cool moonlight rim
            var keyGo = new GameObject("HeroTorchKeyLight");
            keyGo.transform.SetParent(_stageRoot, false);
            keyGo.transform.position = new Vector3(0.35f, 2.55f, -2.35f);
            var keyLight = keyGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(1.0f, 0.78f, 0.48f);
            keyLight.range = 12f;
            keyLight.intensity = 2.35f;
            keyLight.shadows = LightShadows.None;

            var rimGo = new GameObject("HeroMoonRimLight");
            rimGo.transform.SetParent(_stageRoot, false);
            rimGo.transform.position = new Vector3(2.8f, 2.9f, 1.6f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.46f, 0.58f, 0.92f);
            rimLight.range = 11f;
            rimLight.intensity = 1.65f;
            rimLight.shadows = LightShadows.None;

            ClassDef cls = GameDB.GetClass(GameSession.I.Profile.selectedClass);
            _heroPreview = CharacterVisualFactory.BuildHeroVisual(cls, _stageRoot, out _heroAnim, GameSession.I.Profile.selectedBuild);
            _heroPreview.transform.position = new Vector3(1.35f, 0.02f, -0.55f);
            _heroPreview.transform.rotation = Quaternion.Euler(0f, -162f, 0f);
            SetSafeLobbyBool(_heroAnim, true);
        }

        internal static void SetSafeLobbyBool(Animator anim, bool val)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            var pars = anim.parameters;
            for (int i = 0; i < pars.Length; i++)
            {
                if (pars[i].type == AnimatorControllerParameterType.Bool && pars[i].name == "InLobby")
                {
                    anim.SetBool("InLobby", val);
                    return;
                }
            }
        }

        private void Update()
        {
            if (_heroPreview != null)
                _heroPreview.transform.Rotate(0f, Mathf.Sin(Time.time * 0.6f) * 6f * Time.deltaTime, 0f);
        }

        private void BuildHowToModal(Transform root)
        {
            var img = GameUIKit.MakeStyledPanel("HowToModal", root, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-520f, -340f), new Vector2(520f, 340f));
            _howToModal = img.gameObject;

            GameUIKit.MakeIcon("HowToIc", img.transform, GameUIKit.GetIcon("exp"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -62f), new Vector2(68f, -22f));

            GameUIKit.MakeText("Title", img.transform, "CỔ THƯ HƯỚNG DẪN CHIẾN ĐẤU & CƠ CHẾ HẦM NGỤC", 24, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(78f, -66f), new Vector2(-24f, -16f));

            GameUIKit.MakeGothicDivider("HowToDiv", img.transform,
                new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -76f), new Vector2(0f, -58f));

            string body =
                "• <color=#F8DC85>Di chuyển Nhân vật:</color> W, A, S, D  |  <color=#F8DC85>Xoay Camera:</color> Di chuột (hoặc giữ Chuột Phải)\n" +
                "• <color=#F8DC85>Đánh thường (Combo 3 nhịp):</color> Chuột Trái (LMB) hoặc phím J\n" +
                "• <color=#F8DC85>4 Kỹ năng Chủ động & Tuyệt kỹ:</color> Q, W, E và R (hoặc phím 1, 2, 3, 4)\n" +
                "• <color=#F8DC85>Nhảy vượt bẫy (Jump):</color> Phím Shift (tốn 8 Thể lực)  |  <color=#F8DC85>Né đòn Bất tử ngắn (Dodge):</color> Phím Space\n" +
                "• <color=#F8DC85>Dùng Bình Máu Cổ Ngữ:</color> Phím H  |  <color=#F8DC85>Tương tác Rương / Cổng / Giải đố:</color> Phím F\n" +
                "• <color=#F8DC85>Mở Hồ sơ Chỉ số, Cây Cổ Ngữ & Túi đồ:</color> Phím I hoặc Tab\n" +
                "• <color=#F8DC85>Bản đồ Chiến thuật & Nhật ký Chiến đấu:</color> Phím M (Bản đồ) / Phím L (Combat Log)\n" +
                "• <color=#F8DC85>Tổ đội Co-op 3–4 Người:</color> Kết nối LAN trực tiếp hoặc sát cánh cùng AI Hunter thông minh.\n" +
                "• <color=#F8DC85>Phím tắt Kiểm thử Nhanh trong Dungeon:</color> F5 (+1 Cấp), F6 (Rớt Đồ), F7 (Tới Phòng Boss), F8 (Dọn Phòng).";

            GameUIKit.MakeText("Body", img.transform, body, 16, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(36f, 92f), new Vector2(-36f, -86f));

            GameUIKit.MakeStyledButton("Close", img.transform, "ĐÃ LĨNH HỘI (ĐÓNG)", 17, UIButtonStyle.Primary,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 22f), new Vector2(150f, 74f),
                () => _howToModal.SetActive(false), GameUIKit.GetIcon("check_seal"));

            _howToModal.SetActive(false);
        }

        private void BuildSettingsModal(Transform root)
        {
            _settingsModal = GameUIKit.BuildSettingsModal(root, includeResetSave: true);
        }
    }

    /// <summary>
    /// Section 4.2 Multiplayer Lobby & Party Management Scene UI (PHASE 4):
    /// - 3–4 3D Heroes standing on carved Gothic stone & antique bronze pedestals
    /// - Left Ornate Lobby Command Panel (Create Room, Party Size, LAN Host/Join, 4 Tactical Presets, Floor Difficulty, Start Dungeon)
    /// - 4 Ornate Gothic Party Member Cards with framed Class Portrait, Level/Role badge, Class arrows, and Ready Seal
    /// </summary>
    public class LobbySceneView : MonoBehaviour
    {
        private Text _roomHeaderTxt;
        private Text _netStatusTxt;
        private Text _floorTxt;
        private Text _onlineCodeTxt;
        private Button _startDungeonBtn;
        private InputField _roomCodeInput;
        private InputField _relayUrlInput;
        private InputField _ipInput;
        private GameObject _accountModal;
        private GameUIKit.UpdateModalHandle _updateModal;
        private GameObject _joinNoticeBox;
        private Text _joinNoticeTxt;
        private float _joinNoticeTimer;
        private Button _btnModeCoop;
        private Button _btnModePvp;
        private GameObject _coopSectionGroup;
        private GameObject _pvpSectionGroup;
        private Button _btnBo1, _btnBo3, _btnBo5, _btnPvpBalance;
        private GameObject _pvpVsBadge;
        private readonly GameObject[] _slotCards = new GameObject[4];
        private readonly Image[] _slotPortraits = new Image[4];
        private readonly Text[] _slotTitleTxts = new Text[4];
        private readonly Text[] _slotSubTxts = new Text[4];
        private readonly Button[] _readyBtns = new Button[4];
        private readonly Image[] _readyIcons = new Image[4];
        private Transform _stageRoot;
        private readonly GameObject[] _stageModels = new GameObject[4];

        public void Build()
        {
            GameAudio.I.PlayMusic(GameMusic.MainMenu);
            Build3DLobbyStage();

            var canvas = GameUIKit.CreateCanvas("LobbyCanvas");
            var root = canvas.transform;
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

            GameUIKit.MakeStyledButton("BtnLobbyAcc", top.transform, "TÀI KHOẢN", 13, UIButtonStyle.Primary,
                new Vector2(0.74f, 0.16f), new Vector2(0.845f, 0.84f), Vector2.zero, Vector2.zero, () =>
                {
                    if (_accountModal != null)
                    {
                        _accountModal.transform.SetAsLastSibling();
                        _accountModal.SetActive(true);
                    }
                });

            GameUIKit.MakeStyledButton("BackMenu", top.transform, "← MAIN MENU", 14, UIButtonStyle.Secondary,
                new Vector2(0.855f, 0.16f), new Vector2(0.985f, 0.84f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene("MainMenu"));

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
            GameUIKit.MakeStyledButton("HostOnline", left.transform, "Tạo Phòng Online", 13, UIButtonStyle.Primary,
                new Vector2(0.045f, 1f), new Vector2(0.515f, 1f), new Vector2(0f, -90f), new Vector2(0f, -50f), () =>
                {
                    LanRoomBridge.I.HostOnlineRoom(_relayUrlInput != null ? _relayUrlInput.text : null);
                    RefreshStatusTextOnly();
                });

            GameUIKit.MakeStyledButton("CopyCode", left.transform, "Copy Mã", 12, UIButtonStyle.Secondary,
                new Vector2(0.535f, 1f), new Vector2(0.755f, 1f), new Vector2(0f, -90f), new Vector2(0f, -50f), () =>
                {
                    string code = !string.IsNullOrEmpty(LanRoomBridge.I.OnlineRoomCode) ? LanRoomBridge.I.OnlineRoomCode : GameSession.I.RoomCode;
                    GUIUtility.systemCopyBuffer = code;
                    LanRoomBridge.I.StatusText = $"Đã copy mã phòng [{code}] — gửi cho bạn bè!";
                    RefreshStatusTextOnly();
                });

            GameUIKit.MakeStyledButton("LeaveNet", left.transform, "Ngắt", 12, UIButtonStyle.Secondary,
                new Vector2(0.770f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -90f), new Vector2(0f, -50f), () =>
                {
                    LanRoomBridge.I.StopNetwork();
                    GameSession.I.CreateDefaultRoom();
                    RefreshUI();
                });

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

            GameUIKit.MakeStyledButton("JoinOnline", left.transform, "Vào Phòng Online", 13, UIButtonStyle.Primary,
                new Vector2(0.560f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -136f), new Vector2(0f, -96f), () =>
                {
                    LanRoomBridge.I.JoinOnlineRoom(_roomCodeInput.text, _relayUrlInput != null ? _relayUrlInput.text : null);
                    RefreshStatusTextOnly();
                });

            // Row 3: Relay Server URL (editable wss:// or ws://, persisted in PlayerPrefs)
            GameUIKit.MakeText("RelayLbl", left.transform, "Relay:", 12, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0.048f, 1f), new Vector2(0.195f, 1f), new Vector2(2f, -176f), new Vector2(0f, -142f));
            var relayBg = GameUIKit.MakeStyledPanel("RelayBox", left.transform, UIPanelStyle.Inventory,
                new Vector2(0.20f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -176f), new Vector2(0f, -142f));
            relayBg.gameObject.AddComponent<RectMask2D>().padding = new Vector4(10f, 4f, 10f, 4f);
            var relayTxt = GameUIKit.MakeText("Text", relayBg.transform, LanRoomBridge.I.RelayUrl, 11, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
            relayTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            _relayUrlInput = relayBg.gameObject.AddComponent<InputField>();
            _relayUrlInput.lineType = InputField.LineType.SingleLine;
            _relayUrlInput.textComponent = relayTxt;
            _relayUrlInput.text = LanRoomBridge.I.RelayUrl;
            _relayUrlInput.onEndEdit.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) LanRoomBridge.I.RelayUrl = v; });

            // Row 4: LAN IP Direct Fallback + Party Size 3/4
            GameUIKit.MakeStyledButton("HostLan", left.transform, "Host LAN", 12, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.285f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f), () =>
                {
                    LanRoomBridge.I.StartHost(7777);
                    RefreshUI();
                });

            var ipBg = GameUIKit.MakeStyledPanel("IpBox", left.transform, UIPanelStyle.Inventory,
                new Vector2(0.300f, 1f), new Vector2(0.560f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f));
            var ipTxt = GameUIKit.MakeText("Text", ipBg.transform, "127.0.0.1", 12, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
            _ipInput = ipBg.gameObject.AddComponent<InputField>();
            _ipInput.textComponent = ipTxt;
            _ipInput.text = "127.0.0.1";

            GameUIKit.MakeStyledButton("JoinLan", left.transform, "Join LAN", 12, UIButtonStyle.Secondary,
                new Vector2(0.575f, 1f), new Vector2(0.775f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f), () =>
                {
                    LanRoomBridge.I.JoinHost(_ipInput.text, 7777);
                    RefreshUI();
                });

            GameUIKit.MakeStyledButton("ToggleSize", left.transform, "3/4", 12, UIButtonStyle.Secondary,
                new Vector2(0.790f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -218f), new Vector2(0f, -182f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    int next = GameSession.I.ActivePartyCount() == 4 ? 3 : 4;
                    GameSession.I.SetPartySize(next);
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

            _onlineCodeTxt = GameUIKit.MakeText("OnlineBanner", left.transform, "", 12, FontStyle.Bold, new Color(0.65f, 0.88f, 0.62f), TextAnchor.MiddleCenter,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -244f), new Vector2(0f, -220f));

            GameUIKit.MakeGothicDivider("Div1", left.transform,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -258f), new Vector2(0f, -246f));

            // Section 2: Mode Selector (Co-op Dungeon vs Solo 1v1 PvP Arena)
            _btnModeCoop = GameUIKit.MakeStyledButton("ModeCoop", left.transform, "PHÓ BẢN CO-OP (4P)", 12, UIButtonStyle.Selected,
                new Vector2(0.045f, 1f), new Vector2(0.490f, 1f), new Vector2(0f, -296f), new Vector2(0f, -260f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.SetPvpDuelMode(false);
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

            _btnModePvp = GameUIKit.MakeStyledButton("ModePvp", left.transform, "SOLO ĐỐI KHÁNG 1v1", 12, UIButtonStyle.Secondary,
                new Vector2(0.510f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -296f), new Vector2(0f, -260f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.SetPvpDuelMode(true);
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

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
                int idx = i;
                float topY = -30f - i * 40f;
                GameUIKit.MakeStyledButton("Preset" + i, coopGrpRt, presetNames[i], 12, UIButtonStyle.Secondary,
                    new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, topY - 35f), new Vector2(0f, topY), () =>
                    {
                        if (LanRoomBridge.I.IsConnectedClient) return;
                        GameSession.I.ApplyPartyPreset(idx);
                        if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                        RefreshUI();
                    });
            }

            GameUIKit.MakeGothicDivider("Div2", coopGrpRt,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -206f), new Vector2(0f, -194f));

            // Section 3: Dungeon Floor Difficulty Selector
            GameUIKit.MakeText("Sec3", coopGrpRt, "ĐỘ KHÓ TẦNG HẦM NGỤC:", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -234f), new Vector2(-20f, -208f));

            GameUIKit.MakeStyledButton("FloorMinus", coopGrpRt, "-", 22, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.20f, 1f), new Vector2(0f, -280f), new Vector2(0f, -238f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.Profile.selectedFloor = Mathf.Max(1, GameSession.I.Profile.selectedFloor - 1);
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

            var floorFrame = GameUIKit.MakeStyledPanel("FloorBadge", coopGrpRt, UIPanelStyle.Inventory,
                new Vector2(0.22f, 1f), new Vector2(0.78f, 1f), new Vector2(0f, -280f), new Vector2(0f, -238f));
            _floorTxt = GameUIKit.MakeText("FloorLbl", floorFrame.transform, "", 14, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

            GameUIKit.MakeStyledButton("FloorPlus", coopGrpRt, "+", 22, UIButtonStyle.Secondary,
                new Vector2(0.80f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -280f), new Vector2(0f, -238f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    int maxUnlock = Mathf.Max(3, GameSession.I.Profile.highestFloor + 1);
                    GameSession.I.Profile.selectedFloor = Mathf.Min(maxUnlock, GameSession.I.Profile.selectedFloor + 1);
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

            // PVP 1v1 Section Container (Arena Rules, BO1/BO3/BO5, Balanced Stats)
            var pvpGrpRt = GameUIKit.MakeRect("PvpSectionGroup", left.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 148f), new Vector2(0f, -302f));
            _pvpSectionGroup = pvpGrpRt.gameObject;

            var pvpCard = GameUIKit.MakeStyledPanel("PvpArenaInfoCard", pvpGrpRt, UIPanelStyle.Notification,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -126f), new Vector2(0f, -6f),
                null, GameUIKit.ColDanger);
            GameUIKit.MakeText("PvpMapTitle", pvpCard.transform, "ĐẤU TRƯỜNG HUYẾT NGUYỆT GOTHIC (1 vs 1)", 14, FontStyle.Bold, new Color(1f, 0.72f, 0.45f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.64f), new Vector2(1f, 0.94f), new Vector2(14f, 0f), new Vector2(-14f, 0f));
            GameUIKit.MakeText("PvpMapDesc", pvpCard.transform,
                "• Sân đấu bát giác đối xứng 28m + 4 trụ đá chiến thuật\n" +
                "• Đếm ngược 3-2-1 công bằng • Cổ ngữ hồi phục giữa sân\n" +
                "• Tạo Phòng Online lấy mã 6 số, hoặc vào đấu tập với Bot AI",
                12, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.64f), new Vector2(18f, 4f), new Vector2(-16f, 0f));

            GameUIKit.MakeText("PvpBoLbl", pvpGrpRt, "THỂ THỨC TRẬN ĐẤU:", 13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -158f), new Vector2(-20f, -134f));

            _btnBo1 = GameUIKit.MakeStyledButton("PvpBo1", pvpGrpRt, "BO1 (1 Hiệp)", 12, UIButtonStyle.Secondary,
                new Vector2(0.045f, 1f), new Vector2(0.335f, 1f), new Vector2(0f, -200f), new Vector2(0f, -162f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.PvpBestOf = 1;
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });
            _btnBo3 = GameUIKit.MakeStyledButton("PvpBo3", pvpGrpRt, "BO3 (Thắng 2)", 12, UIButtonStyle.Selected,
                new Vector2(0.355f, 1f), new Vector2(0.645f, 1f), new Vector2(0f, -200f), new Vector2(0f, -162f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.PvpBestOf = 3;
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });
            _btnBo5 = GameUIKit.MakeStyledButton("PvpBo5", pvpGrpRt, "BO5 (Thắng 3)", 12, UIButtonStyle.Secondary,
                new Vector2(0.665f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -200f), new Vector2(0f, -162f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.PvpBestOf = 5;
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

            _btnPvpBalance = GameUIKit.MakeStyledButton("PvpBalanceToggle", pvpGrpRt, "Cân bằng Chỉ số PvP (Lv.20): BẬT", 13, UIButtonStyle.Selected,
                new Vector2(0.045f, 1f), new Vector2(0.955f, 1f), new Vector2(0f, -252f), new Vector2(0f, -212f), () =>
                {
                    if (LanRoomBridge.I.IsConnectedClient) return;
                    GameSession.I.PvpBalancedStats = !GameSession.I.PvpBalancedStats;
                    if (LanRoomBridge.I.IsHosting) LanRoomBridge.I.BroadcastFromHost();
                    RefreshUI();
                });

            // Center 3D VS Plaque shown ONLY in Solo 1v1 mode
            var vsPanel = GameUIKit.MakeStyledPanel("LobbyVsBadge", root, UIPanelStyle.Notification,
                new Vector2(0.62f, 0.50f), new Vector2(0.62f, 0.50f), new Vector2(-72f, -38f), new Vector2(72f, 38f),
                null, GameUIKit.ColDanger);
            vsPanel.raycastTarget = false;
            var vsTxt = GameUIKit.MakeText("VsTxt", vsPanel.transform, "1 vs 1", 28, FontStyle.Bold, new Color(1f, 0.80f, 0.36f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vsTxt.raycastTarget = false;
            _pvpVsBadge = vsPanel.gameObject;
            _pvpVsBadge.SetActive(false);

            // Bottom Action Buttons
            GameUIKit.MakeStyledButton("CustomizeClass", left.transform,
                "CHỌN CLASS & BUILD CHI TIẾT →", 15, UIButtonStyle.Tab,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 88f), new Vector2(0f, 140f), () =>
                {
                    GameSession.I.ReturnSceneAfterClassSelect = "Lobby";
                    GameSession.GoToScene("ClassSelection");
                },
                GameUIKit.GetIcon("crown"));

            _startDungeonBtn = GameUIKit.MakeStyledButton("StartDungeon", left.transform,
                "VÀO PHÓ BẢN (START DUNGEON)", 18, UIButtonStyle.Primary,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 18f), new Vector2(0f, 78f), () =>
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
                },
                GameUIKit.GetIcon("crossed_swords"));

            // Bottom-Right: 4 Ornate Gothic Party Member Cards
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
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

                // Cycle Class Buttons (Clients can edit ONLY their own assigned slot; Host edits Host/AI slots)
                GameUIKit.MakeStyledButton("PrevCls", card.transform, "◄", 14, UIButtonStyle.Secondary,
                    new Vector2(0.07f, 0.21f), new Vector2(0.28f, 0.35f), Vector2.zero, Vector2.zero, () =>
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

                GameUIKit.MakeText("CycleHint", card.transform, "Đổi Class", 12, FontStyle.Bold, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                    new Vector2(0.28f, 0.21f), new Vector2(0.72f, 0.35f), Vector2.zero, Vector2.zero);

                GameUIKit.MakeStyledButton("NextCls", card.transform, "►", 14, UIButtonStyle.Secondary,
                    new Vector2(0.72f, 0.21f), new Vector2(0.93f, 0.35f), Vector2.zero, Vector2.zero, () =>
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

                _readyBtns[i] = GameUIKit.MakeStyledButton("ReadyBtn", card.transform, "SẴN SÀNG", 13, UIButtonStyle.Selected,
                    new Vector2(0.07f, 0.06f), new Vector2(0.93f, 0.19f), Vector2.zero, Vector2.zero, () =>
                    {
                        if (LanRoomBridge.I.IsConnectedClient && slot != LanRoomBridge.I.LocalSlotIndex) return;
                        var m = GameSession.I.Party[slot];
                        m.ready = !m.ready;
                        if (LanRoomBridge.I.IsConnectedClient && slot == LanRoomBridge.I.LocalSlotIndex)
                            LanRoomBridge.I.NotifyClientSlotUpdate(m.ready);
                        else if (LanRoomBridge.I.IsHosting)
                            LanRoomBridge.I.BroadcastFromHost();
                        RefreshUI();
                    },
                    GameUIKit.GetIcon("check_seal"));

                var btnIc = _readyBtns[i].transform.Find("BtnIcon")?.GetComponent<Image>();
                _readyIcons[i] = btnIc;
            }

            _accountModal = GameUIKit.BuildAccountModal(root, RefreshUI, allowSkipClose: true);
            _updateModal = GameUIKit.BuildUpdateModal(root);
            GameSession.I.OnPartyChanged += RefreshUI;
            LanRoomBridge.I.OnStatusChanged += RefreshStatusTextOnly;
            LanRoomBridge.I.OnRoomNotice += ShowJoinNotice;
            LanRoomBridge.I.OnVersionMismatch += HandleVersionMismatch;
            RefreshUI();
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
            if (LanRoomBridge.I != null)
            {
                LanRoomBridge.I.OnStatusChanged -= RefreshStatusTextOnly;
                LanRoomBridge.I.OnRoomNotice -= ShowJoinNotice;
                LanRoomBridge.I.OnVersionMismatch -= HandleVersionMismatch;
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
            if (_netStatusTxt != null)
                _netStatusTxt.text = $"Mạng: {LanRoomBridge.I.StatusText}";
            if (_onlineCodeTxt != null)
                _onlineCodeTxt.text = LanRoomBridge.I.GetCoopModeBanner();
            if (_roomHeaderTxt != null)
            {
                var s = GameSession.I;
                string code = !string.IsNullOrEmpty(LanRoomBridge.I.OnlineRoomCode) ? LanRoomBridge.I.OnlineRoomCode : s.RoomCode;
                if (s.IsPvpDuelMode)
                    _roomHeaderTxt.text = $"ĐẤU TRƯỜNG 1v1: {code}  •  BO{s.PvpBestOf}  •  v{GameAutoUpdater.CurrentVersion}";
                else
                    _roomHeaderTxt.text = $"PHÒNG: {code}  •  v{GameAutoUpdater.CurrentVersion}  •  Thành viên: {s.ActivePartyCount()}/4 ({LanRoomBridge.I.ConnectedHumanCount} Người Thật)";
            }
            if (_startDungeonBtn != null)
            {
                var lbl = _startDungeonBtn.transform.Find("Label")?.GetComponent<Text>();
                if (lbl != null)
                {
                    if (LanRoomBridge.I.IsConnectedClient)
                        lbl.text = "CHỜ CHỦ PHÒNG BẮT ĐẦU...";
                    else
                        lbl.text = GameSession.I.IsPvpDuelMode ? "VÀO ĐẤU TRƯỜNG SOLO 1v1" : "VÀO PHÓ BẢN (START DUNGEON)";
                }
            }
        }

        private void Build3DLobbyStage()
        {
            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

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
            var s = GameSession.I;
            s.EnsureDefaultParty();
            RefreshStatusTextOnly();
            int maxUnlock = Mathf.Max(3, s.Profile.highestFloor + 1);
            if (_floorTxt != null) _floorTxt.text = $"Tầng {s.Profile.selectedFloor} (Mở khóa: {maxUnlock})";

            bool isPvp = s.IsPvpDuelMode;
            if (_btnModeCoop != null) GameUIKit.SetButtonStyle(_btnModeCoop, isPvp ? UIButtonStyle.Secondary : UIButtonStyle.Selected);
            if (_btnModePvp != null) GameUIKit.SetButtonStyle(_btnModePvp, isPvp ? UIButtonStyle.Primary : UIButtonStyle.Secondary);
            if (_coopSectionGroup != null) _coopSectionGroup.SetActive(!isPvp);
            if (_pvpSectionGroup != null) _pvpSectionGroup.SetActive(isPvp);
            if (_pvpVsBadge != null) _pvpVsBadge.SetActive(isPvp);
            if (_btnBo1 != null) GameUIKit.SetButtonStyle(_btnBo1, s.PvpBestOf == 1 ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnBo3 != null) GameUIKit.SetButtonStyle(_btnBo3, s.PvpBestOf == 3 ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnBo5 != null) GameUIKit.SetButtonStyle(_btnBo5, s.PvpBestOf == 5 ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            if (_btnPvpBalance != null)
            {
                GameUIKit.SetButtonStyle(_btnPvpBalance, s.PvpBalancedStats ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
                var bLbl = _btnPvpBalance.transform.Find("Label")?.GetComponent<Text>();
                if (bLbl != null) bLbl.text = s.PvpBalancedStats ? "Cân bằng Chỉ số PvP (Lv.20): BẬT" : "Cân bằng Chỉ số PvP: TẮT (Dùng Lv thật)";
            }

            Material stoneMat = PbrMaterialLibrary.GothicStone();
            Material goldMat = PbrMaterialLibrary.RunicGold();

            for (int i = 0; i < 4; i++)
            {
                var m = s.Party[i];
                bool active = m != null && m.active && (!isPvp || i < 2);
                _slotCards[i].SetActive(active);
                if (_stageModels[i] != null) Destroy(_stageModels[i]);

                if (!active) continue;

                // Position slot cards symmetrically for 1v1 Duel vs 4-card Co-op row
                var cardRt = _slotCards[i].GetComponent<RectTransform>();
                if (cardRt != null)
                {
                    if (isPvp)
                    {
                        float xMin = (i == 0) ? 0.30f : 0.67f;
                        cardRt.anchorMin = new Vector2(xMin, 0f);
                        cardRt.anchorMax = new Vector2(xMin + 0.27f, 0f);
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

                string sideTag = isPvp
                    ? (i == 0 ? "<color=#F8DC85>[PHE VÀNG]</color> " : "<color=#FF6E64>[PHE ĐỎ]</color> ")
                    : "";
                int dispLvl = (isPvp && s.PvpBalancedStats) ? 20 : m.level;
                _slotTitleTxts[i].text = $"{sideTag}{m.playerName}\n<size=13><color=#EDE0BA>Cấp {dispLvl}</color></size>";
                _slotSubTxts[i].text = $"<color=#F8DC85>{cls.name} — {buildName}</color>\n<size=12><color=#BDA685>{cls.roleText}</color></size>";

                var rLbl = _readyBtns[i].transform.Find("Label")?.GetComponent<Text>();
                if (rLbl != null)
                    rLbl.text = m.ready ? "ĐÃ SẴN SÀNG (READY)" : "CHƯA SẴN SÀNG";

                GameUIKit.SetButtonStyle(_readyBtns[i], m.ready ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
                if (_readyIcons[i] != null)
                    _readyIcons[i].sprite = GameUIKit.GetIcon(m.ready ? "check_seal" : "lock_iron");

                // Spawn 3D Hero: face-to-face duel pose in 1v1 mode, or 4-hunter semicircle in Co-op mode
                float xPos = isPvp ? (i == 0 ? -0.45f : 2.35f) : (-1.2f + i * 1.45f);
                float zPos = isPvp ? -0.25f : ((i % 2 == 0) ? -0.35f : 0.25f);
                float yawRot = isPvp ? (i == 0 ? 118f : -118f) : (180f + (i - 1.5f) * -8f);
                Animator anim;
                var model = CharacterVisualFactory.BuildHeroVisual(cls, _stageRoot, out anim, m.buildId);
                model.transform.position = new Vector3(xPos, 0.02f, zPos);
                model.transform.rotation = Quaternion.Euler(0f, yawRot, 0f);
                MainMenuSceneView.SetSafeLobbyBool(anim, true);

                _stageModels[i] = model;
            }
        }
    }

    /// <summary>
    /// Section 4.3 & 3.10 Class Selection & Build Scene UI (PHASE 3 - Screen B):
    /// - Left 2x5 Grid of 10 Classes with Ornate Portrait Frames & Rune Selection
    /// - Center Interactive 3D Hero on Gothic Stone Pedestal with Animation Preview Controls
    /// <summary>
    /// Section 4.3 & Phase 6 Redesigned Class Selection Scene UI (1920x1080 Ancient Gothic Dark Fantasy):
    /// - Left (390px): Clean 2x5 Class Grid (Portrait + Name + 1-line role, bright antique gold on active, dark stone on inactive)
    /// - Center (Wide 54% unobstructed Sanctuary Stage): 3D Hero Preview facing 3/4 forward, smooth mouse drag-to-rotate,
    ///   focused Gothic spotlight + subtle Action Preview Dock (never blocks weapons!)
    /// - Right (446px): Concise Dark-Charcoal Panel with single antique-gold border, 1-sentence summary,
    ///   4 clean stat bars (HP / ATK / DEF / MOBILITY), 4 compact skill rows (Q/1, 2/Z, E/3, R/4) with interactive detail tooltip,
    ///   3 Build Specialization tabs, and Confirm button.
    /// </summary>
    public class ClassSelectSceneView : MonoBehaviour
    {
        private int _previewClass;
        private int _previewBuild;
        private Transform _previewStage;
        private GameObject _previewModel;
        private Animator _previewAnim;
        private Transform _detailContainer;
        private readonly Button[] _classButtons = new Button[10];
        private GameObject _skillTooltipBox;
        private Text _skillTooltipTitle;
        private Text _skillTooltipBody;
        private bool _draggingModel;

        private int _previewComboStep;

        private static readonly string[] ShortRoleTags =
        {
            "TANK · FIGHTER",
            "TANK · SUPPORT",
            "MELEE · BRUISER",
            "MELEE · BURST",
            "RANGED · MARKSMAN",
            "RANGED · AOE MAGE",
            "CURSE · SUMMONER",
            "MELEE · AGILE",
            "HYBRID · NATURE",
            "HEALER · SUPPORT"
        };

        private static readonly string[] ShortSummaries =
        {
            "Kiếm khiên cân bằng, tiên phong phá vỡ đội hình địch.",
            "Bảo vệ đồng đội bằng khiên nặng và phòng thủ vững chắc.",
            "Đại kiếm hai tay càn quét, càng ít máu sát thương càng mạnh.",
            "Song đoản kiếm tốc độ cao, ám sát mục tiêu trọng yếu.",
            "Cung dài cơ động, bắn tỉa chính xác từ tầm xa.",
            "Pháp trượng nguyên tố hủy diệt diện rộng và khống chế.",
            "Nguyền rủa linh hồn và triệu hồi bóng tối hút sinh lực.",
            "Quyền giáp liên hoàn tốc độ cao, áp sát linh hoạt.",
            "Phép thiên nhiên hồi phục và hóa gấu mở giao tranh.",
            "Thánh chùy và khiên ánh sáng bảo hộ, hồi sinh đồng đội."
        };

        public void Build()
        {
            _previewClass = GameSession.I.Profile.selectedClass;
            _previewBuild = GameSession.I.Profile.selectedBuild;

            GameAudio.I.PlayMusic(GameMusic.MainMenu);
            Build3DPreviewStage();

            var canvas = GameUIKit.CreateCanvas("ClassSelectCanvas");
            var root = canvas.transform;
            GameUIKit.MakeSanctuaryAtmosphericVignette(root);

            // Top Slim Charcoal-Bronze Header Bar (zero cluttered double borders)
            var topBar = CreateCharcoalGothicPanel("TopHeader", root,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -68f), new Vector2(-24f, -12f), 0.88f);

            GameUIKit.MakeIcon("HdrIcon", topBar.transform, GameUIKit.GetIcon("crown"),
                new Vector2(0f, 0.18f), new Vector2(0f, 0.82f), new Vector2(16f, 0f), new Vector2(52f, 0f));

            GameUIKit.MakeText("Header", topBar.transform,
                "CHỌN LỚP NHÂN VẬT",
                22, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.36f, 1f), new Vector2(62f, 0f), Vector2.zero);

            GameUIKit.MakeText("HeaderSub", topBar.transform,
                "10 AETHER HUNTER CLASSES  •  GIỮ CHUỘT TRÁI GIỮA MÀN HÌNH ĐỂ XOAY NHÂN VẬT",
                12, FontStyle.Normal, new Color(0.76f, 0.70f, 0.56f, 0.92f), TextAnchor.MiddleCenter,
                new Vector2(0.30f, 0f), new Vector2(0.80f, 1f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeStyledButton("BackLobby", topBar.transform, "← QUAY LẠI", 14, UIButtonStyle.Secondary,
                new Vector2(0.87f, 0.14f), new Vector2(0.988f, 0.86f), Vector2.zero, Vector2.zero,
                () => GameSession.GoToScene(GameSession.I.ReturnSceneAfterClassSelect));

            // LEFT (396px): Clean 2x5 Grid of 10 Classes
            var leftGrid = CreateCharcoalGothicPanel("ClassGrid", root,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(24f, 24f), new Vector2(420f, -80f), 0.86f);

            GameUIKit.MakeText("GridTitle", leftGrid.transform, "HỆ PHÁI THỢ SĂN", 14, FontStyle.Bold, GameUIKit.ColGold, TextAnchor.MiddleLeft,
                new Vector2(0.055f, 0.935f), new Vector2(0.945f, 0.978f), Vector2.zero, Vector2.zero);

            for (int i = 0; i < 10; i++)
            {
                int cid = i;
                ClassDef c = GameDB.Classes[i];
                int col = i % 2;
                int row = i / 2;
                float xMin = 0.044f + col * 0.468f;
                float xMax = xMin + 0.444f;
                float yMax = 0.922f - row * 0.180f;
                float yMin = yMax - 0.164f;

                var btn = GameUIKit.MakeStyledButton("Class_" + c.name, leftGrid.transform, "", 14, UIButtonStyle.Secondary,
                    new Vector2(xMin, yMin), new Vector2(xMax, yMax), Vector2.zero, Vector2.zero, () =>
                    {
                        _previewClass = cid;
                        _previewBuild = 0;
                        RefreshSelection();
                    });
                _classButtons[i] = btn;

                Sprite ic = GameUIKit.GetClassIcon(i);
                if (ic != null)
                {
                    GameUIKit.MakeIcon("Ic", btn.transform, ic,
                        new Vector2(0.05f, 0.12f), new Vector2(0.38f, 0.88f), Vector2.zero, Vector2.zero);
                }

                string shortTag = i < ShortRoleTags.Length ? ShortRoleTags[i].Split('·')[0].Trim() : c.roleText;
                GameUIKit.MakeText("Name", btn.transform,
                    $"<color=#F8DC85>{c.name}</color>\n<size=11><color=#BFA984>{shortTag}</color></size>",
                    15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0.41f, 0.08f), new Vector2(0.96f, 0.92f), Vector2.zero, Vector2.zero);
            }

            // CENTER-BOTTOM: Compact Action Preview Dock (unobtrusive, below hero's boots)
            var animBar = CreateCharcoalGothicPanel("AnimButtons", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-215f, 24f), new Vector2(185f, 78f), 0.84f);

            GameUIKit.MakeStyledButton("TryAtk", animBar.transform, "Đánh", 13, UIButtonStyle.Secondary,
                new Vector2(0.02f, 0.14f), new Vector2(0.26f, 0.86f), Vector2.zero, Vector2.zero,
                () => TriggerPreviewAnim("Attack"), GameUIKit.GetIcon("sword"));

            GameUIKit.MakeStyledButton("TryCast", animBar.transform, "Chiêu", 13, UIButtonStyle.Secondary,
                new Vector2(0.275f, 0.14f), new Vector2(0.515f, 0.86f), Vector2.zero, Vector2.zero,
                () => TriggerPreviewAnim("Cast"), GameUIKit.GetIcon("exp"));

            GameUIKit.MakeStyledButton("TryDodge", animBar.transform, "Né", 13, UIButtonStyle.Secondary,
                new Vector2(0.53f, 0.14f), new Vector2(0.75f, 0.86f), Vector2.zero, Vector2.zero,
                () => TriggerPreviewAnim("Dodge"), GameUIKit.GetIcon("dodge"));

            GameUIKit.MakeStyledButton("ResetRot", animBar.transform, "Xoay ↺", 12, UIButtonStyle.Secondary,
                new Vector2(0.765f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero,
                () => { if (_previewModel != null) _previewModel.transform.rotation = Quaternion.Euler(0f, 165f, 0f); });

            // RIGHT (460px): Crisp Charcoal-Stone Class Details Panel with Breathing Room
            var right = CreateCharcoalGothicPanel("RightDetails", root,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-484f, 24f), new Vector2(-24f, -80f), 0.88f);
            _detailContainer = GameUIKit.MakeRect("DetailContent", right.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Interactive Skill Tooltip Popup (anchored cleanly beside Right Details panel on hover/click)
            var tipPanel = CreateCharcoalGothicPanel("SkillTooltipPopup", root,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-810f, -68f), new Vector2(-496f, 68f), 0.95f);
            _skillTooltipBox = tipPanel.gameObject;
            _skillTooltipTitle = GameUIKit.MakeText("TipTitle", tipPanel.transform, "", 15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(14f, 8f), new Vector2(-14f, -12f));
            _skillTooltipBody = GameUIKit.MakeText("TipBody", tipPanel.transform, "", 13, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -38f));
            _skillTooltipBox.SetActive(false);

            RefreshSelection();
        }

        private static Image CreateCharcoalGothicPanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, float alpha)
        {
            return GameUIKit.MakeStyledPanel(name, parent, UIPanelStyle.Standard, aMin, aMax, oMin, oMax,
                new Color(0.98f, 0.94f, 0.88f, Mathf.Clamp(alpha + 0.08f, 0.85f, 0.98f)));
        }

        private void Build3DPreviewStage()
        {
            AbyssalPostProcessing.EnsureGlobalVolumeAndCameraSetup(transform);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.022f, 0.024f, 0.036f);
                // Frame Hero centered cleanly between Left (420px) and Right (460px) panels with weapons fully visible!
                Camera.main.transform.position = new Vector3(0.08f, 1.38f, -4.15f);
                Camera.main.transform.rotation = Quaternion.Euler(4.5f, 0f, 0f);
                Camera.main.fieldOfView = 42f;
            }

            _previewStage = new GameObject("ClassPreviewStage").transform;
            _previewStage.SetParent(transform, false);

            ModularDungeonArchitect.BuildGothicSanctuaryStage(_previewStage, Vector3.zero, wideForParty: false);

            // Focused Gothic 3-point Hero Showcase Lighting (warm front-3/4 key + cool moonlight rim + subtle weapon fill)
            var keyGo = new GameObject("HeroShowcaseKeyLight");
            keyGo.transform.SetParent(_previewStage, false);
            keyGo.transform.position = new Vector3(1.15f, 2.75f, -2.45f);
            var pl = keyGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1.0f, 0.86f, 0.62f);
            pl.range = 14f;
            pl.intensity = 2.95f;
            pl.shadows = LightShadows.None;

            var rimGo = new GameObject("HeroShowcaseMoonRim");
            rimGo.transform.SetParent(_previewStage, false);
            rimGo.transform.position = new Vector3(-1.85f, 2.85f, 1.65f);
            var rpl = rimGo.AddComponent<Light>();
            rpl.type = LightType.Point;
            rpl.color = new Color(0.48f, 0.66f, 1.0f);
            rpl.range = 13f;
            rpl.intensity = 2.10f;
            rpl.shadows = LightShadows.None;

            var fillGo = new GameObject("HeroShowcaseWeaponFill");
            fillGo.transform.SetParent(_previewStage, false);
            fillGo.transform.position = new Vector3(-1.35f, 1.55f, -2.10f);
            var fpl = fillGo.AddComponent<Light>();
            fpl.type = LightType.Point;
            fpl.color = new Color(0.88f, 0.78f, 0.64f);
            fpl.range = 9f;
            fpl.intensity = 1.25f;
            fpl.shadows = LightShadows.None;
        }

        private void TriggerPreviewAnim(string trigger)
        {
            ClassDef cls = GameDB.GetClass(_previewClass);
            Color accent = ClassSpecializationSystem.GetBuildAccentColor(_previewClass, _previewBuild, cls.color);

            if (_previewAnim != null)
            {
                if (trigger == "Attack")
                {
                    int step = _previewComboStep % 3;
                    _previewComboStep = (step + 1) % 3;
                    var pars = _previewAnim.parameters;
                    for (int p = 0; p < pars.Length; p++)
                    {
                        if (pars[p].name == "ComboStep" && pars[p].type == AnimatorControllerParameterType.Int)
                            _previewAnim.SetInteger("ComboStep", step);
                    }
                    _previewAnim.SetTrigger("Attack");
                }
                else
                {
                    _previewAnim.SetTrigger(trigger);
                }
            }

            if (_previewModel != null)
            {
                var wRig = _previewModel.GetComponent<WeaponRigController>();
                if (wRig != null && trigger == "Attack")
                    wRig.TriggerBowDraw(0.24f);

                var trails = _previewModel.GetComponentsInChildren<WeaponBladeTrail3D>(true);
                for (int i = 0; i < trails.Length; i++)
                    trails[i].Activate(0.36f, accent);

                Vector3 rootPos = _previewModel.transform.position;
                Vector3 origin = rootPos + Vector3.up * 1.12f;
                Quaternion facing = _previewModel.transform.rotation;
                Vector3 fwd = _previewModel.transform.forward;

                var gng = AbyssalDungeon.VFX.GnGSkillVfxDispatcher.EnsureInstance();

                if (trigger == "Attack")
                {
                    int playedStep = (_previewComboStep + 2) % 3;
                    GameAudio.I.PlayWeaponAttack(_previewClass, playedStep, isHeavy: playedStep == 2, isFinisher: playedStep == 2, 0.78f);
                    if (gng != null)
                        gng.PlayComboOrHeavy(_previewClass, 2, playedStep == 2, rootPos, facing);

                    if (_previewClass == 4 || _previewClass == 5 || _previewClass == 8)
                    {
                        Color unifiedCol = CombatFeelManager.GetUnifiedClassVfxColor(_previewClass, accent);
                        Vector3 muzzle = wRig != null ? wRig.GetProjectileSpawnWorldPos(origin, fwd) : (origin + fwd * 0.85f);
                        var demoProj = new GameObject("PreviewHelixShot");
                        demoProj.transform.position = muzzle;
                        demoProj.transform.rotation = facing;
                        AbyssalDungeon.VFX.WeaponVfxFactory.BuildProjectile3DVisual(
                            demoProj, _previewClass == 4, unifiedCol, playedStep == 2, out Material demoTrailMat, _previewClass, true);
                        var mover = demoProj.AddComponent<PreviewLinearProjectileFx>();
                        mover.Init(fwd * 15f, 0.36f, demoTrailMat);
                    }
                    else
                    {
                        bool heavy = (playedStep == 2 || _previewClass == 2 || _previewClass == 1);
                        bool isBladed = (_previewClass == 0 || _previewClass == 2 || _previewClass == 3 || _previewClass == 6);
                        Color edgeTint = CombatFeelManager.GetUnifiedClassVfxColor(_previewClass, accent);
                        if (playedStep == 2 && isBladed)
                        {
                            CombatFeelManager.I.SpawnTsubameCrossSlash(
                                origin + fwd * 0.16f, facing,
                                1.92f, 165f, edgeTint, 0.30f, 0.74f, tripleCross: (_previewClass == 3 || _previewClass == 0));
                        }
                        else
                        {
                            CombatFeelManager.I.SpawnSlashArc(
                                origin + fwd * 0.14f, facing,
                                heavy ? 1.85f : 1.55f,
                                heavy ? 158f : 138f,
                                playedStep == 1 ? 22f : -18f,
                                new Color(0.96f, 0.98f, 1.0f),
                                edgeTint,
                                heavy ? 0.28f : 0.22f,
                                heavy ? 0.82f : 0.62f,
                                playedStep == 1);
                        }
                    }
                }
                else if (trigger == "Cast")
                {
                    Color unifiedCol = CombatFeelManager.GetUnifiedClassVfxColor(_previewClass, accent);
                    SkillDef ultDef = cls.skills != null && cls.skills.Length > 3 ? cls.skills[3] : null;
                    SkillKind previewKind = ultDef != null ? ultDef.kind : SkillKind.SelfAoE;
                    GameAudio.I.PlayWeaponSkill(_previewClass, ultDef, 3, 0.85f);
                    if (gng != null)
                        gng.PlayClassSkill(_previewClass, 3, previewKind, rootPos, rootPos + fwd * 1.6f, facing, unifiedCol);
                }
                else
                {
                    GameAudio.I.PlaySfx(GameSfx.Dodge, 0.65f);
                    GlassAfterimagePool.SpawnCharacterGlassAfterimage(
                        _previewModel.transform,
                        accent,
                        duration: 0.68f,
                        baseOpacity: 0.94f,
                        driftVelocity: -fwd * 1.35f);
                }
                return;
            }

            GameAudio.I.PlaySfx(GameSfx.Attack, 0.6f);
        }

        private void Update()
        {
            if (_previewModel == null) return;

            bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            if (Input.GetMouseButtonDown(0) && !overUi)
                _draggingModel = true;
            if (Input.GetMouseButtonUp(0))
                _draggingModel = false;

            if (_draggingModel && Input.GetMouseButton(0))
            {
                _previewModel.transform.Rotate(0f, -Input.GetAxis("Mouse X") * 7.5f, 0f, Space.World);
            }
        }

        private void ShowSkillTooltip(string keyTag, SkillDef sk)
        {
            if (_skillTooltipBox == null || sk == null) return;
            _skillTooltipTitle.text = $"[{keyTag}] {sk.name}";
            _skillTooltipBody.text =
                $"<color=#F8DC85>Hồi chiêu: {sk.cooldown:0.#}s   •   Mana: {sk.mana:0}</color>\n\n{sk.desc}";
            _skillTooltipBox.SetActive(true);
        }

        private void HideSkillTooltip()
        {
            if (_skillTooltipBox != null) _skillTooltipBox.SetActive(false);
        }

        private static void BuildStatBarRow(Transform parent, string label, string valueText, float norm01, Color fillCol, float yTop)
        {
            GameUIKit.MakeText("Lbl_" + label, parent, label, 12, FontStyle.Bold, new Color(0.84f, 0.78f, 0.64f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, yTop - 22f), new Vector2(106f, yTop));

            var bg = GameUIKit.MakePanel("BarBg_" + label, parent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(110f, yTop - 17f), new Vector2(-78f, yTop - 5f),
                new Color(0.04f, 0.038f, 0.045f, 0.95f));
            var fill = GameUIKit.MakePanel("Fill", bg.transform,
                Vector2.zero, new Vector2(Mathf.Clamp(norm01, 0.08f, 1f), 1f), new Vector2(1f, 1f), new Vector2(-1f, -1f), fillCol);

            GameUIKit.MakeText("Val_" + label, parent, valueText, 12, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-74f, yTop - 22f), new Vector2(-20f, yTop));
        }

        private void RefreshSelection()
        {
            HideSkillTooltip();
            ClassDef cls = GameDB.GetClass(_previewClass);

            for (int i = 0; i < 10; i++)
            {
                if (_classButtons[i] != null)
                    GameUIKit.SetButtonStyle(_classButtons[i], (i == _previewClass) ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
            }

            if (_previewModel != null) Destroy(_previewModel);
            _previewModel = CharacterVisualFactory.BuildHeroVisual(cls, _previewStage, out _previewAnim, _previewBuild);
            _previewModel.transform.position = new Vector3(0f, 0.02f, 0f);
            // Heroic 3/4 front stance showing both right-hand weapon and left-hand shield/bow clearly!
            _previewModel.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
            MainMenuSceneView.SetSafeLobbyBool(_previewAnim, false);

            Color buildCol = ClassSpecializationSystem.GetBuildAccentColor(_previewClass, _previewBuild, cls.color);

            for (int i = _detailContainer.childCount - 1; i >= 0; i--)
                Destroy(_detailContainer.GetChild(i).gameObject);

            // 1. Clean Header: Portrait + CLASS NAME + Role Tag + 1 Short Sentence
            Sprite clsPortrait = GameUIKit.GetClassIcon(_previewClass);
            if (clsPortrait != null)
            {
                var pBox = CreateCharcoalGothicPanel("PortraitFrame", _detailContainer,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -92f), new Vector2(92f, -20f), 0.95f);
                GameUIKit.MakeIcon("ClsPortrait", pBox.transform, clsPortrait,
                    new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f), Vector2.zero, Vector2.zero);
            }

            string roleTag = (_previewClass >= 0 && _previewClass < ShortRoleTags.Length) ? ShortRoleTags[_previewClass] : cls.roleText;
            string summary = (_previewClass >= 0 && _previewClass < ShortSummaries.Length) ? ShortSummaries[_previewClass] : cls.desc;

            GameUIKit.MakeText("Title", _detailContainer, cls.name.ToUpper(), 24, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(106f, -52f), new Vector2(-20f, -18f));

            GameUIKit.MakeText("RoleTag", _detailContainer, roleTag, 12, FontStyle.Bold, new Color(0.84f, 0.68f, 0.36f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(106f, -72f), new Vector2(-20f, -50f));

            GameUIKit.MakeText("Summary", _detailContainer, summary, 13, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -138f), new Vector2(-20f, -98f));

            GameUIKit.MakePanel("Div1", _detailContainer,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -145f), new Vector2(-20f, -143f),
                new Color(0.68f, 0.52f, 0.24f, 0.48f));

            // 2. 4 Main Stat Bars (HP, ATK, DEF, MOBILITY — fixed float format!)
            BuildStatBarRow(_detailContainer, "HP",       $"{cls.hp:0}",          cls.hp / 1350f,        new Color(0.78f, 0.22f, 0.22f), -156f);
            BuildStatBarRow(_detailContainer, "ATK",      $"{cls.atk:0}",         cls.atk / 115f,        new Color(0.88f, 0.54f, 0.20f), -184f);
            BuildStatBarRow(_detailContainer, "DEF",      $"{cls.def:0}",         cls.def / 85f,         new Color(0.32f, 0.58f, 0.86f), -212f);
            BuildStatBarRow(_detailContainer, "MOBILITY", $"{cls.moveSpeed:0.0}", cls.moveSpeed / 7.2f,  new Color(0.28f, 0.78f, 0.44f), -240f);

            GameUIKit.MakePanel("Div2", _detailContainer,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -274f), new Vector2(-20f, -272f),
                new Color(0.68f, 0.52f, 0.24f, 0.48f));

            // 3. 4 Compact Skills (Q/1, 2/Z, E/3, R/4 ★) with Hover/Click Detail Tooltip (Zero border overlap!)
            GameUIKit.MakeText("SkHdr", _detailContainer, "KỸ NĂNG CHÍNH  <size=11><color=#9E9074>(Di chuột / bấm để xem chi tiết)</color></size>",
                13, FontStyle.Bold, GameUIKit.ColGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -300f), new Vector2(-20f, -278f));

            string[] keys = { "Q / 1", "2 / Z", "E / 3", "R / 4 ★" };
            for (int s = 0; s < 4; s++)
            {
                SkillDef sk = cls.skills[s];
                string keyTag = keys[s];
                float top = -308f - s * 78f;

                var skCard = GameUIKit.MakePanel("Sk" + s, _detailContainer,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, top - 70f), new Vector2(-20f, top),
                    s == 3 ? new Color(0.14f, 0.11f, 0.08f, 0.94f) : new Color(0.10f, 0.09f, 0.105f, 0.90f));
                var skOut = skCard.gameObject.AddComponent<Outline>();
                skOut.effectColor = s == 3 ? new Color(0.95f, 0.76f, 0.30f, 0.92f) : new Color(0.56f, 0.44f, 0.22f, 0.65f);
                skOut.effectDistance = new Vector2(1f, -1f);

                // Hover & Click tooltip triggers
                var skBtn = skCard.gameObject.AddComponent<Button>();
                skBtn.transition = Selectable.Transition.ColorTint;
                skBtn.onClick.AddListener(() => ShowSkillTooltip(keyTag, sk));

                var trig = skCard.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var enterE = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enterE.callback.AddListener(_ => ShowSkillTooltip(keyTag, sk));
                trig.triggers.Add(enterE);
                var exitE = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                exitE.callback.AddListener(_ => HideSkillTooltip());
                trig.triggers.Add(exitE);

                GameUIKit.MakeIcon("SkIc", skCard.transform, GameUIKit.GetSkillIcon(sk),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -24f), new Vector2(58f, 24f));

                GameUIKit.MakeText("SkTitle", skCard.transform,
                    $"<color=#D9B057>[{keyTag}]</color> {sk.name}",
                    13, FontStyle.Bold, s == 3 ? GameUIKit.ColGoldBright : GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(68f, 32f), new Vector2(-14f, -12f));

                string shortDesc = sk.desc != null && sk.desc.Length > 52 ? (sk.desc.Substring(0, 49) + "...") : (sk.desc ?? "");
                GameUIKit.MakeText("SkDesc", skCard.transform, shortDesc, 11, FontStyle.Normal, new Color(0.78f, 0.73f, 0.62f), TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(68f, 10f), new Vector2(-14f, -34f));
            }

            // 4. 3 Build Specializations + Confirm Button
            GameUIKit.MakeText("BuildHeader", _detailContainer, "HƯỚNG BUILD", 13, FontStyle.Bold, GameUIKit.ColGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 166f), new Vector2(-20f, 190f));

            for (int b = 0; b < 3; b++)
            {
                int bIdx = b;
                bool active = (_previewBuild == b);
                GameUIKit.MakeStyledButton("BuildBtn" + b, _detailContainer, cls.builds[b], 12,
                    active ? UIButtonStyle.Selected : UIButtonStyle.Tab,
                    new Vector2(0.044f + b * 0.310f, 0f), new Vector2(0.336f + b * 0.310f, 0f),
                    new Vector2(0f, 120f), new Vector2(0f, 162f), () =>
                    {
                        _previewBuild = bIdx;
                        RefreshSelection();
                    });
            }

            GameUIKit.MakeText("BuildNote", _detailContainer,
                cls.buildDesc[_previewBuild],
                12, FontStyle.Italic, buildCol, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(22f, 80f), new Vector2(-22f, 118f));

            GameUIKit.MakeStyledButton("Confirm", _detailContainer,
                $"XÁC NHẬN • {cls.name.ToUpper()}", 16, UIButtonStyle.Primary,
                new Vector2(0.044f, 0f), new Vector2(0.956f, 0f), new Vector2(0f, 18f), new Vector2(0f, 70f), () =>
                {
                    GameSession.I.SelectLocalClass(_previewClass, _previewBuild);
                    if (LanRoomBridge.I.IsConnectedClient)
                        LanRoomBridge.I.NotifyClientSlotUpdate(true);
                    else
                        LanRoomBridge.I.BroadcastFromHost();
                    GameSession.GoToScene(GameSession.I.ReturnSceneAfterClassSelect);
                },
                GameUIKit.GetIcon("check_seal"));
        }
    }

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
