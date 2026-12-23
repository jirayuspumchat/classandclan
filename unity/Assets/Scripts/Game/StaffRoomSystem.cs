using System;
using System.Collections.Generic;
using System.Linq;
using static ClassAndClan.Game.StaffRoomCatalog;

namespace ClassAndClan.Game
{
    /// <summary>โต๊ะครูหนึ่งตัวในห้องพักครู</summary>
    public sealed class StaffDesk
    {
        public Teacher Teacher;
        /// <summary>วิชาที่ครูคนนี้สอนผู้เล่น · -1 = ไม่ได้สอนผู้เล่น</summary>
        public int Subject = -1;
        public bool Homeroom, Present;
        /// <summary>อยู่โต๊ะทุกวัน: ครูประจำชั้นกับรองผู้อำนวยการฝ่ายวิชาการ</summary>
        public bool Always;
        /// <summary>ครูในระดับชั้นเดียวกันที่ไม่ได้สอนผู้เล่น</summary>
        public bool Other => Subject < 0 && !Always;
        /// <summary>วันถัดไปที่ครูอยู่โต๊ะ 0 จันทร์ 1 พุธ 2 ศุกร์</summary>
        public int NextDay;
    }

    /// <summary>ผลของการไปรับเอกสาร</summary>
    public sealed class PaperOutcome
    {
        public bool Ok, Approved;
        public PaperKind Kind;
        public int Subject = -1, Points;
    }

    /// <summary>
    /// ห้องพักครูและฝ่ายวิชาการ (docs/zone1-rooms.md ส่วนที่ 5 · ข้อตัดสินใจ 318):
    /// โต๊ะครูรายคนกับอารมณ์วันนี้ · ความคุ้นหน้าและสิทธิ์เข้าเขต · เอกสารฝ่ายวิชาการ · เรื่องที่ครูคุยกันและท่าทีของกลุ่มครู
    /// </summary>
    public static class StaffRoomSystem
    {
        const string Place = PlaceCatalog.PlaceTeachersRoom;

        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        static int Roll(GameState s, int a, int b)
        {
            unchecked
            {
                uint h = (uint)s.seed * 2654435761u ^ (uint)a * 40503u ^ (uint)b * 2246822519u ^ 0x5A17u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return (int)(h % 100u);
            }
        }

        public static StaffRoomState Get(GameState s)
        {
            if (s?.places == null || s.clock == null || s.world?.teachers == null) return null;
            var st = s.places.staff ??= new StaffRoomState();
            if (st.groupStanding == null || st.groupStanding.Length != 2) st.groupStanding = new int[2];
            if (st.axisLean == null || st.axisLean.Length != 3) st.axisLean = new int[3];
            if (st.papers.Count > 0) st.papers.RemoveAll(p => p == null || p.kind == 1);
            return st;
        }

        static RoomItemRuntime Item(GameState s, string id) => RoomItemSystem.EnsureOwn(s, Place)?.items.Find(x => x.id == id);
        static bool Out(GameState s, string id)
        {
            var x = Item(s, id);
            return x != null && x.condition < RoomItemSystem.DefOf(x).FaultBelow;
        }
        static bool Urgent(GameState s, string id)
        {
            var x = Item(s, id);
            return x != null && RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition);
        }
        static int Zone(GameState s, RoomSubZone zone) => LibrarySystem.ZoneLevel(s, zone);
        static Teacher Find(GameState s, int id) => s.world.teachers.Find(t => t != null && t.id == id);
        static bool ExamWeek(GameState s) => StudyPlan.IsExamReviewWeek(s);
        static int Term(GameState s) => StudyPlan.CurrentTermNumber(s);

        /// <summary>เรื่องที่เกิดระหว่างอยู่ในห้องเป็นคีย์ข้อความ: ครูถามว่ามาหาใคร · ได้ยินครูคุยกัน · อ่านแล้วล้าง</summary>
        public static List<string> TakeNotices(GameState s)
        {
            var list = Get(s)?.notices ?? new List<string>();
            if (s?.places?.staff != null) s.places.staff.notices = null;
            return list;
        }
        static void Note(StaffRoomState st, string key) => (st.notices ??= new List<string>()).Add(key);

        // ---------- โต๊ะครู ----------

        static bool Scheduled(GameState s, Teacher t, int turn)
            => Roll(s, t.id + 1, 7000 + turn / (GameCatalog.TermWeeks * School.SchoolProfile.TurnsPerWeek)) % 3 != turn % School.SchoolProfile.TurnsPerWeek;

