using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// แท็บการเรียน v4 ครบวงจร:
    /// ① พลังงานการเรียน (📘) + โซนที่นั่ง + ปุ่มดูแผนการเรียนเทอมนี้ (20 สัปดาห์ & Pre-Study) + GPAX + แบนเนอร์สอบ/เลื่อนชั้น
    /// ② หมวด "งานของคุณ": การบ้านครบทั้ง 8 วิชา (ใช่/ไม่ใช่ · 4 ตัวเลือก · ตัดสินใจ) + โครงงาน/งานกลุ่มเลือกเพื่อนร่วมทีม + งานซ่อม 0/ร/มส
    /// ③ ตารางวิชา Grid 2×4 แสดงหน่วยเรียนปัจจุบัน ความยาก 1–3 ป้ายหน่วยกิต ความถนัด (ลดแต้ม 📘) และสถานะครูสงสัย
    /// ④ คลินิกครูหลังเลิกเรียน, ขอแนวข้อสอบ, ขอผ่อนผันงาน, ห้องสอบ 8 วิชา (1–3 ข้อ + แต้มสมาธิ 🧠), สมุดพก GPA/GPAX และหน้าเลื่อนชั้นเปลี่ยนห้องสิ้นเทอม 2
    /// </summary>
    public sealed class StudyView
    {
        static string _cachedBankLang;
        static QuestionBank _cachedBank;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _cachedBankLang = null;
            _cachedBank = null;
        }

        readonly GameState _state;
        readonly VisualElement _overlayHost;
        readonly Action<Teacher> _inspectTeacher;
        readonly Action<Student> _inspectStudent;
        readonly Action<string> _toast;
        readonly Action _onStateChanged;
        readonly VisualElement _page;
        readonly ClubView _clubView;
        VisualElement _overlay;
        string _taskFilter = FilterAll;
        string _taskSort = SortDue;

        // ค่าที่แสดงอยู่ก่อน Refresh ใช้เล่นภาพเคลื่อนไหวจากค่าเก่าไปค่าใหม่ (R17)
        int _shownStudyEnergy = -1;
        readonly Dictionary<int, int> _shownFill = new Dictionary<int, int>();
        int _popSubject = -1;

        const string FilterAll = "all", FilterRemedial = "remedial", FilterHomework = "homework", FilterProject = "project";
        const string SortDue = "due", SortSubject = "subject", SortReward = "reward";

        public StudyView(
            GameState state,
            VisualElement overlayHost,
            Action<Teacher> inspectTeacher,
            Action<Student> inspectStudent,
            Action<string> toast,
            Action onStateChanged)
        {
            _state = state;
            _overlayHost = overlayHost;
            _inspectTeacher = inspectTeacher;
            _inspectStudent = inspectStudent;
            _toast = toast;
            _onStateChanged = onStateChanged;
            _page = Box("gm-page", "st-page");
            _clubView = new ClubView(state, overlayHost, inspectTeacher, inspectStudent, toast, () =>
            {
                Refresh();
                _onStateChanged?.Invoke();
            });
        }

        public VisualElement Build()
        {
            Refresh();
            return _page;
        }

        public void Refresh()
        {
            StudyPlan.Ensure(_state);
            StudyPlan.RefreshStudyEnergy(_state);
            ClubSystem.Ensure(_state);
            _page.Clear();

            var scroll = VerticalScroll("st-scroll");
            _page.Add(scroll);

            scroll.Add(BuildHeroCard());
            scroll.Add(BuildTasksSection());
            scroll.Add(_clubView.BuildStudyClubSection());
            scroll.Add(BuildSubjectsGridSection());
            scroll.Add(Box("st-end"));
        }

        public bool CloseOverlay()
        {
            if (_clubView != null && _clubView.CloseOverlay()) return true;
            if (_overlay == null) return false;
            _overlay.RemoveFromHierarchy();
            _overlay = null;
            return true;
        }

        static ScrollView VerticalScroll(params string[] classes)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            foreach (var c in classes)
                if (!string.IsNullOrEmpty(c)) scroll.AddToClassList(c);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            return scroll;
        }

        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        // ===== ภาพเคลื่อนไหวเล็กๆ ของแท็บการเรียน (R17) =====

        /// <summary>ตัวเลขนับจากค่าเก่าไปค่าใหม่ ถ้าไม่มีค่าเก่าหรือค่าเท่าเดิมจะแสดงค่าใหม่ทันที</summary>
        static void CountTo(Label label, int from, int to)
        {
            label.text = to.ToString();
            if (from < 0 || from == to) return;
            label.text = from.ToString();
            Tween.Run(label, 0.32f, Easing.OutCubic, t => label.text = Mathf.RoundToInt(Mathf.Lerp(from, to, t)).ToString());
        }

        /// <summary>แถบเลื่อนจากความกว้างเดิมไปความกว้างใหม่ (เปอร์เซ็นต์)</summary>
        static void SlideFill(VisualElement fill, int fromPct, int toPct)
        {
            toPct = Mathf.Clamp(toPct, 0, 100);
            fromPct = Mathf.Clamp(fromPct, 0, 100);
            fill.style.width = Length.Percent(fromPct);
            if (fromPct == toPct) return;
            Tween.Run(fill, 0.5f, Easing.OutCubic, t => fill.style.width = Length.Percent(Mathf.Lerp(fromPct, toPct, t)));
        }

        /// <summary>เด้งขยายแล้วกลับขนาดเดิม ใช้บอกว่าค่าบนปุ่มเพิ่งเปลี่ยน</summary>
        static void Pop(VisualElement el)
        {
            Tween.Run(el, 0.26f, t => t, t =>
            {
                float s = t < 0.4f ? Mathf.Lerp(1f, 1.14f, t / 0.4f) : Mathf.Lerp(1.14f, 1f, (t - 0.4f) / 0.6f);
                el.style.scale = new Scale(new Vector3(s, s, 1f));
            }, () => el.style.scale = StyleKeyword.Null);
        }

        static QuestionBank GetQuestionBank()
        {
            string lang = string.IsNullOrEmpty(Loc.Current) ? "th" : Loc.Current;
            if (_cachedBank != null && _cachedBankLang == lang) return _cachedBank;
            var asset = Resources.Load<TextAsset>("Data/placement_" + lang) ?? Resources.Load<TextAsset>("Data/placement_th");
            if (asset == null) return null;
            _cachedBank = QuestionBank.Parse(asset.text);
            _cachedBankLang = lang;
            return _cachedBank;
        }

        static string DifficultyStars(int diff) => diff >= 3 ? "⭐⭐⭐" : diff == 2 ? "⭐⭐" : "⭐";

        // ================= 1. การ์ดหัวหน้า: พลังงาน + ที่นั่ง + แผนการเรียนเทอมนี้ + GPAX + แบนเนอร์ =================

        VisualElement BuildHeroCard()
        {
            var st = _state.study;
            var p = _state.player;
            var b = StudyPlan.Breakdown(_state);
            bool hasPenalty = b.HappinessDelta < 0 || b.HealthDelta < 0 || b.FatigueDelta < 0;

            var card = Box("st-hero");
            card.name = "st-hero";

            // R17: แถวบนเป็นพลังงานการเรียนตัวใหญ่ (แตะดูที่มา) กับพลังงานหลักชิดขวา
            var energyRow = Box("st-energy-bar");
            var studySide = Box("st-energy-main");
            var tile = Box("st-energy-badge");
            if (hasPenalty) tile.AddToClassList("warn");
            tile.Add(Icon(LineIconKind.Book, "st-energy-badge-icon"));
            studySide.Add(tile);

            var titles = Box("st-energy-titles");
            var labelRow = Box("st-energy-label-row");
            labelRow.Add(Text(Loc.Get("game.study.energy_title"), "st-energy-label", "medium"));
            labelRow.Add(Icon(LineIconKind.Info, "st-energy-info-icon"));
            titles.Add(labelRow);
            var valRow = Box("st-energy-val-row");
            var availText = Text(b.Available.ToString(), "st-energy-val", "bold");
            if (hasPenalty) availText.AddToClassList("warn");
            CountTo(availText, _shownStudyEnergy, b.Available);
            _shownStudyEnergy = b.Available;
            valRow.Add(availText);
            valRow.Add(Text(Loc.Format("game.study.energy_of", b.TotalMax), "st-energy-max"));
            int todayClasses = StudyPlan.ClassesTodayCount(_state.clock.day);
            valRow.Add(Text(Loc.Format("game.study.today_classes", todayClasses), "st-energy-today"));
            titles.Add(valRow);
            studySide.Add(titles);
            Tap(studySide, OpenStudyEnergyPopup);
            energyRow.Add(studySide);

            var mainPill = Box("st-main-energy-pill");
            mainPill.Add(Icon(LineIconKind.Bolt, "st-main-energy-icon"));
            mainPill.Add(Text(p.energy.ToString(), "st-main-energy-text", "bold"));
            mainPill.Add(Text("/" + p.energyMax, "st-main-energy-max"));
            energyRow.Add(mainPill);
            card.Add(energyRow);

            // ที่นั่งกับเพื่อนข้างๆ รวมเป็นปุ่มเดียว แตะแล้วเปิดหน้าต่างที่นั่ง (ในนั้นมีแถวเพื่อนข้างๆ)
            var seatDef = StudyPlan.SeatOf(st.seatZone);
            var seatBtn = Box("st-seat-btn");
            seatBtn.name = "st-seat-btn";
            seatBtn.Add(Icon(LineIconKind.Seat, "st-seat-icon"));
            string seatName = Loc.Get("game.study.seat." + seatDef.Id);
            var seatmate = StudyPlan.SeatmateStudent(_state);
            string seatLabel = seatmate != null
                ? Loc.Format("game.study.seat.summary", seatName, GameText.Nick(seatmate))
                : seatName;
            seatBtn.Add(Text(seatLabel, "st-seat-label", "medium"));
            if (seatDef.StudyDelta != 0)
            {
                var delta = Text(Signed(seatDef.StudyDelta), "st-seat-delta", "bold");
                if (seatDef.StudyDelta < 0) delta.AddToClassList("minus");
                seatBtn.Add(delta);
            }
            seatBtn.Add(Icon(LineIconKind.ChevronRight, "st-seat-chev"));
            Tap(seatBtn, OpenSeatSheet);
            card.Add(seatBtn);

            if (st.clearance != null && st.clearance.active)
            {
                var clBtn = Box("st-exam-banner", "crit");
                clBtn.name = "st-open-clearance";
                var left = Box("st-report-banner-left");
                left.Add(EmojiLabel("🎓", "st-report-banner-emoji"));
                left.Add(Text(Loc.Format("game.clearance.banner", st.clearance.stageGrade, GradePromotionSystem.ClearanceTurnsLeft(_state)),
                    "st-exam-banner-title", "bold"));
                clBtn.Add(left);
                clBtn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(clBtn, OpenClearanceModal);
                card.Add(clBtn);
            }
            else if (st.pendingPromotion != null && st.pendingPromotion.active)
            {
                var promoBtn = Box("st-promo-banner");
                promoBtn.name = "st-open-promo";
                var left = Box("st-report-banner-left");
                left.Add(EmojiLabel("🏫", "st-report-banner-emoji"));
                left.Add(Text(Loc.Format("game.promo.banner", st.pendingPromotion.toGrade), "st-tutor-title", "bold"));
                promoBtn.Add(left);
                promoBtn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(promoBtn, OpenPromotionModal);
                card.Add(promoBtn);
            }
            else if (st.pendingExamKind != StudyPlan.ExamNone)
            {
                var examBtn = Box("st-exam-banner");
                examBtn.name = "st-open-exam";
                var left = Box("st-report-banner-left");
                left.Add(EmojiLabel("📝", "st-report-banner-emoji"));
                string eKey = st.pendingExamKind == StudyPlan.ExamFinal
                    ? "game.study.exam.banner_final"
                    : "game.study.exam.banner_midterm";
                left.Add(Text(Loc.Get(eKey), "st-exam-banner-title", "bold"));
                examBtn.Add(left);
                examBtn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(examBtn, OpenExamSessionModal);
                card.Add(examBtn);
            }
            else if (st.reports != null && st.reports.Count > 0)
            {
                var latest = st.reports[st.reports.Count - 1];
                var repBtn = Box("st-report-banner");
                repBtn.name = "st-open-report";
                var left = Box("st-report-banner-left");
                left.Add(EmojiLabel("🎓", "st-report-banner-emoji"));
                left.Add(Text(Loc.Format("game.report.banner_title", latest.term), "st-report-banner-title", "bold"));
                repBtn.Add(left);
                int gpax = StudyPlan.CurrentGpaxX100(_state);
                string gpaTag = gpax > 0
                    ? "GPA " + StudyPlan.FormatGpa(latest.gpaX100) + " | GPAX " + StudyPlan.FormatGpa(gpax)
                    : "GPA " + StudyPlan.FormatGpa(latest.gpaX100);
                repBtn.Add(Text(gpaTag, "st-report-banner-gpa", "bold"));
                Tap(repBtn, () => OpenReportCardModal(latest));
                card.Add(repBtn);
            }
            var clubBanner = _clubView?.BuildHeroBannerOrNull();
            if (clubBanner != null) card.Add(clubBanner);
            return card;
        }

        // ================= 2. หมวด "งานของคุณ" =================

        VisualElement BuildTasksSection()
        {
            var st = _state.study;
            var wrap = Box("st-section");

            // R17: หัวข้อ "งานของคุณ" + จำนวน ด้านขวาเป็นปุ่มเลือกวิธีเรียง (เมนูลอย #227)
            var head = Box("st-section-head", "first");
            var titleRow = Box("st-section-title-row");
            titleRow.Add(Text(Loc.Get("game.study.tasks.title"), "st-section-title", "bold"));
            if (st.tasks.Count > 0) titleRow.Add(Text(st.tasks.Count.ToString(), "st-section-count", "medium"));
            head.Add(titleRow);
            if (st.tasks.Count > 1)
            {
                var sortBtn = Box("st-sort-btn");
                sortBtn.name = "st-task-sort";
                sortBtn.Add(Text(Loc.Get("game.study.sort." + _taskSort), "st-sort-label", "medium"));
                sortBtn.Add(Icon(LineIconKind.ChevronDown, "st-sort-chev"));
                Tap(sortBtn, () => OpenSortMenu(sortBtn));
                head.Add(sortBtn);
            }
            wrap.Add(head);

            int remCount = st.tasks.Count(t => t.isRemedial);
            int hwCount = st.tasks.Count(t => t.kind != StudyPlan.KindProject && !t.isRemedial);
            int projCount = st.tasks.Count(t => t.kind == StudyPlan.KindProject);
            if (_taskFilter == FilterRemedial && remCount == 0) _taskFilter = FilterAll;
            if (st.tasks.Count > 0)
            {
                // แถบแท็บย่อย (#247) แบ่งความกว้างเท่ากัน แท็บที่เลือกพื้นขาวตัวหนา
                var tabs = Box("st-filter-row");
                tabs.name = "st-task-filters";
                AddFilterChip(tabs, FilterAll, Loc.Get("game.study.filter.all"), st.tasks.Count, false);
                if (remCount > 0) AddFilterChip(tabs, FilterRemedial, Loc.Get("game.study.filter.remedial"), remCount, true);
                AddFilterChip(tabs, FilterHomework, Loc.Get("game.study.filter.homework"), hwCount, false);
                AddFilterChip(tabs, FilterProject, Loc.Get("game.study.filter.project"), projCount, false);
                wrap.Add(tabs);
            }

            var box = Box("st-box");
            box.name = "st-tasks";
            var shown = OrderedTasks(st).Where(PassesFilter).ToList();
            if (st.tasks.Count == 0 || shown.Count == 0)
            {
                var empty = Box("st-empty-row");
                empty.Add(EmojiLabel("✨", "st-empty-emoji"));
                empty.Add(Text(Loc.Get(st.tasks.Count == 0 ? "game.study.tasks.empty" : "game.study.tasks.filter_empty"), "st-empty-label"));
                box.Add(empty);
            }
            else
            {
                for (int i = 0; i < shown.Count; i++)
                    box.Add(BuildTaskRow(shown[i], i == 0));
            }
            wrap.Add(box);
            return wrap;
        }

        void AddFilterChip(VisualElement host, string id, string label, int count, bool alert)
        {
            bool on = _taskFilter == id;
            var chip = Box("st-filter-chip");
            chip.name = "st-filter-" + id;
            if (on) chip.AddToClassList("selected");
            if (alert) chip.AddToClassList("alert");
            chip.Add(Text(label, "st-filter-label", on ? "bold" : "medium"));
            if (count > 0)
                chip.Add(Text(count.ToString(), "st-filter-count-txt", on || alert ? "bold" : "medium"));
            Tap(chip, () =>
            {
                if (_taskFilter == id) return;
                _taskFilter = id;
                Refresh();
            }, SfxId.Tab);
            host.Add(chip);
        }

        bool PassesFilter(StudyTask t)
        {
            switch (_taskFilter)
            {
                case FilterRemedial: return t.isRemedial;
                case FilterHomework: return !t.isRemedial && t.kind != StudyPlan.KindProject;
                case FilterProject: return t.kind == StudyPlan.KindProject;
                default: return true;
            }
        }

        /// <summary>
        /// เรียงงานตามที่ผู้เล่นเลือก (R17) ทุกแบบใช้ความเร่งด่วนเป็นตัวตัดสินรอง และงานรอตรวจอยู่ท้ายเสมอ
        /// ใกล้ส่งก่อน: งานแก้เกรด > ครบกำหนดวันนี้หรือเลยกำหนด > วันส่งใกล้กว่า > การบ้านก่อนโครงงาน
        /// ตามวิชา: ลำดับวิชาในตาราง · คะแนนมากก่อน: คะแนนเก็บที่จะได้มากกว่าขึ้นก่อน
        /// </summary>
        IEnumerable<StudyTask> OrderedTasks(StudyState st)
        {
            int Rank(StudyTask t)
            {
                if (t.isRemedial) return 0;
                if (t.waitingGrade) return 4;
                if (t.overdue || StudyPlan.DaysUntilDue(t, _state.clock) <= 0) return 1;
                return t.kind == StudyPlan.KindProject ? 3 : 2;
            }
            int Days(StudyTask t) => t.waitingGrade ? int.MaxValue : StudyPlan.DaysUntilDue(t, _state.clock);
            var items = st.tasks.Select((t, i) => (t, i));
            var waitingLast = items.OrderBy(x => x.t.waitingGrade ? 1 : 0);
            IOrderedEnumerable<(StudyTask t, int i)> ordered;
            switch (_taskSort)
            {
                case SortSubject:
                    ordered = waitingLast.ThenBy(x => x.t.isActivityRemedial ? -1 : x.t.subject).ThenBy(x => Rank(x.t));
                    break;
                case SortReward:
                    ordered = waitingLast.ThenByDescending(x => StudyPlan.TaskTotalReward(x.t)).ThenBy(x => Rank(x.t));
                    break;
                default:
                    ordered = waitingLast.ThenBy(x => Rank(x.t)).ThenBy(x => Days(x.t));
                    break;
            }
            return ordered.ThenBy(x => x.i).Select(x => x.t);
        }

        void OpenSortMenu(VisualElement anchor)
        {
            var items = new List<(string label, string sub, bool selected, Action act)>();
            foreach (var id in new[] { SortDue, SortSubject, SortReward })
            {
                string sortId = id;
                items.Add((Loc.Get("game.study.sort." + id), Loc.Get("game.study.sort." + id + ".desc"), _taskSort == id, () =>
                {
                    if (_taskSort == sortId) return;
                    _taskSort = sortId;
                    Refresh();
                }));
            }
            FloatMenu.Open(_overlayHost, anchor, items);
        }

        VisualElement BuildTaskRow(StudyTask t, bool first)
        {
            var st = _state.study;
            var p = _state.player;
            var row = Box("st-row");
            row.EnableInClassList("first", first);

            string subjId = GameCatalog.Subjects[Mathf.Clamp(t.subject, 0, GameCatalog.Subjects.Length - 1)];
            bool dueToday = !t.waitingGrade && StudyPlan.DaysUntilDue(t, _state.clock) <= 0;

            string remKind = t.isRemedial ? StudyPlan.RemedialKindOf(_state, t) : "";
            // R17: ไอคอนทึบสีวิชา (แบบ B) งานแก้กิจกรรมใช้พื้นส้มอ่อน · จุดส้มบอกว่าครบกำหนดวันนี้
            var badge = Box("st-due-icon", t.isActivityRemedial ? "activity" : "subj-" + subjId);
            badge.Add(EmojiLabel(t.isActivityRemedial ? "🤝" : StudyPlan.SubjectEmoji(subjId), "st-task-emoji"));
            if (dueToday || t.overdue || t.isRemedial) badge.Add(Box("st-due-dot"));
            row.Add(badge);

            string subjName = StudyPlan.SubjectName(_state, t.subject);
            string taskTitle = t.isRemedial
                ? (t.isActivityRemedial
                    ? Loc.Format("game.study.task.remedial.activity", t.remedialTerm)
                    : Loc.Format("game.study.task.remedial." + remKind, subjName, t.remedialTerm))
                : t.kind == StudyPlan.KindProject
                    ? Loc.Format(t.isGroupWork ? "game.study.task.group_project" : "game.study.task.project", subjName, t.step, t.maxSteps)
                    : Loc.Format("game.study.task." + t.kind, subjName);

            var textCol = Box("st-row-text");
            var titleRow = Box("st-task-title-row");
            var titleLabel = Text(taskTitle, "st-row-title", "medium");
            if (t.isRemedial) titleLabel.AddToClassList("wrap");
            titleRow.Add(titleLabel);
            textCol.Add(titleRow);

            var metaRow = Box("st-task-meta");
            var dueLabel = Text(StudyPlan.TaskDueText(t, _state.clock), "st-task-due", (dueToday || t.overdue || t.isRemedial) ? "bold" : "medium");
            if (t.overdue || t.isRemedial) dueLabel.AddToClassList("crit");
            else if (dueToday) dueLabel.AddToClassList("near");
            metaRow.Add(dueLabel);

            string rewardTxt = t.isRemedial
                ? Loc.Format("game.study.task.remedial_reward." + remKind, t.step, t.maxSteps)
                : t.kind == StudyPlan.KindProject
                    ? Loc.Get("game.study.proj.reward_range")
                    : Loc.Format("game.study.task.reward", StudyPlan.TaskTotalReward(t));
            metaRow.Add(Text(rewardTxt, "st-task-reward", "medium"));
            textCol.Add(metaRow);
            row.Add(textCol);

            if (t.waitingGrade)
            {
                var waitPill = Box("st-task-wait-pill");
                waitPill.Add(Icon(LineIconKind.Check, "st-task-wait-icon"));
                waitPill.Add(Text(Loc.Format("game.study.proj.wait_pill", t.step, t.maxSteps), "st-task-wait-label", "bold"));
                row.Add(waitPill);
                return row;
            }

            if (t.isRemedial)
            {
                row.Add(BuildRemedialAction(t, remKind));
                return row;
            }

            var actionsWrap = Box("st-task-actions");
            if (t.kind == StudyPlan.KindHomework)
            {
                var copyBtn = Box("st-task-copy-btn");
                copyBtn.name = "st-task-copy-" + t.id;
                copyBtn.Add(Icon(LineIconKind.Users, "st-task-copy-icon"));
                copyBtn.Add(Text(Loc.Get("game.study.copy.short"), "st-task-copy-label", "bold"));
                Tap(copyBtn, () => OpenCopyFriendSheet(t));
                actionsWrap.Add(copyBtn);
            }

            int effStudy = StudyPlan.EffectiveTaskStudyCost(_state, t);
            int effMain = StudyPlan.EffectiveTaskMainCost(_state, t);
            int minStudyNeed = t.kind == StudyPlan.KindProject ? Math.Max(1, GameCatalog.ProjectRushStudyCost - (st.aptitude[t.subject] >= 1 ? 1 : 0)) : effStudy;
            int minMainNeed = t.kind == StudyPlan.KindProject ? 4 : effMain;
            bool canStudy = st.studyEnergy >= minStudyNeed;
            bool useMain = !canStudy;
            bool canAfford = canStudy || p.energy >= minMainNeed;

            var actBtn = Box("st-task-btn");
            actBtn.name = "st-task-do-" + t.id;
            if (useMain) actBtn.AddToClassList("overtime");
            if (!canAfford) actBtn.AddToClassList("disabled");

            actBtn.Add(Icon(useMain ? LineIconKind.Bolt : LineIconKind.Book, "st-task-btn-icon"));
            string btnText = t.kind == StudyPlan.KindProject
                ? Loc.Format("game.study.proj.choose_btn", t.step + 1, t.maxSteps)
                : useMain
                    ? Loc.Format("game.study.task.do_main", effMain)
                    : Loc.Format("game.study.task.do_study", effStudy);
            actBtn.Add(Text(btnText, "st-task-btn-label", "bold"));

            int taskId = t.id;
            Tap(actBtn, () =>
            {
                if (t.kind == StudyPlan.KindProject)
                {
                    OpenProjectStepModal(t);
                    return;
                }
                if (StudyPlan.IsQuizHomework(t))
                {
                    bool useOvertime = _state.study.studyEnergy < effStudy;
                    if (useOvertime && _state.player.energy < effMain)
                    {
                        _toast?.Invoke(Loc.Format("game.people.act.no_energy", effMain));
                        return;
                    }
                    OpenHomeworkQuizModal(t, useOvertime);
                    return;
                }

                var res = StudyPlan.TryDoTask(_state, taskId, useMain);
                string msg = StudyPlan.FormatTaskResult(_state, res);
                if (res.Ok)
                {
                    SaveQuiet();
                    _onStateChanged?.Invoke();
                    Refresh();
                }
                if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
            });
            actionsWrap.Add(actBtn);
            row.Add(actionsWrap);
            return row;
        }

        VisualElement BuildRemedialAction(StudyTask t, string kind)
        {
            var st = _state.study;
            var p = _state.player;
            int sCost = StudyPlan.EffectiveTaskStudyCost(_state, t);
            int mCost = StudyPlan.EffectiveTaskMainCost(_state, t);
            bool mainOnly = StudyPlan.RemedialMainOnly(kind);
            bool useMain = mainOnly || st.studyEnergy < sCost;
            bool canAfford = useMain ? p.energy >= mCost : true;

            var wrapAct = Box("st-task-actions");
            var actBtn = Box("st-task-btn");
            actBtn.name = "st-task-do-" + t.id;
            if (useMain && !mainOnly) actBtn.AddToClassList("overtime");
            if (!canAfford && !StudyPlan.CanRemedialTeacherHelp(_state, t)) actBtn.AddToClassList("disabled");
            actBtn.Add(Icon(useMain ? LineIconKind.Bolt : LineIconKind.Book, "st-task-btn-icon"));
            actBtn.Add(Text(Loc.Format("game.study.remedial.btn", useMain ? mCost : sCost), "st-task-btn-label", "bold"));
            Tap(actBtn, () => OpenRemedialSheet(t));
            wrapAct.Add(actBtn);
            return wrapAct;
        }

        string RemedialTitle(StudyTask t)
        {
            string kind = StudyPlan.RemedialKindOf(_state, t);
            return t.isActivityRemedial
                ? Loc.Format("game.study.task.remedial.activity", t.remedialTerm)
                : Loc.Format("game.study.task.remedial." + kind, StudyPlan.SubjectName(_state, t.subject), t.remedialTerm);
        }

        void OpenRemedialSheet(StudyTask t)
        {
            CloseOverlay();
            var st = _state.study;
            var p = _state.player;
            string kind = StudyPlan.RemedialKindOf(_state, t);
            var (_, sheet) = CreateBottomSheet();

            var head = Box("st-sheet-head");
            var titles = Box("st-sheet-titles");
            titles.Add(Text(RemedialTitle(t), "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Get("game.study.remedial.how." + kind), "st-sheet-sub"));
            head.Add(titles);
            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            sheet.Add(head);

            void Done(StudyPlan.TaskResult res)
            {
                string msg = StudyPlan.FormatTaskResult(_state, res);
                if (res.Ok)
                {
                    SaveQuiet();
                    CloseOverlay();
                    _onStateChanged?.Invoke();
                    Refresh();
                }
                if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
            }

            // 1) ลงมือแก้เอง
            int sCost = StudyPlan.EffectiveTaskStudyCost(_state, t);
            int mCost = StudyPlan.EffectiveTaskMainCost(_state, t);
            bool mainOnly = StudyPlan.RemedialMainOnly(kind);
            bool useMain = mainOnly || st.studyEnergy < sCost;
            bool waitMs = kind == StudyPlan.RemMs && t.lastStepTurn == _state.clock.Turn;
            bool waitQuiz = kind == StudyPlan.RemZero && t.lastAttemptTurn == _state.clock.Turn;
            bool selfOk = (useMain ? p.energy >= mCost : true) && !waitMs && !waitQuiz;
            string selfDesc = waitMs ? Loc.Format("game.study.remedial.ms_wait", StudyPlan.SubjectName(_state, t.subject))
                : waitQuiz ? Loc.Format("game.study.remedial.quiz_wait", StudyPlan.SubjectName(_state, t.subject))
                : kind == StudyPlan.RemMs ? Loc.Format("game.study.remedial.self.ms.desc", t.step, t.maxSteps)
                : Loc.Get("game.study.remedial.self." + kind + ".desc");
            AddRemedialOption(sheet, Loc.Get("game.study.remedial.self." + kind), selfDesc,
                useMain ? "⚡" + mCost : "📘" + sCost, selfOk, () =>
                {
                    if (kind == StudyPlan.RemZero) OpenRemedialQuizModal(t, useMain);
                    else Done(StudyPlan.TryDoTask(_state, t.id, useMain));
                });

            // 2) ขอครูที่สนิทช่วย (เทอมละครั้ง)
            var helper = StudyPlan.RemedialHelperTeacher(_state, t);
            if (helper != null)
            {
                bool canHelp = StudyPlan.CanRemedialTeacherHelp(_state, t) && p.energy >= StudyPlan.RemedialTeacherHelpMainCost;
                AddRemedialOption(sheet, Loc.Format("game.study.remedial.teacher", GameText.TeacherName(helper)),
                    Loc.Get(StudyPlan.CanRemedialTeacherHelp(_state, t) ? "game.study.remedial.teacher.desc" : "game.study.remedial.teacher.locked"),
                    "⚡" + StudyPlan.RemedialTeacherHelpMainCost, canHelp, () => Done(StudyPlan.TryRemedialTeacherHelp(_state, t.id)));
            }

            // 3) จ่ายค่าติวเข้ม (เฉพาะ 0 และ ร)
            if (StudyPlan.RemedialTutorAllowed(kind))
            {
                bool canPay = p.money >= GameCatalog.RemedialTutorMoneyCost && p.energy >= StudyPlan.RemedialTutorMainCost;
                AddRemedialOption(sheet, Loc.Get("game.study.remedial.tutor"), Loc.Get("game.study.remedial.tutor.desc"),
                    "⚡" + StudyPlan.RemedialTutorMainCost + " + " + GameCatalog.RemedialTutorMoneyCost + Loc.Get("game.baht"),
                    canPay, () => Done(StudyPlan.TryRemedialPaidTutor(_state, t.id)));
            }
        }

        void AddRemedialOption(VisualElement host, string title, string desc, string cost, bool enabled, Action onTap)
        {
            var opt = Box("st-proj-approach");
            if (!enabled) opt.AddToClassList("disabled");
            var top = Box("st-proj-app-top");
            top.Add(Text(title, "st-proj-app-title", "bold"));
            top.Add(Text(cost, "st-proj-app-cost", "bold"));
            opt.Add(top);
            opt.Add(Text(desc, "st-proj-app-desc"));
            if (enabled) Tap(opt, onTap);
            host.Add(opt);
        }

        /// <summary>สอบซ่อมแก้ 0: 2 ข้อ ตอบถูกอย่างน้อย 1 ข้อผ่าน ปรับเกรดเป็น 1 ทันที</summary>
        void OpenRemedialQuizModal(StudyTask task, bool useMainEnergy)
        {
            CloseOverlay();
            var qs = StudyPlan.DrawRemedialQuiz(_state, task);
            if (qs.Count == 0)
            {
                var res0 = StudyPlan.SubmitRemedialQuiz(_state, task.id, 0, 0, useMainEnergy);
                string m0 = StudyPlan.FormatTaskResult(_state, res0);
                if (res0.Ok) { SaveQuiet(); _onStateChanged?.Invoke(); Refresh(); }
                if (!string.IsNullOrEmpty(m0)) _toast?.Invoke(m0);
                return;
            }

            var (scrim, card) = CreateCenterModal(allowScrimClose: false);
            int qIndex = 0, correct = 0;
            bool answered = false;
            string subjName = StudyPlan.SubjectName(_state, task.subject);

            void Render()
            {
                card.Clear();
                var ch = qs[qIndex];
                var head = Box("st-sheet-head");
                var bigBadge = Box("st-sheet-subj-badge", "subj-" + ch.SubjectId);
                bigBadge.Add(EmojiLabel("🩹", "st-sheet-subj-emoji"));
                head.Add(bigBadge);
                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format("game.study.remedial.quiz_title", subjName, qIndex + 1, qs.Count), "st-sheet-title", "bold"));
                titles.Add(Text(ch.UnitTitle ?? "", "st-sheet-sub"));
                head.Add(titles);
                if (qIndex == 0 && !answered)
                {
                    var close = Box("gm-stat-popup-close");
                    close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
                    Tap(close, () => CloseOverlay());
                    head.Add(close);
                }
                card.Add(head);

                if (ch.EliminatedCount > 0)
                {
                    var hint = Box("st-quiz-hint");
                    hint.Add(Text(Loc.Format("game.study.quiz.elim_hint", ch.EliminatedCount), "st-quiz-hint-text", "medium"));
                    card.Add(hint);
                }

                var qBox = Box("st-quiz-box");
                qBox.Add(Text(ch.Prompt, "st-quiz-q", "bold"));
                card.Add(qBox);

                var rows = new List<VisualElement>();
                string[] letters = ch.Kind == CurriculumQuestionBank.KindTrueFalse ? new[] { "✅", "❌" } : new[] { "A", "B", "C", "D" };
                var resultHost = Box();
                for (int i = 0; i < ch.Choices.Length; i++)
                {
                    int idx = i;
                    bool elim = ch.Eliminated != null && i < ch.Eliminated.Length && ch.Eliminated[i];
                    var row = Box("st-quiz-choice");
                    if (elim) row.AddToClassList("eliminated");
                    var letBox = Box("st-quiz-letter");
                    letBox.Add(Text(letters[i % letters.Length], "st-quiz-letter-txt", "bold"));
                    row.Add(letBox);
                    var cText = Box("st-row-text");
                    cText.Add(Text(ch.Choices[i], "st-quiz-choice-txt", "medium"));
                    row.Add(cText);
                    if (!elim)
                    {
                        Tap(row, () =>
                        {
                            if (answered) return;
                            answered = true;
                            bool right = idx == ch.AnswerIndex;
                            if (right) SfxPlayer.Play(SfxId.Positive);
                            if (right) correct++;
                            for (int k = 0; k < rows.Count; k++)
                            {
                                if (k == ch.AnswerIndex) rows[k].AddToClassList("correct");
                                else if (k == idx && !right) rows[k].AddToClassList("wrong");
                            }
                            bool last = qIndex >= qs.Count - 1;
                            var next = Box("st-modal-cta");
                            next.Add(Text(Loc.Get(last ? "game.study.remedial.quiz_submit" : "game.study.remedial.quiz_next"), "st-modal-cta-label", "bold"));
                            Tap(next, () =>
                            {
                                if (!last)
                                {
                                    qIndex++;
                                    answered = false;
                                    Render();
                                    return;
                                }
                                var res = StudyPlan.SubmitRemedialQuiz(_state, task.id, correct, qs.Count, useMainEnergy);
                                string msg = StudyPlan.FormatTaskResult(_state, res);
                                SaveQuiet();
                                CloseOverlay();
                                _onStateChanged?.Invoke();
                                Refresh();
                                if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                            });
                            resultHost.Add(next);
                        }, SfxId.None);
                    }
                    rows.Add(row);
                    card.Add(row);
                }
                card.Add(resultHost);
            }
            Render();
        }

        // ================= รอบซ่อมฉุกเฉินก่อนอนุมัติจบ ม.3 / ม.6 =================

        /// <summary>จบ ม.6 แล้ว เปิดสมุดภาพได้ก่อนกลับหน้าเปิดเกม</summary>
        public void OpenGraduationModal(Action onExit)
        {
            if (_state?.study == null || !_state.study.graduated) return;
            CloseOverlay();
            var (_, card) = CreateCenterModal(allowScrimClose: false);
            SfxPlayer.Play(SfxId.Victory);
            var reports = _state.study.reports;
            var last = reports != null && reports.Count > 0 ? reports[reports.Count - 1] : null;

            var head = Box("st-sheet-head");
            var bigBadge = Box("st-sheet-subj-badge");
            bigBadge.Add(EmojiLabel("🎓", "st-sheet-subj-emoji"));
            head.Add(bigBadge);
            var titles = Box("st-sheet-titles");
            titles.Add(Text(Loc.Format("game.feed.graduated", StudyPlan.FormatGpa(last?.gpaxX100 ?? 0)), "st-sheet-title", "bold"));
            head.Add(titles);
            card.Add(head);
            card.Add(YearbookView.Entry(_overlayHost, _state, _state.Me));

            var go = Box("st-modal-cta");
            go.Add(Text(Loc.Get("game.menu.exit"), "st-modal-cta-label", "bold"));
            Tap(go, () =>
            {
                CloseOverlay();
                onExit?.Invoke();
            });
            card.Add(go);
        }

        public void OpenClearanceModal()
        {
            var cl = _state?.study?.clearance;
            if (cl == null || !cl.active) return;
            CloseOverlay();
            StudyPlan.RefillRemedialQueue(_state, 99);
            var (_, card) = CreateCenterModal(allowScrimClose: false);
            bool confirming = false;

            void Render()
            {
                card.Clear();
                var head = Box("st-sheet-head");
                var bigBadge = Box("st-sheet-subj-badge");
                bigBadge.Add(EmojiLabel("🎓", "st-sheet-subj-emoji"));
                head.Add(bigBadge);
                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format("game.clearance.title", cl.stageGrade), "st-sheet-title", "bold"));
                titles.Add(Text(Loc.Format("game.clearance.sub", GradePromotionSystem.ClearanceTurnsLeft(_state)), "st-sheet-sub"));
                head.Add(titles);
                card.Add(head);

                var desc = Box("st-quiz-hint", "crit");
                desc.Add(Text(Loc.Get(cl.stageGrade >= GameCatalog.Grades ? "game.clearance.desc6" : "game.clearance.desc3"), "st-quiz-hint-text", "medium"));
                card.Add(desc);

                var scroll = VerticalScroll("st-modal-scroll");
                foreach (var it in GradePromotionSystem.StageOutstanding(_state, cl.stageGrade))
                {
                    var task = _state.study.tasks.FirstOrDefault(t => t.isRemedial && t.remedialTerm == it.Term &&
                        (it.Kind == StudyPlan.RemActivity ? t.isActivityRemedial : !t.isActivityRemedial && t.subject == it.Subject));
                    string label = it.Kind == StudyPlan.RemActivity
                        ? Loc.Format("game.clearance.item.activity", it.Grade, ((it.Term - 1) % 2) + 1)
                        : Loc.Format("game.clearance.item." + it.Kind, StudyPlan.SubjectName(_state, it.Subject), it.Grade, ((it.Term - 1) % 2) + 1);
                    var row = Box("st-promo-opt");
                    var top = Box("st-proj-app-top");
                    top.Add(Text(label, "st-proj-app-title", "bold"));
                    if (task != null) top.Add(Text(Loc.Get("game.clearance.fix"), "st-proj-app-cost", "bold"));
                    row.Add(top);
                    if (task != null)
                    {
                        var tk = task;
                        Tap(row, () => OpenRemedialSheet(tk));
                    }
                    scroll.Add(row);
                }
                card.Add(scroll);

                var go = Box("st-modal-cta");
                go.Add(Text(Loc.Get("game.clearance.go"), "st-modal-cta-label", "bold"));
                Tap(go, () =>
                {
                    CloseOverlay();
                    _taskFilter = FilterRemedial;
                    Refresh();
                });
                card.Add(go);

                var giveUp = Box("st-modal-cta", "secondary");
                giveUp.Add(Text(Loc.Get(confirming
                        ? (cl.stageGrade >= GameCatalog.Grades ? "game.clearance.giveup_confirm6" : "game.clearance.giveup_confirm3")
                        : "game.clearance.giveup"), "st-modal-cta-label", "bold"));
                Tap(giveUp, () =>
                {
                    if (!confirming) { confirming = true; Render(); return; }
                    GradePromotionSystem.FailClearance(_state);
                    SaveQuiet();
                    CloseOverlay();
                    _onStateChanged?.Invoke();
                    Refresh();
                });
                card.Add(giveUp);
            }
            Render();
        }

        // ================= เหตุการณ์ในห้องเรียนแบบโต้ตอบ (ก่อนสรุปผลเทิร์น) =================

        static string EventEmoji(string id)
        {
            switch (id)
            {
                case ClassroomEventSystem.ColdCall: return "🙋";
                case ClassroomEventSystem.PopQuiz: return "📝";
                case ClassroomEventSystem.GroupCrisis: return "👥";
                case ClassroomEventSystem.DrowsyNote: return "😪";
                case ClassroomEventSystem.Debate: return "🗣️";
                default: return "⚔️";
            }
        }

        public void OpenClassEventModal(Action onDone)
        {
            var ev = ClassroomEventSystem.Pending(_state);
            var def = ClassroomEventSystem.DefOf(ev);
            if (ev == null || def == null)
            {
                if (ev != null) ev.active = false;
                onDone?.Invoke();
                return;
            }
            CloseOverlay();
            var (_, card) = CreateCenterModal(allowScrimClose: false);
            string subj = ClassroomEventSystem.SubjectName(_state, ev);
            string teacher = ClassroomEventSystem.TeacherName(_state, ev);
            string mate = ClassroomEventSystem.MateName(_state, ev);

            void Head()
            {
                var head = Box("st-sheet-head");
                var bigBadge = Box("st-sheet-subj-badge", "subj-" + GameCatalog.Subjects[Mathf.Clamp(ev.subject, 0, GameCatalog.Subjects.Length - 1)]);
                bigBadge.Add(EmojiLabel(EventEmoji(ev.eventId), "st-sheet-subj-emoji"));
                head.Add(bigBadge);
                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Get(def.LocBase + ".title"), "st-sheet-title", "bold"));
                head.Add(titles);
                card.Add(head);
            }

            Head();
            bool hasTeacher = ev.eventId == ClassroomEventSystem.ColdCall || ev.eventId == ClassroomEventSystem.PopQuiz
                || ev.eventId == ClassroomEventSystem.Debate;
            var instructor = hasTeacher ? StudyPlan.TeacherOf(_state, GameCatalog.Subjects[Mathf.Clamp(ev.subject, 0, GameCatalog.Subjects.Length - 1)]) : null;
            var scene = InteractionDialog.Mount(card, _state, InteractionDialog.StudentAt(_state, ev.mateId),
                SceneTone.Talk, teacher: instructor, teacherFirst: hasTeacher);
            card.AddToClassList("vn-required");
            var scroll = scene == null ? null : VerticalScroll("vn-scroll");
            if (scroll != null) card.Add(scroll);
            VisualElement content = scroll != null ? scroll : card;
            bool decided = false;
            void Decide(Func<ClassroomEventSystem.Outcome> resolve)
            {
                if (decided) return;
                decided = true;
                ShowOutcome(resolve());
            }

            void ShowOutcome(ClassroomEventSystem.Outcome o)
            {
                content.Clear();
                if (scroll != null) scroll.scrollOffset = Vector2.zero;
                if (scene == null) Head();
                scene?.React(o?.Tone ?? 0);
                if (o == null) { CloseOverlay(); onDone?.Invoke(); return; }
                // ข้อความสรุปผลไม่มีพื้นหลัง ตัวอักษรสีดำ (ผู้ออกแบบขอ 2026-11-30)
                var headline = Text(Loc.Format(o.Headline, subj, teacher, mate), "st-cev-headline", "bold");
                SocialModals.BalanceLines(headline); // เคาะบรรทัดให้สมดุล ข้อความจัดกึ่งกลาง (ผู้ออกแบบสั่ง 2026-12-11)
                content.Add(headline);
                if (o.Highlights.Count > 0)
                {
                    // ช่องผล: ไอคอนใหญ่ซ้าย ชื่อค่ากับคำบอกผลขวา (ผู้ออกแบบสั่ง 2026-12-09 แทนแบบซ้อนแนวตั้งของ 2026-11-30)
                    content.Add(SocialModals.StatGrid(o.Highlights
                        .Select(h => SocialModals.StatTile(h.Icon, h.Label, SocialModals.QualitativeClassEffect(h.Value, h.Positive), h.Positive))
                        .ToList()));
                }
                var ok = Box("st-modal-cta");
                ok.Add(Text(Loc.Get("game.cev.continue"), "st-modal-cta-label", "bold"));
                InteractionDialog.BindContinue(card, ok, () =>
                {
                    SaveQuiet();
                    CloseOverlay();
                    onDone?.Invoke();
                });
                card.Add(ok);
            }

            var descBox = Box("st-quiz-box");
            descBox.Add(Text(Loc.Format(def.LocBase + ".desc", subj, teacher, mate), "st-quiz-q", "medium"));
            content.Add(descBox);

            if (!def.IsSlider)
            {
                foreach (string opt in def.Options)
                {
                    string o = opt;
                    bool enabled = ClassroomEventSystem.OptionEnabled(_state, ev, o);
                    // ปุ่มทึบสีเดียวกับป้ายวิชาบนหัวการ์ด ชื่อใหญ่กึ่งกลาง ไม่มีคำอธิบายย่อย (ผู้ออกแบบสั่ง 2026-12-11)
                    var row = SocialModals.ChoiceButton(Loc.Format(def.LocBase + ".opt." + o, subj, teacher, mate),
                        "subj-" + GameCatalog.Subjects[Mathf.Clamp(ev.subject, 0, GameCatalog.Subjects.Length - 1)]);
                    if (!enabled) row.AddToClassList("disabled");
                    if (enabled) Tap(row, () => Decide(() => ClassroomEventSystem.ResolveChoice(_state, o)));
                    content.Add(row);
                }
                return;
            }

            var values = ClassroomEventSystem.DefaultSliders(def);
            var sliders = new List<CcSlider>();
            var valueLabels = new List<Label>();
            if (def.SumTo100)
                content.Add(Text(Loc.Get("game.cev.sum_hint"), "st-sheet-sub", "st-cev-hint"));

            void Sync(int changed)
            {
                if (def.SumTo100)
                {
                    int remain = 100 - values[changed];
                    var others = Enumerable.Range(0, values.Length).Where(k => k != changed).ToList();
                    int otherSum = others.Sum(k => values[k]);
                    for (int j = 0; j < others.Count; j++)
                    {
                        int k = others[j];
                        values[k] = otherSum <= 0 ? remain / others.Count : (int)Math.Round(values[k] * (double)remain / otherSum);
                    }
                    int diff = 100 - values.Sum();
                    if (diff != 0) values[others[others.Count - 1]] = Mathf.Clamp(values[others[others.Count - 1]] + diff, 0, 100);
                }
                for (int k = 0; k < values.Length; k++)
                {
                    valueLabels[k].text = values[k] + "%";
                    if (k != changed) sliders[k].SetValue(values[k] / 100f);
                }
            }

            for (int i = 0; i < def.Sliders.Length; i++)
            {
                int idx = i;
                var block = Box("st-cev-slider");
                var top = Box("st-proj-app-top");
                top.Add(Text(Loc.Get(def.LocBase + ".s." + def.Sliders[i]), "st-proj-app-title", "bold"));
                var val = Text(values[i] + "%", "st-proj-app-cost", "bold");
                top.Add(val);
                valueLabels.Add(val);
                block.Add(top);
                block.Add(Text(Loc.Get(def.LocBase + ".s." + def.Sliders[i] + ".desc"), "st-proj-app-desc"));
                var slider = new CcSlider(values[i] / 100f);
                slider.Changed += f =>
                {
                    values[idx] = Mathf.Clamp(Mathf.RoundToInt(f * 20f) * 5, 0, 100);
                    Sync(idx);
                };
                sliders.Add(slider);
                block.Add(slider);
                content.Add(block);
            }

            var decide = Box("st-modal-cta");
            decide.Add(Text(Loc.Get("game.cev.decide"), "st-modal-cta-label", "bold"));
            Tap(decide, () => Decide(() => ClassroomEventSystem.ResolveSliders(_state, values)));
            content.Add(decide);
        }

        // ================= 3. รายการวิชา (R17 แบบ B: แถวเดียวในกล่องเทา สีวิชาที่ไอคอนกับแถบเท่านั้น) =================

        VisualElement BuildSubjectsGridSection()
        {
            var st = _state.study;
            var wrap = Box("st-section");

            var head = Box("st-section-head");
            head.Add(Text(Loc.Get("game.study.subjects"), "st-section-title", "bold"));
            head.Add(Text(Loc.Format("game.study.avg_score", StudyPlan.AverageTermScore(_state)), "st-avg-label", "medium"));
            wrap.Add(head);

            // วิชาที่มีคาบวันนี้ขึ้นก่อน วิชาที่ไม่มีคาบอยู่ใต้หัวข้อเล็กแยกกล่อง (ลำดับวิชาในตารางคงเดิม)
            int n = GameCatalog.Subjects.Length;
            var today = new List<int>();
            var off = new List<int>();
            for (int i = 0; i < n; i++)
                (StudyPlan.HasClassOnDay(i, _state.clock.day) ? today : off).Add(i);

            var list = Box("st-subj-list");
            list.name = "st-subjects";
            for (int k = 0; k < today.Count; k++)
                list.Add(BuildSubjectRow(st, today[k], k == 0, true));
            if (today.Count > 0) wrap.Add(list);

            if (off.Count > 0)
            {
                if (today.Count > 0) wrap.Add(Text(Loc.Get("game.study.no_class_today"), "st-sub-head", "medium"));
                var offList = Box("st-subj-list");
                offList.name = "st-subjects-off";
                for (int k = 0; k < off.Count; k++)
                    offList.Add(BuildSubjectRow(st, off[k], k == 0, false));
                wrap.Add(offList);
            }
            _popSubject = -1;
            return wrap;
        }

        VisualElement BuildSubjectRow(StudyState st, int index, bool first, bool hasClassToday)
        {
            string subject = GameCatalog.Subjects[index];
            int termScore = StudyPlan.TermTotalScore(st, index);
            int mastery = st.understanding[index];
            int trend = StudyPlan.SubjectTrend(_state, index);
            var stance = StudyPlan.StanceOf(st.stances[index]);
            var teacher = StudyPlan.TeacherOf(_state, subject);
            bool hasActiveTask = st.tasks.Exists(t => t.subject == index && !t.waitingGrade);
            bool isMsOut = StudyPlan.IsSkipOut(st, index);
            bool hasAttendanceAlert = isMsOut || st.skips[index] >= StudyPlan.SkipWarnAtOf(index) || st.missedWorks[index] > 0;
            bool stanceIsRisky = hasClassToday && (stance.Id == StudyPlan.Skip ||
                (StudyPlan.IsStrict(teacher) && (stance.Id == StudyPlan.Chat || stance.Id == StudyPlan.Nap)));

            var row = Box("st-subj-row");
            row.name = "st-card-" + subject;
            row.EnableInClassList("first", first);

            // ไอคอนทึบสีวิชา · จุดน้ำเงินดำ = มีงานค้าง · จุดส้ม = ขาดเรียนใกล้เกินหรือเบี้ยวงาน
            var icon = Box("st-subj-icon", "subj-" + subject);
            icon.Add(EmojiLabel(StudyPlan.SubjectEmoji(subject), "st-subj-emoji"));
            if (hasAttendanceAlert) icon.Add(Box("st-subj-dot", "warn"));
            else if (hasActiveTask) icon.Add(Box("st-subj-dot"));
            row.Add(icon);

            var main = Box("st-subj-main");
            var line1 = Box("st-subj-line1");
            var nameWrap = Box("st-subj-name-wrap");
            nameWrap.Add(Text(StudyPlan.SubjectName(_state, index), "st-subj-name", "bold"));

            // ป้ายเดียวต่อแถว เรียงตามความสำคัญ: ติด มส > ครูสงสัย > ติวแล้ว > ความถนัด
            bool hasDoubt = st.teacherDoubt != null && index < st.teacherDoubt.Length && st.teacherDoubt[index] > 0;
            if (isMsOut) nameWrap.Add(Text(Loc.Get("game.report.grade.ms"), "st-subj-tag", "crit", "bold"));
            else if (hasDoubt) nameWrap.Add(Text(Loc.Get("game.study.doubt.tag"), "st-subj-tag", "crit", "bold"));
            else if (StudyPlan.HasTutorBuff(_state, index)) nameWrap.Add(Text(Loc.Get("game.study.apt.tutored"), "st-subj-tag", "done", "bold"));
            else if (st.aptitude[index] >= 2) nameWrap.Add(Text(Loc.Get("game.study.apt.mastery"), "st-subj-tag", "bold"));
            else if (st.aptitude[index] == 1) nameWrap.Add(Text(Loc.Get("game.study.apt.strong"), "st-subj-tag", "bold"));
            else if (st.aptitude[index] < 0) nameWrap.Add(Text(Loc.Get("game.study.apt.weak"), "st-subj-tag", "weak", "bold"));
            line1.Add(nameWrap);

            var scoreBox = Box("st-score-box");
            scoreBox.Add(Text(termScore.ToString(), "st-score-num", "bold"));
            if (trend != 0) scoreBox.Add(Text(trend > 0 ? "▲" : "▼", "st-score-trend", trend > 0 ? "up" : "down"));
            line1.Add(scoreBox);
            main.Add(line1);

            var line2 = Box("st-subj-line2");
            var track = Box("st-score-track");
            var fill = Box("st-score-fill", "subj-" + subject);
            SlideFill(fill, _shownFill.TryGetValue(index, out int prevPct) ? prevPct : 0, termScore);
            _shownFill[index] = termScore;
            track.Add(fill);
            line2.Add(track);
            var mTag = Text(Loc.Format("game.study.mastery_short", mastery), "st-subj-mastery");
            if (mastery < GameCatalog.StatWarnBelow) mTag.AddToClassList("warn");
            line2.Add(mTag);
            main.Add(line2);
            row.Add(main);

            // ปุ่มรูปแบบการเรียนของวันนี้: อีโมจิของรูปแบบ + ค่าพลังงานที่ใช้ หรือพลังงานหลักที่ได้คืน
            if (hasClassToday)
            {
                var chip = Box("st-stance-chip");
                chip.name = "st-stance-" + subject;
                if (stanceIsRisky) chip.AddToClassList("risk");
                chip.Add(EmojiLabel(stance.Emoji, "st-stance-emoji"));
                var cost = Box("st-cost");
                if (stance.MainBonus > 0)
                {
                    cost.AddToClassList("rest");
                    cost.Add(Icon(LineIconKind.Bolt, "st-cost-icon"));
                    cost.Add(Text("+" + stance.MainBonus, "st-cost-text", "bold"));
                }
                else
                {
                    cost.Add(Icon(LineIconKind.Book, "st-cost-icon"));
                    cost.Add(Text(StudyPlan.EffectiveStanceStudyCost(st, index, stance.Id).ToString(), "st-cost-text", "bold"));
                }
                chip.Add(cost);
                row.Add(chip);
                if (_popSubject == index) Pop(chip);
            }

            int idx = index;
            Tap(row, () => OpenSubjectSheet(idx));
            return row;
        }

        // ================= 4. มินิเกมการบ้านครบ 8 วิชา (ใช่/ไม่ใช่ · 4 ตัวเลือก · ตัดสินใจ) & โครงงานกลุ่ม =================

        void OpenHomeworkQuizModal(StudyTask task, bool useMainEnergy)
        {
            CloseOverlay();
            var bank = GetQuestionBank();
            var ch = StudyPlan.DrawHomeworkChallenge(_state, task, bank);
            if (ch == null)
            {
                var fallback = StudyPlan.TryDoTask(_state, task.id, useMainEnergy);
                if (fallback.Ok) { SaveQuiet(); _onStateChanged?.Invoke(); Refresh(); }
                return;
            }

            var (scrim, card) = CreateCenterModal(allowScrimClose: true);
            bool answered = false;

            var head = Box("st-sheet-head");
            var bigBadge = Box("st-sheet-subj-badge", "subj-" + ch.SubjectId);
            bigBadge.Add(EmojiLabel(StudyPlan.SubjectEmoji(ch.SubjectId), "st-sheet-subj-emoji"));
            head.Add(bigBadge);

            var titles = Box("st-sheet-titles");
            string titleKey = ch.Kind == CurriculumQuestionBank.KindDecision
                ? "game.study.hw.decision_title"
                : ch.Kind == CurriculumQuestionBank.KindTrueFalse
                    ? "game.study.hw.tf_title"
                    : "game.study.quiz.title";
            titles.Add(Text(Loc.Format(titleKey, StudyPlan.SubjectName(_state, ch.SubjectIndex)), "st-sheet-title", "bold"));

            // มินิมอล (ผู้ออกแบบสั่ง 2026-12-09): ไม่มีบรรทัดค่าใช้จ่ายกับชื่อหน่วยใต้หัว โจทย์บอกบริบทอยู่แล้ว
            head.Add(titles);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => { if (!answered) CloseOverlay(); });
            head.Add(close);
            card.Add(head);

            if (ch.FromClassGuide)
            {
                var guide = Box("st-quiz-hint", "guide");
                guide.Add(Text(Loc.Get("game.study.quiz.guide_hint"), "st-quiz-hint-text", "bold"));
                card.Add(guide);
            }
            if (ch.EliminatedCount > 0)
            {
                var hint = Box("st-quiz-hint");
                hint.Add(Text(Loc.Format("game.study.quiz.elim_hint", ch.EliminatedCount), "st-quiz-hint-text", "medium"));
                card.Add(hint);
            }
            else if (!string.IsNullOrEmpty(ch.HintText))
            {
                var hint = Box("st-quiz-hint");
                hint.Add(Text(Loc.Format("game.study.quiz.tf_hint", ch.HintText), "st-quiz-hint-text", "medium"));
                card.Add(hint);
            }

            var qBox = Box("st-quiz-box");
            qBox.Add(Text(ch.Prompt, "st-quiz-q", "bold"));
            card.Add(qBox);

            var choicesHost = Box();
            var choiceRows = new List<VisualElement>();
            var resultHost = Box();
            string[] letters = ch.Kind == CurriculumQuestionBank.KindTrueFalse ? new[] { "✅", "❌" } : new[] { "A", "B", "C", "D" };

            for (int i = 0; i < ch.Choices.Length; i++)
            {
                int idx = i;
                bool elim = ch.Eliminated != null && i < ch.Eliminated.Length && ch.Eliminated[i];
                var row = Box("st-quiz-choice");
                if (elim) row.AddToClassList("eliminated");

                var letBox = Box("st-quiz-letter");
                letBox.Add(Text(letters[i % letters.Length], "st-quiz-letter-txt", "bold"));
                row.Add(letBox);

                var cText = Box("st-row-text");
                // ไม่บอกคะแนนหรือผลของแต่ละทางล่วงหน้า ผู้เล่นตัดสินใจเองแล้วรู้ผลหลังเลือก (ผู้ออกแบบสั่ง 2026-12-09)
                cText.Add(Text(ch.Choices[i], "st-quiz-choice-txt", "medium"));
                row.Add(cText);

                if (elim)
                    row.Add(Text(Loc.Get("game.study.quiz.eliminated"), "st-quiz-elim-tag", "bold"));

                if (!elim)
                {
                    Tap(row, () =>
                    {
                        if (answered) return;
                        answered = true;
                        close.style.display = DisplayStyle.None;

                        StudyPlan.TaskResult res;
                        bool right;
                        if (ch.Kind == CurriculumQuestionBank.KindDecision)
                        {
                            int pts = ch.DecisionScores != null && idx < ch.DecisionScores.Length ? ch.DecisionScores[idx] : 5;
                            string eff = ch.DecisionEffects != null && idx < ch.DecisionEffects.Length ? ch.DecisionEffects[idx] : "";
                            res = StudyPlan.SubmitHomeworkDecision(_state, ch.TaskId, pts, eff, useMainEnergy);
                            right = pts >= 5;
                            choiceRows[idx].AddToClassList("correct");
                        }
                        else
                        {
                            res = StudyPlan.SubmitQuizHomework(_state, ch.TaskId, idx, ch.AnswerIndex, useMainEnergy);
                            right = idx == ch.AnswerIndex;
                            for (int k = 0; k < choiceRows.Count; k++)
                            {
                                if (k == ch.AnswerIndex) choiceRows[k].AddToClassList("correct");
                                else if (k == idx && !right) choiceRows[k].AddToClassList("wrong");
                            }
                        }

                        var banner = Box("st-quiz-result");
                        if (!right) banner.AddToClassList("wrong");
                        string msg = StudyPlan.FormatTaskResult(_state, res);
                        if (!string.IsNullOrEmpty(ch.Explanation) && ch.Kind != CurriculumQuestionBank.KindDecision)
                            msg += "\n" + ch.Explanation;
                        banner.Add(Text(msg, "st-quiz-result-txt", "bold"));
                        resultHost.Add(banner);

                        var doneBtn = Box("st-modal-cta");
                        doneBtn.Add(Text(Loc.Get("game.placement.ok"), "st-modal-cta-label", "bold"));
                        Tap(doneBtn, () =>
                        {
                            SaveQuiet();
                            CloseOverlay();
                            _onStateChanged?.Invoke();
                            Refresh();
                        });
                        resultHost.Add(doneBtn);
                    });
                }

                choiceRows.Add(row);
                choicesHost.Add(row);
            }

            card.Add(choicesHost);
            card.Add(resultHost);
            scrim.RegisterCallback<PointerDownEvent>(e => { if (answered) e.StopPropagation(); });
        }


        void OpenProjectStepModal(StudyTask task)
        {
            CloseOverlay();
            var info = StudyPlan.GetProjectScenario(_state, task);
            var st = _state.study;
            var p = _state.player;
            var (_, card) = CreateCenterModal(allowScrimClose: true);

            var head = Box("st-sheet-head");
            var bigBadge = Box("st-sheet-subj-badge", "subj-" + info.SubjectId);
            bigBadge.Add(EmojiLabel(task.isGroupWork ? "👥" : "🗂️", "st-sheet-subj-emoji"));
            head.Add(bigBadge);

            var titles = Box("st-sheet-titles");
            titles.Add(Text(Loc.Format("game.study.proj.modal_title", StudyPlan.SubjectName(_state, info.SubjectIndex), info.StepNumber, info.MaxSteps), "st-sheet-title", "bold"));
            string sub = task.overdue
                ? Loc.Get("game.study.when.overdue_r")
                : Loc.Format("game.study.proj.modal_sub", GameText.DayTitle(task.dueWeek, task.dueDay));
            if (!string.IsNullOrEmpty(task.unitTitle)) sub = task.unitTitle + "\n" + sub;
            titles.Add(Text(sub, "st-sheet-sub"));
            head.Add(titles);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            card.Add(head);

            var stepPills = Box("st-proj-steps");
            for (int s = 0; s < info.MaxSteps; s++)
            {
                var pill = Box("st-proj-pill");
                if (s < task.step) pill.AddToClassList("done");
                else if (s == task.step) pill.AddToClassList("now");
                stepPills.Add(pill);
            }
            card.Add(stepPills);

            // ปุ่มเลือกเพื่อนร่วมกลุ่ม (เฉพาะหน่วยงานกลุ่ม) และปุ่มขอครูผ่อนผันวันส่ง (แสดงเฉพาะเมื่อสนิทถึงเกณฑ์)
            var projTeacher = StudyPlan.TeacherOf(_state, info.SubjectId);
            var projTRel = projTeacher != null ? PeopleSystem.FindTeacherRelation(_state, projTeacher.id) : null;
            int termNow = StudyPlan.CurrentTermNumber(_state);
            bool canGrace = !task.graceExtended && projTRel != null &&
                            StudyPlan.TeacherBondLevel(projTRel) >= 3 &&
                            projTRel.graceUsedTerm != termNow;
            var utilRow = Box("st-teacher-actions");
            if (task.isGroupWork)
            {
                var teamBtn = Box("st-teacher-act-btn");
                if (!canGrace) teamBtn.AddToClassList("last");
                int cnt = task.teamIds?.Length ?? 0;
                teamBtn.Add(Text(cnt > 0 ? Loc.Format("game.study.proj.team_picked", cnt) : Loc.Get("game.study.proj.pick_team"), "st-teacher-act-txt", "bold"));
                Tap(teamBtn, () => OpenGroupTeamSheet(task));
                utilRow.Add(teamBtn);
            }
            if (canGrace)
            {
                var graceBtn = Box("st-teacher-act-btn", "last");
                graceBtn.Add(Text(Loc.Get("game.teacher.grace.btn"), "st-teacher-act-txt", "medium"));
                Tap(graceBtn, () =>
                {
                    var gr = StudyPlan.TryAskTeacherGrace(_state, task.id);
                    string gMsg = StudyPlan.FormatTaskResult(_state, gr);
                    if (gr.Ok) { SaveQuiet(); CloseOverlay(); Refresh(); }
                    if (!string.IsNullOrEmpty(gMsg)) _toast?.Invoke(gMsg);
                });
                utilRow.Add(graceBtn);
            }
            if (utilRow.childCount > 0) card.Add(utilRow);

            string scnKey = "game.study.proj." + info.Category + "." + info.Stage;
            var scnBox = Box("st-quiz-box");
            scnBox.Add(Text(Loc.Get(scnKey + ".title"), "st-quiz-q", "bold"));
            scnBox.Add(Text(Loc.Get(scnKey + ".desc"), "st-sheet-sub"));
            card.Add(scnBox);

            string optBase = info.Stage == StudyPlan.StageBuild
                ? "game.study.proj.opt.build." + info.Category
                : "game.study.proj.opt." + info.Stage;
            bool frame = info.Stage == StudyPlan.StageFrame;
            bool build = info.Stage == StudyPlan.StageBuild;
            int mastery = st.understanding[info.SubjectIndex];

            // ปุ่มทึบสีประจำวิชา ชื่อใหญ่กึ่งกลาง ค่าใช้จ่ายเป็นไอคอนใต้ชื่อ ไม่มีคำอธิบายย่อย (ผู้ออกแบบสั่ง 2026-12-11)
            string tone = "subj-" + info.SubjectId;
            AddApproachOption(card, task.id, StudyPlan.ApproachThorough, Loc.Get(optBase + ".thorough"), tone,
                info.ThoroughStudyCost, info.ThoroughMainCost, 0, st, p, info.ThoroughMainOnly);
            AddApproachOption(card, task.id, StudyPlan.ApproachResource, Loc.Get(optBase + ".resource"), tone,
                info.ResourceStudyCost, info.ResourceMainCost, info.ResourceMoneyCost, st, p, info.ResourceMainOnly);
            AddApproachOption(card, task.id, StudyPlan.ApproachRush, Loc.Get(optBase + ".rush"), tone,
                info.RushStudyCost, info.RushMainCost, 0, st, p);
        }

        void OpenGroupTeamSheet(StudyTask task)
        {
            CloseOverlay();
            var (_, sheet) = CreateBottomSheet();
            var picked = new HashSet<int>(task.teamIds ?? new int[0]);
            var refused = new HashSet<int>(task.refusedTeamIds ?? new int[0]);

            var head = Box("st-sheet-head");
            var titles = Box("st-sheet-titles");
            titles.Add(Text(Loc.Get("game.study.proj.team_title"), "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Get("game.study.proj.team_sub"), "st-sheet-sub"));
            head.Add(titles);
            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => OpenProjectStepModal(task));
            head.Add(close);
            sheet.Add(head);

            if (picked.Count == 0)
            {
                var soloWarn = Box("st-proj-solo-warn");
                soloWarn.Add(Text(Loc.Get("game.study.proj.solo_warn"), "st-proj-solo-warn-txt", "medium"));
                sheet.Add(soloWarn);
            }

            var randBtn = Box("st-proj-rand-btn");
            randBtn.Add(EmojiLabel("🎲", "st-proj-rand-icon"));
            randBtn.Add(Text(Loc.Get("game.study.proj.random_assign_btn"), "st-proj-rand-txt", "bold"));
            Tap(randBtn, () =>
            {
                StudyPlan.AutoAssignRandomGroupTeam(_state, task.id);
                SaveQuiet();
                _toast?.Invoke(Loc.Get("game.study.proj.random_assigned"));
                OpenGroupTeamSheet(task);
            });
            sheet.Add(randBtn);

            var peers = GetKnownPeerStudents()
                .Where(s => s.room == _state.world.playerRoom)
                .OrderByDescending(s => picked.Contains(s.id) ? 2 : refused.Contains(s.id) ? -1 : 0)
                .ThenByDescending(s => StudyPlan.NpcHasAptitude(_state, s, task.subject) ? 1 : 0)
                .ThenByDescending(s => StudyPlan.NpcSubjectScore(_state, s, task.subject))
                .ToList();

            var scroll = VerticalScroll("st-friend-list");

            foreach (var mate in peers)
            {
                bool apt = StudyPlan.NpcHasAptitude(_state, mate, task.subject);
                bool isPicked = picked.Contains(mate.id);
                bool isRefused = refused.Contains(mate.id);
                var rel = PeopleSystem.FindStudentRelation(_state, mate.id);
                string closeStatusLabel = Loc.Get("game.soc.st.close." + SocialSystem.EvaluateCloseStatus(_state, mate, rel).Id).Replace("\n", "");

                var row = Box("st-friend-row");
                if (isPicked) row.AddToClassList("selected");
                if (isRefused) row.AddToClassList("refused");
                var av = Box("st-friend-av");
                var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, mate) };
                chibi.AddToClassList("gm-avatar-chibi");
                av.Add(chibi);
                row.Add(av);

                var info = Box("st-friend-info");
                info.Add(Text(GameText.FullName(mate) + (apt ? " ⭐" : ""), "st-friend-name", "bold"));
                info.Add(Text(Loc.Format("game.study.proj.team_stat", StudyPlan.NpcSubjectScore(_state, mate, task.subject)) + " (" + closeStatusLabel + ")", "st-friend-sub"));
                row.Add(info);

                var tagIcon = Icon(isPicked ? LineIconKind.Check : isRefused ? LineIconKind.Close : LineIconKind.Plus, "st-friend-tag-icon");
                row.Add(tagIcon);

                int fid = mate.id;
                Tap(row, () =>
                {
                    var inv = StudyPlan.TryInviteProjectMate(_state, task.id, fid);
                    if (!string.IsNullOrEmpty(inv.Message)) _toast?.Invoke(inv.Message);
                    SaveQuiet();
                    OpenGroupTeamSheet(task);
                });
                scroll.Add(row);
            }
            sheet.Add(scroll);

            var ok = Box("st-modal-cta");
            ok.Add(Text(Loc.Get("game.placement.ok"), "st-modal-cta-label", "bold"));
            Tap(ok, () => OpenProjectStepModal(task));
            sheet.Add(ok);
        }

        void AddApproachOption(
            VisualElement host, int taskId, string approachId, string title, string tone,
            int studyCost, int mainCost, int moneyCost, StudyState st, PlayerState p, bool mainOnly = false)
        {
            bool useMain = mainOnly || st.studyEnergy < studyCost;
            bool enoughEnergy = !useMain || p.energy >= mainCost;
            bool enoughMoney = p.money >= moneyCost;
            bool canDo = enoughEnergy && enoughMoney;

            var costs = new List<(LineIconKind, string)>
            {
                useMain ? (LineIconKind.Bolt, mainCost.ToString()) : (LineIconKind.Book, studyCost.ToString()),
            };
            if (moneyCost > 0) costs.Add((LineIconKind.Coin, GameText.Number(moneyCost)));
            var opt = SocialModals.ChoiceButton(title, tone, costs);
            if (!canDo) opt.AddToClassList("disabled");

            Tap(opt, () =>
            {
                var res = StudyPlan.SubmitProjectStep(_state, taskId, approachId, useMain);
                string msg = StudyPlan.FormatTaskResult(_state, res);
                if (res.Ok)
                {
                    SaveQuiet();
                    CloseOverlay();
                    _onStateChanged?.Invoke();
                    Refresh();
                }
                if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
            });
            host.Add(opt);
        }

        void OpenCopyFriendSheet(StudyTask task)
        {
            CloseOverlay();
            var (_, sheet) = CreateBottomSheet();
            string subjName = StudyPlan.SubjectName(_state, task.subject);

            var head = Box("st-sheet-head");
            var titles = Box("st-sheet-titles");
            titles.Add(Text(Loc.Format("game.study.copy.sheet_title", subjName), "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Format("game.study.copy.sheet_sub", GameCatalog.CopyHomeworkEnergyCost), "st-sheet-sub"));
            head.Add(titles);
            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            sheet.Add(head);

            var knownStudents = GetKnownPeerStudents()
                .OrderByDescending(s => StudyPlan.CanCopyHomeworkFrom(_state, s, out _, out _) ? 1 : 0)
                .ThenByDescending(s => StudyPlan.NpcSubjectScore(_state, s, task.subject))
                .ToList();

            if (knownStudents.Count == 0)
            {
                sheet.Add(Text(Loc.Get("game.study.friend.none"), "st-empty-label"));
                return;
            }

            var scroll = VerticalScroll("st-friend-list");

            foreach (var friend in knownStudents)
            {
                bool ok = StudyPlan.CanCopyHomeworkFrom(_state, friend, out string reasonKey, out int minClose);
                int fScore = StudyPlan.NpcSubjectScore(_state, friend, task.subject);
                bool apt = StudyPlan.NpcHasAptitude(_state, friend, task.subject);
                var row = Box("st-friend-row");
                if (!ok) row.AddToClassList("disabled");

                var av = Box("st-friend-av");
                var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, friend) };
                chibi.AddToClassList("gm-avatar-chibi");
                av.Add(chibi);
                row.Add(av);

                var info = Box("st-friend-info");
                var nameRow = Box("st-friend-name-row");
                nameRow.Add(Text(GameText.FullName(friend), "st-friend-name", "bold"));
                if (apt) nameRow.Add(EmojiLabel("⭐", "st-friend-star"));
                info.Add(nameRow);
                string sub = ok
                    ? Loc.Format("game.study.copy.friend_stat", fScore)
                    : Loc.Format(reasonKey, minClose);
                info.Add(Text(sub, "st-friend-sub"));
                row.Add(info);

                var costRow = Box("st-friend-costs");
                costRow.Add(Icon(LineIconKind.Bolt, "st-friend-cost-icon"));
                costRow.Add(Text(GameCatalog.CopyHomeworkEnergyCost.ToString(), "st-friend-tag", "bold"));
                row.Add(costRow);

                int fId = friend.id;
                Tap(row, () =>
                {
                    var res = StudyPlan.TryCopyHomework(_state, fId, task.id);
                    string msg = StudyPlan.FormatTaskResult(_state, res);
                    if (res.Ok)
                    {
                        SaveQuiet();
                        CloseOverlay();
                        _onStateChanged?.Invoke();
                        Refresh();
                    }
                    if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                });
                scroll.Add(row);
            }
            sheet.Add(scroll);
        }

        void OpenTutorFriendSheet(int subjectIndex)
        {
            CloseOverlay();
            var (_, sheet) = CreateBottomSheet();
            string subjName = StudyPlan.SubjectName(_state, subjectIndex);

            var head = Box("st-sheet-head");
            var titles = Box("st-sheet-titles");
            titles.Add(Text(Loc.Format("game.study.tutor.sheet_title", subjName), "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Format("game.study.tutor.sheet_sub", GameCatalog.TutorMainEnergyCost, GameCatalog.TutorStudyEnergyCost), "st-sheet-sub"));
            head.Add(titles);
            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            sheet.Add(head);

            var knownStudents = GetKnownPeerStudents()
                .OrderByDescending(s => StudyPlan.CanTutorWithFriend(_state, s, subjectIndex, out _, out _) ? 1 : 0)
                .ThenByDescending(s => StudyPlan.NpcHasAptitude(_state, s, subjectIndex) ? 1 : 0)
                .ThenByDescending(s => StudyPlan.NpcSubjectScore(_state, s, subjectIndex))
                .ToList();

            if (knownStudents.Count == 0)
            {
                sheet.Add(Text(Loc.Get("game.study.friend.none"), "st-empty-label"));
                return;
            }

            var scroll = VerticalScroll("st-friend-list");

            foreach (var friend in knownStudents)
            {
                bool ok = StudyPlan.CanTutorWithFriend(_state, friend, subjectIndex, out string reasonKey, out int minClose);
                int fScore = StudyPlan.NpcSubjectScore(_state, friend, subjectIndex);
                bool apt = StudyPlan.NpcHasAptitude(_state, friend, subjectIndex);
                var row = Box("st-friend-row");
                if (!ok) row.AddToClassList("disabled");

                var av = Box("st-friend-av");
                var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, friend) };
                chibi.AddToClassList("gm-avatar-chibi");
                av.Add(chibi);
                row.Add(av);

                var info = Box("st-friend-info");
                var nameRow = Box("st-friend-name-row");
                nameRow.Add(Text(GameText.FullName(friend), "st-friend-name", "bold"));
                if (apt) nameRow.Add(EmojiLabel("⭐", "st-friend-star"));
                info.Add(nameRow);
                int snackMoney = StudyPlan.TutorMoneyCostOf(_state, friend);
                string snackTag = snackMoney > 0
                    ? Loc.Format("game.study.tutor.snack_tag", snackMoney)
                    : Loc.Get("game.study.tutor.free_tag");
                string sub = ok
                    ? Loc.Format("game.study.tutor.friend_stat", fScore) + " | " + snackTag
                    : reasonKey == "game.study.tutor.cooldown"
                        ? StudyPlan.TutorCooldownText(_state, friend.id, subjectIndex)
                        : Loc.Format(reasonKey, minClose);
                info.Add(Text(sub, "st-friend-sub"));
                row.Add(info);

                int sCost = Math.Max(1, GameCatalog.TutorStudyEnergyCost - (apt ? 1 : 0));
                var costRow = Box("st-friend-costs");
                costRow.Add(Icon(LineIconKind.Bolt, "st-friend-cost-icon"));
                costRow.Add(Text(GameCatalog.TutorMainEnergyCost.ToString(), "st-friend-tag", "bold"));
                var bookIc = Icon(LineIconKind.Book, "st-friend-cost-icon");
                bookIc.AddToClassList("gap");
                costRow.Add(bookIc);
                costRow.Add(Text(sCost.ToString(), "st-friend-tag", "bold"));
                if (snackMoney > 0)
                    costRow.Add(Text(snackMoney + "฿", "st-friend-tag", "gap", "bold"));
                row.Add(costRow);

                int fId = friend.id;
                Tap(row, () =>
                {
                    var res = StudyPlan.TryTutorWithFriend(_state, fId, subjectIndex);
                    string msg = StudyPlan.FormatTaskResult(_state, res);
                    if (res.Ok)
                    {
                        SaveQuiet();
                        CloseOverlay();
                        _onStateChanged?.Invoke();
                        Refresh();
                    }
                    if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                });
                scroll.Add(row);
            }
            sheet.Add(scroll);
        }

        List<Student> GetKnownPeerStudents()
        {
            var list = new List<Student>();
            if (_state?.relations == null || _state.world?.students == null) return list;
            foreach (var r in _state.relations)
            {
                if (r == null || !r.known || r.student < 0 || r.student >= _state.world.students.Count) continue;
                if (r.student == _state.player.studentId) continue;
                list.Add(_state.world.students[r.student]);
            }
            return list;
        }

        // ================= 5. ดูเนื้อหาการเรียนเฉพาะรายวิชา (เมื่อเลือกกดเข้าไปในวิชานั้น + อ่านล่วงหน้า Pre-Study) =================

        public void OpenSyllabusModal(int subjectIndex)
        {
            CloseOverlay();
            int sIdx = Mathf.Clamp(subjectIndex, 0, GameCatalog.Subjects.Length - 1);
            string subject = GameCatalog.Subjects[sIdx];
            string subjName = StudyPlan.SubjectName(_state, sIdx);
            int grade = StudyPlan.CurrentGrade(_state);
            int termInYr = StudyPlan.CurrentTermInYear(_state);
            int curWeek = StudyPlan.WeekInTerm(_state);
            string track = CurriculumCatalog.EffectiveTrack(_state);

            var (scrim, card) = CreateCenterModal(allowScrimClose: false);
            Tap(scrim, () => OpenSubjectSheet(sIdx));

            void Render()
            {
                card.Clear();
                var head = Box("st-sheet-head");
                var bigBadge = Box("st-sheet-subj-badge", "subj-" + subject);
                bigBadge.Add(EmojiLabel(StudyPlan.SubjectEmoji(subject), "st-sheet-subj-emoji"));
                head.Add(bigBadge);

                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format("game.study.syllabus.subj_title", subjName, grade, termInYr), "st-sheet-title", "bold"));
                titles.Add(Text(Loc.Format("game.study.syllabus.subj_sub", curWeek, StudyPlan.CreditText(_state, sIdx)), "st-sheet-sub"));
                head.Add(titles);

                var close = Box("gm-stat-popup-close");
                close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
                Tap(close, () => OpenSubjectSheet(sIdx));
                head.Add(close);
                card.Add(head);

                var scroll = VerticalScroll("st-modal-scroll");

                var units = CurriculumCatalog.TermUnitsForSubject(grade, termInYr, track, sIdx);
                var nextUp = StudyPlan.NextUnitOf(_state, sIdx);
                foreach (var u in units)
                {
                    bool isNow = curWeek >= u.FromWeek && curWeek <= u.ToWeek;
                    bool isDone = curWeek > u.ToWeek;
                    bool isPrepped = StudyPlan.IsUnitPreStudied(_state, u.Id);

                    var row = Box("st-syllabus-row");
                    if (isNow) row.AddToClassList("now");
                    else if (isDone) row.AddToClassList("done");

                    var top = Box("st-syllabus-top");
                    string wkLbl = u.FromWeek == u.ToWeek
                        ? Loc.Format("game.study.syllabus.wk_one", u.FromWeek)
                        : Loc.Format("game.study.syllabus.wk_range", u.FromWeek, u.ToWeek);
                    if (isNow) wkLbl += " | " + Loc.Get("game.study.syllabus.now");
                    top.Add(Text(wkLbl, "st-syllabus-wk", "bold"));
                    top.Add(EmojiLabel(DifficultyStars(u.Difficulty), "st-syllabus-diff"));
                    row.Add(top);

                    row.Add(Text(u.LocalizedTitle, "st-unit-card-title", "bold"));
                    if (!string.IsNullOrEmpty(u.LocalizedTopics))
                        row.Add(Text(u.LocalizedTopics, "st-unit-card-sub"));
                    if (!string.IsNullOrEmpty(u.LocalizedParallel))
                        row.Add(Text("+ " + u.LocalizedParallel, "st-unit-card-sub"));

                    // ปุ่ม "อ่านเนื้อหาล่วงหน้า (Pre-Study)" สำหรับหน่วยถัดไปของวิชานี้
                    if (nextUp != null && u.Id == nextUp.Id && u.Track == "all")
                    {
                        int sCost = Math.Max(1, GameCatalog.PreStudyStudyCost - (_state.study.aptitude[sIdx] >= 1 ? 1 : 0));
                        int mCost = Math.Max(3, GameCatalog.PreStudyMainCost - (_state.study.aptitude[sIdx] >= 1 ? 2 : 0));
                        bool useMain = _state.study.studyEnergy < sCost;

                        var preBtn = Box("st-prestudy-btn");
                        if (isPrepped) preBtn.AddToClassList("done");
                        var preLeft = Text(
                            isPrepped ? Loc.Get("game.study.syllabus.prepped_tag") : Loc.Get("game.study.syllabus.prep_btn"),
                            "st-prestudy-txt", "st-prestudy-left", "bold");
                        preBtn.Add(preLeft);
                        if (!isPrepped)
                        {
                            var costBox = Box("st-prestudy-cost");
                            costBox.Add(EmojiLabel(useMain ? "⚡" : "📘", "st-stance-cost-emoji"));
                            costBox.Add(Text((useMain ? mCost : sCost).ToString(), "st-prestudy-txt", "bold"));
                            preBtn.Add(costBox);

                            int subjCap = sIdx;
                            Tap(preBtn, () =>
                            {
                                var res = StudyPlan.TryPreStudyUnit(_state, subjCap, useMain);
                                string msg = StudyPlan.FormatTaskResult(_state, res);
                                if (res.Ok) { SaveQuiet(); _onStateChanged?.Invoke(); Refresh(); Render(); }
                                if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                            });
                        }
                        row.Add(preBtn);
                    }
                    scroll.Add(row);
                }
                card.Add(scroll);

                var backBtn = Box("st-modal-cta");
                backBtn.Add(Text(Loc.Get("game.study.syllabus.back_subj"), "st-modal-cta-label", "bold"));
                Tap(backBtn, () => OpenSubjectSheet(sIdx));
                card.Add(backBtn);
            }

            Render();
        }

        // ================= 6. ห้องสอบโฉมใหม่ (8 วิชา วิชาละ 1–3 ข้อ + แต้มสมาธิ 🧠) & สมุดพก GPA/GPAX =================

        public void OpenExamSessionModal()
        {
            var st = StudyPlan.Ensure(_state);
            if (st.pendingExamKind == StudyPlan.ExamNone) return;
            CloseOverlay();

            var bank = GetQuestionBank();
            var session = StudyPlan.DrawExamSession(_state, bank);
            if (session.Challenges.Count == 0)
            {
                StudyPlan.AutoResolvePendingExam(_state);
                SaveQuiet();
                _onStateChanged?.Invoke();
                Refresh();
                return;
            }

            var (_, card) = CreateCenterModal(allowScrimClose: false);
            int qIndex = 0;
            int focusLeft = session.FocusTokens;
            bool finished = false;
            int examAvg = 0;
            var correctMap = new Dictionary<int, int>();
            var totalMap = new Dictionary<int, int>();
            var focusUsedOnQ = new HashSet<int>();
            string[] letters = { "A", "B", "C", "D" };

            void Render()
            {
                card.Clear();
                bool isFinal = session.ExamKind == StudyPlan.ExamFinal;
                var head = Box("st-sheet-head");
                var bigBadge = Box("st-sheet-subj-badge");
                bigBadge.Add(EmojiLabel("📝", "st-sheet-subj-emoji"));
                head.Add(bigBadge);

                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format(isFinal ? "game.study.exam.title_final" : "game.study.exam.title_midterm", session.Term),
                    "st-sheet-title", "bold"));
                titles.Add(Text(finished ? Loc.Get("game.study.exam.result_sub") : Loc.Format("game.study.exam.sub_v4", session.Challenges.Count), "st-sheet-sub"));
                head.Add(titles);
                card.Add(head);

                if (finished)
                {
                    var hero = Box("st-rep-hero");
                    var col = Box();
                    col.Add(Text(Loc.Format("game.study.exam.result_title", examAvg), "st-sheet-title", "bold"));
                    hero.Add(col);
                    card.Add(hero);

                    var scroll = VerticalScroll("st-modal-scroll");
                    for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                    {
                        string subj = GameCatalog.Subjects[i];
                        int sc = isFinal ? StudyPlan.FinalScoreInt(st, i) : StudyPlan.MidtermScoreInt(st, i);
                        var r = Box("st-rep-row");
                        var sCol = Box("st-rep-subj");
                        sCol.Add(EmojiLabel(StudyPlan.SubjectEmoji(subj), "st-task-subj-emoji"));
                        sCol.Add(Text(StudyPlan.SubjectName(_state, i), "st-rep-subj-txt", "medium"));
                        r.Add(sCol);
                        var gPill = Box("st-rep-grade");
                        if (sc >= 15) gPill.AddToClassList("good");
                        else if (sc < 10) gPill.AddToClassList("bad");
                        gPill.Add(Text(sc + "/20", "st-rep-grade-txt", "bold"));
                        r.Add(gPill);
                        scroll.Add(r);
                    }
                    card.Add(scroll);

                    var okBtn = Box("st-modal-cta");
                    okBtn.Add(Text(Loc.Get("game.placement.ok"), "st-modal-cta-label", "bold"));
                    Tap(okBtn, () =>
                    {
                        SaveQuiet();
                        CloseOverlay();
                        _onStateChanged?.Invoke();
                        Refresh();
                    });
                    card.Add(okBtn);
                    return;
                }

                if (_state.player.fatigue >= 65)
                {
                    var fog = Box("st-exam-fog");
                    fog.Add(Text(Loc.Format("game.study.exam.fog_warn", _state.player.fatigue), "st-exam-fog-txt", "medium"));
                    card.Add(fog);
                }

                var ch = session.Challenges[qIndex];
                card.Add(Text(Loc.Format("game.study.exam.progress", StudyPlan.SubjectName(_state, ch.SubjectIndex), qIndex + 1, session.Challenges.Count),
                    "st-exam-prog", "bold"));

                // แถบแต้มสมาธิในห้องสอบ 🧠 (กดใช้ 1 แต้มเพื่อตัดชอยส์หลอก 1 ข้อในข้อสอบ 4 ตัวเลือก!)
                var fBar = Box("st-focus-bar");
                fBar.Add(Text(Loc.Format("game.study.exam.focus_left", focusLeft), "st-quiz-hint-text", "bold"));
                bool canUseFocus = focusLeft > 0 && !focusUsedOnQ.Contains(qIndex) &&
                                   ch.Kind == CurriculumQuestionBank.KindMcq && ch.EliminatedCount < 2;
                var fBtn = Box("st-focus-btn");
                if (!canUseFocus) fBtn.AddToClassList("disabled");
                fBtn.Add(Text(Loc.Get("game.study.exam.use_focus"), "st-focus-btn-txt", "bold"));
                if (canUseFocus)
                {
                    Tap(fBtn, () =>
                    {
                        var availWrong = Enumerable.Range(0, ch.Choices.Length)
                            .Where(k => k != ch.AnswerIndex && !ch.Eliminated[k]).ToList();
                        if (availWrong.Count > 0)
                        {
                            ch.Eliminated[availWrong[0]] = true;
                            ch.EliminatedCount++;
                            focusLeft--;
                            focusUsedOnQ.Add(qIndex);
                            Render();
                        }
                    });
                }
                fBar.Add(fBtn);
                card.Add(fBar);

                if (ch.FromTeacherHint)
                {
                    var hint = Box("st-quiz-hint");
                    hint.Add(Text(Loc.Get("game.study.exam.teacher_hint_hit"), "st-quiz-hint-text", "bold"));
                    card.Add(hint);
                }
                else if (ch.FromClassGuide)
                {
                    var guide = Box("st-quiz-hint", "guide");
                    guide.Add(Text(Loc.Get("game.study.quiz.guide_hint"), "st-quiz-hint-text", "bold"));
                    card.Add(guide);
                }

                var qBox = Box("st-quiz-box");
                if (!string.IsNullOrEmpty(ch.UnitTitle))
                    qBox.Add(Text(ch.UnitTitle, "st-sheet-sub"));
                qBox.Add(Text(ch.Prompt, "st-quiz-q", "bold"));
                card.Add(qBox);

                string[] lset = ch.Kind == CurriculumQuestionBank.KindTrueFalse ? new[] { "✅", "❌" } : letters;
                for (int i = 0; i < ch.Choices.Length; i++)
                {
                    int idx = i;
                    bool elim = ch.Eliminated != null && i < ch.Eliminated.Length && ch.Eliminated[i];
                    var row = Box("st-quiz-choice");
                    if (elim) row.AddToClassList("eliminated");

                    var letBox = Box("st-quiz-letter");
                    letBox.Add(Text(lset[i % lset.Length], "st-quiz-letter-txt", "bold"));
                    row.Add(letBox);
                    row.Add(Text(ch.Choices[i], "st-quiz-choice-txt", "medium"));
                    if (elim) row.Add(Text(Loc.Get("game.study.quiz.eliminated"), "st-quiz-elim-tag", "bold"));

                    if (!elim)
                    {
                        Tap(row, () =>
                        {
                            totalMap[ch.SubjectIndex] = (totalMap.TryGetValue(ch.SubjectIndex, out int t0) ? t0 : 0) + 1;
                            if (idx == ch.AnswerIndex)
                                correctMap[ch.SubjectIndex] = (correctMap.TryGetValue(ch.SubjectIndex, out int c0) ? c0 : 0) + 1;
                            qIndex++;
                            if (qIndex >= session.Challenges.Count)
                            {
                                examAvg = StudyPlan.SubmitExamSession(_state, correctMap, totalMap);
                                finished = true;
                                SfxPlayer.Play(SfxId.Positive);
                            }
                            Render();
                        });
                    }
                    card.Add(row);
                }
            }

            Render();
        }

        public void OpenReportCardModal(TermReport report)
        {
            if (report == null) return;
            CloseOverlay();
            var (_, card) = CreateCenterModal(allowScrimClose: true);
            SfxPlayer.Play(SfxId.PageFlip);
            string activeTab = "grades";

            void Render()
            {
                card.Clear();
                var head = Box("st-sheet-head");
                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format("game.report.title", report.grade, report.termInYear > 0 ? report.termInYear : report.term), "st-sheet-title", "bold"));
                titles.Add(Text(Loc.Format("game.report.sub", GameText.RoomLabel(_state.MyRoom)), "st-sheet-sub"));
                head.Add(titles);
                var close = Box("gm-stat-popup-close");
                close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
                Tap(close, () =>
                {
                    CloseOverlay();
                    if (ClubStorySystem.HasPendingTermSummary(_state))
                        OpenClubTermSummaryModal(() =>
                        {
                            if (_state.study?.pendingPromotion != null && _state.study.pendingPromotion.active)
                                OpenPromotionModal();
                        });
                    else if (_state.study?.pendingPromotion != null && _state.study.pendingPromotion.active)
                        OpenPromotionModal();
                });
                head.Add(close);
                card.Add(head);

                bool isHonor = report.cleanRecord && report.top5 != null && report.top5.Exists(h => h.isPlayer);
                var hero = Box("st-rep-hero");
                if (isHonor) hero.AddToClassList("honor");
                else if (!report.cleanRecord) hero.AddToClassList("defect");

                var gpaCol = Box();
                gpaCol.Add(Text("GPA " + StudyPlan.FormatGpa(report.gpaX100), "st-rep-gpa-num", "bold"));
                string gpaxStr = "GPAX " + StudyPlan.FormatGpa(report.gpaxX100 > 0 ? report.gpaxX100 : report.gpaX100);
                string statusSub = isHonor
                    ? Loc.Format("game.report.honor_congrats", report.playerRank) + " | " + gpaxStr
                    : !report.cleanRecord
                        ? Loc.Get("game.report.defect_note") + " | " + gpaxStr
                        : Loc.Format("game.report.total_score", report.totalScore) + " | " + gpaxStr;
                gpaCol.Add(Text(statusSub, "st-rep-gpa-sub", "medium"));
                hero.Add(gpaCol);

                var rankCol = Box("st-rep-rank-box");
                rankCol.Add(Text("#" + report.playerRank + "/" + report.totalStudents, "st-rep-rank-num", "bold"));
                rankCol.Add(Text(Loc.Get("game.report.rank_label"), "st-rep-rank-sub"));
                hero.Add(rankCol);
                card.Add(hero);

                var tabs = Box("st-rep-tabs");
                var tabGrades = Box("st-rep-tab");
                tabGrades.EnableInClassList("on", activeTab == "grades");
                tabGrades.Add(Text(Loc.Get("game.report.tab.grades"), "st-rep-tab-txt", activeTab == "grades" ? "bold" : "medium"));
                Tap(tabGrades, () => { activeTab = "grades"; Render(); });
                tabs.Add(tabGrades);

                var tabHonor = Box("st-rep-tab");
                tabHonor.EnableInClassList("on", activeTab == "honor");
                tabHonor.Add(Text(Loc.Get("game.report.tab.honor"), "st-rep-tab-txt", activeTab == "honor" ? "bold" : "medium"));
                Tap(tabHonor, () => { activeTab = "honor"; Render(); });
                tabs.Add(tabHonor);
                card.Add(tabs);

                var scroll = VerticalScroll("st-modal-scroll");

                if (activeTab == "grades")
                {
                    for (int i = 0; i < GameCatalog.Subjects.Length && i < report.grades.Length; i++)
                    {
                        string subj = GameCatalog.Subjects[i];
                        string gCode = report.grades[i];
                        bool isBad = gCode == "0" || gCode == "I" || gCode == "MS";
                        bool isTop = gCode == "4" || gCode == "3.5";
                        int hc = report.halfCredits != null && i < report.halfCredits.Length ? report.halfCredits[i] : StudyPlan.HalfCreditsOf(_state, i);
                        int bump = report.gradeBumped != null && i < report.gradeBumped.Length ? report.gradeBumped[i] : 0;

                        var r = Box("st-rep-row");
                        var sCol = Box("st-rep-subj");
                        sCol.Add(EmojiLabel(StudyPlan.SubjectEmoji(subj), "st-task-subj-emoji"));
                        string label = StudyPlan.SubjectName(_state, i) + (bump > 0 ? " " + Loc.Get("game.report.grade_bumped_tag") : "");
                        sCol.Add(Text(label, "st-rep-subj-txt", "medium"));
                        r.Add(sCol);

                        r.Add(Text(CurriculumCatalog.FormatHalfCredits(hc), "st-rep-cred"));
                        r.Add(Text(report.scores[i].ToString(), "st-rep-score", "bold"));

                        var gPill = Box("st-rep-grade");
                        if (isBad) gPill.AddToClassList("bad");
                        else if (isTop) gPill.AddToClassList("good");
                        gPill.Add(Text(StudyPlan.DisplayGradeLabel(gCode), "st-rep-grade-txt", "bold"));
                        r.Add(gPill);
                        scroll.Add(r);
                    }

                    var actRow = Box("st-rep-row");
                    var actLeft = Box("st-rep-subj");
                    actLeft.Add(EmojiLabel("🌱", "st-task-subj-emoji"));
                    actLeft.Add(Text(Loc.Get("game.report.activity_row"), "st-rep-subj-txt", "medium"));
                    actRow.Add(actLeft);
                    var actPill = Box("st-rep-grade");
                    actPill.AddToClassList(report.activityPass ? "good" : "bad");
                    actPill.Add(Text(Loc.Get(report.activityPass ? "game.report.grade.pass" : "game.report.grade.fail_act"), "st-rep-grade-txt", "bold"));
                    actRow.Add(actPill);
                    scroll.Add(actRow);
                }
                else
                {
                    string[] medals = { "🥇", "🥈", "🥉", "🏅", "🏅" };
                    if (report.top5 != null)
                    {
                        foreach (var entry in report.top5)
                        {
                            var row = Box("st-honor-row");
                            if (entry.isPlayer) row.AddToClassList("me");
                            row.Add(EmojiLabel(medals[Mathf.Clamp(entry.rank - 1, 0, medals.Length - 1)], "st-honor-rank"));

                            Student stObj = entry.studentId >= 0 && entry.studentId < _state.world.students.Count
                                ? _state.world.students[entry.studentId]
                                : null;

                            var av = Box("st-friend-av");
                            var chibi = new ChibiView
                            {
                                HeadOnly = true,
                                Data = entry.isPlayer
                                    ? _state.character.WithEmotion(PeopleSystem.EmotionOf(_state, _state.Me))
                                    : PeopleSystem.AppearanceOf(_state, stObj),
                            };
                            chibi.AddToClassList("gm-avatar-chibi");
                            av.Add(chibi);
                            row.Add(av);

                            var info = Box("st-friend-info");
                            string fullName = entry.isPlayer && !string.IsNullOrEmpty(_state.character?.FullName)
                                ? _state.character.FullName
                                : stObj != null ? GameText.FullName(stObj) : "";
                            info.Add(Text(fullName, "st-friend-name", "bold"));
                            string roomLbl = GameText.RoomLabel(report.grade, entry.roomNumber);
                            info.Add(Text(Loc.Format("game.report.honor_sub", roomLbl, entry.totalScore), "st-friend-sub"));
                            row.Add(info);

                            row.Add(Text(StudyPlan.FormatGpa(entry.gpaX100), "st-honor-gpa", "bold"));
                            if (stObj != null && !entry.isPlayer)
                            {
                                Tap(row, () =>
                                {
                                    CloseOverlay();
                                    _inspectStudent?.Invoke(stObj);
                                });
                            }
                            scroll.Add(row);
                        }
                    }
                }

                card.Add(scroll);

                var okBtn = Box("st-modal-cta");
                okBtn.Add(Text(Loc.Get("game.placement.ok"), "st-modal-cta-label", "bold"));
                Tap(okBtn, () =>
                {
                    CloseOverlay();
                    if (ClubStorySystem.HasPendingTermSummary(_state))
                        OpenClubTermSummaryModal(() =>
                        {
                            if (_state.study?.pendingPromotion != null && _state.study.pendingPromotion.active)
                                OpenPromotionModal();
                        });
                    else if (_state.study?.pendingPromotion != null && _state.study.pendingPromotion.active)
                        OpenPromotionModal();
                });
                card.Add(okBtn);
            }

            Render();
        }

        public void OpenClubTermSummaryModal(Action onDone = null)
        {
            // _clubView สร้างไว้ตั้งแต่ตัวสร้างของ StudyView แล้ว (เดิมเรียก EnsureClubView ที่ไม่มีอยู่จริง ทำให้คอมไพล์ไม่ผ่าน)
            if (_clubView == null) { onDone?.Invoke(); return; }
            _clubView.OpenTermSummaryModal(onDone);
        }

        // ================= 7. หน้าประกาศผลเลื่อนชั้น เปลี่ยนห้องสิ้นเทอม 2 & เลือกสาย ม.4 =================

        public void OpenPromotionModal()
        {
            var prom = _state?.study?.pendingPromotion;
            if (prom == null || !prom.active) return;
            CloseOverlay();

            var (_, card) = CreateCenterModal(allowScrimClose: false);
            SfxPlayer.Play(SfxId.Victory);
            string selected = prom.isM4Streaming
                ? (prom.eligibleM4Tracks.Count > 0 ? prom.eligibleM4Tracks[0] : CurriculumCatalog.TrackArtsGeneral)
                : (prom.canOptDown && !prom.mustOptDownPoor ? GradePromotionSystem.ChoiceStaySpecial : GradePromotionSystem.ChoiceRegular);

            void Render()
            {
                card.Clear();
                var head = Box("st-sheet-head");
                var bigBadge = Box("st-sheet-subj-badge");
                bigBadge.Add(EmojiLabel("🏫", "st-sheet-subj-emoji"));
                head.Add(bigBadge);

                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format(prom.isM4Streaming ? "game.promo.m4_title" : "game.promo.title", prom.toGrade), "st-sheet-title", "bold"));
                titles.Add(Text(Loc.Format("game.promo.rank_sub", prom.yearlyRank, prom.totalInGrade), "st-sheet-sub"));
                head.Add(titles);
                card.Add(head);

                var scroll = VerticalScroll("st-modal-scroll");

                void AddChoice(string id, string title, string desc, bool disabled = false)
                {
                    var opt = Box("st-promo-opt");
                    if (selected == id) opt.AddToClassList("selected");
                    if (disabled) opt.AddToClassList("disabled");
                    opt.Add(Text(title, "st-proj-app-title", "bold"));
                    opt.Add(Text(desc, "st-proj-app-desc"));
                    if (!disabled) Tap(opt, () => { selected = id; Render(); });
                    scroll.Add(opt);
                }

                if (prom.isM4Streaming)
                {
                    foreach (string tr in CurriculumCatalog.HighSchoolTracks)
                    {
                        bool ok = prom.eligibleM4Tracks.Contains(tr);
                        string tName = Loc.Get("game.track." + tr);
                        string tDesc = ok ? Loc.Get("game.track." + tr + ".desc") : Loc.Get("game.promo.track_locked");
                        AddChoice(tr, tName, tDesc, disabled: !ok);
                    }
                }
                else
                {
                    string regRoomLbl = GameText.RoomLabel(prom.toGrade, prom.assignedRegularRoom);
                    if (prom.canOptDown)
                    {
                        string curSpecialLbl = GameText.RoomLabel(prom.toGrade, prom.oldRoomNumber);
                        AddChoice(GradePromotionSystem.ChoiceStaySpecial,
                            Loc.Format("game.promo.stay_special", curSpecialLbl),
                            prom.mustOptDownPoor ? Loc.Get("game.promo.cant_afford") : Loc.Get("game.promo.stay_special_desc"),
                            disabled: prom.mustOptDownPoor);
                        AddChoice(GradePromotionSystem.ChoiceRegular,
                            Loc.Format("game.promo.opt_down", regRoomLbl),
                            Loc.Get("game.promo.opt_down_desc"));
                    }
                    else
                    {
                        AddChoice(GradePromotionSystem.ChoiceRegular,
                            Loc.Format("game.promo.assigned_regular", regRoomLbl),
                            Loc.Format("game.promo.assigned_regular_desc", GameText.RoomLabel(prom.fromGrade, prom.oldRoomNumber), regRoomLbl));

                        if (prom.epOfferEligible)
                        {
                            AddChoice(GradePromotionSystem.ChoiceJoinEp,
                                Loc.Format("game.promo.offer_ep", prom.epOpenSeats),
                                prom.epAffordable
                                    ? Loc.Format("game.promo.offer_ep_desc", prom.epOptDownNpcCount, GameCatalog.EpAllowanceCut)
                                    : Loc.Get("game.promo.cant_afford"),
                                disabled: !prom.epAffordable);
                        }
                        if (prom.stemOfferEligible)
                        {
                            AddChoice(GradePromotionSystem.ChoiceJoinStem,
                                Loc.Format("game.promo.offer_stem", prom.stemOpenSeats),
                                prom.stemAffordable
                                    ? Loc.Format("game.promo.offer_stem_desc", prom.stemOptDownNpcCount, GameCatalog.StemAllowanceCut)
                                    : Loc.Get("game.promo.cant_afford"),
                                disabled: !prom.stemAffordable);
                        }
                    }
                }

                card.Add(scroll);

                var okBtn = Box("st-modal-cta");
                okBtn.Add(Text(Loc.Get("game.promo.confirm"), "st-modal-cta-label", "bold"));
                Tap(okBtn, () =>
                {
                    GradePromotionSystem.ApplyPromotionDecision(_state, selected);
                    SaveQuiet();
                    CloseOverlay();
                    _onStateChanged?.Invoke();
                    Refresh();
                });
                card.Add(okBtn);
            }

            Render();
        }

        // ================= 8. แผ่นรายวิชา (หน่วยเรียน + ความถนัด + ครูคลินิก/ใบ้ข้อสอบ + ท่าที) =================

        void OpenSubjectSheet(int subjectIndex)
        {
            CloseOverlay();
            var st = _state.study;
            string subject = GameCatalog.Subjects[subjectIndex];
            var teacher = StudyPlan.TeacherOf(_state, subject);
            var tRel = teacher != null ? PeopleSystem.FindTeacherRelation(_state, teacher.id) : null;
            int termScore = StudyPlan.TermTotalScore(st, subjectIndex);
            int mastery = st.understanding[subjectIndex];
            string current = st.stances[subjectIndex];
            int maxSkips = StudyPlan.MaxSkipsOf(subjectIndex);
            int grade = StudyPlan.CurrentGrade(_state);

            var (_, sheet) = CreateBottomSheet();
            sheet.AddToClassList("compact");

            var head = Box("st-sheet-head");
            var bigBadge = Box("st-sheet-subj-badge", "subj-" + subject);
            bigBadge.Add(EmojiLabel(StudyPlan.SubjectEmoji(subject), "st-sheet-subj-emoji"));
            head.Add(bigBadge);

            var headLeft = Box("st-sheet-titles");
            // หัวเรียบ: ชื่อวิชา + ไอคอนป้ายความถนัดเล็กๆ (แตะเพื่อดูคำอธิบาย) · บรรทัดรองแยกสองค่าด้วยระยะห่าง
            // การขาดเรียนบอกเฉพาะตอนใกล้เกินกำหนดผ่านแถบเตือนด้านล่าง
            var titleRow = Box("st-sheet-title-row");
            titleRow.Add(Text(StudyPlan.SubjectName(_state, subjectIndex), "st-sheet-title", "bold"));
            var ap = StudyPlan.GetAptitudeProgress(_state, subjectIndex);
            if (ap.Tier != 0)
            {
                var aptBadge = Box("st-sheet-apt-badge");
                LineIcon aptIcon;
                string aptDesc;
                if (ap.Tier >= 2)
                {
                    aptBadge.AddToClassList("mastery");
                    aptIcon = Icon(LineIconKind.Trophy, "st-sheet-apt-icon");
                    aptIcon.emphasized = true;
                    aptDesc = Loc.Get("game.study.apt.mastery_desc");
                }
                else if (ap.Tier == 1)
                {
                    aptIcon = Icon(LineIconKind.Star, "st-sheet-apt-icon");
                    aptIcon.emphasized = true;
                    aptDesc = Loc.Format("game.study.apt.strong_desc", Loc.Get("cc.apt.reason." + ap.ReasonKey));
                }
                else
                {
                    aptBadge.AddToClassList("weak");
                    aptIcon = Icon(LineIconKind.BookWarn, "st-sheet-apt-icon");
                    aptDesc = Loc.Get("game.study.apt.weak_desc");
                }
                aptBadge.Add(aptIcon);
                Tap(aptBadge, () => _toast?.Invoke(aptDesc));
                titleRow.Add(aptBadge);
            }
            headLeft.Add(titleRow);
            var subRow = Box("st-sheet-sub-row");
            subRow.Add(Text(Loc.Format("game.study.sheet.term_score", termScore), "st-sheet-sub"));
            subRow.Add(Text(Loc.Format("game.study.mastery_short", mastery), "st-sheet-sub", "gap"));
            headLeft.Add(subRow);
            // R17: วันเรียนย้ายจากการ์ดวิชามาอยู่ที่นี่
            headLeft.Add(Text(StudyPlan.ScheduleDaysLabel(subjectIndex), "st-sheet-sub"));
            head.Add(headLeft);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            sheet.Add(head);

            var body = VerticalScroll("st-sheet-scroll");
            sheet.Add(body);

            // กล่องหน่วยการเรียนรู้ปัจจุบัน + ปุ่มดูเนื้อหาทั้งเทอมเฉพาะวิชานี้ (แบบกระชับ)
            var curUnit = StudyPlan.CurrentUnitOf(_state, subjectIndex);
            // แถวเทาเรียบ: หัวข้อเล็ก "หน่วยการเรียนรู้ปัจจุบัน" + ชื่อหน่วย + ลูกศร แตะเพื่อดูเนื้อหาทั้งเทอม
            var uCard = Box("st-unit-card", "plain-link");
            var uHead = Box("st-unit-card-head");
            var uTitleCol = Box("st-sheet-teacher-info");
            uTitleCol.Add(Text(Loc.Get("game.study.sheet.current_unit"), "st-unit-card-sub"));
            string uTitleTxt = curUnit != null
                ? curUnit.LocalizedTitle
                : Loc.Format("game.study.syllabus.btn", grade, StudyPlan.CurrentTermInYear(_state));
            uTitleCol.Add(Text(uTitleTxt, "st-unit-card-title", "st-flex-wrap", "bold"));
            uHead.Add(uTitleCol);
            uHead.Add(Icon(LineIconKind.ChevronRight, "st-sheet-row-chevron"));
            uCard.Add(uHead);
            Tap(uCard, () => OpenSyllabusModal(subjectIndex));
            body.Add(uCard);

            // แจ้งเตือนหากครูสงสัยจากผลสอบวัดระดับ
            if (st.teacherDoubt != null && subjectIndex < st.teacherDoubt.Length && st.teacherDoubt[subjectIndex] > 0)
            {
                var dWarn = Box("st-sheet-warn");
                dWarn.Add(Icon(LineIconKind.BookWarn, "st-sheet-warn-icon"));
                dWarn.Add(Text(Loc.Get("game.study.doubt.sheet_note"), "st-sheet-warn-text", "medium"));
                body.Add(dWarn);
            }

            // แถบแสดงสัดส่วน 4 หมวดคะแนนประจำเทอม (20 + 30 + 10 + 40 = 100)
            // R17: กล่องเทาเดียว 4 ช่องคั่นด้วยเส้น ตัวเลขที่ได้ตัวหนา เพดานตัวเล็ก
            var buckets = Box("st-bucket-box");
            AddBucketCol(buckets, Loc.Get("game.study.bucket.class"), StudyPlan.ClassScoreInt(st, subjectIndex), GameCatalog.CapClassScore, true);
            AddBucketCol(buckets, Loc.Get("game.study.bucket.hw"), StudyPlan.HwScoreInt(st, subjectIndex), GameCatalog.CapHomeworkScore, false);
            AddBucketCol(buckets, Loc.Get("game.study.bucket.proj"), StudyPlan.ProjScoreInt(st, subjectIndex), GameCatalog.CapProjectScore, false);
            AddBucketCol(buckets, Loc.Get("game.study.bucket.exam"), StudyPlan.ExamScoreInt(st, subjectIndex), GameCatalog.CapMidtermScore + GameCatalog.CapFinalScore, false);
            body.Add(buckets);

            if (StudyPlan.IsExamReviewWeek(_state))
            {
                int rStudy = Math.Max(1, GameCatalog.ExamReviewStudyCost - (st.aptitude[subjectIndex] >= 1 ? 1 : 0));
                int rMain = Math.Max(4, GameCatalog.ExamReviewMainCost - (st.aptitude[subjectIndex] >= 1 ? 2 : 0));
                bool useMainRev = st.studyEnergy < rStudy;
                var revBtn = Box("st-review-btn");
                var rLeft = Box("st-tutor-left");
                rLeft.Add(EmojiLabel("📖", "st-option-cost-emoji"));
                rLeft.Add(Text(Loc.Get("game.study.review.btn"), "st-review-title", "bold"));
                revBtn.Add(rLeft);
                revBtn.Add(Text(useMainRev ? ("⚡" + rMain) : ("📘" + rStudy), "st-review-cost", "bold"));
                Tap(revBtn, () =>
                {
                    var res = StudyPlan.TryExamReview(_state, subjectIndex, useMainRev);
                    string msg = StudyPlan.FormatTaskResult(_state, res);
                    if (res.Ok) { SaveQuiet(); CloseOverlay(); _onStateChanged?.Invoke(); Refresh(); }
                    if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                });
                body.Add(revBtn);
            }

            if (teacher != null)
            {
                var teacherCard = Box("st-sheet-teacher");
                var avWrap = Box("st-sheet-teacher-avatar");
                var chibi = new ChibiView
                {
                    HeadOnly = true,
                    Data = PeopleSystem.AppearanceOf(_state, teacher),
                };
                chibi.AddToClassList("gm-avatar-chibi");
                avWrap.Add(chibi);
                teacherCard.Add(avWrap);

                int bondLv = StudyPlan.TeacherBondLevel(tRel);
                var tInfo = Box("st-sheet-teacher-info");
                tInfo.Add(Text(GameText.TeacherName(teacher), "st-sheet-teacher-name", "bold"));
                tInfo.Add(Text(Loc.Get(StudyPlan.ImpressionKey(_state, teacher)), "st-sheet-teacher-sub"));
                teacherCard.Add(tInfo);

                teacherCard.Add(Icon(LineIconKind.ChevronRight, "st-sheet-row-chevron"));

                Tap(teacherCard, () =>
                {
                    CloseOverlay();
                    _inspectTeacher?.Invoke(teacher);
                });
                body.Add(teacherCard);

                // แสดงปุ่มช่วยของครูเฉพาะเมื่อปลดล็อกเงื่อนไขจริงแล้ว (คลินิก Lv.2+ / ขอแนวข้อสอบ W9,W19 ที่ Lv.3+)
                bool clinicOk = StudyPlan.CanUseTeacherClinic(_state, subjectIndex, out _);
                bool canShowHint = StudyPlan.IsExamReviewWeek(_state) &&
                                   bondLv >= 3 &&
                                   !StudyPlan.HasTeacherExamHint(_state, subjectIndex);
                if (clinicOk || canShowHint)
                {
                    var tActRow = Box("st-teacher-actions");
                    if (clinicOk)
                    {
                        var clinicBtn = Box("st-teacher-act-btn");
                        if (!canShowHint) clinicBtn.AddToClassList("last");
                        clinicBtn.Add(Text(Loc.Get("game.teacher.clinic.btn"), "st-teacher-act-txt", "bold"));
                        Tap(clinicBtn, () =>
                        {
                            var res = StudyPlan.TryTeacherClinic(_state, subjectIndex);
                            string msg = StudyPlan.FormatTaskResult(_state, res);
                            if (res.Ok) { SaveQuiet(); CloseOverlay(); _onStateChanged?.Invoke(); Refresh(); }
                            if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                        });
                        tActRow.Add(clinicBtn);
                    }
                    if (canShowHint)
                    {
                        var hintBtn = Box("st-teacher-act-btn", "last");
                        hintBtn.Add(Text(Loc.Get("game.teacher.hint.btn"), "st-teacher-act-txt", "bold"));
                        Tap(hintBtn, () =>
                        {
                            var res = StudyPlan.TryAskTeacherExamHint(_state, subjectIndex);
                            string msg = StudyPlan.FormatTaskResult(_state, res);
                            if (res.Ok) { SaveQuiet(); CloseOverlay(); _onStateChanged?.Invoke(); Refresh(); }
                            if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg);
                        });
                        tActRow.Add(hintBtn);
                    }
                    body.Add(tActRow);
                }
            }

            // ปุ่มให้เพื่อนช่วยติววิชานี้: ติวแล้วยังขอซ้ำได้ เพื่อนที่เพิ่งติวให้ติดรอ cooldown ในรายชื่อแทน (ผู้ออกแบบสั่ง 2026-12-02)
            var tutorBtn = Box("st-tutor-btn");
            var tLeft = Box("st-tutor-left");
            tLeft.Add(Text(Loc.Get("game.study.tutor.ask_btn"), "st-tutor-title", "bold"));
            tutorBtn.Add(tLeft);
            {
                var costs = Box("st-tutor-costs");
                costs.Add(CostTag(LineIconKind.Book, GameCatalog.TutorStudyEnergyCost.ToString(), false));
                costs.Add(CostTag(LineIconKind.Bolt, GameCatalog.TutorMainEnergyCost.ToString(), true));
                tutorBtn.Add(costs);
                tutorBtn.Add(Icon(LineIconKind.ChevronRight, "st-sheet-row-chevron"));
                Tap(tutorBtn, () => OpenTutorFriendSheet(subjectIndex));
            }
            body.Add(tutorBtn);

            if (StudyPlan.IsSkipOut(st, subjectIndex))
            {
                var msRow = Box("st-sheet-warn");
                msRow.Add(Icon(LineIconKind.BookCrit, "st-sheet-warn-icon"));
                msRow.Add(Text(Loc.Get("game.study.sheet.ms_out"), "st-sheet-warn-text", "bold"));
                body.Add(msRow);
            }
            else if (st.skips[subjectIndex] >= StudyPlan.SkipWarnAtOf(subjectIndex))
            {
                var msWarn = Box("st-sheet-warn");
                msWarn.Add(Icon(LineIconKind.BookWarn, "st-sheet-warn-icon"));
                msWarn.Add(Text(Loc.Format("game.study.sheet.ms_near", maxSkips - st.skips[subjectIndex]), "st-sheet-warn-text", "medium"));
                body.Add(msWarn);
            }

            if (st.missedWorks[subjectIndex] > 0)
            {
                var warnRow = Box("st-sheet-warn");
                warnRow.Add(Icon(LineIconKind.BookWarn, "st-sheet-warn-icon"));
                warnRow.Add(Text(Loc.Format("game.study.sheet.missed_warn", st.missedWorks[subjectIndex]), "st-sheet-warn-text", "medium"));
                body.Add(warnRow);
            }

            var budgetRow = Box("st-sheet-budget");
            budgetRow.Add(Text(Loc.Get("game.study.sheet.choose_stance"), "st-sheet-section", "bold"));
            budgetRow.Add(Text(Loc.Format("game.study.sheet.energy_avail", st.studyEnergy, st.studyEnergyMax), "st-sheet-avail", "bold"));
            body.Add(budgetRow);

            bool hasToday = StudyPlan.HasClassOnDay(subjectIndex, _state.clock.day);
            foreach (var stance in StudyPlan.Stances)
            {
                bool on = stance.Id == current;
                var row = Box("st-option-row");
                row.EnableInClassList("on", on);

                var iconWrap = Box("st-option-badge");
                iconWrap.Add(EmojiLabel(stance.Emoji, "st-option-emoji"));
                row.Add(iconWrap);

                var textCol = Box("st-option-text");
                textCol.Add(Text(Loc.Get("game.study.stance." + stance.Id), "st-option-title", on ? "bold" : "medium"));
                textCol.Add(Text(Loc.Get("game.study.stance." + stance.Id + ".desc"), "st-option-sub"));
                // คำเตือนความเสี่ยงแยกเป็นบรรทัดของตัวเอง ไม่ต่อท้ายในวงเล็บ (วงเล็บเปิดเคยตกบรรทัดเดี่ยว)
                string risk = null;
                if (StudyPlan.IsStrict(teacher) && (stance.Id == StudyPlan.Chat || stance.Id == StudyPlan.Nap))
                    risk = Loc.Format("game.plan.risk.strict", GameText.TeacherName(teacher));
                else if (stance.Id == StudyPlan.Skip)
                    risk = Loc.Get("game.plan.risk.skip");
                if (!string.IsNullOrEmpty(risk))
                    textCol.Add(Text(risk, "st-option-sub", "risk", "medium"));
                row.Add(textCol);

                // R17: ค่าพลังงานใช้ไอคอนเส้น · แบบที่เลือกอยู่มีพื้นมิ้นต์อ่อนกับวงติ๊กเขียว (#239)
                if (!hasToday)
                    row.Add(CostTag(LineIconKind.Book, "0", false));
                else if (stance.MainBonus > 0)
                    row.Add(CostTag(LineIconKind.Bolt, "+" + stance.MainBonus, true));
                else
                    row.Add(CostTag(LineIconKind.Book, StudyPlan.EffectiveStanceStudyCost(st, subjectIndex, stance.Id).ToString(), false));
                var check = Box("st-option-check");
                if (on) check.Add(Icon(LineIconKind.Check, "st-option-check-icon"));
                row.Add(check);

                string stanceId = stance.Id;
                Tap(row, () =>
                {
                    if (!StudyPlan.TrySetStance(_state, subjectIndex, stanceId, out string errKey))
                    {
                        if (!string.IsNullOrEmpty(errKey)) _toast?.Invoke(Loc.Get(errKey));
                        return;
                    }
                    if (stanceId != current) _popSubject = subjectIndex;
                    SaveQuiet();
                    CloseOverlay();
                    _onStateChanged?.Invoke();
                    Refresh();
                });
                body.Add(row);
            }
        }

        void OpenSeatSheet()
        {
            CloseOverlay();
            var (_, sheet) = CreateBottomSheet();
            PopulateSeatSheet(sheet);
        }

        void PopulateSeatSheet(VisualElement sheet)
        {
            sheet.Clear();
            var st = StudyPlan.Ensure(_state);

            var head = Box("st-sheet-head");
            var titles = Box("st-sheet-titles");
            titles.Add(Text(Loc.Get("game.study.seat.title"), "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Get("game.study.seat.sub"), "st-sheet-sub"));
            head.Add(titles);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            sheet.Add(head);

            // R17: ปุ่มเพื่อนข้างๆ ย้ายจากหน้าหลักมาอยู่ที่นี่ แตะเพื่อเปิดการ์ดคน (เปลี่ยนคนตามโซนที่นั่ง)
            var seatmate = StudyPlan.SeatmateStudent(_state);
            if (seatmate != null)
            {
                var mateRow = Box("st-sheet-teacher");
                mateRow.name = "st-seatmate";
                var avWrap = Box("st-sheet-teacher-avatar");
                var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, seatmate) };
                chibi.AddToClassList("gm-avatar-chibi");
                avWrap.Add(chibi);
                mateRow.Add(avWrap);
                var info = Box("st-sheet-teacher-info");
                info.Add(Text(Loc.Format("game.study.seatmate", GameText.Nick(seatmate)), "st-sheet-teacher-name", "bold"));
                mateRow.Add(info);
                mateRow.Add(Icon(LineIconKind.ChevronRight, "st-sheet-row-chevron"));
                Tap(mateRow, () =>
                {
                    CloseOverlay();
                    _inspectStudent?.Invoke(seatmate);
                });
                sheet.Add(mateRow);
            }

            foreach (var seat in StudyPlan.Seats)
            {
                bool on = seat.Id == st.seatZone;
                var row = Box("st-option-row");
                row.EnableInClassList("on", on);

                var iconWrap = Box("st-option-badge");
                iconWrap.Add(EmojiLabel(seat.Emoji, "st-option-emoji"));
                row.Add(iconWrap);

                var textCol = Box("st-option-text");
                textCol.Add(Text(Loc.Get("game.study.seat." + seat.Id), "st-option-title", on ? "bold" : "medium"));
                textCol.Add(Text(Loc.Get("game.study.seat." + seat.Id + ".desc"), "st-option-sub"));
                row.Add(textCol);

                row.Add(CostTag(LineIconKind.Book, Signed(seat.StudyDelta), false));
                var check = Box("st-option-check");
                if (on) check.Add(Icon(LineIconKind.Check, "st-option-check-icon"));
                row.Add(check);

                string zoneId = seat.Id;
                Tap(row, () =>
                {
                    if (!StudyPlan.TrySetSeatZone(_state, zoneId, out string errKey))
                    {
                        if (!string.IsNullOrEmpty(errKey)) _toast?.Invoke(Loc.Get(errKey));
                        return;
                    }
                    SaveQuiet();
                    _onStateChanged?.Invoke();
                    Refresh();
                    PopulateSeatSheet(sheet);
                });
                sheet.Add(row);
            }
        }

        void OpenStudyEnergyPopup()
        {
            CloseOverlay();
            var b = StudyPlan.Breakdown(_state);
            bool hasPenalty = b.HappinessDelta < 0 || b.HealthDelta < 0 || b.FatigueDelta < 0;
            string tierClass = hasPenalty ? "warn" : "ok";

            var scrim = Box("gm-stat-scrim");
            Tap(scrim, () => CloseOverlay());
            var popup = Box("gm-stat-popup");
            popup.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            var head = Box("gm-stat-popup-head");
            var iconBox = Box("gm-stat-popup-bolt", tierClass);
            iconBox.Add(EmojiLabel("📘", "st-hero-emoji"));
            head.Add(iconBox);

            var titleCol = Box("gm-stat-popup-titles");
            titleCol.Add(Text(Loc.Get("game.study.energy_title"), "gm-stat-popup-title", "bold"));
            titleCol.Add(Text(b.Available + " / " + b.TotalMax, "gm-stat-popup-val", "medium"));
            head.Add(titleCol);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, () => CloseOverlay());
            head.Add(close);
            popup.Add(head);

            var body = Box("gm-stat-popup-box", tierClass);
            body.Add(Text(Loc.Get("game.study.energy_desc"), "gm-stat-popup-desc"));
            popup.Add(body);

            var list = Box("st-breakdown-list");
            AddBreakdownRow(list, Loc.Get("game.study.src.base"), "+" + b.Base, false);
            if (b.HappinessDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.stat.happiness"), Signed(b.HappinessDelta), b.HappinessDelta < 0);
            if (b.HealthDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.stat.health"), Signed(b.HealthDelta), b.HealthDelta < 0);
            if (b.FatigueDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.study.src.fatigue"), Signed(b.FatigueDelta), true);
            if (b.MasteryDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.study.src.mastery"), Signed(b.MasteryDelta), false);
            if (b.TraitDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.study.src.traits"), Signed(b.TraitDelta), b.TraitDelta < 0);
            if (b.MbtiDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.study.src.mbti"), Signed(b.MbtiDelta), false);
            if (b.SeatDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.study.seat.title"), Signed(b.SeatDelta), b.SeatDelta < 0);
            if (b.PeerDelta != 0)
                AddBreakdownRow(list, Loc.Get("game.study.src.peer"), Signed(b.PeerDelta), b.PeerDelta < 0);
            AddBreakdownRow(list, Loc.Get("game.study.src.stances"), "-" + b.StancesUsed, false);
            if (b.TasksSpent > 0)
                AddBreakdownRow(list, Loc.Get("game.study.tasks.title"), "-" + b.TasksSpent, false);
            popup.Add(list);

            scrim.Add(popup);
            _overlayHost.Add(scrim);
            _overlay = scrim;
            popup.style.opacity = 0;
            Tween.Run(popup, 0.18f, t => 1 - (1 - t) * (1 - t), t =>
            {
                popup.style.opacity = t;
                popup.style.translate = new Translate(0, 8 * (1 - t));
            });
        }

        static void AddBucketCol(VisualElement host, string label, int value, int cap, bool first)
        {
            var col = Box("st-bucket-col");
            col.EnableInClassList("first", first);
            col.Add(Text(label, "st-bucket-label", "medium"));
            var valRow = Box("st-bucket-val-row");
            valRow.Add(Text(value.ToString(), "st-bucket-num", "bold"));
            valRow.Add(Text("/" + cap, "st-bucket-cap"));
            col.Add(valRow);
            host.Add(col);
        }

        /// <summary>ค่าพลังงานแบบไอคอนเส้น + ตัวเลข (หนังสือ = พลังงานการเรียน สีทะเลเข้ม · สายฟ้า = พลังงานหลัก น้ำเงินดำ)</summary>
        static VisualElement CostTag(LineIconKind kind, string value, bool main)
        {
            var tag = Box("st-cost", "tag");
            if (main) tag.AddToClassList("rest");
            tag.Add(Icon(kind, "st-cost-icon"));
            tag.Add(Text(value, "st-cost-text", "bold"));
            return tag;
        }

        static void AddBreakdownRow(VisualElement host, string label, string value, bool warn)
        {
            var row = Box("st-breakdown-row");
            row.Add(Text(label, "st-breakdown-label"));
            var val = Text(value, "st-breakdown-val", "bold");
            if (warn) val.AddToClassList("warn");
            row.Add(val);
            host.Add(row);
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        (VisualElement scrim, VisualElement sheet) CreateBottomSheet()
        {
            var scrim = Box("st-sheet-scrim");
            Tap(scrim, () => CloseOverlay());

            var sheet = Box("st-sheet");
            sheet.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(sheet);
            _overlayHost.Add(scrim);
            _overlay = scrim;

            // R17: หน้าต่างเลื่อนขึ้นจากขอบล่าง ฉากหลังค่อยๆ มืด
            sheet.style.opacity = 0;
            scrim.style.opacity = 0;
            Tween.Run(sheet, 0.3f, Easing.OutCubic, t =>
            {
                scrim.style.opacity = Mathf.Clamp01(t * 1.6f);
                sheet.style.opacity = Mathf.Clamp01(t * 2f);
                sheet.style.translate = new Translate(0, 120f * (1f - t));
            });
            return (scrim, sheet);
        }

        (VisualElement scrim, VisualElement card) CreateCenterModal(bool allowScrimClose)
        {
            var scrim = Box("st-modal-scrim");
            if (allowScrimClose) Tap(scrim, () => { SfxPlayer.Play(SfxId.SheetClose); CloseOverlay(); }, SfxId.None);

            var card = Box("st-modal-card");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(card);
            _overlayHost.Add(scrim);
            _overlay = scrim;
            SfxPlayer.Play(SfxId.SheetOpen);

            // หน้าต่างลอยขึ้นจากขอบล่างแบบเดียวกับหน้าตัดสินใจและหน้าคุย (ผู้ออกแบบสั่ง 2026-12-09)
            scrim.style.opacity = 0;
            Tween.Run(card, 0.3f, Easing.OutCubic, t =>
            {
                scrim.style.opacity = Mathf.Clamp01(t * 1.6f);
                card.style.translate = new Translate(0, 160f * (1f - t));
            });
            return (scrim, card);
        }

        void SaveQuiet()
        {
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
