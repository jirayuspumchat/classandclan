using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.School;
using static ClassAndClan.Game.ItemDecayKind;

namespace ClassAndClan.Game
{
    /// <summary>
    /// การกระทำพิเศษของของบางชิ้น (ขายขวด หยอดกระปุก) และการกระทำของระบบสภานักเรียน (แจ้งสภา ซ่อมชั่วคราว) ที่ซ่อนไว้ก่อน
    /// การซ่อมตามสาเหตุอยู่ที่ RoomRepairSystem · การกระทำเสี่ยงอยู่ที่ RoomRiskSystem
    /// </summary>
    public enum RoomAction { Flag, Patch, Recycle, Donate }

    /// <summary>
    /// ระบบสิ่งของในห้องเรียน มาตรฐานเดียวกันทั้ง 90 ห้อง (docs/classroom-items.md · docs/classroom-items-damage-plan.md)
    /// แม่แบบ (RoomItemCatalog) → ของจริงของห้อง (Build) → ชิ้นย่อยรายคน (SyncUnits) → ความเสียหายรายสาเหตุ (RoomDamageCatalog)
    /// สภาพของแต่ละชิ้น = 100 − ความเสียหายรวมของสาเหตุที่ค้างอยู่
    /// </summary>
    public static class RoomItemSystem
    {
        const string Classroom = PlaceCatalog.PlaceClassroom;
        /// <summary>ระบบสภานักเรียน (แจ้งสภา สภาอนุมัติงบวันจันทร์ ซ่อมชั่วคราว) ซ่อนไว้ก่อนตามที่ผู้ออกแบบสั่ง 2026-12-15</summary>
        public const bool CouncilEnabled = false;
        /// <summary>ค่าต่ำกว่านี้แสดงเป็นสีเตือน (#247)</summary>
        public const int WarnBelow = 35;
        public const int DonateAmount = 50, PatchEnergy = 2, PatchBelow = 40, RecycleEnergy = 2;
        internal static int Clamp(int n) => Math.Max(0, Math.Min(100, n));
        internal static int Bound(int n) => Math.Max(15, Math.Min(95, n));
        internal static SchoolProfile Profile(GameState s) => SchoolProfile.Build(s.character?.school, s.character?.province ?? "");
        static bool Core(string id) => id == "board" || id == "av_display" || id == "audio_mic"
            || id == "ac_unit" || id == "student_desks";

        public static RoomItemDef DefOf(RoomItemRuntime x) => RoomItemCatalog.Get(x.id);
        public static bool HasUnits(RoomItemRuntime x) => x?.units != null && x.units.Count > 0;

        /// <summary>
        /// ตัวเลขประจำห้องสำหรับสุ่ม: ห้องเรียนใช้เลขห้อง ห้องส่วนกลางไม่มีเลขห้องจึงรวมรหัสตัวอักษรของชื่อสถานที่
        /// (string.GetHashCode ให้ค่าไม่เท่ากันทุกครั้งที่เปิดเกม ใช้ไม่ได้)
        /// </summary>
        static int RoomSalt(string placeId, int roomId)
            => unchecked(roomId * 7919 + (placeId == Classroom || string.IsNullOrEmpty(placeId) ? 0 : placeId.Aggregate(17, (h, c) => h * 31 + c)));

        /// <summary>สิ่งที่ถูกดูแลจริง: ชิ้นย่อยรายคนเมื่อระบุ unit ไม่อย่างนั้นคือทั้งชิ้น</summary>
        public static RoomCareRuntime Target(RoomItemRuntime x, int unit)
            => unit >= 0 && HasUnits(x) && unit < x.units.Count ? x.units[unit] : (RoomCareRuntime)x;

        static int Average(RoomItemRuntime x) => (int)Math.Round(x.units.Average(u => (double)Clamp(u.condition)));

        /// <summary>คำบอกสภาพ 5 ระดับ 0 = ดีที่สุด · ระดับ 3–4 คือต่ำกว่า 35 ซึ่งใช้สีเตือน</summary>
        public static int Band(int condition) => condition >= 80 ? 0 : condition >= 60 ? 1 : condition >= WarnBelow ? 2 : condition >= 15 ? 3 : 4;
        public static string WordKey(RoomItemDef d, int condition) => "game.room.word." + d.DecayKind + "." + Band(condition);
        /// <summary>ต้องดูแลด่วน: ต่ำกว่าเส้นเตือน หรือต่ำกว่าเส้นที่ของชิ้นนั้นเริ่มมีอาการ (แอร์เริ่มที่ 40)</summary>
        public static bool NeedsCare(RoomItemDef d, int condition) => condition < Math.Max(WarnBelow, d.FaultBelow);

