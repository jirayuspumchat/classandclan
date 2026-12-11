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
    }

    [Serializable]
    public class NpcGoal
    {
        public NpcGoalKind kind;
        public int roomId = -1;
        public int partnerId = -1;
        public int target;
        public int deadline;
        public int nextActionTurn;
    }

    static class NpcGoalSystem
    {
        const string FeedPrefix = "game.soc.goal.";
        const int GoalDuration = 8;
        const int ActionInterval = 2;

        public static void OnTurnAdvance(GameState state)
        {
            if (!state.placed || state.study?.graduated == true || state.world.playerRoom < 0) return;

            int turn = state.clock.Turn;
            // ทุกคนในทุกห้องมีเป้าหมายส่วนตัวของตัวเอง (ชีวิต NPC ทั้งโรงเรียน ผู้ออกแบบสั่ง 2026-12-02 · เดิมแค่ 8 คนในห้องผู้เล่น)
            var byRoom = new Dictionary<int, List<Student>>();
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == state.player.studentId || SocialSystem.IsGraduatedOrInactive(s)) continue;
                if (!byRoom.TryGetValue(s.room, out var list)) byRoom[s.room] = list = new List<Student>();
                list.Add(s);
            }
            foreach (var kv in byRoom)
                RunRoom(state, kv.Key, kv.Value, turn);
        }

        static void RunRoom(GameState state, int room, List<Student> classmates, int turn)
        {
            foreach (var student in classmates)
            {
                if (student.personalGoal == null || student.personalGoal.roomId != room || student.personalGoal.nextActionTurn <= 0)
                {
                    student.personalGoal = new NpcGoal
                    {
                        roomId = room,
                        nextActionTurn = turn + student.id % 3,
                    };
                }

                var goal = student.personalGoal;
                if (turn < goal.nextActionTurn) continue;

                var relation = PeopleSystem.FindStudentRelation(state, student.id);
                if (goal.kind == NpcGoalKind.None)
                    TryStartGoal(state, student, relation, classmates, turn);
                else
                    AdvanceGoal(state, student, relation, classmates, turn);
            }
        }

        static void TryStartGoal(GameState state, Student student, Relation relation, List<Student> classmates, int turn)
        {
            var goal = student.personalGoal;
            var traits = PeopleSystem.EffectiveTraitsOf(state, student);
            bool studyDriven = traits.Contains("diligent") || traits.Contains("planner")
                || student.motives?.Contains(Array.IndexOf(GameCatalog.Motives, "future")) == true;
            bool social = traits.Contains("sociable") || traits.Contains("talkative") || traits.Contains("loyal_bro");
            bool nearExam = TurnEngine.TermPressurePhase(state.clock.week) > 0;
            bool prefersStudy = (studyDriven || (nearExam && student.study < 55)) && !social;
            var partner = classmates.Where(s => s.id != student.id)
                .Select(s => (Student: s, Edge: CliqueSystem.FindEdge(state, student.id, s.id)))
                .Where(p => p.Edge == null || (p.Edge.bond >= -5 && p.Edge.bond < 60 && p.Edge.tension < 35))
                .OrderByDescending(p => p.Student.id == student.friend)
                .ThenByDescending(p => p.Edge?.bond ?? 0)
                .ThenBy(p => p.Student.id)
                .FirstOrDefault();

            if (student.study < 94 && (prefersStudy || partner.Student == null))
            {
                goal.kind = NpcGoalKind.Study;
                goal.target = Math.Min(98, student.study + (studyDriven ? 6 : 5));
            }
            else if (partner.Student != null)
            {
                goal.kind = NpcGoalKind.Friendship;
                goal.partnerId = partner.Student.id;
                goal.target = Math.Min(65, (partner.Edge?.bond ?? 0) + 16);
            }
            else
            {
                goal.nextActionTurn = turn + GoalDuration;
                return;
            }

            goal.deadline = turn + GoalDuration;
            goal.nextActionTurn = turn + ActionInterval;
            Publish(state, student, relation, goal, "started", showInFeed: true);
        }

        static void AdvanceGoal(GameState state, Student student, Relation relation, List<Student> classmates, int turn)
        {
            var goal = student.personalGoal;
            if (turn > goal.deadline)
            {
                Finish(state, student, relation, turn, completed: false);
                return;
            }

            if (goal.kind == NpcGoalKind.Study)
            {
                if (student.study < goal.target)
                {
                    var traits = PeopleSystem.EffectiveTraitsOf(state, student);
                    bool distracted = (relation?.npcStress ?? 0) >= 70
                        || traits.Contains("lazy") || traits.Contains("procrastinator");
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
            Publish(state, student, relation, student.personalGoal, completed ? "completed" : "expired", showInFeed: true);
            student.personalGoal = new NpcGoal
            {
                roomId = student.room,
                nextActionTurn = turn + GoalDuration + student.id % 3,
            };
        }

        static void Publish(GameState state, Student student, Relation relation, NpcGoal goal, string phase, bool showInFeed)
        {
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
