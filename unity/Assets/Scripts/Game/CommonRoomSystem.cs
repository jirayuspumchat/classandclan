using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ห้องส่วนกลางของโรงเรียน (docs/zone1-rooms.md ส่วนที่ 2 · docs/zone2-3-rooms.md ส่วนที่ 3 · ข้อตัดสินใจ 313) ทั้ง 10 ห้องในโซน 1 ถึง 3
    /// ครูผู้ดูแลซ่อมของด้วยงบโรงเรียนทุกวันจันทร์ ผู้เล่นแจ้งซ่อมหรืออาสาช่วยได้ ไม่ต้องจ่ายเอง ยกเว้นของที่ตัวเองทำพัง
    /// ห้องใหม่ที่ใส่ของใน RoomItemCatalog กับค่าประจำห้องใน CommonRoomProfiles แล้วเดินเวลา มีครูผู้ดูแล และมีคิวซ่อมให้เอง
    /// </summary>
    public static class CommonRoomSystem
    {
        public const int StartBudget = 600, BudgetCap = 3000, RepairsPerWeek = 2;
        /// <summary>สาเหตุที่ครูผู้ดูแลซ่อมได้ต่อสัปดาห์ · โรงเรียนงบสูงมีช่างประจำ จึงซ่อมได้มากกว่า 1 จุด</summary>
        public static int RepairLimit(GameState s) => RepairsPerWeek + (RoomItemSystem.Profile(s).BudgetPercent > 0 ? 1 : 0);
        /// <summary>ความเสียหายน้อยกว่านี้ครูผู้ดูแลยังไม่ใช้งบซ่อม</summary>
        public const int RepairFrom = 20;
        const uint TraceChance = 45;
        public const int VolunteerConduct = 1, VolunteerTrust = 2, ReportRespect = 1;

        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        static readonly HashSet<string> WithItems = new HashSet<string>(
            RoomItemCatalog.All.Select(d => d.PlaceId).Where(p => p != PlaceCatalog.PlaceClassroom));

        /// <summary>เป็นห้องส่วนกลางที่มีระบบสิ่งของแล้ว</summary>
        public static bool IsCommon(string placeId) => placeId != null && WithItems.Contains(placeId);
        public static IEnumerable<string> Places => WithItems;

        /// <summary>
        /// ห้องโซน 2 กับ 3 เปิดให้เล่นหรือยัง · ระหว่างที่หน้าจอและข้อความยังไม่ครบต้องเป็น false เกมจึงทำงานเหมือนมีแค่โซน 1
        /// ทำครบตาม HANDOFF.md แล้วค่อยเปลี่ยนเป็น true
        /// </summary>
        public static bool NewRoomsOpen = false;
        static bool InPlay(string placeId) => NewRoomsOpen || placeId == PlaceCatalog.PlaceLibrary
            || placeId == PlaceCatalog.PlaceLab || placeId == PlaceCatalog.PlaceTeachersRoom;

        // ---------- ห้องที่เปิดหน้าอยู่ ----------

        public static string FocusPlace(GameState s)
            => string.IsNullOrEmpty(s?.places?.placeFocus) ? PlaceCatalog.PlaceClassroom : s.places.placeFocus;
        public static bool Focused(GameState s) => !string.IsNullOrEmpty(s?.places?.placeFocus);

        /// <summary>เปิดหน้าห้อง: ระบบสิ่งของทุกตัวใช้ห้องนี้จนกว่าจะเรียก SchoolRoomsSystem.Leave</summary>
        public static void Enter(GameState s, string placeId)
        {
            SchoolRoomsSystem.Leave(s);
            if (s?.places != null && IsCommon(placeId)) s.places.placeFocus = placeId;
        }

        /// <summary>ห้องส่วนกลางที่สร้างของไว้แล้วในเซฟนี้</summary>
        public static List<RoomInventory> Existing(GameState s)
            => s?.places?.roomInventories?.Where(x => x != null && IsCommon(x.placeId)).ToList() ?? new List<RoomInventory>();

        // ---------- ครูผู้ดูแล ----------

        /// <summary>
        /// ครูผู้ดูแลห้องตาม CommonRoomProfiles: ครูที่มีตำแหน่ง (เช่น รองผู้อำนวยการฝ่ายวิชาการ) หรือครูประจำวิชาที่ไม่ได้เป็นครูประจำชั้น
        /// เลือกครั้งแรกแล้วจำไว้ เปลี่ยนเมื่อครูคนนั้นไม่อยู่แล้วเท่านั้น
        /// </summary>
        public static Teacher Caretaker(GameState s, string placeId)
        {
            var teachers = s?.world?.teachers;
            if (teachers == null || !IsCommon(placeId)) return null;
            var inv = s.places?.roomInventories?.Find(x => x?.placeId == placeId);
            var kept = inv == null || inv.caretakerId < 0 ? null : teachers.Find(t => t != null && t.id == inv.caretakerId);
            if (kept != null) return kept;
            var profile = CommonRoomProfiles.Of(placeId);
            var pick = profile.Role.Length > 0
                ? teachers.Where(t => t != null && t.role == profile.Role).OrderBy(t => t.id).FirstOrDefault()
                : Pick(s, profile.Subject, profile.Nth);
            if (inv != null && pick != null) inv.caretakerId = pick.id;
            return pick;
        }

        /// <summary>ครูวิชานี้คนที่ nth (เริ่มที่ 0) ที่ไม่ได้เป็นครูประจำชั้น · มีไม่ถึงก็ใช้คนสุดท้าย ไม่มีเลยใช้คนแรกของวิชานั้น</summary>
        static Teacher Pick(GameState s, string subject, int nth)
        {
            var homeroom = new HashSet<int>(s.world.rooms?.Where(r => r != null).Select(r => r.homeroomTeacher) ?? Enumerable.Empty<int>());
            var pool = s.world.teachers.Where(t => t != null && t.role == "subject" && t.subject == subject).OrderBy(t => t.id).ToList();
            var free = pool.Where(t => !homeroom.Contains(t.id)).ToList();
            return free.Count > 0 ? free[Math.Min(nth, free.Count - 1)] : pool.FirstOrDefault();
        }

        /// <summary>นักเรียนที่อยู่ในห้องส่วนกลางตอนนี้ (รายชื่อใหม่ทุกครั้ง ผู้เรียกแก้ได้)</summary>
        public static List<Student> StudentsHere(GameState s, string placeId)
            => PlaceNpcPresence.GetOccupants(s, placeId).Where(o => o.IsStudent).Select(o => o.Student).ToList();

        // ---------- เหตุการณ์สด ----------

        /// <summary>เหตุการณ์สดของห้องส่วนกลาง: ไม่เกิน 1 เรื่องต่อเทิร์น เกิดตอนเดินเข้าห้อง คนในเรื่องอยู่ในห้องนั้นจริง</summary>
        internal static List<RoomLiveTrace> EnsureTraces(GameState s, RoomInventory inv)
        {
            if (inv == null || s?.clock == null) return new List<RoomLiveTrace>();
            inv.liveTraces ??= new List<RoomLiveTrace>();
            int turn = s.clock.Turn;
            if (inv.liveTraceTurn == turn) return inv.liveTraces;
            inv.liveTraceTurn = turn;
            inv.liveTraces.Clear();
            var here = StudentsHere(s, inv.placeId);
            var profile = CommonRoomProfiles.Of(inv.placeId);
            if (here.Count == 0 || !profile.HasTraces || RoomLiveSystem.TraceHash(s, 401) % 100u >= TraceChance) return inv.liveTraces;

            int Roll(int salt, int count) => (int)(RoomLiveSystem.TraceHash(s, salt) % (uint)count);
            void Add(string id, string itemId, Student actor, Student rival = null)
            {
                if (inv.items.Exists(x => x.id == itemId))
                    inv.liveTraces.Add(new RoomLiveTrace { id = id, itemId = itemId, actorId = actor.id, rivalId = rival?.id ?? -1, turnCreated = turn });
            }

            // ของที่มีคนในโรงเรียนทำพังและคนนั้นอยู่ตรงนี้พอดี มาก่อนเรื่องอื่น
            foreach (var x in inv.items)
            {
                var culprit = x.causes == null ? null : here.Find(z => x.causes.Exists(k => k.culpritId == z.id));
                if (culprit == null) continue;
                Add("culprit_vandal", x.id, culprit);
                return inv.liveTraces;
            }
            var actor = here[Roll(402, here.Count)];
            var stressed = here.OrderByDescending(z => z.stress).First();
            int spot = Roll(404, 2) == 0 ? 0 : 1;
            switch (Roll(403, 3))
            {
                case 0 when stressed.stress >= 45 && profile.Rest != null:
                    Add("mate_crisis", profile.Rest[spot], stressed);
                    break;
                case 1 when here.Count >= 2 && profile.Air != null:
                    Add("ac_debate", profile.Air[spot], actor, here.First(z => z.id != actor.id));
                    break;
                default:
                    if (profile.Work != null) Add("hw_opportunity", profile.Work[spot], actor);
                    break;
            }
            return inv.liveTraces;
        }

        // ---------- งบดูแลห้อง ----------

        /// <summary>งบต่อสัปดาห์ตามงบโรงเรียน: สูง +20% ต่ำ −20%</summary>
        public static int WeeklyBudget(GameState s, string placeId)
            => (CommonRoomProfiles.Of(placeId)?.WeeklyBudget ?? 200) * (5 + Math.Sign(RoomItemSystem.Profile(s).BudgetPercent)) / 5;

        public static void AddBudget(RoomInventory inv, int amount)
            => inv.careBudget = Clamp(inv.careBudget + amount, 0, BudgetCap);

        // ---------- เวลาเดิน ----------

        internal static void OnMonday(GameState s)
        {
            foreach (string placeId in WithItems.Where(InPlay))
            {
                var inv = RoomItemSystem.EnsureOwn(s, placeId);
                if (inv == null) continue;
                int extraWear = CommonRoomProfiles.Of(placeId).ExtraWear;
                var rng = RoomItemSystem.TurnRandom(s, inv);
                AddBudget(inv, WeeklyBudget(s, placeId));
                int budget = Math.Sign(RoomItemSystem.Profile(s).BudgetPercent);
                int entrance = RoomPillarSystem.ZoneScore(s, CommonRoomZones.EntranceOf(placeId));
                var peers = StudentsHere(s, placeId);
                // โซนสารและเครื่องแก้วของแล็บดีเยี่ยม: ของสิ้นเปลืองในโซนนั้นหมดช้าลงครึ่งหนึ่ง
                bool saves = placeId == PlaceCatalog.PlaceLab && LabSystem.SavesSupplies(s);
                foreach (var x in inv.items)
                {
                    var d = RoomItemSystem.DefOf(x);
                    bool slow = saves && d.SubZone == RoomSubZone.LabChem && d.DecayKind == ItemDecayKind.Consumable;
                    RoomItemSystem.WeeklyDamage(s, x, d, budget, entrance, peers, rng, wearCut: slow ? (100 - extraWear) / 2 : -extraWear);
                }
                RunRepairQueue(s, inv);
                RoomItemSystem.ComputeRoomCondition(s, placeId);
            }
        }

        internal static void OnTurnStart(GameState s)
        {
            foreach (var inv in Existing(s)) RoomRiskSystem.ExpireWitness(s, inv);
            LibrarySystem.OnTurnStart(s);
            LabSystem.OnTurnStart(s);
            StaffRoomSystem.OnTurnStart(s);
            CafeteriaSystem.CheckRumors(s);
        }

        /// <summary>หลังครูซ่อมของวันจันทร์แล้ว: ปันผลหุ้น ความนิ่งบนเวที และประเด็นในโรงเรียนที่ดูจากสภาพห้อง</summary>
        internal static void AfterMonday(GameState s)
        {
            if (!NewRoomsOpen) return;
            CoopSystem.OnMonday(s);
            AuditoriumSystem.OnMonday(s);
            SchoolIssueSystem.OnMonday(s);
        }

        /// <summary>ของในโซนที่ต้องซ่อมก่อนของห้องนั้น (เช่น ความปลอดภัยของแล็บ ท่อน้ำของห้องน้ำ) ที่ต้องดูแลด่วน</summary>
        static bool SafetyFirst(RoomItemRuntime x)
        {
            var d = RoomItemSystem.DefOf(x);
            return CommonRoomProfiles.Of(d.PlaceId)?.RepairFirst == d.SubZone && RoomItemSystem.NeedsCare(d, x.condition);
        }

        /// <summary>คิวซ่อมของครูผู้ดูแล: ของความปลอดภัยที่ต้องดูแลด่วน แล้วของที่ผู้เล่นแจ้งไว้ แล้วเรียงจากความเสียหาย × น้ำหนัก</summary>
        public static List<(RoomItemRuntime item, RoomCauseRuntime cause)> Queue(RoomInventory inv)
            => inv.items
                .SelectMany(x => (x.causes ?? new List<RoomCauseRuntime>()).Select(k => (item: x, cause: k)))
                .Where(q => RoomDamageCatalog.RepairFor(q.cause.id) != null
                    && (q.cause.damage >= RepairFrom || IsReported(inv, q.item.id)))
                .OrderByDescending(q => SafetyFirst(q.item) ? 2 : IsReported(inv, q.item.id) ? 1 : 0)
                .ThenByDescending(q => q.cause.damage * RoomItemSystem.DefOf(q.item).Weight)
                .ThenBy(q => q.item.id, StringComparer.Ordinal)
                .ToList();

        static void RunRepairQueue(GameState s, RoomInventory inv)
        {
            int done = 0, limit = RepairLimit(s);
            foreach (var (x, k) in Queue(inv))
            {
                if (done >= limit) break;
                var r = RoomDamageCatalog.RepairFor(k.id);
                int cost = r.Parts + r.Labor;
                if (cost > inv.careBudget) continue;   // เงินไม่พอ รอสัปดาห์หน้า
                inv.careBudget -= cost;
                RoomItemSystem.Restore(x, k.id, r.Restore);
                done++;
                if (IsReported(inv, x.id) && !RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition))
                {
                    var teacher = Caretaker(s, inv.placeId);
                    if (teacher != null)
                        TurnEngine.AddFeed(s, "Wrench", "game.room.feed.report_fixed", "t:" + teacher.id, "k:game.room.item." + x.id);
                }
            }
            // ของที่กลับมาใช้ได้แล้วไม่ต้องอยู่ในรายการแจ้งซ่อมอีก
            inv.reported?.RemoveAll(id =>
            {
                var x = inv.items.Find(i => i.id == id);
                return x == null || !RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition);
            });
        }

        // ---------- แจ้งครูผู้ดูแล ----------

        public static bool IsReported(RoomInventory inv, string itemId) => inv?.reported != null && inv.reported.Contains(itemId);

        /// <summary>เหตุผลที่ยังแจ้งไม่ได้เป็นคีย์ข้อความ · null = แจ้งได้</summary>
        public static string ReportBlocker(GameState s, string itemId)
        {
            var inv = RoomItemSystem.Ensure(s);
            var x = inv?.items.Find(i => i.id == itemId);
            if (x == null || !IsCommon(inv.placeId)) return "game.room.why.none";
            if (IsReported(inv, itemId)) return "game.room.why.reported";
            return RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition) ? null : "game.room.why.still_ok";
        }

        /// <summary>แจ้งซ่อม · คืนค่าความนับถือที่ครูผู้ดูแลเพิ่มให้ (ครั้งแรกของสัปดาห์) · -1 = แจ้งไม่ได้</summary>
        public static int TryReport(GameState s, string itemId)
        {
            if (ReportBlocker(s, itemId) != null) return -1;
            var inv = RoomItemSystem.Ensure(s);
            (inv.reported ??= new List<string>()).Add(itemId);
            var teacher = Caretaker(s, inv.placeId);
            if (teacher == null || inv.reportRewardWeek == s.clock.week) return 0;
            inv.reportRewardWeek = s.clock.week;
            return AddTeacher(s, teacher, respect: ReportRespect);
        }

        /// <summary>เพิ่มค่าความสัมพันธ์กับครู คืนค่าที่เพิ่มจริงของความเชื่อใจ (หรือความนับถือเมื่อไม่ได้เพิ่มความเชื่อใจ)</summary>
        internal static int AddTeacher(GameState s, Teacher teacher, int trust = 0, int respect = 0)
        {
            if (teacher == null) return 0;
            var rel = PeopleSystem.FindOrCreateTeacherRelation(s, teacher);
            int t = rel.trust, r = rel.respect;
            rel.trust = Clamp(t + trust);
            rel.respect = Clamp(r + respect);
            rel.peakTrust = Math.Max(rel.peakTrust, rel.trust);
            rel.peakRespect = Math.Max(rel.peakRespect, rel.respect);
            return trust != 0 ? rel.trust - t : rel.respect - r;
        }

        // ---------- อาสาช่วยซ่อม ----------

        public static string VolunteerBlocker(GameState s, string itemId, string causeId)
        {
            var inv = RoomItemSystem.Ensure(s);
            var x = inv?.items.Find(i => i.id == itemId);
            var k = x?.causes?.Find(c => c.id == causeId);
            var r = RoomDamageCatalog.RepairFor(causeId);
            if (k == null || r == null || s.player == null || !IsCommon(inv.placeId)) return "game.room.why.none";
            if (!r.SelfRepairable) return "game.room.why.craftsman";
            if (StaffRoomCatalog.Untouchable(itemId)) return StaffRoomSystem.ItemLock(s, itemId);
            if (inv.volunteerTurn == s.clock.Turn) return "game.room.why.volunteered";
            if (r.Skill >= 0 && RoomRepairSystem.Skills(s)[r.Skill] < r.MinSkill) return "game.room.why.skill";
            if (s.player.energy < r.EnergyPerTurn) return "game.room.why.energy";
            return inv.careBudget < r.Parts ? "game.room.why.care_budget" : null;
        }

        /// <summary>ลงมือซ่อมด้วยงบดูแลห้อง ลดความเสียหายครึ่งหนึ่งของสูตร เสร็จทันที · พลาดได้ตามทักษะเหมือนซ่อมในห้องเรียน</summary>
        public static RepairOutcome TryVolunteer(GameState s, string itemId, string causeId)
        {
            var o = new RepairOutcome();
            if (VolunteerBlocker(s, itemId, causeId) != null) return o;
            var inv = RoomItemSystem.Ensure(s);
            var x = inv.items.Find(i => i.id == itemId);
            var r = RoomDamageCatalog.RepairFor(causeId);
            var p = s.player;
            inv.volunteerTurn = s.clock.Turn;
            inv.careBudget -= r.Parts;
            p.energy -= r.EnergyPerTurn;
            o.Ok = o.Finished = true;
            o.FromFund = r.Parts;
            o.Energy = r.EnergyPerTurn;
            o.Failed = RoomItemSystem.TurnRandom(s, inv, causeId.Length + 7).Next(100) < RoomRepairSystem.FailChance(s, r);
            if (o.Failed) RoomItemSystem.AddDamage(x, causeId, r.FailDamage, turn: s.clock.Turn);
            else RoomItemSystem.Restore(x, causeId, (r.Restore + 1) / 2);
            if (r.Skill >= 0)
            {
                o.SkillLine = r.Skill;
                o.SkillGain = o.Failed ? RoomRepairSystem.FailSkill : RoomRepairSystem.SuccessSkill;
                RoomRepairSystem.AddSkill(s, r.Skill, o.SkillGain);
            }
            p.conduct = Clamp(p.conduct + VolunteerConduct);
            AddTeacher(s, Caretaker(s, inv.placeId), trust: VolunteerTrust);
            if (inv.placeId == PlaceCatalog.PlaceTeachersRoom) StaffRoomSystem.AddFamiliarity(s, StaffRoomCatalog.GainVolunteer);
            RoomItemSystem.ComputeRoomCondition(s);
            return o;
        }
    }
}
