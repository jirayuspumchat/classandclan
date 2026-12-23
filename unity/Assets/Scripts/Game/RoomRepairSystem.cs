using System;
using System.Linq;

namespace ClassAndClan.Game
{
    public enum RepairMode { Self, Hire, Help, Patch, CoRepair }

    /// <summary>ผลของการซ่อมหนึ่งครั้ง ให้หน้าจอสร้างการ์ดผลลัพธ์</summary>
    public sealed class RepairOutcome
    {
        public bool Ok, Started, Failed, Finished, Patched, PaidSelf;
        public int Turns, FromFund, FromPlayer, Energy, SkillLine = -1, SkillGain;
        public Student Helper;
        public int HelperCloseDelta, HelperTrustDelta;
    }

    /// <summary>
    /// การซ่อมตามสาเหตุเชิงกลยุทธ์ (v2.0 Living Classroom)
    /// - ซ่อมประทัง (Patch): เร็ว ถูก ทุกคนทำได้ แต่เสื่อมเร็วขึ้น 2 เท่าและอาจหลุดพังซ้ำ
    /// - ซ่อมถาวรเอง (Self): ต้องมีทักษะถึงเกณฑ์ พลาดได้ ได้ทักษะช่าง
    /// - ชวนเพื่อนสายช่างช่วยซ่อม (CoRepair): ใช้ทักษะเพื่อนแทนเราได้ ลดโอกาสพลาด แต่ติดหนี้น้ำใจ (hasFavorOwed)
    /// - จ้างภารโรง (Hire): เลือกใช้เงินห้องหรือควักเงินตัวเองได้ (ควักเองได้ความประพฤติ/ชื่อเสียง)
    /// - ปล่อยค้าง >= 6 เทิร์น (2 สัปดาห์): อาการลุกลาม (escalated) ค่าซ่อมแพงขึ้น +50%
    /// - โครงการเมืองเงินห้อง (Fund Governance Scaffold): พร้อมเชื่อมหัวหน้าห้อง/สภาในรอบถัดไป
    /// </summary>
    public static class RoomRepairSystem
    {
        public const int HelpEnergy = 3, HelpSkill = 3, SuccessSkill = 2, FailSkill = 1, MaxFailChance = 50;
        public const int PatchEnergy = 1, PatchRestore = 25, EscalateAfterTurns = 6, EscalateSpread = 6, EscalateFrom = 15;
        public const int CoRepairMinRel = 20;
        /// <summary>โครงระบบการเมืองเงินห้อง (เปิดเต็มรูปแบบเมื่อระบบหัวหน้าห้อง/สภานักเรียนพร้อม)</summary>
        public const bool StrictFundPoliticsEnabled = false;
        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        public static int[] Skills(GameState s)
        {
            var p = s.player;
            if (p.craftSkills == null || p.craftSkills.Length < RoomDamageCatalog.SkillLines)
            {
                var old = p.craftSkills ?? new int[0];
                p.craftSkills = new int[RoomDamageCatalog.SkillLines];
                Array.Copy(old, p.craftSkills, Math.Min(old.Length, p.craftSkills.Length));
            }
            return p.craftSkills;
        }

        public static void AddSkill(GameState s, int line, int amount)
        {
            if (line < 0 || line >= RoomDamageCatalog.SkillLines || amount == 0) return;
            var k = Skills(s);
            k[line] = Clamp(k[line] + amount);
        }

        /// <summary>โอกาสซ่อมพลาด (%) : ทักษะถึงเกณฑ์ขั้นต่ำพลาด 50% ลดเป็นเส้นตรงจนถึงเกณฑ์ปลอดภัยที่ 0%</summary>
        public static int FailChance(GameState s, RoomDamageCatalog.RepairDef r, int effectiveSkill = -1)
        {
            if (r.Skill < 0) return 0;
            int skill = effectiveSkill >= 0 ? effectiveSkill : Skills(s)[r.Skill];
            if (skill >= r.SafeSkill || r.SafeSkill <= r.MinSkill) return 0;
            return Clamp(MaxFailChance * (r.SafeSkill - skill) / (r.SafeSkill - r.MinSkill), 0, MaxFailChance);
        }

