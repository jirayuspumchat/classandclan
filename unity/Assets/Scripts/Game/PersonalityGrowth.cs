using System;
using System.Collections.Generic;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    [Flags]
    public enum Practice { None = 0, Confidence = 1, Discipline = 2, Cooperation = 4, Composure = 8 }

    [Serializable]
    public struct PersonalityAxis
    {
        public int change, evidence;
        public string habit;
    }

    [Serializable]
    public class PersonalityProfile
    {
        public PersonalityAxis confidence, discipline, cooperation, composure;
        public Practice positive, negative;
        public int sampledWeek, lastWeek;
        [NonSerialized] internal string[] combined;
    }

    // Development is an overlay. Never replace creation traits, MBTI or a student's original personality.
    public static class PersonalityGrowth
    {
        const int LearnAt = 7, RetainAt = 4, Limit = 16;
        static readonly string[] Confidence = { "confident", "brave", "expressive" };
        static readonly string[] Discipline = { "diligent", "planner", "attentive" };
        static readonly string[] Cooperation = { "team_player", "considerate", "listener" };
        static readonly string[] Composure = { "patient", "resilient", "steady" };

        internal static void Initialize(GameState state, Student s)
        {
            var p = s.growth.personality ??= new PersonalityProfile();
            Review(state, s, p, false);
        }

        internal static IEnumerable<string> PlayerTraits(GameState state)
        {
            if (state?.placed == true && state.Me.growth?.personality?.combined is string[] traits)
                return traits;
            return (IEnumerable<string>)state?.character?.traits ?? Array.Empty<string>();
        }

        internal static bool HasTrait(Student s, string id)
        {
            var traits = s?.growth?.personality?.combined ?? s?.traits;
            return traits != null && Array.IndexOf(traits, id) >= 0;
        }

        internal static void StudySetback(GameState state)
        {
            if (state.placed && state.Me.growth?.personality is PersonalityProfile p)
                p.negative |= Practice.Discipline;
        }

        // Each direction can be observed once per week. Repeating a cheap action cannot farm habits.
        internal static void Interaction(GameState state, int otherId, string kind, int sentiment)
        {
            if (!state.placed || otherId < 0 || otherId >= state.world.students.Count ||
                otherId == state.player.studentId) return;
            Practice signal;
            switch (kind)
            {
                case "talk": signal = Practice.Confidence; break;
                case "activity": signal = Practice.Cooperation; break;
                case "tutor": signal = Practice.Cooperation | Practice.Discipline; break;
                case "repay": signal = Practice.Discipline; break;
                case "default": signal = Practice.Discipline; break;
                default: return;
            }
            void Record(Student s)
            {
                if (SocialSystem.IsGraduatedOrInactive(s) || s.growth?.personality == null) return;
                var p = s.growth.personality;
                if (sentiment > 0) p.positive |= signal;
                if (sentiment < 0) p.negative |= signal;
            }
            Record(state.Me);
            if (kind != "repay" && kind != "default") Record(state.world.students[otherId]);
        }

        internal static void ObserveTurn(GameState state, Student s, bool player)
        {
            if (s.growth.personality == null) Initialize(state, s);
            var p = s.growth.personality;
            if (p.lastWeek >= state.clock.week) return;
            p.sampledWeek = state.clock.week;
            if (player)
            {
                if (state.player.studyActTurn == state.clock.Turn + 1)
                    p.positive |= Practice.Discipline;
                if (state.player.fatigue >= 75 || state.player.happiness < 30)
                    p.negative |= Practice.Composure;
                else if (state.player.fatigue <= 25 && state.player.health >= 75)
                    p.positive |= Practice.Composure;
                return;
            }

            switch (s.doing)
            {
                case "studying": case "library": case "reading": case "cramming":
                    p.positive |= Practice.Discipline; break;
                case "clique_study_circle":
                    p.positive |= Practice.Discipline | Practice.Cooperation; break;
                case "with_friend": case "club": case "clique_sports_drill":
                    p.positive |= Practice.Cooperation; break;
                case "council": p.positive |= Practice.Confidence; break;
            }
            if (s.stress >= 70 || s.problem == "burned_out") p.negative |= Practice.Composure;
            else if (s.mood >= 70 && s.stress <= 35) p.positive |= Practice.Composure;
            if (s.problem == "fight") p.negative |= Practice.Cooperation;
            if (s.problem == "left_out" || s.problem == "lonely") p.negative |= Practice.Confidence;
            if (s.diligence < 30) p.negative |= Practice.Discipline;
            if (s.feelingTurn < state.clock.Turn - state.clock.day) return;
            switch (s.feeling)
            {
                case "new_best": case "proud_grade": p.positive |= Practice.Confidence; break;
                case "reconciled": case "got_help": p.positive |= Practice.Composure | Practice.Cooperation; break;
                case "fun_with_gang": p.positive |= Practice.Cooperation; break;
            }
        }

        // Look at enduring traits only. A freshly learned habit cannot cascade across a whole clique.
        static Practice Example(GameState state, Student s, int id)
        {
            if (id < 0 || id >= state.world.students.Count || id == s.id) return Practice.None;
            var other = state.world.students[id];
            if (SocialSystem.IsGraduatedOrInactive(other) || other.traits == null) return Practice.None;
            var result = Practice.None;
            foreach (var trait in other.traits)
                switch (trait)
                {
                    case "confident": case "expressive": case "leader": result |= Practice.Confidence; break;
                    case "diligent": case "planner": case "bookworm": result |= Practice.Discipline; break;
                    case "kind": case "listener": case "team_player": result |= Practice.Cooperation; break;
                    case "calm": case "patient": case "resilient": result |= Practice.Composure; break;
                }
            return result;
        }

        internal static void EndWeek(GameState state, bool endMonth)
        {
            int week = state.clock.week;
            int closeFriend = -1, best = 64;
            if (state.relations != null)
                foreach (var r in state.relations)
                    if (r != null && r.known && r.close > best && r.student >= 0 &&
                        r.student < state.world.students.Count && !SocialSystem.IsGraduatedOrInactive(state.world.students[r.student]))
                    {
                        best = r.close;
                        closeFriend = r.student;
                    }
            var leaders = new Dictionary<int, int>();
            if (state.social?.cliques != null)
                foreach (var c in state.social.cliques)
                    if (c != null && c.cohesion >= 50) leaders[c.id] = c.leaderId;

            foreach (var s in state.world.students)
            {
                var p = s?.growth?.personality;
                if (p == null || p.sampledWeek != week || p.lastWeek >= week || SocialSystem.IsGraduatedOrInactive(s)) continue;
                p.lastWeek = week;
                if (s.clubRole == "captain" || s.cliqueRole == "leader") p.positive |= Practice.Confidence;
                if (state.clock.Turn - s.lastGroupShiftTurn < 3) p.positive |= Practice.Cooperation;
                // Alternate sources to avoid counting several people as several weeks of practice.
                if ((week & 1) == 0)
                {
                    int friend = s.id == state.player.studentId ? closeFriend : s.friend;
                    p.positive |= Example(state, s, friend);
                }
                else if (leaders.TryGetValue(s.cliqueId, out int leader))
                    p.positive |= Example(state, s, leader);

                // Age changes the resting level slowly, with different emphasis for each student.
                int month = s.growth.month;
                int phase = (int)(PeopleSystem.Hash(state.seed, 7, s.id) % 4);
                void Update(ref PersonalityAxis axis, Practice flag, int index)
                {
                    if ((p.positive & flag) != 0) axis.evidence++;
                    if ((p.negative & flag) != 0) axis.evidence--;
                    if (!endMonth) return;
                    int target = Math.Min(5, (month + ((phase + index) % 4) * 3) / 12);
                    if (Math.Abs(axis.evidence) >= 2) axis.change += Math.Sign(axis.evidence);
                    else if ((month + phase + index) % 3 == 0) axis.change += Math.Sign(target - axis.change);
                    axis.change = Math.Max(-Limit, Math.Min(Limit, axis.change));
                    axis.evidence = 0;
                }
                Update(ref p.confidence, Practice.Confidence, 0);
                Update(ref p.discipline, Practice.Discipline, 1);
                Update(ref p.cooperation, Practice.Cooperation, 2);
                Update(ref p.composure, Practice.Composure, 3);
                p.positive = p.negative = Practice.None;
                if (week % GameCatalog.TermWeeks == 0) Review(state, s, p, true);
            }
        }

        // Retain existing habits through short setbacks. Gain at most one per term, two in total.
        static void Review(GameState state, Student s, PersonalityProfile p, bool allowNew)
        {
            p.combined = null;
            if (!allowNew && string.IsNullOrEmpty(p.confidence.habit) && string.IsNullOrEmpty(p.discipline.habit)
                && string.IsNullOrEmpty(p.cooperation.habit) && string.IsNullOrEmpty(p.composure.habit)) return;
            var core = PeopleSystem.BaseTraitsOf(state, s);
            int count = 0, high = LearnAt - 1;
            string next = null;
            Practice selected = Practice.None;
            bool Compatible(string id)
            {
                if (Array.IndexOf(core, id) >= 0) return false;
                foreach (var pair in CreationCatalog.Opposites)
                    if ((pair.a == id && Array.IndexOf(core, pair.b) >= 0) ||
                        (pair.b == id && Array.IndexOf(core, pair.a) >= 0)) return false;
                return true;
            }
            void Check(ref PersonalityAxis axis, Practice flag, string[] options)
            {
                if (!string.IsNullOrEmpty(axis.habit) && axis.change >= RetainAt &&
                    Array.IndexOf(options, axis.habit) >= 0 && Compatible(axis.habit)) { count++; return; }
                axis.habit = null;
                if (!allowNew || axis.change <= high) return;
                // Similar experiences can lead to different habits, consistently across reloads.
                int first = (int)(PeopleSystem.Hash(state.seed, (int)flag, s.id) % options.Length);
                if (flag == Practice.Cooperation && Array.IndexOf(core, "quiet") >= 0) first = 2;
                if (flag == Practice.Discipline && Array.IndexOf(core, "meticulous") >= 0) first = 1;
                for (int i = 0; i < options.Length; i++)
                {
                    string id = options[(first + i) % options.Length];
                    if (!Compatible(id)) continue;
                    high = axis.change;
                    next = id;
                    selected = flag;
                    break;
                }
            }
            Check(ref p.confidence, Practice.Confidence, Confidence);
            Check(ref p.discipline, Practice.Discipline, Discipline);
            Check(ref p.cooperation, Practice.Cooperation, Cooperation);
            Check(ref p.composure, Practice.Composure, Composure);
            if (count < 2 && next != null)
            {
                switch (selected)
                {
                    case Practice.Confidence: p.confidence.habit = next; break;
                    case Practice.Discipline: p.discipline.habit = next; break;
                    case Practice.Cooperation: p.cooperation.habit = next; break;
                    case Practice.Composure: p.composure.habit = next; break;
                }
                count++;
                if (state.placed && s.id == state.player.studentId)
                    TurnEngine.AddFeed(state, "Book", "game.personality.gained", "k:cc.trait." + next);
            }
            if (count == 0) return;
            var result = new List<string>(core);
            foreach (var id in new[] { p.confidence.habit, p.discipline.habit, p.cooperation.habit, p.composure.habit })
                if (!string.IsNullOrEmpty(id)) result.Add(id);
            p.combined = result.ToArray();
        }
    }
}