        // ---------- ความเสียหายรายสาเหตุ ----------

        /// <summary>สภาพจากความเสียหายที่ค้าง: 100 − ผลรวม</summary>
        public static void Recompute(RoomCareRuntime c)
        {
            c.causes ??= new List<RoomCauseRuntime>();
            c.causes.RemoveAll(k => k == null || k.damage <= 0 || RoomDamageCatalog.Cause(k.id) == null);
            c.condition = Clamp(100 - c.causes.Sum(k => k.damage));
        }

        /// <summary>เพิ่มความเสียหายให้สาเหตุหนึ่ง (สร้างใหม่ถ้ายังไม่มี) แล้วคิดสภาพใหม่</summary>
        public static void AddDamage(RoomCareRuntime c, string causeId, int amount, bool byPlayer = false, int turn = -1, int culpritId = -1)
        {
            if (amount <= 0 || RoomDamageCatalog.Cause(causeId) == null) return;
            c.causes ??= new List<RoomCauseRuntime>();
            var k = c.causes.Find(x => x.id == causeId);
            if (k == null) c.causes.Add(k = new RoomCauseRuntime { id = causeId, createdTurn = turn });
            else if (k.createdTurn < 0 && turn >= 0) k.createdTurn = turn;
            k.damage += amount;
            k.byPlayer |= byPlayer;
            if (culpritId >= 0 && !byPlayer && k.culpritId < 0) k.culpritId = culpritId;
            Recompute(c);
        }

        /// <summary>ลดความเสียหายของสาเหตุหนึ่ง หมดแล้วเอาสาเหตุออก</summary>
        public static void Restore(RoomCareRuntime c, string causeId, int amount)
        {
            var k = c.causes?.Find(x => x.id == causeId);
            if (k == null) return;
            k.damage -= amount;
            Recompute(c);
        }

        /// <summary>
        /// ตั้งสภาพเป้าหมายให้ชิ้นเดียวหรือชิ้นย่อย: เสียเพิ่มลงที่สาเหตุสึกตามเวลา ดีขึ้นลดจากสาเหตุที่หนักที่สุดก่อน
        /// </summary>
        static void SetCare(RoomCareRuntime c, string itemId, int value)
        {
            Recompute(c);
            int delta = c.condition - Clamp(value);
            if (delta > 0)
            {
                var wear = RoomDamageCatalog.WearOf(itemId);
                if (wear != null) AddDamage(c, wear.Id, delta);
                return;
            }
            int heal = -delta;
            foreach (var k in c.causes.OrderByDescending(x => x.damage).ToList())
            {
                if (heal <= 0) break;
                int take = Math.Min(heal, k.damage);
                k.damage -= take;
                heal -= take;
            }
            Recompute(c);
        }

        /// <summary>
        /// ตั้งสภาพของทั้งชิ้นจากภายนอก (เหตุการณ์ หรือการทดสอบ) · ของรายคนเลื่อนทุกชิ้นย่อยไปทางเดียวกันจนค่าเฉลี่ยถึงเป้า
        /// ห้ามเขียน condition ตรงๆ เพราะสภาพคิดจากความเสียหายรายสาเหตุ
        /// </summary>
        public static void SetCondition(RoomItemRuntime x, int value)
        {
            value = Clamp(value);
            if (!HasUnits(x)) { SetCare(x, x.id, value); return; }
            for (int pass = 0; pass < 4; pass++)
            {
                int delta = value - Average(x);
                if (delta == 0) break;
                foreach (var u in x.units) SetCare(u, x.id, u.condition + delta);
            }
            x.condition = Average(x);
        }

