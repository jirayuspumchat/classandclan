using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    public enum NpcGoalKind
    {
        None,
        Study,
        Friendship,
        Rest,
        Reconcile,
        Leadership,
    }

    [Serializable]
    public class NpcGoal
    {
        public NpcGoalKind kind;
        public int roomId = -1;
        public int partnerId = -1;
        public int target;
        public int deadline;
        public int steps;
        public int nextActionTurn;
    }

    static class NpcGoalSystem
    {
        const string FeedPrefix = "game.soc.goal.";
        const int GoalDuration = 8;
        const int ActionInterval = 2;

        public static void OnTurnAdvance(GameState state) =>
            OnTurnAdvance(state, SocialSystem.ActiveNpcRooms(state));

        internal static void OnTurnAdvance(GameState state, Dictionary<int, List<Student>> byRoom)
        {
            if (!state.placed || state.study?.graduated == true || state.world.playerRoom < 0) return;
            int turn = state.clock.Turn;
            foreach (var kv in byRoom)
                RunRoom(state, kv.Key, kv.Value, turn);
        }

        static void RunRoom(GameState state, int room, List<Student> classmates, int turn)
        {
            foreach (var student in classmates)
            {
                if (student.personalGoal == null || student.personalGoal.roomId != room || student.personalGoal.nextActionTurn < 0)
                {
                    student.personalGoal = new NpcGoal
                    {
                        roomId = room,
                        nextActionTurn = turn + student.id % 3,
                    };
                }

                var goal = student.personalGoal;
                var brain = student.brain ?? (student.brain = new NpcBrain());
                bool crisis = NpcBrainSystem.NeedsRecovery(student);
                bool newProblem = student.problemSince >= 0 && student.problemSince > brain.lastProblemTurn
                    && !string.IsNullOrEmpty(student.problem);
                bool urgent = newProblem || (crisis && goal.kind != NpcGoalKind.Rest);
                if (crisis && goal.kind != NpcGoalKind.None && goal.kind != NpcGoalKind.Rest && goal.steps == 0)
                    student.personalGoal = goal = new NpcGoal { roomId = room, nextActionTurn = turn };
                if (newProblem)
                {
                    brain.lastProblemTurn = student.problemSince;
                    if ((student.problem == "fight" && goal.kind != NpcGoalKind.Reconcile && goal.partnerId == student.problemArg)
                        || (student.problem == "failed_exam" && goal.kind == NpcGoalKind.Friendship))
                    {
                        // Superseded plans are not failures and should not penalize confidence.
                        student.personalGoal = goal = new NpcGoal { roomId = room, nextActionTurn = turn };
                    }
                }
                if (!urgent && turn < brain.nextThink && (goal.kind == NpcGoalKind.None || turn < goal.nextActionTurn)) continue;
                var relation = PeopleSystem.FindStudentRelation(state, student.id);
                if (turn >= brain.nextThink || urgent)
                {
                    int interval = NpcBrainSystem.ThinkInterval(state, student, relation);
                    NpcBrainSystem.ObservePlayer(student, relation, turn);
                    brain.nextThink = turn + interval;
                    if (goal.kind == NpcGoalKind.None && goal.nextActionTurn > turn)
                        brain.nextThink = Math.Min(brain.nextThink, goal.nextActionTurn);
                    if (goal.kind == NpcGoalKind.None && (urgent || turn >= goal.nextActionTurn))
                    {
                        NpcBrainSystem.Plan(state, student, classmates, turn);
                        if (goal.kind == NpcGoalKind.None)
                        {
                            goal.nextActionTurn = turn + interval;
                            continue;
                        }
                        goal.deadline = turn + GoalDuration;
                        goal.nextActionTurn = turn + ActionInterval;
                        Publish(state, student, relation, goal, "started", showInFeed: true);
                    }
                }
                if (goal.kind == NpcGoalKind.None || turn < goal.nextActionTurn) continue;
                // A recovery step can interrupt a plan without losing the original objective.
                if (crisis && goal.kind != NpcGoalKind.Rest && goal.steps > 0 && turn < goal.deadline)
                {
                    Rest(student, turn);
                    goal.nextActionTurn = turn + 1;
                    continue;
                }
                AdvanceGoal(state, student, relation, classmates, turn);
            }
        }

        static void Rest(Student student, int turn)
        {
            student.brain.lastAction = NpcGoalKind.Rest;
            student.brain.lastActionTurn = turn;
            student.stress = Math.Max(0, student.stress - 12);
            NpcLifeSystem.AddMood(student, 6);
        }

        static void AdvanceGoal(GameState state, Student student, Relation relation, List<Student> classmates, int turn)
        {
            var goal = student.personalGoal;
            if (turn > goal.deadline)
            {
                Finish(state, student, relation, turn, completed: false);
                return;
            }

            var brain = student.brain;
            if (goal.kind == NpcGoalKind.Rest)
            {
                Rest(student, turn);
                ContinueOrFinish(state, student, relation, turn, student.stress <= goal.target && student.mood >= 40);
                return;
            }
            if (goal.kind == NpcGoalKind.Study)
            {
                if (student.study < goal.target)
                {
                    var traits = PeopleSystem.EffectiveTraitsOf(state, student);
                    bool distracted = student.stress >= 70
                        || traits.Contains("lazy") || traits.Contains("procrastinator");
                    brain.lastAction = goal.kind;
                    brain.lastActionTurn = turn;
                    goal.steps++;
                    student.study = Math.Min(goal.target, student.study + (distracted ? 1 : 2));
                    Publish(state, student, relation, goal, "worked", showInFeed: false);
                }
                ContinueOrFinish(state, student, relation, turn, student.study >= goal.target);
                return;
            }

            var partner = classmates.Find(s => s.id == goal.partnerId && s.id != student.id);
            if (partner == null)
            {
                Finish(state, student, relation, turn, completed: false);
                return;
            }

            var edge = CliqueSystem.GetOrCreateEdge(state, student.id, partner.id);
            bool team = goal.kind == NpcGoalKind.Leadership;
            bool repair = goal.kind == NpcGoalKind.Reconcile;
            var clique = team ? CliqueSystem.FindClique(state, student.cliqueId) : null;
            if (NpcBrainSystem.Unsafe(student, partner.id, edge) || NpcBrainSystem.Unsafe(partner, student.id, edge)
                || (team && (clique == null || partner.cliqueId != clique.id))
                || (!repair && (edge.bond < -5 || edge.tension >= 45)))
            {
                Finish(state, student, relation, turn, false);
                return;
            }
            if (!repair && !team && edge.bond >= goal.target)
            {
                Finish(state, student, relation, turn, true);
                return;
            }
            if (repair && (student.problem != "fight" || student.problemArg != partner.id))
            {
                Finish(state, student, relation, turn, edge.tension < 40 && edge.bond >= 15);
                return;
            }
            var other = partner.brain ?? (partner.brain = new NpcBrain());
            if (brain.lastMeeting == turn || other.lastMeeting == turn || NpcBrainSystem.NeedsRecovery(partner))
            {
                // Wait for an available partner instead of forcing a positive interaction.
                if (turn >= goal.deadline) Finish(state, student, relation, turn, false);
                else goal.nextActionTurn = turn + 1;
                return;
            }
            brain.lastMeeting = other.lastMeeting = turn;
            brain.lastAction = goal.kind;
            brain.lastActionTurn = turn;
            brain.actionPeer = partner.id;
            goal.steps++;
            if (repair || team)
            {
                // De-escalate first, then rebuild trust. Group projects require three meetings.
                if (repair && edge.tension >= 40) edge.tension -= 18;
                else edge.bond += team ? 2 : 8;
                edge.trust += 2;
                edge.lastEventTurn = turn;
                CliqueSystem.UpdateEdgeLabel(edge, student.cliqueId > 0 && student.cliqueId == partner.cliqueId);
                bool done = team ? goal.steps >= goal.target : edge.tension < 40 && edge.bond >= goal.target;
                if (done && repair) NpcLifeSystem.OnReconcile(state, student, partner);
                if (done && team) clique.cohesion = Math.Min(100, clique.cohesion + 2);
                CliqueSystem.SyncBestFriendPointer(state, student);
                CliqueSystem.SyncBestFriendPointer(state, partner);
                ContinueOrFinish(state, student, relation, turn, done);
                return;
            }
            if (edge.bond < goal.target && edge.tension < 45)
            {
                edge.bond += 5;
                edge.trust += 2;
                edge.tension -= 2;
                edge.lastEventTurn = turn;
                CliqueSystem.UpdateEdgeLabel(edge, student.cliqueId > 0 && student.cliqueId == partner.cliqueId);
                CliqueSystem.SyncBestFriendPointer(state, student);
                CliqueSystem.SyncBestFriendPointer(state, partner);
                Publish(state, student, relation, goal, "worked", showInFeed: false);
            }

            ContinueOrFinish(state, student, relation, turn, edge.bond >= goal.target && edge.tension < 45);
        }

        static void ContinueOrFinish(GameState state, Student student, Relation relation, int turn, bool completed)
        {
            if (completed || turn >= student.personalGoal.deadline)
                Finish(state, student, relation, turn, completed);
            else
                student.personalGoal.nextActionTurn = turn + ActionInterval;
        }

        static void Finish(GameState state, Student student, Relation relation, int turn, bool completed)
        {
            NpcBrainSystem.Learn(student, student.personalGoal, completed, turn);
            Publish(state, student, relation, student.personalGoal, completed ? "completed" : "expired", showInFeed: true);
            student.personalGoal = new NpcGoal
            {
                roomId = student.room,
                nextActionTurn = turn + GoalDuration + student.id % 3,
            };
        }

        static void Publish(GameState state, Student student, Relation relation, NpcGoal goal, string phase, bool showInFeed)
        {
            if (goal.kind != NpcGoalKind.Study && goal.kind != NpcGoalKind.Friendship)
            {
                if (phase == "started" && relation?.known == true)
                    PeopleSystem.AddNpcLog(relation, new FeedEntry {
                        week = state.clock.week, day = state.clock.day, icon = "Users",
                        key = NpcBrainSystem.GoalKey(goal.kind),
                        args = new[] { "s:" + student.id, "s:" + goal.partnerId }
                    });
                return;
            }
            bool study = goal.kind == NpcGoalKind.Study;
            string key = FeedPrefix + (study ? "study." : "friendship.") + phase;
            string icon = study ? "Book" : "Users";
            string who = "s:" + student.id;
            string[] args = study ? new[] { who } : new[] { who, "s:" + goal.partnerId };
            PeopleSystem.AddNpcLog(relation, new FeedEntry
            {
                week = state.clock.week,
                day = state.clock.day,
                icon = icon,
                key = key,
                args = args,
            });
            if (showInFeed && relation?.known == true)
                TurnEngine.AddFeed(state, icon, key, args);
        }
    }
}
