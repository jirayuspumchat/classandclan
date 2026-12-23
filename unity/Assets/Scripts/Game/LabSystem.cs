using System;
using System.Collections.Generic;
using System.Linq;
using static ClassAndClan.Game.LabCatalog;

namespace ClassAndClan.Game
{
    /// <summary>ผลของการทดลองหนึ่งครั้ง · ค่าที่เปลี่ยนเป็นค่าที่ขยับจริงหลังติดเพดาน</summary>
    public sealed class LabOutcome
    {
        public bool Ok, First, BookDone, Paid;
        public ExperimentDef Experiment;
        public LabResult Result;
        public int Mastery, Close, Cunning;
        public Student Mate;
        /// <summary>ของที่เสียหายจากอุบัติเหตุ (ว่าง = ไม่มี)</summary>
        public string BrokenItem = "";
        public bool Good => Result == LabResult.Success || Result == LabResult.Great;
    }

    /// <summary>
    /// ศูนย์แล็บวิทย์-คอม (docs/zone1-rooms.md ส่วนที่ 4 · ข้อตัดสินใจ 317): การทดลอง 12 แบบที่พลาดได้ กับโครงงานจริงที่ครูสั่ง
    /// โอกาสสำเร็จขึ้นกับความเข้าใจ สภาพอุปกรณ์ วิธีทำ คู่ทดลอง และผลของโซน · ทดลองได้เทิร์นละครั้ง
    /// </summary>
    public static class LabSystem
    {
        const string Place = PlaceCatalog.PlaceLab;

        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        public static LabState Get(GameState s)
        {
            if (s?.places == null || s.clock == null || s.world?.students == null) return null;
            return s.places.lab ??= new LabState();
        }

        static RoomInventory Room(GameState s) => RoomItemSystem.EnsureOwn(s, Place);
        static RoomItemRuntime Item(GameState s, string id) => Room(s)?.items.Find(x => x.id == id);
        static bool Urgent(GameState s, string id)
        {
            var x = Item(s, id);
            return x != null && RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition);
        }
        static bool Broken(GameState s, string id)
        {
            var x = Item(s, id);
            return x != null && x.condition < RoomItemSystem.DefOf(x).FaultBelow;
        }
        static int Zone(GameState s, RoomSubZone zone) => LibrarySystem.ZoneLevel(s, zone);

        public static Teacher HeadTeacher(GameState s) => CommonRoomSystem.Caretaker(s, Place);

        /// <summary>ตู้ไฟพัง คอมกับเครื่องพิมพ์ 3 มิติใช้ไม่ได้</summary>
        public static bool PowerOut(GameState s) => Broken(s, "lab_breaker");
        public static bool NeedsPower(string itemId) => itemId == "lab_pcs" || itemId == "lab_printer3d";

        /// <summary>โซนสารและเครื่องแก้วดีเยี่ยม: ของสิ้นเปลืองในโซนหมดช้าลงครึ่งหนึ่ง</summary>
        public static bool SavesSupplies(GameState s) => Zone(s, RoomSubZone.LabChem) > 0;

        static int Average(GameState s, string[] items)
        {
            var found = items.Select(id => Item(s, id)).Where(x => x != null).ToList();
            return found.Count == 0 ? 0 : (int)Math.Round(found.Average(x => x.condition));
        }

        // ---------- การทดลอง ----------

        public static bool DoneToday(GameState s) => Get(s) is { } lab && lab.lastTurn == s.clock.Turn;
        public static bool Succeeded(GameState s, string id) => Get(s)?.done.Contains(id) ?? false;

