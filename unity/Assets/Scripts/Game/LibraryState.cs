using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>เล่มที่กำลังมีคนยืมอยู่ 1 ฉบับ</summary>
    [Serializable]
    public sealed class LibraryLoan
    {
        public string bookId = "";
        /// <summary>รหัสนักเรียนที่ยืม · -1 = ผู้เล่น</summary>
        public int borrower = -1;
        public int dueTurn;
        public int renewed;
        /// <summary>แจ้งครูประจำชั้นเรื่องคืนช้าไปแล้ว</summary>
        public bool lateReported;
    }

    [Serializable]
    public sealed class LibraryRead
    {
        public string bookId = "";
        public int pages;
        public bool finished;
    }

    /// <summary>เล่มที่ผู้เล่นจองไว้ · readyUntil = เก็บไว้ให้ถึงเทิร์นไหน (-1 = ยังรอคนคืน)</summary>
    [Serializable]
    public sealed class LibraryHold
    {
        public string bookId = "";
        public int readyUntil = -1;
    }

    /// <summary>นักเรียนที่เคยยืมเล่มนี้ ใช้คุยเรื่องหนังสือเล่มเดียวกัน</summary>
    [Serializable]
    public sealed class LibraryTrace
    {
        public string bookId = "";
        public int studentId = -1;
    }

    [Serializable]
    public sealed class LibraryVolunteer
    {
        public bool active;
        /// <summary>วันเข้ากะ (0 จันทร์ 1 พุธ 2 ศุกร์)</summary>
        public int day;
        public int shifts, missed;
        public int lastShiftWeek = -1, firstWeek;
        /// <summary>เทอม (นับรวมทุกปี) ที่พ้นหน้าที่ สมัครใหม่ได้เมื่อขึ้นเทอมถัดไป</summary>
        public int barredTerm = -1;
    }

    /// <summary>ห้องสมุดกลางของเซฟนี้ (LibrarySystem)</summary>
    [Serializable]
    public sealed class LibraryState
    {
        public bool ready;
        public List<LibraryLoan> loans = new List<LibraryLoan>();
        public List<LibraryRead> reads = new List<LibraryRead>();
        public List<LibraryHold> holds = new List<LibraryHold>();
        public List<LibraryTrace> history = new List<LibraryTrace>();
        /// <summary>ฉบับที่ชำรุดรอซ่อม (รหัสหนังสือ ซ้ำได้) และเล่มที่เข้าใหม่แล้ว</summary>
        public List<string> damaged = new List<string>();
        public List<string> arrived = new List<string>();
        /// <summary>คุยเรื่องเล่มไหนกับใครไปแล้ว ("รหัสหนังสือ@รหัสนักเรียน")</summary>
        public List<string> talked = new List<string>();
        public int arrivalTerm;
        /// <summary>ค่าปรับที่ค้างจ่าย ไม่รวมเล่มที่ยังไม่คืน</summary>
        public int fines;
        public int noiseWeek = -1, noiseCount, noiseTurn = -1, noiseThisTurn;
        public int movedTurn = -1, bannedUntilTurn = -1;
        public int seat, seatTurn = -1;
        public int readTurn = -1, readsThisTurn;
        /// <summary>เทิร์นล่าสุดที่อาสาจัดชั้น เล่มที่หาไม่เจอกลับมาหาเจอ</summary>
        public int sortedTurn = -1;
        /// <summary>เทิร์นล่าสุดที่ผู้เล่นใช้คอมของห้องสมุด (ขั้นค้นคว้าของโครงงาน)</summary>
        public int computerTurn = -1;
        /// <summary>คนที่ลบค่าปรับให้แล้วในสัปดาห์นี้</summary>
        public int waiveWeek = -1;
        public List<int> waived = new List<int>();
        public LibraryVolunteer volunteer = new LibraryVolunteer();
        /// <summary>แต้มนโยบาย 9 หมวดจากหนังสือนโยบาย เก็บไว้รอระบบปลดล็อกนโยบาย (ข้อตัดสินใจ 320) ยังไม่มีอะไรเพิ่มค่านี้</summary>
        public int[] policyPoints = new int[9];
        /// <summary>คำเตือนล่าสุดของครูบรรณารักษ์ที่หน้าจอยังไม่ได้แสดง (warned moved banned)</summary>
        [NonSerialized] public string notice;
        /// <summary>ความประพฤติที่โดนหักจริงพร้อมคำเตือนล่าสุด (0 เมื่อครูแค่ตักเตือน)</summary>
        [NonSerialized] public int noticeLoss;
    }
}
