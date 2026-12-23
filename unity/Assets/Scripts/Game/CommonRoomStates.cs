using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    // ข้อมูลเซฟของห้องโซน 2 กับโซน 3 (docs/zone2-3-rooms.md ส่วนที่ 8.3) ทุกก้อนเป็น null ในเซฟเก่า สร้างเมื่อใช้ครั้งแรก
    // เรื่องที่ทำได้วันละครั้งหรือสัปดาห์ละครั้งใช้ตัวนับเดิมของ PlaceState (turnCounts, weekCounts) · เทิร์นเก็บเป็น turn + 1 (0 = ไม่เคย)

    /// <summary>ข่าวที่ได้ยินมาเกี่ยวกับนักเรียนคนหนึ่ง ยังไม่รู้ว่าจริงไหมจนกว่าจะยืนยัน</summary>
    [Serializable]
    public class RoomRumor
    {
        public int studentId = -1, otherId = -1;
        public string kind = "";               // problem · crush · club · mood
        public bool truth, confirmed;
        public int turn;
    }

    [Serializable]
    public class CafeteriaState
    {
        /// <summary>มื้อฟรีจากการช่วยร้าน ใช้กับจานหลักครั้งถัดไป</summary>
        public bool freeMeal;
        public List<RoomRumor> rumors = new List<RoomRumor>();
        /// <summary>เรื่องบนโต๊ะที่เจอไปแล้วล่าสุด ไม่ให้วนมาซ้ำเร็ว</summary>
        public List<string> recentScenes = new List<string>();
    }

    [Serializable]
    public class CoopState
    {
        /// <summary>เงินหุ้นที่ฝากไว้ และเทอมที่ฝาก (ได้คืนพร้อมปันผลสัปดาห์ที่ 20)</summary>
        public int shares, shareTerm;
        /// <summary>ผลรวมสภาพสหกรณ์ทุกวันจันทร์ของเทอม ใช้คิดปันผล</summary>
        public int conditionSum, conditionWeeks;
        /// <summary>เสื้อผ้าสำรองที่ใส่อยู่ ผ่านการตรวจระเบียบได้ 1 ครั้ง</summary>
        public bool spareReady;
    }

    [Serializable]
    public class InfirmaryState
    {
        /// <summary>ใบขอพัก: เทิร์นที่ขอ วิชาที่ขอพัก และแกล้งป่วยไหม</summary>
        public int passTurn, passSubject = -1;
        public bool passFake, passCaught;
        /// <summary>แกล้งป่วยไปกี่ครั้งแล้วในเทอมนี้</summary>
        public int fakeTerm, fakeCount;
        public int measuredMonth;
        public float lastHeight;
    }

    /// <summary>ข้อความบนกำแพงห้องน้ำหนึ่งข้อความ คนเขียนและคนโดนเป็นนักเรียนจริง</summary>
    [Serializable]
    public class WallMessage
    {
        public int week, writerId = -1, targetId = -1;   // targetId = Me.id เมื่อผู้เล่นโดนเอง
        public string kind = "";               // tease · rumor · confess · thanks
        public int line;                       // ประโยคที่ใช้
        public string done = "";               // "" ยังไม่ได้ทำอะไร · erased · reported · kept · told · wrote
    }

    [Serializable]
    public class ToiletsState
    {
        public WallMessage wall;
        /// <summary>หลักฐานข้อความบนกำแพงที่เก็บได้ในเทอมนี้</summary>
        public int evidenceTerm, evidenceCount;
        /// <summary>สัปดาห์ล่าสุดที่ดูแล้วว่ามีคนเขียนอะไรไหม</summary>
        public int rolledWeek;
    }

    [Serializable]
    public class SportsState
    {
        /// <summary>เทิร์นล่าสุดที่นับการออกกำลังให้การเติบโตของร่างกาย</summary>
        public int countedTurn;
        public int housePrep, housePrepYear;
        /// <summary>คนที่ชนะมาแล้วในเทอมนี้ (ชนะคนเดิมซ้ำไม่ได้ความนับถือเพิ่ม)</summary>
        public int beatenTerm;
        public List<int> beaten = new List<int>();
        public int wins, losses;
    }

    /// <summary>โปสเตอร์ที่ทำเสร็จแล้วรอใช้ คุณภาพ 1–3</summary>
    [Serializable]
    public class PosterWork
    {
        public string kind = "";               // campaign · house · club · issue
        public int quality;
    }

    [Serializable]
    public class ClubZoneState
    {
        public int makeupTerm;
        public List<PosterWork> works = new List<PosterWork>();
    }

    [Serializable]
    public class AuditoriumState
    {
        /// <summary>ความนิ่งบนเวที 0–100 ลดเองเมื่อไม่ได้ซ้อม</summary>
        public int poise;
        public int practisedWeek;
    }

    /// <summary>ประเด็นในโรงเรียนที่กำลังมีคนพูดถึง (SchoolIssueSystem)</summary>
    [Serializable]
    public class SchoolIssueRuntime
    {
        public string id = "";
        public int heat, openedWeek, evidence;
        public List<int> signers = new List<int>();
        /// <summary>open · submitted · passed · demand (ยื่นข้อเรียกร้องถึงครูแล้ว) · fixed</summary>
        public string stage = "open";
        public int submittedWeek, retryWeek;
        /// <summary>คนที่ยื่นคำร้อง -1 = ผู้เล่น หรือยังไม่มีใครยื่น</summary>
        public int byStudent = -1;
        /// <summary>สัปดาห์ติดกันที่เงื่อนไขของประเด็นเป็นจริง (ยังไม่เปิดเมื่อไม่ถึงเกณฑ์)</summary>
        public int badWeeks;
        public string answer = "";
    }

    [Serializable]
    public class SchoolIssueState
    {
        public List<SchoolIssueRuntime> list = new List<SchoolIssueRuntime>();
        /// <summary>ประเด็นที่แก้ได้แล้วเพราะผู้เล่น ใช้ตอนหาเสียง</summary>
        public List<string> won = new List<string>();
        public int npcTerm;
    }
}