        /// <summary>โต๊ะของครูทุกคนในระดับชั้นของผู้เล่น กับรองผู้อำนวยการฝ่ายวิชาการ (ข้อตัดสินใจ 324) · เรียงครูประจำชั้น รองผู้อำนวยการ ครูที่สอนผู้เล่น แล้วครูคนอื่นในชั้น</summary>
        public static List<StaffDesk> Desks(GameState s)
        {
            var list = new List<StaffDesk>();
            var st = Get(s);
            if (st == null) return list;
            int turn = s.clock.Turn;
            void Add(Teacher t, int subject, bool homeroom, bool always)
            {
                if (t == null || list.Exists(d => d.Teacher.id == t.id)) return;
                bool noted = st.notes.Exists(n => n.teacherId == t.id && n.at == turn);
                int next = turn + 1;
                while (!always && !Scheduled(s, t, next)) next++;
                list.Add(new StaffDesk
                {
                    Teacher = t, Subject = subject, Homeroom = homeroom, Always = always,
                    Present = always || noted || Scheduled(s, t, turn), NextDay = next % School.SchoolProfile.TurnsPerWeek,
                });
            }
            var homeroomTeacher = PlaceSystem.FindHomeroomTeacher(s, out _);
            if (homeroomTeacher != null) Add(homeroomTeacher, PlaceSystem.ResolveTeacherSubject(s, homeroomTeacher), true, true);
            Add(CommonRoomSystem.Caretaker(s, Place), -1, false, true);
            for (int i = 0; i < GameCatalog.Subjects.Length; i++) Add(StudyPlan.TeacherOf(s, GameCatalog.Subjects[i]), i, false, false);
            int grade = PlaceSystem.SafeMyRoom(s)?.grade ?? 0;
            if (grade > 0)
            {
                // ครูผู้ดูแลห้องสมุดกับแล็บประจำอยู่ที่ห้องของตัวเอง
                int library = CommonRoomSystem.Caretaker(s, PlaceCatalog.PlaceLibrary)?.id ?? -1, lab = CommonRoomSystem.Caretaker(s, PlaceCatalog.PlaceLab)?.id ?? -1;
                foreach (var t in s.world.teachers)
                    if (t != null && t.role == "subject" && t.grade == grade && t.id != library && t.id != lab) Add(t, -1, false, false);
            }

            // ห้องร้อนหรือไฟเสีย ครูออกไปทำงานที่อื่นหนึ่งคน
            if (Zone(s, RoomSubZone.TrSystems) < 0)
            {
                var leaves = list.Where(d => d.Present && !d.Always && !Noted(s, d.Teacher)).ToList();
                if (leaves.Count > 0) leaves[Roll(s, turn, 41) % leaves.Count].Present = false;
            }
            return list;
        }

        public static bool Noted(GameState s, Teacher t) => Get(s)?.notes.Exists(n => n.teacherId == t.id && n.at >= s.clock.Turn) ?? false;

        /// <summary>อ่านกระดานตารางสอนได้อยู่ จึงรู้ว่าครูกลับมาวันไหน</summary>
        public static bool ScheduleReadable(GameState s) => !Urgent(s, "tr_schedule");

        public static StaffMood Mood(GameState s, Teacher t)
        {
            var st = Get(s);
            if (st == null || t == null) return StaffMood.Normal;
            int desks = Zone(s, RoomSubZone.TrDesks), lounge = Zone(s, RoomSubZone.TrLounge), turn = s.clock.Turn;
            bool soothed = st.soothed.Exists(m => m.teacherId == t.id && m.at < turn);
            int cross = soothed ? 0 : CrossChance + (lounge < 0 ? ZoneMood : 0);
            int busy = (ExamWeek(s) ? BusyExam : BusyChance) + (desks < 0 ? ZoneMood : 0) + (Urgent(s, "tr_homework_piles") ? PileBusy : 0);
            int good = GoodChance + (desks > 0 ? ZoneMood : 0) + (lounge > 0 ? ZoneMood : 0) + (soothed ? SoothedGood : 0);
            int roll = Roll(s, turn, 500 + t.id);
            return roll < cross ? StaffMood.Cross : roll < cross + busy ? StaffMood.Busy : roll < cross + busy + good ? StaffMood.Good : StaffMood.Normal;
        }

        /// <summary>งานที่ครูคนนี้ฝากให้ช่วยวันนี้ เปลี่ยนตามวันและของที่ยังใช้ได้</summary>
        public static string Errand(GameState s, Teacher t)
        {
            var open = Errands.Where(e => e != "copy" || (!Out(s, "tr_copier") && !Out(s, "tr_paper"))).Where(e => e != "file" || !Out(s, "tr_file_cabinets")).ToList();
            return open[Roll(s, s.clock.Turn, 900 + (t?.id ?? 0)) % open.Count];
        }

