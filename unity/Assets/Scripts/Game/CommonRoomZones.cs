using System;

namespace ClassAndClan.Game
{
    /// <summary>
    /// โซนย่อยของแต่ละห้อง (docs/zone1-rooms.md ส่วนที่ 2.4) หน้าจอวนเฉพาะโซนของห้องที่เปิด
    /// ห้องส่วนกลางใช้คะแนนโซนสูตรเดียวกับห้องเรียน แต่ผลเกิดเฉพาะตอนใช้ห้องนั้น ไม่หักค่าผู้เล่นรายวัน
    /// </summary>
    public static class CommonRoomZones
    {
        static readonly RoomSubZone[] Classroom =
        {
            RoomSubZone.Front, RoomSubZone.Seating, RoomSubZone.Wall, RoomSubZone.Utilities,
            RoomSubZone.Entrance, RoomSubZone.Cleaning, RoomSubZone.Shared,
        };
        static readonly RoomSubZone[] Library =
        {
            RoomSubZone.LibCounter, RoomSubZone.LibShelves, RoomSubZone.LibSeats,
            RoomSubZone.LibMedia, RoomSubZone.LibAir, RoomSubZone.LibEntrance,
        };

        public static RoomSubZone[] Of(string placeId)
            => placeId == PlaceCatalog.PlaceLibrary ? Library : Classroom;

        public static string PlaceOf(RoomSubZone zone)
            => Array.IndexOf(Library, zone) >= 0 ? PlaceCatalog.PlaceLibrary : PlaceCatalog.PlaceClassroom;

        /// <summary>โซนทางเข้าของห้อง ใช้ดูว่าของพังจากการแกล้งง่ายขึ้นไหม</summary>
        public static RoomSubZone EntranceOf(string placeId)
            => placeId == PlaceCatalog.PlaceLibrary ? RoomSubZone.LibEntrance : RoomSubZone.Entrance;
    }
}
