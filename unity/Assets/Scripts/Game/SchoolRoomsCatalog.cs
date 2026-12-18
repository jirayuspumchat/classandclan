using System.Collections.Generic;
using System.Linq;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// นิสัยห้องเรียน คิดจากนักเรียนในห้อง (SchoolRoomsSystem.VibeOf) แล้วมีผลกับของในห้อง
    /// Target = สภาพห้องตอนเริ่มขยับจากค่ากลางของโรงเรียน · Mischief = โอกาสพังจากการใช้ผิด/แกล้งต่อสัปดาห์ที่เพิ่มขึ้น
    /// WearCut = ร้อยละที่ของสึกน้อยลงเพราะคนในห้องช่วยกันดูแล (ติดลบ = สึกเร็วขึ้น) · Care = แรงดูแลห้องของคนในห้อง
    /// Fund = เงินกองกลางที่เก็บได้เพิ่มต่อสัปดาห์ · TierBonus = ของหลักเกรดสูงขึ้น
    /// Good/Weak = โซนที่ห้องนี้ดูแลดีหรือปล่อยปละ (null = ไม่มี) · Decor = ของประจำห้องที่มักมี
    /// </summary>
    public sealed class RoomVibeDef
    {
        public readonly string Id;
        public readonly LineIconKind Icon;
        public readonly int Target, Mischief, WearCut, Care, Fund, TierBonus;
        public readonly RoomSubZone? Good, Weak;
        public readonly string[] Decor;

        public RoomVibeDef(string id, LineIconKind icon, int target, int mischief, int wearCut, int care, int fund, int tierBonus,
            RoomSubZone? good, RoomSubZone? weak, params string[] decor)
        {
            Id = id; Icon = icon; Target = target; Mischief = mischief; WearCut = wearCut; Care = care; Fund = fund;
            TierBonus = tierBonus; Good = good; Weak = weak; Decor = decor;
        }
    }

    /// <summary>
    /// ของประจำห้องเฉพาะตัว ผู้เล่นใช้ได้เทิร์นละครั้งต่อชิ้น ทั้งในห้องตัวเองและห้องคนอื่น
    /// Energy = พลังงานที่ใช้ · Happiness Fatigue Popularity Conduct = ผลกับผู้เล่น (ของชำรุดได้ผลครึ่งเดียว)
    /// Attitude = ท่าทีของห้องนั้นต่อผู้เล่นเมื่อมาใช้ของห้องเขา (ดูแลของ = ชอบ หยิบขนม = ไม่ค่อยชอบ)
    /// Care = ผู้เล่นใช้แล้วของชิ้นนี้ดีขึ้น (รดน้ำต้นไม้) · Program = ของที่มีเฉพาะห้องโครงการ (ep stem)
    /// </summary>
    public sealed class RoomDecorDef
    {
        public readonly string Id;
        public readonly LineIconKind Icon;
        public readonly int Energy, Happiness, Fatigue, Popularity, Conduct, Attitude, Care;
        public readonly string Program;

        public RoomDecorDef(string id, LineIconKind icon, int energy, int happiness, int fatigue, int popularity, int conduct,
            int attitude, int care = 0, string program = "")
        {
            Id = id; Icon = icon; Energy = energy; Happiness = happiness; Fatigue = fatigue; Popularity = popularity;
            Conduct = conduct; Attitude = attitude; Care = care; Program = program;
        }
    }

    public static class SchoolRoomsCatalog
    {
        public static readonly IReadOnlyList<RoomVibeDef> Vibes = new[]
        {
            new RoomVibeDef("studious", LineIconKind.Book, 6, -3, 10, 25, 0, 0, RoomSubZone.Wall, RoomSubZone.Entrance,
                "book_corner", "exam_countdown", "star_board", "plant_corner"),
            new RoomVibeDef("sporty", LineIconKind.Trophy, -2, 3, -10, 15, 0, 0, RoomSubZone.Cleaning, RoomSubZone.Seating,
                "trophy_shelf", "cheer_banner", "snack_corner", "photo_board"),
            new RoomVibeDef("artsy", LineIconKind.Palette, 2, 0, 0, 15, 0, 0, RoomSubZone.Wall, RoomSubZone.Front,
                "art_wall", "music_corner", "plant_corner", "photo_board"),
            new RoomVibeDef("rowdy", LineIconKind.Megaphone, -9, 6, -15, 5, -5, 0, null, RoomSubZone.Seating,
                "game_corner", "karaoke_set", "snack_corner", "cheer_banner"),
            new RoomVibeDef("wealthy", LineIconKind.Coin, 4, 0, 0, 10, 30, 1, RoomSubZone.Utilities, RoomSubZone.Cleaning,
                "fish_tank", "karaoke_set", "game_corner", "photo_board"),
            new RoomVibeDef("civic", LineIconKind.Heart, 8, -4, 20, 30, 0, 0, RoomSubZone.Cleaning, null,
                "kindness_box", "plant_corner", "star_board", "fish_tank"),
            new RoomVibeDef("chill", LineIconKind.Smile, 0, 0, 0, 15, 0, 0, RoomSubZone.Shared, RoomSubZone.Wall,
                "snack_corner", "photo_board", "game_corner", "plant_corner"),
        };

        public static readonly IReadOnlyList<RoomDecorDef> Decor = new[]
        {
            new RoomDecorDef("fish_tank", LineIconKind.Fish, 0, 2, -2, 0, 0, 0),
            new RoomDecorDef("trophy_shelf", LineIconKind.Trophy, 0, 2, 0, 0, 0, 1),
            new RoomDecorDef("cheer_banner", LineIconKind.Megaphone, 1, 2, 1, 1, 0, 1),
            new RoomDecorDef("book_corner", LineIconKind.Book, 1, 1, -1, 0, 1, 0),
            new RoomDecorDef("exam_countdown", LineIconKind.Calendar, 0, 0, 0, 0, 1, 0),
            new RoomDecorDef("star_board", LineIconKind.Star, 0, 1, 0, 0, 1, 0),
            new RoomDecorDef("art_wall", LineIconKind.Palette, 1, 3, 1, 0, 0, 2, care: 6),
            new RoomDecorDef("music_corner", LineIconKind.MusicNote, 1, 3, -1, 0, 0, 0),
            new RoomDecorDef("plant_corner", LineIconKind.Sprout, 1, 1, -1, 0, 1, 2, care: 12),
            new RoomDecorDef("kindness_box", LineIconKind.Heart, 0, 2, 0, 0, 1, 2),
            new RoomDecorDef("game_corner", LineIconKind.Gamepad, 1, 3, -1, 0, 0, 0),
            new RoomDecorDef("karaoke_set", LineIconKind.Mic, 1, 3, 1, 1, 0, 0),
            new RoomDecorDef("snack_corner", LineIconKind.Utensils, 0, 2, -1, 0, 0, -1),
            new RoomDecorDef("photo_board", LineIconKind.Smile, 0, 1, 0, 0, 0, 0),
            new RoomDecorDef("world_map", LineIconKind.Globe, 0, 1, -1, 0, 0, 0, program: "ep"),
            new RoomDecorDef("mini_lab", LineIconKind.Flask, 1, 2, 1, 0, 0, 0, program: "stem"),
        };

        static readonly Dictionary<string, RoomVibeDef> VibeById = Vibes.ToDictionary(v => v.Id);
        static readonly Dictionary<string, RoomDecorDef> DecorById = Decor.ToDictionary(d => d.Id);

        /// <summary>นิสัยห้องตาม id · ไม่รู้จัก = ห้องสบาย ๆ</summary>
        public static RoomVibeDef Vibe(string id) => id != null && VibeById.TryGetValue(id, out var v) ? v : VibeById["chill"];
        public static RoomDecorDef DecorOf(string id) => id != null && DecorById.TryGetValue(id, out var d) ? d : null;
    }
}
