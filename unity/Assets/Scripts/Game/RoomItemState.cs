using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    public enum ItemDecayKind { Structural, Consumable, Upkeep }
    public enum ItemRepairChannel { ClassDuty, Maintenance, CouncilBudget }
    /// <summary>โซนย่อยของห้อง · 7 ค่าแรกเป็นของห้องเรียน ค่าถัดไปเป็นของห้องส่วนกลาง (CommonRoomZones) · เซฟและหน้าจออิงลำดับ เพิ่มต่อท้ายเท่านั้น</summary>
    public enum RoomSubZone
    {
        Front, Seating, Wall, Utilities, Entrance, Cleaning, Shared,
        LibCounter, LibShelves, LibSeats, LibMedia, LibAir, LibEntrance,
        LabBench, LabChem, LabTools, LabMake, LabSafety, LabSystems,
        TrDesks, TrCounter, TrOffice, TrLounge, TrWaiting, TrSystems,
        CafStalls, CafDrinks, CafCounter, CafTables, CafWash, CafAir,
        CoopCounter, CoopStationery, CoopUniform, CoopSnacks, CoopGifts, CoopStock,
        InfDesk, InfBeds, InfMeds, InfCare, InfCalm, InfAir,
        ToiSinks, ToiStalls, ToiWalls, ToiPlumbing, ToiAir, ToiEntry,
        SpoField, SpoGym, SpoGear, SpoFit, SpoStands, SpoLocker,
        ClbHall, ClbMusic, ClbArt, ClbMind, ClbStorage, ClbLounge,
        AudStage, AudBooth, AudSeats, AudBackstage, AudFoyer, AudAir,
    }

    /// <summary>
    /// แม่แบบหนึ่งช่องมีของจริงกี่ชิ้นในห้อง: ชิ้นเดียว หรือหนึ่งชิ้นต่อนักเรียนหนึ่งคน (โต๊ะเรียน เก้าอี้นักเรียน)
    /// ใช้แม่แบบเดียวกันทั้ง 90 ห้อง จำนวนชิ้นย่อยตามจำนวนนักเรียนของห้องนั้น (docs/classroom-items.md ส่วนที่ 2)
    /// </summary>
    public enum ItemUnitKind { Single, PerSeat }

    /// <summary>ความเสียหายหนึ่งสาเหตุที่ค้างอยู่ (RoomDamageCatalog.Causes) · byPlayer = ผู้เล่นเป็นคนทำ</summary>
    [Serializable]
    public class RoomCauseRuntime
    {
        public string id = "";
        public int damage;
        public bool byPlayer;
        /// <summary>เทิร์นที่เกิดความเสียหาย (ปล่อยค้าง >= 6 เทิร์นจะลุกลาม) · culpritId = เพื่อนที่ทำพัง (-1 = สึกเอง/ไม่รู้)</summary>
        public int createdTurn = -1;
        public int culpritId = -1;
        public bool escalated;
        public bool patched;
    }

    /// <summary>เหตุการณ์สด / ร่องรอยที่เกิดขึ้นจริงบนสิ่งของในเทิร์นนั้น (ผูกกับ NPC จริงในห้อง)</summary>
    [Serializable]
    public class RoomLiveTrace
    {
        public string id = "";
        public string itemId = "";
        public int unit = -1;
        public int actorId = -1;
        public int rivalId = -1;
        public int turnCreated = -1;
        public bool resolved;
        /// <summary>ผู้เล่นเปิดเห็นเหตุการณ์นี้แล้ว ถ้าปิดแผ่นไปโดยไม่เลือก ระบบจะเลือกให้เอง</summary>
        public bool seen;
    }

    /// <summary>
    /// ค่าที่ดูแลได้ ใช้ร่วมกันทั้งสิ่งของหนึ่งชิ้นและชิ้นย่อยรายคน
    /// สภาพ = 100 − ความเสียหายรวมของทุกสาเหตุ (docs/classroom-items-damage-plan.md ส่วนที่ 2)
    /// </summary>
    [Serializable]
    public class RoomCareRuntime
    {
        public int condition = 60;
        public int lastCaredTurn = -1, repairReadyTurn = -1, lastRiskyTurn = -1;
        /// <summary>เทิร์นและรายการโต้ตอบปกติที่ทำไปแล้วในเทิร์นนั้น (ทำซ้ำเดิมไม่ได้ในวันเดียวกัน)</summary>
        public int interactTurn = -1;
        public List<string> interactedIds = new List<string>();
        public List<RoomCauseRuntime> causes = new List<RoomCauseRuntime>();
        /// <summary>งานซ่อมที่กำลังทำ: สูตรซ่อม สาเหตุ เหลืออีกกี่เทิร์น ภารโรงทำหรือผู้เล่นทำเอง ผู้เล่นช่วยภารโรงแล้วหรือยัง</summary>
        public string jobRepair = "", jobCause = "";
        public int jobTurnsLeft;
        public bool jobHired, jobHelped;
        /// <summary>เพื่อนที่ชวนมาช่วยซ่อมด้วยกัน (-1 = ซ่อมคนเดียว)</summary>
        public int jobHelperId = -1;
        public bool HasJob => !string.IsNullOrEmpty(jobRepair);
    }

    /// <summary>ชิ้นย่อยของสิ่งของแบบรายคน เช่น โต๊ะของนักเรียนหนึ่งคน</summary>
    [Serializable]
    public class RoomUnitRuntime : RoomCareRuntime
    {
        public int studentId = -1;
    }

    [Serializable]
    public class RoomItemRuntime : RoomCareRuntime
    {
        public string id;
        public int tier = 1;
        public bool faultActive, councilFlagged;
        /// <summary>ระดับผลของของหลักที่ขึ้นข่าวไปแล้ว (RoomItemEffects.Notify) กันข่าวซ้ำทุกสัปดาห์</summary>
        public int effectLevelSeen;
        /// <summary>ว่างสำหรับของชิ้นเดียว · ของรายคนเก็บสภาพจริงที่นี่ และ condition ของชิ้นแม่คือค่าเฉลี่ย</summary>
        public List<RoomUnitRuntime> units = new List<RoomUnitRuntime>();
    }

    /// <summary>ของประจำห้องเฉพาะตัว (SchoolRoomsCatalog.Decor) เช่น ตู้ปลา ถ้วยรางวัล สภาพลดทุกสัปดาห์ คนในห้องช่วยดูแลตามนิสัยห้อง</summary>
    [Serializable]
    public class RoomDecorRuntime
    {
        public string id = "";
        public int condition = 80;
        /// <summary>เทิร์นล่าสุดที่ผู้เล่นใช้ของชิ้นนี้ (ใช้ได้เทิร์นละครั้ง)</summary>
        public int usedTurn = -1;
    }

    /// <summary>
    /// เรื่องที่เกิดขึ้นในห้อง (ระบบหลังบ้าน SchoolRoomsSystem) เช่น หัวหน้าห้องใช้เงินกองกลางซ่อมแอร์ เด็กห้องคู่กัดมาแกล้ง
    /// ผู้เล่นเห็นเมื่อเดินเข้าห้องนั้น เก็บไว้ไม่เกิน SchoolRoomsSystem.MaxNotes เรื่อง
    /// </summary>
    [Serializable]
    public class RoomNote
    {
        public string key = "";
        public int actor = -1, other = -1, otherRoom = -1;
        public string itemId = "";
        public int turn = -1;
    }

    [Serializable]
    public class RoomInventory
    {
        public string placeId;
        public int roomId = -1, classFund = 350;
        /// <summary>สภาพห้องที่คิดจากของทุกชิ้นครั้งล่าสุด · แล็บกับห้องพักครูไม่มีอาคารใน World.buildings จึงอ่านจากตรงนี้</summary>
        public int condition = 60;
        /// <summary>นิสัยห้อง (SchoolRoomsCatalog.Vibes) คิดจากนักเรียนในห้องทุกวันจันทร์ ห้องของผู้เล่นก็มี</summary>
        public string vibe = "";
        public List<RoomDecorRuntime> decor = new List<RoomDecorRuntime>();
        /// <summary>ห้องคู่กัด (index ใน World.rooms ชั้นเดียวกัน) -1 = ไม่มี</summary>
        public int rivalRoom = -1;
        /// <summary>ท่าทีของคนห้องนี้ต่อผู้เล่น −100..100 (ห้องอื่นเท่านั้น) ขยับจากสิ่งที่ผู้เล่นทำในห้องนี้</summary>
        public int attitude;
        public int playerVisits, lastVisitTurn = -1;
        /// <summary>แตกของรายคน (โต๊ะ เก้าอี้) แล้วหรือยัง ห้องที่ผู้เล่นยังไม่เคยเข้าเก็บเป็นค่าเฉลี่ยรวมเพื่อให้เซฟเล็ก</summary>
        public bool detailed = true;
        public List<RoomNote> notes = new List<RoomNote>();
        public int lastRecycleTurn = -1, lastDonationTurn = -1;
        /// <summary>ค่าซ่อมของที่ผู้เล่นทำเสียแล้วถูกฟ้อง ต้องชดใช้ถ้าแพ้คดี (InvestigationSystem)</summary>
        public int owedForDamage;
        /// <summary>เพื่อนที่เห็นผู้เล่นทำของเสียแล้วมาบอกตรงๆ รอผู้เล่นตอบ (-1 = ไม่มี)</summary>
        public int pendingWitness = -1, pendingWitnessSeverity, pendingWitnessCost;
        /// <summary>โควต้าโต้ตอบสิ่งของปกติต่อเทิร์น (ไม่นับ Live Trace และการซ่อม)</summary>
        public int interactBudgetTurn = -1, interactBudgetUsed;
        /// <summary>ร่องรอยสด / เหตุการณ์บนสิ่งของในเทิร์นนี้</summary>
        public int liveTraceTurn = -1;
        public List<RoomLiveTrace> liveTraces = new List<RoomLiveTrace>();
        /// <summary>โครงระบบการเมืองเงินกองกลาง (พร้อมเชื่อมกับหัวหน้าห้องและสภานักเรียนในรอบถัดไป)</summary>
        public int fundTrust = 70;
        public int unapprovedFundSpend;
        public int lastFundAuditTurn = -1;
        // ---------- ห้องส่วนกลาง (CommonRoomSystem) ห้องเรียนไม่ใช้ ----------
        /// <summary>ครูผู้ดูแลห้อง (Teacher.id) และงบดูแลห้องของโรงเรียน</summary>
        public int caretakerId = -1, careBudget = 600;
        /// <summary>ของที่ผู้เล่นแจ้งครูผู้ดูแลไว้ เลื่อนขึ้นในคิวซ่อม</summary>
        public List<string> reported = new List<string>();
        /// <summary>สัปดาห์ล่าสุดที่แจ้งซ่อมแล้วครูนับถือเพิ่ม และเทิร์นล่าสุดที่อาสาช่วยซ่อม</summary>
        public int reportRewardWeek = -1, volunteerTurn = -1;
        public List<RoomItemRuntime> items = new List<RoomItemRuntime>();
    }
}
