using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบ 7 เสาหลักประจำโซนห้องเรียน (v2.0 Living Classroom)
    /// จัดมาตรฐานสิ่งของทั้ง 40 ชิ้นเข้ากับ 7 เสาหลักที่ส่งผลจริงต่อเกมหลัก:
    /// - Front (คุณภาพการสอน) → ความเข้าใจในคาบ (Mastery)
    /// - Seating (สมาธิและพื้นที่ส่วนตัว) → แรงสมองสูงสุด (studyEnergyMax) และคะแนนในคาบ (classScore)
    /// - Wall (ข้อมูลและระเบียบ) → คุณภาพงาน / ข่าวลือ / ความเป็นระเบียบ
    /// - Utilities (บรรยากาศ) → ความสุข ความเหนื่อยล้า และอารมณ์/ความเครียดของ NPC ทั้งห้อง
    /// - Entrance (ความปลอดภัย) → โอกาสเกิดเหตุการณ์บูลลี่/ทำของพังจาก NPC
    /// - Cleaning (สุขอนามัย) → สุขภาพ (health) และการตรวจห้องวันศุกร์
    /// - Shared (สวัสดิการและกองกลาง) → การฟื้นตัวจากความเหนื่อยล้า/หมดไฟ
    /// </summary>
    public static class RoomPillarSystem
    {
        public const int BuffAt = 75, WarnBelow = 40, CritBelow = 20;
        public const int CleaningDutyFloor = 50;

        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        public static LineIconKind ZoneIcon(RoomSubZone zone)
        {
            switch (zone)
            {
                case RoomSubZone.Front: return LineIconKind.ItemBoard;
                case RoomSubZone.Seating: return LineIconKind.ItemStudentDesk;
                case RoomSubZone.Wall: return LineIconKind.ItemNoticeBoard;
                case RoomSubZone.Utilities: return LineIconKind.ItemAc;
                case RoomSubZone.Entrance: return LineIconKind.ItemDoor;
                case RoomSubZone.Cleaning: return LineIconKind.ItemBroom;
                case RoomSubZone.LibCounter: return LineIconKind.ItemLibCounter;
                case RoomSubZone.LibShelves: return LineIconKind.ItemBookshelf;
                case RoomSubZone.LibSeats: return LineIconKind.ItemLibCarrel;
                case RoomSubZone.LibMedia: return LineIconKind.ItemLibCatalogPc;
                case RoomSubZone.LibAir: return LineIconKind.ItemAc;
                case RoomSubZone.LibEntrance: return LineIconKind.ItemDoor;
                case RoomSubZone.LabBench: return LineIconKind.ItemLabBench;
                case RoomSubZone.LabChem: return LineIconKind.ItemLabGlassware;
                case RoomSubZone.LabTools: return LineIconKind.ItemLabMicroscope;
                case RoomSubZone.LabMake: return LineIconKind.ItemLibPcs;
                case RoomSubZone.LabSafety: return LineIconKind.ItemLabGoggles;
                case RoomSubZone.LabSystems: return LineIconKind.ItemLabHood;
                case RoomSubZone.TrDesks: return LineIconKind.ItemTeacherDesk;
                case RoomSubZone.TrCounter: return LineIconKind.ItemTrCounter;
                case RoomSubZone.TrOffice: return LineIconKind.ItemTrCopier;
                case RoomSubZone.TrLounge: return LineIconKind.ItemTrKettle;
                case RoomSubZone.TrWaiting: return LineIconKind.Seat;
                case RoomSubZone.TrSystems: return LineIconKind.ItemAc;
                case RoomSubZone.CafStalls: return LineIconKind.ItemFoodStall;
                case RoomSubZone.CafDrinks: return LineIconKind.ItemDrink;
                case RoomSubZone.CafCounter: return LineIconKind.ItemPlate;
                case RoomSubZone.CafTables: return LineIconKind.ItemDiningTable;
                case RoomSubZone.CafWash: return LineIconKind.ItemTray;
                case RoomSubZone.CafAir: return LineIconKind.ItemFan;
                case RoomSubZone.CoopCounter: return LineIconKind.ItemCashier;
                case RoomSubZone.CoopStationery: return LineIconKind.Pencil;
                case RoomSubZone.CoopUniform: return LineIconKind.ItemUniform;
                case RoomSubZone.CoopSnacks: return LineIconKind.ItemTrSnacks;
                case RoomSubZone.CoopGifts: return LineIconKind.Gift;
                case RoomSubZone.CoopStock: return LineIconKind.ItemCrate;
                case RoomSubZone.InfDesk: return LineIconKind.ItemHeightScale;
                case RoomSubZone.InfBeds: return LineIconKind.ItemBed;
                case RoomSubZone.InfMeds: return LineIconKind.ItemFirstAid;
                case RoomSubZone.InfCare: return LineIconKind.ItemPlaster;
                case RoomSubZone.InfCalm: return LineIconKind.ItemLibSofa;
                case RoomSubZone.InfAir: return LineIconKind.ItemPurifier;
                case RoomSubZone.ToiSinks: return LineIconKind.ItemMirror;
                case RoomSubZone.ToiStalls: return LineIconKind.ItemToilet;
                case RoomSubZone.ToiWalls: return LineIconKind.ItemNoticeBoard;
                case RoomSubZone.ToiPlumbing: return LineIconKind.ItemPipe;
                case RoomSubZone.ToiAir: return LineIconKind.ItemWindow;
                case RoomSubZone.ToiEntry: return LineIconKind.ItemDoor;
                case RoomSubZone.SpoField: return LineIconKind.ItemPitch;
                case RoomSubZone.SpoGym: return LineIconKind.ItemHoop;
                case RoomSubZone.SpoGear: return LineIconKind.ItemBall;
                case RoomSubZone.SpoFit: return LineIconKind.ItemDumbbell;
                case RoomSubZone.SpoStands: return LineIconKind.Seat;
                case RoomSubZone.SpoLocker: return LineIconKind.ItemShower;
                case RoomSubZone.ClbHall: return LineIconKind.PlaceClubZone;
                case RoomSubZone.ClbMusic: return LineIconKind.ItemDrum;
                case RoomSubZone.ClbArt: return LineIconKind.Palette;
                case RoomSubZone.ClbMind: return LineIconKind.Dice;
                case RoomSubZone.ClbStorage: return LineIconKind.ItemCrate;
                case RoomSubZone.ClbLounge: return LineIconKind.Seat;
                case RoomSubZone.AudStage: return LineIconKind.ItemStage;
                case RoomSubZone.AudBooth: return LineIconKind.ItemMixer;
                case RoomSubZone.AudSeats: return LineIconKind.ItemTheaterSeat;
                case RoomSubZone.AudBackstage: return LineIconKind.ItemUniform;
                case RoomSubZone.AudFoyer: return LineIconKind.ItemPhotoArch;
                case RoomSubZone.AudAir: return LineIconKind.ItemSpotlight;
                default: return LineIconKind.ItemFirstAid;
            }
        }

        /// <summary>คะแนนเฉลี่ยถ่วงน้ำหนักของโซนหนึ่ง (0–100) · โซน Seating ให้น้ำหนักโต๊ะและเก้าอี้ของผู้เล่นจริง</summary>
        public static int ZoneScore(GameState s, RoomSubZone zone)
        {
            // โซนบอกเองว่าเป็นของห้องไหน ผลของห้องเรียนต่อผู้เล่นจึงไม่เปลี่ยนตามหน้าที่เปิดอยู่
            var inv = RoomItemSystem.Ensure(s, CommonRoomZones.PlaceOf(zone));
            if (inv == null) return 60;
            int total = 0, weights = 0;
            foreach (var x in inv.items)
            {
                var d = RoomItemSystem.DefOf(x);
                if (d.SubZone != zone) continue;
                int c = x.condition;
                if (RoomItemSystem.HasUnits(x))
                {
                    int mine = RoomItemEffects.MyUnit(s, x);
                    if (mine >= 0) c = x.units[mine].condition;
                }
                total += d.Weight * Clamp(c);
                weights += d.Weight;
            }
            int score = weights == 0 ? 60 : Clamp((int)Math.Round((double)total / weights));
            // เวรประจำห้องดูแลความสะอาดขั้นต่ำเมื่อยังไม่มีระบบซ่อมผ่านสภา
            if (zone == RoomSubZone.Cleaning && !RoomItemSystem.CouncilEnabled) score = Math.Max(score, CleaningDutyFloor);
            return score;
        }

        /// <summary>สิ่งที่ผู้เล่นทำในห้องขยับสภาพโซนย่อย: บวก = ของทุกชิ้นในโซนดีขึ้น · ลบ = ชิ้นที่สำคัญที่สุดสึกเพิ่ม</summary>
        internal static void Nudge(GameState s, RoomSubZone zone, int delta)
        {
            var inv = RoomItemSystem.EnsureOwn(s, CommonRoomZones.PlaceOf(zone));
            if (inv == null || delta == 0) return;
            var items = inv.items.Where(x => RoomItemSystem.DefOf(x).SubZone == zone && !RoomItemSystem.HasUnits(x)).ToList();
            if (delta > 0)
            {
                foreach (var x in items)
                    if (x.causes != null && x.causes.Count > 0) RoomItemSystem.Restore(x, x.causes.OrderByDescending(k => k.damage).First().id, delta);
            }
            else
            {
                var x = items.OrderByDescending(i => RoomItemSystem.DefOf(i).Weight).FirstOrDefault(i => i.condition > 10);
                var wear = x != null ? RoomDamageCatalog.WearOf(x.id) : null;
                if (wear != null) RoomItemSystem.AddDamage(x, wear.Id, -delta, byPlayer: true, turn: s.clock.Turn);
            }
            RoomItemSystem.ComputeRoomCondition(s, inv.placeId);
        }

        /// <summary>ระดับของโซน: +1 = ดีเยี่ยม (ได้บัฟ) · 0 = ปกติ · -1 = โทรม · -2 = วิกฤต</summary>
        public static int ZoneTier(int score)
            => score >= BuffAt ? 1 : score < CritBelow ? -2 : score < WarnBelow ? -1 : 0;

        public static int ZoneTier(GameState s, RoomSubZone zone) => ZoneTier(ZoneScore(s, zone));

        public static string ZoneEffectKey(RoomSubZone zone, int tier)
            => "game.room.pillar." + zone + "." + (tier > 0 ? "good" : tier < 0 ? "bad" : "ok");

        // ---------- ผลเชิงกลไกต่อระบบหลัก (StudyPlan / TurnEngine) ----------

        /// <summary>โซนหน้าห้อง (Front): ดีเยี่ยมได้ความเข้าใจ +1 · โทรม/วิกฤตเสียความเข้าใจเพิ่มเติม</summary>
        public static int MasteryDelta(GameState s)
        {
            if (s?.world == null) return 0;
            int t = ZoneTier(s, RoomSubZone.Front);
            return t > 0 ? 1 : t < 0 ? t : 0;
        }

        /// <summary>โซนที่นั่ง (Seating): ดีเยี่ยมได้คะแนนเข้าเรียน +0.1 · โทรม/วิกฤตลดลง</summary>
        public static int ClassScoreDeltaX10(GameState s)
        {
            if (s?.world == null) return 0;
            int t = ZoneTier(s, RoomSubZone.Seating);
            return t > 0 ? 1 : t < 0 ? t : 0;
        }

        /// <summary>โซนที่นั่ง (Seating): โต๊ะ/เก้าอี้และโซนที่นั่งดีเยี่ยมเพิ่มแรงสมองสูงสุด +1 · วิกฤตลดลง -1</summary>
        public static int StudyEnergyBonus(GameState s)
        {
            if (s?.world == null) return 0;
            int score = ZoneScore(s, RoomSubZone.Seating);
            if (score >= BuffAt) return 1;
            if (score < 25) return -1;
            return 0;
        }

        /// <summary>โซน Utilities และ Shared กระทบความเหนื่อยล้ารายเทิร์น (ค่าบวก = เหนื่อยเพิ่ม · ค่าลบ = ฟื้นตัวดี)</summary>
        public static int FatigueDelta(GameState s)
        {
            if (s?.world == null) return 0;
            int delta = 0;
            int util = ZoneTier(s, RoomSubZone.Utilities);
            if (util == -2) delta += 5;
            else if (util == -1) delta += 2;
            if (ZoneTier(s, RoomSubZone.Shared) > 0) delta -= 2;
            return delta;
        }

        /// <summary>โซน Utilities และ Shared กระทบแรงกดดันความสุขรายเทิร์น (ค่าบวก = ความสุขลดเพิ่ม · ค่าลบ = ลดแรงกดดัน)</summary>
        public static int HappinessDrainDelta(GameState s)
        {
            if (s?.world == null) return 0;
            int delta = 0;
            int util = ZoneTier(s, RoomSubZone.Utilities);
            if (util == -2) delta += 2;
            else if (util == -1) delta += 1;
            else if (util > 0) delta -= 1;
            if (ZoneTier(s, RoomSubZone.Shared) > 0) delta -= 1;
            return delta;
        }

        /// <summary>โซน Cleaning กระทบสุขภาพรายเทิร์น (ห้องสกปรกเสี่ยงป่วย · ห้องสะอาดมากช่วยรักษาสุขภาพ)</summary>
        public static int HealthDelta(GameState s)
        {
            if (s?.world == null) return 0;
            int score = ZoneScore(s, RoomSubZone.Cleaning);
            if (score < CritBelow) return -2;
            if (score < WarnBelow) return -1;
            if (score >= 80) return 1;
            return 0;
        }

        /// <summary>
        /// เรียกต้นทุกเทิร์น: ให้สภาพ 7 โซนส่งผลต่อชีวิต NPC ทั้งห้องและการตรวจห้องวันศุกร์
        /// </summary>
        internal static void OnTurnTick(GameState s)
        {
            if (s?.world == null || s.player == null) return;
            var inv = RoomItemSystem.Ensure(s, PlaceCatalog.PlaceClassroom);
            if (inv == null) return;

            // 1. บรรยากาศห้อง (Utilities) ส่งผลต่ออารมณ์และความเครียดของเพื่อนในห้องจริง
            int utilTier = ZoneTier(s, RoomSubZone.Utilities);
            if (utilTier != 0)
            {
                var peers = SocialSystem.ActiveClassmates(s);
                int count = Math.Min(6, peers.Count);
                for (int i = 0; i < count; i++)
                {
                    int idx = (s.clock.Turn * 7 + i * 5) % peers.Count;
                    var mate = peers[idx];
                    if (utilTier > 0) NpcLifeSystem.ApplyInteraction(s, mate, 2, -2);
                    else NpcLifeSystem.ApplyInteraction(s, mate, -2, utilTier == -2 ? 4 : 2);
                }
            }

            // 2. วันศุกร์: ครูประจำชั้นตรวจความสะอาดห้องเรียน (Cleaning)
            if (s.clock.day == 2)
            {
                int clean = ZoneScore(s, RoomSubZone.Cleaning);
                var p = s.player;
                if (clean >= 80)
                {
                    p.conduct = Clamp(p.conduct + 1);
                    if (p.reputation != null && p.reputation.Length > GameCatalog.TeacherGroup)
                        p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] + 1);
                    TurnEngine.AddFeed(s, "Shield", "game.room.feed.inspect_good");
                }
                else if (clean < 35)
                {
                    p.conduct = Clamp(p.conduct - StaffRoomSystem.Penalty(s, 1));
                    if (p.reputation != null && p.reputation.Length > GameCatalog.TeacherGroup)
                        p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - 1);
                    TurnEngine.AddFeed(s, "BookWarn", "game.room.feed.inspect_bad");
                }
            }

            // 3. โซนผนัง/ระเบียบ (Wall) ดีเยี่ยม: ช่วยเสริมคุณภาพโครงงานที่กำลังทำอยู่เล็กน้อย
            if (s.clock.day == 0 && ZoneTier(s, RoomSubZone.Wall) > 0 && s.study?.tasks != null)
            {
                var proj = s.study.tasks.FirstOrDefault(t => t != null && t.kind == "project" && !t.waitingGrade);
                if (proj != null) proj.quality = Math.Min(100, proj.quality + 2);
            }
        }
    }
}
