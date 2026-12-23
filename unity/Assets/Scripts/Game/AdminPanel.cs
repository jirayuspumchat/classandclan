using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// แผงแอดมินสำหรับทดสอบ (เปิดจากเมนูตั้งค่า): เดินเวลาข้ามไปยังจุดที่ต้องการ ปรับค่าสถานะ ทักษะ เงิน เกรด
    /// และข้ามไปยังด่านอนาคต (TCAS งานปาร์ตี้ หนังสือรุ่น) โดยไม่ต้องเล่นเอง
    /// การข้ามเวลาเป็นแบบทันที (ไม่เดินเทิร์น) ด่านอนาคตที่ผ่านไปจะตัดสินให้อัตโนมัติ และสมุดพกเทอมที่ขาดจะสร้างให้
    /// </summary>
    public sealed class AdminPanel
    {
        readonly VisualElement _host;
        readonly GameState _state;
        readonly Action _refresh;
        VisualElement _scrim;
        Label _status;
        bool _toEnd;

        AdminPanel(VisualElement host, GameState state, Action refresh)
        {
            _host = host; _state = state; _refresh = refresh;
        }

        public static void Open(VisualElement host, GameState state, Action refresh)
        {
            if (host.Q("game-admin") != null) return;
            new AdminPanel(host, state, refresh).Build();
        }

        static int TurnOf(int week, int day) => (week - 1) * 3 + day;

        void Build()
        {
            _scrim = Box("ad-scrim");
            _scrim.name = "game-admin";
            var card = Box("ad-card");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            card.Add(Text(Loc.Get("game.admin.title"), "ad-title", "bold"));
            _status = Text("", "ad-status", "medium");
            card.Add(_status);

            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("ad-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(sc);

            AddTime(sc);
            AddStats(sc);
            AddFuture(sc);
            card.Add(sc);

            var close = Box("st-modal-cta");
            close.Add(Text(Loc.Get("game.admin.close"), "st-modal-cta-label", "bold"));
            Tap(close, Close);
            card.Add(close);
            _scrim.Add(card);
            Tap(_scrim, Close, SfxId.None);
            _host.Add(_scrim);
            SetStatus();
        }

        void Close()
        {
            _scrim?.RemoveFromHierarchy();
            _refresh?.Invoke();
        }

        void SetStatus(string extra = null)
        {
            var c = _state.clock;
            int year = Mathf.Max(0, (c.week - 1) / 40);
            int term = ((c.week - 1) % 40) / 20 + 1;
            string s = Loc.Format("game.admin.now", (year + 1).ToString(), term.ToString(), c.week.ToString());
            if (!string.IsNullOrEmpty(extra)) s += "  " + extra;
            _status.text = s;
        }

        // ---------- ส่วนประกอบหน้าจอ ----------

        VisualElement Section(VisualElement parent, string titleKey)
        {
            parent.Add(Text(Loc.Get(titleKey), "ad-head", "bold"));
            var wrap = Box("ad-wrap");
            parent.Add(wrap);
            return wrap;
        }

        void Btn(VisualElement wrap, string label, Action act)
        {
            var b = Box("ad-btn");
            b.Add(Text(label, "ad-btn-label", "medium"));
            Tap(b, () =>
            {
                act();
                SetStatus();
            });
            wrap.Add(b);
        }

        // ---------- เดินเวลา ----------

        void AddTime(VisualElement sc)
        {
            var w = Section(sc, "game.admin.time");
            Btn(w, Loc.Get("game.admin.week1"), () => Forward(_state.clock.Turn + 3));
            Btn(w, Loc.Get("game.admin.week5"), () => Forward(_state.clock.Turn + 15));
            Btn(w, Loc.Get("game.admin.term1"), () => Forward(_state.clock.Turn + 60));
            for (int g = 2; g <= 6; g++)
            {
                int grade = g;
                Btn(w, Loc.Format("game.admin.grade", grade.ToString()), () => Forward(TurnOf((grade - 1) * 40 + 1, 0)));
            }
            Btn(w, Loc.Get("game.admin.end"), () => { _toEnd = true; Forward(int.MaxValue); });
        }

        /// <summary>ข้ามทันทีโดยไม่เดินเทิร์น: ตั้งนาฬิกา จัดการด่านอนาคตที่ผ่านไปแล้วอัตโนมัติ และสร้างสมุดพกเทอมที่ขาด</summary>
        void Forward(int targetTurn)
        {
            var st = _state;
            if (st.player.ended || st.study.graduated) { SetStatus(Loc.Get("game.admin.over")); return; }
            if (!_toEnd && targetTurn <= st.clock.Turn) { SetStatus(Loc.Get("game.admin.back")); return; }
            int maxTurn = TurnOf(GameCatalog.TermWeeks * 12, 2);
            bool end = _toEnd || targetTurn >= maxTurn;
            _toEnd = false;
            targetTurn = end ? maxTurn : targetTurn;
            try
            {
                var study = StudyPlan.Ensure(st);
                study.pendingExamKind = 0;
                study.pendingPromotion = new PendingPromotion { active = false };
                study.clearance.active = false;
                study.unseenReportTerm = 0;
                PerfectGrades(study);
                var f = FutureSystem.Ensure(st);
                f.pendingId = "";

                int y0 = (st.clock.week - 1) / 40;
                int tw = targetTurn / 3 + 1;
                int yT = end ? 5 : (tw - 1) / 40;

                // ขึ้นชั้นจริงทีละปี (ย้ายห้อง ย้ายเพื่อน สายการเรียน) ก่อนปีที่ไปถึง
                for (int y = y0; y < yT; y++) Promote(st, study, y);

                var stages = new List<FutureSystem.Stage>(FutureSystem.Stages);
                stages.Sort((a, b) => StageTurn(a).CompareTo(StageTurn(b)));
                foreach (var sg in stages)
                {
                    if (StageTurn(sg) >= targetTurn && !end) break;
                    if (f.done.Contains(sg.Id)) continue;
                    f.pendingId = sg.Id;
                    FutureSystem.AutoResolvePending(st);
                    f.pendingId = "";
                }

                st.clock.week = targetTurn / 3 + 1;
                st.clock.day = targetTurn % 3;
                FillReports(study, (st.clock.week - 1) / GameCatalog.TermWeeks);
                PerfectGrades(study);

                if (end)
                {
                    Promote(st, study, 5);
                    study.graduated = true;
                    FutureSystem.Finalize(st);
                }
                else FutureSystem.QueueIfDue(st);
                GameSave.Save(st);
            }
            catch (Exception e) { Debug.LogException(e); }
            Close();
        }

        static void Promote(GameState st, StudyState study, int year)
        {
            st.clock.week = (year + 1) * 40;
            st.clock.day = 2;
            FillReports(study, (year + 1) * 2);
            var rep = study.reports.FindLast(r => r.term == (year + 1) * 2);
            GradePromotionSystem.PrepareAnnualPromotion(st, rep);
            GradePromotionSystem.AutoApplyPendingPromotion(st);
            study.clearance.active = false;
        }

        static int StageTurn(FutureSystem.Stage s) => TurnOf(s.Year * 40 + (s.Term - 1) * 20 + s.Week, s.Day);

        static void FillReports(StudyState study, int doneTerms)
        {
            int have = study.reports.Count;
            int gpax = have > 0 ? study.reports[have - 1].gpaxX100 : 350;
            for (int t = have + 1; t <= doneTerms; t++)
            {
                var r = new TermReport
                {
                    term = t, termInYear = (t - 1) % 2 + 1, grade = (t - 1) / 2 + 1,
                    scores = new int[8], grades = new string[8], halfCredits = new int[8], skips = new int[8], maxSkips = new int[8],
                    gradeBumped = new int[8], remedialFixed = new bool[8],
                    gpaX100 = gpax, gpaxX100 = gpax, totalScore = 600, playerRank = 40, totalStudents = 600, cleanRecord = true,
                };
                for (int i = 0; i < 8; i++) { r.scores[i] = 75; r.grades[i] = "3"; r.halfCredits[i] = 2; }
                study.reports.Add(r);
                study.totalHalfCredits += 16;
                study.totalCreditHalfPoints += 16 * gpax / 50;
            }
        }

        // ---------- ค่าสถานะ ----------

        void AddStats(VisualElement sc)
        {
            var w = Section(sc, "game.admin.stats");
            var p = _state.player;
            Btn(w, Loc.Get("game.admin.maxstat"), () =>
            {
                p.study = p.happiness = p.health = p.recognition = p.conduct = 100;
                p.energy = p.energyMax;
                p.depressed = false; p.lowHapStreak = 0; p.critHapStreak = 0;
                Saved();
            });
            Btn(w, Loc.Get("game.admin.skills"), () =>
            {
                for (int i = 0; i < p.skills.Length; i++) p.skills[i] = 100;
                Saved();
            });
            Btn(w, Loc.Get("game.admin.energy"), () => { p.energy = p.energyMax; Saved(); });
            Btn(w, Loc.Get("game.admin.money"), () => { p.money += 10000; Saved(); });
            Btn(w, Loc.Get("game.admin.study_up"), () => { p.study = Mathf.Min(100, p.study + 10); Saved(); });
            Btn(w, Loc.Get("game.admin.study_down"), () => { p.study = Mathf.Max(0, p.study - 10); Saved(); });
            Btn(w, Loc.Get("game.admin.hap_down"), () => { p.happiness = Mathf.Max(0, p.happiness - 20); Saved(); });
            Btn(w, Loc.Get("game.admin.gpax4"), () => { PerfectGrades(_state.study); Saved(); });
            Btn(w, Loc.Get("game.admin.score_full"), () => { FullTermScores(_state.study); Saved(); });
            Btn(w, Loc.Get("game.admin.gpax2"), () =>
            {
                var st = _state.study;
                foreach (var r in st.reports) { r.gpaX100 = 200; r.gpaxX100 = 200; }
                st.totalCreditHalfPoints = st.totalHalfCredits * 4;
                Saved();
            });
        }

        static void FullTermScores(StudyState st)
        {
            Fill(ref st.classScoreX10, 200); Fill(ref st.hwScoreX10, 300); Fill(ref st.projScoreX10, 100);
            Fill(ref st.midtermScore, 20); Fill(ref st.finalScore, 20);
            for (int i = 0; i < st.understanding.Length; i++) st.understanding[i] = 100;
        }

        static void Fill(ref int[] arr, int v)
        {
            int n = GameCatalog.Subjects.Length;
            if (arr == null || arr.Length != n) arr = new int[n];
            for (int i = 0; i < n; i++) arr[i] = v;
        }

        /// <summary>สมุดพกทุกเทอมเป็นเกรด 4 ทุกวิชา เคลียร์งานแก้ (0 ร มส มผ) และตั้ง GPAX 4.00</summary>
        static void PerfectGrades(StudyState st)
        {
            int n = GameCatalog.Subjects.Length;
            foreach (var r in st.reports)
            {
                r.scores = new int[n]; r.grades = new string[n]; r.halfCredits = r.halfCredits != null && r.halfCredits.Length == n ? r.halfCredits : new int[n];
                r.remedialFixed = new bool[n]; r.gradeBumped = new int[n];
                for (int i = 0; i < n; i++)
                {
                    r.scores[i] = 100; r.grades[i] = "4"; r.remedialFixed[i] = true;
                    if (r.halfCredits[i] <= 0) r.halfCredits[i] = 2;
                }
                r.gpaX100 = 400; r.gpaxX100 = 400; r.playerRank = 1; r.totalScore = 100 * n;
                r.cleanRecord = true; r.activityPass = true; r.activityFixed = true;
            }
            int hc = 0;
            foreach (var r in st.reports) foreach (var h in r.halfCredits) hc += h;
            st.totalHalfCredits = hc;
            st.totalCreditHalfPoints = hc * 8;
            st.activityPass = true;
            st.tasks.RemoveAll(t => t.kind == "redo");
            st.clearance.active = false;
            st.repeatedGrades.Clear();
        }

        void Saved()
        {
            try { GameSave.Save(_state); } catch (Exception e) { Debug.LogException(e); }
            SetStatus(Loc.Get("game.admin.done"));
        }

        // ---------- ด่านอนาคต ----------

        void AddFuture(VisualElement sc)
        {
            var w = Section(sc, "game.admin.future");
            var f = FutureSystem.Ensure(_state);
            Btn(w, Loc.Get("game.admin.dream"), () =>
            {
                var c = FutureSystem.Careers[UnityEngine.Random.Range(0, FutureSystem.Careers.Length)];
                f.dream = c.Id;
                Saved();
            });
            Btn(w, Loc.Get("game.admin.boost"), () => { f.examBoost = 12; f.portBoost = 12; f.intBoost = 12; Saved(); });
            foreach (var s in FutureSystem.Stages)
            {
                var stage = s;
                Btn(w, Loc.Get("game.fut.stage." + stage.Id), () =>
                {
                    int week = stage.Year * 40 + (stage.Term - 1) * 20 + stage.Week;
                    Forward(TurnOf(week, stage.Day));
                });
            }
        }
    }
}
