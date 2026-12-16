using System;
using UnityEngine;

namespace AbyssGame
{
    public sealed class FullMapModalUpdater : MonoBehaviour
    {
        public Transform ContentRoot;
        public Action OnClosed;
        private float _timer;

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            _timer = 0f;
            Rebuild();
        }

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _timer = 0.6f;
                Rebuild();
            }
        }

        private void Rebuild()
        {
            if (ContentRoot == null) return;
            for (int i = ContentRoot.childCount - 1; i >= 0; i--)
                GameUIKit.SafeDestroy(ContentRoot.GetChild(i).gameObject);

            var dw = DungeonWorldBuilder.Instance;
            if (dw == null) return;

            int roomCount = Mathf.Max(1, dw.Rooms.Count);

            var left = GameUIKit.MakeStyledPanel("RoomChainBox", ContentRoot, UIPanelStyle.SkillTree,
                new Vector2(0f, 0f), new Vector2(0.56f, 1f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeText("Hdr", left.transform,
                $"TIẾN ĐỘ {roomCount} KHU VỰC HẦM NGỤC — TẦNG {GameSession.I.Profile.selectedFloor}",
                14, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -46f), new Vector2(-18f, -16f));

            int curIdx = dw.CurrentRoomIndex;
            float stepY = Mathf.Min(0.118f, 0.86f / roomCount);
            float cardH = stepY * 0.88f;

            for (int i = 0; i < dw.Rooms.Count; i++)
            {
                var r = dw.Rooms[i];
                bool isHere = (i == curIdx);
                float yMax = 0.90f - i * stepY;
                float yMin = yMax - cardH;

                UIPanelStyle rowStyle = isHere ? UIPanelStyle.Ornate : (r.cleared ? UIPanelStyle.Character : UIPanelStyle.Standard);
                Color? borderCol = isHere ? GameUIKit.ColGoldBright
                    : (r.type == RoomType.Boss ? GameUIKit.ColDanger
                    : (r.type == RoomType.Treasure ? new Color(0.95f, 0.78f, 0.28f) : (Color?)null));

                var card = GameUIKit.MakeStyledPanel("Room_" + i, left.transform, rowStyle,
                    new Vector2(0.035f, yMin), new Vector2(0.965f, yMax), Vector2.zero, Vector2.zero, null, borderCol);

                string iconKey = r.cleared ? "check_seal"
                    : (isHere ? "crossed_swords"
                    : (r.type == RoomType.Boss ? "skull_boss"
                    : (r.type == RoomType.Treasure ? "gold" : "lock_iron")));
                GameUIKit.MakeIcon("StateIc", card.transform, GameUIKit.GetIcon(iconKey),
                    new Vector2(0.02f, 0.14f), new Vector2(0.10f, 0.86f), Vector2.zero, Vector2.zero);

                string branchTag = r.isSideBranch ? " <color=#E8C872>[LỐI PHỤ]</color>" : "";
                string statusTag = r.cleared
                    ? "<color=#78E888>[ĐÃ DỌN]</color>"
                    : (isHere ? "<color=#F8DC85>[ĐANG Ở ĐÂY]</color>"
                    : (r.discovered ? "<color=#8CC6FF>[ĐÃ PHÁT HIỆN]</color>" : "<color=#94887A>[CHƯA KHÁM PHÁ]</color>"));

                string puzzleNote = (r.type == RoomType.Puzzle && r.puzzlePillars.Count > 0)
                    ? $" • Ấn: {r.puzzlePillars.Count}"
                    : "";

                GameUIKit.MakeText("Lbl", card.transform,
                    $"{r.title}{branchTag}  {statusTag}{puzzleNote}",
                    12, FontStyle.Bold, isHere ? GameUIKit.ColGoldBright : GameUIKit.ColParchment, TextAnchor.MiddleLeft,
                    new Vector2(0.12f, 0f), new Vector2(0.76f, 1f), Vector2.zero, Vector2.zero);

                if (r.cleared || r.discovered || i <= curIdx)
                {
                    Vector3 dest = r.center;
                    GameUIKit.MakeStyledButton("Tp_" + i, card.transform, "Dịch Chuyển", 11, UIButtonStyle.Secondary,
                        new Vector2(0.77f, 0.14f), new Vector2(0.975f, 0.86f), Vector2.zero, Vector2.zero, () =>
                        {
                            foreach (var h in dw.PartyUnits)
                            {
                                if (h == null) continue;
                                if (h.Controller != null) h.Controller.enabled = false;
                                h.transform.position = dest + new Vector3(UnityEngine.Random.Range(-1.8f, 1.8f), 0f, UnityEngine.Random.Range(-1.8f, 1.8f));
                                if (h.Controller != null) h.Controller.enabled = true;
                            }
                            gameObject.SetActive(false);
                            OnClosed?.Invoke();
                        });
                }
            }

            var right = GameUIKit.MakeStyledPanel("DirectorBox", ContentRoot, UIPanelStyle.Character,
                new Vector2(0.58f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeIcon("DirIc", right.transform, GameUIKit.GetIcon("crown"),
                new Vector2(0.05f, 0.88f), new Vector2(0.13f, 0.95f), Vector2.zero, Vector2.zero);

            GameUIKit.MakeText("DirHdr", right.transform,
                "PHÂN TÍCH AI ABYSS DIRECTOR",
                15, FontStyle.Bold, GameUIKit.ColGoldBright, TextAnchor.MiddleLeft,
                new Vector2(0.15f, 0.875f), new Vector2(0.95f, 0.955f), Vector2.zero, Vector2.zero);

            var dir = AbyssDirectorAI.Instance;
            float score = dir != null ? dir.PerformanceScore : 50f;
            float hpScale = dir != null ? dir.HpMultiplier : 1f;
            float dmgScale = dir != null ? dir.AtkMultiplier : 1f;
            int extraDelta = dir != null ? dir.ExtraMonsterDelta : 0;
            string dec = dir != null ? dir.LastDecision : "Đang thu thập dữ liệu chiến đấu...";

            int aliveMonsters = 0;
            foreach (var u in ActorUnit.AllUnits)
                if (u != null && u.Team == Team.Monster && !u.IsDead) aliveMonsters++;

            string info =
                $"• <color=#F8DC85>Điểm Hiệu Suất Tổ Đội (0–100):</color> {score:0.0}\n" +
                $"• <color=#F8DC85>Hệ số Sinh lực Quái vật:</color> x{hpScale:0.00}\n" +
                $"• <color=#F8DC85>Hệ số Sát thương Quái vật:</color> x{dmgScale:0.00}\n" +
                $"• <color=#F8DC85>Điều chỉnh Mật độ Quái:</color> {(extraDelta >= 0 ? "+" : "")}{extraDelta}\n" +
                $"• <color=#F8DC85>Quái vật còn sống trong khu vực:</color> {aliveMonsters}\n\n" +
                $"<color=#D9B057>PHÁN QUYẾT HIỆN TẠI:</color>\n{dec}\n\n" +
                $"<color=#F8DC85>CƠ CHẾ CHÚA TỂ 3 GIAI ĐOẠN (ABYSSAL KNIGHT):</color>\n" +
                $"• Phase 1 (100%–66% HP): Trảm kích xung kích & Quét kiếm.\n" +
                $"• Phase 2 (66%–33% HP): Triệu hồi Hộ Vệ Xương + Mưa Thiên Thạch.\n" +
                $"• Phase 3 (<33% HP): Cuồng Nộ Vực Thẳm + Sóng Hủy Diệt Toàn Sân.";

            GameUIKit.MakeText("DirBody", right.transform, info, 13, FontStyle.Normal, GameUIKit.ColParchment, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.87f), Vector2.zero, Vector2.zero);
        }
    }
}
