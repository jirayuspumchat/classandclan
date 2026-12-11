using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.School;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    public static class SchoolSettingsChecks
    {
        [MenuItem("Class and Clan/Validate School Settings")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool valid, string message)
            {
                checks++;
                if (!valid) throw new Exception("[SchoolSettingsChecks] " + message);
            }
            var points = SchoolSettingsCatalog.Points;
            Check(points.Count(p => !p.Locked) == 7 && points.Count(p => p.Locked) == 4, "Point counts"); // + ความรักในวัยเรียน (Romances.md #272)
            Check(points.Select(p => p.Id).Distinct().Count() == points.Length, "Duplicate points");
            var blank = new SchoolSettings();
            Check(!blank.Complete && points.Where(p => !p.Locked).All(p => !blank.Has(p.Id)), "New school is not blank");
            blank.Set("name", "  โรงเรียนของเรา  ");
            blank.Set("affiliation", "private");
            blank.FillDefaults();
            Check(blank.Complete && blank.affiliation == "private" && blank.schoolName == "  โรงเรียนของเรา  ", "Defaults overwrote choices");
            Check(blank.Normalized().schoolName == "โรงเรียนของเรา", "Name trimming");
            blank.Set("name", "   ");
            Check(!blank.Complete, "Whitespace name accepted");
            blank.Set("name", new string('x', 51));
            Check(!blank.Complete, "Overlong name accepted");
            blank.Set("difficulty", "invalid");
            Check(blank.Normalized().Complete, "Invalid save normalization");
            foreach (var point in points.Where(p => !p.Locked && p.Id != "name"))
            {
                Check(point.Options.Length == (point.Id == "country" || point.Id == "location" ? 1 : point.Id == "romance" ? 2 : 3) && point.Valid(point.Default), "Invalid catalog " + point.Id);
                foreach (var option in point.Options.Where(o => o.Id != point.Default && o.Effects.Length > 0))
                {
                    bool Harmful(SchoolSettingsCatalog.Effect effect) => effect.Target.StartsWith("parents.") || effect.Target == "prices" ?
                        effect.Amount > 0 : effect.Target == "wealth.poor" || effect.Target == "wealth.rich" ? false : effect.Amount < 0;
                    Check(option.Effects.Any(Harmful) && option.Effects.Any(e => !Harmful(e)), "No tradeoff " + option.Id);
                }
            }

            int combinations = 0;
            void Visit(SchoolSettings settings, int index)
            {
                if (index == points.Length)
                {
                    combinations++;
                    Check(settings.Complete, "Incomplete combination");
                    var profile = SchoolProfile.Build(settings, "chiang_mai");
                    Check(Math.Abs(profile.PricePercent) <= 15 && Math.Abs(profile.BudgetPercent) <= 15, "Percentage cap");
                    Check(Math.Abs(profile.RichSharePoints) <= 10 && Math.Abs(profile.PoorSharePoints) <= 10 && Math.Abs(profile.MiddleSharePoints) <= 10, "Wealth cap");
                    Check(profile.RichSharePoints + profile.PoorSharePoints + profile.MiddleSharePoints == 0, "Population conservation");
                    foreach (string building in SchoolProfile.Buildings)
                        Check(profile.Condition(building) >= 30 && profile.Condition(building) <= 90, "Condition cap " + building);
                    var restored = JsonUtility.FromJson<CharacterData>(JsonUtility.ToJson(new CharacterData { school = settings }));
                    restored.Migrate();
                    Check(points.All(p => p.Locked || restored.school.Get(p.Id) == settings.Get(p.Id)), "Save round trip");
                    return;
                }
                var point = points[index];
                if (point.Locked || point.Id == "name") { Visit(settings, index + 1); return; }
                foreach (var option in point.Options) { settings.Set(point.Id, option.Id); Visit(settings, index + 1); }
            }
            Visit(SchoolSettings.CreateDefault(), 0);
            Check(combinations == 54, "Not all combinations checked");
            var baseline = SchoolProfile.Build(SchoolSettings.CreateDefault(), "chiang_mai");
            Check(baseline.BudgetPercent == 0 && baseline.PricePercent == 15 && SchoolProfile.Buildings.All(b => baseline.Condition(b) == 60), "Baseline drift");
            var academic = SchoolSettings.CreateDefault(); academic.buildings = "renovated"; academic.focus = "academic";
            var ap = SchoolProfile.Build(academic, "chiang_mai");
            Check(ap.Condition("library") == 75 && ap.Condition("sports") == 75 && ap.BudgetPercent == -15, "Building combination");
            Check(ap.Delta("group.nerd") == 0 && ap.Delta("group.jock") == 0 && ap.Delta("group.sportsActivities") == 0, "Locked focus has no numeric effect");
            Check(SchoolProfile.Build(null, "bangkok").Province == "bangkok", "Invented provincial location");
            Check(points[0].Id == "country" && SchoolSettings.CreateDefault().country == "thailand", "Country first, Thailand only");
            var restricted = SchoolSettings.CreateDefault(); restricted.location = "rural";
            Check(!restricted.Complete && restricted.Normalized().location == "bangkok", "Unavailable location normalized to Bangkok");
            Check(academic.Normalized().focus == "balanced" && points.Single(p => p.Id == "focus").Locked, "Old focus selections reset to balanced");
            var capital = SchoolSettings.CreateDefault(); capital.location = "bangkok";
            Check(SchoolProfile.Build(capital, "chiang_mai").Province == "bangkok", "Capital location");
            var legacy = JsonUtility.FromJson<CharacterData>("{\"gender\":\"male\"}"); legacy.Migrate();
            Check(legacy.school != null && legacy.school.Complete, "Legacy save migration");
            var oldGender = new CharacterData { gender = "lgbtq", pronoun = "she" }; oldGender.Migrate();
            Check(oldGender.gender == "female" && oldGender.school.Complete, "Gender migration regression");

            Dictionary<string, string> thai = null;
            foreach (string language in new[] { "th", "en", "id", "zh-TW", "fil" })
            {
                var table = FlatJson.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Localization", language, "school.json")));
                if (thai == null) thai = table;
                Check(new HashSet<string>(table.Keys).SetEquals(thai.Keys), "Localization key mismatch " + language);
                Check(table.Values.All(value => !string.IsNullOrWhiteSpace(value) && !value.Contains("·")), "Empty or invalid copy " + language);
                foreach (var point in points)
                {
                    Check(table.ContainsKey("school.point." + point.Id), "Missing point label " + language + " " + point.Id);
                    foreach (var option in point.Options)
                        Check(table.ContainsKey("school.option." + point.Id + "." + option.Id) &&
                              table.ContainsKey("school.effect." + point.Id + "." + option.Id + ".good") &&
                              table.ContainsKey("school.effect." + point.Id + "." + option.Id + ".bad"), "Missing option copy " + language + " " + option.Id);
                }
            }
            Debug.Log($"[SchoolSettingsChecks] PASS: {checks} checks; {combinations} combinations; 5 languages; save round trips and legacy migration.");
        }

        public static void ValidateAndBuild()
        {
            Run();
            MainMenuSetup.BuildWindowsPreview();
        }
    }
}
