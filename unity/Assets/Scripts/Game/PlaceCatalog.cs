using System;
using System.Collections.Generic;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    public enum PlaceSectionKind
    {
        School,
        Outside,
    }

    public enum PlaceConditionTier
    {
        None,
        Excellent, // 75..100
        Normal,    // 50..74
        Worn,      // 25..49
        Critical,  // 0..24
    }

    public enum PlaceActionTarget
    {
        None,
        Student,
        Teacher,
        AnyPerson,
    }

    /// <summary>นิยามโซนใน Section โรงเรียน (5 โซนตามแผนระบบสถานที่)</summary>
    public sealed class PlaceZoneDef
    {
        public readonly string Id;
        public readonly PlaceSectionKind Section;
        public readonly LineIconKind Icon;
        public readonly bool Ready;

        public PlaceZoneDef(string id, PlaceSectionKind section, LineIconKind icon, bool ready)
        {
            Id = id;
            Section = section;
            Icon = icon;
            Ready = ready;
        }
    }

    /// <summary>นิยาม 1 สถานที่ที่กดเข้าไปโต้ตอบได้</summary>
    public sealed class PlaceDef
    {
        public readonly string Id;
        public readonly string ZoneId;
        public readonly PlaceSectionKind Section;
        public readonly LineIconKind Icon;
        public readonly string BuildingId;    // "" หากไม่ได้ผูกกับ World.buildings (6 อาคารหลัก)
        public readonly string AccentClass;   // คลาสสีเฉพาะของสถานที่ใน Game.uss
        public readonly PlaceActionDef[] Actions;

        public PlaceDef(
            string id,
            string zoneId,
            PlaceSectionKind section,
            LineIconKind icon,
            string buildingId,
            string accentClass,
            params PlaceActionDef[] actions)
        {
            Id = id;
            ZoneId = zoneId;
            Section = section;
            Icon = icon;
            BuildingId = buildingId ?? "";
            AccentClass = accentClass ?? "";
            Actions = actions ?? Array.Empty<PlaceActionDef>();
        }
    }

    /// <summary>นิยาม 1 กิจกรรมภายในสถานที่</summary>
    public sealed class PlaceActionDef
    {
        public readonly string Id;
        public readonly string PlaceId;
        public readonly LineIconKind Icon;
        public readonly int MainEnergyCost;
        public readonly int StudyEnergyCost;
        public readonly int MoneyCost;
        public readonly int MaxPerTurn;       // 0 = ไม่จำกัดต่อเทิร์น (ใช้รายสัปดาห์แทน)
        public readonly int MaxPerWeek;       // 0 = ไม่จำกัดรายสัปดาห์
        public readonly PlaceActionTarget Target;

        public PlaceActionDef(
            string id,
            string placeId,
            LineIconKind icon,
            int mainEnergyCost,
            int studyEnergyCost,
            int moneyCost,
            int maxPerTurn,
            int maxPerWeek = 0,
            PlaceActionTarget target = PlaceActionTarget.None)
        {
            Id = id;
            PlaceId = placeId;
            Icon = icon;
            MainEnergyCost = mainEnergyCost;
            StudyEnergyCost = studyEnergyCost;
            MoneyCost = moneyCost;
            MaxPerTurn = maxPerTurn;
            MaxPerWeek = maxPerWeek;
            Target = target;
        }
    }

    /// <summary>
    /// คลังนิยามโซน สถานที่ และกิจกรรมทั้งหมดของระบบสถานที่
    /// Phase 1.1: เปิดใช้งานเต็มรูปแบบโซน 1 (อาคารเรียน & วิชาการ 4 สถานที่) พร้อมโครงรองรับอีก 4 โซนและ Section นอกโรงเรียน
    /// </summary>
    public static class PlaceCatalog
    {
        public const string SectionSchool = "school";
        public const string SectionOutside = "outside";

        public const string ZoneAcademic = "academic";
        public const string ZoneWelfare = "welfare";
        public const string ZoneActivity = "activity";
        public const string ZoneGovernance = "governance";
        public const string ZoneHangout = "hangout";

        public const string PlaceClassroom = "classroom";
        public const string PlaceLibrary = "library";
        public const string PlaceLab = "lab";
        public const string PlaceTeachersRoom = "teachers_room";
        public const string PlaceCafeteria = "cafeteria";
        public const string PlaceCoop = "coop";
        public const string PlaceInfirmary = "infirmary";
        public const string PlaceToilets = "toilets";
        public const string PlaceSports = "sports";
        public const string PlaceClubZone = "club_zone";
        public const string PlaceAuditorium = "auditorium";

        public const string ActClassroomReview = "classroom_review";
        public const string ActClassroomNap = "classroom_nap";
        public const string ActClassroomTidy = "classroom_tidy";
        public const string ActClassroomTutor = "classroom_tutor";
        public const string ActClassroomNoteSweet = "classroom_note_sweet";
        public const string ActClassroomNoteTease = "classroom_note_tease";

        public const string ActLibraryPeerTutor = "library_peer_tutor";

        public const string ActLabPairTrain = "lab_pair_train";

        public const string ActTeachersHelp = "teachers_help";
        public const string ActTeachersConsult = "teachers_consult";
        public const string ActTeachersClinic = "teachers_clinic";
        public const string ActTeachersExamHint = "teachers_exam_hint";
        public const string ActTeachersFollowup = "teachers_followup";

        public static readonly PlaceZoneDef[] Zones =
        {
            new PlaceZoneDef(ZoneAcademic, PlaceSectionKind.School, LineIconKind.PlaceClassroom, true),
            new PlaceZoneDef(ZoneWelfare, PlaceSectionKind.School, LineIconKind.Utensils, false),
            new PlaceZoneDef(ZoneActivity, PlaceSectionKind.School, LineIconKind.Trophy, false),
            new PlaceZoneDef(ZoneGovernance, PlaceSectionKind.School, LineIconKind.Scale, false),
            new PlaceZoneDef(ZoneHangout, PlaceSectionKind.School, LineIconKind.Sprout, false),
        };

        public static readonly PlaceDef[] Places =
        {
            // ---------- โซน 1: อาคารเรียน & วิชาการ (Phase 1.1 + Phase 1.2) ----------
            new PlaceDef(
                PlaceClassroom,
                ZoneAcademic,
                PlaceSectionKind.School,
                LineIconKind.PlaceClassroom,
                "classroom",
                "pl-accent-classroom",
                new PlaceActionDef(ActClassroomReview, PlaceClassroom, LineIconKind.Book, 4, 2, 0, 1),
                new PlaceActionDef(ActClassroomNap, PlaceClassroom, LineIconKind.Moon, 0, 0, 0, 1),
                new PlaceActionDef(ActClassroomTidy, PlaceClassroom, LineIconKind.Check, 3, 0, 0, 1),
                new PlaceActionDef(ActClassroomTutor, PlaceClassroom, LineIconKind.Users, GameCatalog.RoomTutorMainEnergyCost, GameCatalog.RoomTutorStudyEnergyCost, 0, 1, 0, PlaceActionTarget.Student),
                new PlaceActionDef(ActClassroomNoteSweet, PlaceClassroom, LineIconKind.Heart, 3, 0, 0, 1, 0, PlaceActionTarget.Student),
                new PlaceActionDef(ActClassroomNoteTease, PlaceClassroom, LineIconKind.Chat, 3, 0, 0, 1, 0, PlaceActionTarget.Student)
            ),
            new PlaceDef(
                PlaceLibrary,
                ZoneAcademic,
                PlaceSectionKind.School,
                LineIconKind.PlaceLibrary,
                "library",
                "pl-accent-library",
                // อ่านหนังสือ ยืมคืน ที่นั่ง และอาสา อยู่ใน LibrarySystem
                new PlaceActionDef(ActLibraryPeerTutor, PlaceLibrary, LineIconKind.Users, GameCatalog.RoomTutorMainEnergyCost, GameCatalog.RoomTutorStudyEnergyCost, 0, 1, 0, PlaceActionTarget.Student)
            ),
            new PlaceDef(
                PlaceLab,
                ZoneAcademic,
                PlaceSectionKind.School,
                LineIconKind.PlaceLab,
                "",
                "pl-accent-lab",
                new PlaceActionDef(ActLabPairTrain, PlaceLab, LineIconKind.Trophy, 6, 2, 0, 1, 0, PlaceActionTarget.AnyPerson)
            ),
            new PlaceDef(
                PlaceTeachersRoom,
                ZoneAcademic,
                PlaceSectionKind.School,
                LineIconKind.PlaceTeachersRoom,
                "",
                "pl-accent-teachers",
                new PlaceActionDef(ActTeachersHelp, PlaceTeachersRoom, LineIconKind.Briefcase, 6, 0, 0, 1, 0, PlaceActionTarget.Teacher),
                new PlaceActionDef(ActTeachersConsult, PlaceTeachersRoom, LineIconKind.Chat, 4, 1, 0, 1, 0, PlaceActionTarget.Teacher),
                new PlaceActionDef(ActTeachersClinic, PlaceTeachersRoom, LineIconKind.Book, GameCatalog.TeacherClinicMainCost, GameCatalog.TeacherClinicStudyCost, 0, 2, 0, PlaceActionTarget.Teacher),
                new PlaceActionDef(ActTeachersExamHint, PlaceTeachersRoom, LineIconKind.Info, 4, 0, 0, 3, 0, PlaceActionTarget.Teacher),
                new PlaceActionDef(ActTeachersFollowup, PlaceTeachersRoom, LineIconKind.ExamPaper, 4, 1, 0, 1, 1, PlaceActionTarget.Teacher)
            ),
        };

        static readonly Dictionary<string, PlaceDef> PlaceMap = BuildPlaceMap();
        static readonly Dictionary<string, PlaceActionDef> ActionMap = BuildActionMap();

        static Dictionary<string, PlaceDef> BuildPlaceMap()
        {
            var map = new Dictionary<string, PlaceDef>(StringComparer.Ordinal);
            foreach (var p in Places) map[p.Id] = p;
            return map;
        }

        static Dictionary<string, PlaceActionDef> BuildActionMap()
        {
            var map = new Dictionary<string, PlaceActionDef>(StringComparer.Ordinal);
            foreach (var p in Places)
                foreach (var a in p.Actions)
                    map[a.Id] = a;
            return map;
        }

        public static PlaceDef FindPlace(string id) =>
            !string.IsNullOrEmpty(id) && PlaceMap.TryGetValue(id, out var def) ? def : null;

        public static PlaceActionDef FindAction(string id) =>
            !string.IsNullOrEmpty(id) && ActionMap.TryGetValue(id, out var def) ? def : null;

        public static List<PlaceDef> PlacesInZone(string zoneId)
        {
            var list = new List<PlaceDef>();
            foreach (var p in Places)
                if (p.ZoneId == zoneId) list.Add(p);
            return list;
        }

        public static PlaceConditionTier TierOf(int condition)
        {
            if (condition < 0) return PlaceConditionTier.None;
            if (condition >= 75) return PlaceConditionTier.Excellent;
            if (condition >= 50) return PlaceConditionTier.Normal;
            if (condition >= 25) return PlaceConditionTier.Worn;
            return PlaceConditionTier.Critical;
        }

        /// <summary>ตัวคูณผลลัพธ์ตามระดับสภาพอาคาร: ยอดเยี่ยม 1.20 · ปกติ 1.00 · ทรุดโทรม 0.80 · วิกฤต 0.65</summary>
        public static float ConditionMultiplier(PlaceConditionTier tier)
        {
            switch (tier)
            {
                case PlaceConditionTier.Excellent: return 1.20f;
                case PlaceConditionTier.Worn: return 0.80f;
                case PlaceConditionTier.Critical: return 0.65f;
                default: return 1.00f;
            }
        }
    }
}