        public static int HelpEnergyDelta(GameState s) => -Zone(s, RoomSubZone.TrOffice);

        /// <summary>เหตุผลที่ครูคนนี้ยังทำด้วยไม่ได้ตอนนี้ · null = ได้</summary>
        public static string ActBlocker(GameState s, string actionId, Teacher t)
            => actionId == PlaceCatalog.ActTeachersClinic && Mood(s, t) == StaffMood.Busy ? "game.staff.why.busy" : null;

        /// <summary>หลังทำกิจกรรมกับครู: ผลของอารมณ์ ความคุ้นหน้า และอาจได้ยินครูคุยกัน · คืนค่าที่เพิ่มจากอารมณ์ (สนิท, นับถือ)</summary>
        internal static (int close, int respect) AfterTeacherAct(GameState s, string actionId, Teacher t)
        {
            var st = Get(s);
            if (st == null || t == null) return (0, 0);
            var mood = Mood(s, t);
            var rel = PeopleSystem.FindOrCreateTeacherRelation(s, t);
            int close = rel.close, respect = rel.respect;
            if (mood == StaffMood.Good) SocialSystem.AddClose(rel, 1);
            if (actionId == PlaceCatalog.ActTeachersHelp)
            {
                st.helpTurn = s.clock.Turn;
                AddFamiliarity(s, GainHelp);
                if (mood == StaffMood.Busy) CommonRoomSystem.AddTeacher(s, t, respect: 1);
                if (mood == StaffMood.Cross)
                {
                    st.soothed.RemoveAll(m => m.teacherId == t.id);
                    st.soothed.Add(new StaffMark { teacherId = t.id, at = s.clock.Turn });
                }
                string errand = Errand(s, t);
                if (errand == "copy") Wear(s, "tr_paper", 3);
                else if (errand == "count") Care(s, "tr_homework_piles", 6);
                else if (errand == "file") Care(s, "tr_file_cabinets", 4);
            }
            AfterAct(s);
            return (rel.close - close, rel.respect - respect);
        }

        static void Wear(GameState s, string itemId, int amount)
        {
            var x = Item(s, itemId);
            var wear = x == null ? null : RoomDamageCatalog.CausesOf(itemId).FirstOrDefault(k => k.IsWear);
            if (wear != null) RoomItemSystem.AddDamage(x, wear.Id, amount, turn: s.clock.Turn);
            RoomItemSystem.ComputeRoomCondition(s, Place);
        }

        static void Care(GameState s, string itemId, int amount)
        {
            var x = Item(s, itemId);
            var worst = x?.causes?.OrderByDescending(k => k.damage).FirstOrDefault();
            if (worst != null) RoomItemSystem.Restore(x, worst.id, amount);
            RoomItemSystem.ComputeRoomCondition(s, Place);
        }

        // ---------- ครูไม่อยู่ที่โต๊ะ ----------

        public static string NoteBlocker(GameState s, Teacher t) => Get(s) == null || t == null ? "game.room.why.none" : Noted(s, t) ? "game.staff.why.noted" : null;

        /// <summary>วางโน้ตนัด ครูอยู่ที่โต๊ะแน่นอนในวันถัดไป</summary>
        public static bool LeaveNote(GameState s, Teacher t)
        {
            if (NoteBlocker(s, t) != null) return false;
            Get(s).notes.Add(new StaffMark { teacherId = t.id, at = s.clock.Turn + 1 });
            AfterAct(s);
            return true;
        }

        /// <summary>ของฝากที่เหมาะกับครูคนนี้สัปดาห์นี้ 0 ขนมปัง · 1 ชาเย็น · 2 ผลไม้</summary>
        public static int GiftOf(GameState s, Teacher t) => Roll(s, s.clock.week, 1300 + t.id) % GiftPrices.Length;

        public static string GiftBlocker(GameState s, Teacher t)
        {
            var st = Get(s);
            if (st == null || t == null) return "game.room.why.none";
            if (st.gifts.Exists(g => g.teacherId == t.id && g.at == s.clock.week)) return "game.staff.why.gifted";
            return s.player.money < GiftPrices[GiftOf(s, t)] ? "game.room.why.money" : null;
        }

