using System;
using System.Linq;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ผลกระทบปัจจุบันจาก 4 สถานะหลัก (การเรียน ความสุข ความนิยม สุขภาพ) และความเหนื่อยล้าสะสม
    /// แยกบทบาทชัดเจน: สุขภาพกายหล่อเลี้ยงพลังงานหลัก (⚡) · สุขภาพใจหล่อเลี้ยงพลังงานการเรียน (📘)
    /// </summary>
    public readonly struct StatImpact
    {
        public readonly int StudyTier;       // 0: ปกติ (>=35) · 1: ต่ำ (20..34) · 2: วิกฤต (<20)
        public readonly int HappinessTier;
        public readonly int PopularityTier;
        public readonly int HealthTier;
        public readonly int Fatigue;
        public readonly int EnergyPenalty;       // โทษต่อพลังงานหลัก (⚡)
        public readonly int StudyEnergyPenalty;  // โทษต่อพลังงานการเรียน (📘)
        public readonly int SocialPenalty;
        public readonly int StudentGainPct;
        public readonly int TeacherGainPct;
        public readonly int ExtraStudyDecay;
        public readonly int ExtraHappinessDecay;
        public readonly int ExtraHealthDecay;

        public int MaxTier => Math.Max(Math.Max(StudyTier, HappinessTier), Math.Max(PopularityTier, HealthTier));
        public bool HasAnyWarning => MaxTier > 0;
        public int RelationFadeExtra => PopularityTier >= 1 ? 1 : 0;
        public int RelationFadeAfterTurns => PopularityTier >= 2 ? 2 : 3;

        public StatImpact(int studyTier, int happinessTier, int popularityTier, int healthTier, int fatigue = 0)
        {
            StudyTier = studyTier;
            HappinessTier = happinessTier;
            PopularityTier = popularityTier;
            HealthTier = healthTier;
            Fatigue = fatigue;

            EnergyPenalty =
                (healthTier == 1 ? GameCatalog.LowHealthEnergyPenalty : healthTier >= 2 ? GameCatalog.CritHealthEnergyPenalty : 0) +
                (fatigue >= GameCatalog.FatigueMainEnergyAt ? GameCatalog.FatigueMainEnergyPenalty : 0);

            StudyEnergyPenalty =
                (happinessTier == 1 ? GameCatalog.LowHappinessStudyPenalty : happinessTier >= 2 ? GameCatalog.CritHappinessStudyPenalty : 0) +
                (healthTier >= 2 ? GameCatalog.CritHealthStudyPenalty : 0) +
                (fatigue >= GameCatalog.FatigueStudyCritAt ? GameCatalog.FatigueStudyCritPenalty :
                 fatigue >= GameCatalog.FatigueStudyWarnAt ? GameCatalog.FatigueStudyWarnPenalty : 0);

            SocialPenalty =
                (studyTier == 1 ? 5 : studyTier >= 2 ? 10 : 0) +
                (happinessTier == 1 ? 10 : happinessTier >= 2 ? 20 : 0) +
                (popularityTier == 1 ? 10 : popularityTier >= 2 ? 20 : 0) +
                (healthTier >= 2 ? 10 : 0);

            StudentGainPct = Math.Max(35, 100
                - (happinessTier == 1 ? 20 : happinessTier >= 2 ? 35 : 0)
                - (popularityTier == 1 ? 15 : popularityTier >= 2 ? 30 : 0));

            TeacherGainPct = Math.Max(35, 100
                - (studyTier == 1 ? 20 : studyTier >= 2 ? 40 : 0)
                - (happinessTier == 1 ? 10 : happinessTier >= 2 ? 20 : 0));

            ExtraStudyDecay =
                (healthTier == 1 ? 1 : healthTier >= 2 ? 2 : 0) +
                (happinessTier >= 2 ? 1 : 0);

            ExtraHappinessDecay =
                (studyTier == 1 ? 1 : studyTier >= 2 ? 2 : 0) +
                (popularityTier == 1 ? 1 : popularityTier >= 2 ? 2 : 0) +
                (healthTier >= 2 ? 1 : 0);

            ExtraHealthDecay =
                happinessTier == 1 ? 1 : happinessTier >= 2 ? 2 : 0;
        }
    }

    public readonly struct MainEnergyBreakdown
    {
        public readonly int Base;
        public readonly int HealthDelta;
        public readonly int FatigueDelta;
        public readonly int TraitDelta;
        public readonly int ClassBonus;
        public readonly int TotalMax;

        public MainEnergyBreakdown(int baseVal, int health, int fat, int trait, int classBonus, int totalMax)
        {
            Base = baseVal;
            HealthDelta = health;
            FatigueDelta = fat;
            TraitDelta = trait;
            ClassBonus = classBonus;
            TotalMax = totalMax;
        }
    }

    /// <summary>
    /// เดินเกมไปเทิร์นถัดไป (จันทร์ → พุธ → ศุกร์ → จันทร์สัปดาห์ถัดไป)
    /// จัดการพลังงานคู่ (⚡ พลังงานหลัก / 📘 พลังงานการเรียน), การลดลงของ 4 สถานะหลัก, งานส่งครู, และเหตุการณ์รายวัน
    /// </summary>
    public static class TurnEngine
    {
        public static int TierOf(int value) =>
            value < GameCatalog.StatCritBelow ? 2 :
            value < GameCatalog.StatWarnBelow ? 1 : 0;

        public static StatImpact EvaluateEffects(GameState state)
        {
            if (state?.player == null)
                return new StatImpact(0, 0, 0, 0, 0);
            var p = state.player;
            return new StatImpact(
                TierOf(p.study),
                TierOf(p.happiness),
                TierOf(Popularity(state)),
                TierOf(p.health),
                p.fatigue);
        }

        public static int PhysicalTraitDelta(CharacterData c)
        {
            if (c?.traits == null || c.traits.Count == 0) return 0;
            int delta = 0;
            if (c.traits.Contains("hyper")) delta += GameCatalog.HyperEnergy;
            if (c.traits.Contains("sporty")) delta += GameCatalog.SportyEnergy;
            if (c.traits.Contains("health_nut")) delta += GameCatalog.HealthNutEnergy;
            if (c.traits.Contains("sleepyhead")) delta += GameCatalog.SleepyEnergy;
            if (c.traits.Contains("lazy")) delta += GameCatalog.LazyEnergy;
            return Clamp(delta, -GameCatalog.PhysicalTraitCap, GameCatalog.PhysicalTraitCap);
        }

        /// <summary>พลังงานหลักสูงสุดพื้นฐานของเทิร์นวันนั้น รวมผลของนิสัยสายกายภาพ</summary>
        public static int EnergyMax(CharacterData c, int day)
        {
            int max = GameCatalog.EnergyByDay[Clamp(day, 0, GameCatalog.EnergyByDay.Length - 1)] + PhysicalTraitDelta(c);
            return Math.Max(GameCatalog.MinEnergyMax, max);
        }

        public static MainEnergyBreakdown BreakdownMainEnergy(GameState state, int day)
        {
            int baseVal = GameCatalog.EnergyByDay[Clamp(day, 0, GameCatalog.EnergyByDay.Length - 1)];
            int trait = PhysicalTraitDelta(state?.character);
            int health = 0, fat = 0;
            var p = state?.player;
            if (p != null)
            {
                if (p.health >= GameCatalog.StatHighAt && p.fatigue < 35)
                    health = GameCatalog.HighHealthEnergyBonus;
                else if (p.health < GameCatalog.StatCritBelow)
                    health = -GameCatalog.CritHealthEnergyPenalty;
                else if (p.health < GameCatalog.StatWarnBelow)
                    health = -GameCatalog.LowHealthEnergyPenalty;

                if (p.fatigue >= GameCatalog.FatigueMainEnergyAt)
                    fat = -GameCatalog.FatigueMainEnergyPenalty;
            }
            int detentionPen = (state?.social != null && state.clock != null && state.clock.Turn <= state.social.detentionUntilTurn)
                ? -GameCatalog.DetentionMainEnergyPenalty : 0;
            // ข้อเท้าพลิกหรือเป็นหวัด (AilmentSystem)
            health -= AilmentSystem.EnergyPenalty(state);
            int depressedPen = (p != null && p.depressed) ? -HostilitySystem.DepressedEnergyPenalty : 0;
            int classBonus = StudyPlan.ClassMainBonus(state, day);
            int core = Math.Max(GameCatalog.MinEnergyMax, baseVal + trait + health + fat + detentionPen + depressedPen);
            return new MainEnergyBreakdown(baseVal, health, fat + detentionPen + depressedPen, trait, classBonus, core + classBonus);
        }

        /// <summary>พลังงานหลักสูงสุดจริงของเทิร์นวันนั้น รวมผลสุขภาพ ความเหนื่อยล้า นิสัย และโบนัสฟุบหลับ/โดดคาบ</summary>
        public static int EnergyMax(GameState state, int day)
        {
            if (state == null) return 0;
            return BreakdownMainEnergy(state, day).TotalMax;
        }

        /// <summary>ค่าลืมบทเรียนต่อเทิร์น ใช้ร่วมกันระหว่างการหักจริงตอนจบเทิร์นและการคำนวณลูกศรแนวโน้มบนการ์ดวิชา</summary>
        public static int ExpectedStudyDecay(GameState state, int? evaluatedTurnKey = null)
        {
            var p = state?.player;
            var c = state?.character;
            if (p == null) return GameCatalog.StudyDecayPerTurn;
            int turnKey = evaluatedTurnKey ?? (state.clock.Turn + 1);
            var impact = EvaluateEffects(state);

            int studyDecay = GameCatalog.StudyDecayPerTurn;
            if (p.studyActTurn == turnKey) studyDecay = Math.Max(0, studyDecay - 1);
            else if (HasTrait(c, "nerd") || HasTrait(c, "good_memory")) studyDecay = Math.Max(1, studyDecay - 1);
            if (HasTrait(c, "sleepyhead") && p.fatigue >= 60) studyDecay += 1;
            studyDecay += impact.ExtraStudyDecay;
            return studyDecay;
        }

        /// <summary>ค่าขนมต่อสัปดาห์หลังหักค่าเรียนห้องพิเศษและบทลงโทษหักค่าขนมจากที่บ้าน ปัดเป็นหลักสิบ</summary>
        public static int Allowance(GameState state)
        {
            int cut = Math.Max(0, Math.Min(100, state.player.allowanceCut));
            int amt = ClassPlacement.AllowanceAfterCut(CreationRules.Allowance(state.character), cut);
            var soc = state?.social;
            if (soc != null && soc.allowancePenaltyPct > 0 && state.clock != null && state.clock.Turn <= soc.allowancePenaltyUntilTurn)
            {
                int pen = Clamp(soc.allowancePenaltyPct, 0, GameCatalog.MaxAllowancePenaltyPct);
                amt = Math.Max(50, ((amt * (100 - pen)) / 1000) * 10);
            }
            return amt;
        }

        /// <summary>ช่วงระดับความท้าทายในภาคเรียน: 0 = ปูพื้น (W1–3), 1 = ไต่ระดับ (W4–10), 2 = โค้งปลายภาค (W11–20)</summary>
        public static int TermPressurePhase(int week)
        {
            int wInTerm = ((Math.Max(1, week) - 1) % GameCatalog.TermWeeks) + 1;
            if (wInTerm <= 3) return 0;
            if (wInTerm <= 10) return 1;
            return 2;
        }

        /// <summary>
        /// ม.6 เทอม 2: สอบปลายภาคเร็วขึ้นเป็นสัปดาห์ที่ 12 (เหมือนโรงเรียนจริงที่สอบก่อนเด็กม.6 จะจบ) แล้วที่เหลือเป็นช่วงปลอดภาระ
        /// ไม่มีการบ้านใหม่ ครูไม่กักตัว ไม่มีเพื่อนมาขอติว เหลือแต่ TCAS ปาร์ตี้ และวันสุดท้าย
        /// </summary>
        public const int SeniorFinalWeek = 12;

        public static bool IsSeniorFinalTerm(int week) =>
            week > GameCatalog.TermWeeks * 11 && week <= GameCatalog.TermWeeks * 12;

        public static int FinalWeekInTerm(int week) => IsSeniorFinalTerm(week) ? SeniorFinalWeek : GameCatalog.TermWeeks;

        /// <summary>ม.6 หลังยื่นพอร์ตรอบแรก (เทอม 1 สัปดาห์ 9 เป็นต้นไป และทั้งเทอม 2): การบ้าน เหตุการณ์ในห้อง และเพื่อนมาติวเบาลง</summary>
        public static bool SeniorEase(GameState state)
        {
            int week = state?.clock?.week ?? 1;
            if (week <= GameCatalog.TermWeeks * 10) return false;
            if (week <= GameCatalog.TermWeeks * 11) return ((week - 1) % GameCatalog.TermWeeks) + 1 >= 9;
            return true;
        }

        public static bool SeniorBreak(GameState state)
        {
            int week = state?.clock?.week ?? 1;
            return IsSeniorFinalTerm(week) && ((week - 1) % GameCatalog.TermWeeks) + 1 > SeniorFinalWeek;
        }

        public static void Advance(GameState state)
        {
            if (state?.player == null || state.clock == null) return;
            if (state.player.ended || (state.study != null && state.study.graduated)) return; // จบเกมแล้ว (จบ ม.6 / โดนไล่ออก / ถอนตัว)
            var p = state.player;
            int prevTurn = state.clock.Turn;
            int prevWeek = state.clock.week;
            int prevDay = state.clock.day;
            int oldStudy = p.study;
            int oldHap = p.happiness;
            int oldPop = Popularity(state);
            int oldHealth = p.health;
            int prevEnergyMax = Math.Max(1, p.energyMax);
            int spentEnergy = Math.Max(0, prevEnergyMax - p.energy);

            // 0. หากมีสอบกลางภาค/ปลายภาค หรือการเลื่อนชั้นค้างจากเทิร์นก่อนหน้า ให้ประมวลผลก่อนเดินวันต่อ
            StudyPlan.AutoResolvePendingExam(state);
            GradePromotionSystem.AutoApplyPendingPromotion(state);
            GradePromotionSystem.ResolveClearanceDeadline(state);
            ClassroomEventSystem.AutoResolvePending(state);
            SchoolEventSystem.AutoResolvePending(state);
            FutureSystem.AutoResolvePending(state);
            StudentCouncilSystem.AutoResolvePending(state);
            ClassDutySystem.OnBeforeTurnAdvance(state);
            ClubSystem.OnBeforeTurnAdvance(state, prevWeek, prevDay);

            GrowthSystem.EndTurn(state);
            state.clock.Next();
            int week = state.clock.week, day = state.clock.day;
            var rng = new Random(unchecked(state.seed * 31 + state.clock.Turn * 7919));

            // 1. คาบเรียนของวันก่อนหน้า (เฉพาะวิชาที่มีตารางเรียนวันนั้น) และตรวจกำหนดส่งงาน/สรุปคะแนนโครงงาน
            StudyPlan.ApplyClasses(state, prevWeek, prevDay);
            StudyPlan.ResolveDueTasks(state);

            // 2. การลดลงของสถานะและความเหนื่อยล้าสะสม
            ApplyTurnStatDecay(state, prevTurn, spentEnergy, prevEnergyMax, day == 0);
            AilmentSystem.OnTurn(state);

            // 3. สอบกลางภาค (สัปดาห์ 10 จันทร์), สอบปลายภาค (สัปดาห์ 20 ศุกร์) และออกสมุดพกพร้อมรีเซ็ตคะแนน/เลื่อนชั้นสิ้นเทอม 2
            int currentTerm = ((week - 1) / GameCatalog.TermWeeks) + 1;
            int weekInTerm = ((week - 1) % GameCatalog.TermWeeks) + 1;
            if (prevWeek % GameCatalog.TermWeeks == 0 && prevDay == 2)
            {
                int completedTerm = prevWeek / GameCatalog.TermWeeks;
                var rep = StudyPlan.CompleteTermAndGenerateReport(state, completedTerm);
                if (completedTerm % 2 == 0 && !GradePromotionSystem.TryBeginClearance(state, rep))
                    GradePromotionSystem.PrepareAnnualPromotion(state, rep);
            }
            if (weekInTerm == GameCatalog.MidtermWeekInTerm && day == 0)
                StudyPlan.QueueExamSession(state, StudyPlan.ExamMidterm, currentTerm);
            else if (weekInTerm == FinalWeekInTerm(week) && day == 2)
                StudyPlan.QueueExamSession(state, StudyPlan.ExamFinal, currentTerm);

            SchoolEventSystem.QueueIfDue(state);
            FutureSystem.QueueIfDue(state);
            StudentCouncilSystem.OnTurn(state);

            StudyPlan.SyncStudy(state);
            ReportStatTransitions(state, oldStudy, p.study, oldHap, p.happiness, oldPop, Popularity(state), oldHealth, p.health);

            // 4. รีเซ็ตพลังงานหลัก (⚡) และพลังงานการเรียน (📘) ตามตารางเรียนของวันใหม่ + กำลังใจจากครู + ออกงานใหม่ประจำวัน
            p.energyMax = EnergyMax(state, day);
            p.energy = p.energyMax;
            StudyPlan.SyncTurnMainBonus(state, resetRecord: true);
            StudyPlan.RefreshStudyEnergy(state, resetTurn: true, logTrim: true);
            StudyPlan.RunTurnTeacherCare(state, rng);
            StudyPlan.SpawnTasksForTurn(state);
            ClubSystem.OnAfterTurnAdvance(state);

            ApplyCriticalSetbacks(state, oldStudy, oldHap, oldPop, oldHealth);
            // ท่าทีในคาบที่โดนปรับลงตอนพลังงานเรียนไม่พอ (สมองล้า) เปลี่ยนโบนัสพลังงานหลัก ให้พลังงานตามเพดานใหม่ทันที
            StudyPlan.SyncTurnMainBonus(state);

            if (day == 0)
            {
                int allowance = Allowance(state);
                p.money += allowance;
                AddFeed(state, "Coin", "game.feed.allowance", "n:" + allowance);
                foreach (var b in state.world.buildings)
                    if (b.id != "classroom" && !CommonRoomSystem.IsCommon(b.id))
                        b.condition = Math.Max(0, b.condition - GameCatalog.BuildingDecayPerWeek);
                RoomItemSystem.OnMonday(state);
                CommonRoomSystem.AfterMonday(state);
            }

            foreach (var entry in GameCatalog.Calendar)
                if (!entry.Milestone && entry.Week == week && entry.Day == day)
                    AddFeed(state, "Flag", "game.feed.cal." + entry.Id);

            // เหตุการณ์ในโรงเรียนตามปฏิทินทำให้จุดยืนของ NPC เอน (สอบนับตามสัปดาห์ในเทอม อย่างอื่นนับตามสัปดาห์ในปี)
            int wInYear = ((week - 1) % (GameCatalog.TermWeeks * 2)) + 1;
            int wInTerm = ((week - 1) % GameCatalog.TermWeeks) + 1;
            foreach (var entry in GameCatalog.Calendar)
            {
                bool exam = entry.Id == "midterm" || entry.Id == "final_exam";
                if (entry.Day == day && entry.Week == (exam ? (entry.Id == "final_exam" ? wInTerm + GameCatalog.TermWeeks - FinalWeekInTerm(week) : wInTerm) : wInYear))
                    NpcLifeSystem.OnSchoolEvent(state, entry.Id);
            }

            if (SeniorBreak(state) && day == 0)
                AddFeed(state, "Flag", "game.feed.senior." + (week % 6));

            PeopleSystem.FadeRelations(state);
            // NPC ยังไม่มีระบบเข้าพรรคอัตโนมัติในตอนนี้ ปล่อยกรอบพรรคว่างไว้ก่อน
            SocialSystem.OnTurnAdvance(state, rng);
            PeopleSystem.SimulateTurnEncounters(state, rng);
            PlaceSystem.OnTurnStart(state);
            ClassDutySystem.OnTurnStart(state);
        }

        static bool HasTrait(CharacterData c, string traitId) =>
            c?.traits != null && c.traits.Contains(traitId);

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        /// <summary>
        /// เปลี่ยนความสุขผู้เล่นทางเดียวของทั้งเกม: ค่าลบหักเต็ม ค่าบวกได้น้อยลงเมื่อสุขอยู่แล้ว (ยิ่งสูงยิ่งเติมยาก)
        /// คืนค่าที่เปลี่ยนจริงไว้แสดงผล
        /// </summary>
        /// floor: ค่าลบไม่กดต่ำกว่านี้ (ใช้กับโทษจากการปล่อยปละ เช่น งานเลยกำหนด ไม่ให้ทรุดถึง 0 จากการไม่ทำอะไรอย่างเดียว)
        public static int AddHappiness(PlayerState p, int delta, int floor = 0)
        {
            if (p == null || delta == 0) return 0;
            int before = p.happiness;
            if (delta > 0) delta = ScaledHappinessGain(before, delta);
            int after = Clamp(before + delta, 0, 100);
            if (delta < 0) after = Math.Min(before, Math.Max(after, floor));
            p.happiness = after;
            return p.happiness - before;
        }

        public static int ScaledHappinessGain(int happiness, int gain)
        {
            if (gain <= 0) return gain;
            int pct = happiness >= GameCatalog.HappinessGainHardAt ? GameCatalog.HappinessGainHardPct
                : happiness >= GameCatalog.HappinessGainSoftAt ? GameCatalog.HappinessGainSoftPct
                : happiness < GameCatalog.HappinessGainLowBelow ? GameCatalog.HappinessGainLowPct : 100;
            return Math.Max(1, (gain * pct + 50) / 100);
        }

        /// <summary>ค่าลดความสุขตามธรรมชาติต่อรอบ ยิ่งสูงยิ่งลดเร็ว</summary>
        public static int HappinessDecayAt(int happiness)
        {
            var at = GameCatalog.HappinessDecayBandAt;
            int band = 0;
            while (band < at.Length && happiness >= at[band]) band++;
            return GameCatalog.HappinessDecayByBand[band];
        }

        /// <summary>ช่วงสอบ: สัปดาห์ก่อนสอบและสัปดาห์สอบ ทั้งกลางภาคและปลายภาค</summary>
        public static bool IsExamCrunchWeek(int week)
        {
            int w = ((Math.Max(1, week) - 1) % GameCatalog.TermWeeks) + 1;
            int fw = FinalWeekInTerm(week);
            return w == GameCatalog.MidtermWeekInTerm - 1 || w == GameCatalog.MidtermWeekInTerm
                || w == fw - 1 || w == fw;
        }

        /// <summary>ลดค่าสถานะหลัก 4 ค่าและความเหนื่อยล้าเมื่อจบเทิร์น พร้อมผลพวงเชื่อมโยงทั้ง การเรียน ↔ ความสุข ↔ ความนิยม</summary>
        static void ApplyTurnStatDecay(GameState state, int prevTurn, int spentEnergy, int prevEnergyMax, bool isMonday)
        {
            var p = state.player;
            var c = state.character;
            var soc = SocialSystem.Ensure(state);
            var st = state.study;
            float spentRatio = (float)spentEnergy / Math.Max(1, prevEnergyMax);
            var preImpact = EvaluateEffects(state);

            var cPerks = CliqueSystem.ComputePlayerPerks(state);
            int burnoutThreshold = GameCatalog.IsolationBurnoutTurns + cPerks.BurnoutShield;

            // 0. ติดตามพฤติกรรมการตัดขาดสังคม (Loneliness/Burnout) และ Cross-Fatigue ระหว่าง 📘 กับ ⚡
            bool didSocial = p.socialActTurn == prevTurn + 1 || p.hangoutActTurn == prevTurn + 1;
            bool didHangout = p.hangoutActTurn == prevTurn + 1;
            if (didSocial)
            {
                soc.socialIsolationStreak = 0;
                if (soc.burnoutActive && (didHangout || p.happiness >= 42))
                {
                    soc.burnoutActive = false;
                    AddFeed(state, "Smile", "game.soc.feed.burnout_recovered");
                }
            }
            else
            {
                soc.socialIsolationStreak++;
                if (soc.socialIsolationStreak == GameCatalog.IsolationWarnTurns)
                    AddFeed(state, "FaceWarn", "game.soc.feed.lonely_warn");
                else if (soc.socialIsolationStreak >= burnoutThreshold && !soc.burnoutActive)
                {
                    soc.burnoutActive = true;
                    AddFeed(state, "FaceCrit", "game.soc.feed.burnout_start");
                }
            }

            // Passive Perks & Trade-offs จากสังกัดแก๊ง (Primary 100% + Secondary 38% / Floater)
            if (cPerks.HappinessRecoveryBonus > 0) TurnEngine.AddHappiness(p, cPerks.HappinessRecoveryBonus);
            if (cPerks.FatigueRecoveryBonus > 0) p.fatigue = Clamp(p.fatigue - cPerks.FatigueRecoveryBonus, 0, 100);
            if (cPerks.TeacherFriction > 0 && p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length && prevTurn % 3 == 0)
                p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - cPerks.TeacherFriction, 0, 100);
            if (cPerks.StudyPressureFloor > 0 && p.study < cPerks.StudyPressureFloor)
                TurnEngine.AddHappiness(p, -2, GameCatalog.PassiveHapDrainFloor);
            if (cPerks.PopularityAura > 0 && p.reputation != null && prevTurn % 4 == 0)
            {
                int actIdx = CliqueSystem.GroupIndexOf("activist");
                if (actIdx >= 0 && actIdx < p.reputation.Length)
                    p.reputation[actIdx] = Clamp(p.reputation[actIdx] + 1, 0, 100);
            }

            // Cross-Fatigue: โหมเรียนหนักติดกันทำให้สมองล้ากระทบเวลาคุยเพื่อน / โหมเที่ยวหนักติดกันทำให้ง่วงกระทบ 📘
            int studyMaxPrev = Math.Max(1, st?.studyEnergyMax ?? GameCatalog.BaseStudyEnergy);
            int studySpentPrev = st != null ? (studyMaxPrev - st.studyEnergy) : 0;
            bool heavyStudy = studySpentPrev * 100 >= studyMaxPrev * 82 && p.studyActTurn == prevTurn + 1;
            bool heavyPlay = spentRatio >= 0.78f && (didHangout || p.socialActTurn == prevTurn + 1);
            soc.heavyStudyStreak = heavyStudy ? soc.heavyStudyStreak + 1 : 0;
            soc.heavyPlayStreak = heavyPlay ? soc.heavyPlayStreak + 1 : 0;

            // 1. ความเหนื่อยล้าสะสม (เชื่อมทั้งแรงกาย ⚡ + โหมเรียนหนัก + ออร่าความสุขช่วยกันล้า)
            bool isHyper = HasTrait(c, "hyper");
            if (spentRatio >= 0.85f) p.fatigue += isHyper ? 22 : 16;
            else if (spentRatio >= 0.55f) p.fatigue += isHyper ? 10 : 6;
            else p.fatigue -= 18;

            if (soc.heavyStudyStreak >= 2) p.fatigue += 10;
            if (p.happiness >= GameCatalog.StatHighAt) p.fatigue -= 3;
            if (isMonday && p.health >= GameCatalog.StatWarnBelow && p.happiness >= GameCatalog.StatWarnBelow)
                p.fatigue -= 15;
            if (p.health < GameCatalog.StatCritBelow) p.fatigue += 14;
            else if (p.health < GameCatalog.StatWarnBelow) p.fatigue += 8;
            // พัดลม เก้าอี้ และเสาหลัก Utilities/Shared ของห้องเรียน
            p.fatigue += RoomItemEffects.Total(state, RoomEffectKind.Fatigue) + RoomPillarSystem.FatigueDelta(state);
            p.fatigue = Clamp(p.fatigue, 0, 100);

            // 2. การเรียน: หักเฉพาะโทษเพิ่มเติมเมื่อป่วย/เครียดหนัก/หมดไฟ
            int extraStudyDecay = preImpact.ExtraStudyDecay + (soc.burnoutActive ? 1 : 0);
            if (extraStudyDecay > 0)
                StudyPlan.AddStudy(state, -extraStudyDecay);

            // 3. ความนิยม: ถ้าตัดขาดสังคม >= 4 เทิร์น ยกเลิกพื้นกันตก 40 (ไหลลงได้จริงจนถูกลืม)
            int socialMask = p.socialActTurn == prevTurn + 1 ? p.socialGroupMask : 0;
            bool isolatedBreakFloor = soc.socialIsolationStreak >= GameCatalog.IsolationBurnoutTurns;
            if (p.reputation != null)
            {
                int groupCount = Math.Min(CreationCatalog.Groups.Length, p.reputation.Length);
                for (int g = 0; g < groupCount; g++)
                {
                    if ((socialMask & (1 << g)) != 0) continue;
                    if (isolatedBreakFloor)
                        p.reputation[g] = Clamp(p.reputation[g] - (GameCatalog.PopularityDecayPerTurn + 1), 0, 100);
                    else if (preImpact.HappinessTier >= 2)
                        p.reputation[g] = Clamp(p.reputation[g] - (GameCatalog.PopularityDecayPerTurn + 1), 0, 100);
                    else if (p.reputation[g] > GameCatalog.NaturalStatFloor)
                        p.reputation[g] = Math.Max(GameCatalog.NaturalStatFloor, p.reputation[g] - GameCatalog.PopularityDecayPerTurn);
                }
                if (preImpact.StudyTier >= 1 && GameCatalog.TeacherGroup < p.reputation.Length)
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - preImpact.StudyTier, 0, 100);
            }

            // 4. ความสุข (ศูนย์กลางอารมณ์): หากตัดขาดสังคม โดนกักตัวซ่อม หรือหมดไฟ ความสุขจะไหลทะลุพื้น 40 ลงจริง!
            // ค่าลดพื้นฐานโตตามระดับ (ยิ่งสูงยิ่งลดเร็ว) และหยุดที่พื้น 40 · ไปเที่ยวรอบนั้นลดน้อยลง 1
            int baseHapDecay = Math.Max(1, HappinessDecayAt(p.happiness) - (didHangout ? 1 : 0));
            int isolationDrain = soc.socialIsolationStreak >= GameCatalog.IsolationBurnoutTurns ? GameCatalog.IsolationHapDrainBurnout
                : soc.socialIsolationStreak >= GameCatalog.IsolationWarnTurns ? GameCatalog.IsolationHapDrainWarn : 0;
            int penaltyDrain = (state.clock.Turn <= soc.detentionUntilTurn ? 2 : 0)
                + (state.clock.Turn <= soc.groundingUntilTurn ? 2 : 0);
            // แรงกดดันตามจังหวะเรียน: ช่วงสอบ งานค้างหลายชิ้น และงานเลยกำหนด
            int pendingTasks = st?.tasks?.Count(t => !t.waitingGrade && !t.isRemedial) ?? 0;
            bool hasOverdue = st?.tasks?.Any(t => t.overdue) ?? false;
            int schoolDrain = (IsExamCrunchWeek(state.clock.week) ? GameCatalog.ExamCrunchHapDrain : 0)
                + (pendingTasks >= GameCatalog.TaskBacklogHapAt ? GameCatalog.TaskBacklogHapDrain : 0)
                + (hasOverdue ? 1 : 0);
            int stressDecay =
                (p.fatigue >= 85 ? 4 : p.fatigue >= 70 ? 2 : 0) +
                (HasTrait(c, "anxious") && (preImpact.StudyTier > 0 || preImpact.PopularityTier > 0 || p.fatigue >= 60) ? 1 : 0) +
                preImpact.ExtraHappinessDecay + isolationDrain + penaltyDrain + schoolDrain
                // แอร์และบรรยากาศห้องเรียน (Utilities / Shared)
                + RoomItemEffects.Total(state, RoomEffectKind.Happiness)
                + RoomPillarSystem.HappinessDrainDelta(state);

            if (p.happiness > GameCatalog.NaturalStatFloor)
                p.happiness = Math.Max(GameCatalog.NaturalStatFloor, p.happiness - baseHapDecay);
            // ค่าลดรายรอบหยุดที่พื้น 15 ปล่อยเฉย ๆ จึงไม่ทรุดถึง 0 (เหตุการณ์หรือคุยพลาดยังกดต่ำกว่านี้ได้)
            if (stressDecay > 0 && p.happiness > GameCatalog.PassiveHapDrainFloor)
                p.happiness = Math.Max(GameCatalog.PassiveHapDrainFloor, p.happiness - stressDecay);
            else if (stressDecay == 0 && isMonday && spentRatio < 0.5f && p.fatigue < 40 && !soc.burnoutActive && p.happiness < GameCatalog.NaturalStatFloor + 10)
                AddHappiness(p, 2);
            if (p.happiness < GameCatalog.PassiveHapDrainFloor)
                p.happiness = Math.Min(GameCatalog.PassiveHapDrainFloor, p.happiness + GameCatalog.LowHappinessRebound);

            // 5. สุขภาพ (รวมผลจากความสะอาดห้องเรียน Cleaning)
            // ลดวันละนิดเฉพาะส่วนที่เกินพื้น กินข้าว ออกกำลัง และพักที่ห้องพยาบาลช่วยดึงกลับ
            int healthDelta = (p.health > GameCatalog.NaturalStatFloor ? -GameCatalog.HealthDecayPerTurn : 0) + RoomPillarSystem.HealthDelta(state);
            // ทางฟื้นตัว: สุขภาพต่ำกว่า 20 ฟื้นเองช้า ๆ เพื่อไม่ให้ติดวงจรเหนื่อยล้า
            if (p.health < 20 && healthDelta <= 0) healthDelta = 1;
            if (healthDelta != 0)
                p.health = Clamp(p.health + healthDelta, 0, 100);
        }

        static void ReportStatTransitions(
            GameState state,
            int oldStudy, int newStudy,
            int oldHap, int newHap,
            int oldPop, int newPop,
            int oldHealth, int newHealth)
        {
            ReportOne(state, oldStudy, newStudy, "BookWarn", "ExamPaper", "study");
            ReportOne(state, oldHap, newHap, "FaceWarn", "Info", "happiness");
            ReportOne(state, oldPop, newPop, "StarWarn", "Users", "popularity");
            ReportOne(state, oldHealth, newHealth, "HeartWarn", "MedicalCross", "health");
        }

        static void ReportOne(GameState state, int prev, int next, string warnIcon, string critIcon, string statId)
        {
            int prevTier = TierOf(prev);
            int nextTier = TierOf(next);
            if (nextTier == prevTier) return;

            if (nextTier == 2) AddFeed(state, critIcon, "game.feed.crit_" + statId);
            else if (nextTier == 1 && prevTier == 0) AddFeed(state, warnIcon, "game.feed.low_" + statId);
            else if (nextTier == 0 && prevTier > 0) AddFeed(state, "Check", "game.feed.recover_" + statId);
        }

        /// <summary>ผลกระทบต่อเนื่องเป็นระยะเมื่อสถานะวิกฤต (&lt; 20): การเรียน/ความสุขกระทบแต้มเรียน · สุขภาพกระทบแต้มหลัก</summary>
        static void ApplyCriticalSetbacks(GameState state, int oldStudy, int oldHap, int oldPop, int oldHealth)
        {
            var p = state.player;
            int turn = state.clock.Turn;

            if (oldStudy < GameCatalog.StatCritBelow && p.study < GameCatalog.StatCritBelow && turn % 3 == 0)
            {
                if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - 2, 0, 100);
                StudyPlan.PenalizeStudyEnergy(state, 2);
                AddFeed(state, "ExamPaper", "game.feed.setback_study");
            }

            if (oldHap < GameCatalog.StatCritBelow && p.happiness < GameCatalog.StatCritBelow && turn % 3 == 1)
            {
                StudyPlan.PenalizeStudyEnergy(state, 3);
                AddFeed(state, "Info", "game.feed.setback_happiness");
            }

            if (oldHealth < GameCatalog.StatCritBelow && p.health < GameCatalog.StatCritBelow && turn % 3 == 2)
            {
                p.energy = Math.Max(5, p.energy - 5);
                AddFeed(state, "MedicalCross", "game.feed.setback_health");
            }

            if (oldPop < GameCatalog.StatCritBelow && Popularity(state) < GameCatalog.StatCritBelow && turn % 4 == 3)
            {
                Relation target = null;
                if (state.relations != null)
                {
                    foreach (var r in state.relations)
                    {
                        if (r == null || r.student < 0 || !r.known || r.close <= 5) continue;
                        if (target == null || r.close < target.close) target = r;
                    }
                }
                if (target != null) target.close = Clamp(target.close - 2, 0, 100);
                else p.energy = Math.Max(5, p.energy - 2);
                AddFeed(state, "Users", "game.feed.setback_popularity");
            }
        }

        static void Recruit(GameState state, Random rng)
        {
            var w = state.world;
            int myRoom = w.playerRoom;
            var cPerks = CliqueSystem.ComputePlayerPerks(state);
            double bulkMul = 1.0 + cPerks.RecruitBulkBonus / 100.0;
            foreach (var s in w.students)
            {
                if (s.grade != 1 || s.party >= 0 || s.id == state.player.studentId) continue;
                int party = WorldGenerator.NearestPartyOf(s, out double distance);
                double chance = GameCatalog.RecruitChancePerTurn;
                // Bulk Clique Recruitment: ถ้าหัวหน้าแก๊งอยู่พรรคไหน สมาชิกในแก๊งเดียวกันมีโอกาสตามเข้าพรรคนั้นสูงขึ้น
                var sq = CliqueSystem.CliqueOfStudent(state, s);
                if (sq != null && sq.leaderId >= 0 && sq.leaderId < w.students.Count && w.students[sq.leaderId].party >= 0)
                {
                    party = w.students[sq.leaderId].party;
                    chance *= 1.65 * bulkMul;
                }
                else if (distance > GameCatalog.JoinDistance) continue;
                if (rng.NextDouble() >= chance) continue;
                s.party = party;
                s.loyalty = 20 + rng.Next(31);
                if (s.room == myRoom && s.tier == 2) AddFeed(state, "Flag", "game.feed.joined", "s:" + s.id, "p:" + party);
            }

            if (state.clock.week != GameCatalog.RecruitToWeek || state.clock.day != 2) return;
            var members = w.students
                .Where(s => s != null && s.room == myRoom && s.party >= 0 && s.id != state.player.studentId).ToList();
            if (members.Count == 0) return;
            int top = members.GroupBy(s => s.party).OrderByDescending(g => g.Count()).First().Key;
            AddFeed(state, "Flag", "game.feed.recruit_summary", "n:" + members.Count, "p:" + top);
        }

        public static void AddFeed(GameState state, string icon, string key, params string[] args)
        {
            // A shared activity is the player's own news, even when the other student is a distant acquaintance.
            int tier = (key ?? "").StartsWith("game.story.", StringComparison.Ordinal) || key is "game.soc.feed.act_good" or "game.soc.feed.act_great" or "game.soc.feed.act_rough"
                ? FeedTierPlayer : FeedTier(state, args);
            // เรื่องของคนไกลตัวไม่ขึ้นฟีด ผู้เล่นรู้ได้จากเพื่อนสนิทเล่าเท่านั้น (ผู้ออกแบบสั่ง 2026-12-02)
            if (tier == FeedTierDistant && key != "game.feed.met_student" && !(key ?? "").StartsWith("game.soc.invite.")) return;
            state.feed.Add(new FeedEntry
            {
                week = state.clock.week, day = state.clock.day,
                icon = icon, key = key, args = args ?? new string[0],
                prio = tier,
            });
            TrimFeed(state);
        }

        public const int FeedTierPlayer = 0, FeedTierCloseFriend = 1, FeedTierKnown = 2, FeedTierDistant = 3;
        public const int FeedKnownPerDay = 3;          // เรื่องของเพื่อนร่วมห้องหรือคนรู้จัก ขึ้นได้ไม่เกินวันละ 3 เรื่อง
        public const int MaxFeedEntries = 1800;        // เพดานรายการฟีดสูงสุดในเซฟ (กันโตไม่จำกัดหลายหมื่นรายการ)
        public const int TrimFeedTarget = 1400;        // ตัดของเก่าทีละก้อนตามรอยต่อวัน เพื่อไม่ต้องเลื่อนลิสต์ทุกครั้งที่เพิ่ม

        /// <summary>ตัดรายการฟีดเก่าทิ้งตามรอยต่อวันเมื่อเกินเพดาน คงประวัติช่วงล่าสุดไว้ไม่เกิน MaxFeedEntries</summary>
        public static void TrimFeed(GameState state)
        {
            var feed = state?.feed;
            if (feed == null || feed.Count <= MaxFeedEntries) return;
            int remove = feed.Count - TrimFeedTarget;
            int cutWeek = feed[remove].week, cutDay = feed[remove].day;
            int aligned = remove;
            while (aligned < feed.Count && feed[aligned].week == cutWeek && feed[aligned].day == cutDay)
                aligned++;
            // ถ้าวันเดียวกันยาวจนกินหมดทั้งก้อน ให้ตัดตามจำนวนเป้าแทนเพื่อไม่ให้ล้างวันปัจจุบันทิ้ง
            int countToRemove = aligned < feed.Count ? aligned : remove;
            if (countToRemove > 0) feed.RemoveRange(0, countToRemove);
        }

        /// <summary>ระดับของเรื่องในฟีดจากคนที่ถูกพูดถึง (เอาคนที่ใกล้ผู้เล่นที่สุด) · ไม่มีใครถูกพูดถึง = เรื่องของผู้เล่นเอง</summary>
        public static int FeedTier(GameState state, string[] args)
        {
            if (args == null || state?.world?.students == null) return FeedTierPlayer;
            int best = int.MaxValue;
            foreach (var a in args)
            {
                if (a == null || !a.StartsWith("s:") || !int.TryParse(a.Substring(2), out int id)) continue;
                if (id == state.player.studentId || id < 0 || id >= state.world.students.Count) continue;
                var rel = PeopleSystem.FindStudentRelation(state, id);
                int t = rel != null && rel.known && rel.close >= 58 ? FeedTierCloseFriend
                    : (rel != null && rel.known) || state.world.students[id].room == state.world.playerRoom ? FeedTierKnown
                    : FeedTierDistant;
                if (t < best) best = t;
            }
            return best == int.MaxValue ? FeedTierPlayer : best;
        }

        public static int Popularity(GameState state)
        {
            var rep = state?.player?.reputation;
            if (rep == null || rep.Length == 0) return 0;
            var students = state?.world?.students;
            int groupLen = Math.Min(CreationCatalog.Groups.Length, rep.Length);
            if (students == null || students.Count == 0)
            {
                double fallback = 0;
                for (int g = 0; g < groupLen; g++) fallback += rep[g];
                return groupLen == 0 ? 0 : (int)Math.Round(fallback / groupLen);
            }
            var counts = new int[groupLen];
            foreach (var s in students)
                if (s != null && s.id != state.player.studentId && s.room >= 0 && s.grade <= GameCatalog.Grades && s.group >= 0 && s.group < counts.Length) counts[s.group]++;
            int total = counts.Sum();
            if (total == 0) return 0;
            double sum = 0;
            for (int g = 0; g < counts.Length; g++) sum += counts[g] * (double)rep[g];
            return (int)Math.Round(sum / total);
        }

        public static GameCatalog.CalendarDay NextMilestone(GameClock clock, out int days)
        {
            days = 0;
            foreach (var entry in GameCatalog.Calendar)
            {
                if (!entry.Milestone) continue;
                int diff = GameClock.DateOf(entry.Week, entry.Day) - clock.Date;
                if (diff < 0) continue;
                days = diff;
                return entry;
            }
            return null;
        }
    }
}
