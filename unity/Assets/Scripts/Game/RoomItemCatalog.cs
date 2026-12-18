using System.Collections.Generic;
using ClassAndClan.UI;
using static ClassAndClan.Game.RoomSubZone;
using static ClassAndClan.Game.ItemDecayKind;
using static ClassAndClan.Game.ItemRepairChannel;

namespace ClassAndClan.Game
{
    /// <summary>
    /// แม่แบบสิ่งของหนึ่งช่อง ใช้ร่วมกันทั้ง 90 ห้อง (docs/classroom-items.md ส่วนที่ 2)
    /// ห้องแต่ละห้องสร้างของจริงจากแม่แบบนี้ด้วย seed ของเกมกับเลขห้อง จึงได้ห้องเดิมทุกครั้งที่สร้างใหม่
    /// </summary>
    public sealed class RoomItemDef
    {
        public readonly string Id, PlaceId;
        public readonly RoomSubZone SubZone;
        public readonly ItemDecayKind DecayKind;
        public readonly ItemRepairChannel RepairChannel;
        public readonly ItemUnitKind Units;
        public readonly LineIconKind Icon;
        public readonly int Weight, WeeklyDecay, FaultBelow, MaxTier, DutyEnergyCost, ClassFundCost;
        public readonly bool SupportsGradeRange;
        /// <summary>การดูแลเฉพาะของชิ้นนี้ที่ไม่ได้มาจากช่องทางซ่อม เช่น ถังรีไซเคิลเอาขวดไปขาย · null = ตามช่องทางซ่อม</summary>
        public readonly RoomAction? Special;

        public RoomItemDef(string id, RoomSubZone zone, ItemDecayKind decay, int weight, int weekly,
            int tiers, ItemRepairChannel channel, LineIconKind icon, int fault = 30,
            string place = "classroom", bool gradeRange = true,
            ItemUnitKind units = ItemUnitKind.Single, RoomAction? special = null)
        {
            Id = id;
            PlaceId = place;
            SubZone = zone;
            DecayKind = decay;
            Weight = weight;
            WeeklyDecay = weekly;
            MaxTier = tiers;
            RepairChannel = channel;
            Icon = icon;
            FaultBelow = fault;
            SupportsGradeRange = gradeRange;
            Units = units;
            Special = special;
            DutyEnergyCost = weight >= 4 ? 3 : 2;
            ClassFundCost = 10 + weight * 5;
        }
    }

    public static class RoomItemCatalog
    {
        const ItemUnitKind PerSeat = ItemUnitKind.PerSeat;

