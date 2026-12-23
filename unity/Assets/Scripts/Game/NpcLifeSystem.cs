using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ชีวิตของ NPC ทุกคนในโรงเรียน (ผู้ออกแบบสั่ง 2026-12-02: 3,600 คน ละเอียดเท่ากันทุกคน ไม่ต้องรู้จักผู้เล่น)
    /// ทุกเทิร์น: ช่วงขยันหรือขี้เกียจ ผลการเรียนขยับ ความเครียดตามช่วงสอบ อารมณ์ขยับตามเรื่องที่เจอ
    /// ปัญหาที่เกิดจากสภาพจริง (กังวลสอบ สอบตก ทะเลาะ เหงา หลุดกลุ่ม หมดไฟ) และหายเมื่อเงื่อนไขหมด
    /// สิ่งที่กำลังทำในเทิร์นนี้ และจุดยืน 3 แกนที่เอนตามเพื่อนสนิท แก๊ง เหตุการณ์ในโรงเรียน และการคุยกับผู้เล่น
    /// มิตรภาพและแก๊งของทุกห้องเดินใน CliqueSystem · เรื่องเด่นเก็บลง gossipPool ให้เพื่อนสนิทเอามาเล่า
    /// ชมรมและความรักวัยเรียน: มีช่องข้อมูลใน Student แล้ว แต่ยังไม่มีระบบเขียนค่า (รอรอบหน้า)
    /// </summary>
    public static class NpcLifeSystem
    {
        public const int GossipPoolMax = 60;
        const int FeelingTurns = 6;           // ความรู้สึกเด่นค้างอยู่กี่เทิร์น
        const int ProblemMaxTurns = 9;        // ปัญหาที่ไม่มีเงื่อนไขค้าง หายเองในราว 3 สัปดาห์

        // ---------------- ตั้งค่าครั้งแรก ----------------

        /// <summary>ทุกห้องมีแก๊งและเส้นสัมพันธ์ และ NPC ทุกคนมีค่าชีวิต (เซฟเก่าเริ่มตอนเดินเทิร์นแรกหลังอัปเดต)</summary>
        public static void EnsureWholeSchool(GameState state)
        {
            if (state?.world?.students == null || !state.placed) return;
            var soc = SocialSystem.Ensure(state);
            if (!soc.wholeSchoolLifeV1)
            {
                CliqueSystem.Ensure(state);
                foreach (int roomId in state.world.students
                    .Where(s => s != null && s.id != state.player.studentId && !SocialSystem.IsGraduatedOrInactive(s))
                    .Select(s => s.room).Distinct().ToList())
                    CliqueSystem.EnsureRoomCliques(state, roomId);
                soc.wholeSchoolLifeV1 = true;
            }
            EnsureStudentLives(state);
        }

        // Student IDs are append-only. A deserialized world starts with an empty cursor.
        internal static void EnsureStudentLives(GameState state)
        {
            var students = state.world.students;
            for (int i = state.world.lifeCheckedCount; i < students.Count; i++)
            {
                var s = students[i];
                if (s != null && s.lifeInit == 0 && s.id != state.player.studentId) InitLife(state, s);
            }
            state.world.lifeCheckedCount = students.Count;
        }

        static void InitLife(GameState state, Student s)
        {
            uint h = Hash(state.seed ^ 0x11FE, s.id, 7);
            s.lifeInit = 1;
            s.mood = Clamp(MoodBaseline(s) + (int)(h % 11u) - 5, 20, 95);
            s.stress = Clamp(22 + (int)((h >> 5) % 20u), 0, 100);
            int dil = 45 + (int)((h >> 9) % 21u) - 10;
            if (Has(s, "diligent") || Has(s, "planner") || Has(s, "serious")) dil += 18;
            if (Has(s, "lazy") || Has(s, "procrastinator") || Has(s, "easily_bored")) dil -= 18;
            s.diligence = Clamp(dil, 5, 95);
        }

        static int MoodBaseline(Student s)
        {
            int b = 60;
            if (Has(s, "cheerful") || Has(s, "funny") || Has(s, "optimist")) b += 8;
            if (Has(s, "anxious") || Has(s, "sensitive_feelings") || Has(s, "pessimist")) b -= 8;
            if (Has(s, "loner")) b -= 3;
            return b;
        }

        // ---------------- เดินเทิร์น ----------------

        public static void OnTurnAdvance(GameState state, Random rng)
        {
            EnsureWholeSchool(state);
            AdvancePrepared(state);
        }

        // SocialSystem already prepared the school before updating cliques and goals.
        internal static void AdvancePrepared(GameState state)
        {
            if (state?.world?.students == null || !state.placed || state.clock == null) return;
            int turn = state.clock.Turn;
            int week = state.clock.week, day = state.clock.day;
            int weekInTerm = ((week - 1) % GameCatalog.TermWeeks) + 1;
            bool crunch = TurnEngine.IsExamCrunchWeek(week);
            bool examResultDay = day == 2 && (weekInTerm == GameCatalog.MidtermWeekInTerm || weekInTerm == TurnEngine.FinalWeekInTerm(week));
            int myId = state.player.studentId;
            int gossipBudget = 6;

            foreach (var s in state.world.students)
            {
                if (s == null || s.id == myId || SocialSystem.IsGraduatedOrInactive(s)) continue;
                uint h = Hash(state.seed ^ 0x2B7D, turn, s.id);

                // 1. ช่วงขยันหรือขี้เกียจ: ราว 8% ต่อเทิร์นที่จะเปลี่ยนช่วง นิสัยดึงทิศทาง
                if (h % 100u < 8u)
                {
                    int swing = (int)((h >> 7) % 41u) - 20;
                    if (Has(s, "diligent") || Has(s, "planner")) swing += 6;
                    if (Has(s, "lazy") || Has(s, "procrastinator")) swing -= 6;
                    s.diligence = Clamp(s.diligence + swing, 5, 95);
                }

                // 2. ผลการเรียนขยับสัปดาห์ละครั้งตามช่วงขยัน (ใกล้สอบคนขยันเร่งขึ้นอีก)
                if (turn % 3 == s.id % 3)
                {
                    int d = s.diligence >= 65 ? 1 : s.diligence <= 35 ? -1 : 0;
                    if (crunch && s.diligence >= 50) d += 1;
                    if (s.problem == "burned_out") d -= 1;
                    if (d != 0) s.study = Clamp(s.study + d, 15, 98);
                }

                // 3. ความเครียดเคลื่อนเข้าหาเป้าตามช่วงสอบ ผลการเรียน และปัญหาที่ค้าง
                int stressTarget = 24 + (crunch ? 18 : 0) + (crunch && s.study < 50 ? 14 : 0)
                    + (string.IsNullOrEmpty(s.problem) ? 0 : 14) + (s.diligence >= 80 && crunch ? 6 : 0);
                s.stress = Clamp(s.stress + (stressTarget - s.stress) / 4, 0, 100);

                // 4. อารมณ์เคลื่อนเข้าหาพื้นฐานของนิสัย หักด้วยความเครียดและปัญหา
                int moodTarget = MoodBaseline(s) - Math.Max(0, s.stress - 40) / 2 - (string.IsNullOrEmpty(s.problem) ? 0 : 10);
                s.mood = Clamp(s.mood + (moodTarget - s.mood) / 5, 5, 100);

                // 5. ผลสอบกลางภาคและปลายภาค
                if (examResultDay)
                {
                    int score = s.study + (int)((h >> 12) % 25u) - 12;
                    int subj = WeakSubjectOf(state, s);
                    if (score < 40)
                    {
                        SetProblem(state, s, "failed_exam", subj);
                        AddMood(s, -12);
                        if (gossipBudget > 0 && (h >> 3) % 4u == 0u) { AddGossip(state, "failed_exam", s.id, -1, subj); gossipBudget--; }
                    }
                    else if (score >= 92 && (h >> 20) % 2u == 0u)
                    {
                        SetFeeling(state, s, "proud_grade", -1);
                        AddMood(s, 8);
                        // ได้คะแนนดีลดการเอนไปทางความเท่าเทียมนิดหน่อย สอบตกเอนไปทางความเท่าเทียม (Claude ตัดสินเอง)
                        s.equality = Clamp(s.equality - 1, -100, 100);
                        if (gossipBudget > 0 && (h >> 3) % 6u == 0u) { AddGossip(state, "top_exam", s.id, -1, -1); gossipBudget--; }
                    }
                }

                // 6. ปัญหาเกิดจากสภาพจริง และหายเมื่อเงื่อนไขหมด
                UpdateProblem(state, s, turn, crunch, h);

                // 7. สิ่งที่กำลังทำในเทิร์นนี้
                PickDoing(state, s, turn, h);

                // 8. จุดยืนเอนตามเพื่อนสนิทและแก๊ง (คนละ 1 ครั้งต่อ 2 สัปดาห์)
                if (turn % 6 == s.id % 6) DriftIdeologyTowardPeers(state, s);

                // 9. ความรู้สึกที่คนนี้มีตอนอยู่กับผู้เล่น ขยับตามชีวิตจริงของเขาด้วย
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel != null && rel.mindInit)
                {
                    rel.npcHappiness = Clamp(rel.npcHappiness + (s.mood - rel.npcHappiness) / 10, 0, 100);
                    rel.npcStress = Clamp(rel.npcStress + (s.stress - rel.npcStress) / 10, 0, 100);
                }
            }

            // 10. วันจันทร์คาบชุมนุม: อารมณ์ตามความพอใจในชุมนุม ได้เพื่อนต่างห้อง เด็กเหงาเจอเพื่อนในชุมนุม
            ClubSystem.ApplyNpcClubMonday(state);
        }

        static void UpdateProblem(GameState state, Student s, int turn, bool crunch, uint h)
        {
            if (!string.IsNullOrEmpty(s.problem))
            {
                bool clear = false;
                switch (s.problem)
                {
                    case "worried_exam": clear = !crunch; break;
                    case "fight":
                        var e = s.problemArg >= 0 ? CliqueSystem.FindEdge(state, s.id, s.problemArg) : null;
                        if (e == null || turn - s.problemSince > ProblemMaxTurns * 2) { clear = true; break; }
                        // ง้อกันเองได้ราว 12% ต่อเทิร์นหลังทะเลาะเกิน 1 สัปดาห์
                        if (s.personalGoal?.kind != NpcGoalKind.Reconcile && !NpcBrainSystem.Unsafe(s, s.problemArg, e)
                            && turn - s.problemSince >= 3 && h % 100u < 12u && s.problemArg < state.world.students.Count)
                        {
                            e.bond = Clamp(Math.Max(e.bond, 0) + 22, -100, 100);
                            e.tension = Clamp(e.tension - 30, 0, 100);
                            CliqueSystem.UpdateEdgeLabel(e, s.cliqueId > 0 && s.cliqueId == state.world.students[s.problemArg].cliqueId);
                            OnReconcile(state, s, state.world.students[s.problemArg]);
                            return;
                        }
                        clear = e.bond >= 15 && e.tension < 40;
                        break;
                    case "lonely": clear = HasCloseTie(state, s); break;
                    case "depressed": clear = !s.depressed; break;
                    case "burned_out": clear = s.stress < 55; break;
                    default: clear = turn - s.problemSince > ProblemMaxTurns; break;
                }
                if (clear) ClearProblem(s);
                return;
            }

            if (crunch && s.study < 52 && h % 100u < 30u)
                SetProblem(state, s, "worried_exam", WeakSubjectOf(state, s));
            else if (s.stress >= 80 && h % 100u < 40u)
                SetProblem(state, s, "burned_out", -1);
            else if (s.cliqueId < 0 && !HasCloseTie(state, s) && !Has(s, "loner") && h % 100u < 6u)
                SetProblem(state, s, "lonely", -1);
        }

        static void PickDoing(GameState state, Student s, int turn, uint h)
        {
            s.doingArg = -1;
            if (s.brain != null && s.brain.lastActionTurn == turn && s.brain.lastAction != NpcGoalKind.None)
            {
                var action = s.brain.lastAction;
                s.doing = action == NpcGoalKind.Study ? "studying" : action == NpcGoalKind.Friendship
                    ? "with_friend" : action.ToString().ToLowerInvariant();
                s.doingArg = s.brain.actionPeer;
                return;
            }
            var c = s.cliqueId > 0 ? CliqueSystem.FindClique(state, s.cliqueId) : null;
            if (c != null && c.lastActivityTurn == turn && !string.IsNullOrEmpty(c.lastActivityKey))
            {
                s.doing = c.lastActivityKey; // clique_study_circle · clique_sports_drill ฯลฯ
                s.doingArg = c.leaderId;
                return;
            }
            if (s.problem == "worried_exam" || s.problem == "failed_exam") { s.doing = "cramming"; s.doingArg = s.problemArg; return; }
            int r = (int)((h >> 15) % 100u);
            if (!string.IsNullOrEmpty(s.club) && r < 70 && ClubSystem.IsClubMondayNow(state))
            {
                s.doing = "club";
                s.doingArg = ClubSystem.ClubIndexOfStudent(s);
                return;
            }
            if (s.diligence >= 65 && r < 45) { s.doing = r < 20 ? "library" : "studying"; return; }
            if (s.friend >= 0 && r < 60) { s.doing = "with_friend"; s.doingArg = s.friend; return; }
            string g = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";
            switch (g)
            {
                case "jock": s.doing = "sport"; break;
                case "artist": s.doing = "art"; break;
                case "troll": s.doing = "prank"; break;
                case "activist": s.doing = "council"; break;
                case "nerd": s.doing = "reading"; break;
                default: s.doing = r < 80 ? "canteen" : "phone"; break;
            }
        }

        static void DriftIdeologyTowardPeers(GameState state, Student s)
        {
            var peers = new List<Student>();
            if (s.friend >= 0 && s.friend < state.world.students.Count && s.friend != state.player.studentId)
                peers.Add(state.world.students[s.friend]);
            var c = s.cliqueId > 0 ? CliqueSystem.FindClique(state, s.cliqueId) : null;
            if (c != null)
                foreach (int id in c.memberIds)
                    if (id != s.id && id != state.player.studentId && id >= 0 && id < state.world.students.Count) peers.Add(state.world.students[id]);
            if (peers.Count == 0) return;
            int lib = (int)peers.Average(p => p.liberty), act = (int)peers.Average(p => p.activity), eq = (int)peers.Average(p => p.equality);
            NudgeToward(s, lib, act, eq, 1, 8);
        }

        /// <summary>ขยับจุดยืนเข้าหาเป้าแกนละไม่เกิน step (เฉพาะแกนที่ห่างเกิน minGap)</summary>
        public static void NudgeToward(Student s, int lib, int act, int eq, int step, int minGap = 6)
        {
            if (s == null) return;
            if (Math.Abs(lib - s.liberty) > minGap) s.liberty = Clamp(s.liberty + Math.Sign(lib - s.liberty) * step, -100, 100);
            if (Math.Abs(act - s.activity) > minGap) s.activity = Clamp(s.activity + Math.Sign(act - s.activity) * step, -100, 100);
            if (Math.Abs(eq - s.equality) > minGap) s.equality = Clamp(s.equality + Math.Sign(eq - s.equality) * step, -100, 100);
        }

        /// <summary>
        /// เหตุการณ์ในโรงเรียนตามปฏิทิน ทำให้จุดยืนของทั้งโรงเรียนเอน (Claude ตัดสินเอง 2026-12-02)
        /// ช่วงหาเสียงและเลือกตั้ง: คนในแก๊งเอนเข้าหาแกนนำแก๊งแรงขึ้น · ไหว้ครู: คนสายเคารพกฎเอนไปทางอนุรักษ์นิยม
        /// สอบกลางภาคและปลายภาค: คนขยันเอนไปสายวิชาการ
        /// </summary>
        public static void OnSchoolEvent(GameState state, string eventId)
        {
            if (state?.world?.students == null) return;
            int myId = state.player.studentId;
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == myId || SocialSystem.IsGraduatedOrInactive(s)) continue;
                switch (eventId)
                {
                    case "candidacy":
                    case "election":
                    case "speaker_vote":
                    case "president_vote":
                        var c = s.cliqueId > 0 ? CliqueSystem.FindClique(state, s.cliqueId) : null;
                        if (c != null && c.leaderId >= 0 && c.leaderId != s.id && c.leaderId != myId && c.leaderId < state.world.students.Count)
                        {
                            var l = state.world.students[c.leaderId];
                            NudgeToward(s, l.liberty, l.activity, l.equality, 2, 4);
                        }
                        break;
                    case "wai_khru":
                        if (Has(s, "rule_follower") || Has(s, "humble") || Has(s, "serious")) s.liberty = Clamp(s.liberty - 2, -100, 100);
                        break;
                    case "midterm":
                    case "final_exam":
                        if (s.diligence >= 65) s.activity = Clamp(s.activity - 1, -100, 100);
                        else if (s.diligence <= 30) s.activity = Clamp(s.activity + 1, -100, 100);
                        break;
                }
            }
        }

        // ---------------- จุดต่อจากระบบอื่น ----------------

        public static void OnBestFriendChanged(GameState state, Student s, int oldId, int newId)
        {
            if (state?.social == null || !state.social.wholeSchoolLifeV1 || s == null || newId < 0 || s.lifeInit == 0) return;
            SetFeeling(state, s, "new_best", newId);
            AddMood(s, 5);
            if (Hash(state.seed ^ 0x6B, state.clock.Turn, s.id) % 5u == 0u) AddGossip(state, "new_best", s.id, newId, -1);
        }

        public static void OnFight(GameState state, Student a, Student b)
        {
            if (a == null || b == null || state?.social == null || !state.social.wholeSchoolLifeV1) return;
            SetProblem(state, a, "fight", b.id);
            SetProblem(state, b, "fight", a.id);
            AddMood(a, -8); AddMood(b, -8);
            AddGossip(state, "fight", a.id, b.id, -1);
        }

        public static void OnReconcile(GameState state, Student a, Student b)
        {
            if (a == null || b == null) return;
            foreach (var (x, y) in new[] { (a, b), (b, a) })
                if (x.problem == "fight" && x.problemArg == y.id) { ClearProblem(x); SetFeeling(state, x, "reconciled", y.id); AddMood(x, 6); }
            AddGossip(state, "reconciled", a.id, b.id, -1);
        }

        public static void OnLeftGang(GameState state, Student s, int leaderId)
        {
            if (s == null) return;
            SetProblem(state, s, "left_out", leaderId);
            AddMood(s, -10);
            AddGossip(state, "left_gang", s.id, leaderId, -1);
        }

        public static void OnGangCoup(GameState state, int newLeader, int oldLeader) =>
            AddGossip(state, "coup", newLeader, oldLeader, -1);

        public static void OnGroupSwitched(GameState state, Student s, int newGroup) =>
            AddGossip(state, "switched_group", s?.id ?? -1, -1, newGroup);

        public static void OnGangActivity(GameState state, Student s, bool friction, int cliqueLeader)
        {
            if (s == null) return;
            if (friction) { AddMood(s, -4); s.stress = Clamp(s.stress + 4, 0, 100); }
            else
            {
                AddMood(s, 3);
                s.stress = Clamp(s.stress - 2, 0, 100);
                // สนุกกับกลุ่มเป็นความรู้สึกเบา ๆ ตั้งเฉพาะตอนไม่มีความรู้สึกอื่นค้าง และราว 1 ใน 5 ครั้ง ไม่ให้กลบเรื่องอื่นบนการ์ด
                if ((string.IsNullOrEmpty(s.feeling) || state.clock.Turn - s.feelingTurn > FeelingTurns)
                    && Hash(state.seed ^ 0x77, state.clock.Turn, s.id) % 5u == 0u)
                    SetFeeling(state, s, "fun_with_gang", cliqueLeader);
            }
        }

        /// <summary>คุยหัวข้อสังคมกับผู้เล่นแล้วถูกคอ และสนิทหรือนับถือพอ: จุดยืนเอนเข้าหาผู้เล่นนิดหน่อย</summary>
        public static void OnIdeologyTalk(GameState state, Student s, Relation rel, int reaction)
        {
            var me = state?.Me;
            if (s == null || rel == null || me == null || reaction < 10) return;
            if (rel.close < 50 && rel.respect < 55) return;
            NudgeToward(s, me.liberty, me.activity, me.equality, 2, 6);
        }

        // ---------------- ค่าและบันทึก ----------------

        public static void SetProblem(GameState state, Student s, string key, int arg)
        {
            if (s == null) return;
            s.problem = key ?? "";
            s.problemArg = arg;
            s.problemSince = state?.clock?.Turn ?? 0;
        }

        public static void ClearProblem(Student s)
        {
            if (s == null) return;
            s.problem = "";
            s.problemArg = -1;
            s.problemSince = -1;
        }

        public static void SetFeeling(GameState state, Student s, string key, int arg)
        {
            if (s == null) return;
            s.feeling = key ?? "";
            s.feelingArg = arg;
            s.feelingTurn = state?.clock?.Turn ?? 0;
        }

        public static void AddMood(Student s, int d) { if (s != null) s.mood = Clamp(s.mood + d, 5, 100); }

        public static void AddGossip(GameState state, string key, int a, int b, int arg)
        {
            var soc = state?.social;
            if (soc == null || state.clock == null || a < 0) return;
            if (soc.gossipPool == null) soc.gossipPool = new List<GossipItem>();
            soc.gossipPool.Add(new GossipItem { key = key, a = a, b = b, arg = arg, turn = state.clock.Turn });
            if (soc.gossipPool.Count > GossipPoolMax) soc.gossipPool.RemoveRange(0, soc.gossipPool.Count - GossipPoolMax);
        }

        // ---------------- บรรทัดบรรยายบนการ์ดคน ----------------

        // Keep everyday mood in step with interactions instead of waiting for next turn's gradual drift.
        internal static void ApplyInteraction(GameState state, Student s, int happiness, int stressDelta)
        {
            if (s.lifeInit == 0) InitLife(state, s);
            AddMood(s, happiness);
            s.stress = Clamp(s.stress + stressDelta, 0, 100);
            if (stressDelta < 0 && s.problem == "burned_out" && s.stress < 55)
                ClearProblem(s);
            if (happiness > 0 && stressDelta < 0 && s.problem == "lonely")
                ClearProblem(s);
        }

        internal static string PositiveInteractionThisTurn(Relation rel, int turn)
        {
            if (rel?.memories == null) return null;
            for (int i = rel.memories.Count - 1; i >= 0; i--)
            {
                var memory = rel.memories[i];
                if (memory == null || memory.turn != turn) continue;
                if (memory.kind == "talk") return memory.sentiment >= 6 ? "talk" : null;
                if (memory.kind == "activity") return memory.sentiment > 0 ? "activity" : null;
            }
            return null;
        }

        internal static bool HasRecentFeeling(Student s, int turn) =>
            !string.IsNullOrEmpty(s.feeling) && turn >= s.feelingTurn && turn - s.feelingTurn <= FeelingTurns;

        /// <summary>
        /// บรรทัดคนเล่าบรรยายบนการ์ดคน (ผู้ออกแบบเลือก 2026-12-02): เลือกเรื่องสำคัญที่สุดตอนนั้น
        /// ปัญหา (พร้อมใบ้ว่าผู้เล่นช่วยอะไรได้) → ความรู้สึกพร้อมเหตุผล → สิ่งที่กำลังทำ → เป้าหมาย
        /// </summary>
        public static string NarrativeOf(GameState state, Student s, string moodId = null)
        {
            if (s == null || state?.clock == null) return "";
            string nick = GameText.Nick(s);
            int turn = state.clock.Turn;

            string interaction = PositiveInteractionThisTurn(PeopleSystem.FindStudentRelation(state, s.id), turn);
            string relief = interaction == null ? "" : Loc.Format("game.npc.life.relief." + interaction, nick);
            if (!string.IsNullOrEmpty(s.problem))
            {
                string arg = ArgText(state, s.problem == "fight" || s.problem == "left_out" || s.problem == "heartbroken" || s.problem == "bullied" || s.problem == "depressed" ? "s" : "subj", s.problemArg);
                return Loc.Format("game.npc.life.problem." + s.problem, nick, arg) + " " + (interaction == null ? Loc.Get("game.npc.life.hint." + s.problem) : relief);
            }
            moodId ??= PeopleSystem.MoodOf(state, s).Id;
            if (interaction != null && moodId is "happy" or "excited" or "calm" or "fired_up" or "neutral")
                return relief;
            bool recent = HasRecentFeeling(s, turn);
            if (moodId == "stressed")
                return interaction != null ? Loc.Format("game.npc.life.mood.stressed", nick) + " " + relief
                    : Loc.Format(recent && s.feeling == "fun_with_gang"
                    ? "game.npc.life.mood.stressed_with_friends" : "game.npc.life.mood.stressed", nick);
            if (moodId is "down" or "depressed" or "hurt" or "anxious_fear")
                return Loc.Format("game.npc.life.mood.down", nick) + (interaction == null ? "" : " " + relief);
            if (recent && moodId is "happy" or "excited" or "calm" or "fired_up")
                return Loc.Format("game.npc.life.feeling." + s.feeling, nick, ArgText(state, "s", s.feelingArg));
            if (!string.IsNullOrEmpty(s.doing))
            {
                string kind = s.doing == "cramming" ? "subj" : s.doing == "club" ? "club" : "s";
                return Loc.Format("game.npc.life.doing." + s.doing, nick, ArgText(state, kind, s.doingArg));
            }
            return Loc.Format("game.npc.life.mood.ok", nick);
        }

        /// <summary>ปัญหาที่เขาเจออยู่ตอนนี้เป็นหนึ่งประโยค ไม่มีคำใบ้ว่าควรช่วยอย่างไร</summary>
        public static string ProblemLine(GameState state, Student s)
        {
            if (string.IsNullOrEmpty(s?.problem)) return "";
            bool person = s.problem == "fight" || s.problem == "left_out" || s.problem == "heartbroken" || s.problem == "bullied" || s.problem == "depressed";
            return Loc.Format("game.npc.life.problem." + s.problem, GameText.Nick(s), ArgText(state, person ? "s" : "subj", s.problemArg));
        }

        public static string GoalText(GameState state, Student s)
        {
            var g = s?.personalGoal;
            if (g == null || g.roomId != s.room || SocialSystem.IsGraduatedOrInactive(s)) return "";
            if (g.kind == NpcGoalKind.Study) return Loc.Format("game.npc.life.goal.study", GameText.Nick(s));
            if (g.kind == NpcGoalKind.Rest) return Loc.Format(NpcBrainSystem.GoalKey(g.kind), GameText.Nick(s));
            if (g.kind == NpcGoalKind.None || g.partnerId < 0 || g.partnerId >= state.world.students.Count
                || state.world.students[g.partnerId]?.room != s.room) return "";
            return Loc.Format(NpcBrainSystem.GoalKey(g.kind), GameText.Nick(s), ArgText(state, "s", g.partnerId));
        }

        static string ArgText(GameState state, string kind, int arg)
        {
            if (arg < 0) return "";
            if (kind == "club") return ClubSystem.ClubNameByIndex(arg);
            if (kind == "subj")
                return arg < GameCatalog.Subjects.Length ? StudyPlan.SubjectName(GameCatalog.Subjects[arg]) : "";
            if (arg == state.player.studentId) return Loc.Get("game.soc.fx.you");
            return arg < state.world.students.Count ? GameText.Nick(state.world.students[arg]) : "";
        }

        /// <summary>ข้อความเรื่องเมาท์ที่เพื่อนสนิทเล่า (มีห้องของคนในเรื่องกำกับ)</summary>
        public static string GossipText(GameState state, GossipItem g)
        {
            if (g == null || g.a < 0 || g.a >= state.world.students.Count) return "";
            var a = state.world.students[g.a];
            string who = Loc.Format("game.npc.who_room", GameText.Nick(a), RoomLabel(state, a));
            string other = g.b >= 0 && g.b < state.world.students.Count ? GameText.Nick(state.world.students[g.b]) : "";
            string extra = g.key == "failed_exam" ? ArgText(state, "subj", g.arg)
                : g.key == "switched_group" && g.arg >= 0 && g.arg < CreationCatalog.Groups.Length ? Loc.Get("cc.group." + CreationCatalog.Groups[g.arg])
                : "";
            return Loc.Format("game.npc.gossip." + g.key, who, other, extra);
        }

        public static string RoomLabel(GameState state, Student s)
        {
            if (s == null || s.room < 0 || s.room >= state.world.rooms.Count) return "";
            return GameText.RoomLabel(state.world.rooms[s.room]);
        }

        // ---------------- ตัวช่วย ----------------

        public static bool HasCloseTie(GameState state, Student s)
        {
            foreach (var e in CliqueSystem.EdgesOf(state, s.id))
                if (e.bond >= 25) return true;
            return false;
        }

        public static int WeakSubjectOf(GameState state, Student s)
        {
            int n = GameCatalog.Subjects.Length;
            if (s.aptitudes != null)
                for (int i = 0; i < Math.Min(n, s.aptitudes.Length); i++)
                    if (s.aptitudes[i] < 0) return i;
            return (int)(Hash(state.seed ^ 0x3C1, s.id, 11) % (uint)n);
        }

        static bool Has(Student s, string trait) => PersonalityGrowth.HasTrait(s, trait);

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)a * 2246822519u ^ (uint)b * 3266489917u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return h;
            }
        }
    }
}