        /// <summary>
        /// แตกความเสียหายเริ่มต้นเป็นสาเหตุ: สึกตามเวลาได้ส่วนใหญ่ สาเหตุอื่นสุ่มได้ส่วนที่เหลือ
        /// ใช้ตอนสร้างห้อง และตอนเปิดเซฟเก่าที่ยังมีแต่ตัวเลขสภาพ
        /// </summary>
        internal static void Seed(RoomCareRuntime c, string itemId, int condition, Random rng)
        {
            c.causes = new List<RoomCauseRuntime>();
            int deficit = 100 - Clamp(condition);
            var wear = RoomDamageCatalog.WearOf(itemId);
            if (deficit <= 0 || wear == null) { c.condition = wear == null ? Clamp(condition) : 100; return; }
            var others = RoomDamageCatalog.CausesOf(itemId).Where(k => !k.IsWear && RoomDamageCatalog.RepairFor(k.Id) != null).ToList();
            if (deficit >= 20 && others.Count > 0 && rng.Next(100) < 55)
            {
                var pick = others[rng.Next(others.Count)];
                int part = Math.Min(deficit / 2, pick.DamageMin + rng.Next(Math.Max(1, pick.DamageMax - pick.DamageMin + 1)));
                c.causes.Add(new RoomCauseRuntime { id = pick.Id, damage = part });
                deficit -= part;
            }
            if (deficit > 0) c.causes.Add(new RoomCauseRuntime { id = wear.Id, damage = deficit });
            Recompute(c);
        }

        /// <summary>เซฟเก่า: ของที่ยังไม่มีรายการสาเหตุแต่สภาพไม่เต็ม ได้สาเหตุตามสภาพเดิม</summary>
        static void MigrateCauses(GameState s, RoomInventory inv)
        {
            foreach (var x in inv.items)
            {
                var targets = HasUnits(x) ? x.units.Cast<RoomCareRuntime>() : new RoomCareRuntime[] { x };
                foreach (var c in targets)
                {
                    if (c.causes != null && c.causes.Count > 0) continue;
                    if (c.condition >= 100) { c.causes ??= new List<RoomCauseRuntime>(); continue; }
                    Seed(c, x.id, c.condition, new Random(unchecked(s.seed + RoomSalt(inv.placeId, inv.roomId) + c.condition * 131 + x.id.Length)));
                }
            }
        }

        // ---------- สร้างห้อง ----------

        static readonly Dictionary<string, int> CatalogCount = RoomItemCatalog.All.GroupBy(d => d.PlaceId).ToDictionary(g => g.Key, g => g.Count());

        /// <summary>เกมเวอร์ชันใหม่เพิ่มของในห้องส่วนกลาง: เซฟเดิมได้ของชิ้นนั้นด้วย สภาพใกล้เคียงกับห้องตอนนี้</summary>
        static void AddNewItems(GameState s, RoomInventory inv)
        {
            if (!CatalogCount.TryGetValue(inv.placeId, out int want) || inv.items.Count >= want) return;
            foreach (var d in RoomItemCatalog.All)
            {
                if (d.PlaceId != inv.placeId || inv.items.Exists(x => x.id == d.Id)) continue;
                var rng = new Random(unchecked(s.seed + RoomSalt(inv.placeId, inv.roomId) + d.Id.Aggregate(17, (h, c) => h * 31 + c)));
                var item = new RoomItemRuntime { id = d.Id };
                Seed(item, d.Id, Bound(inv.condition + rng.Next(-14, 15)), rng);
                inv.items.Add(item);
            }
            inv.condition = Score(inv);
        }

        /// <summary>
        /// ของในห้องเรียนที่ระบบห้องทุกตัวใช้อยู่ตอนนี้: ห้องที่ผู้เล่นกำลังเดินดู (SchoolRoomsSystem) หรือห้องของผู้เล่นเอง
        /// ระบบที่ต้องได้ห้องของผู้เล่นเสมอ (เวลาเดิน ผลต่อผู้เล่น) ใช้ EnsureOwn
        /// ไม่ระบุสถานที่ = ห้องที่เปิดหน้าอยู่ (ห้องส่วนกลางที่เข้าไป หรือห้องเรียน)
        /// </summary>
        public static RoomInventory Ensure(GameState s, string placeId = null)
        {
            placeId ??= CommonRoomSystem.FocusPlace(s);
            if (placeId == Classroom && Visiting(s))
            {
                var visited = SchoolRoomsSystem.Focused(s);
                if (visited != null) return visited;
            }
            return EnsureOwn(s, placeId);
        }

        /// <summary>กำลังเดินดูห้องเรียนของคนอื่นอยู่หรือไม่</summary>
        public static bool Visiting(GameState s)
            => s?.places != null && s.places.visitFocus > 0 && s.places.visitFocus - 1 != s.world?.playerRoom;

