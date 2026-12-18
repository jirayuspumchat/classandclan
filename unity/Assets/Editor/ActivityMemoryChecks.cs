using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Game.Minigames;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ตรวจระบบความทรงจำระยะยาวและผลสะท้อนจากกิจกรรม (ActivityMemorySystem) โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Activity Memory หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// </summary>
    public static class ActivityMemoryChecks
    {
        static readonly string[] Languages = { "th", "en", "id", "zh-TW", "fil" };

        static readonly string[] Tags =
        {
            "flawless_win", "clutch_comeback", "nemesis_streak", "undo_mercy", "rule_enforcer", "uno_betrayal", "gentle_spark", "bluff_busted",
            "highstakes_triumph", "highstakes_meltdown", "mind_sync", "chill_coop", "playground_legend", "chaotic_mishap", "secret_care",
            "laugh_attack", "shared_song", "crisis_anchor_moment", "regular_spot", "shared_taste", "regular_ritual",
        };

        [MenuItem("Class and Clan/Validate Activity Memory")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[ActivityMemoryChecks] " + f);
            Debug.Log($"[ActivityMemoryChecks] passed {passed}, failed {failures.Count}");
        }

        static CharacterData Sample()
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ";
            c.lastName = "ศรีสวัสดิ์";
            c.nickname = "ภูมิ";
            c.gender = "male";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 6;
            c.traits = new List<string> { "kind", "observant", "foodie" };
            c.zodiacGuide = "leo";
            c.blood = "O";
            c.birthDay = 15;
            c.birthMonth = 6;
            c.school = School.SchoolSettings.CreateDefault();
            return c;
        }

        static bool Rendered(string text) =>
            !string.IsNullOrWhiteSpace(text) && !text.Contains("game.") && !text.Contains("{0}") && !text.Contains("{1}") && !text.Contains("·");

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string message)
            {
                count++;
                if (!ok) failures.Add(message);
            }

            // ---------- ข้อความครบทุกภาษา ----------
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var code in Languages)
            {
                var t = new Dictionary<string, string>();
                foreach (var f in new[] { Path.Combine(locDir, code + ".json") }.Concat(Directory.Exists(Path.Combine(locDir, code))
                             ? Directory.GetFiles(Path.Combine(locDir, code), "*.json") : new string[0]))
                    if (File.Exists(f))
                        foreach (var kv in FlatJson.Parse(File.ReadAllText(f))) t[kv.Key] = kv.Value;
                tables[code] = t;
            }
            var actKeys = new HashSet<string>(tables["th"].Keys.Where(k => k.StartsWith("game.act.")));
            Check(actKeys.Count >= 70, "activity memory copy present (" + actKeys.Count + ")");
            foreach (var code in Languages)
            {
                Check(new HashSet<string>(tables[code].Keys.Where(k => k.StartsWith("game.act."))).SetEquals(actKeys), "activity memory key parity " + code);
                Check(actKeys.All(k => !tables[code].TryGetValue(k, out var v) || !v.Contains("·")), "no middle dot " + code);
                foreach (var tag in Tags)
                    Check(tables[code].ContainsKey("game.act.mem." + tag) && tables[code].ContainsKey("game.act.recall." + tag), "tag copy " + tag + " " + code);
                foreach (var k in new[] { "game.soc.invite.say.rematch", "game.soc.invite.say.ritual" })
                    Check(tables[code].ContainsKey(k), k + " " + code);
            }

            // ---------- โลกตัวอย่าง ----------
            var state = WorldGenerator.Generate(Sample(), 777);
            WorldGenerator.Place(state, 1);
            int myId = state.Me.id;
            var mates = state.world.students.Where(s => s.id != myId && s.room == state.world.playerRoom && !SocialSystem.IsGraduatedOrInactive(s)).ToList();
            Check(mates.Count >= 8, "classmates available");

            Relation Prep(Student s, int close = 60, int trust = 60, int respect = 50)
            {
                var r = PeopleSystem.FindOrCreateStudentRelation(state, s);
                SocialSystem.EnsureNpcMind(state, s, r);
                r.known = true;
                r.close = close; r.trust = trust; r.respect = respect;
                return r;
            }
            MinigameResult Result(MinigameOutcome o, int p, int n, string dil = "", int pick = -1) => new MinigameResult
            {
                Kind = MinigameKind.MiniCheckers, Outcome = o, PlayerScore = p, NpcScore = n, RollBonus = 10, DilemmaTag = dil, DilemmaPick = pick,
            };
            var processDelayed = typeof(SocialSystem).GetMethod("ProcessDelayedConsequences", BindingFlags.NonPublic | BindingFlags.Static);
            Check(processDelayed != null, "ProcessDelayedConsequences found");
            void ProcessNow()
            {
                foreach (var c in state.social.delayedQueue) c.triggerTurn = Math.Min(c.triggerTurn, state.clock.Turn);
                processDelayed?.Invoke(null, new object[] { state, state.clock.Turn });
            }
            SocialMemory Last(Relation r) => r.memories.LastOrDefault(m => m.kind == "activity");

            // 1. มินิเกม: สถิติคู่ ความทรงจำมีแท็ก ข้อความแปลได้
            var a = mates[0];
            var relA = Prep(a);
            SocialSystem.CompleteDeferredInSchoolActivity(state, a, "checkers", Result(MinigameOutcome.Win, 3, 0));
            var stA = ActivityMemorySystem.Stat(relA, "checkers", false);
            Check(stA != null && stA.playCount == 1 && stA.wins == 1 && stA.streak == 1, "pair ledger counts a win");
            var mA = Last(relA);
            Check(mA != null && mA.memoryTag.Length > 0 && ActivityMemorySystem.Intensity(mA) >= 2, "minigame win leaves a tagged memory (" + mA?.memoryTag + ")");
            Check(mA != null && Rendered(GameText.Feed(state, new FeedEntry { key = mA.summaryKey, args = mA.summaryArgs })), "memory text renders");

            // 2. ชนะติด 3 ครั้ง: คู่ปรับ ไม่มีวันลืม และ NPC ซุ่มซ้อมแก้ทาง
            a.diligence = 80;
            state.clock.day++;
            SocialSystem.CompleteDeferredInSchoolActivity(state, a, "checkers", Result(MinigameOutcome.Win, 2, 1));
            state.clock.day++;
            SocialSystem.CompleteDeferredInSchoolActivity(state, a, "checkers", Result(MinigameOutcome.Win, 3, 2));
            Check(stA.streak == 3 && stA.bondLabel == "rival_game", "three straight wins make rivals");
            Check(Last(relA)?.memoryTag == "nemesis_streak" && ActivityMemorySystem.Intensity(Last(relA)) == 3, "nemesis streak is unforgettable");
            var prof = MinigameNpcBrain.BuildProfile(state, a, relA, SocialCatalog.FindActivity("checkers"), MinigameKind.MiniCheckers);
            stA.streak = 0;
            var baseProf = MinigameNpcBrain.BuildProfile(state, a, relA, SocialCatalog.FindActivity("checkers"), MinigameKind.MiniCheckers);
            Check(prof.DomainSkill > baseProf.DomainSkill || prof.DomainSkill >= 98, "losing NPC trains up after a streak");
            Check(prof.IntroLine.Length > 0 && Rendered(prof.IntroLine), "intro line mentions the shared history");
            stA.streak = 3;

            // 3. ยอมให้เดินใหม่ในหมากฮอส: น้ำใจ + ตอบแทนภายหลัง
            var b = mates[1];
            var relB = Prep(b);
            SocialSystem.CompleteDeferredInSchoolActivity(state, b, "checkers", Result(MinigameOutcome.Loss, 1, 2, "undo", 0));
            var stB = ActivityMemorySystem.Stat(relB, "checkers", false);
            Check(Last(relB)?.memoryTag == "undo_mercy" && stB.mercyGiven == 1 && relB.activityMercy == 1, "undo mercy recorded");
            Check(state.social.delayedQueue.Any(c => c.kind == "act_favor_return" && c.targetStudentId == b.id), "favor return queued");
            int hap0 = state.player.happiness;
            ProcessNow();
            Check(state.player.happiness > hap0 || hap0 >= 100, "favor return lifts happiness");
            Check(!state.social.delayedQueue.Any(c => c.kind == "act_favor_return" && c.targetStudentId == b.id), "favor return consumed");

            // 4. ที่พักใจ: พาไปเดินสวนตอน NPC แย่ = ไม่มีวันลืม + หลักยึดยามวิกฤต
            var c3 = mates[2];
            var relC = Prep(c3, 55, 62);
            var park = SocialCatalog.FindActivity("park_walk");
            ActivityMemorySystem.OnActivityResolved(state, c3, relC, park, false, false, false, 60, null);
            Check(Last(relC)?.memoryTag == "crisis_anchor_moment" && ActivityMemorySystem.Intensity(Last(relC)) == 3, "crisis walk is unforgettable");
            Check(ActivityMemorySystem.Stat(relC, "park_walk", false).bondLabel == "safe_space" && relC.helpedInCrisis, "safe space bond");
            Check(SocialSystem.EvaluateTrustStatus(state, c3, relC).Id == "crisis_anchor", "crisis anchor status from the walk");

            // 5. กิจกรรมประจำคู่: ลดพลังงาน เพิ่มโอกาสตอบรับ และชวนซ้ำสัปดาห์หน้า
            var d = mates[3];
            var relD = Prep(d);
            var boba = SocialCatalog.FindActivity("boba_cafe");
            var ep = SocialSystem.EvaluateTalkEnergy(state, d, relD);
            int cost0 = SocialSystem.ActivityEnergyCostFor(state, d, ep, boba);
            for (int i = 0; i < 3; i++)
            {
                state.clock.day++;
                ActivityMemorySystem.OnActivityResolved(state, d, relD, boba, true, false, false, 10, null);
            }
            var stD = ActivityMemorySystem.Stat(relD, "boba_cafe", false);
            Check(stD.bondLabel == "regular", "three great hangouts make it our thing");
            Check(SocialSystem.ActivityEnergyCostFor(state, d, ep, boba) == Math.Max(1, cost0 - 1), "regular activity costs 1 less energy");
            Check(ActivityMemorySystem.AcceptBonus(state, d, relD, boba) == ActivityMemorySystem.RegularAcceptBonus, "regular activity accept bonus");
            Check(relD.memories.Any(m => m.memoryTag == "regular_spot" || m.memoryTag == "regular_ritual"), "regular memory");

            // 6. เกมเดิมพันสูงจบไม่สวย: ขอพักเฉพาะเกมนั้น
            var e = mates[4];
            var relE = Prep(e);
            var mono = SocialCatalog.FindActivity("monopoly_board");
            ActivityMemorySystem.OnActivityResolved(state, e, relE, mono, false, true, false, 10, null);
            Check(Last(relE)?.memoryTag == "highstakes_meltdown", "meltdown memory");
            string why = SocialSystem.ActivityBlockReason(state, e, mono);
            Check(why != null && Rendered(why), "avoided activity shows a reason");
            Check(!ActivityMemorySystem.IsAvoided(state, relE, "checkers"), "other activities stay open");
            Check(Last(relE).sentiment < 0 && ActivityMemorySystem.TalkCallback(state, e, relE, SocialCatalog.RegularTopics.First(t => t.Category == "games"), 30, state.clock.Turn + 10) == "",
                "bad memories are not recalled cheerfully");

            // 7. คำท้าแก้มือ: NPC แพ้แล้วกลับมาท้า ผ่านการ์ดคำชวน
            state.social.delayedQueue.Clear();
            SocialSystem.QueueConsequence(state, a.id, a.id, state.clock.Turn, "act_rematch_vow", "checkers", "", 0, 0, 0, 0, 0, false);
            ProcessNow();
            Check(state.social.activityInviteOffers != null && state.social.activityInviteOffers.Any(i => i.reason == "rematch" && i.studentId == a.id), "rematch offer created");
            a.lastInviteTurn = -99;
            NpcInviteSystem.Generate(state, new System.Random(5));
            Check(state.social.pendingInvites.Any(i => i.reason == "rematch" && i.activityId == "checkers") || SocialSystem.HasPendingEvent(state) || RomanceSystem.HasPendingScene(state),
                "rematch invite reaches the invite queue");

            // 8. รื้อฟื้นตอนคุยหมวดเดียวกัน
            var games = SocialCatalog.RegularTopics.First(t => t.Category == "games");
            string recall = "";
            for (int t = 0; t < 40 && recall.Length == 0; t++)
                recall = ActivityMemorySystem.TalkCallback(state, b, relB, games, 20, state.clock.Turn + 5 + t);
            Check(recall.Length > 0 && Rendered(recall), "activity memory recalled while chatting about games");
            Check(relB.memories.Any(m => m.memoryTag == "undo_mercy" && m.recalled), "recalled memory marked");

            // 9. ตัดคิวความทรงจำ: ไม่เกิน 24 ระดับ 3 ไม่เกิน 6 และไม่ถูกลบ
            var f6 = mates[5];
            var relF = Prep(f6);
            for (int i = 0; i < 8; i++)
                SocialSystem.AddMemory(state, relF, new SocialMemory { kind = "activity", topicId = "park_walk", intensity = 3, memoryTag = "crisis_anchor_moment", sentiment = 40 });
            for (int i = 0; i < 30; i++)
                SocialSystem.AddMemory(state, relF, new SocialMemory { kind = "talk", intensity = 1 });
            Check(relF.memories.Count <= 24, "memories capped at 24");
            Check(relF.memories.Count(m => ActivityMemorySystem.Intensity(m) >= 3) == ActivityMemorySystem.MaxPinned, "unforgettable capped at 6");
            Check(relF.memories.Count(m => m.memoryTag == "crisis_anchor_moment") == 8, "unforgettable and demoted memories survive pruning");

            // 10. ชื่อเสียงระดับโรงเรียน: เล่นซ้ำเกิน 2 ครั้งต่อสัปดาห์ไม่ขึ้น และฉายาเปลี่ยนเมื่อถึงเกณฑ์
            var rep = ActivityMemorySystem.Rep(state);
            Check(rep.sportsmanship > 0, "sportsmanship starts initialized");
            var g = mates[6];
            var relG = Prep(g);
            var hoops = SocialCatalog.FindActivity("lunch_hoops");
            int fame0 = rep.sportFame;
            for (int i = 0; i < 4; i++)
                ActivityMemorySystem.OnActivityResolved(state, g, relG, hoops, false, false, false, 10, null);
            Check(rep.sportFame == fame0 + 4, "fame diminishing returns within a week (" + (rep.sportFame - fame0) + ")");
            rep.boardFame = 80;
            state.clock.week++;
            ActivityMemorySystem.OnActivityResolved(state, g, relG, SocialCatalog.FindActivity("thai_chess"), false, false, false, 10, null);
            Check(rep.titleId == "board_2", "title follows the top fame lane");
            Check(Rendered(Loc.Get("game.act.title." + rep.titleId)), "title text");

            // 11. สถานะพิเศษจากการแข่งกันสูสี
            var h = mates[7];
            var relH = Prep(h, 50, 50, 62);
            relH.activityRivalry = 4;
            string respId = SocialSystem.EvaluateRespectStatus(state, h, relH).Id;
            Check(respId == "worthy_rival", "rivalry unlocks worthy rival (" + respId + ")");

            // 12. อูโน่: ลง +2/ข้ามตารัว ๆ ใส่คนขี้หงุดหงิด เข็ดเกมอูโน่ 2-4 สัปดาห์ (ไม่ว่าใครชนะ)
            var uno = SocialCatalog.FindActivity("uno_cards");
            var hot = mates.Skip(8).FirstOrDefault(x =>
                MinigameNpcBrain.BuildProfile(state, x, Prep(x), uno, MinigameKind.MiniUno).TiltSensitivity >= 0.5f);
            Check(hot != null, "a hot-headed classmate exists");
            if (hot != null)
            {
                var relHot = Prep(hot, 45, 40);
                var spam = new MinigameResult { Kind = MinigameKind.MiniUno, Outcome = MinigameOutcome.Loss, PlayerScore = 0, NpcScore = 1, PlayerHarsh = 3 };
                SocialSystem.CompleteDeferredInSchoolActivity(state, hot, "uno_cards", spam);
                var stHot = ActivityMemorySystem.Stat(relHot, "uno_cards", false);
                int weeks = (stHot.avoidUntilTurn - state.clock.Turn) / 3;
                Check(Last(relHot)?.memoryTag == "uno_betrayal" && stHot.avoidTag == "betrayal", "+2 spam on a hothead is remembered as betrayal");
                Check(stHot.avoidUntilTurn - state.clock.Turn >= 6 && stHot.avoidUntilTurn - state.clock.Turn <= 12, "uno ban lasts 2-4 weeks (" + weeks + ")");
                Check(SocialSystem.ActivityBlockReason(state, hot, uno) == ActivityMemorySystem.AvoidReason(state, hot, relHot, uno), "uno card shows the sulk reason");
                Check(!ActivityMemorySystem.IsAvoided(state, relHot, "checkers"), "only uno is banned");

                // 13. ง้อ: ใช้พลังงาน วันละครั้ง สำเร็จแล้วกลับมาชวนได้ทันที
                state.player.energy = 100;
                Check(ActivityMemorySystem.MakeUpBlockReason(state, hot, relHot, uno) == null, "can try to make up");
                int chance = ActivityMemorySystem.MakeUpChance(state, hot, relHot, uno);
                Check(chance >= 15 && chance <= 90, "make-up chance in range (" + chance + ")");
                int e0 = state.player.energy;
                var mk = ActivityMemorySystem.MakeUp(state, hot, relHot, uno);
                Check(state.player.energy == e0 - mk.Energy && mk.Energy >= 2, "make-up costs energy");
                Check(Rendered(mk.Headline), "make-up result text");
                if (!mk.Ok)
                {
                    Check(ActivityMemorySystem.MakeUpBlockReason(state, hot, relHot, uno) != null, "one make-up try per day");
                    Check(ActivityMemorySystem.IsAvoided(state, relHot, "uno_cards"), "failed make-up keeps the ban");
                }
                relHot.close = 95; relHot.trust = 95;
                for (int day = 0; day < 20 && ActivityMemorySystem.IsAvoided(state, relHot, "uno_cards"); day++)
                {
                    state.clock.day++;
                    state.player.energy = 100;
                    mk = ActivityMemorySystem.MakeUp(state, hot, relHot, uno);
                }
                Check(mk.Ok && !ActivityMemorySystem.IsAvoided(state, relHot, "uno_cards"), "making up lifts the ban early");
                Check(SocialSystem.ActivityBlockReason(state, hot, uno) == null, "uno can be asked again");
            }

            // 14. ซุ่มซ้อมแก้ทาง: ป้ายขึ้นเมื่อแพ้ผู้เล่นติดกัน 2 ครั้งขึ้นไป ฝีมือเพิ่มไม่เกิน 12
            stA.streak = 5;
            var trainedProf = MinigameNpcBrain.BuildProfile(state, a, relA, SocialCatalog.FindActivity("checkers"), MinigameKind.MiniCheckers);
            stA.streak = 0;
            var calmProf = MinigameNpcBrain.BuildProfile(state, a, relA, SocialCatalog.FindActivity("checkers"), MinigameKind.MiniCheckers);
            Check(trainedProf.Trained && !calmProf.Trained, "trained badge only after a losing streak");
            Check(trainedProf.DomainSkill - calmProf.DomainSkill <= 12, "training bonus capped at 12");
            Check(Rendered(Loc.Get("game.mg.tag.trained")), "trained badge text");

            passed = count - failures.Count;
            return failures;
        }
    }
}