        /// <summary>วางของฝากบนโต๊ะ คืนความสนิทที่เพิ่มจริง · -1 = วางไม่ได้</summary>
        public static int LeaveGift(GameState s, Teacher t)
        {
            if (GiftBlocker(s, t) != null) return -1;
            s.player.money -= GiftPrices[GiftOf(s, t)];
            Get(s).gifts.Add(new StaffMark { teacherId = t.id, at = s.clock.week });
            var rel = PeopleSystem.FindOrCreateTeacherRelation(s, t);
            int before = rel.close;
            SocialSystem.AddClose(rel, 1);
            AfterAct(s);
            return rel.close - before;
        }

        // ---------- ความคุ้นหน้าและสิทธิ์เข้าเขต ----------

        /// <summary>0 ต้องมีธุระ · 1 คุ้นหน้า · 2 เข้าออกได้ · ความประพฤติต่ำกว่า 40 อยู่ได้แค่ 0</summary>
        public static int Level(GameState s)
        {
            var st = Get(s);
            if (st == null || s.player.conduct < MinConduct) return 0;
            return st.familiarity >= FreeAt ? 2 : st.familiarity >= FamiliarAt ? 1 : 0;
        }

        /// <summary>เพิ่มได้ไม่เกิน 10 ต่อสัปดาห์ · ลดไม่จำกัด</summary>
        public static void AddFamiliarity(GameState s, int amount)
        {
            var st = Get(s);
            if (st == null) return;
            if (amount > 0)
            {
                if (st.gainWeek != s.clock.week) { st.gainWeek = s.clock.week; st.gained = 0; }
                amount = Math.Min(amount, WeeklyGain - st.gained);
                st.gained += amount;
            }
            st.familiarity = Clamp(st.familiarity + amount);
        }

        /// <summary>เหตุผลที่ยังแตะของชิ้นนี้ไม่ได้ · null = แตะได้</summary>
        public static string ItemLock(GameState s, string itemId)
        {
            if (itemId == "tr_records") return "game.staff.why.records";
            if (itemId == "tr_exam_safe") return "game.staff.why.safe";
            var x = Item(s, itemId);
            if (x == null) return null;
            int need = LevelOf(RoomItemSystem.DefOf(x).SubZone);
            if (Level(s) >= need) return null;
            return s.player.conduct < MinConduct ? "game.staff.why.conduct" : "game.staff.why.level" + need;
        }

        /// <summary>มีธุระในห้องนี้: งานหรืองานแก้กับครูที่อยู่ · เอกสาร · นัดไว้ · เพิ่งช่วยงานครู · มีผลการเรียนที่ต้องแก้</summary>
        public static bool HasBusiness(GameState s)
        {
            var st = Get(s);
            if (st == null) return false;
            int turn = s.clock.Turn;
            if (st.papers.Count > 0 || st.helpTurn == turn || st.notes.Exists(n => n.at == turn)) return true;
            var here = Desks(s).Where(d => d.Present).ToList();
            if (s.study?.tasks != null && s.study.tasks.Exists(t => t != null && !t.waitingGrade && here.Exists(d => d.Subject == t.subject))) return true;
            return StudyPlan.OutstandingRemedials(s).Count > 0;
        }

        /// <summary>ใช้ของในห้องทั้งที่ไม่มีธุระ: สัปดาห์แรกครั้งเดียวไม่เป็นไร ครั้งต่อไปครูถามว่ามาหาใคร</summary>
        internal static void OnUseItem(GameState s)
        {
            var st = Get(s);
            if (st == null) return;
            if (Level(s) == 0 && st.idleTurn != s.clock.Turn && !HasBusiness(s))
            {
                st.idleTurn = s.clock.Turn;
                if (st.idleWeek != s.clock.week) { st.idleWeek = s.clock.week; st.idleVisits = 0; }
                if (++st.idleVisits > IdleFree)
                {
                    AddFamiliarity(s, -LoseIdle);
                    st.askedTurn = s.clock.Turn;
                    Note(st, "game.staff.note.asked");
                }
            }
            AfterAct(s);
        }

        /// <summary>การกระทำเสี่ยงในห้องพักครู ครูที่อยู่ในห้องเห็นแล้วเตือนทันที ไม่มีขั้นขอร้องหรือติดสินบน</summary>
        internal static void OnRisky(GameState s, RiskOutcome o, string itemId, int severity, int seenChance, int roll)
        {
            var st = Get(s);
            var here = st == null ? null : Desks(s).Where(d => d.Present).ToList();
            if (here == null || here.Count == 0) return;
            bool locked = ItemLock(s, itemId) != null;
            if (roll >= Math.Min(95, seenChance + (locked ? 25 : 0))) return;
            o.CaughtBy = here[Roll(s, s.clock.Turn, 77) % here.Count].Teacher;
            var p = s.player;
            int conduct = p.conduct, suspicion = p.suspicion;
            p.conduct = Clamp(p.conduct - Penalty(s, 2 * severity));
            HostilitySystem.AddSuspicion(s, 3 * severity, null);
            if (locked) AddFamiliarity(s, -LoseTouch);
            if (o.Damaged)
            {
                o.Paid = Math.Min(p.money, RoomRiskSystem.CostOf(o.CauseId));
                p.money -= o.Paid;
                CommonRoomSystem.AddBudget(RoomItemSystem.EnsureOwn(s, Place), o.Paid);
            }
            o.ConductDelta = p.conduct - conduct;
            o.SuspicionDelta = p.suspicion - suspicion;
        }

