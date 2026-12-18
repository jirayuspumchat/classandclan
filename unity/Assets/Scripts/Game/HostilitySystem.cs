using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบความเกลียด (ฉบับเขียนใหม่ 2026-12-06 ดู docs/hostility-rewrite-plan.md, docs/D-social.md, docs/G-dark-side.md)
    /// ทางเดียวของทุกการกระทำ: ตรวจว่าทำได้ (ทำไม่ได้ต้องมีเหตุผลเสมอ) → คำนวณผล → คืน ActionOutcome ให้การ์ดผลลัพธ์
    /// → ผลตามหลังเข้าคิว (คิวผลตามหลังของ SocialSystem, คดีที่ครูสืบเงียบ) → ทุกอย่างที่ต้องเปิดหน้าต่างออกจากคิวต้นเทิร์นของ GameScreen
    /// แกนข้อมูล: ความเกลียดรายคู่ 0-100 แบ่ง 4 ระดับ + ป้าย 2 แบบ · ระดับเป็นที่สงสัยของผู้เล่น 0-100 (แทนค่าบาปเดิม) · แต้มทัณฑ์บน 0-5
    /// </summary>
    public static class HostilitySystem
    {
        public const int MaxProbationPoints = 5;
        public const int DepressedLowHapThreshold = 15;
        public const int DepressedStreakNeeded = 3;
        public const int WithdrawnCritHapThreshold = 8;
        public const int WithdrawnStreakNeeded = 4;
        public const int DepressedEnergyPenalty = 8;

        // ระดับความเกลียดที่มีผลต่อการเล่น (ตรงกับขอบระดับใน HostilityCatalog.HateTiers)
        public const int HateHostile = 45;            // เป็นปรปักษ์: เพดานความสนิท 40
        public const int HateEnemy = 75;              // ศัตรู: เพดานความสนิท 15 และปฏิเสธคำชวน การติว การยืมเงิน
        public const int ApologyMinHate = 20;         // ปุ่มขอโทษขึ้นเมื่อความเกลียดถึงระดับเหม็นขี้หน้า (หรือเคยบาดหมาง/เคยแกล้ง)

        // เส้นทางศัตรูสู่คนรัก (ใช้ร่วมกับ RomanceSystem)
        public const int RedeemPeakHate = 45;         // เคยเกลียดถึงระดับเป็นปรปักษ์
        public const int RedeemHateMax = 15;          // แล้วขอโทษจนความเกลียดเหลือเท่านี้ลงมา = ให้อภัยแล้ว

        // ระดับเป็นที่สงสัย 0-100 (แกน G ข้อ G1 แทนค่าบาปเดิม)
        public const int SuspicionStrangerWary = 25;  // คนแปลกหน้าเริ่มความสนิทต่ำลง
        public const int SuspicionBadge = 40;         // ป้าย "เป็นที่จับตา" บนการ์ดวันนี้
        public const int SuspicionTeacherWary = 50;   // ครูระแวง: ได้ค่าจากการคุยกับครูน้อยลง และครูฝ่ายปกครองรับคดี
        public const int SuspicionGangBlock = 60;     // แก๊งสายเรียนและสายนักกิจกรรมไม่รับเข้า
        public const int SuspicionKarma = 60;         // เหตุการณ์กรรมตามสนองเกิดได้
        public const int SuspicionDecayQuietTurns = 6; // เลิกก่อเรื่องครบกี่เทิร์นแล้วเริ่มจาง (ลด 1 ทุก 2 เทิร์น)

        public sealed class ActionOutcome
        {
            public readonly bool Ok;
            public readonly string Headline;   // Ok = ประโยคหลักบนการ์ดผลลัพธ์ · ไม่ Ok = เหตุผลที่ทำไม่ได้ (ไม่ว่างเสมอ)
            public readonly string Detail;     // เรื่องเล่าเพิ่มเติม (ไม่มีตัวเลข) ตัวเลขอยู่ใน Effects
            /// <summary>ค่าที่เปลี่ยนจริง: who = studentId (-1 = ผู้เล่น) · dim = hate conduct happiness money study energy</summary>
            public readonly List<(int who, string dim, int delta)> Effects;

            public ActionOutcome(bool ok, string headline, string detail, List<(int who, string dim, int delta)> effects = null)
            {
                Ok = ok; Headline = headline ?? ""; Detail = detail ?? "";
                Effects = effects ?? new List<(int, string, int)>();
            }
        }

        /// <summary>ภาพก่อนทำ ใช้หาค่าที่เปลี่ยนจริงหลังทำ (การ์ดผลลัพธ์แสดงเป็นแถวชื่อค่าซ้าย ลูกศรขวา)</summary>
        sealed class Snap
        {
            int energy, conduct, money, study, happiness, hate;
            public static Snap Take(GameState st, Relation rel) => new Snap
            {
                energy = st.player.energy, conduct = st.player.conduct, money = st.player.money,
                study = st.player.study, happiness = st.player.happiness, hate = rel?.hate ?? 0,
            };
            public List<(int who, string dim, int delta)> Diff(GameState st, Student s, Relation rel)
            {
                var list = new List<(int, string, int)>();
                void Add(int who, string dim, int d) { if (d != 0) list.Add((who, dim, d)); }
                Add(s.id, "hate", (rel?.hate ?? 0) - hate);
                Add(-1, "conduct", st.player.conduct - conduct);
                Add(-1, "happiness", st.player.happiness - happiness);
                Add(-1, "study", st.player.study - study);
                Add(-1, "money", st.player.money - money);
                Add(-1, "energy", st.player.energy - energy);
                return list;
            }
        }

        static ActionOutcome Fail(string reason) =>
            new ActionOutcome(false, string.IsNullOrEmpty(reason) ? Loc.Get("game.hos.err.unavailable") : reason, "");

        /// <summary>เหตุผลที่ทำการกระทำด้านความเกลียดไม่ได้ (null = ทำได้)</summary>
        static string BlockReason(GameState state, Student s, object def)
        {
            if (state?.player == null || s == null || def == null) return Loc.Get("game.hos.err.unavailable");
            if (state.player.ended) return Loc.Get("game.hos.err.ended");
            return null;
        }

        // ================= ย้ายเซฟเก่าเข้าระบบใหม่ (ครั้งเดียว) =================

        /// <summary>
        /// เซฟจากระบบเดิม: ค่าบาป (sinScore 0-300) ย้ายเข้าระดับเป็นที่สงสัย (ไม่เกิน 100) · สถานะพิเศษเดิม 2 แบบกลายเป็นป้าย
        /// · ระดับเดิม 6 ขั้นคำนวณใหม่เป็น 4 ระดับ · คดีที่ค้างอยู่ (openTurn = -1) เปิดห้องสอบสวนได้ทันที
        /// </summary>
        public static void EnsureMigrated(GameState state)
        {
            var soc = state?.social;
            if (soc == null || state.player == null) return;
            // Older saves have lifetime counts but no record of previously resolved incidents.
            if (!soc.npcRecoveryV1 && state.world?.students != null)
            {
                foreach (var s in state.world.students)
                {
                    if (s == null || s.depressed || s.bulliedCount < 2) continue;
                    var rel = PeopleSystem.FindStudentRelation(state, s.id);
                    if (s.bulliedCount >= 3) s.bulliedAtRecovery = s.bulliedCount;
                    if (rel != null && rel.severeBullyHits >= 2) s.severeHitsAtRecovery = rel.severeBullyHits;
                }
                soc.npcRecoveryV1 = true;
            }
            if (soc.hostilityV2) return;
            soc.hostilityV2 = true;
            var p = state.player;
            if (p.sinScore > 0)
            {
                p.suspicion = Clamp(Math.Max(p.suspicion, p.sinScore), 0, 100);
                p.sinScore = 0;
            }
            if (state.relations == null || state.world?.students == null) return;
            foreach (var rel in state.relations)
            {
                if (rel == null || rel.student < 0 || rel.student >= state.world.students.Count) continue;
                if (rel.hateStatus == "terrified_victim") rel.tagTerrified = true;
                if (rel.hateStatus == "burned_bridge") rel.tagBurned = true;
                rel.unlockedHateMask = 0;
                EvaluateHateStatus(state, state.world.students[rel.student], rel);
            }
        }

        // ================= ระดับความเกลียด 4 ระดับ + ป้าย 2 แบบ =================

        /// <summary>อัปเดตระดับและป้ายของความสัมพันธ์นี้ แล้วคืนระดับ</summary>
        public static HostilityCatalog.HateTierDef EvaluateHateStatus(GameState state, Student s, Relation rel)
        {
            if (rel == null) return HostilityCatalog.HateTiers[0];
            rel.hate = Clamp(rel.hate, 0, 100);
            if (rel.hate > rel.peakHate) rel.peakHate = rel.hate;

            var tier = HostilityCatalog.TierOf(rel.hate);
            rel.hateStatus = tier.Id;
            rel.unlockedHateMask |= 1 << tier.Index;

            // เหยื่อที่หวาดกลัว: โดนผู้เล่นแกล้งซ้ำ 2 ครั้งขึ้นไป ความเกลียด 35 ขึ้นไป และเป็นคนขี้กลัว อ่อนไหว ขี้กังวล หรือซึมเศร้า · หายเมื่อความเกลียดกลับมาระดับปกติ
            if (s != null && rel.bullyHits >= 2 && rel.hate >= 35)
            {
                var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                if (traits.Contains("timid") || traits.Contains("sensitive_feelings") || traits.Contains("anxious") || s.depressed)
                    rel.tagTerrified = true;
            }
            if (rel.hate < HostilityCatalog.HateTiers[1].MinHate) rel.tagTerrified = false;

            // ตัดขาดถาวร: เคยสนิท 60 ขึ้นไปแล้วเกลียด 65 ขึ้นไป · หายเมื่อขอโทษจนได้รับการให้อภัยเท่านั้น (ดู DoApologize)
            if (rel.peakClose >= 60 && rel.hate >= 65) rel.tagBurned = true;

            if (rel.tagTerrified) rel.unlockedHateMask |= 1 << 4;
            if (rel.tagBurned) rel.unlockedHateMask |= 1 << 5;
            return tier;
        }

        /// <summary>ข้อมูลสำหรับช่องความเกลียดในตารางสถานะ: ป้ายแสดงแทนชื่อระดับเมื่อมี (ตัดขาดถาวรสำคัญกว่าเหยื่อที่หวาดกลัว)</summary>
        public readonly struct HateView
        {
            public readonly string Name;
            public readonly string Desc;
            public readonly string Tone;
            public readonly bool IsTag;
            public HateView(string name, string desc, string tone, bool isTag) { Name = name; Desc = desc; Tone = tone; IsTag = isTag; }
        }

        public static HateView ViewOf(GameState state, Student s, Relation rel)
        {
            var tier = EvaluateHateStatus(state, s, rel);
            string tag = rel == null ? null : rel.tagBurned ? "burned_bridge" : rel.tagTerrified ? "terrified_victim" : null;
            if (tag == null) return new HateView(tier.Name, tier.Desc, tier.Tone, false);
            return new HateView(HostilityCatalog.TagName(tag), tier.Name + "\n" + HostilityCatalog.TagDesc(tag), "bad", true);
        }

        static string TierName(Relation rel) => HostilityCatalog.TierOf(rel?.hate ?? 0).Name;

        /// <summary>เพดานความสนิทตามระดับความเกลียด (หายเมื่อขอโทษหรือความเกลียดจางลง)</summary>
        public static int CloseCapPenaltyFromHate(Relation rel)
        {
            if (rel == null || rel.hate < HateHostile) return 100;
            return rel.hate >= HateEnemy ? 15 : 40;
        }

        /// <summary>ระดับศัตรู: ปฏิเสธคำชวนทำกิจกรรม การขอติว และการขอยืมเงินทันที</summary>
        public static bool IsHostileRefusing(Relation rel) => rel != null && rel.hate >= HateEnemy;

        public static bool CanShowApology(Relation rel) =>
            rel != null && rel.known && (rel.hate >= ApologyMinHate || rel.hadRift || rel.bullyHits > 0 || rel.tagBurned);

        /// <summary>เหตุผลที่แกล้งแบบนี้ไม่ได้ตอนนี้ (null = ทำได้) หน้าจอใช้จางแถวก่อนกด</summary>
        public static string BullyBlockReason(GameState state, Student s, HostilityCatalog.BullyActionDef act)
        {
            string block = BlockReason(state, s, act);
            if (block != null) return block;
            if (state.player.energy < act.EnergyCost) return Loc.Format("game.people.act.no_energy", act.EnergyCost);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (act.Severity >= 3 && rel != null && rel.lastBullyTurn == state.clock.Turn && rel.bullyHits > 0)
                return Loc.Format("game.hos.bully.already_severe_today", GameText.Nick(s));
            return null;
        }

        /// <summary>เหตุผลที่ขอโทษแบบนี้ไม่ได้ตอนนี้ (null = ทำได้)</summary>
        public static string ApologyBlockReason(GameState state, Student s, HostilityCatalog.ApologyDef apol)
        {
            string block = BlockReason(state, s, apol);
            if (block != null) return block;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (!CanShowApology(rel)) return Loc.Get("game.hos.apol.not_needed");
            if (rel.lastApologyTurn == state.clock.Turn) return Loc.Format("game.hos.apol.cooldown", GameText.Nick(s));
            if (state.player.energy < apol.EnergyCost) return Loc.Format("game.people.act.no_energy", apol.EnergyCost);
            if (apol.MoneyCost > 0 && state.player.money < apol.MoneyCost) return Loc.Format("game.soc.act.no_money", apol.MoneyCost);
            return null;
        }

        // ================= การพูดทางลบ / ด่าในหมวดการคุย (8 หมวด x 6 หัวข้อ = 48 หัวข้อ) =================

        public static ActionOutcome DoNegativeTalk(GameState state, Student s, HostilityCatalog.NegTalkDef topic)
        {
            string block = BlockReason(state, s, topic);
            if (block != null) return Fail(block);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            SocialSystem.EnsureNpcMind(state, s, rel);

            var ep = SocialSystem.EvaluateTalkEnergy(state, s, rel);
            int costE = Math.Max(1, ep.TalkEnergy);
            if (state.player.energy < costE)
                return Fail(Loc.Format("game.people.act.no_energy", costE));

            int turn = state.clock.Turn;
            var snap = Snap.Take(state, rel);
            state.player.energy -= costE;
            state.player.fatigue = Clamp(state.player.fatigue + Math.Max(1, ep.TalkFatigue / 2), 0, 100);
            rel.known = true;
            rel.lastTalkTurn = turn;
            rel.lastHurtTurn = turn;
            rel.conflictCount++;
            if (topic.Severity >= 2) rel.vulgarHits++;
            if (rel.actsTurn != turn) { rel.actsTurn = turn; rel.actsToday = 0; }
            rel.actsToday++;

            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            var myTraits = new HashSet<string>(PersonalityGrowth.PlayerTraits(state));
            uint h = Hash(state.seed ^ 0x55B1, turn, s.id * 37 + StableHash(topic.Id));

            // คำนวณความแรงตามนิสัย + จุดอ่อนจริงของ NPC
            int hateGain = topic.BaseHate;
            int painGain = topic.BasePain;
            int stressGain = topic.BaseStress;

            bool hitVuln = topic.VulnerableTraits.Any(npcTraits.Contains);
            bool resisted = topic.ResistTraits.Any(npcTraits.Contains);
            if (hitVuln) { hateGain = hateGain * 13 / 10; painGain = painGain * 14 / 10; }
            if (resisted) { hateGain = hateGain * 75 / 100; painGain = painGain * 70 / 100; }

            // ตรวจจุดอ่อนตามบริบทจริง (ฐานะ/คะแนนเรียน)
            if (topic.Category == "mock_status" && s.wealth <= 2) { hateGain += 8; painGain += 10; }
            if (topic.Category == "mock_grade" && s.study <= 45) { hateGain += 7; painGain += 8; }
            if (myTraits.Contains("hot_headed") || myTraits.Contains("grumpy") || myTraits.Contains("impulsive"))
                hateGain += 4;
            if (npcTraits.Contains("grudge") || npcTraits.Contains("jealous"))
                hateGain += 5;
            if (npcTraits.Contains("timid") || npcTraits.Contains("sensitive_feelings") || npcTraits.Contains("overthinker"))
                painGain += 6;

            int closeDrop = -(4 + topic.Severity * 4);
            int trustDrop = -(5 + topic.Severity * 4);
            int respectDrop = -(3 + topic.Severity * 3);

            rel.hate = Clamp(rel.hate + hateGain, 0, 100);
            rel.close = Clamp(rel.close + closeDrop, 0, 100);
            rel.trust = Clamp(rel.trust + trustDrop, 0, 100);
            rel.respect = Clamp(rel.respect + respectDrop, 0, 100);
            rel.npcPain = Clamp(rel.npcPain + painGain, 0, 100);
            rel.npcStress = Clamp(rel.npcStress + stressGain, 0, 100);
            rel.npcHappiness = Clamp(rel.npcHappiness - (6 + topic.Severity * 4), 0, 100);
            s.mood = Clamp(s.mood - (6 + topic.Severity * 4), 0, 100);
            s.stress = Clamp(s.stress + stressGain / 2, 0, 100);
            rel.sinAgainstNpc += topic.SinWeight;
            if (rel.hate >= 35 || topic.Severity >= 2) rel.hadRift = true;
            rel.situationId = "hurt_by_player";
            rel.situationUntilTurn = turn + 4 + topic.Severity * 2;

            // ผลต่อผู้เล่น (Conduct, Sin, ความรู้สึกผิดของคนนิสัยดี, หรือความโกรธ)
            state.player.conduct = Clamp(state.player.conduct - topic.ConductCost, 0, 100);
            AddSuspicion(state, topic.SinWeight, topic.Category == "humiliate_public" ? "public_shamer" : "verbal_abuser");
            state.player.lastHostileActTurn = turn;
            state.player.sinActsTotal++;

            var notes = new List<string>();
            if (myTraits.Contains("honest") || myTraits.Contains("kind") || myTraits.Contains("considerate"))
            {
                TurnEngine.AddHappiness(state.player, -4);
                notes.Add(Loc.Get("game.hos.note.player_guilt"));
            }

            // NPC ตอบโต้กลับทันทีตามบุคลิก (สายหัวร้อน/ใจนักเลงด่าสวนกลับ!)
            bool counterSnap = (npcTraits.Contains("hot_headed") || npcTraits.Contains("brave") || npcTraits.Contains("loyal_bro") || s.bullyArchetype > 0)
                && (h % 100u) < 62u;
            string replyKey;
            if (counterSnap)
            {
                int hurtPlayer = 4 + topic.Severity * 2;
                TurnEngine.AddHappiness(state.player, -hurtPlayer);
                SetPlayerBadMood(state, "angry", turn + 2);
                replyKey = "game.hos.nt.reply.snap_back";
            }
            else if (npcTraits.Contains("timid") || npcTraits.Contains("sensitive_feelings") || s.depressed)
            {
                replyKey = "game.hos.nt.reply.hurt_cry";
                CheckNpcDepressionTrigger(state, s, rel, turn, state.player.studentId);
            }
            else if (resisted)
            {
                replyKey = "game.hos.nt.reply.cold_brush";
            }
            else
            {
                replyKey = "game.hos.nt.reply.angry_glare";
            }

            // พยานและการลุกลามระดับแก๊ง/ห้อง
            int witnessChance = topic.PublicRisk + (myTraits.Contains("social_media") || myTraits.Contains("gossip") ? 15 : 0);
            bool hasWitness = (int)((h >> 8) % 100u) < Clamp(witnessChance, 10, 95);
            RecordIncident(state, state.player.studentId, s.id, topic.Id, topic.Severity, hasWitness);

            string escNote = ApplyGangAndClassEscalation(state, s, rel, topic.Severity, hasWitness, topic.SinWeight,
                topic.Category == "humiliate_public");
            if (!string.IsNullOrEmpty(escNote)) notes.Add(escNote);

            // ตรวจว่าถึงลิมิตจน NPC ฟ้องครู/ผู้ใหญ่หรือไม่
            // ฟ้องแล้วครูสืบเงียบ ผู้เล่นไม่รู้ตัว จึงไม่บอกในการ์ดผลลัพธ์ (แกน G ข้อ G1)
            bool reportedNow = TryFileReport(state, s, rel, topic.Id, "game.hos.nt." + topic.Id, topic.Severity,
                topic.ReportRisk + (hasWitness ? 14 : 0), hasWitness, h);

            // คิวผลสะท้อนภายหลัง (Consequences) · ถ้าฟ้องครูไปแล้วในเทิร์นนี้ ไม่ตั้งคิว teacher_report ซ้ำจากเหตุการณ์เดิม
            if (!(reportedNow && topic.ConsequenceKind == "teacher_report"))
                QueueHostilityConsequence(state, s, topic.ConsequenceKind, topic.Id, topic.Severity, turn, h);

            // เชื่อมความรัก: ถ้าคบอยู่หรือหวั่นไหว -> เพิ่ม Toxicity / อาจกลายเป็น Teasing ถ้าระดับเบา
            RomanceSystem.OnHostileAct(state, s, rel, topic.Severity, isBully: false);

            // บันทึกความทรงจำ + ซิงก์สถานะ
            RecordHostilityMemory(state, rel, "insult", topic.Id, -hateGain, "game.hos.mem.insult", "s:" + s.id, "k:game.hos.nt." + topic.Id);
            EvaluateHateStatus(state, s, rel);
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            CliqueSystem.ApplyCliqueRipple(state, s, -22 - topic.Severity * 6, closeDrop, trustDrop);
            TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.insult", "s:" + s.id, "k:game.hos.nt." + topic.Id);

            string nick = GameText.Nick(s);
            string head = Loc.Format(replyKey, nick, topic.Label);
            return new ActionOutcome(true, head, string.Join("\n", notes), snap.Diff(state, s, rel));
        }

        // ================= การกลั่นแกล้ง (Action แยกบนการ์ด NPC · ใช้พลังงาน 1⚡ เสมอ) =================

        public static ActionOutcome DoBullyAction(GameState state, Student s, HostilityCatalog.BullyActionDef act)
        {
            string block = BullyBlockReason(state, s, act);
            if (block != null) return Fail(block);

            int costE = act.EnergyCost; // พลังงาน 1 ทุกแบบ (คงตามสเปกเดิม)
            int turn = state.clock.Turn;
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            SocialSystem.EnsureNpcMind(state, s, rel);

            var snap = Snap.Take(state, rel);
            state.player.energy -= costE;
            rel.known = true;
            rel.lastTalkTurn = turn;
            rel.lastHurtTurn = turn;
            rel.lastBullyTurn = turn;
            rel.bullyHits++;
            if (act.Severity >= 2) rel.severeBullyHits++;
            rel.conflictCount += act.Severity;
            rel.hadRift = true;

            s.bulliedCount++;
            s.lastBulliedBy = state.player.studentId;

            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            var myTraits = new HashSet<string>(PersonalityGrowth.PlayerTraits(state));
            uint h = Hash(state.seed ^ 0x91E3, turn, s.id * 43 + StableHash(act.Id));

            int hateGain = act.HateDelta + (npcTraits.Contains("grudge") ? 6 : 0);
            int painGain = act.PainDelta + (IsVulnerableTarget(state, s) ? 10 : 0);
            int stressGain = act.StressDelta;

            rel.hate = Clamp(rel.hate + hateGain, 0, 100);
            rel.close = Clamp(rel.close - (6 + act.Severity * 6), 0, 100);
            rel.trust = Clamp(rel.trust - (8 + act.Severity * 6), 0, 100);
            rel.respect = Clamp(rel.respect - (4 + act.Severity * 4), 0, 100);
            rel.npcPain = Clamp(rel.npcPain + painGain, 0, 100);
            rel.npcStress = Clamp(rel.npcStress + stressGain, 0, 100);
            rel.npcHappiness = Clamp(rel.npcHappiness - (10 + act.Severity * 7), 0, 100);
            s.mood = Clamp(s.mood - (10 + act.Severity * 7), 0, 100);
            s.stress = Clamp(s.stress + stressGain, 0, 100);
            s.problem = "bullied";
            s.problemArg = state.player.studentId;
            s.problemSince = turn;
            rel.sinAgainstNpc += act.SinWeight;
            rel.situationId = act.PublicShame ? "rumor_target" : "hurt_by_player";
            rel.situationUntilTurn = turn + 5 + act.Severity * 3;

            int conductCost = act.ConductCost + (myTraits.Contains("sly") ? -1 : 0);
            state.player.conduct = Clamp(state.player.conduct - Math.Max(1, conductCost), 0, 100);
            AddSuspicion(state, act.SinWeight, act.SinTag);
            state.player.lastHostileActTurn = turn;
            state.player.sinActsTotal++;

            var notes = new List<string>();
            // ผลตอบแทนเฉพาะทางของการแกล้งบางรูปแบบ
            if (act.MoneyGain > 0)
            {
                int amt = act.MoneyGain + (s.wealth >= 4 ? 40 : s.wealth <= 2 ? -20 : 0);
                state.player.money += amt;
                notes.Add(Loc.Format("game.hos.bully.gain_money", amt));
            }
            if (act.StudyGain > 0)
            {
                state.player.study = Clamp(state.player.study + act.StudyGain, 0, 100);
                notes.Add(Loc.Format("game.hos.bully.gain_study", act.StudyGain));
            }
            if (myTraits.Contains("honest") || myTraits.Contains("kind"))
            {
                TurnEngine.AddHappiness(state.player, -(3 + act.Severity * 2));
                notes.Add(Loc.Get("game.hos.note.player_guilt"));
            }

            // คำนวณพยาน (นิสัย sly ลดโอกาสคนเห็นในระดับเบา-กลาง, gossip/social_media ขยายการแพร่กระจาย)
            int witChance = act.WitnessChance
                - (myTraits.Contains("sly") && !act.PublicShame ? 15 : 0)
                + (act.PublicShame && (myTraits.Contains("gossip") || myTraits.Contains("social_media")) ? 15 : 0);
            bool hasWitness = (int)((h >> 6) % 100u) < Clamp(witChance, 15, 95);
            RecordIncident(state, state.player.studentId, s.id, act.Id, act.Severity, hasWitness);

            if (act.PublicShame)
                NpcLifeSystem.AddGossip(state, "bullied_public", state.player.studentId, s.id, act.Severity);

            // ลุกลามระดับแก๊ง/ทั้งชั้น
            string escNote = ApplyGangAndClassEscalation(state, s, rel, act.Severity, hasWitness, act.SinWeight, act.PublicShame);
            if (!string.IsNullOrEmpty(escNote)) notes.Add(escNote);

            // ตรวจภาวะซึมเศร้าของเหยื่อ
            if (CheckNpcDepressionTrigger(state, s, rel, turn, state.player.studentId))
                notes.Add(Loc.Format("game.hos.note.npc_depressed", GameText.Nick(s)));

            // การตอบโต้กลับทันที (สายใจนักเลง/หัวร้อนด่าสวนและปะทะกลับ)
            if ((npcTraits.Contains("hot_headed") || npcTraits.Contains("loyal_bro") || npcTraits.Contains("brave")) && act.Severity >= 2 && (h % 100u) < 55u)
            {
                TurnEngine.AddHappiness(state.player, -(5 + act.Severity * 2));
                SetPlayerBadMood(state, "angry", turn + 2);
                notes.Add(Loc.Format("game.hos.note.npc_fought_back", GameText.Nick(s)));
            }

            // เชื่อมความรัก
            RomanceSystem.OnHostileAct(state, s, rel, act.Severity, isBully: true);

            // คิวผลสะท้อนภายหลัง
            QueueHostilityConsequence(state, s, act.Severity >= 2 ? "revenge_plot" : "grudge_flare", act.Id, act.Severity, turn, h);

            RecordHostilityMemory(state, rel, "bully", act.Id, -(hateGain + 10), "game.hos.mem.bully", "s:" + s.id, "k:game.hos.bully." + act.Id);
            EvaluateHateStatus(state, s, rel);
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            CliqueSystem.ApplyCliqueRipple(state, s, -28 - act.Severity * 8, -(6 + act.Severity * 4), -(6 + act.Severity * 4));
            TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.bully", "s:" + s.id, "k:game.hos.bully." + act.Id);

            // ตรวจการฟ้องครู/ผู้ใหญ่
            int reportChance = act.ReportChance + (hasWitness ? 16 : 0) + (rel.hate >= 65 ? 18 : 0) + (s.depressed ? 20 : 0);
            TryFileReport(state, s, rel, act.Id, "game.hos.bully." + act.Id, act.Severity, reportChance, hasWitness, h);

            string head = Loc.Format("game.hos.bully.res." + act.Id, GameText.Nick(s));
            return new ActionOutcome(true, head, string.Join("\n", notes), snap.Diff(state, s, rel));
        }

        // ================= ระบบ "ขอโทษ" 4 รูปแบบ =================

        public static ActionOutcome DoApologize(GameState state, Student s, HostilityCatalog.ApologyDef apol)
        {
            string block = ApologyBlockReason(state, s, apol);
            if (block != null) return Fail(block);

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            int turn = state.clock.Turn;

            var snap = Snap.Take(state, rel);
            state.player.energy -= apol.EnergyCost;
            if (apol.MoneyCost > 0) state.player.money -= apol.MoneyCost;
            if (apol.RepSelfCost > 0) state.player.recognition = Clamp(state.player.recognition - apol.RepSelfCost, 0, 100);
            rel.lastApologyTurn = turn;
            rel.apologyCount++;

            var npcTraits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            var myTraits = new HashSet<string>(PersonalityGrowth.PlayerTraits(state));

            int speech = SkillOf(state, "speech");
            int chance = apol.BaseSuccess
                + speech / 4
                + (state.player.conduct - 65) / 4
                + Math.Min(15, (rel.apologyCount - 1) * 8) // ขอโทษซ้ำด้วยความพยายามช่วยเพิ่มโอกาส
                - rel.hate / 3
                - Math.Min(24, rel.sinAgainstNpc / 2);

            if (npcTraits.Contains("forgiving") || npcTraits.Contains("kind") || npcTraits.Contains("easygoing")) chance += 18;
            if (npcTraits.Contains("grudge") || npcTraits.Contains("jealous")) chance -= 24;
            if (npcTraits.Contains("sensitive_feelings") && apol.Id == "sincere_private") chance += 10;
            if (myTraits.Contains("honest") && apol.Id != "halfhearted_sarcastic") chance += 8;
            if (apol.Id == "public_apology" && rel.tagBurned) chance += 12;
            if (s.depressed && apol.Id == "halfhearted_sarcastic") chance = 5;

            uint roll = Hash(state.seed ^ 0x33A9, turn, s.id * 29 + rel.apologyCount * 17 + StableHash(apol.Id)) % 100u;
            bool ok = (int)roll < Clamp(chance, 6, 94);
            string nick = GameText.Nick(s);

            if (ok)
            {
                int drop = apol.HateDropOk + (npcTraits.Contains("forgiving") ? 8 : 0);
                rel.hate = Clamp(rel.hate - drop, 0, 100);
                rel.npcPain = Clamp(rel.npcPain - (drop * 2 / 3), 0, 100);
                rel.close = Clamp(rel.close + (apol.Id == "public_apology" ? 8 : 5), 0, 100);
                rel.trust = Clamp(rel.trust + (apol.Id == "compensate" ? 8 : 5), 0, 100);
                rel.respect = Clamp(rel.respect + (apol.Id == "public_apology" ? 8 : 4), 0, 100);
                rel.npcHappiness = Clamp(rel.npcHappiness + 10, 0, 100);
                s.mood = Clamp(s.mood + 10, 0, 100);

                if (rel.hate <= RedeemHateMax)
                {
                    rel.apologyForgiven = true;
                    rel.tagBurned = false;
                    rel.tagTerrified = false;
                    rel.hadRift = false;
                    if (rel.situationId == "hurt_by_player") rel.situationId = "normal";
                    if (s.problem == "bullied" && s.problemArg == state.player.studentId) { s.problem = ""; s.problemArg = -1; }
                }

                // ลดบาปและความเกลียดชังระดับห้อง/แก๊ง
                int sinHeal = apol.Id == "public_apology" ? 8 : apol.Id == "compensate" ? 6 : 4;
                AddSuspicion(state, -sinHeal, null);
                if (state.social != null && apol.Id == "public_apology")
                {
                    state.social.classHostility = Math.Max(0, state.social.classHostility - 12);
                    ReduceCliqueHostility(state, s.cliqueId, 18);
                }
                else ReduceCliqueHostility(state, s.cliqueId, 8);

                TurnEngine.AddHappiness(state.player, 4);
                RecordHostilityMemory(state, rel, "apology", apol.Id, +20, "game.hos.mem.apol_ok", "s:" + s.id);
                EvaluateHateStatus(state, s, rel);
                SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);

                // เช็คปลดล็อกเส้นทางความรัก Enemies-to-Lovers / Redemption
                RomanceSystem.OnSincereApology(state, s, rel);
                TurnEngine.AddFeed(state, "Smile", "game.hos.feed.apol_ok", "s:" + s.id);

                return new ActionOutcome(true, Loc.Format("game.hos.apol.res.ok." + apol.Id, nick), "", snap.Diff(state, s, rel));
            }
            else
            {
                int gain = apol.HateGainFail;
                rel.hate = Clamp(rel.hate + gain, 0, 100);
                rel.npcPain = Clamp(rel.npcPain + gain / 2, 0, 100);
                if (apol.Id == "halfhearted_sarcastic")
                {
                    AddSuspicion(state, 6, "verbal_abuser");
                    rel.trust = Clamp(rel.trust - 8, 0, 100);
                }
                TurnEngine.AddHappiness(state.player, -3);
                RecordHostilityMemory(state, rel, "apology", apol.Id, -12, "game.hos.mem.apol_fail", "s:" + s.id);
                EvaluateHateStatus(state, s, rel);
                SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
                TurnEngine.AddFeed(state, "FaceWarn", "game.hos.feed.apol_fail", "s:" + s.id);

                string detail = gain > 0 ? "" : Loc.Format("game.hos.apol.res.still_angry", nick);
                return new ActionOutcome(true, Loc.Format("game.hos.apol.res.fail." + apol.Id, nick), detail, snap.Diff(state, s, rel));
            }
        }

        // ================= ความเกลียดชังระดับแก๊งและทั้งชั้น (Gang / Class Escalation) =================

        public static string ApplyGangAndClassEscalation(GameState state, Student victim, Relation rel,
            int severity, bool hasWitness, int sinWeight, bool publicShame)
        {
            if (state?.social == null || victim == null) return "";
            var soc = state.social;
            int turn = state.clock?.Turn ?? 0;
            bool isWeak = IsVulnerableTarget(state, victim);
            bool isLeader = victim.cliqueRole == "leader" && victim.cliqueId >= 0;

            string note = "";

            // 1. ลุกลามระดับแก๊งเมื่อแกล้งสมาชิกหรือแกนนำแก๊ง
            if (victim.cliqueId >= 0)
            {
                var clique = CliqueSystem.FindClique(state, victim.cliqueId);
                if (clique != null)
                {
                    int gangGain = severity * (isLeader ? 18 : 9) + (hasWitness ? 6 : 0);
                    var ch = FindOrCreateCliqueHostility(soc, clique.id);
                    ch.hostility = Clamp(ch.hostility + gangGain, 0, 100);

                    // กระจาย Hate ไปให้เพื่อนร่วมแก๊งของเหยื่อ
                    int rippleHate = isLeader ? (8 + severity * 6) : (3 + severity * 3);
                    foreach (int mid in clique.memberIds)
                    {
                        if (mid == victim.id || mid == state.player.studentId) continue;
                        if (mid < 0 || mid >= state.world.students.Count) continue;
                        var m = state.world.students[mid];
                        var mRel = PeopleSystem.FindOrCreateStudentRelation(state, m);
                        mRel.hate = Clamp(mRel.hate + rippleHate, 0, 100);
                        mRel.trust = Clamp(mRel.trust - rippleHate / 2, 0, 100);
                        EvaluateHateStatus(state, m, mRel);
                    }

                    // ถ้าผู้เล่นอยู่แก๊งเดียวกับเหยื่อและทำหนัก -> โดนเด้งออกจากแก๊ง!
                    if (soc.playerPrimaryCliqueId == clique.id && (severity >= 2 || ch.hostility >= 55))
                    {
                        CliqueSystem.LeaveClique(state, clique.id);
                        TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.kicked_clique", CliqueSystem.CliqueDisplayName(state, clique));
                    }

                    if (ch.hostility >= 60)
                    {
                        ch.boycottUntilTurn = Math.Max(ch.boycottUntilTurn, turn + 9);
                        AddTraceTag(state, "clique_enemy");
                        note = Loc.Format(isLeader ? "game.hos.esc.gang_leader" : "game.hos.esc.gang_hate",
                            CliqueSystem.CliqueDisplayName(state, clique));
                    }
                }
            }

            // 2. ลุกลามระดับห้อง/ทั้งชั้นเมื่อแกล้งคนไม่มีทางสู้, ประจานกลางห้อง, หรือบาปสะสมหนัก
            int classGain = (publicShame ? 10 + severity * 5 : 0)
                + (isWeak ? 10 + severity * 6 : 0)
                + (hasWitness && severity >= 2 ? 6 : 0);

            if (isWeak) AddTraceTag(state, "bully_weak");

            if (classGain > 0)
            {
                soc.classHostility = Clamp(soc.classHostility + classGain, 0, 100);
                // กระทบความนิยมและชื่อเสียงหลายกลุ่ม
                int repLoss = Math.Max(1, classGain / 6);
                state.player.recognition = Clamp(state.player.recognition - repLoss, 0, 100);
                for (int g = 0; g < CreationCatalog.Groups.Length && g < state.player.reputation.Length; g++)
                    if (g != 1) // กลุ่ม troll ไม่ลดเท่ากลุ่มอื่น
                        state.player.reputation[g] = Clamp(state.player.reputation[g] - Math.Max(1, repLoss / 2), 0, 100);

                // หากทั้งห้องเกลียดถึงขั้นสุด (>= 65) แผ่ Hate ไปเพื่อนร่วมห้องทั้งหมด!
                if (soc.classHostility >= 65)
                {
                    foreach (var peer in SocialSystem.ActiveClassmates(state))
                    {
                        if (peer.id == victim.id) continue;
                        var pRel = PeopleSystem.FindOrCreateStudentRelation(state, peer);
                        if (pRel.close >= 75) continue;
                        pRel.hate = Clamp(pRel.hate + 6, 0, 100);
                        EvaluateHateStatus(state, peer, pRel);
                    }
                    string classNote = Loc.Get(isWeak ? "game.hos.esc.class_weak_outrage" : "game.hos.esc.class_hate");
                    note = string.IsNullOrEmpty(note) ? classNote : note + "\n" + classNote;
                }
            }

            return note;
        }

        public static bool IsVulnerableTarget(GameState state, Student s)
        {
            if (s == null) return false;
            var ts = PeopleSystem.EffectiveTraitsOf(state, s);
            bool softTrait = ts.Contains("timid") || ts.Contains("loner") || ts.Contains("shy") || ts.Contains("sensitive_feelings");
            return s.depressed || (softTrait && s.cliqueId < 0) || (ts.Contains("timid") && s.bullyArchetype == 0);
        }

        public static int GetCliqueHostility(GameState state, int cliqueId)
        {
            if (state?.social?.cliqueHostilities == null || cliqueId < 0) return 0;
            for (int i = 0; i < state.social.cliqueHostilities.Count; i++)
                if (state.social.cliqueHostilities[i].cliqueId == cliqueId)
                    return state.social.cliqueHostilities[i].hostility;
            return 0;
        }

        static CliqueHostility FindOrCreateCliqueHostility(SocialState soc, int cliqueId)
        {
            if (soc.cliqueHostilities == null) soc.cliqueHostilities = new List<CliqueHostility>();
            for (int i = 0; i < soc.cliqueHostilities.Count; i++)
                if (soc.cliqueHostilities[i].cliqueId == cliqueId) return soc.cliqueHostilities[i];
            var ch = new CliqueHostility { cliqueId = cliqueId, hostility = 0, boycottUntilTurn = -1 };
            soc.cliqueHostilities.Add(ch);
            return ch;
        }

        static void ReduceCliqueHostility(GameState state, int cliqueId, int amount)
        {
            if (state?.social?.cliqueHostilities == null || cliqueId < 0) return;
            for (int i = 0; i < state.social.cliqueHostilities.Count; i++)
            {
                if (state.social.cliqueHostilities[i].cliqueId == cliqueId)
                {
                    state.social.cliqueHostilities[i].hostility = Math.Max(0, state.social.cliqueHostilities[i].hostility - amount);
                    return;
                }
            }
        }

        // ================= การฟ้องครู & เทิร์นประจำวัน (Depression, Toxic NPCs, Sin, Endings) =================

        /// <summary>
        /// เหยื่อตัดสินใจว่าจะฟ้องครูไหม (ทางเดียวที่เหยื่อฟ้อง ทั้งตอนผู้เล่นทำ และตอนผลตามหลังถึงกำหนด)
        /// ฟ้องแล้วส่งเข้า InvestigationSystem.FileCase: ครูสืบเงียบ 1–2 เทิร์นก่อนเปิดห้องสอบสวน
        /// </summary>
        static bool TryFileReport(GameState state, Student victim, Relation rel, string incidentKind,
            string incidentLabelKey, int severity, int baseChance, bool hasWitness, uint h)
        {
            if (state?.social == null || victim == null || rel == null) return false;
            if (InvestigationSystem.HasCase(state) && !InvestigationSystem.IsSilent(state)) return false;
            int turn = state.clock.Turn;
            if (turn - rel.lastReportTurn < 3) return false; // ไม่ฟ้องคนเดิมติดกันทุกเทิร์น

            // ต้องถึงจุดลิมิต (Hate >= 45 หรือโดนแกล้งระดับกลาง-หนัก หรือโดนซ้ำ >= 2 ครั้ง)
            bool reachedLimit = rel.hate >= 45 || severity >= 2 || rel.bullyHits >= 2 || victim.depressed;
            if (!reachedLimit) return false;

            var traits = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, victim));
            int chance = baseChance
                + (rel.hate >= 70 ? 22 : rel.hate >= 50 ? 12 : 0)
                + (rel.bullyHits >= 3 ? 18 : 0)
                + (state.player.suspicion >= SuspicionBadge ? 12 : 0);

            if (traits.Contains("rule_follower") || traits.Contains("honest") || traits.Contains("brave")) chance += 16;
            if (traits.Contains("timid") && !hasWitness && rel.bullyHits < 3) chance -= 18; // คนขี้กลัวจะกล้าฟ้องเมื่อมีพยานหรือทนไม่ไหวแล้ว
            if (traits.Contains("loyal_bro") && severity < 3) chance -= 10; // ชอบเคลียร์เองมากกว่าฟ้องครู

            if ((int)((h >> 14) % 100u) >= Clamp(chance, 8, 92)) return false;

            // รวบรวมพยานจากเพื่อนร่วมห้อง/แก๊ง
            var witnesses = new List<int>();
            if (hasWitness)
            {
                foreach (var peer in SocialSystem.ActiveClassmates(state))
                {
                    if (witnesses.Count == 3) break;
                    if (peer.id == victim.id) continue;
                    if ((peer.cliqueId > 0 && peer.cliqueId == victim.cliqueId) || peer.id == victim.friend || ((h + (uint)peer.id) % 5u) == 0u)
                        witnesses.Add(peer.id);
                }
            }

            if (!InvestigationSystem.FileCase(state, victim, incidentKind, incidentLabelKey, severity, witnesses)) return false;
            rel.reportedCount++;
            rel.lastReportTurn = turn;
            return true;
        }

        /// <summary>ผลตามหลังแบบ teacher_report ถึงกำหนด: เหยื่อที่ยังเกลียดระดับเป็นปรปักษ์ขึ้นไปไปฟ้องครู (ครูสืบเงียบ ไม่ขึ้นฟีด)</summary>
        public static void FileReportFromConsequence(GameState state, Student target, Relation rel, string topicId, int severity)
        {
            if (state?.social == null || target == null || rel == null || rel.hate < HateHostile) return;
            if (InvestigationSystem.HasCase(state) && !InvestigationSystem.IsSilent(state)) return;
            // ไม่ฟ้องเหตุการณ์เดิมซ้ำหากคดีของเหยื่อคนนี้ถูกตัดสินและบันทึก reported ไปแล้วทั้งหมด
            if (state.social.recentIncidents != null && state.player != null)
            {
                bool hasUnreported = state.social.recentIncidents.Any(x =>
                    x != null && x.actorId == state.player.studentId && x.victimId == target.id && !x.reported);
                if (!hasUnreported) return;
            }
            string label = HostilityCatalog.FindNegTalk(topicId) != null ? "game.hos.nt." + topicId
                : HostilityCatalog.FindBullyAction(topicId) != null ? "game.hos.bully." + topicId : "";
            if (InvestigationSystem.FileCase(state, target, topicId, label, Clamp(severity, 1, 3), new List<int>()))
            {
                rel.reportedCount++;
                rel.lastReportTurn = state.clock?.Turn ?? 0;
            }
        }

        /// <summary>กำหนด NPC สายนิสัยเสีย/ชอบด่าและบูลลี่ 10–15% ให้โลก (รองรับทั้งโลกใหม่และเซฟเก่า)</summary>
        public static void EnsureToxicNpcs(GameState state)
        {
            if (state?.world?.students == null || state.social == null) return;
            if (state.social.npcToxicInitV1) return;
            state.social.npcToxicInitV1 = true;

            for (int i = 0; i < state.world.students.Count; i++)
                AssignToxicArchetypeForStudent(state, state.world.students[i]);
        }

        public static void AssignToxicArchetypeForStudent(GameState state, Student s)
        {
            if (s == null || state?.player == null || s.id == state.player.studentId) return;
            uint h = Hash(state.seed ^ 0xB011, 7, s.id);
            var traits = s.traits != null ? new HashSet<string>(s.traits) : new HashSet<string>();

            // โอกาสพื้นฐาน ~12% ปรับตามกลุ่มและนิสัย
            int chance = 10;
            if (s.group == 1) chance += 10; // troll
            if (s.group == 2) chance += 4;  // jock
            if (traits.Contains("hot_headed") || traits.Contains("sly") || traits.Contains("jealous") || traits.Contains("rule_breaker") || traits.Contains("gossip") || traits.Contains("selfish"))
                chance += 12;
            if (traits.Contains("kind") || traits.Contains("forgiving") || traits.Contains("selfless") || traits.Contains("timid") || traits.Contains("volunteer"))
                chance -= 12;

            if ((int)(h % 100u) >= Clamp(chance, 2, 30))
            {
                s.bullyArchetype = 0;
                return;
            }

            // เลือกบุคลิกสายแสบ 1..4
            if (traits.Contains("gossip") || traits.Contains("sly")) s.bullyArchetype = 2;       // เจ้าเล่ห์/ปล่อยข่าว
            else if (traits.Contains("hot_headed") || traits.Contains("rule_breaker")) s.bullyArchetype = 3; // ข่มเหง/ไถของ
            else if (traits.Contains("funny") || traits.Contains("show_off")) s.bullyArchetype = 4; // ขี้แกล้งปากแข็ง (ต่อยอด teasing_crush ได้)
            else s.bullyArchetype = 1 + (int)((h >> 8) % 4u);
        }

        /// <summary>เดินระบบความเกลียดชัง ซึมเศร้า บาป NPC สายบูลลี่ และ Ending ทุกต้นเทิร์นใหม่</summary>
        public static void OnTurnAdvance(GameState state, Random rng) =>
            OnTurnAdvance(state, rng, SocialSystem.ActiveClassmates(state));

        internal static void OnTurnAdvance(GameState state, Random rng, List<Student> classmates)
        {
            if (state?.player == null || state.social == null || state.clock == null) return;
            if (state.player.ended || (state.study != null && state.study.graduated)) return;

            EnsureMigrated(state);
            EnsureToxicNpcs(state);
            int turn = state.clock.Turn;

            // 1. เดินภาวะซึมเศร้า & Bad Ending "ไม่กล้ากลับไปโรงเรียนอีก" ของผู้เล่น
            ProcessPlayerDepressionAndWithdrawnEnding(state, turn);
            if (state.player.ended) return;

            // 2. เดินภาวะซึมเศร้าและการฟื้นตัวของ NPC + Hate Decay ช้า ๆ เมื่อไม่มีเรื่อง
            ProcessNpcDepressionAndHateDecay(state, turn, classmates);

            // 3. NPC สายบูลลี่เดินเกมในห้อง (แกล้ง NPC อื่น -> เกิดซึมเศร้า/โดนห้องเกลียด หรือหาเรื่องผู้เล่นผ่านอีเวนต์)
            SimulateToxicNpcActions(state, turn, rng, classmates);

            // 4. เหตุการณ์ความขัดแย้ง (ไม่ทับคิวเหตุการณ์หลัก ไม่เกิดตอนห้องสอบสวนรอเปิด)
            TryQueueHostilitySpecialEvent(state, turn, rng, classmates);

            // 5. ค่อย ๆ ลด classHostility และ cliqueHostility ทีละนิดเมื่อผู้เล่นไม่ก่อเรื่องใหม่
            if (turn % 2 == 0 && state.social.classHostility > 0)
                state.social.classHostility = Math.Max(0, state.social.classHostility - 1);
            if (state.social.cliqueHostilities != null && turn % 3 == 0)
                for (int i = 0; i < state.social.cliqueHostilities.Count; i++)
                    if (state.social.cliqueHostilities[i].hostility > 0)
                        state.social.cliqueHostilities[i].hostility = Math.Max(0, state.social.cliqueHostilities[i].hostility - 1);

            // 6. ระดับเป็นที่สงสัยจางลงเมื่อเลิกก่อเรื่อง (ร่องรอยส่วนใหญ่อ่อนและจางเร็ว แกน G)
            if (state.player.suspicion > 0 && turn - state.player.lastHostileActTurn >= SuspicionDecayQuietTurns && turn % 2 == 0)
                state.player.suspicion = Math.Max(0, state.player.suspicion - 1);

            // 7. คดีที่ครูสืบเงียบ: ผู้เล่นไหวพริบสูงเห็นสัญญาณบาง ๆ (ห้องสอบสวนเปิดจากคิวต้นเทิร์นของ GameScreen เท่านั้น)
            InvestigationSystem.TickSilent(state);
        }

        static void ProcessPlayerDepressionAndWithdrawnEnding(GameState state, int turn)
        {
            var p = state.player;

            if (p.happiness < DepressedLowHapThreshold) p.lowHapStreak++;
            else p.lowHapStreak = 0;

            if (p.happiness <= WithdrawnCritHapThreshold) p.critHapStreak++;
            else p.critHapStreak = 0;

            // ติดภาวะซึมเศร้า
            if (!p.depressed && p.lowHapStreak >= DepressedStreakNeeded)
            {
                p.depressed = true;
                TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.player_depressed");
            }
            // ฟื้นตัวจากภาวะซึมเศร้า
            else if (p.depressed && p.happiness >= 35)
            {
                p.depressed = false;
                TurnEngine.AddFeed(state, "Smile", "game.hos.feed.player_recovered");
            }

            // เตือนก่อนเข้า Ending ถอนตัว
            if (p.critHapStreak == WithdrawnStreakNeeded - 2)
                TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.withdrawn_warn_1");
            else if (p.critHapStreak == WithdrawnStreakNeeded - 1)
                TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.withdrawn_warn_2");
            else if (p.critHapStreak >= WithdrawnStreakNeeded)
                TriggerEnding(state, "withdrawn", "game.hos.end.withdrawn.desc");
        }

        static void ProcessNpcDepressionAndHateDecay(GameState state, int turn, List<Student> classmates)
        {
            if (state.relations != null)
            {
                for (int i = 0; i < state.relations.Count; i++)
                {
                    var rel = state.relations[i];
                    if (rel == null || rel.student < 0 || rel.student >= state.world.students.Count) continue;
                    var s = state.world.students[rel.student];
                    if (SocialSystem.IsGraduatedOrInactive(s)) continue;

                    // ซึมเศร้าของ NPC
                    UpdateNpcRecovery(state, s, rel, turn);

                    // Hate ค่อย ๆ ลดช้ามากถ้าไม่ก่อเรื่องเพิ่ม (คนนิสัย grudge แทบไม่ลดเองเลย)
                    if (rel.hate > 0 && turn - rel.lastHurtTurn >= 5 && turn % 3 == 0)
                    {
                        var traits = PeopleSystem.EffectiveTraitsOf(state, s);
                        int decay = traits.Contains("forgiving") ? 3 : traits.Contains("grudge") ? 0 : 1;
                        if (decay > 0)
                        {
                            rel.hate = Math.Max(0, rel.hate - decay);
                            EvaluateHateStatus(state, s, rel);
                        }
                    }
                }
            }

            foreach (var s in classmates)
                if (PeopleSystem.FindStudentRelation(state, s.id) == null)
                    UpdateNpcRecovery(state, s, null, turn);
        }

        static void UpdateNpcRecovery(GameState state, Student s, Relation rel, int turn)
        {
            if (!s.depressed)
            {
                CheckNpcDepressionTrigger(state, s, rel, turn, -1);
                return;
            }
            bool hasMind = rel?.mindInit == true;
            if (s.mood >= (hasMind ? 42 : 45) && (!hasMind || rel.npcHappiness >= 42)
                && turn - s.depressedSince >= (hasMind ? 4 : 5))
                RecoverNpc(s, rel);
        }

        internal static void RecoverNpc(Student s, Relation rel)
        {
            s.depressed = false;
            s.depressedSince = -1;
            s.bulliedAtRecovery = s.bulliedCount;
            s.severeHitsAtRecovery = rel?.severeBullyHits ?? 0;
            if (s.problem == "depressed") NpcLifeSystem.ClearProblem(s);
        }

        static void SimulateToxicNpcActions(GameState state, int turn, Random rng, List<Student> classmates)
        {
            if (classmates.Count == 0 || rng.Next(100) >= 38) return;
            var bullies = new List<Student>();
            var targets = new List<Student>();
            foreach (var st in classmates)
            {
                if (st.bullyArchetype > 0 && !st.depressed) bullies.Add(st);
                else if (IsVulnerableTarget(state, st) || st.bullyArchetype == 0) targets.Add(st);
            }
            if (bullies.Count == 0 || targets.Count == 0) return;

            var bully = bullies[rng.Next(bullies.Count)];
            var victim = targets[rng.Next(targets.Count)];
            if (bully.id == victim.id) return;

            // NPC สายบูลลี่รังแกเพื่อนในห้อง -> เพิ่ม hate/tension ใน PeerEdge, ลด mood เหยื่อ, บวก npcSinScore
            var edge = CliqueSystem.GetOrCreateEdge(state, bully.id, victim.id);
            edge.bond = Clamp(edge.bond - 14, -100, 100);
            edge.tension = Clamp(edge.tension + 20, 0, 100);
            edge.hate = Clamp(edge.hate + 22, 0, 100);
            edge.bullyCount++;
            edge.lastEventTurn = turn;
            CliqueSystem.UpdateEdgeLabel(edge, bully.cliqueId >= 0 && bully.cliqueId == victim.cliqueId);

            victim.mood = Clamp(victim.mood - 16, 0, 100);
            victim.stress = Clamp(victim.stress + 15, 0, 100);
            victim.bulliedCount++;
            victim.lastBulliedBy = bully.id;
            victim.problem = "bullied";
            victim.problemArg = bully.id;
            victim.problemSince = turn;

            bully.npcSinScore += 12;
            var vRel = PeopleSystem.FindStudentRelation(state, victim.id);
            if (vRel != null && vRel.mindInit)
            {
                vRel.npcHappiness = Clamp(vRel.npcHappiness - 16, 0, 100);
                vRel.npcPain = Clamp(vRel.npcPain + 16, 0, 100);
            }
            CheckNpcDepressionTrigger(state, victim, vRel, turn, bully.id);

            NpcLifeSystem.AddGossip(state, "npc_bullied", bully.id, victim.id, -1);

            // ถ้า NPC สายแสบก่อเรื่องหนักมาก -> เพื่อนในห้องเริ่มเกลียด NPC คนนั้นเช่นกัน!
            if (bully.npcSinScore >= 36 && rng.Next(100) < 40)
            {
                NpcLifeSystem.AddGossip(state, "npc_bully_hated", bully.id, -1, -1);
                TurnEngine.AddFeed(state, "FaceWarn", "game.hos.feed.npc_bully_ostracized", "s:" + bully.id);
            }
        }

        static void TryQueueHostilitySpecialEvent(GameState state, int turn, Random rng, List<Student> classmates)
        {
            var soc = state.social;
            if (soc == null || InvestigationSystem.HasPending(state) || SocialSystem.HasPendingEvent(state)) return;
            if (turn - soc.lastBullyEventTurn < 3) return;
            if (state.clock.week < 2 && turn < 3) return;

            // 1. ครูแนะแนวหรือเพื่อนสนิทเข้ามาช่วยตอนผู้เล่นซึมเศร้า
            if (state.player.depressed && turn - soc.lastGuidanceHealTurn >= 4 && rng.Next(100) < 55)
            {
                var helper = state.relations
                    .Where(r => r != null && r.known && r.student >= 0 && r.student < state.world.students.Count
                        && r.student != state.player.studentId
                        && r.close >= 45 && r.hate < 15 && !SocialSystem.IsGraduatedOrInactive(state.world.students[r.student]))
                    .OrderByDescending(r => r.close).FirstOrDefault();
                int sid = helper != null ? helper.student : -1;
                if (QueueAdHocSocialEvent(state, "hos_depression_support", sid, -1, turn))
                {
                    soc.lastBullyEventTurn = turn;
                    soc.lastGuidanceHealTurn = turn;
                    return;
                }
            }

            // 2. แก๊งหรือทั้งห้องรวมตัวแบนผู้เล่นเมื่อ classHostility >= 65 หรือ cliqueHostility >= 75
            if (soc.classHostility >= 65 && rng.Next(100) < 42)
            {
                var hater = state.relations
                    .Where(r => r != null && r.known && r.student >= 0 && r.student < state.world.students.Count
                        && r.hate >= 45 && !SocialSystem.IsGraduatedOrInactive(state.world.students[r.student]))
                    .OrderByDescending(r => r.hate).FirstOrDefault();
                if (hater != null && QueueAdHocSocialEvent(state, "hos_class_boycott", hater.student, -1, turn))
                {
                    soc.lastBullyEventTurn = turn;
                    return;
                }
            }

            // 3. กรรมตามสนอง (ระดับเป็นที่สงสัยถึง SuspicionKarma): ศัตรูเก่ามาเอาคืนหรือแฉกลางห้อง
            if (state.player.suspicion >= SuspicionKarma && rng.Next(100) < 35)
            {
                var enemy = state.relations
                    .Where(r => r != null && r.known && r.student >= 0 && r.student < state.world.students.Count
                        && r.hate >= 50 && !SocialSystem.IsGraduatedOrInactive(state.world.students[r.student]))
                    .OrderByDescending(r => r.hate).FirstOrDefault();
                if (enemy != null && QueueAdHocSocialEvent(state, "hos_karma_revenge", enemy.student, -1, turn))
                {
                    soc.lastBullyEventTurn = turn;
                    return;
                }
            }

            // 4. เห็น NPC สายแสบกำลังรังแกเหยื่อในห้อง (เลือกช่วยปกป้อง -> ปลดล็อก protector_healer / ฟ้องครู / เพิกเฉย / ร่วมวง)
            if (rng.Next(100) < 28)
            {
                Student bully = null, victim = null;
                foreach (var st in classmates)
                {
                    if (st.problem == "bullied")
                    {
                        // A recent incident must name the actual aggressor, never an arbitrary classmate.
                        var actor = classmates.Find(x => x.id == st.lastBulliedBy);
                        if (actor != null && actor != st && !actor.depressed
                            && CliqueSystem.FindEdge(state, actor.id, st.id)?.bullyCount > 0)
                        {
                            bully = actor;
                            victim = st;
                            break;
                        }
                        continue;
                    }
                    if (bully == null && st.bullyArchetype > 0 && !st.depressed) bully = st;
                    else if (victim == null && IsVulnerableTarget(state, st)) victim = st;
                }
                if (bully != null && victim != null && bully.id != victim.id
                    && QueueAdHocSocialEvent(state, "hos_witness_bully", victim.id, bully.id, turn))
                {
                    soc.lastBullyEventTurn = turn;
                    return;
                }
            }

            // 5. NPC สายแสบเดินมาด่า/หาเรื่องผู้เล่นโดยตรง (โอกาสสูงขึ้นเมื่อความนิยมต่ำหรือไม่มีแก๊ง)
            int targetChance = (TurnEngine.Popularity(state) < 40 || soc.playerPrimaryCliqueId < 0) ? 26 : 12;
            if (rng.Next(100) < targetChance)
            {
                var bullies = new List<Student>();
                foreach (var st in classmates)
                {
                    if (st.id != state.player.studentId && st.bullyArchetype > 0 && !st.depressed)
                    {
                        var r = PeopleSystem.FindStudentRelation(state, st.id);
                        if (r == null || r.close < 55) bullies.Add(st);
                    }
                }
                if (bullies.Count > 0)
                {
                    var b = bullies[rng.Next(bullies.Count)];
                    if (QueueAdHocSocialEvent(state, "hos_toxic_provoke", b.id, -1, turn))
                        soc.lastBullyEventTurn = turn;
                }
            }
        }

        static bool QueueAdHocSocialEvent(GameState state, string eventId, int s1, int s2, int turn)
        {
            var def = SocialCatalog.FindEvent(eventId);
            if (def == null) return false;
            var soc = state.social;
            if (soc.eventCooldowns != null)
            {
                for (int i = 0; i < soc.eventCooldowns.Count; i++)
                    if (soc.eventCooldowns[i].eventId == eventId && turn < soc.eventCooldowns[i].untilTurn)
                        return false;
            }
            if (s1 < 0 && eventId != "hos_depression_support") return false;
            if (state.player != null && s1 == state.player.studentId)
            {
                if (eventId != "hos_depression_support") return false;
                s1 = -1;
            }
            soc.pendingEvent = new PendingSocialEvent
            {
                active = true,
                eventId = eventId,
                primaryStudentId = s1,
                secondaryStudentId = s2,
                turnKey = turn + 1,
                arcStage = 0,
                contextTag = ""
            };
            if (soc.eventCooldowns == null) soc.eventCooldowns = new List<EventCooldown>();
            var cd = soc.eventCooldowns.FirstOrDefault(x => x.eventId == eventId);
            if (cd == null) soc.eventCooldowns.Add(new EventCooldown { eventId = eventId, untilTurn = turn + def.CooldownTurns });
            else cd.untilTurn = turn + def.CooldownTurns;
            return true;
        }

        // ================= การประมวลผล Choice ของอีเวนต์เฉพาะกิจด้านความเกลียดชัง/บูลลี่ =================

        public static bool TryResolveHostilityEvent(GameState state, PendingSocialEvent ev, string choiceId,
            Student s1, Student s2, Relation r1, Relation r2, out string resultKey, out int tone)
        {
            resultKey = "";
            tone = 0;
            if (ev == null) return false;
            int turn = state.clock.Turn;
            var p = state.player;
            var myTraits = new HashSet<string>(PersonalityGrowth.PlayerTraits(state));

            switch (ev.eventId)
            {
                case "hos_witness_bully":
                    // s1 = เหยื่อ, s2 = ตัวบูลลี่
                    if (choiceId == "defend_victim")
                    {
                        if (r1 != null)
                        {
                            r1.known = true;
                            r1.close = Clamp(r1.close + 14, 0, 100);
                            r1.trust = Clamp(r1.trust + 16, 0, 100);
                            r1.respect = Clamp(r1.respect + 14, 0, 100);
                            r1.hate = Math.Max(0, r1.hate - 25);
                            r1.npcPain = Math.Max(0, r1.npcPain - 20);
                            r1.npcHappiness = Clamp(r1.npcHappiness + 14, 0, 100);
                            r1.protectedByPlayer = true;
                            r1.helpedInCrisis = true;
                        }
                        if (s1 != null) { s1.mood = Clamp(s1.mood + 14, 0, 100); if (s1.problem == "bullied") s1.problem = ""; }
                        if (r2 != null) { r2.known = true; r2.hate = Clamp(r2.hate + 20, 0, 100); EvaluateHateStatus(state, s2, r2); }
                        p.conduct = Clamp(p.conduct + 3, 0, 100);
                        p.recognition = Clamp(p.recognition + 4, 0, 100);
                        AddSuspicion(state, -8, null);
                        if (state.social != null) state.social.classHostility = Math.Max(0, state.social.classHostility - 10);
                        TurnEngine.AddHappiness(p, 6);
                        if (s1 != null && r1 != null)
                        {
                            EvaluateHateStatus(state, s1, r1);
                            RomanceSystem.OnProtectedNpc(state, s1, r1);
                        }
                        tone = 1;
                    }
                    else if (choiceId == "report_bully")
                    {
                        if (r1 != null) { r1.known = true; r1.trust = Clamp(r1.trust + 10, 0, 100); r1.respect = Clamp(r1.respect + 8, 0, 100); r1.protectedByPlayer = true; }
                        if (r2 != null) { r2.known = true; r2.hate = Clamp(r2.hate + 28, 0, 100); EvaluateHateStatus(state, s2, r2); }
                        if (s2 != null) s2.npcSinScore = Math.Max(0, s2.npcSinScore - 10);
                        p.conduct = Clamp(p.conduct + 4, 0, 100);
                        AddSuspicion(state, -5, null);
                        TurnEngine.AddHappiness(p, 3);
                        if (s1 != null && r1 != null) RomanceSystem.OnProtectedNpc(state, s1, r1);
                        tone = 1;
                    }
                    else if (choiceId == "join_bully")
                    {
                        if (r1 != null)
                        {
                            r1.known = true;
                            r1.hate = Clamp(r1.hate + 28, 0, 100);
                            r1.npcPain = Clamp(r1.npcPain + 24, 0, 100);
                            r1.bullyHits++;
                            EvaluateHateStatus(state, s1, r1);
                        }
                        if (r2 != null) { r2.known = true; r2.close = Clamp(r2.close + 8, 0, 100); }
                        p.conduct = Clamp(p.conduct - 5, 0, 100);
                        AddSuspicion(state, 16, "bully_weak");
                        if (s1 != null && r1 != null)
                        {
                            ApplyGangAndClassEscalation(state, s1, r1, 2, true, 16, true);
                            CheckNpcDepressionTrigger(state, s1, r1, turn, p.studentId);
                        }
                        tone = -1;
                    }
                    else // ignore_walk_away
                    {
                        if (r1 != null) r1.trust = Clamp(r1.trust - 5, 0, 100);
                        if (myTraits.Contains("kind") || myTraits.Contains("brave")) TurnEngine.AddHappiness(p, -3);
                        tone = 0;
                    }
                    resultKey = "game.soc.ev.hos_witness_bully.res." + choiceId;
                    return true;

                case "hos_toxic_provoke":
                    // s1 = NPC สายแสบที่มาหาเรื่องผู้เล่น
                    if (choiceId == "roast_back")
                    {
                        int power = SkillOf(state, "speech") + SkillOf(state, "cunning") + (myTraits.Contains("hot_headed") || myTraits.Contains("quick_witted") ? 18 : 0);
                        bool win = (int)(Hash(state.seed ^ 0x71, turn, (s1?.id ?? 0) + 1) % 100u) < Clamp(35 + power / 2, 20, 88);
                        if (r1 != null) { r1.known = true; r1.hate = Clamp(r1.hate + 18, 0, 100); r1.conflictCount++; EvaluateHateStatus(state, s1, r1); }
                        if (win)
                        {
                            p.recognition = Clamp(p.recognition + 4, 0, 100);
                            TurnEngine.AddHappiness(p, 4);
                            SetPlayerBadMood(state, "angry", turn + 1);
                            resultKey = "game.soc.ev.hos_toxic_provoke.res.roast_back";
                            tone = 1;
                        }
                        else
                        {
                            TurnEngine.AddHappiness(p, -10);
                            p.conduct = Clamp(p.conduct - 2, 0, 100);
                            SetPlayerBadMood(state, "insulted", turn + 3);
                            resultKey = "game.soc.ev.hos_toxic_provoke.res.roast_back.fail";
                            tone = -1;
                        }
                        if (s1 != null && r1 != null) RomanceSystem.OnTeaseExchange(state, s1, r1);
                    }
                    else if (choiceId == "report_toxic")
                    {
                        if (r1 != null) { r1.known = true; r1.hate = Clamp(r1.hate + 22, 0, 100); EvaluateHateStatus(state, s1, r1); }
                        p.conduct = Clamp(p.conduct + 2, 0, 100);
                        TurnEngine.AddHappiness(p, -2);
                        resultKey = "game.soc.ev.hos_toxic_provoke.res.report_toxic";
                        tone = 0;
                    }
                    else // endure_silent
                    {
                        TurnEngine.AddHappiness(p, -(myTraits.Contains("resilient") || myTraits.Contains("calm") ? 5 : 11));
                        SetPlayerBadMood(state, "bullied", turn + 3);
                        // มีโอกาสที่เพื่อนสนิทหรือคนที่แอบชอบเข้ามาปกป้อง -> protector_healer!
                        var protector = state.relations
                            .Where(r => r != null && r.known && r.student >= 0 && r.student < state.world.students.Count
                                && r.student != (s1?.id ?? -1) && r.close >= 50 && r.hate < 15)
                            .OrderByDescending(r => r.close).FirstOrDefault();
                        if (protector != null && Hash(state.seed ^ 0x88, turn, protector.student) % 100u < 45u)
                        {
                            protector.protectedPlayer = true;
                            TurnEngine.AddHappiness(p, 8);
                            RomanceSystem.OnProtectedByNpc(state, state.world.students[protector.student], protector);
                            resultKey = "game.soc.ev.hos_toxic_provoke.res.endure_saved";
                            tone = 1;
                        }
                        else
                        {
                            resultKey = "game.soc.ev.hos_toxic_provoke.res.endure_silent";
                            tone = -1;
                        }
                    }
                    return true;

                case "hos_class_boycott":
                    if (choiceId == "public_apologize_class")
                    {
                        p.recognition = Clamp(p.recognition - 4, 0, 100);
                        if (state.social != null) state.social.classHostility = Math.Max(0, state.social.classHostility - 28);
                        AddSuspicion(state, -12, null);
                        if (r1 != null) { r1.hate = Math.Max(0, r1.hate - 18); EvaluateHateStatus(state, s1, r1); }
                        TurnEngine.AddHappiness(p, -2);
                        tone = 1;
                    }
                    else if (choiceId == "defy_class")
                    {
                        if (state.social != null) state.social.classHostility = Clamp(state.social.classHostility + 15, 0, 100);
                        p.conduct = Clamp(p.conduct - 3, 0, 100);
                        AddSuspicion(state, 10, "clique_enemy");
                        TurnEngine.AddHappiness(p, -8);
                        SetPlayerBadMood(state, "angry", turn + 3);
                        tone = -1;
                    }
                    else // keep_head_down
                    {
                        TurnEngine.AddHappiness(p, -12);
                        SetPlayerBadMood(state, "ostracized", turn + 4);
                        tone = -1;
                    }
                    resultKey = "game.soc.ev.hos_class_boycott.res." + choiceId;
                    return true;

                case "hos_karma_revenge":
                    if (choiceId == "own_karma")
                    {
                        AddSuspicion(state, -10, null);
                        if (r1 != null) { r1.hate = Math.Max(0, r1.hate - 15); EvaluateHateStatus(state, s1, r1); }
                        p.recognition = Clamp(p.recognition - 3, 0, 100);
                        TurnEngine.AddHappiness(p, -4);
                        tone = 0;
                    }
                    else if (choiceId == "counter_scheme")
                    {
                        int cunning = SkillOf(state, "cunning");
                        bool ok = (int)(Hash(state.seed ^ 0xC4, turn, s1?.id ?? 0) % 100u) < Clamp(28 + cunning / 2 + (myTraits.Contains("sly") ? 15 : 0), 15, 82);
                        if (ok)
                        {
                            AddSuspicion(state, 8, "schemer_bully");
                            resultKey = "game.soc.ev.hos_karma_revenge.res.counter_scheme";
                            tone = 0;
                        }
                        else
                        {
                            p.conduct = Clamp(p.conduct - 6, 0, 100);
                            p.recognition = Clamp(p.recognition - 8, 0, 100);
                            TurnEngine.AddHappiness(p, -12);
                            SetPlayerBadMood(state, "ostracized", turn + 3);
                            resultKey = "game.soc.ev.hos_karma_revenge.res.counter_scheme.fail";
                            tone = -1;
                        }
                        return true;
                    }
                    else // take_the_hit
                    {
                        p.recognition = Clamp(p.recognition - 6, 0, 100);
                        TurnEngine.AddHappiness(p, -14);
                        SetPlayerBadMood(state, "bullied", turn + 3);
                        tone = -1;
                    }
                    resultKey = "game.soc.ev.hos_karma_revenge.res." + choiceId;
                    return true;

                case "hos_depression_support":
                    if (choiceId == "open_up_heal")
                    {
                        TurnEngine.AddHappiness(p, 20);
                        p.depressed = false;
                        p.lowHapStreak = 0;
                        p.critHapStreak = 0;
                        p.badMoodReason = "";
                        if (r1 != null && s1 != null && s1.id != p.studentId)
                        {
                            r1.close = Clamp(r1.close + 8, 0, 100);
                            r1.trust = Clamp(r1.trust + 10, 0, 100);
                            r1.protectedPlayer = true;
                            RomanceSystem.OnProtectedByNpc(state, s1, r1);
                        }
                        tone = 1;
                    }
                    else if (choiceId == "visit_guidance")
                    {
                        TurnEngine.AddHappiness(p, 22);
                        p.depressed = false;
                        p.lowHapStreak = 0;
                        p.critHapStreak = 0;
                        p.fatigue = Math.Max(0, p.fatigue - 12);
                        p.badMoodReason = "";
                        tone = 1;
                    }
                    else // shut_everyone_out
                    {
                        TurnEngine.AddHappiness(p, -4);
                        tone = -1;
                    }
                    resultKey = "game.soc.ev.hos_depression_support.res." + choiceId;
                    return true;
            }
            return false;
        }

        // ================= การเยียวยาภาวะซึมเศร้าผ่านครูแนะแนว / เพื่อน =================

        public static bool TryGuidanceCounselingHeal(GameState state, Teacher t)
        {
            if (state?.player == null || t == null || t.role != "guidance") return false;
            var p = state.player;
            if (!p.depressed && p.happiness >= 28) return false;
            TurnEngine.AddHappiness(p, 18);
            p.depressed = false;
            p.lowHapStreak = 0;
            p.critHapStreak = 0;
            p.badMoodReason = "";
            if (state.social != null) state.social.lastGuidanceHealTurn = state.clock?.Turn ?? 0;
            TurnEngine.AddFeed(state, "Heart", "game.hos.feed.guidance_healed", GameText.TeacherName(t));
            return true;
        }

        // ================= การลดแต้มทัณฑ์บนเมื่อเลื่อนชั้นปีใหม่ =================

        public static void OnNewSchoolYear(GameState state)
        {
            if (state?.player == null) return;
            var p = state.player;
            int newGrade = state.Me?.grade ?? 1;
            if (p.probationPoints > 0 && p.conduct >= 75 && p.lastProbationYear < newGrade - 1)
            {
                p.probationPoints = Math.Max(0, p.probationPoints - 1);
                TurnEngine.AddFeed(state, "Shield", "game.hos.feed.probation_reduced", "n:" + p.probationPoints, "n:" + MaxProbationPoints);
            }
            // ห้องเรียนเปลี่ยนใหม่ ลดความเกลียดระดับห้องลงครึ่งหนึ่ง (ระดับเป็นที่สงสัยไม่รีเซ็ต จางตามเวลาเท่านั้น)
            if (state.social != null)
                state.social.classHostility = state.social.classHostility / 2;
        }

        // ================= Ending Trigger =================

        public static void TriggerEnding(GameState state, string endingId, string summaryKey)
        {
            if (state?.player == null || state.player.ended) return;
            state.player.ended = true;
            state.player.endingId = endingId ?? "";
            state.player.endedTurn = state.clock?.Turn ?? 0;
            state.player.endingSummaryKey = summaryKey ?? "";
            if (endingId == "expelled")
                TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.end_expelled");
            else if (endingId == "withdrawn")
                TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.end_withdrawn");
        }

        // ================= Helpers =================

        public static void SetPlayerBadMood(GameState state, string reason, int untilTurn)
        {
            if (state?.player == null) return;
            state.player.badMoodReason = reason;
            state.player.badMoodUntilTurn = Math.Max(state.player.badMoodUntilTurn, untilTurn);
        }

        /// <summary>เพิ่มหรือลดระดับเป็นที่สงสัย (0-100) · tag = ป้ายร่องรอยของวีรกรรม (เฉพาะตอนเพิ่ม)</summary>
        public static void AddSuspicion(GameState state, int amount, string tag)
        {
            if (state?.player == null || amount == 0) return;
            state.player.suspicion = Clamp(state.player.suspicion + amount, 0, 100);
            if (amount > 0) AddTraceTag(state, tag);
        }

        public static void AddTraceTag(GameState state, string tag)
        {
            if (state?.player == null || string.IsNullOrEmpty(tag)) return;
            if (state.player.sinTags == null) state.player.sinTags = new List<string>();
            if (!state.player.sinTags.Contains(tag)) state.player.sinTags.Add(tag);
        }

        static bool CheckNpcDepressionTrigger(GameState state, Student s, Relation rel, int turn, int byId)
        {
            if (s == null || s.depressed) return false;
            bool trigger = s.mood <= 14
                || (rel != null && rel.mindInit && rel.npcHappiness <= 14)
                || (rel != null && rel.severeBullyHits - s.severeHitsAtRecovery >= 2 && rel.npcPain >= 65)
                || s.bulliedCount - s.bulliedAtRecovery >= 3;
            if (!trigger) return false;

            s.depressed = true;
            s.depressedSince = turn;
            s.problem = "depressed";
            s.problemArg = byId >= 0 ? byId : s.bulliedCount > s.bulliedAtRecovery ? s.lastBulliedBy : -1;
            s.problemSince = turn;
            if (rel != null) { rel.situationId = "feeling_lonely"; rel.situationUntilTurn = turn + 8; }
            NpcLifeSystem.AddGossip(state, "npc_depressed", s.id, -1, -1);
            return true;
        }

        static void RecordIncident(GameState state, int actorId, int victimId, string kind, int severity, bool hasWitness)
        {
            if (state?.social == null) return;
            if (state.social.recentIncidents == null) state.social.recentIncidents = new List<BullyIncident>();
            state.social.recentIncidents.Add(new BullyIncident
            {
                turn = state.clock?.Turn ?? 0,
                actorId = actorId,
                victimId = victimId,
                kind = kind ?? "",
                severity = severity,
                hasWitness = hasWitness,
                reported = false
            });
            if (state.social.recentIncidents.Count > 40)
                state.social.recentIncidents.RemoveRange(0, state.social.recentIncidents.Count - 40);
        }

        static void QueueHostilityConsequence(GameState state, Student s, string kind, string topicId, int sev, int turn, uint h)
        {
            if (state?.social == null || s == null) return;
            if (state.social.delayedQueue == null) state.social.delayedQueue = new List<DelayedConsequence>();
            int delay = 2 + (int)((h >> 18) % 4u);
            state.social.delayedQueue.Add(new DelayedConsequence
            {
                id = state.social.nextConsequenceId++,
                sourceStudentId = s.id,
                targetStudentId = s.id,
                createdTurn = turn,
                triggerTurn = turn + delay,
                kind = string.IsNullOrEmpty(kind) ? "grudge_flare" : kind,
                topicId = topicId,
                subParam = sev.ToString(),
                deltaClose = -2 * sev,
                deltaTrust = -3 * sev,
                deltaRespect = -2 * sev,
                deltaPain = 4 * sev,
                deltaHappiness = -3 * sev,
                isSilent = kind == "grudge_flare"
            });
        }

        static void RecordHostilityMemory(GameState state, Relation rel, string kind, string topicId,
            int sentiment, string summaryKey, params string[] args)
        {
            if (rel == null) return;
            if (rel.memories == null) rel.memories = new List<SocialMemory>();
            rel.memories.Add(new SocialMemory
            {
                id = state.social != null ? state.social.nextMemoryId++ : 0,
                week = state.clock?.week ?? 1,
                day = state.clock?.day ?? 0,
                turn = state.clock?.Turn ?? 0,
                kind = kind,
                topicId = topicId ?? "",
                sentiment = Clamp(sentiment, -100, 100),
                longImpact = true,
                summaryKey = summaryKey,
                summaryArgs = args ?? Array.Empty<string>(),
            });
            if (rel.memories.Count > 28)
            {
                for (int i = 0; i < rel.memories.Count - 28; i++)
                    YearbookSystem.Archive(state, rel, rel.memories[i]);
                rel.memories.RemoveRange(0, rel.memories.Count - 28);
            }
        }

        public static int SkillOf(GameState state, string id)
        {
            int idx = Array.IndexOf(GameCatalog.Skills, id);
            if (idx < 0 || state?.player?.skills == null || idx >= state.player.skills.Length) return 0;
            return state.player.skills[idx];
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint x = (uint)seed * 2654435761u ^ (uint)(a * 374761393) ^ (uint)(b * 668265263);
                x ^= x >> 13;
                x *= 1274126177u;
                return x ^ (x >> 16);
            }
        }

        static int StableHash(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            unchecked
            {
                int h = 23;
                for (int i = 0; i < s.Length; i++) h = h * 31 + s[i];
                return h;
            }
        }
    }
}
