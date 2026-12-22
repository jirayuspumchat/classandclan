using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// เหตุการณ์ในห้องเรียนแบบโต้ตอบ (Study v4.5): สุ่มตอนกดปุ่ม "ต่อไป" ให้ผู้เล่นตัดสินใจก่อนสรุปผลเทิร์น
    /// - 5 สถานการณ์มาตรฐาน (~30% ต่อเทิร์น เว้นคูลดาวน์ 2 เทิร์น) ทั้งแบบตัวเลือกและแบบแถบเลื่อน 2–3 แถบ
    /// - เหตุการณ์ต่อเนื่องหายาก (~6%) กับเพื่อนร่วมห้องคนสำคัญ (tier 2) 3 ตอน ข้ามเทิร์น
    /// ผลทุกอย่างคำนวณเป็นตัวเลขจริง และสุ่มจากเมล็ดของเทิร์นนั้น (ปิดเกมแล้วเปิดใหม่ได้ผลเดิม)
    /// </summary>
    public static class ClassroomEventSystem
    {
        public const string ColdCall = "cold_call";
        public const string PopQuiz = "pop_quiz";
        public const string GroupCrisis = "group_crisis";
        public const string DrowsyNote = "drowsy_note";
        public const string Debate = "debate";
        public const string SeqRival = "seq_rival";

        public sealed class EventDef
        {
            public string Id;
            public string LocBase;                 // คีย์ข้อความ เช่น game.cev.cold_call หรือ game.cev.seq_rival.2
            public string[] Options = new string[0];
            public string[] Sliders = new string[0];
            public bool SumTo100;                  // แถบเลื่อนแบ่งน้ำหนักรวม 100%
            public bool IsSlider => Sliders.Length > 0;
        }

        static readonly EventDef[] Standard =
        {
            new EventDef { Id = ColdCall, LocBase = "game.cev." + ColdCall, Options = new[] { "self", "mate", "joke" } },
            new EventDef { Id = PopQuiz, LocBase = "game.cev." + PopQuiz, Sliders = new[] { "focus", "help", "rest" }, SumTo100 = true },
            new EventDef { Id = GroupCrisis, LocBase = "game.cev." + GroupCrisis, Sliders = new[] { "self", "delegate", "mediate" }, SumTo100 = true },
            new EventDef { Id = DrowsyNote, LocBase = "game.cev." + DrowsyNote, Options = new[] { "notes", "chat", "wash" } },
            new EventDef { Id = Debate, LocBase = "game.cev." + Debate, Sliders = new[] { "academic", "freedom" } },
        };

        static readonly string[][] RivalOptions =
        {
            new[] { "duel", "swap", "decline" },
            new[] { "warn", "exploit", "snack" },
            new[] { "all_in", "steady" },
        };

        public const int RivalSnackCost = 15;

        /// <summary>ผลเด่น 1 ช่องบนการ์ดสรุป: ป้ายสั้น + ค่า (ผลที่เหลือลงสถานะจริงแต่ไม่แสดง)</summary>
        public sealed class Highlight
        {
            public string Label;
            public string Value;
            public bool Positive;
            public double Weight;                  // ยิ่งมากยิ่งได้ขึ้นการ์ด
            public LineIconKind Icon = LineIconKind.Info; // ไอคอนเส้นบนช่องผล (ผู้ออกแบบขอ 2026-11-30)
        }

        public const int MaxHighlights = 3;

        public sealed class Outcome
        {
            public string Headline = "";
            public int Tone;                       // 1 ดี · 0 กลางๆ · -1 พลาด
            public readonly List<Highlight> Highlights = new List<Highlight>();
        }

        public static EventDef DefOf(PendingClassEvent ev)
        {
            if (ev == null) return null;
            if (ev.eventId == SeqRival)
            {
                int stage = Clamp(ev.seqStage, 1, 3);
                return new EventDef { Id = SeqRival, LocBase = "game.cev." + SeqRival + "." + stage, Options = RivalOptions[stage - 1] };
            }
            return Standard.FirstOrDefault(d => d.Id == ev.eventId);
        }

        public static PendingClassEvent Pending(GameState state)
        {
            var ev = state?.study?.classEvent;
            return ev != null && ev.active ? ev : null;
        }

        // ---------- สุ่มเหตุการณ์ตอนกด "ต่อไป" ----------

        /// <summary>คืน true เมื่อมีเหตุการณ์รอผู้เล่นตัดสินใจ (หน้าจอเปิดการ์ดเหตุการณ์ก่อนเดินเทิร์น)</summary>
        public static bool TryRoll(GameState state)
        {
            if (state?.clock == null || state.player == null || state.world?.students == null) return false;
            var st = StudyPlan.Ensure(state);
            if (st.classEvent.active) return true;
            if (TurnEngine.SeniorBreak(state)) return false;
            if (TurnEngine.SeniorEase(state) && new Random(unchecked(state.seed * 311 + state.clock.Turn * 7919)).Next(100) < 60) return false;   // ม.6 หลังยื่นพอร์ต เหตุการณ์ในห้องห่างลง
            if (st.pendingExamKind != StudyPlan.ExamNone || (st.pendingPromotion != null && st.pendingPromotion.active)) return false;

            int turnKey = state.clock.Turn + 1;
            int day = state.clock.day;
            var subjects = Enumerable.Range(0, GameCatalog.Subjects.Length)
                .Where(i => StudyPlan.HasClassOnDay(i, day) && st.stances[i] != StudyPlan.Skip)
                .ToList();
            if (subjects.Count == 0) return false;

            var rng = new Random(unchecked(state.seed * 7177 + turnKey * 92821));
            var seq = st.classSequence;

            // ตอนต่อไปของเหตุการณ์ต่อเนื่องมาก่อนเสมอเมื่อถึงกำหนด
            if (seq.active)
            {
                if (turnKey < seq.nextTurn) return RollStandard(state, st, subjects, turnKey, rng);
                if (!ValidMate(state, seq.mateId)) { seq.active = false; return false; }
                SetPending(st, SeqRival, seq.subject, seq.mateId, seq.stage, turnKey);
                SocialSystem.Ensure(state).lastMajorEventTurn = turnKey;
                return true;
            }

            if (turnKey >= st.classEventCooldownUntil && !SocialSystem.HasUrgentReactiveReady(state) && rng.Next(100) < GameCatalog.ClassRareChance)
            {
                var mate = PickRival(state, rng);
                if (mate != null)
                {
                    int subj = PickRivalSubject(state, mate, subjects);
                    st.classSequence = new ClassSequence { active = true, seqId = SeqRival, mateId = mate.id, subject = subj, stage = 1, nextTurn = turnKey };
                    SetPending(st, SeqRival, subj, mate.id, 1, turnKey);
                    SocialSystem.Ensure(state).lastMajorEventTurn = turnKey;
                    return true;
                }
            }
            return RollStandard(state, st, subjects, turnKey, rng);
        }

        static bool RollStandard(GameState state, StudyState st, List<int> subjects, int turnKey, Random rng)
        {
            if (turnKey < st.classEventCooldownUntil) return false;
            var soc = SocialSystem.Ensure(state);
            // ถ้านักเรียนมีเหตุการณ์ Reactive ด่วนรออยู่ (หนี้ค้าง/ครูเรียกคุย/พ่อแม่กดดัน/หมดไฟ) ให้หลีกทางให้เหตุการณ์สำคัญก่อน
            if (SocialSystem.HasUrgentReactiveReady(state)) return false;
            if (rng.Next(100) >= GameCatalog.ClassEventChance) return false;

            int subj = subjects[rng.Next(subjects.Count)];
            var unit = StudyPlan.CurrentUnitOf(state, subj);
            var weights = new List<(string id, int w)>
            {
                (ColdCall, 26),
                (PopQuiz, 22),
                (GroupCrisis, unit != null && unit.IsProjectUnit ? 26 : 12),
                (DrowsyNote, state.clock.day >= 1 || state.player.fatigue >= 50 || st.stances[subj] == StudyPlan.Nap ? 26 : 12),
                (Debate, subj == 0 || subj == 3 || subj == 4 ? 24 : 8),
            };
            // ใช้ Shuffle Bag กันออกซ้ำกับเหตุการณ์ห้องเรียนล่าสุด
            var filtered = weights.Where(w => !SocialSystem.IsEventRecentlyShown(state, "cev_" + w.id)).ToList();
            if (filtered.Count == 0) filtered = weights;
            int total = filtered.Sum(w => w.w), roll = rng.Next(total), acc = 0;
            string id = filtered[0].id;
            foreach (var w in filtered)
            {
                acc += w.w;
                if (roll < acc) { id = w.id; break; }
            }
            var mateRel = StudyPlan.SeatmateRelation(state);
            SetPending(st, id, subj, mateRel?.student ?? -1, 0, turnKey);
            soc.lastMajorEventTurn = turnKey;
            SocialSystem.RecordEventShown(state, "cev_" + id, 4);
            return true;
        }

        static void SetPending(StudyState st, string id, int subj, int mateId, int stage, int turnKey)
        {
            st.classEvent = new PendingClassEvent
            {
                active = true, eventId = id, subject = subj, mateId = mateId, seqStage = stage, turnKey = turnKey,
            };
        }

        static bool ValidMate(GameState state, int id) =>
            id >= 0 && id < state.world.students.Count && id != state.player.studentId;

        static Student PickRival(GameState state, Random rng)
        {
            var pool = state.world.students
                .Where(s => s != null && s.room == state.world.playerRoom && s.tier == 2 && s.id != state.player.studentId)
                .Where(s => PeopleSystem.FindStudentRelation(state, s.id)?.known == true)
                .OrderBy(s => s.id)
                .ToList();
            return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
        }

        static int PickRivalSubject(GameState state, Student mate, List<int> today)
        {
            int best = today[0], bestScore = -1;
            foreach (int i in today)
            {
                int sc = StudyPlan.NpcSubjectScore(state, mate, i);
                if (sc > bestScore) { bestScore = sc; best = i; }
            }
            return best;
        }

        // ---------- ข้อความบนการ์ด ----------

        public static string SubjectName(GameState state, PendingClassEvent ev) => StudyPlan.SubjectName(state, ev.subject);

        public static string TeacherName(GameState state, PendingClassEvent ev)
        {
            var t = StudyPlan.TeacherOf(state, GameCatalog.Subjects[Clamp(ev.subject, 0, GameCatalog.Subjects.Length - 1)]);
            return t != null ? GameText.TeacherName(t) : Loc.Get("game.cev.teacher_generic");
        }

        public static string MateName(GameState state, PendingClassEvent ev) =>
            ValidMate(state, ev.mateId) ? GameText.Nick(state.world.students[ev.mateId]) : Loc.Get("game.cev.mate_generic");

        /// <summary>ตัวเลือกที่กดได้ (เช่น ส่งซิกให้เพื่อนต้องมีเพื่อนข้างโต๊ะ · ซื้อขนมต้องมีเงิน)</summary>
        public static bool OptionEnabled(GameState state, PendingClassEvent ev, string opt)
        {
            if (ev == null) return false;
            if (ev.eventId == ColdCall && opt == "mate") return ValidMate(state, ev.mateId);
            if (ev.eventId == DrowsyNote && opt == "chat") return ValidMate(state, ev.mateId);
            if (ev.eventId == SeqRival && opt == "snack") return state.player.money >= RivalSnackCost;
            return true;
        }

        // ---------- ประมวลผล ----------

        /// <summary>ผลรวมที่จะลงสถานะจริง เก็บไว้ก่อนแล้วค่อยบันทึกพร้อมสร้างบรรทัดสรุปผล</summary>
        sealed class Fx
        {
            public int ClassX10, HwX10, Mastery, TeacherRespect, MateClose, MateRespect, Happiness, Fatigue, Conduct, Rep, Money;
            public bool TutorBuff, Guide;
            public readonly Dictionary<string, int> Skills = new Dictionary<string, int>();
            public void Skill(string id, int d) { Skills.TryGetValue(id, out int v); Skills[id] = v + d; }
        }

        public static Outcome ResolveChoice(GameState state, string optionId)
        {
            var ev = Pending(state);
            if (ev == null) return null;
            var def = DefOf(ev);
            if (def == null || def.IsSlider) return null;
            if (!def.Options.Contains(optionId) || !OptionEnabled(state, ev, optionId))
                optionId = def.Options.First(o => OptionEnabled(state, ev, o));

            var ctx = new Ctx(state, ev);
            var fx = new Fx();
            var o = new Outcome();
            if (ev.eventId == ColdCall)
            {
                ColdCallFx(ctx, optionId, fx, o);
                if (SocialSystem.ConsumeIntel(state, "pop_quiz_warn"))
                {
                    fx.ClassX10 += 10;
                    fx.Happiness += 3;
                    fx.TeacherRespect += 2;
                }
            }
            else if (ev.eventId == DrowsyNote) DrowsyFx(ctx, optionId, fx, o);
            else if (ev.eventId == SeqRival) RivalFx(ctx, optionId, fx, o);
            Finish(ctx, fx, o);
            return o;
        }

        public static Outcome ResolveSliders(GameState state, int[] values)
        {
            var ev = Pending(state);
            if (ev == null) return null;
            var def = DefOf(ev);
            if (def == null || !def.IsSlider) return null;
            var v = NormalizeSliders(def, values);

            var ctx = new Ctx(state, ev);
            var fx = new Fx();
            var o = new Outcome();
            if (ev.eventId == PopQuiz)
            {
                PopQuizFx(ctx, v, fx, o);
                if (SocialSystem.ConsumeIntel(state, "pop_quiz_warn"))
                {
                    fx.ClassX10 += 10;
                    fx.Mastery += 2;
                    fx.Happiness += 3;
                }
            }
            else if (ev.eventId == GroupCrisis) GroupFx(ctx, v, fx, o);
            else if (ev.eventId == Debate) DebateFx(ctx, v, fx, o);
            Finish(ctx, fx, o);
            return o;
        }

        /// <summary>ค่าตั้งต้นของแถบเลื่อน: แบ่งเท่ากันเมื่อรวม 100% · แถบอิสระเริ่มที่ 50</summary>
        public static int[] DefaultSliders(EventDef def)
        {
            int n = def.Sliders.Length;
            if (!def.SumTo100) return Enumerable.Repeat(50, n).ToArray();
            var v = Enumerable.Repeat(100 / n, n).ToArray();
            v[0] += 100 - v.Sum();
            return v;
        }

        public static int[] NormalizeSliders(EventDef def, int[] values)
        {
            int n = def.Sliders.Length;
            var v = Enumerable.Range(0, n).Select(i => values != null && i < values.Length ? Clamp(values[i], 0, 100) : 0).ToArray();
            if (!def.SumTo100) return v;
            int sum = v.Sum();
            if (sum <= 0) return DefaultSliders(def);
            var scaled = v.Select(x => (int)Math.Round(x * 100.0 / sum)).ToArray();
            scaled[Array.IndexOf(scaled, scaled.Max())] += 100 - scaled.Sum();
            return scaled;
        }

        /// <summary>เดินเทิร์นโดยไม่ได้เปิดการ์ด (เช่นเดินอัตโนมัติ): เลือกตัวเลือกแรกหรือแบ่งน้ำหนักเท่ากันให้</summary>
        public static void AutoResolvePending(GameState state)
        {
            var ev = Pending(state);
            if (ev == null) return;
            var def = DefOf(ev);
            if (def == null) { ev.active = false; return; }
            if (def.IsSlider) ResolveSliders(state, DefaultSliders(def));
            else ResolveChoice(state, ev.eventId == ColdCall ? "self" : def.Options[def.Options.Length - 1]);
        }

        sealed class Ctx
        {
            public readonly GameState State;
            public readonly PendingClassEvent Ev;
            public readonly StudyState St;
            public readonly int Subject;
            public readonly int Mastery;
            public readonly Teacher Teacher;
            public readonly bool Strict, Kind;
            public readonly Relation MateRel;
            public readonly Student Mate;
            public readonly Random Rng;

            public Ctx(GameState state, PendingClassEvent ev)
            {
                State = state;
                Ev = ev;
                St = state.study;
                Subject = Clamp(ev.subject, 0, GameCatalog.Subjects.Length - 1);
                Mastery = St.understanding[Subject];
                Teacher = StudyPlan.TeacherOf(state, GameCatalog.Subjects[Subject]);
                Strict = StudyPlan.IsStrict(Teacher);
                Kind = Teacher != null && (Teacher.temper == "kind" || Teacher.temper == "fresh");
                if (ValidMate(state, ev.mateId))
                {
                    Mate = state.world.students[ev.mateId];
                    MateRel = PeopleSystem.FindOrCreateStudentRelation(state, Mate);
                }
                Rng = new Random(unchecked(state.seed * 6007 + ev.turnKey * 3301 + ev.subject * 97 + ev.seqStage * 11));
            }

            public int SkillOf(string id)
            {
                int i = Array.IndexOf(GameCatalog.Skills, id);
                var sk = State.player.skills;
                return sk != null && i >= 0 && i < sk.Length ? sk[i] : 10;
            }

            public bool Roll(int chance) => Rng.Next(100) < Clamp(chance, 5, 95);
        }

        static void ColdCallFx(Ctx c, string opt, Fx fx, Outcome o)
        {
            if (opt == "self")
            {
                bool ok = c.Roll(c.Mastery + c.SkillOf("speech") / 4 - 5);
                if (ok) { fx.ClassX10 += 10; fx.TeacherRespect += 3; fx.Rep += 2; fx.Skill("speech", 1); }
                else { fx.ClassX10 -= 5; fx.Happiness -= 2; fx.TeacherRespect -= 1; }
                Head(o, "game.cev.cold_call.self." + (ok ? "ok" : "fail"), ok ? 1 : -1);
            }
            else if (opt == "mate")
            {
                int mateStudy = c.Mate?.study ?? 50;
                bool ok = c.Roll(30 + (c.MateRel?.close ?? 0) / 2 + (mateStudy - 50) / 2 - (c.Strict ? 15 : 0));
                if (ok) { fx.ClassX10 += 5; fx.MateClose += 3; }
                else if (c.Strict) { fx.ClassX10 -= 5; fx.Conduct -= 1; fx.TeacherRespect -= 2; }
                else { fx.Happiness -= 1; fx.MateClose += 1; }
                Head(o, "game.cev.cold_call.mate." + (ok ? "ok" : "fail"), ok ? 1 : -1);
            }
            else
            {
                bool ok = c.Roll(35 + c.SkillOf("cunning") / 2 + (c.Kind ? 15 : 0) - (c.Strict ? 25 : 0));
                if (ok) { fx.Happiness += 3; fx.Rep += 2; fx.MateClose += 1; fx.Skill("cunning", 1); }
                else { fx.TeacherRespect -= 3; fx.Conduct -= 2; fx.ClassX10 -= 5; }
                Head(o, "game.cev.cold_call.joke." + (ok ? "ok" : "fail"), ok ? 1 : -1);
            }
        }

        static void DrowsyFx(Ctx c, string opt, Fx fx, Outcome o)
        {
            if (opt == "notes")
            {
                fx.Fatigue += 7; fx.Happiness -= 2; fx.Mastery += 2; fx.ClassX10 += 5; fx.Guide = true;
                Head(o, "game.cev.drowsy_note.notes.ok", 1);
            }
            else if (opt == "chat")
            {
                var seat = StudyPlan.SeatOf(c.St.seatZone);
                bool caught = c.Roll(c.Strict ? seat.CatchChance + 15 : Math.Max(10, seat.CatchChance - 10));
                fx.MateClose += 3; fx.Happiness += 3;
                if (caught) { fx.Conduct -= 2; fx.TeacherRespect -= 3; fx.ClassX10 -= 5; fx.Happiness -= 4; }
                Head(o, "game.cev.drowsy_note.chat." + (caught ? "fail" : "ok"), caught ? -1 : 1);
            }
            else
            {
                fx.Fatigue -= 6; fx.ClassX10 -= 3;
                Head(o, "game.cev.drowsy_note.wash.ok", 0);
            }
        }

        static void PopQuizFx(Ctx c, int[] v, Fx fx, Outcome o)
        {
            int focus = v[0], help = v[1], rest = v[2];
            double skill = Math.Min(1.0, (c.Mastery + 10) / 100.0);
            fx.HwX10 += (int)Math.Round(15 * skill * focus / 100.0);
            fx.ClassX10 += (int)Math.Round(8 * skill * focus / 100.0);
            if (c.Mate != null)
            {
                fx.MateClose += (int)Math.Round(help / 20.0);
                fx.Rep += (int)Math.Round(help / 34.0);
            }
            bool caught = c.Strict && help >= 40 && c.Roll(help / 2);
            if (caught) { fx.Conduct -= 3; fx.TeacherRespect -= 3; fx.ClassX10 -= 5; }
            fx.Fatigue -= (int)Math.Round(rest / 10.0);
            fx.Happiness += (int)Math.Round(rest / 34.0);
            int tone = caught ? -1 : focus >= 50 && c.Mastery >= 50 ? 1 : 0;
            Head(o, caught ? "game.cev.pop_quiz.caught" : tone > 0 ? "game.cev.res.good" : "game.cev.res.mixed", tone);
        }

        static void GroupFx(Ctx c, int[] v, Fx fx, Outcome o)
        {
            int self = v[0], del = v[1], med = v[2];
            fx.ClassX10 += (int)Math.Round(10 * self / 100.0);
            fx.Fatigue += (int)Math.Round(self / 12.0);
            fx.Mastery += (int)Math.Round(self / 34.0);

            int lead = c.SkillOf("leadership");
            bool leadOk = lead >= 30 || c.Roll(lead + 20);
            if (leadOk)
            {
                fx.ClassX10 += (int)Math.Round(8 * del / 100.0);
                fx.Rep += (int)Math.Round(del / 34.0);
            }
            else
            {
                fx.MateClose -= (int)Math.Round(del / 34.0);
                if (del >= 30) fx.Happiness -= 1;
            }
            if (del >= 40) fx.Skill("leadership", 1);

            fx.MateClose += (int)Math.Round(med / 25.0);
            fx.Happiness += (int)Math.Round(med / 50.0);
            bool unfinished = med >= 60 && self < 20;
            if (unfinished) fx.ClassX10 -= 3;
            if (med >= 40) fx.Skill("speech", 1);

            int tone = unfinished || (!leadOk && del >= 50) ? -1 : self + (leadOk ? del : 0) >= 60 ? 1 : 0;
            Head(o, tone > 0 ? "game.cev.res.good" : tone < 0 ? "game.cev.group_crisis.messy" : "game.cev.res.mixed", tone);
        }

        static void DebateFx(Ctx c, int[] v, Fx fx, Outcome o)
        {
            int acad = v[0], free = v[1];
            fx.TeacherRespect += (int)Math.Round(acad / 34.0);
            fx.ClassX10 += (int)Math.Round(6 * acad / 100.0) + (int)Math.Round(4 * (acad + free) / 200.0);
            fx.Rep += (int)Math.Round(free / 34.0);
            fx.MateClose += (int)Math.Round(free / 50.0);
            fx.Fatigue += (int)Math.Round((acad + free) / 40.0);
            bool clash = c.Strict && free > acad + 30;
            if (clash) fx.TeacherRespect -= 2;
            if (acad + free >= 120) fx.Skill("speech", 1);
            int tone = clash ? -1 : acad + free >= 100 ? 1 : 0;
            Head(o, clash ? "game.cev.debate.clash" : tone > 0 ? "game.cev.res.good" : "game.cev.res.mixed", tone);
        }

        static void RivalFx(Ctx c, string opt, Fx fx, Outcome o)
        {
            var seq = c.St.classSequence;
            int stage = Clamp(c.Ev.seqStage, 1, 3);
            int turnKey = c.Ev.turnKey;
            if (seq.choices == null) seq.choices = "";
            seq.choices += (seq.choices.Length > 0 ? "," : "") + opt;

            if (stage == 1)
            {
                if (opt == "decline")
                {
                    fx.MateRespect -= 2; fx.Happiness += 1;
                    seq.active = false;
                    Head(o, "game.cev.seq_rival.1.decline", 0);
                    return;
                }
                if (opt == "duel") { seq.points += 2; fx.MateRespect += 3; }
                else { seq.points += 1; fx.MateClose += 4; fx.Guide = true; }
                Head(o, "game.cev.seq_rival.1." + opt, 1);
                seq.stage = 2;
                seq.nextTurn = turnKey + 2 + c.Rng.Next(2);
                return;
            }
            if (stage == 2)
            {
                if (opt == "warn") { seq.points += 1; fx.MateClose += 3; fx.MateRespect += 2; }
                else if (opt == "exploit") { seq.points += 2; fx.Conduct -= 1; }
                else { fx.Money -= RivalSnackCost; fx.MateClose += 4; fx.Happiness += 1; }
                Head(o, "game.cev.seq_rival.2." + opt, opt == "exploit" ? 0 : 1);
                seq.stage = 3;
                seq.nextTurn = turnKey + 2 + c.Rng.Next(2);
                return;
            }

            // ตอนจบ: วัดผลจริงจากความเข้าใจวิชา + แต้มสะสมจากการตัดสินใจ
            bool allIn = opt == "all_in";
            int mine = c.Mastery + seq.points * (allIn ? 5 : 3) + c.Rng.Next(-8, 9);
            int theirs = c.Mate != null ? StudyPlan.NpcSubjectScore(c.State, c.Mate, c.Subject) + c.Rng.Next(-8, 9) : 60;
            if (allIn) fx.Fatigue += 6;
            bool swapped = seq.choices.Split(',').Contains("swap");
            bool exploited = seq.choices.Split(',').Contains("exploit");
            bool win = mine >= theirs;
            if (win) { fx.Rep += 3; fx.MateRespect += 5; fx.ClassX10 += 10; fx.Happiness += 3; }
            else { fx.Happiness -= 2; fx.MateRespect += 1; }
            if (swapped) { fx.MateClose += win ? 5 : 3; fx.TutorBuff = true; }
            if (exploited && !win) fx.MateClose -= 3;
            seq.active = false;
            Head(o, "game.cev.seq_rival.3." + (win ? "win" : "lose") + (swapped ? "_friends" : ""), win ? 1 : swapped ? 0 : -1);
        }

        static void Head(Outcome o, string key, int tone)
        {
            o.Headline = key;
            o.Tone = tone;
        }

        static void Finish(Ctx c, Fx fx, Outcome o)
        {
            var state = c.State;
            var st = c.St;
            var p = state.player;
            int subj = c.Subject;
            if (fx.ClassX10 != 0)
            {
                StudyPlan.AddClassScoreX10(st, subj, fx.ClassX10);
                Hl(o, Math.Abs(fx.ClassX10), Loc.Get("game.cev.hl.class"), SignedX10(fx.ClassX10), fx.ClassX10 > 0, LineIconKind.ExamPaper);
            }
            if (fx.HwX10 != 0)
            {
                StudyPlan.AddHwScoreX10(st, subj, fx.HwX10);
                Hl(o, Math.Abs(fx.HwX10), Loc.Get("game.cev.hl.hw"), SignedX10(fx.HwX10), fx.HwX10 > 0, LineIconKind.Pencil);
            }
            if (fx.Mastery != 0)
            {
                StudyPlan.AddSubjectScore(state, subj, fx.Mastery);
                Hl(o, Math.Abs(fx.Mastery) * 2, Loc.Get("game.cev.hl.mastery"), Signed(fx.Mastery), fx.Mastery > 0, LineIconKind.Book);
            }
            if (fx.Guide)
            {
                var unit = StudyPlan.CurrentUnitOf(state, subj);
                if (unit != null && !st.studiedUnitGuides.Contains(unit.Id)) st.studiedUnitGuides.Add(unit.Id);
                Hl(o, 6, Loc.Get("game.cev.hl.guide"), Loc.Get("game.cev.hl.gained"), true, LineIconKind.Flag);
            }
            if (fx.TeacherRespect != 0 && c.Teacher != null)
            {
                var trel = PeopleSystem.FindOrCreateTeacherRelation(state, c.Teacher);
                if (trel != null) trel.respect = Clamp(trel.respect + fx.TeacherRespect, 0, 100);
                Hl(o, Math.Abs(fx.TeacherRespect) * 2, Loc.Get("game.cev.hl.teacher"), Signed(fx.TeacherRespect), fx.TeacherRespect > 0, LineIconKind.GraduationCap);
            }
            if (c.MateRel != null && (fx.MateClose != 0 || fx.MateRespect != 0))
            {
                SocialSystem.AddClose(c.MateRel, fx.MateClose);
                c.MateRel.respect = Clamp(c.MateRel.respect + fx.MateRespect, 0, 100);
                c.MateRel.lastTalkTurn = state.clock.Turn;
                string nick = GameText.Nick(c.Mate);
                if (fx.MateClose != 0) Hl(o, Math.Abs(fx.MateClose) * 1.5, Loc.Format("game.cev.hl.mate_close", nick), Signed(fx.MateClose), fx.MateClose > 0, LineIconKind.Users);
                if (fx.MateRespect != 0) Hl(o, Math.Abs(fx.MateRespect) * 1.5, Loc.Format("game.cev.hl.mate_respect", nick), Signed(fx.MateRespect), fx.MateRespect > 0, LineIconKind.Users);
            }
            if (fx.Rep != 0 && state.Me != null && p.reputation != null)
            {
                int g = state.Me.group;
                if (g >= 0 && g < CreationCatalog.Groups.Length && g < p.reputation.Length)
                    p.reputation[g] = Clamp(p.reputation[g] + fx.Rep, 0, 100);
                Hl(o, Math.Abs(fx.Rep) * 1.5, Loc.Get("game.cev.hl.rep"), Signed(fx.Rep), fx.Rep > 0, LineIconKind.Star);
            }
            if (fx.Happiness != 0)
            {
                int hapApplied = TurnEngine.AddHappiness(p, fx.Happiness);
                if (hapApplied != 0)
                    Hl(o, Math.Abs(hapApplied), Loc.Get("game.cev.hl.happiness"), Signed(hapApplied), hapApplied > 0, LineIconKind.Smile);
            }
            if (fx.Fatigue != 0)
            {
                p.fatigue = Clamp(p.fatigue + fx.Fatigue, 0, 100);
                Hl(o, Math.Abs(fx.Fatigue) * 0.5, Loc.Get("game.cev.hl.fatigue"), fx.Fatigue > 0 ? "▲" : "▼", fx.Fatigue < 0, LineIconKind.Bolt);
            }
            if (fx.Conduct != 0)
            {
                p.conduct = Clamp(p.conduct + fx.Conduct, 0, 100);
                Hl(o, Math.Abs(fx.Conduct) * 2, Loc.Get("game.cev.hl.conduct"), Signed(fx.Conduct), fx.Conduct > 0, LineIconKind.Shield);
            }
            if (fx.Money != 0)
            {
                p.money = Math.Max(0, p.money + fx.Money);
                Hl(o, Math.Abs(fx.Money) / 5.0, Loc.Get("game.cev.hl.money"), Signed(fx.Money) + Loc.Get("game.baht"), fx.Money > 0, LineIconKind.Coin);
            }
            foreach (var kv in fx.Skills)
            {
                if (kv.Value == 0) continue;
                StudyPlan.AddPlayerSkill(state, kv.Key, kv.Value);
                Hl(o, Math.Abs(kv.Value) * 3, Loc.Get("game.cev.skill." + kv.Key), Signed(kv.Value), kv.Value > 0, SkillIcon(kv.Key));
            }
            if (fx.TutorBuff)
            {
                st.tutorBuffWeek[subj] = state.clock.week;
                Hl(o, 8, Loc.Get("game.cev.hl.tutor"), Loc.Get("game.cev.hl.gained"), true, LineIconKind.Users);
            }

            // เหลือไฮไลต์บนการ์ดแค่ 3 ช่องที่ส่งผลมากที่สุด ผลที่เหลือลงสถานะไปแล้วแต่ไม่แสดง
            var top = o.Highlights.Select((h, i) => (h, i)).OrderByDescending(x => x.h.Weight).ThenBy(x => x.i)
                .Take(MaxHighlights).Select(x => x.h).ToList();
            o.Highlights.Clear();
            o.Highlights.AddRange(top);

            string title = c.Ev.eventId == SeqRival ? "game.cev." + SeqRival + "." + Clamp(c.Ev.seqStage, 1, 3) + ".title" : "game.cev." + c.Ev.eventId + ".title";
            TurnEngine.AddFeed(state, o.Tone > 0 ? "Star" : o.Tone < 0 ? "BookWarn" : "Info",
                o.Tone > 0 ? "game.feed.cev.good" : o.Tone < 0 ? "game.feed.cev.bad" : "game.feed.cev.mixed",
                "k:" + title, "k:game.subject." + GameCatalog.Subjects[subj]);

            c.Ev.active = false;
            st.classEventCooldownUntil = c.Ev.turnKey + 1 + GameCatalog.ClassEventCooldownTurns;
            StudyPlan.RefreshStudyEnergy(state);
            StudyPlan.SyncStudy(state);
        }

        static void Hl(Outcome o, double weight, string label, string value, bool positive, LineIconKind icon = LineIconKind.Info) =>
            o.Highlights.Add(new Highlight { Label = label, Value = value, Positive = positive, Weight = weight, Icon = icon });

        static LineIconKind SkillIcon(string skill) =>
            skill == "speech" ? LineIconKind.Mic
            : skill == "leadership" ? LineIconKind.Flag
            : skill == "sports" ? LineIconKind.Trophy
            : skill == "arts" ? LineIconKind.Palette
            : LineIconKind.Search;

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        static string SignedX10(int x10)
        {
            string abs = (Math.Abs(x10) / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return (x10 >= 0 ? "+" : "-") + abs;
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
