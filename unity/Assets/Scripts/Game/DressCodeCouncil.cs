using System;
using System.Collections.Generic;
using ClassAndClan.School;

namespace ClassAndClan.Game
{
    public enum DressCodeStage { None, GatheringSupport, Voting, Passed, Rejected, Cancelled }
    public enum DressCodeVote { None, For, Against, Abstain }
    public enum DressCodeDecision { Pending, Pass, Reject, Cancel }

    [Serializable]
    public struct DressCodeBallot
    {
        public int studentId, turn;
        public DressCodeVote vote;
    }

    // Keep only the current or most recently closed motion. Zero is never a valid motion ID.
    [Serializable]
    public class DressCodeMotion
    {
        public int id, proposerId, proposedTurn, votingTurn, closedTurn;
        public string previousCode, proposedCode;
        public DressCodeStage stage;
        public List<int> supporters = new List<int>();
        public List<DressCodeBallot> ballots = new List<DressCodeBallot>();

        public bool Open => stage == DressCodeStage.GatheringSupport || stage == DressCodeStage.Voting;
    }

    // The future politics system owns eligibility, deadlines, quorum and voting rules.
    // Decisions are queries only. The same student IDs are used for the player and NPCs.
    public interface IDressCodeCouncilRules
    {
        bool CanPropose(GameState state, int studentId, string code);
        bool CanSupport(GameState state, DressCodeMotion motion, int studentId);
        bool CanOpenVote(GameState state, DressCodeMotion motion);
        bool CanVote(GameState state, DressCodeMotion motion, int studentId);
        DressCodeDecision Decide(GameState state, DressCodeMotion motion);
    }

    public static class DressCodeCouncil
    {
        // Opt in only from the politics system. Rebind after loading a council-managed save.
        public static void Bind(GameState state, IDressCodeCouncilRules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            var fashion = state.fashion ??= new FashionState();
            if (fashion.motion != null)
            {
                fashion.motion.supporters ??= new List<int>();
                fashion.motion.ballots ??= new List<DressCodeBallot>();
            }
            fashion.councilRules = rules;
            fashion.councilManaged = true;
        }

        static bool Enrolled(GameState state, int id)
        {
            var students = state.world.students;
            if (id < 0 || id >= students.Count) return false;
            var s = students[id];
            return !SocialSystem.IsGraduatedOrInactive(s) && s.grade >= 1 && s.id == id;
        }

        static DressCodeMotion Current(GameState state, int id)
        {
            var motion = state.fashion?.motion;
            return state.fashion?.councilRules != null && id > 0 && motion?.id == id && motion.Open
                ? motion : null;
        }

        // Return the ID to be supplied by every subsequent action, or zero if unavailable.
        public static int Propose(GameState state, int studentId, string code)
        {
            var f = state.fashion;
            if (f?.councilRules == null || !state.placed || f.motion?.Open == true ||
                !Enrolled(state, studentId) || !SchoolSettingsCatalog.Find("dress").Valid(code) ||
                code == FashionSystem.Policy(state) || !f.councilRules.CanPropose(state, studentId, code))
                return 0;

            f.motion = new DressCodeMotion
            {
                id = (f.motion?.id ?? 0) + 1, proposerId = studentId, proposedTurn = state.clock.Turn,
                previousCode = FashionSystem.Policy(state), proposedCode = code,
                stage = DressCodeStage.GatheringSupport
            };
            return f.motion.id;
        }

        public static bool Support(GameState state, int id, int studentId)
        {
            var m = Current(state, id);
            if (m?.stage != DressCodeStage.GatheringSupport || !Enrolled(state, studentId) ||
                studentId == m.proposerId || m.supporters.Contains(studentId) ||
                !state.fashion.councilRules.CanSupport(state, m, studentId)) return false;
            m.supporters.Add(studentId);
            return true;
        }

        public static bool OpenVote(GameState state, int id)
        {
            var m = Current(state, id);
            if (m?.stage != DressCodeStage.GatheringSupport ||
                !state.fashion.councilRules.CanOpenVote(state, m)) return false;
            m.votingTurn = state.clock.Turn;
            m.stage = DressCodeStage.Voting;
            return true;
        }

        public static bool Vote(GameState state, int id, int studentId, DressCodeVote vote)
        {
            var m = Current(state, id);
            if (m?.stage != DressCodeStage.Voting || !Enrolled(state, studentId) ||
                (vote != DressCodeVote.For && vote != DressCodeVote.Against && vote != DressCodeVote.Abstain) ||
                m.ballots.Exists(b => b.studentId == studentId) ||
                !state.fashion.councilRules.CanVote(state, m, studentId)) return false;
            m.ballots.Add(new DressCodeBallot { studentId = studentId, vote = vote, turn = state.clock.Turn });
            return true;
        }

        // A council may cancel at either stage, but only a vote can change the dress code.
        public static bool Resolve(GameState state, int id)
        {
            var m = Current(state, id);
            if (m == null) return false;
            var decision = m.previousCode != FashionSystem.Policy(state) ||
                           !SchoolSettingsCatalog.Find("dress").Valid(m.proposedCode)
                ? DressCodeDecision.Cancel : state.fashion.councilRules.Decide(state, m);
            switch (decision)
            {
                case DressCodeDecision.Cancel: m.stage = DressCodeStage.Cancelled; break;
                case DressCodeDecision.Reject when m.stage == DressCodeStage.Voting:
                    m.stage = DressCodeStage.Rejected;
                    break;
                case DressCodeDecision.Pass when m.stage == DressCodeStage.Voting &&
                                                m.ballots.Exists(b => b.vote == DressCodeVote.For):
                    m.stage = DressCodeStage.Passed;
                    FashionSystem.ApplyPolicy(state, m.proposedCode);
                    break;
                default: return false;
            }
            m.closedTurn = state.clock.Turn;
            return true;
        }
    }
}