        // ---------- เอกสารฝ่ายวิชาการ ----------

        public static bool Ready(GameState s, StaffPaper p) => s.clock.Turn >= p.readyTurn;

        /// <summary>จำนวนวันเรียนที่ต้องรอ</summary>
        public static int Wait(GameState s, PaperKind kind)
            => Math.Max(1, (kind == PaperKind.Recheck ? 2 : 1) + (ExamWeek(s) ? 1 : 0) - Zone(s, RoomSubZone.TrCounter)
                + (Out(s, "tr_stamp") ? 1 : 0) + (Out(s, "tr_grade_pc") ? 1 : 0));

        public static int PaperEnergy(GameState s, PaperKind kind)
            => (kind == PaperKind.Cert ? 0 : kind == PaperKind.Recheck ? 1 : 2) + (Out(s, "tr_form_rack") ? 1 : 0);

        static int DueTurn(StudyTask t) => (t.dueWeek - 1) * School.SchoolProfile.TurnsPerWeek + t.dueDay;

        /// <summary>ครูประจำวิชานี้สนิทกับคุณพอที่จะเซ็นเลื่อนส่งให้ทันที</summary>
        public static bool SignsNow(GameState s, StudyTask t)
        {
            var teacher = t == null ? null : StudyPlan.TeacherOf(s, GameCatalog.Subjects[t.subject]);
            return teacher != null && StudyPlan.TeacherBondLevel(PeopleSystem.FindTeacherRelation(s, teacher.id)) >= 3;
        }

        /// <summary>โครงงานที่ยังขอเลื่อนส่งได้ · เลยกำหนดแล้วขอได้เฉพาะครูที่สนิท</summary>
        public static List<StudyTask> Extendable(GameState s)
            => s?.study?.tasks == null ? new List<StudyTask>() : s.study.tasks.Where(t => t != null && t.kind == StudyPlan.KindProject && !t.waitingGrade
                && !t.graceExtended && (!t.overdue || SignsNow(s, t)) && !Get(s).papers.Exists(p => p.kind == (int)PaperKind.Extend && p.target == t.id)).ToList();

        /// <summary>วิชาที่ขอดูคะแนนสอบได้: ภายใน 2 สัปดาห์หลังรู้ผล</summary>
        public static bool CanRecheck(GameState s)
            => Get(s) is { } st && st.examTurn >= 0 && s.clock.Turn - st.examTurn <= RecheckWindow;

        /// <summary>คะแนนสอบครั้งล่าสุดของวิชานี้ (เต็ม 20) · -1 = ปิดเทอมไปแล้ว เหลือแต่คะแนนรวมในสมุดพก</summary>
        public static int ExamScore(GameState s, int subject)
        {
            var st = Get(s);
            if (!CanRecheck(s) || st.examTerm != Term(s) || s.study.reports.Exists(r => r != null && r.term == st.examTerm)) return -1;
            return (st.examKind == StudyPlan.ExamFinal ? s.study.finalScore : s.study.midtermScore)[subject];
        }

