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
    /// <summary>ตรวจเวรห้องเรียน (ClassDutySystem · ข้อตัดสินใจ 326): เลือกวันปีละครั้ง สุ่มเมื่อไม่ทัน งานเวร สิทธิ์พิเศษวันเวร ขาดเวร และข้อความ 5 ภาษา</summary>
    public static class ClassDutyChecks
    {
        [MenuItem("Class and Clan/Validate Class Duty")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[ClassDutyChecks] " + f);
            Debug.Log($"[ClassDutyChecks] passed {passed}, failed {failures.Count}");
        }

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

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg) { count++; if (!ok) failures.Add(msg); }

            // 1. ข้อความ
            foreach (var lang in new[] { "th", "en", "fil", "id", "zh-TW" })
            {
                var map = FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, lang, "game.json")));
                void Key(string k) => Check(map.TryGetValue("game.duty." + k, out var v) && !string.IsNullOrWhiteSpace(v) && !v.Contains("\u00b7"), $"{lang} missing game.duty.{k}");
                foreach (var k in new[] { "pick.title", "pick.confirm", "pick.done", "pick.late", "pick.today", "pick.next", "card", "status.today", "status.done",
                    "crew", "tasks", "note.today", "note.bonus", "note.wait", "note.done", "note.streak", "task_done", "with", "alone", "res.finished", "res.praised",
                    "found.bottles", "found.coin", "found.pen", "feed.today", "feed.missed", "feed.missed_again" }) Key(k);
                foreach (var t in ClassDutySystem.Tasks) { Key("task." + t.Id); Key("task." + t.Id + ".sub"); Key("res." + t.Id); Key("res." + t.Id + ".mate"); }
            }

            // 2. งานเวรชี้ไปที่ของที่มีจริงและมีการสึกให้ลด
            foreach (var t in ClassDutySystem.Tasks)
                foreach (var id in t.Items)
                    Check(RoomItemCatalog.All.Any(d => d.Id == id && d.PlaceId == PlaceCatalog.PlaceClassroom) && RoomDamageCatalog.WearOf(id) != null, "Unknown duty item " + id);

            // 3. เลือกวัน
            var s = NewWorld(901);
            Check(s.clock.week == 1 && s.clock.day == 0 && ClassDutySystem.NeedsPick(s), "The first Monday asks for a duty day");
            var all = Enumerable.Range(0, 3).SelectMany(d => ClassDutySystem.CrewFor(s, d)).Select(z => z.id).ToList();
            Check(all.Count == 12 && all.Distinct().Count() == 12 && !all.Contains(s.player.studentId), "Three groups of four different classmates");
            Check(ClassDutySystem.CrewFor(s, 1).Select(z => z.id).SequenceEqual(ClassDutySystem.CrewFor(s, 1).Select(z => z.id)), "Groups don't reshuffle");
            Check(!ClassDutySystem.Pick(s, 3) && !ClassDutySystem.Pick(s, -1), "Only real days");
            var expect = ClassDutySystem.CrewFor(s, 0).Select(z => z.id).OrderBy(x => x).ToList();
            Check(ClassDutySystem.Pick(s, 0) && !ClassDutySystem.NeedsPick(s) && !ClassDutySystem.Pick(s, 1), "One pick a year");
            Check(ClassDutySystem.Crew(s).Select(z => z.id).OrderBy(x => x).SequenceEqual(expect), "You get the group shown on the card");

            // 4. วันเวร: สิทธิ์ดูแลเพิ่ม งาน 3 อย่าง แล้วเสร็จ
            Check(ClassDutySystem.IsToday(s) && RoomInteractSystem.RemainingBudget(s) == RoomInteractSystem.MaxInteractionsPerTurn + ClassDutySystem.ExtraInteractions, "Extra care on duty day");
            s.places.placeFocus = PlaceCatalog.PlaceLibrary;
            Check(ClassDutySystem.CareScale(s) == 1 && ClassDutySystem.BonusInteractions(s) == 0, "Only in your own classroom");
            s.places.placeFocus = null;
            var inv = RoomItemSystem.EnsureOwn(s);
            foreach (var x in inv.items) RoomItemSystem.SetCondition(x, 40);
            var mate = ClassDutySystem.Crew(s)[0];
            var outsider = SocialSystem.ActiveClassmates(s).First(z => !expect.Contains(z.id));
            s.player.energy = 1;
            Check(ClassDutySystem.Blocker(s, "floor") == "game.room.why.energy" && !ClassDutySystem.Do(s, "floor", mate).Ok, "Needs energy");
            s.player.energy = 40;
            Check(!ClassDutySystem.Do(s, "floor", outsider).Ok, "Only with your own group");
            int conduct = s.player.conduct = 50;
            int trash = inv.items.Find(x => x.id == "trash_bin").condition;
            var a = ClassDutySystem.Do(s, "floor", mate);
            Check(a.Ok && !a.Finished && a.MateClose > 0 && a.ConditionDelta >= 0 && s.player.energy == 37, "First job done together");
            Check(!ClassDutySystem.Do(s, "floor", mate).Ok, "Each job once");
            var b = ClassDutySystem.Do(s, "board");
            Check(b.Ok && b.MateClose == 0, "Can work alone");
            var c = ClassDutySystem.Do(s, "tools", mate);
            Check(c.Ok && c.Finished && c.ConditionDelta > 0 && s.player.conduct == conduct + 1, "Third job finishes the duty");
            Check(inv.items.Find(x => x.id == "trash_bin").condition > trash, "The group tidies what is left");
            Check(ClassDutySystem.Finished(s) && !ClassDutySystem.Do(s, "trash").Ok, "Nothing left after finishing");

            // 5. เซฟแล้วโหลด วันเวรและงานที่ทำยังอยู่
            var loaded = JsonUtility.FromJson<ClassDutyState>(JsonUtility.ToJson(s.places.duty));
            Check(loaded.day == 0 && loaded.pickedYear == 1 && loaded.finished && loaded.crew.Count == 4, "Duty survives a save");

            // 6. วันอื่นเป็นวันปกติ ถึงวันเวรอีกครั้งมีข่าวเตือน
            TurnEngine.Advance(s);
            Check(s.places.duty.missed == 0 && s.places.duty.streak == 1 && !ClassDutySystem.IsToday(s) && RoomInteractSystem.MaxFor(s) == RoomInteractSystem.MaxInteractionsPerTurn, "Other days are normal");
            TurnEngine.Advance(s);
            TurnEngine.Advance(s);
            Check(ClassDutySystem.IsToday(s) && !ClassDutySystem.Finished(s) && ClassDutySystem.DoneCount(s) == 0, "Jobs reset for the next duty day");
            Check(s.feed.Any(f => f.key == "game.duty.feed.today" && f.week == s.clock.week), "You hear about it on the day");

            // 7. ขาดเวร
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, mate);
            rel.close = 30;
            s.player.conduct = 50;
            ClassDutySystem.OnBeforeTurnAdvance(s);
            Check(rel.close == 28 && s.player.conduct == 50 && s.places.duty.streak == 0 && s.places.duty.missed == 1, "First miss upsets the group only");
            ClassDutySystem.OnBeforeTurnAdvance(s);
            Check(s.places.duty.missed == 2 && s.player.conduct <= 50 && s.feed.Any(f => f.key == "game.duty.feed.missed_again"), "Second miss reaches the teacher");
            ClassDutySystem.Do(s, "board");
            ClassDutySystem.OnBeforeTurnAdvance(s);
            Check(s.places.duty.missed == 0, "Helping a little is not a miss");

            // 8. ไม่ทันเวลา และปีใหม่
            var days = new HashSet<int>();
            for (int seed = 0; seed < 30; seed++)
            {
                s.places.duty = null;
                int day = ClassDutySystem.PickRandom(s, new System.Random(seed));
                Check(day >= 0 && day < 3 && s.places.duty.random && s.places.duty.day == day, "Late means a random day");
                days.Add(day);
            }
            Check(days.Count == 3, "Every day can come up");
            s.clock.week = 40; s.clock.day = 2;
            Check(!ClassDutySystem.NeedsPick(s), "Same day all year");
            s.clock.week = 41; s.clock.day = 0;
            Check(ClassDutySystem.NeedsPick(s) && !ClassDutySystem.IsToday(s), "A new year asks again");
            s.study.pendingPromotion = new PendingPromotion { active = true };
            Check(!ClassDutySystem.NeedsPick(s), "Promotion comes first");
            s.study.pendingPromotion.active = false;
            s.player.ended = true;
            Check(!ClassDutySystem.NeedsPick(s), "No duty after the game ends");

            passed = count - failures.Count;
            return failures;
        }
    }
}
