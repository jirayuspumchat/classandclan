using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ส่วนเสริมสภานักเรียน: นโยบายรัฐบาลมีผลรายสัปดาห์, สิทธิพิเศษตามตำแหน่ง,
    /// มินิเกมปราศรัย/ดีเบตหาเสียง, ข่าวและดราม่าช่วงหาเสียง
    /// </summary>
    public static partial class StudentCouncilSystem
    {
        // ---------- นโยบายรัฐบาลมีผลจริง (ทุกวันจันทร์) ----------

        static bool GovernmentRunning(GameState state)
        {
            var c = state.council;
            return c != null && c.govParty >= 0 && c.govYear == YearOf(state) && c.approval >= 30
                && PartyAt(state, c.govParty) != null;
        }

        /// <summary>
        /// พรรครัฐบาลกำลังทำนโยบายนี้อยู่ไหม · canteen sports uniform club ได้ผลตอนใช้ห้องที่เกี่ยวข้อง ไม่ใช่ได้เปล่าทุกวันจันทร์
        /// (docs/zone2-3-rooms.md ส่วนที่ 6.5)
        /// </summary>
        public static bool PolicyActive(GameState state, string policy)
            => GovernmentRunning(state) && PartyAt(state, state.council.govParty).policies.Contains(policy);

        static void ApplyPolicies(GameState state)
        {
            if (!GovernmentRunning(state)) return;
            var gov = PartyAt(state, state.council.govParty);
            var p = state.player;
            foreach (var pol in gov.policies)
            {
                switch (pol)
                {
                    // ห้องที่เกี่ยวข้องยังไม่เปิด นโยบายจึงให้ผลรายสัปดาห์แบบเดิมไปก่อน
                    case "canteen" when !CommonRoomSystem.NewRoomsOpen: p.health = Clamp(p.health + 1, 0, 100); break;
                    case "sports" when !CommonRoomSystem.NewRoomsOpen: TurnEngine.AddHappiness(p, 1); break;
                    case "uniform" when !CommonRoomSystem.NewRoomsOpen: p.conduct = Clamp(p.conduct + 1, 0, 100); break;
                    case "club" when !CommonRoomSystem.NewRoomsOpen: p.money += 40; break;
                    case "wifi": p.energy = Math.Min(p.energyMax, p.energy + 1); break;
                    case "library": p.study = Clamp(p.study + 1, 0, 100); break;
                }
            }
        }

        // ---------- คำสัญญาที่ผูกกับห้องจริง ----------

        /// <summary>ห้องที่นโยบายนี้สัญญาว่าจะทำให้ดีขึ้น ("" = ไม่ได้พูดถึงห้องไหน)</summary>
        public static string PolicyPlace(string policy)
        {
            switch (policy)
            {
                case "canteen": return PlaceCatalog.PlaceCafeteria;
                case "sports": return PlaceCatalog.PlaceSports;
                case "club": return PlaceCatalog.PlaceClubZone;
                case "library": return PlaceCatalog.PlaceLibrary;
                default: return "";
            }
        }

        public const int PromiseStep = 5, PromiseKept = 3, PromiseBroken = -5;

        static void TakePromises(GameState state, Party gov)
        {
            var list = Ensure(state).promises = new List<PromiseSnapshot>();
            if (!CommonRoomSystem.NewRoomsOpen || gov?.policies == null || state.places == null) return;
            foreach (var policy in gov.policies)
            {
                string place = PolicyPlace(policy);
                if (place.Length > 0)
                    list.Add(new PromiseSnapshot { policy = policy, placeId = place, conditionAtStart = RoomItemSystem.ComputeRoomCondition(state, place) });
            }
        }

        /// <summary>ห้องที่รัฐบาลปีนี้สัญญาไว้เปลี่ยนไปเท่าไรแล้ว</summary>
        public static List<(string placeId, int change)> PromiseChanges(GameState state)
        {
            var list = new List<(string, int)>();
            if (state.council?.promises == null || state.places == null || state.council.govYear != YearOf(state)) return list;
            foreach (var x in state.council.promises)
                if (x != null && CommonRoomSystem.IsCommon(x.placeId))
                    list.Add((x.placeId, RoomItemSystem.ComputeRoomCondition(state, x.placeId) - x.conditionAtStart));
            return list;
        }

        /// <summary>ทบทวนผลงาน: ห้องที่สัญญาไว้ดีขึ้นจริงคนนิยมเพิ่ม แย่ลงคนนิยมลด</summary>
        static int ReviewPromises(GameState state, SessionOutcome o)
        {
            int delta = 0;
            foreach (var x in PromiseChanges(state))
            {
                o.Promises.Add(x);
                delta += x.change >= PromiseStep ? PromiseKept : x.change <= -PromiseStep ? PromiseBroken : 0;
            }
            return delta;
        }

        // ---------- สิทธิพิเศษตามตำแหน่ง (ปีละครั้ง เฉพาะพรรครัฐบาล) ----------

        public static string[] RoleActChoices(string role)
        {
            switch (role)
            {
                case "president": return new[] { "fair", "tutor", "clean" };
                case "vice": return new[] { "mediate" };
                case "secretary": return new[] { "minutes" };
                case "treasurer": return new[] { "fund" };
                case "pr": return new[] { "promo" };
                default: return new string[0];
            }
        }

        public static string PlayerRole(GameState state)
        {
            int mine = PlayerParty(state);
            return mine < 0 ? "" : RoleOf(state, mine, state.player.studentId);
        }

        public const int RoleActCost = 2;

        public static bool RoleActAvailable(GameState state)
        {
            var c = state.council;
            if (c == null || !GovernmentRunning(state)) return false;
            if (PlayerParty(state) != c.govParty) return false;
            return RoleActChoices(PlayerRole(state)).Length > 0;
        }

        public static bool RoleActUsedThisYear(GameState state) => state.council.roleActYear == YearOf(state);

        public static Fail RoleAct(GameState state, string choice)
        {
            if (!RoleActAvailable(state)) return Fail.NotMember;
            var c = state.council;
            if (c.roleActYear == YearOf(state)) return Fail.Used;
            if (!RoleActChoices(PlayerRole(state)).Contains(choice)) return Fail.NotMember;
            var p = state.player;
            if (p.energy < RoleActCost) return Fail.Energy;
            p.energy -= RoleActCost;
            c.roleActYear = YearOf(state);
            int hap = 0, rec = 0, study = 0, conduct = 0, health = 0, money = 0, appr = 0;
            switch (choice)
            {
                case "fair": hap = 6; rec = 3; appr = 5; break;
                case "tutor": study = 4; rec = 2; appr = 5; break;
                case "clean": conduct = 4; health = 2; rec = 3; appr = 6; break;
                case "mediate": hap = 3; conduct = 2; rec = 2; appr = 4; break;
                case "minutes": study = 3; rec = 2; appr = 3; break;
                case "fund": money = 150; appr = 3; break;
                case "promo": rec = 5; hap = 2; appr = 3; break;
            }
            if (hap > 0) TurnEngine.AddHappiness(p, hap);
            p.recognition = Clamp(p.recognition + rec, 0, 100);
            p.study = Clamp(p.study + study, 0, 100);
            p.conduct = Clamp(p.conduct + conduct, 0, 100);
            p.health = Clamp(p.health + health, 0, 100);
            p.money += money;
            c.approval = Clamp(c.approval + appr, 0, 100);
            TurnEngine.AddFeed(state, "Trophy", "game.council.feed.roleact", "k:game.council.ract." + choice);
            return Fail.None;
        }

        // ---------- มินิเกมปราศรัย / ดีเบต ----------

        public static bool IsRally(int action) => action == 0 || action == 3;
        public static int RallyRounds(int action) => action == 3 ? 5 : 3;
        public const int RallyMaxPerRound = 4;

        public static Fail RallyBegin(GameState state, int action)
        {
            int idx = PlayerParty(state);
            if (PartyAt(state, idx) == null) return Fail.NotMember;
            if (!CampaignOpen(state)) return Fail.Closed;
            if (!IsRally(action)) return Fail.Closed;
            var c = Ensure(state);
            if (c.actionTurn[action] == state.clock.Turn + 1) return Fail.Used;
            if (state.player.energy < CampaignCost[action]) return Fail.Energy;
            state.player.energy -= CampaignCost[action];
            c.actionTurn[action] = state.clock.Turn + 1;
            return Fail.None;
        }

        /// <summary>ครึ่งหนึ่งถามเรื่องที่คนกำลังพูดถึงในโรงเรียน คนที่เดินดูห้องต่าง ๆ มาก่อนจึงเดาคำถามได้</summary>
        public static string RallyAsk(GameState state, int action, int round)
        {
            var hot = SchoolIssueSystem.HotPolicies(state);
            if (hot.Count > 0 && Hash(state.seed, state.clock.Turn, action * 10 + round, 70) % 2 == 0) return hot[round % hot.Count];
            return Policies[(int)(Hash(state.seed, state.clock.Turn, action * 10 + round, 71) % (uint)Policies.Length)];
        }

        public static List<string> RallyOptions(GameState state, int action, int round)
        {
            var party = PartyAt(state, PlayerParty(state));
            string asked = RallyAsk(state, action, round);
            var opts = new List<string>();
            if (Hash(state.seed, state.clock.Turn, action * 10 + round, 72) % 10 < 7) opts.Add(asked);
            if (party != null) foreach (var pol in party.policies) if (!opts.Contains(pol) && opts.Count < 3) opts.Add(pol);
            int k = 0;
            while (opts.Count < 3 && k < 20)
            {
                string t = Policies[(int)(Hash(state.seed, state.clock.Turn, action * 10 + round, 73 + k) % (uint)Policies.Length)];
                if (!opts.Contains(t)) opts.Add(t);
                k++;
            }
            foreach (var t in Policies) if (opts.Count < 3 && !opts.Contains(t)) opts.Add(t);
            return opts.OrderBy(t => Hash(state.seed, state.clock.Turn + round, Array.IndexOf(Policies, t), 74)).ToList();
        }

        static int SkillOfPlayer(GameState state, int action)
        {
            int sk = Array.IndexOf(GameCatalog.Skills, CampaignSkill[action]);
            return sk >= 0 && sk < state.player.skills.Length ? state.player.skills[sk] : 10;
        }

        /// <summary>ผู้เล่นเคยเก็บหลักฐานเรื่องที่ตอบ และตอบตรงคำถาม คนฟังจึงเชื่อมากขึ้น</summary>
        public static bool RallyProof(GameState state, int action, int round, string picked)
            => picked == RallyAsk(state, action, round) && SchoolIssueSystem.HasProofFor(state, picked);

        /// <summary>ตอบคำถามผู้ฟัง: ตรงประเด็น 2 · มีหลักฐานเรื่องนั้น 1 · พรรคเราทำจริงมี 1 · เสน่ห์ตามทักษะและความนิ่งบนเวที 1 (รวม 0-4)</summary>
        public static int RallyPick(GameState state, int action, int round, string picked)
        {
            var party = PartyAt(state, PlayerParty(state));
            int pts = 0;
            if (picked == RallyAsk(state, action, round)) pts += 2;
            if (RallyProof(state, action, round, picked)) pts += 1;
            if (party != null && party.policies.Contains(picked)) pts += 1;
            int skill = SkillOfPlayer(state, action) + AuditoriumSystem.CharmBonus(state);
            if (Hash(state.seed, state.clock.Turn, action * 10 + round, 75 + Array.IndexOf(Policies, picked)) % 100 < 25 + skill) pts += 1;
            return Math.Min(RallyMaxPerRound, pts);
        }

        public static int RallyFinish(GameState state, int action, int total)
        {
            var p = PartyAt(state, PlayerParty(state));
            if (p == null) return 0;
            int gain = Math.Max(1, 3 + total / 2 + SkillOfPlayer(state, action) / 15 + AuditoriumSystem.EndRally(state));
            p.campaign += gain;
            int max = RallyRounds(action) * RallyMaxPerRound;
            state.player.recognition = Clamp(state.player.recognition + (total * 10 >= max * 7 ? 2 : 1), 0, 100);
            TurnEngine.AddFeed(state, "Megaphone", "game.council.feed.campaign", "k:game.council.act." + CampaignActions[action], "n:" + gain);
            return gain;
        }

        // ---------- ข่าวและดราม่าช่วงหาเสียง ----------

        public static readonly string[] DramaIds = { "rumor", "poster", "endorse" };
        static int DramaWeek(string id) => id == "rumor" ? 3 : id == "poster" ? 4 : 5;

        public static string[] DramaChoices(string id)
        {
            switch (id)
            {
                case "rumor": return new[] { "clarify", "ignore", "counter" };
                case "poster": return new[] { "repaint", "report", "revenge" };
                default: return new[] { "promise", "decline", "ask" };
            }
        }

        public static int DramaCost(string choice) => choice == "repaint" ? 2 : choice == "ask" ? 1 : 0;

        static string DramaKey(int year, string id) => "y" + year + ":" + id;

        public static string PendingDrama(GameState state) =>
            Active(state) && state.council != null ? state.council.pendingDrama ?? "" : "";

        static void ExtrasOnTurn(GameState state)
        {
            var c = state.council;
            int w = state.clock.week, d = state.clock.day, year = YearOf(state);
            if (d != 0) return;
            ApplyPolicies(state);
            if (TermInYear(w) != 1 || !CampaignOpen(state)) return;
            int wk = WeekInTerm(w);

            // ข่าวพรรคอื่น
            if (wk >= 2 && wk <= 5)
            {
                var others = ActiveParties(state).Where(i => i != PlayerParty(state) && state.world.parties[i].registered).ToList();
                if (others.Count > 0)
                {
                    int i = others[(int)(Hash(state.seed, w, year, 81) % (uint)others.Count)];
                    int kind = (int)(Hash(state.seed, w, year, 82) % 3u);
                    var op = state.world.parties[i];
                    op.campaign = Math.Max(0, op.campaign + (kind == 0 ? 3 : kind == 1 ? -3 : 2));
                    TurnEngine.AddFeed(state, "Megaphone", "game.council.feed.news." + kind, PartyName(state, i));
                }
            }

            // ดราม่าที่ผู้เล่นต้องตัดสินใจ
            if (!string.IsNullOrEmpty(c.pendingDrama) || PlayerParty(state) < 0) return;
            foreach (var id in DramaIds)
            {
                if (wk != DramaWeek(id) || c.dramaDone.Contains(DramaKey(year, id))) continue;
                c.pendingDrama = id;
                TurnEngine.AddFeed(state, "Flag", "game.council.feed.drama_today", "k:game.council.drama." + id + ".title");
                return;
            }
        }

        public sealed class DramaOutcome
        {
            public string Id, Choice;
            public int Delta;
            public bool Good;
        }

        public static DramaOutcome ChooseDrama(GameState state, string choice)
        {
            var c = state.council;
            string id = c.pendingDrama;
            if (string.IsNullOrEmpty(id) || !DramaChoices(id).Contains(choice)) return null;
            var p = state.player;
            int cost = DramaCost(choice);
            if (p.energy < cost) return null;
            p.energy -= cost;
            var party = PartyAt(state, PlayerParty(state));
            int year = YearOf(state);
            c.dramaDone.Add(DramaKey(year, id));
            c.pendingDrama = "";
            int delta = 0;
            uint roll = Hash(state.seed, state.clock.Turn, id.Length, 90 + choice.Length) % 100u;
            int Skill(string name)
            {
                int sk = Array.IndexOf(GameCatalog.Skills, name);
                return sk >= 0 && sk < p.skills.Length ? p.skills[sk] : 10;
            }
            switch (choice)
            {
                case "clarify": delta = roll < 35 + Skill("speech") ? 5 : 1; break;
                case "ignore": delta = -2; break;
                case "counter":
                    if (roll < 25 + Skill("cunning")) delta = 7;
                    else { delta = -6; p.conduct = Clamp(p.conduct - 1, 0, 100); }
                    break;
                case "repaint": delta = 3; break;
                case "report": delta = 1; p.conduct = Clamp(p.conduct + 1, 0, 100); break;
                case "revenge":
                    p.conduct = Clamp(p.conduct - 2, 0, 100);
                    delta = roll < 50 ? 5 : -3;
                    break;
                case "promise": delta = 5; break;
                case "decline": delta = 1; p.recognition = Clamp(p.recognition + 1, 0, 100); break;
                case "ask": delta = 3; p.recognition = Clamp(p.recognition + 1, 0, 100); break;
            }
            if (party != null) party.campaign = Math.Max(0, party.campaign + delta);
            TurnEngine.AddFeed(state, "Megaphone", "game.council.feed.drama_done", "k:game.council.drama." + id + ".title", "n:" + delta);
            return new DramaOutcome { Id = id, Choice = choice, Delta = delta, Good = delta >= 0 };
        }

        public static void AutoResolveDrama(GameState state)
        {
            string id = PendingDrama(state);
            if (id.Length == 0) return;
            ChooseDrama(state, id == "rumor" ? "ignore" : id == "poster" ? "report" : "decline");
            state.council.pendingDrama = "";
        }

        /// <summary>พรรค NPC ต้องมีสมาชิกเป็นนักเรียน NPC จริงอย่างน้อย target คน: เติมจากคนไม่สังกัดที่จุดยืนใกล้ที่สุด</summary>
        static void TopUpMembers(GameState state, int idx, int target)
        {
            int have = Members(state, idx).Count;
            if (have >= target) return;
            var st = Stance(state, idx);
            int myId = state.player.studentId;
            var pool = state.world.students
                .Where(s => s != null && s.id != myId && s.party < 0 && s.grade >= 2 && !SocialSystem.IsGraduatedOrInactive(s))
                .OrderBy(s => (s.liberty - st.l) * (s.liberty - st.l) + (s.activity - st.a) * (s.activity - st.a) + (s.equality - st.e) * (s.equality - st.e))
                .Take(target - have).ToList();
            foreach (var s in pool)
            {
                s.party = idx;
                s.loyalty = 30 + (int)(Hash(state.seed, s.id, idx, 17) % 50u);
            }
        }

        // ---------- ห้องเกียรติยศ ----------

        public static List<HallEntry> HallOfFame(GameState state) =>
            state.council?.hall ?? new List<HallEntry>();
    }
}
