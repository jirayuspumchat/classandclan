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
    /// ตรวจตัวสร้างโรงเรียนและสมองเดินเทิร์น โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Game World หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// </summary>
    public static class GameWorldChecks
    {
        static readonly string[] Languages = { "th", "en", "fil", "id", "zh-TW" };

        [MenuItem("Class and Clan/Validate Game World")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[GameWorldChecks] " + f);
            Debug.Log($"[GameWorldChecks] passed {passed}, failed {failures.Count}");
        }

        static CharacterData Sample()
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ";
            c.lastName = "ศรีสวัสดิ์";
            c.nickname = "ภูมิ";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 6;
            c.groupPoints[4] = 4;
            c.traits = new List<string> { "hyper" };
            c.school = School.SchoolSettings.CreateDefault();
            return c;
        }

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string message)
            {
                count++;
                if (!ok) failures.Add(message);
            }

            var c = Sample();
            var state = WorldGenerator.Generate(c, 12345);
            var w = state.world;
            int rooms = GameCatalog.Grades * GameCatalog.RoomsPerGrade;

            // ---------- ขนาดโรงเรียน ----------
            Check(w.rooms.Count == rooms, "rooms " + w.rooms.Count);
            Check(w.students.Count == rooms * GameCatalog.StudentsPerRoom, "students " + w.students.Count);
            Check(w.rooms.All(r => r.studentCount == GameCatalog.StudentsPerRoom), "room sizes");
            Check(w.students.Select((s, i) => s.id == i).All(x => x), "student ids are indexes");
            Check(w.rooms.All(r => Enumerable.Range(r.firstStudent, r.studentCount).All(id => w.students[id].room == r.id && w.students[id].grade == r.grade)),
                "students sit in their rooms");
            Check(w.students.All(s => !string.IsNullOrEmpty(s.firstTh) && !string.IsNullOrEmpty(s.nickTh) && !string.IsNullOrEmpty(s.nickEn)), "names filled");
            Check(w.rooms.All(r => Enumerable.Range(r.firstStudent, r.studentCount).Select(id => w.students[id].nickTh).Distinct().Count() == r.studentCount),
                "nicknames unique per room");
            Check(w.students.All(s => s.wealth >= 1 && s.wealth <= 5 && s.group >= 0 && s.group < CreationCatalog.Groups.Length), "wealth and group ranges");
            Check(w.students.All(s => Math.Abs(s.liberty) <= 100 && Math.Abs(s.activity) <= 100 && Math.Abs(s.equality) <= 100), "axis ranges");
            Check(w.students.All(s => s.friend < 0 || w.students[s.friend].friend == s.id && w.students[s.friend].room == s.room), "best friends are mutual and in the same room");
            Check(w.students.Count(s => s.friend < 0) <= rooms * 2, "most students have a best friend");

            // ---------- ผู้เล่นและห้องของผู้เล่น ----------
            Check(!state.placed && state.player.studentId < 0 && w.playerRoom < 0, "unplaced before placement");
            WorldGenerator.Place(state, 1);
            Check(state.placed, "placed after placement");
            var me = state.Me;
            Check(me.room == w.playerRoom && me.grade == 1 && me.tier == 2, "player seat");
            Check(me.firstTh == "ภูมิ" && me.group == 0, "player record from character");
            Check(w.students.Count(s => s.room == w.playerRoom && s.tier == 2 && s.id != me.id) == GameCatalog.DeepClassmates, "8 deep classmates");
            Check(state.relations.Count(r => r.student >= 0) == GameCatalog.StudentsPerRoom - 1, "relations with every classmate");
            Check(state.relations.Count(r => r.student >= 0 && r.known) == GameCatalog.KnownAtStart, "known at start");
            Check(state.relations.Where(r => r.student >= 0).All(r => w.students[r.student].room == w.playerRoom), "relations stay in room");
            Check(state.relations.Count(r => r.teacher >= 0) == GameCatalog.Subjects.Length, "relations with subject teachers");
            Check(state.player.energy == GameCatalog.EnergyByDay[0] + GameCatalog.HyperEnergy, "hyper trait raises energy");
            Check(state.player.money == CreationRules.Allowance(c), "first allowance");
            Check(state.player.reputation[0] == GameCatalog.ReputationBase + 6 * GameCatalog.ReputationPerPoint, "reputation from group points");
            int pop = TurnEngine.Popularity(state);
            Check(pop > GameCatalog.ReputationBase && pop < 80, "popularity " + pop);

            // ---------- ครู พรรค อาคาร ----------
            Check(w.teachers.Count == GameCatalog.Subjects.Length + GameCatalog.TeacherRoles.Length, "teachers");
            var homeroom = w.rooms[w.playerRoom].homeroomTeacher;
            Check(homeroom >= 0 && w.teachers[homeroom].role == "subject", "homeroom teacher");
            Check(w.parties.Count == GameCatalog.Parties.Length && w.parties.All(p => p.leader >= 0), "party leaders");
            Check(w.parties.All(p => p.leader < 0 || w.students[p.leader].party == w.parties.IndexOf(p) && w.students[p.leader].grade >= 5), "leaders belong to their party");
            int seats = w.parties.Sum(p => p.lastYearSeats);
            Check(seats >= rooms - GameCatalog.IndependentSeatsMax && seats <= rooms - GameCatalog.IndependentSeatsMin, "last year seats " + seats);
            Check(w.actingPresidentId >= 0 && w.students[w.actingPresidentId].grade >= 5, "acting president");
            Check(w.mentorId >= 0 && w.students[w.mentorId].grade == 5, "mentor");
            Check(w.students.All(s => s.grade > 1 || s.party < 0), "no first-year party members before recruiting");
            Check(w.students.Count(s => s.party >= 0) > 300, "party members " + w.students.Count(s => s.party >= 0));
            Check(w.buildings.Count == School.SchoolProfile.Buildings.Length && w.buildings.All(b => b.condition >= 30 && b.condition <= 90), "buildings");

            // ---------- เมล็ดเดียวกัน = โลกเดียวกัน ----------
            var again = WorldGenerator.Generate(Sample(), 12345);
            WorldGenerator.Place(again, 1);
            Check(Fingerprint(again) == Fingerprint(state), "same seed gives same world");
            var other = WorldGenerator.Generate(Sample(), 999);
            WorldGenerator.Place(other, 1);
            Check(Fingerprint(other) != Fingerprint(state), "different seed gives different world");

            // ---------- ปฏิทินและเดินเทิร์น ----------
            var milestone = TurnEngine.NextMilestone(state.clock, out int days);
            Check(milestone?.Id == "election" && days == 37, "countdown to election " + days);
            int moneyBefore = state.player.money;
            int firstYearMembers = 0;
            for (int t = 0; t < 24; t++)
            {
                int moneyAtStart = state.player.money;
                TurnEngine.Advance(state);
                int gained = state.player.money - moneyAtStart;
                Check(gained == (state.clock.day == 0 ? CreationRules.Allowance(c) : 0), "allowance only on Monday");
                if (state.clock.day == 2) Check(state.player.energy == GameCatalog.EnergyByDay[2] + GameCatalog.HyperEnergy, "friday energy");
                if (state.clock.week == GameCatalog.RecruitToWeek && state.clock.day == 2)
                    firstYearMembers = w.students.Count(s => s.grade == 1 && s.party >= 0);
            }
            Check(state.clock.week == 9 && state.clock.day == 0, "24 turns reach week 9");
            Check(state.player.money == moneyBefore + 8 * CreationRules.Allowance(c), "weekly allowance");
            Check(firstYearMembers > 0, "first-years join parties while recruiting");
            Check(w.students.Count(s => s.grade == 1 && s.party >= 0) == firstYearMembers, "recruiting stops after week 3");
            Check(TurnEngine.NextMilestone(state.clock, out _) == null, "no milestone after week 8");
            Check(state.feed.Any(f => f.key == "game.feed.cal.candidacy" && f.week == 3), "calendar feed");

            // ---------- ข้อความครบทุกภาษา และใส่ค่าได้ ----------
            var tables = Languages.ToDictionary(l => l, l => FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, l, "game.json"))));
            var thaiKeys = new HashSet<string>(tables["th"].Keys);
            foreach (var lang in Languages)
            {
                Check(new HashSet<string>(tables[lang].Keys).SetEquals(thaiKeys), "same game keys in " + lang);
                foreach (var kv in tables[lang])
                {
                    int need = Placeholders(tables["th"].TryGetValue(kv.Key, out var th) ? th : kv.Value);
                    Check(Placeholders(kv.Value) <= need || kv.Key == "game.room" || kv.Key == "game.feed.mentor", $"extra placeholder {lang} {kv.Key}");
                    try { string.Format(kv.Value, new object[] { "a", "b", "c" }); }
                    catch (FormatException) { Check(false, $"bad format {lang} {kv.Key}"); }
                }
                Check(!tables[lang].Values.Any(v => v.Contains("·")), "no middle dot in " + lang);
            }
            var usedKeys = state.feed.SelectMany(f => new[] { f.key }.Concat(f.args.Where(a => a.StartsWith("k:")).Select(a => a.Substring(2))))
                .Concat(GameCatalog.Subjects.Select(s => "game.subject." + s))
                .Concat(GameCatalog.Tempers.Select(s => "game.temper." + s))
                .Concat(GameCatalog.Parties.Select(p => "game.party." + p.Id))
                .Concat(GameCatalog.Calendar.Select(d => d.Milestone ? "game.milestone." + d.Id : "game.feed.cal." + d.Id).Where(k => k != "game.feed.cal.term_open"))
                .Concat(new[] { "rooms", "students", "friends", "teachers", "parties", "buildings", "first_day", "save", "failed", "back" }.Select(k => "game.loading." + k))
                .Concat(new[] {
                    "game.program.ep", "game.program.stem",
                    "game.placement.welcome.title", "game.placement.welcome.body", "game.placement.welcome.note",
                    "game.placement.quiz", "game.placement.random", "game.placement.roll_title", "game.placement.chance",
                    "game.placement.kind.regular", "game.placement.kind.ep", "game.placement.kind.stem",
                    "game.placement.allowance", "game.placement.allowance_cut", "game.placement.ok", "game.placement.next",
                    "game.placement.progress", "game.placement.result", "game.placement.score",
                    "game.placement.choose", "game.placement.your_room", "game.placement.locked.poor",
                    "game.feed.placed_quiz", "game.feed.placed_random", "game.feed.fee"
                })
                .Distinct();
            foreach (string key in usedKeys) Check(thaiKeys.Contains(key), "missing key " + key);

            passed = count - failures.Count;
            return failures;
        }

        static int Placeholders(string s) => Regex.Matches(s, @"\{(\d+)\}").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value) + 1).DefaultIfEmpty(0).Max();

        static string Fingerprint(GameState s) => string.Join("|",
            s.world.playerRoom, s.world.actingPresidentId, s.world.mentorId,
            string.Join(",", s.world.students.Select(x => x.nickTh + x.group + x.wealth + x.party + x.liberty + x.friend)),
            string.Join(",", s.world.teachers.Select(t => t.firstTh + t.temper)),
            string.Join(",", s.world.parties.Select(p => p.leader + ":" + p.lastYearSeats)));
    }
}
