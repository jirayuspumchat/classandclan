using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// คนในห้องโซน 2 กับโซน 3 (docs/zone2-3-rooms.md ส่วนที่ 3.5) มาจากสิ่งที่ NPC คนนั้นกำลังทำจริงในวันนั้น (Student.doing)
    /// คนหนึ่งอยู่ได้ที่เดียวต่อเทิร์น คนที่อยู่ในห้องโซน 1 แล้วไม่มาโผล่ที่นี่
    /// </summary>
    public static partial class PlaceNpcPresence
    {
        const int MaxShown = 5, MaxPatients = 3;
        const int SaltPlace = 503, SaltRank = 607, SaltDoing = 709, SaltIll = 811;

        // รายชื่อทั้งโรงเรียนแยกตามห้อง คิดครั้งเดียวต่อเทิร์น
        static GameState s_whereState;
        static int s_whereTurn = -1, s_whereCount;
        static readonly Dictionary<string, List<Student>> s_where = new Dictionary<string, List<Student>>(StringComparer.Ordinal);
        static long s_busyStamp;
        static readonly HashSet<int> s_busy = new HashSet<int>();

        static bool Attends(GameState s, Student z)
            => z != null && z.id != (s.player?.studentId ?? -1) && string.IsNullOrEmpty(z.reserveKind) && z.grade >= 1 && z.grade <= 6;

        /// <summary>ช่วงนี้มีคนที่ไม่สบายใจหรือเครียดจัดไปพักที่ห้องพยาบาล</summary>
        public static bool Ill(GameState s, Student z)
            => (z.depressed || z.stress >= 75 || z.problem == "burned_out") && DailyJitter(s.seed, s.clock.Turn, SaltIll, z.id) % 100 < 40;

        /// <summary>นักเรียนคนนี้อยู่ที่ห้องไหนตอนพัก · null = ที่อื่น</summary>
        public static string WhereIs(GameState s, Student z)
        {
            if (s?.clock == null || !Attends(s, z)) return null;
            if (Ill(s, z)) return PlaceCatalog.PlaceInfirmary;
            switch (z.doing)
            {
                case "canteen": return PlaceCatalog.PlaceCafeteria;
                case "sport": case "clique_sports_drill": return PlaceCatalog.PlaceSports;
                case "club": case "art": return PlaceCatalog.PlaceClubZone;
                case "council": return StudentCouncilSystem.CampaignOpen(s) ? PlaceCatalog.PlaceAuditorium : PlaceCatalog.PlaceClubZone;
                case "prank": return PlaceCatalog.PlaceToilets;
                case "phone": return PlaceCatalog.PlaceCoop;
                case "with_friend":
                    // คู่เดียวกันไปที่เดียวกัน
                    int pair = Math.Min(z.id, z.friend < 0 ? z.id : z.friend);
                    int roll = DailyJitter(s.seed, s.clock.Turn, SaltPlace, pair) % 10;
                    return roll < 5 ? PlaceCatalog.PlaceCafeteria : roll < 7 ? PlaceCatalog.PlaceCoop : roll < 8 ? PlaceCatalog.PlaceToilets
                        : roll < 9 ? PlaceCatalog.PlaceAuditorium : PlaceCatalog.PlaceSports;
                default: return null;
            }
        }

        /// <summary>ทุกคนที่อยู่ห้องนี้วันนี้ (ไม่จำกัดจำนวน) ไม่รวมคนที่อยู่ในห้องโซน 1 แล้ว</summary>
        public static List<Student> Everyone(GameState s, string placeId)
        {
            var list = new List<Student>();
            if (s?.world?.students == null || s.clock == null) return list;
            if (s_whereState != s || s_whereTurn != s.clock.Turn || s_whereCount != s.world.students.Count)
            {
                s_whereState = s;
                s_whereTurn = s.clock.Turn;
                s_whereCount = s.world.students.Count;
                s_busyStamp = 0;
                s_where.Clear();
                foreach (var z in s.world.students)
                {
                    string at = WhereIs(s, z);
                    if (at == null) continue;
                    if (!s_where.TryGetValue(at, out var here)) s_where.Add(at, here = new List<Student>());
                    here.Add(z);
                }
            }
            if (!s_where.TryGetValue(placeId, out var all)) return list;
            var busy = BusyElsewhere(s);
            foreach (var z in all)
                if (!busy.Contains(z.id) && !SocialSystem.IsGraduatedOrInactive(z)) list.Add(z);
            return list;
        }

        /// <summary>คนที่หน้าห้องโซน 1 แสดงอยู่ รายชื่อขยับได้เมื่อความสัมพันธ์เปลี่ยน จึงคิดใหม่เฉพาะตอนนั้น</summary>
        static HashSet<int> BusyElsewhere(GameState s)
        {
            long stamp = 17;
            unchecked
            {
                if (s.relations != null)
                    foreach (var r in s.relations)
                        if (r != null && r.student >= 0)
                            stamp = stamp * 31 + r.student * 8L + (r.starred ? 4 : 0) + (r.known ? 2 : 0) + r.close / 5 * 1009L;
                var links = s.romance?.links;
                if (links != null) foreach (var l in links) stamp = stamp * 31 + l.studentId * 7L + (l.stage ?? "").Length * 131L + l.playerFeel / 5;
            }
            if (stamp == 0) stamp = 1;
            if (stamp == s_busyStamp) return s_busy;
            s_busy.Clear();
            foreach (string place in new[] { PlaceCatalog.PlaceClassroom, PlaceCatalog.PlaceLibrary, PlaceCatalog.PlaceLab })
                foreach (var o in GetOccupants(s, place))
                    if (o.IsStudent) s_busy.Add(o.Student.id);
            s_busyStamp = stamp;
            return s_busy;
        }

        /// <summary>คนรู้จักมาก่อน แล้วเพื่อนชั้นเดียวกัน แล้วสุ่มตามวัน</summary>
        internal static int RankHere(GameState s, Student z)
        {
            var rel = PeopleSystem.FindStudentRelation(s, z.id);
            return DailyJitter(s.seed, s.clock.Turn, SaltRank, z.id) % 60
                + (rel != null && rel.known ? 40 : 0) + (z.grade == (s.MyRoom?.grade ?? 1) ? 18 : 0) + SocialPriorityBonus(s, z);
        }

        static void BuildCommonRoom(GameState s, string placeId, List<PlaceOccupant> outList)
        {
            var teacher = CommonRoomSystem.Caretaker(s, placeId);
            if (teacher != null)
                outList.Add(MakeTeacherOccupant(s, teacher, SubjectIndexOf(teacher.subject), s.MyRoom?.homeroomTeacher == teacher.id, "game.place.doing." + placeId + ".teacher"));
            string mine = s.character?.gender == "female" ? "female" : "male";
            var here = new List<(Student z, int score)>();
            foreach (var z in Everyone(s, placeId))
            {
                // ห้องน้ำแยกชายหญิง เห็นเฉพาะคนที่ล้างมืออยู่ฝั่งเดียวกัน
                if (placeId == PlaceCatalog.PlaceToilets && z.gender != mine) continue;
                here.Add((z, RankHere(s, z)));
            }
            here.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : a.z.id.CompareTo(b.z.id));
            int take = Math.Min(placeId == PlaceCatalog.PlaceInfirmary ? MaxPatients : MaxShown, here.Count);
            for (int i = 0; i < take; i++)
            {
                var z = here[i].z;
                outList.Add(MakeStudentOccupant(s, z, false, "game.place.doing." + placeId + "." + DailyJitter(s.seed, s.clock.Turn, SaltDoing, z.id) % 3));
            }
        }
    }
}
