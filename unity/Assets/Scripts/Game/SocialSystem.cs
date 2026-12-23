using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สมองกลระบบความสัมพันธ์โฉมใหม่:
    /// - สถานะ 3 มิติ x 15 สถานะ (7 หลัก + 8 พิเศษ/ผสมอดีต) + ผลต่อพลังงานและความล้า (Social Battery)
    /// - เคมี MBTI นิสัยสมจริง (5–7 อย่างคุมขั้ว) และข้อมูลตัวละครผู้เล่น
    /// - จิตใจ NPC เชิงซ้อน (Happiness / Pain / Stress / 12 สถานการณ์ชีวิต)
    /// - ผังครอบครัว (Family Tree) และผังความสัมพันธ์ (Relationship Tree + ผลกระทบชิ่ง)
    /// - คุย 200 หัวข้อ (180+20/192 ประเทศ) + 3 Sliders + กล่าวถึงเพื่อน + ความทรงจำและผลสะท้อนระยะยาว
    /// - ยืมเงิน/คืนเงิน, ให้เพื่อนติวเลือกวิชาและค่าตอบแทน, นัดกิจกรรมสรุปผลหลังจบเทิร์น, ของขวัญ และ 5 เหตุการณ์สุ่มหลังจบเทิร์น
    /// </summary>
    public static class SocialSystem
    {
        public readonly struct EnergyProfile
        {
            public readonly int TalkEnergy;
            public readonly int TalkFatigue;
            public readonly string CloseId;
            public readonly string TrustId;
            public readonly string RespectId;

            public EnergyProfile(int energy, int fatigue, string closeId, string trustId, string respectId)
            {
                TalkEnergy = energy; TalkFatigue = fatigue;
                CloseId = closeId; TrustId = trustId; RespectId = respectId;
            }
        }

        public readonly struct TalkOutcome
        {
            public readonly bool Ok;
            public readonly bool Acted;
            public readonly string Reply;
            public readonly string MemoryEcho;
            public readonly string StatusChangeNote;
            public readonly string UnlockedLabel;
            public readonly int EnergySpent;
            public readonly int FatigueDelta;
            public readonly int DeltaClose, DeltaTrust, DeltaRespect, DeltaNpcPain, DeltaNpcHap, DeltaNpcStress;
            public readonly int PlayerHapDelta;   // ความสุขผู้เล่นที่เปลี่ยนจริง (หลังปรับตามระดับและคุยซ้ำ)
            public readonly int RepDelta;         // ชื่อเสียงกับกลุ่มของเพื่อนที่เปลี่ยนจริง
            public readonly int TopicAffinity;    // เพื่อนชอบหัวข้อนี้แค่ไหน (คะแนนเดียวกับที่ใช้คิดผลการคุย)
            public readonly bool HasTopic;
            public readonly ChibiEmotion? Reaction;

            public TalkOutcome(bool ok, bool acted, string reply, string echo, string statusNote, string unlocked,
                int energy, int fatigue, int dc, int dt, int dr, int dp, int dh,
                int playerHap = 0, int rep = 0, int topicAff = 0, bool hasTopic = false, int npcStressDelta = 0,
                ChibiEmotion? reaction = null)
            {
                Ok = ok; Acted = acted; Reply = reply; MemoryEcho = echo; StatusChangeNote = statusNote;
                UnlockedLabel = unlocked; EnergySpent = energy; FatigueDelta = fatigue;
                DeltaClose = dc; DeltaTrust = dt; DeltaRespect = dr; DeltaNpcPain = dp; DeltaNpcHap = dh; DeltaNpcStress = npcStressDelta;
                PlayerHapDelta = playerHap; RepDelta = rep; TopicAffinity = topicAff; HasTopic = hasTopic; Reaction = reaction;
            }
        }

        public readonly struct LoanEvaluation
        {
            public readonly string Decision; // full · partial · refuse
            public readonly int OfferedAmount;
            public readonly int MaxCapacity;
            public readonly string ReasonKey;

            public LoanEvaluation(string decision, int offered, int cap, string reasonKey)
            {
                Decision = decision; OfferedAmount = offered; MaxCapacity = cap; ReasonKey = reasonKey;
            }
        }

        public readonly struct SocialEventOutcome
        {
            public readonly string ResultKey;
            public readonly string Headline;
            public readonly string Detail;
            public readonly int Tone; // 1 · 0 · -1
            public readonly string LongTermNote;
            public readonly List<(string label, string val, bool pos)> Highlights;
            /// <summary>ผลแยกตามคน: who = studentId ของเพื่อน หรือ -1 = ตัวผู้เล่น · dim = close/trust/respect/happiness/study/popularity · รวมค่าซ้ำแล้ว ไม่มีค่า 0</summary>
            public readonly List<(int who, string dim, int delta)> Effects;

            public SocialEventOutcome(string headline, string detail, int tone, string longNote, List<(string, string, bool)> hi,
                List<(int, string, int)> effects = null, string resultKey = null)
            {
                ResultKey = resultKey;
                Headline = headline; Detail = detail; Tone = tone; LongTermNote = longNote; Highlights = hi;
                Effects = effects ?? new List<(int, string, int)>();
            }
        }

        // ================= การตรวจสอบและอัปเกรดข้อมูลเซฟ =================

        public static SocialState Ensure(GameState state)
        {
            if (state == null) return new SocialState();
            if (state.social == null) state.social = new SocialState();
            var soc = state.social;
            if (soc.inventory == null) soc.inventory = new List<InventoryStack>();
            if (soc.loans == null) soc.loans = new List<LoanRecord>();
            if (soc.scheduledActivities == null) soc.scheduledActivities = new List<ScheduledActivity>();
            if (soc.delayedQueue == null) soc.delayedQueue = new List<DelayedConsequence>();
            if (soc.pendingEvent == null) soc.pendingEvent = new PendingSocialEvent();
            if (soc.eventQueue == null) soc.eventQueue = new List<PendingSocialEvent>();
            if (soc.storyLog == null) soc.storyLog = new List<StoryMark>();
            if (soc.storyFollowUps == null) soc.storyFollowUps = new List<StoryFollowUp>();
            if (soc.recentEventIds == null) soc.recentEventIds = new List<string>();
            if (soc.eventCooldowns == null) soc.eventCooldowns = new List<EventCooldown>();
            if (soc.promises == null) soc.promises = new List<PromiseRecord>();
            if (soc.intelHints == null) soc.intelHints = new List<IntelHint>();
            if (soc.activeArc == null) soc.activeArc = new SocialMiniArc();
            // รายการของระบบแก๊ง (เซฟเก่าอาจไม่มี) กันไว้ตรงนี้ด้วย เพราะบางทางเรียกใช้ก่อน CliqueSystem.Ensure
            if (soc.playerSecondaryCliqueIds == null) soc.playerSecondaryCliqueIds = new List<int>();
            if (soc.cliques == null) soc.cliques = new List<CliqueRecord>();
            if (soc.peerEdges == null) soc.peerEdges = new List<NpcPeerEdge>();
            if (soc.cliqueUpkeeps == null) soc.cliqueUpkeeps = new List<PlayerCliqueUpkeep>();
            if (soc.initializedCliqueRooms == null) soc.initializedCliqueRooms = new List<int>();
            if (soc.pendingInvites == null) soc.pendingInvites = new List<NpcInvite>();
            if (soc.gossipPool == null) soc.gossipPool = new List<GossipItem>();
            HostilitySystem.EnsureMigrated(state); // เซฟจากระบบความเกลียดเดิม ย้ายครั้งเดียว

            // ล้างความสัมพันธ์ที่ชี้เข้าหาตัวผู้เล่นเองจากเซฟเก่า (บั๊ก P3)
            if (state.relations != null && state.player != null && state.player.studentId >= 0)
            {
                int myId = state.player.studentId;
                if (state.relations.RemoveAll(r => r == null || r.student == myId) > 0)
                    state.studentRelIndexCount = -1;
            }

            // กันเซฟเก่าที่ค้างเหตุการณ์หรือ Mini-Arc ที่ถูกตัดออกแล้ว ไม่ให้หน้าต่างค้าง
            if (soc.pendingEvent.active && SocialCatalog.FindEvent(soc.pendingEvent.eventId) == null)
                soc.pendingEvent.active = false;
            if (soc.activeArc.active && SocialCatalog.FindArcStage(soc.activeArc.arcId, soc.activeArc.stage) == null)
                soc.activeArc.active = false;

            // ถอดระบบสี พรรค และชมรมออกจาก NPC ทุกคนเป็นกรอบว่างชั่วคราว (รองรับเซฟเก่าด้วย)
            if (!soc.npcResetV1 && state.world?.students != null)
            {
                soc.npcResetV1 = true;
                int myId = state.player?.studentId ?? -1;
                foreach (var s in state.world.students)
                {
                    if (s == null) continue;
                    s.color = -1;
                    if (s.id != myId)
                    {
                        s.party = -1;
                        s.loyalty = 0;
                        if (state.clubs == null || !state.clubs.initialized)
                            s.club = "";
                    }
                }
                if (state.world.reserveStudents != null)
                {
                    foreach (var s in state.world.reserveStudents)
                    {
                        if (s == null) continue;
                        s.color = -1;
                        s.party = -1;
                        s.loyalty = 0;
                        s.club = "";
                    }
                }
                if (state.world.parties != null)
                {
                    foreach (var p in state.world.parties)
                        if (p != null) { p.leader = -1; p.lastYearSeats = 0; }
                }
                state.world.actingPresidentId = -1;
            }

            // ปรับข้อมูล Relation จากเซฟเก่าครั้งเดียวต่อการโหลด (Relation ที่สร้างใหม่ระหว่างเล่นมีค่าเริ่มต้นครบแล้ว)
            if (state.relations != null && !soc.relationsNormalized)
            {
                soc.relationsNormalized = true;
                for (int i = 0; i < state.relations.Count; i++)
                {
                    var r = state.relations[i];
                    if (r == null) continue;
                    if (r.memories == null) r.memories = new List<SocialMemory>();
                    if (r.npcLogs == null) r.npcLogs = new List<FeedEntry>();
                    if (r.npcLogs.Count > PeopleSystem.MaxNpcLogs) r.npcLogs.RemoveRange(0, r.npcLogs.Count - PeopleSystem.MaxNpcLogs);
                    if (r.peakClose < r.close) r.peakClose = r.close;
                    if (r.peakTrust < r.trust) r.peakTrust = r.trust;
                    if (r.peakRespect < r.respect) r.peakRespect = r.respect;
                    // เซฟเก่าบันทึกค่าเริ่มต้นตอนรู้จักกัน (10) เป็นค่าต่ำสุด ทำให้ติดสถานะ "พิสูจน์ตัวเองใหม่" และ "สงบศึกชั่วคราว" ผิด
                    // ล้างครั้งเดียวต่อเซฟ ค่าต่ำสุดที่เกิดจากการร่วงจริงเท่านั้นที่จะถูกบันทึกใหม่
                    if (!soc.relMinBaselineFixV1)
                    {
                        if (r.minTrust == GameCatalog.RelationStart && !r.hadBrokenTrust) r.minTrust = 100;
                        if (r.minRespect == GameCatalog.RelationStart) r.minRespect = 100;
                    }
                }
                soc.relMinBaselineFixV1 = true;
            }

            return soc;
        }

        // ================= ระบบนิสัยประจำตัวสมจริงไม่ขัดขั้ว (5–7 นิสัย + แรงจูงใจสอดคล้อง) =================

        // แกนคุมขั้ว 4 ด้าน: warm/harsh, diligent/slack, calm/volatile, extro/intro
        static readonly HashSet<string> WarmTraits = new HashSet<string>
        {
            "kind", "considerate", "selfless", "volunteer", "forgiving", "humble", "grateful", "listener", "loyal_bro", "compromising", "fair", "honest",
        };
        static readonly HashSet<string> HarshTraits = new HashSet<string>
        {
            "selfish", "sly", "jealous", "grudge", "cold", "show_off", "gossip", "clannish",
        };
        static readonly HashSet<string> DiligentTraits = new HashSet<string>
        {
            "diligent", "planner", "meticulous", "perfectionist", "attentive", "rule_follower", "nerd", "bookworm", "serious",
        };
        static readonly HashSet<string> SlackTraits = new HashSet<string>
        {
            "lazy", "procrastinator", "careless", "rule_breaker", "sleepyhead", "short_focus", "impulsive",
        };
        static readonly HashSet<string> CalmTraits = new HashSet<string>
        {
            "calm", "steady", "patient", "easygoing", "resilient", "pragmatic", "optimist",
        };
        static readonly HashSet<string> VolatileTraits = new HashSet<string>
        {
            "hot_headed", "emotional", "anxious", "jumpy", "overthinker", "pessimist", "grumpy", "sensitive_feelings", "timid",
        };
        static readonly HashSet<string> ExtroTraits = new HashSet<string>
        {
            "sociable", "talkative", "expressive", "hyper", "confident", "leader", "funny",
        };
        static readonly HashSet<string> IntroTraits = new HashSet<string>
        {
            "shy", "loner", "quiet", "homebody", "timid",
        };

        public static void AssignCoherentPersonality(Random rng, Student s, string roomKind)
        {
            if (s == null || rng == null) return;
            string group = s.group >= 0 && s.group < CreationCatalog.Groups.Length
                ? CreationCatalog.Groups[s.group]
                : "ordinary";

            // กำหนดขั้วหลัก 4 แกนของตัวละคร (-1 .. +1) เพื่อไม่ให้สุ่มนิสัยขัดกันเองจนเพี้ยน
            int warmPole = group == "activist" || group == "artist" ? (rng.Next(100) < 75 ? 1 : 0)
                : group == "troll" ? (rng.Next(100) < 45 ? -1 : 0)
                : rng.Next(100) < 62 ? 1 : rng.Next(100) < 65 ? 0 : -1;

            int studyPole = (group == "nerd" || roomKind == "stem" || s.study >= 72) ? 1
                : (group == "troll" || s.study < 44) ? -1
                : rng.Next(3) - 1;

            int calmPole = (group == "artist") ? (rng.Next(100) < 55 ? -1 : 0)
                : (group == "jock") ? (rng.Next(100) < 55 ? 1 : -1)
                : rng.Next(3) - 1;

            int socialPole = (group == "jock" || group == "activist" || group == "troll") ? (rng.Next(100) < 72 ? 1 : 0)
                : (group == "nerd" || group == "artist") ? (rng.Next(100) < 62 ? -1 : 0)
                : rng.Next(3) - 1;

            // จำนวนนิสัยสมจริง: 5 ถึง 7 นิสัย (ตัวละครหลักมีมิติมากขึ้นได้ 6–7 นิสัย)
            int targetCount = s.tier >= 2 ? 6 + rng.Next(2) : 5 + rng.Next(2);
            var chosen = new List<string>();

            bool CoherentWithPoles(string cand)
            {
                if (string.IsNullOrEmpty(cand) || chosen.Contains(cand)) return false;
                foreach (var o in CreationCatalog.Opposites)
                    if ((o.a == cand && chosen.Contains(o.b)) || (o.b == cand && chosen.Contains(o.a)))
                        return false;

                if (warmPole > 0 && HarshTraits.Contains(cand)) return false;
                if (warmPole < 0 && (cand == "selfless" || cand == "volunteer" || cand == "forgiving" || cand == "kind")) return false;
                if (studyPole > 0 && SlackTraits.Contains(cand) && cand != "sleepyhead") return false;
                if (studyPole < 0 && DiligentTraits.Contains(cand)) return false;
                if (calmPole > 0 && VolatileTraits.Contains(cand)) return false;
                if (calmPole < 0 && (cand == "calm" || cand == "steady" || cand == "easygoing")) return false;
                if (socialPole > 0 && IntroTraits.Contains(cand)) return false;
                if (socialPole < 0 && ExtroTraits.Contains(cand) && cand != "funny") return false;

                // ป้องกันการปนข้ามแกนภายในรายการที่เลือกไปแล้ว
                bool hasWarm = chosen.Any(WarmTraits.Contains);
                bool hasHarsh = chosen.Any(HarshTraits.Contains);
                if (hasWarm && HarshTraits.Contains(cand)) return false;
                if (hasHarsh && (cand == "selfless" || cand == "volunteer" || cand == "kind" || cand == "forgiving")) return false;
                if (chosen.Any(CalmTraits.Contains) && (cand == "hot_headed" || cand == "jumpy" || cand == "grumpy")) return false;
                if (chosen.Any(DiligentTraits.Contains) && (cand == "lazy" || cand == "careless" || cand == "rule_breaker")) return false;
                if (chosen.Any(IntroTraits.Contains) && (cand == "talkative" || cand == "sociable" || cand == "hyper" || cand == "leader")) return false;
                if (chosen.Any(ExtroTraits.Contains) && (cand == "shy" || cand == "loner" || cand == "quiet")) return false;
                return true;
            }

            void PickFrom(string[] pool, string[] fallback)
            {
                for (int tries = 0; tries < 28; tries++)
                {
                    var src = (tries < 14 && pool != null && pool.Length > 0) ? pool : fallback;
                    string cand = src[rng.Next(src.Length)];
                    if (CoherentWithPoles(cand)) { chosen.Add(cand); return; }
                }
            }

            string[] proPool = group == "nerd" || roomKind == "stem"
                ? new[] { "diligent", "good_memory", "observant", "planner", "meticulous", "curious", "attentive", "quick_witted", "calm", "honest", "thrifty" }
                : group == "jock"
                ? new[] { "brave", "team_player", "resilient", "loyal_bro", "confident", "good_mood", "health_nut", "cheerful", "hands_on", "easygoing" }
                : group == "artist"
                ? new[] { "considerate", "observant", "expressive", "kind", "good_looking", "humble", "listener", "curious", "calm", "patient" }
                : group == "activist"
                ? new[] { "leader", "confident", "idealist", "fair", "honest", "expressive", "volunteer", "brave", "team_player", "compromising" }
                : group == "troll"
                ? new[] { "funny", "quick_witted", "loyal_bro", "easygoing", "brave", "sociable", "optimist", "confident" }
                : PeopleSystem.StrengthTraits;

            string[] conPool = group == "nerd" || roomKind == "stem"
                ? new[] { "anxious", "overthinker", "shy", "sensitive_feelings", "sleepyhead", "competitive", "quiet", "forgetful" }
                : group == "jock"
                ? new[] { "hot_headed", "impulsive", "procrastinator", "careless", "competitive", "easily_bored", "big_spender" }
                : group == "artist"
                ? new[] { "sensitive_feelings", "emotional", "shy", "overthinker", "procrastinator", "quiet", "pessimist", "sleepyhead" }
                : group == "activist"
                ? new[] { "hot_headed", "clannish", "competitive", "overthinker", "rule_breaker", "show_off", "emotional" }
                : group == "troll"
                ? new[] { "sly", "rule_breaker", "easily_bored", "procrastinator", "lazy", "show_off", "gossip", "sleepyhead", "impulsive" }
                : PeopleSystem.WeaknessTraits;

            string[] lifePool = group == "nerd" || roomKind == "stem"
                ? new[] { "nerd", "bookworm", "techie", "theorist", "gamer", "serious", "homebody" }
                : group == "jock"
                ? new[] { "sporty", "hyper", "foodie", "traveler", "gamer", "nature_lover" }
                : group == "artist"
                ? new[] { "artsy", "music_lover", "fashionista", "series_addict", "homebody", "animal_lover", "home_cook" }
                : group == "activist"
                ? new[] { "talkative", "social_media", "serious", "nature_lover", "traveler", "bookworm" }
                : group == "troll"
                ? new[] { "hyper", "gamer", "social_media", "talkative", "foodie", "series_addict" }
                : PeopleSystem.LifestyleTraits;

            // โครงสร้างสมจริง: ข้อดี 2–3 + ข้อเสีย 1–2 + ไลฟ์สไตล์ 1–2 รวม 5–7 อย่าง
            PickFrom(proPool, PeopleSystem.StrengthTraits);
            PickFrom(proPool, PeopleSystem.StrengthTraits);
            PickFrom(conPool, PeopleSystem.WeaknessTraits);
            PickFrom(lifePool, PeopleSystem.LifestyleTraits);
            if (chosen.Count < targetCount) PickFrom(proPool, PeopleSystem.StrengthTraits);
            if (chosen.Count < targetCount) PickFrom(lifePool, PeopleSystem.LifestyleTraits);
            if (chosen.Count < targetCount) PickFrom(conPool, PeopleSystem.WeaknessTraits);

            s.traits = chosen.ToArray();

            // ปรับแรงจูงใจ 2 อย่างให้สอดคล้องกับนิสัย (ไม่ให้คนจิตอาสาใจดีติด "เอาคืน")
            var motivePool = new List<string>();
            if (warmPole > 0) motivePool.AddRange(new[] { "kin", "family", "justice", "ideology", "future", "heart" });
            else if (warmPole < 0) motivePool.AddRange(new[] { "power", "gain", "fame", "revenge", "thrill", "future" });
            else motivePool.AddRange(new[] { "future", "kin", "flow", "thrill", "family", "fame", "gain" });

            if (group == "nerd") motivePool.AddRange(new[] { "future", "family", "ideology" });
            if (group == "activist") motivePool.AddRange(new[] { "justice", "ideology", "power" });
            if (group == "jock") motivePool.AddRange(new[] { "kin", "fame", "thrill" });
            if (group == "troll") motivePool.AddRange(new[] { "thrill", "flow", "fame" });

            string m1Str = motivePool[rng.Next(motivePool.Count)];
            string m2Str = m1Str;
            for (int t = 0; t < 12 && m2Str == m1Str; t++)
                m2Str = motivePool[rng.Next(motivePool.Count)];

            int idx1 = Math.Max(0, Array.IndexOf(GameCatalog.Motives, m1Str));
            int idx2 = Math.Max(0, Array.IndexOf(GameCatalog.Motives, m2Str));
            if (idx2 == idx1) idx2 = (idx1 + 1) % GameCatalog.Motives.Length;
            s.motives = new[] { idx1, idx2 };
        }

        // ================= เคมี MBTI นิสัย และข้อมูลตัวละครผู้เล่น =================

        public static int MbtiChemistry(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || a.Length < 4 || string.IsNullOrEmpty(b) || b.Length < 4) return 0;
            int score = 0;
            // การรับรู้ (N/S) เหมือนกันจะคุยเรื่องนามธรรม/รูปธรรมรู้เรื่องเร็วมาก
            if (a[1] == b[1]) score += 6; else score -= 2;
            // การตัดสินใจ (T/F) เหมือนกันเข้าใจเหตุผล/ความรู้สึกกันง่าย
            if (a[2] == b[2]) score += 4;
            // คู่เติมเต็ม E-I หรือ J-P ในกลุ่ม N/S เดียวกันเกิดเคมีพิเศษ (Golden Pair vibe)
            if (a[1] == b[1] && a[0] != b[0]) score += 3;
            if (a[3] == b[3]) score += 2;
            // คู่ Introvert ทั้งคู่ที่รับรู้ตรงกัน (เช่น INFP-INFJ, INTP-INTJ)
            if (a[0] == 'I' && b[0] == 'I' && a[1] == b[1]) score += 4;
            return score;
        }

        public static int CharacterDeepAffinity(GameState state, Student s)
        {
            if (state?.character == null || s == null) return 0;
            var c = state.character;
            int bonus = 0;

            // 1. MBTI chemistry
            string npcMbti = PeopleSystem.EffectiveMbtiOf(state, s);
            bonus += MbtiChemistry(c.mbti, npcMbti);

            // 2. นิสัยตรงกัน & ไม่ขัดกัน
            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            if (c.traits != null)
            {
                int shared = 0, clashes = 0;
                foreach (var tr in PersonalityGrowth.PlayerTraits(state))
                {
                    if (npcTraits.Contains(tr)) shared++;
                    foreach (var op in CreationCatalog.Opposites)
                        if ((op.a == tr && npcTraits.Contains(op.b)) || (op.b == tr && npcTraits.Contains(op.a)))
                            clashes++;
                }
                bonus += Math.Min(10, shared * 3) - Math.Min(10, clashes * 3);
            }

            // 3. ศาสนา & พื้นเพ
            if (s.origin == "muslim" && c.religion == "islam") bonus += 5;
            if (s.origin == "chinese" && (c.religion == "buddhism" || c.province == "bangkok")) bonus += 2;
            if (s.origin == "lukkhrueng" && !string.IsNullOrEmpty(c.lgbtq)) bonus += 2;

            // 4. ฐานะครอบครัวใกล้เคียงกันเข้าใจหัวอกกันง่าย
            int myWealth = CreationRules.Wealth(c);
            int wDiff = Math.Abs(myWealth - s.wealth);
            if (wDiff == 0) bonus += 4;
            else if (wDiff == 1) bonus += 2;
            else if (wDiff >= 3) bonus -= 3;

            // 5. ของชอบ/ของไม่ชอบ (Likes/Dislikes) ตรงกับนิสัย/ไลฟ์สไตล์ของ NPC
            if (c.likes != null)
            {
                foreach (var tl in c.likes)
                {
                    if (tl?.likes != null)
                    {
                        foreach (var item in tl.likes)
                        {
                            if (item == "gaming" && npcTraits.Contains("gamer")) bonus += 3;
                            else if (item == "reading" && (npcTraits.Contains("bookworm") || npcTraits.Contains("nerd"))) bonus += 3;
                            else if ((item == "football" || item == "basketball" || item == "swimming") && npcTraits.Contains("sporty")) bonus += 3;
                            else if ((item == "drawing" || item == "photography") && npcTraits.Contains("artsy")) bonus += 3;
                            else if ((item == "singing" || item == "instrument" || item == "dancing") && npcTraits.Contains("music_lover")) bonus += 3;
                            else if (item == "cooking" && (npcTraits.Contains("foodie") || npcTraits.Contains("home_cook"))) bonus += 3;
                        }
                    }
                    if (tl?.dislikes != null)
                    {
                        foreach (var item in tl.dislikes)
                        {
                            if (item == "gaming" && npcTraits.Contains("gamer")) bonus -= 2;
                            else if ((item == "football" || item == "basketball") && npcTraits.Contains("sporty")) bonus -= 2;
                            else if ((item == "singing" || item == "dancing") && npcTraits.Contains("music_lover")) bonus -= 2;
                        }
                    }
                }
            }

            return Clamp(bonus, -18, 24);
        }

        // ================= ระบบคำนวณ 15x3 สถานะ (7 หลัก + 8 พิเศษ/ผสมอดีต) =================

        public static SocialCatalog.StatusDef EvaluateCloseStatus(GameState state, Student s, Relation rel)
        {
            if (rel == null || !rel.known) return SocialCatalog.CloseStatuses[0]; // stranger

            int close = rel.close;
            int trust = rel.trust;
            int peak = Math.Max(rel.peakClose, close);
            string npcMbti = PeopleSystem.EffectiveMbtiOf(state, s);
            string myMbti = state?.character?.mbti ?? "";
            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            var myTraits = new HashSet<string>(PersonalityGrowth.PlayerTraits(state));
            int mbtiChem = MbtiChemistry(myMbti, npcMbti);

            // ตรวจ 8 สถานะพิเศษ / ผสมอดีต (1+2) ก่อนตามลำดับความสำคัญ
            if (rel.helpedInCrisis && close >= 85 && trust >= 78 && (CharacterDeepAffinity(state, s) >= 2 || rel.hangoutDays >= 3))
                return MarkClose(rel, 14); // sworn_friend (เพื่อนตาย)

            if (peak >= 50 && close < 35 && (rel.npcPain >= 45 || rel.conflictCount >= 2 || rel.hadRift))
                return MarkClose(rel, 8);  // awkward_ex_friend (เพื่อนที่ตึงใส่กัน)

            if (peak >= 68 && close < 48)
                return MarkClose(rel, 7);  // drifted_apart (คนเคยสนิท)

            if (rel.hadRift && close >= 55 && close < 85 && rel.npcPain < 35)
                return MarkClose(rel, 9);  // reconciled_buddy (เพื่อนคืนดี)

            bool chaoticVibe = npcTraits.Contains("funny") || npcTraits.Contains("hyper") || npcTraits.Contains("sly")
                || (s != null && s.group == Array.IndexOf(CreationCatalog.Groups, "troll"))
                || npcMbti == "ENTP" || npcMbti == "ESTP" || npcMbti == "ENFP";
            if (close >= 52 && close < 86 && chaoticVibe && (rel.hangoutDays >= 2 || (rel.talkCount >= 6 && rel.conflictCount >= 1)))
                return MarkClose(rel, 11); // chaotic_duo (คู่หูสายปั่น)
            if (close >= 50 && close < 86 && (ActivityMemorySystem.HasTag(rel, "uno_betrayal") || ActivityMemorySystem.HasTag(rel, "chaotic_mishap")))
                return MarkClose(rel, 11); // chaotic_duo จากการเล่นป่วนด้วยกัน

            bool introvertOrQuiet = (myMbti.StartsWith("I") && npcMbti.StartsWith("I"))
                || npcTraits.Contains("listener") || npcTraits.Contains("observant") || myTraits.Contains("listener");
            if (close >= 64 && close < 88 && trust >= 58 && (mbtiChem >= 10 || (introvertOrQuiet && mbtiChem >= 7 && rel.deepTopicsCount >= 1)))
                return MarkClose(rel, 10); // kindred_mind (คนรู้ใจไม่ต้องพูดเยอะ)
            if (close >= 65 && close < 88 && ActivityMemorySystem.RegularCount(rel) >= 2)
                return MarkClose(rel, 10); // kindred_mind จากกิจกรรมประจำคู่ 2 อย่างขึ้นไป

            bool diffCircle = s != null && state?.Me != null && (s.room != state.world.playerRoom || s.group != state.Me.group);
            if (diffCircle && trust >= 65 && close >= 45 && close < 85 && (rel.sharedSecret || rel.deepTopicsCount >= 2 || npcTraits.Contains("secret_keeper") || npcTraits.Contains("loner")))
                return MarkClose(rel, 12); // secret_ally (พันธมิตรเงียบ)

            if (rel.conflictCount >= 2 && rel.talkCount >= 4 && close >= 36 && close < 72
                && (npcTraits.Contains("competitive") || npcTraits.Contains("hot_headed") || npcTraits.Contains("sly") || rel.conflictCount >= 3))
                return MarkClose(rel, 13); // frenemy (คู่กัดขาประจำ)

            // 7 สถานะหลัก
            if (close >= 85) return MarkClose(rel, 6); // best_friend (เพื่อนรัก)
            if (close >= 68) return MarkClose(rel, 5); // close_friend (เพื่อนสนิท)
            if (close >= 50) return MarkClose(rel, 4); // friend (เพื่อนกัน)
            if (close >= 34) return MarkClose(rel, 3); // talk_not_friend (คุยบ่อยแต่ไม่ใช่เพื่อน)
            if (close >= 20) return MarkClose(rel, 2); // acquaintance (คนคุ้นหน้า)
            return MarkClose(rel, 1);                  // just_known (แค่รู้จัก)
        }

        public static SocialCatalog.StatusDef EvaluateTrustStatus(GameState state, Student s, Relation rel)
        {
            if (rel == null || !rel.known) return SocialCatalog.TrustStatuses[1]; // guarded

            int trust = rel.trust;
            int close = rel.close;
            int peak = Math.Max(rel.peakTrust, trust);
            string npcMbti = PeopleSystem.EffectiveMbtiOf(state, s);
            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));

            // 8 สถานะพิเศษ / ผสมอดีต
            if ((rel.helpedInCrisis && trust >= 78) || (trust >= 60 && ActivityMemorySystem.HasTag(rel, "crisis_anchor_moment")))
                return MarkTrust(rel, 14); // crisis_anchor (หลักยึดยามวิกฤต) รวมถึงเคยพาไปพักใจตอนแย่ที่สุด

            if ((peak >= 62 && trust < 36) || (rel.defaultedLoans > 0 && trust < 42))
            {
                rel.hadBrokenTrust = true;
                return MarkTrust(rel, 7);  // broken_glass (แก้วร้าว)
            }

            if (rel.hadBrokenTrust && trust >= 55 && trust < 78)
                return MarkTrust(rel, 8);  // once_bitten (เคยเจ็บแต่ให้อภัย)

            if (rel.sharedSecret && trust >= 64 && trust < 91 && (npcTraits.Contains("secret_keeper") || npcTraits.Contains("promise_keeper") || npcMbti.EndsWith("J") || trust >= 74))
                return MarkTrust(rel, 9);  // vault_keeper (ตู้เซฟเก็บความลับ)

            if (rel.repaidLoans >= 1 && rel.defaultedLoans == 0 && trust >= 58 && trust < 78)
                return MarkTrust(rel, 10); // debt_tested (พิสูจน์ใจเรื่องเงิน)

            if (trust >= 84 && !rel.hadBrokenTrust && rel.defaultedLoans == 0
                && (npcTraits.Contains("kind") || npcTraits.Contains("optimist") || npcTraits.Contains("loyal_bro") || npcMbti.Contains("F")))
                return MarkTrust(rel, 11); // blind_faith (เชื่อใจเกินร้อย)

            if ((rel.tutorSessions + rel.copyCountFrom + rel.repaidLoans >= 2) && rel.hangoutDays == 0 && close < 48 && trust >= 34 && trust <= 68)
                return MarkTrust(rel, 12); // transactional (ไว้ใจแค่ผลประโยชน์)

            if (rel.minTrust <= 18 && trust >= 28 && trust < 54)
                return MarkTrust(rel, 13); // fragile_peace (สงบศึกชั่วคราว)

            // 7 สถานะหลัก
            if (trust >= 91) return MarkTrust(rel, 6); // unconditional
            if (trust >= 78) return MarkTrust(rel, 5); // confidant
            if (trust >= 62) return MarkTrust(rel, 4); // trusted
            if (trust >= 45) return MarkTrust(rel, 3); // okay_trust
            if (trust >= 27) return MarkTrust(rel, 2); // neutral_trust
            // ค่าเริ่มต้นตอนเพิ่งรู้จัก (ยังไม่เคยร่วง) ถือว่า "ตั้งการ์ด" ไม่ใช่ "ระแวง"
            if (trust >= 13 || rel.minTrust >= 100) return MarkTrust(rel, 1); // guarded
            return MarkTrust(rel, 0);                  // wary
        }

        public static SocialCatalog.StatusDef EvaluateRespectStatus(GameState state, Student s, Relation rel)
        {
            if (rel == null || !rel.known) return SocialCatalog.RespectStatuses[2]; // ordinary_view

            int resp = rel.respect;
            int close = rel.close;
            int peak = Math.Max(rel.peakRespect, resp);
            string npcMbti = PeopleSystem.EffectiveMbtiOf(state, s);
            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));

            // 8 สถานะพิเศษ / ผสมอดีต
            if (peak >= 68 && resp < 38)
                return MarkRespect(rel, 7);  // fallen_idol (ศรัทธาที่หล่นหาย)

            if (rel.peakClose >= 45 && resp < 28 && (rel.copyCountFrom >= 2 || rel.vulgarHits >= 2))
                return MarkRespect(rel, 14); // disillusioned (ผิดหวังซ้ำซาก)

            if (rel.minRespect <= 22 && resp >= 60 && resp < 78)
                return MarkRespect(rel, 8);  // redeemed (พิสูจน์ตัวเองใหม่)

            if (s != null && state?.player != null && Math.Abs(s.study - state.player.study) <= 12
                && resp >= 62 && resp < 91 && (rel.rivalSpars >= 1 || npcTraits.Contains("competitive") || npcMbti.Contains("NT") || npcMbti.EndsWith("TJ")))
                return MarkRespect(rel, 9);  // worthy_rival (คู่แข่งสมศักดิ์ศรี)
            if (rel.activityRivalry >= 4 && resp >= 55 && resp < 91)
                return MarkRespect(rel, 9);  // worthy_rival จากการแข่งเกมกันอย่างสูสี

            if ((rel.tutorSessions >= 2 || (rel.tutorSessions >= 1 && rel.subjectSparks >= 2) || rel.subjectSparks >= 3) && resp >= 55 && resp < 91)
                return MarkRespect(rel, 10); // academic_patron (ที่พึ่งสายวิชาการ)

            if (rel.vulgarHits >= 2 && resp >= 58 && close < 45)
                return MarkRespect(rel, 11); // fear_respect (เกรงใจปนกลัว)

            if (s != null && state?.Me != null && (rel.ideologyTalks >= 1 || rel.deepTopicsCount >= 2) && resp >= 60 && resp < 91)
            {
                double dist = Math.Sqrt(Sq(state.Me.liberty - s.liberty) + Sq(state.Me.activity - s.activity) + Sq(state.Me.equality - s.equality));
                if (dist <= 85) return MarkRespect(rel, 12); // ideology_comrade (ร่วมอุดมการณ์)
            }

            if (s != null && state?.Me != null && resp >= 74 && resp < 91 && (s.grade > state.Me.grade || npcMbti == "INFJ" || npcMbti == "ENFJ" || npcMbti == "INTP"))
                return MarkRespect(rel, 13); // quiet_mentor (ผู้ชี้แนะเงียบ ๆ)

            // 7 สถานะหลัก
            if (resp >= 91) return MarkRespect(rel, 6); // role_model
            if (resp >= 78) return MarkRespect(rel, 5); // admired
            if (resp >= 62) return MarkRespect(rel, 4); // respected
            if (resp >= 45) return MarkRespect(rel, 3); // acknowledged
            // ค่าเริ่มต้นตอนเพิ่งรู้จัก (ยังไม่เคยร่วง) ถือว่า "มองว่าเป็นคนทั่วไป" ไม่ใช่ "ดูแคลน"
            if (resp >= 27 || rel.minRespect >= 100) return MarkRespect(rel, 2); // ordinary_view
            if (resp >= 13) return MarkRespect(rel, 1); // looked_down
            return MarkRespect(rel, 0);                 // despised
        }

        /// <summary>ชื่อสถานะแบบบรรทัดเดียว (ข้อมูลภาษาใส่ตัวขึ้นบรรทัดไว้สำหรับกล่อง 3 ช่องเท่านั้น)</summary>
        public static string StatusName(string dim, string id) =>
            Loc.Get("game.soc.st." + dim + "." + id).Replace('\n', ' ').Replace("  ", " ").Trim();

        static SocialCatalog.StatusDef MarkClose(Relation r, int idx)
        {
            var d = SocialCatalog.CloseStatuses[idx];
            r.closeStatus = d.Id;
            r.unlockedCloseMask |= 1 << idx;
            return d;
        }
        static SocialCatalog.StatusDef MarkTrust(Relation r, int idx)
        {
            var d = SocialCatalog.TrustStatuses[idx];
            r.trustStatus = d.Id;
            r.unlockedTrustMask |= 1 << idx;
            return d;
        }
        static SocialCatalog.StatusDef MarkRespect(Relation r, int idx)
        {
            var d = SocialCatalog.RespectStatuses[idx];
            r.respectStatus = d.Id;
            r.unlockedRespectMask |= 1 << idx;
            return d;
        }

        public static void SyncRelationExtremesAndStatuses(GameState state, Student s, Relation rel)
        {
            if (rel == null) return;
            rel.close = Clamp(rel.close, 0, 100);
            rel.trust = Clamp(rel.trust, 0, 100);
            rel.respect = Clamp(rel.respect, 0, 100);
            if (rel.close > rel.peakClose) rel.peakClose = rel.close;
            if (rel.trust > rel.peakTrust) rel.peakTrust = rel.trust;
            if (rel.respect > rel.peakRespect) rel.peakRespect = rel.respect;
            // บันทึกค่าต่ำสุดเฉพาะตอนร่วงลงจากจุดที่เคยสูงกว่าจริง ค่าเริ่มต้นตอนเพิ่งรู้จักไม่นับ
            if (rel.known)
            {
                if (rel.trust < rel.minTrust && rel.trust < rel.peakTrust) rel.minTrust = rel.trust;
                if (rel.respect < rel.minRespect && rel.respect < rel.peakRespect) rel.minRespect = rel.respect;
            }
            EvaluateCloseStatus(state, s, rel);
            EvaluateTrustStatus(state, s, rel);
            EvaluateRespectStatus(state, s, rel);
            HostilitySystem.EvaluateHateStatus(state, s, rel);
        }

        /// <summary>เพดานความสนิทกับเพื่อนนักเรียนจากการคุยและผลพลอยได้ทุกทาง ถ้ายังไม่เคยไปทำกิจกรรมด้วยกันสำเร็จ 2 วัน หรือไม่เคยช่วยตอนวิกฤต (ครูไม่มีเพดานนี้)</summary>
        public const int TalkCloseCap = 74;

        public static int CloseCapOf(Relation rel)
        {
            int baseCap = rel == null || rel.teacher >= 0 || rel.hangoutDays >= 2 || rel.helpedInCrisis ? 100 : TalkCloseCap;
            return Math.Min(baseCap, HostilitySystem.CloseCapPenaltyFromHate(rel));
        }

        /// <summary>
        /// ทางเดียวในการเพิ่ม/ลดความสนิท (ยกเว้นกิจกรรมที่นัดไปด้วยกัน ซึ่งเป็นทางทะลุเพดาน)
        /// ค่าบวกไม่ดันเกินเพดาน และไม่ลดคนที่อยู่เหนือเพดานอยู่แล้ว ส่วนค่าลบลดได้เสมอ
        /// </summary>
        public static void AddClose(Relation rel, int delta)
        {
            if (rel == null || delta == 0) return;
            if (delta > 0)
            {
                int cap = CloseCapOf(rel);
                if (rel.close < cap) rel.close = Math.Min(cap, rel.close + delta);
            }
            else rel.close = Clamp(rel.close + delta, 0, 100);
        }

        // ================= ผลของสถานะต่อพลังงานและ Fatigue เวลาคุย + ระยะห่างทางกายภาพ =================

        public static bool IsGraduatedOrInactive(Student s) =>
            s == null || s.grade > GameCatalog.Grades || s.room < 0;

        internal static Dictionary<int, List<Student>> ActiveNpcRooms(GameState state)
        {
            var rooms = new Dictionary<int, List<Student>>();
            foreach (var s in state.world.students)
            {
                if (IsGraduatedOrInactive(s) || s.id == state.player.studentId) continue;
                if (!rooms.TryGetValue(s.room, out var members))
                    rooms[s.room] = members = new List<Student>(GameCatalog.StudentsPerRoom);
                members.Add(s);
            }
            return rooms;
        }

        // IDs stay stable across promotions and transfers. The original seat range does not.
        public static List<Student> ActiveClassmates(GameState state)
        {
            var peers = new List<Student>(GameCatalog.StudentsPerRoom);
            if (state?.world?.students == null || state.world.playerRoom < 0) return peers;
            foreach (var s in state.world.students)
                if (!IsGraduatedOrInactive(s) && s.room == state.world.playerRoom && s.id != state.player.studentId)
                    peers.Add(s);
            return peers;
        }

        public static bool IsCrossRoom(GameState state, Student s) =>
            s != null && state?.world != null && s.room >= 0 && s.room != state.world.playerRoom;

        public static EnergyProfile EvaluateTalkEnergy(GameState state, Student s, Relation rel)
        {
            var cSt = EvaluateCloseStatus(state, s, rel);
            var tSt = EvaluateTrustStatus(state, s, rel);
            var rSt = EvaluateRespectStatus(state, s, rel);

            bool wasUnknown = rel == null || !rel.known;
            if (wasUnknown && !IsGraduatedOrInactive(s) && PeopleSystem.HasFreeGreet(state))
            {
                int initFat = (state?.character?.mbti ?? "").StartsWith("I") ? 2 : 0;
                return new EnergyProfile(0, initFat, cSt.Id, tSt.Id, rSt.Id);
            }

            int baseE = 5;
            int energy = baseE + cSt.EnergyDelta + (tSt.EnergyDelta / 2) + (rSt.EnergyDelta / 2);
            int fatigue = 1 + cSt.FatigueDelta + (tSt.FatigueDelta / 2);

            // ระยะห่างทางกายภาพ: เดินไปคุยต่างห้อง หรือทักหารุ่นพี่ที่เรียนจบออกไปแล้ว ใช้พลังงานมากกว่าเพื่อนในห้องตัวเอง
            if (IsGraduatedOrInactive(s))
            {
                energy += 1;
            }
            else if (IsCrossRoom(state, s))
            {
                energy += 1;
                if (state?.Me != null && s.grade != state.Me.grade && (rel == null || rel.close < 65))
                    fatigue += 1;
            }

            // Introvert (I) เสียความล้ามากขึ้นเวลาคุยกับคนไม่สนิท แต่รีชาร์จได้เวลาคุยกับเพื่อนสนิท/คนรู้ใจ
            string myMbti = state?.character?.mbti ?? "";
            if (myMbti.StartsWith("I"))
            {
                if (cSt.Index <= 2 || cSt.Tone == "bad" || cSt.Tone == "warn") fatigue += 2;
                else if (cSt.Id == "kindred_mind" || cSt.Id == "best_friend" || cSt.Id == "sworn_friend") fatigue -= 2;
            }
            else if (myMbti.StartsWith("E"))
            {
                if (cSt.Tone == "good" || cSt.Tone == "special") { energy -= 1; fatigue -= 1; }
            }

            // หาก NPC กำลังเจ็บปวดหรือเครียดหนัก การคุยต้องใช้แรงใจเพิ่มเล็กน้อย
            if (rel != null && rel.mindInit && (rel.npcPain >= 65 || rel.npcStress >= 75))
                fatigue += 1;

            energy = Clamp(energy, 1, 9);
            fatigue = Clamp(fatigue, -4, 8);
            return new EnergyProfile(energy, fatigue, cSt.Id, tSt.Id, rSt.Id);
        }

        // ================= ระบบจิตใจ NPC (ความสุข ความเจ็บปวด ความเครียด และ 12 สถานการณ์) =================

        public static void EnsureNpcMind(GameState state, Student s, Relation rel)
        {
            if (state == null || s == null || rel == null) return;
            if (rel.mindInit) return;
            rel.mindInit = true;

            var fam = BuildFamilyTree(state, s);
            uint h = Hash(state.seed ^ 0x41B9, state.clock?.Turn ?? 0, s.id);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));

            int hap = 62 + (int)(h % 19u) - 9;
            int pain = 8 + (int)((h >> 5) % 15u);
            int stress = 18 + (int)((h >> 10) % 18u);

            if (traits.Contains("cheerful") || traits.Contains("optimist") || traits.Contains("good_mood")) hap += 10;
            if (traits.Contains("pessimist") || traits.Contains("overthinker") || traits.Contains("anxious")) { pain += 10; stress += 12; hap -= 8; }
            if (traits.Contains("sensitive_feelings") || traits.Contains("loner")) pain += 8;
            if (fam.AtmosphereKey == "strict_academic" || fam.AtmosphereKey == "high_expectation") { stress += 14; pain += 8; }
            if (fam.AtmosphereKey == "frugal_tight") { stress += 10; pain += 6; }
            if (fam.AtmosphereKey == "warm") { hap += 8; pain -= 5; }
            if (s.wealth <= 2) stress += 6;

            rel.npcHappiness = Clamp(hap, 15, 95);
            rel.npcPain = Clamp(pain, 0, 85);
            rel.npcStress = Clamp(stress, 0, 90);
            RefreshNpcSituation(state, s, rel, forceRoll: true);
        }

        public static (int hap, int pain, int stress, string sitId) PeekNpcMind(GameState state, Student s, Relation rel)
        {
            if (rel != null && rel.mindInit)
                return (rel.npcHappiness, rel.npcPain, rel.npcStress, string.IsNullOrEmpty(rel.situationId) ? "normal" : rel.situationId);

            // สังเคราะห์แบบอ่านอย่างเดียวสำหรับ NPC ที่ยังไม่ได้สร้าง Relation
            int turn = state?.clock?.Turn ?? 0;
            uint h = Hash((state?.seed ?? 1) ^ 0x41B9, turn / 2, s?.id ?? 0);
            int hap = 58 + (int)(h % 25u) - 10;
            int pain = 10 + (int)((h >> 6) % 20u);
            int stress = 20 + (int)((h >> 11) % 25u);
            if (s != null && s.wealth <= 2) stress += 10;
            string sit = PickSituationFromMind(state, s, hap, pain, stress, h);
            return (Clamp(hap, 10, 98), Clamp(pain, 0, 95), Clamp(stress, 0, 95), sit);
        }

        static string PickSituationFromMind(GameState state, Student s, int hap, int pain, int stress, uint h)
        {
            int week = state?.clock?.week ?? 1;
            int weekInTerm = ((week - 1) % GameCatalog.TermWeeks) + 1;
            if (pain >= 65) return (h % 2u) == 0 ? "feeling_lonely" : "friend_drama";
            if ((weekInTerm == 9 || weekInTerm == 10 || weekInTerm == 19 || weekInTerm == 20) && (stress >= 42 || (s != null && s.study >= 68)))
                return "exam_crunch";
            if (s != null && s.wealth <= 2 && (h % 5u) == 0) return "short_money";
            if (stress >= 62) return (h % 3u) == 0 ? "family_pressure" : (h % 3u) == 1 ? "sleep_deprived" : "club_rush";
            if (hap >= 80 && pain < 20) return (h % 2u) == 0 ? "proud_moment" : "inspired";
            if ((h % 9u) == 0) return "rumor_target";
            return "normal";
        }

        static bool RecoveredFromSituation(Relation rel) => rel.situationId switch
        {
            "hurt_by_player" => rel.npcPain < 58,
            "feeling_lonely" or "friend_drama" => rel.npcPain < 65,
            "family_pressure" or "sleep_deprived" or "club_rush" => rel.npcStress < 62,
            "exam_crunch" => rel.npcStress < 42,
            _ => false
        };

        public static void RefreshNpcSituation(GameState state, Student s, Relation rel, bool forceRoll = false)
        {
            if (state == null || s == null || rel == null) return;
            int turn = state.clock?.Turn ?? 0;
            if (!forceRoll && rel.situationUntilTurn > turn && !string.IsNullOrEmpty(rel.situationId)) return;

            uint h = Hash(state.seed ^ 0x9931, turn, s.id);
            if (rel.npcPain >= 58 && rel.conflictCount > 0 && (rel.hadRift || rel.vulgarHits > 0))
            {
                rel.situationId = "hurt_by_player";
                rel.situationUntilTurn = turn + 3;
                return;
            }
            rel.situationId = PickSituationFromMind(state, s, rel.npcHappiness, rel.npcPain, rel.npcStress, h);
            rel.situationUntilTurn = turn + 2 + (int)(h % 3u);
        }

        // ================= ผังครอบครัว NPC (Family Tree — ปลดล็อกเมื่อเป็นเพื่อนสนิทขึ้นไป) =================

        public static bool CanViewFamilyTree(GameState state, Student s, Relation rel, bool isMe)
        {
            if (isMe) return true;
            if (rel == null || !rel.known) return false;
            var cSt = EvaluateCloseStatus(state, s, rel);
            return rel.close >= 68 || cSt.Id == "close_friend" || cSt.Id == "best_friend"
                || cSt.Id == "kindred_mind" || cSt.Id == "sworn_friend";
        }

        public static NpcFamilyTree BuildFamilyTree(GameState state, Student s)
        {
            var tree = new NpcFamilyTree();
            if (s == null) return tree;
            var rng = new Random(unchecked((state?.seed ?? 1) * 65537 + s.id * 2741 + 19));

            int hhRoll = rng.Next(100);
            tree.HouseholdKey = hhRoll < 56 ? "nuclear" : hhRoll < 78 ? "extended" : hhRoll < 92 ? "single_parent" : "with_relatives";

            // เลือกบรรยากาศบ้านให้สอดคล้องกับฐานะและเกรด
            if (s.wealth <= 2 && rng.Next(100) < 50) tree.AtmosphereKey = "frugal_tight";
            else if (s.study >= 78 && rng.Next(100) < 48) tree.AtmosphereKey = "strict_academic";
            else if (s.wealth >= 4 && rng.Next(100) < 42) tree.AtmosphereKey = "high_expectation";
            else if (rng.Next(100) < 55) tree.AtmosphereKey = "warm";
            else tree.AtmosphereKey = "busy_working";

            string PickJobForWealth(int wealth)
            {
                var pool = CreationCatalog.Jobs.Where(j => j.income > 0 && Math.Abs(j.income - wealth) <= 1).ToArray();
                if (pool.Length == 0) pool = CreationCatalog.Jobs;
                return pool[rng.Next(pool.Length)].id;
            }

            string parentTone = tree.AtmosphereKey == "warm" ? "warm"
                : (tree.AtmosphereKey == "strict_academic" || tree.AtmosphereKey == "high_expectation") ? "strict"
                : tree.AtmosphereKey == "busy_working" ? "busy" : "warm";

            int studentAge = 12 + Math.Max(1, s.grade);
            if (tree.HouseholdKey == "with_relatives")
            {
                tree.Members.Add(new NpcFamilyMember
                {
                    RelationKey = rng.Next(2) == 0 ? "grandma" : "aunt",
                    JobId = rng.Next(2) == 0 ? "merchant" : PickJobForWealth(s.wealth),
                    Age = 52 + rng.Next(16),
                    LivesTogether = true,
                    BondTone = parentTone,
                });
                if (rng.Next(100) < 60)
                {
                    tree.Members.Add(new NpcFamilyMember
                    {
                        RelationKey = "uncle",
                        JobId = PickJobForWealth(s.wealth),
                        Age = 44 + rng.Next(14),
                        LivesTogether = true,
                        BondTone = "busy",
                    });
                }
            }
            else if (tree.HouseholdKey == "single_parent")
            {
                bool withMom = rng.Next(100) < 70;
                tree.Members.Add(new NpcFamilyMember
                {
                    RelationKey = withMom ? "mother" : "father",
                    JobId = PickJobForWealth(s.wealth),
                    Age = studentAge + 24 + rng.Next(12),
                    LivesTogether = true,
                    BondTone = parentTone,
                });
            }
            else
            {
                tree.Members.Add(new NpcFamilyMember
                {
                    RelationKey = "father",
                    JobId = PickJobForWealth(s.wealth),
                    Age = studentAge + 26 + rng.Next(12),
                    LivesTogether = true,
                    BondTone = parentTone,
                });
                tree.Members.Add(new NpcFamilyMember
                {
                    RelationKey = "mother",
                    JobId = rng.Next(100) < 22 ? "homemaker" : PickJobForWealth(s.wealth),
                    Age = studentAge + 23 + rng.Next(11),
                    LivesTogether = true,
                    BondTone = tree.AtmosphereKey == "strict_academic" ? "strict" : "warm",
                });
                if (tree.HouseholdKey == "extended")
                {
                    tree.Members.Add(new NpcFamilyMember
                    {
                        RelationKey = rng.Next(2) == 0 ? "grandma" : "grandpa",
                        JobId = "homemaker",
                        Age = 64 + rng.Next(14),
                        LivesTogether = true,
                        BondTone = "warm",
                    });
                }
            }

            // พี่น้อง (0..2 คน)
            int sibCount = rng.Next(100) < 34 ? 0 : rng.Next(100) < 72 ? 1 : 2;
            for (int i = 0; i < sibCount; i++)
            {
                bool older = rng.Next(2) == 0;
                bool female = rng.Next(2) == 0;
                int age = older ? studentAge + 2 + rng.Next(5) : Math.Max(4, studentAge - 2 - rng.Next(5));
                tree.Members.Add(new NpcFamilyMember
                {
                    RelationKey = older ? (female ? "older_sister" : "older_brother") : (female ? "younger_sister" : "younger_brother"),
                    JobId = age >= 22 ? PickJobForWealth(s.wealth) : "student",
                    Age = age,
                    LivesTogether = age < 21 || rng.Next(2) == 0,
                    BondTone = rng.Next(100) < 70 ? "warm" : "busy",
                });
            }
            return tree;
        }

        // ================= ผังความสัมพันธ์เชิงลึก (Relationship Tree — ปลดล็อก 3 ระดับ) =================

        /// <summary>ระดับการมองเห็นผังความสัมพันธ์: 0=ไม่รู้จัก · 1=รู้จัก (กลุ่ม+คนคุ้น) · 2=เพื่อนสนิท (กลุ่มสนิท) · 3=สนิทมาก ๆ ๆ (คนไม่ถูกชะตา/อริ)</summary>
        public static int RelationshipTreeTier(GameState state, Student s, Relation rel, bool isMe)
        {
            if (isMe) return 3;
            if (rel == null || !rel.known) return 0;
            var cSt = EvaluateCloseStatus(state, s, rel);
            var tSt = EvaluateTrustStatus(state, s, rel);
            bool deep3 = (rel.close >= 82 && rel.trust >= 75)
                || cSt.Id == "sworn_friend"
                || (cSt.Id == "best_friend" && (tSt.Id == "confidant" || tSt.Id == "unconditional" || tSt.Id == "vault_keeper" || tSt.Id == "crisis_anchor"));
            if (deep3) return 3;
            if (CanViewFamilyTree(state, s, rel, false)) return 2;
            return 1;
        }

        public static NpcRelationshipTree BuildRelationshipTree(GameState state, Student s, Relation relWithPlayer) =>
            CliqueSystem.BuildRealRelationshipTree(state, s, relWithPlayer);

        // ================= หัวข้อที่เพื่อนชอบ (ปลดล็อกหลังคุยไปได้สักพัก) =================

        public static bool AreFavoritesUnlocked(Relation rel) =>
            rel != null && rel.known && (rel.talkCount >= 3 || (rel.unlockedMask & PeopleSystem.BitTraits) != 0);

        public static int ResolveTopicSubjectIndex(SocialCatalog.TalkTopic topic, string subParam)
        {
            if (topic == null) return -1;
            if (topic.SubKind == "subject" && !string.IsNullOrEmpty(subParam))
                return Array.IndexOf(GameCatalog.Subjects, subParam);
            // หัวข้อเรียนทั่วไปผูกวิชาเดียวคือ "ภาษาต่างประเทศ" กับภาษาอังกฤษ (หัวข้อวิชาอื่นใช้หัวข้อเจาะจงวิชา)
            if (topic.Id == "st09") return 4; // eng
            return -1;
        }

        public static bool IsIdeologyTopic(SocialCatalog.TalkTopic topic) =>
            topic != null && (topic.SubKind == "issue" || topic.SubKind == "party"
                || topic.Id == "spec_law" || topic.Id == "wd07" || topic.Id == "wd09"
                || topic.Id == "wd10" || topic.Id == "wd13" || topic.Id == "sc12" || topic.Id == "sc11"
                || (topic.Category == "world" && topic.IsDeep));

        public static double IdeologyDistance(Student a, Student b) =>
            (a == null || b == null) ? 999.0 : Math.Sqrt(Sq(a.liberty - b.liberty) + Sq(a.activity - b.activity) + Sq(a.equality - b.equality));

        public static int TopicAffinityScore(GameState state, Student s, SocialCatalog.TalkTopic topic, string subParam)
        {
            if (s == null || topic == null) return 0;
            int score = 0;
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";
            if (topic.FavGroups.Contains(grp)) score += 16;

            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            foreach (var ft in topic.FavTraits)
                if (traits.Contains(ft)) score += 14;

            string mbti = PeopleSystem.EffectiveMbtiOf(state, s);
            if (!string.IsNullOrEmpty(topic.MbtiHint) && mbti.Contains(topic.MbtiHint)) score += 9;

            // ความชอบเฉพาะตัวแบบสุ่มเชิงกำหนดต่อ NPC เพื่อความหลากหลายใน 200 หัวข้อ
            uint h = Hash((state?.seed ?? 1) ^ 0x5A17, StableHash(topic.Id), s.id);
            score += (int)(h % 19u) - 6;

            // เชื่อมความถนัดรายวิชาจริงของ NPC (s.aptitudes) แทนการเช็กแค่ study รวม
            int subjIdx = ResolveTopicSubjectIndex(topic, subParam);
            if (subjIdx >= 0 && state != null)
            {
                if (StudyPlan.NpcHasAptitude(state, s, subjIdx)) score += 22;
                else
                {
                    int fScore = StudyPlan.NpcSubjectScore(state, s, subjIdx);
                    if (fScore >= 72) score += 12;
                    else if (fScore < 45) score -= 10;
                }
            }

            // เชื่อมจุดยืนอุดมการณ์จริงของ NPC กับผู้เล่นสำหรับหัวข้อสังคม/กฎหมาย/กฎโรงเรียน
            if (IsIdeologyTopic(topic) && state?.Me != null)
            {
                double dist = IdeologyDistance(state.Me, s);
                if (dist <= 75) score += 14;
                else if (dist >= 110) score -= 12;
            }

            if (topic.IsSpecific && !string.IsNullOrEmpty(subParam))
            {
                if (topic.SubKind == "mbti" && subParam == mbti) score += 20;
                else if (topic.SubKind == "group" && subParam == grp) score += 15;
                else if (topic.SubKind == "country" && (subParam == "th" || subParam == "jp" || subParam == "kr" || subParam == "us" || subParam == "gb")) score += 6;
            }
            return score;
        }

        public static List<SocialCatalog.TalkTopic> FavoriteTopicsOf(GameState state, Student s, int count = 8)
        {
            var all = new List<SocialCatalog.TalkTopic>(SocialCatalog.RegularTopics.Length + SocialCatalog.SpecificTopics.Length);
            all.AddRange(SocialCatalog.RegularTopics);
            all.AddRange(SocialCatalog.SpecificTopics);
            return all
                .OrderByDescending(t => TopicAffinityScore(state, s, t, ""))
                .Take(count)
                .ToList();
        }

        public static List<SocialCatalog.TalkTopic> RandomTopicDeck(GameState state, Student s, int salt, int count = 14)
        {
            var rng = new Random(unchecked((state?.seed ?? 1) * 31 + (state?.clock?.Turn ?? 0) * 193 + (s?.id ?? 0) * 17 + salt * 997));
            var pool = new List<SocialCatalog.TalkTopic>(SocialCatalog.RegularTopics);
            var picked = new List<SocialCatalog.TalkTopic>(count);
            // แทรกหัวข้อเจาะจง 2 เรื่องเข้าไปในชุดสุ่มด้วย
            var specPool = new List<SocialCatalog.TalkTopic>(SocialCatalog.SpecificTopics);
            for (int i = 0; i < 2 && specPool.Count > 0; i++)
            {
                int idx = rng.Next(specPool.Count);
                picked.Add(specPool[idx]);
                specPool.RemoveAt(idx);
            }
            while (picked.Count < count && pool.Count > 0)
            {
                int idx = rng.Next(pool.Count);
                picked.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picked;
        }

        public static List<SocialCatalog.TalkTopic> AllTopicsShuffled(GameState state, Student s, int salt)
        {
            var rng = new Random(unchecked((state?.seed ?? 1) * 31 + (state?.clock?.Turn ?? 0) * 193 + (s?.id ?? 0) * 17 + salt * 997));
            var all = new List<SocialCatalog.TalkTopic>(SocialCatalog.RegularTopics.Length + SocialCatalog.SpecificTopics.Length);
            all.AddRange(SocialCatalog.RegularTopics);
            all.AddRange(SocialCatalog.SpecificTopics);
            // Fisher-Yates shuffle ทุกหัวข้อให้กระจัดกระจายอย่างเป็นธรรมชาติ (รวมหัวข้อที่เพื่อนชอบด้วย)
            for (int i = all.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = all[i];
                all[i] = all[j];
                all[j] = tmp;
            }
            return all;
        }

        public static HashSet<string> FavoriteTopicIdsOf(GameState state, Student s, int count = 16)
        {
            var set = new HashSet<string>();
            foreach (var t in FavoriteTopicsOf(state, s, count))
                set.Add(t.Id);
            return set;
        }

        // ================= อัลกอริทึม 1: คุยกับเพื่อน (บุคลิกภาพลึก + จิตใจ + ครอบครัว + เครือข่ายเพื่อน + Long-Term Memory หลังบ้าน) =================

        /// <param name="tone">0 นุ่มนวลรับฟัง .. 50 สบายๆ .. 100 จริงจัง/กดดัน</param>
        /// <param name="style">0 สุภาพมาก .. 35 ปกติ .. 70 กันเองกูมึง .. 100 หยาบโลน</param>
        /// <param name="mentionId">studentId เพื่อนที่กล่าวถึง หรือ -1</param>
        /// <param name="mentionSlant">0 นินทาวิจารณ์ .. 50 พูดถึงเฉยๆ .. 100 ชื่นชมเชียร์</param>
        public static TalkOutcome ExecuteTalk(
            GameState state, Student s, string topicId, string subParam,
            int tone, int style, int mentionId, int mentionSlant)
        {
            Ensure(state);
            if (state == null || s == null || s.id == state.player.studentId)
                return new TalkOutcome(false, false, "", "", "", "", 0, 0, 0, 0, 0, 0, 0);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            int stressBefore = rel.npcStress;
            bool wasUnknown = !rel.known;
            string oldCloseId = wasUnknown ? "" : EvaluateCloseStatus(state, s, rel).Id;
            string oldTrustId = wasUnknown ? "" : EvaluateTrustStatus(state, s, rel).Id;
            string oldRespectId = wasUnknown ? "" : EvaluateRespectStatus(state, s, rel).Id;

            var ep = EvaluateTalkEnergy(state, s, rel);
            if (state.player.energy < ep.TalkEnergy)
                return new TalkOutcome(false, false, Loc.Format("game.people.act.no_energy", ep.TalkEnergy), "", "", "", 0, 0, 0, 0, 0, 0, 0);

            int turn = state.clock.Turn;
            string nick = GameText.Nick(s);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            string npcMbti = PeopleSystem.EffectiveMbtiOf(state, s);

            // Introvert หรือคนขี้รำคาญ/โลกส่วนตัวสูงจะหมดแบตเร็วกว่าถ้าถูกชวนคุยถี่ในวันเดียว
            // เช็กก่อนหักพลังงาน: เพื่อนปัดตกโดยผู้เล่นไม่เสียพลังงาน แต่เพื่อนยังรำคาญอยู่
            int dailyLimit = (traits.Contains("loner") || traits.Contains("quiet") || npcMbti.StartsWith("I")) ? 2
                : (traits.Contains("talkative") || traits.Contains("sociable") || npcMbti.StartsWith("E")) ? 4 : 3;
            int actsSoFar = rel.actsTurn == turn ? rel.actsToday : 0;
            if (!wasUnknown && actsSoFar >= dailyLimit)
            {
                rel.actsTurn = turn;
                rel.actsToday = actsSoFar + 1;
                rel.close = Clamp(rel.close - 3, 0, 100);
                rel.npcStress = Clamp(rel.npcStress + 7, 0, 100);
                NpcLifeSystem.ApplyInteraction(state, s, -2, 7);
                SyncRelationExtremesAndStatuses(state, s, rel);
                return new TalkOutcome(false, true, Loc.Format("game.people.reply.annoyed", nick), "", "", "", 0, 0, -3, 0, 0, 0, 0,
                    npcStressDelta: rel.npcStress - stressBefore, reaction: ChibiEmotion.Annoyed);
            }

            // หักพลังงานและปรับ Fatigue ตามสถานะความสัมพันธ์ (คำนวณหลังบ้าน)
            state.player.energy -= ep.TalkEnergy;
            state.player.fatigue = Clamp(state.player.fatigue + ep.TalkFatigue, 0, 100);
            if (wasUnknown && ep.TalkEnergy == 0) PeopleSystem.ConsumeFreeGreetPublic(state);

            rel.known = true;
            rel.lastTalkTurn = turn;
            if (rel.lastTalkDayTurn != turn) { rel.lastTalkDayTurn = turn; rel.talkDays++; }
            if (rel.actsTurn != turn) { rel.actsTurn = turn; rel.actsToday = 0; }
            rel.actsToday++;
            rel.talkCount++;

            if (state.player.socialActTurn != turn + 1)
            {
                state.player.socialActTurn = turn + 1;
                state.player.socialGroupMask = 0;
            }
            if (s.group >= 0 && s.group < CreationCatalog.Groups.Length)
                state.player.socialGroupMask |= 1 << s.group;

            var topic = SocialCatalog.FindTopic(topicId) ?? SocialCatalog.RegularTopics[0];
            string fullTopicLabel = FormatTopicWithSub(topic, subParam);

            string myMbti = state.character?.mbti ?? "";
            var fam = BuildFamilyTree(state, s);

            int topicAff = TopicAffinityScore(state, s, topic, subParam);
            if (topic.Id == "hrt_ex_guilt") topicAff = -40; // พูดประชดแฟนเก่าให้รู้สึกผิด บรรยากาศพังเสมอ
            int charAff = CharacterDeepAffinity(state, s);

            // มิติจิตวิทยาเชิงลึกของ NPC รายคน
            bool isSensitive = traits.Contains("sensitive_feelings") || traits.Contains("overthinker") || traits.Contains("anxious") || npcMbti.Contains("F");
            bool isAnalytical = traits.Contains("theorist") || traits.Contains("serious") || traits.Contains("pragmatic") || npcMbti.Contains("T");
            bool isGrudge = traits.Contains("grudge") || traits.Contains("jealous");
            bool isForgiving = traits.Contains("forgiving") || traits.Contains("easygoing") || traits.Contains("kind");
            bool isPlayful = traits.Contains("funny") || traits.Contains("hyper") || traits.Contains("sly") || s.group == Array.IndexOf(CreationCatalog.Groups, "troll");
            bool isPoliteNpc = traits.Contains("rule_follower") || traits.Contains("kind") || traits.Contains("sensitive_feelings") || traits.Contains("humble") || npcMbti.EndsWith("FJ");
            bool veryClose = rel.close >= 65 || oldCloseId == "chaotic_duo" || oldCloseId == "best_friend" || oldCloseId == "sworn_friend";

            int reaction = 4 + (topicAff / 2) + (charAff / 2);
            if (rel.hate >= HostilitySystem.HateEnemy) reaction -= 28;
            else if (rel.hate >= HostilitySystem.HateHostile) reaction -= 16;
            else if (rel.hate >= 25) reaction -= 7;
            if (state.player != null && state.player.depressed) reaction -= 8;
            if (state.social != null && state.social.classHostility >= 65 && rel.close < 65) reaction -= 10;
            int dClose = wasUnknown ? 5 : 3;
            int dTrust = 1;
            int dRespect = 1;
            int dPain = 0;
            int dHap = 1;

            // ผลจากเคมีตัวละครเชิงลึก (MBTI + นิสัย + ความชอบ + อุดมการณ์)
            if (charAff >= 12) { dClose += 2; dTrust += 1; dHap += 2; }
            else if (charAff >= 6) { dClose += 1; dHap += 1; }
            else if (charAff <= -6) { dClose -= 1; dTrust -= 1; reaction -= 6; }

            // เชื่อมโยงค่าหลักผู้เล่น: ความสุข (ออร่าอารมณ์), ความนิยม, การเรียน, และ Cross-Fatigue
            int playerHap = state.player.happiness;
            int playerPop = TurnEngine.Popularity(state);
            if (playerHap >= GameCatalog.StatHighAt) { reaction += GameCatalog.TalkHighHappinessReactionBonus; dClose += 1; }
            // อารมณ์ต่ำคุยติดขัดบ้าง แต่ไม่หนักจนคุยแล้วยิ่งดิ่ง (ปรับ 2026-12-02 ให้ยังฟื้นตัวได้ถ้าพยายาม)
            else if (playerHap < GameCatalog.StatCritBelow) { reaction -= 6; }
            else if (playerHap < GameCatalog.StatWarnBelow) { reaction -= 3; }
            if (playerPop >= 65) reaction += 3;
            else if (playerPop < 35) reaction -= 3;
            if (state.player.study >= 72 && (traits.Contains("diligent") || traits.Contains("serious") || fam.AtmosphereKey == "strict_academic"))
                dRespect += 1;
            else if (state.player.study < 38 && (traits.Contains("diligent") || fam.AtmosphereKey == "strict_academic"))
                dRespect -= 1;
            if (state.social.heavyStudyStreak >= 2 && state.player.fatigue >= 65 && !veryClose)
                reaction -= 5;

            // 1. ผลจากเครือข่ายเพื่อนสนิท & แก๊งจริง (Triadic Social Proof + Rival Clique Friction + Floater Diplomacy)
            if (CliqueSystem.IsPlayerInRivalCliqueOf(state, s))
            {
                reaction -= 6;
                dTrust -= 1;
            }
            else if (CliqueSystem.IsPlayerFloater(state) && s.cliqueId > 0)
            {
                reaction += 3; // Floater ทูตสันติภาพคุยข้ามแก๊งได้ลื่นกว่า
            }
            else if (s.cliqueId > 0 && CliqueSystem.IsPlayerInClique(state, s.cliqueId))
            {
                reaction += 4;
                dClose += 1;
            }

            if (s.friend >= 0 && s.friend < state.world.students.Count)
            {
                var bestieRel = PeopleSystem.FindStudentRelation(state, s.friend);
                if (bestieRel != null && bestieRel.known)
                {
                    if (bestieRel.close >= 65 && bestieRel.trust >= 60) { reaction += 10; dClose += 2; dTrust += 2; }
                    else if (bestieRel.hadBrokenTrust || bestieRel.defaultedLoans > 0 || bestieRel.close <= 20 || bestieRel.trust <= 20)
                    {
                        reaction -= 12; dClose -= 2; dTrust -= 3;
                    }
                }
            }

            // 2. ผลจากการคุยหัวข้อซ้ำเร็วเกินไป vs รื้อฟื้นความหลังข้ามเวลา (Long-Term Memory หลังบ้าน)
            bool repeatedRecently = rel.memories != null && rel.memories.Any(m => m.kind == "talk" && m.topicId == topic.Id && turn - m.turn <= 3);
            if (repeatedRecently)
            {
                int borePen = (traits.Contains("easily_bored") || npcMbti.EndsWith("P")) ? 14 : 7;
                reaction -= borePen;
                dClose = Math.Max(0, dClose - 2);
            }
            ApplySilentLongTermMemoryResonance(state, s, rel, topic.Id, turn, isGrudge, isForgiving, ref reaction, ref dClose, ref dTrust, ref dPain, ref dHap);

            // 3. ปฏิกิริยาตามบริบทครอบครัว (Family Background Trigger / Empathy)
            bool isAcademicOrFamilyTopic = topic.Id == "st01" || topic.Id == "st02" || topic.Id == "st07" || topic.Id == "mn02" || topic.Id == "mn04";
            if (isAcademicOrFamilyTopic && (fam.AtmosphereKey == "strict_academic" || fam.AtmosphereKey == "high_expectation"))
            {
                if (tone <= 35 && style <= 50) { reaction += 12; dTrust += 4; dPain -= 10; dHap += 6; }
                else if (tone >= 70) { reaction -= 14; dPain += 10; dTrust -= 3; }
            }
            if ((topic.Id == "hb12" || topic.Id == "st12" || topic.Id == "wd08") && fam.AtmosphereKey == "frugal_tight")
            {
                if (style <= 55) { reaction += 10; dRespect += 3; }
            }

            // 4. ผลจากรูปแบบการพูด (style: 0 สุภาพมาก .. 100 หยาบโลน) ผสานบุคลิก NPC
            if (style >= 78) // หยาบโลนมาก
            {
                rel.vulgarHits++;
                if (!veryClose && !isPlayful)
                {
                    int sting = isPoliteNpc ? 36 : isSensitive ? 30 : 22;
                    reaction -= sting;
                    dClose -= 6; dTrust -= 5; dRespect -= 8;
                    dPain += isSensitive ? 16 : 9;
                    dHap -= 8;
                    rel.conflictCount++;
                }
                else if (veryClose && isPlayful)
                {
                    reaction += 9; dClose += 2; dHap += 5;
                }
                else
                {
                    reaction -= 10; dRespect -= 4; dPain += isSensitive ? 8 : 4;
                }
            }
            else if (style >= 55) // กันเองกูมึง
            {
                if (rel.close < 28 && isPoliteNpc) { reaction -= 12; dRespect -= 3; }
                else if (rel.close >= 38 || isPlayful) { reaction += 8; dClose += 2; }
            }
            else if (style <= 20) // สุภาพมาก
            {
                dRespect += isPoliteNpc || npcMbti.EndsWith("J") ? 4 : 2;
                if (veryClose && isPlayful) reaction -= 4;
                else reaction += 6;
            }

            // 5. ผลจากน้ำเสียง (tone: 0 นุ่มนวลรับฟัง .. 100 จริงจังกดดัน) + จิตใจ NPC + MBTI T/F
            // คุยเรื่องลึกนับทุกครั้ง แม้เพื่อนกำลังเครียดหรือเจ็บใจอยู่
            if (topic.IsDeep) rel.deepTopicsCount++;
            if (rel.npcPain >= 38 || rel.situationId == "hurt_by_player" || rel.situationId == "feeling_lonely"
                || rel.situationId == "family_pressure" || rel.situationId == "friend_drama")
            {
                if (tone <= 35 && style <= 50)
                {
                    reaction += isSensitive ? 22 : 16;
                    dTrust += 6; dClose += 4; dPain -= 18; dHap += 10;
                    // นับว่าช่วยตอนวิกฤตเฉพาะเมื่อความทุกข์ไม่ได้มาจากผู้เล่นเองในช่วง 2 สัปดาห์ที่ผ่านมา (กันทำร้ายแล้วปลอบเพื่อฟาร์ม)
                    bool selfInflicted = rel.situationId == "hurt_by_player" || turn - rel.lastHurtTurn <= 6;
                    if (!selfInflicted && (rel.npcPain >= 38 || rel.situationId == "feeling_lonely" || rel.situationId == "family_pressure" || rel.situationId == "friend_drama"))
                        rel.helpedInCrisis = true;
                }
                else if (tone >= 70)
                {
                    reaction -= isSensitive ? 22 : 15;
                    dClose -= 4; dTrust -= 5; dPain += isSensitive ? 15 : 10; dHap -= 8;
                    rel.conflictCount++;
                    rel.lastHurtTurn = turn;
                }
            }
            else if (topic.IsDeep)
            {
                if (isAnalytical && tone >= 55 && style <= 55) { reaction += 12; dRespect += 5; dTrust += 3; }
                else if (!isAnalytical && tone <= 48 && style <= 55) { reaction += 10; dTrust += 4; dClose += 3; }
                bool isSecretMindTopic = topic.Id == "mn15" || topic.Id == "mn01" || topic.Id == "mn06" || topic.Id == "mn11"
                    || (topic.Category == "mind" && rel.deepTopicsCount >= 2);
                if (isSecretMindTopic && rel.trust >= 45 && tone <= 48) rel.sharedSecret = true;
            }

            // 5b. ผลลัพธ์เฉพาะหมวด: อุดมการณ์จริง (ร่วมอุดมการณ์ vs ปะทะจุดยืน) & ประกายความรู้จากวิชาที่เพื่อนถนัด
            if (IsIdeologyTopic(topic) && state.Me != null)
            {
                rel.ideologyTalks++;
                double ideoDist = IdeologyDistance(state.Me, s);
                if (ideoDist <= 75)
                {
                    reaction += 10; dRespect += 5; dTrust += 3; dClose += 2;
                }
                else if (ideoDist >= 110)
                {
                    if (tone <= 45 && style <= 55)
                    {
                        reaction += 4; dRespect += 4; rel.rivalSpars++;
                    }
                    else if (tone >= 65 || style >= 68)
                    {
                        reaction = Math.Min(-8, reaction - 26);
                        dClose -= 7; dTrust -= 4; dPain += 8;
                        dRespect += (traits.Contains("competitive") || traits.Contains("theorist")) ? 2 : -4;
                        rel.conflictCount++;
                    }
                }
            }

            int subjSparkIdx = ResolveTopicSubjectIndex(topic, subParam);
            bool alreadySparkedWeek = subjSparkIdx >= 0 && rel.memories != null && rel.memories.Any(m =>
                m.kind == "talk" && m.week == state.clock.week && ResolveTopicSubjectIndex(SocialCatalog.FindTopic(m.topicId), m.subParam) == subjSparkIdx);
            if (subjSparkIdx >= 0 && reaction >= 10 && (StudyPlan.NpcHasAptitude(state, s, subjSparkIdx) || StudyPlan.NpcSubjectScore(state, s, subjSparkIdx) >= 74))
            {
                rel.subjectSparks++;
                dRespect += 2;
                if (!alreadySparkedWeek)
                    StudyPlan.AddSubjectScore(state, subjSparkIdx, 1);
            }
            if (topic.Category == "study" && Math.Abs(s.study - state.player.study) <= 12 && reaction >= 10)
            {
                rel.rivalSpars++;
                dRespect += 2;
            }

            // เคมี MBTI E/I + ความเหนื่อยล้าภายในของ NPC
            if (npcMbti.StartsWith("I") && myMbti.StartsWith("I") && tone <= 45) { reaction += 6; dHap += 3; }
            if (rel.npcStress >= 70 && tone >= 72) { reaction -= 10; dPain += 6; }

            // 6. ผลจากการกล่าวถึงเพื่อนคนที่ 3 (mentionId + mentionSlant)
            string mentionNote = "";
            if (mentionId >= 0 && mentionId < state.world.students.Count && mentionId != s.id && mentionId != state.player.studentId)
            {
                var target = state.world.students[mentionId];
                var tree = BuildRelationshipTree(state, s, rel);
                var node = tree.Nodes.FirstOrDefault(n => n.StudentId == mentionId);
                bool isBestieOrClique = (s.friend == mentionId) || (node != null && (node.LinkKind == "bestie" || node.LinkKind == "clique"));
                bool isRival = node != null && (node.LinkKind == "rival" || node.LinkKind == "tension");
                string targetNick = GameText.Nick(target);

                if (mentionSlant <= 30)
                {
                    if (isBestieOrClique)
                    {
                        reaction -= 26; dTrust -= 9; dClose -= 6; dRespect -= 6; dPain += 8; rel.conflictCount++;
                        mentionNote = "\n" + Loc.Format("game.soc.talk.mention_defend", nick, targetNick);
                        QueueConsequence(state, s.id, mentionId, turn + 2, "rumor_leak", topic.Id, subParam, -8, -12, -8, +14, -10, isSilent: false);
                    }
                    else if (isRival || traits.Contains("gossip"))
                    {
                        reaction += 8; dClose += 2; dTrust -= 2;
                        mentionNote = "\n" + Loc.Format("game.soc.talk.mention_gossip", nick, targetNick);
                        if (traits.Contains("gossip"))
                            QueueConsequence(state, s.id, mentionId, turn + 3 + (int)(Hash(state.seed, turn, s.id) % 4u), "rumor_leak", topic.Id, subParam, -6, -9, -6, +12, -8, isSilent: false);
                    }
                    else
                    {
                        dTrust -= 3; dRespect -= 2;
                        mentionNote = "\n" + Loc.Format("game.soc.talk.mention_awkward", nick, targetNick);
                    }
                }
                else if (mentionSlant >= 70)
                {
                    if (isBestieOrClique) { reaction += 12; dClose += 3; dTrust += 4; }
                    else if (isRival) { reaction -= 8; dClose -= 2; }
                    else { reaction += 5; dRespect += 2; }
                    mentionNote = "\n" + Loc.Format("game.soc.talk.mention_praise", nick, targetNick);
                    QueueConsequence(state, s.id, mentionId, turn + 3 + (int)(Hash(state.seed, turn, mentionId) % 5u), "praise_ripple", topic.Id, subParam, +4, +4, +3, -4, +5, isSilent: true);
                }
                else
                {
                    mentionNote = "\n" + Loc.Format("game.soc.talk.mention_neutral", nick, targetNick);
                }
            }

            // 7. ปรับตามจำนวนครั้งในวันเดียวกันและขีดจำกัดความสนิทจากการคุยอย่างเดียว
            int repeatPct = rel.actsToday == 1 ? 100 : rel.actsToday == 2 ? 55 : 25;
            if (reaction >= 22) { dClose += 3; dTrust += 2; dRespect += 2; dHap += 4; }
            else if (reaction >= 12) { dClose += 1; dTrust += 1; dRespect += 1; dHap += 2; }
            else if (reaction < 0) { dClose = Math.Min(dClose, -3); dTrust = Math.Min(dTrust, -2); dHap -= 5; }

            if (dClose > 0) dClose = Math.Max(1, dClose * repeatPct / 100);
            if (dTrust > 0) dTrust = Math.Max(1, dTrust * repeatPct / 100);
            if (dRespect > 0) dRespect = Math.Max(1, dRespect * repeatPct / 100);

            AddClose(rel, dClose);

            rel.trust = Clamp(rel.trust + dTrust, 0, 100);
            rel.respect = Clamp(rel.respect + dRespect, 0, 100);
            // Positive replies start at 6. Gentle support helps more, repeated chats give diminishing relief.
            int relief = reaction >= 6 && dPain <= 0 && dHap > 0
                ? Math.Max(1, ((reaction >= 22 ? 10 : 5) + (tone <= 35 && style <= 50 ? 4 : 0)) * repeatPct / 100)
                : 0;
            if (relief > 0 && dPain == 0) dPain = -Math.Max(1, relief / 2);
            int painBefore = rel.npcPain, happinessBefore = rel.npcHappiness;
            rel.npcPain = Clamp(rel.npcPain + dPain, 0, 100);
            rel.npcHappiness = Clamp(rel.npcHappiness + dHap, 0, 100);
            rel.npcStress = Clamp(rel.npcStress - relief, 0, 100);
            int moodDelta = relief > 0 ? Math.Max(1, dHap * repeatPct / 100)
                : reaction < 0 ? Math.Min(0, dHap) : 0;
            NpcLifeSystem.ApplyInteraction(state, s, moodDelta, -relief);
            if (reaction < -12) { rel.hadRift = true; rel.lastHurtTurn = turn; }

            // เชื่อมผลลัพธ์การคุยเข้ากับ "ความสุข" และ "ความนิยม" ของผู้เล่นโดยตรง
            // คุยหลายครั้งในรอบเดียว: ความสุขครั้งแรกได้เต็ม ครั้งที่สองได้ครึ่ง ครั้งถัดไปได้ +1 เสมอ (ผู้ออกแบบผ่อนลง 2026-12-02) · คุยพลาดยังเสียเต็มทุกครั้ง
            var pl = state.player;
            if (pl.hapTalkTurn != turn) { pl.hapTalkTurn = turn; pl.hapTalkCount = 0; }
            int talkHap = reaction >= 22 ? (veryClose ? 5 : 3)
                : reaction >= 10 ? (veryClose ? 3 : 2)
                : reaction < 0 ? -(reaction <= -14 ? 5 : 3) : 0;
            if (talkHap > 0)
            {
                talkHap = pl.hapTalkCount == 0 ? talkHap
                    : pl.hapTalkCount == 1 ? Math.Max(GameCatalog.TalkHapRepeatGain, talkHap * GameCatalog.TalkHapSecondPct / 100)
                    : GameCatalog.TalkHapRepeatGain;
                pl.hapTalkCount++;
            }
            int hapApplied = talkHap != 0 ? TurnEngine.AddHappiness(pl, talkHap) : 0;

            int repApplied = 0;
            if (reaction >= 18 && s.group >= 0 && state.player.reputation != null && s.group < state.player.reputation.Length)
            {
                int repBefore = state.player.reputation[s.group];
                state.player.reputation[s.group] = Clamp(repBefore + 1, 0, 100);
                repApplied = state.player.reputation[s.group] - repBefore;
            }

            // คุยหัวข้อสังคมแล้วถูกคอ และสนิทหรือนับถือพอ: จุดยืนของเพื่อนเอนเข้าหาผู้เล่นนิดหน่อย
            if (IsIdeologyTopic(topic)) NpcLifeSystem.OnIdeologyTalk(state, s, rel, reaction);

            // ข่าวกรองวงใน (Social Intel): เพื่อนสนิทสายเรียนหรือสายข่าวแอบกระซิบแนวข้อสอบ/เตือน Pop Quiz!
            if (reaction >= 18 && rel.close >= 52 && rel.trust >= 48)
                TryGrantSocialIntel(state, s, traits, turn);

            // ปลดล็อกข้อมูลตัวละครทีละบิตเมื่อคุยถูกคอ
            string unlockedLabel = "";
            if (reaction >= 5 && repeatPct >= 50)
            {
                int[] order = topic.IsDeep
                    ? new[] { PeopleSystem.BitMotive, PeopleSystem.BitSecret, PeopleSystem.BitTraits, PeopleSystem.BitPros, PeopleSystem.BitCons }
                    : new[] { PeopleSystem.BitTraits, PeopleSystem.BitPros, PeopleSystem.BitCons, PeopleSystem.BitMotive, PeopleSystem.BitSecret };
                foreach (int bit in order)
                {
                    if ((rel.unlockedMask & bit) == 0)
                    {
                        rel.unlockedMask |= bit;
                        unlockedLabel = Loc.Get("game.people.unlock_bit." + BitIndexOf(bit));
                        break;
                    }
                }
            }

            // 8. บันทึก Long-Term Memory และคิวผลสะท้อนระยะยาวแบบทำงานหลังบ้านเป็นหลัก
            RecordMemory(state, rel, "talk", topic.Id, subParam, tone, style, mentionId, mentionSlant, reaction,
                Math.Abs(reaction) >= 20 || topic.IsDeep || mentionId >= 0,
                "game.soc.mem.talk", "s:" + s.id, fullTopicLabel);

            if (reaction >= 22)
            {
                QueueConsequence(state, s.id, s.id, turn + 2 + (int)(Hash(state.seed, turn, s.id) % 3u),
                    "silent_reflect", topic.Id, subParam, +2, +2, +1, -3, +3, isSilent: true);
                if (topic.IsDeep || topic.IsSpecific || rel.talkCount % 3 == 0)
                    QueueConsequence(state, s.id, s.id, turn + 8 + (int)(Hash(state.seed ^ 0x77, turn, s.id) % 14u),
                        "talk_callback", topic.Id, subParam, +3, +3, +2, -4, +4, isSilent: false);
            }
            else if (reaction <= -14)
            {
                int grudgeDelay = isGrudge ? 2 : 4;
                int extraPain = isGrudge ? 9 : 5;
                QueueConsequence(state, s.id, s.id, turn + grudgeDelay, "grudge_flare", topic.Id, subParam, -2, -3, -2, extraPain, -5, isSilent: true);
            }

            RefreshNpcSituation(state, s, rel, forceRoll: Math.Abs(dPain) >= 12 || (relief > 0 && RecoveredFromSituation(rel)));
            SyncRelationExtremesAndStatuses(state, s, rel);

            // เชื่อม Clique Ecosystem: แรงกระเพื่อมระดับแก๊ง + รักษาสถานะ Upkeep + แรงชักจูงเปลี่ยนกลุ่มจากผู้เล่น
            CliqueSystem.ApplyCliqueRipple(state, s, reaction, dClose, dTrust);
            CliqueSystem.TouchPlayerCliqueInteraction(state, s, reaction >= 10 ? 5 : reaction < 0 ? -4 : 2);
            CliqueSystem.RecordPlayerGroupNudge(state, rel, topic, reaction);

            // แจ้งการเปลี่ยนสถานะเฉพาะเมื่อเปลี่ยนจากสถานะที่เคยรู้จักกันแล้วจริง ๆ
            string statusNote = wasUnknown
                ? ""
                : BuildStatusTransitionNote(oldCloseId, rel.closeStatus, oldTrustId, rel.trustStatus, oldRespectId, rel.respectStatus);

            if (wasUnknown)
                TurnEngine.AddFeed(state, "Users", "game.feed.met_student", "s:" + s.id, "r:" + Math.Max(0, s.room));
            PeopleSystem.AddNpcLog(rel, new FeedEntry
            {
                week = state.clock.week, day = state.clock.day, icon = "Chat",
                key = "game.soc.log.talk_topic", args = new[] { "s:" + s.id, fullTopicLabel },
            });

            // ครั้งแรกที่คุยใช้ข้อความทักทาย เว้นแต่คุยแย่จนบรรยากาศพัง
            string replyKey = wasUnknown && reaction >= -8 ? "game.soc.talk.res.first"
                : reaction >= 22 ? "game.soc.talk.res.great"
                : reaction >= 6 ? "game.soc.talk.res.good"
                : reaction >= -8 ? "game.soc.talk.res.mixed"
                : "game.soc.talk.res.bad";
            string reply = Loc.Format(replyKey, nick, fullTopicLabel) + mentionNote;

            // ความรักในวัยเรียน: หัวข้อสายหัวใจใช้คำตอบเฉพาะตามบุคลิกรัก · แถบกล่าวถึงเพื่อนพาคำชมลอยไปถึงหูคนที่ชอบ
            var heartHook = RomanceSystem.OnTalk(state, s, rel, topic, tone, style, mentionId, mentionSlant, reaction);
            if (!string.IsNullOrEmpty(heartHook.Replace)) reply = heartHook.Replace + mentionNote;
            reply += heartHook.Append;
            reply += ActivityMemorySystem.TalkCallback(state, s, rel, topic, reaction, turn);

            // Long-Term Memory ทำงานหลังบ้านเป็นหลัก ไม่ส่งข้อความกรอบระบบขึ้นหน้าจอ
            // ผลดีเมื่อปฏิกิริยาไม่ติดลบและความสัมพันธ์รวมไม่ลดลง (คุมสีผลลัพธ์บนการ์ดคน)
            bool goodOutcome = reaction >= 0 && dClose + dTrust + dRespect >= 0;
            return new TalkOutcome(goodOutcome, true, reply, "", statusNote, unlockedLabel,
                ep.TalkEnergy, ep.TalkFatigue, dClose, dTrust, dRespect, rel.npcPain - painBefore, rel.npcHappiness - happinessBefore,
                hapApplied, repApplied, topicAff, true, rel.npcStress - stressBefore);
        }

        /// <summary>
        /// Long-Term Memory ทำงานเงียบหลังบ้าน: หยิบความทรงจำเก่าข้ามสัปดาห์/เดือนมาเสริมแรงหรือสร้างความระแวงอย่างเป็นธรรมชาติ
        /// </summary>
        static void ApplySilentLongTermMemoryResonance(
            GameState state, Student s, Relation rel, string curTopicId, int turn,
            bool isGrudge, bool isForgiving,
            ref int reaction, ref int dClose, ref int dTrust, ref int dPain, ref int dHap)
        {
            if (rel?.memories == null || rel.memories.Count == 0) return;

            // 1. ผลสะสมระยะยาวจากความทรงจำทั้งหมด (Mood Memory Footprint)
            int warmCount = 0, scarCount = 0;
            for (int i = 0; i < rel.memories.Count; i++)
            {
                var m = rel.memories[i];
                if (m.sentiment >= 18) warmCount++;
                else if (m.sentiment <= -14) scarCount++;
            }
            if (warmCount >= 3) { reaction += 5; dTrust += 1; }
            if (scarCount >= 2)
            {
                int penalty = isGrudge ? 9 : isForgiving ? 2 : 5;
                reaction -= penalty;
                dTrust -= isGrudge ? 2 : 1;
            }

            // 2. การรื้อฟื้นความทรงจำเฉพาะเรื่องหลังผ่านไปหลายสัปดาห์ (เงียบหลังบ้าน)
            // ความทรงจำกิจกรรมที่มีแท็ก เก็บไว้ให้ NPC หยิบมาเล่าเป็นคำพูด (ActivityMemorySystem.TalkCallback)
            var old = rel.memories.FirstOrDefault(m => !m.recalled && turn - m.turn >= 4 && string.IsNullOrEmpty(m.memoryTag)
                && (m.kind == "talk" || m.kind == "event" || m.kind == "activity"));
            if (old == null) return;
            old.recalled = true;
            state.social.totalEchoesTriggered++;

            if (old.sentiment >= 12)
            {
                reaction += 7;
                dClose += 2;
                dTrust += 2;
                dHap += 4;
                dPain -= 4;
            }
            else if (old.sentiment <= -12)
            {
                reaction -= isGrudge ? 10 : 5;
                dPain += isGrudge ? 6 : 2;
            }
        }

        public static string FormatTopicWithSub(SocialCatalog.TalkTopic topic, string subParam)
        {
            if (topic == null) return "";
            string baseLabel = topic.Label();
            if (topic.IsSpecific && !string.IsNullOrEmpty(subParam))
            {
                string subLabel = SocialCatalog.SubOptionLabel(topic.SubKind, subParam);
                return baseLabel.Replace("...", "") + " (" + subLabel + ")";
            }
            return baseLabel;
        }

        // ================= อัลกอริทึม 2: ยืมเงินเพื่อน & คืนเงินเพื่อน =================

        public static LoanRecord ActiveLoanWith(GameState state, int studentId)
        {
            var soc = Ensure(state);
            return soc.loans.FirstOrDefault(l => l.lenderId == studentId && !l.repaid);
        }

        public static LoanEvaluation EvaluateLoanRequest(GameState state, Student s, int requestedAmount)
        {
            var soc = Ensure(state);
            if (requestedAmount <= 0) return new LoanEvaluation("refuse", 0, 0, "game.soc.loan.err_zero");
            if (ActiveLoanWith(state, s.id) != null)
                return new LoanEvaluation("refuse", 0, 0, "game.soc.loan.err_existing");

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            if (!rel.known) return new LoanEvaluation("refuse", 0, 0, "game.soc.loan.refuse_stranger");
            if (HostilitySystem.IsHostileRefusing(rel)) return new LoanEvaluation("refuse", 0, 0, "game.hos.block.too_hostile");

            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            // วงเงินที่เพื่อนพอมีติดตัวตามฐานะ (1..5)
            int[] capByWealth = { 0, 40, 100, 250, 650, 1600 };
            int maxCap = capByWealth[Clamp(s.wealth, 1, 5)];
            if (rel.situationId == "short_money") maxCap = Math.Max(15, maxCap / 3);
            if (traits.Contains("thrifty")) maxCap = maxCap * 70 / 100;
            if (traits.Contains("big_spender")) maxCap = maxCap * 85 / 100;

            // คะแนนความเต็มใจ (0..100)
            int will = (rel.trust * 55 + rel.close * 30 + rel.respect * 15) / 100;
            if (traits.Contains("selfless") || traits.Contains("kind") || traits.Contains("loyal_bro")) will += 16;
            if (traits.Contains("selfish") || traits.Contains("sly")) will -= 22;
            if (rel.npcPain >= 55 || rel.situationId == "hurt_by_player") will -= 28;
            if (rel.situationId == "proud_moment") will += 10;
            if (rel.defaultedLoans > 0) will -= 45;
            if (soc.totalDefaultedLoans > 0) will -= soc.totalDefaultedLoans * 12;
            if (rel.repaidLoans > 0) will += Math.Min(20, rel.repaidLoans * 10);

            if (will < 28 || maxCap < 10)
                return new LoanEvaluation("refuse", 0, maxCap, rel.situationId == "short_money" ? "game.soc.loan.refuse_broke" : "game.soc.loan.refuse_trust");

            // วงเงินที่เพื่อนยอมปล่อยจริงตามความเชื่อใจ
            int willingLimit = Math.Max(10, (maxCap * Clamp(will, 20, 100)) / 100);
            willingLimit = (willingLimit / 5) * 5; // ปัดเป็นหลัก 5 บาทให้อ่านสวย
            if (willingLimit < 10) willingLimit = 10;

            if (requestedAmount <= willingLimit)
                return new LoanEvaluation("full", requestedAmount, willingLimit, "game.soc.loan.ok_full");

            // ถ้าขอมากเกินวงเงินที่ยอม แต่ยังอยู่ในเกณฑ์พอคุยได้ (ไม่เกิน 4 เท่า) -> ต่อรองให้จำนวนน้อยกว่า!
            if (requestedAmount <= willingLimit * 4 && willingLimit >= 15)
                return new LoanEvaluation("partial", willingLimit, willingLimit, "game.soc.loan.ok_partial");

            return new LoanEvaluation("refuse", 0, willingLimit, "game.soc.loan.refuse_too_much");
        }

        /// <summary>เหตุผลที่เลือกตัวเลือกนี้ในเหตุการณ์ไม่ได้ (null = เลือกได้) เช่น เงินไม่พอคืนหนี้ตอนนี้</summary>
        public static string EventChoiceBlockReason(GameState state, PendingSocialEvent ev, string choiceId)
        {
            if (ev == null) return null;
            if (ev.eventId == "react_debt_confront" && choiceId == "pay_now")
            {
                var loan = ActiveLoanWith(state, ev.primaryStudentId);
                if (loan == null) return null;
                if (state.player.money < loan.amount) return Loc.Format("game.soc.loan.repay_no_money", GameText.Number(loan.amount));
            }
            return null;
        }

        public static PeopleSystem.InteractResult CommitLoan(GameState state, Student s, int requestedAmount, int acceptedAmount, bool refused)
        {
            var soc = Ensure(state);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            string nick = GameText.Nick(s);
            int turn = state.clock.Turn;

            // ขอยืมคนเดิมได้วันละครั้ง กันกดซ้ำแล้วโดนหักความสัมพันธ์ไม่จำกัด
            bool askedToday = rel.lastLoanAskTurn == turn;
            rel.lastLoanAskTurn = turn;
            if (refused || acceptedAmount <= 0)
            {
                if (!askedToday && requestedAmount >= 300 && rel.close < 35)
                {
                    rel.respect = Clamp(rel.respect - 4, 0, 100);
                    rel.close = Clamp(rel.close - 2, 0, 100);
                    SyncRelationExtremesAndStatuses(state, s, rel);
                }
                return new PeopleSystem.InteractResult(false, Loc.Format("game.soc.loan.declined_msg", nick), "", true);
            }

            state.player.money += acceptedAmount;
            var loan = new LoanRecord
            {
                id = soc.nextLoanId++,
                lenderId = s.id,
                amount = acceptedAmount,
                requestedAmount = requestedAmount,
                borrowedTurn = turn,
                dueTurn = turn + 6, // ครบกำหนดคืนใน 2 สัปดาห์ (6 เทิร์น)
            };
            soc.loans.Add(loan);
            rel.lastTalkTurn = turn;
            RecordMemory(state, rel, "loan", "borrow", acceptedAmount.ToString(), 50, 35, -1, 50, 5, true,
                "game.soc.mem.loan", "s:" + s.id, "n:" + acceptedAmount);
            TurnEngine.AddFeed(state, "Coin", "game.soc.feed.borrowed", "s:" + s.id, "n:" + acceptedAmount);
            SyncRelationExtremesAndStatuses(state, s, rel);

            string msgKey = acceptedAmount < requestedAmount ? "game.soc.loan.done_partial" : "game.soc.loan.done_full";
            return new PeopleSystem.InteractResult(true, Loc.Format(msgKey, nick, GameText.Number(acceptedAmount)), "");
        }

        /// <summary>ขอยืมเงินคนนี้วันนี้ได้อีกไหม (null = ได้)</summary>
        public static string LoanAskBlockReason(GameState state, Student s)
        {
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            return rel != null && rel.lastLoanAskTurn == state.clock.Turn
                ? Loc.Format("game.soc.loan.asked_today", GameText.Nick(s)) : null;
        }

        public static PeopleSystem.InteractResult TryRepayLoan(GameState state, Student s)
        {
            var soc = Ensure(state);
            var loan = ActiveLoanWith(state, s.id);
            if (loan == null) return new PeopleSystem.InteractResult(false, "", "");
            if (state.player.money < loan.amount)
                return new PeopleSystem.InteractResult(false, Loc.Format("game.soc.loan.repay_no_money", GameText.Number(loan.amount)), "");

            state.player.money -= loan.amount;
            loan.repaid = true;
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            bool onTime = state.clock.Turn <= loan.dueTurn;

            if (onTime)
            {
                rel.repaidLoans++;
                soc.totalRepaidLoans++;
                rel.trust = Clamp(rel.trust + 10, 0, 100);
                rel.respect = Clamp(rel.respect + 6, 0, 100);
                AddClose(rel, 3);
                rel.npcHappiness = Clamp(rel.npcHappiness + 6, 0, 100);
            }
            else
            {
                rel.trust = Clamp(rel.trust + 4, 0, 100);
                rel.respect = Clamp(rel.respect + 2, 0, 100);
            }

            RecordMemory(state, rel, "repay", "repay", loan.amount.ToString(), 20, 20, -1, 50, onTime ? 25 : 5, true,
                "game.soc.mem.repay", "s:" + s.id, "n:" + loan.amount);
            TurnEngine.AddFeed(state, "Coin", "game.soc.feed.repaid", "s:" + s.id, "n:" + loan.amount);
            SyncRelationExtremesAndStatuses(state, s, rel);
            return new PeopleSystem.InteractResult(true, Loc.Format("game.soc.loan.repay_ok", GameText.Nick(s), GameText.Number(loan.amount)), "");
        }

        // ================= อัลกอริทึม 3: นัดทำกิจกรรมใน/นอกโรงเรียน (สรุปผลหลังกดเทิร์นต่อไป) =================

        public static ScheduledActivity ScheduledActivityWith(GameState state, int studentId)
        {
            var soc = Ensure(state);
            int turn = state.clock?.Turn ?? 0;
            return soc.scheduledActivities.FirstOrDefault(a => a.studentId == studentId && a.scheduledTurn == turn);
        }

        /// <summary>นัดกิจกรรมนอกโรงเรียนไว้แล้วในวันนี้หรือยัง (นัดที่ค้างจากวันก่อนไม่นับ)</summary>
        public static bool HasScheduledOutOfSchoolActivity(GameState state)
            => Ensure(state).scheduledActivities.Any(a => a.isOutOfSchool && a.scheduledTurn == state.clock.Turn);

        /// <summary>
        /// พลังงานที่ใช้ชวนทำกิจกรรม ปรับตามพลังงานที่ใช้คุยกับคนนี้ (ฐาน 5)
        /// สิทธิ์ทักฟรี (TalkEnergy = 0) ไม่ใช่ส่วนลดของกิจกรรม จึงคิดเท่าฐาน
        /// </summary>
        public static int ActivityEnergyCost(EnergyProfile ep, SocialCatalog.ActivityDef act) =>
            Math.Max(3, act.EnergyCost + (ep.TalkEnergy > 0 ? ep.TalkEnergy - 5 : 0));

        /// <summary>พลังงานจริงกับคนนี้ หักส่วนลด "ที่ประจำของคู่เรา" แล้ว (สัปดาห์ละครั้ง)</summary>
        public static int ActivityEnergyCostFor(GameState state, Student s, EnergyProfile ep, SocialCatalog.ActivityDef act) =>
            Math.Max(1, ActivityEnergyCost(ep, act) - Math.Min(2, RomanceSystem.RitualDiscountFor(state, s, act)
                + ActivityMemorySystem.RegularDiscount(PeopleSystem.FindStudentRelation(state, s.id), act)));

        /// <summary>
        /// เหตุผลที่ชวนทำกิจกรรมนี้ไม่ได้ตอนนี้ (null = ชวนได้) ใช้ทั้งในหน้าต่างและตอนกดจริงให้ตรงกัน
        /// ความสนิทต่ำไม่ใช่เงื่อนไขล็อก แค่ทำให้โอกาสตอบรับต่ำลง
        /// </summary>
        public static string ActivityBlockReason(GameState state, Student s, SocialCatalog.ActivityDef act)
        {
            var soc = Ensure(state);
            int turn = state.clock.Turn;
            if (act.IsOutOfSchool && HasScheduledOutOfSchoolActivity(state)) return Loc.Get("game.soc.act.out_already_booked");
            if (IsGraduatedOrInactive(s) && !act.IsOutOfSchool) return Loc.Format("game.soc.act.graduated_in_school", GameText.Nick(s));
            if (act.IsOutOfSchool && turn <= soc.detentionUntilTurn) return Loc.Get("game.soc.act.blocked_detention");
            if (act.IsOutOfSchool && turn <= soc.groundingUntilTurn) return Loc.Get("game.soc.act.blocked_grounding");
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (HostilitySystem.IsHostileRefusing(rel))
                return Loc.Format("game.hos.block.too_hostile", GameText.Nick(s));
            if (!act.IsOutOfSchool && rel != null && rel.lastActivityAskTurn == turn)
                return Loc.Format("game.soc.act.already_today", GameText.Nick(s));
            if (act.Id == "library_chill" && LibrarySystem.Banned(state)) return Loc.Get("game.lib.why.banned");
            string avoid = ActivityMemorySystem.AvoidReason(state, s, rel, act);
            if (avoid != null) return avoid;
            int costE = ActivityEnergyCostFor(state, s, EvaluateTalkEnergy(state, s, rel), act);
            if (state.player.energy < costE) return Loc.Format("game.people.act.no_energy", costE);
            if (act.MoneyCost > 0 && state.player.money < act.MoneyCost) return Loc.Format("game.soc.act.no_money", GameText.Number(act.MoneyCost));
            return null;
        }

        /// <summary>แฮชสตริงที่ให้ค่าเดิมทุกเครื่องทุกครั้ง (string.GetHashCode ไม่รับประกันข้ามแพลตฟอร์ม)</summary>
        static int StableHash(string text)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in text ?? "") h = (h ^ c) * 16777619;
                return h;
            }
        }

        /// <summary>ผลของการเล่นกิจกรรมจริง (ใช้ขึ้นการ์ดผลลัพธ์) · FeedKey = ข้อความเดียวกับฟีด {0} ชื่อเพื่อน {1} ชื่อกิจกรรม</summary>
        public sealed class ActivityOutcome
        {
            public string FeedKey;
            public bool Great;
            public bool Rough;
            public int DeltaNpcHappiness, DeltaNpcStress;
        }

        /// <param name="asDate">ชวนไปกันสองคน (เดต) · ใช้กับกิจกรรมนอกโรงเรียนเท่านั้น (ทางเลือกเสริมของระบบความรัก)</param>
        public static PeopleSystem.InteractResult TryScheduleActivity(GameState state, Student s, string activityId, bool asDate = false) =>
            TryScheduleActivity(state, s, activityId, asDate, out _);

        /// <param name="played">เล่นในโรงเรียนสำเร็จ = ผลที่เกิดทันที · นัดนอกโรงเรียนหรือโดนปฏิเสธ = null</param>
        public static PeopleSystem.InteractResult TryScheduleActivity(GameState state, Student s, string activityId, bool asDate, out ActivityOutcome played) =>
            TryScheduleActivity(state, s, activityId, asDate, out played, false);

        /// <param name="deferInSchoolResolve">true = รับคำชวนและหักพลังงานแล้วรอให้มินิเกมจบก่อนเรียก CompleteDeferredInSchoolActivity</param>
        public static PeopleSystem.InteractResult TryScheduleActivity(GameState state, Student s, string activityId, bool asDate, out ActivityOutcome played, bool deferInSchoolResolve)
        {
            played = null;
            var soc = Ensure(state);
            var act = SocialCatalog.FindActivity(activityId);
            if (state == null || s == null || act == null) return new PeopleSystem.InteractResult(false, "", "");

            int turn = state.clock.Turn;
            asDate = asDate && act.IsOutOfSchool && RomanceSystem.CanAskDate(state, s);

            string block = ActivityBlockReason(state, s, act) ?? (asDate ? RomanceSystem.DateBlockReason(state, s) : null);
            if (block != null) return new PeopleSystem.InteractResult(false, block, "");

            // ปรับพลังงานตามสถานะความสนิท (ที่ประจำของคู่เราใช้พลังงานน้อยลงสัปดาห์ละครั้ง)
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            var ep = EvaluateTalkEnergy(state, s, rel);
            int ritualOff = RomanceSystem.RitualDiscountFor(state, s, act);
            int costE = ActivityEnergyCostFor(state, s, ep, act);

            // ประเมินว่าเพื่อนตอบรับคำชวนหรือไม่ตามสถานะ อารมณ์ สถานการณ์ชีวิต และระยะห้องเรียน
            int acceptChance = 68 + (rel.close - act.MinClose) + (rel.trust - 30) / 3 + CharacterDeepAffinity(state, s) / 2;
            if (!rel.known && act.IsOutOfSchool) acceptChance -= 45;
            if (IsCrossRoom(state, s) && !act.IsOutOfSchool) acceptChance -= 8;
            if (rel.situationId == "hurt_by_player") acceptChance -= 45;
            if (rel.situationId == "exam_crunch" && act.Id != "library_chill") acceptChance -= 20;
            if (rel.situationId == "short_money" && act.MoneyCost >= 80) acceptChance -= 25;
            if (rel.npcPain >= 60 && act.PainHeal >= 8) acceptChance += 18; // ชวนเดินเล่น/คาเฟ่ตอนกำลังเศร้าจะตอบรับง่าย!
            acceptChance += ActivityMemorySystem.AcceptBonus(state, s, rel, act); // กิจกรรมประจำคู่ และชื่อเสียงของผู้เล่นทั้งโรงเรียน
            if (asDate) acceptChance += RomanceSystem.DateAcceptBonus(state, s, act);
            else if (RomanceSystem.IsDating(state, s.id)) acceptChance += 25; // แฟนชวนไปไหนก็ไป

            uint roll = Hash(state.seed ^ 0xA41B, turn, s.id * 31 + StableHash(act.Id)) % 100u;
            state.player.energy -= costE;
            rel.known = true;
            rel.lastTalkTurn = turn;
            if (!act.IsOutOfSchool) rel.lastActivityAskTurn = turn;

            string actName = Loc.Get("game.soc.act." + act.Id);
            string nick = GameText.Nick(s);

            if (roll >= Clamp(acceptChance, 10, 96))
            {
                rel.close = Clamp(rel.close - 1, 0, 100);
                SyncRelationExtremesAndStatuses(state, s, rel);
                // บันทึกลงฟีดทั้งในและนอกโรงเรียน (ผู้ออกแบบสั่ง 2026-12-09)
                TurnEngine.AddFeed(state, "FaceWarn", "game.soc.act.declined", "s:" + s.id, "k:game.soc.act." + act.Id);
                return new PeopleSystem.InteractResult(false, Loc.Format(asDate ? "game.rom.date.declined" : "game.soc.act.declined", nick, actName), "", true);
            }

            if (act.MoneyCost > 0) state.player.money -= act.MoneyCost;
            RomanceSystem.OnActivityScheduled(state, s, act, ritualOff > 0);
            if (!act.IsOutOfSchool)
            {
                if (deferInSchoolResolve)
                {
                    SyncRelationExtremesAndStatuses(state, s, rel);
                    return new PeopleSystem.InteractResult(true, "", "");
                }
                var rng = new Random(unchecked((int)Hash(state.seed ^ 0x41AC, turn, s.id * 31 + StableHash(act.Id) + state.player.energy)));
                played = ResolveActivity(state, s, act, rng);
                CliqueSystem.TouchPlayerCliqueInteraction(state, s, 4);
                return new PeopleSystem.InteractResult(true, "", "");
            }

            soc.scheduledActivities.Add(new ScheduledActivity
            {
                studentId = s.id,
                activityId = act.Id,
                isOutOfSchool = act.IsOutOfSchool,
                scheduledTurn = turn,
                moneyPaid = act.MoneyCost,
                energyPaid = costE,
                isDate = asDate,
            });
            // นัดแล้วบันทึกลงฟีดด้วย ผลจริงขึ้นฟีดอีกครั้งตอนไปเล่นวันถัดไป (ผู้ออกแบบสั่ง 2026-12-09)
            TurnEngine.AddFeed(state, "Calendar", "game.soc.feed.act_booked", "s:" + s.id, "k:game.soc.act." + act.Id);
            // นัดเที่ยวกับเพื่อนแล้ว นับว่าวันนี้ได้เข้าสังคม (ไม่เพิ่มวันที่โดดเดี่ยว)
            state.player.socialActTurn = turn + 1;
            CliqueSystem.TouchPlayerCliqueInteraction(state, s, 4);
            SyncRelationExtremesAndStatuses(state, s, rel);
            return new PeopleSystem.InteractResult(true, Loc.Format(asDate ? "game.rom.date.booked" : "game.soc.act.booked_ok", nick, actName), "");
        }

        static void ResolveScheduledActivities(GameState state, Random rng)
        {
            var soc = Ensure(state);
            if (soc.scheduledActivities.Count == 0) return;

            var toRun = new List<ScheduledActivity>(soc.scheduledActivities);
            soc.scheduledActivities.Clear();

            foreach (var item in toRun)
            {
                if (item.studentId < 0 || item.studentId >= state.world.students.Count) continue;
                var s = state.world.students[item.studentId];
                var act = SocialCatalog.FindActivity(item.activityId);
                if (s == null || act == null) continue;

                ResolveActivity(state, s, act, rng, 0, item.isDate);
            }
        }

        /// <summary>สรุปผลกิจกรรมในโรงเรียนหลังเล่นมินิเกมจบ (หรือกดข้าม)</summary>
        public static ActivityOutcome CompleteDeferredInSchoolActivity(GameState state, Student s, string activityId, Minigames.MinigameResult mg)
        {
            if (state == null || s == null) return null;
            var act = SocialCatalog.FindActivity(activityId);
            if (act == null) return null;
            int turn = state.clock.Turn;
            var rng = new Random(unchecked((int)Hash(state.seed ^ 0x41AC, turn, s.id * 31 + StableHash(act.Id) + state.player.energy)));
            int bonus = mg != null ? mg.RollBonus : 0;
            var played = ResolveActivity(state, s, act, rng, bonus, false, mg);
            CliqueSystem.TouchPlayerCliqueInteraction(state, s, 4);
            return played;
        }

        /// rollBonus: เพื่อนเป็นฝ่ายชวนเอง (คำชวนตอนเริ่มเทิร์น) ผลออกมาดีง่ายกว่า · isDate: ไปกันสองคน (เดต)
        internal static ActivityOutcome ResolveActivity(GameState state, Student s, SocialCatalog.ActivityDef act, Random rng, int rollBonus = 0, bool isDate = false, Minigames.MinigameResult mg = null)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            if (act.Id == "library_chill") PlaceSystem.NoteVisit(state, PlaceCatalog.PlaceLibrary);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";

            int affinity = (act.FavGroups.Contains(grp) ? 15 : 0) + act.FavTraits.Count(traits.Contains) * 12 + CharacterDeepAffinity(state, s) / 2;
            int roll = rng.Next(100) + affinity + rollBonus;

            // กรณีเกมลงแรงค์ / กิจกรรมเดิมพันสูง อาจมีจังหวะแพ้หัวร้อนหรือชนะรวดสุดมัน
            bool great = roll >= 78;
            bool rough = act.HighStakes && roll < 26;
            if (mg != null && mg.Outcome == Minigames.MinigameOutcome.Win) rough = false;

            int dClose = rough ? -2 : act.CloseGain + (great ? 4 : 0);
            int dTrust = rough ? -1 : act.TrustGain + (great ? 3 : 0);
            int dResp = rough ? -1 : act.RespectGain + (great ? 2 : 0);
            int dHap = rough ? -4 : act.HappyGain + (great ? 4 : 0);
            int painHeal = rough ? -5 : act.PainHeal + (great ? 4 : 0);

            if (mg != null && mg.Outcome != Minigames.MinigameOutcome.Skipped)
            {
                dClose += Clamp(mg.ExtraClose, -4, 8);
                dTrust += Clamp(mg.ExtraTrust, -4, 8);
                dResp += Clamp(mg.ExtraRespect, -4, 8);
                dHap += Clamp(mg.ExtraHappy, -4, 8);
            }

            int painBefore = rel.npcPain, happinessBefore = rel.npcHappiness;
            rel.close = Clamp(rel.close + dClose, 0, 100);
            rel.trust = Clamp(rel.trust + dTrust, 0, 100);
            rel.respect = Clamp(rel.respect + dResp, 0, 100);
            rel.npcHappiness = Clamp(rel.npcHappiness + dHap, 0, 100);
            rel.npcPain = Clamp(rel.npcPain - painHeal, 0, 100);
            int stressBefore = rel.npcStress;
            int stressDelta = rough ? 6 : -8;
            rel.npcStress = Clamp(rel.npcStress + stressDelta, 0, 100);
            if (!rough)
            {
                rel.hangoutDays++;
                rel.lastHangoutTurn = state.clock.Turn;
                state.player.hangoutActTurn = state.clock.Turn + 1;
                TurnEngine.AddHappiness(state.player, Math.Max(3, dHap / 2));
                if (painBefore >= 45 && painHeal >= 8) rel.helpedInCrisis = true;
            }
            else
            {
                rel.conflictCount++;
                TurnEngine.AddHappiness(state.player, -2);
            }

            string feedKey = rough ? "game.soc.feed.act_rough"
                : great ? "game.soc.feed.act_great"
                : "game.soc.feed.act_good";
            string actKeyArg = "k:game.soc.act." + act.Id;

            TurnEngine.AddFeed(state, rough ? "FaceWarn" : "Smile", feedKey, "s:" + s.id, actKeyArg);
            PeopleSystem.AddNpcLog(rel, new FeedEntry
            {
                week = state.clock.week, day = state.clock.day,
                icon = rough ? "FaceWarn" : "Smile", key = feedKey,
                args = new[] { "s:" + s.id, actKeyArg },
            });
            // ความทรงจำ สถิติคู่ ชื่อเสียง และผลสะท้อนล่าช้าของกิจกรรม (ครบ 32 กิจกรรม)
            ActivityMemorySystem.OnActivityResolved(state, s, rel, act, great, rough, isDate, painBefore, mg);
            GrowthSystem.RecordActivity(state, s, act.Id);
            PersonalityGrowth.Interaction(state, s.id, "activity", rough ? -1 : 1);
            NpcLifeSystem.ApplyInteraction(state, s, dHap, stressDelta);
            if (!rough && RecoveredFromSituation(rel)) RefreshNpcSituation(state, s, rel, forceRoll: true);

            // เกมเดิมแต่บรรยากาศเปลี่ยนเมื่อมีเคมีหัวใจ · เดตสองต่อสอง · ที่ประจำของคู่เรา
            RomanceSystem.OnActivityResolved(state, s, act, isDate, great, rough);

            SyncRelationExtremesAndStatuses(state, s, rel);
            return new ActivityOutcome
            {
                FeedKey = feedKey, Great = great, Rough = rough,
                DeltaNpcHappiness = rel.npcHappiness - happinessBefore, DeltaNpcStress = rel.npcStress - stressBefore
            };
        }

        // ================= อัลกอริทึม 4: ให้เพื่อนติว (เลือกวิชา + ข้อเสนอค่าตอบแทน) =================

        public static bool CanAskFreeTutor(GameState state, Student s, Relation rel)
        {
            if (rel == null || !rel.known || HostilitySystem.IsHostileRefusing(rel)) return false;
            if (RomanceSystem.PartnerTutorsFree(state, s)) return true; // แฟนติวให้ฟรีแม้วันที่เงินช็อต
            var cSt = EvaluateCloseStatus(state, s, rel);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            return rel.close >= 60 || cSt.Id == "close_friend" || cSt.Id == "best_friend"
                || cSt.Id == "kindred_mind" || cSt.Id == "sworn_friend"
                || (rel.close >= 40 && (traits.Contains("selfless") || traits.Contains("kind")));
        }

        /// <summary>พลังงานที่ใช้ขอให้ติวจริง (เพื่อนถนัดวิชานั้นลดพลังงานการเรียน 1 · ศิษย์เก่าเพิ่มพลังงานหลัก 1)</summary>
        public static void TutorCosts(GameState state, Student s, int subjectIndex, out int mainCost, out int studyCost)
        {
            bool friendApt = StudyPlan.NpcHasAptitude(state, s, subjectIndex);
            studyCost = Math.Max(1, GameCatalog.TutorStudyEnergyCost - (friendApt ? 1 : 0));
            mainCost = GameCatalog.TutorMainEnergyCost + (IsGraduatedOrInactive(s) ? 1 : 0);
        }

        /// <summary>เพื่อนเก่งวิชานี้พอจะติวให้ได้ไหม (ถนัด หรือคะแนนสูงกว่าเรา 4 ขึ้นไป หรือ 55 ขึ้นไป)</summary>
        public static bool FriendCanTutor(GameState state, Student s, int subjectIndex)
        {
            var st = StudyPlan.Ensure(state);
            int fScore = StudyPlan.NpcSubjectScore(state, s, subjectIndex);
            return StudyPlan.NpcHasAptitude(state, s, subjectIndex) || fScore >= st.understanding[subjectIndex] + GameCatalog.TutorMinGap || fScore >= GameCatalog.TutorFriendStrongAt;
        }

        /// <summary>เหตุผลที่ขอให้คนนี้ติวไม่ได้เลย (null = ขอได้) เช่น ยังไม่รู้จัก หรือศิษย์เก่าที่ยังสนิทไม่พอ</summary>
        public static string TutorPersonBlockReason(GameState state, Student s)
        {
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (rel == null || !rel.known) return Loc.Format("game.study.tutor.need_close", GameCatalog.TutorMinClose);
            if (IsGraduatedOrInactive(s) && rel.close < 65) return Loc.Format("game.soc.tutor.graduated_need_close", GameText.Nick(s));
            return null;
        }

        public static PeopleSystem.InteractResult TryTutorWithOffer(GameState state, Student s, int subjectIndex, string offerId)
        {
            Ensure(state);
            if (state == null || s == null || subjectIndex < 0 || subjectIndex >= GameCatalog.Subjects.Length)
                return new PeopleSystem.InteractResult(false, "", "");

            var st = StudyPlan.Ensure(state);
            string cooldown = StudyPlan.TutorCooldownText(state, s.id, subjectIndex);
            if (cooldown != null)
                return new PeopleSystem.InteractResult(false, cooldown, "");

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            if (!rel.known)
                return new PeopleSystem.InteractResult(false, Loc.Format("game.study.tutor.need_close", GameCatalog.TutorMinClose), "");
            if (IsGraduatedOrInactive(s) && rel.close < 65)
                return new PeopleSystem.InteractResult(false, Loc.Format("game.soc.tutor.graduated_need_close", GameText.Nick(s)), "");

            var offer = SocialCatalog.FindTutorOffer(offerId);
            var p = state.player;
            bool friendApt = StudyPlan.NpcHasAptitude(state, s, subjectIndex);
            TutorCosts(state, s, subjectIndex, out int mainCost, out int studyCost);

            if (offer.MoneyCost > 0 && p.money < offer.MoneyCost)
                return new PeopleSystem.InteractResult(false, Loc.Format("game.soc.act.no_money", GameText.Number(offer.MoneyCost)), "");
            if (p.energy < mainCost)
                return new PeopleSystem.InteractResult(false, Loc.Format("game.people.act.no_energy", mainCost), "");
            if (st.studyEnergy < studyCost)
                return new PeopleSystem.InteractResult(false, Loc.Format("game.study.task.no_study_energy", studyCost), "");

            if (!FriendCanTutor(state, s, subjectIndex))
                return new PeopleSystem.InteractResult(false, Loc.Get("game.study.tutor.friend_low"), "");

            // คำนวณว่าเพื่อนรับข้อเสนอติวไหม (รวม Sub-Archetype bias เช่น nerd_helper ยอมติวง่ายกว่า troll_instigator)
            bool freeOk = CanAskFreeTutor(state, s, rel);
            var subProf = CliqueSystem.FindSubProfile(CliqueSystem.EffectiveSubArchetype(state, s));
            int accept = 40 + rel.close / 2 + rel.trust / 3 + offer.AcceptBonus + subProf.TutorBias;
            if (offer.Id == "none" && !freeOk) accept -= 35;
            if (offer.Id == "favor_iou" && rel.trust < 35) accept -= 25;
            if (rel.situationId == "hurt_by_player") accept -= 40;
            if (rel.situationId == "exam_crunch") accept -= 12;

            uint roll = Hash(state.seed ^ 0x4512, state.clock.Turn, s.id * 11 + subjectIndex) % 100u;
            if (roll >= Clamp(accept, 10, 98))
            {
                p.energy -= 2;
                return new PeopleSystem.InteractResult(false, Loc.Format("game.soc.tutor.declined", GameText.Nick(s)), "", true);
            }

            if (offer.MoneyCost > 0) p.money -= offer.MoneyCost;
            p.energy -= mainCost;
            st.studyEnergySpent += studyCost;
            StudyPlan.RefreshStudyEnergy(state);

            int turn = state.clock.Turn;
            p.studyActTurn = turn + 1;
            st.tutorBuffWeek[subjectIndex] = state.clock.week;
            st.aptTutorCount[subjectIndex]++;
            int masteryGain = StudyPlan.FriendTutorGain(state, s, subjectIndex) + offer.MasteryBonus;
            StudyPlan.AddSubjectScore(state, subjectIndex, masteryGain);
            StudyPlan.CheckClearTeacherDoubt(state, subjectIndex);
            StudyPlan.CheckAptitudeProgress(state, subjectIndex);

            StudyPlan.MarkFriendTutored(state, rel, subjectIndex);
            rel.lastTalkTurn = turn;
            rel.tutorSessions++;
            AddClose(rel, offer.CloseBonus);
            rel.trust = Clamp(rel.trust + offer.TrustBonus, 0, 100);
            rel.respect = Clamp(rel.respect + 3, 0, 100);
            if (offer.Id == "favor_iou")
            {
                rel.hasFavorOwed = true;
                QueueConsequence(state, s.id, s.id, turn + 5, "favor_return", GameCatalog.Subjects[subjectIndex], "", +2, +3, +2, 0, +4, isSilent: false);
            }

            string subjId = GameCatalog.Subjects[subjectIndex];
            RecordMemory(state, rel, "tutor", subjId, offer.Id, 30, 30, -1, 50, 18, true,
                "game.soc.mem.tutor", "s:" + s.id, "k:game.subject." + subjId);
            TurnEngine.AddFeed(state, "Book", "game.feed.task.tutored", "s:" + s.id, "k:game.subject." + subjId, "n:" + masteryGain);
            RomanceSystem.OnTutor(state, s, offer.Id, subjectIndex); // เลี้ยงขนม/ข้าวตอนติวสองต่อสอง = เดตหน้าสมุดเรียน
            SyncRelationExtremesAndStatuses(state, s, rel);

            string okKey = offer.Id == "none" && freeOk ? "game.soc.tutor.ok_free" : "game.soc.tutor.ok_offer";
            return new PeopleSystem.InteractResult(true, Loc.Format(okKey, GameText.Nick(s), StudyPlan.SubjectName(subjId), masteryGain), "");
        }

        // ================= อัลกอริทึม 5: ให้ของเพื่อน (โครง Inventory พร้อมรองรับไอเทมในอนาคต) =================

        public static PeopleSystem.InteractResult TryGiveGift(GameState state, Student s, string itemId)
        {
            var soc = Ensure(state);
            var stack = soc.inventory.FirstOrDefault(x => x.itemId == itemId && x.count > 0);
            if (stack == null) return new PeopleSystem.InteractResult(false, Loc.Get("game.soc.gift.empty_err"), "");
            var def = SocialCatalog.Items.FirstOrDefault(i => i.Id == itemId);
            if (def == null) return new PeopleSystem.InteractResult(false, Loc.Get("game.soc.gift.empty_err"), "");

            stack.count--;
            if (stack.count <= 0) soc.inventory.Remove(stack);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            EnsureNpcMind(state, s, rel);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            bool loved = def.LikedTraits.Any(traits.Contains);

            rel.known = true;
            rel.giftsGiven++;
            AddClose(rel, (loved ? 10 : 5));
            rel.trust = Clamp(rel.trust + (loved ? 6 : 3), 0, 100);
            rel.npcHappiness = Clamp(rel.npcHappiness + (loved ? 12 : 6), 0, 100);
            rel.npcPain = Clamp(rel.npcPain - (loved ? 8 : 3), 0, 100);
            RecordMemory(state, rel, "gift", itemId, "", 20, 20, -1, 50, loved ? 28 : 14, true,
                "game.soc.mem.gift", "s:" + s.id, itemId);
            SyncRelationExtremesAndStatuses(state, s, rel);
            return new PeopleSystem.InteractResult(true, Loc.Format("game.soc.gift.ok", GameText.Nick(s)), "");
        }

        // ================= ระบบความทรงจำและคิวผลสะท้อนระยะยาว (Long Consequences) =================

        public static void RecordMemory(
            GameState state, Relation rel, string kind, string topicId, string subParam,
            int tone, int style, int mentionId, int mentionSlant, int sentiment, bool longImpact,
            string summaryKey, params string[] summaryArgs)
        {
            var soc = Ensure(state);
            if (rel != null) PersonalityGrowth.Interaction(state, rel.student, kind, sentiment);
            AddMemory(state, rel, new SocialMemory
            {
                id = soc.nextMemoryId++,
                week = state.clock.week,
                day = state.clock.day,
                turn = state.clock.Turn,
                kind = kind,
                topicId = topicId ?? "",
                subParam = subParam ?? "",
                tone = tone,
                style = style,
                mentionId = mentionId,
                mentionSlant = mentionSlant,
                sentiment = sentiment,
                longImpact = longImpact,
                summaryKey = summaryKey ?? "",
                summaryArgs = summaryArgs ?? Array.Empty<string>(),
            });
        }

        /// <summary>
        /// เพิ่มความทรงจำแล้วตัดคิวให้เหลือ 24 รายการ ตามลำดับ: ทั่วไปที่เก่าสุด → ฝังใจที่เคยถูกรื้อฟื้นแล้ว → ฝังใจที่เก่าสุด
        /// ระดับ 3 (ไม่มีวันลืม) ไม่ถูกลบ แต่เก็บได้ไม่เกิน 6 ต่อคน เกินแล้วอันเก่าสุดลดเป็นฝังใจ
        /// </summary>
        public static void AddMemory(GameState state, Relation rel, SocialMemory mem)
        {
            var soc = Ensure(state);
            if (rel.memories == null) rel.memories = new List<SocialMemory>();
            rel.memories.Add(mem);
            soc.totalMemoriesCreated++;

            int pinned = 0;
            foreach (var m in rel.memories) if (ActivityMemorySystem.Intensity(m) >= 3) pinned++;
            for (int i = 0; i < rel.memories.Count && pinned > ActivityMemorySystem.MaxPinned; i++)
                if (ActivityMemorySystem.Intensity(rel.memories[i]) >= 3) { rel.memories[i].intensity = 2; pinned--; }

            while (rel.memories.Count > 24)
            {
                int drop = rel.memories.FindIndex(m => ActivityMemorySystem.Intensity(m) <= 1);
                if (drop < 0) drop = rel.memories.FindIndex(m => ActivityMemorySystem.Intensity(m) == 2 && m.recalled);
                if (drop < 0) drop = rel.memories.FindIndex(m => ActivityMemorySystem.Intensity(m) == 2);
                if (drop < 0) break;
                YearbookSystem.Archive(state, rel, rel.memories[drop]);
                rel.memories.RemoveAt(drop);
            }
        }

        public static void QueueConsequence(
            GameState state, int sourceId, int targetId, int triggerTurn, string kind,
            string topicId, string subParam, int dc, int dt, int dr, int dp, int dh, bool isSilent)
        {
            var soc = Ensure(state);
            soc.delayedQueue.Add(new DelayedConsequence
            {
                id = soc.nextConsequenceId++,
                sourceStudentId = sourceId,
                targetStudentId = targetId,
                createdTurn = state.clock.Turn,
                triggerTurn = triggerTurn,
                kind = kind,
                topicId = topicId ?? "",
                subParam = subParam ?? "",
                deltaClose = dc,
                deltaTrust = dt,
                deltaRespect = dr,
                deltaPain = dp,
                deltaHappiness = dh,
                isSilent = isSilent,
            });
        }

        // ================= ประมวลผลรายเทิร์น + 5 เหตุการณ์สุ่มหลังกดปุ่ม "ต่อไป" =================

        public static void OnTurnAdvance(GameState state, Random rng)
        {
            var soc = Ensure(state);
            if (state?.clock == null || state.world?.students == null) return;
            int turn = state.clock.Turn;

            // 0. การ์ดของเทิร์นก่อนที่ยังไม่ได้ตอบถือว่าผ่านไปแล้ว เรื่องที่เหตุยังอยู่จะกลับมาเอง
            soc.pendingEvent.active = false;
            soc.eventQueue.Clear();

            // 1. สรุปผลกิจกรรมในโรงเรียนและนอกโรงเรียนที่นัดไว้เมื่อวาน
            ResolveScheduledActivities(state, rng);

            // 2. อัปเดตจิตใจ สถานการณ์ชีวิต ความห่างเหินตามธรรมชาติ และสถานะของ NPC ที่รู้จัก
            if (state.relations != null)
            {
                int fadeExtra = TurnEngine.EvaluateEffects(state).RelationFadeExtra; // ความนิยมต่ำ เพื่อนห่างเร็วขึ้น
                foreach (var rel in state.relations)
                {
                    if (rel == null || rel.student < 0 || rel.student >= state.world.students.Count || !rel.known) continue;
                    var s = state.world.students[rel.student];
                    if (s == null) continue;
                    EnsureNpcMind(state, s, rel);
                    // จิตใจค่อย ๆ เคลื่อนเข้าสมดุลธรรมชาติ + สุ่มผันผวนชีวิตจริง
                    int drift = rng.Next(11) - 5;
                    rel.npcHappiness = Clamp(rel.npcHappiness + drift + (rel.npcHappiness < 50 ? 2 : -1), 10, 98);
                    rel.npcPain = Clamp(rel.npcPain - (rel.npcPain > 15 ? 3 : 0), 0, 100);
                    rel.npcStress = Clamp(rel.npcStress + (rng.Next(9) - 4), 5, 95);
                    ApplyNaturalRelationshipDecay(state, s, rel, turn, fadeExtra);
                    RefreshNpcSituation(state, s, rel, forceRoll: false);
                    SyncRelationExtremesAndStatuses(state, s, rel);
                }
            }

            // 2b. NPC ที่เคยทักหรือแวะมาหาเองทันที เปลี่ยนเป็นการ์ดคำชวนให้ผู้เล่นตอบ (NpcInviteSystem ท้ายเทิร์น · 2026-12-02)

            // 2c. ชีวิต NPC ทั้งโรงเรียน: แก๊งและความสัมพันธ์ทุกห้อง เป้าหมายส่วนตัว อารมณ์ ปัญหา และจุดยืน
            NpcLifeSystem.EnsureWholeSchool(state);
            var npcRooms = ActiveNpcRooms(state);
            CliqueSystem.OnTurnAdvance(state, rng, npcRooms);
            NpcGoalSystem.OnTurnAdvance(state, npcRooms);
            NpcLifeSystem.AdvancePrepared(state);

            // 3. ตรวจกำหนดชำระหนี้ที่ยืมเพื่อน + ตรวจคำสัญญาเจรจา/แรงกดดันสายวิชาการ
            ProcessLoanDeadlines(state, turn);
            ProcessPromisesAndAcademicPressure(state, turn, rng);

            // 4. ปล่อยผลสะท้อนระยะยาวที่ถึงเวลาทำงาน (ทั้งแบบเงียบและแบบเปิดเผย)
            ProcessDelayedConsequences(state, turn);

            // 4b. ความรักในวัยเรียน: คลื่นอารมณ์ระหว่างคบ อกหัก ความรักของ NPC และฉากหัวใจ
            RomanceSystem.OnTurnAdvance(state, rng);

            // 4c. ระบบความเกลียดชัง ซึมเศร้า NPC สายบูลลี่ และ Bad Endings
            npcRooms.TryGetValue(state.world.playerRoom, out var classmates);
            HostilitySystem.OnTurnAdvance(state, rng, classmates ?? new List<Student>());

            // 5. รวบรวมเหตุการณ์หลังกดเทิร์นต่อไปเข้าคิวทุกเรื่องที่มีเหตุ (ไม่จำกัดจำนวน ห้ามซ้ำโดยไม่มีเหตุผล)
            RollPostTurnEvents(state, rng);

            // 6. คำชวนจาก NPC ตอนเริ่มเทิร์น (ไม่จำกัดจำนวน คนที่มีการ์ดเหตุการณ์แล้วไม่มาชวนซ้ำ)
            NpcInviteSystem.Generate(state, rng);
        }

        /// <summary>
        /// ความห่างเหินตามธรรมชาติ (Relationship Decay):
        /// - เพื่อนห้องเดียวกันเริ่มจางช้ากว่า (พ้น 4 สัปดาห์แล้วยังไม่คุยเลย ค่อย ๆ ลดทีละ -1)
        /// - เพื่อนต่างห้องลดเร็วกว่า (พ้น 3 สัปดาห์ ลดทีละ -2 ยกเว้นสายรักเพื่อน loyal_bro ลด -1)
        /// - เพื่อนตาย (sworn_friend) และคนรักพวกพ้องมีพื้นขั้นต่ำ ไม่ร่วงกลับไปเป็นคนแปลกหน้า
        /// </summary>
        public static void ApplyNaturalRelationshipDecay(GameState state, Student s, Relation rel, int turn, int popularityExtra = 0)
        {
            if (state == null || s == null || rel == null || !rel.known) return;
            int lastContact = Math.Max(rel.lastTalkTurn, rel.lastHangoutTurn);
            if (lastContact < 0) return;

            int idle = turn - lastContact;
            bool grad = IsGraduatedOrInactive(s);
            bool cross = !grad && IsCrossRoom(state, s);
            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));

            int drop = 0;
            if (grad)
            {
                if (idle > 9 && (idle - 9) % 5 == 0) drop = 1;
            }
            else if (cross)
            {
                if (idle > 9 && (idle - 9) % 4 == 0) drop = traits.Contains("loyal_bro") ? 1 : 2;
            }
            else
            {
                if (idle > 12 && (idle - 12) % 6 == 0) drop = 1;
            }
            if (drop <= 0) return;
            drop += Math.Max(0, popularityExtra);

            int floor = (rel.closeStatus == "sworn_friend" || (rel.helpedInCrisis && rel.peakClose >= 85)) ? 68
                : (traits.Contains("loyal_bro") && rel.peakClose >= 70) ? 52
                : rel.peakClose >= 68 ? 40
                : 18;

            if (rel.close <= floor) return;
            int prev = rel.close;
            rel.close = Math.Max(floor, rel.close - drop);

            if (prev >= 48 && rel.close < 48 && rel.peakClose >= 68
                && (rel.memories == null || !rel.memories.Any(m => m.kind == "drift")))
            {
                RecordMemory(state, rel, "drift", "drifted_apart", "", 40, 40, -1, 50, -8, true,
                    "game.soc.feed.drifted_apart", "s:" + s.id);
                TurnEngine.AddFeed(state, "Users", "game.soc.feed.drifted_apart", "s:" + s.id);
            }
        }

        /// <summary>
        /// NPC Initiative: เพื่อนที่สนิทแล้วเป็นฝ่ายแวะมาทักจากต่างห้อง ท้าวัดคะแนนอย่างสมศักดิ์ศรี หรือรุ่นพี่ที่จบแล้วทักแชทมาหา
        /// </summary>
        static void ProcessProactiveNpcPings(GameState state, int turn, Random rng)
        {
            var soc = Ensure(state);
            if (state?.relations == null || turn - soc.lastNpcPingTurn < 3) return;
            if (rng.Next(100) >= 42) return;

            int myId = state.player.studentId;
            // 1. เพื่อนสนิทต่างห้องแวะมาทักช่วงพัก
            var crossFriend = state.relations
                .Where(r => r != null && r.known && r.student >= 0 && r.student != myId && r.student < state.world.students.Count
                    && r.close >= 58 && !r.hadRift
                    && IsCrossRoom(state, state.world.students[r.student])
                    && turn - Math.Max(r.lastTalkTurn, r.lastHangoutTurn) >= 5)
                .OrderByDescending(r => r.close)
                .FirstOrDefault();

            if (crossFriend != null)
            {
                var fs = state.world.students[crossFriend.student];
                soc.lastNpcPingTurn = turn;
                crossFriend.lastTalkTurn = turn;
                AddClose(crossFriend, 2);
                crossFriend.npcHappiness = Clamp(crossFriend.npcHappiness + 5, 0, 100);
                TurnEngine.AddHappiness(state.player, 3);
                soc.socialIsolationStreak = 0;
                TurnEngine.AddFeed(state, "Smile", "game.soc.feed.ping_visit", "s:" + fs.id);
                SyncRelationExtremesAndStatuses(state, fs, crossFriend);
                return;
            }

            // 2. เพื่อนร่วมห้องที่คะแนนสูสีเข้ามาท้าวัดคะแนน/แลกทริคโจทย์ยาก (ปูทางสู่ worthy_rival)
            var rivalPeer = state.relations
                .Where(r =>
                {
                    if (r == null || !r.known || r.student < 0 || r.student == myId || r.student >= state.world.students.Count || r.close < 38 || r.hadRift)
                        return false;
                    var rs = state.world.students[r.student];
                    if (rs == null || rs.room != state.world.playerRoom || Math.Abs(rs.study - state.player.study) > 12) return false;
                    var tr = PeopleSystem.EffectiveTraitsOf(state, rs);
                    return tr.Contains("competitive") || rs.study >= 68;
                })
                .OrderBy(_ => rng.Next())
                .FirstOrDefault();

            if (rivalPeer != null && rng.Next(100) < 55)
            {
                var rs = state.world.students[rivalPeer.student];
                soc.lastNpcPingTurn = turn;
                rivalPeer.lastTalkTurn = turn;
                rivalPeer.rivalSpars++;
                rivalPeer.respect = Clamp(rivalPeer.respect + 4, 0, 100);
                AddClose(rivalPeer, 1);
                StudyPlan.AddStudy(state, 1);
                TurnEngine.AddFeed(state, "Book", "game.soc.feed.ping_rival_spar", "s:" + rs.id);
                SyncRelationExtremesAndStatuses(state, rs, rivalPeer);
                return;
            }

            // 3. รุ่นพี่ ม.6 ที่เรียนจบไปแล้วและสนิทกัน ทักแชทมาถามไถ่และให้กำลังใจ
            var alumni = state.relations
                .Where(r => r != null && r.known && r.student >= 0 && r.student != myId && r.student < state.world.students.Count
                    && r.close >= 55 && IsGraduatedOrInactive(state.world.students[r.student])
                    && turn - r.lastTalkTurn >= 8)
                .OrderByDescending(r => r.close + r.respect)
                .FirstOrDefault();

            if (alumni != null)
            {
                var als = state.world.students[alumni.student];
                soc.lastNpcPingTurn = turn;
                alumni.lastTalkTurn = turn;
                alumni.respect = Clamp(alumni.respect + 3, 0, 100);
                TurnEngine.AddHappiness(state.player, 2);
                TurnEngine.AddFeed(state, "Chat", "game.soc.feed.ping_alumni", "s:" + als.id);
                SyncRelationExtremesAndStatuses(state, als, alumni);
            }
        }

        /// <summary>
        /// Complex New-Year NPC Relationships: ทำงานทันทีหลังเลื่อนชั้นและจัดห้องเรียนใหม่ทั้ง 600 คน
        /// - เพื่อนสนิทที่ได้อยู่ห้องเดิมด้วยกัน -> ดีใจ, ความสนิท/ความสุขพุ่ง, บันทึกความทรงจำ reunion
        /// - เพื่อนสนิทที่ต้องแยกห้อง (เช่น แยกสาย ม.4 หรือคะแนนห่าง) -> ใจหาย, ความเหงา, คิวผลสะท้อนระยะยาว
        /// - คู่ขัดแย้งที่ต้องมาอยู่ห้องเดียวกันอีก -> ตึงเครียดตั้งแต่เปิดเทอม
        /// - NPC ในรุ่นปรับวงเพื่อนสนิท (s.friend) ข้ามปีตามห้องใหม่และนิสัย loyal_bro
        /// - อำลารุ่นพี่ ม.6 ที่เพิ่งเรียนจบ
        /// </summary>
        public static void OnNewAcademicYear(
            GameState state, int fromGrade, int toGrade, int oldRoomId,
            HashSet<int> oldClassmateIds, Dictionary<int, int> oldRoomNumByStudent,
            List<int> graduatingSeniorIds, Random rng)
        {
            if (state?.world?.students == null || state.player == null) return;
            var soc = Ensure(state);
            int turn = state.clock?.Turn ?? 0;
            int myRoomId = state.world.playerRoom;
            int myId = state.player.studentId;
            int reunionCount = 0, splitCount = 0, rivalCount = 0;
            int hapBonusTotal = 0;

            if (state.relations != null)
            {
                foreach (var rel in state.relations)
                {
                    if (rel == null || !rel.known || rel.student < 0 || rel.student >= state.world.students.Count) continue;
                    var s = state.world.students[rel.student];
                    if (s == null || s.id == myId) continue;
                    if (rel.lastTalkTurn < 0) rel.lastTalkTurn = turn;

                    // 1. รุ่นพี่ ม.6 ที่รู้จักเรียนจบออกไป
                    if (graduatingSeniorIds != null && graduatingSeniorIds.Contains(s.id) && rel.close >= 30)
                    {
                        RecordMemory(state, rel, "event", "new_year_grad", "", 50, 30, -1, 50, 18, true,
                            "game.soc.mem.ny_grad", "s:" + s.id);
                        TurnEngine.AddFeed(state, "GraduationCap", "game.soc.feed.ny_senior_grad", "s:" + s.id);
                        continue;
                    }

                    if (s.grade != toGrade) continue;
                    bool wasOldMate = oldClassmateIds != null && oldClassmateIds.Contains(s.id);
                    bool nowSameRoom = s.room == myRoomId;

                    if (wasOldMate && nowSameRoom)
                    {
                        if (rel.hadRift || rel.hadBrokenTrust || rel.close < 20)
                        {
                            // คู่ขัดแย้งดันได้อยู่ห้องเดียวกันอีกปี!
                            rel.npcStress = Clamp(rel.npcStress + 12, 0, 100);
                            rel.npcPain = Clamp(rel.npcPain + 8, 0, 100);
                            rel.situationId = "hurt_by_player";
                            if (rivalCount < 2)
                            {
                                TurnEngine.AddFeed(state, "FaceWarn", "game.soc.feed.ny_rival_same", "s:" + s.id);
                                rivalCount++;
                            }
                        }
                        else if (rel.close >= 38)
                        {
                            // เพื่อนสนิทได้อยู่ห้องเดียวกันต่อ!
                            AddClose(rel, 4);
                            rel.trust = Clamp(rel.trust + 3, 0, 100);
                            rel.npcHappiness = Clamp(rel.npcHappiness + 10, 0, 100);
                            hapBonusTotal = Math.Min(8, hapBonusTotal + 2);
                            RecordMemory(state, rel, "event", "new_year_reunion", "", 75, 45, -1, 50, 26, true,
                                "game.soc.mem.ny_reunion", "s:" + s.id, "r:" + myRoomId);
                            if (reunionCount < 2)
                            {
                                TurnEngine.AddFeed(state, "Smile", "game.soc.feed.ny_reunion", "s:" + s.id, "r:" + myRoomId);
                                reunionCount++;
                            }
                        }
                    }
                    else if (wasOldMate && !nowSameRoom && rel.close >= 45)
                    {
                        // เพื่อนสนิทแยกห้องกัน (ต้องพยายามทักหาไม่งั้นอาจห่างเหิน!)
                        rel.npcPain = Clamp(rel.npcPain + 6, 0, 100);
                        rel.situationId = "feeling_lonely";
                        RecordMemory(state, rel, "event", "new_year_split", "", 35, 35, -1, 50, 10, true,
                            "game.soc.mem.ny_split", "s:" + s.id, "r:" + s.room);
                        QueueConsequence(state, s.id, s.id, turn + 5, "silent_reflect", "ny_split", "", -2, 0, 0, +4, -3, isSilent: true);
                        if (splitCount < 2)
                        {
                            TurnEngine.AddFeed(state, "Users", "game.soc.feed.ny_split", "s:" + s.id, "r:" + s.room);
                            splitCount++;
                        }
                    }
                    else if (!wasOldMate && nowSameRoom && rel.close >= 30)
                    {
                        // เพื่อนต่างห้องที่เคยรู้จักมาก่อน ได้ย้ายมาอยู่ห้องเดียวกันในปีนี้!
                        AddClose(rel, 5);
                        rel.npcHappiness = Clamp(rel.npcHappiness + 8, 0, 100);
                        hapBonusTotal = Math.Min(8, hapBonusTotal + 2);
                        TurnEngine.AddFeed(state, "Users", "game.soc.feed.ny_joined_room", "s:" + s.id);
                    }
                    SyncRelationExtremesAndStatuses(state, s, rel);
                }
            }

            if (hapBonusTotal > 0)
                TurnEngine.AddHappiness(state.player, hapBonusTotal);

            // 2. ส่งต่อการอยู่รอดของแก๊งข้ามห้อง, อัปเดตกราฟ NpcPeerEdge, Sync s.friend และ Group Migration ตอนเปิดปีใหม่
            CliqueSystem.OnNewAcademicYear(state, fromGrade, toGrade, rng);
            ActivityMemorySystem.OnNewAcademicYear(state);
        }

        static void ProcessLoanDeadlines(GameState state, int turn)
        {
            var soc = Ensure(state);
            // หนี้ที่คืนแล้วไม่มีระบบไหนใช้ต่อ (สถิติเก็บแยกใน totalRepaidLoans และ rel.repaidLoans) ลบทิ้งกันเซฟบวม
            soc.loans.RemoveAll(l => l == null || l.repaid);
            foreach (var loan in soc.loans)
            {
                if (loan.repaid || loan.lenderId < 0 || loan.lenderId >= state.world.students.Count) continue;
                var lender = state.world.students[loan.lenderId];
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, lender);
                EnsureNpcMind(state, lender, rel);

                if (!loan.reminderSent && turn >= loan.dueTurn)
                {
                    loan.reminderSent = true;
                    TurnEngine.AddFeed(state, "Coin", "game.soc.feed.loan_due", "s:" + lender.id, "n:" + loan.amount);
                }
                else if (!loan.defaulted && turn >= loan.dueTurn + 3)
                {
                    loan.defaulted = true;
                    rel.defaultedLoans++;
                    soc.totalDefaultedLoans++;
                    rel.hadBrokenTrust = true;
                    rel.trust = Clamp(rel.trust - 22, 0, 100);
                    rel.respect = Clamp(rel.respect - 16, 0, 100);
                    rel.close = Clamp(rel.close - 10, 0, 100);
                    rel.npcPain = Clamp(rel.npcPain + 16, 0, 100);
                    TurnEngine.AddFeed(state, "Info", "game.soc.feed.loan_default", "s:" + lender.id, "n:" + loan.amount);
                    RecordMemory(state, rel, "default", "loan_default", loan.amount.ToString(), 90, 70, -1, 50, -40, true,
                        "game.soc.mem.default", "s:" + lender.id, "n:" + loan.amount);
                    // ผลชิ่งไปยังเพื่อนสนิทของเจ้าหนี้!
                    if (lender.friend >= 0 && lender.friend != state.player.studentId)
                        QueueConsequence(state, lender.id, lender.friend, turn + 1, "debt_ripple", "", "", -4, -10, -8, 0, 0, isSilent: true);
                    SyncRelationExtremesAndStatuses(state, lender, rel);
                }
            }
        }

        static void ProcessDelayedConsequences(GameState state, int turn)
        {
            var soc = Ensure(state);
            for (int i = soc.delayedQueue.Count - 1; i >= 0; i--)
            {
                var c = soc.delayedQueue[i];
                if (c.resolved || turn < c.triggerTurn) continue;
                c.resolved = true;
                soc.delayedQueue.RemoveAt(i);

                if (c.targetStudentId < 0 || c.targetStudentId >= state.world.students.Count) continue;
                var target = state.world.students[c.targetStudentId];
                if ((c.kind == "act_rematch_vow" || c.kind == "act_ritual_invite") && IsGraduatedOrInactive(target)) continue;
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, target);
                EnsureNpcMind(state, target, rel);

                AddClose(rel, c.deltaClose);
                rel.trust = Clamp(rel.trust + c.deltaTrust, 0, 100);
                rel.respect = Clamp(rel.respect + c.deltaRespect, 0, 100);
                rel.npcPain = Clamp(rel.npcPain + c.deltaPain, 0, 100);
                rel.npcHappiness = Clamp(rel.npcHappiness + c.deltaHappiness, 0, 100);
                if (c.kind == "rumor_leak") { rel.hadBrokenTrust = true; rel.conflictCount++; }
                SyncRelationExtremesAndStatuses(state, target, rel);

                if (c.kind.StartsWith("act_", StringComparison.Ordinal))
                {
                    ActivityMemorySystem.ApplyConsequence(state, c, target, rel, turn);
                    continue;
                }

                if (c.isSilent) continue;

                soc.totalEchoesTriggered++;
                if (c.kind == "rumor_leak")
                {
                    bool hasPartner = c.sourceStudentId >= 0 && c.sourceStudentId != state.player.studentId;
                    if (hasPartner)
                    {
                        TurnEngine.AddFeed(state, "FaceWarn", "game.soc.feed.rumor_leak", "s:" + c.targetStudentId, "s:" + c.sourceStudentId);
                        RecordMemory(state, rel, "mention", c.topicId, c.subParam, 85, 75, c.sourceStudentId, 10, -32, true,
                            "game.soc.mem.rumor", "s:" + c.targetStudentId, "s:" + c.sourceStudentId);
                    }
                    else
                    {
                        TurnEngine.AddFeed(state, "FaceWarn", "game.soc.feed.rumor_leak_solo", "s:" + c.targetStudentId);
                        RecordMemory(state, rel, "mention", c.topicId, c.subParam, 85, 75, -1, 10, -32, true,
                            "game.soc.mem.rumor_solo", "s:" + c.targetStudentId);
                    }
                }
                else if (c.kind == "talk_callback")
                {
                    var topic = SocialCatalog.FindTopic(c.topicId);
                    string tLabel = topic != null ? FormatTopicWithSub(topic, c.subParam) : c.topicId;
                    int weeks = Math.Max(1, (turn - c.createdTurn) / 3);
                    TurnEngine.AddFeed(state, "Chat", "game.soc.feed.talk_callback", "s:" + c.targetStudentId, tLabel, "n:" + weeks);
                }
                else if (c.kind == "favor_return")
                {
                    // เพื่อนมาทวงน้ำใจ: ผู้เล่นต้องสละแรงช่วยกลับ (เหนื่อยขึ้น) แล้วหนี้น้ำใจก็หมดไป
                    rel.hasFavorOwed = false;
                    state.player.fatigue = Clamp(state.player.fatigue + 6, 0, 100);
                    TurnEngine.AddFeed(state, "Users", "game.soc.feed.favor_note", "s:" + c.targetStudentId);
                }
                else if (c.kind == "revenge_plot")
                {
                    rel.hate = Clamp(rel.hate + 8, 0, 100);
                    TurnEngine.AddHappiness(state.player, -5);
                    state.player.recognition = Clamp(state.player.recognition - 3, 0, 100);
                    HostilitySystem.SetPlayerBadMood(state, "insulted", turn + 2);
                    SyncRelationExtremesAndStatuses(state, target, rel);
                    TurnEngine.AddFeed(state, "FaceWarn", "game.hos.feed.cons_revenge", "s:" + c.targetStudentId);
                }
                else if (c.kind == "backlash_rumor")
                {
                    state.player.recognition = Clamp(state.player.recognition - 4, 0, 100);
                    soc.classHostility = Clamp(soc.classHostility + 6, 0, 100);
                    TurnEngine.AddFeed(state, "FaceWarn", "game.hos.feed.cons_backlash", "s:" + c.targetStudentId);
                }
                else if (c.kind == "teacher_report")
                {
                    // ฟ้องผ่านทางเดียวกับตอนผู้เล่นทำ: ครูสืบเงียบ ผู้เล่นไม่รู้ตัว จึงไม่ขึ้นฟีด
                    int sev = int.TryParse(c.subParam, out int parsed) ? Clamp(parsed, 1, 3) : 2;
                    HostilitySystem.FileReportFromConsequence(state, target, rel, c.topicId, sev);
                }
            }
        }

        // ================= ระบบคำสัญญาเจรจา ข่าวกรองวงใน ป้ายสถานะ และ Shuffle Bag =================

        public readonly struct PressureBadge
        {
            public readonly string Id;
            public readonly string Emoji;
            public readonly string Tone; // warn · bad · good · info
            public readonly string Title;
            public readonly string Detail;
            public readonly string Line;        // ประโยคเต็มสำหรับบรรทัดในการ์ดวันนี้ บอกวันด้วยชื่อวัน
            public readonly LineIconKind Icon;  // ไอคอนเส้นหน้าบรรทัด

            public PressureBadge(string id, string emoji, string tone, string title, string detail, string line = "", LineIconKind icon = LineIconKind.Info)
            {
                Id = id; Emoji = emoji; Tone = tone; Title = title; Detail = detail; Line = line; Icon = icon;
            }
        }

        public static List<PressureBadge> ActivePressureBadges(GameState state)
        {
            var list = new List<PressureBadge>();
            if (state?.social == null || state.clock == null) return list;
            var soc = Ensure(state);
            int turn = state.clock.Turn;

            if (state.player != null && state.player.depressed)
                list.Add(new PressureBadge("depressed", "🥀", "bad",
                    Loc.Get("game.hos.badge.depressed"),
                    Loc.Get("game.hos.badge.depressed.desc"),
                    Loc.Get("game.hos.status_line.depressed"), LineIconKind.FaceCrit));

            if (state.player != null && state.player.probationPoints > 0)
                list.Add(new PressureBadge("probation", "⚖️", "bad",
                    Loc.Format("game.hos.badge.probation", state.player.probationPoints, HostilitySystem.MaxProbationPoints),
                    Loc.Format("game.hos.badge.probation.desc", state.player.probationPoints, HostilitySystem.MaxProbationPoints),
                    Loc.Format("game.hos.status_line.probation", state.player.probationPoints, HostilitySystem.MaxProbationPoints), LineIconKind.Shield));

            if (soc.classHostility >= 50)
                list.Add(new PressureBadge("class_hostility", "🚫", "bad",
                    Loc.Get("game.hos.badge.class_hate"),
                    Loc.Format("game.hos.badge.class_hate.desc", soc.classHostility),
                    Loc.Get("game.hos.status_line.class_hate"), LineIconKind.Users));

            if (state.player != null && state.player.suspicion >= HostilitySystem.SuspicionBadge)
                list.Add(new PressureBadge("sin_high", "🔥", "warn",
                    Loc.Get("game.hos.badge.sin"),
                    Loc.Format("game.hos.badge.sin.desc", state.player.suspicion),
                    Loc.Get("game.hos.status_line.sin"), LineIconKind.Flag));

            if (soc.burnoutActive)
                list.Add(new PressureBadge("burnout", "🌧️", "bad",
                    Loc.Get("game.soc.badge.burnout"),
                    Loc.Get("game.soc.badge.burnout.desc"),
                    Loc.Get("game.soc.status_line.burnout"), LineIconKind.FaceCrit));
            else if (soc.socialIsolationStreak >= GameCatalog.IsolationWarnTurns)
                list.Add(new PressureBadge("lonely", "🌫️", "warn",
                    Loc.Get("game.soc.badge.lonely"),
                    Loc.Get("game.soc.badge.lonely.desc"),
                    Loc.Get("game.soc.status_line.lonely"), LineIconKind.FaceWarn));

            if (turn <= soc.detentionUntilTurn)
                list.Add(new PressureBadge("detention", "⏳", "bad",
                    Loc.Get("game.soc.badge.detention"),
                    Loc.Format("game.soc.badge.detention.desc", soc.detentionUntilTurn - turn + 1),
                    Loc.Format("game.soc.status_line.detention", GameText.UntilDay(state.clock, soc.detentionUntilTurn)), LineIconKind.Clock));

            if (turn <= soc.groundingUntilTurn)
                list.Add(new PressureBadge("grounding", "🏠", "warn",
                    Loc.Get("game.soc.badge.grounding"),
                    Loc.Format("game.soc.badge.grounding.desc", soc.groundingUntilTurn - turn + 1),
                    Loc.Format("game.soc.status_line.grounding", GameText.UntilDay(state.clock, soc.groundingUntilTurn)), LineIconKind.Home));

            if (soc.allowancePenaltyPct > 0 && turn <= soc.allowancePenaltyUntilTurn)
                list.Add(new PressureBadge("allowance_cut", "💸", "warn",
                    Loc.Format("game.soc.badge.allowance_cut", soc.allowancePenaltyPct),
                    Loc.Format("game.soc.badge.allowance_cut.desc", soc.allowancePenaltyPct, soc.allowancePenaltyUntilTurn - turn + 1),
                    Loc.Format("game.soc.status_line.allowance_cut", soc.allowancePenaltyPct, GameText.UntilDay(state.clock, soc.allowancePenaltyUntilTurn)), LineIconKind.Coin));

            foreach (var pr in soc.promises)
            {
                if (pr == null || pr.resolved) continue;
                int left = Math.Max(0, pr.deadlineTurn - turn);
                string pk = pr.kind == "parent_grade" ? "promise_parent" : "promise_teacher";
                list.Add(new PressureBadge(pk, "🤝", "info",
                    Loc.Format("game.soc.badge." + pk, pr.targetStudy),
                    Loc.Format("game.soc.badge." + pk + ".desc", pr.targetStudy, left),
                    Loc.Format("game.soc.status_line." + pk, pr.targetStudy, GameText.UntilDay(state.clock, pr.deadlineTurn, by: true)), LineIconKind.Flag));
            }

            if (HasActiveIntel(state, "pop_quiz_warn"))
                list.Add(new PressureBadge("intel_quiz", "💡", "good",
                    Loc.Get("game.soc.badge.intel_quiz"),
                    Loc.Get("game.soc.badge.intel_quiz.desc"),
                    Loc.Get("game.soc.status_line.intel_quiz"), LineIconKind.Info));

            return list;
        }

        public static bool HasActiveIntel(GameState state, string kind)
        {
            if (state?.social?.intelHints == null || state.clock == null) return false;
            int turn = state.clock.Turn;
            return state.social.intelHints.Any(h => h != null && !h.used && h.kind == kind && turn <= h.expiresTurn);
        }

        public static bool ConsumeIntel(GameState state, string kind)
        {
            if (state?.social?.intelHints == null || state.clock == null) return false;
            int turn = state.clock.Turn;
            var hit = state.social.intelHints.FirstOrDefault(h => h != null && !h.used && h.kind == kind && turn <= h.expiresTurn);
            if (hit == null) return false;
            hit.used = true;
            return true;
        }

        static void TryGrantSocialIntel(GameState state, Student s, HashSet<string> traits, int turn)
        {
            var soc = Ensure(state);
            int wInTerm = ((Math.Max(1, state.clock.week) - 1) % GameCatalog.TermWeeks) + 1;
            bool examWindow = (wInTerm >= 8 && wInTerm <= 10) || (wInTerm >= 18 && wInTerm <= 20);
            bool academicPeer = s.study >= 62 || traits.Contains("diligent") || traits.Contains("nerd") || traits.Contains("observant");
            bool socialPeer = traits.Contains("gossip") || traits.Contains("sociable") || traits.Contains("talkative");

            int pop = TurnEngine.Popularity(state);
            int chance = (academicPeer || socialPeer ? 28 : 14) + (pop >= 60 ? 12 : 0);
            if ((int)(Hash(state.seed ^ 0x51A7, turn, s.id) % 100u) >= chance) return;

            string kind = (examWindow && academicPeer && !HasActiveIntel(state, "exam_tip"))
                ? "exam_tip"
                : !HasActiveIntel(state, "pop_quiz_warn") ? "pop_quiz_warn" : "";
            if (string.IsNullOrEmpty(kind)) return;

            soc.intelHints.Add(new IntelHint
            {
                kind = kind,
                subjectIndex = (int)(Hash(state.seed, s.id, turn) % (uint)GameCatalog.Subjects.Length),
                sourceStudentId = s.id,
                createdTurn = turn,
                expiresTurn = turn + (kind == "exam_tip" ? 9 : 4),
            });
            TurnEngine.AddFeed(state, "Info", kind == "exam_tip" ? "game.soc.feed.intel_exam" : "game.soc.feed.intel_quiz", "s:" + s.id);
        }

        static void ProcessPromisesAndAcademicPressure(GameState state, int turn, Random rng)
        {
            var soc = Ensure(state);
            // 1. ล้างข่าวกรองที่หมดอายุ
            soc.intelHints.RemoveAll(h => h == null || h.used || turn > h.expiresTurn);

            // 2. ตรวจคำสัญญาที่เจรจาไว้กับครูและที่บ้าน
            foreach (var pr in soc.promises)
            {
                if (pr == null || pr.resolved || turn < pr.deadlineTurn) continue;
                pr.resolved = true;
                bool kept = state.player.study >= pr.targetStudy;
                pr.kept = kept;

                if (kept)
                {
                    TurnEngine.AddHappiness(state.player, 8);
                    state.player.conduct = Clamp(state.player.conduct + 3, 0, 100);
                    if (state.player.reputation != null && GameCatalog.TeacherGroup < state.player.reputation.Length)
                        state.player.reputation[GameCatalog.TeacherGroup] = Clamp(state.player.reputation[GameCatalog.TeacherGroup] + 6, 0, 100);
                    if (pr.kind == "teacher_grade") { soc.detentionUntilTurn = -1; soc.missedHomeworkStreak = 0; }
                    if (pr.kind == "parent_grade") { soc.allowancePenaltyPct = 0; soc.allowancePenaltyUntilTurn = -1; soc.groundingUntilTurn = -1; }
                    TurnEngine.AddFeed(state, "Check", pr.kind == "parent_grade" ? "game.soc.feed.promise_parent_ok" : "game.soc.feed.promise_teacher_ok", "n:" + pr.targetStudy);
                }
                else
                {
                    TurnEngine.AddHappiness(state.player, -8);
                    if (state.player.reputation != null && GameCatalog.TeacherGroup < state.player.reputation.Length)
                        state.player.reputation[GameCatalog.TeacherGroup] = Clamp(state.player.reputation[GameCatalog.TeacherGroup] - 6, 0, 100);
                    if (pr.kind == "teacher_grade")
                        soc.detentionUntilTurn = Math.Max(soc.detentionUntilTurn, turn + 4);
                    else
                    {
                        soc.allowancePenaltyPct = Math.Min(GameCatalog.MaxAllowancePenaltyPct, Math.Max(soc.allowancePenaltyPct, 35));
                        soc.allowancePenaltyUntilTurn = Math.Max(soc.allowancePenaltyUntilTurn, turn + 6);
                        soc.groundingUntilTurn = Math.Max(soc.groundingUntilTurn, turn + 5);
                    }
                    TurnEngine.AddFeed(state, "BookCrit", pr.kind == "parent_grade" ? "game.soc.feed.promise_parent_fail" : "game.soc.feed.promise_teacher_fail", "n:" + pr.targetStudy);
                }
            }
            soc.promises.RemoveAll(p => p == null || p.resolved);

            // 3. แรงกดดันจากเพื่อนสายวิชาการ/บ้านเข้มงวดเมื่อเกรดผู้เล่นตกต่ำ
            if (state.player.study < 40 && state.relations != null && turn % 2 == 0)
            {
                foreach (var rel in state.relations)
                {
                    if (rel == null || !rel.known || rel.student < 0 || rel.student >= state.world.students.Count || rel.close < 35) continue;
                    var s = state.world.students[rel.student];
                    var fam = BuildFamilyTree(state, s);
                    var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                    if (fam.AtmosphereKey == "strict_academic" || traits.Contains("diligent") || traits.Contains("perfectionist"))
                    {
                        if (rel.respect > 25)
                        {
                            rel.respect = Clamp(rel.respect - 1, 0, 100);
                            SyncRelationExtremesAndStatuses(state, s, rel);
                        }
                    }
                }
            }

            // ลด missedHomeworkStreak ค่อย ๆ จางลงเมื่อผู้เล่นตั้งใจเรียนต่อเนื่อง
            if (state.player.study >= 55 && soc.missedHomeworkStreak > 0 && turn % 3 == 0)
                soc.missedHomeworkStreak = Math.Max(0, soc.missedHomeworkStreak - 1);
        }

        public static bool IsEventRecentlyShown(GameState state, string eventId)
        {
            var soc = Ensure(state);
            return !string.IsNullOrEmpty(eventId) && soc.recentEventIds.Contains(eventId);
        }

        public static bool IsEventOnCooldown(GameState state, string eventId, int turn)
        {
            var soc = Ensure(state);
            for (int i = 0; i < soc.eventCooldowns.Count; i++)
                if (soc.eventCooldowns[i].eventId == eventId && turn < soc.eventCooldowns[i].untilTurn)
                    return true;
            return false;
        }

        public static void RecordEventShown(GameState state, string eventId, int cooldownTurns)
        {
            var soc = Ensure(state);
            int turn = state.clock?.Turn ?? 0;
            soc.recentEventIds.Remove(eventId);
            soc.recentEventIds.Add(eventId);
            while (soc.recentEventIds.Count > GameCatalog.ShuffleBagHistorySize)
                soc.recentEventIds.RemoveAt(0);
            StartCooldown(soc, eventId, turn, cooldownTurns);
        }

        /// <summary>เริ่มระยะห้ามซ้ำของเรื่องหนึ่ง key เป็นรหัสเหตุการณ์ หรือรหัสเหตุการณ์@คน (รายการที่พ้นแล้วลบทิ้งไปด้วย)</summary>
        internal static void StartCooldown(SocialState soc, string key, int turn, int cooldownTurns)
        {
            if (cooldownTurns <= 0) return;
            soc.eventCooldowns.RemoveAll(c => c == null || c.eventId == key || turn >= c.untilTurn);
            soc.eventCooldowns.Add(new EventCooldown { eventId = key, untilTurn = turn + cooldownTurns });
        }

        static bool HasActivePromise(SocialState soc, string kind) =>
            soc.promises != null && soc.promises.Any(p => p != null && !p.resolved && p.kind == kind);

        // ================= คิวเหตุการณ์หลังข้ามเทิร์น (ผู้ออกแบบสั่ง 2026-12-23: ไม่จำกัดจำนวนการ์ด แต่ห้ามซ้ำโดยไม่มีเหตุผล) =================
        // 1. ทุกเรื่องที่มีเหตุจริงเข้าคิวได้พร้อมกัน ไม่มีเพดานต่อเทิร์น
        // 2. เทิร์นเดียวกัน: เรื่องหัวข้อเดียวกันมีใบเดียว และ NPC คนหนึ่งอยู่ในการ์ดได้ใบเดียว เรื่องที่เหลือรอเทิร์นถัดไป
        // 3. ซ้ำได้เมื่อมีเหตุ: ทวงหนี้และเคลียร์เรื่องนินทานับแยกคน เพราะแต่ละคนมีเรื่องของตัวเองกับผู้เล่น

        /// <summary>มีเหตุการณ์รอผู้เล่นตอบหรือไม่ ใบปัจจุบันจบแล้วเลื่อนใบถัดไปในคิวขึ้นมา (ข้ามใบที่เหตุหมดไปแล้ว)</summary>
        public static bool HasPendingEvent(GameState state)
        {
            var soc = state?.social;
            if (soc?.pendingEvent == null) return false;
            while (!soc.pendingEvent.active || SocialCatalog.FindEvent(soc.pendingEvent.eventId) == null)
            {
                if (soc.eventQueue == null || soc.eventQueue.Count == 0) return false;
                var next = soc.eventQueue[0];
                soc.eventQueue.RemoveAt(0);
                if (EventStillMakesSense(state, next)) soc.pendingEvent = next;
            }
            return true;
        }

        /// <summary>เหตุการณ์นี้มี NPC จริงอยู่ในเรื่อง (ครูเรียกคุยและที่บ้านเรียกคุยเก็บรหัสนักเรียนไว้เป็นตัวแทนเฉย ๆ)</summary>
        static bool HasRealPerson(SocialCatalog.SocialEventDef def) => def.NeedsFriend || def.Id == "hos_depression_support";

        /// <summary>NPC ที่อยู่ในการ์ดของเทิร์นนี้แล้ว ทั้งเหตุการณ์สังคมและฉากหัวใจ</summary>
        public static HashSet<int> PeopleWithCards(GameState state)
        {
            var ids = new HashSet<int>();
            var soc = state.social;
            void AddEvent(PendingSocialEvent ev)
            {
                var def = ev != null && ev.active ? SocialCatalog.FindEvent(ev.eventId) : null;
                if (def == null || !HasRealPerson(def)) return;
                if (ev.primaryStudentId >= 0) ids.Add(ev.primaryStudentId);
                if (ev.secondaryStudentId >= 0) ids.Add(ev.secondaryStudentId);
            }
            AddEvent(soc?.pendingEvent);
            if (soc?.eventQueue != null) foreach (var ev in soc.eventQueue) AddEvent(ev);
            if (state.romance?.pending != null)
                foreach (var sc in state.romance.pending)
                {
                    if (sc == null) continue;
                    if (sc.studentId >= 0) ids.Add(sc.studentId);
                    if (sc.otherId >= 0) ids.Add(sc.otherId);
                }
            return ids;
        }

        /// <summary>เรื่องที่แต่ละคนมีเหตุของตัวเองกับผู้เล่น จึงเกิดซ้ำในเทิร์นเดียวกันได้ถ้าเป็นคนละคน</summary>
        static bool RepeatsPerPerson(string eventId) => eventId == "react_debt_confront" || eventId == "react_gossip_confront";

        internal static string PersonKey(string eventId, int studentId) => eventId + "@" + studentId;

        /// <summary>หัวข้อของเรื่อง เหตุการณ์ที่เล่าเรื่องทำนองเดียวกันใช้หัวข้อเดียวกัน จะได้ไม่เจอสองใบติดกันในเทิร์นเดียว</summary>
        static string EventTopic(string eventId, int primaryId)
        {
            if (RepeatsPerPerson(eventId)) return PersonKey(eventId, primaryId);
            if (DailyStoryCatalog.Find(eventId) is StoryDef story) return story.Topic;
            switch (eventId)
            {
                case "react_teacher_warning": case "react_parent_pressure": case "react_strict_family_warn": return "grades";
                case "react_burnout_checkin": case "hos_depression_support": return "player_down";
                case "npc_crisis_reachout": case "secret_overheard": case "dilemma_night_before_due": return "friend_down";
                case "clique_war_flashpoint": case "arc_clique_split_1": case "arc_clique_split_2": case "arc_clique_split_3": return "room_quarrel";
                case "hos_class_boycott": case "hos_karma_revenge": return "backlash";
                default: return eventId;
            }
        }

        /// <summary>เพื่อนคนเดิมไม่มาพูดเรื่องเดิมซ้ำเร็ว ๆ นี้ (คนอื่นมาด้วยเรื่องนี้ได้ก่อน)</summary>
        static bool RemembersPerson(SocialCatalog.SocialEventDef def) => def.Layer == "daily"
            || def.Id == "react_friend_drifting" || def.Id == "react_gratitude_return"
            || def.Id == "react_strict_family_warn" || def.Id == "npc_crisis_reachout";

        /// <summary>ระยะห้ามซ้ำของเรื่อง: เรื่องประจำวันวนกลับมาได้เร็วกว่าเพราะเปลี่ยนคน ยกเว้นย้ายที่นั่งที่ครูไม่ประกาศบ่อย</summary>
        static int EventRestTurns(SocialCatalog.SocialEventDef def) =>
            def.Layer != "daily" || DailyStoryCatalog.Find(def.Id) != null ? def.CooldownTurns
            : def.Id == "sol_seat_swap_drama" ? def.CooldownTurns * 2 : GameCatalog.DailyEventRestTurns;

        /// <summary>ต่อคิวเหตุการณ์ คืน false เมื่อจะซ้ำโดยไม่มีเหตุ (เรื่องเดิมเพิ่งเกิด หัวข้อซ้ำ หรือคนนี้มีการ์ดแล้วในเทิร์นนี้)</summary>
        internal static bool TryQueueEvent(GameState state, string eventId, int p1Id, int p2Id, int arcStage = 0, string ctx = "", int teacherId = -1)
        {
            var def = SocialCatalog.FindEvent(eventId);
            if (def == null) return false;
            var soc = Ensure(state);
            int turn = state.clock.Turn;
            string restKey = RepeatsPerPerson(eventId) ? PersonKey(eventId, p1Id) : eventId;
            // ตอนที่ 2 และ 3 ของเรื่องต่อเนื่องเป็นคนละตอนกัน ไม่นับว่าซ้ำ
            if (arcStage <= 1 && IsEventOnCooldown(state, restKey, turn)) return false;
            string topic = EventTopic(eventId, p1Id);
            if (soc.eventQueue.Any(e => EventTopic(e.eventId, e.primaryStudentId) == topic)) return false;
            // ครูคนเดิมมีเรื่องเดียวต่อเทิร์นเหมือนเพื่อน
            if (teacherId >= 0 && soc.eventQueue.Any(e => e.teacherId == teacherId || e.eventId == "react_teacher_warning")) return false;
            if (HasRealPerson(def))
            {
                if (RemembersPerson(def) && IsEventOnCooldown(state, PersonKey(eventId, p1Id), turn)) return false;
                var busy = PeopleWithCards(state);
                if (busy.Contains(p1Id) || busy.Contains(p2Id)) return false;
            }

            RecordEventShown(state, eventId, 0);
            StartCooldown(soc, restKey, turn, EventRestTurns(def));
            if (RemembersPerson(def)) StartCooldown(soc, PersonKey(eventId, p1Id), turn, def.CooldownTurns * 2);
            if (def.Layer == "daily") DailyStorySystem.Log(state, eventId, p1Id);
            soc.eventQueue.Add(new PendingSocialEvent
            {
                active = true,
                eventId = eventId,
                primaryStudentId = p1Id,
                secondaryStudentId = p2Id,
                turnKey = turn + 1,
                arcStage = arcStage,
                contextTag = ctx ?? "",
                teacherId = teacherId,
            });
            return true;
        }

        /// <summary>เหตุของการ์ดในคิวยังอยู่ไหมตอนจะเปิด การ์ดใบก่อนหน้าอาจทำให้เรื่องนี้จบไปแล้ว</summary>
        static bool EventStillMakesSense(GameState state, PendingSocialEvent ev)
        {
            var def = ev != null && ev.active ? SocialCatalog.FindEvent(ev.eventId) : null;
            if (def == null) return false;
            var soc = state.social;
            bool InSchool(int id) => id >= 0 && id < state.world.students.Count && id != state.player.studentId
                && !IsGraduatedOrInactive(state.world.students[id]);
            if (def.NeedsFriend && !InSchool(ev.primaryStudentId)) return false;
            if (def.NeedsTwoFriends && !InSchool(ev.secondaryStudentId)) return false;
            switch (ev.eventId)
            {
                case "react_debt_confront": return ActiveLoanWith(state, ev.primaryStudentId) != null;
                case "react_burnout_checkin": return soc.burnoutActive || state.player.happiness < 28;
                case "hos_depression_support": return state.player.depressed;
                case "clique_loyalty_test": return soc.doubleAgentSuspicion >= 65;
                case "clique_leader_coup":
                    return int.TryParse(ev.contextTag, out int cid) && CliqueSystem.FindClique(state, cid)?.leaderId == ev.primaryStudentId;
                default:
                    return ev.arcStage <= 0 || (soc.activeArc.active && soc.activeArc.stage == ev.arcStage);
            }
        }

        // ================= Unified 3-Tier Dynamic Event Engine (Reactive + Mini-Arc + Daily) =================

        /// <summary>รวบรวมทุกเรื่องที่ควรเกิดในเทิร์นนี้เข้าคิว ไม่จำกัดจำนวน</summary>
        public static void RollPostTurnEvents(GameState state, Random rng)
        {
            var soc = Ensure(state);
            DailyStorySystem.ApplyAftermath(state); // ผลระยะยาวของเรื่องก่อน ๆ เล่าในเรื่องราวของวัน ไม่เด้งการ์ด
            var st = state.study;
            // วันสอบ วันเลื่อนชั้น และวันแจกสมุดพก เป็นวันของเรื่องนั้น เรื่องอื่นรอวันถัดไป
            if (st != null && (st.pendingExamKind != StudyPlan.ExamNone
                || (st.pendingPromotion != null && st.pendingPromotion.active)
                || st.unseenReportTerm > 0))
                return;

            int turn = state.clock.Turn;
            int myId = state.player.studentId;
            var knownStudents = state.relations
                .Where(r => r != null && r.student >= 0 && r.student != myId && r.known && r.student < state.world.students.Count)
                .Select(r => state.world.students[r.student])
                .Where(s => !IsGraduatedOrInactive(s)) // รุ่นพี่ที่จบแล้ว/นักเรียนสำรองไม่อยู่ในโรงเรียน ห้ามโผล่ในเหตุการณ์
                .ToList();
            var classmates = state.world.students
                .Where(s => s != null && s.room == state.world.playerRoom && s.id != myId && !IsGraduatedOrInactive(s))
                .ToList();
            var pool = knownStudents.Count >= 2 ? knownStudents : classmates;
            if (pool.Count == 0) return;

            // 1. เรื่องที่เกิดจากสิ่งที่ผู้เล่นทำหรือสภาพจริงตอนนี้ เข้าคิวทุกเรื่องที่เงื่อนไขครบ
            QueueReactiveEvents(state, soc, turn, pool, rng);
            // 2. เรื่องต่อเนื่องหลายตอน
            QueueArcEvent(state, soc, turn, pool, rng);
            DailyStorySystem.QueueParts(state);
            // 3. เรื่องบังเอิญที่นาน ๆ เกิดที แล้วเรื่องประจำวัน
            var busy = PeopleWithCards(state);
            DailyStorySystem.RollRare(state, pool.Where(s => !busy.Contains(s.id)).ToList(), turn, rng);
            QueueDailyEvents(state, turn, pool, rng);
        }

        static void QueueArcEvent(GameState state, SocialState soc, int turn, List<Student> pool, Random rng)
        {
            if (soc.activeArc.active)
            {
                if (turn < soc.activeArc.nextTurn) return;
                // ตอนแรกที่ผู้เล่นยังไม่ได้ตอบแล้วข้ามเทิร์นไป ถือว่าเรื่องไม่ได้เริ่ม
                if (soc.activeArc.stage <= 1) { soc.activeArc.active = false; return; }
                var nextDef = SocialCatalog.FindArcStage(soc.activeArc.arcId, soc.activeArc.stage);
                if (nextDef == null) { soc.activeArc.active = false; return; }
                bool Usable(int id) => id >= 0 && id < state.world.students.Count && id != state.player.studentId
                    && !IsGraduatedOrInactive(state.world.students[id]);
                int a = soc.activeArc.primaryStudentId, b = soc.activeArc.secondaryStudentId;
                // คู่กรณีไม่อยู่ในโรงเรียนแล้ว เรื่องจบไปเอง ไม่สลับเป็นคนอื่นกลางเรื่อง
                if (!Usable(a) || (nextDef.NeedsTwoFriends && (!Usable(b) || a == b))) { soc.activeArc.active = false; return; }
                TryQueueEvent(state, nextDef.Id, a, b, nextDef.ArcStage); // คนใดคนหนึ่งมีการ์ดอยู่แล้ว ตอนนี้รอเทิร์นถัดไป
                return;
            }

            int wInTerm = StudyPlan.WeekInTerm(state);
            const string ArcId = "arc_clique_split";
            if (wInTerm < 4 || wInTerm > 15 || rng.Next(100) >= GameCatalog.ArcStartChancePct) return;
            var def = SocialCatalog.FindArcStage(ArcId, 1);
            var busy = PeopleWithCards(state);
            // เรื่องเกิดในห้องเรียนของผู้เล่น คู่กรณีจึงต้องเป็นเพื่อนร่วมห้องทั้งคู่
            var free = pool.Where(s => s.room == state.world.playerRoom && !busy.Contains(s.id)).ToList();
            if (def == null || free.Count < 2) return;
            var p1 = free[rng.Next(free.Count)];
            free.Remove(p1);
            var p2 = free[rng.Next(free.Count)];
            if (!TryQueueEvent(state, def.Id, p1.id, p2.id, 1)) return;
            soc.activeArc = new SocialMiniArc
            {
                active = true, arcId = ArcId, stage = 1,
                primaryStudentId = p1.id, secondaryStudentId = p2.id, nextTurn = turn, branchFlag = 0,
            };
        }

        /// <summary>เรื่องประจำวัน: สุ่มต่อไปเรื่อย ๆ จนกว่าจะพลาด โอกาสลดลงทีละใบ เลือกเฉพาะเรื่องที่เข้ากับวันนี้และคนคนนั้นจริง</summary>
        static void QueueDailyEvents(GameState state, int turn, List<Student> pool, Random rng)
        {
            int chance = turn <= 2 ? GameCatalog.DailyEventChanceFirstWeek
                : GameCatalog.DailyEventChancePct[TurnEngine.TermPressurePhase(state.clock.week)];
            while (rng.Next(100) < chance && TryQueueDailyEvent(state, turn, pool, rng))
                chance = chance * GameCatalog.DailyEventChainPct / 100;
        }

        static bool TryQueueDailyEvent(GameState state, int turn, List<Student> pool, Random rng)
        {
            var soc = state.social;
            int wInTerm = StudyPlan.WeekInTerm(state);
            int phase = TurnEngine.TermPressurePhase(state.clock.week);
            bool hasPendingWork = state.study?.tasks != null && state.study.tasks.Count >= 2;
            var busy = PeopleWithCards(state);
            var free = pool.Where(s => !busy.Contains(s.id)).ToList();

            var options = new List<(string id, StoryDef story, List<Student> people, int w)>();
            foreach (var d in SocialCatalog.RandomEvents)
            {
                if (d.Layer != "daily" || wInTerm < d.MinWeek || wInTerm > d.MaxWeek || IsEventOnCooldown(state, d.Id, turn)) continue;
                string topic = EventTopic(d.Id, -1);
                if (soc.eventQueue.Any(e => EventTopic(e.eventId, e.primaryStudentId) == topic)) continue;
                if (!DailyFitsToday(state, d.Id, wInTerm)) continue;
                var people = free.Where(s => !IsEventOnCooldown(state, PersonKey(d.Id, s.id), turn) && DailyFitsPerson(state, d.Id, s)).ToList();
                if (people.Count == 0) continue;
                // ถ่วงน้ำหนักตามช่วงเทอม: ต้นเทอมเน้นชีวิตประจำวัน / กลางเทอมถึงปลายเทอมเน้นเลือกระหว่างเรียนกับเพื่อน
                int w = 10;
                if (d.Id.StartsWith("dilemma_")) w = phase == 2 ? 22 : phase == 1 ? 16 : 8;
                if (d.Id.StartsWith("dilemma_") && hasPendingWork) w += 8;
                if (d.Id.StartsWith("sol_") && phase == 0) w += 8;
                if (d.Id == "npc_ask_study_help") w = phase >= 1 ? 18 : 12;
                // เรื่องที่ยังไม่เคยเจอมาก่อน เรื่องที่เพิ่งเห็นมีโอกาสน้อย แล้วค่อยเพิ่มตามเวลาที่ผ่านไป
                options.Add((d.Id, null, people, DailyStorySystem.FreshWeight(state, d.Id, w)));
            }
            foreach (var (story, people, w) in DailyStorySystem.Options(state, free, turn))
                if (!soc.eventQueue.Any(e => EventTopic(e.eventId, e.primaryStudentId) == story.Topic)) options.Add((story.Id, story, people, w));
            if (options.Count == 0) return false;

            int roll = rng.Next(options.Sum(o => o.w));
            var pick = options[options.Count - 1];
            foreach (var o in options)
            {
                if (roll < o.w) { pick = o; break; }
                roll -= o.w;
            }
            if (pick.story != null) return DailyStorySystem.TryQueue(state, pick.story, pick.people, rng);
            return TryQueueEvent(state, pick.id, pick.people[rng.Next(pick.people.Count)].id, -1);
        }

        /// <summary>วันนี้เรื่องนี้เกิดขึ้นได้จริงไหม เช่น ลืมชุดพละเฉพาะวันที่มีคาบพละ</summary>
        static bool DailyFitsToday(GameState state, string eventId, int wInTerm)
        {
            var st = state.study;
            int day = state.clock.day;
            switch (eventId)
            {
                case "dilemma_night_before_due": // ต้องมีงานที่ใกล้ส่งจริง
                    return st?.tasks != null && st.tasks.Any(t => t != null && !t.waitingGrade && !t.isRemedial
                        && (t.dueWeek - 1) * 3 + t.dueDay - state.clock.Turn <= 1);
                case "dilemma_exam_cheat_whisper": // ข้อสอบย่อยมีเฉพาะวันที่มีเรียน
                    return !TurnEngine.SeniorBreak(state) && StudyPlan.ClassesTodayCount(day) > 0;
                case "dilemma_cram_vs_sleep": // สองสัปดาห์ก่อนสอบจนถึงสัปดาห์สอบ
                {
                    int final = TurnEngine.FinalWeekInTerm(state.clock.week);
                    return (wInTerm >= GameCatalog.MidtermWeekInTerm - 2 && wInTerm <= GameCatalog.MidtermWeekInTerm)
                        || (wInTerm >= final - 2 && wInTerm <= final);
                }
                case "dilemma_share_summary_notes": // ชีตที่คนอยากยืมมาจากคนที่เรียนไหว
                    return !TurnEngine.SeniorBreak(state) && state.player.study >= 45;
                case "sol_forgot_pe_kit":
                    return StudyPlan.HasClassOnDay(Array.IndexOf(GameCatalog.Subjects, "health"), day);
                case "sol_classroom_duty": // วันเวรของผู้เล่นมีเหตุการณ์ของตัวเอง (DutyEventSystem)
                    return !ClassDutySystem.IsToday(state);
                default:
                    return true;
            }
        }

        /// <summary>คนนี้มีเหตุให้เป็นตัวละครในเรื่องนี้ไหม เช่น คนที่โทรมาร้องไห้ต้องสนิทกันพอและมีเรื่องทุกข์จริง</summary>
        static bool DailyFitsPerson(GameState state, string eventId, Student s)
        {
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            int close = rel?.close ?? 0;
            bool classmate = s.room == state.world.playerRoom;
            bool sameGrade = state.Me != null && s.grade == state.Me.grade;
            bool upset = !string.IsNullOrEmpty(s.problem) || (rel?.npcPain ?? 0) >= 20;
            if (HostilitySystem.IsHostileRefusing(rel)) return false;
            switch (eventId)
            {
                case "secret_overheard": return classmate && upset;
                case "dilemma_night_before_due": return close >= 40 && upset;
                case "dilemma_cram_vs_sleep": return sameGrade && close >= 30;
                case "dilemma_exam_cheat_whisper":
                case "sol_forgot_pe_kit":
                case "sol_classroom_duty": return classmate;
                case "sol_seat_swap_drama": return classmate && close >= 30;
                case "dilemma_share_summary_notes": return sameGrade;
                case "npc_ask_study_help": return sameGrade && s.study < state.player.study;
                default: return true;
            }
        }

        static void QueueReactiveEvents(GameState state, SocialState soc, int turn, List<Student> pool, Random rng)
        {
            var students = state.world.students;
            var busy = PeopleWithCards(state);
            void Queue(string eventId, int p1Id, int p2Id = -1, string ctx = "")
            {
                if (TryQueueEvent(state, eventId, p1Id, p2Id, 0, ctx)) busy = PeopleWithCards(state);
            }
            // คนที่รู้จักกันแล้ว ยังอยู่ในโรงเรียน ยังไม่มีการ์ดในเทิร์นนี้ และไม่ได้เพิ่งมาด้วยเรื่องเดียวกัน
            bool CanCome(Relation r, string eventId) => r != null && r.known && r.student >= 0 && r.student < students.Count
                && r.student != state.player.studentId && !IsGraduatedOrInactive(students[r.student])
                && !busy.Contains(r.student) && !IsEventOnCooldown(state, PersonKey(eventId, r.student), turn);

            // 1. ค้างหนี้เพื่อนเกินกำหนด -> เจ้าหนี้ทุกคนที่ครบกำหนดมาทวงเอง
            foreach (var loan in soc.loans.Where(l => !l.repaid && turn >= l.dueTurn && l.lenderId >= 0 && l.lenderId < students.Count
                         && !IsGraduatedOrInactive(students[l.lenderId])).ToList())
                Queue("react_debt_confront", loan.lenderId, -1, loan.amount.ToString());

            // 2. เคยแอบนินทาจนข่าวรั่ว -> เจ้าตัวแต่ละคนมาดักเคลียร์ตรง ๆ
            foreach (var r in state.relations.Where(r => CanCome(r, "react_gossip_confront") && r.memories != null
                         && r.memories.Any(m => m.kind == "mention" && m.sentiment < -15 && turn - m.turn <= 6)).ToList())
                Queue("react_gossip_confront", r.student);

            // 3. ความระแวงนกสองหัว (แอบอยู่ 2 แก๊งคู่กัดพร้อมกันจนโดนจับได้)
            if (soc.doubleAgentSuspicion >= 65)
            {
                var myC = CliqueSystem.PlayerCliqueIds(state);
                int FaceOf(CliqueRecord c) => c == null ? -1
                    : c.leaderId >= 0 && c.leaderId != state.player.studentId ? c.leaderId
                    : c.memberIds.Where(id => id != state.player.studentId).DefaultIfEmpty(-1).First();
                for (int i = 0; i < myC.Count; i++)
                    for (int j = i + 1; j < myC.Count; j++)
                    {
                        if (!CliqueSystem.AreCliquesRivals(state, myC[i], myC[j])) continue;
                        int la = FaceOf(CliqueSystem.FindClique(state, myC[i])), lb = FaceOf(CliqueSystem.FindClique(state, myC[j]));
                        if (la >= 0 && lb >= 0 && la != lb) Queue("clique_loyalty_test", la, lb, myC[i] + "|" + myC[j]);
                    }
            }

            // 4. สงครามเย็นระหว่าง 2 แก๊งคู่กัดในห้องปะทุขึ้น
            if (rng.Next(100) < 20)
            {
                var warA = CliqueSystem.CliquesInRoom(state, state.world.playerRoom)
                    .FirstOrDefault(c => c.rivalCliqueIds.Count > 0 && c.leaderId >= 0 && c.leaderId != state.player.studentId);
                var warB = warA != null ? CliqueSystem.FindClique(state, warA.rivalCliqueIds[0]) : null;
                if (warB != null && warB.leaderId >= 0 && warB.leaderId != state.player.studentId && warB.leaderId != warA.leaderId)
                    Queue("clique_war_flashpoint", warA.leaderId, warB.leaderId, warA.id + "|" + warB.id);
            }

            // 5. การชิงอำนาจเปลี่ยนหัวหน้าแก๊งในแก๊งที่ผู้เล่นสังกัด
            if (rng.Next(100) < 18)
            {
                var shaky = CliqueSystem.PlayerCliqueIds(state)
                    .Select(id => CliqueSystem.FindClique(state, id))
                    .FirstOrDefault(c => c != null && c.cohesion < 58 && c.leaderId >= 0 && c.leaderId != state.player.studentId && c.memberIds.Count >= 3);
                // List<int>.FirstOrDefault คืน 0 (นักเรียนคนแรก) เมื่อไม่เจอ ต้องใช้ -1 แทน
                int chalId = shaky == null ? -1
                    : shaky.memberIds.Where(id => id != state.player.studentId && id != shaky.leaderId).DefaultIfEmpty(-1).First();
                if (chalId >= 0) Queue("clique_leader_coup", shaky.leaderId, chalId, shaky.id.ToString());
            }

            // 6. ค้างการบ้านสะสม / คะแนนเรียนตก -> ครูเรียกคุย (ข้ามหากกำลังกักตัวซ่อมหรือมีสัญญาอยู่แล้ว)
            if ((soc.missedHomeworkStreak >= 2 || (state.clock.week >= 3 && state.player.study < 38)) && !TurnEngine.SeniorBreak(state)
                && turn > soc.detentionUntilTurn && !HasActivePromise(soc, "teacher_grade"))
                Queue("react_teacher_warning", pool[0].id);

            // 7. เกรดตก / ความประพฤติตก -> ที่บ้านเรียกคุยเรื่องหักค่าขนม/งดเที่ยว (ครูเรียกคุยวันนี้แล้ว ที่บ้านรู้เรื่องวันถัดไป)
            if (state.clock.week >= 4 && !TurnEngine.SeniorBreak(state) && (state.player.study < 36 || state.player.conduct < 78)
                && turn > soc.allowancePenaltyUntilTurn && turn > soc.groundingUntilTurn && !HasActivePromise(soc, "parent_grade"))
                Queue("react_parent_pressure", pool[0].id);

            // 8. ภาวะหมดไฟ/ความสุขตกต่ำ -> เพื่อนสนิทหรือเพื่อนในห้องเข้ามาทักเช็คอาการ
            if (soc.burnoutActive || state.player.happiness < 28)
            {
                var caring = state.relations.Where(r => CanCome(r, "react_burnout_checkin") && r.close >= 25 && !HostilitySystem.IsHostileRefusing(r))
                    .OrderByDescending(r => r.close + r.trust).FirstOrDefault();
                var others = pool.Where(s => !busy.Contains(s.id) && !HostilitySystem.IsHostileRefusing(PeopleSystem.FindStudentRelation(state, s.id))).ToList();
                int friendId = caring != null ? caring.student : others.Count > 0 ? others[rng.Next(others.Count)].id : -1;
                if (friendId >= 0) Queue("react_burnout_checkin", friendId);
            }

            // 9. หายหน้าจากเพื่อนสนิทเกิน 7 เทิร์น -> คนที่ห่างกันนานที่สุดน้อยใจทักมาถาม
            var drifting = state.relations.Where(r => CanCome(r, "react_friend_drifting") && r.close >= 52 && r.lastTalkTurn >= 0
                    && turn - Math.Max(r.lastTalkTurn, r.lastHangoutTurn) >= 7)
                .OrderBy(r => Math.Max(r.lastTalkTurn, r.lastHangoutTurn)).ThenByDescending(r => r.close).FirstOrDefault();
            if (drifting != null) Queue("react_friend_drifting", drifting.student);

            // 10. เพื่อนจากบ้านสายวิชาการเข้มงวดกังวลเมื่อเกรดผู้เล่นตก
            if (state.player.study < 42 && !IsEventOnCooldown(state, "react_strict_family_warn", turn))
            {
                var strictFriend = state.relations.FirstOrDefault(r => CanCome(r, "react_strict_family_warn") && r.close >= 45
                    && BuildFamilyTree(state, students[r.student]).AtmosphereKey == "strict_academic");
                if (strictFriend != null) Queue("react_strict_family_warn", strictFriend.student);
            }

            // 11. เพื่อนที่สนิทกำลังมีแผลใจหรือเผชิญวิกฤตหนัก เป็นฝ่ายเดินมาขอที่พึ่งจากเราก่อน
            var inCrisis = state.relations
                .Where(r => CanCome(r, "npc_crisis_reachout") && r.close >= 45 && !r.hadBrokenTrust
                    && (r.npcPain >= 46 || r.situationId == "family_pressure" || r.situationId == "feeling_lonely" || r.situationId == "friend_drama"))
                .OrderByDescending(r => r.npcPain + r.close / 2)
                .FirstOrDefault();
            if (inCrisis != null && rng.Next(100) < 48) Queue("npc_crisis_reachout", inCrisis.student);

            // 12. เพื่อนที่เราเคยช่วยตอนวิกฤตหรือคืนเงินตรงเวลา กลับมาตอบแทนน้ำใจ
            if (rng.Next(100) < 35)
            {
                var grateful = state.relations.FirstOrDefault(r => CanCome(r, "react_gratitude_return")
                    && (r.helpedInCrisis || r.repaidLoans >= 1) && r.close >= 45 && r.trust >= 50);
                if (grateful != null) Queue("react_gratitude_return", grateful.student);
            }
        }

        internal static void AddGroupPopularity(GameState state, int delta, int specificGroup = -1)
        {
            if (delta == 0 || state?.player?.reputation == null) return;
            int maxStudentGroups = Math.Min(CreationCatalog.Groups.Length, state.player.reputation.Length);
            if (specificGroup >= 0 && specificGroup < state.player.reputation.Length)
            {
                state.player.reputation[specificGroup] = Clamp(state.player.reputation[specificGroup] + delta, 0, 100);
                return;
            }
            for (int g = 0; g < maxStudentGroups; g++)
                state.player.reputation[g] = Clamp(state.player.reputation[g] + delta, 0, 100);
        }

        public static SocialEventOutcome ResolvePostTurnEvent(GameState state, string choiceId, int sliderValue)
        {
            var soc = Ensure(state);
            var ev = soc.pendingEvent;
            if (ev == null || !ev.active) return default;
            if (DailyStoryCatalog.Find(ev.eventId) is StoryDef story) return DailyStorySystem.Resolve(state, ev, story, choiceId);

            ev.active = false;
            int turn = state.clock.Turn;
            sliderValue = Clamp(sliderValue, 0, 100);
            float intensity = sliderValue / 100f;

            int myStudentId = state.player?.studentId ?? -1;
            var s1 = ev.primaryStudentId >= 0 && ev.primaryStudentId < state.world.students.Count && ev.primaryStudentId != myStudentId
                ? state.world.students[ev.primaryStudentId] : null;
            var s2 = ev.secondaryStudentId >= 0 && ev.secondaryStudentId < state.world.students.Count && ev.secondaryStudentId != myStudentId
                ? state.world.students[ev.secondaryStudentId] : null;
            var def = SocialCatalog.FindEvent(ev.eventId);
            if (s1 == null && ev.eventId != "hos_depression_support") return default;

            var r1 = s1 != null ? PeopleSystem.FindOrCreateStudentRelation(state, s1) : null;
            if (s1 != null && r1 != null)
            {
                EnsureNpcMind(state, s1, r1);
                if (def == null || def.NeedsFriend) r1.known = true;
            }
            Relation r2 = s2 != null ? PeopleSystem.FindOrCreateStudentRelation(state, s2) : null;
            if (s2 != null && r2 != null) { EnsureNpcMind(state, s2, r2); r2.known = true; }

            var hi = new List<(string, string, bool)>();
            int tone = 1;
            bool failedRoll = false;
            string n1 = s1 != null ? GameText.Nick(s1) : "";
            string n2 = s2 != null ? GameText.Nick(s2) : "";
            var p = state.player;
            var t1 = s1 != null ? new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s1)) : new HashSet<string>();
            var t2 = s2 != null ? new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s2)) : new HashSet<string>();

            int SkillOf(string skillId)
            {
                int idx = Array.IndexOf(GameCatalog.Skills, skillId);
                return p.skills != null && idx >= 0 && idx < p.skills.Length ? p.skills[idx] : 10;
            }
            bool RollCheck(int chancePct, int salt = 0)
            {
                int roll = (int)(Hash(state.seed ^ (0x50C1 + salt * 97), turn, (s1?.id ?? -1) * 31 + StableHash(choiceId)) % 100u);
                return roll < Clamp(chancePct, 10, 92);
            }
            int TeacherRep() => p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length ? p.reputation[GameCatalog.TeacherGroup] : 50;

            void AddHi(string labelKey, int delta, string suffix = "")
            {
                if (delta == 0) return;
                hi.Add((Loc.Get(labelKey), (delta > 0 ? "+" : "") + delta + suffix, delta > 0));
            }
            // ผลแยกตามคนสำหรับการ์ดผลเหตุการณ์ (รวมค่าซ้ำของคนเดียวกันและค่าเดียวกัน)
            var fx = new List<(int who, string dim, int delta)>();
            void AddFx(int who, string dim, int delta)
            {
                if (delta == 0) return;
                int i = fx.FindIndex(e => e.who == who && e.dim == dim);
                if (i >= 0) fx[i] = (who, dim, fx[i].delta + delta);
                else fx.Add((who, dim, delta));
            }
            void ApplyHap(int d) { if (d == 0) return; int a = TurnEngine.AddHappiness(p, d); if (a == 0) return; AddHi("game.stat.happiness", a); AddFx(-1, "happiness", a); }
            void ApplyStudy(int d) { if (d == 0) return; StudyPlan.AddStudy(state, d); AddHi("game.stat.study", d); AddFx(-1, "study", d); }
            void ApplyPop(int d, int grp = -1) { if (d == 0) return; AddGroupPopularity(state, d, grp); AddHi("game.stat.popularity", d); AddFx(-1, "popularity", d); }
            void ApplyRel(Relation r, int dc, int dt, int dr, int dp = 0, int dh = 0)
            {
                if (r == null) return;
                AddClose(r, dc);
                r.trust = Clamp(r.trust + dt, 0, 100);
                r.respect = Clamp(r.respect + dr, 0, 100);
                r.npcPain = Clamp(r.npcPain + dp, 0, 100);
                r.npcHappiness = Clamp(r.npcHappiness + dh, 0, 100);
                if (r == r1) { AddHi("game.people.bar.close", dc); AddHi("game.people.bar.trust", dt); AddHi("game.people.bar.respect", dr); }
                if (r == r1 || r == r2) { AddFx(r.student, "close", dc); AddFx(r.student, "trust", dt); AddFx(r.student, "respect", dr); }
            }
            void AdvanceArc(int flagDelta, bool finishNow = false)
            {
                if (!soc.activeArc.active) return;
                soc.activeArc.branchFlag += flagDelta;
                if (finishNow || soc.activeArc.stage >= 3) soc.activeArc.active = false;
                else { soc.activeArc.stage++; soc.activeArc.nextTurn = turn + 3; }
            }

            // จำค่าของผู้เล่นก่อนเลือก เพื่อแสดงค่าที่เปลี่ยนตรงๆ (เหนื่อย เงิน สุขภาพ ความประพฤติ พลังงาน) ในการ์ดผล
            int fat0 = p.fatigue, money0 = p.money, health0 = p.health, conduct0 = p.conduct, energy0 = p.energy;
            string customResKey = "";

            switch (ev.eventId)
            {
                // ==================== LAYER 1: 8 REACTIVE & NEGOTIATION (Real Trade-offs + Skill/NPC Pushback) ====================
                case "react_debt_confront":
                    var loan = ActiveLoanWith(state, s1.id);
                    if (choiceId == "pay_now" && loan != null && p.money >= loan.amount)
                    {
                        TryRepayLoan(state, s1);
                        ApplyHap(3); ApplyPop(2);
                    }
                    else if (choiceId == "pay_now")
                    {
                        // เงินไม่พอคืน (ปกติหน้าต่างปิดตัวเลือกนี้ไว้แล้ว) ไม่ลงโทษแบบเมินเฉย
                        tone = 0;
                    }
                    else if (choiceId == "apologize_delay")
                    {
                        bool harshNpc = t1.Contains("grudge") || t1.Contains("hot_headed") || t1.Contains("sly");
                        bool ok = RollCheck(42 + r1.trust / 2 + SkillOf("speech") / 2 - (harshNpc ? 22 : 0), 1);
                        if (ok)
                        {
                            if (loan != null) loan.dueTurn = turn + 4;
                            ApplyRel(r1, -2, -4, 1, 4, -2); ApplyHap(-3); tone = 0;
                        }
                        else
                        {
                            failedRoll = true;
                            ApplyRel(r1, -8, -10, -6, 12, -8); ApplyPop(-4); ApplyHap(-6); r1.conflictCount++; tone = -1;
                        }
                    }
                    else
                    {
                        ApplyRel(r1, -10, -14, -10, 16, -12); ApplyPop(-5); ApplyHap(-6); r1.hadBrokenTrust = true; tone = -1;
                    }
                    break;

                case "react_gossip_confront":
                    if (choiceId == "own_up")
                    {
                        bool toughNpc = t1.Contains("grudge") || t1.Contains("hot_headed") || t1.Contains("sensitive_feelings");
                        bool ok = RollCheck(44 + r1.close / 2 + SkillOf("speech") / 2 - (toughNpc ? 24 : 0), 2);
                        if (ok) { ApplyRel(r1, 2, 5, 4, -8, 3); ApplyHap(-3); p.fatigue = Clamp(p.fatigue + 5, 0, 100); tone = 0; }
                        else { failedRoll = true; ApplyRel(r1, -6, -8, -3, 10, -6); ApplyHap(-5); r1.conflictCount++; tone = -1; }
                    }
                    else if (choiceId == "deny_deflect") { ApplyRel(r1, -5, -8, -4, 8, -6); ApplyPop(-2); ApplyHap(-4); tone = -1; }
                    else { ApplyRel(r1, -12, -14, -8, 18, -12); r1.hadRift = true; r1.conflictCount++; ApplyPop(-4); ApplyHap(-5); tone = -1; }
                    break;

                case "react_friend_drifting":
                    if (choiceId == "heart_to_heart") { ApplyRel(r1, 8, 6, 2, -10, 8); p.fatigue = Clamp(p.fatigue + 10, 0, 100); ApplyStudy(-3); ApplyHap(5); soc.socialIsolationStreak = 0; }
                    else if (choiceId == "promise_hangout") { ApplyRel(r1, 4, 3, 1, -4, 4); p.fatigue = Clamp(p.fatigue + 4, 0, 100); ApplyHap(2); soc.socialIsolationStreak = 0; }
                    else { ApplyStudy(4); ApplyRel(r1, -9, -5, -2, 10, -8); ApplyHap(-4); tone = -1; }
                    break;

                case "react_teacher_warning":
                    if (choiceId == "promise_improve")
                    {
                        bool ok = RollCheck(42 + (p.conduct - 70) + (TeacherRep() - 50) + SkillOf("speech") / 2, 3);
                        if (ok)
                        {
                            int target = Clamp(Math.Max(p.study + 8, 48), 45, 72);
                            soc.promises.Add(new PromiseRecord { id = soc.nextConsequenceId++, kind = "teacher_grade", targetStudy = target, negotiatedTurn = turn, deadlineTurn = turn + 6 });
                            ApplyPop(1, GameCatalog.TeacherGroup); ApplyHap(-1); tone = 0;
                        }
                        else
                        {
                            failedRoll = true;
                            soc.detentionUntilTurn = turn + 3;
                            ApplyPop(-3, GameCatalog.TeacherGroup); ApplyHap(-5); tone = -1;
                        }
                    }
                    else if (choiceId == "accept_detention")
                    {
                        soc.detentionUntilTurn = turn + 3; soc.missedHomeworkStreak = 0;
                        ApplyStudy(4); ApplyHap(-6); p.fatigue = Clamp(p.fatigue + 6, 0, 100); ApplyPop(2, GameCatalog.TeacherGroup); tone = 0;
                    }
                    else
                    {
                        soc.detentionUntilTurn = turn + 4;
                        p.conduct = Clamp(p.conduct - 5, 0, 100); ApplyPop(-5, GameCatalog.TeacherGroup); ApplyHap(-6); tone = -1;
                    }
                    break;

                case "react_parent_pressure":
                    if (choiceId == "promise_grades")
                    {
                        bool ok = RollCheck(46 + (p.study - 35) + (p.conduct - 75) / 2 + SkillOf("speech") / 2, 4);
                        if (ok)
                        {
                            int target = Clamp(Math.Max(p.study + 10, 50), 48, 75);
                            soc.promises.Add(new PromiseRecord { id = soc.nextConsequenceId++, kind = "parent_grade", targetStudy = target, negotiatedTurn = turn, deadlineTurn = turn + 6 });
                            ApplyHap(-1); tone = 0;
                        }
                        else
                        {
                            failedRoll = true;
                            soc.allowancePenaltyPct = 20; soc.allowancePenaltyUntilTurn = turn + 4; soc.groundingUntilTurn = turn + 2;
                            ApplyHap(-6); tone = -1;
                        }
                    }
                    else if (choiceId == "accept_cut")
                    {
                        soc.allowancePenaltyPct = 25; soc.allowancePenaltyUntilTurn = turn + 6; soc.groundingUntilTurn = turn + 3;
                        ApplyStudy(2); ApplyHap(-6); tone = 0;
                    }
                    else
                    {
                        soc.allowancePenaltyPct = 35; soc.allowancePenaltyUntilTurn = turn + 8; soc.groundingUntilTurn = turn + 5;
                        ApplyHap(-10); tone = -1;
                    }
                    break;

                case "react_burnout_checkin":
                    if (choiceId == "open_up")
                    {
                        soc.burnoutActive = false; soc.socialIsolationStreak = 0;
                        ApplyHap(12); ApplyStudy(-3); ApplyRel(r1, 6, 6, 2, -6, 6); p.fatigue = Clamp(p.fatigue - 8, 0, 100);
                    }
                    else if (choiceId == "hang_briefly")
                    {
                        soc.burnoutActive = false; soc.socialIsolationStreak = 0;
                        ApplyHap(7); ApplyStudy(-2); p.fatigue = Clamp(p.fatigue + 5, 0, 100); ApplyRel(r1, 4, 3, 1);
                    }
                    else
                    {
                        ApplyStudy(3); ApplyHap(-6); ApplyRel(r1, -5, -4, 0, 6, -4); tone = -1;
                    }
                    break;

                case "react_gratitude_return":
                    if (choiceId == "share_together") { ApplyHap(8); ApplyStudy(-2); ApplyRel(r1, 6, 4, 2, -6, 6); ApplyPop(2); }
                    else if (choiceId == "accept_notes")
                    {
                        ApplyStudy(4); p.fatigue = Clamp(p.fatigue + 4, 0, 100); ApplyRel(r1, -1, 3, 2);
                        soc.intelHints.Add(new IntelHint { kind = "exam_tip", subjectIndex = 0, sourceStudentId = s1.id, createdTurn = turn, expiresTurn = turn + 9 });
                        TurnEngine.AddFeed(state, "Info", "game.soc.feed.intel_exam", "s:" + s1.id);
                    }
                    else { ApplyRel(r1, 1, 2, 4); ApplyHap(2); }
                    break;

                case "react_strict_family_warn":
                    if (choiceId == "study_together") { ApplyStudy(5); ApplyRel(r1, 5, 5, 5); p.fatigue = Clamp(p.fatigue + 10, 0, 100); ApplyHap(-3); tone = 0; }
                    else if (choiceId == "prove_self") { ApplyStudy(4); ApplyRel(r1, 1, 2, 4); p.fatigue = Clamp(p.fatigue + 6, 0, 100); ApplyHap(-2); tone = 0; }
                    else { ApplyRel(r1, -8, -5, -6, 10, -8); ApplyHap(-5); tone = -1; }
                    break;

                case "npc_crisis_reachout":
                    if (choiceId == "stand_by_them")
                    {
                        r1.helpedInCrisis = true;
                        p.energy = Math.Max(0, p.energy - 4);
                        p.fatigue = Clamp(p.fatigue + 9, 0, 100);
                        ApplyStudy(-2);
                        ApplyRel(r1, 8, 10, 5, -22, 12);
                        ApplyHap(6);
                        tone = 1;
                    }
                    else if (choiceId == "practical_aid")
                    {
                        if (p.money >= 30) p.money -= 30;
                        else p.energy = Math.Max(0, p.energy - 3);
                        if (r1.npcPain >= 48) r1.helpedInCrisis = true;
                        ApplyRel(r1, 4, 6, 4, -12, 7);
                        ApplyHap(3);
                        tone = 0;
                    }
                    else
                    {
                        ApplyStudy(3);
                        p.fatigue = Clamp(p.fatigue - 4, 0, 100);
                        ApplyRel(r1, -5, -4, 0, 8, -5);
                        ApplyHap(-2);
                        tone = -1;
                    }
                    break;

                case "clique_invite_player":
                    {
                        int cid = int.TryParse(ev.contextTag, out int parsedCid) ? parsedCid : s1.cliqueId;
                        if (choiceId == "join_primary")
                        {
                            CliqueSystem.TryJoinClique(state, cid, asPrimary: true);
                            ApplyRel(r1, 6, 5, 3, -4, 6); ApplyHap(5); tone = 1;
                        }
                        else if (choiceId == "join_secondary")
                        {
                            CliqueSystem.TryJoinClique(state, cid, asPrimary: false);
                            ApplyRel(r1, 3, 2, 2); ApplyHap(2); tone = 0;
                        }
                        else
                        {
                            ApplyRel(r1, -2, 1, 2); ApplyHap(1); tone = 0;
                        }
                    }
                    break;

                case "clique_loyalty_test":
                    {
                        var parts = (ev.contextTag ?? "").Split('|');
                        int c1 = parts.Length > 0 && int.TryParse(parts[0], out int a1) ? a1 : s1.cliqueId;
                        int c2 = parts.Length > 1 && int.TryParse(parts[1], out int a2) ? a2 : (s2?.cliqueId ?? -1);
                        if (choiceId == "choose_p1")
                        {
                            if (c2 > 0) CliqueSystem.LeaveClique(state, c2, silent: true);
                            soc.doubleAgentSuspicion = 0;
                            ApplyRel(r1, 6, 8, 4); ApplyRel(r2, -10, -14, -6, 12, -10); ApplyHap(-3); tone = 0;
                        }
                        else if (choiceId == "choose_p2")
                        {
                            if (c1 > 0) CliqueSystem.LeaveClique(state, c1, silent: true);
                            soc.doubleAgentSuspicion = 0;
                            ApplyRel(r2, 6, 8, 4); ApplyRel(r1, -10, -14, -6, 12, -10); ApplyHap(-3); tone = 0;
                        }
                        else
                        {
                            bool ok = RollCheck(36 + SkillOf("speech") / 2 + SkillOf("cunning") / 2, 19);
                            if (ok)
                            {
                                soc.doubleAgentSuspicion = 25;
                                ApplyRel(r1, 2, 3, 4); ApplyRel(r2, 2, 3, 4); ApplyHap(3); tone = 1;
                            }
                            else
                            {
                                failedRoll = true;
                                if (c1 > 0) CliqueSystem.LeaveClique(state, c1, silent: true);
                                if (c2 > 0) CliqueSystem.LeaveClique(state, c2, silent: true);
                                soc.doubleAgentSuspicion = 0;
                                ApplyRel(r1, -8, -12, -8, 10, -8); ApplyRel(r2, -8, -12, -8, 10, -8);
                                ApplyPop(-4); ApplyHap(-8); tone = -1;
                            }
                        }
                    }
                    break;

                case "clique_war_flashpoint":
                    {
                        var parts = (ev.contextTag ?? "").Split('|');
                        int c1 = parts.Length > 0 && int.TryParse(parts[0], out int a1) ? a1 : s1.cliqueId;
                        int c2 = parts.Length > 1 && int.TryParse(parts[1], out int a2) ? a2 : (s2?.cliqueId ?? -1);
                        var ca = CliqueSystem.FindClique(state, c1);
                        var cb = CliqueSystem.FindClique(state, c2);
                        if (choiceId == "back_clique")
                        {
                            if (ca != null) { ca.cohesion = Clamp(ca.cohesion + 8, 0, 100); ca.status = Clamp(ca.status + 4, 0, 100); }
                            ApplyRel(r1, 7, 6, 4); ApplyRel(r2, -8, -8, -4, 10, -8); ApplyPop(2); tone = 0;
                        }
                        else if (choiceId == "mediate_peace")
                        {
                            int floatBonus = CliqueSystem.IsPlayerFloater(state) ? 14 : 0;
                            bool ok = RollCheck(40 + SkillOf("speech") / 2 + SkillOf("leadership") / 2 + floatBonus, 21);
                            if (ok)
                            {
                                if (s2 != null)
                                {
                                    var pe = CliqueSystem.GetOrCreateEdge(state, s1.id, s2.id);
                                    pe.bond = Clamp(pe.bond + 22, -100, 100);
                                    pe.tension = Clamp(pe.tension - 24, 0, 100);
                                    CliqueSystem.UpdateEdgeLabel(pe, sameClique: false);
                                }
                                CliqueSystem.RefreshRoomCliqueDiplomacy(state, state.world.playerRoom);
                                ApplyRel(r1, 5, 5, 6); ApplyRel(r2, 5, 5, 6); ApplyPop(5); ApplyHap(5); tone = 1;
                            }
                            else
                            {
                                failedRoll = true;
                                ApplyRel(r1, -4, -3, -2); ApplyRel(r2, -4, -3, -2); ApplyHap(-5); tone = -1;
                            }
                        }
                        else
                        {
                            ApplyStudy(2); ApplyRel(r1, -2, -2, 0); ApplyRel(r2, -2, -2, 0); tone = 0;
                        }
                    }
                    break;

                case "clique_leader_coup":
                    {
                        int cid = int.TryParse(ev.contextTag, out int parsedCid) ? parsedCid : s1.cliqueId;
                        var c = CliqueSystem.FindClique(state, cid);
                        if (choiceId == "back_leader")
                        {
                            if (c != null) c.cohesion = Clamp(c.cohesion + 6, 0, 100);
                            ApplyRel(r1, 7, 7, 4); ApplyRel(r2, -6, -6, -2, 8, -6); tone = 0;
                        }
                        else if (choiceId == "back_challenger")
                        {
                            if (c != null && s2 != null)
                            {
                                s1.cliqueRole = "satellite"; s2.cliqueRole = "leader"; c.leaderId = s2.id;
                                c.cohesion = Clamp(c.cohesion - 6, 15, 100);
                            }
                            ApplyRel(r2, 8, 6, 4); ApplyRel(r1, -9, -10, -4, 12, -8); tone = 0;
                        }
                        else
                        {
                            bool ok = RollCheck(38 + SkillOf("leadership") / 2 + SkillOf("speech") / 2, 23);
                            if (ok && c != null)
                            {
                                s1.cliqueRole = "core"; c.leaderId = p.studentId;
                                if (state.Me != null && soc.playerPrimaryCliqueId == cid) state.Me.cliqueRole = "leader";
                                ApplyRel(r1, 2, 3, 7); ApplyRel(r2, 2, 3, 7); ApplyPop(5); ApplyHap(6); tone = 1;
                            }
                            else
                            {
                                failedRoll = true;
                                ApplyRel(r1, -6, -5, -4); ApplyRel(r2, -6, -5, -4); ApplyHap(-5); tone = -1;
                            }
                        }
                    }
                    break;

                // ==================== LAYER 2: MULTI-TURN MINI-ARC (Skill + Personality Checks) ====================
                case "arc_clique_split_1":
                    if (choiceId == "back_p1") { ApplyRel(r1, 6, 4, 2); ApplyRel(r2, -6, -5, -2, 8, -6); ApplyHap(-2); AdvanceArc(-1); tone = 0; }
                    else if (choiceId == "back_p2") { ApplyRel(r2, 6, 4, 2); ApplyRel(r1, -6, -5, -2, 8, -6); ApplyHap(-2); AdvanceArc(-1); tone = 0; }
                    else
                    {
                        bool hot = t1.Contains("hot_headed") || t2.Contains("hot_headed") || t1.Contains("grudge") || t2.Contains("grudge");
                        bool ok = RollCheck(46 + SkillOf("speech") / 2 + SkillOf("leadership") / 2 - (hot ? 20 : 0), 5);
                        p.fatigue = Clamp(p.fatigue + 6, 0, 100);
                        if (ok) { ApplyRel(r1, 4, 4, 4); ApplyRel(r2, 4, 4, 4); ApplyPop(3); ApplyHap(3); AdvanceArc(+1); }
                        else { failedRoll = true; ApplyRel(r1, -4, -3, -2); ApplyRel(r2, -4, -3, -2); ApplyHap(-4); AdvanceArc(-1); tone = -1; }
                    }
                    break;
                case "arc_clique_split_2":
                    if (choiceId == "host_talk")
                    {
                        bool hot = t1.Contains("hot_headed") || t2.Contains("hot_headed") || t1.Contains("grudge") || t2.Contains("grudge");
                        bool ok = RollCheck(44 + SkillOf("leadership") / 2 + SkillOf("speech") / 2 + soc.activeArc.branchFlag * 12 - (hot ? 20 : 0), 6);
                        p.fatigue = Clamp(p.fatigue + 12, 0, 100);
                        if (ok) { ApplyRel(r1, 5, 6, 5); ApplyRel(r2, 5, 6, 5); ApplyPop(4); ApplyHap(4); AdvanceArc(+2); }
                        else { failedRoll = true; ApplyRel(r1, -5, -5, -3, 8, -6); ApplyRel(r2, -5, -5, -3, 8, -6); ApplyHap(-6); AdvanceArc(-1); tone = -1; }
                    }
                    else if (choiceId == "side_firm") { ApplyRel(r1, 6, 5, 2); ApplyRel(r2, -8, -8, -4, 12, -8); ApplyHap(-3); AdvanceArc(-1); tone = 0; }
                    else { ApplyRel(r1, -3, -3, -2); ApplyRel(r2, -3, -3, -2); ApplyStudy(4); AdvanceArc(0); tone = 0; }
                    break;
                case "arc_clique_split_3":
                    if (choiceId == "reconcile_all")
                    {
                        bool grudge = t1.Contains("grudge") || t2.Contains("grudge");
                        bool ok = RollCheck(46 + SkillOf("leadership") / 2 + SkillOf("speech") / 2 + soc.activeArc.branchFlag * 15 - (grudge ? 22 : 0), 7);
                        p.fatigue = Clamp(p.fatigue + 8, 0, 100);
                        if (ok) { ApplyRel(r1, 9, 8, 8, -12, 10); ApplyRel(r2, 9, 8, 8, -12, 10); ApplyPop(6); ApplyHap(9); AdvanceArc(0, true); }
                        else { failedRoll = true; ApplyRel(r1, -2, -2, 0); ApplyRel(r2, -2, -2, 0); ApplyHap(-5); AdvanceArc(0, true); tone = 0; }
                    }
                    else if (choiceId == "keep_one_close") { ApplyRel(r1, 8, 7, 3); ApplyRel(r2, -6, -6, -4); ApplyHap(1); AdvanceArc(0, true); tone = 0; }
                    else { ApplyRel(r1, -5, -5, -3); ApplyRel(r2, -5, -5, -3); ApplyHap(-4); ApplyStudy(5); AdvanceArc(0, true); tone = -1; }
                    break;

                // ==================== LAYER 3: 8 CLASSROOM / STUDY / SOCIAL EVENTS ====================
                case "secret_overheard":
                    if (choiceId == "comfort")
                    {
                        bool guarded = (t1.Contains("shy") || t1.Contains("loner") || t1.Contains("grudge")) && r1.trust < 45;
                        bool ok = RollCheck(52 + r1.trust / 2 + SkillOf("speech") / 2 - (guarded ? 24 : 0), 8);
                        p.fatigue = Clamp(p.fatigue + 8, 0, 100);
                        if (ok)
                        {
                            int trustGain = 7 + (int)Math.Round((1f - Math.Abs(intensity - 0.4f)) * 5);
                            ApplyRel(r1, 5, trustGain, 2, -(14 + (int)Math.Round(intensity * 10)), 8);
                            r1.sharedSecret = true; r1.helpedInCrisis = true; ApplyStudy(-2); ApplyHap(4);
                            QueueConsequence(state, s1.id, s1.id, turn + 8, "talk_callback", "mn15", "", +4, +5, +3, -6, +6, isSilent: false);
                        }
                        else
                        {
                            failedRoll = true;
                            ApplyRel(r1, -4, -6, -2, 8, -5); ApplyHap(-4); tone = -1;
                        }
                    }
                    else if (choiceId == "quiet_note")
                    {
                        ApplyRel(r1, 3, 5, 2, -8, 4); r1.sharedSecret = true; p.fatigue = Clamp(p.fatigue + 4, 0, 100); ApplyHap(2);
                    }
                    else
                    {
                        ApplyRel(r1, -6, -16, -8, 22, -14); r1.hadBrokenTrust = true;
                        ApplyPop(-3); ApplyHap(-4); tone = -1;
                        // คนที่ผู้เล่นเอาไปเล่าต่อคือเพื่อนอีกคนที่สนิทที่สุด (ไม่ใช่ตัวผู้เล่นเอง) ถ้าไม่มีใช้ข้อความแบบไม่ระบุคน
                        var partner = state.relations
                            .Where(r => r != null && r.known && r.student >= 0 && r.student < state.world.students.Count
                                && r.student != s1.id && r.student != p.studentId)
                            .OrderByDescending(r => r.close).FirstOrDefault();
                        QueueConsequence(state, partner != null ? partner.student : -1, s1.id, turn + 4, "rumor_leak", "mn15", "", -10, -15, -10, +18, -12, isSilent: false);
                    }
                    break;

                case "dilemma_night_before_due":
                    if (choiceId == "comfort_drop_hw")
                    {
                        ApplyRel(r1, 10, 9, 4, -18, 12); r1.helpedInCrisis = true; ApplyStudy(-6); p.fatigue = Clamp(p.fatigue + 12, 0, 100); ApplyHap(6); tone = 0;
                        QueueConsequence(state, s1.id, s1.id, turn + 6, "crisis_bond", ev.eventId, choiceId, +4, +5, +3, -6, +6, isSilent: true);
                    }
                    else if (choiceId == "short_call_study") { ApplyRel(r1, 3, 3, 1, -4, 3); ApplyStudy(1); p.fatigue = Clamp(p.fatigue + 9, 0, 100); ApplyHap(-1); tone = 0; }
                    else { ApplyStudy(6); ApplyRel(r1, -7, -5, 1, 10, -8); ApplyHap(-4); tone = 0; }
                    break;

                case "dilemma_exam_cheat_whisper":
                    if (choiceId == "whisper_answer")
                    {
                        bool ok = RollCheck(50 + SkillOf("cunning") / 2, 9);
                        if (!ok) { failedRoll = true; ApplyStudy(-6); p.conduct = Clamp(p.conduct - 12, 0, 100); ApplyPop(-5, GameCatalog.TeacherGroup); ApplyHap(-9); ApplyRel(r1, 2, 2, -6); tone = -1; }
                        else { ApplyRel(r1, 7, 6, -2); ApplyHap(-2); tone = 0; }
                    }
                    else if (choiceId == "refuse_gently")
                    {
                        bool annoyed = (t1.Contains("hot_headed") || t1.Contains("sly") || r1.close < 35) && !RollCheck(60, 10);
                        if (annoyed) { failedRoll = true; ApplyRel(r1, -5, -3, 2); ApplyStudy(2); ApplyHap(-3); tone = 0; }
                        else { ApplyRel(r1, -2, 3, 5); ApplyStudy(3); ApplyHap(1); tone = 0; }
                    }
                    else { ApplyStudy(5); ApplyRel(r1, -6, -4, 1, 6, -4); ApplyHap(-2); tone = 0; }
                    break;

                case "dilemma_cram_vs_sleep":
                    if (choiceId == "cram_all_night") { ApplyStudy(8); ApplyRel(r1, 6, 5, 3); p.fatigue = Clamp(p.fatigue + 18, 0, 100); p.health = Clamp(p.health - 3, 0, 100); ApplyHap(-5); tone = 0; }
                    else if (choiceId == "timed_review") { ApplyStudy(3); ApplyRel(r1, 3, 2, 2); p.fatigue = Clamp(p.fatigue + 8, 0, 100); ApplyHap(-1); tone = 0; }
                    else { p.fatigue = Clamp(p.fatigue - 16, 0, 100); p.health = Clamp(p.health + 4, 0, 100); ApplyHap(6); ApplyStudy(-2); ApplyRel(r1, -4, -2, 0); tone = 0; }
                    break;

                case "dilemma_share_summary_notes":
                    if (choiceId == "share_free") { ApplyRel(r1, 6, 6, 6); ApplyPop(4); ApplyHap(4); ApplyStudy(-3); tone = 0; }
                    else if (choiceId == "trade_study_group") { ApplyStudy(4); ApplyRel(r1, 4, 3, 4); p.fatigue = Clamp(p.fatigue + 10, 0, 100); ApplyHap(-2); tone = 0; }
                    else { ApplyStudy(6); p.fatigue = Clamp(p.fatigue - 4, 0, 100); ApplyRel(r1, -5, -4, -3); ApplyPop(-3); ApplyHap(-2); tone = 0; }
                    break;

                case "sol_forgot_pe_kit":
                    if (choiceId == "share_spare") { ApplyRel(r1, 7, 6, 4, -8, 6); p.health = Clamp(p.health - 3, 0, 100); p.fatigue = Clamp(p.fatigue + 6, 0, 100); ApplyHap(4); ApplyPop(3); tone = 0; }
                    else if (choiceId == "cover_teacher")
                    {
                        bool ok = RollCheck(42 + SkillOf("cunning") / 2 + SkillOf("speech") / 2, 11);
                        if (ok) { ApplyRel(r1, 6, 5, 2); p.fatigue = Clamp(p.fatigue + 8, 0, 100); ApplyStudy(-1); ApplyHap(3); tone = 0; }
                        else { failedRoll = true; p.fatigue = Clamp(p.fatigue + 14, 0, 100); p.conduct = Clamp(p.conduct - 4, 0, 100); ApplyPop(-4, GameCatalog.TeacherGroup); ApplyHap(-5); tone = -1; }
                    }
                    else { p.health = Clamp(p.health + 4, 0, 100); ApplyStudy(2); ApplyRel(r1, -4, -3, 1); ApplyHap(-2); tone = 0; }
                    break;

                case "sol_classroom_duty":
                    if (choiceId == "stay_help_clean") { ApplyRel(r1, 6, 6, 5); p.fatigue = Clamp(p.fatigue + 10, 0, 100); ApplyStudy(-2); ApplyPop(4); ApplyPop(3, GameCatalog.TeacherGroup); ApplyHap(-2); tone = 0; }
                    else if (choiceId == "split_fair") { ApplyRel(r1, 3, 3, 3); p.fatigue = Clamp(p.fatigue + 5, 0, 100); ApplyPop(2); tone = 0; }
                    else
                    {
                        ApplyStudy(4); p.fatigue = Clamp(p.fatigue - 6, 0, 100);
                        ApplyRel(r1, -6, -6, -5); ApplyPop(-4); ApplyHap(-2); tone = -1;
                        QueueConsequence(state, s1.id, s1.id, turn + 4, "grudge_flare", ev.eventId, choiceId, -2, -3, -2, +5, -4, isSilent: true);
                    }
                    break;

                case "sol_seat_swap_drama":
                    if (choiceId == "sit_with_friend")
                    {
                        StudyPlan.Ensure(state).seatZone = StudyPlan.SeatMiddle;
                        StudyPlan.RefreshStudyEnergy(state);
                        ApplyRel(r1, 8, 5, 1); ApplyHap(6); ApplyStudy(-4); ApplyPop(-2, GameCatalog.TeacherGroup); tone = 0;
                    }
                    else if (choiceId == "sit_front_study")
                    {
                        StudyPlan.Ensure(state).seatZone = StudyPlan.SeatFront;
                        StudyPlan.RefreshStudyEnergy(state);
                        ApplyStudy(5); ApplyPop(3, GameCatalog.TeacherGroup); ApplyRel(r1, -4, 0, 3); p.fatigue = Clamp(p.fatigue + 4, 0, 100); ApplyHap(-3); tone = 0;
                    }
                    else { ApplyRel(r1, -2, 1, 1); ApplyPop(2); ApplyHap(-1); tone = 0; }
                    break;

                case "npc_ask_study_help":
                    if (choiceId == "coach_patiently")
                    {
                        bool ok = RollCheck(35 + p.study, 17);
                        if (ok)
                        {
                            r1.tutorSessions++;
                            r1.subjectSparks++;
                            p.fatigue = Clamp(p.fatigue + 8, 0, 100);
                            ApplyStudy(2);
                            ApplyRel(r1, 5, 6, 8, -4, 6);
                            ApplyHap(4);
                            tone = 1;
                        }
                        else
                        {
                            failedRoll = true;
                            p.fatigue = Clamp(p.fatigue + 8, 0, 100);
                            ApplyStudy(-1);
                            ApplyRel(r1, 2, 1, -3, 2, -2);
                            ApplyHap(-3);
                            tone = -1;
                        }
                    }
                    else if (choiceId == "swap_secrets_study")
                    {
                        r1.sharedSecret = true;
                        r1.deepTopicsCount++;
                        p.fatigue = Clamp(p.fatigue + 5, 0, 100);
                        ApplyRel(r1, 5, 8, 2, -6, 6);
                        ApplyHap(4);
                        tone = 0;
                    }
                    else
                    {
                        ApplyStudy(4);
                        p.fatigue = Clamp(p.fatigue - 4, 0, 100);
                        ApplyRel(r1, -3, -2, 1);
                        ApplyHap(-1);
                        tone = 0;
                    }
                    break;

                default:
                    int r1Close0 = r1?.close ?? 0, r1Trust0 = r1?.trust ?? 0;
                    if (HostilitySystem.TryResolveHostilityEvent(state, ev, choiceId, s1, s2, r1, r2, out string hResKey, out int hTone))
                    {
                        customResKey = hResKey;
                        tone = hTone;
                        if (s1 != null && r1 != null)
                        {
                            AddFx(r1.student, "close", r1.close - r1Close0);
                            AddFx(r1.student, "trust", r1.trust - r1Trust0);
                            SyncRelationExtremesAndStatuses(state, s1, r1);
                        }
                    }
                    break;
            }

            if (s1 != null && r1 != null && (def == null || def.NeedsFriend))
            {
                RecordMemory(state, r1, "event", ev.eventId, choiceId, sliderValue, 50, s2?.id ?? -1, 50,
                    tone > 0 ? 28 : tone < 0 ? -28 : 4, true,
                    "game.soc.mem.event." + ev.eventId, "s:" + s1.id, s2 != null ? "s:" + s2.id : "");
                SyncRelationExtremesAndStatuses(state, s1, r1);
            }
            if (s2 != null && r2 != null) SyncRelationExtremesAndStatuses(state, s2, r2);

            string feedKey = "game.soc.feed.ev." + ev.eventId;
            if (Loc.Get(feedKey) != feedKey)
            {
                if (s1 != null)
                    TurnEngine.AddFeed(state, tone < 0 ? "FaceWarn" : "Users", feedKey, "s:" + s1.id, s2 != null ? "s:" + s2.id : "");
                else
                    TurnEngine.AddFeed(state, tone < 0 ? "FaceWarn" : "Heart", feedKey);
            }

            string resKey = !string.IsNullOrEmpty(customResKey) ? customResKey : "game.soc.ev." + ev.eventId + ".res." + choiceId;
            string failKey = resKey + ".fail";
            string resolvedKey = failedRoll && Loc.Get(failKey) != failKey ? failKey : resKey;
            string headline = Loc.Format(resolvedKey, n1, n2);
            AddFx(-1, "fatigue", p.fatigue - fat0);
            AddFx(-1, "money", p.money - money0);
            AddFx(-1, "health", p.health - health0);
            AddFx(-1, "conduct", p.conduct - conduct0);
            AddFx(-1, "energy", p.energy - energy0);
            fx.RemoveAll(e => e.delta == 0);
            return new SocialEventOutcome(headline, "", tone, "", hi, fx, resolvedKey);
        }

        static string BuildStatusTransitionNote(string oc, string nc, string ot, string nt, string orr, string nr)
        {
            // ประโยคเดียวต่อค่า เช่น "ความสนิทเปลี่ยนเป็นเพื่อนกัน" เปลี่ยนหลายค่าพร้อมกันขึ้นค่าละบรรทัด
            var changes = new List<string>();
            if (!string.IsNullOrEmpty(nc) && oc != nc)
                changes.Add(Loc.Format("game.soc.status_changed", Loc.Get("game.people.bar.close"), StatusName("close", nc)));
            if (!string.IsNullOrEmpty(nt) && ot != nt)
                changes.Add(Loc.Format("game.soc.status_changed", Loc.Get("game.people.bar.trust"), StatusName("trust", nt)));
            if (!string.IsNullOrEmpty(nr) && orr != nr)
                changes.Add(Loc.Format("game.soc.status_changed", Loc.Get("game.people.bar.respect"), StatusName("respect", nr)));
            return string.Join("\n", changes);
        }

        static int BitIndexOf(int mask)
        {
            for (int i = 0; i < 6; i++) if (mask == (1 << i)) return i;
            return 0;
        }

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= (uint)(a + 17) * 0x85EBCA6Bu;
                h = (h ^ (h >> 15)) * 0xC2B2AE35u;
                h ^= (uint)(b + 4099) * 0x27D4EB2Fu;
                h ^= h >> 16;
                return h;
            }
        }

        static double Sq(double x) => x * x;
        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
