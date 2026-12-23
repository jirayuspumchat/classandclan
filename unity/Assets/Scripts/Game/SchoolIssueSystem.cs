using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using Random = System.Random;

namespace ClassAndClan.Game
{
    /// <summary>ใครเป็นคนตัดสินประเด็น: สภานักเรียนทำเองได้ · ต้องให้ครูอนุมัติ · ยื่นข้อเรียกร้องได้อย่างเดียว</summary>
    public enum IssueRoute { Council, Teachers, Demand }

    public sealed class SchoolIssueDef
    {
        public string Id, Policy, Place;
        public IssueRoute Route;
        public RoomSubZone[] Zones = Array.Empty<RoomSubZone>();
        /// <summary>เปิดจากหลักฐานข้อความบนกำแพง ไม่ได้ดูสภาพห้อง</summary>
        public bool FromWall;
    }

    /// <summary>
    /// จุดเสียบของสภานักเรียนเต็มรูปแบบ (แบบเดียวกับ IDressCodeCouncilRules) ยังไม่มีสภาให้ผูก เกมจึงใช้กติกาชั่วคราวใน SchoolIssueSystem
    /// </summary>
    public interface ISchoolIssueCouncilRules
    {
        bool CanSubmit(GameState state, SchoolIssueRuntime issue);
        IssueRoute RouteOf(GameState state, SchoolIssueDef issue);
        /// <summary>true = อนุมัติ · false = ไม่อนุมัติ · null = ยังพิจารณาอยู่</summary>
        bool? Decide(GameState state, SchoolIssueRuntime issue);
    }

    /// <summary>
    /// ประเด็นในโรงเรียน (docs/zone2-3-rooms.md ส่วนที่ 6): ห้องที่โทรมติดกันสองสัปดาห์กลายเป็นเรื่องที่คนพูดถึง
    /// ผู้เล่นเก็บหลักฐาน ชวนคนลงชื่อ แล้วยื่นคำร้อง คำตอบมาวันจันทร์ถัดไป ห้องดีขึ้นจริงเมื่อผ่าน
    /// </summary>
    public static class SchoolIssueSystem
    {
        public const string Open = "open", Submitted = "submitted", Passed = "passed", Demand = "demand";
        public const int StartHeat = 30, VeryHot = 70, Rising = 40, MondaysToOpen = 2, HeatPerWeek = 10, CoolPerWeek = 30;
        public const int MaxEvidence = 3, NamesNeeded = 30, PetitionEnergy = 3, RetryWeeks = 2, PassFund = 300, WallEvidence = 2;
        public const string PortfolioTag = "issue:first";

        static List<SchoolIssueDef> s_all;
        static ISchoolIssueCouncilRules s_rules;

        public static IReadOnlyList<SchoolIssueDef> All => s_all ??= Load();
        public static SchoolIssueDef Def(string id) => All.FirstOrDefault(d => d.Id == id);
        public static string Name(string id) => Loc.Get("game.issue." + id + ".name");
        public static void Bind(ISchoolIssueCouncilRules rules) => s_rules = rules;

        static List<SchoolIssueDef> Load()
        {
            var text = Resources.Load<TextAsset>("Data/CommonRooms/issues");
            return Parse(text != null ? text.text : "");
        }

        internal static List<SchoolIssueDef> Parse(string text)
        {
            var list = new List<SchoolIssueDef>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var c = line.Split('|');
                if (c.Length < 5) { Debug.LogError("[SchoolIssueSystem] อ่านบรรทัดนี้ไม่ได้: " + line); continue; }
                list.Add(new SchoolIssueDef
                {
                    Id = c[0],
                    Route = c[1] == "C" ? IssueRoute.Council : c[1] == "T" ? IssueRoute.Teachers : IssueRoute.Demand,
                    Policy = c[2],
                    FromWall = c[3] == "@wall",
                    Zones = c[3] == "@wall" ? Array.Empty<RoomSubZone>() : c[3].Split(',').Select(z => (RoomSubZone)Enum.Parse(typeof(RoomSubZone), z)).ToArray(),
                    Place = c[4],
                });
            }
            return list;
        }

        public static SchoolIssueState Get(GameState s)
        {
            if (s?.places == null) return null;
            var st = s.places.issues ??= new SchoolIssueState();
            st.list ??= new List<SchoolIssueRuntime>();
            st.won ??= new List<string>();
            return st;
        }

