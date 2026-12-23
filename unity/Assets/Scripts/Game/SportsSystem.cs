using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>บุกชนะเสี่ยง · เสี่ยงชนะคุมจังหวะ · คุมจังหวะชนะบุก</summary>
    public enum SportMove { Attack, Control, Risk }

    /// <summary>การแข่ง 3 ยกที่กำลังเล่นอยู่ ไม่ลงเซฟ พลังงานกับพักเที่ยงหักตอนเริ่มแล้ว</summary>
    public sealed class SportMatch
    {
        public Student Rival;
        public int Round, Won;
        public bool Known;
        public readonly List<bool> Results = new List<bool>();
        public bool Over => Round >= SportsSystem.Rounds;
    }

    /// <summary>
    /// สนามกีฬาและโรงยิม (docs/zone2-3-rooms.md ส่วนที่ 5.1): แข่ง 3 ยกโดยอ่านท่าทีคู่แข่ง ฝึกร่างกาย เชียร์ และซ้อมคณะสี
    /// </summary>
    public static class SportsSystem
    {
        const string Place = PlaceCatalog.PlaceSports;
        public const int Rounds = 3, MatchEnergy = 8, TrainEnergy = 6, CheerEnergy = 3, HouseEnergy = 6;
        public const int ReadBonus = 20, GearBonus = 5, MinChance = 15, MaxChance = 85, HintKnown = 90, HintUnknown = 72;
        public const int HouseMax = 3, HouseStep = 4, HouseCap = 12, HouseFrom = 8, HouseTo = 14;
        public static readonly string[] Trainings = { "run", "strength", "skill" };

        public static SportsState Get(GameState s)
        {
            if (s?.places == null) return null;
            var st = s.places.sports ??= new SportsState();
            st.beaten ??= new List<int>();
            return st;
        }

        static int Term(GameState s) => (s.clock.week - 1) / GameCatalog.TermWeeks + 1;
        static int Year(GameState s) => (s.clock.week - 1) / (2 * GameCatalog.TermWeeks) + 1;
        static int WeekInTerm(GameState s) => (s.clock.week - 1) % GameCatalog.TermWeeks + 1;
        static bool FirstTerm(GameState s) => (s.clock.week - 1) / GameCatalog.TermWeeks % 2 == 0;
        /// <summary>นโยบายกีฬาของพรรครัฐบาล: ฝึกและแข่งใช้แรงน้อยลง 1</summary>
        static int PolicyCut(GameState s) => StudentCouncilSystem.PolicyActive(s, "sports") ? 1 : 0;

        /// <summary>นับการออกกำลังวันละครั้ง ใช้กับการเติบโตของร่างกาย</summary>
        static void CountExercise(GameState s)
        {
            var st = Get(s);
            if (st.countedTurn == s.clock.Turn + 1 || s.Me?.growth == null) return;
            st.countedTurn = s.clock.Turn + 1;
            s.Me.growth.sports++;
        }

        static void CoolDown(GameState s) { if (RoomActs.Good(s, RoomSubZone.SpoLocker)) RoomActs.Tire(s, -2); }

        static void Hurt(GameState s, RoomSubZone zone, RoomOutcome o, int salt)
        {
            if (!RoomActs.Bad(s, zone) || !AilmentSystem.Risk(s, AilmentSystem.Sprain, Place, salt: salt)) return;
            SchoolIssueSystem.OnHurt(s, Place);
            o.Note = Loc.Get("game.spo.note.sprained");
            o.Tone = -1;
        }

        static string Fit(GameState s) => AilmentSystem.Has(s, AilmentSystem.Sprain) ? RoomActs.WhySprain : null;

        // ---------- แข่ง 3 ยก ----------

        public static int MatchCost(GameState s) => MatchEnergy - PolicyCut(s);
        public static string MatchBlocker(GameState s) => Fit(s) ?? RoomActs.Blocker(s, MatchCost(s), slot: DaySlot.Lunch);

        /// <summary>คู่แข่งที่อยู่ในสนามวันนี้ คนรู้จักมาก่อน</summary>
        public static List<Student> Rivals(GameState s)
            => PlaceNpcPresence.Everyone(s, Place).Where(z => PeopleSystem.FindStudentRelation(s, z.id) is not { } r || !HostilitySystem.IsHostileRefusing(r))
                .OrderByDescending(z => PlaceNpcPresence.RankHere(s, z)).ThenBy(z => z.id).Take(5).ToList();

        public static bool KnowsHim(GameState s, Student z)
            => PeopleSystem.FindStudentRelation(s, z.id) is { } r && (r.unlockedMask & PeopleSystem.BitTraits) != 0;

        /// <summary>ฝีมือกีฬาของ NPC จากกลุ่ม นิสัย และชมรม</summary>
        public static int SkillOfNpc(GameState s, Student z)
        {
            int v = 22 + RoomActs.Hash("sport" + z.id) % 16 + z.grade * 2;
            if (CliqueSystem.GroupNameOf(z) == "jock") v += 18;
            if (z.traits != null)
            {
                if (z.traits.Contains("sporty")) v += 14;
                if (z.traits.Contains("health_nut") || z.traits.Contains("hyper")) v += 5;
                if (z.traits.Contains("lazy") || z.traits.Contains("sleepyhead")) v -= 8;
            }
            if (ClubCatalog.Find(z.club)?.ActivityKind == "sports") v += 10;
            return RoomActs.Clamp(v, 5, 90);
        }

        /// <summary>เก่งกว่า สูสี หรืออ่อนกว่าผู้เล่น เป็นคำ</summary>
        public static string LevelKey(GameState s, Student z)
        {
            int d = SkillOfNpc(s, z) - RoomActs.SkillOf(s, "sports");
            return "game.spo.level." + (d >= 15 ? "above" : d <= -15 ? "below" : "even");
        }

        public static SportMatch Begin(GameState s, Student rival)
        {
            if (rival == null || MatchBlocker(s) != null) return null;
            RoomActs.Pay(s, MatchCost(s), 0, DaySlot.Lunch, "spo_match");
            return new SportMatch { Rival = rival, Known = KnowsHim(s, rival) };
        }

        /// <summary>แผนของเขาในยกนี้ มาจากนิสัยจริง</summary>
        public static SportMove PlanOf(GameState s, Student z, int round)
        {
            int attack = 10, control = 10, risk = 10;
            foreach (string t in z.traits ?? Array.Empty<string>())
                switch (t)
                {
                    case "hot_headed": case "brave": case "competitive": case "confident": attack += 9; break;
                    case "calm": case "patient": case "planner": case "observant": case "steady": control += 9; break;
                    case "impulsive": case "funny": case "hyper": case "sly": case "show_off": risk += 9; break;
                }
            int roll = RoomActs.Rng(s, "plan" + round, z.id).Next(attack + control + risk);
            return roll < attack ? SportMove.Attack : roll < attack + control ? SportMove.Control : SportMove.Risk;
        }

        /// <summary>ท่าทีที่ผู้เล่นเห็นก่อนเลือก รู้จักนิสัยเขาแล้วแม่นขึ้น</summary>
        public static SportMove HintOf(GameState s, SportMatch m)
        {
            var plan = PlanOf(s, m.Rival, m.Round);
            var rng = RoomActs.Rng(s, "hint" + m.Round, m.Rival.id);
            return rng.Next(100) < (m.Known ? HintKnown : HintUnknown) ? plan : (SportMove)(((int)plan + 1 + rng.Next(2)) % 3);
        }

        public static string HintKey(GameState s, SportMatch m)
            => "game.spo.hint." + HintOf(s, m) + "." + (m.Known ? "clear" : "vague");

        /// <summary>1 = a ชนะทาง b · -1 = แพ้ทาง · 0 = เสมอกัน</summary>
        public static int Edge(SportMove a, SportMove b)
            => a == b ? 0 : (a, b) is (SportMove.Attack, SportMove.Risk) or (SportMove.Risk, SportMove.Control) or (SportMove.Control, SportMove.Attack) ? 1 : -1;

        public static int RoundChance(GameState s, Student rival, int edge)
            => Math.Max(MinChance, Math.Min(MaxChance, 50 + (RoomActs.SkillOf(s, "sports") - SkillOfNpc(s, rival)) / 2
                + GearBonus * RoomActs.Zone(s, RoomSubZone.SpoGear) + ReadBonus * edge));

        /// <summary>เล่น 1 ยก คืนว่าชนะไหม และอ่านทางถูกไหม</summary>
        public static (bool won, int edge) Play(GameState s, SportMatch m, SportMove move)
        {
            int edge = Edge(move, PlanOf(s, m.Rival, m.Round));
            bool won = RoomActs.Rng(s, "round" + m.Round, m.Rival.id * 4 + (int)move).Next(100) < RoundChance(s, m.Rival, edge);
            m.Results.Add(won);
            if (won) m.Won++;
            m.Round++;
            return (won, edge);
        }

        public static RoomOutcome Finish(GameState s, SportMatch m)
        {
            var o = new RoomOutcome { Ok = true };
            var st = Get(s);
            string nick = GameText.Nick(m.Rival);
            bool win = m.Won * 2 > Rounds;
            RoomActs.Tire(s, 4);
            CountExercise(s);
            CoolDown(s);
            if (win)
            {
                st.wins++;
                if (st.beatenTerm != Term(s)) { st.beatenTerm = Term(s); st.beaten.Clear(); }
                bool first = !st.beaten.Contains(m.Rival.id);
                if (first) st.beaten.Add(m.Rival.id);
                bool sore = m.Won == Rounds && m.Rival.traits != null && (m.Rival.traits.Contains("competitive") || m.Rival.traits.Contains("grudge") || m.Rival.traits.Contains("hot_headed"));
                var rel = RoomActs.Meet(s, m.Rival, sore ? 0 : 2, 0, first ? 5 : 0, o);
                if (first) RoomActs.Fame(s, 1);
                o.Text = Loc.Format(m.Won == Rounds ? "game.spo.res.swept" : "game.spo.res.won", nick);
                if (sore)
                {
                    rel.hate = RoomActs.Clamp(rel.hate + 5);
                    o.Note = Loc.Format("game.spo.note.sore", nick);
                }
            }
            else
            {
                st.losses++;
                RoomActs.Meet(s, m.Rival, m.Won > 0 ? 4 : 2, 0, 0, o);
                if (m.Won == 0) TurnEngine.AddHappiness(s.player, -1);
                o.Text = Loc.Format(m.Won > 0 ? "game.spo.res.lost_close" : "game.spo.res.lost", nick);
                o.Tone = m.Won > 0 ? 1 : 0;
            }
            Hurt(s, RoomSubZone.SpoGym, o, 5);
            RoomActs.Finish(s, Place, "spo_match");
            return o;
        }

        // ---------- ฝึกร่างกาย ----------

        public static int TrainCost(GameState s) => TrainEnergy - PolicyCut(s);

        public static string TrainBlocker(GameState s, string kind)
            => kind == "strength" && RoomActs.Bad(s, RoomSubZone.SpoFit) ? "game.spo.why.no_weights"
                : Fit(s) ?? RoomActs.Blocker(s, TrainCost(s), slot: DaySlot.After);

        static RoomSubZone ZoneOf(string kind) => kind == "run" ? RoomSubZone.SpoField : kind == "strength" ? RoomSubZone.SpoFit : RoomSubZone.SpoGym;
        /// <summary>ความเหนื่อยที่จะเพิ่มขึ้นจากการฝึกแบบนี้</summary>
        public static int TrainFatigue(GameState s, string kind)
            => (kind == "run" ? 3 : 4) - (RoomActs.Good(s, ZoneOf(kind)) ? 1 : 0) - (RoomActs.Good(s, RoomSubZone.SpoLocker) ? 2 : 0);
        /// <summary>พื้นโทรม ฝึกแบบนี้เสี่ยงข้อเท้าแพลง</summary>
        public static bool Risky(GameState s, string kind) => kind != "strength" && RoomActs.Bad(s, ZoneOf(kind));

        public static RoomOutcome Train(GameState s, string kind)
        {
            var o = new RoomOutcome();
            if (TrainBlocker(s, kind) != null) return o;
            int tired = TrainFatigue(s, kind);
            RoomActs.Pay(s, TrainCost(s), 0, DaySlot.After, "spo_train");
            RoomActs.Tire(s, tired);
            if (kind == "run") RoomActs.Heal(s, 2);
            else if (kind == "strength")
            {
                RoomActs.Heal(s, 1);
                if (!RoomActs.DidThisWeek(s, "spo_strength")) { RoomActs.Count(s, "spo_strength"); RoomActs.Fame(s, 1); }
            }
            else RoomActs.Skill(s, "sports", 1, o);
            CountExercise(s);
            o.Ok = true;
            o.Text = Loc.Get("game.spo.res." + kind);
            if (Risky(s, kind)) Hurt(s, ZoneOf(kind), o, 9);
            RoomActs.Finish(s, Place, "spo_train");
            return o;
        }

        // ---------- เชียร์ข้างสนาม ----------

        public static string CheerBlocker(GameState s) => RoomActs.Blocker(s, CheerEnergy, slot: DaySlot.Lunch);
        public static List<Student> Players(GameState s) => Rivals(s).Where(z => PeopleSystem.FindStudentRelation(s, z.id)?.known ?? false).ToList();

        public static bool BeginCheer(GameState s)
        {
            if (CheerBlocker(s) != null) return false;
            RoomActs.Pay(s, CheerEnergy, 0, DaySlot.Lunch, "spo_cheer");
            if (RoomActs.Bad(s, RoomSubZone.SpoStands)) RoomActs.Tire(s, 2);
            return true;
        }

        /// <summary>ยื่นของจากกระเป๋าให้คนที่เพิ่งซ้อมเสร็จ (water หรือ towel) · null = เชียร์อย่างเดียว</summary>
        public static RoomOutcome Cheer(GameState s, Student z, string item)
        {
            var o = new RoomOutcome();
            if (z == null || (item != null && !CoopSystem.Take(s, item))) return o;
            int close = 2 + (RoomActs.Good(s, RoomSubZone.SpoStands) ? 1 : 0) + (item == "water" ? 3 : item == "towel" ? 2 : 0);
            RoomActs.Meet(s, z, close, item == "towel" ? 2 : 0, 0, o);
            z.mood = RoomActs.Clamp(z.mood + 4);
            if (item != null && (RomanceSystem.Link(s, z.id)?.npcFeel ?? 0) > 0) PlaceSystem.ApplyEventRomanceSpark(s, z);
            o.Ok = true;
            o.Text = Loc.Format("game.spo.res.cheer" + (item == null ? "" : "_" + item), GameText.Nick(z));
            RoomActs.Finish(s, Place, "spo_cheer");
            return o;
        }

        // ---------- ซ้อมคณะสี ----------

        public static bool HouseSeason(GameState s) => FirstTerm(s) && WeekInTerm(s) >= HouseFrom && WeekInTerm(s) <= HouseTo && !HouseOver(s);
        static bool HouseOver(GameState s) => WeekInTerm(s) == HouseTo && s.clock.day > 1;
        public static int HousePrep(GameState s) => Get(s) is { } st && st.housePrepYear == Year(s) ? st.housePrep : 0;
        /// <summary>กำลังที่ได้ในวันกีฬาสีจากการซ้อม ใช้แทนโบนัสซ้อมเชียร์เดิม ไม่บวกซ้ำ</summary>
        public static int HouseBonus(GameState s) => Math.Min(HouseCap, HousePrep(s) * HouseStep);

        public static string HouseBlocker(GameState s)
            => !HouseSeason(s) ? "game.spo.why.no_season" : HousePrep(s) >= HouseMax ? "game.spo.why.ready"
                : Fit(s) ?? RoomActs.Blocker(s, HouseEnergy, slot: DaySlot.After);

        public static RoomOutcome PrepareHouse(GameState s)
        {
            var o = new RoomOutcome();
            if (HouseBlocker(s) != null) return o;
            var st = Get(s);
            if (st.housePrepYear != Year(s)) { st.housePrepYear = Year(s); st.housePrep = 0; }
            RoomActs.Pay(s, HouseEnergy, 0, DaySlot.After, "spo_house");
            st.housePrep++;
            RoomActs.Tire(s, 4);
            CountExercise(s);
            CoolDown(s);
            int house = SchoolEventSystem.PlayerHouse(s);
            var mates = SocialSystem.ActiveClassmates(s).Where(z => z != null && z.id != s.player.studentId && SchoolEventSystem.HouseOf(s, z.id) == house)
                .OrderBy(z => RoomActs.Hash("house" + z.id + "x" + s.clock.Turn)).Take(2).ToList();
            foreach (var z in mates) RoomActs.Meet(s, z, 2, 0, 0, o);
            o.Ok = true;
            o.Text = Loc.Format("game.spo.res.house", st.housePrep, HouseMax);
            RoomActs.Finish(s, Place, "spo_house");
            return o;
        }
    }
}
