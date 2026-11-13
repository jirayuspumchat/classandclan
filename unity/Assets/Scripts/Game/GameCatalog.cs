namespace ClassAndClan.Game
{
    /// <summary>
    /// ตารางตายตัวของสมองเกม · ตัวเลขที่มี 💡 Claude ตั้งเอง ยังไม่ได้ปรับสมดุล รอผู้ออกแบบยืนยัน
    /// ที่มาของแต่ละตารางเขียนกำกับไว้ทีละตาราง
    /// </summary>
    public static class GameCatalog
    {
        // ---------- ขนาดโรงเรียน (E-school-world #23 · 90 ห้อง ราว 3,600 คน) ----------
        public const int Grades = 6;
        // ❓ ผู้ออกแบบสั่งห้อง 15 = EP และห้อง 16 = STEM (2026-11-13) จึงเป็น 16 ห้องต่อชั้น 96 ห้อง
        //    แต่เอกสารการเมืองยังใช้ 90 ห้อง 90 ที่นั่ง เส้น 46 รอผู้ออกแบบยืนยัน · เปลี่ยนเลขนี้ที่เดียวพอ
        public const int RoomsPerGrade = 16;
        public const int RegularRooms = 14;          // ห้อง 1–14 เรียงจากเก่งไปอ่อน (ห้อง 1 เก่งสุด)
        public const int EpRoom = 15, StemRoom = 16;  // English Program · STEM
        public const int StudentsPerRoom = 40;     // 💡 F-politics ใช้ "~40 เสียง" ต่อห้อง

        public static string RoomKind(int number) => number == EpRoom ? "ep" : number == StemRoom ? "stem" : "regular";

        /// <summary>💡 ความสามารถด้านเรียนเฉลี่ยของนักเรียนแต่ละห้อง: ห้อง 1 ราว 72 ลดลงทีละ 2.2 ถึงห้อง 14 · EP 64 · STEM 86</summary>
        public static double RoomStudyMean(int number) =>
            number == StemRoom ? 86 : number == EpRoom ? 64 : 72 - (number - 1) * 2.2;

        /// <summary>💡 ตัวคูณสัดส่วนฐานะ (จนมาก → รวยมาก) ของห้องพิเศษ ค่าเรียนแพงทำให้ห้อง EP มีเด็กบ้านรวยมากกว่า</summary>
        public static double[] RoomWealthTilt(int number) =>
            number == EpRoom ? new[] { 0.1, 0.4, 1.0, 2.2, 3.5 } :
            number == StemRoom ? new[] { 0.5, 0.8, 1.0, 1.3, 1.5 } : null;

        // ---------- จัดห้องเรียนตอนเริ่มเกม (ผู้ออกแบบเสนอ 2026-11-13 · ตัวเลข 💡) ----------
        public const int QuizPerSubject = 3, QuizSetsPerSubject = 20;
        /// <summary>ลำดับวิชาในแบบทดสอบวัดระดับ ตามที่ผู้ออกแบบเรียง</summary>
        public static readonly string[] QuizSubjects = { "thai", "science", "english", "social", "math" };
        public const double SpecialRoomChance = 0.02;   // สุ่มห้อง: ห้อง EP และห้อง STEM ห้องละ 2 ใน 100
        public const int SpecialRandomMinWealth = 4;    // สุ่มได้ห้องพิเศษเฉพาะบ้านฐานะรวยขึ้นไป
        public const int SpecialChooseMinWealth = 2;    // เลือกห้องพิเศษจากผลสอบได้ ถ้าบ้านไม่ได้จนมาก
        public const int SpecialOfferScore = 13;        // สอบได้ตั้งแต่ 13 จาก 15 ข้อ เลือกห้อง EP และ STEM ได้
        public const int EpAllowanceCut = 40, StemAllowanceCut = 25; // ค่าเรียนห้องพิเศษ ค่าขนมลดลงกี่เปอร์เซ็นต์

        public static int AllowanceCut(string kind) => kind == "ep" ? EpAllowanceCut : kind == "stem" ? StemAllowanceCut : 0;
        public const int Colors = 5;                // คณะสี 5 สี (E #27)

        // ---------- ผู้เล่น ----------
        public static readonly string[] Skills = { "speech", "leadership", "sports", "arts", "cunning" }; // B-player #7
        public const int ReputationGroups = 7;      // 6 กลุ่มนักเรียน (CreationCatalog.Groups) + ครู (D-social #21)
        public const int TeacherGroup = 6;

        /// <summary>พลังงานต่อเทิร์น จันทร์ พุธ ศุกร์ (A-core-time ✅ ตัวเลข 💡)</summary>
        public static readonly int[] EnergyByDay = { 50, 50, 70 };
        public const int SleepyEnergy = -10, HyperEnergy = 10; // นิสัยขี้เซาและไฮเปอร์ (B-player #8)

        // 💡 ค่าตั้งต้นของผู้เล่น: นักเรียน ม.1 ที่เพิ่งเข้าโรงเรียน ยังไม่มีใครรู้จัก คะแนนความประพฤติเต็ม
        public const int StartStudy = 50, StartHappiness = 60, StartHealth = 70, StartRecognition = 5, StartConduct = 100;
        public const int StartSkill = 10;
        // 💡 ชื่อเสียงรายกลุ่มตั้งต้น = 40 + 4 × แต้มที่แบ่งให้กลุ่มนั้นในหน้าสร้างตัวละคร (0–10 แต้ม → 40–80)
        public const int ReputationBase = 40, ReputationPerPoint = 4, TeacherReputation = 50;

        // ---------- สัดส่วนนักเรียน 💡 (school-settings ส่วนที่ 4 เลื่อนค่าเหล่านี้ทีละจุดร้อยละ) ----------
        /// <summary>ฐานะ 1–5 (จนมาก จน ปานกลาง รวย รวยมาก) รวม 100</summary>
        public static readonly int[] WealthShares = { 10, 25, 40, 18, 7 };
        /// <summary>เรียงตาม CreationCatalog.Groups: เนิร์ด เกรียน กีฬา ศิลป์ กิจกรรม ธรรมดา · รวม 100</summary>
        public static readonly int[] GroupShares = { 15, 13, 15, 12, 10, 35 };

        /// <summary>
        /// กลุ่มนักเรียนเอียงไปทางไหนบน 3 แกน (เสรีภาพ กิจกรรม เท่าเทียม)
        /// ค่าเดียวกับ GroupWeights ใน CreationRules ที่ใช้คำนวณอุดมการณ์ของผู้เล่น
        /// </summary>
        public static readonly float[][] GroupLean =
        {
            new[] { -0.3f, -1f, 0f },
            new[] { 1f, 0.3f, 0.2f },
            new[] { 0f, 1f, -0.2f },
            new[] { 0.6f, 0.6f, 0.3f },
            new[] { 0.2f, 0.8f, 0.4f },
            new[] { 0f, 0f, 0f },
        };

        // ---------- พรรค (ชื่อและสีชั่วคราว #212 #213 · จุดยืนเดียวกับพรรค A B C ใน CreationRules) ----------
        public sealed class PartyDef
        {
            public readonly string Id, Color;
            public readonly float Liberty, Activity, Equality;
            public PartyDef(string id, string color, float lib, float act, float eq)
            { Id = id; Color = color; Liberty = lib; Activity = act; Equality = eq; }
        }

        public static readonly PartyDef[] Parties =
        {
            new PartyDef("saotong", "#3B82F6", -0.6f, -0.5f, -0.6f),     // พรรคเสาธง = พรรค A
            new PartyDef("langhong", "#EC4899", 0.7f, 0.6f, 0.3f),       // พรรคหลังห้อง = พรรค B
            new PartyDef("hongsamut", "#8B5CF6", 0.2f, -0.3f, 0.8f),     // พรรคห้องสมุด = พรรค C
        };

        /// <summary>💡 โอกาสที่นักเรียน ม.2–ม.6 เป็นสมาชิกพรรคอยู่แล้วตอนเปิดเทอม (ยิ่งชั้นสูงยิ่งมาก)</summary>
        public static readonly float[] MemberChanceByGrade = { 0f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f };
        /// <summary>💡 ระยะห่างบน 3 แกน (−100..100) ที่ใกล้พอจะเข้าพรรค</summary>
        public const int JoinDistance = 110;
        /// <summary>💡 ที่นั่งอิสระปีที่แล้ว และโอกาสต่อเทิร์นที่เด็ก ม.1 เข้าพรรคช่วงพรรคเปิดรับสมาชิก (สัปดาห์ 2–3)</summary>
        public const int IndependentSeatsMin = 6, IndependentSeatsMax = 14;
        public const float RecruitChancePerTurn = 0.05f;
        public const int RecruitFromWeek = 2, RecruitToWeek = 3;

        // ---------- แรงจูงใจ 12 อย่าง (npc-mind ✅) ----------
        public static readonly string[] Motives =
            { "power", "ideology", "justice", "kin", "gain", "fame", "future", "family", "heart", "revenge", "thrill", "flow" };

        // ---------- ครู (E-school-world #24) ----------
        /// <summary>8 กลุ่มสาระของหลักสูตรแกนกลาง ใช้เป็นวิชาของ ม.1 (vertical-slice ส่วนที่ 9 ข้อ 3 ยังรอยืนยัน)</summary>
        public static readonly string[] Subjects = { "thai", "math", "science", "social", "english", "health", "arts", "career" };
        public static readonly string[] Tempers = { "kind", "strict", "lazy", "idealist", "fresh", "retiring" };
        /// <summary>ครูที่มีชื่อและบทบาทนอกจากครูประจำวิชา (โครงอำนาจของผู้ใหญ่ ✅)</summary>
        public static readonly string[] TeacherRoles =
        {
            "director", "deputy_academic", "deputy_personnel", "deputy_budget", "deputy_general",
            "council_advisor", "discipline", "guidance", "cafeteria", "facilities", "finance",
        };
        /// <summary>💡 สัดส่วนครูกลุ่มหัวก้าวหน้า (โรงเรียนสาธิต +10 จุดร้อยละ)</summary>
        public const int ProgressiveShare = 40;

        // ---------- รุ่นพี่และเพื่อนสนิท ----------
        public const int DeepClassmates = 8;        // vertical-slice: ลึก 8 คน
        public const int KnownAtStart = 2;          // 💡 คนที่รู้จักตั้งแต่วันแรก (คนนั่งข้างกับเพื่อนอีก 1 คน)
        public const int RelationStart = 10, RelationSameGroup = 10, TeacherTrust = 50; // 💡

        // ---------- อาคาร ----------
        public const int BuildingDecayPerWeek = 1;  // 💡 ค่าสภาพลดทุกวันจันทร์ (E #29 "เสื่อมลงเรื่อยๆ")

        // ---------- ปฏิทิน Slice (A-core-time #2 · vertical-slice ส่วนที่ 3) ----------
        public sealed class CalendarDay
        {
            public readonly int Week, Day;
            public readonly string Id;
            public readonly bool Milestone;        // นับถอยหลังบนการ์ดวันนี้
            public CalendarDay(int week, int day, string id, bool milestone) { Week = week; Day = day; Id = id; Milestone = milestone; }
        }

        public static readonly CalendarDay[] Calendar =
        {
            new CalendarDay(1, 0, "term_open", false),
            new CalendarDay(2, 0, "recruiting", false),
            new CalendarDay(3, 0, "candidacy", false),
            new CalendarDay(5, 1, "wai_khru", false),     // 💡 วันพฤหัส อยู่ในเทิร์นพุธ
            new CalendarDay(6, 1, "election", true),      // 💡 วันพุธ ตามจอ R13-Turn (ศุกร์สัปดาห์ 4 "อีก 12 วัน")
            new CalendarDay(7, 0, "speaker_vote", true),
            new CalendarDay(8, 0, "president_vote", true),
        };
    }
}
