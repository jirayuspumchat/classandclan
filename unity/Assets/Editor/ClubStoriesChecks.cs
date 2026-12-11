#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using ClassAndClan.Game;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.Editor
{
    /// <summary>
    /// ตัวตรวจอัตโนมัติของไฟล์เส้นเรื่องชุมนุมปีแรก (ข้อ 1.8):
    /// ตรวจครบ 90 ชุมนุม × 3 เส้น (A/B/C) × 16 เหตุการณ์ภาษาไทย
    /// </summary>
    public static class ClubStoriesChecks
    {
        static readonly string[] Languages = { "th" }; // ภาษาอื่นเก็บไว้ที่ unity/ClubStoriesArchive จนกว่าภาษาไทยจะเขียนใหม่ครบ
        static readonly string[] Routes = { "A", "B", "C" };
        static readonly string[] SummaryKeys = { "1_low", "1_mid", "1_high", "2_low", "2_mid", "2_high" };

        [MenuItem("Tools/SchoolState/Validate Club Stories (Thai)")]
        public static void ValidateAll()
        {
            var clubs = ClubCatalog.All;
            var errors = new List<string>();
            int filesChecked = 0;
            int eventsChecked = 0;
            if (clubs.Count != 90)
                errors.Add($"Expected 90 clubs, got {clubs.Count}");

            foreach (string lang in Languages)
            {
                foreach (var club in clubs)
                {
                    string path = Path.Combine(Application.dataPath, "Resources", "Data", "ClubStories", lang, club.Id + ".txt");
                    if (!File.Exists(path))
                    {
                        errors.Add($"[{lang}/{club.Id}] Missing file");
                        continue;
                    }

                    string text = File.ReadAllText(path);
                    filesChecked++;

                    if (text.Contains("·"))
                        errors.Add($"[{lang}/{club.Id}] Contains forbidden middle dot '·'");

                    var file = ClubStoryCatalog.Parse(club.Id, lang, text);
                    foreach (string rId in Routes)
                    {
                        if (!file.Routes.TryGetValue(rId, out var route))
                        {
                            errors.Add($"[{lang}/{club.Id}] Missing route {rId}");
                            continue;
                        }

                        if (route.Events.Count != 16)
                            errors.Add($"[{lang}/{club.Id}/{rId}] Expected 16 events, got {route.Events.Count}");

                        foreach (string sk in SummaryKeys)
                            if (!route.Summaries.ContainsKey(sk) || string.IsNullOrWhiteSpace(route.Summaries[sk]))
                                errors.Add($"[{lang}/{club.Id}/{rId}] Missing summary {sk}");

                        var writtenFlags = new HashSet<string>();

                        for (int i = 0; i < route.Events.Count; i++)
                        {
                            var ev = route.Events[i];
                            eventsChecked++;
                            string tag = $"[{lang}/{club.Id}/{rId}/E{ev.Index}]";

                            if (ev.Index != i + 1)
                                errors.Add($"{tag} Non-sequential index (expected {i + 1})");
                            if (string.IsNullOrWhiteSpace(ev.Title))
                                errors.Add($"{tag} Missing TITLE");
                            if (string.IsNullOrWhiteSpace(ev.Scene))
                                errors.Add($"{tag} Missing SCENE");
                            if (string.IsNullOrWhiteSpace(ev.Speech))
                                errors.Add($"{tag} Missing SPEECH");
                            if (string.IsNullOrWhiteSpace(ev.AbsentLine))
                                errors.Add($"{tag} Missing ABSENT");

                            // ตรวจป้ายรอยเรื่องที่อ่านต้องมีที่เขียนก่อนหน้า
                            foreach (var ov in ev.SpeechOverrides)
                            {
                                if (!writtenFlags.Contains(ov.Flag))
                                    errors.Add($"{tag} Reads undeclared flag '{ov.Flag}'");
                            }

                            if (ev.Choices.Count < 3 || ev.Choices.Count > 4)
                                errors.Add($"{tag} Expected 3-4 choices, got {ev.Choices.Count}");

                            int extraCount = 0;
                            foreach (var ch in ev.Choices)
                            {
                                if (ch.ExtraEnergy > 0) extraCount++;
                                if (ch.ExtraEnergy > 1)
                                    errors.Add($"{tag}/C{ch.Index} ExtraEnergy > 1");
                                if (string.IsNullOrWhiteSpace(ch.Label))
                                    errors.Add($"{tag}/C{ch.Index} Missing label");
                                if (ch.Pass == null || string.IsNullOrWhiteSpace(ch.Pass.NpcLine))
                                    errors.Add($"{tag}/C{ch.Index} Missing PASS outcome");

                                bool hasSkill = !string.IsNullOrEmpty(ch.Skill) && ch.Threshold > 0;
                                if (hasSkill)
                                {
                                    ValidateThreshold(tag, ch, ev.Index, errors);
                                    if (ch.Fail == null || string.IsNullOrWhiteSpace(ch.Fail.NpcLine))
                                        errors.Add($"{tag}/C{ch.Index} Skill choice missing FAIL outcome");
                                }

                                ValidateOutcome(tag + "/C" + ch.Index + "/PASS", ch.Pass, writtenFlags, errors);
                                if (ch.Fail != null)
                                    ValidateOutcome(tag + "/C" + ch.Index + "/FAIL", ch.Fail, writtenFlags, errors);
                            }

                            if (extraCount > 1)
                                errors.Add($"{tag} More than 1 extra-energy choice ({extraCount})");
                        }

                        foreach (var flagKey in route.FlagSummaries.Keys)
                            if (!writtenFlags.Contains(flagKey))
                                errors.Add($"[{lang}/{club.Id}/{rId}] FLAG_SUMMARY references unwritten flag '{flagKey}'");
                    }
                }
            }

            if (errors.Count == 0)
                Debug.Log($"[ClubStoriesChecks] PASS: {filesChecked} files, {eventsChecked} events validated with 0 errors.");
            else
                Debug.LogError($"[ClubStoriesChecks] FAIL: {errors.Count} errors across {filesChecked} files.\n" + string.Join("\n", errors.GetRange(0, Math.Min(30, errors.Count))));
        }

        static void ValidateThreshold(string tag, ClubStoryCatalog.ChoiceDef ch, int evIdx, List<string> errors)
        {
            int min = evIdx == 1 ? 10 : evIdx <= 4 ? 12 : evIdx <= 8 ? 16 : evIdx <= 12 ? 20 : 26;
            int max = evIdx == 1 ? 12 : evIdx <= 4 ? 16 : evIdx <= 8 ? 22 : evIdx <= 12 ? 28 : 34;
            if (ch.Threshold < min || ch.Threshold > max)
                errors.Add($"{tag}/C{ch.Index} Threshold {ch.Threshold} outside [{min}..{max}]");
        }

        static void ValidateOutcome(string tag, ClubStoryCatalog.OutcomeDef o, HashSet<string> writtenFlags, List<string> errors)
        {
            if (o == null) return;
            if (!string.IsNullOrEmpty(o.FlagSet)) writtenFlags.Add(o.FlagSet);

            bool hasSkillGain = false;
            foreach (var ef in o.Effects)
            {
                switch (ef.Kind)
                {
                    case "skill":
                        if (ef.Delta >= 1) hasSkillGain = true;
                        if (ef.Delta < 1 || ef.Delta > 3)
                            errors.Add($"{tag} Skill delta {ef.Delta} outside [1..3]");
                        break;
                    case "study":
                        if (ef.Delta < -2 || ef.Delta > 2)
                            errors.Add($"{tag} Study delta {ef.Delta} outside [-2..2]");
                        break;
                    case "hap":
                        if (ef.Delta < -3 || ef.Delta > 3)
                            errors.Add($"{tag} Happiness delta {ef.Delta} outside [-3..3]");
                        break;
                    case "pop":
                        if (ef.Delta < -3 || ef.Delta > 3)
                            errors.Add($"{tag} Popularity delta {ef.Delta} outside [-3..3]");
                        break;
                    case "health":
                        if (ef.Delta < -3 || ef.Delta > 3)
                            errors.Add($"{tag} Health delta {ef.Delta} outside [-3..3]");
                        break;
                    case "rel":
                        if (ef.Delta < -6 || ef.Delta > 8)
                            errors.Add($"{tag} Rel delta {ef.Delta} outside [-6..8]");
                        break;
                    case "bond":
                        if (ef.Delta < -8 || ef.Delta > 8)
                            errors.Add($"{tag} Bond delta {ef.Delta} outside [-8..8]");
                        break;
                    default:
                        errors.Add($"{tag} Unknown effect kind '{ef.Kind}'");
                        break;
                }
            }

            if (!hasSkillGain)
                errors.Add($"{tag} Outcome must grant at least +1 skill");
        }
    }
}
#endif