        /// <summary>เหตุผลที่ยื่นเรื่องนี้ไม่ได้ · target = งานโครงงานสำหรับคำร้องเลื่อนส่ง</summary>
        public static string PaperBlocker(GameState s, PaperKind kind, StudyTask target = null)
        {
            var st = Get(s);
            if (st == null || s.player == null || s.study == null) return "game.room.why.none";
            int term = Term(s);
            switch (kind)
            {
                case PaperKind.Cert:
                    if (st.certTerm == term) return "game.staff.why.cert_once";
                    if ((s.study.reports?.Count ?? 0) == 0) return "game.staff.why.no_report";
                    break;
                case PaperKind.Extend:
                    var open = Extendable(s);
                    if (open.Count == 0) return "game.staff.why.no_project";
                    if (s.player.conduct < ExtendConduct && !(target != null ? SignsNow(s, target) : open.Exists(t => SignsNow(s, t)))) return "game.staff.why.conduct60";
                    if (target != null)
                    {
                        var teacher = StudyPlan.TeacherOf(s, GameCatalog.Subjects[target.subject]);
                        var rel = teacher == null ? null : PeopleSystem.FindTeacherRelation(s, teacher.id);
                        if (rel != null && rel.graceUsedTerm == term) return "game.staff.why.extended";
                        if (SignsNow(s, target)) return s.player.energy < PaperEnergy(s, kind) ? "game.room.why.energy" : null;
                        if (DueTurn(target) < s.clock.Turn + Wait(s, kind)) return "game.staff.why.too_late";
                    }
                    break;
                default:
                    if (!CanRecheck(s)) return "game.staff.why.no_exam";
                    if (st.recheckTerm == term) return "game.staff.why.recheck_once";
                    break;
            }
            if (st.papers.Count >= PaperLimit && !(kind == PaperKind.Extend && target == null && Extendable(s).Exists(t => SignsNow(s, t)))) return "game.staff.why.two";
            if (s.player.energy < PaperEnergy(s, kind)) return "game.room.why.energy";
            return s.player.money < PaperMoney(kind) ? "game.room.why.money" : null;
        }

        /// <summary>ครูที่สนิทเซ็นเลื่อนส่งให้ทันที ไม่ต้องรอและผ่านแน่นอน</summary>
        public static bool ExtendNow(GameState s, StudyTask task)
        {
            if (task == null || !SignsNow(s, task) || !Extendable(s).Contains(task) || PaperBlocker(s, PaperKind.Extend, task) != null) return false;
            int cost = PaperEnergy(s, PaperKind.Extend);
            if (!StudyPlan.TryAskTeacherGrace(s, task.id).Ok) return false;
            s.player.energy -= cost;
            Wear(s, "tr_form_rack", 2);
            Wear(s, "tr_stamp", 1);
            AfterAct(s);
            return true;
        }

        /// <summary>ยื่นเรื่อง · subject = วิชา · target = รหัสงาน (เลื่อนส่ง)</summary>
        public static StaffPaper File(GameState s, PaperKind kind, int subject = -1, int target = -1)
        {
            var task = kind == PaperKind.Extend ? Extendable(s).Find(t => t.id == target) : null;
            if ((kind == PaperKind.Extend && (task == null || SignsNow(s, task))) || PaperBlocker(s, kind, task) != null) return null;
            var st = Get(s);
            int term = Term(s), turn = s.clock.Turn;
            s.player.energy -= PaperEnergy(s, kind);
            s.player.money -= PaperMoney(kind);
            var paper = new StaffPaper { kind = (int)kind, filedTurn = turn, readyTurn = turn + Wait(s, kind), term = term, subject = subject, target = target };
            if (kind == PaperKind.Cert) st.certTerm = term;
            if (kind == PaperKind.Recheck)
            {
                st.recheckTerm = term;
                paper.target = st.examKind;
                paper.term = st.examTerm;
            }
            st.papers.Add(paper);
            Wear(s, "tr_form_rack", 2);
            Wear(s, "tr_stamp", 1);
            AfterAct(s);
            return paper;
        }

        /// <summary>โอกาสอนุมัติคำร้องเลื่อนส่ง ตามความประพฤติ อารมณ์ครูวันนี้ และท่าทีของกลุ่มหัวก้าวหน้า</summary>
        public static int ExtendChance(GameState s, Teacher t)
        {
            var mood = Mood(s, t);
            return Clamp(ExtendBase + (s.player.conduct - ExtendConduct) / 2 + (mood == StaffMood.Good ? 10 : mood == StaffMood.Cross ? -15 : 0)
                + (Standing(s, 1) >= StandingAt ? GroupPetition : Standing(s, 1) <= -StandingAt ? -GroupPetition : 0), 10, 95);
        }

        public static PaperOutcome PickUp(GameState s, StaffPaper paper)
        {
            var o = new PaperOutcome();
            var st = Get(s);
            if (st == null || paper == null || !st.papers.Contains(paper) || !Ready(s, paper)) return o;
            st.papers.Remove(paper);
            o.Ok = o.Approved = true;
            o.Kind = (PaperKind)paper.kind;
            o.Subject = paper.subject;
            int roll = Roll(s, paper.filedTurn, 1700 + paper.kind * 10 + paper.subject);
            switch (o.Kind)
            {
                case PaperKind.Cert:
                    st.certHeldTerm = Term(s);
                    st.certGrade = StudyPlan.CurrentGrade(s);
                    break;
                case PaperKind.Extend:
                    var teacher = StudyPlan.TeacherOf(s, GameCatalog.Subjects[paper.subject]);
                    o.Approved = roll < ExtendChance(s, teacher) && StudyPlan.ExtendProject(s, paper.target, teacher);
                    break;
                default:
                    o.Approved = roll < RecheckChance && StudyPlan.AddExamPoints(s, paper.target, paper.term, paper.subject, RecheckPoints);
                    o.Points = o.Approved ? RecheckPoints : 0;
                    break;
            }
            AfterAct(s);
            return o;
        }

