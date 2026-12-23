using System;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>ช่วงเวลาว่างในหนึ่งวัน · None = เรื่องแวะทำ ไม่กินช่วงเวลา</summary>
    public enum DaySlot { None, Lunch, After }

    /// <summary>วันนี้ใช้พักเที่ยงกับหลังเลิกเรียนไปกับอะไร · เทิร์นเก็บเป็น turn + 1 (0 = ยังไม่เคย)</summary>
    [Serializable]
    public class DaySlotState
    {
        public int lunchTurn, afterTurn;
        public string lunchAct = "", afterAct = "";
    }

    /// <summary>
    /// กติกาพักเที่ยง 1 อย่างและหลังเลิกเรียน 1 อย่างต่อวัน (docs/zone2-3-rooms.md ส่วนที่ 3.2)
    /// ใช้เฉพาะเรื่องใหญ่ในห้องโซน 2 กับโซน 3 เรื่องเล็กอย่างซื้อของหรือล้างหน้าไม่นับ
    /// </summary>
    public static class DaySlotSystem
    {
        public const string WhyLunch = "game.slot.why.lunch", WhyAfter = "game.slot.why.after";

        public static DaySlotState Get(GameState s) => s?.places == null ? null : s.places.slots ??= new DaySlotState();

        /// <summary>สิ่งที่ใช้ช่วงเวลานี้ไปแล้ววันนี้ · null = ยังว่าง</summary>
        public static string UsedBy(GameState s, DaySlot slot)
        {
            var st = Get(s);
            if (st == null || slot == DaySlot.None || s.clock == null) return null;
            int turn = slot == DaySlot.Lunch ? st.lunchTurn : st.afterTurn;
            return turn == s.clock.Turn + 1 ? (slot == DaySlot.Lunch ? st.lunchAct : st.afterAct) : null;
        }

        /// <summary>เหตุผลที่ช่วงเวลานี้ไม่ว่างเป็นคีย์ข้อความ · null = ว่าง</summary>
        public static string Blocker(GameState s, DaySlot slot)
            => UsedBy(s, slot) == null ? null : slot == DaySlot.Lunch ? WhyLunch : WhyAfter;

        public static void Use(GameState s, DaySlot slot, string act)
        {
            var st = Get(s);
            if (st == null || slot == DaySlot.None) return;
            if (slot == DaySlot.Lunch) { st.lunchTurn = s.clock.Turn + 1; st.lunchAct = act; }
            else { st.afterTurn = s.clock.Turn + 1; st.afterAct = act; }
        }

        /// <summary>ข้อความเหตุผล: ช่วงเวลาที่ไม่ว่างบอกด้วยว่าใช้ไปกับอะไร เช่น "พักเที่ยงวันนี้คุณอยู่ที่สนามแล้ว"</summary>
        public static string WhyText(GameState s, string key)
        {
            if (key == null) return null;
            if (key != WhyLunch && key != WhyAfter) return Loc.Get(key);
            return Loc.Format(key, ActText(UsedBy(s, key == WhyLunch ? DaySlot.Lunch : DaySlot.After)));
        }

        public static string ActText(string act) => string.IsNullOrEmpty(act) ? "" : Loc.Get("game.slot.act." + act);
    }
}