        /// <summary>เพื่อนในห้องที่ระบบห้องใช้อยู่ตอนนี้ (พยาน คนที่ช่วย ต้นเหตุ) ไม่รวมผู้เล่น</summary>
        public static List<Student> Peers(GameState s)
            => CommonRoomSystem.Focused(s) ? CommonRoomSystem.StudentsHere(s, CommonRoomSystem.FocusPlace(s))
            : Visiting(s) ? SchoolRoomsSystem.Students(s, s.places.visitFocus - 1) : SocialSystem.ActiveClassmates(s);

        public static RoomInventory EnsureOwn(GameState s, string placeId = Classroom)
        {
            if (s?.world?.buildings == null) return null;
            s.places ??= new PlaceState();
            var rooms = s.places.roomInventories ??= new List<RoomInventory>();
            var inv = rooms.Find(x => x?.placeId == placeId);
            var room = PlaceSystem.SafeMyRoom(s);
            if (placeId == Classroom && room == null) return null;
            int roomId = placeId == Classroom ? room.id : -1;
            if (inv != null && inv.roomId == roomId)
            {
                if (placeId == Classroom) SyncUnits(s, inv, s.world.playerRoom);
                else AddNewItems(s, inv);
                MigrateCauses(s, inv);
                return inv;
            }
            var building = s.world.buildings.Find(b => b?.id == placeId);
            if (!RoomItemCatalog.All.Any(d => d.PlaceId == placeId)) return null;
            // แล็บกับห้องพักครูไม่มีอาคารของตัวเอง เริ่มที่สภาพเดียวกับอาคารเรียน
            int target = building == null ? Profile(s).Condition(Classroom)
                : inv == null ? Clamp(building.condition) : Profile(s).Condition(placeId);
            if (inv != null)
            {
                rooms.Remove(inv);
                if (placeId == Classroom)
                {
                    s.places.classroomIssueLogged = false;
                    // ขึ้นชั้นหรือย้ายห้อง: ห้องเดิมกลับไปเป็นห้องหนึ่งใน 89 ห้อง ของในห้องใหม่มาจากห้องที่จำลองอยู่แล้ว
                    SchoolRoomsSystem.Stash(s, inv);
                }
            }
            var kept = placeId == Classroom ? SchoolRoomsSystem.Take(s, room.id) : null;
            if (kept != null)
            {
                inv = kept;
                inv.placeId = Classroom;
                inv.attitude = 0;
                inv.detailed = true;
                inv.pendingWitness = -1;
                SyncUnits(s, inv, s.world.playerRoom);
                MigrateCauses(s, inv);
            }
            else
            {
                inv = Build(s, placeId, placeId == Classroom ? room : null, placeId == Classroom ? s.world.playerRoom : -1, target);
                if (placeId == Classroom) SchoolRoomsSystem.Dress(s, inv, room, s.world.playerRoom);
            }
            rooms.Add(inv);
            inv.condition = Score(inv);
            if (building != null) building.condition = inv.condition;
            return inv;
        }

        /// <summary>
        /// สร้างของทั้งห้องจากแม่แบบ ใช้ได้กับทุกห้องใน 90 ห้อง · seed กับห้องเดียวกันได้ผลเดิมทุกครั้ง
        /// ห้อง EP และ STEM ได้ของหลักระดับสูงกว่า · ค่าสภาพรวมถูกดึงเข้าหาค่าเป้าหมายของอาคาร
        /// </summary>
        /// detailed = false: ไม่แตกของรายคน (ห้องที่ผู้เล่นยังไม่เคยเข้า) แตกทีหลังตอนเดินเข้าห้องด้วย SyncUnits
        public static RoomInventory Build(GameState s, string placeId, Room room, int roomIndex, int target, bool detailed = true)
        {
            int roomId = room?.id ?? -1;
            var profile = Profile(s);
            var rng = new Random(unchecked(s.seed + RoomSalt(placeId, roomId)));
            bool special = room != null && (room.kind == "ep" || room.kind == "stem");
            var inv = new RoomInventory { placeId = placeId, roomId = roomId, detailed = detailed,
                classFund = 350 + 50 * Math.Sign(profile.BudgetPercent) + (special ? 100 : 0) };
            var seats = room != null && detailed ? SeatIds(s, roomIndex) : new List<int>();
            bool acLogged = s.places != null && s.places.classroomIssueLogged;
            foreach (var d in RoomItemCatalog.All)
            {
                if (d.PlaceId != placeId) continue;
                bool premium = special && Core(d.Id);
                int tier = special ? d.MaxTier : rng.Next(1, Math.Min(2, d.MaxTier) + 1);
                if (premium && d.Id == "student_desks") tier = rng.Next(2, 4);
                int value = Bound(target + (premium ? rng.Next(8, 15) : 0) + rng.Next(-14, 15));
                var x = new RoomItemRuntime { id = d.Id, tier = tier, condition = value,
                    councilFlagged = d.Id == "ac_unit" && acLogged };
                if (d.Units == ItemUnitKind.PerSeat)
                    foreach (int id in seats)
                        x.units.Add(new RoomUnitRuntime { studentId = id, condition = Bound(value + rng.Next(-22, 16)) });
                inv.items.Add(x);
            }
            // ดึงค่าสภาพรวมให้ตรงกับสภาพอาคารเดิม รวมถึงเซฟเก่าที่ต่ำกว่าช่วงปกติ
            for (int pass = 0; pass < 4; pass++)
            {
                int delta = target - ScoreRaw(inv);
                if (delta == 0) break;
                bool bounded = target >= 30 && target <= 90;
                int Shift(int c) => bounded ? Bound(c + delta) : Clamp(c + delta);
                foreach (var x in inv.items)
                {
                    if (HasUnits(x)) foreach (var u in x.units) u.condition = Shift(u.condition);
                    else x.condition = Shift(x.condition);
                }
            }
            // แตกสภาพเป็นสาเหตุ หลังจากนี้สภาพคิดจากสาเหตุเสมอ
            foreach (var x in inv.items)
            {
                if (HasUnits(x)) foreach (var u in x.units) Seed(u, x.id, u.condition, rng);
                else Seed(x, x.id, x.condition, rng);
            }
            Score(inv);
            return inv;
        }

