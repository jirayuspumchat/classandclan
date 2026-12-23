using System;
using System.Collections.Generic;
using static ClassAndClan.Game.RoomSubZone;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ค่าประจำห้องส่วนกลางหนึ่งห้อง (docs/zone2-3-rooms.md ส่วนที่ 3.1): งบต่อสัปดาห์ ของสึกเร็วแค่ไหน ใครดูแล มีโซนย่อยอะไรบ้าง
    /// เพิ่มห้องใหม่ = เพิ่มแถวในตารางนี้กับของใน RoomItemCatalog
    /// </summary>
    public sealed class CommonRoomProfile
    {
        public string PlaceId;
        /// <summary>งบดูแลห้องต่อสัปดาห์ก่อนคิดงบโรงเรียน · ของสึกเร็วกว่าห้องเรียนร้อยละเท่าไร</summary>
        public int WeeklyBudget, ExtraWear;
        /// <summary>ครูผู้ดูแล: ตำแหน่ง (Role) หรือครูวิชา (Subject) คนที่ Nth ที่ไม่ได้เป็นครูประจำชั้น</summary>
        public string Role = "", Subject = "";
        public int Nth;
        public RoomSubZone[] Zones;
        /// <summary>โซนที่บอกว่าของพังจากการแกล้งง่ายขึ้นไหม และโซนที่ครูผู้ดูแลซ่อมก่อนทุกอย่างเมื่อต้องดูแลด่วน</summary>
        public RoomSubZone Entrance;
        public RoomSubZone? RepairFirst;
        /// <summary>ของที่เป็นฉากของเหตุการณ์สด: คนเครียดนั่งพัก เถียงเรื่องอากาศ นั่งทำงานอยู่ · null = ห้องนี้ไม่มีเรื่องแบบนั้น</summary>
        public string[] Rest, Air, Work;
        public bool HasTraces => Rest != null || Air != null || Work != null;
    }

    public static class CommonRoomProfiles
    {
        public static readonly CommonRoomProfile[] All =
        {
            // ---------- โซน 1 อาคารเรียนและวิชาการ ----------
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceLibrary, WeeklyBudget = 240, ExtraWear = 20, Subject = "thai", Entrance = LibEntrance,
                Zones = new[] { LibCounter, LibShelves, LibSeats, LibMedia, LibAir, LibEntrance },
                Rest = new[] { "lib_sofa", "lib_window_seat" }, Air = new[] { "lib_ac", "lib_fans" }, Work = new[] { "lib_table_big", "lib_printer" },
            },
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceLab, WeeklyBudget = 220, ExtraWear = 20, Subject = "science", Entrance = LabSafety, RepairFirst = LabSafety,
                Zones = new[] { LabBench, LabChem, LabTools, LabMake, LabSafety, LabSystems },
                Rest = new[] { "lab_stools", "lab_benches" }, Air = new[] { "lab_ac", "lab_ac" }, Work = new[] { "lab_pcs", "lab_board" },
            },
            new CommonRoomProfile   // ไม่มีนักเรียนอยู่ประจำ จึงไม่มีเหตุการณ์สด
            {
                PlaceId = PlaceCatalog.PlaceTeachersRoom, WeeklyBudget = 200, ExtraWear = 20, Role = "deputy_academic", Entrance = TrWaiting,
                Zones = new[] { TrDesks, TrCounter, TrOffice, TrLounge, TrWaiting, TrSystems },
            },
            // ---------- โซน 2 ชีวิตประจำวันและสวัสดิการ ----------
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceCafeteria, WeeklyBudget = 270, ExtraWear = 30, Role = "cafeteria", Entrance = CafTables, RepairFirst = CafWash,
                Zones = new[] { CafStalls, CafDrinks, CafCounter, CafTables, CafWash, CafAir },
                Rest = new[] { "caf_table_corner", "caf_benches" }, Air = new[] { "caf_big_fans", "caf_exhaust" }, Work = new[] { "caf_table_garden", "caf_table_long" },
            },
            new CommonRoomProfile   // คนแวะมาซื้อแล้วไป จึงไม่มีเหตุการณ์สด
            {
                PlaceId = PlaceCatalog.PlaceCoop, WeeklyBudget = 210, ExtraWear = 15, Role = "finance", Entrance = CoopCounter,
                Zones = new[] { CoopCounter, CoopStationery, CoopUniform, CoopSnacks, CoopGifts, CoopStock },
            },
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceInfirmary, WeeklyBudget = 220, ExtraWear = 15, Subject = "health", Entrance = InfCalm, RepairFirst = InfMeds,
                Zones = new[] { InfDesk, InfBeds, InfMeds, InfCare, InfCalm, InfAir },
                Rest = new[] { "inf_wait_sofa", "inf_beds_boy" }, Air = new[] { "inf_ac", "inf_purifier" },
            },
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceToilets, WeeklyBudget = 280, ExtraWear = 35, Role = "facilities", Entrance = ToiWalls, RepairFirst = ToiPlumbing,
                Zones = new[] { ToiSinks, ToiStalls, ToiWalls, ToiPlumbing, ToiAir, ToiEntry },
                Rest = new[] { "toi_sinks", "toi_back_corner" },
            },
            // ---------- โซน 3 กิจกรรม กีฬา และเวทีกลาง ----------
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceSports, WeeklyBudget = 260, ExtraWear = 25, Subject = "health", Nth = 1, Entrance = SpoLocker, RepairFirst = SpoField,
                Zones = new[] { SpoField, SpoGym, SpoGear, SpoFit, SpoStands, SpoLocker },
                Rest = new[] { "spo_bleachers", "spo_lockers" }, Air = new[] { "spo_gym_fans", "spo_cooler" },
            },
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceClubZone, WeeklyBudget = 220, ExtraWear = 20, Role = "deputy_general", Entrance = ClbHall,
                Zones = new[] { ClbHall, ClbMusic, ClbArt, ClbMind, ClbStorage, ClbLounge },
                Rest = new[] { "clb_corridor_bench", "clb_floor" }, Work = new[] { "clb_group_tables", "clb_draft_tables" },
            },
            new CommonRoomProfile
            {
                PlaceId = PlaceCatalog.PlaceAuditorium, WeeklyBudget = 230, ExtraWear = 10, Subject = "arts", Entrance = AudFoyer, RepairFirst = AudBooth,
                Zones = new[] { AudStage, AudBooth, AudSeats, AudBackstage, AudFoyer, AudAir },
                Rest = new[] { "aud_main_seats", "aud_vip_row" }, Air = new[] { "aud_chiller_ac", "aud_air_ducts" },
            },
        };

        static readonly Dictionary<string, CommonRoomProfile> ById = Index();
        static Dictionary<string, CommonRoomProfile> Index()
        {
            var map = new Dictionary<string, CommonRoomProfile>(StringComparer.Ordinal);
            foreach (var p in All) map.Add(p.PlaceId, p);
            return map;
        }

        /// <summary>ค่าประจำห้อง · null = ไม่ใช่ห้องส่วนกลาง (เช่น ห้องเรียน)</summary>
        public static CommonRoomProfile Of(string placeId)
            => placeId != null && ById.TryGetValue(placeId, out var p) ? p : null;
    }
}
