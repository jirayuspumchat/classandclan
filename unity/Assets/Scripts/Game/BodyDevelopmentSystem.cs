using System;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    // Fictional game balance. One school month = four teaching weeks.
    static class BodyDevelopmentSystem
    {
        public const int WeeksPerMonth = 4;
        public const int MonthsPerYear = 2 * GameCatalog.TermWeeks / WeeksPerMonth;
        const int LastMonth = GameCatalog.Grades * MonthsPerYear;
        static readonly float[] Peaks = { 2, 11, 21, 32, 42 };
        static float Unit(float x) => Math.Max(0f, Math.Min(1f, x));

        public static GrowthProfile Create(int seed, Looks looks, bool female, int month, bool preserve)
        {
            var rng = new Random(seed);
            float Range(float lo, float hi) => lo + (hi - lo) * (float)rng.NextDouble();
            int roll = rng.Next(100);
            int timing = roll < 10 ? 0 : roll < 30 ? 1 : roll < 70 ? 2 : roll < 90 ? 3 : 4;
            float height = CharacterData.StartingHeight(looks);
            float fullness = looks.Get("chubby"), shoulders = looks.Get("shoulders");
            float gain = 16f + (timing - 2) * 3f + (155f - height) * .45f
                + (female ? -2f : 2f) + Range(-5, 5);
            var g = new GrowthProfile
            {
                seed = seed, timing = timing, peakMonth = Peaks[timing] + Range(-3, 3),
                duration = Range(4, 8), naturalBuild = Range(-.12f, .12f), sensitivity = Range(.65f, 1.35f),
                startHeight = height, startFullness = fullness, startShoulders = shoulders,
                heightPotential = Math.Min(195f, height + Math.Max(3f, gain)),
                current = new BodyMeasurements { heightCm = height, fullness = fullness, shoulders = shoulders }
            };
            // Old saves already show today's body. Only apply future increments.
            if (preserve)
            {
                g.month = month;
                g.startProgress = Progress(g, month);
                g.current.maturity = BlendMaturity(month, g.startProgress);
                g.heightPotential = height + (g.heightPotential - height) * (1f - g.startProgress);
            }
            else
                while (g.month < month && g.month < LastMonth) AdvanceMonth(g, 0f, 0f);
            return g;
        }

        // Normalize the sigmoid so the creation height is exact and the last month reaches 1.
        static float Progress(GrowthProfile g, int month)
        {
            double Curve(int m) => 1d / (1d + Math.Exp((g.peakMonth - m) / g.duration));
            return (float)((Curve(month) - Curve(0)) / (Curve(LastMonth) - Curve(0)));
        }

        // Age keeps changing after the height spurt. Blend in the personal curve
        // so classmates mature at different rates without tying age to stature.
        static float BlendMaturity(int month, float progress) =>
            .70f * Unit((float)month / LastMonth) + .30f * progress;

        public static float MaturityAt(GrowthProfile g, int month) =>
            BlendMaturity(month, Progress(g, month));

        public static void AdvanceMonth(GrowthProfile g, float recovery, float activity)
        {
            if (g.month >= LastMonth) return;
            var body = g.current;
            float before = Progress(g, g.month);
            float after = Progress(g, ++g.month);
            body.maturity = BlendMaturity(g.month, after);
            // Only this month's gain can change. Never take away existing height.
            float span = (g.heightPotential - g.startHeight) / Math.Max(.000001f, 1f - g.startProgress);
            float gain = span * (after - before) * (.95f + .05f * Unit(.5f + recovery * .5f));
            body.heightCm = Math.Min(g.heightPotential, body.heightCm + gain);

            float maturity = after - g.startProgress;
            float targetBuild = g.startFullness + g.naturalBuild * maturity - activity * .10f * g.sensitivity;
            float targetShoulders = g.startShoulders + .12f * maturity + activity * .12f * g.sensitivity;
            body.fullness += (Unit(targetBuild) - body.fullness) * .18f;
            body.shoulders += (Unit(targetShoulders) - body.shoulders) * .18f;
        }
    }
}
