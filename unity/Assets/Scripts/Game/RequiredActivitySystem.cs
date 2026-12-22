using System.Collections.Generic;

namespace ClassAndClan.Game
{
    /// <summary>
    /// กิจกรรมภาคบังคับบนหน้าแรก: ผู้เล่นต้องทำให้เสร็จก่อนจึงกด "ต่อไป" ได้
    /// คำนวณจากสถานะเกมสดทุกครั้ง ไม่เก็บอะไรเพิ่มในเซฟ · เพิ่มกิจกรรมใหม่ = เพิ่มเงื่อนไขใน Pending และหน้าตาการ์ดใน GameScreen
    /// บังคับที่ปุ่มบนหน้าจอเท่านั้น TurnEngine.Advance ยังเดินวันได้ตามเดิม
    /// </summary>
    public static class RequiredActivitySystem
    {
        /// <summary>เลือกชุมนุมประจำปี (รวมการตอบว่าจะอยู่ชุมนุมเดิมต่อ)</summary>
        public const string Club = "club";

        /// <summary>กิจกรรมที่ยังค้างอยู่ตอนนี้ เรียงตามลำดับที่แสดงบนหน้าแรก</summary>
        public static List<string> Pending(GameState state)
        {
            var list = new List<string>();
            if (state?.player == null || state.clock == null) return list;
            if (state.player.ended || (state.study != null && state.study.graduated)) return list;

            // เริ่มปีการศึกษาใหม่ทุกครั้งจะยังไม่ได้ยืนยันชุมนุมของปีนั้น จึงขึ้นตั้งแต่วันจันทร์แรกของสัปดาห์แรก
            // ถ้าเลื่อนชั้นช้าเพราะต้องแก้งานค้าง จะขึ้นในวันที่เลื่อนชั้นจริงแทน
            if (ClubSystem.NeedsRegistrationNow(state)) list.Add(Club);
            return list;
        }
    }
}