        /// <summary>ประเด็นที่คนพูดถึงอยู่ ร้อนที่สุดก่อน</summary>
        public static List<SchoolIssueRuntime> Live(GameState s)
            => Get(s)?.list.Where(x => x != null && x.heat > 0 && Def(x.id) != null).OrderByDescending(x => x.heat).ThenBy(x => x.id, StringComparer.Ordinal).ToList()
                ?? new List<SchoolIssueRuntime>();

        public static SchoolIssueRuntime Hottest(GameState s) => Live(s).FirstOrDefault(x => x.stage == Open) ?? Live(s).FirstOrDefault();
        /// <summary>นโยบายที่ตรงกับเรื่องร้อนตอนนี้ ร้อนที่สุดก่อน ไม่เกิน 3 อย่าง (ใช้เป็นคำถามตอนหาเสียง)</summary>
        public static List<string> HotPolicies(GameState s) => Live(s).Select(x => Def(x.id).Policy).Where(p => p.Length > 0).Distinct().Take(3).ToList();
        public static List<SchoolIssueRuntime> At(GameState s, string placeId) => Live(s).Where(x => Def(x.id).Place == placeId).ToList();
        public static SchoolIssueRuntime Find(GameState s, string id) => Get(s)?.list.Find(x => x.id == id);

        /// <summary>2 = ร้อนมาก · 1 = กำลังมา · 0 = เริ่มมีคนพูด</summary>
        public static int HeatTier(int heat) => heat >= VeryHot ? 2 : heat >= Rising ? 1 : 0;
        public static IssueRoute RouteOf(GameState s, SchoolIssueDef d) => s_rules?.RouteOf(s, d) ?? d.Route;

        /// <summary>ปัญหานี้ยังอยู่จริงไหมตอนนี้</summary>
        public static bool StillBad(GameState s, SchoolIssueDef d)
        {
            if (d.FromWall) return ToiletsSystem.EvidenceCount(s) >= WallEvidence;
            if (d.Id == "caf_price" && RoomItemSystem.Profile(s).PricePercent >= 125) return true;
            return d.Zones.Any(z => RoomActs.Zone(s, z) < 0);
        }

        // ---------- ความร้อน ----------

        public static void AddHeat(GameState s, SchoolIssueRuntime x, int amount)
        {
            if (x != null) x.heat = RoomActs.Clamp(x.heat + amount);
        }

        /// <summary>มีคนเจ็บเพราะห้องนี้ ประเด็นที่เกี่ยวร้อนขึ้น</summary>
        public static void OnHurt(GameState s, string placeId)
        {
            foreach (var x in At(s, placeId)) AddHeat(s, x, 10);
        }

        // ---------- หลักฐานและรายชื่อ ----------

        public static string EvidenceBlocker(GameState s, SchoolIssueRuntime x)
        {
            if (x == null || x.stage != Open) return "game.issue.why.waiting";
            if (x.evidence >= MaxEvidence) return "game.issue.why.enough_evidence";
            return RoomActs.Blocker(s, 0, perTurn: "issue_evidence");
        }

        public static bool AddEvidence(GameState s, SchoolIssueRuntime x)
        {
            if (EvidenceBlocker(s, x) != null) return false;
            RoomActs.Count(s, "issue_evidence");
            x.evidence++;
            return true;
        }

        public static string PetitionBlocker(GameState s, SchoolIssueRuntime x)
        {
            if (x == null || x.stage != Open) return "game.issue.why.waiting";
            return RoomActs.Blocker(s, PetitionEnergy, perTurn: "issue_petition");
        }

        /// <summary>จะได้ชื่อเพิ่มอย่างน้อยเท่าไร ถ้าออกไปชวนวันนี้</summary>
        public static int NamesPerRound(GameState s, SchoolIssueRuntime x)
            => 3 + x.evidence + RoomActs.SkillOf(s, "leadership") / 20 + (x.heat >= VeryHot ? 3 : 0) + ClubZoneSystem.PosterQuality(s, "issue");

        public static int Petition(GameState s, SchoolIssueRuntime x)
        {
            if (PetitionBlocker(s, x) != null) return 0;
            int want = NamesPerRound(s, x);
            RoomActs.Pay(s, PetitionEnergy, 0, DaySlot.None, "issue_petition");
            int got = AddNames(s, x, want);
            AddHeat(s, x, 5);
            return got;
        }

