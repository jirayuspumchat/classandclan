using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ตรวจห้องพักครูและฝ่ายวิชาการ (docs/zone1-rooms.md ส่วนที่ 5) โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Staff Room หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// </summary>
    public static class StaffRoomChecks
    {
        static readonly string[] Languages = { "th", "en", "id", "zh-TW", "fil" };
        const string Room = PlaceCatalog.PlaceTeachersRoom;

        [MenuItem("Class and Clan/Validate Staff Room")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[StaffRoomChecks] " + f);
            Debug.Log($"[StaffRoomChecks] passed {passed}, failed {failures.Count}");
        }

        static GameState NewGame(int seed)
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ทดสอบ";
            c.lastName = "ห้องพักครู";
            c.nickname = "เทส";
            c.gender = "female";
            c.lgbtq = "";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 5;
            c.groupPoints[3] = 5;
            c.school = School.SchoolSettings.CreateDefault();
            var s = WorldGenerator.Generate(c, seed);
            WorldGenerator.Place(s, 1);
            Refill(s);
            return s;
        }

        static void Refill(GameState s)
        {
            s.player.energyMax = Math.Max(s.player.energyMax, 60);
            s.player.energy = 60;
            s.player.fatigue = 30;
            s.player.happiness = 50;
            s.player.conduct = 80;
            StudyPlan.Ensure(s);
            s.study.studyEnergySpent = 0;
            StudyPlan.RefreshStudyEnergy(s);
        }

        static void SetZone(GameState s, RoomSubZone zone, int condition)
        {
            foreach (var x in RoomItemSystem.EnsureOwn(s, Room).items)
                if (RoomItemSystem.DefOf(x).SubZone == zone) RoomItemSystem.SetCondition(x, condition);
            RoomItemSystem.ComputeRoomCondition(s, Room);
        }

        static void SetAll(GameState s, int condition)
        {
            foreach (var x in RoomItemSystem.EnsureOwn(s, Room).items) RoomItemSystem.SetCondition(x, condition);
            RoomItemSystem.ComputeRoomCondition(s, Room);
        }

        static void SetItem(GameState s, string id, int condition)
        {
            RoomItemSystem.SetCondition(RoomItemSystem.EnsureOwn(s, Room).items.Find(x => x.id == id), condition);
            RoomItemSystem.ComputeRoomCondition(s, Room);
        }

        static readonly GameState[] Pool = new GameState[4];

        /// <summary>
        /// ห้องสภาพกลาง ๆ ไม่มีโซนไหนให้โบนัสหรือโทษ
        /// เมล็ด 500 ขึ้นไปใช้กับการนับโอกาส จึงใช้โลก 4 โลกซ้ำแล้วล้างข้อมูลผู้เล่นแทนการสร้างใหม่ทุกครั้ง (ลูกเต๋าทอยจากเมล็ดของเซฟ)
        /// </summary>
        static GameState Plain(int seed)
        {
            GameState s;
            if (seed < 500) s = NewGame(seed);
            else
            {
                s = Pool[seed % Pool.Length] ??= NewGame(seed);
                s.seed = seed;
                s.clock.week = 1;
                s.clock.day = 0;
                s.study = new StudyState();
                s.places = new PlaceState();
                s.relations.Clear();
                s.studentRelIndex = null;
                s.studentRelIndexCount = -1;
                s.player.suspicion = 0;
                s.player.recognition = 10;
                s.player.money = 100;
                Refill(s);
            }
            SetAll(s, 60);
            StaffRoomSystem.TakeNotices(s);
            return s;
        }

        static TermReport Report(int term, string grade, int score)
        {
            int n = GameCatalog.Subjects.Length;
            return new TermReport
            {
                term = term, grade = 1, scores = Enumerable.Repeat(score, n).ToArray(), grades = Enumerable.Repeat(grade, n).ToArray(),
                halfCredits = Enumerable.Repeat(2, n).ToArray(), skips = new int[n], maxSkips = new int[n], totalScore = score * n,
            };
        }

        static StaffDesk Desk(GameState s, bool present) => StaffRoomSystem.Desks(s).FirstOrDefault(d => d.Present == present && d.Subject >= 0 && !d.Homeroom);
        static PlaceOccupant Occ(GameState s, Teacher t) => PlaceNpcPresence.GetOccupants(s, Room).First(o => o.IsTeacher && o.Teacher.id == t.id);

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            Array.Clear(Pool, 0, Pool.Length);
            void Check(bool ok, string msg)
            {
                count++;
                if (!ok) failures.Add(msg);
            }

            // ===== ข้อมูล =====
            var items = RoomItemCatalog.All.Where(d => d.PlaceId == Room).ToList();
            Check(items.Count == 34, "34 staff room items, got " + items.Count);
            Check(CommonRoomZones.Of(Room).Length == 6 && items.Select(d => d.SubZone).Distinct().Count() == 6
                && items.All(d => CommonRoomZones.PlaceOf(d.SubZone) == Room), "staff room items use the six zones");
            Check(items.All(d => RoomDamageCatalog.CausesOf(d.Id).FirstOrDefault()?.IsWear == true), "each item wears out over time first");
            Check(items.SelectMany(d => RoomDamageCatalog.CausesOf(d.Id)).All(k => RoomDamageCatalog.RepairFor(k.Id) != null), "each cause has a repair");
            foreach (var d in items)
            {
                int uses = RoomDamageCatalog.Interactions.Count(a => a.Item == d.Id);
                if (StaffRoomCatalog.Untouchable(d.Id)) Check(uses == 0 && !RoomDamageCatalog.RiskyOf(d.Id).Any(), d.Id + " can't be touched at all");
                else Check(uses >= 2, d.Id + " has uses");
            }
            var topics = StaffRoomCatalog.Topics;
            Check(topics.Count == 10 && topics.Select(t => t.Id).Distinct().Count() == 10 && topics.All(t => t.Axis is >= 0 and <= 2)
                && Enumerable.Range(0, 3).All(a => topics.Count(t => t.Axis == a) >= 3), "10 topics over three axes");
            Check(StaffRoomCatalog.LevelOf(RoomSubZone.TrCounter) == 0 && StaffRoomCatalog.LevelOf(RoomSubZone.TrWaiting) == 0
                && StaffRoomCatalog.LevelOf(RoomSubZone.TrDesks) == 1 && StaffRoomCatalog.LevelOf(RoomSubZone.TrLounge) == 2, "zone access levels");

            // ===== ข้อความ =====
            var need = new HashSet<string>();
            foreach (var d in items) need.Add("game.room.item." + d.Id);
            foreach (var k in items.SelectMany(d => RoomDamageCatalog.CausesOf(d.Id))) { need.Add("game.room.cause." + k.Id); need.Add("game.room.repair." + k.Repair); }
            foreach (var a in RoomDamageCatalog.Interactions.Where(a => items.Any(d => d.Id == a.Item))) need.Add("game.room.int." + a.Id);
            foreach (var r in RoomDamageCatalog.Risky.Where(r => items.Any(d => d.Id == r.Item))) need.Add("game.room.risky." + r.Id);
            foreach (var z in CommonRoomZones.Of(Room))
            {
                need.Add("game.room.zone." + z);
                need.Add(RoomInteractSystem.ZoneImpactKey(z));
                for (int t = -1; t <= 1; t++) need.Add(RoomPillarSystem.ZoneEffectKey(z, t));
            }
            void Staff(params string[] keys) { foreach (string k in keys) need.Add("game.staff." + k); }
            foreach (var t in topics) Staff("topic." + t.Id, "topic." + t.Id + ".0", "topic." + t.Id + ".1");
            foreach (string temper in GameCatalog.Tempers) Staff("desk." + temper);
            foreach (string e in StaffRoomCatalog.Errands) Staff("errand." + e, "feed.errand." + e);
            foreach (PaperKind k in Enum.GetValues(typeof(PaperKind))) Staff("paper." + k, "paper." + k + ".sub", "res." + k);
            for (int axis = 0; axis < 3; axis++) Staff("side." + axis + ".0", "side." + axis + ".1", "side." + axis + ".none");
            Staff("mood.Good", "mood.Busy", "mood.Cross", "level.0", "level.1", "level.2", "level.conduct", "gift.0", "gift.1", "gift.2", "res.Extend.no", "res.Recheck.no",
                "fix.zero", "fix.incomplete", "fix.ms", "fix.activity", "topic_side.0", "topic_side.1", "stand.0.good", "stand.0.bad", "stand.1.good", "stand.1.bad",
                "choice.Support.0", "choice.Support.1", "res.topic.Listen", "res.topic.Support.0", "res.topic.Support.1", "res.topic.Tell", "res.topic.Tell.caught", "why.level1", "why.level2");
            need.Add("game.place.doing.teacher_deputy");
            string scripts = Path.GetFullPath(Path.Combine(locDir, "../../Scripts/Game"));
            if (Directory.Exists(scripts))
                foreach (string file in Directory.GetFiles(scripts, "*.cs"))
                {
                    string code = File.ReadAllText(file);
                    foreach (Match m in Regex.Matches(code, "\"(game\\.staff\\.[A-Za-z0-9_.]*[A-Za-z0-9_])\"")) if (!m.Groups[1].Value.EndsWith("why.level")) need.Add(m.Groups[1].Value);
                    foreach (Match m in Regex.Matches(code, "StaffText\\(\"([A-Za-z0-9_.]*[A-Za-z0-9_])\"[,)]")) need.Add("game.staff." + m.Groups[1].Value);
                }
            Check(need.Count > 400, "staff room text keys were collected, got " + need.Count);
            Dictionary<string, string> thai = null;
            foreach (string lang in Languages)
            {
                var table = FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, lang, "game.json")));
                thai ??= table;
                foreach (string key in need) Check(table.TryGetValue(key, out string v) && v.Length > 0, $"[{lang}] missing {key}");
                foreach (var kv in table.Where(kv => kv.Key.StartsWith("game.staff.") || need.Contains(kv.Key)))
                {
                    if (kv.Key.StartsWith("game.staff.")) Check(need.Contains(kv.Key), $"[{lang}] unused text {kv.Key}");
                    if (kv.Value.Contains("\u00b7")) Check(false, $"[{lang}] middle dot in {kv.Key}");
                    string args(string t) => string.Join(",", Regex.Matches(t, "\\{\\d\\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(a => a));
                    // "มผ" เป็นผลของกิจกรรม ไม่มีชื่อวิชา
                    Check(thai.TryGetValue(kv.Key, out string th) && args(th) == args(kv.Value), $"[{lang}] arguments differ in {kv.Key}");
                }
            }

            // ===== โต๊ะครู =====
            var s = Plain(11);
            Check(RoomItemSystem.EnsureOwn(s, Room).items.Count == 34, "the staff room is built with its 34 items");
            Check(CommonRoomSystem.WeeklyBudget(s, Room) is 160 or 200 or 240, "weekly upkeep budget, got " + CommonRoomSystem.WeeklyBudget(s, Room));
            var homeroom = PlaceSystem.FindHomeroomTeacher(s, out _);
            var deputy = CommonRoomSystem.Caretaker(s, Room);
            Check(homeroom != null && deputy != null && deputy.role == "deputy_academic", "the deputy for academics looks after the room");
            var absent = new Dictionary<int, HashSet<int>>();
            var here = new List<int>();
            for (int turn = 0; turn < 60; turn++)
            {
                s.clock.week = turn / 3 + 1;
                s.clock.day = turn % 3;
                var desks = StaffRoomSystem.Desks(s);
                Check(desks.Select(d => d.Teacher.id).Distinct().Count() == desks.Count, "one desk per teacher");
                int myGrade = PlaceSystem.SafeMyRoom(s).grade;
                var elsewhere = new[] { CommonRoomSystem.Caretaker(s, PlaceCatalog.PlaceLibrary).id, CommonRoomSystem.Caretaker(s, PlaceCatalog.PlaceLab).id };
                var expected = s.world.teachers.Where(t => t.role == "subject" && t.grade == myGrade && !elsewhere.Contains(t.id)).Select(t => t.id).ToList();
                Check(expected.Count >= 20 && expected.All(id => desks.Exists(d => d.Teacher.id == id)) && desks.Count >= expected.Count + 1 && desks.Count <= expected.Count + 3, "every teacher of the grade has a desk, got " + desks.Count);
                here.Add(desks.Count(d => d.Present));
                Check(desks.SkipWhile(d => !d.Other).All(d => d.Other), "teachers who don't teach you come last");
                var rows = PlaceNpcPresence.GetOccupants(s, Room);
                int firstOther = rows.FindIndex(o => desks.Exists(d => d.Other && d.Teacher.id == o.Teacher.id));
                Check(firstOther < 0 || rows.Skip(firstOther).All(o => desks.Exists(d => d.Other && d.Teacher.id == o.Teacher.id)), "the people list keeps your own teachers first");
                Check(desks.First(d => d.Teacher.id == homeroom.id).Present && desks.First(d => d.Teacher.id == deputy.id).Present, "the homeroom teacher and the deputy are always in");
                Check(PlaceNpcPresence.GetOccupants(s, Room).Select(o => o.Teacher.id).OrderBy(i => i).SequenceEqual(desks.Where(d => d.Present).Select(d => d.Teacher.id).OrderBy(i => i)), "the people list matches the desks");
                foreach (var d in desks.Where(d => !d.Present))
                {
                    if (!absent.TryGetValue(d.Teacher.id, out var days)) absent[d.Teacher.id] = days = new HashSet<int>();
                    days.Add(s.clock.day);
                    Check(d.NextDay != s.clock.day, "an absent teacher comes back on another day");
                }
            }
            Check(absent.Count > 0 && absent.Values.All(d => d.Count == 1), "each subject teacher is away on one fixed day");
            Check(here.Average() is >= 13 and <= 19, "about two thirds of the desks are taken, got " + here.Average());

            // ครูในชั้นที่ไม่ได้สอนผู้เล่นตอบวิชาของตัวเอง ติวตัวต่อตัวไม่ได้
            s = Plain(12);
            s.clock.week = 3;
            var otherDesk = StaffRoomSystem.Desks(s).First(d => d.Other && d.Present);
            int own = PlaceNpcPresence.SubjectIndexOf(otherDesk.Teacher.subject), knew = s.study.understanding[own] = 30;
            s.player.energy = 100;
            var answered = PlaceSystem.Run(s, PlaceCatalog.ActTeachersConsult, Occ(s, otherDesk.Teacher));
            Check(answered.Ok && s.study.understanding[own] == knew + 5, "another teacher of the grade answers about their own subject");
            Check(!PlaceSystem.CanRun(s, PlaceCatalog.FindPlace(Room).Actions.First(a => a.Id == PlaceCatalog.ActTeachersClinic), Occ(s, otherDesk.Teacher), out _), "only your own teacher tutors you");

            // ===== อารมณ์ =====
            int[] Moods(Action<GameState> setup, int week = 3)
            {
                var n = new int[4];
                for (int seed = 0; seed < 14; seed++)
                {
                    var g = Plain(500 + seed);
                    setup(g);
                    g.clock.week = week;
                    for (int day = 0; day < 3; day++) { g.clock.day = day; foreach (var t in g.world.teachers) n[(int)StaffRoomSystem.Mood(g, t)]++; }
                }
                int all = n.Sum();
                return n.Select(x => x * 100 / Math.Max(1, all)).ToArray();
            }
            bool Near(int[] got, int good, int busy, int cross) => Math.Abs(got[0] - good) <= 6 && Math.Abs(got[2] - busy) <= 6 && Math.Abs(got[3] - cross) <= 5;
            var mood = Moods(_ => { });
            Check(Near(mood, 25, 20, 10), "usual moods, got " + string.Join("/", mood));
            mood = Moods(_ => { }, GameCatalog.MidtermWeekInTerm);
            Check(Near(mood, 25, 40, 10), "exam weeks are busier, got " + string.Join("/", mood));
            mood = Moods(g => { SetZone(g, RoomSubZone.TrDesks, 95); SetZone(g, RoomSubZone.TrLounge, 95); });
            Check(Near(mood, 45, 20, 10), "good desks and lounge cheer teachers up, got " + string.Join("/", mood));
            mood = Moods(g => SetZone(g, RoomSubZone.TrLounge, 10));
            Check(Near(mood, 25, 20, 20), "a poor lounge makes teachers cross, got " + string.Join("/", mood));

            // ช่วยงานครูที่หงุดหงิด วันถัดไปไม่หงุดหงิด · ครูยุ่งติวให้ไม่ได้ · ครูอารมณ์ดีสนิทเพิ่ม
            bool soothed = false, busyBlocked = false, extraClose = false;
            for (int seed = 0; seed < 60 && !(soothed && busyBlocked && extraClose); seed++)
            {
                s = Plain(700 + seed);
                foreach (var occ in PlaceNpcPresence.GetOccupants(s, Room).ToList())
                {
                    var m = StaffRoomSystem.Mood(s, occ.Teacher);
                    if (m == StaffMood.Busy && !busyBlocked)
                    {
                        Check(StaffRoomSystem.ActBlocker(s, PlaceCatalog.ActTeachersClinic, occ.Teacher) == "game.staff.why.busy"
                            && StaffRoomSystem.ActBlocker(s, PlaceCatalog.ActTeachersHelp, occ.Teacher) == null, "a busy teacher can't tutor but takes help");
                        busyBlocked = true;
                    }
                    if ((m != StaffMood.Good || extraClose) && (m != StaffMood.Cross || soothed)) continue;
                    var rel = PeopleSystem.FindOrCreateTeacherRelation(s, occ.Teacher);
                    rel.close = 10;
                    int face = s.places.staff.familiarity;
                    var r = PlaceSystem.Run(s, PlaceCatalog.ActTeachersHelp, occ);
                    Check(r.Ok && s.places.staff.familiarity == face + StaffRoomCatalog.GainHelp, "helping makes your face familiar");
                    if (m == StaffMood.Good) { Check(rel.close == 12, "a teacher in a good mood warms up faster, got " + rel.close); extraClose = true; }
                    else
                    {
                        Check(rel.close == 11, "help still counts when the teacher is cross");
                        for (int k = 0; k < 3; k++) { s.clock.Next(); Check(StaffRoomSystem.Mood(s, occ.Teacher) != StaffMood.Cross, "a teacher you helped isn't cross next time"); }
                        soothed = true;
                    }
                    break;
                }
            }
            Check(soothed && busyBlocked && extraClose, "all moods were tried");

            // งานช่วยครูเปลี่ยนตามวันและของที่ใช้ได้
            var errands = new HashSet<string>();
            for (int seed = 0; seed < 40; seed++) errands.Add(StaffRoomSystem.Errand(Plain(900 + seed), homeroom));
            Check(errands.Count == 4, "all four errands come up");
            for (int seed = 0; seed < 25; seed++)
            {
                s = Plain(900 + seed);
                SetItem(s, "tr_copier", 0);
                SetItem(s, "tr_file_cabinets", 0);
                Check(StaffRoomSystem.Errand(s, homeroom) is "count" or "deliver", "no copying or filing with broken gear");
            }

            // ===== ครูไม่อยู่ที่โต๊ะ =====
            s = Plain(21);
            var away = Desk(s, false);
            for (int seed = 22; away == null; seed++) { s = Plain(seed); away = Desk(s, false); }
            Check(StaffRoomSystem.LeaveNote(s, away.Teacher) && StaffRoomSystem.NoteBlocker(s, away.Teacher) == "game.staff.why.noted", "one note at a time");
            int money = s.player.money = 100, price = StaffRoomCatalog.GiftPrices[StaffRoomSystem.GiftOf(s, away.Teacher)];
            Check(StaffRoomSystem.LeaveGift(s, away.Teacher) == 1 && s.player.money == money - price
                && StaffRoomSystem.GiftBlocker(s, away.Teacher) == "game.staff.why.gifted", "a gift once a week");
            TurnEngine.Advance(s);
            Check(StaffRoomSystem.Desks(s).First(d => d.Teacher.id == away.Teacher.id).Present, "the teacher waits for you after a note");

            // ===== สิทธิ์เข้าเขต =====
            s = Plain(31);
            CommonRoomSystem.Enter(s, Room);
            Check(StaffRoomSystem.Level(s) == 0 && s.places.staff.familiarity == 20, "a new student starts as a stranger");
            string Use(string item) => RoomInteractSystem.Blocker(s, item, -1, RoomDamageCatalog.Interactions.First(a => a.Item == item).Id);
            Check(Use("tr_sofa") == "game.staff.why.level2" && Use("tr_printer") == "game.staff.why.level1" && Use("tr_bench") == null, "zones open with familiarity");
            s.places.staff.familiarity = 35;
            Check(StaffRoomSystem.Level(s) == 1 && Use("tr_printer") == null && Use("tr_sofa") == "game.staff.why.level2", "a familiar face can use the office gear");
            s.places.staff.familiarity = 70;
            Check(StaffRoomSystem.Level(s) == 2 && Use("tr_sofa") == null, "a trusted student can use the lounge");
            Check(StaffRoomSystem.ItemLock(s, "tr_records") == "game.staff.why.records" && StaffRoomSystem.ItemLock(s, "tr_exam_safe") == "game.staff.why.safe", "records and exams stay locked");
            Check(CommonRoomSystem.ReportBlocker(s, "tr_exam_safe") != "game.staff.why.safe", "a locked cabinet can still be reported");
            s.player.conduct = 39;
            Check(StaffRoomSystem.Level(s) == 0 && Use("tr_sofa") == "game.staff.why.conduct", "poor conduct closes the zones");
            s = Plain(32);
            StaffRoomSystem.AddFamiliarity(s, 8);
            StaffRoomSystem.AddFamiliarity(s, 8);
            Check(s.places.staff.familiarity == 30, "familiarity grows 10 a week at most");
            StaffRoomSystem.AddFamiliarity(s, -15);
            Check(s.places.staff.familiarity == 15, "losing it has no limit");

            // เข้าโดยไม่มีธุระ
            s = Plain(33);
            CommonRoomSystem.Enter(s, Room);
            s.study.tasks.Clear();
            s.clock.week = 5;
            int asked = 0;
            for (int day = 0; day < 3; day++)
            {
                s.clock.day = day;
                s.player.energy = 60;
                s.study.tasks.Clear();
                var bench = RoomDamageCatalog.Interactions.First(a => a.Item == "tr_bench");
                RoomInteractSystem.TryInteract(s, "tr_bench", -1, bench.Id);
                if (StaffRoomSystem.TakeNotices(s).Contains("game.staff.note.asked")) asked++;
            }
            Check(asked == 2 && s.places.staff.familiarity == 14, $"the first idle visit is fine, then teachers ask, got {asked} and {s.places.staff.familiarity}");

            // การกระทำเสี่ยง
            var risky = RoomDamageCatalog.Risky.First(r => items.Any(d => d.Id == r.Item && d.SubZone == RoomSubZone.TrLounge));
            int caught = 0, tried = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                s = Plain(1000 + seed);
                CommonRoomSystem.Enter(s, Room);
                s.player.money = 500;
                int conduct = s.player.conduct, sus = s.player.suspicion, cash = s.player.money;
                var o = RoomRiskSystem.TryRisky(s, risky.Item, -1, risky.Id);
                if (!o.Ok) continue;
                tried++;
                Check(o.ConfrontId < 0 && RoomItemSystem.EnsureOwn(s, Room).pendingWitness < 0, "no student witnesses in the staff room");
                if (o.CaughtBy == null) { Check(s.player.conduct == conduct && s.player.money == cash, "nobody saw, nothing lost"); continue; }
                caught++;
                Check(s.player.conduct == conduct - 2 * risky.Severity && o.ConductDelta == -2 * risky.Severity && s.player.suspicion > sus
                    && s.places.staff.familiarity == 5 && s.player.money == cash - o.Paid && (o.Paid == 0 || o.Damaged), "a teacher tells you off at once");
            }
            int seen = Math.Min(95, risky.WitnessChance + 25);
            Check(tried > 40 && Math.Abs(caught * 100 / tried - seen) <= 18, $"caught about {seen}% of the time, got {caught} of {tried}");

            // ===== เอกสาร =====
            s = Plain(41);
            int Wait(PaperKind k) => StaffRoomSystem.Wait(s, k);
            s.clock.week = 3;
            Check(Wait(PaperKind.Cert) == 1 && Wait(PaperKind.Recheck) == 2, "usual waits");
            SetItem(s, "tr_stamp", 0);
            Check(Wait(PaperKind.Cert) == 2, "no stamp, slower papers");
            SetItem(s, "tr_stamp", 60);
            SetItem(s, "tr_form_rack", 0);
            Check(StaffRoomSystem.PaperEnergy(s, PaperKind.Extend) == 3 && StaffRoomSystem.PaperEnergy(s, PaperKind.Cert) == 1, "no forms, more effort");
            SetZone(s, RoomSubZone.TrCounter, 95);
            Check(Wait(PaperKind.Cert) == 1 && Wait(PaperKind.Recheck) == 1, "a good counter is quicker but never same day");
            SetAll(s, 60);
            s.clock.week = GameCatalog.MidtermWeekInTerm;
            Check(Wait(PaperKind.Cert) == 2, "exam weeks are slower");

            // ใบรับรองและทุน
            s = Plain(42);
            Check(StaffRoomSystem.PaperBlocker(s, PaperKind.Cert) == "game.staff.why.no_report", "a certificate needs a report card");
            s.study.reports.Add(Report(1, "3.5", 76));
            s.study.totalHalfCredits = 0;
            s.clock.week = 21;
            s.player.money = 100;
            var cert = StaffRoomSystem.File(s, PaperKind.Cert);
            Check(cert != null && s.player.money == 80 && StaffRoomSystem.PaperBlocker(s, PaperKind.Cert) == "game.staff.why.cert_once", "a certificate costs 20 baht once a term");
            Check(!StaffRoomSystem.PickUp(s, cert).Ok && StaffRoomSystem.ScholarBlocker(s) == "game.staff.why.need_cert", "it isn't ready the same day");
            s.clock.week = 22;
            Check(StaffRoomSystem.PickUp(s, cert).Ok && StaffRoomSystem.HoldsCert(s) && s.places.staff.papers.Count == 0, "pick it up later");
            s.study.reports[0].gpaxX100 = 299;
            Check(StaffRoomSystem.ScholarBlocker(s) == "game.staff.why.gpa", "the scholarship needs a 3.00");
            s.study.reports[0].gpaxX100 = 350;
            s.player.conduct = 79;
            Check(StaffRoomSystem.ScholarBlocker(s) == "game.staff.why.conduct80", "the scholarship needs good conduct");
            s.player.conduct = 80;
            money = s.player.money;
            Check(StaffRoomSystem.ApplyScholar(s) && s.player.money == money + 1000 && !StaffRoomSystem.ApplyScholar(s), "1,000 baht once a term");
            int chance = FutureSystem.ScholarChance(s);
            Check(!StaffRoomSystem.HasUniCert(s), "a first year's certificate doesn't help with university");
            s.places.staff.certGrade = GameCatalog.Grades;
            Check(FutureSystem.ScholarChance(s) == Math.Min(90, chance + 10), "a final-year certificate adds 10 points");

            // คำร้องแก้ผลการเรียน
            s = Plain(43);
            var bad = Report(1, "0", 40);
            s.study.reports.Add(bad);
            s.clock.week = 21;
            StudyPlan.RefillRemedialQueue(s, StudyPlan.RemedialLimit(s));
            int Queue() => s.study.tasks.Count(t => t.isRemedial);
            Check(StudyPlan.RemedialLimit(s) == GameCatalog.RemedialQueueSize && Queue() == 3 && !s.study.tasks.Exists(t => t.isRemedial && t.subject == 7), "three at a time to begin with");
            var last = StudyPlan.OutstandingRemedials(s).Find(i => i.Subject == 7);
            var fix = StudyPlan.RemedialTask(s, last);
            Check(fix != null && fix.isRemedial && fix.subject == 7 && fix.remedialTerm == last.Term && Queue() == 4, "the office opens any grade, even one past the queue");
            Check(StudyPlan.RemedialTask(s, last) == fix && Queue() == 4, "opening it again doesn't add another task");
            s.player.energy = 60;
            Check(StudyPlan.SubmitRemedialQuiz(s, fix.id, 2, 2, true).Ok && StudyPlan.OutstandingRemedials(s).TrueForAll(i => i.Subject != 7), "fixed on the spot, no waiting for papers");
            Check(StudyPlan.RemedialTask(s, last) == null && Queue() == 3, "a fixed grade can't be opened again");
            s.places.staff.papers.Add(new StaffPaper { kind = 1, readyTurn = 0 });
            Check(StaffRoomSystem.Get(s).papers.Count == 0, "old grade-fix requests in a save are dropped");

            // คำร้องเลื่อนส่งโครงงาน
            int approved = 0, filed = 0, chances = 0;
            for (int seed = 0; seed < 120; seed++)
            {
                s = Plain(1200 + seed);
                s.clock.week = 3;
                s.study.tasks.Clear();
                var project = new StudyTask { id = 990, kind = StudyPlan.KindProject, subject = 2, step = 1, maxSteps = 3, dueWeek = 4, dueDay = 1 };
                s.study.tasks.Add(project);
                var paper = StaffRoomSystem.File(s, PaperKind.Extend, 2, 990);
                if (paper == null) { Check(false, "extension filed: " + StaffRoomSystem.PaperBlocker(s, PaperKind.Extend, project)); break; }
                filed++;
                s.clock.day = 1;
                chances += StaffRoomSystem.ExtendChance(s, StudyPlan.TeacherOf(s, "science"));
                var o = StaffRoomSystem.PickUp(s, paper);
                if (o.Approved) approved++;
                Check(project.graceExtended == o.Approved && project.dueDay == (o.Approved ? 2 : 1), "only an approved request moves the date");
            }
            Check(filed > 0 && Math.Abs(approved * 100 - chances) <= filed * 13, $"approvals follow the odds, {approved} of {filed} against {chances / Math.Max(1, filed)}%");
            s = Plain(44);
            s.clock.week = 3;
            s.study.tasks.Clear();
            var due = new StudyTask { id = 991, kind = StudyPlan.KindProject, subject = 2, step = 1, maxSteps = 3, dueWeek = 3, dueDay = 0 };
            s.study.tasks.Add(due);
            Check(StaffRoomSystem.PaperBlocker(s, PaperKind.Extend, due) == "game.staff.why.too_late", "too close to the due date");
            due.dueWeek = 5;
            s.player.conduct = 59;
            Check(StaffRoomSystem.PaperBlocker(s, PaperKind.Extend, due) == "game.staff.why.conduct60", "an extension needs 60 conduct");
            s.player.conduct = 80;
            var science = StudyPlan.TeacherOf(s, "science");
            int usual = StaffRoomSystem.ExtendChance(s, science);
            s.places.staff.groupStanding[1] = 40;
            Check(StaffRoomSystem.ExtendChance(s, science) == Math.Min(95, usual + 20), "progressive friends help requests");
            s.places.staff.groupStanding[1] = -40;
            Check(StaffRoomSystem.ExtendChance(s, science) == Math.Max(10, usual - 20), "progressive critics hurt requests");
            var known = PeopleSystem.FindOrCreateTeacherRelation(s, science);
            known.known = true;
            known.close = known.trust = known.respect = 80;
            known.talkDays = 9;
            Check(StaffRoomSystem.SignsNow(s, due) && StaffRoomSystem.File(s, PaperKind.Extend, 2, due.id) == null, "a close teacher needs no petition");
            s.player.conduct = 40;
            int energy = s.player.energy;
            Check(StaffRoomSystem.PaperBlocker(s, PaperKind.Extend) == null && StaffRoomSystem.ExtendNow(s, due), "a close teacher signs whatever your conduct");
            Check(due.graceExtended && due.dueWeek == 5 && due.dueDay == 1 && s.player.energy == energy - StaffRoomSystem.PaperEnergy(s, PaperKind.Extend) && s.places.staff.papers.Count == 0, "signed at once, one day later, for the paperwork energy");
            Check(!StaffRoomSystem.ExtendNow(s, due) && !StudyPlan.CanRemedialTeacherHelp(s, new StudyTask { isRemedial = true, subject = 2 }), "one favour a term per teacher");

            // คำร้องขอดูคะแนนสอบ
            int back = 0, looked = 0;
            for (int seed = 0; seed < 240; seed++)
            {
                s = Plain(1500 + seed);
                s.clock.week = 11;
                if (seed == 0) Check(StaffRoomSystem.PaperBlocker(s, PaperKind.Recheck) == "game.staff.why.no_exam", "no exam to look at yet");
                s.study.midtermScore[2] = 10;
                StaffRoomSystem.OnExamDone(s, StudyPlan.ExamMidterm);
                bool report = seed % 2 == 1;
                if (report)
                {
                    // รู้ผลแล้วปิดเทอม คะแนนต้องแก้ในสมุดพก
                    s.places.staff.examKind = StudyPlan.ExamFinal;
                    s.study.reports.Add(Report(1, "1.5", 59));
                    s.study.reports[0].gpaX100 = s.study.reports[0].gpaxX100 = 150;
                }
                Check(StaffRoomSystem.ExamScore(s, 2) == (report ? -1 : 10), "the last exam score is shown before the term closes");
                var paper = StaffRoomSystem.File(s, PaperKind.Recheck, 2);
                Check(paper != null && StaffRoomSystem.PaperBlocker(s, PaperKind.Recheck) == "game.staff.why.recheck_once", "one subject a term");
                s.clock.week = 12;
                var o = StaffRoomSystem.PickUp(s, paper);
                looked++;
                if (o.Approved) back++;
                if (!report) Check(s.study.midtermScore[2] == (o.Approved ? 12 : 10), "a marking mistake gives 2 points back");
                else
                {
                    var r = s.study.reports[0];
                    Check(o.Approved ? r.scores[2] == 61 && r.grades[2] == "2" && r.gpaX100 > 150 && r.gpaxX100 == r.gpaX100 && r.totalScore == 59 * 8 + 2
                        : r.scores[2] == 59 && r.grades[2] == "1.5" && r.gpaX100 == 150, "the report card follows the new score, got " + r.scores[2] + " " + r.grades[2] + " " + r.gpaX100 + " " + r.gpaxX100);
                }
            }
            Check(Math.Abs(back * 100 / looked - StaffRoomCatalog.RecheckChance) <= 7, $"mistakes are rare, got {back} of {looked}");

            // ไม่ไปรับ เรื่องยกเลิกเอง
            s = Plain(45);
            s.study.reports.Add(Report(1, "3", 71));
            s.player.money = 100;
            StaffRoomSystem.File(s, PaperKind.Cert);
            for (int i = 0; i < 6; i++) TurnEngine.Advance(s);
            Check(s.places.staff.papers.Count == 1 && s.places.staff.papers[0].announced, "a finished paper waits and is announced");
            for (int i = 0; i < 8; i++) TurnEngine.Advance(s);
            Check(s.places.staff.papers.Count == 0 && !StaffRoomSystem.HoldsCert(s), "nobody came, so it is cancelled");

            // ===== เรื่องที่ครูคุยกัน =====
            int heard = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                s = Plain(1800 + seed);
                StaffRoomSystem.AddFamiliarity(s, 1);
                StaffRoomSystem.LeaveGift(s, homeroom = PlaceSystem.FindHomeroomTeacher(s, out _));
                if (StaffRoomSystem.TopicNow(s) != null) heard++;
            }
            Check(Math.Abs(heard - StaffRoomCatalog.HearNormal) <= 14, $"talk is overheard about 40% of the time, got {heard}");
            SetZone(s, RoomSubZone.TrWaiting, 95);
            Check(StaffRoomSystem.HearChance(s) == 60, "a good bench helps you hear");
            SetZone(s, RoomSubZone.TrWaiting, 10);
            Check(StaffRoomSystem.HearChance(s) == 20, "a poor bench doesn't");

            GameState Talk(int seed)
            {
                var g = Plain(seed);
                g.places.staff.topicId = "hair";
                g.places.staff.topicWeek = g.clock.week;
                g.places.staff.heard = true;
                g.places.staff.topicDone = false;
                return g;
            }
            s = Talk(51);
            var present = StaffRoomSystem.Desks(s).Where(d => d.Present).Select(d => d.Teacher).ToList();
            StaffRoomSystem.Choose(s, TopicChoice.Listen);
            Check(present.All(t => StaffRoomSystem.Knows(s, t, 0) && !StaffRoomSystem.Knows(s, t, 1)) && StaffRoomSystem.TopicDone(s), "listening shows where each teacher stands");
            s = Talk(52);
            present = StaffRoomSystem.Desks(s).Where(d => d.Present).Select(d => d.Teacher).ToList();
            int respect = PeopleSystem.FindOrCreateTeacherRelation(s, present[0]).respect;
            StaffRoomSystem.Choose(s, TopicChoice.Ask, present[0]);
            Check(StaffRoomSystem.Knows(s, present[0], 0) && !StaffRoomSystem.Knows(s, present[1], 0)
                && PeopleSystem.FindOrCreateTeacherRelation(s, present[0]).respect == Math.Min(100, respect + 2), "asking one teacher");
            s = Talk(53);
            StaffRoomSystem.Choose(s, TopicChoice.Support, null, 1);
            Check(StaffRoomSystem.Standing(s, 1) == 5 && StaffRoomSystem.Standing(s, 0) == -4 && s.places.staff.axisLean[0] == 3, "taking a side");
            StaffRoomSystem.Choose(s, TopicChoice.Support, null, 0);
            Check(StaffRoomSystem.Standing(s, 1) == 5, "one choice a week");
            int leaked = 0;
            for (int seed = 0; seed < 100; seed++)
            {
                s = Talk(1900 + seed);
                int fame = s.player.recognition, face = s.places.staff.familiarity;
                bool told = StaffRoomSystem.Choose(s, TopicChoice.Tell);
                if (told) leaked++;
                Check(s.player.recognition == Math.Min(100, fame + 2) && s.places.staff.familiarity == face - (told ? 10 : 0), "gossip makes you known but may cost trust");
            }
            Check(Math.Abs(leaked - 30) <= 14, $"teachers find out about 30% of the time, got {leaked}");

            // ท่าทีของกลุ่มอนุรักษ์กับการโดนเตือน
            s = Plain(54);
            StaffRoomSystem.Get(s);
            Check(StaffRoomSystem.Penalty(s, 4) == 4, "no favours by default");
            s.places.staff.groupStanding[0] = 40;
            Check(StaffRoomSystem.Penalty(s, 4) == 0 && StaffRoomSystem.Penalty(s, 4) == 4, "the first warning of the week is only a warning");
            s.clock.week++;
            Check(StaffRoomSystem.Penalty(s, 4) == 0, "it comes back next week");
            s.places.staff.groupStanding[0] = -40;
            int suspicion = s.player.suspicion;
            Check(StaffRoomSystem.Penalty(s, 4) == 4 && s.player.suspicion >= Math.Min(100, suspicion + 1), "critics watch you more closely");
            s = Plain(55);
            s.places.staff.groupStanding[0] = -7;
            s.places.staff.groupStanding[1] = 1;
            for (int i = 0; i < 3; i++) TurnEngine.Advance(s);
            Check(StaffRoomSystem.Standing(s, 0) == -5 && StaffRoomSystem.Standing(s, 1) == 0, "standing fades by 2 a week");

            // ===== เซฟ =====
            s = Talk(61);
            StaffRoomSystem.Choose(s, TopicChoice.Support, null, 1);
            s.study.reports.Add(Report(1, "3", 71));
            s.player.money = 100;
            StaffRoomSystem.File(s, PaperKind.Cert);
            var copy = JsonUtility.FromJson<PlaceState>(JsonUtility.ToJson(s.places));
            Check(copy.staff != null && copy.staff.familiarity == s.places.staff.familiarity && copy.staff.papers.Count == 1 && copy.staff.groupStanding[1] == 5
                && copy.staff.axisLean[0] == 3 && copy.staff.topicId == "hair", "staff room data survives a save");
            s.places.staff = null;
            s.places.roomInventories = null;
            Check(StaffRoomSystem.Get(s).familiarity == 20 && RoomItemSystem.EnsureOwn(s, Room).items.Count == 34, "an old save gets a staff room");
            for (int i = 0; i < 30; i++) TurnEngine.Advance(s);
            Check(PlaceSystem.BuildingCondition(s, PlaceCatalog.FindPlace(Room)) is > 15 and <= 100, "the room stays usable after ten weeks");

            passed = count - failures.Count;
            return failures;
        }
    }
}
