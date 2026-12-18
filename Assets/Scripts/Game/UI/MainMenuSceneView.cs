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
        [SerializeField] private Canvas _canvas;
        [SerializeField] private GameObject _howToModal;
        [SerializeField] private GameObject _settingsModal;
        [SerializeField] private GameObject _accountModal;
        [SerializeField] private GameObject _updateModalGo;
        private GameUIKit.UpdateModalHandle _updateModal;
        [SerializeField] private Button _updateCheckBtn;
        [SerializeField] private Text _updateCheckBtnLbl;
        [SerializeField] private Text _heroInfoTitleTxt;
        [SerializeField] private Text _heroInfoSubTxt;
        [SerializeField] private Text _stageHeroTxt;
        [SerializeField] private Image _heroPortraitImg;
        [SerializeField] private Transform _stageRoot;
        [SerializeField] private GameObject _heroPreview;
        [SerializeField] private Animator _heroAnim;
        [SerializeField] private int _bakedHeroClassId = -1;
        [SerializeField] private int _bakedHeroBuildId = -1;

        [SerializeField] private Button _btnAccount;
        [SerializeField] private Button _btnPlay;
        [SerializeField] private Button _btnClasses;
        [SerializeField] private Button _btnTown;
        [SerializeField] private Button _btnShowcase;
        [SerializeField] private Button _btnHowTo;
        [SerializeField] private Button _btnSettings;
        [SerializeField] private Button _btnQuit;
        [SerializeField] private Button _btnHowToClose;

        public void Build()
        {
            if (Application.isPlaying) GameAudio.I.PlayMusic(GameMusic.MainMenu);
            Build3DMenuStage();

            _canvas = GameUIKit.CreateCanvas("MainMenuCanvas");
            var root = _canvas.transform;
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
            var p = GameSession.SafeProfile;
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

            _btnAccount = GameUIKit.MakeStyledButton("BtnAccount", charPlaque.transform, "Tài Khoản", 12, UIButtonStyle.Primary,
                new Vector2(0.76f, 0.22f), new Vector2(0.96f, 0.78f), Vector2.zero, Vector2.zero, null);

            // 7 Antique Metal Command Buttons
            float btnTop = -232f;
            float btnStep = 72f;

            _btnPlay = GameUIKit.MakeStyledButton("BtnPlay", leftCard.transform,
                "KHỞI HÀNH — SẢNH CO-OP & SOLO 1v1", 17, UIButtonStyle.Primary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - 58f), new Vector2(0f, btnTop),
                null, GameUIKit.GetIcon("crossed_swords"));

            _btnClasses = GameUIKit.MakeStyledButton("BtnClasses", leftCard.transform,
                "ĐỀN CHỌN LỚP NHÂN VẬT (10 CLASSES)", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep - 58f), new Vector2(0f, btnTop - btnStep),
                null, GameUIKit.GetIcon("crown"));

            _btnTown = GameUIKit.MakeStyledButton("BtnTown", leftCard.transform,
                "THỊ TRẤN AETHER HAVEN (RÈN & NÂNG CẤP)", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 2 - 58f), new Vector2(0f, btnTop - btnStep * 2),
                null, GameUIKit.GetIcon("anvil"));

            _btnShowcase = GameUIKit.MakeStyledButton("BtnShowcase", leftCard.transform,
                "PHÒNG TRƯNG BÀY DI VẬT 3D (SHOWCASE)", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 3 - 58f), new Vector2(0f, btnTop - btnStep * 3),
                null, GameUIKit.GetIcon("portal"));

            _btnHowTo = GameUIKit.MakeStyledButton("BtnHowTo", leftCard.transform,
                "CỔ THƯ HƯỚNG DẪN & ĐIỀU KHIỂN", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 4 - 58f), new Vector2(0f, btnTop - btnStep * 4),
                null, GameUIKit.GetIcon("exp"));

            _btnSettings = GameUIKit.MakeStyledButton("BtnSettings", leftCard.transform,
                "CÀI ĐẶT ÂM THANH & ĐỒ HỌA", 16, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 5 - 58f), new Vector2(0f, btnTop - btnStep * 5),
                null, GameUIKit.GetIcon("settings"));

            _btnQuit = GameUIKit.MakeStyledButton("BtnQuit", leftCard.transform,
                "THOÁT KHỎI HẦM NGỤC (QUIT GAME)", 16, UIButtonStyle.Danger,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f),
                new Vector2(0f, btnTop - btnStep * 6 - 58f), new Vector2(0f, btnTop - btnStep * 6),
                null, GameUIKit.GetIcon("skull_boss"));

            GameUIKit.MakeText("FooterVer", leftCard.transform,
                $"ANCIENT GOTHIC EDITION • v{GameAutoUpdater.CurrentVersion} • 10 CLASSES • ONLINE CO-OP",
                12, FontStyle.Italic, GameUIKit.ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0f), new Vector2(0.95f, 0f), new Vector2(0f, 14f), new Vector2(0f, 38f));

            // Top-Right Compact Version & Update Check Button
            _updateCheckBtn = GameUIKit.MakeStyledButton("BtnCheckUpdate", root,
                $"Phiên bản v{GameAutoUpdater.CurrentVersion}  •  Kiểm tra cập nhật", 12, UIButtonStyle.Secondary,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -72f), new Vector2(-36f, -30f),
                null, GameUIKit.GetIcon("portal"));
            _updateCheckBtnLbl = _updateCheckBtn.transform.Find("Label")?.GetComponent<Text>();

            // Bottom-Right 3D Hero Stage Plaque
            var stageBanner = GameUIKit.MakeStyledPanel(
                "HeroStagePlaque", root, UIPanelStyle.Notification,
                new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-560f, 36f), new Vector2(-44f, 128f));

            GameUIKit.MakeIcon("StageCrest", stageBanner.transform, GameUIKit.GetIcon("shield"),
                new Vector2(0.03f, 0.16f), new Vector2(0.15f, 0.84f), Vector2.zero, Vector2.zero);

            _stageHeroTxt = GameUIKit.MakeText("StageHeroTxt", stageBanner.transform,
                $"<color=#F8DC85>{curCls.name.ToUpper()} — {curBuildName}</color>\n" +
                $"<size=13>{curCls.roleText}  •  Nội tại: {curCls.passive}</size>",
                15, FontStyle.Bold, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.17f, 0.10f), new Vector2(0.97f, 0.90f), Vector2.zero, Vector2.zero);

            BuildHowToModal(root);
            BuildSettingsModal(root);
            _accountModal = GameUIKit.BuildAccountModal(root, RefreshHeroSummaryAfterAuth, allowSkipClose: true);
            _updateModal = GameUIKit.BuildUpdateModal(root);
            _updateModalGo = _updateModal != null ? _updateModal.Root : null;

            if (Application.isPlaying)
            {
                WireButtonsAndRuntimeLogic();
            }
        }

        public void BindPrebaked()
        {
            GameAudio.I.PlayMusic(GameMusic.MainMenu);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

            if (_stageRoot != null)
            {
                ModularDungeonArchitect.AttachRuntimeStageAmbientVfx(_stageRoot, new Vector3(1.35f, 0f, -0.45f));
                ModularDungeonArchitect.AttachRuntimeLightFixtureVfx(_stageRoot);
            }

            if (_settingsModal != null) GameUIKit.BindSettingsModal(_settingsModal, includeResetSave: true);
            if (_accountModal != null) GameUIKit.BindAccountModal(_accountModal, RefreshHeroSummaryAfterAuth, allowSkipClose: true);
            if (_updateModalGo != null) _updateModal = GameUIKit.BindUpdateModal(_updateModalGo);

            WireButtonsAndRuntimeLogic();
            RefreshHeroSummaryAfterAuth();
            if (_howToModal != null)
            {
                var bodyTxt = _howToModal.transform.Find("Body")?.GetComponent<Text>();
                if (bodyTxt != null) bodyTxt.text = GetHowToBodyText();
            }
        }

        private void WireButtonsAndRuntimeLogic()
        {
            GameUIKit.RebindButton(_btnAccount, () =>
            {
                if (_accountModal != null)
                {
                    _accountModal.transform.SetAsLastSibling();
                    _accountModal.SetActive(true);
                }
            });
            GameUIKit.RebindButton(_btnPlay, () => GameSession.GoToScene("Lobby"));
            GameUIKit.RebindButton(_btnClasses, () =>
            {
                GameSession.I.ReturnSceneAfterClassSelect = "MainMenu";
                GameSession.GoToScene("ClassSelection");
            });
            GameUIKit.RebindButton(_btnTown, () => GameSession.GoToScene("Town"));
            GameUIKit.RebindButton(_btnShowcase, () => GameSession.GoToScene("VisualShowcase"));
            GameUIKit.RebindButton(_btnHowTo, () => { if (_howToModal != null) _howToModal.SetActive(true); });
            GameUIKit.RebindButton(_btnSettings, () => { if (_settingsModal != null) _settingsModal.SetActive(true); });
            GameUIKit.RebindButton(_btnQuit, () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
            GameUIKit.RebindButton(_btnHowToClose, () => { if (_howToModal != null) _howToModal.SetActive(false); });
            GameUIKit.RebindButton(_updateCheckBtn, () => _updateModal?.OpenManualCheck());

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
            if (_stageHeroTxt != null)
                _stageHeroTxt.text = $"<color=#F8DC85>{curCls.name.ToUpper()} — {curBuildName}</color>\n" +
                    $"<size=13>{curCls.roleText}  •  Nội tại: {curCls.passive}</size>";
            if (_heroPortraitImg != null)
                _heroPortraitImg.sprite = GameUIKit.GetClassIcon(p.selectedClass);

            if (_stageRoot != null)
            {
                bool matchesPrebaked = _heroPreview != null && _bakedHeroClassId == p.selectedClass && _bakedHeroBuildId == p.selectedBuild;
                if (!matchesPrebaked)
                {
                    if (_heroPreview != null) GameUIKit.SafeDestroy(_heroPreview);
                    _heroPreview = CharacterVisualFactory.BuildHeroVisual(curCls, _stageRoot, out _heroAnim, p.selectedBuild);
                    _heroPreview.transform.position = new Vector3(1.35f, 0.02f, -0.55f);
                    _heroPreview.transform.rotation = Quaternion.Euler(0f, -162f, 0f);
                    _bakedHeroClassId = p.selectedClass;
                    _bakedHeroBuildId = p.selectedBuild;
                }
                else if (_heroAnim == null && _heroPreview != null)
                {
                    _heroAnim = _heroPreview.GetComponentInChildren<Animator>();
                }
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
            if (!Application.isPlaying) atmo.ConfigureForPrebake(DungeonBiome.AncientDungeon);
            else atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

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

            var prof = GameSession.SafeProfile;
            ClassDef cls = GameDB.GetClass(prof.selectedClass);
            _heroPreview = CharacterVisualFactory.BuildHeroVisual(cls, _stageRoot, out _heroAnim, prof.selectedBuild);
            _heroPreview.transform.position = new Vector3(1.35f, 0.02f, -0.55f);
            _heroPreview.transform.rotation = Quaternion.Euler(0f, -162f, 0f);
            _bakedHeroClassId = prof.selectedClass;
            _bakedHeroBuildId = prof.selectedBuild;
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

        private static string GetHowToBodyText()
        {
            return
                "• <color=#F8DC85>Di chuyển Nhân vật:</color> W, A, S, D  |  <color=#F8DC85>Xoay Camera:</color> Di chuột (hoặc giữ Chuột Phải)\n" +
                "• <color=#F8DC85>Đánh thường & Phá Giáp:</color> Chuột Trái (Combo 3 nhịp) | Chuột Phải / X (Đòn nặng)\n" +
                "• <color=#F8DC85>4 Kỹ năng Chủ động & Tuyệt kỹ:</color> Q/1, 2/Z, E/3 và R/4\n" +
                "• <color=#F8DC85>Đỡ Đòn & Phản Đòn Hoàn Hảo:</color> Giữ phím <b>G</b> (giảm 65% ST; đỡ đúng 0.28s đầu phản choáng + giảm 92% ST)\n" +
                "• <color=#F8DC85>Giải Khống Chế (Cleanse CC):</color> Phím <b>C</b> (hoặc 6) — dùng được ngay khi đang Choáng/Đóng băng, miễn CC 1.5s\n" +
                "• <color=#F8DC85>Nhảy & Né Đòn:</color> Phím Shift (Nhảy co chân)  |  Phím Space (Lướt bóng kính né đòn)\n" +
                "• <color=#F8DC85>Hồi máu & Tương tác:</color> Phím H (PvP giới hạn tối đa 3 lần hồi máu/hiệp)  |  Phím F (Rương / Cổng)  |  Tab (Khóa mục tiêu)\n" +
                "• <color=#F8DC85>Giao diện nhanh:</color> Phím I (Hành trang & Build)  |  Phím K (Kỹ năng)  |  Phím M (Bản đồ)\n" +
                "• <color=#F8DC85>Chế độ chơi Online & Offline:</color> Phó bản Co-op 4 người, Đấu trường Solo 1v1 và Đấu Đội 2v2 (BO1/BO3/BO5).";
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

            string body = GetHowToBodyText();

            GameUIKit.MakeText("Body", img.transform, body, 16, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(36f, 92f), new Vector2(-36f, -86f));

            _btnHowToClose = GameUIKit.MakeStyledButton("Close", img.transform, "ĐÃ LĨNH HỘI (ĐÓNG)", 17, UIButtonStyle.Primary,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 22f), new Vector2(150f, 74f),
                () => _howToModal.SetActive(false), GameUIKit.GetIcon("check_seal"));

            _howToModal.SetActive(false);
        }

        private void BuildSettingsModal(Transform root)
        {
            _settingsModal = GameUIKit.BuildSettingsModal(root, includeResetSave: true);
        }
    }
}