        /// <summary>ค่าใช้จ่ายของแต่ละทาง (ถ้าอาการลุกลามแล้ว ค่าซ่อมแพงขึ้น +50%)</summary>
        public static int Cost(RoomDamageCatalog.RepairDef r, RepairMode mode, bool escalated = false)
        {
            int raw = mode == RepairMode.Hire ? r.Parts + r.Labor
                : mode == RepairMode.Patch ? (r.Parts > 0 ? Math.Max(5, r.Parts / 3) : 0)
                : (mode == RepairMode.Self || mode == RepairMode.CoRepair) ? r.Parts
                : 0;
            return escalated && mode != RepairMode.Patch ? (raw * 3 + 1) / 2 : raw;
        }

        /// <summary>หาเพื่อนร่วมห้องที่ช่วยซ่อมงานช่างสายนี้ได้ (สนิทหรือเชื่อใจ >= 20 · อยู่ชุมนุมช่างหรือมีฝีมือ)</summary>
        public static (Student helper, int skill) FindCoRepairHelper(GameState s, RoomDamageCatalog.RepairDef r)
        {
            if (s?.world == null || r == null || r.Skill < 0 || !r.SelfRepairable) return (null, 0);
            var peers = SocialSystem.ActiveClassmates(s);
            Student best = null;
            int bestSkill = 0;
            foreach (var mate in peers)
            {
                var rel = PeopleSystem.FindStudentRelation(s, mate.id);
                if (rel == null || (rel.close < CoRepairMinRel && rel.trust < CoRepairMinRel) || rel.hate >= 35) continue;
                int cl = ClubLine(mate.club);
                int sk = 18 + mate.study / 4;
                if (cl == r.Skill || cl == -1) sk += 28;
                else if (cl >= 0) sk += 12;
                if (sk < r.MinSkill) continue;
                if (sk > bestSkill) { bestSkill = sk; best = mate; }
            }
            return (best, bestSkill);
        }

        /// <summary>โครงระบบการเมืองเงินห้อง: ประเมินคะแนนความเห็นชอบเบิกเงินกองกลาง (0–100)</summary>
        public static int EvaluateFundConsensus(GameState s, RoomInventory inv, int amount)
        {
            if (s?.player == null || inv == null) return 100;
            int lead = s.player.skills != null && s.player.skills.Length > 1 ? s.player.skills[1] : 0;
            int speech = s.player.skills != null && s.player.skills.Length > 0 ? s.player.skills[0] : 0;
            int lowFundPen = inv.classFund - amount < 150 ? 25 : 0;
            int headBonus = 0;
            if (s.MyRoom != null && s.MyRoom.head >= 0)
            {
                var hRel = PeopleSystem.FindStudentRelation(s, s.MyRoom.head);
                if (hRel != null) headBonus = (hRel.close + hRel.trust) / 8 - hRel.hate / 5;
            }
            return Clamp(45 + (inv.fundTrust - 50) / 2 + (lead + speech) / 4 + headBonus - lowFundPen);
        }

        static void RecordFundSpend(RoomInventory inv, int fundUsed, bool approved = true)
        {
            if (inv == null || fundUsed <= 0) return;
            if (!approved)
            {
                inv.unapprovedFundSpend += fundUsed;
                inv.fundTrust = Clamp(inv.fundTrust - 6);
            }
            else if (inv.classFund < 100)
            {
                inv.fundTrust = Clamp(inv.fundTrust - 2);
            }
        }

        /// <summary>จ่ายโดยใช้เงินห้องก่อน หรือควักเงินตัวเองทั้งหมดเมื่อ paySelf = true</summary>
        static (int fund, int player) Pay(GameState s, RoomInventory inv, int amount, bool paySelf = false)
        {
            if (paySelf)
            {
                s.player.money -= amount;
                return (0, amount);
            }
            int fund = Math.Min(Math.Max(0, inv.classFund), amount);
            inv.classFund -= fund;
            RecordFundSpend(inv, fund, approved: true);
            int rest = amount - fund;
            s.player.money -= rest;
            return (fund, rest);
        }

