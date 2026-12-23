using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สภานักเรียน: พรรค (ตั้งเองได้ ตั้งชื่อ/คติพจน์/นโยบาย ชวนเพื่อน เชิญครูที่ปรึกษา แบ่งตำแหน่ง)
    /// เลือกตั้งทุกปีการศึกษา (วันพุธ สัปดาห์ 6 เทอม 1) ลงสมัครได้สูงสุด 5 พรรค แล้วตั้งรัฐบาล/ประธานนักเรียน
    /// พรรคเดิม 3 พรรคของ NPC ใช้ world.parties ร่วมกัน ตำแหน่ง/นโยบาย/ครูที่ปรึกษาถูกเติมให้อัตโนมัติตอนเรียกใช้ครั้งแรก
    /// </summary>
    public static partial class StudentCouncilSystem
    {
        public const int MaxParties = 5;
        public const int MinMembers = 3;
        public const int Seats = 90;
        public const int MajoritySeats = 46;
        public const int RegisterDeadlineWeek = 5;     // สัปดาห์ในเทอม 1 ที่ปิดรับสมัคร (รวมสัปดาห์นี้)
        public const int ElectionWeek = 6;             // วันพุธ สัปดาห์ 6 (ตรงกับปฏิทินเดิม)
        public const int ElectionDay = 1;
        public const int CouncilOpenWeek = 7;

        public static readonly string[] Roles = { "president", "vice", "secretary", "treasurer", "pr" };
        public static readonly string[] Policies = { "canteen", "wifi", "sports", "uniform", "library", "club" };
        public static readonly string[] CampaignActions = { "speech", "poster", "door", "debate" };
        public const int SpeechAction = 0, PosterAction = 1, DoorAction = 2, DebateAction = 3;
        static readonly string[] CampaignSkill = { "speech", "arts", "leadership", "cunning" };
        static readonly int[] CampaignCost = { 2, 2, 2, 3 };
        static readonly string[] Palette = { "#3B82F6", "#EC4899", "#8B5CF6", "#F59E0B", "#10B981" };

        // ---------- ค่าพื้นฐาน ----------

        static int Clamp(int n, int lo, int hi) => Math.Max(lo, Math.Min(hi, n));

        static uint Hash(int seed, int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= (uint)(a + 53) * 0x85EBCA6Bu;
                h = (h ^ (h >> 15)) * 0xC2B2AE35u;
                h ^= (uint)(b + 977) * 0x27D4EB2Fu;
                h = (h ^ (h >> 13)) * 0x165667B1u;
                h ^= (uint)(c + 31) * 0x9E3779B1u;
                h ^= h >> 16;
                return h;
            }
        }

        public static bool Active(GameState state) => state?.player != null && !state.player.ended && state.world?.students != null;

        public static int YearOf(GameState state) => SchoolEventSystem.YearOf(state.clock.week);
        static int TermInYear(int week) => (((week - 1) / GameCatalog.TermWeeks) % 2) + 1;
        static int WeekInTerm(int week) => ((week - 1) % GameCatalog.TermWeeks) + 1;

        /// <summary>วันที่ (นับจากสัปดาห์ 1) ของวันเลือกตั้งในปีการศึกษาที่ year</summary>
        public static int ElectionDate(int year) => GameClock.DateOf(year * 2 * GameCatalog.TermWeeks + ElectionWeek, ElectionDay);

        /// <summary>อยู่ในช่วงรับสมัครของปีนี้ (เทอม 1 สัปดาห์ 1-5)</summary>
        public static bool RegistrationOpen(GameState state) =>
            TermInYear(state.clock.week) == 1 && WeekInTerm(state.clock.week) <= RegisterDeadlineWeek;

        /// <summary>อยู่ในช่วงหาเสียง (นับก่อนวันเลือกตั้ง)</summary>
        public static bool CampaignOpen(GameState state) =>
            TermInYear(state.clock.week) == 1 && state.clock.Date < ElectionDate(YearOf(state)) && !ElectionDoneThisYear(state);

        public static bool ElectionDoneThisYear(GameState state)
        {
            int y = YearOf(state);
            return state.council.results.Any(r => r.year == y);
        }

        /// <summary>จำนวนวันถึงการเลือกตั้งครั้งถัดไป (ปีหน้าถ้าปีนี้จบแล้ว) · -1 ถ้าไม่มีแล้ว</summary>
        public static int DaysToElection(GameState state)
        {
            int y = YearOf(state);
            if (ElectionDoneThisYear(state) || state.clock.Date > ElectionDate(y)) y++;
            if (y >= GameCatalog.Grades) return -1;
            return ElectionDate(y) - state.clock.Date;
        }

        // ---------- ชื่อ สี ข้อมูลพรรค ----------

        public static string PartyName(GameState state, int idx)
        {
            var p = PartyAt(state, idx);
            if (p == null) return "";
            return string.IsNullOrWhiteSpace(p.name) ? Loc.Get("game.party." + p.id) : p.name;
        }

        public static string PartyMotto(GameState state, int idx)
        {
            var p = PartyAt(state, idx);
            if (p == null) return "";
            if (!string.IsNullOrWhiteSpace(p.motto)) return p.motto;
            if (p.custom) return "";
            return Loc.Get("game.council.motto." + p.id);
        }

        public static string PartyColor(GameState state, int idx)
        {
            var p = PartyAt(state, idx);
            if (p == null) return "#94A3B8";
            if (!string.IsNullOrEmpty(p.colorHex)) return p.colorHex;
            if (idx >= 0 && idx < GameCatalog.Parties.Length) return GameCatalog.Parties[idx].Color;
            return "#94A3B8";
        }

        public static Party PartyAt(GameState state, int idx) =>
            state?.world?.parties != null && idx >= 0 && idx < state.world.parties.Count ? state.world.parties[idx] : null;

        public static IEnumerable<int> ActiveParties(GameState state)
        {
            for (int i = 0; i < state.world.parties.Count; i++)
                if (!state.world.parties[i].disbanded) yield return i;
        }

        public static int PlayerParty(GameState state) => state.Me != null ? state.Me.party : -1;

        public static List<Student> Members(GameState state, int idx) =>
            state.world.students.Where(s => s != null && s.party == idx && !SocialSystem.IsGraduatedOrInactive(s)).ToList();

        public static string RoleOf(GameState state, int partyIdx, int studentId)
        {
            var p = PartyAt(state, partyIdx);
            var slot = p?.roles.FirstOrDefault(r => r.studentId == studentId);
            return slot != null ? slot.role : "member";
        }

        public static Student RoleHolder(GameState state, int partyIdx, string role)
        {
            var p = PartyAt(state, partyIdx);
            var slot = p?.roles.FirstOrDefault(r => r.role == role);
            if (slot == null || slot.studentId < 0 || slot.studentId >= state.world.students.Count) return null;
            var s = state.world.students[slot.studentId];
            return s != null && s.party == partyIdx && !SocialSystem.IsGraduatedOrInactive(s) ? s : null;
        }

        public static Teacher Advisor(GameState state, int partyIdx)
        {
            var p = PartyAt(state, partyIdx);
            if (p == null || p.advisorId < 0) return null;
            return state.world.teachers.FirstOrDefault(t => t != null && t.id == p.advisorId);
        }

        public static (int l, int a, int e) Stance(GameState state, int idx)
        {
            var m = Members(state, idx);
            if (m.Count == 0) return (0, 0, 0);
            return ((int)m.Average(s => s.liberty), (int)m.Average(s => s.activity), (int)m.Average(s => s.equality));
        }

        static int Dist(int l1, int a1, int e1, int l2, int a2, int e2) =>
            (Math.Abs(l1 - l2) + Math.Abs(a1 - a2) + Math.Abs(e1 - e2)) / 3;

        /// <summary>ความเข้ากันของนักเรียนกับพรรค 0-100</summary>
        public static int Match(GameState state, Student s, int idx)
        {
            var st = Stance(state, idx);
            return Clamp(100 - Dist(s.liberty, s.activity, s.equality, st.l, st.a, st.e) * 6 / 10, 0, 100);
        }

        // ---------- เตรียมข้อมูล ----------

        /// <summary>เติมข้อมูลพรรค NPC (ตำแหน่ง นโยบาย ครูที่ปรึกษา) ครั้งแรก และประมวลผลรอบปีใหม่เมื่อขึ้นปีการศึกษาใหม่</summary>
        public static CouncilState Ensure(GameState state)
        {
            if (state.council == null) state.council = new CouncilState();
            var c = state.council;
            if (c.actionTurn == null || c.actionTurn.Length != 4) c.actionTurn = new int[4];
            if (c.seats == null || c.seats.Length != MaxParties) c.seats = new int[MaxParties];
            if (c.results == null) c.results = new List<ElectionResult>();
            if (state.world?.parties == null || state.world.students == null || state.world.teachers == null) return c;

            bool fresh = c.year < 0;
            int year = YearOf(state);
            if (!state.world.students.Any(st => st != null && st.party >= 0)) SeedNpcMembers(state);
            for (int i = 0; i < state.world.parties.Count; i++)
            {
                var p = state.world.parties[i];
                if (p.roles == null) p.roles = new List<PartyRoleSlot>();
                if (p.policies == null) p.policies = new List<string>();
                if (p.disbanded) continue;
                if (fresh && !p.custom) p.registered = true;
                if (p.policies.Count == 0 && !p.custom)
                {
                    p.policies.Add(Policies[(int)(Hash(state.seed, i, 1, 0) % (uint)Policies.Length)]);
                    string second = Policies[(int)(Hash(state.seed, i, 2, 0) % (uint)Policies.Length)];
                    if (!p.policies.Contains(second)) p.policies.Add(second);
                }
                if (!p.custom) TopUpMembers(state, i, 8);
                FillRoles(state, i);
                if (p.advisorId < 0 && !p.custom) AssignNpcAdvisor(state, i);
            }

            if (c.year != year)
            {
                if (!fresh) Rollover(state, year);
                c.year = year;
            }
            return c;
        }

        /// <summary>โลกที่สร้างใหม่ยังไม่มี NPC คนไหนสังกัดพรรค: แจกสมาชิกตามจุดยืน (ม.2 ขึ้นไป ยิ่งชั้นสูงยิ่งมีสังกัดมาก) และตั้งที่นั่งปีก่อนตามจำนวนสมาชิก</summary>
        static void SeedNpcMembers(GameState state)
        {
            int myId = state.player.studentId;
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == myId || SocialSystem.IsGraduatedOrInactive(s) || s.grade < 2) continue;
                float chance = GameCatalog.MemberChanceByGrade[Clamp(s.grade - 1, 0, GameCatalog.MemberChanceByGrade.Length - 1)];
                if ((Hash(state.seed, s.id, 0, 9) % 1000u) / 1000f >= chance) continue;
                int best = WorldGenerator.NearestPartyOf(s, out double d);
                if (d >= GameCatalog.JoinDistance || best < 0 || best >= state.world.parties.Count) continue;
                s.party = best;
                s.loyalty = 30 + (int)(Hash(state.seed, s.id, 1, 9) % 50u);
            }
            var counts = state.world.parties.Select((p, i) => state.world.students.Count(st => st != null && st.party == i)).ToArray();
            int total = counts.Sum();
            if (total <= 0) return;
            for (int i = 0; i < counts.Length; i++)
            {
                state.world.parties[i].lastYearSeats = counts[i] * (Seats - 10) / total;
                state.world.parties[i].campaign = 8 + (int)(Hash(state.seed, i, 0, 13) % 9u);
            }
        }

        static void Rollover(GameState state, int year)
        {
            // 1) สมาชิก NPC ลาออกจากพรรค (ไม่เห็นด้วยกับจุดยืน หรือหมดความภักดี)
            Churn(state, year * 3, 1.0f);
            // 2) ทบทวนพรรค: ล้างตำแหน่งของคนที่จบ/ออกไป ยุบพรรคที่เหลือสมาชิกน้อยเกินไป
            for (int i = 0; i < state.world.parties.Count; i++)
            {
                var p = state.world.parties[i];
                if (p.disbanded) continue;
                p.campaign = p.custom ? 0 : 8 + (int)(Hash(state.seed, i, year, 13) % 9u);
                p.registered = !p.custom;
                p.roles.RemoveAll(r => r.studentId < 0 || r.studentId >= state.world.students.Count
                    || state.world.students[r.studentId].party != i || SocialSystem.IsGraduatedOrInactive(state.world.students[r.studentId]));
                int count = Members(state, i).Count;
                bool die = !IsDefault(state, i) && (p.custom ? count == 0 : count < MinMembers);
                if (die) DisbandParty(state, i);
            }
            // 3) NPC ตั้งพรรคใหม่เอง
            NpcFoundParty(state, year);
            // 4) เด็กที่ยังไม่มีพรรค (ม.2 ขึ้นไป) อาจเข้าพรรคใกล้ตัวเอง
            foreach (var s in state.world.students)
            {
                if (s == null || s.party >= 0 || s.id == state.player.studentId || SocialSystem.IsGraduatedOrInactive(s) || s.grade < 2) continue;
                float chance = GameCatalog.MemberChanceByGrade[Clamp(s.grade - 1, 0, GameCatalog.MemberChanceByGrade.Length - 1)] * 0.4f;
                if ((Hash(state.seed, s.id, year, 7) % 1000u) / 1000f >= chance) continue;
                int best = -1, bestD = GameCatalog.JoinDistance;
                foreach (int i in ActiveParties(state))
                {
                    var st = Stance(state, i);
                    int d = Dist(s.liberty, s.activity, s.equality, st.l, st.a, st.e) * 2;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) continue;
                s.party = best;
                s.loyalty = 40;
                if (best == PlayerParty(state)) TurnEngine.AddFeed(state, "Flag", "game.council.feed.npc_joined", GameText.Nick(s), PartyName(state, best));
            }
            foreach (int i in ActiveParties(state)) FillRoles(state, i);
        }

        public static bool IsDefault(GameState state, int i) =>
            i >= 0 && i < GameCatalog.Parties.Length && i < state.world.parties.Count && state.world.parties[i].id == GameCatalog.Parties[i].Id;

        static void DisbandParty(GameState state, int i)
        {
            var p = PartyAt(state, i);
            if (p == null) return;
            foreach (var s in state.world.students) if (s != null && s.party == i) { s.party = -1; s.loyalty = 0; }
            p.disbanded = true;
            p.advisorId = -1;
            p.registered = false;
            p.roles.Clear();
            p.leader = -1;
            if (i == state.council.govParty) { state.council.govParty = -1; state.council.presidentId = -1; state.council.speakerId = -1; }
        }

        /// <summary>สมาชิก NPC ลาออกจากพรรคตามความห่างของจุดยืนกับความภักดี (ประธานพรรคไม่ลาออก) · strength ลดลงสำหรับรอบกลางปี</summary>
        static void Churn(GameState state, int salt, float strength)
        {
            int myId = state.player.studentId;
            int mine = PlayerParty(state);
            var stances = new (int l, int a, int e)[state.world.parties.Count];
            for (int i = 0; i < stances.Length; i++) if (!state.world.parties[i].disbanded) stances[i] = Stance(state, i);
            foreach (var s in state.world.students)
            {
                if (s == null || s.party < 0 || s.id == myId || SocialSystem.IsGraduatedOrInactive(s)) continue;
                if (s.party >= stances.Length) continue;
                var party = state.world.parties[s.party];
                if (party.leader == s.id || party.founderId == s.id) continue;
                var st = stances[s.party];
                int d = Dist(s.liberty, s.activity, s.equality, st.l, st.a, st.e);
                float p = (0.02f + Math.Max(0, d - 35) / 250f + (s.loyalty < 25 ? 0.06f : 0f)) * strength;
                if ((Hash(state.seed, s.id, salt, 21) % 1000u) / 1000f >= Math.Min(0.35f, p)) continue;
                int old = s.party;
                s.party = -1;
                s.loyalty = 0;
                if (old == mine) TurnEngine.AddFeed(state, "Flag", "game.council.feed.npc_resigned", GameText.Nick(s), PartyName(state, old));
            }
        }

        static readonly int NpcPartyNames = 10;

        /// <summary>NPC ที่มีบทบาทนำและไม่มีพรรคชวนคนใกล้จุดยืนตั้งพรรคใหม่ (ถ้ายังมีที่ว่างและยังไม่เต็ม 5 พรรค)</summary>
        static void NpcFoundParty(GameState state, int year)
        {
            int slot = FreeSlot(state);
            if (slot < 0 || ActiveParties(state).Count() >= MaxParties) return;
            if ((Hash(state.seed, year, 3, 31) % 100u) >= 60) return;
            int myId = state.player.studentId;
            var founder = state.world.students
                .Where(s => s != null && s.party < 0 && s.id != myId && s.grade >= 2 && !SocialSystem.IsGraduatedOrInactive(s))
                .OrderByDescending(s => s.tier)
                .ThenByDescending(s => Hash(state.seed, s.id, year, 33))
                .FirstOrDefault();
            if (founder == null) return;
            var recruits = state.world.students
                .Where(s => s != null && s.party < 0 && s.id != myId && s.id != founder.id && !SocialSystem.IsGraduatedOrInactive(s)
                    && Dist(s.liberty, s.activity, s.equality, founder.liberty, founder.activity, founder.equality) <= 45)
                .OrderBy(s => Dist(s.liberty, s.activity, s.equality, founder.liberty, founder.activity, founder.equality))
                .Take(40).ToList();
            if (recruits.Count + 1 < MinMembers) return;

            var used = new HashSet<string>(ActiveParties(state).Select(i => state.world.parties[i].id));
            int n = (int)(Hash(state.seed, year, 5, 35) % (uint)NpcPartyNames);
            for (int t = 0; t < NpcPartyNames && used.Contains("npc" + n); t++) n = (n + 1) % NpcPartyNames;
            if (used.Contains("npc" + n)) return;

            var np = new Party { id = "npc" + n, founderId = founder.id, leader = founder.id, colorHex = FreeColor(state) };
            np.policies.Add(Policies[(int)(Hash(state.seed, n, year, 36) % (uint)Policies.Length)]);
            string second = Policies[(int)(Hash(state.seed, n, year, 37) % (uint)Policies.Length)];
            if (!np.policies.Contains(second)) np.policies.Add(second);
            np.campaign = 6 + (int)(Hash(state.seed, n, year, 38) % 6u);
            np.registered = true;
            if (slot == state.world.parties.Count) state.world.parties.Add(np); else state.world.parties[slot] = np;
            founder.party = slot;
            founder.loyalty = 100;
            foreach (var r in recruits) { r.party = slot; r.loyalty = 45 + (int)(Hash(state.seed, r.id, year, 39) % 30u); }
            np.roles.Add(new PartyRoleSlot { role = "president", studentId = founder.id });
            FillRoles(state, slot);
            AssignNpcAdvisor(state, slot);
            if (np.advisorId < 0) { DisbandParty(state, slot); return; }
            TurnEngine.AddFeed(state, "Flag", "game.council.feed.npc_founded", PartyName(state, slot));
        }

        /// <summary>เติมตำแหน่งที่ว่างจากสมาชิกอาวุโส/เรียนเก่ง (ประธานตั้งตามหัวหน้าเดิมก่อน)</summary>
        public static void FillRoles(GameState state, int idx)
        {
            var p = PartyAt(state, idx);
            if (p == null || p.disbanded) return;
            var members = Members(state, idx);
            if (members.Count == 0) { p.leader = -1; return; }
            var order = members
                .OrderByDescending(s => s.id == p.leader || s.id == p.founderId ? 1 : 0)
                .ThenByDescending(s => s.grade)
                .ThenByDescending(s => s.study + s.tier * 10)
                .ThenBy(s => s.id).ToList();
            foreach (var role in Roles)
            {
                var slot = p.roles.FirstOrDefault(r => r.role == role);
                if (slot == null) { slot = new PartyRoleSlot { role = role }; p.roles.Add(slot); }
                bool ok = slot.studentId >= 0 && slot.studentId < state.world.students.Count
                    && members.Any(m => m.id == slot.studentId);
                if (ok) continue;
                var pick = order.FirstOrDefault(s => !p.roles.Any(r => r.studentId == s.id));
                slot.studentId = pick != null ? pick.id : -1;
            }
            var pres = p.roles.FirstOrDefault(r => r.role == "president");
            p.leader = pres != null ? pres.studentId : -1;
            if (p.custom && !members.Any(m => m.id == p.founderId)) p.founderId = p.leader;
        }

        static void AssignNpcAdvisor(GameState state, int idx)
        {
            var p = PartyAt(state, idx);
            var st = Stance(state, idx);
            var used = new HashSet<int>(state.world.parties.Where(x => x.advisorId >= 0).Select(x => x.advisorId));
            var t = state.world.teachers
                .Where(x => x != null && !used.Contains(x.id))
                .OrderBy(x => (x.role == "council_advisor" ? 0 : 1000) + Dist(x.liberty, x.activity, x.equality, st.l, st.a, st.e) + (int)(Hash(state.seed, x.id, idx, 3) % 20u))
                .FirstOrDefault();
            if (t != null) p.advisorId = t.id;
        }

        // ---------- การทำงานของผู้เล่น ----------

        public enum Fail { None, NotActive, NoSlot, Name, Taken, Energy, AlreadyInParty, NotMember, NotFounder, Refused, NeedMembers, NeedAdvisor, NeedPresident, Closed, Used }

        public static string NameError(GameState state, string name, int exceptIdx = -1)
        {
            name = (name ?? "").Replace(":", " ").Trim();
            if (name.Length < 2 || name.Length > 24) return "game.council.err.name";
            foreach (int i in ActiveParties(state))
                if (i != exceptIdx && string.Equals(PartyName(state, i), name, StringComparison.OrdinalIgnoreCase)) return "game.council.err.taken";
            return "";
        }

        public static int FreeSlot(GameState state)
        {
            for (int i = 0; i < state.world.parties.Count; i++) if (state.world.parties[i].disbanded) return i;
            return state.world.parties.Count < MaxParties ? state.world.parties.Count : -1;
        }

        static string FreeColor(GameState state)
        {
            var used = new HashSet<string>(ActiveParties(state).Select(i => PartyColor(state, i)));
            return Palette.FirstOrDefault(c => !used.Contains(c)) ?? Palette[0];
        }

        public static Fail FoundParty(GameState state, string name, string motto, List<string> policies)
        {
            if (!Active(state)) return Fail.NotActive;
            Ensure(state);
            string err = NameError(state, name);
            if (err != "") return err.EndsWith("taken") ? Fail.Taken : Fail.Name;
            int slot = FreeSlot(state);
            if (slot < 0) return Fail.NoSlot;
            if (state.player.energy < 1) return Fail.Energy;
            var me = state.Me;
            if (me.party >= 0) return Fail.AlreadyInParty;
            state.player.energy -= 1;

            var np = new Party { id = "custom" + slot, custom = true, founderId = me.id, leader = me.id, name = name.Replace(":", " ").Trim(), motto = (motto ?? "").Replace(":", " ").Trim(), colorHex = FreeColor(state) };
            np.policies = (policies ?? new List<string>()).Where(x => Policies.Contains(x)).Distinct().Take(2).ToList();
            if (slot == state.world.parties.Count) state.world.parties.Add(np);
            else state.world.parties[slot] = np;
            me.party = slot;
            me.loyalty = 100;
            np.roles.Add(new PartyRoleSlot { role = "president", studentId = me.id });
            FillRoles(state, slot);
            TurnEngine.AddFeed(state, "Flag", "game.council.feed.founded", np.name);
            return Fail.None;
        }

        public static Fail UpdateIdentity(GameState state, string name, string motto, List<string> policies)
        {
            int idx = PlayerParty(state);
            var p = PartyAt(state, idx);
            if (p == null) return Fail.NotMember;
            if (!p.custom || p.founderId != state.Me.id) return Fail.NotFounder;
            string err = NameError(state, name, idx);
            if (err != "") return err.EndsWith("taken") ? Fail.Taken : Fail.Name;
            p.name = name.Replace(":", " ").Trim();
            p.motto = (motto ?? "").Replace(":", " ").Trim();
            if (policies != null) p.policies = policies.Where(x => Policies.Contains(x)).Distinct().Take(2).ToList();
            return Fail.None;
        }

        public static Fail JoinParty(GameState state, int idx)
        {
            var p = PartyAt(state, idx);
            if (!Active(state) || p == null || p.disbanded) return Fail.NotActive;
            if (state.Me.party == idx) return Fail.None;
            if (state.Me.party >= 0) return Fail.AlreadyInParty;
            state.Me.party = idx;
            state.Me.loyalty = 50;
            FillRoles(state, idx);
            TurnEngine.AddFeed(state, "Flag", "game.council.feed.joined", PartyName(state, idx));
            return Fail.None;
        }

        public static void LeaveParty(GameState state)
        {
            int idx = PlayerParty(state);
            var p = PartyAt(state, idx);
            if (p == null) return;
            var me = state.Me;
            me.party = -1;
            me.loyalty = 0;
            foreach (var r in p.roles) if (r.studentId == me.id) r.studentId = -1;
            if (Members(state, idx).Count == 0 && p.custom)
            {
                p.disbanded = true;
                p.advisorId = -1;
                p.registered = false;
            }
            else FillRoles(state, idx);
        }

        /// <summary>ชวนเพื่อนเข้าพรรคของผู้เล่น: โอกาสขึ้นกับความสนิท ความเข้ากันของจุดยืน และพรรคเดิมของเขา</summary>
        public static int InviteChance(GameState state, Student s)
        {
            int idx = PlayerParty(state);
            if (idx < 0 || s == null) return 0;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            int close = rel?.close ?? 0;
            int chance = 25 + close * 45 / 100 + Match(state, s, idx) * 30 / 100;
            if (s.party >= 0) return 0;      // คนที่มีพรรคอยู่แล้วต้องลาออกก่อน
            chance += 8;
            return Clamp(chance, 5, 90);
        }

        public static Fail InviteStudent(GameState state, Student s)
        {
            int idx = PlayerParty(state);
            if (idx < 0) return Fail.NotMember;
            if (s == null || s.party == idx) return Fail.None;
            if (s.party >= 0) return Fail.AlreadyInParty;
            if (state.player.energy < 1) return Fail.Energy;
            state.player.energy -= 1;
            int roll = (int)(Hash(state.seed, s.id, state.clock.Turn, idx) % 100u);
            if (roll >= InviteChance(state, s)) return Fail.Refused;
            var oldParty = PartyAt(state, s.party);
            if (oldParty != null) foreach (var r in oldParty.roles) if (r.studentId == s.id) r.studentId = -1;
            int old = s.party;
            s.party = idx;
            s.loyalty = 55;
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            if (rel != null) { rel.known = true; rel.close = Clamp(rel.close + 3, 0, 100); }
            if (old >= 0) FillRoles(state, old);
            return Fail.None;
        }

        /// <summary>เปิดรับสมัครสมาชิกทั้งโรงเรียน: คนที่ยังไม่มีพรรคและจุดยืนเข้ากันอาจสมัครเอง (ทำได้เทิร์นละครั้ง)</summary>
        public static Fail RecruitDrive(GameState state, out int joined)
        {
            joined = 0;
            int idx = PlayerParty(state);
            if (idx < 0) return Fail.NotMember;
            var c = Ensure(state);
            if (c.driveTurn == state.clock.Turn + 1) return Fail.Used;
            if (state.player.energy < 2) return Fail.Energy;
            state.player.energy -= 2;
            c.driveTurn = state.clock.Turn + 1;
            int myId = state.player.studentId;
            foreach (var s in state.world.students
                .Where(x => x != null && x.party < 0 && x.id != myId && !SocialSystem.IsGraduatedOrInactive(x))
                .OrderByDescending(x => Match(state, x, idx)).Take(60))
            {
                if (joined >= 8) break;
                int m = Match(state, s, idx);
                if (m < 55) break;
                if ((int)(Hash(state.seed, s.id, state.clock.Turn, idx + 17) % 100u) >= 25 + (m - 55)) continue;
                s.party = idx;
                s.loyalty = 45;
                joined++;
            }
            if (joined > 0) FillRoles(state, idx);
            TurnEngine.AddFeed(state, "Megaphone", "game.council.feed.drive", "n:" + joined);
            return Fail.None;
        }

        public static bool DriveUsedNow(GameState state) => state.council.driveTurn == state.clock.Turn + 1;

        public static Fail SetRole(GameState state, string role, int studentId)
        {
            int idx = PlayerParty(state);
            var p = PartyAt(state, idx);
            if (p == null) return Fail.NotMember;
            if (!p.custom || p.founderId != state.Me.id) return Fail.NotFounder;
            var s = studentId >= 0 && studentId < state.world.students.Count ? state.world.students[studentId] : null;
            if (s == null || s.party != idx) return Fail.NotMember;
            var slot = p.roles.FirstOrDefault(r => r.role == role);
            if (slot == null) { slot = new PartyRoleSlot { role = role }; p.roles.Add(slot); }
            var other = p.roles.FirstOrDefault(r => r.studentId == studentId && r != slot);
            if (other != null) other.studentId = slot.studentId;      // สลับตำแหน่งกัน
            slot.studentId = studentId;
            if (role == "president") p.leader = studentId;
            else if (other != null && other.role == "president") p.leader = other.studentId;
            return Fail.None;
        }

        public static int AdvisorChance(GameState state, Teacher t)
        {
            int idx = PlayerParty(state);
            if (idx < 0 || t == null) return 0;
            var st = Stance(state, idx);
            int match = Clamp(100 - Dist(t.liberty, t.activity, t.equality, st.l, st.a, st.e) * 6 / 10, 0, 100);
            var rel = PeopleSystem.FindTeacherRelation(state, t.id);
            int chance = 10 + match * 45 / 100 + (rel?.close ?? 0) * 30 / 100 + (t.role == "council_advisor" ? 15 : 0);
            return Clamp(chance, 5, 90);
        }

        public static bool IsAdvisorElsewhere(GameState state, Teacher t, int idx) =>
            state.world.parties.Select((p, i) => (p, i)).Any(x => x.i != idx && !x.p.disbanded && x.p.advisorId == t.id);

        public static Fail InviteAdvisor(GameState state, Teacher t)
        {
            int idx = PlayerParty(state);
            var p = PartyAt(state, idx);
            if (p == null) return Fail.NotMember;
            if (!p.custom || p.founderId != state.Me.id) return Fail.NotFounder;
            if (t == null || IsAdvisorElsewhere(state, t, idx)) return Fail.Refused;
            if (state.player.energy < 1) return Fail.Energy;
            state.player.energy -= 1;
            int roll = (int)(Hash(state.seed, t.id, state.clock.Turn, idx + 11) % 100u);
            if (roll >= AdvisorChance(state, t)) return Fail.Refused;
            p.advisorId = t.id;
            var rel = PeopleSystem.FindOrCreateTeacherRelation(state, t);
            if (rel != null) { rel.known = true; rel.close = Clamp(rel.close + 3, 0, 100); }
            return Fail.None;
        }

        /// <summary>สิ่งที่ยังขาดก่อนสมัครลงเลือกตั้ง (ว่าง = สมัครได้)</summary>
        public static List<Fail> RegisterBlockers(GameState state, int idx)
        {
            var list = new List<Fail>();
            var p = PartyAt(state, idx);
            if (p == null) return list;
            if (!RegistrationOpen(state)) list.Add(Fail.Closed);
            if (Members(state, idx).Count < MinMembers) list.Add(Fail.NeedMembers);
            if (Advisor(state, idx) == null) list.Add(Fail.NeedAdvisor);
            if (RoleHolder(state, idx, "president") == null) list.Add(Fail.NeedPresident);
            return list;
        }

        public static Fail RegisterParty(GameState state)
        {
            int idx = PlayerParty(state);
            var p = PartyAt(state, idx);
            if (p == null) return Fail.NotMember;
            if (!p.custom || p.founderId != state.Me.id) return Fail.NotFounder;
            var b = RegisterBlockers(state, idx);
            if (b.Count > 0) return b[0];
            p.registered = true;
            TurnEngine.AddFeed(state, "Flag", "game.council.feed.registered", p.name);
            return Fail.None;
        }

        public static Fail Campaign(GameState state, int action)
        {
            int idx = PlayerParty(state);
            var p = PartyAt(state, idx);
            if (p == null) return Fail.NotMember;
            if (!CampaignOpen(state)) return Fail.Closed;
            if (action < 0 || action >= CampaignActions.Length) return Fail.Closed;
            var c = Ensure(state);
            if (c.actionTurn[action] == state.clock.Turn + 1) return Fail.Used;
            if (state.player.energy < CampaignCost[action]) return Fail.Energy;
            state.player.energy -= CampaignCost[action];
            c.actionTurn[action] = state.clock.Turn + 1;
            int sk = Array.IndexOf(GameCatalog.Skills, CampaignSkill[action]);
            int skill = sk >= 0 && sk < state.player.skills.Length ? state.player.skills[sk] : 10;
            int gain = 3 + skill / 12 + (int)(Hash(state.seed, state.clock.Turn, action, 5) % 3u);
            if (action == PosterAction) gain += ClubZoneSystem.TakePoster(state, ClubZoneSystem.Campaign);   // ป้ายที่ทำเองที่อาคารชมรม
            p.campaign += gain;
            state.player.recognition = Clamp(state.player.recognition + 1, 0, 100);
            TurnEngine.AddFeed(state, "Megaphone", "game.council.feed.campaign", "k:game.council.act." + CampaignActions[action], "n:" + gain);
            return Fail.None;
        }

        public static int CampaignGain(GameState state, int action)
        {
            int sk = Array.IndexOf(GameCatalog.Skills, CampaignSkill[action]);
            int skill = sk >= 0 && sk < state.player.skills.Length ? state.player.skills[sk] : 10;
            return 3 + skill / 12;
        }

        public static int CostOf(int action) => CampaignCost[action];
        public static string SkillOf(int action) => CampaignSkill[action];
        public static bool UsedNow(GameState state, int action) => state.council.actionTurn[action] == state.clock.Turn + 1;

        // ---------- วันเลือกตั้ง ----------

        public static bool PendingVote(GameState state) => Active(state) && state.council != null && state.council.pendingVote;

        /// <summary>พรรคที่อยู่ในบัตรเลือกตั้งปีนี้ (สมัครแล้ว ครบเงื่อนไข สูงสุด 5)</summary>
        public static List<int> Ballot(GameState state)
        {
            var list = new List<int>();
            foreach (int i in ActiveParties(state))
            {
                var p = state.world.parties[i];
                if (!p.registered) continue;
                if (Members(state, i).Count < MinMembers || Advisor(state, i) == null) continue;
                list.Add(i);
            }
            return list.Take(MaxParties).ToList();
        }

        public static void OnTurn(GameState state)
        {
            if (!Active(state)) return;
            var c = Ensure(state);
            int w = state.clock.week, d = state.clock.day;
            if (TermInYear(w) == 1 && WeekInTerm(w) == ElectionWeek && d == ElectionDay && !ElectionDoneThisYear(state) && !c.pendingVote)
            {
                c.pendingVote = true;
                c.playerVote = -2;
                TurnEngine.AddFeed(state, "Flag", "game.council.feed.election_day");
            }
            else if (TermInYear(w) == 1 && WeekInTerm(w) == 2 && d == 0)
                TurnEngine.AddFeed(state, "Flag", "game.council.feed.open");
            else if (TermInYear(w) == 1 && WeekInTerm(w) == RegisterDeadlineWeek && d == 2)
                TurnEngine.AddFeed(state, "Flag", "game.council.feed.deadline");

            // กลางปี: มีคนลาออกบ้างเล็กน้อย
            if (TermInYear(w) == 2 && WeekInTerm(w) == 1 && d == 0)
            {
                Churn(state, YearOf(state) * 3 + 1, 0.4f);
                foreach (int i in ActiveParties(state)) FillRoles(state, i);
            }

            QueueSession(state);
            ExtrasOnTurn(state);
        }

        // ---------- ประชุมสภา: ลงมติงบประมาณ (เทอม 1) และทบทวนผลงานรัฐบาล (เทอม 2) ----------

        public static readonly string[] SessionIds = { "budget", "review" };
        public static int SessionWeek(string id) => id == "budget" ? 9 : 7;
        public static int SessionTerm(string id) => id == "budget" ? 1 : 2;
        public const int SessionDay = 1;

        static string SessionKey(int year, string id) => "y" + year + ":" + id;

        static void QueueSession(GameState state)
        {
            var c = state.council;
            if (c.govParty < 0 || !string.IsNullOrEmpty(c.pendingSession)) return;
            int w = state.clock.week, d = state.clock.day, year = YearOf(state);
            if (c.govYear != year) return;
            foreach (var id in SessionIds)
            {
                if (TermInYear(w) != SessionTerm(id) || WeekInTerm(w) != SessionWeek(id) || d != SessionDay) continue;
                if (c.sessionsDone.Contains(SessionKey(year, id))) continue;
                int mine = PlayerParty(state);
                if (mine < 0) { RunSession(state, id, "abstain"); return; }     // ผู้เล่นไม่มีพรรค: สภาประชุมกันเอง
                c.pendingSession = id;
                TurnEngine.AddFeed(state, "Flag", "game.council.feed.session_today", "k:game.council.sess." + id + ".title");
                return;
            }
        }

        public static string PendingSession(GameState state) =>
            Active(state) && state.council != null ? state.council.pendingSession ?? "" : "";

        public sealed class SessionOutcome
        {
            public string Id, Choice;
            public bool Passed, InGov;
            public int SupportSeats, ApprovalDelta;
            public bool Fell;           // รัฐบาลถูกอภิปรายไม่ไว้วางใจ ประธานนักเรียนเปลี่ยนตัว
            public string NewPresident = "";
            /// <summary>ห้องที่รัฐบาลสัญญาไว้ดีขึ้นหรือแย่ลงเท่าไรตั้งแต่วันที่ได้เป็นรัฐบาล</summary>
            public readonly List<(string placeId, int change)> Promises = new List<(string, int)>();
        }

        /// <summary>ผู้เล่นลงมติ: support (สนับสนุน) · debate (อภิปรายคัดค้านรัฐบาลหรือผลักดันอย่างแข็งขัน) · abstain</summary>
        public static SessionOutcome ChooseSession(GameState state, string choice)
        {
            var c = state.council;
            string id = c.pendingSession;
            if (string.IsNullOrEmpty(id)) return null;
            if (choice == "debate")
            {
                if (state.player.energy < 1) return null;
                state.player.energy -= 1;
            }
            c.pendingSession = "";
            return RunSession(state, id, choice);
        }

        public static void AutoResolveSession(GameState state)
        {
            if (!string.IsNullOrEmpty(PendingSession(state))) ChooseSession(state, "abstain");
        }

        static SessionOutcome RunSession(GameState state, string id, string choice)
        {
            var c = state.council;
            int year = YearOf(state);
            var o = new SessionOutcome { Id = id, Choice = choice };
            c.sessionsDone.Add(SessionKey(year, id));
            int gov = c.govParty;
            var govParty = PartyAt(state, gov);
            if (govParty == null || govParty.disbanded) return o;
            int mine = PlayerParty(state);
            o.InGov = mine == gov;

            // เสียงหนุน: พรรครัฐบาล + พรรคอื่นที่จุดยืนใกล้รัฐบาล
            var gs = Stance(state, gov);
            int support = c.seats[gov];
            for (int i = 0; i < c.seats.Length; i++)
            {
                if (i == gov || c.seats[i] <= 0 || PartyAt(state, i) == null || PartyAt(state, i).disbanded) continue;
                var st = Stance(state, i);
                int close = Clamp(100 - Dist(gs.l, gs.a, gs.e, st.l, st.a, st.e), 0, 100);
                bool backs = (int)(Hash(state.seed, i, year * 5 + (id == "budget" ? 0 : 1), 51) % 100u) < close - 10;
                if (i == mine)
                {
                    // หัวหน้าพรรคผู้เล่น (ประธาน รอง เลขา) ชี้ขาดท่าทีของทั้งพรรค
                    string role = RoleOf(state, mine, state.player.studentId);
                    bool decides = role == "president" || role == "vice" || role == "secretary";
                    if (decides && choice == "support") backs = true;
                    else if (decides && choice == "debate") backs = false;
                    else if (!decides && choice == "support") backs = backs || (Hash(state.seed, i, year, 52) % 100u) < 40;
                }
                if (backs) support += c.seats[i];
            }
            if (o.InGov && choice == "support") support += 2;
            o.SupportSeats = support;
            o.Passed = support >= MajoritySeats;

            int delta = o.Passed ? 2 : -8;
            var p = state.player;
            if (choice == "debate" && !o.InGov)
            {
                int sk = Array.IndexOf(GameCatalog.Skills, "speech");
                int speech = sk >= 0 && sk < p.skills.Length ? p.skills[sk] : 10;
                bool win = (int)(Hash(state.seed, state.clock.Turn, 61, 0) % 100u) < 35 + speech / 2;
                if (win) { delta -= 4; p.recognition = Clamp(p.recognition + 3, 0, 100); TurnEngine.AddHappiness(p, 1); }
                else TurnEngine.AddHappiness(p, -1);
            }
            else if (choice == "debate" && o.InGov)
            {
                delta += 2;
                p.recognition = Clamp(p.recognition + 1, 0, 100);
            }
            else if (choice == "support" && o.InGov) delta += 1;
            if (id == "review") delta += ReviewPromises(state, o);
            c.approval = Clamp(c.approval + delta, 0, 100);
            o.ApprovalDelta = delta;
            TurnEngine.AddFeed(state, "Flag", o.Passed ? "game.council.feed.sess_pass" : "game.council.feed.sess_fail", "k:game.council.sess." + id + ".title", "n:" + support);

            // ทบทวนผลงาน: คะแนนนิยมต่ำมากถูกอภิปรายไม่ไว้วางใจ รองประธานรับช่วง
            if (id == "review" && c.approval < 30)
            {
                var vice = RoleHolder(state, gov, "vice");
                if (vice != null && vice.id != c.presidentId)
                {
                    c.presidentId = vice.id;
                    c.approval = 50;
                    o.Fell = true;
                    o.NewPresident = GameText.Nick(vice);
                    var slot = govParty.roles.FirstOrDefault(r => r.role == "president");
                    var vslot = govParty.roles.FirstOrDefault(r => r.role == "vice");
                    if (slot != null && vslot != null) { int t = slot.studentId; slot.studentId = vslot.studentId; vslot.studentId = t; govParty.leader = slot.studentId; }
                    TurnEngine.AddFeed(state, "Flag", "game.council.feed.no_confidence", o.NewPresident);
                }
            }
            return o;
        }

        public static void AutoResolvePending(GameState state)
        {
            AutoResolveSession(state);
            AutoResolveDrama(state);
            if (!PendingVote(state)) return;
            int idx = PlayerParty(state);
            CastVote(state, Ballot(state).Contains(idx) ? idx : -1);
        }

        /// <summary>ผู้เล่นลงคะแนน (partyIdx −1 = งดออกเสียง) แล้วนับคะแนนทั้งโรงเรียน</summary>
        public static ElectionResult CastVote(GameState state, int partyIdx)
        {
            var c = Ensure(state);
            if (!c.pendingVote) return null;
            c.playerVote = partyIdx;
            c.pendingVote = false;
            if (Ballot(state).Count == 0 && !ActiveParties(state).Any()) return null;
            return Resolve(state);
        }

        static ElectionResult Resolve(GameState state)
        {
            var c = state.council;
            int year = YearOf(state);
            var ballot = Ballot(state);
            var res = new ElectionResult { year = year };
            if (ballot.Count == 0)
            {
                // ไม่มีพรรคไหนสมัคร: ใช้พรรคเดิมที่ยังใช้งานได้ทั้งหมด
                foreach (int i in ActiveParties(state)) if (Members(state, i).Count > 0) ballot.Add(i);
                if (ballot.Count == 0) ballot.AddRange(ActiveParties(state));
                ballot = ballot.Take(MaxParties).ToList();
            }
            var stances = ballot.Select(i => Stance(state, i)).ToList();
            var pop = ballot.Select(i =>
            {
                var pres = RoleHolder(state, i, "president");
                return (pres != null ? pres.tier * 4 : 0) + (Advisor(state, i) != null ? 3 : 0) + Math.Min(10, PartyAt(state, i).campaign / 3) + PartyAt(state, i).lastYearSeats / 8;
            }).ToList();
            var votes = new int[ballot.Count];
            int eligible = 0, voters = 0;
            int myId = state.player.studentId;

            foreach (var s in state.world.students)
            {
                if (s == null || SocialSystem.IsGraduatedOrInactive(s)) continue;
                eligible++;
                if (s.id == myId)
                {
                    int k = ballot.IndexOf(c.playerVote);
                    if (k >= 0) { votes[k]++; voters++; }
                    continue;
                }
                int turnout = 68 + (s.party >= 0 ? 17 : 0);
                if ((int)(Hash(state.seed, s.id, year, 41) % 100u) >= turnout) continue;
                int best = -1, bestScore = 34;
                for (int k = 0; k < ballot.Count; k++)
                {
                    int score = 100 - Dist(s.liberty, s.activity, s.equality, stances[k].l, stances[k].a, stances[k].e) / 2;
                    if (s.party == ballot[k]) score += 40 + s.loyalty / 5;
                    score += pop[k] + (int)(Hash(state.seed, s.id, year * 7 + k, 43) % 18u);
                    if (score > bestScore) { bestScore = score; best = k; }
                }
                if (best >= 0) { votes[best]++; voters++; }
            }

            // จัดสรรที่นั่ง 90 ที่ตามสัดส่วน (ตกค้างสูงสุด)
            var seats = new int[ballot.Count];
            int total = votes.Sum();
            if (total == 0) { for (int k = 0; k < seats.Length; k++) seats[k] = Seats / ballot.Count; }
            else
            {
                var exact = votes.Select(v => (double)v * Seats / total).ToArray();
                for (int k = 0; k < seats.Length; k++) seats[k] = (int)Math.Floor(exact[k]);
                int left = Seats - seats.Sum();
                foreach (int k in Enumerable.Range(0, seats.Length).OrderByDescending(k => exact[k] - Math.Floor(exact[k])).Take(left)) seats[k]++;
            }

            int win = 0;
            for (int k = 1; k < ballot.Count; k++)
                if (seats[k] > seats[win] || (seats[k] == seats[win] && votes[k] > votes[win])) win = k;

            res.voters = voters;
            res.eligible = eligible;
            res.winner = win;
            res.majority = seats[win] >= MajoritySeats;
            res.playerVote = ballot.IndexOf(c.playerVote);
            if (c.playerVote < 0) res.playerVote = c.playerVote == -1 ? -1 : -2;
            for (int k = 0; k < ballot.Count; k++)
            {
                res.partyIdx.Add(ballot[k]);
                res.names.Add(PartyName(state, ballot[k]));
                res.colors.Add(PartyColor(state, ballot[k]));
                res.votes.Add(votes[k]);
                res.seats.Add(seats[k]);
                PartyAt(state, ballot[k]).lastYearSeats = seats[k];
            }
            Array.Clear(c.seats, 0, c.seats.Length);
            for (int k = 0; k < ballot.Count && k < c.seats.Length; k++) c.seats[ballot[k]] = seats[k];

            // ตั้งรัฐบาล
            int govIdx = ballot[win];
            var pres0 = RoleHolder(state, govIdx, "president");
            c.govParty = govIdx;
            c.govYear = year;
            c.presidentId = pres0 != null ? pres0.id : -1;
            res.presidentName = pres0 != null ? GameText.Nick(pres0) : "";
            int opp = -1;
            for (int k = 0; k < ballot.Count; k++) if (k != win && (opp < 0 || seats[k] > seats[opp])) opp = k;
            var spk = opp >= 0 ? RoleHolder(state, ballot[opp], "president") : RoleHolder(state, govIdx, "vice");
            c.speakerId = spk != null ? spk.id : -1;
            c.approval = Clamp(50 + votes[win] * 40 / Math.Max(1, total) + (res.majority ? 8 : -4), 20, 90);
            TakePromises(state, PartyAt(state, govIdx));

            c.hall.Add(new HallEntry { year = year, presidentName = res.presidentName, partyName = PartyName(state, govIdx), color = PartyColor(state, govIdx), isPlayer = pres0 != null && pres0.id == state.player.studentId });
            c.results.Add(res);
            if (c.results.Count > 8) c.results.RemoveAt(0);
            ApplyPlayerEffects(state, res, govIdx);
            return res;
        }

        static void ApplyPlayerEffects(GameState state, ElectionResult res, int govIdx)
        {
            var p = state.player;
            var gov = PartyAt(state, govIdx);
            string win = PartyName(state, govIdx);
            TurnEngine.AddFeed(state, "Trophy", "game.council.feed.result", win, "n:" + res.seats[res.winner]);
            int mine = PlayerParty(state);
            if (mine < 0) return;
            string role = RoleOf(state, mine, state.player.studentId);
            bool inGov = mine == govIdx;
            int rec, hap;
            switch (role)
            {
                case "president": rec = 8; hap = 6; break;
                case "vice": rec = 5; hap = 4; break;
                case "member": rec = 1; hap = 2; break;
                default: rec = 3; hap = 3; break;
            }
            if (!inGov) { rec = rec / 3; hap = Math.Max(0, hap / 2 - 1); }
            p.recognition = Clamp(p.recognition + rec, 0, 100);
            TurnEngine.AddHappiness(p, hap);
            TurnEngine.AddFeed(state, inGov ? "Trophy" : "Flag", inGov ? "game.council.feed.you_gov" : "game.council.feed.you_opp", "k:game.council.role." + role);
        }

        // ---------- สรุปสำหรับ UI ----------

        public static ElectionResult LastResult(GameState state) =>
            state.council?.results != null && state.council.results.Count > 0 ? state.council.results[state.council.results.Count - 1] : null;

        public static string StudentName(GameState state, int id) =>
            id >= 0 && id < state.world.students.Count ? GameText.Nick(state.world.students[id]) : "";
    }
}
