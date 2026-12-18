using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ข้อมูลระบบความรักในวัยเรียน (docs/Romances.md) เซฟผ่าน JsonUtility ได้ทั้งหมด
    /// ค่าความรู้สึกพิเศษซ่อนเสมอ (#277) ผู้เล่นอ่านใจได้จากท่าที คำพูด และจังหวะชีวิตของอีกฝ่ายเท่านั้น
    /// </summary>
    [Serializable]
    public class RomanceState
    {
        public int nextSceneId = 1;
        public List<RomanceLink> links = new List<RomanceLink>();     // ความสัมพันธ์เชิงหัวใจระหว่างผู้เล่นกับ NPC แต่ละคน
        public List<RomanceScene> pending = new List<RomanceScene>(); // ฉากหัวใจที่รอผู้เล่นตอบ (เกิดตอนเดินเทิร์น ตอบทีละฉาก)
        public int lastEventTurn = -99;          // เทิร์นล่าสุดที่มีฉากหัวใจเด้ง (เว้นระยะไม่ให้ถี่)
        public int lastNpcLoveWeek;              // สัปดาห์ล่าสุดที่ประมวลผลความรักของ NPC ด้วยกันเอง
        public int seatSplitUntilTurn = -1;      // ครูจับแยกที่นั่ง: ห้ามย้ายกลับไปโซนเดิมจนถึงเทิร์นนี้
        public string seatSplitZone = "";        // โซนที่ห้ามย้ายกลับ
        public int birthdayYear;                 // ปีการศึกษาล่าสุดที่มีคนอวยพรวันเกิดผู้เล่นแล้ว
        public bool gradFinaleDone;              // เล่นฉากบทสรุปหัวใจวันจบ ม.6 แล้ว

        // สามฤดูของการอกหัก (ของผู้เล่น ทีละครั้ง)
        public int heartbreakStage;              // 0 ไม่มี · 1 แผลสด · 2 แรงดึงดูดเก่า · 3 มองตากันได้อีกครั้ง
        public int heartbreakExId = -1;
        public int heartbreakNextTurn;           // เทิร์นที่จะขยับเข้าช่วงถัดไป

        public List<string> firedOnce = new List<string>(); // เหตุการณ์ที่เกิดได้ครั้งเดียวต่อช่วง เช่น exam_storm@3.1

        public IdentityState identity = new IdentityState(); // ค้นพบตัวเองระหว่างเล่น (RomanceDiscovery.cs)
    }

    /// <summary>
    /// ค้นพบตัวเองระหว่างเล่น: เพศวิถีของผู้เล่นขยับได้จากพฤติกรรมและบทสนทนา และ NPC บางคนยังไม่เปิดตัวหรือใจลื่นไหลได้
    /// ค่าทั้งหมดซ่อน ผู้เล่นรู้ได้จากฉากและคำใบ้ในบทสนทนาเท่านั้น
    /// </summary>
    [Serializable]
    public class IdentityState
    {
        public int pull;                         // 0..100 ใจที่เริ่มหวั่นไหวกับเพศที่ผู้เล่นยังไม่เคยคิดว่าจะชอบ (ซ่อน)
        public int doubt;                        // 0..100 ความสับสนในใจช่วงกำลังค้นหาตัวเอง ยิ่งสูงยิ่งยังตอบตัวเองไม่ได้
        public string stage = "";                // "" ยังไม่สงสัย · wondering กำลังค้นหาตัวเอง
        public string orientation = "";          // เพศวิถีที่ผู้เล่นยอมรับระหว่างเล่น: lesbian · gay · bisexual · questioning ("" = ใช้ค่าตอนสร้างตัวละคร)
        public int pullStudentId = -1;           // คนที่ทำให้ใจเริ่มหวั่นไหว
        public int nextSceneTurn;                // เทิร์นที่ฉากค้นพบตัวเองเด้งได้อีก
        public List<int> npcOut = new List<int>();          // NPC ที่เคยยังไม่เปิดตัว แล้วเปิดตัวแล้ว
        public List<int> npcAwakened = new List<int>();     // NPC ใจลื่นไหลที่ค้นพบว่ารู้สึกพิเศษกับผู้เล่น
        public List<int> npcSettled = new List<int>();      // NPC ใจลื่นไหลที่สรุปกับตัวเองว่าเป็นแค่เพื่อน
    }

    /// <summary>เส้นหัวใจระหว่างผู้เล่นกับ NPC 1 คน (สร้างเมื่อเริ่มมีความรู้สึกฝั่งใดฝั่งหนึ่ง)</summary>
    [Serializable]
    public class RomanceLink
    {
        public int studentId = -1;
        public int playerFeel;                   // 0..100 ผู้เล่น→NPC (โตจากทางเลือกสายหัวใจที่ผู้เล่นกดเองเท่านั้น)
        public int npcFeel;                      // 0..100 NPC→ผู้เล่น (ซ่อน)
        public string stage = "";                // "" ยังไม่คบ · dating · ex
        public bool secret;                      // คบกันแบบรู้กันสองคน
        public int affection = 60;               // ความแน่นแฟ้นของคู่ตอนคบ 0..100
        public string wave = "";                 // คลื่นอารมณ์ระหว่างคบ: sweet · sulk · jealous · distant · pause
        public int waveTurn = -1;                // เทิร์นที่คลื่นนี้เริ่ม
        public int suspicion;                    // ความระแวงสะสมของแฟน 0..100
        public int leakPoints;                   // แต้มเสี่ยงความลับหลุด (แฟนลับหรือคบซ้อน)
        public int datingSince = -1;
        public int lastContactTurn = -1;         // เทิร์นล่าสุดที่ได้คุยหรือทำอะไรด้วยกัน
        public int lastDateTurn = -1;
        public int dateCount;
        public List<string> dateLog = new List<string>(); // กิจกรรมที่ไปด้วยกันตอนคบ (นับที่ประจำของคู่เรา)
        public string ritualId = "";             // ที่ประจำของคู่เรา
        public int ritualWeek;                   // สัปดาห์ล่าสุดที่ใช้ส่วนลดพลังงานของที่ประจำ
        public int confessTurn = -99;            // เทิร์นล่าสุดที่ผู้เล่นสารภาพ
        public int rejectedTurn = -99;           // เทิร์นล่าสุดที่ถูกปฏิเสธ
        public bool npcConfessed;                // NPC เคยสารภาพกับผู้เล่นแล้ว
        public int npcConfessTurn = -99;
        public int breakupTurn = -99;
        public bool breakupByPlayer;
        public string exFlavor = "";             // kind · lingering · shattered
        public string origin = "";               // เส้นทางรักจากความสัมพันธ์เดิม: frenemy · sworn · seatmate · senior · wealth · enemies_to_lovers · protector_healer · toxic_hate_love · teasing_crush
        public bool rebound;                     // เริ่มคบตอนยังไม่หายอกหักจากคนก่อน
        public int toxicity;                     // 0..100 ความเป็นพิษ/รักแรงเกลียดแรง (เส้นทาง toxic_hate_love)
        public bool isRedeemed;                  // เคยเกลียดกันหนักแล้วกลับใจคืนดี (enemies_to_lovers)
        public bool teaseSpark;                  // แกล้งกันเบา ๆ จนเริ่มหวั่นไหว (teasing_crush)
        public int traitShifts;                  // ชอยส์จุดเปลี่ยนนิสัยที่เกิดกับคู่นี้แล้ว (สูงสุด 2)
        public string goal = "";                 // เป้าหมายคู่: clean_term · same_room
        public int goalTerm;                     // เทอม (clean_term) หรือปีการศึกษา (same_room) ที่ตั้งเป้าไว้
        public bool familyApproved;              // บ้านแฟนยอมรับแล้ว
        public PromiseRecord familyPromise = new PromiseRecord(); // สัญญากับบ้านแฟน (kind = partner_family)
        public bool cheating;                    // NPC แอบปันใจ (ซ่อน)
        public int cheatWithId = -1;
        public int lastEchoTurn = -99;           // เทิร์นล่าสุดที่ความทรงจำหัวใจเด้ง
        public string memoryChoice = "";         // หลังเลิก: drawer (เก็บเข้าลิ้นชัก) · keep (เก็บความทรงจำดี ๆ ไว้)
        public int crushSince = -1;              // เทิร์นที่ผู้เล่นเริ่มเผลอใจ (ใช้จังหวะคู่แข่งหัวใจ)
        public int suspectId = -1;               // คนที่ทำให้แฟนระแวง
        public int familyBanUntil = -1;          // บ้านแฟนสั่งห้ามไปเที่ยวด้วยกันถึงเทิร์นนี้
        public bool familyBanMine;               // คำสั่งห้ามมาจากบ้านผู้เล่นเอง (คบห่างหลายชั้นแล้วผู้เล่นเป็นรุ่นน้อง)
        public int gapTeaseTurn = -100;          // เทิร์นล่าสุดที่เพื่อนแซวเรื่องห่างหลายชั้น
        public bool gapFamilyDone;               // บ้านเป็นห่วงเรื่องห่างหลายชั้นไปแล้วในการคบรอบนี้
        public int pactBestieId = -1;            // เพื่อนสนิทที่ชอบคนเดียวกัน
        public string pactKind = "";             // gave_way (เปิดทางให้เพื่อน) · fair (แข่งกันแฟร์ ๆ) · secret (แอบจีบลับหลัง)
        public int promiseDateBy = -1;           // สัญญาว่าจะพาไปเที่ยวหลังสอบภายในเทิร์นนี้
        public bool reunionReady;                // แฟนเก่าตอบกลับดีตอนทักไปหา เปิดฉากกลับมาคุยกันใหม่ได้
    }

    /// <summary>ฉากหัวใจหลายจังหวะหรือเหตุการณ์ทางแยก 1 ฉาก</summary>
    [Serializable]
    public class RomanceScene
    {
        public int id;
        public string sceneId = "";              // RomanceCatalog.Scenes
        public int studentId = -1;               // คนหลักของฉาก
        public int otherId = -1;                 // คนที่สองที่เกี่ยวข้อง (คู่แข่ง เพื่อนสนิท ฯลฯ)
        public int arg = -1;
        public int beat;                         // จังหวะปัจจุบัน (เริ่ม 0)
        public int score;                        // แต้มสะสมจากคำตอบทุกจังหวะ
        public string picks = "";                // ตัวเลือกที่เลือกแต่ละจังหวะ คั่นด้วยจุลภาค
        public string result = "";               // ผลกลางฉาก เช่น yes · no (ฉากสารภาพ)
        public int turn;
    }
}
