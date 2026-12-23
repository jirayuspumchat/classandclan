using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    public enum WitnessChoice { Plead, Bribe, LetGo }

    /// <summary>ผลของการกระทำเสี่ยงหนึ่งครั้ง</summary>
    public sealed class RiskOutcome
    {
        public bool Ok, Damaged;
        public string CauseId;
        public int Happiness, Popularity, Fatigue;
        /// <summary>เพื่อนที่เห็นแล้วมาบอกผู้เล่นตรงๆ (-1 = ไม่มี) · คนที่ฟ้องครูไม่บอกผู้เล่น (ครูสืบเงียบ)</summary>
        public int ConfrontId = -1;
        /// <summary>ครูที่เห็นในห้องพักครู (null = ไม่มีใครเห็น) กับสิ่งที่เสียไปทันที</summary>
        public Teacher CaughtBy;
        public int ConductDelta, SuspicionDelta, Paid;
    }

    /// <summary>
    /// การกระทำเสี่ยงกับสิ่งของ (docs/classroom-items-damage-plan.md ส่วนที่ 5)
    /// ได้ค่าสถานะทุกครั้ง ไม่ว่าของจะเสียหรือไม่ · ของเสียแล้วเพื่อนในห้องอาจเห็น
    /// คนที่เห็นตัดสินใจเองจากนิสัยและความสัมพันธ์: เงียบ · มาบอกผู้เล่นตรงๆ · ฟ้องครู (InvestigationSystem)
    /// มาบอกตรงๆ แล้วผู้เล่นขอร้อง ติดสินบน หรือปล่อยไปได้ · แพ้คดีต้องชดใช้ค่าซ่อมเอง
    /// </summary>
    public static class RoomRiskSystem
    {
        public const string IncidentKind = "property_damage", IncidentLabel = "game.room.case", CommonIncidentLabel = "game.room.common.case";
        public const int BribePerSeverity = 60, BribeSuspicion = 6;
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

        /// <summary>ค่าซ่อมของสาเหตุนี้ ใช้เป็นค่าชดใช้และราคาติดสินบน</summary>
        public static int CostOf(string causeId)
        {
            var r = RoomDamageCatalog.RepairFor(causeId);
            return r == null ? 0 : r.Parts + r.Labor;
        }

        public static string Blocker(GameState s, string itemId, int unit, string riskyId)
        {
            var inv = RoomItemSystem.Ensure(s);
            var x = inv?.items.Find(i => i.id == itemId);
            var k = RoomDamageCatalog.RiskyAction(riskyId);
            if (x == null || k == null || k.Item != itemId || s.player == null) return "game.room.why.none";
            if (RoomItemSystem.HasUnits(x) != (unit >= 0) || (RoomItemSystem.HasUnits(x) && unit >= x.units.Count)) return "game.room.why.none";
            if (inv.pendingWitness >= 0) return "game.room.why.witness";
            var t = RoomItemSystem.Target(x, unit);
            return t.lastRiskyTurn == s.clock.Turn ? "game.room.why.risky_busy" : null;
        }

        public static RiskOutcome TryRisky(GameState s, string itemId, int unit, string riskyId)
        {
            var o = new RiskOutcome();
            if (Blocker(s, itemId, unit, riskyId) != null) return o;
            var inv = RoomItemSystem.Ensure(s);
            var x = inv.items.Find(i => i.id == itemId);
            var t = RoomItemSystem.Target(x, unit);
            var k = RoomDamageCatalog.RiskyAction(riskyId);
            var p = s.player;
            int turn = s.clock.Turn;
            t.lastRiskyTurn = turn;
            o.Ok = true;
            if (inv.placeId == PlaceCatalog.PlaceLibrary) LibrarySystem.OnUse(s, riskyId, false);

            // ได้ค่าสถานะทุกครั้ง (ผู้ออกแบบสั่ง 2026-12-15)
            int hap = p.happiness;
            TurnEngine.AddHappiness(p, k.Happiness);
            o.Happiness = p.happiness - hap;
            int pop = p.recognition;
            p.recognition = Clamp(p.recognition + k.Popularity);
            o.Popularity = p.recognition - pop;
            int fat = p.fatigue;
            p.fatigue = Clamp(p.fatigue + k.Fatigue);
            o.Fatigue = p.fatigue - fat;

            int salt = riskyId.Aggregate(17, (h, c) => unchecked(h * 31 + c)) + unit;
            uint roll = Hash(s.seed, turn, salt);
            bool staff = inv.placeId == PlaceCatalog.PlaceTeachersRoom;
            var cause = RoomDamageCatalog.Cause(k.Cause);
            if ((int)(roll % 100u) >= k.DamageChance || cause == null)
            {
                if (staff) StaffRoomSystem.OnRisky(s, o, itemId, k.Severity, k.WitnessChance, (int)((roll >> 16) % 100u));
                return o;
            }
            o.Damaged = true;
            o.CauseId = cause.Id;
            RoomItemSystem.AddDamage(t, cause.Id, cause.DamageMin + (int)((roll >> 8) % (uint)(cause.DamageMax - cause.DamageMin + 1)), byPlayer: true, turn: turn);
            RoomItemSystem.ComputeRoomCondition(s);
            if (staff)
            {
                StaffRoomSystem.OnRisky(s, o, itemId, k.Severity, k.WitnessChance, (int)((roll >> 16) % 100u));
                return o;
            }

            bool visiting = RoomItemSystem.Visiting(s);
            if ((int)((roll >> 16) % 100u) >= k.WitnessChance)
            {
                if (visiting) SchoolRoomsSystem.OnPlayerDamaged(s, itemId, k.Severity, false);
                return o;
            }
            var witnesses = PickWitnesses(s, roll);
            // ห้องคนอื่น: คนห้องนั้นเห็นผู้เล่นทำของเขาเสีย ห้องนั้นไม่พอใจ
            if (visiting) SchoolRoomsSystem.OnPlayerDamaged(s, itemId, k.Severity, witnesses.Count > 0);
            int cost = CostOf(cause.Id);
            foreach (var w in witnesses)
            {
                var decision = Decide(s, w, k.Severity, Hash(s.seed ^ 0x2F1, turn, w.id));
                if (decision == 2)
                {
                    Report(s, inv, w, k.Severity, cost, witnesses.Where(v => v.id != w.id).Select(v => v.id).ToList());
                    o.ConfrontId = -1;
                    return o;
                }
                if (decision == 1 && o.ConfrontId < 0) o.ConfrontId = w.id;
            }
            if (o.ConfrontId >= 0)
            {
                inv.pendingWitness = o.ConfrontId;
                inv.pendingWitnessSeverity = k.Severity;
                inv.pendingWitnessCost = cost;
            }
            return o;
        }

        /// <summary>คนที่เห็น: เพื่อนร่วมห้อง 1–2 คน สุ่มจากคนที่ยังเรียนอยู่</summary>
        static List<Student> PickWitnesses(GameState s, uint roll)
        {
            var peers = RoomItemSystem.Peers(s);
            var list = new List<Student>();
            if (peers.Count == 0) return list;
            int count = 1 + (int)((roll >> 24) % 2u);
            for (int i = 0; i < count && peers.Count > 0; i++)
            {
                int idx = (int)(Hash(s.seed, (int)roll, i) % (uint)peers.Count);
                list.Add(peers[idx]);
                peers.RemoveAt(idx);
            }
            return list;
        }

        /// <summary>
        /// คนที่เห็นตัดสินใจ: 0 = เงียบ · 1 = มาบอกผู้เล่นตรงๆ · 2 = ฟ้องครู
        /// คนชอบทำตามกฎ ซื่อตรง หรือกล้า และคนที่เกลียดผู้เล่นมักฟ้อง · คนสนิทมักมาบอกตรงๆ หรือเงียบ
        /// </summary>
        static int Decide(GameState s, Student w, int severity, uint h)
        {
            var rel = PeopleSystem.FindStudentRelation(s, w.id);
            int close = rel?.close ?? 0, hate = rel?.hate ?? 0;
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(s, w) ?? new string[0]);
            int report = 15 + severity * 10 + hate / 2 - close / 3;
            if (traits.Contains("rule_follower") || traits.Contains("honest") || traits.Contains("brave")) report += 25;
            if (traits.Contains("loyal_bro")) report -= 15;
            int tell = 25 + close / 3 - hate / 4 + (traits.Contains("loyal_bro") ? 15 : 0);
            int roll = (int)(h % 100u);
            if (roll < Clamp(report, 5, 90)) return 2;
            if (roll < Clamp(report, 5, 90) + Clamp(tell, 5, 60)) return 1;
            return 0;
        }

        static void Report(GameState s, RoomInventory inv, Student w, int severity, int cost, List<int> others)
        {
            // ค่าชดใช้เป็นหนี้ของผู้เล่นเสมอ ทำของห้องไหนเสียก็จ่ายตอนตัดสินคดีเหมือนกัน · ห้องส่วนกลางจดไว้ที่ห้องนั้น เงินจะได้เข้างบดูแลห้อง
            if (InvestigationSystem.FileCase(s, w, IncidentKind, CommonRoomSystem.IsCommon(inv.placeId) ? CommonIncidentLabel : IncidentLabel, severity, others))
                (CommonRoomSystem.IsCommon(inv.placeId) ? inv : RoomItemSystem.EnsureOwn(s) ?? inv).owedForDamage += cost;
        }

        public static int BribePrice(RoomInventory inv) => BribePerSeverity * Math.Max(1, inv.pendingWitnessSeverity);

        public static string WitnessBlocker(GameState s, WitnessChoice choice)
        {
            var inv = RoomItemSystem.Ensure(s);
            if (inv == null || inv.pendingWitness < 0) return "game.room.why.none";
            if (choice == WitnessChoice.Bribe && s.player.money < BribePrice(inv)) return "game.room.why.money";
            return null;
        }

        /// <summary>ผู้เล่นตอบเพื่อนที่มาบอกตรงๆ · คืน true = เพื่อนเก็บเรื่องไว้ · false = เพื่อนฟ้องครู หรือยังไม่รู้ (ปล่อยไป)</summary>
        public static bool ResolveWitness(GameState s, WitnessChoice choice)
            => WitnessBlocker(s, choice) == null && Resolve(s, RoomItemSystem.Ensure(s), choice);

        static bool Resolve(GameState s, RoomInventory inv, WitnessChoice choice)
        {
            var w = s.world.students.Find(z => z != null && z.id == inv.pendingWitness);
            int severity = inv.pendingWitnessSeverity, cost = inv.pendingWitnessCost;
            inv.pendingWitness = -1;
            if (w == null) return true;
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, w);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(s, w) ?? new string[0]);
            bool strict = traits.Contains("rule_follower") || traits.Contains("honest");
            uint h = Hash(s.seed ^ 0x51B, s.clock.Turn, w.id);
            int roll = (int)(h % 100u);
            int speech = s.player.skills != null && s.player.skills.Length > 0 ? s.player.skills[0] : 0;
            bool keep;
            switch (choice)
            {
                case WitnessChoice.Plead:
                    keep = roll < Clamp(30 + rel.close / 2 + rel.trust / 4 - rel.hate / 2 + speech / 3 - (strict ? 20 : 0), 5, 90);
                    break;
                case WitnessChoice.Bribe:
                    keep = roll < Clamp(75 - (strict ? 45 : 0) - rel.hate / 3, 5, 90);
                    if (keep)
                    {
                        s.player.money -= BribePrice(inv);
                        HostilitySystem.AddSuspicion(s, BribeSuspicion, null);
                    }
                    else severity = Math.Min(3, severity + 1); // ติดสินบนไม่สำเร็จ เรื่องหนักขึ้น
                    break;
                default:
                    keep = roll < 50;
                    break;
            }
            if (keep) return choice != WitnessChoice.LetGo;
            rel.close = Clamp(rel.close - 3);
            Report(s, inv, w, severity, cost, new List<int>());
            return false;
        }

        /// <summary>ต้นเทิร์น: ผู้เล่นไม่ได้ตอบเพื่อนที่มาบอก ถือว่าปล่อยไป</summary>
        internal static void ExpireWitness(GameState s, RoomInventory inv)
        {
            if (inv.pendingWitness >= 0) Resolve(s, inv, WitnessChoice.LetGo);
        }

        /// <summary>
        /// เรียกจาก InvestigationSystem ตอนตัดสินคดี: คดีทำของเสียที่ผู้เล่นแพ้ ต้องชดใช้ค่าซ่อมด้วยเงินตัวเอง (ไม่ใช้เงินห้อง)
        /// รอดคดีก็ไม่ต้องจ่าย
        /// </summary>
        public static void OnVerdict(GameState s, PendingInvestigation inv, bool escaped)
        {
            if (inv == null || inv.incidentKind != IncidentKind) return;
            Settle(RoomItemSystem.EnsureOwn(s), "game.room.feed.compensation");
            foreach (var room in CommonRoomSystem.Existing(s)) Settle(room, "game.room.feed.compensation_common");

            void Settle(RoomInventory room, string feedKey)
            {
                if (room == null || room.owedForDamage <= 0) return;
                int owed = room.owedForDamage;
                room.owedForDamage = 0;
                if (escaped) return;
                int paid = Math.Min(owed, Math.Max(0, s.player.money));
                s.player.money -= paid;
                if (CommonRoomSystem.IsCommon(room.placeId)) CommonRoomSystem.AddBudget(room, paid);
                else room.classFund += paid;
                TurnEngine.AddFeed(s, "Coin", feedKey, "n:" + paid);
            }
        }
    }
}