        public static bool CanAfford(GameState s, RoomInventory inv, int amount, bool paySelf = false)
            => paySelf ? Math.Max(0, s.player.money) >= amount
            : Math.Max(0, inv.classFund) + Math.Max(0, s.player.money) >= amount;

        /// <summary>
        /// เหตุผลที่ยังซ่อมไม่ได้เป็นคีย์ข้อความ game.room.why.* · null = ทำได้
        /// Help ใช้ตอนภารโรงกำลังซ่อมชิ้นนี้อยู่ (causeId ไม่ใช้)
        /// </summary>
        public static string Blocker(GameState s, string itemId, int unit, string causeId, RepairMode mode, bool paySelf = false)
        {
            var inv = RoomItemSystem.Ensure(s);
            var x = inv?.items.Find(i => i.id == itemId);
            if (x == null || s.player == null) return "game.room.why.none";
            // ห้องส่วนกลาง: ครูผู้ดูแลซ่อมด้วยงบโรงเรียน ผู้เล่นแจ้งซ่อมหรืออาสาช่วยได้ (CommonRoomSystem)
            if (CommonRoomSystem.IsCommon(inv.placeId)) return "game.room.why.none";
            // ห้องคนอื่น: ซ่อมและใช้เงินกองกลางของห้องนั้นไม่ได้ (SchoolRoomsSystem)
            if (RoomItemSystem.Visiting(s)) return "game.room.why.visit";
            if (RoomItemSystem.HasUnits(x) != (unit >= 0) || (RoomItemSystem.HasUnits(x) && unit >= x.units.Count)) return "game.room.why.none";
            var t = RoomItemSystem.Target(x, unit);
            var p = s.player;
            if (mode == RepairMode.Help)
            {
                if (!t.HasJob || !t.jobHired) return "game.room.why.none";
                if (t.jobHelped) return "game.room.why.helped";
                return p.energy < HelpEnergy ? "game.room.why.energy" : null;
            }
            var k = t.causes?.Find(c => c.id == causeId);
            var r = RoomDamageCatalog.RepairFor(causeId);
            if (k == null || r == null) return "game.room.why.none";
            if (t.HasJob) return "game.room.why.job";
            int cost = Cost(r, mode, k.escalated);
            if (mode == RepairMode.Patch)
            {
                if (k.patched) return "game.room.why.patched";
                if (t.lastCaredTurn == s.clock.Turn) return "game.room.why.busy";
                if (p.energy < PatchEnergy) return "game.room.why.energy";
                return CanAfford(s, inv, cost, paySelf) ? null : (paySelf ? "game.room.why.money" : "game.room.why.cost");
            }
            if (!r.SelfRepairable) return "game.room.why.council";
            if (mode == RepairMode.Hire)
            {
                if (!r.Hireable) return "game.room.why.none";
                if (StrictFundPoliticsEnabled && !paySelf && EvaluateFundConsensus(s, inv, cost) < 40) return "game.room.why.consensus";
                return CanAfford(s, inv, cost, paySelf) ? null : (paySelf ? "game.room.why.money" : "game.room.why.cost");
            }
            if (t.lastCaredTurn == s.clock.Turn) return "game.room.why.busy";
            if (mode == RepairMode.CoRepair)
            {
                var (helper, _) = FindCoRepairHelper(s, r);
                if (helper == null) return "game.room.why.no_helper";
            }
            else if (r.Skill >= 0 && Skills(s)[r.Skill] < r.MinSkill) return "game.room.why.skill";
            if (p.energy < r.EnergyPerTurn) return "game.room.why.energy";
            return CanAfford(s, inv, cost, paySelf) ? null : (paySelf ? "game.room.why.money" : "game.room.why.cost");
        }

