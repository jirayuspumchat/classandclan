using System.Globalization;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>แปลงข้อมูลเกมเป็นข้อความในภาษาปัจจุบัน · ชื่อ NPC ใช้ตัวไทยเมื่อเล่นภาษาไทย นอกนั้นใช้ตัวโรมัน</summary>
    public static class GameText
    {
        public static string Measurements(CharacterData c) =>
            Loc.Get("cc.sum.height") + " " + Loc.Format("cc.height.cm", c.HeightCm) + "   " +
            Loc.Get("cc.sum.weight") + " " + Loc.Format("cc.weight.kg", c.WeightKg);

        static bool Thai => Loc.Current == "th";

        /// <summary>
        /// บอกวันสิ้นสุดด้วยชื่อวัน ไม่ใช้คำว่าเทิร์น (#202): "ถึงวันศุกร์นี้" · "ถึงวันพุธหน้า" · "อีก 9 วัน" · "ถึงวันนี้"
        /// by = true ใช้รูป "ภายใน…" สำหรับกำหนดส่งหรือคำสัญญา
        /// </summary>
        public static string UntilDay(GameClock clock, int untilTurn, bool by = false)
        {
            string mode = by ? "game.by." : "game.until.";
            if (clock == null) return "";
            int nowTurn = clock.Turn;
            if (untilTurn <= nowTurn) return Loc.Get(mode + "today");
            int week = untilTurn / 3 + 1, day = untilTurn % 3;
            string dayName = Loc.Get("game.day." + day);
            if (week == clock.week) return Loc.Format(mode + "this", dayName);
            if (week == clock.week + 1) return Loc.Format(mode + "next", dayName);
            int days = GameClock.DateOf(week, day) - GameClock.DateOf(clock.week, clock.day);
            return Loc.Format(mode + "days", days);
        }

        public static string Nick(Student s) => Thai ? s.nickTh : s.nickEn;

        public static string First(Student s) => Thai ? s.firstTh : s.firstEn;

        public static string FullName(Student s) => (Thai ? s.firstTh + " " + s.lastTh : s.firstEn + " " + s.lastEn).Trim();

        public static string TeacherName(Teacher t) => Loc.Format("game.teacher", Thai ? t.firstTh : t.firstEn);

        /// <summary>ชื่อพรรคจากโลกของเซฟนี้ รวมพรรคที่ผู้เล่นหรือ NPC ตั้งเอง</summary>
        public static string Party(GameState state, int index) =>
            state?.world?.parties != null && index >= 0 && index < state.world.parties.Count
                ? StudentCouncilSystem.PartyName(state, index) : Party(index);

        public static string Party(int index) =>
            index >= 0 && index < GameCatalog.Parties.Length ? Loc.Get("game.party." + GameCatalog.Parties[index].Id) : "";

        /// <summary>{0} = ชั้นแบบไทย (1) · {1} = เลขห้อง · {2} = ชั้นแบบสากล (7)</summary>
        public static string RoomLabel(Room r) => RoomLabel(r.grade, r.number);

        /// <summary>ห้อง EP และห้อง STEM มีชื่อโครงการต่อท้าย เช่น ม.1/15 EP</summary>
        public static string RoomLabel(int grade, int number)
        {
            string label = Loc.Format("game.room", grade, number, grade + 6);
            string kind = GameCatalog.RoomKind(number);
            return kind == "regular" ? label : label + " " + Loc.Get("game.program." + kind);
        }

        public static string DayTitle(int week, int day) => Loc.Format("game.day_title", Loc.Get("game.day." + day), week);

        public static string Number(int n) => n.ToString("#,0", CultureInfo.InvariantCulture);

        public static string Feed(GameState state, FeedEntry entry) =>
            Loc.Format(entry.key, entry.args.Select(a => Resolve(state, a)).ToArray<object>());

        /// <summary>
        /// s: ชื่อเล่นนักเรียน · f: ชื่อเต็มนักเรียน · t: ครู · p: พรรค · g: กลุ่มนักเรียน · r: ห้อง
        /// k: คีย์ข้อความ · n: ตัวเลข · u: ชื่อหน่วยเรียน · w: ประเด็นสำคัญของหน่วยเรียน · q: โจทย์พร้อมคำตอบที่จดจากคาบ · อย่างอื่นใช้ตามที่เขียน
        /// </summary>
        static string Resolve(GameState state, string arg)
        {
            if (string.IsNullOrEmpty(arg) || arg.Length < 2 || arg[1] != ':') return arg ?? "";
            string rest = arg.Substring(2);
            var w = state.world;
            int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i);
            switch (arg[0])
            {
                case 's': return i >= 0 && i < w.students.Count ? Nick(w.students[i]) : "";
                case 'f': return i >= 0 && i < w.students.Count ? FullName(w.students[i]) : "";
                case 't': return i >= 0 && i < w.teachers.Count ? TeacherName(w.teachers[i]) : "";
                case 'p': return Party(i);
                case 'g': return i >= 0 && i < CreationCatalog.Groups.Length ? Loc.Get("cc.group." + CreationCatalog.Groups[i]) : "";
                case 'r': return i >= 0 && i < w.rooms.Count ? RoomLabel(w.rooms[i]) : "";
                case 'k': return Loc.Get(rest);
                case 'n': return Number(i);
                case 'u': return CurriculumCatalog.FindById(rest)?.LocalizedTitle ?? "";
                case 'w': return StudyPlan.UnitKeyPoint(CurriculumCatalog.FindById(rest));
                case 'q': return StudyPlan.NoteText(rest);
                default: return arg;
            }
        }

        /// <summary>นับถอยหลังถึงสิ่งที่ใกล้สุดระหว่างหมุดหมายประจำปีกับงานโรงเรียน</summary>
        public static string Countdown(GameState state)
        {
            var next = TurnEngine.NextMilestone(state.clock, out int mDays);
            var ev = SchoolEventSystem.NextStage(state, out int eDays);
            if (ev == null || (next != null && mDays <= eDays)) return Countdown(state.clock);
            string name = Loc.Get("game.sev.title." + ev.Id);
            if (eDays == 0) return Loc.Format("game.countdown.today", name);
            if (eDays >= 14) return Loc.Format("game.countdown.weeks", eDays / 7, name);
            return Loc.Format("game.countdown.days", eDays, name);
        }

        /// <summary>บรรทัดใต้ชื่อวัน: นับถอยหลังถึงหมุดหมายถัดไป · ผ่านหมดแล้วคืนค่าว่าง</summary>
        public static string Countdown(GameClock clock)
        {
            var next = TurnEngine.NextMilestone(clock, out int days);
            if (next == null) return "";
            string name = Loc.Get("game.milestone." + next.Id);
            if (days == 0) return Loc.Format("game.countdown.today", name);
            if (days >= 14) return Loc.Format("game.countdown.weeks", days / 7, name);
            return Loc.Format("game.countdown.days", days, name);
        }
    }
}
