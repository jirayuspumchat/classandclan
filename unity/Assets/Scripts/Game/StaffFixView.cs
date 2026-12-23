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
    /// แก้ 0 ร มส มผ ที่ฝ่ายวิชาการในห้องพักครู (docs/zone1-rooms.md ส่วนที่ 5 · ข้อตัดสินใจ 322)
    /// แท็บการเรียนบอกว่าติดอะไร แล้วพามาที่นี่ผ่าน GoToRoom
    /// </summary>
    public sealed partial class PlaceView
    {
        public const string SheetOffice = "office", SheetProject = "project", SheetMyBooks = "lib:mine", SheetFindBook = "lib:search";
        /// <summary>ห้องโซน 2 กับ 3: ปราศรัย ทำป้าย ผังตึกไปคุยตามห้อง และประเด็นในโรงเรียน (ต่อท้ายด้วยรหัสประเด็น) · แผ่นของห้องเหล่านี้ยังไม่ได้ทำ</summary>
        public const string SheetRally = "rally", SheetPoster = "poster", SheetCampus = "campus", SheetIssue = "issue:";

        readonly Action _afterClearance;
        VisualElement _fixQuiz;
        bool _fixQuizStarted;

        public static string FixKey(int term, int subject) => "fix:" + term + ":" + subject;

        /// <summary>เปิดห้องพร้อมเรื่องที่จะทำ · open = แผ่นฝ่ายวิชาการ โครงงาน หนังสือของฉัน ค้นหาหนังสือ ชื่อคำร้อง เรื่องที่จะแก้ หรือครู ("t:รหัส")</summary>
        public void GoToRoom(string placeId, string open)
        {
            var place = PlaceCatalog.FindPlace(placeId);
            if (place == null) return;
            OpenPlaceModal(place);
            if (string.IsNullOrEmpty(open)) return;
            if (open == SheetCampus) { OpenCampusMap(); return; }
            if (open == SheetRally || open == SheetPoster || open.StartsWith(SheetIssue)) return;
            if (open == SheetProject) OpenRoomSheet(LabText("card.project"), FillLabProjects);
            else if (open == SheetMyBooks) OpenLibSheet("mine", FillMyBooks);
            else if (open == SheetFindBook)
            {
                // โดนเชิญออกอยู่: ค้นหาไม่ได้ หน้าห้องบอกเองว่าเข้าได้อีกทีเมื่อไร
                if (LibrarySystem.Banned(_state)) return;
                _libOpenBook = null;
                OpenLibSheet("search", FillSearch);
            }
            else if (open.StartsWith("t:"))
            {
                bool here = PlaceNpcPresence.GetOccupants(_state, placeId).Exists(o => o.Key == open);
                _openMateKey = here ? open : "away:" + open.Substring(2);
                Refresh();
            }
            else
            {
                _paperOpen = open == SheetOffice ? null : open;
                OpenRoomSheet(StaffText("card.office"), FillOffice);
            }
        }

        // ---------- รายการที่ต้องแก้ ----------

        void FillFixes(VisualElement body)
        {
            var items = StudyPlan.OutstandingRemedials(_state);
            if (items.Count == 0) return;
            body.Add(Text(StaffText("sec.fix"), "ri-sec-head", "bold"));
            foreach (var item in items)
            {
                var it = item;
                body.Add(PaperCard(FixKey(it.Term, it.Subject), FixTitle(it), Loc.Get("game.study.remedial.how." + it.Kind), menu => FillFix(menu, it)));
            }
        }

        string FixTitle(StudyPlan.RemedialItem it) => StaffText("fix." + it.Kind, it.Subject >= 0 ? SubjectText(it.Subject) : "", it.Term);

        void FillFix(VisualElement menu, StudyPlan.RemedialItem it)
        {
            var t = StudyPlan.RemedialTask(_state, it);
            if (t == null) return;
            StudyPlan.RefreshStudyEnergy(_state);
            var p = _state.player;
            string kind = it.Kind;
            string subject = it.Subject >= 0 ? SubjectText(it.Subject) : "";

            // 1) ลงมือแก้เอง
            int study = StudyPlan.EffectiveTaskStudyCost(_state, t), main = StudyPlan.EffectiveTaskMainCost(_state, t);
            bool useMain = StudyPlan.RemedialMainOnly(kind) || _state.study.studyEnergy < study;
            string why = kind == StudyPlan.RemMs && t.lastStepTurn == _state.clock.Turn ? Loc.Format("game.study.remedial.ms_wait", subject)
                : kind == StudyPlan.RemZero && t.lastAttemptTurn == _state.clock.Turn ? Loc.Format("game.study.remedial.quiz_wait", subject)
                : useMain && p.energy < main ? Loc.Get("game.room.why.energy") : null;
            if (kind == StudyPlan.RemMs && t.step > 0)
                menu.Add(Text(Loc.Format("game.study.remedial.self.ms.desc", t.step, t.maxSteps), "pl-mate-note"));
            VisualElement selfCost;
            if (useMain) selfCost = EnergyBadge(main);
            else
            {
                selfCost = Box("ri-chip-row");
                selfCost.Add(CostBadge(LineIconKind.Book, "-" + study, "energy"));
            }
            Option(menu, Loc.Get("game.study.remedial.self." + kind), null, why, () =>
            {
                if (kind == StudyPlan.RemZero) OpenFixQuiz(it, t, useMain);
                else RunFix(it, () => StudyPlan.TryDoTask(_state, t.id, useMain));
            }, selfCost);

            // 2) ขอครูที่สนิทช่วย (เทอมละครั้ง)
            var helper = StudyPlan.RemedialHelperTeacher(_state, t);
            if (helper != null)
                Option(menu, Loc.Format("game.study.remedial.teacher", GameText.TeacherName(helper)), null,
                    !StudyPlan.CanRemedialTeacherHelp(_state, t) ? Loc.Get("game.study.remedial.teacher.locked")
                        : p.energy < StudyPlan.RemedialTeacherHelpMainCost ? Loc.Get("game.room.why.energy") : null,
                    () => RunFix(it, () => StudyPlan.TryRemedialTeacherHelp(_state, t.id)), EnergyBadge(StudyPlan.RemedialTeacherHelpMainCost));

            // 3) จ่ายค่าติวเข้ม (เฉพาะ 0 และ ร)
            if (!StudyPlan.RemedialTutorAllowed(kind)) return;
            var pay = EnergyBadge(StudyPlan.RemedialTutorMainCost);
            pay.Add(CostBadge(LineIconKind.Coin, "-฿" + GameCatalog.RemedialTutorMoneyCost, "money"));
            Option(menu, Loc.Get("game.study.remedial.tutor"), null,
                p.money < GameCatalog.RemedialTutorMoneyCost ? Loc.Get("game.room.why.money")
                    : p.energy < StudyPlan.RemedialTutorMainCost ? Loc.Get("game.room.why.energy") : null,
                () => RunFix(it, () => StudyPlan.TryRemedialPaidTutor(_state, t.id)), pay);
        }

        void RunFix(StudyPlan.RemedialItem it, Func<StudyPlan.TaskResult> run)
        {
            var before = LibSnap();
            bool clearing = _state.study.clearance is { active: true };
            var res = run();
            string msg = StudyPlan.FormatTaskResult(_state, res);
            bool tried = res.Ok || before.energy != _state.player.energy || before.study != _state.study.studyEnergy;
            if (!tried) { if (!string.IsNullOrEmpty(msg)) _toast?.Invoke(msg); return; }
            bool done = !StudyPlan.OutstandingRemedials(_state).Exists(x => x.Term == it.Term && x.Subject == it.Subject);
            PlaceSystem.NoteVisit(_state, PlaceCatalog.PlaceTeachersRoom);
            StaffRoomSystem.AfterAct(_state);
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
            AfterLibrary();
            SfxPlayer.Play(done ? SfxId.Sparkle : SfxId.None);
            bool cleared = clearing && !_state.study.clearance.active;
            ShowResult(FixTitle(it), msg, LibDeltas(before), () =>
            {
                // แก้ครบก่อนจบ ม.3 หรือ ม.6 แล้ว ไปต่อที่หน้าเลือกสายหรือหน้าจบทันที
                if (cleared) { CloseOverlay(); _afterClearance?.Invoke(); }
                else ShowLibraryNotice();
            });
        }

        // ---------- สอบซ่อมแก้ 0: 2 ข้อ ตอบถูกอย่างน้อย 1 ข้อผ่าน ----------

        /// <summary>ปิดได้ก่อนตอบข้อแรกเท่านั้น ตอบแล้วต้องทำให้จบ</summary>
        void CloseFixQuiz(bool force)
        {
            if (_fixQuiz == null || (_fixQuizStarted && !force)) return;
            _fixQuiz.RemoveFromHierarchy();
            _fixQuiz = null;
        }

        void OpenFixQuiz(StudyPlan.RemedialItem it, StudyTask task, bool useMain)
        {
            CloseFixQuiz(true);
            var qs = StudyPlan.DrawRemedialQuiz(_state, task);
            if (qs.Count == 0)
            {
                RunFix(it, () => StudyPlan.SubmitRemedialQuiz(_state, task.id, 0, 0, useMain));
                return;
            }
            _fixQuizStarted = false;
            var scrim = _fixQuiz = Box("st-modal-scrim");
            scrim.name = "pl-fix-quiz";
            var card = Box("st-modal-card");
            scrim.Add(card);
            _overlayHost.Add(scrim);
            SfxPlayer.Play(SfxId.SheetOpen);
            int index = 0, correct = 0;
            bool answered = false;

            void Render()
            {
                card.Clear();
                var ch = qs[index];
                var head = Box("st-sheet-head");
                var titles = Box("st-sheet-titles");
                titles.Add(Text(Loc.Format("game.study.remedial.quiz_title", SubjectText(it.Subject), index + 1, qs.Count), "st-sheet-title", "bold"));
                titles.Add(Text(ch.UnitTitle ?? "", "st-sheet-sub"));
                head.Add(titles);
                if (!_fixQuizStarted)
                {
                    var close = Box("gm-stat-popup-close");
                    close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
                    Tap(close, () => CloseFixQuiz(false), SfxId.SheetClose);
                    head.Add(close);
                }
                card.Add(head);
                if (ch.EliminatedCount > 0)
                {
                    var hint = Box("st-quiz-hint");
                    hint.Add(Text(Loc.Format("game.study.quiz.elim_hint", ch.EliminatedCount), "st-quiz-hint-text", "medium"));
                    card.Add(hint);
                }
                var question = Box("st-quiz-box");
                question.Add(Text(ch.Prompt, "st-quiz-q", "bold"));
                card.Add(question);

                bool trueFalse = ch.Kind == CurriculumQuestionBank.KindTrueFalse;
                var rows = new List<VisualElement>();
                var footer = Box();
                for (int i = 0; i < ch.Choices.Length; i++)
                {
                    int pick = i;
                    bool gone = ch.Eliminated != null && i < ch.Eliminated.Length && ch.Eliminated[i];
                    var row = Box("st-quiz-choice");
                    row.EnableInClassList("eliminated", gone);
                    var letter = Box("st-quiz-letter");
                    letter.Add(Text(trueFalse ? (i == 0 ? "✅" : "❌") : ((char)('A' + i)).ToString(), "st-quiz-letter-txt", "bold"));
                    row.Add(letter);
                    var txt = Box("st-row-text");
                    txt.Add(Text(ch.Choices[i], "st-quiz-choice-txt", "medium"));
                    row.Add(txt);
                    if (!gone) Tap(row, () => Answer(pick), SfxId.None);
                    rows.Add(row);
                    card.Add(row);
                }
                card.Add(footer);

                void Answer(int pick)
                {
                    if (answered) return;
                    answered = true;
                    if (!_fixQuizStarted)
                    {
                        _fixQuizStarted = true;
                        head.Q(className: "gm-stat-popup-close")?.RemoveFromHierarchy();
                    }
                    bool right = pick == ch.AnswerIndex;
                    if (right) { correct++; SfxPlayer.Play(SfxId.Positive); }
                    else rows[pick].AddToClassList("wrong");
                    rows[ch.AnswerIndex].AddToClassList("correct");
                    bool last = index >= qs.Count - 1;
                    var next = Box("st-modal-cta");
                    next.Add(Text(Loc.Get(last ? "game.study.remedial.quiz_submit" : "game.study.remedial.quiz_next"), "st-modal-cta-label", "bold"));
                    Tap(next, () =>
                    {
                        if (!last)
                        {
                            index++;
                            answered = false;
                            Render();
                            return;
                        }
                        CloseFixQuiz(true);
                        RunFix(it, () => StudyPlan.SubmitRemedialQuiz(_state, task.id, correct, qs.Count, useMain));
                    });
                    footer.Add(next);
                }
            }
            Render();
        }
    }
}