        /// <summary>เหตุผลที่ยังทำการทดลองนี้ไม่ได้เป็นคีย์ข้อความ · null = ทำได้ (ยังไม่ดูพลังงาน)</summary>
        public static string Blocker(GameState s, ExperimentDef e)
        {
            if (e == null || s?.player == null || Get(s) == null || Room(s) == null) return "game.room.why.none";
            if (DoneToday(s)) return "game.lab.why.today";
            if (e.Gear.Any(NeedsPower) && PowerOut(s)) return "game.lab.why.power";
            if (Array.IndexOf(e.Gear, "lab_hood") >= 0 && Urgent(s, "lab_hood")) return "game.lab.why.hood";
            return e.Gear.Any(id => Broken(s, id)) ? "game.lab.why.gear" : null;
        }

        public static int EnergyCost(GameState s, ExperimentDef e, LabMethod method)
            => BaseEnergy + MethodEnergy(method) + (e.IsCode && Urgent(s, "lab_network") ? 1 : 0);

        public static string MethodBlocker(GameState s, ExperimentDef e, LabMethod method)
        {
            string why = Blocker(s, e);
            if (why != null) return why;
            if (s.player.energy < EnergyCost(s, e, method)) return "game.room.why.energy";
            StudyPlan.Ensure(s);
            StudyPlan.RefreshStudyEnergy(s);
            return s.study.studyEnergy < StudyCost ? "game.place.err.study_energy" : null;
        }

        /// <summary>คนที่ชวนมาเป็นคู่ทดลองได้ตอนนี้ คนที่ถนัดวิชานี้มาก่อน</summary>
        public static List<Student> Mates(GameState s, ExperimentDef e)
            => CommonRoomSystem.StudentsHere(s, Place).OrderByDescending(z => IsStrong(s, z, e) ? 1 : 0).ToList();
        public static bool IsStrong(GameState s, Student mate, ExperimentDef e) => mate != null && StudyPlan.NpcHasAptitude(s, mate, e.Subject);

        public static bool TeacherFree(GameState s) => HeadTeacher(s) != null && Get(s).teacherHelpWeek != s.clock.week;

        public static int Chance(GameState s, ExperimentDef e, LabMethod method, Student mate = null, bool teacher = false)
        {
            int mastery = StudyPlan.Ensure(s).understanding[e.Subject];
            double c = BaseChance + (mastery - 50) * 0.4 + (Average(s, e.Gear) - 60) * 0.3 + MethodChance(method);
            c += 5 * Zone(s, RoomSubZone.LabBench);
            if (Zone(s, RoomSubZone.LabTools) < 0) c -= 5;
            if (IsStrong(s, mate, e)) c += MateBonus;
            if (teacher) c += TeacherBonus;
            return Clamp((int)Math.Round(c), 10, 95);
        }

        /// <summary>บอกโอกาสเป็นคำ: game.lab.chance.{high|mid|low}</summary>
        public static string ChanceKey(int chance) => "game.lab.chance." + (chance >= ChanceHigh ? "high" : chance >= ChanceMid ? "mid" : "low");

        /// <summary>ครั้งที่พลาดมีโอกาสกลายเป็นอุบัติเหตุกี่เปอร์เซ็นต์</summary>
        public static int AccidentChance(GameState s)
        {
            int safety = Zone(s, RoomSubZone.LabSafety);
            int c = safety > 0 ? AccidentGood : safety < 0 ? AccidentBad : AccidentBase;
            if (Zone(s, RoomSubZone.LabChem) < 0) c += 5;
            if (Urgent(s, "lab_chem_cabinet")) c += 5;
            return c;
        }