        /// <summary>
        /// นักเรียนที่นั่งในห้องนี้ เรียงผู้เล่นก่อนแล้วตามเลขประจำตัว · อิงห้องปัจจุบันของนักเรียน
        /// ไม่ใช่ช่วงที่นั่งตอนสร้างโลก เพราะช่วงนั้นเปลี่ยนเมื่อขึ้นชั้นหรือย้ายห้อง
        /// </summary>
        public static List<int> SeatIds(GameState s, int roomIndex)
        {
            var ids = new List<int>();
            if (s?.world?.students == null || roomIndex < 0) return ids;
            int me = s.player?.studentId ?? -1;
            foreach (var st in s.world.students)
                if (st != null && st.room == roomIndex && !SocialSystem.IsGraduatedOrInactive(st)) ids.Add(st.id);
            ids.Sort((a, b) => a == me ? -1 : b == me ? 1 : a.CompareTo(b));
            return ids;
        }

        /// <summary>
        /// ให้ชิ้นย่อยรายคนตรงกับรายชื่อในห้องเสมอ: คนเดิมเก็บสภาพเดิม คนใหม่ได้ของสภาพใกล้ค่าเฉลี่ย คนที่ออกไปแล้วเอาออก
        /// </summary>
        internal static void SyncUnits(GameState s, RoomInventory inv, int roomIndex)
        {
            List<int> seats = null;
            foreach (var x in inv.items)
            {
                if (DefOf(x).Units != ItemUnitKind.PerSeat) continue;
                x.units ??= new List<RoomUnitRuntime>();
                seats ??= SeatIds(s, roomIndex);
                if (x.units.Select(u => u.studentId).SequenceEqual(seats)) continue;
                // string.GetHashCode สุ่มต่างกันทุกครั้งที่เปิดเกมบน .NET ใหม่ จึงรวมรหัสตัวอักษรเองให้ได้ค่าเดิมเสมอ
                int salt = x.id.Aggregate(17, (h, c) => unchecked(h * 31 + c));
                var rng = new Random(unchecked(s.seed + RoomSalt(inv.placeId, inv.roomId) + salt));
                int baseline = Clamp(x.condition);
                var next = new List<RoomUnitRuntime>(seats.Count);
                foreach (int id in seats)
                {
                    var u = x.units.Find(v => v.studentId == id);
                    if (u == null)
                    {
                        u = new RoomUnitRuntime { studentId = id };
                        Seed(u, x.id, Clamp(baseline + rng.Next(-12, 13)), rng);
                    }
                    next.Add(u);
                }
                x.units = next;
                if (HasUnits(x)) x.condition = Average(x);
            }
        }

        // ---------- สภาพ ----------

