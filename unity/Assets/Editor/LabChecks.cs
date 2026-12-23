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
    /// ตรวจศูนย์แล็บวิทย์-คอม (docs/zone1-rooms.md ส่วนที่ 4) โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Lab หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// </summary>
    public static class LabChecks
    {
        static readonly string[] Languages = { "th", "en", "id", "zh-TW", "fil" };
        const string Lab = PlaceCatalog.PlaceLab;

        [MenuItem("Class and Clan/Validate Lab")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[LabChecks] " + f);
            Debug.Log($"[LabChecks] passed {passed}, failed {failures.Count}");
        }

        static GameState NewGame(int seed)
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ทดสอบ";
            c.lastName = "แล็บ";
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
            foreach (var x in RoomItemSystem.EnsureOwn(s, Lab).items)
                if (RoomItemSystem.DefOf(x).SubZone == zone) RoomItemSystem.SetCondition(x, condition);
            RoomItemSystem.ComputeRoomCondition(s, Lab);
        }

        static void SetAll(GameState s, int condition)
        {
            foreach (var x in RoomItemSystem.EnsureOwn(s, Lab).items) RoomItemSystem.SetCondition(x, condition);
            RoomItemSystem.ComputeRoomCondition(s, Lab);
        }

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg)
            {
                count++;
                if (!ok) failures.Add(msg);
            }

            // ===== ข้อมูล =====
            var items = RoomItemCatalog.All.Where(d => d.PlaceId == Lab).ToList();
            Check(items.Count == 36, "36 lab items, got " + items.Count);
            Check(CommonRoomZones.Of(Lab).Length == 6 && items.Select(d => d.SubZone).Distinct().Count() == 6
                && items.All(d => CommonRoomZones.PlaceOf(d.SubZone) == Lab), "lab items use the six lab zones");
            Check(items.All(d => RoomDamageCatalog.CausesOf(d.Id).FirstOrDefault()?.IsWear == true), "each lab item wears out over time first");
            Check(items.SelectMany(d => RoomDamageCatalog.CausesOf(d.Id)).All(k => RoomDamageCatalog.RepairFor(k.Id) != null), "each lab cause has a repair");
            Check(items.All(d => RoomDamageCatalog.Interactions.Count(a => a.Item == d.Id) >= 3), "each lab item has three uses");
            var all = LabCatalog.All;
            Check(all.Count == 12 && all.Select(e => e.Id).Distinct().Count() == 12, "12 experiments");
            for (int level = 1; level <= 3; level++) Check(all.Count(e => e.Level == level) == 4, "4 experiments at level " + level);
            Check(all.All(e => e.Subject >= 0 && e.Gear.Length >= 2 && e.Gear.All(id => items.Any(d => d.Id == id))), "experiments use real lab items");
            Check(LabCatalog.Gears.All(g => g.Items.All(id => items.Any(d => d.Id == id)) && g.Subjects.All(x => Array.IndexOf(GameCatalog.Subjects, x) >= 0)), "project tools are real lab items");
            foreach (string subject in new[] { "science", "math", "english", "career" }) Check(LabCatalog.IsLabSubject(Array.IndexOf(GameCatalog.Subjects, subject)), subject + " projects can use the lab");
            foreach (string subject in new[] { "thai", "social", "health", "arts" }) Check(!LabCatalog.IsLabSubject(Array.IndexOf(GameCatalog.Subjects, subject)), subject + " projects can't use the lab");

            // ===== ข้อความ =====
            var need = new HashSet<string>();
            foreach (var d in items) need.Add("game.room.item." + d.Id);
            foreach (var k in items.SelectMany(d => RoomDamageCatalog.CausesOf(d.Id))) { need.Add("game.room.cause." + k.Id); need.Add("game.room.repair." + k.Repair); }
            foreach (var a in RoomDamageCatalog.Interactions.Where(a => items.Any(d => d.Id == a.Item))) need.Add("game.room.int." + a.Id);
            foreach (var r in RoomDamageCatalog.Risky.Where(r => items.Any(d => d.Id == r.Item))) need.Add("game.room.risky." + r.Id);
            foreach (var z in CommonRoomZones.Of(Lab))
            {
                need.Add("game.room.zone." + z);
                need.Add(RoomInteractSystem.ZoneImpactKey(z));
                for (int t = -1; t <= 1; t++) need.Add(RoomPillarSystem.ZoneEffectKey(z, t));
            }
            foreach (var e in all) foreach (string part in new[] { "name", "found", "miss" }) need.Add($"game.lab.exp.{e.Id}.{part}");
            foreach (LabMethod m in Enum.GetValues(typeof(LabMethod))) need.Add("game.lab.method." + m);
            foreach (var g in LabCatalog.Gears) need.Add("game.lab.gear." + g.Id);
            for (int i = 0; i < 3; i++) { need.Add("game.lab.gear_state." + i); need.Add("game.lab.level." + (i + 1)); }
            for (int c = 0; c <= 100; c += 5) need.Add(LabSystem.ChanceKey(c));
            foreach (string k in new[] { "perk.ep", "perk.stem", "why.grade2", "why.grade3" }) need.Add("game.lab." + k);
            string scripts = Path.GetFullPath(Path.Combine(locDir, "../../Scripts/Game"));
            if (Directory.Exists(scripts))
                foreach (string file in Directory.GetFiles(scripts, "*.cs"))
                {
                    string code = File.ReadAllText(file);
                    foreach (Match m in Regex.Matches(code, "\"(game\\.lab\\.[A-Za-z0-9_.]*[A-Za-z0-9_])\"")) if (!m.Groups[1].Value.EndsWith("grade")) need.Add(m.Groups[1].Value);
                    foreach (Match m in Regex.Matches(code, "LabText\\(\"([A-Za-z0-9_.]*[A-Za-z0-9_])\"[,)]")) need.Add("game.lab." + m.Groups[1].Value);
                }
            Check(need.Count > 400, "lab text keys were collected, got " + need.Count);
            Dictionary<string, string> thai = null;
            foreach (string lang in Languages)
            {
                var table = FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, lang, "game.json")));
                thai ??= table;
                foreach (string key in need) Check(table.TryGetValue(key, out string v) && v.Length > 0, $"[{lang}] missing {key}");
                foreach (var kv in table.Where(kv => kv.Key.StartsWith("game.lab.") || need.Contains(kv.Key)))
                {
                    if (kv.Value.Contains("\u00b7")) Check(false, $"[{lang}] middle dot in {kv.Key}");
                    string args(string t) => string.Join(",", Regex.Matches(t, "\\{\\d\\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(a => a));
                    Check(thai.TryGetValue(kv.Key, out string th) && args(th) == args(kv.Value), $"[{lang}] arguments differ in {kv.Key}");
                }
            }

            // ===== ห้องที่ไม่มีอาคารในโลก =====
            var place = PlaceCatalog.FindPlace(Lab);
            var s = NewGame(4242);
            Check(!s.world.buildings.Exists(b => b.id == Lab), "the lab has no building of its own");
            var room = RoomItemSystem.EnsureOwn(s, Lab);
            Check(room != null && room.items.Count == 36, "the lab is built with its 36 items");
            Check(PlaceSystem.BuildingCondition(s, place) == room.condition && room.condition >= 30, "the room keeps its own condition");
            SetAll(s, 90);
            Check(PlaceSystem.BuildingCondition(s, place) >= 88, "the condition follows the items, got " + PlaceSystem.BuildingCondition(s, place));
            var keeper = CommonRoomSystem.Caretaker(s, Lab);
            Check(keeper != null && keeper.subject == "science" && LabSystem.HeadTeacher(s) == keeper, "a science teacher heads the lab");
            Check(CommonRoomSystem.WeeklyBudget(s, Lab) is 176 or 220 or 264, "weekly upkeep budget");
            // ของความปลอดภัยที่ต้องดูแลด่วนมาก่อนของที่แจ้งไว้
            CommonRoomSystem.Enter(s, Lab);
            var pcs = room.items.Find(x => x.id == "lab_pcs");
            var goggles = room.items.Find(x => x.id == "lab_goggles");
            RoomItemSystem.SetCondition(pcs, 5);
            CommonRoomSystem.TryReport(s, "lab_pcs");
            Check(CommonRoomSystem.Queue(room)[0].item == pcs, "a reported item goes first");
            RoomItemSystem.SetCondition(goggles, 20);
            Check(CommonRoomSystem.Queue(room)[0].item == goggles, "urgent safety gear goes before reports");
            SchoolRoomsSystem.Leave(s);

            // ===== โอกาสสำเร็จ =====
            s = NewGame(91);
            SetAll(s, 60);
            var easy = all.First(e => e.Id == "ink");
            StudyPlan.Ensure(s).understanding[easy.Subject] = 60;
            Check(LabSystem.Chance(s, easy, LabMethod.Steps) == 74, "easy chance is 74, got " + LabSystem.Chance(s, easy, LabMethod.Steps));
            var mid = all.First(e => e.Id == "ph");
            var hard = all.First(e => e.Id == "titrate");
            Check(LabSystem.Chance(s, mid, LabMethod.Steps) == 54 && LabSystem.Chance(s, hard, LabMethod.Steps) == 34, "medium and hard chances");
            Check(LabSystem.Chance(s, easy, LabMethod.Tweak) == 59 && LabSystem.Chance(s, easy, LabMethod.Rush) == 64, "method changes the chance");
            Check(LabSystem.Chance(s, easy, LabMethod.Steps, null, true) == 84, "the teacher makes it safer");
            Check(LabSystem.EnergyCost(s, easy, LabMethod.Steps) == 5 && LabSystem.EnergyCost(s, easy, LabMethod.Rush) == 3, "rushing saves energy");
            SetZone(s, RoomSubZone.LabBench, 95);
            Check(LabSystem.Chance(s, easy, LabMethod.Steps) == 79, "good benches help");
            SetZone(s, RoomSubZone.LabBench, 20);
            Check(LabSystem.Chance(s, easy, LabMethod.Steps) == 69, "poor benches hurt");
            SetAll(s, 60);
            Check(LabSystem.AccidentChance(s) == LabCatalog.AccidentBase, "normal accident chance");
            SetZone(s, RoomSubZone.LabSafety, 95);
            Check(LabSystem.AccidentChance(s) == LabCatalog.AccidentGood, "good safety gear");
            SetZone(s, RoomSubZone.LabSafety, 20);
            Check(LabSystem.AccidentChance(s) == LabCatalog.AccidentBad, "poor safety gear");
            SetAll(s, 60);
            int project = LabSystem.ProjectEnergy(s);
            SetZone(s, RoomSubZone.LabMake, 95);
            Check(project == 2 && LabSystem.ProjectEnergy(s) == 1, "a good making corner saves energy");

            // ===== เงื่อนไข =====
            SetAll(s, 60);
            Check(LabSystem.Blocker(s, easy) == null && LabSystem.Blocker(s, mid) == "game.lab.why.grade2" && LabSystem.Blocker(s, hard) == "game.lab.why.grade3", "harder experiments open in later years");
            s.MyRoom.grade = 3;
            Check(LabSystem.Blocker(s, hard) == null, "a third year can do the hard ones");
            var hood = RoomItemSystem.EnsureOwn(s, Lab).items.Find(x => x.id == "lab_hood");
            RoomItemSystem.SetCondition(hood, 30);
            Check(LabSystem.Blocker(s, hard) == "game.lab.why.hood", "titration needs the hood");
            var breaker = RoomItemSystem.EnsureOwn(s, Lab).items.Find(x => x.id == "lab_breaker");
            RoomItemSystem.SetCondition(breaker, 2);
            Check(LabSystem.PowerOut(s) && LabSystem.Blocker(s, all.First(e => e.Id == "blink")) == "game.lab.why.power", "no power, no computers");
            CommonRoomSystem.Enter(s, Lab);
            var pcUse = RoomDamageCatalog.Interactions.First(a => a.Item == "lab_pcs" && a.Care == 0 && a.MinCond <= 60);
            Check(RoomInteractSystem.Blocker(s, "lab_pcs", -1, pcUse.Id) == "game.lab.why.power", "the computers can't be used without power");
            SchoolRoomsSystem.Leave(s);
            s.player.energy = 1;
            SetAll(s, 60);
            Check(LabSystem.MethodBlocker(s, easy, LabMethod.Steps) == "game.room.why.energy", "experiments need energy");

            // ===== ทำการทดลองหลายวัน =====
            s = NewGame(92);
            s.MyRoom.grade = 3;
            var seen = new Dictionary<LabResult, int>();
            int tries = 0, expected = 0, good = 0;
            for (int i = 0; i < 160; i++)
            {
                Refill(s);
                s.player.health = 90;
                s.player.money = 500;
                SetAll(s, 60);
                var e = all[i % 12];
                StudyPlan.Ensure(s).understanding[e.Subject] = 40;
                var method = (LabMethod)(i % 3);
                bool asks = LabSystem.TeacherFree(s);
                var mates = LabSystem.Mates(s, e);
                var mate = i % 2 == 0 ? mates.FirstOrDefault() : null;
                int chance = LabSystem.Chance(s, e, method, mate, asks), energy = s.player.energy, cost = LabSystem.EnergyCost(s, e, method);
                int health = s.player.health, conduct = s.player.conduct, studyLeft = s.study.studyEnergy;
                var o = LabSystem.Run(s, e, method, mate, asks);
                Check(o.Ok && LabSystem.Blocker(s, e) == "game.lab.why.today", "one experiment a day");
                Check(energy - s.player.energy == cost && studyLeft - s.study.studyEnergy == LabCatalog.StudyEnergy(e.Level), "the listed cost is what it takes");
                Check(asks ? !LabSystem.TeacherFree(s) : true, "the teacher helps once a week");
                tries++;
                expected += chance;
                if (o.Good) good++;
                seen[o.Result] = seen.TryGetValue(o.Result, out int n) ? n + 1 : 1;
                int bonus = s.MyRoom.kind == "regular" ? 0 : 2;
                if (o.Result == LabResult.Success) Check(o.Mastery >= LabCatalog.Mastery(e.Level) && o.Mastery <= LabCatalog.Mastery(e.Level) + bonus, "success teaches " + o.Mastery);
                if (o.Result == LabResult.Miss) Check(o.Mastery == LabCatalog.MissMastery && s.player.health == health, "a miss still teaches a little");
                if (o.Result == LabResult.Accident)
                    Check(s.player.health < health && o.BrokenItem.Length > 0 && s.player.conduct == (method == LabMethod.Steps ? conduct : conduct - 2), "an accident hurts and only careless ones cost conduct");
                if (o.Good) Check(LabSystem.Succeeded(s, e.Id), "a success goes in the notebook");
                if (PlaceEventSystem.HasPendingAt(s, Lab)) PlaceEventSystem.ResolveChoice(s, 0);
                TurnEngine.Advance(s);
                s.MyRoom.grade = 3;
            }
            Check(Math.Abs(good * 100 - expected) <= tries * 13, $"successes follow the odds, {good} of {tries} against {expected / tries}%");
            Check(seen.Count == 4, "all four results happen, got " + string.Join(" ", seen.Select(kv => kv.Key + "=" + kv.Value)));
            Check(LabSystem.HardDone(s) == StudyPlan.Ensure(s).portfolio.Contains(LabCatalog.BookToken), "four hard ones fill the portfolio");
            s = NewGame(93);
            foreach (var e in all.Where(e => e.Level == 3)) LabSystem.Get(s).done.Add(e.Id);
            Check(LabSystem.HardDone(s) && s.places.lab.done.Count == 4, "hard experiments complete");

            // ===== โครงงานจริงที่แล็บ =====
            int Step(int condition, string gearId, string approach, out int spent)
            {
                var g = NewGame(94);
                SetAll(g, 60);
                foreach (string id in LabCatalog.Gear("printer").Items) RoomItemSystem.SetCondition(RoomItemSystem.EnsureOwn(g, Lab).items.Find(x => x.id == id), condition);
                int science = Array.IndexOf(GameCatalog.Subjects, "science");
                StudyPlan.Ensure(g).understanding[science] = 60;
                g.study.tasks.Clear();
                var t = new StudyTask { id = 900, kind = StudyPlan.KindProject, subject = science, step = 1, maxSteps = 3, dueWeek = 9, dueDay = 1, costStudy = 3, costMain = 8 };
                g.study.tasks.Add(t);
                Check(LabSystem.FitsProject(t) && LabSystem.Projects(g).Count == 1 && LabSystem.GearsFor(t).Count() == 4, "a science project at the build step fits the lab");
                int before = g.player.energy;
                var r = StudyPlan.SubmitProjectStep(g, 900, approach, false, gearId);
                Check(r.Ok, "the lab step goes through");
                spent = before - g.player.energy;
                return t.quality;
            }
            int plain = Step(60, null, StudyPlan.ApproachThorough, out int plainCost);
            Check(Step(90, "printer", StudyPlan.ApproachLab, out int labCost) == plain + 2 && labCost == plainCost + 2, "good tools add 2 for 2 energy");
            Check(Step(60, "printer", StudyPlan.ApproachLab, out _) == plain + 1, "fair tools add 1");
            Check(Step(30, "printer", StudyPlan.ApproachLab, out int jamCost) == plain && (jamCost == labCost || jamCost == labCost + 2), "poor tools add nothing and may jam");
            s = NewGame(95);
            var thaiTask = new StudyTask { id = 901, kind = StudyPlan.KindProject, subject = 0, step = 1, maxSteps = 3 };
            var early = new StudyTask { id = 902, kind = StudyPlan.KindProject, subject = 2, step = 0, maxSteps = 3 };
            Check(!LabSystem.FitsProject(thaiTask) && !LabSystem.FitsProject(early), "only the build step of lab subjects");
            LabSystem.OnProjectGraded(s, 2, 7);
            Check(LabSystem.Works(s).Count == 0, "a score of 7 isn't displayed");
            LabSystem.OnProjectGraded(s, 2, 9);
            LabSystem.OnProjectGraded(s, 1, 8);
            SetAll(s, 60);
            int entries = StudyPlan.Ensure(s).portfolio.Count, fame = s.player.recognition;
            Check(LabSystem.Works(s).Count == 2 && LabSystem.Show(s, LabSystem.Works(s)[0]) && s.study.portfolio.Count == entries + 1
                && s.player.recognition == Math.Min(100, fame + 2) && LabSystem.ShowBlocker(s, LabSystem.Works(s)[0]) == "game.lab.why.shown", "one work per term on the shelf");

            // ===== คนในแล็บ =====
            foreach (string id in RoomMateSystem.LabTable)
                Check(RoomDamageCatalog.InteractAction(id) is { Tone: "social" } a && items.Any(d => d.Id == a.Item), "lab mate activity " + id);
            s = NewGame(96);
            SetAll(s, 80);
            var here = PlaceNpcPresence.GetOccupants(s, Lab);
            Check(here.Count is > 1 and <= 5 && here[0].IsTeacher && here[0].Teacher.id == LabSystem.HeadTeacher(s).id, "the head of lab and some students are in the lab");
            var peer = here.First(o => o.IsStudent);
            Check(RoomMateSystem.LabOptions(s, peer.Student, peer.DoingKey) is { Count: > 0 } opts && opts.All(o => o.Def.Tone == "social"), "there is something to do with a lab mate");
            Check(place.Actions.Length == 1 && place.Actions[0].Id == PlaceCatalog.ActLabPairTrain, "contest practice is the only fixed activity");

            // ===== เซฟ =====
            LabSystem.Get(s).done.Add("ink");
            s.places.lab.teacherHelpWeek = 3;
            var copy = JsonUtility.FromJson<PlaceState>(JsonUtility.ToJson(s.places));
            Check(copy.lab != null && copy.lab.done.Contains("ink") && copy.lab.teacherHelpWeek == 3
                && copy.roomInventories.Find(x => x.placeId == Lab).condition == s.places.roomInventories.Find(x => x.placeId == Lab).condition, "lab data survives a save");
            s.places.lab = null;
            s.places.roomInventories = null;
            Check(LabSystem.Get(s) != null && RoomItemSystem.EnsureOwn(s, Lab).items.Count == 36, "an old save gets a lab");
            for (int i = 0; i < 30; i++) TurnEngine.Advance(s);
            Check(PlaceSystem.BuildingCondition(s, place) is > 15 and <= 100, "the lab stays usable after ten weeks");

            passed = count - failures.Count;
            return failures;
        }
    }
}