        public static LabOutcome Run(GameState s, ExperimentDef e, LabMethod method, Student mate = null, bool teacher = false)
        {
            var o = new LabOutcome { Experiment = e, Mate = mate };
            if (MethodBlocker(s, e, method) != null || (teacher && !TeacherFree(s))) return o;
            if (mate != null && !CommonRoomSystem.StudentsHere(s, Place).Exists(z => z.id == mate.id)) return o;
            var lab = Get(s);
            var inv = Room(s);
            var p = s.player;
            var rng = RoomItemSystem.TurnRandom(s, inv, 911 + e.Id.Aggregate(0, (h, c) => h * 31 + c) % 9973 + (int)method * 17);
            int chance = Chance(s, e, method, mate, teacher);
            int greatAt = chance - GreatMargin + (Zone(s, RoomSubZone.LabTools) > 0 ? 5 : 0);
            int accidentAt = AccidentChance(s);

            p.energy -= EnergyCost(s, e, method);
            s.study.studyEnergySpent = Math.Min(s.study.studyEnergyMax, s.study.studyEnergySpent + StudyCost);
            int air = Zone(s, RoomSubZone.LabSystems);
            p.fatigue = Clamp(p.fatigue + 3 + (air > 0 ? -1 : air < 0 ? 2 : 0) + (Urgent(s, "lab_stools") ? 1 : 0));
            lab.lastTurn = s.clock.Turn;
            if (teacher) lab.teacherHelpWeek = s.clock.week;

            int roll = rng.Next(100);
            o.Ok = true;
            o.Result = roll < greatAt ? LabResult.Great : roll < chance ? LabResult.Success
                : rng.Next(100) < accidentAt ? LabResult.Accident : LabResult.Miss;
            UseSupplies(s, e, rng);

            int gain = MissMastery;
            if (o.Good)
            {
                gain = SuccessMastery + (o.Result == LabResult.Great ? GreatMastery : 0) + (InProgram(s, e.Subject) ? ProgramMastery : 0);
                if (o.Result == LabResult.Great) p.recognition = Clamp(p.recognition + 1);
                if (method == LabMethod.Tweak)
                {
                    p.recognition = Clamp(p.recognition + 1);
                    int before = p.skills[4];
                    p.skills[4] = Clamp(before + 1);
                    o.Cunning = p.skills[4] - before;
                }
                Record(s, lab, o);
            }
            o.Mastery = PlaceSystem.BoostSpecificSubject(s, e.Subject, gain);
            if (o.Result == LabResult.Accident) Accident(s, e, method, rng, o);
            if (mate != null)
            {
                var rel = PeopleSystem.FindOrCreateStudentRelation(s, mate);
                int before = rel.close;
                rel.known = true;
                rel.lastTalkTurn = s.clock.Turn;
                SocialSystem.AddClose(rel, 2);
                o.Close = rel.close - before;
                PlaceSystem.MarkSocialInteraction(s, mate, s.clock.Turn + 1);
            }
            RoomItemSystem.ComputeRoomCondition(s, Place);
            StudyPlan.RefreshStudyEnergy(s);
            AfterAct(s, "lab_experiment");
            return o;
        }

        /// <summary>วิชาของห้อง EP (อังกฤษ วิทย์) และห้อง STEM (วิทย์ คณิต) ได้ความเข้าใจเพิ่มตามสิทธิ์เดิม</summary>
        static bool InProgram(GameState s, int subject)
        {
            string kind = PlaceSystem.SafeMyRoom(s)?.kind, id = GameCatalog.Subjects[subject];
            return (kind == "ep" && (id == "english" || id == "science")) || (kind == "stem" && (id == "science" || id == "math"));
        }

        static void Record(GameState s, LabState lab, LabOutcome o)
        {
            var e = o.Experiment;
            if (lab.done.Contains(e.Id)) return;
            lab.done.Add(e.Id);
            o.First = true;
            TurnEngine.AddFeed(s, "PlaceLab", "game.lab.feed.first", "k:game.lab.exp." + e.Id + ".name");
            if (!AllDone(s)) return;
            o.BookDone = AddPortfolio(s, BookToken);
            if (o.BookDone) TurnEngine.AddFeed(s, "Star", "game.lab.feed.book");
        }

        /// <summary>ทำสำเร็จครบทุกแบบในสมุดบันทึกแล้ว</summary>
        public static bool AllDone(GameState s) => All.All(e => Succeeded(s, e.Id));
        /// <summary>ผลงานจากสมุดบันทึกอยู่ในแฟ้มแล้ว (เซฟเก่าอาจได้ไปก่อนทำครบ)</summary>
        public static bool BookFiled(GameState s) => StudyPlan.Ensure(s).portfolio.Contains(BookToken);

