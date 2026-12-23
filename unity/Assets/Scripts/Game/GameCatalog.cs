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
        // ผู้ออกแบบยืนยัน 15 ห้องต่อชั้น 90 ห้อง (2026-11-14) ห้อง EP และ STEM อยู่ใน 15 ห้องนี้
        public const int RoomsPerGrade = 15;
        public const int RegularRooms = 13;          // ห้อง 1–13 เรียงจากเก่งไปอ่อน (ห้อง 1 เก่งสุด)
        public const int EpRoom = 14, StemRoom = 15;  // English Program · STEM
        public const int StudentsPerRoom = 40;     // 💡 F-politics ใช้ "~40 เสียง" ต่อห้อง

        public static string RoomKind(int number) => number == EpRoom ? "ep" : number == StemRoom ? "stem" : "regular";

        /// <summary>💡 ความสามารถด้านเรียนเฉลี่ยของนักเรียนแต่ละห้อง: ห้อง 1 ราว 72 ลดลงทีละ 2.2 ถึงห้อง 13 · EP 64 · STEM 86</summary>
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

        /// <summary>ฐานพลังงานหลัก (แรงกายและเวลาว่าง) ต่อเทิร์น จันทร์ พุธ ศุกร์ · ไม่หักค่าคาบเรียนล่วงหน้าแล้ว</summary>
        public static readonly int[] EnergyByDay = { 40, 40, 65 };
        public const int SleepyEnergy = -8, HyperEnergy = 8; // นิสัยขี้เซาและไฮเปอร์
        public const int SportyEnergy = 5, HealthNutEnergy = 5, LazyEnergy = -5;
        public const int PhysicalTraitCap = 10;         // ขอบเขตผลรวมนิสัยต่อพลังงานหลัก (-10..+10)
        public const int MaxClassEnergyBonus = 12;      // โบนัสพลังงานหลักสูงสุดต่อเทิร์นจากการฟุบหลับ/โดดคาบ

        /// <summary>ฐานพลังงานการเรียน (แรงสมองและสมาธิ) ต่อเทิร์น และเพดานต่ำสุด (บีบให้ผู้เล่นต้องเลือกโฟกัสวิชา ไม่ปั๊มครบทุกวิชาพร้อมกัน)</summary>
        // v4.5: ฐาน 16 ให้เรียนตามน้ำครบ 6 คาบ (12📘) แล้วยังเหลือแต้มทำการบ้านได้อย่างน้อย 1 ชิ้น
        public const int BaseStudyEnergy = 16;
        public const int MinStudyEnergyMax = 4;
        public const int StudyTraitStep = 2, StudyTraitStrongStep = 3;   // นิสัยสายขยัน/หัวไว/วางแผน/หนอนหนังสือ +3 · นิสัยอื่นที่ช่วยเรียน +2
        public const int StudyTraitMinCap = 4, StudyTraitMaxCap = 7;     // เพดานผลรวมนิสัย -4..+7
        public const int SeatFrontStudyBonus = 2, SeatBackStudyPenalty = 2;
        public const int StudyEnvMin = -3, StudyEnvMax = 5;              // ที่นั่ง + เพื่อนข้างโต๊ะ + ห้องเรียน รวมกันอยู่ในช่วงนี้
        /// <summary>โบนัสเด็กเก่งตามความเข้าใจเฉลี่ย: เกณฑ์ (55, 65, 75, 85) ได้ (+1, +3, +4, +6)</summary>
        public static readonly int[] MasteryStudyAt = { 55, 65, 75, 85 };
        public static readonly int[] MasteryStudyBonus = { 1, 3, 4, 6 };
        public const int MbtiStudyCap = 2;                               // สายวางแผน J +1 · สายวิเคราะห์ N หรือ T +1

        // ---------- ราคางานในหมวด "งานของคุณ" (v4.5) ----------
        public const int HomeworkStudyCost = 3, HomeworkMainCost = 7;   // วิชาถนัด ⭐ เหลือ 2📘 · ตัวท็อป 🌟 เหลือ 1📘
        public const int RedoStudyCost = 4, RedoMainCost = 8;
        public const int RemedialQueueSize = 3;                          // งานแก้ 0/ร/มส/มผ ที่ปล่อยเข้าคิวพร้อมกันสูงสุด
        public const int RemedialZeroStudyCost = 4, RemedialZeroMainCost = 8;     // สอบซ่อม 2 ข้อ ต่อครั้ง
        public const int RemedialIncompleteStudyCost = 5, RemedialIncompleteMainCost = 10; // ส่งชิ้นงานซ่อมแก้ ร
        public const int RemedialMsMainCost = 8;                          // เรียนชดเชยแก้ มส ต่อขั้น (2 ขั้น ใช้ ⚡ เท่านั้น)
        public const int RemedialActivityMainCost = 10;                   // จิตอาสาซ่อมกิจกรรมแก้ มผ (ใช้ ⚡ เท่านั้น)
        public const int RemedialTutorMoneyCost = 60;                     // จ่ายค่าติวเข้มแทนแรงสมองในรอบซ่อมฉุกเฉิน
        public const int MaxRepeatPerStage = 2;                           // ซ้ำชั้นเดิมได้สูงสุดกี่ครั้งก่อนครูอนุโลมให้ผ่าน
        public const int ClearanceWindowTurns = 6;                        // รอบซ่อมฉุกเฉินก่อนอนุมัติจบ ม.3 และ ม.6 (2 สัปดาห์)

        // ---------- ระบบชุมนุม (90 ชุมนุม · 17 คาบต่อเทอม · เกณฑ์ 80% = 14 คาบ · 8 เหตุการณ์ต่อเทอม) ----------
        public const int ClubSessionsPerTerm = 17;                        // งด W1 (ลงทะเบียน/ปฐมนิเทศ), W10 (กลางภาค), W20 (ปลายภาค)
        public const int ClubPassMinSessions = 14;                        // >= 80% ของ 17 คาบ (ขาดได้สูงสุด 3 ครั้ง ต่ำกว่านี้ = มผ)
        public const int ClubEventsPerTerm = 8;                           // สุ่ม 8 จาก 17 วันจันทร์ที่มีคาบชุมนุม เป็นสัปดาห์ที่มีเหตุการณ์ (16 ครั้งต่อปี)
        public const int ClubCheckInStudyCost = 1;                        // เช็กชื่อวันจันทร์ (ทั้งปกติและสัปดาห์ที่มีเหตุการณ์) ใช้ 1📘
        public const int ClubExtraEffortStudyCost = 1;                    // ตัวเลือกทุ่มเต็มที่ในเหตุการณ์ใช้ 📘 เพิ่มอีก 1
        public const int ClubStartBond = 30;                              // ความผูกพันกับชุมนุมตั้งต้น (0–100)
        public const int ClubPreviewSeconds = 5;                          // เวลาสำรวจชุมนุมก่อนเปิดลงทะเบียน (เริ่มเองเมื่อครบ)
        public const int ClubRegistrationSeconds = 30;                    // จับเวลาเลือกชุมนุมแบบสด 30 วินาที
        public const int ClubMinMembers = 10;                             // ต่ำกว่านี้ถือว่าคนน้อยเกินและยุบชุมนุมในปีนั้น
        public const int ClubMaxOverrideSeats = 3;                        // ขยายโควตาพิเศษเพิ่มได้สูงสุดต่อชุมนุม
        public const int ClubWaitlistLastWeek = 9;                        // รายชื่อสำรองเช็กทุกวันจันทร์ W2–W9 เทอม 1 แล้วหมดอายุก่อนสอบกลางภาค

        // ---------- เหตุการณ์ในห้องเรียนแบบโต้ตอบ (v4.5) ----------
        public const int ClassEventChance = 30;      // โอกาสเกิดต่อเทิร์น (%) เมื่อพ้นคูลดาวน์
        public const int ClassEventCooldownTurns = 0; // ไม่บังคับเว้นเทิร์น (ผู้ออกแบบสั่ง 2026-12-23) เรื่องเดิมห้ามซ้ำใน ClassEventRepeatTurns
        public const int ClassEventRepeatTurns = 4;   // เหตุการณ์ในห้องเรียนเรื่องเดิมเกิดซ้ำได้หลังกี่เทิร์น
        public const int ClassRareChance = 6;        // โอกาสเริ่มเหตุการณ์ต่อเนื่องกับเพื่อนคนสำคัญ (%)

        // ---------- โครงสร้างเทอม 4 หมวดคะแนนเต็ม 100 (รีเซ็ต 0 ทุกเทอม) ตารางคาบ และค่าลอก/ติว/ทบทวน ----------
        public const int TermWeeks = 20;                // 1 ภาคเรียน = 20 สัปดาห์ (60 เทิร์น)
        public const int MidtermWeekInTerm = 10;        // สอบกลางภาคสัปดาห์ที่ 10 ของเทอม (20 คะแนน)
        public const int CapClassScore = 20;            // หมวด 1: คะแนนเข้าเรียนและในคาบเต็ม 20
        public const int CapHomeworkScore = 30;         // หมวด 2: การบ้านและสอบย่อยเต็ม 30
        public const int CapProjectScore = 10;          // หมวด 3: โครงงาน/ชิ้นงานเต็ม 10
        public const int CapMidtermScore = 20;          // หมวด 4ก: สอบกลางภาคเต็ม 20
        public const int CapFinalScore = 20;            // หมวด 4ข: สอบปลายภาคเต็ม 20

        /// <summary>บิตวันเรียนของแต่ละวิชาใน Subjects (bit0=จันทร์, bit1=พุธ, bit2=ศุกร์): หลัก4=7, สังคม=3, พละ=4, ศิลปะ=2, การงาน=1</summary>
        public static readonly int[] SubjectDayMasks = { 7, 7, 7, 3, 7, 4, 2, 1 };
        /// <summary>หน่วยกิตคูณสองฐาน ม.ต้น (3 = 1.5 นก., 4 = 2.0 นก., 2 = 1.0 นก. รวม 22 = 11.0 หน่วยกิต · ม.ปลายใช้ CurriculumCatalog ตามสาย)</summary>
        public static readonly int[] SubjectHalfCredits = { 3, 3, 3, 4, 3, 2, 2, 2 };
        public static readonly string[] QuizHomeworkSubjects = { "thai", "math", "science", "english" };

        // ---------- สัดส่วน 100 คะแนนและระบบใหม่ v4 ----------
        public const int HomeworkPerSubjectPerTerm = 5; // 5 ชิ้น × 6 คะแนน = เต็ม 30 คะแนนพอดีทุกวิชา
        public const int HomeworkFullPointsX10 = 60;    // 6.0 คะแนน
        public const int HomeworkWrongPointsX10 = 20;   // 2.0 คะแนนเมื่อทำเองแต่ตอบผิด
        public const int HomeworkRedoPointsX10 = 20;    // กู้เพิ่มอีก 2.0 คะแนนเมื่อส่งงานซ่อม
        public const int PreStudyStudyCost = 3, PreStudyMainCost = 6;
        public const int ExamFocusBaseTokens = 3;       // แต้มสมาธิในห้องสอบ 🧠
        public const int TeacherClinicMainCost = 6, TeacherClinicStudyCost = 2;
        public const int TeacherBondAcquainted = 50, TeacherBondFavored = 65, TeacherBondProtege = 80;
        public const int TeacherDaysAcquainted = 3, TeacherDaysFavored = 6, TeacherDaysProtege = 10;
        public const int MaxStrongAptitudes = 4, MaxMasteryAptitudes = 2;

        // v4.5: ลอกการบ้านและขอเพื่อนติวง่ายขึ้นราว 25%
        public const int CopyHomeworkEnergyCost = 3;    // ขอลอกการบ้านเพื่อนใช้ 3⚡ (0📘) แลกเสียความนับถือและความเข้าใจลด
        public const int CopyMinClose = 18, CopyStrictMinClose = 34, CopyMinRespect = 15, CopyFriendMinStudy = 26;
        public const int CopyCatchPct = 75;             // โอกาสโดนจับได้เหลือ 75% ของสูตรเดิม
        public const int TutorMainEnergyCost = 6, TutorStudyEnergyCost = 2, RoomTutorMainEnergyCost = 3, RoomTutorStudyEnergyCost = 1; // ติวส่วนตัวใช้ 6 กับ 2 และค่าขนม · ติวกับคนที่อยู่ในห้องใช้ 3 กับ 1 แต่เลือกวิชาไม่ได้
        public const int TutorCooldownTurns = 2;        // ให้เพื่อนคนเดิมติววิชาเดิมซ้ำต้องรอ 2 รอบ (ติวจันทร์ ติวอีกได้ศุกร์) ผู้ออกแบบเลือก 2026-12-02
        public const int TutorMinClose = 18, TutorFreeMinClose = 42, TutorSnackMoneyCost = 25, TutorMinGap = 4, TutorFriendStrongAt = 55;
        public const int ExamReviewStudyCost = 4, ExamReviewMainCost = 8;   // ทบทวนบทเรียนช่วงสัปดาห์ก่อนสอบ (W9, W19)
        public const int ProjectResourceMoneyCost = 40, ProjectResourceStudyCost = 4, ProjectRushStudyCost = 3;

        // 💡 ค่าตั้งต้นของผู้เล่น: นักเรียน ม.1 ที่เพิ่งเข้าโรงเรียน ยังไม่มีใครรู้จัก คะแนนความประพฤติเต็ม
        public const int StartStudy = 46, StartHappiness = 60, StartHealth = 70, StartRecognition = 5, StartConduct = 100;
        public const int StartSkill = 10;
        // 💡 ชื่อเสียงรายกลุ่มตั้งต้น = 40 + 4 × แต้มที่แบ่งให้กลุ่มนั้นในหน้าสร้างตัวละคร (0–10 แต้ม → 40–80)
        public const int ReputationBase = 40, ReputationPerPoint = 4, TeacherReputation = 50;

        // ---------- การลดลงของ 4 สถานะหลักและเกณฑ์ผลกระทบต่อพลังงานคู่ ----------
        public const int StatHighAt = 75;               // สูงตั้งแต่ค่านี้ได้โบนัสพลังงานตามสาย (สุขภาพ → ⚡, ความสุข → 📘)
        public const int StatWarnBelow = 35;            // ต่ำกว่านี้เริ่มส่งผล + เตือนสีส้ม
        public const int StatCritBelow = 20;            // ต่ำกว่านี้เข้าขั้นวิกฤต + ส่งผลหนักขึ้น + เตือนสีแดง
        public const int MinEnergyMax = 10;             // เพดานพลังงานหลักต่ำสุดแม้โดนหักหลายด้านพร้อมกัน

        public const int StudyDecayPerTurn = 2;
        public const int HappinessDecayPerTurn = 2;
        public const int PopularityDecayPerTurn = 1;    // ลดต่อกลุ่มนักเรียนเฉพาะส่วนที่เกินฐานคนทั่วไป
        public const int HealthDecayPerTurn = 0;        // ปิดการลดอัตโนมัติไว้ก่อน รอระบบฟื้นฟูสุขภาพในอัปเดตถัดไป
        public const int NaturalStatFloor = 40;         // พื้นสมดุลตามธรรมชาติเมื่อไม่มีปัจจัยลบกดทับ

        // ---------- สมดุลความสุข (ผู้ออกแบบสั่งปรับ 2026-12-02 ให้ไม่ค้างเพดาน 100 และไม่ทรุดถึง 0 จากการปล่อยเฉย ๆ) ----------
        // 1. ยิ่งสูงยิ่งลดเร็ว: ค่าลดต่อรอบตามช่วง (ต่ำกว่า 50 · 50-64 · 65-79 · 80-89 · 90 ขึ้นไป)
        public static readonly int[] HappinessDecayBandAt = { 50, 65, 80, 90 };
        public static readonly int[] HappinessDecayByBand = { 1, 2, 4, 7, 10 };
        // 2. ได้น้อยลงเมื่อสูง: ค่าบวกทุกทางได้ตามเปอร์เซ็นต์นี้เมื่อความสุขถึงเกณฑ์
        public const int HappinessGainSoftAt = 70, HappinessGainSoftPct = 50;
        public const int HappinessGainHardAt = 85, HappinessGainHardPct = 30;
        public const int HappinessGainLowBelow = 35, HappinessGainLowPct = 150; // ยิ่งต่ำยิ่งเติมง่าย ไม่ติดหล่มเมื่อเริ่มกลับมาดูแลตัวเอง
        // 3. คุยหลายครั้งในรอบเดียว: ครั้งแรกได้เต็ม ครั้งที่สองได้ครึ่ง ครั้งถัดไปได้ +1 เสมอ · ออร่าความสุขสูงช่วยผลตอบรับ +2
        public const int TalkHapSecondPct = 50;
        public const int TalkHapRepeatGain = 1;
        public const int TalkHighHappinessReactionBonus = 2;
        // 4. แรงกดดันตามจังหวะเรียน: 2 สัปดาห์ก่อนและสัปดาห์สอบ · งานค้างหลายชิ้น · งานเลยกำหนด
        public const int ExamCrunchHapDrain = 2;
        public const int TaskBacklogHapAt = 3, TaskBacklogHapDrain = 1;
        // 5. ปล่อยเฉย ๆ ไม่ทรุดถึง 0: ค่าลดรายรอบทั้งหมดหยุดที่ 15 (เหตุการณ์หรือคุยพลาดยังกดต่ำกว่านี้ได้)
        public const int IsolationHapDrainWarn = 1, IsolationHapDrainBurnout = 2;
        public const int PassiveHapDrainFloor = 15;
        public const int LowHappinessRebound = 2;        // ต่ำกว่าพื้น 15 ค่อย ๆ ตั้งหลักได้เองเทิร์นละ 2 (ไม่เกิน 15) ไม่ค้างที่ 0
        public const int FreeGreetsPerTurn = 2;         // ทักคนแปลกหน้าฟรีได้กี่คนแรกต่อเทิร์น

        // สุขภาพกาย + ความเหนื่อยล้า → พลังงานหลัก (⚡)
        public const int HighHealthEnergyBonus = 5;
        public const int LowHealthEnergyPenalty = 10, CritHealthEnergyPenalty = 20;
        public const int FatigueMainEnergyAt = 70, FatigueMainEnergyPenalty = 6;

        // สุขภาพใจ + ความเหนื่อยล้า → พลังงานการเรียน (📘)
        public const int HighHappinessStudyBonus = 4;
        public const int LowHappinessStudyPenalty = 5, CritHappinessStudyPenalty = 10;
        public const int CritHealthStudyPenalty = 4;
        public const int FatigueStudyWarnAt = 55, FatigueStudyCritAt = 80;
        public const int FatigueStudyWarnPenalty = 3, FatigueStudyCritPenalty = 7;
        public const int CritStudyEnergyPenalty = 0;    // เก็บคงที่ไว้เผื่ออ้างอิง แต่ไม่หัก ⚡ ซ้ำซ้อนแล้ว
        public const int LowHappinessEnergyPenalty = 0, CritHappinessEnergyPenalty = 0;

        // ---------- Suite A + B: แรงดึงระหว่างการเรียน ↔ สังคม, หมดไฟ, กักตัวซ่อม, และ Shuffle Bag ----------
        public const int IsolationWarnTurns = 3;         // ไม่คุย/ทำกิจกรรมติดกัน 3 เทิร์นเริ่มเหงา
        public const int IsolationBurnoutTurns = 4;      // 4 เทิร์นขึ้นไปยกเลิกพื้นกันตก 40 และเข้าภาวะหมดไฟ
        public const int BurnoutStudyPenalty = 4;        // ภาวะหมดไฟหัก 📘 เริ่มต้น
        public const int HeavyPlayStudyPenalty = 3;      // เที่ยวหนักติดกัน 2 เทิร์นหัก 📘 วันรุ่งขึ้น
        public const int DetentionMainEnergyPenalty = 6; // โดนกักตัวซ่อมหลังเลิกเรียนเสีย 6⚡
        public const int MaxAllowancePenaltyPct = 40;    // เพดานหักค่าขนมจากที่บ้าน (%)
        public const int GroupSoloExtraMainCost = 4;     // แบกโครงงานกลุ่มคนเดียวเสีย ⚡ เพิ่ม
        public const int GroupSoloExtraFatigue = 12;     // แบกโครงงานกลุ่มคนเดียวสะสม Fatigue เพิ่ม
        public const int ShuffleBagHistorySize = 8;      // จำประวัติเหตุการณ์ล่าสุดไม่ให้ออกซ้ำ

        // เหตุการณ์ประจำวันหลังข้ามเทิร์น: ไม่มีเพดานจำนวน สุ่มต่อจนกว่าจะพลาด โอกาสลดลงทีละใบ
        public const int DailyEventChanceFirstWeek = 70;                          // 3 เทิร์นแรกของเกม
        public static readonly int[] DailyEventChancePct = { 60, 65, 70 };        // ใบแรก: สัปดาห์ 1–3 · 4–10 · 11–20 ของเทอม
        public const int DailyEventChainPct = 55;                                 // ใบถัดไปเหลือกี่ % ของโอกาสใบก่อนหน้า
        public const int DailyEventRestTurns = 15;                                // เรื่องเดิมกลับมาได้หลังกี่เทิร์น และต้องเป็นคนอื่น (เรื่องในไฟล์ข้อมูลตั้งเองรายเรื่อง)
        public const int StoryUnseenBoost = 3;                                    // เรื่องที่ยังไม่เคยเจอมีน้ำหนักกี่เท่า
        public const int StoryHeavyGapTurns = 4;                                  // เรื่องกระทบชีวิตและเรื่องหลายเทิร์นเริ่มห่างกันอย่างน้อยกี่เทิร์น
        public const int StoryRareChancePct = 4;                                  // เรื่องบังเอิญ: โอกาสต่อเทิร์น
        public const int StoryRareGapTurns = 15;                                  // เรื่องบังเอิญห่างกันอย่างน้อยกี่เทิร์น
        public const int StoryRareFromTurn = 6;                                   // เรื่องบังเอิญเริ่มได้ตั้งแต่สัปดาห์ที่ 3 ของเกม
        public const int ArcStartChancePct = 10;                                  // โอกาสเริ่มเรื่องต่อเนื่องหลายตอน ต่อเทิร์น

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

        // ครูประจำวิชาแบบสมจริง (ผู้ออกแบบสั่ง 2026-12-02): ครูสอนประจำชั้นเดียว แบ่งห้องในชั้นเป็นช่วงติดกัน
        // วิชาหลักชั้นละ 3 คน (คนละราว 5 ห้อง) วิชาอื่นชั้นละ 2 คน (คนละ 7–8 ห้อง) · ห้อง EP มีครูอังกฤษเฉพาะ ห้อง STEM มีครูคณิตและวิทย์เฉพาะ
        public static readonly string[] CoreSubjects = { "thai", "math", "science", "english" };
        public const int TeachersPerGradeCore = 3, TeachersPerGradeOther = 2;
        public static readonly string[] EpSubjects = { "english" };
        public static readonly string[] StemSubjects = { "math", "science" };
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
            new CalendarDay(10, 0, "midterm", true),
            new CalendarDay(20, 2, "final_exam", true),
        };
    }
}