        /// <summary>คนลงชื่อเป็นนักเรียนจริง คนรู้จักของผู้เล่นมาก่อน</summary>
        public static int AddNames(GameState s, SchoolIssueRuntime x, int count)
        {
            if (x == null || count <= 0 || x.stage != Open) return 0;
            var known = new HashSet<int>(s.relations.Where(r => r != null && r.student >= 0 && r.known && r.close >= 20).Select(r => r.student));
            var rng = RoomActs.Rng(s, x.id, 41 + x.signers.Count);
            var pool = s.world.students.Where(z => !SocialSystem.IsGraduatedOrInactive(z) && z.id != s.player.studentId && !x.signers.Contains(z.id))
                .Select(z => (z.id, key: rng.Next(1000) - (known.Contains(z.id) ? 700 : 0))).OrderBy(z => z.key).ThenBy(z => z.id).Take(count).ToList();
            foreach (var z in pool) x.signers.Add(z.id);
            return pool.Count;
        }

        // ---------- ยื่นและคำตอบ ----------

        public static string SubmitBlocker(GameState s, SchoolIssueRuntime x)
        {
            if (x == null || x.stage != Open) return "game.issue.why.waiting";
            if (s.clock.week < x.retryWeek) return "game.issue.why.retry";
            if (x.evidence < 1) return "game.issue.why.need_evidence";
            if (x.signers.Count < NamesNeeded) return "game.issue.why.need_names";
            return s_rules != null && !s_rules.CanSubmit(s, x) ? "game.issue.why.council" : null;
        }

        /// <summary>ยื่นคำร้อง · เรื่องที่โรงเรียนตัดสินเองไม่ได้กลายเป็นจดหมายข้อเรียกร้องที่เก็บไว้ให้สภานักเรียน</summary>
        public static RoomOutcome Submit(GameState s, SchoolIssueRuntime x)
        {
            var o = new RoomOutcome();
            if (SubmitBlocker(s, x) != null) return o;
            var d = Def(x.id);
            bool demand = RouteOf(s, d) == IssueRoute.Demand;
            x.stage = demand ? Demand : Submitted;
            x.submittedWeek = s.clock.week;
            x.byStudent = -1;
            ClubZoneSystem.TakePoster(s, ClubZoneSystem.Issue);   // ป้ายใช้ได้จนกว่าจะยื่นเรื่อง
            RoomActs.Fame(s, 2);
            var signers = new HashSet<int>(x.signers);
            foreach (var r in s.relations.Where(r => r != null && r.known && signers.Contains(r.student)))
                r.respect = RoomActs.Clamp(r.respect + 1);
            o.Ok = true;
            o.Text = Loc.Format(demand ? "game.issue.res.demand" : "game.issue.res.submitted", Name(x.id), x.signers.Count);
            return o;
        }

        /// <summary>โอกาสผ่านโดยประมาณ ใช้บอกผู้เล่นเป็นคำ</summary>
        public static int PassChance(SchoolIssueRuntime x) => Math.Min(95, 50 + x.evidence * 10 + (x.heat >= VeryHot ? 10 : 0));

        static void Answer(GameState s, SchoolIssueRuntime x, Random rng)
        {
            var d = Def(x.id);
            bool? ruled = s_rules?.Decide(s, x);
            if (s_rules != null && ruled == null) return;
            bool pass = ruled ?? rng.Next(100) < PassChance(x);
            if (!pass)
            {
                x.stage = Open;
                x.retryWeek = s.clock.week + RetryWeeks;
                AddHeat(s, x, 10);
                x.answer = "no" + rng.Next(3);
                TurnEngine.AddFeed(s, "Megaphone", "game.issue.feed.no", "k:game.issue." + x.id + ".name", "k:game.issue.answer." + x.answer);
                return;
            }
            x.stage = Passed;
            x.answer = "yes";
            CommonRoomSystem.AddBudget(RoomItemSystem.EnsureOwn(s, d.Place), PassFund);
            if (d.FromWall) ToiletsSystem.ClearEvidence(s);
            if (x.byStudent < 0)
            {
                if (!Get(s).won.Contains(x.id)) Get(s).won.Add(x.id);
                var portfolio = StudyPlan.Ensure(s).portfolio;
                if (!portfolio.Contains(PortfolioTag)) portfolio.Add(PortfolioTag);
            }
            foreach (var zone in d.Zones) RoomPillarSystem.Nudge(s, zone, 8);
            TurnEngine.AddFeed(s, "Megaphone", "game.issue.feed.yes", "k:game.issue." + x.id + ".name");
        }

