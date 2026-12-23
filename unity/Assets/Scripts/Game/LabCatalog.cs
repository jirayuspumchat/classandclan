using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.UI;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>วิธีทำการทดลอง: ตามขั้นตอน · ลองปรับเอง · รีบทำให้เสร็จ</summary>
    public enum LabMethod { Steps, Tweak, Rush }
    public enum LabResult { Miss, Success, Great, Accident }

    public sealed class ExperimentDef
    {
        public string Id = "";
        /// <summary>index ใน GameCatalog.Subjects</summary>
        public int Subject;
        /// <summary>ระดับ 1–3 · ระดับ 2 ทำได้ตั้งแต่ ม.2 ระดับ 3 ตั้งแต่ ม.3</summary>
        public int Level;
        /// <summary>รหัสสิ่งของในแล็บที่การทดลองนี้ใช้</summary>
        public string[] Gear = Array.Empty<string>();
        public bool IsCode;
    }

    /// <summary>ชุดเครื่องมือที่เลือกใช้ทำโครงงานที่แล็บได้ 1 ชุด</summary>
    public sealed class LabGearDef
    {
        public readonly string Id;
        public readonly LineIconKind Icon;
        public readonly string[] Items, Subjects;
        public LabGearDef(string id, LineIconKind icon, string[] items, params string[] subjects) { Id = id; Icon = icon; Items = items; Subjects = subjects; }
    }

    /// <summary>การทดลองและค่าคงที่ของศูนย์แล็บวิทย์-คอม (docs/zone1-rooms.md ส่วนที่ 4) ข้อมูลการทดลอง: Resources/Data/Lab/experiments.txt</summary>
    public static class LabCatalog
    {
        public const int MaxLevel = 3, GreatMargin = 25, MateBonus = 8, TeacherBonus = 10;
        public const int MissMastery = 3, GreatMastery = 4, ProgramMastery = 2;
        public const int AccidentBase = 25, AccidentGood = 10, AccidentBad = 45, AccidentHealth = 3;
        public const int ChanceHigh = 70, ChanceMid = 45;
        /// <summary>คะแนนโครงงานที่วางบนชั้นเก็บชิ้นงานได้ และพลังงานที่ทำขั้นลงมือที่แล็บใช้เพิ่ม</summary>
        public const int ShowScore = 8, ProjectExtraEnergy = 2, JamPercent = 20, JamEnergy = 2;
        public const string BookToken = "lab_book", ShowToken = "labshow:";

        static readonly int[] BaseChances = { 70, 50, 30 }, Energies = { 5, 6, 8 }, StudyEnergies = { 2, 3, 3 }, Masteries = { 6, 9, 16 };
        public static int BaseChance(int level) => BaseChances[level - 1];
        public static int Energy(int level) => Energies[level - 1];
        public static int StudyEnergy(int level) => StudyEnergies[level - 1];
        public static int Mastery(int level) => Masteries[level - 1];
        public static int MethodChance(LabMethod m) => m == LabMethod.Tweak ? -15 : m == LabMethod.Rush ? -10 : 0;
        public static int MethodEnergy(LabMethod m) => m == LabMethod.Rush ? -2 : 0;

        /// <summary>ชุดเครื่องมือสำหรับโครงงาน เลือกได้ตามวิชาที่ใช้จริง</summary>
        public static readonly LabGearDef[] Gears =
        {
            new LabGearDef("printer", LineIconKind.ItemLabPrinter3d, new[] { "lab_printer3d" }, "science", "math", "english", "career"),
            new LabGearDef("robot", LineIconKind.ItemLabRobot, new[] { "lab_robot_kits" }, "science", "career"),
            new LabGearDef("pcs", LineIconKind.ItemLibPcs, new[] { "lab_pcs" }, "science", "math", "english", "career"),
            new LabGearDef("meters", LineIconKind.ItemLabMeter, new[] { "lab_meters", "lab_scales", "lab_thermometers" }, "science", "math", "career"),
        };
        public static LabGearDef Gear(string id) => Array.Find(Gears, g => g.Id == id);
        /// <summary>วิชาที่ทำโครงงานขั้นลงมือที่แล็บได้</summary>
        public static bool IsLabSubject(int subject)
            => subject >= 0 && subject < GameCatalog.Subjects.Length && Gears.Any(g => Array.IndexOf(g.Subjects, GameCatalog.Subjects[subject]) >= 0);

        static List<ExperimentDef> _all;
        public static IReadOnlyList<ExperimentDef> All { get { Load(); return _all; } }
        public static ExperimentDef Find(string id) => All.FirstOrDefault(e => e.Id == id);

        static void Load()
        {
            if (_all != null) return;
            var asset = Resources.Load<TextAsset>("Data/Lab/experiments");
            LoadFromText(asset != null ? asset.text : "");
        }

        public static void LoadFromText(string text)
        {
            _all = new List<ExperimentDef>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//")) continue;
                var p = line.Split('|');
                if (p.Length < 5) continue;
                _all.Add(new ExperimentDef
                {
                    Id = p[0],
                    Subject = Array.IndexOf(GameCatalog.Subjects, p[1]),
                    Level = int.Parse(p[2]),
                    Gear = p[3].Split(','),
                    IsCode = p[4] == "code",
                });
            }
        }
    }

    /// <summary>โครงงานที่ได้คะแนนดี รอวางบนชั้นเก็บชิ้นงาน</summary>
    [Serializable]
    public sealed class LabWork
    {
        public int subject, score, term;
    }

    /// <summary>ศูนย์แล็บของเซฟนี้ (LabSystem)</summary>
    [Serializable]
    public sealed class LabState
    {
        /// <summary>สมุดบันทึก: รหัสการทดลองที่สำเร็จแล้ว</summary>
        public List<string> done = new List<string>();
        public int lastTurn = -1;
        /// <summary>สัปดาห์ล่าสุดที่ครูหัวหน้าแล็บช่วยดูให้ และเทอมล่าสุดที่วางผลงานบนชั้น</summary>
        public int teacherHelpWeek = -1, shownTerm = -1;
        public List<LabWork> works = new List<LabWork>();
    }
}