        internal static int ScoreRaw(RoomInventory inv)
        {
            int total = 0, weights = 0, tiers = 0, count = 0;
            foreach (var x in inv.items)
            {
                var d = DefOf(x);
                if (HasUnits(x)) x.condition = Average(x);
                x.condition = Clamp(x.condition);
                x.faultActive = x.condition < d.FaultBelow;
                total += d.Weight * x.condition;
                weights += d.Weight;
                if (Core(x.id)) { tiers += x.tier; count++; }
            }
            int bonus = count == 0 ? 0 : Math.Max(-4, Math.Min(6, (int)Math.Round(5.0 * tiers / count) - 9));
            return Clamp((int)Math.Round((double)total / weights) + bonus);
        }

        internal static int Score(RoomInventory inv)
        {
            foreach (var x in inv.items)
            {
                if (HasUnits(x)) foreach (var u in x.units) Recompute(u);
                else Recompute(x);
            }
            return ScoreRaw(inv);
        }

        public static int ComputeRoomCondition(GameState s, string placeId = null)
        {
            placeId ??= CommonRoomSystem.FocusPlace(s);
            var inv = Ensure(s, placeId);
            // ห้องที่เดินดูอยู่ไม่ใช่อาคารห้องเรียนของผู้เล่น ให้แค่คะแนนห้องนั้น ไม่เขียนทับสภาพอาคาร
            if (placeId == Classroom && Visiting(s)) return inv == null ? -1 : Score(inv);
            var building = s?.world?.buildings?.Find(b => b?.id == placeId);
            if (inv != null) inv.condition = Score(inv);
            if (building == null) return inv == null ? -1 : inv.condition;
            if (inv != null) building.condition = inv.condition;
            return building.condition;
        }

        public static RoomItemRuntime Item(GameState s, string id, string placeId = null)
            => Ensure(s, placeId)?.items.Find(x => x.id == id);

        public static IEnumerable<RoomItemRuntime> ActiveFaults(GameState s, string placeId)
        {
            var inv = Ensure(s, placeId);
            if (inv == null) return Array.Empty<RoomItemRuntime>();
            ComputeRoomCondition(s, placeId);
            return inv.items.Where(x => x.faultActive);
        }

        internal static Random TurnRandom(GameState s, RoomInventory inv, int salt = 0)
            => new Random(unchecked(s.seed + RoomSalt(inv.placeId, inv.roomId) + s.clock.Turn * 104729 + salt * 15485863));

        // ---------- เวลาเดิน ----------

        static int WearAmount(RoomDamageCatalog.CauseDef k, int budget, Random rng)
        {
            int raw = k.DamageMin + rng.Next(k.DamageMax - k.DamageMin + 1);
            // ปัดเศษแบบสุ่ม ทำให้ของที่สึกสัปดาห์ละ 1% ยังรู้สึกถึงงบโรงเรียน
            return (raw * (4 - budget) + rng.Next(4)) / 4;
        }

        /// <summary>ทุกวันจันทร์: สึกตามเวลาทุกชิ้น สาเหตุซ่อมประทังสึกเร็วและอาจหลุด และสาเหตุอื่นสุ่มเกิดโดยมี NPC จริงในห้องเป็นต้นเหตุ</summary>
        /// mischiefBonus = โอกาสเพิ่มของสาเหตุพังจากการใช้ผิด/แกล้ง (นิสัยห้อง) · wearCut = ร้อยละที่สึกน้อยลงเพราะคนในห้องช่วยดูแล
        internal static void WeeklyDamage(GameState s, RoomCareRuntime c, RoomItemDef d, int budget, int entranceScore, List<Student> peers, Random rng,
            int mischiefBonus = 0, int wearCut = 0)
        {
            int turn = s.clock.Turn;
            // สาเหตุที่ซ่อมประทังไว้ (patched) เสื่อมเร็วขึ้นและมีโอกาสหลุดพังซ้ำ!
            if (c.causes != null)
            {
                foreach (var existing in c.causes.ToList())
                {
                    if (!existing.patched) continue;
                    if (rng.Next(100) < 35)
                    {
                        existing.patched = false;
                        AddDamage(c, existing.id, 10, turn: turn);
                    }
                    else AddDamage(c, existing.id, 4, turn: turn);
                }
            }
            foreach (var k in RoomDamageCatalog.CausesOf(d.Id))
            {
                if (k.IsWear)
                {
                    // ของถาวรไม่ได้สึกทุกสัปดาห์
                    if (k.WeeklyChance < 100 && rng.Next(100) >= k.WeeklyChance) continue;
                    int wear = WearAmount(k, budget, rng);
                    if (wearCut != 0 && wear > 0) wear = Math.Max(0, (wear * (100 - wearCut) + rng.Next(100)) / 100);
                    // ของที่ต้องคอยดูแลบางสัปดาห์มีคนช่วยเก็บให้
                    if (d.DecayKind == Upkeep && rng.Next(3) == 0) wear -= 6;
                    if (wear > 0) AddDamage(c, k.Id, wear, turn: turn);
                    else if (wear < 0) Restore(c, k.Id, -wear);
                }
                else
                {
                    bool rough = k.Kind == "vandal" || k.Kind == "misuse";
                    int chance = k.WeeklyChance + (entranceScore < 35 && rough ? 4 : 0) + (rough ? mischiefBonus : 0);
                    if (rng.Next(100) < chance)
                    {
                        int culprit = -1;
                        if ((k.Kind == "misuse" || k.Kind == "vandal") && peers != null && peers.Count > 0)
                        {
                            var mischief = peers.Where(z => z.bullyArchetype > 0).ToList();
                            var pool = mischief.Count > 0 && rng.Next(100) < 65 ? mischief : peers;
                            culprit = pool[rng.Next(pool.Count)].id;
                        }
                        AddDamage(c, k.Id, k.DamageMin + rng.Next(k.DamageMax - k.DamageMin + 1), turn: turn, culpritId: culprit);
                    }
                }
            }
        }

