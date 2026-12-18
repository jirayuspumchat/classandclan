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
    /// ตรวจระบบความรักในวัยเรียน (docs/Romances.md) โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Romance หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// จำลองการเล่นหลายร้อยวัน: หยอด สารภาพ คบ เดต ที่ประจำ ครูจับแยกที่นั่ง เลิก อกหัก ความรักของ NPC และบทสรุปวันจบ ม.6
    /// </summary>
    public static class RomanceChecks
    {
        static readonly string[] Languages = { "th", "en", "id", "zh-TW", "fil" };

        [MenuItem("Class and Clan/Validate Romance")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[RomanceChecks] " + f);
            Debug.Log($"[RomanceChecks] passed {passed}, failed {failures.Count}");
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
            c.traits = new List<string> { "kind", "observant", "shy", "foodie" };
            c.zodiacGuide = "leo";
            c.blood = "O";
            c.birthDay = 15;
            c.birthMonth = 6;
            c.school = School.SchoolSettings.CreateDefault();
            return c;
        }

        static bool Rendered(string text) =>
            !string.IsNullOrWhiteSpace(text) && !text.Contains("game.") && !text.Contains("{0}") && !text.Contains("{1}") && !text.Contains("{2}") && !text.Contains("·");

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string message)
            {
                count++;
                if (!ok) failures.Add(message);
            }

            // ---------- ข้อความ: คีย์ฝั่งหัวใจครบทุกภาษา ไม่มีจุดไข่ปลาคั่น ----------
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
            bool HeartKey(string k) => k.StartsWith("game.rom.") || k.StartsWith("game.soc.topic.hrt_") || k.StartsWith("school.") && k.Contains("romance");
            var thKeys = new HashSet<string>(tables["th"].Keys.Where(HeartKey));
            Check(thKeys.Count > 400, "romance copy present (" + thKeys.Count + ")");
            foreach (var code in Languages)
            {
                var keys = new HashSet<string>(tables[code].Keys.Where(HeartKey));
                Check(keys.SetEquals(thKeys), "romance key parity " + code);
                Check(keys.All(k => !tables[code][k].Contains("·")), "no middle dot in romance copy " + code);
            }
            foreach (var t in RomanceCatalog.HeartTopics)
                Check(Languages.All(code => tables[code].ContainsKey("game.soc.topic." + t.Id)), "heart topic label " + t.Id);
            foreach (var sc in RomanceCatalog.Scenes)
                Check(Languages.All(code => tables[code].ContainsKey("game.rom.sc." + sc.Id + ".title") && tables[code].ContainsKey("game.rom.sc." + sc.Id + ".say")),
                    "scene copy " + sc.Id);

            // ---------- โลกตัวอย่าง ----------
            var c = Sample();
            var state = WorldGenerator.Generate(c, 4242);
            WorldGenerator.Place(state, 1);
            var me = state.Me;
            int myId = me.id;
            var ro = RomanceSystem.Ensure(state);
            Check(RomanceSystem.Enabled(state), "romance on by default");

            // เพศวิถีของ NPC มีหลากหลาย และสัดส่วนที่รู้สึกเชิงคนรักกับผู้เล่นชายสมเหตุสมผล
            var students = state.world.students.Where(s => s.id != myId && !SocialSystem.IsGraduatedOrInactive(s)).ToList();
            double ratio = students.Count(s => RomanceSystem.NpcAttractedToPlayer(state, s)) / (double)students.Count;
            Check(ratio > 0.35 && ratio < 0.65, "attraction ratio " + ratio.ToString("0.00"));
            Check(students.Any(s => s.gender == "male" && RomanceSystem.NpcAttractedToPlayer(state, s)), "some boys can like a boy (LGBTQ+)");
            Check(students.Any(s => s.gender == "female" && !RomanceSystem.NpcAttractedToPlayer(state, s)), "some girls do not like boys");
            var classmates = students.Where(s => s.room == state.world.playerRoom).ToList();
            Check(classmates.All(s => RomanceCatalog.LoveStyles.Contains(RomanceSystem.LoveStyleOf(state, s))), "love style for every classmate");
            Check(classmates.Select(s => RomanceSystem.LoveStyleOf(state, s)).Distinct().Count() >= 3, "love styles vary in a room");
            Check(classmates.All(s => { int ch = RomanceSystem.Chemistry(state, s); return ch >= -15 && ch <= 25; }), "chemistry range");
            Check(students.Where(s => Math.Abs(s.grade - me.grade) > RomanceCatalog.MaxGradeGap).All(s => RomanceSystem.GapPenalty(state, s) > 0), "grade gap over 2 adds resistance");
            Check(students.Where(s => Math.Abs(s.grade - me.grade) <= RomanceCatalog.MaxGradeGap).All(s => RomanceSystem.GapPenalty(state, s) == 0 && RomanceSystem.NpcMayInitiate(state, s)), "grade gap up to 2 has no resistance");

            // คนที่ชอบผู้เล่นได้และอยู่ห้องเดียวกัน
            var x = classmates.First(s => RomanceSystem.NpcAttractedToPlayer(state, s) && RomanceSystem.PlayerOpenTo(state, s));
            var y = classmates.First(s => s.id != x.id && RomanceSystem.NpcAttractedToPlayer(state, s) && RomanceSystem.PlayerOpenTo(state, s));
            var friendOnly = classmates.FirstOrDefault(s => !RomanceSystem.NpcAttractedToPlayer(state, s));
            var relX = PeopleSystem.FindOrCreateStudentRelation(state, x);
            SocialSystem.EnsureNpcMind(state, x, relX);

            // ---------- หัวข้อสายหัวใจ (Opt-in) ----------
            relX.known = false;
            Check(RomanceSystem.HeartTopicsFor(state, x).Count == 0, "no heart topics with strangers");
            relX.known = true; relX.close = 10;
            var light = RomanceSystem.HeartTopicsFor(state, x);
            Check(light.Count == 5 && light.Any(t => t.Id == "hrt_compliment") && !light.Any(t => t.IsDeep), "light flirt topics open from the first acquaintance");
            relX.close = 60; relX.trust = 60; relX.peakClose = 60;
            var topics = RomanceSystem.HeartTopicsFor(state, x);
            Check(topics.Any(t => t.Id == "hrt_type") && topics.All(t => t.Category == "heart") && !topics.Any(t => t.Id.StartsWith("hrt_ex")), "heart topics for a close classmate");
            Check(topics.All(t => SocialCatalog.FindTopic(t.Id) == t && Rendered(t.Label())), "heart topic lookup and label");
            Check(!SocialSystem.AllTopicsShuffled(state, x, 0).Any(t => t.Category == "heart"), "heart topics are not mixed into the regular deck");
            state.player.energy = 99;
            var talk = SocialSystem.ExecuteTalk(state, x, "hrt_compliment", "", 20, 20, -1, 50);
            Check(talk.Acted && Rendered(talk.Reply), "heart talk reply rendered: " + talk.Reply);
            var lx = RomanceSystem.Link(state, x.id);
            Check(lx != null && lx.playerFeel > 0, "heart talk grows player feeling (opt-in)");
            int feelBefore = lx.playerFeel;
            state.player.energy = 99;
            SocialSystem.ExecuteTalk(state, x, SocialCatalog.RegularTopics[5].Id, "", 40, 40, -1, 50);
            Check(lx.playerFeel == feelBefore, "regular topics never raise player feeling");
            foreach (var t in new[] { "hrt_horoscope", "hrt_bloodtype", "hrt_worry", "hrt_dream" })
            {
                state.player.energy = 99; relX.actsToday = 0;
                var r = SocialSystem.ExecuteTalk(state, x, t, "", 20, 20, -1, 50);
                Check(r.Acted && Rendered(r.Reply), "reply rendered for " + t + ": " + r.Reply);
            }
            if (friendOnly != null)
            {
                var relF = PeopleSystem.FindOrCreateStudentRelation(state, friendOnly);
                relF.known = true; relF.close = 70;
                state.player.energy = 99;
                SocialSystem.ExecuteTalk(state, friendOnly, "hrt_type", "", 20, 20, -1, 50);
                Check((RomanceSystem.Link(state, friendOnly.id)?.npcFeel ?? 0) == 0, "no romantic feeling when orientation does not match");
            }

            // ปิดระบบในตั้งค่า
            state.character.school.romance = "off";
            Check(!RomanceSystem.Enabled(state) && RomanceSystem.HeartTopicsFor(state, x).Count == 0 && !RomanceSystem.CanConfess(state, x), "romance off hides heart content");
            state.character.school.romance = "on";

            // ---------- อ่านใจจากท่าที ----------
            lx.npcFeel = 50;
            string sig = RomanceSystem.CardSignal(state, x);
            Check(Rendered(sig), "card signal for a crush: " + sig);

            // ---------- วินาทีสารภาพ ----------
            lx.playerFeel = 60; lx.npcFeel = 90; relX.close = 75; relX.trust = 70;
            int savedEnergy = state.player.energy;
            int confessCost = RomanceSystem.ConfessEnergyCost(state, x);
            if (confessCost >= 1)
            {
                state.player.energy = 0;
                Check(RomanceSystem.CanShowConfess(state, x) && !RomanceSystem.CanConfess(state, x) && Rendered(RomanceSystem.ConfessBlockReason(state, x)),
                    "P5: confess blocked with reason at 0 energy");
                if (confessCost >= 2)
                {
                    state.player.energy = 1;
                    Check(RomanceSystem.CanShowConfess(state, x) && !RomanceSystem.CanConfess(state, x) && Rendered(RomanceSystem.ConfessBlockReason(state, x)),
                        "P5: confess blocked with reason at 1 energy when cost >= 2");
                }
            }
            state.player.energy = Math.Max(savedEnergy, confessCost + 2);
            int energyBeforeConfess = state.player.energy;
            Check(RomanceSystem.CanConfess(state, x), "confess option opens when feelings ripen");
            var conf = RomanceSystem.NewCardScene(state, "confess", x);
            var v0 = RomanceSystem.ViewOf(state, conf);
            Check(Rendered(v0.Title) && Rendered(v0.Say) && v0.Choices.Count == 5 && v0.Choices.All(ch => Rendered(ch.Label)), "confess beat 1 rendered");
            Check(v0.Choices.First(ch => ch.Id == "classroom").Block == null, "classmate can be confessed to in the classroom");
            Check(RomanceSystem.Choose(state, conf, "library") == null && conf.beat == 1, "confess moves to words");
            Check(RomanceSystem.Choose(state, conf, "sincere") == null && conf.beat == 2 && conf.result == "yes", "confession accepted: " + conf.result);
            var v2 = RomanceSystem.ViewOf(state, conf);
            Check(Rendered(v2.Say) && v2.Choices.Select(ch => ch.Id).SequenceEqual(new[] { "secret", "open" }), "after yes choose secret or open");
            var outc = RomanceSystem.Choose(state, conf, "open");
            Check(outc != null && Rendered(outc.Headline) && RomanceSystem.IsDating(state, x.id) && x.partnerId == myId, "dating after confession");
            Check(state.player.energy == energyBeforeConfess - confessCost, "P5: confess charges talk energy once");
            Check(relX.memories.Any(m => m.kind == "heart" && m.topicId == "confess"), "confession heart memory");
            Check(Rendered(GameText.Feed(state, new FeedEntry { key = relX.memories.Last(m => m.kind == "heart").summaryKey, args = relX.memories.Last(m => m.kind == "heart").summaryArgs })), "heart memory text");
            Check(!RomanceSystem.CanConfess(state, x) && RomanceSystem.CanBreakUp(state, x), "partner menu");

            // ปฏิเสธเพราะเพศวิถีไม่ตรง สุภาพและให้เกียรติ
            if (friendOnly != null)
            {
                var lf = RomanceSystem.Ensure(state).links.FirstOrDefault(l => l.studentId == friendOnly.id);
                if (lf == null) { lf = new RomanceLink { studentId = friendOnly.id }; RomanceSystem.Ensure(state).links.Add(lf); }
                lf.playerFeel = 60;
                var rf = RomanceSystem.NewCardScene(state, "confess", friendOnly);
                RomanceSystem.Choose(state, rf, "library");
                RomanceSystem.Choose(state, rf, "sincere");
                Check(rf.result == "no:not_attracted" && RomanceSystem.ViewOf(state, rf).Choices.Select(ch => ch.Id).SequenceEqual(new[] { "graceful", "still_friends" }),
                    "gentle refusal when orientation does not match");
                Check(Rendered(RomanceSystem.ViewOf(state, rf).Say), "refusal line rendered");
                var ro2 = RomanceSystem.Choose(state, rf, "still_friends");
                Check(ro2 != null && !RomanceSystem.IsDating(state, friendOnly.id), "still friends after refusal");
            }

            // ---------- ที่ประจำของคู่เรา + เดต ----------
            var lxd = RomanceSystem.Link(state, x.id);
            lxd.dateLog.Add("boba_cafe"); lxd.dateLog.Add("boba_cafe");
            state.player.energy = 99; state.player.money = 2000;
            var boba = SocialCatalog.FindActivity("boba_cafe");
            var booked = SocialSystem.TryScheduleActivity(state, x, "boba_cafe", true);
            Check(booked.Ok && SocialSystem.Ensure(state).scheduledActivities.Any(a => a.studentId == x.id && a.isDate), "date booked: " + booked.Message);
            TurnEngine.Advance(state);
            Check(lxd.ritualId == "boba_cafe" && lxd.dateCount >= 1, "third date at the same place becomes our place");
            Check(RomanceSystem.RitualDiscountFor(state, x, boba) == RomanceCatalog.RitualDiscount, "our place costs less energy once a week");

            // ---------- ครูจับแยกที่นั่ง ----------
            ro.seatSplitZone = StudyPlan.SeatFront;
            ro.seatSplitUntilTurn = state.clock.Turn + 3;
            string cur = state.study.seatZone;
            if (cur == StudyPlan.SeatFront) StudyPlan.TrySetSeatZone(state, StudyPlan.SeatMiddle, out _);
            Check(!StudyPlan.TrySetSeatZone(state, StudyPlan.SeatFront, out string seatErr) && seatErr == "game.rom.err.seat_split", "split seats cannot move back during cooldown");
            ro.seatSplitUntilTurn = -1;

            // ---------- คำชวนฝั่งหัวใจ ----------
            state.player.happiness = 25;
            x.lastInviteTurn = -99;
            NpcInvite heart = null;
            for (int i = 0; i < 20 && (heart == null || heart.kind != "comfort"); i++)
                heart = RomanceSystem.PickInvite(state, new System.Random(i), new HashSet<int>(), state.clock.Turn);
            Check(heart != null && heart.kind == "comfort", "partner comforts a worn-out player");
            if (heart != null)
            {
                Check(Rendered(RomanceSystem.InviteTitle(state, heart, x)) && Rendered(RomanceSystem.InviteSpeech(state, heart, x)), "invite text rendered");
                SocialSystem.Ensure(state).pendingInvites.Insert(0, heart);
                int hap0 = state.player.happiness;
                var ir = NpcInviteSystem.Accept(state, heart);
                Check(ir.Ok && Rendered(ir.Headline) && state.player.happiness > hap0, "comfort invite helps");
            }

            // ---------- เลิกกัน + สามฤดูของการอกหัก ----------
            var bk = RomanceSystem.NewCardScene(state, "breakup", x);
            Check(Rendered(RomanceSystem.ViewOf(state, bk).Say), "breakup scene rendered");
            RomanceSystem.Choose(state, bk, "honest");
            Check(Rendered(RomanceSystem.ViewOf(state, bk).Say), "breakup beat 2 rendered");
            var bo = RomanceSystem.Choose(state, bk, "thanks");
            Check(bo != null && Rendered(bo.Headline) && !RomanceSystem.IsDating(state, x.id) && x.partnerId < 0 && lxd.stage == "ex" && lxd.exFlavor == "kind",
                "kind breakup");
            Check(ro.heartbreakStage == 1 && ro.heartbreakExId == x.id, "heartbreak begins");
            Check(Rendered(RomanceSystem.CardSignal(state, x)), "ex signal rendered");
            Check(relX.memories.Where(m => m.kind == "heart").All(m => Rendered(RomanceSystem.MemoryTail(state, x, m))), "heart memories gain a bittersweet tail after breakup");

            // ---------- จำลองการเล่นยาว: ฉากหัวใจ ความรักของ NPC คู่แข่ง และอื่น ๆ ----------
            var fired = new Dictionary<string, int>();
            var rng = new System.Random(77);
            int healedAt = -1;
            var loveGossipSeen = new HashSet<GossipItem>();
            string badGossip = null;
            for (int turn = 0; turn < 240; turn++)
            {
                if (state.study.graduated) break;
                // ผู้เล่นใช้ชีวิตปกติ (อารมณ์ไม่ดิ่ง) คุยหัวข้อสายหัวใจกับ y เป็นระยะ และตอบฉากที่ค้าง
                state.player.energy = Math.Max(state.player.energy, 40);
                state.player.happiness = Math.Max(state.player.happiness, 65);
                var relY = PeopleSystem.FindOrCreateStudentRelation(state, y);
                relY.known = true;
                if (turn % 2 == 0 && !SocialSystem.IsGraduatedOrInactive(y))
                {
                    relY.close = Math.Max(relY.close, 45);
                    var hy = RomanceSystem.HeartTopicsFor(state, y);
                    if (hy.Count > 0) SocialSystem.ExecuteTalk(state, y, hy[rng.Next(hy.Count)].Id, "", 20, 25, -1, 50);
                }
                var ly = RomanceSystem.Link(state, y.id);
                if (ly != null && ly.stage == "" && RomanceSystem.CanConfess(state, y))
                {
                    var cs = RomanceSystem.NewCardScene(state, "confess", y);
                    while (true)
                    {
                        var vv = RomanceSystem.ViewOf(state, cs);
                        var pick = vv.Choices.FirstOrDefault(ch => ch.Block == null);
                        if (pick == null) break;
                        if (RomanceSystem.Choose(state, cs, pick.Id) != null) break;
                    }
                    fired["confess"] = fired.TryGetValue("confess", out var n0) ? n0 + 1 : 1;
                }
                // ไปเดตกับแฟนบ้าง
                if (ly != null && ly.stage == "dating" && turn % 4 == 1)
                {
                    state.player.money = Math.Max(state.player.money, 500);
                    SocialSystem.TryScheduleActivity(state, y, rng.Next(2) == 0 ? "park_walk" : "boba_cafe", true);
                }

                TurnEngine.Advance(state);

                int guard = 0;
                while (RomanceSystem.HasPendingScene(state) && guard++ < 10)
                {
                    var sc = RomanceSystem.CurrentScene(state);
                    fired[sc.sceneId] = fired.TryGetValue(sc.sceneId, out var n) ? n + 1 : 1;
                    RomanceSystem.SceneOutcome o = null;
                    int beats = 0;
                    while (o == null && beats++ < 5)
                    {
                        var vv = RomanceSystem.ViewOf(state, sc);
                        if (!Rendered(vv.Title) || !Rendered(vv.Say) || !vv.Choices.All(ch => Rendered(ch.Label)))
                            failures.Add("scene text " + sc.sceneId + " beat " + sc.beat + ": " + vv.Title + " / " + vv.Say);
                        var opts = vv.Choices.Where(ch => ch.Block == null).ToList();
                        if (opts.Count == 0) { failures.Add("scene without choices " + sc.sceneId); break; }
                        o = RomanceSystem.Choose(state, sc, opts[rng.Next(opts.Count)].Id);
                    }
                    count++;
                    if (o == null || !Rendered(o.Headline) || (o.Detail.Length > 0 && !Rendered(o.Detail)))
                        failures.Add("scene outcome " + sc.sceneId + ": " + (o?.Headline ?? "null") + " / " + (o?.Detail ?? ""));
                }
                // คำชวนฝั่งหัวใจที่เด้ง ตอบรับให้หมด
                while (NpcInviteSystem.HasPending(state))
                {
                    var inv = NpcInviteSystem.Current(state);
                    if (RomanceCatalog.IsRomanceInvite(inv.kind))
                    {
                        fired["invite." + inv.kind] = fired.TryGetValue("invite." + inv.kind, out var n2) ? n2 + 1 : 1;
                        var who = NpcInviteSystem.StudentOf(state, inv);
                        if (!Rendered(RomanceSystem.InviteSpeech(state, inv, who))) failures.Add("invite speech " + inv.kind);
                        state.player.energy = 99; state.player.money = Math.Max(state.player.money, 500);
                        var res = NpcInviteSystem.Accept(state, inv);
                        if (!res.Ok) NpcInviteSystem.Decline(state, inv);
                    }
                    else NpcInviteSystem.Decline(state, inv);
                }
                if (healedAt < 0 && ro.heartbreakStage == 0) healedAt = turn;
                foreach (var g in state.social.gossipPool)
                    if ((g.key == "new_couple" || g.key == "broke_up" || g.key == "crush_rumor") && loveGossipSeen.Add(g))
                    {
                        string gt = NpcLifeSystem.GossipText(state, g);
                        if (!Rendered(gt) && badGossip == null) badGossip = gt;
                    }

                // ค่าคงที่ที่ต้องจริงเสมอ
                foreach (var l in ro.links)
                {
                    if (l.playerFeel < 0 || l.playerFeel > 100 || l.npcFeel < 0 || l.npcFeel > 100 || l.affection < 0 || l.affection > 100)
                    { failures.Add("feeling out of range " + l.studentId); break; }
                    var s = state.world.students[l.studentId];
                    if (l.stage == "dating" && s.partnerId != myId) { failures.Add("partner not mutual " + l.studentId + " turn " + turn); break; }
                }
            }
            Check(healedAt >= 0, "heartbreak heals with time");
            var lyEnd = RomanceSystem.Link(state, y.id);
            Check(lyEnd != null && (lyEnd.stage == "dating" || lyEnd.stage == "ex"), "steady heart talks can lead to dating (y " + (lyEnd?.stage ?? "-") + " " + (lyEnd?.playerFeel ?? -1) + "/" + (lyEnd?.npcFeel ?? -1) + ")");
            var couples = state.world.students.Where(s => s.partnerId >= 0 && s.partnerId != myId).ToList();
            Check(couples.Count > 0, "NPCs fall in love with each other");
            Check(couples.All(s => state.world.students[s.partnerId].partnerId == s.id), "NPC couples are mutual");
            Check(loveGossipSeen.Any(g => g.key == "new_couple") && badGossip == null, "love gossip rendered (" + loveGossipSeen.Count + ") " + badGossip);
            Check(state.world.students.Where(s => s.problem == "heartbroken").All(s => Rendered(NpcLifeSystem.NarrativeOf(state, s))), "heartbroken narrative rendered");
            Check(fired.Count >= 3, "several heart scenes happened: " + string.Join(", ", fired.Select(kv => kv.Key + "=" + kv.Value)));
            Check(state.feed.Where(f => f.key != null && f.key.StartsWith("game.rom.")).All(f => Rendered(GameText.Feed(state, f))), "romance feed rendered");

            // ---------- ทุกฉากแสดงผลได้ (ทุกจังหวะที่ไปถึงได้ด้วยตัวเลือกแรก) ----------
            var other = classmates.First(s => s.id != x.id && s.id != y.id);
            foreach (var def in RomanceCatalog.Scenes)
            {
                var sc = new RomanceScene { sceneId = def.Id, studentId = x.id, otherId = other.id, arg = def.Id == "trait_shift" ? 0 : 0 };
                for (int b = 0; b < 4; b++)
                {
                    var vv = RomanceSystem.ViewOf(state, sc);
                    Check(Rendered(vv.Title) && Rendered(vv.Say) && vv.Choices.Count >= 2 && vv.Choices.All(ch => Rendered(ch.Label)), "scene renders " + def.Id + " beat " + b);
                    if (def.Id == "confess" || def.Id == "ex_reunion") break; // ต้องมีพลังงานและเงื่อนไขเฉพาะ ตรวจแยกไว้แล้ว
                    var pick = vv.Choices.FirstOrDefault(ch => ch.Block == null);
                    if (pick == null) break;
                    var o = RomanceSystem.Choose(state, sc, pick.Id);
                    if (o != null) { Check(Rendered(o.Headline), "outcome renders " + def.Id + " " + pick.Id + ": " + o.Headline); break; }
                }
            }
            ro.identity = new IdentityState();   // ตัวเลือกแรกของฉากค้นพบตัวเองเปลี่ยนเพศวิถีผู้เล่น ล้างก่อนตรวจส่วนถัดไป

            // ---------- จุดที่แก้รอบตรวจละเอียด ----------
            Check(new HashSet<string>(state.character.traits).SetEquals(state.Me.traits ?? new string[0]), "trait shift keeps player record and character in sync");
            ro.pending.Clear();
            ro.pending.Add(new RomanceScene { sceneId = "jealous", studentId = other.id, otherId = x.id });
            Check(!RomanceSystem.IsDating(state, other.id) && RomanceSystem.CurrentScene(state) == null, "stale couple scene is dropped when they are not dating");
            if (friendOnly != null)
            {
                var relFo = PeopleSystem.FindOrCreateStudentRelation(state, friendOnly);
                int pf0 = RomanceSystem.Link(state, friendOnly.id)?.playerFeel ?? 0;
                RomanceSystem.OnProtectedNpc(state, friendOnly, relFo);
                Check(!RomanceSystem.HasPendingScene(state) && (RomanceSystem.Link(state, friendOnly.id)?.playerFeel ?? 0) == pf0,
                    "protecting someone who cannot feel romance stays a friendship (no scene, player feeling untouched)");
            }
            var lToxic = RomanceSystem.Link(state, y.id);
            if (lToxic != null && lToxic.stage != "ex")
            {
                var relT = PeopleSystem.FindOrCreateStudentRelation(state, y);
                relT.known = true; relT.close = Math.Max(relT.close, 50); relT.actsToday = 0;
                int nf = lToxic.npcFeel;
                state.player.energy = 99;
                var tt = SocialSystem.ExecuteTalk(state, y, "hrt_toxic_test", "", 80, 40, -1, 50);
                Check(!tt.Acted || (lToxic.npcFeel <= nf && Rendered(tt.Reply)), "a sharp jab never raises romantic feeling: " + tt.Reply);
            }
            ro.pending.Clear();

            // ---------- หน้าคุยแบบตารางรวม 3 โทน (TalkDeck) ----------
            {
                var hearts = RomanceSystem.HeartTopicsFor(state, other);
                var deck = TalkDeck.Build(state, other, hearts, 0);
                int expect = SocialCatalog.RegularTopics.Length + SocialCatalog.SpecificTopics.Length + hearts.Count + HostilityCatalog.NegativeTalks.Length;
                Check(deck.Count == expect && deck.Select(o => o.Id).Distinct().Count() == expect, "talk deck lists every option once (" + deck.Count + ")");
                Check(deck.All(o => Rendered(o.Label)), "talk deck labels rendered");
                state.social.topicUses.Clear();
                double HotShare()
                {
                    double sum = 0;
                    for (int salt = 0; salt < 30; salt++)
                        sum += TalkDeck.Build(state, other, hearts, salt).Take(24).Count(o => o.Tone == TalkTone.Hot) / 24.0;
                    return sum / 30;
                }
                double baseHot = HotShare();
                Check(baseHot < 0.25, "a player who never insults sees few insults up top (" + baseHot.ToString("0.00") + ")");
                var hotOpts = deck.Where(o => o.Tone == TalkTone.Hot).Take(8).ToList();
                for (int r = 0; r < 3; r++) foreach (var o in hotOpts) TalkDeck.RecordUse(state, o);
                double habitHot = HotShare();
                Check(habitHot > baseHot + 0.08 && habitHot < 0.8, "insult habit brings more insults up top but not all (" + habitHot.ToString("0.00") + ")");
                state.social.topicUses.Clear();
                var fav = deck.First(o => o.Tone == TalkTone.Neutral && !o.Topic.IsSpecific);
                double Rank() { double r = 0; for (int salt = 0; salt < 30; salt++) r += TalkDeck.Build(state, other, hearts, salt).FindIndex(o => o.Id == fav.Id); return r / 30; }
                double before = Rank();
                for (int r = 0; r < 6; r++) TalkDeck.RecordUse(state, fav);
                double after = Rank();
                Check(after < before * 0.6, "a topic picked often rises (avg rank " + before.ToString("0") + " -> " + after.ToString("0") + ")");
                var favUse = state.social.topicUses.First(u => u.id == fav.Id);
                favUse.lastTurn -= 3 * 30; // ผ่านไป 30 สัปดาห์ไม่ได้กดเลย
                double faded = Rank();
                Check(faded > after * 1.5, "old habits fade (avg rank " + after.ToString("0") + " -> " + faded.ToString("0") + ")");
                state.social.topicUses.Clear();
            }

            // ---------- คบข้ามหลายชั้นปี (ผู้ออกแบบสั่ง 2026-12-06): คบได้ทุกชั้น แต่ยิ่งห่างยิ่งยาก ----------
            {
                foreach (var l in ro.links.Where(l => l.stage == "dating")) l.stage = "ex";
                ro.pending.Clear();
                var farS = students.FirstOrDefault(s => s.grade - me.grade > RomanceCatalog.MaxGradeGap && s.partnerId < 0
                    && RomanceSystem.NpcAttractedToPlayer(state, s) && RomanceSystem.PlayerOpenTo(state, s));
                Check(farS != null, "a far-grade senior exists for the test");
                if (farS != null)
                {
                    Check(!RomanceSystem.NpcMayInitiate(state, farS), "far senior never makes the first move");
                    int oldGrade = me.grade;
                    me.grade = 6;
                    var farJunior = students.FirstOrDefault(s => s.grade <= 3);
                    Check(farJunior != null && RomanceSystem.NpcMayInitiate(state, farJunior) && RomanceSystem.GapPenalty(state, farJunior) > 0, "far junior may look up to a senior player");
                    me.grade = oldGrade;

                    var relF = PeopleSystem.FindOrCreateStudentRelation(state, farS);
                    relF.known = true; relF.close = 92; relF.trust = 92; relF.situationId = "";
                    var lf = RomanceSystem.Link(state, farS.id) ?? new RomanceLink { studentId = farS.id };
                    if (!ro.links.Contains(lf)) ro.links.Add(lf);
                    lf.stage = ""; lf.playerFeel = 70; lf.npcFeel = 100; lf.confessTurn = -999;
                    Check(RomanceSystem.CanAskDate(state, farS), "can ask a far-grade senior on a date");
                    Check(Rendered(RomanceSystem.CardSignal(state, farS)), "far-grade card signal renders");

                    // NPC รุ่นพี่ที่ห่างหลายชั้นไม่ส่งคำชวนสองต่อสองมาเอง
                    var irng = new System.Random(7);
                    bool farInvite = false;
                    farS.lastInviteTurn = -99;
                    for (int i = 0; i < 300; i++)
                    {
                        var inv = RomanceSystem.PickInvite(state, irng, new HashSet<int>(), state.clock.Turn);
                        if (inv != null && inv.studentId == farS.id && inv.kind == "heart") farInvite = true;
                    }
                    Check(!farInvite, "far senior sends no heart invite");

                    Check(RomanceSystem.CanConfess(state, farS), "can confess to a far-grade senior");
                    var fc = RomanceSystem.NewCardScene(state, "confess", farS);
                    RomanceSystem.Choose(state, fc, "library");
                    RomanceSystem.Choose(state, fc, "sincere");
                    Check(fc.result == "yes", "strong feelings bridge the grade gap: " + fc.result);
                    var fo = fc.result == "yes" ? RomanceSystem.Choose(state, fc, "open") : null;
                    Check(fo != null && RomanceSystem.IsDating(state, farS.id), "dating a far-grade senior");

                    // แรงต้าน: เพื่อนแซว และบ้านเป็นห่วงจนขอให้พักนัดเดต
                    int before = state.feed.Count;
                    var grng = new System.Random(11);
                    int t0 = state.clock.Turn;
                    for (int t = t0; t < t0 + 90; t++) RomanceSystem.GapResistance(state, farS, lf, t, grng);
                    var gapFeed = state.feed.Skip(before).Where(f => f.key.StartsWith("game.rom.feed.gap_")).ToList();
                    Check(gapFeed.Any(f => f.key == "game.rom.feed.gap_tease.senior"), "friends tease a far-grade couple");
                    Check(gapFeed.Count(f => f.key.StartsWith("game.rom.feed.gap_tease")) <= 10, "teasing is rate-limited");
                    Check(gapFeed.Count(f => f.key == "game.rom.feed.gap_family.mine") == 1 && lf.familyBanMine, "family worries once per relationship");
                    Check(gapFeed.All(f => Rendered(GameText.Feed(state, f))), "grade-gap feed renders");
                    lf.familyBanUntil = state.clock.Turn + 2;
                    string ban = RomanceSystem.DateBlockReason(state, farS);
                    Check(Rendered(ban) && ban == Loc.Format("game.rom.date.family_ban.mine", GameText.Nick(farS)), "own family pauses dates: " + ban);
                    lf.familyBanUntil = -1;
                    lf.stage = "ex";
                    farS.partnerId = -1;
                }
            }

            // ---------- บทสรุปหัวใจวันจบ ม.6 ----------
            var lz = RomanceSystem.Link(state, y.id) ?? new RomanceLink { studentId = y.id };
            if (!ro.links.Contains(lz)) ro.links.Add(lz);
            ro.pending.Clear();
            ro.gradFinaleDone = false;
            lz.stage = ""; lz.playerFeel = 70;
            foreach (var l in ro.links.Where(l => l.stage == "dating")) l.stage = "ex";
            Check(RomanceSystem.TryQueueGraduationFinale(state) && RomanceSystem.CurrentScene(state)?.sceneId == "grad_secret", "graduation finale for a secret crush");
            var gs = RomanceSystem.CurrentScene(state);
            var gv = RomanceSystem.ViewOf(state, gs);
            Check(Rendered(gv.Say) && gv.Choices.Count == 3, "graduation finale rendered");
            Check(RomanceSystem.Choose(state, gs, "write_note") != null, "graduation finale resolves");
            Check(!RomanceSystem.TryQueueGraduationFinale(state) || RomanceSystem.HasPendingScene(state), "graduation finale queues once");

            DiscoveryChecks(Check);

            passed = count - failures.Count;
            return failures;
        }

        /// <summary>ค้นพบตัวเองระหว่างเล่น (RomanceDiscovery.cs): ผู้เล่นหญิงที่ไม่ได้เลือก LGBTQ+ · คนที่ยังไม่เปิดตัว · ใจลื่นไหล · คำใบ้</summary>
        static void DiscoveryChecks(Action<bool, string> Check)
        {
            var cf = Sample();
            cf.firstName = "ฝน"; cf.nickname = "ฝน"; cf.gender = "female";
            var st = WorldGenerator.Generate(cf, 777);
            WorldGenerator.Place(st, 1);
            var ro = RomanceSystem.Ensure(st);
            var idn = ro.identity;
            var me = st.Me;
            var girls = st.world.students.Where(s => s.id != me.id && s.gender == "female" && !SocialSystem.IsGraduatedOrInactive(s)
                && Math.Abs(s.grade - me.grade) <= RomanceCatalog.MaxGradeGap).ToList();
            double ratio = girls.Count(s => RomanceSystem.NpcAttractedToPlayer(st, s)) / (double)Math.Max(1, girls.Count);
            Check(ratio > 0.15 && ratio < 0.40, "about a quarter of girls can like a girl: " + ratio.ToString("0.00"));
            Check(RomanceSystem.ExcludedGender(st) == "female" && !RomanceSystem.OpenToGender(st, "female") && RomanceSystem.OpenToGender(st, "male"),
                "a girl who picked no LGBTQ+ starts open to boys only");

            Relation Ready(Student s, int close, int trust)
            {
                var r = PeopleSystem.FindOrCreateStudentRelation(st, s);
                r.known = true; r.close = close; r.trust = trust; r.peakClose = Math.Max(r.peakClose, close); r.actsToday = 0;
                return r;
            }
            SocialSystem.TalkOutcome Talk(Student s, string topic)
            {
                st.player.energy = 99;
                var r = PeopleSystem.FindOrCreateStudentRelation(st, s); r.actsToday = 0;
                return SocialSystem.ExecuteTalk(st, s, topic, "", 20, 20, -1, 50);
            }

            // ---- ใจผู้เล่นค่อย ๆ หวั่นไหวจากการคุยหยอด ----
            var g = girls.First(s => !RomanceSystem.Closeted(st, s) && !RomanceSystem.Fluid(st, s));
            Ready(g, 75, 70);
            for (int i = 0; i < 12 && idn.pull < RomanceSystem.WonderPull; i++) Talk(g, i % 2 == 0 ? "hrt_compliment" : "hrt_dream");
            Check(idn.pull >= RomanceSystem.WonderPull && idn.pullStudentId == g.id, "heart talks with a girl stir the player's heart (pull " + idn.pull + ")");

            // ฉากเด้งเองตอนเดินเทิร์น
            bool queued = false;
            var rng = new System.Random(5);
            for (int i = 0; i < 40 && !queued; i++)
            {
                ro.pending.Clear(); ro.lastEventTurn = -99; st.social.lastMajorEventTurn = -99;
                RomanceSystem.OnTurnAdvance(st, rng);
                queued = ro.pending.Any(p => p.sceneId == "self_wonder" && p.studentId == g.id);
            }
            Check(queued, "self-wonder scene queues on its own");
            ro.pending.Clear();

            var sw = new RomanceScene { sceneId = "self_wonder", studentId = g.id, arg = 0 };
            var swv = RomanceSystem.ViewOf(st, sw);
            Check(Rendered(swv.Title) && Rendered(swv.Say) && swv.Choices.Count == 3 && swv.Choices.All(c => Rendered(c.Label)), "self-wonder scene renders");
            var swo = RomanceSystem.Choose(st, sw, "lean_in");
            Check(swo != null && Rendered(swo.Headline) && idn.stage == "wondering" && idn.doubt > 0, "leaning in starts the questioning stage with some confusion");

            // ความสับสนต้องคลายก่อน (คุยกับคนที่ใช่และระบายกับเพื่อนสนิท) ฉากยอมรับกับตัวเองถึงจะมา
            idn.doubt = 80;
            idn.nextSceneTurn = 0;
            ro.pending.Clear(); ro.lastEventTurn = -99;
            for (int i = 0; i < 20 && idn.pull < RomanceSystem.DiscoverPull; i++) Talk(g, i % 2 == 0 ? "hrt_worry" : "hrt_compliment");
            Check(idn.pull >= RomanceSystem.DiscoverPull, "more heart talks deepen the pull (pull " + idn.pull + ")");
            Check(idn.doubt < 80, "talking it through eases confusion (doubt " + idn.doubt + ")");
            idn.doubt = RomanceSystem.DiscoverDoubtMax + 10;
            bool early = false;
            for (int i = 0; i < 20; i++)
            {
                ro.pending.Clear(); ro.lastEventTurn = -99; st.social.lastMajorEventTurn = -99;
                RomanceSystem.OnTurnAdvance(st, rng);
                if (ro.pending.Any(p => p.sceneId == "self_discover")) early = true;
                idn.doubt = RomanceSystem.DiscoverDoubtMax + 10;
            }
            Check(!early, "too much confusion holds back the self-discovery scene");
            ro.pending.Clear();

            var sd = new RomanceScene { sceneId = "self_discover", studentId = g.id, arg = 0 };
            var sdv = RomanceSystem.ViewOf(st, sd);
            Check(Rendered(sdv.Say) && sdv.Choices.Count == 4 && sdv.Choices.All(c => Rendered(c.Label)) && sdv.Choices[0].Label.Contains(Loc.Get("cc.lgbtq.lesbian")),
                "self-discovery offers lesbian, bisexual, no label yet, not ready: " + string.Join(" | ", sdv.Choices.Select(c => c.Label)));
            var sdo = RomanceSystem.Choose(st, sd, "same");
            Check(sdo != null && Rendered(sdo.Headline) && Rendered(sdo.Detail), "self-discovery resolves");
            Check(RomanceSystem.PlayerOrientation(st) == "lesbian" && RomanceSystem.PlayerOpenTo(st, g) && st.character.lgbtq == "",
                "player now identifies as lesbian without overwriting the creation record");
            Check(RomanceSystem.ExcludedGender(st) == "male" && idn.stage == "" && idn.pull == 0, "the journey can continue later toward bisexual");
            Check(st.feed.Where(f => f.key != null && f.key.StartsWith("game.rom.")).All(f => Rendered(GameText.Feed(st, f))), "discovery feed rendered");

            // ---- คนที่ยังไม่เปิดตัว: ต้องไว้ใจกันก่อน คบกันเงียบ ๆ ไม่มีวันถูกแฉ ----
            var cl = girls.FirstOrDefault(s => RomanceSystem.Closeted(st, s) && RomanceSystem.NpcAttractedToPlayer(st, s) && s.partnerId < 0);
            Check(cl != null, "some girls who like girls have not come out yet");
            if (cl != null)
            {
                var rc = Ready(cl, 90, 40);
                var lc = ro.links.FirstOrDefault(l => l.studentId == cl.id);
                if (lc == null) { lc = new RomanceLink { studentId = cl.id }; ro.links.Add(lc); }
                lc.npcFeel = 95; lc.playerFeel = 80;
                st.player.energy = 99;
                var cs = RomanceSystem.NewCardScene(st, "confess", cl);
                RomanceSystem.Choose(st, cs, "library");
                RomanceSystem.Choose(st, cs, "sincere");
                Check(cs.result == "no:closet" && Rendered(RomanceSystem.ViewOf(st, cs).Say), "low trust: they are not ready to say yes (" + cs.result + ")");

                Talk(cl, "hrt_type");
                rc.trust = 40; rc.actsToday = 0;
                var hint = Talk(cl, "hrt_type");
                Check(hint.Reply.Contains(Loc.Format("game.rom.hint.closet", GameText.Nick(cl))), "asking their type hints they are holding something back: " + hint.Reply);

                rc.trust = 75; rc.close = 95; lc.npcFeel = 100; lc.rejectedTurn = -99;
                st.player.energy = 99;
                var cs2 = RomanceSystem.NewCardScene(st, "confess", cl);
                RomanceSystem.Choose(st, cs2, "library");
                RomanceSystem.Choose(st, cs2, "sincere");
                Check(cs2.result == "yes", "with enough trust they say yes (" + cs2.result + ")");
                if (cs2.result == "yes")
                {
                    var openChoice = RomanceSystem.ViewOf(st, cs2).Choices.FirstOrDefault(c => c.Id == "open");
                    Check(openChoice != null && openChoice.Block != null && Rendered(openChoice.Block), "going public is blocked while they are not out");
                    RomanceSystem.Choose(st, cs2, "secret");
                    Check(RomanceSystem.IsDating(st, cl.id) && lc.secret && !RomanceSystem.CanGoPublic(st, cl), "dating quietly, cannot go public yet");
                    lc.leakPoints = 200;
                    for (int i = 0; i < 30; i++) { ro.pending.Clear(); RomanceSystem.OnTurnAdvance(st, rng); }
                    Check(lc.stage != "dating" || lc.secret || !RomanceSystem.Closeted(st, cl) && st.feed.All(f => f.key != "game.rom.feed.secret_leaked"),
                        "a partner who is not out is never leaked");
                    if (lc.stage == "dating" && RomanceSystem.Closeted(st, cl))
                    {
                        rc.trust = 30;
                        var pc = new RomanceScene { sceneId = "partner_closet", studentId = cl.id };
                        Check(Rendered(RomanceSystem.ViewOf(st, pc).Say), "partner-not-ready scene renders");
                        var early2 = RomanceSystem.Choose(st, pc, "encourage");
                        Check(early2 != null && Rendered(early2.Headline) && RomanceSystem.Closeted(st, cl), "encouraging too early does not out them");
                        rc.trust = 80;
                        var pc2 = new RomanceScene { sceneId = "partner_closet", studentId = cl.id };
                        var ok2 = RomanceSystem.Choose(st, pc2, "encourage");
                        Check(ok2 != null && !RomanceSystem.Closeted(st, cl) && RomanceSystem.CanGoPublic(st, cl), "with trust they come out and the couple can go public");
                    }
                }
            }

            // ---- ใจลื่นไหล: เพื่อนสนิทมาปรึกษาเรื่องใจตัวเอง ----
            var fl = girls.FirstOrDefault(s => RomanceSystem.Fluid(st, s) && s.partnerId < 0 && !RomanceSystem.NpcAttractedToPlayer(st, s));
            Check(fl != null, "some straight girls can be fluid");
            if (fl != null)
            {
                Ready(fl, 80, 70);
                var fh = Talk(fl, "hrt_type");
                Check(fh.Reply.Contains(Loc.Format("game.rom.hint.fluid", GameText.Nick(fl))), "fluid hint when asking their type: " + fh.Reply);
                bool fq = false;
                for (int i = 0; i < 40 && !fq; i++)
                {
                    ro.pending.Clear(); ro.lastEventTurn = -99; st.social.lastMajorEventTurn = -99;
                    RomanceSystem.OnTurnAdvance(st, rng);
                    fq = ro.pending.Any(p => p.sceneId == "npc_discover");
                }
                Check(fq, "a close fluid friend comes to talk about their heart");
                ro.pending.Clear();
                var nd = new RomanceScene { sceneId = "npc_discover", studentId = fl.id };
                Check(Rendered(RomanceSystem.ViewOf(st, nd).Say), "npc self-discovery scene renders");
                var ndo = RomanceSystem.Choose(st, nd, "support");
                Check(ndo != null && Rendered(ndo.Headline) && RomanceSystem.NpcAttractedToPlayer(st, fl), "supporting them lets their feelings for you bloom");
            }

            // ---- เคารพตัวเลือกไม่รู้สึกเชิงคนรัก ----
            var ca = Sample(); ca.gender = "female"; ca.lgbtq = "asexual";
            var sa = WorldGenerator.Generate(ca, 778);
            Check(RomanceSystem.ExcludedGender(sa) == "", "asexual players are never pushed into a discovery arc");
        }
    }
}
