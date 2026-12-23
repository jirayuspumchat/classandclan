using System;

namespace ClassAndClan.Game
{
    /// <summary>อาการเจ็บป่วยของผู้เล่น เป็นได้ทีละอย่าง · เทิร์นเก็บเป็น turn + 1 (0 = ไม่มี)</summary>
    [Serializable]
    public class AilmentState
    {
        public string id = "";                 // sprain · stomach · wound · cold
        public string sourcePlace = "";
        public int healTurn;                   // หายเองเมื่อถึงเทิร์นนี้
        public int immuneTurn;                 // ไม่เป็นอะไรอีกจนถึงเทิร์นนี้
    }

    /// <summary>
    /// อาการเจ็บป่วย 4 อย่าง (docs/zone2-3-rooms.md ส่วนที่ 3.4) เกิดจากโซนที่โทรมจริง และเตือนก่อนเสมอ
    /// ข้อเท้าพลิก: แรงน้อยลงและเล่นกีฬาไม่ได้ · ท้องเสีย: สมาธิน้อยลงและอาหารไม่ช่วยสุขภาพ · แผล: หงุดหงิดทุกวัน · หวัด: แรงกับสมาธิน้อยลง
    /// ไปห้องพยาบาลหายทันที หรือรอ 3 เทิร์นหายเอง
    /// </summary>
    public static class AilmentSystem
    {
        public const string Sprain = "sprain", Stomach = "stomach", Wound = "wound", Cold = "cold";
        public static readonly string[] All = { Sprain, Stomach, Wound, Cold };
        public const int HealTurns = 3, ImmuneTurns = 6, ImmuneTurnsGood = 9;
        public const int RiskPercent = 15, ColdPercent = 10, ColdFatigue = 85;

        public static AilmentState Get(GameState s) => s?.places == null ? null : s.places.ailment ??= new AilmentState();
        public static string Active(GameState s) => s?.places?.ailment?.id ?? "";
        public static bool Has(GameState s, string id = null) => Active(s) is { Length: > 0 } now && (id == null || now == id);
        /// <summary>อีกกี่วันเรียนถึงหายเอง</summary>
        public static int TurnsLeft(GameState s) => Has(s) ? Math.Max(1, s.places.ailment.healTurn - 1 - s.clock.Turn) : 0;

        public static int EnergyPenalty(GameState s) => Has(s, Sprain) ? 3 : Has(s, Cold) ? 2 : 0;
        public static int StudyPenalty(GameState s) => Has(s, Stomach) ? 2 : Has(s, Cold) ? 1 : 0;

        public static bool Immune(GameState s) => (s?.places?.ailment?.immuneTurn ?? 0) > s.clock.Turn + 1;

        /// <summary>ลุ้นว่าจะเจ็บป่วยไหม คืน true เมื่อเป็นจริง · โดนแล้วแรงของวันนี้ลดทันที</summary>
        public static bool Risk(GameState s, string id, string placeId, int percent = RiskPercent, int salt = 0)
        {
            if (!CommonRoomSystem.NewRoomsOpen) return false;
            var st = Get(s);
            if (st == null || s.player == null || Has(s) || Immune(s)) return false;
            var rng = new Random(unchecked(s.seed * 31 + s.clock.Turn * 6151 + id.Length * 389 + placeId.Length * 97 + salt * 7717));
            if (rng.Next(100) >= percent) return false;
            Catch(s, id, placeId);
            return true;
        }

        public static void Catch(GameState s, string id, string placeId)
        {
            if (!CommonRoomSystem.NewRoomsOpen) return;
            var st = Get(s);
            if (st == null || Has(s)) return;
            st.id = id;
            st.sourcePlace = placeId ?? "";
            st.healTurn = s.clock.Turn + 1 + HealTurns;
            var p = s.player;
            p.energyMax = Math.Max(GameCatalog.MinEnergyMax, p.energyMax - EnergyPenalty(s));
            p.energy = Math.Min(Math.Max(0, p.energy - EnergyPenalty(s)), p.energyMax);
            if (StudyPenalty(s) > 0) StudyPlan.RefreshStudyEnergy(s);
            if (id == Wound) TurnEngine.AddHappiness(p, -1);
            TurnEngine.AddFeed(s, "MedicalCross", "game.ail.feed." + id);
        }

        /// <summary>รักษาหาย · ยาครบห้องพยาบาลดีมีภูมิอยู่นานกว่า · slow = ยาขาด หายวันถัดไป</summary>
        public static void Cure(GameState s, bool goodMeds, bool slow = false)
        {
            var st = Get(s);
            if (st == null || !Has(s)) return;
            st.immuneTurn = s.clock.Turn + 1 + (goodMeds ? ImmuneTurnsGood : ImmuneTurns);
            if (slow) { st.healTurn = s.clock.Turn + 2; return; }
            int energy = EnergyPenalty(s);
            Clear(st);
            s.player.energyMax += energy;
            StudyPlan.RefreshStudyEnergy(s);
        }

        /// <summary>หายเร็วขึ้น 1 เทิร์น (เช่น ดื่มเกลือแร่ตอนท้องเสีย)</summary>
        public static bool Hasten(GameState s)
        {
            if (!Has(s) || TurnsLeft(s) <= 1) return false;
            s.places.ailment.healTurn--;
            return true;
        }

        static void Clear(AilmentState st) { st.id = ""; st.sourcePlace = ""; st.healTurn = 0; }

        /// <summary>ขึ้นเทิร์นใหม่ ก่อนคิดพลังงานของวัน: หายเอง เจ็บแผล และเป็นหวัดเมื่อเหนื่อยเกินไป</summary>
        internal static void OnTurn(GameState s)
        {
            if (s?.player == null || s.clock == null) return;
            if (Has(s))
            {
                var st = s.places.ailment;
                if (s.clock.Turn + 1 >= st.healTurn)
                {
                    Clear(st);
                    if (!Immune(s)) st.immuneTurn = s.clock.Turn + 1 + ImmuneTurns;
                    TurnEngine.AddFeed(s, "Check", "game.ail.feed.healed");
                }
                else if (st.id == Wound) TurnEngine.AddHappiness(s.player, -1, GameCatalog.PassiveHapDrainFloor);
            }
            else if (s.player.fatigue >= ColdFatigue) Risk(s, Cold, "tired", ColdPercent);
        }
    }
}
