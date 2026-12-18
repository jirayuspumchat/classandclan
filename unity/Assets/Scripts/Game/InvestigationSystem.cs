using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// คดีและห้องสอบสวน (ฉบับเขียนใหม่ 2026-12-06 ดู docs/hostility-rewrite-plan.md และ docs/G-dark-side.md ข้อ G1)
    /// ลำดับเดียว: เหยื่อฟ้องครู (FileCase ทางเดียว) → ครูสืบเงียบ 1–2 เทิร์น ผู้เล่นไม่รู้ตัว → ห้องสอบสวนเปิดจากคิวต้นเทิร์นของ GameScreen
    /// → ผู้เล่นเลือกแนวทางแก้ตัว 5 แบบ → ผู้ฟ้องแย้งกลับ → ครูตัดสิน → ปิดคดี (แต้มทัณฑ์บนครบ 5 = ไล่ออก การ์ดตอนจบเปิดจากคิวเดียวกัน)
    /// </summary>
    public static class InvestigationSystem
    {
        public const int SilentTurnsMin = 1;      // ครูสืบเงียบอย่างน้อยกี่เทิร์นก่อนเรียกตัว
        public const int SilentTurnsMax = 2;      // ครูสืบเงียบมากสุดกี่เทิร์น
        public const int CaseCooldownTurns = 3;   // หลังปิดคดีหนึ่ง เว้นอย่างน้อย 1 สัปดาห์ (3 เทิร์น) ก่อนเปิดคดีใหม่ ยกเว้นความผิดรุนแรงระดับ 3
        public const int HintCunning = 35;        // ไหวพริบเท่านี้ขึ้นไปมีโอกาสเห็นสัญญาณบาง ๆ ระหว่างสืบเงียบ
        public const int CaseSuspicion = 6;       // ระดับเป็นที่สงสัยที่เพิ่มเมื่อโดนเปิดคดี

        /// <summary>มีคดีอยู่ (ทั้งช่วงสืบเงียบและรอเปิดห้องสอบสวน)</summary>
        public static bool HasCase(GameState state) =>
            state?.social?.investigation != null && state.social.investigation.active;

        /// <summary>ห้องสอบสวนพร้อมเปิดแล้ว (พ้นช่วงสืบเงียบ) ใช้กับคิวต้นเทิร์นเท่านั้น</summary>
        public static bool HasPending(GameState state) =>
            HasCase(state) && (state.clock == null || state.clock.Turn >= state.social.investigation.openTurn);

        /// <summary>ครูกำลังสืบเงียบ ผู้เล่นยังไม่รู้ตัว</summary>
        public static bool IsSilent(GameState state) => HasCase(state) && !HasPending(state);

        /// <summary>
        /// ทางเดียวที่คดีเกิดได้ ถ้ามีคดีที่ยังสืบเงียบอยู่ เรื่องใหม่จะรวมเข้าคดีเดิม (ความรุนแรงใช้ค่าสูงสุด พยานรวมกัน หลักฐานหนักขึ้น)
        /// คืน true เมื่อเปิดคดีใหม่หรือรวมคดีสำเร็จ
        /// </summary>
        public static bool FileCase(GameState state, Student accuser, string incidentKind,
            string incidentLabelKey, int severity, List<int> witnesses)
        {
            if (state?.social == null || state.player == null || accuser == null || state.player.ended) return false;
            int turn = state.clock?.Turn ?? 0;
            var inv = state.social.investigation;
            severity = Clamp(severity, 1, 3);

            if (HasCase(state))
            {
                // ห้องสอบสวนเปิดไปแล้ว (หรือตัดสินแล้ว) ไม่รวมกลางทาง เรื่องนี้รอเหยื่อฟ้องใหม่รอบหน้า
                if (!IsSilent(state) || inv.resolved) return false;
                // ไม่รวมเหตุการณ์ซ้ำชนิดเดิมของเหยื่อคนเดิมในเทิร์นเดียวกันซ้ำซ้อนเกินจริง แต่ถ้าทำซ้ำจริงยังรวมคดี
                inv.caseCount++;
                inv.severity = Math.Max(inv.severity, severity);
                if (inv.witnessIds == null) inv.witnessIds = new List<int>();
                if (witnesses != null)
                    foreach (int w in witnesses)
                        if (!inv.witnessIds.Contains(w) && w != inv.accuserId) inv.witnessIds.Add(w);
                inv.evidenceScore = Clamp(inv.evidenceScore + 10 + severity * 4, 15, 98);
                return true;
            }

            // เว้นระยะไม่ให้เปิดคดีใหม่ทันทีหลังเพิ่งปิดห้องสอบสวน (ไม่เกิน 1 คดีต่อสัปดาห์สำหรับคดีเบา-กลาง · คดีรุนแรงระดับ 3 ยังเปิดได้แต่ครูสืบเต็มเวลา)
            bool inCooldown = state.clock != null && state.social.lastInvestigationCloseTurn >= 0
                && turn - state.social.lastInvestigationCloseTurn < CaseCooldownTurns;
            if (inCooldown && severity < 3) return false;

            var teacher = PickInvestigatingTeacher(state, severity);
            int priorAgainstSame = state.social.recentIncidents != null
                ? state.social.recentIncidents.Count(x => x != null && x.actorId == state.player.studentId && x.victimId == accuser.id && !x.reported)
                : 0;
            int witCount = witnesses != null ? witnesses.Count : 0;
            int evidence = Clamp(
                18 + severity * 16 + witCount * 16 + Math.Min(24, priorAgainstSame * 8) + state.player.suspicion / 4,
                15, 98);
            int silent = inCooldown
                ? Math.Max(SilentTurnsMax, CaseCooldownTurns - (turn - state.social.lastInvestigationCloseTurn))
                : SilentTurnsMin + (int)(Hash(state.seed ^ 0x51E7, turn, accuser.id) % (uint)(SilentTurnsMax - SilentTurnsMin + 1));

            state.social.investigation = new PendingInvestigation
            {
                active = true,
                openTurn = turn + silent,
                hinted = false,
                caseCount = 1,
                accuserId = accuser.id,
                teacherId = teacher != null ? teacher.id : -1,
                witnessIds = witnesses != null ? new List<int>(witnesses) : new List<int>(),
                incidentKind = incidentKind ?? "",
                incidentLabelKey = incidentLabelKey ?? "",
                severity = severity,
                evidenceScore = evidence,
                stage = 0,
                playerDefense = "",
                npcRebutted = false,
                npcRebuttalKey = "",
                resolved = false,
                escapedPunishment = false,
                probationAdded = 0,
                conductDelta = 0,
                detentionTurns = 0,
                outcomeKey = ""
            };
            HostilitySystem.AddSuspicion(state, CaseSuspicion, null);
            return true;
        }

        /// <summary>เรียกตอนเดินเทิร์น: ระหว่างสืบเงียบ ผู้เล่นไหวพริบสูงเห็นสัญญาณบาง ๆ ในฟีดได้หนึ่งครั้ง (ไม่บอกชื่อผู้ฟ้อง)</summary>
        public static void TickSilent(GameState state)
        {
            if (!IsSilent(state)) return;
            var inv = state.social.investigation;
            if (inv.hinted) return;
            int cunning = HostilitySystem.SkillOf(state, "cunning");
            bool sly = state.character?.traits != null && state.character.traits.Contains("sly");
            if (cunning < HintCunning && !sly) return;
            inv.hinted = true;
            var teacher = inv.teacherId >= 0 && inv.teacherId < state.world.teachers.Count ? state.world.teachers[inv.teacherId] : null;
            TurnEngine.AddFeed(state, "Search", "game.hos.feed.inv_hint",
                teacher != null ? GameText.TeacherName(teacher) : Loc.Get("game.people.teacher.role.discipline"));
        }

        static Teacher PickInvestigatingTeacher(GameState state, int severity)
        {
            if (state?.world?.teachers == null || state.world.teachers.Count == 0) return null;
            // ความผิดกลางถึงรุนแรง หรือมีทัณฑ์บนอยู่แล้ว หรือเป็นที่สงสัยสูง → ครูฝ่ายปกครอง · ความผิดเบา → ครูประจำชั้น
            bool useDiscipline = severity >= 2 || state.player.probationPoints >= 2
                || state.player.suspicion >= HostilitySystem.SuspicionTeacherWary;
            if (useDiscipline)
            {
                var disc = state.world.teachers.FirstOrDefault(t => t != null && t.role == "discipline");
                if (disc != null) return disc;
            }
            var room = state.MyRoom;
            if (room != null && room.homeroomTeacher >= 0 && room.homeroomTeacher < state.world.teachers.Count)
                return state.world.teachers[room.homeroomTeacher];
            return state.world.teachers[0];
        }

        /// <summary>ผู้เล่นเลือกแนวทางแก้ตัว → ผู้ฟ้องแย้งกลับ → ครูตัดสิน (คำนวณครบในครั้งเดียว ห้องสอบสวนแสดงผลทีละจังหวะ)</summary>
        public static void SubmitDefense(GameState state, string defenseId)
        {
            var inv = state?.social?.investigation;
            if (inv == null || !inv.active || inv.resolved) return;
            if (Array.IndexOf(HostilityCatalog.DefenseIds, defenseId) < 0) defenseId = "argue";

            var p = state.player;
            var accuser = inv.accuserId >= 0 && inv.accuserId < state.world.students.Count
                ? state.world.students[inv.accuserId] : null;
            var teacher = inv.teacherId >= 0 && inv.teacherId < state.world.teachers.Count
                ? state.world.teachers[inv.teacherId] : null;
            var aRel = accuser != null ? PeopleSystem.FindOrCreateStudentRelation(state, accuser) : null;
            var tRel = teacher != null ? PeopleSystem.FindOrCreateTeacherRelation(state, teacher) : null;
            var myTraits = new HashSet<string>(state.character?.traits ?? new List<string>());

            int speech = HostilitySystem.SkillOf(state, "speech");
            int cunning = HostilitySystem.SkillOf(state, "cunning");
            int leadership = HostilitySystem.SkillOf(state, "leadership");
            int teacherTrust = tRel != null ? tRel.trust : GameCatalog.TeacherTrust;
            int teacherRep = p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length
                ? p.reputation[GameCatalog.TeacherGroup] : 50;
            int temperMod = teacher == null ? 0 : teacher.temper == "strict" ? -14 : (teacher.temper == "kind" || teacher.temper == "lazy") ? 10 : 0;

            inv.playerDefense = defenseId;
            inv.stage = 1;
            inv.resolved = true;

            int turn = state.clock.Turn;
            uint roll = Hash(state.seed ^ 0x44F1, turn, inv.accuserId * 19 + inv.evidenceScore) % 100u;

            // จังหวะที่ 2: ผู้ฟ้องแย้งกลับ (ถ้าผู้เล่นไม่ได้ยอมรับผิด)
            if (defenseId != "confess")
            {
                int rebuttalPower = inv.evidenceScore
                    + (inv.witnessIds != null ? inv.witnessIds.Count * 10 : 0)
                    + (aRel != null && aRel.bullyHits >= 2 ? 15 : 0);
                inv.npcRebutted = rebuttalPower >= 48;
                inv.npcRebuttalKey = !inv.npcRebutted ? "game.hos.inv.rebut.weak"
                    : inv.witnessIds != null && inv.witnessIds.Count > 0 ? "game.hos.inv.rebut.witness"
                    : aRel != null && (aRel.bullyHits >= 2 || aRel.reportedCount >= 2) ? "game.hos.inv.rebut.repeat"
                    : "game.hos.inv.rebut.detail";
            }
            else
            {
                inv.npcRebutted = false;
                inv.npcRebuttalKey = "game.hos.inv.rebut.confessed";
            }

            // จังหวะที่ 3: ครูตัดสินตามแนวทางที่เลือก
            bool escaped;
            int sevPenalty = inv.severity;
            int susp = p.suspicion;
            switch (defenseId)
            {
                case "confess":
                    // ยอมรับผิด: รอดได้เฉพาะความผิดเบาครั้งแรกที่ครูไว้ใจ ไม่รอดก็ลดโทษลง 1 ขั้น และผู้ฟ้องแค้นน้อยลง
                    escaped = inv.severity == 1 && p.probationPoints == 0 && teacherTrust >= 55;
                    sevPenalty = Math.Max(1, inv.severity - 1);
                    if (aRel != null) { aRel.hate = Math.Max(0, aRel.hate - 10); HostilitySystem.EvaluateHateStatus(state, accuser, aRel); }
                    inv.outcomeKey = escaped ? "game.hos.inv.out.confess_warn" : "game.hos.inv.out.confess_light";
                    break;

                case "reason":
                    {
                        int chance = 38 + speech * 2 / 3 + (p.conduct - 65) / 2 + (teacherTrust - 50) / 3 + (teacherRep - 50) / 3
                            + temperMod - inv.evidenceScore / 2 - (inv.npcRebutted ? 14 : 0) - susp / 4;
                        escaped = (int)roll < Clamp(chance, 6, 88);
                        inv.outcomeKey = escaped ? "game.hos.inv.out.reason_pass" : "game.hos.inv.out.reason_fail";
                    }
                    break;

                case "deflect":
                    {
                        int chance = 34 + cunning * 3 / 4 + (myTraits.Contains("sly") ? 14 : 0) + temperMod
                            - inv.evidenceScore * 6 / 10 - (inv.npcRebutted ? 18 : 0) - susp / 3;
                        escaped = (int)roll < Clamp(chance, 5, 85);
                        if (escaped)
                        {
                            // รอดแต่ทิ้งร่องรอยใหม่ (แกน G: การปกปิดสร้างร่องรอยใหม่) และผู้ฟ้องแค้นหนักขึ้น
                            HostilitySystem.AddSuspicion(state, 8, "schemer_bully");
                            if (aRel != null)
                            {
                                aRel.hate = Clamp(aRel.hate + 16, 0, 100);
                                aRel.npcPain = Clamp(aRel.npcPain + 16, 0, 100);
                                HostilitySystem.EvaluateHateStatus(state, accuser, aRel);
                            }
                            inv.outcomeKey = "game.hos.inv.out.deflect_pass";
                        }
                        else
                        {
                            sevPenalty = Math.Min(3, inv.severity + 1);
                            HostilitySystem.AddSuspicion(state, 6, "schemer_bully");
                            inv.outcomeKey = "game.hos.inv.out.deflect_fail";
                        }
                    }
                    break;

                case "witnesses":
                    {
                        int cliqueBonus = state.social.playerPrimaryCliqueId >= 0 ? 12 : 0;
                        int chance = 32 + leadership * 2 / 3 + (p.recognition - 45) / 2 + cliqueBonus + temperMod
                            - inv.evidenceScore / 2 - (inv.npcRebutted ? 12 : 0) - state.social.classHostility / 3;
                        escaped = (int)roll < Clamp(chance, 6, 86);
                        inv.outcomeKey = escaped ? "game.hos.inv.out.witnesses_pass" : "game.hos.inv.out.witnesses_fail";
                    }
                    break;

                default: // argue: เถียงครูตรง ๆ
                    {
                        int chance = 14 + speech / 3 + temperMod - inv.evidenceScore / 2;
                        escaped = (int)roll < Clamp(chance, 3, 45);
                        if (!escaped) sevPenalty = Math.Min(3, inv.severity + 1);
                        inv.outcomeKey = escaped ? "game.hos.inv.out.argue_pass" : "game.hos.inv.out.argue_fail";
                    }
                    break;
            }

            inv.escapedPunishment = escaped;
            // คดีทำของในห้องเสีย: แพ้คดีต้องชดใช้ค่าซ่อม (docs/classroom-items-damage-plan.md ส่วนที่ 5)
            RoomRiskSystem.OnVerdict(state, inv, escaped);
            if (escaped)
            {
                inv.probationAdded = 0;
                inv.conductDelta = defenseId == "confess" ? -2 : -1;
                inv.detentionTurns = 0;
                p.conduct = Clamp(p.conduct + inv.conductDelta, 0, 100);
                if (tRel != null && defenseId != "confess") tRel.trust = Clamp(tRel.trust - 4, 0, 100);
                TurnEngine.AddFeed(state, "Shield", "game.hos.feed.inv_escaped", accuser != null ? "s:" + accuser.id : "");
            }
            else if (inv.severity == 1 && inv.caseCount == 1 && p.probationPoints == 0 && !state.social.minorWarningUsed)
            {
                // ความผิดเบาเดี่ยวครั้งแรก: ตักเตือนอย่างเป็นทางการโดยยังไม่บันทึกแต้มทัณฑ์บน ให้ผู้เล่นมีจังหวะรู้ตัวและปรับปรุง
                state.social.minorWarningUsed = true;
                inv.probationAdded = 0;
                inv.conductDelta = -4;
                inv.detentionTurns = 1;
                inv.outcomeKey = "game.hos.inv.out.first_warn";

                p.conduct = Clamp(p.conduct + inv.conductDelta, 0, 100);
                state.social.detentionUntilTurn = Math.Max(state.social.detentionUntilTurn, turn + inv.detentionTurns);
                if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - 3, 0, 100);
                if (tRel != null)
                {
                    tRel.trust = Clamp(tRel.trust - 6, 0, 100);
                    tRel.respect = Clamp(tRel.respect - 4, 0, 100);
                }
                TurnEngine.AddHappiness(p, -4);
                TurnEngine.AddFeed(state, "FaceWarn", "game.hos.feed.inv_warned");
            }
            else
            {
                inv.probationAdded = Clamp(sevPenalty, 1, 3);
                inv.conductDelta = -(6 + sevPenalty * 4);
                inv.detentionTurns = 2 + sevPenalty;

                p.probationPoints = Clamp(p.probationPoints + inv.probationAdded, 0, HostilitySystem.MaxProbationPoints);
                p.lastProbationYear = state.Me?.grade ?? 1;
                p.conduct = Clamp(p.conduct + inv.conductDelta, 0, 100);
                state.social.detentionUntilTurn = Math.Max(state.social.detentionUntilTurn, turn + inv.detentionTurns);
                if (p.reputation != null && GameCatalog.TeacherGroup < p.reputation.Length)
                    p.reputation[GameCatalog.TeacherGroup] = Clamp(p.reputation[GameCatalog.TeacherGroup] - (4 + sevPenalty * 3), 0, 100);
                if (tRel != null)
                {
                    tRel.trust = Clamp(tRel.trust - (8 + sevPenalty * 4), 0, 100);
                    tRel.respect = Clamp(tRel.respect - (6 + sevPenalty * 3), 0, 100);
                }
                TurnEngine.AddHappiness(p, -(6 + sevPenalty * 3));
                HostilitySystem.SetPlayerBadMood(state, "pressure", turn + 3);
                TurnEngine.AddFeed(state, "FaceCrit", "game.hos.feed.inv_punished",
                    "n:" + inv.probationAdded, "n:" + p.probationPoints, "n:" + HostilitySystem.MaxProbationPoints);
            }

            if (state.social.recentIncidents != null)
                foreach (var x in state.social.recentIncidents)
                    if (x.victimId == inv.accuserId && x.actorId == p.studentId) x.reported = true;
        }

        /// <summary>ปิดคดีหลังผู้เล่นกดไปต่อในห้องสอบสวน · แต้มทัณฑ์บนครบเพดานจะตั้งตอนจบ "ถูกไล่ออก" (คืน true) แล้วคิวต้นเทิร์นเปิดการ์ดตอนจบต่อ</summary>
        public static bool FinishInvestigation(GameState state)
        {
            var inv = state?.social?.investigation;
            if (inv == null || !inv.active) return false;
            inv.active = false;
            if (state.clock != null)
                state.social.lastInvestigationCloseTurn = state.clock.Turn;
            if (state.player.probationPoints >= HostilitySystem.MaxProbationPoints)
            {
                HostilitySystem.TriggerEnding(state, "expelled", "game.hos.end.expelled.desc");
                return true;
            }
            return false;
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
    }
}
