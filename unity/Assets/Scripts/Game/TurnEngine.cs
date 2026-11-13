using System;
using System.Linq;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    /// <summary>
    /// เดินเกมไปเทิร์นถัดไป (จันทร์ → พุธ → ศุกร์ → จันทร์สัปดาห์ถัดไป)
    /// ตอนนี้มีแค่ของพื้นฐาน: พลังงานรายเทิร์น ค่าขนมรายสัปดาห์ ปฏิทิน อาคารเสื่อม และพรรครับเด็ก ม.1
    /// ยังไม่มีเหตุการณ์ เรื่องรอคำตอบ และกิจกรรมที่ใช้พลังงาน
    /// </summary>
    public static class TurnEngine
    {
        /// <summary>พลังงานสูงสุดของเทิร์นวันนั้น รวมผลของนิสัยขี้เซาและไฮเปอร์ (B-player #8)</summary>
        public static int EnergyMax(CharacterData c, int day)
        {
            int max = GameCatalog.EnergyByDay[day];
            if (c?.traits != null)
            {
                if (c.traits.Contains("sleepyhead")) max += GameCatalog.SleepyEnergy;
                if (c.traits.Contains("hyper")) max += GameCatalog.HyperEnergy;
            }
            return Math.Max(0, max);
        }

        /// <summary>ค่าขนมต่อสัปดาห์หลังหักค่าเรียนห้องพิเศษ ปัดเป็นหลักสิบ</summary>
        public static int Allowance(GameState state)
        {
            int cut = Math.Max(0, Math.Min(100, state.player.allowanceCut));
            return ClassPlacement.AllowanceAfterCut(CreationRules.Allowance(state.character), cut);
        }

        public static void Advance(GameState state)
        {
            state.clock.Next();
            int week = state.clock.week, day = state.clock.day;
            // สุ่มของเทิร์นนี้จากเมล็ดของโลกกับเลขเทิร์น โหลดเซฟแล้วเดินต่อจะได้ผลเดิมทุกครั้ง
            var rng = new Random(unchecked(state.seed * 31 + state.clock.Turn * 7919));
            var p = state.player;

            p.energyMax = EnergyMax(state.character, day);
            p.energy = p.energyMax;

            if (day == 0)
            {
                int allowance = Allowance(state);
                p.money += allowance;
                AddFeed(state, "Coin", "game.feed.allowance", "n:" + allowance);
                foreach (var b in state.world.buildings)
                    b.condition = Math.Max(0, b.condition - GameCatalog.BuildingDecayPerWeek);
            }

            foreach (var entry in GameCatalog.Calendar)
                if (!entry.Milestone && entry.Week == week && entry.Day == day)
                    AddFeed(state, "Flag", "game.feed.cal." + entry.Id);

            if (week >= GameCatalog.RecruitFromWeek && week <= GameCatalog.RecruitToWeek) Recruit(state, rng);
        }

        /// <summary>
        /// ช่วงพรรคเปิดรับสมาชิก เด็ก ม.1 ที่จุดยืนใกล้พรรคไหนพอ มีโอกาสเข้าพรรคนั้นทุกเทิร์น
        /// เพื่อนร่วมห้องที่มีนิสัยครบเข้าพรรคเมื่อไร เล่าในเรื่องราวทันที · ศุกร์สุดท้ายสรุปทั้งห้อง
        /// </summary>
        static void Recruit(GameState state, Random rng)
        {
            var w = state.world;
            int myRoom = w.playerRoom;
            foreach (var s in w.students)
            {
                if (s.grade != 1 || s.party >= 0 || s.id == state.player.studentId) continue;
                int party = WorldGenerator.NearestPartyOf(s, out double distance);
                if (distance > GameCatalog.JoinDistance || rng.NextDouble() >= GameCatalog.RecruitChancePerTurn) continue;
                s.party = party;
                s.loyalty = 20 + rng.Next(31);
                if (s.room == myRoom && s.tier == 2) AddFeed(state, "Flag", "game.feed.joined", "s:" + s.id, "p:" + party);
            }

            if (state.clock.week != GameCatalog.RecruitToWeek || state.clock.day != 2) return;
            var room = w.rooms[myRoom];
            var members = Enumerable.Range(room.firstStudent, room.studentCount)
                .Select(id => w.students[id]).Where(s => s.party >= 0 && s.id != state.player.studentId).ToList();
            if (members.Count == 0) return;
            int top = members.GroupBy(s => s.party).OrderByDescending(g => g.Count()).First().Key;
            AddFeed(state, "Flag", "game.feed.recruit_summary", "n:" + members.Count, "p:" + top);
        }

        public static void AddFeed(GameState state, string icon, string key, params string[] args)
        {
            state.feed.Add(new FeedEntry
            {
                week = state.clock.week, day = state.clock.day,
                icon = icon, key = key, args = args ?? new string[0],
            });
        }

        /// <summary>
        /// ความนิยมโดยรวม = ชื่อเสียงรายกลุ่มถ่วงด้วยจำนวนนักเรียนแต่ละกลุ่มทั้งโรงเรียน (D-social #21)
        /// </summary>
        public static int Popularity(GameState state)
        {
            var counts = new int[CreationCatalog.Groups.Length];
            foreach (var s in state.world.students)
                if (s.id != state.player.studentId && s.group >= 0 && s.group < counts.Length) counts[s.group]++;
            int total = counts.Sum();
            if (total == 0) return 0;
            double sum = 0;
            for (int g = 0; g < counts.Length; g++) sum += counts[g] * (double)state.player.reputation[g];
            return (int)Math.Round(sum / total);
        }

        /// <summary>หมุดหมายถัดไปในปฏิทินที่ยังไม่ผ่าน และอีกกี่วัน (0 = วันนี้) · ไม่มีแล้วคืน null</summary>
        public static GameCatalog.CalendarDay NextMilestone(GameClock clock, out int days)
        {
            days = 0;
            foreach (var entry in GameCatalog.Calendar)
            {
                if (!entry.Milestone) continue;
                int diff = GameClock.DateOf(entry.Week, entry.Day) - clock.Date;
                if (diff < 0) continue;
                days = diff;
                return entry;
            }
            return null;
        }
    }
}
