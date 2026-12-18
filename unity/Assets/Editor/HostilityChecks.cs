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
    /// ตรวจระบบความเกลียดฉบับเขียนใหม่ (2026-12-06 ดู docs/hostility-rewrite-plan.md):
    /// การด่า 48 หัวข้อ การแกล้ง 12 แบบ ระดับความเกลียด 4 ระดับ + ป้าย 2 แบบ ระดับเป็นที่สงสัย คดีที่ครูสืบเงียบ 1–2 เทิร์น
    /// ทัณฑ์บน 0-5 ซึมเศร้า ขอโทษ 4 แบบ ตอนจบ 2 แบบ ความรัก 4 เส้นทาง การย้ายเซฟเก่า และกติกา "ทำไม่ได้ต้องมีเหตุผล"
    /// </summary>
    public static class HostilityChecks
    {
        static readonly string[] Languages = { "th", "en", "fil", "id", "zh-TW" };

        [MenuItem("Class and Clan/Validate Hostility Patch")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[HostilityChecks] " + f);
            Debug.Log($"[HostilityChecks] passed {passed}, failed {failures.Count}");
        }

        static CharacterData SampleCharacter()
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ";
            c.lastName = "ศรีสวัสดิ์";
            c.nickname = "ภูมิ";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 5;
            c.traits = new List<string> { "honest", "hot_headed" };
            c.school = School.SchoolSettings.CreateDefault();
            return c;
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

            // โหลดข้อมูลหลักสูตร ม.1–ม.6 และคลังโจทย์จากดิสก์เพื่อให้ทดสอบนอก Unity ได้ครบถ้วน
            string currDir = Path.Combine(locDir, "..", "Data", "Curriculum");
            string unitsPath = Path.Combine(currDir, "curriculum_units.txt");
            if (File.Exists(unitsPath))
                CurriculumCatalog.LoadFromText(File.ReadAllText(unitsPath));
            string clubsPath = Path.Combine(locDir, "..", "Data", "Clubs", "clubs.txt");
            if (File.Exists(clubsPath))
                ClubCatalog.LoadFromText(File.ReadAllText(clubsPath));
            for (int g = 1; g <= GameCatalog.Grades; g++)
            {
                string qp = Path.Combine(currDir, "questions_m" + g + ".txt");
                if (File.Exists(qp))
                    CurriculumQuestionBank.RegisterForGrade(g, CurriculumQuestionBank.Parse(File.ReadAllText(qp)));
            }

            // 1. Catalog structure
            Check(HostilityCatalog.NegTalkCategories.Length == 8, "Expected 8 negative talk categories");
            Check(HostilityCatalog.NegativeTalks.Length == 48, "Expected 48 negative talk topics (8x6)");
            foreach (var cat in HostilityCatalog.NegTalkCategories)
                Check(HostilityCatalog.NegTalksInCategory(cat).Count == 6, $"Category {cat} should have 6 topics");

            Check(HostilityCatalog.BullyActions.Length == 12, "Expected 12 bullying actions");
            Check(HostilityCatalog.BullyActions.All(a => a.EnergyCost == 1), "Every bully action must cost 1 energy");
            Check(HostilityCatalog.BullyActions.Count(a => a.Severity == 1) == 4, "Expected 4 mild bully actions");
            Check(HostilityCatalog.BullyActions.Count(a => a.Severity == 2) == 4, "Expected 4 medium bully actions");
            Check(HostilityCatalog.BullyActions.Count(a => a.Severity == 3) == 4, "Expected 4 severe bully actions");
            Check(HostilityCatalog.HateTiers.Length == 4, "Expected 4 hate tiers");
            Check(HostilityCatalog.HateTags.Length == 2, "Expected 2 hate tags");
            Check(HostilityCatalog.ApologyKinds.Length == 4, "Expected 4 apology kinds");
            Check(HostilityCatalog.DefenseIds.Length == 5, "Expected 5 investigation defenses");
            Check(HostilityCatalog.TierOf(0).Id == "none" && HostilityCatalog.TierOf(19).Id == "none", "Hate 0-19 = none");
            Check(HostilityCatalog.TierOf(20).Id == "irritated" && HostilityCatalog.TierOf(44).Id == "irritated", "Hate 20-44 = irritated");
            Check(HostilityCatalog.TierOf(45).Id == "hostile" && HostilityCatalog.TierOf(74).Id == "hostile", "Hate 45-74 = hostile");
            Check(HostilityCatalog.TierOf(75).Id == "enemy" && HostilityCatalog.TierOf(100).Id == "enemy", "Hate 75-100 = enemy");

            // 2. Localization parity & no middle dot
            var keySets = new Dictionary<string, HashSet<string>>();
            foreach (var lang in Languages)
            {
                string path = Path.Combine(locDir, lang, "game.json");
                Check(File.Exists(path), $"Missing localization file {path}");
                if (!File.Exists(path)) continue;
                var map = FlatJson.Parse(File.ReadAllText(path));
                keySets[lang] = new HashSet<string>(map.Keys);
                foreach (var kv in map)
                    if (kv.Value.Contains('\u00b7'))
                        failures.Add($"Middle dot found in {lang}/game.json key {kv.Key}");
                foreach (var nt in HostilityCatalog.NegativeTalks)
                    Check(map.ContainsKey("game.hos.nt." + nt.Id), $"Missing {lang} key game.hos.nt.{nt.Id}");
                foreach (var ba in HostilityCatalog.BullyActions)
                    Check(map.ContainsKey("game.hos.bully." + ba.Id), $"Missing {lang} key game.hos.bully.{ba.Id}");
                foreach (var t in HostilityCatalog.HateTiers)
                    Check(map.ContainsKey("game.hos.st." + t.Id) && map.ContainsKey("game.hos.st." + t.Id + ".desc"), $"Missing {lang} tier key {t.Id}");
                foreach (var t in HostilityCatalog.HateTags)
                    Check(map.ContainsKey("game.hos.st." + t) && map.ContainsKey("game.hos.st." + t + ".desc"), $"Missing {lang} tag key {t}");
                foreach (var d in HostilityCatalog.DefenseIds)
                    Check(map.ContainsKey("game.hos.inv.def." + d) && map.ContainsKey("game.hos.inv.def." + d + ".desc"), $"Missing {lang} defense key {d}");
                foreach (var k in new[] { "game.hos.err.ended", "game.hos.err.unavailable", "game.hos.feed.inv_hint", "game.hos.inv.charge_many", "game.hos.apol.cost", "game.hos.apol.cost_money",
                    "game.feed.load_older", "game.hos.inv.out.first_warn", "game.hos.feed.inv_warned", "game.hos.status_line.warned" })
                    Check(map.ContainsKey(k) && map[k].Length > 0, $"Missing {lang} key {k}");
            }
            if (keySets.ContainsKey("th"))
            {
                foreach (var lang in Languages)
                    if (keySets.ContainsKey(lang))
                        Check(keySets["th"].SetEquals(keySets[lang]), $"Key parity mismatch between th and {lang}");
            }

            // 3. World & Toxic NPC distribution
            var state = WorldGenerator.Generate(SampleCharacter(), 4242);
            WorldGenerator.Place(state, 5);
            int toxicCount = state.world.students.Count(s => s.bullyArchetype > 0);
            double toxicPct = 100.0 * toxicCount / Math.Max(1, state.world.students.Count);
            Check(toxicPct >= 4.0 && toxicPct <= 25.0, $"Toxic NPC ratio out of expected range: {toxicPct:F1}%");

            // Pick a classmate target
            var room = state.MyRoom;
            var victim = state.world.students.Skip(room.firstStudent).Take(room.studentCount)
                .First(s => s.id != state.player.studentId);
            victim.traits = new[] { "timid", "sensitive_feelings", "overthinker", "loner" };
            victim.cliqueId = -1;

            // 4. Negative talk mechanics
            int e0 = state.player.energy;
            int cond0 = state.player.conduct;
            var ntRes = HostilitySystem.DoNegativeTalk(state, victim, HostilityCatalog.FindNegTalk("nt_looks_6"));
            Check(ntRes.Ok, "DoNegativeTalk should succeed");
            Check(state.player.energy < e0, "DoNegativeTalk should consume energy");
            Check(state.player.conduct < cond0, "DoNegativeTalk should reduce conduct");
            var rel = PeopleSystem.FindStudentRelation(state, victim.id);
            Check(rel != null && rel.hate > 0, "DoNegativeTalk should increase hate");
            Check(state.player.suspicion > 0 && state.player.suspicion <= 100, "DoNegativeTalk should raise suspicion within 0-100");

            // 5. Bullying action (1 energy) + defenseless escalation
            int eBeforeBully = state.player.energy;
            var bRes = HostilitySystem.DoBullyAction(state, victim, HostilityCatalog.FindBullyAction("public_expose"));
            Check(bRes.Ok, "DoBullyAction should succeed");
            Check(eBeforeBully - state.player.energy == 1, "DoBullyAction must consume exactly 1 energy");
            Check(rel.bullyHits == 1 && rel.severeBullyHits == 1, "Bully hit counters should increment");
            Check(state.social.classHostility > 0, "Public bullying of weak victim should increase classHostility");
            Check(state.player.sinTags.Contains("bully_weak"), "Bullying defenseless target should add bully_weak sin tag");

            // High hate blocks friendly activities
            rel.hate = 80;
            HostilitySystem.EvaluateHateStatus(state, victim, rel);
            Check(rel.hateStatus == "enemy", "Hate 80 should be enemy tier");
            Check(HostilitySystem.IsHostileRefusing(rel), "Enemy tier should block friendly interactions");
            Check(!SocialSystem.CanAskFreeTutor(state, victim, rel), "High hate should block free tutor");
            Check(HostilitySystem.CanShowApology(rel), "Apology button should appear at irritated tier or above");
            Check(HostilitySystem.CloseCapPenaltyFromHate(rel) == 15, "Enemy tier caps closeness at 15");

            // ป้ายเหยื่อที่หวาดกลัว: แกล้งซ้ำ 2 ครั้งกับคนขี้กลัว · หายเมื่อความเกลียดกลับมาระดับปกติ
            rel.bullyHits = 2;
            rel.hate = 40;
            HostilitySystem.EvaluateHateStatus(state, victim, rel);
            Check(rel.tagTerrified && rel.hateStatus == "irritated", "Terrified tag sits beside the tier, not instead of it");
            rel.hate = 10;
            HostilitySystem.EvaluateHateStatus(state, victim, rel);
            Check(!rel.tagTerrified, "Terrified tag clears when hate returns to none tier");

            // 6. Apology system & Enemies-to-Lovers unlock
            rel.hate = 20;
            rel.peakHate = 75;
            rel.lastApologyTurn = -99;
            state.player.money = 500;
            state.player.energy = 30;
            var apRes = HostilitySystem.DoApologize(state, victim, HostilityCatalog.FindApology("public_apology"));
            Check(apRes.Ok, "DoApologize should execute");
            var apAgain = HostilitySystem.DoApologize(state, victim, HostilityCatalog.FindApology("sincere_private"));
            Check(!apAgain.Ok && apAgain.Headline.Length > 0, "Second apology the same turn must fail with a reason");

            // ป้ายตัดขาดถาวร: เคยสนิท 60 แล้วเกลียด 65 · หายเมื่อได้รับการให้อภัยเท่านั้น
            rel.peakClose = 70;
            rel.hate = 66;
            HostilitySystem.EvaluateHateStatus(state, victim, rel);
            Check(rel.tagBurned, "Burned tag should be set after close 60 then hate 65");
            rel.hate = 30;
            HostilitySystem.EvaluateHateStatus(state, victim, rel);
            Check(rel.tagBurned, "Burned tag stays until forgiven");

            // 6b. คดี: ฟ้องแล้วครูสืบเงียบ 1–2 เทิร์น ฟ้องซ้ำระหว่างสืบรวมเป็นคดีเดียว
            state.social.investigation.active = false; // ล้างคดีที่อาจเกิดจากการด่าหรือแกล้งข้างบน
            Check(InvestigationSystem.FileCase(state, victim, "nt_looks_6", "game.hos.nt.nt_looks_6", 1, new List<int>()), "FileCase should open a case");
            int open = state.social.investigation.openTurn - state.clock.Turn;
            Check(open >= InvestigationSystem.SilentTurnsMin && open <= InvestigationSystem.SilentTurnsMax, "Case must stay silent 1-2 turns");
            Check(InvestigationSystem.HasCase(state) && InvestigationSystem.IsSilent(state) && !InvestigationSystem.HasPending(state), "Silent case must not open the investigation room yet");
            Check(InvestigationSystem.FileCase(state, victim, "public_expose", "game.hos.bully.public_expose", 3, new List<int> { victim.id + 1 }), "Second report during silence should merge");
            Check(state.social.investigation.caseCount == 2 && state.social.investigation.severity == 3, "Merged case keeps the highest severity");
            state.social.investigation.openTurn = state.clock.Turn;
            Check(InvestigationSystem.HasPending(state), "Case opens once openTurn is reached");
            Check(!InvestigationSystem.FileCase(state, victim, "nt_looks_1", "game.hos.nt.nt_looks_1", 1, null), "No merge after the room opened");
            state.social.investigation.active = false;

            // 7. Investigation & Probation -> Expelled Ending
            InvestigationSystem.FileCase(state, victim, "public_expose", "game.hos.bully.public_expose", 3, new List<int> { victim.id });
            state.social.investigation.openTurn = state.clock.Turn;
            Check(InvestigationSystem.HasPending(state), "Investigation should be pending");
            state.player.probationPoints = 3;
            state.player.skills[0] = 0; // force fail on argue
            InvestigationSystem.SubmitDefense(state, "argue");
            Check(state.social.investigation.resolved, "Investigation should resolve after defense");
            state.player.probationPoints = HostilitySystem.MaxProbationPoints;
            bool expelled = InvestigationSystem.FinishInvestigation(state);
            Check(expelled && state.player.ended && state.player.endingId == "expelled", "Probation 5/5 must trigger expelled ending");
            Check(!InvestigationSystem.HasCase(state), "Finished case must close");

            // ทำไม่ได้ต้องมีเหตุผลเสมอ (ไม่มีข้อความว่าง)
            var endedRes = HostilitySystem.DoBullyAction(state, victim, HostilityCatalog.FindBullyAction("hide_stationery"));
            Check(!endedRes.Ok && endedRes.Headline.Length > 0, "Actions after ending must fail with a reason");
            Check(HostilitySystem.BullyBlockReason(state, victim, HostilityCatalog.FindBullyAction("hide_stationery")) != null, "Bully rows must be disabled after ending");
            var nullRes = HostilitySystem.DoNegativeTalk(state, victim, null);
            Check(!nullRes.Ok && nullRes.Headline.Length > 0, "Invalid action must fail with a reason");

            // 8. Depression & Withdrawn Ending
            var state2 = WorldGenerator.Generate(SampleCharacter(), 9001);
            WorldGenerator.Place(state2, 5);
            int baseMaxE = TurnEngine.EnergyMax(state2, 0);
            state2.player.happiness = 5;
            for (int i = 0; i < 3; i++)
            {
                state2.player.happiness = 5;
                HostilitySystem.OnTurnAdvance(state2, new System.Random(10 + i));
            }
            Check(state2.player.depressed, "3 turns with happiness < 15 should trigger player depression");
            Check(TurnEngine.EnergyMax(state2, 0) < baseMaxE, "Depression should lower max energy");
            Check(PeopleSystem.MoodOf(state2, state2.Me).Id == "depressed", "Depressed player should show depressed mood");

            // Guidance counselor heals depression
            var guidance = state2.world.teachers.FirstOrDefault(t => t.role == "guidance");
            if (guidance != null)
            {
                Check(HostilitySystem.TryGuidanceCounselingHeal(state2, guidance), "Guidance teacher should heal player depression");
                Check(!state2.player.depressed, "Player depression should clear after guidance counseling");
            }

            // 4 consecutive turns with happiness <= 8 triggers withdrawn ending
            state2.player.critHapStreak = 3;
            state2.player.happiness = 6;
            HostilitySystem.OnTurnAdvance(state2, new System.Random(99));
            Check(state2.player.ended && state2.player.endingId == "withdrawn", "4 turns with happiness <= 8 must trigger withdrawn ending");

            int turnBefore = state2.clock.Turn;
            TurnEngine.Advance(state2);
            Check(state2.clock.Turn == turnBefore, "TurnEngine.Advance must not advance after ending");

            // 9. Romance hooks (all 4 new conflict-driven routes)
            var state3 = WorldGenerator.Generate(SampleCharacter(), 7777);
            WorldGenerator.Place(state3, 5);
            var targetRom = state3.world.students.Skip(state3.MyRoom.firstStudent).Take(state3.MyRoom.studentCount)
                .First(s => s.id != state3.player.studentId);
            var rRom = PeopleSystem.FindOrCreateStudentRelation(state3, targetRom);
            rRom.known = true;
            rRom.peakHate = 60;
            rRom.hate = 10;
            RomanceSystem.OnSincereApology(state3, targetRom, rRom);
            Check(RomanceSystem.HasPendingScene(state3), "Enemies-to-lovers apology should queue enemies_spark scene");
            state3.romance.pending.Clear();

            // ฉากหัวใจเกิดได้เฉพาะคนที่รู้สึกเชิงคนรักกับผู้เล่นได้ จึงไล่หาเพื่อนร่วมห้องคนแรกที่ฉากเกิดได้ (ไม่ผูกกับลำดับในห้อง)
            Student targetRom2 = null;
            Relation rRom2 = null;
            foreach (var cand in state3.world.students.Skip(state3.MyRoom.firstStudent).Take(state3.MyRoom.studentCount)
                .Where(s => s.id != state3.player.studentId && s.id != targetRom.id))
            {
                var rc = PeopleSystem.FindOrCreateStudentRelation(state3, cand);
                rc.known = true;
                rc.protectedByPlayer = true;
                RomanceSystem.OnProtectedNpc(state3, cand, rc);
                if (RomanceSystem.HasPendingScene(state3)) { targetRom2 = cand; rRom2 = rc; break; }
            }
            Check(targetRom2 != null, "Protector action should queue protector_bond scene");
            if (targetRom2 == null) { passed = count - failures.Count; return failures; }
            Check(RomanceSystem.HeartTopicsFor(state3, targetRom2).Any(t => t.Id == "hrt_safe_harbor"), "Protector should unlock hrt_safe_harbor");
            state3.romance.pending.Clear();

            targetRom2.bullyArchetype = 4;
            RomanceSystem.OnTeaseExchange(state3, targetRom2, rRom2);
            Check(RomanceSystem.HeartTopicsFor(state3, targetRom2).Any(t => t.Id == "hrt_tease_flirt"), "Teasing bully archetype should unlock hrt_tease_flirt");

            // 11. ย้ายเซฟเก่า: ค่าบาปเข้าระดับเป็นที่สงสัย สถานะพิเศษเดิมกลายเป็นป้าย
            var state5 = WorldGenerator.Generate(SampleCharacter(), 3131);
            WorldGenerator.Place(state5, 5);
            state5.social.hostilityV2 = false;
            state5.player.sinScore = 140;
            state5.player.suspicion = 0;
            var oldT = state5.world.students.Skip(state5.MyRoom.firstStudent).Take(state5.MyRoom.studentCount).First(s => s.id != state5.player.studentId);
            var oldRel = PeopleSystem.FindOrCreateStudentRelation(state5, oldT);
            oldRel.hate = 70;
            oldRel.hateStatus = "burned_bridge";
            HostilitySystem.EnsureMigrated(state5);
            Check(state5.player.suspicion == 100 && state5.player.sinScore == 0, "Old sin score should migrate into suspicion capped at 100");
            Check(oldRel.tagBurned && oldRel.hateStatus == "hostile", "Old burned_bridge status should become a tag over the hostile tier");

            // 10. Probation decay on clean new school year
            var state4 = WorldGenerator.Generate(SampleCharacter(), 5555);
            WorldGenerator.Place(state4, 5);
            state4.player.probationPoints = 2;
            state4.player.conduct = 85;
            state4.player.lastProbationYear = 0;
            state4.Me.grade = 2;
            HostilitySystem.OnNewSchoolYear(state4);
            Check(state4.player.probationPoints == 1, "Clean academic year should decay probation by 1");

            // 12. Regression checks for P3 (no self-relation), P4 (feed cap), and P6 (first minor warning, cooldown, no duplicate report)
            var state6 = WorldGenerator.Generate(SampleCharacter(), 6262);
            WorldGenerator.Place(state6, 5);
            Check(PeopleSystem.FindOrCreateStudentRelation(state6, state6.Me) == null, "P3: FindOrCreateStudentRelation must never create self-relation");
            foreach (var r in state6.relations) r.close = 10; // ensure no close friend helper
            state6.player.depressed = true;
            state6.social.pendingEvent = new PendingSocialEvent { active = true, eventId = "hos_depression_support", primaryStudentId = -1, secondaryStudentId = -1, turnKey = 10 };
            var depOut1 = SocialSystem.ResolvePostTurnEvent(state6, "visit_guidance", 50);
            Check(!state6.player.depressed && depOut1.Headline.Length > 0, "P3: visit_guidance without friend heals depression");
            Check(state6.relations.All(r => r.student != state6.player.studentId), "P3: visit_guidance without friend must not create self-relation");

            state6.player.depressed = true;
            state6.social.pendingEvent = new PendingSocialEvent { active = true, eventId = "hos_depression_support", primaryStudentId = state6.player.studentId, secondaryStudentId = -1, turnKey = 12 };
            var depOut2 = SocialSystem.ResolvePostTurnEvent(state6, "open_up_heal", 50);
            Check(!state6.player.depressed && depOut2.Headline.Length > 0, "P3: open_up_heal without friend heals depression cleanly");
            Check(state6.relations.All(r => r.student != state6.player.studentId), "P3: legacy self primaryStudentId must not create self-relation");

            var friendHelper = state6.world.students.Skip(state6.MyRoom.firstStudent).Take(state6.MyRoom.studentCount).First(s => s.id != state6.player.studentId);
            var friendRel = PeopleSystem.FindOrCreateStudentRelation(state6, friendHelper);
            friendRel.known = true;
            friendRel.close = 60;
            int closeBefore = friendRel.close, trustBefore = friendRel.trust;
            state6.player.depressed = true;
            state6.social.pendingEvent = new PendingSocialEvent { active = true, eventId = "hos_depression_support", primaryStudentId = friendHelper.id, secondaryStudentId = -1, turnKey = 14 };
            SocialSystem.ResolvePostTurnEvent(state6, "open_up_heal", 50);
            Check(friendRel.close > closeBefore && friendRel.trust > trustBefore && state6.relations.All(r => r.student != state6.player.studentId),
                "P3: real friend helper still gains bond without self-relation");

            // P4: Feed cap
            for (int i = 0; i < TurnEngine.MaxFeedEntries + 450; i++)
            {
                if (i % 8 == 0) state6.clock.Next();
                TurnEngine.AddFeed(state6, "Info", "game.feed.allowance", "n:100");
            }
            Check(state6.feed.Count <= TurnEngine.MaxFeedEntries, "P4: Feed must stay bounded within MaxFeedEntries");

            // P6: First minor warning, case cooldown, severe bypass, and no duplicate prosecution
            var state7 = WorldGenerator.Generate(SampleCharacter(), 7373);
            WorldGenerator.Place(state7, 5);
            var vic7 = state7.world.students.Skip(state7.MyRoom.firstStudent).Take(state7.MyRoom.studentCount).First(s => s.id != state7.player.studentId);
            var rel7 = PeopleSystem.FindOrCreateStudentRelation(state7, vic7);
            rel7.hate = 80;
            state7.player.skills[0] = 0;
            Check(InvestigationSystem.FileCase(state7, vic7, "nt_looks_1", "game.hos.nt.nt_looks_1", 1, new List<int> { vic7.id }), "P6: minor case opens");
            state7.social.investigation.openTurn = state7.clock.Turn;
            InvestigationSystem.SubmitDefense(state7, "argue");
            Check(state7.social.minorWarningUsed && state7.social.investigation.probationAdded == 0 && state7.player.probationPoints == 0,
                "P6: first single minor offense gives official warning without probation");
            InvestigationSystem.FinishInvestigation(state7);
            Check(!InvestigationSystem.FileCase(state7, vic7, "nt_looks_2", "game.hos.nt.nt_looks_2", 1, null),
                "P6: minor case blocked during same-week investigation cooldown");
            Check(InvestigationSystem.FileCase(state7, vic7, "public_expose", "game.hos.bully.public_expose", 3, new List<int> { vic7.id }),
                "P6: severe case (severity 3) still opens and gets punished");
            state7.social.investigation.openTurn = state7.clock.Turn;
            state7.social.recentIncidents.Add(new BullyIncident { actorId = state7.player.studentId, victimId = vic7.id, kind = "nt_looks_6", severity = 3, turn = state7.clock.Turn, reported = false });
            InvestigationSystem.SubmitDefense(state7, "argue");
            Check(state7.player.probationPoints > 0, "P6: severe case adds probation points");
            InvestigationSystem.FinishInvestigation(state7);
            for (int i = 0; i < InvestigationSystem.CaseCooldownTurns + 1; i++) state7.clock.Next();
            HostilitySystem.FileReportFromConsequence(state7, vic7, rel7, "nt_looks_6", 3);
            Check(!InvestigationSystem.HasCase(state7), "P6: already-adjudicated incident must not be prosecuted twice");

            passed = count - failures.Count;
            return failures;
        }
    }
}
