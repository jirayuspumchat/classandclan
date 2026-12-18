using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    public sealed class PlaceActionResult
    {
        public bool Ok;
        public string ErrorKey = "";
        public string Summary = "";
        public readonly List<string> Chips = new List<string>();
        public bool NegativeNote;
    }

    /// <summary>
    /// สมองหลักของระบบสถานที่: ตรวจสอบโควตา พลังงาน สภาพอาคาร เป้าหมาย NPC และประมวลผลกิจกรรมทั้งเดี่ยวและคู่
    /// </summary>
    public static class PlaceSystem
    {
        public static PlaceState Ensure(GameState state)
        {
            if (state == null) return null;
            if (state.places == null) state.places = new PlaceState();
            var ps = state.places;
            if (ps.turnCounts == null) ps.turnCounts = new List<PlaceActionCounter>();
            if (ps.weekCounts == null) ps.weekCounts = new List<PlaceActionCounter>();
            if (ps.visits == null) ps.visits = new List<PlaceVisitRecord>();
            if (ps.unlockedSecrets == null) ps.unlockedSecrets = new List<string>();
            if (ps.pendingEvent == null) ps.pendingEvent = new PendingPlaceEvent();
            if (ps.recentEvents == null) ps.recentEvents = new List<string>();
            if (string.IsNullOrEmpty(ps.activeSection)) ps.activeSection = PlaceCatalog.SectionSchool;
            if (state.feed == null) state.feed = new List<FeedEntry>();

            RoomItemSystem.Ensure(state);
            SyncClock(state);
            return ps;
        }

        public static void SyncClock(GameState state)
        {
            if (state?.places == null || state.clock == null) return;
            var ps = state.places;
            int turnKey = state.clock.Turn + 1;
            if (ps.turnTracker != turnKey)
            {
                ps.turnTracker = turnKey;
                ps.turnCounts.Clear();
                if (ps.pendingEvent != null && ps.pendingEvent.Active && ps.pendingEvent.turn < state.clock.Turn)
                    ps.pendingEvent = new PendingPlaceEvent();
            }
            if (ps.weekTracker != state.clock.week)
            {
                ps.weekTracker = state.clock.week;
                ps.weekCounts.Clear();
            }
        }

        // ================= บัฟวิชาการโซน 1 (เชื่อมเข้า StudyPlan.ApplyClasses) =================

        public static bool HasLibraryFocusBuff(GameState state, int? turnOverride = null)
        {
            var ps = state?.places;
            if (ps == null || state.clock == null) return false;
            int t = turnOverride ?? state.clock.Turn;
            return ps.libraryFocusUntilTurn >= t;
        }

        public static int LibraryFocusTurnsLeft(GameState state)
        {
            var ps = state?.places;
            if (ps == null || state.clock == null || ps.libraryFocusUntilTurn < state.clock.Turn) return 0;
            return ps.libraryFocusUntilTurn - state.clock.Turn + 1;
        }

        public static bool HasLabBoostBuff(GameState state, int? turnOverride = null)
        {
            var ps = state?.places;
            if (ps == null || state.clock == null) return false;
            int t = turnOverride ?? state.clock.Turn;
            return ps.labBoostUntilTurn >= t;
        }

        public static int LabBoostTurnsLeft(GameState state)
        {
            var ps = state?.places;
            if (ps == null || state.clock == null || ps.labBoostUntilTurn < state.clock.Turn) return 0;
            return ps.labBoostUntilTurn - state.clock.Turn + 1;
        }

        public static bool HasDeskReadyBuff(GameState state, int? turnOverride = null)
        {
            var ps = state?.places;
            if (ps == null || state.clock == null) return false;
            int t = turnOverride ?? state.clock.Turn;
            return ps.deskOrganizedTurn == t + 1;
        }

        public static void GrantLibraryFocusBuff(GameState state, int turns)
        {
            var ps = Ensure(state);
            if (ps == null || state.clock == null || turns <= 0) return;
            int until = state.clock.Turn + turns - 1;
            if (until > ps.libraryFocusUntilTurn) ps.libraryFocusUntilTurn = until;
        }

        public static void GrantLabBoostBuff(GameState state, int turns)
        {
            var ps = Ensure(state);
            if (ps == null || state.clock == null || turns <= 0) return;
            int until = state.clock.Turn + turns - 1;
            if (until > ps.labBoostUntilTurn) ps.labBoostUntilTurn = until;
        }

        /// <summary>โบนัสความเข้าใจในคาบเรียนจากบัฟโฟกัสห้องสมุด (+1 ทุกวิชา) และบัฟแล็บ (+2 วิทย์/คณิต/อังกฤษ)</summary>
        public static int ClassMasteryBonus(GameState state, int subjectIdx, int turn)
        {
            int bonus = 0;
            if (HasLibraryFocusBuff(state, turn)) bonus += 1;
            if (HasLabBoostBuff(state, turn) && (subjectIdx == 1 || subjectIdx == 2 || subjectIdx == 4)) bonus += 2;
            return bonus;
        }

        /// <summary>โบนัสคะแนนเข้าเรียนในคาบ (×10) จากบัฟโฟกัสห้องสมุด (+15%) และการจัดโต๊ะเรียนวันนี้ (+0.1)</summary>
        public static int ClassScoreBonusX10(GameState state, int baseGainX10, int turn)
        {
            if (baseGainX10 <= 0) return 0;
            int bonus = 0;
            if (HasLibraryFocusBuff(state, turn))
                bonus += Math.Max(1, (int)Math.Round(baseGainX10 * 0.15f));
            if (HasDeskReadyBuff(state, turn))
                bonus += 1;
            return bonus;
        }

        public static int BoostWeakestSubject(GameState state, int amount, out int actualDelta)
        {
            actualDelta = 0;
            var st = StudyPlan.Ensure(state);
            int subj = PickWeakestSubject(st, null);
            if (st?.understanding == null || subj < 0 || subj >= st.understanding.Length) return 0;
            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + amount, 0, 100);
            actualDelta = st.understanding[subj] - before;
            StudyPlan.SyncStudy(state);
            if (state.player != null && state.clock != null)
                state.player.studyActTurn = state.clock.Turn + 1;
            return subj;
        }

        public static int BoostSpecificSubject(GameState state, int subjectIdx, int amount)
        {
            var st = StudyPlan.Ensure(state);
            if (st?.understanding == null || subjectIdx < 0 || subjectIdx >= st.understanding.Length) return 0;
            int before = st.understanding[subjectIdx];
            st.understanding[subjectIdx] = Clamp(before + amount, 0, 100);
            StudyPlan.SyncStudy(state);
            if (state.player != null && state.clock != null)
                state.player.studyActTurn = state.clock.Turn + 1;
            return st.understanding[subjectIdx] - before;
        }

        public static bool AddLabPrepPoint(GameState state)
        {
            var ps = Ensure(state);
            var st = StudyPlan.Ensure(state);
            if (ps == null) return false;
            ps.labPrepPoints++;
            if (ps.labPrepPoints % 3 == 0 && st?.portfolio != null)
            {
                var room = SafeMyRoom(state);
                int grade = room != null ? room.grade : 1;
                string tag = $"lab_comp_g{grade}_{ps.labPrepPoints / 3}";
                if (!st.portfolio.Contains(tag))
                {
                    st.portfolio.Add(tag);
                    return true;
                }
            }
            return false;
        }

        public static bool ApplyEventRomanceSpark(GameState state, Student partner) =>
            TouchSharedRomance(state, partner, playerChoseHeart: true);

        public static void ClampAndSyncAfterEvent(GameState state)
        {
            if (state?.player == null) return;
            ClampPlayer(state.player);
            StudyPlan.RefreshStudyEnergy(state);
        }

        public static void OnTurnStart(GameState state)
        {
            Ensure(state);
            RoomItemSystem.CompleteRepairs(state);
        }

        public static Room SafeMyRoom(GameState state)
        {
            var rooms = state?.world?.rooms;
            int idx = state?.world != null ? state.world.playerRoom : -1;
            return rooms != null && idx >= 0 && idx < rooms.Count ? rooms[idx] : null;
        }

        /// <summary>คืนค่าสภาพอาคาร 0–100 หรือ -1 หากสถานที่ไม่ได้ผูกกับอาคารใน World.buildings</summary>
        public static int BuildingCondition(GameState state, PlaceDef place)
        {
            if (state?.world?.buildings == null || place == null || string.IsNullOrEmpty(place.BuildingId))
                return -1;
            foreach (var b in state.world.buildings)
                if (b != null && b.id == place.BuildingId)
                    return Clamp(b.condition, 0, 100);
            return -1;
        }

        public static PlaceConditionTier ConditionTier(GameState state, PlaceDef place) =>
            PlaceCatalog.TierOf(BuildingCondition(state, place));

        public static int UsedThisTurn(GameState state, string actionId)
        {
            var ps = Ensure(state);
            if (ps == null) return 0;
            foreach (var c in ps.turnCounts)
                if (c != null && c.id == actionId) return c.count;
            return 0;
        }

        public static int UsedThisWeek(GameState state, string actionId)
        {
            var ps = Ensure(state);
            if (ps == null) return 0;
            foreach (var c in ps.weekCounts)
                if (c != null && c.id == actionId) return c.count;
            return 0;
        }

        public static int RemainingUses(GameState state, PlaceActionDef action)
        {
            if (state == null || action == null) return 0;
            int rem = int.MaxValue;
            if (action.MaxPerTurn > 0)
                rem = Math.Min(rem, Math.Max(0, action.MaxPerTurn - UsedThisTurn(state, action.Id)));
            if (action.MaxPerWeek > 0)
                rem = Math.Min(rem, Math.Max(0, action.MaxPerWeek - UsedThisWeek(state, action.Id)));
            return rem == int.MaxValue ? 1 : rem;
        }

        public static bool MatchesTarget(PlaceActionDef action, PlaceOccupant target)
        {
            if (action == null) return false;
            switch (action.Target)
            {
                case PlaceActionTarget.None: return true;
                case PlaceActionTarget.Student: return target != null && target.IsStudent;
                case PlaceActionTarget.Teacher: return target != null && target.IsTeacher;
                case PlaceActionTarget.AnyPerson: return target != null && (target.IsStudent || target.IsTeacher);
                default: return false;
            }
        }

        public static PlaceOccupant DefaultTargetFor(PlaceActionDef action, List<PlaceOccupant> occupants, PlaceOccupant preferred = null)
        {
            if (action == null || action.Target == PlaceActionTarget.None) return null;
            if (preferred != null && MatchesTarget(action, preferred)) return preferred;
            if (occupants == null) return null;
            foreach (var occ in occupants)
                if (MatchesTarget(action, occ)) return occ;
            return null;
        }

        public static int AvailableActionsCount(GameState state, PlaceDef place)
        {
            if (state == null || place == null) return 0;
            Ensure(state);
            var occupants = PlaceNpcPresence.GetOccupants(state, place.Id);
            int open = 0;
            foreach (var a in place.Actions)
            {
                if (RemainingUses(state, a) <= 0) continue;
                if (a.Target != PlaceActionTarget.None && DefaultTargetFor(a, occupants) == null) continue;
                open++;
            }
            return open;
        }

        public static int VisitCount(GameState state, string placeId)
        {
            var ps = Ensure(state);
            if (ps == null) return 0;
            foreach (var v in ps.visits)
                if (v != null && v.placeId == placeId) return v.visits;
            return 0;
        }

        /// <summary>คำนวณต้นทุนพลังงานการเรียนจริง (เช่น คลินิกครูลดแต้มเมื่อผู้เล่นถนัดวิชานั้น)</summary>
        public static int EffectiveStudyCost(GameState state, PlaceActionDef action, PlaceOccupant target = null)
        {
            if (action == null) return 0;
            if (action.Id == PlaceCatalog.ActTeachersClinic && state?.study != null && target?.Teacher != null)
            {
                int subjIdx = ResolveTeacherSubject(state, target.Teacher, target.SubjectIndex);
                if (subjIdx >= 0 && subjIdx < state.study.aptitude.Length)
                    return Math.Max(1, GameCatalog.TeacherClinicStudyCost - (state.study.aptitude[subjIdx] >= 1 ? 1 : 0));
            }
            return action.StudyEnergyCost;
        }

        public static bool CanRun(GameState state, PlaceActionDef action, out string reasonKey) =>
            CanRun(state, action, null, out reasonKey);

        public static bool CanRun(GameState state, PlaceActionDef action, PlaceOccupant target, out string reasonKey)
        {
            reasonKey = "";
            if (state?.player == null || state.clock == null || action == null)
            {
                reasonKey = "game.place.err.unavailable";
                return false;
            }
            if (state.player.ended || (state.study != null && state.study.graduated))
            {
                reasonKey = "game.place.err.ended";
                return false;
            }
            Ensure(state);
            StudyPlan.Ensure(state);
            StudyPlan.RefreshStudyEnergy(state);

            if (action.Target != PlaceActionTarget.None && !MatchesTarget(action, target))
            {
                reasonKey = action.Target == PlaceActionTarget.Teacher
                    ? "game.place.err.need_teacher"
                    : action.Target == PlaceActionTarget.Student
                        ? "game.place.err.need_student"
                        : "game.place.err.need_person";
                return false;
            }

            if (action.MaxPerWeek > 0 && UsedThisWeek(state, action.Id) >= action.MaxPerWeek)
            {
                reasonKey = "game.place.err.week_limit";
                return false;
            }
            if (action.MaxPerTurn > 0 && UsedThisTurn(state, action.Id) >= action.MaxPerTurn)
            {
                reasonKey = "game.place.err.turn_limit";
                return false;
            }

            // ตรวจเงื่อนไขเฉพาะของคลินิกครูและขอแนวข้อสอบ (เชื่อม StudyPlan โดยตรง)
            if (action.Id == PlaceCatalog.ActTeachersClinic)
            {
                int subjIdx = ResolveTeacherSubject(state, target.Teacher, target.SubjectIndex);
                if (subjIdx < 0)
                {
                    reasonKey = "game.place.err.need_subject_teacher";
                    return false;
                }
                if (!StudyPlan.CanUseTeacherClinic(state, subjIdx, out string clinicReason))
                {
                    reasonKey = !string.IsNullOrEmpty(clinicReason) ? clinicReason : "game.place.err.clinic_locked";
                    return false;
                }
            }
            else if (action.Id == PlaceCatalog.ActTeachersExamHint)
            {
                int subjIdx = ResolveTeacherSubject(state, target.Teacher, target.SubjectIndex);
                if (subjIdx < 0)
                {
                    reasonKey = "game.place.err.need_subject_teacher";
                    return false;
                }
                if (!StudyPlan.IsExamReviewWeek(state))
                {
                    reasonKey = "game.place.err.not_exam_week";
                    return false;
                }
                int curTerm = CurrentTermOf(state);
                if (state.study.teacherExamHintTerm != null && subjIdx < state.study.teacherExamHintTerm.Length &&
                    state.study.teacherExamHintTerm[subjIdx] == curTerm)
                {
                    reasonKey = "game.place.err.hint_already";
                    return false;
                }
                var rel = PeopleSystem.FindTeacherRelation(state, target.Teacher.id);
                int lv = StudyPlan.TeacherBondLevel(rel);
                if (rel == null || (lv < 3 && !(lv >= 2 && target.Teacher.temper == "lazy")))
                {
                    reasonKey = "game.place.err.hint_need_bond";
                    return false;
                }
            }

            int sCost = EffectiveStudyCost(state, action, target);
            if (action.MainEnergyCost > 0 && state.player.energy < action.MainEnergyCost)
            {
                reasonKey = "game.place.err.energy";
                return false;
            }
            if (sCost > 0 && state.study.studyEnergy < sCost)
            {
                reasonKey = "game.place.err.study_energy";
                return false;
            }
            if (action.MoneyCost > 0 && state.player.money < action.MoneyCost)
            {
                reasonKey = "game.place.err.money";
                return false;
            }
            return true;
        }

        public static PlaceActionResult Run(GameState state, string actionId, PlaceOccupant target = null)
        {
            var result = new PlaceActionResult();
            var action = PlaceCatalog.FindAction(actionId);
            var place = action != null ? PlaceCatalog.FindPlace(action.PlaceId) : null;
            if (action == null || place == null)
            {
                result.ErrorKey = "game.place.err.unavailable";
                result.Summary = Loc.Get(result.ErrorKey);
                return result;
            }

            // หากเป็นกิจกรรมที่ต้องมีคนแต่ผู้เรียกไม่ได้ระบุ ให้เลือกคนแรกที่เข้าเงื่อนไขในสถานที่นั้นอัตโนมัติ
            if (action.Target != PlaceActionTarget.None && target == null)
            {
                var occupants = PlaceNpcPresence.GetOccupants(state, place.Id);
                target = DefaultTargetFor(action, occupants);
            }

            if (!CanRun(state, action, target, out string reasonKey))
            {
                result.ErrorKey = reasonKey;
                result.Summary = Loc.Get(reasonKey);
                return result;
            }

            var p = state.player;
            var st = state.study;
            var ps = Ensure(state);
            int turnKey = state.clock.Turn + 1;
            var tier = ConditionTier(state, place);
            float mult = PlaceCatalog.ConditionMultiplier(tier);

            // คลินิกครูและขอแนวข้อสอบหักพลังงานภายใน StudyPlan อยู่แล้ว จึงไม่หักซ้ำที่นี่
            bool delegatedCost = action.Id == PlaceCatalog.ActTeachersClinic || action.Id == PlaceCatalog.ActTeachersExamHint;
            if (!delegatedCost)
            {
                if (action.MainEnergyCost > 0)
                    p.energy = Math.Max(0, p.energy - action.MainEnergyCost);
                int sCost = EffectiveStudyCost(state, action, target);
                if (sCost > 0)
                {
                    st.studyEnergySpent = Math.Min(st.studyEnergyMax, st.studyEnergySpent + sCost);
                    StudyPlan.RefreshStudyEnergy(state);
                }
                if (action.MoneyCost > 0)
                    p.money = Math.Max(0, p.money - action.MoneyCost);
            }

            switch (action.Id)
            {
                // --- Phase 1.1: กิจกรรมเดี่ยว ---
                case PlaceCatalog.ActClassroomReview:
                    ExecuteClassroomReview(state, mult, tier, turnKey, result);
                    break;
                case PlaceCatalog.ActClassroomNap:
                    ExecuteClassroomNap(state, mult, tier, result);
                    break;
                case PlaceCatalog.ActClassroomTidy:
                    ExecuteClassroomTidy(state, tier, turnKey, result);
                    break;
                case PlaceCatalog.ActLibraryStudy:
                    ExecuteLibraryStudy(state, mult, tier, turnKey, result);
                    break;
                case PlaceCatalog.ActLibraryLeisure:
                    ExecuteLibraryLeisure(state, mult, tier, result);
                    break;
                case PlaceCatalog.ActLabPractice:
                    ExecuteLabPractice(state, turnKey, result);
                    break;
                case PlaceCatalog.ActLabProject:
                    ExecuteLabProject(state, turnKey, result);
                    break;
                case PlaceCatalog.ActTeachersHelp:
                    ExecuteTeachersHelp(state, result);
                    break;
                case PlaceCatalog.ActTeachersConsult:
                    ExecuteTeachersConsult(state, turnKey, result);
                    break;

                // --- Phase 1.2: กิจกรรมร่วมกับ NPC & เชื่อมระบบครู ---
                case PlaceCatalog.ActClassroomTutor:
                    ExecuteClassroomTutor(state, target.Student, mult, tier, turnKey, result);
                    break;
                case PlaceCatalog.ActClassroomNoteSweet:
                    ExecuteClassroomNoteSweet(state, target.Student, turnKey, result);
                    break;
                case PlaceCatalog.ActClassroomNoteTease:
                    ExecuteClassroomNoteTease(state, target.Student, result);
                    break;
                case PlaceCatalog.ActLibraryPeerTutor:
                    ExecuteLibraryPeerTutor(state, target.Student, mult, tier, turnKey, result);
                    break;
                case PlaceCatalog.ActLabPairTrain:
                    ExecuteLabPairTrain(state, target, turnKey, result);
                    break;
                case PlaceCatalog.ActTeachersClinic:
                    if (!ExecuteTeachersClinic(state, target, result)) return result;
                    break;
                case PlaceCatalog.ActTeachersExamHint:
                    if (!ExecuteTeachersExamHint(state, target, result)) return result;
                    break;
                case PlaceCatalog.ActTeachersFollowup:
                    ExecuteTeachersFollowup(state, target, turnKey, result);
                    break;
            }

            IncrementCounter(ps.turnCounts, action.Id);
            if (action.MaxPerWeek > 0) IncrementCounter(ps.weekCounts, action.Id);
            RecordVisit(ps, place.Id, state.clock.Turn);

            ClampPlayer(p);
            StudyPlan.RefreshStudyEnergy(state);
            PlaceEventSystem.TryTriggerAfterAction(state, place, action.Id);
            result.Ok = true;
            return result;
        }

        // ================= กิจกรรมเดี่ยว Phase 1.1 =================

        static void ExecuteClassroomReview(GameState state, float mult, PlaceConditionTier tier, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            int subj = PickWeakestSubject(st, null);
            int gain = Math.Max(2, (int)Math.Round(5.5f * mult));
            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + gain, 0, 100);
            int delta = st.understanding[subj] - before;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.fatigue = Clamp(p.fatigue + 2, 0, 100);

            string subjName = SubjectLabel(subj);
            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", subjName, delta));
            else
            {
                int bonusHap = TurnEngine.AddHappiness(p, 1);
                if (bonusHap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", bonusHap));
            }

            if (tier == PlaceConditionTier.Excellent)
            {
                int hapDelta = TurnEngine.AddHappiness(p, 2);
                if (hapDelta > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));
                GrantLibraryFocusBuff(state, 2);
                res.Chips.Add(Loc.Format("game.place.delta.lib_focus", 2));
            }
            else if (tier == PlaceConditionTier.Critical)
            {
                int hapDelta = TurnEngine.AddHappiness(p, -1);
                if (hapDelta < 0) res.Chips.Add(Loc.Format("game.place.delta.hap_down", -hapDelta));
                res.NegativeNote = true;
            }

            string feedKey = tier == PlaceConditionTier.Critical
                ? "game.place.feed.classroom_review_worn"
                : "game.place.feed.classroom_review";
            TurnEngine.AddFeed(state, "PlaceClassroom", feedKey, "k:game.subject." + GameCatalog.Subjects[subj]);
            res.Summary = Loc.Format(feedKey, subjName);
        }

        static void ExecuteClassroomNap(GameState state, float mult, PlaceConditionTier tier, PlaceActionResult res)
        {
            var p = state.player;
            int fatDrop = Math.Max(3, (int)Math.Round(7f * mult));
            int oldFat = p.fatigue;
            p.fatigue = Clamp(p.fatigue - fatDrop, 0, 100);
            int actualFatDrop = oldFat - p.fatigue;

            int energyGain = oldFat >= 15
                ? Math.Max(1, (int)Math.Round(3f * mult))
                : Math.Max(1, (int)Math.Round(2f * mult));
            int oldEnergy = p.energy;
            p.energy = Clamp(p.energy + energyGain, 0, p.energyMax);
            int actualEnergy = p.energy - oldEnergy;

            if (actualFatDrop > 0)
                res.Chips.Add(Loc.Format("game.place.delta.fatigue_down", actualFatDrop));
            if (actualEnergy > 0)
                res.Chips.Add(Loc.Format("game.place.delta.energy_up", actualEnergy));

            if (tier == PlaceConditionTier.Excellent || tier == PlaceConditionTier.Normal)
            {
                int hapGain = tier == PlaceConditionTier.Excellent ? 2 : 1;
                int hapDelta = TurnEngine.AddHappiness(p, hapGain);
                if (hapDelta > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));
            }
            else if (tier == PlaceConditionTier.Critical)
            {
                res.NegativeNote = true;
            }

            string feedKey = tier == PlaceConditionTier.Critical || tier == PlaceConditionTier.Worn
                ? "game.place.feed.classroom_nap_worn"
                : "game.place.feed.classroom_nap";
            TurnEngine.AddFeed(state, "Moon", feedKey);
            res.Summary = Loc.Get(feedKey);
        }

        static void ExecuteClassroomTidy(GameState state, PlaceConditionTier tier, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var ps = state.places;
            int conductGain = tier == PlaceConditionTier.Excellent ? 3 : 2;
            int hapGain = tier == PlaceConditionTier.Critical ? 1 : 2;
            p.conduct = Clamp(p.conduct + conductGain, 0, 100);
            int hapDelta = TurnEngine.AddHappiness(p, hapGain);
            p.fatigue = Clamp(p.fatigue - 2, 0, 100);
            ps.deskOrganizedTurn = turnKey;

            res.Chips.Add(Loc.Format("game.place.delta.conduct_up", conductGain));
            if (hapDelta > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));
            TurnEngine.AddFeed(state, "Check", "game.place.feed.classroom_tidy");
            res.Summary = Loc.Get("game.place.feed.classroom_tidy");
        }

        static void ExecuteLibraryStudy(GameState state, float mult, PlaceConditionTier tier, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            int primary = PickWeakestSubject(st, null);
            int secondary = PickWeakestSubject(st, primary);

            int gain1 = Math.Max(4, (int)Math.Round(7.5f * mult));
            int gain2 = Math.Max(1, (int)Math.Round(2.5f * mult));
            int b1 = st.understanding[primary];
            int b2 = st.understanding[secondary];
            st.understanding[primary] = Clamp(b1 + gain1, 0, 100);
            if (secondary != primary)
                st.understanding[secondary] = Clamp(b2 + gain2, 0, 100);

            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.fatigue = Clamp(p.fatigue + 2, 0, 100);

            int d1 = st.understanding[primary] - b1;
            int d2 = secondary != primary ? st.understanding[secondary] - b2 : 0;
            if (d1 > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(primary), d1));
            if (d2 > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(secondary), d2));
            if (d1 <= 0 && d2 <= 0)
            {
                int bonusHap = TurnEngine.AddHappiness(p, 2);
                if (bonusHap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", bonusHap));
            }

            if (tier == PlaceConditionTier.Excellent)
            {
                int hapDelta = TurnEngine.AddHappiness(p, 2);
                if (hapDelta > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));
                GrantLibraryFocusBuff(state, 2);
                res.Chips.Add(Loc.Format("game.place.delta.lib_focus", 2));
            }
            else if (tier == PlaceConditionTier.Critical)
            {
                int hapDelta = TurnEngine.AddHappiness(p, -1);
                if (hapDelta < 0) res.Chips.Add(Loc.Format("game.place.delta.hap_down", -hapDelta));
                res.NegativeNote = true;
            }

            string feedKey = tier == PlaceConditionTier.Excellent
                ? "game.place.feed.library_study_great"
                : "game.place.feed.library_study";
            TurnEngine.AddFeed(state, "PlaceLibrary", feedKey, "k:game.subject." + GameCatalog.Subjects[primary]);
            res.Summary = Loc.Format(feedKey, SubjectLabel(primary));
        }

        static void ExecuteLibraryLeisure(GameState state, float mult, PlaceConditionTier tier, PlaceActionResult res)
        {
            var p = state.player;
            int hapGain = Math.Max(3, (int)Math.Round(5.5f * mult));
            if (tier == PlaceConditionTier.Excellent) hapGain += 1;
            int fatDrop = Math.Max(2, (int)Math.Round(4f * mult));
            int oldFat = p.fatigue;

            int hapDelta = TurnEngine.AddHappiness(p, hapGain);
            p.fatigue = Clamp(p.fatigue - fatDrop, 0, 100);

            int skillIdx = (state.clock.Turn % 2 == 0) ? 3 : 0; // arts / speech
            AddSkill(p, skillIdx, 1);

            if (hapDelta > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));
            if (oldFat - p.fatigue > 0)
                res.Chips.Add(Loc.Format("game.place.delta.fatigue_down", oldFat - p.fatigue));
            res.Chips.Add(Loc.Format("game.place.delta.skill_up", SkillLabel(skillIdx), 1));

            TurnEngine.AddFeed(state, "PlaceLibrary", "game.place.feed.library_leisure");
            res.Summary = Loc.Get("game.place.feed.library_leisure");
        }

        static void ExecuteLabPractice(GameState state, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            var room = SafeMyRoom(state);
            string roomKind = room != null ? room.kind : "regular";
            bool isEp = roomKind == "ep";
            bool isStem = roomKind == "stem";

            int[] pool = isEp ? new[] { 4, 2 } : isStem ? new[] { 2, 1 } : new[] { 2, 1, 4 };
            int subj = PickWeakestInPool(st, pool);
            int gain = (isEp || isStem) ? 7 : 5;
            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + gain, 0, 100);
            int delta = st.understanding[subj] - before;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.fatigue = Clamp(p.fatigue + 3, 0, 100);

            int skillIdx = isEp ? 0 : 4;
            AddSkill(p, skillIdx, 1);
            p.recognition = Clamp(p.recognition + 1, 0, 100);

            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
            res.Chips.Add(Loc.Format("game.place.delta.skill_up", SkillLabel(skillIdx), 1));
            res.Chips.Add(Loc.Format("game.place.delta.recog_up", 1));

            string feedKey = (isEp || isStem) ? "game.place.feed.lab_practice_special" : "game.place.feed.lab_practice";
            TurnEngine.AddFeed(state, "PlaceLab", feedKey, "k:game.subject." + GameCatalog.Subjects[subj]);
            res.Summary = Loc.Format(feedKey, SubjectLabel(subj));
        }

        static void ExecuteLabProject(GameState state, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            var room = SafeMyRoom(state);
            string roomKind = room != null ? room.kind : "regular";
            bool isEp = roomKind == "ep";

            int s1 = isEp ? 4 : 2;
            int s2 = isEp ? 2 : 1;
            int b1 = st.understanding[s1];
            int b2 = st.understanding[s2];
            int bonus = (roomKind == "ep" || roomKind == "stem") ? 7 : 5;
            st.understanding[s1] = Clamp(b1 + bonus, 0, 100);
            st.understanding[s2] = Clamp(b2 + bonus - 1, 0, 100);
            int d1 = st.understanding[s1] - b1;
            int d2 = st.understanding[s2] - b2;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;

            int skillIdx = isEp ? 0 : 4;
            AddSkill(p, skillIdx, 2);
            p.recognition = Clamp(p.recognition + 3, 0, 100);
            AddTeacherRep(p, 2);
            p.fatigue = Clamp(p.fatigue + 4, 0, 100);

            if (d1 > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(s1), d1));
            if (d2 > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(s2), d2));
            res.Chips.Add(Loc.Format("game.place.delta.skill_up", SkillLabel(skillIdx), 2));
            res.Chips.Add(Loc.Format("game.place.delta.recog_up", 3));

            TurnEngine.AddFeed(state, "PlaceLab", "game.place.feed.lab_project");
            res.Summary = Loc.Get("game.place.feed.lab_project");
        }

        static void ExecuteTeachersHelp(GameState state, PlaceActionResult res)
        {
            var p = state.player;
            p.conduct = Clamp(p.conduct + 3, 0, 100);
            AddTeacherRep(p, 3);
            AddSkill(p, 1, 1); // leadership
            p.fatigue = Clamp(p.fatigue + 2, 0, 100);
            if (p.suspicion > 0) p.suspicion = Clamp(p.suspicion - 3, 0, 100);

            res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 3));
            res.Chips.Add(Loc.Format("game.place.delta.teacher_rep_up", 3));
            res.Chips.Add(Loc.Format("game.place.delta.skill_up", SkillLabel(1), 1));

            var hr = FindHomeroomTeacher(state, out int hrIdx);
            if (hr != null)
            {
                var rel = PeopleSystem.FindOrCreateTeacherRelation(state, hr);
                TouchTeacherTalkDay(state, rel);
                rel.known = true;
                rel.respect = Clamp(rel.respect + 3, 0, 100);
                rel.trust = Clamp(rel.trust + 2, 0, 100);
                SocialSystem.AddClose(rel, 1);
                res.Chips.Add(Loc.Format("game.place.delta.teacher_respect", GameText.TeacherName(hr), 3));
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.feed.teachers_help_hr", "t:" + hrIdx);
                res.Summary = Loc.Format("game.place.feed.teachers_help_hr", GameText.TeacherName(hr));
            }
            else
            {
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.feed.teachers_help");
                res.Summary = Loc.Get("game.place.feed.teachers_help");
            }
        }

        static void ExecuteTeachersConsult(GameState state, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            int subj = PickWeakestSubject(st, null);
            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + 5, 0, 100);
            int delta = st.understanding[subj] - before;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.conduct = Clamp(p.conduct + 1, 0, 100);
            AddTeacherRep(p, 2);
            p.fatigue = Clamp(p.fatigue + 1, 0, 100);

            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
            res.Chips.Add(Loc.Format("game.place.delta.teacher_rep_up", 2));

            var hr = FindHomeroomTeacher(state, out int hrIdx);
            if (hr != null)
            {
                var rel = PeopleSystem.FindOrCreateTeacherRelation(state, hr);
                TouchTeacherTalkDay(state, rel);
                rel.known = true;
                rel.respect = Clamp(rel.respect + 2, 0, 100);
                rel.trust = Clamp(rel.trust + 1, 0, 100);
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.feed.teachers_consult_hr", "t:" + hrIdx, "k:game.subject." + GameCatalog.Subjects[subj]);
                res.Summary = Loc.Format("game.place.feed.teachers_consult_hr", GameText.TeacherName(hr), SubjectLabel(subj));
            }
            else
            {
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.feed.teachers_consult", "k:game.subject." + GameCatalog.Subjects[subj]);
                res.Summary = Loc.Format("game.place.feed.teachers_consult", SubjectLabel(subj));
            }
        }

        // ================= กิจกรรมร่วมกับ NPC & เชื่อมระบบ Phase 1.2 =================

        static void ExecuteClassroomTutor(GameState state, Student partner, float mult, PlaceConditionTier tier, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            int subj = PickPartnerTutorSubject(st, partner);
            int peerBonus = partner.study >= 74 ? 2 : (partner.study >= 60 ? 1 : 0);
            int gain = Math.Max(3, (int)Math.Round((5.5f + peerBonus) * mult));

            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + gain, 0, 100);
            int delta = st.understanding[subj] - before;
            if (st.aptTutorCount != null && subj < st.aptTutorCount.Length) st.aptTutorCount[subj]++;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.fatigue = Clamp(p.fatigue + 2, 0, 100);

            MarkSocialInteraction(state, partner, turnKey);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, partner);
            rel.known = true;
            rel.lastTalkTurn = state.clock.Turn;
            SocialSystem.AddClose(rel, 4);
            rel.trust = Clamp(rel.trust + 2, 0, 100);
            TouchSharedRomance(state, partner, playerChoseHeart: false);

            int hapDelta = TurnEngine.AddHappiness(p, tier == PlaceConditionTier.Critical ? 1 : 2);
            string nick = GameText.Nick(partner);
            string subjName = SubjectLabel(subj);

            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", subjName, delta));
            res.Chips.Add(Loc.Format("game.place.delta.close_up", nick, 4));
            if (hapDelta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));

            TurnEngine.AddFeed(state, "PlaceClassroom", "game.place.feed.classroom_tutor", "s:" + partner.id, "k:game.subject." + GameCatalog.Subjects[subj]);
            res.Summary = Loc.Format("game.place.feed.classroom_tutor", nick, subjName);
        }

        static void ExecuteClassroomNoteSweet(GameState state, Student partner, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            MarkSocialInteraction(state, partner, turnKey);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, partner);
            rel.known = true;
            rel.lastTalkTurn = state.clock.Turn;
            SocialSystem.AddClose(rel, 4);
            rel.trust = Clamp(rel.trust + 2, 0, 100);

            bool heartSpark = TouchSharedRomance(state, partner, playerChoseHeart: true);
            int hapDelta = TurnEngine.AddHappiness(p, 3);
            string nick = GameText.Nick(partner);

            res.Chips.Add(Loc.Format("game.place.delta.close_up", nick, 4));
            res.Chips.Add(Loc.Format("game.place.delta.trust_up", nick, 2));
            if (hapDelta > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));
            if (heartSpark) res.Chips.Add(Loc.Get("game.place.delta.heart_spark"));

            string feedKey = heartSpark ? "game.place.feed.classroom_note_sweet_spark" : "game.place.feed.classroom_note_sweet";
            TurnEngine.AddFeed(state, "Heart", feedKey, "s:" + partner.id);
            res.Summary = Loc.Format(feedKey, nick);
        }

        static void ExecuteClassroomNoteTease(GameState state, Student partner, PlaceActionResult res)
        {
            var p = state.player;
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, partner);
            rel.known = true;
            rel.lastTalkTurn = state.clock.Turn;
            SocialSystem.AddClose(rel, -4);
            rel.respect = Clamp(rel.respect - 3, 0, 100);
            rel.trust = Clamp(rel.trust - 2, 0, 100);

            AddSkill(p, 4, 1); // cunning
            p.suspicion = Clamp(p.suspicion + 3, 0, 100);
            p.lastHostileActTurn = state.clock.Turn;
            res.NegativeNote = true;

            string nick = GameText.Nick(partner);
            res.Chips.Add(Loc.Format("game.place.delta.skill_up", SkillLabel(4), 1));
            res.Chips.Add(Loc.Format("game.place.delta.close_down", nick, 4));
            res.Chips.Add(Loc.Format("game.place.delta.suspicion_up", 3));

            TurnEngine.AddFeed(state, "Chat", "game.place.feed.classroom_note_tease", "s:" + partner.id);
            res.Summary = Loc.Format("game.place.feed.classroom_note_tease", nick);
        }

        static void ExecuteLibraryPeerTutor(GameState state, Student partner, float mult, PlaceConditionTier tier, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            int subj = PickPartnerTutorSubject(st, partner);
            int peerBonus = partner.study >= 76 ? 3 : (partner.study >= 65 ? 2 : 1);
            int gain = Math.Max(4, (int)Math.Round((7.0f + peerBonus) * mult));

            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + gain, 0, 100);
            int delta = st.understanding[subj] - before;
            if (st.aptTutorCount != null && subj < st.aptTutorCount.Length) st.aptTutorCount[subj]++;

            bool unlockedBuff = false;
            if (partner.study >= 68 && st.tutorBuffWeek != null && subj < st.tutorBuffWeek.Length &&
                st.tutorBuffWeek[subj] != state.clock.week)
            {
                st.tutorBuffWeek[subj] = state.clock.week;
                unlockedBuff = true;
            }

            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.fatigue = Clamp(p.fatigue + 2, 0, 100);

            MarkSocialInteraction(state, partner, turnKey);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, partner);
            rel.known = true;
            rel.lastTalkTurn = state.clock.Turn;
            SocialSystem.AddClose(rel, 5);
            rel.trust = Clamp(rel.trust + 3, 0, 100);
            rel.respect = Clamp(rel.respect + 2, 0, 100);
            TouchSharedRomance(state, partner, playerChoseHeart: false);

            int hapDelta = TurnEngine.AddHappiness(p, tier == PlaceConditionTier.Excellent ? 3 : 2);
            string nick = GameText.Nick(partner);
            string subjName = SubjectLabel(subj);

            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", subjName, delta));
            if (unlockedBuff)
                res.Chips.Add(Loc.Format("game.place.delta.tutor_buff", subjName));
            res.Chips.Add(Loc.Format("game.place.delta.close_up", nick, 5));
            if (hapDelta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.hap_up", hapDelta));

            TurnEngine.AddFeed(state, "PlaceLibrary", "game.place.feed.library_peer_tutor", "s:" + partner.id, "k:game.subject." + GameCatalog.Subjects[subj]);
            res.Summary = Loc.Format("game.place.feed.library_peer_tutor", nick, subjName);
        }

        static void ExecuteLabPairTrain(GameState state, PlaceOccupant target, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            var ps = state.places;
            var room = SafeMyRoom(state);
            string roomKind = room != null ? room.kind : "regular";
            bool isEp = roomKind == "ep";
            bool isStem = roomKind == "stem";

            int subj;
            if (target.IsTeacher && target.SubjectIndex >= 0 && target.SubjectIndex < st.understanding.Length)
            {
                subj = target.SubjectIndex;
            }
            else
            {
                int[] pool = isEp ? new[] { 4, 2 } : isStem ? new[] { 2, 1 } : new[] { 2, 1, 4 };
                subj = PickWeakestInPool(st, pool);
            }

            int gain = 6
                + ((isEp || isStem) ? 2 : 0)
                + (target.IsTeacher || (target.Student != null && target.Student.study >= 75) ? 2 : 0);
            int before = st.understanding[subj];
            st.understanding[subj] = Clamp(before + gain, 0, 100);
            int delta = st.understanding[subj] - before;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.fatigue = Clamp(p.fatigue + 3, 0, 100);

            int skillIdx = (subj == 4 || isEp) ? 0 : 4;
            AddSkill(p, skillIdx, 1);
            p.recognition = Clamp(p.recognition + 2, 0, 100);

            bool earnedPortfolio = AddLabPrepPoint(state);

            string subjName = SubjectLabel(subj);
            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", subjName, delta));
            res.Chips.Add(Loc.Format("game.place.delta.skill_up", SkillLabel(skillIdx), 1));
            res.Chips.Add(Loc.Format("game.place.delta.recog_up", 2));
            if (earnedPortfolio)
                res.Chips.Add(Loc.Get("game.place.delta.portfolio_up"));

            if (target.IsTeacher)
            {
                var t = target.Teacher;
                var rel = PeopleSystem.FindOrCreateTeacherRelation(state, t);
                TouchTeacherTalkDay(state, rel);
                rel.known = true;
                rel.respect = Clamp(rel.respect + 3, 0, 100);
                rel.trust = Clamp(rel.trust + 2, 0, 100);
                SocialSystem.AddClose(rel, 2);
                AddTeacherRep(p, 2);

                int tIdx = IndexOfTeacher(state, t.id);
                string tName = GameText.TeacherName(t);
                res.Chips.Add(Loc.Format("game.place.delta.teacher_respect", tName, 3));
                TurnEngine.AddFeed(state, "PlaceLab", "game.place.feed.lab_pair_teacher", "t:" + tIdx, "k:game.subject." + GameCatalog.Subjects[subj]);
                res.Summary = Loc.Format("game.place.feed.lab_pair_teacher", tName, subjName);
            }
            else
            {
                var partner = target.Student;
                MarkSocialInteraction(state, partner, turnKey);
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, partner);
                rel.known = true;
                rel.lastTalkTurn = state.clock.Turn;
                SocialSystem.AddClose(rel, 4);
                rel.respect = Clamp(rel.respect + 3, 0, 100);
                rel.trust = Clamp(rel.trust + 2, 0, 100);
                TouchSharedRomance(state, partner, playerChoseHeart: false);

                string nick = GameText.Nick(partner);
                res.Chips.Add(Loc.Format("game.place.delta.close_up", nick, 4));
                TurnEngine.AddFeed(state, "PlaceLab", "game.place.feed.lab_pair_student", "s:" + partner.id, "k:game.subject." + GameCatalog.Subjects[subj]);
                res.Summary = Loc.Format("game.place.feed.lab_pair_student", nick, subjName);
            }
        }

        static bool ExecuteTeachersClinic(GameState state, PlaceOccupant target, PlaceActionResult res)
        {
            int subjIdx = ResolveTeacherSubject(state, target.Teacher, target.SubjectIndex);
            var tr = StudyPlan.TryTeacherClinic(state, subjIdx);
            if (!tr.Ok)
            {
                res.ErrorKey = !string.IsNullOrEmpty(tr.Key) ? tr.Key : "game.place.err.clinic_locked";
                res.Summary = Loc.Get(res.ErrorKey);
                return false;
            }
            string tName = GameText.TeacherName(target.Teacher);
            string subjName = SubjectLabel(subjIdx);
            res.Chips.Add(Loc.Format("game.place.delta.subj_up", subjName, tr.Arg1));
            res.Chips.Add(Loc.Format("game.place.delta.tutor_buff", subjName));
            res.Chips.Add(Loc.Format("game.place.delta.teacher_respect", tName, 3));
            res.Summary = Loc.Format("game.place.feed.teachers_clinic", tName, subjName);
            return true;
        }

        static bool ExecuteTeachersExamHint(GameState state, PlaceOccupant target, PlaceActionResult res)
        {
            int subjIdx = ResolveTeacherSubject(state, target.Teacher, target.SubjectIndex);
            var tr = StudyPlan.TryAskTeacherExamHint(state, subjIdx);
            if (!tr.Ok)
            {
                res.ErrorKey = !string.IsNullOrEmpty(tr.Key) ? tr.Key : "game.place.err.hint_need_bond";
                res.Summary = Loc.Get(res.ErrorKey);
                return false;
            }
            string tName = GameText.TeacherName(target.Teacher);
            string subjName = SubjectLabel(subjIdx);
            res.Chips.Add(Loc.Format("game.place.delta.exam_hint", subjName));
            res.Summary = Loc.Format("game.place.feed.teachers_exam_hint", tName, subjName);
            return true;
        }

        static void ExecuteTeachersFollowup(GameState state, PlaceOccupant target, int turnKey, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            var teacher = target.Teacher;
            int taughtSubj = ResolveTeacherSubject(state, teacher, target.SubjectIndex);
            int subjIdx = taughtSubj >= 0 ? taughtSubj : PickWeakestSubject(st, null);

            var rel = PeopleSystem.FindOrCreateTeacherRelation(state, teacher);
            TouchTeacherTalkDay(state, rel);
            rel.known = true;

            string tName = GameText.TeacherName(teacher);
            string subjName = SubjectLabel(subjIdx);
            int tIdx = IndexOfTeacher(state, teacher.id);

            if (taughtSubj >= 0)
            {
                // 1) หากมีโครงงานวิชานี้ที่ยังไม่ได้ขอผ่อนผันและครูสนิทระดับ 3+ ให้ใช้สิทธิ์ผ่อนผันวันส่งอัตโนมัติ
                var graceTask = st.tasks?.FirstOrDefault(tk =>
                    tk != null && tk.subject == taughtSubj && tk.kind == "project" && !tk.waitingGrade && !tk.graceExtended);
                if (graceTask != null && StudyPlan.TeacherBondLevel(rel) >= 3)
                {
                    var gr = StudyPlan.TryAskTeacherGrace(state, graceTask.id);
                    if (gr.Ok)
                        res.Chips.Add(Loc.Format("game.place.delta.grace_ok", subjName));
                }

                // 2) ลดความสงสัยของครูในวิชานี้ (ถ้ามี)
                if (st.teacherDoubt != null && taughtSubj < st.teacherDoubt.Length && st.teacherDoubt[taughtSubj] > 0)
                {
                    st.teacherDoubt[taughtSubj] = Math.Max(0, st.teacherDoubt[taughtSubj] - 1);
                    res.Chips.Add(Loc.Format("game.place.delta.doubt_clear", subjName));
                }
            }

            int before = st.understanding[subjIdx];
            st.understanding[subjIdx] = Clamp(before + 4, 0, 100);
            int delta = st.understanding[subjIdx] - before;
            StudyPlan.SyncStudy(state);
            p.studyActTurn = turnKey;
            p.conduct = Clamp(p.conduct + 2, 0, 100);
            AddTeacherRep(p, 2);
            rel.respect = Clamp(rel.respect + 3, 0, 100);
            rel.trust = Clamp(rel.trust + 2, 0, 100);
            SocialSystem.AddClose(rel, 2);

            if (delta > 0)
                res.Chips.Add(Loc.Format("game.place.delta.subj_up", subjName, delta));
            res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 2));
            res.Chips.Add(Loc.Format("game.place.delta.teacher_respect", tName, 3));

            TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.feed.teachers_followup", "t:" + tIdx, "k:game.subject." + GameCatalog.Subjects[subjIdx]);
            res.Summary = Loc.Format("game.place.feed.teachers_followup", tName, subjName);
        }

        // ================= Helpers =================

        /// <summary>คืนดัชนีวิชา (0..7) เฉพาะเมื่อครูคนนี้เป็นครูประจำวิชานั้นของห้องผู้เล่นจริง ๆ (ตรงกับ StudyPlan.TeacherOf)</summary>
        public static int ResolveTeacherSubject(GameState state, Teacher t, int hintIndex = -1)
        {
            if (t == null) return -1;
            if (hintIndex >= 0 && hintIndex < GameCatalog.Subjects.Length)
            {
                var ht = StudyPlan.TeacherOf(state, GameCatalog.Subjects[hintIndex]);
                if (ht != null && ht.id == t.id) return hintIndex;
            }
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                var st = StudyPlan.TeacherOf(state, GameCatalog.Subjects[i]);
                if (st != null && st.id == t.id) return i;
            }
            return -1;
        }

        static int CurrentTermOf(GameState state)
        {
            int week = state?.clock != null ? Math.Max(1, state.clock.week) : 1;
            return (week - 1) / GameCatalog.TermWeeks + 1;
        }

        static int PickPartnerTutorSubject(StudyState st, Student partner)
        {
            if (st?.understanding == null || st.understanding.Length == 0) return 0;
            // เลือกวิชาที่ผู้เล่นยังอ่อนและเพื่อนคนนี้มีจุดแข็ง (aptitudes > 0) ก่อน ถ้าไม่มีให้เอาวิชาที่ผู้เล่นอ่อนสุด
            int best = -1;
            int minVal = int.MaxValue;
            int limit = Math.Min(st.understanding.Length, GameCatalog.Subjects.Length);
            if (partner?.aptitudes != null)
            {
                for (int i = 0; i < limit; i++)
                {
                    if (i < partner.aptitudes.Length && partner.aptitudes[i] > 0 && st.understanding[i] < 95 && st.understanding[i] < minVal)
                    {
                        minVal = st.understanding[i];
                        best = i;
                    }
                }
            }
            return best >= 0 ? best : PickWeakestSubject(st, null);
        }

        public static void MarkSocialInteraction(GameState state, Student partner, int turnKey)
        {
            var p = state?.player;
            if (p == null || partner == null) return;
            if (p.socialActTurn != turnKey)
            {
                p.socialActTurn = turnKey;
                p.socialGroupMask = 0;
            }
            int g = Clamp(partner.group, 0, CreationCatalog.Groups.Length - 1);
            p.socialGroupMask |= (1 << g);
        }

        static bool TouchSharedRomance(GameState state, Student partner, bool playerChoseHeart)
        {
            if (state == null || partner == null || !RomanceSystem.Enabled(state)) return false;
            int turn = state.clock != null ? state.clock.Turn : 0;
            var link = RomanceSystem.Link(state, partner.id);

            if (link != null && link.stage == "dating")
            {
                link.lastContactTurn = turn;
                link.affection = Clamp(link.affection + (playerChoseHeart ? 4 : 2), 0, 100);
                return true;
            }

            bool playerOpen = RomanceSystem.PlayerOpenTo(state, partner);
            bool npcOpen = RomanceSystem.NpcAttractedToPlayer(state, partner);
            if (!playerChoseHeart && !npcOpen) return false;
            if (playerChoseHeart && !playerOpen && !npcOpen) return false;

            if (link == null)
            {
                link = new RomanceLink { studentId = partner.id };
                RomanceSystem.Ensure(state).links.Add(link);
            }
            link.lastContactTurn = turn;
            if (playerChoseHeart && playerOpen)
                link.playerFeel = Clamp(link.playerFeel + 4, 0, 100);
            if (npcOpen)
                link.npcFeel = Clamp(link.npcFeel + (playerChoseHeart ? 3 : 2), 0, 100);
            return playerChoseHeart && (playerOpen || npcOpen);
        }

        static void TouchTeacherTalkDay(GameState state, Relation rel)
        {
            if (state?.clock == null || rel == null) return;
            int turn = state.clock.Turn;
            rel.lastTalkTurn = turn;
            if (rel.lastTalkDayTurn != turn)
            {
                rel.lastTalkDayTurn = turn;
                rel.talkDays++;
            }
        }

        static int IndexOfTeacher(GameState state, int teacherId)
        {
            var teachers = state?.world?.teachers;
            if (teachers == null) return 0;
            if (teacherId >= 0 && teacherId < teachers.Count && teachers[teacherId] != null && teachers[teacherId].id == teacherId)
                return teacherId;
            for (int i = 0; i < teachers.Count; i++)
                if (teachers[i] != null && teachers[i].id == teacherId) return i;
            return 0;
        }

        static int PickWeakestSubject(StudyState st, int? exclude)
        {
            if (st?.understanding == null || st.understanding.Length == 0) return 0;
            int best = 0;
            int minVal = int.MaxValue;
            int limit = Math.Min(st.understanding.Length, GameCatalog.Subjects.Length);
            for (int i = 0; i < limit; i++)
            {
                if (exclude.HasValue && i == exclude.Value) continue;
                int v = st.understanding[i];
                if (v < minVal)
                {
                    minVal = v;
                    best = i;
                }
            }
            return best;
        }

        static int PickWeakestInPool(StudyState st, int[] pool)
        {
            if (st?.understanding == null || st.understanding.Length == 0 || pool == null || pool.Length == 0) return 0;
            int best = pool[0];
            int minVal = int.MaxValue;
            foreach (int idx in pool)
            {
                if (idx < 0 || idx >= st.understanding.Length) continue;
                if (st.understanding[idx] < minVal)
                {
                    minVal = st.understanding[idx];
                    best = idx;
                }
            }
            return best;
        }

        public static Teacher FindHomeroomTeacher(GameState state, out int listIndex)
        {
            listIndex = -1;
            var room = SafeMyRoom(state);
            var teachers = state?.world?.teachers;
            if (room == null || teachers == null || room.homeroomTeacher < 0) return null;
            if (room.homeroomTeacher < teachers.Count && teachers[room.homeroomTeacher] != null && teachers[room.homeroomTeacher].id == room.homeroomTeacher)
            {
                listIndex = room.homeroomTeacher;
                return teachers[room.homeroomTeacher];
            }
            for (int i = 0; i < teachers.Count; i++)
            {
                if (teachers[i] != null && teachers[i].id == room.homeroomTeacher)
                {
                    listIndex = i;
                    return teachers[i];
                }
            }
            return null;
        }

        static void AddSkill(PlayerState p, int idx, int delta)
        {
            if (p.skills == null || idx < 0 || idx >= p.skills.Length) return;
            p.skills[idx] = Clamp(p.skills[idx] + delta, 0, 100);
        }

        static void AddTeacherRep(PlayerState p, int delta)
        {
            if (p.reputation == null || GameCatalog.TeacherGroup >= p.reputation.Length) return;
            p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + delta, 0, 100);
        }

        static string SubjectLabel(int idx)
        {
            if (idx < 0 || idx >= GameCatalog.Subjects.Length) return "";
            return Loc.Get("game.subject." + GameCatalog.Subjects[idx]);
        }

        static string SkillLabel(int idx)
        {
            if (idx < 0 || idx >= GameCatalog.Skills.Length) return "";
            return Loc.Get("game.skill." + GameCatalog.Skills[idx]);
        }

        static void IncrementCounter(List<PlaceActionCounter> list, string id)
        {
            foreach (var c in list)
            {
                if (c != null && c.id == id)
                {
                    c.count++;
                    return;
                }
            }
            list.Add(new PlaceActionCounter { id = id, count = 1 });
        }

        static void RecordVisit(PlaceState ps, string placeId, int turn)
        {
            foreach (var v in ps.visits)
            {
                if (v != null && v.placeId == placeId)
                {
                    v.visits++;
                    v.lastTurn = turn;
                    return;
                }
            }
            ps.visits.Add(new PlaceVisitRecord { placeId = placeId, visits = 1, lastTurn = turn });
        }

        static void ClampPlayer(PlayerState p)
        {
            p.study = Clamp(p.study, 0, 100);
            p.happiness = Clamp(p.happiness, 0, 100);
            p.health = Clamp(p.health, 0, 100);
            p.recognition = Clamp(p.recognition, 0, 100);
            p.conduct = Clamp(p.conduct, 0, 100);
            p.fatigue = Clamp(p.fatigue, 0, 100);
            p.energy = Clamp(p.energy, 0, Math.Max(0, p.energyMax));
        }

        static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
    }
}