        public static readonly IReadOnlyList<RoomItemDef> All = new RoomItemDef[]
        {
            new RoomItemDef("board", Front, Structural, 5, 1, 3, CouncilBudget, LineIconKind.ItemBoard),
            new RoomItemDef("chalk_markers", Front, Consumable, 3, 5, 2, ClassDuty, LineIconKind.ItemChalk),
            new RoomItemDef("board_eraser", Front, Consumable, 2, 3, 1, ClassDuty, LineIconKind.ItemBoardEraser),
            new RoomItemDef("geometry_set", Front, Structural, 1, 1, 1, ClassDuty, LineIconKind.ItemGeometrySet),
            new RoomItemDef("teacher_desk", Front, Structural, 2, 1, 2, Maintenance, LineIconKind.ItemTeacherDesk),
            new RoomItemDef("teacher_chair", Front, Structural, 2, 1, 2, Maintenance, LineIconKind.ItemTeacherChair),
            new RoomItemDef("room_shrine", Front, Upkeep, 1, 2, 1, ClassDuty, LineIconKind.ItemShrine),
            new RoomItemDef("av_display", Front, Structural, 4, 1, 3, CouncilBudget, LineIconKind.ItemAvDisplay),
            new RoomItemDef("audio_mic", Front, Structural, 3, 3, 3, Maintenance, LineIconKind.ItemAudioMic),
            new RoomItemDef("student_desks", Seating, Structural, 5, 1, 3, ClassDuty, LineIconKind.ItemStudentDesk, units: PerSeat),
            new RoomItemDef("student_chairs", Seating, Structural, 5, 1, 3, Maintenance, LineIconKind.ItemStudentChair, units: PerSeat),
            new RoomItemDef("desk_drawers", Seating, Upkeep, 2, 2, 1, ClassDuty, LineIconKind.ItemDeskDrawer),
            new RoomItemDef("room_floor", Seating, Upkeep, 4, 4, 2, ClassDuty, LineIconKind.ItemFloor),
            new RoomItemDef("power_outlets", Seating, Structural, 2, 1, 2, Maintenance, LineIconKind.ItemPowerOutlet),
            new RoomItemDef("notice_board", Wall, Upkeep, 2, 2, 1, ClassDuty, LineIconKind.ItemNoticeBoard),
            new RoomItemDef("duty_chart", Wall, Upkeep, 2, 2, 1, ClassDuty, LineIconKind.ItemDutyChart),
            new RoomItemDef("class_roster", Wall, Upkeep, 1, 1, 1, ClassDuty, LineIconKind.ItemClassRoster),
            new RoomItemDef("wall_clock", Wall, Consumable, 2, 2, 1, ClassDuty, LineIconKind.ItemWallClock, 25),
            new RoomItemDef("bookshelf", Wall, Structural, 3, 1, 2, Maintenance, LineIconKind.ItemBookshelf),
            new RoomItemDef("homework_tray", Wall, Structural, 2, 2, 1, ClassDuty, LineIconKind.ItemHomeworkTray),
            new RoomItemDef("ac_unit", Utilities, Structural, 5, 2, 3, CouncilBudget, LineIconKind.ItemAc, 40),
            new RoomItemDef("ceiling_fans", Utilities, Structural, 4, 2, 2, Maintenance, LineIconKind.ItemFan),
            new RoomItemDef("ceiling_lights", Utilities, Structural, 4, 2, 2, Maintenance, LineIconKind.ItemCeilingLight),
            new RoomItemDef("breaker_panel", Utilities, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemBreakerPanel),
            new RoomItemDef("windows", Utilities, Structural, 3, 1, 2, Maintenance, LineIconKind.ItemWindow),
            new RoomItemDef("curtains", Utilities, Structural, 2, 1, 2, CouncilBudget, LineIconKind.ItemCurtain),
            new RoomItemDef("door_lock", Entrance, Structural, 3, 1, 2, Maintenance, LineIconKind.ItemDoor),
            new RoomItemDef("shoe_rack", Entrance, Structural, 2, 2, 1, Maintenance, LineIconKind.ItemShoeRack),
            new RoomItemDef("pa_speaker", Entrance, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemPaSpeaker),
            new RoomItemDef("doormat", Entrance, Upkeep, 1, 3, 1, ClassDuty, LineIconKind.ItemDoormat),
            new RoomItemDef("brooms", Cleaning, Consumable, 3, 4, 1, ClassDuty, LineIconKind.ItemBroom),
            new RoomItemDef("dustpan", Cleaning, Consumable, 2, 3, 1, ClassDuty, LineIconKind.ItemDustpan),
            new RoomItemDef("floor_mop", Cleaning, Consumable, 2, 4, 1, ClassDuty, LineIconKind.ItemMop),
            new RoomItemDef("bucket_rag", Cleaning, Consumable, 2, 3, 1, ClassDuty, LineIconKind.ItemBucket),
            new RoomItemDef("trash_bin", Cleaning, Consumable, 3, 5, 1, ClassDuty, LineIconKind.ItemTrashBin),
            new RoomItemDef("recycle_bin", Cleaning, Upkeep, 2, 2, 1, ClassDuty, LineIconKind.ItemRecycleBin, special: RoomAction.Recycle),
            new RoomItemDef("hygiene_kit", Shared, Consumable, 2, 4, 1, ClassDuty, LineIconKind.ItemHygieneKit),
            new RoomItemDef("first_aid_box", Shared, Consumable, 2, 2, 1, ClassDuty, LineIconKind.ItemFirstAid),
            new RoomItemDef("window_plants", Shared, Upkeep, 1, 3, 1, ClassDuty, LineIconKind.ItemPlant, 35),
            new RoomItemDef("class_fund_box", Shared, Upkeep, 2, 1, 1, ClassDuty, LineIconKind.ItemFundBox, special: RoomAction.Donate),
        };

        static readonly Dictionary<string, RoomItemDef> ById = new Dictionary<string, RoomItemDef>();
        static RoomItemCatalog()
        {
            foreach (var def in All) ById.Add(def.Id, def);
        }
        public static RoomItemDef Get(string id) => ById[id];
    }
}
