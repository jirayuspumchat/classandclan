using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ตรวจตัวสร้างโรงเรียนและสมองเดินเทิร์น โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Game World หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// </summary>
    public static class GameWorldChecks
    {
        static readonly string[] Languages = { "th", "en", "fil", "id", "zh-TW" };

        [MenuItem("Class and Clan/Validate Game World")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[GameWorldChecks] " + f);
            Debug.Log($"[GameWorldChecks] passed {passed}, failed {failures.Count}");
        }

        static CharacterData Sample()
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ";
            c.lastName = "ศรีสวัสดิ์";
            c.nickname = "ภูมิ";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 6;
            c.groupPoints[4] = 4;
            c.traits = new List<string> { "hyper" };
            c.school = School.SchoolSettings.CreateDefault();
            return c;
        }

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string message)
            {
                count++;
                if (!ok) failures.Add(message);
            }

            // โหลดข้อมูลหลักสูตร ม.1–ม.6 และคลังโจทย์จากดิสก์ไว้ล่วงหน้าเพื่อให้ทดสอบนอก Unity ได้ครบถ้วน
            string currDir = Path.Combine(locDir, "..", "Data", "Curriculum");
            string unitsPath = Path.Combine(currDir, "curriculum_units.txt");
            if (File.Exists(unitsPath))
                CurriculumCatalog.LoadFromText(File.ReadAllText(unitsPath));
            for (int g = 1; g <= GameCatalog.Grades; g++)
            {
                string qp = Path.Combine(currDir, "questions_m" + g + ".txt");
                if (File.Exists(qp))
                    CurriculumQuestionBank.RegisterForGrade(g, CurriculumQuestionBank.Parse(File.ReadAllText(qp)));
            }

            var c = Sample();
            var state = WorldGenerator.Generate(c, 12345);
            var w = state.world;
            int rooms = GameCatalog.Grades * GameCatalog.RoomsPerGrade;

            // ---------- ขนาดโรงเรียน ----------
            Check(w.rooms.Count == rooms, "rooms " + w.rooms.Count);
            Check(w.students.Count == rooms * GameCatalog.StudentsPerRoom, "students " + w.students.Count);
            Check(w.rooms.All(r => r.studentCount == GameCatalog.StudentsPerRoom), "room sizes");
            Check(w.students.Select((s, i) => s.id == i).All(x => x), "student ids are indexes");
            Check(w.rooms.All(r => Enumerable.Range(r.firstStudent, r.studentCount).All(id => w.students[id].room == r.id && w.students[id].grade == r.grade)),
                "students sit in their rooms");
            Check(w.students.All(s => !string.IsNullOrEmpty(s.firstTh) && !string.IsNullOrEmpty(s.nickTh) && !string.IsNullOrEmpty(s.nickEn)), "names filled");
            Check(w.rooms.All(r => Enumerable.Range(r.firstStudent, r.studentCount).Select(id => w.students[id].nickTh).Distinct().Count() == r.studentCount),
                "nicknames unique per room");
            Check(w.students.All(s => s.wealth >= 1 && s.wealth <= 5 && s.group >= 0 && s.group < CreationCatalog.Groups.Length), "wealth and group ranges");
            Check(w.students.All(s => Math.Abs(s.liberty) <= 100 && Math.Abs(s.activity) <= 100 && Math.Abs(s.equality) <= 100), "axis ranges");
            Check(w.students.All(s => s.friend < 0 || w.students[s.friend].friend == s.id && w.students[s.friend].room == s.room), "best friends are mutual and in the same room");
            Check(w.students.Count(s => s.friend < 0) <= rooms * 2, "most students have a best friend");

            // ---------- ผู้เล่นและห้องของผู้เล่น ----------
            Check(!state.placed && state.player.studentId < 0 && w.playerRoom < 0, "unplaced before placement");
            WorldGenerator.Place(state, 1);
            Check(state.placed, "placed after placement");
            var me = state.Me;
            Check(me.room == w.playerRoom && me.grade == 1 && me.tier == 2, "player seat");
            Check(me.firstTh == "ภูมิ" && me.group == 0, "player record from character");
            Check(w.students.Count(s => s.room == w.playerRoom && s.tier == 2 && s.id != me.id) == GameCatalog.DeepClassmates, "8 deep classmates");
            Check(state.relations.Count(r => r.student >= 0) == GameCatalog.StudentsPerRoom - 1, "relations with every classmate");
            Check(state.relations.Count(r => r.student >= 0 && r.known) == GameCatalog.KnownAtStart, "known at start");
            Check(state.relations.Where(r => r.student >= 0).All(r => w.students[r.student].room == w.playerRoom), "relations stay in room");
            Check(state.relations.Count(r => r.teacher >= 0) == GameCatalog.Subjects.Length, "relations with subject teachers");
            Check(state.player.energy == GameCatalog.EnergyByDay[0] + GameCatalog.HyperEnergy, "hyper trait raises energy");
            Check(state.player.money == CreationRules.Allowance(c), "first allowance");
            Check(state.player.reputation[0] == GameCatalog.ReputationBase + 6 * GameCatalog.ReputationPerPoint, "reputation from group points");
            int pop = TurnEngine.Popularity(state);
            Check(pop > GameCatalog.ReputationBase && pop < 80, "popularity " + pop);

            // ---------- ครู พรรค อาคาร ----------
            Check(w.teachers.Count == GameCatalog.TeacherRoles.Length + GameCatalog.Grades * (GameCatalog.CoreSubjects.Length * GameCatalog.TeachersPerGradeCore
                + (GameCatalog.Subjects.Length - GameCatalog.CoreSubjects.Length) * GameCatalog.TeachersPerGradeOther + GameCatalog.EpSubjects.Length + GameCatalog.StemSubjects.Length), "teachers");
            var homeroom = w.rooms[w.playerRoom].homeroomTeacher;
            Check(homeroom >= 0 && w.teachers[homeroom].role == "subject", "homeroom teacher");
            // NPC ยังไม่มีระบบเข้าพรรคอัตโนมัติ: SocialSystem.Ensure (npcResetV1) ล้างพรรค หัวหน้าพรรค และรักษาการประธานเป็นกรอบว่าง
            // เมื่อเปิดระบบพรรคของ NPC กลับมา ให้เปลี่ยนเช็กกลุ่มนี้กลับเป็นแบบมีหัวหน้าพรรคและที่นั่งปีที่แล้ว
            Check(w.parties.Count == GameCatalog.Parties.Length && w.parties.All(p => p.leader < 0), "party frames kept empty");
            Check(w.parties.All(p => p.leader < 0 || w.students[p.leader].party == w.parties.IndexOf(p) && w.students[p.leader].grade >= 5), "leaders belong to their party");
            int seats = w.parties.Sum(p => p.lastYearSeats);
            Check(seats == 0, "last year seats cleared " + seats);
            Check(w.actingPresidentId == -1, "no acting president while parties are empty");
            Check(w.mentorId >= 0 && w.students[w.mentorId].grade == 5, "mentor");
            Check(w.students.All(s => s.grade > 1 || s.party < 0), "no first-year party members before recruiting");
            int npcPartyMembers = w.students.Count(s => s.party >= 0 && s.id != state.player.studentId);
            Check(npcPartyMembers == 0, "no NPC party members " + npcPartyMembers);
            Check(w.buildings.Count == School.SchoolProfile.Buildings.Length && w.buildings.All(b => b.condition >= 30 && b.condition <= 90), "buildings");

            // ---------- เมล็ดเดียวกัน = โลกเดียวกัน ----------
            var again = WorldGenerator.Generate(Sample(), 12345);
            WorldGenerator.Place(again, 1);
            Check(Fingerprint(again) == Fingerprint(state), "same seed gives same world");
            var other = WorldGenerator.Generate(Sample(), 999);
            WorldGenerator.Place(other, 1);
            Check(Fingerprint(other) != Fingerprint(state), "different seed gives different world");

            // ---------- ปฏิทินและเดินเทิร์น ----------
            var milestone = TurnEngine.NextMilestone(state.clock, out int days);
            Check(milestone?.Id == "election" && days == 37, "countdown to election " + days);
            int moneyBefore = state.player.money;
            int firstYearMembers = 0;
            for (int t = 0; t < 24; t++)
            {
                int moneyAtStart = state.player.money;
                TurnEngine.Advance(state);
                int gained = state.player.money - moneyAtStart;
                Check(gained == (state.clock.day == 0 ? CreationRules.Allowance(c) : 0), "allowance only on Monday");
                // พลังงานหลักวันศุกร์ = เพดานตาม BreakdownMainEnergy (ยกเว้นโดนหักซ้ำจากสุขภาพวิกฤตในเทิร์นนั้น)
                if (state.clock.day == 2)
                    Check(state.player.energy == TurnEngine.EnergyMax(state, 2) ||
                          (state.player.health < GameCatalog.StatCritBelow && state.clock.Turn % 3 == 2), "friday energy");
                Check(state.player.study == StudyPlan.ComputeAcademicStanding(state),
                    "study matches academic standing");
                if (state.clock.week == GameCatalog.RecruitToWeek && state.clock.day == 2)
                    firstYearMembers = w.students.Count(s => s.grade == 1 && s.party >= 0);
            }
            Check(state.clock.week == 9 && state.clock.day == 0, "24 turns reach week 9");
            Check(state.player.money == moneyBefore + 8 * CreationRules.Allowance(c), "weekly allowance");
            Check(firstYearMembers == 0, "first-years do not auto-join parties " + firstYearMembers);
            Check(w.students.Count(s => s.grade == 1 && s.party >= 0) == firstYearMembers, "recruiting stops after week 3");
            Check(TurnEngine.NextMilestone(state.clock, out _)?.Id == "midterm", "midterm milestone follows week 8");
            Check(state.feed.Any(f => f.key == "game.feed.cal.candidacy" && f.week == 3), "calendar feed");

            // ---------- ข้อความครบทุกภาษา และใส่ค่าได้ ----------
            var tables = Languages.ToDictionary(l => l, l => FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, l, "game.json"))));
            var thaiKeys = new HashSet<string>(tables["th"].Keys);
            foreach (var lang in Languages)
            {
                Check(new HashSet<string>(tables[lang].Keys).SetEquals(thaiKeys), "same game keys in " + lang);
                foreach (var kv in tables[lang])
                {
                    int need = Placeholders(tables["th"].TryGetValue(kv.Key, out var th) ? th : kv.Value);
                    Check(Placeholders(kv.Value) <= need || kv.Key == "game.room" || kv.Key == "game.people.teacher.subject_grade" || kv.Key == "game.feed.mentor" || kv.Key == "game.people.grade_short",
                        $"extra placeholder {lang} {kv.Key}");
                    try { string.Format(kv.Value, new object[] { "a", "b", "c", "d", "e", "f" }); }
                    catch (FormatException) { Check(false, $"bad format {lang} {kv.Key}"); }
                }
                Check(!tables[lang].Values.Any(v => v.Contains("·")), "no middle dot in " + lang);
            }
            var usedKeys = state.feed.SelectMany(f => new[] { f.key }.Concat(f.args.Where(a => a.StartsWith("k:")).Select(a => a.Substring(2))))
                .Concat(GameCatalog.Subjects.Select(s => "game.subject." + s))
                .Concat(GameCatalog.Tempers.Select(s => "game.temper." + s))
                .Concat(GameCatalog.Parties.Select(p => "game.party." + p.Id))
                .Concat(GameCatalog.Calendar.Select(d => d.Milestone ? "game.milestone." + d.Id : "game.feed.cal." + d.Id).Where(k => k != "game.feed.cal.term_open"))
                .Concat(new[] { "rooms", "students", "friends", "teachers", "parties", "buildings", "first_day", "save", "failed", "back" }.Select(k => "game.loading." + k))
                .Concat(new[] {
                    "game.program.ep", "game.program.stem",
                    "game.placement.welcome.title", "game.placement.welcome.body", "game.placement.welcome.note", "game.placement.welcome.prompt",
                    "game.placement.quiz", "game.placement.quiz.desc", "game.placement.random", "game.placement.random.desc", "game.placement.roll_title", "game.placement.chance",
                    "game.placement.kind.regular", "game.placement.kind.ep", "game.placement.kind.stem",
                    "game.placement.allowance", "game.placement.allowance_cut", "game.placement.ok", "game.placement.next",
                    "game.placement.progress", "game.placement.result", "game.placement.score",
                    "game.placement.choose", "game.placement.your_room", "game.placement.locked.poor",
                    "game.feed.placed_quiz", "game.feed.placed_random", "game.feed.fee",
                    "game.study.energy_title", "game.study.energy_of", "game.study.energy_desc",
                    "game.study.src.base", "game.study.src.base_day", "game.study.src.fatigue", "game.study.src.traits", "game.study.src.class_rest", "game.study.src.stances",
                    "game.study.seat.title", "game.study.seat.sub", "game.study.seat.current", "game.study.seatmate",
                    "game.study.seat.front", "game.study.seat.middle", "game.study.seat.back",
                    "game.study.seat.front.desc", "game.study.seat.middle.desc", "game.study.seat.back.desc",
                    "game.study.tasks.title", "game.study.tasks.title_count", "game.study.tasks.empty",
                    "game.study.task.homework", "game.study.task.project", "game.study.task.redo",
                    "game.study.task.reward", "game.study.task.do_study", "game.study.task.do_main",
                    "game.study.task.no_study_energy", "game.study.task.step_done", "game.study.task.done",
                    "game.study.avg_score",
                    "game.study.stance.focus", "game.study.stance.normal", "game.study.stance.chat", "game.study.stance.nap", "game.study.stance.skip",
                    "game.study.stance.focus.desc", "game.study.stance.normal.desc", "game.study.stance.chat.desc", "game.study.stance.nap.desc", "game.study.stance.skip.desc",
                    "game.study.sheet.score_skip", "game.study.sheet.view_teacher", "game.study.sheet.missed_warn", "game.study.sheet.choose_stance", "game.study.sheet.energy_avail",
                    "game.study.err.no_study_energy", "game.study.err.used_rest_bonus", "game.study.err.seat_need_energy",
                    "game.feed.class.brain_tired", "game.feed.class.answer_ace", "game.feed.class.seatmate_save", "game.feed.class.answer_stumble",
                    "game.feed.task.done_homework", "game.feed.task.done_project", "game.feed.task.done_redo",
                    "game.feed.task.missed_hw", "game.feed.task.missed_proj", "game.feed.task.partial_proj", "game.feed.task.missed_redo",
                    "game.stat_info.ok.study", "game.stat_info.ok.happiness", "game.stat_info.ok.popularity", "game.stat_info.ok.health",
                    "game.people.treply.busy", "game.people.modal.study_energy_now", "game.study.sheet.ms_out",
                    "game.study.day_short.0", "game.study.day_short.1", "game.study.day_short.2",
                    "game.study.energy_today_classes", "game.study.no_class_today",
                    "game.study.apt.strong", "game.study.apt.weak", "game.study.apt.tutored", "game.study.sheet.ms_near",
                    "game.study.when.waiting_grade", "game.study.when.overdue_r",
                    "game.study.quiz.title", "game.study.quiz.sub_study", "game.study.quiz.sub_main",
                    "game.study.quiz.elim_hint", "game.study.quiz.eliminated", "game.study.quiz.res_right", "game.study.quiz.res_wrong",
                    "game.study.proj.reward_range", "game.study.proj.wait_pill", "game.study.proj.choose_btn",
                    "game.study.proj.modal_title", "game.study.proj.modal_sub",
                    "game.study.proj.rush_warn",
                    "game.study.proj.no_money", "game.study.proj.step_saved", "game.study.proj.ready_deadline", "game.study.proj.late_done",
                    "game.study.copy.short", "game.study.copy.sheet_title", "game.study.copy.ok", "game.study.copy.caught",
                    "game.study.tutor.ask_btn", "game.study.tutor.active_week", "game.study.tutor.sheet_title", "game.study.tutor.ok",
                    "game.people.act.copy_hw", "game.people.act.tutor_subj",
                    "game.report.banner_title", "game.report.title", "game.report.tab.grades", "game.report.tab.honor",
                    "game.report.grade.ms", "game.report.grade.i", "game.report.grade.pass", "game.report.grade.fail_act",
                    "game.feed.class.pop_quiz_pass", "game.feed.class.pop_quiz_fail",
                    "game.feed.task.hw_quiz_right", "game.feed.task.hw_quiz_wrong",
                    "game.feed.task.proj_graded", "game.feed.task.proj_overdue_r", "game.feed.task.proj_late_done",
                    "game.feed.task.copied_hw", "game.feed.task.copy_caught", "game.feed.task.tutored",
                    "game.feed.term.midterm_good", "game.feed.term.report_ready", "game.feed.term.honor_roll", "game.feed.term.report_defect",
                    "game.study.mastery_short", "game.study.bucket.class", "game.study.bucket.hw", "game.study.bucket.proj", "game.study.bucket.exam",
                    "game.study.review.btn", "game.study.review.ok", "game.study.review.not_window",
                    "game.study.proj.wait_next_turn", "game.study.copy.refused_respect",
                    "game.study.tutor.need_snack_money", "game.study.tutor.snack_tag", "game.study.tutor.free_tag", "game.study.tutor.cost_badge_money",
                    "game.study.exam.banner_midterm", "game.study.exam.banner_final",
                    "game.study.exam.title_midterm", "game.study.exam.title_final",
                    "game.study.exam.sub", "game.study.exam.progress", "game.study.exam.fog_warn",
                    "game.study.exam.result_title", "game.study.exam.result_sub",
                    "game.feed.task.proj_rush_backfire", "game.feed.term.final_done",
                    "game.subject.foreign_lang", "game.study.credit_short", "game.study.credit_unit", "game.study.credit_pct",
                    "game.study.apt.mastery", "game.study.apt.mastery_desc", "game.study.apt.strong_desc", "game.study.apt.weak_desc", "game.study.apt.unlock_prog",
                    "game.study.doubt.tag", "game.study.doubt.sheet_note",
                    "game.study.syllabus.btn", "game.study.syllabus.title", "game.study.syllabus.prep_btn", "game.study.syllabus.prepped_ok",
                    "game.study.hw.tf_title", "game.study.hw.decision_title", "game.study.quiz.tf_yes", "game.study.quiz.tf_no",
                    "game.study.task.group_project", "game.study.task.remedial_done",
                    "game.study.exam.sub_v4", "game.study.exam.focus_left", "game.study.exam.use_focus", "game.study.exam.teacher_hint_hit",
                    "game.report.grade_bumped_tag",
                    "game.study.go_teachers", "game.study.go_teacher_clinic", "game.study.go_teacher_hint", "game.teacher.clinic.ok", "game.teacher.hint.ok", "game.teacher.grace.btn", "game.teacher.grace.ok",
                    "game.promo.banner", "game.promo.title", "game.promo.m4_title", "game.promo.stay_special", "game.promo.opt_down",
                    "game.promo.offer_ep", "game.promo.offer_stem", "game.promo.confirm",
                    "game.track.gifted", "game.track.ep_hs", "game.track.sci_math", "game.track.arts_math",
                    "game.track.arts_lang_zh", "game.track.arts_lang_ja", "game.track.arts_lang_fr", "game.track.arts_social", "game.track.arts_general",
                    "game.feed.teacher.doubt_mild", "game.feed.teacher.doubt_strong", "game.feed.teacher.doubt_cleared",
                    "game.feed.apt.overcome", "game.feed.apt.unlocked", "game.feed.apt.mastery_spark",
                    "game.feed.study.pre_study", "game.feed.teacher.burnout_save", "game.feed.teacher.encourage",
                    "game.feed.teacher.clinic", "game.feed.teacher.exam_hint", "game.feed.teacher.grace", "game.feed.teacher.grade_bump",
                    "game.feed.task.remedial_fixed", "game.feed.promo.m4_track", "game.feed.promo.opt_down",
                    "game.feed.promo.moved_up", "game.feed.promo.moved_down", "game.feed.promo.same_room", "game.feed.graduated"
                })
                .Concat(StudyV45Keys())
                .Distinct();
            foreach (string key in usedKeys) Check(thaiKeys.Contains(key), "missing key " + key);

            // ---------- ระบบพลังงานคู่ การเรียน v2 มินิเกม ลอก/ติวเพื่อน และสมุดพกปลายภาค ----------
            CheckDualEnergyAndStudy(Check, locDir);

            // ---------- จัดห้องเรียน ----------
            Check(rooms == 90 && GameCatalog.EpRoom == 14 && GameCatalog.StemRoom == 15, "15 rooms per grade, EP 14, STEM 15");
            var pc = Sample();
            var odds = ClassPlacement.RandomOdds(pc);
            Check(Math.Abs(odds.Sum() - 1) < 1e-9 && odds.Length == GameCatalog.RoomsPerGrade, "odds sum to 1");
            Check(odds[0] < odds[GameCatalog.RegularRooms - 1], "top room is rarer for an average student");
            double special = CreationRules.Wealth(pc) >= GameCatalog.SpecialRandomMinWealth ? GameCatalog.SpecialRoomChance : 0;
            Check(Math.Abs(odds[GameCatalog.EpRoom - 1] - special) < 1e-9 && Math.Abs(odds[GameCatalog.StemRoom - 1] - special) < 1e-9, "special room odds follow wealth");
            var poor = Sample();
            poor.family = new List<FamilyMember>();
            Check(ClassPlacement.RandomOdds(poor)[GameCatalog.EpRoom - 1] == 0, "poor family never rolls EP");
            var rng = new System.Random(3);
            Check(Enumerable.Range(0, 2000).Select(_ => ClassPlacement.Roll(ClassPlacement.RandomOdds(pc), rng)).All(r => r >= 1 && r <= GameCatalog.RoomsPerGrade), "rolls stay in range");
            Check(ClassPlacement.RoomForScore(15) == 1 && ClassPlacement.RoomForScore(14) == 1 && ClassPlacement.RoomForScore(13) == 2 && ClassPlacement.RoomForScore(0) == GameCatalog.RegularRooms, "room for score");
            var top = ClassPlacement.Options(pc, 14, new[] { 3, 3, 3, 3, 2 });
            Check(top.Count == 3 && top.Any(o => o.Kind == "ep") && top.Any(o => o.Kind == "stem"), "high score offers EP and STEM");
            Check(ClassPlacement.Options(poor, 15, new[] { 3, 3, 3, 3, 3 }).Where(o => o.Kind != "regular").All(o => o.LockedKey != null), "very poor family is locked out");
            Check(ClassPlacement.Options(pc, 8, new[] { 2, 1, 2, 2, 1 }).Count == 1, "average score gets one room");
            var placedState = WorldGenerator.Generate(Sample(), 777);
            WorldGenerator.Place(placedState, GameCatalog.StemRoom);
            Check(placedState.MyRoom.kind == "stem" && placedState.player.allowanceCut == GameCatalog.StemAllowanceCut, "placing in STEM cuts allowance");

            // ---------- คลังข้อสอบ (ทุกภาษา) ----------
            foreach (var lang in Languages)
            {
                var bank = QuestionBank.Parse(File.ReadAllText(Path.Combine(locDir, "..", "Data", "placement_" + lang + ".txt")));
                foreach (string subject in GameCatalog.QuizSubjects)
                {
                    Check(bank.Subjects.TryGetValue(subject, out var sets) && sets.Count >= GameCatalog.QuizPerSubject, $"enough sets in {lang} {subject}");
                    if (sets == null) continue;
                    Check(sets.Select(s => s.Number).Distinct().Count() == sets.Count, $"set numbers unique in {lang} {subject}");
                    Check(sets.All(s => s.Questions.Count >= 1 && s.Questions.All(q => q.Choices.Length == 4 && q.Choices.All(x => x.Length > 0)
                        && q.Choices.Distinct().Count() == 4 && q.Text.Length > 0 && !q.Text.Contains("·"))), $"question shape in {lang} {subject}");
                }
                var used = new Dictionary<string, HashSet<int>>();
                var mathSets = new List<int>();
                for (int i = 0; i < 6; i++)
                {
                    var items = bank.Draw(GameCatalog.QuizSubjects, used, rng);
                    Check(items.Count == GameCatalog.QuizSubjects.Length * GameCatalog.QuizPerSubject && items.All(it => it.Answer >= 0 && it.Answer < it.Choices.Length),
                        $"draw gives 15 answerable items in {lang}");
                    mathSets.AddRange(items.Where(it => it.Subject == "math").Select(it => it.Set));
                }
                Check(mathSets.Distinct().Count() == mathSets.Count, $"no repeated set across draws in {lang}");
                Check(QuestionBank.ParseUsed(QuestionBank.FormatUsed(used)).Count == GameCatalog.QuizSubjects.Length, "used sets round-trip");
            }

            NpcLifeChecks(Check);
            TeacherStaffChecks(Check);

            passed = count - failures.Count;
            return failures;
        }

        /// <summary>ครูประจำวิชาแบบสมจริง (2026-12-02): ครูประจำชั้นเดียว แบ่งห้องเป็นช่วง ครูประจำชั้นทุกห้อง ขึ้นชั้นเปลี่ยนครู เซฟเก่าย้ายข้อมูลได้</summary>
        static void TeacherStaffChecks(Action<bool, string> Check)
        {
            var st = WorldGenerator.Generate(Sample(), 2468);
            var w = st.world;
            int n = GameCatalog.Subjects.Length;
            var subj = w.teachers.Where(t => t.role == "subject").ToList();
            int perGrade = GameCatalog.CoreSubjects.Length * GameCatalog.TeachersPerGradeCore
                + (n - GameCatalog.CoreSubjects.Length) * GameCatalog.TeachersPerGradeOther
                + GameCatalog.EpSubjects.Length + GameCatalog.StemSubjects.Length;
            Check(subj.Count == perGrade * GameCatalog.Grades && subj.All(t => t.grade >= 1 && t.grade <= GameCatalog.Grades), "subject teachers per grade " + subj.Count);
            Check(w.teachers.Select((t, i) => t.id == i).All(x => x), "teacher id equals index");
            Check(w.rooms.All(r => r.subjectTeachers.Length == n && r.subjectTeachers.All(id => id >= 0 && w.teachers[id].grade == r.grade
                && w.teachers[id].subject == GameCatalog.Subjects[Array.IndexOf(r.subjectTeachers, id)])), "every room has a teacher of its grade for each subject");
            Check(w.rooms.All(r => r.homeroomTeacher >= 0 && r.subjectTeachers.Contains(r.homeroomTeacher)), "every room has a homeroom teacher who teaches it");
            Check(Enumerable.Range(1, GameCatalog.Grades).All(g => w.rooms.Where(r => r.grade == g).Select(r => r.homeroomTeacher).Distinct().Count() == w.rooms.Count(r => r.grade == g)),
                "homeroom teachers are distinct within a grade");
            var g1 = w.rooms.Where(r => r.grade == 1 && r.kind == "regular").OrderBy(r => r.number).ToList();
            Check(g1.Select(r => r.subjectTeachers[Array.IndexOf(GameCatalog.Subjects, "math")]).Distinct().Count() == GameCatalog.TeachersPerGradeCore, "regular rooms share core teachers in blocks");
            var ep = w.rooms.First(r => r.grade == 1 && r.kind == "ep");
            Check(w.teachers[ep.subjectTeachers[Array.IndexOf(GameCatalog.Subjects, "english")]].program == "ep", "EP room has its own English teacher");

            WorldGenerator.Place(st, 3);
            var room = w.rooms[w.playerRoom];
            Check(GameCatalog.Subjects.All(sj => StudyPlan.TeacherOf(st, sj).id == room.subjectTeachers[Array.IndexOf(GameCatalog.Subjects, sj)]), "TeacherOf follows the player's room");
            Check(room.subjectTeachers.All(id => PeopleSystem.FindTeacherRelation(st, id)?.known ?? false), "player knows all teachers of the room");

            // เซฟเก่า: ล้างการจัดครู ให้ครูคนแรกของแต่ละวิชาเป็นครูแบบเดิม แล้วย้ายข้อมูล
            var legacy = GameCatalog.Subjects.Select(sj => w.teachers.First(t => t.role == "subject" && t.subject == sj)).ToList();
            foreach (var t in w.teachers) { t.grade = 0; t.program = ""; }
            foreach (var r in w.rooms) { r.subjectTeachers = new int[0]; r.homeroomTeacher = -1; }
            room.homeroomTeacher = legacy[0].id;
            int before = w.teachers.Count;
            WorldGenerator.EnsureTeacherStaff(st);
            Check(GameCatalog.Subjects.All(sj => StudyPlan.TeacherOf(st, sj).id == legacy[Array.IndexOf(GameCatalog.Subjects, sj)].id) && room.homeroomTeacher == legacy[0].id,
                "old save keeps the player's teachers after migration");
            Check(w.rooms.All(r => r.subjectTeachers.Length == n && r.subjectTeachers.All(id => id >= 0)) && w.teachers.Count > before
                && w.teachers.Select((t, i) => t.id == i).All(x => x), "old save gets teachers for every room");
        }

        /// <summary>ชีวิต NPC ทั้งโรงเรียน คำชวนตอนเริ่มเทิร์น ฟีดเรียงตามความสำคัญ และบรรทัดบนการ์ดคน (2026-12-02)</summary>
        static void NpcLifeChecks(Action<bool, string> Check)
        {
            var life = WorldGenerator.Generate(Sample(), 4321);
            WorldGenerator.Place(life, 1);
            for (int t = 0; t < 12; t++)
            {
                TurnEngine.Advance(life);
                life.social.pendingInvites.Clear();
                if (SocialSystem.HasPendingEvent(life)) life.social.pendingEvent.active = false;
            }
            int myId = life.player.studentId;
            var npcs = life.world.students.Where(x => x.id != myId && !SocialSystem.IsGraduatedOrInactive(x)).ToList();
            var rooms = npcs.Select(x => x.room).Distinct().ToList();
            Check(npcs.All(x => x.lifeInit == 1), "every NPC in school has life values");
            Check(rooms.All(r => life.social.initializedCliqueRooms.Contains(r)), "every room has cliques and peer edges");
            Check(npcs.Count(x => x.room != life.world.playerRoom && x.cliqueId >= 0) > npcs.Count / 2, "NPCs outside the player's room belong to cliques");
            Check(npcs.Count(x => x.room != life.world.playerRoom && x.personalGoal != null && x.personalGoal.kind != NpcGoalKind.None) > 100, "NPCs outside the player's room pursue goals");
            var lines = npcs.Take(400).Select(x => NpcLifeSystem.NarrativeOf(life, x)).ToList();
            Check(lines.All(l => l.Length > 0 && !l.Contains("game.") && !l.Contains("·") && !l.Contains("{")), "card narrative lines are localized");
            var probe = npcs[7];
            foreach (var p in new[] { "worried_exam", "failed_exam", "fight", "lonely", "left_out", "burned_out" })
            {
                NpcLifeSystem.SetProblem(life, probe, p, 1);
                string line = NpcLifeSystem.NarrativeOf(life, probe);
                Check(line.Length > 0 && !line.Contains("game.") && !line.Contains("{"), "narrative for problem " + p);
            }
            NpcLifeSystem.ClearProblem(probe);

            // ฟีด: เรื่องของคนไกลตัวไม่ขึ้น เรื่องของเพื่อนร่วมห้องขึ้น
            var far = npcs.First(x => x.room != life.world.playerRoom && !(PeopleSystem.FindStudentRelation(life, x.id)?.known ?? false));
            var mate = npcs.First(x => x.room == life.world.playerRoom);
            int feed0 = life.feed.Count;
            TurnEngine.AddFeed(life, "Users", "game.soc.goal.study.started", "s:" + far.id);
            Check(life.feed.Count == feed0, "distant NPC news stays out of the feed");
            TurnEngine.AddFeed(life, "Users", "game.soc.goal.study.started", "s:" + mate.id);
            Check(life.feed.Count == feed0 + 1 && life.feed[life.feed.Count - 1].prio == TurnEngine.FeedTierKnown, "classmate news enters the feed as known tier");

            // คำชวน: ปฏิเสธคนรู้จักแล้วสนิทลด 1 · ติวให้แล้วได้ความนับถือและใช้พลังงาน
            var rel = PeopleSystem.FindOrCreateStudentRelation(life, mate);
            rel.known = true; rel.close = 50; rel.respect = 40;
            life.social.pendingInvites.Clear();
            life.social.pendingInvites.Add(new NpcInvite { kind = "chat", studentId = mate.id, reason = "known", turn = life.clock.Turn });
            NpcInviteSystem.Decline(life, NpcInviteSystem.Current(life));
            Check(rel.close == 50 - NpcInviteSystem.DeclineClosePenalty && !NpcInviteSystem.HasPending(life), "declining an invite costs a little closeness");
            life.player.energy = 40;
            life.social.pendingInvites.Add(new NpcInvite { kind = "tutor", studentId = mate.id, arg = 0, reason = "known", turn = life.clock.Turn });
            int resp0 = rel.respect, energy0 = life.player.energy;
            var res = NpcInviteSystem.Accept(life, NpcInviteSystem.Current(life));
            Check(res.Ok && rel.respect > resp0 && life.player.energy == energy0 - GameCatalog.TutorMainEnergyCost && res.Headline.Length > 0 && !res.Headline.Contains("game."),
                "accepting a tutor invite spends energy and earns respect");
            life.player.energy = 0;
            life.social.pendingInvites.Add(new NpcInvite { kind = "help", studentId = mate.id, reason = "known", turn = life.clock.Turn });
            Check(NpcInviteSystem.BlockReason(life, NpcInviteSystem.Current(life)) != null, "invite cannot be accepted without energy");
            life.social.pendingInvites.Clear();

            // สร้างคำชวนจริงหลายเทิร์น: ไม่จำกัดจำนวน แต่คนชวนไม่ซ้ำกันและไม่ใช่ผู้เล่น
            var rng = new System.Random(5);
            int made = 0;
            for (int i = 0; i < 40; i++)
            {
                NpcInviteSystem.Generate(life, rng);
                Check(life.social.pendingInvites.Select(v => v.studentId).Distinct().Count() == life.social.pendingInvites.Count
                    && life.social.pendingInvites.All(v => v.studentId != myId), "one invite per person per turn, never from the player");
                made += life.social.pendingInvites.Count;
                foreach (var v in life.social.pendingInvites) life.world.students[v.studentId].lastInviteTurn = -99;
            }
            Check(made > 5, "invites are generated");
            var gp = life.social.gossipPool;
            Check(gp.Count > 0 && gp.All(g => !NpcLifeSystem.GossipText(life, g).Contains("game.")), "gossip lines are localized");

            // เซฟบีบอัด gzip: อ่านกลับได้ตรงทุกตัวอักษร และเซฟเก่าแบบข้อความยังอ่านได้
            string dir = Path.Combine(Path.GetTempPath(), "cc-savecheck");
            Directory.CreateDirectory(dir);
            string sample = "{\"name\":\"ภูมิ ศรีสวัสดิ์\",\"list\":[" + string.Join(",", Enumerable.Range(0, 2000)) + "]}";
            string gzPath = Path.Combine(dir, "gz.json"), oldPath = Path.Combine(dir, "old.json");
            SaveSlots.WriteAtomicCompressed(gzPath, sample);
            File.WriteAllText(oldPath, sample);
            Check(SaveSlots.ReadSaveText(gzPath) == sample && new FileInfo(gzPath).Length < sample.Length / 2 && !File.Exists(gzPath + ".tmp"),
                "compressed save round-trips and is smaller");
            Check(SaveSlots.ReadSaveText(oldPath) == sample, "old plain-text saves still load");
            Directory.Delete(dir, true);
        }

        /// <summary>คีย์ข้อความของระบบการเรียน v4.5 สร้างจากนิยามจริงในโค้ด (โครงงาน 5 สาย งานแก้ รอบซ่อมจบ และเหตุการณ์ในห้องเรียน)</summary>
        static IEnumerable<string> StudyV45Keys()
        {
            var keys = new List<string>
            {
                "game.study.src.mastery", "game.study.src.mbti", "game.study.src.peer",
                "game.study.filter.all", "game.study.filter.remedial", "game.study.filter.homework", "game.study.filter.project",
                "game.study.tasks.filter_empty", "game.feed.class.learned", "game.study.quiz.guide_hint", "game.study.note.qa", "game.study.note.qa_why",
                "game.study.remedial.teacher", "game.study.remedial.teacher.locked",
                "game.study.remedial.tutor", "game.study.remedial.need_quiz", "game.study.remedial.ms_wait",
                "game.study.remedial.quiz_wait", "game.study.remedial.ms_step", "game.study.remedial.quiz_fail", "game.study.remedial.activity_done",
                "game.study.remedial.teacher_no", "game.study.remedial.no_money", "game.study.remedial.quiz_title",
                "game.study.remedial.quiz_next", "game.study.remedial.quiz_submit",
                "game.feed.task.activity_fixed", "game.feed.task.remedial_quiz_fail", "game.feed.task.remedial_teacher_help",
                "game.clearance.banner", "game.clearance.title", "game.clearance.sub", "game.clearance.desc3", "game.clearance.desc6",
                "game.clearance.item.activity", "game.clearance.fix", "game.clearance.go", "game.clearance.giveup",
                "game.clearance.giveup_confirm3", "game.clearance.giveup_confirm6",
                "game.feed.clearance.start", "game.feed.clearance.passed", "game.feed.clearance.repeat", "game.feed.clearance.no_diploma",
                "game.cev.kicker", "game.cev.kicker_seq", "game.cev.decide", "game.cev.continue", "game.cev.sum_hint",
                "game.cev.teacher_generic", "game.cev.mate_generic", "game.cev.res.good", "game.cev.res.mixed",
                "game.cev.hl.class", "game.cev.hl.hw", "game.cev.hl.mastery", "game.cev.hl.guide", "game.cev.hl.gained", "game.cev.hl.teacher",
                "game.cev.hl.mate_close", "game.cev.hl.mate_respect", "game.cev.hl.rep", "game.cev.hl.happiness", "game.cev.hl.fatigue",
                "game.cev.hl.conduct", "game.cev.hl.money", "game.cev.hl.tutor",
                "game.feed.cev.good", "game.feed.cev.bad", "game.feed.cev.mixed",
                "game.cev.pop_quiz.caught", "game.cev.group_crisis.messy", "game.cev.debate.clash",
            };
            foreach (string skill in GameCatalog.Skills) keys.Add("game.cev.skill." + skill);
            foreach (string cat in new[] { "lab", "lang", "social", "studio", "pe" })
            {
                foreach (string stage in new[] { StudyPlan.StageFrame, StudyPlan.StageBuild, StudyPlan.StagePresent })
                {
                    keys.Add("game.study.proj." + cat + "." + stage + ".title");
                    keys.Add("game.study.proj." + cat + "." + stage + ".desc");
                }
                foreach (string app in new[] { StudyPlan.ApproachThorough, StudyPlan.ApproachResource, StudyPlan.ApproachRush })
                {
                    keys.Add("game.study.proj.opt.build." + cat + "." + app);
                    keys.Add("game.study.proj.opt.build." + cat + "." + app + ".desc");
                }
            }
            foreach (string stage in new[] { StudyPlan.StageFrame, StudyPlan.StagePresent })
                foreach (string app in new[] { StudyPlan.ApproachThorough, StudyPlan.ApproachResource, StudyPlan.ApproachRush })
                {
                    keys.Add("game.study.proj.opt." + stage + "." + app);
                    keys.Add("game.study.proj.opt." + stage + "." + app + ".desc");
                }
            foreach (string kind in new[] { StudyPlan.RemZero, StudyPlan.RemIncomplete, StudyPlan.RemMs, StudyPlan.RemActivity })
            {
                keys.Add("game.study.task.remedial." + kind);
                keys.Add("game.study.task.remedial_reward." + kind);
                keys.Add("game.study.remedial.how." + kind);
                keys.Add("game.study.remedial.self." + kind);
                if (kind == "ms") keys.Add("game.study.remedial.self." + kind + ".desc");
                if (kind != StudyPlan.RemActivity) keys.Add("game.clearance.item." + kind);
            }
            var events = new[] { ClassroomEventSystem.ColdCall, ClassroomEventSystem.PopQuiz, ClassroomEventSystem.GroupCrisis,
                ClassroomEventSystem.DrowsyNote, ClassroomEventSystem.Debate };
            var defs = events.Select(id => ClassroomEventSystem.DefOf(new PendingClassEvent { eventId = id }))
                .Concat(Enumerable.Range(1, 3).Select(st => ClassroomEventSystem.DefOf(new PendingClassEvent { eventId = ClassroomEventSystem.SeqRival, seqStage = st })));
            foreach (var d in defs)
            {
                keys.Add(d.LocBase + ".title");
                keys.Add(d.LocBase + ".desc");
                foreach (string o in d.Options) { keys.Add(d.LocBase + ".opt." + o); keys.Add(d.LocBase + ".opt." + o + ".desc"); }
                foreach (string sl in d.Sliders) { keys.Add(d.LocBase + ".s." + sl); keys.Add(d.LocBase + ".s." + sl + ".desc"); }
            }
            foreach (string r in new[] { "self.ok", "self.fail", "mate.ok", "mate.fail", "joke.ok", "joke.fail" }) keys.Add("game.cev.cold_call." + r);
            foreach (string r in new[] { "notes.ok", "chat.ok", "chat.fail", "wash.ok" }) keys.Add("game.cev.drowsy_note." + r);
            foreach (string r in new[] { "1.duel", "1.swap", "1.decline", "2.warn", "2.exploit", "2.snack", "3.win", "3.lose", "3.win_friends", "3.lose_friends" })
                keys.Add("game.cev.seq_rival." + r);
            return keys;
        }

        static void CheckDualEnergyAndStudy(Action<bool, string> Check, string locDir)
        {
            var c = Sample();
            c.traits = new List<string> { "diligent", "nerd", "sporty" };
            var s = WorldGenerator.Generate(c, 4242);
            WorldGenerator.Place(s, 1);

            // 1. ตารางคาบเรียนรายวัน (จ.6 / พ.6 / ศ.5), เกณฑ์ขาดเรียน 20% ติด มส และคะแนนเปิดเทอมไม่เฟ้อ (เริ่ม 0/100)
            Check(StudyPlan.ClassesTodayCount(0) == 6 && StudyPlan.ClassesTodayCount(1) == 6 && StudyPlan.ClassesTodayCount(2) == 5,
                "daily class counts 6 Mon, 6 Wed, 5 Fri");
            Check(StudyPlan.MaxSkipsOf(0) == 12 && StudyPlan.MaxSkipsOf(3) == 8 && StudyPlan.MaxSkipsOf(6) == 4,
                "20% skip limits: core 12/60, social 8/40, minor 4/20");
            int strongCount = s.study.aptitude.Count(x => x > 0);
            Check(strongCount >= 1 && strongCount <= SubjectAptitude.MaxInitialStrong,
                "character initial aptitude algorithm assigns 1..3 strong subjects (" + strongCount + ")");
            Check(StudyPlan.AverageTermScore(s) == 0 && StudyPlan.AverageMastery(s) <= 58 && StudyPlan.AverageMastery(s) >= 34,
                "term 1 starts at 0/100 accumulated score and modest non-inflated mastery");

            // 2. แหล่งกำเนิดพลังงานหลัก (⚡) แยกจากพลังงานการเรียน (📘) และลดแต้ม 📘 ในวิชาที่ถนัด
            Check(s.player.energy == GameCatalog.EnergyByDay[0] + GameCatalog.SportyEnergy, "sporty trait boosts main energy");
            var b0 = StudyPlan.Breakdown(s);
            Check(b0.TraitDelta == GameCatalog.StudyTraitStrongStep + GameCatalog.StudyTraitStep &&
                  b0.TotalMax == GameCatalog.BaseStudyEnergy + b0.TraitDelta + b0.MasteryDelta + b0.MbtiDelta + b0.SeatDelta + b0.PeerDelta,
                "study traits (diligent +3, nerd +2) and v4.5 sources add up to study energy max");
            Check(GameCatalog.BaseStudyEnergy - StudyPlan.ClassesTodayCount(0) * 2 >= GameCatalog.HomeworkStudyCost,
                "v4.5 base study energy leaves room for one homework after 6 normal classes");
            Check(StudyPlan.MbtiStudyDelta(new CharacterData { mbti = "INTJ" }) == 2 && StudyPlan.MbtiStudyDelta(new CharacterData { mbti = "ESFP" }) == 0,
                "MBTI planner (J) and analyst (N/T) add up to +2 study energy");
            var savedMastery = s.study.understanding.ToArray();
            int savedStudy = s.player.study;
            s.study.understanding = Enumerable.Repeat(90, GameCatalog.Subjects.Length).ToArray();
            s.player.study = 90;
            Check(StudyPlan.MasteryStudyDelta(s) == 6, "top mastery grants the +6 smart-student study bonus");
            s.study.understanding = Enumerable.Repeat(40, GameCatalog.Subjects.Length).ToArray();
            s.player.study = 40;
            Check(StudyPlan.MasteryStudyDelta(s) == 0, "weak mastery grants no study bonus");
            s.study.understanding = savedMastery;
            s.player.study = savedStudy;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                var probe = new StudyTask { kind = StudyPlan.KindHomework, subject = i, costStudy = GameCatalog.HomeworkStudyCost, costMain = GameCatalog.HomeworkMainCost };
                int expect = s.study.aptitude[i] >= 2 ? 1 : s.study.aptitude[i] >= 1 ? 2 : 3;
                Check(StudyPlan.EffectiveTaskStudyCost(s, probe) == expect, "homework study cost 3 / strong 2 / top 1 for subject " + i);
            }
            b0 = StudyPlan.Breakdown(s);
            int expectedUsed = 0;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                if (StudyPlan.HasClassOnDay(i, 0))
                    expectedUsed += StudyPlan.EffectiveStanceStudyCost(s.study, i, StudyPlan.Normal);
            Check(b0.StancesUsed == expectedUsed && b0.Available == b0.TotalMax - expectedUsed,
                "monday 6 normal classes reflect aptitude study energy discounts");
            int strongSubj = Array.FindIndex(s.study.aptitude, x => x >= 1);
            Check(strongSubj >= 0 && StudyPlan.EffectiveStanceStudyCost(s.study, strongSubj, StudyPlan.Focus) == 3 &&
                  StudyPlan.EffectiveStanceStudyCost(s.study, strongSubj, StudyPlan.Normal) == 1,
                "strong aptitude reduces Focus (4->3) and Normal (2->1) study energy cost");
            Check(s.study.tasks.Count == 1 && StudyPlan.IsQuizHomework(s.study.tasks[0]), "starter core quiz homework spawned on day 1");

            s.player.happiness = 80;
            s.player.health = 80;
            s.player.fatigue = 0;
            Check(TurnEngine.BreakdownMainEnergy(s, 0).HealthDelta == GameCatalog.HighHealthEnergyBonus, "high health boosts main energy");
            Check(StudyPlan.Breakdown(s).HappinessDelta == GameCatalog.HighHappinessStudyBonus, "high happiness boosts study energy");

            int mainAtHighHap = TurnEngine.EnergyMax(s, 0);
            s.player.happiness = 15;
            Check(TurnEngine.EnergyMax(s, 0) == mainAtHighHap, "low happiness does not directly cut main energy");
            Check(StudyPlan.Breakdown(s).HappinessDelta == -GameCatalog.CritHappinessStudyPenalty, "crit happiness cuts study energy");

            s.player.health = 15;
            Check(TurnEngine.BreakdownMainEnergy(s, 0).HealthDelta == -GameCatalog.CritHealthEnergyPenalty, "crit health cuts main energy");
            Check(StudyPlan.Breakdown(s).HealthDelta == -GameCatalog.CritHealthStudyPenalty, "crit health spills over to study energy");

            s.player.happiness = 60;
            s.player.health = 70;
            s.player.fatigue = 65;
            Check(StudyPlan.Breakdown(s).FatigueDelta == -GameCatalog.FatigueStudyWarnPenalty, "fatigue >= 55 cuts study energy");
            s.player.fatigue = 75;
            Check(TurnEngine.BreakdownMainEnergy(s, 0).FatigueDelta == -GameCatalog.FatigueMainEnergyPenalty, "fatigue cuts main energy");
            s.player.fatigue = 0;
            StudyPlan.RefreshStudyEnergy(s);

            // 3. โซนที่นั่ง ท่าทีรายวิชา วิชาที่ไม่มีเรียนวันนี้ไม่ให้โบนัสฟรี และป้องกันปั๊มแต้มจากฟุบหลับ
            Check(StudyPlan.TrySetSeatZone(s, StudyPlan.SeatFront, out _), "move to front seat");
            Check(StudyPlan.Breakdown(s).SeatDelta == GameCatalog.SeatFrontStudyBonus, "front seat adds study energy");
            Check(StudyPlan.TrySetStance(s, 0, StudyPlan.Focus, out _), "set thai to focus");
            Check(StudyPlan.SubjectTrend(s, 0) > 0, "focus stance gives upward trend");

            int energyBeforeOffdayNap = s.player.energy;
            Check(StudyPlan.TrySetStance(s, 6, StudyPlan.Nap, out _), "set wednesday-only arts to nap on monday");
            Check(s.player.energy == energyBeforeOffdayNap, "off-day subject does not grant rest energy on monday");

            int energyBeforeNap = s.player.energy;
            Check(StudyPlan.TrySetStance(s, 7, StudyPlan.Nap, out _), "set monday career class to nap");
            Check(s.player.energy == energyBeforeNap + 2, "scheduled nap stance grants +2 main energy");
            s.player.energy = 0;
            Check(!StudyPlan.TrySetStance(s, 7, StudyPlan.Normal, out string errKey) && errKey == "game.study.err.used_rest_bonus",
                "cannot revoke nap bonus after spending main energy");
            s.player.energy = s.player.energyMax;
            Check(StudyPlan.TrySetStance(s, 7, StudyPlan.Normal, out _), "can switch back when energy still unspent");

            // 4. มินิเกมการบ้าน v3 (ตัด 1 ข้อเฉพาะเข้าใจ >= 78%, ติวตัด 2 ข้อ, ตอบผิดความเข้าใจ -2 ไม่แจกแต้มเฟ้อ)
            var thBank = QuestionBank.Parse(File.ReadAllText(Path.Combine(locDir, "..", "Data", "placement_th.txt")));
            var hw = s.study.tasks[0];
            int hwSubj = hw.subject;
            s.study.understanding[hwSubj] = 80;
            var quiz1 = StudyPlan.DrawHomeworkQuiz(s, hw, thBank);
            Check(quiz1.Item != null && quiz1.EliminatedCount == 1 && !quiz1.Eliminated[quiz1.Item.Answer],
                "high mastery >= 78 eliminates 1 wrong choice (strict v3 rule)");
            s.study.tutorBuffWeek[hwSubj] = s.clock.week;
            var quizTut = StudyPlan.DrawHomeworkQuiz(s, hw, thBank);
            Check(quizTut.EliminatedCount == 2 && !quizTut.Eliminated[quizTut.Item.Answer],
                "active peer tutor buff eliminates 2 wrong choices");
            s.study.tutorBuffWeek[hwSubj] = 0;
            s.study.understanding[hwSubj] = 50;
            var quiz0 = StudyPlan.DrawHomeworkQuiz(s, hw, thBank);
            Check(quiz0.EliminatedCount == 0 && quiz0.Item.Text == quiz1.Item.Text,
                "same homework draws deterministic question with 0 eliminations at mastery 50");
            int hwBucketBefore = s.study.hwScoreX10[hwSubj];
            Check(StudyPlan.SubmitQuizHomework(s, hw.id, quiz0.Item.Answer, quiz0.Item.Answer, useMainEnergy: false).Ok,
                "submit correct quiz homework answer");
            Check(s.study.hwScoreX10[hwSubj] == hwBucketBefore + GameCatalog.HomeworkFullPointsX10 &&
                  s.study.understanding[hwSubj] == 53 && s.study.tasks.Count == 0,
                "correct quiz answer adds +6.0 to hw bucket (5x6=30 transparent v4) and +3 mastery");

            s.study.understanding[1] = 44;
            s.study.studyEnergySpent = 0;
            StudyPlan.RefreshStudyEnergy(s);
            var hwWrong = new StudyTask
            {
                id = s.study.nextTaskId++, kind = StudyPlan.KindHomework, subject = 1,
                step = 0, maxSteps = 1, dueWeek = 1, dueDay = 2, rewardScore = 6, costStudy = 4, costMain = 9,
            };
            s.study.tasks.Add(hwWrong);
            var qWrong = StudyPlan.DrawHomeworkQuiz(s, hwWrong, thBank);
            int wrongIdx = (qWrong.Item.Answer + 1) % 4;
            Check(StudyPlan.SubmitQuizHomework(s, hwWrong.id, wrongIdx, qWrong.Item.Answer, useMainEnergy: false).Ok,
                "submit wrong quiz homework answer");
            Check(s.study.understanding[1] == 42 && s.study.hwScoreX10[1] == GameCatalog.HomeworkWrongPointsX10 &&
                  s.study.tasks.Any(t => t.subject == 1 && t.kind == StudyPlan.KindRedo),
                "wrong quiz answer drops mastery -2, adds partial 2.0 hw credit, and spawns redo");
            s.study.tasks.Clear();

            // 5. มินิเกมโครงงาน v3: ล็อกทำได้สูงสุดวันละ 1 ขั้น + สรุปคะแนนลงหมวดโครงงาน (เต็ม 10) + โทษงานเผา (Rush >= 2)
            s.study.understanding[2] = 74;
            s.player.money = 200;
            var proj = new StudyTask
            {
                id = s.study.nextTaskId++, kind = StudyPlan.KindProject, subject = 2,
                step = 0, maxSteps = 3, dueWeek = 2, dueDay = 0, rewardScore = 10, costStudy = 4, costMain = 9,
            };
            s.study.tasks.Add(proj);
            var info1 = StudyPlan.GetProjectScenario(s, proj);
            int scn1 = info1.ScenarioId;
            Check(info1.Category == "lab" && info1.Stage == StudyPlan.StageFrame && info1.ResourceMainOnly && info1.ResourceMoneyCost == 0,
                "science project step 1 is the lab framing stage with a main-energy creative option");
            s.study.studyEnergySpent = 0;
            StudyPlan.RefreshStudyEnergy(s);
            Check(StudyPlan.SubmitProjectStep(s, proj.id, StudyPlan.ApproachThorough, useMainEnergy: false).Ok && proj.step == 1,
                "project step 1 thorough");
            var sameTurnRes = StudyPlan.SubmitProjectStep(s, proj.id, StudyPlan.ApproachResource, useMainEnergy: true);
            Check(!sameTurnRes.Ok && sameTurnRes.Key == "game.study.proj.wait_next_turn",
                "daily step lock prevents rushing multiple project steps in one turn");
            TurnEngine.Advance(s); // พุธ W1
            Check(s.feed.Any(f => f.key == "game.feed.class.learned") && s.study.studiedUnitGuides.Count > 0,
                "focus class logs what was learned into the feed and records unit guides");
            Check(s.feed.Count(f => f.key == "game.feed.class.learned" && f.week == 1 && f.day == 1) <= StudyPlan.MaxLearnedNotesPerDay,
                "learned notes are capped per day");
            var note = s.feed.Last(f => f.key == "game.feed.class.learned");
            string noteArg = note.args.Length > 1 ? note.args[1] : "";
            Check(noteArg.StartsWith("q:") && StudyPlan.NoteText(noteArg.Substring(2)).Length > 0 && s.study.notedQuestions.Contains(noteArg.Substring(2)),
                "learned note records a real question with its answer");
            Check(!StudyPlan.IsNoteWorthy(new CurriculumQuestionBank.Entry { Kind = CurriculumQuestionBank.KindMcq, Options = new[] { "a" },
                      Prompt = "เนื้อหาเรื่อง 'x' อยู่ในหน่วยการเรียนรู้ใด" }) &&
                  StudyPlan.IsNoteWorthy(new CurriculumQuestionBank.Entry { Kind = CurriculumQuestionBank.KindMcq, Options = new[] { "ค.ศ. 2025" },
                      Prompt = "ปี พ.ศ. 2568 ตรงกับปี ค.ศ. ใด" }),
                "notes skip 'which unit is this' template questions");
            var info2 = StudyPlan.GetProjectScenario(s, proj);
            int scn2 = info2.ScenarioId;
            Check(info2.Stage == StudyPlan.StageBuild && info2.ResourceMoneyCost == GameCatalog.ProjectResourceMoneyCost,
                "project step 2 is the build stage with a paid kit option");
            Check(StudyPlan.ProjectCategory(0) == "lang" && StudyPlan.ProjectCategory(3) == "social" && StudyPlan.ProjectCategory(5) == "pe" &&
                  StudyPlan.ProjectCategory(6) == "studio" && StudyPlan.ProjectCategory(7) == "studio",
                "five project categories follow subject nature");
            Check(scn1 != scn2, "project scenarios do not repeat across steps");
            int moneyBeforeProj = s.player.money;
            Check(StudyPlan.SubmitProjectStep(s, proj.id, StudyPlan.ApproachResource, useMainEnergy: true).Ok && proj.step == 2,
                "project step 2 resource on next turn");
            Check(s.player.money == moneyBeforeProj - GameCatalog.ProjectResourceMoneyCost, "resource approach spends money");
            TurnEngine.Advance(s); // ศุกร์ W1
            Check(StudyPlan.SubmitProjectStep(s, proj.id, StudyPlan.ApproachThorough, useMainEnergy: true).Ok && proj.waitingGrade,
                "project 3/3 enters waitingGrade until deadline turn");
            TurnEngine.Advance(s); // จันทร์ W2 (Deadline!)
            Check(!s.study.tasks.Any(t => t.id == proj.id) && StudyPlan.ProjScoreInt(s.study, 2) >= 8 &&
                  s.feed.Any(f => f.key == "game.feed.task.proj_graded"),
                "project score summarized into 10-pt project bucket on deadline turn");

            // โทษงานเผา (เลือก Rush >= 2 ขั้น -> ครูตีกลับได้แค่ 2/10)
            var rushProj = new StudyTask
            {
                id = s.study.nextTaskId++, kind = StudyPlan.KindProject, subject = 3,
                step = 2, maxSteps = 3, dueWeek = s.clock.week, dueDay = s.clock.day,
                quality = 4, rushCount = 2, waitingGrade = true,
            };
            s.study.tasks.Add(rushProj);
            StudyPlan.ResolveDueTasks(s);
            Check(StudyPlan.ProjScoreInt(s.study, 3) == 2 && s.feed.Any(f => f.key == "game.feed.task.proj_rush_backfire"),
                "rushing 2+ project steps triggers sloppy work backfire (2/10)");

            // 6. ระบบเพื่อน v3: กับดักคนชอบลอก (ความเข้าใจ -2, ปฏิเสธเมื่อ respect < 20) & ติวเลี้ยงขนม 35 บาท / สนิท 55+ ฟรี
            var mateRel = s.relations.First(r => r.student >= 0 && r.known);
            mateRel.close = 40;
            mateRel.respect = 45;
            var mate = s.world.students[mateRel.student];
            mate.study = 86;
            StudyPlan.TeacherOf(s, "thai").temper = "kind";
            var copyHw = new StudyTask
            {
                id = s.study.nextTaskId++, kind = StudyPlan.KindHomework, subject = 0,
                step = 0, maxSteps = 1, dueWeek = s.clock.week + 1, dueDay = 0, rewardScore = 4, costStudy = 5, costMain = 10,
            };
            s.study.tasks.Add(copyHw);
            s.player.energy = 30;
            int masteryBeforeCopy = s.study.understanding[0];
            var copyRes = StudyPlan.TryCopyHomework(s, mate.id, copyHw.id);
            Check(copyRes.Ok && s.study.understanding[0] == masteryBeforeCopy - 2 && s.study.copyTotalTerm == 1 && mateRel.respect < 45,
                "copying homework trades off mastery (-2) and friend respect");
            mateRel.respect = GameCatalog.CopyMinRespect - 1;
            Check(!StudyPlan.CanCopyHomeworkFrom(s, mate, out string refKey, out _) && refKey == "game.study.copy.refused_respect",
                "friend refuses copying when respect drops below 15");
            mateRel.respect = GameCatalog.CopyMinRespect;
            int closeBefore = mateRel.close;
            mateRel.close = GameCatalog.CopyMinClose;
            Check(StudyPlan.CanCopyHomeworkFrom(s, mate, out _, out int needClose) || needClose == GameCatalog.CopyStrictMinClose,
                "copy needs closeness 18 (34 for rule-keeping friends)");
            mateRel.close = closeBefore;

            // ติวแบบมีเงื่อนไขเลี้ยงขนม 35฿ เมื่อสนิท < 55 และฟรีเมื่อสนิท >= 55
            s.study.understanding[1] = 52;
            s.player.money = 100;
            s.player.energy = 30;
            s.study.studyEnergySpent = 0;
            StudyPlan.RefreshStudyEnergy(s);
            Check(StudyPlan.TutorMoneyCostOf(s, mate) == GameCatalog.TutorSnackMoneyCost, "acquaintance tutor requires snack money");
            var tutorRes = StudyPlan.TryTutorWithFriend(s, mate.id, 1);
            Check(tutorRes.Ok && s.player.money == 100 - GameCatalog.TutorSnackMoneyCost && StudyPlan.HasTutorBuff(s, 1) && s.study.understanding[1] >= 57,
                "peer tutoring deducts snack cost, boosts mastery, and activates tutor buff");
            // ติวซ้ำได้ แต่เพื่อนคนเดิมกับวิชาเดิมต้องรอ cooldown 2 รอบ (ผู้ออกแบบเลือก 2026-12-02)
            Check(!StudyPlan.CanTutorWithFriend(s, mate, 1, out string cdKey, out _) && cdKey == "game.study.tutor.cooldown"
                    && StudyPlan.TutorCooldownLeft(s, mate.id, 1) == GameCatalog.TutorCooldownTurns
                    && StudyPlan.TutorCooldownLeft(s, mate.id, 2) == 0,
                "same friend + same subject waits for the tutor cooldown; other subjects stay open");
            int cdWeek = s.clock.week, cdDay = s.clock.day, cdTurn = s.clock.Turn + GameCatalog.TutorCooldownTurns;
            s.clock.week = cdTurn / 3 + 1; s.clock.day = cdTurn % 3;
            Check(StudyPlan.TutorCooldownLeft(s, mate.id, 1) == 0, "tutor cooldown clears after 2 turns");
            s.clock.week = cdWeek; s.clock.day = cdDay;

            // สมดุลความสุข (2026-12-02): ได้น้อยลงเมื่อสูง เติมง่ายเมื่อต่ำ ยิ่งสูงยิ่งลดเร็ว โทษปล่อยปละไม่กดต่ำกว่าพื้น 15 ช่วงสอบกดดัน
            Check(TurnEngine.ScaledHappinessGain(60, 10) == 10 && TurnEngine.ScaledHappinessGain(75, 10) == 5
                    && TurnEngine.ScaledHappinessGain(90, 10) == 3 && TurnEngine.ScaledHappinessGain(20, 10) == 15,
                "happiness gains shrink when high and grow when low");
            Check(TurnEngine.HappinessDecayAt(40) == 1 && TurnEngine.HappinessDecayAt(70) == 4 && TurnEngine.HappinessDecayAt(85) == 7 && TurnEngine.HappinessDecayAt(95) == 10,
                "happiness decay grows with the level");
            int hapSaved = s.player.happiness;
            s.player.happiness = 17;
            TurnEngine.AddHappiness(s.player, -5, GameCatalog.PassiveHapDrainFloor);
            bool floorOk = s.player.happiness == GameCatalog.PassiveHapDrainFloor;
            TurnEngine.AddHappiness(s.player, -5);
            Check(floorOk && s.player.happiness == 10, "neglect penalties stop at the 15 floor; direct penalties do not");
            s.player.happiness = hapSaved;
            Check(TurnEngine.IsExamCrunchWeek(9) && TurnEngine.IsExamCrunchWeek(10) && !TurnEngine.IsExamCrunchWeek(11)
                    && TurnEngine.IsExamCrunchWeek(39) && TurnEngine.IsExamCrunchWeek(40) && !TurnEngine.IsExamCrunchWeek(1),
                "exam crunch weeks are the week before and the week of each exam");
            mateRel.close = 60;
            Check(StudyPlan.TutorMoneyCostOf(s, mate) == 0, "close friend (42+) tutors for free");

            // 7. ห้องสอบ 4 วิชาหลัก + สอบกลางภาค/ปลายภาค + สมุดพก 0/ร/มส + รีเซ็ตคะแนนเป็น 0/100 เมื่อขึ้นเทอม 2!
            Check(StudyPlan.GradeOfSubject(92, 13, 12, false) == "MS", ">20% skips yields MS regardless of high score");
            Check(StudyPlan.GradeOfSubject(88, 12, 12, false) == "4", "exactly 20% skips still earns numeric grade");
            Check(StudyPlan.GradeOfSubject(85, 2, 12, true) == "I", "incomplete project yields I (ร)");
            Check(StudyPlan.GradeOfSubject(49, 0, 12, false) == "0" && StudyPlan.GradeOfSubject(50, 0, 12, false) == "1",
                "score <= 49 yields grade 0 and 50 yields grade 1");

            var termGame = WorldGenerator.Generate(c, 9090);
            WorldGenerator.Place(termGame, GameCatalog.StemRoom);
            bool sawMidtermExam = false, sawFinalExam = false;
            while (termGame.clock.week <= GameCatalog.TermWeeks)
            {
                if (termGame.study.pendingExamKind == StudyPlan.ExamMidterm)
                {
                    sawMidtermExam = true;
                    var exSession = StudyPlan.DrawExamSession(termGame, thBank);
                    Check(exSession.Challenges.Count >= 12 && exSession.Challenges.Count <= 16 &&
                          exSession.FocusTokens >= GameCatalog.ExamFocusBaseTokens,
                        "midterm exam v4 draws 12..16 challenges across all 8 subjects with Focus tokens");
                }
                if (termGame.study.pendingExamKind == StudyPlan.ExamFinal)
                    sawFinalExam = true;

                if (termGame.clock.week == 19 && termGame.clock.day == 0)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        termGame.study.understanding[i] = 85;
                        termGame.study.classScoreX10[i] = 190;
                        termGame.study.hwScoreX10[i] = 280;
                        termGame.study.projScoreX10[i] = 90;
                        termGame.study.midtermScore[i] = 17;
                    }
                    // วิชาการงาน (7) ตั้งใจให้ตก 0 (< 50)
                    termGame.study.classScoreX10[7] = 60;
                    termGame.study.hwScoreX10[7] = 50;
                    termGame.study.projScoreX10[7] = 20;
                    termGame.study.midtermScore[7] = 5;
                    termGame.study.understanding[7] = 25;
                    // พละ (5) ขาดเกิน 20% (> 4) -> ติด มส
                    termGame.study.skips[5] = 5;
                    // ศิลปะ (6) ค้างส่งโครงงาน -> ติด ร
                    termGame.study.tasks.RemoveAll(t => t.kind == StudyPlan.KindProject);
                    termGame.study.tasks.Add(new StudyTask
                    {
                        id = termGame.study.nextTaskId++, kind = StudyPlan.KindProject, subject = 6,
                        step = 1, maxSteps = 3, dueWeek = 18, dueDay = 0, overdue = true,
                    });
                }
                TurnEngine.Advance(termGame);
            }
            Check(sawMidtermExam && sawFinalExam, "midterm (W10) and final (W20) exam sessions queued in semester");
            Check(termGame.study.reports.Count == 1 && termGame.study.unseenReportTerm == 1, "report card generated at end of week 20");
            var rep = termGame.study.reports[0];
            Check(rep.totalStudents == GameCatalog.RoomsPerGrade * GameCatalog.StudentsPerRoom && rep.top5.Count == 5,
                "report card ranks all 600 grade students and selects top 5 honor roll");
            Check(rep.grades[5] == "MS" && rep.grades[6] == "I" && rep.grades[7] == "0" && !rep.cleanRecord,
                "report card records MS, I (ร), and 0 accurately");
            Check(!rep.top5.Any(h => h.isPlayer), "student with 0/I/MS is excluded from top 5 honor roll");
            // ตรวจการรีเซ็ตคะแนนเก็บเป็น 0/100 เมื่อขึ้นเทอม 2!
            Check(StudyPlan.AverageTermScore(termGame) == 0 &&
                  termGame.study.midtermScore.All(x => x == 0) &&
                  termGame.study.finalScore.All(x => x == 0) &&
                  StudyPlan.AverageMastery(termGame) <= 56,
                "term 2 resets all 4 score buckets to 0/100 and resets mastery to fresh baseline");

            // 7b. v4.5 คิวงานแก้หมุนเวียน 0 / ร / มส / มผ ครบทุกวิชา
            rep.activityPass = false;
            StudyPlan.RefillRemedialQueue(termGame);
            Check(StudyPlan.OutstandingRemedials(termGame).Count == 4 &&
                  termGame.study.tasks.Count(t => t.isRemedial) == GameCatalog.RemedialQueueSize,
                "rolling remedial queue lists all 4 defects (0, I, MS, activity) and releases 3 at a time");
            var zeroTask = termGame.study.tasks.FirstOrDefault(t => t.isRemedial && StudyPlan.RemedialKindOf(termGame, t) == StudyPlan.RemZero);
            termGame.player.energy = 60;
            Check(zeroTask != null && StudyPlan.SubmitRemedialQuiz(termGame, zeroTask.id, 1, 2, useMainEnergy: true).Ok &&
                  rep.grades[7] == "1" && rep.remedialFixed[7],
                "passing the 2-question make-up quiz turns 0 into 1");
            Check(termGame.study.tasks.Count(t => t.isRemedial) == GameCatalog.RemedialQueueSize && termGame.study.tasks.Any(t => t.isActivityRemedial),
                "fixing one remedial pulls the next outstanding item (activity) into the queue");
            var msTask = termGame.study.tasks.First(t => t.isRemedial && StudyPlan.RemedialKindOf(termGame, t) == StudyPlan.RemMs);
            termGame.player.energy = 60;
            Check(StudyPlan.TryDoTask(termGame, msTask.id, false).Ok && msTask.step == 1 && rep.grades[5] == "MS",
                "MS make-up takes 2 sessions (1 of 2 done)");
            Check(!StudyPlan.TryDoTask(termGame, msTask.id, false).Ok, "only one MS make-up session per turn");
            TurnEngine.Advance(termGame);
            termGame.player.energy = 60;
            Check(StudyPlan.TryDoTask(termGame, msTask.id, false).Ok && rep.grades[5] == "1", "second MS session clears MS to grade 1");
            var iTask = termGame.study.tasks.First(t => t.isRemedial && StudyPlan.RemedialKindOf(termGame, t) == StudyPlan.RemIncomplete);
            termGame.player.energy = 60;
            Check(StudyPlan.TryDoTask(termGame, iTask.id, true).Ok &&
                  StudyPlan.GradeHalfPoints(rep.grades[6]) >= 2 && StudyPlan.GradeHalfPoints(rep.grades[6]) <= 6,
                "fixing I grades by the real term score (1 to 3)");
            var actTask = termGame.study.tasks.First(t => t.isActivityRemedial);
            termGame.player.energy = 60;
            Check(StudyPlan.TryDoTask(termGame, actTask.id, true).Ok && rep.activityPass && rep.cleanRecord &&
                  StudyPlan.OutstandingRemedials(termGame).Count == 0 && !termGame.study.tasks.Any(t => t.isRemedial),
                "volunteer make-up turns activity fail into pass and the report becomes clean");

            // 7c. เงื่อนไขจบ ม.3 / ม.6: ติดค้างแม้รายการเดียวยังไม่อนุมัติจบ
            var stageGame = WorldGenerator.Generate(c, 9092);
            WorldGenerator.Place(stageGame, 1);
            StudyPlan.Ensure(stageGame);
            var m3Rep = new TermReport
            {
                term = 6, termInYear = 2, grade = 3, scores = Enumerable.Repeat(70, 8).ToArray(),
                grades = new[] { "3", "0", "3", "3", "3", "3", "3", "3" }, halfCredits = GameCatalog.SubjectHalfCredits.ToArray(),
                remedialFixed = new bool[8], activityPass = true,
            };
            stageGame.study.reports.Add(m3Rep);
            Check(GradePromotionSystem.TryBeginClearance(stageGame, m3Rep) && stageGame.study.clearance.active && !stageGame.study.pendingPromotion.active,
                "M.3 completion is withheld while a 0 remains");
            var clTask = stageGame.study.tasks.First(t => t.isRemedial);
            stageGame.player.energy = 60;
            Check(StudyPlan.SubmitRemedialQuiz(stageGame, clTask.id, 2, 2, useMainEnergy: true).Ok && !stageGame.study.clearance.active &&
                  stageGame.study.pendingPromotion.active && stageGame.study.pendingPromotion.isM4Streaming,
                "clearing the last item approves M.3 completion and opens M.4 streaming");
            var m6Rep = new TermReport
            {
                term = 12, termInYear = 2, grade = 6, scores = Enumerable.Repeat(70, 8).ToArray(),
                grades = new[] { "MS", "3", "3", "3", "3", "3", "3", "3" }, halfCredits = GameCatalog.SubjectHalfCredits.ToArray(),
                remedialFixed = new bool[8], activityPass = true,
            };
            stageGame.study.reports.Add(m6Rep);
            Check(GradePromotionSystem.TryBeginClearance(stageGame, m6Rep), "M.6 diploma withheld with an outstanding MS");
            stageGame.clock.week += GameCatalog.ClearanceWindowTurns;
            GradePromotionSystem.ResolveClearanceDeadline(stageGame);
            Check(!stageGame.study.clearance.active && stageGame.study.repeatedGrades.Contains(6) && !stageGame.study.graduated &&
                  stageGame.feed.Any(f => f.key == "game.feed.clearance.no_diploma"),
                "missing the clearance window means no M.6 diploma");

            // 7d. เหตุการณ์ในห้องเรียนแบบโต้ตอบ 5 สถานการณ์ + คูลดาวน์
            var evGame = WorldGenerator.Generate(c, 9093);
            WorldGenerator.Place(evGame, 1);
            StudyPlan.Ensure(evGame);
            bool rolled = false;
            for (int k = 0; k < 40 && !rolled; k++)
            {
                rolled = ClassroomEventSystem.TryRoll(evGame);
                if (!rolled) TurnEngine.Advance(evGame);
            }
            Check(rolled && ClassroomEventSystem.Pending(evGame) != null, "a classroom event rolls within 40 turns");
            var evDef = ClassroomEventSystem.DefOf(ClassroomEventSystem.Pending(evGame));
            var outc = evDef.IsSlider
                ? ClassroomEventSystem.ResolveSliders(evGame, ClassroomEventSystem.DefaultSliders(evDef))
                : ClassroomEventSystem.ResolveChoice(evGame, evDef.Options[0]);
            Check(outc != null && outc.Headline.Length > 0 && ClassroomEventSystem.Pending(evGame) == null &&
                  evGame.study.classEventCooldownUntil > evGame.clock.Turn + 1,
                "resolving an event applies effects, clears it and starts the cooldown");
            Check(!ClassroomEventSystem.TryRoll(evGame) || evGame.study.classSequence.active, "cooldown blocks an immediate second standard event");
            evGame.study.classSequence.active = false;
            int mateForEv = StudyPlan.SeatmateRelation(evGame)?.student ?? -1;
            foreach (string id in new[] { ClassroomEventSystem.ColdCall, ClassroomEventSystem.PopQuiz, ClassroomEventSystem.GroupCrisis,
                ClassroomEventSystem.DrowsyNote, ClassroomEventSystem.Debate })
            {
                evGame.study.classEvent = new PendingClassEvent { active = true, eventId = id, subject = 0, mateId = mateForEv, turnKey = evGame.clock.Turn + 1 };
                var d = ClassroomEventSystem.DefOf(evGame.study.classEvent);
                var o2 = d.IsSlider ? ClassroomEventSystem.ResolveSliders(evGame, new[] { 100, 0, 0 }) : ClassroomEventSystem.ResolveChoice(evGame, d.Options[0]);
                Check(o2 != null && o2.Headline.StartsWith("game.cev.") && ClassroomEventSystem.Pending(evGame) == null &&
                      o2.Highlights.Count >= 1 && o2.Highlights.Count <= ClassroomEventSystem.MaxHighlights,
                    "classroom event resolves with 1 to 3 highlights: " + id);
            }
            var popDef = ClassroomEventSystem.DefOf(new PendingClassEvent { eventId = ClassroomEventSystem.PopQuiz });
            Check(ClassroomEventSystem.NormalizeSliders(popDef, new[] { 70, 70, 70 }).Sum() == 100 &&
                  ClassroomEventSystem.DefaultSliders(popDef).Sum() == 100,
                "3-way sliders always split to a total of 100%");
            evGame.study.classEvent = new PendingClassEvent { active = true, eventId = ClassroomEventSystem.DrowsyNote, subject = 1, mateId = mateForEv, turnKey = evGame.clock.Turn + 1 };
            int feedBefore = evGame.feed.Count;
            TurnEngine.Advance(evGame);
            Check(ClassroomEventSystem.Pending(evGame) == null && evGame.feed.Skip(feedBefore).Any(f => f.key.StartsWith("game.feed.cev.")),
                "advancing without the card auto-resolves a pending classroom event");

            // ผู้เล่นที่ได้คะแนน 4 หมวดเต็มเกณฑ์ยอดเยี่ยมติดเกียรตินิยม Top 5 ได้จริง
            // ต้องผ่านกิจกรรมชุมนุมด้วย (เช็กชื่อครบเกณฑ์) เกรด 4.00 อย่างเดียวไม่พอ
            TermReport AceReport(bool passClub)
            {
                var aceGame = WorldGenerator.Generate(c, 9091);
                WorldGenerator.Place(aceGame, 1);
                StudyPlan.Ensure(aceGame);
                aceGame.study.tasks.Clear();
                for (int i = 0; i < 8; i++)
                {
                    aceGame.study.classScoreX10[i] = 200;
                    aceGame.study.hwScoreX10[i] = 290;
                    aceGame.study.projScoreX10[i] = 100;
                    aceGame.study.midtermScore[i] = 19;
                    aceGame.study.finalScore[i] = 19;
                }
                ClubSystem.AssignTimeoutCentralClub(aceGame);
                aceGame.clubs.attendedCount = GameCatalog.ClubPassMinSessions - (passClub ? 0 : 1);
                return StudyPlan.CompleteTermAndGenerateReport(aceGame, 1);
            }
            var aceRep = AceReport(passClub: true);
            Check(aceRep.cleanRecord && aceRep.gpaX100 == 400 && aceRep.top5.Any(h => h.isPlayer),
                "clean 4.00 top scorer earns Top 5 Honor Roll placement");
            var aceNoClub = AceReport(passClub: false);
            Check(aceNoClub.gpaX100 == 400 && !aceNoClub.cleanRecord && !aceNoClub.top5.Any(h => h.isPlayer),
                "4.00 without passing club attendance stays off the Honor Roll");

            // 8. แปลงเซฟเก่ารุ่น focus + acts เป็น stances อัตโนมัติ
            var legacy = WorldGenerator.Generate(Sample(), 77);
            WorldGenerator.Place(legacy, 1);
            legacy.study.stances = new string[0];
            legacy.study.focus = new[] { 4, 2, 1, 2, 2, 2, 2, 2 };
            legacy.study.acts = new[] { "none", "none", "talk", "nap", "skip", "none", "none", "none" };
            StudyPlan.Ensure(legacy);
            Check(legacy.study.stances[0] == StudyPlan.Focus &&
                  legacy.study.stances[1] == StudyPlan.Normal &&
                  legacy.study.stances[2] == StudyPlan.Chat &&
                  legacy.study.stances[3] == StudyPlan.Nap &&
                  legacy.study.stances[4] == StudyPlan.Skip, "legacy save stances migrated");

            // 5. สเกลพลังงาน PeopleSystem ใหม่ โควตาทักคนแปลกหน้าฟรี และคะแนนตั้งต้นตามความถนัด
            var fresh = WorldGenerator.Generate(Sample(), 5150);
            WorldGenerator.Place(fresh, 1);
            Check(PeopleSystem.ActionCost(fresh, null, "talk") == 0, "first stranger greet is free");
            fresh.player.freeGreetTurn = fresh.clock.Turn + 1;
            fresh.player.freeGreetsUsed = GameCatalog.FreeGreetsPerTurn;
            Check(PeopleSystem.ActionCost(fresh, null, "talk") == 4, "stranger greet costs 4 after free quota");
            var knownRel = fresh.relations.First(r => r.student >= 0 && r.known);
            Check(PeopleSystem.ActionCost(fresh, knownRel, "talk") == 5 &&
                  PeopleSystem.ActionCost(fresh, knownRel, "politics") == 8 &&
                  PeopleSystem.ActionCost(fresh, knownRel, "hangout") == 12, "scaled student interaction costs");

            var nerdChar = Sample();
            nerdChar.traits = new List<string> { "nerd", "diligent", "good_memory" };
            var lazyChar = Sample();
            lazyChar.traits = new List<string> { "lazy", "procrastinator", "short_focus" };
            var nerdState = WorldGenerator.Generate(nerdChar, 808);
            var lazyState = WorldGenerator.Generate(lazyChar, 808);
            WorldGenerator.Place(nerdState, 2);
            WorldGenerator.Place(lazyState, 10);
            Check(nerdState.player.study > lazyState.player.study + 5, "aptitude differentiates random placement starting study");

            // 9. การปฏิรูปหลักสูตร v4 (M.1-M.6 Curriculum, 100+ ข้อ/วิชา/ชั้น, ครูสงสัย, คลินิก/ใบ้ข้อสอบ/ผัดส่ง, Pre-Study, เลื่อนชั้นเทอม 2 & M.4)
            Check(CurriculumCatalog.AllUnits.Count >= 600, "curriculum_units loaded >= 600 units (" + CurriculumCatalog.AllUnits.Count + ")");
            for (int g = 1; g <= GameCatalog.Grades; g++)
            {
                var qb = CurriculumQuestionBank.ForGrade(g);
                foreach (string subj in GameCatalog.Subjects)
                    Check(qb.BySubject.TryGetValue(subj, out var list) && list.Count >= 40,
                        $"M.{g} {subj} question bank >= 40 real items");
            }
            Check(CurriculumCatalog.TotalHalfCredits(1, CurriculumCatalog.TrackRegular) == 22, "M.1-M.3 regular has 11.0 credits (22 half-credits)");
            Check(CurriculumCatalog.HalfCreditsOf(4, CurriculumCatalog.TrackSciMath, 2) == 9, "M.4 sci_math science has 4.5 credits");
            Check(CurriculumCatalog.HalfCreditsOf(4, CurriculumCatalog.TrackArtsLangZh, 4) == 7, "M.4 arts_lang_zh foreign lang has 3.5 credits");

            // ครูสงสัยเมื่อสอบวัดระดับวิชาที่ถนัดได้คะแนนน้อย และคลายสงสัยได้เมื่อพิสูจน์ตัวเอง
            var doubtChar = Sample();
            doubtChar.traits = new List<string> { "nerd", "theorist", "quick_witted" };
            var doubtState = WorldGenerator.Generate(doubtChar, 6161);
            doubtState.placement.method = "quiz";
            doubtState.placement.subjects = GameCatalog.QuizSubjects
                .Select(q => q == "math" ? 0 : q == "science" ? 1 : 3).ToArray(); // math=0/3, science=1/3
            WorldGenerator.Place(doubtState, 2);
            int mathDoubt = doubtState.study.teacherDoubt[1];
            Check(doubtState.study.aptitude[1] >= 1 && mathDoubt == 2, "0/3 on placement in aptitude subject triggers strong teacher doubt");
            doubtState.study.understanding[1] = 72;
            StudyPlan.CheckClearTeacherDoubt(doubtState, 1);
            Check(doubtState.study.teacherDoubt[1] == 0 && doubtState.feed.Any(f => f.key == "game.feed.teacher.doubt_cleared"),
                "proving mastery >= 70 clears teacher doubt");

            // ปฏิสัมพันธ์ครู: คลินิกฟรี (Bond Lv.2), ใบ้ข้อสอบ & ผัดส่ง (Bond Lv.3)
            var mathTeacher = StudyPlan.TeacherOf(doubtState, "math");
            var mRel = PeopleSystem.FindOrCreateTeacherRelation(doubtState, mathTeacher);
            mRel.known = true;
            mRel.close = 70;
            mRel.trust = 65;
            mRel.respect = 60;
            mRel.talkDays = GameCatalog.TeacherDaysFavored;
            Check(StudyPlan.TeacherBondLevel(mRel) >= 3, "frequent talks and trust reach teacher bond Lv.3+");
            doubtState.player.energy = 30;
            int uBeforeClinic = doubtState.study.understanding[1];
            Check(StudyPlan.TryTeacherClinic(doubtState, 1).Ok && doubtState.study.understanding[1] > uBeforeClinic,
                "teacher clinic boosts mastery for free at bond Lv.2+");
            doubtState.clock.week = 9;
            Check(StudyPlan.TryAskTeacherExamHint(doubtState, 1).Ok && StudyPlan.HasTeacherExamHint(doubtState, 1),
                "teacher exam hint activates on review week W9 at bond Lv.3+");

            // อ่านเนื้อหาล่วงหน้า (Pre-Study)
            doubtState.clock.week = 1;
            doubtState.study.studyEnergySpent = 0;
            StudyPlan.RefreshStudyEnergy(doubtState);
            int uPre = doubtState.study.understanding[0];
            Check(StudyPlan.TryPreStudyUnit(doubtState, 0, useMainEnergy: false).Ok && doubtState.study.understanding[0] == uPre + 4,
                "pre-studying next curriculum unit grants +4 mastery and pre-study buff");

            // เลื่อนชั้นสิ้นเทอม 2 (EP/STEM opt-down & replacement + M.3->M.4 streaming)
            var promoGame = WorldGenerator.Generate(c, 7070);
            WorldGenerator.Place(promoGame, GameCatalog.EpRoom);
            StudyPlan.Ensure(promoGame);
            for (int i = 0; i < 8; i++)
            {
                promoGame.study.classScoreX10[i] = 180;
                promoGame.study.hwScoreX10[i] = 260;
                promoGame.study.projScoreX10[i] = 90;
                promoGame.study.midtermScore[i] = 16;
                promoGame.study.finalScore[i] = 16;
            }
            StudyPlan.CompleteTermAndGenerateReport(promoGame, 1);
            var rep2 = StudyPlan.CompleteTermAndGenerateReport(promoGame, 2);
            var oldTeachers = promoGame.MyRoom.subjectTeachers.ToArray();
            var prom = GradePromotionSystem.PrepareAnnualPromotion(promoGame, rep2);
            Check(prom != null && prom.active && prom.fromGrade == 1 && prom.toGrade == 2 && prom.canOptDown,
                "end of term 2 prepares annual promotion and lets EP student opt down");
            Check(GradePromotionSystem.ApplyPromotionDecision(promoGame, GradePromotionSystem.ChoiceRegular),
                "EP student can voluntarily opt down to regular room");
            Check(promoGame.MyRoom.grade == 2 && promoGame.MyRoom.kind == "regular" && promoGame.player.allowanceCut == 0,
                "opting down moves student to M.2 regular room and restores full allowance");
            var newRoom = promoGame.MyRoom;
            Check(newRoom.subjectTeachers.All(id => promoGame.world.teachers[id].grade == 2) && newRoom.subjectTeachers.Intersect(oldTeachers).Count() == 0
                    && GameCatalog.Subjects.All(sj => StudyPlan.TeacherOf(promoGame, sj).grade == 2),
                "promotion brings a new set of M.2 teachers");
            Check(newRoom.subjectTeachers.All(id => PeopleSystem.FindTeacherRelation(promoGame, id)?.known ?? false)
                    && oldTeachers.All(id => PeopleSystem.FindTeacherRelation(promoGame, id)?.known ?? false),
                "player knows the new teachers and still knows last year's teachers");
        }

        static int Placeholders(string s) => Regex.Matches(s, @"\{(\d+)\}").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value) + 1).DefaultIfEmpty(0).Max();

        static string Fingerprint(GameState s) => string.Join("|",
            s.world.playerRoom, s.world.actingPresidentId, s.world.mentorId,
            string.Join(",", s.world.students.Select(x => x.nickTh + x.group + x.wealth + x.party + x.liberty + x.friend)),
            string.Join(",", s.world.teachers.Select(t => t.firstTh + t.temper)),
            string.Join(",", s.world.parties.Select(p => p.leader + ":" + p.lastYearSeats)));
    }
}
