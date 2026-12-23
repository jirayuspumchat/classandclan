using System;
using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ค่าคงที่ หัวข้อคุยสายหัวใจ บุคลิกรัก 6 แบบ และโครงฉากหัวใจของระบบความรัก (docs/Romances.md)
    /// ข้อความทั้งหมดอยู่ใน game.json ใต้คีย์ game.rom.* และ game.soc.topic.hrt_*
    /// </summary>
    public static class RomanceCatalog
    {
        // ---------- เกณฑ์หลัก ----------
        public const int MaxGradeGap = 2;              // ห่างเกิน 2 ชั้นปียังคบได้ แต่มีแรงต้าน และ NPC รุ่นพี่จะไม่เป็นฝ่ายรุกเอง (ผู้ออกแบบสั่ง 2026-12-06 แทน #274)
        public const int GapPenaltyPerGrade = 10;      // ทุกชั้นที่เกิน 2: โอกาสตอบตกลง (สารภาพ/ชวนเดต/คืนดี) ลดลงเท่านี้
        public const int GapTeaseCooldownTurns = 9;    // เพื่อนแซวคู่ห่างหลายชั้นได้อย่างมาก 1 ครั้งต่อ 3 สัปดาห์
        public const int GapFamilyBanTurns = 3;        // บ้านเป็นห่วง: พักนัดเดต 1 สัปดาห์
        public const int CrushFeel = 15;               // ความรู้สึกผู้เล่นถึงเกณฑ์นี้ = เริ่มเผลอใจ
        public const int NpcCrushFeel = 35;            // ความรู้สึก NPC ถึงเกณฑ์นี้ = แอบชอบผู้เล่น
        public const int TalkingFeel = 40;             // สองฝ่ายถึงเกณฑ์นี้ = คนพิเศษที่ยังไม่มีชื่อเรียก
        public const int ConfessFeel = 35;             // ผู้เล่นรู้สึกถึงเกณฑ์นี้ ตัวเลือกบอกความในใจจึงเปิด
        public const int ConfessClose = 35;
        public const int ConfessCooldownTurns = 18;    // ถูกปฏิเสธแล้วสารภาพคนเดิมได้อีกหลัง 6 สัปดาห์
        public const int NpcConfessFeel = 70;          // NPC รู้สึกถึงเกณฑ์นี้และสนิทพอจะสารภาพเอง
        public const int HeartTopicClose = 30;         // หัวข้อลึกและชวนเดตสองต่อสองปลดที่เกณฑ์นี้ (หรือเริ่มมีใจกันแล้ว) ส่วนหัวข้อหยอดเบา ๆ 5 หัวข้อขึ้นตั้งแต่รู้จักกัน
        public const int EventGapTurns = 4;            // ฉากหัวใจที่ไม่ด่วนของคนเดิมเว้นกันอย่างน้อย 4 เทิร์น
        public const int NoContactSulkTurns = 6;       // ไม่ได้คุยกับแฟน 2 สัปดาห์ เริ่มงอน
        public const int RitualDates = 3;              // ไปที่เดิมครบ 3 ครั้ง = ที่ประจำของคู่เรา
        public const int RitualDiscount = 2;           // ที่ประจำใช้พลังงานหลักน้อยลง (สัปดาห์ละครั้ง)
        public const int MaxTraitShifts = 2;           // ชอยส์จุดเปลี่ยนนิสัยต่อความสัมพันธ์ยาว
        public const int SeatSplitCooldownTurns = 7;   // ครูจับแยกที่นั่ง ห้ามย้ายกลับราว 2–3 สัปดาห์

        // ---------- บุคลิกรัก 6 แบบ (ถอดจากนิสัย แรงจูงใจ และบรรยากาศบ้านของ NPC ไม่สุ่มป้ายแยก) ----------
        public static readonly string[] LoveStyles = { "shy", "future", "bright", "clingy", "steady", "free" };

        // ---------- สถานที่สารภาพ 5 แบบ (มีอยู่จริงในเกม) ----------
        public static readonly string[] ConfessPlaces = { "classroom", "library", "club", "date", "friend" };
        public static readonly string[] ConfessWords = { "sincere", "playful", "direct" };

        /// <summary>สถานที่สารภาพเข้ากับบุคลิกรักแค่ไหน (แถว = LoveStyles · คอลัมน์ = ConfessPlaces)</summary>
        public static readonly int[,] PlaceFit =
        {
            // classroom library club date friend
            { 15, 20, 5, 0, -5 },     // shy
            { 5, 20, 5, -5, 0 },      // future
            { 5, -5, 10, 20, 5 },     // bright
            { 10, 5, 5, 10, -15 },    // clingy
            { 10, 10, 5, 5, -5 },     // steady
            { 0, -10, 15, 10, 5 },    // free
        };

        /// <summary>คำพูดตอนสารภาพเข้ากับบุคลิกรักแค่ไหน (คอลัมน์ = ConfessWords)</summary>
        public static readonly int[,] WordsFit =
        {
            { 15, -5, -10 },  // shy
            { 10, 0, 5 },     // future
            { 0, 15, 10 },    // bright
            { 15, 0, 5 },     // clingy
            { 10, -5, 10 },   // steady
            { 0, 15, 0 },     // free
        };

        /// <summary>กิจกรรมเดตที่ถูกใจแต่ละบุคลิกรัก</summary>
        public static readonly Dictionary<string, string[]> StyleDates = new Dictionary<string, string[]>
        {
            ["shy"] = new[] { "library_chill", "park_walk", "online_casual", "buddy_game", "hum_song" },
            ["future"] = new[] { "library_chill", "boardgame_cafe", "park_walk", "crossword", "thai_chess" },
            ["bright"] = new[] { "karaoke", "boba_cafe", "mall_walk", "night_market", "charades", "uno_cards" },
            ["clingy"] = new[] { "watch_movie", "boba_cafe", "park_walk", "buddy_game", "hum_song" },
            ["steady"] = new[] { "library_chill", "watch_movie", "boardgame_cafe", "checkers", "park_walk" },
            ["free"] = new[] { "sport_court", "night_market", "badminton", "lunch_hoops", "boardgame_cafe", "online_ranked" },
        };

        /// <summary>กิจกรรมที่ตรงกับไลฟ์สไตล์ของนิสัยผู้เล่น (โบนัสโมเมนต์สปาร์ค)</summary>
        public static readonly Dictionary<string, string[]> TraitDates = new Dictionary<string, string[]>
        {
            ["foodie"] = new[] { "night_market", "boba_cafe" },
            ["music_lover"] = new[] { "karaoke", "band_jam", "hum_song" },
            ["sporty"] = new[] { "sport_court", "badminton", "lunch_hoops", "plastic_ball", "marble_pingpong" },
            ["bookworm"] = new[] { "library_chill", "crossword" },
            ["gamer"] = new[] { "online_casual", "online_ranked", "boardgame_cafe" },
            ["nature_lover"] = new[] { "park_walk" },
            ["series_addict"] = new[] { "watch_movie" },
        };

        /// <summary>กิจกรรมเดตที่ไม่เสียเงิน (สัปดาห์กระเป๋าแบน)</summary>
        public static readonly string[] FreeDates = { "park_walk", "library_chill" };
        /// <summary>กิจกรรมที่เน้นความสนุก (โบนัสกรุ๊ป B)</summary>
        public static readonly string[] FunDates = { "karaoke", "boardgame_cafe", "night_market", "uno_cards", "charades", "werewolf" };

        // ---------- ราศี 4 ธาตุ ----------
        public static string ElementOf(string zodiac)
        {
            switch (zodiac)
            {
                case "aries": case "leo": case "sagittarius": return "fire";
                case "taurus": case "virgo": case "capricorn": return "earth";
                case "gemini": case "libra": case "aquarius": return "air";
                case "cancer": case "scorpio": case "pisces": return "water";
                default: return "";
            }
        }

        public static readonly string[] BloodTypes = { "A", "B", "O", "AB" };

        // ---------- หัวข้อคุยสายหัวใจ (Opt-in เสมอ ไม่กดก็คบกันแบบเพื่อนต่อไปได้) ----------
        static readonly string[] HG_All = { "nerd", "jock", "artist", "activist", "troll", "ordinary" };

        static SocialCatalog.TalkTopic H(string id, string th, string en, string mbti, bool deep, params string[] traits) =>
            new SocialCatalog.TalkTopic(id, "heart", th, en, HG_All, traits, mbti, deep, false, "");

        public static readonly SocialCatalog.TalkTopic[] HeartTopics =
        {
            H("hrt_type", "ถามสเปก", "Their type", "F", false, "talkative", "curious", "cheerful"),
            H("hrt_compliment", "ชมรอยยิ้ม", "Their smile", "F", false, "cheerful", "emotional", "good_mood"),
            H("hrt_weekend", "มีนัดวันหยุดไหม", "Weekend plans", "E", false, "sociable", "easygoing"),
            H("hrt_dream", "ฝันหลังเรียนจบ", "Dreams after school", "N", true, "idealist", "planner", "quiet", "curious"),
            H("hrt_horoscope", "ดูดวงความรัก", "Love horoscope", "F", false, "superstitious", "cheerful", "curious"),
            H("hrt_bloodtype", "กรุ๊ปเลือดกับนิสัย", "Blood types", "F", false, "superstitious", "talkative", "curious"),
            H("hrt_worry", "เรื่องที่เขากังวล", "Their worries", "F", true, "sensitive_feelings", "anxious", "overthinker"),
            H("hrt_memory", "วันที่ไปด้วยกัน", "Our last outing", "F", false, "emotional", "good_memory"),
            H("hrt_future_us", "อนาคตของเรา", "Our future", "N", true, "planner", "serious", "promise_keeper"),
            H("hrt_ex_checkin", "ถามว่าสบายดีไหม", "Ask how they are", "F", false, "forgiving", "kind"),
            H("hrt_ex_guilt", "พูดประชด", "Sarcastic jab", "T", false, "grudge"),
            // หัวข้อสายหัวใจสำหรับ 4 เส้นทางรักใหม่ (Hostility Patch)
            H("hrt_redeem_past", "เรื่องที่เคยผิดใจ", "Old grudges", "F", true, "forgiving", "honest", "emotional"),
            H("hrt_safe_harbor", "มีอะไรบอกเราได้", "I'm here for you", "F", true, "kind", "loyal_bro", "sensitive_feelings"),
            H("hrt_toxic_test", "ประชดหยั่งเชิง", "Testing jab", "T", false, "jealous", "hot_headed", "grudge"),
            H("hrt_tease_flirt", "แซวกลับ", "Tease back", "E", false, "funny", "confident", "sly"),
        };

        public static SocialCatalog.TalkTopic FindHeartTopic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var t in HeartTopics) if (t.Id == id) return t;
            return null;
        }

        public static bool IsHeartTopic(string id) => FindHeartTopic(id) != null;

        // ---------- ฉากหัวใจ ----------
        public sealed class SceneDef
        {
            public readonly string Id;
            public readonly string Emoji;
            public readonly string[][] Beats;   // ตัวเลือกของแต่ละจังหวะ (ฉากที่ตัวเลือกขึ้นกับผลกลางฉากใช้ RomanceSystem.ChoicesOf)
            public readonly bool FromTurn;       // true = เด้งตอนเดินเทิร์น (ต้องตอบ) · false = ผู้เล่นเริ่มเองจากการ์ดคน

            public SceneDef(string id, string emoji, bool fromTurn, params string[][] beats)
            {
                Id = id; Emoji = emoji; FromTurn = fromTurn; Beats = beats;
            }
        }

        static string[] C(params string[] ids) => ids;

        public static readonly SceneDef[] Scenes =
        {
            // ----- ฉากบทสนทนายาวหลายจังหวะ (5 จุดเปลี่ยนสำคัญ) -----
            new SceneDef("confess", "💌", false, C("classroom", "library", "club", "date", "friend"), C("sincere", "playful", "direct"), C("secret", "open")),
            new SceneDef("jealous", "🌧️", true, C("explain", "defensive", "reassure"), C("apologize", "ask_trust", "turn_back")),
            new SceneDef("crisis", "🫂", true, C("stay", "practical", "space"), C("together", "pause", "let_go")),
            new SceneDef("breakup", "🍂", false, C("studies", "honest", "blame"), C("thanks", "friends", "walk_away")),
            new SceneDef("ex_reunion", "🌙", false, C("apologize", "reminisce", "clear_air"), C("try_again", "stay_friends", "close_chapter")),

            // ----- ฉากจาก NPC และเหตุการณ์ทางแยก -----
            new SceneDef("npc_confess", "💗", true, C("accept_secret", "accept_open", "need_time", "decline")),
            new SceneDef("npc_breakup", "🍂", true, C("accept", "beg", "angry")),
            new SceneDef("friend_probe", "🤭", true, C("hint_yes", "nobody", "joke")),
            new SceneDef("bestie_crush", "💬", true, C("matchmake", "cheer", "stay_out")),
            new SceneDef("bestie_same", "💔", true, C("give_way", "fair_fight", "secret_pursue")),
            new SceneDef("rival_suitor", "⚡", true, C("make_move", "step_back", "ask_intel")),
            new SceneDef("rival_on_partner", "😤", true, C("stand_by", "trust_partner", "confront")),
            new SceneDef("exam_storm", "📚", true, C("study_together", "promise_after", "go_silent")),
            new SceneDef("broke_date", "🪙", true, C("free_date", "they_treat", "cancel_honest")),
            new SceneDef("grounded_date", "🏠", true, C("tell_truth", "sneak_out", "library_visit")),
            new SceneDef("seat_split", "🪑", true, C("accept", "pass_notes", "after_class")),
            new SceneDef("partner_family", "👪", true, C("take_challenge", "keep_secret", "step_back")),
            new SceneDef("couple_goal", "🎯", true, C("clean_term", "same_room", "no_goal")),
            new SceneDef("trait_shift", "🌱", true, C("embrace", "stay_self")),
            new SceneDef("two_timing", "🚂", true, C("confess_all", "lie", "choose_one")),
            new SceneDef("npc_cheat", "🥀", true, C("confront", "forgive", "break_up")),
            new SceneDef("rebound", "🪞", true, C("be_honest", "push_through", "step_back")),
            new SceneDef("quiet_envy", "🏅", true, C("proud", "sarcastic", "study_help")),
            new SceneDef("heartbreak", "🌧️", true, C("move_seat", "vent_bestie", "keep_in")),
            new SceneDef("memory_choice", "📦", true, C("drawer", "keep", "reach_out")),

            // ----- บทสรุปหัวใจวันจบ ม.6 -----
            new SceneDef("grad_couple", "🎓", true, C("promise", "honest_future", "thank_you")),
            new SceneDef("grad_ex", "🎓", true, C("thank", "apologize", "wish_well")),
            new SceneDef("grad_secret", "🎓", true, C("confess_now", "write_note", "keep_secret")),

            // ----- 4 ฉากเส้นทางความรักจากความขัดแย้งและการบูลลี่ (Hostility Patch) -----
            new SceneDef("enemies_spark", "🔥", true, C("admit_changed", "stay_guarded", "mock_old_days")),
            new SceneDef("protector_bond", "🛡️", true, C("stay_close", "reassure_gentle", "keep_friendly")),
            new SceneDef("toxic_clash", "💔", true, C("heal_together", "embrace_chaos", "walk_away_toxic")),
            new SceneDef("tease_confess", "😏", true, C("flirt_back", "call_out_blush", "brush_off_tease")),

            // ----- ค้นพบตัวเอง: เพศวิถีขยับได้ระหว่างเล่น (RomanceDiscovery.cs) -----
            new SceneDef("self_wonder", "🌫️", true, C("lean_in", "ask_bestie", "push_away")),
            new SceneDef("self_discover", "🌈", true, C("same", "bisexual", "unsure", "not_ready")),
            new SceneDef("npc_discover", "🌱", true, C("support", "listen", "joke")),
            new SceneDef("partner_closet", "🤫", true, C("wait", "encourage", "push")),
        };

        public static SceneDef FindScene(string id)
        {
            foreach (var s in Scenes) if (s.Id == id) return s;
            return null;
        }

        /// <summary>คำชวนจาก NPC ฝั่งหัวใจ (ต่อจาก NpcInviteSystem)</summary>
        public static readonly string[] InviteKinds = { "heart", "date_ask", "comfort", "birthday" };
        public static bool IsRomanceInvite(string kind) => Array.IndexOf(InviteKinds, kind) >= 0;
    }
}
