using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    public sealed class TraceChoiceDef
    {
        public int Index, Energy, Money;
        public bool HasCheck;
        public string LabelKey;
    }

    public sealed class TraceOutcome
    {
        public bool Ok, CheckPassed;
        public string HeadlineKey = "";
        public Student Actor, Rival;
        public int ActorClose, ActorTrust, ActorRespect, ActorHate;
        public int RivalClose, RivalHate;
        public int MasterySubject = -1, MasteryDelta, StudyDelta, StudyEnergyDelta;
        public int SkillIdx = -1, SkillDelta;
        public int RepTeacher, RepClass, Suspicion, FundDelta, ConditionDelta;
    }

    /// <summary>
    /// ระบบร่องรอยสดและสถานการณ์จริงบนสิ่งของในห้องเรียน (v2.0 Living Classroom)
    /// ทุกเทิร์นจะเกิด 2–4 เหตุการณ์สดบนสิ่งของ โดยผูกกับ NPC จริงในห้อง ปฏิทินสอบ งานค้าง และสภาพโซนห้องเรียน
    /// ไม่หักโควต้าโต้ตอบปกติ แต่มีข้อแลกเปลี่ยน การเช็กทักษะ และผลกระทบต่อความสัมพันธ์/ระบบหลักอย่างจริงจัง
    /// </summary>
    public static class RoomLiveSystem
    {
        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)a * 40503u ^ (uint)b * 2246822519u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return h;
            }
        }

        internal static uint TraceHash(GameState s, int salt) => Hash(s.seed ^ 0x71E, s.clock.Turn, salt);

        public static List<RoomLiveTrace> EnsureTraces(GameState s, RoomInventory inv = null)
        {
            // เหตุการณ์สดเกิดเฉพาะในห้องของผู้เล่น ห้องคนอื่นที่เดินดูอยู่ไม่มี
            if (inv == null && RoomItemSystem.Visiting(s)) return new List<RoomLiveTrace>();
            if (inv == null && CommonRoomSystem.Focused(s)) return CommonRoomSystem.EnsureTraces(s, RoomItemSystem.Ensure(s));
            inv ??= RoomItemSystem.Ensure(s);
            if (inv == null || s?.clock == null) return new List<RoomLiveTrace>();
            inv.liveTraces ??= new List<RoomLiveTrace>();
            int turn = s.clock.Turn;
            if (inv.liveTraceTurn == turn) return inv.liveTraces;

            inv.liveTraceTurn = turn;
            inv.liveTraces.Clear();
            var peers = SocialSystem.ActiveClassmates(s);
            if (peers == null || peers.Count == 0) return inv.liveTraces;

            var usedItems = new HashSet<string>();
            int salt = 1;
            int NextIdx(int count) => count <= 0 ? 0 : (int)(Hash(s.seed ^ 0x71E, turn, salt++) % (uint)count);

            Student PickPeer(Func<Student, bool> pred = null, int excludeId = -1)
            {
                var pool = peers.Where(z => z != null && z.id != excludeId && (pred == null || pred(z))).ToList();
                if (pool.Count == 0) pool = peers.Where(z => z != null && z.id != excludeId).ToList();
                return pool.Count == 0 ? null : pool[NextIdx(pool.Count)];
            }

            void Add(string id, string itemId, int actorId, int rivalId = -1, int unit = -1)
            {
                if (string.IsNullOrEmpty(itemId) || !usedItems.Add(itemId)) return;
                inv.liveTraces.Add(new RoomLiveTrace
                {
                    id = id, itemId = itemId, unit = unit, actorId = actorId, rivalId = rivalId,
                    turnCreated = turn, resolved = false,
                });
            }

            // 1. ถ้ามีของที่พังเพราะฝีมือ NPC จริงในห้อง -> โชว์ร่องรอยผู้ก่อเหตุให้ไปเคลียร์!
            foreach (var x in inv.items)
            {
                if (RoomItemSystem.HasUnits(x))
                {
                    for (int u = 0; u < x.units.Count; u++)
                    {
                        var culpritCause = x.units[u].causes?.FirstOrDefault(k => k.culpritId >= 0);
                        if (culpritCause != null)
                        {
                            Add("culprit_vandal", x.id, culpritCause.culpritId, x.units[u].studentId, u);
                            break;
                        }
                    }
                }
                else
                {
                    var culpritCause = x.causes?.FirstOrDefault(k => k.culpritId >= 0);
                    if (culpritCause != null)
                    {
                        Add("culprit_vandal", x.id, culpritCause.culpritId);
                        break;
                    }
                }
                if (inv.liveTraces.Count >= 1) break;
            }

            // 2. เพื่อนในห้องที่กำลังเครียดหรือมีปัญหา -> เหตุการณ์ช่วยเหลือที่กล่องปฐมพยาบาล/ทิชชู
            var stressed = peers.OrderByDescending(z => z.stress + (!string.IsNullOrEmpty(z.problem) ? 25 : 0)).FirstOrDefault();
            if (stressed != null && (stressed.stress >= 45 || !string.IsNullOrEmpty(stressed.problem) || NextIdx(100) < 40))
            {
                string item = NextIdx(2) == 0 ? "first_aid_box" : "hygiene_kit";
                Add("mate_crisis", item, stressed.id);
            }

            // 3. ช่วงมีการบ้านค้าง หรือช่วงสัปดาห์สอบ (W8-10, W18-20) -> เหตุการณ์การเรียน
            int wInTerm = ((s.clock.week - 1) % GameCatalog.TermWeeks) + 1;
            bool examWeek = wInTerm == 8 || wInTerm == 9 || wInTerm == 10 || wInTerm == 18 || wInTerm == 19 || wInTerm == 20;
            bool hasPendingHw = s.study?.tasks != null && s.study.tasks.Any(t => t != null && !t.waitingGrade && !t.isRemedial);
            if (hasPendingHw && NextIdx(100) < 65)
            {
                var nerd = PickPeer(z => z.study >= 65);
                if (nerd != null) Add("hw_opportunity", "homework_tray", nerd.id);
            }
            else if (examWeek || NextIdx(100) < 40)
            {
                var nerd = PickPeer(z => z.study >= 65);
                if (nerd != null) Add("exam_notes", NextIdx(2) == 0 ? "board" : "bookshelf", nerd.id);
            }

            // 4. เติมร่องรอยสังคม/ดราม่าห้องเรียนให้ครบอย่างน้อย 3 จุดต่อเทิร์น (ไม่ซ้ำชิ้น)
            int targetCount = examWeek ? 4 : 3;
            int wallScore = RoomPillarSystem.ZoneScore(s, RoomSubZone.Wall);
            int entScore = RoomPillarSystem.ZoneScore(s, RoomSubZone.Entrance);
            var candidates = new List<string> { "ac_debate", "secret_note", "duty_dispute", "fund_mismatch", "rumor_flyer" };
            // วันเวรของผู้เล่นมีเหตุการณ์ของตัวเอง (DutyEventSystem)
            if (ClassDutySystem.IsToday(s)) candidates.Remove("duty_dispute");
            if (wallScore < 50 || entScore < 50) candidates.Insert(0, "rumor_flyer");

            int guard = 0;
            while (inv.liveTraces.Count < targetCount && candidates.Count > 0 && guard++ < 12)
            {
                int pick = NextIdx(candidates.Count);
                string kind = candidates[pick];
                candidates.RemoveAt(pick);
                switch (kind)
                {
                    case "ac_debate":
                    {
                        var a = PickPeer();
                        var b = PickPeer(z => a == null || z.group != a.group, a?.id ?? -1);
                        if (a != null && b != null)
                        {
                            string it = NextIdx(3) == 0 ? "ac_unit" : NextIdx(2) == 0 ? "ceiling_fans" : "curtains";
                            Add("ac_debate", it, a.id, b.id);
                        }
                        break;
                    }
                    case "secret_note":
                    {
                        var closeMate = PickPeer(z => (PeopleSystem.FindStudentRelation(s, z.id)?.close ?? 0) >= 20 || z.crushId == s.player.studentId);
                        if (closeMate != null)
                        {
                            var desks = inv.items.Find(i => i.id == "student_desks");
                            int mySeat = desks != null ? RoomItemEffects.MyUnit(s, desks) : -1;
                            if (mySeat >= 0 && NextIdx(2) == 0)
                                Add("secret_note", "student_desks", closeMate.id, -1, mySeat);
                            else
                                Add("secret_note", "desk_drawers", closeMate.id);
                        }
                        break;
                    }
                    case "rumor_flyer":
                    {
                        var victim = PickPeer();
                        var bully = PickPeer(z => z.bullyArchetype > 0, victim?.id ?? -1);
                        if (victim != null && bully != null) Add("rumor_flyer", "notice_board", victim.id, bully.id);
                        break;
                    }
                    case "fund_mismatch":
                    {
                        if (inv.classFund >= 50)
                        {
                            var suspect = PickPeer();
                            if (suspect != null) Add("fund_mismatch", "class_fund_box", suspect.id);
                        }
                        break;
                    }
                    case "duty_dispute":
                    {
                        var a = PickPeer();
                        var b = PickPeer(null, a?.id ?? -1);
                        if (a != null && b != null) Add("duty_dispute", NextIdx(2) == 0 ? "duty_chart" : "brooms", a.id, b.id);
                        break;
                    }
                }
            }

            return inv.liveTraces;
        }

        public static List<RoomLiveTrace> ActiveTraces(GameState s)
            => EnsureTraces(s).Where(t => t != null && !t.resolved).ToList();

        public static bool HasActiveTrace(GameState s, string itemId, int unit = -1)
            => ActiveTraces(s).Any(t => t.itemId == itemId && (unit < 0 || t.unit < 0 || t.unit == unit));

        public static RoomLiveTrace TraceOn(GameState s, string itemId, int unit = -1)
            => ActiveTraces(s).FirstOrDefault(t => t.itemId == itemId && (t.unit < 0 || t.unit == unit));

        public static List<TraceChoiceDef> ChoicesFor(RoomLiveTrace trace)
        {
            if (trace == null) return new List<TraceChoiceDef>();
            switch (trace.id)
            {
                case "secret_note":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 1, LabelKey = "trace.secret_note.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 0, LabelKey = "trace.secret_note.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 0, LabelKey = "trace.secret_note.c2" },
                    };
                case "mate_crisis":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 2, LabelKey = "trace.mate_crisis.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 1, LabelKey = "trace.mate_crisis.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 0, LabelKey = "trace.mate_crisis.c2" },
                    };
                case "hw_opportunity":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 2, LabelKey = "trace.hw_opportunity.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 0, HasCheck = true, LabelKey = "trace.hw_opportunity.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 1, LabelKey = "trace.hw_opportunity.c2" },
                    };
                case "ac_debate":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 0, LabelKey = "trace.ac_debate.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 0, LabelKey = "trace.ac_debate.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 1, HasCheck = true, LabelKey = "trace.ac_debate.c2" },
                    };
                case "rumor_flyer":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 1, LabelKey = "trace.rumor_flyer.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 1, HasCheck = true, LabelKey = "trace.rumor_flyer.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 0, LabelKey = "trace.rumor_flyer.c2" },
                    };
                case "fund_mismatch":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 2, HasCheck = true, LabelKey = "trace.fund_mismatch.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 0, Money = 30, LabelKey = "trace.fund_mismatch.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 0, LabelKey = "trace.fund_mismatch.c2" },
                    };
                case "culprit_vandal":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 1, HasCheck = true, LabelKey = "trace.culprit_vandal.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 0, LabelKey = "trace.culprit_vandal.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 1, LabelKey = "trace.culprit_vandal.c2" },
                    };
                case "exam_notes":
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 2, LabelKey = "trace.exam_notes.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 1, LabelKey = "trace.exam_notes.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 1, LabelKey = "trace.exam_notes.c2" },
                    };
                default: // duty_dispute
                    return new List<TraceChoiceDef>
                    {
                        new TraceChoiceDef { Index = 0, Energy = 2, LabelKey = "trace.duty_dispute.c0" },
                        new TraceChoiceDef { Index = 1, Energy = 0, LabelKey = "trace.duty_dispute.c1" },
                        new TraceChoiceDef { Index = 2, Energy = 1, HasCheck = true, LabelKey = "trace.duty_dispute.c2" },
                    };
            }
        }

        public static string Blocker(GameState s, RoomLiveTrace trace, int choiceIndex)
        {
            if (trace == null || trace.resolved || s?.player == null) return "game.room.why.none";
            var inv = RoomItemSystem.Ensure(s);
            if (inv != null && inv.pendingWitness >= 0) return "game.room.why.witness";
            var c = ChoicesFor(trace).FirstOrDefault(x => x.Index == choiceIndex);
            if (c == null) return "game.room.why.none";
            if (s.player.energy < c.Energy) return "game.room.why.energy";
            if (s.player.money < c.Money) return "game.room.why.money";
            return null;
        }

        /// <summary>
        /// ข้อที่ระบบเลือกแทนเมื่อผู้เล่นเห็นเหตุการณ์แล้วปิดแผ่นไปโดยไม่เลือก:
        /// สุ่มแบบคงที่ตาม seed เฉพาะข้อที่ผู้เล่นจ่ายพลังงานและเงินไหว · ไม่มีข้อที่ทำได้ = -1
        /// </summary>
        public static int AutoChoice(GameState s, RoomLiveTrace trace)
        {
            var ok = ChoicesFor(trace).Where(c => Blocker(s, trace, c.Index) == null).ToList();
            if (ok.Count == 0) return -1;
            uint h = Hash(s.seed ^ 0xA7C0, s.clock.Turn, (trace.actorId + 1) * 31 + (trace.id ?? "").Length);
            return ok[(int)(h % (uint)ok.Count)].Index;
        }

        static int Skill(GameState s, int idx)
            => s?.player?.skills != null && idx >= 0 && idx < s.player.skills.Length ? s.player.skills[idx] : 0;

        static void AddSkill(GameState s, int idx, int delta, TraceOutcome o)
        {
            if (s?.player?.skills == null || idx < 0 || idx >= s.player.skills.Length || delta == 0) return;
            int b = s.player.skills[idx];
            s.player.skills[idx] = Clamp(b + delta);
            o.SkillIdx = idx;
            o.SkillDelta = s.player.skills[idx] - b;
        }

        static void AddMastery(GameState s, int delta, TraceOutcome o)
        {
            if (s?.study?.understanding == null || s.study.understanding.Length == 0 || delta == 0) return;
            int w = 0;
            for (int i = 1; i < s.study.understanding.Length; i++)
                if (s.study.understanding[i] < s.study.understanding[w]) w = i;
            int b = s.study.understanding[w];
            s.study.understanding[w] = Clamp(b + delta);
            o.MasterySubject = w;
            o.MasteryDelta = s.study.understanding[w] - b;
        }

        static void AddRep(GameState s, int group, int delta, TraceOutcome o)
        {
            if (s?.player?.reputation == null || group < 0 || group >= s.player.reputation.Length || delta == 0) return;
            int b = s.player.reputation[group];
            s.player.reputation[group] = Clamp(b + delta);
            if (group == GameCatalog.TeacherGroup) o.RepTeacher = s.player.reputation[group] - b;
            else o.RepClass = s.player.reputation[group] - b;
        }

        public static TraceOutcome TryResolve(GameState s, RoomLiveTrace trace, int choiceIndex)
        {
            var o = new TraceOutcome();
            if (Blocker(s, trace, choiceIndex) != null) return o;
            var inv = RoomItemSystem.Ensure(s);
            var p = s.player;
            var c = ChoicesFor(trace).First(x => x.Index == choiceIndex);
            p.energy = Math.Max(0, p.energy - c.Energy);
            p.money -= c.Money;
            trace.resolved = true;
            o.Ok = true;

            var actor = s.world.students.Find(z => z != null && z.id == trace.actorId);
            var rival = trace.rivalId >= 0 ? s.world.students.Find(z => z != null && z.id == trace.rivalId) : null;
            o.Actor = actor;
            o.Rival = rival;
            var relA = actor != null ? PeopleSystem.FindOrCreateStudentRelation(s, actor) : null;
            var relR = rival != null ? PeopleSystem.FindOrCreateStudentRelation(s, rival) : null;
            int myGroup = s.Me != null && s.Me.group >= 0 && s.Me.group < GameCatalog.TeacherGroup ? s.Me.group : 0;

            void ModA(int close = 0, int trust = 0, int resp = 0, int hate = 0)
            {
                if (relA == null) return;
                if (close != 0) { int b = relA.close; relA.close = Clamp(b + close); if (relA.close > relA.peakClose) relA.peakClose = relA.close; o.ActorClose += relA.close - b; }
                if (trust != 0) { int b = relA.trust; relA.trust = Clamp(b + trust); if (relA.trust > relA.peakTrust) relA.peakTrust = relA.trust; o.ActorTrust += relA.trust - b; }
                if (resp != 0) { int b = relA.respect; relA.respect = Clamp(b + resp); if (relA.respect > relA.peakRespect) relA.peakRespect = relA.respect; o.ActorRespect += relA.respect - b; }
                if (hate != 0) { int b = relA.hate; relA.hate = Clamp(b + hate); if (relA.hate > relA.peakHate) relA.peakHate = relA.hate; o.ActorHate += relA.hate - b; }
                if (actor != null)
                {
                    if (hate > 0) NpcLifeSystem.ApplyInteraction(s, actor, -3, 3);
                    else { NpcLifeSystem.ApplyInteraction(s, actor, 3, -3); CliqueSystem.TouchPlayerCliqueInteraction(s, actor, 1); }
                }
            }
            void ModR(int close = 0, int hate = 0)
            {
                if (relR == null) return;
                if (close != 0) { int b = relR.close; relR.close = Clamp(b + close); if (relR.close > relR.peakClose) relR.peakClose = relR.close; o.RivalClose += relR.close - b; }
                if (hate != 0) { int b = relR.hate; relR.hate = Clamp(b + hate); if (relR.hate > relR.peakHate) relR.peakHate = relR.hate; o.RivalHate += relR.hate - b; }
            }

            uint roll = Hash(s.seed ^ 0x9C3, s.clock.Turn, choiceIndex * 131 + trace.itemId.Length * 17);
            bool Pass(int chance) => (int)(roll % 100u) < Clamp(chance, 15, 92);

            o.HeadlineKey = "trace." + trace.id + ".r" + choiceIndex;

            switch (trace.id)
            {
                case "secret_note":
                    if (choiceIndex == 0) { ModA(close: 3, trust: 2); TurnEngine.AddHappiness(p, 2); }
                    else if (choiceIndex == 1) { if (relA != null) relA.sharedSecret = true; ModA(trust: 3); AddSkill(s, 4, 1, o); }
                    else { p.recognition = Clamp(p.recognition + 2); AddSkill(s, 4, 1, o); ModA(trust: -4, hate: 4); }
                    break;

                case "mate_crisis":
                    if (choiceIndex == 0)
                    {
                        if (relA != null) relA.helpedInCrisis = true;
                        ModA(close: 4, trust: 4);
                        if (actor != null) NpcLifeSystem.ApplyInteraction(s, actor, 6, -12);
                        p.conduct = Clamp(p.conduct + 1);
                    }
                    else if (choiceIndex == 1) { ModA(close: 2, trust: 1); }
                    else { p.fatigue = Clamp(p.fatigue - 1); }
                    break;

                case "hw_opportunity":
                    if (choiceIndex == 0) { AddMastery(s, 3, o); ModA(close: 2, resp: 1); }
                    else if (choiceIndex == 1)
                    {
                        bool ok = Pass(40 + Skill(s, 4) / 2);
                        o.CheckPassed = ok;
                        AddMastery(s, 2, o);
                        int sb = p.suspicion;
                        HostilitySystem.AddSuspicion(s, ok ? 3 : 7, null);
                        o.Suspicion = p.suspicion - sb;
                        if (!ok) { ModA(hate: 3, trust: -3); o.HeadlineKey = "trace.hw_opportunity.r1_fail"; }
                    }
                    else { p.conduct = Clamp(p.conduct + 1); ModA(trust: 2); AddRep(s, GameCatalog.TeacherGroup, 1, o); }
                    break;

                case "ac_debate":
                    if (choiceIndex == 0) { ModA(close: 3); ModR(close: -2, hate: 2); AddRep(s, actor?.group ?? myGroup, 1, o); }
                    else if (choiceIndex == 1) { ModR(close: 3); ModA(close: -2, hate: 2); AddRep(s, rival?.group ?? myGroup, 1, o); }
                    else
                    {
                        bool ok = Pass(35 + (Skill(s, 0) + Skill(s, 1)) / 3);
                        o.CheckPassed = ok;
                        if (ok) { ModA(close: 2, resp: 1); ModR(close: 2); AddSkill(s, 1, 2, o); p.recognition = Clamp(p.recognition + 2); }
                        else { TurnEngine.AddHappiness(p, -1); ModA(hate: 1); o.HeadlineKey = "trace.ac_debate.r2_fail"; }
                    }
                    break;

                case "rumor_flyer":
                    if (choiceIndex == 0)
                    {
                        if (relA != null) relA.protectedByPlayer = true;
                        ModA(close: 4, trust: 3);
                        ModR(hate: 2);
                        p.conduct = Clamp(p.conduct + 1);
                    }
                    else if (choiceIndex == 1)
                    {
                        bool ok = Pass(35 + Skill(s, 4) / 2);
                        o.CheckPassed = ok;
                        if (ok) { AddSkill(s, 4, 2, o); ModA(resp: 2, trust: 2); ModR(hate: 3); }
                        else { o.HeadlineKey = "trace.rumor_flyer.r1_fail"; }
                    }
                    else
                    {
                        AddSkill(s, 4, 2, o);
                        p.recognition = Clamp(p.recognition + 1);
                        int sb = p.suspicion;
                        HostilitySystem.AddSuspicion(s, 3, null);
                        o.Suspicion = p.suspicion - sb;
                    }
                    break;

                case "fund_mismatch":
                    if (choiceIndex == 0)
                    {
                        bool ok = Pass(35 + (p.study + Skill(s, 4)) / 4);
                        o.CheckPassed = ok;
                        if (ok)
                        {
                            inv.classFund += 35;
                            o.FundDelta = 35;
                            inv.fundTrust = Clamp(inv.fundTrust + 5);
                            p.conduct = Clamp(p.conduct + 2);
                            AddRep(s, GameCatalog.TeacherGroup, 2, o);
                        }
                        else { o.HeadlineKey = "trace.fund_mismatch.r0_fail"; }
                    }
                    else if (choiceIndex == 1)
                    {
                        inv.classFund += 30;
                        o.FundDelta = 30;
                        inv.fundTrust = Clamp(inv.fundTrust + 6);
                        p.conduct = Clamp(p.conduct + 2);
                        AddRep(s, myGroup, 2, o);
                    }
                    else { AddRep(s, GameCatalog.TeacherGroup, 2, o); TurnEngine.AddHappiness(p, -1); }
                    break;

                case "culprit_vandal":
                {
                    var item = inv.items.Find(x => x.id == trace.itemId);
                    var target = item != null ? RoomItemSystem.Target(item, trace.unit) : null;
                    var cause = target?.causes?.FirstOrDefault(k => k.culpritId == trace.actorId)
                        ?? target?.causes?.OrderByDescending(k => k.damage).FirstOrDefault();
                    if (choiceIndex == 0)
                    {
                        bool ok = Pass(35 + (Skill(s, 0) + Skill(s, 1)) / 3);
                        o.CheckPassed = ok;
                        if (ok && cause != null && target != null)
                        {
                            int before = target.condition;
                            cause.culpritId = -1;
                            RoomItemSystem.Restore(target, cause.id, 25);
                            RoomItemSystem.ComputeRoomCondition(s);
                            o.ConditionDelta = target.condition - before;
                            ModA(resp: 2);
                            AddSkill(s, 1, 1, o);
                        }
                        else { ModA(hate: 3); o.HeadlineKey = "trace.culprit_vandal.r0_fail"; }
                    }
                    else if (choiceIndex == 1)
                    {
                        if (cause != null) cause.culpritId = -1;
                        p.conduct = Clamp(p.conduct + 1);
                        AddRep(s, GameCatalog.TeacherGroup, 2, o);
                        ModA(hate: 5, close: -3);
                    }
                    else
                    {
                        if (cause != null) cause.culpritId = -1;
                        if (relA != null) relA.sharedSecret = true;
                        ModA(close: 3, trust: 2);
                        int sb = p.suspicion;
                        HostilitySystem.AddSuspicion(s, 2, null);
                        o.Suspicion = p.suspicion - sb;
                    }
                    break;
                }

                case "exam_notes":
                    if (choiceIndex == 0)
                    {
                        AddMastery(s, 3, o);
                        int sb = p.study; StudyPlan.AddStudy(s, 1); o.StudyDelta = p.study - sb;
                        ModA(close: 2, resp: 1);
                        if (s.study != null && s.study.studyEnergyMax > 0)
                        {
                            int eb = s.study.studyEnergy;
                            s.study.studyEnergy = Math.Min(Math.Max(s.study.studyEnergyMax, eb), eb + 1);
                            o.StudyEnergyDelta = s.study.studyEnergy - eb;
                        }
                    }
                    else if (choiceIndex == 1) { AddMastery(s, 2, o); }
                    else { p.recognition = Clamp(p.recognition + 2); AddRep(s, myGroup, 2, o); ModA(close: 1); }
                    break;

                default: // duty_dispute
                {
                    var cleanItem = inv.items.Find(x => x.id == trace.itemId);
                    void HealClean(int amt)
                    {
                        if (cleanItem == null || cleanItem.causes == null || cleanItem.causes.Count == 0) return;
                        int before = cleanItem.condition;
                        RoomItemSystem.Restore(cleanItem, cleanItem.causes.OrderByDescending(k => k.damage).First().id, amt);
                        RoomItemSystem.ComputeRoomCondition(s);
                        o.ConditionDelta = cleanItem.condition - before;
                    }
                    if (choiceIndex == 0) { HealClean(18); ModA(close: 3, trust: 2); ModR(close: 2); p.conduct = Clamp(p.conduct + 2); }
                    else if (choiceIndex == 1) { HealClean(10); ModR(close: 2); ModA(hate: 2); }
                    else
                    {
                        bool ok = Pass(35 + Skill(s, 1) / 2);
                        o.CheckPassed = ok;
                        if (ok) { HealClean(14); AddSkill(s, 1, 2, o); ModA(close: 2); ModR(close: 2); }
                        else { ModA(hate: 1); o.HeadlineKey = "trace.duty_dispute.r2_fail"; }
                    }
                    break;
                }
            }

            return o;
        }
    }
}