        static bool AddPortfolio(GameState s, string token)
        {
            var portfolio = StudyPlan.Ensure(s).portfolio;
            if (portfolio.Contains(token)) return false;
            portfolio.Add(token);
            return true;
        }

        /// <summary>ของสิ้นเปลืองที่ใช้ในการทดลองพร่องลงทุกครั้ง</summary>
        static void UseSupplies(GameState s, ExperimentDef e, Random rng)
        {
            bool saves = SavesSupplies(s);
            foreach (string id in e.Gear)
            {
                var x = Item(s, id);
                if (x == null || RoomItemSystem.DefOf(x).DecayKind != ItemDecayKind.Consumable) continue;
                var wear = RoomDamageCatalog.CausesOf(id).FirstOrDefault(c => c.IsWear);
                int used = 2 + rng.Next(3);
                if (wear != null) RoomItemSystem.AddDamage(x, wear.Id, saves ? (used + 1) / 2 : used, turn: s.clock.Turn);
            }
        }

        static void Accident(GameState s, ExperimentDef e, LabMethod method, Random rng, LabOutcome o)
        {
            var p = s.player;
            var x = Item(s, e.Gear[rng.Next(e.Gear.Length)]);
            var cause = x == null ? null : RoomDamageCatalog.CausesOf(x.id).OrderBy(c => c.IsWear ? 1 : 0).FirstOrDefault();
            // ตู้ยาพร้อมใช้ เจ็บน้อยลงครึ่งหนึ่ง
            var aid = Item(s, "lab_first_aid");
            bool treated = aid != null && RoomItemSystem.WordKey(RoomItemSystem.DefOf(aid), aid.condition).EndsWith(".0");
            p.health = Clamp(p.health - (treated ? AccidentHealth / 2 : AccidentHealth));
            TurnEngine.AddFeed(s, "FaceWarn", "game.lab.feed.accident", "k:game.lab.exp." + e.Id + ".name");
            // ไม่มีตู้ยาพร้อมใช้ แผลจึงยังไม่หาย ต้องไปห้องพยาบาลหรือใช้พลาสเตอร์
            if (!treated && !AilmentSystem.Immune(s)) AilmentSystem.Catch(s, AilmentSystem.Wound, Place);
            if (cause == null) return;
            bool careless = method != LabMethod.Steps;
            RoomItemSystem.AddDamage(x, cause.Id, 10 + rng.Next(16), byPlayer: careless, turn: s.clock.Turn);
            o.BrokenItem = x.id;
            if (!careless) return;
            p.conduct = Clamp(p.conduct - StaffRoomSystem.Penalty(s, 2));
            int pay = Math.Min(p.money, (RoomDamageCatalog.RepairFor(cause.Id)?.Parts ?? 0) / 2);
            p.money -= pay;
            o.Paid = pay > 0;
        }

        /// <summary>หลังทำอะไรในแล็บสำเร็จ: นับว่ามา และลุ้นเหตุการณ์ของสถานที่</summary>
        public static void AfterAct(GameState s, string actionId)
        {
            PlaceSystem.NoteVisit(s, Place);
            PlaceEventSystem.TryTriggerAfterAction(s, PlaceCatalog.FindPlace(Place), actionId);
        }

        // ---------- โครงงานจริง ----------

        /// <summary>โครงงานที่ถึงขั้นลงมือทำของวิชาที่ใช้แล็บได้</summary>
        public static bool FitsProject(StudyTask t)
            => t != null && t.kind == StudyPlan.KindProject && !t.waitingGrade && t.step < t.maxSteps
                && IsLabSubject(t.subject) && StudyPlan.ProjectStage(t, t.step) == StudyPlan.StageBuild;

        public static List<StudyTask> Projects(GameState s)
            => s?.study?.tasks?.Where(FitsProject).ToList() ?? new List<StudyTask>();

