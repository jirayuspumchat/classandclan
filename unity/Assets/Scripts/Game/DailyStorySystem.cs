using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>เรื่องที่เคยเกิดกับใครครั้งล่าสุดเมื่อไร ใช้ให้เรื่องที่ยังไม่เคยเจอมาก่อน และไม่ให้คนเดิมเจอเรื่องใหญ่ซ้ำ</summary>
    [Serializable]
    public class StoryMark
    {
        public string id = "";
        public int who = -1, turn;
    }

    /// <summary>สิ่งที่จะตามมาทีหลัง: ตอนต่อของเรื่องหลายเทิร์น (choice = -1) หรือผลระยะยาวของทางที่เลือก</summary>
    [Serializable]
    public class StoryFollowUp
    {
        public string id = "";
        public int choice = -1, student = -1, teacher = -1, turn;
    }

    /// <summary>
    /// เรื่องประจำวันจากไฟล์ข้อมูล (docs/daily-stories.md): เงื่อนไขการเกิด น้ำหนัก ผลของทางเลือก ตอนต่อ และผลระยะยาว
    /// การ์ดใช้คิวเดียวกับเหตุการณ์สังคมอื่น (SocialSystem.TryQueueEvent) จึงอยู่ใต้กติกากันซ้ำชุดเดียวกัน
    /// </summary>
    public static class DailyStorySystem
    {
        // ---------- เงื่อนไข ----------

        /// <summary>ข้อที่ดูตัวละครในเรื่อง ข้ออื่นดูวันและตัวผู้เล่น</summary>
        static readonly HashSet<string> PersonConditions = new HashSet<string>
            { "mate", "grade", "close", "closemax", "trait", "prob", "wealthmax", "nstudymax" };
        static readonly HashSet<string> TodayConditions = new HashSet<string>
            { "class", "day", "week", "seen", "visits", "fatigue", "moneymax", "skill" };

        static string Head(string token) { int i = token.IndexOf('.'); return i < 0 ? token : token.Substring(0, i); }
        static string Tail(string token) { int i = token.IndexOf('.'); return i < 0 ? "" : token.Substring(i + 1); }
        static int Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

        public static bool KnownCondition(string token) => PersonConditions.Contains(Head(token)) || TodayConditions.Contains(Head(token));

        static bool Today(GameState s, string token)
        {
            string a = Tail(token);
            var p = s.player;
            switch (Head(token))
            {
                case "class": return !TurnEngine.SeniorBreak(s) && StudyPlan.ClassesTodayCount(s.clock.day) > 0;
                case "day": return Array.IndexOf(new[] { "mon", "wed", "fri" }, a) == s.clock.day;
                case "week":
                {
                    int w = StudyPlan.WeekInTerm(s), i = a.IndexOf('-');
                    return w >= Int(a.Substring(0, i)) && w <= Int(a.Substring(i + 1));
                }
                case "seen": // เพิ่งไปที่นั่นในเทิร์นที่แล้ว
                {
                    var v = s.places?.visits?.Find(x => x != null && x.placeId == a);
                    return v != null && v.lastTurn >= s.clock.Turn - 1;
                }
                case "visits":
                {
                    int i = a.LastIndexOf('.');
                    var v = s.places?.visits?.Find(x => x != null && x.placeId == a.Substring(0, i));
                    return v != null && v.visits >= Int(a.Substring(i + 1));
                }
                case "fatigue": return p.fatigue >= Int(a);
                case "moneymax": return p.money <= Int(a);
                case "skill":
                {
                    int i = a.IndexOf('.');
                    return SkillOf(p, a.Substring(0, i)) >= Int(a.Substring(i + 1));
                }
                default: return false;
            }
        }

        static bool Person(GameState s, Student who, Relation rel, string token)
        {
            string a = Tail(token);
            switch (Head(token))
            {
                case "mate": return who.room == s.world.playerRoom;
                case "grade": return s.Me != null && who.grade == s.Me.grade;
                case "close": return rel != null && rel.known && rel.close >= Int(a);
                case "closemax": return (rel?.close ?? 0) <= Int(a);
                case "trait": return PeopleSystem.EffectiveTraitsOf(s, who).Any(t => Array.IndexOf(a.Split(','), t) >= 0);
                case "prob": return who.problem == a;
                case "wealthmax": return who.wealth <= Int(a);
                case "nstudymax": return who.study <= Int(a);
                default: return false;
            }
        }

        public static bool FitsToday(GameState s, StoryDef d) =>
            d.Conditions.Where(g => !g.Any(t => PersonConditions.Contains(Head(t)))).All(g => g.Any(t => Today(s, t)));

        public static bool FitsPerson(GameState s, StoryDef d, Student who)
        {
            var rel = PeopleSystem.FindStudentRelation(s, who.id);
            if (HostilitySystem.IsHostileRefusing(rel)) return false;
            // เรื่องที่เปลี่ยนชีวิตหรือยาวหลายเทิร์นเกิดกับคนเดิมได้ครั้งเดียว
            if (d.Heavy && (s.social.storyLog.Any(m => m.id == d.Id && m.who == who.id)
                || s.social.storyFollowUps.Any(f => f.student == who.id))) return false;
            return d.Conditions.Where(g => g.Any(t => PersonConditions.Contains(Head(t)))).All(g => g.Any(t => Person(s, who, rel, t)));
        }

        /// <summary>ครูในเรื่อง (null = วันนี้ไม่มีครูที่เข้ากับเรื่อง)</summary>
        static Teacher PickTeacher(GameState s, StoryDef d, Random rng)
        {
            var w = s.world;
            if (d.Cast == "homeroom")
            {
                int id = w.playerRoom >= 0 && w.playerRoom < w.rooms.Count ? w.rooms[w.playerRoom].homeroomTeacher : -1;
                return id >= 0 && id < w.teachers.Count ? w.teachers[id] : null;
            }
            var list = new List<Teacher>();
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                if (d.Cast == "today" && !StudyPlan.HasClassOnDay(i, s.clock.day)) continue;
                var t = StudyPlan.TeacherOf(s, GameCatalog.Subjects[i]);
                if (t == null || list.Contains(t) || (d.Cast == "strict" && !StudyPlan.IsStrict(t))) continue;
                list.Add(t);
            }
            return list.Count > 0 ? list[rng.Next(list.Count)] : null;
        }

        // ---------- สมดุลการเกิด ----------

        /// <summary>เรื่องที่ไม่เคยเจอมาก่อนเสมอ เรื่องที่เจอแล้วค่อย ๆ กลับมามีโอกาสตามเวลาที่ผ่านไป</summary>
        public static int FreshWeight(GameState s, string id, int weight)
        {
            int last = LastTurn(s, id);
            if (last < 0) return weight * GameCatalog.StoryUnseenBoost;
            int since = s.clock.Turn - last;
            return Math.Max(1, weight * Math.Min(since, GameCatalog.TermWeeks * 3) / (GameCatalog.TermWeeks * 3));
        }

        static int LastTurn(GameState s, string id)
        {
            int last = -1;
            foreach (var m in s.social.storyLog) if (m.id == id && m.turn > last) last = m.turn;
            return last;
        }

        static int LastTurn(GameState s, Func<StoryDef, bool> match)
        {
            int last = -999;
            foreach (var m in s.social.storyLog)
                if (m.turn > last && DailyStoryCatalog.Find(m.id) is StoryDef d && match(d)) last = m.turn;
            return last;
        }

        /// <summary>เรื่องหนักเว้นระยะกัน และไม่เริ่มในเทิร์นที่มีตอนต่อของเรื่องอื่นอยู่แล้ว</summary>
        static bool HeavyRested(GameState s) =>
            s.clock.Turn - LastTurn(s, d => d.Heavy || d.Kind == "part") >= GameCatalog.StoryHeavyGapTurns;

        /// <summary>เรื่องทั่วไปและเรื่องหนักที่เกิดได้ในเทิร์นนี้ รวมอยู่ในการสุ่มเรื่องประจำวันเดียวกับเรื่องเดิม</summary>
        internal static IEnumerable<(StoryDef def, List<Student> people, int weight)> Options(GameState s, List<Student> free, int turn)
        {
            bool heavyOk = HeavyRested(s);
            foreach (var d in DailyStoryCatalog.All)
            {
                if (d.Kind == "rare" || d.Kind == "part" || (d.Heavy && !heavyOk)) continue;
                var people = PeopleFor(s, d, free, turn);
                if (people != null) yield return (d, people, FreshWeight(s, d.Id, d.Weight));
            }
        }

        /// <summary>คนที่เป็นตัวละครได้ (ว่าง = เรื่องของครู · null = วันนี้เกิดไม่ได้)</summary>
        static List<Student> PeopleFor(GameState s, StoryDef d, List<Student> free, int turn)
        {
            if (SocialSystem.IsEventOnCooldown(s, d.Id, turn) || !FitsToday(s, d)) return null;
            if (d.HasTeacher) return new List<Student>();
            var people = free.Where(x => !SocialSystem.IsEventOnCooldown(s, SocialSystem.PersonKey(d.Id, x.id), turn) && FitsPerson(s, d, x)).ToList();
            return people.Count > 0 ? people : null;
        }

        internal static bool TryQueue(GameState s, StoryDef d, List<Student> people, Random rng)
        {
            if (d.HasStudent) return SocialSystem.TryQueueEvent(s, d.Id, people[rng.Next(people.Count)].id, -1);
            var t = PickTeacher(s, d, rng);
            return t != null && SocialSystem.TryQueueEvent(s, d.Id, -1, -1, teacherId: t.id);
        }

        /// <summary>เรื่องบังเอิญ: สุ่มแยกจากเรื่องประจำวัน โอกาสต่ำ และเว้นจากเรื่องบังเอิญครั้งก่อน</summary>
        internal static void RollRare(GameState s, List<Student> free, int turn, Random rng)
        {
            if (turn < GameCatalog.StoryRareFromTurn || turn - LastTurn(s, d => d.Kind == "rare") < GameCatalog.StoryRareGapTurns) return;
            if (rng.Next(100) >= GameCatalog.StoryRareChancePct) return;
            var list = DailyStoryCatalog.All.Where(d => d.Kind == "rare")
                .Select(d => (d, people: PeopleFor(s, d, free, turn), w: FreshWeight(s, d.Id, d.Weight))).Where(x => x.people != null).ToList();
            if (list.Count == 0) return;
            int roll = rng.Next(list.Sum(x => x.w));
            foreach (var x in list)
            {
                if (roll < x.w) { TryQueue(s, x.d, x.people, rng); return; }
                roll -= x.w;
            }
        }

        public static void Log(GameState s, string id, int who)
        {
            var log = s.social.storyLog;
            log.RemoveAll(m => m.id == id && m.who == who);
            log.Add(new StoryMark { id = id, who = who, turn = s.clock.Turn });
        }

        // ---------- ตอนต่อและผลระยะยาว ----------

        /// <summary>เรียกทุกเทิร์น: ผลระยะยาวที่ถึงเวลา เล่าในเรื่องราวของวัน ไม่เด้งการ์ด</summary>
        public static void ApplyAftermath(GameState s)
        {
            foreach (var f in s.social.storyFollowUps.Where(x => x.choice >= 0 && s.clock.Turn >= x.turn).ToList())
            {
                s.social.storyFollowUps.Remove(f);
                var d = DailyStoryCatalog.Find(f.id);
                var who = StudentOf(s, f.student);
                if (d == null || f.choice >= d.Choices.Count || (d.HasStudent && who == null)) continue;
                Apply(s, d, d.Choices[f.choice].After, who, TeacherOf(s, f.teacher), null);
                TurnEngine.AddFeed(s, "Heart", d.Key("a" + f.choice), who != null ? "s:" + who.id : "t:" + f.teacher);
            }
        }

        /// <summary>ตอนต่อที่ถึงกำหนด คนในเรื่องมีการ์ดอื่นอยู่แล้วรอเทิร์นถัดไป คนในเรื่องไม่อยู่แล้วเรื่องจบไปเอง</summary>
        public static void QueueParts(GameState s)
        {
            foreach (var f in s.social.storyFollowUps.Where(x => x.choice < 0 && s.clock.Turn >= x.turn).ToList())
            {
                var d = DailyStoryCatalog.Find(f.id);
                if (d == null || (d.HasStudent && StudentOf(s, f.student) == null)) { s.social.storyFollowUps.Remove(f); continue; }
                if (SocialSystem.TryQueueEvent(s, d.Id, f.student, -1, teacherId: f.teacher)) s.social.storyFollowUps.Remove(f);
            }
        }

        static Student StudentOf(GameState s, int id)
        {
            if (id < 0 || id >= s.world.students.Count || id == s.player.studentId) return null;
            var x = s.world.students[id];
            return SocialSystem.IsGraduatedOrInactive(x) ? null : x;
        }

        public static Teacher TeacherOf(GameState s, int id) => id >= 0 && id < s.world.teachers.Count ? s.world.teachers[id] : null;

        // ---------- ตอบ ----------

        static int SkillOf(PlayerState p, string skill)
        {
            int i = Array.IndexOf(GameCatalog.Skills, skill);
            return p.skills != null && i >= 0 && i < p.skills.Length ? p.skills[i] : 0;
        }

        /// <summary>เหตุผลที่เลือกข้อนี้ไม่ได้ (null = เลือกได้)</summary>
        public static string Blocker(GameState s, StoryChoiceDef c) =>
            s.player.energy < c.Energy ? Loc.Get("game.room.why.energy")
            : s.player.money < c.Money ? Loc.Format("game.soc.act.no_money", GameText.Number(c.Money)) : null;

        /// <summary>โอกาสผ่าน: 35 บวกครึ่งหนึ่งของทักษะ สูตรเดียวกับเหตุการณ์ตอนทำเวร</summary>
        public static int PassChance(GameState s, StoryChoiceDef c) => !c.HasCheck ? 100
            : c.Chance > 0 ? c.Chance : Math.Max(15, Math.Min(92, 35 + SkillOf(s.player, c.Skill) / 2));

        internal static SocialSystem.SocialEventOutcome Resolve(GameState s, PendingSocialEvent ev, StoryDef d, string choiceId)
        {
            int index = Int(choiceId);
            if (index < 0 || index >= d.Choices.Count) return default;
            var c = d.Choices[index];
            var who = d.HasStudent ? StudentOf(s, ev.primaryStudentId) : null;
            var teacher = TeacherOf(s, ev.teacherId);
            if ((d.HasStudent ? who == null : teacher == null) || Blocker(s, c) != null) return default;
            ev.active = false;

            s.player.energy -= c.Energy;
            bool pass = !c.HasCheck || Dice(s, d.Id, index).Next(100) < PassChance(s, c);
            var fx = new List<(int who, string dim, int delta)>();
            if (c.Energy > 0) fx.Add((-1, "energy", -c.Energy));
            if (c.Money > 0) { s.player.money -= c.Money; fx.Add((-1, "money", -c.Money)); }
            Apply(s, d, pass ? c.Pass : c.Fail, who, teacher, fx);
            if (pass && c.AfterTurns > 0)
                s.social.storyFollowUps.Add(new StoryFollowUp
                    { id = d.Id, choice = index, student = who?.id ?? -1, teacher = teacher?.id ?? -1, turn = s.clock.Turn + c.AfterTurns });

            // น้ำหนักของผลบอกว่าคนในเรื่องพอใจหรือไม่ เรื่องของครูและเพื่อนนับความสัมพันธ์ก่อน
            int bond = fx.Where(e => e.dim == "close" || e.dim == "trust" || e.dim == "respect" || (e.who >= 0 && e.dim == "happiness")).Sum(e => e.delta);
            int tone = bond > 0 ? 1 : bond < 0 ? -1 : 0;
            string arg = who != null ? "s:" + who.id : "t:" + ev.teacherId;
            if (who != null && !Secret(d))
                SocialSystem.RecordMemory(s, PeopleSystem.FindOrCreateStudentRelation(s, who), "event", d.Id, choiceId, 50, 50, -1, 50,
                    tone * (d.Heavy || d.Kind == "part" ? 28 : 14), d.Heavy || d.Kind == "part", d.Key("mem"), arg);
            TurnEngine.AddFeed(s, tone < 0 ? "FaceWarn" : who != null ? "Users" : "Book", d.Key("feed"), arg);

            string key = d.Key((pass ? "r" : "f") + index);
            return new SocialSystem.SocialEventOutcome(Loc.Format(key, who != null ? GameText.Nick(who) : GameText.TeacherName(teacher)),
                "", tone, "", new List<(string, string, bool)>(), fx.Where(e => e.delta != 0).ToList(), key);
        }

        /// <summary>ยังไม่เปิดตัวเจ้าของเรื่อง ผลกับคนนั้นเกิดจริงแต่ไม่โชว์ ยกเว้นเรื่องที่รู้ชื่อเจ้าของแล้ว (กระเป๋าเงินมีบัตรนักเรียน)</summary>
        static bool Secret(StoryDef d) => d.Cast == "hidden" && d.Kind != "rare";

        static void Apply(GameState s, StoryDef d, List<StoryEffect> effects, Student who, Teacher teacher, List<(int who, string dim, int delta)> fx)
        {
            var p = s.player;
            var rel = who != null ? PeopleSystem.FindOrCreateStudentRelation(s, who)
                : teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(s, teacher) : null;
            int cast = who?.id ?? -2;
            if (who != null)
            {
                SocialSystem.EnsureNpcMind(s, who, rel);
                if (d.Cast != "hidden") rel.known = true;
            }
            bool secret = Secret(d);
            void Fx(int target, string dim, int delta)
            {
                if (fx == null || delta == 0 || (secret && target == cast)) return;
                fx.Add((target, dim, delta));
            }
            foreach (var f in effects)
            {
                int v = f.Value;
                switch (f.Key)
                {
                    case "hap": Fx(-1, "happiness", TurnEngine.AddHappiness(p, v)); break;
                    case "study": StudyPlan.AddStudy(s, v); Fx(-1, "study", v); break;
                    case "fat": Fx(-1, "fatigue", Move(ref p.fatigue, v)); break;
                    case "money": { int b = p.money; p.money = Math.Max(0, b + v); Fx(-1, "money", p.money - b); break; }
                    case "con": Fx(-1, "conduct", Move(ref p.conduct, v)); break;
                    case "health": Fx(-1, "health", Move(ref p.health, v)); break;
                    case "pop": SocialSystem.AddGroupPopularity(s, v); Fx(-1, "popularity", v); break;
                    case "teach": SocialSystem.AddGroupPopularity(s, v, GameCatalog.TeacherGroup); break;
                    case "susp": HostilitySystem.AddSuspicion(s, v, ""); break;
                    case "close":
                    {
                        if (rel == null) break;
                        int b = rel.close;
                        if (who != null) SocialSystem.AddClose(rel, v); else Move(ref rel.close, v);
                        Fx(cast, "close", rel.close - b);
                        break;
                    }
                    case "trust": if (rel != null) Fx(cast, "trust", Move(ref rel.trust, v)); break;
                    case "resp": if (rel != null) Fx(cast, "respect", Move(ref rel.respect, v)); break;
                    case "mood": if (who != null) { int b = who.mood; NpcLifeSystem.AddMood(who, v); Fx(cast, "happiness", who.mood - b); } break;
                    case "stress": if (who != null) Fx(cast, "stress", Move(ref who.stress, v)); break;
                    case "nstudy": if (who != null) { int b = who.study; who.study = Math.Max(15, Math.Min(98, b + v)); Fx(cast, "study", who.study - b); } break;
                    case "dil": if (who != null) Move(ref who.diligence, v); break;
                    case "heal": NpcLifeSystem.ClearProblem(who); break;
                    default:
                        if (f.Key.StartsWith("skill.", StringComparison.Ordinal))
                        {
                            int i = Array.IndexOf(GameCatalog.Skills, f.Key.Substring(6));
                            if (i >= 0 && p.skills != null && i < p.skills.Length) Fx(-1, f.Key, Move(ref p.skills[i], v));
                        }
                        else if (f.Key.StartsWith("next.", StringComparison.Ordinal))
                            s.social.storyFollowUps.Add(new StoryFollowUp { id = f.Key.Substring(5), student = who?.id ?? -1, teacher = teacher?.id ?? -1, turn = s.clock.Turn + v });
                        break;
                }
            }
            if (who != null) SocialSystem.SyncRelationExtremesAndStatuses(s, who, rel);
        }

        static int Move(ref int value, int delta)
        {
            int before = value;
            value = Math.Max(0, Math.Min(100, before + delta));
            return value - before;
        }

        /// <summary>ลูกเต๋าของทางเลือก: เปิดเซฟเดิมแล้วเลือกข้อเดิมได้ผลเดิม</summary>
        static Random Dice(GameState s, string id, int choice)
        {
            unchecked
            {
                uint h = (uint)s.seed * 2654435761u ^ (uint)s.clock.Turn * 2246822519u;
                foreach (char ch in id) h = (h ^ ch) * 16777619u;
                h = (h ^ h >> 15) * 668265263u + (uint)choice;
                h = (h ^ h >> 13) * 2246822519u;
                return new Random((int)(h ^ h >> 16));
            }
        }
    }
}
