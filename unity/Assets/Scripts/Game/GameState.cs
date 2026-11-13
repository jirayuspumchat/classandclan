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
        public const int CurrentVersion = 2;   // 2: 16 ห้องต่อชั้นและการจัดห้องเรียน

        public int version = CurrentVersion;
        public int seed;                       // สุ่มโลกจากเมล็ดนี้ เมล็ดเดียวกัน + ตัวละครเดียวกัน = โลกเดียวกัน
        public string createdUtc = "";
        public CharacterData character;
        public PlayerState player = new PlayerState();
        public GameClock clock = new GameClock();
        public World world = new World();
        public List<Relation> relations = new List<Relation>();
        public List<FeedEntry> feed = new List<FeedEntry>();
        public bool placed;                    // จัดห้องเรียนให้ผู้เล่นแล้วหรือยัง (ยังไม่จัด = เปิดหน้าจัดห้องก่อนเข้าเกม)
        public Placement placement = new Placement();

        public Student Me => world.students[player.studentId];
        public Room MyRoom => world.rooms[world.playerRoom];
    }

    /// <summary>ค่าของผู้เล่น (B-player #6 #7 · D-social #21)</summary>
    [Serializable]
    public class PlayerState
    {
        public int studentId;                  // ผู้เล่นเป็นนักเรียนคนหนึ่งในโลก นั่งอยู่ในห้องจริง
        public int study, happiness, health, recognition, conduct;
        public int money;
        public int allowanceCut;               // ค่าเรียนห้อง EP หรือ STEM ทำให้ค่าขนมลดลงกี่เปอร์เซ็นต์
        public int energy, energyMax;
        public int fatigue;                    // ค่าซ่อน
        public int[] skills = new int[GameCatalog.Skills.Length];
        public int[] reputation = new int[GameCatalog.ReputationGroups]; // 6 กลุ่มนักเรียน + ครู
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
        public List<Student> students = new List<Student>();
        public List<Teacher> teachers = new List<Teacher>();
        public List<Party> parties = new List<Party>();
        public List<Building> buildings = new List<Building>();
    }

    [Serializable]
    public class Room
    {
        public int id;
        public int grade;                      // 1–6 = ม.1–ม.6
        public int number;                     // 1–16
        public string kind = "regular";        // regular · ep (ห้อง 15) · stem (ห้อง 16)
        public int homeroomTeacher = -1;       // id ครูที่มีชื่อ · -1 = ครูฉากหลัง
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
        public int id;
        public int room;                       // index ใน rooms
        public int grade;
        public string gender = "male";         // male · female
        public string firstTh, lastTh, nickTh;
        public string firstEn, lastEn, nickEn;
        public int group;                      // index ใน CreationCatalog.Groups
        public int wealth;                     // 1–5
        public int color;                      // คณะสี 0–4
        public int liberty, activity, equality;// จุดยืน 3 แกน −100..100
        public int party = -1;                 // index ใน parties · -1 = ไม่สังกัด
        public int loyalty;                    // ความภักดีต่อพรรค 0–100
        public int friend = -1;                // เพื่อนสนิท
        public int study;                      // ความสามารถด้านเรียน 0–100
        public int tier;                       // 0 = B · 1 = A · 2 = S
        public int[] motives = new int[0];     // แรงจูงใจ 2 อันดับแรก (index ใน GameCatalog.Motives)
        public string[] traits = new string[0];// เฉพาะตัวละครหลัก
    }

    [Serializable]
    public class Teacher
    {
        public int id;
        public string gender = "female";
        public string firstTh, lastTh, firstEn, lastEn;
        public string role = "subject";        // GameCatalog.TeacherRoles
        public string subject = "";            // GameCatalog.Subjects เมื่อเป็นครูประจำวิชา
        public string temper = "kind";         // GameCatalog.Tempers
        public int progressive;                // 0 = กลุ่มอนุรักษ์ · 1 = กลุ่มหัวก้าวหน้า
        public int liberty, activity, equality;
    }

    [Serializable]
    public class Party
    {
        public string id;                      // GameCatalog.Parties
        public int leader = -1;
        public int lastYearSeats;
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
    }

    /// <summary>
    /// ผลการจัดห้องเรียนก่อนเริ่มเกม เก็บทันทีที่ได้ผล (สุ่มหรือส่งข้อสอบแล้ว) ออกเกมกลางทางแล้วกลับมาก็ได้ผลเดิม สุ่มใหม่ไม่ได้
    /// </summary>
    [Serializable]
    public class Placement
    {
        public string method = "";             // "" ยังไม่เลือก · quiz · random
        public int room;                       // ห้องที่ได้ (1–16)
        public int chance;                     // สุ่ม: โอกาสได้ห้องนี้ เป็นเปอร์เซ็นต์
        public int score;                      // สอบ: ตอบถูกกี่ข้อจาก 15
        public int[] subjects = new int[0];    // สอบ: ถูกกี่ข้อต่อวิชา เรียงตาม GameCatalog.QuizSubjects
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
    }
}
