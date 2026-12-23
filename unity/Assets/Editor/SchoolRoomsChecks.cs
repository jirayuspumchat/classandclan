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
    /// <summary>
    /// ตรวจห้องเรียนอีก 89 ห้อง (SchoolRoomsSystem 2026-12-18):
    /// สร้างครบทุกห้อง seed เดิมได้ห้องเดิม นิสัยห้องและสภาพห้องต่างกันจริง ของประจำห้อง ห้องคู่กัด
    /// เดินเข้าห้องใช้พลังงานครั้งเดียวต่อเทิร์น แตกโต๊ะเก้าอี้รายคนตอนเข้าครั้งแรก ห้องคนอื่นซ่อมและใช้เงินห้องไม่ได้
    /// เดินดูห้องอื่นไม่เขียนทับสภาพห้องของผู้เล่น โควต้าโต้ตอบใช้ร่วมกัน อีเวนต์ในห้องครบ 7 แบบ ของประจำห้อง
    /// คำชวนไปห้อง ย้ายห้องแล้วของห้องเดิมกลับเข้าคลัง จำลอง 12 สัปดาห์แล้วมีเรื่องในห้องและไม่มีข้อความค้าง {0}
    /// </summary>
    public static class SchoolRoomsChecks
    {
        static readonly string[] Languages = { "th", "en", "fil", "id", "zh-TW" };
        static readonly string[] EncounterKinds = { "chat", "play", "show_decor", "help_tidy", "borrow", "suspicious", "taunt" };
        static readonly string[] NoteKeys = { "duty", "head_fixed", "prank_by", "prank_did", "helped", "borrowed", "award",
            "player_helped", "player_lent", "player_damaged", "unknown_damage", "player_decor", "guest" };

        [MenuItem("Class and Clan/Validate School Rooms")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[SchoolRoomsChecks] " + f);
            Debug.Log($"[SchoolRoomsChecks] passed {passed}, failed {failures.Count}");
        }

        static CharacterData SampleCharacter()
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ";
            c.lastName = "ศรีสวัสดิ์";
            c.nickname = "ภูมิ";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 5;
            c.school = School.SchoolSettings.CreateDefault();
            return c;
        }

        static GameState NewWorld(int seed)
        {
            var state = WorldGenerator.Generate(SampleCharacter(), seed);
            WorldGenerator.Place(state, 5);
            return state;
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

            // 1. แม่แบบ
            Check(SchoolRoomsCatalog.Vibes.Count == 7, "Expected 7 room vibes");
            Check(SchoolRoomsCatalog.Decor.Count == 16, "Expected 16 decor items");
            foreach (var v in SchoolRoomsCatalog.Vibes)
                foreach (var d in v.Decor)
                    Check(SchoolRoomsCatalog.DecorOf(d) != null, $"Vibe {v.Id} lists unknown decor {d}");
            Check(SchoolRoomsCatalog.Decor.Count(d => d.Program == "ep") == 1 && SchoolRoomsCatalog.Decor.Count(d => d.Program == "stem") == 1,
                "EP and STEM rooms need one program decor each");

            // 2. ข้อความครบ 5 ภาษา ไม่มีจุดกลาง
            foreach (var lang in Languages)
            {
                string path = Path.Combine(locDir, lang, "game.json");
                Check(File.Exists(path), $"Missing {path}");
                if (!File.Exists(path)) continue;
                var map = FlatJson.Parse(File.ReadAllText(path));
                var need = new List<string> { "game.room.why.visit", "game.rooms.why.own", "game.rooms.map.title", "game.rooms.visit_others",
                    "game.rooms.map.hint", "game.rooms.map.tile", "game.rooms.map.mine", "game.rooms.map.rival",
                   
                    "game.rooms.visit.open",
                    "game.rooms.visit.occ_hint", "game.rooms.visit.head", "game.rooms.items.title", "game.rooms.notes.head", "game.rooms.notes.none",
                    "game.rooms.feed.prank", "game.rooms.feed.helped", "game.rooms.feed.award_own", "game.rooms.feed.award_other",
                    "game.rooms.decor.worn", "game.rooms.decor.liked", "game.rooms.decor.disliked",
                    "game.rooms.guest.detail", "game.rooms.enc.res.suspicious.fail",
                    "game.soc.invite.title.room_visit", "game.soc.invite.say.room_visit", "game.soc.invite.accept.room_visit", "game.soc.invite.res.room_visit" };
                foreach (var v in SchoolRoomsCatalog.Vibes) { need.Add("game.rooms.vibe." + v.Id); need.Add("game.rooms.vibe." + v.Id + ".desc"); }
                foreach (var d in SchoolRoomsCatalog.Decor)
                    foreach (var p in new[] { "", "act.", "res." }) need.Add("game.rooms.decor." + p + d.Id);
                foreach (var k in EncounterKinds)
                    foreach (var p in new[] { "title.", "say.", "yes.", "no.", "res." }) need.Add("game.rooms.enc." + p + k);
                foreach (var k in EncounterKinds) need.Add("game.rooms.enc.res." + k + ".no");
                foreach (var k in SchoolRoomsSystem.Reactions) { need.Add("game.rooms.enc.title." + k); need.Add("game.rooms.enc.say." + k); }
                need.Add("game.rooms.enc.ok");
                foreach (var k in new[] { "talk", "activity", "me", "hint", "rest", "done" }) need.Add("game.place.mate." + k);
                foreach (var (id, _) in RoomMateSystem.Table) need.Add("game.room.int." + id);
                need.Add("game.rooms.visit.occ_head");
                foreach (var a in SchoolRoomsSystem.Activities) need.Add("game.rooms.doing." + a);
                foreach (var k in NoteKeys) need.Add("game.rooms.note." + k);
                for (int i = 0; i < 3; i++) need.Add("game.rooms.decor.state." + i);
                foreach (var k in need)
                    Check(map.ContainsKey(k) && map[k].Length > 0, $"Missing {lang} key {k}");
                foreach (var kv in map)
                    if (kv.Key.StartsWith("game.rooms.") && kv.Value.Contains('\u00b7'))
                        failures.Add($"Middle dot in {lang} key {kv.Key}");
            }

            // 3. สร้างโลก: 89 ห้องครบ ทุกห้องมีนิสัยและของประจำห้อง ห้องต่างกันจริง
            var state = NewWorld(4242);
            var w = state.world;
            var list = state.places.schoolRooms;
            Check(list.Count == w.rooms.Count - 1, $"Expected {w.rooms.Count - 1} other rooms, got {list.Count}");
            Check(list.All(x => x.roomId != w.rooms[w.playerRoom].id), "Player room must not be in the school-room store");
            Check(list.All(x => !string.IsNullOrEmpty(x.vibe) && x.decor.Count >= 1), "Every room needs a vibe and decor");
            Check(list.All(x => !x.detailed && x.items.All(i => i.units.Count == 0)), "Unvisited rooms keep seats collapsed");
            Check(list.Select(x => x.vibe).Distinct().Count() >= 3, "Expected at least 3 different vibes across the school");
            var scores = Enumerable.Range(0, w.rooms.Count).Select(i => SchoolRoomsSystem.Score(state, i)).ToList();
            Check(scores.Max() - scores.Min() >= 10, $"Room conditions should spread out (min {scores.Min()} max {scores.Max()})");
            Check(list.Count(x => x.rivalRoom >= 0) >= list.Count - 6, "Almost every room needs a rival");
            for (int i = 0; i < w.rooms.Count; i++)
            {
                if (i == w.playerRoom) continue;
                var inv = SchoolRoomsSystem.Get(state, i);
                if (w.rooms[i].kind == "ep") Check(inv.decor.Any(d => d.id == "world_map"), $"EP room {i} needs the world map");
                if (w.rooms[i].kind == "stem") Check(inv.decor.Any(d => d.id == "mini_lab"), $"STEM room {i} needs the mini lab");
                if (inv.rivalRoom >= 0) Check(w.rooms[inv.rivalRoom].grade == w.rooms[i].grade, $"Room {i} rival must be in the same grade");
            }
            var own = RoomItemSystem.EnsureOwn(state);
            Check(!string.IsNullOrEmpty(own.vibe) && own.decor.Count >= 1, "Player room also gets a vibe and decor");

            // seed เดิมได้ห้องเดิม
            var again = NewWorld(4242);
            Check(again.places.schoolRooms.Select(x => x.vibe + ":" + x.classFund).SequenceEqual(list.Select(x => x.vibe + ":" + x.classFund)),
                "Same seed must give the same rooms");
            Check(Enumerable.Range(0, w.rooms.Count).All(i => SchoolRoomsSystem.Score(again, i) == scores[i]), "Same seed must give the same room scores");

            // คนในห้อง: 2–8 คน เทิร์นเดียวกันได้ชุดเดิม กิจกรรมหลากหลายและอยู่ในรายการที่มีข้อความ
            var counts = Enumerable.Range(0, w.rooms.Count).Where(i => i != w.playerRoom).Select(i => SchoolRoomsSystem.Present(state, i).Count).ToList();
            Check(counts.All(c => c >= 2 && c <= 8), $"People in a room must be 2-8 (got {counts.Min()}-{counts.Max()})");
            Check(counts.Distinct().Count() >= 3, "Headcount should vary between rooms");
            var acts = new HashSet<string>();
            var firstSets = new Dictionary<int, string>();
            for (int i = 0; i < w.rooms.Count; i++)
            {
                if (i == w.playerRoom) continue;
                var p1 = SchoolRoomsSystem.Present(state, i);
                Check(p1.Select(z => z.id).SequenceEqual(SchoolRoomsSystem.Present(state, i).Select(z => z.id)), $"Room {i} shows the same people within a turn");
                firstSets[i] = string.Join(",", p1.Select(z => z.id));
                foreach (var st in p1)
                {
                    string a = SchoolRoomsSystem.ActivityOf(state, st, SchoolRoomsSystem.Get(state, i));
                    acts.Add(a);
                    Check(Array.IndexOf(SchoolRoomsSystem.Activities, a) >= 0, $"Unknown room activity {a}");
                }
            }
            Check(acts.Count >= 6, $"Expected varied activities across the school (got {acts.Count}: {string.Join(" ", acts)})");

            // 4. เดินเข้าห้อง
            int target = Enumerable.Range(0, w.rooms.Count).First(i => i != w.playerRoom && w.rooms[i].grade == w.rooms[w.playerRoom].grade);
            var building = w.buildings.Find(b => b.id == PlaceCatalog.PlaceClassroom);
            int ownCond = building.condition;
            state.player.energy = 10;
            SchoolRoomsSystem.Enter(state, target, out string err);
            Check(err == null, "Enter should succeed: " + err);
            Check(state.player.energy == 9, "First entry costs 1 energy");
            SchoolRoomsSystem.Enter(state, target, out err);
            Check(err == null && state.player.energy == 9, "Re-entering in the same turn is free");
            var visited = SchoolRoomsSystem.Get(state, target);
            int seated = SchoolRoomsSystem.Students(state, target).Count;
            Check(visited.detailed && visited.items.Where(x => RoomItemSystem.DefOf(x).Units == ItemUnitKind.PerSeat).All(x => x.units.Count == seated),
                "First visit expands desks and chairs per student");
            Check(SchoolRoomsSystem.EnterBlocker(state, w.playerRoom) == "game.rooms.why.own", "Own room is not entered from the map");
            state.player.energy = 0;
            int other = Enumerable.Range(0, w.rooms.Count).First(i => i != w.playerRoom && i != target);
            Check(SchoolRoomsSystem.EnterBlocker(state, other) == "game.room.why.energy", "Entering a new room without energy is blocked");
            state.player.energy = 10;

            // อีเวนต์เด้งเฉพาะห้องที่สำคัญ: ห้องที่ไม่รู้จักใครได้แค่ฉากทักไม่มีตัวเลือก และเฉพาะตอนเข้าครั้งแรก
            int strangers = 0, reacted = 0, interactive = 0;
            for (int i = 0; i < w.rooms.Count; i++)
            {
                var r = SchoolRoomsSystem.Get(state, i);
                if (i == w.playerRoom || i == target || r.playerVisits > 0 || SchoolRoomsSystem.Matters(state, r, i)) continue;
                strangers++;
                state.player.energy = 10;
                var e = SchoolRoomsSystem.Enter(state, i, out _);
                if (e == null) continue;
                if (e.Reaction) reacted++; else interactive++;
                Check(!e.Reaction || (SchoolRoomsSystem.EncounterEnergy(e) == 0 && SchoolRoomsSystem.StudentOf(state, e)?.room == i),
                    "Reaction scenes cost nothing and come from someone in that room");
                var r2 = SchoolRoomsSystem.Get(state, i);
                r2.lastVisitTurn = -1;
                state.player.energy = 10;
                Check(SchoolRoomsSystem.Enter(state, i, out _) == null, "A room you don't know pops no scene after the first visit");
            }
            Check(strangers > 10, $"Expected many rooms with nobody you know (got {strangers})");
            Check(interactive == 0, $"Rooms with nobody you know must not pop interactive events (got {interactive})");
            Check(reacted > 0 && reacted < strangers, $"Some first visits react, not all ({reacted}/{strangers})");
            state.player.energy = 10;

            // 5. ระบบห้องตอนเดินดู
            SchoolRoomsSystem.Focus(state, target);
            Check(RoomItemSystem.Visiting(state) && RoomItemSystem.Ensure(state) == visited, "Focus makes the room systems use the visited room");
            RoomItemSystem.ComputeRoomCondition(state);
            Check(building.condition == ownCond, "Visiting must not overwrite the player's classroom condition");
            var broken = visited.items.First(x => !RoomItemSystem.HasUnits(x));
            Check(RoomRepairSystem.Blocker(state, broken.id, -1, null, RepairMode.Help) == "game.room.why.visit", "No repairs in another class");
            var fundItem = visited.items.Find(x => RoomItemSystem.DefOf(x).Special == RoomAction.Donate);
            if (fundItem != null) Check(RoomItemSystem.Blocker(state, RoomAction.Donate, fundItem.id) == "game.room.why.visit", "No class fund actions in another class");
            Check(RoomLiveSystem.ActiveTraces(state).Count == 0, "No live traces in another class");
            Check(RoomItemSystem.Peers(state).All(p => p.room == target), "Witnesses and mates come from the visited room");
            int budget = RoomInteractSystem.RemainingBudget(state);
            bool interacted = false;
            foreach (var x in visited.items)
            {
                int unit = RoomItemSystem.HasUnits(x) ? 0 : -1;
                foreach (var def in RoomInteractSystem.InteractionsFor(state, x, unit))
                {
                    if (RoomInteractSystem.Blocker(state, x.id, unit, def.Id) != null) continue;
                    interacted = RoomInteractSystem.TryInteract(state, x.id, unit, def.Id).Ok;
                    if (interacted) break;
                }
                if (interacted) break;
            }
            Check(interacted, "At least one interaction works in another class");
            SchoolRoomsSystem.Leave(state);
            Check(!RoomItemSystem.Visiting(state) && RoomItemSystem.Ensure(state) == own, "Leave returns to the player's room");
            if (interacted) Check(RoomInteractSystem.RemainingBudget(state) == budget - 1, "Interaction quota is shared with the player's room");

            // 6. อีเวนต์ในห้องครบทุกแบบ
            var host = SchoolRoomsSystem.Students(state, target)[0];
            foreach (var kind in EncounterKinds)
            {
                foreach (bool accept in new[] { true, false })
                {
                    state.player.energy = 10;
                    var e = new SchoolRoomsSystem.Encounter { Kind = kind, StudentId = host.id, RoomIndex = target };
                    if (kind == "show_decor") e.DecorId = visited.decor[0].id;
                    if (kind == "help_tidy") e.ItemId = visited.items.First(x => !RoomItemSystem.HasUnits(x)).id;
                    if (kind == "borrow") e.ItemId = "brooms";
                    int att0 = visited.attitude;
                    var res = SchoolRoomsSystem.Resolve(state, e, accept);
                    Check(res.Ok, $"Encounter {kind} {(accept ? "yes" : "no")} resolves");
                    Check(!string.IsNullOrEmpty(res.Headline) && !res.Headline.StartsWith("game.") && !res.Headline.Contains("{"),
                        $"Encounter {kind} headline formats: {res.Headline}");
                    if (kind == "help_tidy" && accept) Check(visited.attitude > att0, "Helping tidy makes the room like you more");
                    if (!accept && kind != "taunt") Check(visited.attitude < att0 || att0 <= -100, $"Declining {kind} cools the room a little");
                }
            }
            state.player.energy = 0;
            var tired = new SchoolRoomsSystem.Encounter { Kind = "play", StudentId = host.id, RoomIndex = target };
            Check(SchoolRoomsSystem.EncounterBlocker(state, tired) != null && !SchoolRoomsSystem.Resolve(state, tired, true).Ok,
                "Playing needs energy");
            state.player.energy = 10;

            // 7. ของประจำห้อง
            string decorId = visited.decor[0].id;
            var dOut = SchoolRoomsSystem.UseDecor(state, target, decorId);
            Check(dOut.Ok, "Decor can be used");
            Check(SchoolRoomsSystem.DecorBlocker(state, target, decorId) == "game.room.why.int_done", "Decor is once per turn");
            Check(SchoolRoomsSystem.UseDecor(state, w.playerRoom, own.decor[0].id).Ok, "Own room decor can be used");

            // 8. คำชวนไปห้อง
            var friend = SchoolRoomsSystem.Students(state, other)[0];
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, friend);
            rel.known = true;
            rel.close = 50;
            var otherInv = SchoolRoomsSystem.Get(state, other);
            otherInv.lastVisitTurn = -1;
            Check(SchoolRoomsSystem.CanInviteToRoom(state, friend, rel), "A close friend from another class can invite you over");
            int visits0 = otherInv.playerVisits, att1 = otherInv.attitude;
            SocialSystem.Ensure(state).pendingInvites.Clear();
            var invite = new NpcInvite { kind = "room_visit", studentId = friend.id, reason = "known", turn = state.clock.Turn };
            state.social.pendingInvites.Add(invite);
            var ir = NpcInviteSystem.Accept(state, invite);
            Check(ir.Ok && otherInv.playerVisits == visits0 + 1 && otherInv.attitude > att1 && otherInv.detailed, "Room invite counts as a warm visit");
            Check(SchoolRoomsSystem.EnterCost(state, other) == 0, "After the invite, walking into that room this turn is free");
            Check(!ir.Headline.Contains("{") && !ir.Detail.Contains("{") && ir.Detail.Length > 0, "Room invite text formats");

            // 9. จำลอง 12 สัปดาห์ (หลังเดินไป 1 เทิร์น คนในห้องส่วนใหญ่เปลี่ยนชุด)
            Exception early = null;
            try { TurnEngine.Advance(state); } catch (Exception ex) { early = ex; }
            Check(early == null, "Advancing one turn works: " + early);
            int changed = firstSets.Count(kv => string.Join(",", SchoolRoomsSystem.Present(state, kv.Key).Select(z => z.id)) != kv.Value);
            Check(changed > firstSets.Count / 2, $"Most rooms show different people next turn ({changed}/{firstSets.Count})");
            int fund0 = list.Sum(x => x.classFund);
            Exception crash = null;
            var ownTurns = new List<List<PlaceOccupant>>();
            int mateMissing = 0;
            try
            {
                for (int t = 0; t < 36; t++)
                {
                    TurnEngine.Advance(state);
                    ownTurns.Add(PlaceNpcPresence.GetOccupants(state, PlaceCatalog.PlaceClassroom));
                    var mate = StudyPlan.SeatmateStudent(state);
                    if (mate != null && !ownTurns[t].Any(o => o.IsSeatmate && o.Id == mate.id)) mateMissing++;
                }
            }
            catch (Exception ex) { crash = ex; }
            Check(crash == null, "12 simulated weeks run without errors: " + crash);
            // ห้องของผู้เล่นใช้กติกาคนในห้องเดียวกับห้องอื่น และเพื่อนข้างโต๊ะอยู่ในรายชื่อเสมอ
            Check(ownTurns.All(o => o.Count >= 2 && o.Count <= 8 && o.Select(z => z.Key).Distinct().Count() == o.Count), "People in the player's room must be 2-8 without duplicates");
            Check(ownTurns.Select(o => o.Count).Distinct().Count() >= 3, "Headcount in the player's room should vary between turns");
            Check(mateMissing == 0, $"The seatmate is always listed in the player's room (missing {mateMissing} turns)");
            var ownActs = ownTurns.SelectMany(o => o).Select(o => o.DoingKey).Distinct().ToList();
            Check(ownActs.Count >= 6 && ownActs.All(k => SchoolRoomsSystem.Activities.Contains(k.Replace("game.rooms.doing.", ""))),
                $"Activities in the player's room should vary (got {ownActs.Count}: {string.Join(" ", ownActs)})");
            CheckMateActivities(state, Check);
            list = state.places.schoolRooms;
            Check(list.Count == w.rooms.Count - 1, "Room store stays complete after simulating");
            Check(list.All(x => x.classFund >= 0 && x.classFund <= SchoolRoomsSystem.FundCap), "Class funds stay in range");
            var notes = list.SelectMany(x => x.notes).ToList();
            Check(notes.Any(n => n.key == "head_fixed"), "Class heads spend their fund on repairs");
            Check(notes.Any(n => n.key == "prank_by"), "Rival rooms prank each other");
            Check(notes.Any(n => n.key == "award"), "Monthly best-room award happens");
            Check(state.places.cleanAwardMonth >= 0, "Award month is tracked");
            Check(list.All(x => x.notes.Count <= SchoolRoomsSystem.MaxNotes), "Room notes are capped");
            foreach (var n in notes.Concat(own.notes ?? new List<RoomNote>()))
            {
                string txt = SchoolRoomsSystem.NoteText(state, n);
                Check(!string.IsNullOrEmpty(txt) && !txt.Contains("{") && !txt.StartsWith("game."), $"Note {n.key} formats: {txt}");
            }
            Check(list.All(x => x.items.All(i => i.condition >= 0 && i.condition <= 100)), "Item conditions stay 0-100");
            Check(list.Where(x => !x.detailed).All(x => x.items.All(i => i.units.Count == 0)), "Unvisited rooms stay collapsed while simulating");
            var scores2 = Enumerable.Range(0, w.rooms.Count).Select(i => SchoolRoomsSystem.Score(state, i)).ToList();
            Check(scores2.Max() - scores2.Min() >= 10, "Rooms still differ after 12 weeks");

            // 10. ย้ายห้อง: ห้องเดิมกลับเข้าคลัง ห้องใหม่มาจากคลัง
            int oldRoom = w.playerRoom, oldId = w.rooms[oldRoom].id;
            int newRoom = Enumerable.Range(0, w.rooms.Count).First(i => i != oldRoom && i != target && i != other);
            var expected = SchoolRoomsSystem.Get(state, newRoom);
            w.playerRoom = newRoom;
            var moved = RoomItemSystem.EnsureOwn(state);
            Check(moved == expected && moved.detailed, "Moving rooms takes the simulated room as the new own room");
            Check(state.places.schoolRooms.Any(x => x.roomId == oldId), "The old own room returns to the store");
            Check(state.places.schoolRooms.Count == w.rooms.Count - 1, "Store size stays rooms - 1 after moving");
            w.playerRoom = oldRoom;
            RoomItemSystem.EnsureOwn(state);

            // ===== ป้ายอารมณ์บนการ์ดผลต้องตรงกับสีหน้าเมื่อเรื่องจบไม่ดี =====
            foreach (var m in PeopleSystem.Moods)
            {
                bool wasFine = Array.IndexOf(new[] { "happy", "excited", "focused", "fired_up", "calm", "neutral", "sleepy" }, m.Id) >= 0;
                Check(PeopleSystem.MoodAfterBad(m, ChibiEmotion.Annoyed).Id == (wasFine ? "annoyed" : m.Id), "Bad result label from " + m.Id);
                Check(PeopleSystem.MoodAfterBad(m, ChibiEmotion.Angry).Id == (wasFine ? "angry" : m.Id), "Angry result label from " + m.Id);
            }

            // ===== ของในห้องผู้เล่นเสื่อมสมเหตุสมผล (ข้อตัดสินใจ 325) · ไม่ซ่อมอะไรเลยหนึ่งเทอม =====
            var idle = NewWorld(4242);
            RoomItemSystem.Ensure(idle);
            var ownInv = RoomItemSystem.EnsureOwn(idle);
            var board = ownInv.items.Find(x => x.id == "board");
            RoomItemSystem.SetCondition(board, 100);
            RoomItemSystem.AddDamage(board, "board_wear", 40, turn: 0);
            board.causes[0].createdTurn = 0;
            int turnBefore = idle.clock.Turn;
            idle.clock.week += 5;
            RoomRepairSystem.AdvanceEscalation(idle, ownInv);
            Check(!board.causes[0].escalated && board.condition == 60, "Wear over time never spreads");
            board.causes[0].escalated = true;
            RoomRepairSystem.AdvanceEscalation(idle, ownInv);
            Check(!board.causes[0].escalated && board.condition == 66, "Old saves get back what the spread took");
            RoomItemSystem.SetCondition(board, 100);
            RoomItemSystem.AddDamage(board, "board_stain", 14, turn: 0);
            board.causes[0].createdTurn = 0;
            RoomRepairSystem.AdvanceEscalation(idle, ownInv);
            Check(!board.causes[0].escalated, "Light damage doesn't spread");
            RoomItemSystem.AddDamage(board, "board_stain", 4);
            RoomRepairSystem.AdvanceEscalation(idle, ownInv);
            Check(board.causes[0].escalated && board.causes[0].damage == 24, "Heavy damage left for two weeks spreads");
            idle.clock.week -= 5;
            Check(idle.clock.Turn == turnBefore, "Clock restored");

            idle = NewWorld(4243);
            RoomItemSystem.Ensure(idle);
            int startScore = RoomItemSystem.ComputeRoomCondition(idle), drop = 0, last = startScore;
            for (int t = 0; t < 57; t++)
            {
                TurnEngine.Advance(idle);
                int now = RoomItemSystem.ComputeRoomCondition(idle);
                drop = Math.Max(drop, last - now);
                last = now;
            }
            int urgent = RoomItemSystem.EnsureOwn(idle).items.Count(x => RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition));
            Check(startScore - last is >= 4 and <= 25, $"An untouched room wears down gently over a term ({startScore} to {last})");
            Check(drop <= 6, $"No sudden drop across the whole room ({drop})");
            Check(urgent <= 14, $"Only some items need care after a term ({urgent})");

            passed = count - failures.Count;
            return failures;
        }

        /// <summary>เมนูกิจกรรมของเพื่อนแต่ละคนในห้องของผู้เล่น: ผลลงที่เพื่อนที่เลือก และทุกกิจกรรมของห้องเรียนยังมีที่กด</summary>
        static void CheckMateActivities(GameState state, Action<bool, string> check)
        {
            var table = RoomMateSystem.Table.ToList();
            check(table.Select(t => t.id).Distinct().Count() == table.Count, "Mate activities are listed once");
            foreach (var (id, doings) in table)
            {
                var def = RoomDamageCatalog.InteractAction(id);
                check(def != null && def.InvolvesMate, $"Mate activity {id} exists and involves a classmate");
                check(def == null || def.Scope != "mine", $"Mate activity {id} is not limited to the player's own seat");
                check(doings.All(d => Array.IndexOf(SchoolRoomsSystem.Activities, d) >= 0), $"Mate activity {id} uses known room activities");
            }

            // แถวผู้เล่นรับกิจกรรมคนเดียว แถวเพื่อนรับกิจกรรมกับเพื่อน · รวมกันต้องครบทุกอย่างของห้องเรียน
            var friends = PlaceNpcPresence.GetOccupants(state, PlaceCatalog.PlaceClassroom);
            var place = PlaceCatalog.FindPlace(PlaceCatalog.PlaceClassroom);
            foreach (var act in place.Actions)
                check(act.Target == PlaceActionTarget.None || friends.All(o => PlaceSystem.MatchesTarget(act, o)), $"Classroom action {act.Id} is reachable from the sheet");

            int menus = 0, empty = 0, done = 0, fits = 0;
            var seen = new HashSet<string>();
            for (int t = 0; t < 12; t++)
            {
                TurnEngine.Advance(state);
                friends = PlaceNpcPresence.GetOccupants(state, PlaceCatalog.PlaceClassroom);
                foreach (var o in friends)
                {
                    var opts = RoomMateSystem.Options(state, o.Student);
                    menus++;
                    if (opts.Count == 0) empty++;
                    if (opts.Any(x => x.Fits)) fits++;
                    foreach (var x in opts) seen.Add(x.Def.Id);
                    check(opts.Count <= RoomMateSystem.MaxOptions && opts.Select(x => x.ItemId).Distinct().Count() == opts.Count, "A friend's menu is short and uses each item once");
                    check(opts.Select(x => x.Def.Id).SequenceEqual(RoomMateSystem.Options(state, o.Student).Select(x => x.Def.Id)), "A friend's menu stays the same within a turn");
                    check(opts.All(x => x.Unit < 0 || RoomItemSystem.EnsureOwn(state).items.Find(i => i.id == x.ItemId).units[x.Unit].studentId == o.Id), "Seat activities use that friend's own seat");
                }

                // ทำกับเพื่อนคนสุดท้ายในรายชื่อ (ไม่ใช่คนที่ระบบสุ่มให้) แล้วผลต้องลงที่คนนั้นคนเดียว
                var friend = friends[friends.Count - 1].Student;
                state.player.energy = 20;
                state.player.money = 500;
                var before = RoomMateSystem.Options(state, friend).Select(x => x.Def.Id).ToList();
                foreach (var opt in RoomMateSystem.Options(state, friend).Take(RoomInteractSystem.MaxInteractionsPerTurn))
                {
                    if (RoomInteractSystem.Blocker(state, opt.ItemId, opt.Unit, opt.Def.Id, friend) != null) continue;
                    var others = state.relations.Where(r => r.student >= 0 && r.student != friend.id).ToDictionary(r => r.student, r => r.close);
                    var res = RoomInteractSystem.TryInteract(state, opt.ItemId, opt.Unit, opt.Def.Id, friend);
                    done++;
                    check(res.Ok && res.Mate == friend, $"{opt.Def.Id} applies to the chosen friend");
                    check(PeopleSystem.FindStudentRelation(state, friend.id)?.known == true, "Doing an activity together means you know each other");
                    check(state.relations.Where(r => r.student >= 0 && r.student != friend.id).All(r => !others.TryGetValue(r.student, out int c) || c == r.close), $"{opt.Def.Id} leaves other friendships alone");
                    var left = RoomMateSystem.Options(state, friend).Select(x => x.Def.Id).ToList();
                    check(!left.Contains(opt.Def.Id), "A finished activity leaves that friend's menu for the day");
                    check(left.All(before.Contains), "Finishing an activity never swaps new ones in");
                    check(RoomInteractSystem.Blocker(state, opt.ItemId, opt.Unit, opt.Def.Id, friend) != null, "The same activity cannot be repeated with the same friend");
                    if (opt.Unit < 0 && RoomInteractSystem.RemainingBudget(state) > 0)
                    {
                        int energy = state.player.energy;
                        state.player.energy = 20;
                        check(RoomInteractSystem.Blocker(state, opt.ItemId, opt.Unit, opt.Def.Id, friends[0].Student) != "game.room.why.int_done"
                            || friends[0].Student == friend, "Another friend can still do the same activity");
                        state.player.energy = energy;
                    }
                }
            }
            check(menus > 0 && empty == 0, $"Every friend has something to do together ({empty}/{menus} empty)");
            check(done >= 12, $"Mate activities can be done (did {done})");
            check(seen.Count >= 15, $"Mate activities vary (saw {seen.Count})");
            check(fits * 2 >= menus, $"Menus usually match what the friend is doing ({fits}/{menus})");
        }
    }
}
