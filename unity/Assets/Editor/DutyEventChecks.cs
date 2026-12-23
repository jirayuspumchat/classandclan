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
    /// <summary>ตรวจเหตุการณ์ตอนทำเวร (DutyEventSystem · docs/class-duty-events.md): ตาราง ข้อความ 5 ภาษา เงื่อนไขความสัมพันธ์ การเกิดจริงทุกเรื่อง เรื่องต่อเนื่อง และการเซฟ</summary>
    public static class DutyEventChecks
    {
        [MenuItem("Class and Clan/Validate Duty Events")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[DutyEventChecks] " + f);
            Debug.Log($"[DutyEventChecks] passed {passed}, failed {failures.Count}");
        }

        static readonly string[] Keys = { "close", "trust", "resp", "hate", "stress", "owner", "hap", "con", "susp", "task", "left", "broke", "light", "helper", "truce", "favor" };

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

        /// <summary>ไปที่วันเวรของสัปดาห์นั้นโดยไม่เดินเวลาทั้งเกม</summary>
        static void DutyDay(GameState s, int week)
        {
            s.clock.week = week;
            s.clock.day = 0;
            if (ClassDutySystem.NeedsPick(s)) ClassDutySystem.Pick(s, 0);
            s.player.energy = 40;
            var inv = RoomItemSystem.EnsureOwn(s);
            inv.classFund = 200;
            foreach (var x in inv.items) RoomItemSystem.SetCondition(x, 60);
        }

        static void SetRelation(GameState s, Student who, string kind)
        {
            var r = PeopleSystem.FindOrCreateStudentRelation(s, who);
            r.known = true; r.close = r.peakClose = 40; r.trust = r.peakTrust = 50; r.respect = 50; r.hate = 0;
            r.tagTerrified = r.hasFavorOwed = r.hadRift = r.hadBrokenTrust = false;
            r.closeStatus = "talk_not_friend";
            switch (kind)
            {
                case "c_terrified": r.hate = 50; r.tagTerrified = true; break;
                case "c_enemy": r.hate = 85; break;
                case "c_hostile": r.hate = 55; break;
                case "c_favor": r.hasFavorOwed = true; break;
                case "c_rift": r.hadRift = true; break;
                case "c_frenemy": r.closeStatus = "frenemy"; break;
                case "c_best": r.close = r.peakClose = 72; break;
                case "c_stranger": r.known = false; r.close = r.peakClose = 0; break;
            }
        }

        static void SetStage(GameState s, Student who, string stage)
        {
            s.romance ??= new RomanceState();
            s.romance.links.RemoveAll(l => l.studentId == who.id);
            if (stage.Length > 0) s.romance.links.Add(new RomanceLink { studentId = who.id, stage = stage == "crush" ? "" : stage, playerFeel = stage == "crush" ? 100 : 60, npcFeel = 60 });
        }

        static int Cond(GameState s, string item) => RoomItemSystem.EnsureOwn(s).items.Find(i => i.id == item).condition;

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg) { count++; if (!ok) failures.Add(msg); }
            var all = DutyEventCatalog.All;

            // 1. ตาราง
            Check(all.Count(e => e.Group == "a") == 8 && all.Count(e => e.Group == "b") == 8 && all.Count(e => e.Group == "c") == 12 && all.Count(e => e.Group == "x") == 5, "33 events in four groups");
            Check(all.Select(e => e.Id).Distinct().Count() == all.Count, "Event ids are unique");
            var traits = new HashSet<string>(CreationCatalog.AllTraits);
            void Effect(DutyEventDef e, DutyEffect f)
            {
                if (f.Key.StartsWith("chain.", StringComparison.Ordinal)) { Check(DutyEventCatalog.Find(f.Key.Substring(6))?.Group == "x", e.Id + " chains to " + f.Key); return; }
                if (Array.IndexOf(Keys, f.Key) >= 0) { Check(f.Value != 0 && Math.Abs(f.Value) <= 12, e.Id + " size of " + f.Key); return; }
                var cause = RoomDamageCatalog.Cause(f.Key);
                Check(cause != null && RoomItemCatalog.All.Any(i => i.Id == cause.Item && i.PlaceId == PlaceCatalog.PlaceClassroom), e.Id + " unknown effect " + f.Key);
                Check(Math.Abs(f.Value) <= 15, e.Id + " damage is capped");
            }
            foreach (var e in all)
            {
                Check(e.Choices.Count >= 2 && e.Choices.Count <= 3, e.Id + " has 2 or 3 choices");
                Check(e.Choices.Any(c => c.Energy == 0 && c.Fund == 0), e.Id + " has a free choice");
                Check(e.Choices.All(c => c.Energy <= 2 && (c.HasCheck || c.Fail.Count == 0)), e.Id + " choice costs");
                Check(e.Tasks.All(t => ClassDutySystem.Tasks.Any(d => d.Id == t)), e.Id + " tasks");
                Check(e.Traits.All(traits.Contains), e.Id + " traits");
                Check(e.NeedCause.Length == 0 || RoomDamageCatalog.Cause(e.NeedCause) != null, e.Id + " cause");
                foreach (var f in e.Start.Concat(e.Choices.SelectMany(c => c.Pass.Concat(c.Fail)))) Effect(e, f);
            }

            // 2. ข้อความ
            foreach (var lang in new[] { "th", "en", "fil", "id", "zh-TW" })
            {
                var map = FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, lang, "game.json")));
                void Key(string k) => Check(map.TryGetValue("game.duty." + k, out var v) && !string.IsNullOrWhiteSpace(v) && !v.Contains("\u00b7"), $"{lang} missing game.duty.{k}");
                foreach (var k in new[] { "ev.why.fund", "res.helper", "mem.good", "mem.bad" }) Key(k);
                foreach (var e in all)
                {
                    foreach (var k in new[] { "title", "body", "say" }) Key("ev." + e.Id + "." + k);
                    foreach (var c in e.Choices)
                    {
                        Key("ev." + e.Id + ".c" + c.Index);
                        Key("ev." + e.Id + ".r" + c.Index);
                        if (c.HasCheck) Key("ev." + e.Id + ".f" + c.Index);
                    }
                }
            }

            // 3. ความสัมพันธ์ไหนได้เรื่องไหน
            var s = NewWorld(911);
            DutyDay(s, 1);
            var crew = ClassDutySystem.Crew(s);
            foreach (var kind in new[] { "c_terrified", "c_enemy", "c_hostile", "c_favor", "c_rift", "c_frenemy", "c_best", "c_stranger", "" })
            {
                SetStage(s, crew[0], "");
                SetRelation(s, crew[0], kind);
                string got = DutyEventSystem.RelationEvent(s, crew[0]);
                Check(got == kind || (kind == "" && got == "c_crush"), $"Relation {kind} gives {got}");
            }
            foreach (var (stage, id) in new[] { ("dating", "c_dating"), ("ex", "c_ex"), ("crush", "c_crush") })
            {
                SetRelation(s, crew[0], "c_favor");
                SetStage(s, crew[0], stage);
                Check(DutyEventSystem.RelationEvent(s, crew[0]) == id, "Romance comes before a favor: " + stage);
                SetRelation(s, crew[0], "c_enemy");
                Check(DutyEventSystem.RelationEvent(s, crew[0]) == "c_enemy", "Hate comes before romance: " + stage);
            }
            string romance = s.character.school.romance;
            SetRelation(s, crew[0], "c_favor");
            s.character.school.romance = "off";
            Check(DutyEventSystem.RelationEvent(s, crew[0]) == "c_favor", "No romance events when romance is off");
            s.character.school.romance = romance;

            // 4. เล่นหลายร้อยวันเวร: ทุกเรื่องเกิดได้จริง วันละไม่เกินหนึ่ง ของไม่พังเพราะเหตุการณ์
            var seen = new Dictionary<string, int>();
            var results = new HashSet<string>();
            var rng = new System.Random(5);
            var kinds = new[] { "c_terrified", "c_enemy", "c_hostile", "c_favor", "c_rift", "c_frenemy", "c_best", "c_stranger", "", "", "", "" };
            var stages = new[] { "", "", "", "", "dating", "ex", "crush" };
            string[] eventTraits = { "lazy", "competitive", "perfectionist", "funny", "careless", "meticulous" };
            foreach (int seed in new[] { 921, 922, 923, 924, 925, 926, 927, 928, 929 })
            {
                var g = NewWorld(seed);
                for (int week = 1; week <= 200; week++)
                {
                    DutyDay(g, week);
                    foreach (var cause in new[] { "mop_smell", "fan_dust", "plant_dry" })
                    {
                        var x = RoomItemSystem.EnsureOwn(g).items.Find(i => i.id == RoomDamageCatalog.Cause(cause).Item);
                        if (rng.Next(3) == 0) RoomItemSystem.AddDamage(x, cause, 5, false, g.clock.Turn);
                    }
                    var mates = ClassDutySystem.Crew(g);
                    foreach (var z in mates)
                    {
                        SetRelation(g, z, kinds[rng.Next(kinds.Length)]);
                        SetStage(g, z, stages[rng.Next(stages.Length)]);
                        z.stress = rng.Next(100);
                        z.traits = new[] { eventTraits[rng.Next(eventTraits.Length)] };
                    }
                    var pal = rng.Next(5) == 0 ? null : mates[rng.Next(mates.Count)];
                    if (seed >= 927) { pal = mates[0]; SetRelation(g, pal, "c_enemy"); SetStage(g, pal, ""); } // คู่แค้นที่ต้องเจอกันทุกสัปดาห์
                    int today = 0;
                    foreach (var t in ClassDutySystem.Tasks.OrderBy(_ => rng.Next()).ToList())
                    {
                        if (ClassDutySystem.Finished(g)) break;
                        if (ClassDutySystem.Get(g).tasks.Contains(t.Id)) continue; // เพื่อนที่สัญญาไว้ทำให้แล้ว
                        var o = ClassDutySystem.Do(g, t.Id, pal);
                        if (!o.Ok) { Check(false, "Task blocked " + t.Id + " week " + week); break; }
                        if (o.Event == null) continue;
                        today++;
                        var def = o.Event;
                        seen[def.Id] = seen.TryGetValue(def.Id, out int n) ? n + 1 : 1;
                        var who = DutyEventSystem.PendingMate(g);
                        Check(DutyEventSystem.Pending(g) == def && who != null, def.Id + " waits for an answer with someone in it");
                        if (def.Group == "a") Check(pal != null && who.id == pal.id, def.Id + " is about the partner");
                        if (pal == null) Check(def.Group == "b" || def.Group == "x", def.Id + " needs a partner");
                        if (def.Id == "c_jealous") Check(DutyEventSystem.PendingThird(g)?.id == pal.id && who.id != pal.id && RomanceSystem.IsDating(g, who.id), "Jealousy needs a partner watching");
                        if (def.Id == "a_note") Check(DutyEventSystem.PendingThird(g) != null, "The note has an owner");
                        var open = def.Choices.Where(c => DutyEventSystem.Blocker(g, c) == null).ToList();
                        var pick = open.FirstOrDefault(c => !results.Contains($"game.duty.ev.{def.Id}.r{c.Index}") || (c.HasCheck && !results.Contains($"game.duty.ev.{def.Id}.f{c.Index}"))) ?? open[rng.Next(open.Count)];
                        int energy = g.player.energy;
                        var r = DutyEventSystem.Resolve(g, pick.Index);
                        results.Add(r.ResultKey);
                        Check(r.Ok && g.player.energy == energy - pick.Energy && DutyEventSystem.Pending(g) == null, def.Id + " resolves once");
                        Check(!DutyEventSystem.Resolve(g, 0).Ok, def.Id + " can't be answered twice");
                        Check(RoomItemSystem.EnsureOwn(g).items.All(i => i.condition >= DutyEventSystem.ConditionFloor), def.Id + " breaks nothing completely");
                        Check(Math.Abs(r.Close) <= 4 && Math.Abs(r.Trust) <= 4 && Math.Abs(r.Respect) <= 4 && r.Hate >= -8 && r.Hate <= 4, def.Id + " relation change is modest");
                    }
                    Check(today <= 1, "One event a day at most");
                    Check(DutyEventSystem.Get(g).chains.Count <= DutyEventSystem.MaxChains, "At most three open stories");
                }
            }
            // เรื่องที่เกิดไม่บ่อยอาจยังไม่ครบทุกคำตอบ: ลองตอบตรง ๆ หลายสัปดาห์จนเห็นทั้งผ่านและไม่ผ่าน
            var w2 = NewWorld(935);
            foreach (var e in all)
                foreach (var c in e.Choices)
                    for (int week = 1; week <= 80 && (!results.Contains($"game.duty.ev.{e.Id}.r{c.Index}") || (c.HasCheck && !results.Contains($"game.duty.ev.{e.Id}.f{c.Index}"))); week++)
                    {
                        DutyDay(w2, week);
                        var p2 = DutyEventSystem.Get(w2);
                        p2.pendingId = e.Id;
                        p2.pendingTask = e.Tasks.Length > 0 ? e.Tasks[0] : "floor";
                        p2.pendingMate = ClassDutySystem.Crew(w2)[0].id;
                        p2.pendingThird = ClassDutySystem.Crew(w2)[1].id;
                        results.Add(DutyEventSystem.Resolve(w2, c.Index).ResultKey);
                    }
            foreach (var e in all)
            {
                Check(seen.ContainsKey(e.Id), "Never happens: " + e.Id);
                foreach (var c in e.Choices)
                {
                    Check(results.Contains($"game.duty.ev.{e.Id}.r{c.Index}"), $"Never seen {e.Id} r{c.Index}");
                    if (c.HasCheck) Check(results.Contains($"game.duty.ev.{e.Id}.f{c.Index}"), $"Never seen {e.Id} f{c.Index}");
                }
            }

            // 5. ความถี่ในโลกปกติ ทำเวรครบทุกสัปดาห์ และไม่ซ้ำก่อนพ้นเวลาพัก
            int total = 0;
            foreach (int seed in new[] { 931, 932, 933, 934 })
            {
                var g = NewWorld(seed);
                var last = new Dictionary<string, int>();
                for (int week = 1; week <= 40; week++)
                {
                    DutyDay(g, week);
                    var mates = ClassDutySystem.Crew(g);
                    foreach (var id in new[] { "floor", "desks", week % 2 == 0 ? "board" : "tools" })
                    {
                        var o = ClassDutySystem.Do(g, id, mates[week % mates.Count]);
                        if (o.Event == null) continue;
                        total++;
                        if (o.Event.Group == "a" || o.Event.Group == "b")
                        {
                            Check(!last.TryGetValue(o.Event.Id, out int w) || week - w >= DutyEventSystem.CooldownWeeks, o.Event.Id + " repeats too soon");
                            last[o.Event.Id] = week;
                        }
                        DutyEventSystem.Resolve(g, o.Event.Choices.First(c => c.Energy == 0 && c.Fund == 0).Index);
                    }
                }
            }
            Check(total >= 4 * 22 && total <= 4 * 33, $"About 27 events a year, got {total / 4f}");

            // 6. เซฟกลางเหตุการณ์ แล้วขึ้นวันใหม่โดยไม่ตอบ
            var p = NewWorld(941);
            DutyOutcome ev = null;
            int wk = 0;
            while (ev?.Event == null && wk < 30)
            {
                DutyDay(p, ++wk);
                foreach (var id in new[] { "floor", "desks", "trash" })
                {
                    ev = ClassDutySystem.Do(p, id, ClassDutySystem.Crew(p)[0]);
                    if (ev.Event != null) break;
                }
            }
            var loaded = JsonUtility.FromJson<ClassDutyState>(JsonUtility.ToJson(p.places.duty));
            Check(ev?.Event != null && loaded.events.pendingId == ev.Event.Id && loaded.events.pendingMate == p.places.duty.events.pendingMate && loaded.events.history.Count > 0, "The event survives a save");
            var old = JsonUtility.FromJson<ClassDutyState>("{\"pickedYear\":1,\"day\":0}");
            p.places.duty.events = old.events;
            Check(DutyEventSystem.Pending(p) == null && DutyEventSystem.Get(p).helper == -1, "Old saves start with no events");
            p.places.duty.events = loaded.events;
            int before = p.player.energy;
            ClassDutySystem.OnBeforeTurnAdvance(p);
            Check(DutyEventSystem.Pending(p) == null && p.player.energy == before && p.feed.Any(f => f.key.StartsWith("game.duty.ev." + ev.Event.Id)), "Unanswered events settle themselves for free");
            Check(p.feed.Where(f => f.key.StartsWith("game.duty.ev.")).All(f => GameText.Feed(p, f).Length > 0), "The feed line reads well");

            // 7. เรื่องต่อเนื่องและสิทธิ์ครั้งถัดไป
            var q = NewWorld(951);
            DutyDay(q, 1);
            var buddy = ClassDutySystem.Crew(q)[0];
            void Set(string id, string task) { var e = DutyEventSystem.Get(q); e.pendingId = id; e.pendingTask = task; e.pendingMate = buddy.id; }
            Set("a_early", "desks");
            Check(DutyEventSystem.Resolve(q, 1).Ok && ClassDutySystem.CostOf(q, ClassDutySystem.Tasks[1]) == 3, "The trade is for next time");
            DutyDay(q, 2);
            Check(ClassDutySystem.CostOf(q, ClassDutySystem.Tasks[1]) == 2, "The first job is lighter after a trade");
            ClassDutySystem.Do(q, "floor");
            Check(q.player.energy == 38 && ClassDutySystem.CostOf(q, ClassDutySystem.Tasks[0]) == 2, "Only the first job is lighter");
            Set("a_slacker", "floor");
            DutyEventSystem.Resolve(q, 0);
            DutyDay(q, 3);
            var again = ClassDutySystem.Do(q, "trash");
            Check(again.Event?.Id == "x_again" && DutyEventSystem.PendingMate(q).id == buddy.id, "Covering for a slacker comes back");
            DutyEventSystem.Resolve(q, 1);
            DutyDay(q, 4);
            var help = ClassDutySystem.Do(q, "trash");
            Check(help.Helper?.id == buddy.id && help.HelperTask.Length > 0 && ClassDutySystem.DoneCount(q) == 2, "The promise is kept once");
            DutyDay(q, 5);
            Check(ClassDutySystem.Do(q, "trash").Helper == null, "Only once");
            SetRelation(q, buddy, "c_enemy");
            Set("c_enemy", "floor");
            DutyEventSystem.Resolve(q, 0);
            Check(DutyEventSystem.Get(q).chains.Count == 0, "One step is not a truce");
            Set("c_enemy", "floor");
            DutyEventSystem.Resolve(q, 0);
            DutyDay(q, 6);
            Check(ClassDutySystem.Do(q, "trash").Event?.Id == "x_truce", "Two steps lead to a truce");
            int hate = PeopleSystem.FindStudentRelation(q, buddy.id).hate;
            Check(DutyEventSystem.Resolve(q, 0).Hate == -8 && PeopleSystem.FindStudentRelation(q, buddy.id).hate == hate - 8 && DutyEventSystem.Get(q).truce.Count == 0, "The truce cools things down");
            SetRelation(q, buddy, "c_favor");
            Set("c_favor", "trash");
            DutyEventSystem.Resolve(q, 0);
            Check(!PeopleSystem.FindStudentRelation(q, buddy.id).hasFavorOwed, "The favor is repaid");
            DutyEventSystem.Get(q).chains.Add(new DutyChain { id = "x_found", mate = 999999, week = 6 });
            DutyDay(q, 7);
            Check(ClassDutySystem.Do(q, "trash").Event?.Id != "x_found" && DutyEventSystem.Get(q).chains.All(c => c.id != "x_found"), "Stories end when the person is gone");

            // 8. ผลถึงของชิ้นอื่น
            DutyDay(q, 8);
            int fund = RoomItemSystem.EnsureOwn(q).classFund, fan = Cond(q, "ceiling_fans"), floor = Cond(q, "room_floor");
            Set("b_eraser_dust", "board");
            DutyEventSystem.Resolve(q, 1);
            Check(Cond(q, "ceiling_fans") == fan - 4 && Cond(q, "room_floor") == floor - 4, "Chalk dust reaches the floor and the fan");
            Set("b_torn_bag", "trash");
            Check(DutyEventSystem.Resolve(q, 0).FundDelta == -10 && RoomItemSystem.EnsureOwn(q).classFund == fund - 10, "New bags cost class money");
            RoomItemSystem.EnsureOwn(q).classFund = 0;
            Set("b_torn_bag", "trash");
            Check(!DutyEventSystem.Resolve(q, 0).Ok && DutyEventSystem.Resolve(q, 2).Ok, "No money, no bags");

            // 9. ไม่ซ้ำกับเรื่องสดในวันเวรของผู้เล่น
            int disputes = 0;
            for (int week = 1; week <= 30; week++)
            {
                DutyDay(q, week);
                RoomLiveSystem.EnsureTraces(q);
                disputes += RoomItemSystem.EnsureOwn(q).liveTraces.Count(t => t.id == "duty_dispute" && t.turnCreated == q.clock.Turn);
            }
            Check(disputes == 0, "No duty dispute on your own duty day");

            passed = count - failures.Count;
            return failures;
        }
    }
}
