using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ข้อมูลเส้นทางอนาคต: อาชีพในฝัน · ผลสมัคร TCAS 4 รอบ · ผลสอบ · ทางที่เลือกหลังจบ ม.6 · ฉากจบ
    /// เกมนี้จบที่ ม.6 ภาคต่อ (ชีวิตมหาวิทยาลัย) จะแยกเป็นเกมใหม่ จึงสรุปอนาคต 10 ปีไว้ในสมุดรุ่น
    /// </summary>
    [Serializable]
    public class FutureState
    {
        public string dream = "";                              // รหัสอาชีพในฝัน
        public string pendingId = "";                          // ด่านที่รอผู้เล่น
        public List<string> done = new List<string>();         // ด่านที่ผ่านแล้ว
        public int[] pick = { -1, -1, -1, -1 };                // มหาวิทยาลัยที่สมัครรอบ 1-4
        public int[] pick3 = { -1, -1, -1 };                   // รอบ 3 เลือกได้ 3 อันดับ
        public int[] gpaxAt = { -1, -1, -1, -1 };              // GPAX (0-100) ณ วันที่ยื่นสมัครแต่ละรอบ -1 = ยังไม่ได้ยื่น ใช้ตอนประกาศผลให้ตรงกับที่ยื่นไว้
        public int[] result = new int[4];                      // 0 ยังไม่มี · 1 ติด (รอยืนยัน) · 2 ไม่ติด · 3 ยืนยันสิทธิ์ · 4 สละสิทธิ์
        public int[] offer = { -1, -1, -1, -1 };               // มหาวิทยาลัยที่ได้รับข้อเสนอในแต่ละรอบ
        public int exam = -1;                                  // คะแนนสอบกลาง 0-100 (-1 = ยังไม่สอบ)
        public int placed = -1;                                // มหาวิทยาลัยที่ยืนยันสิทธิ์แล้ว (-1 = ยัง)
        public int placedRound = -1;                           // รอบที่เข้าได้ 0-3
        public string path = "";                               // uni · gap · work · biz · abroad
        public bool finalized;
        public string band = "";                               // top · good · local · open · gap · work · biz · abroad
        public int level = 1;                                  // 0 ลำบาก · 1 มั่นคง · 2 รุ่งโรจน์
        public int lifeScore;
        public int examBoost, portBoost, intBoost;             // โบนัสจากการติว ฝึกพอร์ต ซ้อมสัมภาษณ์
        public int interview2 = -1;                            // คะแนนสัมภาษณ์รอบโควตา 0-100 (-1 = ยังไม่สัมภาษณ์)
        public int interview = -1;                             // คะแนนสัมภาษณ์รอบ Portfolio 0-100 (-1 = ยังไม่สัมภาษณ์)
        public string aid = "";                                // scholar · loan · family (ค่าเทอมของที่ที่ยืนยันสิทธิ์)
        public List<FriendFate> fates = new List<FriendFate>();
        public List<string> acts = new List<string>();         // กิจกรรมวันสุดท้าย shirt · photo · teacher · letter
        public bool partyDone;
        public List<string> moments = new List<string>();      // ช่วงเวลาปี ม.6 ที่เลือกไว้ รูปแบบ รหัสด่าน:ตัวเลือก
    }

    /// <summary>ผลสมัครเรียนของเพื่อนสนิท และที่ผู้เล่นตอบเพื่อนในวันประกาศผล</summary>
    [Serializable]
    public class FriendFate
    {
        public int id;
        public int uni = -1;           // -1 = ไม่ได้ที่เรียน
        public string scene = "";      // same · apart · me_in · fr_in · both_fail
        public int reaction = -1;      // 0 ฉลอง/ให้กำลังใจ · 1 สัญญาว่าจะติดต่อ · 2 เงียบไว้
    }

    /// <summary>
    /// ระบบเส้นทางอนาคต: อาชีพในฝัน พอร์ตโฟลิโอ TCAS และฉากจบหลากหลายแบบ
    /// ตรรกะล้วนๆ ไม่แตะหน้าจอ (หน้าจออยู่ใน FutureView / FutureArena / GraduationBook)
    /// </summary>
    public static class FutureSystem
    {
        public sealed class Career
        {
            public string Id, Emoji;
            public int Skill;    // ทักษะที่เกี่ยวกับสายนี้ (-1 = ใช้คะแนนเรียนแทน)
            public int Diff;     // ความยากของคณะ (บวก = เข้ายาก)
        }

        public static readonly Career[] Careers =
        {
            new Career { Id = "doctor",     Emoji = "🩹", Skill = -1, Diff = 10 },
            new Career { Id = "engineer",   Emoji = "🛠", Skill = -1, Diff = 5 },
            new Career { Id = "programmer", Emoji = "💡", Skill = 4,  Diff = 4 },
            new Career { Id = "scientist",  Emoji = "🔬", Skill = -1, Diff = 3 },
            new Career { Id = "lawyer",     Emoji = "♟",  Skill = 0,  Diff = 5 },
            new Career { Id = "teacher",    Emoji = "📚", Skill = 1,  Diff = 0 },
            new Career { Id = "designer",   Emoji = "🎨", Skill = 3,  Diff = -1 },
            new Career { Id = "musician",   Emoji = "🎸", Skill = 3,  Diff = -3 },
            new Career { Id = "athlete",    Emoji = "⚽", Skill = 2,  Diff = -3 },
            new Career { Id = "business",   Emoji = "🏪", Skill = 1,  Diff = 1 },
        };

        public static Career FindCareer(string id) => Careers.FirstOrDefault(c => c.Id == id);

        public const int UniCount = 8;                      // 4 ระดับ ระดับละ 2 แห่ง
        public static int TierOf(int uni) => uni / 2 + 1;   // 1 ท็อป · 2 ดี · 3 ภูมิภาค · 4 รับตรงกว้าง
        static readonly int[] TierBase = { 0, 78, 64, 50, 34 };
        static readonly int[] RoundAdj = { 0, -4, 0, -8 };
        public static readonly string[] Paths = { "gap", "work", "biz", "abroad" };

        public sealed class Stage
        {
            public string Id, Emoji;
            public int Year, Term, Week, Day;
            public int Round = -1;       // รอบ TCAS ที่ด่านนี้เกี่ยวข้อง (0-3)
            public bool Result;          // ด่านประกาศผล
        }

        // ปีที่ 3 = ม.4 · ปีที่ 5 = ม.6 (นับจาก 0)
        public static readonly Stage[] Stages =
        {
            new Stage { Id = "dream",  Emoji = "🎯", Year = 3, Term = 1, Week = 3,  Day = 1 },
            new Stage { Id = "prep",   Emoji = "📚", Year = 5, Term = 1, Week = 5,  Day = 1 },
            new Stage { Id = "tcas1",  Emoji = "📝", Year = 5, Term = 1, Week = 8,  Day = 1, Round = 0 },
            new Stage { Id = "interview", Emoji = "🎤", Year = 5, Term = 1, Week = 11, Day = 1 },
            new Stage { Id = "interview2", Emoji = "🎤", Year = 5, Term = 2, Week = 1, Day = 1 },
            new Stage { Id = "tcas1r", Emoji = "📝", Year = 5, Term = 1, Week = 14, Day = 1, Round = 0, Result = true },
            new Stage { Id = "tcas2",  Emoji = "🏫", Year = 5, Term = 1, Week = 18, Day = 1, Round = 1 },
            new Stage { Id = "tcas2r", Emoji = "🏫", Year = 5, Term = 2, Week = 3,  Day = 1, Round = 1, Result = true },
            new Stage { Id = "prep2",  Emoji = "📚", Year = 5, Term = 2, Week = 2,  Day = 1 },
            new Stage { Id = "exam",   Emoji = "🧮", Year = 5, Term = 2, Week = 5,  Day = 1 },
            new Stage { Id = "tcas3",  Emoji = "🎓", Year = 5, Term = 2, Week = 8,  Day = 1, Round = 2 },
            new Stage { Id = "tcas3r", Emoji = "🎓", Year = 5, Term = 2, Week = 12, Day = 1, Round = 2, Result = true },
            new Stage { Id = "tcas4",  Emoji = "🏁", Year = 5, Term = 2, Week = 14, Day = 1, Round = 3 },
            new Stage { Id = "friends", Emoji = "🎁", Year = 5, Term = 2, Week = 16, Day = 1 },
            new Stage { Id = "party",  Emoji = "🎓", Year = 5, Term = 2, Week = 19, Day = 1 },
            new Stage { Id = "sn_open", Emoji = "🧭", Year = 5, Term = 1, Week = 2, Day = 1 },
            new Stage { Id = "sn_parents", Emoji = "🏠", Year = 5, Term = 1, Week = 4, Day = 1 },
            new Stage { Id = "sn_fair", Emoji = "🏫", Year = 5, Term = 1, Week = 6, Day = 1 },
            new Stage { Id = "sn_rec", Emoji = "💌", Year = 5, Term = 1, Week = 7, Day = 1 },
            new Stage { Id = "sn_mock", Emoji = "📝", Year = 5, Term = 1, Week = 9, Day = 1 },
            new Stage { Id = "sn_lastsport", Emoji = "🏟", Year = 5, Term = 1, Week = 16, Day = 1 },
            new Stage { Id = "sn_slump", Emoji = "😴", Year = 5, Term = 2, Week = 4, Day = 1 },
            new Stage { Id = "sn_prom", Emoji = "🎤", Year = 5, Term = 2, Week = 13, Day = 1 },
            new Stage { Id = "sn_pass", Emoji = "🌱", Year = 5, Term = 2, Week = 15, Day = 1 },
            new Stage { Id = "sn_sign", Emoji = "🎉", Year = 5, Term = 2, Week = 17, Day = 1 },
            new Stage { Id = "sn_clean", Emoji = "🎒", Year = 5, Term = 2, Week = 18, Day = 1 },
            new Stage { Id = "sn_rehearse", Emoji = "🎓", Year = 5, Term = 2, Week = 20, Day = 0 },
        };

        public static Stage Find(string id) => Stages.FirstOrDefault(s => s.Id == id);

        static uint H(GameState state, int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(state.seed * 31 + 7);
                h ^= (uint)(a + 11) * 0x9E3779B1u;
                h ^= h >> 15;
                h ^= (uint)(b + 23) * 0x85EBCA6Bu;
                h ^= h >> 13;
                h ^= (uint)(c + 37) * 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        public static FutureState Ensure(GameState state)
        {
            if (state.future == null) state.future = new FutureState();
            var f = state.future;
            if (f.dream == null) f.dream = "";
            if (f.pendingId == null) f.pendingId = "";
            if (f.done == null) f.done = new List<string>();
            if (f.pick == null || f.pick.Length != 4) f.pick = new[] { -1, -1, -1, -1 };
            if (f.pick3 == null || f.pick3.Length != 3) f.pick3 = new[] { -1, -1, -1 };
            if (f.result == null || f.result.Length != 4) f.result = new int[4];
            if (f.offer == null || f.offer.Length != 4) f.offer = new[] { -1, -1, -1, -1 };
            if (f.path == null) f.path = "";
            if (f.band == null) f.band = "";
            if (f.aid == null) f.aid = "";
            if (f.fates == null) f.fates = new List<FriendFate>();
            if (f.acts == null) f.acts = new List<string>();
            return f;
        }

        public static bool Active(GameState state) => state?.player != null && !state.player.ended && state.clock != null;

        // ---------- ปฏิทิน ----------

        static int YearOf(int week) => ((week - 1) / GameCatalog.TermWeeks) / 2;
        static int TermOf(int week) => (((week - 1) / GameCatalog.TermWeeks) % 2) + 1;
        static int WeekOf(int week) => ((week - 1) % GameCatalog.TermWeeks) + 1;

        public static int AbsWeek(Stage st) => st.Year * 2 * GameCatalog.TermWeeks + (st.Term - 1) * GameCatalog.TermWeeks + st.Week;

        public static Stage Pending(GameState state)
        {
            var f = state?.future;
            if (f == null || string.IsNullOrEmpty(f.pendingId)) return null;
            var st = Find(f.pendingId);
            if (st == null) f.pendingId = "";
            return st;
        }

        /// <summary>ด่านนี้ไม่ต้องเล่นแล้ว (เข้ามหาวิทยาลัยได้แล้ว หรือไม่ได้สมัครรอบนั้น)</summary>
        /// <summary>ด่านนี้จะถูกข้ามไปเงียบๆ หรือไม่ (ใช้ซ่อนจากปฏิทิน)</summary>
        public static bool WillSkip(GameState state, Stage st) => Skippable(state, st);

        static bool Skippable(GameState state, Stage st)
        {
            var f = Ensure(state);
            switch (st.Id)
            {
                case "dream": return f.dream.Length > 0;
                case "tcas1r": return f.pick[0] < 0;
                case "tcas2r": return f.pick[1] < 0;
                case "tcas3r": return f.pick3[0] < 0;
                case "tcas1": case "tcas2": case "tcas3": case "tcas4": case "prep": case "prep2": return f.placed >= 0;
                case "interview": return f.pick[0] < 0 || f.placed >= 0;
                case "interview2": return f.pick[1] < 0 || f.placed >= 0;
                case "friends": return BestFriend(state) == null;
            }
            return false;
        }

        public static void QueueIfDue(GameState state)
        {
            if (!Active(state)) return;
            var f = Ensure(state);
            if (f.pendingId.Length > 0) return;
            int week = state.clock.week, day = state.clock.day;
            int year = YearOf(week), term = TermOf(week), wk = WeekOf(week);
            foreach (var st in Stages)
            {
                if (st.Year != year || st.Term != term || st.Week != wk || st.Day != day) continue;
                if (f.done.Contains(st.Id)) continue;
                if (Skippable(state, st)) { f.done.Add(st.Id); continue; }
                f.pendingId = st.Id;
                TurnEngine.AddFeed(state, "Flag", "game.fut.feed.today", "k:game.fut.stage." + st.Id);
                return;
            }
        }

        /// <summary>ด่านถัดไปที่ยังไม่ถึง ใช้ในหน้าอนาคต (null = หมดแล้ว)</summary>
        public static Stage NextStage(GameState state)
        {
            var f = Ensure(state);
            int now = state.clock?.week ?? 1;
            return Stages.Where(s => !f.done.Contains(s.Id) && AbsWeek(s) >= now && !Skippable(state, s))
                .OrderBy(AbsWeek).FirstOrDefault();
        }

        public static void Done(GameState state, string id)
        {
            var f = Ensure(state);
            if (!f.done.Contains(id)) f.done.Add(id);
            if (f.pendingId == id) f.pendingId = "";
        }

        // ---------- ความฝันและพอร์ต ----------

        public static void SetDream(GameState state, string id)
        {
            if (FindCareer(id) == null) return;
            var f = Ensure(state);
            if (f.placed >= 0) return;
            f.dream = id;
        }

        /// <summary>เลือกอาชีพให้เองจากทักษะที่เด่นที่สุด (ใช้ตอนผู้เล่นข้ามการเลือก)</summary>
        public static string AutoDream(GameState state)
        {
            var sk = state.player.skills ?? new int[GameCatalog.Skills.Length];
            int best = 0, bestV = -1;
            for (int i = 0; i < sk.Length; i++) if (sk[i] > bestV) { bestV = sk[i]; best = i; }
            if (state.player.study >= 60 && state.player.study >= bestV) return "scientist";
            switch (best)
            {
                case 0: return "lawyer";
                case 1: return "teacher";
                case 2: return "athlete";
                case 3: return "designer";
                default: return "programmer";
            }
        }

        public static Career MyCareer(GameState state)
        {
            var f = Ensure(state);
            return FindCareer(f.dream) ?? FindCareer(AutoDream(state));
        }

        public struct Part
        {
            public string Key;
            public int Value, Max;
        }

        static int HistoryRankCount(GameState state, int maxRank)
        {
            var hist = state.schoolEvents?.rival?.history;
            if (hist == null) return 0;
            int n = 0;
            foreach (var y in hist) if (y != null && y.rank != null && y.rank.Length > 3 && y.rank[3] >= 1 && y.rank[3] <= maxRank) n++;
            return n;
        }

        static int SkillScore(GameState state, Career c)
        {
            int v = c.Skill >= 0 && state.player.skills != null && c.Skill < state.player.skills.Length
                ? state.player.skills[c.Skill]
                : state.player.study;
            return Mathf.Clamp(v, 0, 100);
        }

        /// <summary>พอร์ตโฟลิโอแยกหมวด รวมเต็ม 100 · ดึงจากสิ่งที่ผู้เล่นทำมาทั้ง 6 ปี</summary>
        public static List<Part> PortfolioParts(GameState state)
        {
            var career = MyCareer(state);
            var st = state.study;
            int honor = 0, mastery = 0, proj = 0;
            if (st?.portfolio != null)
                foreach (var t in st.portfolio)
                {
                    if (t.StartsWith("honor:")) honor++;
                    else if (t.StartsWith("mastery:")) mastery++;
                    // ผลงานจากแล็บ (วางบนชั้น ทำแบบยากครบ) นับเป็นงานวิชาการเหมือนโครงงานเต็มสิบ
                    else if (t.StartsWith("proj10:") || t.StartsWith(LabCatalog.ShowToken) || t == LabCatalog.BookToken) proj++;
                }
            int academic = Mathf.Min(40, Mathf.Min(16, honor * 4) + Mathf.Min(12, mastery * 3) + Mathf.Min(12, proj * 3));
            int skill = SkillScore(state, career) / 5;                       // 0-20
            int council = 0;
            var hall = state.council?.hall;
            if (hall != null) council += Mathf.Min(8, hall.Count(h => h != null && h.isPlayer) * 4);
            if (StudentCouncilSystem.PlayerParty(state) >= 0) council += 2;
            int club = Mathf.Min(6, (int)((state.clubs?.playerClubYears ?? 0) * 1.5f));
            int librarian = st?.portfolio != null && st.portfolio.Contains(LibrarySystem.PortfolioTag) ? 3 : 0;   // หัวหน้าบรรณารักษ์อาสา
            int starter = st?.portfolio != null && st.portfolio.Contains(SchoolIssueSystem.PortfolioTag) ? 3 : 0;   // ผู้ริเริ่ม: ยื่นเรื่องของโรงเรียนจนได้แก้จริง
            int lead = Mathf.Min(16, council + club + librarian + starter);
            int house = 0;
            var se = state.schoolEvents;
            if (se != null && se.titles != null)
            {
                int h = SchoolEventSystem.PlayerHouse(state);
                if (h >= 0 && h < se.titles.Length) house = Mathf.Min(4, se.titles[h] * 2);
            }
            int school = Mathf.Min(10, house + Mathf.Min(6, HistoryRankCount(state, 3) * 3));
            int character = Mathf.Min(14, Mathf.Clamp(state.player.conduct, 0, 100) / 14 + Mathf.Clamp(state.player.recognition, 0, 100) / 20);
            int prepVal = Mathf.Clamp(Ensure(state).portBoost, 0, 12);
            return new List<Part>
            {
                new Part { Key = "academic", Value = academic, Max = 40 },
                new Part { Key = "skill", Value = skill, Max = 20 },
                new Part { Key = "lead", Value = lead, Max = 16 },
                new Part { Key = "school", Value = school, Max = 10 },
                new Part { Key = "char", Value = character, Max = 14 },
                new Part { Key = "prep", Value = prepVal, Max = 12 },
            };
        }

        public static int Portfolio(GameState state) => Mathf.Clamp(PortfolioParts(state).Sum(p => p.Value), 0, 100);

        /// <summary>GPAX ปรับเป็น 0-100 (ยังไม่มีสมุดพก = 50)</summary>
        public static int GpaxScore(GameState state)
        {
            var r = state.study?.reports;
            if (r == null || r.Count == 0) return 50;
            return Mathf.Clamp(r[r.Count - 1].gpaxX100 / 4, 0, 100);
        }

        // ---------- ความน่าจะเป็นรอบต่างๆ ----------

        public static int Strength(GameState state, int round)
        {
            var career = MyCareer(state);
            int gSnap = state.future != null && state.future.gpaxAt != null && round >= 0 && round < state.future.gpaxAt.Length ? state.future.gpaxAt[round] : -1;
            int port = Portfolio(state), gpax = gSnap >= 0 ? gSnap : GpaxScore(state), skill = SkillScore(state, career);
            int exam = state.future != null && state.future.exam >= 0 ? state.future.exam : gpax;
            float s;
            switch (round)
            {
                case 0: s = 0.60f * port + 0.25f * gpax + 0.15f * skill; break;
                case 1: s = 0.35f * port + 0.50f * gpax + 0.15f * skill; break;
                case 2: s = 0.30f * gpax + 0.70f * exam; break;
                default: s = 0.35f * port + 0.35f * gpax + 0.30f * exam; break;
            }
            if (round == 0 && state.future != null && state.future.interview >= 0)
                s += (state.future.interview - 50) * 0.15f;
            if (round == 1 && state.future != null && state.future.interview2 >= 0)
                s += (state.future.interview2 - 50) * 0.12f;
            return Mathf.RoundToInt(s);
        }

        public static int Threshold(GameState state, int round, int uni)
        {
            var career = MyCareer(state);
            int noise = (int)(H(state, uni, career.Id.Length * 13 + career.Id[0], 5) % 9) - 4;
            return TierBase[TierOf(uni)] + career.Diff + noise + RoundAdj[round];
        }

        public static int Chance(GameState state, int round, int uni) =>
            Mathf.Clamp(55 + (Strength(state, round) - Threshold(state, round, uni)) * 3, 2, 98);

        /// <summary>0 เสี่ยง · 1 พอมีลุ้น · 2 โอกาสสูง</summary>
        public static int ChanceBand(GameState state, int round, int uni)
        {
            int c = Chance(state, round, uni);
            return c >= 75 ? 2 : c >= 45 ? 1 : 0;
        }

        static bool Roll(GameState state, int round, int uni) =>
            H(state, round, uni, 77) % 100 < (uint)Chance(state, round, uni);

        // ---------- สมัครและประกาศผล ----------

        public static void Apply(GameState state, int round, int uni)
        {
            var f = Ensure(state);
            if (round < 0 || round > 3 || uni < 0 || uni >= UniCount) return;
            f.pick[round] = uni;
            if (round == 2) f.pick3[0] = uni;
            if (f.gpaxAt == null || f.gpaxAt.Length < 4) f.gpaxAt = new[] { -1, -1, -1, -1 };
            f.gpaxAt[round] = GpaxScore(state);   // ยื่นแล้วใช้ GPAX ณ วันยื่น ไม่เปลี่ยนตามใบรายงานที่ออกทีหลัง
        }

        public static void ApplyRank3(GameState state, int[] picks)
        {
            var f = Ensure(state);
            for (int i = 0; i < 3; i++) f.pick3[i] = picks != null && i < picks.Length ? picks[i] : -1;
            f.pick[2] = f.pick3[0];
            if (f.gpaxAt == null || f.gpaxAt.Length < 4) f.gpaxAt = new[] { -1, -1, -1, -1 };
            f.gpaxAt[2] = GpaxScore(state);
        }

        /// <summary>ประกาศผลรอบนั้น (เรียกซ้ำได้ ไม่เปลี่ยนผล)</summary>
        public static void ResolveRound(GameState state, int round)
        {
            var f = Ensure(state);
            if (f.result[round] != 0) return;
            if (round == 2)
            {
                foreach (int u in f.pick3)
                {
                    if (u < 0) continue;
                    if (Roll(state, 2, u)) { f.result[2] = 1; f.offer[2] = u; return; }
                }
                f.result[2] = 2;
                return;
            }
            int uni = f.pick[round];
            if (uni < 0) return;
            if (Roll(state, round, uni)) { f.result[round] = 1; f.offer[round] = uni; }
            else f.result[round] = 2;
        }

        public static void Accept(GameState state, int round, string aid = "")
        {
            var f = Ensure(state);
            if (f.result[round] != 1) return;
            f.aid = aid ?? "";
            f.result[round] = 3;
            f.placed = f.offer[round];
            f.placedRound = round;
            f.path = "uni";
            TurnEngine.AddFeed(state, "GraduationCap", "game.fut.feed.placed", "k:game.fut.uni." + f.placed);
        }

        public static void Decline(GameState state, int round)
        {
            var f = Ensure(state);
            if (f.result[round] == 1) f.result[round] = 4;
        }

        public static bool PathOpen(GameState state, string path)
        {
            switch (path)
            {
                case "abroad": return state.Me != null && state.Me.wealth >= 4;
                case "biz":
                    var sk = state.player.skills;
                    return sk != null && sk.Length > 4 && sk[1] + sk[4] >= 60;
                default: return true;
            }
        }

        public static void ChoosePath(GameState state, string path)
        {
            var f = Ensure(state);
            if (f.placed >= 0 || !PathOpen(state, path)) return;
            f.path = path;
        }

        public static int ExamScore(GameState state, int perf)
        {
            int gpax = GpaxScore(state);
            // ข้อสอบจริงมีน้ำหนักมากที่สุด GPAX กับพื้นฐานการเรียนช่วยรองลงมา
            return Mathf.Clamp(Mathf.RoundToInt(0.25f * gpax + 0.15f * state.player.study + 0.6f * Mathf.Clamp(perf, 0, 100)) + Ensure(state).examBoost, 0, 100);
        }

        /// <summary>ส่งผลข้อสอบ TCAS จริงจากห้องสอบ: ถ่วงน้ำหนักวิชาที่สายฝันเน้น และหักตามความเหนื่อยล้า คืนคะแนน 0-20 ให้ห้องสอบ</summary>
        public static int SubmitTcas(GameState state, Dictionary<int, int> correct, Dictionary<int, int> total)
        {
            int perf = TcasPerf(state, correct, total);
            TakeExam(state, perf);
            return Mathf.Clamp(Mathf.RoundToInt(perf / 5f), 0, 20);
        }

        /// <summary>ผลข้อสอบ TCAS เป็นเปอร์เซ็นต์ 0-100 (ถ่วงวิชาที่สายฝันเน้น และหักตามความเหนื่อยล้า) ใช้ทั้งสอบจริงและสอบจำลอง</summary>
        public static int TcasPerf(GameState state, Dictionary<int, int> correct, Dictionary<int, int> total)
        {
            var emph = TcasExam.Emphasis(MyCareer(state).Id);
            double num = 0, den = 0;
            foreach (string subj in TcasExam.Core)
            {
                int idx = Array.IndexOf(GameCatalog.Subjects, subj);
                if (total == null || !total.TryGetValue(idx, out int t) || t <= 0) continue;
                int c = correct != null && correct.TryGetValue(idx, out int cc) ? Mathf.Clamp(cc, 0, t) : 0;
                double w = emph.Contains(subj) ? 1.5 : 1.0;
                num += w * c / t;
                den += w;
            }
            double acc = den > 0 ? num / den : 0.4;
            int fatigue = state.player.fatigue;
            double fatigueFactor = fatigue >= 80 ? 0.85 : fatigue >= 65 ? 0.93 : 1.0;
            return Mathf.Clamp(Mathf.RoundToInt((float)(acc * 100 * fatigueFactor)), 0, 100);
        }

        /// <summary>คะแนนสอบโดยประมาณตอนข้ามวันสอบ (ไม่ได้ลงสนาม): ดูจากความเข้าใจวิชาแกนและคะแนนเรียน</summary>
        public static int AutoExamPerf(GameState state)
        {
            var st = state.study;
            float u = 40;
            if (st?.understanding != null)
            {
                float sum = 0; int n = 0;
                foreach (string subj in TcasExam.Core)
                {
                    int idx = Array.IndexOf(GameCatalog.Subjects, subj);
                    if (idx >= 0 && idx < st.understanding.Length) { sum += st.understanding[idx]; n++; }
                }
                if (n > 0) u = sum / n;
            }
            return Mathf.Clamp(Mathf.RoundToInt(0.6f * u + 0.4f * state.player.study) - 10, 20, 90);
        }

        public static void TakeExam(GameState state, int perf)
        {
            var f = Ensure(state);
            f.exam = ExamScore(state, perf);
        }

        /// <summary>เดินเทิร์นโดยไม่ได้เปิดการ์ด: ระบบตัดสินใจให้แบบปลอดภัย</summary>
        public static void AutoResolvePending(GameState state)
        {
            var st = Pending(state);
            if (st == null) return;
            var f = Ensure(state);
            if (SeniorSystem.IsSenior(st.Id)) SeniorSystem.AutoChoose(state, st.Id);
            else switch (st.Id)
            {
                case "dream": f.dream = AutoDream(state); break;
                case "tcas1": case "tcas2": case "tcas4":
                    if (f.dream.Length == 0) f.dream = AutoDream(state);
                    Apply(state, st.Round, SafestGood(state, st.Round));
                    if (st.Round == 3) { ResolveRound(state, 3); if (f.result[3] == 1) Accept(state, 3, AutoAid(state, f.offer[3])); }
                    break;
                case "tcas3":
                    if (f.dream.Length == 0) f.dream = AutoDream(state);
                    ApplyRank3(state, new[] { BestReach(state, 2), SafestGood(state, 2), -1 });
                    break;
                case "exam": TakeExam(state, AutoExamPerf(state)); break;
                case "prep": case "prep2": ApplyPrep(state, "tutor"); break;
                case "interview": TakeInterview(state, new[] { 3, 3, 3, 3, 3 }); break;
                case "interview2": TakeInterview(state, new[] { 3, 3, 3, 3, 3 }, true); break;
                case "friends": ComputeFriends(state); break;
                case "tcas1r": case "tcas2r": case "tcas3r":
                    ResolveRound(state, st.Round);
                    if (f.result[st.Round] == 1) Accept(state, st.Round, AutoAid(state, f.offer[st.Round]));
                    break;
            }
            Done(state, st.Id);
        }

        /// <summary>มหาวิทยาลัยที่เสี่ยงปานกลางและระดับสูงที่สุด</summary>
        public static int BestReach(GameState state, int round)
        {
            for (int u = 0; u < UniCount; u++) if (Chance(state, round, u) >= 45) return u;
            return UniCount - 1;
        }

        /// <summary>มหาวิทยาลัยระดับสูงสุดที่โอกาสสูง (ถ้าไม่มี เลือกแห่งที่ง่ายที่สุด)</summary>
        public static int SafestGood(GameState state, int round)
        {
            for (int u = 0; u < UniCount; u++) if (Chance(state, round, u) >= 75) return u;
            return UniCount - 1;
        }

        // ---------- ติวและเตรียมสอบ ----------

        public static readonly string[] PrepKinds = { "tutor", "port", "interview", "rest" };

        public static void ApplyPrep(GameState state, string kind)
        {
            var f = Ensure(state);
            var p = state.player;
            switch (kind)
            {
                case "tutor": f.examBoost = Mathf.Min(12, f.examBoost + 6); break;
                case "port": f.portBoost = Mathf.Min(12, f.portBoost + 6); break;
                case "interview": f.intBoost = Mathf.Min(24, f.intBoost + 12); break;
                default: p.happiness = Mathf.Min(100, p.happiness + 5); p.health = Mathf.Min(100, p.health + 3); break;
            }
        }

        // ---------- สัมภาษณ์รอบ Portfolio ----------

        public const int InterviewQuestions = 5;
        public const int KindReal = 0, KindPassion = 1, KindBluff = 2, KindSafe = 3;

        /// <summary>ลำดับตัวเลือกที่แสดงของคำถามข้อ q (ค่าในอาร์เรย์คือชนิดคำตอบ 0 เล่าจากของจริง · 1 พูดจากใจ · 2 อวดเกินจริง · 3 ตอบปลอดภัย) สลับตำแหน่งเพื่อไม่ให้เดาจากลำดับ</summary>
        public static int[] IvOrder(GameState state, int q, bool second)
        {
            var order = new[] { 0, 1, 2, 3 };
            var rng = new System.Random(unchecked((int)H(state, 90 + q, second ? 1 : 0, 11)));
            for (int i = order.Length - 1; i > 0; i--)
            {
                int k = rng.Next(i + 1);
                int t = order[i]; order[i] = order[k]; order[k] = t;
            }
            return order;
        }

        /// <summary>คำตอบแบบอวดเกินจริงจะถูกจับได้หรือไม่ ยิ่งพอร์ตแน่นยิ่งถูกจับยาก</summary>
        public static bool BluffCaught(GameState state, int q, bool second) =>
            H(state, 70 + q, second ? 1 : 0, 5) % 100 < (uint)Mathf.Clamp(88 - Portfolio(state), 8, 85);

        /// <summary>คะแนนคำตอบ 0-100 ของคำถามข้อ q ตามชนิดคำตอบที่เลือก</summary>
        public static int AnswerScore(GameState state, int q, int kind, bool second = false)
        {
            var p = state.player;
            var sk = p.skills ?? new int[GameCatalog.Skills.Length];
            uint h = H(state, 40 + q, kind + (second ? 4 : 0), 3);
            float v;
            switch (kind)
            {
                case KindReal: v = 42 + Portfolio(state) * 0.33f + (Mathf.Clamp(p.conduct, 0, 100) - 60) / 10f + ((int)(h % 13) - 6); break;
                case KindPassion: v = 38 + SkillScore(state, MyCareer(state)) * 0.3f + (sk.Length > 0 ? sk[0] : 0) * 0.25f + ((int)(h % 21) - 10); break;
                case KindBluff: v = BluffCaught(state, q, second) ? 10 : 84; break;
                default: v = 50 + ((int)(h % 9) - 4); break;
            }
            v += Ensure(state).intBoost / 3f;
            return Mathf.Clamp(Mathf.RoundToInt(v), 0, 100);
        }

        public static int TakeInterview(GameState state, int[] kinds, bool second = false)
        {
            var f = Ensure(state);
            int sum = 0, n = 0;
            for (int q = 0; q < InterviewQuestions; q++)
            {
                int k = kinds != null && q < kinds.Length ? kinds[q] : KindSafe;
                sum += AnswerScore(state, q, k, second);
                n++;
            }
            int score = n > 0 ? sum / n : 50;
            if (second) f.interview2 = score; else f.interview = score;
            return score;
        }

        // ---------- ทุนและค่าเทอม ----------

        static readonly int[] TierCost = { 0, 4, 3, 2, 1 };

        public static int AidGap(GameState state, int uni) =>
            Mathf.Max(0, TierCost[TierOf(uni)] - (state.Me?.wealth ?? 3));

        public static int ScholarChance(GameState state) =>
            Mathf.Clamp(Mathf.RoundToInt(20 + (GpaxScore(state) + Portfolio(state)) / 2f * 0.5f + (5 - (state.Me?.wealth ?? 3)) * 6)
                + (StaffRoomSystem.HasUniCert(state) ? StaffRoomCatalog.CertUniBonus : 0), 5, 90);

        /// <summary>ขอทุน: ได้ทุน = true · ไม่ได้ทุนจะกลายเป็นกู้ กยศ. ให้เอง</summary>
        public static bool RollScholarship(GameState state) =>
            H(state, 61, state.future?.offer?.Max() ?? 0, 4) % 100 < (uint)ScholarChance(state);

        public static string AutoAid(GameState state, int uni)
        {
            if (AidGap(state, uni) <= 0) return "";
            return RollScholarship(state) ? "scholar" : "loan";
        }

        // ---------- เพื่อนสนิทตอนประกาศผล ----------

        public static List<Student> Friends(GameState state)
        {
            var list = new List<Student>();
            var bf = BestFriend(state);
            if (bf != null) list.Add(bf);
            foreach (var r in state.relations.Where(r => r != null && r.student >= 0 && r.student != state.player.studentId
                && r.student < state.world.students.Count).OrderByDescending(r => r.close))
            {
                if (list.Count >= 3) break;
                var s = state.world.students[r.student];
                if (!list.Contains(s)) list.Add(s);
            }
            return list;
        }

        public static void ComputeFriends(GameState state)
        {
            var f = Ensure(state);
            if (f.fates.Count > 0) return;
            int myTier = f.placed >= 0 ? TierOf(f.placed) : 5;
            foreach (var s in Friends(state))
            {
                float score = s.study * 0.7f + s.tier * 10 + (int)(H(state, s.id, 50, 1) % 30);
                int tier = score >= 80 ? 1 : score >= 62 ? 2 : score >= 45 ? 3 : score >= 30 ? 4 : 5;
                int uni = tier <= 4 ? (tier - 1) * 2 + (int)(H(state, s.id, 51, 2) % 2) : -1;
                string scene;
                if (uni >= 0 && uni == f.placed) scene = "same";
                else if (uni >= 0 && f.placed >= 0) scene = "apart";
                else if (uni < 0 && f.placed >= 0) scene = "me_in";
                else if (uni >= 0) scene = "fr_in";
                else scene = "both_fail";
                f.fates.Add(new FriendFate { id = s.id, uni = uni, scene = scene });
            }
        }

        public static void ReactFriend(GameState state, int index, int reaction)
        {
            var f = Ensure(state);
            if (index < 0 || index >= f.fates.Count) return;
            var fate = f.fates[index];
            fate.reaction = reaction;
            var rel = state.relations.FirstOrDefault(r => r != null && r.student == fate.id);
            if (rel != null) rel.close = Mathf.Clamp(rel.close + (reaction == 0 ? 6 : reaction == 1 ? 3 : 0), 0, 100);
            if (reaction < 2) state.player.happiness = Mathf.Min(100, state.player.happiness + 2);
        }

        // ---------- ปาร์ตี้วันสุดท้าย ----------

        public static readonly string[] PartyActs = { "shirt", "photo", "teacher", "letter" };

        public static void DoParty(GameState state, List<string> acts)
        {
            var f = Ensure(state);
            f.acts = new List<string>(acts);
            f.partyDone = true;
            state.player.happiness = Mathf.Min(100, state.player.happiness + 3 * acts.Count);
            if (acts.Contains("teacher")) state.player.conduct = Mathf.Min(100, state.player.conduct + 3);
            if (acts.Contains("photo")) state.player.recognition = Mathf.Min(100, state.player.recognition + 2);
        }

        public static List<Student> Classmates(GameState state, int max)
        {
            int me = state.player.studentId;
            return state.world.students
                .Where(s => s != null && s.room == state.world.playerRoom && s.id != me)
                .OrderBy(s => s.id).Take(max).ToList();
        }

        // ---------- จบเรื่อง ----------

        public static string BandOf(FutureState f)
        {
            if (f.path == "uni" && f.placed >= 0)
            {
                switch (TierOf(f.placed)) { case 1: return "top"; case 2: return "good"; case 3: return "local"; default: return "open"; }
            }
            return string.IsNullOrEmpty(f.path) || f.path == "uni" ? "gap" : f.path;
        }

        public static int LifeScore(GameState state)
        {
            var p = state.player;
            int money = Mathf.Clamp(p.money / 20, 0, 100);
            float s = 0.25f * GpaxScore(state) + 0.20f * p.happiness + 0.15f * p.health
                    + 0.15f * p.recognition + 0.10f * money + 0.15f * Portfolio(state);
            int noise = (int)(H(state, 9, 9, 9) % 25) - 12;
            string aid = state.future?.aid ?? "";
            int aidFx = aid == "scholar" ? 5 : aid == "loan" ? -6 : aid == "family" ? -3 : 0;
            return Mathf.Clamp(Mathf.RoundToInt(s) + noise + aidFx, 0, 100);
        }

        /// <summary>สรุปทางที่เลือกและระดับชีวิต เรียกตอนเปิดสมุดรุ่น (ทำซ้ำได้ ผลคงเดิม)</summary>
        public static void Finalize(GameState state)
        {
            var f = Ensure(state);
            if (f.finalized) return;
            if (f.dream.Length == 0) f.dream = AutoDream(state);
            if (f.path.Length == 0) f.path = f.placed >= 0 ? "uni" : "gap";
            f.band = BandOf(f);
            f.lifeScore = LifeScore(state);
            f.level = f.lifeScore >= 62 ? 2 : f.lifeScore >= 42 ? 1 : 0;
            f.finalized = true;
            RememberEnding(f);
        }

        public static string EndingKey(FutureState f) => f.band + ":" + f.dream;

        public const int EndingTotal = 8 * 10;

        const string PrefKey = "cc.endings";

        static void RememberEnding(FutureState f)
        {
            try
            {
                var set = Collected();
                if (set.Add(EndingKey(f)))
                {
                    PlayerPrefs.SetString(PrefKey, string.Join(",", set));
                    PlayerPrefs.Save();
                }
            }
            catch (Exception) { }
        }

        public static HashSet<string> Collected()
        {
            try
            {
                string raw = PlayerPrefs.GetString(PrefKey, "");
                return new HashSet<string>(raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            }
            catch (Exception) { return new HashSet<string>(); }
        }

        // ---------- 10 ปีข้างหน้า ----------

        public sealed class Chapter
        {
            public int Years;                 // ผ่านไปกี่ปีหลังจบ ม.6
            public string Emoji, TitleKey, BodyKey, TailKey;
            public string[] Args;
        }

        public static Student Partner(GameState state)
        {
            try
            {
                var link = RomanceSystem.Partners(state)?.FirstOrDefault(l => l != null && l.stage == "dating");
                if (link != null && link.studentId >= 0 && link.studentId < state.world.students.Count) return state.world.students[link.studentId];
            }
            catch (Exception) { }
            return null;
        }

        public static Student BestFriend(GameState state)
        {
            var me = state.Me;
            if (me != null && me.friend >= 0 && me.friend < state.world.students.Count) return state.world.students[me.friend];
            Relation best = null;
            foreach (var r in state.relations)
                if (r != null && r.student >= 0 && r.student != me?.id && (best == null || r.close > best.close)) best = r;
            return best != null ? state.world.students[best.student] : null;
        }

        static readonly int[] After = { 1, 4, 7, 10 };

        public static string Level(FutureState f) => f.level >= 2 ? "shine" : f.level == 1 ? "steady" : "hard";

        public static List<Chapter> Timeline(GameState state)
        {
            Finalize(state);
            var f = state.future;
            var list = new List<Chapter>();
            string career = "k:game.fut.career." + f.dream + ".name";
            string fac = "k:game.fut.career." + f.dream + ".fac";
            string uni = f.placed >= 0 ? "k:game.fut.uni." + f.placed : "k:game.fut.none";
            foreach (int y in After)
            {
                var ch = new Chapter
                {
                    Years = y,
                    Emoji = y == 1 ? "🎓" : y == 4 ? "🏁" : y == 7 ? "🌱" : "👑",
                    TitleKey = "game.fut.after." + y,
                    BodyKey = "game.fut.t." + y + "." + f.band,
                    TailKey = "game.fut.lv." + y + "." + Level(f),
                    Args = new[] { career, fac, uni },
                };
                list.Add(ch);
            }
            return list;
        }

        /// <summary>คู่รัก: 0 ไม่มี · 1 ยังคบกัน · 2 เลิกกัน · 3 เป็นเพื่อนกัน</summary>
        public static int LoveFate(GameState state, out Student partner)
        {
            var pt = Partner(state);
            partner = pt;
            if (pt == null) return 0;
            int ptId = pt.id;
            var link = RomanceSystem.Partners(state)?.FirstOrDefault(l => l != null && l.studentId == ptId);
            int aff = link?.affection ?? 50;
            uint r = H(state, 3, ptId, 11) % 100;
            if (r < (uint)Mathf.Clamp(aff - 15, 5, 85)) return 1;
            return r % 2 == 0 ? 2 : 3;
        }

        /// <summary>ป้ายรางวัลประจำรุ่นที่ผู้เล่นได้ (สูงสุด 3 อัน เรียงตามคะแนน)</summary>
        public static List<string> Awards(GameState state)
        {
            var p = state.player;
            var sk = p.skills ?? new int[GameCatalog.Skills.Length];
            var cand = new List<(string id, int v)>
            {
                ("scholar", GpaxScore(state)),
                ("star", p.recognition),
                ("model", p.conduct),
                ("sunny", p.happiness),
                ("leader", sk.Length > 1 ? sk[1] : 0),
                ("artist", sk.Length > 3 ? sk[3] : 0),
                ("athlete", sk.Length > 2 ? sk[2] : 0),
                ("talker", sk.Length > 0 ? sk[0] : 0),
            };
            return cand.OrderByDescending(c => c.v).Take(3).Select(c => c.id).ToList();
        }
    }
}
