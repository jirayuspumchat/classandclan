using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// คลังข้อมูลคงที่ทั้งหมดของระบบความสัมพันธ์โฉมใหม่:
    /// - 3 มิติ x 15 สถานะ = 45 สถานะ (7 หลัก + 8 พิเศษ/ผสมอดีต) พร้อมผลต่อพลังงานและ Fatigue
    /// - หัวข้อคุยทั่วไป 180 เรื่อง + หัวข้อเจาะจง 20 เรื่อง + รายชื่อ 192 ประเทศ
    /// - กิจกรรมในโรงเรียน 20 เกม + นอกโรงเรียน 12 กิจกรรม
    /// - สถานการณ์ชีวิต NPC 12 แบบ + เหตุการณ์สุ่มหลังจบเทิร์น 5 เหตุการณ์ + โครงไอเทมของขวัญ
    /// </summary>
    public static class SocialCatalog
    {
        public sealed class StatusDef
        {
            public readonly string Id;
            public readonly int Index;
            public readonly bool IsSpecial;
            public readonly string Tone; // good · special · neutral · warn · bad
            public readonly int EnergyDelta;
            public readonly int FatigueDelta;

            public StatusDef(string id, int index, bool isSpecial, string tone, int energyDelta, int fatigueDelta)
            {
                Id = id; Index = index; IsSpecial = isSpecial; Tone = tone;
                EnergyDelta = energyDelta; FatigueDelta = fatigueDelta;
            }
        }

        // ================= 15 สถานะความสนิท (7 หลัก + 8 พิเศษ/ผสมอดีต) =================
        public static readonly StatusDef[] CloseStatuses =
        {
            // 7 หลัก
            new StatusDef("stranger", 0, false, "neutral", +2, +3),
            new StatusDef("just_known", 1, false, "neutral", +1, +2),
            new StatusDef("acquaintance", 2, false, "neutral", 0, +1),
            new StatusDef("talk_not_friend", 3, false, "neutral", 0, 0),
            new StatusDef("friend", 4, false, "good", -1, -1),
            new StatusDef("close_friend", 5, false, "good", -2, -2),
            new StatusDef("best_friend", 6, false, "good", -3, -3),
            // 8 พิเศษ / ผสมอดีต (1+2)
            new StatusDef("drifted_apart", 7, true, "warn", +1, +2),
            new StatusDef("awkward_ex_friend", 8, true, "bad", +2, +4),
            new StatusDef("reconciled_buddy", 9, true, "special", -1, -1),
            new StatusDef("kindred_mind", 10, true, "special", -3, -4),
            new StatusDef("chaotic_duo", 11, true, "special", -2, -2),
            new StatusDef("secret_ally", 12, true, "special", -1, -1),
            new StatusDef("frenemy", 13, true, "warn", +1, +2),
            new StatusDef("sworn_friend", 14, true, "special", -4, -4),
        };

        // ================= 15 สถานะความเชื่อใจ (7 หลัก + 8 พิเศษ/ผสมอดีต) =================
        public static readonly StatusDef[] TrustStatuses =
        {
            // 7 หลัก
            new StatusDef("wary", 0, false, "bad", +2, +3),
            new StatusDef("guarded", 1, false, "warn", +1, +2),
            new StatusDef("neutral_trust", 2, false, "neutral", 0, +1),
            new StatusDef("okay_trust", 3, false, "neutral", 0, 0),
            new StatusDef("trusted", 4, false, "good", -1, -1),
            new StatusDef("confidant", 5, false, "good", -1, -2),
            new StatusDef("unconditional", 6, false, "good", -2, -3),
            // 8 พิเศษ / ผสมอดีต
            new StatusDef("broken_glass", 7, true, "bad", +2, +4),
            new StatusDef("once_bitten", 8, true, "warn", +1, +1),
            new StatusDef("vault_keeper", 9, true, "special", -1, -2),
            new StatusDef("debt_tested", 10, true, "special", -1, -1),
            new StatusDef("blind_faith", 11, true, "special", -2, -2),
            new StatusDef("transactional", 12, true, "warn", +1, +1),
            new StatusDef("fragile_peace", 13, true, "warn", +1, +2),
            new StatusDef("crisis_anchor", 14, true, "special", -2, -3),
        };

        // ================= 15 สถานะความนับถือ (7 หลัก + 8 พิเศษ/ผสมอดีต) =================
        public static readonly StatusDef[] RespectStatuses =
        {
            // 7 หลัก
            new StatusDef("despised", 0, false, "bad", +2, +3),
            new StatusDef("looked_down", 1, false, "warn", +1, +2),
            new StatusDef("ordinary_view", 2, false, "neutral", 0, 0),
            new StatusDef("acknowledged", 3, false, "neutral", 0, 0),
            new StatusDef("respected", 4, false, "good", -1, -1),
            new StatusDef("admired", 5, false, "good", -1, -1),
            new StatusDef("role_model", 6, false, "good", -1, -2),
            // 8 พิเศษ / ผสมอดีต
            new StatusDef("fallen_idol", 7, true, "bad", +1, +3),
            new StatusDef("redeemed", 8, true, "special", -1, -1),
            new StatusDef("worthy_rival", 9, true, "special", 0, -1),
            new StatusDef("academic_patron", 10, true, "special", -1, -1),
            new StatusDef("fear_respect", 11, true, "warn", +1, +2),
            new StatusDef("ideology_comrade", 12, true, "special", -1, -1),
            new StatusDef("quiet_mentor", 13, true, "special", -1, -2),
            new StatusDef("disillusioned", 14, true, "bad", +2, +3),
        };

        public static StatusDef FindStatus(StatusDef[] list, string id)
        {
            if (list == null || list.Length == 0) return null;
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < list.Length; i++)
                    if (list[i].Id == id) return list[i];
            }
            return list[0];
        }

        // ================= สถานการณ์ชีวิต NPC 12 แบบ =================
        public static readonly string[] Situations =
        {
            "normal", "exam_crunch", "family_pressure", "short_money",
            "friend_drama", "feeling_lonely", "club_rush", "proud_moment",
            "sleep_deprived", "hurt_by_player", "rumor_target", "inspired",
        };

        // ================= โครงไอเทมของขวัญ (เตรียมไว้ก่อน ยังไม่มีของ) =================
        public sealed class ItemDef
        {
            public readonly string Id;
            public readonly string Category;
            public readonly int Price;
            public readonly string[] LikedTraits;
            public ItemDef(string id, string category, int price, params string[] likedTraits)
            {
                Id = id; Category = category; Price = price; LikedTraits = likedTraits ?? Array.Empty<string>();
            }
        }

        /// <summary>ของในสหกรณ์ (docs/zone2-3-rooms.md ส่วนที่ 4.2) use = ใช้เองหรือใช้ในห้องอื่น · card กับ gift = ให้คน</summary>
        public static ItemDef[] Items => CommonRoomSystem.NewRoomsOpen ? CoopGoods : Array.Empty<ItemDef>();
        static readonly ItemDef[] CoopGoods =
        {
            new ItemDef("inhaler", "use", 15),
            new ItemDef("water", "use", 10),
            new ItemDef("towel", "use", 15),
            new ItemDef("electrolyte", "use", 12),
            new ItemDef("plaster", "use", 15),
            new ItemDef("uniform", "use", 30),
            new ItemDef("materials", "use", 45),
            new ItemDef("posterkit", "use", 35),
            new ItemDef("supplies", "use", 30),
            new ItemDef("card", "card", 10),
            new ItemDef("snack_box", "gift", 30, "foodie", "sociable", "easygoing", "cheerful"),
            new ItemDef("planner", "gift", 40, "planner", "diligent", "nerd", "bookworm", "meticulous"),
            new ItemDef("keychain", "gift", 50, "fashionista", "animal_lover", "clingy", "sensitive_feelings"),
            new ItemDef("wristband", "gift", 60, "sporty", "health_nut", "competitive", "hyper"),
            new ItemDef("color_pens", "gift", 80, "artsy", "music_lover", "perfectionist", "hands_on"),
            new ItemDef("puzzle_cube", "gift", 120, "gamer", "techie", "quick_witted", "curious"),
        };

        // ================= หัวข้อสนทนาทั่วไป 180 เรื่อง (11 หมวด) =================
        public static readonly string[] TopicCategories =
        {
            "school", "study", "games", "media", "music", "sports", "food", "social", "hobby", "mind", "world",
        };

        public sealed class TalkTopic
        {
            public readonly string Id;
            public readonly string Category;
            public readonly string Th;
            public readonly string En;
            public readonly string[] FavGroups;
            public readonly string[] FavTraits;
            public readonly string MbtiHint;  // เช่น "N", "T", "F", "E", "I", "J", "P"
            public readonly bool IsDeep;
            public readonly bool IsSpecific;
            public readonly string SubKind;   // "" · country · province · subject · activity · job · mbti · religion · party · group · zodiac · music_genre · game_genre · movie_genre · faculty · issue

            public TalkTopic(string id, string cat, string th, string en, string[] groups, string[] traits, string mbti = "", bool deep = false, bool specific = false, string subKind = "")
            {
                Id = id; Category = cat; Th = th; En = en;
                FavGroups = groups ?? Array.Empty<string>();
                FavTraits = traits ?? Array.Empty<string>();
                MbtiHint = mbti ?? "";
                IsDeep = deep;
                IsSpecific = specific;
                SubKind = subKind ?? "";
            }

            public string Label()
            {
                if (IsSpecific && Loc.TryGetIn(Loc.Current, "game.soc.spec." + Id, out var locSpec)) return locSpec;
                if (Loc.TryGetIn(Loc.Current, "game.soc.topic." + Id, out var loc)) return loc;
                return Loc.Current == "th" ? Th : En;
            }
        }

        static readonly string[] G_Nerd = { "nerd" };
        static readonly string[] G_Jock = { "jock" };
        static readonly string[] G_Art = { "artist" };
        static readonly string[] G_Act = { "activist" };
        static readonly string[] G_Troll = { "troll" };
        static readonly string[] G_Ord = { "ordinary" };
        static readonly string[] G_Social = { "activist", "troll", "ordinary" };
        static readonly string[] G_All = { "nerd", "jock", "artist", "activist", "troll", "ordinary" };

        static TalkTopic T(string id, string cat, string th, string en, string[] g, string mbti = "", bool deep = false, params string[] tr) =>
            new TalkTopic(id, cat, th, en, g, tr, mbti, deep, false, "");

        public static readonly TalkTopic[] RegularTopics =
        {
            // ---- 1. ชีวิตประจำวัน & สภาพอากาศ (20) ----
            T("sc01", "school", "สภาพอากาศ", "Weather", G_All, "S", false, "nature_lover", "easygoing"),
            T("sc02", "school", "ฤดูกาล", "Seasons", G_All, "F", false, "nature_lover", "calm"),
            T("sc03", "school", "วันหยุดสุดสัปดาห์", "Weekends", G_All, "P", false, "easygoing", "homebody"),
            T("sc04", "school", "การเดินทางมาเรียน", "School Commute", G_Ord, "S", false, "pragmatic"),
            T("sc05", "school", "การนอนหลับ", "Sleep & Rest", G_Ord, "P", false, "sleepyhead", "lazy"),
            T("sc06", "school", "โรงอาหาร", "School Cafeteria", G_All, "S", false, "foodie"),
            T("sc07", "school", "ห้องเรียนของเรา", "Our Classroom", G_Social, "E", false, "sociable"),
            T("sc08", "school", "คุณครูในโรงเรียน", "Teachers", G_Social, "S", false, "observant"),
            T("sc09", "school", "ตารางเรียน", "Class Schedule", G_Nerd, "J", false, "planner"),
            T("sc10", "school", "กิจกรรมโรงเรียน", "School Events", G_Act, "E", false, "volunteer", "cheerful"),
            T("sc11", "school", "ชุดนักเรียน", "School Uniform", G_Art, "S", false, "fashionista"),
            T("sc12", "school", "ระเบียบโรงเรียน", "School Rules", G_Act, "T", true, "fair", "rule_follower"),
            T("sc13", "school", "หลังเลิกเรียน", "After School", G_All, "P", false, "sociable"),
            T("sc14", "school", "เวลาพักเที่ยง", "Lunch Break", G_All, "E", false, "foodie", "cheerful"),
            T("sc15", "school", "วันเปิดเทอม", "New Semester", G_Ord, "J", false, "optimist"),
            T("sc16", "school", "วันปิดเทอม", "School Break", G_All, "P", false, "traveler", "cheerful"),
            T("sc17", "school", "การบ้าน", "Homework", G_Nerd, "J", false, "diligent", "procrastinator"),
            T("sc18", "school", "งานกลุ่ม", "Group Projects", G_Social, "E", false, "team_player"),
            T("sc19", "school", "เพื่อนร่วมชั้น", "Classmates", G_Social, "E", false, "sociable"),
            T("sc20", "school", "บรรยากาศโรงเรียน", "Campus Vibe", G_Art, "F", false, "calm", "observant"),

            // ---- 2. การเรียน & อนาคต (15) ----
            T("st01", "study", "การสอบ", "Exams", G_Nerd, "J", false, "diligent", "anxious"),
            T("st02", "study", "เกรดเฉลี่ย", "Grades & GPA", G_Nerd, "T", true, "serious", "competitive"),
            T("st03", "study", "การจดโน้ต", "Note-Taking", G_Nerd, "J", false, "meticulous", "planner"),
            T("st04", "study", "การเรียนพิเศษ", "Tutoring", G_Nerd, "J", false, "diligent"),
            T("st05", "study", "การแบ่งเวลา", "Time Management", G_Nerd, "J", true, "planner", "steady"),
            T("st06", "study", "ความฝันในอนาคต", "Future Dreams", G_Act, "N", true, "idealist", "curious"),
            T("st07", "study", "มหาลัย", "University", G_Nerd, "J", true, "planner", "serious"),
            T("st08", "study", "ทุนการศึกษา", "Scholarships", G_Nerd, "N", true, "diligent", "traveler"),
            T("st09", "study", "ภาษาต่างประเทศ", "Foreign Languages", G_Nerd, "N", false, "curious", "traveler"),
            T("st10", "study", "การพรีเซนต์", "Presentations", G_Act, "E", false, "confident", "shy"),
            T("st11", "study", "พอร์ตโฟลิโอ", "Portfolios", G_Nerd, "J", true, "planner", "artsy"),
            T("st12", "study", "การทำงานพาร์ทไทม์", "Part-Time Jobs", G_Ord, "T", true, "pragmatic", "thrifty"),
            T("st13", "study", "ธุรกิจส่วนตัว", "Entrepreneurship", G_Act, "T", true, "leader", "pragmatic"),
            T("st14", "study", "ทักษะชีวิต", "Life Skills", G_Ord, "S", true, "hands_on", "steady"),
            T("st15", "study", "แรงบันดาลใจ", "Inspiration", G_Art, "N", true, "idealist", "optimist"),

            // ---- 3. เกม & เทคโนโลยี (20) ----
            T("gm01", "games", "เกมออนไลน์", "Online Games", G_Troll, "E", false, "gamer", "sociable"),
            T("gm02", "games", "เกมมือถือ", "Mobile Games", G_Ord, "S", false, "gamer", "easygoing"),
            T("gm03", "games", "เกมคอมพิวเตอร์", "PC Gaming", G_Nerd, "T", false, "gamer", "techie"),
            T("gm04", "games", "อีสปอร์ต", "Esports", G_Jock, "E", false, "gamer", "competitive"),
            T("gm05", "games", "เกมเนื้อเรื่อง", "Story Games", G_Art, "F", true, "gamer", "emotional"),
            T("gm06", "games", "เกมสยองขวัญ", "Horror Games", G_Troll, "E", false, "gamer", "brave"),
            T("gm07", "games", "เกมชิล ๆ", "Cozy Games", G_Art, "I", false, "gamer", "calm"),
            T("gm08", "games", "เกมกาชา", "Gacha Games", G_Ord, "P", false, "gamer", "big_spender"),
            T("gm09", "games", "บอร์ดเกม", "Board Games", G_Social, "E", false, "planner", "sociable"),
            T("gm10", "games", "เกมย้อนยุค", "Retro Games", G_Nerd, "S", false, "gamer", "bookworm"),
            T("gm11", "games", "สมาร์ตโฟน", "Smartphones", G_Ord, "S", false, "techie", "social_media"),
            T("gm12", "games", "คอมพิวเตอร์", "Computers", G_Nerd, "T", false, "techie", "nerd"),
            T("gm13", "games", "ปัญญาประดิษฐ์ (AI)", "Artificial Intelligence", G_Nerd, "N", true, "techie", "curious"),
            T("gm14", "games", "หุ่นยนต์", "Robotics", G_Nerd, "T", false, "techie", "hands_on"),
            T("gm15", "games", "การเขียนโค้ด", "Coding", G_Nerd, "T", false, "techie", "planner"),
            T("gm16", "games", "แก็ดเจ็ต", "Gadgets", G_Nerd, "S", false, "techie", "curious"),
            T("gm17", "games", "สตรีมเมอร์", "Streamers", G_Troll, "E", false, "gamer", "funny"),
            T("gm18", "games", "โลกเสมือน (VR)", "Virtual Reality", G_Nerd, "N", false, "techie", "curious"),
            T("gm19", "games", "อินเทอร์เน็ต", "The Internet", G_Ord, "N", false, "social_media", "techie"),
            T("gm20", "games", "ความมั่นคงไซเบอร์", "Cybersecurity", G_Nerd, "T", true, "techie", "observant"),

            // ---- 4. หนัง ซีรีส์ & หนังสือ (20) ----
            T("md01", "media", "ภาพยนตร์", "Movies", G_All, "N", false, "series_addict", "artsy"),
            T("md02", "media", "ซีรีส์", "TV Series", G_All, "F", false, "series_addict"),
            T("md03", "media", "อนิเมะ", "Anime", G_Art, "N", false, "series_addict", "artsy"),
            T("md04", "media", "มังงะและการ์ตูน", "Manga & Comics", G_Art, "P", false, "bookworm", "artsy"),
            T("md05", "media", "นิยาย", "Novels", G_Nerd, "I", false, "bookworm", "homebody"),
            T("md06", "media", "หนังผี", "Horror Movies", G_Troll, "E", false, "brave", "funny"),
            T("md07", "media", "หนังรักโรแมนติก", "Romance Films", G_Ord, "F", false, "emotional", "cheerful"),
            T("md08", "media", "หนังไซไฟ", "Sci-Fi Movies", G_Nerd, "N", true, "theorist", "curious"),
            T("md09", "media", "หนังสืบสวน", "Mystery & Crime", G_Nerd, "T", false, "observant", "theorist"),
            T("md10", "media", "หนังตลก", "Comedy Films", G_Troll, "E", false, "funny", "cheerful"),
            T("md11", "media", "สารคดี", "Documentaries", G_Nerd, "T", true, "curious", "bookworm"),
            T("md12", "media", "การ์ตูนวัยเด็ก", "Childhood Cartoons", G_All, "F", false, "cheerful", "optimist"),
            T("md13", "media", "ซีรีส์เกาหลี", "K-Dramas", G_Art, "F", false, "series_addict", "emotional"),
            T("md14", "media", "ละครไทย", "Thai Dramas", G_Ord, "S", false, "series_addict", "talkative"),
            T("md15", "media", "รายการวาไรตี้", "Variety Shows", G_Social, "E", false, "funny", "cheerful"),
            T("md16", "media", "พอดแคสต์", "Podcasts", G_Nerd, "I", false, "listener", "curious"),
            T("md17", "media", "โรงภาพยนตร์", "Cinema Experience", G_Ord, "S", false, "series_addict"),
            T("md18", "media", "นักแสดงที่ชอบ", "Favorite Actors", G_Art, "F", false, "series_addict", "fashionista"),
            T("md19", "media", "แฟนฟิค", "Fanfiction", G_Art, "I", false, "bookworm", "artsy"),
            T("md20", "media", "การอ่านหนังสือ", "Reading Habits", G_Nerd, "I", true, "bookworm", "calm"),

            // ---- 5. ดนตรี & ศิลปะ (15) ----
            T("ms01", "music", "เสียงเพลง", "Music", G_All, "F", false, "music_lover", "calm"),
            T("ms02", "music", "คอนเสิร์ต", "Concerts", G_Art, "E", false, "music_lover", "hyper"),
            T("ms03", "music", "เพลงป๊อป", "Pop Music", G_Social, "E", false, "music_lover", "cheerful"),
            T("ms04", "music", "เพลงอินดี้", "Indie Music", G_Art, "N", true, "music_lover", "artsy"),
            T("ms05", "music", "K-Pop & T-Pop", "K-Pop & T-Pop", G_Social, "E", false, "music_lover", "fashionista"),
            T("ms06", "music", "เพลงร็อก", "Rock Music", G_Jock, "E", false, "music_lover", "hyper"),
            T("ms07", "music", "ฮิปฮอปและแร็ป", "Hip-Hop & Rap", G_Troll, "E", false, "expressive", "music_lover"),
            T("ms08", "music", "เพลงเศร้า", "Sad Songs", G_Art, "F", true, "emotional", "music_lover"),
            T("ms09", "music", "เพลงเก่า", "Oldies & Classics", G_Ord, "S", false, "music_lover", "calm"),
            T("ms10", "music", "เครื่องดนตรี", "Instruments", G_Art, "P", false, "music_lover", "hands_on"),
            T("ms11", "music", "การร้องเพลง", "Singing", G_Art, "E", false, "music_lover", "expressive"),
            T("ms12", "music", "การเต้น", "Dancing", G_Jock, "E", false, "sporty", "music_lover"),
            T("ms13", "music", "ศิลปะและการวาดรูป", "Art & Drawing", G_Art, "N", false, "artsy", "meticulous"),
            T("ms14", "music", "การถ่ายภาพ", "Photography", G_Art, "S", false, "artsy", "observant"),
            T("ms15", "music", "งานออกแบบ", "Design & Aesthetics", G_Art, "N", false, "artsy", "fashionista"),

            // ---- 6. กีฬา & สุขภาพ (15) ----
            T("sp01", "sports", "กีฬา", "Sports", G_Jock, "S", false, "sporty", "health_nut"),
            T("sp02", "sports", "ฟุตบอล", "Football", G_Jock, "E", false, "sporty", "competitive"),
            T("sp03", "sports", "บาสเกตบอล", "Basketball", G_Jock, "S", false, "sporty", "team_player"),
            T("sp04", "sports", "แบดมินตัน", "Badminton", G_Jock, "S", false, "sporty", "health_nut"),
            T("sp05", "sports", "วอลเลย์บอล", "Volleyball", G_All, "E", false, "sporty", "team_player"),
            T("sp06", "sports", "การวิ่งออกกำลังกาย", "Running & Jogging", G_Jock, "J", false, "health_nut", "steady"),
            T("sp07", "sports", "ว่ายน้ำ", "Swimming", G_Jock, "S", false, "sporty", "calm"),
            T("sp08", "sports", "ฟิตเนส", "Fitness & Gym", G_Jock, "J", false, "health_nut", "confident"),
            T("sp09", "sports", "มวยไทย", "Muay Thai", G_Jock, "S", false, "brave", "sporty"),
            T("sp10", "sports", "ปั่นจักรยาน", "Cycling", G_Jock, "S", false, "nature_lover", "health_nut"),
            T("sp11", "sports", "ปิงปอง", "Table Tennis", G_Jock, "S", false, "quick_witted", "sporty"),
            T("sp12", "sports", "สุขภาพร่างกาย", "Physical Health", G_Jock, "J", false, "health_nut", "pragmatic"),
            T("sp13", "sports", "สุขภาพจิต", "Mental Health", G_Art, "F", true, "listener", "considerate"),
            T("sp14", "sports", "กีฬาโอลิมปิก", "Olympics", G_Jock, "E", false, "sporty", "curious"),
            T("sp15", "sports", "กิจกรรมกลางแจ้ง", "Outdoor Sports", G_Jock, "P", false, "nature_lover", "traveler"),

            // ---- 7. อาหาร & ของกิน (15) ----
            T("fd01", "food", "อาหารไทย", "Thai Food", G_All, "S", false, "foodie"),
            T("fd02", "food", "สตรีทฟู้ด", "Street Food", G_All, "E", false, "foodie", "easygoing"),
            T("fd03", "food", "หมูกระทะและชาบู", "BBQ & Hotpot", G_All, "E", false, "foodie", "sociable"),
            T("fd04", "food", "ชานมและเครื่องดื่ม", "Boba & Drinks", G_Ord, "S", false, "foodie"),
            T("fd05", "food", "กาแฟและคาเฟ่", "Coffee & Cafes", G_Art, "I", false, "foodie", "calm"),
            T("fd06", "food", "ของหวานและเบเกอรี่", "Desserts & Bakery", G_Ord, "F", false, "foodie", "cheerful"),
            T("fd07", "food", "อาหารญี่ปุ่น", "Japanese Food", G_Ord, "S", false, "foodie", "traveler"),
            T("fd08", "food", "อาหารเกาหลี", "Korean Food", G_Social, "S", false, "foodie"),
            T("fd09", "food", "อาหารเผ็ด", "Spicy Food", G_Ord, "S", false, "foodie", "brave"),
            T("fd10", "food", "การทำอาหาร", "Cooking", G_Art, "P", false, "home_cook", "hands_on"),
            T("fd11", "food", "อาหารคลีน", "Healthy Eating", G_Jock, "J", false, "health_nut"),
            T("fd12", "food", "ขนมขบเคี้ยว", "Snacks", G_Ord, "S", false, "foodie", "easygoing"),
            T("fd13", "food", "ผลไม้", "Fruits", G_Ord, "S", false, "health_nut", "nature_lover"),
            T("fd14", "food", "บุฟเฟต์", "Buffets", G_All, "E", false, "foodie", "big_spender"),
            T("fd15", "food", "มื้อดึก", "Late-Night Cravings", G_Troll, "P", false, "foodie", "sleepyhead"),

            // ---- 8. โซเชียล & แฟชั่น (15) ----
            T("so01", "social", "โซเชียลมีเดีย", "Social Media", G_Social, "E", false, "social_media", "talkative"),
            T("so02", "social", "มีมและมุกตลก", "Memes & Humor", G_Troll, "P", false, "funny", "social_media"),
            T("so03", "social", "เทรนด์ไวรัล", "Viral Trends", G_Social, "E", false, "social_media", "curious"),
            T("so04", "social", "แฟชั่นการแต่งตัว", "Fashion & Style", G_Art, "S", false, "fashionista", "good_looking"),
            T("so05", "social", "สกินแคร์และดูแลตัวเอง", "Skincare & Grooming", G_Art, "S", false, "good_looking", "health_nut"),
            T("so06", "social", "ยูทูบเบอร์", "YouTubers", G_Ord, "E", false, "social_media", "funny"),
            T("so07", "social", "คลิปสั้น", "Short Videos", G_Ord, "P", false, "social_media"),
            T("so08", "social", "การช้อปปิ้งออนไลน์", "Online Shopping", G_Ord, "S", false, "big_spender", "thrifty"),
            T("so09", "social", "ของสะสม", "Collectibles", G_Art, "P", false, "artsy", "big_spender"),
            T("so10", "social", "กล้องถ่ายรูป", "Cameras", G_Art, "S", false, "artsy", "techie"),
            T("so11", "social", "ทรงผม", "Hairstyles", G_Art, "S", false, "fashionista", "good_looking"),
            T("so12", "social", "น้ำหอมและกลิ่น", "Perfumes & Scents", G_Art, "S", false, "fashionista"),
            T("so13", "social", "ดราม่าออนไลน์", "Online Drama", G_Act, "E", true, "gossip", "social_media"),
            T("so14", "social", "การพักโซเชียล", "Digital Detox", G_Nerd, "I", true, "calm", "loner"),
            T("so15", "social", "ภาษาและศัพท์วัยรุ่น", "Teen Slang", G_Troll, "E", false, "funny", "talkative"),

            // ---- 9. งานอดิเรก ธรรมชาติ & ท่องเที่ยว (15) ----
            T("hb01", "hobby", "สัตว์เลี้ยง", "Pets", G_All, "F", false, "animal_lover", "kind"),
            T("hb02", "hobby", "น้องแมวและน้องหมา", "Cats & Dogs", G_All, "F", false, "animal_lover"),
            T("hb03", "hobby", "การท่องเที่ยว", "Travel", G_All, "P", false, "traveler", "curious"),
            T("hb04", "hobby", "ทะเล", "Beaches", G_All, "P", false, "traveler", "nature_lover"),
            T("hb05", "hobby", "ภูเขาและแคมป์ปิ้ง", "Mountains & Camping", G_Jock, "P", false, "nature_lover", "traveler"),
            T("hb06", "hobby", "ธรรมชาติและป่าไม้", "Nature & Forests", G_Art, "I", false, "nature_lover", "calm"),
            T("hb07", "hobby", "ต้นไม้และทำสวน", "Plants & Gardening", G_Art, "I", false, "nature_lover", "patient"),
            T("hb08", "hobby", "การจัดห้อง", "Room Decor", G_Art, "J", false, "meticulous", "homebody"),
            T("hb09", "hobby", "งานประดิษฐ์ DIY", "DIY & Crafts", G_Art, "F", false, "hands_on", "artsy"),
            T("hb10", "hobby", "โมเดลและเลโก้", "Models & LEGO", G_Nerd, "S", false, "hands_on", "patient"),
            T("hb11", "hobby", "การเขียนบันทึก", "Journaling", G_Art, "I", true, "quiet", "observant"),
            T("hb12", "hobby", "การออมเงิน", "Saving Money", G_Ord, "J", false, "thrifty", "planner"),
            T("hb13", "hobby", "จิตอาสา", "Volunteering", G_Act, "F", true, "volunteer", "selfless"),
            T("hb14", "hobby", "ท้องฟ้าและดวงดาว", "Sky & Stargazing", G_Art, "N", false, "nature_lover", "calm"),
            T("hb15", "hobby", "การอยู่บ้านพักผ่อน", "Staying Home", G_Ord, "I", false, "homebody", "calm"),

            // ---- 10. ความคิด จิตวิทยา & ความสัมพันธ์ (15) ----
            T("mn01", "mind", "มิตรภาพ", "Friendship", G_All, "F", true, "loyal_bro", "kind"),
            T("mn02", "mind", "ครอบครัว", "Family", G_All, "F", true, "considerate", "listener"),
            T("mn03", "mind", "ความสุขในชีวิต", "Happiness", G_All, "F", true, "optimist", "calm"),
            T("mn04", "mind", "ความเครียดและหมดไฟ", "Stress & Burnout", G_All, "F", true, "overthinker", "resilient"),
            T("mn05", "mind", "จิตวิทยา", "Psychology", G_Nerd, "N", true, "observant", "curious"),
            T("mn06", "mind", "บุคลิกภาพ", "Personality Types", G_Art, "N", true, "observant", "theorist"),
            T("mn07", "mind", "ความฝันตอนกลางคืน", "Dreams", G_Art, "N", false, "curious", "artsy"),
            T("mn08", "mind", "ความทรงจำวัยเด็ก", "Childhood Memories", G_All, "F", true, "emotional", "cheerful"),
            T("mn09", "mind", "การให้อภัย", "Forgiveness", G_Act, "F", true, "forgiving", "kind"),
            T("mn10", "mind", "การพัฒนาตัวเอง", "Self-Improvement", G_Nerd, "J", true, "diligent", "humble"),
            T("mn11", "mind", "ความเหงา", "Loneliness", G_Art, "I", true, "loner", "listener"),
            T("mn12", "mind", "เหตุผลกับความรู้สึก", "Logic vs Emotion", G_Nerd, "N", true, "theorist", "pragmatic"),
            T("mn13", "mind", "ความสำเร็จ", "Success", G_Act, "T", true, "leader", "idealist"),
            T("mn14", "mind", "ความกลัว", "Fears & Phobias", G_Ord, "F", true, "sensitive_feelings", "brave"),
            T("mn15", "mind", "ความลับส่วนตัว", "Personal Secrets", G_All, "I", true, "secret_keeper", "listener"),

            // ---- 11. โลก สังคม & เรื่องลี้ลับ (15) ----
            T("wd01", "world", "สิ่งแวดล้อม", "Environment", G_Act, "N", true, "nature_lover", "idealist"),
            T("wd02", "world", "ภาวะโลกร้อน", "Climate Change", G_Act, "N", true, "nature_lover", "serious"),
            T("wd03", "world", "อวกาศและจักรวาล", "Outer Space", G_Nerd, "N", true, "curious", "theorist"),
            T("wd04", "world", "วิทยาศาสตร์", "Science", G_Nerd, "T", true, "nerd", "curious"),
            T("wd05", "world", "ดวงชะตาและสายมู", "Horoscopes & Luck", G_Ord, "F", false, "superstitious", "cheerful"),
            T("wd06", "world", "เรื่องผีและเรื่องลี้ลับ", "Ghosts & Mysteries", G_Troll, "N", false, "curious", "superstitious"),
            T("wd07", "world", "ข่าวสารบ้านเมือง", "Current News", G_Act, "T", true, "observant", "serious"),
            T("wd08", "world", "เศรษฐกิจและการเงิน", "Economy & Money", G_Nerd, "T", true, "pragmatic", "thrifty"),
            T("wd09", "world", "ความเท่าเทียม", "Equality & Diversity", G_Act, "F", true, "fair", "idealist"),
            T("wd10", "world", "กฎหมายและความยุติธรรม", "Law & Justice", G_Act, "T", true, "fair", "rule_follower"),
            T("wd11", "world", "พลังงานสะอาด", "Clean Energy", G_Nerd, "T", true, "techie", "nature_lover"),
            T("wd12", "world", "รถยนต์และรถไฟฟ้า", "Cars & EVs", G_Jock, "S", false, "techie", "traveler"),
            T("wd13", "world", "การออกแบบเมือง", "City Life", G_Act, "N", true, "planner", "idealist"),
            T("wd14", "world", "สัตว์ป่าและอนุรักษ์", "Wildlife Conservation", G_Act, "F", true, "animal_lover", "volunteer"),
            T("wd15", "world", "โลกในอนาคต", "The Future World", G_Nerd, "N", true, "curious", "theorist"),
        };

        // ================= หัวข้อสนทนาเจาะจง 20 เรื่อง (เลือกเป้าหมายย่อยได้) =================
        public static readonly TalkTopic[] SpecificTopics =
        {
            new TalkTopic("spec_law", "world", "กฎหมายประเทศ...", "Laws of...", G_Act, new[] { "fair", "rule_follower", "theorist", "serious" }, "T", true, true, "country"),
            new TalkTopic("spec_country_culture", "world", "วัฒนธรรมประเทศ...", "Culture of...", G_All, new[] { "traveler", "curious", "artsy" }, "N", false, true, "country"),
            new TalkTopic("spec_country_edu", "study", "การศึกษาประเทศ...", "Education in...", G_Nerd, new[] { "diligent", "curious", "planner" }, "J", true, true, "country"),
            new TalkTopic("spec_country_food", "food", "อาหารประเทศ...", "Cuisine of...", G_All, new[] { "foodie", "home_cook", "traveler" }, "S", false, true, "country"),
            new TalkTopic("spec_country_econ", "world", "เศรษฐกิจประเทศ...", "Economy of...", G_Nerd, new[] { "pragmatic", "thrifty", "serious" }, "T", true, true, "country"),
            new TalkTopic("spec_country_history", "world", "ประวัติศาสตร์ประเทศ...", "History of...", G_Act, new[] { "bookworm", "theorist", "idealist" }, "N", true, true, "country"),
            new TalkTopic("spec_province", "world", "จังหวัด...", "Province...", G_All, new[] { "traveler", "foodie", "nature_lover" }, "S", false, true, "province"),
            new TalkTopic("spec_subject", "study", "วิชาเรียน...", "Subject...", G_Nerd, new[] { "diligent", "nerd", "planner" }, "J", false, true, "subject"),
            new TalkTopic("spec_activity", "hobby", "งานอดิเรก...", "Hobby...", G_All, new[] { "hands_on", "curious", "sociable" }, "P", false, true, "activity"),
            new TalkTopic("spec_job", "study", "อาชีพ...", "Career...", G_Nerd, new[] { "planner", "pragmatic", "serious" }, "J", true, true, "job"),
            new TalkTopic("spec_mbti", "mind", "ไทป์ MBTI...", "MBTI Type...", G_Art, new[] { "observant", "curious", "theorist" }, "N", true, true, "mbti"),
            new TalkTopic("spec_religion", "mind", "ศาสนา...", "Religion...", G_Act, new[] { "considerate", "calm", "idealist" }, "F", true, true, "religion"),
            new TalkTopic("spec_group", "school", "กลุ่มนักเรียน...", "Student Group...", G_Social, new[] { "observant", "sociable", "gossip" }, "E", false, true, "group"),
            new TalkTopic("spec_zodiac", "mind", "ราศี...", "Zodiac...", G_Ord, new[] { "superstitious", "curious", "cheerful" }, "F", false, true, "zodiac"),
            new TalkTopic("spec_music_genre", "music", "แนวเพลง...", "Music Genre...", G_Art, new[] { "music_lover", "artsy" }, "F", false, true, "music_genre"),
            new TalkTopic("spec_game_genre", "games", "แนวเกม...", "Game Genre...", G_Troll, new[] { "gamer", "competitive", "techie" }, "P", false, true, "game_genre"),
            new TalkTopic("spec_movie_genre", "media", "แนวหนัง...", "Movie Genre...", G_Art, new[] { "series_addict", "artsy", "emotional" }, "N", false, true, "movie_genre"),
            new TalkTopic("spec_faculty", "study", "คณะมหาลัย...", "Uni Faculty...", G_Nerd, new[] { "diligent", "planner", "serious" }, "J", true, true, "faculty"),
            new TalkTopic("spec_issue", "school", "ประเด็นโรงเรียน...", "School Issue...", G_Act, new[] { "idealist", "fair", "leader", "expressive" }, "N", true, true, "issue"),
            new TalkTopic("spec_era", "world", "ยุคสมัย...", "Historical Era...", G_Nerd, new[] { "bookworm", "theorist", "curious" }, "N", true, true, "era"),
        };

        public static TalkTopic FindTopic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < RegularTopics.Length; i++)
                if (RegularTopics[i].Id == id) return RegularTopics[i];
            for (int i = 0; i < SpecificTopics.Length; i++)
                if (SpecificTopics[i].Id == id) return SpecificTopics[i];
            return RomanceCatalog.FindHeartTopic(id); // หัวข้อสายหัวใจ (โผล่เฉพาะคนที่เคมีเริ่มก่อตัว)
        }

        // ================= รายชื่อ 192 ประเทศทั่วโลก (สำหรับหัวข้อเจาะจง เช่น กฎหมายประเทศ) =================
        public readonly struct SubOption
        {
            public readonly string Id;
            public readonly string Th;
            public readonly string En;
            public SubOption(string id, string th, string en) { Id = id; Th = th; En = en; }
            public string Label => Loc.Current == "th" ? Th : En;
        }

        public static readonly SubOption[] Countries =
        {
            new SubOption("af", "อัฟกานิสถาน", "Afghanistan"),
            new SubOption("al", "แอลเบเนีย", "Albania"),
            new SubOption("dz", "แอลจีเรีย", "Algeria"),
            new SubOption("ad", "อันดอร์รา", "Andorra"),
            new SubOption("ao", "แองโกลา", "Angola"),
            new SubOption("ag", "แอนติกาและบาร์บูดา", "Antigua and Barbuda"),
            new SubOption("ar", "อาร์เจนตินา", "Argentina"),
            new SubOption("am", "อาร์เมเนีย", "Armenia"),
            new SubOption("au", "ออสเตรเลีย", "Australia"),
            new SubOption("at", "ออสเตรีย", "Austria"),
            new SubOption("az", "อาเซอร์ไบจาน", "Azerbaijan"),
            new SubOption("bs", "บาฮามาส", "Bahamas"),
            new SubOption("bh", "บาห์เรน", "Bahrain"),
            new SubOption("bd", "บังกลาเทศ", "Bangladesh"),
            new SubOption("bb", "บาร์เบโดส", "Barbados"),
            new SubOption("by", "เบลารุส", "Belarus"),
            new SubOption("be", "เบลเยียม", "Belgium"),
            new SubOption("bz", "เบลีซ", "Belize"),
            new SubOption("bj", "เบนิน", "Benin"),
            new SubOption("bt", "ภูฏาน", "Bhutan"),
            new SubOption("bo", "โบลิเวีย", "Bolivia"),
            new SubOption("ba", "บอสเนียและเฮอร์เซโกวีนา", "Bosnia and Herzegovina"),
            new SubOption("bw", "บอตสวานา", "Botswana"),
            new SubOption("br", "บราซิล", "Brazil"),
            new SubOption("bn", "บรูไน", "Brunei"),
            new SubOption("bg", "บัลแกเรีย", "Bulgaria"),
            new SubOption("bf", "บูร์กินาฟาโซ", "Burkina Faso"),
            new SubOption("bi", "บุรุนดี", "Burundi"),
            new SubOption("cv", "กาบูเวร์ดี", "Cabo Verde"),
            new SubOption("kh", "กัมพูชา", "Cambodia"),
            new SubOption("cm", "แคเมอรูน", "Cameroon"),
            new SubOption("ca", "แคนาดา", "Canada"),
            new SubOption("cf", "สาธารณรัฐแอฟริกากลาง", "Central African Republic"),
            new SubOption("td", "ชาด", "Chad"),
            new SubOption("cl", "ชิลี", "Chile"),
            new SubOption("cn", "จีน", "China"),
            new SubOption("co", "โคลอมเบีย", "Colombia"),
            new SubOption("km", "คอโมโรส", "Comoros"),
            new SubOption("cg", "สาธารณรัฐคองโก", "Congo"),
            new SubOption("cd", "สาธารณรัฐประชาธิปไตยคองโก", "DR Congo"),
            new SubOption("cr", "คอสตาริกา", "Costa Rica"),
            new SubOption("ci", "โกตดิวัวร์", "Cote d'Ivoire"),
            new SubOption("hr", "โครเอเชีย", "Croatia"),
            new SubOption("cu", "คิวบา", "Cuba"),
            new SubOption("cy", "ไซปรัส", "Cyprus"),
            new SubOption("cz", "เช็กเกีย", "Czechia"),
            new SubOption("dk", "เดนมาร์ก", "Denmark"),
            new SubOption("dj", "จิบูตี", "Djibouti"),
            new SubOption("dm", "ดอมินีกา", "Dominica"),
            new SubOption("do", "สาธารณรัฐโดมินิกัน", "Dominican Republic"),
            new SubOption("ec", "เอกวาดอร์", "Ecuador"),
            new SubOption("eg", "อียิปต์", "Egypt"),
            new SubOption("sv", "เอลซัลวาดอร์", "El Salvador"),
            new SubOption("gq", "อิเควทอเรียลกินี", "Equatorial Guinea"),
            new SubOption("er", "เอริเทรีย", "Eritrea"),
            new SubOption("ee", "เอสโตเนีย", "Estonia"),
            new SubOption("sz", "เอสวาตีนี", "Eswatini"),
            new SubOption("et", "เอธิโอเปีย", "Ethiopia"),
            new SubOption("fj", "ฟิจิ", "Fiji"),
            new SubOption("fi", "ฟินแลนด์", "Finland"),
            new SubOption("fr", "ฝรั่งเศส", "France"),
            new SubOption("ga", "กาบอง", "Gabon"),
            new SubOption("gm", "แกมเบีย", "Gambia"),
            new SubOption("ge", "จอร์เจีย", "Georgia"),
            new SubOption("de", "เยอรมนี", "Germany"),
            new SubOption("gh", "กานา", "Ghana"),
            new SubOption("gr", "กรีซ", "Greece"),
            new SubOption("gd", "กรีเนดา", "Grenada"),
            new SubOption("gt", "กัวเตมาลา", "Guatemala"),
            new SubOption("gn", "กินี", "Guinea"),
            new SubOption("gw", "กินี-บิสเซา", "Guinea-Bissau"),
            new SubOption("gy", "กายอานา", "Guyana"),
            new SubOption("ht", "เฮติ", "Haiti"),
            new SubOption("hn", "ฮอนดูรัส", "Honduras"),
            new SubOption("hu", "ฮังการี", "Hungary"),
            new SubOption("is", "ไอซ์แลนด์", "Iceland"),
            new SubOption("in", "อินเดีย", "India"),
            new SubOption("id", "อินโดนีเซีย", "Indonesia"),
            new SubOption("ir", "อิหร่าน", "Iran"),
            new SubOption("iq", "อิรัก", "Iraq"),
            new SubOption("ie", "ไอร์แลนด์", "Ireland"),
            new SubOption("il", "อิสราเอล", "Israel"),
            new SubOption("it", "อิตาลี", "Italy"),
            new SubOption("jm", "จาเมกา", "Jamaica"),
            new SubOption("jp", "ญี่ปุ่น", "Japan"),
            new SubOption("jo", "จอร์แดน", "Jordan"),
            new SubOption("kz", "คาซัคสถาน", "Kazakhstan"),
            new SubOption("ke", "เคนยา", "Kenya"),
            new SubOption("ki", "คิริบาส", "Kiribati"),
            new SubOption("kp", "เกาหลีเหนือ", "North Korea"),
            new SubOption("kr", "เกาหลีใต้", "South Korea"),
            new SubOption("kw", "คูเวต", "Kuwait"),
            new SubOption("kg", "คีร์กีซสถาน", "Kyrgyzstan"),
            new SubOption("la", "ลาว", "Laos"),
            new SubOption("lv", "ลัตเวีย", "Latvia"),
            new SubOption("lb", "เลบานอน", "Lebanon"),
            new SubOption("ls", "เลโซโท", "Lesotho"),
            new SubOption("lr", "ไลบีเรีย", "Liberia"),
            new SubOption("ly", "ลิเบีย", "Libya"),
            new SubOption("li", "ลิกเตนสไตน์", "Liechtenstein"),
            new SubOption("lt", "ลิทัวเนีย", "Lithuania"),
            new SubOption("lu", "ลักเซมเบิร์ก", "Luxembourg"),
            new SubOption("mg", "มาดากัสการ์", "Madagascar"),
            new SubOption("mw", "มาลาวี", "Malawi"),
            new SubOption("my", "มาเลเซีย", "Malaysia"),
            new SubOption("mv", "มัลดีฟส์", "Maldives"),
            new SubOption("ml", "มาลี", "Mali"),
            new SubOption("mt", "มอลตา", "Malta"),
            new SubOption("mh", "หมู่เกาะมาร์แชลล์", "Marshall Islands"),
            new SubOption("mr", "มอริเตเนีย", "Mauritania"),
            new SubOption("mu", "มอริเชียส", "Mauritius"),
            new SubOption("mx", "เม็กซิโก", "Mexico"),
            new SubOption("fm", "ไมโครนีเซีย", "Micronesia"),
            new SubOption("md", "มอลโดวา", "Moldova"),
            new SubOption("mc", "โมนาโก", "Monaco"),
            new SubOption("mn", "มองโกเลีย", "Mongolia"),
            new SubOption("me", "มอนเตเนโกร", "Montenegro"),
            new SubOption("ma", "โมร็อกโก", "Morocco"),
            new SubOption("mz", "โมซัมบิก", "Mozambique"),
            new SubOption("mm", "เมียนมา", "Myanmar"),
            new SubOption("na", "นามิเบีย", "Namibia"),
            new SubOption("nr", "นาอูรู", "Nauru"),
            new SubOption("np", "เนปาล", "Nepal"),
            new SubOption("nl", "เนเธอร์แลนด์", "Netherlands"),
            new SubOption("nz", "นิวซีแลนด์", "New Zealand"),
            new SubOption("ni", "นิการากัว", "Nicaragua"),
            new SubOption("ne", "ไนเจอร์", "Niger"),
            new SubOption("ng", "ไนจีเรีย", "Nigeria"),
            new SubOption("mk", "มาซิโดเนียเหนือ", "North Macedonia"),
            new SubOption("no", "นอร์เวย์", "Norway"),
            new SubOption("om", "โอมาน", "Oman"),
            new SubOption("pk", "ปากีสถาน", "Pakistan"),
            new SubOption("pw", "ปาเลา", "Palau"),
            new SubOption("pa", "ปานามา", "Panama"),
            new SubOption("pg", "ปาปัวนิวกินี", "Papua New Guinea"),
            new SubOption("py", "ปารากวัย", "Paraguay"),
            new SubOption("pe", "เปรู", "Peru"),
            new SubOption("ph", "ฟิลิปปินส์", "Philippines"),
            new SubOption("pl", "โปแลนด์", "Poland"),
            new SubOption("pt", "โปรตุเกส", "Portugal"),
            new SubOption("qa", "กาตาร์", "Qatar"),
            new SubOption("ro", "โรมาเนีย", "Romania"),
            new SubOption("ru", "รัสเซีย", "Russia"),
            new SubOption("rw", "รวันดา", "Rwanda"),
            new SubOption("kn", "เซนต์คิตส์และเนวิส", "Saint Kitts and Nevis"),
            new SubOption("lc", "เซนต์ลูเซีย", "Saint Lucia"),
            new SubOption("vc", "เซนต์วินเซนต์และเกรนาดีนส์", "Saint Vincent and the Grenadines"),
            new SubOption("ws", "ซามัว", "Samoa"),
            new SubOption("sm", "ซานมารีโน", "San Marino"),
            new SubOption("st", "เซาตูเมและปรินซิปี", "Sao Tome and Principe"),
            new SubOption("sa", "ซาอุดีอาระเบีย", "Saudi Arabia"),
            new SubOption("sn", "เซเนกัล", "Senegal"),
            new SubOption("rs", "เซอร์เบีย", "Serbia"),
            new SubOption("sc", "เซเชลส์", "Seychelles"),
            new SubOption("sl", "เซียร์ราลีโอน", "Sierra Leone"),
            new SubOption("sg", "สิงคโปร์", "Singapore"),
            new SubOption("sk", "สโลวาเกีย", "Slovakia"),
            new SubOption("si", "สโลวีเนีย", "Slovenia"),
            new SubOption("sb", "หมู่เกาะโซโลมอน", "Solomon Islands"),
            new SubOption("so", "โซมาเลีย", "Somalia"),
            new SubOption("za", "แอฟริกาใต้", "South Africa"),
            new SubOption("ss", "ซูดานใต้", "South Sudan"),
            new SubOption("es", "สเปน", "Spain"),
            new SubOption("lk", "ศรีลังกา", "Sri Lanka"),
            new SubOption("sd", "ซูดาน", "Sudan"),
            new SubOption("sr", "ซูรินาม", "Suriname"),
            new SubOption("se", "สวีเดน", "Sweden"),
            new SubOption("ch", "สวิตเซอร์แลนด์", "Switzerland"),
            new SubOption("sy", "ซีเรีย", "Syria"),
            new SubOption("tj", "ทาจิกิสถาน", "Tajikistan"),
            new SubOption("tz", "แทนซาเนีย", "Tanzania"),
            new SubOption("th", "ไทย", "Thailand"),
            new SubOption("tl", "ติมอร์-เลสเต", "Timor-Leste"),
            new SubOption("tg", "โตโก", "Togo"),
            new SubOption("to", "ตองกา", "Tonga"),
            new SubOption("tt", "ตรินิแดดและโตเบโก", "Trinidad and Tobago"),
            new SubOption("tn", "ตูนิเซีย", "Tunisia"),
            new SubOption("tr", "ตุรกี", "Turkiye"),
            new SubOption("tm", "เติร์กเมนิสถาน", "Turkmenistan"),
            new SubOption("tv", "ตูวาลู", "Tuvalu"),
            new SubOption("ug", "ยูกันดา", "Uganda"),
            new SubOption("ua", "ยูเครน", "Ukraine"),
            new SubOption("ae", "สหรัฐอาหรับเอมิเรตส์", "United Arab Emirates"),
            new SubOption("gb", "สหราชอาณาจักร", "United Kingdom"),
            new SubOption("us", "สหรัฐอเมริกา", "United States"),
            new SubOption("uy", "อุรุกวัย", "Uruguay"),
            new SubOption("uz", "อุซเบกิสถาน", "Uzbekistan"),
            new SubOption("vu", "วานูอาตู", "Vanuatu"),
            new SubOption("ve", "เวเนซุเอลา", "Venezuela"),
            new SubOption("vn", "เวียดนาม", "Vietnam"),
            new SubOption("ye", "เยเมน", "Yemen"),
            new SubOption("zm", "แซมเบีย", "Zambia"),
            new SubOption("zw", "ซิมบับเว", "Zimbabwe"),
        };

        public static readonly SubOption[] MusicGenres =
        {
            new SubOption("pop", "ป๊อป", "Pop"),
            new SubOption("rock", "ร็อก", "Rock"),
            new SubOption("indie", "อินดี้", "Indie"),
            new SubOption("hiphop", "ฮิปฮอป / แร็ป", "Hip-Hop / Rap"),
            new SubOption("kpop", "เคป๊อป", "K-Pop"),
            new SubOption("tpop", "ทีป๊อป", "T-Pop"),
            new SubOption("jpop", "เจป๊อป / อนิซอง", "J-Pop / Anisong"),
            new SubOption("rnb", "อาร์แอนด์บี", "R&B"),
            new SubOption("jazz", "แจ๊ส", "Jazz"),
            new SubOption("classical", "คลาสสิก", "Classical"),
            new SubOption("lukthung", "ลูกทุ่ง / หมอลำ", "Luk Thung"),
            new SubOption("edm", "อีดีเอ็ม / อิเล็กทรอนิกส์", "EDM / Electronic"),
            new SubOption("lofi", "โลไฟ", "Lo-Fi"),
            new SubOption("metal", "เมทัล", "Metal"),
        };

        public static readonly SubOption[] GameGenres =
        {
            new SubOption("moba", "MOBA ตีป้อม", "MOBA"),
            new SubOption("fps", "FPS ยิงปืน", "FPS Shooter"),
            new SubOption("rpg", "RPG สวมบทบาท", "RPG"),
            new SubOption("sandbox", "Sandbox สร้างโลก", "Sandbox"),
            new SubOption("cozy", "Cozy ทำฟาร์มชิล ๆ", "Cozy Sim"),
            new SubOption("horror", "สยองขวัญเอาตัวรอด", "Survival Horror"),
            new SubOption("strategy", "วางแผนกลยุทธ์", "Strategy"),
            new SubOption("rhythm", "ดนตรีจับจังหวะ", "Rhythm"),
            new SubOption("sports_g", "กีฬาและแข่งรถ", "Sports & Racing"),
            new SubOption("gacha", "กาชาสะสมตัวละคร", "Gacha Action"),
            new SubOption("puzzle", "พัซเซิลไขปริศนา", "Puzzle"),
            new SubOption("board", "บอร์ดเกมและการ์ด", "Board & Card"),
        };

        public static readonly SubOption[] MovieGenres =
        {
            new SubOption("action", "แอ็กชันผจญภัย", "Action Adventure"),
            new SubOption("scifi", "ไซไฟอนาคต", "Sci-Fi"),
            new SubOption("horror_m", "สยองขวัญ", "Horror"),
            new SubOption("mystery", "สืบสวนหักมุม", "Mystery Thriller"),
            new SubOption("romcom", "โรแมนติกคอเมดี", "Rom-Com"),
            new SubOption("drama", "ดราม่าชีวิต", "Drama"),
            new SubOption("anime_m", "อนิเมะญี่ปุ่น", "Anime"),
            new SubOption("fantasy", "แฟนตาซีเวทมนตร์", "Fantasy"),
            new SubOption("doc", "สารคดีและประวัติศาสตร์", "Documentary"),
            new SubOption("comedy", "ตลกเบาสมอง", "Comedy"),
        };

        public static readonly SubOption[] UniFaculties =
        {
            new SubOption("medicine", "แพทยศาสตร์", "Medicine"),
            new SubOption("engineering", "วิศวกรรมศาสตร์", "Engineering"),
            new SubOption("law_fac", "นิติศาสตร์", "Law"),
            new SubOption("comm_arts", "นิเทศศาสตร์", "Communication Arts"),
            new SubOption("arts_fac", "อักษรศาสตร์ / มนุษยศาสตร์", "Liberal Arts"),
            new SubOption("business", "บริหารธุรกิจ / บัญชี", "Business & Accounting"),
            new SubOption("arch", "สถาปัตยกรรมศาสตร์", "Architecture"),
            new SubOption("science_fac", "วิทยาศาสตร์", "Science"),
            new SubOption("pol_sci", "รัฐศาสตร์", "Political Science"),
            new SubOption("econ_fac", "เศรษฐศาสตร์", "Economics"),
            new SubOption("edu_fac", "ครุศาสตร์ / ศึกษาศาสตร์", "Education"),
            new SubOption("it_fac", "วิทยาการคอมพิวเตอร์ / IT", "Computer Science & IT"),
            new SubOption("psych_fac", "จิตวิทยา", "Psychology"),
            new SubOption("fine_arts", "ศิลปกรรมศาสตร์", "Fine & Applied Arts"),
        };

        public static readonly SubOption[] HistoricalEras =
        {
            new SubOption("ancient", "ยุคโบราณและอารยธรรมลุ่มน้ำ", "Ancient Civilizations"),
            new SubOption("ayutthaya", "ยุคอยุธยาและรัตนโกสินทร์ตอนต้น", "Ayutthaya & Early Rattanakosin"),
            new SubOption("renaissance", "ยุคฟื้นฟูศิลปวิทยา", "Renaissance"),
            new SubOption("industrial", "ยุคปฏิวัติอุตสาหกรรม", "Industrial Revolution"),
            new SubOption("cold_war", "ยุคสงครามเย็นและอวกาศ", "Cold War & Space Race"),
            new SubOption("y90s", "ยุค 90 และ Y2K", "90s & Y2K Era"),
            new SubOption("future", "โลกอนาคตอีก 100 ปี", "100 Years in the Future"),
        };

        public static readonly string[] ZodiacIds =
        {
            "aries", "taurus", "gemini", "cancer", "leo", "virgo",
            "libra", "scorpio", "sagittarius", "capricorn", "aquarius", "pisces",
        };

        public static readonly string[] MbtiIds =
        {
            "INTJ", "INTP", "ENTJ", "ENTP", "INFJ", "INFP", "ENFJ", "ENFP",
            "ISTJ", "ISFJ", "ESTJ", "ESFJ", "ISTP", "ISFP", "ESTP", "ESFP",
        };

        public static List<(string id, string label)> SubOptionsFor(string subKind)
        {
            var list = new List<(string, string)>();
            switch (subKind)
            {
                case "country":
                    foreach (var c in Countries) list.Add((c.Id, c.Label));
                    break;
                case "province":
                    foreach (var p in CreationCatalog.Provinces) list.Add((p.id, Loc.Get("cc.prov." + p.id)));
                    break;
                case "subject":
                    foreach (var s in GameCatalog.Subjects) list.Add((s, Loc.Get("game.subject." + s)));
                    break;
                case "activity":
                    foreach (var a in CreationCatalog.Activities) list.Add((a, Loc.Get("cc.activity." + a)));
                    break;
                case "job":
                    foreach (var j in CreationCatalog.Jobs) list.Add((j.id, Loc.Get("cc.job." + j.id)));
                    break;
                case "mbti":
                    foreach (var m in MbtiIds) list.Add((m, m));
                    break;
                case "religion":
                    foreach (var r in CreationCatalog.MainReligions) list.Add((r, Loc.Get("cc.rel." + r)));
                    foreach (var r in CreationCatalog.OtherReligions) list.Add((r, Loc.Get("cc.rel." + r)));
                    break;
                case "group":
                    foreach (var g in CreationCatalog.Groups) list.Add((g, Loc.Get("cc.group." + g)));
                    break;
                case "zodiac":
                    foreach (var z in ZodiacIds) list.Add((z, Loc.Get("cc.zodiac." + z)));
                    break;
                case "music_genre":
                    foreach (var x in MusicGenres) list.Add((x.Id, x.Label));
                    break;
                case "game_genre":
                    foreach (var x in GameGenres) list.Add((x.Id, x.Label));
                    break;
                case "movie_genre":
                    foreach (var x in MovieGenres) list.Add((x.Id, x.Label));
                    break;
                case "faculty":
                    foreach (var x in UniFaculties) list.Add((x.Id, x.Label));
                    break;
                case "issue":
                    foreach (var i in CreationCatalog.Issues) list.Add((i, Loc.Get("cc.issue." + i)));
                    break;
                case "era":
                    foreach (var x in HistoricalEras) list.Add((x.Id, x.Label));
                    break;
            }
            return list;
        }

        public static string SubOptionLabel(string subKind, string subId)
        {
            if (string.IsNullOrEmpty(subId)) return "";
            var opts = SubOptionsFor(subKind);
            for (int i = 0; i < opts.Count; i++)
                if (opts[i].id == subId) return opts[i].label;
            return subId;
        }

        // ================= กิจกรรมในโรงเรียน (20 เกม) และนอกโรงเรียน (12 กิจกรรม) =================
        public sealed class ActivityDef
        {
            public readonly string Id;
            public readonly string Emoji;
            public readonly bool IsOutOfSchool;
            public readonly int EnergyCost;
            public readonly int MoneyCost;
            public readonly int MinClose;
            public readonly int CloseGain;
            public readonly int TrustGain;
            public readonly int RespectGain;
            public readonly int HappyGain;
            public readonly int PainHeal;
            public readonly bool HighStakes;
            public readonly string[] FavGroups;
            public readonly string[] FavTraits;

            public ActivityDef(string id, string emoji, bool isOut, int energy, int money, int minClose,
                int close, int trust, int respect, int happy, int painHeal, bool highStakes, string[] groups, params string[] traits)
            {
                Id = id; Emoji = emoji; IsOutOfSchool = isOut; EnergyCost = energy; MoneyCost = money; MinClose = minClose;
                CloseGain = close; TrustGain = trust; RespectGain = respect; HappyGain = happy; PainHeal = painHeal;
                HighStakes = highStakes; FavGroups = groups ?? Array.Empty<string>(); FavTraits = traits ?? Array.Empty<string>();
            }
        }

        // 20 เกมยอดนิยมในโรงเรียน
        public static readonly ActivityDef[] InSchoolActivities =
        {
            new ActivityDef("rubber_jump", "🤸", false, 7, 0, 5, 6, 3, 2, 5, 4, false, G_Jock, "sporty", "cheerful", "hyper"),
            new ActivityDef("rps_flick", "✌️", false, 4, 0, 0, 5, 2, 1, 4, 2, false, G_Troll, "funny", "easygoing"),
            new ActivityDef("monopoly_board", "🎲", false, 8, 0, 10, 7, 3, 3, 5, 3, true, G_Ord, "planner", "competitive", "sly"),
            new ActivityDef("uno_cards", "🃏", false, 6, 0, 5, 7, 3, 2, 6, 4, true, G_All, "funny", "sociable", "competitive"),
            new ActivityDef("werewolf", "🐺", false, 8, 0, 12, 8, 4, 4, 6, 3, true, G_Social, "quick_witted", "observant", "sly"),
            new ActivityDef("buddy_game", "💌", false, 5, 10, 10, 8, 6, 3, 5, 6, false, G_Art, "kind", "considerate", "secret_keeper"),
            new ActivityDef("checkers", "🏁", false, 6, 0, 0, 5, 3, 4, 4, 2, false, G_Nerd, "calm", "planner", "patient"),
            new ActivityDef("thai_chess", "♟️", false, 7, 0, 5, 6, 3, 6, 4, 2, false, G_Nerd, "theorist", "serious", "meticulous"),
            new ActivityDef("crossword", "🔤", false, 6, 0, 0, 5, 3, 5, 4, 2, false, G_Nerd, "nerd", "bookworm", "good_memory"),
            new ActivityDef("charades", "🎭", false, 6, 0, 5, 7, 3, 2, 6, 5, false, G_Art, "expressive", "funny", "sociable"),
            new ActivityDef("staring_contest", "👀", false, 4, 0, 0, 5, 2, 1, 5, 3, false, G_Troll, "funny", "calm"),
            new ActivityDef("pen_battle", "🖊️", false, 4, 0, 0, 5, 2, 2, 4, 2, false, G_Troll, "hands_on", "competitive"),
            new ActivityDef("paper_plane", "✈️", false, 5, 0, 0, 5, 2, 2, 5, 3, false, G_Art, "hands_on", "curious", "easygoing"),
            new ActivityDef("plastic_ball", "⚽", false, 9, 0, 5, 7, 4, 3, 6, 5, false, G_Jock, "sporty", "team_player", "hyper"),
            new ActivityDef("lunch_hoops", "🏀", false, 9, 0, 5, 7, 4, 4, 6, 5, false, G_Jock, "sporty", "team_player", "confident"),
            new ActivityDef("badminton", "🏸", false, 8, 0, 5, 7, 4, 3, 6, 5, false, G_Jock, "sporty", "health_nut"),
            new ActivityDef("marble_pingpong", "🏓", false, 7, 0, 5, 6, 3, 3, 5, 4, false, G_Jock, "quick_witted", "sporty"),
            new ActivityDef("tag_freeze", "🏃", false, 9, 0, 5, 7, 3, 2, 6, 4, false, G_Jock, "hyper", "cheerful", "sporty"),
            new ActivityDef("hide_seek", "🙈", false, 7, 0, 8, 7, 4, 2, 6, 4, false, G_Troll, "sly", "brave", "curious"),
            new ActivityDef("hum_song", "🎵", false, 5, 0, 0, 6, 4, 2, 5, 6, false, G_Art, "music_lover", "cheerful", "listener"),
        };

        // 12 กิจกรรมนอกโรงเรียน / นอกเวลา (สรุปผลหลังกดเทิร์นต่อไป)
        public static readonly ActivityDef[] OutSchoolActivities =
        {
            new ActivityDef("online_casual", "🎮", true, 8, 0, 12, 8, 5, 3, 7, 6, false, G_Troll, "gamer", "homebody", "easygoing"),
            new ActivityDef("online_ranked", "🏆", true, 10, 0, 18, 10, 5, 5, 7, 3, true, G_Troll, "gamer", "competitive", "team_player"),
            new ActivityDef("watch_movie", "🎬", true, 10, 120, 22, 11, 6, 4, 9, 8, false, G_Art, "series_addict", "artsy", "calm"),
            new ActivityDef("boba_cafe", "🥤", true, 8, 65, 15, 9, 7, 3, 8, 9, false, G_Ord, "foodie", "talkative", "listener"),
            new ActivityDef("mall_walk", "🛍️", true, 9, 40, 15, 8, 5, 3, 7, 5, false, G_Ord, "fashionista", "sociable", "big_spender"),
            new ActivityDef("karaoke", "🎤", true, 10, 90, 20, 10, 6, 3, 10, 12, false, G_Art, "music_lover", "expressive", "cheerful"),
            new ActivityDef("night_market", "🍢", true, 9, 70, 18, 10, 6, 3, 9, 7, false, G_All, "foodie", "traveler", "easygoing"),
            new ActivityDef("boardgame_cafe", "🧩", true, 10, 85, 20, 10, 6, 5, 8, 5, true, G_Nerd, "planner", "quick_witted", "gamer"),
            new ActivityDef("band_jam", "🎸", true, 11, 100, 20, 11, 7, 6, 9, 9, false, G_Art, "music_lover", "team_player", "artsy"),
            new ActivityDef("sport_court", "🏟️", true, 12, 60, 18, 10, 6, 5, 8, 8, false, G_Jock, "sporty", "health_nut", "team_player"),
            new ActivityDef("library_chill", "📖", true, 8, 0, 12, 8, 6, 6, 5, 6, false, G_Nerd, "bookworm", "nerd", "calm", "quiet"),
            new ActivityDef("park_walk", "🌳", true, 7, 0, 15, 9, 8, 4, 7, 14, false, G_Art, "nature_lover", "listener", "calm", "kind"),
        };

        public static ActivityDef FindActivity(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < InSchoolActivities.Length; i++)
                if (InSchoolActivities[i].Id == id) return InSchoolActivities[i];
            for (int i = 0; i < OutSchoolActivities.Length; i++)
                if (OutSchoolActivities[i].Id == id) return OutSchoolActivities[i];
            return null;
        }

        // ================= ข้อเสนอค่าตอบแทนการติว 5 แบบ =================
        public sealed class TutorOfferDef
        {
            public readonly string Id;
            public readonly int MoneyCost;
            public readonly int CloseBonus;
            public readonly int TrustBonus;
            public readonly int MasteryBonus;
            public readonly int AcceptBonus;

            public TutorOfferDef(string id, int money, int close, int trust, int mastery, int accept)
            {
                Id = id; MoneyCost = money; CloseBonus = close; TrustBonus = trust; MasteryBonus = mastery; AcceptBonus = accept;
            }
        }

        public static readonly TutorOfferDef[] TutorOffers =
        {
            new TutorOfferDef("none", 0, 3, 2, 0, 0),
            new TutorOfferDef("snack", 25, 4, 3, 1, 22),
            new TutorOfferDef("meal", 60, 6, 4, 2, 38),
            new TutorOfferDef("cash_fee", 120, 1, 1, 3, 52),
            new TutorOfferDef("favor_iou", 0, 3, 4, 1, 20),
        };

        public static TutorOfferDef FindTutorOffer(string id)
        {
            for (int i = 0; i < TutorOffers.Length; i++)
                if (TutorOffers[i].Id == id) return TutorOffers[i];
            return TutorOffers[0];
        }

        // ================= 19 แม่แบบเหตุการณ์ที่มี Context จริง (8 Reactive + 3 Mini-Arc + 8 Classroom/Study/Social) =================
        public sealed class SocialEventDef
        {
            public readonly string Id;
            public readonly string Emoji;
            public readonly string Layer;         // reactive · arc · daily
            public readonly bool NeedsTwoFriends;
            public readonly bool NeedsFriend;
            public readonly bool HasSlider;
            public readonly int MinWeek;
            public readonly int MaxWeek;
            public readonly int CooldownTurns;
            public readonly string ArcId;
            public readonly int ArcStage;
            public readonly string[] Choices;

            public SocialEventDef(string id, string emoji, string layer, bool needsFriend, bool needsTwo, bool hasSlider,
                int minWeek, int maxWeek, int cooldownTurns, string arcId, int arcStage, params string[] choices)
            {
                Id = id; Emoji = emoji; Layer = layer; NeedsFriend = needsFriend; NeedsTwoFriends = needsTwo;
                HasSlider = hasSlider; MinWeek = minWeek; MaxWeek = maxWeek; CooldownTurns = cooldownTurns;
                ArcId = arcId ?? ""; ArcStage = arcStage; Choices = choices;
            }
        }

        public static readonly SocialEventDef[] RandomEvents =
        {
            // ----- Layer 1: 8 Reactive & Promise Negotiation Events -----
            new SocialEventDef("react_debt_confront", "💸", "reactive", true, false, false, 1, 20, 9, "", 0, "pay_now", "apologize_delay", "brush_off"),
            new SocialEventDef("react_gossip_confront", "🗣️", "reactive", true, false, false, 1, 20, 9, "", 0, "own_up", "deny_deflect", "double_down"),
            new SocialEventDef("react_friend_drifting", "💭", "reactive", true, false, false, 3, 20, 12, "", 0, "heart_to_heart", "promise_hangout", "say_busy"),
            new SocialEventDef("react_teacher_warning", "📋", "reactive", false, false, false, 2, 19, 14, "", 0, "promise_improve", "accept_detention", "make_excuse"),
            new SocialEventDef("react_parent_pressure", "🏠", "reactive", false, false, false, 3, 19, 15, "", 0, "promise_grades", "accept_cut", "argue_back"),
            new SocialEventDef("react_burnout_checkin", "🌧️", "reactive", true, false, false, 2, 20, 14, "", 0, "open_up", "hang_briefly", "push_away"),
            new SocialEventDef("react_gratitude_return", "🎁", "reactive", true, false, false, 2, 20, 14, "", 0, "share_together", "accept_notes", "say_no_need"),
            new SocialEventDef("react_strict_family_warn", "📚", "reactive", true, false, false, 3, 20, 14, "", 0, "study_together", "prove_self", "get_upset"),
            new SocialEventDef("npc_crisis_reachout", "🆘", "reactive", true, false, false, 2, 20, 14, "", 0, "stand_by_them", "practical_aid", "apologize_busy"),
            new SocialEventDef("clique_invite_player", "🤝", "reactive", true, false, false, 2, 20, 16, "", 0, "join_primary", "join_secondary", "stay_independent"),
            new SocialEventDef("clique_loyalty_test", "🎭", "reactive", true, true, false, 2, 20, 12, "", 0, "choose_p1", "choose_p2", "talk_way_out"),
            new SocialEventDef("clique_war_flashpoint", "🔥", "reactive", true, true, false, 3, 20, 16, "", 0, "back_clique", "mediate_peace", "stay_neutral"),
            new SocialEventDef("clique_leader_coup", "👑", "reactive", true, true, false, 4, 20, 18, "", 0, "back_leader", "back_challenger", "claim_lead"),

            // ----- Layer 2: Multi-Turn Mini-Arc (รอยร้าวในกลุ่มเพื่อนร่วมห้อง 3 ตอน) -----
            new SocialEventDef("arc_clique_split_1", "⚡", "arc", true, true, false, 4, 15, 40, "arc_clique_split", 1, "back_p1", "back_p2", "listen_both"),
            new SocialEventDef("arc_clique_split_2", "⚡", "arc", true, true, false, 4, 17, 40, "arc_clique_split", 2, "host_talk", "side_firm", "stay_out"),
            new SocialEventDef("arc_clique_split_3", "🕊️", "arc", true, true, false, 4, 20, 40, "arc_clique_split", 3, "reconcile_all", "keep_one_close", "walk_away"),

            // ----- Layer 3: 9 Daily / Study-vs-Friend Dilemmas / Classroom Life -----
            new SocialEventDef("secret_overheard", "🤫", "daily", true, false, true, 2, 20, 15, "", 0, "comfort", "quiet_note", "spread"),
            new SocialEventDef("dilemma_night_before_due", "🌙", "daily", true, false, false, 3, 20, 14, "", 0, "comfort_drop_hw", "short_call_study", "focus_work"),
            new SocialEventDef("dilemma_exam_cheat_whisper", "📝", "daily", true, false, false, 6, 20, 16, "", 0, "whisper_answer", "refuse_gently", "ignore_focus"),
            new SocialEventDef("dilemma_cram_vs_sleep", "☕", "daily", true, false, false, 7, 20, 14, "", 0, "cram_all_night", "timed_review", "sleep_early"),
            new SocialEventDef("dilemma_share_summary_notes", "📓", "daily", true, false, false, 4, 20, 14, "", 0, "share_free", "trade_study_group", "keep_private"),
            new SocialEventDef("sol_forgot_pe_kit", "👟", "daily", true, false, false, 1, 20, 15, "", 0, "share_spare", "cover_teacher", "do_own_drill"),
            new SocialEventDef("sol_classroom_duty", "🧹", "daily", true, false, false, 1, 20, 15, "", 0, "stay_help_clean", "split_fair", "slip_out_early"),
            new SocialEventDef("sol_seat_swap_drama", "🪑", "daily", true, false, false, 3, 18, 16, "", 0, "sit_with_friend", "sit_front_study", "keep_random"),
            new SocialEventDef("npc_ask_study_help", "📖", "daily", true, false, false, 2, 20, 14, "", 0, "coach_patiently", "swap_secrets_study", "decline_politely"),

            // ----- Layer 4: Ad-hoc Hostility, Bullying, Karma & Depression Support Events -----
            new SocialEventDef("hos_witness_bully", "⚡", "reactive", true, true, false, 1, 20, 8, "", 0, "defend_victim", "report_bully", "ignore_walk_away", "join_bully"),
            new SocialEventDef("hos_toxic_provoke", "😠", "reactive", true, false, false, 1, 20, 8, "", 0, "roast_back", "report_toxic", "endure_silent"),
            new SocialEventDef("hos_class_boycott", "🚫", "reactive", true, false, false, 2, 20, 10, "", 0, "public_apologize_class", "defy_class", "keep_head_down"),
            new SocialEventDef("hos_karma_revenge", "⚖️", "reactive", true, false, false, 2, 20, 10, "", 0, "own_karma", "counter_scheme", "take_the_hit"),
            new SocialEventDef("hos_depression_support", "🥀", "reactive", false, false, false, 1, 20, 6, "", 0, "open_up_heal", "visit_guidance", "shut_everyone_out"),
        };

        public static SocialEventDef FindEvent(string id)
        {
            for (int i = 0; i < RandomEvents.Length; i++)
                if (RandomEvents[i].Id == id) return RandomEvents[i];
            return DailyStoryCatalog.Find(id)?.Event; // เรื่องประจำวันจากไฟล์ข้อมูล
        }

        public static SocialEventDef FindArcStage(string arcId, int stage)
        {
            for (int i = 0; i < RandomEvents.Length; i++)
                if (RandomEvents[i].ArcId == arcId && RandomEvents[i].ArcStage == stage) return RandomEvents[i];
            return null;
        }
    }
}
