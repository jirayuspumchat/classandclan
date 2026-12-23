using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using Fail = ClassAndClan.Game.StudentCouncilSystem.Fail;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หอประชุมใหญ่ (docs/zone2-3-rooms.md ส่วนที่ 5.3): ความนิ่งบนเวทีที่ใช้กับทุกเรื่องที่ต้องพูดต่อหน้าคน
    /// และสถานที่ของการปราศรัยกับดีเบต (ปราศรัยทำที่โรงอาหารได้ด้วย)
    /// </summary>
    public static class AuditoriumSystem
    {
        const string Place = PlaceCatalog.PlaceAuditorium;
        public const int PracticeEnergy = 4, CrewEnergy = 5, PoiseLow = 8, PoiseHigh = 4, PoiseMid = 50, PoiseDecay = 3, OwnVoice = 40;
        public const int MicPercent = 30, MicRound = 1, CharmMax = 20, CharmBooth = 5, PowerMax = 10;
        public const int Speech = 0, Debate = 3;
        public static readonly string[] Practices = { "speak", "perform" };
        /// <summary>งานในปฏิทินที่ขึ้นเวทีหอประชุม</summary>
        public static readonly string[] StageEvents = { "concert", "meet_music", "meet_academic" };

        public static AuditoriumState Get(GameState s) => s?.places == null ? null : s.places.auditorium ??= new AuditoriumState();
        public static int Poise(GameState s) => s?.places?.auditorium?.poise ?? 0;

        /// <summary>ความนิ่งเป็นคำ 4 ระดับ</summary>
        public static string PoiseKey(int poise) => "game.aud.poise." + (poise >= 75 ? "3" : poise >= 40 ? "2" : poise >= 15 ? "1" : "0");

        // ---------- ซ้อมเวที ----------

        public static string PracticeBlocker(GameState s) => RoomActs.Blocker(s, PracticeEnergy, slot: DaySlot.After);
        public static int PracticeGain(GameState s)
        {
            int gain = Poise(s) < PoiseMid ? PoiseLow : PoiseHigh;
            return RoomActs.Bad(s, RoomSubZone.AudStage) ? gain / 2 : gain;
        }

        public static RoomOutcome Practice(GameState s, string kind)
        {
            var o = new RoomOutcome();
            if (PracticeBlocker(s) != null) return o;
            var st = Get(s);
            int gain = PracticeGain(s), before = st.poise;
            RoomActs.Pay(s, PracticeEnergy, 0, DaySlot.After, "aud_practice");
            st.poise = RoomActs.Clamp(st.poise + gain);
            st.practisedWeek = s.clock.week;
            if (!RoomActs.DidThisWeek(s, "aud_skill"))
            {
                RoomActs.Count(s, "aud_skill");
                RoomActs.Skill(s, kind == "speak" ? "speech" : "arts", 1, o);
            }
            o.Add(LineIconKind.Megaphone, Loc.Get("game.aud.fx.poise"), st.poise - before);
            RoomActs.Tire(s, 2);
            o.Ok = true;
            o.Text = Loc.Get("game.aud.res." + kind);
            if (st.poise >= OwnVoice && before < OwnVoice) o.Note = Loc.Get("game.aud.note.own_voice");
            RoomActs.Finish(s, Place, "aud_practice");
            return o;
        }

        internal static void OnMonday(GameState s)
        {
            var st = s?.places?.auditorium;
            if (st == null || st.poise <= 0) return;
            // สัปดาห์ที่เพิ่งจบไม่ได้ซ้อมเลย ความนิ่งลดลงเอง
            if (st.practisedWeek < s.clock.week - 1) st.poise = Math.Max(0, st.poise - PoiseDecay);
        }

        // ---------- ทีมหลังเวที ----------

        public static int CrewCost(GameState s) => CrewEnergy - (RoomActs.Good(s, RoomSubZone.AudBackstage) ? 1 : 0);
        public static string CrewBlocker(GameState s) => RoomActs.Blocker(s, CrewCost(s), slot: DaySlot.After, perWeek: "aud_crew");

        public static RoomOutcome Crew(GameState s)
        {
            var o = new RoomOutcome();
            if (CrewBlocker(s) != null) return o;
            RoomActs.Pay(s, CrewCost(s), 0, DaySlot.After, "aud_crew");
            RoomActs.Conduct(s, 1);
            RoomActs.Tire(s, 2);
            RoomActs.Teacher(s, CommonRoomSystem.Caretaker(s, Place), 3, 0, o);
            o.Ok = true;
            o.Text = Loc.Get("game.aud.res.crew");
            if (RoomActs.Bad(s, RoomSubZone.AudBooth)) o.Note = Loc.Get("game.aud.note.mic_checked");
            RoomActs.Finish(s, Place, "aud_crew");
            return o;
        }

        // ---------- ขึ้นเวทีจริง ----------

        /// <summary>โอกาสได้คะแนนเสน่ห์เพิ่มในแต่ละรอบ · ห้องควบคุมเสียงดีช่วยเฉพาะตอนอยู่หอประชุม</summary>
        public static int CharmBonus(GameState s)
            => Math.Min(CharmMax, Poise(s) / 5) + (AtHall(s) && RoomActs.Good(s, RoomSubZone.AudBooth) ? CharmBooth : 0);

        /// <summary>กำลังที่ได้ในงานที่ขึ้นเวที</summary>
        public static int EventPower(GameState s, string stageId)
            => Array.IndexOf(StageEvents, stageId) >= 0 ? Math.Min(PowerMax, Poise(s) / 10) : 0;

        /// <summary>งานขึ้นเวทีจบแล้ว: ห้องที่ดูแลดีหรือโทรมมีผลกับคนบนเวที</summary>
        public static void AfterStageEvent(GameState s, string stageId, bool rested)
        {
            if (!CommonRoomSystem.NewRoomsOpen || rested || Array.IndexOf(StageEvents, stageId) < 0 || s.places == null) return;
            if (RoomActs.Good(s, RoomSubZone.AudStage)) RoomActs.Fame(s, 1);
            if (RoomActs.Bad(s, RoomSubZone.AudBackstage)) RoomActs.Tire(s, 3);
            if (RoomActs.Good(s, RoomSubZone.AudAir)) TurnEngine.AddHappiness(s.player, 1);
            else if (RoomActs.Bad(s, RoomSubZone.AudAir)) RoomActs.Tire(s, 2);
            if (!RoomActs.Good(s, RoomSubZone.AudFoyer)) return;
            foreach (var z in s.relations.Where(r => r != null && r.student >= 0 && r.known && r.close >= 40).OrderByDescending(r => r.close).Take(3)
                .Select(r => RoomSceneSystem.StudentById(s, r.student)).Where(z => z != null && !SocialSystem.IsGraduatedOrInactive(z)).ToList())
                SocialSystem.AddClose(PeopleSystem.FindOrCreateStudentRelation(s, z), 1);
        }

        // ---------- ปราศรัยและดีเบต ----------

        /// <summary>ที่ที่กำลังปราศรัยอยู่ (ไม่ลงเซฟ การปราศรัยจบในหน้าต่างเดียว)</summary>
        static string s_rallyPlace = "";
        public static bool AtHall(GameState s) => s_rallyPlace == Place;
        public static DaySlot RallySlot(string placeId) => placeId == Place ? DaySlot.After : DaySlot.Lunch;

        public static string RallyBlocker(GameState s, int action, string placeId)
        {
            if (!StudentCouncilSystem.CampaignOpen(s)) return "game.clb.why.no_campaign";
            if (StudentCouncilSystem.PartyAt(s, StudentCouncilSystem.PlayerParty(s)) == null) return "game.clb.why.no_party";
            if (action == Debate && placeId != Place) return "game.aud.why.hall_only";
            if (StudentCouncilSystem.UsedNow(s, action)) return RoomActs.WhyUsed;
            return RoomActs.Blocker(s, StudentCouncilSystem.CostOf(action), slot: RallySlot(placeId));
        }

        public static bool BeginRally(GameState s, int action, string placeId)
        {
            if (RallyBlocker(s, action, placeId) != null) return false;
            s_rallyPlace = placeId;
            if (StudentCouncilSystem.RallyBegin(s, action) != Fail.None) { s_rallyPlace = ""; return false; }
            DaySlotSystem.Use(s, RallySlot(placeId), action == Debate ? "aud_debate" : placeId == Place ? "aud_speech" : "caf_speech");
            return true;
        }

        /// <summary>ปราศรัยจบ: ที่นั่งและเวทีมีผลเฉพาะที่หอประชุม คืนคะแนนหาเสียงที่เพิ่มหรือลดจากห้อง</summary>
        public static int EndRally(GameState s)
        {
            bool hall = AtHall(s);
            string place = s_rallyPlace;
            s_rallyPlace = "";
            if (place.Length == 0) return 0;
            if (hall && RoomActs.Good(s, RoomSubZone.AudStage)) RoomActs.Fame(s, 1);
            if (hall && RoomActs.Bad(s, RoomSubZone.AudBackstage)) RoomActs.Tire(s, 3);
            PlaceSystem.NoteVisit(s, place);
            return hall ? RoomActs.Zone(s, RoomSubZone.AudSeats) : 0;
        }

        /// <summary>เสียงไม่น่าไว้ใจ ผู้เล่นเห็นก่อนขึ้นเวที · ช่วยงานหลังเวทีในสัปดาห์นั้นแล้วไม่ดับ</summary>
        public static bool MicRisk(GameState s) => RoomActs.Bad(s, RoomSubZone.AudBooth) && !RoomActs.DidThisWeek(s, "aud_crew");
        public static bool MicFails(GameState s, int action, int round)
            => AtHall(s) && round == MicRound && MicRisk(s) && RoomActs.Rng(s, "mic", action).Next(100) < MicPercent;

        /// <summary>คะแนนเมื่อไมค์ดับ: voice = พูดต่อด้วยเสียงตัวเอง · clap = ชวนคนฟังปรบมือรอ · wait = รอไมค์</summary>
        public static int MicPoints(GameState s, string choice)
            => choice == "voice" ? 3 : choice == "clap" ? RoomActs.SkillOf(s, "leadership") >= 40 ? 2 : 1 : 0;
        public static string MicBlocker(GameState s, string choice) => choice == "voice" && Poise(s) < OwnVoice ? "game.aud.why.shaky" : null;

        // ---------- งานที่จะถึง ----------

        /// <summary>งานถัดไปที่ใช้หอประชุมในปีนี้ พร้อมสัปดาห์และวันจริง · null = ปีนี้หมดแล้ว</summary>
        public static (SchoolEventSystem.Stage stage, int turn)? NextOnStage(GameState s)
        {
            int yearStart = (s.clock.week - 1) / (2 * GameCatalog.TermWeeks) * 2 * GameCatalog.TermWeeks;
            (SchoolEventSystem.Stage, int)? best = null;
            foreach (var st in SchoolEventSystem.Stages)
            {
                if (Array.IndexOf(StageEvents, st.Id) < 0) continue;
                int turn = (yearStart + (st.TermInYear - 1) * GameCatalog.TermWeeks + st.Week - 1) * 3 + st.Day;
                if (turn < s.clock.Turn || (best.HasValue && best.Value.Item2 <= turn)) continue;
                best = (st, turn);
            }
            return best;
        }
    }
}