        public static RepairOutcome TryRepair(GameState s, string itemId, int unit, string causeId, RepairMode mode, bool paySelf = false)
        {
            var o = new RepairOutcome();
            if (Blocker(s, itemId, unit, causeId, mode, paySelf) != null) return o;
            var inv = RoomItemSystem.Ensure(s);
            var x = inv.items.Find(i => i.id == itemId);
            var t = RoomItemSystem.Target(x, unit);
            var p = s.player;
            int turn = s.clock.Turn;
            o.Ok = true;
            o.PaidSelf = paySelf;

            if (mode == RepairMode.Help)
            {
                var hr = RoomDamageCatalog.Repair(t.jobRepair);
                p.energy -= HelpEnergy;
                t.jobHelped = true;
                o.Energy = HelpEnergy;
                o.SkillLine = hr?.Skill ?? -1;
                o.SkillGain = o.SkillLine >= 0 ? HelpSkill : 0;
                AddSkill(s, o.SkillLine, o.SkillGain);
                p.conduct = Clamp(p.conduct + 1);
                return o;
            }

            var k = t.causes.Find(c => c.id == causeId);
            var r = RoomDamageCatalog.RepairFor(causeId);
            int cost = Cost(r, mode, k.escalated);
            (o.FromFund, o.FromPlayer) = Pay(s, inv, cost, paySelf);

            // ควักเงินตัวเองจ่ายเพื่อส่วนรวม: ได้ความประพฤติและชื่อเสียงในกลุ่ม
            if (paySelf && o.FromPlayer > 0)
            {
                p.conduct = Clamp(p.conduct + 1);
                inv.fundTrust = Clamp(inv.fundTrust + 2);
                int myGroup = s.Me != null && s.Me.group >= 0 && s.Me.group < GameCatalog.TeacherGroup ? s.Me.group : 0;
                if (p.reputation != null && myGroup < p.reputation.Length)
                    p.reputation[myGroup] = Clamp(p.reputation[myGroup] + 1);
            }

            if (mode == RepairMode.Patch)
            {
                p.energy -= PatchEnergy;
                o.Energy = PatchEnergy;
                o.Patched = true;
                o.Finished = true;
                t.lastCaredTurn = turn;
                k.patched = true;
                RoomItemSystem.Restore(t, causeId, PatchRestore);
                RoomItemSystem.ComputeRoomCondition(s);
                RoomItemEffects.Settle(s, x);
                return o;
            }

            o.Turns = r.Turns;
            if (mode == RepairMode.Hire)
            {
                StartJob(t, r, causeId, hired: true, r.Turns);
                o.Started = true;
                return o;
            }

            Student helper = null;
            int effectiveSkill = r.Skill >= 0 ? Skills(s)[r.Skill] : 0;
            if (mode == RepairMode.CoRepair)
            {
                int helperSkill;
                (helper, helperSkill) = FindCoRepairHelper(s, r);
                effectiveSkill = Math.Max(effectiveSkill, helperSkill);
                if (helper != null)
                {
                    o.Helper = helper;
                    var rel = PeopleSystem.FindOrCreateStudentRelation(s, helper);
                    int bc = rel.close, bt = rel.trust;
                    rel.close = Clamp(bc + 3);
                    rel.trust = Clamp(bt + 2);
                    if (rel.close > rel.peakClose) rel.peakClose = rel.close;
                    if (rel.trust > rel.peakTrust) rel.peakTrust = rel.trust;
                    rel.hasFavorOwed = true;
                    o.HelperCloseDelta = rel.close - bc;
                    o.HelperTrustDelta = rel.trust - bt;
                    NpcLifeSystem.ApplyInteraction(s, helper, 2, 1);
                }
            }

            p.energy -= r.EnergyPerTurn;
            o.Energy = r.EnergyPerTurn;
            t.lastCaredTurn = turn;
            if (r.Turns > 1)
            {
                StartJob(t, r, causeId, hired: false, r.Turns - 1, helper?.id ?? -1);
                o.Started = true;
                return o;
            }
            Finish(s, inv, x, t, r, causeId, hired: false, o, effectiveSkill);
            return o;
        }

