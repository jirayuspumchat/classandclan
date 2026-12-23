using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ตัวนับจำนวนครั้งที่ทำกิจกรรมในสถานที่ (ใช้แทน Dictionary เพื่อให้ JsonUtility เซฟได้ตรง ๆ)
    /// </summary>
    [Serializable]
    public class PlaceActionCounter
    {
        public string id = "";
        public int count;
    }

    /// <summary>
    /// สถิติการเข้าใช้งานแต่ละสถานที่ (ใช้วัดความคุ้นเคย เงื่อนไขปลดล็อก และสถิติผู้เล่น)
    /// </summary>
    [Serializable]
    public class PlaceVisitRecord
    {
        public string placeId = "";
        public int visits;
        public int lastTurn = -1;
    }

    /// <summary>
    /// อีเวนต์เฉพาะจุดที่กำลังรอผู้เล่นเลือกคำตอบในสถานที่ (เซฟลง JsonUtility ได้ตรง ๆ)
    /// </summary>
    [Serializable]
    public class PendingPlaceEvent
    {
        public string eventId = "";
        public string placeId = "";
        public int studentId = -1;       // -1 หากไม่ได้ผูกกับนักเรียน
        public int teacherId = -1;       // -1 หากไม่ได้ผูกกับครู
        public int otherId = -1;         // นักเรียนคนที่สองในเรื่องของห้องโซน 2 กับ 3
        public string detail = "";       // ชื่อหรือเรื่องจริงที่อ้างถึง
        public int turn = -1;

        public bool Active => !string.IsNullOrEmpty(eventId) && !string.IsNullOrEmpty(placeId);
    }

    /// <summary>
    /// สถานะทั้งหมดของระบบสถานที่ที่เซฟลง GameState (รองรับเซฟเก่าที่ฟิลด์นี้เป็น null ผ่าน PlaceSystem.Ensure)
    /// </summary>
    [Serializable]
    public class PlaceState
    {
        public List<RoomInventory> roomInventories = new List<RoomInventory>();
        /// <summary>ห้องเรียนอีก 89 ห้องที่ไม่ใช่ห้องของผู้เล่น (SchoolRoomsSystem) roomId = Room.id</summary>
        public List<RoomInventory> schoolRooms = new List<RoomInventory>();
        /// <summary>สัปดาห์ล่าสุดที่จำลองห้องอื่นไปแล้ว กันจำลองซ้ำ และเดือนล่าสุดที่ประกาศห้องสะอาดประจำเดือน</summary>
        public int schoolRoomsWeek = -1, cleanAwardMonth = -1;
        /// <summary>ห้องที่ผู้เล่นกำลังเดินดูอยู่ เก็บเป็น index + 1 (0 = ห้องตัวเอง) ไม่ลงเซฟ เปิดเกมใหม่กลับห้องตัวเองเสมอ</summary>
        [NonSerialized] public int visitFocus;
        /// <summary>ห้องส่วนกลางที่เปิดหน้าอยู่ (null = ห้องเรียน) ระบบสิ่งของทุกตัวใช้ห้องนี้ · ไม่ลงเซฟ ขึ้นเทิร์นใหม่ล้างเสมอ (CommonRoomSystem)</summary>
        [NonSerialized] public string placeFocus;
        /// <summary>ระบบห้องสมุด (LibrarySystem) เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก</summary>
        public LibraryState library;
        /// <summary>ศูนย์แล็บวิทย์-คอม (LabSystem) เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก</summary>
        public LabState lab;
        /// <summary>ห้องพักครูและฝ่ายวิชาการ (StaffRoomSystem) เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก</summary>
        public StaffRoomState staff;
        /// <summary>เวรห้องเรียนของผู้เล่น (ClassDutySystem) เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก</summary>
        public ClassDutyState duty;
        // --- ห้องโซน 2 กับโซน 3 (docs/zone2-3-rooms.md) เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก ---
        public DaySlotState slots;
        public AilmentState ailment;
        public SchoolIssueState issues;
        public CafeteriaState cafeteria;
        public CoopState coop;
        public InfirmaryState infirmary;
        public ToiletsState toilets;
        public SportsState sports;
        public ClubZoneState clubZone;
        public AuditoriumState auditorium;
        public string activeSection = "school"; // school · outside
        public int turnTracker;                 // เก็บเป็น turn + 1 (0 = ยังไม่เคย) เพื่อปลอดภัยกับเซฟเก่า
        public int weekTracker;                 // เลขสัปดาห์ล่าสุดที่รีเซ็ตโควตารายสัปดาห์
        public List<PlaceActionCounter> turnCounts = new List<PlaceActionCounter>();
        public List<PlaceActionCounter> weekCounts = new List<PlaceActionCounter>();
        public List<PlaceVisitRecord> visits = new List<PlaceVisitRecord>();
        public List<string> unlockedSecrets = new List<string>();

        // --- บัฟวิชาการและบันทึกสถานะจากโซน 1 (Phase 1.1–1.3) ---
        public int deskOrganizedTurn;           // turn + 1 ล่าสุดที่จัดโต๊ะในห้องเรียน (+โบนัสคะแนนเข้าเรียนในคาบวันนี้)
        public int libraryFocusUntilTurn = -1;  // เทิร์นสุดท้าย (inclusive) ที่ได้รับบัฟโฟกัสห้องสมุด (+15% คะแนนเข้าเรียน +1 ความเข้าใจ)
        public int labBoostUntilTurn = -1;      // เทิร์นสุดท้าย (inclusive) ที่ได้รับบัฟแล็บ (+2 ความเข้าใจ วิทย์/คณิต/อังกฤษ ในคาบ)
        public int labPrepPoints;               // แต้มสะสมซ้อมแข่งขันในห้องแล็บ (ครบทุก 3 แต้มบันทึกเข้าแฟ้มสะสมผลงาน Portfolio)
        public bool classroomIssueLogged;       // จดบันทึกสภาพห้องเรียนชำรุดเตรียมยื่นสภานักเรียน (เชื่อมโซน 4)

        // --- อีเวนต์เฉพาะจุด (Phase 1.3) ---
        public PendingPlaceEvent pendingEvent = new PendingPlaceEvent();
        public int eventCooldownUntil = -1;     // เทิร์นแรกที่สุ่มอีเวนต์สถานที่ใหม่ได้อีก (กันอีเวนต์เด้งถี่เกินไป)
        public List<string> recentEvents = new List<string>(); // ประวัติ 5 อีเวนต์ล่าสุดไม่ให้ออกซ้ำติดกัน
    }
}
