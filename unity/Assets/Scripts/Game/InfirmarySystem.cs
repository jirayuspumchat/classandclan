using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ห้องพยาบาล (docs/zone2-3-rooms.md ส่วนที่ 4.3): รักษา พักแทนเข้าเรียนหนึ่งคาบ เยี่ยมคนที่นอนอยู่ วัดตัว และอาสา
    /// ใบขอพักเก็บใน InfirmaryState แล้ว StudyPlan.ApplyClasses อ่านตอนจบวัน
    /// </summary>
    public static class InfirmarySystem
    {
        const string Place = PlaceCatalog.PlaceInfirmary;
        public const int SickHealth = 42, SickFatigue = 68, RestFatigue = 12, FakeFatigue = 8, RestHealth = 3;
        public const int VisitEnergy = 2, AideEnergy = 5, CaughtConduct = 4, CaughtTrust = 5, ColdFromAir = 15;
        public const int GiveClose = 2, GiveTrust = 3;

        public static InfirmaryState Get(GameState s) => s?.places == null ? null : s.places.infirmary ??= new InfirmaryState();
        public static Teacher Nurse(GameState s) => CommonRoomSystem.Caretaker(s, Place);

        // ---------- พักหรือกลับไปเรียน ----------

        /// <summary>ป่วยจริงไหม: มีอาการ สุขภาพต่ำ หรือเหนื่อยมาก</summary>
        public static bool TrulySick(GameState s) => AilmentSystem.Has(s) || s.player.health < SickHealth || s.player.fatigue >= SickFatigue;

        /// <summary>วิชาที่ขอพักได้วันนี้ (มีเรียนและยังไม่ได้ตั้งใจจะโดดอยู่แล้ว)</summary>
        public static List<int> ClassesToday(GameState s)
        {
            var st = StudyPlan.Ensure(s);
            return Enumerable.Range(0, GameCatalog.Subjects.Length)
                .Where(i => StudyPlan.HasClassOnDay(i, s.clock.day) && st.stances[i] != StudyPlan.Skip).ToList();
        }

        public static string RestBlocker(GameState s)
            => Get(s).passTurn == s.clock.Turn + 1 ? "game.inf.why.rested" : ClassesToday(s).Count == 0 ? "game.inf.why.no_class" : null;

        static int FakesThisTerm(GameState s) => Get(s).fakeTerm == Term(s) ? Get(s).fakeCount : 0;
        static int Term(GameState s) => (s.clock.week - 1) / GameCatalog.TermWeeks + 1;

        /// <summary>โอกาสโดนจับถ้าแกล้งป่วยตอนนี้</summary>
        public static int CaughtChance(GameState s)
            => Math.Max(10, Math.Min(85, 30 + 15 * FakesThisTerm(s) - RoomActs.SkillOf(s, "cunning") / 4));

        /// <summary>โอกาสโดนจับเป็นคำพูด</summary>
        public static string CaughtKey(GameState s)
        {
            int c = CaughtChance(s);
            return "game.inf.fake." + (c >= 55 ? "high" : c >= 30 ? "mid" : "low");
        }

        /// <summary>เตียงเหลือที่เดียวและมีคนป่วยหนักรออยู่ ผู้เล่นต้องเลือกว่าจะยกให้ไหม</summary>
        public static Student BedRival(GameState s)
            => RoomActs.Bad(s, RoomSubZone.InfBeds) && !RoomActs.Did(s, "inf_bed_given") ? Patients(s).FirstOrDefault(z => z.stress >= 70 || z.depressed) : null;

        /// <summary>ยกเตียงให้คนที่ป่วยกว่า วันนี้จึงไม่ได้พัก</summary>
        public static RoomOutcome GiveBed(GameState s)
        {
            var o = new RoomOutcome();
            var z = BedRival(s);
            if (z == null || RestBlocker(s) != null) return o;
            RoomActs.Count(s, "inf_bed_given");
            Get(s).passTurn = s.clock.Turn + 1;
            Get(s).passSubject = -1;
            Get(s).passFake = Get(s).passCaught = false;
            z.stress = RoomActs.Clamp(z.stress - 10);
            RoomActs.Meet(s, z, 4, 5, 3, o);
            RoomActs.Teacher(s, Nurse(s), 2, 0, o);
            o.Ok = true;
            o.Text = Loc.Format("game.inf.res.gave_bed", GameText.Nick(z));
            RoomActs.Finish(s, Place, "inf_rest");
            return o;
        }

        public static RoomOutcome Rest(GameState s, int subject)
        {
            var o = new RoomOutcome();
            if (RestBlocker(s) != null || !ClassesToday(s).Contains(subject)) return o;
            var st = Get(s);
            var nurse = Nurse(s);
            bool sick = TrulySick(s);
            string name = StudyPlan.SubjectName(GameCatalog.Subjects[subject]);
            bool caught = false;
            if (!sick)
            {
                caught = RoomActs.Rng(s, "fake", subject).Next(100) < CaughtChance(s);
                if (st.fakeTerm != Term(s)) { st.fakeTerm = Term(s); st.fakeCount = 0; }
                st.fakeCount++;
            }
            st.passTurn = s.clock.Turn + 1;
            st.passSubject = subject;
            st.passFake = !sick;
            st.passCaught = caught;
            RoomActs.Count(s, "inf_rest");
            o.Ok = true;
            if (caught)
            {
                RoomActs.Conduct(s, -CaughtConduct);
                RoomActs.Teacher(s, nurse, -CaughtTrust, 0, o);
                o.Text = Loc.Format("game.inf.res.caught", nurse != null ? GameText.TeacherName(nurse) : "", name);
                o.Tone = -1;
                o.Irritated = true;
            }
            else
            {
                RoomActs.Tire(s, -(sick ? RestFatigue : FakeFatigue) - (RoomActs.Good(s, RoomSubZone.InfBeds) ? 4 : 0));
                RoomActs.Heal(s, (sick ? RestHealth : 0) + (RoomActs.Good(s, RoomSubZone.InfAir) ? 1 : 0));
                o.Text = Loc.Format(sick ? "game.inf.res.rested" : "game.inf.res.faked", name);
                if (RoomActs.Bad(s, RoomSubZone.InfAir) && AilmentSystem.Risk(s, AilmentSystem.Cold, Place, ColdFromAir, 3))
                {
                    o.Note = Loc.Get("game.inf.note.cold");
                    SchoolIssueSystem.OnHurt(s, Place);
                }
            }
            RoomActs.Finish(s, Place, "inf_rest");
            return o;
        }

        /// <summary>คาบนี้ผู้เล่นขอพักไว้ไหม · 1 = ลาป่วย ไม่นับว่าขาด · -1 = โดนจับได้ นับเป็นโดด · 0 = ไม่ได้ขอ</summary>
        public static int PassFor(GameState s, int turnKey, int subject)
        {
            var st = s?.places?.infirmary;
            if (st == null || st.passTurn != turnKey || st.passSubject != subject || turnKey <= 0) return 0;
            return st.passCaught ? -1 : 1;
        }

        // ---------- รักษา ----------

        public static int TreatEnergy(GameState s) => RoomActs.Bad(s, RoomSubZone.InfCare) ? 1 : 0;
        public static string TreatBlocker(GameState s)
            => !AilmentSystem.Has(s) ? "game.inf.why.healthy" : RoomActs.Blocker(s, TreatEnergy(s), perTurn: "inf_treat");

        public static RoomOutcome Treat(GameState s)
        {
            var o = new RoomOutcome();
            if (TreatBlocker(s) != null) return o;
            bool wound = AilmentSystem.Has(s, AilmentSystem.Wound), slow = RoomActs.Bad(s, RoomSubZone.InfMeds);
            string name = Loc.Get("game.ail." + AilmentSystem.Active(s) + ".name");
            RoomActs.Pay(s, TreatEnergy(s), 0, DaySlot.None, "inf_treat");
            AilmentSystem.Cure(s, RoomActs.Good(s, RoomSubZone.InfMeds), slow);
            if (wound && RoomActs.Good(s, RoomSubZone.InfCare)) RoomActs.Heal(s, 2);
            o.Ok = true;
            o.Text = Loc.Format(slow ? "game.inf.res.treated_slow" : "game.inf.res.treated", name);
            RoomActs.Finish(s, Place, "inf_treat");
            return o;
        }

        // ---------- เยี่ยมไข้ ----------

        public static List<Student> Patients(GameState s)
            => PlaceNpcPresence.Everyone(s, Place).OrderByDescending(z => PlaceNpcPresence.RankHere(s, z)).ThenBy(z => z.id).Take(3).ToList();

        public static string VisitBlocker(GameState s) => RoomActs.Blocker(s, VisitEnergy, slot: DaySlot.Lunch);

        public static (RoomSceneDef def, RoomSceneCast cast) VisitScene(GameState s, Student z)
        {
            var def = RoomSceneSystem.Pick(s, "bed", new[] { z }, z.id, null, out var cast);
            return (def, cast);
        }

        public static bool BeginVisit(GameState s)
        {
            if (VisitBlocker(s) != null) return false;
            RoomActs.Pay(s, VisitEnergy, 0, DaySlot.Lunch, "inf_visit");
            return true;
        }

        public static RoomOutcome ChooseVisit(GameState s, RoomSceneDef def, RoomSceneCast cast, int index)
            => AfterVisit(s, cast.A, RoomSceneSystem.Choose(s, def, cast, index));

        /// <summary>ชงเกลือแร่จากกระเป๋าให้คนป่วย</summary>
        public static RoomOutcome GiveDrink(GameState s, Student z)
        {
            var o = new RoomOutcome();
            if (z == null || !CoopSystem.Take(s, "electrolyte")) return o;
            RoomActs.Meet(s, z, GiveClose, GiveTrust, 0, o);
            z.stress = RoomActs.Clamp(z.stress - 8);
            o.Ok = true;
            o.Text = Loc.Format("game.inf.res.gave_drink", GameText.Nick(z));
            return AfterVisit(s, z, o);
        }

        static RoomOutcome AfterVisit(GameState s, Student z, RoomOutcome o)
        {
            if (!o.Ok) return o;
            if (RoomActs.Good(s, RoomSubZone.InfCalm)) RoomActs.Meet(s, z, 0, 1, 0, o);
            // เพื่อนที่โดนแกล้งมาแล้วมีคนไปหาถึงเตียง จำได้ว่าใครอยู่ข้างเขา
            if (z.problem == "bullied" && PeopleSystem.FindStudentRelation(s, z.id) is { } rel && !rel.protectedByPlayer)
            {
                rel.protectedByPlayer = true;
                RomanceSystem.OnProtectedNpc(s, z, rel);
            }
            RoomActs.Finish(s, Place, "inf_visit");
            return o;
        }

        // ---------- วัดตัว ----------

        static int Month(GameState s) => (s.clock.week - 1) / BodyDevelopmentSystem.WeeksPerMonth + 1;

        public static string MeasureBlocker(GameState s)
            => RoomActs.Bad(s, RoomSubZone.InfDesk) ? "game.inf.why.scale_broken" : Get(s).measuredMonth == Month(s) ? "game.inf.why.measured" : null;

        /// <summary>วัดส่วนสูงเดือนละครั้ง บอกว่าพักผ่อนกับออกกำลังพอไหม ไม่สัญญาว่าจะสูงขึ้นเท่าไร</summary>
        public static RoomOutcome Measure(GameState s)
        {
            var o = new RoomOutcome();
            var g = s.Me?.growth;
            if (MeasureBlocker(s) != null || g?.current == null) return o;
            var st = Get(s);
            float height = g.current.heightCm;
            float gain = st.lastHeight > 0f ? height - st.lastHeight : 0f;
            st.measuredMonth = Month(s);
            st.lastHeight = height;
            int samples = Math.Max(1, g.samples);
            bool rested = g.samples == 0 ? s.player.health - s.player.fatigue >= 10 : g.recoverySum / samples >= 0.1f;
            bool active = 2 * g.sports >= samples;
            o.Ok = true;
            o.Tone = rested && active ? 1 : 0;
            o.Text = gain >= 0.1f
                ? Loc.Format("game.inf.res.grew", height.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), gain.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
                : Loc.Format("game.inf.res.height", height.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            if (RoomActs.Good(s, RoomSubZone.InfDesk) || !(rested && active))
                o.Note = Loc.Get("game.inf.growth." + (rested && active ? "good" : rested ? "move" : active ? "rest" : "both"));
            RoomActs.Finish(s, Place, "inf_measure");
            return o;
        }

        // ---------- อาสาพยาบาล ----------

        public static string AideBlocker(GameState s) => RoomActs.Blocker(s, AideEnergy, slot: DaySlot.After, perWeek: "inf_aide");

        public static RoomOutcome Aide(GameState s)
        {
            var o = new RoomOutcome();
            if (AideBlocker(s) != null) return o;
            RoomActs.Pay(s, AideEnergy, 0, DaySlot.After, "inf_aide");
            RoomActs.Conduct(s, 2);
            RoomActs.Teacher(s, Nurse(s), 3, 0, o);
            o.Ok = true;
            o.Text = Loc.Get("game.inf.res.aide");
            RoomActs.Finish(s, Place, "inf_aide");
            return o;
        }
    }
}
