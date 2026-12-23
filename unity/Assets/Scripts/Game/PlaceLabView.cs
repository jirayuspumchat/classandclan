using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าศูนย์แล็บวิทย์-คอม (docs/zone1-rooms.md ส่วนที่ 4.4) การ์ดระบบเด่น: ทดลอง · โครงงานของฉัน · สมุดบันทึก
    /// ก่อนทดลองเห็นสภาพอุปกรณ์และโอกาสเป็นคำ ไม่บอกเปอร์เซ็นต์
    /// </summary>
    public sealed partial class PlaceView
    {
        string _labOpen;
        int _labMate = -1;
        bool _labTeacher;

        static string LabText(string key, params object[] args) => Loc.Format("game.lab." + key, args);
        static string ExpName(ExperimentDef e) => LabText("exp." + e.Id + ".name");
        static string SubjectText(int subject) => Loc.Get("game.subject." + GameCatalog.Subjects[subject]);

        VisualElement BuildLabCards()
        {
            var wrap = Box("lib-cards");
            var row = Box("lib-card-row");
            row.Add(RoomCard("pl-lab-exp", LineIconKind.Flask, LabText("card.exp"), LabSystem.DoneToday(_state) ? LabText("done_today") : null, false, () =>
            {
                PickExperiment(null);
                OpenRoomSheet(LabText("card.exp"), FillExperiments);
            }));
            int done = LabSystem.Get(_state).done.Count;
            row.Add(RoomCard("pl-lab-book", LineIconKind.Book, LabText("card.book"),
                done > 0 ? LabText("book_count", done, LabCatalog.All.Count) : null, false, () => OpenRoomSheet(LabText("card.book"), FillLabBook)));
            wrap.Add(row);

            var projects = LabSystem.Projects(_state);
            if (projects.Count + LabSystem.Works(_state).Count == 0) return wrap;
            var second = Box("lib-card-row");
            string status = projects.Count > 0 ? LabText("project_n", projects.Count) : LabText("work_ready");
            second.Add(RoomCard("pl-lab-project", LineIconKind.ItemLabPrinter3d, LabText("card.project"), status, false,
                () => OpenRoomSheet(LabText("card.project"), FillLabProjects)));
            wrap.Add(second);
            return wrap;
        }

        // ---------- ทดลอง ----------

        void PickExperiment(string id)
        {
            _labOpen = id;
            _labMate = -1;
            _labTeacher = false;
        }

        void FillExperiments(VisualElement body)
        {
            string kind = _state.MyRoom?.kind;
            if (kind == "ep" || kind == "stem") body.Add(Text(LabText("perk." + kind), "lib-note"));
            for (int level = 1; level <= LabCatalog.MaxLevel; level++)
            {
                body.Add(Text(LabText("level." + level), "ri-sec-head", "bold"));
                foreach (var e in LabCatalog.All.Where(x => x.Level == level)) body.Add(ExperimentRow(e));
            }
        }

        VisualElement ExperimentRow(ExperimentDef e)
        {
            bool open = _labOpen == e.Id;
            string why = LabSystem.Blocker(_state, e);
            var card = Box("pl-mate");
            card.EnableInClassList("open", open);
            var row = Box("lib-book");
            var txt = Box("ri-opt-txt");
            txt.Add(Text(ExpName(e), "ri-opt-label", "bold"));
            txt.Add(Text(SubjectText(e.Subject), "ri-opt-sub"));
            if (LabSystem.Succeeded(_state, e.Id)) txt.Add(Text(LabText("succeeded"), "ri-opt-sub", "medium", "free"));
            row.Add(txt);
            var chev = Icon(LineIconKind.ChevronDown, "ri-opt-chev");
            if (open) chev.style.rotate = new Rotate(180f);
            row.Add(chev);
            Tap(row, () => { PickExperiment(open ? null : e.Id); _renderLib?.Invoke(); }, SfxId.Select);
            card.Add(row);
            if (!open) return card;

            var menu = Box("pl-mate-menu");
            card.Add(menu);
            foreach (string id in e.Gear) menu.Add(GearLine(id));
            if (why != null)
            {
                menu.Add(Text(Loc.Get(why), "lib-note", "warn", "medium"));
                return card;
            }

            var mates = LabSystem.Mates(_state, e);
            var mate = mates.Find(z => z.id == _labMate);
            if (mates.Count > 0) menu.Add(Text(LabText("mate_pick"), "ri-sec-head", "bold"));
            foreach (var z in mates)
            {
                var who = z;
                var opt = Option(menu, GameText.Nick(who), LabSystem.IsStrong(_state, who, e) ? LabText("mate_strong") : null, null, () =>
                {
                    _labMate = _labMate == who.id ? -1 : who.id;
                    _renderLib?.Invoke();
                });
                if (mate == who) MarkChosen(opt);
            }
            var teacher = LabSystem.HeadTeacher(_state);
            if (teacher != null)
            {
                bool free = LabSystem.TeacherFree(_state);
                if (!free) _labTeacher = false;
                var help = Option(menu, LabText("teacher_help", GameText.TeacherName(teacher)), LabText("teacher_help_sub"),
                    free ? null : LabText("why.teacher_used"), () => { _labTeacher = !_labTeacher; _renderLib?.Invoke(); });
                if (_labTeacher) MarkChosen(help);
            }

            menu.Add(Text(LabText("method_pick"), "ri-sec-head", "bold"));
            foreach (LabMethod method in Enum.GetValues(typeof(LabMethod)))
            {
                var m = method;
                string blocked = LabSystem.MethodBlocker(_state, e, m);
                Option(menu, LabText("method." + m), null, blocked != null ? Loc.Get(blocked) : null,
                    () => RunExperiment(e, m, mate), MethodBadges(e, m, mate));
            }
            return card;
        }

        /// <summary>อุปกรณ์หนึ่งชิ้นกับสภาพเป็นคำ ชิ้นที่ต้องดูแลเป็นสีเตือน</summary>
        VisualElement GearLine(string itemId)
        {
            var x = RoomItemSystem.EnsureOwn(_state, PlaceCatalog.PlaceLab).items.Find(i => i.id == itemId);
            var line = Box("lab-gear");
            line.Add(Text(ItemName(x), "lab-gear-name", "medium"));
            var word = Text(Word(x, x.condition), "lab-gear-word", "bold");
            word.EnableInClassList("warn", Warn(x, x.condition));
            line.Add(word);
            return line;
        }

        VisualElement MethodBadges(ExperimentDef e, LabMethod m, Student mate)
        {
            var row = EnergyBadge(LabSystem.EnergyCost(_state, e, m));
            row.Add(CostBadge(LineIconKind.Book, "-" + LabCatalog.StudyEnergy(e.Level), "energy"));
            int chance = LabSystem.Chance(_state, e, m, mate, _labTeacher);
            row.Add(CostBadge(LineIconKind.Dice, Loc.Get(LabSystem.ChanceKey(chance)),
                chance >= LabCatalog.ChanceHigh ? "free" : chance >= LabCatalog.ChanceMid ? "energy" : "money"));
            return row;
        }

        void RunExperiment(ExperimentDef e, LabMethod method, Student mate)
        {
            var before = LibSnap();
            var o = LabSystem.Run(_state, e, method, mate, _labTeacher);
            if (!o.Ok) return;
            _labMate = -1;
            _labTeacher = false;
            AfterLibrary();
            var tiles = LibDeltas(before);
            if (mate != null) AddDelta(tiles, LineIconKind.Heart, RoomText("fx.mate_close", GameText.Nick(mate)), o.Close);
            if (o.Cunning > 0) tiles.Insert(0, SocialModals.StatTile(LineIconKind.Star, RoomText("gskill.4"), "+" + o.Cunning, true));
            if (o.Mastery > 0) tiles.Insert(0, SocialModals.StatTile(LineIconKind.Book, RoomText("fx.mastery", SubjectText(e.Subject)), "+" + o.Mastery, true));

            string headline = o.Good ? LabText("exp." + e.Id + ".found") : LabText("exp." + e.Id + ".miss");
            if (o.Result == LabResult.Accident)
                headline = o.BrokenItem.Length > 0 ? LabText("res.accident", RoomText("item." + o.BrokenItem)) : LabText("res.accident_plain");
            string note = o.BookDone ? LabText("res.book_done") : o.Paid ? LabText("res.paid")
                : o.Result == LabResult.Great ? LabText("res.great") : o.First ? LabText("res.first") : o.Good ? null
                : o.Result == LabResult.Miss ? LabText("res.miss") : null;
            SfxPlayer.Play(o.Result == LabResult.Great || o.BookDone ? SfxId.Sparkle : o.Good ? SfxId.Positive : SfxId.None);
            ShowResult(ExpName(e), headline, tiles, ShowLibraryEvent, mate, note);
        }

        // ---------- สมุดบันทึก ----------

        void FillLabBook(VisualElement body)
        {
            int done = LabSystem.Get(_state).done.Count, hard = LabCatalog.All.Count(e => e.Level == LabCatalog.MaxLevel);
            body.Add(Text(LabSystem.HardDone(_state) ? LabText("book_prize_done") : LabText("book_prize", hard), "lib-note"));
            for (int level = 1; level <= LabCatalog.MaxLevel; level++)
            {
                body.Add(Text(LabText("level." + level), "ri-sec-head", "bold"));
                foreach (var e in LabCatalog.All.Where(x => x.Level == level))
                {
                    bool ok = LabSystem.Succeeded(_state, e.Id);
                    var box = Box("ri-cause");
                    box.Add(Text(ExpName(e), "ri-cause-name", "bold"));
                    box.Add(Text(ok ? LabText("exp." + e.Id + ".found") : LabText("not_yet"), "ri-opt-sub", "lib-gap"));
                    body.Add(box);
                }
            }
            int prep = _state.places.labPrepPoints % 3;
            if (prep > 0) body.Add(Text(LabText("prep", prep, 3), "lib-note"));
        }

        // ---------- โครงงานของฉัน ----------

        void FillLabProjects(VisualElement body)
        {
            foreach (var t in LabSystem.Projects(_state)) FillLabGear(body, t);
            var works = LabSystem.Works(_state);
            if (works.Count > 0) body.Add(Text(LabText("shelf"), "ri-sec-head", "bold"));
            foreach (var w in works)
            {
                var work = w;
                Option(body, LabText("work", SubjectText(w.subject), w.score), LabText("shelf_sub"), WhyLib(LabSystem.ShowBlocker(_state, w)), () =>
                {
                    var before = LibSnap();
                    if (!LabSystem.Show(_state, work)) return;
                    AfterLibrary();
                    SfxPlayer.Play(SfxId.Sparkle);
                    ShowResult(LabText("work", SubjectText(work.subject), work.score), LabText("res.shown"), LibDeltas(before));
                });
            }
        }

        void FillLabGear(VisualElement body, StudyTask t)
        {
            var box = Box("ri-cause");
            box.Add(Text(LabText("project", SubjectText(t.subject)), "ri-cause-name", "bold"));
            if (!string.IsNullOrEmpty(t.unitTitle)) box.Add(Text(t.unitTitle, "ri-opt-sub"));
            box.Add(Text(LabText("gear_pick"), "ri-opt-sub", "medium"));
            body.Add(box);
            LabGearOptions(_state, t, (g, useMain, badges, why, sub) =>
                Option(box, LabText("gear." + g.Id), sub, why, () => RunLabProject(t, g, useMain), badges));
        }

        /// <summary>ชุดเครื่องมือที่ใช้ทำโครงงานชิ้นนี้ได้ พร้อมค่าใช้จ่ายและเหตุผลที่ยังใช้ไม่ได้ · แท็บการเรียนใช้ชุดเดียวกัน</summary>
        internal static void LabGearOptions(GameState s, StudyTask t, Action<LabGearDef, bool, VisualElement, string, string> add)
        {
            StudyPlan.RefreshStudyEnergy(s);
            var info = StudyPlan.GetProjectScenario(s, t);
            bool useMain = s.study.studyEnergy < info.ThoroughStudyCost;
            int energy = LabSystem.ProjectEnergy(s) + (useMain ? info.ThoroughMainCost : 0);
            foreach (var g in LabSystem.GearsFor(t))
            {
                string why = LabSystem.GearBlocker(s, t, g);
                if (why == null && s.player.energy < energy) why = "game.room.why.energy";
                if (why == null && t.lastStepTurn == s.clock.Turn) why = "game.lab.why.project_today";
                int bonus = LabSystem.GearBonus(LabSystem.GearCondition(s, g));
                var badges = EnergyBadge(energy);
                if (!useMain) badges.Add(CostBadge(LineIconKind.Book, "-" + info.ThoroughStudyCost, "energy"));
                badges.Add(CostBadge(bonus > 0 ? LineIconKind.Star : LineIconKind.Dice, LabText("gear_state." + bonus), bonus > 0 ? "free" : "money"));
                add(g, useMain, badges, why == null ? null : Loc.Get(why), null);
            }
        }

        void RunLabProject(StudyTask t, LabGearDef g, bool useMain)
        {
            var before = LibSnap();
            int cost = LabSystem.ProjectEnergy(_state);
            if (useMain) cost += StudyPlan.GetProjectScenario(_state, t).ThoroughMainCost;
            var res = StudyPlan.SubmitProjectStep(_state, t.id, StudyPlan.ApproachLab, useMain, g.Id);
            string msg = StudyPlan.FormatTaskResult(_state, res);
            if (!res.Ok) { _toast?.Invoke(msg); return; }
            LabSystem.AfterAct(_state, "lab_project");
            bool jammed = before.energy - _state.player.energy > cost;
            AfterLibrary();
            SfxPlayer.Play(SfxId.Positive);
            ShowResult(LabText("project", SubjectText(t.subject)), msg, LibDeltas(before), ShowLibraryEvent, null, jammed ? LabText("res.jam") : null);
        }
    }
}
