using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าจอระบบความเกลียด (ฉบับเขียนใหม่ 2026-12-06 ดู docs/hostility-rewrite-plan.md)
    /// ทุกหน้าใช้กรอบหน้าย่อย R17 (OpenCenterDialog) กับคลาส USS ที่หน้าอื่นใช้ ไม่จัดหน้าในโค้ด
    /// ผลของทุกการกระทำขึ้นเป็นการ์ดผลลัพธ์ (OpenResultCard) · ห้องสอบสวนกับการ์ดตอนจบเปิดจากคิวต้นเทิร์นของ GameScreen เท่านั้น
    /// แถวที่ทำไม่ได้จางลงพร้อมเหตุผลก่อนกดเสมอ
    /// </summary>
    public static partial class SocialModals
    {
        // ================= 1. กลั่นแกล้ง 12 แบบ แบ่ง 3 ระดับ =================

        public static void OpenBullyModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            if (host == null || state == null || s == null) return;
            SocialSystem.Ensure(state);
            string nick = GameText.Nick(s);
            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Format("game.hos.bully.modal_title", nick), "", "⚡");
            InteractionDialog.Mount(body.parent, state, s, SceneTone.Conflict);

            bool acted = false;
            bool reported = false;
            scrim.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (!acted || reported) return;
                reported = true;
                onDone?.Invoke(true, "", false); // ผลขึ้นในการ์ดผลลัพธ์แล้ว
            });

            // แสดงแต้มทัณฑ์บนสะสมหรือประวัติถูกตักเตือนก่อนตัดสินใจทำผิดซ้ำ
            if (state.player != null && state.player.probationPoints > 0)
                body.Add(Text(Loc.Format("game.hos.status_line.probation", state.player.probationPoints, HostilitySystem.MaxProbationPoints), "st-proj-app-desc", "warn"));
            else if (state.social != null && state.social.minorWarningUsed)
                body.Add(Text(Loc.Format("game.hos.status_line.warned", 0, HostilitySystem.MaxProbationPoints), "st-proj-app-desc", "warn"));

            // ไม่แบ่งหมวดและไม่บอกโอกาสใด ๆ (ผู้ออกแบบสั่ง 2026-12-09) ผู้เล่นต้องรับผลเอง
            // เบา กลาง รุนแรงคละกัน เรียงสุ่มคงที่ต่อคนต่อเทิร์น (เปิดซ้ำในเทิร์นเดียวกันไม่สลับไปมา)
            var rng = new System.Random(state.seed ^ (state.clock.Turn * 7919) ^ (s.id * 104729));
            var order = HostilityCatalog.BullyActions.OrderBy(_ => rng.Next()).ToList();
            {
                foreach (var act in order)
                {
                    var captured = act;
                    // แถวแบบเดิม (ผู้ออกแบบขอกลับมาใช้ 2026-12-11): ชื่อชิดซ้าย พลังงานเป็นชิปชิดขวา แล้วคำอธิบายใต้ชื่อ
                    var row = Box("st-proj-approach");
                    var top = Box("soc-choice-top");
                    top.Add(Text(captured.Title, "st-proj-app-title", "bold"));
                    top.Add(CostChip(LineIconKind.Bolt, GameText.Number(captured.EnergyCost)));
                    row.Add(top);
                    row.Add(Text(captured.Desc, "st-proj-app-desc"));
                    string why = HostilitySystem.BullyBlockReason(state, s, captured);
                    if (why != null)
                    {
                        row.AddToClassList("disabled");
                        row.Add(Text(why, "st-proj-app-desc", "warn"));
                        body.Add(row);
                        continue;
                    }
                    Tap(row, () =>
                    {
                        if (acted) return;
                        var res = HostilitySystem.DoBullyAction(state, s, captured);
                        if (!res.Ok)
                        {
                            row.AddToClassList("disabled");
                            row.Add(Text(res.Headline, "st-proj-app-desc", "warn"));
                            return;
                        }
                        acted = true;
                        SaveQuiet(state);
                        SfxPlayer.Play(SfxId.ConflictHit);
                        ShowHostilityOutcome(host, scrim, state, s, res, null);
                    });
                    body.Add(row);
                }
            }
        }

        // ================= 2. ขอโทษ 4 แบบ =================

        public static void OpenApologyModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            if (host == null || state == null || s == null) return;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (!HostilitySystem.CanShowApology(rel)) return;
            string nick = GameText.Nick(s);
            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Format("game.hos.apol.modal_title", nick),
                "", "🙏");
            InteractionDialog.Mount(body.parent, state, s, SceneTone.Sad);

            bool acted = false;
            bool reported = false;
            scrim.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (!acted || reported) return;
                reported = true;
                onDone?.Invoke(true, "", true); // ผลขึ้นในการ์ดผลลัพธ์แล้ว
            });

            foreach (var apol in HostilityCatalog.ApologyKinds)
            {
                var captured = apol;
                // แถวแบบเดิม (ผู้ออกแบบขอกลับมาใช้ 2026-12-11): ชื่อชิดซ้าย ค่าใช้จ่ายเป็นชิปชิดขวา แล้วคำอธิบายใต้ชื่อ
                var row = Box("st-proj-approach");
                var top = Box("soc-choice-top");
                top.Add(Text(captured.Title, "st-proj-app-title", "bold"));
                var chips = Box("soc-cost-chips");
                chips.Add(CostChip(LineIconKind.Bolt, GameText.Number(captured.EnergyCost)));
                if (captured.MoneyCost > 0) chips.Add(CostChip(LineIconKind.Coin, GameText.Number(captured.MoneyCost)));
                top.Add(chips);
                row.Add(top);
                row.Add(Text(captured.Desc, "st-proj-app-desc"));
                string why = HostilitySystem.ApologyBlockReason(state, s, captured);
                if (why != null)
                {
                    row.AddToClassList("disabled");
                    row.Add(Text(why, "st-proj-app-desc", "warn"));
                    body.Add(row);
                    continue;
                }
                Tap(row, () =>
                {
                    if (acted) return;
                    var res = HostilitySystem.DoApologize(state, s, captured);
                    if (!res.Ok)
                    {
                        row.AddToClassList("disabled");
                        row.Add(Text(res.Headline, "st-proj-app-desc", "warn"));
                        return;
                    }
                    acted = true;
                    SaveQuiet(state);
                    SfxPlayer.Play(SfxId.Positive);
                    ShowHostilityOutcome(host, scrim, state, s, res, null);
                });
                body.Add(row);
            }
        }

        // ================= 3. ผลการด่า กลั่นแกล้ง ขอโทษ (การ์ดผลลัพธ์) =================

        static void ShowHostilityOutcome(VisualElement host, VisualElement scrim, GameState state, Student s,
            HostilitySystem.ActionOutcome res, Action onFinish)
        {
            Respond(scrim, 0, body =>
            {
                body.Add(Text(res.Headline, "soc-fx-headline", "bold"));
                if (!string.IsNullOrEmpty(res.Detail)) body.Add(Text(res.Detail, "soc-page-hint"));
                var items = new System.Collections.Generic.List<(int who, string labelKey, string word, bool up, bool good)>();
                foreach (var (who, dim, delta) in res.Effects)
                {
                    if (dim == "energy")
                        items.Add((who, EnergyLabelKey, Loc.Format("game.soc.out.energy", -delta, state.player.energy), false, false));
                    else if (dim == "money")
                        items.Add((who, EffectLabelKey("money"), Loc.Format("game.soc.money_baht", GameText.Number(Math.Abs(delta))), delta > 0, delta > 0));
                    else
                        items.Add((who, EffectLabelKey(dim), EffectWord(dim, delta), delta > 0, dim == "hate" ? delta < 0 : delta > 0));
                }
                if (items.Count > 0) body.Add(EffectBox(state, items));
            }, onFinish, res.Effects);
        }

        // ================= 4. ห้องสอบสวน 3 จังหวะ (เปิดจากคิวต้นเทิร์นเท่านั้น ปิดหนีไม่ได้) =================

        public static void OpenInvestigationModal(VisualElement host, GameState state, Action onDone)
        {
            if (host == null || state == null || !InvestigationSystem.HasPending(state))
            {
                onDone?.Invoke();
                return;
            }
            var inv = state.social.investigation;
            var accuser = inv.accuserId >= 0 && inv.accuserId < state.world.students.Count
                ? state.world.students[inv.accuserId] : null;
            var teacher = inv.teacherId >= 0 && inv.teacherId < state.world.teachers.Count
                ? state.world.teachers[inv.teacherId] : null;
            string tName = teacher != null ? GameText.TeacherName(teacher) : Loc.Get("game.people.teacher.role.discipline");
            string aName = accuser != null ? GameText.Nick(accuser) : "";
            string incLabel = !string.IsNullOrEmpty(inv.incidentLabelKey) ? Loc.Get(inv.incidentLabelKey) : inv.incidentKind;

            var (scrim, _, body) = OpenCenterDialog(host, Loc.Get("game.hos.inv.title"), "", "⚖️",
                allowScrimClose: false, forceStandalone: true);

            var scene = InteractionDialog.Mount(body.parent, state, accuser, SceneTone.Conflict, teacher: teacher, teacherFirst: true);
            scene?.Begin(ClassAndClan.Creation.ChibiEmotion.Thinking);
            void RenderStage0()
            {
                body.Clear();
                body.scrollOffset = Vector2.zero;

                // จังหวะที่ 1: ครูแจ้งข้อกล่าวหา
                var charge = Box("st-quiz-box");
                charge.Add(Text(Loc.Format(inv.caseCount > 1 ? "game.hos.inv.charge_many" : "game.hos.inv.charge", tName, aName, incLabel, inv.caseCount), "st-quiz-q", "medium"));
                body.Add(charge);
                if (state.player != null && state.player.probationPoints > 0)
                    body.Add(Text(Loc.Format("game.hos.status_line.probation", state.player.probationPoints, HostilitySystem.MaxProbationPoints), "soc-page-hint"));
                else if (state.social != null && state.social.minorWarningUsed)
                    body.Add(Text(Loc.Format("game.hos.status_line.warned", 0, HostilitySystem.MaxProbationPoints), "soc-page-hint"));
                // ไม่บอกความรุนแรง จำนวนพยาน หรือน้ำหนักหลักฐาน ผู้เล่นต้องเดาเองจากเรื่องที่ทำไว้ (ผู้ออกแบบสั่ง 2026-12-11)

                body.Add(Text(Loc.Get("game.hos.inv.pick_defense"), "soc-sec-title", "bold"));
                foreach (string id in HostilityCatalog.DefenseIds)
                {
                    string captured = id;
                    // ปุ่มทึบสีน้ำเงินดำ ชื่อใหญ่กึ่งกลาง ทักษะที่ใช้เป็นไอคอนใต้ชื่อ ไม่มีคำอธิบายผล (ผู้ออกแบบสั่ง 2026-12-11)
                    var row = ChoiceButton(Loc.Get("game.hos.inv.def." + id), "ink", null, ChoiceSkills("inv." + id));
                    Tap(row, () =>
                    {
                        if (inv.resolved) return;
                        InvestigationSystem.SubmitDefense(state, captured);
                        SaveQuiet(state);
                        RenderStage1();
                    });
                    body.Add(row);
                }
            }

            void RenderStage1()
            {
                scene?.React(-1, speaker: accuser);
                body.Clear();
                body.scrollOffset = Vector2.zero;

                // จังหวะที่ 2: ผู้ฟ้องแย้งกลับ
                var reb = Box("st-quiz-box");
                reb.Add(Text(Loc.Format(inv.npcRebuttalKey, aName, tName), "st-quiz-q", "medium"));
                body.Add(reb);

                // จังหวะที่ 3: ครูตัดสิน
                body.Add(Text(Loc.Format(inv.outcomeKey, tName, aName), "soc-fx-headline", "bold"));
                if (!inv.escapedPunishment && inv.probationAdded > 0)
                {
                    // บอกผลแบบภาพกว้าง ไม่ไล่ตัวเลข (ผู้ออกแบบสั่ง 2026-12-11): ใกล้ถูกไล่ออกแค่ไหน ความประพฤติตกมากน้อย กักตัวนานไหม
                    int left = HostilitySystem.MaxProbationPoints - state.player.probationPoints;
                    string prob = left <= 0 ? "max" : left == 1 ? "last" : left == 2 ? "mid" : "first";
                    string conduct = Math.Abs(inv.conductDelta) >= 14 ? "big" : "some";
                    string det = inv.detentionTurns >= 4 ? "long" : "short";
                    body.Add(Text(Loc.Format("game.hos.inv.verdict_wide",
                        Loc.Get("game.hos.inv.v.prob." + prob),
                        Loc.Get("game.hos.inv.v.conduct." + conduct),
                        Loc.Get("game.hos.inv.v.det." + det)), "soc-page-hint"));
                    body.Add(Text(Loc.Format("game.hos.status_line.probation", state.player.probationPoints, HostilitySystem.MaxProbationPoints), "soc-page-hint"));
                }
                else if (!inv.escapedPunishment)
                {
                    body.Add(Text(Loc.Format("game.hos.status_line.warned", state.player.probationPoints, HostilitySystem.MaxProbationPoints), "soc-page-hint"));
                }

                var cont = Box("st-modal-cta", "soc-out-cta");
                cont.Add(Text(Loc.Get("game.cev.continue"), "st-modal-cta-label", "bold"));
                bool closed = false;
                Tap(cont, () =>
                {
                    if (closed) return;
                    closed = true;
                    InvestigationSystem.FinishInvestigation(state);
                    SaveQuiet(state);
                    scrim.RemoveFromHierarchy();
                    onDone?.Invoke(); // คิวต้นเทิร์นเปิดการ์ดตอนจบต่อเองถ้าแต้มทัณฑ์บนครบ
                });
                body.Add(cont);
            }

            if (inv.stage == 0 && !inv.resolved) RenderStage0();
            else RenderStage1();
        }

        // ================= 5. การ์ดตอนจบ (ถูกไล่ออก / ไม่กล้ากลับไปโรงเรียน) =================

        public static void OpenEndingModal(VisualElement host, GameState state, Action onConfirm)
        {
            if (host == null || state?.player == null || !state.player.ended) return;
            host.Q("gm-ending-modal")?.RemoveFromHierarchy();
            SfxPlayer.Play(SfxId.FailEnding);

            bool expelled = state.player.endingId == "expelled";
            string id = expelled ? "expelled" : "withdrawn";
            int grade = state.Me?.grade ?? 1;
            int week = state.clock?.week ?? 1;
            var scrim = OpenResultCard(host, state, Loc.Get("game.hos.end." + id + ".title"), expelled ? "🚫" : "🥀", null, body =>
            {
                body.Add(Text(Loc.Get("game.hos.end." + id + ".desc"), "soc-fx-headline", "bold"));
                body.Add(Text(Loc.Format("game.hos.end.meta", grade, week, state.player.probationPoints, HostilitySystem.MaxProbationPoints), "soc-page-hint"));
            }, () =>
            {
                SaveQuiet(state);
                onConfirm?.Invoke();
            }, Loc.Get("game.hos.end.ok_btn"));
            if (scrim != null) scrim.name = "gm-ending-modal"; // ปุ่มย้อนกลับไม่ปิดการ์ดนี้
        }
    }
}
