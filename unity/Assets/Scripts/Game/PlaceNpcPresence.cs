using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ข้อมูล NPC (นักเรียนหรือครู) 1 คนที่ปรากฏตัวอยู่ในสถานที่ ณ เทิร์นปัจจุบัน
    /// </summary>
    public sealed class PlaceOccupant
    {
        public readonly Student Student;
        public readonly Teacher Teacher;
        public readonly int SubjectIndex;      // 0..7 สำหรับครูประจำวิชา · -1 หากไม่ใช่
        public readonly bool IsHomeroom;
        public readonly bool IsSeatmate;
        public readonly bool IsStarred;
        public readonly bool IsRomantic;       // แฟน / คนคุย / คนที่แอบชอบ
        public readonly bool IsCloseFriend;
        public readonly string DoingKey;       // คีย์ข้อความสั้นบอกว่ากำลังทำอะไรอยู่ที่นี่

        public bool IsTeacher => Teacher != null;
        public bool IsStudent => Student != null;
        public int Id => IsTeacher ? Teacher.id : (Student != null ? Student.id : -1);
        public string Key => IsTeacher ? ("t:" + Teacher.id) : ("s:" + (Student != null ? Student.id : -1));

        public PlaceOccupant(
            Student student,
            Teacher teacher,
            int subjectIndex,
            bool isHomeroom,
            bool isSeatmate,
            bool isStarred,
            bool isRomantic,
            bool isCloseFriend,
            string doingKey)
        {
            Student = student;
            Teacher = teacher;
            SubjectIndex = subjectIndex;
            IsHomeroom = isHomeroom;
            IsSeatmate = isSeatmate;
            IsStarred = isStarred;
            IsRomantic = isRomantic;
            IsCloseFriend = isCloseFriend;
            DoingKey = doingKey ?? "";
        }
    }

    /// <summary>
    /// คำนวณรายชื่อ NPC ประจำแต่ละสถานที่ในโซน 1 แบบ Deterministic ตาม (seed + turn + placeId)
    /// รีเฟรชหน้าซ้ำในเทิร์นเดิมจะได้คนชุดเดิมเสมอ และหมุนเวียนตามธรรมชาติเมื่อขึ้นวันใหม่
    /// </summary>
    public static partial class PlaceNpcPresence
    {
        public static List<PlaceOccupant> GetOccupants(GameState state, string placeId)
        {
            var list = new List<PlaceOccupant>();
            if (state?.world == null || string.IsNullOrEmpty(placeId)) return list;

            switch (placeId)
            {
                case PlaceCatalog.PlaceClassroom:
                    BuildClassroom(state, list);
                    break;
                case PlaceCatalog.PlaceLibrary:
                    BuildLibrary(state, list);
                    break;
                case PlaceCatalog.PlaceLab:
                    BuildLab(state, list);
                    break;
                case PlaceCatalog.PlaceTeachersRoom:
                    BuildTeachersRoom(state, list);
                    break;
                default:
                    if (CommonRoomSystem.IsCommon(placeId)) BuildCommonRoom(state, placeId, list);
                    break;
            }
            return list;
        }

        // ================= 1. ห้องเรียนของเรา =================
        // จำนวนคนและสิ่งที่ทำใช้กติกาเดียวกับห้องอื่นอีก 89 ห้อง (SchoolRoomsSystem) ต่างกันแค่เพื่อนข้างโต๊ะอยู่ในรายชื่อเสมอ
        static void BuildClassroom(GameState state, List<PlaceOccupant> outList)
        {
            var students = state.world.students;
            if (students == null || students.Count == 0) return;

            int myRoomIdx = state.world.playerRoom;
            int turn = state.clock != null ? state.clock.Turn : 0;
            var seatmate = StudyPlan.SeatmateStudent(state);
            int seatmateId = seatmate != null ? seatmate.id : -1;

            // นิสัยห้องและของประจำห้องต้องพร้อมก่อน จำนวนคนจะได้ไม่เปลี่ยนกลางเทิร์น
            SchoolRoomsSystem.EnsureAll(state);
            var inv = SchoolRoomsSystem.Get(state, myRoomIdx);

            var candidates = new List<(Student s, int score)>();
            foreach (var s in SchoolRoomsSystem.Students(state, myRoomIdx))
            {
                int score = DailyJitter(state.seed, turn, 101, s.id) % 45;
                if (s.id == seatmateId) score += 90;
                else if (SchoolRoomsSystem.IsAway(s)) score -= SchoolRoomsSystem.AwayPenalty;
                score += SocialPriorityBonus(state, s);
                candidates.Add((s, score));
            }

            candidates.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : a.s.id.CompareTo(b.s.id));
            int take = Math.Min(SchoolRoomsSystem.PresentCount(state, myRoomIdx), candidates.Count);
            int mateAt = candidates.FindIndex(c => c.s.id == seatmateId);
            if (mateAt >= take && take > 0) candidates[take - 1] = candidates[mateAt];
            for (int i = 0; i < take; i++)
            {
                var s = candidates[i].s;
                outList.Add(MakeStudentOccupant(state, s, s.id == seatmateId,
                    "game.rooms.doing." + SchoolRoomsSystem.ActivityOf(state, s, inv)));
            }
        }

        // ================= 2. ห้องสมุดกลาง =================
        static void BuildLibrary(GameState state, List<PlaceOccupant> outList)
        {
            var students = state.world.students;
            if (students == null || students.Count == 0) return;

            int myId = state.player != null ? state.player.studentId : -1;
            var myRoom = PlaceSystem.SafeMyRoom(state);
            int myGrade = myRoom != null ? myRoom.grade : 1;
            int turn = state.clock != null ? state.clock.Turn : 0;

            // ครูผู้ดูแลห้องสมุดอยู่ประจำทุกวัน
            var librarian = CommonRoomSystem.Caretaker(state, PlaceCatalog.PlaceLibrary);
            if (librarian != null)
                outList.Add(MakeTeacherOccupant(state, librarian, SubjectIndexOf(librarian.subject), myRoom != null && myRoom.homeroomTeacher == librarian.id, "game.place.doing.lib_teacher"));

            var candidates = new List<(Student s, int score)>();
            for (int i = 0; i < students.Count; i++)
            {
                var s = students[i];
                if (s == null || s.id == myId || !string.IsNullOrEmpty(s.reserveKind) || s.grade < 1 || s.grade > 6) continue;

                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                bool starred = rel != null && rel.starred;
                bool romantic = IsRomanticTarget(state, s);
                bool close = rel != null && rel.known && rel.close >= 55;
                bool going = s.doing == "library"; // วันนี้ตั้งใจมาห้องสมุด
                bool bookish = going || s.study >= 68 || s.group == 0 || s.group == 3; // เนิร์ด / เด็กเรียนเก่ง / สายศิลป์อ่านนิยาย

                if (!bookish && !starred && !romantic && !close) continue;

                int roll = DailyJitter(state.seed, turn, 202, s.id) % 100;
                // คนพิเศษที่ไม่ได้เป็นสายหนอนหนังสือจะแวะมาห้องสมุดเป็นบางวัน (~40%)
                if (!bookish && roll >= 40) continue;

                int score = roll;
                if (s.grade == myGrade) score += 18;
                if (s.study >= 78) score += 20;
                if (going) score += 30;
                score += SocialPriorityBonus(state, s);
                candidates.Add((s, score));
            }

            candidates.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : a.s.id.CompareTo(b.s.id));
            int take = Math.Min(5, candidates.Count);
            for (int i = 0; i < take; i++)
            {
                var s = candidates[i].s;
                string doing = s.group == 3 && s.study < 70
                    ? "game.place.doing.lib_novel"
                    : (s.study >= 75 ? "game.place.doing.lib_focus" : "game.place.doing.lib_read");
                outList.Add(MakeStudentOccupant(state, s, false, doing));
            }
        }

        // ================= 3. ศูนย์แล็บวิทย์-คอม =================
        static void BuildLab(GameState state, List<PlaceOccupant> outList)
        {
            int turn = state.clock != null ? state.clock.Turn : 0;

            // ครูหัวหน้าแล็บอยู่ประจำทุกวัน
            var head = CommonRoomSystem.Caretaker(state, PlaceCatalog.PlaceLab);
            if (head != null)
                outList.Add(MakeTeacherOccupant(state, head, SubjectIndexOf(head.subject), PlaceSystem.SafeMyRoom(state)?.homeroomTeacher == head.id, "game.place.doing.lab_teacher"));

            var students = state.world.students;
            if (students == null || students.Count == 0) return;

            int myId = state.player != null ? state.player.studentId : -1;
            int myRoomIdx = state.world.playerRoom;
            var myRoom = PlaceSystem.SafeMyRoom(state);
            int myGrade = myRoom != null ? myRoom.grade : 1;

            var candidates = new List<(Student s, int score)>();
            for (int i = 0; i < students.Count; i++)
            {
                var s = students[i];
                if (s == null || s.id == myId || !string.IsNullOrEmpty(s.reserveKind) || s.grade < 1 || s.grade > 6) continue;

                Room sRoom = (state.world.rooms != null && s.room >= 0 && s.room < state.world.rooms.Count)
                    ? state.world.rooms[s.room] : null;
                bool specialRoom = sRoom != null && (sRoom.kind == "ep" || sRoom.kind == "stem");
                bool techApt = HasLabAptitude(s);
                bool sameSpecialRoom = s.room == myRoomIdx && specialRoom;

                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                bool specialSocial = (rel != null && (rel.starred || rel.close >= 60)) || IsRomanticTarget(state, s);

                if (!specialRoom && !techApt && !specialSocial) continue;
                int roll = DailyJitter(state.seed, turn, 307, s.id) % 100;
                if (!specialRoom && !techApt && roll >= 32) continue;

                int score = roll;
                if (sameSpecialRoom) score += 45;
                else if (s.grade == myGrade) score += 22;
                if (specialRoom) score += 20;
                if (s.study >= 75) score += 15;
                score += SocialPriorityBonus(state, s);
                candidates.Add((s, score));
            }

            candidates.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : a.s.id.CompareTo(b.s.id));
            int take = Math.Min(4, candidates.Count);
            for (int i = 0; i < take; i++)
            {
                var s = candidates[i].s;
                Room sRoom = (state.world.rooms != null && s.room >= 0 && s.room < state.world.rooms.Count)
                    ? state.world.rooms[s.room] : null;
                string doing = (sRoom != null && sRoom.kind == "ep")
                    ? "game.place.doing.lab_ep"
                    : "game.place.doing.lab_exp";
                outList.Add(MakeStudentOccupant(state, s, false, doing));
            }
        }

        // ================= 4. ห้องพักครู & ฝ่ายวิชาการ =================
        static void BuildTeachersRoom(GameState state, List<PlaceOccupant> outList)
        {
            int turn = state.clock != null ? state.clock.Turn : 0;
            StudyPlan.Ensure(state);

            // โต๊ะของครูทั้งระดับชั้น (StaffRoomSystem.Desks) ที่นี่เอาเฉพาะคนที่อยู่วันนี้
            // ครูประจำชั้นกับรองผู้อำนวยการฝ่ายวิชาการอยู่ทุกวัน แล้วเรียงครูที่สอนผู้เล่นตามเรื่องที่ต้องคุย ปิดท้ายด้วยครูคนอื่นในชั้น
            var others = new List<(Teacher t, int score)>();
            var candidates = new List<(Teacher t, int subjIdx, int score)>();
            foreach (var desk in StaffRoomSystem.Desks(state))
            {
                if (!desk.Present) continue;
                var t = desk.Teacher;
                int i = desk.Subject;
                if (desk.Other)
                {
                    var known = PeopleSystem.FindTeacherRelation(state, t.id);
                    others.Add((t, known == null ? 0 : (known.starred ? 200 : 0) + (known.known ? 1 + known.close : 0)));
                    continue;
                }
                if (desk.Always)
                {
                    outList.Add(MakeTeacherOccupant(state, t, i, desk.Homeroom, desk.Homeroom ? "game.place.doing.teacher_homeroom" : "game.place.doing.teacher_deputy"));
                    continue;
                }

                int score = DailyJitter(state.seed, turn, 409, i) % 40;
                if (StudyPlan.CanUseTeacherClinic(state, i, out _)) score += 50;
                if (HasActionableSubjectIssue(state, i)) score += 65;
                var rel = PeopleSystem.FindTeacherRelation(state, t.id);
                if (rel != null && rel.starred) score += 80;
                if (rel != null && rel.known) score += Math.Min(25, rel.close / 3);

                candidates.Add((t, i, score));
            }

            candidates.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : a.subjIdx.CompareTo(b.subjIdx));
            foreach (var c in candidates)
            {
                string doing = StudyPlan.CanUseTeacherClinic(state, c.subjIdx, out _)
                    ? "game.place.doing.teacher_clinic_open"
                    : "game.place.doing.teacher_grading";
                outList.Add(MakeTeacherOccupant(state, c.t, c.subjIdx, false, doing));
            }
            others.Sort((a, b) => b.score != a.score ? b.score.CompareTo(a.score) : a.t.id.CompareTo(b.t.id));
            foreach (var o in others) outList.Add(MakeTeacherOccupant(state, o.t, -1, false, "game.place.doing.teacher_grading"));
        }

        // ================= Helpers =================

        static PlaceOccupant MakeStudentOccupant(GameState state, Student s, bool isSeatmate, string doingKey)
        {
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            bool starred = rel != null && rel.starred;
            bool romantic = IsRomanticTarget(state, s);
            bool close = rel != null && rel.known && rel.close >= 55;
            return new PlaceOccupant(s, null, -1, false, isSeatmate, starred, romantic, close, doingKey);
        }

        static PlaceOccupant MakeTeacherOccupant(GameState state, Teacher t, int subjIdx, bool isHomeroom, string doingKey)
        {
            var rel = PeopleSystem.FindTeacherRelation(state, t.id);
            bool starred = rel != null && rel.starred;
            bool close = rel != null && StudyPlan.TeacherBondLevel(rel) >= 3;
            return new PlaceOccupant(null, t, subjIdx, isHomeroom, false, starred, false, close, doingKey);
        }

        static int SocialPriorityBonus(GameState state, Student s)
        {
            int bonus = 0;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (rel != null)
            {
                if (rel.starred) bonus += 120;
                if (rel.known && rel.close >= 60) bonus += 45;
                else if (rel.known && rel.close >= 30) bonus += 20;
            }
            if (IsRomanticTarget(state, s)) bonus += 100;
            return bonus;
        }

        static bool IsRomanticTarget(GameState state, Student s)
        {
            if (s == null || !RomanceSystem.Enabled(state)) return false;
            string stage = RomanceSystem.StageOf(state, s);
            return stage == "dating" || stage == "talking" || stage == "crush";
        }

        static bool HasLabAptitude(Student s)
        {
            if (s.study >= 74) return true;
            if (s.aptitudes == null) return false;
            // คณิต(1), วิทย์(2), อังกฤษ(4)
            return (s.aptitudes.Length > 2 && s.aptitudes[2] > 0)
                || (s.aptitudes.Length > 1 && s.aptitudes[1] > 0)
                || (s.aptitudes.Length > 4 && s.aptitudes[4] > 0);
        }

        static bool HasActionableSubjectIssue(GameState state, int subjIdx)
        {
            var st = state?.study;
            if (st == null) return false;
            if (st.teacherDoubt != null && subjIdx < st.teacherDoubt.Length && st.teacherDoubt[subjIdx] > 0)
                return true;
            if (st.tasks != null)
            {
                foreach (var task in st.tasks)
                {
                    if (task != null && task.subject == subjIdx && !task.waitingGrade &&
                        ((task.kind == "project" && !task.graceExtended) || task.overdue || task.isRemedial))
                        return true;
                }
            }
            return false;
        }

        public static int SubjectIndexOf(string subjectId)
        {
            if (string.IsNullOrEmpty(subjectId)) return -1;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                if (GameCatalog.Subjects[i] == subjectId) return i;
            return -1;
        }

        static int DailyJitter(int seed, int turn, int salt, int id)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= (uint)(turn * 374761393);
                h ^= (uint)(salt * 668265263);
                h ^= (uint)(id * 2246822519u);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 0x7FFFFFFF);
            }
        }
    }
}
