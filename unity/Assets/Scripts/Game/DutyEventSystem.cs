using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>เหตุการณ์ที่เกิดไปแล้ว ใช้คิดเวลาพัก (mate = -1 เมื่อไม่ผูกกับคน)</summary>
    [Serializable]
    public class DutyEventMark
    {
        public string id = "";
        public int mate = -1, week;
    }

    /// <summary>เรื่องต่อเนื่องที่รอวันเวรครั้งถัดไป</summary>
    [Serializable]
    public class DutyChain
    {
        public string id = "";
        public int mate = -1, week;
    }

    /// <summary>ก้าวสงบศึกกับศัตรูคนหนึ่ง</summary>
    [Serializable]
    public class DutyTruce
    {
        public int mate = -1, steps;
    }

    [Serializable]
    public class DutyEventState
    {
        /// <summary>เหตุการณ์ที่รอคำตอบ (ว่าง = ไม่มี)</summary>
        public string pendingId = "", pendingTask = "";
        public int pendingMate = -1, pendingThird = -1;
        /// <summary>วันล่าสุดที่เกิดเหตุการณ์ (เทิร์น + 1) และวันเวรที่ทำครบโดยไม่มีเหตุการณ์ติดกัน</summary>
        public int lastTurn, quietDays;
        public List<DutyEventMark> history = new List<DutyEventMark>();
        public List<DutyChain> chains = new List<DutyChain>();
        public List<DutyTruce> truce = new List<DutyTruce>();
        /// <summary>สิทธิ์ของวันเวรครั้งถัดไป: งานแรกใช้พลังงานน้อยลง 1 · เพื่อนทำให้หนึ่งอย่าง (สัปดาห์ที่ได้มา 0 = ไม่มี)</summary>
        public int lightWeek, helperWeek, helper = -1;
    }

    public sealed class DutyEventOutcome
    {
        public bool Ok, Checked, Passed;
        public DutyEventDef Event;
        public int Choice;
        public Student Mate, Third;
        public int Close, Trust, Respect, Hate, ThirdClose, ConditionDelta, FundDelta, SuspicionDelta;
        public string ResultKey = "";
        /// <summary>บวก = เพื่อนพอใจขึ้น ลบ = แย่ลง</summary>
        public int Tone => Close + Trust + Respect - Hate;
    }

    /// <summary>
    /// เหตุการณ์ตอนทำเวร (docs/class-duty-events.md): ทำกับเพื่อน ผลถึงของชิ้นอื่น ตามความสัมพันธ์ และเรื่องต่อเนื่อง
    /// เกิดหลังทำงานเวรเสร็จหนึ่งอย่าง ไม่เกินวันละหนึ่งครั้ง
    /// </summary>
    public static class DutyEventSystem
    {
        public const int ChancePerTask = 30, RelationChance = 50, QuietLimit = 2, MaxChains = 3;
        public const int CooldownWeeks = 6, RelationCooldownWeeks = 10;
        /// <summary>เหตุการณ์ทำให้ของชิ้นใดต่ำกว่าสภาพนี้ไม่ได้ (เส้นพังแล้ว)</summary>
        public const int ConditionFloor = 15;
        const int TruceSteps = 2, MemoryDelta = 4, StressLine = 65, BestClose = 68, StrangerClose = 20;
        static readonly string[] Fearful = { "c_terrified", "c_enemy", "c_hostile" };

        public static DutyEventState Get(GameState s)
        {
            var d = ClassDutySystem.Get(s);
            if (d == null) return null;
            var e = d.events ??= new DutyEventState();
            e.history ??= new List<DutyEventMark>();
            e.chains ??= new List<DutyChain>();
            e.truce ??= new List<DutyTruce>();
            return e;
        }

        public static DutyEventDef Pending(GameState s) => DutyEventCatalog.Find(Get(s)?.pendingId);
        public static Student PendingMate(GameState s) => Who(s, Get(s)?.pendingMate ?? -1);
        public static Student PendingThird(GameState s) => Who(s, Get(s)?.pendingThird ?? -1);

        static Student Who(GameState s, int id) => id < 0 ? null : s.world?.students?.Find(z => z != null && z.id == id);

        // ---------- เลือกเหตุการณ์ ----------

        /// <summary>
        /// เหตุการณ์ตามความสัมพันธ์ของเพื่อนคนนี้ ตรวจจากบนลงล่าง ว่าง = ไม่มีเรื่องพิเศษ
        /// ต้องเรียกก่อนให้ผลของงานเวร เพราะงานเวรทำให้รู้จักและสนิทขึ้น
        /// </summary>
        public static string RelationEvent(GameState s, Student who)
        {
            if (who == null) return "";
            var rel = PeopleSystem.FindStudentRelation(s, who.id);
            if (rel == null) return "c_stranger";
            if (rel.tagTerrified) return "c_terrified";
            if (rel.hate >= HostilitySystem.HateEnemy) return "c_enemy";
            if (rel.hate >= HostilitySystem.HateHostile) return "c_hostile";
            string stage = RomanceSystem.Enabled(s) ? RomanceSystem.StageOf(s, who) : "";
            if (stage == "dating") return "c_dating";
            if (stage == "ex") return "c_ex";
            if (stage.Length > 0) return "c_crush";
            if (rel.hasFavorOwed) return "c_favor";
            if (rel.close < BestClose && (rel.hadRift || rel.hadBrokenTrust || rel.closeStatus == "drifted_apart" || rel.closeStatus == "awkward_ex_friend")) return "c_rift";
            if (rel.closeStatus == "frenemy") return "c_frenemy";
            if (rel.close >= BestClose) return "c_best";
            return !rel.known || rel.close < StrangerClose ? "c_stranger" : "";
        }

        /// <summary>แฟนที่อยู่เวรเดียวกันแต่เห็นคุณจับคู่กับคนอื่นครบ 2 งานในวันนี้</summary>
        static Student JealousPartner(GameState s, Student with, List<Student> crew)
        {
            if (with == null || !RomanceSystem.Enabled(s) || ClassDutySystem.Get(s).partners.Count(id => id == with.id) < 2) return null;
            return crew.Find(z => z.id != with.id && RomanceSystem.IsDating(s, z.id));
        }

        static bool Rested(DutyEventState e, string id, int mate, int week, int rest)
            => !e.history.Any(h => h.id == id && (mate < 0 || h.mate == mate) && week - h.week < rest);

        static RoomItemRuntime ItemOf(RoomInventory inv, string causeId)
        {
            var cause = RoomDamageCatalog.Cause(causeId);
            return cause == null ? null : inv.items.Find(i => i.id == cause.Item);
        }

        static bool Fits(GameState s, RoomInventory inv, DutyEventDef def, string task, Student with, string kind, int done)
        {
            if (!def.FitsTask(task) || done < def.MinTask) return false;
            if (def.NeedCause.Length > 0 && !(ItemOf(inv, def.NeedCause)?.causes?.Any(c => c.id == def.NeedCause) ?? false)) return false;
            if (def.Group != "a") return def.Group == "b";
            if (with == null || Array.IndexOf(Fearful, kind) >= 0) return false;
            if (def.Id == "a_stress" && with.stress < StressLine && string.IsNullOrEmpty(with.problem)) return false;
            if (def.Id == "a_broke" && RoomBroke(inv, task) == null) return false;
            return def.Traits.Length == 0 || PeopleSystem.EffectiveTraitsOf(s, with).Any(t => Array.IndexOf(def.Traits, t) >= 0);
        }

        /// <summary>เรียกหลังทำงานเวรเสร็จหนึ่งอย่าง · relation = ผลของ RelationEvent ก่อนทำงาน</summary>
        internal static DutyEventDef Trigger(GameState s, RoomInventory inv, string task, Student with, string relation, bool first)
        {
            var d = ClassDutySystem.Get(s);
            var e = Get(s);
            int stamp = s.clock.Turn + 1, week = s.clock.week, done = d.tasks.Count;
            var crew = ClassDutySystem.Crew(s);
            if (e == null || crew.Count == 0 || e.lastTurn == stamp) return null;
            var rng = Dice(s, done, 5);

            var next = first ? NextChain(e, crew, week, rng) : (null, -1);
            if (next.def != null) return Start(s, inv, e, next.def, task, next.mate >= 0 ? Who(s, next.mate) : Narrator(s, with, relation, crew, rng), null, stamp);

            bool forced = e.quietDays >= QuietLimit && done >= ClassDutySystem.TasksNeeded;
            if (rng.Next(100) >= ChancePerTask && !forced) return null;

            // ค. ตามความสัมพันธ์: คนที่กลัวหรือเกลียดคุณมาก่อนเรื่องหึง
            if (with != null)
            {
                var lover = Array.IndexOf(Fearful, relation) >= 0 ? null : JealousPartner(s, with, crew);
                string id = lover != null ? "c_jealous" : relation;
                var who = lover ?? with;
                var def = DutyEventCatalog.Find(id);
                if (def != null && Rested(e, id, who.id, week, RelationCooldownWeeks) && rng.Next(100) < RelationChance)
                    return Start(s, inv, e, def, task, who, lover != null ? with : null, stamp);
            }

            // ก. กับ ข.
            var pool = DutyEventCatalog.All.Where(x => Fits(s, inv, x, task, with, relation, done) && Rested(e, x.Id, -1, week, CooldownWeeks)).ToList();
            if (pool.Count == 0) return null;
            int roll = rng.Next(pool.Sum(x => x.Weight));
            var pick = pool[pool.Count - 1];
            foreach (var x in pool)
            {
                if (roll < x.Weight) { pick = x; break; }
                roll -= x.Weight;
            }
            Student third = null;
            if (pick.Id == "a_note")
            {
                var others = SocialSystem.ActiveClassmates(s).Where(z => z.id != with.id).OrderBy(z => z.id).ToList();
                if (others.Count == 0) return null;
                third = others[rng.Next(others.Count)];
            }
            return Start(s, inv, e, pick, task, pick.Group == "a" ? with : Narrator(s, with, relation, crew, rng), third, stamp);
        }

        /// <summary>เรื่องต่อเนื่องที่ถึงกำหนด เกิดตอนทำงานอย่างแรกของวัน · คนในเรื่องไม่อยู่ในกลุ่มแล้ว หรือสุ่มไม่โดน เรื่องนั้นจบไปเงียบ ๆ</summary>
        static (DutyEventDef def, int mate) NextChain(DutyEventState e, List<Student> crew, int week, Random rng)
        {
            foreach (var c in e.chains.Where(x => x.week < week).ToList())
            {
                e.chains.Remove(c);
                var def = DutyEventCatalog.Find(c.id);
                if (def == null || (c.mate >= 0 && crew.All(z => z.id != c.mate)) || rng.Next(100) >= def.Weight) continue;
                return (def, c.mate);
            }
            return (null, -1);
        }

        /// <summary>คนเล่าเรื่องของเหตุการณ์กลุ่ม ข: เพื่อนที่ทำด้วยกัน หรือเพื่อนร่วมเวรที่ไม่ได้เกลียดหรือกลัวคุณ</summary>
        static Student Narrator(GameState s, Student with, string relation, List<Student> crew, Random rng)
        {
            if (with != null && Array.IndexOf(Fearful, relation) < 0) return with;
            var calm = crew.Where(z => Array.IndexOf(Fearful, RelationEvent(s, z)) < 0).ToList();
            return calm.Count > 0 ? calm[rng.Next(calm.Count)] : with ?? crew[rng.Next(crew.Count)];
        }

        static DutyEventDef Start(GameState s, RoomInventory inv, DutyEventState e, DutyEventDef def, string task, Student mate, Student third, int stamp)
        {
            e.pendingId = def.Id;
            e.pendingTask = task;
            e.pendingMate = mate?.id ?? -1;
            e.pendingThird = third?.id ?? -1;
            e.lastTurn = stamp;
            int week = s.clock.week;
            e.history.RemoveAll(h => week - h.week >= RelationCooldownWeeks);
            e.history.Add(new DutyEventMark { id = def.Id, mate = def.Group == "c" ? e.pendingMate : -1, week = week });
            Apply(s, inv, e, def.Start, task, null, null, new DutyEventOutcome());
            return def;
        }

        internal static void OnDutyFinished(GameState s)
        {
            var e = Get(s);
            e.quietDays = e.lastTurn == s.clock.Turn + 1 ? 0 : e.quietDays + 1;
        }

        // ---------- ตอบ ----------

        public static string Blocker(GameState s, DutyChoiceDef c)
        {
            if (s.player.energy < c.Energy) return "game.room.why.energy";
            return c.Fund > (RoomItemSystem.EnsureOwn(s)?.classFund ?? 0) ? "game.duty.ev.why.fund" : null;
        }

        /// <summary>โอกาสผ่าน: 35 บวกครึ่งหนึ่งของทักษะ สูตรเดียวกับเรื่องสดในห้อง (RoomLiveSystem)</summary>
        public static int PassChance(GameState s, DutyChoiceDef c)
        {
            if (!c.HasCheck) return 100;
            if (c.Chance > 0) return c.Chance;
            int i = Array.IndexOf(GameCatalog.Skills, c.Skill);
            int skill = s.player.skills != null && i < s.player.skills.Length ? s.player.skills[i] : 0;
            return Math.Max(15, Math.Min(92, 35 + skill / 2));
        }

        public static DutyEventOutcome Resolve(GameState s, int choice)
        {
            var o = new DutyEventOutcome();
            var def = Pending(s);
            var e = Get(s);
            var inv = RoomItemSystem.EnsureOwn(s);
            if (def == null || inv == null || choice < 0 || choice >= def.Choices.Count) return o;
            var c = def.Choices[choice];
            if (Blocker(s, c) != null) return o;
            o.Event = def;
            o.Choice = choice;
            o.Mate = PendingMate(s);
            o.Third = PendingThird(s);
            o.Checked = c.HasCheck;
            var rng = Dice(s, choice, def.Id.Aggregate(23, (h, ch) => unchecked(h * 31 + ch)));
            o.Passed = !c.HasCheck || rng.Next(100) < PassChance(s, c);
            int before = RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom), fund = inv.classFund, susp = s.player.suspicion;
            s.player.energy -= c.Energy;
            inv.classFund -= c.Fund;
            Apply(s, inv, e, o.Passed ? c.Pass : c.Fail, e.pendingTask, o.Mate, o.Third, o);
            o.ConditionDelta = RoomItemSystem.ComputeRoomCondition(s, PlaceCatalog.PlaceClassroom) - before;
            o.FundDelta = inv.classFund - fund;
            o.SuspicionDelta = s.player.suspicion - susp;
            o.ResultKey = "game.duty.ev." + def.Id + (o.Passed ? ".r" : ".f") + choice;
            if (def.Id == "x_truce" && o.Mate != null) e.truce.RemoveAll(t => t.mate == o.Mate.id);
            Remember(s, def, o);
            e.pendingId = e.pendingTask = "";
            e.pendingMate = e.pendingThird = -1;
            o.Ok = true;
            return o;
        }

        /// <summary>ไม่ได้ตอบจนขึ้นวันใหม่: เลือกทางที่ไม่ใช้พลังงานให้ แล้วเล่าในเรื่องราวของวัน</summary>
        internal static void AutoResolve(GameState s)
        {
            var def = Pending(s);
            if (def == null) return;
            var c = def.Choices.FirstOrDefault(x => x.Energy == 0 && Blocker(s, x) == null);
            var o = Resolve(s, c?.Index ?? -1);
            if (o.Ok) TurnEngine.AddFeed(s, "ItemBroom", o.ResultKey, "s:" + (o.Mate?.id ?? -1), "s:" + (o.Third?.id ?? -1));
        }

        static void Remember(GameState s, DutyEventDef def, DutyEventOutcome o)
        {
            int strongest = new[] { o.Close, o.Trust, o.Respect, o.Hate }.Max(Math.Abs);
            if (o.Mate == null || strongest < MemoryDelta) return;
            bool good = o.Tone > 0;
            SocialSystem.RecordMemory(s, PeopleSystem.FindOrCreateStudentRelation(s, o.Mate), "event", "duty_" + def.Id, "", 50, 30, -1, 50,
                good ? 14 : -14, false, good ? "game.duty.mem.good" : "game.duty.mem.bad", "s:" + o.Mate.id);
        }

        // ---------- ผล ----------

        /// <summary>ของที่เพื่อนทำแตกในเรื่อง a_broke ขึ้นกับงานที่ทำอยู่</summary>
        static string BrokeCause(string task) => task == "tools" ? "dustpan_crack" : "tray_crack";
        static RoomItemRuntime RoomBroke(RoomInventory inv, string task)
        {
            var x = ItemOf(inv, BrokeCause(task));
            return x != null && x.condition - ConditionFloor >= 12 ? x : null;
        }

        static void Apply(GameState s, RoomInventory inv, DutyEventState e, List<DutyEffect> effects, string task, Student mate, Student third, DutyEventOutcome o)
        {
            var p = s.player;
            var rel = mate != null ? PeopleSystem.FindOrCreateStudentRelation(s, mate) : null;
            var d = ClassDutySystem.Get(s);
            foreach (var f in effects)
            {
                int v = f.Value;
                switch (f.Key)
                {
                    case "close": if (rel != null) { int b = rel.close; SocialSystem.AddClose(rel, v); o.Close += rel.close - b; } break;
                    case "trust": if (rel != null) { int b = rel.trust; rel.trust = Clamp(b + v); o.Trust += rel.trust - b; } break;
                    case "resp": if (rel != null) { int b = rel.respect; rel.respect = Clamp(b + v); o.Respect += rel.respect - b; } break;
                    case "hate": if (rel != null) { int b = rel.hate; rel.hate = Clamp(b + v); o.Hate += rel.hate - b; } break;
                    case "stress": if (mate != null) mate.stress = Clamp(mate.stress + v); break;
                    case "favor": if (rel != null) rel.hasFavorOwed = false; break;
                    case "owner":
                        if (third != null)
                        {
                            var r = PeopleSystem.FindOrCreateStudentRelation(s, third);
                            int b = r.close;
                            r.known = true;
                            SocialSystem.AddClose(r, v);
                            o.ThirdClose += r.close - b;
                            SocialSystem.SyncRelationExtremesAndStatuses(s, third, r);
                        }
                        break;
                    case "hap": TurnEngine.AddHappiness(p, v); break;
                    case "con": p.conduct = Clamp(p.conduct + v); break;
                    case "susp": HostilitySystem.AddSuspicion(s, v, ""); break;
                    case "task": ClassDutySystem.CleanTask(inv, task, v); break;
                    case "left":
                        foreach (var t in ClassDutySystem.Tasks)
                            if (!d.tasks.Contains(t.Id)) ClassDutySystem.CleanTask(inv, t.Id, v);
                        break;
                    case "broke": Damage(s, inv, BrokeCause(task), v, false); break;
                    case "light": e.lightWeek = s.clock.week; break;
                    case "helper": if (mate != null) { e.helper = mate.id; e.helperWeek = s.clock.week; } break;
                    case "truce":
                        if (mate == null) break;
                        var step = e.truce.Find(t => t.mate == mate.id);
                        if (step == null) e.truce.Add(step = new DutyTruce { mate = mate.id });
                        if (++step.steps >= TruceSteps) AddChain(s, e, "x_truce", mate);
                        break;
                    default:
                        if (f.Key.StartsWith("chain.", StringComparison.Ordinal)) AddChain(s, e, f.Key.Substring(6), mate);
                        else Damage(s, inv, f.Key, v, f.ByPlayer);
                        break;
                }
            }
            if (rel != null) SocialSystem.SyncRelationExtremesAndStatuses(s, mate, rel);
        }

        static void AddChain(GameState s, DutyEventState e, string id, Student mate)
        {
            // ปลั๊กกับมดเป็นเรื่องของห้อง ไม่ผูกกับคน
            int who = id == "x_sparks" || id == "x_ants" ? -1 : mate?.id ?? -1;
            if (e.chains.Count >= MaxChains || e.chains.Any(c => c.id == id && c.mate == who)) return;
            e.chains.Add(new DutyChain { id = id, mate = who, week = s.clock.week });
        }

        /// <summary>บวก = เสียหายเพิ่มแต่ไม่ต่ำกว่าเส้นพัง ลบ = ดีขึ้น</summary>
        static void Damage(GameState s, RoomInventory inv, string causeId, int amount, bool byPlayer)
        {
            var x = ItemOf(inv, causeId);
            if (x == null || RoomItemSystem.HasUnits(x)) return;
            if (amount < 0) RoomItemSystem.Restore(x, causeId, -amount);
            else if (x.condition > ConditionFloor) RoomItemSystem.AddDamage(x, causeId, Math.Min(amount, x.condition - ConditionFloor), byPlayer, s.clock.Turn);
        }

        /// <summary>ลูกเต๋าของเหตุการณ์: คลุกเลขก่อนตั้งต้น เพราะ Random ที่ตั้งต้นด้วยเลขห่างเท่ากันให้ผลแรกเรียงเป็นแบบแผน</summary>
        static Random Dice(GameState s, int a, int b)
        {
            unchecked
            {
                uint h = (uint)s.seed * 2654435761u ^ (uint)s.clock.Turn * 2246822519u;
                h = (h << 13 | h >> 19) ^ (uint)a * 3266489917u;
                h = (h ^ h >> 15) * 668265263u + (uint)b;
                h = (h ^ h >> 13) * 2246822519u;
                return new Random((int)(h ^ h >> 16));
            }
        }

        static int Clamp(int v) => Math.Max(0, Math.Min(100, v));
    }
}
