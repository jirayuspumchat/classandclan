using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>ข้อมูลที่เซฟของงานโรงเรียนประจำปี (คะแนนคณะสีของปีนี้ แชมป์สะสม และงานที่รอผู้เล่นอยู่)</summary>
    [Serializable]
    public class SchoolEventState
    {
        public string pendingId = "";
        public List<string> done = new List<string>();                  // "y{ปี}:{รหัสงาน}"
        public int scoreYear = -1;
        public int[] houseScore = new int[GameCatalog.Colors];          // คะแนนคณะสีของปีการศึกษานี้
        public int[] lastGain = new int[GameCatalog.Colors];            // คะแนนที่เพิ่มจากงานล่าสุด (ไว้โชว์ในหน้าสรุป)
        public int[] titles = new int[GameCatalog.Colors];              // จำนวนปีที่คณะสีนั้นชนะเลิศ
        public int lastWinner = -1;
        public bool sportsPrepared;                                     // ซ้อมกีฬาสีมาแล้ว (ช่วยตอนวันงาน)
        public RivalState rival = new RivalState();                     // แข่งกับโรงเรียนคู่แข่ง จัดอันดับ 1-10
    }

    /// <summary>
    /// งานโรงเรียนประจำปี: ค่ายลูกเสือ · ทัศนศึกษา · งานวันเด็ก · คอนเสิร์ต เป็นกิจกรรมทั่วไป (ไม่แบ่งสี)
    /// เฉพาะซ้อมเชียร์/วันกีฬาสีที่แข่งกันเป็นคณะสี 5 สี (คำนวณจากเมล็ดโลกกับรหัสนักเรียน คงที่ 6 ปี) วันกีฬาสีประกาศคณะสีชนะเลิศ
    /// </summary>
    public static class SchoolEventSystem
    {
        public sealed class Option
        {
            public string Id;
            public int Cost;           // พลังงานที่ใช้
            public string Skill;       // ทักษะที่ช่วยโอกาสสำเร็จ ("" = ไม่ใช้)
            public int Base;           // โอกาสสำเร็จพื้นฐาน (%)
            public int Hap, Rec, Pts;  // ผลตอนสำเร็จ: ความสุข ชื่อเสียง คะแนนสี (ก่อนคูณน้ำหนักงาน)
            public bool Rest;
        }

        public sealed class Stage
        {
            public string Id, Emoji;
            public int TermInYear, Week, Day;
            public int Weight;         // น้ำหนักคะแนนของงาน
            public bool House;         // งานแข่งคณะสี (เฉพาะซ้อม/วันกีฬาสี) · งานอื่นเป็นกิจกรรมทั่วไปไม่แบ่งสี
            public bool Finale;        // งานที่ประกาศแชมป์คณะสีของปี
            public bool Rival;         // แข่งข้ามโรงเรียน (Cat 0 กีฬา 1 วิชาการ 2 ดนตรี)
            public int Cat;
            public bool Ranking;       // ประกาศอันดับโรงเรียนประจำปี (ไม่มีมินิเกม)
            public Option[] Options;
        }

        static Option O(string id, int cost, string skill, int baseChance, int hap, int rec, int pts) =>
            new Option { Id = id, Cost = cost, Skill = skill, Base = baseChance, Hap = hap, Rec = rec, Pts = pts };

        static Option Rest() => new Option { Id = "rest", Cost = 0, Skill = "", Base = 0, Hap = 2, Rec = 0, Pts = 0, Rest = true };

        /// <summary>ตารางงานของทุกปีการศึกษา (หลบสัปดาห์สอบ 10 และ 20 กับวันเลือกตั้งสัปดาห์ 6)</summary>
        public static readonly Stage[] Stages =
        {
            new Stage { Id = "scout", Emoji = "⛺", TermInYear = 1, Week = 4, Day = 0, Weight = 1, Options = new[] {
                O("cook", 2, "leadership", 50, 6, 1, 6), O("sing", 2, "speech", 45, 6, 3, 6), O("tent", 1, "sports", 60, 5, 1, 5), Rest() } },
            new Stage { Id = "sports1", Emoji = "🎽", TermInYear = 1, Week = 12, Day = 0, Weight = 1, Options = new[] {
                O("athlete", 3, "sports", 50, 6, 2, 6), O("cheer", 2, "arts", 50, 6, 2, 6), O("fund", 2, "leadership", 45, 5, 1, 5), Rest() } },
            new Stage { Id = "sports2", Emoji = "🏅", TermInYear = 1, Week = 14, Day = 1, Weight = 3, House = true, Finale = true, Options = new[] {
                O("race", 3, "sports", 45, 8, 3, 6), O("parade", 3, "arts", 50, 8, 3, 6), O("stand", 2, "leadership", 55, 6, 2, 5), Rest() } },
            new Stage { Id = "trip", Emoji = "🚌", TermInYear = 2, Week = 5, Day = 1, Weight = 1, Options = new[] {
                O("guide", 2, "speech", 50, 6, 1, 5), O("photo", 1, "arts", 60, 5, 1, 5), O("lead", 2, "leadership", 50, 6, 2, 6), Rest() } },
            new Stage { Id = "children", Emoji = "🎈", TermInYear = 2, Week = 8, Day = 0, Weight = 1, Options = new[] {
                O("booth", 2, "arts", 55, 6, 1, 6), O("magic", 2, "cunning", 45, 7, 3, 6), O("care", 1, "leadership", 60, 5, 1, 5), Rest() } },
            new Stage { Id = "concert", Emoji = "🎤", TermInYear = 2, Week = 16, Day = 1, Weight = 1, Options = new[] {
                O("sing", 3, "speech", 45, 8, 3, 6), O("band", 3, "arts", 50, 8, 3, 6), O("crew", 2, "leadership", 55, 6, 2, 5), Rest() } },
            new Stage { Id = "meet_academic", Emoji = "📚", TermInYear = 1, Week = 17, Day = 1, Weight = 1, Rival = true, Cat = 1, Options = new[] {
                O("quiz", 3, "cunning", 50, 6, 2, 5), O("debate", 3, "speech", 45, 6, 3, 5), O("project", 2, "leadership", 55, 5, 2, 5), Rest() } },
            new Stage { Id = "meet_sports", Emoji = "🏟", TermInYear = 2, Week = 3, Day = 1, Weight = 1, Rival = true, Cat = 0, Options = new[] {
                O("relay", 3, "sports", 50, 6, 2, 5), O("kick", 3, "sports", 45, 6, 3, 5), O("team", 2, "leadership", 55, 5, 2, 5), Rest() } },
            new Stage { Id = "meet_music", Emoji = "🎺", TermInYear = 2, Week = 12, Day = 1, Weight = 1, Rival = true, Cat = 2, Options = new[] {
                O("solo", 3, "speech", 45, 6, 3, 5), O("band", 3, "arts", 50, 6, 3, 5), O("crew", 2, "leadership", 55, 5, 2, 5), Rest() } },
            new Stage { Id = "rank", Emoji = "🏆", TermInYear = 2, Week = 18, Day = 1, Weight = 1, Ranking = true, Options = new[] { Rest() } },
        };

        public sealed class Outcome
        {
            public Stage Stage;
            public Option Option;
            public bool Good;
            public RivalSchoolSystem.Result Rival;   // ผลจัดอันดับเมื่อเป็นงานแข่งข้ามโรงเรียน
            public int Perf = -1;      // คะแนนมินิเกม 0-100 (-1 = ไม่ได้เล่น)
            public int Hap, Rec, Pts;
            public int House;
            public int Winner = -1;
            public int[] Gain = new int[GameCatalog.Colors];
            public int[] Total = new int[GameCatalog.Colors];
        }

        // ---------- คณะสี ----------

        /// <summary>คณะสีของนักเรียน 0-4 (แดง ฟ้า เขียว เหลือง ม่วง) คงที่ตลอด 6 ปีเพราะคำนวณจากรหัสนักเรียน</summary>
        public static int HouseOf(GameState state, int studentId)
        {
            unchecked
            {
                uint h = (uint)(state?.seed ?? 0) * 0x9E3779B9u;
                h ^= (uint)(studentId + 31) * 0x85EBCA6Bu;
                h = (h ^ (h >> 15)) * 0xC2B2AE35u;
                h ^= h >> 13;
                return (int)(h % (uint)GameCatalog.Colors);
            }
        }

        public static int PlayerHouse(GameState state)
        {
            int id = state?.Me != null ? state.Me.id : (state?.player?.studentId ?? 0);
            return HouseOf(state, id);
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

        public static SchoolEventState Ensure(GameState state)
        {
            if (state.schoolEvents == null) state.schoolEvents = new SchoolEventState();
            var s = state.schoolEvents;
            if (s.done == null) s.done = new List<string>();
            if (s.houseScore == null || s.houseScore.Length != GameCatalog.Colors) s.houseScore = new int[GameCatalog.Colors];
            if (s.lastGain == null || s.lastGain.Length != GameCatalog.Colors) s.lastGain = new int[GameCatalog.Colors];
            if (s.titles == null || s.titles.Length != GameCatalog.Colors) s.titles = new int[GameCatalog.Colors];
            if (s.pendingId == null) s.pendingId = "";
            return s;
        }

        // ---------- ปฏิทิน ----------

        /// <summary>ปีการศึกษาที่ 0-5 ของสัปดาห์นี้ (1 ปี = 2 เทอม เทอมละ 20 สัปดาห์)</summary>
        public static int YearOf(int week) => ((week - 1) / GameCatalog.TermWeeks) / 2;

        static int TermInYearOf(int week) => (((week - 1) / GameCatalog.TermWeeks) % 2) + 1;
        static int WeekInTermOf(int week) => ((week - 1) % GameCatalog.TermWeeks) + 1;

        static string Key(int year, string stageId) => "y" + year + ":" + stageId;

        public static Stage Find(string id) => Stages.FirstOrDefault(s => s.Id == id);

        public static bool Active(GameState state) =>
            state?.player != null && !state.player.ended;

        /// <summary>งานที่รอผู้เล่นตอนนี้ (null = ไม่มี)</summary>
        public static Stage Pending(GameState state)
        {
            var s = state?.schoolEvents;
            if (s == null || string.IsNullOrEmpty(s.pendingId)) return null;
            var st = Find(s.pendingId);
            if (st == null) s.pendingId = "";
            return st;
        }

        /// <summary>เรียกหลังเดินวัน: ถึงวันของงานไหนก็ตั้งเป็นงานที่รอผู้เล่น</summary>
        public static void QueueIfDue(GameState state)
        {
            if (!Active(state) || state.clock == null) return;
            var s = Ensure(state);
            if (!string.IsNullOrEmpty(s.pendingId)) return;
            int week = state.clock.week, day = state.clock.day;
            int year = YearOf(week);
            int term = TermInYearOf(week), wk = WeekInTermOf(week);
            foreach (var st in Stages)
            {
                if (st.TermInYear != term || st.Week != wk || st.Day != day) continue;
                if (s.done.Contains(Key(year, st.Id))) continue;
                s.pendingId = st.Id;
                if (st.Ranking) RivalSchoolSystem.CloseYear(state);
                TurnEngine.AddFeed(state, "Flag", "game.sev.feed.today", "k:game.sev.title." + st.Id);
                return;
            }
        }

        /// <summary>งานถัดไปที่ยังไม่ผ่าน คืนจำนวนวันที่เหลือ (ใช้บนการ์ดวันนี้) · null = ไม่เหลือแล้ว</summary>
        public static Stage NextStage(GameState state, out int days)
        {
            days = 0;
            if (!Active(state) || state.clock == null) return null;
            var s = Ensure(state);
            int nowDate = state.clock.Date;
            Stage best = null;
            int bestDiff = int.MaxValue;
            int year0 = YearOf(state.clock.week);
            for (int year = year0; year <= year0 + 1 && year < GameCatalog.Grades; year++)
            {
                foreach (var st in Stages)
                {
                    if (s.done.Contains(Key(year, st.Id))) continue;
                    int week = year * 2 * GameCatalog.TermWeeks + (st.TermInYear - 1) * GameCatalog.TermWeeks + st.Week;
                    int diff = GameClock.DateOf(week, st.Day) - nowDate;
                    if (diff < 0 || diff >= bestDiff) continue;
                    best = st;
                    bestDiff = diff;
                }
            }
            days = best == null ? 0 : bestDiff;
            return best;
        }

        // ---------- ผลของตัวเลือก ----------

        public static bool CanAfford(GameState state, Option opt) =>
            opt != null && (opt.Rest || state.player.energy >= opt.Cost);

        static int SkillValue(GameState state, string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return 0;
            int idx = Array.IndexOf(GameCatalog.Skills, skillId);
            var sk = state.player.skills;
            return sk != null && idx >= 0 && idx < sk.Length ? sk[idx] : 10;
        }

        /// <summary>พลังของผู้เล่นในมินิเกม: ทักษะครึ่งหนึ่ง บวกโบนัสถ้าซ้อมเชียร์มาแล้วตอนวันกีฬาสี (ยิ่งสูงเกมยิ่งง่าย)</summary>
        public static int PowerFor(GameState state, Stage stage, Option opt)
        {
            int p = SkillValue(state, opt.Skill) / 2;
            if (stage.Id == "sports2") p += SportsDayBonus(state);
            p += AuditoriumSystem.EventPower(state, stage.Id);
            if (stage.Id == "meet_sports" && RivalSchoolSystem.SportsDayBonus(state)) p += 10;
            return p;
        }

        /// <summary>เตรียมตัวก่อนวันกีฬาสี: ซ้อมในงานซ้อมเชียร์หรือซ้อมที่สนามนับแทนกัน ป้ายเชียร์ช่วยเติม รวมไม่เกินโบนัสเดิม 12</summary>
        public static int SportsDayBonus(GameState state)
            => Math.Min(SportsSystem.HouseCap, Math.Max(Ensure(state).sportsPrepared ? SportsSystem.HouseCap : 0, SportsSystem.HouseBonus(state))
                + ClubZoneSystem.PosterQuality(state, ClubZoneSystem.House));

        static int Clamp(int n, int lo, int hi) => Math.Max(lo, Math.Min(hi, n));

        /// <summary>ผู้เล่นเลือกบทบาทในงาน: หักพลังงาน ทอยผล ให้คะแนนสี แล้วจบงานนี้ · null = เลือกไม่ได้</summary>
        public static Outcome Choose(GameState state, string optionId, int perf = -1)
        {
            var stage = Pending(state);
            if (stage == null) return null;
            var opt = stage.Options.FirstOrDefault(o => o.Id == optionId);
            if (opt == null || !CanAfford(state, opt)) return null;

            var s = Ensure(state);
            var p = state.player;
            int year = YearOf(state.clock.week);
            if (s.scoreYear != year)
            {
                s.scoreYear = year;
                Array.Clear(s.houseScore, 0, s.houseScore.Length);
            }

            if (!opt.Rest) p.energy = Math.Max(0, p.energy - opt.Cost);
            int house = PlayerHouse(state);
            int stageIdx = Array.IndexOf(Stages, stage);

            bool good = false;
            if (!opt.Rest)
            {
                if (perf >= 0) good = perf >= 45;
                else
                {
                    int chance = opt.Base + SkillValue(state, opt.Skill) / 2;
                    if (stage.Id == "sports2") chance += SportsDayBonus(state) * 10 / SportsSystem.HouseCap;
                    chance += AuditoriumSystem.EventPower(state, stage.Id);
                    chance = Clamp(chance, 15, 92);
                    good = (int)(Mix(state.seed, state.clock.Turn, stageIdx, Array.IndexOf(stage.Options, opt)) % 100u) < chance;
                }
            }

            int great = perf >= 85 ? 1 : 0;
            int pts = (opt.Rest || !stage.House) ? 0
                : perf >= 0 ? (good ? Math.Max(2, opt.Pts * (40 + perf) / 100 + great * 2) : 2) * stage.Weight
                : (good ? opt.Pts : 2) * stage.Weight;
            int hap = opt.Rest ? opt.Hap : (good ? opt.Hap + great * 2 : -2);
            int rec = good ? opt.Rec + great : 0;
            TurnEngine.AddHappiness(p, hap);
            p.recognition = Clamp(p.recognition + rec, 0, 100);
            if (stage.Id == "sports1") s.sportsPrepared = !opt.Rest;
            if (stage.Id == "sports2") ClubZoneSystem.TakePoster(state, ClubZoneSystem.House);
            AuditoriumSystem.AfterStageEvent(state, stage.Id, opt.Rest);

            // เพื่อนร่วมคณะสีในห้อง สนิทขึ้นนิดหน่อยจากการทำงานด้วยกัน
            if (!opt.Rest && !stage.Ranking)
            {
                int boost = good ? 4 : 2;
                foreach (var mate in SocialSystem.ActiveClassmates(state)
                    .Where(m => m != null && m.id != p.studentId && (!stage.House || HouseOf(state, m.id) == house)).Take(3))
                {
                    var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    if (rel == null) continue;
                    rel.known = true;
                    rel.close = Clamp(rel.close + boost, 0, 100);
                }
            }

            var outcome = new Outcome { Stage = stage, Option = opt, Good = good, Perf = opt.Rest ? -1 : perf, Hap = hap, Rec = rec, Pts = pts, House = house };
            for (int h = 0; stage.House && h < GameCatalog.Colors; h++)
            {
                int gain = 8 * stage.Weight + (int)(Mix(state.seed, year, stageIdx, h) % 13u);
                if (h == house) gain += pts;
                s.houseScore[h] += gain;
                s.lastGain[h] = gain;
                outcome.Gain[h] = gain;
                outcome.Total[h] = s.houseScore[h];
            }

            if (stage.Rival)
            {
                var rr = RivalSchoolSystem.Play(state, stage.Cat, opt.Rest ? -1 : perf >= 0 ? perf : (good ? 70 : 30));
                outcome.Rival = rr;
                if (!opt.Rest)
                {
                    var (rh, rrec) = RivalSchoolSystem.RankReward(rr.Rank);
                    if (rh > 0) TurnEngine.AddHappiness(p, rh);
                    p.recognition = Clamp(p.recognition + rrec, 0, 100);
                    outcome.Hap += rh;
                    outcome.Rec += rrec;
                }
            }

            s.pendingId = "";
            string key = Key(year, stage.Id);
            if (!s.done.Contains(key)) s.done.Add(key);

            string colorArg = "k:game.people.sport_color." + house;
            if (stage.Ranking) { }
            else if (stage.Rival) TurnEngine.AddFeed(state, "Trophy", "game.rival.feed.result", "k:game.sev.title." + stage.Id, "n:" + outcome.Rival.Rank);
            else if (opt.Rest) TurnEngine.AddFeed(state, "Flag", "game.sev.feed.rest", "k:game.sev.title." + stage.Id);
            else if (!stage.House) TurnEngine.AddFeed(state, "Flag", good ? "game.sev.feed.act_good" : "game.sev.feed.act_bad", "k:game.sev.title." + stage.Id);
            else TurnEngine.AddFeed(state, "Flag", good ? "game.sev.feed.good" : "game.sev.feed.bad",
                "k:game.sev.title." + stage.Id, "n:" + pts, colorArg);

            if (stage.Finale && stage.House)
            {
                int winner = 0;
                for (int h = 1; h < GameCatalog.Colors; h++) if (s.houseScore[h] > s.houseScore[winner]) winner = h;
                s.titles[winner]++;
                s.lastWinner = winner;
                outcome.Winner = winner;
                RivalSchoolSystem.OnSportsDay(state, winner == house);
                if (winner == house)
                {
                    TurnEngine.AddHappiness(p, 8);
                    p.recognition = Clamp(p.recognition + 2, 0, 100);
                    TurnEngine.AddFeed(state, "Trophy", "game.sev.feed.champion", "k:game.people.sport_color." + winner);
                }
                else
                {
                    TurnEngine.AddFeed(state, "Trophy", "game.sev.feed.champion_other", "k:game.people.sport_color." + winner);
                }
            }
            return outcome;
        }

        /// <summary>เดินเทิร์นโดยไม่ได้เปิดการ์ด: ถือว่าผู้เล่นไม่ได้ร่วมงาน (พักผ่อน) แต่คะแนนสียังนับตามปกติ</summary>
        public static void AutoResolvePending(GameState state)
        {
            if (Pending(state) == null) return;
            Choose(state, "rest");
        }
    }
}
