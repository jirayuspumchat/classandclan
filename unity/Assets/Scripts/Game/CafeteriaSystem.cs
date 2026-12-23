using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>เมนูหนึ่งอย่างในโรงอาหาร ค่าที่เห็นยังไม่รวมผลของโซนย่อย</summary>
    public sealed class CafeteriaMeal
    {
        public readonly string Id;
        public readonly int Price, Health, Rest, Happy;
        /// <summary>จานหลัก (วันละ 1) · false = ของหวาน (วันละ 1 แยกกัน)</summary>
        public readonly bool Main;
        public CafeteriaMeal(string id, int price, int health, int rest, int happy, bool main = true)
        { Id = id; Price = price; Health = health; Rest = rest; Happy = happy; Main = main; }
    }

    /// <summary>โต๊ะหนึ่งตัวของวันนี้: ใครนั่ง คุยเรื่องอะไร และนั่งได้ไหม</summary>
    public sealed class CafeteriaTable
    {
        public string Id = "";
        public List<Student> People = new List<Student>();
        public RoomSceneDef Scene;
        public RoomSceneCast Cast;
        /// <summary>เหตุผลที่โต๊ะนี้นั่งไม่ได้ (คีย์ข้อความ) · null = นั่งได้</summary>
        public string Closed;
    }

    /// <summary>
    /// โรงอาหาร (docs/zone2-3-rooms.md ส่วนที่ 4.1): กินข้าว แล้วเลือกว่าพักเที่ยงนี้จะนั่งกับใคร
    /// โต๊ะทั้งสี่มาจากคนที่อยู่โรงอาหารจริงในวันนั้น เรื่องที่คุยมาจากชีวิตจริงของเขา
    /// </summary>
    public static class CafeteriaSystem
    {
        const string Place = PlaceCatalog.PlaceCafeteria;
        public const string Friends = "friends", Group = "group", Garden = "garden", Corner = "corner";
        public const string PaidShift = "paid_shift", TableAct = "caf_table", TreatAct = "caf_treat";
        public const int TableEnergy = 2, ShiftEnergy = 8, ShiftPay = 60, FoodHealthCap = 80;
        public const int TreatPrice = 25, TreatClose = 3, TreatTrust = 1, GroupFame = 40, StomachSalt = 11;
        public const int RumorTruePercent = 75, RumorKeep = 4;

        public static readonly CafeteriaMeal[] Menu =
        {
            new CafeteriaMeal("free", 0, 1, 0, 0),
            new CafeteriaMeal("curry", 25, 1, 2, 0),
            new CafeteriaMeal("order", 40, 2, 3, 1),
            new CafeteriaMeal("big", 55, 2, 5, 1),
            new CafeteriaMeal("sweet", 20, 0, 0, 2, main: false),
        };

        static readonly SocialCatalog.ActivityDef TableDate =
            new SocialCatalog.ActivityDef("cafeteria_table", "", false, TableEnergy, 0, 0, 4, 2, 0, 2, 2, false, null);

        public static CafeteriaState Get(GameState s)
        {
            if (s?.places == null) return null;
            var st = s.places.cafeteria ??= new CafeteriaState();
            st.rumors ??= new List<RoomRumor>();
            st.recentScenes ??= new List<string>();
            return st;
        }

        // ---------- กินข้าว ----------

        public static string MealAct(CafeteriaMeal m) => m.Main ? "caf_meal" : "caf_sweet";
        /// <summary>คิวยาวเมื่อช่องจ่ายเงินโทรม ซื้อข้าวจึงเหนื่อยขึ้น</summary>
        public static int EatEnergy(GameState s) => RoomActs.Bad(s, RoomSubZone.CafCounter) ? 1 : 0;
        public static int PriceOf(GameState s, CafeteriaMeal m) => m.Main && Get(s).freeMeal ? 0 : RoomActs.Price(s, m.Price);

        public static string MealBlocker(GameState s, CafeteriaMeal m)
        {
            if (!m.Main && RoomActs.Bad(s, RoomSubZone.CafDrinks)) return "game.caf.why.no_sweets";
            return RoomActs.Blocker(s, EatEnergy(s), PriceOf(s, m), perTurn: MealAct(m));
        }

        /// <summary>ผลจริงของเมนูนี้วันนี้ รวมโซนย่อย นโยบาย และอาการท้องเสีย</summary>
        public static (int health, int rest, int happy) Effect(GameState s, CafeteriaMeal m)
        {
            int health = m.Main && !AilmentSystem.Has(s, AilmentSystem.Stomach) ? m.Health : 0;
            int rest = m.Rest, happy = m.Happy;
            if (!m.Main) return (health, rest, happy + (RoomActs.Good(s, RoomSubZone.CafDrinks) ? 1 : 0));
            if (RoomActs.Good(s, RoomSubZone.CafStalls)) rest++;
            if (RoomActs.Good(s, RoomSubZone.CafWash)) happy++;
            if (m.Id == "free")
            {
                if (RoomActs.Good(s, RoomSubZone.CafCounter)) rest++;
                if (StudentCouncilSystem.PolicyActive(s, "canteen")) rest += 2;
            }
            return (health, rest, happy);
        }

        /// <summary>จานหรือครัวไม่สะอาด กินจานหลักแล้วเสี่ยงท้องเสีย</summary>
        public static bool Unclean(GameState s) => RoomActs.Bad(s, RoomSubZone.CafStalls) || RoomActs.Bad(s, RoomSubZone.CafWash);

        public static RoomOutcome Eat(GameState s, CafeteriaMeal m)
        {
            var o = new RoomOutcome();
            if (MealBlocker(s, m) != null) return o;
            var fx = Effect(s, m);
            RoomActs.Pay(s, EatEnergy(s), PriceOf(s, m), DaySlot.None, MealAct(m));
            if (m.Main) Get(s).freeMeal = false;
            RoomActs.Heal(s, fx.health, FoodHealthCap);
            RoomActs.Tire(s, -fx.rest);
            TurnEngine.AddHappiness(s.player, fx.happy);
            o.Ok = true;
            o.Text = Loc.Get("game.caf.res." + m.Id);
            if (m.Main && Unclean(s) && AilmentSystem.Risk(s, AilmentSystem.Stomach, Place, salt: StomachSalt))
            {
                SchoolIssueSystem.OnHurt(s, Place);
                o.Note = Loc.Get("game.caf.note.stomach");
                o.Tone = -1;
            }
            RoomActs.Finish(s, Place, MealAct(m));
            return o;
        }

        // ---------- โต๊ะกลางวัน ----------

        /// <summary>โต๊ะของวันนี้ คำนวณจากคนที่อยู่จริง ผลเท่าเดิมทั้งวันจนกว่าความสัมพันธ์จะเปลี่ยน</summary>
        public static List<CafeteriaTable> Tables(GameState s)
        {
            var here = PlaceNpcPresence.Everyone(s, Place).Where(z => !Hostile(s, z)).ToList();
            here.Sort((a, b) => { int c = PlaceNpcPresence.RankHere(s, b).CompareTo(PlaceNpcPresence.RankHere(s, a)); return c != 0 ? c : a.id.CompareTo(b.id); });
            bool few = RoomActs.Bad(s, RoomSubZone.CafTables);
            var used = new HashSet<int>();
            var list = new List<CafeteriaTable>();

            // คนที่กำลังโดนกันออกจากกลุ่มนั่งคนเดียวที่มุมเสา
            var lonely = here.FirstOrDefault(z => z.problem == "lonely" || z.problem == "left_out");
            if (lonely != null) used.Add(lonely.id);

            var friends = here.Where(z => !used.Contains(z.id) && (z.room == MyRoomId(s) || SameClique(s, z) || Close(s, z) >= 35))
                .OrderByDescending(z => Close(s, z) + (SameClique(s, z) ? 20 : 0)).ThenBy(z => z.id).Take(3).ToList();
            foreach (var z in friends) used.Add(z.id);
            list.Add(Table(s, Friends, friends, friends.Count == 0 ? "game.caf.why.no_friends" : null));

            var others = here.Where(z => !used.Contains(z.id)).ToList();
            var lead = others.FirstOrDefault(z => z.room != MyRoomId(s));
            var group = lead == null ? new List<Student>()
                : new[] { lead }.Concat(others.Where(z => z != lead && Together(lead, z))).Concat(others.Where(z => z != lead && !Together(lead, z))).Take(4).ToList();
            bool welcome = s.player.recognition >= GroupFame || group.Any(z => Known(s, z));
            list.Add(Table(s, Group, group, few ? "game.caf.why.few_tables" : group.Count < 2 ? "game.caf.why.no_group" : welcome ? null : "game.caf.why.strangers"));

            list.Add(new CafeteriaTable { Id = Garden, Closed = few ? "game.caf.why.few_tables" : Guests(s).Count == 0 ? "game.caf.why.no_guest" : null });
            list.Add(Table(s, Corner, lonely != null ? new List<Student> { lonely } : new List<Student>(), null));
            return list;
        }

        static CafeteriaTable Table(GameState s, string id, List<Student> people, string closed)
        {
            var t = new CafeteriaTable { Id = id, People = people, Closed = closed };
            if (closed != null) return t;
            t.Scene = RoomSceneSystem.Pick(s, id, people, id.Length, Get(s).recentScenes, out t.Cast);
            if (t.Scene == null) t.Closed = "game.caf.why.no_friends";
            return t;
        }

        static int MyRoomId(GameState s) => s.Me?.room ?? -1;
        static int Close(GameState s, Student z) => PeopleSystem.FindStudentRelation(s, z.id)?.close ?? 0;
        static bool Known(GameState s, Student z) => PeopleSystem.FindStudentRelation(s, z.id)?.known ?? false;
        static bool Hostile(GameState s, Student z) => PeopleSystem.FindStudentRelation(s, z.id) is { } r && HostilitySystem.IsHostileRefusing(r);
        static bool SameClique(GameState s, Student z) => z.cliqueId > 0 && CliqueSystem.IsPlayerInClique(s, z.cliqueId);
        static bool Together(Student a, Student b)
            => (a.cliqueId > 0 && a.cliqueId == b.cliqueId) || a.friend == b.id || a.room == b.room || (a.party >= 0 && a.party == b.party);

        /// <summary>คนที่ชวนมานั่งริมสวนด้วยกันได้วันนี้ คนที่คบกันอยู่มาก่อน</summary>
        public static List<Student> Guests(GameState s)
            => s.relations.Where(r => r != null && r.student >= 0 && r.known && !HostilitySystem.IsHostileRefusing(r) && r.close >= 15)
                .Select(r => (r, z: RoomSceneSystem.StudentById(s, r.student)))
                .Where(x => x.z != null && x.z.id != s.player.studentId && !SocialSystem.IsGraduatedOrInactive(x.z)
                    && !RoomActs.Did(s, "caf_ask_" + x.z.id) && !PlaceNpcPresence.Ill(s, x.z))
                .OrderByDescending(x => x.r.close + (RomanceSystem.IsDating(s, x.z.id) ? 200 : x.r.starred ? 40 : 0)).ThenBy(x => x.z.id)
                .Take(8).Select(x => x.z).ToList();

        /// <summary>โอกาสที่เขาจะมานั่งด้วย บอกผู้เล่นเป็นคำ</summary>
        public static int InviteChance(GameState s, Student z)
        {
            var rel = PeopleSystem.FindStudentRelation(s, z.id);
            int chance = 35 + (rel?.close ?? 0) * 3 / 4 - (rel?.hate ?? 0) / 2 - (z.stress >= 70 ? 10 : 0);
            if (RomanceSystem.IsDating(s, z.id)) chance += 40;
            else if ((RomanceSystem.Link(s, z.id)?.npcFeel ?? 0) >= 40) chance += 20;
            return Math.Max(10, Math.Min(98, chance));
        }

        /// <summary>ชวนหนึ่งคนไปนั่งริมสวน ปฏิเสธแล้ววันนี้ไม่ชวนซ้ำ และยังไม่เสียพักเที่ยง · null = ไม่มา</summary>
        public static CafeteriaTable Invite(GameState s, Student z)
        {
            if (z == null || SitBlocker(s) != null) return null;
            RoomActs.Count(s, "caf_ask_" + z.id);
            if (RoomActs.Rng(s, "invite", z.id).Next(100) >= InviteChance(s, z)) return null;
            return Table(s, Garden, new List<Student> { z }, null);
        }

        public static string SitBlocker(GameState s) => RoomActs.Blocker(s, TableEnergy, slot: DaySlot.Lunch);

        /// <summary>นั่งลงแล้ว: เสียพักเที่ยงกับพลังงาน เรื่องบนโต๊ะเริ่ม ผู้เล่นต้องเลือกหนึ่งทาง</summary>
        public static bool Sit(GameState s, CafeteriaTable t)
        {
            if (t?.Scene == null || t.Closed != null || SitBlocker(s) != null) return false;
            RoomActs.Pay(s, TableEnergy, 0, DaySlot.Lunch, TableAct);
            RoomActs.Tire(s, -RoomActs.Zone(s, RoomSubZone.CafAir));
            if (RoomActs.Bad(s, RoomSubZone.CafWash)) TurnEngine.AddHappiness(s.player, -1);
            RoomSceneSystem.Remember(Get(s).recentScenes, t.Scene.Id);
            return true;
        }

        public static RoomOutcome Choose(GameState s, CafeteriaTable t, int index)
        {
            var o = RoomSceneSystem.Choose(s, t.Scene, t.Cast, index, RoomActs.Good(s, RoomSubZone.CafTables) ? 1 : 0);
            return o.Ok ? AfterTable(s, t, o) : o;
        }

        public static string TreatBlocker(GameState s) => RoomActs.Blocker(s, 0, RoomActs.Price(s, TreatPrice), perTurn: TreatAct);

        /// <summary>เลี้ยงข้าวคนร่วมโต๊ะแทนการเลือกคุยเรื่องนั้น</summary>
        public static RoomOutcome Treat(GameState s, CafeteriaTable t)
        {
            var o = new RoomOutcome();
            if (t?.Cast?.A == null || TreatBlocker(s) != null) return o;
            RoomActs.Pay(s, 0, RoomActs.Price(s, TreatPrice), DaySlot.None, TreatAct);
            RoomActs.Meet(s, t.Cast.A, TreatClose + (t.Cast.A.wealth <= 2 ? 1 : 0), TreatTrust, 0, o);
            o.Ok = true;
            o.Text = Loc.Format("game.caf.res.treat", GameText.Nick(t.Cast.A));
            return AfterTable(s, t, o);
        }

        static RoomOutcome AfterTable(GameState s, CafeteriaTable t, RoomOutcome o)
        {
            // นั่งริมสวนสองคนกับคนที่คบกันหรือชอบกันอยู่ นับเป็นเดต
            if (t.Id == Garden && t.Cast.A != null)
            {
                var link = RomanceSystem.Link(s, t.Cast.A.id);
                bool date = link != null && (link.stage == "dating" || link.playerFeel >= RomanceCatalog.CrushFeel);
                RomanceSystem.OnActivityResolved(s, t.Cast.A, TableDate, date, great: o.Tone > 0, rough: o.Tone < 0);
            }
            RoomActs.Finish(s, Place, TableAct);
            return o;
        }

        // ---------- ข่าวที่ได้ยินมา ----------

        /// <summary>ข่าวถัดไปที่จะได้ยินวันนี้ จริง 3 ใน 4 · null = ไม่มีเรื่องใหม่</summary>
        public static RoomRumor NextRumor(GameState s)
        {
            var st = Get(s);
            if (st == null || st.rumors.Count(r => !r.confirmed) >= RumorKeep) return null;
            var rng = RoomActs.Rng(s, "rumor", 1 + st.rumors.Count);
            var pool = s.world.students.Where(z => !SocialSystem.IsGraduatedOrInactive(z) && z.id != s.player.studentId
                && (z.crushId >= 0 || !string.IsNullOrEmpty(z.problem)) && !st.rumors.Any(r => r.studentId == z.id)).ToList();
            if (pool.Count == 0) return null;
            // คนในรุ่นเดียวกันกับคนที่รู้จักมีคนพูดถึงมากกว่า
            var near = pool.Where(z => z.grade == s.Me.grade || Known(s, z)).ToList();
            var from = near.Count > 0 && rng.Next(4) > 0 ? near : pool;
            var who = from[rng.Next(from.Count)];
            bool truth = rng.Next(100) < RumorTruePercent;
            var r1 = new RoomRumor { kind = string.IsNullOrEmpty(who.problem) || (who.crushId >= 0 && rng.Next(2) == 0) ? "crush" : "problem", truth = truth, turn = s.clock.Turn + 1 };
            r1.studentId = who.id;
            r1.otherId = r1.kind == "crush" ? who.crushId : -1;
            if (truth) return r1;
            // ข่าวผิด: เรื่องจริงของคนอื่นถูกเล่าเป็นเรื่องของคนนี้
            var wrong = s.world.students.Where(z => !SocialSystem.IsGraduatedOrInactive(z) && z.id != who.id && z.id != s.player.studentId && z.grade == who.grade
                && (r1.kind == "crush" ? z.crushId != who.crushId : string.IsNullOrEmpty(z.problem)) && !st.rumors.Any(r => r.studentId == z.id)).ToList();
            if (wrong.Count == 0) { r1.truth = true; return r1; }
            r1.studentId = wrong[rng.Next(wrong.Count)].id;
            if (r1.otherId == r1.studentId) r1.otherId = who.id;
            return r1;
        }

        /// <summary>ได้ยินข่าวใหม่ คืนประโยคที่ได้ยิน · null = ไม่มีข่าว</summary>
        public static string GainRumor(GameState s, bool sure = false)
        {
            var r = NextRumor(s);
            if (r == null) return null;
            var st = Get(s);
            if (sure)
            {
                // เรื่องที่ได้ยินเองหน้ากระจกเป็นเรื่องจริงเสมอ
                if (!r.truth) r = TrueVersion(s, r);
                r.confirmed = true;
            }
            st.rumors.Add(r);
            Trim(st);
            return RumorText(s, r);
        }

        static RoomRumor TrueVersion(GameState s, RoomRumor r)
        {
            var z = s.world.students.FirstOrDefault(x => !SocialSystem.IsGraduatedOrInactive(x) && x.id != s.player.studentId && !Get(s).rumors.Any(k => k.studentId == x.id)
                && (r.kind == "crush" ? x.crushId >= 0 : !string.IsNullOrEmpty(x.problem)));
            if (z == null) return r;
            return new RoomRumor { kind = r.kind, truth = true, turn = r.turn, studentId = z.id, otherId = r.kind == "crush" ? z.crushId : -1 };
        }

        static void Trim(CafeteriaState st)
        {
            while (st.rumors.Count > RumorKeep)
            {
                int old = st.rumors.FindIndex(x => x.confirmed);
                st.rumors.RemoveAt(old >= 0 ? old : 0);
            }
        }

        public static string RumorText(GameState s, RoomRumor r)
        {
            var who = RoomSceneSystem.StudentById(s, r.studentId);
            string nick = who != null ? GameText.Nick(who) : "";
            var other = RoomSceneSystem.StudentById(s, r.otherId);
            return Loc.Format((r.confirmed ? "game.caf.fact." : "game.caf.rumor.") + r.kind, nick, other != null ? GameText.Nick(other) : "");
        }

        /// <summary>ข่าวที่เล่าผิดแล้วผู้เล่นรู้ความจริง</summary>
        public static bool Debunked(RoomRumor r) => r.confirmed && !r.truth;

        /// <summary>คุยกับเจ้าตัวหลังได้ยินข่าว ก็รู้เองว่าจริงไหม</summary>
        public static void CheckRumors(GameState s)
        {
            foreach (var r in s?.places?.cafeteria?.rumors ?? new List<RoomRumor>())
                if (!r.confirmed && PeopleSystem.FindStudentRelation(s, r.studentId) is { } rel && rel.lastTalkTurn + 1 > r.turn) r.confirmed = true;
        }

        /// <summary>ได้ยินเรื่องเดิมซ้ำจากอีกที่ จึงรู้แน่ คืนข่าวที่ยืนยันได้ · null = ไม่มีข่าวค้าง</summary>
        public static RoomRumor ConfirmOne(GameState s)
        {
            CheckRumors(s);
            var r = Get(s)?.rumors.Find(x => !x.confirmed);
            if (r != null) r.confirmed = true;
            return r;
        }

        // ---------- ช่วยร้านข้าว ----------

        public static string ShiftBlocker(GameState s)
            => RoomActs.Blocker(s, ShiftEnergy, slot: DaySlot.After, perWeek: PaidShift);

        public static RoomOutcome Shift(GameState s)
        {
            var o = new RoomOutcome();
            if (ShiftBlocker(s) != null) return o;
            RoomActs.Pay(s, ShiftEnergy, 0, DaySlot.After, "caf_shift");
            RoomActs.Count(s, PaidShift);
            RoomActs.Tire(s, 3);
            s.player.money += ShiftPay;
            Get(s).freeMeal = true;
            RoomActs.Teacher(s, CommonRoomSystem.Caretaker(s, Place), 1, 0, o);
            o.Ok = true;
            o.Text = Loc.Get("game.caf.res.shift");
            RoomActs.Finish(s, Place, "caf_shift");
            return o;
        }
    }
}
