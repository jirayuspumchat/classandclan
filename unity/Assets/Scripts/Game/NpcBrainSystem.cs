using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    // Kept small per student. Skills change slowly, expectations change after each encounter.
    [Serializable]
    public sealed class NpcBrain
    {
        public NpcGoalKind aspiration;
        public int reviewTurn, nextThink;
        public int lastProblemTurn = -1, lastMeeting = -1;
        public int expectedSupport;
        public int discipline, openness, initiative;
        public int studyConfidence, socialConfidence, playerExpectation;
        public int peerId = -1, peerExpectation, observedTurn;
        public int lastActionTurn = -1, actionPeer = -1;
        public NpcGoalKind lastAction;
    }

    static class NpcBrainSystem
    {
        internal static string GoalKey(NpcGoalKind kind) =>
            "game.npc.life.goal." + kind.ToString().ToLowerInvariant();

        static int Bound(int n, int limit) => Math.Max(-limit, Math.Min(limit, n));
        static bool Motive(Student s, string name) =>
            s.motives != null && Array.IndexOf(s.motives, Array.IndexOf(GameCatalog.Motives, name)) >= 0;

        internal static int ThinkInterval(GameState state, Student s, Relation rel)
        {
            if (s.partnerId == state.player.studentId || rel?.starred == true || rel?.close >= 65 || rel?.hate >= 60) return 1;
            if (s.room == state.world.playerRoom || (s.cliqueId > 0 && s.cliqueId == state.social.playerPrimaryCliqueId)
                || (!string.IsNullOrEmpty(s.club) && state.player.studentId >= 0 && state.player.studentId < state.world.students.Count && s.club == state.Me.club)) return 2;
            return rel?.known == true ? 3 : 6 + s.id % 4;
        }

        internal static bool NeedsRecovery(Student s) =>
            s.problem == "bullied" || s.problem == "burned_out" || s.stress >= 85 || s.mood <= 20;

        internal static bool Unsafe(Student s, int id, NpcPeerEdge edge) =>
            id == s.lastBulliedBy && (s.problem == "bullied" || s.depressed)
            || edge != null && (edge.hate >= 40 || edge.tension >= 68);

        internal static int InvitationBias(Student s) => (s.brain?.playerExpectation ?? 0) + (s.brain?.expectedSupport ?? 0)
            + (s.personalGoal?.kind == NpcGoalKind.Friendship ? 8 : 0);

        // A reply is evidence about willingness, not a change to actual friendship.
        internal static void ObserveReply(Student s, bool accepted)
        {
            if (s == null) return;
            var brain = s.brain ?? (s.brain = new NpcBrain());
            brain.expectedSupport = Bound(brain.expectedSupport + (accepted ? 3 : -2), 4);
        }

        internal static void ObservePlayer(Student s, Relation rel, int turn)
        {
            int impression = 0;
            var memories = rel?.memories;
            if (memories != null)
                for (int i = memories.Count - 1; i >= Math.Max(0, memories.Count - 5); i--)
                {
                    var m = memories[i];
                    if (m == null || turn < m.turn || turn - m.turn > 30) continue;
                    impression += m.sentiment * (31 - (turn - m.turn)) / 100;
                }
            s.brain.playerExpectation = Bound(impression, 20);
        }

        // Long-term aspiration biases short plans. Only direct ties and observed experiences
        // enter the ranking. No reads of another student's hidden goals or intentions.
        internal static void Plan(GameState state, Student s, List<Student> peers, int turn)
        {
            var b = s.brain;
            var traits = PeopleSystem.EffectiveTraitsOf(state, s);
            bool Has(string t) => Array.IndexOf(traits, t) >= 0;
            bool scholarly = Has("diligent") || Has("planner") || Motive(s, "future");
            bool ambitious = Has("leader") || Motive(s, "power") || Motive(s, "fame");
            bool outgoing = Has("sociable") || Has("talkative") || s.mbti?.StartsWith("E") == true;
            if (b.aspiration == NpcGoalKind.None || turn >= b.reviewTurn)
            {
                int academics = (scholarly ? 24 : 0) + b.discipline + s.diligence / 5;
                int influence = (ambitious ? 30 : 0) + b.initiative;
                int belonging = (outgoing || Motive(s, "heart") ? 25 : 12) + b.openness;
                b.aspiration = academics >= Math.Max(influence, belonging) ? NpcGoalKind.Study :
                    influence > belonging ? NpcGoalKind.Leadership : NpcGoalKind.Friendship;
                b.reviewTurn = turn + GameCatalog.TermWeeks * 3;
            }

            var g = s.personalGoal;
            int best = 0;
            void Offer(NpcGoalKind kind, int score, int target, int peer = -1)
            {
                if (kind == b.aspiration) score += 14;
                if (score <= best) return;
                best = score;
                g.kind = kind;
                g.target = target;
                g.partnerId = peer;
            }

            bool exam = TurnEngine.TermPressurePhase(state.clock.week) > 0;
            bool lonely = s.problem == "lonely" || s.problem == "left_out";
            bool exhausted = NeedsRecovery(s);
            int rest = Math.Max(s.stress - 25, 60 - s.mood);
            if (exhausted || rest >= 35)
                Offer(NpcGoalKind.Rest, exhausted ? 200 : rest, 50);
            if (s.study < 94)
                Offer(NpcGoalKind.Study, 48 - s.study / 2 + (exam ? 32 : 0) + (scholarly ? 15 : 0)
                    + (s.problem == "failed_exam" ? 24 : 0) + b.studyConfidence + b.discipline,
                    Math.Min(98, s.study + (b.studyConfidence < 0 ? 4 : scholarly ? 6 : 5)));
            if (exhausted) return;

            var clique = CliqueSystem.FindClique(state, s.cliqueId);
            Student friend = null, ally = null;
            int friendScore = int.MinValue, allyScore = int.MinValue, bond = 0;
            foreach (var p in peers)
            {
                if (p.id == s.id) continue;
                var e = CliqueSystem.FindEdge(state, s.id, p.id);
                if (Unsafe(s, p.id, e) || Unsafe(p, s.id, e)) continue;
                if (s.problem == "fight" && s.problemArg == p.id && e != null)
                {
                    Offer(NpcGoalKind.Reconcile, 68 + (Has("forgiving") ? 20 : Has("grudge") ? -32 : 0), 15, p.id);
                    continue;
                }
                if (e != null && (e.bond < -5 || e.tension >= 35)) continue;
                // Stable tie-breaker spreads first introductions across the room.
                int affinity = (int)(unchecked((uint)(state.seed ^ s.id * 7919 ^ p.id * 104729)) % 6u)
                    + (e?.bond ?? 0) + (p.group == s.group ? 6 : 0)
                    + (!string.IsNullOrEmpty(s.club) && p.club == s.club ? 10 : 0)
                    + (p.id == s.friend ? 20 : 0) + (p.id == b.peerId && turn - b.observedTurn < 24 ? b.peerExpectation : 0);
                if (clique != null && p.cliqueId == clique.id && affinity > allyScore)
                {
                    ally = p;
                    allyScore = affinity;
                }
                if ((e?.bond ?? 0) >= 60 || affinity <= friendScore) continue;
                friend = p;
                friendScore = affinity;
                bond = e?.bond ?? 0;
            }
            if (friend != null && friendScore >= 0)
                Offer(NpcGoalKind.Friendship, 25 + (lonely ? 45 : 0) + (outgoing ? 10 : 0)
                    - (Has("loner") ? 12 : 0) + b.openness + b.socialConfidence, Math.Min(65, bond + 16), friend.id);
            if (ally != null && allyScore >= 0 && (ambitious || clique.cohesion < 45))
                Offer(NpcGoalKind.Leadership, 22 + (100 - clique.cohesion) / 4 + b.initiative, 3, ally.id);
        }

        internal static void Learn(Student s, NpcGoal goal, bool success, int turn)
        {
            var b = s.brain;
            int delta = success ? 1 : -1;
            if (goal.kind == NpcGoalKind.Study)
            {
                b.discipline = Bound(b.discipline + delta, 8);
                b.studyConfidence = Bound(b.studyConfidence + 4 * delta, 12);
            }
            else if (goal.partnerId >= 0)
            {
                if (goal.kind == NpcGoalKind.Leadership) b.initiative = Bound(b.initiative + delta, 8);
                b.openness = Bound(b.openness + delta, 8);
                b.socialConfidence = Bound(b.socialConfidence + delta * 3, 12);
                b.peerId = goal.partnerId;
                b.peerExpectation = success ? 10 : -25;
                b.observedTurn = turn;
            }
        }
    }
}
