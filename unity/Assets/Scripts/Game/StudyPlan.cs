using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สมองของระบบการเรียน v4 (Curriculum-Aligned + Aptitude Cost Reduction + Teacher Mentorship + 100-Pt Transparency):
    /// 1) หลักสูตรรายสัปดาห์ตาม docs/curriculum/m1–m6.md + หน่วยกิตพลวัตตามชั้นปี/สายการเรียน + GPA/GPAX สะสม
    /// 2) ความถนัดทางวิชา 4 ระดับ (-1 / 0 / +1 / +2): วิชาที่ถนัดลดค่าพลังงานการเรียน 📘 ลงจริง และปลดล็อกระหว่างเล่นได้ตามเงื่อนไข
    /// 3) การบ้านครบทั้ง 8 วิชา (5 ชิ้น × 6 คะแนน = 30 คะแนนเป๊ะ) สลับแบบ ใช่/ไม่ใช่, ปรนัย 4 ตัวเลือก, และสถานการณ์ตัดสินใจ + โครงงาน/งานกลุ่ม 10 คะแนน
    /// 4) ปฏิสัมพันธ์ครู–นักเรียน 5 ระดับ: กำลังใจต้นสัปดาห์, คลินิกติวฟรี, ใบ้แนวข้อสอบ, ผ่อนผันงาน, เกราะกันหมดไฟ, จิตพิสัยปัดเกรด และความสงสัยครูหลังสอบวัดระดับ
    /// 5) ห้องสอบโฉมใหม่ครบ 8 วิชา (วิชาละ 1–3 ข้อ ตามหน่วยกิต) พร้อมแต้มสมาธิ 🧠 และงานซ่อมแก้ 0/ร/มส ต้นเทอมถัดไป
    /// </summary>
    public static class StudyPlan
    {
        // ---------- ท่าทีรายวิชา 5 แบบ ----------
        public sealed class StanceDef
        {
            public readonly string Id;
            public readonly int StudyCost;
            public readonly int RawGain;
            public readonly int MainBonus;
            public readonly LineIconKind Icon;
            public readonly string Emoji;

            public StanceDef(string id, int studyCost, int rawGain, int mainBonus, LineIconKind icon, string emoji)
            {
                Id = id;
                StudyCost = studyCost;
                RawGain = rawGain;
                MainBonus = mainBonus;
                Icon = icon;
                Emoji = emoji;
            }
        }

        public const string Focus = "focus";
        public const string Normal = "normal";
        public const string Chat = "chat";
        public const string Nap = "nap";
        public const string Skip = "skip";

        public static readonly StanceDef[] Stances =
        {
            new StanceDef(Focus, 4, 4, 0, LineIconKind.GraduationCap, "🔥"),
            new StanceDef(Normal, 2, 2, 0, LineIconKind.Book, "📖"),
            new StanceDef(Chat, 1, 1, 0, LineIconKind.Chat, "💬"),
            new StanceDef(Nap, 0, 0, 2, LineIconKind.Moon, "😴"),
            new StanceDef(Skip, 0, -2, 4, LineIconKind.DoorOut, "🚪"),
        };

        public static StanceDef StanceOf(string id) => Stances.FirstOrDefault(s => s.Id == id) ?? Stances[1];

        // ---------- โซนที่นั่งในห้อง 3 โซน ----------
        public sealed class SeatDef
        {
            public readonly string Id;
            public readonly int StudyDelta;
            public readonly int CatchChance;
            public readonly string Emoji;

            public SeatDef(string id, int studyDelta, int catchChance, string emoji)
            {
                Id = id;
                StudyDelta = studyDelta;
                CatchChance = catchChance;
                Emoji = emoji;
            }
        }

        public const string SeatFront = "front";
        public const string SeatMiddle = "middle";
        public const string SeatBack = "back";

        public static readonly SeatDef[] Seats =
        {
            new SeatDef(SeatFront, GameCatalog.SeatFrontStudyBonus, 45, "🎯"),
            new SeatDef(SeatMiddle, 0, 25, "🪑"),
            new SeatDef(SeatBack, -GameCatalog.SeatBackStudyPenalty, 10, "🎧"),
        };

        public static SeatDef SeatOf(string id) => Seats.FirstOrDefault(s => s.Id == id) ?? Seats[1];

        // ---------- นิสัยที่มีผลต่อพลังงานการเรียน ----------
        static readonly string[] StudyPlusTraits =
        {
            "diligent", "good_memory", "nerd", "bookworm", "planner", "attentive", "observant", "quick_witted"
        };

        static readonly string[] StudyMinusTraits =
        {
            "short_focus", "easily_bored", "procrastinator", "forgetful", "anxious", "overthinker", "careless"
        };

        // ---------- ค่าคงที่ของงาน เวลาเรียน และการสอบ ----------
        public const string KindHomework = "homework";
        public const string KindProject = "project";
        public const string KindRedo = "redo";

        public const string ApproachThorough = "thorough";
        public const string ApproachResource = "resource";
        public const string ApproachRush = "rush";
        /// <summary>ทำขั้นลงมือที่ศูนย์แล็บ ต้องบอกชุดเครื่องมือ (LabCatalog.Gears) ด้วย</summary>
        public const string ApproachLab = "lab";

        public const int ExamNone = 0;
        public const int ExamMidterm = 1;
        public const int ExamFinal = 2;

        public const int ProjectScenarioCount = 3;   // วางกรอบ · ลงมือทำ · นำเสนอ
        public const int MaxActiveTasks = 4;
        public const int MaxTotalTaskRows = 6;
        public const int SkipWarnAt = 5, SkipLimit = 12;
        public const int MissedWarnAt = 3;

        public readonly struct StudyEnergyBreakdown
        {
            public readonly int Base;
            public readonly int HappinessDelta;
            public readonly int HealthDelta;
            public readonly int FatigueDelta;
            public readonly int TraitDelta;
            public readonly int SeatDelta;
            public readonly int MasteryDelta;    // โบนัสเด็กเก่งจากความเข้าใจเฉลี่ย (0..+6)
            public readonly int MbtiDelta;       // บุคลิกภาพ 16 แบบ (0..+2)
            public readonly int PeerDelta;       // เพื่อนข้างโต๊ะ + ห้องเรียน (ที่นั่ง + ส่วนนี้ รวมอยู่ใน -3..+5)
            public readonly int TotalMax;
            public readonly int StancesUsed;
            public readonly int TasksSpent;
            public readonly int Available;

            public StudyEnergyBreakdown(
                int baseVal, int hap, int health, int fat, int trait, int seat, int mastery, int mbti, int peer,
                int totalMax, int stancesUsed, int tasksSpent, int available)
            {
                Base = baseVal;
                HappinessDelta = hap;
                HealthDelta = health;
                FatigueDelta = fat;
                TraitDelta = trait;
                SeatDelta = seat;
                MasteryDelta = mastery;
                MbtiDelta = mbti;
                PeerDelta = peer;
                TotalMax = totalMax;
                StancesUsed = stancesUsed;
                TasksSpent = tasksSpent;
                Available = available;
            }
        }

        public readonly struct HomeworkQuizChallenge
        {
            public readonly int TaskId;
            public readonly int SubjectIndex;
            public readonly string SubjectId;
            public readonly QuestionBank.Item Item;
            public readonly bool[] Eliminated;
            public readonly int EliminatedCount;

            public HomeworkQuizChallenge(int taskId, int subjectIndex, string subjectId, QuestionBank.Item item, bool[] eliminated, int eliminatedCount)
            {
                TaskId = taskId;
                SubjectIndex = subjectIndex;
                SubjectId = subjectId;
                Item = item;
                Eliminated = eliminated;
                EliminatedCount = eliminatedCount;
            }
        }

        public sealed class ExamSessionChallenge
        {
            public int ExamKind; // 1 = Midterm, 2 = Final
            public int Term;
            public int FocusTokens;
            public List<HomeworkQuizChallenge> Questions = new List<HomeworkQuizChallenge>();
            public List<CurriculumQuestionBank.ActiveChallenge> Challenges = new List<CurriculumQuestionBank.ActiveChallenge>();
            public int[] SubjectQuestionCounts = new int[GameCatalog.Subjects.Length];
        }

        public readonly struct ProjectScenarioInfo
        {
            public readonly int TaskId;
            public readonly int SubjectIndex;
            public readonly string SubjectId;
            public readonly int StepNumber;
            public readonly int MaxSteps;
            public readonly int ScenarioId;          // 0 วางกรอบ · 1 ลงมือทำ · 2 นำเสนอ (ไม่ซ้ำกันในโครงงานเดียว)
            public readonly string Category;         // lab · lang · social · studio · pe
            public readonly string Stage;            // frame · build · present
            public readonly int ThoroughStudyCost, ThoroughMainCost;
            public readonly int ResourceStudyCost, ResourceMainCost, ResourceMoneyCost;
            public readonly int RushStudyCost, RushMainCost;
            public readonly bool ThoroughMainOnly, ResourceMainOnly; // ตัวเลือกที่ต้องใช้แรงกาย ⚡ เท่านั้น

            public ProjectScenarioInfo(
                int taskId, int subjectIndex, string subjectId, int stepNumber, int maxSteps, int scenarioId,
                string category, string stage,
                int thoroughStudy, int thoroughMain, int resStudy, int resMain, int resMoney, int rushStudy, int rushMain,
                bool thoroughMainOnly, bool resourceMainOnly)
            {
                TaskId = taskId;
                SubjectIndex = subjectIndex;
                SubjectId = subjectId;
                StepNumber = stepNumber;
                MaxSteps = maxSteps;
                ScenarioId = scenarioId;
                Category = category;
                Stage = stage;
                ThoroughStudyCost = thoroughStudy;
                ThoroughMainCost = thoroughMain;
                ResourceStudyCost = resStudy;
                ResourceMainCost = resMain;
                ResourceMoneyCost = resMoney;
                RushStudyCost = rushStudy;
                RushMainCost = rushMain;
                ThoroughMainOnly = thoroughMainOnly;
                ResourceMainOnly = resourceMainOnly;
            }
        }

        public readonly struct AptitudeProgress
        {
            public readonly int Tier;
            public readonly int Mastery;
            public readonly int WorkCorrect;
            public readonly int TutorCount;
            public readonly int ExamAces;
            public readonly int Grade4Streak;
            public readonly string ReasonKey;

            public AptitudeProgress(int tier, int mastery, int work, int tutor, int aces, int streak, string reason)
            {
                Tier = tier;
                Mastery = mastery;
                WorkCorrect = work;
                TutorCount = tutor;
                ExamAces = aces;
                Grade4Streak = streak;
                ReasonKey = reason;
            }
        }

        public readonly struct TaskResult
        {
            public readonly bool Ok;
            public readonly string Key;
            public readonly string SubjectId;
            public readonly int Arg1, Arg2;

            public TaskResult(bool ok, string key, string subjectId = "", int arg1 = 0, int arg2 = 0)
            {
                Ok = ok;
                Key = key;
                SubjectId = subjectId;
                Arg1 = arg1;
                Arg2 = arg2;
            }
        }

        // ---------- เวลาปัจจุบันในหลักสูตร ----------

        public static int CurrentGrade(GameState state) =>
            state?.MyRoom != null ? state.MyRoom.grade : Math.Max(1, state?.character?.grade ?? 1);

        public static int CurrentTermNumber(GameState state) =>
            (((state?.clock?.week ?? 1) - 1) / GameCatalog.TermWeeks) + 1;

        public static int CurrentTermInYear(GameState state) =>
            ((CurrentTermNumber(state) - 1) % 2) + 1;

        public static int WeekInTerm(GameState state) =>
            (((state?.clock?.week ?? 1) - 1) % GameCatalog.TermWeeks) + 1;

        public static CurriculumCatalog.UnitDef CurrentUnitOf(GameState state, int subjectIndex) =>
            CurriculumCatalog.CurrentCoreUnit(CurrentGrade(state), CurrentTermInYear(state), subjectIndex, WeekInTerm(state));

        public static CurriculumCatalog.UnitDef NextUnitOf(GameState state, int subjectIndex) =>
            CurriculumCatalog.NextUpcomingUnit(CurrentGrade(state), CurrentTermInYear(state), subjectIndex, WeekInTerm(state));

        public static bool IsUnitPreStudied(GameState state, string unitId) =>
            !string.IsNullOrEmpty(unitId) && state?.study?.preStudiedUnits != null && state.study.preStudiedUnits.Contains(unitId);

        // ---------- คะแนน 4 หมวดประจำเทอม (20 + 30 + 10 + 40 = 100 · รีเซ็ต 0 ทุกเทอม) ----------

        public static int ClassScoreInt(StudyState st, int i) =>
            st?.classScoreX10 != null && i >= 0 && i < st.classScoreX10.Length
                ? Clamp((int)Math.Round(st.classScoreX10[i] / 10.0, MidpointRounding.AwayFromZero), 0, GameCatalog.CapClassScore)
                : 0;

        public static int HwScoreInt(StudyState st, int i) =>
            st?.hwScoreX10 != null && i >= 0 && i < st.hwScoreX10.Length
                ? Clamp((int)Math.Round(st.hwScoreX10[i] / 10.0, MidpointRounding.AwayFromZero), 0, GameCatalog.CapHomeworkScore)
                : 0;

        public static int ProjScoreInt(StudyState st, int i) =>
            st?.projScoreX10 != null && i >= 0 && i < st.projScoreX10.Length
                ? Clamp((int)Math.Round(st.projScoreX10[i] / 10.0, MidpointRounding.AwayFromZero), 0, GameCatalog.CapProjectScore)
                : 0;

        public static int MidtermScoreInt(StudyState st, int i) =>
            st?.midtermScore != null && i >= 0 && i < st.midtermScore.Length
                ? Clamp(st.midtermScore[i], 0, GameCatalog.CapMidtermScore)
                : 0;

        public static int FinalScoreInt(StudyState st, int i) =>
            st?.finalScore != null && i >= 0 && i < st.finalScore.Length
                ? Clamp(st.finalScore[i], 0, GameCatalog.CapFinalScore)
                : 0;

        public static int ExamScoreInt(StudyState st, int i) => MidtermScoreInt(st, i) + FinalScoreInt(st, i);

        public static int TermTotalScore(StudyState st, int i)
        {
            if (st == null || i < 0 || i >= GameCatalog.Subjects.Length) return 0;
            int c10 = st.classScoreX10 != null && i < st.classScoreX10.Length ? st.classScoreX10[i] : 0;
            int h10 = st.hwScoreX10 != null && i < st.hwScoreX10.Length ? st.hwScoreX10[i] : 0;
            int p10 = st.projScoreX10 != null && i < st.projScoreX10.Length ? st.projScoreX10[i] : 0;
            int coursework = (int)Math.Round((c10 + h10 + p10) / 10.0, MidpointRounding.AwayFromZero);
            return Clamp(coursework + MidtermScoreInt(st, i) + FinalScoreInt(st, i), 0, 100);
        }

        public static int AverageTermScore(GameState state)
        {
            var st = Ensure(state);
            int n = GameCatalog.Subjects.Length;
            double sum = 0;
            for (int i = 0; i < n; i++) sum += TermTotalScore(st, i);
            return Clamp((int)Math.Round(sum / n, MidpointRounding.AwayFromZero), 0, 100);
        }

        public static int AverageMastery(GameState state)
        {
            var st = Ensure(state);
            if (st.understanding == null || st.understanding.Length == 0) return GameCatalog.StartStudy;
            return Clamp((int)Math.Round(st.understanding.Average(), MidpointRounding.AwayFromZero), 0, 100);
        }

        /// <summary>คำนวณ GPA คาดการณ์ของเทอมปัจจุบันแบบเรียลไทม์ (ถ่วงหน่วยกิตตามชั้น/สายจริง)</summary>
        public static int ProjectedGpaX100(GameState state)
        {
            var st = Ensure(state);
            int n = GameCatalog.Subjects.Length;
            var hcs = CurriculumCatalog.AllHalfCredits(CurrentGrade(state), CurriculumCatalog.EffectiveTrack(state));
            var grades = new string[n];
            int turnInTerm = (state.clock?.Turn ?? 0) % (GameCatalog.TermWeeks * 3);
            double expected = turnInTerm < 6 ? 10.0 : turnInTerm < 27 ? 10.0 + (turnInTerm / 27.0) * 30.0 : turnInTerm < 57 ? 45.0 + ((turnInTerm - 27) / 30.0) * 35.0 : 100.0;
            for (int i = 0; i < n; i++)
            {
                int sc = TermTotalScore(st, i);
                int est = turnInTerm < 57 ? Clamp((int)Math.Round(sc / Math.Max(1.0, expected) * 80.0 * 0.55 + st.understanding[i] * 0.45), 0, 100) : sc;
                bool inc = st.tasks.Any(t => t.subject == i && t.kind == KindProject && t.overdue);
                grades[i] = GradeOfSubject(est, st.skips[i], MaxSkipsOf(i), inc);
            }
            return ComputeGpaX100(grades, hcs);
        }

        public static int CurrentGpaxX100(GameState state)
        {
            var st = Ensure(state);
            if (st.totalHalfCredits <= 0)
            {
                if (st.reports != null && st.reports.Count > 0)
                    return st.reports[st.reports.Count - 1].gpaxX100 > 0
                        ? st.reports[st.reports.Count - 1].gpaxX100
                        : st.reports[st.reports.Count - 1].gpaX100;
                return ProjectedGpaX100(state);
            }
            return (int)Math.Round(st.totalCreditHalfPoints * 50.0 / st.totalHalfCredits, MidpointRounding.AwayFromZero);
        }

        internal static void AddClassScoreX10(StudyState st, int i, int deltaX10)
        {
            if (st?.classScoreX10 == null || i < 0 || i >= st.classScoreX10.Length) return;
            st.classScoreX10[i] = Clamp(st.classScoreX10[i] + deltaX10, 0, GameCatalog.CapClassScore * 10);
        }

        internal static void AddHwScoreX10(StudyState st, int i, int deltaX10)
        {
            if (st?.hwScoreX10 == null || i < 0 || i >= st.hwScoreX10.Length) return;
            st.hwScoreX10[i] = Clamp(st.hwScoreX10[i] + deltaX10, 0, GameCatalog.CapHomeworkScore * 10);
        }

        static void AddProjScoreX10(StudyState st, int i, int deltaX10, int maxCapX10 = 100)
        {
            if (st?.projScoreX10 == null || i < 0 || i >= st.projScoreX10.Length) return;
            int cap = Math.Min(GameCatalog.CapProjectScore * 10, maxCapX10);
            st.projScoreX10[i] = Clamp(st.projScoreX10[i] + deltaX10, 0, cap);
        }

        // ---------- ตารางคาบเรียนรายวัน หน่วยกิตพลวัต และเกณฑ์ มส 20% ----------

        public static bool HasClassOnDay(int subjectIndex, int day)
        {
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.SubjectDayMasks.Length) return false;
            int d = Clamp(day, 0, 2);
            return (GameCatalog.SubjectDayMasks[subjectIndex] & (1 << d)) != 0;
        }

        public static int ClassesTodayCount(int day)
        {
            int count = 0;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                if (HasClassOnDay(i, day)) count++;
            return count;
        }

        public static int ClassesPerWeek(int subjectIndex)
        {
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.SubjectDayMasks.Length) return 0;
            int m = GameCatalog.SubjectDayMasks[subjectIndex];
            return (m & 1) + ((m >> 1) & 1) + ((m >> 2) & 1);
        }

        public static int TermClassesOf(int subjectIndex) => ClassesPerWeek(subjectIndex) * GameCatalog.TermWeeks;

        public static int MaxSkipsOf(int subjectIndex) => TermClassesOf(subjectIndex) / 5;

        public static int SkipWarnAtOf(int subjectIndex) => Math.Max(2, (MaxSkipsOf(subjectIndex) * 3 + 3) / 4);

        public static bool IsSkipOut(StudyState st, int subjectIndex) =>
            st?.skips != null && subjectIndex >= 0 && subjectIndex < st.skips.Length && st.skips[subjectIndex] > MaxSkipsOf(subjectIndex);

        public static int HalfCreditsOf(int subjectIndex) =>
            subjectIndex >= 0 && subjectIndex < GameCatalog.SubjectHalfCredits.Length ? GameCatalog.SubjectHalfCredits[subjectIndex] : 2;

        public static int HalfCreditsOf(GameState state, int subjectIndex) =>
            CurriculumCatalog.HalfCreditsOf(CurrentGrade(state), CurriculumCatalog.EffectiveTrack(state), subjectIndex);

        public static string CreditText(int subjectIndex) =>
            CurriculumCatalog.FormatHalfCredits(HalfCreditsOf(subjectIndex));

        public static string CreditText(GameState state, int subjectIndex) =>
            CurriculumCatalog.FormatHalfCredits(HalfCreditsOf(state, subjectIndex));

        public static string ScheduleDaysLabel(int subjectIndex)
        {
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.SubjectDayMasks.Length) return "";
            int m = GameCatalog.SubjectDayMasks[subjectIndex];
            var parts = new List<string>(3);
            for (int d = 0; d < 3; d++)
                if ((m & (1 << d)) != 0) parts.Add(Loc.Get("game.study.day_short." + d));
            return string.Join("/", parts);
        }

        public static bool IsExamReviewWeek(GameState state)
        {
            int w = WeekInTerm(state);
            int fw = TurnEngine.FinalWeekInTerm(state?.clock?.week ?? 1);
            return w == GameCatalog.MidtermWeekInTerm - 1 ||
                   w == GameCatalog.MidtermWeekInTerm ||
                   w == fw - 1 ||
                   w == fw;
        }

        // ---------- เตรียมข้อมูลและแปลงเซฟเก่าอัตโนมัติ ----------

        public static StudyState Ensure(GameState state)
        {
            var st = state.study ?? (state.study = new StudyState());
            int n = GameCatalog.Subjects.Length;

            if (string.IsNullOrEmpty(st.seatZone) || Seats.All(s => s.Id != st.seatZone))
                st.seatZone = SeatMiddle;
            EnsureZoneSeatmates(state, markActiveKnown: true);

            if (string.IsNullOrEmpty(st.trackId) && state.MyRoom != null)
                st.trackId = string.IsNullOrEmpty(state.MyRoom.trackId)
                    ? CurriculumCatalog.DefaultTrackForRoom(state.MyRoom.grade, state.MyRoom.number)
                    : state.MyRoom.trackId;

            if (st.skips == null || st.skips.Length != n) st.skips = ResizeInt(st.skips, n);
            if (st.missedWorks == null || st.missedWorks.Length != n) st.missedWorks = ResizeInt(st.missedWorks, n);
            if (st.copyCount == null || st.copyCount.Length != n) st.copyCount = ResizeInt(st.copyCount, n);
            if (st.tutorBuffWeek == null || st.tutorBuffWeek.Length != n) st.tutorBuffWeek = ResizeInt(st.tutorBuffWeek, n);

            if (st.classScoreX10 == null || st.classScoreX10.Length != n) st.classScoreX10 = ResizeInt(st.classScoreX10, n);
            if (st.hwScoreX10 == null || st.hwScoreX10.Length != n) st.hwScoreX10 = ResizeInt(st.hwScoreX10, n);
            if (st.projScoreX10 == null || st.projScoreX10.Length != n) st.projScoreX10 = ResizeInt(st.projScoreX10, n);
            if (st.midtermScore == null || st.midtermScore.Length != n) st.midtermScore = ResizeInt(st.midtermScore, n);
            if (st.finalScore == null || st.finalScore.Length != n) st.finalScore = ResizeInt(st.finalScore, n);

            if (st.aptWorkCorrect == null || st.aptWorkCorrect.Length != n) st.aptWorkCorrect = ResizeInt(st.aptWorkCorrect, n);
            if (st.aptTutorCount == null || st.aptTutorCount.Length != n) st.aptTutorCount = ResizeInt(st.aptTutorCount, n);
            if (st.aptExamAces == null || st.aptExamAces.Length != n) st.aptExamAces = ResizeInt(st.aptExamAces, n);
            if (st.aptGrade4Streak == null || st.aptGrade4Streak.Length != n) st.aptGrade4Streak = ResizeInt(st.aptGrade4Streak, n);
            if (st.teacherDoubt == null || st.teacherDoubt.Length != n) st.teacherDoubt = ResizeInt(st.teacherDoubt, n);
            if (st.hwSpawnedTerm == null || st.hwSpawnedTerm.Length != n) st.hwSpawnedTerm = ResizeInt(st.hwSpawnedTerm, n);
            if (st.projSpawnedTerm == null || st.projSpawnedTerm.Length != n) st.projSpawnedTerm = new bool[n];
            if (st.teacherEncourageWeek == null || st.teacherEncourageWeek.Length != n) st.teacherEncourageWeek = ResizeInt(st.teacherEncourageWeek, n);
            if (st.teacherDiscountWeek == null || st.teacherDiscountWeek.Length != n) st.teacherDiscountWeek = ResizeInt(st.teacherDiscountWeek, n);
            if (st.teacherExamHintTerm == null || st.teacherExamHintTerm.Length != n) st.teacherExamHintTerm = ResizeInt(st.teacherExamHintTerm, n);

            if (st.preStudiedUnits == null) st.preStudiedUnits = new List<string>();
            if (st.portfolio == null) st.portfolio = new List<string>();
            if (st.pendingPromotion == null) st.pendingPromotion = new PendingPromotion();
            if (st.studiedUnitGuides == null) st.studiedUnitGuides = new List<string>();
            if (st.notedQuestions == null) st.notedQuestions = new List<string>();
            if (st.clearance == null) st.clearance = new PendingClearance();
            if (st.classEvent == null) st.classEvent = new PendingClassEvent();
            if (st.classSequence == null) st.classSequence = new ClassSequence();
            if (st.repeatedGrades == null) st.repeatedGrades = new List<int>();

            if (st.stances == null || st.stances.Length != n)
            {
                var oldStances = st.stances ?? new string[0];
                var oldFocus = st.focus ?? new int[0];
                var oldActs = st.acts ?? new string[0];
                st.stances = Enumerable.Range(0, n).Select(i =>
                {
                    if (i < oldStances.Length && Stances.Any(s => s.Id == oldStances[i]))
                        return oldStances[i];
                    string act = i < oldActs.Length ? oldActs[i] : "";
                    int foc = i < oldFocus.Length ? oldFocus[i] : 2;
                    if (act == "skip") return Skip;
                    if (act == "nap") return Nap;
                    if (act == "talk") return Chat;
                    if (foc >= 3) return Focus;
                    return Normal;
                }).ToArray();
            }
            else
            {
                for (int i = 0; i < n; i++)
                    if (Stances.All(s => s.Id != st.stances[i])) st.stances[i] = Normal;
            }

            if (st.aptitude == null || st.aptitude.Length != n)
            {
                var eval = SubjectAptitude.EvaluateInitial(state?.character);
                st.aptitude = eval.Tiers;
                st.aptitudeReason = eval.ReasonKeys;
            }
            if (st.aptitudeReason == null || st.aptitudeReason.Length != n)
                st.aptitudeReason = SubjectAptitude.EvaluateInitial(state?.character).ReasonKeys;

            if (st.understanding == null || st.understanding.Length != n)
            {
                st.understanding = StartMastery(state, st.aptitude, null);
                st.termBucketsInit = true;
                SyncStudy(state);
            }
            else if (!st.termBucketsInit)
            {
                int turnInTerm = (state.clock?.Turn ?? 0) % (GameCatalog.TermWeeks * 3);
                if (turnInTerm > 0)
                {
                    double frac = Math.Min(1.0, turnInTerm / 55.0);
                    for (int i = 0; i < n; i++)
                    {
                        double ratio = Clamp(st.understanding[i], 20, 90) / 100.0;
                        st.classScoreX10[i] = Clamp((int)Math.Round(ratio * GameCatalog.CapClassScore * 10 * frac), 0, GameCatalog.CapClassScore * 10);
                        st.hwScoreX10[i] = Clamp((int)Math.Round(ratio * GameCatalog.CapHomeworkScore * 10 * frac), 0, GameCatalog.CapHomeworkScore * 10);
                        if (turnInTerm >= 27)
                            st.midtermScore[i] = Clamp((int)Math.Round(ratio * GameCatalog.CapMidtermScore), 0, GameCatalog.CapMidtermScore);
                    }
                }
                st.termBucketsInit = true;
            }

            if (st.tasks == null) st.tasks = new List<StudyTask>();
            if (st.reports == null) st.reports = new List<TermReport>();
            if (st.nextTaskId <= 0)
                st.nextTaskId = st.tasks.Count == 0 ? 1 : st.tasks.Max(t => t.id) + 1;

            if (st.syncedTurn == 0)
            {
                RefreshStudyEnergy(state, resetTurn: true, logTrim: false);
                if (st.tasks.Count == 0 && state.placed)
                    SpawnInitialTasks(state);
                SyncTurnMainBonus(state, resetRecord: true);
                SyncStudy(state);
            }
            else if (st.studyEnergyMax <= 0)
            {
                RefreshStudyEnergy(state, resetTurn: false, logTrim: false);
            }

            return st;
        }

        static int[] ResizeInt(int[] src, int n) =>
            Enumerable.Range(0, n).Select(i => src != null && i < src.Length ? Math.Max(0, src[i]) : 0).ToArray();

        /// <summary>
        /// ตรวจความสอดคล้องระหว่าง "ความถนัดในบันทึกประจำตัวนักเรียน" กับ "ผลสอบวัดระดับคัดห้อง":
        /// ถ้าวิชาที่ระบุว่าถนัดแต่สอบวัดระดับได้ 0/3 หรือ 1/3 ครูประจำวิชานั้นจะเกิดสถานะสงสัยและจับตามองตอนต้นเทอม!
        /// </summary>
        public static void ApplyPlacementAptitudeDoubt(GameState state)
        {
            var st = Ensure(state);
            if (state?.placement == null || state.placement.method != "quiz" || state.placement.subjects == null)
                return;

            for (int q = 0; q < GameCatalog.QuizSubjects.Length && q < state.placement.subjects.Length; q++)
            {
                int subjIdx = Array.IndexOf(GameCatalog.Subjects, GameCatalog.QuizSubjects[q]);
                if (subjIdx < 0 || st.aptitude[subjIdx] < 1) continue;
                int got = state.placement.subjects[q];
                if (got >= 2) continue;

                int level = got == 0 ? 2 : 1;
                st.teacherDoubt[subjIdx] = level;

                var teacher = TeacherOf(state, GameCatalog.Subjects[subjIdx]);
                if (teacher != null)
                {
                    var rel = PeopleSystem.FindOrCreateTeacherRelation(state, teacher);
                    if (rel != null)
                    {
                        rel.trust = Clamp(rel.trust - (level == 2 ? 8 : 4), 0, 100);
                        rel.respect = Clamp(rel.respect - (level == 2 ? 5 : 2), 0, 100);
                    }
                    TurnEngine.AddFeed(state, "BookWarn",
                        level == 2 ? "game.feed.teacher.doubt_strong" : "game.feed.teacher.doubt_mild",
                        "t:" + teacher.id, "k:game.subject." + GameCatalog.Subjects[subjIdx], "n:" + got);
                }
            }
        }

        public static void CheckClearTeacherDoubt(GameState state, int subjectIndex)
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= st.teacherDoubt.Length || st.teacherDoubt[subjectIndex] <= 0) return;

            bool proved = st.aptWorkCorrect[subjectIndex] >= 2 ||
                          st.understanding[subjectIndex] >= 70 ||
                          st.midtermScore[subjectIndex] >= 15 ||
                          st.finalScore[subjectIndex] >= 15;
            if (!proved) return;

            st.teacherDoubt[subjectIndex] = 0;
            string subjId = GameCatalog.Subjects[subjectIndex];
            var teacher = TeacherOf(state, subjId);
            if (teacher != null)
            {
                var rel = PeopleSystem.FindOrCreateTeacherRelation(state, teacher);
                if (rel != null)
                {
                    rel.respect = Clamp(rel.respect + 8, 0, 100);
                    rel.trust = Clamp(rel.trust + 6, 0, 100);
                }
                TurnEngine.AddFeed(state, "Star", "game.feed.teacher.doubt_cleared", "t:" + teacher.id, "k:game.subject." + subjId);
            }
            if (state.player != null)
                TurnEngine.AddHappiness(state.player, 3);
        }

        /// <summary>ตรวจสอบและปลดล็อก/เลื่อนขั้นความถนัดระหว่างเล่นตามเงื่อนไขความพยายามและผลงาน</summary>
        public static void CheckAptitudeProgress(GameState state, int subjectIndex, bool fromTermReport = false, string earnedGrade = "")
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= st.aptitude.Length) return;
            int tier = st.aptitude[subjectIndex];
            string subjId = GameCatalog.Subjects[subjectIndex];

            // 1) หลุดพ้นจาก "ขัดทาง" (-1 -> 0) เมื่อเข้าใจ >= 65% หรือได้เกรด >= 2.5
            if (tier < 0)
            {
                bool goodGrade = fromTermReport && GradeHalfPoints(earnedGrade) >= 5;
                if (st.understanding[subjectIndex] >= 65 || goodGrade)
                {
                    st.aptitude[subjectIndex] = 0;
                    st.aptitudeReason[subjectIndex] = "overcome";
                    TurnEngine.AddFeed(state, "Check", "game.feed.apt.overcome", "k:game.subject." + subjId);
                }
                return;
            }

            // 2) ปลดล็อกความถนัดใหม่ (0 -> 1) เมื่อครบ 3 เงื่อนไข: เข้าใจ >= 78% + (งานถูก >= 6 หรือ ติว >= 3) + สอบ >= 16/20 หรือเกรด 4
            if (tier == 0)
            {
                int strongNow = st.aptitude.Count(a => a >= 1);
                if (strongNow >= GameCatalog.MaxStrongAptitudes) return;

                bool effortOk = (st.aptWorkCorrect[subjectIndex] >= 6 && st.copyCount[subjectIndex] <= 1) || st.aptTutorCount[subjectIndex] >= 3;
                bool proofOk = st.aptExamAces[subjectIndex] >= 1 || (fromTermReport && earnedGrade == "4");
                if (st.understanding[subjectIndex] >= 78 && effortOk && proofOk)
                {
                    st.aptitude[subjectIndex] = 1;
                    st.aptitudeReason[subjectIndex] = "earned";
                    if (state.Me != null && state.Me.aptitudes != null && subjectIndex < state.Me.aptitudes.Length)
                        state.Me.aptitudes[subjectIndex] = 1;
                    if (state.player != null)
                        TurnEngine.AddHappiness(state.player, 4);
                    RefreshStudyEnergy(state);
                    TurnEngine.AddFeed(state, "Star", "game.feed.apt.unlocked", "k:game.subject." + subjId);
                }
                return;
            }

            // 3) เลื่อนขั้นเป็นตัวท็อปวิชา (1 -> 2): เกรด 4 สองเทอมติด + โครงงานเต็ม 10 (จำกัดไม่เกิน 2 วิชา)
            if (tier == 1 && fromTermReport && earnedGrade == "4")
            {
                int tier2Now = st.aptitude.Count(a => a >= 2);
                if (tier2Now < GameCatalog.MaxMasteryAptitudes && st.aptGrade4Streak[subjectIndex] >= 2 && ProjScoreInt(st, subjectIndex) >= 10)
                {
                    st.aptitude[subjectIndex] = 2;
                    st.aptitudeReason[subjectIndex] = "mastery";
                    if (state.Me != null && state.Me.aptitudes != null && subjectIndex < state.Me.aptitudes.Length)
                        state.Me.aptitudes[subjectIndex] = 2;
                    AddPortfolioEntry(state, "mastery:" + subjId);
                    TurnEngine.AddFeed(state, "GraduationCap", "game.feed.apt.mastery_spark", "k:game.subject." + subjId);
                }
            }
        }

        public static AptitudeProgress GetAptitudeProgress(GameState state, int subjectIndex)
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length) return default;
            return new AptitudeProgress(
                st.aptitude[subjectIndex],
                st.understanding[subjectIndex],
                st.aptWorkCorrect[subjectIndex],
                st.aptTutorCount[subjectIndex],
                st.aptExamAces[subjectIndex],
                st.aptGrade4Streak[subjectIndex],
                st.aptitudeReason[subjectIndex] ?? "balanced");
        }

        static void AddPortfolioEntry(GameState state, string token)
        {
            var st = state?.study;
            if (st?.portfolio == null || string.IsNullOrEmpty(token)) return;
            if (!st.portfolio.Contains(token)) st.portfolio.Add(token);
        }

        static int[] StartMastery(GameState state, int[] aptitude, int[] prevTermScores)
        {
            var rng = new Random(unchecked((state?.seed ?? 1) * 17 + 101 + (state?.study?.reports?.Count ?? 0) * 37));
            int baseMastery = 44;
            int aptShift = state?.character != null
                ? Clamp((int)Math.Round((ClassPlacement.Aptitude(state.character) - 50) / 5.0), -5, 6)
                : 0;
            bool didQuiz = prevTermScores == null && state?.placement != null && state.placement.method == "quiz";
            var quiz = state?.placement?.subjects ?? new int[0];

            return GameCatalog.Subjects.Select((id, idx) =>
            {
                int shift;
                if (prevTermScores != null && idx < prevTermScores.Length)
                {
                    shift = Clamp((prevTermScores[idx] - 50) / 6, -4, 6);
                }
                else
                {
                    int q = Array.IndexOf(GameCatalog.QuizSubjects, id);
                    shift = didQuiz && q >= 0 && q < quiz.Length
                        ? Clamp((int)Math.Round((quiz[q] - GameCatalog.QuizPerSubject / 2.0) * 4.0), -5, 6)
                        : Clamp(aptShift + rng.Next(-3, 4), -6, 6);
                }
                int personalTilt = aptitude != null && idx < aptitude.Length ? Clamp(aptitude[idx], -1, 2) * 3 : 0;
                return Clamp(baseMastery + shift + personalTilt, 34, 56);
            }).ToArray();
        }

        public static int AptitudeOf(GameState state, int subjectIndex)
        {
            var st = Ensure(state);
            return subjectIndex >= 0 && subjectIndex < st.aptitude.Length ? st.aptitude[subjectIndex] : 0;
        }

        public static bool HasTutorBuff(GameState state, int subjectIndex)
        {
            var st = state?.study;
            if (st?.tutorBuffWeek == null || state.clock == null) return false;
            return subjectIndex >= 0 && subjectIndex < st.tutorBuffWeek.Length && st.tutorBuffWeek[subjectIndex] == state.clock.week;
        }

        /// <summary>รอบที่ยังต้องรอก่อนให้เพื่อนคนนี้ติววิชานี้ซ้ำ (0 = ติวได้เลย) นับแยกคู่เพื่อนกับวิชา</summary>
        public static int TutorCooldownLeft(GameState state, int friendId, int subjectIndex)
        {
            if (state?.clock == null) return 0;
            var rel = PeopleSystem.FindStudentRelation(state, friendId);
            if (rel?.tutorTurnBySubj == null || subjectIndex < 0 || subjectIndex >= rel.tutorTurnBySubj.Length) return 0;
            int last = rel.tutorTurnBySubj[subjectIndex] - 1;
            if (last < 0) return 0;
            return Math.Max(0, last + GameCatalog.TutorCooldownTurns - state.clock.Turn);
        }

        /// <summary>ข้อความบอกวันที่ติวกับเพื่อนคนนี้วิชานี้ได้อีก (null = ติวได้เลย)</summary>
        public static string TutorCooldownText(GameState state, int friendId, int subjectIndex)
        {
            int left = TutorCooldownLeft(state, friendId, subjectIndex);
            if (left <= 0) return null;
            int day = (state.clock.Turn + left) % 3;
            return Loc.Format("game.study.tutor.cooldown", Loc.Get("game.day." + day));
        }

        /// <summary>จดรอบที่เพื่อนคนนี้เพิ่งติววิชานี้ให้ เพื่อเริ่มนับ cooldown</summary>
        public static void MarkFriendTutored(GameState state, Relation rel, int subjectIndex)
        {
            if (rel == null || state?.clock == null || subjectIndex < 0) return;
            int n = GameCatalog.Subjects.Length;
            if (rel.tutorTurnBySubj == null || rel.tutorTurnBySubj.Length != n) rel.tutorTurnBySubj = ResizeInt(rel.tutorTurnBySubj, n);
            if (subjectIndex < n) rel.tutorTurnBySubj[subjectIndex] = state.clock.Turn + 1;
        }

        public static bool HasTeacherExamHint(GameState state, int subjectIndex)
        {
            var st = state?.study;
            if (st?.teacherExamHintTerm == null || state.clock == null) return false;
            return subjectIndex >= 0 && subjectIndex < st.teacherExamHintTerm.Length &&
                   st.teacherExamHintTerm[subjectIndex] == CurrentTermNumber(state);
        }

        // ---------- ลดแต้มพลังงานการเรียน (📘) จากความถนัดทางวิชา ----------

        /// <summary>แต้มเรียนจริงของท่าทีในวิชานั้น: ถนัด (+1) ลด 1📘 (Focus 3 / Normal 1) · ตัวท็อป (+2) Focus เหลือ 2📘!</summary>
        public static int EffectiveStanceStudyCost(StudyState st, int subjectIndex, string stanceId)
        {
            var def = StanceOf(stanceId);
            if (def.StudyCost <= 0) return 0;
            int apt = st?.aptitude != null && subjectIndex >= 0 && subjectIndex < st.aptitude.Length ? st.aptitude[subjectIndex] : 0;
            if (apt >= 2)
            {
                if (stanceId == Focus) return 2;
                if (stanceId == Normal) return 1;
                return def.StudyCost;
            }
            if (apt >= 1)
            {
                if (stanceId == Focus) return 3;
                if (stanceId == Normal) return 1;
                return def.StudyCost;
            }
            return def.StudyCost;
        }

        public static int EffectiveTaskStudyCost(GameState state, StudyTask task)
        {
            if (task == null) return 0;
            var st = Ensure(state);
            int cost = task.costStudy;
            int apt = task.subject >= 0 && task.subject < st.aptitude.Length && !task.isActivityRemedial ? st.aptitude[task.subject] : 0;
            if (apt >= 2) cost -= 2;      // ตัวท็อป 🌟 การบ้าน 3 -> 1📘
            else if (apt >= 1) cost -= 1; // ถนัด ⭐ การบ้าน 3 -> 2📘
            if (task.kind == KindHomework && task.subject >= 0 && task.subject < st.teacherDiscountWeek.Length &&
                st.teacherDiscountWeek[task.subject] == (state.clock?.week ?? 1))
                cost -= 1;
            return Math.Max(1, cost);
        }

        public static int EffectiveTaskMainCost(GameState state, StudyTask task)
        {
            if (task == null) return 0;
            var st = Ensure(state);
            int cost = task.costMain;
            int apt = task.subject >= 0 && task.subject < st.aptitude.Length && !task.isActivityRemedial ? st.aptitude[task.subject] : 0;
            if (apt >= 1) cost -= 2;
            return Math.Max(3, cost);
        }

        // ---------- คำนวณพลังงานการเรียน (📘) และโบนัสพลังงานหลัก (⚡) รายวัน ----------

        static readonly string[] StudyStrongTraits = { "diligent", "quick_witted", "planner", "bookworm" };

        public static int StudyTraitDelta(CharacterData c) => StudyTraitBonus(c?.traits);

        static int StudyTraitBonus(IEnumerable<string> traits)
        {
            if (traits == null) return 0;
            int delta = 0;
            foreach (var t in traits)
            {
                if (StudyStrongTraits.Contains(t)) delta += GameCatalog.StudyTraitStrongStep;
                else if (StudyPlusTraits.Contains(t)) delta += GameCatalog.StudyTraitStep;
                else if (StudyMinusTraits.Contains(t)) delta -= GameCatalog.StudyTraitStep;
            }
            return Clamp(delta, -GameCatalog.StudyTraitMinCap, GameCatalog.StudyTraitMaxCap);
        }

        /// <summary>โบนัสเด็กเก่ง: ยิ่งพื้นฐานแน่น (ค่าการเรียนกับความเข้าใจเฉลี่ย) ยิ่งใช้แรงสมองน้อยลง</summary>
        public static int MasteryStudyDelta(GameState state)
        {
            if (state?.player == null || state.study?.understanding == null || state.study.understanding.Length == 0) return 0;
            int avg = Clamp((int)Math.Round(state.study.understanding.Average(), MidpointRounding.AwayFromZero), 0, 100);
            int level = (state.player.study + avg + 1) / 2;
            int bonus = 0;
            for (int i = 0; i < GameCatalog.MasteryStudyAt.Length; i++)
                if (level >= GameCatalog.MasteryStudyAt[i]) bonus = GameCatalog.MasteryStudyBonus[i];
            return bonus;
        }

        /// <summary>บุคลิกภาพ: สายวางแผน (J) จัดเวลาเรียน +1 · สายวิเคราะห์ (N หรือ T) จับใจความไว +1</summary>
        public static int MbtiStudyDelta(CharacterData c)
        {
            string m = c?.mbti;
            if (string.IsNullOrEmpty(m) || m.Length < 4) return 0;
            m = m.ToUpperInvariant();
            int d = 0;
            if (m[3] == 'J') d++;
            if (m[1] == 'N' || m[2] == 'T') d++;
            return Clamp(d, 0, GameCatalog.MbtiStudyCap);
        }

        /// <summary>เพื่อนข้างโต๊ะสายเรียนที่สนิทกันช่วยดึงแรงจูงใจ · ห้องเรียนเข้มแข็งหรือครูที่ปรึกษาหนุน +1</summary>
        public static int PeerStudyDelta(GameState state)
        {
            int d = 0;
            var rel = Seatmate(state);
            var mate = rel != null && state.world?.students != null && rel.student >= 0 && rel.student < state.world.students.Count
                ? state.world.students[rel.student] : null;
            if (mate != null)
            {
                var traits = PeopleSystem.EffectiveTraitsOf(state, mate);
                bool studious = mate.study >= 65 || traits.Contains("diligent") ||
                    (mate.group >= 0 && mate.group < CreationCatalog.Groups.Length && CreationCatalog.Groups[mate.group] == "nerd");
                bool distracting = traits.Contains("lazy") || traits.Contains("rule_breaker") || traits.Contains("chatterbox");
                if (studious && rel.close >= 60) d += 2;
                else if (studious && rel.close >= 35) d += 1;
                else if (distracting && rel.close >= 30) d -= 1;
            }
            var room = state?.world?.rooms != null && state.world.playerRoom >= 0 && state.world.playerRoom < state.world.rooms.Count
                ? state.MyRoom : null;
            if (room != null)
            {
                bool strongRoom = room.kind == "stem" || (room.kind == "regular" && room.number <= 3);
                bool advisorBacks = false;
                if (!strongRoom && room.homeroomTeacher >= 0)
                    advisorBacks = TeacherBondLevel(PeopleSystem.FindTeacherRelation(state, room.homeroomTeacher)) >= 3;
                if (strongRoom || advisorBacks) d += 1;
            }
            return d;
        }

        public static StudyEnergyBreakdown Breakdown(GameState state)
        {
            var st = state?.study;
            var p = state?.player;
            int day = state?.clock?.day ?? 0;
            int baseVal = GameCatalog.BaseStudyEnergy;
            int hap = 0, health = 0, fat = 0;
            if (p != null)
            {
                if (p.happiness >= GameCatalog.StatHighAt) hap = GameCatalog.HighHappinessStudyBonus;
                else if (p.happiness < GameCatalog.StatCritBelow) hap = -GameCatalog.CritHappinessStudyPenalty;
                else if (p.happiness < GameCatalog.StatWarnBelow) hap = -GameCatalog.LowHappinessStudyPenalty;

                if (p.health < GameCatalog.StatCritBelow) health = -GameCatalog.CritHealthStudyPenalty;

                if (p.fatigue >= GameCatalog.FatigueStudyCritAt) fat = -GameCatalog.FatigueStudyCritPenalty;
                else if (p.fatigue >= GameCatalog.FatigueStudyWarnAt) fat = -GameCatalog.FatigueStudyWarnPenalty;
            }
            if (state?.social != null)
            {
                if (state.social.burnoutActive) hap -= GameCatalog.BurnoutStudyPenalty;
                if (state.social.heavyPlayStreak >= 2) fat -= GameCatalog.HeavyPlayStudyPenalty;
            }
            int trait = StudyTraitBonus(PersonalityGrowth.PlayerTraits(state));
            int seat = SeatOf(st?.seatZone).StudyDelta;
            int mastery = MasteryStudyDelta(state);
            int mbti = MbtiStudyDelta(state?.character);
            int env = Clamp(seat + (state?.world != null ? PeerStudyDelta(state) : 0), GameCatalog.StudyEnvMin, GameCatalog.StudyEnvMax);
            int peer = env - seat;
            int max = Math.Max(GameCatalog.MinStudyEnergyMax, baseVal + hap + health + fat + trait + mastery + mbti + env);
            int used = StancesUsed(st, day);
            int spent = st?.studyEnergySpent ?? 0;
            int avail = Math.Max(0, max - used - spent);
            return new StudyEnergyBreakdown(baseVal, hap, health, fat, trait, seat, mastery, mbti, peer, max, used, spent, avail);
        }

        public static int StancesUsed(StudyState st) => StancesUsed(st, 0);

        public static int StancesUsed(StudyState st, int day)
        {
            if (st?.stances == null) return 0;
            int sum = 0;
            for (int i = 0; i < st.stances.Length; i++)
                if (HasClassOnDay(i, day))
                    sum += EffectiveStanceStudyCost(st, i, st.stances[i]);
            return sum;
        }

        public static int ClassMainBonus(StudyState st) => ClassMainBonus(st, 0);

        public static int ClassMainBonus(GameState state, int day) => ClassMainBonus(state?.study, day);

        public static int ClassMainBonus(StudyState st, int day)
        {
            if (st?.stances == null) return 0;
            int bonus = 0;
            for (int i = 0; i < st.stances.Length; i++)
                if (HasClassOnDay(i, day))
                    bonus += StanceOf(st.stances[i]).MainBonus;
            return Clamp(bonus, 0, GameCatalog.MaxClassEnergyBonus);
        }

        public static void SyncTurnMainBonus(GameState state, bool resetRecord = false)
        {
            if (state?.player == null || state.clock == null) return;
            var st = state.study;
            if (st == null) return;
            var p = state.player;
            int turnKey = state.clock.Turn + 1;
            int targetBonus = ClassMainBonus(st, state.clock.day);

            if (resetRecord || st.chargedTurn != turnKey)
            {
                st.chargedTurn = turnKey;
                st.charged = targetBonus;
                return;
            }

            int diff = targetBonus - st.charged;
            if (diff == 0) return;
            p.energyMax = Math.Max(GameCatalog.MinEnergyMax, p.energyMax + diff);
            p.energy = Clamp(p.energy + diff, 0, p.energyMax);
            st.charged = targetBonus;
        }

        public static void RefreshStudyEnergy(GameState state, bool resetTurn = false, bool logTrim = false)
        {
            if (state == null) return;
            var st = state.study ?? (state.study = new StudyState());
            int day = state.clock?.day ?? 0;
            if (resetTurn)
            {
                st.studyEnergySpent = 0;
                st.syncedTurn = (state.clock?.Turn ?? 0) + 1;
            }

            var b = Breakdown(state);
            st.studyEnergyMax = Math.Max(GameCatalog.MinStudyEnergyMax, b.TotalMax + RoomPillarSystem.StudyEnergyBonus(state) - AilmentSystem.StudyPenalty(state));

            bool trimmed = false;
            int safety = 32;
            while (StancesUsed(st, day) + st.studyEnergySpent > st.studyEnergyMax && safety-- > 0)
            {
                int idx = FindTrimCandidate(st, day);
                if (idx < 0) break;
                st.stances[idx] = StepDownStance(st.stances[idx]);
                trimmed = true;
            }

            if (trimmed && logTrim && state.feed != null)
                TurnEngine.AddFeed(state, "BookWarn", "game.feed.class.brain_tired");

            st.studyEnergy = Math.Max(0, st.studyEnergyMax - StancesUsed(st, day) - st.studyEnergySpent);
        }

        public static void PenalizeStudyEnergy(GameState state, int amount)
        {
            var st = Ensure(state);
            st.studyEnergySpent = Math.Min(st.studyEnergyMax, st.studyEnergySpent + Math.Max(0, amount));
            RefreshStudyEnergy(state);
        }

        static int FindTrimCandidate(StudyState st, int day)
        {
            string[] order = { Focus, Normal, Chat };
            foreach (string target in order)
                for (int i = st.stances.Length - 1; i >= 0; i--)
                    if (HasClassOnDay(i, day) && st.stances[i] == target) return i;
            return -1;
        }

        static string StepDownStance(string current)
        {
            if (current == Focus) return Normal;
            if (current == Normal) return Chat;
            return Nap;
        }

        // ---------- การเปลี่ยนท่าทีและโซนที่นั่งจาก UI ----------

        public static bool TrySetStance(GameState state, int subjectIndex, string stanceId, out string errorKey)
        {
            errorKey = null;
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= st.stances.Length) return false;
            int day = state.clock?.day ?? 0;
            bool hasToday = HasClassOnDay(subjectIndex, day);

            var next = StanceOf(stanceId);
            var prev = StanceOf(st.stances[subjectIndex]);
            if (next.Id == prev.Id) return true;

            int nextCost = EffectiveStanceStudyCost(st, subjectIndex, next.Id);
            int prevCost = EffectiveStanceStudyCost(st, subjectIndex, prev.Id);
            int deltaStudy = hasToday ? nextCost - prevCost : 0;
            if (deltaStudy > st.studyEnergy)
            {
                errorKey = "game.study.err.no_study_energy";
                return false;
            }

            int oldBonus = ClassMainBonus(st, day);
            st.stances[subjectIndex] = next.Id;
            int newBonus = ClassMainBonus(st, day);
            int bonusDrop = oldBonus - newBonus;
            if (bonusDrop > 0 && state.player != null && state.player.energy < bonusDrop)
            {
                st.stances[subjectIndex] = prev.Id;
                errorKey = "game.study.err.used_rest_bonus";
                return false;
            }

            RefreshStudyEnergy(state);
            SyncTurnMainBonus(state);
            return true;
        }

        public static bool TrySetSeatZone(GameState state, string zoneId, out string errorKey)
        {
            errorKey = null;
            var st = Ensure(state);
            var next = SeatOf(zoneId);
            if (st.seatZone == next.Id) return true;
            // ครูจับแยกที่นั่งคู่รักที่คุยกันในคาบ: ห้ามย้ายกลับไปนั่งติดกันทันที (RomanceSystem)
            string splitKey = RomanceSystem.SeatZoneBlockKey(state, next.Id);
            if (splitKey != null) { errorKey = splitKey; return false; }

            string prev = st.seatZone;
            int prevTotal = SeatOf(prev).StudyDelta + PeerStudyDelta(state);
            st.seatZone = next.Id;
            int nextTotal = next.StudyDelta + PeerStudyDelta(state);
            int deltaMax = nextTotal - prevTotal;
            if (deltaMax < 0 && st.studyEnergy + deltaMax < 0)
            {
                st.seatZone = prev;
                errorKey = "game.study.err.seat_need_energy";
                return false;
            }

            EnsureZoneSeatmates(state, markActiveKnown: true);
            RefreshStudyEnergy(state);
            return true;
        }

        // ---------- อ่านเนื้อหาล่วงหน้า (Pre-Study) จากหน้าแผนการเรียนประจำเทอม ----------

        public static TaskResult TryPreStudyUnit(GameState state, int subjectIndex, bool useMainEnergy)
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length) return new TaskResult(false, "");
            var nextUnit = NextUnitOf(state, subjectIndex);
            if (nextUnit == null)
                return new TaskResult(false, "game.study.syllabus.no_upcoming");
            if (IsUnitPreStudied(state, nextUnit.Id))
                return new TaskResult(false, "game.study.syllabus.already_prepped");

            int studyCost = Math.Max(1, GameCatalog.PreStudyStudyCost - (st.aptitude[subjectIndex] >= 1 ? 1 : 0));
            int mainCost = Math.Max(3, GameCatalog.PreStudyMainCost - (st.aptitude[subjectIndex] >= 1 ? 2 : 0));
            if (!TrySpendTaskEnergy(state, studyCost, mainCost, useMainEnergy, out var err, extraFatigue: 3))
                return err;

            st.preStudiedUnits.Add(nextUnit.Id);
            state.player.studyActTurn = state.clock.Turn + 1;
            AddSubjectScore(state, subjectIndex, 4);
            string subjId = GameCatalog.Subjects[subjectIndex];
            TurnEngine.AddFeed(state, "Book", "game.feed.study.pre_study", "k:game.subject." + subjId, nextUnit.LocalizedTitle);
            return new TaskResult(true, "game.study.syllabus.prepped_ok", subjId, 4);
        }

        // ---------- ความผูกพันครู–นักเรียน (5 ระดับ + คลินิกครู + ใบ้ข้อสอบ + ผ่อนผัน + เกราะกันหมดไฟ) ----------

        public static int TeacherBondScore(Relation rel)
        {
            if (rel == null) return 0;
            return Clamp((int)Math.Round(rel.close * 0.40 + rel.trust * 0.35 + rel.respect * 0.25, MidpointRounding.AwayFromZero), 0, 100);
        }

        /// <summary>0 ห่างเหิน · 1 ทั่วไป · 2 คุ้นหน้า (กำลังใจ) · 3 ศิษย์โปรด (คลินิก/ใบ้สอบ/ผ่อนผัน) · 4 ศิษย์เอก (กันหมดไฟ/ปัดเกรด)</summary>
        public static int TeacherBondLevel(Relation rel)
        {
            if (rel == null) return 1;
            int score = TeacherBondScore(rel);
            if (score < 30) return 0;
            if (score >= GameCatalog.TeacherBondProtege && rel.talkDays >= GameCatalog.TeacherDaysProtege) return 4;
            if (score >= GameCatalog.TeacherBondFavored && rel.talkDays >= GameCatalog.TeacherDaysFavored) return 3;
            if (score >= GameCatalog.TeacherBondAcquainted && rel.talkDays >= GameCatalog.TeacherDaysAcquainted) return 2;
            return 1;
        }

        public static void RunTurnTeacherCare(GameState state, Random rng)
        {
            var st = Ensure(state);
            var p = state.player;
            if (p == null || state.world?.teachers == null) return;
            if (TurnEngine.SeniorBreak(state)) return;   // ช่วงปลอดภาระของ ม.6 ครูไม่สั่งงานหรือกักตัวแล้ว
            int week = state.clock.week;

            // 1) เกราะกันหมดไฟ: เมื่อผู้เล่นเครียดหนัก (ความสุข < 35 หรือ ล้า >= 70) ครูที่สนิทระดับ 4 หรือครูแนะแนวจะเรียกมาปลอบใจ!
            if (p.happiness < GameCatalog.StatWarnBelow || p.fatigue >= 70)
            {
                var helper = state.world.teachers
                    .Select(t => new { teacher = t, rel = PeopleSystem.FindTeacherRelation(state, t.id) })
                    .Where(x => x.rel != null && x.rel.burnoutSavedWeek != week &&
                                (TeacherBondLevel(x.rel) >= 4 || (x.teacher.role == "guidance" && x.rel.close >= 45)))
                    .OrderByDescending(x => TeacherBondScore(x.rel))
                    .FirstOrDefault();

                if (helper != null)
                {
                    helper.rel.burnoutSavedWeek = week;
                    p.fatigue = Clamp(p.fatigue - 12, 0, 100);
                    TurnEngine.AddHappiness(p, 6);
                    RefreshStudyEnergy(state);
                    st.studyEnergy = Math.Min(st.studyEnergyMax, st.studyEnergy + 2);
                    TurnEngine.AddFeed(state, "Smile", "game.feed.teacher.burnout_save", "t:" + helper.teacher.id);
                    return;
                }
            }

            // 2) กำลังใจต้นสัปดาห์ (วันจันทร์): ครูประจำวิชาที่คุ้นหน้าระดับ 2+ สุ่มพูดให้กำลังใจ
            if (state.clock.day == 0)
            {
                var friendly = new List<(Teacher t, Relation r, int subjIdx)>();
                for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                {
                    var t = TeacherOf(state, GameCatalog.Subjects[i]);
                    var r = t != null ? PeopleSystem.FindTeacherRelation(state, t.id) : null;
                    if (t != null && r != null && TeacherBondLevel(r) >= 2 && st.teacherEncourageWeek[i] != week)
                        friendly.Add((t, r, i));
                }
                if (friendly.Count > 0 && rng.Next(100) < 55)
                {
                    var pick = friendly[rng.Next(friendly.Count)];
                    st.teacherEncourageWeek[pick.subjIdx] = week;
                    pick.r.encouragedWeek = week;
                    TurnEngine.AddHappiness(p, 2);
                    RefreshStudyEnergy(state);
                    TurnEngine.AddFeed(state, "Smile", "game.feed.teacher.encourage", "t:" + pick.t.id, "k:game.subject." + GameCatalog.Subjects[pick.subjIdx]);
                }
            }
        }

        /// <summary>คลินิกติวฟรีกับครูหลังเลิกเรียน (ปลดล็อกเมื่อผูกพันระดับ 3+ หรือคุย >= 3 วันกับครูใจดี/ไฟแรง)</summary>
        public static bool CanUseTeacherClinic(GameState state, int subjectIndex, out string reasonKey)
        {
            reasonKey = null;
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length) return false;
            var teacher = TeacherOf(state, GameCatalog.Subjects[subjectIndex]);
            var rel = teacher != null ? PeopleSystem.FindTeacherRelation(state, teacher.id) : null;
            if (teacher == null || rel == null) return false;
            if (rel.clinicWeek == state.clock.week)
            {
                reasonKey = "game.teacher.clinic.done_week";
                return false;
            }
            int lv = TeacherBondLevel(rel);
            bool kindEarly = lv >= 2 && (teacher.temper == "kind" || teacher.temper == "fresh");
            if (lv < 3 && !kindEarly)
            {
                reasonKey = "game.teacher.clinic.need_bond";
                return false;
            }
            return true;
        }

        public static TaskResult TryTeacherClinic(GameState state, int subjectIndex)
        {
            var st = Ensure(state);
            if (!CanUseTeacherClinic(state, subjectIndex, out string reasonKey))
                return new TaskResult(false, reasonKey ?? "");

            var p = state.player;
            int sCost = Math.Max(1, GameCatalog.TeacherClinicStudyCost - (st.aptitude[subjectIndex] >= 1 ? 1 : 0));
            if (p.energy < GameCatalog.TeacherClinicMainCost)
                return new TaskResult(false, "game.people.act.no_energy", "", GameCatalog.TeacherClinicMainCost);
            if (st.studyEnergy < sCost)
                return new TaskResult(false, "game.study.task.no_study_energy", "", sCost);

            p.energy -= GameCatalog.TeacherClinicMainCost;
            st.studyEnergySpent += sCost;
            RefreshStudyEnergy(state);

            var teacher = TeacherOf(state, GameCatalog.Subjects[subjectIndex]);
            var rel = PeopleSystem.FindOrCreateTeacherRelation(state, teacher);
            int turn = state.clock.Turn;
            rel.clinicWeek = state.clock.week;
            rel.lastTalkTurn = turn;
            if (rel.lastTalkDayTurn != turn) { rel.lastTalkDayTurn = turn; rel.talkDays++; }
            SocialSystem.AddClose(rel, 4);
            rel.trust = Clamp(rel.trust + 3, 0, 100);
            rel.respect = Clamp(rel.respect + 3, 0, 100);

            int gain = teacher.temper == "strict" ? 9 : teacher.temper == "lazy" ? 6 : 8;
            p.studyActTurn = turn + 1;
            st.tutorBuffWeek[subjectIndex] = state.clock.week;
            st.aptTutorCount[subjectIndex] += 2; // ติวกับครูเร่งเงื่อนไขปลดล็อกความถนัด 2 เท่า!
            AddSubjectScore(state, subjectIndex, gain);
            CheckClearTeacherDoubt(state, subjectIndex);
            CheckAptitudeProgress(state, subjectIndex);

            string subjId = GameCatalog.Subjects[subjectIndex];
            TurnEngine.AddFeed(state, "Book", "game.feed.teacher.clinic", "t:" + teacher.id, "k:game.subject." + subjId, "n:" + gain);
            return new TaskResult(true, "game.teacher.clinic.ok", subjId, gain);
        }

        /// <summary>ขอแนวข้อสอบช่วงสัปดาห์ทบทวน (W9/W10/W19/W20) จากครูที่ผูกพันระดับ 3+</summary>
        public static TaskResult TryAskTeacherExamHint(GameState state, int subjectIndex)
        {
            var st = Ensure(state);
            if (!IsExamReviewWeek(state))
                return new TaskResult(false, "game.study.review.not_window");
            int curTerm = CurrentTermNumber(state);
            if (st.teacherExamHintTerm[subjectIndex] == curTerm)
                return new TaskResult(false, "game.teacher.hint.already");

            var teacher = TeacherOf(state, GameCatalog.Subjects[subjectIndex]);
            var rel = teacher != null ? PeopleSystem.FindTeacherRelation(state, teacher.id) : null;
            int lv = TeacherBondLevel(rel);
            if (teacher == null || rel == null || (lv < 3 && !(lv >= 2 && teacher.temper == "lazy")))
                return new TaskResult(false, "game.teacher.hint.need_bond");

            if (state.player.energy < 4)
                return new TaskResult(false, "game.people.act.no_energy", "", 4);
            state.player.energy -= 4;
            rel.examHintTerm = curTerm;
            st.teacherExamHintTerm[subjectIndex] = curTerm;
            string subjId = GameCatalog.Subjects[subjectIndex];
            TurnEngine.AddFeed(state, "Info", "game.feed.teacher.exam_hint", "t:" + teacher.id, "k:game.subject." + subjId);
            return new TaskResult(true, "game.teacher.hint.ok", subjId);
        }

        /// <summary>ขอครูผ่อนผันวันส่งโครงงานเพิ่มอีก 1 เทิร์น (ผูกพันระดับ 3+ เทอมละ 1 ครั้งต่อครู)</summary>
        public static TaskResult TryAskTeacherGrace(GameState state, int taskId)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindProject && !t.waitingGrade && !t.graceExtended);
            if (task == null) return new TaskResult(false, "");
            string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
            var teacher = TeacherOf(state, subjId);
            var rel = teacher != null ? PeopleSystem.FindTeacherRelation(state, teacher.id) : null;
            if (teacher == null || rel == null || TeacherBondLevel(rel) < 3)
                return new TaskResult(false, "game.teacher.grace.need_bond", subjId);
            if (rel.graceUsedTerm == CurrentTermNumber(state))
                return new TaskResult(false, "game.teacher.grace.used", subjId);

            ExtendProject(state, taskId, teacher);
            return new TaskResult(true, "game.teacher.grace.ok", subjId);
        }

        /// <summary>เลื่อนวันส่งโครงงาน 1 เทิร์น ใช้สิทธิ์ผ่อนผันของครูคนนี้ในเทอมนี้ (ขอครูโดยตรง หรือคำร้องฝ่ายวิชาการ)</summary>
        internal static bool ExtendProject(GameState state, int taskId, Teacher teacher)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindProject && !t.waitingGrade && !t.graceExtended);
            if (task == null || teacher == null) return false;
            int dueTurn = (task.dueWeek - 1) * 3 + task.dueDay + 1;
            task.dueWeek = dueTurn / 3 + 1;
            task.dueDay = dueTurn % 3;
            task.graceExtended = true;
            task.overdue = false;
            PeopleSystem.FindOrCreateTeacherRelation(state, teacher).graceUsedTerm = CurrentTermNumber(state);
            SortTasks(st);
            TurnEngine.AddFeed(state, "Check", "game.feed.teacher.grace", "t:" + teacher.id, "k:game.subject." + GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)]);
            return true;
        }

        /// <summary>ได้คะแนนสอบคืนจากคำร้องขอดูคะแนน · สอบปลายภาคที่ปิดเทอมไปแล้วแก้ในสมุดพกของเทอมนั้น</summary>
        internal static bool AddExamPoints(GameState state, int examKind, int term, int subject, int points)
        {
            var st = Ensure(state);
            if (subject < 0 || subject >= GameCatalog.Subjects.Length) return false;
            var report = st.reports?.Find(r => r != null && r.term == term);
            if (report == null)
            {
                if (term != CurrentTermNumber(state)) return false;
                var target = examKind == ExamFinal ? st.finalScore : st.midtermScore;
                target[subject] = Clamp(target[subject] + points, 0, examKind == ExamFinal ? GameCatalog.CapFinalScore : GameCatalog.CapMidtermScore);
                SyncStudy(state);
                return true;
            }
            if (report.scores == null || subject >= report.scores.Length) return false;
            int before = report.scores[subject];
            report.scores[subject] = Clamp(before + points, 0, 100);
            report.totalScore += report.scores[subject] - before;
            // ติด ร หรือ มส อยู่ คะแนนเพิ่มแต่ผลการเรียนยังต้องแก้ตามเดิม
            if (RemedialKindOfGrade(report.grades[subject]) is "" or RemZero && !(report.remedialFixed != null && subject < report.remedialFixed.Length && report.remedialFixed[subject]))
                report.grades[subject] = GradeOfSubject(report.scores[subject], 0, 1, false);
            report.gpaX100 = ComputeGpaX100(report.grades, report.halfCredits);
            RecalculateCumulativeGpax(st);
            st.reports[st.reports.Count - 1].gpaxX100 = CurrentGpaxX100(state);
            return true;
        }

        // ---------- ดัชนีการเรียนหลัก (Academic Standing), ความเข้าใจ และความยากตามหน่วยเรียน ----------

        public static int ComputeAcademicStanding(GameState state)
        {
            var st = state?.study;
            if (st?.understanding == null || st.understanding.Length == 0) return GameCatalog.StartStudy;
            int avgMastery = Clamp((int)Math.Round(st.understanding.Average(), MidpointRounding.AwayFromZero), 0, 100);
            int turnInTerm = (state.clock?.Turn ?? 0) % (GameCatalog.TermWeeks * 3);
            if (turnInTerm < 6) return avgMastery;

            double expectedTarget = turnInTerm < 27
                ? 2.0 + (turnInTerm / 27.0) * 24.0
                : turnInTerm < 59
                    ? 38.0 + ((turnInTerm - 27) / 32.0) * 28.0
                    : 78.0;
            int n = GameCatalog.Subjects.Length;
            double avgTerm = 0;
            for (int i = 0; i < n; i++) avgTerm += TermTotalScore(st, i);
            avgTerm /= n;

            int paceStanding = Clamp((int)Math.Round(avgTerm / Math.Max(1.0, expectedTarget) * 78.0, MidpointRounding.AwayFromZero), 0, 100);
            return Clamp((int)Math.Round(avgMastery * 0.55 + paceStanding * 0.45, MidpointRounding.AwayFromZero), 0, 100);
        }

        public static void SyncStudy(GameState state)
        {
            if (state?.player == null) return;
            state.player.study = ComputeAcademicStanding(state);
        }

        public static void AddStudy(GameState state, int delta)
        {
            var st = Ensure(state);
            for (int i = 0; i < st.understanding.Length; i++)
                st.understanding[i] = Clamp(st.understanding[i] + delta, 0, 100);
            SyncStudy(state);
        }

        public static void AddSubjectScore(GameState state, int subjectIndex, int delta)
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= st.understanding.Length) return;
            st.understanding[subjectIndex] = Clamp(st.understanding[subjectIndex] + delta, 0, 100);
            SyncStudy(state);
        }

        static int ClassDecayForSubject(GameState state, int subjectIndex, int evaluatedTurnKey, int evaluatedWeek, int evaluatedDay)
        {
            var st = state.study;
            var p = state.player;
            var c = state.character;
            int weekInTerm = ((evaluatedWeek - 1) % GameCatalog.TermWeeks) + 1;
            int grade = CurrentGrade(state);
            int termInYr = ((((evaluatedWeek - 1) / GameCatalog.TermWeeks)) % 2) + 1;
            string track = CurriculumCatalog.EffectiveTrack(state);

            // อิงความยากจริงของหน่วยเรียนจาก m1.md–m6.md (1 เบา -> -1, 2 ปกติ -> 0, 3 หนัก -> +1)
            int diff = CurriculumCatalog.EffectiveDifficulty(grade, termInYr, track, subjectIndex, weekInTerm);
            var curUnit = CurriculumCatalog.CurrentCoreUnit(grade, termInYr, subjectIndex, weekInTerm);
            bool preStudied = curUnit != null && IsUnitPreStudied(state, curUnit.Id);
            bool encouraged = st.teacherEncourageWeek != null && subjectIndex < st.teacherEncourageWeek.Length &&
                              st.teacherEncourageWeek[subjectIndex] == evaluatedWeek;

            int decay = 2 + (diff == 3 ? 1 : diff == 1 ? -1 : 0);
            if (preStudied && diff >= 3) decay = Math.Max(1, decay - 1);
            if (encouraged) decay = Math.Max(1, decay - 1);

            bool isCore = ClassesPerWeek(subjectIndex) == 3;
            bool isWeak = st.aptitude != null && subjectIndex < st.aptitude.Length && st.aptitude[subjectIndex] < 0;
            bool tutored = st.tutorBuffWeek != null && subjectIndex < st.tutorBuffWeek.Length && st.tutorBuffWeek[subjectIndex] == evaluatedWeek;

            if (tutored) decay = Math.Max(1, decay - 1);
            else if (p != null && p.studyActTurn == evaluatedTurnKey) decay = Math.Max(1, decay - 1);
            else if (c?.traits != null && (c.traits.Contains("nerd") || c.traits.Contains("good_memory")) && weekInTerm <= 8)
                decay = Math.Max(1, decay - 1);

            if (p != null && c?.traits != null && c.traits.Contains("sleepyhead") && p.fatigue >= 55)
                decay += 1;

            if (isWeak && !tutored && diff >= 2)
                decay += 1;

            if (st.understanding[subjectIndex] >= 80)
                decay += 1;

            var myRoom = state.world != null && state.world.playerRoom >= 0 && state.world.playerRoom < state.world.rooms.Count
                ? state.MyRoom
                : null;
            if (myRoom != null && (myRoom.kind != "regular" || myRoom.number <= 3) &&
                weekInTerm >= 11 && evaluatedDay == 2 && isCore && st.understanding[subjectIndex] >= 65)
                decay += 1;

            return Clamp(decay, 1, 5);
        }

        public static int SubjectTrend(GameState state, int subjectIndex)
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= st.stances.Length) return 0;
            int day = state.clock?.day ?? 0;
            int week = state.clock?.week ?? 1;
            if (!HasClassOnDay(subjectIndex, day)) return 0;

            var stance = StanceOf(st.stances[subjectIndex]);
            int aptBonus = st.aptitude[subjectIndex] > 0 && (stance.Id == Focus || stance.Id == Normal) ? 1 : 0;
            int raw = stance.RawGain + aptBonus;
            int turnKey = (state.clock?.Turn ?? 0) + 1;
            int decay = ClassDecayForSubject(state, subjectIndex, turnKey, week, day);
            int net = raw - decay;
            return net > 0 ? 1 : net < 0 ? -1 : 0;
        }

        // ---------- รันผลคาบเรียน (อัปเดตความเข้าใจ, คะแนนเข้าเรียนหมวด 1 เต็ม 20, และโบนัสทักษะตามหน่วยเรียน) ----------

        public static void ApplyClasses(GameState state) =>
            ApplyClasses(state, state.clock.week, state.clock.day);

        public static void ApplyClasses(GameState state, int classWeek, int classDay)
        {
            var st = Ensure(state);
            var p = state.player;
            int prevTurn = (classWeek - 1) * 3 + classDay;
            int prevTurnKey = prevTurn + 1;
            var rng = new Random(unchecked(state.seed * 13 + (prevTurn + 1) * 104729));
            var seatmate = Seatmate(state);
            var seat = SeatOf(st.seatZone);

            int grade = CurrentGrade(state);
            int termInYr = ((((classWeek - 1) / GameCatalog.TermWeeks)) % 2) + 1;
            int wInTerm = ((classWeek - 1) % GameCatalog.TermWeeks) + 1;
            var focusUnits = new List<(int subj, CurriculumCatalog.UnitDef unit, bool fresh)>();
            // ของหลักและ 7 เสาหลักห้องเรียน: กระดาน/โซนหน้าห้องกระทบความเข้าใจ · โต๊ะ/โซนที่นั่งกระทบคะแนนเข้าเรียน
            int roomMasteryDelta = RoomPillarSystem.MasteryDelta(state) - RoomItemEffects.Total(state, RoomEffectKind.Mastery);
            int roomScoreDeltaX10 = RoomPillarSystem.ClassScoreDeltaX10(state) - RoomItemEffects.Total(state, RoomEffectKind.ClassScore);

            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                if (!HasClassOnDay(i, classDay)) continue;

                string subject = GameCatalog.Subjects[i];
                var stance = StanceOf(st.stances[i]);
                var t = TeacherOf(state, subject);
                var rel = t != null ? PeopleSystem.FindOrCreateTeacherRelation(state, t) : null;
                int decay = ClassDecayForSubject(state, i, prevTurnKey, classWeek, classDay);
                int classesPerWk = ClassesPerWeek(i);

                // ขอพักที่ห้องพยาบาลไว้: ลาป่วยแค่ไม่ได้เรียนคาบนี้ ไม่นับว่าขาด · ครูจับได้ว่าแกล้งป่วยนับเป็นโดด
                int pass = InfirmarySystem.PassFor(state, prevTurnKey, i);
                if (pass > 0)
                {
                    st.understanding[i] = Clamp(st.understanding[i] - decay, 0, 100);
                    continue;
                }
                if (pass < 0) stance = StanceOf(Skip);

                if (stance.Id == Skip)
                {
                    st.skips[i]++;
                    st.understanding[i] = Clamp(st.understanding[i] + stance.RawGain - decay, 0, 100);
                    int skipPenX10 = classesPerWk == 3 ? -5 : classesPerWk == 2 ? -7 : -12;
                    AddClassScoreX10(st, i, skipPenX10);
                    if (rel != null) rel.respect = Clamp(rel.respect - 2, 0, 100);

                    int maxSkips = MaxSkipsOf(i);
                    int warnAt = SkipWarnAtOf(i);
                    if (st.skips[i] == warnAt || st.skips[i] == maxSkips)
                        TurnEngine.AddFeed(state, "DoorOut", "game.feed.class.skip_warn", "k:game.subject." + subject, "n:" + st.skips[i]);
                    else if (st.skips[i] == maxSkips + 1)
                        TurnEngine.AddFeed(state, "BookCrit", "game.feed.class.skip_out", "k:game.subject." + subject);
                    continue;
                }

                // 1) ความเข้าใจบทเรียน (Mastery) + บัฟวิชาการจากสถานที่โซน 1 (ห้องสมุด/แล็บ)
                int aptBonus = st.aptitude[i] > 0 && (stance.Id == Focus || stance.Id == Normal) ? 1 : 0;
                int placeMasteryBonus = (stance.Id == Focus || stance.Id == Normal)
                    ? PlaceSystem.ClassMasteryBonus(state, i, prevTurn)
                    : 0;
                int classGain = stance.RawGain + aptBonus + placeMasteryBonus;
                if (stance.Id == Focus || stance.Id == Normal) classGain = Math.Max(0, classGain + roomMasteryDelta);
                st.understanding[i] = Clamp(st.understanding[i] + classGain - decay, 0, 100);

                // 2) คะแนนเข้าเรียนและมีส่วนร่วมในคาบ (หมวด 1 เพดาน 20.0 คะแนน — โปร่งใส ไม่เสกคะแนนลงหมวดการบ้าน/โครงงาน!)
                int classGainX10 = ClassScoreGainX10(stance.Id, classesPerWk);
                if (stance.Id == Focus || stance.Id == Normal)
                {
                    classGainX10 += PlaceSystem.ClassScoreBonusX10(state, classGainX10, prevTurn);
                    classGainX10 = Math.Max(0, classGainX10 + roomScoreDeltaX10);
                }
                AddClassScoreX10(st, i, classGainX10);

                // 3) สะพานเชื่อมบทเรียนรายสัปดาห์สู่ทักษะผู้เล่น (วาทศิลป์/ผู้นำ/กีฬา/ศิลปะ/ไหวพริบ)
                if (stance.Id == Focus && classDay == 2)
                {
                    var curUnit = CurriculumCatalog.CurrentCoreUnit(grade, termInYr, i, wInTerm);
                    if (curUnit != null && !string.IsNullOrEmpty(curUnit.SkillHook))
                        AddPlayerSkill(state, curUnit.SkillHook, 1);
                }

                // ตั้งใจเรียนวิชาการงานอาชีพ: ได้ทักษะช่าง (docs/classroom-items-damage-plan.md ส่วนที่ 3)
                if (stance.Id == Focus && subject == "career")
                    RoomRepairSystem.OnCareerClass(state, classWeek, classDay);

                // 4) ตั้งใจเรียน: บันทึกไกด์หน่วยเรียนนี้ไว้ช่วยตัดชอยส์การบ้านและข้อสอบ
                if (stance.Id == Focus)
                {
                    var guideUnit = CurriculumCatalog.CurrentCoreUnit(grade, termInYr, i, wInTerm);
                    if (guideUnit != null && !string.IsNullOrEmpty(guideUnit.Id))
                    {
                        bool fresh = !st.studiedUnitGuides.Contains(guideUnit.Id);
                        if (fresh) st.studiedUnitGuides.Add(guideUnit.Id);
                        focusUnits.Add((i, guideUnit, fresh));
                    }
                }

                if (stance.Id == Focus && rel != null)
                {
                    int bonus = seat.Id == SeatFront ? 2 : 1;
                    rel.respect = Clamp(rel.respect + bonus, 0, 100);
                    if (prevTurn % 2 == 0) rel.trust = Clamp(rel.trust + 1, 0, 100);
                }
                else if (stance.Id == Chat)
                {
                    if (seatmate != null)
                    {
                        int closeGain = seat.Id == SeatBack ? 3 : 2;
                        SocialSystem.AddClose(seatmate, closeGain);
                        seatmate.lastTalkTurn = prevTurn;
                    }
                }
                else if (stance.Id == Nap)
                {
                    p.fatigue = Clamp(p.fatigue - 3, 0, 100);
                }

                if (IsStrict(t) && (stance.Id == Chat || stance.Id == Nap) && rng.Next(100) < seat.CatchChance)
                {
                    if (rel != null)
                    {
                        rel.respect = Clamp(rel.respect - 4, 0, 100);
                        rel.trust = Clamp(rel.trust - 3, 0, 100);
                    }
                    p.conduct = Clamp(p.conduct - StaffRoomSystem.Penalty(state, 2), 0, 100);
                    AddClassScoreX10(st, i, -5);
                    TurnEngine.AddFeed(state, "BookWarn", "game.feed.class.caught", "t:" + t.id, "k:game.subject." + subject);
                }

                CheckClearTeacherDoubt(state, i);
                CheckAptitudeProgress(state, i);
            }

            if (prevTurn % 2 == 1)
                RollClassroomMoment(state, st, seatmate, classDay, rng);

            LogLearnedNotes(state, focusUnits, grade, rng);
            SyncStudy(state);
        }

        public const int MaxLearnedNotesPerDay = 2;

        /// <summary>
        /// บันทึก "จดจากคาบ" ลงเรื่องราวประจำวัน ไม่เกิน 2 รายการต่อวัน (หน่วยที่เพิ่งเรียนครั้งแรกก่อน)
        /// เนื้อหาคือโจทย์จริงของหน่วยนั้นพร้อมคำตอบและเหตุผล ข้อที่จดไว้มีโอกาสออกเป็นการบ้านและข้อสอบมากขึ้น
        /// </summary>
        static void LogLearnedNotes(GameState state, List<(int subj, CurriculumCatalog.UnitDef unit, bool fresh)> focusUnits, int grade, Random rng)
        {
            if (focusUnits == null || focusUnits.Count == 0 || state.feed == null) return;
            var st = state.study;
            var picks = focusUnits
                .Select(f => (f, order: (f.fresh ? 0 : 100) + rng.Next(50)))
                .OrderBy(x => x.order)
                .Take(MaxLearnedNotesPerDay)
                .Select(x => x.f)
                .ToList();
            foreach (var f in picks)
            {
                string subjArg = "k:game.subject." + GameCatalog.Subjects[f.subj];
                string unitArg = "u:" + f.unit.Id;
                string noteKey = PickNoteKey(state, grade, f.subj, f.unit.Id, rng);
                if (noteKey != null)
                {
                    if (!st.notedQuestions.Contains(noteKey)) st.notedQuestions.Add(noteKey);
                    TurnEngine.AddFeed(state, "GraduationCap", "game.feed.class.learned", subjArg, "q:" + noteKey, unitArg);
                }
                else
                    TurnEngine.AddFeed(state, "GraduationCap", "game.feed.class.learned", subjArg, "w:" + f.unit.Id, unitArg);
            }
        }

        /// <summary>เลือกโจทย์ปรนัยหรือใช่/ไม่ใช่ของหน่วยเรียนนั้นมาจด (ข้อที่ยังไม่เคยจดก่อน) คืนรหัส grade|subject|index</summary>
        static string PickNoteKey(GameState state, int grade, int subj, string unitId, Random rng)
        {
            string subjId = GameCatalog.Subjects[subj];
            var bank = CurriculumQuestionBank.ForGrade(grade);
            if (bank == null || !bank.BySubject.TryGetValue(subjId, out var list)) return null;
            var cands = new List<int>();
            for (int i = 0; i < list.Count; i++)
                if (list[i].UnitId == unitId && IsNoteWorthy(list[i]))
                    cands.Add(i);
            // หน่วยนี้ไม่มีโจทย์ที่เป็นความรู้จริง: ใช้โจทย์ของวิชาเดียวกันที่เรียนช่วงสัปดาห์เดียวกันแทน
            var unit = CurriculumCatalog.FindById(unitId);
            if (cands.Count == 0 && unit != null)
                for (int i = 0; i < list.Count; i++)
                    if (list[i].Term == unit.Term && list[i].FromWeek <= unit.ToWeek && list[i].ToWeek >= unit.FromWeek && IsNoteWorthy(list[i]))
                        cands.Add(i);
            // ถ้ายังไม่มี ให้ดึงจากเทอมเดียวกันของวิชานั้น เพื่อให้ผู้เล่นได้ความรู้จริงไปใช้ทำการบ้าน/สอบเสมอ
            if (cands.Count == 0 && unit != null)
                for (int i = 0; i < list.Count; i++)
                    if (list[i].Term == unit.Term && IsNoteWorthy(list[i]))
                        cands.Add(i);
            if (cands.Count == 0) return null;
            var fresh = cands.Where(i => !state.study.notedQuestions.Contains(NoteKey(grade, subjId, i))).ToList();
            var pool = fresh.Count > 0 ? fresh : cands;
            return NoteKey(grade, subjId, pool[rng.Next(pool.Count)]);
        }

        static string NoteKey(int grade, string subjId, int index) => grade + "|" + subjId + "|" + index;

        // โจทย์แม่แบบที่ถามแค่ว่าเนื้อหาอยู่หน่วยไหนหรือควรเตรียมเรื่องอะไร ไม่ได้ให้ความรู้ จึงไม่เอามาจด
        static readonly string[] MetaPromptStarts = { "เนื้อหาเรื่อง '", "หัวข้อสำคัญที่ต้องเข้าใจในหน่วย", "หากต้องการเตรียมตัวล่วงหน้า", "ในวิชา", "หน่วยการเรียนรู้" };
        static readonly string[] MetaExplainStarts = { "เรียนในช่วงสัปดาห์", "เนื้อหาหลักของ", "หน่วย '" };

        /// <summary>โจทย์ปรนัยหรือใช่/ไม่ใช่ที่มีคำตอบเป็นความรู้จริง (ไม่ใช่โจทย์ถามว่าอยู่หน่วยไหน)</summary>
        public static bool IsNoteWorthy(CurriculumQuestionBank.Entry e)
        {
            if (e == null || string.IsNullOrEmpty(e.Prompt)) return false;
            if (MetaPromptStarts.Any(m => e.Prompt.StartsWith(m, StringComparison.Ordinal))) return false;
            if (e.Kind == CurriculumQuestionBank.KindMcq)
                return e.Options != null && e.Options.Length > 0 && !string.IsNullOrEmpty(e.Options[0]);
            if (e.Kind == CurriculumQuestionBank.KindTrueFalse)
                return e.Prompt.Length >= 14;
            return false;
        }

        static bool UsefulExplanation(string why, string answer) =>
            why.Length > 0 && why.Length <= 110 && !why.Contains("->") && (answer.Length == 0 || !why.Contains(answer)) &&
            !MetaExplainStarts.Any(m => why.StartsWith(m, StringComparison.Ordinal));

        /// <summary>โจทย์ในคลังนี้ผู้เล่นเคยจดคำตอบไว้จากคาบแล้วหรือยัง</summary>
        public static bool IsNotedEntry(GameState state, int grade, CurriculumQuestionBank.Entry e)
        {
            var noted = state?.study?.notedQuestions;
            if (e == null || noted == null || noted.Count == 0) return false;
            var bank = CurriculumQuestionBank.ForGrade(grade);
            if (bank == null || !bank.BySubject.TryGetValue(e.Subject ?? "", out var list)) return false;
            int idx = list.IndexOf(e);
            return idx >= 0 && noted.Contains(NoteKey(grade, e.Subject, idx));
        }

        /// <summary>เลือกโจทย์จากคลัง: ถ้ามีข้อที่จดไว้จากคาบ มีโอกาส 40% ที่จะได้ข้อนั้น</summary>
        static CurriculumQuestionBank.Entry PickPreferNoted(GameState state, int grade, List<CurriculumQuestionBank.Entry> pool, Random rng)
        {
            if (pool == null || pool.Count == 0) return null;
            var noted = pool.Where(e => IsNotedEntry(state, grade, e)).ToList();
            if (noted.Count > 0 && rng.Next(100) < NotedQuestionPickPct) return noted[rng.Next(noted.Count)];
            return pool[rng.Next(pool.Count)];
        }

        public const int NotedQuestionPickPct = 40;

        public sealed class LearnedNoteCard
        {
            public string SubjectId = "";
            public string SubjectName = "";
            public string UnitTitle = "";
            public string Prompt = "";
            public string KeyTakeaway = "";
            public string Reason = "";
            public bool IsWarning;
        }

        /// <summary>แปลงรายการฟีด game.feed.class.learned ให้เป็นการ์ดสรุปความรู้ที่ผู้เล่นอ่านและนำไปใช้ทำการบ้าน/สอบได้จริง</summary>
        public static LearnedNoteCard ParseLearnedNote(GameState state, FeedEntry entry)
        {
            if (entry == null || entry.args == null || entry.args.Length < 2) return null;
            string subjArg = entry.args[0] ?? "";
            string subjId = subjArg.StartsWith("k:game.subject.", StringComparison.Ordinal)
                ? subjArg.Substring("k:game.subject.".Length)
                : "";
            int subjIdx = Array.IndexOf(GameCatalog.Subjects, subjId);
            string subjName = subjIdx >= 0 ? SubjectName(state, subjIdx) : (subjArg.StartsWith("k:", StringComparison.Ordinal) ? Loc.Get(subjArg.Substring(2)) : subjArg);

            string unitId = entry.args.Length >= 3 && entry.args[2] != null && entry.args[2].StartsWith("u:", StringComparison.Ordinal)
                ? entry.args[2].Substring(2)
                : "";
            string payload = entry.args[1] ?? "";

            if (payload.StartsWith("q:", StringComparison.Ordinal))
            {
                var e = ResolveNoteEntry(payload.Substring(2));
                if (e != null)
                {
                    if (string.IsNullOrEmpty(unitId)) unitId = e.UnitId ?? "";
                    var u = CurriculumCatalog.FindById(unitId);
                    string q = CleanNotePrompt(e.Prompt);
                    string why = (e.Explanation ?? "").Trim();
                    if (e.Kind == CurriculumQuestionBank.KindTrueFalse)
                    {
                        bool ok = e.TrueIsCorrect;
                        // ตัด prefix แม่แบบ "พิจารณาข้อความต่อไปนี้เกี่ยวกับ '...': " หรือ "ข้อใดถูกต้องหรือไม่ในหน่วย '...': " ออกให้สั้นกระชับ
                        string cleanTf = System.Text.RegularExpressions.Regex.Replace(q, @"^(พิจารณาข้อความต่อไปนี้เกี่ยวกับ|ข้อใดถูกต้องหรือไม่ในหน่วย)\s*'[^']*'\s*:\s*", "").Trim();
                        if (cleanTf.Contains("->"))
                        {
                            var sp = cleanTf.Split(new[] { "->" }, 2, StringSplitOptions.None);
                            string left = TrimTrailingQuestionWord(sp[0].Trim());
                            string right = sp[1].Trim();
                            if (ok)
                            {
                                return new LearnedNoteCard
                                {
                                    SubjectId = subjId,
                                    SubjectName = subjName,
                                    UnitTitle = u?.LocalizedTitle ?? "",
                                    Prompt = Loc.Format("game.study.note.is_ans", left, right),
                                    KeyTakeaway = "",
                                    Reason = "",
                                    IsWarning = false,
                                };
                            }
                            string fix = UsefulExplanation(why, "") ? why : Loc.Get("game.study.note.not_true");
                            return new LearnedNoteCard
                            {
                                SubjectId = subjId,
                                SubjectName = subjName,
                                UnitTitle = u?.LocalizedTitle ?? "",
                                Prompt = left + " (" + fix + ")",
                                KeyTakeaway = "",
                                Reason = "",
                                IsWarning = true,
                            };
                        }
                        if (ok)
                        {
                            return new LearnedNoteCard
                            {
                                SubjectId = subjId,
                                SubjectName = subjName,
                                UnitTitle = u?.LocalizedTitle ?? "",
                                Prompt = cleanTf,
                                KeyTakeaway = "",
                                Reason = "",
                                IsWarning = false,
                            };
                        }
                        string warnShort = UsefulExplanation(why, "")
                            ? Loc.Get("game.study.note.not_true") + " (" + why + ")"
                            : Loc.Get("game.study.note.not_true");
                        return new LearnedNoteCard
                        {
                            SubjectId = subjId,
                            SubjectName = subjName,
                            UnitTitle = u?.LocalizedTitle ?? "",
                            Prompt = cleanTf + " — " + warnShort,
                            KeyTakeaway = "",
                            Reason = "",
                            IsWarning = true,
                        };
                    }
                    string a = e.Options != null && e.Options.Length > 0 ? e.Options[0].Trim() : "";
                    string cleanQ = TrimTrailingQuestionWord(q);
                    return new LearnedNoteCard
                    {
                        SubjectId = subjId,
                        SubjectName = subjName,
                        UnitTitle = u?.LocalizedTitle ?? "",
                        Prompt = Loc.Format("game.study.note.is_ans", cleanQ, a),
                        KeyTakeaway = "",
                        Reason = "",
                        IsWarning = false,
                    };
                }
            }

            if (payload.StartsWith("w:", StringComparison.Ordinal))
            {
                if (string.IsNullOrEmpty(unitId)) unitId = payload.Substring(2);
                var u = CurriculumCatalog.FindById(unitId);
                return new LearnedNoteCard
                {
                    SubjectId = subjId,
                    SubjectName = subjName,
                    UnitTitle = u?.LocalizedTitle ?? "",
                    Prompt = UnitKeyPoint(u),
                    KeyTakeaway = "",
                    Reason = "",
                    IsWarning = false,
                };
            }
            return null;
        }

        static string TrimTrailingQuestionWord(string q)
        {
            if (string.IsNullOrEmpty(q)) return "";
            string s = q.Trim().TrimEnd('?', '？', ' ');
            string[] tails = { "คือข้อใด", "ได้แก่ข้อใด", "ตรงกับข้อใด", "หมายถึงข้อใด", "คืออะไร", "ข้อใด" };
            foreach (string t in tails)
                if (s.EndsWith(t, StringComparison.Ordinal) && s.Length > t.Length + 4)
                    s = s.Substring(0, s.Length - t.Length).Trim();
            return s;
        }

        static CurriculumQuestionBank.Entry ResolveNoteEntry(string key)
        {
            var p = (key ?? "").Split('|');
            if (p.Length != 3 || !int.TryParse(p[0], out int grade) || !int.TryParse(p[2], out int idx)) return null;
            var bank = CurriculumQuestionBank.ForGrade(grade);
            if (bank == null || !bank.BySubject.TryGetValue(p[1], out var list) || idx < 0 || idx >= list.Count) return null;
            return list[idx];
        }

        static string CleanNotePrompt(string raw) =>
            System.Text.RegularExpressions.Regex.Replace(raw ?? "", @"\s*\((ชุดที่|ชุดฝึก)[^)]*\)", "").Trim();

        /// <summary>ข้อความบันทึก: โจทย์ + คำตอบ (+ เหตุผลถ้าสั้นพอ) จากรหัส grade|subject|index</summary>
        public static string NoteText(string key)
        {
            var e = ResolveNoteEntry(key);
            if (e == null) return "";
            string q = CleanNotePrompt(e.Prompt);
            string why = (e.Explanation ?? "").Trim();
            if (e.Kind == CurriculumQuestionBank.KindTrueFalse)
            {
                string tfAns = Loc.Get(e.TrueIsCorrect ? "game.study.quiz.tf_yes" : "game.study.quiz.tf_no");
                return UsefulExplanation(why, "")
                    ? Loc.Format("game.study.note.qa_why", q, tfAns, why)
                    : Loc.Format("game.study.note.qa", q, tfAns);
            }
            string a = e.Options != null && e.Options.Length > 0 ? e.Options[0].Trim() : "";
            return UsefulExplanation(why, a)
                ? Loc.Format("game.study.note.qa_why", q, a, why)
                : Loc.Format("game.study.note.qa", q, a);
        }

        /// <summary>หน่วยเรียนนี้เคยตั้งใจเรียนในคาบแล้วหรือยัง (ไกด์ช่วยจำ)</summary>
        public static bool HasClassGuide(GameState state, string unitId) =>
            !string.IsNullOrEmpty(unitId) && state?.study?.studiedUnitGuides != null && state.study.studiedUnitGuides.Contains(unitId);

        /// <summary>ประเด็นสำคัญ 1–2 ข้อแรกของหน่วยเรียน ใช้เขียนบันทึกสิ่งที่ได้เรียนรู้</summary>
        public static string UnitKeyPoint(CurriculumCatalog.UnitDef unit)
        {
            if (unit == null) return "";
            string topics = unit.LocalizedTopics;
            if (string.IsNullOrEmpty(topics)) return unit.LocalizedTitle ?? "";
            var parts = topics.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            if (parts.Count == 0) return topics.Trim();
            string point = parts.Count >= 2 && parts[0].Length + parts[1].Length < 70 ? parts[0] + " " + parts[1] : parts[0];
            return point.Length > 90 ? point.Substring(0, 88).TrimEnd() + "…" : point;
        }

        internal static void AddPlayerSkill(GameState state, string skillId, int delta)
        {
            if (state?.player?.skills == null || string.IsNullOrEmpty(skillId)) return;
            int idx = Array.IndexOf(GameCatalog.Skills, skillId);
            if (idx >= 0 && idx < state.player.skills.Length)
                state.player.skills[idx] = Clamp(state.player.skills[idx] + delta, 0, 100);
        }

        static int ClassScoreGainX10(string stanceId, int classesPerWeek)
        {
            if (classesPerWeek == 3)
                return stanceId == Focus ? 5 : stanceId == Normal ? 3 : stanceId == Chat ? 1 : 0;
            if (classesPerWeek == 2)
                return stanceId == Focus ? 7 : stanceId == Normal ? 5 : stanceId == Chat ? 2 : 0;
            return stanceId == Focus ? 14 : stanceId == Normal ? 10 : stanceId == Chat ? 4 : 0;
        }

        static void RollClassroomMoment(GameState state, StudyState st, Relation seatmate, int classDay, Random rng)
        {
            var candidates = Enumerable.Range(0, GameCatalog.Subjects.Length)
                .Where(i => HasClassOnDay(i, classDay) && st.stances[i] != Skip && st.stances[i] != Nap).ToList();
            if (candidates.Count == 0) return;

            int pick = candidates[rng.Next(candidates.Count)];
            string subject = GameCatalog.Subjects[pick];
            var teacher = TeacherOf(state, subject);
            if (teacher == null || rng.Next(100) >= 55) return;

            int mastery = st.understanding[pick];
            var p = state.player;
            if (mastery >= 72)
            {
                var rel = PeopleSystem.FindOrCreateTeacherRelation(state, teacher);
                if (rel != null) rel.respect = Clamp(rel.respect + 2, 0, 100);
                AddClassScoreX10(st, pick, 5);
                int myGroup = state.Me != null ? state.Me.group : 0;
                if (p.reputation != null && myGroup >= 0 && myGroup < CreationCatalog.Groups.Length)
                    p.reputation[myGroup] = Clamp(p.reputation[myGroup] + 2, 0, 100);
                TurnEngine.AddFeed(state, "Star", "game.feed.class.answer_ace", "t:" + teacher.id, "k:game.subject." + subject);
            }
            else if (mastery < 42)
            {
                if (seatmate != null && seatmate.close >= 35)
                {
                    SocialSystem.AddClose(seatmate, 2);
                    TurnEngine.AddFeed(state, "Users", "game.feed.class.seatmate_save", "s:" + seatmate.student, "k:game.subject." + subject);
                }
                else
                {
                    TurnEngine.AddHappiness(p, -2);
                    TurnEngine.AddFeed(state, "FaceWarn", "game.feed.class.answer_stumble", "t:" + teacher.id, "k:game.subject." + subject);
                }
            }
        }

        // ---------- ทบทวนบทเรียนก่อนสอบ (สัปดาห์ที่ 9–10 และ 19–20) ----------

        public static TaskResult TryExamReview(GameState state, int subjectIndex, bool useMainEnergy)
        {
            var st = Ensure(state);
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length) return new TaskResult(false, "");
            if (!IsExamReviewWeek(state))
                return new TaskResult(false, "game.study.review.not_window");

            int sCost = Math.Max(1, GameCatalog.ExamReviewStudyCost - (st.aptitude[subjectIndex] >= 1 ? 1 : 0));
            int mCost = Math.Max(4, GameCatalog.ExamReviewMainCost - (st.aptitude[subjectIndex] >= 1 ? 2 : 0));
            if (!TrySpendTaskEnergy(state, sCost, mCost, useMainEnergy, out var err, extraFatigue: 5))
                return err;

            state.player.studyActTurn = state.clock.Turn + 1;
            AddSubjectScore(state, subjectIndex, 6);
            CheckClearTeacherDoubt(state, subjectIndex);
            CheckAptitudeProgress(state, subjectIndex);
            string subjId = GameCatalog.Subjects[subjectIndex];
            return new TaskResult(true, "game.study.review.ok", subjId, 6);
        }

        // ---------- หมวด "งานของคุณ": การบ้านครบทั้ง 8 วิชา (5 ชิ้น×6 คะแนน = 30) + โครงงาน/งานกลุ่ม 10 คะแนน ----------

        /// <summary>ทุกวิชาทั้ง 8 วิชาเป็นการบ้านแบบมีคำถาม (ใช่/ไม่ใช่, 4 ตัวเลือก) หรือตัดสินใจเชิงสถานการณ์ทั้งหมด</summary>
        public static bool IsQuizHomework(StudyTask t) =>
            t != null && t.kind == KindHomework && !t.waitingGrade;

        public static void SpawnInitialTasks(GameState state)
        {
            var st = state.study;
            if (st == null || st.tasks.Count > 0) return;
            var rng = new Random(unchecked(state.seed * 29 + 7));
            int[] starterPool = { 0, 1, 2, 4 };
            int subj = starterPool[rng.Next(starterPool.Length)];
            AddHomeworkTask(state, subj, 1, 1, rng);
        }

        static void AddHomeworkTask(GameState state, int subj, int dueWeek, int dueDay, Random rng)
        {
            var st = state.study;
            var unit = CurrentUnitOf(state, subj);
            string format = PickHomeworkFormat(subj, unit, st.hwSpawnedTerm[subj], rng);
            st.hwSpawnedTerm[subj]++;
            st.tasks.Add(new StudyTask
            {
                id = st.nextTaskId++,
                kind = KindHomework,
                subject = subj,
                step = 0,
                maxSteps = 1,
                assignedTurn = state.clock?.Turn ?? 0,
                dueWeek = dueWeek,
                dueDay = dueDay,
                rewardScore = 6,
                costStudy = GameCatalog.HomeworkStudyCost,
                costMain = GameCatalog.HomeworkMainCost,
                unitId = unit?.Id ?? "",
                unitTitle = unit?.LocalizedTitle ?? "",
                hwFormat = format,
            });
        }

        static string PickHomeworkFormat(int subj, CurriculumCatalog.UnitDef unit, int nthInTerm, Random rng)
        {
            // สัดส่วนสมดุล: วิชาสายปฏิบัติ (health, arts, career) มีแนวโน้มเป็นสถานการณ์ตัดสินใจมากขึ้น ส่วนทุกวิชาสลับ TF / MCQ / Decision อย่างหลากหลาย!
            bool practicalSubj = subj >= 5 || (unit != null && (unit.HasWork("practical") || unit.HasWork("group")));
            int roll = (rng.Next(100) + nthInTerm * 37) % 100;
            if (practicalSubj)
                return roll < 42 ? "decision" : roll < 72 ? "tf" : "mcq";
            return roll < 34 ? "tf" : roll < 76 ? "mcq" : "decision";
        }

        static int ActiveNormalTaskCount(StudyState st) =>
            st.tasks.Count(t => !t.waitingGrade && !t.overdue && !t.isRemedial);

        /// <summary>จำนวนแถวงานปกติ (งานแก้ 0/ร/มส/มผ ไม่นับรวม จะได้ไม่เบียดการบ้านใหม่)</summary>
        static int NormalRowCount(StudyState st) => st.tasks.Count(t => !t.isRemedial);

        public static void SpawnTasksForTurn(GameState state)
        {
            var st = Ensure(state);
            RefillRemedialQueue(state, RemedialLimit(state));
            if (TurnEngine.SeniorBreak(state)) return;   // ม.6 หลังสอบปลายภาค ไม่มีการบ้านหรือโครงงานใหม่
            if (NormalRowCount(st) >= MaxTotalTaskRows || ActiveNormalTaskCount(st) >= MaxActiveTasks) return;

            int week = state.clock.week;
            int day = state.clock.day;
            int turn = state.clock.Turn;
            int weekInTerm = WeekInTerm(state);
            // สัปดาห์สอบกลางภาค/ปลายภาค (W10, W20) และสัปดาห์ทบทวน (W9, W19) ไม่ออกการบ้านใหม่เพิ่ม
            int fwk = TurnEngine.FinalWeekInTerm(week);
            if (weekInTerm == 9 || weekInTerm == 10 || weekInTerm == fwk - 1 || weekInTerm == fwk) return;

            var rng = new Random(unchecked(state.seed * 43 + turn * 6151));
            int halfCap = weekInTerm <= 8 ? 3 : GameCatalog.HomeworkPerSubjectPerTerm; // ครึ่งแรก 3 ชิ้น, ครึ่งหลังอีก 2 ชิ้น = 5 ชิ้น/วิชา!

            // จ่ายการบ้านตามตารางคาบเรียนของวันนั้น (เน้นวิชาที่ยังตามหลังเป้าหมาย 5 ชิ้น และให้ความสำคัญวิชารองวันที่มีคาบเพราะมีแค่สัปดาห์ละ 1 คาบ!)
            int maxSpawnToday = TurnEngine.SeniorEase(state) ? (day == 0 ? 1 : 0) : (day == 2 ? 1 : 2);   // ม.6 หลังยื่นพอร์ต สั่งงานสัปดาห์ละชิ้น
            for (int k = 0; k < maxSpawnToday; k++)
            {
                if (ActiveNormalTaskCount(st) >= MaxActiveTasks || NormalRowCount(st) >= MaxTotalTaskRows) break;
                int hwSubj = PickBalancedHomeworkSubject(st, day, weekInTerm, halfCap, rng);
                if (hwSubj < 0) break;

                NextDueAfterTurns(state.clock, ClassesPerWeek(hwSubj) == 1 ? 3 : 2, out int dueW, out int dueD);
                AddHomeworkTask(state, hwSubj, dueW, dueD, rng);
            }

            // จ่ายโครงงาน / ชิ้นงานประจำเทอม (วิชาละ 1 ชิ้น เต็ม 10 คะแนน ไม่เกิน 2 ชิ้นค้างพร้อมกัน)
            int activeProjects = st.tasks.Count(t => t.kind == KindProject && !t.waitingGrade);
            bool projectWindow = day == 0 && (TurnEngine.SeniorEase(state)
                ? (weekInTerm == 11 || weekInTerm == 15)
                : (weekInTerm == 2 || weekInTerm == 4 || weekInTerm == 6 || weekInTerm == 11 || weekInTerm == 13 || weekInTerm == 15 || weekInTerm == 17));
            if (projectWindow && activeProjects < 1 && NormalRowCount(st) < MaxTotalTaskRows)
            {
                int projSubj = PickTermProjectSubject(state, st, weekInTerm, rng);
                if (projSubj >= 0)
                {
                    var unit = CurrentUnitOf(state, projSubj);
                    bool isMinor = ClassesPerWeek(projSubj) == 1;
                    st.projSpawnedTerm[projSubj] = true;
                    st.tasks.Add(new StudyTask
                    {
                        id = st.nextTaskId++,
                        kind = KindProject,
                        subject = projSubj,
                        step = 0,
                        maxSteps = isMinor ? 2 : 3, // วิชารอง/ปฏิบัติ 2 ขั้นกระชับ วิชาหลัก 3 ขั้น
                        assignedTurn = turn,
                        dueWeek = Math.Min(week + 2, ((week - 1) / GameCatalog.TermWeeks + 1) * GameCatalog.TermWeeks - 1),
                        dueDay = 2,
                        rewardScore = 10,
                        costStudy = 4,
                        costMain = 9,
                        unitId = unit?.Id ?? "",
                        unitTitle = unit?.LocalizedTitle ?? "",
                        isGroupWork = unit?.IsGroupWork ?? false,
                    });
                }
            }

            SortTasks(st);
        }

        static int PickBalancedHomeworkSubject(StudyState st, int day, int weekInTerm, int halfCap, Random rng)
        {
            var busy = new HashSet<int>(st.tasks.Where(t => t.kind == KindHomework).Select(t => t.subject));
            double progress = weekInTerm <= 8 ? weekInTerm / 8.0 : (weekInTerm - 10) / 8.0;
            int targetNow = weekInTerm <= 8
                ? Math.Min(3, (int)Math.Ceiling(progress * 3.0))
                : Math.Min(GameCatalog.HomeworkPerSubjectPerTerm, 3 + (int)Math.Ceiling(progress * 2.0));

            var candidates = new List<(int subj, int priority)>();
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                if (busy.Contains(i)) continue;
                if (st.hwSpawnedTerm[i] >= halfCap) continue;
                if (!HasClassOnDay(i, day)) continue;

                int deficit = targetNow - st.hwSpawnedTerm[i];
                if (deficit <= 0 && st.hwSpawnedTerm[i] >= targetNow) continue;

                // วิชารอง (1-2 คาบ/สัปดาห์) ได้ลำดับความสำคัญสูงกว่าในวันที่มีคาบเรียน เพราะจำนวนคาบทั้งเทอมน้อยกว่า!
                int cpw = ClassesPerWeek(i);
                int prio = deficit * 10 + (cpw == 1 ? 8 : cpw == 2 ? 4 : 0) + rng.Next(0, 4);
                candidates.Add((i, prio));
            }
            if (candidates.Count == 0) return -1;
            return candidates.OrderByDescending(c => c.priority).First().subj;
        }

        static int PickTermProjectSubject(GameState state, StudyState st, int weekInTerm, Random rng)
        {
            var pool = Enumerable.Range(0, GameCatalog.Subjects.Length)
                .Where(i => !st.projSpawnedTerm[i] && !st.tasks.Any(t => t.subject == i && t.kind == KindProject))
                .ToList();
            if (pool.Count == 0) return -1;
            // เลือกวิชาที่หน่วยเรียนสัปดาห์นี้ระบุว่าเป็นโครงงาน/งานกลุ่ม/สอบปฏิบัติก่อน
            var matched = pool.Where(i =>
            {
                var u = CurrentUnitOf(state, i);
                return u != null && u.IsProjectUnit;
            }).ToList();
            if (matched.Count > 0) return matched[rng.Next(matched.Count)];
            return pool[rng.Next(pool.Count)];
        }

        public static void ResolveDueTasks(GameState state)
        {
            var st = Ensure(state);
            int today = state.clock.Date;

            var readyProjects = st.tasks.Where(t => t.kind == KindProject && t.waitingGrade && GameClock.DateOf(t.dueWeek, t.dueDay) <= today).ToList();
            foreach (var proj in readyProjects)
                FinalizeGradedProject(state, proj);

            var expired = st.tasks.Where(t => !t.waitingGrade && !t.overdue && !t.isRemedial && GameClock.DateOf(t.dueWeek, t.dueDay) < today).ToList();
            if (expired.Count == 0)
            {
                SortTasks(st);
                return;
            }

            PersonalityGrowth.StudySetback(state);
            var redoToAdd = new List<int>();
            foreach (var task in expired)
            {
                string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
                var teacher = TeacherOf(state, subjId);
                var rel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;

                if (task.kind == KindHomework)
                {
                    st.tasks.Remove(task);
                    AddSubjectScore(state, task.subject, -3);
                    if (rel != null) rel.respect = Clamp(rel.respect - 1, 0, 100);
                    SocialSystem.Ensure(state).missedHomeworkStreak++;
                    TurnEngine.AddHappiness(state.player, -2, GameCatalog.PassiveHapDrainFloor);
                    TurnEngine.AddFeed(state, "BookWarn", "game.feed.task.missed_hw", "k:game.subject." + subjId);
                    redoToAdd.Add(task.subject);
                }
                else if (task.kind == KindProject)
                {
                    task.overdue = true;
                    st.missedWorks[task.subject]++;
                    AddSubjectScore(state, task.subject, -3);
                    SocialSystem.Ensure(state).missedHomeworkStreak += 2;
                    TurnEngine.AddHappiness(state.player, -4, GameCatalog.PassiveHapDrainFloor);
                    if (rel != null)
                    {
                        rel.respect = Clamp(rel.respect - 2, 0, 100);
                        rel.trust = Clamp(rel.trust - 1, 0, 100);
                    }
                    TurnEngine.AddFeed(state, "BookCrit", "game.feed.task.proj_overdue_r", "k:game.subject." + subjId);
                }
                else if (task.kind == KindRedo)
                {
                    st.tasks.Remove(task);
                    AddSubjectScore(state, task.subject, -3);
                    st.missedWorks[task.subject]++;
                    SocialSystem.Ensure(state).missedHomeworkStreak++;
                    TurnEngine.AddHappiness(state.player, -3, GameCatalog.PassiveHapDrainFloor);
                    if (rel != null) rel.respect = Clamp(rel.respect - 2, 0, 100);
                    TurnEngine.AddFeed(state, "BookCrit", "game.feed.task.missed_redo",
                        "k:game.subject." + subjId, "n:" + st.missedWorks[task.subject]);
                }
            }

            foreach (int subj in redoToAdd)
            {
                if (NormalRowCount(st) >= MaxTotalTaskRows) break;
                if (st.tasks.Any(t => t.subject == subj && t.kind == KindRedo && !t.isRemedial)) continue;
                NextDueAfterTurns(state.clock, 2, out int dueW, out int dueD);
                st.tasks.Add(new StudyTask
                {
                    id = st.nextTaskId++,
                    kind = KindRedo,
                    subject = subj,
                    step = 0,
                    maxSteps = 1,
                    assignedTurn = state.clock.Turn,
                    dueWeek = dueW,
                    dueDay = dueD,
                    rewardScore = 3,
                    costStudy = GameCatalog.RedoStudyCost,
                    costMain = GameCatalog.RedoMainCost,
                });
            }

            SortTasks(st);
            SyncStudy(state);
        }

        static void FinalizeGradedProject(GameState state, StudyTask proj)
        {
            var st = state.study;
            st.tasks.Remove(proj);
            string subjId = GameCatalog.Subjects[Clamp(proj.subject, 0, GameCatalog.Subjects.Length - 1)];
            var teacher = TeacherOf(state, subjId);
            var rel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;

            if (proj.rushCount >= 2)
            {
                AddProjScoreX10(st, proj.subject, 20);
                if (rel != null) rel.respect = Clamp(rel.respect - 2, 0, 100);
                TurnEngine.AddFeed(state, "BookWarn", "game.feed.task.proj_rush_backfire", "k:game.subject." + subjId, "n:2");
                SyncStudy(state);
                return;
            }

            // ปรับสเกลคะแนนสำหรับโครงงาน 2 ขั้น vs 3 ขั้นให้ยุติธรรมเต็ม 10 เท่ากัน
            int scaledQ = proj.maxSteps == 2 ? (int)Math.Round(proj.quality * 1.5) : proj.quality;
            int gain = ProjectScoreFromQuality(scaledQ);
            AddProjScoreX10(st, proj.subject, gain * 10);
            AddSubjectScore(state, proj.subject, 3);
            st.aptWorkCorrect[proj.subject]++;

            if (gain >= 10) AddPortfolioEntry(state, "proj10:" + CurrentGrade(state) + ":" + subjId);
            LabSystem.OnProjectGraded(state, proj.subject, gain);

            if (rel != null)
            {
                int respGain = gain >= 9 ? 3 : gain >= 7 ? 2 : 1;
                int trustGain = gain >= 9 ? 2 : gain >= 7 ? 1 : 0;
                rel.respect = Clamp(rel.respect + respGain, 0, 100);
                rel.trust = Clamp(rel.trust + trustGain, 0, 100);
            }
            if (gain >= 7)
            {
                TurnEngine.AddHappiness(state.player, gain >= 9 ? 2 : 1);
                RefreshStudyEnergy(state);
            }

            CheckClearTeacherDoubt(state, proj.subject);
            CheckAptitudeProgress(state, proj.subject);
            TurnEngine.AddFeed(state, "Star", "game.feed.task.proj_graded", "k:game.subject." + subjId, "n:" + gain);
            SyncStudy(state);
        }

        public static int ProjectScoreFromQuality(int quality) =>
            quality >= 11 ? 10 : quality >= 9 ? 8 : quality >= 7 ? 7 : quality >= 5 ? 5 : 4;

        static void NextDueAfterTurns(GameClock clock, int turnsAhead, out int dueWeek, out int dueDay)
        {
            int totalTurns = (clock?.Turn ?? 0) + Math.Max(1, turnsAhead);
            dueWeek = totalTurns / 3 + 1;
            dueDay = totalTurns % 3;
        }

        static void SortTasks(StudyState st)
        {
            st.tasks.Sort((a, b) =>
            {
                if (a.isRemedial != b.isRemedial) return a.isRemedial ? -1 : 1;
                if (a.waitingGrade != b.waitingGrade) return a.waitingGrade ? 1 : -1;
                if (a.overdue != b.overdue) return a.overdue ? -1 : 1;
                int cmp = GameClock.DateOf(a.dueWeek, a.dueDay).CompareTo(GameClock.DateOf(b.dueWeek, b.dueDay));
                return cmp != 0 ? cmp : a.id.CompareTo(b.id);
            });
        }

        // ---------- มินิเกมการบ้านครบ 8 วิชา: ใช่/ไม่ใช่ · 4 ตัวเลือก · สถานการณ์ตัดสินใจ ----------

        public static CurriculumQuestionBank.ActiveChallenge DrawHomeworkChallenge(GameState state, StudyTask task, QuestionBank fallbackBank = null)
        {
            var st = Ensure(state);
            int subjIdx = Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1);
            string subjId = GameCatalog.Subjects[subjIdx];
            int grade = CurrentGrade(state);
            int termInYr = CurrentTermInYear(state);
            int wInTerm = WeekInTerm(state);
            var unit = CurriculumCatalog.FindById(task.unitId) ?? CurrentUnitOf(state, subjIdx);
            string unitTitle = !string.IsNullOrEmpty(task.unitTitle) ? task.unitTitle : (unit?.LocalizedTitle ?? SubjectName(subjId));

            var rng = new Random(unchecked(state.seed * 977 + task.id * 131071 + task.assignedTurn * 17));
            int mastery = st.understanding[subjIdx];
            bool tutored = HasTutorBuff(state, subjIdx);
            bool preStudied = unit != null && IsUnitPreStudied(state, unit.Id);
            bool tier2 = st.aptitude[subjIdx] >= 2;
            bool guided = unit != null && HasClassGuide(state, unit.Id);
            int elimTarget = tutored ? 2 : (mastery >= 78 || preStudied || tier2 || guided) ? 1 : 0;
            bool showTfHint = tutored || mastery >= 75 || preStudied || guided;

            var cBank = CurriculumQuestionBank.ForGrade(grade);
            string kindFilter = task.hwFormat == "tf" ? CurriculumQuestionBank.KindTrueFalse
                : task.hwFormat == "decision" ? CurriculumQuestionBank.KindDecision
                : CurriculumQuestionBank.KindMcq;

            var pool = cBank.PoolFor(subjId, termInYr, Math.Max(1, wInTerm - 2), Math.Min(20, wInTerm + 2), kindFilter, unit?.Id);
            if (pool.Count > 0)
            {
                var entry = PickPreferNoted(state, grade, pool, rng);
                bool noted = IsNotedEntry(state, grade, entry);
                var built = cBank.BuildChallenge(entry, task.id, subjIdx, unitTitle,
                    noted ? Math.Max(1, elimTarget) : elimTarget, showTfHint || noted, false, preStudied, rng);
                if (built != null) built.FromClassGuide = guided || noted || HasClassGuide(state, entry.UnitId);
                return built;
            }

            // Fallback ใช้ placement bank เดิมหากไฟล์หลักสูตรไม่พร้อม
            var leg = DrawHomeworkQuiz(state, task, fallbackBank);
            if (leg.Item == null) return null;
            return new CurriculumQuestionBank.ActiveChallenge
            {
                Kind = CurriculumQuestionBank.KindMcq,
                TaskId = task.id,
                SubjectIndex = subjIdx,
                SubjectId = subjId,
                UnitId = unit?.Id ?? "",
                UnitTitle = unitTitle,
                Prompt = leg.Item.Text,
                Choices = leg.Item.Choices,
                AnswerIndex = leg.Item.Answer,
                Eliminated = leg.Eliminated,
                EliminatedCount = leg.EliminatedCount,
                FromPreStudy = preStudied,
            };
        }

        /// <summary>เมธอดเดิมสำหรับความเข้ากันได้กับโค้ด/เทสต์เดิม</summary>
        public static HomeworkQuizChallenge DrawHomeworkQuiz(GameState state, StudyTask task, QuestionBank bank)
        {
            var st = Ensure(state);
            int subjIdx = Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1);
            string subjId = GameCatalog.Subjects[subjIdx];
            if (bank == null || !bank.Subjects.TryGetValue(subjId, out var sets) || sets.Count == 0)
                return default;

            var rng = new Random(unchecked(state.seed * 977 + task.id * 131071 + task.assignedTurn * 17));
            var set = sets[rng.Next(sets.Count)];
            var q = set.Questions[rng.Next(set.Questions.Count)];
            var order = Enumerable.Range(0, q.Choices.Length).OrderBy(_ => rng.Next()).ToArray();
            var item = new QuestionBank.Item
            {
                Subject = subjId,
                Set = set.Number,
                Text = q.Text,
                Choices = order.Select(i => q.Choices[i]).ToArray(),
                Answer = Array.IndexOf(order, 0),
            };

            int mastery = st.understanding[subjIdx];
            bool tutored = HasTutorBuff(state, subjIdx);
            int elimTarget = tutored ? 2 : (mastery >= 78 || st.aptitude[subjIdx] >= 2) ? 1 : 0;
            var eliminated = new bool[item.Choices.Length];
            var wrongIndices = Enumerable.Range(0, item.Choices.Length)
                .Where(i => i != item.Answer)
                .OrderBy(_ => rng.Next())
                .Take(elimTarget)
                .ToArray();
            foreach (int wi in wrongIndices) eliminated[wi] = true;

            return new HomeworkQuizChallenge(task.id, subjIdx, subjId, item, eliminated, wrongIndices.Length);
        }

        public static TaskResult SubmitQuizHomework(GameState state, int taskId, int pickedChoice, int correctChoice, bool useMainEnergy)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindHomework);
            if (task == null) return new TaskResult(false, "");

            int sCost = EffectiveTaskStudyCost(state, task);
            int mCost = EffectiveTaskMainCost(state, task);
            if (!TrySpendTaskEnergy(state, sCost, mCost, useMainEnergy, out var err))
                return err;

            state.player.studyActTurn = state.clock.Turn + 1;
            st.tasks.Remove(task);
            string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
            bool right = pickedChoice == correctChoice;

            var teacher = TeacherOf(state, subjId);
            var rel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;
            if (right)
            {
                AddHwScoreX10(st, task.subject, GameCatalog.HomeworkFullPointsX10); // +6.0 คะแนน (5 ชิ้น = 30 เป๊ะ!)
                st.aptWorkCorrect[task.subject]++;
                AddSubjectScore(state, task.subject, 3);
                if (rel != null) rel.respect = Clamp(rel.respect + 1, 0, 100);
                CheckClearTeacherDoubt(state, task.subject);
                CheckAptitudeProgress(state, task.subject);
                TurnEngine.AddFeed(state, "Check", "game.feed.task.hw_quiz_right", "k:game.subject." + subjId, "n:6");
                return new TaskResult(true, "game.study.quiz.res_right", subjId, 6);
            }

            // ตอบผิด: ได้คะแนนส่งงาน +2.0 และเปิดงานซ่อมกู้เพิ่ม +2.0 (ไม่ล่มแต่ต้องรับผิดชอบ)
            AddHwScoreX10(st, task.subject, GameCatalog.HomeworkWrongPointsX10);
            AddSubjectScore(state, task.subject, -2);
            if (st.understanding[task.subject] < 55 && NormalRowCount(st) < MaxTotalTaskRows &&
                !st.tasks.Any(x => x.subject == task.subject && x.kind == KindRedo && !x.isRemedial))
            {
                NextDueAfterTurns(state.clock, 2, out int dueW, out int dueD);
                st.tasks.Add(new StudyTask
                {
                    id = st.nextTaskId++,
                    kind = KindRedo,
                    subject = task.subject,
                    step = 0,
                    maxSteps = 1,
                    assignedTurn = state.clock.Turn,
                    dueWeek = dueW,
                    dueDay = dueD,
                    rewardScore = 2,
                    costStudy = GameCatalog.RedoStudyCost,
                    costMain = GameCatalog.RedoMainCost,
                });
                SortTasks(st);
            }

            TurnEngine.AddFeed(state, "Info", "game.feed.task.hw_quiz_wrong", "k:game.subject." + subjId, "n:2");
            return new TaskResult(true, "game.study.quiz.res_wrong", subjId, 2);
        }

        /// <summary>ส่งการบ้านแบบที่ 2: ตัวเลือกตัดสินใจเชิงสถานการณ์ (ได้คะแนน 3–6 แต้ม + ผลพิเศษด้านสังคม/ทักษะ/ครู/ประหยัดแรง)</summary>
        public static TaskResult SubmitHomeworkDecision(GameState state, int taskId, int scorePts, string effectCode, bool useMainEnergy)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindHomework);
            if (task == null) return new TaskResult(false, "");

            int sCost = EffectiveTaskStudyCost(state, task);
            int mCost = EffectiveTaskMainCost(state, task);
            if (effectCode == "energy_save")
            {
                sCost = Math.Max(1, sCost - 1);
                mCost = Math.Max(2, mCost - 3);
            }
            if (!TrySpendTaskEnergy(state, sCost, mCost, useMainEnergy, out var err))
                return err;

            state.player.studyActTurn = state.clock.Turn + 1;
            st.tasks.Remove(task);
            string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
            int pts = Clamp(scorePts, 3, 6);
            AddHwScoreX10(st, task.subject, pts * 10);
            if (pts >= 5) st.aptWorkCorrect[task.subject]++;
            AddSubjectScore(state, task.subject, pts >= 5 ? 3 : 1);

            var teacher = TeacherOf(state, subjId);
            var rel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;
            if (rel != null) rel.respect = Clamp(rel.respect + (effectCode == "teacher+2" ? 2 : 1), 0, 100);

            if (effectCode == "rep_class+2" && state.Me != null && state.player.reputation != null)
            {
                int g = state.Me.group;
                if (g >= 0 && g < CreationCatalog.Groups.Length && g < state.player.reputation.Length)
                    state.player.reputation[g] = Clamp(state.player.reputation[g] + 2, 0, 100);
                TurnEngine.AddHappiness(state.player, 2);
            }
            else if (effectCode == "mastery+2") AddSubjectScore(state, task.subject, 2);
            else if (effectCode == "health+2") state.player.health = Clamp(state.player.health + 2, 0, 100);
            else if (effectCode == "skill_speech+1") AddPlayerSkill(state, "speech", 1);
            else if (effectCode == "skill_leadership+1") AddPlayerSkill(state, "leadership", 1);
            else if (effectCode == "skill_sports+1") AddPlayerSkill(state, "sports", 1);
            else if (effectCode == "skill_arts+1") AddPlayerSkill(state, "arts", 1);

            CheckClearTeacherDoubt(state, task.subject);
            CheckAptitudeProgress(state, task.subject);
            TurnEngine.AddFeed(state, "Check", "game.feed.task.done_homework", "k:game.subject." + subjId, "n:" + pts);
            return new TaskResult(true, "game.study.task.done", subjId, pts);
        }

        // ---------- โครงงาน / ชิ้นงาน (พร้อมระบบเลือกเพื่อนร่วมกลุ่มเมื่อเป็นงานกลุ่ม!) ----------

        public readonly struct ProjectInviteResult
        {
            public readonly bool Accepted;
            public readonly bool FreeRiderHint;
            public readonly string Message;
            public ProjectInviteResult(bool accepted, bool freeRiderHint, string message)
            {
                Accepted = accepted; FreeRiderHint = freeRiderHint; Message = message;
            }
        }

        public static void AssignProjectTeam(GameState state, int taskId, int[] friendIds)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindProject);
            if (task == null) return;
            task.teamIds = friendIds != null ? friendIds.Distinct().Take(2).ToArray() : new int[0];
        }

        /// <summary>ชวนเพื่อนเข้ากลุ่มโครงงานจริง: เพื่อนประเมินจากความสนิท ความเชื่อใจ ความนับถือ ความนิยม และนิสัย</summary>
        public static ProjectInviteResult TryInviteProjectMate(GameState state, int taskId, int friendId)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindProject);
            if (task == null || state?.world?.students == null || friendId < 0 || friendId >= state.world.students.Count)
                return new ProjectInviteResult(false, false, "");

            var current = new List<int>(task.teamIds ?? new int[0]);
            var refused = new List<int>(task.refusedTeamIds ?? new int[0]);
            var mate = state.world.students[friendId];
            if (mate == null) return new ProjectInviteResult(false, false, "");
            string nick = GameText.Nick(mate);

            if (SocialSystem.IsGraduatedOrInactive(mate) || mate.room != state.world.playerRoom)
                return new ProjectInviteResult(false, false, Loc.Format("game.study.proj.refuse_wrong_room", nick));

            if (current.Contains(friendId))
            {
                current.Remove(friendId);
                task.teamIds = current.ToArray();
                return new ProjectInviteResult(true, false, Loc.Format("game.study.proj.removed_mate", nick));
            }
            if (current.Count >= 2)
                return new ProjectInviteResult(false, false, Loc.Get("game.study.proj.team_full"));
            if (refused.Contains(friendId))
                return new ProjectInviteResult(false, false, Loc.Format("game.study.proj.already_refused", nick));

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
            SocialSystem.EnsureNpcMind(state, mate, rel);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, mate));
            bool lazyMate = traits.Contains("lazy") || traits.Contains("procrastinator") || traits.Contains("careless");
            bool strictMate = traits.Contains("diligent") || traits.Contains("perfectionist") || traits.Contains("serious");
            int pop = TurnEngine.Popularity(state);

            int score = rel.close + (rel.trust / 2) + (rel.respect / 2) + (pop >= 65 ? 14 : pop < 35 ? -14 : 0);
            if (mate.cliqueId > 0 && CliqueSystem.IsPlayerInClique(state, mate.cliqueId)) score += 18;
            else if (CliqueSystem.IsPlayerInRivalCliqueOf(state, mate)) score -= 22;
            if (lazyMate) score += 28; // คนขี้เกียจตอบรับง่ายเพราะหวังเกาะกลุ่ม
            if (strictMate && state.player.study < 48 && rel.close < 55) score -= 28;
            if (rel.situationId == "hurt_by_player" || rel.npcPain >= 65 || rel.hadBrokenTrust) score -= 55;
            if (!rel.known) score -= 45;

            bool accept = score >= 52;
            if (!accept)
            {
                refused.Add(friendId);
                task.refusedTeamIds = refused.ToArray();
                string reasonKey = (rel.situationId == "hurt_by_player" || rel.hadBrokenTrust)
                    ? "game.study.proj.refuse_hurt"
                    : strictMate && state.player.study < 48
                    ? "game.study.proj.refuse_study"
                    : "game.study.proj.refuse_not_close";
                return new ProjectInviteResult(false, false, Loc.Format(reasonKey, nick));
            }

            current.Add(friendId);
            task.teamIds = current.ToArray();
            task.randomAssignedTeam = false;
            return new ProjectInviteResult(true, lazyMate, Loc.Format(lazyMate ? "game.study.proj.accept_lazy" : "game.study.proj.accept_ok", nick));
        }

        /// <summary>ให้ครูจับสุ่มเพื่อนร่วมกลุ่มให้ 2 คนเมื่อหาเพื่อนเข้ากลุ่มเองไม่ได้</summary>
        public static int[] AutoAssignRandomGroupTeam(GameState state, int taskId)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindProject);
            if (task == null || state?.world?.students == null) return new int[0];

            var pool = state.world.students
                .Where(s => s != null && s.room == state.world.playerRoom && s.id != state.player.studentId)
                .ToList();
            var rng = new Random(unchecked(state.seed * 733 + task.id * 97 + state.clock.Turn * 19));
            var picked = pool.OrderBy(_ => rng.Next()).Take(2).Select(s => s.id).ToArray();
            task.teamIds = picked;
            task.randomAssignedTeam = true;
            return picked;
        }

        public const string StageFrame = "frame", StageBuild = "build", StagePresent = "present";

        /// <summary>5 ประเภทโครงงานตามธรรมชาติวิชา</summary>
        public static string ProjectCategory(int subjectIndex)
        {
            string id = subjectIndex >= 0 && subjectIndex < GameCatalog.Subjects.Length ? GameCatalog.Subjects[subjectIndex] : "";
            switch (id)
            {
                case "math":
                case "science": return "lab";
                case "thai":
                case "english": return "lang";
                case "social": return "social";
                case "health": return "pe";
                default: return "studio";   // arts · career
            }
        }

        /// <summary>ขั้นของโครงงาน: 3 ขั้น = วางกรอบ → ลงมือทำ → นำเสนอ · 2 ขั้น (วิชารอง) = ลงมือทำ → นำเสนอ</summary>
        public static string ProjectStage(StudyTask task, int stepIndex)
        {
            if (task != null && task.maxSteps <= 2)
                return stepIndex <= 0 ? StageBuild : StagePresent;
            return stepIndex <= 0 ? StageFrame : stepIndex == 1 ? StageBuild : StagePresent;
        }

        static string CategorySkill(string category) =>
            category == "lab" ? "cunning" : category == "studio" ? "arts" : category == "pe" ? "sports" : "speech";

        public static ProjectScenarioInfo GetProjectScenario(GameState state, StudyTask task)
        {
            Ensure(state);
            int subjIdx = Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1);
            string subjId = GameCatalog.Subjects[subjIdx];
            int stepIndex = Clamp(task.step, 0, Math.Max(0, task.maxSteps - 1));
            string cat = ProjectCategory(subjIdx);
            string stage = ProjectStage(task, stepIndex);
            int scenarioId = stage == StageFrame ? 0 : stage == StageBuild ? 1 : 2;
            int aptDisc = state.study.aptitude[subjIdx] >= 1 ? 1 : 0;

            int thS = Math.Max(1, task.costStudy - aptDisc), thM = Math.Max(3, task.costMain - aptDisc * 2);
            int reS = 0, reM = Math.Max(4, 8 - aptDisc * 2), reMoney = 0;
            int ruS = 1, ruM = 4;
            bool thMainOnly = false, reMainOnly = true;

            if (stage == StageBuild)
            {
                reS = Math.Max(1, GameCatalog.ProjectResourceStudyCost - aptDisc);
                reM = Math.Max(3, 7 - aptDisc * 2);
                reMoney = GameCatalog.ProjectResourceMoneyCost;
                reMainOnly = false;
                ruS = Math.Max(1, GameCatalog.ProjectRushStudyCost - aptDisc);
                ruM = Math.Max(3, 6 - aptDisc * 2);
                if (cat == "pe") { thMainOnly = true; thM = Math.Max(4, 9 - aptDisc * 2); }
            }
            else if (stage == StagePresent)
            {
                ruS = Math.Max(1, 2 - aptDisc);
                ruM = 5;
            }

            // มีวัสดุโครงงานในกระเป๋า ขั้นลงมือทำใช้พลังงานการเรียนน้อยลง 1
            if (HasProjectMaterials(state, stage))
            {
                thS = Math.Max(1, thS - 1);
                reS = Math.Max(1, reS - 1);
                ruS = Math.Max(1, ruS - 1);
            }

            return new ProjectScenarioInfo(
                task.id, subjIdx, subjId, stepIndex + 1, task.maxSteps, scenarioId, cat, stage,
                thS, thM, reS, reM, reMoney, ruS, ruM, thMainOnly, reMainOnly);
        }

        /// <summary>ขั้นนี้ใช้วัสดุโครงงานจากสหกรณ์ได้ และผู้เล่นมีอยู่ในกระเป๋า</summary>
        public static bool HasProjectMaterials(GameState state, string stage)
            => stage == StageBuild && CoopSystem.Count(state, "materials") > 0;

        public static TaskResult SubmitProjectStep(GameState state, int taskId, string approachId, bool useMainEnergy, string labGear = null)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindProject);
            if (task == null || task.waitingGrade) return new TaskResult(false, "");

            if (task.lastStepTurn == state.clock.Turn)
                return new TaskResult(false, "game.study.proj.wait_next_turn", GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)]);

            // ทำที่ศูนย์แล็บ = แบบตั้งใจทำเต็มที่ บวกพลังงานเดินไปทำ และได้คุณภาพเพิ่มตามสภาพเครื่องมือที่เลือก
            LabGearDef gear = null;
            int labEnergy = 0;
            if (approachId == ApproachLab)
            {
                gear = LabCatalog.Gear(labGear);
                string why = LabSystem.GearBlocker(state, task, gear);
                if (why != null) return new TaskResult(false, why);
                approachId = ApproachThorough;
                labEnergy = LabSystem.ProjectEnergy(state);
            }

            var info = GetProjectScenario(state, task);
            int studyCost = info.ThoroughStudyCost;
            int mainCost = info.ThoroughMainCost;
            int moneyCost = 0;
            if (approachId == ApproachThorough && info.ThoroughMainOnly) useMainEnergy = true;

            if (approachId == ApproachResource)
            {
                studyCost = info.ResourceStudyCost;
                mainCost = info.ResourceMainCost;
                moneyCost = info.ResourceMoneyCost;
                if (info.ResourceMainOnly) useMainEnergy = true;
                if (moneyCost > 0 && state.player.money < moneyCost)
                    return new TaskResult(false, "game.study.proj.no_money", info.SubjectId, moneyCost);
            }
            else if (approachId == ApproachRush)
            {
                studyCost = info.RushStudyCost;
                mainCost = info.RushMainCost;
            }

            // เพื่อนร่วมกลุ่มส่งผลจริงต่อภาระงาน, Fatigue, ความสุข และคุณภาพงาน (ทำคนเดียวหรือเจอคนอู้งานเหนื่อยจริง!)
            int teamBonus = 0;
            int teamFatigueDelta = 0;
            int teamHapDelta = 0;
            bool soloCarry = task.isGroupWork && (task.teamIds == null || task.teamIds.Length == 0);
            if (soloCarry)
            {
                mainCost += GameCatalog.GroupSoloExtraMainCost;
                teamFatigueDelta += GameCatalog.GroupSoloExtraFatigue;
                teamHapDelta -= 4;
                teamBonus -= 2;
            }
            else if (task.isGroupWork && task.teamIds != null && task.teamIds.Length > 0 && state.world?.students != null)
            {
                var teamRng = new Random(unchecked(state.seed * 521 + task.id * 41 + task.step * 17 + state.clock.Turn));
                bool hasActivistCoord = task.teamIds.Any(fid => fid >= 0 && fid < state.world.students.Count
                    && CliqueSystem.GroupNameOf(state.world.students[fid]) == "activist");

                foreach (int fid in task.teamIds)
                {
                    if (fid < 0 || fid >= state.world.students.Count) continue;
                    var mate = state.world.students[fid];
                    var traits = PeopleSystem.EffectiveTraitsOf(state, mate);
                    var frel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    bool lazyMate = traits.Contains("lazy") || traits.Contains("procrastinator") || traits.Contains("careless");
                    bool strongMate = NpcHasAptitude(state, mate, info.SubjectIndex) || traits.Contains("diligent") || traits.Contains("team_player");
                    bool closeBond = frel != null && frel.close >= 55 && frel.trust >= 50;
                    string mateGroup = CliqueSystem.GroupNameOf(mate);

                    if (lazyMate && !hasActivistCoord && teamRng.Next(100) < 48)
                    {
                        teamBonus -= 1;
                        teamFatigueDelta += 6;
                        teamHapDelta -= 2;
                        TurnEngine.AddFeed(state, "FaceWarn", "game.study.proj.freerider_feed", "s:" + mate.id, "k:game.subject." + info.SubjectId);
                    }
                    else if (strongMate || closeBond)
                    {
                        teamBonus += (strongMate && closeBond) ? 2 : 1;
                        if (closeBond) { teamFatigueDelta -= 3; teamHapDelta += 2; }
                    }

                    // บทบาทเฉพาะ 6 กลุ่มในงานกลุ่ม (Group-Specific Project Synergy)
                    if (mateGroup == "nerd" && (info.Stage == StageFrame || info.Stage == StageBuild)) teamBonus += 2;
                    else if (mateGroup == "artist" && (info.Stage == StagePresent || info.Category == "studio")) teamBonus += 2;
                    else if (mateGroup == "activist") { teamBonus += 1; teamFatigueDelta -= 2; }
                    else if (mateGroup == "jock" && info.Stage == StageBuild) { teamFatigueDelta -= 4; mainCost = Math.Max(1, mainCost - 1); }
                    else if (mateGroup == "troll" && info.Stage == StagePresent) teamBonus += closeBond ? 3 : -1;
                    else if (mateGroup == "ordinary") { teamBonus += 1; teamHapDelta += 2; }

                    if (mate.cliqueId > 0 && CliqueSystem.IsPlayerInClique(state, mate.cliqueId))
                        CliqueSystem.TouchPlayerCliqueInteraction(state, mate, 6);

                    if (frel != null)
                    {
                        frel.known = true;
                        SocialSystem.AddClose(frel, (lazyMate ? 0 : 2));
                        frel.trust = Clamp(frel.trust + (lazyMate ? -1 : 1), 0, 100);
                        frel.lastTalkTurn = state.clock.Turn;
                        SocialSystem.SyncRelationExtremesAndStatuses(state, mate, frel);
                    }
                }
                if (teamBonus > 0) studyCost = Math.Max(1, studyCost - 1);
            }

            // บัฟแก๊งเด็กเนิร์ด (Primary/Secondary): ประหยัดแต้มพลังงานเรียนในโครงงาน
            var cPerks = CliqueSystem.ComputePlayerPerks(state);
            if (cPerks.StudyEfficiencyBonus >= 0.10 && studyCost > 1) studyCost--;

            if (gear != null && state.player.energy < labEnergy + (useMainEnergy ? mainCost : 0))
                return new TaskResult(false, "game.people.act.no_energy", "", labEnergy + (useMainEnergy ? mainCost : 0));
            if (!TrySpendTaskEnergy(state, studyCost, mainCost, useMainEnergy, out var err))
                return err;
            if (!useMainEnergy && HasProjectMaterials(state, info.Stage)) CoopSystem.Take(state, "materials");
            int gearBonus = 0;
            if (gear != null)
            {
                gearBonus = LabSystem.GearBonus(LabSystem.GearCondition(state, gear));
                if (LabSystem.Jams(state, task, gear)) labEnergy += LabCatalog.JamEnergy;
                state.player.energy = Math.Max(0, state.player.energy - labEnergy);
            }

            if (moneyCost > 0) state.player.money -= moneyCost;
            if (teamFatigueDelta != 0) state.player.fatigue = Clamp(state.player.fatigue + teamFatigueDelta, 0, 100);
            if (teamHapDelta != 0) TurnEngine.AddHappiness(state.player, teamHapDelta);
            if (soloCarry) TurnEngine.AddFeed(state, "FaceWarn", "game.study.proj.solo_carry_feed", "k:game.subject." + info.SubjectId);
            state.player.studyActTurn = state.clock.Turn + 1;
            task.lastStepTurn = state.clock.Turn;

            int mastery = st.understanding[info.SubjectIndex];
            bool apt = st.aptitude[info.SubjectIndex] > 0;
            int masteryQ = mastery >= 70 ? 4 : mastery >= 50 ? 3 : 2;
            int qualityGain;
            bool studiedProperly = false;
            var p = state.player;

            if (info.Stage == StageFrame)
            {
                if (approachId == ApproachThorough)
                {
                    qualityGain = masteryQ;          // ค้นคว้าอ้างอิงเชิงลึก วางฐานคุณภาพสูง
                    studiedProperly = true;
                }
                else if (approachId == ApproachResource)
                {
                    // ตีความมุมมองแปลกใหม่: ฝึกทักษะตามสายวิชา และลุ้นโบนัสความคิดสร้างสรรค์
                    string skill = CategorySkill(info.Category);
                    AddPlayerSkill(state, skill, 1);
                    int sIdx = Array.IndexOf(GameCatalog.Skills, skill);
                    int skillVal = p.skills != null && sIdx >= 0 && sIdx < p.skills.Length ? p.skills[sIdx] : 10;
                    var rng = new Random(unchecked(state.seed * 389 + task.id * 7349 + state.clock.Turn * 13));
                    qualityGain = 2 + (rng.Next(100) < 35 + skillVal / 2 ? 2 : 0);
                }
                else
                    qualityGain = 2;                 // ยึดแม่แบบรุ่นพี่: คุณภาพพื้นฐานปลอดภัย (ไม่นับเป็นงานเผา)
            }
            else if (info.Stage == StageBuild)
            {
                if (approachId == ApproachThorough)
                {
                    qualityGain = masteryQ;
                    studiedProperly = true;
                    if (info.Category == "pe")
                    {
                        p.health = Clamp(p.health + 2, 0, 100);
                        AddPlayerSkill(state, "sports", 1);
                    }
                    else if (info.Category == "studio") AddPlayerSkill(state, "arts", 1);
                }
                else if (approachId == ApproachResource)
                    qualityGain = 3;                 // ซื้อชุดคิทหรือวัสดุสำเร็จรูปคุณภาพสูง
                else
                {
                    task.rushCount++;                // ข้อมูลทุติยภูมิ วัสดุเหลือใช้ หรือแบบประเมินพื้นฐาน
                    qualityGain = apt ? 2 : 1;
                    if (info.Category == "studio" && p.skills != null && p.skills.Length > 3 && p.skills[3] >= 30) qualityGain++;
                }
            }
            else
            {
                var teacher = TeacherOf(state, info.SubjectId);
                if (approachId == ApproachThorough)
                {
                    // ซ้อมพรีเซนต์และเตรียมคำตอบรับมือครู
                    qualityGain = mastery >= 50 ? 4 : 3;
                    studiedProperly = true;
                    AddPlayerSkill(state, "speech", 1);
                    var trel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;
                    if (trel != null) trel.respect = Clamp(trel.respect + 2, 0, 100);
                }
                else if (approachId == ApproachResource)
                {
                    // ทำสื่อโชว์เด่นดึงดูดเพื่อนทั้งห้อง
                    qualityGain = 3;
                    TurnEngine.AddHappiness(p, 2);
                    int g = state.Me != null ? state.Me.group : -1;
                    if (p.reputation != null && g >= 0 && g < CreationCatalog.Groups.Length && g < p.reputation.Length)
                        p.reputation[g] = Clamp(p.reputation[g] + 2, 0, 100);
                }
                else
                {
                    task.rushCount++;                // รวบรวมส่งเล่มตามเกณฑ์ขั้นต่ำ
                    qualityGain = 1;
                }
            }

            if (info.Stage == StageFrame) qualityGain += LibrarySystem.ResearchBonus(state);
            qualityGain = Math.Max(1, qualityGain + Clamp(teamBonus, -2, 2)) + gearBonus;
            task.quality += qualityGain;
            task.step++;
            if (studiedProperly) AddSubjectScore(state, info.SubjectIndex, 2);

            if (task.step < task.maxSteps)
                return new TaskResult(true, "game.study.proj.step_saved", info.SubjectId, task.step, task.maxSteps);

            int speech = p.skills != null && p.skills.Length > 0 ? p.skills[0] : 10;
            if (mastery < 45 && speech < 35)
                task.quality = Math.Max(2, task.quality - 2);

            if (task.overdue)
            {
                st.tasks.Remove(task);
                if (st.missedWorks[info.SubjectIndex] > 0) st.missedWorks[info.SubjectIndex]--;
                int scaledQ = task.maxSteps == 2 ? (int)Math.Round(task.quality * 1.5) : task.quality;
                int lateGain = task.rushCount >= 2 ? 2 : Math.Max(2, (ProjectScoreFromQuality(scaledQ) + 1) / 2);
                AddProjScoreX10(st, info.SubjectIndex, lateGain * 10);
                SyncStudy(state);
                TurnEngine.AddFeed(state, "Check", "game.feed.task.proj_late_done", "k:game.subject." + info.SubjectId, "n:" + lateGain);
                return new TaskResult(true, "game.study.proj.late_done", info.SubjectId, lateGain);
            }

            task.waitingGrade = true;
            SortTasks(st);
            return new TaskResult(true, "game.study.proj.ready_deadline", info.SubjectId, task.dueWeek, task.dueDay);
        }

        static bool TrySpendTaskEnergy(GameState state, int studyCost, int mainCost, bool useMainEnergy, out TaskResult error, int extraFatigue = 4)
        {
            error = default;
            var st = state.study;
            var p = state.player;
            if (!useMainEnergy)
            {
                if (st.studyEnergy < studyCost)
                {
                    error = new TaskResult(false, "game.study.task.no_study_energy", "", studyCost);
                    return false;
                }
                st.studyEnergySpent += studyCost;
                RefreshStudyEnergy(state);
                return true;
            }

            if (p.energy < mainCost)
            {
                error = new TaskResult(false, "game.people.act.no_energy", "", mainCost);
                return false;
            }
            p.energy -= mainCost;
            p.fatigue = Clamp(p.fatigue + extraFatigue, 0, 100);
            RefreshStudyEnergy(state);
            return true;
        }

        public static TaskResult TryDoTask(GameState state, int taskId, bool useMainEnergy)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId);
            if (task == null || task.waitingGrade) return new TaskResult(false, "");

            if (task.kind == KindProject)
                return SubmitProjectStep(state, taskId, ApproachThorough, useMainEnergy);
            if (task.kind == KindRedo && task.isRemedial)
                return DoRemedialTask(state, task, useMainEnergy);

            int sCost = EffectiveTaskStudyCost(state, task);
            int mCost = EffectiveTaskMainCost(state, task);
            if (!TrySpendTaskEnergy(state, sCost, mCost, useMainEnergy, out var err))
                return err;

            state.player.studyActTurn = state.clock.Turn + 1;
            st.tasks.Remove(task);
            string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];

            if (task.kind == KindRedo)
            {
                // งานซ่อมการบ้านเทอมปัจจุบัน (สนิทครูระดับ 3+ หรือครูใจดี กู้คืนได้มากขึ้น!)
                var tTeacher = TeacherOf(state, subjId);
                var tRel = tTeacher != null ? PeopleSystem.FindTeacherRelation(state, tTeacher.id) : null;
                int redoPtsX10 = (TeacherBondLevel(tRel) >= 3 || tTeacher?.temper == "kind") ? 30 : GameCatalog.HomeworkRedoPointsX10;
                AddHwScoreX10(st, task.subject, redoPtsX10);
                AddSubjectScore(state, task.subject, 1);
                if (st.missedWorks[task.subject] > 0) st.missedWorks[task.subject]--;
                int shown = redoPtsX10 / 10;
                TurnEngine.AddFeed(state, "Check", "game.feed.task.done_redo", "k:game.subject." + subjId, "n:" + shown);
                return new TaskResult(true, "game.study.task.done", subjId, shown);
            }

            AddHwScoreX10(st, task.subject, GameCatalog.HomeworkFullPointsX10);
            st.aptWorkCorrect[task.subject]++;
            AddSubjectScore(state, task.subject, 3);
            var teacher = TeacherOf(state, subjId);
            var rel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;
            if (rel != null) rel.respect = Clamp(rel.respect + 1, 0, 100);
            CheckClearTeacherDoubt(state, task.subject);
            CheckAptitudeProgress(state, task.subject);
            TurnEngine.AddFeed(state, "Check", "game.feed.task.done_homework", "k:game.subject." + subjId, "n:6");
            return new TaskResult(true, "game.study.task.done", subjId, 6);
        }

        // ---------- งานแก้ 0 / ร / มส / มผ: คิวหมุนเวียนจนครบทุกวิชาที่ติด ----------

        public const string RemZero = "zero", RemIncomplete = "incomplete", RemMs = "ms", RemActivity = "activity";

        public sealed class RemedialItem
        {
            public int Term;
            public int Grade;
            public int Subject;          // -1 สำหรับ มผ
            public string Kind;
        }

        public static string RemedialKindOfGrade(string grade) =>
            grade == "0" ? RemZero : grade == "I" ? RemIncomplete : grade == "MS" ? RemMs : "";

        static void EnsureReportFlags(TermReport r)
        {
            if (r.grades == null) r.grades = new string[0];
            if (r.remedialFixed == null || r.remedialFixed.Length != r.grades.Length)
            {
                var old = r.remedialFixed ?? new bool[0];
                r.remedialFixed = Enumerable.Range(0, r.grades.Length).Select(i => i < old.Length && old[i]).ToArray();
            }
        }

        /// <summary>ผลการเรียนที่ยังติดค้างทั้งหมดในสมุดพกสะสม (กรองตามช่วงชั้นได้ เช่น ม.1–ม.3)</summary>
        public static List<RemedialItem> OutstandingRemedials(GameState state, int fromGrade = 1, int toGrade = GameCatalog.Grades)
        {
            var list = new List<RemedialItem>();
            var st = state?.study;
            if (st?.reports == null) return list;
            foreach (var r in st.reports.OrderBy(x => x.term))
            {
                if (r == null || r.grade < fromGrade || r.grade > toGrade) continue;
                EnsureReportFlags(r);
                for (int i = 0; i < r.grades.Length && i < GameCatalog.Subjects.Length; i++)
                {
                    string kind = RemedialKindOfGrade(r.grades[i]);
                    if (kind.Length > 0 && !r.remedialFixed[i])
                        list.Add(new RemedialItem { Term = r.term, Grade = r.grade, Subject = i, Kind = kind });
                }
                if (!r.activityPass && !r.activityFixed)
                    list.Add(new RemedialItem { Term = r.term, Grade = r.grade, Subject = -1, Kind = RemActivity });
            }
            return list;
        }

        static bool TaskMatches(StudyTask t, RemedialItem it) =>
            t.isRemedial && t.remedialTerm == it.Term &&
            (it.Kind == RemActivity ? t.isActivityRemedial : !t.isActivityRemedial && t.subject == it.Subject);

        /// <summary>งานแก้ที่ขึ้นเตือนในแท็บการเรียน: ปกติ 3 เรื่อง · ช่วงซ่อมก่อนจบขึ้นทั้งหมด · ที่ฝ่ายวิชาการเลือกแก้เรื่องไหนก่อนก็ได้</summary>
        public static int RemedialLimit(GameState state)
            => state?.study?.clearance is { active: true } ? 99 : GameCatalog.RemedialQueueSize;

        /// <summary>ปล่อยงานแก้เข้าหมวด "งานของคุณ" ครั้งละไม่เกิน limit งาน แก้เสร็จหนึ่งงาน ระบบดึงวิชาถัดไปที่ยังค้างขึ้นมาทันที</summary>
        public static void RefillRemedialQueue(GameState state, int limit = GameCatalog.RemedialQueueSize)
        {
            var st = state?.study;
            if (st?.tasks == null) return;
            var items = OutstandingRemedials(state);
            st.tasks.RemoveAll(t => t.isRemedial && !items.Any(it => TaskMatches(t, it)));
            foreach (var t in st.tasks.Where(t => t.isRemedial))
            {
                var it = items.FirstOrDefault(x => TaskMatches(t, x));
                if (it != null && string.IsNullOrEmpty(t.remedialKind)) t.remedialKind = it.Kind;
                if (it != null && it.Kind == RemMs && t.maxSteps < 2) t.maxSteps = 2;
            }

            int active = st.tasks.Count(t => t.isRemedial);
            foreach (var it in items)
            {
                if (active >= limit) break;
                if (st.tasks.Any(t => TaskMatches(t, it))) continue;
                AddRemedialTask(state, it);
                active++;
            }
            SortTasks(st);
        }

        /// <summary>งานแก้ของผลการเรียนเรื่องนี้ ยังไม่ขึ้นเป็นงานก็สร้างให้เลย (ใช้ที่ฝ่ายวิชาการ)</summary>
        public static StudyTask RemedialTask(GameState state, RemedialItem it)
        {
            var st = Ensure(state);
            if (it == null || !OutstandingRemedials(state).Any(x => x.Term == it.Term && x.Subject == it.Subject && x.Kind == it.Kind)) return null;
            var task = st.tasks.FirstOrDefault(t => TaskMatches(t, it));
            if (task != null) return task;
            task = AddRemedialTask(state, it);
            SortTasks(st);
            return task;
        }

        static StudyTask AddRemedialTask(GameState state, RemedialItem it)
        {
            var st = state.study;
            bool act = it.Kind == RemActivity;
            var task = new StudyTask
            {
                    id = st.nextTaskId++,
                    kind = KindRedo,
                    subject = act ? 0 : it.Subject,
                    step = 0,
                    maxSteps = it.Kind == RemMs ? 2 : 1,
                    assignedTurn = state.clock?.Turn ?? 0,
                    dueWeek = (state.clock?.week ?? 1) + 2,
                    dueDay = 2,
                    rewardScore = 0,
                    costStudy = it.Kind == RemZero ? GameCatalog.RemedialZeroStudyCost
                        : it.Kind == RemIncomplete ? GameCatalog.RemedialIncompleteStudyCost : 0,
                    costMain = it.Kind == RemZero ? GameCatalog.RemedialZeroMainCost
                        : it.Kind == RemIncomplete ? GameCatalog.RemedialIncompleteMainCost
                        : it.Kind == RemMs ? GameCatalog.RemedialMsMainCost : GameCatalog.RemedialActivityMainCost,
                    isRemedial = true,
                    remedialTerm = it.Term,
                    remedialKind = it.Kind,
                    isActivityRemedial = act,
            };
            st.tasks.Add(task);
            return task;
        }

        public static string RemedialKindOf(GameState state, StudyTask t)
        {
            if (t == null) return "";
            if (t.isActivityRemedial) return RemActivity;
            if (!string.IsNullOrEmpty(t.remedialKind)) return t.remedialKind;
            var rep = state?.study?.reports?.FindLast(r => r.term == t.remedialTerm);
            string k = rep?.grades != null && t.subject >= 0 && t.subject < rep.grades.Length ? RemedialKindOfGrade(rep.grades[t.subject]) : "";
            return k.Length > 0 ? k : RemZero;
        }

        /// <summary>มส (เรียนชดเชย) และ มผ (จิตอาสา) ต้องลงแรงกาย ⚡ เท่านั้น</summary>
        public static bool RemedialMainOnly(string kind) => kind == RemMs || kind == RemActivity;

        static TaskResult DoRemedialTask(GameState state, StudyTask task, bool useMainEnergy)
        {
            var st = state.study;
            string kind = RemedialKindOf(state, task);
            string subjId = task.isActivityRemedial ? "" : GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
            if (kind == RemZero)
                return new TaskResult(false, "game.study.remedial.need_quiz", subjId);
            if (RemedialMainOnly(kind)) useMainEnergy = true;
            if (kind == RemMs && task.lastStepTurn == state.clock.Turn)
                return new TaskResult(false, "game.study.remedial.ms_wait", subjId);

            int sCost = EffectiveTaskStudyCost(state, task);
            int mCost = EffectiveTaskMainCost(state, task);
            if (!TrySpendTaskEnergy(state, sCost, mCost, useMainEnergy, out var err))
                return err;
            state.player.studyActTurn = state.clock.Turn + 1;

            if (kind == RemMs)
            {
                task.step++;
                task.lastStepTurn = state.clock.Turn;
                var trel = TeacherRelOf(state, subjId);
                if (trel != null) trel.respect = Clamp(trel.respect + 1, 0, 100);
                if (task.step < task.maxSteps)
                    return new TaskResult(true, "game.study.remedial.ms_step", subjId, task.step, task.maxSteps);
            }
            return CompleteRemedial(state, task, kind);
        }

        static Relation TeacherRelOf(GameState state, string subjId)
        {
            if (string.IsNullOrEmpty(subjId)) return null;
            var t = TeacherOf(state, subjId);
            return t != null ? PeopleSystem.FindOrCreateTeacherRelation(state, t) : null;
        }

        static TaskResult CompleteRemedial(GameState state, StudyTask task, string kind)
        {
            var st = state.study;
            st.tasks.Remove(task);
            TaskResult res;
            if (kind == RemActivity)
            {
                FixActivityRemedial(state, task.remedialTerm);
                state.player.conduct = Clamp(state.player.conduct + 2, 0, 100);
                TurnEngine.AddFeed(state, "Check", "game.feed.task.activity_fixed", "n:" + task.remedialTerm);
                res = new TaskResult(true, "game.study.remedial.activity_done", "", task.remedialTerm);
            }
            else
            {
                string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
                string newGrade = FixRemedialGrade(state, task.remedialTerm, task.subject, kind);
                AddSubjectScore(state, task.subject, 2);
                TurnEngine.AddFeed(state, "Check", "game.feed.task.remedial_fixed",
                    "k:game.subject." + subjId, "n:" + task.remedialTerm, newGrade);
                res = new TaskResult(true, "game.study.task.remedial_done", subjId, task.remedialTerm, GradeHalfPoints(newGrade));
            }
            RefillRemedialQueue(state, RemedialLimit(state));
            GradePromotionSystem.CheckClearance(state);
            SyncStudy(state);
            return res;
        }

        /// <summary>ข้อสอบซ่อมแก้ 0: 2 ข้อของวิชานั้น จากคลังโจทย์ชั้นและเทอมที่ติด</summary>
        public static List<CurriculumQuestionBank.ActiveChallenge> DrawRemedialQuiz(GameState state, StudyTask task)
        {
            var list = new List<CurriculumQuestionBank.ActiveChallenge>();
            if (task == null || task.isActivityRemedial) return list;
            var st = Ensure(state);
            int subjIdx = Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1);
            string subjId = GameCatalog.Subjects[subjIdx];
            var rep = st.reports.FindLast(r => r.term == task.remedialTerm);
            int grade = rep?.grade ?? CurrentGrade(state);
            int termInYr = rep?.termInYear ?? 1;
            var cBank = CurriculumQuestionBank.ForGrade(grade);
            var pool = cBank.PoolFor(subjId, termInYr, 1, 20, CurriculumQuestionBank.KindMcq);
            if (pool.Count == 0) pool = cBank.PoolFor(subjId, termInYr, 1, 20, CurriculumQuestionBank.KindTrueFalse);
            var rng = new Random(unchecked(state.seed * 4111 + task.id * 787 + (task.lastAttemptTurn + 2) * 31));
            var used = new HashSet<string>();
            for (int q = 0; q < 2 && pool.Count > 0; q++)
            {
                var fresh = pool.Where(e => !used.Contains(e.Prompt)).ToList();
                if (fresh.Count == 0) break;
                var e = fresh[rng.Next(fresh.Count)];
                used.Add(e.Prompt);
                var unit = CurriculumCatalog.FindById(e.UnitId);
                bool guided = HasClassGuide(state, e.UnitId) || st.understanding[subjIdx] >= 70;
                var ch = cBank.BuildChallenge(e, task.id, subjIdx, unit?.LocalizedTitle ?? SubjectName(subjId),
                    guided ? 1 : 0, guided, false, false, rng);
                if (ch != null) list.Add(ch);
            }
            return list;
        }

        public static TaskResult SubmitRemedialQuiz(GameState state, int taskId, int correct, int total, bool useMainEnergy)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.isRemedial);
            if (task == null) return new TaskResult(false, "");
            string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
            if (task.lastAttemptTurn == state.clock.Turn)
                return new TaskResult(false, "game.study.remedial.quiz_wait", subjId);

            int sCost = EffectiveTaskStudyCost(state, task);
            int mCost = EffectiveTaskMainCost(state, task);
            if (!TrySpendTaskEnergy(state, sCost, mCost, useMainEnergy, out var err))
                return err;
            state.player.studyActTurn = state.clock.Turn + 1;

            int need = Math.Max(1, (Math.Max(1, total) + 1) / 2);
            if (total <= 0 || correct >= need)
                return CompleteRemedial(state, task, RemZero);

            task.lastAttemptTurn = state.clock.Turn;
            AddSubjectScore(state, task.subject, 1);
            TurnEngine.AddFeed(state, "BookWarn", "game.feed.task.remedial_quiz_fail", "k:game.subject." + subjId);
            return new TaskResult(true, "game.study.remedial.quiz_fail", subjId, correct, total);
        }

        /// <summary>ครูที่ช่วยรอบซ่อมได้: ครูประจำวิชา (มผ ใช้ครูที่ปรึกษา) ต้องสนิทระดับ 3 ขึ้นไป เทอมละครั้ง</summary>
        public static Teacher RemedialHelperTeacher(GameState state, StudyTask task)
        {
            if (task == null || state?.world?.teachers == null) return null;
            if (task.isActivityRemedial)
            {
                int hid = state.MyRoom?.homeroomTeacher ?? -1;
                return state.world.teachers.FirstOrDefault(t => t.id == hid);
            }
            return TeacherOf(state, GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)]);
        }

        public static bool CanRemedialTeacherHelp(GameState state, StudyTask task)
        {
            var t = RemedialHelperTeacher(state, task);
            var rel = t != null ? PeopleSystem.FindTeacherRelation(state, t.id) : null;
            return rel != null && TeacherBondLevel(rel) >= 3 && rel.graceUsedTerm != CurrentTermNumber(state);
        }

        public const int RemedialTeacherHelpMainCost = 4;

        public static TaskResult TryRemedialTeacherHelp(GameState state, int taskId)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.isRemedial);
            if (task == null) return new TaskResult(false, "");
            if (!CanRemedialTeacherHelp(state, task)) return new TaskResult(false, "game.study.remedial.teacher_no");
            if (state.player.energy < RemedialTeacherHelpMainCost)
                return new TaskResult(false, "game.people.act.no_energy", "", RemedialTeacherHelpMainCost);
            state.player.energy -= RemedialTeacherHelpMainCost;
            var teacher = RemedialHelperTeacher(state, task);
            var rel = PeopleSystem.FindTeacherRelation(state, teacher.id);
            rel.graceUsedTerm = CurrentTermNumber(state);
            TurnEngine.AddFeed(state, "Users", "game.feed.task.remedial_teacher_help", "t:" + teacher.id);
            return CompleteRemedial(state, task, RemedialKindOf(state, task));
        }

        /// <summary>จ่ายค่าติวเข้มแทนแรงสมอง ใช้ได้กับงานแก้ 0 และ ร (มส และ มผ ต้องไปลงแรงเอง)</summary>
        public static bool RemedialTutorAllowed(string kind) => kind == RemZero || kind == RemIncomplete;

        public const int RemedialTutorMainCost = 5;

        public static TaskResult TryRemedialPaidTutor(GameState state, int taskId)
        {
            var st = Ensure(state);
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.isRemedial);
            if (task == null) return new TaskResult(false, "");
            string kind = RemedialKindOf(state, task);
            if (!RemedialTutorAllowed(kind)) return new TaskResult(false, "");
            var p = state.player;
            if (p.money < GameCatalog.RemedialTutorMoneyCost)
                return new TaskResult(false, "game.study.remedial.no_money", "", GameCatalog.RemedialTutorMoneyCost);
            if (p.energy < RemedialTutorMainCost)
                return new TaskResult(false, "game.people.act.no_energy", "", RemedialTutorMainCost);
            p.money -= GameCatalog.RemedialTutorMoneyCost;
            p.energy -= RemedialTutorMainCost;
            p.fatigue = Clamp(p.fatigue + 3, 0, 100);
            return CompleteRemedial(state, task, kind);
        }

        /// <summary>แก้เกรดในสมุดพกเทอมนั้นตามประเภท: 0 และ มส เป็น 1 · ร ได้เกรดตามคะแนนจริง (1..3) แล้วคำนวณ GPAX ใหม่</summary>
        static string FixRemedialGrade(GameState state, int termNumber, int subjectIndex, string kind)
        {
            var st = state?.study;
            var rep = st?.reports?.FindLast(r => r.term == termNumber);
            if (rep == null || rep.grades == null || subjectIndex < 0 || subjectIndex >= rep.grades.Length) return "1";
            string cur = rep.grades[subjectIndex];
            if (RemedialKindOfGrade(cur).Length == 0) return cur;

            string newGrade = "1";
            if (cur == "I")
            {
                int score = rep.scores != null && subjectIndex < rep.scores.Length ? rep.scores[subjectIndex] : 50;
                // ส่งชิ้นงานซ่อมได้คะแนนชิ้นงานคืนบางส่วน (+6) แต่เพดานเกรด 3
                string g = GradeOfSubject(Clamp(score + 6, 0, 100), 0, 99, false);
                newGrade = GradeHalfPoints(g) < 2 ? "1" : GradeHalfPoints(g) > 6 ? "3" : g;
            }

            rep.grades[subjectIndex] = newGrade;
            EnsureReportFlags(rep);
            rep.remedialFixed[subjectIndex] = true;
            RecomputeReport(state, rep);
            return newGrade;
        }

        static void FixActivityRemedial(GameState state, int termNumber)
        {
            var rep = state?.study?.reports?.FindLast(r => r.term == termNumber);
            if (rep == null) return;
            rep.activityPass = true;
            rep.activityFixed = true;
            RecomputeReport(state, rep);
        }

        static void RecomputeReport(GameState state, TermReport rep)
        {
            var st = state.study;
            int[] hcs = rep.halfCredits != null && rep.halfCredits.Length == rep.grades.Length
                ? rep.halfCredits
                : GameCatalog.SubjectHalfCredits;
            rep.gpaX100 = ComputeGpaX100(rep.grades, hcs);
            rep.cleanRecord = rep.activityPass && rep.grades.All(g => RemedialKindOfGrade(g).Length == 0);
            // คำนวณสะสม GPAX ใหม่ทั้งหมดจากประวัติสมุดพก
            RecalculateCumulativeGpax(st);
            rep.gpaxX100 = CurrentGpaxX100(state);
        }

        static void RecalculateCumulativeGpax(StudyState st)
        {
            int totPts = 0, totHc = 0;
            foreach (var r in st.reports)
            {
                if (r?.grades == null) continue;
                int[] hcs = r.halfCredits != null && r.halfCredits.Length == r.grades.Length
                    ? r.halfCredits
                    : GameCatalog.SubjectHalfCredits;
                for (int i = 0; i < r.grades.Length && i < hcs.Length; i++)
                {
                    totHc += hcs[i];
                    totPts += hcs[i] * GradeHalfPoints(r.grades[i]);
                }
            }
            st.totalCreditHalfPoints = totPts;
            st.totalHalfCredits = totHc;
        }

        // ---------- ระบบความถนัด NPC · กับดักลอกการบ้าน · ติวกับเพื่อน ----------

        public static int[] EffectiveNpcAptitudes(GameState state, Student s)
        {
            if (s == null) return new int[GameCatalog.Subjects.Length];
            if (s.aptitudes != null && s.aptitudes.Length == GameCatalog.Subjects.Length) return s.aptitudes;
            var room = PeopleSystem.RoomOf(state, s);
            return SubjectAptitude.EvaluateNpc(
                state?.seed ?? 1, s.id, s.group,
                PeopleSystem.EffectiveTraitsOf(state, s),
                PeopleSystem.EffectiveMbtiOf(state, s),
                PeopleSystem.EffectiveClubOf(state, s),
                s.wealth, room?.kind ?? "regular");
        }

        public static bool NpcHasAptitude(GameState state, Student s, int subjectIndex)
        {
            var arr = EffectiveNpcAptitudes(state, s);
            return subjectIndex >= 0 && subjectIndex < arr.Length && arr[subjectIndex] > 0;
        }

        public static int NpcSubjectScore(GameState state, Student s, int subjectIndex)
        {
            if (s == null) return 50;
            uint h = (uint)unchecked((state?.seed ?? 1) * 733 + s.id * 97 + subjectIndex * 31);
            int shift = (int)(h % 13u) - 6;
            var apts = EffectiveNpcAptitudes(state, s);
            if (subjectIndex >= 0 && subjectIndex < apts.Length)
                shift += apts[subjectIndex] * 7;
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "";
            if (grp == "nerd" && (subjectIndex == 1 || subjectIndex == 2)) shift += 4;
            else if (grp == "jock" && subjectIndex == 5) shift += 5;
            else if (grp == "artist" && subjectIndex == 6) shift += 5;
            return Clamp(s.study + shift, 15, 99);
        }

        public static bool CanCopyHomeworkFrom(GameState state, Student friend, out string reasonKey, out int minClose)
        {
            reasonKey = null;
            minClose = GameCatalog.CopyMinClose;
            if (state == null || friend == null || friend.id == state.player.studentId) return false;
            var traits = PeopleSystem.EffectiveTraitsOf(state, friend);
            bool strictFriend = (friend.group >= 0 && friend.group < CreationCatalog.Groups.Length && CreationCatalog.Groups[friend.group] == "nerd")
                || traits.Contains("rule_follower") || traits.Contains("honest");
            minClose = strictFriend ? GameCatalog.CopyStrictMinClose : GameCatalog.CopyMinClose;

            var rel = PeopleSystem.FindStudentRelation(state, friend.id);
            if (rel == null || !rel.known || rel.close < minClose)
            {
                reasonKey = "game.study.copy.need_close";
                return false;
            }
            if (rel.respect < GameCatalog.CopyMinRespect)
            {
                reasonKey = "game.study.copy.refused_respect";
                return false;
            }
            if (friend.study < GameCatalog.CopyFriendMinStudy)
            {
                reasonKey = "game.study.copy.friend_low";
                return false;
            }
            return true;
        }

        public static TaskResult TryCopyHomework(GameState state, int friendId, int taskId)
        {
            var st = Ensure(state);
            if (friendId < 0 || friendId >= state.world.students.Count) return new TaskResult(false, "");
            var friend = state.world.students[friendId];
            var task = st.tasks.FirstOrDefault(t => t.id == taskId && t.kind == KindHomework && !t.waitingGrade);
            if (task == null) return new TaskResult(false, "");

            if (!CanCopyHomeworkFrom(state, friend, out string reasonKey, out int minClose))
                return new TaskResult(false, reasonKey ?? "", "", minClose);

            var p = state.player;
            if (p.energy < GameCatalog.CopyHomeworkEnergyCost)
                return new TaskResult(false, "game.people.act.no_energy", "", GameCatalog.CopyHomeworkEnergyCost);

            p.energy -= GameCatalog.CopyHomeworkEnergyCost;
            st.copyCount[task.subject]++;
            st.copyTotalTerm++;
            PersonalityGrowth.StudySetback(state);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, friend);
            int turn = state.clock.Turn;
            rel.lastTalkTurn = turn;
            rel.copyCountFrom++;
            int respLoss = Math.Min(8, 3 + Math.Max(0, st.copyTotalTerm - 1) * 2);
            rel.respect = Clamp(rel.respect - respLoss, 0, 100);
            if (st.copyTotalTerm >= 3 || (rel.actsTurn == turn && rel.actsToday >= 1))
                rel.close = Clamp(rel.close - 2, 0, 100);
            if (rel.actsTurn != turn) { rel.actsTurn = turn; rel.actsToday = 0; }
            rel.actsToday++;
            SocialSystem.SyncRelationExtremesAndStatuses(state, friend, rel);

            AddSubjectScore(state, task.subject, -2);
            st.tasks.Remove(task);

            string subjId = GameCatalog.Subjects[Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
            var teacher = TeacherOf(state, subjId);
            int catchChance = 8 + Math.Min(30, Math.Max(0, st.copyTotalTerm - 1) * 10) + (IsStrict(teacher) ? 20 : 0);
            if (state.character?.traits != null && (state.character.traits.Contains("sly") || state.character.traits.Contains("quick_witted")))
                catchChance = Math.Max(4, catchChance - 6);
            catchChance = Math.Max(3, catchChance * GameCatalog.CopyCatchPct / 100);

            var rng = new Random(unchecked(state.seed * 191 + turn * 997 + task.id * 37 + friendId));
            if (rng.Next(100) < catchChance)
            {
                AddHwScoreX10(st, task.subject, -10);
                p.conduct = Clamp(p.conduct - StaffRoomSystem.Penalty(state, 6), 0, 100);
                rel.close = Clamp(rel.close - 6, 0, 100);
                rel.trust = Clamp(rel.trust - 5, 0, 100);
                if (teacher != null)
                {
                    var trel = PeopleSystem.FindOrCreateTeacherRelation(state, teacher);
                    if (trel != null)
                    {
                        trel.respect = Clamp(trel.respect - 5, 0, 100);
                        trel.trust = Clamp(trel.trust - 4, 0, 100);
                    }
                }
                if (NormalRowCount(st) < MaxTotalTaskRows && !st.tasks.Any(x => x.subject == task.subject && x.kind == KindRedo && !x.isRemedial))
                {
                    NextDueAfterTurns(state.clock, 2, out int dueW, out int dueD);
                    st.tasks.Add(new StudyTask
                    {
                        id = st.nextTaskId++,
                        kind = KindRedo,
                        subject = task.subject,
                        step = 0,
                        maxSteps = 1,
                        assignedTurn = turn,
                        dueWeek = dueW,
                        dueDay = dueD,
                        rewardScore = 2,
                        costStudy = GameCatalog.RedoStudyCost,
                        costMain = GameCatalog.RedoMainCost,
                    });
                    SortTasks(st);
                }
                // โดนจับแล้วความสนิทและความเชื่อใจลดเพิ่ม ต้องคำนวณสถานะความสัมพันธ์ใหม่อีกครั้ง
                SocialSystem.SyncRelationExtremesAndStatuses(state, friend, rel);
                SyncStudy(state);
                TurnEngine.AddFeed(state, "BookCrit", "game.feed.task.copy_caught", "s:" + friend.id, "k:game.subject." + subjId);
                return new TaskResult(true, "game.study.copy.caught", subjId, friend.id, 0);
            }

            // ลอกรอด: ได้ 3–4 จาก 6 คะแนน (น้อยกว่าทำเอง 6 คะแนน)
            int fScore = NpcSubjectScore(state, friend, task.subject);
            int gainX10 = fScore >= 82 ? 40 : 30;
            AddHwScoreX10(st, task.subject, gainX10);
            SyncStudy(state);
            int shownPts = gainX10 / 10;
            TurnEngine.AddFeed(state, "Users", "game.feed.task.copied_hw", "s:" + friend.id, "k:game.subject." + subjId, "n:" + shownPts);
            return new TaskResult(true, "game.study.copy.ok", subjId, shownPts, friend.id);
        }

        public static int TutorMoneyCostOf(GameState state, Student friend)
        {
            if (state == null || friend == null) return GameCatalog.TutorSnackMoneyCost;
            var rel = PeopleSystem.FindStudentRelation(state, friend.id);
            return rel != null && rel.close >= GameCatalog.TutorFreeMinClose ? 0 : GameCatalog.TutorSnackMoneyCost;
        }

        public static bool CanTutorWithFriend(GameState state, Student friend, int subjectIndex, out string reasonKey, out int minClose)
        {
            reasonKey = null;
            minClose = GameCatalog.TutorMinClose;
            var st = Ensure(state);
            if (friend == null || friend.id == state.player.studentId || subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length)
                return false;

            if (TutorCooldownLeft(state, friend.id, subjectIndex) > 0)
            {
                reasonKey = "game.study.tutor.cooldown";
                return false;
            }

            var rel = PeopleSystem.FindStudentRelation(state, friend.id);
            if (rel == null || !rel.known || rel.close < minClose)
            {
                reasonKey = "game.study.tutor.need_close";
                return false;
            }

            if (!SocialSystem.FriendCanTutor(state, friend, subjectIndex))
            {
                reasonKey = "game.study.tutor.friend_low";
                return false;
            }
            return true;
        }

        public static TaskResult TryTutorWithFriend(GameState state, int friendId, int subjectIndex)
        {
            var st = Ensure(state);
            if (friendId < 0 || friendId >= state.world.students.Count) return new TaskResult(false, "");
            var friend = state.world.students[friendId];

            if (!CanTutorWithFriend(state, friend, subjectIndex, out string reasonKey, out int minClose))
            {
                if (reasonKey == "game.study.tutor.cooldown")
                    return new TaskResult(false, reasonKey, "", (state.clock.Turn + TutorCooldownLeft(state, friendId, subjectIndex)) % 3);
                return new TaskResult(false, reasonKey ?? "", "", minClose);
            }

            var p = state.player;
            bool friendApt = NpcHasAptitude(state, friend, subjectIndex);
            int studyCost = Math.Max(1, GameCatalog.TutorStudyEnergyCost - (friendApt ? 1 : 0));
            int snackCost = TutorMoneyCostOf(state, friend);
            if (snackCost > 0 && p.money < snackCost)
                return new TaskResult(false, "game.study.tutor.need_snack_money", GameCatalog.Subjects[subjectIndex], snackCost);
            if (p.energy < GameCatalog.TutorMainEnergyCost)
                return new TaskResult(false, "game.people.act.no_energy", "", GameCatalog.TutorMainEnergyCost);
            if (st.studyEnergy < studyCost)
                return new TaskResult(false, "game.study.task.no_study_energy", "", studyCost);

            if (snackCost > 0) p.money -= snackCost;
            p.energy -= GameCatalog.TutorMainEnergyCost;
            st.studyEnergySpent += studyCost;
            RefreshStudyEnergy(state);

            int masteryGain = ApplyFriendTutor(state, friend, subjectIndex);
            string subjId = GameCatalog.Subjects[subjectIndex];
            TurnEngine.AddFeed(state, "Book", "game.feed.task.tutored", "s:" + friend.id, "k:game.subject." + subjId, "n:" + masteryGain);
            return new TaskResult(true, "game.study.tutor.ok", subjId, masteryGain, friend.id);
        }

        /// <summary>ความเข้าใจที่ได้จากการติวกับเพื่อนคนนี้ ใช้สูตรเดียวกันทุกที่ (ในห้อง แท็บการเรียน การ์ดเพื่อน)</summary>
        public static int FriendTutorGain(GameState state, Student friend, int subjectIndex)
        {
            int gap = NpcSubjectScore(state, friend, subjectIndex) - Ensure(state).understanding[subjectIndex];
            return (gap >= 22 ? 8 : gap >= 12 ? 7 : 5) + (NpcHasAptitude(state, friend, subjectIndex) ? 2 : 0);
        }

        /// <summary>วิชาที่ติวกับคนในห้องได้ตอนนี้: วิชาที่เพื่อนถนัดก่อน แล้ววิชาที่คุณอ่อนที่สุด ข้ามวิชาที่เพิ่งติวกับคนนี้ · -1 = ไม่มี</summary>
        public static int RoomTutorSubject(GameState state, Student friend)
        {
            if (state?.study == null || friend == null) return -1;
            var st = Ensure(state);
            return Enumerable.Range(0, GameCatalog.Subjects.Length)
                .Where(i => TutorCooldownLeft(state, friend.id, i) == 0 && SocialSystem.FriendCanTutor(state, friend, i))
                .OrderBy(i => NpcHasAptitude(state, friend, i) && st.understanding[i] < 95 ? 0 : 1)
                .ThenBy(i => st.understanding[i])
                .DefaultIfEmpty(-1).First();
        }

        /// <summary>ผลของการติวกับเพื่อนหลังจ่ายพลังงานแล้ว · mult = ผลของสภาพห้อง</summary>
        public static int ApplyFriendTutor(GameState state, Student friend, int subjectIndex, float mult = 1f)
        {
            var st = Ensure(state);
            var p = state.player;
            int turn = state.clock.Turn;
            int masteryGain = Math.Max(1, (int)Math.Round(FriendTutorGain(state, friend, subjectIndex) * mult));
            p.studyActTurn = turn + 1;
            st.tutorBuffWeek[subjectIndex] = state.clock.week;
            st.aptTutorCount[subjectIndex]++;
            AddSubjectScore(state, subjectIndex, masteryGain);
            CheckClearTeacherDoubt(state, subjectIndex);
            CheckAptitudeProgress(state, subjectIndex);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, friend);
            MarkFriendTutored(state, rel, subjectIndex);
            rel.lastTalkTurn = turn;
            SocialSystem.AddClose(rel, 4);
            rel.trust = Clamp(rel.trust + 3, 0, 100);
            rel.respect = Clamp(rel.respect + 1, 0, 100);
            if (p.socialActTurn != turn + 1)
            {
                p.socialActTurn = turn + 1;
                p.socialGroupMask = 0;
            }
            if (friend.group >= 0 && friend.group < CreationCatalog.Groups.Length)
            {
                p.socialGroupMask |= 1 << friend.group;
                if (p.reputation != null && friend.group < p.reputation.Length)
                    p.reputation[friend.group] = Clamp(p.reputation[friend.group] + 1, 0, 100);
            }
            return masteryGain;
        }

        // ---------- สอบกลางภาค (W10: 20 คะแนน) & สอบปลายภาค (W20: 20 คะแนน) ครบ 8 วิชา วิชาละ 1–3 ข้อ ----------

        public static void QueueExamSession(GameState state, int examKind, int term)
        {
            var st = Ensure(state);
            st.pendingExamKind = examKind;
            st.pendingExamTerm = Math.Max(1, term);
        }

        /// <summary>จำนวนข้อสอบต่อวิชา (1–3 ข้อ ตามหน่วยกิตและบทบาทวิชา รวม ~12–14 ข้อ กำลังท้าทายไม่ยืดเยื้อ)</summary>
        public static int ExamQuestionCountForSubject(GameState state, int subjectIndex, int examKind)
        {
            int grade = CurrentGrade(state);
            string track = CurriculumCatalog.EffectiveTrack(state);
            int hc = CurriculumCatalog.HalfCreditsOf(grade, track, subjectIndex);
            if (grade >= 4 && hc >= 6) return examKind == ExamFinal ? 3 : 2; // วิชาเอก ม.ปลาย (3.0-4.5 นก.) ปลายภาค 3 ข้อ!
            if (hc >= 3) return 2;                                          // วิชาแกนหลัก (1.5-2.0 นก.) 2 ข้อ
            return 1;                                                       // วิชาพื้นฐาน/ปฏิบัติ (0.5-1.0 นก.) 1 ข้อ
        }

        public static int ExamFocusTokensForPlayer(GameState state)
        {
            int tokens = GameCatalog.ExamFocusBaseTokens;
            var p = state?.player;
            if (p != null)
            {
                if (p.happiness >= GameCatalog.StatHighAt) tokens += 1;
                if (p.fatigue >= 70) tokens -= 1;
            }
            if (state?.character?.traits != null && (state.character.traits.Contains("calm") || state.character.traits.Contains("good_memory")))
                tokens += 1;
            if (SocialSystem.HasActiveIntel(state, "exam_tip"))
                tokens += 1;
            return Clamp(tokens, 1, 5);
        }

        public static ExamSessionChallenge DrawExamSession(GameState state, QuestionBank fallbackBank = null)
        {
            var st = Ensure(state);
            int kind = st.pendingExamKind == ExamFinal ? ExamFinal : ExamMidterm;
            int term = Math.Max(1, st.pendingExamTerm);
            int grade = CurrentGrade(state);
            int termInYr = ((term - 1) % 2) + 1;

            var session = new ExamSessionChallenge
            {
                ExamKind = kind,
                Term = term,
                FocusTokens = ExamFocusTokensForPlayer(state),
            };
            SocialSystem.ConsumeIntel(state, "exam_tip");

            var cBank = CurriculumQuestionBank.ForGrade(grade);
            int minW = kind == ExamFinal ? 11 : 1;
            int maxW = kind == ExamFinal ? 18 : 8;

            for (int subjIdx = 0; subjIdx < GameCatalog.Subjects.Length; subjIdx++)
            {
                string subjId = GameCatalog.Subjects[subjIdx];
                int qCount = ExamQuestionCountForSubject(state, subjIdx, kind);
                session.SubjectQuestionCounts[subjIdx] = qCount;
                var rng = new Random(unchecked(state.seed * 1543 + term * 7907 + kind * 3571 + subjIdx * 97));

                var pool = cBank.PoolFor(subjId, termInYr, minW, maxW, CurriculumQuestionBank.KindMcq);
                var tfPool = cBank.PoolFor(subjId, termInYr, minW, maxW, CurriculumQuestionBank.KindTrueFalse);
                // ปลายภาคมีข้อทบทวนจากครึ่งแรก 1-8 ปนด้วยเล็กน้อย
                if (kind == ExamFinal && pool.Count < qCount)
                    pool = cBank.PoolFor(subjId, termInYr, 1, 18, CurriculumQuestionBank.KindMcq);

                bool hasHint = HasTeacherExamHint(state, subjIdx);
                var teacher = TeacherOf(state, subjId);
                bool strictHint = hasHint && teacher != null && teacher.temper == "strict";
                int freeElim = strictHint ? 2 : (hasHint || HasTutorBuff(state, subjIdx) || st.aptitude[subjIdx] >= 2 || st.understanding[subjIdx] >= 85) ? 1 : 0;

                var usedPrompts = new HashSet<string>();
                for (int q = 0; q < qCount; q++)
                {
                    CurriculumQuestionBank.Entry picked = null;
                    // ข้อสุดท้ายของวิชาที่มี 2-3 ข้ออาจสลับเป็น TF หรือ MCQ เพื่อความหลากหลาย
                    bool tryTf = qCount >= 2 && q == qCount - 1 && tfPool.Count > 0 && rng.Next(100) < 35;
                    var srcPool = tryTf ? tfPool : pool;
                    var fresh = srcPool.Where(e => !usedPrompts.Contains(e.Prompt)).ToList();
                    if (fresh.Count == 0) fresh = pool.Where(e => !usedPrompts.Contains(e.Prompt)).ToList();
                    if (fresh.Count > 0)
                    {
                        picked = PickPreferNoted(state, grade, fresh, rng);
                        usedPrompts.Add(picked.Prompt);
                    }

                    if (picked != null)
                    {
                        var unit = CurriculumCatalog.FindById(picked.UnitId);
                        bool guided = HasClassGuide(state, picked.UnitId) || IsNotedEntry(state, grade, picked);
                        var ch = cBank.BuildChallenge(picked, 0, subjIdx, unit?.LocalizedTitle ?? SubjectName(subjId),
                            guided ? Math.Max(1, freeElim) : freeElim, hasHint || guided || st.understanding[subjIdx] >= 80, hasHint, false, rng);
                        ch.FromClassGuide = guided;
                        session.Challenges.Add(ch);
                        session.Questions.Add(new HomeworkQuizChallenge(0, subjIdx, subjId,
                            new QuestionBank.Item { Subject = subjId, Text = ch.Prompt, Choices = ch.Choices, Answer = ch.AnswerIndex },
                            ch.Eliminated, ch.EliminatedCount));
                    }
                    else if (fallbackBank != null && fallbackBank.Subjects.TryGetValue(subjId, out var sets) && sets.Count > 0)
                    {
                        var set = sets[rng.Next(sets.Count)];
                        var fq = set.Questions[rng.Next(set.Questions.Count)];
                        var order = Enumerable.Range(0, fq.Choices.Length).OrderBy(_ => rng.Next()).ToArray();
                        var item = new QuestionBank.Item
                        {
                            Subject = subjId,
                            Set = set.Number,
                            Text = fq.Text,
                            Choices = order.Select(i => fq.Choices[i]).ToArray(),
                            Answer = Array.IndexOf(order, 0),
                        };
                        var elim = new bool[item.Choices.Length];
                        int ec = 0;
                        if (freeElim > 0)
                        {
                            foreach (int wi in Enumerable.Range(0, item.Choices.Length).Where(i => i != item.Answer).OrderBy(_ => rng.Next()).Take(freeElim))
                            { elim[wi] = true; ec++; }
                        }
                        session.Questions.Add(new HomeworkQuizChallenge(0, subjIdx, subjId, item, elim, ec));
                        session.Challenges.Add(new CurriculumQuestionBank.ActiveChallenge
                        {
                            Kind = CurriculumQuestionBank.KindMcq,
                            SubjectIndex = subjIdx,
                            SubjectId = subjId,
                            UnitTitle = SubjectName(subjId),
                            Prompt = item.Text,
                            Choices = item.Choices,
                            AnswerIndex = item.Answer,
                            Eliminated = elim,
                            EliminatedCount = ec,
                            FromTeacherHint = hasHint,
                        });
                    }
                }
            }
            return session;
        }

        /// <summary>เมธอดส่งข้อสอบแบบละเอียด (ครบทั้ง 8 วิชา วิชาละ 1–3 ข้อ)</summary>
        public static int SubmitExamSession(GameState state, Dictionary<int, int> correctCounts, Dictionary<int, int> totalCounts)
        {
            var st = Ensure(state);
            int kind = st.pendingExamKind;
            if (kind != ExamMidterm && kind != ExamFinal) return 0;

            var p = state.player;
            double fatigueFactor = p.fatigue >= 80 ? 0.80 : p.fatigue >= 65 ? 0.90 : 1.0;
            int[] targetArr = kind == ExamFinal ? st.finalScore : st.midtermScore;
            int sum = 0;

            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                int tot = totalCounts != null && totalCounts.TryGetValue(i, out int tc) && tc > 0 ? tc : 1;
                int cor = correctCounts != null && correctCounts.TryGetValue(i, out int cc) ? Clamp(cc, 0, tot) : 0;

                // ฐานความเข้าใจสะสม 8 คะแนน + ฝีมือทำข้อสอบจริงในห้องสอบ 12 คะแนน = เต็ม 20!
                double raw = (st.understanding[i] / 100.0) * 8.0 + (cor / (double)tot) * 12.0;
                int sc = Clamp((int)Math.Round(raw * fatigueFactor, MidpointRounding.AwayFromZero), 0, GameCatalog.CapMidtermScore);
                targetArr[i] = sc;
                sum += sc;

                if (sc >= 16)
                {
                    st.aptExamAces[i]++;
                    CheckClearTeacherDoubt(state, i);
                    CheckAptitudeProgress(state, i);
                }
            }

            st.pendingExamKind = ExamNone;
            StaffRoomSystem.OnExamDone(state, kind);
            int avgExam = Clamp((int)Math.Round(sum / (double)GameCatalog.Subjects.Length, MidpointRounding.AwayFromZero), 0, 20);
            int avgPct = avgExam * 5;

            if (kind == ExamMidterm)
            {
                if (avgExam >= 15)
                {
                    TurnEngine.AddHappiness(p, 3);
                    if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                        p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + 3, 0, 100);
                    TurnEngine.AddFeed(state, "Star", "game.feed.term.midterm_good", "n:" + avgPct);
                }
                else if (avgExam >= 10)
                {
                    if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                        p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + 1, 0, 100);
                    TurnEngine.AddFeed(state, "Book", "game.feed.term.midterm_ok", "n:" + avgPct);
                }
                else
                {
                    TurnEngine.AddHappiness(p, -2);
                    if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                        p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - 2, 0, 100);
                    TurnEngine.AddFeed(state, "BookWarn", "game.feed.term.midterm_low", "n:" + avgPct);
                }
            }
            else
            {
                TurnEngine.AddFeed(state, "ExamPaper", "game.feed.term.final_done", "n:" + avgExam);
            }

            SyncStudy(state);
            return avgExam;
        }

        /// <summary>Overload เดิมสำหรับความเข้ากันได้</summary>
        public static int SubmitExamSession(GameState state, Dictionary<int, bool> coreCorrectMap)
        {
            var cor = new Dictionary<int, int>();
            var tot = new Dictionary<int, int>();
            var st = Ensure(state);
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                tot[i] = 1;
                if (coreCorrectMap != null && coreCorrectMap.TryGetValue(i, out bool r))
                    cor[i] = r ? 1 : 0;
                else
                    cor[i] = st.understanding[i] >= 55 ? 1 : 0;
            }
            return SubmitExamSession(state, cor, tot);
        }

        public static void AutoResolvePendingExam(GameState state)
        {
            var st = state?.study;
            if (st == null || st.pendingExamKind == ExamNone) return;
            Ensure(state);
            var rng = new Random(unchecked(state.seed * 631 + st.pendingExamTerm * 3187 + st.pendingExamKind * 911));
            var cor = new Dictionary<int, int>();
            var tot = new Dictionary<int, int>();
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                int qn = ExamQuestionCountForSubject(state, i, st.pendingExamKind);
                tot[i] = qn;
                int chance = Clamp(st.understanding[i], 18, 90);
                int hit = 0;
                for (int q = 0; q < qn; q++) if (rng.Next(100) < chance) hit++;
                cor[i] = hit;
            }
            SubmitExamSession(state, cor, tot);
        }

        public static void ApplyMidtermCheckpoint(GameState state)
        {
            int currentTerm = CurrentTermNumber(state);
            QueueExamSession(state, ExamMidterm, currentTerm);
            AutoResolvePendingExam(state);
        }

        // ---------- สมุดพกปลายภาค (0 / ร / มส + จิตพิสัยปัดเกรด + GPAX + Top 5) & รีเซ็ตคะแนนทุกเทอม ----------

        public static string GradeOfSubject(int score, int skips, int maxSkips, bool hasIncompleteProject)
        {
            if (skips > maxSkips) return "MS";
            if (hasIncompleteProject) return "I";
            if (score >= 80) return "4";
            if (score >= 75) return "3.5";
            if (score >= 70) return "3";
            if (score >= 65) return "2.5";
            if (score >= 60) return "2";
            if (score >= 55) return "1.5";
            if (score >= 50) return "1";
            return "0";
        }

        public static int GradeHalfPoints(string grade)
        {
            switch (grade)
            {
                case "4": return 8;
                case "3.5": return 7;
                case "3": return 6;
                case "2.5": return 5;
                case "2": return 4;
                case "1.5": return 3;
                case "1": return 2;
                default: return 0;
            }
        }

        public static int ComputeGpaX100(string[] grades, int[] halfCredits = null)
        {
            if (grades == null || grades.Length == 0) return 0;
            int[] hcs = halfCredits != null && halfCredits.Length == grades.Length ? halfCredits : GameCatalog.SubjectHalfCredits;
            int totalHalfCredits = 0;
            int weightedQuarterPoints = 0;
            for (int i = 0; i < grades.Length && i < hcs.Length; i++)
            {
                int hc = hcs[i];
                totalHalfCredits += hc;
                weightedQuarterPoints += hc * GradeHalfPoints(grades[i]);
            }
            if (totalHalfCredits <= 0) return 0;
            return (int)Math.Round(weightedQuarterPoints * 50.0 / totalHalfCredits, MidpointRounding.AwayFromZero);
        }

        public static string FormatGpa(int gpaX100) =>
            (gpaX100 / 100.0).ToString("0.00", CultureInfo.InvariantCulture);

        public static string DisplayGradeLabel(string code)
        {
            if (code == "MS") return Loc.Get("game.report.grade.ms");
            if (code == "I") return Loc.Get("game.report.grade.i");
            return code ?? "0";
        }

        public static TermReport CompleteTermAndGenerateReport(GameState state, int termNumber)
        {
            var st = Ensure(state);
            int n = GameCatalog.Subjects.Length;
            int term = Math.Max(1, termNumber);
            int termInYr = ((term - 1) % 2) + 1;
            int myGrade = CurrentGrade(state);
            string myTrack = CurriculumCatalog.EffectiveTrack(state);
            int[] hcs = CurriculumCatalog.AllHalfCredits(myGrade, myTrack);

            if (st.pendingExamKind != ExamNone)
                AutoResolvePendingExam(state);

            var pendingGraded = st.tasks.Where(t => t.kind == KindProject && t.waitingGrade).ToList();
            foreach (var proj in pendingGraded)
                FinalizeGradedProject(state, proj);

            var scores = new int[n];
            var grades = new string[n];
            var skips = new int[n];
            var maxSkips = new int[n];
            var bumped = new int[n];
            var defectSubjects = new List<int>();
            int[] thresholds = { 50, 55, 60, 65, 70, 75, 80 };

            for (int i = 0; i < n; i++)
            {
                scores[i] = TermTotalScore(st, i);
                skips[i] = st.skips[i];
                maxSkips[i] = MaxSkipsOf(i);
                bool incompleteProj = st.tasks.Any(t => t.subject == i && t.kind == KindProject && !t.waitingGrade);

                // จิตพิสัยช่วยปัดเกรด (+1..+2 คะแนน) เมื่อคะแนนขาด 1–2 แต้มจะถึงเกรดถัดไปและสนิทกับครูมากโดยไม่เคยลอก
                if (skips[i] <= maxSkips[i] && !incompleteProj && st.copyCount[i] == 0)
                {
                    var teacher = TeacherOf(state, GameCatalog.Subjects[i]);
                    var rel = teacher != null ? PeopleSystem.FindTeacherRelation(state, teacher.id) : null;
                    int bondLv = TeacherBondLevel(rel);
                    bool canBump = bondLv >= 4 || (bondLv >= 3 && teacher?.temper == "retiring");
                    if (canBump)
                    {
                        foreach (int th in thresholds)
                        {
                            int gap = th - scores[i];
                            if (gap >= 1 && gap <= 2)
                            {
                                scores[i] = th;
                                bumped[i] = gap;
                                TurnEngine.AddFeed(state, "Star", "game.feed.teacher.grade_bump",
                                    "t:" + teacher.id, "k:game.subject." + GameCatalog.Subjects[i], "n:" + gap);
                                break;
                            }
                        }
                    }
                }

                grades[i] = GradeOfSubject(scores[i], skips[i], maxSkips[i], incompleteProj);
                if (grades[i] == "4") st.aptGrade4Streak[i]++;
                else st.aptGrade4Streak[i] = 0;

                if (grades[i] == "0" || grades[i] == "I" || grades[i] == "MS")
                    defectSubjects.Add(i);

                CheckAptitudeProgress(state, i, fromTermReport: true, earnedGrade: grades[i]);
            }

            ClubSystem.EvaluateTermActivityPass(state);
            int gpaX100 = ComputeGpaX100(grades, hcs);
            int totalScore = scores.Sum();
            bool clean = st.activityPass && grades.All(g => g != "0" && g != "I" && g != "MS");

            var candidates = new List<(int studentId, int roomNumber, int gpaX100, int totalScore, bool clean, bool isPlayer)>();
            if (state.world?.students != null)
            {
                foreach (var s in state.world.students)
                {
                    if (s == null || s.grade != myGrade) continue;
                    int rNum = s.room >= 0 && s.room < state.world.rooms.Count ? state.world.rooms[s.room].number : 1;
                    if (s.id == state.player.studentId)
                    {
                        candidates.Add((s.id, rNum, gpaX100, totalScore, clean, true));
                    }
                    else
                    {
                        SimulateNpcTermResult(state, s, term, out int npcGpa, out int npcTotal, out bool npcClean);
                        candidates.Add((s.id, rNum, npcGpa, npcTotal, npcClean, false));
                    }
                }
            }
            if (candidates.Count == 0)
                candidates.Add((state.player.studentId, state.MyRoom?.number ?? 1, gpaX100, totalScore, clean, true));

            var ordered = candidates
                .OrderByDescending(c => c.clean ? 1 : 0)
                .ThenByDescending(c => c.gpaX100)
                .ThenByDescending(c => c.totalScore)
                .ThenByDescending(c => c.isPlayer ? 1 : 0)
                .ThenBy(c => c.studentId)
                .ToList();

            int playerRank = ordered.FindIndex(c => c.isPlayer) + 1;
            if (playerRank <= 0) playerRank = ordered.Count;

            var honorRoll = ordered
                .Where(c => c.clean)
                .Take(5)
                .Select((c, idx) => new HonorRollEntry
                {
                    rank = idx + 1,
                    studentId = c.studentId,
                    roomNumber = c.roomNumber,
                    gpaX100 = c.gpaX100,
                    totalScore = c.totalScore,
                    isPlayer = c.isPlayer,
                })
                .ToList();

            var report = new TermReport
            {
                term = term,
                termInYear = termInYr,
                grade = myGrade,
                trackId = myTrack,
                scores = scores,
                grades = grades,
                halfCredits = hcs,
                skips = skips,
                maxSkips = maxSkips,
                activityPass = st.activityPass,
                gpaX100 = gpaX100,
                totalScore = totalScore,
                playerRank = playerRank,
                totalStudents = ordered.Count,
                cleanRecord = clean,
                gradeBumped = bumped,
                remedialFixed = new bool[n],
                top5 = honorRoll,
            };

            st.reports.RemoveAll(r => r.term == term && r.grade == myGrade);
            st.reports.Add(report);
            RecalculateCumulativeGpax(st);
            report.gpaxX100 = CurrentGpaxX100(state);
            st.unseenReportTerm = term;

            var p = state.player;
            TurnEngine.AddFeed(state, "GraduationCap", "game.feed.term.report_ready",
                "n:" + term, FormatGpa(gpaX100), "n:" + playerRank);

            if (clean && honorRoll.Any(h => h.isPlayer))
            {
                AddPortfolioEntry(state, "honor:" + myGrade + ":" + termInYr + ":" + playerRank);
                p.recognition = Clamp(p.recognition + 12, 0, 100);
                TurnEngine.AddHappiness(p, 8);
                if (p.reputation != null)
                {
                    for (int g = 0; g < CreationCatalog.Groups.Length && g < p.reputation.Length; g++)
                        p.reputation[g] = Clamp(p.reputation[g] + 3, 0, 100);
                    if (GameCatalog.TeacherGroup < p.reputation.Length)
                        p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + 6, 0, 100);
                }
                TurnEngine.AddFeed(state, "Star", "game.feed.term.honor_roll",
                    "n:" + playerRank, FormatGpa(gpaX100));
            }
            else if (!clean)
            {
                int defects = grades.Count(g => g == "0" || g == "I" || g == "MS") + (st.activityPass ? 0 : 1);
                TurnEngine.AddHappiness(p, -4);
                if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - 4, 0, 100);
                TurnEngine.AddFeed(state, "BookCrit", "game.feed.term.report_defect", "n:" + defects);
            }

            ResetScoresForNewTerm(state, scores, term, defectSubjects);
            return report;
        }

        static void ResetScoresForNewTerm(GameState state, int[] prevTermScores, int finishedTerm, List<int> defectSubjects)
        {
            var st = state.study;
            int n = GameCatalog.Subjects.Length;
            st.classScoreX10 = new int[n];
            st.hwScoreX10 = new int[n];
            st.projScoreX10 = new int[n];
            st.midtermScore = new int[n];
            st.finalScore = new int[n];
            st.skips = new int[n];
            st.missedWorks = new int[n];
            st.copyCount = new int[n];
            st.tutorBuffWeek = new int[n];
            st.hwSpawnedTerm = new int[n];
            st.projSpawnedTerm = new bool[n];
            st.teacherEncourageWeek = new int[n];
            st.teacherDiscountWeek = new int[n];
            st.copyTotalTerm = 0;
            st.pendingExamKind = ExamNone;
            st.preStudiedUnits.Clear();
            st.studiedUnitGuides.Clear();
            st.notedQuestions.Clear();
            st.tasks.Clear();
            st.understanding = StartMastery(state, st.aptitude, prevTermScores);

            // ปล่อยงานแก้ 0 / ร / มส / มผ เข้าคิวครบทุกวิชาที่ติด (ครั้งละไม่เกิน 3 งาน แก้เสร็จแล้วดึงงานถัดไปขึ้นมาเอง)
            RefillRemedialQueue(state);
            ClubSystem.ResetForNewTerm(state, finishedTerm + 1);
            SyncStudy(state);
        }

        static void SimulateNpcTermResult(GameState state, Student s, int term, out int gpaX100, out int totalScore, out bool clean)
        {
            int n = GameCatalog.Subjects.Length;
            var npcGrades = new string[n];
            totalScore = 0;
            clean = true;
            var rng = new Random(unchecked(state.seed * 499 + term * 12289 + s.id * 257));
            int effortShift = rng.Next(-7, 4);
            var traits = PeopleSystem.EffectiveTraitsOf(state, s);
            if (traits.Contains("diligent") || traits.Contains("planner")) effortShift += 2;
            if (traits.Contains("lazy") || traits.Contains("procrastinator")) effortShift -= 6;

            bool skipProne = traits.Contains("rule_breaker") && s.study < 50 && rng.Next(100) < 18;
            bool projMiss = traits.Contains("procrastinator") && s.study < 48 && rng.Next(100) < 15;

            var room = PeopleSystem.RoomOf(state, s);
            string track = !string.IsNullOrEmpty(s.trackId) ? s.trackId : CurriculumCatalog.DefaultTrackForRoom(s.grade, room?.number ?? 1);
            int[] hcs = CurriculumCatalog.AllHalfCredits(s.grade, track);

            for (int i = 0; i < n; i++)
            {
                int baseSubj = NpcSubjectScore(state, s, i);
                int finalSubj = Clamp(baseSubj + effortShift + rng.Next(-5, 4) - 5, 18, 94);
                totalScore += finalSubj;

                if (skipProne && i == 0) npcGrades[i] = "MS";
                else if (projMiss && i == 2) npcGrades[i] = "I";
                else npcGrades[i] = GradeOfSubject(finalSubj, 0, 12, false);

                if (npcGrades[i] == "0" || npcGrades[i] == "I" || npcGrades[i] == "MS")
                    clean = false;
            }
            gpaX100 = ComputeGpaX100(npcGrades, hcs);
        }

        public static void SimulateNpcAnnualIndex(GameState state, Student s, int grade, Random rng, out int yearlyIndex)
        {
            int t1 = grade * 2 - 1;
            int t2 = grade * 2;
            SimulateNpcTermResult(state, s, t1, out int g1, out int raw1, out bool c1);
            SimulateNpcTermResult(state, s, t2, out int g2, out int raw2, out bool c2);
            yearlyIndex = GradePromotionSystem.ComputeYearlyIndex(g1, g2, raw1 + raw2, c1 && c2);
        }

        // ---------- ข้อความผลลัพธ์และข้อมูลเพื่อนข้างโต๊ะ/ครู ----------

        public static string FormatTaskResult(GameState state, TaskResult r)
        {
            if (string.IsNullOrEmpty(r.Key)) return "";
            string subjName = string.IsNullOrEmpty(r.SubjectId) ? "" : SubjectName(r.SubjectId);
            switch (r.Key)
            {
                case "game.study.task.step_done":
                case "game.study.proj.step_saved":
                    return Loc.Format(r.Key, subjName, r.Arg1, r.Arg2);
                case "game.study.proj.ready_deadline":
                    return Loc.Format(r.Key, subjName, GameText.DayTitle(r.Arg1, r.Arg2));
                case "game.study.tutor.cooldown":
                    return Loc.Format(r.Key, Loc.Get("game.day." + r.Arg1));
                case "game.study.proj.wait_next_turn":
                case "game.teacher.hint.ok":
                case "game.teacher.grace.ok":
                case "game.teacher.grace.need_bond":
                case "game.teacher.grace.used":
                    return Loc.Format(r.Key, subjName);
                case "game.study.task.remedial_done":
                    return Loc.Format(r.Key, subjName, r.Arg1, FormatGradeHalf(r.Arg2));
                case "game.study.remedial.ms_step":
                    return Loc.Format(r.Key, subjName, r.Arg1, r.Arg2);
                case "game.study.remedial.quiz_fail":
                    return Loc.Format(r.Key, subjName, r.Arg1, r.Arg2);
                case "game.study.remedial.need_quiz":
                case "game.study.remedial.ms_wait":
                case "game.study.remedial.quiz_wait":
                    return Loc.Format(r.Key, subjName);
                case "game.study.task.done":
                case "game.study.quiz.res_right":
                case "game.study.quiz.res_wrong":
                case "game.study.proj.late_done":
                case "game.study.proj.no_money":
                case "game.study.tutor.need_snack_money":
                case "game.study.review.ok":
                case "game.study.syllabus.prepped_ok":
                case "game.teacher.clinic.ok":
                    return Loc.Format(r.Key, subjName, r.Arg1);
                case "game.study.copy.ok":
                case "game.study.tutor.ok":
                {
                    string nick = state?.world?.students != null && r.Arg2 >= 0 && r.Arg2 < state.world.students.Count
                        ? GameText.Nick(state.world.students[r.Arg2])
                        : "";
                    return Loc.Format(r.Key, nick, subjName, r.Arg1);
                }
                case "game.study.copy.caught":
                {
                    string nick = state?.world?.students != null && r.Arg1 >= 0 && r.Arg1 < state.world.students.Count
                        ? GameText.Nick(state.world.students[r.Arg1])
                        : "";
                    return Loc.Format(r.Key, nick, subjName);
                }
                default:
                    return Loc.Format(r.Key, r.Arg1);
            }
        }

        public static string FormatTaskResult(TaskResult r) => FormatTaskResult(null, r);

        /// <summary>แปลงแต้มครึ่งเกรด (2..8) เป็นข้อความเกรด เช่น 3 -> 1.5</summary>
        public static string FormatGradeHalf(int halfPoints) =>
            halfPoints <= 0 ? "0" : (halfPoints / 2.0).ToString(halfPoints % 2 == 0 ? "0" : "0.0", CultureInfo.InvariantCulture);

        public static int DaysUntilDue(StudyTask t, GameClock clock) =>
            GameClock.DateOf(t.dueWeek, t.dueDay) - clock.Date;

        public static string TaskDueText(StudyTask t, GameClock clock)
        {
            if (t.isRemedial) return Loc.Get("game.study.when.remedial");
            if (t.waitingGrade) return Loc.Get("game.study.when.waiting_grade");
            if (t.overdue) return Loc.Get("game.study.when.overdue_r");
            int days = DaysUntilDue(t, clock);
            if (days <= 0) return Loc.Get("game.study.when.today");
            if (t.dueWeek == clock.week) return Loc.Get("game.day." + t.dueDay);
            if (days < 7) return Loc.Format("game.study.when.days", days);
            return Loc.Format("game.study.when.weeks", Math.Max(1, days / 7));
        }

        public static int TaskTotalReward(StudyTask t) =>
            t.isRemedial ? 0 : t.kind == KindProject ? 10 : t.kind == KindRedo ? 2 : t.rewardScore;

        public static Relation SeatmateRelation(GameState state) => Seatmate(state);

        static int SeatZoneIndex(string zoneId) =>
            zoneId == SeatFront ? 0 : zoneId == SeatBack ? 2 : 1;

        static void EnsureZoneSeatmates(GameState state, bool markActiveKnown)
        {
            var st = state?.study;
            var w = state?.world;
            if (st == null || w?.students == null || state.relations == null || state.player == null) return;
            int roomId = w.playerRoom;
            if (roomId < 0 || roomId >= (w.rooms?.Count ?? 0)) return;

            int myId = state.player.studentId;
            bool IsValidClassmate(int id) =>
                id >= 0 && id < w.students.Count && w.students[id] != null &&
                w.students[id].room == roomId && id != myId;

            var classmates = w.students.Where(s => s != null && s.room == roomId && s.id != myId).ToList();
            if (classmates.Count == 0) return;

            bool valid = st.seatmateRoom == roomId && st.zoneSeatmates != null && st.zoneSeatmates.Length == 3 &&
                         IsValidClassmate(st.zoneSeatmates[0]) &&
                         IsValidClassmate(st.zoneSeatmates[1]) &&
                         IsValidClassmate(st.zoneSeatmates[2]) &&
                         (classmates.Count < 3 || (st.zoneSeatmates[0] != st.zoneSeatmates[1] &&
                                                   st.zoneSeatmates[1] != st.zoneSeatmates[2] &&
                                                   st.zoneSeatmates[0] != st.zoneSeatmates[2]));

            if (!valid)
            {
                int midId = -1;
                foreach (var r in state.relations)
                {
                    if (r != null && r.known && IsValidClassmate(r.student))
                    {
                        midId = r.student;
                        break;
                    }
                }
                if (midId < 0)
                    midId = (classmates.FirstOrDefault(s => s.tier >= 2) ?? classmates[0]).id;

                int FrontFit(Student s)
                {
                    var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                    bool studious = s.study >= 65 || traits.Contains("diligent") ||
                        (s.group >= 0 && s.group < CreationCatalog.Groups.Length && CreationCatalog.Groups[s.group] == "nerd");
                    bool distracting = traits.Contains("lazy") || traits.Contains("rule_breaker") || traits.Contains("chatterbox");
                    return (s.tier >= 2 ? 1000 : 0) + s.study * 2 + (studious ? 45 : 0) - (distracting ? 45 : 0);
                }

                int BackFit(Student s)
                {
                    var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                    bool studious = s.study >= 65 || traits.Contains("diligent") ||
                        (s.group >= 0 && s.group < CreationCatalog.Groups.Length && CreationCatalog.Groups[s.group] == "nerd");
                    bool distracting = traits.Contains("lazy") || traits.Contains("rule_breaker") || traits.Contains("chatterbox");
                    return (s.tier >= 2 ? 1000 : 0) + (100 - s.study) * 2 + (distracting ? 45 : 0) - (studious ? 35 : 0);
                }

                var frontPool = classmates.Where(s => s.id != midId).ToList();
                int frontId = frontPool.Count > 0
                    ? frontPool.OrderByDescending(FrontFit).ThenBy(s => s.id).First().id
                    : midId;

                var backPool = classmates.Where(s => s.id != midId && s.id != frontId).ToList();
                if (backPool.Count == 0) backPool = classmates.Where(s => s.id != frontId).ToList();
                int backId = backPool.Count > 0
                    ? backPool.OrderByDescending(BackFit).ThenBy(s => s.id).First().id
                    : midId;

                st.seatmateRoom = roomId;
                st.zoneSeatmates = new[] { frontId, midId, backId };
            }

            if (markActiveKnown && st.zoneSeatmates != null && st.zoneSeatmates.Length == 3)
            {
                int activeId = st.zoneSeatmates[SeatZoneIndex(st.seatZone)];
                var rel = PeopleSystem.FindStudentRelation(state, activeId);
                if (rel != null && !rel.known)
                {
                    rel.known = true;
                    if (rel.unlockedMask == 0) rel.unlockedMask = 11;
                }
            }
        }

        static Relation Seatmate(GameState state)
        {
            if (state?.relations == null || state.world?.students == null || state.player == null) return null;
            if (state.study != null)
            {
                EnsureZoneSeatmates(state, markActiveKnown: false);
                if (state.study.zoneSeatmates != null && state.study.zoneSeatmates.Length == 3)
                {
                    int mateId = state.study.zoneSeatmates[SeatZoneIndex(state.study.seatZone)];
                    var zoneRel = PeopleSystem.FindStudentRelation(state, mateId);
                    if (zoneRel != null) return zoneRel;
                }
            }
            foreach (var r in state.relations)
                if (r != null && r.student >= 0 && r.known && r.student < state.world.students.Count &&
                    state.world.students[r.student].room == state.world.playerRoom && r.student != state.player.studentId)
                    return r;
            return null;
        }

        public static Student SeatmateStudent(GameState state)
        {
            var r = Seatmate(state);
            return r != null && r.student >= 0 && r.student < state.world.students.Count
                ? state.world.students[r.student]
                : null;
        }

        /// <summary>ครูประจำวิชานี้ของห้องผู้เล่น (ครูแต่ละห้องต่างกันได้ และเปลี่ยนเมื่อขึ้นชั้น)</summary>
        public static Teacher TeacherOf(GameState state, string subject) =>
            TeacherOf(state, subject, state?.world?.playerRoom ?? -1);

        /// <summary>ครูประจำวิชาของห้องใดก็ได้ · ห้องที่ยังไม่ได้จัดครู (เซฟเก่าก่อนย้ายข้อมูล) ใช้ครูคนแรกของวิชานั้น</summary>
        public static Teacher TeacherOf(GameState state, string subject, int roomId)
        {
            var w = state?.world;
            if (w?.teachers == null) return null;
            int si = Array.IndexOf(GameCatalog.Subjects, subject);
            if (roomId >= 0 && roomId < (w.rooms?.Count ?? 0) && si >= 0)
            {
                var ids = w.rooms[roomId].subjectTeachers;
                if (ids != null && si < ids.Length && ids[si] >= 0 && ids[si] < w.teachers.Count) return w.teachers[ids[si]];
            }
            return w.teachers.FirstOrDefault(t => t.role == "subject" && t.subject == subject);
        }

        public static bool IsStrict(Teacher t) => t != null && t.temper == "strict";

        public static string ImpressionKey(GameState state, Teacher t)
        {
            var rel = t != null ? PeopleSystem.FindTeacherRelation(state, t.id) : null;
            if (rel == null || (!rel.known && rel.trust == GameCatalog.TeacherTrust && rel.respect == GameCatalog.TeacherTrust))
                return "game.study.impression.unknown";
            int lv = TeacherBondLevel(rel);
            if (lv >= 4) return "game.study.impression.protege";
            if (lv == 3) return "game.study.impression.favored";
            if (lv == 2) return "game.study.impression.like";
            if (lv == 0) return "game.study.impression.dislike";
            return "game.study.impression.neutral";
        }

        public static string SubjectName(string id) => Loc.Get("game.subject." + id);

        public static string SubjectName(GameState state, int subjectIndex) =>
            CurriculumCatalog.DisplaySubjectName(CurrentGrade(state), CurriculumCatalog.EffectiveTrack(state), subjectIndex);

        public static string SubjectEmoji(string id)
        {
            switch (id)
            {
                case "thai": return "✍️";
                case "math": return "🧮";
                case "science": return "🔬";
                case "social": return "🌏";
                case "english": return "🔤";
                case "health": return "🏀";
                case "arts": return "🎨";
                case "career": return "🛠️";
                default: return "📘";
            }
        }

        public static string TaskEmoji(string kind)
        {
            switch (kind)
            {
                case KindProject: return "🗂️";
                case KindRedo: return "🩹";
                default: return "📝";
            }
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