        static void StartJob(RoomCareRuntime t, RoomDamageCatalog.RepairDef r, string causeId, bool hired, int turns, int helperId = -1)
        {
            t.jobRepair = r.Id;
            t.jobCause = causeId;
            t.jobHired = hired;
            t.jobHelped = false;
            t.jobTurnsLeft = Math.Max(1, turns);
            t.jobHelperId = helperId;
        }

        static void ClearJob(RoomCareRuntime t)
        {
            t.jobRepair = t.jobCause = "";
            t.jobTurnsLeft = 0;
            t.jobHired = t.jobHelped = false;
            t.jobHelperId = -1;
        }

        /// <summary>จบงานซ่อม: ภารโรงไม่พลาด · ผู้เล่นพลาดได้ตามทักษะ (หรือทักษะเพื่อนที่ช่วย) · ได้ทักษะทั้งสำเร็จและพลาด</summary>
        static void Finish(GameState s, RoomInventory inv, RoomItemRuntime x, RoomCareRuntime t,
            RoomDamageCatalog.RepairDef r, string causeId, bool hired, RepairOutcome o, int effectiveSkill = -1)
        {
            var rng = RoomItemSystem.TurnRandom(s, inv, causeId.Length + (x.units?.IndexOf(t as RoomUnitRuntime) ?? 0) + 7);
            o.Finished = true;
            bool fail = !hired && rng.Next(100) < FailChance(s, r, effectiveSkill);
            if (fail)
            {
                o.Failed = true;
                RoomItemSystem.AddDamage(t, causeId, r.FailDamage, turn: s.clock.Turn);
            }
            else
            {
                var c = t.causes?.Find(z => z.id == causeId);
                if (c != null) { c.patched = false; c.escalated = false; c.culpritId = -1; }
                RoomItemSystem.Restore(t, causeId, r.Restore);
            }
            if (!hired)
            {
                if (r.Skill >= 0)
                {
                    o.SkillLine = r.Skill;
                    o.SkillGain = fail ? FailSkill : SuccessSkill;
                    AddSkill(s, r.Skill, o.SkillGain);
                }
                else
                {
                    // งานทั่วไป: ทำความสะอาดและเติมของให้ห้อง
                    s.player.conduct = Clamp(s.player.conduct + 1);
                    TurnEngine.AddHappiness(s.player, 1);
                }
            }
            RoomItemSystem.ComputeRoomCondition(s);
            RoomItemEffects.Settle(s, x);
        }

        /// <summary>ต้นเทิร์น: ปล่อยของเสียหายหนัก (15 ขึ้นไป) ค้างเกิน 2 สัปดาห์ (6 เทิร์น) จะลุกลามและค่าซ่อมแพงขึ้น +50% · การสึกตามเวลาไม่ลุกลาม (ข้อตัดสินใจ 325)</summary>
        public static void AdvanceEscalation(GameState s, RoomInventory inv)
        {
            int turn = s.clock.Turn;
            foreach (var x in inv.items)
            {
                var targets = RoomItemSystem.HasUnits(x) ? x.units.Cast<RoomCareRuntime>().ToList() : new System.Collections.Generic.List<RoomCareRuntime> { x };
                bool notified = false;
                foreach (var t in targets)
                {
                    if (t.HasJob || t.causes == null) continue;
                    foreach (var k in t.causes.ToList())
                    {
                        if (RoomDamageCatalog.Cause(k.id)?.IsWear == true)
                        {
                            // เซฟเก่าที่การสึกตามเวลาเคยลุกลาม: คืนส่วนที่หักเกินไป
                            if (!k.escalated) continue;
                            k.escalated = false;
                            RoomItemSystem.Restore(t, k.id, EscalateSpread);
                            continue;
                        }
                        if (k.escalated || k.damage < EscalateFrom) continue;
                        if (k.createdTurn < 0) { k.createdTurn = turn; continue; }
                        if (turn - k.createdTurn < EscalateAfterTurns) continue;
                        k.escalated = true;
                        RoomItemSystem.AddDamage(t, k.id, EscalateSpread, turn: turn);
                        if (!notified)
                        {
                            notified = true;
                            TurnEngine.AddFeed(s, "BookWarn", "game.room.feed.escalated", "k:game.room.item." + x.id);
                        }
                    }
                }
            }
        }

