using System;
using System.Linq;
using ClassAndClan.Creation;
using UnityEditor;
using UnityEngine;
using C = ClassAndClan.Creation.CreationCatalog;
using R = ClassAndClan.Creation.CreationRules;

namespace ClassAndClan.EditorTools
{
    public static class PersonalityGuidanceChecks
    {
        [MenuItem("Class and Clan/Validate Personality Guides")]
        public static void Run()
        {
            var guides = C.Zodiac.Select(id => (kind: "zodiac", id))
                .Concat(C.Mbti.Select(id => (kind: "mbti", id)))
                .Concat(C.BloodTypes.Select(id => (kind: "blood", id))).ToArray();
            void Check(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException(message);
            }
            int transitions = 0;
            foreach (var previous in guides)
                foreach (var next in guides)
                {
                    var c = CharacterData.CreateDefault();
                    R.ApplyGuidance(c, previous.kind, previous.id);
                    c.traits.Clear();
                    c.traits.Add("lazy"); // Manual edits must also be replaced on confirmation.
                    R.ApplyGuidance(c, next.kind, next.id);
                    int active = (c.Zodiac != "" ? 1 : 0) + (c.mbti != "" ? 1 : 0) + (c.blood != "" ? 1 : 0);
                    Check(active == 1, "Multiple guides active after " + next.id);
                    Check(c.traits.SequenceEqual(R.GuidanceTraits(next.kind, next.id)), "Preview differs from applied traits");
                    Check(c.traits.Count >= C.MinTraits && c.traits.Count <= C.MaxTraits, "Invalid trait count for " + next.id);
                    Check(c.traits.Distinct().Count() == c.traits.Count, "Duplicate traits");
                    foreach (string trait in c.traits)
                    {
                        Check(C.AllTraits.Contains(trait), "Unknown trait: " + trait);
                        Check(R.OppositeOf(trait, c.traits) == null, "Conflicting traits: " + next.id);
                    }
                    var saved = JsonUtility.FromJson<CharacterData>(JsonUtility.ToJson(c));
                    Check(saved.Zodiac == c.Zodiac && saved.mbti == c.mbti && saved.blood == c.blood && saved.traits.SequenceEqual(c.traits),
                        "Guide did not survive serialization");
                    transitions++;
                }
            var legacy = CharacterData.CreateDefault();
            legacy.birthDay = 1; legacy.birthMonth = 1;
            R.ApplyGuidance(legacy, "blood", "A");
            Check(legacy.birthDay == 0 && legacy.birthMonth == 0 && legacy.Zodiac == "", "Legacy birthday remained active");
            string before = JsonUtility.ToJson(legacy);
            R.ApplyGuidance(legacy, "mbti", "invalid");
            Check(JsonUtility.ToJson(legacy) == before, "Invalid guide changed data");
            Debug.Log("[PersonalityGuidance] PASS: " + guides.Length + " guides, " + transitions + " replacement transitions and save round trips.");
        }
    }
}