        /// <summary>เรียกเมื่อรู้คะแนนสอบ</summary>
        public static void OnExamDone(GameState s, int kind)
        {
            var st = Get(s);
            if (st == null) return;
            st.examTurn = s.clock.Turn;
            st.examKind = kind;
            st.examTerm = Term(s);
        }

        /// <summary>ใบรับรองผลการศึกษาของ ม.6 ที่ใช้ยื่นทุนมหาวิทยาลัยได้</summary>
        public static bool HasUniCert(GameState s) => s?.places?.staff is { } st && st.certHeldTerm > 0 && st.certGrade == GameCatalog.Grades;

        // ---------- ทุนเรียนดีของโรงเรียน ----------

        public static bool HoldsCert(GameState s) => Get(s) is { } st && st.certHeldTerm == Term(s);

        public static string ScholarBlocker(GameState s)
        {
            var st = Get(s);
            if (st == null || !HoldsCert(s)) return "game.staff.why.need_cert";
            if (st.scholarTerm == Term(s)) return "game.staff.why.scholar_once";
            if (StudyPlan.CurrentGpaxX100(s) < ScholarGpaX100) return "game.staff.why.gpa";
            return s.player.conduct < ScholarConduct ? "game.staff.why.conduct80" : null;
        }

        public static bool ApplyScholar(GameState s)
        {
            if (ScholarBlocker(s) != null) return false;
            Get(s).scholarTerm = Term(s);
            s.player.money += ScholarMoney;
            TurnEngine.AddFeed(s, "GraduationCap", "game.staff.feed.scholar", "n:" + ScholarMoney);
            AfterAct(s);
            return true;
        }

        // ---------- เรื่องที่ครูคุยกัน ----------

        public static StaffTopic TopicNow(GameState s) => Get(s) is { } st && st.heard && st.topicWeek == s.clock.week ? Topic(st.topicId) : null;
        public static bool TopicDone(GameState s) => Get(s)?.topicDone ?? false;
        public static int HearChance(GameState s) => Zone(s, RoomSubZone.TrWaiting) switch { > 0 => HearGood, < 0 => HearPoor, _ => HearNormal };

        /// <summary>ท่าทีของกลุ่มครูต่อผู้เล่น 0 กลุ่มอนุรักษ์ · 1 กลุ่มหัวก้าวหน้า</summary>
        public static int Standing(GameState s, int group) => s?.places?.staff?.groupStanding is { Length: 2 } g ? g[group] : 0;

        /// <summary>ฝั่งของครูในแกนนี้ 0 ฝั่งอนุรักษ์ · 1 ฝั่งหัวก้าวหน้า · -1 ยังไม่เลือกข้าง</summary>
        public static int Side(Teacher t, int axis)
        {
            int v = axis == 0 ? t.liberty : axis == 1 ? t.activity : t.equality;
            return v >= StanceFrom ? 1 : v <= -StanceFrom ? 0 : -1;
        }

        public static bool Knows(GameState s, Teacher t, int axis) => t != null && (s?.places?.staff?.known?.Contains(t.id + ":" + axis) ?? false);
        static void Learn(StaffRoomState st, Teacher t, int axis)
        {
            string key = t.id + ":" + axis;
            if (!st.known.Contains(key)) st.known.Add(key);
        }

        /// <summary>ทำอะไรในห้องพักครูแล้ว อาจได้ยินเรื่องประจำสัปดาห์ (วันละครั้ง)</summary>
        internal static void AfterAct(GameState s)
        {
            var st = Get(s);
            EnsureTopic(s, st);
            if (st.heard || st.hearTurn == s.clock.Turn) return;
            st.hearTurn = s.clock.Turn;
            if (Roll(s, s.clock.Turn, 2100) >= HearChance(s)) return;
            st.heard = true;
            Note(st, "game.staff.note.heard");
        }