        // ---------- ขึ้นสัปดาห์ใหม่ ----------

        internal static void OnMonday(GameState s)
        {
            var st = Get(s);
            if (st == null) return;
            var rng = RoomActs.Rng(s, "issues", 3);
            foreach (var d in All)
            {
                var x = st.list.Find(i => i.id == d.Id);
                bool bad = StillBad(s, d);
                if (x == null)
                {
                    if (!bad) continue;
                    st.list.Add(x = new SchoolIssueRuntime { id = d.Id });
                }
                if (x.heat <= 0)
                {
                    x.badWeeks = bad ? x.badWeeks + 1 : 0;
                    if (x.badWeeks < MondaysToOpen) continue;
                    // เปิดเรื่องใหม่ทั้งหมด รายชื่อและหลักฐานรอบก่อนไม่นับ
                    x.heat = StartHeat;
                    x.stage = Open;
                    x.openedWeek = s.clock.week;
                    x.evidence = x.retryWeek = 0;
                    x.signers.Clear();
                    x.byStudent = -1;
                    TurnEngine.AddFeed(s, "Megaphone", "game.issue.feed.open", "k:game.issue." + d.Id + ".name");
                    continue;
                }
                if (x.stage == Submitted && x.submittedWeek < s.clock.week) Answer(s, x, rng);
                if (bad) AddHeat(s, x, HeatPerWeek);
                else
                {
                    AddHeat(s, x, -CoolPerWeek);
                    if (x.heat > 0) continue;
                    TurnEngine.AddFeed(s, "Check", "game.issue.feed.fixed", "k:game.issue." + d.Id + ".name");
                    x.badWeeks = 0;
                }
            }
            NpcSubmit(s, st, rng);
        }

        /// <summary>เรื่องที่ร้อนมากแล้วผู้เล่นไม่ทำ มีเพื่อนที่เป็นผู้นำยื่นแทนได้เทอมละเรื่อง</summary>
        static void NpcSubmit(GameState s, SchoolIssueState st, Random rng)
        {
            int term = (s.clock.week - 1) / GameCatalog.TermWeeks + 1;
            if (st.npcTerm == term) return;
            var x = Live(s).FirstOrDefault(i => i.stage == Open && i.heat >= 90 && i.signers.Count < 10 && s.clock.week >= i.retryWeek
                && RouteOf(s, Def(i.id)) != IssueRoute.Demand);
            if (x == null) return;
            var leaders = s.world.students.Where(z => !SocialSystem.IsGraduatedOrInactive(z) && z.id != s.player.studentId && z.grade >= 2
                && z.traits != null && z.traits.Contains("leader")).ToList();
            if (leaders.Count == 0) return;
            var who = leaders[rng.Next(leaders.Count)];
            st.npcTerm = term;
            x.stage = Submitted;
            x.submittedWeek = s.clock.week;
            x.byStudent = who.id;
            x.evidence = Math.Max(x.evidence, 1);
            TurnEngine.AddFeed(s, "Megaphone", "game.issue.feed.npc", "s:" + who.id, "k:game.issue." + x.id + ".name");
        }

        // ---------- เชื่อมกับการหาเสียง ----------

        /// <summary>คะแนนหาเสียงเล็กน้อยจากสิ่งที่ทำในห้อง ได้เฉพาะช่วงหาเสียงและผู้เล่นมีพรรค</summary>
        public static void AddCampaign(GameState s, int amount, RoomOutcome o)
        {
            if (!StudentCouncilSystem.CampaignOpen(s)) return;
            var party = StudentCouncilSystem.PartyAt(s, StudentCouncilSystem.PlayerParty(s));
            if (party == null) return;
            party.campaign += amount;
            o?.Add(LineIconKind.Megaphone, Loc.Get("game.act.fx.campaign"), amount);
        }

        /// <summary>หลักฐานที่ผู้เล่นเก็บไว้ตรงกับนโยบายที่ผู้ฟังถาม ตอบได้หนักแน่นขึ้น</summary>
        public static bool HasProofFor(GameState s, string policy)
            => (Get(s)?.list.Any(x => x.evidence > 0 && Def(x.id)?.Policy == policy) ?? false)
                || (Get(s)?.won.Any(id => Def(id)?.Policy == policy) ?? false);
    }
}