        public static IEnumerable<LabGearDef> GearsFor(StudyTask t)
            => Gears.Where(g => Array.IndexOf(g.Subjects, GameCatalog.Subjects[t.subject]) >= 0);

        public static int GearCondition(GameState s, LabGearDef g) => Average(s, g.Items);
        public static int GearBonus(int condition) => condition >= RoomPillarSystem.BuffAt ? 2 : condition >= RoomPillarSystem.WarnBelow ? 1 : 0;

        public static string GearBlocker(GameState s, StudyTask t, LabGearDef g)
        {
            if (g == null || !FitsProject(t) || Room(s) == null) return "game.room.why.none";
            if (g.Items.Any(NeedsPower) && PowerOut(s)) return "game.lab.why.power";
            return g.Items.All(id => Broken(s, id)) ? "game.lab.why.gear" : null;
        }

        /// <summary>พลังงานที่ใช้เพิ่มจากแบบตั้งใจทำเต็มที่ ตามสภาพโซนคอมและสร้างชิ้นงาน</summary>
        public static int ProjectEnergy(GameState s) => ProjectExtraEnergy - Zone(s, RoomSubZone.LabMake);

        /// <summary>เครื่องมือสภาพโทรมอาจค้างกลางทาง</summary>
        internal static bool Jams(GameState s, StudyTask t, LabGearDef g)
            => GearCondition(s, g) < RoomPillarSystem.WarnBelow
                && RoomItemSystem.TurnRandom(s, Room(s), 5003 + t.id * 7).Next(100) < JamPercent;

        /// <summary>ครูตรวจโครงงานแล้ว: คะแนนดีพอก็วางบนชั้นเก็บชิ้นงานได้</summary>
        public static void OnProjectGraded(GameState s, int subject, int score)
        {
            if (score < ShowScore || !IsLabSubject(subject) || Get(s) is not { } lab) return;
            lab.works.Add(new LabWork { subject = subject, score = score, term = StudyPlan.CurrentTermNumber(s) });
        }

        /// <summary>ผลงานที่ยังวางได้: ของเทอมนี้ หรือที่เพิ่งได้คะแนนตอนท้ายเทอมก่อน</summary>
        public static List<LabWork> Works(GameState s)
        {
            int term = StudyPlan.CurrentTermNumber(s);
            return Get(s)?.works.Where(w => w.term >= term - 1).OrderByDescending(w => w.score).ToList() ?? new List<LabWork>();
        }

        public static string ShowBlocker(GameState s, LabWork w)
        {
            if (w == null || Get(s) is not { } lab || !lab.works.Contains(w)) return "game.room.why.none";
            if (lab.shownTerm == StudyPlan.CurrentTermNumber(s)) return "game.lab.why.shown";
            return Broken(s, "lab_project_shelf") ? "game.lab.why.shelf" : null;
        }

        /// <summary>วางผลงานบนชั้น ได้ผลงานเข้าแฟ้ม 1 ชิ้นและความเป็นที่รู้จัก 2</summary>
        public static bool Show(GameState s, LabWork w)
        {
            if (ShowBlocker(s, w) != null) return false;
            var lab = Get(s);
            lab.shownTerm = StudyPlan.CurrentTermNumber(s);
            lab.works.Remove(w);
            AddPortfolio(s, ShowToken + lab.shownTerm + ":" + GameCatalog.Subjects[w.subject]);
            s.player.recognition = Clamp(s.player.recognition + 2);
            TurnEngine.AddFeed(s, "Star", "game.lab.feed.shown", "k:game.subject." + GameCatalog.Subjects[w.subject]);
            PlaceSystem.NoteVisit(s, Place);
            return true;
        }

        internal static void OnTurnStart(GameState s)
        {
            int term = StudyPlan.CurrentTermNumber(s);
            s?.places?.lab?.works.RemoveAll(w => w.term < term - 1);
        }
    }
}
