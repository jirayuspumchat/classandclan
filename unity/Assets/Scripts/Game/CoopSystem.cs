using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สหกรณ์โรงเรียน (docs/zone2-3-rooms.md ส่วนที่ 4.2): กระเป๋า 6 ช่อง ของแต่ละชิ้นมีประโยชน์ที่ห้องอื่น
    /// ของเก็บใน SocialState.inventory เดิม รายการของอยู่ใน SocialCatalog.Items
    /// </summary>
    public static class CoopSystem
    {
        const string Place = PlaceCatalog.PlaceCoop;
        public const int BagSlots = 6, ShiftEnergy = 8, ShiftBasePay = 70, ShiftMaxTips = 40, ShiftCustomers = 3;
        public const int ShareStep = 100, ShareCap = 500, LastShareWeek = 18, SpecialOff = 30, MemberOff = 10, WrapClose = 2;
        public const int InhalerRest = 4, OutOfStock = 3;

        public static CoopState Get(GameState s) => s?.places == null ? null : s.places.coop ??= new CoopState();
        static List<InventoryStack> Bag(GameState s) => SocialSystem.Ensure(s).inventory;

        // ---------- กระเป๋า ----------

        public static int Count(GameState s, string id) => Bag(s).Where(x => x.itemId == id).Sum(x => x.count);
        public static int BagUsed(GameState s) => Bag(s).Where(x => Def(x.itemId) != null).Sum(x => x.count);
        public static bool BagFull(GameState s) => BagUsed(s) >= BagSlots;
        public static SocialCatalog.ItemDef Def(string id) => SocialCatalog.Items.FirstOrDefault(i => i.Id == id);
        public static bool IsGift(SocialCatalog.ItemDef d) => d != null && (d.Category == "gift" || d.Category == "card");
        public static string Name(string id) => Loc.Get("game.soc.item." + id);
        /// <summary>ของขวัญที่อยู่ในกระเป๋า ให้คนได้จากหน้าของคนนั้น</summary>
        public static int GiftCount(GameState s) => Bag(s).Where(x => IsGift(Def(x.itemId))).Sum(x => x.count);

        public static void Put(GameState s, string id, int n = 1)
        {
            var bag = Bag(s);
            var stack = bag.Find(x => x.itemId == id);
            if (stack == null) bag.Add(stack = new InventoryStack { itemId = id });
            stack.count += n;
        }

        public static bool Take(GameState s, string id)
        {
            var bag = Bag(s);
            var stack = bag.Find(x => x.itemId == id && x.count > 0);
            if (stack == null) return false;
            if (--stack.count <= 0) bag.Remove(stack);
            return true;
        }

        /// <summary>ผลของเรื่องในห้อง: ได้ของเข้ากระเป๋า (ถ้ามีที่) หรือใช้ของออกไป</summary>
        internal static void AddItem(GameState s, string id, int n, RoomOutcome o)
        {
            for (int i = 0; i < -n; i++) Take(s, id);
            for (int i = 0; i < n && !BagFull(s); i++) Put(s, id);
            if (n > 0 && o != null) o.Note = Loc.Format("game.coop.note.got", Name(id));
        }

        // ---------- ซื้อของ ----------

        public static int BuyEnergy(GameState s) => RoomActs.Bad(s, RoomSubZone.CoopCounter) && !RoomActs.Did(s, "coop_buy") ? 1 : 0;

        /// <summary>ชั้นที่วางของชิ้นนี้โทรมจนไม่มีของขาย</summary>
        static bool ShelfEmpty(GameState s, SocialCatalog.ItemDef d)
        {
            switch (d.Id)
            {
                case "materials": case "posterkit": return RoomActs.Bad(s, RoomSubZone.CoopStationery);
                case "uniform": return RoomActs.Bad(s, RoomSubZone.CoopUniform);
                case "water": return RoomActs.Bad(s, RoomSubZone.CoopSnacks);
                default: return d.Category == "gift" && RoomActs.Bad(s, RoomSubZone.CoopGifts);
            }
        }

        /// <summary>ของที่หมดไปในสัปดาห์นี้เพราะห้องเก็บของโทรม</summary>
        public static bool SoldOut(GameState s, string id)
        {
            if (!RoomActs.Bad(s, RoomSubZone.CoopStock)) return false;
            var rng = new Random(unchecked(s.seed * 421 + s.clock.week * 8191));
            return SocialCatalog.Items.OrderBy(_ => rng.Next()).Take(OutOfStock).Any(d => d.Id == id);
        }

        /// <summary>ของขวัญลดราคาประจำสัปดาห์ ชั้นขนมดีมี 2 อย่าง โทรมไม่มีเลย</summary>
        public static List<string> Specials(GameState s)
        {
            int n = 1 + RoomActs.Zone(s, RoomSubZone.CoopSnacks);
            if (n <= 0) return new List<string>();
            var rng = new Random(unchecked(s.seed * 977 + s.clock.week * 12289));
            return SocialCatalog.Items.Where(d => d.Category == "gift").OrderBy(_ => rng.Next()).Take(n).Select(d => d.Id).ToList();
        }

        public static bool OnSpecial(GameState s, string id) => Specials(s).Contains(id) && !RoomActs.DidThisWeek(s, "coop_special_" + id);

        public static int PriceOf(GameState s, SocialCatalog.ItemDef d)
        {
            int price = d.Price;
            if (d.Id == "materials" && RoomActs.Good(s, RoomSubZone.CoopStationery)) price = 35;
            if (d.Id == "uniform" && RoomActs.Good(s, RoomSubZone.CoopUniform)) price = 20;
            if (d.Id == "posterkit" && StudentCouncilSystem.PolicyActive(s, "club")) price /= 2;
            if (OnSpecial(s, d.Id)) price = price * (100 - SpecialOff) / 100;
            if (Get(s).shares > 0 && RoomActs.Good(s, RoomSubZone.CoopCounter)) price = price * (100 - MemberOff) / 100;
            return RoomActs.Price(s, price);
        }

        public static string BuyBlocker(GameState s, SocialCatalog.ItemDef d)
        {
            if (ShelfEmpty(s, d)) return "game.coop.why.shelf_empty";
            if (SoldOut(s, d.Id)) return "game.coop.why.sold_out";
            if (BagFull(s)) return "game.coop.why.bag_full";
            return RoomActs.Blocker(s, BuyEnergy(s), PriceOf(s, d));
        }

        public static RoomOutcome Buy(GameState s, SocialCatalog.ItemDef d)
        {
            var o = new RoomOutcome();
            if (BuyBlocker(s, d) != null) return o;
            int price = PriceOf(s, d);
            bool special = OnSpecial(s, d.Id);
            RoomActs.Pay(s, BuyEnergy(s), price, DaySlot.None, "coop_buy");
            if (special) RoomActs.Count(s, "coop_special_" + d.Id);
            Put(s, d.Id);
            o.Ok = true;
            o.Text = Loc.Format("game.coop.res.bought", Name(d.Id));
            RoomActs.Finish(s, Place, "coop_buy");
            return o;
        }

        // ---------- ใช้ของในกระเป๋า ----------

        /// <summary>ของชิ้นนี้ผู้เล่นใช้เองได้จากกระเป๋าไหม ที่เหลือใช้ตามห้องหรือให้คนอื่น</summary>
        public static bool SelfUse(string id) => id == "inhaler" || id == "electrolyte" || id == "plaster" || id == "uniform" || id == "supplies";

        public static string UseBlocker(GameState s, string id)
        {
            if (Count(s, id) == 0) return "game.coop.why.none_in_bag";
            switch (id)
            {
                case "inhaler": return RoomActs.Did(s, "use_inhaler") ? RoomActs.WhyUsed : s.player.fatigue <= 0 ? "game.coop.why.not_tired" : null;
                case "electrolyte": return !AilmentSystem.Has(s, AilmentSystem.Stomach) ? "game.coop.why.no_stomach" : AilmentSystem.TurnsLeft(s) <= 1 ? "game.coop.why.almost_well" : null;
                case "plaster": return AilmentSystem.Has(s, AilmentSystem.Wound) ? null : "game.coop.why.no_wound";
                case "uniform": return Get(s).spareReady ? "game.coop.why.wearing" : null;
                case "supplies": return NeedySupply(s) == null ? "game.coop.why.room_stocked" : null;
                default: return "game.coop.where." + id;
            }
        }

        /// <summary>ของใช้หมดในห้องเรียนของผู้เล่นที่ใกล้หมดที่สุด</summary>
        static RoomItemRuntime NeedySupply(GameState s)
            => RoomItemSystem.Ensure(s, PlaceCatalog.PlaceClassroom)?.items
                .Where(x => RoomItemSystem.DefOf(x).DecayKind == ItemDecayKind.Consumable && x.condition < 75).OrderBy(x => x.condition).FirstOrDefault();

        public static RoomOutcome Use(GameState s, string id)
        {
            var o = new RoomOutcome();
            if (UseBlocker(s, id) != null) return o;
            var supply = id == "supplies" ? NeedySupply(s) : null;
            Take(s, id);
            o.Ok = true;
            o.Text = Loc.Get("game.coop.use." + id);
            switch (id)
            {
                case "inhaler": RoomActs.Count(s, "use_inhaler"); RoomActs.Tire(s, -InhalerRest); break;
                case "electrolyte": AilmentSystem.Hasten(s); break;
                case "plaster": AilmentSystem.Cure(s, false); break;
                case "uniform": Get(s).spareReady = true; break;
                case "supplies":
                    foreach (var k in (supply.causes ?? new List<RoomCauseRuntime>()).ToList()) RoomItemSystem.Restore(supply, k.id, 100);
                    o.Text = Loc.Format("game.coop.use.supplies", Loc.Get("game.room.item." + supply.id));
                    RoomActs.Conduct(s, 1);
                    break;
            }
            return o;
        }

        // ---------- หุ้นสหกรณ์ ----------

        static int Term(GameState s) => (s.clock.week - 1) / GameCatalog.TermWeeks + 1;
        static int WeekInTerm(GameState s) => (s.clock.week - 1) % GameCatalog.TermWeeks + 1;

        public static string DepositBlocker(GameState s)
            => Get(s).shares >= ShareCap ? "game.coop.why.share_cap" : WeekInTerm(s) > LastShareWeek ? "game.coop.why.share_late" : s.player.money < ShareStep ? RoomActs.WhyMoney : null;

        public static RoomOutcome Deposit(GameState s)
        {
            var o = new RoomOutcome();
            if (DepositBlocker(s) != null) return o;
            var st = Get(s);
            s.player.money -= ShareStep;
            if (st.shares == 0) { st.shareTerm = Term(s); st.conditionSum = st.conditionWeeks = 0; }
            st.shares += ShareStep;
            o.Ok = true;
            o.Text = Loc.Format("game.coop.res.deposit", st.shares);
            return o;
        }

        /// <summary>ปันผลกี่เปอร์เซ็นต์ตามสภาพร้านเฉลี่ยตั้งแต่ลงหุ้น</summary>
        public static int DividendPercent(GameState s)
        {
            var st = Get(s);
            int avg = st.conditionWeeks > 0 ? st.conditionSum / st.conditionWeeks : RoomItemSystem.ComputeRoomCondition(s, Place);
            return avg >= RoomPillarSystem.BuffAt ? 15 : avg >= RoomPillarSystem.WarnBelow ? 10 : 5;
        }

        internal static void OnMonday(GameState s)
        {
            var st = s?.places?.coop;
            if (st == null || st.shares <= 0) return;
            st.conditionSum += RoomItemSystem.ComputeRoomCondition(s, Place);
            st.conditionWeeks++;
            if (Term(s) == st.shareTerm && WeekInTerm(s) < GameCatalog.TermWeeks) return;
            int pay = st.shares + st.shares * DividendPercent(s) / 100;
            s.player.money += pay;
            TurnEngine.AddFeed(s, "Coin", "game.coop.feed.dividend", "n:" + pay, "n:" + (pay - st.shares));
            st.shares = st.shareTerm = st.conditionSum = st.conditionWeeks = 0;
        }

        // ---------- เข้ากะขายของ ----------

        public static string ShiftBlocker(GameState s) => RoomActs.Blocker(s, ShiftEnergy, slot: DaySlot.After, perWeek: CafeteriaSystem.PaidShift);

        /// <summary>ลูกค้า 3 คนของกะนี้ คนที่มีเรื่องจริงมาก่อน</summary>
        public static List<(RoomSceneDef def, RoomSceneCast cast)> Customers(GameState s)
        {
            var crowd = PlaceNpcPresence.Everyone(s, Place).Concat(SocialSystem.ActiveClassmates(s)).Where(z => z != null && z.id != s.player.studentId)
                .GroupBy(z => z.id).Select(g => g.First()).OrderByDescending(z => PlaceNpcPresence.RankHere(s, z)).ThenBy(z => z.id).Take(24).ToList();
            var list = new List<(RoomSceneDef, RoomSceneCast)>();
            var recent = new List<string>();
            for (int i = 0; i < ShiftCustomers && crowd.Count > 0; i++)
            {
                var rng = RoomActs.Rng(s, "customer", i);
                var order = crowd.OrderBy(z => rng.Next()).ToList();
                var def = RoomSceneSystem.Pick(s, "customer", order, i, recent, out var cast);
                if (def == null) break;
                RoomSceneSystem.Remember(recent, def.Id);
                if (cast.A != null) crowd.Remove(cast.A);
                list.Add((def, cast));
            }
            return list;
        }

        public static bool BeginShift(GameState s)
        {
            if (ShiftBlocker(s) != null) return false;
            RoomActs.Pay(s, ShiftEnergy, 0, DaySlot.After, "coop_shift");
            RoomActs.Count(s, CafeteriaSystem.PaidShift);
            RoomActs.Tire(s, 3);
            return true;
        }

        public static RoomOutcome FinishShift(GameState s, int tips)
        {
            var o = new RoomOutcome { Ok = true };
            int pay = ShiftBasePay + Math.Max(0, Math.Min(ShiftMaxTips, tips));
            s.player.money += pay;
            RoomActs.Teacher(s, CommonRoomSystem.Caretaker(s, Place), tips >= 20 ? 2 : 1, 0, o);
            o.Text = Loc.Get(tips >= 30 ? "game.coop.res.shift_great" : tips >= 10 ? "game.coop.res.shift_good" : "game.coop.res.shift_ok");
            RoomActs.Finish(s, Place, "coop_shift");
            return o;
        }
    }
}
