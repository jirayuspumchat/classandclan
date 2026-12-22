using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบจัดการข้อมูลตัวละคร NPC 3,600 คน คลัง NPC สำรอง และครู:
    /// อารมณ์ประจำวัน รูปลักษณ์ Chibi เชิงกำหนด บุคลิกภาพ (ข้อดี/ข้อเสีย) การโต้ตอบ ปลดล็อกข้อมูล และกิจกรรมรายวัน
    /// </summary>
    public static class PeopleSystem
    {
        public readonly struct MoodInfo
        {
            public readonly string Id;
            public readonly string Emoji;
            public MoodInfo(string id, string emoji) { Id = id; Emoji = emoji; }
        }

        public readonly struct InteractResult
        {
            public readonly bool Ok;
            public readonly string Message;
            public readonly string UnlockedLabel;
            /// <summary>ใช้พลังงานและค่าความสัมพันธ์เปลี่ยนแล้ว (ต้องเซฟ) แม้ผลจะไม่ดีก็ตาม</summary>
            public readonly bool Acted;
            public InteractResult(bool ok, string msg, string unlocked) : this(ok, msg, unlocked, ok) { }
            public InteractResult(bool ok, string msg, string unlocked, bool acted) { Ok = ok; Message = msg; UnlockedLabel = unlocked; Acted = acted; }
        }

        public readonly struct TraitDetail
        {
            public readonly string Id;
            public readonly string Kind;      // pros · cons · life
            public readonly string DomainKey; // game.people.{kind}.{domain}
            public TraitDetail(string id, string kind, string domainKey)
            {
                Id = id; Kind = kind; DomainKey = domainKey;
            }
        }

        public readonly struct NpcDailyStats
        {
            public readonly int Study, Happiness, Popularity, Energy;
            public readonly string DoingNow;
            public NpcDailyStats(int study, int happiness, int popularity, int energy, string doingNow)
            {
                Study = study; Happiness = happiness; Popularity = popularity; Energy = energy; DoingNow = doingNow;
            }
        }

        public sealed class ActivityItem
        {
            public string Icon;
            public string Text;
            public bool Highlight;
        }

        public sealed class ActivityDay
        {
            public int Week, Day;
            public bool IsToday;
            public List<ActivityItem> Items = new List<ActivityItem>();
        }

        public const int BitTraits = 1 << 0;   // นิสัยพื้นฐาน
        public const int BitPros = 1 << 1;     // ข้อดีและจุดแข็ง
        public const int BitCons = 1 << 2;     // ข้อเสียและจุดอ่อน
        public const int BitClub = 1 << 3;     // ชมรม ความชอบ และสไตล์
        public const int BitMotive = 1 << 4;   // แรงจูงใจและจุดยืนสภาฯ
        public const int BitSecret = 1 << 5;   // มุมลับและเกร็ดส่วนตัว
        public const int AllBitsMask = 63;

        public static readonly MoodInfo[] Moods =
        {
            new MoodInfo("happy", "😊"),
            new MoodInfo("excited", "😄"),
            new MoodInfo("focused", "📚"),
            new MoodInfo("fired_up", "🔥"),
            new MoodInfo("calm", "😌"),
            new MoodInfo("neutral", "😐"),
            new MoodInfo("sleepy", "😴"),
            new MoodInfo("stressed", "😤"),
            // อารมณ์แย่หลากหลายรูปแบบ (Hostility Patch)
            new MoodInfo("annoyed", "😒"),
            new MoodInfo("angry", "😠"),
            new MoodInfo("furious", "🤬"),
            new MoodInfo("hurt", "😢"),
            new MoodInfo("down", "😞"),
            new MoodInfo("anxious_fear", "😰"),
            new MoodInfo("depressed", "🥀"),
        };

        // ================= การจำแนกนิสัย ข้อดี ข้อเสีย และไลฟ์สไตล์ (100 นิสัยครบ) =================

        public static readonly string[] StrengthTraits =
        {
            "confident", "listener", "loyal_bro", "sociable", "funny", "considerate", "expressive", "leader", "secret_keeper", "kind", "compromising",
            "diligent", "good_memory", "observant", "attentive", "planner", "meticulous", "quick_witted", "hands_on", "perfectionist", "team_player",
            "calm", "optimist", "steady", "brave", "patient", "cheerful", "good_mood", "easygoing", "resilient",
            "honest", "fair", "selfless", "promise_keeper", "rule_follower", "humble", "grateful", "idealist", "pragmatic", "forgiving", "thrifty", "volunteer",
            "good_looking", "health_nut", "curious",
        };

        public static readonly string[] WeaknessTraits =
        {
            "shy", "loner", "clingy", "cold", "gossip", "competitive",
            "lazy", "forgetful", "procrastinator", "impulsive", "short_focus", "careless",
            "anxious", "hot_headed", "sensitive_feelings", "pessimist", "emotional", "jumpy", "timid", "easily_bored", "grumpy", "overthinker", "quiet",
            "sly", "selfish", "rule_breaker", "show_off", "clannish", "jealous", "grudge", "big_spender", "sleepyhead", "superstitious",
        };

        public static readonly string[] LifestyleTraits =
        {
            "talkative", "serious", "follower", "nerd", "slow_steady", "theorist", "hyper", "social_media",
            "animal_lover", "foodie", "gamer", "bookworm", "fashionista", "artsy", "music_lover", "sporty",
            "homebody", "traveler", "series_addict", "home_cook", "nature_lover", "techie",
        };

        static readonly Dictionary<string, (string kind, string domain)> TraitClassification = BuildTraitClassification();

        static Dictionary<string, (string kind, string domain)> BuildTraitClassification()
        {
            var d = new Dictionary<string, (string, string)>();
            void Reg(string kind, string domain, params string[] ids)
            {
                foreach (var id in ids) d[id] = (kind, $"game.people.{kind}.{domain}");
            }

            Reg("pros", "social", "confident", "sociable", "expressive", "funny");
            Reg("pros", "warm", "considerate", "listener", "kind", "compromising");
            Reg("pros", "loyal", "loyal_bro", "secret_keeper", "promise_keeper", "grateful");
            Reg("pros", "selfless", "selfless", "volunteer");
            Reg("pros", "leader", "leader", "brave", "resilient");
            Reg("pros", "fair", "fair", "honest", "rule_follower");
            Reg("pros", "study", "diligent", "planner", "team_player", "hands_on");
            Reg("pros", "memory", "good_memory", "observant", "attentive", "quick_witted");
            Reg("pros", "craft", "meticulous", "perfectionist", "curious");
            Reg("pros", "mind", "calm", "steady", "patient", "pragmatic", "thrifty");
            Reg("pros", "bright", "optimist", "cheerful", "good_mood", "easygoing", "humble", "forgiving", "idealist");
            Reg("pros", "charm", "good_looking", "health_nut");

            Reg("cons", "shy", "shy", "loner", "timid", "quiet");
            Reg("cons", "clingy", "clingy", "cold", "clannish");
            Reg("cons", "drama", "gossip", "competitive", "jealous", "grudge");
            Reg("cons", "study", "lazy", "procrastinator", "short_focus", "sleepyhead");
            Reg("cons", "careless", "forgetful", "impulsive", "careless");
            Reg("cons", "temper", "hot_headed", "emotional", "grumpy", "easily_bored");
            Reg("cons", "anxious", "anxious", "sensitive_feelings", "pessimist", "jumpy", "overthinker");
            Reg("cons", "sly", "sly", "selfish", "rule_breaker", "show_off", "big_spender", "superstitious");

            Reg("life", "study", "nerd", "slow_steady", "theorist", "bookworm", "techie");
            Reg("life", "active", "hyper", "sporty", "traveler", "nature_lover");
            Reg("life", "creative", "artsy", "music_lover", "fashionista");
            Reg("life", "chill", "talkative", "serious", "follower", "social_media", "animal_lover", "foodie", "gamer", "homebody", "series_addict", "home_cook");
            return d;
        }

        public static TraitDetail DescribeTrait(string traitId)
        {
            if (!string.IsNullOrEmpty(traitId) && TraitClassification.TryGetValue(traitId, out var meta))
                return new TraitDetail(traitId, meta.kind, meta.domain);
            return new TraitDetail(traitId ?? "", "life", "game.people.life.chill");
        }

        // ================= การสร้างบุคลิก ข้อดี ข้อเสีย MBTI และชมรมให้ NPC =================

        public static void AssignPersonality(Random rng, Student s, string roomKind)
        {
            SocialSystem.AssignCoherentPersonality(rng, s, roomKind);
        }

        static bool CanAddTrait(List<string> list, string candidate)
        {
            if (string.IsNullOrEmpty(candidate) || list.Contains(candidate)) return false;
            foreach (var o in CreationCatalog.Opposites)
                if ((o.a == candidate && list.Contains(o.b)) || (o.b == candidate && list.Contains(o.a)))
                    return false;
            return true;
        }

        public static string InferMbti(Random rng, Student s)
        {
            if (s == null) return "ISFP";
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";
            var ts = new HashSet<string>(s.traits ?? Array.Empty<string>());

            int eScore = (grp == "jock" || grp == "activist" || grp == "troll" ? 2 : -1)
                + (ts.Contains("sociable") || ts.Contains("talkative") || ts.Contains("expressive") ? 2 : 0)
                - (ts.Contains("shy") || ts.Contains("loner") || ts.Contains("quiet") ? 2 : 0);
            int nScore = (grp == "artist" || grp == "activist" || grp == "nerd" ? 1 : -1)
                + (ts.Contains("curious") || ts.Contains("theorist") || ts.Contains("idealist") || ts.Contains("artsy") ? 2 : 0)
                - (ts.Contains("hands_on") || ts.Contains("pragmatic") || ts.Contains("sporty") ? 2 : 0);
            int tScore = (grp == "nerd" || grp == "troll" ? 1 : -1)
                + (ts.Contains("serious") || ts.Contains("fair") || ts.Contains("planner") || ts.Contains("nerd") ? 2 : 0)
                - (ts.Contains("kind") || ts.Contains("emotional") || ts.Contains("considerate") || ts.Contains("sensitive_feelings") ? 2 : 0);
            int jScore = (grp == "nerd" || s.study >= 72 ? 1 : -1)
                + (ts.Contains("planner") || ts.Contains("rule_follower") || ts.Contains("meticulous") || ts.Contains("diligent") ? 2 : 0)
                - (ts.Contains("impulsive") || ts.Contains("procrastinator") || ts.Contains("rule_breaker") || ts.Contains("easygoing") ? 2 : 0);

            char c0 = eScore + (rng.Next(3) - 1) >= 0 ? 'E' : 'I';
            char c1 = nScore + (rng.Next(3) - 1) >= 0 ? 'N' : 'S';
            char c2 = tScore + (rng.Next(3) - 1) >= 0 ? 'T' : 'F';
            char c3 = jScore + (rng.Next(3) - 1) >= 0 ? 'J' : 'P';
            return new string(new[] { c0, c1, c2, c3 });
        }

        public static string InferClub(Random rng, Student s)
        {
            if (s == null) return CreationCatalog.Activities[rng.Next(CreationCatalog.Activities.Length)];
            var ts = new HashSet<string>(s.traits ?? Array.Empty<string>());
            if (ts.Contains("techie")) return rng.Next(2) == 0 ? "coding" : "gaming";
            if (ts.Contains("nerd") || ts.Contains("bookworm")) return rng.Next(2) == 0 ? "reading" : "coding";
            if (ts.Contains("sporty")) return new[] { "football", "basketball", "swimming" }[rng.Next(3)];
            if (ts.Contains("artsy")) return rng.Next(2) == 0 ? "drawing" : "photography";
            if (ts.Contains("music_lover")) return rng.Next(3) == 0 ? "dancing" : rng.Next(2) == 0 ? "singing" : "instrument";
            if (ts.Contains("gamer")) return rng.Next(3) == 0 ? "manga" : "gaming";
            if (ts.Contains("social_media")) return rng.Next(2) == 0 ? "making_clips" : "photography";
            if (ts.Contains("volunteer") || ts.Contains("selfless")) return "volunteering";
            if (ts.Contains("home_cook") || ts.Contains("foodie")) return "cooking";
            if (ts.Contains("sleepyhead") || ts.Contains("lazy")) return "napping";

            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";
            switch (grp)
            {
                case "nerd": return new[] { "reading", "coding", "manga", "movies" }[rng.Next(4)];
                case "jock": return new[] { "football", "basketball", "swimming" }[rng.Next(3)];
                case "artist": return new[] { "drawing", "instrument", "singing", "photography", "dancing" }[rng.Next(5)];
                case "activist": return new[] { "volunteering", "making_clips", "photography", "reading" }[rng.Next(4)];
                case "troll": return new[] { "gaming", "making_clips", "napping", "manga" }[rng.Next(4)];
                default: return CreationCatalog.Activities[rng.Next(CreationCatalog.Activities.Length)];
            }
        }

        public static string[] EffectiveTraitsOf(GameState state, Student s) =>
            s?.growth?.personality?.combined ?? BaseTraitsOf(state, s);

        internal static string[] BaseTraitsOf(GameState state, Student s)
        {
            if (s == null) return Array.Empty<string>();
            if (s.traits != null && s.traits.Length > 0) return s.traits;
            if (state?.placed == true && s.id == state.player.studentId && state.character?.traits != null)
                return state.character.traits.ToArray();
            // สำหรับเซฟเก่าหรือตัวละครที่ยังไม่มี traits ในหน่วยความจำ ให้สังเคราะห์เชิงกำหนดโดยไม่แก้เซฟ
            var clone = new Student { id = s.id, group = s.group, study = s.study, room = s.room };
            var rng = new Random(unchecked((state?.seed ?? 1) * 92821 + s.id * 499));
            var r = RoomOf(state, s);
            AssignPersonality(rng, clone, r?.kind ?? "regular");
            return clone.traits;
        }

        public static string EffectiveMbtiOf(GameState state, Student s)
        {
            if (s == null) return "ISFP";
            if (!string.IsNullOrEmpty(s.mbti)) return s.mbti;
            var rng = new Random(unchecked((state?.seed ?? 1) * 19381 + s.id * 313));
            return InferMbti(rng, s);
        }

        public static string EffectiveClubOf(GameState state, Student s)
        {
            if (s == null) return "";
            // NPC ยังไม่มีระบบเลือกชมรมของตัวเองในตอนนี้ ปล่อยเป็นค่าว่างหากไม่ได้กำหนดไว้
            return s.club ?? "";
        }

        // ================= แคชรูปลักษณ์รายเทิร์น =================

        static int _cachedSeed = int.MinValue;
        static int _cachedTurn = int.MinValue;
        static readonly Dictionary<int, CharacterData> BaseStudentLooks = new Dictionary<int, CharacterData>();
        static readonly Dictionary<int, CharacterData> TurnStudentLooks = new Dictionary<int, CharacterData>();
        static readonly Dictionary<int, string> TurnStudentMood = new Dictionary<int, string>();
        static readonly Dictionary<int, CharacterData> BaseTeacherLooks = new Dictionary<int, CharacterData>();
        static readonly Dictionary<int, CharacterData> TurnTeacherLooks = new Dictionary<int, CharacterData>();

        // ล้างแคชตอนเริ่มเล่นใหม่ใน Editor (ปิด Domain Reload แล้ว static ไม่ถูกล้างเอง)
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLookCache()
        {
            _cachedSeed = int.MinValue;
            _cachedTurn = int.MinValue;
            BaseStudentLooks.Clear();
            TurnStudentLooks.Clear();
            TurnStudentMood.Clear();
            BaseTeacherLooks.Clear();
            TurnTeacherLooks.Clear();
        }

        static void EnsureCache(GameState state)
        {
            int turn = state.clock?.Turn ?? 0;
            if (state.seed != _cachedSeed)
            {
                _cachedSeed = state.seed;
                _cachedTurn = turn;
                BaseStudentLooks.Clear();
                TurnStudentLooks.Clear();
                TurnStudentMood.Clear();
                BaseTeacherLooks.Clear();
                TurnTeacherLooks.Clear();
            }
            else if (turn != _cachedTurn)
            {
                _cachedTurn = turn;
                TurnStudentLooks.Clear();
                TurnStudentMood.Clear();
                TurnTeacherLooks.Clear();
            }
        }

        // ================= อารมณ์ประจำวัน & ชีวิตชีวา =================

        public static MoodInfo MoodOf(GameState state, Student s) => ResolveMood(state, s, true);

        static MoodInfo ResolveMood(GameState state, Student s, bool includeLifeContext)
        {
            if (s == null) return Moods[5];
            int turn = state.clock?.Turn ?? 0;
            if (s.id == state.player.studentId)
            {
                var p = state.player;
                if (p.depressed) return Moods[14]; // depressed
                bool hasReason = !string.IsNullOrEmpty(p.badMoodReason) && p.badMoodUntilTurn >= turn;
                if (p.happiness <= 14) return Moods[14]; // depressed / critical low
                if (p.happiness < 24)
                {
                    if (hasReason && p.badMoodReason == "angry") return Moods[10]; // furious
                    if (hasReason && (p.badMoodReason == "insulted" || p.badMoodReason == "bullied")) return Moods[11]; // hurt
                    if (hasReason && p.badMoodReason == "ostracized") return Moods[13]; // anxious_fear
                    return Moods[12]; // down
                }
                if (p.happiness < GameCatalog.StatWarnBelow)
                {
                    if (hasReason && p.badMoodReason == "angry") return Moods[9]; // angry
                    if (hasReason && p.badMoodReason == "bullied") return Moods[13]; // anxious_fear
                    if (hasReason && p.badMoodReason == "insulted") return Moods[11]; // hurt
                    return Moods[8]; // annoyed
                }
                if (hasReason && p.badMoodReason == "angry" && p.happiness < 52) return Moods[9]; // angry
                if (p.health < GameCatalog.StatCritBelow || p.energy <= 10 || p.fatigue >= 70) return Moods[6]; // sleepy
                if (p.health < GameCatalog.StatWarnBelow ||
                    p.study < GameCatalog.StatWarnBelow || TurnEngine.Popularity(state) < GameCatalog.StatWarnBelow)
                    return Moods[7]; // stressed
                if (p.happiness >= 75) return Moods[1];                 // excited
                if (p.happiness >= 55) return Moods[0];                 // happy
                if (p.study >= 70) return Moods[2];                     // focused
                return Moods[4];                                        // calm
            }

            if (s.depressed) return Moods[14]; // depressed

            var rel = FindStudentRelation(state, s.id);
            if (rel != null)
            {
                if (rel.tagTerrified) return Moods[13]; // anxious_fear (ป้ายเหยื่อที่หวาดกลัว)
                if (rel.hate >= HostilitySystem.HateEnemy) return Moods[10]; // furious (ระดับศัตรู)
                if (rel.hate >= HostilitySystem.HateHostile) return Moods[9];  // angry (ระดับเป็นปรปักษ์)
                if (rel.mindInit)
                {
                    if (rel.npcPain >= 62 || rel.situationId == "hurt_by_player") return Moods[11]; // hurt
                    if (rel.npcHappiness <= 18) return Moods[12];                                   // down
                    if (rel.hate >= 24) return Moods[8];                                            // annoyed
                    if (rel.npcStress >= 68 || rel.situationId == "exam_crunch") return Moods[7];   // stressed
                    if (rel.situationId == "sleep_deprived") return Moods[6];                       // sleepy
                }
                else if (rel.hate >= 24) return Moods[8]; // annoyed
            }

            // A real problem or sustained stress takes precedence over upbeat memories and daily flavor.
            if (includeLifeContext)
            {
                switch (s.problem)
                {
                    case "depressed": return Moods[14];
                    case "bullied": return Moods[13];
                    case "worried_exam":
                    case "burned_out": return Moods[7];
                    case "failed_exam":
                    case "fight":
                    case "lonely":
                    case "left_out":
                    case "heartbroken": return Moods[12];
                }
                if (s.stress >= 70) return Moods[7];
                if (s.lifeInit != 0 && s.mood <= 35) return Moods[12];
            }
            if (rel != null && rel.mindInit)
            {
                if (rel.situationId == "inspired") return Moods[3];
                if (rel.situationId == "proud_moment" || rel.npcHappiness >= 82) return Moods[1];
                if (rel.npcHappiness >= 66) return Moods[0];
                if (rel.npcHappiness <= 32) return Moods[12];
                if (rel.npcHappiness <= 42) return Moods[8];
            }
            if (s.lifeInit != 0 && s.mood <= 20) return Moods[12];
            if (s.problem == "bullied") return Moods[13];
            if (s.problem == "depressed") return Moods[14];
            if (includeLifeContext && (NpcLifeSystem.PositiveInteractionThisTurn(rel, turn) != null ||
                NpcLifeSystem.HasRecentFeeling(s, turn))) return Moods[0];

            uint roll = Hash(state.seed, turn, s.id) % 100u;
            string group = s.group >= 0 && s.group < CreationCatalog.Groups.Length
                ? CreationCatalog.Groups[s.group]
                : "ordinary";
            bool campaignWindow = state.clock != null && state.clock.week >= 2 && state.clock.week <= 6;

            if (s.party >= 0 && campaignWindow && roll < 22) return Moods[3]; // fired_up
            if (group == "nerd" && roll < 32) return Moods[2];                  // focused
            if ((group == "jock" || group == "activist") && roll < 26) return Moods[1]; // excited
            if (group == "troll" && roll < 22) return Moods[3];                 // fired_up
            if (state.clock != null && state.clock.day == 0 && roll < 24) return Moods[6]; // Monday sleepy
            if (state.clock != null && state.clock.day == 2 && roll < 30) return Moods[0]; // Friday happy

            uint idx = Hash(state.seed ^ 0x517cc1b7, turn, s.id) % 8u;
            return Moods[idx];
        }

        public static MoodInfo MoodOf(GameState state, Teacher t)
        {
            if (t == null) return Moods[5];
            int turn = state.clock?.Turn ?? 0;
            uint roll = Hash(state.seed, turn, -1000 - t.id) % 100u;
            switch (t.temper)
            {
                case "kind": return roll < 50 ? Moods[0] : Moods[4];
                case "strict": return roll < 45 ? Moods[2] : roll < 75 ? Moods[7] : Moods[5];
                case "lazy": return roll < 45 ? Moods[6] : Moods[4];
                case "idealist": return roll < 45 ? Moods[3] : Moods[2];
                case "fresh": return roll < 45 ? Moods[1] : Moods[0];
                case "retiring": return roll < 50 ? Moods[4] : Moods[5];
                default: return Moods[roll % (uint)Moods.Length];
            }
        }

        public static string DailyQuoteOf(GameState state, Student s, Relation rel)
        {
            if (s == null) return "";
            if (s.id == state.player.studentId) return Loc.Get("game.people.quote.me");
            var mood = MoodOf(state, s);
            int turn = state.clock?.Turn ?? 0;
            uint variant = Hash(state.seed ^ 0x1234abcd, turn, s.id) % 2u;

            if (s.depressed)
                return Loc.Get("game.people.quote.mood_depressed");
            if (rel != null && rel.known && rel.tagTerrified)
                return Loc.Get("game.people.quote.terrified");
            if (rel != null && rel.known && rel.hate >= HostilitySystem.HateEnemy)
                return Loc.Get("game.people.quote.hate_extreme");
            if (rel != null && rel.known && rel.hate >= 35)
                return Loc.Get("game.people.quote.hate_mid");
            if (rel != null && rel.known && rel.close >= 70 && rel.hate < 25)
                return Loc.Format("game.people.quote.close_" + variant, GameText.Nick(s));
            if (rel != null && rel.known && rel.close < 10)
                return Loc.Get("game.people.quote.dislike");

            string group = s.group >= 0 && s.group < CreationCatalog.Groups.Length
                ? CreationCatalog.Groups[s.group]
                : "ordinary";
            if (mood.Id == "sleepy" || mood.Id == "stressed" || mood.Id == "fired_up"
                || mood.Id == "annoyed" || mood.Id == "angry" || mood.Id == "furious"
                || mood.Id == "hurt" || mood.Id == "down" || mood.Id == "anxious_fear" || mood.Id == "depressed")
                return Loc.Get("game.people.quote.mood_" + mood.Id);

            if (rel != null && rel.mindInit && !string.IsNullOrEmpty(rel.situationId) && rel.situationId != "normal")
                return Loc.Get("game.soc.sit.quote." + rel.situationId);

            string clubId = EffectiveClubOf(state, s);
            string clubText = !string.IsNullOrEmpty(clubId) ? ClubCatalog.DisplayName(clubId) : Loc.Get("game.soc.club_none_short");
            return Loc.Format("game.people.quote.grp_" + group + "_" + variant, clubText);
        }

        public static string DailyQuoteOf(GameState state, Teacher t)
        {
            if (t == null) return "";
            int turn = state.clock?.Turn ?? 0;
            uint variant = Hash(state.seed ^ 0x77aa3311, turn, -1000 - t.id) % 2u;
            return Loc.Get("game.people.tquote." + t.temper + "_" + variant);
        }

        public static string SecretQuirkOf(GameState state, Student s)
        {
            if (s == null) return "";
            uint roll = Hash(state?.seed ?? 1, 77, s.id) % 8u;
            if (s.origin == "muslim" && roll < 2)
                return Loc.Get("game.people.quirk.origin_muslim");
            if (s.origin == "lukkhrueng" && roll < 2)
                return Loc.Get("game.people.quirk.origin_bilingual");
            if (s.wealth >= 5 && roll == 2)
                return Loc.Get("game.people.quirk.wealth_high");
            return Loc.Get("game.people.quirk." + roll);
        }

        public static string SecretQuirkOf(GameState state, Teacher t)
        {
            if (t == null) return "";
            uint roll = Hash(state?.seed ?? 1, 88, -1000 - t.id) % 4u;
            return Loc.Get("game.people.tquirk." + roll);
        }

        internal static uint Hash(int seed, int turn, int id)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= (uint)(turn + 17) * 0x85EBCA6Bu;
                h = (h ^ (h >> 15)) * 0xC2B2AE35u;
                h ^= (uint)(id + 4099) * 0x27D4EB2Fu;
                h ^= h >> 16;
                return h;
            }
        }

        // ================= รูปลักษณ์ Chibi เชิงกำหนด =================

        public static CharacterData AppearanceOf(GameState state, Student s)
        {
            if (s == null) return CharacterData.CreateDefault();
            if (s.id == state.player.studentId && state.character != null)
                return state.character.WithEmotion(EmotionOf(state, s));

            EnsureCache(state);
            // อารมณ์เปลี่ยนได้ระหว่างวัน (เช่น หลังคุยหรือทำกิจกรรม) จึงเช็กอารมณ์ด้วย ไม่ใช่ดูแค่วัน
            var mood = MoodOf(state, s);
            if (TurnStudentLooks.TryGetValue(s.id, out var cached) && cached.grade == s.grade &&
                cached.body == s.growth?.current && TurnStudentMood.TryGetValue(s.id, out var cachedMood) && cachedMood == mood.Id)
                return cached;

            if (!BaseStudentLooks.TryGetValue(s.id, out var baseData) || baseData.grade != s.grade || baseData.body != s.growth?.current)
            {
                baseData = BuildStudentAppearance(state, s);
                BaseStudentLooks[s.id] = baseData;
            }
            var withMood = ApplyMoodExpression(baseData, mood.Id);
            TurnStudentLooks[s.id] = withMood;
            TurnStudentMood[s.id] = mood.Id;
            return withMood;
        }

        public static CharacterData AppearanceOf(GameState state, Teacher t)
        {
            if (t == null) return CharacterData.CreateDefault();
            EnsureCache(state);
            if (TurnTeacherLooks.TryGetValue(t.id, out var cached)) return cached;

            if (!BaseTeacherLooks.TryGetValue(t.id, out var baseData))
            {
                baseData = BuildTeacherAppearance(state, t);
                BaseTeacherLooks[t.id] = baseData;
            }
            var mood = MoodOf(state, t);
            var withMood = ApplyMoodExpression(baseData, mood.Id);
            TurnTeacherLooks[t.id] = withMood;
            return withMood;
        }

        internal static Random AppearanceRandom(int seed, int id) =>
            new Random(unchecked(seed * 48611 + id * 997 + 17));

        internal static Looks RollStudentLooks(Random rng)
        {
            var looks = new Looks();
            foreach (var part in CreationCatalog.Parts)
            {
                int preset = rng.Next(part.presets.Length);
                looks.ApplyPreset(part, preset);
                foreach (var sl in part.sliders)
                {
                    float v = looks.Get(sl);
                    float jitter = (float)(rng.NextDouble() - 0.5) * 0.22f;
                    looks.Set(sl, v + jitter);
                }
            }
            return looks;
        }

        internal static void InvalidateStudentLook(int id)
        {
            BaseStudentLooks.Remove(id);
            TurnStudentLooks.Remove(id);
            TurnStudentMood.Remove(id);
        }

        internal static CharacterData BuildStudentAppearance(GameState state, Student s, GrowthSnapshot? photo = null)
        {
            var rng = AppearanceRandom(state.seed, s.id);
            var c = new CharacterData { looks = RollStudentLooks(rng), body = s.growth?.current };
            bool female = s.gender == "female";
            c.gender = female ? "female" : "male";
            float skinBase = s.origin == "lukkhrueng" ? 0.08f : 0.12f;
            float skinSpan = s.origin == "lukkhrueng" ? 0.50f : 0.68f;
            c.looks.Set("skinTone", skinBase + (float)rng.NextDouble() * skinSpan);

            int groupId = photo?.group ?? s.group;
            string group = groupId >= 0 && groupId < CreationCatalog.Groups.Length
                ? CreationCatalog.Groups[groupId]
                : "ordinary";

            var hairPool = (female ? CreationCatalog.HairForFemale : CreationCatalog.HairForMale)
                .Where(h => group == "troll" || group == "artist" || !CreationCatalog.HairStyles.Any(hs => hs.id == h && hs.breaksRule))
                .ToArray();
            if (hairPool.Length == 0) hairPool = female ? CreationCatalog.HairForFemale : CreationCatalog.HairForMale;
            c.hair = hairPool[rng.Next(hairPool.Length)];

            c.hairColor = s.origin == "lukkhrueng" && rng.Next(100) < 55
                ? (rng.Next(2) == 0 ? "dark_brown" : "brown")
                : CreationCatalog.HairPresetColors[rng.Next(CreationCatalog.HairPresetColors.Length)];
            var naturalEyes = CreationCatalog.EyeColors.Where(e => !e.breaksRule).ToArray();
            c.eyeColor = naturalEyes[rng.Next(Math.Min(s.origin == "lukkhrueng" ? naturalEyes.Length : 4, naturalEyes.Length))].id;
            c.lipColor = female && rng.Next(100) < 40 ? "pink" : "natural";

            c.grade = photo?.grade ?? s.grade;
            c.shirt = c.UniformOptions[rng.Next(100) < 85 ? 0 : 1];

            int glassesChance = group == "nerd" ? 55 : (photo?.study ?? s.study) >= 75 ? 25 : 10;
            if (rng.Next(100) < glassesChance)
                c.glasses = rng.Next(2) == 0 ? "square" : "round";

            if (s.origin == "muslim" && female && rng.Next(100) < 62)
                c.head = "hijab";
            else if (female && rng.Next(100) < 28)
                c.head = rng.Next(2) == 0 ? "headband" : "hairclip";

            if (photo.HasValue)
                photo.Value.outfit.Apply(c);
            else if (s.style != null && !string.IsNullOrEmpty(s.style.current.hair))
                s.style.current.Apply(c);
            return c;
        }

        static CharacterData BuildTeacherAppearance(GameState state, Teacher t)
        {
            var rng = new Random(unchecked(state.seed * 31337 + t.id * 1301 + 73));
            var c = new CharacterData();
            bool female = t.gender == "female";
            c.gender = female ? "female" : "male";
            foreach (var part in CreationCatalog.Parts)
                c.looks.ApplyPreset(part, rng.Next(part.presets.Length));
            c.looks.Set("skinTone", 0.15f + (float)rng.NextDouble() * 0.65f);
            c.looks.Set("height", 0.55f + (float)rng.NextDouble() * 0.35f);

            string[] maleTeacherHair = { "side_part", "french_crop", "ivy_league", "crew" };
            string[] femaleTeacherHair = { "bun", "earbob", "ponytail", "bangs_bob" };
            var pool = female ? femaleTeacherHair : maleTeacherHair;
            c.hair = pool[rng.Next(pool.Length)];
            c.hairColor = t.temper == "retiring" ? "silver" : CreationCatalog.HairPresetColors[rng.Next(CreationCatalog.HairPresetColors.Length)];
            c.eyeColor = "dark_brown";
            c.lipColor = female ? "nude" : "natural";
            c.teacherPortrait = true;
            c.shirt = "shirt_long";
            c.sweater = rng.Next(100) < 65 ? "cardigan" : "sweater";
            if (rng.Next(100) < 55) c.glasses = rng.Next(2) == 0 ? "square" : "round";
            return c;
        }

        /// <summary>แปลง moodId ของระบบจำลองโรงเรียนเป็นสีหน้า ChibiEmotion สำหรับผู้เล่นและ NPC</summary>
        public static ChibiEmotion EmotionFromMoodId(string moodId)
        {
            switch (moodId)
            {
                case "happy": return ChibiEmotion.Happy;
                case "excited": return ChibiEmotion.Excited;
                case "focused": return ChibiEmotion.Thinking;
                case "fired_up": return ChibiEmotion.Confident;
                case "calm": return ChibiEmotion.Neutral;
                case "sleepy": return ChibiEmotion.Tired;
                case "stressed": return ChibiEmotion.Nervous;
                case "annoyed": return ChibiEmotion.Annoyed;
                case "angry": return ChibiEmotion.Angry;
                case "furious": return ChibiEmotion.Angry;
                case "hurt": return ChibiEmotion.Crying;
                case "down": return ChibiEmotion.Sad;
                case "anxious_fear": return ChibiEmotion.Nervous;
                case "depressed": return ChibiEmotion.Sad;
                default: return ChibiEmotion.Neutral;
            }
        }

        public static ChibiEmotion EmotionOf(GameState state, Student s) =>
            s == null ? ChibiEmotion.Neutral : EmotionFromMoodId(MoodOf(state, s).Id);

        public static ChibiEmotion EmotionOf(GameState state, Teacher t) =>
            t == null ? ChibiEmotion.Neutral : EmotionFromMoodId(MoodOf(state, t).Id);

        static CharacterData ApplyMoodExpression(CharacterData src, string moodId)
        {
            var copy = src.WithEmotion(EmotionFromMoodId(moodId));
            if (moodId == "depressed")
            {
                copy.looks = src.looks.Clone();
                copy.looks.Set("blush", 0f);
            }
            else if (moodId == "furious")
            {
                copy.looks = src.looks.Clone();
                copy.looks.Set("blush", Math.Max(copy.looks.Get("blush"), 0.42f));
            }
            return copy;
        }

        // ================= ความสัมพันธ์ ความเข้ากันได้ และการปลดล็อก =================

        public static Dictionary<int, Relation> StudentRelationMap(GameState state)
        {
            var map = new Dictionary<int, Relation>();
            if (state?.relations == null) return map;
            foreach (var r in state.relations)
                if (r.student >= 0) map[r.student] = r;
            return map;
        }

        public static Dictionary<int, Relation> TeacherRelationMap(GameState state)
        {
            var map = new Dictionary<int, Relation>();
            if (state?.relations == null) return map;
            foreach (var r in state.relations)
                if (r.teacher >= 0) map[r.teacher] = r;
            return map;
        }

        /// <summary>เก็บประวัติกิจกรรมกับ NPC ไม่เกินจำนวนนี้ต่อคน (กันไฟล์เซฟโตไม่จำกัด)</summary>
        public const int MaxNpcLogs = 24;

        public static void AddNpcLog(Relation rel, FeedEntry entry)
        {
            if (rel == null || entry == null) return;
            if (rel.npcLogs == null) rel.npcLogs = new List<FeedEntry>();
            rel.npcLogs.Add(entry);
            if (rel.npcLogs.Count > MaxNpcLogs) rel.npcLogs.RemoveRange(0, rel.npcLogs.Count - MaxNpcLogs);
        }

        /// <summary>หา Relation ของนักเรียนผ่านดัชนีแคช (ไม่เซฟ) ตรวจความถูกต้องทุกครั้ง ถ้าแคชเก่าจะสแกนใหม่และสร้างดัชนีใหม่</summary>
        public static Relation FindStudentRelation(GameState state, int studentId)
        {
            var list = state?.relations;
            if (list == null || studentId < 0) return null;
            if (state.player != null && studentId == state.player.studentId) return null;
            var index = state.studentRelIndex;
            if (index != null && state.studentRelIndexCount == list.Count)
            {
                if (!index.TryGetValue(studentId, out int idx)) return null;
                if (idx < list.Count && list[idx] != null && list[idx].student == studentId) return list[idx];
            }

            index = new Dictionary<int, int>(list.Count);
            Relation found = null;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r == null || r.student < 0) continue;
                if (!index.ContainsKey(r.student)) index[r.student] = i;
                if (found == null && r.student == studentId) found = r;
            }
            state.studentRelIndex = index;
            state.studentRelIndexCount = list.Count;
            return found;
        }

        public static Relation FindTeacherRelation(GameState state, int teacherId)
        {
            if (state?.relations == null) return null;
            for (int i = 0; i < state.relations.Count; i++)
                if (state.relations[i].teacher == teacherId) return state.relations[i];
            return null;
        }

        public static Relation FindOrCreateStudentRelation(GameState state, Student s)
        {
            if (s == null || (state?.player != null && s.id == state.player.studentId)) return null;
            var rel = FindStudentRelation(state, s.id);
            if (rel != null)
            {
                if (rel.npcLogs == null) rel.npcLogs = new List<FeedEntry>();
                return rel;
            }
            int baseClose = s.room == state.world.playerRoom ? GameCatalog.RelationStart : 0;
            // ระดับเป็นที่สงสัยสูง: คนแปลกหน้าเริ่มความสนิทต่ำลง
            int sinPen = state.player != null && state.player.suspicion >= HostilitySystem.SuspicionStrangerWary
                ? Math.Min(GameCatalog.RelationStart, (state.player.suspicion - 15) / 8)
                : 0;
            int initHate = (state.social != null && state.social.classHostility >= 40 && s.room == state.world.playerRoom)
                ? Math.Min(35, state.social.classHostility / 3)
                : 0;
            rel = new Relation
            {
                student = s.id,
                close = baseClose,
                trust = Math.Max(0, GameCatalog.RelationStart - sinPen),
                respect = Math.Max(0, GameCatalog.RelationStart - sinPen / 2),
                hate = initHate,
                peakHate = initHate,
                known = false,
                npcLogs = new List<FeedEntry>(),
            };
            state.relations.Add(rel);
            return rel;
        }

        public static Relation FindOrCreateTeacherRelation(GameState state, Teacher t)
        {
            var rel = FindTeacherRelation(state, t.id);
            if (rel != null)
            {
                if (rel.npcLogs == null) rel.npcLogs = new List<FeedEntry>();
                return rel;
            }
            rel = new Relation
            {
                teacher = t.id,
                close = GameCatalog.RelationStart,
                trust = GameCatalog.TeacherTrust,
                respect = GameCatalog.TeacherTrust,
                known = false,
                npcLogs = new List<FeedEntry>(),
            };
            state.relations.Add(rel);
            return rel;
        }

        public static bool IsStudentStarred(GameState state, int studentId)
        {
            var rel = FindStudentRelation(state, studentId);
            return rel != null && rel.starred;
        }

        public static bool IsTeacherStarred(GameState state, int teacherId)
        {
            var rel = FindTeacherRelation(state, teacherId);
            return rel != null && rel.starred;
        }

        public static bool ToggleStudentStar(GameState state, Student s)
        {
            if (state == null || s == null || s.id == state.player.studentId) return false;
            var rel = FindStudentRelation(state, s.id);
            if (rel == null)
            {
                rel = FindOrCreateStudentRelation(state, s);
                rel.starred = true;
                return true;
            }
            rel.starred = !rel.starred;
            PruneIfEmptyRelation(state, rel);
            return rel.starred;
        }

        public static bool ToggleTeacherStar(GameState state, Teacher t)
        {
            if (state == null || t == null) return false;
            var rel = FindTeacherRelation(state, t.id);
            if (rel == null)
            {
                rel = FindOrCreateTeacherRelation(state, t);
                rel.starred = true;
                return true;
            }
            rel.starred = !rel.starred;
            PruneIfEmptyRelation(state, rel);
            return rel.starred;
        }

        static void PruneIfEmptyRelation(GameState state, Relation rel)
        {
            if (state?.relations == null || rel == null) return;
            if (!rel.starred && !rel.known && rel.unlockedMask == 0 && rel.lastTalkTurn < 0 &&
                (rel.npcLogs == null || rel.npcLogs.Count == 0) && (rel.memories == null || rel.memories.Count == 0))
            {
                state.relations.Remove(rel);
                state.studentRelIndex = null;
            }
        }

        public static int StarredStudentCount(GameState state)
        {
            if (state?.relations == null) return 0;
            int myId = state.player != null ? state.player.studentId : -1;
            int count = 0;
            for (int i = 0; i < state.relations.Count; i++)
            {
                var r = state.relations[i];
                if (r != null && r.starred && r.student >= 0 && r.student != myId) count++;
            }
            return count;
        }

        public static int StarredTeacherCount(GameState state)
        {
            if (state?.relations == null) return 0;
            int count = 0;
            for (int i = 0; i < state.relations.Count; i++)
            {
                var r = state.relations[i];
                if (r != null && r.starred && r.teacher >= 0) count++;
            }
            return count;
        }

        public static bool IsBitUnlocked(Relation rel, bool isMe, int bitMask)
        {
            if (isMe) return true;
            if (rel == null) return false;
            return (rel.unlockedMask & bitMask) != 0;
        }

        public static int UnlockCount(Relation rel, bool isMe)
        {
            if (isMe) return 6;
            if (rel == null) return 0;
            int count = 0;
            for (int b = 0; b < 6; b++)
                if ((rel.unlockedMask & (1 << b)) != 0) count++;
            return count;
        }

        public static bool CanViewActivity(Relation rel, bool isMe) => isMe || (rel != null && rel.known && rel.close >= 45);

        public static string RelTier(Relation rel, bool isMe)
        {
            if (isMe) return "me";
            if (rel == null || !rel.known) return "unknown";
            // เกณฑ์ตรงกับขั้นสถานะความสนิทหลัก (เพื่อนสนิท 68 · เพื่อนกัน 50 · คนคุ้นหน้า 20) ให้ตัวกรองกับป้ายบนการ์ดตรงกัน
            if (rel.close >= 68) return "very_close";
            if (rel.close >= 50) return "close";
            if (rel.close >= 20) return "known";
            if (rel.close >= 10) return "neutral";
            return "dislike";
        }

        public static int RelScore(Relation rel, bool isMe)
        {
            if (isMe) return 10000;
            if (rel == null || !rel.known) return -1;
            return rel.close * 10 + rel.trust + rel.respect;
        }

        public static bool HasFreeGreet(GameState state)
        {
            if (state?.player == null || state.clock == null) return true;
            int key = state.clock.Turn + 1;
            int used = state.player.freeGreetTurn == key ? state.player.freeGreetsUsed : 0;
            return used < GameCatalog.FreeGreetsPerTurn;
        }

        public static void ConsumeFreeGreetPublic(GameState state) => ConsumeFreeGreet(state);

        static void ConsumeFreeGreet(GameState state)
        {
            if (state?.player == null || state.clock == null) return;
            int key = state.clock.Turn + 1;
            if (state.player.freeGreetTurn != key)
            {
                state.player.freeGreetTurn = key;
                state.player.freeGreetsUsed = 0;
            }
            state.player.freeGreetsUsed++;
        }

        public static int ActionCost(Relation rel, string actionId) => ActionCost(null, rel, actionId);

        public static int ActionCost(GameState state, Relation rel, string actionId)
        {
            if (actionId == "talk" || actionId == "greet_teacher")
                return (rel == null || !rel.known) ? (HasFreeGreet(state) ? 0 : 4) : 5;
            if (actionId == "observe" || actionId == "observe_teacher") return 4;
            if (actionId == "politics" || actionId == "ask_advice") return 8;
            if (actionId == "hangout") return 12;
            return 6;
        }

        // ================= จังหวะความสัมพันธ์ (💡 2026-11-15) =================

        /// <summary>ได้ค่าความสัมพันธ์กี่เปอร์เซ็นต์ เมื่อโต้ตอบกับคนเดิมครั้งที่ 1 2 3 ในวันเดียว · ครั้งต่อไปเริ่มรำคาญ</summary>
        static readonly int[] RepeatPercent = { 100, 50, 20 };
        const int VeryCloseAt = 70;
        /// <summary>จางลงไม่ต่ำกว่าระดับ "รู้จัก"</summary>
        const int FadeFloor = 25;

        /// <summary>
        /// ต้นเทิร์นใหม่: ครูที่ไม่ได้คุยกันนานเกิน 1 สัปดาห์ ความสนิทจางลงวันละ 1 (สนิทมากจางวันละ 2 ความนิยมต่ำจางไวขึ้น)
        /// ความสัมพันธ์กับนักเรียนจางผ่าน SocialSystem.ApplyNaturalRelationshipDecay ตัวเดียว (มีพื้นขั้นต่ำเพื่อนตาย/แยกห้อง)
        /// </summary>
        public static void FadeRelations(GameState state)
        {
            if (state?.relations == null || state.clock == null) return;
            int turn = state.clock.Turn;
            var impact = TurnEngine.EvaluateEffects(state);
            int fadeAfter = impact.RelationFadeAfterTurns;
            int extra = impact.RelationFadeExtra;
            foreach (var rel in state.relations)
            {
                if (rel == null || rel.teacher < 0 || !rel.known || rel.lastTalkTurn < 0) continue;
                if (turn - rel.lastTalkTurn <= fadeAfter || rel.close <= FadeFloor) continue;
                int loss = (rel.close >= VeryCloseAt ? 2 : 1) + extra;
                if (rel.close > rel.peakClose) rel.peakClose = rel.close;
                rel.close = Math.Max(FadeFloor, rel.close - loss);
            }
        }

        public static InteractResult TryInteractTeacher(GameState state, Teacher t, string actionId)
        {
            if (state == null || t == null) return new InteractResult(false, "", "");
            var rel = FindOrCreateTeacherRelation(state, t);
            bool wasUnknown = !rel.known;
            int cost = ActionCost(state, rel, actionId);
            if (state.player.energy < cost)
                return new InteractResult(false, Loc.Format("game.people.act.no_energy", cost), "");

            state.player.energy -= cost;
            if (wasUnknown && cost == 0) ConsumeFreeGreet(state);
            rel.known = true;
            int turn = state.clock.Turn;
            rel.lastTalkTurn = turn;
            if (rel.lastTalkDayTurn != turn)
            {
                rel.lastTalkDayTurn = turn;
                rel.talkDays++;
            }
            if (rel.actsTurn != turn)
            {
                rel.actsTurn = turn;
                rel.actsToday = 0;
            }
            rel.actsToday++;
            int nth = rel.actsToday;
            string tName = GameText.TeacherName(t);

            if (nth > RepeatPercent.Length)
            {
                rel.respect = Clamp(rel.respect - 2, 0, 100);
                return new InteractResult(false, Loc.Format("game.people.treply.busy", tName), "", true);
            }

            var impact = TurnEngine.EvaluateEffects(state);
            int pct = RepeatPercent[nth - 1];
            int ScaleT(int v)
            {
                int baseGain = v * pct / 100;
                if (baseGain <= 0) return 0;
                int scaled = Math.Max(1, (baseGain * impact.TeacherGainPct + 50) / 100);
                if (state.player != null && state.player.suspicion >= HostilitySystem.SuspicionTeacherWary) scaled = Math.Max(1, scaled * 70 / 100);
                return scaled;
            }

            int[] prefBits;
            string replyKey;
            string extraPerkNote = "";
            int subjIdx = t.role == "subject" ? Array.IndexOf(GameCatalog.Subjects, t.subject) : -1;
            if (actionId == "ask_advice")
            {
                state.player.studyActTurn = turn + 1;
                rel.close = Clamp(rel.close + ScaleT(8), 0, 100);
                rel.trust = Clamp(rel.trust + ScaleT(6), 0, 100);
                rel.respect = Clamp(rel.respect + ScaleT(5), 0, 100);
                if (pct >= 50)
                {
                    int baseStudy = (impact.HappinessTier >= 2 || impact.HealthTier >= 2) ? 2 : 4;
                    int gain = Math.Max(1, baseStudy * pct / 100);
                    if (t.temper == "lazy") gain = Math.Max(1, gain - 1);
                    else if (t.temper == "strict" && StudyPlan.TeacherBondLevel(rel) >= 2) gain += 1;

                    if (subjIdx >= 0)
                    {
                        StudyPlan.AddSubjectScore(state, subjIdx, gain);
                    }
                    else
                    {
                        var st = StudyPlan.Ensure(state);
                        int weakest = 0;
                        for (int i = 1; i < st.understanding.Length; i++)
                            if (st.understanding[i] < st.understanding[weakest]) weakest = i;
                        StudyPlan.AddSubjectScore(state, weakest, Math.Max(1, gain - 1));
                    }
                    if (state.player.reputation != null && GameCatalog.TeacherGroup < state.player.reputation.Length)
                        state.player.reputation[GameCatalog.TeacherGroup] = Clamp(state.player.reputation[GameCatalog.TeacherGroup] + 1, 0, 100);

                    // ผลพิเศษตามบุคลิกครู 6 แบบเมื่อมาปรึกษา
                    if (t.temper == "kind")
                    {
                        TurnEngine.AddHappiness(state.player, 3);
                        StudyPlan.RefreshStudyEnergy(state);
                        extraPerkNote = "\n" + Loc.Get("game.teacher.perk.kind_cheer");
                    }
                    else if (t.temper == "fresh" && subjIdx >= 0)
                    {
                        var st = StudyPlan.Ensure(state);
                        st.teacherDiscountWeek[subjIdx] = state.clock.week;
                        extraPerkNote = "\n" + Loc.Get("game.teacher.perk.fresh_discount");
                    }
                    else if (t.temper == "idealist" && state.player.skills != null && state.player.skills.Length > 0)
                    {
                        state.player.skills[0] = Clamp(state.player.skills[0] + 1, 0, 100); // วาทศิลป์ +1
                        extraPerkNote = "\n" + Loc.Get("game.teacher.perk.idealist_speech");
                    }
                    else if (t.temper == "lazy" && subjIdx >= 0 && StudyPlan.IsExamReviewWeek(state))
                    {
                        var st = StudyPlan.Ensure(state);
                        int curTerm = ((state.clock.week - 1) / GameCatalog.TermWeeks) + 1;
                        st.teacherExamHintTerm[subjIdx] = curTerm;
                        rel.examHintTerm = curTerm;
                        extraPerkNote = "\n" + Loc.Get("game.teacher.perk.lazy_hint");
                    }
                }
                prefBits = new[] { BitPros, BitMotive, BitClub, BitCons, BitSecret, BitTraits };
                replyKey = "game.people.treply.advice";
            }
            else if (actionId == "observe_teacher")
            {
                rel.close = Clamp(rel.close + ScaleT(3), 0, 100);
                prefBits = new[] { BitCons, BitSecret, BitMotive, BitPros, BitTraits, BitClub };
                replyKey = "game.people.treply.observe";
            }
            else
            {
                rel.close = Clamp(rel.close + ScaleT(wasUnknown ? 10 : 7), 0, 100);
                rel.respect = Clamp(rel.respect + ScaleT(5), 0, 100);
                // คุยทักทายบ่อยจนสนิท (ระดับ 2+) ได้กำลังใจและฟื้นความสุข
                if (pct >= 50 && StudyPlan.TeacherBondLevel(rel) >= 2)
                {
                    TurnEngine.AddHappiness(state.player, 2);
                    StudyPlan.RefreshStudyEnergy(state);
                    if (subjIdx >= 0)
                    {
                        var st = StudyPlan.Ensure(state);
                        st.teacherEncourageWeek[subjIdx] = state.clock.week;
                        rel.encouragedWeek = state.clock.week;
                    }
                    extraPerkNote = "\n" + Loc.Get("game.teacher.perk.encourage");
                }
                prefBits = new[] { BitTraits, BitPros, BitClub, BitMotive, BitCons, BitSecret };
                replyKey = "game.people.treply.greet";
            }

            if (HostilitySystem.TryGuidanceCounselingHeal(state, t))
                extraPerkNote += "\n" + Loc.Get("game.hos.teacher.guidance_heal");

            // มิติสังคม: คุยกับครูถี่ๆ ในวันเดียวขณะที่เพื่อนกลุ่มเกรียนยังไม่สนิท อาจโดนแซวว่าเป็นเด็กครูเล็กน้อย
            int trollIdx = Array.IndexOf(CreationCatalog.Groups, "troll");
            if (nth >= 2 && trollIdx >= 0 && state.player.reputation != null && trollIdx < state.player.reputation.Length &&
                TurnEngine.Popularity(state) < 42)
            {
                state.player.reputation[trollIdx] = Clamp(state.player.reputation[trollIdx] - 1, 0, 100);
            }

            string unlockedLabel = "";
            foreach (int bit in pct >= 50 ? prefBits : new int[0])
            {
                if ((rel.unlockedMask & bit) == 0)
                {
                    rel.unlockedMask |= bit;
                    unlockedLabel = Loc.Get("game.people.unlock_bit." + BitIndex(bit));
                    break;
                }
            }

            if (wasUnknown)
                TurnEngine.AddFeed(state, "Book", "game.feed.met_teacher", "t:" + t.id);

            string msg = Loc.Format(replyKey, tName) + extraPerkNote;
            if (nth == RepeatPercent.Length)
                msg += "\n" + Loc.Format("game.people.act.wearing_thin", tName);
            return new InteractResult(true, msg, unlockedLabel);
        }

        /// <summary>เหตุการณ์บังเอิญประจำเทิร์น: สุ่มปลดล็อกมุมใหม่ของเพื่อนร่วมห้องและคนรู้จัก</summary>
        public static void SimulateTurnEncounters(GameState state, Random rng)
        {
            if (state?.relations == null || state.world == null || rng == null) return;
            var impact = TurnEngine.EvaluateEffects(state);
            if ((impact.PopularityTier >= 2 || impact.HappinessTier >= 2) && rng.Next(100) < 50) return;
            var candidates = state.relations
                .Where(r => r != null && r.student >= 0 && r.student < state.world.students.Count && r.student != state.player.studentId
                    && state.world.students[r.student] != null && (r.unlockedMask & AllBitsMask) != AllBitsMask)
                .ToList();
            if (candidates.Count == 0) return;

            int myRoom = state.world.playerRoom;
            var preferred = candidates
                .Where(r => r.known || state.world.students[r.student].room == myRoom)
                .ToList();
            if (preferred.Count == 0) preferred = candidates;

            int events = rng.Next(100) < 45 ? 2 : 1;
            for (int e = 0; e < events && preferred.Count > 0; e++)
            {
                int pickIdx = rng.Next(preferred.Count);
                var rel = preferred[pickIdx];
                preferred.RemoveAt(pickIdx);
                if (rng.Next(100) >= 72) continue;

                var s = state.world.students[rel.student];
                var lockedBits = new List<int>();
                for (int b = 0; b < 6; b++)
                    if ((rel.unlockedMask & (1 << b)) == 0) lockedBits.Add(1 << b);
                if (lockedBits.Count == 0) continue;

                int bit = lockedBits[rng.Next(lockedBits.Count)];
                rel.unlockedMask |= bit;
                // ได้ยินเรื่องของเขามาโดยบังเอิญ: ไม่นับว่ารู้จักกันแล้ว และความสนิทขึ้นเฉพาะคนที่รู้จักกันอยู่แล้ว (ผ่านเพดานเดียวกับการคุย)
                if (rel.known)
                {
                    SocialSystem.AddClose(rel, 3);
                    SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
                }

                string labelArg = "k:game.people.unlock_bit." + BitIndex(bit);
                AddNpcLog(rel, new FeedEntry
                {
                    week = state.clock.week,
                    day = state.clock.day,
                    icon = "Info",
                    key = "game.people.log.serendipity",
                    args = new[] { "s:" + s.id, labelArg },
                });
                TurnEngine.AddFeed(state, "Users", "game.feed.npc_serendipity", "s:" + s.id, labelArg);
            }
        }

        static int BitIndex(int mask)
        {
            for (int i = 0; i < 6; i++)
                if (mask == (1 << i)) return i;
            return 0;
        }

        // ================= การ์ดวันนี้ & ฟีดกิจกรรมรายวันแบบหน้าแรก (ระดับสนิท+) =================

        public static NpcDailyStats NpcDailyStatsOf(GameState state, Student s)
        {
            if (s == null) return new NpcDailyStats(50, 50, 50, 50, "");
            if (s.id == state.player.studentId)
            {
                var p = state.player;
                return new NpcDailyStats(p.study, p.happiness, TurnEngine.Popularity(state), p.energy,
                    Loc.Get("game.people.act_doing.me"));
            }

            int turn = state.clock?.Turn ?? 0;
            uint h = Hash(state.seed ^ 0x336699, turn, s.id);
            // Keep the existing stat calculation independent of presentation changes.
            var mood = ResolveMood(state, s, false);
            int study = Clamp(s.study + (mood.Id == "focused" ? 6 : mood.Id == "sleepy" ? -4 : 0) + (int)(h % 5u) - 2, 0, 100);
            var rel = FindStudentRelation(state, s.id);
            int happiness = rel?.mindInit == true ? rel.npcHappiness : s.mood;
            int popBase = s.id == state.world.actingPresidentId ? 88
                : (s.party >= 0 && s.party < state.world.parties.Count && state.world.parties[s.party]?.leader == s.id) ? 80
                : (RoomOf(state, s)?.head == s.id) ? 68
                : s.tier >= 2 ? 56 : 38;
            int popularity = Clamp(popBase + (s.group == 2 || s.group == 4 ? 10 : 0) + (int)((h >> 8) % 15u) - 7, 10, 99);
            int day = state.clock?.day ?? 0;
            int baseE = GameCatalog.EnergyByDay[Clamp(day, 0, GameCatalog.EnergyByDay.Length - 1)];
            int energyMax = baseE + (s.traits != null && s.traits.Contains("hyper") ? GameCatalog.HyperEnergy
                : s.traits != null && s.traits.Contains("sleepyhead") ? GameCatalog.SleepyEnergy : 0);
            int energy = Clamp(energyMax - (int)((h >> 12) % 20u), 8, energyMax);

            string clubId = EffectiveClubOf(state, s);
            string clubName = !string.IsNullOrEmpty(clubId) ? Loc.Get("cc.activity." + clubId) : Loc.Get("game.soc.club_none_short");
            string doing = Loc.Format("game.people.act_doing." + (h % 4u), clubName);
            return new NpcDailyStats(study, happiness, popularity, energy, doing);
        }

        public static List<ActivityDay> BuildNpcActivityDays(GameState state, Student s, Relation rel)
        {
            var days = new List<ActivityDay>();
            if (state?.clock == null || s == null) return days;

            int today = state.clock.Turn;
            int from = Math.Max(0, today - 3);
            string clubId = EffectiveClubOf(state, s);
            string clubText = !string.IsNullOrEmpty(clubId) ? Loc.Get("cc.activity." + clubId) : Loc.Get("game.soc.club_none_short");
            var friend = s.friend >= 0 && s.friend < state.world.students.Count ? state.world.students[s.friend] : null;
            string friendNick = friend != null ? GameText.Nick(friend) : "";
            var room = RoomOf(state, s);
            string roomText = room != null ? GameText.RoomLabel(room) : "";

            for (int t = today; t >= from; t--)
            {
                int week = t / 3 + 1;
                int day = t % 3;
                var d = new ActivityDay { Week = week, Day = day, IsToday = t == today };

                if (rel?.npcLogs != null)
                {
                    foreach (var log in rel.npcLogs)
                    {
                        if (log.week == week && log.day == day)
                        {
                            d.Items.Add(new ActivityItem
                            {
                                Icon = string.IsNullOrEmpty(log.icon) ? "Users" : log.icon,
                                Text = GameText.Feed(state, log),
                                Highlight = true,
                            });
                        }
                    }
                }

                uint roll = Hash(state.seed ^ 0x55aa77cc, t, s.id);
                if (s.party >= 0 && week >= 2 && week <= 4 && (roll % 2u) == 0)
                {
                    d.Items.Add(new ActivityItem
                    {
                        Icon = "Flag",
                        Text = Loc.Format("game.people.daily.party", GameText.Party(state, s.party)),
                    });
                }

                string mainIcon = day == 2 ? "Smile" : s.study >= 75 ? "Book" : "School";
                string routineKey = "game.people.daily.routine_" + (roll % 5u);
                d.Items.Add(new ActivityItem
                {
                    Icon = mainIcon,
                    Text = Loc.Format(routineKey, clubText, roomText),
                });

                if (friend != null && ((roll >> 3) % 2u) == 0)
                {
                    d.Items.Add(new ActivityItem
                    {
                        Icon = "Users",
                        Text = Loc.Format("game.people.daily.friend_" + ((roll >> 5) % 2u), friendNick),
                    });
                }
                days.Add(d);
            }
            return days;
        }

        // ================= การคำนวณจุดยืน ความเข้ากันได้ และตัวกรองค้นหา =================

        public static int Compatibility(GameState state, Student s)
        {
            if (s == null || state?.world?.students == null) return 50;
            if (s.id == state.player.studentId) return 100;
            var me = state.Me;
            double dl = me.liberty - s.liberty;
            double da = me.activity - s.activity;
            double de = me.equality - s.equality;
            double dist = Math.Sqrt(dl * dl + da * da + de * de);
            double score = 95.0 - dist / 2.7;
            if (s.group == me.group) score += 8;
            if (state.character?.groupPoints != null && s.group >= 0 && s.group < state.character.groupPoints.Length)
                score += state.character.groupPoints[s.group] * 1.2;
            if (me.party >= 0 && me.party == s.party) score += 8;
            if (!string.IsNullOrEmpty(s.club) && s.club == me.club) score += 4;
            score += SocialSystem.CharacterDeepAffinity(state, s);
            return Clamp((int)Math.Round(score), 5, 99);
        }

        public static int Compatibility(GameState state, Teacher t)
        {
            if (t == null || state?.world?.students == null) return 50;
            var me = state.Me;
            double dl = me.liberty - t.liberty;
            double da = me.activity - t.activity;
            double de = me.equality - t.equality;
            double dist = Math.Sqrt(dl * dl + da * da + de * de);
            double score = 90.0 - dist / 2.8;
            if (t.temper == "kind" || t.temper == "fresh") score += 6;
            else if (t.temper == "strict") score -= 4;
            return Clamp((int)Math.Round(score), 10, 98);
        }

        public static string RoleIdOf(GameState state, Student s)
        {
            if (s == null) return "regular";
            if (s.id == state.player.studentId) return "me";
            var w = state.world;
            if (s.id == w.actingPresidentId) return "acting_president";
            if (s.party >= 0 && s.party < w.parties.Count && w.parties[s.party].leader == s.id) return "party_leader";
            if (s.room >= 0 && s.room < w.rooms.Count && w.rooms[s.room].head == s.id) return "class_head";
            if (s.id == w.mentorId) return "mentor";
            if (s.tier >= 2) return "deep";
            return "regular";
        }

        public static Room RoomOf(GameState state, Student s)
        {
            if (state?.world?.rooms == null || s == null || s.room < 0 || s.room >= state.world.rooms.Count) return null;
            return state.world.rooms[s.room];
        }

        public static string PartyRingHex(Student s, bool isMe, GameState state = null)
        {
            if (isMe) return "#00DB66";
            if (s != null && state?.world?.parties != null && s.party >= GameCatalog.Parties.Length && s.party < state.world.parties.Count)
                return StudentCouncilSystem.PartyColor(state, s.party);
            if (s != null && s.party >= 0 && s.party < GameCatalog.Parties.Length)
                return GameCatalog.Parties[s.party].Color;
            return null;
        }

        public static string SubtitleOf(GameState state, Student s)
        {
            if (s == null) return "";
            if (s.id == state.player.studentId) return Loc.Get("game.people.role.me");
            var w = state.world;
            var room = RoomOf(state, s);
            string roomText = room != null ? GameText.RoomLabel(room) : "";
            if (s.id == w.actingPresidentId)
                return Loc.Get("game.people.role.acting_president");
            if (s.party >= 0 && s.party < w.parties.Count && w.parties[s.party].leader == s.id)
                return Loc.Format("game.people.sub.party_leader", GameText.Party(state, s.party));
            if (room != null && room.head == s.id)
                return Loc.Format("game.people.sub.class_head", roomText);
            if (s.id == w.mentorId)
                return Loc.Format("game.people.sub.mentor", roomText);
            if (s.room == w.playerRoom)
                return s.party >= 0
                    ? Loc.Format("game.people.sub.classmate_party", GameText.Party(state, s.party))
                    : Loc.Get("game.people.sub.classmate");
            if (s.party >= 0)
                return Loc.Format("game.people.sub.room_party", roomText, GameText.Party(state, s.party));
            string grp = s.group >= 0 && s.group < CreationCatalog.Groups.Length
                ? Loc.Get("cc.group." + CreationCatalog.Groups[s.group])
                : "";
            return Loc.Format("game.people.sub.room_group", roomText, grp);
        }

        public static string TeacherRoleText(Teacher t)
        {
            if (t == null) return "";
            if (t.role == "subject" && t.grade >= 1)
            {
                // ครูประจำวิชาสอนประจำชั้นเดียว (2026-12-02) บอกชั้นด้วย ห้องโครงการพิเศษมีชื่อโครงการต่อท้าย
                string text = Loc.Format("game.people.teacher.subject_grade", Loc.Get("game.subject." + t.subject), t.grade, t.grade + 6);
                return string.IsNullOrEmpty(t.program) ? text : text + " " + Loc.Get("game.program." + t.program);
            }
            if (t.role == "subject")
                return Loc.Format("game.people.teacher.subject", Loc.Get("game.subject." + t.subject));
            return Loc.Get("game.people.teacher.role." + t.role);
        }

        public static bool MatchesSearch(GameState state, Student s, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string q = query.Trim();
            if (Contains(s.firstTh, q) || Contains(s.lastTh, q) || Contains(s.nickTh, q)
                || Contains(s.firstEn, q) || Contains(s.lastEn, q) || Contains(s.nickEn, q)
                || Contains(GameText.FullName(s), q)
                || Contains((s.firstTh ?? "") + " " + (s.lastTh ?? ""), q)
                || Contains((s.firstEn ?? "") + " " + (s.lastEn ?? ""), q))
                return true;
            var room = RoomOf(state, s);
            if (room != null && Contains(GameText.RoomLabel(room), q)) return true;
            if (s.party >= 0 && Contains(GameText.Party(state, s.party), q)) return true;
            if (s.group >= 0 && s.group < CreationCatalog.Groups.Length
                && Contains(Loc.Get("cc.group." + CreationCatalog.Groups[s.group]), q))
                return true;
            string club = EffectiveClubOf(state, s);
            if (!string.IsNullOrEmpty(club) && Contains(Loc.Get("cc.activity." + club), q))
                return true;
            // ค้นด้วย 16 บุคลิกได้เฉพาะคนที่รู้บุคลิกแล้ว และใช้ค่าที่แสดงจริง (รวมค่าที่สุ่มเติม)
            bool isMe = state?.player != null && s.id == state.player.studentId;
            if (IsBitUnlocked(FindStudentRelation(state, s.id), isMe, BitTraits) && Contains(EffectiveMbtiOf(state, s), q))
                return true;
            return false;
        }

        public static bool MatchesSearch(GameState state, Teacher t, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string q = query.Trim();
            // ชื่อที่ขึ้นบนการ์ดมีคำว่า "ครู" นำหน้า และค้นชื่อเต็มแบบเว้นวรรคได้
            if (Contains(t.firstTh, q) || Contains(t.lastTh, q) || Contains(t.firstEn, q) || Contains(t.lastEn, q)
                || Contains(GameText.TeacherName(t), q)
                || Contains((t.firstTh ?? "") + " " + (t.lastTh ?? ""), q)
                || Contains((t.firstEn ?? "") + " " + (t.lastEn ?? ""), q))
                return true;
            if (Contains(TeacherRoleText(t), q)) return true;
            return false;
        }

        static bool Contains(string haystack, string needle) =>
            !string.IsNullOrEmpty(haystack) && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;

        static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));
    }
}
