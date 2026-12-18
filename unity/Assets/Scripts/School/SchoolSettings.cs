using System;

namespace ClassAndClan.School
{
    /// <summary>Only starting choices belong in the save. Empty values mean the player has not chosen yet.</summary>
    [Serializable]
    public class SchoolSettings
    {
        public const string DefaultName = "โรงเรียนก้าวใหม่";
        public string country = "";
        public string schoolName = "";
        public string affiliation = "";
        public string location = "";
        public string buildings = "";
        public string focus = "";
        public string difficulty = "";
        public string dressCode = "";
        public string DressCode => dressCode == "strict" || dressCode == "relaxed" ? dressCode : "standard";
        public string romance = "";          // on · off (ระบบความรักในวัยเรียน · "" เซฟเก่า = on)

        public string Get(string point)
        {
            switch (point)
            {
                case "country": return country;
                case "name": return schoolName;
                case "affiliation": return affiliation;
                case "location": return location;
                case "buildings": return buildings;
                case "focus": return SchoolSettingsCatalog.Find("focus").Locked ? "balanced" : focus;
                case "difficulty": return difficulty;
                case "dress": return dressCode;
                case "romance": return romance;
                case "students": return "coed";
                case "religion": return "general";
                default: return "";
            }
        }

        public void Set(string point, string value)
        {
            switch (point)
            {
                case "country": country = value; break;
                case "name": schoolName = value; break;
                case "affiliation": affiliation = value; break;
                case "location": location = value; break;
                case "buildings": buildings = value; break;
                case "focus": focus = value; break;
                case "difficulty": difficulty = value; break;
                case "dress": dressCode = value; break;
                case "romance": romance = value; break;
            }
        }

        public bool Has(string point) => !string.IsNullOrWhiteSpace(Get(point));

        // Deliberately fills only unchosen points, including when returning from the student record.
        public void FillDefaults()
        {
            foreach (var point in SchoolSettingsCatalog.Points)
                if (!point.Locked && !Has(point.Id)) Set(point.Id, point.Default);
        }

        public bool Complete
        {
            get
            {
                foreach (var point in SchoolSettingsCatalog.Points)
                    if (!point.Locked && !point.Valid(Get(point.Id))) return false;
                return true;
            }
        }

        public static SchoolSettings CreateDefault()
        {
            var settings = new SchoolSettings();
            settings.FillDefaults();
            return settings;
        }

        public SchoolSettings Normalized()
        {
            var copy = (SchoolSettings)MemberwiseClone();
            foreach (var point in SchoolSettingsCatalog.Points)
                if (point.Locked || !point.Valid(copy.Get(point.Id))) copy.Set(point.Id, point.Default);
            copy.schoolName = copy.schoolName.Trim();
            return copy;
        }
    }
}