        public static void OnMonday(GameState s)
        {
            SchoolRoomsSystem.Leave(s);
            // ห้องส่วนกลางเดินเวลาแยกจากห้องเรียน (งบ ของสึก คิวซ่อมของครูผู้ดูแล)
            CommonRoomSystem.OnMonday(s);
            var inv = EnsureOwn(s);
            if (inv == null) return;
            var rng = TurnRandom(s, inv);
            int budget = Math.Sign(Profile(s).BudgetPercent);
            int entranceScore = RoomPillarSystem.ZoneScore(s, RoomSubZone.Entrance);
            var peers = SocialSystem.ActiveClassmates(s);
            inv.classFund += 45 + budget * 15;
            foreach (var x in inv.items)
            {
                var d = DefOf(x);
                if (HasUnits(x)) foreach (var u in x.units) WeeklyDamage(s, u, d, budget, entranceScore, peers, rng);
                else WeeklyDamage(s, x, d, budget, entranceScore, peers, rng);
                // ระบบสภาซ่อนไว้ก่อน: เปิดเมื่อมีระบบสภานักเรียน
                if (CouncilEnabled && x.councilFlagged && x.repairReadyTurn < 0 && rng.Next(100) < 50 + budget * 20)
                    x.repairReadyTurn = s.clock.Turn + rng.Next(1, 3);
            }
            RoomRepairSystem.OnMondayTraining(s);
            SchoolRoomsSystem.OnMondayOwn(s, inv, rng);
            ComputeRoomCondition(s);
            RoomItemEffects.Notify(s);
            // อีก 89 ห้องเดินเวลาไปพร้อมกัน (ของสึก คนในห้องดูแล หัวหน้าห้องใช้เงินกองกลาง เด็กข้ามห้องไปมา)
            SchoolRoomsSystem.OnMonday(s);
        }

        internal static void CompleteRepairs(GameState s)
        {
            SchoolRoomsSystem.Leave(s);
            CommonRoomSystem.OnTurnStart(s);
            var inv = EnsureOwn(s);
            if (inv == null) return;
            var rng = TurnRandom(s, inv);
            int turn = s.clock.Turn;
            // ของที่สภาอนุมัติแล้ว (ใช้เมื่อเปิดระบบสภา)
            foreach (var x in inv.items)
            {
                if (x.repairReadyTurn < 0 || x.repairReadyTurn > turn) continue;
                x.repairReadyTurn = -1;
                SetCondition(x, Math.Max(x.condition, rng.Next(85, 96)));
                if (x.councilFlagged)
                {
                    x.councilFlagged = false;
                    if (x.id == "ac_unit") s.places.classroomIssueLogged = false;
                }
                TurnEngine.AddFeed(s, "Wrench", "game.room.fixed", "k:game.room.item." + x.id);
            }
            RoomRepairSystem.AdvanceJobs(s, inv);
            RoomRepairSystem.AdvanceEscalation(s, inv);
            RoomRiskSystem.ExpireWitness(s, inv);
            ComputeRoomCondition(s);
            RoomPillarSystem.OnTurnTick(s);
            RoomLiveSystem.EnsureTraces(s, inv);
            SchoolRoomsSystem.OnTurnStart(s);
        }

