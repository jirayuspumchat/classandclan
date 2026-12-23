using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ห้องเรียนอีก 89 ห้องในโรงเรียน (ผู้ออกแบบสั่ง 2026-12-18)
    /// ทุกห้องใช้แม่แบบสิ่งของเดียวกับห้องผู้เล่น (RoomItemSystem.Build) แล้วต่างกันด้วย
    /// นิสัยห้องที่คิดจากนักเรียนในห้อง ครูประจำชั้น เงินกองกลาง และของประจำห้องเฉพาะตัว
    ///
    /// ระบบหลังบ้านเดินทุกวันจันทร์: ของสึกและพังโดยมีนักเรียนจริงในห้องเป็นต้นเหตุ คนในห้องช่วยกันดูแลตามนิสัยห้อง
    /// หัวหน้าห้องใช้เงินกองกลางซ่อมของ เด็กห้องคู่กัดแอบไปป่วนกัน เพื่อนต่างห้องแวะไปช่วยหรือยืมของ
    /// ทุก 4 สัปดาห์ประกาศห้องน่าอยู่ประจำเดือนของแต่ละชั้น
    ///
    /// ผู้เล่นเดินเข้าห้องคนอื่นจากผังตึกได้ ดูของ ใช้ของบางอย่าง คุยกับคนในห้อง หรือแกล้งก็ได้
    /// ทุกอย่างที่ทำขยับท่าทีของห้องนั้นต่อผู้เล่น และเข้าห้องแล้วอาจมีคนเข้ามาชวนคุย ชวนเล่น หรือขอให้ช่วย
    ///
    /// เก็บเซฟให้เล็ก: ห้องที่ผู้เล่นยังไม่เคยเข้าเก็บโต๊ะเก้าอี้เป็นค่าเฉลี่ยรวม แตกเป็นรายคนตอนเข้าห้องครั้งแรก
    /// </summary>
    public static class SchoolRoomsSystem
    {
        const string Classroom = PlaceCatalog.PlaceClassroom;
        public const int EnterEnergy = 1, MaxNotes = 6, FundCap = 1200, AwardFund = 100;
        public const int EncounterChance = 55;
        /// <summary>ห้องที่ไม่รู้จักใคร เข้าครั้งแรกมีโอกาสเจอคนทักแบบตกใจหรือสงสัยเท่านี้</summary>
        public const int FirstVisitReactChance = 60;
        /// <summary>ไม่ได้เข้าห้องนี้เกิน 12 เทิร์น (4 สัปดาห์) เก็บโต๊ะเก้าอี้กลับเป็นค่าเฉลี่ย</summary>
        public const int CollapseAfterTurns = 12;
        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)a * 40503u ^ (uint)b * 2246822519u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return h;
            }
        }

        static int Turn(GameState s) => s?.clock?.Turn ?? 0;
        static bool ValidRoom(GameState s, int index) => s?.world?.rooms != null && index >= 0 && index < s.world.rooms.Count;
        static bool IsOwn(GameState s, int index) => s?.world != null && index == s.world.playerRoom;
        static int IndexOf(GameState s, RoomInventory inv)
            => inv == null || s?.world?.rooms == null ? -1 : s.world.rooms.FindIndex(r => r != null && r.id == inv.roomId);

        // ---------- ที่เก็บ ----------

        /// <summary>ของห้องที่ผู้เล่นกำลังเดินดู (null = ไม่ได้เดินดูห้องไหน)</summary>
        public static RoomInventory Focused(GameState s)
        {
            if (s?.places == null || s.places.visitFocus <= 0) return null;
            int index = s.places.visitFocus - 1;
            return IsOwn(s, index) ? null : Get(s, index);
        }

        /// <summary>เริ่มเดินดูห้องนี้ ระบบห้องทุกตัว (RoomItemSystem.Ensure) จะใช้ห้องนี้จนกว่าจะเรียก Leave</summary>
        public static void Focus(GameState s, int index)
        {
            if (s?.places == null || !ValidRoom(s, index) || IsOwn(s, index)) { Leave(s); return; }
            s.places.placeFocus = null;
            s.places.visitFocus = index + 1;
        }

        /// <summary>กลับมาใช้ห้องเรียนของผู้เล่น ทั้งจากห้องคนอื่นและจากห้องส่วนกลาง</summary>
        public static void Leave(GameState s)
        {
            if (s?.places == null) return;
            s.places.visitFocus = 0;
            s.places.placeFocus = null;
        }

        /// <summary>ทำงานกับห้องหนึ่งชั่วคราว แล้วคืนห้องที่เดินดูอยู่เดิม</summary>
        static void WithFocus(GameState s, int index, Action run)
        {
            int keep = s.places.visitFocus;
            string keepPlace = s.places.placeFocus;
            s.places.visitFocus = index + 1;
            s.places.placeFocus = null;
            try { run(); }
            finally { s.places.visitFocus = keep; s.places.placeFocus = keepPlace; }
        }

        /// <summary>ของในห้องหนึ่ง (ห้องของผู้เล่นคืนห้องของผู้เล่น) · สร้างทั้งโรงเรียนครั้งแรกที่เรียก</summary>
        public static RoomInventory Get(GameState s, int index)
        {
            if (!ValidRoom(s, index)) return null;
            if (IsOwn(s, index)) return RoomItemSystem.EnsureOwn(s);
            EnsureAll(s);
            int id = s.world.rooms[index].id;
            return s.places.schoolRooms.Find(x => x != null && x.roomId == id);
        }

        /// <summary>เก็บห้องเดิมของผู้เล่นเข้าคลังตอนย้ายห้อง (RoomItemSystem.EnsureOwn)</summary>
        internal static void Stash(GameState s, RoomInventory inv)
        {
            if (s?.places == null || inv == null || inv.roomId < 0) return;
            s.places.schoolRooms ??= new List<RoomInventory>();
            s.places.schoolRooms.RemoveAll(x => x == null || x.roomId == inv.roomId);
            inv.placeId = Classroom;
            inv.pendingWitness = -1;
            inv.liveTraces?.Clear();
            inv.liveTraceTurn = -1;
            s.places.schoolRooms.Add(inv);
        }

        /// <summary>เอาห้องออกจากคลังเมื่อห้องนั้นกลายเป็นห้องของผู้เล่น · null = ยังไม่เคยสร้าง</summary>
        internal static RoomInventory Take(GameState s, int roomId)
        {
            var list = s?.places?.schoolRooms;
            var inv = list?.Find(x => x != null && x.roomId == roomId);
            if (inv != null) list.Remove(inv);
            return inv;
        }

        /// <summary>สร้างห้องอื่นที่ยังไม่มีให้ครบ และเติมนิสัยห้องกับของประจำห้องให้ห้องผู้เล่นในเซฟเก่า</summary>
        public static void EnsureAll(GameState s)
        {
            if (s?.world?.rooms == null || s.world.buildings == null) return;
            s.places ??= new PlaceState();
            var list = s.places.schoolRooms ??= new List<RoomInventory>();
            if (list.Count < s.world.rooms.Count - 1)
            {
                var have = new HashSet<int>(list.Where(x => x != null).Select(x => x.roomId));
                int target = TargetBase(s);
                for (int i = 0; i < s.world.rooms.Count; i++)
                {
                    var room = s.world.rooms[i];
                    if (room == null || IsOwn(s, i) || have.Contains(room.id)) continue;
                    var inv = RoomItemSystem.Build(s, Classroom, room, i, Shift(s, room, i, target), detailed: false);
                    Dress(s, inv, room, i);
                    list.Add(inv);
                }
                AssignRivals(s);
            }
            var own = s.places.roomInventories?.Find(x => x?.placeId == Classroom);
            if (own != null && string.IsNullOrEmpty(own.vibe) && ValidRoom(s, s.world.playerRoom))
                Dress(s, own, s.world.rooms[s.world.playerRoom], s.world.playerRoom, keepItems: true);
        }

        static int TargetBase(GameState s)
        {
            var b = s.world.buildings.Find(x => x?.id == Classroom);
            int profile = RoomItemSystem.Profile(s).Condition(Classroom);
            return b == null ? profile : (profile + b.condition) / 2;
        }

        /// <summary>สภาพเริ่มของห้องหนึ่ง: ค่ากลางของโรงเรียน + นิสัยห้อง + ครูประจำชั้น + ชั้นปี (ห้อง ม.ต้นของยังใหม่กว่า)</summary>
        static int Shift(GameState s, Room room, int index, int baseTarget)
        {
            var vibe = SchoolRoomsCatalog.Vibe(VibeOf(s, index));
            int teacher = TeacherCare(s, room) / 2;
            int grade = (int)Math.Round((3.5 - room.grade) * 1.6);
            int jitter = (int)(Hash(s.seed, room.id, 0x5A1) % 13u) - 6;
            return Clamp(baseTarget + vibe.Target + teacher + grade + jitter, 25, 92);
        }

        /// <summary>
        /// แต่งห้องตามนิสัยห้อง: โซนที่ห้องนี้ดูแลดีหรือปล่อยปละ ของหลักเกรดสูงขึ้นในห้องฐานะดี เงินกองกลาง ของประจำห้อง
        /// keepItems = เซฟเก่าที่มีของอยู่แล้ว ใส่แค่นิสัยห้องกับของประจำห้อง ไม่แตะของเดิม
        /// </summary>
        internal static void Dress(GameState s, RoomInventory inv, Room room, int index, bool keepItems = false)
        {
            if (inv == null || room == null) return;
            var rng = new Random(unchecked(s.seed * 31 + room.id * 6151 + 77));
            var students = Students(s, index, includePlayer: true);
            inv.vibe = VibeOf(s, index);
            var vibe = SchoolRoomsCatalog.Vibe(inv.vibe);
            if (!keepItems)
            {
                foreach (var x in inv.items)
                {
                    var d = RoomItemSystem.DefOf(x);
                    int shift = vibe.Good == d.SubZone ? 9 : vibe.Weak == d.SubZone ? -9 : 0;
                    if (shift != 0) RoomItemSystem.SetCondition(x, RoomItemSystem.Bound(x.condition + shift + rng.Next(-3, 4)));
                    if (vibe.TierBonus > 0 && (d.SubZone == RoomSubZone.Utilities || d.SubZone == RoomSubZone.Front))
                        x.tier = Math.Min(d.MaxTier, x.tier + vibe.TierBonus);
                }
                double wealth = students.Count == 0 ? 3 : students.Average(z => z.wealth);
                inv.classFund = Math.Max(120, inv.classFund + vibe.Fund * 3 + (int)Math.Round((wealth - 3) * 60) + rng.Next(-40, 41));
                RoomItemSystem.Score(inv);
            }
            inv.decor ??= new List<RoomDecorRuntime>();
            if (inv.decor.Count == 0)
            {
                var program = SchoolRoomsCatalog.Decor.FirstOrDefault(d => d.Program == room.kind);
                if (program != null) inv.decor.Add(new RoomDecorRuntime { id = program.Id, condition = rng.Next(60, 92) });
                var pool = vibe.Decor.Where(id => inv.decor.All(z => z.id != id)).ToList();
                int count = program != null ? 1 : (vibe.Id == "wealthy" || vibe.Id == "civic") && rng.Next(100) < 55 ? 2 : 1;
                for (int i = 0; i < count && pool.Count > 0; i++)
                {
                    int pick = rng.Next(pool.Count);
                    inv.decor.Add(new RoomDecorRuntime { id = pool[pick], condition = Clamp(55 + vibe.Care + rng.Next(-15, 16), 25, 95) });
                    pool.RemoveAt(pick);
                }
            }
            inv.notes ??= new List<RoomNote>();
        }

        /// <summary>จับคู่ห้องคู่กัดในชั้นเดียวกัน (สุ่มจาก seed ได้คู่เดิมทุกครั้ง) · ห้องที่เหลือคู่ไปกัดห้องใดห้องหนึ่งฝ่ายเดียว</summary>
        static void AssignRivals(GameState s)
        {
            var rooms = s.world.rooms;
            foreach (var grade in rooms.Where(r => r != null).Select(r => r.grade).Distinct())
            {
                var idx = Enumerable.Range(0, rooms.Count).Where(i => rooms[i] != null && rooms[i].grade == grade)
                    .OrderBy(i => Hash(s.seed, rooms[i].id, 0x11B)).ToList();
                for (int k = 0; k < idx.Count; k++)
                {
                    int mate = k % 2 == 0 ? (k + 1 < idx.Count ? idx[k + 1] : idx[0]) : idx[k - 1];
                    var inv = IsOwn(s, idx[k]) ? s.places.roomInventories?.Find(x => x?.placeId == Classroom)
                        : s.places.schoolRooms.Find(x => x != null && x.roomId == rooms[idx[k]].id);
                    if (inv != null && mate != idx[k]) inv.rivalRoom = mate;
                }
            }
        }

        // ---------- คนในห้อง ----------

        /// <summary>นักเรียนที่ยังเรียนอยู่ในห้องนี้ (ไม่รวมผู้เล่น เว้นแต่ขอ)</summary>
        public static List<Student> Students(GameState s, int index, bool includePlayer = false)
        {
            var list = new List<Student>(GameCatalog.StudentsPerRoom);
            if (s?.world?.students == null || index < 0) return list;
            int me = s.player?.studentId ?? -1;
            foreach (var st in s.world.students)
                if (st != null && st.room == index && string.IsNullOrEmpty(st.reserveKind) && !SocialSystem.IsGraduatedOrInactive(st)
                    && (includePlayer || st.id != me))
                    list.Add(st);
            return list;
        }

        public static Teacher Homeroom(GameState s, Room room)
        {
            var list = s?.world?.teachers;
            if (room == null || list == null || room.homeroomTeacher < 0) return null;
            return room.homeroomTeacher < list.Count && list[room.homeroomTeacher]?.id == room.homeroomTeacher
                ? list[room.homeroomTeacher] : list.Find(t => t != null && t.id == room.homeroomTeacher);
        }

        /// <summary>แรงดูแลห้องจากครูประจำชั้น: ครูเข้มงวดคุมให้สะอาด ครูปล่อยปละห้องก็ปล่อยตาม</summary>
        static int TeacherCare(GameState s, Room room)
        {
            switch (Homeroom(s, room)?.temper)
            {
                case "strict": return 12;
                case "idealist": return 6;
                case "kind": return 3;
                case "lazy": return -10;
                case "retiring": return -4;
                default: return 0;
            }
        }

        static readonly string[] TidyTraits = { "meticulous", "diligent", "planner", "perfectionist", "considerate", "kind" };
        static readonly string[] MessyTraits = { "careless", "lazy", "impulsive", "procrastinator", "short_focus" };

        /// <summary>
        /// นิสัยห้องจากคนในห้อง: กลุ่มที่มากที่สุด ฐานะเฉลี่ย ผลการเรียนเฉลี่ย สัดส่วนคนชอบแกล้ง และนิสัยรักความเรียบร้อย
        /// คนย้ายห้องหรือขึ้นชั้นแล้วนิสัยห้องเปลี่ยนตามได้ (คิดใหม่ทุกวันจันทร์)
        /// </summary>
        public static string VibeOf(GameState s, int index)
        {
            var st = Students(s, index, includePlayer: true);
            if (st.Count == 0) return "chill";
            var g = new int[CreationCatalog.Groups.Length];
            int tidy = 0, messy = 0, bullies = 0;
            foreach (var x in st)
            {
                if (x.group >= 0 && x.group < g.Length) g[x.group]++;
                if (x.bullyArchetype > 0) bullies++;
                if (x.traits == null) continue;
                foreach (var t in x.traits)
                {
                    if (Array.IndexOf(TidyTraits, t) >= 0) tidy++;
                    else if (Array.IndexOf(MessyTraits, t) >= 0) messy++;
                }
            }
            int G(string id) => g[Array.IndexOf(CreationCatalog.Groups, id)];
            double n = st.Count;
            double study = st.Average(x => x.study), wealth = st.Average(x => x.wealth);
            var score = new (string id, double v)[]
            {
                ("studious", G("nerd") * 3 + (study - 58)),
                ("sporty", G("jock") * 3),
                ("artsy", G("artist") * 3),
                ("rowdy", G("troll") * 3 + bullies / n * 60 + messy / n * 8),
                ("wealthy", (wealth - 3.0) * 28),
                ("civic", G("activist") * 3 + tidy / n * 8),
                ("chill", G("ordinary") * 2 + 6),
            };
            var best = score[0];
            foreach (var x in score) if (x.v > best.v) best = x;
            return best.id;
        }

        /// <summary>
        /// ท่าทีของห้องต่อผู้เล่นที่แสดงในเกม: ท่าทีสะสมจากสิ่งที่ผู้เล่นทำในห้องนี้ บวกความสัมพันธ์กับคนในห้องที่รู้จักกันแล้ว
        /// </summary>
        public static int Attitude(GameState s, int index)
        {
            var inv = Get(s, index);
            if (inv == null || IsOwn(s, index)) return 0;
            int sum = 0, count = 0;
            foreach (var st in Students(s, index))
            {
                var rel = PeopleSystem.FindStudentRelation(s, st.id);
                if (rel == null || !rel.known) continue;
                sum += rel.close - rel.hate;
                count++;
            }
            int bias = count == 0 ? 0 : Clamp(sum / count / 3 * Math.Min(count, 5) / 5, -25, 25);
            return Clamp(inv.attitude + bias, -100, 100);
        }

        /// <summary>ระดับท่าที 0 = ไม่ไว้ใจ · 1 = ระวังตัว · 2 = เฉย ๆ · 3 = เป็นมิตร · 4 = ต้อนรับเต็มที่</summary>
        public static int AttitudeBand(int a) => a <= -30 ? 0 : a <= -10 ? 1 : a < 15 ? 2 : a < 40 ? 3 : 4;

        static void Note(RoomInventory inv, GameState s, string key, int actor = -1, int other = -1, int otherRoom = -1, string item = "")
        {
            if (inv == null) return;
            inv.notes ??= new List<RoomNote>();
            inv.notes.Insert(0, new RoomNote { key = key, actor = actor, other = other, otherRoom = otherRoom, itemId = item ?? "", turn = Turn(s) });
            if (inv.notes.Count > MaxNotes) inv.notes.RemoveRange(MaxNotes, inv.notes.Count - MaxNotes);
        }

        /// <summary>ข้อความเรื่องในห้อง สำหรับหน้าห้อง</summary>
        public static string NoteText(GameState s, RoomNote n)
        {
            var w = s.world;
            string Nick(int id) => id >= 0 && id < w.students.Count ? GameText.Nick(w.students[id]) : "";
            string RoomL(int i) => i >= 0 && i < w.rooms.Count ? GameText.RoomLabel(w.rooms[i]) : "";
            string item = string.IsNullOrEmpty(n.itemId) ? "" : Loc.Get("game.room.item." + n.itemId);
            if (string.IsNullOrEmpty(n.itemId) == false && SchoolRoomsCatalog.DecorOf(n.itemId) != null)
                item = Loc.Get("game.rooms.decor." + n.itemId);
            return Loc.Format("game.rooms.note." + n.key, Nick(n.actor), RoomL(n.otherRoom), item, Nick(n.other));
        }

        // ---------- เวลาเดิน ----------

        /// <summary>ห้องของผู้เล่น: นิสัยห้องคิดใหม่ ของประจำห้องสึกและคนในห้องช่วยดูแล</summary>
        internal static void OnMondayOwn(GameState s, RoomInventory inv, Random rng)
        {
            if (inv == null || !ValidRoom(s, s.world.playerRoom)) return;
            if (string.IsNullOrEmpty(inv.vibe) || inv.decor == null) Dress(s, inv, s.world.rooms[s.world.playerRoom], s.world.playerRoom, keepItems: true);
            inv.vibe = VibeOf(s, s.world.playerRoom);
            var vibe = SchoolRoomsCatalog.Vibe(inv.vibe);
            var room = s.world.rooms[s.world.playerRoom];
            int care = vibe.Care + TeacherCare(s, room);
            // เพื่อนในห้องทำเวรและหัวหน้าห้องใช้เงินห้องซ่อมของ เหมือนอีก 89 ห้อง (ข้อตัดสินใจ 325)
            int me = s.player?.studentId ?? -1;
            NpcCare(s, inv, room, Students(s, s.world.playerRoom).Where(z => z.id != me).ToList(), care, rng, own: true);
            DecorWeek(inv, care, rng);
        }

        static void DecorWeek(RoomInventory inv, int care, Random rng)
        {
            if (inv.decor == null) return;
            foreach (var d in inv.decor)
            {
                int wear = rng.Next(3, 8);
                int fix = care > 0 && rng.Next(100) < care * 2 ? rng.Next(2, 7) : 0;
                d.condition = Clamp(d.condition - wear + fix, 5, 100);
            }
        }

        /// <summary>ทุกวันจันทร์: อีก 89 ห้องเดินเวลา แล้วเด็กต่างห้องไปมาหาสู่กัน และประกาศห้องน่าอยู่ทุก 4 สัปดาห์</summary>
        public static void OnMonday(GameState s)
        {
            if (s?.world?.rooms == null || s.clock == null || s.places == null) return;
            EnsureAll(s);
            if (s.places.schoolRoomsWeek == s.clock.week) return;
            s.places.schoolRoomsWeek = s.clock.week;
            Leave(s);
            int budget = Math.Sign(RoomItemSystem.Profile(s).BudgetPercent);
            for (int i = 0; i < s.world.rooms.Count; i++)
            {
                if (IsOwn(s, i)) continue;
                var inv = Get(s, i);
                if (inv != null) SimulateWeek(s, inv, i, budget);
            }
            var rng = new Random(unchecked(s.seed + s.clock.week * 92821 + 3));
            CrossRoomWeek(s, rng);
            MonthlyAward(s);
        }

        static void SimulateWeek(GameState s, RoomInventory inv, int index, int budget)
        {
            var room = s.world.rooms[index];
            var rng = RoomItemSystem.TurnRandom(s, inv, 7);
            var students = Students(s, index);
            inv.vibe = VibeOf(s, index);
            var vibe = SchoolRoomsCatalog.Vibe(inv.vibe);
            int teacher = TeacherCare(s, room);
            double wealth = students.Count == 0 ? 3 : students.Average(z => z.wealth);
            inv.classFund = Math.Min(FundCap, inv.classFund + 40 + budget * 15 + vibe.Fund + (int)Math.Round((wealth - 3) * 8));

            int entrance = ZoneScore(inv, RoomSubZone.Entrance);
            int mischief = vibe.Mischief + (teacher < 0 ? 2 : 0);
            int wearCut = vibe.WearCut + teacher;
            foreach (var x in inv.items)
            {
                var d = RoomItemSystem.DefOf(x);
                if (RoomItemSystem.HasUnits(x))
                    foreach (var u in x.units) RoomItemSystem.WeeklyDamage(s, u, d, budget, entrance, students, rng, mischief, wearCut);
                else RoomItemSystem.WeeklyDamage(s, x, d, budget, entrance, students, rng, mischief, wearCut);
            }
            NpcCare(s, inv, room, students, vibe.Care + teacher, rng);
            DecorWeek(inv, vibe.Care + teacher, rng);
            // ท่าทีที่สะสมไว้ค่อย ๆ จางลงถ้าผู้เล่นไม่ได้มาทำอะไรอีก
            if (inv.attitude != 0) inv.attitude -= Math.Sign(inv.attitude);
            if (inv.detailed && Turn(s) - inv.lastVisitTurn > CollapseAfterTurns) Collapse(inv, rng);
            RoomItemSystem.Score(inv);
        }

        /// <summary>ห้องที่ผู้เล่นไม่ได้เข้ามานานแล้ว: เก็บโต๊ะเก้าอี้รายคนกลับเป็นค่าเฉลี่ยรวม กันเซฟบวม (เข้าห้องอีกครั้งก็แตกใหม่)</summary>
        static void Collapse(RoomInventory inv, Random rng)
        {
            foreach (var x in inv.items)
            {
                if (!RoomItemSystem.HasUnits(x)) continue;
                int avg = (int)Math.Round(x.units.Average(u => (double)u.condition));
                x.units.Clear();
                RoomItemSystem.Seed(x, x.id, avg, rng);
            }
            inv.detailed = false;
        }

        /// <summary>เวรประจำสัปดาห์: ดูแลของที่แย่ที่สุดกี่ชิ้น และดีขึ้นชิ้นละเท่าไร</summary>
        const int DutyItems = 5, DutyMin = 3, DutyMax = 8;

        /// <summary>
        /// คนในห้องดูแลห้องเอง: เวรประจำวันเก็บของใช้สิ้นเปลืองกับของที่ต้องคอยดูแล
        /// หัวหน้าห้อง (หรือคนเรียบร้อยที่สุดในห้อง) ใช้เงินกองกลางซ่อมของที่เสียหนักที่สุด
        /// </summary>
        static void NpcCare(GameState s, RoomInventory inv, Room room, List<Student> students, int care, Random rng, bool own = false)
        {
            if (own && students.Count == 0) return;
            care = Clamp(care, 0, 60);
            int turn = Turn(s);
            Student Pick(Func<Student, bool> pred)
            {
                var pool = students.Where(pred).ToList();
                if (pool.Count == 0) pool = students;
                return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
            }
            // 1. เวรห้อง
            var duty = inv.items.Where(x => !RoomItemSystem.HasUnits(x) && RoomItemSystem.DefOf(x).DecayKind != ItemDecayKind.Structural)
                .Where(x => !x.HasJob).OrderBy(x => x.condition).Take(DutyItems).ToList();
            foreach (var x in duty)
            {
                var wear = RoomDamageCatalog.WearOf(x.id);
                if (wear == null || rng.Next(100) >= 50 + care) continue;
                RoomItemSystem.Restore(x, wear.Id, care / 4 + rng.Next(DutyMin, DutyMax + 1));
            }
            if (duty.Count > 0 && care >= 25 && rng.Next(100) < 30)
                Note(inv, s, "duty", Pick(z => z.traits != null && z.traits.Any(t => Array.IndexOf(TidyTraits, t) >= 0))?.id ?? -1, item: duty[0].id);

            // 2. หัวหน้าห้องใช้เงินกองกลาง · ผู้เล่นเป็นหัวหน้าห้องเอง ตัดสินใจใช้เงินเอง
            if (own && room.head >= 0 && room.head == s.player?.studentId) return;
            int fixes = care >= 25 || inv.classFund >= 700 ? 2 : 1;
            var head = room.head >= 0 && room.head < s.world.students.Count && s.world.students[room.head]?.room == s.world.rooms.IndexOf(room)
                ? s.world.students[room.head] : Pick(z => z.study >= 60);
            for (int f = 0; f < fixes; f++)
            {
                if (inv.classFund < 120 || rng.Next(100) >= 35 + care) break;
                RoomCareRuntime target = null;
                RoomCauseRuntime worst = null;
                string itemId = null;
                foreach (var x in inv.items)
                {
                    IEnumerable<RoomCareRuntime> parts = RoomItemSystem.HasUnits(x) ? x.units.Cast<RoomCareRuntime>() : new RoomCareRuntime[] { x };
                    foreach (var c in parts)
                        foreach (var k in c.causes ?? new List<RoomCauseRuntime>())
                        {
                            // ห้องผู้เล่น: ไม่แตะของที่กำลังซ่อม ของที่ผู้เล่นทำพังเอง และของที่ต้องรอสภานักเรียน
                            if (own && (c.HasJob || k.byPlayer || RoomDamageCatalog.RepairFor(k.id)?.SelfRepairable != true)) continue;
                            var def = RoomDamageCatalog.Cause(k.id);
                            if (def == null || def.IsWear || RoomDamageCatalog.RepairFor(k.id) == null) continue;
                            if (worst == null || k.damage > worst.damage) { worst = k; target = c; itemId = x.id; }
                        }
                }
                if (worst == null) break;
                int cost = RoomRiskSystem.CostOf(worst.id);
                if (cost <= 0 || cost > inv.classFund - 60) break;
                inv.classFund -= cost;
                RoomItemSystem.Restore(target, worst.id, worst.damage);
                Note(inv, s, "head_fixed", head?.id ?? -1, item: itemId);
                if (own && head != null) TurnEngine.AddFeed(s, "Wrench", "game.room.feed.head_fixed", "s:" + head.id, "k:game.room.item." + itemId, cost.ToString());
            }
        }

        /// <summary>
        /// เด็กต่างห้องไปมาหาสู่กัน (หลังบ้าน):
        /// ห้องคู่กัดแอบไปป่วนของห้องกันเอง (คนชอบแกล้งมักเป็นคนลงมือ) ห้องที่ไม่ชอบผู้เล่นก็อาจมาป่วนห้องผู้เล่น
        /// เพื่อนสนิทต่างห้องแวะไปหา ช่วยเก็บห้อง หรือขอยืมของ
        /// </summary>
        static void CrossRoomWeek(GameState s, Random rng)
        {
            var rooms = s.world.rooms;
            int me = s.player?.studentId ?? -1;
            for (int a = 0; a < rooms.Count; a++)
            {
                var invA = Get(s, a);
                if (invA == null || invA.rivalRoom < 0 || !ValidRoom(s, invA.rivalRoom)) continue;
                var vibe = SchoolRoomsCatalog.Vibe(invA.vibe);
                bool ownTarget = invA.rivalRoom == s.world.playerRoom;
                int chance = 12 + Math.Max(0, vibe.Mischief) * 3 + (!IsOwn(s, a) && ownTarget && invA.attitude < -20 ? 10 : 0);
                if (IsOwn(s, a) || rng.Next(100) >= chance) continue;
                var students = Students(s, a);
                var mean = students.Where(z => z.bullyArchetype > 0).ToList();
                var pool = mean.Count > 0 && rng.Next(100) < 70 ? mean : students;
                if (pool.Count == 0) continue;
                Prank(s, pool[rng.Next(pool.Count)], a, invA.rivalRoom, rng);
            }
            // ห้องที่ไม่ไว้ใจผู้เล่นมากแต่ไม่ใช่ห้องคู่กัด ก็อาจส่งคนมาป่วนห้องผู้เล่นบ้าง
            for (int a = 0; a < rooms.Count; a++)
            {
                if (IsOwn(s, a)) continue;
                var invA = Get(s, a);
                if (invA == null || invA.rivalRoom == s.world.playerRoom || Attitude(s, a) > -40 || rng.Next(100) >= 15) continue;
                var students = Students(s, a);
                if (students.Count > 0) Prank(s, students[rng.Next(students.Count)], a, s.world.playerRoom, rng);
            }

            // เพื่อนต่างห้อง: สุ่มนักเรียนราว 30 คนที่มีเพื่อนสนิทอยู่ห้องอื่น
            var all = s.world.students;
            for (int i = 0; i < 30 && all.Count > 0; i++)
            {
                var x = all[rng.Next(all.Count)];
                if (x == null || x.id == me || x.room < 0 || !string.IsNullOrEmpty(x.reserveKind) || SocialSystem.IsGraduatedOrInactive(x)) continue;
                var edges = CliqueSystem.EdgesOf(s, x.id).Where(e => e.bond >= 35).ToList();
                if (edges.Count == 0) continue;
                int oid = CliqueSystem.OtherId(edges[rng.Next(edges.Count)], x.id);
                if (oid < 0 || oid >= all.Count || oid == me) continue;
                var friend = all[oid];
                if (friend == null || friend.room < 0 || friend.room == x.room) continue;
                Visit(s, x, friend, rng);
            }
        }

        /// <summary>นักเรียนคนหนึ่งไปป่วนของในห้องอื่น: เพิ่มความเสียหายแบบใช้ผิดหรือแกล้ง โดยมีเขาเป็นต้นเหตุ</summary>
        static void Prank(GameState s, Student actor, int from, int to, Random rng)
        {
            var target = Get(s, to);
            if (target == null || actor == null) return;
            var options = new List<(RoomItemRuntime x, RoomDamageCatalog.CauseDef k)>();
            foreach (var x in target.items)
                foreach (var k in RoomDamageCatalog.CausesOf(x.id))
                    if ((k.Kind == "misuse" || k.Kind == "vandal") && RoomDamageCatalog.RepairFor(k.Id) != null) options.Add((x, k));
            if (options.Count == 0) return;
            var (item, cause) = options[rng.Next(options.Count)];
            RoomCareRuntime part = RoomItemSystem.HasUnits(item) ? item.units[rng.Next(item.units.Count)] : item;
            int amount = cause.DamageMin + rng.Next(Math.Max(1, cause.DamageMax - cause.DamageMin + 1));
            RoomItemSystem.AddDamage(part, cause.Id, amount, turn: Turn(s), culpritId: actor.id);
            if (RoomItemSystem.HasUnits(item)) item.condition = (int)Math.Round(item.units.Average(u => (double)u.condition));
            Note(target, s, "prank_by", actor.id, otherRoom: from, item: item.id);
            Note(Get(s, from), s, "prank_did", actor.id, otherRoom: to, item: item.id);
            if (IsOwn(s, to))
            {
                RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom);
                // มีคนในห้องเห็นแล้วเอามาเล่า (ไม่ใช่ทุกครั้ง)
                if (rng.Next(100) < 55)
                    TurnEngine.AddFeed(s, "Info", "game.rooms.feed.prank", "s:" + actor.id, "r:" + from, "k:game.room.item." + item.id);
            }
        }

        /// <summary>เพื่อนต่างห้องแวะไปหา: คนเรียบร้อยช่วยเก็บห้อง บางคนยืมของใช้สิ้นเปลืองกลับไปห้องตัวเอง</summary>
        static void Visit(GameState s, Student guest, Student host, Random rng)
        {
            var inv = Get(s, host.room);
            var home = Get(s, guest.room);
            if (inv == null || home == null) return;
            bool tidy = guest.traits != null && guest.traits.Any(t => Array.IndexOf(TidyTraits, t) >= 0);
            int roll = rng.Next(100);
            if (tidy && roll < 45)
            {
                var x = inv.items.Where(z => !RoomItemSystem.HasUnits(z) && RoomItemSystem.DefOf(z).DecayKind == ItemDecayKind.Upkeep)
                    .OrderBy(z => z.condition).FirstOrDefault();
                var wear = x == null ? null : RoomDamageCatalog.WearOf(x.id);
                if (wear == null) return;
                RoomItemSystem.Restore(x, wear.Id, rng.Next(4, 9));
                Note(inv, s, "helped", guest.id, host.id, guest.room, x.id);
                if (IsOwn(s, host.room))
                {
                    RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom);
                    var rel = PeopleSystem.FindStudentRelation(s, guest.id);
                    if (rel != null && rel.known && rel.close >= 30)
                        TurnEngine.AddFeed(s, "Smile", "game.rooms.feed.helped", "s:" + guest.id, "r:" + guest.room);
                }
            }
            else if (roll < 30)
            {
                var x = inv.items.Where(z => !RoomItemSystem.HasUnits(z) && RoomItemSystem.DefOf(z).DecayKind == ItemDecayKind.Consumable && z.condition >= 45)
                    .OrderByDescending(z => z.condition).FirstOrDefault();
                var mine = x == null ? null : home.items.Find(z => z.id == x.id);
                if (mine == null || mine.condition >= x.condition) return;
                RoomItemSystem.SetCondition(x, x.condition - 6);
                RoomItemSystem.SetCondition(mine, mine.condition + 6);
                Note(inv, s, "borrowed", guest.id, host.id, guest.room, x.id);
                if (IsOwn(s, host.room)) RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom);
            }
        }

        /// <summary>ทุก 4 สัปดาห์: ห้องที่สภาพดีที่สุดของแต่ละชั้นได้เงินกองกลางเพิ่ม · ชั้นของผู้เล่นขึ้นข่าว</summary>
        static void MonthlyAward(GameState s)
        {
            int month = (s.clock.week - 1) / 4;
            if (s.clock.week % 4 != 0 || s.places.cleanAwardMonth == month) return;
            s.places.cleanAwardMonth = month;
            var rooms = s.world.rooms;
            int myGrade = ValidRoom(s, s.world.playerRoom) ? rooms[s.world.playerRoom].grade : -1;
            foreach (var grade in rooms.Where(r => r != null).Select(r => r.grade).Distinct())
            {
                int best = -1, bestScore = -1;
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (rooms[i] == null || rooms[i].grade != grade) continue;
                    int score = Score(s, i);
                    if (score > bestScore) { bestScore = score; best = i; }
                }
                if (best < 0) continue;
                var inv = Get(s, best);
                inv.classFund = Math.Min(FundCap, inv.classFund + AwardFund);
                Note(inv, s, "award");
                if (grade != myGrade) continue;
                if (IsOwn(s, best))
                {
                    TurnEngine.AddHappiness(s.player, 2);
                    s.player.recognition = Clamp(s.player.recognition + 1);
                    TurnEngine.AddFeed(s, "Trophy", "game.rooms.feed.award_own", "n:" + AwardFund);
                }
                else TurnEngine.AddFeed(s, "Trophy", "game.rooms.feed.award_other", "r:" + best);
            }
        }

        /// <summary>ต้นเทิร์น: เพื่อนห้องอื่นที่เห็นผู้เล่นทำของเสียแล้วผู้เล่นไม่ได้ตอบ ถือว่าปล่อยไป</summary>
        internal static void OnTurnStart(GameState s)
        {
            var list = s?.places?.schoolRooms;
            if (list == null) return;
            foreach (var inv in list)
            {
                if (inv == null || inv.pendingWitness < 0) continue;
                int index = IndexOf(s, inv);
                if (index < 0) { inv.pendingWitness = -1; continue; }
                WithFocus(s, index, () => RoomRiskSystem.ExpireWitness(s, inv));
            }
        }

        /// <summary>คะแนนสภาพห้องหนึ่ง (ห้องของผู้เล่นคือสภาพอาคารห้องเรียน)</summary>
        public static int Score(GameState s, int index)
        {
            var inv = Get(s, index);
            return inv == null ? -1 : RoomItemSystem.Score(inv);
        }

        /// <summary>คะแนนโซนหนึ่งของห้องใดก็ได้ (คิดเหมือน RoomPillarSystem.ZoneScore แต่ไม่ผูกกับห้องที่เดินดู)</summary>
        public static int ZoneScore(RoomInventory inv, RoomSubZone zone)
        {
            int total = 0, weights = 0;
            foreach (var x in inv.items)
            {
                var d = RoomItemSystem.DefOf(x);
                if (d.SubZone != zone) continue;
                total += d.Weight * x.condition;
                weights += d.Weight;
            }
            return weights == 0 ? 60 : (int)Math.Round((double)total / weights);
        }

        // ---------- ผู้เล่นเดินเข้าห้อง ----------

        public sealed class Encounter
        {
            public string Kind = "";
            public int StudentId = -1, RoomIndex = -1;
            public string ItemId = "", DecorId = "";
            /// <summary>ฉากทักอย่างเดียว ไม่มีตัวเลือกให้ตอบ</summary>
            public bool Reaction => Kind != null && Kind.StartsWith("react_");
        }

        /// <summary>เหตุผลที่ยังเข้าห้องนี้ไม่ได้ (คีย์ข้อความ) · null = เข้าได้</summary>
        public static string EnterBlocker(GameState s, int index)
        {
            if (!ValidRoom(s, index) || s.player == null) return "game.room.why.none";
            if (IsOwn(s, index)) return "game.rooms.why.own";
            if (s.study?.graduated == true) return "game.room.why.none";
            var inv = Get(s, index);
            if (inv == null) return "game.room.why.none";
            if (inv.lastVisitTurn != Turn(s) && s.player.energy < EnterEnergy) return "game.room.why.energy";
            return null;
        }

        /// <summary>ค่าพลังงานที่ต้องใช้ตอนเข้าห้องนี้ (เข้าซ้ำในเทิร์นเดิมไม่เสีย)</summary>
        public static int EnterCost(GameState s, int index) => Get(s, index)?.lastVisitTurn == Turn(s) ? 0 : EnterEnergy;

        /// <summary>
        /// เดินเข้าห้อง: ใช้พลังงาน 1 (ครั้งแรกของเทิร์น) แตกของรายคนถ้ายังไม่เคยเข้า แล้วสุ่มว่ามีใครเข้ามาทัก
        /// คืน null ถ้าไม่มีใครเข้ามา · ระบบสิ่งของจะใช้ห้องนี้ก็ต่อเมื่อหน้าจอเรียก Focus ตอนเปิดดูของ
        /// </summary>
        public static Encounter Enter(GameState s, int index, out string error)
        {
            error = EnterBlocker(s, index);
            if (error != null) return null;
            var inv = Get(s, index);
            int turn = Turn(s);
            bool first = inv.lastVisitTurn != turn;
            if (first)
            {
                s.player.energy -= EnterEnergy;
                inv.lastVisitTurn = turn;
                inv.playerVisits++;
            }
            Detail(s, inv, index);
            if (!first) return null;
            var rng = new Random(unchecked(s.seed + turn * 7717 + index * 131));
            // อีเวนต์ที่ตอบโต้ได้เกิดเฉพาะห้องที่สำคัญกับผู้เล่น (มีคนรู้จัก ห้องคู่กัด หรือห้องที่ไม่ไว้ใจผู้เล่น)
            if (Matters(s, inv, index))
                return rng.Next(100) < EncounterChance ? RollEncounter(s, inv, index, rng) : null;
            // ห้องที่ไม่รู้จักใครและเพิ่งเข้าครั้งแรก: บางครั้งมีคนตกใจ สงสัย หรือถามว่ามาทำอะไร (ไม่มีตัวเลือก)
            return inv.playerVisits == 1 && rng.Next(100) < FirstVisitReactChance ? RollReaction(s, index, rng) : null;
        }

        /// <summary>ห้องนี้สำคัญกับผู้เล่น: มีคนในห้องที่รู้จักกันแล้ว เป็นห้องคู่กัดของห้องผู้เล่น หรือไม่ไว้ใจผู้เล่น</summary>
        public static bool Matters(GameState s, RoomInventory inv, int index)
        {
            if (inv == null) return false;
            if (inv.rivalRoom == s.world.playerRoom || (RoomItemSystem.EnsureOwn(s)?.rivalRoom ?? -1) == index) return true;
            if (inv.attitude <= -15) return true;
            return Students(s, index).Any(st => PeopleSystem.FindStudentRelation(s, st.id)?.known == true);
        }

        public static readonly string[] Reactions = { "react_surprised", "react_curious", "react_question" };

        /// <summary>คนในห้องที่ยังไม่รู้จักผู้เล่นเห็นคนแปลกหน้าเดินเข้ามา: ฉากสั้น ๆ ไม่มีผลกับค่าใด ๆ</summary>
        static Encounter RollReaction(GameState s, int index, Random rng)
        {
            var present = Present(s, index);
            if (present.Count == 0) return null;
            return new Encounter { Kind = Reactions[rng.Next(Reactions.Length)], StudentId = present[rng.Next(present.Count)].id, RoomIndex = index };
        }

        /// <summary>แตกโต๊ะเก้าอี้เป็นรายคนตอนผู้เล่นเข้าห้องครั้งแรก (สภาพรายคนกระจายรอบค่าเฉลี่ยที่จำลองมาตลอด)</summary>
        static void Detail(GameState s, RoomInventory inv, int index)
        {
            if (inv.detailed) { RoomItemSystem.SyncUnits(s, inv, index); return; }
            inv.detailed = true;
            RoomItemSystem.SyncUnits(s, inv, index);
            RoomItemSystem.Score(inv);
        }

        // ---------- คนที่อยู่ในห้องและกำลังทำอะไร ----------

        /// <summary>กิจกรรมของ NPC เทิร์นนี้ (Student.doing จาก NpcLifeSystem) ที่ทำให้ไม่อยู่ในห้อง</summary>
        static readonly string[] AwayDoings = { "library", "club", "sport", "canteen", "council", "clique_sports_drill" };
        internal const int AwayPenalty = 35;
        internal static bool IsAway(Student st) => st != null && Array.IndexOf(AwayDoings, st.doing) >= 0;

        static int VibeCrowd(string vibe)
        {
            switch (vibe)
            {
                case "chill": case "rowdy": return 2;
                case "artsy": case "studious": case "civic": return 1;
                case "sporty": return -2;
                default: return 0;
            }
        }

        /// <summary>
        /// จำนวนคนในห้องเทิร์นนี้ 2–8 คน: ห้องสายชิลกับสายป่วนนั่งเล่นในห้องเยอะ ห้องสายกีฬาออกไปสนามจนเหลือน้อย
        /// วันศุกร์คนอยู่ห้องมากกว่า วันจันทร์ไปชุมนุมกันจึงน้อยกว่า และสุ่มเพิ่มลดได้อีก 1 คน (เทิร์นเดียวกันได้เท่าเดิม)
        /// </summary>
        public static int PresentCount(GameState s, int index)
        {
            var inv = Get(s, index);
            int day = s.clock?.day ?? 0;
            int jitter = (int)(Hash(s.seed, Turn(s) * 31 + index, 0x7C3) % 3u) - 1;
            return Clamp(4 + VibeCrowd(inv?.vibe) + (day == 2 ? 1 : day == 0 ? -1 : 0) + jitter, 2, 8);
        }

        /// <summary>
        /// คนที่อยู่ในห้องตอนนี้ (ได้คนชุดเดิมทั้งเทิร์น เทิร์นใหม่เปลี่ยนชุด)
        /// คนที่เทิร์นนี้ไปห้องสมุด ชุมนุม สนาม หรือโรงอาหาร มีโอกาสอยู่ในห้องน้อย · คนที่ผู้เล่นรู้จักและสนิทถูกเลือกก่อน
        /// max ไม่ระบุ = ตามจำนวนคนของห้องเทิร์นนี้ (PresentCount)
        /// </summary>
        public static List<Student> Present(GameState s, int index, int max = -1)
        {
            int turn = Turn(s);
            if (max < 0) max = PresentCount(s, index);
            return Students(s, index)
                .Select(st =>
                {
                    var rel = PeopleSystem.FindStudentRelation(s, st.id);
                    int score = (int)(Hash(s.seed, turn * 101 + index, st.id) % 45u) + (rel != null && rel.known ? 20 + rel.close / 4 : 0);
                    if (IsAway(st)) score -= AwayPenalty;
                    return (st, score);
                })
                .OrderByDescending(x => x.score).ThenBy(x => x.st.id).Take(max).Select(x => x.st).ToList();
        }

        /// <summary>กิจกรรมในห้องทั้งหมดที่ ActivityOf คืนได้ (ทุกตัวมีข้อความ game.rooms.doing.*)</summary>
        public static readonly string[] Activities = { "sulk", "nap", "cram", "tutor", "review", "study_group", "read", "sing", "draw", "prank",
            "phone", "make_up", "organize", "gossip", "argue", "sport_talk", "snack", "club_prep", "chat", "board_game", "water_plants",
            "watch_fish", "map", "experiment", "tidy" };

        static bool HasTrait(Student st, params string[] ids) => st.traits != null && st.traits.Any(t => Array.IndexOf(ids, t) >= 0);

        /// <summary>
        /// คนนี้กำลังทำอะไรในห้อง (คีย์ game.rooms.doing.*) คิดใหม่ทุกเทิร์น
        /// 1. ความต้องการก่อน: มีปัญหาหรืออารมณ์แย่ = นั่งเหม่อ เครียดมาก = ฟุบหลับ
        /// 2. สิ่งที่ NPC ตั้งใจทำเทิร์นนี้ (Student.doing จากเป้าหมายของ NPC แก๊ง ปัญหา ความขยัน กลุ่ม)
        /// 3. ของประจำห้องดึงคนที่นิสัยเข้ากันไปใช้ (มุมเกม คาราโอเกะ มุมต้นไม้ ตู้ปลา มุมขนม) และคนรักความเรียบร้อยช่วยเก็บห้อง
        /// </summary>
        public static string ActivityOf(GameState s, Student st, RoomInventory inv)
        {
            uint h = Hash(s.seed ^ 0x2D9, Turn(s), st.id);
            int r = (int)(h % 100u);
            if (st.depressed || (!string.IsNullOrEmpty(st.problem) && st.problem != "worried_exam" && st.problem != "failed_exam") || st.mood < 30)
                return "sulk";
            if (st.stress >= 75 && r < 60) return "nap";

            string doing = st.doing ?? "";
            string baseAct;
            switch (doing)
            {
                case "cramming": baseAct = "cram"; break;
                case "studying": case "library": baseAct = HasTrait(st, "kind", "considerate") && st.study >= 70 ? "tutor" : "review"; break;
                case "clique_study_circle": baseAct = "study_group"; break;
                case "reading": baseAct = "read"; break;
                case "art": case "clique_creative_jam": baseAct = HasTrait(st, "expressive", "funny") ? "sing" : "draw"; break;
                case "prank": case "clique_chaos_game": baseAct = "prank"; break;
                case "phone": baseAct = "phone"; break;
                case "rest": baseAct = "nap"; break;
                case "reconcile": baseAct = "make_up"; break;
                case "leadership": case "council": case "clique_civic_plan": baseAct = "organize"; break;
                case "clique_hangout_gossip": baseAct = "gossip"; break;
                case "clique_friction": baseAct = "argue"; break;
                case "sport": case "clique_sports_drill": baseAct = "sport_talk"; break;
                case "canteen": baseAct = "snack"; break;
                case "club": baseAct = "club_prep"; break;
                default: baseAct = HasTrait(st, "talkative", "sociable", "funny") ? "gossip" : "chat"; break;
            }

            bool busy = baseAct == "cram" || baseAct == "study_group" || baseAct == "make_up" || baseAct == "argue" || baseAct == "tutor";
            if (!busy && inv?.decor != null)
            {
                var good = inv.decor.Where(d => d.condition >= 35).Select(d => d.id).ToList();
                bool playful = baseAct == "chat" || baseAct == "gossip" || baseAct == "phone" || baseAct == "prank" || baseAct == "snack";
                int pull = (int)((h >> 8) % 100u);
                if (playful && good.Contains("game_corner") && pull < 45) return "board_game";
                if ((playful || baseAct == "draw" || baseAct == "sing") && (good.Contains("karaoke_set") || good.Contains("music_corner")) && pull < 40) return "sing";
                if (good.Contains("plant_corner") && HasTrait(st, "kind", "considerate", "meticulous") && pull < 40) return "water_plants";
                if (good.Contains("fish_tank") && (baseAct == "chat" || baseAct == "nap") && pull < 35) return "watch_fish";
                if (good.Contains("snack_corner") && playful && pull < 35) return "snack";
                if (good.Contains("book_corner") && (baseAct == "review" || baseAct == "read") && pull < 40) return "read";
                if (good.Contains("world_map") && pull < 20) return "map";
                if (good.Contains("mini_lab") && (baseAct == "review" || baseAct == "chat") && pull < 25) return "experiment";
            }
            if (!busy && (inv?.vibe == "civic" || HasTrait(st, "meticulous", "perfectionist")) && (int)((h >> 16) % 100u) < 25) return "tidy";
            return baseAct;
        }

        static Encounter RollEncounter(GameState s, RoomInventory inv, int index, Random rng)
        {
            var present = Present(s, index);
            if (present.Count == 0) return null;
            int att = Attitude(s, index);
            var vibe = SchoolRoomsCatalog.Vibe(inv.vibe);
            bool rival = inv.rivalRoom == s.world.playerRoom
                || (Get(s, s.world.playerRoom)?.rivalRoom ?? -1) == index;
            var own = RoomItemSystem.EnsureOwn(s);
            var goodDecor = inv.decor?.Where(d => d.condition >= 50).ToList() ?? new List<RoomDecorRuntime>();
            var messy = inv.items.Where(x => !RoomItemSystem.HasUnits(x) && RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition)
                && RoomDamageCatalog.WearOf(x.id) != null).OrderBy(x => x.condition).ToList();
            var lend = own?.items.Where(x => !RoomItemSystem.HasUnits(x) && RoomItemSystem.DefOf(x).DecayKind == ItemDecayKind.Consumable
                && x.condition >= 45 && (inv.items.Find(z => z.id == x.id)?.condition ?? 100) < 40).ToList() ?? new List<RoomItemRuntime>();
            bool playful = vibe.Id == "sporty" || vibe.Id == "rowdy" || goodDecor.Any(d => d.id == "game_corner" || d.id == "karaoke_set" || d.id == "music_corner");

            var kinds = new List<(string kind, int w)>();
            if (att > -30) kinds.Add(("chat", 30));
            if (att > -10) kinds.Add(("play", playful ? 30 : 15));
            if (goodDecor.Count > 0 && att > -20) kinds.Add(("show_decor", 18));
            if (messy.Count > 0 && att > -30) kinds.Add(("help_tidy", vibe.Id == "civic" || vibe.Id == "studious" ? 26 : 14));
            if (lend.Count > 0 && att > -20) kinds.Add(("borrow", 12));
            if (att <= -15) kinds.Add(("suspicious", 40));
            if (rival) kinds.Add(("taunt", 28));
            if (kinds.Count == 0) return null;
            int total = kinds.Sum(k => k.w), r = rng.Next(total);
            string pick = kinds[kinds.Count - 1].kind;
            foreach (var k in kinds) { r -= k.w; if (r < 0) { pick = k.kind; break; } }

            Student who = present[0];
            if (pick == "taunt" || pick == "suspicious")
                who = present.OrderByDescending(z => z.bullyArchetype > 0 ? 1 : 0).ThenBy(z => rng.Next()).First();
            else if (pick == "help_tidy")
                who = present.OrderByDescending(z => z.traits != null && z.traits.Any(t => Array.IndexOf(TidyTraits, t) >= 0) ? 1 : 0)
                    .ThenBy(z => rng.Next()).First();
            else
            {
                // คนที่รู้จักกันแล้วเป็นคนเข้ามาหาก่อน
                var known = present.Where(z => PeopleSystem.FindStudentRelation(s, z.id)?.known == true).ToList();
                who = known.Count > 0 ? known[rng.Next(known.Count)] : present[rng.Next(present.Count)];
            }

            var e = new Encounter { Kind = pick, StudentId = who.id, RoomIndex = index };
            if (pick == "show_decor") e.DecorId = goodDecor[rng.Next(goodDecor.Count)].id;
            else if (pick == "help_tidy") e.ItemId = messy[0].id;
            else if (pick == "borrow") e.ItemId = lend[rng.Next(lend.Count)].id;
            return e;
        }

        public static Student StudentOf(GameState s, Encounter e)
            => e != null && e.StudentId >= 0 && e.StudentId < s.world.students.Count ? s.world.students[e.StudentId] : null;

        /// <summary>พลังงานที่ใช้ถ้าตอบรับ</summary>
        public static int EncounterEnergy(Encounter e)
            => e == null ? 0 : e.Kind == "play" || e.Kind == "help_tidy" ? 2 : e.Kind == "chat" ? 1 : 0;

        public static string EncounterBlocker(GameState s, Encounter e)
        {
            int energy = EncounterEnergy(e);
            return s.player.energy < energy ? Loc.Format("game.people.act.no_energy", energy) : null;
        }

        /// <summary>ชื่อของในประโยค (ของประจำห้องหรือของในห้อง)</summary>
        public static string EncounterThing(Encounter e)
            => !string.IsNullOrEmpty(e.DecorId) ? Loc.Get("game.rooms.decor." + e.DecorId)
            : !string.IsNullOrEmpty(e.ItemId) ? Loc.Get("game.room.item." + e.ItemId) : "";

        /// <summary>
        /// ตอบอีเวนต์ในห้อง · accept = ปุ่มบน (ตอบรับ / ตอบโต้ / อธิบาย) · false = ปุ่มล่าง (ไว้คราวหน้า / ยิ้มรับ / เดินออก)
        /// ผลลัพธ์ใช้รูปแบบเดียวกับการ์ดคำชวน (NpcInviteSystem.InviteResult) เพื่อแสดงเป็นการ์ดผลลัพธ์
        /// </summary>
        public static NpcInviteSystem.InviteResult Resolve(GameState s, Encounter e, bool accept)
        {
            var res = new NpcInviteSystem.InviteResult();
            var st = StudentOf(s, e);
            var inv = Get(s, e?.RoomIndex ?? -1);
            if (st == null || inv == null) return res;
            if (accept && EncounterBlocker(s, e) != null) { res.Headline = EncounterBlocker(s, e); return res; }
            var p = s.player;
            int turn = Turn(s);
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, st);
            SocialSystem.EnsureNpcMind(s, st, rel);
            bool wasKnown = rel.known;
            int close0 = rel.close, trust0 = rel.trust, resp0 = rel.respect;
            int hap0 = p.happiness, energy0 = p.energy, conduct0 = p.conduct, pop0 = p.recognition;
            string nick = GameText.Nick(st);
            string thing = EncounterThing(e);
            string head = "game.rooms.enc.res." + e.Kind + (accept ? "" : ".no");
            var rng = new Random(unchecked(s.seed + turn * 389 + st.id * 17 + (accept ? 1 : 2)));

            void Meet()
            {
                rel.known = true;
                rel.lastTalkTurn = turn;
            }

            p.energy -= accept ? EncounterEnergy(e) : 0;
            switch (e.Kind)
            {
                case "chat":
                    if (accept)
                    {
                        Meet();
                        SocialSystem.AddClose(rel, 4);
                        rel.npcHappiness = Clamp(rel.npcHappiness + 3);
                        NpcLifeSystem.AddMood(st, 3);
                        TurnEngine.AddHappiness(p, 2);
                        inv.attitude += 3;
                    }
                    break;
                case "play":
                    if (accept)
                    {
                        Meet();
                        SocialSystem.AddClose(rel, 5);
                        rel.npcHappiness = Clamp(rel.npcHappiness + 5);
                        NpcLifeSystem.AddMood(st, 5);
                        TurnEngine.AddHappiness(p, 4);
                        p.fatigue = Clamp(p.fatigue + 2);
                        inv.attitude += 4;
                    }
                    break;
                case "show_decor":
                    if (accept)
                    {
                        Meet();
                        SocialSystem.AddClose(rel, 2);
                        NpcLifeSystem.AddMood(st, 3);
                        TurnEngine.AddHappiness(p, 1);
                        inv.attitude += 3;
                    }
                    break;
                case "help_tidy":
                    if (accept)
                    {
                        Meet();
                        var x = inv.items.Find(z => z.id == e.ItemId);
                        if (x != null) RoomItemSystem.SetCondition(x, x.condition + 15);
                        RoomItemSystem.Score(inv);
                        SocialSystem.AddClose(rel, 3);
                        rel.respect = Clamp(rel.respect + 3);
                        p.conduct = Clamp(p.conduct + 1);
                        p.fatigue = Clamp(p.fatigue + 1);
                        inv.attitude += 6;
                        Note(inv, s, "player_helped", st.id, item: e.ItemId);
                    }
                    break;
                case "borrow":
                    if (accept)
                    {
                        Meet();
                        var own = RoomItemSystem.EnsureOwn(s);
                        var mine = own?.items.Find(z => z.id == e.ItemId);
                        var theirs = inv.items.Find(z => z.id == e.ItemId);
                        if (mine != null) RoomItemSystem.SetCondition(mine, mine.condition - 8);
                        if (theirs != null) RoomItemSystem.SetCondition(theirs, theirs.condition + 10);
                        RoomItemSystem.Score(inv);
                        RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom);
                        SocialSystem.AddClose(rel, 4);
                        rel.trust = Clamp(rel.trust + 3);
                        inv.attitude += 5;
                        Note(inv, s, "player_lent", st.id, item: e.ItemId);
                    }
                    break;
                case "suspicious":
                    if (accept)
                    {
                        int speech = p.skills != null && p.skills.Length > 0 ? p.skills[0] : 0;
                        bool ok = rng.Next(100) < Clamp(40 + speech / 2 + rel.close / 3 - rel.hate / 3, 10, 90);
                        Meet();
                        if (ok) { inv.attitude += 6; SocialSystem.AddClose(rel, 1); }
                        else { inv.attitude -= 2; rel.respect = Clamp(rel.respect - 1); }
                        head = "game.rooms.enc.res.suspicious" + (ok ? "" : ".fail");
                    }
                    break;
                case "taunt":
                    if (accept)
                    {
                        Meet();
                        p.recognition = Clamp(p.recognition + 1);
                        TurnEngine.AddHappiness(p, 1);
                        rel.respect = Clamp(rel.respect + 2);
                        SocialSystem.AddClose(rel, -2);
                        inv.attitude -= 4;
                    }
                    else
                    {
                        p.conduct = Clamp(p.conduct + 1);
                        inv.attitude += 1;
                    }
                    break;
            }
            if (!accept && e.Kind != "taunt")
            {
                if (rel.known) SocialSystem.AddClose(rel, -1);
                NpcLifeSystem.AddMood(st, -1);
                inv.attitude -= e.Kind == "borrow" ? 2 : 1;
            }
            inv.attitude = Clamp(inv.attitude, -100, 100);
            if (!wasKnown && rel.known) TurnEngine.AddFeed(s, "Users", "game.feed.met_student", "s:" + st.id, "r:" + Math.Max(0, st.room));
            SocialSystem.SyncRelationExtremesAndStatuses(s, st, rel);
            NpcBrainSystem.ObserveReply(st, accept);

            res.Headline = Loc.Format(head, nick, thing, GameText.RoomLabel(s.world.rooms[e.RoomIndex]));
            void Fx(int who, string dim, int d) { if (d != 0) res.Effects.Add((who, dim, d)); }
            Fx(st.id, "close", rel.close - close0);
            Fx(st.id, "trust", rel.trust - trust0);
            Fx(st.id, "respect", rel.respect - resp0);
            Fx(-1, "happiness", p.happiness - hap0);
            Fx(-1, "conduct", p.conduct - conduct0);
            Fx(-1, "popularity", p.recognition - pop0);
            Fx(-1, "energy", p.energy - energy0);
            res.Ok = true;
            return res;
        }

        // ---------- ของประจำห้อง ----------

        /// <summary>เหตุผลที่ยังใช้ของประจำห้องชิ้นนี้ไม่ได้ (คีย์ข้อความ) · null = ใช้ได้</summary>
        public static string DecorBlocker(GameState s, int index, string decorId)
        {
            var inv = Get(s, index);
            var d = inv?.decor?.Find(z => z.id == decorId);
            var def = SchoolRoomsCatalog.DecorOf(decorId);
            if (d == null || def == null || s.player == null) return "game.room.why.none";
            if (d.usedTurn == Turn(s)) return "game.room.why.int_done";
            if (d.condition < 15) return "game.room.why.broken";
            if (s.player.energy < def.Energy) return "game.room.why.energy";
            return null;
        }

        public sealed class DecorOutcome
        {
            public bool Ok, Worn;
            public int Happiness, Popularity, Conduct, Energy, Condition, Attitude;
        }

        /// <summary>ใช้ของประจำห้อง · ของชำรุด (ต่ำกว่า 35) ได้ผลครึ่งเดียว · ใช้ของห้องคนอื่นแล้วท่าทีห้องนั้นขยับ</summary>
        public static DecorOutcome UseDecor(GameState s, int index, string decorId)
        {
            var o = new DecorOutcome();
            if (DecorBlocker(s, index, decorId) != null) return o;
            var inv = Get(s, index);
            var d = inv.decor.Find(z => z.id == decorId);
            var def = SchoolRoomsCatalog.DecorOf(decorId);
            var p = s.player;
            int hap0 = p.happiness, pop0 = p.recognition, con0 = p.conduct, en0 = p.energy, cond0 = d.condition, att0 = inv.attitude;
            o.Worn = d.condition < 35;
            int Half(int v) => o.Worn && v > 0 ? (v + 1) / 2 : v;
            d.usedTurn = Turn(s);
            p.energy -= def.Energy;
            if (def.Happiness != 0) TurnEngine.AddHappiness(p, Half(def.Happiness));
            if (def.Fatigue != 0) p.fatigue = Clamp(p.fatigue + (def.Fatigue < 0 ? -Half(-def.Fatigue) : def.Fatigue));
            if (def.Popularity != 0) p.recognition = Clamp(p.recognition + Half(def.Popularity));
            if (def.Conduct != 0) p.conduct = Clamp(p.conduct + Half(def.Conduct));
            d.condition = Clamp(d.condition + (def.Care > 0 ? def.Care : -2), 5, 100);
            if (!IsOwn(s, index))
            {
                inv.attitude = Clamp(inv.attitude + def.Attitude, -100, 100);
                if (def.Care > 0) Note(inv, s, "player_decor", s.player.studentId, item: decorId);
            }
            o.Ok = true;
            o.Happiness = p.happiness - hap0;
            o.Popularity = p.recognition - pop0;
            o.Conduct = p.conduct - con0;
            o.Energy = p.energy - en0;
            o.Condition = d.condition - cond0;
            o.Attitude = inv.attitude - att0;
            return o;
        }

        // ---------- ปฏิกิริยาของห้องต่อสิ่งที่ผู้เล่นทำในห้อง ----------

        /// <summary>ผู้เล่นโต้ตอบของในห้องคนอื่น (RoomInteractSystem): ช่วยดูแลห้อง = ห้องนั้นชอบขึ้น ทำตัวน่าสงสัย = ระแวง</summary>
        internal static void OnPlayerInteract(GameState s, RoomDamageCatalog.InteractDef def)
        {
            var inv = Focused(s);
            if (inv == null || def == null) return;
            int d = 1 + (def.Care > 0 || def.Tone == "civic" ? 2 : 0) - (def.Suspicion > 0 ? 3 : 0);
            inv.attitude = Clamp(inv.attitude + d, -100, 100);
        }

        /// <summary>ผู้เล่นทำของในห้องคนอื่นเสีย (RoomRiskSystem) · มีคนเห็น = ห้องนั้นไม่พอใจมาก และเป็นเรื่องในห้อง</summary>
        internal static void OnPlayerDamaged(GameState s, string itemId, int severity, bool seen)
        {
            var inv = Focused(s);
            if (inv == null) return;
            if (!seen)
            {
                Note(inv, s, "unknown_damage", item: itemId);
                return;
            }
            inv.attitude = Clamp(inv.attitude - (4 + severity * 3), -100, 100);
            Note(inv, s, "player_damaged", s.player.studentId, item: itemId);
        }

        // ---------- คำชวนไปห้อง (NpcInviteSystem kind room_visit) ----------

        /// <summary>เพื่อนต่างห้องที่สนิทพอและห้องเขาไม่ได้ไม่ชอบผู้เล่น ชวนไปเที่ยวห้องได้</summary>
        public static bool CanInviteToRoom(GameState s, Student st, Relation rel)
            => st != null && rel != null && rel.close >= 30 && ValidRoom(s, st.room) && !IsOwn(s, st.room)
            && Get(s, st.room) is { } inv && Attitude(s, st.room) > -10 && inv.lastVisitTurn != Turn(s);

        /// <summary>ตอบรับคำชวนไปห้อง: เพื่อนพาเดินดูห้อง ห้องนั้นต้อนรับผู้เล่นมากขึ้น และเข้าห้องนี้ซ้ำในเทิร์นนี้ได้ฟรี</summary>
        public static string GuestVisit(GameState s, Student host)
        {
            var inv = Get(s, host.room);
            if (inv == null) return "";
            inv.attitude = Clamp(inv.attitude + 6, -100, 100);
            inv.lastVisitTurn = Turn(s);
            inv.playerVisits++;
            Detail(s, inv, host.room);
            Note(inv, s, "guest", host.id);
            var vibe = SchoolRoomsCatalog.Vibe(inv.vibe);
            var decor = inv.decor?.FirstOrDefault();
            return decor == null
                ? Loc.Get("game.rooms.vibe." + vibe.Id + ".desc")
                : Loc.Format("game.rooms.guest.detail", Loc.Get("game.rooms.vibe." + vibe.Id + ".desc"), Loc.Get("game.rooms.decor." + decor.id));
        }
    }
}
