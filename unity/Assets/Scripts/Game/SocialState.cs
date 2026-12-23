using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// โครงสร้างข้อมูลระบบความสัมพันธ์โฉมใหม่ (เซฟผ่าน JsonUtility ได้ 100%)
    /// เก็บกระเป๋าของขวัญ หนี้สิน กิจกรรมที่นัดรอจบเทิร์น คิวผลสะท้อนระยะยาว และเหตุการณ์สุ่มหลังจบเทิร์น
    /// </summary>
    [Serializable]
    public class SocialState
    {
        public bool npcResetV1;                  // ล้างค่าสี พรรค และชมรมของ NPC เป็นกรอบว่างชั่วคราว (รองรับเซฟเก่า)
        public bool traitsMigratedV1;            // อัปเกรดนิสัยสมจริงให้ NPC ในเซฟเก่า
        public bool relMinBaselineFixV1;         // ล้างค่าต่ำสุดที่บันทึกผิดจากค่าเริ่มต้นตอนรู้จักกัน (ทำให้ติดสถานะพิเศษผิด)
        public int nextMemoryId = 1;
        public int nextLoanId = 1;
        public int nextConsequenceId = 1;
        public int totalRepaidLoans;             // จำนวนครั้งที่ผู้เล่นคืนเงินเพื่อนตรงเวลา
        public int totalDefaultedLoans;          // จำนวนครั้งที่ผู้เล่นเบี้ยวหนี้หรือคืนช้าจนเสียเครดิต
        public int totalMemoriesCreated;
        public int totalEchoesTriggered;

        public List<InventoryStack> inventory = new List<InventoryStack>();
        public List<LoanRecord> loans = new List<LoanRecord>();
        public List<ScheduledActivity> scheduledActivities = new List<ScheduledActivity>();
        public List<DelayedConsequence> delayedQueue = new List<DelayedConsequence>();
        public PendingSocialEvent pendingEvent = new PendingSocialEvent();          // ใบที่ผู้เล่นกำลังตอบ
        public List<PendingSocialEvent> eventQueue = new List<PendingSocialEvent>(); // ใบถัดไปของเทิร์นนี้ (SocialSystem.TryQueueEvent)

        // ---------- Suite A + B: แรงกดดัน การเรียน ↔ เพื่อน, คำสัญญาเจรจา, ข่าวกรอง, Shuffle Bag & Mini-Arc ----------
        public int socialIsolationStreak;        // จำนวนเทิร์นติดกันที่ไม่ได้คุย/ทำกิจกรรมกับเพื่อน
        public bool burnoutActive;               // ภาวะหมดไฟ/โดดเดี่ยว (ลด 📘 และลดการจำเนื้อหา)
        public int detentionUntilTurn = -1;      // เทิร์นสิ้นสุดการกักตัวซ่อมหลังเลิกเรียน
        public int groundingUntilTurn = -1;      // เทิร์นสิ้นสุดการถูกที่บ้านสั่งงดเที่ยวนอกโรงเรียน
        public int allowancePenaltyPct;          // เปอร์เซ็นต์หักค่าขนมรายสัปดาห์ (0..50)
        public int allowancePenaltyUntilTurn = -1;
        public int heavyStudyStreak;             // โหมเรียนติดกันกี่เทิร์น (Cross-Fatigue)
        public int heavyPlayStreak;              // โหมเที่ยว/คุยหนักติดกันกี่เทิร์น (Cross-Fatigue)
        public int missedHomeworkStreak;         // จำนวนงานที่พลาดส่งสะสม (กระตุ้นครู/พ่อแม่เรียกคุย)
        public int lastNpcPingTurn = -99;        // เทิร์นล่าสุดที่ NPC เป็นฝ่ายทัก/แวะมาหาผู้เล่นก่อน

        public List<string> recentEventIds = new List<string>();
        public List<EventCooldown> eventCooldowns = new List<EventCooldown>();
        public List<PromiseRecord> promises = new List<PromiseRecord>();
        public List<IntelHint> intelHints = new List<IntelHint>();
        public SocialMiniArc activeArc = new SocialMiniArc();
        public List<StoryMark> storyLog = new List<StoryMark>();                // เรื่องประจำวันที่เคยเกิดกับใครเมื่อไร
        public List<StoryFollowUp> storyFollowUps = new List<StoryFollowUp>();  // ตอนต่อและผลระยะยาวที่ยังไม่ถึงเวลา

        // ---------- NPC Clique Ecosystem, Persistent Peer Graph & Player Multi-Clique Standing ----------
        public int nextCliqueId = 1;
        public int playerPrimaryCliqueId = -1;                  // -1 = Floater (อิสระ)
        public List<int> playerSecondaryCliqueIds = new List<int>(); // แก๊งสำรองไม่จำกัดจำนวน
        public int doubleAgentSuspicion;                        // 0..100 ความระแวงนกสองหัวเมื่อแอบอยู่แก๊งคู่กัดพร้อมกัน
        public List<CliqueRecord> cliques = new List<CliqueRecord>();
        public List<NpcPeerEdge> peerEdges = new List<NpcPeerEdge>();
        public List<PlayerCliqueUpkeep> cliqueUpkeeps = new List<PlayerCliqueUpkeep>();
        public List<int> initializedCliqueRooms = new List<int>(); // roomId ที่สร้างแก๊งและ Peer Graph แล้ว (Tier 1 LOD)

        // ---------- ชีวิต NPC ทั้งโรงเรียน + คำชวนตอนเริ่มเทิร์น (2026-12-02) ----------
        public bool wholeSchoolLifeV1;                          // สร้างแก๊งและเส้นสัมพันธ์ให้ทุกห้องแล้ว (เซฟเก่าเริ่มสร้างตอนเดินเทิร์นแรก)
        public List<NpcInvite> pendingInvites = new List<NpcInvite>(); // คำชวนที่รอผู้เล่นตอบในเทิร์นนี้ (การ์ดเด้ง)
        public List<GossipItem> gossipPool = new List<GossipItem>();   // เรื่องเด่นในชีวิต NPC ที่เพื่อนสนิทเอามาเล่าได้ (เก็บล่าสุด 60 เรื่อง)
        public int lastInviteTurn = -99;
        public PlayerActivityReputation activityRep = new PlayerActivityReputation();
        // Persist undelivered activity offers, not the relationship deltas that created them.
        public List<NpcInvite> activityInviteOffers = new List<NpcInvite>();
        public List<TopicUse> topicUses = new List<TopicUse>();       // หัวข้อคุยที่ผู้เล่นเลือกบ่อย (จางลงตามเวลา) ใช้เรียงหน้าคุย · TalkDeck

        // ---------- ระบบความเกลียดชัง การสอบสวน และความขัดแย้งระดับแก๊ง/ห้อง (Hostility Patch) ----------
        public bool npcRecoveryV1;
        public bool npcToxicInitV1;                                     // กำหนด NPC สายบูลลี่ 10-15% ให้เซฟเก่าแล้ว
        public bool hostilityV2;                                        // ย้ายเซฟเข้าระบบความเกลียดฉบับเขียนใหม่แล้ว (ระดับ 4 ขั้น ป้าย 2 แบบ ระดับเป็นที่สงสัย)
        public PendingInvestigation investigation = new PendingInvestigation();
        public List<BullyIncident> recentIncidents = new List<BullyIncident>();
        public List<CliqueHostility> cliqueHostilities = new List<CliqueHostility>();
        public int classHostility;                                      // 0..100 ความเกลียดชังระดับห้อง/ชั้นต่อผู้เล่น
        public int lastBullyEventTurn = -99;                            // กันอีเวนต์บูลลี่/กรรมตามสนองเด้งถี่เกินไป
        public int lastGuidanceHealTurn = -99;                          // เทิร์นล่าสุดที่ครูแนะแนวช่วยเยียวยาภาวะซึมเศร้า
        public int lastInvestigationCloseTurn = -99;                    // เทิร์นล่าสุดที่ปิดห้องสอบสวน (เว้นระยะไม่ให้เปิดคดีใหม่ติดกันทุกวัน)
        public bool minorWarningUsed;                                   // เคยใช้สิทธิ์ตักเตือนความผิดเบาครั้งแรกโดยไม่ลงทัณฑ์บนแล้ว

        // ---------- แคชระหว่างเล่น (ไม่เซฟ สร้างใหม่หลังโหลด) ----------
        [NonSerialized] public bool relationsNormalized;                        // ปรับ Relation จากเซฟเก่าแล้วในการโหลดครั้งนี้
        [NonSerialized] public Dictionary<int, CliqueRecord> cliqueIndex;
        [NonSerialized] public int cliqueIndexCount = -1;
        [NonSerialized] public Dictionary<long, NpcPeerEdge> edgeIndex;         // (a,b) -> edge
        [NonSerialized] public Dictionary<int, List<NpcPeerEdge>> edgeAdjacency; // studentId -> edge ทั้งหมดของคนนั้น
        [NonSerialized] public int edgeIndexCount = -1;                         // จำนวน peerEdges ตอนสร้างแคช
    }

    /// <summary>ผู้เล่นเลือกคุยหัวข้อนี้บ่อยแค่ไหน (น้ำหนักจางลงราว 15% ต่อสัปดาห์)</summary>
    [Serializable]
    public class TopicUse
    {
        public string id = "";                  // id หัวข้อ หรือ "neg:" + id คำพูดทางลบ
        public int tone;                        // 0 กลาง · 1 หวาน · 2 ร้อน
        public float weight;                    // น้ำหนักสะสม ณ lastTurn
        public int lastTurn;
    }

    /// <summary>คำชวนจาก NPC ที่เด้งเป็นการ์ดตอนเริ่มเทิร์น</summary>
    [Serializable]
    public class NpcInvite
    {
        public string kind = "chat";            // chat · activity · tutor · help · gossip
        public int studentId = -1;
        public int arg = -1;                    // วิชา (tutor) · index ใน gossipPool (gossip)
        public string activityId = "";          // กิจกรรมที่ชวน (activity)
        public string reason = "";              // known · friend_of · same_club · needs_tutor · fame · random
        public int reasonArg = -1;              // เช่น studentId ของเพื่อนที่เชื่อมกัน (friend_of)
        public int turn;
    }

    /// <summary>เรื่องเด่นในชีวิต NPC สำหรับเพื่อนสนิทเอามาเล่า</summary>
    [Serializable]
    public class GossipItem
    {
        public string key = "";                 // fight · reconciled · new_best · failed_exam · top_exam · coup · left_gang · switched_group
        public int a = -1, b = -1;              // studentId ที่เกี่ยวข้อง
        public int arg = -1;
        public int turn;
        public bool told;                       // เพื่อนเล่าให้ผู้เล่นฟังไปแล้ว
    }

    [Serializable]
    public class CliqueRecord
    {
        public int id;
        public int homeRoomId = -1;
        public string customName = "";                          // ชื่อแก๊งที่ผู้เล่นตั้ง หรือ "" (แปลตาม vibeTag)
        public string dominantGroup = "ordinary";               // nerd · troll · jock · artist · activist · ordinary · mixed
        public string vibeTag = "canteen_chill";                // front_row_study · back_row_chaos · varsity_pack · window_creatives · council_crew · canteen_chill · player_crew
        public int leaderId = -1;
        public List<int> memberIds = new List<int>();
        public List<int> rivalCliqueIds = new List<int>();
        public List<int> allyCliqueIds = new List<int>();
        public int cohesion = 72;                               // 0..100 ความเหนียวแน่น (< 28 เสี่ยงแตกวง/ไล่สมาชิก)
        public int status = 50;                                 // 0..100 อิทธิพลในห้องเรียน
        public int lastActivityTurn = -1;
        public string lastActivityKey = "";
        public bool playerFounded;
    }

    [Serializable]
    public class NpcPeerEdge
    {
        public int a;                                           // studentId ฝั่งค่าน้อยกว่า
        public int b;                                           // studentId ฝั่งค่ามากกว่า
        public int bond;                                        // -100..+100 (>=65 bestie, 25..64 clique, <=-30 rival)
        public int trust = 50;                                  // 0..100
        public int tension;                                     // 0..100 ความตึงเครียดสะสม
        public int hate;                                        // 0..100 ความเกลียดชังระหว่าง NPC ด้วยกัน
        public int bullyCount;                                  // จำนวนครั้งที่เกิดการกลั่นแกล้งระหว่างคู่นี้
        public string label = "acquaintance";                   // bestie · clique · study_partner · acquaintance · annoyed · rival · ex_friend
        public int lastEventTurn = -1;
    }

    [Serializable]
    public class PlayerCliqueUpkeep
    {
        public int cliqueId;
        public int lastInteractTurn;
        public int standing = 55;                               // 0..100 เครดิตผู้เล่นในแก๊งนี้ (< 20 หลุดจากแก๊ง)
    }

    [Serializable]
    public class EventCooldown
    {
        public string eventId = "";
        public int untilTurn;
    }

    [Serializable]
    public class PromiseRecord
    {
        public int id;
        public string kind = "";                 // teacher_grade · parent_grade
        public int targetStudy;                  // เป้าหมายค่าการเรียนที่ต้องทำให้ถึง
        public int negotiatedTurn;
        public int deadlineTurn;
        public bool resolved;
        public bool kept;
    }

    [Serializable]
    public class IntelHint
    {
        public string kind = "";                 // exam_tip · pop_quiz_warn · teacher_mood
        public int subjectIndex = -1;
        public int sourceStudentId = -1;
        public int createdTurn;
        public int expiresTurn;
        public bool used;
    }

    [Serializable]
    public class SocialMiniArc
    {
        public bool active;
        public string arcId = "";                // arc_clique_split · arc_school_rumor · arc_birthday_fund
        public int stage;                        // 1..3
        public int primaryStudentId = -1;
        public int secondaryStudentId = -1;
        public int nextTurn;
        public int branchFlag;                   // ค่าแนวทางที่ผู้เล่นเลือกในตอนก่อนหน้า
    }

    /// <summary>ของในกระเป๋าผู้เล่นสำหรับระบบให้ของเพื่อน (ทำโครงไว้ก่อน เตรียมเพิ่มสินค้าภายหลัง)</summary>
    [Serializable]
    public class InventoryStack
    {
        public string itemId = "";
        public int count;
    }

    /// <summary>ความทรงจำร่วมกันระหว่างผู้เล่นกับ NPC 1 เหตุการณ์ ใช้รื้อฟื้นข้ามสัปดาห์/เดือน</summary>
    [Serializable]
    public class SocialMemory
    {
        public int id;
        public int week;
        public int day;
        public int turn;
        public string kind = "";                 // talk · activity · loan · repay · default · tutor · copy · event · gift · crisis · mention
        public string topicId = "";              // รหัสหัวข้อคุย กิจกรรม หรือเหตุการณ์
        public string subParam = "";             // พารามิเตอร์เจาะจง เช่น รหัสประเทศ วิชา หรือยอดเงิน
        public int tone;                         // 0..100 น้ำเสียง
        public int style;                        // 0..100 ความสุภาพ..หยาบโลน
        public int mentionId = -1;               // studentId ของเพื่อนที่ถูกกล่าวถึง (-1 = ไม่มี)
        public int mentionSlant = 50;            // 0 นินทา .. 100 ชื่นชม
        public int sentiment;                    // -100..+100 ความประทับใจของ NPC ต่อความทรงจำนี้
        public bool recalled;                    // เคยถูกหยิบมารื้อฟื้นในการคุยหรือเหตุการณ์ภายหลังแล้วหรือยัง
        public bool longImpact;                  // เป็นความทรงจำฝังใจระยะยาว (จะไม่ถูกลบเมื่อตัดคิว)
        public string summaryKey = "";           // คีย์ข้อความสรุป (GameText.Feed)
        public string[] summaryArgs = new string[0];
        // ความทรงจำจากกิจกรรม (ActivityMemorySystem) · เซฟเก่าได้ "" กับ 0
        public string memoryTag = "";            // flawless_win · clutch_comeback · nemesis_streak · undo_mercy · crisis_anchor_moment ...
        public int intensity;                    // 1 ทั่วไป · 2 ฝังใจ · 3 ไม่มีวันลืม (ไม่ถูกลบ สูงสุด 6 ต่อคน) · 0 = เซฟเก่า (ดู ActivityMemorySystem.Intensity)
    }

    /// <summary>สถิติการทำกิจกรรมหนึ่งอย่างกับ NPC หนึ่งคน (สร้างเมื่อเล่นด้วยกันครั้งแรกเท่านั้น)</summary>
    [Serializable]
    public class ActivityPairStat
    {
        public string activityId = "";
        public int playCount;
        public int wins, losses, draws;          // เฉพาะมินิเกมที่มีแพ้ชนะ (ผู้เล่นชนะ / NPC ชนะ / เสมอ)
        public int streak;                       // >0 ผู้เล่นชนะติด · <0 NPC ชนะติด
        public int greatCount, roughCount;
        public int mercyGiven;                   // ผู้เล่นออมมือ ยอมให้เดินใหม่ หรือปลอบใจระหว่างเล่น
        public int mercyReceived;                // NPC ออมมือให้ผู้เล่น
        public int harshCount;                   // ผู้เล่นจัดหนัก แซวแรง หรือไม่ยอมตามคำขอ
        public int lastTurn = -1;
        public int weekId = -1, weekPlays;       // นับครั้งที่เล่นในสัปดาห์เดียวกัน (กันฟาร์มชื่อเสียง)
        public int avoidUntilTurn = -1;          // > เทิร์นปัจจุบัน = NPC ขอพักกิจกรรมนี้กับผู้เล่น
        public string avoidTag = "";             // เหตุผลที่ขอพัก: meltdown · betrayal · cursed
        public int lastMakeUpTurn = -99;         // เทิร์นล่าสุดที่ผู้เล่นไปง้อเรื่องกิจกรรมนี้ (ง้อได้วันละครั้ง)
        public string bondLabel = "";            // "" · regular (ประจำคู่เรา) · rival_game (คู่ปรับ) · safe_space (ที่พักใจ) · cursed (เล่นทีไรตีกัน)
        public int lastConsequenceTurn = -99;    // ผลสะท้อนจากกิจกรรมของคู่นี้ได้สัปดาห์ละครั้ง
    }

    /// <summary>ภาพลักษณ์ของผู้เล่นจากการทำกิจกรรม ส่งผลถึง NPC คนอื่นทั้งโรงเรียน</summary>
    [Serializable]
    public class PlayerActivityReputation
    {
        public bool init;                        // ตั้งค่าเริ่มต้นแล้ว (เซฟเก่าได้ false แล้วค่อยตั้ง sportsmanship = 50)
        public int sportFame, boardFame, partyFame, chillFame; // 0..100
        public int sportsmanship;                // 0..100 (ต่ำ = เล่นโหดไม่ไว้หน้า · สูง = น้ำใจนักกีฬา)
        public string titleId = "";              // ฉายาที่โรงเรียนเรียกตอนนี้
    }

    /// <summary>ผลสะท้อนระยะยาวที่รอทำงานข้ามเทิร์น (มีทั้งแบบเงียบและแบบเปิดเผย)</summary>
    [Serializable]
    public class DelayedConsequence
    {
        public int id;
        public int sourceStudentId = -1;         // เพื่อนต้นเรื่อง
        public int targetStudentId = -1;         // เพื่อนปลายทางที่ได้รับผล (เช่น คนที่ถูกกล่าวถึง หรือเพื่อนสนิทของเขา)
        public int createdTurn;
        public int triggerTurn;                  // เทิร์นที่จะเกิดผล (อาจห่าง 2..36 เทิร์น = หลายสัปดาห์ถึงหลายเดือน)
        public string kind = "";                 // silent_reflect · talk_callback · rumor_leak · praise_ripple · debt_ripple · crisis_bond · favor_return · grudge_flare
        public string topicId = "";
        public string subParam = "";
        public int deltaClose;
        public int deltaTrust;
        public int deltaRespect;
        public int deltaPain;
        public int deltaHappiness;
        public bool isSilent;                    // true = เปลี่ยนสถานะเงียบ ๆ ไม่แจ้งฟีด · false = เปิดเผยในฟีดและบันทึกความทรงจำ
        public bool resolved;
    }

    /// <summary>กิจกรรมที่นัดกับเพื่อนในวันนี้ รอประมวลผลและแจ้งผลตอบรับหลังกด "ต่อไป"</summary>
    [Serializable]
    public class ScheduledActivity
    {
        public int studentId = -1;
        public string activityId = "";           // SocialCatalog.InSchoolActivities / OutSchoolActivities
        public bool isOutOfSchool;
        public int scheduledTurn;
        public int moneyPaid;
        public int energyPaid;
        public bool isDate;                      // ชวนไปกันสองคน (เดต) · RomanceSystem
    }

    /// <summary>ประวัติการยืมเงินเพื่อน พร้อมกำหนดชำระคืน</summary>
    [Serializable]
    public class LoanRecord
    {
        public int id;
        public int lenderId = -1;
        public int amount;
        public int requestedAmount;              // จำนวนที่ขอเดิม (ใช้เทียบว่าเพื่อนต่อรองลดยอดหรือไม่)
        public int borrowedTurn;
        public int dueTurn;
        public bool repaid;
        public bool defaulted;
        public bool reminderSent;
    }

    /// <summary>เหตุการณ์สุ่มประจำวันหลังกดปุ่ม "ต่อไป" (มีทั้งแถบ Slide และการเลือกชอยส์)</summary>
    [Serializable]
    public class PendingSocialEvent
    {
        public bool active;
        public string eventId = "";              // 30 แม่แบบเหตุการณ์ (Reactive / Mini-Arc / Dilemma / Slice-of-Life)
        public int primaryStudentId = -1;
        public int secondaryStudentId = -1;
        public int turnKey;                      // turn + 1
        public int arcStage;                     // 0 = ทั่วไป · 1..3 = ตอนที่ของ Mini-Arc
        public string contextTag = "";           // แท็กบริบทเพิ่มเติม (เช่น วิชา หรือประเภทสัญญา)
        public int teacherId = -1;               // ครูในเรื่อง (เรื่องประจำวันจาก DailyStorySystem)
    }

    /// <summary>สมาชิกในผังครอบครัวของ NPC (สังเคราะห์เชิงกำหนดตามเมล็ดโลกและฐานะ)</summary>
    public sealed class NpcFamilyMember
    {
        public string RelationKey;               // father · mother · older_brother · older_sister · younger_brother · younger_sister · grandma · grandpa · aunt · uncle
        public string JobId;                     // CreationCatalog.Jobs (หรือ "student" / "retired")
        public int Age;
        public bool LivesTogether;
        public string BondTone;                  // warm · strict · busy · distant
    }

    /// <summary>สรุปโครงสร้างครอบครัวของ NPC 1 คน (เข้าถึงได้เมื่อเป็นเพื่อนสนิทขึ้นไป)</summary>
    public sealed class NpcFamilyTree
    {
        public string HouseholdKey;              // nuclear · extended · single_parent · with_relatives
        public string AtmosphereKey;             // warm · strict_academic · busy_working · frugal_tight · high_expectation
        public List<NpcFamilyMember> Members = new List<NpcFamilyMember>();
    }

    /// <summary>โหนดความสัมพันธ์ใน Relationship Tree ของ NPC 1 คน</summary>
    public sealed class NpcRelationNode
    {
        public int StudentId;
        public string LinkKind;                  // bestie · clique · study_mate · acquaintance · tension · rival
        public int UnlockTier;                   // 1: รู้จัก · 2: เพื่อนสนิท · 3: สนิทและไว้ใจมาก ๆ ๆ
    }

    /// <summary>ผังเครือข่ายความสัมพันธ์ของ NPC 1 คน</summary>
    public sealed class NpcRelationshipTree
    {
        public string CircleArchetypeKey;        // ประเภทกลุ่มสังคมของ NPC
        public string PlayerPositionKey;         // ตำแหน่งของผู้เล่นในสายตากลุ่มของเขา
        public List<NpcRelationNode> Nodes = new List<NpcRelationNode>();
    }

    /// <summary>สถานะการเรียกสอบสวนโดยครูประจำชั้น / ครูฝ่ายปกครอง (เดินเรื่องหลายจังหวะใน Modal)</summary>
    [Serializable]
    public class PendingInvestigation
    {
        public bool active;                      // มีคดีอยู่ (ระหว่างสืบเงียบหรือรอเปิดห้องสอบสวน)
        public int openTurn = -1;                // เทิร์นที่ห้องสอบสวนเปิด ก่อนหน้านั้นครูสืบเงียบ ผู้เล่นไม่รู้ตัว (แกน G ข้อ G1)
        public bool hinted;                      // ขึ้นสัญญาณบาง ๆ ในฟีดแล้ว (เฉพาะผู้เล่นไหวพริบสูง)
        public int caseCount = 1;                // จำนวนเรื่องที่รวมเป็นคดีเดียว (ฟ้องซ้ำระหว่างสืบจะรวมคดี)
        public int accuserId = -1;               // studentId ของ NPC ผู้ฟ้อง
        public int teacherId = -1;               // teacherId ของครูผู้สอบสวน (ฝ่ายปกครองหรือครูประจำชั้น)
        public List<int> witnessIds = new List<int>();
        public string incidentKind = "";         // รหัสการแกล้งหรือหมวดการด่าต้นเหตุ
        public string incidentLabelKey = "";     // คีย์คำแปลของเหตุการณ์ต้นเหตุ
        public int severity = 1;                 // 1 = เบา (+1 ทัณฑ์บน) · 2 = กลาง (+2) · 3 = หนัก (+3)
        public int evidenceScore;                // 0..100 น้ำหนักหลักฐาน (พยาน + ประวัติซ้ำ + บาป)
        public int stage;                        // 0 = ครูแจ้งข้อกล่าวหา · 1 = NPC แย้งกลับ/สรุปคำตัดสิน
        public string playerDefense = "";        // confess · reason · deflect · witnesses · argue
        public bool npcRebutted;                 // NPC มีหลักฐาน/พยานแย้งกลับได้หรือไม่
        public string npcRebuttalKey = "";       // คีย์คำพูดแย้งกลับของ NPC
        public bool resolved;
        public bool escapedPunishment;           // รอดทัณฑ์บนหรือไม่
        public int probationAdded;               // แต้มทัณฑ์บนที่โดนเพิ่มจริง
        public int conductDelta;                 // คะแนนความประพฤติที่เสีย
        public int detentionTurns;               // จำนวนเทิร์นที่โดนกักตัว
        public string outcomeKey = "";           // คีย์ข้อความสรุปผล
    }

    /// <summary>บันทึกหลักฐานวีรกรรมด่า/บูลลี่ล่าสุด ใช้ให้ NPC แย้งกลับในห้องสอบสวนและคิดผลกรรม</summary>
    [Serializable]
    public class BullyIncident
    {
        public int turn;
        public int actorId = -1;                 // ผู้ก่อเหตุ (player.studentId หรือ NPC)
        public int victimId = -1;                // เหยื่อ
        public string kind = "";                 // bully action id หรือ negative talk category
        public int severity = 1;                 // 1..3
        public bool hasWitness;
        public bool reported;
    }

    /// <summary>ระดับความเกลียดชังของแต่ละแก๊งที่มีต่อผู้เล่น</summary>
    [Serializable]
    public class CliqueHostility
    {
        public int cliqueId = -1;
        public int hostility;                    // 0..100 (>= 60 แก๊งเริ่มแบน/ไม่รับเข้า, >= 80 ปะทะ/เอาคืน)
        public int boycottUntilTurn = -1;
    }
}
