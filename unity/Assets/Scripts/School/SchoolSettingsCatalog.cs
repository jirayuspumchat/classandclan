using System;
using System.Linq;

namespace ClassAndClan.School
{
    public static class SchoolSettingsCatalog
    {
        public sealed class Effect
        {
            public readonly string Target;
            public readonly int Amount;
            public Effect(string target, int amount) { Target = target; Amount = amount; }
        }

        public sealed class Option
        {
            public readonly string Id;
            public readonly Effect[] Effects;
            public Option(string id, params Effect[] effects) { Id = id; Effects = effects; }
        }

        public sealed class Point
        {
            public readonly string Id, Group, Default;
            public readonly bool Locked;
            public readonly Option[] Options;
            public Point(string id, string group, string defaultValue, bool locked, params Option[] options)
            { Id = id; Group = group; Default = defaultValue; Locked = locked; Options = options; }
            public bool Valid(string value) => Id == "name" ? !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 50 :
                Array.Exists(Options, option => option.Id == value);
        }

        static Effect E(string target, int amount) => new Effect(target, amount);

        // Order, locks and numerical proposals follow docs/school-settings.md (#263, #264).
        public static readonly Point[] Points =
        {
            new Point("country", "country", "thailand", false, new Option("thailand")),
            new Point("name", "identity", SchoolSettings.DefaultName, false),
            new Point("affiliation", "identity", "public", false,
                new Option("public"),
                new Option("private", E("wealth.rich", 10), E("budget", 15), E("parents.pressure", 1), E("prices", 10)),
                new Option("demonstration", E("group.nerd", 5), E("teachers.progressive", 10), E("parents.expectations", 1))),
            new Point("students", "identity", "coed", true),
            new Point("religion", "identity", "general", true),
            new Point("location", "location", "bangkok", false,
                new Option("bangkok", E("wealth.rich", 5), E("activities", 1), E("prices", 15))),
            new Point("buildings", "appearance", "usable", false,
                new Option("worn", E("condition", -15), E("building.issue", 1), E("building.happiness", -1)),
                new Option("usable"),
                new Option("renovated", E("condition", 15), E("building.happiness", 1), E("budget", -15))),
            new Point("focus", "appearance", "balanced", true,
                new Option("academic", E("library", 15), E("classroom", 15), E("sports", -10), E("group.nerd", 5), E("group.jock", -5)),
                new Option("balanced"),
                new Option("sports", E("sports", 15), E("auditorium", 15), E("library", -10), E("group.sportsActivities", 5), E("group.nerd", -5))),
            new Point("extra", "appearance", "", true),
            new Point("difficulty", "rules", "medium", false,
                new Option("easy"), new Option("medium"), new Option("hard")),
            new Point("dress", "rules", "standard", false,
                new Option("strict"), new Option("standard"), new Option("relaxed")),
            // ความรักในวัยเรียน (docs/Romances.md #272): ปิดแล้วไม่มีหัวข้อสายหัวใจหรือการรุกจีบเชิงคนรักตลอดการเล่นรอบนั้น
            new Point("romance", "rules", "on", false, new Option("on"), new Option("off")),
        };

        static readonly string[] RandomNamesCore =
        {
            SchoolSettings.DefaultName, "โรงเรียนรุ่งอรุณวิทยา", "โรงเรียนธาราปัญญา",
            "โรงเรียนสานฝันศึกษา", "โรงเรียนต้นกล้าวิทยา", "โรงเรียนแสงตะวันศึกษา"
        };

        // ชุดหลัก 6 + ชุดขยาย 150 (ClassAndClan.Creation.RandomNamesData.Schools · มีคู่ตัวอักษรโรมันครบ)
        public static readonly string[] RandomNames = RandomNamesCore
            .Concat(System.Linq.Enumerable.Select(ClassAndClan.Creation.RandomNamesData.Schools, s => s.th)).ToArray();

        /// <summary>ชื่อโรงเรียนแบบโรมันของชื่อไทยที่สุ่มจากชุดขยาย · ไม่มี (ชุดหลักหรือชื่อที่ผู้เล่นพิมพ์เอง) = คืนชื่อเดิม</summary>
        public static string Roman(string th)
        {
            foreach (var s in ClassAndClan.Creation.RandomNamesData.Schools) if (s.th == th) return s.roman;
            return th;
        }

        public static Point Find(string id) => Array.Find(Points, point => point.Id == id);
    }
}
