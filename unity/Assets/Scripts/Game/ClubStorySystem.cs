using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบเส้นเรื่องกิจกรรมชุมนุมปีที่ 1–6 (A/B/C · 16 เหตุการณ์/ปี · 8 ครั้ง/เทอม):
    /// - สุ่มเส้น A/B/C และจับคู่ "คู่หู" + "รุ่นพี่" ตอนเข้าชุมนุมครั้งแรก (เก็บแยกต่อชุมนุม รองรับย้ายกลางปี)
    /// - ตัดสินผลตามระดับทักษะแบบแน่นอน (ถึงระดับ = สำเร็จ ไม่ถึง = พลาด ไม่มีสุ่ม)
    /// - รองรับตัวเลือกทุ่มเต็มที่ (ใช้ 📘 เพิ่มอีก 1)
    /// - ขาดในสัปดาห์ที่มีเหตุการณ์ → เรื่องเดินต่อโดยไม่มีผู้เล่น, ความผูกพัน −4, คู่หู −2, เก็บบรรทัด "ระหว่างที่คุณไม่อยู่" ไว้แสดงคราวหน้า
    /// - ย้ายชุมนุมกลางปี → ข้ามเหตุการณ์ที่ข้ามได้ (3, 5 ในเทอม 1 · 11, 13 ในเทอม 2) เพื่อให้จุดพีค 8 และตอนจบ 16 ยังเกิด
    /// - บทสรุปปลายเทอม ("เทอมนี้ในชุมนุม...") ตามระดับความผูกพัน + รอยเรื่องสำคัญที่สุด 1 ป้าย
    /// </summary>
    public static class ClubStorySystem
    {
        public sealed class StatDeltaItem
        {
            public LineIconKind Icon;
            public string Label;
            public int Delta;
            public bool Positive => Delta > 0;
        }

        public sealed class EventResolution
        {
            public bool Success;
            public string FailReason = "";
            public bool WasSkillCheck;
            public bool Passed;
            public string NpcReaction = "";
            public string SpeakerName = "";
            public Student SpeakerStudent;
            public Teacher SpeakerTeacher;
            public int ExtraEnergySpent;
            public readonly List<StatDeltaItem> Deltas = new List<StatDeltaItem>();
        }

        static readonly string[] RouteIds = { "A", "B", "C" };

        // ================= การจัดการความคืบหน้าต่อชุมนุม =================

        public static ClubStoryProgress FindProgress(GameState state, string clubId)
        {
            var cs = state?.clubs;
            if (cs?.stories == null || string.IsNullOrEmpty(clubId)) return null;
            for (int i = 0; i < cs.stories.Count; i++)
                if (cs.stories[i] != null && cs.stories[i].clubId == clubId)
                    return cs.stories[i];
            return null;
        }

        public static ClubStoryProgress EnsureProgress(GameState state, string clubId)
        {
            if (state == null || string.IsNullOrEmpty(clubId)) return null;
            var cs = ClubSystem.Ensure(state);
            if (cs.stories == null) cs.stories = new List<ClubStoryProgress>();

            var prog = FindProgress(state, clubId);
            if (prog == null)
            {
                var rng = new Random(unchecked(state.seed * 8291 + StableHash(clubId) * 37));
                prog = new ClubStoryProgress
                {
                    clubId = clubId,
                    route = RouteIds[rng.Next(RouteIds.Length)],
                    bond = GameCatalog.ClubStartBond,
                    buddyId = -1,
                    seniorId = -1,
                    nextEventIndex = 1,
                    academicYearStarted = cs.academicYear,
                    flags = new List<string>(),
                    pendingAbsentNotes = new List<string>()
                };
                cs.stories.Add(prog);
            }
            if (prog.flags == null) prog.flags = new List<string>();
            if (prog.pendingAbsentNotes == null) prog.pendingAbsentNotes = new List<string>();

            if (clubId == cs.playerClubId && IsEligibleForStory(state))
            {
                if (prog.storyYear == 0)
                {
                    // Pre-sequel saves only recorded the first year and the current streak.
                    prog.storyYear = prog.academicYearStarted;
                    prog.yearsInClub = Math.Max(prog.yearsInClub, Math.Max(cs.playerClubYears - 1,
                        prog.nextEventIndex > 16 && prog.storyYear < cs.academicYear ? 1 : 0));
                }
                if (prog.storyYear != cs.academicYear)
                {
                    bool back = cs.prevYearClubId != clubId;
                    prog.storyYear = cs.academicYear;
                    prog.standingTerm = 0;
                    if (prog.yearsInClub > 0) prog.nextEventIndex = 1;
                    if (back)
                    {
                        prog.returnYear = cs.academicYear;
                        prog.bond = Math.Min(39, prog.bond);
                        if (!prog.flags.Contains("returned")) prog.flags.Add("returned");
                    }
                }
                int activeYear = prog.yearsInClub + (prog.completedYear == cs.academicYear ? 0 : 1);
                prog.clubYear = Math.Min(activeYear, ClubCatalog.Find(clubId)?.GradeBand == "all" ? 6 : 3);
                if (cs.waveFinalized || cs.attendanceTerm % 2 == 0) BeginTerm(state, prog);
            }
            EnsureCastAssigned(state, prog);
            return prog;
        }

        static bool FinalYear(GameState state, ClubStoryProgress p) =>
            ClubSystem.PlayerGrade(state) == (ClubCatalog.Find(p.clubId)?.GradeBand == ClubCatalog.BandLower ? 3 : GameCatalog.Grades);

        static Student StudentAt(GameState state, int id) =>
            id >= 0 && id < (state.world?.students?.Count ?? 0) ? state.world.students[id] : null;

        public static Student JuniorOf(GameState state, ClubStoryProgress p)
        {
            if (p == null || p.clubYear < 2) return null;
            var s = StudentAt(state, p.juniorId);
            return s != null && s.club == p.clubId && s.room >= 0 && s.grade > 0 &&
                s.grade < ClubSystem.PlayerGrade(state) ? s : null;
        }

        static void BeginTerm(GameState state, ClubStoryProgress p)
        {
            int term = state.clubs.attendanceTerm;
            if (p.clubYear < 2 || p.standingTerm == term || p.completedYear == p.storyYear) return;
            p.standingTerm = term;
            bool captain = ClubSystem.RuntimeOf(state, p.clubId)?.captainId == state.player.studentId;
            p.standing = p.returnYear == p.storyYear && term % 2 == 1 ? "drifting" :
                captain ? "captain" : p.bond >= 70 ? "core" : p.bond >= 40 ? "regular" : "drifting";
            if (JuniorOf(state, p) != null) return;
            if (p.juniorId >= 0 && !p.flags.Contains("junior_left")) p.flags.Add("junior_left");
            var pool = state.world.students.FindAll(s => s != null && s.club == p.clubId && s.room >= 0 &&
                s.grade > 0 && s.grade < ClubSystem.PlayerGrade(state));
            var rng = new Random(unchecked(state.seed + StableHash(p.clubId) * 37 + term));
            p.juniorId = pool.Count == 0 ? -1 : pool[rng.Next(pool.Count)].id;
        }

        /// <summary>ผูกคู่หู (ชั้นเดียวกัน) และรุ่นพี่ (ชั้นสูงกว่า) จากสมาชิกจริงในชุมนุม</summary>
        public static void EnsureCastAssigned(GameState state, ClubStoryProgress prog)
        {
            if (state?.world?.students == null || prog == null || string.IsNullOrEmpty(prog.clubId)) return;
            if (prog.clubYear > 1 || prog.yearsInClub > 0) return;
            var students = state.world.students;
            int myId = state.player?.studentId ?? -1;
            int myGrade = ClubSystem.PlayerGrade(state);
            int captainId = ClubSystem.RuntimeOf(state, prog.clubId)?.captainId ?? -1;

            bool ValidMember(int id) =>
                id >= 0 && id < students.Count && students[id] != null && id != myId
                && students[id].club == prog.clubId && students[id].room >= 0
                && students[id].grade >= 1 && students[id].grade <= GameCatalog.Grades;

            var rng = new Random(unchecked(state.seed * 3571 + StableHash(prog.clubId) * 101));

            if (!ValidMember(prog.buddyId) || students[prog.buddyId].grade != myGrade)
            {
                var sameGrade = new List<Student>();
                foreach (var s in students)
                {
                    if (s == null || s.id == myId || s.id == captainId || s.club != prog.clubId) continue;
                    if (s.grade == myGrade && s.room >= 0) sameGrade.Add(s);
                }
                if (sameGrade.Count > 0)
                    prog.buddyId = sameGrade[rng.Next(sameGrade.Count)].id;
                else
                    prog.buddyId = -1;
            }

            if (!ValidMember(prog.seniorId) || students[prog.seniorId].grade <= myGrade || prog.seniorId == prog.buddyId)
            {
                var seniors = new List<Student>();
                foreach (var s in students)
                {
                    if (s == null || s.id == myId || s.id == prog.buddyId || s.id == captainId || s.club != prog.clubId) continue;
                    if (s.grade > myGrade && s.grade <= GameCatalog.Grades && s.room >= 0) seniors.Add(s);
                }
                if (seniors.Count > 0)
                    prog.seniorId = seniors[rng.Next(seniors.Count)].id;
                else
                    prog.seniorId = -1;
            }
        }

        public static int BondOf(GameState state, string clubId)
        {
            var prog = FindProgress(state, clubId);
            return prog != null ? prog.bond : GameCatalog.ClubStartBond;
        }

        public static Student BuddyOf(GameState state, ClubStoryProgress prog)
        {
            if (prog == null || prog.buddyId < 0 || state?.world?.students == null) return null;
            if (prog.buddyId >= state.world.students.Count) return null;
            var s = state.world.students[prog.buddyId];
            return s != null && s.room >= 0 && s.club == prog.clubId ? s : null;
        }

        public static Student SeniorOf(GameState state, ClubStoryProgress prog)
        {
            if (prog == null || prog.seniorId < 0 || state?.world?.students == null) return null;
            if (prog.seniorId >= state.world.students.Count) return null;
            var s = state.world.students[prog.seniorId];
            return s != null && s.room >= 0 && s.club == prog.clubId ? s : null;
        }

        /// <summary>ผู้เล่นมีสิทธิ์เล่นเรื่องของชุมนุมปัจจุบันหรือไม่ (ชุมนุมกลางชั่วคราวจากการหมดเวลาไม่นับเป็นปีแรก)</summary>
        public static bool IsEligibleForStory(GameState state)
        {
            var cs = state?.clubs;
            if (cs == null || string.IsNullOrEmpty(cs.playerClubId)) return false;
            if (cs.timedOutToCentral && cs.playerClubId == ClubCatalog.CentralClubId) return false;
            return cs.playerClubYears > 0 && cs.registeredYear == cs.academicYear;
        }

        public static bool IsEligibleForYear1Story(GameState state) =>
            IsEligibleForStory(state) && (FindProgress(state, state.clubs.playerClubId)?.clubYear ?? 1) <= 1;

        public static bool HasStoryEventToday(GameState state)
        {
            if (!IsEligibleForStory(state)) return false;
            if (!ClubSystem.IsSpecialActivityToday(state)) return false;
            // ตอบเหตุการณ์ของสัปดาห์นี้ไปแล้ว ไม่นับว่ามีเหตุการณ์อีก (เดิมยังเป็นจริงเพราะเหตุการณ์ถัดไปถูกดึงขึ้นมาแทน)
            if (state.clubs.lastActivityDoneWeek == state.clock.week) return false;
            var prog = EnsureProgress(state, state.clubs.playerClubId);
            if (prog == null || prog.nextEventIndex > 16) return false;
            return PeekCurrentEvent(state, prog) != null;
        }

        /// <summary>เช็กชื่อแล้วแต่ยังไม่ได้ตอบเหตุการณ์ของสัปดาห์นี้ (ปิดเกมกลางคัน หรือออกจากหน้าต่างไปก่อน)</summary>
        public static bool HasUnansweredEventToday(GameState state) =>
            ClubSystem.CheckedInThisWeek(state) && HasStoryEventToday(state);

        /// <summary>เหตุการณ์ที่ค้างตอบของสัปดาห์นี้ (null ถ้าไม่มี)</summary>
        public static ClubStoryCatalog.EventDef UnansweredEvent(GameState state)
        {
            if (!HasUnansweredEventToday(state)) return null;
            var prog = EnsureProgress(state, state.clubs.playerClubId);
            return PeekCurrentEvent(state, prog);
        }

        /// <summary>
        /// จบวันจันทร์แล้วยังไม่ตอบ: ตัดสินใจไปตามอารมณ์ (#202) ด้วยทางปลอดภัย (ไม่ใช้ทักษะและไม่ใช้ 📘 เพิ่ม)
        /// ไม่อย่างนั้นเรื่องจะค้างที่เหตุการณ์เดิมไปตลอดทั้งปี
        /// </summary>
        public static void AutoResolveUnanswered(GameState state)
        {
            var ev = UnansweredEvent(state);
            if (ev == null || ev.Choices.Count == 0) return;
            int pick = ev.Choices.FindIndex(c => c.Threshold == 0 && c.ExtraEnergy <= 0 && string.IsNullOrEmpty(c.Successor) && c.Pass?.FlagSet != "offer_captain" && c.Pass?.FlagSet != "decline_captain");
            if (pick < 0) pick = ev.Choices.FindIndex(c => c.ExtraEnergy <= 0);
            if (pick < 0) pick = 0;
            var res = ResolveChoice(state, ev, pick);
            if (res.Success)
                TurnEngine.AddFeed(state, "Clock", "game.club.feed.story_auto", ClubCatalog.DisplayName(state.clubs.playerClubId));
        }

        /// <summary>
        /// ทักษะที่เช็กชื่อธรรมดาให้: ใช้ทักษะหลักของเส้นเรื่องที่ผู้เล่นได้ (เส้น B, C อาจไม่ใช่ทักษะหลักของชุมนุม)
        /// ไม่อย่างนั้นผู้เล่นเส้นที่ใช้ทักษะอื่นจะตัดสินผลพลาดเกือบทั้งปี
        /// </summary>
        public static string CheckInSkillFor(GameState state, string clubSkillHook)
        {
            if (IsEligibleForStory(state))
            {
                var prog = FindProgress(state, state.clubs.playerClubId);
                var route = prog != null ? ClubStoryCatalog.LoadRoute(prog.clubId, prog.route) : null;
                if (route != null && !string.IsNullOrEmpty(route.MainSkill)) return route.MainSkill;
            }
            return clubSkillHook;
        }

        public static bool HasPendingAbsentNotes(GameState state)
        {
            var cs = state?.clubs;
            if (cs == null || string.IsNullOrEmpty(cs.playerClubId)) return false;
            var prog = FindProgress(state, cs.playerClubId);
            return prog?.pendingAbsentNotes != null && prog.pendingAbsentNotes.Count > 0;
        }

        public static List<string> ConsumePendingAbsentNotes(GameState state)
        {
            var result = new List<string>();
            var cs = state?.clubs;
            if (cs == null || string.IsNullOrEmpty(cs.playerClubId)) return result;
            var prog = FindProgress(state, cs.playerClubId);
            if (prog?.pendingAbsentNotes == null || prog.pendingAbsentNotes.Count == 0) return result;
            result.AddRange(prog.pendingAbsentNotes);
            prog.pendingAbsentNotes.Clear();
            return result;
        }

        // ================= การคำนวณเหตุการณ์ถัดไป (รองรับย้ายชุมนุมกลางปี) =================

        /// <summary>นับจำนวนสัปดาห์เหตุการณ์ที่ยังเหลืออยู่ในเทอมนี้ (รวมสัปดาห์ปัจจุบันถ้ายังไม่ได้เช็กชื่อ)</summary>
        static int RemainingEventWeeksInCurrentTerm(GameState state)
        {
            var cs = state?.clubs;
            if (cs?.activityWeeks == null || state.clock == null) return 0;
            int wInTerm = ClubSystem.CurrentWeekInTerm(state);
            int count = 0;
            for (int i = 0; i < cs.activityWeeks.Count; i++)
            {
                int w = cs.activityWeeks[i];
                if (w > wInTerm) count++;
                // สัปดาห์นี้ยังนับ ถ้าเหตุการณ์ของสัปดาห์นี้ยังไม่จบ (เช็กชื่อแล้วแต่ยังไม่ตอบก็ยังนับ)
                else if (w == wInTerm && cs.lastActivityDoneWeek != state.clock.week && cs.lastResolvedMondayWeek != state.clock.week)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// ดึงเหตุการณ์ถัดไปของเส้นเรื่อง หากวันจันทร์เหตุการณ์ที่เหลือในเทอมไม่พอถึงจุดพีคของเทอม (8 หรือ 16)
        /// จะข้ามเหตุการณ์ที่ติดป้าย skippable (3, 5 ในเทอม 1 · 11, 13 ในเทอม 2) อัตโนมัติ
        /// </summary>
        public static ClubStoryCatalog.EventDef PeekCurrentEvent(GameState state, ClubStoryProgress prog)
        {
            if (state == null || prog == null || prog.nextEventIndex > 16) return null;
            bool farewell = FinalYear(state, prog);

            int termInYear = ClubSystem.CurrentTermInYear(state);
            int targetEnd = termInYear == 1 ? 8 : 16;
            if (prog.nextEventIndex > targetEnd) return null;
            int remWeeks = Math.Max(1, RemainingEventWeeksInCurrentTerm(state));

            // นับจำนวนเหตุการณ์ตั้งแต่ nextEventIndex ถึง targetEnd แล้วข้ามเหตุการณ์ที่ข้ามได้ถ้าสัปดาห์ไม่พอ
            // ไม่แก้ค่าใน prog (ฟังก์ชันนี้ถูกเรียกตอนวาดหน้าจอ) ค่าจะขยับจริงตอนตอบหรือขาดเท่านั้น
            int idx = prog.nextEventIndex;
            int needed = targetEnd - idx + 1;
            while (needed > remWeeks && idx < targetEnd)
            {
                var cur = ClubStoryCatalog.EventFor(prog, idx, farewell);
                if (cur == null || !cur.Skippable) break;
                idx++;
                needed--;
            }

            return ClubStoryCatalog.EventFor(prog, idx, farewell);
        }

        // ================= การแทนค่าชื่อและข้อความในฉาก =================

        public static void ResolveSpeaker(
            GameState state,
            ClubStoryProgress prog,
            string speakerRole,
            out string displayName,
            out Student student,
            out Teacher teacher,
            out bool roleExists)
        {
            student = null;
            teacher = null;
            roleExists = false;
            displayName = Loc.Get("game.club.story.speaker_fallback");

            if (state == null || prog == null) return;
            EnsureCastAssigned(state, prog);

            switch (speakerRole)
            {
                case "advisor":
                    teacher = ClubSystem.AdvisorOf(state, prog.clubId);
                    if (teacher != null)
                    {
                        roleExists = true;
                        displayName = GameText.TeacherName(teacher);
                    }
                    break;
                case "captain":
                    student = ClubSystem.CaptainOf(state, prog.clubId);
                    if (student != null && student.id != (state.player?.studentId ?? -1))
                    {
                        roleExists = true;
                        displayName = GameText.Nick(student);
                    }
                    else
                    {
                        student = null;
                    }
                    break;
                case "junior":
                case "hallway":
                case "alumni":
                case "buddy":
                    student = speakerRole == "junior" ? JuniorOf(state, prog) :
                        speakerRole == "hallway" ? StudentAt(state, prog.buddyId) :
                        speakerRole == "alumni" ? StudentAt(state, prog.seniorId) : BuddyOf(state, prog);
                    if (student != null)
                    {
                        roleExists = true;
                        displayName = GameText.Nick(student);
                    }
                    break;
                case "senior":
                    student = SeniorOf(state, prog);
                    if (student != null)
                    {
                        roleExists = true;
                        displayName = GameText.Nick(student);
                    }
                    break;
            }
        }

        public static string FormatStoryText(GameState state, ClubStoryProgress prog, string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (state == null || prog == null) return raw;

            var advisor = ClubSystem.AdvisorOf(state, prog.clubId);
            var captain = ClubSystem.CaptainOf(state, prog.clubId);
            if (captain != null && captain.id == (state.player?.studentId ?? -1)) captain = null;
            var buddy = BuddyOf(state, prog);
            var senior = SeniorOf(state, prog);
            var junior = JuniorOf(state, prog);

            string advName = advisor != null ? GameText.TeacherName(advisor) : Loc.Get("game.club.story.role.advisor");
            string capName = captain != null ? GameText.Nick(captain) : Loc.Get("game.club.story.role.captain");
            string budName = buddy != null ? GameText.Nick(buddy) : Loc.Get("game.club.story.role.buddy");
            string senName = senior != null ? GameText.Nick(senior) : Loc.Get("game.club.story.role.senior");
            string clubName = ClubCatalog.DisplayName(prog.clubId);

            return raw
                .Replace("{junior}", junior != null ? GameText.Nick(junior) : Loc.Get("game.club.story.role.junior"))
                .Replace("{advisor}", advName)
                .Replace("{captain}", capName)
                .Replace("{buddy}", budName)
                .Replace("{senior}", senName)
                .Replace("{club}", clubName);
        }

        public static string ResolveNpcSpeech(GameState state, ClubStoryProgress prog, ClubStoryCatalog.EventDef ev, bool roleExists)
        {
            if (ev == null) return "";
            if (!roleExists && prog?.clubYear > 1 && !string.IsNullOrEmpty(ev.SpeechFallback))
                return FormatStoryText(state, prog, ev.SpeechFallback);
            if (prog?.flags != null && ev.SpeechOverrides.Count > 0)
            {
                for (int i = ev.SpeechOverrides.Count - 1; i >= 0; i--)
                {
                    var ov = ev.SpeechOverrides[i];
                    if (prog.flags.Contains(ov.Flag) || ov.Flag == "standing:" + prog.standing)
                    {
                        string chosen = roleExists || string.IsNullOrEmpty(ov.Fallback) ? ov.Speech : ov.Fallback;
                        if (!string.IsNullOrEmpty(chosen))
                            return FormatStoryText(state, prog, chosen);
                    }
                }
            }
            string raw = roleExists || string.IsNullOrEmpty(ev.SpeechFallback) ? ev.Speech : ev.SpeechFallback;
            return FormatStoryText(state, prog, raw);
        }

        // ================= การเลือกตัวเลือกและคำนวณผล =================

        public static bool CanAffordChoice(GameState state, ClubStoryCatalog.ChoiceDef choice)
        {
            if (choice == null || choice.ExtraEnergy <= 0) return true;
            var st = StudyPlan.Ensure(state);
            StudyPlan.RefreshStudyEnergy(state);
            return st.studyEnergy >= choice.ExtraEnergy;
        }

        public static int PlayerSkillValue(GameState state, string skillKey)
        {
            if (state?.player?.skills == null || string.IsNullOrEmpty(skillKey)) return 0;
            int idx = Array.IndexOf(GameCatalog.Skills, skillKey);
            if (idx < 0 || idx >= state.player.skills.Length) return 0;
            return state.player.skills[idx];
        }

        public static string SkillFor(ClubStoryProgress p, string skill) =>
            skill == "main" ? ClubStoryCatalog.LoadRoute(p.clubId, p.route)?.MainSkill : skill;

        public static Student Successor(GameState state, ClubStoryProgress p, string role)
        {
            var s = role == "junior" ? JuniorOf(state, p) : role == "buddy" ? BuddyOf(state, p) : null;
            return s != null && s.grade < GameCatalog.Grades ? s : null;
        }

        public static bool Available(GameState state, ClubStoryProgress p, ClubStoryCatalog.EventDef ev,
            ClubStoryCatalog.ChoiceDef choice)
        {
            if (choice.Reserve)
            {
                int visible = ev.Choices.Count(c => !c.Reserve && Available(state, p, ev, c));
                return visible < 3 || (ev.Variant != "farewell" && visible < ev.Choices.Count - 1);
            }
            if (choice.Requirement == "rel")
            {
                ResolveSpeaker(state, p, choice.Role, out _, out _, out _, out bool present);
                if (!present) return false;
            }
            return string.IsNullOrEmpty(choice.Successor) || Successor(state, p, choice.Successor) != null;
        }

        static bool MeetsRequirement(GameState state, ClubStoryProgress p, ClubStoryCatalog.ChoiceDef c)
        {
            if (c.Threshold <= 0) return true;
            if (c.Requirement == "bond") return p.bond >= c.Threshold;
            if (c.Requirement == "rel")
            {
                ResolveSpeaker(state, p, c.Role, out _, out var student, out var teacher, out bool exists);
                if (!exists) return false;
                int value = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher).trust :
                    PeopleSystem.FindOrCreateStudentRelation(state, student).close;
                return value >= c.Threshold;
            }
            return PlayerSkillValue(state, SkillFor(p, c.Skill)) >= c.Threshold;
        }

        public static EventResolution ResolveChoice(GameState state, ClubStoryCatalog.EventDef ev, int choiceIndex)
        {
            var res = new EventResolution();
            var cs = ClubSystem.Ensure(state);
            if (cs == null || ev == null || string.IsNullOrEmpty(cs.playerClubId))
            {
                res.FailReason = "invalid";
                return res;
            }
            if (UnansweredEvent(state) != ev)
            {
                res.FailReason = "invalid";
                return res;
            }
            if (choiceIndex < 0 || choiceIndex >= ev.Choices.Count)
            {
                res.FailReason = "invalid_choice";
                return res;
            }

            var choice = ev.Choices[choiceIndex];
            var prog = EnsureProgress(state, cs.playerClubId);
            if (!Available(state, prog, ev, choice))
            {
                res.FailReason = "invalid_choice";
                return res;
            }
            var st = StudyPlan.Ensure(state);
            StudyPlan.RefreshStudyEnergy(state);
            if (choice.ExtraEnergy > 0)
            {
                if (st.studyEnergy < choice.ExtraEnergy)
                {
                    res.FailReason = "no_study_energy";
                    return res;
                }
                st.studyEnergySpent += choice.ExtraEnergy;
                StudyPlan.RefreshStudyEnergy(state);
                res.ExtraEnergySpent = choice.ExtraEnergy;
            }

            ResolveSpeaker(state, prog, ev.SpeakerRole, out res.SpeakerName, out res.SpeakerStudent, out res.SpeakerTeacher, out bool speakerPresent);
            if (!speakerPresent && prog.clubYear > 1)
                ResolveSpeaker(state, prog, "advisor", out res.SpeakerName, out res.SpeakerStudent, out res.SpeakerTeacher, out _);

            bool hasSkillCheck = choice.Threshold > 0;
            res.WasSkillCheck = hasSkillCheck;
            bool passed = MeetsRequirement(state, prog, choice);
            res.Passed = passed;

            var outcome = passed ? choice.Pass : (choice.Fail ?? choice.Pass);
            if (outcome != null)
            {
                res.NpcReaction = FormatStoryText(state, prog, outcome.NpcLine);
                if (!string.IsNullOrEmpty(outcome.FlagSet) && !prog.flags.Contains(outcome.FlagSet))
                    prog.flags.Add(outcome.FlagSet);

                if (ev.Variant == "close" || ev.Variant == "farewell")
                {
                    prog.electionYear = cs.academicYear + 1;
                    prog.candidacy = ev.Variant == "close" ? outcome.FlagSet : "";
                    prog.successorId = Successor(state, prog, choice.Successor)?.id ?? -1;
                }
                ApplyEffects(state, prog, outcome.Effects, res.Deltas);
            }

            // เลื่อนไปเหตุการณ์ถัดไปในเส้นเรื่อง (ev ผ่านการข้ามเหตุการณ์ที่ข้ามได้มาแล้วจาก PeekCurrentEvent)
            prog.nextEventIndex = Math.Max(prog.nextEventIndex, ev.Index + 1);
            cs.lastActivityDoneWeek = state.clock?.week ?? 0;

            string clubName = ClubCatalog.DisplayName(cs.playerClubId);
            TurnEngine.AddFeed(state, "Star", "game.club.feed.story_done", clubName, ev.Title);
            res.Success = true;
            return res;
        }

        static void ApplyEffects(GameState state, ClubStoryProgress prog, List<ClubStoryCatalog.EffectDef> effects, List<StatDeltaItem> report)
        {
            var p = state.player;
            if (p == null || effects == null) return;

            for (int i = 0; i < effects.Count; i++)
            {
                var ef = effects[i];
                if (ef.Delta == 0) continue;

                switch (ef.Kind)
                {
                    case "skill":
                    {
                        ef.Target = SkillFor(prog, ef.Target);
                        int idx = Array.IndexOf(GameCatalog.Skills, ef.Target);
                        if (idx >= 0 && p.skills != null && idx < p.skills.Length)
                        {
                            int before = p.skills[idx];
                            p.skills[idx] = Math.Max(0, Math.Min(100, before + ef.Delta));
                            int actual = p.skills[idx] - before;
                            if (actual != 0)
                                report.Add(new StatDeltaItem
                                {
                                    Icon = SkillIcon(ef.Target),
                                    Label = Loc.Get("game.cev.skill." + ef.Target),
                                    Delta = actual
                                });
                        }
                        break;
                    }
                    case "study":
                    {
                        int before = p.study;
                        p.study = Math.Max(0, Math.Min(100, before + ef.Delta));
                        int actual = p.study - before;
                        if (actual != 0)
                            report.Add(new StatDeltaItem { Icon = LineIconKind.Book, Label = Loc.Get("game.stat.study"), Delta = actual });
                        break;
                    }
                    case "hap":
                    {
                        int actual = TurnEngine.AddHappiness(p, ef.Delta);
                        if (actual != 0)
                            report.Add(new StatDeltaItem { Icon = LineIconKind.Smile, Label = Loc.Get("game.stat.happiness"), Delta = actual });
                        break;
                    }
                    case "pop":
                    {
                        int before = p.recognition;
                        p.recognition = Math.Max(0, Math.Min(100, before + ef.Delta));
                        int actual = p.recognition - before;
                        if (actual != 0)
                            report.Add(new StatDeltaItem { Icon = LineIconKind.Star, Label = Loc.Get("game.stat.popularity"), Delta = actual });
                        break;
                    }
                    case "health":
                    {
                        int before = p.health;
                        p.health = Math.Max(0, Math.Min(100, before + ef.Delta));
                        int actual = p.health - before;
                        if (actual != 0)
                            report.Add(new StatDeltaItem { Icon = LineIconKind.Heart, Label = Loc.Get("game.stat.health"), Delta = actual });
                        break;
                    }
                    case "bond":
                    {
                        int before = prog.bond;
                        prog.bond = Math.Max(0, Math.Min(100, before + ef.Delta));
                        int actual = prog.bond - before;
                        if (actual != 0)
                            report.Add(new StatDeltaItem { Icon = LineIconKind.Flag, Label = Loc.Get("game.club.bond.label"), Delta = actual });
                        break;
                    }
                    case "rel":
                    {
                        ApplyNpcRelationDelta(state, prog, ef.Target, ef.Delta, report);
                        break;
                    }
                }
            }
        }

        static void ApplyNpcRelationDelta(GameState state, ClubStoryProgress prog, string role, int delta, List<StatDeltaItem> report)
        {
            if (role == "advisor")
            {
                var t = ClubSystem.AdvisorOf(state, prog.clubId);
                if (t == null) return;
                var tr = PeopleSystem.FindOrCreateTeacherRelation(state, t);
                int before = tr.trust;
                tr.trust = Math.Max(0, Math.Min(100, before + delta));
                int actual = tr.trust - before;
                if (actual != 0)
                    report.Add(new StatDeltaItem { Icon = LineIconKind.User, Label = GameText.TeacherName(t), Delta = actual });
                return;
            }

            Student st = null;
            if (role == "captain")
            {
                st = ClubSystem.CaptainOf(state, prog.clubId);
                if (st != null && st.id == (state.player?.studentId ?? -1)) st = null;
            }
            else if (role == "junior") st = JuniorOf(state, prog);
            else if (role == "buddy") st = BuddyOf(state, prog);
            else if (role == "senior") st = SeniorOf(state, prog);

            if (st == null) return;
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, st);
            rel.known = true;
            rel.unlockedMask |= PeopleSystem.BitClub;
            int prev = rel.close;
            SocialSystem.AddClose(rel, delta);
            int act = rel.close - prev;
            if (act != 0)
                report.Add(new StatDeltaItem { Icon = LineIconKind.Users, Label = GameText.Nick(st), Delta = act });
        }

        // ================= การขาดในสัปดาห์ที่มีเหตุการณ์ =================

        /// <summary>เรียกเมื่อจบวันจันทร์ที่มีเหตุการณ์ชุมนุมและผู้เล่นไม่ได้เช็กชื่อ: เรื่องเดินต่อโดยไม่มีผู้เล่น</summary>
        public static void HandleMissedEventWeek(GameState state)
        {
            if (!IsEligibleForStory(state)) return;
            var cs = state.clubs;
            var prog = EnsureProgress(state, cs.playerClubId);
            if (prog == null || prog.nextEventIndex > 16) return;

            var ev = PeekCurrentEvent(state, prog);
            if (ev == null) return;

            string note = FormatStoryText(state, prog, ev.AbsentLine);
            if (!string.IsNullOrEmpty(note))
                prog.pendingAbsentNotes.Add(note);

            prog.bond = Math.Max(0, prog.bond - 4);

            var buddy = BuddyOf(state, prog);
            if (buddy != null)
            {
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, buddy);
                rel.known = true;
                rel.unlockedMask |= PeopleSystem.BitClub;
                SocialSystem.AddClose(rel, -2);
            }

            prog.nextEventIndex = Math.Max(prog.nextEventIndex, ev.Index + 1);
        }

        // ================= บทสรุปปลายเทอม (แทนระบบรางวัลชุมนุม) =================

        public static void PrepareTermSummary(GameState state, int finishedTerm)
        {
            var cs = state?.clubs;
            if (cs == null || string.IsNullOrEmpty(cs.playerClubId)) return;
            int termInYear = ((Math.Max(1, finishedTerm) - 1) % 2) + 1;

            var prog = IsEligibleForStory(state) ? EnsureProgress(state, cs.playerClubId) : null;
            string topFlag = "";
            if (prog?.flags != null && prog.flags.Count > 0)
            {
                var route = ClubStoryCatalog.YearRoute(prog.clubId, prog.route, prog.clubYear);
                for (int i = prog.flags.Count - 1; i >= 0; i--)
                {
                    string f = prog.flags[i];
                    if (route != null && route.FlagSummaries.ContainsKey(f))
                    {
                        topFlag = f;
                        break;
                    }
                }
            }

            bool farewell = prog != null && prog.clubYear > 1 && termInYear == 2 && FinalYear(state, prog);
            if (termInYear == 2 && prog != null && prog.completedYear != cs.academicYear)
            {
                prog.completedYear = cs.academicYear;
                prog.yearsInClub++;
                if (farewell)
                {
                    var heir = prog.electionYear == cs.academicYear + 1 ? StudentAt(state, prog.successorId) : null;
                    string club = ClubCatalog.DisplayName(prog.clubId);
                    prog.yearbookLine = heir == null ? Loc.Format("game.club.story.goodbye", club) :
                        Loc.Format("game.club.story.heir", club, GameText.Nick(heir));
                }
            }
            cs.pendingTermSummary = new PendingClubSummary
            {
                clubYear = prog?.clubYear ?? 1,
                farewell = farewell,
                active = true,
                clubId = cs.playerClubId,
                route = prog?.route ?? "",
                termInYear = termInYear,
                bond = prog != null ? prog.bond : GameCatalog.ClubStartBond,
                topFlag = topFlag,
                attendedCount = cs.attendedCount,
                totalSessions = GameCatalog.ClubSessionsPerTerm,
                passed = cs.attendedCount >= GameCatalog.ClubPassMinSessions
            };
        }

        public static bool HasPendingTermSummary(GameState state) =>
            state?.clubs?.pendingTermSummary != null && state.clubs.pendingTermSummary.active;

        public static void DismissTermSummary(GameState state)
        {
            if (state?.clubs?.pendingTermSummary != null)
                state.clubs.pendingTermSummary.active = false;
        }

        public static string BuildTermSummaryText(GameState state, PendingClubSummary summary, out string flagAddOn)
        {
            flagAddOn = "";
            if (summary == null || string.IsNullOrEmpty(summary.clubId)) return "";

            string tier = summary.bond < 40 ? "low" : summary.bond < 70 ? "mid" : "high";
            var prog = FindProgress(state, summary.clubId);
            var route = ClubStoryCatalog.YearRoute(summary.clubId, summary.route, summary.clubYear);
            string key = summary.termInYear + "_" + tier;

            string mainText = "";
            if (route != null && route.Summaries.TryGetValue(key, out string raw))
                mainText = FormatStoryText(state, prog, raw);
            else
                mainText = Loc.Format("game.club.summary.fallback." + tier, ClubCatalog.DisplayName(summary.clubId));

            if (route != null && !string.IsNullOrEmpty(summary.topFlag)
                && route.FlagSummaries.TryGetValue(summary.topFlag, out string flagRaw))
            {
                flagAddOn = FormatStoryText(state, prog, flagRaw);
            }

            if (summary.farewell && !string.IsNullOrEmpty(prog?.yearbookLine))
                mainText += "\n" + prog.yearbookLine;
            return mainText;
        }

        public static LineIconKind SkillIcon(string skillKey)
        {
            switch (skillKey)
            {
                case "speech": return LineIconKind.Mic;
                case "leadership": return LineIconKind.Flag;
                case "sports": return LineIconKind.Bolt;
                case "arts": return LineIconKind.Palette;
                case "cunning": return LineIconKind.Sliders;
                default: return LineIconKind.Star;
            }
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                if (s != null)
                    for (int i = 0; i < s.Length; i++)
                        h = h * 31 + s[i];
                return h;
            }
        }
    }
}
