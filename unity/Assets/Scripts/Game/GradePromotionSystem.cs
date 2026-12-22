using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบเลื่อนชั้นและจัดห้องเรียนใหม่ทุกสิ้นเทอม 2 (ม.1→ม.2, ม.2→ม.3, ม.3→ม.4 แยกสาย, ม.4→ม.5, ม.5→ม.6)
    /// กติกาห้องพิเศษ (EP / STEM):
    /// - เด็กห้องพิเศษบางคนเลือกขอย้ายลงมาเรียนห้องธรรมดา (ความเครียด/งานหนัก/ค่าเทอม) หรือลาออก ทำให้เกิดที่นั่งว่าง
    /// - ผู้เล่นที่อยู่ห้องพิเศษสามารถเลือก "อยู่ต่อ" หรือ "ขอย้ายลงห้องธรรมดา" ได้เอง (คืนค่าขนมที่ถูกหัก)
    /// - ที่นั่งว่างเปิดให้เด็กห้องธรรมดาที่คะแนนเด่นและบ้านมีกำลังจ่ายค่าเทอม (wealth >= 2) ย้ายเข้าแทนที่ได้
    /// </summary>
    public static class GradePromotionSystem
    {
        public const string ChoiceRegular = "regular";
        public const string ChoiceStaySpecial = "stay_special";
        public const string ChoiceJoinEp = "join_ep";
        public const string ChoiceJoinStem = "join_stem";

        // ---------- เงื่อนไขจบช่วงชั้น ม.3 และ ม.6: ห้ามติด 0 / ร / มส / มผ ค้างแม้แต่รายการเดียว ----------

        /// <summary>ช่วงชั้นของชั้นนี้: ม.1–ม.3 หรือ ม.4–ม.6</summary>
        public static void StageRange(int grade, out int from, out int to)
        {
            from = grade <= 3 ? 1 : 4;
            to = grade <= 3 ? 3 : GameCatalog.Grades;
        }

        public static List<StudyPlan.RemedialItem> StageOutstanding(GameState state, int stageGrade)
        {
            StageRange(stageGrade, out int from, out int to);
            return StudyPlan.OutstandingRemedials(state, from, to);
        }

        /// <summary>จบเทอม 2 ของ ม.3 หรือ ม.6 แต่สมุดพกช่วงชั้นยังติดค้าง: ระงับอนุมัติจบและเปิดรอบซ่อมฉุกเฉิน</summary>
        public static bool TryBeginClearance(GameState state, TermReport term2Report)
        {
            var st = StudyPlan.Ensure(state);
            int fromGrade = term2Report?.grade ?? StudyPlan.CurrentGrade(state);
            if (fromGrade != 3 && fromGrade != GameCatalog.Grades) return false;
            var items = StageOutstanding(state, fromGrade);
            if (items.Count == 0) return false;

            st.clearance = new PendingClearance
            {
                active = true,
                stageGrade = fromGrade,
                reportTerm = term2Report?.term ?? StudyPlan.CurrentTermNumber(state),
                deadlineTurn = (state.clock?.Turn ?? 0) + 1 + GameCatalog.ClearanceWindowTurns,
            };
            st.pendingPromotion = new PendingPromotion { active = false };
            StudyPlan.RefillRemedialQueue(state, 99);
            TurnEngine.AddFeed(state, "BookCrit", "game.feed.clearance.start", "n:" + fromGrade, "n:" + items.Count);
            return true;
        }

        /// <summary>เรียกหลังแก้งานแต่ละชิ้น: เคลียร์ครบแล้วอนุมัติจบช่วงชั้นและไปต่อได้ตามปกติ</summary>
        public static void CheckClearance(GameState state)
        {
            var st = state?.study;
            var cl = st?.clearance;
            if (cl == null || !cl.active) return;
            if (StageOutstanding(state, cl.stageGrade).Count > 0) return;

            cl.active = false;
            var rep = st.reports.FindLast(r => r.term == cl.reportTerm) ?? (st.reports.Count > 0 ? st.reports[st.reports.Count - 1] : null);
            TurnEngine.AddFeed(state, "GraduationCap", "game.feed.clearance.passed", "n:" + cl.stageGrade);
            PrepareAnnualPromotion(state, rep);
        }

        /// <summary>หมดเวลารอบซ่อมฉุกเฉิน (เรียกต้นเทิร์น) ยังไม่ครบถือว่าไม่ผ่านเงื่อนไขจบช่วงชั้น</summary>
        public static void ResolveClearanceDeadline(GameState state)
        {
            var cl = state?.study?.clearance;
            if (cl == null || !cl.active || state.clock == null) return;
            if (state.clock.Turn + 1 >= cl.deadlineTurn) FailClearance(state);
        }

        /// <summary>ไม่ผ่านเงื่อนไขจบ: ตกซ้ำชั้น ม.3 หรือยังไม่ได้รับวุฒิ ม.6 (เรียนชั้นเดิมต่อและแก้งานค้างได้ภายหลัง)</summary>
        public static void FailClearance(GameState state)
        {
            var st = state?.study;
            var cl = st?.clearance;
            if (cl == null || !cl.active) return;
            cl.active = false;
            int repeats = 0;
            foreach (int g in st.repeatedGrades) if (g == cl.stageGrade) repeats++;
            if (repeats >= GameCatalog.MaxRepeatPerStage)
            {
                // ซ้ำชั้นครบเพดานแล้ว: ครูอนุโลมให้ผ่านช่วงชั้นเพื่อไม่ให้เกมค้างไม่จบ
                var rep = st.reports.FindLast(r => r.term == cl.reportTerm) ?? (st.reports.Count > 0 ? st.reports[st.reports.Count - 1] : null);
                TurnEngine.AddFeed(state, "GraduationCap", "game.feed.clearance.passed", "n:" + cl.stageGrade);
                PrepareAnnualPromotion(state, rep);
                return;
            }
            st.repeatedGrades.Add(cl.stageGrade);
            st.graduated = false;
            ExecuteRepeatYear(state);
            var p = state.player;
            TurnEngine.AddHappiness(p, -8);
            if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - 5, 0, 100);
            TurnEngine.AddFeed(state, "BookCrit",
                cl.stageGrade >= GameCatalog.Grades ? "game.feed.clearance.no_diploma" : "game.feed.clearance.repeat",
                "n:" + cl.stageGrade);
        }

        public static int ClearanceTurnsLeft(GameState state)
        {
            var cl = state?.study?.clearance;
            if (cl == null || !cl.active || state.clock == null) return 0;
            return Math.Max(0, cl.deadlineTurn - (state.clock.Turn + 1));
        }

        /// <summary>เตรียมข้อมูลสรุปการเลื่อนชั้นและเปลี่ยนห้องเมื่อจบเทอม 2 ของปีการศึกษา</summary>
        public static PendingPromotion PrepareAnnualPromotion(GameState state, TermReport term2Report)
        {
            var st = StudyPlan.Ensure(state);
            int fromGrade = term2Report?.grade ?? (state.MyRoom?.grade ?? 1);

            // จบ ม.6 เทอม 2 -> จบการศึกษา!
            if (fromGrade >= GameCatalog.Grades)
            {
                st.graduated = true;
                st.pendingPromotion = new PendingPromotion { active = false };
                TurnEngine.AddFeed(state, "GraduationCap", "game.feed.graduated", StudyPlan.FormatGpa(term2Report?.gpaxX100 ?? 0));
                return st.pendingPromotion;
            }

            int toGrade = fromGrade + 1;
            var myRoom = state.MyRoom;
            int oldRoomNum = myRoom?.number ?? 1;
            string oldTrack = CurriculumCatalog.EffectiveTrack(state);

            // ดึงรายงานเทอม 1 ของชั้นปีเดียวกันมาถ่วงน้ำหนัก (เทอม 1 = 45%, เทอม 2 = 55%)
            var term1Report = st.reports.FindLast(r => r.grade == fromGrade && r.termInYear == 1);
            int g1 = term1Report != null ? term1Report.gpaX100 : (term2Report?.gpaX100 ?? 250);
            int g2 = term2Report?.gpaX100 ?? 250;
            int rawYear = (term1Report != null ? term1Report.totalScore : (term2Report?.totalScore ?? 500)) + (term2Report?.totalScore ?? 500);
            bool playerClean = (term2Report?.cleanRecord ?? true);

            int playerIndex = ComputeYearlyIndex(g1, g2, rawYear, playerClean);
            var rng = new Random(unchecked(state.seed * 709 + fromGrade * 10007 + (term2Report?.term ?? 2) * 53));

            // 1. คำนวณคะแนนรายปีของนักเรียนทุกคนในชั้นปีนี้ (600 คน)
            var gradeStudents = state.world.students.Where(s => s != null && s.grade == fromGrade).ToList();
            var indexMap = new Dictionary<int, int>(gradeStudents.Count);
            foreach (var s in gradeStudents)
            {
                if (s.id == state.player.studentId)
                {
                    indexMap[s.id] = playerIndex;
                    continue;
                }
                StudyPlan.SimulateNpcAnnualIndex(state, s, fromGrade, rng, out int npcIdx);
                indexMap[s.id] = npcIdx;
            }

            var rankedAll = gradeStudents.OrderByDescending(s => indexMap[s.id]).ThenBy(s => s.id).ToList();
            int yearlyRank = rankedAll.FindIndex(s => s.id == state.player.studentId) + 1;
            if (yearlyRank <= 0) yearlyRank = rankedAll.Count;

            int wealth = CreationRules.Wealth(state.character);
            bool canPaySpecial = wealth >= GameCatalog.SpecialChooseMinWealth;

            // 2. กรณีรอยต่อ ม.3 -> ม.4: แยกสายการเรียนเต็มรูปแบบ 7 สาย (15 ห้อง)
            if (fromGrade == 3)
            {
                int gpax = term2Report?.gpaxX100 ?? g2;
                int mathSc = term2Report != null && term2Report.scores.Length > 1 ? term2Report.scores[1] : 60;
                int sciSc = term2Report != null && term2Report.scores.Length > 2 ? term2Report.scores[2] : 60;
                int engSc = term2Report != null && term2Report.scores.Length > 4 ? term2Report.scores[4] : 60;
                int socSc = term2Report != null && term2Report.scores.Length > 3 ? term2Report.scores[3] : 60;

                var eligible = new List<string>();
                if (playerClean && gpax >= 335 && mathSc >= 75 && sciSc >= 75 && canPaySpecial)
                    eligible.Add(CurriculumCatalog.TrackGifted);
                if (playerClean && gpax >= 275 && engSc >= 72 && canPaySpecial)
                    eligible.Add(CurriculumCatalog.TrackEpHs);
                if (gpax >= 260 || (mathSc >= 68 && sciSc >= 68))
                    eligible.Add(CurriculumCatalog.TrackSciMath);
                if (gpax >= 225 || mathSc >= 62 || engSc >= 65)
                    eligible.Add(CurriculumCatalog.TrackArtsMath);
                if (gpax >= 210 || engSc >= 62)
                {
                    eligible.Add(CurriculumCatalog.TrackArtsLangZh);
                    eligible.Add(CurriculumCatalog.TrackArtsLangJa);
                    eligible.Add(CurriculumCatalog.TrackArtsLangFr);
                }
                if (gpax >= 200 || socSc >= 60)
                    eligible.Add(CurriculumCatalog.TrackArtsSocial);
                eligible.Add(CurriculumCatalog.TrackArtsGeneral); // รองรับทุกคนเสมอ

                st.pendingPromotion = new PendingPromotion
                {
                    active = true,
                    fromGrade = fromGrade,
                    toGrade = toGrade,
                    oldRoomNumber = oldRoomNum,
                    oldTrackId = oldTrack,
                    yearlyRank = yearlyRank,
                    totalInGrade = rankedAll.Count,
                    yearlyIndex = playerIndex,
                    assignedRegularRoom = 13,
                    isM4Streaming = true,
                    epAffordable = canPaySpecial,
                    stemAffordable = canPaySpecial,
                    eligibleM4Tracks = eligible,
                };
                return st.pendingPromotion;
            }

            // 3. กรณี ม.1->ม.2, ม.2->ม.3, ม.4->ม.5, ม.5->ม.6
            bool inSpecial = myRoom != null && (myRoom.kind == "ep" || myRoom.kind == "stem");

            // จำลองจำนวนนักเรียนห้องพิเศษ (EP/STEM) ที่ "อยากขอย้ายลงห้องธรรมดา" หรือ "ลาออก" ทำให้เกิดที่นั่งว่าง!
            int epVacancies = SimulateSpecialOptDowns(state, fromGrade, GameCatalog.EpRoom, rng);
            int stemVacancies = SimulateSpecialOptDowns(state, fromGrade, GameCatalog.StemRoom, rng);

            // คำนวณห้องลำดับปกติที่ผู้เล่นจะได้หากอยู่/ย้ายลงสายห้องปกติ
            int assignedRegular;
            if (fromGrade <= 2)
            {
                var regPool = gradeStudents
                    .Where(s => s.id == state.player.studentId ||
                                (s.room >= 0 && s.room < state.world.rooms.Count && state.world.rooms[s.room].kind == "regular"))
                    .OrderByDescending(s => indexMap[s.id])
                    .ThenBy(s => s.id)
                    .ToList();
                int pos = Math.Max(0, regPool.FindIndex(s => s.id == state.player.studentId));
                assignedRegular = Clamp(pos / GameCatalog.StudentsPerRoom + 1, 1, GameCatalog.RegularRooms);
                if (!playerClean && assignedRegular <= 3) assignedRegular = 4; // ติด 0/ร/มส ไม่ได้อยู่ห้อง 1-3
            }
            else
            {
                // ม.4->ม.5 และ ม.5->ม.6: จัดลำดับห้องใหม่ภายในสายเดิม (เช่น วิทย์-คณิต ห้อง 1-5, ศิลป์-คำนวณ ห้อง 6-8)
                string targetTrack = inSpecial ? CurriculumCatalog.TrackSciMath : oldTrack;
                int[] trackRooms = CurriculumCatalog.RoomsForHighSchoolTrack(targetTrack);
                var sameTrack = gradeStudents
                    .Where(s => s.id == state.player.studentId ||
                                (s.room >= 0 && s.room < state.world.rooms.Count && trackRooms.Contains(state.world.rooms[s.room].number)))
                    .OrderByDescending(s => indexMap[s.id])
                    .ThenBy(s => s.id)
                    .ToList();
                int pos = Math.Max(0, sameTrack.FindIndex(s => s.id == state.player.studentId));
                int slot = Clamp(pos / GameCatalog.StudentsPerRoom, 0, trackRooms.Length - 1);
                assignedRegular = trackRooms[slot];
            }

            int engScore = term2Report != null && term2Report.scores.Length > 4 ? term2Report.scores[4] : 60;
            int mathScore = term2Report != null && term2Report.scores.Length > 1 ? term2Report.scores[1] : 60;
            int sciScore = term2Report != null && term2Report.scores.Length > 2 ? term2Report.scores[2] : 60;

            bool epOffer = !inSpecial && epVacancies > 0 && playerClean && (yearlyRank <= 60 || (engScore >= 78 && yearlyRank <= 160));
            bool stemOffer = !inSpecial && stemVacancies > 0 && playerClean && (yearlyRank <= 50 || (mathScore >= 78 && sciScore >= 78 && yearlyRank <= 140));

            st.pendingPromotion = new PendingPromotion
            {
                active = true,
                fromGrade = fromGrade,
                toGrade = toGrade,
                oldRoomNumber = oldRoomNum,
                oldTrackId = oldTrack,
                yearlyRank = yearlyRank,
                totalInGrade = rankedAll.Count,
                yearlyIndex = playerIndex,
                assignedRegularRoom = assignedRegular,
                canOptDown = inSpecial,
                mustOptDownPoor = inSpecial && !canPaySpecial,
                epOpenSeats = epVacancies,
                stemOpenSeats = stemVacancies,
                epOptDownNpcCount = epVacancies,
                stemOptDownNpcCount = stemVacancies,
                epOfferEligible = epOffer,
                stemOfferEligible = stemOffer,
                epAffordable = canPaySpecial,
                stemAffordable = canPaySpecial,
                isM4Streaming = false,
            };
            return st.pendingPromotion;
        }

        /// <summary>จำลองจำนวนนักเรียนห้อง EP/STEM ที่ขอย้ายลงห้องธรรมดา (เครียด/อยากมีเวลา/ลดภาระ) หรือลาออก (1-3 ที่นั่งต่อปี)</summary>
        static int SimulateSpecialOptDowns(GameState state, int grade, int specialRoomNum, Random rng)
        {
            var room = state.world.rooms.FirstOrDefault(r => r.grade == grade && r.number == specialRoomNum);
            if (room == null) return 0;
            int openSeats = 0;
            foreach (var s in state.world.students)
            {
                if (s == null || s.room != room.id || s.id == state.player.studentId) continue;
                var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                int chance = 2; // ลาออก/ย้ายโรงเรียนพื้นฐาน ~2%
                if (s.study < 60) chance += 14;
                if (s.wealth <= 2) chance += 12;
                if (traits.Contains("anxious") || traits.Contains("lazy") || traits.Contains("sleepyhead") || traits.Contains("easygoing"))
                    chance += 7;
                if (rng.Next(100) < chance)
                    openSeats++;
                if (openSeats >= 4) break;
            }
            return Math.Max(1, Math.Min(4, openSeats));
        }

        public static int ComputeYearlyIndex(int gpa1X100, int gpa2X100, int rawTwoTerms, bool cleanRecord)
        {
            double weightedGpa = gpa1X100 * 0.45 + gpa2X100 * 0.55;
            double rawBonus = Math.Min(1600, Math.Max(0, rawTwoTerms)) / 1600.0 * 60.0;
            int penalty = cleanRecord ? 0 : 75;
            return Math.Max(1, (int)Math.Round(weightedGpa + rawBonus - penalty, MidpointRounding.AwayFromZero));
        }

        /// <summary>ยืนยันการเลือกห้อง/สายการเรียนเมื่อเลื่อนชั้น และจัดกลุ่มเพื่อนร่วมชั้นใหม่ทั้งระดับชั้น</summary>
        public static bool ApplyPromotionDecision(GameState state, string choiceId)
        {
            var st = StudyPlan.Ensure(state);
            var prom = st.pendingPromotion;
            if (prom == null || !prom.active) return false;

            int fromGrade = prom.fromGrade;
            int toGrade = prom.toGrade;
            int targetRoomNum = prom.assignedRegularRoom;
            string targetTrack = CurriculumCatalog.DefaultTrackForRoom(toGrade, targetRoomNum);

            if (prom.isM4Streaming)
            {
                string pickedTrack = !string.IsNullOrEmpty(choiceId) && prom.eligibleM4Tracks.Contains(choiceId)
                    ? choiceId
                    : (prom.eligibleM4Tracks.Count > 0 ? prom.eligibleM4Tracks[0] : CurriculumCatalog.TrackArtsGeneral);
                targetTrack = pickedTrack;
                int[] rooms = CurriculumCatalog.RoomsForHighSchoolTrack(pickedTrack);
                // เลือกห้องในสายตามอันดับรายปี (เช่น วิทย์-คณิต 5 ห้อง อันดับต้นๆ อยู่ห้อง 1)
                int rankBucket = Clamp((prom.yearlyRank - 1) * rooms.Length / Math.Max(1, prom.totalInGrade), 0, rooms.Length - 1);
                targetRoomNum = rooms[rankBucket];
            }
            else if (choiceId == ChoiceStaySpecial && prom.canOptDown && !prom.mustOptDownPoor)
            {
                targetRoomNum = prom.oldRoomNumber;
                targetTrack = CurriculumCatalog.DefaultTrackForRoom(toGrade, targetRoomNum);
            }
            else if (choiceId == ChoiceJoinEp && prom.epOfferEligible && prom.epAffordable)
            {
                targetRoomNum = GameCatalog.EpRoom;
                targetTrack = CurriculumCatalog.DefaultTrackForRoom(toGrade, targetRoomNum);
            }
            else if (choiceId == ChoiceJoinStem && prom.stemOfferEligible && prom.stemAffordable)
            {
                targetRoomNum = GameCatalog.StemRoom;
                targetTrack = CurriculumCatalog.DefaultTrackForRoom(toGrade, targetRoomNum);
            }
            else
            {
                targetRoomNum = prom.assignedRegularRoom;
                targetTrack = CurriculumCatalog.DefaultTrackForRoom(toGrade, targetRoomNum);
            }

            ExecuteGradeMove(state, fromGrade, toGrade, targetRoomNum, targetTrack);
            prom.active = false;

            // แจ้งข่าวลงฟีด
            if (prom.isM4Streaming)
            {
                TurnEngine.AddFeed(state, "GraduationCap", "game.feed.promo.m4_track",
                    "k:game.track." + targetTrack, "r:" + state.world.playerRoom);
            }
            else if (choiceId == ChoiceRegular && prom.canOptDown)
            {
                TurnEngine.AddFeed(state, "School", "game.feed.promo.opt_down",
                    "r:" + state.world.playerRoom, "n:" + TurnEngine.Allowance(state));
            }
            else if (targetRoomNum != prom.oldRoomNumber)
            {
                string dirKey = (targetRoomNum < prom.oldRoomNumber || targetRoomNum >= GameCatalog.EpRoom)
                    ? "game.feed.promo.moved_up"
                    : "game.feed.promo.moved_down";
                TurnEngine.AddFeed(state, "School", dirKey, "n:" + toGrade, "r:" + state.world.playerRoom);
            }
            else
            {
                TurnEngine.AddFeed(state, "School", "game.feed.promo.same_room", "n:" + toGrade, "r:" + state.world.playerRoom);
            }

            StudyPlan.Ensure(state);
            StudyPlan.RefreshStudyEnergy(state, resetTurn: true, logTrim: false);
            return true;
        }

        /// <summary>สำหรับกรณีเดินเทิร์นจำลองโดยไม่เปิด UI: ยืนยันการเลื่อนชั้นให้อัตโนมัติตามค่าเริ่มต้นที่เหมาะสม</summary>
        public static void AutoApplyPendingPromotion(GameState state)
        {
            var prom = state?.study?.pendingPromotion;
            if (prom == null || !prom.active) return;
            if (prom.isM4Streaming)
            {
                string pick = prom.eligibleM4Tracks != null && prom.eligibleM4Tracks.Count > 0
                    ? prom.eligibleM4Tracks[0]
                    : CurriculumCatalog.TrackArtsGeneral;
                ApplyPromotionDecision(state, pick);
            }
            else if (prom.canOptDown && !prom.mustOptDownPoor)
            {
                ApplyPromotionDecision(state, ChoiceStaySpecial);
            }
            else
            {
                ApplyPromotionDecision(state, ChoiceRegular);
            }
        }

        /// <summary>
        /// เลื่อนชั้นทั้งโรงเรียนพร้อมกันตอนสิ้นปีการศึกษา:
        /// 1) ม.6 จบการศึกษา (grade = 7, room = -1 โดยคง student.id ไว้ใน relations)
        /// 2) ม.1–ม.5 เลื่อนชั้นขึ้นพร้อมกันทุกคน + จัดลำดับห้องเรียนใหม่จริงตามคะแนนรายปี (600 คนในรุ่นผู้เล่น + รุ่นอื่น ๆ)
        /// 3) รับรุ่นน้อง ม.1 เข้าใหม่ และรัน Complex New-Year NPC Relationships (ดีใจที่ได้อยู่ห้องเดิม/ใจหายที่แยกห้อง/ปรับวงเพื่อน)
        /// </summary>
        static void ExecuteGradeMove(GameState state, int fromGrade, int toGrade, int targetRoomNum, string targetTrack)
        {
            var w = state.world;
            // หาห้องปลายทางในชั้นใหม่เสมอ ถ้าไม่พบเลขห้องที่ระบุให้ใช้ห้องปกติของชั้นใหม่แทน (ห้ามค้างอยู่ห้องของชั้นเดิม)
            var targetRoom = w.rooms.FirstOrDefault(r => r != null && r.grade == toGrade && r.number == targetRoomNum)
                ?? w.rooms.FirstOrDefault(r => r != null && r.grade == toGrade && r.kind == "regular")
                ?? w.rooms.FirstOrDefault(r => r != null && r.grade == toGrade);
            if (targetRoom == null) return;
            if (targetRoom.number != targetRoomNum)
            {
                targetRoomNum = targetRoom.number;
                targetTrack = CurriculumCatalog.DefaultTrackForRoom(toGrade, targetRoomNum);
            }
            RunSchoolYear(state, fromGrade, toGrade, targetRoom, targetTrack, fromGrade);
        }

        /// <summary>
        /// ผู้เล่นไม่ผ่านเงื่อนไขจบช่วงชั้นแล้วต้องเรียนชั้นเดิมซ้ำ: ทั้งโรงเรียนยังขึ้นปีการศึกษาใหม่ตามปกติ
        /// (ม.6 จบ รุ่นอื่นเลื่อนชั้น รับ ม.1 ใหม่) ส่วนผู้เล่นอยู่ห้องเดิมกับรุ่นน้องที่เลื่อนขึ้นมา
        /// </summary>
        static void ExecuteRepeatYear(GameState state)
        {
            var room = state.MyRoom;
            if (room == null) return;
            string track = string.IsNullOrEmpty(state.Me.trackId) ? CurriculumCatalog.DefaultTrackForRoom(room.grade, room.number) : state.Me.trackId;
            RunSchoolYear(state, room.grade, room.grade, room, track, room.grade - 1);
            StudyPlan.Ensure(state);
            StudyPlan.RefreshStudyEnergy(state, resetTurn: true, logTrim: false);
        }

        /// <summary>เดินปีการศึกษาทั้งโรงเรียนแล้ววางผู้เล่นลงห้อง targetRoom · playerCohortFrom = รุ่นที่ต้องเว้นที่นั่งให้ผู้เล่นในห้องปลายทาง</summary>
        static void RunSchoolYear(GameState state, int fromGrade, int toGrade, Room targetRoom, string targetTrack, int playerCohortFrom)
        {
            var w = state.world;
            int targetRoomNum = targetRoom.number;
            var me = state.Me;
            var oldRoom = state.MyRoom;
            int oldRoomId = oldRoom?.id ?? -1;
            int yearSalt = (state.clock?.week ?? 1) + toGrade * 37;
            var rng = new Random(unchecked(state.seed * 829 + toGrade * 4099 + targetRoomNum * 31 + yearSalt));

            // เก็บข้อมูลห้องเดิมก่อนย้าย (ใช้คำนวณปฏิกิริยาความสัมพันธ์ตอนเปิดปีการศึกษาใหม่)
            var oldClassmateIds = new HashSet<int>();
            var oldRoomNumByStudent = new Dictionary<int, int>();
            var graduatingSeniorIds = new List<int>();
            foreach (var s in w.students)
            {
                if (s == null || s.room < 0 || s.room >= w.rooms.Count) continue;
                oldRoomNumByStudent[s.id] = w.rooms[s.room].number;
                if (s.room == oldRoomId && s.id != me.id) oldClassmateIds.Add(s.id);
                if (s.grade == GameCatalog.Grades && s.id != me.id) graduatingSeniorIds.Add(s.id);
            }

            // 1. นักเรียน ม.6 จบการศึกษา (คงตัวตนและ id ไว้เป็นศิษย์เก่า ไม่ลบออกจาก list)
            foreach (int sid in graduatingSeniorIds)
            {
                var sen = w.students[sid];
                sen.grade = GameCatalog.Grades + 1;
                sen.room = -1;
                sen.trackId = "";
            }

            // 2. เลื่อนชั้น ม.5 -> ม.6, ..., ม.1 -> ม.2 (ทำจากบนลงล่าง + จัดลำดับห้องใหม่จริงทุกรุ่น!)
            for (int g = GameCatalog.Grades - 1; g >= 1; g--)
            {
                bool isPlayerCohort = (g == playerCohortFrom);
                PromoteAndResortGradeCohort(state, g, g + 1, isPlayerCohort, targetRoomNum, targetTrack, rng);
            }

            // 3. รับรุ่นน้อง ม.1 ใหม่เข้าห้อง ม.1/1–ม.1/15
            WorldGenerator.SpawnIncomingGrade1(state, yearSalt);

            // 4. อัปเดตข้อมูลผู้เล่น ห้องเรียน ครูประจำชั้น ค่าขนม และจำนวนนักเรียนจริงทุกห้อง
            me.room = targetRoom.id;
            me.grade = toGrade;
            me.trackId = targetTrack;
            w.playerRoom = targetRoom.id;
            RoomItemSystem.Ensure(state, PlaceCatalog.PlaceClassroom);
            if (state.character != null)
            {
                state.character.grade = toGrade;
                state.character.ApplySchoolUniform();
            }

            targetRoom.trackId = targetTrack;
            // ครูอยู่ประจำชั้น: ขึ้นชั้นใหม่เจอครูประจำวิชาและครูประจำชั้นชุดใหม่ของห้องนั้น ครูชั้นก่อนยังรู้จักกันเหมือนเดิม
            WorldGenerator.EnsureTeacherStaff(state);
            WorldGenerator.LinkRoomTeachers(state, targetRoom);
            foreach (var rm in w.rooms)
            {
                if (rm == null) continue;
                rm.head = -1;
                rm.studentCount = w.students.Count(s => s != null && s.room == rm.id);
            }

            state.player.allowanceCut = GameCatalog.AllowanceCut(targetRoom.kind);
            state.study.trackId = targetTrack;

            // 5. เชื่อมเพื่อนร่วมห้องใหม่เข้า relations (คนเก่าที่แยกห้องยังอยู่ใน relations เป็นเพื่อนต่างห้องในชั้นเดียวกัน!)
            var newClassmates = w.students.Where(s => s != null && s.room == targetRoom.id && s.id != me.id).ToList();
            int deepAdded = 0, introductions = 0;
            foreach (var mate in newClassmates)
            {
                if (deepAdded < GameCatalog.DeepClassmates && mate.tier < 2)
                {
                    mate.tier = 2;
                    deepAdded++;
                }
                var relation = PeopleSystem.FindStudentRelation(state, mate.id);
                if (relation == null)
                {
                    relation = new Relation
                    {
                        student = mate.id,
                        close = GameCatalog.RelationStart + (mate.group == me.group ? GameCatalog.RelationSameGroup : 0),
                        trust = GameCatalog.RelationStart,
                        respect = GameCatalog.RelationStart,
                    };
                    state.relations.Add(relation);
                }
                if (!relation.known && introductions < GameCatalog.KnownAtStart)
                {
                    relation.known = true;
                    relation.unlockedMask |= 11;
                    introductions++;
                }
            }

            // 6. รัน Complex New-Year NPC Relationships (ดีใจที่ได้อยู่ห้องเดิม, ใจหายที่แยกห้อง, ปรับวงสังคมเพื่อน, อำลารุ่นพี่ ม.6)
            SocialSystem.OnNewAcademicYear(state, fromGrade, toGrade, oldRoomId, oldClassmateIds, oldRoomNumByStudent, graduatingSeniorIds, rng);
            ClubSystem.OnNewAcademicYear(state, toGrade);
            // ความรักข้ามห้อง/ข้ามสาย เป้าหมายคู่ "อยู่ห้องเดียวกันอีกปี" และรุ่นพี่แฟนที่เรียนจบไปก่อน
            RomanceSystem.OnNewAcademicYear(state, fromGrade, toGrade);
            HostilitySystem.OnNewSchoolYear(state);
            GrowthSystem.InitializeSchool(state);
        }

        /// <summary>จัดลำดับห้องเรียนใหม่จริงให้นักเรียนทั้ง 600 คนในชั้นปี g เมื่อเลื่อนขึ้นชั้น g+1</summary>
        static void PromoteAndResortGradeCohort(
            GameState state, int fromGrade, int toGrade, bool isPlayerCohort,
            int playerTargetRoomNum, string playerTargetTrack, Random rng)
        {
            var w = state.world;
            int myId = state.player.studentId;
            var cohort = w.students.Where(s => s != null && s.grade == fromGrade && s.room >= 0 && s.id != myId).ToList();
            if (cohort.Count == 0) return;

            var destRooms = new Dictionary<int, Room>();
            foreach (var r in w.rooms)
                if (r != null && r.grade == toGrade) destRooms[r.number] = r;

            // อัปเดตพัฒนาการผลการเรียนรายปีของ NPC แต่ละคนตามนิสัยก่อนจัดห้องใหม่ (ให้มีคนพุ่งขึ้น-ร่วงลงสมจริง)
            var indexMap = new Dictionary<int, int>(cohort.Count);
            foreach (var s in cohort)
            {
                var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                int growth = rng.Next(-3, 5)
                    + (traits.Contains("diligent") || traits.Contains("nerd") || traits.Contains("bookworm") ? 3 : 0)
                    - (traits.Contains("lazy") || traits.Contains("procrastinator") ? 3 : 0);
                s.study = Clamp(s.study + growth, 15, 98);
                StudyPlan.SimulateNpcAnnualIndex(state, s, fromGrade, rng, out int idx);
                indexMap[s.id] = idx;
            }

            int RoomCap(int roomNum) => (isPlayerCohort && roomNum == playerTargetRoomNum)
                ? GameCatalog.StudentsPerRoom - 1
                : GameCatalog.StudentsPerRoom;

            void PlaceInRoom(Student s, int roomNum, string track)
            {
                if (!destRooms.TryGetValue(roomNum, out var rm)) rm = destRooms.Values.First();
                s.grade = toGrade;
                s.room = rm.id;
                s.trackId = string.IsNullOrEmpty(track) ? CurriculumCatalog.DefaultTrackForRoom(toGrade, rm.number) : track;
            }

            // กรณี ม.3 -> ม.4: แยกสายการเรียนเต็มรูปแบบ 7 สาย (15 ห้อง) ตามคะแนนและความถนัดของ NPC
            if (fromGrade == 3)
            {
                var buckets = new Dictionary<int, List<Student>>();
                for (int n = 1; n <= GameCatalog.RoomsPerGrade; n++) buckets[n] = new List<Student>();

                var sorted = cohort.OrderByDescending(s => indexMap[s.id]).ThenBy(s => s.id).ToList();
                var overflow = new List<Student>();

                foreach (var s in sorted)
                {
                    int prefRoom = PickM4RoomForNpc(s, indexMap[s.id], buckets, RoomCap, rng);
                    if (prefRoom > 0) buckets[prefRoom].Add(s);
                    else overflow.Add(s);
                }
                foreach (var s in overflow)
                {
                    int open = Enumerable.Range(1, GameCatalog.RoomsPerGrade)
                        .OrderBy(n => buckets[n].Count)
                        .First();
                    buckets[open].Add(s);
                }
                foreach (var kv in buckets)
                {
                    string trk = CurriculumCatalog.DefaultTrackForRoom(toGrade, kv.Key);
                    foreach (var s in kv.Value) PlaceInRoom(s, kv.Key, trk);
                }
                return;
            }

            // กรณี ม.1->ม.2, ม.2->ม.3, ม.4->ม.5, ม.5->ม.6
            var epStay = new List<Student>();
            var stemStay = new List<Student>();
            var regularPool = new List<Student>();

            foreach (var s in cohort)
            {
                int curNum = (s.room >= 0 && s.room < w.rooms.Count) ? w.rooms[s.room].number : 1;
                if (curNum == GameCatalog.EpRoom || curNum == GameCatalog.StemRoom)
                {
                    var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                    int optDownChance = 2 + (s.study < 60 ? 14 : 0) + (s.wealth <= 2 ? 12 : 0)
                        + (traits.Contains("anxious") || traits.Contains("lazy") || traits.Contains("sleepyhead") ? 7 : 0);
                    if (rng.Next(100) < optDownChance)
                        regularPool.Add(s); // เด็กห้องพิเศษขอย้ายลงห้องธรรมดา!
                    else if (curNum == GameCatalog.EpRoom)
                        epStay.Add(s);
                    else
                        stemStay.Add(s);
                }
                else
                {
                    regularPool.Add(s);
                }
            }

            // เติมที่นั่งว่างใน EP (14) และ STEM (15) จากเด็กห้องปกติที่คะแนนเด่นและฐานะถึง
            regularPool = regularPool.OrderByDescending(s => indexMap[s.id]).ThenBy(s => s.id).ToList();
            int stemCap = RoomCap(GameCatalog.StemRoom);
            for (int i = 0; i < regularPool.Count && stemStay.Count < stemCap; i++)
            {
                if (regularPool[i].wealth >= GameCatalog.SpecialChooseMinWealth && regularPool[i].study >= 70)
                {
                    stemStay.Add(regularPool[i]);
                    regularPool.RemoveAt(i--);
                }
            }
            int epCap = RoomCap(GameCatalog.EpRoom);
            for (int i = 0; i < regularPool.Count && epStay.Count < epCap; i++)
            {
                if (regularPool[i].wealth >= GameCatalog.SpecialChooseMinWealth && regularPool[i].study >= 64)
                {
                    epStay.Add(regularPool[i]);
                    regularPool.RemoveAt(i--);
                }
            }
            // หากห้องพิเศษเกิน cap (เช่น ผู้เล่นเพิ่งย้ายเข้า) ให้ดันอันดับท้ายลงห้องปกติ
            while (stemStay.Count > stemCap) { var drop = stemStay.OrderBy(s => indexMap[s.id]).First(); stemStay.Remove(drop); regularPool.Add(drop); }
            while (epStay.Count > epCap) { var drop = epStay.OrderBy(s => indexMap[s.id]).First(); epStay.Remove(drop); regularPool.Add(drop); }

            foreach (var s in epStay) PlaceInRoom(s, GameCatalog.EpRoom, CurriculumCatalog.DefaultTrackForRoom(toGrade, GameCatalog.EpRoom));
            foreach (var s in stemStay) PlaceInRoom(s, GameCatalog.StemRoom, CurriculumCatalog.DefaultTrackForRoom(toGrade, GameCatalog.StemRoom));

            if (fromGrade <= 2)
            {
                // ม.1->ม.2 และ ม.2->ม.3: จัดเรียงห้องปกติ 1..13 ใหม่ตามอันดับคะแนนรายปีจริง!
                var rankedReg = regularPool.OrderByDescending(s => indexMap[s.id]).ThenBy(s => s.id).ToList();
                int idx = 0;
                for (int roomNum = 1; roomNum <= GameCatalog.RegularRooms; roomNum++)
                {
                    int cap = RoomCap(roomNum);
                    for (int k = 0; k < cap && idx < rankedReg.Count; k++)
                        PlaceInRoom(rankedReg[idx++], roomNum, CurriculumCatalog.TrackRegular);
                }
                while (idx < rankedReg.Count)
                    PlaceInRoom(rankedReg[idx++], GameCatalog.RegularRooms, CurriculumCatalog.TrackRegular);
            }
            else
            {
                // ม.4->ม.5 และ ม.5->ม.6: จัดลำดับห้องใหม่ภายในสายการเรียนเดิมของแต่ละคน
                var byTrack = new Dictionary<string, List<Student>>();
                foreach (var s in regularPool)
                {
                    int curNum = (s.room >= 0 && s.room < w.rooms.Count) ? w.rooms[s.room].number : 13;
                    string trk = !string.IsNullOrEmpty(s.trackId) ? s.trackId : CurriculumCatalog.DefaultTrackForRoom(fromGrade, curNum);
                    if (trk == CurriculumCatalog.TrackGifted || trk == CurriculumCatalog.TrackEpHs) trk = CurriculumCatalog.TrackSciMath;
                    if (!byTrack.TryGetValue(trk, out var list)) byTrack[trk] = list = new List<Student>();
                    list.Add(s);
                }
                var leftover = new List<Student>();
                var roomFill = new Dictionary<int, int>();
                for (int n = 1; n <= GameCatalog.RegularRooms; n++) roomFill[n] = 0;

                foreach (var kv in byTrack)
                {
                    int[] rooms = CurriculumCatalog.RoomsForHighSchoolTrack(kv.Key);
                    var ranked = kv.Value.OrderByDescending(s => indexMap[s.id]).ThenBy(s => s.id).ToList();
                    int idx = 0;
                    foreach (int rNum in rooms)
                    {
                        if (rNum > GameCatalog.RegularRooms) continue;
                        int cap = RoomCap(rNum);
                        while (roomFill[rNum] < cap && idx < ranked.Count)
                        {
                            PlaceInRoom(ranked[idx++], rNum, kv.Key);
                            roomFill[rNum]++;
                        }
                    }
                    while (idx < ranked.Count) leftover.Add(ranked[idx++]);
                }
                foreach (var s in leftover)
                {
                    int bestRoom = Enumerable.Range(1, GameCatalog.RegularRooms).OrderBy(n => roomFill[n]).First();
                    PlaceInRoom(s, bestRoom, CurriculumCatalog.DefaultTrackForRoom(toGrade, bestRoom));
                    roomFill[bestRoom]++;
                }
            }
        }

        static int PickM4RoomForNpc(Student s, int annualIdx, Dictionary<int, List<Student>> buckets, Func<int, int> capOf, Random rng)
        {
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";
            var prefs = new List<int>();
            if (s.wealth >= GameCatalog.SpecialChooseMinWealth && s.study >= 78 && (grp == "nerd" || rng.Next(100) < 35))
                prefs.Add(GameCatalog.StemRoom); // ห้อง 15 Gifted
            if (s.wealth >= GameCatalog.SpecialChooseMinWealth && s.study >= 66 && rng.Next(100) < 30)
                prefs.Add(GameCatalog.EpRoom);   // ห้อง 14 EP

            if (grp == "nerd" || s.study >= 68) prefs.AddRange(new[] { 1, 2, 3, 4, 5 });
            else if (grp == "artist") prefs.AddRange(new[] { 9, 10, 11, 12, 13 });
            else if (grp == "activist") prefs.AddRange(new[] { 12, 6, 7, 8, 13 });
            else if (s.study >= 56) prefs.AddRange(new[] { 6, 7, 8, 4, 5, 12 });
            else prefs.AddRange(new[] { 13, 12, 9, 10, 11, 8 });

            foreach (int r in prefs)
                if (buckets[r].Count < capOf(r)) return r;
            return -1;
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
