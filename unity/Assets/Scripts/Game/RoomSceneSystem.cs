using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>คนและเรื่องจริงที่ใส่ลงในฉากหนึ่งฉาก · ในข้อความ {0} = A · {1} = B · {2} = Detail</summary>
    public sealed class RoomSceneCast
    {
        public Student A, B;
        public Teacher Teacher;
        public string Detail = "";
        public List<Student> All = new List<Student>();
    }

    /// <summary>
    /// ตัวเล่าเรื่องของห้องโซน 2 กับ 3: เลือกฉากที่ตรงกับชีวิตจริงของคนในเกมวันนี้ แล้วคิดผลของทางเลือกจากตาราง
    /// ใช้ร่วมกันทั้งโต๊ะโรงอาหาร ข้างเตียงพยาบาล ลูกค้าสหกรณ์ และเหตุการณ์ของห้อง
    /// </summary>
    public static class RoomSceneSystem
    {
        /// <summary>ฉากที่เล่าไปแล้วล่าสุดกี่เรื่องที่ยังไม่วนกลับมา</summary>
        public const int RecentKeep = 8;

        // ---------- เลือกฉาก ----------

        /// <summary>คนที่เข้าเงื่อนไขของฉากนี้ · null = วันนี้ฉากนี้ไม่เข้ากับใคร</summary>
        public static RoomSceneCast Cast(GameState s, RoomSceneDef def, IEnumerable<Student> pool, int fixedA = -1, int fixedB = -1)
        {
            var people = pool?.Where(z => z != null).ToList() ?? new List<Student>();
            var cast = new RoomSceneCast { All = people };
            Func<Student, bool> want = null;
            bool pair = false;
            foreach (string part in def.Topic.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part == "solo") { if (people.Count > 0) return null; continue; }
                if (part == "pair") { pair = true; continue; }
                var fits = PersonPart(s, part);
                if (fits == null)
                {
                    if (!WorldPart(s, part, cast)) return null;
                    continue;
                }
                var before = want;
                want = before == null ? fits : z => before(z) && fits(z);
            }
            cast.A = fixedA >= 0 ? people.Find(z => z.id == fixedA) : want == null ? people.FirstOrDefault() : people.FirstOrDefault(want);
            if (cast.A == null && (want != null || pair || fixedA >= 0)) return null;
            cast.B = fixedB >= 0 ? people.Find(z => z.id == fixedB) : people.FirstOrDefault(z => cast.A != null && z.id != cast.A.id);
            if (pair && cast.B == null) return null;
            if (cast.A != null && cast.Detail.Length == 0) cast.Detail = PersonDetail(s, def, cast.A);
            return cast;
        }

        static Func<Student, bool> PersonPart(GameState s, string part)
        {
            Relation Rel(Student z) => PeopleSystem.FindStudentRelation(s, z.id);
            switch (part)
            {
                case "problem": return z => !string.IsNullOrEmpty(z.problem);
                case "lonely": return z => z.problem == "lonely" || z.problem == "left_out";
                case "down": return z => z.depressed || z.stress >= 60 || !string.IsNullOrEmpty(z.problem);
                case "bullied": return z => z.problem == "bullied" || z.bulliedCount > 0;
                case "poor": return z => z.wealth <= 2;
                case "crush": return z => z.crushId >= 0 && z.crushId != s.player.studentId && z.crushId < s.world.students.Count;
                case "friend": return z => Rel(z) is { known: true, close: >= 35 };
                case "stranger": return z => !(Rel(z)?.known ?? false);
                case "dislike": return z => Rel(z) is { known: true } r && (r.hate >= 25 || r.close < 12);
                case "ex": return z => RomanceSystem.Link(s, z.id)?.stage == "ex";
                case "junior": return z => z.grade < (s.Me?.grade ?? 1);
                case "senior": return z => z.grade > (s.Me?.grade ?? 6);
                case "clubmate": return z => !string.IsNullOrEmpty(s.clubs?.playerClubId) && z.club == s.clubs.playerClubId;
                case "rival": return z => z.party >= 0 && z.party != StudentCouncilSystem.PlayerParty(s);
                case "admirer": return z => (RomanceSystem.Link(s, z.id)?.npcFeel ?? 0) >= 40;
                default: return null;
            }
        }

        static bool WorldPart(GameState s, string part, RoomSceneCast cast)
        {
            if (part.StartsWith("bad.", StringComparison.Ordinal)) return ZoneIs(s, part.Substring(4), -1);
            if (part.StartsWith("good.", StringComparison.Ordinal)) return ZoneIs(s, part.Substring(5), 1);
            switch (part)
            {
                case "exam":
                    if (!StudyPlan.IsExamReviewWeek(s)) return false;
                    cast.Detail = StudyPlan.SubjectName(GameCatalog.Subjects[WeakSubject(s)]);
                    return true;
                case "campaign": return StudentCouncilSystem.CampaignOpen(s);
                case "myparty": return StudentCouncilSystem.CampaignOpen(s) && StudentCouncilSystem.PlayerParty(s) >= 0;
                case "issue":
                    var issue = SchoolIssueSystem.Hottest(s);
                    if (issue == null) return false;
                    cast.Detail = SchoolIssueSystem.Name(issue.id);
                    return true;
                case "teacher":
                    var teachers = s.world.teachers.Where(t => t != null && !string.IsNullOrEmpty(t.subject)
                        && StudyPlan.TeacherOf(s, t.subject)?.id == t.id).ToList();
                    if (teachers.Count == 0) return false;
                    cast.Teacher = teachers[RoomActs.Rng(s, "teacher", 5).Next(teachers.Count)];
                    cast.Detail = GameText.TeacherName(cast.Teacher);
                    return true;
                case "rumor":
                    return CafeteriaSystem.NextRumor(s) != null;
                case "money": return s.player.money >= 60;
                default:
                    UnityEngine.Debug.LogError("[RoomSceneSystem] ไม่รู้จักเงื่อนไข " + part);
                    return false;
            }
        }

        static bool ZoneIs(GameState s, string zone, int level)
            => Enum.TryParse(zone, out RoomSubZone z) && RoomActs.Zone(s, z) == level;

        static string PersonDetail(GameState s, RoomSceneDef def, Student a)
        {
            if (def.Topic.Contains("crush") && a.crushId >= 0 && a.crushId < s.world.students.Count) return GameText.Nick(s.world.students[a.crushId]);
            return !string.IsNullOrEmpty(a.problem) ? NpcLifeSystem.ProblemLine(s, a) : "";
        }

        static int WeakSubject(GameState s)
        {
            var u = StudyPlan.Ensure(s).understanding;
            int best = 0;
            for (int i = 1; i < GameCatalog.Subjects.Length; i++) if (u[i] < u[best]) best = i;
            return best;
        }

        /// <summary>ฉากของวันนี้สำหรับคนกลุ่มนี้ เรื่องที่มีเงื่อนไขจริงมาก่อนเรื่องทั่วไป และไม่วนซ้ำกับที่เพิ่งเจอ</summary>
        public static RoomSceneDef Pick(GameState s, string kind, IReadOnlyList<Student> pool, int salt, List<string> recent, out RoomSceneCast cast)
        {
            var fits = new List<(RoomSceneDef def, RoomSceneCast cast, int weight)>();
            foreach (var def in RoomSceneCatalog.Of(kind))
            {
                var c = Cast(s, def, pool);
                if (c == null) continue;
                int weight = def.Topic.Length == 0 || def.Topic == "pair" || def.Topic == "solo" ? 1 : 3;
                if (recent != null && recent.Contains(def.Id)) weight = 0;
                fits.Add((def, c, weight));
            }
            cast = null;
            if (fits.Count == 0) return null;
            if (fits.All(f => f.weight == 0)) fits = fits.Select(f => (f.def, f.cast, 1)).ToList();
            int roll = RoomActs.Rng(s, kind, salt).Next(fits.Sum(f => f.weight));
            foreach (var f in fits)
            {
                roll -= f.weight;
                if (roll >= 0) continue;
                cast = f.cast;
                return f.def;
            }
            cast = fits[0].cast;
            return fits[0].def;
        }

        public static void Remember(List<string> recent, string id)
        {
            recent.Remove(id);
            recent.Add(id);
            while (recent.Count > RecentKeep) recent.RemoveAt(0);
        }

        // ---------- ข้อความ ----------

        public static string Line(RoomSceneDef def, string key, RoomSceneCast cast)
            => Loc.Format(def.Key + key, cast?.A != null ? GameText.Nick(cast.A) : "", cast?.B != null ? GameText.Nick(cast.B) : "", cast?.Detail ?? "");

        public static int MoneyOf(GameState s, RoomSceneChoice c) => RoomActs.Price(s, c.Money);

        public static string Blocker(GameState s, RoomSceneChoice c)
        {
            foreach (var (key, value) in c.Effects)
                if (key.StartsWith("bag.", StringComparison.Ordinal) && value < 0 && CoopSystem.Count(s, key.Substring(4)) < -value) return "game.coop.why.none_in_bag";
            return s.player.energy < c.Energy ? RoomActs.WhyEnergy : s.player.money < MoneyOf(s, c) ? RoomActs.WhyMoney : null;
        }

        // ---------- ผล ----------

        public static RoomOutcome Choose(GameState s, RoomSceneDef def, RoomSceneCast cast, int index, int closeBonus = 0)
        {
            var o = new RoomOutcome { Who = cast?.A };
            if (def == null || cast == null || index < 0 || index >= def.Choices.Count || Blocker(s, def.Choices[index]) != null) return o;
            var c = def.Choices[index];
            RoomActs.Pay(s, c.Energy, MoneyOf(s, c));
            Apply(s, def.Place, c.Effects, cast, o, closeBonus);
            o.Text = Line(def, "r" + index, cast);
            o.Ok = true;
            return o;
        }

        static void Apply(GameState s, string placeId, (string key, int value)[] effects, RoomSceneCast cast, RoomOutcome o, int closeBonus)
        {
            var p = s.player;
            int close = 0, trust = 0, respect = 0;
            int Sum(string key) => effects.Where(e => e.key == key).Sum(e => e.value);
            close = Sum("close"); trust = Sum("trust"); respect = Sum("resp");
            if (close > 0) close += closeBonus;
            var rel = cast.A != null ? RoomActs.Meet(s, cast.A, close, trust, respect, o) : null;
            foreach (var (key, v) in effects)
            {
                switch (key)
                {
                    case "close": case "trust": case "resp": break;
                    case "hate":
                        if (rel == null) break;
                        int hate = rel.hate;
                        rel.hate = RoomActs.Clamp(hate + v);
                        o.Hate += rel.hate - hate;
                        break;
                    case "b": if (v >= 0) RoomActs.Meet(s, cast.B, v); else RoomActs.Sour(s, cast.B, -v); break;
                    case "btrust": RoomActs.Meet(s, cast.B, 0, v); break;
                    case "all": foreach (var z in cast.All) if (cast.A == null || z.id != cast.A.id) RoomActs.Meet(s, z, v); break;
                    case "hap": TurnEngine.AddHappiness(p, v); break;
                    case "fat": RoomActs.Tire(s, v); break;
                    case "hp": RoomActs.Heal(s, v, CafeteriaSystem.FoodHealthCap); break;
                    case "con": RoomActs.Conduct(s, v); break;
                    case "fame": RoomActs.Fame(s, v); break;
                    case "money": p.money = Math.Max(0, p.money + (v > 0 ? RoomActs.Price(s, v) : -RoomActs.Price(s, -v))); break;
                    case "study":
                        int subject = PlaceSystem.BoostWeakestSubject(s, v, out int gained);
                        if (gained > 0) o.Add(LineIconKind.Book, StudyPlan.SubjectName(GameCatalog.Subjects[subject]), gained);
                        break;
                    case "ease": Ease(s, cast.A, v); break;
                    case "stress": if (cast.A != null) cast.A.stress = RoomActs.Clamp(cast.A.stress + v); break;
                    case "know": Reveal(rel, o); break;
                    case "tknow":
                        if (cast.Teacher == null) break;
                        string bit = PeopleSystem.LearnAboutTeacher(PeopleSystem.FindOrCreateTeacherRelation(s, cast.Teacher));
                        if (bit.Length > 0) o.Note = Loc.Format("game.act.note.teacher_fact", GameText.TeacherName(cast.Teacher), bit);
                        break;
                    case "ttrust": RoomActs.Teacher(s, cast.Teacher ?? CommonRoomSystem.Caretaker(s, placeId), v, 0, o); break;
                    case "rumor": o.Note = CafeteriaSystem.GainRumor(s) ?? o.Note; break;
                    case "side": if (cast.A != null && cast.A.problem == "left_out") RoomActs.Sour(s, StudentById(s, cast.A.problemArg), v); break;
                    case "sign": o.Add(LineIconKind.Pencil, Loc.Get("game.issue.names_short"), SchoolIssueSystem.AddNames(s, SchoolIssueSystem.Hottest(s), v)); break;
                    case "heat": SchoolIssueSystem.AddHeat(s, SchoolIssueSystem.Hottest(s), v); break;
                    case "votes": SchoolIssueSystem.AddCampaign(s, v, o); break;
                    case "spark": PlaceSystem.ApplyEventRomanceSpark(s, cast.A); break;
                    case "susp": HostilitySystem.AddSuspicion(s, v, ""); break;
                    default:
                        if (key.StartsWith("sk.", StringComparison.Ordinal)) RoomActs.Skill(s, key.Substring(3), v, o);
                        else if (key.StartsWith("ail.", StringComparison.Ordinal)) AilmentSystem.Risk(s, key.Substring(4), placeId, v);
                        else if (key.StartsWith("bag.", StringComparison.Ordinal)) CoopSystem.AddItem(s, key.Substring(4), v, o);
                        else if (Enum.TryParse(key, out RoomSubZone zone)) RoomPillarSystem.Nudge(s, zone, v);
                        else UnityEngine.Debug.LogError("[RoomSceneSystem] ไม่รู้จักผล " + key);
                        break;
                }
            }
            int tone = o.Close + o.Trust + o.Respect - o.Hate;
            o.Tone = tone < 0 ? -1 : tone > 0 || effects.Any(e => e.key == "hap" && e.value > 0) ? 1 : 0;
        }

        /// <summary>ได้ระบายแล้วเบาลง · ปัญหาเรื่องความรู้สึกมีโอกาสคลายตามเปอร์เซ็นต์ เรื่องสอบต้องแก้ด้วยการเรียน</summary>
        static void Ease(GameState s, Student who, int percent)
        {
            if (who == null) return;
            who.stress = RoomActs.Clamp(who.stress - 12);
            who.mood = RoomActs.Clamp(who.mood + 8);
            bool heart = who.problem == "lonely" || who.problem == "left_out" || who.problem == "fight" || who.problem == "heartbroken";
            if (heart && RoomActs.Rng(s, "ease", who.id).Next(100) < percent) NpcLifeSystem.ClearProblem(who);
        }

        /// <summary>รู้จักเขามากขึ้น 1 เรื่อง (ช่องเดียวกับที่ได้จากการคุย)</summary>
        static void Reveal(Relation rel, RoomOutcome o)
        {
            if (rel == null) return;
            foreach (int bit in new[] { PeopleSystem.BitTraits, PeopleSystem.BitClub, PeopleSystem.BitPros, PeopleSystem.BitMotive, PeopleSystem.BitCons })
            {
                if ((rel.unlockedMask & bit) != 0) continue;
                rel.unlockedMask |= bit;
                o.Note = Loc.Get("game.act.note.learned");
                return;
            }
        }

        public static Student StudentById(GameState s, int id)
            => id >= 0 && s?.world?.students != null && id < s.world.students.Count ? s.world.students[id] : null;

        // ---------- เหตุการณ์ของห้อง (PlaceEventSystem) ----------

        public static RoomSceneCast EventCast(GameState s, PendingPlaceEvent ev)
        {
            var def = RoomSceneCatalog.Find(ev?.eventId);
            if (def == null) return null;
            var pool = new[] { ev.studentId, ev.otherId }.Select(id => StudentById(s, id)).Where(z => z != null).ToList();
            // เงื่อนไขของวันอาจเปลี่ยนไปหลังเหตุการณ์ขึ้นแล้ว เรื่องที่ค้างอยู่ต้องตอบได้เสมอ
            return Cast(s, def, pool, ev.studentId, ev.otherId)
                ?? new RoomSceneCast { A = StudentById(s, ev.studentId), B = StudentById(s, ev.otherId), All = pool, Detail = ev.detail ?? "" };
        }
    }
}
