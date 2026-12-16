using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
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
        [SerializeField] private Canvas _canvas;
        [SerializeField] private int _previewClass;
        [SerializeField] private int _previewBuild;
        [SerializeField] private int _bakedClassId = -1;
        [SerializeField] private int _bakedBuildId = -1;
        [SerializeField] private Transform _previewStage;
        [SerializeField] private GameObject _previewModel;
        [SerializeField] private Animator _previewAnim;
        [SerializeField] private Transform _detailContainer;
        [SerializeField] private Button[] _classButtons = new Button[10];
        [SerializeField] private GameObject _skillTooltipBox;
        [SerializeField] private Text _skillTooltipTitle;
        [SerializeField] private Text _skillTooltipBody;
        [SerializeField] private Button _btnBackLobby;
        [SerializeField] private Button _btnTryAtk;
        [SerializeField] private Button _btnTryCast;
        [SerializeField] private Button _btnTryDodge;
        [SerializeField] private Button _btnResetRot;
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
            var prof = GameSession.SafeProfile;
            _previewClass = prof.selectedClass;
            _previewBuild = prof.selectedBuild;

            if (Application.isPlaying) GameAudio.I.PlayMusic(GameMusic.MainMenu);
            Build3DPreviewStage();

            _canvas = GameUIKit.CreateCanvas("ClassSelectCanvas");
            var root = _canvas.transform;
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

            _btnBackLobby = GameUIKit.MakeStyledButton("BackLobby", topBar.transform, "← QUAY LẠI", 14, UIButtonStyle.Secondary,
                new Vector2(0.87f, 0.14f), new Vector2(0.988f, 0.86f), Vector2.zero, Vector2.zero, null);

            // LEFT (396px): Clean 2x5 Grid of 10 Classes
            var leftGrid = CreateCharcoalGothicPanel("ClassGrid", root,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(24f, 24f), new Vector2(420f, -80f), 0.86f);

            GameUIKit.MakeText("GridTitle", leftGrid.transform, "HỆ PHÁI THỢ SĂN", 14, FontStyle.Bold, GameUIKit.ColGold, TextAnchor.MiddleLeft,
                new Vector2(0.055f, 0.935f), new Vector2(0.945f, 0.978f), Vector2.zero, Vector2.zero);

            for (int i = 0; i < 10; i++)
            {
                ClassDef c = GameDB.Classes[i];
                int col = i % 2;
                int row = i / 2;
                float xMin = 0.044f + col * 0.468f;
                float xMax = xMin + 0.444f;
                float yMax = 0.922f - row * 0.180f;
                float yMin = yMax - 0.164f;

                var btn = GameUIKit.MakeStyledButton("Class_" + c.name, leftGrid.transform, "", 14, UIButtonStyle.Secondary,
                    new Vector2(xMin, yMin), new Vector2(xMax, yMax), Vector2.zero, Vector2.zero, null);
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

            _btnTryAtk = GameUIKit.MakeStyledButton("TryAtk", animBar.transform, "Đánh", 13, UIButtonStyle.Secondary,
                new Vector2(0.02f, 0.14f), new Vector2(0.26f, 0.86f), Vector2.zero, Vector2.zero,
                null, GameUIKit.GetIcon("sword"));

            _btnTryCast = GameUIKit.MakeStyledButton("TryCast", animBar.transform, "Chiêu", 13, UIButtonStyle.Secondary,
                new Vector2(0.275f, 0.14f), new Vector2(0.515f, 0.86f), Vector2.zero, Vector2.zero,
                null, GameUIKit.GetIcon("exp"));

            _btnTryDodge = GameUIKit.MakeStyledButton("TryDodge", animBar.transform, "Né", 13, UIButtonStyle.Secondary,
                new Vector2(0.53f, 0.14f), new Vector2(0.75f, 0.86f), Vector2.zero, Vector2.zero,
                null, GameUIKit.GetIcon("dodge"));

            _btnResetRot = GameUIKit.MakeStyledButton("ResetRot", animBar.transform, "Xoay ↺", 12, UIButtonStyle.Secondary,
                new Vector2(0.765f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero, null);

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

            if (Application.isPlaying) WireClassSelectButtons();
            RefreshSelection();
        }

        public void BindPrebaked()
        {
            GameAudio.I.PlayMusic(GameMusic.MainMenu);
            var atmo = BiomeAtmosphereController.EnsureOnScene(transform);
            atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

            if (_previewStage != null)
            {
                ModularDungeonArchitect.AttachRuntimeStageAmbientVfx(_previewStage, Vector3.zero);
                ModularDungeonArchitect.AttachRuntimeLightFixtureVfx(_previewStage);
            }

            _previewClass = GameSession.I.Profile.selectedClass;
            _previewBuild = GameSession.I.Profile.selectedBuild;

            WireClassSelectButtons();
            RefreshSelection();
        }

        private void WireClassSelectButtons()
        {
            GameUIKit.RebindButton(_btnBackLobby, () => GameSession.GoToScene(GameSession.I.ReturnSceneAfterClassSelect));
            for (int i = 0; i < 10; i++)
            {
                int cid = i;
                GameUIKit.RebindButton(_classButtons[i], () =>
                {
                    _previewClass = cid;
                    _previewBuild = 0;
                    RefreshSelection();
                });
            }
            GameUIKit.RebindButton(_btnTryAtk, () => TriggerPreviewAnim("Attack"));
            GameUIKit.RebindButton(_btnTryCast, () => TriggerPreviewAnim("Cast"));
            GameUIKit.RebindButton(_btnTryDodge, () => TriggerPreviewAnim("Dodge"));
            GameUIKit.RebindButton(_btnResetRot, () => { if (_previewModel != null) _previewModel.transform.rotation = Quaternion.Euler(0f, 165f, 0f); });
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
            if (!Application.isPlaying) atmo.ConfigureForPrebake(DungeonBiome.AncientDungeon);
            else atmo.ApplyBiome(DungeonBiome.AncientDungeon, instant: true);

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

            bool reusePrebaked = _previewModel != null && _bakedClassId == _previewClass && _bakedBuildId == _previewBuild;
            if (!reusePrebaked)
            {
                if (_previewModel != null) GameUIKit.SafeDestroy(_previewModel);
                _previewModel = CharacterVisualFactory.BuildHeroVisual(cls, _previewStage, out _previewAnim, _previewBuild);
                _previewModel.transform.position = new Vector3(0f, 0.02f, 0f);
                // Heroic 3/4 front stance showing both right-hand weapon and left-hand shield/bow clearly!
                _previewModel.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
                _bakedClassId = _previewClass;
                _bakedBuildId = _previewBuild;
            }
            else if (_previewAnim == null && _previewModel != null)
            {
                _previewAnim = _previewModel.GetComponentInChildren<Animator>();
            }
            MainMenuSceneView.SetSafeLobbyBool(_previewAnim, false);

            Color buildCol = ClassSpecializationSystem.GetBuildAccentColor(_previewClass, _previewBuild, cls.color);

            for (int i = _detailContainer.childCount - 1; i >= 0; i--)
                GameUIKit.SafeDestroy(_detailContainer.GetChild(i).gameObject);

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
}
