using System;
using System.Collections.Generic;
using static ClassAndClan.Game.BodyDevelopmentSystem;

namespace ClassAndClan.Game
{
    public static class GrowthSystem
    {
        static bool IsPlayer(GameState state, Student s) =>
            state.placed && s.id == state.player.studentId;

        public static void InitializeSchool(GameState state, bool loading = false)
        {
            foreach (var s in state.world.students)
            {
                // Graduates still appear in old relationships. Restore their final
                // portrait without enrolling them or adding another year.
                if (loading && s?.growth?.current?.heightCm > 0f) RestoreMaturity(s.growth);
                if (!SocialSystem.IsGraduatedOrInactive(s) && s.grade >= 1)
                    Initialize(state, s, loading);
                else if (loading && s?.growth?.personality != null)
                    PersonalityGrowth.Initialize(state, s);
            }
        }

        static int SchoolMonth(int grade, int week) =>
            (grade - 1) * MonthsPerYear + Math.Max(0, week - 1) / WeeksPerMonth % MonthsPerYear;

        static void RestoreMaturity(GrowthProfile g)
        {
            g.current.maturity = MaturityAt(g, g.month);
            // Phase 1 snapshots predate the age field. Use their own dates, including transfers.
            if (g.history == null) return;
            for (int i = 0; i < g.history.Count; i++)
            {
                var old = g.history[i];
                if (old.maturity > 0f) continue;
                int month = SchoolMonth(old.grade, old.week);
                if (month <= 0) continue;
                old.maturity = MaturityAt(g, month);
                g.history[i] = old;
            }
        }

        internal static void Initialize(GameState state, Student s, bool loading = false)
        {
            bool player = IsPlayer(state, s);
            var initialLooks = player ? state.character.looks : StyleEvolutionSystem.Enroll(state, s, loading);
            // JsonUtility may materialize an empty inline object for a missing field.
            if (s.growth?.current == null || s.growth.current.heightCm <= 0)
            {
                var looks = initialLooks ?? PeopleSystem.RollStudentLooks(PeopleSystem.AppearanceRandom(state.seed, s.id));
                int seed = unchecked(state.seed * 7919 + (player ? -1 : s.id) * 104729 + 337);
                int month = SchoolMonth(s.grade, state.clock.week);
                // The promotion dialog can still be pending in week 41.
                if (loading && state.placed && state.clock.week > state.Me.grade * MonthsPerYear * WeeksPerMonth)
                    month = s.grade * MonthsPerYear;
                s.growth = Create(seed, looks, (player ? state.character.gender : s.gender) == "female", month, loading);
            }
            if (player) state.character.body = s.growth.current;
            PersonalityGrowth.Initialize(state, s);
            RecordYear(state, s);
        }

        static void RecordYear(GameState state, Student s)
        {
            var history = s.growth.history ??= new List<GrowthSnapshot>();
            if (history.Count > 0 && history[history.Count - 1].grade == s.grade) return;
            var body = s.growth.current;
            history.Add(new GrowthSnapshot
            {
                grade = s.grade, week = state.clock.week, group = s.group, study = s.study,
                heightCm = body.heightCm, weightKg = body.WeightKg,
                fullness = body.fullness, shoulders = body.shoulders, maturity = body.maturity,
                outfit = s.style?.current ?? default
            });
            if (IsPlayer(state, s))
            {
                state.player.yearLooks ??= new List<PlayerYearLook>();
                state.player.yearLooks.Add(PlayerYearLook.Capture(state.character));
            }
        }

        internal static void RecordActivity(GameState state, Student partner, string id)
        {
            switch (id)
            {
                case "rubber_jump": case "plastic_ball": case "lunch_hoops": case "badminton":
                case "marble_pingpong": case "tag_freeze": case "sport_court":
                    if (state.placed && state.Me.growth != null) state.Me.growth.sports++;
                    if (partner.growth != null) partner.growth.sports++;
                    break;
            }
        }

        // Called once immediately before advancing the school clock.
        public static void EndTurn(GameState state)
        {
            if (!state.placed) return;
            bool endWeek = state.clock.day == 2;
            bool endMonth = endWeek && state.clock.week % WeeksPerMonth == 0;
            foreach (var s in state.world.students)
            {
                if (SocialSystem.IsGraduatedOrInactive(s) || s.grade < 1) continue;
                if (s.growth?.current == null) Initialize(state, s, true);
                var g = s.growth;
                if (g.month >= s.grade * MonthsPerYear) continue;
                bool player = IsPlayer(state, s);
                PersonalityGrowth.ObserveTurn(state, s, player);
                g.samples++;
                g.recoverySum += player ? (state.player.health - state.player.fatigue) / 100f :
                    (50f - s.stress) / 50f;
                if (!player && (s.doing == "sport" || s.doing == "clique_sports_drill")) g.sports++;
                if (!endWeek) continue;
                string club = player ? state.clubs?.playerClubId : s.club;
                bool sportsClub = club == "football" || club == "basketball" || club == "swimming" ||
                    club == "dancing" || ClubCatalog.Find(club)?.ActivityKind == "sports";
                if (sportsClub) g.sports++;
                if (!player) StyleEvolutionSystem.ObserveWeek(state, s, sportsClub);
                if (!endMonth) continue;
                AdvanceMonth(g, g.recoverySum / g.samples, Math.Min(1f, 2f * g.sports / g.samples));
                if (!player && g.month % MonthsPerYear == MonthsPerYear / 2)
                    StyleEvolutionSystem.Review(state, s, secondTerm: true);
                g.samples = g.sports = 0;
                g.recoverySum = 0;
            }
            if (endWeek)
            {
                PersonalityGrowth.EndWeek(state, endMonth);
                FashionSystem.EndWeek(state);
            }
        }
    }
}
