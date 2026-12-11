using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClassAndClan.Localization;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// แคตตาล็อกหลักสูตร ม.1–ม.6 (พื้นฐาน 8 วิชา + วิชาเพิ่มเติมตามสาย ม.ปลาย 7 สาย)
    /// อ่านหน่วยการเรียนรู้รายสัปดาห์จาก Resources/Data/Curriculum/curriculum_units.txt
    /// และคำนวณหน่วยกิตพลวัตตามชั้นปี/สายการเรียน
    /// </summary>
    public static class CurriculumCatalog
    {
        // สายการเรียน: ม.ต้นใช้ regular / ep / stem · ม.ปลายแยก 7 สาย (รวมภาษาที่สามของศิลป์-ภาษา)
        public const string TrackRegular = "regular";
        public const string TrackEp = "ep";
        public const string TrackStem = "stem";

        public const string TrackGifted = "gifted";
        public const string TrackEpHs = "ep_hs";
        public const string TrackSciMath = "sci_math";
        public const string TrackArtsMath = "arts_math";
        public const string TrackArtsLangZh = "arts_lang_zh";
        public const string TrackArtsLangJa = "arts_lang_ja";
        public const string TrackArtsLangFr = "arts_lang_fr";
        public const string TrackArtsSocial = "arts_social";
        public const string TrackArtsGeneral = "arts_general";

        public static readonly string[] HighSchoolTracks =
        {
            TrackGifted, TrackEpHs, TrackSciMath, TrackArtsMath,
            TrackArtsLangZh, TrackArtsLangJa, TrackArtsLangFr,
            TrackArtsSocial, TrackArtsGeneral
        };

        public sealed class UnitDef
        {
            public string Id;
            public int Grade;          // 1..6
            public int Term;           // 1..2
            public int SubjectIndex;   // 0..7 ตาม GameCatalog.Subjects
            public string Track;       // "all" หรือรหัสสาย (gifted, ep_hs, sci_math, arts_math, arts_lang_zh/ja/fr, arts_social, arts_general)
            public int FromWeek;       // 1..20
            public int ToWeek;         // 1..20
            public int Difficulty;     // 1..3
            public string WorkFlags;   // คั่นด้วยจุลภาค เช่น homework,quiz,project,group,practical
            public string SkillHook;   // speech / leadership / sports / arts / cunning หรือ ""
            public string TitleTh;
            public string TitleEn;
            public string TopicsTh;
            public string TopicsEn;
            public string ParallelTh;
            public string ParallelEn;

            public bool HasWork(string flag) =>
                !string.IsNullOrEmpty(WorkFlags) && WorkFlags.IndexOf(flag, StringComparison.OrdinalIgnoreCase) >= 0;

            public bool IsGroupWork => HasWork("group");
            public bool IsProjectUnit => HasWork("project") || HasWork("group") || HasWork("practical");

            public string LocalizedTitle => Loc.Current == "th" || string.IsNullOrEmpty(TitleEn) ? TitleTh : TitleEn;
            public string LocalizedTopics => Loc.Current == "th" || string.IsNullOrEmpty(TopicsEn) ? TopicsTh : TopicsEn;
            public string LocalizedParallel => Loc.Current == "th" || string.IsNullOrEmpty(ParallelEn) ? ParallelTh : ParallelEn;
        }

        static List<UnitDef> _units;
        static readonly Dictionary<string, UnitDef> _byId = new Dictionary<string, UnitDef>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _units = null;
            _byId.Clear();
        }

        public static void LoadFromText(string text)
        {
            var list = new List<UnitDef>();
            _byId.Clear();
            if (string.IsNullOrEmpty(text))
            {
                _units = list;
                return;
            }
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var p = line.Split('|');
                if (p.Length < 12) continue;
                int subj = Array.IndexOf(GameCatalog.Subjects, p[3].Trim());
                if (subj < 0) continue;
                var u = new UnitDef
                {
                    Id = p[0].Trim(),
                    Grade = ParseInt(p[1], 1),
                    Term = ParseInt(p[2], 1),
                    SubjectIndex = subj,
                    Track = p[4].Trim(),
                    FromWeek = ParseInt(p[5], 1),
                    ToWeek = ParseInt(p[6], 1),
                    Difficulty = Math.Max(1, Math.Min(3, ParseInt(p[7], 2))),
                    WorkFlags = p[8].Trim(),
                    SkillHook = p[9].Trim(),
                    TitleTh = p[10].Trim(),
                    TitleEn = p[11].Trim(),
                    TopicsTh = p.Length > 12 ? p[12].Trim() : "",
                    TopicsEn = p.Length > 13 ? p[13].Trim() : "",
                    ParallelTh = p.Length > 14 ? p[14].Trim() : "",
                    ParallelEn = p.Length > 15 ? p[15].Trim() : "",
                };
                list.Add(u);
                _byId[u.Id] = u;
            }
            _units = list;
        }

        public static List<UnitDef> AllUnits
        {
            get
            {
                if (_units == null)
                {
                    var asset = Resources.Load<TextAsset>("Data/Curriculum/curriculum_units");
                    LoadFromText(asset != null ? asset.text : "");
                }
                return _units;
            }
        }

        public static UnitDef FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var _ = AllUnits;
            return _byId.TryGetValue(id, out var u) ? u : null;
        }

        // ---------- แผนที่ห้องเรียนกับสายการเรียน ----------

        public static string DefaultTrackForRoom(int grade, int roomNumber)
        {
            if (grade <= 3)
            {
                if (roomNumber == GameCatalog.StemRoom) return TrackStem;
                if (roomNumber == GameCatalog.EpRoom) return TrackEp;
                return TrackRegular;
            }
            // ม.4–ม.6 (15 ห้อง: 15=Gifted, 14=EP, 1-5=วิทย์-คณิต, 6-8=ศิลป์-คำนวณ, 9=จีน, 10=ญี่ปุ่น, 11=ฝรั่งเศส, 12=ศิลป์-สังคม, 13=ศิลป์-ทั่วไป)
            if (roomNumber == GameCatalog.StemRoom) return TrackGifted;
            if (roomNumber == GameCatalog.EpRoom) return TrackEpHs;
            if (roomNumber >= 1 && roomNumber <= 5) return TrackSciMath;
            if (roomNumber >= 6 && roomNumber <= 8) return TrackArtsMath;
            if (roomNumber == 9) return TrackArtsLangZh;
            if (roomNumber == 10) return TrackArtsLangJa;
            if (roomNumber == 11) return TrackArtsLangFr;
            if (roomNumber == 12) return TrackArtsSocial;
            return TrackArtsGeneral;
        }

        public static int[] RoomsForHighSchoolTrack(string trackId)
        {
            switch (trackId)
            {
                case TrackGifted: return new[] { 15 };
                case TrackEpHs: return new[] { 14 };
                case TrackSciMath: return new[] { 1, 2, 3, 4, 5 };
                case TrackArtsMath: return new[] { 6, 7, 8 };
                case TrackArtsLangZh: return new[] { 9 };
                case TrackArtsLangJa: return new[] { 10 };
                case TrackArtsLangFr: return new[] { 11 };
                case TrackArtsSocial: return new[] { 12 };
                default: return new[] { 13 };
            }
        }

        public static string EffectiveTrack(GameState state)
        {
            var room = state?.MyRoom;
            int grade = room != null ? room.grade : (state?.character?.grade ?? 1);
            if (!string.IsNullOrEmpty(state?.study?.trackId))
            {
                bool hsTrack = HighSchoolTracks.Contains(state.study.trackId);
                if ((grade >= 4 && hsTrack) || (grade <= 3 && !hsTrack))
                    return state.study.trackId;
            }
            return DefaultTrackForRoom(grade, room?.number ?? 1);
        }

        public static bool IsArtsLang(string trackId) =>
            trackId == TrackArtsLangZh || trackId == TrackArtsLangJa || trackId == TrackArtsLangFr;

        public static bool IsScienceTrack(string trackId) =>
            trackId == TrackSciMath || trackId == TrackGifted || trackId == TrackEpHs;

        // ---------- หน่วยกิตพลวัต (คูณ 2 เพื่อเก็บเป็นจำนวนเต็ม: 3 = 1.5 นก., 9 = 4.5 นก.) ----------

        public static int HalfCreditsOf(int grade, string trackId, int subjectIndex)
        {
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length) return 2;
            string t = string.IsNullOrEmpty(trackId) ? TrackRegular : trackId;

            if (grade <= 3)
            {
                // ม.1–ม.3 อิง docs/curriculum/README.md ส่วนที่ 6:
                // ไทย 1.5, คณิต 1.5 (STEM 2.0), วิทย์ 1.5 (STEM 2.0), สังคม 2.0, อังกฤษ 1.5 (EP 2.5), พละ/ศิลปะ/การงาน 1.0
                switch (subjectIndex)
                {
                    case 0: return 3;                                   // thai 1.5
                    case 1: return t == TrackStem ? 4 : 3;              // math 1.5 / STEM 2.0
                    case 2: return t == TrackStem ? 4 : 3;              // science 1.5 / STEM 2.0
                    case 3: return 4;                                   // social 2.0
                    case 4: return t == TrackEp ? 5 : 3;                // english 1.5 / EP 2.5
                    case 5: return 2;                                   // health 1.0
                    case 6: return 2;                                   // arts 1.0
                    case 7: return 2;                                   // career 1.0
                    default: return 2;
                }
            }

            // ม.4–ม.6 อิง docs/curriculum/README.md ส่วนที่ 6 เต็มรูปแบบ
            switch (subjectIndex)
            {
                case 0: return 2;                                       // thai 1.0
                case 1:                                                 // math
                    if (IsScienceTrack(t)) return 6;                    // 3.0 นก.
                    if (t == TrackArtsMath) return 4;                   // 2.0 นก.
                    return 2;                                           // 1.0 นก.
                case 2:                                                 // science
                    if (IsScienceTrack(t)) return 9;                    // 4.5 นก. (ฟิสิกส์+เคมี+ชีวะ+พื้นฐาน)
                    return 3;                                           // 1.5 นก.
                case 3:                                                 // social
                    if (t == TrackArtsSocial) return 5;                 // 2.5 นก.
                    if (t == TrackArtsGeneral) return 3;                // 1.5 นก.
                    return 2;                                           // 1.0 นก.
                case 4:                                                 // english / foreign lang
                    if (IsArtsLang(t)) return 7;                        // 3.5 นก. (อังกฤษเพิ่มเติม + ภาษาที่สาม)
                    if (t == TrackArtsMath || t == TrackEpHs) return 4; // 2.0 นก.
                    return 2;                                           // 1.0 นก.
                case 5: return 2;                                       // health 1.0
                case 6: return t == TrackArtsGeneral ? 3 : 1;           // arts 1.5 / 0.5
                case 7: return t == TrackArtsGeneral ? 3 : 1;           // career 1.5 / 0.5
                default: return 2;
            }
        }

        public static int[] AllHalfCredits(int grade, string trackId)
        {
            var arr = new int[GameCatalog.Subjects.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = HalfCreditsOf(grade, trackId, i);
            return arr;
        }

        public static int TotalHalfCredits(int grade, string trackId)
        {
            int sum = 0;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++) sum += HalfCreditsOf(grade, trackId, i);
            return sum;
        }

        public static int CreditWeightPercent(int grade, string trackId, int subjectIndex)
        {
            int total = Math.Max(1, TotalHalfCredits(grade, trackId));
            return (int)Math.Round(HalfCreditsOf(grade, trackId, subjectIndex) * 100.0 / total, MidpointRounding.AwayFromZero);
        }

        public static string FormatHalfCredits(int hc) =>
            (hc / 2).ToString(CultureInfo.InvariantCulture) + "." + (hc % 2 == 0 ? "0" : "5");

        public static string DisplaySubjectName(int grade, string trackId, int subjectIndex)
        {
            if (subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length) return "";
            if (grade >= 4 && subjectIndex == 4 && IsArtsLang(trackId))
                return Loc.Get("game.subject.foreign_lang");
            return Loc.Get("game.subject." + GameCatalog.Subjects[subjectIndex]);
        }

        // ---------- ค้นหาหน่วยการเรียนรู้รายสัปดาห์ ----------

        public static bool TrackMatchesUnit(string unitTrack, string playerTrack)
        {
            if (string.IsNullOrEmpty(unitTrack) || unitTrack == "all") return true;
            if (unitTrack == playerTrack) return true;
            if (unitTrack == "sci_group" && IsScienceTrack(playerTrack)) return true;
            if (unitTrack == "arts_lang" && IsArtsLang(playerTrack)) return true;
            return false;
        }

        public static List<UnitDef> TermCoreUnits(int grade, int term, int subjectIndex)
        {
            int g = Math.Max(1, Math.Min(6, grade));
            int tm = term == 2 ? 2 : 1;
            return AllUnits
                .Where(u => u.Grade == g && u.Term == tm && u.SubjectIndex == subjectIndex && u.Track == "all")
                .OrderBy(u => u.FromWeek)
                .ToList();
        }

        public static List<UnitDef> TermElectiveUnits(int grade, int term, string trackId, int subjectIndex)
        {
            int g = Math.Max(1, Math.Min(6, grade));
            int tm = term == 2 ? 2 : 1;
            if (g < 4) return new List<UnitDef>();
            return AllUnits
                .Where(u => u.Grade == g && u.Term == tm && u.SubjectIndex == subjectIndex &&
                            u.Track != "all" && TrackMatchesUnit(u.Track, trackId))
                .OrderBy(u => u.FromWeek)
                .ToList();
        }

        public static List<UnitDef> TermUnitsForSubject(int grade, int term, string trackId, int subjectIndex)
        {
            var list = TermCoreUnits(grade, term, subjectIndex);
            var elec = TermElectiveUnits(grade, term, trackId, subjectIndex);
            if (elec.Count > 0) list.AddRange(elec);
            return list;
        }

        public static UnitDef CurrentCoreUnit(int grade, int term, int subjectIndex, int weekInTerm)
        {
            var units = TermCoreUnits(grade, term, subjectIndex);
            if (units.Count == 0) return null;
            var exact = units.FirstOrDefault(u => weekInTerm >= u.FromWeek && weekInTerm <= u.ToWeek);
            if (exact != null) return exact;
            // สัปดาห์ทบทวน/สอบ (W9, W10, W19, W20): คืนหน่วยล่าสุดก่อนหน้า
            return units.LastOrDefault(u => u.ToWeek <= weekInTerm) ?? units[0];
        }

        public static UnitDef NextUpcomingUnit(int grade, int term, int subjectIndex, int weekInTerm)
        {
            var units = TermCoreUnits(grade, term, subjectIndex);
            return units.FirstOrDefault(u => u.FromWeek > weekInTerm && u.FromWeek != 9 && u.FromWeek != 10 && u.FromWeek != 19 && u.FromWeek != 20);
        }

        public static List<UnitDef> CurrentElectiveUnits(int grade, int term, string trackId, int subjectIndex, int weekInTerm)
        {
            return TermElectiveUnits(grade, term, trackId, subjectIndex)
                .Where(u => weekInTerm >= u.FromWeek && weekInTerm <= u.ToWeek)
                .ToList();
        }

        public static int EffectiveDifficulty(int grade, int term, string trackId, int subjectIndex, int weekInTerm)
        {
            var core = CurrentCoreUnit(grade, term, subjectIndex, weekInTerm);
            int diff = core?.Difficulty ?? 2;
            var elec = CurrentElectiveUnits(grade, term, trackId, subjectIndex, weekInTerm);
            if (elec.Count > 0)
            {
                int maxE = elec.Max(e => e.Difficulty);
                if (maxE > diff) diff = maxE;
            }
            return Math.Max(1, Math.Min(3, diff));
        }

        static int ParseInt(string s, int fallback) =>
            int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }
}