        // ---------- การกระทำพิเศษ ----------

        /// <summary>การกระทำพิเศษของชิ้นนี้ที่แสดงในการ์ด · null = ไม่มี (แจ้งสภาไม่แสดงจนกว่าจะเปิดระบบสภา)</summary>
        public static RoomAction? SpecialAction(RoomItemRuntime x)
        {
            var d = DefOf(x);
            if (d.Special.HasValue) return d.Special.Value;
            if (CouncilEnabled && d.RepairChannel == ItemRepairChannel.CouncilBudget)
                return x.councilFlagged ? RoomAction.Patch : RoomAction.Flag;
            return null;
        }

        public static int EnergyCost(RoomAction a) => a == RoomAction.Patch ? PatchEnergy : a == RoomAction.Recycle ? RecycleEnergy : 0;

        /// <summary>เหตุผลที่ยังทำไม่ได้เป็นคีย์ข้อความ game.room.why.* · null = ทำได้</summary>
        public static string Blocker(GameState s, RoomAction action, string id, string placeId = Classroom)
        {
            var inv = Ensure(s, placeId);
            var x = inv?.items.Find(i => i.id == id);
            if (x == null || s.player == null) return "game.room.why.none";
            // ห้องคนอื่น: ไม่ยุ่งกับเงินกองกลางและการซ่อมของห้องนั้น
            if (placeId == Classroom && Visiting(s)) return "game.room.why.visit";
            var p = s.player;
            int turn = s.clock.Turn;
            bool ThisWeek(int at) => at >= 0 && at / SchoolProfile.TurnsPerWeek == turn / SchoolProfile.TurnsPerWeek;
            switch (action)
            {
                case RoomAction.Flag:
                    // เหตุการณ์แอร์พังยังแจ้งสภาได้ (เก็บธงไว้ให้ระบบสภาในอนาคต) แม้ปุ่มจะซ่อน
                    return x.councilFlagged || DefOf(x).RepairChannel != ItemRepairChannel.CouncilBudget ? "game.room.why.none" : null;
                case RoomAction.Patch:
                    if (!CouncilEnabled || !x.councilFlagged) return "game.room.why.none";
                    if (x.lastCaredTurn == turn) return "game.room.why.busy";
                    if (x.condition >= PatchBelow) return "game.room.why.queued";
                    return p.energy < PatchEnergy ? "game.room.why.energy" : null;
                case RoomAction.Recycle:
                    if (DefOf(x).Special != RoomAction.Recycle) return "game.room.why.none";
                    if (ThisWeek(inv.lastRecycleTurn)) return "game.room.why.week";
                    return p.energy < RecycleEnergy ? "game.room.why.energy" : null;
                case RoomAction.Donate:
                    if (DefOf(x).Special != RoomAction.Donate) return "game.room.why.none";
                    if (inv.lastDonationTurn == turn) return "game.room.why.busy";
                    return p.money < DonateAmount ? "game.room.why.money" : null;
            }
            return "game.room.why.none";
        }

        public static bool TryAct(GameState s, RoomAction action, string id = null, string placeId = Classroom)
        {
            if (Blocker(s, action, id, placeId) != null) return false;
            var inv = Ensure(s, placeId);
            var x = inv.items.Find(i => i.id == id);
            var p = s.player;
            int turn = s.clock.Turn;
            var rng = TurnRandom(s, inv, 1);
            p.energy -= EnergyCost(action);
            switch (action)
            {
                case RoomAction.Flag:
                    x.councilFlagged = true;
                    if (id == "ac_unit") s.places.classroomIssueLogged = true;
                    break;
                case RoomAction.Patch:
                    SetCondition(x, x.condition + 15);
                    x.lastCaredTurn = turn;
                    break;
                case RoomAction.Recycle:
                    inv.lastRecycleTurn = turn;
                    inv.classFund += rng.Next(40, 71);
                    foreach (var k in x.causes.ToList()) Restore(x, k.id, rng.Next(35, 51));
                    break;
                case RoomAction.Donate:
                    inv.lastDonationTurn = turn;
                    p.money -= DonateAmount;
                    inv.classFund += DonateAmount;
                    p.recognition = Clamp(p.recognition + 1);
                    p.conduct = Clamp(p.conduct + 1);
                    break;
            }
            ComputeRoomCondition(s, placeId);
            RoomItemEffects.Settle(s, x);
            return true;
        }
    }
}
