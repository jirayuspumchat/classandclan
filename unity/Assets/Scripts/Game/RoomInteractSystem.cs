using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>ผลของการโต้ตอบปกติกับสิ่งของหนึ่งครั้ง ให้หน้าจอสร้างการ์ดผลลัพธ์และแสดงค่าที่เปลี่ยนจริง</summary>
    public sealed class InteractOutcome
    {
        public bool Ok, Diminished, UsedCheck;
        /// <summary>ผลเช็กทักษะ: +1 = สำเร็จเยี่ยม · 0 = ปกติ · -1 = ติดขัด</summary>
        public int CheckGrade;
        public string Tone = "observe";
        public int MasterySubject = -1, MasteryDelta, StudyEnergyDelta, StudyDelta;
        public int HealthDelta, SuspicionDelta, RepTeacherDelta, RepClassDelta;
        public int[] SkillDeltas = new int[5];
        public Student Mate;
        public int MateCloseDelta, MateTrustDelta, MateRespectDelta, MateHateDelta;
        public Teacher Teacher;
        public int TeacherRelDelta;
    }

    /// <summary>
    /// ระบบโต้ตอบปกติกับสิ่งของในห้องเรียนทั้งหมด 40 ชิ้น (และโต๊ะ/เก้าอี้รายคน)
    /// มีโควต้า 3 ครั้งต่อเทิร์น (ไม่นับ Live Trace และการซ่อม), Skill Check 3 ระดับ (เยี่ยม/ปกติ/ติดขัด),
    /// การสึกหรอตามการใช้งานจริง และเชื่อมโยงกับทุกเสาหลักของเกม
    /// </summary>
    public static class RoomInteractSystem
    {
        public const int MaxInteractionsPerTurn = 3;

        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));

        /// <summary>โควต้าเป็นของผู้เล่น ใช้ร่วมกันทุกห้อง (เดินไปห้องอื่นไม่ได้โควต้าเพิ่ม)</summary>
        public static int RemainingBudget(GameState s)
        {
            var inv = RoomItemSystem.EnsureOwn(s);
            if (inv == null || s?.clock == null) return 0;
            int max = MaxFor(s);
            if (inv.interactBudgetTurn != s.clock.Turn) return max;
            return Math.Max(0, max - inv.interactBudgetUsed);
        }

        /// <summary>วันเวรของผู้เล่นดูแลของในห้องตัวเองได้มากขึ้น (ClassDutySystem)</summary>
        public static int MaxFor(GameState s) => MaxInteractionsPerTurn + ClassDutySystem.BonusInteractions(s);

        public static bool HasSkillCheck(RoomDamageCatalog.InteractDef d)
            => d != null && d.Energy > 0 && (d.Study > 0 || d.Mastery > 0 || d.Skills.Any(v => v > 0)
                || d.Craft.Any(v => v > 0) || d.Tone == "civic" || d.Tone == "fund");

        static int RelevantSkillScore(GameState s, RoomDamageCatalog.InteractDef d)
        {
            var p = s.player;
            int best = 20;
            if (d.Study > 0 || d.Mastery > 0) best = Math.Max(best, p.study);
            if (p.skills != null)
                for (int i = 0; i < Math.Min(p.skills.Length, d.Skills.Length); i++)
                    if (d.Skills[i] > 0) best = Math.Max(best, p.skills[i]);
            var craft = RoomRepairSystem.Skills(s);
            for (int i = 0; i < Math.Min(craft.Length, d.Craft.Length); i++)
                if (d.Craft[i] > 0) best = Math.Max(best, craft[i]);
            if (d.Tone == "civic" && p.skills != null && p.skills.Length > 1) best = Math.Max(best, p.skills[1]);
            if (d.Tone == "fund" && p.skills != null && p.skills.Length > 0) best = Math.Max(best, p.skills[0]);
            return best;
        }

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)a * 40503u ^ (uint)b * 2246822519u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return h;
            }
        }

        public static string ScopeFor(GameState s, RoomItemRuntime x, int unit)
        {
            if (!RoomItemSystem.HasUnits(x) || unit < 0 || unit >= x.units.Count) return "all";
            return x.units[unit].studentId == s?.player?.studentId ? "mine" : "peer";
        }

        public static List<RoomDamageCatalog.InteractDef> InteractionsFor(GameState s, RoomItemRuntime x, int unit)
        {
            string scope = ScopeFor(s, x, unit);
            return RoomDamageCatalog.InteractionsOf(x.id)
                .Where(d => d.Scope == scope || (scope == "all" && d.Scope == "all"))
                .ToList();
        }

        public static bool DoneThisTurn(RoomCareRuntime t, int turn, string interactId)
            => t != null && t.interactTurn == turn && t.interactedIds != null && t.interactedIds.Contains(interactId);

        /// <summary>ทำอย่างนี้กับเพื่อนคนนี้ไปแล้วในเทิร์นนี้</summary>
        public static bool DoneWith(RoomCareRuntime t, int turn, string interactId, Student mate)
            => mate != null && DoneThisTurn(t, turn, MateKey(interactId, mate));

        static string MateKey(string interactId, Student mate) => interactId + "@" + mate.id;

        /// <summary>with = เพื่อนที่เลือกจากเมนูกิจกรรมของเพื่อน (นับแยกรายคน) · ไม่ระบุ = กดจากหน้าสิ่งของ (นับรวมทั้งชิ้น)</summary>
        public static string Blocker(GameState s, string itemId, int unit, string interactId, Student with = null)
        {
            var inv = RoomItemSystem.Ensure(s);
            var x = inv?.items.Find(i => i.id == itemId);
            var def = RoomDamageCatalog.InteractAction(interactId);
            if (x == null || def == null || def.Item != itemId || s?.player == null) return "game.room.why.none";
            if (RoomItemSystem.HasUnits(x) != (unit >= 0) || (RoomItemSystem.HasUnits(x) && unit >= x.units.Count)) return "game.room.why.none";
            if (def.Scope != ScopeFor(s, x, unit)) return "game.room.why.none";
            if (inv.pendingWitness >= 0) return "game.room.why.witness";
            if (inv.placeId == PlaceCatalog.PlaceTeachersRoom && StaffRoomSystem.ItemLock(s, itemId) is { } locked) return locked;
            if (RemainingBudget(s) <= 0) return "game.room.why.budget";
            var t = RoomItemSystem.Target(x, unit);
            if (with != null ? DoneWith(t, s.clock.Turn, interactId, with) : DoneThisTurn(t, s.clock.Turn, interactId)) return "game.room.why.int_done";
            if (t.condition < def.MinCond) return "game.room.why.broken";
            if ((itemId == "lib_pcs" || itemId == "lib_catalog_pc") && def.Care == 0 && LibrarySystem.ComputersDown(s)) return "game.lib.why.computers";
            if (LabSystem.NeedsPower(itemId) && def.Care == 0 && LabSystem.PowerOut(s)) return "game.lab.why.power";
            if (s.player.energy < def.Energy) return "game.room.why.energy";
            if (s.player.money < def.Money) return "game.room.why.money";
            // ห้องคนอื่น: ไม่ยุ่งกับเงินกองกลางของห้องนั้น
            if (RoomItemSystem.Visiting(s) && (def.FundGain != 0 || def.Tone == "fund")) return "game.room.why.visit";
            return null;
        }

        /// <summary>ครูที่ได้ผลจากการโต้ตอบ: ห้องเรียนคือครูประจำชั้น ห้องส่วนกลางคือครูผู้ดูแล</summary>
        static Teacher RoomTeacher(GameState s)
        {
            if (CommonRoomSystem.Focused(s)) return CommonRoomSystem.Caretaker(s, CommonRoomSystem.FocusPlace(s));
            var room = s?.MyRoom;
            var teachers = s?.world?.teachers;
            if (room == null || teachers == null || room.homeroomTeacher < 0) return null;
            if (room.homeroomTeacher < teachers.Count && teachers[room.homeroomTeacher] != null && teachers[room.homeroomTeacher].id == room.homeroomTeacher)
                return teachers[room.homeroomTeacher];
            return teachers.Find(t => t != null && t.id == room.homeroomTeacher);
        }

        static Student PickMate(GameState s, RoomItemRuntime x, int unit, string interactId)
        {
            if (RoomItemSystem.HasUnits(x) && unit >= 0 && unit < x.units.Count)
            {
                int ownerId = x.units[unit].studentId;
                if (ownerId != s.player.studentId)
                    return s.world.students.Find(z => z != null && z.id == ownerId);
            }
            var peers = RoomItemSystem.Peers(s);
            if (peers == null || peers.Count == 0) return null;
            int salt = interactId.Aggregate(31, (h, c) => unchecked(h * 33 + c));
            int idx = (int)(Hash(s.seed ^ 0x4A7, s.clock.Turn, salt) % (uint)peers.Count);
            return peers[idx];
        }

        static int ScalePositive(int val, bool diminished)
            => !diminished || val <= 1 ? val : Math.Max(1, val - 1);

        /// <summary>with = เพื่อนที่ผู้เล่นเลือกทำด้วย (เมนูกิจกรรมของเพื่อนในห้อง) · ไม่ระบุ = ระบบสุ่มเพื่อนในห้องให้</summary>
        public static InteractOutcome TryInteract(GameState s, string itemId, int unit, string interactId, Student with = null)
        {
            var o = new InteractOutcome();
            if (Blocker(s, itemId, unit, interactId, with) != null) return o;
            var inv = RoomItemSystem.Ensure(s);
            var x = inv.items.Find(i => i.id == itemId);
            var itemDef = RoomItemSystem.DefOf(x);
            var t = RoomItemSystem.Target(x, unit);
            var def = RoomDamageCatalog.InteractAction(interactId);
            var p = s.player;
            int turn = s.clock.Turn;

            var own = RoomItemSystem.EnsureOwn(s) ?? inv;
            if (own.interactBudgetTurn != turn)
            {
                own.interactBudgetTurn = turn;
                own.interactBudgetUsed = 0;
            }
            own.interactBudgetUsed++;

            if (t.interactTurn != turn)
            {
                t.interactTurn = turn;
                t.interactedIds = new List<string>();
            }
            t.interactedIds ??= new List<string>();
            t.interactedIds.Add(interactId);

            p.energy = Math.Max(0, p.energy - def.Energy);
            p.money -= def.Money;
            o.Ok = true;
            o.Tone = def.Tone;
            if (RoomItemSystem.Visiting(s)) SchoolRoomsSystem.OnPlayerInteract(s, def);
            if (inv.placeId == PlaceCatalog.PlaceLibrary) LibrarySystem.OnUse(s, def.Id, def.Tone == "social");
            if (inv.placeId == PlaceCatalog.PlaceTeachersRoom) StaffRoomSystem.OnUseItem(s);

            // สภาพสิ่งของชำรุดมีผลจริง + Skill Check 3 ระดับ (เยี่ยม / ปกติ / ติดขัด)
            bool diminished = def.Care == 0 && RoomItemSystem.NeedsCare(itemDef, t.condition);
            o.Diminished = diminished;

            int checkGrade = 0;
            if (HasSkillCheck(def))
            {
                o.UsedCheck = true;
                int sk = RelevantSkillScore(s, def);
                int condMod = t.condition >= 75 ? 10 : diminished ? -15 : 0;
                int greatChance = Clamp(12 + sk / 3 + condMod, 5, 55);
                int slipChance = Clamp(32 - sk / 3 - condMod, 5, 45);
                int salt = interactId.Aggregate(19, (h, c) => unchecked(h * 31 + c)) + unit;
                int roll = (int)(Hash(s.seed ^ 0x3D5, turn, salt) % 100u);
                if (roll < greatChance) checkGrade = 1;
                else if (roll >= 100 - slipChance) checkGrade = -1;
                o.CheckGrade = checkGrade;
            }

            int Pos(int v)
            {
                if (v <= 0) return v;
                int val = ScalePositive(v, diminished || checkGrade < 0);
                if (checkGrade > 0) val += 1;
                return val;
            }

            // 1. ค่าสถานะหลักของผู้เล่น
            int hapInput = def.Happiness + (checkGrade > 0 ? 1 : 0);
            if (hapInput != 0) TurnEngine.AddHappiness(p, Pos(hapInput));
            int fatDelta = def.Fatigue + (diminished ? 1 : 0) + (checkGrade < 0 ? 1 : 0);
            if (fatDelta != 0) p.fatigue = Clamp(p.fatigue + fatDelta);
            if (def.Health != 0)
            {
                int b = p.health;
                p.health = Clamp(p.health + Pos(def.Health));
                o.HealthDelta = p.health - b;
            }
            if (def.Popularity != 0) p.recognition = Clamp(p.recognition + Pos(def.Popularity));
            if (def.Conduct != 0) p.conduct = Clamp(p.conduct + Pos(def.Conduct));
            if (def.MoneyGain != 0) p.money += def.MoneyGain;
            if (def.FundGain != 0)
            {
                if (CommonRoomSystem.IsCommon(inv.placeId)) CommonRoomSystem.AddBudget(inv, def.FundGain);
                else inv.classFund += def.FundGain;
            }
            if (def.Suspicion != 0)
            {
                int b = p.suspicion;
                HostilitySystem.AddSuspicion(s, def.Suspicion, null);
                o.SuspicionDelta = p.suspicion - b;
            }

            // 2. การเรียน ความเข้าใจบทเรียน และพลังงานการเรียน
            if (def.Study != 0)
            {
                int b = p.study;
                StudyPlan.AddStudy(s, Pos(def.Study));
                o.StudyDelta = p.study - b;
            }
            if (def.Mastery != 0 && s.study?.understanding != null && s.study.understanding.Length > 0)
            {
                int weakest = 0;
                for (int i = 1; i < s.study.understanding.Length; i++)
                    if (s.study.understanding[i] < s.study.understanding[weakest]) weakest = i;
                int b = s.study.understanding[weakest];
                s.study.understanding[weakest] = Clamp(b + Pos(def.Mastery));
                o.MasterySubject = weakest;
                o.MasteryDelta = s.study.understanding[weakest] - b;
            }
            if (def.StudyEnergy != 0 && s.study != null && s.study.studyEnergyMax > 0)
            {
                int b = s.study.studyEnergy;
                int cap = Math.Max(s.study.studyEnergyMax, b);
                s.study.studyEnergy = Math.Min(cap, Math.Max(0, b + Pos(def.StudyEnergy)));
                o.StudyEnergyDelta = s.study.studyEnergy - b;
            }

            // 3. ทักษะทั่วไป (5 สาย) และทักษะช่าง (4 สาย)
            if (p.skills != null)
            {
                for (int i = 0; i < Math.Min(p.skills.Length, def.Skills.Length); i++)
                {
                    if (def.Skills[i] == 0) continue;
                    int b = p.skills[i];
                    p.skills[i] = Clamp(b + Pos(def.Skills[i]));
                    o.SkillDeltas[i] = p.skills[i] - b;
                }
            }
            for (int i = 0; i < def.Craft.Length; i++)
                if (def.Craft[i] != 0) RoomRepairSystem.AddSkill(s, i, def.Craft[i]);

            // 4. ชื่อเสียงกับครูและกลุ่มนักเรียน
            if (p.reputation != null && p.reputation.Length > GameCatalog.TeacherGroup)
            {
                if (def.RepTeacher != 0)
                {
                    int b = p.reputation[GameCatalog.TeacherGroup];
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(b + Pos(def.RepTeacher));
                    o.RepTeacherDelta = p.reputation[GameCatalog.TeacherGroup] - b;
                }
                if (def.RepClass != 0)
                {
                    int g = s.Me != null && s.Me.group >= 0 && s.Me.group < GameCatalog.TeacherGroup ? s.Me.group : 0;
                    int b = p.reputation[g];
                    p.reputation[g] = Clamp(b + Pos(def.RepClass));
                    o.RepClassDelta = p.reputation[g] - b;
                }
            }

            // 5. ความสัมพันธ์กับเพื่อนร่วมห้อง (หรือเจ้าของโต๊ะ/เก้าอี้)
            if (def.InvolvesMate)
            {
                var mate = with != null && unit < 0 ? with : PickMate(s, x, unit, interactId);
                if (mate != null)
                {
                    o.Mate = mate;
                    t.interactedIds.Add(MateKey(interactId, mate));
                    var rel = PeopleSystem.FindOrCreateStudentRelation(s, mate);
                    // ชวนคนนี้ทำด้วยกันเองแบบเจาะจง ถือว่ารู้จักกันแล้ว (เหมือนกิจกรรมชวนติว)
                    if (with != null)
                    {
                        rel.known = true;
                        rel.lastTalkTurn = turn;
                    }
                    if (def.MateClose != 0)
                    {
                        int b = rel.close;
                        rel.close = Clamp(b + Pos(def.MateClose));
                        if (rel.close > rel.peakClose) rel.peakClose = rel.close;
                        o.MateCloseDelta = rel.close - b;
                    }
                    if (def.MateTrust != 0)
                    {
                        int b = rel.trust;
                        rel.trust = Clamp(b + Pos(def.MateTrust));
                        if (rel.trust > rel.peakTrust) rel.peakTrust = rel.trust;
                        o.MateTrustDelta = rel.trust - b;
                    }
                    if (def.MateRespect != 0)
                    {
                        int b = rel.respect;
                        rel.respect = Clamp(b + Pos(def.MateRespect));
                        if (rel.respect > rel.peakRespect) rel.peakRespect = rel.respect;
                        o.MateRespectDelta = rel.respect - b;
                    }
                    if (def.MateHate != 0)
                    {
                        int b = rel.hate;
                        rel.hate = Clamp(b + def.MateHate);
                        if (rel.hate > rel.peakHate) rel.peakHate = rel.hate;
                        o.MateHateDelta = rel.hate - b;
                    }
                    if (def.MateHate > 0)
                        NpcLifeSystem.ApplyInteraction(s, mate, -2, 2);
                    else
                    {
                        NpcLifeSystem.ApplyInteraction(s, mate, 2, -1);
                        CliqueSystem.TouchPlayerCliqueInteraction(s, mate, 1);
                        PlaceSystem.MarkSocialInteraction(s, mate, turn + 1);
                    }
                }
            }

            // 6. ความสัมพันธ์กับครูประจำชั้น
            if (def.TeacherRel != 0)
            {
                var teacher = RoomTeacher(s);
                if (teacher != null)
                {
                    o.Teacher = teacher;
                    var rel = PeopleSystem.FindOrCreateTeacherRelation(s, teacher);
                    int add = Pos(def.TeacherRel);
                    int b = rel.close;
                    rel.close = Clamp(b + add);
                    rel.trust = Clamp(rel.trust + Math.Max(1, add / 2));
                    rel.respect = Clamp(rel.respect + Math.Max(1, add / 2));
                    if (rel.close > rel.peakClose) rel.peakClose = rel.close;
                    if (rel.trust > rel.peakTrust) rel.peakTrust = rel.trust;
                    if (rel.respect > rel.peakRespect) rel.peakRespect = rel.respect;
                    o.TeacherRelDelta = rel.close - b;
                }
            }

            // 7. ดูแลรักษาเล็กน้อย หรือสึกหรอจากการใช้งานจริง (ใช้งานหนักหรือทำติดขัดทำให้ของสึกเพิ่ม)
            bool condChanged = false;
            if (def.Care > 0 && t.causes != null && t.causes.Count > 0)
            {
                var targetCause = t.causes.FirstOrDefault(k => RoomDamageCatalog.Cause(k.id)?.IsWear == true)
                    ?? t.causes.OrderByDescending(k => k.damage).First();
                RoomItemSystem.Restore(t, targetCause.id, (checkGrade > 0 ? def.Care + 2 : def.Care) * ClassDutySystem.CareScale(s));
                condChanged = true;
            }
            int wearAmt = def.Wear + (def.Energy >= 2 && def.Care == 0 ? 1 : 0) + (checkGrade < 0 && def.Care == 0 ? 2 : 0);
            if (wearAmt > 0)
            {
                var wear = RoomDamageCatalog.WearOf(x.id);
                if (wear != null)
                {
                    RoomItemSystem.AddDamage(t, wear.Id, wearAmt, turn: turn);
                    condChanged = true;
                }
            }
            if (condChanged)
            {
                RoomItemSystem.ComputeRoomCondition(s);
                RoomItemEffects.Settle(s, x);
            }

            return o;
        }

        /// <summary>ระดับผลกระทบจากสภาพสิ่งของปัจจุบัน เพื่อแสดงให้ผู้เล่นเห็นตรงกับกลไกจริง</summary>
        public static string UsabilityImpactKey(RoomItemDef d, int condition)
        {
            if (condition < RoomItemEffects.BrokenBelow) return "game.room.impact.broken";
            if (RoomItemSystem.NeedsCare(d, condition)) return "game.room.impact.worn";
            if (condition < 100) return "game.room.impact.mild";
            return "game.room.impact.none";
        }

        public static string ZoneImpactKey(RoomSubZone zone) => "game.room.impact.zone." + zone;

        /// <summary>ป้ายหมวดหมู่ระบบที่การโต้ตอบนี้เชื่อมโยง (ไม่เกิน 2 ป้ายเพื่อให้อ่านง่าย)</summary>
        public static List<string> PreviewTags(RoomDamageCatalog.InteractDef d)
        {
            var tags = new List<string>(3);
            if (d.Study > 0 || d.Mastery > 0) tags.Add("study");
            if (d.MateClose > 0 || d.MateTrust > 0 || d.MateRespect > 0) tags.Add("mate");
            if (d.MateHate > 0 || d.Suspicion > 0) tags.Add("risk");
            if (d.TeacherRel > 0 || d.RepTeacher > 0) tags.Add("teacher");
            if (d.Craft.Any(v => v > 0)) tags.Add("craft");
            if (d.Skills.Any(v => v > 0)) tags.Add("skill");
            if (d.Care > 0) tags.Add("care");
            if (d.FundGain > 0 || d.MoneyGain > 0) tags.Add("fund");
            if (d.Fatigue < 0 || d.StudyEnergy > 0 || d.Health > 0) tags.Add("rest");
            if (d.Conduct > 0) tags.Add("conduct");
            if (d.Happiness > 0 || d.Popularity > 0) tags.Add("mood");
            return tags.Take(2).ToList();
        }
    }
}
