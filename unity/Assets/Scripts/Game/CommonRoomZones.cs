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
        public static RoomSubZone[] Of(string placeId)
            => CommonRoomProfiles.Of(placeId)?.Zones ?? Classroom;

        public static string PlaceOf(RoomSubZone zone)
        {
            foreach (var p in CommonRoomProfiles.All)
                if (Array.IndexOf(p.Zones, zone) >= 0) return p.PlaceId;
            return PlaceCatalog.PlaceClassroom;
        }

        /// <summary>โซนที่บอกว่าของพังจากการแกล้งง่ายขึ้นไหม: ทางเข้าของห้อง หรือโซนที่กำหนดไว้ใน CommonRoomProfiles</summary>
        public static RoomSubZone EntranceOf(string placeId) => CommonRoomProfiles.Of(placeId)?.Entrance ?? RoomSubZone.Entrance;
    }
}
