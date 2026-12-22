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
            // ---------- ห้องสมุดกลาง 35 ชิ้น (docs/zone1-rooms.md ส่วนที่ 3.1) ครูผู้ดูแลซ่อมให้ จึงไม่ใช้ช่องทางซ่อมของห้องเรียน ----------
            new RoomItemDef("lib_counter", LibCounter, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemLibCounter, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_scanner", LibCounter, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemLibScanner, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_return_box", LibCounter, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemLibReturnBox, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_reserve_shelf", LibCounter, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_date_stamp", LibCounter, Consumable, 2, 3, 1, Maintenance, LineIconKind.ItemLibDateStamp, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_notice", LibCounter, Upkeep, 2, 2, 1, Maintenance, LineIconKind.ItemNoticeBoard, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_shelf_text", LibShelves, Structural, 5, 2, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_shelf_ref", LibShelves, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_shelf_fiction", LibShelves, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_shelf_comic", LibShelves, Upkeep, 3, 4, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_shelf_skill", LibShelves, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_mag_rack", LibShelves, Consumable, 2, 4, 1, Maintenance, LineIconKind.ItemLibMagRack, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_new_books", LibShelves, Upkeep, 3, 3, 1, Maintenance, LineIconKind.Star, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_book_cart", LibShelves, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemLibBookCart, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_table_big", LibSeats, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemStudentDesk, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_window_seat", LibSeats, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemWindow, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_carrel", LibSeats, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemLibCarrel, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_tutor_room", LibSeats, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemLibTutorRoom, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_sofa", LibSeats, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemLibSofa, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_chairs", LibSeats, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemStudentChair, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_catalog_pc", LibMedia, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemLibCatalogPc, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_pcs", LibMedia, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemLibPcs, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_printer", LibMedia, Structural, 3, 3, 1, Maintenance, LineIconKind.ItemLibPrinter, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_headphones", LibMedia, Consumable, 2, 3, 1, Maintenance, LineIconKind.ItemLibHeadphones, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_outlets", LibMedia, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemPowerOutlet, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_ac", LibAir, Structural, 5, 2, 1, Maintenance, LineIconKind.ItemAc, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_fans", LibAir, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemFan, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_lights", LibAir, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemCeilingLight, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_lamps", LibAir, Consumable, 2, 2, 1, Maintenance, LineIconKind.ItemLibLamp, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_curtains", LibAir, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemCurtain, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_door", LibEntrance, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemDoor, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_shoe_rack", LibEntrance, Structural, 2, 2, 1, Maintenance, LineIconKind.ItemShoeRack, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_lockers", LibEntrance, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemLibLockers, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_floor", LibEntrance, Upkeep, 4, 4, 1, Maintenance, LineIconKind.ItemFloor, place: PlaceCatalog.PlaceLibrary),
            new RoomItemDef("lib_trash", LibEntrance, Consumable, 2, 5, 1, Maintenance, LineIconKind.ItemTrashBin, place: PlaceCatalog.PlaceLibrary),
        };

        static readonly Dictionary<string, RoomItemDef> ById = new Dictionary<string, RoomItemDef>();
        static RoomItemCatalog()
        {
            foreach (var def in All) ById.Add(def.Id, def);
        }
        public static RoomItemDef Get(string id) => ById[id];
    }
}
