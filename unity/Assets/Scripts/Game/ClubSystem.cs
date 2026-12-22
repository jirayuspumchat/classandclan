using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบชุมนุมเต็มสเกล (90 ชุมนุม · 3,600 คน):
    /// - กระจายครูที่ปรึกษา + ประธานชมรม + สมาชิก NPC 3,600 คนอย่างสมจริง
    /// - ลงทะเบียนแบบจับเวลาสด 30 วินาที ที่ NPC ทยอยตัดสินใจเลือกเข้าชุมนุมแบบเรียลไทม์
    /// - หมดเวลา → เข้าชุมนุมกลางและเปิดโอกาสเลือกใหม่สัปดาห์หน้า (W2 Add/Drop)
    /// - ชุมนุมเต็ม/คัดตัวไม่ผ่าน → ถามลงชื่อสำรอง (Waitlist) + ขอครู/รุ่นพี่ขยายโควตาพิเศษ
    /// - เช็คชื่อทุกวันจันทร์ในหน้าการเรียน (1–2 📘) · นับ 17 ครั้ง/เทอม · เกณฑ์ 80% (>=14 ครั้ง = ผ, <14 = มผ)
    /// - กิจกรรมพิเศษรายสัปดาห์ 5 สัปดาห์/เทอม เชื่อมทักษะ เพื่อนร่วมชุมนุมต่างห้อง และครูที่ปรึกษา
    /// </summary>
    public static partial class ClubSystem
    {
        public sealed class LiveNpcEntry
        {
            public int StudentId;
            public float EnrollAtSec;
            public string[] RankedClubs;
            public bool Enrolled;
        }

        public sealed class LiveTickerEvent
        {
            public string Kind;        // "near_full" · "full" · "friend_joined"
            public string ClubId;
            public int StudentId = -1;
            public int SeatsLeft;
        }

        public sealed class LiveRegistrationSession
        {
            public readonly List<LiveNpcEntry> Queue = new List<LiveNpcEntry>();
            public readonly Dictionary<string, List<int>> FriendTargets = new Dictionary<string, List<int>>();
            public readonly Dictionary<string, List<int>> FriendJoined = new Dictionary<string, List<int>>();
            public readonly HashSet<string> NotifiedNearFull = new HashSet<string>();
            public readonly HashSet<string> NotifiedFull = new HashSet<string>();
            /// <summary>ที่นั่งที่มีคนจองไว้แล้วตอนเปิดหน้าลงทะเบียน (รุ่นพี่สิทธิ์ต่ออายุ) ใช้แสดงผลให้เริ่มจาก 0</summary>
            public readonly Dictionary<string, int> PreSeated = new Dictionary<string, int>();
            public int NextIndex;
            public int ActiveApplicants;
            public bool Finalized;
            internal RankContext Ctx;
        }

        public sealed class CheckInOutcome
        {
            public bool Success;
            public string FailReason = "";
            public int StudyCost;
            public bool TriggersStoryEvent;
            public ClubStoryCatalog.EventDef PendingEvent;
            public List<string> AbsentNotes = new List<string>();
            public string SkillGained = "";
            public int SkillDelta;
            public int HappinessDelta;
            public int MetStudentId = -1;
            public int MetStudentCloseDelta;
            public int TeacherBondDelta;
        }

        // ================= การตั้งต้นและการเข้าถึงข้อมูล =================

        public static ClubState Ensure(GameState state)
        {
            if (state == null) return null;
            if (state.clubs == null) state.clubs = new ClubState();
            var cs = state.clubs;
            if (cs.overrideTriedClubs == null) cs.overrideTriedClubs = new List<string>();
            if (cs.activityWeeks == null) cs.activityWeeks = new List<int>();
            if (cs.runtimes == null) cs.runtimes = new List<ClubRuntime>();
            if (cs.stories == null) cs.stories = new List<ClubStoryProgress>();
            if (cs.pendingTermSummary == null) cs.pendingTermSummary = new PendingClubSummary();
            if (cs.academicYear <= 0) cs.academicYear = Math.Max(1, ((CurrentTermNumber(state) - 1) / 2) + 1);

            var all = ClubCatalog.All;
            if (all.Count > 0 && cs.runtimes.Count != all.Count)
                SyncRuntimes(state);

            int termNumber = CurrentTermNumber(state);
            if (cs.activityWeeks.Count < GameCatalog.ClubEventsPerTerm)
                RollActivityWeeks(state, termNumber);
            if (termNumber % 2 == 0 && cs.attendanceTerm == termNumber)
                ExtendStoryScheduleIfNeeded(state, cs);

            if (!cs.initialized && state.world?.students != null && state.world.students.Count > 0)
            {
                cs.initialized = true;
                // เมื่อเริ่มเกมใหม่ (W1 เทอม 1) ยังไม่ต้องยัด NPC ครบทุกคนทันที — เตรียมรุ่นพี่ ม.2–ม.6 จองก่อน แล้วให้คลื่นสดทำงานตอนผู้เล่นเปิดลงทะเบียน
                bool isFreshTerm1W1 = CurrentTermNumber(state) == 1 && CurrentWeekInTerm(state) == 1 && cs.registeredYear == 0;
                if (isFreshTerm1W1)
                    SeatReturningSeniorsOnly(state);
                else
                    AssignAllNpcClubsImmediately(state);
            }
            return cs;
        }

        public static void InitializeSchoolClubs(GameState state)
        {
            if (state == null) return;
            state.clubs = new ClubState { academicYear = 1, attendanceTerm = 1 };
            Ensure(state);
        }

        static void SyncRuntimes(GameState state)
        {
            var cs = state.clubs;
            var existing = new Dictionary<string, ClubRuntime>();
            foreach (var r in cs.runtimes)
                if (r != null && !string.IsNullOrEmpty(r.id) && !existing.ContainsKey(r.id))
                    existing[r.id] = r;

            var teachers = state.world?.teachers ?? new List<Teacher>();
            var rng = new Random(unchecked(state.seed * 1319 + cs.academicYear * 97));

            // จัดกลุ่มครูตามหมวดวิชาเพื่อจับคู่เป็นที่ปรึกษาชุมนุมอย่างสมจริง
            var bySubj = new Dictionary<string, List<int>>();
            var generalPool = new List<int>();
            for (int i = 0; i < teachers.Count; i++)
            {
                var t = teachers[i];
                if (t == null) continue;
                generalPool.Add(t.id);
                if (!string.IsNullOrEmpty(t.subject))
                {
                    if (!bySubj.TryGetValue(t.subject, out var list))
                        bySubj[t.subject] = list = new List<int>();
                    list.Add(t.id);
                }
            }
            var usedCount = new Dictionary<int, int>();

            cs.runtimes.Clear();
            foreach (var def in ClubCatalog.All)
            {
                if (existing.TryGetValue(def.Id, out var old))
                {
                    if (old.advisorId < 0 && generalPool.Count > 0)
                        old.advisorId = PickAdvisorTeacher(def, bySubj, generalPool, usedCount, rng);
                    cs.runtimes.Add(old);
                    continue;
                }
                int advisorId = PickAdvisorTeacher(def, bySubj, generalPool, usedCount, rng);
                cs.runtimes.Add(new ClubRuntime
                {
                    id = def.Id,
                    advisorId = advisorId,
                    captainId = -1,
                    extraCapacity = 0,
                    memberCount = 0,
                    dissolved = false,
                });
            }
        }

        static int PickAdvisorTeacher(
            ClubCatalog.ClubDef def,
            Dictionary<string, List<int>> bySubj,
            List<int> generalPool,
            Dictionary<int, int> usedCount,
            Random rng)
        {
            if (generalPool.Count == 0) return -1;
            string subjKey = def.Category;
            if (subjKey == ClubCatalog.CatHsElective)
            {
                if (def.TrackAffinity == "sci_group") subjKey = "science";
                else if (def.TrackAffinity == CurriculumCatalog.TrackArtsMath) subjKey = "math";
                else if (def.TrackAffinity == CurriculumCatalog.TrackArtsSocial) subjKey = "social";
                else if (def.TrackAffinity == CurriculumCatalog.TrackArtsGeneral) subjKey = "arts";
                else subjKey = "english";
            }

            var pool = bySubj.TryGetValue(subjKey, out var sp) && sp.Count > 0 ? sp : generalPool;
            int minUse = int.MaxValue;
            foreach (int id in pool)
            {
                int u = usedCount.TryGetValue(id, out int c) ? c : 0;
                if (u < minUse) minUse = u;
            }
            var leastUsed = pool.Where(id => (usedCount.TryGetValue(id, out int c) ? c : 0) == minUse).ToList();
            int picked = leastUsed[rng.Next(leastUsed.Count)];
            usedCount[picked] = minUse + 1;
            return picked;
        }

        public static ClubRuntime RuntimeOf(GameState state, string clubId)
        {
            if (state?.clubs?.runtimes == null || string.IsNullOrEmpty(clubId)) return null;
            for (int i = 0; i < state.clubs.runtimes.Count; i++)
                if (state.clubs.runtimes[i].id == clubId)
                    return state.clubs.runtimes[i];
            return null;
        }

        public static Teacher AdvisorOf(GameState state, string clubId)
        {
            var rt = RuntimeOf(state, clubId);
            if (rt == null || rt.advisorId < 0 || state?.world?.teachers == null) return null;
            if (rt.advisorId < state.world.teachers.Count && state.world.teachers[rt.advisorId].id == rt.advisorId)
                return state.world.teachers[rt.advisorId];
            return state.world.teachers.FirstOrDefault(t => t != null && t.id == rt.advisorId);
        }

        public static Student CaptainOf(GameState state, string clubId)
        {
            var rt = RuntimeOf(state, clubId);
            if (rt == null || rt.captainId < 0 || state?.world?.students == null) return null;
            if (rt.captainId < state.world.students.Count) return state.world.students[rt.captainId];
            return null;
        }

        public static int EffectiveCapacity(ClubCatalog.ClubDef def, ClubRuntime rt) =>
            (def?.BaseCapacity ?? 40) + (rt?.extraCapacity ?? 0);

        public static int SeatsLeft(ClubCatalog.ClubDef def, ClubRuntime rt) =>
            Math.Max(0, EffectiveCapacity(def, rt) - (rt?.memberCount ?? 0));

        public static int CurrentTermNumber(GameState state) =>
            ((Math.Max(1, state?.clock?.week ?? 1) - 1) / GameCatalog.TermWeeks) + 1;

        public static int CurrentTermInYear(GameState state) =>
            ((CurrentTermNumber(state) - 1) % 2) + 1;

        public static int CurrentWeekInTerm(GameState state) =>
            ((Math.Max(1, state?.clock?.week ?? 1) - 1) % GameCatalog.TermWeeks) + 1;

        public static int PlayerGrade(GameState state) =>
            state?.MyRoom != null ? state.MyRoom.grade : (state?.character?.grade ?? 1);

        public static bool IsActiveClubWeek(int weekInTerm) =>
            weekInTerm >= 2 && weekInTerm <= 19 && weekInTerm != GameCatalog.MidtermWeekInTerm;

        public static bool NeedsRegistrationNow(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null) return false;
            return cs.registeredYear != cs.academicYear || string.IsNullOrEmpty(cs.playerClubId);
        }

        public static bool IsAddDropWindowOpen(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null) return false;
            int termInYr = CurrentTermInYear(state);
            int weekInTerm = CurrentWeekInTerm(state);
            return termInYr == 1 && weekInTerm == 2 && !cs.addDropUsed && cs.registeredYear == cs.academicYear;
        }

        public static bool CanCheckInToday(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null || state.clock == null) return false;
            if (state.clock.day != 0) return false; // เฉพาะวันจันทร์
            if (string.IsNullOrEmpty(cs.playerClubId)) return false;
            int wInTerm = CurrentWeekInTerm(state);
            if (!IsActiveClubWeek(wInTerm)) return false;
            return cs.lastCheckedWeek != state.clock.week;
        }

        public static bool CheckedInThisWeek(GameState state)
        {
            var cs = state?.clubs;
            return cs != null && state.clock != null && cs.lastCheckedWeek == state.clock.week;
        }

        public static bool IsSpecialActivityToday(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null || state.clock == null || state.clock.day != 0) return false;
            int wInTerm = CurrentWeekInTerm(state);
            return IsActiveClubWeek(wInTerm) && cs.activityWeeks.Contains(wInTerm);
        }

        public static int SessionsElapsedSoFar(GameState state)
        {
            int wInTerm = CurrentWeekInTerm(state);
            int count = 0;
            for (int w = 2; w < wInTerm; w++)
                if (IsActiveClubWeek(w)) count++;
            if (IsActiveClubWeek(wInTerm) && (CheckedInThisWeek(state) || (state.clock != null && state.clock.day > 0)))
                count++;
            return count;
        }

        public static int RemainingAbsencesAllowed(GameState state)
        {
            var cs = Ensure(state);
            int maxAbs = GameCatalog.ClubSessionsPerTerm - GameCatalog.ClubPassMinSessions; // 3
            return Math.Max(0, maxAbs - (cs?.absentCount ?? 0));
        }

        public static bool IsLockedFailThisTerm(GameState state)
        {
            var cs = Ensure(state);
            int maxAbs = GameCatalog.ClubSessionsPerTerm - GameCatalog.ClubPassMinSessions;
            return (cs?.absentCount ?? 0) > maxAbs;
        }

        public static int AttendancePercent(GameState state)
        {
            // อัตราเข้าเรียนจากคาบที่ผ่านมาแล้ว (เข้า + ขาด) ไม่ใช่หารด้วย 17 คาบทั้งเทอม ที่ทำให้ต้นเทอมดูเหมือนจะตก
            var cs = Ensure(state);
            int att = cs?.attendedCount ?? 0;
            int held = att + (cs?.absentCount ?? 0);
            if (held <= 0) return 100;
            return (int)Math.Round(att * 100.0 / held, MidpointRounding.AwayFromZero);
        }

        public static void RollActivityWeeks(GameState state, int termNumber)
        {
            var cs = state?.clubs;
            if (cs == null) return;
            cs.activityWeeks.Clear();
            var rng = new Random(unchecked((state?.seed ?? 1) * 4129 + termNumber * 313));
            // สุ่ม 8 จาก 17 วันจันทร์ที่มีคาบชุมนุม (W2–W9, W11–W19 เว้น W10 สอบกลางภาค)
            var pool = new List<int>(GameCatalog.ClubSessionsPerTerm);
            for (int w = 2; w <= 19; w++)
                if (IsActiveClubWeek(w)) pool.Add(w);

            // Fisher-Yates shuffle แล้วเลือก 8 สัปดาห์แรก
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }
            int pick = GameCatalog.ClubEventsPerTerm;
            if (termNumber % 2 == 0 && ClubStorySystem.IsEligibleForStory(state))
            {
                var progress = ClubStorySystem.FindProgress(state, cs.playerClubId);
                // A late enrolment can leave more required events than fit in eight Mondays.
                // The optional term-two events can still be skipped when the story reaches them.
                if (progress != null && progress.nextEventIndex <= GameCatalog.ClubEventsPerTerm)
                {
                    int remainingEvents = GameCatalog.ClubEventsPerTerm * 2 - progress.nextEventIndex + 1;
                    pick = Math.Max(pick, remainingEvents - 2);
                }
            }
            pick = Math.Min(pick, pool.Count);
            for (int i = 0; i < pick; i++)
                cs.activityWeeks.Add(pool[i]);
            cs.activityWeeks.Sort();
        }

        static void ExtendStoryScheduleIfNeeded(GameState state, ClubState cs)
        {
            if (state.clock == null || !ClubStorySystem.IsEligibleForStory(state)) return;
            var progress = ClubStorySystem.FindProgress(state, cs.playerClubId);
            if (progress == null || progress.nextEventIndex > GameCatalog.ClubEventsPerTerm * 2) return;

            // Older saves may already be in term two with only eight dates on the calendar.
            // Keep past dates and use open Mondays for any required events that would not fit.
            int required = GameCatalog.ClubEventsPerTerm * 2 - progress.nextEventIndex + 1;
            if (progress.nextEventIndex <= 11) required--;
            if (progress.nextEventIndex <= 13) required--;
            int firstWeek = CurrentWeekInTerm(state);
            if (state.clock.day != 0 || cs.lastActivityDoneWeek == state.clock.week ||
                cs.lastResolvedMondayWeek == state.clock.week)
                firstWeek++;

            int extra = required - cs.activityWeeks.Count(week => week >= firstWeek);
            if (extra <= 0) return;
            for (int week = firstWeek; week <= 19 && extra > 0; week++)
            {
                if (!IsActiveClubWeek(week) || cs.activityWeeks.Contains(week)) continue;
                cs.activityWeeks.Add(week);
                extra--;
            }
            cs.activityWeeks.Sort();
        }

        // ================= การกระจาย NPC 3,600 คน + คลื่นลงทะเบียนสด 30 วินาที =================

        static void SeatReturningSeniorsOnly(GameState state)
        {
            var cs = state.clubs;
            var students = state.world?.students;
            if (students == null) return;

            var rtMap = BuildRuntimeMap(cs);
            foreach (var rt in cs.runtimes)
            {
                rt.memberCount = 0;
                rt.dissolved = false;
                rt.captainId = -1;
            }

            var rng = new Random(unchecked(state.seed * 6131 + cs.academicYear * 199));
            var ctx = new RankContext { RtMap = rtMap, Advisors = BuildRankContext(state, rtMap).Advisors };
            int playerId = state.player?.studentId ?? -1;

            foreach (var s in students)
            {
                if (s == null || s.id == playerId) continue;
                if (s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0 || s.grade == 1)
                {
                    // จบแล้ว/ไม่อยู่ หรือ ม.1 เข้าใหม่ ยังไม่มีสิทธิ์จองก่อน
                    s.club = "";
                    s.clubRole = "";
                    s.clubYears = 0;
                    continue;
                }

                var prev = ClubCatalog.Find(s.club);
                bool hasHistory = prev != null && s.clubYears > 0;
                ClubCatalog.ClubDef chosen = null;
                int fit = s.clubFit;
                int years = s.clubYears;

                if (hasHistory)
                {
                    // อยู่ต่อตามความพอใจ: พอใจมาก ~84% พอใจน้อย ~26% (ชุมนุมเดิมต้องยังรับชั้นนี้และตรงสาย)
                    double renewChance = 0.12 + Math.Max(0, Math.Min(100, s.clubFit)) / 100.0 * 0.72;
                    if (prev.AllowsGrade(s.grade) && ElectiveOk(s, prev) && rng.NextDouble() < renewChance)
                    {
                        chosen = prev;
                        years = s.clubYears + 1;
                    }
                }
                else if (rng.NextDouble() < 0.46)
                {
                    // เริ่มเกมใหม่: ยังไม่มีประวัติชุมนุม จำลองรุ่นพี่ที่อยู่ชุมนุมที่ชอบมาก่อนแล้ว
                    var ranked = RankClubsForNpc(state, s, rng, 3, ctx);
                    var pick = ranked.Select(ClubCatalog.Find).FirstOrDefault(d => d != null && NpcPassesAudition(state, s, d, ctx));
                    if (pick != null)
                    {
                        chosen = pick;
                        fit = FitFromRank(Array.IndexOf(ranked, pick.Id));
                        years = 1 + rng.Next(Math.Max(1, s.grade - 1));
                    }
                }

                if (chosen != null && rtMap.TryGetValue(chosen.Id, out var crt))
                {
                    // กันไม่ให้รุ่นพี่จองเกิน 60% ของโควตา เพื่อให้ตอนเปิดลงทะเบียนสดยังมีที่นั่งให้เด็กใหม่แย่ง
                    int seniorCap = Math.Max(8, (int)(EffectiveCapacity(chosen, crt) * 0.60f));
                    if (crt.memberCount < seniorCap)
                    {
                        s.club = chosen.Id;
                        s.clubRole = "member";
                        s.clubFit = fit;
                        s.clubYears = years;
                        crt.memberCount++;
                        continue;
                    }
                }
                s.club = "";
                s.clubRole = "";
                s.clubYears = 0;
            }

            AppointCaptains(state);
            cs.waveFinalized = false;
        }

        /// <summary>สร้างเซสชันลงทะเบียนสด 30 วินาที: เตรียมคิว NPC ทั้งหมดที่ยังไม่มีชุมนุมให้ทยอยตัดสินใจและกดเข้าทีละระลอก</summary>
        public static LiveRegistrationSession BeginLiveRegistration(GameState state)
        {
            var cs = Ensure(state);
            var session = new LiveRegistrationSession();
            var students = state.world?.students;
            if (students == null) return session;

            // ถ้าย้อนกลับมาเปิดใหม่ในปีที่ยังไม่ปิดคลื่น ให้เริ่มจากรุ่นพี่ที่จองก่อน
            if (!cs.waveFinalized)
                RecountMembers(state);

            foreach (var r in cs.runtimes)
                if (r != null && !string.IsNullOrEmpty(r.id)) session.PreSeated[r.id] = r.memberCount;

            var rng = new Random(unchecked(state.seed * 8831 + cs.academicYear * 317 + (state.clock?.week ?? 1) * 19));
            var ctx = BuildRankContext(state, BuildRuntimeMap(cs));
            int playerId = state.player?.studentId ?? -1;

            // หาเพื่อนสนิท/เพื่อนร่วมห้องของผู้เล่นไว้แจ้งเตือนใน UI
            var closeIds = new HashSet<int>();
            if (state.relations != null)
            {
                foreach (var r in state.relations)
                    if (r != null && r.teacher < 0 && r.student >= 0 && r.student != playerId && r.close >= 20)
                        closeIds.Add(r.student);
            }
            if (state.Me != null && state.Me.friend >= 0) closeIds.Add(state.Me.friend);

            // สะสมเพื่อนที่จองอยู่เดิมแล้ว
            foreach (int cid in closeIds)
            {
                if (cid < 0 || cid >= students.Count) continue;
                var st = students[cid];
                if (st != null && !string.IsNullOrEmpty(st.club))
                    AddMapList(session.FriendJoined, st.club, cid);
            }

            foreach (var s in students)
            {
                if (s == null || s.id == playerId) continue;
                if (s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (!string.IsNullOrEmpty(s.club)) continue;

                string[] ranked = RankClubsForNpc(state, s, rng, 0, ctx);
                if (ranked.Length == 0) continue;

                var topDef = ClubCatalog.Find(ranked[0]);
                // กระจายเวลาการตัดสินใจของ NPC บนเส้นเวลา 60 หน่วย แล้วค่อยย่อลงเท่าเวลาลงทะเบียนจริงด้านล่าง:
                // - ชมรมฮิต/เต็มไว + เด็กสายตื่นตัว (J / diligence สูง / กิจกรรม / กีฬา) ตัดสินใจไวใน 1.5–28 วิ
                // - เด็กทั่วไป 14–48 วิ · เด็กชิล/ขี้เกียจ 34–58.5 วิ
                float baseSec;
                if (topDef != null && topDef.AccessKind == ClubCatalog.AccessFastFill)
                    baseSec = 1.2f + (float)rng.NextDouble() * 26f;
                else if (topDef != null && topDef.AccessKind == ClubCatalog.AccessAudition)
                    baseSec = 3.0f + (float)rng.NextDouble() * 32f;
                else if (topDef != null && topDef.AccessKind == ClubCatalog.AccessOverflow)
                    baseSec = 28f + (float)rng.NextDouble() * 30f;
                else
                    baseSec = 10f + (float)rng.NextDouble() * 44f;

                if (s.diligence >= 68) baseSec *= 0.78f;
                else if (s.diligence <= 35) baseSec = Math.Min(58.5f, baseSec * 1.22f);

                float enrollAt = Math.Max(0.4f, Math.Min(58.8f, baseSec));
                session.Queue.Add(new LiveNpcEntry
                {
                    StudentId = s.id,
                    EnrollAtSec = enrollAt,
                    RankedClubs = ranked,
                });

                if (closeIds.Contains(s.id))
                    AddMapList(session.FriendTargets, ranked[0], s.id);
            }

            // เพื่อนสนิทตัดสินใจใกล้ ๆ กัน: คนที่ช้ากว่ากดตามหลังเพื่อนไม่เกิน 4 วินาที จะได้เห็นว่าเพื่อนเลือกอะไร
            var byStudent = new Dictionary<int, LiveNpcEntry>(session.Queue.Count);
            foreach (var e in session.Queue) byStudent[e.StudentId] = e;
            foreach (var e in session.Queue)
            {
                var s = students[e.StudentId];
                if (s.friend < 0 || s.friend < e.StudentId || !byStudent.TryGetValue(s.friend, out var fe)) continue;
                var (early, late) = e.EnrollAtSec <= fe.EnrollAtSec ? (e, fe) : (fe, e);
                late.EnrollAtSec = Math.Min(late.EnrollAtSec, Math.Min(58.8f, early.EnrollAtSec + 0.5f + (float)rng.NextDouble() * 3.5f));
            }

            // ย่อเส้นเวลา 60 หน่วยให้พอดีเวลาลงทะเบียน (30 วินาที = NPC แย่งที่นั่งเร็วขึ้น 2 เท่า) ลำดับก่อนหลังเหมือนเดิม
            foreach (var e in session.Queue) e.EnrollAtSec *= GameCatalog.ClubRegistrationSeconds / 60f;

            session.Queue.Sort((a, b) => a.EnrollAtSec.CompareTo(b.EnrollAtSec));
            session.ActiveApplicants = session.Queue.Count;
            session.Ctx = ctx;
            return session;
        }

        /// <summary>ช่วงเวลา (วินาที) ที่ที่นั่งของรุ่นพี่ซึ่งจองไว้แล้วค่อย ๆ ขึ้นบนการ์ดหลังกดเริ่มจับเวลา</summary>
        public const float PreSeatRevealSeconds = 5f;

        /// <summary>
        /// จำนวนสมาชิกที่แสดงบนการ์ดตอนลงทะเบียนสด: ก่อนกดเริ่มเป็น 0 (ยกเว้นคนที่เข้าระหว่างคลื่นนี้แล้ว)
        /// หลังเริ่มจับเวลา ที่นั่งรุ่นพี่ที่จองไว้ค่อย ๆ ขึ้นใน 5 วินาทีแรก ชุมนุมที่เต็มจริงแสดงเต็มเสมอ
        /// ไม่มีเซสชัน (Add/Drop) หรือปิดคลื่นแล้ว ใช้จำนวนจริง
        /// </summary>
        public static int DisplayedMemberCount(LiveRegistrationSession session, ClubRuntime rt, int capacity, float elapsedSec, bool running)
        {
            if (rt == null) return 0;
            if (session == null || session.Finalized || rt.memberCount >= capacity) return rt.memberCount;
            session.PreSeated.TryGetValue(rt.id, out int pre);
            pre = Math.Min(pre, rt.memberCount);
            float t = running ? Math.Max(0f, Math.Min(1f, elapsedSec / PreSeatRevealSeconds)) : 0f;
            float eased = 1f - (1f - t) * (1f - t);
            return rt.memberCount - pre + (int)Math.Round(pre * eased);
        }

        /// <summary>เดินคลื่นการตัดสินใจของ NPC ตามเวลาจริงที่ผ่านไปในหน้าต่างจับเวลา</summary>
        public static int TickLiveRegistration(
            GameState state,
            LiveRegistrationSession session,
            float elapsedSec,
            List<LiveTickerEvent> outEvents)
        {
            if (state == null || session == null || session.Finalized) return 0;
            var cs = state.clubs;
            var students = state.world?.students;
            if (cs == null || students == null) return 0;

            if (session.Ctx == null) session.Ctx = BuildRankContext(state, BuildRuntimeMap(cs));
            var ctx = session.Ctx;
            var rtMap = ctx.RtMap;
            int seatedNow = 0;

            while (session.NextIndex < session.Queue.Count && session.Queue[session.NextIndex].EnrollAtSec <= elapsedSec)
            {
                var entry = session.Queue[session.NextIndex++];
                if (entry.Enrolled) continue;
                if (entry.StudentId < 0 || entry.StudentId >= students.Count) continue;
                var s = students[entry.StudentId];
                if (s == null || !string.IsNullOrEmpty(s.club))
                {
                    entry.Enrolled = true;
                    continue;
                }

                // จัดอันดับใหม่ตอนกดจริง: เห็นเพื่อนสนิทและแก๊งที่เลือกไปแล้ว
                entry.RankedClubs = RankClubsForNpc(state, s, NpcRng(state, s, 1), 0, ctx);
                string chosenId = SeatSingleNpc(state, s, entry.RankedClubs, rtMap, ctx);
                entry.Enrolled = true;
                seatedNow++;

                if (!string.IsNullOrEmpty(chosenId) && rtMap.TryGetValue(chosenId, out var rt))
                {
                    var def = ClubCatalog.Find(chosenId);
                    int left = SeatsLeft(def, rt);

                    // ตรวจว่าใช่เพื่อนที่ผู้เล่นรู้จักไหม
                    bool isFriend = session.FriendTargets.Values.Any(l => l.Contains(s.id));
                    if (isFriend)
                    {
                        AddMapList(session.FriendJoined, chosenId, s.id);
                        outEvents?.Add(new LiveTickerEvent { Kind = "friend_joined", ClubId = chosenId, StudentId = s.id, SeatsLeft = left });
                    }

                    if (left == 0 && session.NotifiedFull.Add(chosenId))
                        outEvents?.Add(new LiveTickerEvent { Kind = "full", ClubId = chosenId, SeatsLeft = 0 });
                    else if (left > 0 && left <= 3 && session.NotifiedNearFull.Add(chosenId))
                        outEvents?.Add(new LiveTickerEvent { Kind = "near_full", ClubId = chosenId, SeatsLeft = left });
                }
            }

            session.ActiveApplicants = Math.Max(0, session.Queue.Count - session.NextIndex);
            return seatedNow;
        }

        /// <summary>ปิดคลื่นลงทะเบียนสด: จัดสรร NPC ที่ยังเหลือเข้าชุมนุมครบทุกคน ยุบชุมนุมที่คนน้อยกว่าเกณฑ์ และตั้งประธานชมรม</summary>
        public static void FinalizeLiveRegistration(GameState state, LiveRegistrationSession session)
        {
            var cs = Ensure(state);
            if (cs == null) return;
            var students = state.world?.students;
            if (students == null) return;

            var finCtx = session?.Ctx ?? BuildRankContext(state, BuildRuntimeMap(cs));
            var rtMap = finCtx.RtMap;
            int playerId = state.player?.studentId ?? -1;

            if (session != null && !session.Finalized)
            {
                while (session.NextIndex < session.Queue.Count)
                {
                    var entry = session.Queue[session.NextIndex++];
                    if (entry.Enrolled || entry.StudentId == playerId) continue;
                    if (entry.StudentId < 0 || entry.StudentId >= students.Count) continue;
                    var s = students[entry.StudentId];
                    if (s == null || !string.IsNullOrEmpty(s.club)) continue;
                    entry.RankedClubs = RankClubsForNpc(state, s, NpcRng(state, s, 1), 0, finCtx);
                    SeatSingleNpc(state, s, entry.RankedClubs, rtMap, finCtx);
                    entry.Enrolled = true;
                }
                session.ActiveApplicants = 0;
                session.Finalized = true;
            }

            // เก็บตก NPC ที่ยังไม่มีชุมนุมทั้งหมด
            var rng = new Random(unchecked(state.seed * 4517 + cs.academicYear * 61));
            foreach (var s in students)
            {
                if (s == null || s.id == playerId) continue;
                if (s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (!string.IsNullOrEmpty(s.club)) continue;
                var ranked = RankClubsForNpc(state, s, rng, 0, finCtx);
                SeatSingleNpc(state, s, ranked, rtMap, finCtx);
            }

            DissolveUnderfilledClubs(state, rtMap, finCtx, rng);
            RecountMembers(state);
            AppointCaptains(state);
            cs.waveFinalized = true;
            if (ClubStorySystem.IsEligibleForStory(state)) ClubStorySystem.EnsureProgress(state, cs.playerClubId);
        }

        public static void AssignAllNpcClubsImmediately(GameState state)
        {
            SeatReturningSeniorsOnly(state);
            var session = BeginLiveRegistration(state);
            FinalizeLiveRegistration(state, session);
        }


        static void DissolveUnderfilledClubs(GameState state, Dictionary<string, ClubRuntime> rtMap, RankContext ctx, Random rng)
        {
            var cs = state.clubs;
            var students = state.world?.students;
            if (students == null) return;

            var toDissolve = new HashSet<string>();
            foreach (var def in ClubCatalog.All)
            {
                if (def.Id == ClubCatalog.CentralClubId || !rtMap.TryGetValue(def.Id, out var rt)) continue;
                if (def.AccessKind == ClubCatalog.AccessOverflow)
                {
                    // ชุมนุมเก็บตกไม่ยุบ (รับคนมาทีหลังเสมอ) แต่ครูก็ช่วยชวนคนไม่ให้ห้องว่าง
                    if (rt.memberCount < GameCatalog.ClubMinMembers) TryRescueClub(state, def, rt, rtMap, ctx);
                    continue;
                }
                if (def.Id == cs.playerClubId || def.Id == cs.waitlistClubId) continue;
                if (rt.memberCount < GameCatalog.ClubMinMembers && !TryRescueClub(state, def, rt, rtMap, ctx))
                {
                    rt.dissolved = true;
                    toDissolve.Add(def.Id);
                }
            }

            if (toDissolve.Count == 0) return;

            foreach (var s in students)
            {
                if (s == null || s.id == (state.player?.studentId ?? -1)) continue;
                if (string.IsNullOrEmpty(s.club) || !toDissolve.Contains(s.club)) continue;
                UnseatNpc(s, rtMap, ctx);
                var ranked = RankClubsForNpc(state, s, rng, 0, ctx);
                SeatSingleNpc(state, s, ranked, rtMap, ctx);
            }
        }


        public static void RecountMembers(GameState state)
        {
            var cs = state?.clubs;
            var students = state?.world?.students;
            if (cs == null || students == null) return;
            var rtMap = BuildRuntimeMap(cs);
            foreach (var rt in cs.runtimes) rt.memberCount = 0;
            foreach (var s in students)
            {
                if (s == null || s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (!string.IsNullOrEmpty(s.club) && rtMap.TryGetValue(s.club, out var rt))
                    rt.memberCount++;
            }
        }

        static void AppointCaptains(GameState state)
        {
            var cs = state?.clubs;
            var students = state?.world?.students;
            if (cs == null || students == null) return;
            int playerId = state.player?.studentId ?? -1;
            bool playerWasCaptain = playerId >= 0 && cs.runtimes.Any(r => r != null && r.captainId == playerId);
            bool playerEligible = PlayerEligibleForCaptain(state);

            // ล้างบทบาทประธานเดิมทั้งหมดก่อน ไม่งั้นประธานคนเก่าจะค้างบทบาท captain ซ้อนกับคนใหม่
            foreach (var s in students)
                if (s != null && s.clubRole == "captain")
                    s.clubRole = string.IsNullOrEmpty(s.club) ? "" : "member";

            var bestByClub = new Dictionary<string, (int id, int score)>();
            foreach (var s in students)
            {
                if (s == null || s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (string.IsNullOrEmpty(s.club)) continue;
                int score;
                if (s.id == playerId)
                {
                    // ผู้เล่นเป็นประธานได้เมื่ออยู่ชุมนุมเดิมต่อจากปีก่อน (เกณฑ์เดียวกับ NPC: ชั้นปี อายุสมาชิก ผลการเรียน)
                    if (!playerEligible) continue;
                    var story = ClubStorySystem.FindProgress(state, s.club);
                    var bid = story?.electionYear == cs.academicYear ? story.candidacy : "";
                    if (bid == "decline_captain") continue;
                    score = PlayerCaptainScore(state) + (bid == "offer_captain" ? 30 : 0);
                }
                else
                {
                    score = NpcCaptainScore(state, s);
                    var story = ClubStorySystem.FindProgress(state, s.club);
                    if (story?.electionYear == cs.academicYear && story.successorId == s.id) score += 30;
                }
                if (!bestByClub.TryGetValue(s.club, out var cur) || score > cur.score)
                    bestByClub[s.club] = (s.id, score);
            }

            bool playerIsCaptain = false;
            foreach (var rt in cs.runtimes)
            {
                if (bestByClub.TryGetValue(rt.id, out var best))
                {
                    rt.captainId = best.id;
                    if (best.id >= 0 && best.id < students.Count && students[best.id] != null)
                        students[best.id].clubRole = "captain";
                    if (best.id == playerId) playerIsCaptain = true;
                }
                else
                {
                    rt.captainId = -1;
                }
            }

            if (playerIsCaptain && !playerWasCaptain)
                TurnEngine.AddFeed(state, "Star", "game.club.feed.became_captain", ClubCatalog.DisplayName(cs.playerClubId));
        }

        static bool PlayerEligibleForCaptain(GameState state)
        {
            var cs = state?.clubs;
            return cs != null && state.Me != null
                && !string.IsNullOrEmpty(cs.playerClubId)
                && cs.registeredYear == cs.academicYear
                && cs.prevYearClubId == cs.playerClubId
                && state.Me.club == cs.playerClubId;
        }

        // ================= การลงทะเบียนของผู้เล่น · คัดตัว · รายชื่อสำรอง · ขยายโควตา =================

        const int AuditionSkillMin = 14;
        const int AuditionStudyMin = 62;
        const int AuditionTrackStudyMin = 52;
        const int AuditionBondMin = 60;

        public static bool CheckAudition(GameState state, ClubCatalog.ClubDef def, out string hint)
        {
            hint = "";
            if (def == null || def.AccessKind != ClubCatalog.AccessAudition) return true;

            var p = state.player;
            var st = StudyPlan.Ensure(state);
            int skillIdx = Array.IndexOf(GameCatalog.Skills, def.SkillHook);
            int skillVal = skillIdx >= 0 && p?.skills != null && skillIdx < p.skills.Length ? p.skills[skillIdx] : 10;
            int subjIdx = def.SubjectIndex;
            int apt = subjIdx >= 0 && st?.aptitude != null && subjIdx < st.aptitude.Length ? st.aptitude[subjIdx] : 0;
            int studyVal = p?.study ?? 46;
            string track = CurriculumCatalog.EffectiveTrack(state);

            var advisor = AdvisorOf(state, def.Id);
            var tRel = advisor != null ? PeopleSystem.FindTeacherRelation(state, advisor.id) : null;
            int bond = StudyPlan.TeacherBondScore(tRel);

            bool isElective = def.Category == ClubCatalog.CatHsElective;
            bool pass = skillVal >= AuditionSkillMin || apt >= 1 || studyVal >= AuditionStudyMin || bond >= AuditionBondMin ||
                        (isElective && def.MatchesTrack(track) && studyVal >= AuditionTrackStudyMin);

            if (!pass)
            {
                string skillName = skillIdx >= 0 ? Loc.Get("game.cev.skill." + def.SkillHook) : Loc.Get("game.stat.study");
                // บอกทุกเส้นทางที่ผ่านคัดตัวได้: ทักษะ, ผลการเรียน, ความถนัดวิชา (หรือสายการเรียน ม.4–6), ความสนิทครูที่ปรึกษา
                hint = isElective
                    ? Loc.Format("game.club.audition_req_track", skillName, AuditionSkillMin, AuditionStudyMin, AuditionTrackStudyMin)
                    : Loc.Format("game.club.audition_req", skillName, AuditionSkillMin, AuditionStudyMin, ClubCatalog.CategoryLabel(def.Category));
            }
            return pass;
        }

        public static bool TryEnrollPlayer(
            GameState state,
            string clubId,
            out string failReason,
            out string failDetail,
            bool isAddDropTransfer = false)
        {
            failReason = "";
            failDetail = "";
            var cs = Ensure(state);
            var def = ClubCatalog.Find(clubId);
            var rt = RuntimeOf(state, clubId);
            if (cs == null || def == null || rt == null)
            {
                failReason = "invalid";
                return false;
            }

            int grade = PlayerGrade(state);
            if (!def.AllowsGrade(grade))
            {
                failReason = "wrong_grade";
                return false;
            }
            if (rt.dissolved)
            {
                failReason = "dissolved";
                return false;
            }
            if (cs.playerClubId == clubId && cs.registeredYear == cs.academicYear)
            {
                failReason = "already_in";
                return false;
            }

            // ตรวจคัดตัวก่อนเช็คที่นั่ง: ถ้าเช็คที่นั่งก่อน ชุมนุมคัดตัวที่เต็มจะเปิดปุ่มขอขยายโควตาให้คนที่ยังไม่ผ่านคัดตัว
            if (!CheckAudition(state, def, out failDetail))
            {
                failReason = "audition_failed";
                return false;
            }

            int cap = EffectiveCapacity(def, rt);
            if (rt.memberCount >= cap)
            {
                failReason = "full";
                return false;
            }

            CommitPlayerClubChange(state, clubId, isAddDropTransfer);
            return true;
        }

        static void CommitPlayerClubChange(GameState state, string newClubId, bool isAddDropTransfer)
        {
            var cs = state.clubs;
            string oldId = cs.playerClubId;
            if (!string.IsNullOrEmpty(oldId) && oldId != newClubId)
            {
                var oldRt = RuntimeOf(state, oldId);
                if (oldRt != null) oldRt.memberCount = Math.Max(0, oldRt.memberCount - 1);
            }

            var newRt = RuntimeOf(state, newClubId);
            if (newRt != null && oldId != newClubId)
                newRt.memberCount++;

            cs.playerClubYears = !string.IsNullOrEmpty(newClubId) && newClubId == cs.prevYearClubId
                ? Math.Max(1, cs.prevYearClubYears) + 1
                : 1;
            cs.playerClubId = newClubId;
            cs.registeredYear = cs.academicYear;
            cs.renewalPromptPending = false;
            if (state.Me != null)
            {
                state.Me.club = newClubId;
                state.Me.clubRole = "member";
            }

            if (cs.waitlistClubId == newClubId)
            {
                cs.waitlistClubId = "";
                cs.waitlistOfferReady = false;
            }

            if (isAddDropTransfer)
            {
                cs.addDropUsed = true;
                cs.timedOutToCentral = false;
                TurnEngine.AddFeed(state, "Star", "game.club.feed.transferred", ClubCatalog.DisplayName(newClubId));
            }
            else
            {
                cs.timedOutToCentral = false;
                TurnEngine.AddFeed(state, "Star", "game.club.feed.enrolled", ClubCatalog.DisplayName(newClubId));
            }

            // ตั้งประธานใหม่หลังผู้เล่นย้ายเข้า/ออก (ถ้าคลื่นลงทะเบียนปิดแล้ว ไม่งั้นจะตั้งตอนปิดคลื่น)
            if (cs.waveFinalized) AppointCaptains(state);

            // เริ่มหรือเล่นต่อจากเส้นเรื่องเดิม
            if (!string.IsNullOrEmpty(newClubId))
                ClubStorySystem.EnsureProgress(state, newClubId);
        }

        /// <summary>ปิดคลื่นลงทะเบียนของปีนี้โดยไม่สุ่มรุ่นพี่ที่จองไว้ใหม่ (ต่างจาก AssignAllNpcClubsImmediately ที่ล้างแล้วสุ่มใหม่ทั้งโรงเรียน)</summary>
        static void EnsureWaveFinalized(GameState state)
        {
            var cs = state?.clubs;
            if (cs == null || cs.waveFinalized) return;
            var session = BeginLiveRegistration(state);
            FinalizeLiveRegistration(state, session);
        }

        /// <summary>หมดเวลาลงทะเบียน: ลงชื่อเข้าชุมนุมกลางอัตโนมัติและให้สิทธิ์เลือกใหม่ในสัปดาห์หน้า (W2) โดยยังไม่นับเป็นปีแรกของชุมนุมกลาง</summary>
        public static void AssignTimeoutCentralClub(GameState state, LiveRegistrationSession session = null)
        {
            var cs = Ensure(state);
            var central = ClubCatalog.CentralClub;
            if (cs == null || central == null) return;

            var rt = RuntimeOf(state, central.Id);
            if (rt != null)
            {
                rt.dissolved = false;
                if (rt.memberCount >= EffectiveCapacity(central, rt))
                    rt.extraCapacity++;
            }

            CommitPlayerClubChange(state, central.Id, isAddDropTransfer: false);
            cs.timedOutToCentral = true;
            cs.playerClubYears = 0; // ชุมนุมกลางเมื่อหมดเวลาไม่นับเป็นปีแรก (ข้อ 1.6)
            cs.addDropUsed = false;
            FinalizeLiveRegistration(state, session);
            TurnEngine.AddFeed(state, "Clock", "game.club.feed.timeout_central", central.LocalizedName);
        }

        public static void SetWaitlist(GameState state, string clubId)
        {
            var cs = Ensure(state);
            if (cs == null || ClubCatalog.Find(clubId) == null) return;
            cs.waitlistClubId = clubId;
            cs.waitlistOfferReady = false;
            TurnEngine.AddFeed(state, "Flag", "game.club.feed.waitlist_joined", ClubCatalog.DisplayName(clubId));
        }

        /// <summary>ขอครูที่ปรึกษาหรือรุ่นพี่ประธานชมรมเปิดโควตาพิเศษเพิ่ม (ทำได้ครั้งเดียวต่อชุมนุมต่อปี)</summary>
        public static bool TryQuotaOverride(GameState state, string clubId, out string messageKey)
        {
            messageKey = "game.club.override.fail";
            var cs = Ensure(state);
            var def = ClubCatalog.Find(clubId);
            var rt = RuntimeOf(state, clubId);
            if (cs == null || def == null || rt == null) return false;
            if (!def.AllowsGrade(PlayerGrade(state)))
            {
                messageKey = "game.club.err.wrong_grade";
                return false;
            }
            if (rt.dissolved)
            {
                messageKey = "game.club.err.generic";
                return false;
            }
            if (!CheckAudition(state, def, out _))
            {
                messageKey = "game.club.override.need_audition";
                return false;
            }
            if (cs.overrideTriedClubs.Contains(clubId))
            {
                messageKey = "game.club.override.already_tried";
                return false;
            }
            if (rt.extraCapacity >= GameCatalog.ClubMaxOverrideSeats)
            {
                messageKey = "game.club.override.cap_reached";
                return false;
            }

            cs.overrideTriedClubs.Add(clubId);

            int chance = 35;
            var advisor = AdvisorOf(state, clubId);
            if (advisor != null)
            {
                switch (advisor.temper)
                {
                    case "kind": chance += 25; break;
                    case "fresh":
                    case "idealist": chance += 10; break;
                    case "retiring": chance += 8; break;
                    case "strict": chance -= 22; break;
                }
                var tRel = PeopleSystem.FindTeacherRelation(state, advisor.id);
                chance += Math.Max(0, (StudyPlan.TeacherBondScore(tRel) - 45) / 2);
            }

            // เพื่อนสนิทหรือประธานชมรมช่วยพูด
            var cap = CaptainOf(state, clubId);
            if (cap != null)
            {
                var cRel = PeopleSystem.FindStudentRelation(state, cap.id);
                if (cRel != null && cRel.close >= 20) chance += 18;
            }
            if (state.Me != null && state.Me.friend >= 0 && state.world?.students != null && state.Me.friend < state.world.students.Count)
            {
                if (state.world.students[state.Me.friend]?.club == clubId) chance += 12;
            }

            var p = state.player;
            int speech = p?.skills != null && p.skills.Length > 0 ? p.skills[0] : 10;
            int cunning = p?.skills != null && p.skills.Length > 4 ? p.skills[4] : 10;
            chance += Math.Max(0, (Math.Max(speech, cunning) - 10) * 2);
            chance = Math.Max(10, Math.Min(92, chance));

            var rng = new Random(unchecked(state.seed * 7333 + clubId.GetHashCode() + (state.clock?.Turn ?? 0) * 41));
            bool ok = rng.Next(100) < chance;

            if (ok)
            {
                rt.extraCapacity++;
                CommitPlayerClubChange(state, clubId, isAddDropTransfer: IsAddDropWindowOpen(state));
                messageKey = "game.club.override.success";
                TurnEngine.AddFeed(state, "Star", "game.club.feed.override_ok", def.LocalizedName);
                return true;
            }

            messageKey = advisor != null && advisor.temper == "strict"
                ? "game.club.override.fail_strict"
                : "game.club.override.fail";
            TurnEngine.AddFeed(state, "Book", "game.club.feed.override_fail", def.LocalizedName);
            return false;
        }

        public static void ConfirmPriorityRenewal(GameState state, bool keepCurrent)
        {
            var cs = Ensure(state);
            if (cs == null) return;
            cs.renewalPromptPending = false;
            if (keepCurrent && !string.IsNullOrEmpty(cs.prevYearClubId))
            {
                var def = ClubCatalog.Find(cs.prevYearClubId);
                if (def != null && def.AllowsGrade(PlayerGrade(state)))
                {
                    CommitPlayerClubChange(state, cs.prevYearClubId, isAddDropTransfer: false);
                    EnsureWaveFinalized(state);
                    return;
                }
            }
            // สละสิทธิ์เพื่อไปลงทะเบียนใหม่ใน W1
            if (!string.IsNullOrEmpty(cs.playerClubId))
            {
                var oldRt = RuntimeOf(state, cs.playerClubId);
                if (oldRt != null) oldRt.memberCount = Math.Max(0, oldRt.memberCount - 1);
            }
            cs.playerClubId = "";
            if (state.Me != null)
            {
                state.Me.club = "";
                state.Me.clubRole = "";
            }
        }

        // ================= รอบ Add/Drop สัปดาห์ที่ 2 และโปรโมต Waitlist =================

        public static void ProcessWeek2AddDrop(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null || state.world?.students == null) return;
            EnsureWaveFinalized(state);

            var rng = new Random(unchecked(state.seed * 9103 + cs.academicYear * 73));
            var rtMap = BuildRuntimeMap(cs);
            var ctx = BuildRankContext(state, rtMap);
            int playerId = state.player?.studentId ?? -1;

            // ย้ายชุมนุมสัปดาห์ที่ 2 ตามความพอใจ: ไม่ชอบชุมนุมที่ได้ (ความพอใจต่ำ) มีโอกาสย้ายมาก
            // ย้ายจริงเฉพาะเมื่อมีชุมนุมที่ชอบกว่ายังว่าง ประธานชมรมไม่ย้าย
            var movers = new List<Student>();
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == playerId || s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (string.IsNullOrEmpty(s.club) || s.clubRole == "captain" || s.clubYears > 1) continue;
                double moveChance = s.clubFit < 40 ? 0.22 : s.clubFit < 60 ? 0.06 : 0.01;
                if (rng.NextDouble() < moveChance) movers.Add(s);
            }

            foreach (var s in movers)
            {
                var ranked = RankClubsForNpc(state, s, rng, 0, ctx);
                int cur = Array.IndexOf(ranked, s.club);
                if (cur < 0) cur = ranked.Length;
                for (int i = 0; i < cur; i++)
                {
                    var def = ClubCatalog.Find(ranked[i]);
                    if (def == null || !rtMap.TryGetValue(def.Id, out var rt) || rt.dissolved) continue;
                    if (rt.memberCount >= EffectiveCapacity(def, rt) || !NpcPassesAudition(state, s, def, ctx)) continue;
                    UnseatNpc(s, rtMap, ctx);
                    PlaceNpc(s, def.Id, rt, ctx, FitFromRank(i));
                    break;
                }
            }

            ProcessWaitlist(state, rng, rtMap, ctx, isAddDropWeek: true);

            if (cs.timedOutToCentral)
                TurnEngine.AddFeed(state, "Flag", "game.club.feed.adddrop_open_central");
            else if (!cs.addDropUsed)
                TurnEngine.AddFeed(state, "Flag", "game.club.feed.adddrop_open");

            RecountMembers(state);
            AppointCaptains(state);
        }

        /// <summary>เช็กรายชื่อสำรองทุกวันจันทร์ W3 ถึงสัปดาห์สุดท้ายของรอบสำรอง (ลงสำรองช่วง Add/Drop W2 ก็ยังถูกพิจารณา)</summary>
        static void ProcessWeeklyWaitlist(GameState state)
        {
            var cs = state.clubs;
            if (cs == null || string.IsNullOrEmpty(cs.waitlistClubId) || cs.waitlistOfferReady) return;
            var rng = new Random(unchecked(state.seed * 9157 + cs.academicYear * 71 + (state.clock?.week ?? 1) * 31));
            var rtMap = BuildRuntimeMap(cs);
            ProcessWaitlist(state, rng, rtMap, BuildRankContext(state, rtMap), isAddDropWeek: false);
            RecountMembers(state);
        }

        static void ProcessWaitlist(GameState state, Random rng, Dictionary<string, ClubRuntime> rtMap, RankContext ctx, bool isAddDropWeek)
        {
            var cs = state.clubs;
            if (string.IsNullOrEmpty(cs.waitlistClubId) || cs.waitlistOfferReady) return;
            if (cs.waitlistClubId == cs.playerClubId)
            {
                cs.waitlistClubId = "";
                return;
            }

            var wDef = ClubCatalog.Find(cs.waitlistClubId);
            rtMap.TryGetValue(cs.waitlistClubId, out var wRt);
            if (wDef == null || wRt == null || wRt.dissolved || !wDef.AllowsGrade(PlayerGrade(state)))
            {
                // ชุมนุมถูกยุบหรือรับชั้นนี้ไม่ได้แล้ว: ยกเลิกรายชื่อสำรองให้ ไม่ปล่อยค้าง
                TurnEngine.AddFeed(state, "Clock", "game.club.feed.waitlist_expired", ClubCatalog.DisplayName(cs.waitlistClubId));
                cs.waitlistClubId = "";
                return;
            }

            // ชุมนุมคัดตัว: ต้องผ่านเกณฑ์คัดตัวก่อนจึงจะได้ที่นั่งจากรายชื่อสำรอง
            if (!CheckAudition(state, wDef, out _))
            {
                if (isAddDropWeek)
                    TurnEngine.AddFeed(state, "Clock", "game.club.feed.waitlist_audition", wDef.LocalizedName);
                return;
            }

            int playerId = state.player?.studentId ?? -1;
            bool open = SeatsLeft(wDef, wRt) > 0;
            // สัปดาห์ Add/Drop มีคนสละที่นั่งบ่อย (65% ชมรมทั่วไป, 45% คัดตัว) สัปดาห์ถัดไปเหลือ 25% และ 15%
            double releaseChance = isAddDropWeek
                ? (wDef.AccessKind == ClubCatalog.AccessAudition ? 0.45 : 0.65)
                : (wDef.AccessKind == ClubCatalog.AccessAudition ? 0.15 : 0.25);
            if (!open && rng.NextDouble() < releaseChance)
            {
                // คนที่พอใจชุมนุมนี้น้อยที่สุดคือคนที่สละที่นั่ง
                var pool = state.world.students.Where(s =>
                    s != null && s.id != playerId && s.club == wDef.Id && s.clubRole != "captain")
                    .OrderBy(s => s.clubFit).Take(5).ToList();
                if (pool.Count > 0)
                {
                    var dropNpc = pool[rng.Next(pool.Count)];
                    UnseatNpc(dropNpc, rtMap, ctx);
                    // ห้ามกลับเข้าชุมนุมเดิม ไม่งั้นที่นั่งที่เพิ่งหลุดจะถูกคนเดิมแย่งคืนทันที
                    SeatSingleNpc(state, dropNpc, RankClubsForNpc(state, dropNpc, rng, 0, ctx, wDef.Id), rtMap, ctx, wDef.Id);
                    open = SeatsLeft(wDef, wRt) > 0;
                }
            }

            if (open)
            {
                cs.waitlistOfferReady = true;
                TurnEngine.AddFeed(state, "Star", "game.club.feed.waitlist_ready", wDef.LocalizedName);
            }
            else if (isAddDropWeek)
            {
                TurnEngine.AddFeed(state, "Clock", "game.club.feed.waitlist_still_full", wDef.LocalizedName);
            }
        }

        /// <summary>หมดรอบรายชื่อสำรอง (ก่อนสอบกลางภาค เทอม 1): ล้างรายชื่อสำรองและข้อเสนอที่ไม่ได้กดรับ</summary>
        static void ExpireWaitlist(GameState state)
        {
            var cs = state.clubs;
            if (cs == null || string.IsNullOrEmpty(cs.waitlistClubId)) return;
            TurnEngine.AddFeed(state, "Clock", "game.club.feed.waitlist_expired", ClubCatalog.DisplayName(cs.waitlistClubId));
            cs.waitlistClubId = "";
            cs.waitlistOfferReady = false;
        }

        public static void CancelWaitlist(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null) return;
            cs.waitlistClubId = "";
            cs.waitlistOfferReady = false;
        }

        public static bool AcceptWaitlistOffer(GameState state, out string failReason)
        {
            failReason = "";
            var cs = Ensure(state);
            if (cs == null || !cs.waitlistOfferReady || string.IsNullOrEmpty(cs.waitlistClubId))
            {
                failReason = "no_offer";
                return false;
            }
            var def = ClubCatalog.Find(cs.waitlistClubId);
            var rt = RuntimeOf(state, cs.waitlistClubId);
            if (def == null || rt == null || rt.dissolved || !def.AllowsGrade(PlayerGrade(state)))
            {
                failReason = "invalid";
                return false;
            }
            if (!CheckAudition(state, def, out _))
            {
                failReason = "audition_failed";
                return false;
            }
            if (rt.memberCount >= EffectiveCapacity(def, rt)) rt.extraCapacity++;
            CommitPlayerClubChange(state, cs.waitlistClubId, isAddDropTransfer: true);
            cs.waitlistClubId = "";
            cs.waitlistOfferReady = false;
            return true;
        }

        // ================= เช็กชื่อวันจันทร์ (1 📘) · เหตุการณ์ชุมนุม 8 ครั้ง/เทอม · เกณฑ์ 80% (มผ) =================

        public static bool CheckInToday(GameState state, out CheckInOutcome outcome)
        {
            outcome = new CheckInOutcome();
            var cs = Ensure(state);
            var st = StudyPlan.Ensure(state);
            if (cs == null || st == null || state.clock == null)
            {
                outcome.FailReason = "invalid";
                return false;
            }
            if (!CanCheckInToday(state))
            {
                outcome.FailReason = CheckedInThisWeek(state) ? "already_checked" : "not_available";
                return false;
            }

            int cost = GameCatalog.ClubCheckInStudyCost;
            StudyPlan.RefreshStudyEnergy(state);
            if (st.studyEnergy < cost)
            {
                outcome.FailReason = "no_study_energy";
                outcome.StudyCost = cost;
                return false;
            }

            // ดึงบรรทัด "ระหว่างที่คุณไม่อยู่" ก่อนอัปเดตสถานะ
            outcome.AbsentNotes = ClubStorySystem.ConsumePendingAbsentNotes(state);

            // ตรวจว่าสัปดาห์นี้มีเหตุการณ์ชุมนุมหรือไม่ (ก่อนเปลี่ยน lastCheckedWeek)
            bool hasStory = ClubStorySystem.HasStoryEventToday(state);
            ClubStoryCatalog.EventDef storyEvent = null;
            if (hasStory)
            {
                var prog = ClubStorySystem.EnsureProgress(state, cs.playerClubId);
                storyEvent = ClubStorySystem.PeekCurrentEvent(state, prog);
                hasStory = storyEvent != null;
            }

            st.studyEnergySpent += cost;
            StudyPlan.RefreshStudyEnergy(state);

            cs.attendedCount++;
            cs.lastCheckedWeek = state.clock.week;

            outcome.Success = true;
            outcome.StudyCost = cost;

            if (hasStory)
            {
                outcome.TriggersStoryEvent = true;
                outcome.PendingEvent = storyEvent;
                SyncLiveActivityPassPreview(state);
                return true;
            }

            // สัปดาห์เช็กชื่อธรรมดา: ได้ทักษะหลักของชุมนุม +1 ทุกครั้ง (ข้อ 1.4 / 1.4.1)
            var def = ClubCatalog.Find(cs.playerClubId);
            var p = state.player;
            var rng = new Random(unchecked(state.seed * 5381 + state.clock.week * 197 + 7));

            string skillKey = ClubStorySystem.CheckInSkillFor(state, def?.SkillHook ?? "leadership");
            int skillIdx = Array.IndexOf(GameCatalog.Skills, skillKey);
            if (skillIdx >= 0 && p.skills != null && skillIdx < p.skills.Length)
            {
                p.skills[skillIdx] = Math.Min(100, p.skills[skillIdx] + 1);
                outcome.SkillGained = skillKey;
                outcome.SkillDelta = 1;
            }

            int hapGain = (def != null && def.HasAirCon) ? 2 : 1;
            outcome.HappinessDelta = TurnEngine.AddHappiness(p, hapGain);

            var fellow = PickFellowClubMember(state, cs.playerClubId, rng);
            if (fellow != null)
            {
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, fellow);
                rel.known = true;
                rel.unlockedMask |= PeopleSystem.BitClub;
                SocialSystem.AddClose(rel, 2);
                outcome.MetStudentId = fellow.id;
                outcome.MetStudentCloseDelta = 2;
            }

            var advisor = AdvisorOf(state, cs.playerClubId);
            if (advisor != null)
            {
                var tRel = PeopleSystem.FindOrCreateTeacherRelation(state, advisor);
                tRel.trust = Math.Min(100, tRel.trust + 1);
                outcome.TeacherBondDelta = 1;
            }

            if (def != null)
            {
                TurnEngine.AddFeed(state, "Check", "game.club.feed.checked_in",
                    def.LocalizedName, "n:" + cs.attendedCount, "n:" + GameCatalog.ClubSessionsPerTerm);
            }

            SyncLiveActivityPassPreview(state);
            return true;
        }

        static Student PickFellowClubMember(GameState state, string clubId, Random rng)
        {
            var students = state?.world?.students;
            if (students == null || string.IsNullOrEmpty(clubId)) return null;
            int playerId = state.player?.studentId ?? -1;

            // บางครั้งประธานชมรมเข้ามาคุยเอง
            var rt = RuntimeOf(state, clubId);
            if (rt != null && rt.captainId >= 0 && rt.captainId != playerId && rt.captainId < students.Count && rng.NextDouble() < 0.2)
                return students[rt.captainId];

            // สุ่มแบบถ่วงน้ำหนัก: คนนิสัยเข้ากันและคนที่ยังไม่รู้จักมีโอกาสเจอมากกว่า
            var pool = new List<(Student s, int w)>();
            int total = 0;
            foreach (var s in students)
            {
                if (s == null || s.id == playerId || s.club != clubId || s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                int w = 10 + Math.Max(0, PeopleSystem.Compatibility(state, s) - 40) / 2;
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel == null || !rel.known) w += 15;
                pool.Add((s, w));
                total += w;
            }
            if (pool.Count == 0) return null;
            int roll = rng.Next(total);
            foreach (var (s, w) in pool)
            {
                if (roll < w) return s;
                roll -= w;
            }
            return pool[pool.Count - 1].s;
        }

        /// <summary>เรียกก่อนเดินเทิร์นถัดไปใน TurnEngine.Advance: ตรวจการขาดเช็คชื่อวันจันทร์ และการค้างลงทะเบียน W1</summary>
        public static void OnBeforeTurnAdvance(GameState state, int prevWeek, int prevDay)
        {
            var cs = Ensure(state);
            if (cs == null) return;
            int prevWeekInTerm = ((Math.Max(1, prevWeek) - 1) % GameCatalog.TermWeeks) + 1;

            // ถ้าผู้เล่นยังไม่ได้ลงทะเบียนชุมนุมจนจบวันศุกร์ W1 → จัดเข้าชุมนุมกลางให้อัตโนมัติและให้สิทธิ์เลือกใหม่ W2
            if (prevWeekInTerm == 1 && prevDay == 2 && NeedsRegistrationNow(state))
            {
                // ไม่ได้ตอบคำถามสิทธิ์รุ่นพี่ภายใน W1 → อยู่ชุมนุมเดิมต่อให้อัตโนมัติ ไม่โยนไปชุมนุมกลางจนเสียที่นั่ง
                var prevDef = ClubCatalog.Find(cs.prevYearClubId);
                if (cs.renewalPromptPending && prevDef != null && prevDef.AllowsGrade(PlayerGrade(state)))
                {
                    ConfirmPriorityRenewal(state, keepCurrent: true);
                    TurnEngine.AddFeed(state, "Star", "game.club.feed.renewal_auto", prevDef.LocalizedName);
                    return;
                }
                AssignTimeoutCentralClub(state);
                return;
            }

            // เช็กชื่อแล้วแต่ยังไม่ตอบเหตุการณ์ชุมนุมจนจบวันจันทร์ → ตัดสินใจไปตามอารมณ์
            if (prevDay == 0 && cs.lastCheckedWeek == prevWeek && cs.lastActivityDoneWeek != prevWeek)
                ClubStorySystem.AutoResolveUnanswered(state);

            // จบวันจันทร์ของสัปดาห์ที่เปิดคาบชุมนุม (W2–W9, W11–W19) แล้วไม่ได้กดเช็คชื่อ = ขาด!
            if (prevDay == 0 && IsActiveClubWeek(prevWeekInTerm) && !string.IsNullOrEmpty(cs.playerClubId))
            {
                if (cs.lastCheckedWeek != prevWeek && cs.lastResolvedMondayWeek != prevWeek)
                {
                    cs.absentCount++;
                    var advisor = AdvisorOf(state, cs.playerClubId);
                    if (advisor != null && advisor.temper == "strict")
                    {
                        var tRel = PeopleSystem.FindOrCreateTeacherRelation(state, advisor);
                        tRel.trust = Math.Max(0, tRel.trust - 4);
                    }

                    if (cs.activityWeeks.Contains(prevWeekInTerm))
                        ClubStorySystem.HandleMissedEventWeek(state);
                    cs.lastResolvedMondayWeek = prevWeek;

                    int rem = RemainingAbsencesAllowed(state);
                    if (IsLockedFailThisTerm(state))
                        TurnEngine.AddFeed(state, "BookCrit", "game.club.feed.absent_fail", ClubCatalog.DisplayName(cs.playerClubId), "n:" + cs.absentCount);
                    else
                        TurnEngine.AddFeed(state, "Clock", "game.club.feed.absent_warn", ClubCatalog.DisplayName(cs.playerClubId), "n:" + rem);

                    SyncLiveActivityPassPreview(state);
                }
            }
        }

        /// <summary>เรียกหลังเดินเทิร์นใหม่ใน TurnEngine.Advance: เปิดรอบ Add/Drop ต้นสัปดาห์ W2 เทอม 1</summary>
        public static void OnAfterTurnAdvance(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null || state.clock == null) return;
            int termInYr = CurrentTermInYear(state);
            int weekInTerm = CurrentWeekInTerm(state);

            if (termInYr != 1 || state.clock.day != 0 || cs.registeredYear != cs.academicYear) return;

            if (weekInTerm == 2)
                ProcessWeek2AddDrop(state);
            else if (weekInTerm > 2 && weekInTerm <= GameCatalog.ClubWaitlistLastWeek)
            {
                // หากหมดเวลา W1 แล้วไม่ย้ายออกในรอบ Add/Drop W2 → นับว่าอยู่ชุมนุมกลางเป็นปีแรกตั้งแต่ W3 เป็นต้นไป
                if (weekInTerm == 3 && cs.timedOutToCentral && cs.playerClubId == ClubCatalog.CentralClubId && cs.playerClubYears == 0)
                {
                    cs.timedOutToCentral = false;
                    cs.playerClubYears = 1;
                    ClubStorySystem.EnsureProgress(state, cs.playerClubId);
                }
                ProcessWeeklyWaitlist(state);
            }
            else if (weekInTerm == GameCatalog.ClubWaitlistLastWeek + 1)
                ExpireWaitlist(state);
        }

        /// <summary>ตัดสินผล ผ / มผ จากเกณฑ์เข้าเรียน >= 80% (>= 14 จาก 17 คาบ) ก่อนออกสมุดพกปลายเทอม</summary>
        public static bool EvaluateTermActivityPass(GameState state)
        {
            var cs = Ensure(state);
            if (cs == null || state.study == null) return true;
            bool pass = !string.IsNullOrEmpty(cs.playerClubId) && cs.attendedCount >= GameCatalog.ClubPassMinSessions;
            state.study.activityPass = pass;
            return pass;
        }

        static void SyncLiveActivityPassPreview(GameState state)
        {
            if (state?.study == null || state.clubs == null) return;
            state.study.activityPass = !IsLockedFailThisTerm(state);
        }

        public static void ResetForNewTerm(GameState state, int newTerm)
        {
            var cs = Ensure(state);
            if (cs == null) return;
            if (newTerm > 1) ClubStorySystem.PrepareTermSummary(state, newTerm - 1);
            cs.attendanceTerm = newTerm;
            cs.attendedCount = 0;
            cs.absentCount = 0;
            cs.lastCheckedWeek = 0;
            cs.lastResolvedMondayWeek = 0;
            cs.lastActivityDoneWeek = 0;
            RollActivityWeeks(state, newTerm);
            if (newTerm % 2 == 0 && ClubStorySystem.IsEligibleForStory(state))
                ClubStorySystem.EnsureProgress(state, cs.playerClubId);
            if (state.study != null) state.study.activityPass = true;
        }

        /// <summary>เรียกเมื่อเลื่อนชั้นขึ้นปีการศึกษาใหม่ (GradePromotionSystem.RunSchoolYear)</summary>
        public static void OnNewAcademicYear(GameState state, int newGrade)
        {
            var cs = Ensure(state);
            if (cs == null) return;
            UpdatePopularityForNewYear(state);
            cs.academicYear++;
            cs.prevYearClubId = cs.playerClubId;
            cs.prevYearClubYears = cs.playerClubYears;
            cs.waitlistClubId = "";
            cs.waitlistOfferReady = false;
            cs.timedOutToCentral = false;
            cs.addDropUsed = false;
            cs.previewSpentSec = 0f;
            cs.overrideTriedClubs.Clear();
            cs.waveFinalized = false;

            foreach (var rt in cs.runtimes)
            {
                rt.extraCapacity = 0;
                rt.dissolved = false;
            }

            var prevDef = ClubCatalog.Find(cs.prevYearClubId);
            if (prevDef != null && prevDef.AllowsGrade(newGrade))
            {
                // มีสิทธิ์รุ่นพี่จองต่อ! ให้เลือกตอนเปิดเทอม 1 ว่าจะอยู่ต่อหรือลงใหม่
                cs.renewalPromptPending = true;
                cs.playerClubId = cs.prevYearClubId;
                if (state.Me != null) state.Me.club = cs.playerClubId;
            }
            else
            {
                // เลื่อนช่วงชั้น (เช่น ม.3 -> ม.4 ออกจากชุมนุมเฉพาะ ม.ต้น) → ต้องลงใหม่ใน W1
                cs.renewalPromptPending = false;
                cs.playerClubId = "";
                if (state.Me != null) state.Me.club = "";
            }

            SeatReturningSeniorsOnly(state);
            RecountMembers(state);
        }

        public static List<Student> MembersOf(GameState state, string clubId, int max = 60)
        {
            var list = new List<Student>();
            if (state?.world?.students == null || string.IsNullOrEmpty(clubId)) return list;
            foreach (var s in state.world.students)
            {
                if (s == null || s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (s.club == clubId)
                {
                    list.Add(s);
                    if (list.Count >= max) break;
                }
            }
            return list;
        }

        static Dictionary<string, ClubRuntime> BuildRuntimeMap(ClubState cs)
        {
            var map = new Dictionary<string, ClubRuntime>(cs.runtimes.Count);
            foreach (var rt in cs.runtimes)
                if (rt != null && !string.IsNullOrEmpty(rt.id))
                    map[rt.id] = rt;
            return map;
        }

        static void AddMapList(Dictionary<string, List<int>> dict, string key, int id)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!dict.TryGetValue(key, out var list))
                dict[key] = list = new List<int>();
            if (!list.Contains(id)) list.Add(id);
        }
    }
}
