using System;
using System.Collections.Generic;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าต่างฉากหัวใจ (docs/Romances.md ข้อ 4.4): ใช้กรอบเดียวกับคำชวนและเหตุการณ์หลังกดเทิร์น
    /// คำพูดของอีกฝ่ายในกล่องเทา → ตัวเลือกทีละจังหวะ → ประโยคสรุปตัวหนา + กล่องผลแยกตามคน (ค่าความรู้สึกพิเศษไม่แสดง #277)
    /// </summary>
    public static partial class SocialModals
    {
        // ================= ป้ายทักษะที่ตัวเลือกต้องใช้ (ผู้ออกแบบเลือก 2026-12-06) =================
        // แถวป้ายเทาใต้ชื่อตัวเลือก ไอคอนเส้นของทักษะคู่ชื่อ ไม่บอกค่าทักษะ · ชื่อตัวเลือกไม่ต้องมีวงเล็บทักษะแล้ว

        static readonly Dictionary<string, string[]> ChoiceSkillMap = new Dictionary<string, string[]>
        {
            ["hos_toxic_provoke.roast_back"] = new[] { "speech", "cunning" },
            ["hos_karma_revenge.counter_scheme"] = new[] { "cunning" },
            ["inv.reason"] = new[] { "speech" },
            ["inv.deflect"] = new[] { "cunning" },
            ["inv.witnesses"] = new[] { "leadership" },
        };

        /// <summary>ทักษะที่ตัวเลือกนี้ใช้ (key = "{eventId}.{choiceId}") หรือว่าง</summary>
        public static string[] ChoiceSkills(string key) =>
            key != null && ChoiceSkillMap.TryGetValue(key, out var ids) ? ids : Array.Empty<string>();

        /// <summary>
        /// ปุ่มตัวเลือกของการ์ดตัดสินใจทุกแบบ (ผู้ออกแบบสั่ง 2026-12-11): พื้นทึบสีประจำหัวข้อ ชื่อการกระทำตัวใหญ่กึ่งกลาง ตัวขาว
        /// ไม่มีคำอธิบายย่อย · เงื่อนไขที่ต้องใช้ (พลังงาน แต้มเรียน เงิน ทักษะ) เป็นไอคอนกับจำนวนใต้ชื่อ · ทำไม่ได้ = จางลงพร้อมเหตุผลบรรทัดเล็ก
        /// tone: mint sea heart hot ink หรือ subj-{วิชา} (สีเดียวกับป้ายวิชาบนหัวการ์ด)
        /// </summary>
        public static VisualElement ChoiceButton(string title, string tone, IList<(LineIconKind icon, string amount)> costs = null,
            IEnumerable<string> skillIds = null, string blockReason = null)
        {
            var btn = Box("soc-choice-btn", "tone-" + (string.IsNullOrEmpty(tone) ? "mint" : tone));
            btn.Add(Text(title, "soc-choice-title", "bold"));
            var meta = Box("soc-choice-meta");
            if (costs != null)
                foreach (var (icon, amount) in costs)
                {
                    var c = Box("soc-choice-need");
                    c.Add(Icon(icon, "soc-choice-need-icon"));
                    c.Add(Text(amount, "soc-choice-need-txt", "bold"));
                    meta.Add(c);
                }
            foreach (var id in skillIds ?? Array.Empty<string>())
            {
                var c = Box("soc-choice-need");
                c.Add(Icon(ClubStorySystem.SkillIcon(id), "soc-choice-need-icon"));
                c.Add(Text(Loc.Get("game.cev.skill." + id), "soc-choice-need-txt", "bold"));
                meta.Add(c);
            }
            if (meta.childCount > 0) btn.Add(meta);
            if (!string.IsNullOrEmpty(blockReason))
            {
                btn.AddToClassList("disabled");
                btn.Add(Text(blockReason, "soc-choice-why"));
            }
            return btn;
        }

        /// <summary>แถวป้ายทักษะ (null ถ้าไม่ใช้ทักษะ)</summary>
        public static VisualElement SkillTagRow(IEnumerable<string> skillIds)
        {
            VisualElement row = null;
            foreach (var id in skillIds ?? Array.Empty<string>())
            {
                row = row ?? Box("soc-skill-row");
                var tag = Box("soc-skill-tag");
                tag.Add(Icon(ClubStorySystem.SkillIcon(id), "soc-skill-tag-icon"));
                tag.Add(Text(Loc.Get("game.cev.skill." + id), "soc-skill-tag-txt", "medium"));
                row.Add(tag);
            }
            return row;
        }

        /// <summary>ฉากที่เกิดตอนเดินเทิร์น (ต้องตอบ ปิดฉากหลังไม่ได้)</summary>
        public static void OpenRomanceSceneModal(VisualElement host, GameState state, Action onDone)
        {
            var sc = RomanceSystem.CurrentScene(state);
            if (sc == null) { onDone?.Invoke(); return; }
            ShowRomanceScene(host, state, sc, true, _ => onDone?.Invoke());
        }

        /// <summary>ฉากที่ผู้เล่นเริ่มเองจากการ์ดคน (บอกความในใจ · ขอเลิก · กลับมาคุยกันใหม่) ปิดกลางทางได้โดยไม่มีผล</summary>
        public static void OpenRomanceCardScene(VisualElement host, GameState state, Student s, string sceneId, Action<bool, string, bool> onDone)
        {
            var sc = RomanceSystem.NewCardScene(state, sceneId, s);
            ShowRomanceScene(host, state, sc, false, o =>
            {
                if (o != null) onDone?.Invoke(true, "", true);
            });
        }

        /// <summary>เปิดตัวให้เพื่อนรู้ (ทำทันที เซฟ แล้วคืนข้อความขึ้นบนการ์ดคน)</summary>
        public static string RomanceGoPublic(GameState state, Student s)
        {
            string msg = RomanceSystem.GoPublic(state, s);
            SaveQuiet(state);
            return msg;
        }

        static void ShowRomanceScene(VisualElement host, GameState state, RomanceScene sc, bool fromQueue, Action<RomanceSystem.SceneOutcome> onClosed)
        {
            var first = RomanceSystem.ViewOf(state, sc);
            var (scrim, _, body) = OpenCenterDialog(host, first.Title, "", first.Emoji,
                allowScrimClose: !fromQueue, forceStandalone: fromQueue);
            var scene = InteractionDialog.Mount(body.parent, state, InteractionDialog.StudentAt(state, sc.studentId),
                SceneTone.Heart, InteractionDialog.StudentAt(state, sc.otherId));
            bool finished = false;
            RomanceSystem.SceneOutcome outcome = null;
            bool reported = false;
            void Report()
            {
                if (reported) return;
                reported = true;
                onClosed?.Invoke(outcome);
            }
            scrim.RegisterCallback<DetachFromPanelEvent>(_ => Report());

            void Render()
            {
                var v = RomanceSystem.ViewOf(state, sc);
                body.Clear();
                body.scrollOffset = Vector2.zero;
                // ฉากที่เริ่มเองจากการ์ดคนบอกพลังงานที่ใช้ไว้บนสุด (ทุกจังหวะ จนกว่าจะรู้ผล)
                string cost = RomanceSystem.SceneCostLine(state, sc);
                if (cost.Length > 0) body.Add(Text(cost, "soc-page-hint"));
                var say = Box("st-quiz-box");
                say.Add(Text(v.Say, "st-quiz-q", "medium"));
                body.Add(say);
                foreach (var c in v.Choices)
                {
                    var row = ChoiceButton(c.Label, "heart", null, null, c.Block);
                    if (c.Block != null)
                    {
                        body.Add(row);
                        continue;
                    }
                    string cid = c.Id;
                    Tap(row, () =>
                    {
                        if (finished || row.panel == null) return;
                        var o = RomanceSystem.Choose(state, sc, cid);
                        if (o == null)
                        {
                            scene?.React(0);
                            Render(); // จังหวะถัดไปของฉาก
                            return;
                        }
                        finished = true;
                        outcome = o;
                        SaveQuiet(state);
                        ShowResult(o);
                    });
                    body.Add(row);
                }
            }

            void ShowResult(RomanceSystem.SceneOutcome o)
            {
                bool anyGood = o.Effects != null && o.Effects.Exists(e => e.dim != "energy" && e.delta > 0);
                if (anyGood) SfxPlayer.Play(SfxId.Sparkle);
                reported = true;
                Respond(scrim, 0, b => FillRomanceResult(b, state, o), () => onClosed?.Invoke(o), o.Effects);
            }

            Render();
        }

        static void FillRomanceResult(ScrollView body, GameState state, RomanceSystem.SceneOutcome o)
        {
            if (!string.IsNullOrEmpty(o.Headline)) body.Add(Text(o.Headline, "soc-fx-headline", "bold"));
            if (!string.IsNullOrEmpty(o.Detail))
            {
                var tale = Box("st-quiz-box");
                tale.Add(Text(o.Detail, "st-quiz-q", "medium"));
                body.Add(tale);
            }
            var items = new List<(int who, string labelKey, string word, bool up, bool good)>();
            foreach (var (who, dim, delta) in o.Effects)
            {
                if (dim == "energy")
                    items.Add((who, EnergyLabelKey, Loc.Format("game.soc.out.energy", -delta, state.player.energy), false, false));
                else if (dim == "money")
                    items.Add((who, EffectLabelKey("money"), Loc.Format("game.soc.money_baht", GameText.Number(Math.Abs(delta))), delta > 0, delta > 0));
                else
                    items.Add((who, EffectLabelKey(dim), EffectWord(dim, delta), delta > 0, delta > 0));
            }
            if (items.Count > 0) body.Add(EffectBox(state, items));
        }
    }
}
