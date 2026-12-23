using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// คำชวนจาก NPC ที่เด้งเป็นการ์ดตอนเริ่มเทิร์น (ผู้ออกแบบสั่ง 2026-12-02)
    /// 5 แบบ: ชวนคุย (chat) · ชวนทำกิจกรรม (activity) · ขอให้ติว (tutor) · ขอคำปรึกษาเรื่องที่กำลังเจอ (help) · เพื่อนสนิทเล่าเรื่องเมาท์ (gossip)
    /// ไม่จำกัดจำนวนการ์ดต่อเทิร์น (ผู้ออกแบบสั่ง 2026-12-23) แต่คนเดียวกันหรือเรื่องเดียวกันมาได้ใบเดียว · ตอบรับใช้พลังงานเท่าทำเอง แต่ผลดีกว่าและสนิทขึ้นมากกว่า · ปฏิเสธความสนิทลดเล็กน้อยทุกครั้ง
    /// คนที่ยังไม่รู้จักผู้เล่นก็ชวนได้ เมื่อมีเหตุผลเชื่อมโยง (เพื่อนของเพื่อนสนิท อยากให้ติววิชาที่ผู้เล่นเก่ง ได้ยินชื่อเสียง) หรือสุ่มเล็กน้อย
    /// </summary>
    public static class NpcInviteSystem
    {
        const int OfferLifetimeTurns = 3; // One school week, including the due turn.
        public const int InviteCooldownTurns = 6;       // คนเดิมชวนซ้ำได้ทุก 2 สัปดาห์
        public const int AcceptCloseBonus = 3;          // เพื่อนเป็นฝ่ายชวนเอง สนิทขึ้นมากกว่าชวนเอง
        public const int DeclineClosePenalty = 1;       // ปฏิเสธแล้วความสนิทลด 1 ทุกครั้ง
        public const int ActivityRollBonus = 20;        // กิจกรรมที่เพื่อนชวน ผลออกมาดีง่ายกว่า
        public const int TutorGapNeeded = 12;           // ผู้เล่นต้องเก่งวิชานั้นกว่าเพื่อนอย่างน้อยเท่านี้ เพื่อนถึงจะขอให้ติว
        // ผู้ออกแบบสั่งปรับ 2026-12-02 หลังจำลองพบว่าคำชวนทำให้ผู้เล่นสายเก็บตัวสุขเกือบเท่าสายเข้าสังคม:
        // ความสุขของผู้เล่นจากการตอบรับคำชวนได้ครึ่งเดียว (ปัดลง แต่ได้ 1 ขึ้นไปถ้าเดิมได้) ส่วนโบนัสความสนิทคงไว้ · คำชวนเด้งน้อยลง
        public const int InviteHappinessPct = 50;
        public const int InviteChancePct = 35;          // โอกาสของคำชวนสุ่มใบแรก (เดิม 55)
        public const int InviteChainPct = 50;           // คำชวนสุ่มใบถัดไปเหลือกี่ % ของโอกาสใบก่อนหน้า สุ่มต่อจนกว่าจะพลาด

        public static bool HasPending(GameState state) => state?.social?.pendingInvites != null && state.social.pendingInvites.Count > 0;
        public static NpcInvite Current(GameState state) => HasPending(state) ? state.social.pendingInvites[0] : null;

        // ---------------- สร้างคำชวน ----------------

        public static void Generate(GameState state, Random rng)
        {
            var soc = SocialSystem.Ensure(state);
            soc.pendingInvites.Clear(); // คำชวนของเทิร์นก่อนที่ค้าง (ปิดเกมกลางคัน) ถือว่าผ่านไปแล้ว
            if (!state.placed || state.study?.graduated == true || state.player.studentId < 0) return;
            int turn = state.clock.Turn;
            var used = SocialSystem.PeopleWithCards(state); // คนที่มีการ์ดเหตุการณ์หรือฉากหัวใจแล้วในเทิร์นนี้
            var topics = new HashSet<string>();
            void Deliver(NpcInvite inv)
            {
                soc.pendingInvites.Add(inv);
                soc.lastInviteTurn = turn;
                state.world.students[inv.studentId].lastInviteTurn = turn;
            }

            // คำชวนฝั่งหัวใจ (คนที่แอบชอบแวะมาหาด้วยข้ออ้างเล็ก ๆ · แฟนชวนเดต ปลอบใจ อวยพรวันเกิด)
            while (true)
            {
                var heart = RomanceSystem.PickInvite(state, rng, used, turn);
                if (heart == null || rng.Next(100) >= RomanceSystem.InviteChance(heart)) break;
                used.Add(heart.studentId);
                if (topics.Add(InviteTopic(state, heart))) Deliver(heart);
            }
            // คำท้าแก้มือ / ชวนไปกิจกรรมประจำคู่ ที่ถึงเวลาในเทิร์นนี้ (ActivityMemorySystem) มาก่อนคำชวนสุ่ม
            DeliverActivityOffers(state, used, turn);
            foreach (var offer in soc.pendingInvites) topics.Add(InviteTopic(state, offer));
            for (int chance = InviteChancePct; rng.Next(100) < chance; chance = chance * InviteChainPct / 100)
            {
                var inv = PickInvite(state, rng, used, turn);
                if (inv == null) break;
                used.Add(inv.studentId);
                if (topics.Add(InviteTopic(state, inv))) Deliver(inv);
            }
        }

        /// <summary>เรื่องของคำชวน เรื่องเดียวกันมีใบเดียวต่อเทิร์น ยกเว้นมีเหตุของตัวเอง เช่น หลายคนมาอวยพรวันเกิด หรือเพื่อนสองคนเจอปัญหาคนละเรื่อง</summary>
        internal static string InviteTopic(GameState state, NpcInvite inv)
        {
            switch (inv.kind)
            {
                case "birthday": return "birthday@" + inv.studentId;
                case "help": return "help@" + StudentOf(state, inv)?.problem;
                case "chat": return "chat@" + inv.reason;
                case "activity": return "activity@" + inv.activityId;
                case "tutor": case "gossip": return inv.kind + "@" + inv.arg;
                default: return inv.kind;
            }
        }

        internal static void DeliverActivityOffers(GameState state, HashSet<int> used, int turn)
        {
            var soc = state.social;
            var offers = soc.activityInviteOffers;
            if (offers == null) return;
            for (int i = 0; i < offers.Count;)
            {
                var offer = offers[i];
                var s = StudentOf(state, offer);
                var rel = s == null ? null : PeopleSystem.FindStudentRelation(state, s.id);
                if (SocialSystem.IsGraduatedOrInactive(s) || rel?.known != true || HostilitySystem.IsHostileRefusing(rel)
                    || turn - offer.turn >= OfferLifetimeTurns
                    || SocialCatalog.FindActivity(offer.activityId) == null
                    || ActivityMemorySystem.IsAvoided(state, rel, offer.activityId))
                {
                    offers.RemoveAt(i);
                    continue;
                }
                if (rel.situationId == "hurt_by_player" || !used.Add(s.id)) { i++; continue; }
                offers.RemoveAt(i);
                offer.turn = turn;
                soc.pendingInvites.Add(offer);
                s.lastInviteTurn = soc.lastInviteTurn = turn;
            }
        }

        static NpcInvite PickInvite(GameState state, Random rng, HashSet<int> used, int turn)
        {
            int pop = TurnEngine.Popularity(state);
            int strangerChance = Clamp(18 + (pop - 40) / 3, 10, 40); // ยิ่งเป็นที่รู้จัก คนไม่รู้จักยิ่งเข้ามาหา
            bool stranger = rng.Next(100) < strangerChance;
            return (stranger ? PickStranger(state, rng, used, turn, pop) : PickKnown(state, rng, used, turn))
                ?? (stranger ? PickKnown(state, rng, used, turn) : PickStranger(state, rng, used, turn, pop));
        }

        static bool Available(GameState state, Student s, HashSet<int> used, int turn) =>
            s != null && s.id != state.player.studentId && !SocialSystem.IsGraduatedOrInactive(s)
            && !used.Contains(s.id) && turn - s.lastInviteTurn >= InviteCooldownTurns;

        static NpcInvite PickKnown(GameState state, Random rng, HashSet<int> used, int turn)
        {
            var pool = new List<(Student s, Relation rel, int w)>();
            foreach (var rel in state.relations)
            {
                if (rel == null || !rel.known || rel.student < 0 || rel.student >= state.world.students.Count) continue;
                if (rel.close < 25 || rel.situationId == "hurt_by_player" || HostilitySystem.IsHostileRefusing(rel)) continue;
                var s = state.world.students[rel.student];
                if (!Available(state, s, used, turn)) continue;
                pool.Add((s, rel, rel.close + (rel.close >= 58 ? 40 : 0) + NpcBrainSystem.InvitationBias(s))); // เพื่อนสนิทชวนบ่อยกว่า
            }
            if (pool.Count == 0) return null;
            var pick = WeightedPick(pool, p => p.w, rng);
            return BuildKnownInvite(state, pick.s, pick.rel, rng, turn);
        }

        static NpcInvite BuildKnownInvite(GameState state, Student s, Relation rel, Random rng, int turn)
        {
            var kinds = new List<(string kind, int w)> { ("chat", 30) };
            // คนที่เพิ่งเลิกกับผู้เล่นเองไม่มาขอคำปรึกษาเรื่องอกหักกับผู้เล่น
            if (!string.IsNullOrEmpty(s.problem) && rel.close >= 40
                && !((s.problem == "heartbroken" || s.problem == "bullied" || s.problem == "depressed")
                     && s.problemArg == state.player.studentId))
                kinds.Add(("help", 50));
            int tutorSubj = TutorSubjectFor(state, s);
            if (tutorSubj >= 0) kinds.Add(("tutor", s.personalGoal?.kind == NpcGoalKind.Study ? 55 : 30));
            int gossip = rel.close >= 58 ? PickGossip(state, s.id) : -1;
            if (gossip >= 0) kinds.Add(("gossip", 35));
            var act = rel.close >= 40 ? PickActivity(state, rel, rng) : null;
            if (act != null) kinds.Add(("activity", 25));
            // เพื่อนต่างห้องชวนไปเที่ยวห้องตัวเอง (SchoolRoomsSystem) ห้องที่ไม่ชอบผู้เล่นไม่ชวน
            if (SchoolRoomsSystem.CanInviteToRoom(state, s, rel)) kinds.Add(("room_visit", 18));

            string kind = WeightedPick(kinds, k => k.w, rng).kind;
            var inv = new NpcInvite { kind = kind, studentId = s.id, reason = "known", turn = turn };
            if (kind == "tutor") inv.arg = tutorSubj;
            else if (kind == "gossip") inv.arg = gossip;
            else if (kind == "activity") inv.activityId = act.Id;
            return inv;
        }

        static NpcInvite PickStranger(GameState state, Random rng, HashSet<int> used, int turn, int pop)
        {
            bool IsStranger(Student x) => !(PeopleSystem.FindStudentRelation(state, x.id)?.known ?? false);
            int r = rng.Next(100);

            // 1. เพื่อนของเพื่อนสนิท
            if (r < 40)
            {
                var close = state.relations.Where(rl => rl != null && rl.known && rl.student >= 0 && rl.close >= 50).OrderBy(_ => rng.Next()).ToList();
                foreach (var cr in close)
                {
                    foreach (var e in CliqueSystem.EdgesOf(state, cr.student).Where(e => e.bond >= 35).OrderBy(_ => rng.Next()))
                    {
                        int oid = CliqueSystem.OtherId(e, cr.student);
                        if (oid < 0 || oid >= state.world.students.Count) continue;
                        var x = state.world.students[oid];
                        if (Available(state, x, used, turn) && IsStranger(x))
                            return MakeStranger(state, x, "chat", "friend_of", cr.student, -1, turn);
                    }
                }
            }

            // 2. อยากให้ติววิชาที่ผู้เล่นเก่ง (ชั้นเดียวกัน)
            int myGrade = state.Me?.grade ?? 1;
            if (r < 75)
            {
                var sameGrade = state.world.students.Where(x => x.grade == myGrade && Available(state, x, used, turn) && IsStranger(x))
                    .OrderBy(_ => rng.Next()).Take(30);
                foreach (var x in sameGrade)
                {
                    int subj = TutorSubjectFor(state, x);
                    if (subj >= 0) return MakeStranger(state, x, "tutor", "needs_tutor", -1, subj, turn);
                }
            }

            // 3. ได้ยินชื่อเสียงผู้เล่น หรือสุ่มเจอ
            var any = state.world.students.Where(x => Math.Abs(x.grade - myGrade) <= 1 && Available(state, x, used, turn) && IsStranger(x))
                .OrderBy(_ => rng.Next()).FirstOrDefault();
            if (any == null) return null;
            return MakeStranger(state, any, "chat", pop >= 60 ? "fame" : "random", -1, -1, turn);
        }

        static NpcInvite MakeStranger(GameState state, Student x, string kind, string reason, int reasonArg, int arg, int turn)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, x); // ยังไม่ known จนกว่าผู้เล่นจะตอบรับ
            SocialSystem.EnsureNpcMind(state, x, rel);
            return new NpcInvite { kind = kind, studentId = x.id, reason = reason, reasonArg = reasonArg, arg = arg, turn = turn };
        }

        /// <summary>วิชาที่ผู้เล่นเก่งกว่าคนนี้มากพอให้ติว (เลือกวิชาที่ห่างที่สุด) หรือ -1</summary>
        public static int TutorSubjectFor(GameState state, Student s)
        {
            var st = state.study;
            if (st?.understanding == null) return -1;
            if (TurnEngine.SeniorBreak(state)) return -1;
            if (TurnEngine.SeniorEase(state) && (state.clock.week + s.id) % 3 != 0) return -1;   // ม.6 หลังยื่นพอร์ต เพื่อนมาขอติวน้อยลง
            int best = -1, bestGap = TutorGapNeeded - 1;
            for (int i = 0; i < Math.Min(GameCatalog.Subjects.Length, st.understanding.Length); i++)
            {
                int gap = st.understanding[i] - StudyPlan.NpcSubjectScore(state, s, i);
                if ((s.problem == "worried_exam" || s.problem == "failed_exam") && s.problemArg == i) gap += 10;
                if (gap > bestGap) { bestGap = gap; best = i; }
            }
            return best;
        }

        /// <summary>เรื่องเมาท์ที่ยังไม่เคยเล่า ไม่เกี่ยวกับผู้เล่นและคนเล่าเอง (เลือกเรื่องใหม่สุด) หรือ -1</summary>
        static int PickGossip(GameState state, int tellerId)
        {
            var pool = state.social.gossipPool;
            int me = state.player.studentId;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                var g = pool[i];
                if (g.told || g.a == me || g.b == me || g.a == tellerId || g.b == tellerId) continue;
                if (state.clock.Turn - g.turn > 15) break;
                return i;
            }
            return -1;
        }

        static SocialCatalog.ActivityDef PickActivity(GameState state, Relation rel, Random rng)
        {
            var list = SocialCatalog.InSchoolActivities.Where(a => a.MinClose <= rel.close && a.MoneyCost <= state.player.money
                && !ActivityMemorySystem.IsAvoided(state, rel, a.Id)).ToList();
            return list.Count == 0 ? null : list[rng.Next(list.Count)];
        }

        // ---------------- ค่าใช้จ่ายและเหตุผลที่ตอบรับไม่ได้ ----------------

        public static Student StudentOf(GameState state, NpcInvite inv) =>
            inv != null && inv.studentId >= 0 && inv.studentId < state.world.students.Count ? state.world.students[inv.studentId] : null;

        public static int EnergyCost(GameState state, NpcInvite inv)
        {
            var s = StudentOf(state, inv);
            if (s == null) return 0;
            if (RomanceCatalog.IsRomanceInvite(inv.kind)) return RomanceSystem.InviteEnergyCost(state, inv, s);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            var ep = SocialSystem.EvaluateTalkEnergy(state, s, rel);
            switch (inv.kind)
            {
                case "tutor": return GameCatalog.TutorMainEnergyCost;
                case "activity":
                    var act = SocialCatalog.FindActivity(inv.activityId);
                    return act != null ? SocialSystem.ActivityEnergyCost(ep, act) : ep.TalkEnergy;
                default: return ep.TalkEnergy;
            }
        }

        public static int MoneyCost(NpcInvite inv) =>
            inv?.kind == "activity" ? (SocialCatalog.FindActivity(inv.activityId)?.MoneyCost ?? 0)
            : RomanceSystem.InviteMoneyCost(inv);

        public static string BlockReason(GameState state, NpcInvite inv)
        {
            var who = StudentOf(state, inv);
            if (who != null && RomanceCatalog.IsRomanceInvite(inv.kind))
            {
                string rb = RomanceSystem.InviteBlockReason(state, inv, who);
                if (rb != null) return rb;
            }
            int e = EnergyCost(state, inv);
            if (state.player.energy < e) return Loc.Format("game.people.act.no_energy", e);
            int m = MoneyCost(inv);
            if (m > 0 && state.player.money < m) return Loc.Format("game.soc.act.no_money", GameText.Number(m));
            return null;
        }

        // ---------------- ตอบรับและปฏิเสธ ----------------

        public sealed class InviteResult
        {
            public bool Ok;
            public string Headline = "";
            public string Detail = "";
            public bool IsTalk;
            public SocialSystem.TalkOutcome Talk;
            public readonly List<(int who, string dim, int delta)> Effects = new List<(int, string, int)>();
        }

        /// <summary>
        /// ตอบรับคำชวน · mg = ผลมินิเกม (คำชวนกิจกรรมในโรงเรียนที่ผู้เล่นเลือก "เล่นด้วยกัน") ส่งต่อให้ ResolveActivity
        /// เรียกหลังมินิเกมจบเท่านั้น พลังงานและเงินจึงหักครั้งเดียวตรงนี้ ระหว่างเล่นคำชวนยังค้างอยู่ในคิว
        /// </summary>
        public static InviteResult Accept(GameState state, NpcInvite inv, Minigames.MinigameResult mg = null)
        {
            if (inv != null && RomanceCatalog.IsRomanceInvite(inv.kind)) return RomanceSystem.AcceptInvite(state, inv);
            var res = new InviteResult();
            var s = StudentOf(state, inv);
            if (s == null) { Pop(state); return res; }
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            SocialSystem.EnsureNpcMind(state, s, rel);
            var p = state.player;
            int turn = state.clock.Turn;
            bool wasKnown = rel.known;
            string nick = GameText.Nick(s);

            int close0 = rel.close, trust0 = rel.trust, resp0 = rel.respect, npcHap0 = rel.npcHappiness;
            int hap0 = p.happiness, money0 = p.money, energy0 = p.energy;

            if (inv.kind == "chat")
            {
                var topic = SocialSystem.FavoriteTopicsOf(state, s, 3);
                string topicId = topic.Count > 0 ? topic[(int)((uint)(turn * 7 + s.id) % (uint)topic.Count)].Id : SocialCatalog.RegularTopics[0].Id;
                var t = SocialSystem.ExecuteTalk(state, s, topicId, "", 40, 45, -1, 0);
                if (!t.Acted) { res.Headline = t.Reply; return res; }
                int hapKept = TrimInviteHappiness(p, t.PlayerHapDelta);
                SocialSystem.AddClose(rel, AcceptCloseBonus);
                rel.npcHappiness = Clamp(rel.npcHappiness + 4, 0, 100);
                NpcLifeSystem.AddMood(s, 3);
                SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
                res.IsTalk = true;
                res.Ok = true;
                res.Talk = new SocialSystem.TalkOutcome(t.Ok, true, t.Reply, t.MemoryEcho, t.StatusChangeNote, t.UnlockedLabel,
                    t.EnergySpent, t.FatigueDelta, t.DeltaClose + AcceptCloseBonus, t.DeltaTrust, t.DeltaRespect, t.DeltaNpcPain, rel.npcHappiness - npcHap0,
                    hapKept, t.RepDelta, t.TopicAffinity, t.HasTopic, t.DeltaNpcStress);
                NpcBrainSystem.ObserveReply(s, true);
                Pop(state);
                return res;
            }

            string block = BlockReason(state, inv);
            if (block != null) { res.Headline = block; return res; }
            int energy = EnergyCost(state, inv);
            p.energy -= energy;
            rel.known = true;
            rel.lastTalkTurn = turn;
            MarkSocial(state, s, turn);

            switch (inv.kind)
            {
                case "activity":
                {
                    var act = SocialCatalog.FindActivity(inv.activityId);
                    if (act == null) break;
                    if (act.MoneyCost > 0) p.money -= act.MoneyCost;
                    rel.lastActivityAskTurn = turn;
                    var rng = new Random(unchecked(state.seed * 31 + turn * 977 + s.id));
                    bool played = mg != null && mg.Outcome != Minigames.MinigameOutcome.Skipped && !act.IsOutOfSchool;
                    SocialSystem.ResolveActivity(state, s, act, rng, ActivityRollBonus + (played ? mg.RollBonus : 0), false, played ? mg : null);
                    SocialSystem.AddClose(rel, AcceptCloseBonus);
                    res.Headline = Loc.Format("game.soc.invite.res.activity", nick, Loc.Get("game.soc.act." + act.Id));
                    if (played) res.Detail = mg.HighlightText ?? "";
                    break;
                }
                case "tutor":
                {
                    int subj = Clamp(inv.arg, 0, GameCatalog.Subjects.Length - 1);
                    string subjName = StudyPlan.SubjectName(GameCatalog.Subjects[subj]);
                    s.study = Clamp(s.study + 3, 15, 98);
                    if ((s.problem == "worried_exam" || s.problem == "failed_exam") && s.problemArg == subj) NpcLifeSystem.ClearProblem(s);
                    NpcLifeSystem.SetFeeling(state, s, "got_help", p.studentId);
                    NpcLifeSystem.AddMood(s, 6);
                    StudyPlan.AddSubjectScore(state, subj, 1); // ติวคนอื่นแล้วตัวเองเข้าใจขึ้นด้วย
                    rel.respect = Clamp(rel.respect + 5, 0, 100);
                    rel.trust = Clamp(rel.trust + 2, 0, 100);
                    SocialSystem.AddClose(rel, AcceptCloseBonus);
                    TurnEngine.AddHappiness(p, 2);
                    RomanceSystem.OnPlayerHelped(state, s, false);
                    if (s.wealth >= 4) p.money += 30; // เพื่อนฐานะดีเลี้ยงขนมตอบแทน
                    res.Headline = Loc.Format("game.soc.invite.res.tutor", nick, subjName);
                    TurnEngine.AddFeed(state, "Book", "game.soc.invite.feed.tutor", "s:" + s.id, "k:game.subject." + GameCatalog.Subjects[subj]);
                    break;
                }
                case "help":
                {
                    string problem = s.problem;
                    int other = s.problemArg;
                    if (problem != "depressed" || !s.depressed) NpcLifeSystem.ClearProblem(s);
                    NpcLifeSystem.SetFeeling(state, s, "got_help", p.studentId);
                    NpcLifeSystem.AddMood(s, 10);
                    s.stress = Clamp(s.stress - 15, 0, 100);
                    rel.npcStress = Clamp(rel.npcStress - 15, 0, 100);
                    rel.npcHappiness = Clamp(rel.npcHappiness + 8, 0, 100);
                    rel.trust = Clamp(rel.trust + 5, 0, 100);
                    SocialSystem.AddClose(rel, 1 + AcceptCloseBonus);
                    TurnEngine.AddHappiness(p, 2);
                    if (problem == "fight" && other >= 0 && other < state.world.students.Count)
                    {
                        // ช่วยคิดจนกล้าไปง้อ ความสัมพันธ์กับคนที่ทะเลาะดีขึ้น
                        var e = CliqueSystem.GetOrCreateEdge(state, s.id, other);
                        e.bond = Clamp(e.bond + 14, -100, 100);
                        e.tension = Clamp(e.tension - 15, 0, 100);
                        CliqueSystem.UpdateEdgeLabel(e, s.cliqueId > 0 && s.cliqueId == state.world.students[other].cliqueId);
                        if (e.bond >= 15) NpcLifeSystem.OnReconcile(state, s, state.world.students[other]);
                    }
                    if (problem == "burned_out" || problem == "failed_exam" || problem == "fight" || problem == "heartbroken") rel.helpedInCrisis = true;
                    // รับลูกวันที่เขาใจพัง ความรู้สึกพิเศษขยับแรงกว่าวันปกติหลายเท่า
                    RomanceSystem.OnPlayerHelped(state, s, problem == "burned_out" || problem == "failed_exam" || problem == "fight" || problem == "heartbroken");
                    res.Headline = Loc.Format("game.soc.invite.res.help", nick);
                    TurnEngine.AddFeed(state, "Smile", "game.soc.invite.feed.help", "s:" + s.id);
                    break;
                }
                case "room_visit":
                {
                    SocialSystem.AddClose(rel, AcceptCloseBonus);
                    rel.npcHappiness = Clamp(rel.npcHappiness + 3, 0, 100);
                    NpcLifeSystem.AddMood(s, 3);
                    TurnEngine.AddHappiness(p, 2);
                    res.Detail = SchoolRoomsSystem.GuestVisit(state, s);
                    res.Headline = Loc.Format("game.soc.invite.res.room_visit", nick, NpcLifeSystem.RoomLabel(state, s));
                    break;
                }
                case "gossip":
                {
                    var pool = state.social.gossipPool;
                    if (inv.arg >= 0 && inv.arg < pool.Count)
                    {
                        pool[inv.arg].told = true;
                        res.Detail = NpcLifeSystem.GossipText(state, pool[inv.arg]);
                    }
                    SocialSystem.AddClose(rel, 2);
                    rel.npcHappiness = Clamp(rel.npcHappiness + 3, 0, 100);
                    TurnEngine.AddHappiness(p, 1);
                    res.Headline = Loc.Format("game.soc.invite.res.gossip", nick);
                    break;
                }
            }

            TrimInviteHappiness(p, p.happiness - hap0);
            if (!wasKnown) TurnEngine.AddFeed(state, "Users", "game.feed.met_student", "s:" + s.id, "r:" + Math.Max(0, s.room));
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);

            void Fx(int who, string dim, int d) { if (d != 0) res.Effects.Add((who, dim, d)); }
            Fx(s.id, "close", rel.close - close0);
            Fx(s.id, "trust", rel.trust - trust0);
            Fx(s.id, "respect", rel.respect - resp0);
            Fx(s.id, "happiness", rel.npcHappiness - npcHap0);
            Fx(-1, "happiness", p.happiness - hap0);
            Fx(-1, "money", p.money - money0);
            Fx(-1, "energy", p.energy - energy0);
            res.Ok = true;
            NpcBrainSystem.ObserveReply(s, true);
            Pop(state);
            return res;
        }

        public static void Decline(GameState state, NpcInvite inv)
        {
            var s = StudentOf(state, inv);
            if (s != null && inv != null && RomanceCatalog.IsRomanceInvite(inv.kind)) RomanceSystem.OnInviteDeclined(state, inv);
            if (s != null)
            {
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel != null && rel.known)
                {
                    SocialSystem.AddClose(rel, -DeclineClosePenalty);
                    rel.npcHappiness = Clamp(rel.npcHappiness - 2, 0, 100);
                    SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
                }
                if (!RomanceCatalog.IsRomanceInvite(inv.kind)) NpcBrainSystem.ObserveReply(s, false);
                NpcLifeSystem.AddMood(s, -2);
            }
            Pop(state);
        }

        /// <summary>คืนความสุขส่วนเกินที่ได้จากคำชวน ให้เหลือ InviteHappinessPct ของที่ได้ (ได้อย่างน้อย 1 ถ้าเดิมได้) คืนค่าที่เหลือจริง</summary>
        static int TrimInviteHappiness(PlayerState p, int gained)
        {
            if (gained <= 0) return gained;
            int keep = Math.Max(1, gained * InviteHappinessPct / 100);
            p.happiness = Clamp(p.happiness - (gained - keep), 0, 100);
            return keep;
        }

        static void Pop(GameState state)
        {
            if (HasPending(state)) state.social.pendingInvites.RemoveAt(0);
        }

        /// <summary>เอาคำชวนใบปัจจุบันออก (ใช้กับคำชวนฝั่งหัวใจที่ RomanceSystem ตอบรับเอง)</summary>
        public static void PopCurrent(GameState state) => Pop(state);

        static void MarkSocial(GameState state, Student s, int turn)
        {
            var p = state.player;
            if (p.socialActTurn != turn + 1) { p.socialActTurn = turn + 1; p.socialGroupMask = 0; }
            if (s.group >= 0 && s.group < 31) p.socialGroupMask |= 1 << s.group;
        }

        static T WeightedPick<T>(List<T> items, Func<T, int> weight, Random rng)
        {
            int total = items.Sum(x => Math.Max(1, weight(x)));
            int r = rng.Next(total);
            foreach (var x in items)
            {
                r -= Math.Max(1, weight(x));
                if (r < 0) return x;
            }
            return items[items.Count - 1];
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
