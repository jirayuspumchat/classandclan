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
        public const int ReserveStudentsPerGrade = 20;
        public const int ReserveTeachersCount = 6;

        static int _seedCounter;

        public GameState State { get; }

        readonly CharacterData _c;
        readonly SchoolSettings _school;
        readonly SchoolProfile _profile;
        readonly Random _rng;
        readonly HashSet<string> _usedFullNames = new HashSet<string>();
        readonly List<(string th, string roman)> _familyLastNames = new List<(string th, string roman)>();
        Deck<(string th, string roman)> _maleFirstDeck;
        Deck<(string th, string roman)> _femaleFirstDeck;
        Deck<(string th, string roman)> _maleNickDeck;
        Deck<(string th, string roman)> _femaleNickDeck;
        World W => State.world;

        /// <summary>สุ่มเมล็ดใหม่ทุกครั้งที่สร้างตัวละครและเข้าสู่โรงเรียน เพื่อไม่ให้ NPC ซ้ำกันระหว่างแต่ละรอบ</summary>
        public static int NewUniqueSeed(CharacterData c)
        {
            unchecked
            {
                int seq = System.Threading.Interlocked.Increment(ref _seedCounter);
                int h = Guid.NewGuid().GetHashCode();
                h = h * 31 + Environment.TickCount;
                h = h * 31 + (int)(DateTime.UtcNow.Ticks & 0x7fffffff);
                h = h * 31 + seq * 7919;
                if (c != null)
                {
                    if (!string.IsNullOrEmpty(c.firstName)) h = h * 31 + c.firstName.GetHashCode();
                    if (!string.IsNullOrEmpty(c.lastName)) h = h * 31 + c.lastName.GetHashCode();
                    if (!string.IsNullOrEmpty(c.province)) h = h * 31 + c.province.GetHashCode();
                    h = h * 31 + (c.traits?.Count ?? 0) * 97;
                }
                int res = h & 0x7fffffff;
                return res == 0 ? 12345 + seq : res;
            }
        }

        public WorldGenerator(CharacterData character, int seed)
        {
            _c = character ?? throw new ArgumentNullException(nameof(character));
            _school = (_c.school ?? SchoolSettings.CreateDefault()).Normalized();
            _profile = SchoolProfile.Build(_school, character.province);
            _rng = new Random(seed);
            InitDecks();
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
            _school = (_c.school ?? SchoolSettings.CreateDefault()).Normalized();
            _profile = SchoolProfile.Build(_school, _c.province);
            _rng = new Random(unchecked(state.seed * 31 + salt));
            InitDecks();
        }

        void InitDecks()
        {
            _maleFirstDeck = new Deck<(string, string)>(RandomNames.MaleFirst, _rng);
            _femaleFirstDeck = new Deck<(string, string)>(RandomNames.FemaleFirst, _rng);
            _maleNickDeck = new Deck<(string, string)>(RandomNames.MaleNick, _rng);
            _femaleNickDeck = new Deck<(string, string)>(RandomNames.FemaleNick, _rng);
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
            GrowthSystem.InitializeSchool(State);
            yield return new Step("friends");
            BuildFriends();
            yield return new Step("teachers", GameCatalog.Grades * (GameCatalog.Subjects.Length * GameCatalog.TeachersPerGradeOther + GameCatalog.CoreSubjects.Length) + GameCatalog.TeacherRoles.Length);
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
                    W.rooms.Add(new Room
                    {
                        id = W.rooms.Count,
                        grade = grade,
                        number = number,
                        kind = GameCatalog.RoomKind(number),
                        trackId = CurriculumCatalog.DefaultTrackForRoom(grade, number),
                    });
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
                    var s = Npc(room.id, room.grade, room.number, room.kind, roomWealth, roomGroups, nicks, W.students.Count, "");
                    nicks.Add(s.nickTh);
                    W.students.Add(s);
                }
                room.studentCount = W.students.Count - room.firstStudent;
            }
            BuildReserveStudents(wealth, groups);
        }

        void BuildReserveStudents(double[] wealth, double[] groups)
        {
            string[] reserveKinds = { "transfer", "exchange", "intake", "event" };
            int idx = 0;
            for (int grade = 1; grade <= GameCatalog.Grades; grade++)
            {
                var gradeNicks = new HashSet<string>();
                for (int k = 0; k < ReserveStudentsPerGrade; k++)
                {
                    string rKind = reserveKinds[idx % reserveKinds.Length];
                    int pseudoRoom = 1 + _rng.Next(GameCatalog.RoomsPerGrade);
                    if (rKind == "exchange") pseudoRoom = GameCatalog.EpRoom;
                    string roomKind = GameCatalog.RoomKind(pseudoRoom);
                    var s = Npc(-1, grade, pseudoRoom, roomKind, wealth, groups, gradeNicks, -1 - idx, rKind);
                    gradeNicks.Add(s.nickTh);
                    W.reserveStudents.Add(s);
                    idx++;
                }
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
            seat.mbti = !string.IsNullOrEmpty(_c.mbti) ? _c.mbti : PeopleSystem.InferMbti(_rng, seat);
            seat.club = ""; // ผู้เล่นจะเลือกชุมนุมเองในสัปดาห์ที่ 1 (ระบบลงทะเบียนสด 60 วินาที)
            seat.origin = _c.religion == "islam" ? "muslim" : "general";
            seat.reserveKind = "";
            seat.aptitudes = SubjectAptitude.EvaluateInitial(_c).Tiers;
            seat.trackId = seat.room >= 0 && seat.room < W.rooms.Count ? W.rooms[seat.room].trackId : CurriculumCatalog.TrackRegular;
        }

        static string FirstPlayerActivity(CharacterData c, Student seat, Random rng)
        {
            var act = c?.likes?.FirstOrDefault(l => l.category == "activity");
            if (act?.likes != null && act.likes.Count > 0 && !string.IsNullOrEmpty(act.likes[0]))
                return act.likes[0];
            return PeopleSystem.InferClub(rng, seat);
        }

        static int Axis(float value) => Clamp((int)Math.Round(value * 100), -100, 100);

        Student Npc(int roomId, int grade, int roomNumber, string roomKind, double[] wealth, double[] groups, HashSet<string> roomNicks, int assignedId, string reserveKind)
        {
            bool female = _rng.Next(2) == 0;
            int group = PickWeighted(groups);
            int pickedWealth = PickWeighted(wealth) + 1;
            if (reserveKind == "exchange" && pickedWealth < 4) pickedWealth = 4;

            string schoolProv = SchoolProvince();
            string region = SchoolRegion();
            bool deepSouth = IsDeepSouth(schoolProv);
            string origin = PickStudentOrigin(schoolProv, region, reserveKind, roomKind);
            var (first, last, nick) = ReserveUniqueStudentName(female, origin, region, deepSouth, pickedWealth, roomNicks);

            float[] lean = GameCatalog.GroupLean[group];
            int studyBonus = CreationCatalog.Groups[group] == "nerd" ? 10 : CreationCatalog.Groups[group] == "troll" ? -6 : CreationCatalog.Groups[group] == "activist" ? 2 : 0;
            int m1 = _rng.Next(GameCatalog.Motives.Length);
            int m2 = (m1 + 1 + _rng.Next(GameCatalog.Motives.Length - 1)) % GameCatalog.Motives.Length;
            int study = Clamp((int)Math.Round(GameCatalog.RoomStudyMean(roomNumber) + studyBonus + Gauss() * 10), 5, 99);

            var student = new Student
            {
                id = assignedId,
                room = roomId,
                grade = grade,
                gender = female ? "female" : "male",
                firstTh = first.th, lastTh = last.th, nickTh = nick.th,
                firstEn = first.roman, lastEn = last.roman, nickEn = nick.roman,
                group = group,
                wealth = pickedWealth,
                color = -1, // ถอดระบบสีออกจาก NPC ทุกคนชั่วคราว (มีฟิลด์ไว้แต่ยังไม่กำหนด)
                // จุดยืน = ทางที่กลุ่มเอียง * 40 + ความต่างรายคน
                liberty = Clamp((int)Math.Round(lean[0] * 40 + Gauss() * 30), -100, 100),
                activity = Clamp((int)Math.Round(lean[1] * 40 + Gauss() * 30), -100, 100),
                equality = Clamp((int)Math.Round(lean[2] * 40 + Gauss() * 30), -100, 100),
                study = study,
                motives = new[] { m1, m2 },
                origin = origin,
                reserveKind = reserveKind ?? "",
            };
            PeopleSystem.AssignPersonality(_rng, student, roomKind);
            student.mbti = PeopleSystem.InferMbti(_rng, student);
            student.club = ""; // NPC ยังไม่มีระบบเลือกชมรมของตัวเองในตอนนี้ ปล่อยกรอบว่างไว้ก่อน
            student.aptitudes = SubjectAptitude.EvaluateNpc(State.seed, assignedId, group, student.traits, student.mbti, student.club, pickedWealth, roomKind);
            student.trackId = CurriculumCatalog.DefaultTrackForRoom(grade, roomNumber);
            student.subArchetype = CliqueSystem.InferSubArchetype(State, student);
            return student;
        }

        string SchoolProvince()
        {
            if (!string.IsNullOrEmpty(_profile.Province)) return _profile.Province;
            return _school.Get("location") == "bangkok" ? "bangkok" : "";
        }

        string SchoolRegion()
        {
            string prov = SchoolProvince();
            if (prov == "bangkok") return "central";
            if (string.IsNullOrEmpty(prov)) return "";
            foreach (var p in CreationCatalog.Provinces)
                if (p.id == prov) return p.region;
            return "";
        }

        static bool IsDeepSouth(string province) =>
            province == "pattani" || province == "yala" || province == "narathiwat" || province == "satun";

        static bool IsMajorProvince(string province) =>
            province == "bangkok" || province == "nonthaburi" || province == "pathum_thani" || province == "samut_prakan"
            || province == "chiang_mai" || province == "khon_kaen" || province == "nakhon_ratchasima" || province == "chonburi"
            || province == "songkhla" || province == "phuket";

        /// <summary>
        /// สุ่มพื้นเพและบริบทชื่อ NPC ตามตั้งค่าโรงเรียน (ที่ตั้ง, สังกัด, ประเภทห้อง) เป็นหลัก
        /// ไม่ผูกตามศาสนาหรือจังหวัดเกิดของผู้เล่น
        /// </summary>
        string PickStudentOrigin(string schoolProv, string region, string reserveKind, string roomKind)
        {
            if (reserveKind == "exchange" && _rng.NextDouble() < 0.45) return "lukkhrueng";

            string aff = _school.Get("affiliation");
            string schoolRel = _school.Get("religion");
            if (schoolRel == "islam")
                return _rng.NextDouble() < 0.72 ? "muslim" : "general";

            double r = _rng.NextDouble();
            if (IsDeepSouth(schoolProv))
            {
                if (r < 0.62) return "muslim";
                if (r < 0.68) return "chinese";
                if (r < 0.90) return "regional";
                return "general";
            }

            if (region == "south")
            {
                double luk = IsMajorProvince(schoolProv) || roomKind == "ep" ? 0.06 : 0.02;
                if (r < 0.18) return "muslim";
                if (r < 0.18 + luk) return "lukkhrueng";
                if (r < 0.34 + luk) return "chinese";
                if (r < 0.56 + luk) return "regional";
                return "general";
            }

            if (schoolProv == "bangkok")
            {
                double muslim = 0.03;
                double luk = roomKind == "ep" ? 0.12 : aff == "private" ? 0.07 : 0.04;
                double chinese = aff == "private" ? 0.28 : aff == "demonstration" ? 0.24 : 0.18;
                if (r < muslim) return "muslim";
                if (r < muslim + luk) return "lukkhrueng";
                if (r < muslim + luk + chinese) return "chinese";
                return "general";
            }

            // โรงเรียนต่างจังหวัดทั่วไป (หรือต่างจังหวัดไม่ระบุจังหวัด)
            double provMuslim = 0.025;
            double provLuk = roomKind == "ep" ? 0.07 : IsMajorProvince(schoolProv) ? 0.035 : 0.015;
            double provChinese = aff == "private" || IsMajorProvince(schoolProv) ? 0.16 : 0.09;
            double provRegional = string.IsNullOrEmpty(schoolProv) || !IsMajorProvince(schoolProv) ? 0.28 : 0.12;
            if (r < provMuslim) return "muslim";
            if (r < provMuslim + provLuk) return "lukkhrueng";
            if (r < provMuslim + provLuk + provChinese) return "chinese";
            if (r < provMuslim + provLuk + provChinese + provRegional) return "regional";
            return "general";
        }

        ((string th, string roman) first, (string th, string roman) last, (string th, string roman) nick)
            ReserveUniqueStudentName(bool female, string origin, string region, bool deepSouth, int wealth, HashSet<string> roomNicks)
        {
            (string th, string roman) first = default, last = default;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                first = PickContextualFirst(female, origin, deepSouth || region == "south", true);
                last = PickContextualLast(wealth, origin, deepSouth, region == "south");
                string full = first.th + " " + last.th;
                if (_usedFullNames.Add(full))
                {
                    if (_familyLastNames.Count < 450 && origin != "muslim")
                        _familyLastNames.Add(last);
                    break;
                }
            }
            var nick = PickContextualNick(female, origin, deepSouth || region == "south", first.th, roomNicks);
            return (first, last, nick);
        }

        (string th, string roman) PickContextualFirst(bool female, string origin, bool isSouth, bool isStudent)
        {
            if (origin == "muslim" && _rng.NextDouble() < (isSouth ? 0.72 : 0.45))
                return Pick(female ? RandomNames.MuslimFemaleFirst : RandomNames.MuslimMaleFirst);
            var deck = female ? _femaleFirstDeck : _maleFirstDeck;
            var candidate = deck.Next();
            if (isStudent && IsDatedThaiFirst(candidate.th) && _rng.NextDouble() < 0.88)
                candidate = deck.Next();
            return candidate;
        }

        (string th, string roman) PickContextualLast(int wealth, string origin, bool deepSouth, bool isSouth)
        {
            if (origin != "muslim" && _familyLastNames.Count > 24 && _rng.NextDouble() < 0.07)
                return Pick(_familyLastNames);
            if (origin == "muslim" && _rng.NextDouble() < (deepSouth ? 0.78 : isSouth ? 0.48 : 0.30))
                return Pick(RandomNames.MuslimLast);
            if (wealth >= 5 && _rng.NextDouble() < 0.60)
                return Pick(RandomNames.RichLast);
            if (wealth == 4 && origin == "chinese" && _rng.NextDouble() < 0.22)
                return Pick(RandomNames.RichLast);
            for (int tries = 0; tries < 6; tries++)
            {
                var pick = Pick(RandomNames.Last);
                if (pick.th == "จันทร์โอชา" && _rng.NextDouble() < 0.95) continue;
                if (origin == "chinese" && tries < 3 && !(pick.th.Contains("ตั้ง") || pick.th.Contains("วัฒน") || pick.th.Contains("พานิช") || pick.th.Contains("สกุล") || pick.th.Contains("รุ่ง")))
                    continue;
                return pick;
            }
            return Pick(RandomNames.Last);
        }

        (string th, string roman) PickContextualNick(bool female, string origin, bool isSouth, string firstTh, HashSet<string> usedNicks)
        {
            if (origin == "muslim" && _rng.NextDouble() < (isSouth ? 0.55 : 0.30))
            {
                var mPool = female ? RandomNames.MuslimFemaleNick : RandomNames.MuslimMaleNick;
                for (int t = 0; t < 8; t++)
                {
                    var m = Pick(mPool);
                    if (!usedNicks.Contains(m.th) && !SharesRoot(firstTh, m.th)) return m;
                }
            }
            var deck = female ? _femaleNickDeck : _maleNickDeck;
            var best = deck.Next();
            for (int t = 0; t < 16; t++)
            {
                if (!usedNicks.Contains(best.th) && !SharesRoot(firstTh, best.th)) return best;
                best = deck.Next();
            }
            var fallbackPool = female ? RandomNames.FemaleNick : RandomNames.MaleNick;
            for (int i = 0; i < fallbackPool.Length; i++)
            {
                var cand = fallbackPool[i];
                if (!usedNicks.Contains(cand.th) && !SharesRoot(firstTh, cand.th)) return cand;
            }
            for (int i = 0; i < fallbackPool.Length; i++)
            {
                var cand = fallbackPool[i];
                if (!usedNicks.Contains(cand.th)) return cand;
            }
            return best;
        }

        static bool IsDatedThaiFirst(string th) =>
            th.StartsWith("สม") || th.StartsWith("ประ") || th.StartsWith("บุญ") || th.StartsWith("ละมัย") || th.StartsWith("ชดช้อย") ||
            th == "ชนะ" || th == "อดิศักดิ์" || th == "วิชัย" || th == "จตุรงค์" || th == "รัตนา" || th == "อินทิรา";

        static bool SharesRoot(string firstTh, string nickTh)
        {
            if (string.IsNullOrEmpty(firstTh) || string.IsNullOrEmpty(nickTh)) return false;
            if (firstTh == nickTh) return true;
            if (nickTh.Length >= 2 && firstTh.Contains(nickTh)) return true;
            return firstTh.Length >= 2 && nickTh.Length >= 2 && firstTh.Substring(0, 2) == nickTh.Substring(0, 2);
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
                double bestScore = double.MinValue;
                for (int j = i + 1; j < ids.Count; j++)
                {
                    var b = W.students[ids[j]];
                    if (b.friend >= 0) continue;
                    double d = Math.Sqrt(Sq(a.liberty - b.liberty) + Sq(a.activity - b.activity) + Sq(a.equality - b.equality));
                    double score = (b.group == a.group ? 40 : 0) + (a.club == b.club ? 20 : 0) - d * 0.2;
                    if (score > bestScore) { bestScore = score; match = b.id; }
                }
                if (match < 0) continue;
                a.friend = match;
                W.students[match].friend = a.id;
            }
        }

        void MakeDeep(Student s)
        {
            s.tier = 2;
            if (s.traits == null || s.traits.Length < 3)
            {
                string kind = s.room >= 0 && s.room < W.rooms.Count ? W.rooms[s.room].kind : "regular";
                PeopleSystem.AssignPersonality(_rng, s, kind);
            }
        }

        // ================= ครู =================

        void BuildTeachers()
        {
            int progressive = GameCatalog.ProgressiveShare + _profile.Delta("teachers.progressive");
            // ครูประจำวิชาทุกชั้น (วิชาหลักชั้นละ 3 คน วิชาอื่นชั้นละ 2 คน + ครูเฉพาะห้อง EP และ STEM) แล้วค่อยครูตำแหน่งพิเศษ
            for (int g = 1; g <= GameCatalog.Grades; g++) AddGradeTeachers(g, progressive, null);
            foreach (string role in GameCatalog.TeacherRoles) W.teachers.Add(NewTeacher(W.teachers.Count, role, "", progressive));
            AssignRoomTeachers(W, _rng, -1);

            for (int i = 0; i < ReserveTeachersCount; i++)
            {
                string subj = GameCatalog.Subjects[i % GameCatalog.Subjects.Length];
                W.reserveTeachers.Add(NewTeacher(-1 - i, "subject", subj, progressive));
            }
        }

        /// <summary>
        /// สร้างครูประจำวิชาของชั้น g ให้ครบโควตา (ครูที่มีอยู่แล้วของชั้นนั้นนับรวม) · existing = ครูเดิมจากเซฟเก่าที่ย้ายมาเป็นครูชั้นนี้
        /// </summary>
        void AddGradeTeachers(int g, int progressive, Dictionary<string, Teacher> existing)
        {
            foreach (string subject in GameCatalog.Subjects)
            {
                int want = Array.IndexOf(GameCatalog.CoreSubjects, subject) >= 0 ? GameCatalog.TeachersPerGradeCore : GameCatalog.TeachersPerGradeOther;
                int have = W.teachers.Count(t => t.role == "subject" && t.subject == subject && t.grade == g && t.program == "");
                if (existing != null && existing.TryGetValue(subject, out var old) && old.grade == 0)
                {
                    old.grade = g;
                    have++;
                }
                for (int i = have; i < want; i++) W.teachers.Add(GradeTeacher(g, subject, "", progressive));
            }
            foreach (string subject in GameCatalog.EpSubjects)
                if (!W.teachers.Any(t => t.grade == g && t.subject == subject && t.program == "ep")) W.teachers.Add(GradeTeacher(g, subject, "ep", progressive));
            foreach (string subject in GameCatalog.StemSubjects)
                if (!W.teachers.Any(t => t.grade == g && t.subject == subject && t.program == "stem")) W.teachers.Add(GradeTeacher(g, subject, "stem", progressive));
        }

        Teacher GradeTeacher(int g, string subject, string program, int progressive)
        {
            var t = NewTeacher(W.teachers.Count, "subject", subject, progressive);
            t.grade = g;
            t.program = program;
            return t;
        }

        /// <summary>
        /// จัดครูประจำวิชาให้ทุกห้อง: ห้องในชั้นแบ่งเป็นช่วงติดกันตามจำนวนครูของวิชานั้น (ห้อง EP และ STEM ใช้ครูเฉพาะในวิชาของโครงการ)
        /// ครูประจำชั้นเลือกจากครูที่สอนห้องนั้น ไม่ซ้ำกันในชั้น · keepRoom = ห้องที่คงครูประจำชั้นเดิมไว้ (ห้องผู้เล่นตอนย้ายเซฟเก่า)
        /// </summary>
        static void AssignRoomTeachers(World w, Random rng, int keepRoom)
        {
            int n = GameCatalog.Subjects.Length;
            for (int g = 1; g <= GameCatalog.Grades; g++)
            {
                var rooms = w.rooms.Where(r => r != null && r.grade == g).OrderBy(r => r.number).ToList();
                var regular = rooms.Where(r => r.kind == "regular").ToList();
                var usedHomeroom = new HashSet<int>();
                foreach (var r in rooms)
                    if (r.id == keepRoom && r.homeroomTeacher >= 0) usedHomeroom.Add(r.homeroomTeacher);

                foreach (var r in rooms)
                {
                    if (r.subjectTeachers == null || r.subjectTeachers.Length != n) r.subjectTeachers = Enumerable.Repeat(-1, n).ToArray();
                    for (int si = 0; si < n; si++)
                    {
                        string subject = GameCatalog.Subjects[si];
                        string program = r.kind == "ep" && Array.IndexOf(GameCatalog.EpSubjects, subject) >= 0 ? "ep"
                            : r.kind == "stem" && Array.IndexOf(GameCatalog.StemSubjects, subject) >= 0 ? "stem" : "";
                        var pool = w.teachers.Where(t => t.role == "subject" && t.subject == subject && t.grade == g && t.program == program)
                            .OrderBy(t => t.id).ToList();
                        if (pool.Count == 0) continue;
                        // ห้องพิเศษที่ไม่มีครูเฉพาะวิชานี้ นับเป็นห้องท้ายช่วงของครูห้องปกติ
                        int idx = program != "" ? 0
                            : r.kind == "regular" ? regular.IndexOf(r) * pool.Count / Math.Max(1, regular.Count)
                            : pool.Count - 1;
                        if (r.subjectTeachers[si] < 0) r.subjectTeachers[si] = pool[Math.Min(idx, pool.Count - 1)].id;
                    }
                }

                foreach (var r in rooms)
                {
                    if (r.id == keepRoom && r.homeroomTeacher >= 0) continue;
                    var cands = r.subjectTeachers.Where(id => id >= 0).OrderBy(_ => rng.Next()).ToList();
                    int pick = -1;
                    foreach (int id in cands) if (!usedHomeroom.Contains(id)) { pick = id; break; }
                    if (pick < 0 && cands.Count > 0) pick = cands[0];
                    r.homeroomTeacher = pick;
                    if (pick >= 0) usedHomeroom.Add(pick);
                }
            }
        }

        /// <summary>
        /// ผู้เล่นรู้จักครูประจำวิชาทุกวิชาของห้องตัวเอง (ครูประจำชั้นสนิทกว่าตั้งแต่แรก) · ครูที่เคยรู้จักจากชั้นก่อนคงความสัมพันธ์เดิมไว้
        /// เรียกตอนจัดห้องครั้งแรกและตอนเลื่อนชั้น
        /// </summary>
        public static void LinkRoomTeachers(GameState state, Room room)
        {
            if (room?.subjectTeachers == null) return;
            foreach (int tid in room.subjectTeachers.Distinct())
            {
                if (tid < 0 || tid >= state.world.teachers.Count) continue;
                bool homeroom = tid == room.homeroomTeacher;
                var rel = PeopleSystem.FindTeacherRelation(state, tid);
                if (rel == null)
                {
                    state.relations.Add(new Relation
                    {
                        teacher = tid,
                        close = homeroom ? 25 : GameCatalog.RelationStart,
                        trust = GameCatalog.TeacherTrust, respect = GameCatalog.TeacherTrust, known = true,
                        unlockedMask = homeroom ? 3 : 1,
                    });
                }
                else
                {
                    rel.known = true;
                    if (homeroom) { rel.close = Math.Max(rel.close, 25); rel.unlockedMask |= 3; }
                }
            }
        }

        /// <summary>
        /// เซฟเก่าที่มีครูประจำวิชาแค่วิชาละ 1 คน: ครูเดิมกลายเป็นครูของชั้นที่ผู้เล่นอยู่และสอนห้องผู้เล่น (ความสนิทเดิมไม่หาย)
        /// แล้วสร้างครูที่ขาดให้ครบทุกชั้น ครูใหม่ต่อท้ายรายการ id เดิมจึงไม่เปลี่ยน
        /// </summary>
        public static void EnsureTeacherStaff(GameState state)
        {
            var w = state?.world;
            if (w?.rooms == null || w.teachers == null || state.character == null) return;
            int n = GameCatalog.Subjects.Length;
            if (w.rooms.All(r => r == null || (r.subjectTeachers != null && r.subjectTeachers.Length == n && r.subjectTeachers.All(id => id >= 0 && id < w.teachers.Count))))
                return;

            var gen = new WorldGenerator(state, 0x7EAC);
            foreach (var t in w.teachers) gen._usedFullNames.Add(t.firstTh + " " + t.lastTh);
            int progressive = GameCatalog.ProgressiveShare + gen._profile.Delta("teachers.progressive");
            var myRoom = w.playerRoom >= 0 && w.playerRoom < w.rooms.Count ? w.rooms[w.playerRoom] : null;
            int myGrade = myRoom?.grade ?? 1;

            var legacy = new Dictionary<string, Teacher>();
            foreach (var t in w.teachers)
                if (t.role == "subject" && t.grade == 0 && !legacy.ContainsKey(t.subject)) legacy[t.subject] = t;

            for (int g = 1; g <= GameCatalog.Grades; g++) gen.AddGradeTeachers(g, progressive, g == myGrade ? legacy : null);

            // ห้องผู้เล่นคงครูเดิมไว้ทุกวิชา
            if (myRoom != null)
            {
                myRoom.subjectTeachers = Enumerable.Repeat(-1, n).ToArray();
                for (int si = 0; si < n; si++)
                    if (legacy.TryGetValue(GameCatalog.Subjects[si], out var old)) myRoom.subjectTeachers[si] = old.id;
            }
            AssignRoomTeachers(w, gen._rng, myRoom?.id ?? -1);
        }

        Teacher NewTeacher(int id, string role, string subject, int progressiveShare)
        {
            bool female = _rng.Next(100) < 60;
            string prov = SchoolProvince();
            bool deepSouth = IsDeepSouth(prov);
            bool isSouth = deepSouth || SchoolRegion() == "south";
            string origin = _school.Get("religion") == "islam" && _rng.NextDouble() < 0.70 ? "muslim"
                : deepSouth && _rng.NextDouble() < 0.55 ? "muslim"
                : isSouth && _rng.NextDouble() < 0.18 ? "muslim"
                : _rng.NextDouble() < 0.03 ? "muslim" : "general";

            (string th, string roman) first = default, last = default;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                first = PickContextualFirst(female, origin, isSouth, false);
                last = origin == "muslim" && _rng.NextDouble() < 0.7 ? Pick(RandomNames.MuslimLast) : Pick(RandomNames.Last);
                if (_usedFullNames.Add(first.th + " " + last.th)) break;
            }

            bool progressive = _rng.Next(100) < progressiveShare;
            int lean = progressive ? 40 : -30;
            return new Teacher
            {
                id = id, gender = female ? "female" : "male",
                firstTh = first.th, lastTh = last.th, firstEn = first.roman, lastEn = last.roman,
                role = role, subject = subject,
                temper = Pick(GameCatalog.Tempers),
                progressive = progressive ? 1 : 0,
                liberty = Clamp((int)Math.Round(lean + Gauss() * 25), -100, 100),
                activity = Clamp((int)Math.Round(Gauss() * 35), -100, 100),
                equality = Clamp((int)Math.Round(lean * 0.6 + Gauss() * 25), -100, 100),
            };
        }

        /// <summary>ดึง NPC สำรองเข้าห้องเรียนจริงในอนาคต (เด็กย้ายเข้า นักเรียนแลกเปลี่ยน อีเวนต์พิเศษ)</summary>
        public static Student ActivateReserveStudent(GameState state, int targetRoomId, string preferredKind = null)
        {
            if (state?.world?.reserveStudents == null || state.world.reserveStudents.Count == 0) return null;
            if (targetRoomId < 0 || targetRoomId >= state.world.rooms.Count) return null;
            var room = state.world.rooms[targetRoomId];

            int idx = -1;
            if (!string.IsNullOrEmpty(preferredKind))
                idx = state.world.reserveStudents.FindIndex(s => s.grade == room.grade && s.reserveKind == preferredKind);
            if (idx < 0)
                idx = state.world.reserveStudents.FindIndex(s => s.grade == room.grade);
            if (idx < 0)
                idx = 0;

            var student = state.world.reserveStudents[idx];
            state.world.reserveStudents.RemoveAt(idx);
            student.id = state.world.students.Count;
            student.room = room.id;
            student.grade = room.grade;
            student.reserveKind = "";
            student.trackId = room.trackId;
            student.aptitudes = SubjectAptitude.EvaluateNpc(state.seed, student.id, student.group,
                student.traits, student.mbti, student.club, student.wealth, room.kind);
            student.subArchetype = CliqueSystem.InferSubArchetype(state, student);
            state.world.students.Add(student);
            GrowthSystem.Initialize(state, student);
            if (state.placed) NpcLifeSystem.EnsureStudentLives(state);
            HostilitySystem.AssignToxicArchetypeForStudent(state, student);
            room.studentCount++;

            if (state.placed && PeopleSystem.FindStudentRelation(state, student.id) == null)
            {
                state.relations.Add(new Relation
                {
                    student = student.id,
                    close = room.id == state.world.playerRoom ? GameCatalog.RelationStart : 0,
                    trust = GameCatalog.RelationStart,
                    respect = GameCatalog.RelationStart,
                    known = false,
                });
            }
            return student;
        }

        /// <summary>สร้างนักเรียน ม.1 รุ่นใหม่เข้าห้อง ม.1/1–ม.1/15 เมื่อเริ่มต้นปีการศึกษาใหม่ (คง id นักเรียนเดิมทุกคน)</summary>
        public static void SpawnIncomingGrade1(GameState state, int yearSalt)
        {
            if (state?.world?.rooms == null || state.world.students == null) return;
            var gen = new WorldGenerator(state, 9001 + yearSalt * 313);
            foreach (var s in state.world.students)
                if (s != null && !string.IsNullOrEmpty(s.firstTh))
                    gen._usedFullNames.Add(s.firstTh + " " + s.lastTh);

            double[] wealth = gen.WealthShares();
            double[] groups = gen.GroupShares();
            int nerd = Array.IndexOf(CreationCatalog.Groups, "nerd");

            foreach (var room in state.world.rooms)
            {
                if (room == null || room.grade != 1) continue;
                var tilt = GameCatalog.RoomWealthTilt(room.number);
                var roomWealth = tilt == null ? wealth : wealth.Select((v, i) => v * tilt[i]).ToArray();
                var roomGroups = groups;
                if (room.kind == "stem")
                {
                    roomGroups = (double[])groups.Clone();
                    roomGroups[nerd] *= 2.5;
                }
                var nicks = new HashSet<string>();
                var addedIds = new List<int>(GameCatalog.StudentsPerRoom);
                room.firstStudent = state.world.students.Count;
                for (int i = 0; i < GameCatalog.StudentsPerRoom; i++)
                {
                    var ns = gen.Npc(room.id, 1, room.number, room.kind, roomWealth, roomGroups, nicks, state.world.students.Count, "");
                    ns.color = -1;
                    ns.party = -1;
                    ns.loyalty = 0;
                    ns.club = "";
                    nicks.Add(ns.nickTh);
                    state.world.students.Add(ns);
                    GrowthSystem.Initialize(state, ns);
                    HostilitySystem.AssignToxicArchetypeForStudent(state, ns);
                    addedIds.Add(ns.id);
                }
                room.studentCount = addedIds.Count;
                gen.PairFriends(addedIds);
            }
            NpcLifeSystem.EnsureStudentLives(state);
        }

        // ================= พรรค =================

        void BuildParties()
        {
            foreach (var def in GameCatalog.Parties) W.parties.Add(new Party { id = def.Id });

            // NPC ยังไม่มีระบบเลือกพรรคการเมืองของตัวเองในตอนนี้ ปล่อย party = -1 และกรอบว่างไว้ก่อน
            W.actingPresidentId = -1;

            // รุ่นพี่พี่เลี้ยง: ม.5 เลือกตามบรรยากาศโรงเรียนโดยไม่บังคับให้เหมือนตัวละครผู้เล่น
            var seniors = W.students.Where(s => s.grade == 5 && s.tier == 0).ToList();
            string focus = _school.Get("focus");
            int focusGroup = focus == "academic" ? Array.IndexOf(CreationCatalog.Groups, "nerd")
                : focus == "sports" ? Array.IndexOf(CreationCatalog.Groups, "jock") : -1;
            var mentor = (focusGroup >= 0 && _rng.NextDouble() < 0.5 ? seniors.Where(s => s.group == focusGroup).OrderBy(_ => _rng.Next()).FirstOrDefault() : null)
                ?? Pick(seniors);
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
            NpcLifeSystem.EnsureStudentLives(state);
            HostilitySystem.EnsureToxicNpcs(state);
        }

        void PlaceInto(Room room)
        {
            var seats = Enumerable.Range(room.firstStudent, room.studentCount).Select(id => W.students[id])
                .Where(s => s.tier == 0 && s.party < 0).ToList();
            var me = Pick(seats);
            if (me.friend >= 0) W.students[me.friend].friend = -1;
            FillPlayer(me);
            W.playerRoom = room.id;
            RoomItemSystem.Ensure(State);
            SchoolRoomsSystem.EnsureAll(State);
            State.player.studentId = me.id;
            State.player.allowanceCut = GameCatalog.AllowanceCut(room.kind);
            State.player.money = TurnEngine.Allowance(State);

            var deep = PickDeepClassmates(room, me);
            EnsureTeacherStaff(State);
            var homeroom = room.homeroomTeacher >= 0 && room.homeroomTeacher < W.teachers.Count
                ? W.teachers[room.homeroomTeacher]
                : W.teachers[room.subjectTeachers[0]];
            room.homeroomTeacher = homeroom.id;
            LinkRoomTeachers(State, room);
            State.placed = true;
            me.growth = null; // This seat no longer belongs to its generated NPC.
            me.style = null;
            GrowthSystem.Initialize(State, me);
            State.study.trackId = room.trackId;
            StudyPlan.Ensure(State);
            StudyPlan.ApplyPlacementAptitudeDoubt(State);
            ClubSystem.InitializeSchoolClubs(State);
            State.player.energyMax = TurnEngine.EnergyMax(State, 0);
            State.player.energy = State.player.energyMax;
            FirstDay(room, homeroom, deep);
        }

        /// <summary>
        /// เพื่อนร่วมห้อง 8 คนที่มีนิสัยครบ: กระจายทุกกลุ่มตามสัดส่วนจริงของห้องและตั้งค่าโรงเรียน (ไม่ล็อกให้เหมือนตัวผู้เล่น)
        /// </summary>
        List<Student> PickDeepClassmates(Room room, Student me)
        {
            var classmates = Enumerable.Range(room.firstStudent, room.studentCount)
                .Where(id => id != me.id).Select(id => W.students[id]).ToList();
            Shuffle(classmates);
            var deep = new List<Student>();
            var allGroups = Enumerable.Range(0, CreationCatalog.Groups.Length).ToList();
            Shuffle(allGroups);
            foreach (int g in allGroups)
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
            Shuffle(deep);
            foreach (var s in deep) MakeDeep(s);

            int closeness = _profile.Delta("classmate.closeness");
            foreach (var s in classmates)
            {
                int start = GameCatalog.RelationStart;
                int order = deep.IndexOf(s);
                bool known = order >= 0 && order < GameCatalog.KnownAtStart;
                State.relations.Add(new Relation
                {
                    student = s.id,
                    close = Clamp(start + closeness + (s.group == me.group ? GameCatalog.RelationSameGroup : 0), 0, 100),
                    trust = start, respect = start,
                    known = known,
                    unlockedMask = known ? 11 : 0,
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

        sealed class Deck<T>
        {
            readonly List<T> _items;
            readonly Random _rng;
            int _pos;

            public Deck(IEnumerable<T> source, Random rng)
            {
                _items = source.ToList();
                _rng = rng;
                Shuffle();
            }

            public T Next()
            {
                if (_pos >= _items.Count) Shuffle();
                return _items[_pos++];
            }

            void Shuffle()
            {
                for (int i = _items.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    (_items[i], _items[j]) = (_items[j], _items[i]);
                }
                _pos = 0;
            }
        }
    }
}
