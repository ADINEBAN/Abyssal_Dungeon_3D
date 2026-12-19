using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AbyssGame
{
    public enum UIPanelStyle
    {
        Standard,
        Ornate,
        Inventory,
        Character,
        SkillTree,
        Lobby,
        Notification,
        Dialog
    }

    public enum UIButtonStyle
    {
        Primary,
        Secondary,
        Danger,
        Disabled,
        Selected,
        Tab
    }

    /// <summary>
    /// Official Design System & UI Factory for ABYSSAL DUNGEON:
    /// Style: ANCIENT GOTHIC – ANTIQUE GOLD & DARK BROWN
    /// Provides 8 9-sliced Gothic Panel types, 6 Gothic Button types, Cinzel/Gothic Typography,
    /// Medieval Engraving & Rune Icons, and the 3-Column Ancient Reliquary Character/Skill/Inventory Modal.
    /// </summary>
    public static class GameUIKit
    {
        private static Font _titleFont;
        private static Font _bodyFont;
        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<int, Sprite> _classIcons = new Dictionary<int, Sprite>();

        // =====================================================================
        // OFFICIAL COLOR SYSTEM: ANCIENT MEDIEVAL RELIQUARY – SMOKED UMBER, FORGED IRON & TARNISHED BRONZE
        // =====================================================================
        public static readonly Color ColBgDark      = new Color(0.055f, 0.042f, 0.032f, 0.97f);  // #0E0B08 Charred Crypt Timber
        public static readonly Color ColPanel       = new Color(0.105f, 0.082f, 0.060f, 0.97f);  // #1B150F Aged Smoked-Umber Stone
        public static readonly Color ColCard        = new Color(0.145f, 0.112f, 0.082f, 0.97f);  // #251C15 Weathered Oak & Iron Plaque
        public static readonly Color ColGold        = new Color(0.76f, 0.60f, 0.31f, 1.00f);     // #C2994F Tarnished Antique Bronze-Gold
        public static readonly Color ColGoldBright  = new Color(0.92f, 0.80f, 0.51f, 1.00f);     // #EBCC82 Candlelit Relic Gold
        public static readonly Color ColBronze      = new Color(0.54f, 0.40f, 0.22f, 1.00f);     // #8A6638 Oxidized Cathedral Bronze
        public static readonly Color ColIron        = new Color(0.16f, 0.13f, 0.10f, 0.97f);     // #29211A Hammered Dark Iron
        public static readonly Color ColParchment   = new Color(0.91f, 0.85f, 0.74f, 1.00f);     // #E8D9BD Aged Vellum-Parchment Ink
        public static readonly Color ColAccent      = new Color(0.66f, 0.45f, 0.19f, 1.00f);     // #A87330 Burnished Dark Amber
        public static readonly Color ColGreen       = new Color(0.32f, 0.58f, 0.34f, 1.00f);     // #529457 Muted Herbal Wax Seal
        public static readonly Color ColDanger      = new Color(0.58f, 0.15f, 0.14f, 1.00f);     // #942624 Dried Crimson Wax
        public static readonly Color ColMuted       = new Color(0.64f, 0.58f, 0.50f, 1.00f);     // #A39480 Weathered Ash-Sepia

        // =====================================================================
        // TYPOGRAPHY SYSTEM (Authentic Medieval Serif Fonts with Full Vietnamese Diacritics)
        // =====================================================================
        public static Font TitleFont
        {
            get
            {
                if (_titleFont != null) return _titleFont;
                _titleFont = Resources.Load<Font>("UI/Fonts/GothicTitle")
                             ?? Resources.Load<Font>("UI/Fonts/AncientDisplay");
                if (_titleFont == null)
                {
                    try { _titleFont = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Georgia", "Times New Roman" }, 24); }
                    catch { /* ignore */ }
                }
                if (_titleFont == null) _titleFont = DefaultFont;
                return _titleFont;
            }
        }

        public static Font BodyFont
        {
            get
            {
                if (_bodyFont != null) return _bodyFont;
                // Prefer AncientDisplay (GNG Alegreya medieval serif with full Vietnamese glyphs) over modern Windows Segoe UI!
                _bodyFont = Resources.Load<Font>("UI/Fonts/AncientDisplay")
                            ?? Resources.Load<Font>("UI/Fonts/GothicTitle")
                            ?? Resources.Load<Font>("UI/Fonts/GothicBody");
                if (_bodyFont == null)
                {
                    try { _bodyFont = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Georgia", "Times New Roman" }, 16); }
                    catch { /* ignore */ }
                }
                if (_bodyFont == null) _bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_bodyFont == null) _bodyFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _bodyFont;
            }
        }

        public static Font DefaultFont => BodyFont;

        // =====================================================================
        // SPRITE & ICON LOADER (With Runtime 9-Slice Support)
        // =====================================================================
        public static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public static void RebindButton(Button btn, Action onClick)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                if (Application.isPlaying) GameAudio.I?.PlaySfx(GameSfx.Click, 0.6f);
                onClick?.Invoke();
            });
        }

        public static Sprite LoadSlicedSprite(string resourcePath, Vector4 border)
        {
            string key = resourcePath + ":" + border;
            if (_spriteCache.TryGetValue(key, out Sprite cached) && cached != null)
                return cached;

            // Prefer persistent Sprite asset imported in Resources (preserves 9-slice border & serializes cleanly in Edit Mode)
            Sprite direct = Resources.Load<Sprite>(resourcePath);
            if (direct != null)
            {
                _spriteCache[key] = direct;
                return direct;
            }

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                Sprite sp = Sprite.Create(
                    tex,
                    new Rect(0, 0, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    border);
                _spriteCache[key] = sp;
                return sp;
            }
            return null;
        }

        public static Sprite GetPanelSprite(UIPanelStyle style)
        {
            string name = "UI_Panel_" + style;
            return LoadSlicedSprite("UI/Panels/" + name, new Vector4(24, 24, 24, 24))
                   ?? LoadSlicedSprite("UI/panel_frame", new Vector4(24, 24, 24, 24));
        }

        public static Sprite GetButtonSprite(UIButtonStyle style)
        {
            string name = "Btn_" + style;
            return LoadSlicedSprite("UI/Buttons/" + name, new Vector4(16, 14, 16, 14));
        }

        public static Sprite GetDecorSprite(string name, Vector4 border = default)
        {
            return LoadSlicedSprite("UI/Decor/" + name, border);
        }

        public static Sprite GetIcon(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) return null;
            string clean = iconName.StartsWith("icon_") ? iconName : ("icon_" + iconName);
            return LoadSlicedSprite("UI/Icons/" + clean, Vector4.zero);
        }

        public static Sprite GetSkillIcon(SkillDef sk)
        {
            if (sk == null) return GetIcon("crossed_swords");
            return GetIcon("kind_" + sk.kind) ?? GetIcon("crossed_swords");
        }

        public static Sprite GetWeaponAttackIcon(int classId, bool heavy)
        {
            int cid = Mathf.Clamp(classId, 0, 9);
            string name = heavy ? $"wpn_heavy_{cid}" : $"wpn_{cid}";
            return GetIcon(name) ?? GetIcon("sword");
        }

        public static void GetWeaponSkillNames(int classId, out string basicName, out string heavyName)
        {
            switch (Mathf.Clamp(classId, 0, 9))
            {
                case 0: basicName = "Trảm Kiếm";  heavyName = "Phá Khiên"; break;
                case 1: basicName = "Chùy Kích";  heavyName = "Chấn Địa";  break;
                case 2: basicName = "Cuồng Trảm"; heavyName = "Bổ Rìu";    break;
                case 3: basicName = "Song Kích";  heavyName = "Đoạt Mệnh"; break;
                case 4: basicName = "Xạ Tiễn";    heavyName = "Xuyên Phá"; break;
                case 5: basicName = "Ma Đạn";     heavyName = "Nổ Nguyên Tố"; break;
                case 6: basicName = "Hắc Trảm";   heavyName = "Hồn Phá";   break;
                case 7: basicName = "Quyền Cước"; heavyName = "Long Chưởng"; break;
                case 8: basicName = "Phong Trảm"; heavyName = "Nộ Thảo";   break;
                case 9: basicName = "Thánh Chùy"; heavyName = "Thiên Phạt"; break;
                default: basicName = "Liên Kích"; heavyName = "Phá Giáp";  break;
            }
        }

        public static Sprite GetSlotIcon(ItemSlot slot)
        {
            switch (slot)
            {
                case ItemSlot.Weapon: return GetIcon("sword");
                case ItemSlot.Armor:  return GetIcon("armor");
                case ItemSlot.Helmet: return GetIcon("helm");
                case ItemSlot.Ring:   return GetIcon("ring");
                case ItemSlot.Amulet: return GetIcon("amulet");
                default:              return GetIcon("sword");
            }
        }

        public static Sprite GetClassIcon(int classId)
        {
            if (_classIcons.TryGetValue(classId, out Sprite sp) && sp != null) return sp;
            string[] names = { "knight", "guardian", "berserker", "assassin", "ranger", "mage", "warlock", "monk", "druid", "cleric" };
            int idx = Mathf.Clamp(classId, 0, names.Length - 1);
            sp = LoadSlicedSprite("UI/Classes/icon_" + names[idx], Vector4.zero);
            _classIcons[classId] = sp;
            return sp;
        }

        public static Sprite GetBackgroundSprite(string name)
        {
            return LoadSlicedSprite("UI/" + name, Vector4.zero);
        }

        // =====================================================================
        // CANVAS & EVENT SYSTEM
        // =====================================================================
        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        public static Canvas CreateCanvas(string name = "GameCanvas", int sortOrder = 10)
        {
            EnsureEventSystem();
            var go = new GameObject(name);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        // =====================================================================
        // PANEL SYSTEM (8 Ornate 9-Sliced Gothic Panel Styles)
        // =====================================================================
        private static UIPanelStyle InferPanelStyle(string name, Color borderColor)
        {
            if (string.IsNullOrEmpty(name)) return UIPanelStyle.Standard;
            string n = name.ToLowerInvariant();
            if (n.Contains("modal") || n.Contains("dialog") || n.Contains("popup") || n.Contains("tooltip") || n.Contains("summary"))
                return UIPanelStyle.Dialog;
            if (n.Contains("inv") || n.Contains("bag") || n.Contains("loot") || n.Contains("equip") || n.Contains("slot"))
                return UIPanelStyle.Inventory;
            if (n.Contains("skill") || n.Contains("tree") || n.Contains("rune"))
                return UIPanelStyle.SkillTree;
            if (n.Contains("char") || n.Contains("hero") || n.Contains("stat") || n.Contains("portrait") || n.Contains("detail"))
                return UIPanelStyle.Character;
            if (n.Contains("lobby") || n.Contains("room") || n.Contains("party"))
                return UIPanelStyle.Lobby;
            if (n.Contains("banner") || n.Contains("toast") || n.Contains("notice") || n.Contains("prompt") || n.Contains("director") || n.Contains("top") || n.Contains("boss"))
                return UIPanelStyle.Notification;
            if (borderColor.a > 0.4f && (borderColor.r > 0.7f || borderColor == ColGold))
                return UIPanelStyle.Ornate;
            return UIPanelStyle.Standard;
        }

        private static Color NormalizeGothicTint(Color legacyBg, bool hasSprite)
        {
            if (!hasSprite) return legacyBg;
            // If transparent/invisible container, preserve alpha
            if (legacyBg.a < 0.05f) return legacyBg;

            // Convert dark/navy legacy panel colors into warm antique-parchment multiplier so hammered bronze textures stay warm & weathered
            bool wasDarkPanel = (legacyBg.r < 0.30f && legacyBg.g < 0.30f && legacyBg.b < 0.48f);
            if (wasDarkPanel)
                return new Color(1.00f, 0.96f, 0.90f, Mathf.Max(0.95f, legacyBg.a));

            return new Color(
                Mathf.Lerp(0.86f, 1.00f, legacyBg.r),
                Mathf.Lerp(0.83f, 0.96f, legacyBg.g),
                Mathf.Lerp(0.78f, 0.91f, legacyBg.b),
                Mathf.Max(0.93f, legacyBg.a));
        }

        /// <summary>
        /// Adds plain non-raycast dark atmospheric shadow vignette strips on 3D Sanctuary/Menu canvases
        /// (explicitly WITHOUT 9-slice bronze panel frames!).
        /// </summary>
        public static void MakeSanctuaryAtmosphericVignette(Transform canvasRoot)
        {
            var topRt = MakeRect("GothicTopShadow", canvasRoot,
                new Vector2(0f, 0.88f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            var topVig = topRt.gameObject.AddComponent<Image>();
            topVig.color = new Color(0.03f, 0.02f, 0.015f, 0.45f);
            topVig.raycastTarget = false;
            topRt.SetAsFirstSibling();

            var botRt = MakeRect("GothicBottomShadow", canvasRoot,
                new Vector2(0f, 0f), new Vector2(1f, 0.12f), Vector2.zero, Vector2.zero);
            var botVig = botRt.gameObject.AddComponent<Image>();
            botVig.color = new Color(0.03f, 0.02f, 0.015f, 0.48f);
            botVig.raycastTarget = false;
            botRt.SetAsFirstSibling();
        }

        public static Image MakeStyledPanel(
            string name,
            Transform parent,
            UIPanelStyle style,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color? tintOverride = null,
            Color? borderOutlineColor = null)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            Sprite sp = GetPanelSprite(style);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = tintOverride ?? new Color(1f, 0.98f, 0.95f, 0.98f);
            }
            else
            {
                img.color = tintOverride ?? ColPanel;
            }

            // Subtle dark forged iron contour shadow (lets the hand-hammered 9-slice bronze bevel read organically instead of flat yellow vectors!)
            Color outCol = borderOutlineColor.HasValue
                ? Color.Lerp(new Color(0.06f, 0.04f, 0.02f, 0.82f), borderOutlineColor.Value, 0.28f)
                : new Color(0.05f, 0.035f, 0.02f, 0.85f);

            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = outCol;
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.80f);
            shadow.effectDistance = new Vector2(4.0f, -5.0f);

            // Ancient Gothic weathered stone relief & sculpted antique-bronze corner clasps
            AddAncientGothicPanelDecor(rt, style);

            return img;
        }

        private static void AddAncientGothicPanelDecor(RectTransform panelRt, UIPanelStyle style)
        {
            if (panelRt == null) return;

            // 1. Non-stretched tiled weathered cracked-slate & dark vellum surface strictly inside the 11px bronze rim
            Sprite surfaceSp = GetDecorSprite("Panel_Ancient_Surface");
            if (surfaceSp != null)
            {
                var surfRt = MakeRect("_GothicDecor_Relief", panelRt, Vector2.zero, Vector2.one, new Vector2(10f, 10f), new Vector2(-10f, -10f));
                var surfImg = surfRt.gameObject.AddComponent<Image>();
                surfImg.sprite = surfaceSp;
                surfImg.type = Image.Type.Tiled;
                surfImg.pixelsPerUnitMultiplier = 1.15f;
                surfImg.color = new Color(0.96f, 0.88f, 0.74f, 0.25f);
                surfImg.raycastTarget = false;
            }

            // 2. Sculpted antique-bronze Gothic corner clasps ONLY on large main container panels
            // (skipped on compact Character/Inventory/Notification/Standard cards so corner art never crowds titles!)
            bool addCornerBrackets = style == UIPanelStyle.Ornate
                                  || style == UIPanelStyle.Dialog
                                  || style == UIPanelStyle.SkillTree
                                  || style == UIPanelStyle.Lobby;
            Sprite cornerSp = addCornerBrackets ? GetDecorSprite("Corner_Gothic_Filigree") : null;
            if (cornerSp != null)
            {
                float cSize = (style == UIPanelStyle.Dialog) ? 24f : 18f;
                CreateCornerFiligree("_GothicDecor_CornerTL", panelRt, cornerSp, new Vector2(0f, 1f), new Vector2(1f, -1f - cSize), new Vector2(1f + cSize, -1f), new Vector3(1f, 1f, 1f));
                CreateCornerFiligree("_GothicDecor_CornerTR", panelRt, cornerSp, new Vector2(1f, 1f), new Vector2(-1f - cSize, -1f - cSize), new Vector2(-1f, -1f), new Vector3(-1f, 1f, 1f));
                CreateCornerFiligree("_GothicDecor_CornerBL", panelRt, cornerSp, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(1f + cSize, 1f + cSize), new Vector3(1f, -1f, 1f));
                CreateCornerFiligree("_GothicDecor_CornerBR", panelRt, cornerSp, new Vector2(1f, 0f), new Vector2(-1f - cSize, 1f), new Vector2(-1f, 1f + cSize), new Vector3(-1f, -1f, 1f));
            }
        }

        private static void CreateCornerFiligree(string name, Transform parent, Sprite sp, Vector2 anchor, Vector2 offMin, Vector2 offMax, Vector3 scale)
        {
            var rt = MakeRect(name, parent, anchor, anchor, offMin, offMax);
            rt.localScale = scale;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.color = new Color(1f, 0.96f, 0.86f, 0.92f);
            img.raycastTarget = false;
        }

        public static Image MakePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color bg, Color? borderColor = null)
        {
            // Keep tiny decorative rects or pure white icon holders simple if needed
            if (name == "Ic" || name == "Fill" || name.StartsWith("Heart") || bg.a <= 0.02f)
            {
                var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
                var img = rt.gameObject.AddComponent<Image>();
                img.color = bg;
                if (borderColor.HasValue)
                {
                    var outline = rt.gameObject.AddComponent<Outline>();
                    outline.effectColor = borderColor.Value;
                    outline.effectDistance = new Vector2(1.5f, -1.5f);
                }
                return img;
            }

            UIPanelStyle style = InferPanelStyle(name, borderColor ?? Color.clear);
            Color tint = NormalizeGothicTint(bg, true);
            return MakeStyledPanel(name, parent, style, anchorMin, anchorMax, offsetMin, offsetMax, tint, borderColor);
        }

        // =====================================================================
        // DECORATIVE DIVIDERS & ICONS
        // =====================================================================
        public static Image MakeGothicDivider(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            Sprite sp = GetDecorSprite("Divider_Gothic_Gold");
            if (sp != null)
            {
                img.sprite = sp;
                img.preserveAspect = false;
                img.color = Color.white;
            }
            else
            {
                img.color = ColGold;
            }
            img.raycastTarget = false;
            return img;
        }

        public static Image MakeIcon(string name, Transform parent, Sprite iconSprite, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color? tint = null)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = iconSprite;
            img.preserveAspect = true;
            img.color = tint ?? Color.white;
            img.raycastTarget = false;
            return img;
        }

        // =====================================================================
        // TYPOGRAPHY FACTORY
        // =====================================================================
        private static bool ShouldUseTitleFont(string name, int size, FontStyle style)
        {
            if (size >= 21) return true;
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("title") || n.Contains("header") || n.Contains("headline") || n.Contains("logo") || n.Contains("banner");
        }

        public static Text MakeText(string name, Transform parent, string content, int size, FontStyle style, Color color, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var t = rt.gameObject.AddComponent<Text>();
            bool isTitle = ShouldUseTitleFont(name, size, style);
            t.font = isTitle ? TitleFont : BodyFont;
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
            // Warm pure white into Aged Parchment for authentic Ancient Gothic readability
            if (color == Color.white && !isTitle)
                t.color = ColParchment;
            else
                t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;

            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.88f);
            sh.effectDistance = isTitle ? new Vector2(2.0f, -2.0f) : new Vector2(1.4f, -1.4f);

            if (isTitle)
            {
                var ol = rt.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.75f);
                ol.effectDistance = new Vector2(1f, -1f);
            }
            return t;
        }

        // =====================================================================
        // BUTTON SYSTEM (6 Ornate Gothic Button Styles + Hover/Press/Rune FX)
        // =====================================================================
        private static UIButtonStyle InferButtonStyle(string name, Color bg)
        {
            if (!string.IsNullOrEmpty(name))
            {
                string n = name.ToLowerInvariant();
                if (n.Contains("quit") || n.Contains("danger") || n.Contains("delete") || n.Contains("sell") || n.Contains("exit"))
                    return UIButtonStyle.Danger;
                if (n.Contains("tab") || n.Contains("filter"))
                    return UIButtonStyle.Tab;
                if (n.Contains("play") || n.Contains("start") || n.Contains("confirm") || n.Contains("create") || n.Contains("upgrade") || n.Contains("equip"))
                    return UIButtonStyle.Primary;
            }
            if (bg.r > 0.55f && bg.g < 0.28f && bg.b < 0.28f)
                return UIButtonStyle.Danger;
            if ((bg.g > 0.50f && bg.r < 0.45f) || (bg.r > 0.65f && bg.g > 0.45f && bg.b < 0.35f))
                return UIButtonStyle.Primary;
            return UIButtonStyle.Secondary;
        }

        public static Button MakeStyledButton(
            string name,
            Transform parent,
            string label,
            int fontSize,
            UIButtonStyle style,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Action onClick,
            Sprite leftIcon = null)
        {
            var rt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            Sprite sp = GetButtonSprite(style);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = style == UIButtonStyle.Primary ? ColAccent : (style == UIButtonStyle.Danger ? ColDanger : ColCard);
            }

            var outline = rt.gameObject.AddComponent<Outline>();
            Color outCol = style == UIButtonStyle.Selected
                ? new Color(ColGoldBright.r, ColGoldBright.g, ColGoldBright.b, 0.62f)
                : (style == UIButtonStyle.Primary
                    ? new Color(ColGold.r, ColGold.g, ColGold.b, 0.42f)
                    : (style == UIButtonStyle.Danger
                        ? new Color(0.68f, 0.24f, 0.20f, 0.62f)
                        : new Color(0.06f, 0.04f, 0.02f, 0.80f)));
            outline.effectColor = outCol;
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            float textLeft = 10f;
            if (leftIcon != null)
            {
                var ic = MakeIcon("BtnIcon", rt, leftIcon, new Vector2(0f, 0.18f), new Vector2(0f, 0.82f), new Vector2(12f, 0f), new Vector2(40f, 0f));
                ic.raycastTarget = false;
                textLeft = 44f;
            }

            Color txtCol = style == UIButtonStyle.Primary || style == UIButtonStyle.Selected
                ? ColGoldBright
                : (style == UIButtonStyle.Disabled ? ColMuted : ColParchment);

            Text lbl = null;
            if (!string.IsNullOrEmpty(label))
            {
                lbl = MakeText("Label", rt, label, fontSize, FontStyle.Bold, txtCol, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(textLeft, 4f), new Vector2(-10f, -4f));
                lbl.raycastTarget = false;
            }

            var fx = rt.gameObject.AddComponent<UIButtonGothicFX>();
            fx.targetImage = img;
            fx.borderOutline = outline;
            fx.labelRect = lbl != null ? lbl.rectTransform : null;
            fx.style = style;
            fx.baseColor = Color.white;
            fx.baseOutlineColor = outCol;
            fx.CacheLabelOffsets();
            fx.ApplyVisualState();

            btn.onClick.AddListener(() =>
            {
                GameAudio.I?.PlaySfx(GameSfx.Click, 0.6f);
                onClick?.Invoke();
            });
            return btn;
        }

        public static void SetButtonStyle(Button btn, UIButtonStyle style, Color? customTint = null)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                Sprite sp = GetButtonSprite(style);
                if (sp != null)
                {
                    img.sprite = sp;
                    img.type = Image.Type.Sliced;
                }
                img.color = customTint ?? Color.white;
            }
            var fx = btn.GetComponent<UIButtonGothicFX>();
            if (fx != null)
            {
                fx.style = style;
                fx.baseColor = customTint ?? Color.white;
                fx.baseOutlineColor = (style == UIButtonStyle.Primary || style == UIButtonStyle.Selected)
                    ? ColGoldBright
                    : (style == UIButtonStyle.Danger ? new Color(0.92f, 0.42f, 0.32f, 0.8f) : ColBronze);
                fx.ApplyVisualState();
            }
        }

        public static Button MakeButton(string name, Transform parent, string label, int fontSize, Color bg, Color fg,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Action onClick)
        {
            UIButtonStyle style = InferButtonStyle(name, bg);
            var btn = MakeStyledButton(name, parent, label, fontSize, style, anchorMin, anchorMax, offsetMin, offsetMax, onClick);
            var lbl = btn.transform.Find("Label")?.GetComponent<Text>();
            if (lbl != null && fg != Color.white)
                lbl.color = fg;
            return btn;
        }

        // =====================================================================
        // PROGRESS BARS (Beveled Gothic Iron Frame + Engraved Metallic Fill)
        // =====================================================================
        public static (Image bg, RectTransform fill, Text label) MakeBar(string name, Transform parent, Color fillColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, int fontSize = 13)
        {
            var bgRt = MakeRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var bg = bgRt.gameObject.AddComponent<Image>();
            Sprite frameSp = GetDecorSprite("Bar_Frame_Gothic", new Vector4(12, 8, 12, 8));
            if (frameSp != null)
            {
                bg.sprite = frameSp;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            else
            {
                bg.color = new Color(0.08f, 0.055f, 0.04f, 0.95f);
            }

            var fillRt = MakeRect("Fill", bg.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, 3f), new Vector2(-4f, -3f));
            var fillImg = fillRt.gameObject.AddComponent<Image>();
            Sprite fillSp = GetDecorSprite("Bar_Fill_Gothic");
            if (fillSp != null)
            {
                fillImg.sprite = fillSp;
                fillImg.type = Image.Type.Simple;
            }
            fillImg.color = fillColor;

            var lbl = MakeText("Text", bg.transform, "", fontSize, FontStyle.Bold, ColParchment, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return (bg, fillRt, lbl);
        }

        public static void SetBarRatio(RectTransform fill, float ratio)
        {
            if (fill == null) return;
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        }

        // =====================================================================
        // REDESIGNED ANCIENT GOTHIC CHARACTER, SKILL TREE & INVENTORY MODAL
        // (Covers Screens C: Stats & Build, D: Inventory & Equipment, E: Skill Tree)
        // =====================================================================
        public static GameObject BuildCharacterSheetModal(Transform canvasRoot, Func<ActorUnit> getHero, Action onChanged)
        {
            var modal = MakeStyledPanel(
                "CharacterSheetModal", canvasRoot, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-880f, -470f), new Vector2(880f, 470f));

            // Ornate Top Header
            MakeIcon("CrestLeft", modal.transform, GetIcon("crown"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -60f), new Vector2(66f, -20f));

            MakeText("Title", modal.transform,
                "DI VẬT THỢ SĂN — HỒ SƠ CHỈ SỐ, CÂY CỔ NGỮ & HÀNH TRANG",
                24, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.76f, 1f), new Vector2(76f, -64f), new Vector2(0f, -14f));

            MakeGothicDivider("HeaderDiv", modal.transform,
                new Vector2(0.02f, 1f), new Vector2(0.98f, 1f), new Vector2(0f, -72f), new Vector2(0f, -54f));

            MakeStyledButton("CloseBtn", modal.transform, "ĐÓNG [ESC / I]", 15, UIButtonStyle.Danger,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-196f, -60f), new Vector2(-24f, -16f),
                null);

            MakeRect("Body", modal.transform, Vector2.zero, Vector2.one, new Vector2(20f, 18f), new Vector2(-20f, -76f));

            BindCharacterSheetModal(modal.gameObject, getHero, onChanged);
            modal.gameObject.SetActive(false);
            return modal.gameObject;
        }

        public static GameObject BindCharacterSheetModal(GameObject modalGo, Func<ActorUnit> getHero, Action onChanged)
        {
            if (modalGo == null) return null;
            var closeBtn = modalGo.transform.Find("CloseBtn")?.GetComponent<Button>();
            RebindButton(closeBtn, () =>
            {
                modalGo.SetActive(false);
                onChanged?.Invoke();
            });
            var bodyRoot = modalGo.transform.Find("Body") as RectTransform;
            if (bodyRoot == null) return modalGo;

            int activeBagFilter = -1; // -1 = All, 0 = Weapon, 1 = Armor/Helm, 2 = Ring/Amulet
            EquipItem inspectedItem = null;
            bool inspectedFromEquipped = false;

            Action rebuild = null;
            rebuild = () =>
            {
                for (int i = bodyRoot.childCount - 1; i >= 0; i--)
                    SafeDestroy(bodyRoot.GetChild(i).gameObject);

                var p = GameSession.SafeProfile;
                ClassDef cls = GameDB.GetClass(p.selectedClass);
                ActorUnit hero = getHero?.Invoke();
                Color buildAccent = ClassSpecializationSystem.GetBuildAccentColor(p.selectedClass, p.selectedBuild, cls.color);
                var arch = ClassSpecializationSystem.GetClassArchetype(p.selectedClass);
                string archTag = ClassSpecializationSystem.GetArchetypeShortTag(arch);

                // =================================================================
                // COLUMN 1 (LEFT): UI_Panel_Character — CHARACTER STATS & BUILD
                // =================================================================
                var colChar = MakeStyledPanel("UI_Panel_Character", bodyRoot, UIPanelStyle.Character,
                    new Vector2(0.00f, 0f), new Vector2(0.32f, 1f), Vector2.zero, Vector2.zero);

                // Hero Portrait & Identity Plaque
                var idCard = MakeStyledPanel("HeroIdentity", colChar.transform, UIPanelStyle.Ornate,
                    new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.97f), Vector2.zero, Vector2.zero);

                Sprite clsPortrait = GetClassIcon(p.selectedClass);
                if (clsPortrait != null)
                {
                    MakeIcon("Portrait", idCard.transform, clsPortrait,
                        new Vector2(0.03f, 0.10f), new Vector2(0.27f, 0.90f), Vector2.zero, Vector2.zero);
                }

                MakeText("HeroTitle", idCard.transform,
                    $"{p.heroName} — {cls.name.ToUpper()} (Lv.{p.level})",
                    16, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0.30f, 0.52f), new Vector2(0.95f, 0.86f), Vector2.zero, Vector2.zero);

                MakeText("HeroSub", idCard.transform,
                    $"Vai trò: {cls.roleText}  •  Giáp: {archTag} (+15%)\nEXP: {p.exp:0}/{GameDB.ExpToNext(p.level):0}  •  Vàng: <color=#F8DC85>{p.gold} G</color>  •  Bình máu: {p.potions}",
                    12, FontStyle.Normal, ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.30f, 0.12f), new Vector2(0.95f, 0.54f), Vector2.zero, Vector2.zero);

                // Detailed Combat Attributes Box
                var attrBox = MakeStyledPanel("AttrTable", colChar.transform, UIPanelStyle.Standard,
                    new Vector2(0.04f, 0.44f), new Vector2(0.96f, 0.78f), Vector2.zero, Vector2.zero);

                MakeText("AttrHeader", attrBox.transform, "CHỈ SỐ CHIẾN ĐẤU & CỘNG THÊM TRANG BỊ", 13, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft,
                    new Vector2(0.05f, 0.80f), new Vector2(0.95f, 0.93f), Vector2.zero, Vector2.zero);

                float eqHp = 0f, eqAtk = 0f, eqDef = 0f, eqCrit = 0f;
                foreach (var eq in p.equipped)
                {
                    if (eq == null) continue;
                    eqHp += eq.hp;
                    eqAtk += eq.atk;
                    eqDef += eq.def;
                    eqCrit += eq.crit;
                }

                float curMaxHp = hero != null ? hero.MaxHp : (cls.hp + (p.level - 1) * 45f + p.bonusHpPts * 35f + eqHp);
                float curMana  = hero != null ? hero.MaxMana : (cls.mana + (p.level - 1) * 10f);
                float curAtk   = hero != null ? hero.Atk : (cls.atk + (p.level - 1) * 6f + p.bonusAtkPts * 5f + eqAtk);
                float curDef   = hero != null ? hero.Def : (cls.def + (p.level - 1) * 3f + p.bonusDefPts * 3.5f + eqDef);
                float curCrit  = hero != null ? hero.CritChance * 100f : ((cls.crit + p.bonusHastePts * 0.015f + eqCrit) * 100f);
                float curAspd  = hero != null ? hero.AtkSpeed : cls.atkSpeed;
                float curMove  = hero != null ? hero.MoveSpeed : cls.moveSpeed;
                float curLife  = hero != null ? hero.Lifesteal * 100f : 0f;
                float curCdr   = hero != null ? hero.CooldownReduction * 100f : 0f;

                string leftStats =
                    $"• Sinh lực (HP): <color=#F8DC85>{curMaxHp:0}</color> <size=11>(+{eqHp:0} đồ)</size>\n" +
                    $"• Năng lượng (MP): <color=#7EC8FF>{curMana:0}</color>\n" +
                    $"• Tấn công (ATK): <color=#F8DC85>{curAtk:0}</color> <size=11>(+{eqAtk:0} đồ)</size>\n" +
                    $"• Phòng thủ (DEF): <color=#F8DC85>{curDef:0}</color> <size=11>(+{eqDef:0} đồ)</size>\n" +
                    $"• Tỷ lệ Chí mạng: <color=#F8DC85>{curCrit:0.0}%</color>";

                string rightStats =
                    $"• Tốc độ đánh: <color=#F8DC85>{curAspd:0.00}x</color>\n" +
                    $"• Tốc độ chạy: <color=#F8DC85>{curMove:0.1f}</color>\n" +
                    $"• Hút máu: <color=#8EE89E>{curLife:0.#}%</color>\n" +
                    $"• Giảm hồi chiêu: <color=#7EC8FF>{curCdr:0.#}%</color>\n" +
                    $"• Nội tại: <color=#D9B057>{cls.passive}</color>";

                MakeText("AttrLeft", attrBox.transform, leftStats, 13, FontStyle.Normal, ColParchment, TextAnchor.UpperLeft,
                    new Vector2(0.04f, 0.06f), new Vector2(0.51f, 0.81f), Vector2.zero, Vector2.zero);
                MakeText("AttrRight", attrBox.transform, rightStats, 13, FontStyle.Normal, ColParchment, TextAnchor.UpperLeft,
                    new Vector2(0.52f, 0.06f), new Vector2(0.97f, 0.81f), Vector2.zero, Vector2.zero);

                // Stat Upgrade Allocation
                MakeText("StatUpHeader", colChar.transform,
                    $"NÂNG CẤP CHỈ SỐ GỐC — ĐIỂM TIỀM NĂNG: <color=#F8DC85>{p.statPoints}</color>",
                    14, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft,
                    new Vector2(0.04f, 0.37f), new Vector2(0.96f, 0.43f), Vector2.zero, Vector2.zero);

                string[] stNames = { $"+35 HP ({p.bonusHpPts})", $"+5 ATK ({p.bonusAtkPts})", $"+3.5 DEF ({p.bonusDefPts})", $"+1.5% Crit ({p.bonusHastePts})" };
                UIButtonStyle stBtnStyle = p.statPoints > 0 ? UIButtonStyle.Primary : UIButtonStyle.Disabled;
                for (int s = 0; s < 4; s++)
                {
                    int idx = s;
                    float x0 = 0.04f + s * 0.232f;
                    var b = MakeStyledButton("AddStat" + s, colChar.transform, stNames[s], 12, stBtnStyle,
                        new Vector2(x0, 0.29f), new Vector2(x0 + 0.22f, 0.365f), Vector2.zero, Vector2.zero, () =>
                        {
                            GameSession.I.SpendStatPoint(idx);
                            hero?.RecalculateStats(false);
                            onChanged?.Invoke();
                            rebuild();
                        });
                    b.interactable = p.statPoints > 0;
                }

                // Build Specialization Selector (3 Builds)
                MakeText("BuildTitle", colChar.transform,
                    "CHUYÊN MÔN HÓA HƯỚNG BUILD (THAY ĐỔI GIÁP & KỸ NĂNG):",
                    14, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft,
                    new Vector2(0.04f, 0.21f), new Vector2(0.96f, 0.27f), Vector2.zero, Vector2.zero);

                for (int b = 0; b < 3; b++)
                {
                    int bi = b;
                    bool isSel = (p.selectedBuild == b);
                    float x0 = 0.04f + b * 0.31f;
                    MakeStyledButton("BuildTab" + b, colChar.transform, cls.builds[b], 12,
                        isSel ? UIButtonStyle.Selected : UIButtonStyle.Tab,
                        new Vector2(x0, 0.13f), new Vector2(x0 + 0.295f, 0.205f), Vector2.zero, Vector2.zero, () =>
                        {
                            p.selectedBuild = bi;
                            GameSession.I.SelectLocalClass(p.selectedClass, bi);
                            hero?.RecalculateStats(false);
                            onChanged?.Invoke();
                            rebuild();
                        });
                }

                var buildDescBox = MakeStyledPanel("BuildDescBox", colChar.transform, UIPanelStyle.Notification,
                    new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.115f), Vector2.zero, Vector2.zero);
                MakeText("BuildDescTxt", buildDescBox.transform,
                    $"• {cls.builds[p.selectedBuild]}: {cls.buildDesc[p.selectedBuild]}",
                    12, FontStyle.Italic, buildAccent, TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

                // =================================================================
                // COLUMN 2 (CENTER): UI_Panel_SkillTree — ANCIENT RUNE SKILL TREE
                // =================================================================
                var colSkill = MakeStyledPanel("UI_Panel_SkillTree", bodyRoot, UIPanelStyle.SkillTree,
                    new Vector2(0.335f, 0f), new Vector2(0.655f, 1f), Vector2.zero, Vector2.zero);

                // Background Ancient Rune Compass Rose
                Sprite crestSp = GetDecorSprite("Pedestal_Crest_Gold");
                if (crestSp != null)
                {
                    var watermark = MakeIcon("RuneWatermark", colSkill.transform, crestSp,
                        new Vector2(0.18f, 0.22f), new Vector2(0.82f, 0.78f), Vector2.zero, Vector2.zero,
                        new Color(1f, 0.88f, 0.55f, 0.11f));
                    watermark.raycastTarget = false;
                }

                MakeIcon("SkillIconHdr", colSkill.transform, GetIcon("skill_tree"),
                    new Vector2(0.04f, 0.92f), new Vector2(0.11f, 0.975f), Vector2.zero, Vector2.zero);

                MakeText("SkillTreeHdr", colSkill.transform,
                    $"CÂY KỸ NĂNG CỔ NGỮ — ĐIỂM KỸ NĂNG: <color=#F8DC85>{p.skillPoints} SP</color>",
                    15, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0.12f, 0.915f), new Vector2(0.96f, 0.98f), Vector2.zero, Vector2.zero);

                // Top Mastery Core Node (Passive + Build Relic)
                var coreNode = MakeStyledPanel("CorePassiveNode", colSkill.transform, UIPanelStyle.Ornate,
                    new Vector2(0.05f, 0.79f), new Vector2(0.95f, 0.90f), Vector2.zero, Vector2.zero);
                MakeIcon("CoreIc", coreNode.transform, GetIcon("crown"),
                    new Vector2(0.02f, 0.14f), new Vector2(0.14f, 0.86f), Vector2.zero, Vector2.zero);
                MakeText("CoreTxt", coreNode.transform,
                    $"<color=#F8DC85>[CỔ NGỮ CỘI NGUỒN] {cls.builds[p.selectedBuild]}</color>\n{cls.passive}",
                    13, FontStyle.Bold, ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.16f, 0.08f), new Vector2(0.97f, 0.92f), Vector2.zero, Vector2.zero);

                // Vertical Golden Rune Conduit Line connecting nodes
                var conduit = MakeRect("RuneConduit", colSkill.transform,
                    new Vector2(0.105f, 0.08f), new Vector2(0.112f, 0.79f), Vector2.zero, Vector2.zero);
                conduit.gameObject.AddComponent<Image>().color = new Color(ColGold.r, ColGold.g, ColGold.b, 0.45f);

                // 4 Skill Tree Nodes (Active Q, W, E + Ultimate R)
                string[] hotkeys = { "Q", "W", "E", "R • ULTIMATE" };
                for (int k = 0; k < 4; k++)
                {
                    int ki = k;
                    SkillDef sk = cls.skills[k];
                    int rank = (p.skillRanks != null && k < p.skillRanks.Length) ? p.skillRanks[k] : 1;
                    bool isUlt = sk.ultimate || k == 3;
                    float top = 0.76f - k * 0.185f;
                    float bot = top - 0.168f;

                    var node = MakeStyledPanel("SkillNode_" + k, colSkill.transform,
                        isUlt ? UIPanelStyle.Ornate : UIPanelStyle.Standard,
                        new Vector2(0.04f, bot), new Vector2(0.96f, top), Vector2.zero, Vector2.zero);

                    // Skill Icon Medallion Frame
                    var slotFrame = MakeStyledPanel("IconSlot", node.transform, UIPanelStyle.Inventory,
                        new Vector2(0.02f, 0.12f), new Vector2(0.16f, 0.88f), Vector2.zero, Vector2.zero);
                    MakeIcon("SkIc", slotFrame.transform, GetSkillIcon(sk),
                        new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero);

                    string typeTag = isUlt ? "<color=#F8DC85>[TUYỆT KỸ TỐI THƯỢNG]</color>" : "<color=#BDA685>[KỸ NĂNG CHỦ ĐỘNG]</color>";
                    float scaleMult = 1f + 0.15f * (rank - 1);
                    MakeText("SkTitle", node.transform,
                        $"[{hotkeys[k]}] {sk.name}  {typeTag}  •  <color=#F8DC85>Cấp {rank}/5</color>",
                        13, FontStyle.Bold, sk.color, TextAnchor.MiddleLeft,
                        new Vector2(0.18f, 0.56f), new Vector2(0.75f, 0.87f), Vector2.zero, Vector2.zero);

                    MakeText("SkDesc", node.transform,
                        $"{sk.desc}\n<size=11><color=#BDA685>Hồi chiêu: {sk.cooldown:0.#}s  |  Mana: {sk.mana:0}  |  Uy lực: {(sk.power * scaleMult * 100f):0}% ATK</color></size>",
                        12, FontStyle.Normal, ColParchment, TextAnchor.MiddleLeft,
                        new Vector2(0.18f, 0.22f), new Vector2(0.75f, 0.58f), Vector2.zero, Vector2.zero);

                    // Rank Progress Bar (1..5 runes)
                    var progBar = MakeBar("RankBar", node.transform, isUlt ? ColGold : ColAccent,
                        new Vector2(0.18f, 0.07f), new Vector2(0.73f, 0.19f), Vector2.zero, Vector2.zero, 10);
                    SetBarRatio(progBar.fill, rank / 5f);

                    bool canUp = p.skillPoints > 0 && rank < 5;
                    UIButtonStyle upStyle = rank >= 5 ? UIButtonStyle.Selected : (canUp ? UIButtonStyle.Primary : UIButtonStyle.Disabled);
                    string upLbl = rank >= 5 ? "ĐÃ TỐI ĐA" : "NÂNG CẤP\n(+15%)";
                    var upBtn = MakeStyledButton("UpgradeSk" + k, node.transform, upLbl, 12, upStyle,
                        new Vector2(0.76f, 0.14f), new Vector2(0.97f, 0.86f), Vector2.zero, Vector2.zero, () =>
                        {
                            if (GameSession.I.SpendSkillPoint(ki))
                            {
                                GameAudio.I?.PlaySfx(GameSfx.LevelUp, 0.8f);
                                onChanged?.Invoke();
                                rebuild();
                            }
                        });
                    upBtn.interactable = canUp;
                }

                // =================================================================
                // COLUMN 3 (RIGHT): UI_Panel_Inventory — EQUIPMENT, GRID & TOOLTIP
                // =================================================================
                var colInv = MakeStyledPanel("UI_Panel_Inventory", bodyRoot, UIPanelStyle.Inventory,
                    new Vector2(0.67f, 0f), new Vector2(1.00f, 1f), Vector2.zero, Vector2.zero);

                MakeIcon("InvHdrIc", colInv.transform, GetIcon("bag"),
                    new Vector2(0.03f, 0.925f), new Vector2(0.10f, 0.98f), Vector2.zero, Vector2.zero);

                MakeText("InvHdrTxt", colInv.transform,
                    "TRANG BỊ ĐANG MẶC & TÚI ĐỒ CỔ NGỮ",
                    15, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0.11f, 0.92f), new Vector2(0.96f, 0.98f), Vector2.zero, Vector2.zero);

                // 5 Equipment Slots (Horizontal Relic Row at Top of Inventory)
                for (int s = 0; s < 5; s++)
                {
                    EquipItem eq = GameSession.I.GetEquipped((ItemSlot)s);
                    float x0 = 0.03f + s * 0.19f;
                    float x1 = x0 + 0.18f;

                    Color rimCol = eq != null ? GameDB.RarityColors[(int)eq.rarity] : ColBronze;
                    var eqCard = MakeStyledPanel("EqSlot_" + s, colInv.transform, UIPanelStyle.Ornate,
                        new Vector2(x0, 0.74f), new Vector2(x1, 0.91f), Vector2.zero, Vector2.zero, null, rimCol);

                    MakeIcon("SlotIc", eqCard.transform, GetSlotIcon((ItemSlot)s),
                        new Vector2(0.22f, 0.42f), new Vector2(0.78f, 0.88f), Vector2.zero, Vector2.zero,
                        eq != null ? Color.white : new Color(1f, 1f, 1f, 0.38f));

                    string eqLabel = eq != null
                        ? $"<color=#{ColorUtility.ToHtmlStringRGB(rimCol)}>{GameDB.SlotNames[s]}</color>\n<size=10>{eq.Summary()}</size>"
                        : $"<color=#BDA685>{GameDB.SlotNames[s]}</color>\n<size=10>(Trống)</size>";

                    MakeText("SlotTxt", eqCard.transform, eqLabel, 11, FontStyle.Bold, ColParchment, TextAnchor.LowerCenter,
                        new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.46f), Vector2.zero, Vector2.zero);

                    var inspectBtn = eqCard.gameObject.AddComponent<Button>();
                    inspectBtn.targetGraphic = eqCard;
                    inspectBtn.onClick.AddListener(() =>
                    {
                        if (eq != null)
                        {
                            inspectedItem = eq;
                            inspectedFromEquipped = true;
                            rebuild();
                        }
                    });
                }

                // Category Filter Tabs
                string[] tabNames = { "Tất Cả", "Vũ Khí", "Giáp & Mũ", "Trang Sức" };
                int[] tabVals = { -1, 0, 1, 2 };
                for (int t = 0; t < 4; t++)
                {
                    int tv = tabVals[t];
                    bool activeTab = (activeBagFilter == tv);
                    float tx0 = 0.03f + t * 0.238f;
                    MakeStyledButton("BagTab_" + t, colInv.transform, tabNames[t], 12,
                        activeTab ? UIButtonStyle.Selected : UIButtonStyle.Tab,
                        new Vector2(tx0, 0.675f), new Vector2(tx0 + 0.228f, 0.73f), Vector2.zero, Vector2.zero, () =>
                        {
                            activeBagFilter = tv;
                            rebuild();
                        });
                }

                // Filtered Bag Items List
                List<EquipItem> filtered = new List<EquipItem>();
                foreach (var it in p.bag)
                {
                    if (it == null) continue;
                    if (activeBagFilter == 0 && it.slot != ItemSlot.Weapon) continue;
                    if (activeBagFilter == 1 && it.slot != ItemSlot.Armor && it.slot != ItemSlot.Helmet) continue;
                    if (activeBagFilter == 2 && it.slot != ItemSlot.Ring && it.slot != ItemSlot.Amulet) continue;
                    filtered.Add(it);
                }

                var gridBox = MakeStyledPanel("BagGridBox", colInv.transform, UIPanelStyle.Standard,
                    new Vector2(0.03f, 0.26f), new Vector2(0.97f, 0.665f), Vector2.zero, Vector2.zero);

                if (filtered.Count == 0)
                {
                    MakeText("EmptyBag", gridBox.transform,
                        "Chưa có vật phẩm thuộc nhóm này trong túi đồ.\nHãy tiêu diệt quái vật hoặc rèn đồ tại Thị Trấn!",
                        13, FontStyle.Italic, ColMuted, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, new Vector2(16f, 16f), new Vector2(-16f, -16f));
                }
                else
                {
                    int maxRows = Mathf.Min(5, filtered.Count);
                    for (int i = 0; i < maxRows; i++)
                    {
                        EquipItem item = filtered[i];
                        if (inspectedItem == null && i == 0)
                        {
                            inspectedItem = item;
                            inspectedFromEquipped = false;
                        }

                        float rTop = 0.97f - i * 0.19f;
                        float rBot = rTop - 0.175f;
                        Color rCol = GameDB.RarityColors[(int)item.rarity];
                        bool isInspected = (inspectedItem == item);

                        var row = MakeStyledPanel("BagItem_" + i, gridBox.transform,
                            isInspected ? UIPanelStyle.Ornate : UIPanelStyle.Standard,
                            new Vector2(0.02f, rBot), new Vector2(0.98f, rTop), Vector2.zero, Vector2.zero, null, rCol);

                        MakeIcon("ItIc", row.transform, GetSlotIcon(item.slot),
                            new Vector2(0.015f, 0.12f), new Vector2(0.11f, 0.88f), Vector2.zero, Vector2.zero);

                        MakeText("ItTxt", row.transform,
                            $"[{GameDB.RarityNames[(int)item.rarity]}] {item.name} <size=11>({GameDB.SlotNames[(int)item.slot]})</size>\n<size=11><color=#EDE0BA>{item.Summary()}</color></size>",
                            12, FontStyle.Bold, rCol, TextAnchor.MiddleLeft,
                            new Vector2(0.125f, 0.06f), new Vector2(0.62f, 0.94f), Vector2.zero, Vector2.zero);

                        MakeStyledButton("Inspect_" + i, row.transform, "Chi Tiết", 11, UIButtonStyle.Secondary,
                            new Vector2(0.63f, 0.14f), new Vector2(0.76f, 0.86f), Vector2.zero, Vector2.zero, () =>
                            {
                                inspectedItem = item;
                                inspectedFromEquipped = false;
                                rebuild();
                            });

                        MakeStyledButton("Equip_" + i, row.transform, "Mặc", 11, UIButtonStyle.Primary,
                            new Vector2(0.77f, 0.14f), new Vector2(0.88f, 0.86f), Vector2.zero, Vector2.zero, () =>
                            {
                                GameSession.I.Equip(item);
                                inspectedItem = item;
                                inspectedFromEquipped = true;
                                hero?.RecalculateStats(false);
                                onChanged?.Invoke();
                                rebuild();
                            });

                        int sellGold = Mathf.Max(5, item.value > 0 ? item.value : 12 * ((int)item.rarity + 1));
                        MakeStyledButton("Sell_" + i, row.transform, $"Bán\n+{sellGold}G", 10, UIButtonStyle.Danger,
                            new Vector2(0.89f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero, () =>
                            {
                                if (inspectedItem == item) inspectedItem = null;
                                GameSession.I.SellBagItem(item);
                                onChanged?.Invoke();
                                rebuild();
                            });
                    }
                }

                // Bottom Item Tooltip & Comparison Panel (UI_Panel_Dialog)
                var tooltipBox = MakeStyledPanel("ItemTooltipPanel", colInv.transform, UIPanelStyle.Dialog,
                    new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.245f), Vector2.zero, Vector2.zero);

                if (inspectedItem == null && p.equipped != null && p.equipped.Count > 0)
                {
                    inspectedItem = p.equipped[0];
                    inspectedFromEquipped = true;
                }

                if (inspectedItem == null)
                {
                    MakeText("NoTooltip", tooltipBox.transform,
                        "CHỌN MỘT TRANG BỊ ĐỂ XEM CHI TIẾT & SO SÁNH CHỈ SỐ",
                        13, FontStyle.Italic, ColMuted, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                }
                else
                {
                    Color rc = GameDB.RarityColors[(int)inspectedItem.rarity];
                    EquipItem curEq = GameSession.I.GetEquipped(inspectedItem.slot);

                    MakeIcon("TtIc", tooltipBox.transform, GetSlotIcon(inspectedItem.slot),
                        new Vector2(0.02f, 0.18f), new Vector2(0.15f, 0.82f), Vector2.zero, Vector2.zero);

                    string cmpLine = "";
                    if (!inspectedFromEquipped && curEq != null && curEq != inspectedItem)
                    {
                        float dAtk = inspectedItem.atk - curEq.atk;
                        float dHp  = inspectedItem.hp - curEq.hp;
                        float dDef = inspectedItem.def - curEq.def;
                        string cAtk = dAtk >= 0 ? $"<color=#68E878>+{dAtk:0} ATK</color>" : $"<color=#F06868>{dAtk:0} ATK</color>";
                        string cHp  = dHp >= 0  ? $"<color=#68E878>+{dHp:0} HP</color>"  : $"<color=#F06868>{dHp:0} HP</color>";
                        string cDef = dDef >= 0 ? $"<color=#68E878>+{dDef:0} DEF</color>" : $"<color=#F06868>{dDef:0} DEF</color>";
                        cmpLine = $"\nSo với đồ đang mặc ({curEq.name}): {cAtk}  |  {cHp}  |  {cDef}";
                    }
                    else if (inspectedFromEquipped)
                    {
                        cmpLine = "\n<color=#F8DC85>• Trang bị này đang được mặc trên người.</color>";
                    }

                    MakeText("TtBody", tooltipBox.transform,
                        $"[{GameDB.RarityNames[(int)inspectedItem.rarity].ToUpper()}] {inspectedItem.name} — Vị trí: {GameDB.SlotNames[(int)inspectedItem.slot]}\n" +
                        $"<size=12><color=#EDE0BA>Chỉ số: {inspectedItem.Summary()}</color>{cmpLine}</size>",
                        13, FontStyle.Bold, rc, TextAnchor.MiddleLeft,
                        new Vector2(0.17f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);
                }
            };

            rebuild();
            var hook = modalGo.GetComponent<ModalRefreshOnEnable>() ?? modalGo.AddComponent<ModalRefreshOnEnable>();
            hook.OnOpened = rebuild;
            return modalGo;
        }

        public static GameObject BuildSettingsModal(Transform canvasRoot, bool includeResetSave = false)
        {
            var img = MakeStyledPanel("SettingsModal", canvasRoot, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-640f, -420f), new Vector2(640f, 420f));
            var modal = img.gameObject;

            MakeIcon("SetIc", img.transform, GetIcon("settings"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -58f), new Vector2(66f, -20f));

            MakeText("Title", img.transform, "CỔ ĐÀI ĐIỀU CHỈNH HÌNH ẢNH & ÂM THANH", 23, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(76f, -62f), new Vector2(-24f, -14f));

            MakeGothicDivider("SetDiv", img.transform,
                new Vector2(0.025f, 1f), new Vector2(0.975f, 1f), new Vector2(0f, -72f), new Vector2(0f, -54f));

            MakeRect("SettingsContent", img.transform, Vector2.zero, Vector2.one, new Vector2(24f, 82f), new Vector2(-24f, -74f));

            MakeStyledButton("Close", img.transform, "LƯU & ĐÓNG CỔ ĐÀI", 15, UIButtonStyle.Primary,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-160f, 16f), new Vector2(160f, 64f),
                null, GetIcon("check_seal"));

            BindSettingsModal(modal, includeResetSave);
            modal.SetActive(false);
            return modal;
        }

        public static GameObject BindSettingsModal(GameObject modal, bool includeResetSave = false)
        {
            if (modal == null) return null;
            var content = modal.transform.Find("SettingsContent") as RectTransform;
            if (content == null) return modal;

            Text telemetryTxt = null;
            Action rebuildUI = null;

            string GetVietnameseTierName(GraphicsQualityTier tier)
            {
                switch (tier)
                {
                    case GraphicsQualityTier.Low:       return "THẤP";
                    case GraphicsQualityTier.Medium:    return "TRUNG BÌNH";
                    case GraphicsQualityTier.High:      return "CAO";
                    case GraphicsQualityTier.Ultra:     return "CỰC CAO";
                    case GraphicsQualityTier.Cinematic: return "ĐIỆN ẢNH";
                    default:                            return tier.ToString().ToUpper();
                }
            }

            rebuildUI = () =>
            {
                for (int i = content.childCount - 1; i >= 0; i--)
                    SafeDestroy(content.GetChild(i).gameObject);

                var gm = Application.isPlaying ? GraphicsManager.Instance : null;
                var hw = gm != null ? gm.HardwareReport : GraphicsDetector.AnalyzeHardware();
                var s = gm != null && gm.SettingsData != null ? gm.SettingsData : new UserGraphicsSettingsData();
                var curTier = gm != null ? gm.CurrentTier : hw.staticRecommendedTier;

                // 1. Antique Relic Hardware & Performance Ledger Plaque (Top: y = 0.82 .. 1.00)
                var hwBox = MakeStyledPanel("HardwarePlaque", content, UIPanelStyle.Character,
                    new Vector2(0f, 0.82f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

                string memType = hw.isIntegratedOrSharedMemory
                    ? $"Bộ nhớ chia sẻ ({hw.reportedVramMB} MB • Khả dụng an toàn ~{hw.estimatedDedicatedVramMB} MB)"
                    : $"Bộ nhớ đồ họa rời {hw.reportedVramMB} MB (RAM {hw.systemRamMB} MB)";

                telemetryTxt = MakeText("HwInfo", hwBox.transform,
                    $"<color=#EBCC82>BẢNG KHÍ CỤ:</color> {hw.gpuName}  •  {hw.cpuCores} nhân\n" +
                    $"• {memType}\n" +
                    $"• Mức khuyến nghị cho máy: <color=#A6D68E>{GetVietnameseTierName(hw.staticRecommendedTier)}</color> — {hw.recommendationSummary}",
                    13, FontStyle.Normal, ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.025f, 0.06f), new Vector2(0.975f, 0.94f), Vector2.zero, Vector2.zero);

                // 2. Graphics Quality Tier Presets + Auto-Detect (y = 0.65 .. 0.80)
                MakeText("PresetHdr", content,
                    $"CHẤT LƯỢNG HÌNH ẢNH TỔNG THỂ — {(s.hasUserManualSelection ? "<color=#EBCC82>Tùy chỉnh thủ công</color>" : "<color=#A6D68E>Tự động khuyến nghị</color>")} (★ Khuyên dùng):",
                    13, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.74f), new Vector2(0.72f, 0.805f), Vector2.zero, Vector2.zero);

                MakeStyledButton("BtnAutoDetect", content, "TỰ ĐỘNG ĐO & KHUYẾN NGHỊ", 12, UIButtonStyle.Primary,
                    new Vector2(0.73f, 0.74f), new Vector2(1f, 0.805f), Vector2.zero, Vector2.zero, () =>
                    {
                        gm?.ApplyAutoRecommendedPreset((_, __) =>
                        {
                            if (modal != null && modal.activeInHierarchy) rebuildUI();
                        });
                        rebuildUI();
                    });

                GraphicsQualityTier[] tiers = (GraphicsQualityTier[])Enum.GetValues(typeof(GraphicsQualityTier));
                for (int i = 0; i < tiers.Length; i++)
                {
                    GraphicsQualityTier t = tiers[i];
                    float x0 = i * 0.202f;
                    float x1 = Mathf.Min(1f, x0 + 0.192f);
                    bool isSel = (t == curTier);
                    bool isRec = (t == hw.staticRecommendedTier);
                    string recBadge = isRec ? " ★" : "";
                    UIButtonStyle bStyle = isSel ? UIButtonStyle.Selected : UIButtonStyle.Secondary;

                    MakeStyledButton("Tier_" + t, content, $"{GetVietnameseTierName(t)}{recBadge}", 13, bStyle,
                        new Vector2(x0, 0.645f), new Vector2(x1, 0.73f), Vector2.zero, Vector2.zero, () =>
                        {
                            gm?.SetQualityTier(t, isUserManualSelection: true, saveImmediately: true);
                            rebuildUI();
                        });
                }

                // 3. 2-Column Ancient Codex Grid of Granular Controls (y = 0.13 .. 0.63)
                var gridBox = MakeStyledPanel("GranularGridBox", content, UIPanelStyle.Standard,
                    new Vector2(0f, 0.13f), new Vector2(1f, 0.63f), Vector2.zero, Vector2.zero);

                // Helper to create an Antique Option Row inside the 2-column x 7-row grid
                void MakeOptionRow(int col, int row, string label, string valueText, Action onPrev, Action onNext)
                {
                    float colX0 = col == 0 ? 0.022f : 0.512f;
                    float colX1 = col == 0 ? 0.488f : 0.978f;
                    float rowH = 1f / 7.25f;
                    float y1 = 0.965f - row * rowH;
                    float y0 = y1 - rowH + 0.016f;

                    var rowRt = MakeRect($"Opt_{col}_{row}", gridBox.transform,
                        new Vector2(colX0, y0), new Vector2(colX1, y1), Vector2.zero, Vector2.zero);

                    MakeText("Lbl", rowRt, label, 13, FontStyle.Bold, ColParchment, TextAnchor.MiddleLeft,
                        new Vector2(0.0f, 0f), new Vector2(0.46f, 1f), Vector2.zero, Vector2.zero);

                    MakeStyledButton("Prev", rowRt, "◀", 12, UIButtonStyle.Secondary,
                        new Vector2(0.47f, 0.06f), new Vector2(0.56f, 0.94f), Vector2.zero, Vector2.zero, () =>
                        {
                            onPrev?.Invoke();
                            rebuildUI();
                        });

                    var valPanel = MakeStyledPanel("ValBox", rowRt, UIPanelStyle.Inventory,
                        new Vector2(0.57f, 0.06f), new Vector2(0.89f, 0.94f), Vector2.zero, Vector2.zero);
                    MakeText("ValTxt", valPanel.transform, valueText, 12, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                    MakeStyledButton("Next", rowRt, "▶", 12, UIButtonStyle.Secondary,
                        new Vector2(0.90f, 0.06f), new Vector2(0.99f, 0.94f), Vector2.zero, Vector2.zero, () =>
                        {
                            onNext?.Invoke();
                            rebuildUI();
                        });
                }

                // Resolution
                Resolution[] resList = gm != null ? gm.GetAvailableResolutions() : new[] { new Resolution { width = Screen.width, height = Screen.height, refreshRate = 60 } };
                int curResIdx = gm != null ? gm.GetCurrentResolutionIndex() : 0;
                string resLabel = $"{s.resolutionWidth} × {s.resolutionHeight}";
                MakeOptionRow(0, 0, "Độ phân giải:", resLabel,
                    () =>
                    {
                        int next = (curResIdx - 1 + resList.Length) % resList.Length;
                        gm?.SetResolution(resList[next].width, resList[next].height, 60);
                    },
                    () =>
                    {
                        int next = (curResIdx + 1) % resList.Length;
                        gm?.SetResolution(resList[next].width, resList[next].height, 60);
                    });

                // Display Mode
                string[] dispNames = { "Toàn màn hình", "Không viền", "Cửa sổ" };
                int dispIdx = Mathf.Clamp(s.displayMode, 0, 2);
                MakeOptionRow(0, 1, "Chế độ hiển thị:", dispNames[dispIdx],
                    () => gm?.SetDisplayMode((DisplayModeOption)((dispIdx + 2) % 3)),
                    () => gm?.SetDisplayMode((DisplayModeOption)((dispIdx + 1) % 3)));

                // FPS Limit
                int[] fpsChoices = { 30, 60, 90, 120, -1 };
                int fpsIdx = Array.IndexOf(fpsChoices, s.targetFrameRate);
                if (fpsIdx < 0) fpsIdx = 1;
                string fpsText = s.targetFrameRate <= 0 ? "Không giới hạn" : $"{s.targetFrameRate} FPS";
                MakeOptionRow(0, 2, "Giới hạn khung hình:", fpsText,
                    () => gm?.SetFpsLimit(fpsChoices[(fpsIdx + fpsChoices.Length - 1) % fpsChoices.Length]),
                    () => gm?.SetFpsLimit(fpsChoices[(fpsIdx + 1) % fpsChoices.Length]));

                // VSync
                MakeOptionRow(0, 3, "Đồng bộ dọc (VSync):", s.vSyncEnabled ? "<color=#A6D68E>BẬT</color>" : "<color=#A39480>TẮT</color>",
                    () => gm?.SetVSync(!s.vSyncEnabled),
                    () => gm?.SetVSync(!s.vSyncEnabled));

                // Render Scale
                int scalePct = Mathf.RoundToInt(s.renderScale * 100f);
                MakeOptionRow(0, 4, "Tỷ lệ sắc nét:", $"{scalePct}%",
                    () => gm?.SetRenderScale(Mathf.Clamp(s.renderScale - 0.05f, 0.50f, 1.25f), false),
                    () => gm?.SetRenderScale(Mathf.Clamp(s.renderScale + 0.05f, 0.50f, 1.25f), false));

                // Shadow Quality
                string[] shNames = { "Tắt", "Thấp", "Trung bình", "Cao", "Cực cao" };
                int shIdx = Mathf.Clamp(s.shadowQuality, 0, 4);
                MakeOptionRow(0, 5, "Chất lượng bóng đổ:", shNames[shIdx],
                    () => gm?.SetShadowQuality((ShadowQualityOption)((shIdx + 4) % 5), false),
                    () => gm?.SetShadowQuality((ShadowQualityOption)((shIdx + 1) % 5), false));

                // Texture Quality
                string[] texNames = { "Thấp", "Trung bình", "Nguyên bản" };
                int texIdx = Mathf.Clamp(s.textureQuality, 0, 2);
                MakeOptionRow(0, 6, "Độ chi tiết vân đá:", texNames[texIdx],
                    () => gm?.SetTextureQuality((TextureQualityOption)((texIdx + 2) % 3), false),
                    () => gm?.SetTextureQuality((TextureQualityOption)((texIdx + 1) % 3), false));

                // Right Column
                string[] aaNames = { "Tắt", "FXAA nhẹ", "SMAA", "MSAA 2x + SMAA", "MSAA 4x + SMAA" };
                int aaIdx = Mathf.Clamp(s.antiAliasing, 0, 4);
                MakeOptionRow(1, 0, "Khử răng cưa:", aaNames[aaIdx],
                    () => gm?.SetAntiAliasing((AntiAliasingOption)((aaIdx + 4) % 5), false),
                    () => gm?.SetAntiAliasing((AntiAliasingOption)((aaIdx + 1) % 5), false));

                string[] aoNames = { "Tắt", "Vừa (Nửa)", "Toàn phần" };
                int aoIdx = Mathf.Clamp(s.ambientOcclusion, 0, 2);
                MakeOptionRow(1, 1, "Bóng hốc đá (SSAO):", aoNames[aoIdx],
                    () => gm?.SetAmbientOcclusion((AmbientOcclusionOption)((aoIdx + 2) % 3), false),
                    () => gm?.SetAmbientOcclusion((AmbientOcclusionOption)((aoIdx + 1) % 3), false));

                string[] blNames = { "Tắt", "Nhẹ", "Trung bình", "Rực rỡ" };
                int blIdx = Mathf.Clamp(s.bloomQuality, 0, 3);
                MakeOptionRow(1, 2, "Ánh sáng phát quang:", blNames[blIdx],
                    () => gm?.SetBloom((BloomQualityOption)((blIdx + 3) % 4), false),
                    () => gm?.SetBloom((BloomQualityOption)((blIdx + 1) % 4), false));

                string[] vfxNames = { "Thấp", "Trung bình", "Cao", "Cực cao", "Điện ảnh" };
                int vfxIdx = Mathf.Clamp(s.vfxQuality, 0, 4);
                MakeOptionRow(1, 3, "Hiệu ứng kỹ năng:", vfxNames[vfxIdx],
                    () => gm?.SetVfxQuality((VfxQualityOption)((vfxIdx + 4) % 5), false),
                    () => gm?.SetVfxQuality((VfxQualityOption)((vfxIdx + 1) % 5), false));

                string[] vdNames = { "Gần (38m)", "Vừa (52m)", "Xa (72m)", "Rất xa (100m)" };
                int vdIdx = Mathf.Clamp(s.viewDistance, 0, 3);
                MakeOptionRow(1, 4, "Tầm nhìn hầm ngục:", vdNames[vdIdx],
                    () => gm?.SetViewDistance((ViewDistanceOption)((vdIdx + 3) % 4), false),
                    () => gm?.SetViewDistance((ViewDistanceOption)((vdIdx + 1) % 4), false));

                int densPct = Mathf.RoundToInt(s.effectsDensity * 100f);
                MakeOptionRow(1, 5, "Mật độ hiệu ứng:", $"{densPct}%",
                    () => gm?.SetEffectsDensity(Mathf.Clamp(s.effectsDensity - 0.10f, 0.35f, 1.35f), false),
                    () => gm?.SetEffectsDensity(Mathf.Clamp(s.effectsDensity + 0.10f, 0.35f, 1.35f), false));

                string adapLabel = s.adaptiveResolutionEnabled
                    ? (s.adaptiveQualityDowngradeEnabled ? "<color=#A6D68E>Tự giảm mức</color>" : "<color=#A6D68E>Bật (Giữ mượt)</color>")
                    : "<color=#A39480>Tắt</color>";
                MakeOptionRow(1, 6, "Tự thích ứng FPS:", adapLabel,
                    () =>
                    {
                        if (!s.adaptiveResolutionEnabled) { gm?.SetAdaptiveResolution(true); gm?.SetAdaptiveQualityDowngrade(false); }
                        else if (!s.adaptiveQualityDowngradeEnabled) { gm?.SetAdaptiveQualityDowngrade(true); }
                        else { gm?.SetAdaptiveResolution(false); gm?.SetAdaptiveQualityDowngrade(false); }
                    },
                    () =>
                    {
                        if (!s.adaptiveResolutionEnabled) { gm?.SetAdaptiveResolution(true); gm?.SetAdaptiveQualityDowngrade(false); }
                        else if (!s.adaptiveQualityDowngradeEnabled) { gm?.SetAdaptiveQualityDowngrade(true); }
                        else { gm?.SetAdaptiveResolution(false); gm?.SetAdaptiveQualityDowngrade(false); }
                    });

                // 4. Bottom Action Bar: Audio Volume + Apply + Defaults (+ Optional Reset Save)
                var p = GameSession.SafeProfile;
                float curVol = p != null ? p.masterVol : 0.8f;
                Text volLbl = MakeText("VolLbl", content, $"Âm lượng: <color=#EBCC82>{Mathf.RoundToInt(curVol * 100)}%</color>",
                    14, FontStyle.Bold, ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.00f, 0.01f), new Vector2(0.15f, 0.11f), Vector2.zero, Vector2.zero);

                MakeStyledButton("VolDown", content, "-10% Âm", 12, UIButtonStyle.Secondary,
                    new Vector2(0.155f, 0.01f), new Vector2(0.255f, 0.11f), Vector2.zero, Vector2.zero, () =>
                    {
                        if (p == null) return;
                        p.masterVol = Mathf.Clamp01(p.masterVol - 0.1f);
                        GameAudio.I?.ApplyVolumes();
                        GameSession.I?.SaveProfile();
                        volLbl.text = $"Âm lượng: <color=#EBCC82>{Mathf.RoundToInt(p.masterVol * 100)}%</color>";
                    });

                MakeStyledButton("VolUp", content, "+10% Âm", 12, UIButtonStyle.Secondary,
                    new Vector2(0.265f, 0.01f), new Vector2(0.365f, 0.11f), Vector2.zero, Vector2.zero, () =>
                    {
                        if (p == null) return;
                        p.masterVol = Mathf.Clamp01(p.masterVol + 0.1f);
                        GameAudio.I?.ApplyVolumes();
                        GameSession.I?.SaveProfile();
                        volLbl.text = $"Âm lượng: <color=#EBCC82>{Mathf.RoundToInt(p.masterVol * 100)}%</color>";
                    });

                MakeStyledButton("BtnApplySettings", content, "ÁP DỤNG", 13, UIButtonStyle.Primary,
                    new Vector2(0.385f, 0.01f), new Vector2(0.585f, 0.11f), Vector2.zero, Vector2.zero, () =>
                    {
                        gm?.ApplyAndSave();
                        rebuildUI();
                    }, GetIcon("check_seal"));

                MakeStyledButton("BtnRestoreDefaults", content, "KHÔI PHỤC MẶC ĐỊNH", 12, UIButtonStyle.Secondary,
                    new Vector2(0.595f, 0.01f), new Vector2(0.805f, 0.11f), Vector2.zero, Vector2.zero, () =>
                    {
                        gm?.RestoreDefaultSettings();
                        rebuildUI();
                    });

                if (includeResetSave)
                {
                    MakeStyledButton("ResetSave", content, "XÓA HỒ SƠ (LV.1)", 12, UIButtonStyle.Danger,
                        new Vector2(0.815f, 0.01f), new Vector2(1.00f, 0.11f), Vector2.zero, Vector2.zero, () =>
                        {
                            PlayerPrefs.DeleteKey("AbyssalDungeon3D_Profile_v2");
                            AtomicSaveSystem.DeleteAtomicSaves();
                            if (GameSession.I != null) UnityEngine.Object.Destroy(GameSession.I.gameObject);
                            GameSession.GoToScene("MainMenu");
                        });
                }
            };

            rebuildUI();

            var updater = modal.GetComponent<SettingsModalTelemetryBehaviour>() ?? modal.AddComponent<SettingsModalTelemetryBehaviour>();
            updater.GetTelemetryText = () => telemetryTxt;

            var hook = modal.GetComponent<ModalRefreshOnEnable>() ?? modal.AddComponent<ModalRefreshOnEnable>();
            hook.OnOpened = rebuildUI;

            var closeBtn = modal.transform.Find("Close")?.GetComponent<Button>();
            RebindButton(closeBtn, () =>
            {
                if (Application.isPlaying) GraphicsManager.Instance?.ApplyAndSave();
                modal.SetActive(false);
            });

            return modal;
        }

        // =====================================================================
        // ANCIENT GOTHIC ACCOUNT LOGIN / REGISTER MODAL (LOCAL PERSISTENT ACCOUNTS)
        // =====================================================================
        public static GameObject BuildAccountModal(Transform canvasRoot, Action onAuthSuccess, bool allowSkipClose = true)
        {
            var dimRt = MakeRect("AccountModalDim", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dimImg = dimRt.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.03f, 0.02f, 0.015f, 0.78f);

            var modal = MakeStyledPanel("AccountModalBox", dimRt, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-310f, -245f), new Vector2(310f, 245f));

            MakeIcon("AccCrest", modal.transform, GetIcon("crown"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -60f), new Vector2(60f, -24f));

            MakeText("Title", modal.transform, "TÀI KHOẢN THỢ SĂN", 22, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(70f, -62f), new Vector2(-24f, -20f));

            MakeGothicDivider("AccDiv", modal.transform,
                new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -74f), new Vector2(0f, -58f));

            // Mode Tabs: Đăng Nhập / Tạo Tài Khoản
            MakeStyledButton("TabLogin", modal.transform, "ĐĂNG NHẬP", 14, UIButtonStyle.Secondary,
                new Vector2(0.06f, 1f), new Vector2(0.49f, 1f), new Vector2(0f, -120f), new Vector2(0f, -82f), null);

            MakeStyledButton("TabRegister", modal.transform, "TẠO TÀI KHOẢN", 14, UIButtonStyle.Selected,
                new Vector2(0.51f, 1f), new Vector2(0.94f, 1f), new Vector2(0f, -120f), new Vector2(0f, -82f), null);

            // Saved account quick-pick strip (up to 4 existing accounts on this PC)
            MakeRect("SavedAccountsRow", modal.transform,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0f, -158f), new Vector2(0f, -126f));

            // Username Field
            MakeText("UserLbl", modal.transform, "Tên đăng nhập (hiển thị trên đầu nhân vật trong Phó Bản):", 13, FontStyle.Bold, ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(2f, -186f), new Vector2(0f, -162f));

            var userBox = MakeStyledPanel("UserBox", modal.transform, UIPanelStyle.Inventory,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0f, -230f), new Vector2(0f, -188f));
            var userPh = MakeText("Placeholder", userBox.transform, "Nhập tên đăng nhập (2–18 ký tự)...", 13, FontStyle.Italic, new Color(0.65f, 0.58f, 0.48f, 0.72f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            var userTxt = MakeText("Text", userBox.transform, "", 15, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            var userInput = userBox.gameObject.AddComponent<InputField>();
            userInput.textComponent = userTxt;
            userInput.placeholder = userPh;
            userInput.characterLimit = 18;

            // Password Field
            MakeText("PassLbl", modal.transform, "Mật khẩu (tối thiểu 6 ký tự):", 13, FontStyle.Bold, ColParchment, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(2f, -260f), new Vector2(0f, -236f));

            var passBox = MakeStyledPanel("PassBox", modal.transform, UIPanelStyle.Inventory,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0f, -304f), new Vector2(0f, -262f));
            var passPh = MakeText("Placeholder", passBox.transform, "Nhập mật khẩu...", 13, FontStyle.Italic, new Color(0.65f, 0.58f, 0.48f, 0.72f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            var passTxt = MakeText("Text", passBox.transform, "", 15, FontStyle.Bold, ColParchment, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            var passInput = passBox.gameObject.AddComponent<InputField>();
            passInput.textComponent = passTxt;
            passInput.placeholder = passPh;
            passInput.contentType = InputField.ContentType.Password;
            passInput.characterLimit = 24;

            // Feedback Status Text
            MakeText("StatusTxt", modal.transform, "", 13, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0f, -342f), new Vector2(0f, -310f));

            // Action Submit Button
            MakeStyledButton("SubmitAuth", modal.transform, "TẠO TÀI KHOẢN & VÀO GAME", 15, UIButtonStyle.Primary,
                new Vector2(0.06f, 0f), new Vector2(allowSkipClose ? 0.68f : 0.94f, 0f), new Vector2(0f, 24f), new Vector2(0f, 74f),
                null, GetIcon("check_seal"));

            if (allowSkipClose)
            {
                MakeStyledButton("SkipClose", modal.transform, "ĐÓNG", 14, UIButtonStyle.Secondary,
                    new Vector2(0.70f, 0f), new Vector2(0.94f, 0f), new Vector2(0f, 24f), new Vector2(0f, 74f), null);
            }

            BindAccountModal(dimRt.gameObject, onAuthSuccess, allowSkipClose);
            dimRt.gameObject.SetActive(false);
            return dimRt.gameObject;
        }

        public static GameObject BindAccountModal(GameObject dimGo, Action onAuthSuccess, bool allowSkipClose = true)
        {
            if (dimGo == null) return null;
            Transform modal = dimGo.transform.Find("AccountModalBox");
            if (modal == null) return dimGo;

            Button tabLogin = modal.Find("TabLogin")?.GetComponent<Button>();
            Button tabReg = modal.Find("TabRegister")?.GetComponent<Button>();
            Button submitBtn = modal.Find("SubmitAuth")?.GetComponent<Button>();
            Button skipBtn = modal.Find("SkipClose")?.GetComponent<Button>();
            InputField userInput = modal.Find("UserBox")?.GetComponent<InputField>();
            InputField passInput = modal.Find("PassBox")?.GetComponent<InputField>();
            Text titleTxt = modal.Find("Title")?.GetComponent<Text>();
            Text passLbl = modal.Find("PassLbl")?.GetComponent<Text>();
            Text statusTxt = modal.Find("StatusTxt")?.GetComponent<Text>();
            RectTransform savedAccountsRoot = modal.Find("SavedAccountsRow") as RectTransform;

            bool registerMode = !Application.isPlaying || GameSession.I.GetSavedAccountUsernames().Count == 0;
            bool isBusy = false;
            if (Application.isPlaying && userInput != null && GameSession.I.HasLoggedInAccount)
                userInput.text = GameSession.I.CurrentUsername;

            Action<bool> setBusyState = busy =>
            {
                isBusy = busy;
                if (submitBtn != null) submitBtn.interactable = !busy;
                if (tabLogin != null) tabLogin.interactable = !busy;
                if (tabReg != null) tabReg.interactable = !busy;
                if (userInput != null) userInput.interactable = !busy;
                if (passInput != null) passInput.interactable = !busy;
            };

            Action refreshMode = null;
            refreshMode = () =>
            {
                bool cloudOn = Application.isPlaying && GameSession.I != null && GameSession.I.IsSupabaseCloudEnabled;
                if (titleTxt != null)
                    titleTxt.text = cloudOn ? "TÀI KHOẢN THỢ SĂN  •  SUPABASE" : "TÀI KHOẢN THỢ SĂN";
                if (passLbl != null)
                    passLbl.text = cloudOn ? "Mật khẩu (tối thiểu 6 ký tự):" : "Mật khẩu (tối thiểu 3 ký tự):";
                if (tabLogin != null) SetButtonStyle(tabLogin, registerMode ? UIButtonStyle.Secondary : UIButtonStyle.Selected);
                if (tabReg != null) SetButtonStyle(tabReg, registerMode ? UIButtonStyle.Selected : UIButtonStyle.Secondary);
                var sLbl = submitBtn != null ? submitBtn.transform.Find("Label")?.GetComponent<Text>() : null;
                if (sLbl != null)
                    sLbl.text = isBusy
                        ? "ĐANG KẾT NỐI SUPABASE..."
                        : (registerMode ? "TẠO TÀI KHOẢN & VÀO GAME" : "ĐĂNG NHẬP");
                if (statusTxt != null && !isBusy)
                {
                    statusTxt.color = cloudOn ? new Color(0.62f, 0.88f, 0.96f) : ColMuted;
                    if (cloudOn)
                    {
                        statusTxt.text = registerMode
                            ? "Đăng ký lưu trên Supabase Cloud — đồng bộ cấp độ, vàng & trang bị mọi máy."
                            : "Đăng nhập Supabase Cloud để tải lại toàn bộ tiến trình nhân vật.";
                    }
                    else
                    {
                        statusTxt.text = registerMode
                            ? "Chế độ cục bộ (chưa điền SupabaseConfig.json) — lưu trên máy này."
                            : "Chế độ cục bộ — chọn tài khoản đã lưu hoặc nhập bên dưới.";
                    }
                }

                if (savedAccountsRoot != null)
                {
                    for (int i = savedAccountsRoot.childCount - 1; i >= 0; i--)
                        SafeDestroy(savedAccountsRoot.GetChild(i).gameObject);

                    var saved = Application.isPlaying ? GameSession.I.GetSavedAccountUsernames() : new List<string>();
                    if (saved.Count > 0)
                    {
                        int show = Mathf.Min(4, saved.Count);
                        float step = 1f / show;
                        for (int i = 0; i < show; i++)
                        {
                            string uName = saved[i];
                            bool isCur = Application.isPlaying && GameSession.I.HasLoggedInAccount && string.Equals(uName, GameSession.I.CurrentUsername, StringComparison.OrdinalIgnoreCase);
                            MakeStyledButton("QuickAcc_" + i, savedAccountsRoot, uName, 11,
                                isCur ? UIButtonStyle.Selected : UIButtonStyle.Tab,
                                new Vector2(i * step + 0.01f, 0f), new Vector2((i + 1) * step - 0.01f, 1f), Vector2.zero, Vector2.zero, () =>
                                {
                                    if (isBusy) return;
                                    if (userInput != null) userInput.text = uName;
                                    registerMode = false;
                                    refreshMode();
                                });
                        }
                    }
                    else
                    {
                        MakeText("NoAcc", savedAccountsRoot,
                            cloudOn ? "Nhập tên đăng nhập & mật khẩu để đồng bộ Supabase Cloud." : "Chưa có tài khoản lưu sẵn — hãy tạo tài khoản mới!",
                            11, FontStyle.Italic, ColMuted, TextAnchor.MiddleCenter,
                            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    }
                }
            };

            RebindButton(tabLogin, () => { if (isBusy) return; registerMode = false; refreshMode(); });
            RebindButton(tabReg, () => { if (isBusy) return; registerMode = true; refreshMode(); });
            RebindButton(submitBtn, () =>
            {
                if (isBusy || !Application.isPlaying || GameSession.I == null || userInput == null || passInput == null) return;
                bool cloudOn = GameSession.I.IsSupabaseCloudEnabled;
                setBusyState(true);
                var sLbl = submitBtn != null ? submitBtn.transform.Find("Label")?.GetComponent<Text>() : null;
                if (sLbl != null && cloudOn) sLbl.text = "ĐANG KẾT NỐI SUPABASE...";
                if (statusTxt != null && cloudOn)
                {
                    statusTxt.color = ColGoldBright;
                    statusTxt.text = registerMode ? "Đang tạo tài khoản trên Supabase..." : "Đang xác thực & tải dữ liệu từ Supabase...";
                }

                Action<bool, string> handleResult = (ok, msg) =>
                {
                    if (dimGo == null) return;
                    setBusyState(false);
                    var lbl = submitBtn != null ? submitBtn.transform.Find("Label")?.GetComponent<Text>() : null;
                    if (lbl != null) lbl.text = registerMode ? "TẠO TÀI KHOẢN & VÀO GAME" : "ĐĂNG NHẬP";

                    if (statusTxt != null)
                    {
                        statusTxt.color = ok ? new Color(0.65f, 0.90f, 0.62f) : new Color(0.95f, 0.42f, 0.36f);
                        statusTxt.text = msg;
                    }
                    if (ok)
                    {
                        GameAudio.I?.PlaySfx(GameSfx.LevelUp, 0.75f);
                        if (passInput != null) passInput.text = "";
                        dimGo.SetActive(false);
                        onAuthSuccess?.Invoke();
                    }
                };

                if (registerMode)
                    GameSession.I.RegisterAccountAsync(userInput.text, passInput.text, handleResult);
                else
                    GameSession.I.LoginAccountAsync(userInput.text, passInput.text, handleResult);
            });

            if (skipBtn != null)
            {
                skipBtn.gameObject.SetActive(allowSkipClose);
                RebindButton(skipBtn, () => dimGo.SetActive(false));
            }

            refreshMode();
            var hook = dimGo.GetComponent<ModalRefreshOnEnable>() ?? dimGo.AddComponent<ModalRefreshOnEnable>();
            hook.OnOpened = refreshMode;
            return dimGo;
        }

        // =====================================================================
        // ANCIENT GOTHIC AUTO-UPDATE & VERSION MISMATCH MODAL
        // =====================================================================
        public sealed class UpdateModalHandle
        {
            public GameObject Root;
            private Text _titleTxt;
            private Text _versionBannerTxt;
            private Text _notesTxt;
            private RectTransform _barFill;
            private Text _barLabel;
            private Text _statusTxt;
            private Button _primaryBtn;
            private Text _primaryBtnLbl;
            private Button _closeBtn;
            private Text _closeBtnLbl;
            private Button _webBtn;

            private UpdateCheckResult _currentInfo;
            private bool _disposed;

            internal void Bind(
                GameObject root,
                Text titleTxt,
                Text versionBannerTxt,
                Text notesTxt,
                RectTransform barFill,
                Text barLabel,
                Text statusTxt,
                Button primaryBtn,
                Button closeBtn,
                Button webBtn)
            {
                Root = root;
                _titleTxt = titleTxt;
                _versionBannerTxt = versionBannerTxt;
                _notesTxt = notesTxt;
                _barFill = barFill;
                _barLabel = barLabel;
                _statusTxt = statusTxt;
                _primaryBtn = primaryBtn;
                _primaryBtnLbl = primaryBtn != null ? primaryBtn.transform.Find("Label")?.GetComponent<Text>() : null;
                _closeBtn = closeBtn;
                _closeBtnLbl = closeBtn != null ? closeBtn.transform.Find("Label")?.GetComponent<Text>() : null;
                _webBtn = webBtn;

                if (Application.isPlaying)
                {
                    GameAutoUpdater.I.OnDownloadProgress += HandleProgress;
                    GameAutoUpdater.I.OnDownloadFinished += HandleFinished;
                }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                var up = UnityEngine.Object.FindObjectOfType<GameAutoUpdater>();
                if (up != null)
                {
                    up.OnDownloadProgress -= HandleProgress;
                    up.OnDownloadFinished -= HandleFinished;
                }
            }

            public void OpenManualCheck()
            {
                if (Root == null) return;
                Root.transform.SetAsLastSibling();
                Root.SetActive(true);
                _titleTxt.text = "KIỂM TRA BẢN CẬP NHẬT";
                _versionBannerTxt.text = $"Phiên bản hiện tại: <color=#F8DC85>v{GameAutoUpdater.CurrentVersion}</color>";
                _notesTxt.text = "Đang kết nối kho phát hành GitHub Releases để kiểm tra bản mới...";
                SetBarRatio(_barFill, 0f);
                _barLabel.text = "Đang kiểm tra...";
                _statusTxt.color = ColMuted;
                _statusTxt.text = "";
                SetPrimaryAction("ĐANG KIỂM TRA...", false, UIButtonStyle.Secondary);
                SetCloseLabel("ĐÓNG", true);

                GameAutoUpdater.I.CheckForUpdate(force: true, res =>
                {
                    if (_disposed || Root == null) return;
                    ApplyCheckResult(res, null);
                });
            }

            public void ShowForUpdate(UpdateCheckResult info, string mismatchHeader = null)
            {
                if (Root == null) return;
                Root.transform.SetAsLastSibling();
                Root.SetActive(true);
                ApplyCheckResult(info, mismatchHeader);
            }

            public void ShowVersionMismatch(string clientVer, string hostVer)
            {
                if (Root == null) return;
                Root.transform.SetAsLastSibling();
                Root.SetActive(true);

                string hostDisplay = string.IsNullOrWhiteSpace(hostVer) ? "mới hơn" : ("v" + GameAutoUpdater.CleanVersion(hostVer));
                string cliDisplay = "v" + GameAutoUpdater.CleanVersion(clientVer);
                string header = $"KHÔNG THỂ VÀO PHÒNG — LỆCH PHIÊN BẢN!\nMáy bạn: {cliDisplay}  •  Chủ phòng: {hostDisplay}";

                _titleTxt.text = "CẦN CẬP NHẬT ĐỂ CHƠI CHUNG";
                _versionBannerTxt.text = $"<color=#FF7868>{header}</color>";
                _notesTxt.text = "Đang kiểm tra gói cập nhật mới nhất trên GitHub Releases...";
                SetBarRatio(_barFill, 0f);
                _barLabel.text = "Đang tìm bản cập nhật...";
                _statusTxt.color = ColGoldBright;
                _statusTxt.text = "Đang tải thông tin bản vá...";
                SetPrimaryAction("ĐANG KIỂM TRA...", false, UIButtonStyle.Secondary);
                SetCloseLabel("ĐÓNG", true);

                GameAutoUpdater.I.CheckForUpdate(force: true, res =>
                {
                    if (_disposed || Root == null) return;
                    ApplyCheckResult(res, header);
                });
            }

            private void ApplyCheckResult(UpdateCheckResult res, string mismatchHeader)
            {
                _currentInfo = res;
                if (res == null)
                {
                    _titleTxt.text = "KIỂM TRA BẢN CẬP NHẬT";
                    _notesTxt.text = "Không lấy được thông tin bản cập nhật.";
                    SetPrimaryAction("KIỂM TRA LẠI", true, UIButtonStyle.Secondary);
                    return;
                }

                if (!string.IsNullOrEmpty(mismatchHeader))
                {
                    _titleTxt.text = "CẦN CẬP NHẬT ĐỂ CHƠI CHUNG";
                    _versionBannerTxt.text = $"<color=#FF7868>{mismatchHeader}</color>";
                }
                else if (res.HasUpdate)
                {
                    _titleTxt.text = "CÓ BẢN CẬP NHẬT MỚI";
                    string sizeText = res.SizeBytes > 0 ? $"  •  {(res.SizeBytes / (1024f * 1024f)):F1} MB" : "";
                    _versionBannerTxt.text =
                        $"Hiện tại: <color=#CFC5B2>v{res.CurrentVersion}</color>   →   Mới nhất: <color=#8CFF98>v{res.LatestVersion}</color>{sizeText}";
                }
                else
                {
                    _titleTxt.text = "PHIÊN BẢN HIỆN TẠI";
                    _versionBannerTxt.text = $"Bạn đang dùng bản mới nhất: <color=#8CFF98>v{res.CurrentVersion}</color>";
                }

                if (res.HasUpdate)
                {
                    _notesTxt.text = string.IsNullOrWhiteSpace(res.ReleaseNotes)
                        ? "• Sửa lỗi, tối ưu và nâng cấp nội dung mới cho Abyssal Dungeon 3D.\n• Bấm CẬP NHẬT NGAY để game tự tải, cài đặt và mở lại (không mất tài khoản/save)."
                        : res.ReleaseNotes;
                    SetBarRatio(_barFill, 0f);
                    _barLabel.text = "Sẵn sàng tải bản v" + res.LatestVersion;
                    _statusTxt.color = ColParchment;
                    _statusTxt.text = "Tài khoản, cấp độ và đồ đạc của bạn được giữ nguyên 100%.";
                    SetPrimaryAction("CẬP NHẬT NGAY", true, UIButtonStyle.Primary);
                    SetCloseLabel("ĐỂ SAU", true);
                }
                else if (!string.IsNullOrEmpty(res.Error))
                {
                    _notesTxt.text = "Không thể kết nối máy chủ kiểm tra phiên bản.\nChi tiết: " + res.Error;
                    SetBarRatio(_barFill, 0f);
                    _barLabel.text = "Không kết nối được";
                    _statusTxt.color = new Color(0.95f, 0.45f, 0.38f);
                    _statusTxt.text = "Kiểm tra lại kết nối mạng hoặc bấm Mở Trang Tải.";
                    SetPrimaryAction("KIỂM TRA LẠI", true, UIButtonStyle.Secondary);
                    SetCloseLabel("ĐÓNG", true);
                }
                else
                {
                    _notesTxt.text = string.IsNullOrEmpty(mismatchHeader)
                        ? "• Chưa có bản phát hành mới hơn trên GitHub Releases.\n• Khi có bản cập nhật mới, game sẽ tự động thông báo tại đây."
                        : "• Chủ phòng có thể đang chạy bản thử nghiệm mới chưa phát hành lên GitHub Releases.\n• Hãy bảo Chủ phòng đẩy bản mới lên GitHub Releases hoặc gửi lại bản build.";
                    SetBarRatio(_barFill, 1f);
                    _barLabel.text = "Đã là bản mới nhất (v" + res.CurrentVersion + ")";
                    _statusTxt.color = new Color(0.65f, 0.90f, 0.62f);
                    _statusTxt.text = string.IsNullOrEmpty(mismatchHeader) ? "Trò chơi đã sẵn sàng!" : "Hoặc bấm Kiểm Tra Lại sau khi Chủ phòng phát hành bản mới.";
                    SetPrimaryAction("KIỂM TRA LẠI", true, UIButtonStyle.Secondary);
                    SetCloseLabel("ĐÓNG", true);
                }
            }

            internal void OnPrimaryClicked()
            {
                if (GameAutoUpdater.I.IsDownloading)
                {
                    GameAutoUpdater.I.CancelDownload();
                    return;
                }

                if (_currentInfo != null && _currentInfo.HasUpdate)
                {
                    SetPrimaryAction("HỦY TẢI", true, UIButtonStyle.Danger);
                    SetCloseLabel("ẨN POPUP", true);
                    _statusTxt.color = ColGoldBright;
                    _statusTxt.text = "Đang tải gói cập nhật về máy — vui lòng không tắt mạng...";
                    GameAutoUpdater.I.StartDownloadAndInstall(_currentInfo);
                }
                else
                {
                    OpenManualCheck();
                }
            }

            internal void OnCloseClicked()
            {
                if (Root != null) Root.SetActive(false);
            }

            internal void OnWebClicked()
            {
                string url = (_currentInfo != null && !string.IsNullOrEmpty(_currentInfo.DownloadUrl))
                    ? GameAutoUpdater.ReleasesPageUrl
                    : GameAutoUpdater.ReleasesPageUrl;
                Application.OpenURL(url);
            }

            private void HandleProgress(float ratio, string text)
            {
                if (_disposed || Root == null) return;
                SetBarRatio(_barFill, ratio);
                if (_barLabel != null) _barLabel.text = text;
            }

            private void HandleFinished(bool ok, string msg)
            {
                if (_disposed || Root == null) return;
                _statusTxt.color = ok ? new Color(0.65f, 0.92f, 0.62f) : new Color(0.95f, 0.45f, 0.38f);
                _statusTxt.text = msg;
                if (ok)
                {
                    SetBarRatio(_barFill, 1f);
                    if (_barLabel != null) _barLabel.text = "Hoàn tất 100%!";
                    SetPrimaryAction("ĐANG KHỞI ĐỘNG LẠI...", false, UIButtonStyle.Selected);
                }
                else
                {
                    SetPrimaryAction(_currentInfo != null && _currentInfo.HasUpdate ? "THỬ CẬP NHẬT LẠI" : "KIỂM TRA LẠI", true, UIButtonStyle.Primary);
                }
                SetCloseLabel("ĐÓNG", true);
            }

            private void SetPrimaryAction(string label, bool interactable, UIButtonStyle style)
            {
                if (_primaryBtn == null) return;
                _primaryBtn.interactable = interactable;
                SetButtonStyle(_primaryBtn, style);
                if (_primaryBtnLbl != null) _primaryBtnLbl.text = label;
            }

            private void SetCloseLabel(string label, bool interactable)
            {
                if (_closeBtn == null) return;
                _closeBtn.interactable = interactable;
                if (_closeBtnLbl != null) _closeBtnLbl.text = label;
            }
        }

        public static UpdateModalHandle BuildUpdateModal(Transform canvasRoot)
        {
            var handle = new UpdateModalHandle();

            var dimRt = MakeRect("UpdateModalDim", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dimImg = dimRt.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.03f, 0.02f, 0.015f, 0.80f);

            var modal = MakeStyledPanel("UpdateModalBox", dimRt, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-340f, -245f), new Vector2(340f, 245f));

            MakeIcon("UpCrest", modal.transform, GetIcon("portal"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -62f), new Vector2(62f, -24f));

            var titleTxt = MakeText("Title", modal.transform, "CÓ BẢN CẬP NHẬT MỚI", 22, FontStyle.Bold, ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(72f, -64f), new Vector2(-24f, -20f));

            MakeGothicDivider("UpDiv", modal.transform,
                new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -76f), new Vector2(0f, -60f));

            var verBannerBox = MakeStyledPanel("VerBanner", modal.transform, UIPanelStyle.Notification,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -134f), new Vector2(0f, -84f));
            var versionBannerTxt = MakeText("VerTxt", verBannerBox.transform, "", 14, FontStyle.Bold, ColParchment, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(16f, 6f), new Vector2(-16f, -6f));

            MakeText("NotesHdr", modal.transform, "NỘI DUNG BẢN CẬP NHẬT:", 13, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft,
                new Vector2(0.055f, 1f), new Vector2(0.945f, 1f), new Vector2(2f, -162f), new Vector2(0f, -138f));

            var notesBox = MakeStyledPanel("NotesBox", modal.transform, UIPanelStyle.Inventory,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -310f), new Vector2(0f, -164f));
            notesBox.gameObject.AddComponent<RectMask2D>().padding = new Vector4(12f, 10f, 12f, 10f);
            var notesTxt = MakeText("NotesTxt", notesBox.transform, "", 13, FontStyle.Normal, ColParchment, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(16f, 12f), new Vector2(-16f, -12f));

            var bar = MakeBar("UpdateProgressBar", modal.transform, new Color(0.84f, 0.62f, 0.22f, 1f),
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -356f), new Vector2(0f, -322f), 12);
            SetBarRatio(bar.fill, 0f);

            var statusTxt = MakeText("UpStatus", modal.transform, "", 13, FontStyle.Bold, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -396f), new Vector2(0f, -360f));

            var primaryBtn = MakeStyledButton("BtnUpdateNow", modal.transform, "CẬP NHẬT NGAY", 15, UIButtonStyle.Primary,
                new Vector2(0.05f, 0f), new Vector2(0.51f, 0f), new Vector2(0f, 22f), new Vector2(0f, 74f),
                () => handle.OnPrimaryClicked(), GetIcon("check_seal"));

            var webBtn = MakeStyledButton("BtnOpenGithub", modal.transform, "TRANG TẢI", 13, UIButtonStyle.Tab,
                new Vector2(0.53f, 0f), new Vector2(0.75f, 0f), new Vector2(0f, 22f), new Vector2(0f, 74f),
                () => handle.OnWebClicked());

            var closeBtn = MakeStyledButton("BtnCloseUpdate", modal.transform, "ĐỂ SAU", 14, UIButtonStyle.Secondary,
                new Vector2(0.77f, 0f), new Vector2(0.95f, 0f), new Vector2(0f, 22f), new Vector2(0f, 74f),
                () => handle.OnCloseClicked());

            handle.Bind(dimRt.gameObject, titleTxt, versionBannerTxt, notesTxt, bar.fill, bar.label, statusTxt, primaryBtn, closeBtn, webBtn);
            dimRt.gameObject.SetActive(false);
            return handle;
        }

        public static UpdateModalHandle BindUpdateModal(GameObject dimGo)
        {
            if (dimGo == null) return null;
            Transform modal = dimGo.transform.Find("UpdateModalBox");
            if (modal == null) return null;

            var handle = new UpdateModalHandle();
            var titleTxt = modal.Find("Title")?.GetComponent<Text>();
            var versionBannerTxt = modal.Find("VerBanner/VerTxt")?.GetComponent<Text>();
            var notesTxt = modal.Find("NotesBox/NotesTxt")?.GetComponent<Text>();
            var barFill = modal.Find("UpdateProgressBar/Fill") as RectTransform;
            var barLabel = modal.Find("UpdateProgressBar/Text")?.GetComponent<Text>();
            var statusTxt = modal.Find("UpStatus")?.GetComponent<Text>();
            var primaryBtn = modal.Find("BtnUpdateNow")?.GetComponent<Button>();
            var webBtn = modal.Find("BtnOpenGithub")?.GetComponent<Button>();
            var closeBtn = modal.Find("BtnCloseUpdate")?.GetComponent<Button>();

            RebindButton(primaryBtn, () => handle.OnPrimaryClicked());
            RebindButton(webBtn, () => handle.OnWebClicked());
            RebindButton(closeBtn, () => handle.OnCloseClicked());

            handle.Bind(dimGo, titleTxt, versionBannerTxt, notesTxt, barFill, barLabel, statusTxt, primaryBtn, closeBtn, webBtn);
            return handle;
        }
    }
}
