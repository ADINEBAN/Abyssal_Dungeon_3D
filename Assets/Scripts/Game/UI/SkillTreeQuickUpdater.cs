using System;
using UnityEngine;

namespace AbyssGame
{
    public sealed class SkillTreeQuickUpdater : MonoBehaviour
    {
        public Transform ContentRoot;
        public Func<ActorUnit> GetHero;
        public Action OnChanged;

        private void OnEnable()
        {
            if (Application.isPlaying) Rebuild();
        }

        public void Rebuild()
        {
            if (ContentRoot == null) return;
            for (int i = ContentRoot.childCount - 1; i >= 0; i--)
                GameUIKit.SafeDestroy(ContentRoot.GetChild(i).gameObject);

            var p = GameSession.SafeProfile;
            ClassDef cls = GameDB.GetClass(p.selectedClass);
            ActorUnit hero = GetHero?.Invoke();

            var topBar = GameUIKit.MakeStyledPanel("SkillTopBar", ContentRoot, UIPanelStyle.Ornate,
                new Vector2(0f, 0.86f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeIcon("ClsIc", topBar.transform, GameUIKit.GetClassIcon(cls.id),
                new Vector2(0.015f, 0.12f), new Vector2(0.095f, 0.88f), Vector2.zero, Vector2.zero);
            GameUIKit.MakeText("HdrTxt", topBar.transform,
                $"{cls.name.ToUpper()} — {cls.builds[p.selectedBuild]}   •   Nội tại: <color=#EDE0BA>{cls.passive}</color>\n" +
                $"Điểm Kỹ Năng khả dụng: <color=#F8DC85>{p.skillPoints} SP</color>   •   Nhấn <color=#F8DC85>[I]</color> để đổi hướng Build & Trang bị.",
                13, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0.11f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);

            string[] hotkeys = { "Q / 1", "2 / Z", "E / 3", "R / 4 • ULTIMATE" };
            for (int k = 0; k < 4; k++)
            {
                int ki = k;
                SkillDef sk = cls.skills[k];
                int rank = (p.skillRanks != null && k < p.skillRanks.Length) ? p.skillRanks[k] : 1;
                bool isUlt = sk.ultimate || k == 3;
                float yMax = 0.835f - k * 0.208f;
                float yMin = yMax - 0.192f;

                var card = GameUIKit.MakeStyledPanel("SkillCard_" + k, ContentRoot,
                    isUlt ? UIPanelStyle.Ornate : UIPanelStyle.Standard,
                    new Vector2(0f, yMin), new Vector2(1f, yMax), Vector2.zero, Vector2.zero);

                var icFrame = GameUIKit.MakeStyledPanel("IcFrame", card.transform, UIPanelStyle.Inventory,
                    new Vector2(0.015f, 0.12f), new Vector2(0.115f, 0.88f), Vector2.zero, Vector2.zero);
                GameUIKit.MakeIcon("SkIc", icFrame.transform, GameUIKit.GetSkillIcon(sk),
                    new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f), Vector2.zero, Vector2.zero);

                float mult = 1f + 0.15f * (rank - 1);
                GameUIKit.MakeText("SkTitle", card.transform,
                    $"[{hotkeys[k]}] {sk.name}   •   <color=#F8DC85>Cấp {rank}/5</color>",
                    14, FontStyle.Bold, isUlt ? GameUIKit.ColGoldBright : sk.color, TextAnchor.MiddleLeft,
                    new Vector2(0.135f, 0.56f), new Vector2(0.77f, 0.86f), Vector2.zero, Vector2.zero);

                GameUIKit.MakeText("SkDesc", card.transform,
                    $"{sk.desc}\n<color=#BDA685>Hồi chiêu: {sk.cooldown:0.#}s   |   Mana: {sk.mana:0} MP   |   Sát thương / Hiệu quả: {(sk.power * mult * 100f):0}% ATK</color>",
                    12, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.135f, 0.23f), new Vector2(0.77f, 0.56f), Vector2.zero, Vector2.zero);

                var prog = GameUIKit.MakeBar("RankProg", card.transform, isUlt ? GameUIKit.ColGold : new Color(0.54f, 0.28f, 0.84f),
                    new Vector2(0.135f, 0.09f), new Vector2(0.75f, 0.21f), Vector2.zero, Vector2.zero, 10);
                GameUIKit.SetBarRatio(prog.fill, rank / 5f);

                bool canUp = p.skillPoints > 0 && rank < 5;
                UIButtonStyle style = rank >= 5 ? UIButtonStyle.Selected : (canUp ? UIButtonStyle.Primary : UIButtonStyle.Disabled);
                string lbl = rank >= 5 ? "ĐÃ TỐI ĐA" : "NÂNG CẤP\n(+15% Uy lực)";
                var btn = GameUIKit.MakeStyledButton("UpBtn_" + k, card.transform, lbl, 12, style,
                    new Vector2(0.79f, 0.16f), new Vector2(0.98f, 0.84f), Vector2.zero, Vector2.zero, () =>
                    {
                        if (GameSession.I.SpendSkillPoint(ki))
                        {
                            GameAudio.I?.PlaySfx(GameSfx.LevelUp, 0.8f);
                            hero?.RecalculateStats(false);
                            OnChanged?.Invoke();
                            Rebuild();
                        }
                    });
                btn.interactable = canUp;
            }
        }
    }
}