        /// <summary>ต้นเทิร์น: งานที่ทำเองหักพลังงานรายวันและนับวัน · งานที่จ้างนับวัน · ครบแล้วจบงานและขึ้นข่าว</summary>
        internal static void AdvanceJobs(GameState s, RoomInventory inv)
        {
            foreach (var x in inv.items)
            {
                var targets = RoomItemSystem.HasUnits(x) ? x.units.Cast<RoomCareRuntime>().ToList() : new System.Collections.Generic.List<RoomCareRuntime> { x };
                foreach (var t in targets)
                {
                    if (!t.HasJob) continue;
                    var r = RoomDamageCatalog.Repair(t.jobRepair);
                    if (r == null) { ClearJob(t); continue; }
                    if (!t.jobHired) s.player.energy = Math.Max(0, s.player.energy - r.EnergyPerTurn);
                    if (--t.jobTurnsLeft > 0) continue;
                    bool hired = t.jobHired;
                    string cause = t.jobCause;
                    int helperId = t.jobHelperId;
                    ClearJob(t);
                    int effSkill = -1;
                    if (!hired && helperId >= 0 && r.Skill >= 0)
                    {
                        var helper = s.world.students.Find(z => z != null && z.id == helperId);
                        if (helper != null)
                        {
                            int cl = ClubLine(helper.club);
                            int hSk = 18 + helper.study / 4 + (cl == r.Skill || cl == -1 ? 28 : cl >= 0 ? 12 : 0);
                            effSkill = Math.Max(Skills(s)[r.Skill], hSk);
                        }
                    }
                    var o = new RepairOutcome();
                    Finish(s, inv, x, t, r, cause, hired, o, effSkill);
                    string key = hired ? "game.room.fixed" : o.Failed ? "game.room.feed.self_fail" : "game.room.feed.self_done";
                    TurnEngine.AddFeed(s, o.Failed ? "BookWarn" : "Wrench", key, "k:game.room.item." + x.id);
                }
            }
        }

        // ---------- ฝึกทักษะช่าง ----------

        /// <summary>ชุมนุมกลุ่มวิชาการงานอาชีพ: สายช่างที่ฝึกได้จากแต่ละชุมนุม (-1 = สลับสายทุกสัปดาห์)</summary>
        public static int ClubLine(string clubId)
        {
            switch (clubId)
            {
                case "ca_repair": return -1;
                case "ca_agri": return 0;
                case "ca_av": case "ca_cooking": case "ca_bakery": case "ca_barista": return 2;
                case "ca_diy": case "ca_floral": case "ca_coop": return 3;
                default: return -2;
            }
        }

        /// <summary>วันจันทร์: สมาชิกชุมนุมกลุ่มวิชาการงานอาชีพได้ทักษะช่าง +1 ในสายของชุมนุม</summary>
        internal static void OnMondayTraining(GameState s)
        {
            string club = s.clubs?.playerClubId;
            if (string.IsNullOrEmpty(club)) return;
            var def = ClubCatalog.Find(club);
            if (def == null || def.Category != "career") return;
            int line = ClubLine(club);
            if (line == -2) line = 3;
            if (line == -1) line = s.clock.week % 2; // ชุมนุมงานช่างและซ่อมบำรุง: สลับงานไม้กับงานไฟฟ้า
            AddSkill(s, line, 1);
        }

        /// <summary>ตั้งใจเรียนวิชาการงานอาชีพหนึ่งคาบ: ทักษะช่าง +1 สายที่หมุนตามสัปดาห์</summary>
        public static void OnCareerClass(GameState s, int week, int day) => AddSkill(s, (week + day) % RoomDamageCatalog.SkillLines, 1);
    }
}
