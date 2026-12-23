using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>เวรห้องเรียนของผู้เล่น (ClassDutySystem) เซฟเก่าไม่มี สร้างเมื่อใช้ครั้งแรก</summary>
    [Serializable]
    public class ClassDutyState
    {
        /// <summary>ปีการศึกษาที่เลือกวันไปแล้ว (0 = ยังไม่เคย) และวันเวร 0 จันทร์ · 1 พุธ · 2 ศุกร์</summary>
        public int pickedYear, day = -1;
        /// <summary>เลือกไม่ทันเวลา เพื่อนลงชื่อให้</summary>
        public bool random;
        public List<int> crew = new List<int>();
        /// <summary>งานที่ทำแล้วในวันเวรล่าสุด · taskTurn เก็บเป็น turn + 1</summary>
        public int taskTurn;
        public List<string> tasks = new List<string>();
        public List<int> partners = new List<int>();
        public bool finished;
        /// <summary>ทำเวรครบติดกันกี่ครั้ง และไม่ทำเลยติดกันกี่ครั้ง</summary>
        public int streak, missed;
        /// <summary>เหตุการณ์ตอนทำเวร (DutyEventSystem) อยู่ข้ามปี</summary>
        public DutyEventState events = new DutyEventState();
    }

    public sealed class DutyTaskDef
    {
        public string Id;
        public int Energy;
        public string[] Items;
    }

    public sealed class DutyOutcome
    {
        public bool Ok, Finished, Praised;
        public int MateClose, ConditionDelta, FundDelta, FoundClose;
        /// <summary>ของที่เจอตอนทำเวร: "" · bottles · coin · pen</summary>
        public string Found = "";
        public Student FoundOwner;
        /// <summary>เพื่อนที่สัญญาไว้มาทำงานให้หนึ่งอย่าง</summary>
        public Student Helper;
        public string HelperTask = "";
        /// <summary>เหตุการณ์ที่เกิดระหว่างทำงานนี้ รอผู้เล่นตอบ (null = ไม่มี)</summary>
        public DutyEventDef Event;
    }

    /// <summary>
    /// เวรห้องเรียน (ข้อตัดสินใจ 326 · docs/classroom-items.md ส่วนที่ 6.1)
    /// วันจันทร์แรกของปีการศึกษาเลือกวันเวรภายใน 5 วินาที เลือกไม่ทันสุ่มให้
    /// วันเวรของผู้เล่น: ทำงานเวร 3 จาก 5 อย่างกับเพื่อนร่วมเวร และดูแลสิ่งของในห้องได้มากกว่าวันปกติ
    /// </summary>
    public static class ClassDutySystem
    {
        public const int PickSeconds = 5, Days = 3, CrewSize = 4, TasksNeeded = 3;
        public const int ExtraInteractions = 2, CareMultiplier = 2;
        const int YearWeeks = GameCatalog.TermWeeks * 2;
        const int PlayerRestore = 14, CrewRestore = 6, PraiseEvery = 4;
        const int FirstClose = 2, AgainClose = 1, CrewMissClose = -2, FoundChance = 40;

        public static readonly IReadOnlyList<DutyTaskDef> Tasks = new[]
        {
            new DutyTaskDef { Id = "board", Energy = 2, Items = new[] { "board", "board_eraser" } },
            new DutyTaskDef { Id = "floor", Energy = 3, Items = new[] { "room_floor", "doormat" } },
            new DutyTaskDef { Id = "desks", Energy = 2, Items = new[] { "desk_drawers", "homework_tray", "teacher_desk" } },
            new DutyTaskDef { Id = "trash", Energy = 2, Items = new[] { "trash_bin", "recycle_bin" } },
            new DutyTaskDef { Id = "tools", Energy = 2, Items = new[] { "brooms", "floor_mop", "bucket_rag", "dustpan" } },
        };

        public static ClassDutyState Get(GameState s)
        {
            if (s?.places == null) return null;
            var d = s.places.duty ??= new ClassDutyState();
            d.crew ??= new List<int>();
            d.tasks ??= new List<string>();
            d.partners ??= new List<int>();
            return d;
        }

        public static int YearOf(GameState s) => (s.clock.week - 1) / YearWeeks + 1;

        /// <summary>ปีนี้มีเวรให้ทำไหม: จบเกมแล้ว หรือ ม.6 ช่วงรอจบ ไม่มีเวร</summary>
        static bool Active(GameState s)
            => s?.player != null && s.clock != null && s.world != null && s.world.playerRoom >= 0
                && !s.player.ended && !(s.study?.graduated ?? false) && !TurnEngine.SeniorBreak(s);

        /// <summary>เลือกวันของปีนี้แล้ว</summary>
        public static bool Picked(GameState s)
        {
            var d = Get(s);
            return d != null && s.clock != null && d.pickedYear == YearOf(s) && d.day >= 0 && d.day < Days;
        }

        /// <summary>ต้องเลือกวันเวรตอนนี้ · ยังเลื่อนชั้นไม่เสร็จให้รอก่อน เพราะห้องกับเพื่อนร่วมห้องยังเป็นของปีเก่า</summary>
        public static bool NeedsPick(GameState s)
            => Active(s) && Get(s) != null && !Picked(s)
                && !(s.study?.pendingPromotion is { active: true }) && !(s.study?.clearance is { active: true });

        public static bool IsToday(GameState s) => Active(s) && Picked(s) && s.clock.day == Get(s).day;

        /// <summary>เพื่อนที่ลงชื่อเวรวันนั้นไว้แล้ว · seed และปีเดียวกันได้รายชื่อเดิมเสมอ</summary>
        public static List<Student> CrewFor(GameState s, int day)
        {
            var pool = SocialSystem.ActiveClassmates(s).OrderBy(z => z.id).ToList();
            var rng = new Random(unchecked(s.seed * 131 + YearOf(s) * 9176 + 17));
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            return pool.Skip(day * CrewSize).Take(CrewSize).ToList();
        }

        /// <summary>เพื่อนร่วมเวรของผู้เล่นที่ยังอยู่ห้องเดียวกัน</summary>
        public static List<Student> Crew(GameState s)
        {
            var d = Get(s);
            return d == null ? new List<Student>() : SocialSystem.ActiveClassmates(s).Where(z => d.crew.Contains(z.id)).ToList();
        }

        public static bool Pick(GameState s, int day, bool random = false)
        {
            if (!NeedsPick(s) || day < 0 || day >= Days) return false;
            var crew = CrewFor(s, day);
            var events = DutyEventSystem.Get(s);
            s.places.duty = new ClassDutyState { events = events, pickedYear = YearOf(s), day = day, random = random, crew = crew.Select(z => z.id).ToList() };
            return true;
        }

        /// <summary>เลือกไม่ทัน: สุ่มวันให้ ไม่ว่าจะแตะวันไหนค้างไว้</summary>
        public static int PickRandom(GameState s, Random rng = null)
        {
            int day = (rng ?? new Random()).Next(Days);
            return Pick(s, day, true) ? day : -1;
        }

        // ---------- วันเวร ----------

        /// <summary>งานของวันนี้ ขึ้นวันใหม่เริ่มนับใหม่</summary>
        static ClassDutyState Today(GameState s)
        {
            var d = Get(s);
            int stamp = s.clock.Turn + 1;
            if (d.taskTurn == stamp) return d;
            d.taskTurn = stamp;
            d.tasks.Clear();
            d.partners.Clear();
            d.finished = false;
            return d;
        }

        public static int DoneCount(GameState s) => IsToday(s) ? Today(s).tasks.Count : 0;
        public static bool Finished(GameState s) => IsToday(s) && Today(s).finished;
        public static bool Done(GameState s, string taskId) => IsToday(s) && (Today(s).finished || Today(s).tasks.Contains(taskId));

        /// <summary>สิทธิ์ดูแลสิ่งของที่เพิ่มในวันเวร ใช้ในห้องของผู้เล่นเท่านั้น</summary>
        public static int BonusInteractions(GameState s) => InOwnRoom(s) && IsToday(s) ? ExtraInteractions : 0;
        public static int CareScale(GameState s) => InOwnRoom(s) && IsToday(s) ? CareMultiplier : 1;
        static bool InOwnRoom(GameState s) => s?.places != null && !RoomItemSystem.Visiting(s) && !CommonRoomSystem.Focused(s);

        public static string Blocker(GameState s, string taskId)
        {
            var def = Tasks.FirstOrDefault(t => t.Id == taskId);
            if (def == null || !IsToday(s) || Done(s, taskId)) return "game.room.why.none";
            return s.player.energy < CostOf(s, def) ? "game.room.why.energy" : null;
        }

        /// <summary>งานแรกของวันใช้พลังงานน้อยลง 1 ถ้าแลกเวรกับเพื่อนไว้ครั้งก่อน</summary>
        public static int CostOf(GameState s, DutyTaskDef def) => def.Energy - (LightReady(s) ? 1 : 0);
        static bool LightReady(GameState s)
        {
            int week = DutyEventSystem.Get(s)?.lightWeek ?? 0;
            return week > 0 && week < s.clock.week && DoneCount(s) == 0;
        }

        /// <summary>ทำงานเวรหนึ่งอย่าง คนเดียวหรือกับเพื่อนร่วมเวร · ครบ 3 อย่างแล้วเพื่อนช่วยเก็บงานที่เหลือ</summary>
        public static DutyOutcome Do(GameState s, string taskId, Student with = null)
        {
            var o = new DutyOutcome();
            if (Blocker(s, taskId) != null) return o;
            if (with != null && Crew(s).All(z => z.id != with.id)) return o;
            var inv = RoomItemSystem.EnsureOwn(s);
            if (inv == null) return o;
            var def = Tasks.First(t => t.Id == taskId);
            var d = Today(s);
            int before = RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom), fund = inv.classFund;
            var events = DutyEventSystem.Get(s);
            string relation = DutyEventSystem.RelationEvent(s, with);
            bool first = d.tasks.Count == 0, light = LightReady(s);
            s.player.energy -= CostOf(s, def);
            if (light) events.lightWeek = 0;
            d.tasks.Add(taskId);
            Clean(inv, def, PlayerRestore);
            if (first && events.helperWeek > 0 && events.helperWeek < s.clock.week)
            {
                o.Helper = Crew(s).Find(z => z.id == events.helper);
                if (o.Helper != null)
                {
                    var extra = Tasks.First(t => !d.tasks.Contains(t.Id));
                    d.tasks.Add(o.HelperTask = extra.Id);
                    Clean(inv, extra, PlayerRestore);
                }
                events.helperWeek = 0;
                events.helper = -1;
            }
            if (with != null)
            {
                o.MateClose = AddClose(s, with, d.partners.Contains(with.id) ? AgainClose : FirstClose);
                d.partners.Add(with.id);
            }
            o.Event = DutyEventSystem.Trigger(s, inv, taskId, with, relation, first);
            if (d.tasks.Count >= TasksNeeded)
            {
                Finish(s, inv, d, o);
                DutyEventSystem.OnDutyFinished(s);
            }
            o.ConditionDelta = RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom) - before;
            o.FundDelta = inv.classFund - fund;
            o.Ok = true;
            return o;
        }

        static void Finish(GameState s, RoomInventory inv, ClassDutyState d, DutyOutcome o)
        {
            o.Finished = d.finished = true;
            foreach (var t in Tasks)
                if (!d.tasks.Contains(t.Id)) Clean(inv, t, CrewRestore);
            d.streak++;
            d.missed = 0;
            var p = s.player;
            p.conduct = Clamp(p.conduct + 1);
            TurnEngine.AddHappiness(p, 2);
            if (d.streak % PraiseEvery == 0)
            {
                o.Praised = true;
                p.recognition = Clamp(p.recognition + 1);
                if (p.reputation != null && p.reputation.Length > GameCatalog.TeacherGroup)
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + 1);
            }
            var rng = new Random(unchecked(s.seed * 17 + s.clock.Turn * 6151));
            if (rng.Next(100) >= FoundChance) return;
            var crew = Crew(s);
            int kind = rng.Next(crew.Count > 0 ? 3 : 2);
            if (kind == 0) { o.Found = "bottles"; inv.classFund += rng.Next(20, 41); }
            else if (kind == 1) { o.Found = "coin"; p.recognition = Clamp(p.recognition + 1); }
            else
            {
                o.Found = "pen";
                o.FoundOwner = crew[rng.Next(crew.Count)];
                o.FoundClose = AddClose(s, o.FoundOwner, 3);
            }
        }

        /// <summary>ทำความสะอาดลดได้เฉพาะการสึกตามเวลา ของแตกหักยังต้องซ่อมตามปกติ</summary>
        static void Clean(RoomInventory inv, DutyTaskDef def, int amount)
        {
            foreach (string id in def.Items)
            {
                var x = inv.items.Find(i => i.id == id);
                var wear = x == null || RoomItemSystem.HasUnits(x) ? null : RoomDamageCatalog.WearOf(id);
                if (wear != null) RoomItemSystem.Restore(x, wear.Id, amount);
            }
        }

        internal static void CleanTask(RoomInventory inv, string taskId, int amount)
        {
            var def = Tasks.FirstOrDefault(t => t.Id == taskId);
            if (def != null) Clean(inv, def, amount);
        }

        static int AddClose(GameState s, Student who, int amount)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, who);
            int before = rel.close;
            rel.known = true;
            SocialSystem.AddClose(rel, amount);
            return rel.close - before;
        }

        // ---------- เวลาเดิน ----------

        /// <summary>ก่อนขึ้นวันใหม่: ไม่ทำเวรเลย เพื่อนร่วมเวรไม่พอใจ ไม่ทำติดกันตั้งแต่ครั้งที่ 2 ครูหักความประพฤติ</summary>
        public static void OnBeforeTurnAdvance(GameState s)
        {
            DutyEventSystem.AutoResolve(s);
            if (NeedsPick(s))
            {
                PickRandom(s, new Random(unchecked(s.seed * 7 + s.clock.Turn * 389)));
                return;
            }
            if (!IsToday(s)) return;
            var d = Today(s);
            if (d.finished) return;
            d.streak = 0;
            if (d.tasks.Count > 0) { d.missed = 0; return; }
            d.missed++;
            foreach (var z in Crew(s))
                SocialSystem.AddClose(PeopleSystem.FindStudentRelation(s, z.id), CrewMissClose);
            if (d.missed >= 2) s.player.conduct = Clamp(s.player.conduct - StaffRoomSystem.Penalty(s, 1));
            TurnEngine.AddFeed(s, "BookWarn", d.missed >= 2 ? "game.duty.feed.missed_again" : "game.duty.feed.missed");
        }

        internal static void OnTurnStart(GameState s)
        {
            if (IsToday(s)) TurnEngine.AddFeed(s, "ItemBroom", "game.duty.feed.today");
        }

        static int Clamp(int v) => Math.Max(0, Math.Min(100, v));
    }
}
