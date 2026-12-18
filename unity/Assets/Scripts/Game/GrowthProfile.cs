using System;
using System.Collections.Generic;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    // One source of truth for both the player (their Student seat) and NPCs.
    [Serializable]
    public class GrowthProfile
    {
        public int seed, timing, month;
        public float peakMonth, duration, heightPotential, naturalBuild, sensitivity;
        public float startHeight, startFullness, startShoulders, startProgress;
        public BodyMeasurements current;
        public PersonalityProfile personality;
        public int samples, sports;
        public float recoverySum;
        public List<GrowthSnapshot> history = new List<GrowthSnapshot>();
    }

    // Retain the original portrait inputs plus a value copy of the chosen outfit.
    // Pre-wardrobe snapshots still use their original group and study values.
    [Serializable]
    public struct GrowthSnapshot
    {
        public int grade, week, group, study;
        public float heightCm, weightKg, fullness, shoulders, maturity;
        public NpcOutfit outfit;
    }

    [Serializable]
    public class PlayerYearLook
    {
        public int grade;
        public string hair, hairColor, eyeColor, lipColor, head, glasses, neck, ears, shirt, sweater;
        public Looks looks, hairTune, itemTune;
        public StringMap itemColors;

        public CharacterData Portrait(string gender)
        {
            var portrait = new CharacterData
            {
                grade = grade, gender = gender, hair = hair, hairColor = hairColor,
                eyeColor = eyeColor, lipColor = lipColor, head = head, glasses = glasses,
                neck = neck, ears = ears, shirt = shirt, looks = looks.Clone(),
                hairTune = hairTune?.Clone() ?? new Looks(), itemTune = itemTune?.Clone() ?? new Looks(),
                itemColors = itemColors?.Clone() ?? new StringMap()
            };
            portrait.SetItem("sweater", sweater);
            return portrait;
        }

        public static PlayerYearLook Capture(CharacterData c) => new PlayerYearLook
        {
            grade = c.grade, hair = c.hair, hairColor = c.hairColor, eyeColor = c.eyeColor,
            lipColor = c.lipColor, head = c.head, glasses = c.glasses, neck = c.neck,
            ears = c.ears, shirt = c.shirt, sweater = c.Outerwear, looks = c.looks.Clone(),
            hairTune = c.hairTune?.Clone(), itemTune = c.itemTune?.Clone(),
            itemColors = c.itemColors?.Clone() ?? new StringMap()
        };
    }
}
