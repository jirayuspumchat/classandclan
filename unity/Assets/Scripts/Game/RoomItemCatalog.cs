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
            // ---------- ศูนย์แล็บวิทย์-คอม 36 ชิ้น (docs/zone1-rooms.md ส่วนที่ 4.1) · ครูผู้ดูแลซ่อมให้ ----------
            new RoomItemDef("lab_benches", LabBench, Structural, 5, 1, 1, Maintenance, LineIconKind.ItemLabBench, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_stools", LabBench, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemStudentChair, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_sinks", LabBench, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemLabSink, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_burners", LabBench, Consumable, 3, 3, 1, Maintenance, LineIconKind.ItemLabBurner, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_board", LabBench, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemBoard, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_demo_bench", LabBench, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemTeacherDesk, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_chem_cabinet", LabChem, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemLabChemCabinet, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_reagents", LabChem, Consumable, 4, 3, 1, Maintenance, LineIconKind.Flask, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_indicators", LabChem, Consumable, 2, 3, 1, Maintenance, LineIconKind.ItemLabIndicator, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_glassware", LabChem, Consumable, 4, 3, 1, Maintenance, LineIconKind.ItemLabGlassware, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_specimens", LabChem, Upkeep, 3, 2, 1, Maintenance, LineIconKind.ItemLabSpecimen, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_tool_drawers", LabChem, Upkeep, 2, 2, 1, Maintenance, LineIconKind.ItemDeskDrawer, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_microscopes", LabTools, Structural, 5, 1, 1, Maintenance, LineIconKind.ItemLabMicroscope, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_scales", LabTools, Structural, 3, 2, 1, Maintenance, LineIconKind.Scale, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_meters", LabTools, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemLabMeter, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_thermometers", LabTools, Consumable, 2, 2, 1, Maintenance, LineIconKind.ItemLabThermometer, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_circuit_kits", LabTools, Consumable, 4, 3, 1, Maintenance, LineIconKind.ItemLabCircuit, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_telescope", LabTools, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemLabTelescope, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_pcs", LabMake, Structural, 5, 2, 1, Maintenance, LineIconKind.ItemLibPcs, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_network", LabMake, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemLabRouter, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_printer3d", LabMake, Structural, 4, 3, 1, Maintenance, LineIconKind.ItemLabPrinter3d, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_robot_kits", LabMake, Consumable, 3, 3, 1, Maintenance, LineIconKind.ItemLabRobot, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_projector", LabMake, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemAvDisplay, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_headsets", LabMake, Consumable, 3, 3, 1, Maintenance, LineIconKind.ItemLibHeadphones, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_project_shelf", LabMake, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemBookshelf, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_goggles", LabSafety, Consumable, 4, 4, 1, Maintenance, LineIconKind.ItemLabGoggles, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_coats", LabSafety, Upkeep, 2, 3, 1, Maintenance, LineIconKind.ItemLabCoat, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_eyewash", LabSafety, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemLabEyewash, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_extinguisher", LabSafety, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemLabExtinguisher, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_first_aid", LabSafety, Consumable, 3, 2, 1, Maintenance, LineIconKind.ItemFirstAid, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_rules", LabSafety, Upkeep, 2, 2, 1, Maintenance, LineIconKind.ItemDutyChart, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_hood", LabSystems, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemLabHood, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_ac", LabSystems, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemAc, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_lights", LabSystems, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemCeilingLight, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_breaker", LabSystems, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemBreakerPanel, place: PlaceCatalog.PlaceLab),
            new RoomItemDef("lab_waste", LabSystems, Consumable, 3, 5, 1, Maintenance, LineIconKind.ItemRecycleBin, place: PlaceCatalog.PlaceLab),
            // ---------- ห้องพักครูและฝ่ายวิชาการ 34 ชิ้น (docs/zone1-rooms.md ส่วนที่ 5.1) · ครูผู้ดูแลซ่อมให้ ----------
            new RoomItemDef("tr_desks", TrDesks, Structural, 5, 1, 1, Maintenance, LineIconKind.ItemTeacherDesk, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_chairs", TrDesks, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemTeacherChair, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_homework_piles", TrDesks, Upkeep, 3, 4, 1, Maintenance, LineIconKind.ItemHomeworkTray, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_dividers", TrDesks, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemTrDivider, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_visitor_stools", TrDesks, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemStudentChair, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_counter", TrCounter, Structural, 4, 1, 1, Maintenance, LineIconKind.ItemTrCounter, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_form_rack", TrCounter, Consumable, 3, 4, 1, Maintenance, LineIconKind.ItemTrFormRack, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_queue", TrCounter, Structural, 2, 2, 1, Maintenance, LineIconKind.ItemTrQueue, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_stamp", TrCounter, Consumable, 3, 3, 1, Maintenance, LineIconKind.ItemTrStamp, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_grade_pc", TrCounter, Structural, 5, 2, 1, Maintenance, LineIconKind.ItemTrGradePc, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_records", TrCounter, Structural, 4, 1, 1, Maintenance, LineIconKind.Folder, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_exam_safe", TrCounter, Structural, 4, 0, 1, Maintenance, LineIconKind.Lock, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_copier", TrOffice, Structural, 4, 3, 1, Maintenance, LineIconKind.ItemTrCopier, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_printer", TrOffice, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemLibPrinter, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_paper", TrOffice, Consumable, 3, 5, 1, Maintenance, LineIconKind.ItemTrPaper, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_stationery", TrOffice, Consumable, 2, 4, 1, Maintenance, LineIconKind.Pencil, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_shredder", TrOffice, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemTrShredder, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_file_cabinets", TrOffice, Structural, 3, 1, 1, Maintenance, LineIconKind.Folder, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_schedule", TrOffice, Upkeep, 3, 2, 1, Maintenance, LineIconKind.Calendar, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_kettle", TrLounge, Consumable, 3, 5, 1, Maintenance, LineIconKind.ItemTrKettle, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_fridge", TrLounge, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemTrFridge, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_microwave", TrLounge, Structural, 2, 2, 1, Maintenance, LineIconKind.ItemTrMicrowave, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_sofa", TrLounge, Structural, 3, 1, 1, Maintenance, LineIconKind.ItemLibSofa, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_snacks", TrLounge, Consumable, 2, 5, 1, Maintenance, LineIconKind.ItemTrSnacks, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_plants", TrLounge, Upkeep, 1, 3, 1, Maintenance, LineIconKind.ItemPlant, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_bench", TrWaiting, Structural, 3, 1, 1, Maintenance, LineIconKind.Seat, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_visit_book", TrWaiting, Upkeep, 3, 2, 1, Maintenance, LineIconKind.Book, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_duty_board", TrWaiting, Upkeep, 2, 2, 1, Maintenance, LineIconKind.ItemDutyChart, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_suggestion", TrWaiting, Upkeep, 2, 1, 1, Maintenance, LineIconKind.ItemTrSuggestion, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_ac", TrSystems, Structural, 4, 2, 1, Maintenance, LineIconKind.ItemAc, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_lights", TrSystems, Structural, 3, 2, 1, Maintenance, LineIconKind.ItemCeilingLight, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_door", TrSystems, Structural, 2, 1, 1, Maintenance, LineIconKind.ItemDoor, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_floor", TrSystems, Upkeep, 3, 4, 1, Maintenance, LineIconKind.ItemFloor, place: PlaceCatalog.PlaceTeachersRoom),
            new RoomItemDef("tr_trash", TrSystems, Consumable, 2, 5, 1, Maintenance, LineIconKind.ItemTrashBin, place: PlaceCatalog.PlaceTeachersRoom),
        };

        static readonly Dictionary<string, RoomItemDef> ById = new Dictionary<string, RoomItemDef>();
        static RoomItemCatalog()
        {
            foreach (var def in All) ById.Add(def.Id, def);
        }
        public static RoomItemDef Get(string id) => ById[id];
    }
}
