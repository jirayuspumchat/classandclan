using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    public sealed class PlaceEventChoiceSpec
    {
        public readonly int Index;
        public readonly string LabelKey;
        public readonly string HintKey;
        public readonly int MainEnergyCost;

        public PlaceEventChoiceSpec(int index, string labelKey, string hintKey, int mainEnergyCost = 0)
        {
            Index = index;
            LabelKey = labelKey;
            HintKey = hintKey;
            MainEnergyCost = mainEnergyCost;
        }
    }

    public sealed class PlaceEventSpec
    {
        public readonly string Id;
        public readonly string PlaceId;
        public readonly LineIconKind Icon;
        public readonly PlaceEventChoiceSpec[] Choices;

        public PlaceEventSpec(string id, string placeId, LineIconKind icon, params PlaceEventChoiceSpec[] choices)
        {
            Id = id;
            PlaceId = placeId;
            Icon = icon;
            Choices = choices ?? Array.Empty<PlaceEventChoiceSpec>();
        }
    }

    /// <summary>
    /// ระบบอีเวนต์เฉพาะจุดของโซน 1 (11 เหตุการณ์ประจำ 4 สถานที่ พร้อมตัวเลือกและผลลัพธ์เชื่อมบัฟวิชาการ/สังคม/ความรัก)
    /// ใช้คูลดาวน์และประวัติเหตุการณ์ล่าสุด (Shuffle History) เพื่อไม่ให้เด้งถี่หรือซ้ำติดกัน
    /// </summary>
    public static class PlaceEventSystem
    {
        public const string EvClassAcBroken = "ev_class_ac_broken";
        public const string EvClassInspection = "ev_class_inspection";
        public const string EvLibSameBook = "ev_lib_same_book";
        public const string EvLibRareBook = "ev_lib_rare_book";
        public const string EvLabGlitch = "ev_lab_glitch";
        public const string EvLabShowcase = "ev_lab_showcase";
        public const string EvTeacherOverhear = "ev_teacher_overhear";
        public const string EvTeacherSuspicion = "ev_teacher_suspicion";

        const int CooldownTurns = 2;
        const int RecentHistorySize = 4;

        static PlaceEventSpec FaultEvent(string id, LineIconKind icon)
        {
            string key = "game.place.ev." + id;
            return new PlaceEventSpec(id, PlaceCatalog.PlaceClassroom, icon,
                new PlaceEventChoiceSpec(0, key + ".c0", "game.room.helpHint", 1),
                new PlaceEventChoiceSpec(1, "game.room.continue", "game.room.continueHint"));
        }

        public static readonly PlaceEventSpec[] Events =
        {
            FaultEvent("ev_chalk_markers", LineIconKind.Pencil),
            FaultEvent("ev_brooms", LineIconKind.Sprout),
            FaultEvent("ev_student_chairs", LineIconKind.Seat),
            new PlaceEventSpec(
                EvClassAcBroken, PlaceCatalog.PlaceClassroom, LineIconKind.Info,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_class_ac_broken.c0", "game.place.ev.ev_class_ac_broken.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_class_ac_broken.c1", "game.place.ev.ev_class_ac_broken.h1"),
                new PlaceEventChoiceSpec(2, "game.place.ev.ev_class_ac_broken.c2", "game.place.ev.ev_class_ac_broken.h2")
            ),
            new PlaceEventSpec(
                EvClassInspection, PlaceCatalog.PlaceClassroom, LineIconKind.Check,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_class_inspection.c0", "game.place.ev.ev_class_inspection.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_class_inspection.c1", "game.place.ev.ev_class_inspection.h1")
            ),
            new PlaceEventSpec(
                EvLibSameBook, PlaceCatalog.PlaceLibrary, LineIconKind.Heart,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_lib_same_book.c0", "game.place.ev.ev_lib_same_book.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_lib_same_book.c1", "game.place.ev.ev_lib_same_book.h1")
            ),
            new PlaceEventSpec(
                EvLibRareBook, PlaceCatalog.PlaceLibrary, LineIconKind.Book,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_lib_rare_book.c0", "game.place.ev.ev_lib_rare_book.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_lib_rare_book.c1", "game.place.ev.ev_lib_rare_book.h1")
            ),
            new PlaceEventSpec(
                EvLabGlitch, PlaceCatalog.PlaceLab, LineIconKind.Flask,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_lab_glitch.c0", "game.place.ev.ev_lab_glitch.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_lab_glitch.c1", "game.place.ev.ev_lab_glitch.h1")
            ),
            new PlaceEventSpec(
                EvLabShowcase, PlaceCatalog.PlaceLab, LineIconKind.Trophy,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_lab_showcase.c0", "game.place.ev.ev_lab_showcase.h0", 3),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_lab_showcase.c1", "game.place.ev.ev_lab_showcase.h1")
            ),
            new PlaceEventSpec(
                EvTeacherOverhear, PlaceCatalog.PlaceTeachersRoom, LineIconKind.Info,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_teacher_overhear.c0", "game.place.ev.ev_teacher_overhear.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_teacher_overhear.c1", "game.place.ev.ev_teacher_overhear.h1")
            ),
            new PlaceEventSpec(
                EvTeacherSuspicion, PlaceCatalog.PlaceTeachersRoom, LineIconKind.Briefcase,
                new PlaceEventChoiceSpec(0, "game.place.ev.ev_teacher_suspicion.c0", "game.place.ev.ev_teacher_suspicion.h0"),
                new PlaceEventChoiceSpec(1, "game.place.ev.ev_teacher_suspicion.c1", "game.place.ev.ev_teacher_suspicion.h1")
            ),
        };

        static readonly Dictionary<string, PlaceEventSpec> SpecMap = BuildMap();

        static Dictionary<string, PlaceEventSpec> BuildMap()
        {
            var m = new Dictionary<string, PlaceEventSpec>(StringComparer.Ordinal);
            foreach (var e in Events) m[e.Id] = e;
            return m;
        }

        // ---------- เรื่องของห้องโซน 2 กับ 3 (ตาราง RoomSceneCatalog ชนิด event) ----------

        static Dictionary<string, PlaceEventSpec> s_scenes;
        static Dictionary<string, PlaceEventSpec> Scenes => s_scenes ??= RoomSceneCatalog.Of(RoomSceneCatalog.Event).ToDictionary(d => d.Id,
            d => new PlaceEventSpec(d.Id, d.Place, PlaceCatalog.FindPlace(d.Place)?.Icon ?? LineIconKind.Info,
                d.Choices.Select(c => new PlaceEventChoiceSpec(c.Index, d.Key + "c" + c.Index, "", c.Energy)).ToArray()), StringComparer.Ordinal);

        /// <summary>เรื่องนี้มาจากตารางของห้องโซน 2 กับ 3 (มีคนในเรื่องและคิดผลจากตาราง)</summary>
        public static bool IsScene(string eventId) => !string.IsNullOrEmpty(eventId) && Scenes.ContainsKey(eventId);

        public static string TitleKey(string eventId)
            => IsScene(eventId) ? "game.scene." + eventId + ".title" : "game.place.ev." + eventId + ".title";

        /// <summary>คนในห้องที่เข้าเรื่องได้ คนที่รู้จักมาก่อน</summary>
        static List<Student> ScenePool(GameState state, string placeId)
            => PlaceNpcPresence.Everyone(state, placeId).OrderByDescending(z => PlaceNpcPresence.RankHere(state, z)).ThenBy(z => z.id).ToList();

        public static PlaceEventSpec Find(string eventId) =>
            string.IsNullOrEmpty(eventId) ? null : SpecMap.TryGetValue(eventId, out var spec) || Scenes.TryGetValue(eventId, out spec) ? spec : null;

        public static bool HasPendingAt(GameState state, string placeId)
        {
            var ev = state?.places?.pendingEvent;
            return ev != null && ev.Active && ev.placeId == placeId;
        }

        public static Student EventStudent(GameState state, PendingPlaceEvent ev)
        {
            if (ev == null || ev.studentId < 0 || state?.world?.students == null) return null;
            var list = state.world.students;
            if (ev.studentId < list.Count && list[ev.studentId] != null && list[ev.studentId].id == ev.studentId)
                return list[ev.studentId];
            foreach (var s in list)
                if (s != null && s.id == ev.studentId) return s;
            return null;
        }

        public static Teacher EventTeacher(GameState state, PendingPlaceEvent ev)
        {
            if (ev == null || ev.teacherId < 0 || state?.world?.teachers == null) return null;
            var list = state.world.teachers;
            if (ev.teacherId < list.Count && list[ev.teacherId] != null && list[ev.teacherId].id == ev.teacherId)
                return list[ev.teacherId];
            foreach (var t in list)
                if (t != null && t.id == ev.teacherId) return t;
            return null;
        }

        public static string EventBodyText(GameState state, PendingPlaceEvent ev)
        {
            if (ev == null || !ev.Active) return "";
            if (IsScene(ev.eventId))
                return RoomSceneSystem.Line(RoomSceneCatalog.Find(ev.eventId), "body", RoomSceneSystem.EventCast(state, ev));
            string key = "game.place.ev." + ev.eventId + ".body";
            if (ev.eventId == EvLibSameBook)
            {
                var st = EventStudent(state, ev);
                string who = st != null ? GameText.Nick(st) : Loc.Get("game.place.ev.someone");
                return Loc.Format(key, who);
            }
            return Loc.Get(key);
        }

        /// <summary>สุ่มทริกเกอร์อีเวนต์เฉพาะจุดหลังทำกิจกรรมในสถานที่ (Deterministic และเคารพคูลดาวน์)</summary>
        public static bool TryTriggerAfterAction(GameState state, PlaceDef place, string actionId)
        {
            if (state?.player == null || state.clock == null || place == null) return false;
            var ps = PlaceSystem.Ensure(state);
            if (ps.pendingEvent != null && ps.pendingEvent.Active) return false;

            int turn = state.clock.Turn;
            if (turn < ps.eventCooldownUntil) return false;

            bool acUrgent = place.Id == PlaceCatalog.PlaceClassroom && RoomItemSystem.Item(state, "ac_unit", PlaceCatalog.PlaceClassroom)?.condition < 40
                && !ps.classroomIssueLogged && !ps.recentEvents.Contains(EvClassAcBroken);
            int chance = acUrgent ? 75 : 40;
            int roll = Roll(state.seed, turn, place.Id, ps.turnCounts.Count + actionId.Length) % 100;
            if (roll >= chance) return false;

            var occupants = PlaceNpcPresence.GetOccupants(state, place.Id);
            var pool = new List<PlaceEventSpec>();
            foreach (var spec in Events)
            {
                if (spec.PlaceId != place.Id) continue;
                if (ps.recentEvents.Contains(spec.Id)) continue;
                if (spec.Id == EvClassAcBroken && !acUrgent) continue;
                if (spec.Id == "ev_chalk_markers" || spec.Id == "ev_brooms" || spec.Id == "ev_student_chairs")
                {
                    var item = RoomItemSystem.Item(state, spec.Id.Substring(3), PlaceCatalog.PlaceClassroom);
                    if (item == null || item.condition >= RoomItemCatalog.Get(item.id).FaultBelow || item.repairReadyTurn >= 0) continue;
                }
                if (spec.Id == EvLibSameBook && FirstStudent(occupants) == null) continue;
                pool.Add(spec);
            }
            if (Scenes.Values.Any(x => x.PlaceId == place.Id))
            {
                var people = ScenePool(state, place.Id);
                pool.AddRange(Scenes.Values.Where(x => x.PlaceId == place.Id && !ps.recentEvents.Contains(x.Id)
                    && RoomSceneSystem.Cast(state, RoomSceneCatalog.Find(x.Id), people) != null));
            }
            if (pool.Count == 0) return false;

            PlaceEventSpec chosen = acUrgent ? Find(EvClassAcBroken) : pool[Roll(state.seed, turn, actionId, 997) % pool.Count];
            if (chosen == null) chosen = pool[0];

            SetPending(state, chosen, occupants);
            return true;
        }

        /// <summary>บังคับเปิดอีเวนต์เฉพาะจุด (ใช้สำหรับทดสอบใน PlaceSystemChecks)</summary>
        public static bool ForceTrigger(GameState state, string eventId)
        {
            var spec = Find(eventId);
            if (state == null || spec == null) return false;
            PlaceSystem.Ensure(state);
            var occupants = PlaceNpcPresence.GetOccupants(state, spec.PlaceId);
            SetPending(state, spec, occupants);
            return true;
        }

        static void SetPending(GameState state, PlaceEventSpec spec, List<PlaceOccupant> occupants)
        {
            var ps = PlaceSystem.Ensure(state);
            if (IsScene(spec.Id))
            {
                var people = ScenePool(state, spec.PlaceId);
                var cast = RoomSceneSystem.Cast(state, RoomSceneCatalog.Find(spec.Id), people)
                    ?? new RoomSceneCast { A = people.FirstOrDefault(), B = people.Skip(1).FirstOrDefault() };
                ps.pendingEvent = new PendingPlaceEvent
                {
                    eventId = spec.Id, placeId = spec.PlaceId, studentId = cast.A?.id ?? -1, otherId = cast.B?.id ?? -1,
                    teacherId = cast.Teacher?.id ?? -1, detail = cast.Detail, turn = state.clock?.Turn ?? 0,
                };
                return;
            }
            var st = FirstStudent(occupants);
            var tc = FirstTeacher(occupants);
            ps.pendingEvent = new PendingPlaceEvent
            {
                eventId = spec.Id,
                placeId = spec.PlaceId,
                studentId = st != null ? st.id : -1,
                teacherId = tc != null ? tc.id : -1,
                turn = state.clock != null ? state.clock.Turn : 0,
            };
        }

        public static bool CanChoose(GameState state, int choiceIndex, out string reasonKey)
        {
            reasonKey = "";
            var ps = PlaceSystem.Ensure(state);
            var ev = ps?.pendingEvent;
            if (ev == null || !ev.Active)
            {
                reasonKey = "game.place.err.unavailable";
                return false;
            }
            var spec = Find(ev.eventId);
            // ทางเลือกท้ายสุดมาจากหนังสือเสริมที่อ่านจบแล้ว ไม่ใช้พลังงาน
            if (spec != null && choiceIndex == spec.Choices.Length && LibrarySystem.BookForEvent(state, ev.eventId) != null) return true;
            if (spec == null || choiceIndex < 0 || choiceIndex >= spec.Choices.Length)
            {
                reasonKey = "game.place.err.unavailable";
                return false;
            }
            var ch = spec.Choices[choiceIndex];
            if (IsScene(spec.Id))
            {
                reasonKey = RoomSceneSystem.Blocker(state, RoomSceneCatalog.Find(spec.Id).Choices[choiceIndex]) ?? "";
                return reasonKey.Length == 0;
            }
            if (ch.MainEnergyCost > 0 && state.player.energy < ch.MainEnergyCost)
            {
                reasonKey = "game.place.err.energy";
                return false;
            }
            return true;
        }

        public static PlaceActionResult ResolveChoice(GameState state, int choiceIndex)
        {
            var res = new PlaceActionResult();
            if (!CanChoose(state, choiceIndex, out string err))
            {
                res.ErrorKey = err;
                res.Summary = Loc.Get(err);
                return res;
            }

            var ps = PlaceSystem.Ensure(state);
            StudyPlan.Ensure(state);
            var ev = ps.pendingEvent;
            var spec = Find(ev.eventId);
            bool byBook = choiceIndex == spec.Choices.Length;
            var p = state.player;
            int turn = state.clock != null ? state.clock.Turn : 0;
            bool scene = !byBook && IsScene(ev.eventId);
            int energy = byBook || scene ? 0 : spec.Choices[choiceIndex].MainEnergyCost;
            if (energy > 0) p.energy = Math.Max(0, p.energy - energy);

            if (scene)
            {
                res.Room = RoomSceneSystem.Choose(state, RoomSceneCatalog.Find(ev.eventId), RoomSceneSystem.EventCast(state, ev), choiceIndex);
                res.Summary = res.Room.Text;
            }
            else if (byBook) ResolveByBook(state, ev, res);
            else switch (ev.eventId)
            {
                case "ev_chalk_markers":
                case "ev_brooms":
                case "ev_student_chairs":
                    if (choiceIndex == 0)
                    {
                        var item = RoomItemSystem.Item(state, ev.eventId.Substring(3), PlaceCatalog.PlaceClassroom);
                        if (item != null && item.condition < RoomItemCatalog.Get(item.id).FaultBelow)
                        {
                            RoomItemSystem.SetCondition(item, item.condition + 15);
                            RoomItemSystem.ComputeRoomCondition(state, PlaceCatalog.PlaceClassroom);
                        }
                        p.conduct = Clamp(p.conduct + 1, 0, 100);
                        res.Summary = Loc.Get("game.room.helped");
                    }
                    else res.Summary = Loc.Get("game.room.continued");
                    break;
                case EvClassAcBroken:
                    ResolveClassAcBroken(state, ev, choiceIndex, res);
                    break;
                case EvClassInspection:
                    ResolveClassInspection(state, choiceIndex, res);
                    break;
                case EvLibSameBook:
                    ResolveLibSameBook(state, ev, choiceIndex, res);
                    break;
                case EvLibRareBook:
                    ResolveLibRareBook(state, ev, choiceIndex, res);
                    break;
                case EvLabGlitch:
                    ResolveLabGlitch(state, choiceIndex, res);
                    break;
                case EvLabShowcase:
                    ResolveLabShowcase(state, ev, choiceIndex, res);
                    break;
                case EvTeacherOverhear:
                    ResolveTeacherOverhear(state, choiceIndex, res);
                    break;
                case EvTeacherSuspicion:
                    ResolveTeacherSuspicion(state, choiceIndex, res);
                    break;
            }

            // บันทึกประวัติ + คูลดาวน์ + เคลียร์อีเวนต์ที่ตอบแล้ว
            ps.recentEvents.Add(ev.eventId);
            while (ps.recentEvents.Count > RecentHistorySize)
                ps.recentEvents.RemoveAt(0);
            ps.eventCooldownUntil = turn + CooldownTurns;
            ps.pendingEvent = new PendingPlaceEvent();

            PlaceSystem.ClampAndSyncAfterEvent(state);
            res.Ok = true;
            return res;
        }

        // ================= ผลลัพธ์ของแต่ละอีเวนต์ทั้ง 11 เหตุการณ์ =================

        /// <summary>ใช้วิธีจากหนังสือเสริม: ของที่เสียดีขึ้นโดยไม่เหนื่อย · เรื่องของคนจบลงด้วยดี · ได้ฝึกทักษะของหนังสือเล่มนั้น</summary>
        static void ResolveByBook(GameState state, PendingPlaceEvent ev, PlaceActionResult res)
        {
            var p = state.player;
            var book = LibrarySystem.BookForEvent(state, ev.eventId);
            string itemId = ev.eventId == EvClassAcBroken ? "ac_unit" : ev.eventId.Substring(3);
            var item = ev.placeId == PlaceCatalog.PlaceClassroom ? RoomItemSystem.Item(state, itemId, PlaceCatalog.PlaceClassroom) : null;
            if (item != null)
            {
                RoomItemSystem.SetCondition(item, item.condition + 20);
                RoomItemSystem.ComputeRoomCondition(state, PlaceCatalog.PlaceClassroom);
            }
            int hap = TurnEngine.AddHappiness(p, 2);
            if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
            p.conduct = Clamp(p.conduct + 1, 0, 100);
            res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 1));
            if (book.Topic.StartsWith("cr"))
            {
                int line = book.Topic[2] - '0';
                RoomRepairSystem.AddSkill(state, line, 1);
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.room.skill." + line), 1));
            }
            else
            {
                int skill = book.Topic == "pol" ? 4 : book.Topic[2] - '0';
                AddSkill(p, skill, 1);
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill." + GameCatalog.Skills[skill]), 1));
            }
            var mate = ev.placeId == PlaceCatalog.PlaceLibrary ? EventStudent(state, ev) : null;
            if (mate != null)
            {
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                rel.known = true;
                SocialSystem.AddClose(rel, 3);
                res.Chips.Add(Loc.Format("game.place.delta.close_up", GameText.Nick(mate), 3));
            }
            TurnEngine.AddFeed(state, "Book", "game.lib.ev.book_done", "k:game.lib.book." + book.Id);
            res.Summary = Loc.Format("game.lib.ev.book_done", book.Title);
        }

        static void ResolveClassAcBroken(GameState state, PendingPlaceEvent ev, int choice, PlaceActionResult res)
        {
            var p = state.player;
            var ps = state.places;
            if (choice == 0)
            {
                RoomItemSystem.TryAct(state, RoomAction.Flag, "ac_unit");
                ps.classroomIssueLogged = true;
                p.conduct = Clamp(p.conduct + 2, 0, 100);
                p.recognition = Clamp(p.recognition + 2, 0, 100);
                AddSkill(p, 1, 1); // leadership
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 2));
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.leadership"), 1));
                res.Chips.Add(Loc.Get("game.place.delta.issue_logged"));
                TurnEngine.AddFeed(state, "PlaceClassroom", "game.place.ev.ev_class_ac_broken.r0");
                res.Summary = Loc.Get("game.place.ev.ev_class_ac_broken.r0");
            }
            else if (choice == 1)
            {
                int hap = TurnEngine.AddHappiness(p, 3);
                int oldFat = p.fatigue;
                p.fatigue = Clamp(p.fatigue - 3, 0, 100);
                int fatDrop = oldFat - p.fatigue;
                if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
                if (fatDrop > 0) res.Chips.Add(Loc.Format("game.place.delta.fatigue_down", fatDrop));
                var mate = EventStudent(state, ev);
                if (mate != null)
                {
                    PlaceSystem.MarkSocialInteraction(state, mate, state.clock.Turn + 1);
                    var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    rel.known = true;
                    SocialSystem.AddClose(rel, 3);
                    res.Chips.Add(Loc.Format("game.place.delta.close_up", GameText.Nick(mate), 3));
                }
                TurnEngine.AddFeed(state, "PlaceClassroom", "game.place.ev.ev_class_ac_broken.r1");
                res.Summary = Loc.Get("game.place.ev.ev_class_ac_broken.r1");
            }
            else
            {
                int subj = PlaceSystem.BoostWeakestSubject(state, 3, out int delta);
                p.conduct = Clamp(p.conduct + 1, 0, 100);
                p.fatigue = Clamp(p.fatigue + 3, 0, 100);
                if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 1));
                TurnEngine.AddFeed(state, "PlaceClassroom", "game.place.ev.ev_class_ac_broken.r2");
                res.Summary = Loc.Get("game.place.ev.ev_class_ac_broken.r2");
            }
        }

        static void ResolveClassInspection(GameState state, int choice, PlaceActionResult res)
        {
            var p = state.player;
            bool tidyToday = PlaceSystem.HasDeskReadyBuff(state);
            if (choice == 0)
            {
                int condGain = tidyToday ? 5 : 3;
                p.conduct = Clamp(p.conduct + condGain, 0, 100);
                AddTeacherRep(p, 3);
                AddSkill(p, 1, 1);
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", condGain));
                res.Chips.Add(Loc.Format("game.place.delta.teacher_rep_up", 3));
                if (tidyToday)
                {
                    int hap = TurnEngine.AddHappiness(p, 2);
                    if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
                }
                string key = tidyToday ? "game.place.ev.ev_class_inspection.r0_tidy" : "game.place.ev.ev_class_inspection.r0";
                TurnEngine.AddFeed(state, "Check", key);
                res.Summary = Loc.Get(key);
            }
            else
            {
                AddSkill(p, 4, 1); // cunning
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.cunning"), 1));
                if (p.conduct >= 70)
                {
                    int hap = TurnEngine.AddHappiness(p, 1);
                    if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
                    TurnEngine.AddFeed(state, "PlaceClassroom", "game.place.ev.ev_class_inspection.r1_ok");
                    res.Summary = Loc.Get("game.place.ev.ev_class_inspection.r1_ok");
                }
                else
                {
                    p.suspicion = Clamp(p.suspicion + 2, 0, 100);
                    res.NegativeNote = true;
                    res.Chips.Add(Loc.Format("game.place.delta.suspicion_up", 2));
                    TurnEngine.AddFeed(state, "PlaceClassroom", "game.place.ev.ev_class_inspection.r1_warn");
                    res.Summary = Loc.Get("game.place.ev.ev_class_inspection.r1_warn");
                }
            }
        }

        static void ResolveLibSameBook(GameState state, PendingPlaceEvent ev, int choice, PlaceActionResult res)
        {
            var p = state.player;
            var mate = EventStudent(state, ev);
            string who = mate != null ? GameText.Nick(mate) : Loc.Get("game.place.ev.someone");

            if (choice == 0)
            {
                int subj = PlaceSystem.BoostWeakestSubject(state, 3, out int delta);
                int hap = TurnEngine.AddHappiness(p, 3);
                if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
                if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));

                if (mate != null)
                {
                    PlaceSystem.MarkSocialInteraction(state, mate, state.clock.Turn + 1);
                    var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    rel.known = true;
                    SocialSystem.AddClose(rel, 5);
                    rel.trust = Clamp(rel.trust + 3, 0, 100);
                    res.Chips.Add(Loc.Format("game.place.delta.close_up", who, 5));
                    if (PlaceSystem.ApplyEventRomanceSpark(state, mate))
                        res.Chips.Add(Loc.Get("game.place.delta.heart_spark"));
                    TurnEngine.AddFeed(state, "Heart", "game.place.ev.ev_lib_same_book.r0", "s:" + mate.id);
                }
                res.Summary = Loc.Format("game.place.ev.ev_lib_same_book.r0", who);
            }
            else
            {
                p.conduct = Clamp(p.conduct + 2, 0, 100);
                int hap = TurnEngine.AddHappiness(p, 2);
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 2));
                if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
                if (mate != null)
                {
                    var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    rel.known = true;
                    rel.respect = Clamp(rel.respect + 3, 0, 100);
                    TurnEngine.AddFeed(state, "PlaceLibrary", "game.place.ev.ev_lib_same_book.r1", "s:" + mate.id);
                }
                res.Summary = Loc.Format("game.place.ev.ev_lib_same_book.r1", who);
            }
        }

        static void ResolveLibRareBook(GameState state, PendingPlaceEvent ev, int choice, PlaceActionResult res)
        {
            var p = state.player;
            if (choice == 0)
            {
                int subj = PlaceSystem.BoostWeakestSubject(state, 4, out int delta);
                PlaceSystem.GrantLibraryFocusBuff(state, 3);
                if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
                res.Chips.Add(Loc.Format("game.place.delta.lib_focus", 3));
                TurnEngine.AddFeed(state, "PlaceLibrary", "game.place.ev.ev_lib_rare_book.r0");
                res.Summary = Loc.Get("game.place.ev.ev_lib_rare_book.r0");
            }
            else
            {
                p.recognition = Clamp(p.recognition + 4, 0, 100);
                PlaceSystem.GrantLibraryFocusBuff(state, 2);
                res.Chips.Add(Loc.Format("game.place.delta.recog_up", 4));
                res.Chips.Add(Loc.Format("game.place.delta.lib_focus", 2));
                var mate = EventStudent(state, ev);
                if (mate != null)
                {
                    var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    rel.known = true;
                    SocialSystem.AddClose(rel, 3);
                    res.Chips.Add(Loc.Format("game.place.delta.close_up", GameText.Nick(mate), 3));
                }
                TurnEngine.AddFeed(state, "PlaceLibrary", "game.place.ev.ev_lib_rare_book.r1");
                res.Summary = Loc.Get("game.place.ev.ev_lib_rare_book.r1");
            }
        }

        static void ResolveLabGlitch(GameState state, int choice, PlaceActionResult res)
        {
            var p = state.player;
            var st = state.study;
            if (choice == 0)
            {
                bool skilled = (p.skills != null && p.skills.Length > 4 && p.skills[4] >= 16)
                    || (st.understanding != null && st.understanding.Length > 2 && st.understanding[2] >= 55);
                if (skilled)
                {
                    PlaceSystem.GrantLabBoostBuff(state, 3);
                    AddSkill(p, 4, 2);
                    p.recognition = Clamp(p.recognition + 3, 0, 100);
                    res.Chips.Add(Loc.Format("game.place.delta.lab_boost", 3));
                    res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.cunning"), 2));
                    res.Chips.Add(Loc.Format("game.place.delta.recog_up", 3));
                    TurnEngine.AddFeed(state, "PlaceLab", "game.place.ev.ev_lab_glitch.r0_ok");
                    res.Summary = Loc.Get("game.place.ev.ev_lab_glitch.r0_ok");
                }
                else
                {
                    int delta = PlaceSystem.BoostSpecificSubject(state, 2, 3);
                    AddSkill(p, 4, 1);
                    p.fatigue = Clamp(p.fatigue + 2, 0, 100);
                    if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(2), delta));
                    res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.cunning"), 1));
                    TurnEngine.AddFeed(state, "PlaceLab", "game.place.ev.ev_lab_glitch.r0_try");
                    res.Summary = Loc.Get("game.place.ev.ev_lab_glitch.r0_try");
                }
            }
            else
            {
                p.conduct = Clamp(p.conduct + 3, 0, 100);
                AddTeacherRep(p, 3);
                int delta = PlaceSystem.BoostSpecificSubject(state, 2, 3);
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 3));
                res.Chips.Add(Loc.Format("game.place.delta.teacher_rep_up", 3));
                if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(2), delta));
                TurnEngine.AddFeed(state, "PlaceLab", "game.place.ev.ev_lab_glitch.r1");
                res.Summary = Loc.Get("game.place.ev.ev_lab_glitch.r1");
            }
        }

        static void ResolveLabShowcase(GameState state, PendingPlaceEvent ev, int choice, PlaceActionResult res)
        {
            var p = state.player;
            if (choice == 0)
            {
                p.recognition = Clamp(p.recognition + 4, 0, 100);
                AddTeacherRep(p, 3);
                AddSkill(p, 0, 2); // speech
                bool gotPortfolio = PlaceSystem.AddLabPrepPoint(state);
                res.Chips.Add(Loc.Format("game.place.delta.recog_up", 4));
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.speech"), 2));
                if (gotPortfolio) res.Chips.Add(Loc.Get("game.place.delta.portfolio_up"));
                TurnEngine.AddFeed(state, "Trophy", "game.place.ev.ev_lab_showcase.r0");
                res.Summary = Loc.Get("game.place.ev.ev_lab_showcase.r0");
            }
            else
            {
                p.recognition = Clamp(p.recognition + 2, 0, 100);
                AddSkill(p, 1, 1); // leadership
                int hap = TurnEngine.AddHappiness(p, 3);
                res.Chips.Add(Loc.Format("game.place.delta.recog_up", 2));
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.leadership"), 1));
                if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
                var mate = EventStudent(state, ev);
                if (mate != null)
                {
                    PlaceSystem.MarkSocialInteraction(state, mate, state.clock.Turn + 1);
                    var rel = PeopleSystem.FindOrCreateStudentRelation(state, mate);
                    rel.known = true;
                    SocialSystem.AddClose(rel, 4);
                    res.Chips.Add(Loc.Format("game.place.delta.close_up", GameText.Nick(mate), 4));
                }
                TurnEngine.AddFeed(state, "PlaceLab", "game.place.ev.ev_lab_showcase.r1");
                res.Summary = Loc.Get("game.place.ev.ev_lab_showcase.r1");
            }
        }

        static void ResolveTeacherOverhear(GameState state, int choice, PlaceActionResult res)
        {
            var p = state.player;
            if (choice == 0)
            {
                int subj = PlaceSystem.BoostWeakestSubject(state, 5, out int delta);
                PlaceSystem.GrantLibraryFocusBuff(state, 2);
                if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
                res.Chips.Add(Loc.Format("game.place.delta.lib_focus", 2));
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.ev.ev_teacher_overhear.r0");
                res.Summary = Loc.Get("game.place.ev.ev_teacher_overhear.r0");
            }
            else
            {
                p.conduct = Clamp(p.conduct + 3, 0, 100);
                AddTeacherRep(p, 3);
                int subj = PlaceSystem.BoostWeakestSubject(state, 3, out int delta);
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 3));
                res.Chips.Add(Loc.Format("game.place.delta.teacher_rep_up", 3));
                if (delta > 0) res.Chips.Add(Loc.Format("game.place.delta.subj_up", SubjectLabel(subj), delta));
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.ev.ev_teacher_overhear.r1");
                res.Summary = Loc.Get("game.place.ev.ev_teacher_overhear.r1");
            }
        }

        static void ResolveTeacherSuspicion(GameState state, int choice, PlaceActionResult res)
        {
            var p = state.player;
            if (choice == 0)
            {
                int oldSusp = p.suspicion;
                p.suspicion = Clamp(p.suspicion - 6, 0, 100);
                int drop = oldSusp - p.suspicion;
                p.conduct = Clamp(p.conduct + 3, 0, 100);
                AddTeacherRep(p, 2);
                if (drop > 0) res.Chips.Add(Loc.Format("game.place.delta.suspicion_down", drop));
                res.Chips.Add(Loc.Format("game.place.delta.conduct_up", 3));
                res.Chips.Add(Loc.Format("game.place.delta.teacher_rep_up", 2));
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.ev.ev_teacher_suspicion.r0");
                res.Summary = Loc.Get("game.place.ev.ev_teacher_suspicion.r0");
            }
            else
            {
                AddSkill(p, 4, 2); // cunning
                int hap = TurnEngine.AddHappiness(p, 1);
                res.Chips.Add(Loc.Format("game.place.delta.skill_up", Loc.Get("game.skill.cunning"), 2));
                if (hap > 0) res.Chips.Add(Loc.Format("game.place.delta.hap_up", hap));
                TurnEngine.AddFeed(state, "PlaceTeachersRoom", "game.place.ev.ev_teacher_suspicion.r1");
                res.Summary = Loc.Get("game.place.ev.ev_teacher_suspicion.r1");
            }
        }

        // ================= Helpers =================

        static Student FirstStudent(List<PlaceOccupant> occupants)
        {
            if (occupants == null) return null;
            foreach (var o in occupants)
                if (o != null && o.IsStudent) return o.Student;
            return null;
        }

        static Teacher FirstTeacher(List<PlaceOccupant> occupants)
        {
            if (occupants == null) return null;
            foreach (var o in occupants)
                if (o != null && o.IsTeacher) return o.Teacher;
            return null;
        }

        static string SubjectLabel(int idx) =>
            idx >= 0 && idx < GameCatalog.Subjects.Length ? Loc.Get("game.subject." + GameCatalog.Subjects[idx]) : "";

        static void AddSkill(PlayerState p, int idx, int delta)
        {
            if (p?.skills == null || idx < 0 || idx >= p.skills.Length) return;
            p.skills[idx] = Clamp(p.skills[idx] + delta, 0, 100);
        }

        static void AddTeacherRep(PlayerState p, int delta)
        {
            if (p?.reputation == null || GameCatalog.TeacherGroup >= p.reputation.Length) return;
            p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + delta, 0, 100);
        }

        static int Roll(int seed, int turn, string tag, int salt)
        {
            unchecked
            {
                uint h = (uint)seed ^ (uint)(turn * 374761393) ^ (uint)(salt * 668265263);
                if (tag != null)
                    for (int i = 0; i < tag.Length; i++) h = (h * 31u) ^ tag[i];
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 0x7FFFFFFF);
            }
        }

        static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
    }
}
