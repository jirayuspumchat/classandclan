using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.School;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สร้างโรงเรียนทั้งโรงเรียนจากตัวละครกับค่าตั้งโรงเรียน แบ่งเป็น 2 ช่วง
    /// ① Steps(): ตอนหน้า loading สร้างห้อง นักเรียนรายคน เพื่อนสนิท ครู พรรค อาคาร (ผู้เล่นยังไม่มีห้อง)
    /// ② Place(): หลังจัดห้องเรียน (สอบวัดระดับหรือสุ่ม) ผู้เล่นเข้าไปนั่งแทนนักเรียนคนหนึ่งในห้องนั้น
    ///    แล้วค่อยเลือกเพื่อนร่วมห้องที่มีนิสัยครบ ครูประจำชั้น ค่าขนม และเรื่องราววันแรก
    /// เมล็ดเดียวกัน + ตัวละครเดียวกัน + ห้องเดียวกัน = โลกเดียวกันทุกครั้ง
    /// </summary>
    public sealed class WorldGenerator
    {
        /// <summary>ขั้นที่กำลังทำ: คีย์ข้อความ game.loading.* กับตัวเลขที่ใส่ในข้อความ</summary>
        public readonly struct Step
        {
            public readonly string Key;
            public readonly int Count;
            public Step(string key, int count = 0) { Key = key; Count = count; }
        }

        public const int StepCount = 7;

        public GameState State { get; }

        readonly CharacterData _c;
        readonly SchoolProfile _profile;
        readonly Random _rng;
        World W => State.world;

        public WorldGenerator(CharacterData character, int seed)
        {
            _c = character ?? throw new ArgumentNullException(nameof(character));
            _profile = SchoolProfile.Build(character.school, character.province);
            _rng = new Random(seed);
            State = new GameState
            {
                seed = seed,
                createdUtc = DateTime.UtcNow.ToString("o"),
                character = character,
            };
            State.player.studentId = -1;
        }

        /// <summary>ใช้กับโลกที่มีอยู่แล้ว (จัดที่นั่งหลังโหลดเซฟ) สุ่มจากเมล็ดของโลกต่อจากช่วงแรก</summary>
        WorldGenerator(GameState state, int salt)
        {
            State = state;
            _c = state.character;
            _profile = SchoolProfile.Build(_c.school, _c.province);
            _rng = new Random(unchecked(state.seed * 31 + salt));
        }

        /// <summary>สร้างทั้งหมดในครั้งเดียว ยังไม่จัดห้องให้ผู้เล่น (ใช้ตอนทดสอบ)</summary>
        public static GameState Generate(CharacterData character, int seed)
        {
            var generator = new WorldGenerator(character, seed);
            foreach (var _ in generator.Steps()) { }
            return generator.State;
        }

        /// <summary>บอกชื่อขั้นก่อน แล้วค่อยทำงานของขั้นนั้นตอนเรียกครั้งถัดไป</summary>
        public IEnumerable<Step> Steps()
        {
            yield return new Step("rooms", GameCatalog.Grades * GameCatalog.RoomsPerGrade);
            BuildRooms();
            yield return new Step("students", GameCatalog.Grades * GameCatalog.RoomsPerGrade * GameCatalog.StudentsPerRoom);
            BuildStudents();
            yield return new Step("friends");
            BuildFriends();
            yield return new Step("teachers", GameCatalog.Subjects.Length + GameCatalog.TeacherRoles.Length);
            BuildTeachers();
            yield return new Step("parties", GameCatalog.Parties.Length);
            BuildParties();
            yield return new Step("buildings", SchoolProfile.Buildings.Length);
            BuildBuildings();
            yield return new Step("first_day");
            BuildPlayer();
        }

        // ================= ห้อง =================

        void BuildRooms()
        {
            W.schoolName = _profile.Name;
            W.playerRoom = -1;
            for (int grade = 1; grade <= GameCatalog.Grades; grade++)
                for (int number = 1; number <= GameCatalog.RoomsPerGrade; number++)
                    W.rooms.Add(new Room { id = W.rooms.Count, grade = grade, number = number, kind = GameCatalog.RoomKind(number) });
        }

        /// <summary>ห้องของชั้นนั้นตามเลขห้อง</summary>
        public static Room RoomOf(World w, int grade, int number) =>
            w.rooms.First(r => r.grade == grade && r.number == number);

        // ================= นักเรียน =================

        void BuildStudents()
        {
            double[] wealth = WealthShares();
            double[] groups = GroupShares();
            int nerd = Array.IndexOf(CreationCatalog.Groups, "nerd");
            foreach (var room in W.rooms)
            {
                room.firstStudent = W.students.Count;
                var tilt = GameCatalog.RoomWealthTilt(room.number);
                var roomWealth = tilt == null ? wealth : wealth.Select((v, i) => v * tilt[i]).ToArray();
                var roomGroups = groups;
                if (room.kind == "stem")
                {
                    roomGroups = (double[])groups.Clone();
                    roomGroups[nerd] *= 2.5;   // 💡 ห้อง STEM มีเด็กเนิร์ดมากกว่า
                }
                var nicks = new HashSet<string>();
                for (int i = 0; i < GameCatalog.StudentsPerRoom; i++)
                {
                    var s = Npc(room, roomWealth, roomGroups, nicks);
                    nicks.Add(s.nickTh);
                    W.students.Add(s);
                }
                room.studentCount = W.students.Count - room.firstStudent;
            }
        }

        /// <summary>ฐานะ 1–5 · ฝั่งรวยและฝั่งจนเลื่อนตาม SchoolProfile ส่วนฐานะปานกลางรับส่วนต่าง</summary>
        double[] WealthShares()
        {
            int[] w = GameCatalog.WealthShares;
            double poor = w[0] + w[1], rich = w[3] + w[4];
            double poorTarget = Math.Max(0, poor + _profile.PoorSharePoints);
            double richTarget = Math.Max(0, rich + _profile.RichSharePoints);
            return new[]
            {
                w[0] * poorTarget / poor, w[1] * poorTarget / poor,
                Math.Max(0, 100 - poorTarget - richTarget),
                w[3] * richTarget / rich, w[4] * richTarget / rich,
            };
        }

        /// <summary>กลุ่มนักเรียน · จุดเด่นของโรงเรียนกับสังกัดเลื่อนสัดส่วน ส่วนเด็กธรรมดารับส่วนต่าง</summary>
        double[] GroupShares()
        {
            var g = GameCatalog.GroupShares.Select(v => (double)v).ToArray();
            int nerd = Array.IndexOf(CreationCatalog.Groups, "nerd");
            int jock = Array.IndexOf(CreationCatalog.Groups, "jock");
            int activist = Array.IndexOf(CreationCatalog.Groups, "activist");
            int ordinary = Array.IndexOf(CreationCatalog.Groups, "ordinary");
            g[nerd] += _profile.Delta("group.nerd");
            g[jock] += _profile.Delta("group.jock");
            double both = _profile.Delta("group.sportsActivities");
            g[jock] += both / 2;
            g[activist] += both / 2;
            for (int i = 0; i < g.Length; i++) g[i] = Math.Max(0, g[i]);
            g[ordinary] = 0;
            g[ordinary] = Math.Max(0, 100 - g.Sum());
            return g;
        }

        /// <summary>กลุ่มที่ผู้เล่นให้แต้มมากที่สุดในหน้าสร้างตัวละคร (เสมอกันเอากลุ่มแรก)</summary>
        public static int TopGroup(CharacterData c)
        {
            int group = 0;
            for (int i = 1; i < c.groupPoints.Length && i < CreationCatalog.Groups.Length; i++)
                if (c.groupPoints[i] > c.groupPoints[group]) group = i;
            return group;
        }

        /// <summary>ผู้เล่นเข้าไปแทนที่นักเรียนคนหนึ่ง เก็บเลขประจำตัว ห้อง ชั้น และคณะสีของที่นั่งนั้นไว้</summary>
        void FillPlayer(Student seat)
        {
            string first = _c.firstName.Trim(), last = _c.lastName.Trim();
            string nick = string.IsNullOrWhiteSpace(_c.nickname) ? first : _c.nickname.Trim();
            seat.gender = _c.gender == "female" ? "female" : "male";
            seat.firstTh = seat.firstEn = first;
            seat.lastTh = seat.lastEn = last;
            seat.nickTh = seat.nickEn = nick;
            seat.group = TopGroup(_c);
            seat.wealth = CreationRules.Wealth(_c);
            seat.liberty = Axis(_c.axisLiberty);
            seat.activity = Axis(_c.axisActivity);
            seat.equality = Axis(_c.axisEquality);
            seat.party = -1;
            seat.loyalty = 0;
            seat.friend = -1;
            seat.study = ClassPlacement.Aptitude(_c);
            seat.tier = 2;
            seat.motives = new int[0];
            seat.traits = _c.traits.ToArray();
        }

        static int Axis(float value) => Clamp((int)Math.Round(value * 100), -100, 100);

        Student Npc(Room room, double[] wealth, double[] groups, HashSet<string> roomNicks)
        {
            bool female = _rng.Next(2) == 0;
            var first = Pick(female ? RandomNames.FemaleFirst : RandomNames.MaleFirst);
            var last = Pick(RandomNames.Last);
            var nicks = female ? RandomNames.FemaleNick : RandomNames.MaleNick;
            var nick = Pick(nicks);
            // ชื่อเล่นซ้ำในห้องเดียวกันทำให้เรื่องราวสับสน สุ่มใหม่สักไม่กี่ครั้ง
            for (int tries = 0; tries < 12 && roomNicks.Contains(nick.th); tries++) nick = Pick(nicks);

            int group = PickWeighted(groups);
            float[] lean = GameCatalog.GroupLean[group];
            int studyBonus = CreationCatalog.Groups[group] == "nerd" ? 8 : CreationCatalog.Groups[group] == "troll" ? -6 : 0;
            int m1 = _rng.Next(GameCatalog.Motives.Length);
            int m2 = (m1 + 1 + _rng.Next(GameCatalog.Motives.Length - 1)) % GameCatalog.Motives.Length;
            return new Student
            {
                id = W.students.Count, room = room.id, grade = room.grade,
                gender = female ? "female" : "male",
                firstTh = first.th, lastTh = last.th, nickTh = nick.th,
                firstEn = first.roman, lastEn = last.roman, nickEn = nick.roman,
                group = group, wealth = PickWeighted(wealth) + 1, color = _rng.Next(GameCatalog.Colors),
                // 💡 จุดยืน = ทางที่กลุ่มเอียง × 40 + ความต่างรายคน
                liberty = Clamp((int)Math.Round(lean[0] * 40 + Gauss() * 30), -100, 100),
                activity = Clamp((int)Math.Round(lean[1] * 40 + Gauss() * 30), -100, 100),
                equality = Clamp((int)Math.Round(lean[2] * 40 + Gauss() * 30), -100, 100),
                // 💡 ความสามารถด้านเรียน = ค่าเฉลี่ยของห้อง (ห้อง 1 เก่งสุด) + กลุ่ม + ความต่างรายคน
                study = Clamp((int)Math.Round(GameCatalog.RoomStudyMean(room.number) + studyBonus + Gauss() * 10), 0, 100),
                motives = new[] { m1, m2 },
            };
        }

        // ================= เพื่อนสนิท =================

        void BuildFriends()
        {
            foreach (var room in W.rooms) PairFriends(Enumerable.Range(room.firstStudent, room.studentCount).ToList());
        }

        void PairFriends(List<int> ids)
        {
            Shuffle(ids);
            for (int i = 0; i < ids.Count; i++)
            {
                var a = W.students[ids[i]];
                if (a.friend >= 0) continue;
                int match = -1;
                for (int j = i + 1; j < ids.Count; j++)
                {
                    var b = W.students[ids[j]];
                    if (b.friend >= 0) continue;
                    if (match < 0) match = b.id;
                    if (b.group == a.group) { match = b.id; break; }
                }
                if (match < 0) continue;
                a.friend = match;
                W.students[match].friend = a.id;
            }
        }

        void MakeDeep(Student s)
        {
            s.tier = 2;
            var traits = new List<string>();
            var all = CreationCatalog.AllTraits.ToList();
            for (int tries = 0; traits.Count < 3 && tries < 50; tries++)
            {
                string t = Pick(all);
                if (traits.Contains(t) || CreationCatalog.Opposites.Any(o => o.a == t && traits.Contains(o.b) || o.b == t && traits.Contains(o.a))) continue;
                traits.Add(t);
            }
            s.traits = traits.ToArray();
        }

        // ================= ครู =================

        void BuildTeachers()
        {
            int progressive = GameCatalog.ProgressiveShare + _profile.Delta("teachers.progressive");
            foreach (string subject in GameCatalog.Subjects) W.teachers.Add(NewTeacher("subject", subject, progressive));
            foreach (string role in GameCatalog.TeacherRoles) W.teachers.Add(NewTeacher(role, "", progressive));
        }

        Teacher NewTeacher(string role, string subject, int progressiveShare)
        {
            bool female = _rng.Next(100) < 60;   // 💡
            var first = Pick(female ? RandomNames.FemaleFirst : RandomNames.MaleFirst);
            var last = Pick(RandomNames.Last);
            bool progressive = _rng.Next(100) < progressiveShare;
            int lean = progressive ? 40 : -30;
            return new Teacher
            {
                id = W.teachers.Count, gender = female ? "female" : "male",
                firstTh = first.th, lastTh = last.th, firstEn = first.roman, lastEn = last.roman,
                role = role, subject = subject,
                temper = Pick(GameCatalog.Tempers),
                progressive = progressive ? 1 : 0,
                liberty = Clamp((int)Math.Round(lean + Gauss() * 25), -100, 100),
                activity = Clamp((int)Math.Round(Gauss() * 35), -100, 100),
                equality = Clamp((int)Math.Round(lean * 0.6 + Gauss() * 25), -100, 100),
            };
        }

        // ================= พรรค =================

        void BuildParties()
        {
            foreach (var def in GameCatalog.Parties) W.parties.Add(new Party { id = def.Id });

            // สมาชิกเดิมจาก ม.2–ม.6 · เด็ก ม.1 ยังไม่มีพรรคจนพรรคเปิดรับสมาชิกสัปดาห์ 2
            foreach (var s in W.students)
            {
                if (s.grade < 2) continue;
                int party = NearestPartyOf(s, out double distance);
                if (distance > GameCatalog.JoinDistance || _rng.NextDouble() >= GameCatalog.MemberChanceByGrade[s.grade - 1]) continue;
                s.party = party;
                s.loyalty = 30 + _rng.Next(61);
            }

            for (int p = 0; p < W.parties.Count; p++)
            {
                var leader = W.students.Where(s => s.party == p && s.grade == 6).OrderByDescending(s => s.loyalty).FirstOrDefault()
                          ?? W.students.Where(s => s.party == p && s.grade == 5).OrderByDescending(s => s.loyalty).FirstOrDefault();
                if (leader == null) continue;
                W.parties[p].leader = leader.id;
                MakeDeep(leader);
                // หัวหน้าพรรคอยากได้อำนาจเป็นอันดับแรก อันดับสองคงของเดิมไว้
                int power = Array.IndexOf(GameCatalog.Motives, "power");
                int second = leader.motives[0] != power ? leader.motives[0] : leader.motives[1];
                leader.motives = new[] { power, second };
            }

            LastYearSeats();
            var biggest = W.parties.Where(p => p.leader >= 0).OrderByDescending(p => p.lastYearSeats).FirstOrDefault();
            W.actingPresidentId = biggest?.leader ?? -1;

            // รุ่นพี่พี่เลี้ยง: ม.5 ที่ไม่ใช่หัวหน้าพรรค ถ้ามีคนกลุ่มเดียวกับผู้เล่นให้เลือกคนนั้นก่อน
            int myGroup = TopGroup(_c);
            var seniors = W.students.Where(s => s.grade == 5 && s.tier == 0).ToList();
            var mentor = seniors.Where(s => s.group == myGroup).OrderBy(_ => _rng.Next()).FirstOrDefault() ?? Pick(seniors);
            W.mentorId = mentor.id;
            MakeDeep(mentor);
        }

        /// <summary>พรรคที่จุดยืนใกล้ที่สุดบน 3 แกน และระยะห่าง</summary>
        public static int NearestPartyOf(Student s, out double distance)
        {
            int best = 0;
            distance = double.MaxValue;
            for (int p = 0; p < GameCatalog.Parties.Length; p++)
            {
                var def = GameCatalog.Parties[p];
                double d = Math.Sqrt(Sq(s.liberty - def.Liberty * 100) + Sq(s.activity - def.Activity * 100) + Sq(s.equality - def.Equality * 100));
                if (d < distance) { distance = d; best = p; }
            }
            return best;
        }

        /// <summary>💡 ที่นั่งปีที่แล้ว (1 ห้อง 1 ที่): อิสระสุ่ม 6–14 ที่ ที่เหลือแบ่งตามจำนวนสมาชิกพรรค ± 15% แบบเศษมากได้ก่อน</summary>
        void LastYearSeats()
        {
            int seats = GameCatalog.Grades * GameCatalog.RoomsPerGrade;
            int independents = _rng.Next(GameCatalog.IndependentSeatsMin, GameCatalog.IndependentSeatsMax + 1);
            var weight = W.parties.Select((p, i) => W.students.Count(s => s.party == i) * (0.85 + _rng.NextDouble() * 0.3)).ToArray();
            double total = weight.Sum();
            if (total <= 0) return;
            int left = seats - independents;
            var exact = weight.Select(w => w / total * left).ToArray();
            for (int i = 0; i < W.parties.Count; i++) W.parties[i].lastYearSeats = (int)Math.Floor(exact[i]);
            int remainder = left - W.parties.Sum(p => p.lastYearSeats);
            foreach (int i in Enumerable.Range(0, W.parties.Count).OrderByDescending(i => exact[i] - Math.Floor(exact[i])).Take(remainder))
                W.parties[i].lastYearSeats++;
        }

        // ================= อาคาร =================

        void BuildBuildings()
        {
            foreach (string id in SchoolProfile.Buildings)
                W.buildings.Add(new Building { id = id, condition = _profile.Condition(id) });
        }

        // ================= ค่าของผู้เล่น (ก่อนจัดห้อง) =================

        void BuildPlayer()
        {
            var p = State.player;
            p.study = GameCatalog.StartStudy;
            p.happiness = GameCatalog.StartHappiness;
            p.health = GameCatalog.StartHealth;
            p.recognition = GameCatalog.StartRecognition;
            p.conduct = GameCatalog.StartConduct;
            p.allowanceCut = 0;
            p.money = TurnEngine.Allowance(State);
            p.energyMax = TurnEngine.EnergyMax(_c, 0);
            p.energy = p.energyMax;
            for (int i = 0; i < p.skills.Length; i++) p.skills[i] = GameCatalog.StartSkill;
            for (int g = 0; g < CreationCatalog.Groups.Length; g++)
            {
                int points = g < _c.groupPoints.Length ? _c.groupPoints[g] : 0;
                p.reputation[g] = Clamp(GameCatalog.ReputationBase + GameCatalog.ReputationPerPoint * points, 0, 100);
            }
            p.reputation[GameCatalog.TeacherGroup] = GameCatalog.TeacherReputation;
        }

        // ================= ช่วงที่ 2: จัดที่นั่งหลังได้ห้อง =================

        /// <summary>
        /// ผู้เล่นได้อยู่ห้อง ม.1/roomNumber: นั่งแทนนักเรียนทั่วไปคนหนึ่งในห้องนั้น (ห้องยังมี 40 คนเท่าเดิม)
        /// แล้วตั้งเพื่อนร่วมห้อง ครูประจำชั้น ค่าขนมตามค่าเรียน และเรื่องราววันแรก · ทำได้ครั้งเดียว
        /// </summary>
        public static void Place(GameState state, int roomNumber)
        {
            if (state.placed) return;
            new WorldGenerator(state, 0x5EA7).PlaceInto(RoomOf(state.world, 1, roomNumber));
        }

        void PlaceInto(Room room)
        {
            var seats = Enumerable.Range(room.firstStudent, room.studentCount).Select(id => W.students[id])
                .Where(s => s.tier == 0 && s.party < 0).ToList();
            var me = Pick(seats);
            if (me.friend >= 0) W.students[me.friend].friend = -1;
            FillPlayer(me);
            W.playerRoom = room.id;
            State.player.studentId = me.id;
            State.player.allowanceCut = GameCatalog.AllowanceCut(room.kind);
            State.player.money = TurnEngine.Allowance(State);

            var deep = PickDeepClassmates(room, me);
            var homeroom = W.teachers[_rng.Next(GameCatalog.Subjects.Length)];
            room.homeroomTeacher = homeroom.id;
            foreach (var t in W.teachers.Where(t => t.role == "subject"))
                State.relations.Add(new Relation
                {
                    teacher = t.id, close = GameCatalog.RelationStart,
                    trust = GameCatalog.TeacherTrust, respect = GameCatalog.TeacherTrust, known = true,
                });
            State.placed = true;
            FirstDay(room, homeroom, deep);
        }

        /// <summary>
        /// เพื่อนร่วมห้อง 8 คนที่มีนิสัยครบ (vertical-slice ส่วนที่ 4) · 2 คนแรกมาจากกลุ่มที่ผู้เล่นให้แต้มมากที่สุด
        /// (D-social #21: เพื่อนกลุ่มแรกมาจากกลุ่มนั้น) ที่เหลือกระจายกลุ่มอื่น
        /// </summary>
        List<Student> PickDeepClassmates(Room room, Student me)
        {
            var classmates = Enumerable.Range(room.firstStudent, room.studentCount)
                .Where(id => id != me.id).Select(id => W.students[id]).ToList();
            Shuffle(classmates);
            var deep = classmates.Where(s => s.group == me.group).Take(2).ToList();
            var otherGroups = Enumerable.Range(0, CreationCatalog.Groups.Length).Where(g => g != me.group).ToList();
            Shuffle(otherGroups);
            foreach (int g in otherGroups)
            {
                if (deep.Count >= GameCatalog.DeepClassmates) break;
                var pick = classmates.FirstOrDefault(s => s.group == g && !deep.Contains(s));
                if (pick != null) deep.Add(pick);
            }
            foreach (var s in classmates)
            {
                if (deep.Count >= GameCatalog.DeepClassmates) break;
                if (!deep.Contains(s)) deep.Add(s);
            }
            foreach (var s in deep) MakeDeep(s);

            int closeness = _profile.Delta("classmate.closeness");
            foreach (var s in classmates)
            {
                int start = GameCatalog.RelationStart;
                int order = deep.IndexOf(s);
                State.relations.Add(new Relation
                {
                    student = s.id,
                    close = Clamp(start + closeness + (s.group == me.group ? GameCatalog.RelationSameGroup : 0), 0, 100),
                    trust = start, respect = start,
                    known = order >= 0 && order < GameCatalog.KnownAtStart,
                });
            }
            return deep;
        }

        void FirstDay(Room room, Teacher homeroom, List<Student> deep)
        {
            var placement = State.placement;
            if (placement.method == "quiz")
                Feed("Book", "game.feed.placed_quiz", "n:" + placement.score, "r:" + room.id);
            else
                Feed("Dice", "game.feed.placed_random", "r:" + room.id);
            Feed("School", "game.feed.term_open", "r:" + room.id, "n:" + (room.studentCount - 1));
            Feed("Book", "game.feed.homeroom", "t:" + homeroom.id, "k:game.subject." + homeroom.subject, "k:game.temper." + homeroom.temper);
            if (deep.Count > 0) Feed("Users", "game.feed.deskmate", "s:" + deep[0].id, "g:" + deep[0].group);
            if (deep.Count > 1) Feed("Users", "game.feed.lunch", "s:" + deep[1].id);
            // {1} = ชั้นแบบไทย · {2} = ชั้นแบบสากล ให้แต่ละภาษาเลือกใช้
            if (W.mentorId >= 0)
            {
                int grade = W.students[W.mentorId].grade;
                Feed("Users", "game.feed.mentor", "s:" + W.mentorId, "n:" + grade, "n:" + (grade + 6));
            }
            if (W.actingPresidentId >= 0)
                Feed("Flag", "game.feed.acting", "s:" + W.actingPresidentId, "p:" + W.students[W.actingPresidentId].party);
            if (State.player.allowanceCut > 0)
                Feed("Coin", "game.feed.fee", "k:game.program." + room.kind, "n:" + State.player.money);
            else
                Feed("Coin", "game.feed.allowance", "n:" + State.player.money);
        }

        void Feed(string icon, string key, params string[] args) => TurnEngine.AddFeed(State, icon, key, args);

        // ================= เครื่องมือสุ่ม =================

        T Pick<T>(IList<T> list) => list[_rng.Next(list.Count)];

        int PickWeighted(double[] weights)
        {
            double r = _rng.NextDouble() * weights.Sum();
            for (int i = 0; i < weights.Length; i++)
            {
                r -= weights[i];
                if (r < 0) return i;
            }
            return weights.Length - 1;
        }

        double Gauss()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static double Sq(double v) => v * v;
        static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));
    }
}
