using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>ค่าที่ของหลักในห้องกระทบ (docs/classroom-items.md ส่วนที่ 5)</summary>
    public enum RoomEffectKind { Mastery, ClassScore, Happiness, Fatigue }

    public sealed class RoomEffectDef
    {
        public readonly string ItemId, FeedIcon;
        public readonly RoomEffectKind Kind;
        /// <summary>ผลต่อระดับ: ชำรุด = 1 เท่า พังแล้ว = 2 เท่า</summary>
        public readonly int PerLevel;
        /// <summary>ของรายคน: นับเฉพาะชิ้นของผู้เล่น (โต๊ะของคุณ เก้าอี้ของคุณ)</summary>
        public readonly bool MineOnly;
        public readonly LineIconKind Icon;

        public RoomEffectDef(string item, RoomEffectKind kind, int perLevel, LineIconKind icon, string feedIcon, bool mineOnly = false)
        {
            ItemId = item;
            Kind = kind;
            PerLevel = perLevel;
            Icon = icon;
            FeedIcon = feedIcon;
            MineOnly = mineOnly;
        }
    }

    /// <summary>
    /// ของหลักมีผลจริงกับผู้เล่น (💡 รอผู้ออกแบบยืนยันตัวเลข)
    /// ไม่มีผลจนกว่าช่องจะขึ้นสีเตือน · ต้องดูแลด่วน = ผล 1 เท่า · พังแล้ว (ต่ำกว่า 15) = 2 เท่า
    /// แยกไฟล์จากแม่แบบเพื่อให้ตารางผลแก้ได้ที่เดียว
    /// </summary>
    public static class RoomItemEffects
    {
        public const int BrokenBelow = 15;

        public static readonly IReadOnlyList<RoomEffectDef> All = new[]
        {
            // กระดานอ่านไม่ออก: ความเข้าใจที่ได้ในคาบลดลงทุกวิชาที่ตั้งใจเรียนหรือเรียนปกติ
            new RoomEffectDef("board", RoomEffectKind.Mastery, 1, LineIconKind.Book, "BookWarn"),
            // แอร์ไม่เย็น ห้องร้อน: ความสุขลดลงทุกวันที่มาเรียน
            new RoomEffectDef("ac_unit", RoomEffectKind.Happiness, 1, LineIconKind.Smile, "FaceWarn"),
            // พัดลมหมุนช้า ห้องอบ: ความเหนื่อยล้าเพิ่มทุกวันที่มาเรียน
            new RoomEffectDef("ceiling_fans", RoomEffectKind.Fatigue, 3, LineIconKind.Moon, "Moon"),
            // โต๊ะของคุณโยก จดไม่ถนัด: คะแนนเข้าเรียนในคาบ (หน่วย ×10) ได้น้อยลงทุกวิชาที่เรียน
            new RoomEffectDef("student_desks", RoomEffectKind.ClassScore, 1, LineIconKind.ExamPaper, "BookWarn", mineOnly: true),
            // เก้าอี้ของคุณโยก นั่งปวดหลัง: ความเหนื่อยล้าเพิ่มทุกวันที่มาเรียน
            new RoomEffectDef("student_chairs", RoomEffectKind.Fatigue, 2, LineIconKind.Moon, "Seat", mineOnly: true),
        };

        public static RoomEffectDef Of(string itemId) => All.FirstOrDefault(e => e.ItemId == itemId);

        /// <summary>ระดับผลจากสภาพ: 0 = ไม่มีผล · 1 = ต้องดูแลด่วน · 2 = พังแล้ว</summary>
        public static int Level(RoomItemDef d, int condition)
            => condition < BrokenBelow ? 2 : RoomItemSystem.NeedsCare(d, condition) ? 1 : 0;

        /// <summary>ชิ้นย่อยของผู้เล่นในของรายคน · -1 = ไม่มี</summary>
        public static int MyUnit(GameState s, RoomItemRuntime x)
        {
            if (!RoomItemSystem.HasUnits(x) || s?.player == null) return -1;
            int me = s.player.studentId;
            return x.units.FindIndex(u => u.studentId == me);
        }

        /// <summary>ชิ้นนี้ (หรือชิ้นย่อยนี้) มีผลกับผู้เล่นไหม · ของรายคนมีผลเฉพาะชิ้นของผู้เล่น</summary>
        public static bool Affects(GameState s, RoomItemRuntime x, int unit)
        {
            var e = Of(x.id);
            if (e == null) return false;
            if (!e.MineOnly || !RoomItemSystem.HasUnits(x)) return true;
            int mine = MyUnit(s, x);
            return unit < 0 ? mine >= 0 : unit == mine;
        }

        /// <summary>สภาพที่ใช้คิดผล: ของรายคนใช้ชิ้นของผู้เล่น ถ้าไม่มีที่นั่งก็ไม่มีผล</summary>
        static int EffectiveCondition(GameState s, RoomItemRuntime x, RoomEffectDef e)
        {
            if (!e.MineOnly || !RoomItemSystem.HasUnits(x)) return x.condition;
            int mine = MyUnit(s, x);
            return mine >= 0 ? x.units[mine].condition : 100;
        }

        public static int LevelOf(GameState s, RoomEffectDef e)
        {
            var x = RoomItemSystem.Item(s, e.ItemId, PlaceCatalog.PlaceClassroom);
            return x == null ? 0 : Level(RoomItemSystem.DefOf(x), EffectiveCondition(s, x, e));
        }

        /// <summary>ผลรวมของค่าหนึ่งตอนนี้ เป็นจำนวนบวกเสมอ (ผู้เรียกเป็นคนลบหรือบวกเอง)</summary>
        public static int Total(GameState s, RoomEffectKind kind)
        {
            if (s?.world == null) return 0;
            int sum = 0;
            foreach (var e in All)
                if (e.Kind == kind) sum += LevelOf(s, e) * e.PerLevel;
            return sum;
        }

        /// <summary>
        /// ขึ้นข่าวในเรื่องราวเมื่อของหลักแย่ลงถึงระดับที่มีผล (ไม่ขึ้นซ้ำทุกวัน)
        /// เรียกหลังของสึกวันจันทร์ · ซ่อมแล้วระดับที่จำไว้ลดตาม จึงเตือนใหม่ได้ถ้าพังอีก
        /// </summary>
        public static void Notify(GameState s)
        {
            foreach (var e in All)
            {
                var x = RoomItemSystem.Item(s, e.ItemId, PlaceCatalog.PlaceClassroom);
                if (x == null) continue;
                int level = LevelOf(s, e);
                if (level > x.effectLevelSeen)
                    TurnEngine.AddFeed(s, e.FeedIcon, "game.room.effect.feed." + e.ItemId);
                x.effectLevelSeen = level;
            }
        }

        /// <summary>หลังดูแลแล้ว ลดระดับที่จำไว้ลงเงียบๆ ถ้าของดีขึ้น</summary>
        public static void Settle(GameState s, RoomItemRuntime x)
        {
            var e = Of(x.id);
            if (e == null) return;
            x.effectLevelSeen = Math.Min(x.effectLevelSeen, LevelOf(s, e));
        }
    }
}
