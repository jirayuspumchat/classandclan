using System;
using System.Collections.Generic;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ข้อมูลเกมทั้งหมดของการเล่นหนึ่งชีวิต เซฟเป็นไฟล์เดียว (GameSave)
    /// สมองเกมแตะแค่ข้อมูลชุดนี้ ไม่แตะหน้าจอ (vertical-slice ส่วนที่ 8)
    /// </summary>
    [Serializable]
    public class GameState
    {
        public const int CurrentVersion = 3;   // 2: ห้อง EP STEM และการจัดห้องเรียน 3: 15 ห้องต่อชั้น ระบบสังคม การเรียน และจิตใจ NPC

        public int version = CurrentVersion;
        public int seed;                       // สุ่มโลกจากเมล็ดนี้ เมล็ดเดียวกัน + ตัวละครเดียวกัน = โลกเดียวกัน
        public string createdUtc = "";
        public CharacterData character;
        public PlayerState player = new PlayerState();
        public GameClock clock = new GameClock();
        public World world = new World();
        public List<Relation> relations = new List<Relation>();
        public List<YearbookMemory> yearbookArchive = new List<YearbookMemory>();
        [NonSerialized] public Dictionary<int, int> studentRelIndex;   // แคชดัชนี studentId -> ตำแหน่งใน relations (ไม่เซฟ)
        [NonSerialized] public int studentRelIndexCount = -1;          // จำนวน relations ตอนสร้างแคช (ไม่ตรง = สร้างใหม่)
        public List<FeedEntry> feed = new List<FeedEntry>();
        public bool placed;                    // จัดห้องเรียนให้ผู้เล่นแล้วหรือยัง (ยังไม่จัด = เปิดหน้าจัดห้องก่อนเข้าเกม)
        public Placement placement = new Placement();
        public StudyState study = new StudyState();
        public SocialState social = new SocialState();
        public ClubState clubs = new ClubState();
        public FashionState fashion = new FashionState();
        public RomanceState romance = new RomanceState();   // ความรักในวัยเรียน (docs/Romances.md)
        public CouncilState council = new CouncilState();
        public SchoolEventState schoolEvents = new SchoolEventState();   // งานโรงเรียนประจำปี + คะแนนคณะสี
        public PlaceState places = new PlaceState();        // ระบบสถานที่ (โรงเรียน & นอกโรงเรียน)
        public FutureState future = new FutureState();      // อาชีพในฝัน · TCAS · ฉากจบ

        public Student Me => world.students[player.studentId];
        public Room MyRoom => world.rooms[world.playerRoom];
    }

    /// <summary>ค่าของผู้เล่น (B-player #6 #7 · D-social #21)</summary>
    [Serializable]
    public class PlayerState
    {
        public List<PlayerYearLook> yearLooks = new List<PlayerYearLook>();
        public int studentId;                  // ผู้เล่นเป็นนักเรียนคนหนึ่งในโลก นั่งอยู่ในห้องจริง
        public int study, happiness, health, recognition, conduct;
        public int money;
        public int allowanceCut;               // ค่าเรียนห้อง EP หรือ STEM ทำให้ค่าขนมลดลงกี่เปอร์เซ็นต์
        public int energy, energyMax;
        public int fatigue;                    // ค่าซ่อน
        public int hapTalkTurn = -1;           // รอบล่าสุดที่นับความสุขจากการคุย (คุยซ้ำในรอบเดียวได้ความสุขน้อยลง)
        public int hapTalkCount;               // จำนวนครั้งที่คุยแล้วได้ความสุขในรอบ hapTalkTurn
        public int studyActTurn;               // เก็บเป็น turn + 1 (0 = ยังไม่เคย) เพื่อปลอดภัยกับเซฟเดิม
        public int hangoutActTurn;             // เก็บเป็น turn + 1
        public int socialActTurn;              // เก็บเป็น turn + 1
        public int socialGroupMask;            // bitmask กลุ่มนักเรียนที่ได้คุย/ทำกิจกรรมใน socialActTurn
        public int freeGreetTurn;              // เก็บเป็น turn + 1 สำหรับนับโควตาทักคนแปลกหน้าฟรี
        public int freeGreetsUsed;             // ทักคนแปลกหน้าฟรีไปแล้วกี่คนในเทิร์นนี้
        public int[] skills = new int[GameCatalog.Skills.Length];
        public int[] craftSkills = new int[4];  // ทักษะช่าง 4 สาย 0–100: ไม้ · ไฟฟ้า · เครื่องใช้และเครื่องเสียง · งานฝีมือและงานผ้า (docs/classroom-items-damage-plan.md ส่วนที่ 3)
        public int[] reputation = new int[GameCatalog.ReputationGroups]; // 6 กลุ่มนักเรียน + ครู

        // ---------- ระบบความเกลียดชัง อารมณ์แย่ ซึมเศร้า ทัณฑ์บน บาป และ Ending (Hostility Patch) ----------
        public bool depressed;                 // ภาวะซึมเศร้า (ลดพลังงานสูงสุด เรียนตก คุยพลาดง่าย)
        public int lowHapStreak;               // จำนวนเทิร์นติดกันที่ happiness < 15 (ครบ 3 -> depressed)
        public int critHapStreak;              // จำนวนเทิร์นติดกันที่ happiness <= 8 (ครบ 4 -> withdrawn ending)
        public string badMoodReason = "";      // "" · insulted · bullied · ostracized · angry · pressure
        public int badMoodUntilTurn = -1;      // เทิร์นสิ้นสุดบริบทอารมณ์แย่เฉพาะกิจ
        public int probationPoints;            // แต้มทัณฑ์บนสะสม 0..5 (ครบ 5 -> ไล่ออก)
        public int lastProbationYear;          // ปีการศึกษา (grade) ล่าสุดที่โดนทัณฑ์บน (ใช้ลด 1 แต้มหากประพฤติดีทั้งปี)
        public int sinScore;                   // เลิกใช้ตั้งแต่ระบบความเกลียดฉบับเขียนใหม่ (2026-12-06) อ่านครั้งเดียวตอนย้ายเซฟเข้า suspicion
        public int suspicion;                  // 0..100 ระดับเป็นที่สงสัย (แกน G ข้อ G1) แทนค่าบาปเดิม จางลงเมื่อเลิกก่อเรื่อง
        public int lastHostileActTurn = -99;   // เทิร์นล่าสุดที่ผู้เล่นด่าหรือแกล้งใคร (ใช้นับการจางของระดับเป็นที่สงสัย)
        public int sinActsTotal;               // จำนวนครั้งที่ก่อวีรกรรมด่า/บูลลี่รวม
        public List<string> sinTags = new List<string>(); // ป้ายร่องรอยของวีรกรรม เช่น verbal_abuser bully_weak extortionist public_shamer clique_enemy
        public bool ended;                     // จบเกมแล้ว (true เมื่อโดนไล่ออก / ถอนตัว / จบ ม.6)
        public string endingId = "";           // "" · graduated · expelled · withdrawn
        public int endedTurn = -1;
        public string endingSummaryKey = "";
    }

    /// <summary>เวลาในเกม: 1 สัปดาห์ = 3 เทิร์น (จันทร์ พุธ ศุกร์ · A-core-time)</summary>
    [Serializable]
    public class GameClock
    {
        public int week = 1;
        public int day;                        // 0 จันทร์ · 1 พุธ · 2 ศุกร์

        public int Turn => (week - 1) * 3 + day;

        /// <summary>นับเป็นวันจริงนับจากจันทร์สัปดาห์ที่ 1 (จันทร์ = 0 · พุธ = 2 · ศุกร์ = 4)</summary>
        public static int DateOf(int week, int day) => (week - 1) * 7 + day * 2;

        public int Date => DateOf(week, day);

        public void Next()
        {
            day++;
            if (day > 2) { day = 0; week++; }
        }
    }

    [Serializable]
    public class World
    {
        public string schoolName = "";
        public int playerRoom;                 // index ใน rooms
        public int mentorId = -1;              // รุ่นพี่พี่เลี้ยง
        public int actingPresidentId = -1;     // ประธานนักเรียนรักษาการ (รัฐบาลปีที่แล้ว)
        public List<Room> rooms = new List<Room>();
        [NonSerialized] internal int lifeCheckedCount;
        public List<Student> students = new List<Student>();
        public List<Teacher> teachers = new List<Teacher>();
        public List<Party> parties = new List<Party>();
        public List<Building> buildings = new List<Building>();
        public List<Student> reserveStudents = new List<Student>(); // คลังนักเรียนสำรองสำหรับอนาคต
        public List<Teacher> reserveTeachers = new List<Teacher>(); // คลังครูสำรองสำหรับอนาคต
    }

    [Serializable]
    public class Room
    {
        public int id;
        public int grade;                      // 1–6 = ม.1–ม.6
        public int number;                     // 1–15
        public string kind = "regular";        // regular · ep (ห้อง 14) · stem (ห้อง 15)
        public string trackId = "";            // รหัสสายการเรียน (CurriculumCatalog)
        public int homeroomTeacher = -1;       // id ครูที่มีชื่อ · -1 = ครูฉากหลัง
        public int[] subjectTeachers = new int[0]; // id ครูประจำวิชาของห้องนี้ เรียงตาม GameCatalog.Subjects (ครูอยู่ประจำชั้น ห้องไม่เปลี่ยนครูข้ามปี)
        public int head = -1;                  // หัวหน้าห้อง (ยังว่างจนเลือกตั้งสัปดาห์ 6)
        public int firstStudent, studentCount; // นักเรียนในห้องเรียงติดกันใน students
    }

    /// <summary>
    /// นักเรียน 1 คน (ระดับ B มีข้อมูลรายคนที่โหวตได้จริง · E-school-world #23)
    /// tier 2 = ตัวละครหลักที่มีนิสัยและแรงจูงใจครบ
    /// </summary>
    [Serializable]
    public class Student
    {
        public GrowthProfile growth;
        public NpcStyle style;
        public int id;
        public int room;                       // index ใน rooms
        public int grade;
        public string gender = "male";         // male · female
        public string firstTh, lastTh, nickTh;
        public string firstEn, lastEn, nickEn;
        public int group;                      // index ใน CreationCatalog.Groups
        public int wealth;                     // 1–5
        public int color = -1;                 // คณะสี (-1 = ยังไม่กำหนด · โครงเผื่ออนาคต)
        public int liberty, activity, equality;// จุดยืน 3 แกน −100..100
        public int party = -1;                 // index ใน parties · -1 = ไม่สังกัด
        public int loyalty;                    // ความภักดีต่อพรรค 0–100
        public int friend = -1;                // เพื่อนสนิท
        public int study;                      // ความสามารถด้านเรียน 0–100
        public int tier;                       // 0 = B · 1 = A · 2 = S
        public int[] motives = new int[0];     // แรงจูงใจ 2 อันดับแรก (index ใน GameCatalog.Motives)
        public string[] traits = new string[0];// นิสัยประจำตัว 4 ด้าน
        public string mbti = "";               // บุคลิกภาพ 16 แบบ
        public string club = "";               // ชมรม/ความสนใจหลัก (CreationCatalog.Activities)
        public string origin = "general";      // general · chinese · muslim · lukkhrueng · regional
        public string reserveKind = "";        // "" = อยู่ในโรงเรียน · transfer · exchange · intake · event
        public int[] aptitudes = new int[0];   // ความถนัดทางวิชาของ NPC (-1/0/+1 เรียงตาม GameCatalog.Subjects)
        public string trackId = "";            // สายการเรียนปัจจุบันของนักเรียน
        public string subArchetype = "";       // 1 ใน 18 เฉดย่อยใน 6 กลุ่ม (CliqueSystem)
        public int cliqueId = -1;              // รหัสแก๊งที่สังกัดอยู่ในปัจจุบัน (-1 = Floater/อิสระ)
        public string cliqueRole = "floater";  // leader · core · satellite · floater
        public NpcGoal personalGoal;
        public NpcBrain brain;
        public int lastGroupShiftTurn = -99;   // เทิร์นล่าสุดที่เปลี่ยนกลุ่มตามเหตุผลชีวิต
        public List<string> groupHistory = new List<string>(); // ประวัติการเปลี่ยนกลุ่ม เช่น "ordinary>nerd@18"

        // ---------- ชีวิตของ NPC ทุกคนในโรงเรียน (NpcLifeSystem · ผู้ออกแบบสั่ง 2026-12-02) ----------
        public int lifeInit;                   // 0 = ยังไม่ตั้งค่าชีวิต (เซฟเก่า) · 1 = ตั้งแล้ว
        public int mood = 60;                  // อารมณ์ทั่วไป 0–100 เก็บค่าจริง ขยับตามสิ่งที่เจอ
        public int stress = 30;                // ความเครียด 0–100
        public int diligence = 50;             // ช่วงขยัน (สูง) หรือช่วงขี้เกียจ (ต่ำ) 0–100
        public string problem = "";            // ปัญหาที่กำลังเจอ (worried_exam · failed_exam · fight · lonely · left_out · burned_out)
        public int problemArg = -1;            // ข้อมูลประกอบปัญหา เช่น วิชา หรือ studentId ของคนที่ทะเลาะด้วย
        public int problemSince = -1;          // เทิร์นที่เริ่มเจอปัญหา
        public string feeling = "";            // ความรู้สึกเด่นล่าสุดพร้อมเหตุผล (proud_grade · new_best · reconciled · fun_with_gang · got_help)
        public int feelingArg = -1;
        public int feelingTurn = -99;
        public string doing = "";              // กำลังทำอะไรอยู่ในเทิร์นนี้ (คิดใหม่ทุกเทิร์น)
        public int doingArg = -1;
        public int lastInviteTurn = -99;       // เทิร์นล่าสุดที่คนนี้ชวนผู้เล่น
        // โครงไว้ก่อน รอเนื้อหาชมรมรอบหน้า (crushId และ partnerId ใช้แล้วโดย RomanceSystem)
        public string clubRole = "";           // member · captain · ""
        public int clubFit = 50;               // ความพอใจในชุมนุมปัจจุบัน 0–100 (ได้อันดับที่อยากเข้าแค่ไหน) ใช้ตัดสินอยู่ต่อ/ย้าย และอารมณ์วันจันทร์
        public int clubYears;                  // อยู่ชุมนุมปัจจุบันติดกันกี่ปี (ใช้เลือกประธาน)
        public int crushId = -1;               // studentId ของ NPC ที่แอบชอบ (ความรักของ NPC ด้วยกันเอง)
        public int partnerId = -1;             // studentId ที่คบอยู่ (ผู้เล่นหรือ NPC)

        // ---------- NPC สายบูลลี่ / ภาวะซึมเศร้า / วีรกรรมของ NPC (Hostility Patch) ----------
        public int bullyArchetype;             // 0 = ปกติ · 1 = ปากจัด/ประชด · 2 = เจ้าเล่ห์/ปล่อยข่าว · 3 = ข่มเหง/ไถของ · 4 = ขี้แกล้งปากแข็ง
        public bool depressed;                 // ภาวะซึมเศร้าของ NPC (จากผู้เล่นหรือ NPC กันเอง)
        public int depressedSince = -1;
        public int bulliedCount;               // จำนวนครั้งที่ถูกบูลลี่สะสม
        public int bulliedAtRecovery;          // Lifetime count already accounted for at recovery.
        public int severeHitsAtRecovery;
        public int lastBulliedBy = -1;         // studentId ของคนที่บูลลี่ล่าสุด
        public int npcSinScore;                // บาปของ NPC สายแสบ (สะสมจนโดนห้องเกลียด/โดนครูลงโทษได้)
    }

    [Serializable]
    public class Teacher
    {
        public int id;
        public string gender = "female";
        public string firstTh, lastTh, firstEn, lastEn;
        public string role = "subject";        // GameCatalog.TeacherRoles
        public string subject = "";            // GameCatalog.Subjects เมื่อเป็นครูประจำวิชา
        public int grade;                      // ชั้นที่สอน 1–6 (ครูประจำวิชาสอนประจำชั้นเดียว · 0 = ครูตำแหน่งพิเศษ หรือเซฟเก่าก่อนย้ายข้อมูล)
        public string program = "";            // "" ห้องปกติ · ep · stem (ครูเฉพาะห้องโครงการพิเศษ)
        public string temper = "kind";         // GameCatalog.Tempers
        public int progressive;                // 0 = กลุ่มอนุรักษ์ · 1 = กลุ่มหัวก้าวหน้า
        public int liberty, activity, equality;
    }

    [Serializable]
    public class Party
    {
        public string id;                      // GameCatalog.Parties
        public int leader = -1;                // ประธานพรรค (ซิงก์กับตำแหน่ง president)
        public int lastYearSeats;
        // ระบบสภานักเรียน: พรรคตั้งเองได้ ชื่อ/คติพจน์/สีกำหนดเอง (ว่าง = ใช้ค่าเดิมจาก GameCatalog.Parties)
        public string name = "", motto = "", colorHex = "";
        public int founderId = -1;
        public int advisorId = -1;             // ครูที่ปรึกษาพรรค (teacher id)
        public bool custom;                    // ผู้เล่นตั้งเอง
        public bool disbanded;                 // ยุบพรรค (ช่องว่างให้ตั้งพรรคใหม่)
        public bool registered;                // สมัครลงเลือกตั้งปีนี้แล้ว
        public int campaign;                   // คะแนนหาเสียงปีนี้
        public List<PartyRoleSlot> roles = new List<PartyRoleSlot>();
        public List<string> policies = new List<string>();
    }

    [Serializable]
    public class PartyRoleSlot
    {
        public string role = "";               // president · vice · secretary · treasurer · pr
        public int studentId = -1;
    }

    [Serializable]
    public class ElectionResult
    {
        public int year;                       // ปีการศึกษา 0-5
        public List<int> partyIdx = new List<int>();
        public List<string> names = new List<string>();
        public List<string> colors = new List<string>();
        public List<int> votes = new List<int>();
        public List<int> seats = new List<int>();
        public int voters, eligible;
        public int winner = -1;                // ตำแหน่งใน list ข้างบน
        public int playerVote = -2;            // index ใน list · -1 งดออกเสียง · -2 ไม่มีข้อมูล
        public bool majority;
        public string presidentName = "";
    }

    [Serializable]
    public class CouncilState
    {
        public int year = -1;                  // ปีที่ประมวลผลรอบปีใหม่แล้ว
        public bool pendingVote;
        public int playerVote = -2;
        public int[] actionTurn = new int[4];  // เทิร์นล่าสุด + 1 ที่ใช้การหาเสียงแต่ละแบบ (0 = ยังไม่เคย)
        public List<ElectionResult> results = new List<ElectionResult>();
        public int govParty = -1;
        public int presidentId = -1;
        public int speakerId = -1;
        public int govYear = -1;
        public int approval = 60;
        public int[] seats = new int[5];
        public int driveTurn;                  // เทิร์นล่าสุด + 1 ที่เปิดรับสมัครสมาชิก
        public string pendingSession = "";    // budget · review (รอผู้เล่นลงมติ)
        public List<string> sessionsDone = new List<string>();   // "y{ปี}:{รหัส}"
        public int roleActYear = -1;           // ปีที่ผู้เล่นใช้สิทธิตำแหน่งแล้ว
        public string pendingDrama = "";       // rumor · poster · endorse (รอผู้เล่นตัดสินใจ)
        public List<string> dramaDone = new List<string>();      // "y{ปี}:{รหัส}"
        public List<HallEntry> hall = new List<HallEntry>();     // ห้องเกียรติยศ ประธานนักเรียนทุกปี
        public List<PromiseSnapshot> promises = new List<PromiseSnapshot>();   // ห้องที่รัฐบาลปีนี้สัญญาว่าจะทำให้ดีขึ้น
    }

    /// <summary>สภาพห้องที่นโยบายพูดถึงในวันที่ได้เป็นรัฐบาล ใช้เทียบตอนทบทวนผลงาน</summary>
    [Serializable]
    public class PromiseSnapshot
    {
        public string policy = "", placeId = "";
        public int conditionAtStart;
    }

    [Serializable]
    public class HallEntry
    {
        public int year;
        public string presidentName = "";
        public string partyName = "";
        public string color = "#3B82F6";
        public bool isPlayer;
    }

    [Serializable]
    public class Building
    {
        public string id;
        public int condition;                  // 0–100
    }

    /// <summary>ความสัมพันธ์ 3 มิติกับผู้เล่น (D-social #16) · student หรือ teacher อย่างใดอย่างหนึ่ง</summary>
    [Serializable]
    public class Relation
    {
        public int student = -1;
        public int teacher = -1;
        public int close, trust, respect;
        public bool known;
        public bool starred;                   // สนใจพิเศษ (ผู้เล่นเลือกติดตามไว้เป็นพิเศษ)
        public int unlockedMask;               // bit 0:นิสัยหลัก 1:ข้อดี 2:ข้อเสีย 3:ชมรม/ความชอบ 4:แรงจูงใจ/จุดยืน 5:มุมลับ
        public int lastTalkTurn = -1;          // เทิร์นล่าสุดที่โต้ตอบกัน
        public int actsTurn = -1;              // เทิร์นที่นับ actsToday อยู่
        public int actsToday;                  // จำนวนครั้งที่โต้ตอบกับคนนี้ในเทิร์นนี้ (ยิ่งถี่ยิ่งได้น้อย)
        public int lastHangoutTurn = -1;       // เทิร์นล่าสุดที่ไปทำกิจกรรมด้วยกันสำเร็จ
        public int lastActivityAskTurn = -1;   // เทิร์นล่าสุดที่ชวนทำกิจกรรมในโรงเรียน (ชวนคนเดิมได้วันละครั้ง)
        public int lastHurtTurn = -99;         // เทิร์นล่าสุดที่ผู้เล่นทำให้เจ็บใจ (กันฟาร์มสถานะ "ช่วยตอนวิกฤต")
        public int lastLoanAskTurn = -1;       // เทิร์นล่าสุดที่ขอยืมเงินคนนี้ (ขอได้วันละครั้ง)
        public int hangoutDays;                // จำนวนวันที่เคยไปทำกิจกรรมด้วยกันสำเร็จ (ต้องครบก่อนเป็นเพื่อนสนิทมาก)
        public int talkDays;                   // จำนวนวันไม่ซ้ำที่แวะพูดคุย/ปรึกษากัน (ใช้ปลดล็อกระดับความผูกพันกับครู)
        public int lastTalkDayTurn = -1;       // เทิร์นล่าสุดที่นับ talkDays
        public int encouragedWeek;             // สัปดาห์ล่าสุดที่ครูคนนี้ให้กำลังใจ
        public int clinicWeek;                 // สัปดาห์ล่าสุดที่เข้าคลินิกติวกับครูคนนี้
        public int examHintTerm;               // เลขเทอมล่าสุดที่ครูคนนี้ใบ้แนวข้อสอบให้
        public int burnoutSavedWeek;           // สัปดาห์ล่าสุดที่ครูปลอบใจกันหมดไฟ
        public int graceUsedTerm;              // เลขเทอมล่าสุดที่ขอผ่อนผันส่งงานกับครูคนนี้
        public List<FeedEntry> npcLogs = new List<FeedEntry>(); // ประวัติกิจกรรมจริงร่วมกับ NPC คนนี้

        // ---------- ระบบความสัมพันธ์ 15x3 จิตใจ NPC และความทรงจำระยะยาว (Relationship Overhaul) ----------
        public int peakClose;                  // ค่าความสนิทสูงสุดที่เคยไปถึง (ใช้คำนวณสถานะผสมอดีต เช่น คนเคยสนิท)
        public int peakTrust;                  // ค่าความเชื่อใจสูงสุดที่เคยไปถึง (เช่น แก้วร้าว)
        public int peakRespect;                // ค่าความนับถือสูงสุดที่เคยไปถึง (เช่น ศรัทธาที่หล่นหาย)
        public int minTrust = 100;             // ค่าความเชื่อใจต่ำสุดที่เคยร่วงลงไป (เช่น สงบศึกชั่วคราว)
        public int minRespect = 100;           // ค่าความนับถือต่ำสุดที่เคยร่วงลงไป (เช่น พิสูจน์ตัวเองใหม่)
        public bool hadRift;                   // เคยแตกหักหรือทะเลาะกันหนัก (ใช้ปลดล็อก เพื่อนคืนดี)
        public bool hadBrokenTrust;            // เคยหักหลังหรือทำลายความเชื่อใจ (ใช้ปลดล็อก เคยเจ็บแต่ให้อภัย)
        public bool helpedInCrisis;            // เคยช่วยเยียวยาตอน NPC มีความเจ็บปวดสูง (ปลดล็อก เพื่อนตาย / หลักยึดยามวิกฤต)
        public bool sharedSecret;              // เคยแชร์หรือเก็บความลับสำคัญร่วมกัน (ปลดล็อก ตู้เซฟเก็บความลับ)
        public bool hasFavorOwed;              // ผู้เล่นติดหนี้น้ำใจเพื่อนคนนี้ (เช่น ขอให้ติวแบบสัญญาช่วยกลับ)
        public int talkCount;                  // จำนวนครั้งที่เคยคุยกันทั้งหมด (ใช้ปลดล็อกหัวข้อที่เพื่อนชอบ)
        public int conflictCount;              // จำนวนครั้งที่ปะทะคารม/เห็นต่าง/พูดแรงใส่กัน
        public int vulgarHits;                 // จำนวนครั้งที่พูดจาหยาบโลนใส่ (ส่งผลต่อสถานะผิดหวัง/เกรงใจปนกลัว)
        public int deepTopicsCount;            // จำนวนครั้งที่คุยประเด็นลึก/กฎหมาย/สังคม/อุดมการณ์
        public int repaidLoans;                // จำนวนครั้งที่คืนเงินเพื่อนคนนี้ตรงเวลา
        public int defaultedLoans;             // จำนวนครั้งที่เบี้ยวหนี้เพื่อนคนนี้
        public int tutorSessions;              // จำนวนครั้งที่ให้เพื่อนคนนี้ติว
        public int[] tutorTurnBySubj = new int[0]; // รอบล่าสุด + 1 ที่เพื่อนคนนี้ติวแต่ละวิชาให้ (0 = ยังไม่เคย) ใช้คิด cooldown
        public int copyCountFrom;              // จำนวนครั้งที่ลอกการบ้านเพื่อนคนนี้
        public int giftsGiven;                 // จำนวนของขวัญที่เคยให้
        public int ideologyTalks;              // จำนวนครั้งที่แลกเปลี่ยนประเด็นอุดมการณ์/สังคม
        public int subjectSparks;              // จำนวนครั้งที่แลกเปลี่ยนความรู้รายวิชาที่เพื่อนถนัด
        public int rivalSpars;                 // จำนวนครั้งที่วัดฝีมือ/ถกวิชาการอย่างสมศักดิ์ศรี
        public int playerNudgeGroup = -1;      // กลุ่มที่ผู้เล่นกำลังมีอิทธิพลชักจูง (0..5)
        public int playerNudgeScore;           // คะแนนสะสมแรงชักจูงจากหัวข้อคุย/กิจกรรมร่วมกับผู้เล่น
        public int unlockedCloseMask;          // bitmask สถานะความสนิท 15 แบบที่เคยปลดล็อก
        public int unlockedTrustMask;          // bitmask สถานะความเชื่อใจ 15 แบบที่เคยปลดล็อก
        public int unlockedRespectMask;        // bitmask สถานะความนับถือ 15 แบบที่เคยปลดล็อก
        public string closeStatus = "";        // รหัสสถานะความสนิทล่าสุด (1 ใน 15)
        public string trustStatus = "";        // รหัสสถานะความเชื่อใจล่าสุด (1 ใน 15)
        public string respectStatus = "";      // รหัสสถานะความนับถือล่าสุด (1 ใน 15)

        // สภาวะจิตใจภายในและสถานการณ์ส่วนตัวของ NPC
        public bool mindInit;
        public int npcHappiness = 60;          // 0..100 ความสุขภายใน
        public int npcPain = 10;               // 0..100 ความเจ็บปวด/บาดแผลใจ
        public int npcStress = 20;             // 0..100 ความเครียด/ความกดดัน
        public string situationId = "normal";  // สถานการณ์ชีวิตปัจจุบันของ NPC (12+ แบบ)
        public int situationUntilTurn = -1;    // เทิร์นที่สถานการณ์นี้จะคลี่คลาย

        // ---------- แกนความเกลียดชัง การกลั่นแกล้ง การขอโทษ และการฟ้องครู (Hostility Patch) ----------
        public int hate;                       // 0..100 แกนความเกลียดชังต่อผู้เล่น
        public int peakHate;                   // ค่าความเกลียดชังสูงสุดที่เคยไปถึง (ใช้ปลดล็อกศัตรูสู่คนรัก/รอยร้าวถาวร)
        public string hateStatus = "none";     // ระดับความเกลียด 4 ระดับ: none irritated hostile enemy
        public int unlockedHateMask;           // bitmask ระดับความเกลียดที่เคยไปถึง
        public bool tagTerrified;              // ป้าย "เหยื่อที่หวาดกลัว" (แยกจากระดับ ไม่ซ้อนช่วงตัวเลข)
        public bool tagBurned;                 // ป้าย "ตัดขาดถาวร" (เคยสนิทมากแล้วกลายเป็นเกลียด หายเมื่อขอโทษจนให้อภัย)
        public int bullyHits;                  // จำนวนครั้งที่ผู้เล่นกลั่นแกล้งคนนี้
        public int severeBullyHits;            // จำนวนครั้งที่แกล้งระดับกลาง–รุนแรง
        public int lastBullyTurn = -99;        // เทิร์นล่าสุดที่แกล้งคนนี้
        public int sinAgainstNpc;              // น้ำหนักบาปที่ผู้เล่นเคยทำกับคนนี้โดยตรง
        public int apologyCount;               // จำนวนครั้งที่เคยขอโทษคนนี้
        public int lastApologyTurn = -99;      // เทิร์นล่าสุดที่ขอโทษ (กันสแปมขอโทษรัว ๆ)
        public bool apologyForgiven;           // เคยให้อภัยจากการขอโทษแล้ว
        public int reportedCount;              // จำนวนครั้งที่ NPC คนนี้ฟ้องครู/ผู้ใหญ่เรื่องผู้เล่น
        public int lastReportTurn = -99;       // เทิร์นล่าสุดที่ฟ้องครู
        public bool protectedByPlayer;         // ผู้เล่นเคยออกหน้าช่วยปกป้องคนนี้ตอนโดนแกล้ง
        public bool protectedPlayer;           // NPC คนนี้เคยออกหน้าช่วยปกป้องผู้เล่น

        public List<SocialMemory> memories = new List<SocialMemory>();

        // ---------- ประวัติการทำกิจกรรมด้วยกัน (ActivityMemorySystem) ----------
        public List<ActivityPairStat> activityStats = new List<ActivityPairStat>();
        public int activityMercy;              // ความใจดีของผู้เล่นเวลาทำกิจกรรมกับคนนี้ (รวมทุกกิจกรรม)
        public int activityRivalry;            // ความดุเดือดในการแข่งกับคนนี้ (รวมทุกกิจกรรม)
    }

    /// <summary>
    /// ผลการจัดห้องเรียนก่อนเริ่มเกม เก็บทันทีที่ได้ผล (สุ่มหรือส่งข้อสอบแล้ว) ออกเกมกลางทางแล้วกลับมาก็ได้ผลเดิม สุ่มใหม่ไม่ได้
    /// </summary>
    [Serializable]
    public class Placement
    {
        public string method = "";             // "" ยังไม่เลือก · quiz · random
        public int room;                       // ห้องที่ได้ (1–15)
        public int chance;                     // สุ่ม: โอกาสได้ห้องนี้ เป็นเปอร์เซ็นต์
        public int score;                      // สอบ: ตอบถูกกี่ข้อจาก 15
        public int[] subjects = new int[0];    // สอบ: ถูกกี่ข้อต่อวิชา เรียงตาม GameCatalog.QuizSubjects
    }

    /// <summary>
    /// งานของคุณในแท็บการเรียน: การบ้าน (homework) · โครงงาน 3 ขั้น (project) · แก้การบ้าน/งานซ่อม (redo)
    /// </summary>
    [Serializable]
    public class StudyTask
    {
        public int id;                         // รหัสงานไม่ซ้ำในหนึ่งชีวิต
        public string kind = "homework";       // homework · project · redo
        public int subject;                    // index ใน GameCatalog.Subjects
        public int step;                       // ความคืบหน้าปัจจุบัน (project: 0..maxSteps, อื่นๆ: 0..1)
        public int maxSteps = 1;               // project = 3 · homework/redo = 1
        public int assignedTurn;               // เทิร์นที่ได้รับงาน
        public int dueWeek = 1;                // สัปดาห์ครบกำหนดส่ง
        public int dueDay = 1;                 // วันครบกำหนดส่ง (0 จันทร์ · 1 พุธ · 2 ศุกร์)
        public int rewardScore = 4;            // คะแนนวิชาเมื่อส่งครบ
        public int costStudy = 6;              // แต้มพลังงานการเรียนต่อ 1 ขั้น
        public int costMain = 10;              // แต้มพลังงานหลักเมื่อฝืนปั่นหลังเลิกเรียนต่อ 1 ขั้น
        public int quality;                    // แต้มคุณภาพซ่อนของโครงงาน 3 ขั้น (สรุปเป็นคะแนนจริงในเทิร์น Deadline)
        public bool waitingGrade;              // ทำโครงงานครบ 3/3 แล้ว กำลังรอครูสรุปคะแนนในเทิร์น Deadline
        public bool overdue;                   // โครงงานเลยกำหนดส่งโดยยังไม่ครบ 3/3 บังคับทำส่งเพื่อไม่ให้ติด ร ตอนจบเทอม
        public int lastStepTurn = -1;          // เทิร์นล่าสุดที่ทำโครงงานชิ้นนี้ (ล็อกทำได้สูงสุดวันละ 1 ขั้นต่อวิชา)
        public int rushCount;                  // จำนวนขั้นที่เลือกทำแบบรวบรัด (>= 2 เสี่ยงโดนครูตีกลับเป็นงานเผา)
        public string unitId = "";             // รหัสหน่วยการเรียนรู้จาก CurriculumCatalog
        public string unitTitle = "";          // ชื่อหน่วยการเรียนรู้ที่งานนี้สังกัด
        public string hwFormat = "";           // "tf" (ใช่/ไม่ใช่) · "mcq" (4 ตัวเลือก) · "decision" (ตัดสินใจ)
        public bool isGroupWork;               // ชิ้นงานกลุ่ม (เลือกเพื่อนร่วมทีมได้)
        public int[] teamIds = new int[0];     // เพื่อนร่วมกลุ่มที่ตอบรับเข้าทีมแล้ว
        public int[] refusedTeamIds = new int[0]; // เพื่อนที่ปฏิเสธคำชวนโครงงานนี้ไปแล้ว
        public bool randomAssignedTeam;        // ให้ครูจับสุ่มกลุ่มให้ (อาจได้ทั้งคนขยันและคนอู้งาน)
        public bool graceExtended;             // ใช้สิทธิ์ขอครูผ่อนผันวันส่งแล้วหรือยัง
        public bool isRemedial;                // งานซ่อมแก้ 0 / ร / มส / มผ จากเทอมก่อน
        public int remedialTerm;               // เลขเทอมของสมุดพกที่จะได้รับการแก้เกรด
        public string remedialKind = "";       // zero (0) · incomplete (ร) · ms (มส) · activity (มผ) · "" = เซฟเก่า (อ่านจากสมุดพก)
        public bool isActivityRemedial;        // งานแก้ มผ กิจกรรมพัฒนาผู้เรียน (ไม่ผูกกับวิชา)
        public int lastAttemptTurn = -1;       // เทิร์นล่าสุดที่ลองสอบซ่อม (สอบซ่อมได้วันละ 1 ครั้ง)
    }

    [Serializable]
    public class HonorRollEntry
    {
        public int rank;                       // 1..5
        public int studentId;                  // index ใน world.students
        public int roomNumber;                 // 1..15
        public int gpaX100;                    // เกรดเฉลี่ยคูณ 100 (เช่น 388 = 3.88)
        public int totalScore;                 // คะแนนรวมทั้ง 8 วิชา (เต็ม 800)
        public bool isPlayer;
    }

    [Serializable]
    public class TermReport
    {
        public int term = 1;                   // เทอมสะสมที่ 1, 2, 3, ...
        public int termInYear = 1;             // ภาคเรียนที่ 1 หรือ 2 ของปีการศึกษานั้น
        public int grade = 1;                  // ชั้น ม.1..ม.6
        public string trackId = "";            // สายการเรียนในเทอมนั้น
        public int[] scores = new int[0];      // คะแนนปลายภาคทั้ง 8 วิชา (0–100)
        public string[] grades = new string[0];// "4" "3.5" "3" "2.5" "2" "1.5" "1" "0" "I" (ร) "MS" (มส)
        public int[] halfCredits = new int[0]; // หน่วยกิต×2 ของแต่ละวิชาในเทอมนั้น
        public int[] skips = new int[0];       // จำนวนครั้งที่ขาดเรียนในเทอมนั้น
        public int[] maxSkips = new int[0];    // เพดานขาดเรียน 20% ของเทอมนั้น
        public bool activityPass = true;       // กิจกรรมพัฒนาผู้เรียน: true = ผ, false = มผ (ไว้เชื่อมระบบภายหลัง)
        public int gpaX100;                    // เกรดเฉลี่ยประจำเทอมถ่วงหน่วยกิตคูณ 100
        public int gpaxX100;                   // เกรดเฉลี่ยสะสม (GPAX) คูณ 100
        public int totalScore;                 // คะแนนรวม 8 วิชาเต็ม 800
        public int playerRank;                 // อันดับในระดับชั้น (1..600)
        public int totalStudents;              // จำนวนนักเรียนในระดับชั้นทั้งหมด
        public bool cleanRecord;               // ไม่ติด 0 / ร / มส / มผ เลยแม้แต่วิชาเดียว
        public int[] gradeBumped = new int[0]; // คะแนนจิตพิสัยที่ครูช่วยปัดให้ (0..2)
        public bool[] remedialFixed = new bool[0]; // วิชาที่แก้ 0/ร/มส ผ่านแล้ว
        public bool activityFixed;             // แก้ มผ เป็น ผ ด้วยกิจกรรมจิตอาสาซ่อมแล้ว
        public List<HonorRollEntry> top5 = new List<HonorRollEntry>();
    }

    /// <summary>รอบซ่อมฉุกเฉินก่อนอนุมัติจบ ม.3 หรือ ม.6 เมื่อสมุดพกช่วงชั้นยังติด 0 / ร / มส / มผ</summary>
    [Serializable]
    public class PendingClearance
    {
        public bool active;
        public int stageGrade;                 // 3 = จบ ม.ต้น · 6 = จบ ม.ปลาย
        public int reportTerm;                 // เลขเทอมของสมุดพกเทอม 2 ที่รอใช้อนุมัติจบ
        public int deadlineTurn;               // เทิร์นสุดท้ายที่ยังเคลียร์ได้ (เก็บเป็น turn + 1)
    }

    /// <summary>เหตุการณ์ในห้องเรียนที่รอผู้เล่นตัดสินใจก่อนเดินเทิร์น (ปิดเกมกลางทางแล้วกลับมายังเป็นเหตุการณ์เดิม)</summary>
    [Serializable]
    public class PendingClassEvent
    {
        public bool active;
        public string eventId = "";            // cold_call · pop_quiz · group_crisis · drowsy_note · debate · seq_rival
        public int subject;                    // วิชาที่เกิดเหตุการณ์ (index ใน GameCatalog.Subjects)
        public int mateId = -1;                // เพื่อนที่เกี่ยวข้อง (เพื่อนข้างโต๊ะหรือเพื่อนคนสำคัญ)
        public int seqStage;                   // ตอนที่ของเหตุการณ์ต่อเนื่อง (1..3) · 0 = เหตุการณ์ปกติ
        public int turnKey;                    // เทิร์นที่สุ่มได้ เก็บเป็น turn + 1
    }

    /// <summary>เหตุการณ์ต่อเนื่องหายากกับเพื่อนร่วมห้องคนสำคัญ (2–3 ตอน ข้ามเทิร์น)</summary>
    [Serializable]
    public class ClassSequence
    {
        public bool active;
        public string seqId = "";              // rival
        public int mateId = -1;
        public int subject;
        public int stage;                      // ตอนถัดไปที่จะเกิด (2..3)
        public int nextTurn;                   // เทิร์นที่ตอนถัดไปจะเกิด
        public int points;                     // แต้มสะสมจากการตัดสินใจทุกตอน ใช้สรุปผลตอนจบ
        public string choices = "";            // ตัวเลือกที่เลือกแต่ละตอน คั่นด้วยจุลภาค
    }

    /// <summary>ข้อมูลรอผู้เล่นยืนยันการเลื่อนชั้น เปลี่ยนห้องสิ้นเทอม 2 และเลือกสาย ม.4</summary>
    [Serializable]
    public class PendingPromotion
    {
        public bool active;
        public int fromGrade;
        public int toGrade;
        public int oldRoomNumber;
        public string oldTrackId = "";
        public int yearlyRank;
        public int totalInGrade;
        public int yearlyIndex;                // คะแนนจัดห้องรายปี
        public int assignedRegularRoom;        // ห้องลำดับปกติที่ได้จากคะแนนรายปี
        public bool canOptDown;                // ผู้เล่นอยู่ห้องพิเศษ EP/STEM และสามารถขอย้ายลงห้องธรรมดาได้
        public bool mustOptDownPoor;           // ฐานะครอบครัวจ่ายค่าเทอมห้องพิเศษไม่ไหว
        public int epOpenSeats;                // ที่นั่งว่างห้อง EP (จากคนลงห้องธรรมดาหรือลาออก)
        public int stemOpenSeats;              // ที่นั่งว่างห้อง STEM/Gifted
        public int epOptDownNpcCount;          // จำนวนนักเรียน EP ที่ขอย้ายลงห้องธรรมดา/ลาออก
        public int stemOptDownNpcCount;        // จำนวนนักเรียน STEM ที่ขอย้ายลงห้องธรรมดา/ลาออก
        public bool epOfferEligible;           // ผู้เล่นติดอันดับสิทธิ์รับข้อเสนอย้ายเข้า EP
        public bool stemOfferEligible;         // ผู้เล่นติดอันดับสิทธิ์รับข้อเสนอย้ายเข้า STEM
        public bool epAffordable;              // ฐานะที่บ้านพอจ่ายค่าเทอม EP
        public bool stemAffordable;            // ฐานะที่บ้านพอจ่ายค่าเทอม STEM
        public bool isM4Streaming;             // รอยต่อ ม.3 -> ม.4 เลือกสายการเรียนเต็มรูปแบบ
        public List<string> eligibleM4Tracks = new List<string>();
    }

    /// <summary>
    /// ข้อมูลการเรียนรายวิชา พลังงานการเรียน ตารางคาบ งานของคุณ และสมุดพกปลายภาค
    /// ทุกแถวเรียงตาม GameCatalog.Subjects · เซฟเก่าที่ยังไม่มีข้อมูลใหม่ StudyPlan.Ensure แปลงให้อัตโนมัติ
    /// </summary>
    [Serializable]
    public class StudyState
    {
        public int[] focus = new int[0];       // เดิม: ระดับความตั้งใจ 0–4 (เก็บไว้อ่านเซฟเก่า)
        public string[] acts = new string[0];  // เดิม: กิจกรรมระหว่างคาบ (เก็บไว้อ่านเซฟเก่า)
        public int[] understanding = new int[0]; // ความเข้าใจบทเรียนปัจจุบัน (Mastery 0–100%) ลดลงตามความเข้มเนื้อหาใหม่และมีผลต่อการสอบ
        public int[] classScoreX10 = new int[0]; // หมวด 1: คะแนนเข้าเรียนและในคาบ ×10 (0..200 = 0.0..20.0 เต็ม 20 รีเซ็ตทุกเทอม)
        public int[] hwScoreX10 = new int[0];    // หมวด 2: คะแนนการบ้านและสอบย่อย ×10 (0..300 = 0.0..30.0 เต็ม 30 รีเซ็ตทุกเทอม)
        public int[] projScoreX10 = new int[0];  // หมวด 3: คะแนนโครงงาน/ชิ้นงาน ×10 (0..100 = 0.0..10.0 เต็ม 10 รีเซ็ตทุกเทอม)
        public int[] midtermScore = new int[0];  // หมวด 4ก: คะแนนสอบกลางภาค สัปดาห์ที่ 10 (0..20 รีเซ็ตทุกเทอม)
        public int[] finalScore = new int[0];    // หมวด 4ข: คะแนนสอบปลายภาค สัปดาห์ที่ 20 (0..20 รีเซ็ตทุกเทอม)
        public int[] copyCount = new int[0];     // จำนวนครั้งที่ลอกการบ้านรายวิชาในเทอมนี้
        public int copyTotalTerm;                // จำนวนครั้งที่ลอกการบ้านรวมทั้งเทอม (ยิ่งเยอะยิ่งเสี่ยงโดนจับและเสียความนับถือ)
        public int pendingExamKind;              // 0 = ไม่มี · 1 = สอบกลางภาค (W10) · 2 = สอบปลายภาค (W20)
        public int pendingExamTerm;              // เลขเทอมของการสอบที่รอทำอยู่
        public bool termBucketsInit;             // flag สำหรับเซฟเวอร์ชัน v3
        public int planWeek;                   // เดิม
        public int chargedTurn;                // เดิม
        public int charged;                    // เดิม
        public int[] skips = new int[0];       // โดดคาบไปแล้วกี่ครั้งต่อวิชาในเทอมปัจจุบัน

        public int studyEnergy;                // แต้มพลังงานการเรียนคงเหลือสำหรับกดทำงานในเทิร์นนี้
        public int studyEnergyMax;             // เพดานพลังงานการเรียนของเทิร์นนี้
        public int studyEnergySpent;           // แต้มพลังงานการเรียนที่ใช้กดทำงาน/ติวไปแล้วในเทิร์นนี้
        public int syncedTurn;                 // เทิร์นล่าสุดที่คำนวณพลังงานการเรียน เก็บเป็น turn + 1 (0 = ยังไม่เคย)
        public string seatZone = "";           // front · middle · back ("" = ค่าเริ่มต้น middle)
        public int seatmateRoom = -1;          // ห้องเรียนที่จัดเพื่อนข้างโต๊ะแยกตามโซนไว้แล้ว
        public int[] zoneSeatmates = new int[0]; // เพื่อนข้างโต๊ะรายโซน [0]=front · [1]=middle · [2]=back
        public string[] stances = new string[0]; // ท่าทีรายวิชา 5 แบบ: focus · normal · chat · nap · skip
        public int[] missedWorks = new int[0]; // จำนวนงานที่เบี้ยวซ้ำรายวิชา
        public int[] aptitude = new int[0];    // ความถนัดรายวิชา: +2 ตัวท็อป · +1 ถนัด · 0 ปกติ · -1 ขัดทาง
        public string[] aptitudeReason = new string[0]; // ที่มาความถนัด (family / trait / mbti / interest / earned)
        public int[] aptWorkCorrect = new int[0]; // จำนวนการบ้าน/ชิ้นงานที่ทำถูกสะสมรายวิชา (เงื่อนไขปลดล็อกความถนัด)
        public int[] aptTutorCount = new int[0];  // จำนวนครั้งที่ติวสะสมรายวิชา
        public int[] aptExamAces = new int[0];    // จำนวนครั้งที่สอบได้ >= 16/20 หรือเกรด 4
        public int[] aptGrade4Streak = new int[0];// จำนวนเทอมที่ได้เกรด 4 ต่อเนื่อง (เงื่อนไขขึ้น Tier 2)
        public int[] teacherDoubt = new int[0];   // 0 ปกติ · 1 สงสัยเล็กน้อย · 2 ครูสงสัยหนัก (ถนัดในประวัติแต่สอบวัดระดับได้น้อย)
        public int[] hwSpawnedTerm = new int[0];  // จำนวนการบ้านที่ออกไปแล้วในเทอมนี้รายวิชา (เป้า 5 ชิ้น)
        public bool[] projSpawnedTerm = new bool[0]; // ออกโครงงาน/ชิ้นงานใหญ่ประจำเทอมให้วิชานี้แล้วหรือยัง (เป้า 1 ชิ้น)
        public int[] teacherEncourageWeek = new int[0]; // สัปดาห์ที่ได้รับกำลังใจจากครูวิชานี้
        public int[] teacherDiscountWeek = new int[0];  // สัปดาห์ที่ครูไฟแรงแชร์ทริคลดแต้มการบ้าน -1
        public int[] teacherExamHintTerm = new int[0];  // เทอมที่ได้รับแนวข้อสอบจากครูวิชานี้
        public string trackId = "";               // สายการเรียนปัจจุบัน
        public int[] tutorBuffWeek = new int[0]; // สัปดาห์ล่าสุดที่เพื่อนช่วยติววิชานี้ให้ (ตัดชอยส์ผิด 2 ข้อ & กันควิซพลาด)
        public bool activityPass = true;       // สถานะกิจกรรมพัฒนาผู้เรียน (ผ / มผ)
        public int unseenReportTerm;           // เลขเทอมของสมุดพกที่เพิ่งออกและยังไม่ได้เปิดดู (0 = ไม่มีค้าง)
        public int nextTaskId = 1;
        public int totalCreditHalfPoints;      // ผลรวม (halfCredits × gradeHalfPoints) สะสมทุกเทอมสำหรับ GPAX
        public int totalHalfCredits;           // ผลรวม halfCredits สะสมทุกเทอม
        public bool graduated;                 // จบ ม.6 แล้ว
        public List<string> preStudiedUnits = new List<string>(); // รหัสหน่วยที่กดอ่านล่วงหน้าแล้ว
        public List<string> studiedUnitGuides = new List<string>(); // รหัสหน่วยที่ตั้งใจเรียนในคาบแล้ว (ไกด์ช่วยตัดชอยส์การบ้านและข้อสอบ)
        public List<string> notedQuestions = new List<string>();    // โจทย์ที่จดคำตอบไว้จากคาบ (grade|subject|index) มีโอกาสออกการบ้านและข้อสอบมากขึ้น
        public PendingClearance clearance = new PendingClearance();
        public PendingClassEvent classEvent = new PendingClassEvent();
        public ClassSequence classSequence = new ClassSequence();
        public int classEventCooldownUntil;    // เทิร์นแรกที่สุ่มเหตุการณ์ในห้องเรียนได้อีก (เก็บเป็น turn + 1)
        public List<int> repeatedGrades = new List<int>(); // ชั้นที่ต้องเรียนซ้ำเพราะไม่ผ่านเงื่อนไขจบช่วงชั้น
        public List<string> portfolio = new List<string>();       // บันทึกผลงานวิชาการสำหรับ Portfolio TCAS
        public PendingPromotion pendingPromotion = new PendingPromotion();
        public List<StudyTask> tasks = new List<StudyTask>();
        public List<TermReport> reports = new List<TermReport>();
    }

    /// <summary>
    /// เรื่องราว 1 บรรทัดในแท็บฉัน เก็บเป็นคีย์ข้อความ + ค่า ไม่เก็บประโยคสำเร็จ
    /// จะได้เปลี่ยนภาษาแล้วเรื่องเก่าเปลี่ยนตาม · ค่าที่ขึ้นต้นด้วย s: t: p: g: คือคน ครู พรรค กลุ่ม
    /// </summary>
    [Serializable]
    public class FeedEntry
    {
        public int week, day;
        public string icon;                    // ชื่อใน LineIconKind
        public string key;
        public string[] args = new string[0];
        public int prio;                       // ความสำคัญในฟีด: 1 เพื่อนสนิท · 0 เรื่องของผู้เล่นเอง (เซฟเก่า) · 2 เพื่อนร่วมห้องหรือคนรู้จัก
    }

    /// <summary>สถานะรันไทม์ของแต่ละชุมนุมในโรงเรียน (90 ชุมนุม)</summary>
    [Serializable]
    public class ClubRuntime
    {
        public string id = "";
        public int advisorId = -1;             // index ใน world.teachers
        public int captainId = -1;             // studentId ประธานชมรม (รุ่นพี่)
        public int extraCapacity;              // โควตาที่ขยายเพิ่มเป็นกรณีพิเศษ (0..ClubMaxOverrideSeats)
        public int memberCount;                // จำนวนสมาชิกปัจจุบัน (อัปเดตสดตอนลงทะเบียนและหลังจัดสรร)
        public bool dissolved;                 // ถูกยุบในปีการศึกษานี้เพราะสมาชิกต่ำกว่าเกณฑ์
        public int popularityBonus;            // ความฮิตที่เปลี่ยนตามผลปีก่อน −2..+2 (บวกกับความฮิตในแคตตาล็อก)
        public int lastFillPct;                // ปีที่แล้วเต็มกี่เปอร์เซ็นต์
    }

    /// <summary>ความคืบหน้าเส้นเรื่องปีแรกของชุมนุมหนึ่ง (เก็บแยกต่อชุมนุม เพื่อรองรับการย้ายชุมนุมกลางปี)</summary>
    [Serializable]
    public class ClubStoryProgress
    {
        public string clubId = "";
        public string route = "A";          // "A", "B", หรือ "C"
        public int bond = 30;               // ความผูกพันกับชุมนุม 0–100 (เริ่ม 30)
        public int buddyId = -1;            // คู่หู: เพื่อนร่วมชุมนุมชั้นเดียวกัน 1 คน
        public int seniorId = -1;           // รุ่นพี่: สมาชิกชั้นสูงกว่า 1 คน
        public int nextEventIndex = 1;      // เหตุการณ์ถัดไปในเส้นเรื่อง (1–16 · >16 คือจบเส้นเรื่องปีแรกแล้ว)
        public int yearsInClub; // Completed years, including non-consecutive membership.
        public int clubYear, completedYear, storyYear, standingTerm, returnYear, electionYear;
        public string standing = "", candidacy = "", yearbookLine = "";
        public int juniorId = -1, successorId = -1;
        public int academicYearStarted = 1; // ปีการศึกษาที่เริ่มเส้นเรื่องนี้
        public List<string> flags = new List<string>();
        public List<string> pendingAbsentNotes = new List<string>();
    }

    /// <summary>บทสรุปปลายเทอมของชุมนุม (แสดงหลังปิดสมุดพกแทนระบบรางวัลเดิม)</summary>
    [Serializable]
    public class PendingClubSummary
    {
        public int clubYear;
        public bool farewell;
        public bool active;
        public string clubId = "";
        public string route = "A";
        public int termInYear = 1;          // 1 หรือ 2 (เทอม 2 คือตอนจบปี)
        public int bond = 30;
        public string topFlag = "";
        public int attendedCount;
        public int totalSessions;
        public bool passed;
    }

    /// <summary>ข้อมูลระบบชุมนุม: การลงทะเบียนแบบจับเวลา, รายชื่อสำรอง, เช็คชื่อวันจันทร์ 80%, เหตุการณ์ชุมนุม 8 ครั้งต่อเทอม</summary>
    [Serializable]
    public class ClubState
    {
        public bool initialized;
        public int academicYear = 1;           // ปีการศึกษาปัจจุบันของผู้เล่น (1, 2, 3...)
        public int registeredYear;             // ปีการศึกษาที่ลงทะเบียนเสร็จแล้ว (0 = ยังไม่ลงทะเบียนปีนี้)
        public string playerClubId = "";       // ชุมนุมปัจจุบันของผู้เล่น
        public string prevYearClubId = "";     // ชุมนุมปีที่แล้ว (ใช้เช็คสิทธิ์รุ่นพี่จองต่อ)
        public string waitlistClubId = "";     // ชุมนุมที่ลงชื่อสำรอง (Waitlist) ไว้
        public bool waitlistOfferReady;        // มีที่ว่างหลุดในชุมนุมสำรองแล้ว (รอผู้เล่นกดยืนยันย้าย)
        public float previewSpentSec;          // เวลาสำรวจก่อนลงทะเบียนที่ใช้ไปแล้วในปีนี้ (วินาที) ปิดแล้วเปิดใหม่นับต่อ
        public bool timedOutToCentral;         // หมดเวลาตอนเลือกชุมนุม → เข้าชุมนุมกลางและเปิดสิทธิ์เลือกใหม่ W2
        public bool addDropUsed;               // ใช้สิทธิ์ย้าย/เปลี่ยนชุมนุมรอบ W2 ไปแล้วหรือยัง
        public bool waveFinalized;             // จัดสรร NPC ที่เหลือหลังจบการลงทะเบียนสดครบทุกคนแล้ว
        public bool renewalPromptPending;      // ขึ้นปีใหม่และมีสิทธิ์อยู่ชมรมเดิมต่อ (ให้เลือกว่าจะต่อหรือลงใหม่)
        public int playerClubYears;            // ผู้เล่นอยู่ชุมนุมปัจจุบันติดกันกี่ปี (0 = ชุมนุมกลางชั่วคราวหลังหมดเวลา)
        public int prevYearClubYears;          // จำนวนปีในชุมนุมเดิม ณ สิ้นปีที่แล้ว
        public List<string> overrideTriedClubs = new List<string>();

        // สถิติเข้าเรียนชุมนุมประจำเทอม (รีเซ็ตทุกเทอม)
        public int attendanceTerm = 1;
        public int attendedCount;              // จำนวนวันจันทร์ที่เช็คชื่อแล้ว (เป้า >= 14 จาก 17)
        public int absentCount;                // จำนวนวันจันทร์ที่ขาดเช็คชื่อ
        public int lastCheckedWeek;            // clock.week ล่าสุดที่ผู้เล่นกดเช็คชื่อ
        public int lastResolvedMondayWeek;     // clock.week วันจันทร์ล่าสุดที่ประมวลผลขาด/เข้าแล้ว
        public int lastActivityDoneWeek;       // clock.week ล่าสุดที่เล่นเหตุการณ์ชุมนุมแล้ว
        public List<int> activityWeeks = new List<int>(); // สัปดาห์ในเทอมที่มีเหตุการณ์ชุมนุม (8 จาก 17 วันจันทร์)

        public List<ClubRuntime> runtimes = new List<ClubRuntime>();
        public List<ClubStoryProgress> stories = new List<ClubStoryProgress>();
        public PendingClubSummary pendingTermSummary = new PendingClubSummary();
    }
}
