using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ชุดตรวจสอบระบบสถานที่ (Phase 1.1 + Phase 1.2: โซน 1, สภาพอาคาร, NPC ประจำสถานที่, กิจกรรมคู่, โน้ตลับ, ซ้อมแล็บ Portfolio, คลินิกครู/แนวข้อสอบ/ผ่อนผัน และ Localization 5 ภาษา)
    /// เมนู Class and Clan/Validate Places System
    /// </summary>
    public static class PlaceSystemChecks
    {
        static readonly string[] Languages = { "th", "en", "fil", "id", "zh-TW" };

        [MenuItem("Class and Clan/Validate Places System")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[PlaceSystemChecks] " + f);
            Debug.Log($"[PlaceSystemChecks] passed {passed}, failed {failures.Count}");
        }

        static GameState MakeTestState(string roomKind = "regular", int classroomCond = 80, int libraryCond = 60, bool withTeacher = true)
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ";
            c.lastName = "ศรีสวัสดิ์";
            c.nickname = "ภูมิ";
            c.gender = "male";
            c.lgbtq = "";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 6;
            c.groupPoints[4] = 4;
            c.school = School.SchoolSettings.CreateDefault();

            var s = new GameState
            {
                seed = 12345,
                character = c,
                placed = true,
            };
            s.player.studentId = 0;
            s.player.study = 50;
            s.player.happiness = 55;
            s.player.health = 75;
            s.player.recognition = 10;
            s.player.conduct = 80;
            s.player.money = 300;
            s.player.energy = 60;
            s.player.energyMax = 60;
            s.player.fatigue = 25;

            s.world.schoolName = "โรงเรียนทดสอบแห่งชาติ";
            s.world.playerRoom = 0;
            s.world.rooms.Add(new Room
            {
                id = 0,
                grade = 1,
                number = roomKind == "ep" ? 14 : roomKind == "stem" ? 15 : 1,
                kind = roomKind,
                homeroomTeacher = withTeacher ? 0 : -1,
            });

            // ผู้เล่น (id = 0) + เพื่อนร่วมห้องและเพื่อนเก่งสำหรับทดสอบ NPC Presence และ Co-op
            s.world.students.Add(new Student
            {
                id = 0, room = 0, grade = 1, gender = "male",
                firstTh = "ภูมิ", lastTh = "ศรีสวัสดิ์", nickTh = "ภูมิ",
                firstEn = "Phum", lastEn = "Srisawat", nickEn = "Phum",
                study = 50,
            });
            s.world.students.Add(new Student
            {
                id = 1, room = 0, grade = 1, gender = "female", group = 0,
                firstTh = "มีน", lastTh = "ใจใส", nickTh = "มีน",
                firstEn = "Meen", lastEn = "Jaisai", nickEn = "Meen",
                study = 82, aptitudes = new[] { 0, 1, 1, 0, 1, 0, 0, 0 },
            });
            s.world.students.Add(new Student
            {
                id = 2, room = 0, grade = 1, gender = "male", group = 2,
                firstTh = "กาย", lastTh = "สายลุย", nickTh = "กาย",
                firstEn = "Guy", lastEn = "Sailui", nickEn = "Guy",
                study = 62,
            });

            if (withTeacher)
            {
                s.world.teachers.Add(new Teacher
                {
                    id = 0, grade = 1, temper = "kind",
                    firstTh = "สมศรี", lastTh = "ใจดี",
                    firstEn = "Somsri", lastEn = "Jaidee",
                    subject = "math",
                });
                s.world.teachers.Add(new Teacher
                {
                    id = 1, grade = 1, temper = "strict",
                    firstTh = "วิทยา", lastTh = "เก่งวิทย์",
                    firstEn = "Wittaya", lastEn = "Kengwit",
                    subject = "science",
                });
            }

            s.world.buildings.Add(new Building { id = "classroom", condition = classroomCond });
            s.world.buildings.Add(new Building { id = "library", condition = libraryCond });

            StudyPlan.Ensure(s);
            for (int i = 0; i < s.study.understanding.Length; i++)
                s.study.understanding[i] = 45 + i * 3;
            StudyPlan.RefreshStudyEnergy(s, resetTurn: true);
            PlaceSystem.Ensure(s);
            return s;
        }

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg)
            {
                count++;
                if (!ok) failures.Add(msg);
            }

            // 1. ตรวจสอบนิยาม Catalog โซน 1 และสถานที่ทั้ง 4 จุด (ส่วนการอ่านในห้องสมุดอยู่ใน LibrarySystem และการทดลองอยู่ใน LabSystem)
            Check(PlaceCatalog.Zones.Length == 5, "Expected 5 school zones in PlaceCatalog");
            Check(PlaceCatalog.Places.Length >= 4, "Expected at least 4 places in Zone 1");
            int totalActions = 0;
            foreach (var p in PlaceCatalog.Places)
            {
                Check(PlaceCatalog.FindPlace(p.Id) == p, "FindPlace failed for " + p.Id);
                Check(p.Actions.Length > 0, "Place has no actions: " + p.Id);
                totalActions += p.Actions.Length;
                foreach (var a in p.Actions)
                    Check(PlaceCatalog.FindAction(a.Id) == a, "FindAction failed for " + a.Id);
            }
            Check(totalActions >= 13, "Expected at least 13 actions across Zone 1 (reading moved to LibrarySystem, experiments to LabSystem)");

            // 2. ตรวจสอบ Localization 5 ภาษาและห้ามมี middle dot ·
            foreach (string lang in Languages)
            {
                string path = Path.Combine(locDir, lang, "game.json");
                Check(File.Exists(path), "Missing game.json for " + lang);
                if (!File.Exists(path)) continue;
                var map = FlatJson.Parse(File.ReadAllText(path));
                foreach (var z in PlaceCatalog.Zones)
                {
                    Check(map.ContainsKey("game.place.zone." + z.Id), $"[{lang}] Missing zone key {z.Id}");
                    Check(map.ContainsKey("game.place.zone." + z.Id + ".sub"), $"[{lang}] Missing zone sub {z.Id}");
                }
                foreach (var p in PlaceCatalog.Places)
                {
                    Check(map.ContainsKey("game.place." + p.Id + ".title"), $"[{lang}] Missing place title {p.Id}");
                    Check(map.ContainsKey("game.place." + p.Id + ".desc"), $"[{lang}] Missing place desc {p.Id}");
                    foreach (var a in p.Actions)
                    {
                        Check(map.ContainsKey("game.place.act." + a.Id + ".title"), $"[{lang}] Missing act title {a.Id}");
                        Check(map.ContainsKey("game.place.act." + a.Id + ".short"), $"[{lang}] Missing act short {a.Id}");
                        Check(map.ContainsKey("game.place.act." + a.Id + ".desc"), $"[{lang}] Missing act desc {a.Id}");
                        Check(map.ContainsKey("game.place.act." + a.Id + ".gain"), $"[{lang}] Missing act gain {a.Id}");
                    }
                }
                foreach (var kv in map)
                {
                    if (kv.Key.StartsWith("game.place.", StringComparison.Ordinal) && kv.Value.Contains("\u00b7"))
                        failures.Add($"[{lang}] Middle dot found in {kv.Key}");
                }
            }

            // 3. ตรวจสอบเซฟเก่า (places == null) และ SafeMyRoom เมื่อไม่มีห้อง
            var legacy = MakeTestState();
            legacy.places = null;
            Check(PlaceSystem.Ensure(legacy) != null, "Ensure must recover null PlaceState");
            legacy.world.rooms.Clear();
            Check(PlaceSystem.SafeMyRoom(legacy) == null, "SafeMyRoom must return null safely when rooms empty");

            // 4. ตรวจสอบกิจกรรมเดี่ยว Phase 1.1 + สภาพอาคาร + โควตา
            var sGood = MakeTestState("regular", classroomCond: 88, libraryCond: 85);
            int beforeSubjGood = sGood.study.understanding[0];
            int beforeStudyEnergy = sGood.study.studyEnergy;
            int beforeCapacity = sGood.study.studyEnergyMax;
            int beforeMainEnergy = sGood.player.energy;
            var rGood = PlaceSystem.Run(sGood, PlaceCatalog.ActClassroomReview);
            Check(rGood.Ok, "classroom_review should succeed on fresh turn");
            Check(sGood.study.understanding[0] > beforeSubjGood, "classroom_review should raise weakest subject");
            Check(sGood.player.energy == beforeMainEnergy - 4, "classroom_review must spend 4 main energy");
            Check(sGood.study.studyEnergySpent == 2, "classroom_review must spend 2 study energy");
            Check(sGood.study.studyEnergy == beforeStudyEnergy - 2 + (sGood.study.studyEnergyMax - beforeCapacity),
                "remaining study energy must reflect both the charge and any change in capacity");

            var rDup = PlaceSystem.Run(sGood, PlaceCatalog.ActClassroomReview);
            Check(!rDup.Ok && rDup.ErrorKey == "game.place.err.turn_limit", "classroom_review must enforce 1/turn limit");

            var sCrit = MakeTestState("regular", classroomCond: 12);
            int beforeSubjCrit = sCrit.study.understanding[0];
            var rCrit = PlaceSystem.Run(sCrit, PlaceCatalog.ActClassroomReview);
            Check(rCrit.Ok && rCrit.NegativeNote, "critical classroom review should set NegativeNote");
            Check((sGood.study.understanding[0] - beforeSubjGood) > (sCrit.study.understanding[0] - beforeSubjCrit),
                "excellent classroom must yield stronger study gain than critical classroom");

            // 5. ตรวจสอบ PlaceNpcPresence (Deterministic, ไม่มีตัวผู้เล่นเอง, ครูประจำชั้นอยู่ในห้องพักครู)
            var sOcc = MakeTestState("stem");
            var classOcc1 = PlaceNpcPresence.GetOccupants(sOcc, PlaceCatalog.PlaceClassroom);
            var classOcc2 = PlaceNpcPresence.GetOccupants(sOcc, PlaceCatalog.PlaceClassroom);
            Check(classOcc1.Count == 2, "classroom should show 2 classmates in test state");
            Check(classOcc1.Select(o => o.Key).SequenceEqual(classOcc2.Select(o => o.Key)),
                "PlaceNpcPresence must be deterministic within the same turn");
            Check(!classOcc1.Any(o => o.IsStudent && o.Student.id == sOcc.player.studentId),
                "PlaceNpcPresence must never include the player");

            var teacherOcc = PlaceNpcPresence.GetOccupants(sOcc, PlaceCatalog.PlaceTeachersRoom);
            Check(teacherOcc.Any(o => o.IsTeacher && o.IsHomeroom && o.Teacher.id == 0),
                "teachers_room must include the player's homeroom teacher");

            // 6. ตรวจสอบ Phase 1.2: ติวคู่ห้องสมุด (ปลดล็อก tutorBuffWeek) + โน้ตลับใต้โต๊ะ (ความรัก & ปั่นประสาท)
            var sCoop = MakeTestState("regular");
            var meenOcc = PlaceNpcPresence.GetOccupants(sCoop, PlaceCatalog.PlaceLibrary).FirstOrDefault(o => o.IsStudent && o.Student.id == 1);
            Check(meenOcc != null, "smart student Meen should appear in library");
            var rLibTutor = PlaceSystem.Run(sCoop, PlaceCatalog.ActLibraryPeerTutor, meenOcc);
            Check(rLibTutor.Ok, "library_peer_tutor should succeed with Meen");
            // ติวในห้องกับติวส่วนตัวใช้กติกาเดียวกัน ต่างกันที่ค่าใช้จ่าย
            int tutored = Enumerable.Range(0, GameCatalog.Subjects.Length).First(i => sCoop.study.tutorBuffWeek[i] == sCoop.clock.week);
            Check(StudyPlan.TutorCooldownLeft(sCoop, 1, tutored) == GameCatalog.TutorCooldownTurns && StudyPlan.RoomTutorSubject(sCoop, meenOcc.Student) != tutored,
                "tutoring in a room starts the same rest period and moves on to another subject");
            foreach (string id in new[] { PlaceCatalog.ActClassroomTutor, PlaceCatalog.ActLibraryPeerTutor })
            {
                var def = PlaceCatalog.FindAction(id);
                Check(def.MainEnergyCost * 2 == GameCatalog.TutorMainEnergyCost && def.StudyEnergyCost * 2 == GameCatalog.TutorStudyEnergyCost && def.MoneyCost == 0, id + " costs about half of private tutoring");
            }
            var sSame = MakeTestState("regular");
            sSame.study.understanding[2] = 40;
            int expect = StudyPlan.FriendTutorGain(sSame, sSame.world.students[1], 2), had = sSame.study.understanding[2];
            Check(StudyPlan.ApplyFriendTutor(sSame, sSame.world.students[1], 2) == expect && sSame.study.understanding[2] - had == expect, "one gain formula for every place");
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                StudyPlan.MarkFriendTutored(sSame, PeopleSystem.FindOrCreateStudentRelation(sSame, sSame.world.students[1]), i);
            Check(StudyPlan.RoomTutorSubject(sSame, sSame.world.students[1]) == -1, "no subject left while every one is resting");
            Check(sCoop.player.socialActTurn == sCoop.clock.Turn + 1, "co-op tutoring must mark socialActTurn to prevent isolation");
            Check(sCoop.study.tutorBuffWeek.Any(w => w == sCoop.clock.week), "library_peer_tutor with high-study partner must unlock tutorBuffWeek");

            var meenClassOcc = PlaceNpcPresence.GetOccupants(sCoop, PlaceCatalog.PlaceClassroom).First(o => o.IsStudent && o.Student.id == 1);
            var rSweet = PlaceSystem.Run(sCoop, PlaceCatalog.ActClassroomNoteSweet, meenClassOcc);
            Check(rSweet.Ok, "classroom_note_sweet should succeed");
            var sweetDef = PlaceCatalog.FindAction(PlaceCatalog.ActClassroomNoteSweet);
            Check(PlaceSystem.DoneThisTurn(sCoop, sweetDef, meenClassOcc) && !PlaceSystem.CanRun(sCoop, sweetDef, meenClassOcc, out string sweetAgain)
                && sweetAgain == "game.place.err.turn_limit", "a classroom note is once per friend per turn");
            var romLink = RomanceSystem.Link(sCoop, 1);
            Check(romLink != null && romLink.playerFeel > 0, "sweet desk note must grow playerFeel when open");

            var guyClassOcc = PlaceNpcPresence.GetOccupants(sCoop, PlaceCatalog.PlaceClassroom).First(o => o.IsStudent && o.Student.id == 2);
            int beforeSusp = sCoop.player.suspicion;
            int beforeCunning = sCoop.player.skills[4];
            var rTease = PlaceSystem.Run(sCoop, PlaceCatalog.ActClassroomNoteTease, guyClassOcc);
            Check(rTease.Ok && rTease.NegativeNote, "classroom_note_tease should succeed with NegativeNote");
            Check(!PlaceSystem.DoneThisTurn(sCoop, sweetDef, guyClassOcc), "the same note is still open for another friend");
            Check(sCoop.player.suspicion > beforeSusp && sCoop.player.skills[4] > beforeCunning,
                "tease note must raise suspicion and cunning skill");

            // 7. ตรวจสอบ Phase 1.2: ซ้อมแล็บคู่ครบ 3 ครั้งปลดล็อก Portfolio
            var sLab = MakeTestState("stem");
            for (int step = 0; step < 3; step++)
            {
                sLab.player.energy = 60;
                StudyPlan.RefreshStudyEnergy(sLab, resetTurn: true);
                PlaceSystem.OnTurnStart(sLab);
                var labOcc = PlaceNpcPresence.GetOccupants(sLab, PlaceCatalog.PlaceLab).First();
                var rPair = PlaceSystem.Run(sLab, PlaceCatalog.ActLabPairTrain, labOcc);
                Check(rPair.Ok, "lab_pair_train step " + step + " should succeed");
                sLab.clock.Next();
            }
            Check(sLab.places.labPrepPoints == 3 && sLab.study.portfolio.Count >= 1,
                "3 lab_pair_train sessions must add a portfolio achievement");

            // 8. ตรวจสอบ Phase 1.2: คลินิกครู / ขอแนวข้อสอบ / ผ่อนผันงาน (ห้ามหักพลังงานซ้ำซ้อน!)
            var sTeacher = MakeTestState("regular");
            var mathTeacherOcc = PlaceNpcPresence.GetOccupants(sTeacher, PlaceCatalog.PlaceTeachersRoom).First(o => o.Teacher.id == 0);

            // ครูที่งานเต็มมือติวให้ไม่ได้ (StaffRoomSystem) จึงเลือกวันที่ครูว่าง
            while (StaffRoomSystem.Mood(sTeacher, mathTeacherOcc.Teacher) == StaffMood.Busy) sTeacher.clock.Next();

            // ตอนแรกยังไม่สนิท ต้องเข้าคลินิกไม่ได้
            Check(!PlaceSystem.CanRun(sTeacher, PlaceCatalog.FindAction(PlaceCatalog.ActTeachersClinic), mathTeacherOcc, out _),
                "teachers_clinic must be locked when teacher bond is low");

            // เพิ่มความผูกพันกับครูสมศรีเป็นระดับ 3 (ศิษย์โปรด)
            var tRel = PeopleSystem.FindOrCreateTeacherRelation(sTeacher, mathTeacherOcc.Teacher);
            tRel.known = true;
            tRel.close = 75;
            tRel.trust = 75;
            tRel.respect = 75;
            tRel.talkDays = 7;

            int eBeforeClinic = sTeacher.player.energy;
            var rClinic = PlaceSystem.Run(sTeacher, PlaceCatalog.ActTeachersClinic, mathTeacherOcc);
            Check(rClinic.Ok, "teachers_clinic should succeed once bonded");
            Check(eBeforeClinic - sTeacher.player.energy == GameCatalog.TeacherClinicMainCost,
                "teachers_clinic must deduct TeacherClinicMainCost exactly once (no double charge)");

            // ขอแนวข้อสอบนอกสัปดาห์สอบต้องล็อก แต่ในสัปดาห์ที่ 9 ต้องขอได้และหัก 4⚡ ครั้งเดียว
            Check(!PlaceSystem.CanRun(sTeacher, PlaceCatalog.FindAction(PlaceCatalog.ActTeachersExamHint), mathTeacherOcc, out string hintErr) &&
                  hintErr == "game.place.err.not_exam_week", "teachers_exam_hint must block outside exam weeks");

            sTeacher.clock.week = 9;
            sTeacher.clock.day = 0;
            sTeacher.player.energy = 50;
            PlaceSystem.OnTurnStart(sTeacher);
            int eBeforeHint = sTeacher.player.energy;
            var rHint = PlaceSystem.Run(sTeacher, PlaceCatalog.ActTeachersExamHint, mathTeacherOcc);
            Check(rHint.Ok, "teachers_exam_hint should succeed in week 9 with bonded teacher");
            Check(eBeforeHint - sTeacher.player.energy == 4, "teachers_exam_hint must deduct 4 energy exactly once");
            Check(sTeacher.study.teacherExamHintTerm[1] == 1, "teachers_exam_hint must record math hint for term 1");

            // ให้ครูดูงาน: ลด teacherDoubt แต่ไม่แตะวันส่งโครงงาน (เลื่อนส่งขอที่ฝ่ายวิชาการทางเดียว)
            sTeacher.study.teacherDoubt[1] = 2;
            sTeacher.study.tasks.Add(new StudyTask
            {
                id = 99, kind = "project", subject = 1, dueWeek = 9, dueDay = 1, graceExtended = false, waitingGrade = false,
            });
            var rFollow = PlaceSystem.Run(sTeacher, PlaceCatalog.ActTeachersFollowup, mathTeacherOcc);
            Check(rFollow.Ok, "teachers_followup should succeed");
            Check(sTeacher.study.teacherDoubt[1] == 1, "teachers_followup must reduce teacherDoubt");
            Check(!sTeacher.study.tasks.First(tk => tk.id == 99).graceExtended, "teachers_followup must leave the project deadline alone");

            // ปรึกษาครู: ผลตามนิสัยครูที่เคยอยู่ในการ์ดครูย้ายมาอยู่ที่นี่
            sTeacher.player.energy = 60;
            StudyPlan.RefreshStudyEnergy(sTeacher);
            mathTeacherOcc.Teacher.temper = "fresh";
            sTeacher.study.teacherDiscountWeek[1] = -1;
            var consultRel = PeopleSystem.FindOrCreateTeacherRelation(sTeacher, mathTeacherOcc.Teacher);
            consultRel.unlockedMask = 0;
            var consult = PlaceCatalog.FindAction(PlaceCatalog.ActTeachersConsult);
            if (PlaceSystem.CanRun(sTeacher, consult, mathTeacherOcc, out string consultWhy))
            {
                Check(PlaceSystem.Run(sTeacher, consult.Id, mathTeacherOcc).Ok && sTeacher.study.teacherDiscountWeek[1] == sTeacher.clock.week && consultRel.unlockedMask != 0,
                    "teachers_consult gives the temper perk and teaches one thing about the teacher");
            }
            else Check(false, "teachers_consult should be open, got " + consultWhy);

            // 9. ตรวจสอบอีเวนต์เฉพาะจุด คีย์ 5 ภาษา คูลดาวน์ และการล้างอีเวนต์ค้างข้ามวัน
            Check(PlaceEventSystem.Events.Length == 11, "Expected 11 Zone 1 events");
            foreach (string lang in Languages)
            {
                string path = Path.Combine(locDir, lang, "game.json");
                if (!File.Exists(path)) continue;
                var map = FlatJson.Parse(File.ReadAllText(path));
                foreach (var ev in PlaceEventSystem.Events)
                {
                    Check(map.ContainsKey("game.place.ev." + ev.Id + ".title"), $"[{lang}] Missing event title {ev.Id}");
                    Check(map.ContainsKey("game.place.ev." + ev.Id + ".body"), $"[{lang}] Missing event body {ev.Id}");
                    foreach (var ch in ev.Choices)
                    {
                        Check(map.ContainsKey(ch.LabelKey), $"[{lang}] Missing choice label {ch.LabelKey}");
                        Check(map.ContainsKey(ch.HintKey), $"[{lang}] Missing choice hint {ch.HintKey}");
                    }
                }
            }

            var sEv = MakeTestState("stem", classroomCond: 25, libraryCond: 88);
            // บัฟโฟกัสอัตโนมัติจากห้องสมุดสภาพดีเยี่ยม
            var readBook = LibraryCatalog.Books.First(b => b.Kind == BookKind.Text && LibrarySystem.Plan(sEv, b, true).Why == null);
            bool calmLibrary = LibrarySystem.Quiet(sEv) >= LibraryCatalog.QuietGood;
            var rLibGreat = LibrarySystem.Read(sEv, readBook, true);
            Check(rLibGreat.Ok && rLibGreat.FocusBuff == calmLibrary && PlaceSystem.HasLibraryFocusBuff(sEv) == calmLibrary, "reading a textbook in a quiet library must grant LibraryFocusBuff");
            if (PlaceEventSystem.HasPendingAt(sEv, PlaceCatalog.PlaceLibrary)) PlaceEventSystem.ResolveChoice(sEv, 0);

            // ทดสอบอีเวนต์แอร์เสีย -> จดบันทึกยื่นสภา
            Check(PlaceEventSystem.ForceTrigger(sEv, PlaceEventSystem.EvClassAcBroken), "ForceTrigger EvClassAcBroken");
            Check(PlaceEventSystem.HasPendingAt(sEv, PlaceCatalog.PlaceClassroom), "HasPendingAt classroom must be true");
            var rAc = PlaceEventSystem.ResolveChoice(sEv, 0);
            Check(rAc.Ok && sEv.places.classroomIssueLogged, "EvClassAcBroken choice 0 must log classroomIssueLogged");
            Check(!PlaceEventSystem.HasPendingAt(sEv, PlaceCatalog.PlaceClassroom), "pendingEvent must clear after resolve");
            Check(sEv.places.eventCooldownUntil == sEv.clock.Turn + 2, "resolving event must set 2-turn cooldown");

            // ทดสอบอีเวนต์แล็บรวน -> บัฟพลังแล็บ 3 เทิร์น
            sEv.study.understanding[2] = 65;
            PlaceEventSystem.ForceTrigger(sEv, PlaceEventSystem.EvLabGlitch);
            var rGlitch = PlaceEventSystem.ResolveChoice(sEv, 0);
            Check(rGlitch.Ok && PlaceSystem.HasLabBoostBuff(sEv), "EvLabGlitch choice 0 with high science must grant LabBoostBuff");

            // ทดสอบอีเวนต์นิทรรศการแล็บเช็กพลังงาน -3⚡
            PlaceEventSystem.ForceTrigger(sEv, PlaceEventSystem.EvLabShowcase);
            sEv.player.energy = 1;
            Check(!PlaceEventSystem.CanChoose(sEv, 0, out string evLowErr) && evLowErr == "game.place.err.energy",
                "EvLabShowcase choice 0 must require 3 energy");
            sEv.player.energy = 10;
            int prepBefore = sEv.places.labPrepPoints;
            var rShow = PlaceEventSystem.ResolveChoice(sEv, 0);
            Check(rShow.Ok && sEv.player.energy == 7 && sEv.places.labPrepPoints == prepBefore + 1,
                "EvLabShowcase choice 0 must spend 3 energy and advance labPrepPoints");

            // ทดสอบอีเวนต์ตรวจระเบียบห้องพักครูลด suspicion
            sEv.player.suspicion = 20;
            PlaceEventSystem.ForceTrigger(sEv, PlaceEventSystem.EvTeacherSuspicion);
            var rSusp = PlaceEventSystem.ResolveChoice(sEv, 0);
            Check(rSusp.Ok && sEv.player.suspicion == 14, "EvTeacherSuspicion choice 0 must reduce suspicion by 6");

            // ทดสอบการล้างอีเวนต์ค้างเมื่อขึ้นวันใหม่
            PlaceEventSystem.ForceTrigger(sEv, PlaceEventSystem.EvLibSameBook);
            Check(PlaceEventSystem.HasPendingAt(sEv, PlaceCatalog.PlaceLibrary), "pendingEvent active before turn advance");
            sEv.clock.Next();
            PlaceSystem.OnTurnStart(sEv);
            Check(!PlaceEventSystem.HasPendingAt(sEv, PlaceCatalog.PlaceLibrary), "stale pendingEvent must clear on new turn");

            // 10. ตรวจสอบบัฟวิชาการส่งผลจริงใน StudyPlan.ApplyClasses
            var sBase = MakeTestState();
            var sBuff = MakeTestState();
            PlaceSystem.GrantLibraryFocusBuff(sBuff, 3);
            PlaceSystem.GrantLabBoostBuff(sBuff, 3);
            PlaceSystem.Run(sBuff, PlaceCatalog.ActClassroomTidy);
            StudyPlan.ApplyClasses(sBase, sBase.clock.week, sBase.clock.day);
            StudyPlan.ApplyClasses(sBuff, sBuff.clock.week, sBuff.clock.day);
            Check(sBuff.study.understanding[2] > sBase.study.understanding[2],
                "Academic buffs must increase Science understanding during ApplyClasses");
            Check(sBuff.study.classScoreX10[2] > sBase.study.classScoreX10[2],
                "LibraryFocusBuff + DeskReadyBuff must increase classScoreX10 during ApplyClasses");

            // ===== สิ่งของในห้องเรียน (docs/classroom-items.md · docs/classroom-items-damage-plan.md) =====
            // ฐานข้อมูลหลังบ้าน: ทุกชิ้นมีสาเหตุสึกตามเวลาเป็นสาเหตุแรก ทุกสาเหตุมีสูตรซ่อม ทุกการกระทำเสี่ยงชี้ไปที่สาเหตุของชิ้นเดียวกัน
            foreach (var d in RoomItemCatalog.All)
            {
                var first = RoomDamageCatalog.CausesOf(d.Id).FirstOrDefault();
                Check(first != null && first.IsWear, "wear cause first " + d.Id);
                if (d.PlaceId == PlaceCatalog.PlaceClassroom) Check(RoomDamageCatalog.RiskyOf(d.Id).Any(), "risky actions for " + d.Id);
            }
            Check(RoomDamageCatalog.Causes.All(k => RoomDamageCatalog.RepairFor(k.Id) != null && RoomItemCatalog.All.Any(d => d.Id == k.Item)), "every cause has a repair");
            Check(RoomDamageCatalog.Risky.All(r => RoomDamageCatalog.Cause(r.Cause)?.Item == r.Item), "risky actions damage their own item");
            Check(RoomDamageCatalog.Repairs.All(r => r.Skill >= -1 && r.Skill < RoomDamageCatalog.SkillLines && (r.Skill < 0 || r.SafeSkill > r.MinSkill)), "repair skill ranges");
            Check(RoomDamageCatalog.Upgrades.Count > 0 && RoomDamageCatalog.Upgrades.All(u => RoomItemCatalog.All.Any(d => d.Id == u.Item)), "upgrade plan skeleton");
            foreach (string lang in Languages)
            {
                string path = Path.Combine(locDir, lang, "game.json");
                var table = File.Exists(path) ? FlatJson.Parse(File.ReadAllText(path)) : new Dictionary<string, string>();
                string roomsPath = Path.Combine(locDir, lang, "rooms.json");   // ข้อความของห้องโซน 2 กับ 3
                if (File.Exists(roomsPath)) foreach (var kv in FlatJson.Parse(File.ReadAllText(roomsPath))) table[kv.Key] = kv.Value;
                bool has(string k) => table.ContainsKey(k);
                Check(RoomDamageCatalog.Causes.All(k => has(RoomDamageCatalog.CauseKey(k.Id))) && RoomDamageCatalog.Repairs.All(r => has("game.room.repair." + r.Id))
                    && RoomDamageCatalog.Risky.All(r => has("game.room.risky." + r.Id)), "room damage texts " + lang);
            }

            var roomState = MakeTestState("stem", 51);
            var inv = RoomItemSystem.Ensure(roomState);
            Check(inv.items.Select(x => x.id).Distinct().Count() == 40, "40 unique items");
            var classItems = RoomItemCatalog.All.Where(d => d.PlaceId == PlaceCatalog.PlaceClassroom).ToList();
            Check(classItems.GroupBy(d => d.SubZone).Select(g => g.Count()).SequenceEqual(new[] {9,5,6,6,4,6,4}), "zone sizes");
            Check(inv.items.Where(x => x.units.Count > 0).Select(x => x.id).SequenceEqual(new[] {"student_desks", "student_chairs"})
                && inv.items.Find(x => x.id == "student_desks").units.Select(u => u.studentId).SequenceEqual(new[] {0, 1, 2}),
                "per-seat units follow the roster");
            IEnumerable<RoomCareRuntime> Targets(RoomInventory v) => v.items.SelectMany(x => x.units.Count > 0 ? x.units.Cast<RoomCareRuntime>() : new RoomCareRuntime[] { x });
            Check(Targets(inv).All(c => c.condition == Math.Max(0, 100 - c.causes.Sum(k => k.damage))), "condition comes from causes");
            string original = JsonUtility.ToJson(inv);
            roomState.places.roomInventories = null;
            roomState.world.buildings[0].condition = 51;
            inv = RoomItemSystem.Ensure(roomState);
            Check(JsonUtility.ToJson(inv) == original && Math.Abs(RoomItemSystem.ComputeRoomCondition(roomState) - 51) <= 2, "deterministic rebuild");
            RoomItemRuntime Item(string id) => RoomItemSystem.Item(roomState, id);
            foreach (var x in inv.items) RoomItemSystem.SetCondition(x, 50);
            RoomItemSystem.SetCondition(Item("board"), 0);
            Item("student_desks").tier = 3;
            int score = RoomItemSystem.ComputeRoomCondition(roomState);
            int weights = classItems.Sum(d => d.Weight);
            Check(score == (int)Math.Round(50.0 * (weights - 5) / weights) + 6 && score == roomState.world.buildings[0].condition, "weighted condition");
            Check(RoomItemSystem.ActiveFaults(roomState, "classroom").Single().id == "board", "fault detection");
            // ระบบสภาซ่อนไว้: ไม่มีปุ่มแจ้งสภา แต่เหตุการณ์แอร์พังยังเก็บธงไว้ได้
            Check(RoomItemSystem.SpecialAction(Item("board")) == null && RoomItemSystem.SpecialAction(Item("recycle_bin")) == RoomAction.Recycle, "council hidden");
            // เซฟเก่าที่ยังมีแต่ตัวเลขสภาพ ได้สาเหตุตามสภาพเดิม
            var legacyItem = Item("geometry_set");
            legacyItem.causes.Clear();
            legacyItem.condition = 63;
            RoomItemSystem.Ensure(roomState);
            Check(legacyItem.causes.Count > 0 && legacyItem.condition == 63, "old saves gain causes");

            // งานทั่วไป: ทุกคนทำได้ ไม่ต้องมีทักษะ
            var pl = roomState.player;
            var floor = Item("room_floor");
            string floorCause = floor.causes.OrderByDescending(k => k.damage).First().id;
            int energy = pl.energy, floorBefore = floor.condition;
            var o = RoomRepairSystem.TryRepair(roomState, "room_floor", -1, floorCause, RepairMode.Self);
            Check(o.Ok && o.Finished && floor.condition > floorBefore && pl.energy < energy
                && RoomRepairSystem.Blocker(roomState, "room_floor", -1, floor.causes.FirstOrDefault()?.id ?? floorCause, RepairMode.Self) != null, "basic repair");
            // งานช่าง: ทักษะไม่ถึงเกณฑ์ซ่อมเองไม่ได้ ถึงเกณฑ์ปลอดภัยแล้วไม่พลาด
            var desk = Item("student_desks");
            RoomItemSystem.AddDamage(desk.units[0], "desk_wear", 20);
            var skills = RoomRepairSystem.Skills(roomState);
            skills[0] = 0;
            Check(RoomRepairSystem.Blocker(roomState, "student_desks", 0, "desk_wear", RepairMode.Self) == "game.room.why.skill"
                && RoomRepairSystem.Blocker(roomState, "student_desks", -1, "desk_wear", RepairMode.Self) != null, "skill gate and per-seat target");
            skills[0] = 50;
            int deskBefore = desk.units[0].condition;
            o = RoomRepairSystem.TryRepair(roomState, "student_desks", 0, "desk_wear", RepairMode.Self);
            Check(o.Ok && !o.Failed && desk.units[0].condition > deskBefore && skills[0] == 52, "skilled self repair");
            var tighten = RoomDamageCatalog.Repair("tighten_screws");
            skills[0] = tighten.MinSkill;
            Check(RoomRepairSystem.FailChance(roomState, tighten) == RoomRepairSystem.MaxFailChance, "fail chance at minimum skill");
            RoomItemSystem.AddDamage(Item("board"), "board_crack", 10);
            Check(RoomRepairSystem.Blocker(roomState, "board", -1, "board_crack", RepairMode.Self) == "game.room.why.council"
                && RoomRepairSystem.Blocker(roomState, "board", -1, "board_crack", RepairMode.Hire) == "game.room.why.council", "students cannot fix council items");
            // งานหลายวัน: เริ่มวันนี้ หักพลังงานทุกต้นเทิร์น ครบแล้วจบงานและขึ้นข่าว
            skills[0] = 90;
            RoomItemSystem.AddDamage(desk.units[1], "desk_leg", 20);
            o = RoomRepairSystem.TryRepair(roomState, "student_desks", 1, "desk_leg", RepairMode.Self);
            Check(o.Ok && o.Started && desk.units[1].HasJob
                && RoomRepairSystem.Blocker(roomState, "student_desks", 1, "desk_wear", RepairMode.Self) == "game.room.why.job", "multi-day job starts");
            // จ้างภารโรง: ใช้เงินห้องก่อน ไม่พอตัดเงินผู้เล่น · ช่วยภารโรงได้ทักษะครั้งเดียวต่องาน
            var outlets = Item("power_outlets");
            RoomItemSystem.AddDamage(outlets, "outlet_burn", 20);
            int hireCost = RoomRepairSystem.Cost(RoomDamageCatalog.Repair("replace_outlet"), RepairMode.Hire);
            inv.classFund = 100;
            int money = pl.money = 400;
            o = RoomRepairSystem.TryRepair(roomState, "power_outlets", -1, "outlet_burn", RepairMode.Hire);
            Check(o.Ok && o.Started && inv.classFund == 0 && pl.money == money - (hireCost - 100) && outlets.jobHired, "hire pays fund first");
            int elec = skills[1];
            Check(RoomRepairSystem.TryRepair(roomState, "power_outlets", -1, null, RepairMode.Help).Ok && skills[1] == elec + RoomRepairSystem.HelpSkill
                && RoomRepairSystem.Blocker(roomState, "power_outlets", -1, null, RepairMode.Help) == "game.room.why.helped", "help the janitor once");
            inv.classFund = 0;
            pl.money = 10;
            RoomItemSystem.AddDamage(Item("door_lock"), "lock_wear", 10);
            Check(RoomRepairSystem.Blocker(roomState, "door_lock", -1, "lock_wear", RepairMode.Hire) == "game.room.why.cost", "cannot afford");
            pl.money = 400;
            roomState = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(roomState));
            pl = roomState.player;
            Check(Item("student_desks").units[1].HasJob && Item("power_outlets").jobHired && RoomRepairSystem.Skills(roomState)[0] == 90, "jobs and skills survive reload");
            roomState.clock.day++;
            PlaceSystem.OnTurnStart(roomState);
            Check(!Item("power_outlets").HasJob && Item("power_outlets").causes.All(k => k.id != "outlet_burn" || k.damage < 20)
                && roomState.feed.Any(f => f.key == "game.room.fixed"), "hired job completes");
            Check(!Item("student_desks").units[1].HasJob && roomState.feed.Any(f => f.key == "game.room.feed.self_done" || f.key == "game.room.feed.self_fail"), "self job completes");

            // การกระทำเสี่ยง: ได้ค่าสถานะทุกครั้ง ของเสียแล้วนับว่าเป็นฝีมือผู้เล่น · วันละครั้งต่อชิ้น
            inv = RoomItemSystem.Ensure(roomState);
            int hap = pl.happiness = 50, fat = pl.fatigue = 50;
            var risk = RoomRiskSystem.TryRisky(roomState, "student_chairs", 0, "chair_rock");
            Check(risk.Ok && pl.happiness == hap + 2 && pl.fatigue == fat - 2
                && RoomRiskSystem.Blocker(roomState, "student_chairs", 0, "chair_rock") == "game.room.why.risky_busy", "risky stats always granted");
            bool reported = false, damaged = false;
            for (int i = 0; i < 60 && !reported; i++)
            {
                roomState.seed++;
                inv.pendingWitness = -1;
                Item("student_desks").units[0].lastRiskyTurn = -1;
                var r = RoomRiskSystem.TryRisky(roomState, "student_desks", 0, "desk_carve");
                damaged |= r.Damaged && Item("student_desks").units[0].causes.Any(k => k.id == "desk_graffiti" && k.byPlayer);
                reported = InvestigationSystem.HasCase(roomState);
            }
            Check(damaged, "risky damage is marked as the player's");
            Check(reported && inv.owedForDamage > 0 && roomState.social.investigation.incidentKind == RoomRiskSystem.IncidentKind, "witness reports to a teacher");
            int owed = inv.owedForDamage;
            money = pl.money = 1000;
            RoomRiskSystem.OnVerdict(roomState, roomState.social.investigation, false);
            Check(pl.money == money - owed && inv.owedForDamage == 0 && roomState.feed.Any(f => f.key == "game.room.feed.compensation"), "pay for damage when found guilty");
            // เพื่อนมาบอกตรงๆ: ต้องตอบก่อนทำเรื่องเสี่ยงอีก · ติดสินบนสำเร็จเสียเงิน ไม่สำเร็จไม่เสียเงิน
            inv.pendingWitness = 1;
            inv.pendingWitnessSeverity = 1;
            inv.pendingWitnessCost = 50;
            Check(RoomRiskSystem.Blocker(roomState, "board", -1, "board_doodle") == "game.room.why.witness", "answer the witness first");
            money = pl.money;
            bool kept = RoomRiskSystem.ResolveWitness(roomState, WitnessChoice.Bribe);
            Check(inv.pendingWitness == -1 && (kept ? pl.money == money - RoomRiskSystem.BribePerSeverity : pl.money == money), "bribe outcome");

            // ฝึกทักษะช่าง: วิชาการงานอาชีพ และชุมนุมกลุ่มวิชาการงานอาชีพ
            var craft = RoomRepairSystem.Skills(roomState);
            int sum = craft.Sum();
            RoomRepairSystem.OnCareerClass(roomState, roomState.clock.week, 0);
            Check(craft.Sum() == sum + 1, "career class trains a craft line");
            roomState.clubs.playerClubId = "ca_repair";
            int line = (roomState.clock.week + 1) % 2;
            int lineBefore = craft[line];
            roomState.clock.week++;
            roomState.clock.day = 0;
            // ของสภาพดีไม่อยู่ในคิวเวรห้อง และเงินห้องยังไม่พอให้หัวหน้าห้องซ่อม จึงเห็นค่าสึกกับเงินที่เพิ่มล้วน ๆ
            RoomItemSystem.SetCondition(Item("chalk_markers"), 90);
            inv.classFund = 20;
            int chalkBefore = Item("chalk_markers").condition;
            int fundBefore = inv.classFund;
            RoomItemSystem.OnMonday(roomState);
            Check(craft[line] == lineBefore + 1, "career club trains on Monday");
            Check(Item("chalk_markers").condition < chalkBefore && inv.classFund - fundBefore >= 30 && inv.classFund - fundBefore <= 60, "Monday wear and funds");
            Check(Targets(inv).All(c => c.condition == Math.Max(0, 100 - c.causes.Sum(k => k.damage))), "condition still comes from causes");
            Check(RoomItemSystem.TryAct(roomState, RoomAction.Recycle, "recycle_bin") && !RoomItemSystem.TryAct(roomState, RoomAction.Recycle, "recycle_bin"), "recycling quota");
            pl.money = 300;
            Check(RoomItemSystem.TryAct(roomState, RoomAction.Donate, "class_fund_box") && pl.money == 250 && !RoomItemSystem.TryAct(roomState, RoomAction.Donate, "class_fund_box"), "donation");

            roomState.world.rooms.Add(new Room { id = 1, grade = 2 });
            roomState.world.playerRoom = 1;
            Check(RoomItemSystem.Ensure(roomState).roomId == 1 && !Item("board").councilFlagged, "room change");
            roomState.world.students[1].room = 1;
            Check(Item("student_desks").units.Select(u => u.studentId).SequenceEqual(new[] {1}), "roster sync");
            foreach (string id in new[] { "ac_unit", "brooms", "student_chairs", "chalk_markers" })
            {
                roomState = MakeTestState("regular", 90);
                RoomItemSystem.SetCondition(Item(id), RoomItemCatalog.Get(id).FaultBelow - 1);
                RoomItemSystem.ComputeRoomCondition(roomState);
                string expected = id == "ac_unit" ? PlaceEventSystem.EvClassAcBroken : "ev_" + id;
                roomState.places.recentEvents.Add(PlaceEventSystem.EvClassInspection);
                bool triggered = false;
                for (int i = 0; i < 100 && !triggered; i++)
                {
                    roomState.seed++;
                    triggered = PlaceEventSystem.TryTriggerAfterAction(roomState, PlaceCatalog.FindPlace("classroom"), "review");
                }
                Check(triggered && roomState.places.pendingEvent.eventId == expected, "fault in healthy room " + id);
                Check(PlaceEventSystem.ResolveChoice(roomState, 0).Ok, "resolve " + id);
            }
            roomState = MakeTestState("regular", 20);
            RoomItemSystem.SetCondition(Item("ac_unit"), 40);
            RoomItemSystem.ComputeRoomCondition(roomState);
            bool falseAlarm = false;
            for (int i = 0; i < 40; i++)
            {
                roomState.seed++;
                roomState.places.pendingEvent = new PendingPlaceEvent();
                PlaceEventSystem.TryTriggerAfterAction(roomState, PlaceCatalog.FindPlace("classroom"), "review");
                falseAlarm |= roomState.places.pendingEvent.eventId == PlaceEventSystem.EvClassAcBroken;
            }
            Check(!falseAlarm, "AC at 40% must not trigger in a worn room");

            // ของหลักมีผลจริง (docs/classroom-items.md ส่วนที่ 5): ไม่มีผลจนต้องดูแลด่วน · ต้องดูแลด่วน 1 เท่า · พังแล้ว 2 เท่า
            var fxState = MakeTestState("regular", 80);
            RoomItemRuntime FxItem(string id) => RoomItemSystem.Item(fxState, id);
            foreach (var x in RoomItemSystem.Ensure(fxState).items) RoomItemSystem.SetCondition(x, 80);
            Check(RoomItemEffects.All.All(e => RoomItemEffects.LevelOf(fxState, e) == 0), "healthy room has no effects");
            RoomItemSystem.SetCondition(FxItem("board"), 20);
            int fxMasteryOne = RoomItemEffects.Total(fxState, RoomEffectKind.Mastery);
            RoomItemSystem.SetCondition(FxItem("board"), 10);
            Check(fxMasteryOne == 1 && RoomItemEffects.Total(fxState, RoomEffectKind.Mastery) == 2, "board effect levels");
            var fxDesk = FxItem("student_desks");
            int myDesk = RoomItemEffects.MyUnit(fxState, fxDesk);
            RoomItemSystem.SetCondition(fxDesk, 80); RoomItemSystem.AddDamage(fxDesk.units[myDesk == 0 ? 1 : 0], "desk_leg", 90);
            Check(myDesk >= 0 && RoomItemEffects.Total(fxState, RoomEffectKind.ClassScore) == 0, "only the player's own desk counts");
            RoomItemSystem.AddDamage(fxDesk.units[myDesk], "desk_wear", fxDesk.units[myDesk].condition - 20);
            Check(RoomItemEffects.Total(fxState, RoomEffectKind.ClassScore) == 1, "player's desk effect");
            // คาบเรียน: กระดานพังทำให้ความเข้าใจที่ได้น้อยกว่ากระดานดี
            var fxGood = MakeTestState("regular", 80);
            var fxBad = MakeTestState("regular", 80);
            foreach (var x in RoomItemSystem.Ensure(fxGood).items) RoomItemSystem.SetCondition(x, 80);
            foreach (var x in RoomItemSystem.Ensure(fxBad).items) RoomItemSystem.SetCondition(x, 80);
            RoomItemSystem.SetCondition(RoomItemSystem.Item(fxBad, "board"), 5);
            int dayWithClass = 0;
            StudyPlan.ApplyClasses(fxGood, fxGood.clock.week, dayWithClass);
            StudyPlan.ApplyClasses(fxBad, fxBad.clock.week, dayWithClass);
            Check(fxBad.study.understanding.Sum() < fxGood.study.understanding.Sum(), "broken board lowers class understanding");
            // ความสุขกับความเหนื่อยล้าต่อวัน
            var decay = typeof(TurnEngine).GetMethod("ApplyTurnStatDecay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var hotGood = MakeTestState("regular", 80);
            var hotBad = MakeTestState("regular", 80);
            // สภาพ 70: ทั้งสองห้องอยู่ระดับปกติของโซน จึงวัดผลของแอร์กับพัดลมล้วน ๆ (75 ขึ้นไปได้โบนัสโซน ต่ำกว่า 40 โดนหักโซน)
            foreach (var x in RoomItemSystem.Ensure(hotGood).items) RoomItemSystem.SetCondition(x, 70);
            foreach (var x in RoomItemSystem.Ensure(hotBad).items) RoomItemSystem.SetCondition(x, 70);
            RoomItemSystem.SetCondition(RoomItemSystem.Item(hotBad, "ac_unit"), 5);
            RoomItemSystem.SetCondition(RoomItemSystem.Item(hotBad, "ceiling_fans"), 5);
            foreach (var st in new[] { hotGood, hotBad }) { st.player.happiness = 60; st.player.fatigue = 40; }
            decay.Invoke(null, new object[] { hotGood, hotGood.clock.Turn, 30, 60, false });
            decay.Invoke(null, new object[] { hotBad, hotBad.clock.Turn, 30, 60, false });
            Check(hotGood.player.happiness - hotBad.player.happiness == 2 && hotBad.player.fatigue - hotGood.player.fatigue == 6,
                "broken AC and fans drain happiness and add fatigue");
            Check(RoomPillarSystem.HappinessDrainDelta(hotGood) == 0 && RoomPillarSystem.HappinessDrainDelta(hotBad) == 0,
                "the AC check compares rooms without any zone bonus or penalty");
            // ห้องสภาพดีเยี่ยมได้โบนัสโซน แอร์กับพัดลมพังแล้วเสียโบนัสนี้ไปด้วย
            foreach (var st in new[] { hotGood, hotBad })
                foreach (var x in RoomItemSystem.Ensure(st).items) RoomItemSystem.SetCondition(x, 80);
            RoomItemSystem.SetCondition(RoomItemSystem.Item(hotBad, "ac_unit"), 5);
            RoomItemSystem.SetCondition(RoomItemSystem.Item(hotBad, "ceiling_fans"), 5);
            Check(RoomPillarSystem.HappinessDrainDelta(hotBad) - RoomPillarSystem.HappinessDrainDelta(hotGood) == 1,
                "broken AC and fans also lose the excellent Utilities zone bonus");
            // ข่าวเตือนขึ้นครั้งเดียวต่อการพัง · ซ่อมแล้วพังอีกก็เตือนอีก
            int Feeds() => hotBad.feed.Count(f => f.key == "game.room.effect.feed.ac_unit");
            RoomItemEffects.Notify(hotBad);
            RoomItemEffects.Notify(hotBad);
            Check(Feeds() == 1, "effect feed once");
            RoomItemSystem.SetCondition(RoomItemSystem.Item(hotBad, "ac_unit"), 90);
            RoomItemEffects.Settle(hotBad, RoomItemSystem.Item(hotBad, "ac_unit"));
            RoomItemSystem.SetCondition(RoomItemSystem.Item(hotBad, "ac_unit"), 20);
            RoomItemEffects.Notify(hotBad);
            Check(Feeds() == 2 && RoomItemSystem.Item(hotBad, "ac_unit").effectLevelSeen == 1, "effect feed again after repair");

            var uiState = MakeTestState("regular", 85);
            var host = new VisualElement();
            var view = new PlaceView(uiState, host, null, null, null, null);
            const System.Reflection.BindingFlags methods = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(PlaceView).GetMethod("OpenPlaceModal", methods).Invoke(view, new object[] {PlaceCatalog.FindPlace("classroom")});
            Check(host.Q("gm-place-modal") != null && host.Q(className: "ri-tile") == null, "compact overview");
            // ห้องเรียน: แถวผู้เล่น 1 แถวกับเพื่อนทุกคน เมนูหุบอยู่ และไม่มีรายการกิจกรรมท้ายหน้า
            int mateRows = PlaceNpcPresence.GetOccupants(uiState, "classroom").Count + 1;
            Check(host.Query(className: "pl-mate").ToList().Count == mateRows && host.Query("pl-mate-talk").ToList().Count == mateRows - 1
                && host.Query("pl-mate-act").ToList().Count == mateRows && host.Q(className: "pl-mate-menu") == null
                && host.Q(className: "pl-act-card") == null, "classroom people rows replace the activity list");
            void OpenItems() => typeof(PlaceView).GetMethod("OpenRoomItems", methods).Invoke(view, new object[] {RoomItemSystem.Ensure(uiState)});
            int RealTiles() => host.Query(className: "ri-tile").ToList().Count(t => !t.ClassListContains("blank"));
            OpenItems();
            Check(RealTiles() == 40 && host.Query(className: "ri-grid-row").ToList().Count == 14
                && host.Q("gm-room-items").Q(className: "gm-filter-row").childCount == 9, "item grid and filters");
            var uiInv = RoomItemSystem.Ensure(uiState);
            typeof(PlaceView).GetMethod("OpenItemCard", methods).Invoke(view, new object[] {uiInv, uiInv.items[0], -1, null});
            Check(host.Q("gm-room-item-card")?.Q(className: "ri-tab") != null && view.CloseRoomItems()
                && host.Q("gm-room-item-card") == null && host.Q("gm-room-items") != null, "item card closes first");
            Check(view.CloseRoomItems() && host.Q("gm-place-modal") != null && host.Q("gm-room-items") == null, "back one sheet");
            RoomItemSystem.SetCondition(RoomItemSystem.Item(uiState, "ac_unit"), 39);
            OpenItems();
            Check(RealTiles() == 1, "default urgent filter");
            Check(view.CloseOverlay() && host.childCount == 0, "close both sheets");
            passed = count - failures.Count;
            return failures;
        }
    }
}
