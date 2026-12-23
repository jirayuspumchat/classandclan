using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    public enum StaffMood { Good, Normal, Busy, Cross }
    /// <summary>ใบรับรองผลการศึกษา · คำร้องแก้ผลการเรียน · คำร้องเลื่อนส่งโครงงาน · คำร้องขอดูคะแนนสอบ</summary>
    /// <summary>1 เคยเป็นคำร้องแก้ผลการเรียน เลิกใช้แล้ว ห้ามใช้เลขซ้ำ</summary>
    public enum PaperKind { Cert = 0, Extend = 2, Recheck = 3 }
    public enum TopicChoice { Listen, Ask, Support, Tell }

    public sealed class StaffTopic
    {
        public readonly string Id;
        public readonly int Axis;
        public StaffTopic(string id, int axis) { Id = id; Axis = axis; }
    }

    /// <summary>ข้อมูลและตัวเลขของห้องพักครูและฝ่ายวิชาการ (docs/zone1-rooms.md ส่วนที่ 5)</summary>
    public static class StaffRoomCatalog
    {
        // ---------- อารมณ์ครู ----------
        public const int GoodChance = 25, BusyChance = 20, BusyExam = 40, CrossChance = 10, ZoneMood = 10, PileBusy = 5, SoothedGood = 25;

        // ---------- ความคุ้นหน้า ----------
        public const int StartFamiliar = 20, FamiliarAt = 35, FreeAt = 70, WeeklyGain = 10, MinConduct = 40;
        public const int GainHelp = 4, GainVolunteer = 3, GainHomeroom = 15, LoseTouch = 15, LoseIdle = 3, LoseGossip = 10, IdleFree = 1;

        // ---------- เอกสาร ----------
        public const int PaperLimit = 2, PaperKeep = 9, CertPrice = 20;
        public const int ScholarMoney = 1000, ScholarGpaX100 = 300, ScholarConduct = 80, CertUniBonus = 10;
        public const int ExtendConduct = 60, ExtendBase = 40, RecheckWindow = 6, RecheckChance = 12, RecheckPoints = 2;

        // ---------- กลุ่มครู ----------
        public const int StandingAt = 40, StandingUp = 5, StandingDown = 4, StandingFade = 2, LeanStep = 3, GroupPetition = 20;
        public const int HearNormal = 40, HearGood = 60, HearPoor = 20, AskRespect = 2, TellFame = 2, TellCaught = 30;
        public const int StanceFrom = 10;

        /// <summary>งานช่วยครู: ถ่ายเอกสาร · นับและเรียงสมุด · เดินเอกสารไปห้องอื่น · จัดแฟ้ม</summary>
        public static readonly string[] Errands = { "copy", "count", "deliver", "file" };
        public static readonly int[] GiftPrices = { 20, 30, 40 };

        /// <summary>ของที่ไม่มีใครแตะได้ ไม่ว่าคุ้นหน้าแค่ไหน</summary>
        public static bool Untouchable(string itemId) => itemId == "tr_records" || itemId == "tr_exam_safe";

        /// <summary>ความคุ้นหน้าขั้นต่ำของแต่ละเขต: 0 ต้องมีธุระ · 1 คุ้นหน้า · 2 เข้าออกได้</summary>
        public static int LevelOf(RoomSubZone zone)
            => zone == RoomSubZone.TrDesks || zone == RoomSubZone.TrOffice ? 1 : zone == RoomSubZone.TrLounge ? 2 : 0;

        public static int PaperMoney(PaperKind kind) => kind == PaperKind.Cert ? CertPrice : 0;

        static List<StaffTopic> _topics;
        public static List<StaffTopic> Topics
        {
            get
            {
                if (_topics != null) return _topics;
                var text = Resources.Load<TextAsset>("Data/StaffRoom/topics");
                return _topics = (text == null ? "" : text.text).Split('\n')
                    .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//"))
                    .Select(l => l.Split('|')).Select(c => new StaffTopic(c[0], int.Parse(c[1]))).ToList();
            }
        }
        public static StaffTopic Topic(string id) => Topics.Find(t => t.Id == id);
    }

    [Serializable]
    public class StaffPaper
    {
        public int kind, filedTurn, readyTurn, term;
        public int subject = -1;
        /// <summary>โครงงานที่ขอเลื่อนส่ง หรือชนิดการสอบที่ขอดูคะแนน</summary>
        public int target = -1;
        public bool announced;
    }

    /// <summary>คู่ครูกับเวลา เช่น นัดไว้เทิร์นไหน หรือให้ของฝากสัปดาห์ไหน</summary>
    [Serializable]
    public class StaffMark
    {
        public int teacherId, at;
    }

    /// <summary>ข้อมูลห้องพักครูในเซฟ เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก</summary>
    [Serializable]
    public class StaffRoomState
    {
        public int familiarity = StaffRoomCatalog.StartFamiliar, gained, gainWeek = -1;
        public bool homeroomBonus;
        public int idleWeek = -1, idleVisits, idleTurn = -1, askedTurn = -1, helpTurn = -1;

        public List<StaffPaper> papers = new List<StaffPaper>();
        public int certTerm = -1, certHeldTerm = -1, certGrade, scholarTerm = -1, recheckTerm = -1;
        public int examTurn = -1, examKind, examTerm = -1;

        public string topicId = "";
        public int topicWeek = -1, hearTurn = -1;
        public bool heard, topicDone;
        public int[] groupStanding = new int[2];
        public int[] axisLean = new int[3];
        public int forgivenWeek = -1;
        /// <summary>จุดยืนที่ผู้เล่นรู้แล้ว "teacherId:แกน"</summary>
        public List<string> known = new List<string>();

        public List<StaffMark> notes = new List<StaffMark>(), gifts = new List<StaffMark>(), soothed = new List<StaffMark>();
        /// <summary>เรื่องที่ต้องบอกผู้เล่นหลังทำอะไรในห้อง ไม่ลงเซฟ</summary>
        [NonSerialized] public List<string> notices;
    }
}
