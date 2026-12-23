using System;
using System.Collections.Generic;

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
        static readonly Dictionary<string, RoomSubZone[]> Common = new Dictionary<string, RoomSubZone[]>
        {
            [PlaceCatalog.PlaceLibrary] = new[]
            {
                RoomSubZone.LibCounter, RoomSubZone.LibShelves, RoomSubZone.LibSeats,
                RoomSubZone.LibMedia, RoomSubZone.LibAir, RoomSubZone.LibEntrance,
            },
            [PlaceCatalog.PlaceLab] = new[]
            {
                RoomSubZone.LabBench, RoomSubZone.LabChem, RoomSubZone.LabTools,
                RoomSubZone.LabMake, RoomSubZone.LabSafety, RoomSubZone.LabSystems,
            },
            [PlaceCatalog.PlaceTeachersRoom] = new[]
            {
                RoomSubZone.TrDesks, RoomSubZone.TrCounter, RoomSubZone.TrOffice,
                RoomSubZone.TrLounge, RoomSubZone.TrWaiting, RoomSubZone.TrSystems,
            },
        };

        public static RoomSubZone[] Of(string placeId)
            => placeId != null && Common.TryGetValue(placeId, out var zones) ? zones : Classroom;

        public static string PlaceOf(RoomSubZone zone)
        {
            foreach (var kv in Common)
                if (Array.IndexOf(kv.Value, zone) >= 0) return kv.Key;
            return PlaceCatalog.PlaceClassroom;
        }

        /// <summary>โซนที่บอกว่าของพังจากการแกล้งง่ายขึ้นไหม: ทางเข้าของห้อง · แล็บใช้โซนความปลอดภัย ห้องพักครูใช้พื้นที่รอพบครู</summary>
        public static RoomSubZone EntranceOf(string placeId)
            => placeId == PlaceCatalog.PlaceLibrary ? RoomSubZone.LibEntrance
            : placeId == PlaceCatalog.PlaceLab ? RoomSubZone.LabSafety
            : placeId == PlaceCatalog.PlaceTeachersRoom ? RoomSubZone.TrWaiting : RoomSubZone.Entrance;
    }
}
