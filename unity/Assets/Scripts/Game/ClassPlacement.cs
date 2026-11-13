using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    /// <summary>
    /// จัดห้องเรียนให้นักเรียนใหม่ก่อนเริ่มเกม (ไอเดียผู้ออกแบบ 2026-11-13 · ตัวเลขทั้งหมด 💡 Claude ตั้ง)
    /// ทางที่ 1 สุ่มห้อง: ห้องยิ่งเก่งโอกาสยิ่งน้อย และเลื่อนตามความถนัดด้านเรียนของตัวละคร · ห้อง EP กับ STEM ห้องละ 2% เฉพาะบ้านรวย
    /// ทางที่ 2 สอบวัดระดับ 15 ข้อ: คะแนนบอกห้อง · ได้ตั้งแต่ 13 ข้อ เลือกห้อง EP หรือ STEM ได้ (บ้านจนมากเลือกไม่ได้)
    /// </summary>
    public static class ClassPlacement
    {
        // ---------- ความถนัดด้านเรียนของตัวละคร ----------

        /// <summary>💡 นิสัยที่ทำให้เรียนเก่งขึ้นหรืออ่อนลง</summary>
        static readonly Dictionary<string, int> TraitAptitude = new Dictionary<string, int>
        {
            ["nerd"] = 12, ["diligent"] = 8, ["good_memory"] = 6, ["attentive"] = 6, ["quick_witted"] = 6,
            ["bookworm"] = 6, ["curious"] = 5, ["meticulous"] = 4, ["planner"] = 3, ["theorist"] = 3,
            ["lazy"] = -10, ["procrastinator"] = -6, ["forgetful"] = -6, ["short_focus"] = -6,
            ["careless"] = -5, ["impulsive"] = -3, ["gamer"] = -2,
        };

        /// <summary>ความถนัดด้านเรียน 0–100 = 50 + นิสัย + แต้มเด็กเนิร์ด × 1.5 − แต้มเด็กเกรียน</summary>
        public static int Aptitude(CharacterData c)
        {
            double a = 50;
            if (c.traits != null)
                foreach (string t in c.traits)
                    if (TraitAptitude.TryGetValue(t, out int v)) a += v;
            int nerd = Array.IndexOf(CreationCatalog.Groups, "nerd");
            int troll = Array.IndexOf(CreationCatalog.Groups, "troll");
            if (c.groupPoints != null && c.groupPoints.Length > Math.Max(nerd, troll))
                a += c.groupPoints[nerd] * 1.5 - c.groupPoints[troll];
            return (int)Math.Max(0, Math.Min(100, Math.Round(a)));
        }

        // ---------- ทางที่ 1: สุ่มห้อง ----------

        /// <summary>
        /// โอกาสได้แต่ละห้อง index 0 = ห้อง 1 ถึง index 15 = ห้อง 16 รวมกันได้ 1
        /// ห้องปกติ: น้ำหนักพื้นฐาน = เลขห้อง (ห้อง 1 น้อยสุด) × ระฆังรอบห้องที่เหมาะกับความถนัด
        /// </summary>
        public static double[] RandomOdds(CharacterData c)
        {
            var odds = new double[GameCatalog.RoomsPerGrade];
            double center = GameCatalog.RegularRooms - (GameCatalog.RegularRooms - 1) * Aptitude(c) / 100.0;
            for (int r = 1; r <= GameCatalog.RegularRooms; r++)
                odds[r - 1] = r * Math.Exp(-Math.Pow(r - center, 2) / (2 * 4.0 * 4.0));
            bool rich = CreationRules.Wealth(c) >= GameCatalog.SpecialRandomMinWealth;
            double special = rich ? GameCatalog.SpecialRoomChance : 0;
            double regular = odds.Sum();
            for (int r = 0; r < GameCatalog.RegularRooms; r++) odds[r] = odds[r] / regular * (1 - special * 2);
            odds[GameCatalog.EpRoom - 1] = special;
            odds[GameCatalog.StemRoom - 1] = special;
            return odds;
        }

        /// <summary>สุ่มห้องตามโอกาส คืนเลขห้อง 1–16</summary>
        public static int Roll(double[] odds, Random rng)
        {
            double x = rng.NextDouble();
            for (int i = 0; i < odds.Length; i++)
            {
                x -= odds[i];
                if (x < 0) return i + 1;
            }
            return GameCatalog.RegularRooms;
        }

        /// <summary>โอกาสเป็นเปอร์เซ็นต์เต็ม อย่างน้อย 1</summary>
        public static int Percent(double odds) => Math.Max(1, (int)Math.Round(odds * 100));

        // ---------- ทางที่ 2: สอบวัดระดับ ----------

        /// <summary>15 หรือ 14 ข้อ = ห้อง 1 · 13 = ห้อง 2 · ลดทีละห้องต่อ 1 ข้อ · ได้ 1 ข้อหรือไม่ได้เลย = ห้อง 14</summary>
        public static int RoomForScore(int score) =>
            Math.Max(1, Math.Min(GameCatalog.RegularRooms, GameCatalog.QuizSubjects.Length * GameCatalog.QuizPerSubject - score));

        public sealed class Option
        {
            public int Room;              // 1–16
            public string Kind;           // regular · ep · stem
            public string LockedKey;      // คีย์เหตุผลที่เลือกไม่ได้ · null = เลือกได้
            public int Allowance;         // ค่าขนมต่อสัปดาห์ถ้าเลือกห้องนี้
        }

        /// <summary>
        /// ห้องที่เลือกได้หลังสอบ: ห้องตามคะแนนเสมอ · ห้อง EP เมื่อได้ตั้งแต่ 13 ข้อ หรือภาษาอังกฤษเต็มและรวมตั้งแต่ 10 ข้อ
        /// · ห้อง STEM เมื่อได้ตั้งแต่ 13 ข้อ หรือคณิตศาสตร์กับวิทยาศาสตร์เต็มและรวมตั้งแต่ 11 ข้อ · บ้านจนมากเห็นแต่เลือกไม่ได้
        /// </summary>
        public static List<Option> Options(CharacterData c, int score, int[] subjects)
        {
            int Subject(string id)
            {
                int i = Array.IndexOf(GameCatalog.QuizSubjects, id);
                return subjects != null && i >= 0 && i < subjects.Length ? subjects[i] : 0;
            }
            int full = GameCatalog.QuizPerSubject;
            int wealth = CreationRules.Wealth(c);
            int baseAllowance = CreationRules.Allowance(c);
            var list = new List<Option> { new Option { Room = RoomForScore(score), Kind = "regular", Allowance = AllowanceAfterCut(baseAllowance, 0) } };
            bool ep = score >= GameCatalog.SpecialOfferScore || Subject("english") == full && score >= 10;
            bool stem = score >= GameCatalog.SpecialOfferScore || Subject("math") == full && Subject("science") == full && score >= 11;
            string locked = wealth < GameCatalog.SpecialChooseMinWealth ? "game.placement.locked.poor" : null;
            if (ep) list.Add(new Option { Room = GameCatalog.EpRoom, Kind = "ep", LockedKey = locked, Allowance = AllowanceAfterCut(baseAllowance, GameCatalog.EpAllowanceCut) });
            if (stem) list.Add(new Option { Room = GameCatalog.StemRoom, Kind = "stem", LockedKey = locked, Allowance = AllowanceAfterCut(baseAllowance, GameCatalog.StemAllowanceCut) });
            return list;
        }

        /// <summary>ค่าขนมหลังหักค่าเรียน ปัดเป็นหลักสิบ (สูตรเดียวกับ TurnEngine.Allowance)</summary>
        public static int AllowanceAfterCut(int full, int cut) =>
            (int)Math.Round(full * (100 - cut) / 1000.0, MidpointRounding.AwayFromZero) * 10;

        /// <summary>บันทึกผลลง state ทันที (ยังไม่จัดที่นั่ง) ออกเกมแล้วกลับมาจะได้ผลเดิม</summary>
        public static void RecordRandom(GameState state, int room, double[] odds)
        {
            state.placement = new Placement { method = "random", room = room, chance = Percent(odds[room - 1]) };
        }

        public static void RecordQuiz(GameState state, int[] subjects)
        {
            int score = subjects.Sum();
            state.placement = new Placement { method = "quiz", room = RoomForScore(score), score = score, subjects = subjects.ToArray() };
        }
    }
}
