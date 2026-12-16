using System;
using UnityEngine;
using UnityEngine.UI;

namespace AbyssGame
{
    /// <summary>
    /// Full Dungeon Tactical Map [M] & Quick Rune Skill Tree Modal [K] (ANCIENT GOTHIC EDITION).
    /// Zero emojis: uses authentic engraved medieval & rune icons.
    /// </summary>
    public static class DungeonOverlayPanelsUI
    {
        public static GameObject BuildFullDungeonMapModal(Transform canvasRoot, Action onStateChanged)
        {
            var modal = GameUIKit.MakeStyledPanel("FullDungeonMapModal", canvasRoot, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-640f, -400f), new Vector2(640f, 400f));

            GameUIKit.MakeIcon("MapCrest", modal.transform, GameUIKit.GetIcon("portal"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -60f), new Vector2(66f, -20f));

            GameUIKit.MakeText("Title", modal.transform,
                "BẢN ĐỒ CHIẾN THUẬT HẦM NGỤC & BÁO CÁO AI ABYSS DIRECTOR",
                22, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.80f, 1f), new Vector2(76f, -64f), new Vector2(0f, -14f));

            GameUIKit.MakeGothicDivider("MapDiv", modal.transform,
                new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, -74f), new Vector2(0f, -56f));

            GameUIKit.MakeStyledButton("Close", modal.transform, "ĐÓNG [M]", 15, UIButtonStyle.Danger,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-164f, -60f), new Vector2(-24f, -16f), () =>
                {
                    modal.gameObject.SetActive(false);
                    onStateChanged?.Invoke();
                });

            var content = GameUIKit.MakeRect("Content", modal.transform, Vector2.zero, Vector2.one, new Vector2(24f, 20f), new Vector2(-24f, -78f));
            var updater = modal.gameObject.AddComponent<FullMapModalUpdater>();
            updater.ContentRoot = content;
            updater.OnClosed = onStateChanged;

            modal.gameObject.SetActive(false);
            return modal.gameObject;
        }

        public static GameObject BindFullDungeonMapModal(GameObject modalGo, Action onStateChanged)
        {
            if (modalGo == null) return null;
            var closeBtn = modalGo.transform.Find("Close")?.GetComponent<Button>();
            GameUIKit.RebindButton(closeBtn, () =>
            {
                modalGo.SetActive(false);
                onStateChanged?.Invoke();
            });
            var updater = modalGo.GetComponent<FullMapModalUpdater>() ?? modalGo.AddComponent<FullMapModalUpdater>();
            if (updater.ContentRoot == null) updater.ContentRoot = modalGo.transform.Find("Content");
            updater.OnClosed = onStateChanged;
            return modalGo;
        }

        /// <summary>
        /// Dedicated Gothic Rune Skill Tree & Active Ability Inspector Modal opened by Right-Menu "Kỹ Năng [K]" or key [K].
        /// Uses the exact same GameSession.SpendSkillPoint & ClassSpecializationSystem bindings without altering gameplay logic.
        /// </summary>
        public static GameObject BuildSkillTreeQuickModal(Transform canvasRoot, Func<ActorUnit> getHero, Action onStateChanged)
        {
            var modal = GameUIKit.MakeStyledPanel("SkillTreeQuickModal", canvasRoot, UIPanelStyle.Dialog,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500f, -380f), new Vector2(500f, 380f));

            GameUIKit.MakeIcon("SkModalCrest", modal.transform, GameUIKit.GetIcon("skill_tree"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -60f), new Vector2(66f, -20f));

            GameUIKit.MakeText("Title", modal.transform,
                "CÂY KỸ NĂNG CỔ NGỮ & NÂNG CẤP CHIÊU THỨC",
                22, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.78f, 1f), new Vector2(76f, -64f), new Vector2(0f, -14f));

            GameUIKit.MakeGothicDivider("SkDiv", modal.transform,
                new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, -74f), new Vector2(0f, -56f));

            GameUIKit.MakeStyledButton("Close", modal.transform, "ĐÓNG [K]", 15, UIButtonStyle.Danger,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-164f, -60f), new Vector2(-24f, -16f), () =>
                {
                    modal.gameObject.SetActive(false);
                    onStateChanged?.Invoke();
                });

            var content = GameUIKit.MakeRect("Content", modal.transform, Vector2.zero, Vector2.one, new Vector2(24f, 20f), new Vector2(-24f, -78f));
            var updater = modal.gameObject.AddComponent<SkillTreeQuickUpdater>();
            updater.ContentRoot = content;
            updater.GetHero = getHero;
            updater.OnChanged = onStateChanged;

            modal.gameObject.SetActive(false);
            return modal.gameObject;
        }

        public static GameObject BindSkillTreeQuickModal(GameObject modalGo, Func<ActorUnit> getHero, Action onStateChanged)
        {
            if (modalGo == null) return null;
            var closeBtn = modalGo.transform.Find("Close")?.GetComponent<Button>();
            GameUIKit.RebindButton(closeBtn, () =>
            {
                modalGo.SetActive(false);
                onStateChanged?.Invoke();
            });
            var updater = modalGo.GetComponent<SkillTreeQuickUpdater>() ?? modalGo.AddComponent<SkillTreeQuickUpdater>();
            if (updater.ContentRoot == null) updater.ContentRoot = modalGo.transform.Find("Content");
            updater.GetHero = getHero;
            updater.OnChanged = onStateChanged;
            return modalGo;
        }
    }
}
