using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClassAndClan.Localization;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// แคตตาล็อก 90 ชุมนุมเต็มสเกล (8 กลุ่มสาระหลัก 75 ชุมนุม + วิชาเสริมเฉพาะสาย ม.4–6 อีก 15 ชุมนุม)
    /// อ่านข้อมูลจาก Resources/Data/Clubs/clubs.txt
    /// </summary>
    public static class ClubCatalog
    {
        public const string CentralClubId = "so_volunteer"; // ชุมนุมกลางรองรับเมื่อหมดเวลา/ลงไม่ทัน

        public const string CatThai = "thai";
        public const string CatMath = "math";
        public const string CatScience = "science";
        public const string CatSocial = "social";
        public const string CatEnglish = "english";
        public const string CatHealth = "health";
        public const string CatArts = "arts";
        public const string CatCareer = "career";
        public const string CatHsElective = "hs_elective";

        public static readonly string[] Categories =
        {
            CatThai, CatMath, CatScience, CatSocial, CatEnglish,
            CatHealth, CatArts, CatCareer, CatHsElective
        };

        public const string BandLower = "lower"; // ม.1-3
        public const string BandAll = "all";     // ม.1-6
        public const string BandUpper = "upper"; // ม.4-6

        public const string AccessAudition = "audition";
        public const string AccessFastFill = "fast_fill";
        public const string AccessNormal = "normal";
        public const string AccessOverflow = "overflow";

        public sealed class ClubDef
        {
            public string Id;
            public string Category;
            public string GradeBand;
            public string TrackAffinity;
            public int BaseCapacity;
            public string AccessKind;
            public string ActivityKind;
            public string SkillHook;
            public bool HasAirCon;
            public int Popularity;
            public string NameTh;
            public string NameEn;
            public string DescTh;
            public string DescEn;

            public string LocalizedName => Localized(true);
            public string LocalizedDesc => Localized(false);

            string Localized(bool name)
            {
                string code = Loc.Current;
                string th = name ? NameTh : DescTh;
                string en = name ? NameEn : DescEn;
                if (code == "th") return th;
                // id, zh-TW, fil อ่านจาก clubs_{code}.txt ถ้าไม่มีแถวนั้น ใช้ภาษาอังกฤษแทน
                if (code != "en" && TryTranslation(code, Id, out var tr))
                {
                    string v = name ? tr.name : tr.desc;
                    if (!string.IsNullOrEmpty(v)) return v;
                }
                return string.IsNullOrEmpty(en) ? th : en;
            }

            public int SubjectIndex => Array.IndexOf(GameCatalog.Subjects, Category);

            public bool AllowsGrade(int grade)
            {
                if (GradeBand == BandLower) return grade >= 1 && grade <= 3;
                if (GradeBand == BandUpper) return grade >= 4 && grade <= GameCatalog.Grades;
                return grade >= 1 && grade <= GameCatalog.Grades;
            }

            public bool MatchesTrack(string trackId)
            {
                if (string.IsNullOrEmpty(TrackAffinity) || TrackAffinity == "all") return true;
                return CurriculumCatalog.TrackMatchesUnit(TrackAffinity, trackId);
            }
        }

        static List<ClubDef> _clubs;
        static readonly Dictionary<string, ClubDef> _byId = new Dictionary<string, ClubDef>();

        static readonly Dictionary<string, Dictionary<string, (string name, string desc)>> _translations =
            new Dictionary<string, Dictionary<string, (string name, string desc)>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _clubs = null;
            _byId.Clear();
            _translations.Clear();
        }

        /// <summary>อ่านคำแปลชื่อและคำอธิบายชุมนุม: Resources/Data/Clubs/clubs_{code}.txt รูปแบบ id|name|desc</summary>
        public static void LoadTranslationFromText(string code, string text)
        {
            var map = new Dictionary<string, (string name, string desc)>();
            if (!string.IsNullOrEmpty(text))
            {
                foreach (string raw in text.Replace("\r", "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                    var p = line.Split('|');
                    if (p.Length < 3 || string.IsNullOrEmpty(p[0].Trim())) continue;
                    map[p[0].Trim()] = (p[1].Trim(), p[2].Trim());
                }
            }
            _translations[code] = map;
        }

        static bool TryTranslation(string code, string id, out (string name, string desc) tr)
        {
            tr = default;
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(id)) return false;
            if (!_translations.TryGetValue(code, out var map))
            {
                var asset = Resources.Load<TextAsset>("Data/Clubs/clubs_" + code);
                LoadTranslationFromText(code, asset != null ? asset.text : "");
                map = _translations[code];
            }
            return map.TryGetValue(id, out tr);
        }

        public static void LoadFromText(string text)
        {
            var list = new List<ClubDef>();
            _byId.Clear();
            if (string.IsNullOrEmpty(text))
            {
                _clubs = list;
                return;
            }
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var p = line.Split('|');
                if (p.Length < 14) continue;
                var c = new ClubDef
                {
                    Id = p[0].Trim(),
                    Category = p[1].Trim(),
                    GradeBand = p[2].Trim(),
                    TrackAffinity = p[3].Trim(),
                    BaseCapacity = Math.Max(15, ParseInt(p[4], 40)),
                    AccessKind = p[5].Trim(),
                    ActivityKind = p[6].Trim(),
                    SkillHook = p[7].Trim(),
                    HasAirCon = ParseInt(p[8], 0) != 0,
                    Popularity = Math.Max(1, Math.Min(5, ParseInt(p[9], 3))),
                    NameTh = p[10].Trim(),
                    NameEn = p[11].Trim(),
                    DescTh = p[12].Trim(),
                    DescEn = p[13].Trim(),
                };
                if (string.IsNullOrEmpty(c.Id) || _byId.ContainsKey(c.Id)) continue;
                list.Add(c);
                _byId[c.Id] = c;
            }
            _clubs = list;
        }

        public static List<ClubDef> All
        {
            get
            {
                if (_clubs == null)
                {
                    var asset = Resources.Load<TextAsset>("Data/Clubs/clubs");
                    LoadFromText(asset != null ? asset.text : "");
                }
                return _clubs;
            }
        }

        public static ClubDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var _ = All;
            return _byId.TryGetValue(id, out var c) ? c : null;
        }

        public static ClubDef CentralClub => Find(CentralClubId) ?? (All.Count > 0 ? All[0] : null);

        public static List<ClubDef> EligibleForGrade(int grade) =>
            All.Where(c => c.AllowsGrade(grade)).ToList();

        public static string DisplayName(string clubId)
        {
            var c = Find(clubId);
            if (c != null) return c.LocalizedName;
            if (!string.IsNullOrEmpty(clubId))
            {
                string legacy = Loc.Get("cc.activity." + clubId);
                if (!string.IsNullOrEmpty(legacy) && legacy != "cc.activity." + clubId) return legacy;
            }
            return Loc.Get("game.club.none");
        }

        public static string CategoryLabel(string category)
        {
            if (category == CatHsElective) return Loc.Get("game.club.cat.hs_elective");
            int idx = Array.IndexOf(GameCatalog.Subjects, category);
            if (idx >= 0) return Loc.Get("game.subject." + category);
            return Loc.Get("game.club.cat.all");
        }

        public static int TotalBaseCapacity() => All.Sum(c => c.BaseCapacity);

        static int ParseInt(string s, int fallback) =>
            int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }
}
