using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    /// <summary>ตรวจเรื่องประจำวันจากไฟล์ข้อมูล (DailyStorySystem · docs/daily-stories.md): ตาราง สัดส่วน ข้อความ 5 ภาษา เงื่อนไข เรื่องหลายเทิร์น ผลระยะยาว และการไม่ซ้ำ</summary>
    public static class DailyStoryChecks
    {
        [MenuItem("Class and Clan/Validate Daily Stories")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[DailyStoryChecks] " + f);
            Debug.Log($"[DailyStoryChecks] passed {passed}, failed {failures.Count}");
        }

        static readonly HashSet<string> EffectKeys = new HashSet<string>
            { "hap", "study", "fat", "money", "con", "health", "pop", "teach", "susp", "close", "trust", "resp", "mood", "stress", "nstudy", "dil", "heal" };

        static GameState NewWorld(int seed)
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ"; c.lastName = "ศรีสวัสดิ์"; c.nickname = "ภูมิ";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 5;
            c.school = School.SchoolSettings.CreateDefault();
            var state = WorldGenerator.Generate(c, seed);
            WorldGenerator.Place(state, 5);
            StudyPlan.Ensure(state);
            SocialSystem.Ensure(state);
            PlaceSystem.Ensure(state);
            return state;
        }

        static Student Mate(GameState s) => s.world.students.First(x => x.room == s.world.playerRoom && x.id != s.player.studentId);

        static void Know(GameState s, Student x, int close)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, x);
            rel.known = true; rel.close = close; rel.trust = 50; rel.lastTalkTurn = s.clock.Turn;
        }

        static void Open(GameState s, string id, int student, int teacher)
        {
            s.social.eventQueue.Clear();
            s.social.pendingEvent = new PendingSocialEvent { active = true, eventId = id, primaryStudentId = student, teacherId = teacher };
        }

        static void Skip(GameState s, int turns) { for (int i = 0; i < turns; i++) s.clock.Next(); }

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg) { count++; if (!ok) failures.Add(msg); }

            var all = DailyStoryCatalog.All;
            var stories = all.Where(d => d.Kind != "part").ToList();

            // 1. ตาราง
            Check(all.Select(d => d.Id).Distinct().Count() == all.Count && stories.Count >= 20, "story ids are unique and at least 20 stories exist");
            foreach (var d in all)
            {
                Check(DailyStoryCatalog.Kinds.Contains(d.Kind) && DailyStoryCatalog.Casts.Contains(d.Cast), d.Id + " kind or cast unknown");
                Check(Enum.TryParse(d.Scene, out SceneTone _) && Enum.TryParse(d.Face, out ChibiEmotion _), d.Id + " scene or face unknown");
                Check(d.Conditions.All(g => g.All(DailyStorySystem.KnownCondition)), d.Id + " has an unknown condition");
                Check(d.Kind == "part" || d.Conditions.Count > 0, d.Id + " needs a reason to happen");
                Check(d.Kind == "part" || (d.Rest > 0 && d.Weight > 0), d.Id + " needs rest and weight");
                Check(d.Conditions.SelectMany(g => g).Where(t => t.StartsWith("trait.")).SelectMany(t => t.Substring(6).Split(','))
                    .All(t => CreationCatalog.AllTraits.Contains(t)), d.Id + " has an unknown trait");
                Check(d.Conditions.SelectMany(g => g).Where(t => t.StartsWith("seen.")).All(t => PlaceCatalog.FindPlace(t.Substring(5)) != null), d.Id + " has an unknown place");
                Check(d.Choices.Count == 3 && d.Choices.Any(c => c.Energy == 0 && c.Money == 0), d.Id + " has 3 choices and a free one");
                Check(SocialCatalog.FindEvent(d.Id) == d.Event, d.Id + " is reachable from the shared card queue");
                foreach (var c in d.Choices)
                {
                    Check(c.Pass.Count > 0 && c.HasCheck == (c.Fail.Count > 0), $"{d.Id}.{c.Index} pass and fail results");
                    Check(c.AfterTurns > 0 == c.After.Count > 0, $"{d.Id}.{c.Index} aftermath");
                    foreach (var e in c.Pass.Concat(c.Fail).Concat(c.After))
                        Check(EffectKeys.Contains(e.Key) || (e.Key.StartsWith("skill.") && GameCatalog.Skills.Contains(e.Key.Substring(6)))
                            || (e.Key.StartsWith("next.") && e.Value > 0 && DailyStoryCatalog.Find(e.Key.Substring(5))?.Kind == "part"), $"{d.Id}.{c.Index} unknown effect {e.Key}");
                }
            }
            foreach (var d in all.Where(x => x.Kind == "life"))
                Check(d.Choices.Count(c => c.AfterTurns > 0) >= 2, d.Id + " changes a life: at least two choices have consequences later");

            // 2. ข้อความ
            foreach (var lang in new[] { "th", "en", "id", "zh-TW", "fil" })
            {
                var map = FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, lang, "stories.json")));
                var want = new HashSet<string>();
                foreach (var d in all)
                {
                    want.Add(d.Key("title")); want.Add(d.Key("desc")); want.Add(d.Key("feed"));
                    if (d.Cast == "student" || (d.Cast == "hidden" && d.Kind == "rare")) want.Add(d.Key("mem"));
                    foreach (var c in d.Choices)
                    {
                        want.Add(d.Key("c" + c.Index)); want.Add(d.Key("r" + c.Index));
                        if (c.HasCheck) want.Add(d.Key("f" + c.Index));
                        if (c.AfterTurns > 0) want.Add(d.Key("a" + c.Index));
                    }
                }
                foreach (var k in want) Check(map.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) && !v.Contains("\u00b7"), $"{lang} missing or bad text {k}");
                Check(map.Keys.All(want.Contains), $"{lang} has unused story text");
                foreach (var d in all.Where(x => x.Cast == "hidden" && x.Kind != "rare"))
                    Check(!map.Any(kv => kv.Key.StartsWith("game.story." + d.Id + ".") && kv.Value.Contains("{0}")), $"{lang} {d.Id} must not reveal who it is yet");
            }

            // 3. ทุกทางเลือกตอบได้จริง และได้ข้อความผลลัพธ์
            foreach (var d in all)
                foreach (var c in d.Choices)
                {
                    var s = NewWorld(6100 + d.Id.Length);
                    var mate = Mate(s);
                    Know(s, mate, 40);
                    s.player.energy = 10; s.player.money = 500;
                    int energy = s.player.energy;
                    Open(s, d.Id, d.HasStudent ? mate.id : -1, d.HasTeacher ? 0 : -1);
                    var o = SocialSystem.ResolvePostTurnEvent(s, c.Index.ToString(), 50);
                    Check(o.ResultKey != null && o.ResultKey.StartsWith(d.Key("")) && !s.social.pendingEvent.active, $"{d.Id}.{c.Index} resolves");
                    Check(s.player.energy == energy - c.Energy, $"{d.Id}.{c.Index} energy cost");
                    Check(d.Cast != "hidden" || d.Kind == "rare" || o.Effects.All(e => e.who < 0), $"{d.Id}.{c.Index} hides the person in the result");
                }

            // 4. จ่ายไม่ไหวเลือกไม่ได้และการ์ดยังอยู่
            {
                var s = NewWorld(6201);
                var mate = Mate(s);
                s.player.money = 0;
                Open(s, "borrow_pen", mate.id, -1);
                SocialSystem.ResolvePostTurnEvent(s, "1", 50);
                Check(s.social.pendingEvent.active && s.player.money == 0, "an unaffordable choice does nothing");
            }

            // 5. เรื่องหลายเทิร์นเดินครบ 3 ตอนกับคนเดิม
            foreach (var d in all.Where(x => x.Kind == "chain"))
            {
                var s = NewWorld(6301);
                var mate = Mate(s);
                Know(s, mate, 45);
                Open(s, d.Id, mate.id, -1);
                s.player.energy = 10;
                string id = d.Id;
                int parts = 1;
                while (true)
                {
                    SocialSystem.ResolvePostTurnEvent(s, "0", 50);
                    var f = s.social.storyFollowUps.Find(x => x.choice < 0);
                    if (f == null) break;
                    Check(f.student == mate.id && f.turn > s.clock.Turn, d.Id + " continues later with the same person");
                    DailyStorySystem.QueueParts(s);
                    Check(!SocialSystem.HasPendingEvent(s), d.Id + " next part does not come early");
                    Skip(s, f.turn - s.clock.Turn);
                    DailyStorySystem.QueueParts(s);
                    if (!SocialSystem.HasPendingEvent(s)) { Check(false, d.Id + " next part arrives on time"); break; }
                    Check(s.social.pendingEvent.eventId == f.id && s.social.pendingEvent.primaryStudentId == mate.id, d.Id + " next part arrives on time");
                    parts++;
                    s.player.energy = 10;
                }
                Check(parts == 3, d.Id + " has three parts, got " + parts);
            }

            // 6. ผลระยะยาวมาถึงตามเวลา เปลี่ยนชีวิตเพื่อนจริง และเล่าในเรื่องราวของวัน
            {
                var s = NewWorld(6401);
                var mate = Mate(s);
                Know(s, mate, 60);
                mate.study = 60;
                Open(s, "life_shop", mate.id, -1);
                SocialSystem.ResolvePostTurnEvent(s, "2", 50);
                Skip(s, 5);
                DailyStorySystem.ApplyAftermath(s);
                Check(mate.study == 60, "aftermath does not come early");
                Skip(s, 1);
                DailyStorySystem.ApplyAftermath(s);
                Check(mate.study == 48 && s.feed.Any(f => f.key == "game.story.life_shop.a2") && s.social.storyFollowUps.Count == 0, "aftermath changes the friend's life and is told in the feed");
                DailyStorySystem.ApplyAftermath(s);
                Check(mate.study == 48, "aftermath happens once");
            }

            // 7. เงื่อนไข: ต้องมีเหตุจริงก่อนถึงเกิด
            {
                var s = NewWorld(6501);
                var mate = Mate(s);
                Know(s, mate, 60);
                s.clock.week = 6;
                bool Can(string id) { var d = DailyStoryCatalog.Find(id); return DailyStorySystem.FitsToday(s, d) && (!d.HasStudent || DailyStorySystem.FitsPerson(s, d, mate)); }
                mate.problem = "";
                Check(!Can("life_exam"), "score sheet story needs a friend who failed");
                mate.problem = "failed_exam";
                Check(Can("life_exam"), "score sheet story happens to a friend who failed");
                mate.wealth = 4;
                Check(!Can("life_shop"), "family shop story needs a poor family");
                mate.wealth = 1;
                Check(Can("life_shop"), "family shop story fits a poor friend");
                DailyStorySystem.Log(s, "life_shop", mate.id);
                Check(!Can("life_shop"), "a life-changing story never happens twice to the same friend");
                s.player.fatigue = 0;
                Check(!Can("late_gate"), "coming in late needs real tiredness");
                s.player.fatigue = 60;
                Check(Can("late_gate"), "coming in late when tired");
                Check(!Can("staff_printer"), "staff room story needs a visit");
                PlaceSystem.NoteVisit(s, PlaceCatalog.PlaceTeachersRoom);
                s.clock.Next();
                Check(Can("staff_printer"), "staff room story after a visit");
                s.clock.Next();
                Check(!Can("staff_printer"), "staff room story only right after the visit");
            }

            // 8. เล่นยาวสองเทอม: ไม่ซ้ำก่อนพ้นระยะพัก เรื่องหนักและเรื่องบังเอิญเว้นระยะ
            foreach (int seed in new[] { 6601, 6602 })
            {
                var s = NewWorld(seed);
                var rng = new System.Random(seed);
                foreach (var x in s.world.students.Where(x => x.room == s.world.playerRoom && x.id != s.player.studentId).Take(10)) Know(s, x, 45);
                var lastSeen = new Dictionary<string, int>();
                int lastHeavy = -99, lastRare = -99, seen = 0;
                string[] rooms = { PlaceCatalog.PlaceLibrary, PlaceCatalog.PlaceLab, PlaceCatalog.PlaceTeachersRoom };
                for (int t = 0; t < 118 && !s.player.ended; t++)
                {
                    if (t % 2 == 0) PlaceSystem.NoteVisit(s, rooms[rng.Next(rooms.Length)]);
                    s.player.happiness = Math.Max(50, s.player.happiness); s.player.conduct = 90;
                    TurnEngine.Advance(s);
                    s.study.unseenReportTerm = 0; // ผู้เล่นเปิดอ่านสมุดพกแล้ว
                    s.romance?.pending.Clear();
                    s.social.pendingInvites.Clear();
                    int now = s.clock.Turn, heavyToday = 0;
                    var teachers = new List<int>();
                    while (SocialSystem.HasPendingEvent(s))
                    {
                        var ev = s.social.pendingEvent;
                        var d = DailyStoryCatalog.Find(ev.eventId);
                        if (d != null)
                        {
                            seen++;
                            if (ev.teacherId >= 0) teachers.Add(ev.teacherId);
                            if (d.Kind != "part")
                                Check(!lastSeen.TryGetValue(d.Id, out int p) || now - p >= d.Rest, $"seed {seed} turn {now}: {d.Id} came back too early");
                            lastSeen[d.Id] = now;
                            if (d.Heavy) { heavyToday++; Check(now - lastHeavy >= GameCatalog.StoryHeavyGapTurns, $"seed {seed} turn {now}: heavy stories too close"); lastHeavy = now; }
                            if (d.Kind == "rare") { Check(now - lastRare >= GameCatalog.StoryRareGapTurns, $"seed {seed} turn {now}: rare stories too close"); lastRare = now; }
                        }
                        var def = SocialCatalog.FindEvent(ev.eventId);
                        s.player.energy = Math.Max(3, s.player.energy);
                        string pick = def.Choices[rng.Next(def.Choices.Length)];
                        if (d != null && DailyStorySystem.Blocker(s, d.Choices[int.Parse(pick)]) != null) pick = d.Choices.First(c => c.Energy == 0 && c.Money == 0).Index.ToString();
                        SocialSystem.ResolvePostTurnEvent(s, pick, 50);
                    }
                    Check(heavyToday <= 1 && teachers.Distinct().Count() == teachers.Count, $"seed {seed} turn {now}: one heavy story and one card per teacher");
                }
                Check(seen >= 20, $"seed {seed}: stories keep appearing ({seen})");
            }

            passed = count - failures.Count;
            return failures;
        }
    }
}
