using System;
using System.Collections.Generic;

namespace ClassAndClan.School
{
    /// <summary>
    /// Initial values for the future world simulation. Percentages are additive percentage-point shifts.
    /// Population baselines and unquantified happiness/pressure effects are intentionally not invented here.
    /// </summary>
    public sealed class SchoolProfile
    {
        public const int Rooms = 90, CouncilSeats = 90, Majority = 46, Colors = 5, TurnsPerWeek = 3;
        public string Name { get; private set; }
        public string Country { get; private set; }
        public string Province { get; private set; }
        public string Difficulty { get; private set; }
        public int BudgetPercent => Delta("budget");
        public int PricePercent => Delta("prices");
        public int RichSharePoints => Delta("wealth.rich");
        public int PoorSharePoints => Delta("wealth.poor");
        public int MiddleSharePoints => -RichSharePoints - PoorSharePoints;
        public bool BuildingIssueAtStart => Delta("building.issue") > 0;
        public int BuildingHappinessDirection => Math.Sign(Delta("building.happiness"));
        public bool StrongParentPressure => Delta("parents.pressure") > 0;
        public bool HighGradeExpectations => Delta("parents.expectations") > 0;
        public int ActivityAvailabilityDirection => Math.Sign(Delta("activities"));

        readonly Dictionary<string, int> _deltas = new Dictionary<string, int>();
        readonly Dictionary<string, int> _conditions = new Dictionary<string, int>();
        public int Delta(string target) => _deltas.TryGetValue(target, out int value) ? value : 0;
        public int Condition(string building) => _conditions.TryGetValue(building, out int value) ? value : 60;
        public static readonly string[] Buildings = { "cafeteria", "toilets", "library", "sports", "auditorium", "classroom" };

        public static SchoolProfile Build(SchoolSettings settings, string birthProvince)
        {
            var chosen = (settings ?? SchoolSettings.CreateDefault()).Normalized();
            var profile = new SchoolProfile { Name = chosen.schoolName, Country = chosen.country, Difficulty = chosen.difficulty };
            // The design leaves Bangkok-born characters in provincial schools unresolved. Keep the
            // province unspecified rather than silently moving the character to an invented province.
            profile.Province = chosen.location == "bangkok" ? "bangkok" :
                string.IsNullOrEmpty(birthProvince) || birthProvince == "bangkok" ? "" : birthProvince;
            foreach (var point in SchoolSettingsCatalog.Points)
            {
                var option = Array.Find(point.Options, o => o.Id == chosen.Get(point.Id));
                if (option == null) continue;
                foreach (var effect in option.Effects)
                    profile._deltas[effect.Target] = profile.Delta(effect.Target) + effect.Amount;
            }
            foreach (var building in Buildings)
                profile._conditions[building] = Clamp(60 + profile.Delta("condition") + profile.Delta(building), 30, 90);
            foreach (var key in new List<string>(profile._deltas.Keys))
            {
                if (key.StartsWith("wealth.") || key.StartsWith("group.") || key.StartsWith("teachers."))
                    profile._deltas[key] = Clamp(profile._deltas[key], -10, 10);
                else if (key == "budget" || key == "prices" || key == "classmate.closeness")
                    profile._deltas[key] = Clamp(profile._deltas[key], -15, 15);
            }
            // The middle-income share balances the two tails, and must remain inside the same cap.
            if (profile.RichSharePoints + profile.PoorSharePoints > 10)
            {
                int total = profile.RichSharePoints + profile.PoorSharePoints;
                profile._deltas["wealth.rich"] = (int)Math.Round(profile.RichSharePoints * 10d / total);
                profile._deltas["wealth.poor"] = 10 - profile.RichSharePoints;
            }
            return profile;
        }

        static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
    }
}
