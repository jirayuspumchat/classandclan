using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// การ์ดช่วงวางแผนอนาคต: เลือกอาชีพในฝัน · สมัคร TCAS รอบ 1-4 · ประกาศผล · วันสอบกลาง · เลือกทางอื่นหลังจบ
    /// ตรรกะอยู่ใน FutureSystem ไฟล์นี้ทำหน้าจอล้วนๆ
    /// </summary>
    public sealed class FutureArena
    {
        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        readonly GameState _state;
        readonly VisualElement _card;
        readonly Action _onClose;
        readonly FutureSystem.Stage _stage;
        FutureState F => _state.future;

        public FutureArena(GameState state, VisualElement card, Action onClose)
        {
            _state = state;
            _card = card;
            _onClose = onClose;
            _stage = FutureSystem.Pending(state);
            FutureSystem.Ensure(state);
        }

        public bool Start()
        {
            if (_stage == null) return false;
            if (_stage.Round >= 0 && !_stage.Result && F.dream.Length == 0)
            {
                ShowDream(() => Start());
                return true;
            }
            if (SeniorSystem.IsSenior(_stage.Id)) { ShowStory(); return true; }
            switch (_stage.Id)
            {
                case "dream": ShowDream(() => Finish()); break;
                case "exam": ShowExamIntro(); break;
                case "prep": case "prep2": ShowPrep(); break;
                case "interview": case "interview2": ShowInterviewIntro(); break;
                case "friends": ShowFriends(0); break;
                case "party": ShowParty(); break;
                case "tcas1": case "tcas2": ShowApply(); break;
                case "tcas3": ShowApply3(); break;
                case "tcas4": ShowApply4(); break;
                default: ShowResultRound(); break;
            }
            return true;
        }

        void Finish()
        {
            FutureSystem.Done(_state, _stage.Id);
            _onClose?.Invoke();
        }

        // ---------- โครงหน้า ----------

        (VisualElement body, Action<VisualElement> setCta) Shell(string emoji, string title, string sub)
        {
            _card.Clear();
            var body = Box("sv-body");
            var head = Box("sv-head");
            head.Add(EmojiLabel(emoji, "sv-emoji"));
            var col = Box("sv-head-col");
            col.Add(Text(Loc.Get("game.fut.eyebrow"), "sv-eyebrow", "medium"));
            col.Add(Text(title, "sv-title", "bold"));
            head.Add(col);
            body.Add(head);
            if (!string.IsNullOrEmpty(sub)) body.Add(Text(sub, "sv-story"));
            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("sv-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(sc);
            sc.Add(body);
            _card.Add(sc);
            return (body, cta => body.Add(cta));
        }

        VisualElement Cta(string label, Action action, bool enabled = true, string tone = null)
        {
            var go = Box("st-modal-cta");
            if (!enabled) go.AddToClassList("disabled");
            if (tone != null) go.AddToClassList(tone);
            go.Add(Text(label, "st-modal-cta-label", "bold"));
            if (enabled) Tap(go, action, SfxId.Positive);
            return go;
        }

        static VisualElement Chip(string text, string tone = null)
        {
            var c = Text(text, "cv-chip", "medium");
            if (tone != null) c.AddToClassList(tone);
            return c;
        }

        string CareerName(string id) => Loc.Get("game.fut.career." + id + ".name");
        string UniName(int u) => Loc.Get("game.fut.uni." + u);

        // ---------- เลือกอาชีพในฝัน ----------

        void ShowDream(Action next)
        {
            var (body, _) = Shell("🎯", Loc.Get("game.fut.stage.dream"), Loc.Get("game.fut.stage.dream.intro"));
            string sel = F.dream.Length > 0 ? F.dream : "";
            var rows = new Dictionary<string, VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                foreach (var kv in rows) kv.Value.EnableInClassList("sel", kv.Key == sel);
                if (cta != null) cta.EnableInClassList("disabled", sel.Length == 0);
            }
            foreach (var c in FutureSystem.Careers)
            {
                string id = c.Id;
                var row = Box("fu-career");
                row.Add(EmojiLabel(c.Emoji, "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(CareerName(id), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.career." + id + ".desc"), "fu-career-desc"));
                row.Add(col);
                rows[id] = row;
                Tap(row, () => { sel = id; Sync(); }, SfxId.Select);
                body.Add(row);
            }
            cta = Cta(Loc.Get("game.fut.confirm"), () =>
            {
                if (sel.Length == 0) return;
                FutureSystem.SetDream(_state, sel);
                next();
            });
            body.Add(cta);
            Sync();
        }

        // ---------- สมัครรอบ 1 / 2 ----------

        VisualElement UniRow(int round, int u, Func<bool> selected, Action tap, string badge = null)
        {
            var row = Box("fu-uni");
            row.EnableInClassList("sel", selected());
            var tier = Box("fu-tier", "t" + FutureSystem.TierOf(u));
            tier.Add(Text(badge ?? FutureSystem.TierOf(u).ToString(), "fu-tier-txt", "bold"));
            row.Add(tier);
            var col = Box("fu-mid");
            col.Add(Text(UniName(u), "fu-uni-name", "bold"));
            col.Add(Text(Loc.Get("game.fut.tier." + FutureSystem.TierOf(u)), "fu-uni-sub"));
            row.Add(col);
            int band = FutureSystem.ChanceBand(_state, round, u);
            row.Add(Chip(Loc.Get("game.fut.chance." + band), band == 2 ? "good" : band == 1 ? "accent" : "warn"));
            Tap(row, tap, SfxId.Select);
            return row;
        }

        VisualElement StrengthCard(int round)
        {
            var card = Box("cv-card");
            card.Add(Text(Loc.Get("game.fut.round." + (round + 1) + ".desc"), "cv-sub"));
            var chips = Box("cv-chips");
            chips.Add(Chip(Loc.Format("game.fut.you.port", FutureSystem.Portfolio(_state)), "accent"));
            chips.Add(Chip(Loc.Format("game.fut.you.gpax", FutureSystem.GpaxScore(_state))));
            if (F.exam >= 0) chips.Add(Chip(Loc.Format("game.fut.you.exam", F.exam)));
            card.Add(chips);
            return card;
        }

        void ShowApply()
        {
            int round = _stage.Round;
            var (body, _) = Shell(_stage.Emoji, Loc.Get("game.fut.stage." + _stage.Id), Loc.Get("game.fut.stage." + _stage.Id + ".intro"));
            body.Add(StrengthCard(round));
            int sel = -1;
            var rows = new List<VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                for (int i = 0; i < rows.Count; i++) rows[i].EnableInClassList("sel", i == sel);
                cta?.EnableInClassList("disabled", sel < 0);
            }
            for (int u = 0; u < FutureSystem.UniCount; u++)
            {
                int uu = u;
                var row = UniRow(round, u, () => false, () => { sel = uu; Sync(); });
                rows.Add(row);
                body.Add(row);
            }
            cta = Cta(Loc.Get("game.fut.apply"), () =>
            {
                if (sel < 0) return;
                FutureSystem.Apply(_state, round, sel);
                ShowSent(round);
            });
            body.Add(cta);
            Sync();
        }

        void ShowSent(int round)
        {
            var (body, _) = Shell("💌", Loc.Get("game.fut.sent"), Loc.Format("game.fut.sent.sub", UniName(F.pick[round])));
            body.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
        }

        // ---------- รอบ 3: เลือก 3 อันดับ ----------

        void ShowApply3()
        {
            var (body, _) = Shell(_stage.Emoji, Loc.Get("game.fut.stage.tcas3"), Loc.Get("game.fut.stage.tcas3.intro"));
            body.Add(StrengthCard(2));
            var order = new List<int>();
            var rows = new List<VisualElement>();
            var badges = new List<Label>();
            VisualElement cta = null;
            void Sync()
            {
                for (int u = 0; u < rows.Count; u++)
                {
                    int idx = order.IndexOf(u);
                    rows[u].EnableInClassList("sel", idx >= 0);
                    badges[u].text = idx >= 0 ? (idx + 1).ToString() : FutureSystem.TierOf(u).ToString();
                }
                cta?.EnableInClassList("disabled", order.Count == 0);
            }
            for (int u = 0; u < FutureSystem.UniCount; u++)
            {
                int uu = u;
                var row = UniRow(2, u, () => false, () =>
                {
                    if (order.Contains(uu)) order.Remove(uu);
                    else if (order.Count < 3) order.Add(uu);
                    Sync();
                });
                badges.Add(row.Q<Label>(className: "fu-tier-txt"));
                rows.Add(row);
                body.Add(row);
            }
            body.Add(Text(Loc.Get("game.fut.rank3.hint"), "cv-sub"));
            cta = Cta(Loc.Get("game.fut.apply"), () =>
            {
                if (order.Count == 0) return;
                FutureSystem.ApplyRank3(_state, order.ToArray());
                ShowSent(2);
            });
            body.Add(cta);
            Sync();
        }

        // ---------- รอบ 4 + ทางเลือกอื่น ----------

        void ShowApply4()
        {
            var (body, _) = Shell(_stage.Emoji, Loc.Get("game.fut.stage.tcas4"), Loc.Get("game.fut.stage.tcas4.intro"));
            body.Add(StrengthCard(3));
            int selUni = -1;
            string selPath = "";
            var uniRows = new List<VisualElement>();
            var pathRows = new Dictionary<string, VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                for (int i = 0; i < uniRows.Count; i++) uniRows[i].EnableInClassList("sel", i == selUni);
                foreach (var kv in pathRows) kv.Value.EnableInClassList("sel", kv.Key == selPath);
                cta?.EnableInClassList("disabled", selUni < 0 && selPath.Length == 0);
            }
            body.Add(Text(Loc.Get("game.fut.sec.direct"), "cv-h3", "bold"));
            for (int u = 0; u < FutureSystem.UniCount; u++)
            {
                int uu = u;
                var row = UniRow(3, u, () => false, () => { selUni = uu; selPath = ""; Sync(); });
                uniRows.Add(row);
                body.Add(row);
            }
            body.Add(Text(Loc.Get("game.fut.sec.other"), "cv-h3", "bold"));
            foreach (var p in FutureSystem.Paths)
            {
                string pid = p;
                bool open = FutureSystem.PathOpen(_state, pid);
                var row = Box("fu-career");
                row.Add(EmojiLabel(PathEmoji(pid), "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.path." + pid), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.path." + pid + (open ? ".desc" : ".locked")), "fu-career-desc"));
                row.Add(col);
                if (!open) row.AddToClassList("locked");
                else Tap(row, () => { selPath = pid; selUni = -1; Sync(); }, SfxId.Select);
                pathRows[pid] = row;
                body.Add(row);
            }
            cta = Cta(Loc.Get("game.fut.apply"), () =>
            {
                if (selUni >= 0)
                {
                    FutureSystem.Apply(_state, 3, selUni);
                    ShowResultRound();
                }
                else if (selPath.Length > 0)
                {
                    FutureSystem.ChoosePath(_state, selPath);
                    ShowPathDone();
                }
            });
            body.Add(cta);
            Sync();
        }

        public static string PathEmoji(string p)
        {
            switch (p)
            {
                case "gap": return "🔄";
                case "work": return "🎒";
                case "biz": return "🏪";
                case "abroad": return "✈";
                default: return "🎓";
            }
        }

        void ShowPathDone()
        {
            var (body, _) = Shell(PathEmoji(F.path), Loc.Get("game.fut.path." + F.path), Loc.Get("game.fut.path." + F.path + ".done"));
            body.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
        }

        // ---------- ประกาศผล ----------

        void ShowResultRound()
        {
            int round = _stage.Round;
            FutureSystem.ResolveRound(_state, round);
            int res = F.result[round];
            string stageTitle = Loc.Get("game.fut.round." + (round + 1));
            if (res == 1)
            {
                int u = F.offer[round];
                SfxPlayer.Play(SfxId.Victory);
                var (body, _) = Shell("🎉", stageTitle, Loc.Get("game.fut.result.pass"));
                var big = Box("fu-offer");
                big.Add(EmojiLabel("🎓", "fu-offer-emoji"));
                big.Add(Text(UniName(u), "fu-offer-name", "bold"));
                big.Add(Text(Loc.Format("game.fut.offer.sub", Loc.Get("game.fut.career." + F.dream + ".fac")), "fu-offer-sub"));
                body.Add(big);
                body.Add(Cta(Loc.Get("game.fut.accept"), () =>
                {
                    int gap = FutureSystem.AidGap(_state, u);
                    if (gap > 0) { ShowAid(round, u, gap); return; }
                    FutureSystem.Accept(_state, round);
                    ShowAccepted();
                }));
                body.Add(Text(Loc.Get("game.fut.decline.hint"), "cv-sub"));
                body.Add(Cta(Loc.Get("game.fut.decline"), () =>
                {
                    FutureSystem.Decline(_state, round);
                    if (round == 3) ShowApply4Fallback(); else Finish();
                }, true, "secondary"));
            }
            else
            {
                SfxPlayer.Play(SfxId.FailEnding);
                var (body, _) = Shell("🥀", stageTitle, Loc.Get("game.fut.result.fail"));
                body.Add(Text(Loc.Get(round == 3 ? "game.fut.result.fail4" : "game.fut.result.fail_more"), "sv-story"));
                body.Add(Cta(Loc.Get("game.sev.continue"), () =>
                {
                    if (round == 3) ShowApply4Fallback(); else Finish();
                }));
            }
        }

        void ShowAccepted()
        {
            var (body, _) = Shell("🎓", Loc.Get("game.fut.accepted"), Loc.Format("game.fut.accepted.sub", UniName(F.placed), Loc.Get("game.fut.career." + F.dream + ".fac")));
            body.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
        }

        /// <summary>รอบสุดท้ายไม่ติดหรือสละสิทธิ์: ต้องเลือกทางต่อไป</summary>
        void ShowApply4Fallback()
        {
            var (body, _) = Shell("🧭", Loc.Get("game.fut.sec.other"), Loc.Get("game.fut.fallback.intro"));
            string sel = "";
            var rows = new Dictionary<string, VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                foreach (var kv in rows) kv.Value.EnableInClassList("sel", kv.Key == sel);
                cta?.EnableInClassList("disabled", sel.Length == 0);
            }
            foreach (var p in FutureSystem.Paths)
            {
                string pid = p;
                bool open = FutureSystem.PathOpen(_state, pid);
                var row = Box("fu-career");
                row.Add(EmojiLabel(PathEmoji(pid), "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.path." + pid), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.path." + pid + (open ? ".desc" : ".locked")), "fu-career-desc"));
                row.Add(col);
                if (!open) row.AddToClassList("locked");
                else Tap(row, () => { sel = pid; Sync(); }, SfxId.Select);
                rows[pid] = row;
                body.Add(row);
            }
            cta = Cta(Loc.Get("game.fut.confirm"), () =>
            {
                if (sel.Length == 0) return;
                FutureSystem.ChoosePath(_state, sel);
                ShowPathDone();
            });
            body.Add(cta);
            Sync();
        }


        // ---------- ทุนและค่าเทอม ----------

        void ShowAid(int round, int u, int gap)
        {
            var (body, _) = Shell("🪙", Loc.Get("game.fut.aid.title"), Loc.Format("game.fut.aid.intro", UniName(u), gap));
            string sel = "";
            var rows = new Dictionary<string, VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                foreach (var kv in rows) kv.Value.EnableInClassList("sel", kv.Key == sel);
                cta?.EnableInClassList("disabled", sel.Length == 0);
            }
            foreach (var kind in new[] { "scholar", "loan", "family" })
            {
                string k = kind;
                bool open = k != "family" || gap <= 1;
                var row = Box("fu-career");
                row.Add(EmojiLabel(k == "scholar" ? "🏆" : k == "loan" ? "📝" : "🏠", "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.aid." + k), "fu-career-name", "bold"));
                string desc = k == "scholar" ? Loc.Format("game.fut.aid.scholar.desc", FutureSystem.ScholarChance(_state))
                    : Loc.Get("game.fut.aid." + k + (open ? ".desc" : ".locked"));
                col.Add(Text(desc, "fu-career-desc"));
                row.Add(col);
                if (!open) row.AddToClassList("locked");
                else Tap(row, () => { sel = k; Sync(); }, SfxId.Select);
                rows[k] = row;
                body.Add(row);
            }
            cta = Cta(Loc.Get("game.fut.confirm"), () =>
            {
                if (sel.Length == 0) return;
                string aid = sel;
                bool failedScholar = false;
                if (sel == "scholar")
                {
                    if (FutureSystem.RollScholarship(_state)) aid = "scholar";
                    else { aid = "loan"; failedScholar = true; }
                }
                FutureSystem.Accept(_state, round, aid);
                ShowAidResult(aid, failedScholar);
            });
            body.Add(cta);
            Sync();
        }

        void ShowAidResult(string aid, bool failedScholar)
        {
            var (body, _) = Shell("🪙", Loc.Get("game.fut.aid." + aid), Loc.Get(failedScholar ? "game.fut.aid.scholar_fail" : "game.fut.aid." + aid + ".done"));
            body.Add(Cta(Loc.Get("game.sev.continue"), ShowAccepted));
        }

        // ---------- ติวและเตรียมสอบ ----------

        static string PrepEmoji(string k) => k == "tutor" ? "📚" : k == "port" ? "🎨" : k == "interview" ? "🎤" : "😴";

        void ShowPrep()
        {
            var (body, _) = Shell(_stage.Emoji, Loc.Get("game.fut.stage." + _stage.Id), Loc.Get("game.fut.prep.intro"));
            string sel = "";
            var rows = new Dictionary<string, VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                foreach (var kv in rows) kv.Value.EnableInClassList("sel", kv.Key == sel);
                cta?.EnableInClassList("disabled", sel.Length == 0);
            }
            foreach (var kind in FutureSystem.PrepKinds)
            {
                string k = kind;
                var row = Box("fu-career");
                row.Add(EmojiLabel(PrepEmoji(k), "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.prep." + k), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.prep." + k + ".desc"), "fu-career-desc"));
                row.Add(col);
                rows[k] = row;
                Tap(row, () => { sel = k; Sync(); }, SfxId.Select);
                body.Add(row);
            }
            cta = Cta(Loc.Get("game.fut.confirm"), () =>
            {
                if (sel.Length == 0) return;
                FutureSystem.ApplyPrep(_state, sel);
                var (b2, _) = Shell(PrepEmoji(sel), Loc.Get("game.fut.prep." + sel), Loc.Get("game.fut.prep." + sel + ".done"));
                b2.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
            });
            body.Add(cta);
            Sync();
        }

        // ---------- สัมภาษณ์ (รอบ Portfolio และรอบโควตา) ----------

        bool IvSecond => _stage.Id == "interview2";
        int IvUni => IvSecond ? F.pick[1] : F.pick[0];

        void ShowInterviewIntro()
        {
            var career = FutureSystem.MyCareer(_state);
            string sub = Loc.Format("game.fut.iv.scene", UniName(Mathf.Max(0, IvUni)), CareerName(career.Id));
            var (body, _) = Shell("🎤", Loc.Get("game.fut.stage." + _stage.Id), sub);
            var panel = Box("gb-person");
            panel.Add(EmojiLabel("🏛", "fu-career-emoji"));
            var col = Box("gb-year-col");
            col.Add(Text(Loc.Get("game.fut.iv.panel"), "gb-person-name", "bold"));
            col.Add(Text(Loc.Get("game.fut.iv.panel.sub"), "gb-note"));
            panel.Add(col);
            body.Add(panel);
            var chips = Box("cv-chips");
            chips.Add(Chip(Loc.Format("game.fut.you.port", FutureSystem.Portfolio(_state)), "accent"));
            body.Add(chips);
            body.Add(Cta(Loc.Get("game.fut.iv.start"), () => ShowQuestion(0, new int[FutureSystem.InterviewQuestions])));
        }

        void ShowQuestion(int q, int[] kinds)
        {
            var career = FutureSystem.MyCareer(_state);
            string prompt = Loc.Format("game.fut.iv.q" + (q + 1), CareerName(career.Id), UniName(Mathf.Max(0, IvUni)));
            var (body, _) = Shell("🎤", Loc.Format("game.fut.iv.qn", q + 1, FutureSystem.InterviewQuestions), null);
            var bubble = Box("gb-person");
            bubble.Add(EmojiLabel(q % 2 == 0 ? "🎓" : "🏫", "fu-career-emoji"));
            var said = Box("gb-year-col");
            said.Add(Text(Loc.Get(q % 2 == 0 ? "game.fut.iv.who.0" : "game.fut.iv.who.1"), "gb-note"));
            said.Add(Text(prompt, "gb-person-name", "bold"));
            bubble.Add(said);
            body.Add(bubble);
            body.Add(Text(Loc.Get("game.fut.iv.answer"), "cv-h3", "bold"));
            var order = FutureSystem.IvOrder(_state, q, IvSecond);
            foreach (int kind in order)
            {
                int k = kind;
                var row = Box("fu-career");
                row.Add(EmojiLabel("💬", "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Format("game.fut.iv.q" + (q + 1) + ".o" + k, CareerName(career.Id), UniName(Mathf.Max(0, IvUni))), "fu-career-name", "bold"));
                row.Add(col);
                Tap(row, () =>
                {
                    kinds[q] = k;
                    ShowReaction(q, kinds);
                }, SfxId.Select);
                body.Add(row);
            }
        }

        void ShowReaction(int q, int[] kinds)
        {
            int kind = kinds[q];
            int score = FutureSystem.AnswerScore(_state, q, kind, IvSecond);
            bool caught = kind == FutureSystem.KindBluff && FutureSystem.BluffCaught(_state, q, IvSecond);
            string band = caught ? "caught" : score >= 65 ? "good" : score >= 42 ? "ok" : "bad";
            SfxPlayer.Play(score >= 42 ? SfxId.Positive : SfxId.FailEnding);
            var (body, _) = Shell("🎤", Loc.Format("game.fut.iv.qn", q + 1, FutureSystem.InterviewQuestions), null);
            var react = Box("gb-person");
            react.Add(EmojiLabel(band == "good" ? "⭐" : band == "ok" ? "💬" : band == "caught" ? "🔍" : "🥀", "fu-career-emoji"));
            var col = Box("gb-year-col");
            col.Add(Text(Loc.Get("game.fut.iv.react." + band + "." + ((q + (IvSecond ? 1 : 0)) % 2)), "gb-person-name", "bold"));
            react.Add(col);
            body.Add(react);
            bool last = q + 1 >= FutureSystem.InterviewQuestions;
            body.Add(Cta(Loc.Get(last ? "game.fut.iv.finish" : "game.fut.iv.next"), () =>
            {
                if (!last) ShowQuestion(q + 1, kinds);
                else ShowInterviewResult(FutureSystem.TakeInterview(_state, kinds, IvSecond), kinds);
            }));
        }

        void ShowInterviewResult(int score, int[] kinds)
        {
            SfxPlayer.Play(score >= 45 ? SfxId.Victory : SfxId.FailEnding);
            var (body, _) = Shell("🎤", Loc.Get("game.fut.stage." + _stage.Id), null);
            body.Add(Text(Loc.Format("game.fut.iv.score", score), "sv-grade", "bold"));
            var dots = Box("cv-chips");
            for (int q = 0; q < FutureSystem.InterviewQuestions; q++)
            {
                int a = FutureSystem.AnswerScore(_state, q, kinds[q], IvSecond);
                dots.Add(Chip(Loc.Format(a >= 65 ? "game.fut.iv.dot.good" : a >= 42 ? "game.fut.iv.dot.ok" : "game.fut.iv.dot.bad", q + 1), a >= 65 ? "accent" : null));
            }
            body.Add(dots);
            body.Add(Text(Loc.Get(score >= 70 ? "game.fut.iv.good" : score >= 45 ? "game.fut.iv.ok" : "game.fut.iv.bad"), "sv-story"));
            body.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
        }

        // ---------- เพื่อนสนิทวันประกาศผล ----------

        void ShowFriends(int i)
        {
            FutureSystem.ComputeFriends(_state);
            if (i >= F.fates.Count) { Finish(); return; }
            var fate = F.fates[i];
            var s = _state.world.students[fate.id];
            string nick = GameText.Nick(s);
            string uni = fate.uni >= 0 ? UniName(fate.uni) : Loc.Get("game.fut.fr.nowhere");
            var (body, _) = Shell("🎁", Fmt2("game.fut.stage.friends", nick), Loc.Format("game.fut.fr.scene." + fate.scene, nick, uni));
            var row = Box("gb-person");
            row.Add(GraduationBook.Face(_state, s));
            var col = Box("gb-year-col");
            col.Add(Text(nick, "gb-person-name", "bold"));
            col.Add(Text(Loc.Format("game.fut.fr.res", uni), "gb-note"));
            row.Add(col);
            body.Add(row);
            body.Add(Text(Loc.Get("game.fut.fr.ask"), "cv-h3", "bold"));
            for (int r = 0; r < 3; r++)
            {
                int reaction = r;
                var opt = Box("fu-career");
                opt.Add(EmojiLabel(r == 0 ? "🎁" : r == 1 ? "💌" : "💭", "fu-career-emoji"));
                var oc = Box("fu-mid");
                oc.Add(Text(Loc.Get("game.fut.fr.r" + r), "fu-career-name", "bold"));
                oc.Add(Text(Loc.Get("game.fut.fr.r" + r + ".desc"), "fu-career-desc"));
                opt.Add(oc);
                Tap(opt, () =>
                {
                    FutureSystem.ReactFriend(_state, i, reaction);
                    ShowFriends(i + 1);
                }, SfxId.Positive);
                body.Add(opt);
            }
        }

        static string Fmt2(string key, string a) => Loc.Format("game.fut.fr.title", a);

        // ---------- เหตุการณ์ประจำปี ม.6 ----------

        void ShowStoryResult(string id, int choice, int mockPerf)
        {
            var (b2, _) = Shell(_stage.Emoji, Loc.Get("game.fut.stage." + id), Loc.Get("game.sn." + id + ".r" + choice));
            if (mockPerf >= 0) b2.Add(Text(Loc.Format("game.sn.mock.score", mockPerf), "sv-grade", "bold"));
            b2.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
        }

        /// <summary>สอบจำลอง TCAS เป็นข้อสอบจริงในห้องสอบ: เลือกท่าทีก่อนสอบแล้วมีผลต่อแต้มสมาธิและตัวเลือกที่ถูกตัดให้</summary>
        void ShowMockExam(string id, int choice)
        {
            var session = TcasExam.Build(_state, true, choice == 2 ? 1 : 0, choice == 0 ? 1 : 0, id == "sn_mock2" ? 1 : 0);
            if (session.Challenges.Count == 0)
            {
                SeniorSystem.MockResult(_state, 50);
                ShowStoryResult(id, choice, -1);
                return;
            }
            int perfOut = 0;
            _card.Clear();
            var arena = new ExamArena(_state, _card, session,
                (correct, total) =>
                {
                    perfOut = FutureSystem.TcasPerf(_state, correct, total);
                    SeniorSystem.MockResult(_state, perfOut);
                    return Mathf.Clamp(Mathf.RoundToInt(perfOut / 5f), 0, 20);
                },
                () => ShowStoryResult(id, choice, perfOut));
            arena.TcasMode = true;
            arena.TitleOverride = Loc.Get("game.fut.stage." + id);
            arena.Start();
        }

        void ShowStory()
        {
            string id = _stage.Id;
            var (body, _) = Shell(_stage.Emoji, Loc.Get("game.fut.stage." + id), Loc.Get("game.sn." + id + ".body"));
            body.Add(Text(Loc.Get("game.sn.ask"), "cv-h3", "bold"));
            for (int c = 0; c < SeniorSystem.ChoiceCount(id); c++)
            {
                int choice = c;
                var opt = Box("fu-career");
                opt.Add(EmojiLabel(choice == 0 ? "⭐" : choice == 1 ? "🧭" : choice == 2 ? "🌱" : "😴", "fu-career-emoji"));
                var oc = Box("fu-mid");
                oc.Add(Text(Loc.Get("game.sn." + id + ".c" + choice), "fu-career-name", "bold"));
                opt.Add(oc);
                Tap(opt, () =>
                {
                    SeniorSystem.Choose(_state, id, choice);
                    if (SeniorSystem.IsMock(id) && choice != SeniorSystem.SkipChoice) { ShowMockExam(id, choice); return; }
                    ShowStoryResult(id, choice, -1);
                }, SfxId.Positive);
                body.Add(opt);
            }
        }

        // ---------- ปาร์ตี้วันสุดท้าย ----------

        static string ActEmoji(string a) => a == "shirt" ? "🎁" : a == "photo" ? "🎬" : a == "teacher" ? "🏫" : "💌";

        void ShowParty()
        {
            var (body, _) = Shell("🎓", Loc.Get("game.fut.stage.party"), Loc.Get("game.fut.stage.party.intro"));
            var picked = new List<string>();
            var rows = new Dictionary<string, VisualElement>();
            VisualElement cta = null;
            void Sync()
            {
                foreach (var kv in rows) kv.Value.EnableInClassList("sel", picked.Contains(kv.Key));
                cta?.EnableInClassList("disabled", picked.Count == 0);
            }
            foreach (var act in FutureSystem.PartyActs)
            {
                string a = act;
                var row = Box("fu-career");
                row.Add(EmojiLabel(ActEmoji(a), "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.act." + a), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.act." + a + ".desc"), "fu-career-desc"));
                row.Add(col);
                rows[a] = row;
                Tap(row, () =>
                {
                    if (picked.Contains(a)) picked.Remove(a);
                    else if (picked.Count < 2) picked.Add(a);
                    Sync();
                }, SfxId.Select);
                body.Add(row);
            }
            body.Add(Text(Loc.Get("game.fut.party.hint"), "cv-sub"));
            cta = Cta(Loc.Get("game.fut.confirm"), () =>
            {
                if (picked.Count == 0) return;
                FutureSystem.DoParty(_state, picked);
                SfxPlayer.Play(SfxId.CameraShutter);
                var (b2, _) = Shell("🎓", Loc.Get("game.fut.party.done_title"), Loc.Get("game.fut.party.done"));
                b2.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
            });
            body.Add(cta);
            Sync();
        }

        // ---------- วันสอบกลาง (TGAT / TPAT / A-Level) ----------

        void ShowExamIntro()
        {
            var (body, _) = Shell("🧮", Loc.Get("game.fut.stage.exam"), Loc.Get("game.fut.stage.exam.intro"));
            body.Add(StrengthCard(2));
            if (F.placed >= 0)
            {
                // ยืนยันสิทธิ์ที่เรียนไปแล้ว: สอบวันนี้ไม่กระทบผล จะลองฝีมือหรือข้ามก็ได้
                body.Add(Text(Loc.Get("game.fut.exam.placed_note"), "cv-sub"));
                body.Add(Cta(Loc.Get("game.fut.exam.start"), ShowExamGame));
                body.Add(Cta(Loc.Get("game.fut.exam.skip"), () => { FutureSystem.TakeExam(_state, FutureSystem.AutoExamPerf(_state)); Finish(); }, true, "secondary"));
                return;
            }
            body.Add(Cta(Loc.Get("game.fut.exam.start"), ShowExamGame));
        }

        void ShowExamGame()
        {
            var session = TcasExam.Build(_state);
            if (session.Challenges.Count == 0)
            {
                // คลังข้อสอบไม่พร้อม: ใช้มินิเกมเดิมแทน
                var (body, _) = Shell("🧮", Loc.Get("game.fut.stage.exam"), null);
                body.Add(Text(Loc.Get("game.fut.exam.play"), "sv-pick", "bold"));
                int power = Mathf.Clamp(_state.player.study / 2, 0, 50);
                body.Add(SchoolEventGames.Build(SchoolEventGames.KSeq, power, perf =>
                {
                    FutureSystem.TakeExam(_state, perf);
                    ShowExamResult(perf);
                }));
                return;
            }
            _card.Clear();
            var arena = new ExamArena(_state, _card, session,
                (correct, total) => FutureSystem.SubmitTcas(_state, correct, total),
                () => ShowExamResult(F.exam));
            arena.TcasMode = true;
            arena.Start();
        }

        void ShowExamResult(int perf)
        {
            SfxPlayer.Play(SfxId.Victory);
            var (body, _) = Shell("🧮", Loc.Get("game.fut.stage.exam"), null);
            body.Add(Text(Loc.Format("game.fut.exam.score", F.exam), "sv-grade", "bold"));
            body.Add(Text(Loc.Format("game.sev.grade." + SchoolEventGames.Grade(perf), perf), "sv-story"));
            body.Add(Text(Loc.Get("game.fut.exam.next"), "cv-sub"));
            body.Add(Cta(Loc.Get("game.sev.continue"), () => Finish()));
        }
    }
}
