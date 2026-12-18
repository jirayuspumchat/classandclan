using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Game.Minigames;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ความทรงจำระยะยาวและผลสะท้อนจากกิจกรรมร่วมกับ NPC ครบ 32 กิจกรรม
    /// (ออกแบบตาม activity_memory_consequences_design.md · 2026-12-11)
    ///
    /// ทุกครั้งที่กิจกรรมจบ (SocialSystem.ResolveActivity) ระบบนี้:
    /// 1. อัปเดตสถิติคู่ (ActivityPairStat บน Relation) แพ้ชนะ สตรีค ความใจดี ความดุเดือด
    /// 2. สกัด "โมเมนต์เด่น" เป็นแท็กความทรงจำ 1 อัน พร้อมระดับ 1 ทั่วไป · 2 ฝังใจ · 3 ไม่มีวันลืม
    /// 3. สะสมชื่อเสียงระดับโรงเรียน 4 สาย + น้ำใจนักกีฬา และฉายา
    /// 4. ส่งผลสะท้อนล่าช้าเข้าคิวเดิม (SocialState.delayedQueue) คู่ละไม่เกิน 1 เรื่องต่อสัปดาห์
    /// ผลระยะกลาง/ยาวอ่านจากข้อมูลชุดนี้: AI มินิเกม (MinigameNpcBrain) ส่วนลด/โอกาสตอบรับ การขอพักกิจกรรม
    /// บทพูดรื้อฟื้นตอนคุย และเงื่อนไขสถานะพิเศษ (SocialSystem.Evaluate*Status)
    /// ไม่เพิ่มความสงสัยหรือบาปของระบบความเกลียด เพราะการเล่นเกมกันไม่ใช่การกลั่นแกล้ง
    /// </summary>
    public static class ActivityMemorySystem
    {
        public const int MaxPinned = 6;          // ความทรงจำระดับ 3 ต่อ NPC หนึ่งคน
        const int ConsequenceCooldown = 3;       // ผลสะท้อนจากกิจกรรมของคู่หนึ่งได้ 1 เรื่องต่อ 3 เทิร์น (1 สัปดาห์)
        public const int RegularAcceptBonus = 15;

        // ---------- ข้อมูลประจำกิจกรรม ----------
        // Fame: 0 กีฬา · 1 สมอง/กระดาน · 2 ปาร์ตี้/ปั่น · 3 ชิล/ฮีลใจ
        // Talk: หมวดหัวข้อคุยที่หยิบความทรงจำกิจกรรมนี้มาเล่าได้
        // Bucket (กิจกรรมไม่มีมินิเกม): 1 เดิมพันสูง · 2 ประลองสมอง · 3 สนามเด็กเล่น · 4 แสดงออก/ใจถึงใจ · 5 เที่ยว/ที่พักใจ
        readonly struct Info
        {
            public readonly int Fame;
            public readonly string Talk;
            public readonly int Bucket;
            public Info(int fame, string talk, int bucket) { Fame = fame; Talk = talk; Bucket = bucket; }
        }

        static readonly Dictionary<string, Info> Infos = new Dictionary<string, Info>
        {
            // ในโรงเรียน (มินิเกม 10 อย่าง bucket = 0)
            { "rubber_jump", new Info(0, "sports", 0) },
            { "rps_flick", new Info(2, "games", 0) },
            { "uno_cards", new Info(2, "games", 0) },
            { "checkers", new Info(1, "games", 0) },
            { "charades", new Info(2, "media", 0) },
            { "pen_battle", new Info(2, "games", 0) },
            { "paper_plane", new Info(2, "hobby", 0) },
            { "lunch_hoops", new Info(0, "sports", 0) },
            { "badminton", new Info(0, "sports", 0) },
            { "marble_pingpong", new Info(0, "sports", 0) },
            { "monopoly_board", new Info(2, "games", 1) },
            { "werewolf", new Info(2, "games", 1) },
            { "buddy_game", new Info(3, "social", 4) },
            { "thai_chess", new Info(1, "games", 2) },
            { "crossword", new Info(1, "study", 2) },
            { "staring_contest", new Info(2, "social", 4) },
            { "plastic_ball", new Info(0, "sports", 3) },
            { "tag_freeze", new Info(0, "sports", 3) },
            { "hide_seek", new Info(2, "social", 3) },
            { "hum_song", new Info(3, "music", 4) },
            // นอกโรงเรียน
            { "online_casual", new Info(2, "games", 2) },
            { "online_ranked", new Info(2, "games", 1) },
            { "watch_movie", new Info(3, "media", 5) },
            { "boba_cafe", new Info(3, "food", 5) },
            { "mall_walk", new Info(3, "social", 5) },
            { "karaoke", new Info(3, "music", 4) },
            { "night_market", new Info(3, "food", 5) },
            { "boardgame_cafe", new Info(1, "games", 1) },
            { "band_jam", new Info(3, "music", 4) },
            { "sport_court", new Info(0, "sports", 3) },
            { "library_chill", new Info(3, "study", 5) },
            { "park_walk", new Info(3, "mind", 5) },
        };

        static Info InfoOf(string activityId) =>
            activityId != null && Infos.TryGetValue(activityId, out var i) ? i : new Info(3, "social", 5);

        // ---------- ตัวช่วยอ่านข้อมูล ----------

        /// <summary>ระดับความทรงจำ (เซฟเก่าไม่มีค่า: ฝังใจ = 2 อื่น ๆ = 1)</summary>
        public static int Intensity(SocialMemory m) => m == null ? 0 : m.intensity > 0 ? m.intensity : (m.longImpact ? 2 : 1);

        public static PlayerActivityReputation Rep(GameState state)
        {
            var soc = SocialSystem.Ensure(state);
            var r = soc.activityRep ?? (soc.activityRep = new PlayerActivityReputation());
            if (!r.init)
            {
                r.init = true;
                r.sportsmanship = 50;
            }
            return r;
        }

        public static ActivityPairStat Stat(Relation rel, string activityId, bool create)
        {
            if (rel == null || string.IsNullOrEmpty(activityId)) return null;
            if (rel.activityStats == null) rel.activityStats = new List<ActivityPairStat>();
            foreach (var st in rel.activityStats)
                if (st != null && st.activityId == activityId) return st;
            if (!create) return null;
            var n = new ActivityPairStat { activityId = activityId };
            rel.activityStats.Add(n);
            return n;
        }

        public static bool HasTag(Relation rel, string tag, string activityId = null)
        {
            if (rel?.memories == null) return false;
            foreach (var m in rel.memories)
                if (m != null && m.memoryTag == tag && (activityId == null || m.topicId == activityId)) return true;
            return false;
        }

        public static int RegularCount(Relation rel)
        {
            int n = 0;
            if (rel?.activityStats != null)
                foreach (var st in rel.activityStats)
                    if (st != null && st.bondLabel == "regular") n++;
            return n;
        }

        static bool IsMinigame(SocialCatalog.ActivityDef act) => act != null && !act.IsOutOfSchool && MinigameRegistry.HasMinigame(act.Id);

        static string ActKey(SocialCatalog.ActivityDef act) => "k:game.soc.act." + act.Id;

        // ---------- ผลระยะกลางที่ระบบอื่นอ่าน ----------

        /// <summary>กิจกรรมประจำคู่ ลดพลังงาน 1 (ซ้อนกับที่ประจำของแฟนได้ แต่ส่วนลดรวมไม่เกิน 2)</summary>
        public static int RegularDiscount(Relation rel, SocialCatalog.ActivityDef act) =>
            Stat(rel, act?.Id, false)?.bondLabel == "regular" ? 1 : 0;

        /// <summary>เหตุผลที่ NPC ขอพักกิจกรรมนี้กับผู้เล่น (null = ไม่ได้ขอพัก)</summary>
        public static string AvoidReason(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act)
        {
            var st = Stat(rel, act?.Id, false);
            if (st == null || st.avoidUntilTurn <= state.clock.Turn) return null;
            string tag = string.IsNullOrEmpty(st.avoidTag) ? "cursed" : st.avoidTag;
            return Loc.Format("game.act.avoid." + tag, GameText.Nick(s), Loc.Get("game.soc.act." + act.Id));
        }

        public static bool IsAvoided(GameState state, Relation rel, string activityId)
        {
            var st = Stat(rel, activityId, false);
            return st != null && st.avoidUntilTurn > state.clock.Turn;
        }

        /// <summary>
        /// โอกาสตอบรับเพิ่ม/ลดจากประวัติคู่เรา และชื่อเสียงของผู้เล่นทั้งโรงเรียน
        /// (ชื่อเสียงมีผลกับคนที่ยังไม่เคยทำกิจกรรมนี้กับผู้เล่นเท่านั้น คนที่เคยเล่นด้วยใช้ประสบการณ์จริง)
        /// </summary>
        public static int AcceptBonus(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act)
        {
            var st = Stat(rel, act.Id, false);
            if (st != null) return st.bondLabel == "regular" ? RegularAcceptBonus : st.bondLabel == "cursed" ? -10 : 0;

            var rep = Rep(state);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            string mbti = PeopleSystem.EffectiveMbtiOf(state, s);
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "";
            int bonus = 0;
            var info = InfoOf(act.Id);
            if (info.Fame == 1 && rep.boardFame >= 50 && (grp == "nerd" || mbti.Contains("T"))) bonus += 10;
            if (info.Fame == 0 && rep.sportFame >= 50 && (grp == "jock" || traits.Contains("sporty"))) bonus += 10;
            if (rep.sportsmanship >= 75 && (traits.Contains("shy") || traits.Contains("kind") || traits.Contains("considerate") || traits.Contains("quiet")))
                bonus += 12;
            if (rep.sportsmanship <= 25 && act.HighStakes)
                bonus += traits.Contains("competitive") || grp == "troll" ? 8 : -15;
            return bonus;
        }

        // ---------- จุดเข้า: กิจกรรมจบแล้ว ----------

        public static void OnActivityResolved(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act,
            bool great, bool rough, bool isDate, int painBefore, MinigameResult mg)
        {
            if (state == null || s == null || rel == null || act == null) return;
            int turn = state.clock.Turn;
            var rng = new Random(unchecked(state.seed * 7349 ^ turn * 911 ^ s.id * 131 ^ StableHash(act.Id)));
            var st = Stat(rel, act.Id, true);
            var info = InfoOf(act.Id);
            var kind = MinigameRegistry.KindOf(act.Id);
            var prof = MinigameNpcBrain.BuildProfile(state, s, rel, act, kind);
            bool played = mg != null && mg.Outcome != MinigameOutcome.Skipped;

            // 1. สถิติคู่
            st.playCount++;
            st.lastTurn = turn;
            if (st.weekId != state.clock.week) { st.weekId = state.clock.week; st.weekPlays = 0; }
            st.weekPlays++;
            if (great) st.greatCount++;
            if (rough) st.roughCount++;

            int mercyGiven = 0, mercyGot = 0, harsh = 0, rivalry = 0;
            if (played)
            {
                switch (mg.Outcome)
                {
                    case MinigameOutcome.Win: st.wins++; st.streak = st.streak > 0 ? st.streak + 1 : 1; break;
                    case MinigameOutcome.Loss: st.losses++; st.streak = st.streak < 0 ? st.streak - 1 : -1; break;
                    default: st.draws++; st.streak = 0; break;
                }
                harsh += Math.Max(0, mg.PlayerHarsh);
                if (mg.NpcMercy) mercyGot++;
                switch (mg.DilemmaTag)
                {
                    case "undo": if (mg.DilemmaPick == 0) mercyGiven++; else if (mg.DilemmaPick == 1) harsh++; else if (mg.DilemmaPick == 2) rivalry++; break;
                    case "mercy": mercyGot++; if (mg.DilemmaPick == 1) rivalry++; break;
                    case "hype": if (mg.DilemmaPick == 0) rivalry++; break;
                    case "slip": if (mg.DilemmaPick == 0) mercyGiven++; break;
                }
                if (mg.Outcome != MinigameOutcome.Draw && Math.Abs(mg.PlayerScore - mg.NpcScore) <= 1) rivalry++;
                if (prof.Playstyle == NpcPlaystyle.Competitive || prof.IsRivalOrTense) rivalry++;
                st.mercyGiven += mercyGiven;
                st.mercyReceived += mercyGot;
                st.harshCount += harsh;
                rel.activityMercy += mercyGiven;
                rel.activityRivalry += Math.Min(2, rivalry);
            }

            // 2. โมเมนต์เด่น
            var moment = PickMoment(state, s, rel, act, info, st, prof, played, mg, great, rough, painBefore);

            // 3. ป้ายของคู่ (ประจำคู่ คู่ปรับ ที่พักใจ เล่นทีไรตีกัน)
            string oldBond = st.bondLabel;
            if (moment.Tag == "nemesis_streak") st.bondLabel = "rival_game";
            else if (moment.Tag == "crisis_anchor_moment") st.bondLabel = "safe_space";
            else if (st.roughCount >= 2 && st.roughCount > st.greatCount) st.bondLabel = "cursed";
            else if (st.bondLabel == "cursed" && (great || mercyGiven > 0)) st.bondLabel = "";
            else if (st.bondLabel == "" && st.playCount >= 3 && st.greatCount >= 2 && st.roughCount == 0) st.bondLabel = "regular";
            if (moment.Tag == "" && st.bondLabel == "regular" && oldBond != "regular")
                moment = new Moment("regular_ritual", 2, 22);

            // 4. ขอพักกิจกรรมนี้ (เฉพาะเกมนี้ เกมอื่นยังชวนได้)
            string avoid = moment.Tag == "highstakes_meltdown" ? "meltdown"
                : moment.Tag == "uno_betrayal" && prof.TiltSensitivity >= 0.45f ? "betrayal"
                : rough && st.roughCount >= 2 && prof.TiltSensitivity >= 0.5f ? "cursed"
                : null;
            if (avoid != null)
            {
                st.avoidUntilTurn = turn + 6 + rng.Next(7);
                st.avoidTag = avoid;
            }

            // ผลทันทีเฉพาะโมเมนต์
            if (moment.Tag == "laugh_attack") rel.npcStress = Math.Max(0, rel.npcStress - 8);
            if (moment.Tag == "gentle_spark")
            {
                var link = RomanceSystem.Link(state, s.id);
                if (link != null && link.stage != "ex") link.npcFeel = Math.Min(100, link.npcFeel + 2);
            }
            if (moment.Tag == "crisis_anchor_moment") rel.helpedInCrisis = true;

            // 5. ความทรงจำ
            RecordMoment(state, s, rel, act, moment, played, mg, great, rough, isDate);

            // 6. ชื่อเสียงระดับโรงเรียน
            ApplyReputation(state, info, st, played, mg, great, rough, mercyGiven, harsh);

            // 7. ผลสะท้อนล่าช้า (คู่ละ 1 เรื่องต่อสัปดาห์)
            if (turn - st.lastConsequenceTurn >= ConsequenceCooldown
                && QueueConsequence(state, s, rel, act, st, prof, moment, played, mg, great, rough, harsh, oldBond, rng))
                st.lastConsequenceTurn = turn;
        }

        readonly struct Moment
        {
            public readonly string Tag;
            public readonly int Intensity;
            public readonly int Sentiment;
            public Moment(string tag, int intensity, int sentiment) { Tag = tag; Intensity = intensity; Sentiment = sentiment; }
        }

        static Moment PickMoment(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act, Info info,
            ActivityPairStat st, NpcMinigameProfile prof, bool played, MinigameResult mg, bool great, bool rough, int painBefore)
        {
            if (played)
            {
                bool win = mg.Outcome == MinigameOutcome.Win;
                if (Math.Abs(st.streak) >= 3) return new Moment("nemesis_streak", 3, st.streak > 0 ? 18 : 12);
                if (mg.DilemmaTag == "undo" && mg.DilemmaPick == 0) return new Moment("undo_mercy", 2, 30);
                if (mg.DilemmaTag == "undo" && mg.DilemmaPick == 2)
                    return new Moment("rule_enforcer", 2, prof.Playstyle == NpcPlaystyle.Strategist ? 14 : -8);
                if (act.Id == "uno_cards" && mg.PlayerHarsh >= 2 && prof.TiltSensitivity >= 0.45f)
                    return new Moment("uno_betrayal", 2, rel.close >= 50 ? 6 : -18);
                if (win && prof.Playstyle == NpcPlaystyle.Bluffer && (act.Id == "rps_flick" || act.Id == "uno_cards"))
                    return new Moment("bluff_busted", 2, 12);
                if ((mg.DilemmaTag == "mercy" && mg.DilemmaPick == 0) || (mg.NpcMercy && prof.IsRomanticOrWarm))
                    return new Moment("gentle_spark", 2, 28);
                if (win && mg.NpcScore == 0) return new Moment("flawless_win", prof.DomainSkill >= 72 ? 3 : 2, 16);
                if (mg.Outcome != MinigameOutcome.Draw && Math.Abs(mg.PlayerScore - mg.NpcScore) == 1) return new Moment("clutch_comeback", 2, 22);
                return new Moment("", great || rough ? 2 : 1, rough ? -18 : great ? 32 : 16);
            }

            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "";
            switch (info.Bucket)
            {
                case 1:
                    if (great) return new Moment("highstakes_triumph", 2, 26);
                    if (rough) return new Moment("highstakes_meltdown", 2, -30);
                    break;
                case 2:
                    if (act.Id == "online_casual" && st.playCount >= 3 && !rough) return new Moment("chill_coop", 2, 18);
                    if (great && (grp == "nerd" || PeopleSystem.EffectiveMbtiOf(state, s).Contains("T"))) return new Moment("mind_sync", 2, 24);
                    break;
                case 3:
                    if (great) return new Moment("playground_legend", 2, 24);
                    if (rough || prof.Playstyle == NpcPlaystyle.Chaotic) return new Moment("chaotic_mishap", rough ? 2 : 1, 10);
                    break;
                case 4:
                    if (act.Id == "buddy_game" && !rough) return new Moment("secret_care", 2, 26);
                    if (act.Id == "staring_contest" && great) return new Moment("laugh_attack", 1, 18);
                    if (great && (act.Id == "karaoke" || act.Id == "band_jam" || act.Id == "hum_song")) return new Moment("shared_song", 2, 28);
                    break;
                case 5:
                    if (!rough && (painBefore >= 45 || !string.IsNullOrEmpty(s.problem))) return new Moment("crisis_anchor_moment", 3, 40);
                    if (!rough && st.playCount >= 3) return new Moment("regular_spot", 2, 20);
                    if (great && act.FavTraits != null && Array.Exists(act.FavTraits, traits.Contains)) return new Moment("shared_taste", 2, 22);
                    break;
            }
            return new Moment("", great || rough || act.IsOutOfSchool ? 2 : 1, rough ? -18 : great ? 32 : 16);
        }

        static void RecordMoment(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act, Moment m,
            bool played, MinigameResult mg, bool great, bool rough, bool isDate)
        {
            var soc = SocialSystem.Ensure(state);
            string sub = played ? $"{(int)mg.Outcome}:{mg.PlayerScore}-{mg.NpcScore}" : isDate ? "date" : "";
            string key;
            string[] args;
            if (m.Tag.Length > 0)
            {
                key = "game.act.mem." + m.Tag;
                args = played
                    ? new[] { "s:" + s.id, ActKey(act), "n:" + mg.PlayerScore, "n:" + mg.NpcScore }
                    : new[] { "s:" + s.id, ActKey(act) };
            }
            else
            {
                key = "game.soc.mem.activity";
                args = new[] { "s:" + s.id, ActKey(act) };
            }
            SocialSystem.AddMemory(state, rel, new SocialMemory
            {
                id = soc.nextMemoryId++,
                week = state.clock.week,
                day = state.clock.day,
                turn = state.clock.Turn,
                kind = "activity",
                topicId = act.Id,
                subParam = sub,
                tone = 50,
                style = 50,
                sentiment = m.Sentiment,
                longImpact = m.Intensity >= 2,
                summaryKey = key,
                summaryArgs = args,
                memoryTag = m.Tag,
                intensity = Math.Max(1, m.Intensity),
            });
        }

        static void ApplyReputation(GameState state, Info info, ActivityPairStat st, bool played, MinigameResult mg,
            bool great, bool rough, int mercyGiven, int harsh)
        {
            var rep = Rep(state);
            // เล่นเกมเดิมกับคนเดิมเกิน 2 ครั้งในสัปดาห์เดียว ชื่อเสียงไม่ขึ้น
            int gain = st.weekPlays > 2 ? 0
                : played ? (mg.Outcome == MinigameOutcome.Win ? 4 : 2)
                : great ? 4 : rough ? 0 : 2;
            switch (info.Fame)
            {
                case 0: rep.sportFame = Clamp(rep.sportFame + gain, 0, 100); break;
                case 1: rep.boardFame = Clamp(rep.boardFame + gain, 0, 100); break;
                case 2: rep.partyFame = Clamp(rep.partyFame + gain, 0, 100); break;
                default: rep.chillFame = Clamp(rep.chillFame + gain, 0, 100); break;
            }
            rep.sportsmanship = Clamp(rep.sportsmanship + mercyGiven * 3 - harsh * 3 - (rough ? 2 : 0) + (great ? 1 : 0), 0, 100);
            UpdateTitle(state, rep);
        }

        /// <summary>ฉายาตามชื่อเสียงสายที่สูงสุด (ขั้น 1 ที่ 40 · ขั้น 2 ที่ 75) แจ้งในฟีดเมื่อเปลี่ยน</summary>
        static void UpdateTitle(GameState state, PlayerActivityReputation rep)
        {
            int[] fame = { rep.sportFame, rep.boardFame, rep.partyFame, rep.chillFame };
            string[] lane = { "sport", "board", "party", "chill" };
            int best = 0;
            for (int i = 1; i < 4; i++) if (fame[i] > fame[best]) best = i;
            string id = fame[best] >= 75 ? lane[best] + "_2" : fame[best] >= 40 ? lane[best] + "_1" : "";
            if (id == rep.titleId) return;
            rep.titleId = id;
            if (id.Length > 0) TurnEngine.AddFeed(state, "Star", "game.act.feed.title", "k:game.act.title." + id);
        }

        // ---------- ผลสะท้อนล่าช้า ----------

        static bool QueueConsequence(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act, ActivityPairStat st,
            NpcMinigameProfile prof, Moment m, bool played, MinigameResult mg, bool great, bool rough, int harsh, string oldBond, Random rng)
        {
            int turn = state.clock.Turn;
            void Q(int target, int delay, string kind, int dc, int dt, int dr, int dh, bool silent) =>
                SocialSystem.QueueConsequence(state, s.id, target, turn + delay, kind, act.Id, "", dc, dt, dr, 0, dh, silent);

            // คำท้าแก้มือ: NPC สายแข่งขัน/สายปั่นแพ้ หรือแพ้ติดกัน
            if (played && mg.Outcome == MinigameOutcome.Win
                && (prof.Playstyle == NpcPlaystyle.Competitive || prof.Playstyle == NpcPlaystyle.Bluffer || st.streak >= 2))
            {
                Q(s.id, 3 + rng.Next(4), "act_rematch_vow", 0, 0, 0, 0, false);
                return true;
            }
            // เพิ่งกลายเป็นกิจกรรมประจำคู่: สัปดาห์หน้าชวนไปอีก
            if (st.bondLabel == "regular" && oldBond != "regular")
            {
                Q(s.id, 3, "act_ritual_invite", 0, 0, 0, 0, false);
                return true;
            }
            // ข่าวฝีมือแพร่: ล้มคนเก่งได้ขาดลอย หรือเป็นคู่ปรับที่ผู้เล่นนำ
            if ((m.Tag == "flawless_win" && prof.DomainSkill >= 72) || (m.Tag == "nemesis_streak" && st.streak > 0))
            {
                Q(s.id, 2 + rng.Next(3), "act_rumor_fame", 0, 0, 0, 0, false);
                return true;
            }
            // ตอบแทนน้ำใจ
            if (m.Tag == "undo_mercy" || m.Tag == "secret_care" || m.Tag == "crisis_anchor_moment" || m.Tag == "gentle_spark")
            {
                Q(s.id, 3 + rng.Next(5), "act_favor_return", 1, 1, 0, 0, false);
                return true;
            }
            // เล่าให้แก๊งฟัง (คนแรกขึ้นฟีด คนที่สองเงียบ)
            if (m.Tag == "flawless_win" || m.Tag == "highstakes_triumph" || m.Tag == "playground_legend" || m.Tag == "mind_sync")
            {
                int told = 0;
                foreach (var e in CliqueSystem.EdgesOf(state, s.id))
                {
                    if (e.bond < 35) continue;
                    int other = CliqueSystem.OtherId(e, s.id);
                    if (other < 0 || other == state.player.studentId || other >= state.world.students.Count) continue;
                    Q(other, 2 + rng.Next(3), "act_clique_brag", 1, 0, 2, 0, told > 0);
                    if (++told >= 2) break;
                }
                if (told > 0) return true;
            }
            // บ่นกับเพื่อนสนิทเมื่อผู้เล่นชื่อเสียงเรื่องน้ำใจแย่อยู่แล้ว
            if ((m.Tag == "uno_betrayal" || m.Tag == "highstakes_meltdown") && Rep(state).sportsmanship < 35)
            {
                foreach (var e in CliqueSystem.EdgesOf(state, s.id))
                {
                    if (e.bond < 50) continue;
                    int other = CliqueSystem.OtherId(e, s.id);
                    if (other < 0 || other == state.player.studentId || other >= state.world.students.Count) continue;
                    Q(other, 2 + rng.Next(3), "act_clique_salt", 0, -2, 0, 0, true);
                    return true;
                }
            }
            if (rough || harsh >= 2)
            {
                Q(s.id, 2 + rng.Next(3), "act_silent_grudge", 0, -2, 0, -3, true);
                return true;
            }
            if (m.Intensity >= 2 && m.Sentiment > 0)
            {
                Q(s.id, 2 + rng.Next(4), "act_silent_warmth", 1, 1, 0, 4, true);
                return true;
            }
            return false;
        }

        /// <summary>เรียกจาก SocialSystem.ProcessDelayedConsequences หลังปรับค่าความสัมพันธ์ของผลนี้แล้ว (ค่า delta ใช้ไปแล้ว)</summary>
        public static void ApplyConsequence(GameState state, DelayedConsequence c, Student target, Relation rel, int turn)
        {
            var soc = SocialSystem.Ensure(state);
            var act = SocialCatalog.FindActivity(c.topicId);
            if (act == null) return;
            string actKey = ActKey(act);
            switch (c.kind)
            {
                case "act_rematch_vow":
                case "act_ritual_invite":
                    // ฝากคำชวนไว้ให้ NpcInviteSystem.Generate ที่ทำงานต่อในเทิร์นเดียวกัน (ไม่เด้งถ้าเพื่อนเลิกเล่นเกมนี้กับเราแล้ว)
                    if (IsAvoided(state, rel, act.Id) || SocialSystem.IsGraduatedOrInactive(target)) return;
                    if (soc.activityInviteOffers == null) soc.activityInviteOffers = new List<NpcInvite>();
                    soc.activityInviteOffers.Add(new NpcInvite
                    {
                        kind = "activity",
                        studentId = target.id,
                        activityId = act.Id,
                        reason = c.kind == "act_rematch_vow" ? "rematch" : "ritual",
                        turn = turn,
                    });
                    break;
                case "act_favor_return":
                    TurnEngine.AddHappiness(state.player, 4);
                    TurnEngine.AddFeed(state, "Smile", "game.act.feed.favor", "s:" + target.id, actKey);
                    break;
                case "act_clique_brag":
                    if (!c.isSilent && c.sourceStudentId >= 0)
                        TurnEngine.AddFeed(state, "Users", "game.act.feed.brag", "s:" + c.sourceStudentId, "s:" + target.id, actKey);
                    break;
                case "act_rumor_fame":
                {
                    var rep = Rep(state);
                    var info = InfoOf(act.Id);
                    if (info.Fame == 0) rep.sportFame = Clamp(rep.sportFame + 3, 0, 100);
                    else if (info.Fame == 1) rep.boardFame = Clamp(rep.boardFame + 3, 0, 100);
                    else if (info.Fame == 2) rep.partyFame = Clamp(rep.partyFame + 3, 0, 100);
                    else rep.chillFame = Clamp(rep.chillFame + 3, 0, 100);
                    UpdateTitle(state, rep);
                    TurnEngine.AddFeed(state, "Megaphone", "game.act.feed.rumor", "s:" + target.id, actKey);
                    break;
                }
                case "act_silent_grudge":
                {
                    var st = Stat(rel, act.Id, false);
                    if (st != null && st.bondLabel == "cursed" && st.avoidUntilTurn > turn) st.avoidUntilTurn += 3;
                    break;
                }
                // act_clique_salt · act_silent_warmth: เปลี่ยนค่าเงียบ ๆ อย่างเดียว
            }
        }

        // ---------- ง้อให้หายเคือง (ปลดการขอพักกิจกรรมก่อนครบเวลา) ----------

        public readonly struct MakeUpResult
        {
            public readonly bool Ok;
            public readonly string Headline;
            public readonly int Energy, DClose, DTrust;
            public MakeUpResult(bool ok, string headline, int energy, int dClose, int dTrust)
            {
                Ok = ok; Headline = headline; Energy = energy; DClose = dClose; DTrust = dTrust;
            }
        }

        /// <summary>พลังงานที่ใช้ไปง้อ (เท่าพลังงานคุยกับคนนี้ อย่างน้อย 2)</summary>
        public static int MakeUpEnergy(GameState state, Student s, Relation rel) =>
            Math.Max(2, SocialSystem.EvaluateTalkEnergy(state, s, rel).TalkEnergy);

        /// <summary>เหตุผลที่ยังง้อไม่ได้ตอนนี้ (null = ง้อได้) · ง้อได้วันละครั้งต่อกิจกรรม</summary>
        public static string MakeUpBlockReason(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act)
        {
            var st = Stat(rel, act?.Id, false);
            if (st == null || st.avoidUntilTurn <= state.clock.Turn) return Loc.Get("game.act.makeup.none");
            if (st.lastMakeUpTurn == state.clock.Turn) return Loc.Format("game.act.makeup.tried", GameText.Nick(s));
            int e = MakeUpEnergy(state, s, rel);
            if (state.player.energy < e) return Loc.Format("game.people.act.no_energy", e);
            return null;
        }

        /// <summary>
        /// โอกาสง้อสำเร็จ: สนิทและเชื่อใจกันมากง้อง่าย ชื่อเสียงเรื่องน้ำใจช่วย คนขี้หงุดหงิดหรือคู่ที่เล่นทีไรตีกันง้อยาก
        /// </summary>
        public static int MakeUpChance(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act)
        {
            var st = Stat(rel, act.Id, false);
            var prof = MinigameNpcBrain.BuildProfile(state, s, rel, act, MinigameRegistry.KindOf(act.Id));
            int chance = 40 + (rel.close - 50) / 2 + (rel.trust - 50) / 3 + (Rep(state).sportsmanship - 50) / 4
                - (st != null && st.bondLabel == "cursed" ? 10 : 0)
                - (int)Math.Round(Math.Max(0f, prof.TiltSensitivity - 0.45f) * 40f);
            return Clamp(chance, 15, 90);
        }

        public static MakeUpResult MakeUp(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act)
        {
            string nick = GameText.Nick(s);
            string actName = Loc.Get("game.soc.act." + act.Id);
            if (MakeUpBlockReason(state, s, rel, act) != null) return new MakeUpResult(false, "", 0, 0, 0);
            int turn = state.clock.Turn;
            var st = Stat(rel, act.Id, false);
            int energy = MakeUpEnergy(state, s, rel);
            int chance = MakeUpChance(state, s, rel, act);
            state.player.energy -= energy;
            st.lastMakeUpTurn = turn;
            rel.lastTalkTurn = turn;
            int roll = (int)((uint)unchecked(state.seed * 92821 ^ turn * 6151 ^ s.id * 389 ^ StableHash(act.Id)) % 100u);
            if (roll >= chance)
                return new MakeUpResult(false, Loc.Format("game.act.makeup.fail", nick, actName), energy, 0, 0);

            st.avoidUntilTurn = -1;
            st.avoidTag = "";
            if (st.bondLabel == "cursed") st.bondLabel = "";
            int c0 = rel.close, t0 = rel.trust;
            SocialSystem.AddClose(rel, 1);
            rel.trust = Clamp(rel.trust + 2, 0, 100);
            var rep = Rep(state);
            rep.sportsmanship = Clamp(rep.sportsmanship + 2, 0, 100);
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            return new MakeUpResult(true, Loc.Format("game.act.makeup.ok", nick, actName), energy, rel.close - c0, rel.trust - t0);
        }

        // ---------- ผลระยะกลาง: รื้อฟื้นตอนคุย ----------

        /// <summary>
        /// ตอนคุยหัวข้อหมวดเดียวกับกิจกรรม (เช่น คุยเรื่องกีฬาแล้วนึกถึงวันที่ตีแบดกัน) NPC หยิบความทรงจำกิจกรรมที่ยังไม่เคยพูดถึงมาเล่า
        /// คืนประโยคต่อท้ายคำตอบ หรือ "" · ความทรงจำระดับ 3 หยิบได้ทุกหมวด
        /// </summary>
        public static string TalkCallback(GameState state, Student s, Relation rel, SocialCatalog.TalkTopic topic, int reaction, int turn)
        {
            if (rel?.memories == null || topic == null || reaction < 6) return "";
            SocialMemory pick = null;
            foreach (var m in rel.memories)
            {
                if (m == null || m.kind != "activity" || string.IsNullOrEmpty(m.memoryTag) || m.recalled || turn - m.turn < 4) continue;
                if (m.sentiment < 0) continue; // ความทรงจำแย่ไม่หยิบมาเล่าเอง (ยังมีผลผ่านความเคืองเงียบ ๆ)
                if (InfoOf(m.topicId).Talk != topic.Category && Intensity(m) < 3) continue;
                if (pick == null || Intensity(m) > Intensity(pick)) pick = m;
            }
            if (pick == null) return "";
            var rng = new Random(unchecked(state.seed ^ turn * 37 ^ s.id * 101 ^ pick.id));
            if (rng.Next(100) >= 55) return "";
            pick.recalled = true;
            state.social.totalEchoesTriggered++;
            return " " + Loc.Format("game.act.recall." + pick.memoryTag, Loc.Get("game.soc.act." + pick.topicId));
        }

        // ---------- ผลระยะยาว: ขึ้นชั้นใหม่ ----------

        /// <summary>ขึ้นชั้นใหม่: หยิบความทรงจำกิจกรรมที่ไม่มีวันลืมที่อบอุ่นที่สุด 1 เรื่องขึ้นฟีด</summary>
        public static void OnNewAcademicYear(GameState state)
        {
            SocialMemory best = null;
            int bestStudent = -1;
            foreach (var rel in state.relations)
            {
                if (rel?.memories == null || rel.student < 0 || !rel.known) continue;
                foreach (var m in rel.memories)
                    if (m != null && m.kind == "activity" && Intensity(m) >= 3 && m.sentiment > 0 && (best == null || m.sentiment > best.sentiment))
                    {
                        best = m;
                        bestStudent = rel.student;
                    }
            }
            if (best != null)
                TurnEngine.AddFeed(state, "Star", "game.act.feed.year_memory", "s:" + bestStudent, "k:game.soc.act." + best.topicId);
        }

        // ---------- UI ----------

        /// <summary>บรรทัดสรุปกิจกรรมที่ทำด้วยกันบ่อยที่สุด (สูงสุด 3 อย่าง) สำหรับการ์ดความทรงจำ</summary>
        public static List<(string name, string detail, string bond)> PairSummary(Relation rel)
        {
            var list = new List<(string, string, string)>();
            if (rel?.activityStats == null) return list;
            var sorted = new List<ActivityPairStat>(rel.activityStats);
            sorted.RemoveAll(x => x == null || x.playCount == 0);
            sorted.Sort((a, b) => b.playCount.CompareTo(a.playCount));
            foreach (var st in sorted)
            {
                if (list.Count >= 3) break;
                var act = SocialCatalog.FindActivity(st.activityId);
                if (act == null) continue;
                string detail = IsMinigame(act) && st.wins + st.losses + st.draws > 0
                    ? Loc.Format("game.act.pair.record", st.wins, st.losses, st.playCount)
                    : Loc.Format("game.act.pair.times", st.playCount);
                string bond = st.bondLabel.Length > 0 ? Loc.Get("game.act.bond." + st.bondLabel) : "";
                list.Add((Loc.Get("game.soc.act." + act.Id), detail, bond));
            }
            return list;
        }

        // ---------- อื่น ๆ ----------

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        static int StableHash(string text)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in text ?? "") h = (h ^ c) * 16777619;
                return h;
            }
        }
    }
}
