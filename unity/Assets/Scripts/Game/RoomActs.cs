using System;
using System.Collections.Generic;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>ผลของสิ่งที่ทำในห้องโซน 2 กับ 3 หนึ่งครั้ง ค่าของผู้เล่น (พลังงาน เงิน ความสุข) หน้าจอเทียบก่อนกับหลังเอง</summary>
    public sealed class RoomOutcome
    {
        public bool Ok;
        public string Text = "", Note = "";
        public Student Who;
        public Teacher Teacher;
        public int Close, Trust, Respect, Hate, TeacherTrust;
        /// <summary>1 = เรื่องดี · 0 = ธรรมดา · -1 = เรื่องแย่</summary>
        public int Tone = 1;
        public bool Irritated;
        /// <summary>ค่าอื่นที่เปลี่ยน เช่น ทักษะ ความเข้าใจบทเรียน รายชื่อผู้ร่วมลงชื่อ</summary>
        public readonly List<(LineIconKind icon, string label, int delta)> Extra = new List<(LineIconKind, string, int)>();

        public void Add(LineIconKind icon, string label, int delta)
        {
            if (delta != 0) Extra.Add((icon, label, delta));
        }
    }

    /// <summary>
    /// ของใช้ร่วมกันของกิจกรรมในห้องโซน 2 กับ 3: ตรวจว่าทำได้ไหม จ่ายพลังงาน เงิน และช่วงเวลา นับครั้ง และเพิ่มความสัมพันธ์
    /// ครั้งต่อวันและต่อสัปดาห์ใช้ตัวนับเดิมของ PlaceState จึงไม่มีฟิลด์เซฟเพิ่ม
    /// </summary>
    public static class RoomActs
    {
        public const string WhyEnergy = "game.room.why.energy", WhyMoney = "game.room.why.money", WhyUsed = "game.place.mate.done",
            WhyWeek = "game.act.why.week", WhySprain = "game.act.why.sprain";

        public static bool Did(GameState s, string id) => PlaceSystem.UsedThisTurn(s, id) > 0;
        public static bool DidThisWeek(GameState s, string id) => PlaceSystem.UsedThisWeek(s, id) > 0;

        public static void Count(GameState s, string id)
        {
            var ps = PlaceSystem.Ensure(s);
            PlaceSystem.SyncClock(s);
            PlaceSystem.IncrementCounter(ps.turnCounts, id);
            PlaceSystem.IncrementCounter(ps.weekCounts, id);
        }

        /// <summary>+1 โซนย่อยดี (75 ขึ้นไป) · -1 โทรม (ต่ำกว่า 40) · 0 ปกติ</summary>
        public static int Zone(GameState s, RoomSubZone zone) => LibrarySystem.ZoneLevel(s, zone);
        public static bool Bad(GameState s, RoomSubZone zone) => Zone(s, zone) < 0;
        public static bool Good(GameState s, RoomSubZone zone) => Zone(s, zone) > 0;

        /// <summary>ราคาในโรงเรียนตามค่าครองชีพของโรงเรียน ปัดเป็นเลขลงท้าย 0 หรือ 5</summary>
        public static int Price(GameState s, int baht)
            => baht <= 0 ? 0 : Math.Max(5, (int)Math.Round(baht * RoomItemSystem.Profile(s).PricePercent / 500.0) * 5);

        /// <summary>เหตุผลแรกที่ยังทำไม่ได้ · null = ทำได้</summary>
        public static string Blocker(GameState s, int energy, int money = 0, DaySlot slot = DaySlot.None, string perTurn = null, string perWeek = null)
        {
            if (s?.player == null || s.places == null) return WhyUsed;
            if (perWeek != null && DidThisWeek(s, perWeek)) return WhyWeek;
            if (perTurn != null && Did(s, perTurn)) return WhyUsed;
            string slotWhy = DaySlotSystem.Blocker(s, slot);
            if (slotWhy != null) return slotWhy;
            if (s.player.energy < energy) return WhyEnergy;
            return s.player.money < money ? WhyMoney : null;
        }

        public static void Pay(GameState s, int energy, int money = 0, DaySlot slot = DaySlot.None, string act = null)
        {
            s.player.energy = Math.Max(0, s.player.energy - energy);
            s.player.money -= Math.Min(s.player.money, money);
            if (slot != DaySlot.None) DaySlotSystem.Use(s, slot, act);
            if (act != null) Count(s, act);
        }

        public static Random Rng(GameState s, string placeId, int salt)
            => new Random(unchecked((s.seed * 486187739 + s.clock.Turn * 16777619) ^ (Hash(placeId) * 31 + salt * 7919)));

        public static int Hash(string text)
        {
            int h = 17;
            foreach (char c in text ?? "") h = unchecked(h * 31 + c);
            return h & 0x7FFFFFFF;
        }

        /// <summary>โอกาสเป็นคำ ใช้คำเดียวกับแล็บ (น่าจะรอด · ลุ้นอยู่ · เสี่ยงมาก)</summary>
        public static string ChanceKey(int percent) => LabSystem.ChanceKey(percent);

        // ---------- ค่าของผู้เล่น ----------

        public static void Tire(GameState s, int delta) => s.player.fatigue = Clamp(s.player.fatigue + delta);

        /// <summary>ออกกำลังหรือพักในห้อง: เพิ่มสุขภาพได้ถึงเพดานเท่านั้น คนที่สูงกว่าเพดานอยู่แล้วไม่ลด</summary>
        public static void Heal(GameState s, int delta, int cap = 100)
        {
            var p = s.player;
            p.health = delta > 0 ? Math.Max(p.health, Math.Min(cap, p.health + delta)) : Clamp(p.health + delta);
        }

        public static void Fame(GameState s, int delta) => s.player.recognition = Clamp(s.player.recognition + delta);
        public static void Conduct(GameState s, int delta) => s.player.conduct = Clamp(s.player.conduct + delta);

        /// <summary>เพิ่มทักษะและลงรายการผล · id เช่น sports, speech</summary>
        public static void Skill(GameState s, string id, int delta, RoomOutcome o)
        {
            int i = Array.IndexOf(GameCatalog.Skills, id);
            if (i < 0) return;
            int before = s.player.skills[i];
            s.player.skills[i] = Clamp(before + delta);
            o?.Add(ClubStorySystem.SkillIcon(id), Loc.Get("game.skill." + id), s.player.skills[i] - before);
        }

        public static int SkillOf(GameState s, string id)
        {
            int i = Array.IndexOf(GameCatalog.Skills, id);
            return i >= 0 && i < s.player.skills.Length ? s.player.skills[i] : 0;
        }

        // ---------- ความสัมพันธ์ ----------

        /// <summary>ได้ใช้เวลากับนักเรียนคนหนึ่ง: รู้จักกัน นับเป็นการเข้าสังคมวันนี้ แล้วปรับความสัมพันธ์ · ผลที่เปลี่ยนจริงลงใน o เมื่อเป็นคนหลัก</summary>
        public static Relation Meet(GameState s, Student who, int close, int trust = 0, int respect = 0, RoomOutcome o = null)
        {
            if (who == null) return null;
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, who);
            int c = rel.close, t = rel.trust, r = rel.respect;
            rel.known = true;
            rel.lastTalkTurn = s.clock.Turn;
            SocialSystem.AddClose(rel, close);
            rel.trust = Clamp(rel.trust + trust);
            rel.respect = Clamp(rel.respect + respect);
            SocialSystem.SyncRelationExtremesAndStatuses(s, who, rel);
            PlaceSystem.MarkSocialInteraction(s, who, s.clock.Turn + 1);
            if (o != null && (o.Who == null || o.Who.id == who.id))
            {
                o.Who = who;
                o.Close += rel.close - c;
                o.Trust += rel.trust - t;
                o.Respect += rel.respect - r;
            }
            return rel;
        }

        /// <summary>คนอื่นไม่พอใจ: สนิทน้อยลงโดยไม่นับว่าได้คุยกัน</summary>
        public static void Sour(GameState s, Student who, int close)
        {
            if (who == null || close <= 0) return;
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, who);
            SocialSystem.AddClose(rel, -close);
            SocialSystem.SyncRelationExtremesAndStatuses(s, who, rel);
        }

        public static void Teacher(GameState s, Teacher teacher, int trust, int respect, RoomOutcome o)
        {
            if (teacher == null) return;
            var rel = PeopleSystem.FindOrCreateTeacherRelation(s, teacher);
            int before = rel.trust;
            CommonRoomSystem.AddTeacher(s, teacher, trust: trust, respect: respect);
            if (o == null) return;
            o.Teacher = teacher;
            o.TeacherTrust += rel.trust - before;
        }

        /// <summary>ปิดท้ายทุกกิจกรรม: นับว่ามาห้องนี้ แล้วลุ้นเหตุการณ์ของห้อง</summary>
        public static void Finish(GameState s, string placeId, string act)
        {
            StudyPlan.RefreshStudyEnergy(s);
            PlaceSystem.NoteVisit(s, placeId);
            PlaceEventSystem.TryTriggerAfterAction(s, PlaceCatalog.FindPlace(placeId), act);
        }

        public static int Clamp(int v, int min = 0, int max = 100) => Math.Max(min, Math.Min(max, v));
    }
}