        static void EnsureTopic(GameState s, StaffRoomState st)
        {
            if (st.topicWeek == s.clock.week || Topics.Count == 0) return;
            int pick = Roll(s, s.clock.week, 2300) % Topics.Count;
            if (Topics[pick].Id == st.topicId) pick = (pick + 1) % Topics.Count;
            st.topicId = Topics[pick].Id;
            st.topicWeek = s.clock.week;
            st.topicDone = false;
            st.heard = Level(s) >= 2;
        }

        /// <summary>เลือกทำอย่างหนึ่งกับเรื่องประจำสัปดาห์ · Ask ต้องระบุครู · Support ระบุฝั่ง 0 หรือ 1 · คืน true = เล่าให้เพื่อนฟังแล้วครูรู้</summary>
        public static bool Choose(GameState s, TopicChoice choice, Teacher t = null, int side = 0)
        {
            var topic = TopicNow(s);
            var st = Get(s);
            if (topic == null || st.topicDone || (choice == TopicChoice.Ask && t == null)) return false;
            st.topicDone = true;
            switch (choice)
            {
                case TopicChoice.Listen:
                    foreach (var d in Desks(s).Where(d => d.Present)) Learn(st, d.Teacher, topic.Axis);
                    return false;
                case TopicChoice.Ask:
                    Learn(st, t, topic.Axis);
                    CommonRoomSystem.AddTeacher(s, t, respect: AskRespect);
                    return false;
                case TopicChoice.Support:
                    st.groupStanding[side] = Clamp(st.groupStanding[side] + StandingUp, -100);
                    st.groupStanding[1 - side] = Clamp(st.groupStanding[1 - side] - StandingDown, -100);
                    st.axisLean[topic.Axis] = Clamp(st.axisLean[topic.Axis] + (side == 1 ? LeanStep : -LeanStep), -100);
                    return false;
                default:
                    s.player.recognition = Clamp(s.player.recognition + TellFame);
                    if (Roll(s, s.clock.Turn, 2500) >= TellCaught) return false;
                    AddFamiliarity(s, -LoseGossip);
                    return true;
            }
        }

        /// <summary>
        /// ความประพฤติที่จะโดนหักจริงเมื่อครูเตือน: กลุ่มอนุรักษ์เอ็นดูผู้เล่น ครั้งแรกของสัปดาห์เป็นแค่คำเตือน
        /// กลุ่มอนุรักษ์ไม่ชอบผู้เล่น เป็นที่สงสัยเพิ่มอีก 1 · ไม่ใช้กับผลสอบสวนคดี
        /// </summary>
        public static int Penalty(GameState s, int loss)
        {
            int standing = Standing(s, 0);
            if (loss <= 0 || s?.clock == null) return loss;
            if (standing <= -StandingAt) HostilitySystem.AddSuspicion(s, 1, null);
            if (standing < StandingAt || s.places.staff.forgivenWeek == s.clock.week) return loss;
            s.places.staff.forgivenWeek = s.clock.week;
            TurnEngine.AddFeed(s, "Shield", "game.staff.feed.forgiven");
            return 0;
        }

        // ---------- เวลาเดิน ----------

        internal static void OnTurnStart(GameState s)
        {
            var st = Get(s);
            if (st == null) return;
            int turn = s.clock.Turn;
            st.notes.RemoveAll(n => n.at < turn);
            st.gifts.RemoveAll(g => g.at < s.clock.week);
            st.soothed.RemoveAll(m => m.at < turn - School.SchoolProfile.TurnsPerWeek);
            foreach (var p in st.papers.Where(p => Ready(s, p) && !p.announced))
            {
                p.announced = true;
                TurnEngine.AddFeed(s, "ExamPaper", "game.staff.feed.ready", "k:game.staff.paper." + (PaperKind)p.kind);
            }
            foreach (var p in st.papers.Where(p => turn > p.readyTurn + PaperKeep).ToList())
            {
                st.papers.Remove(p);
                TurnEngine.AddFeed(s, "BookWarn", "game.staff.feed.expired", "k:game.staff.paper." + (PaperKind)p.kind);
            }
            if (s.clock.day == 0)
                for (int g = 0; g < 2; g++)
                    st.groupStanding[g] -= Math.Sign(st.groupStanding[g]) * Math.Min(StandingFade, Math.Abs(st.groupStanding[g]));
            var homeroom = PlaceSystem.FindHomeroomTeacher(s, out _);
            if (!st.homeroomBonus && homeroom != null && StudyPlan.TeacherBondLevel(PeopleSystem.FindTeacherRelation(s, homeroom.id)) >= 3)
            {
                st.homeroomBonus = true;
                st.familiarity = Clamp(st.familiarity + GainHomeroom);
            }
            EnsureTopic(s, st);
        }
    }
}
