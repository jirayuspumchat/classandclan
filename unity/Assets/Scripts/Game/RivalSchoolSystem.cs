using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    [Serializable]
    public class RivalYear
    {
        public int year;
        public int[] schoolRank = new int[10];   // อันดับรวมของทุกโรงเรียนปีนั้น (ดัชนีโรงเรียน)
        public int[] rank = new int[4];      // อันดับของโรงเรียนเรา: กีฬา วิชาการ ดนตรี รวม (1-10)
        public int[] winner = new int[4];    // โรงเรียนที่ชนะแต่ละด้าน (0 = โรงเรียนเรา)
    }

    [Serializable]
    public class RivalState
    {
        public int year = -1;
        public int closedYear = -1;
        public bool sportsDayWon;                          // คณะสีของผู้เล่นชนะวันกีฬาสีปีนี้ (ส่งผลต่อทีมกีฬา)
        public int[] own = new int[0];                     // แรงส่งสะสมของโรงเรียนเรา 3 ด้าน (บวกลบจากผลงานและวันกีฬาสี ±15) บวกกับพลังจากนักเรียนทั้งโรงเรียน
        public int[] strength = new int[0];                // พลังโรงเรียนคู่แข่ง 9 แห่ง x 3 ด้าน (ดัชนี (s-1)*3+cat)
        public int[] score = new int[0];                   // คะแนนปีนี้ ดัชนี cat*10+school (0 = โรงเรียนเรา)
        public bool[] played = new bool[3];
        public List<RivalYear> history = new List<RivalYear>();
    }

    /// <summary>
    /// โรงเรียนคู่แข่ง: โรงเรียนเรากับอีก 9 แห่งแข่งกันทุกปีใน 3 ด้าน (กีฬา วิชาการ ดนตรี) แล้วจัดอันดับ 1-10
    /// ผู้เล่นเป็นตัวแทนโรงเรียนด้วยมินิเกม ผลงานกำหนดคะแนนโรงเรียน วันกีฬาสีที่คณะสีผู้เล่นชนะช่วยทีมกีฬา
    /// </summary>
    public static class RivalSchoolSystem
    {
        public const int Schools = 10;
        public static readonly string[] Cats = { "sports", "academic", "music" };

        public sealed class Result
        {
            public int Cat;
            public int Rank;                         // 1-10
            public int[] Scores = new int[Schools];  // คะแนนทุกโรงเรียนในด้านนี้
        }

        static uint Mix(int seed, int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= (uint)(a + 17) * 0x85EBCA6Bu;
                h = (h ^ (h >> 15)) * 0xC2B2AE35u;
                h ^= (uint)(b + 4099) * 0x27D4EB2Fu;
                h = (h ^ (h >> 13)) * 0x165667B1u;
                h ^= (uint)(c + 101) * 0x9E3779B1u;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>ประเภทโรงเรียน: กำหนดความถนัดคงที่ (โรงเรียนกีฬาเด่นกีฬา วิทย์เด่นวิชาการ ศิลป์เด่นดนตรี)</summary>
        public static readonly string[] Types = { "public", "public", "private", "science", "public", "lab", "private", "sports", "arts", "public" };

        public static int Bias(int school, int cat)
        {
            if (school < 0 || school >= Types.Length) return 0;
            string t = Types[school];
            return (t == "sports" && cat == 0) || (t == "science" && cat == 1) || (t == "arts" && cat == 2) ? 8 : 0;
        }

        /// <summary>พลังแต่ละด้านของโรงเรียน (ใช้โชว์ในหน้าข้อมูลโรงเรียน)</summary>
        public static int Power(GameState state, int school, int cat)
        {
            var r = Ensure(state);
            return school == 0 ? Clamp(PopStrength(state, cat) + r.own[cat], 0, 100) : Clamp(r.strength[(school - 1) * 3 + cat] + Bias(school, cat), 0, 100);
        }

        public sealed class Pop
        {
            public int Count;
            public float Jock, Nerd, Artist;     // สัดส่วนนักเรียนแต่ละสาย 0-1
            public float AvgStudy;               // คะแนนเรียนเฉลี่ยทั้งโรงเรียน
            public float TierJock, TierNerd, TierArtist;   // ระดับเฉลี่ย (B=0 A=1 S=2) ของแต่ละสาย
        }

        public static Pop Population(GameState state)
        {
            var p = new Pop();
            int jock = Array.IndexOf(CreationCatalog.Groups, "jock");
            int nerd = Array.IndexOf(CreationCatalog.Groups, "nerd");
            int artist = Array.IndexOf(CreationCatalog.Groups, "artist");
            int nj = 0, nn = 0, na = 0;
            float tj = 0, tn = 0, ta = 0, study = 0;
            foreach (var s in state.world.students)
            {
                if (s == null || SocialSystem.IsGraduatedOrInactive(s)) continue;
                p.Count++;
                study += s.study;
                if (s.group == jock) { nj++; tj += s.tier; }
                else if (s.group == nerd) { nn++; tn += s.tier; }
                else if (s.group == artist) { na++; ta += s.tier; }
            }
            if (p.Count == 0) return p;
            p.Jock = nj / (float)p.Count; p.Nerd = nn / (float)p.Count; p.Artist = na / (float)p.Count;
            p.AvgStudy = study / p.Count;
            p.TierJock = nj > 0 ? tj / nj : 0; p.TierNerd = nn > 0 ? tn / nn : 0; p.TierArtist = na > 0 ? ta / na : 0;
            return p;
        }

        /// <summary>พลังของโรงเรียนเราจากนักเรียนทั้งโรงเรียน: สายกีฬา/สายเรียน/สายศิลป์ และคุณภาพ (ระดับ B A S) ไม่ได้มาจากผู้เล่นคนเดียว</summary>
        public static int PopStrength(GameState state, int cat)
        {
            var p = Population(state);
            if (p.Count == 0) return 55;
            float v;
            switch (cat)
            {
                case 0: v = 30f + 170f * p.Jock + 8f * p.TierJock; break;
                case 1: v = 18f + 0.7f * p.AvgStudy + 80f * p.Nerd + 5f * p.TierNerd; break;
                default: v = 30f + 170f * p.Artist + 8f * p.TierArtist; break;
            }
            return Clamp((int)Math.Round(v), 25, 90);
        }

        public static int Founded(GameState state, int school) => 1900 + (int)(Mix(state.seed, school, 0, 41) % 90u);

        public static int Students(GameState state, int school)
        {
            if (school == 0)
            {
                int n = state.world?.students?.Count(x => x != null && !SocialSystem.IsGraduatedOrInactive(x)) ?? 0;
                return Math.Max(n, 300);
            }
            return 800 + (int)(Mix(state.seed, school, 0, 42) % 2400u);
        }

        static int Clamp(int n, int lo, int hi) => Math.Max(lo, Math.Min(hi, n));

        public static RivalState Ensure(GameState state)
        {
            var ev = SchoolEventSystem.Ensure(state);
            if (ev.rival == null) ev.rival = new RivalState();
            var r = ev.rival;
            if (r.own == null || r.own.Length != 3)
            {
                r.own = new int[3];
                for (int c = 0; c < 3; c++) r.own[c] = 0;
            }
            for (int c = 0; c < 3; c++)
                if (r.own[c] > 20 || r.own[c] < -20) r.own[c] = 0;   // เซฟรุ่นก่อนเก็บพลังรวม ย้ายมาเป็นแรงส่งสะสม
            if (r.strength == null || r.strength.Length != 27)
            {
                r.strength = new int[27];
                for (int i = 0; i < 27; i++) r.strength[i] = 40 + (int)(Mix(state.seed, i, 0, 2) % 39u);
            }
            if (r.score == null || r.score.Length != 30) r.score = new int[30];
            if (r.played == null || r.played.Length != 3) r.played = new bool[3];
            if (r.history == null) r.history = new List<RivalYear>();
            int year = state.clock != null ? SchoolEventSystem.YearOf(state.clock.week) : 0;
            if (r.year != year)
            {
                if (r.year >= 0)
                    for (int i = 0; i < 27; i++)
                        r.strength[i] = Clamp(r.strength[i] + (int)(Mix(state.seed, i, year, 3) % 17u) - 8, 25, 90);
                r.year = year;
                Array.Clear(r.score, 0, r.score.Length);
                r.played = new bool[3];
                r.sportsDayWon = false;
            }
            return r;
        }

        public static string SchoolName(GameState state, int idx)
        {
            if (idx <= 0)
                return !string.IsNullOrEmpty(state.world?.schoolName) ? state.world.schoolName : Loc.Get("game.rival.own");
            return Loc.Get("game.rival.school." + idx);
        }

        /// <summary>คณะสีของผู้เล่นชนะวันกีฬาสี: ทีมกีฬาของโรงเรียนฟิตขึ้น (บันทึกครั้งเดียวต่อปี)</summary>
        public static void OnSportsDay(GameState state, bool playerHouseWon)
        {
            var r = Ensure(state);
            r.sportsDayWon = playerHouseWon;
            if (playerHouseWon) r.own[0] = Clamp(r.own[0] + 3, -15, 15);
        }

        public static bool SportsDayBonus(GameState state) => Ensure(state).sportsDayWon;

        /// <summary>แข่งหนึ่งด้านของปีนี้ perf = คะแนนมินิเกม 0-100 (-1 = ผู้เล่นไม่ได้ลงแข่ง)</summary>
        public static Result Play(GameState state, int cat, int perf)
        {
            var r = Ensure(state);
            int year = r.year;
            var res = new Result { Cat = cat };
            // คะแนนโรงเรียนมาจากนักเรียนทั้งโรงเรียนเป็นหลัก ผู้เล่นในฐานะตัวแทนเป็นส่วนเสริมราว 1 ใน 5
            int schoolBase = Clamp(PopStrength(state, cat) + r.own[cat], 20, 95);
            int ownBase = perf >= 0 ? (schoolBase * 4 + perf) / 5 : schoolBase;
            int ownScore = ownBase + (int)(Mix(state.seed, year, cat, 11) % 13u) - 6;
            res.Scores[0] = ownScore;
            for (int s = 1; s < Schools; s++)
                res.Scores[s] = r.strength[(s - 1) * 3 + cat] + Bias(s, cat) + (int)(Mix(state.seed, year, cat * 10 + s, 12) % 21u) - 10;
            int rank = 1;
            for (int s = 1; s < Schools; s++) if (res.Scores[s] > ownScore) rank++;
            res.Rank = rank;
            for (int s = 0; s < Schools; s++) r.score[cat * 10 + s] = res.Scores[s];
            r.played[cat] = true;
            r.own[cat] = Clamp(r.own[cat] + (perf >= 0 ? (perf - 50) / 12 : 0), -15, 15);
            return res;
        }

        public static (int hap, int rec) RankReward(int rank) =>
            rank == 1 ? (8, 4) : rank <= 3 ? (5, 2) : rank <= 5 ? (2, 1) : (0, 0);

        /// <summary>ตารางอันดับ: cat 0-2 = รายด้าน · 3 = รวมทุกด้านที่แข่งแล้ว (เรียงมากไปน้อย)</summary>
        public static List<(int school, int score)> Standings(GameState state, int cat)
        {
            var r = Ensure(state);
            var list = new List<(int, int)>();
            for (int s = 0; s < Schools; s++)
            {
                int sc = 0;
                for (int c = 0; c < 3; c++)
                    if ((cat == 3 || cat == c) && r.played[c]) sc += r.score[c * 10 + s];
                list.Add((s, sc));
            }
            return list.OrderByDescending(x => x.Item2).ThenBy(x => x.Item1).ToList();
        }

        public static bool AnyPlayed(GameState state, int cat)
        {
            var r = Ensure(state);
            return cat == 3 ? r.played.Any(p => p) : r.played[cat];
        }

        public static int OwnRank(GameState state, int cat) =>
            Standings(state, cat).FindIndex(x => x.school == 0) + 1;

        /// <summary>ปิดปี: ด้านที่ยังไม่ได้แข่ง ให้โรงเรียนแข่งกันเองแล้วสรุปอันดับรวม เก็บประวัติและให้รางวัลความภูมิใจ (ครั้งเดียวต่อปี)</summary>
        public static RivalYear CloseYear(GameState state)
        {
            var r = Ensure(state);
            if (r.closedYear == r.year) return r.history.LastOrDefault(h => h.year == r.year);
            for (int c = 0; c < 3; c++) if (!r.played[c]) Play(state, c, -1);
            var y = new RivalYear { year = r.year };
            for (int c = 0; c < 4; c++)
            {
                var st = Standings(state, c);
                y.rank[c] = st.FindIndex(x => x.school == 0) + 1;
                y.winner[c] = st[0].school;
            }
            var overall = Standings(state, 3);
            for (int i = 0; i < overall.Count; i++) y.schoolRank[overall[i].school] = i + 1;
            r.history.Add(y);
            r.closedYear = r.year;
            if (y.rank[3] <= 3)
            {
                TurnEngine.AddHappiness(state.player, y.rank[3] == 1 ? 8 : 5);
                state.player.recognition = Clamp(state.player.recognition + (y.rank[3] == 1 ? 3 : 2), 0, 100);
            }
            TurnEngine.AddFeed(state, "Trophy", "game.rival.feed.year", "n:" + y.rank[3]);
            return y;
        }
    }
}
