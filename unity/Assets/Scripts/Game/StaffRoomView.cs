using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าห้องพักครูและฝ่ายวิชาการ (docs/zone1-rooms.md ส่วนที่ 5.6) การ์ดระบบเด่น: ฝ่ายวิชาการ · เรื่องที่ครูคุยกัน
    /// รายชื่อครูอยู่ใต้การ์ด บอกอารมณ์วันนี้เป็นประโยค ครูที่ไม่อยู่โต๊ะยังวางโน้ตหรือของฝากได้
    /// </summary>
    public sealed partial class PlaceView
    {
        string _paperOpen;
        bool _askOpen;

        static string StaffText(string key, params object[] args) => Loc.Format("game.staff." + key, args);

        VisualElement BuildStaffCards()
        {
            var st = StaffRoomSystem.Get(_state);
            var wrap = Box("lib-cards");
            var row = Box("lib-card-row");
            int ready = st.papers.Count(p => StaffRoomSystem.Ready(_state, p)), fixes = StudyPlan.OutstandingRemedials(_state).Count;
            row.Add(RoomCard("pl-staff-office", LineIconKind.ItemTrStamp, StaffText("card.office"),
                ready > 0 ? StaffText("office_ready", ready) : fixes > 0 ? StaffText("office_fix", fixes) : st.papers.Count > 0 ? StaffText("office_wait", st.papers.Count) : null, false, () =>
                {
                    _paperOpen = null;
                    OpenRoomSheet(StaffText("card.office"), FillOffice);
                }));
            var topic = StaffRoomSystem.TopicNow(_state);
            if (topic != null)
                row.Add(RoomCard("pl-staff-topic", LineIconKind.Chat, StaffText("card.topic"), StaffText("topic." + topic.Id), false, () =>
                {
                    _askOpen = false;
                    OpenRoomSheet(StaffText("card.topic"), FillTopic);
                }));
            wrap.Add(row);
            wrap.Add(Text(StaffText(_state.player.conduct < StaffRoomCatalog.MinConduct ? "level.conduct" : "level." + StaffRoomSystem.Level(_state)), "lib-note"));
            return wrap;
        }

        // ---------- รายชื่อครู ----------

        /// <summary>อารมณ์วันนี้เป็นประโยค วันปกติบอกว่ากำลังทำอะไรอยู่</summary>
        string TeacherDoing(PlaceDef place, PlaceOccupant occ)
        {
            var mood = place.Id == PlaceCatalog.PlaceTeachersRoom ? StaffRoomSystem.Mood(_state, occ.Teacher) : StaffMood.Normal;
            return mood == StaffMood.Normal ? Loc.Get(occ.DoingKey) : StaffText("mood." + mood);
        }

        /// <summary>ป้ายหลังชื่อครู: วิชาที่สอน หรือตำแหน่งเมื่อไม่ได้สอนผู้เล่น</summary>
        string DeskRole(PlaceOccupant occ)
        {
            string tag = OccupantRoleTag(occ);
            return tag.Length > 0 && occ.SubjectIndex >= 0 ? tag : PeopleSystem.TeacherRoleText(occ.Teacher);
        }

        /// <summary>หน้าตาโต๊ะบอกนิสัยครู กับจุดยืนที่ผู้เล่นรู้แล้ว</summary>
        void AddDeskNotes(VisualElement menu, Teacher t)
        {
            menu.Add(Text(StaffText("desk." + t.temper), "pl-mate-note"));
            for (int axis = 0; axis < 3; axis++)
                if (StaffRoomSystem.Knows(_state, t, axis)) menu.Add(Text(StanceText(t, axis), "pl-mate-note"));
        }

        internal static string StanceText(Teacher t, int axis)
        {
            int side = StaffRoomSystem.Side(t, axis);
            return StaffText("side." + axis + (side < 0 ? ".none" : "." + side));
        }

        /// <summary>กิจกรรมที่ไม่เกี่ยวกับครูคนนี้หรือช่วงนี้ไม่ต้องขึ้นในเมนู: ติวและแนวข้อสอบต้องเป็นครูประจำวิชา แนวข้อสอบมีเฉพาะช่วงใกล้สอบ</summary>
        bool HideStaffAct(PlaceActionDef act, PlaceOccupant occ)
        {
            if (act.Id != PlaceCatalog.ActTeachersClinic && act.Id != PlaceCatalog.ActTeachersExamHint) return false;
            return PlaceSystem.ResolveTeacherSubject(_state, occ.Teacher, occ.SubjectIndex) < 0
                || (act.Id == PlaceCatalog.ActTeachersExamHint && !StudyPlan.IsExamReviewWeek(_state));
        }

        string PlaceActTitle(PlaceActionDef act, PlaceOccupant occ)
            => act.Id == PlaceCatalog.ActTeachersHelp && occ?.Teacher != null
                ? StaffText("errand." + StaffRoomSystem.Errand(_state, occ.Teacher)) : Loc.Get("game.place.act." + act.Id + ".title");

        /// <summary>กลุ่มครูคนอื่นในระดับชั้นกางอยู่ · เปิดห้องใหม่ทุกครั้งเริ่มแบบพับ</summary>
        bool _othersOpen;

        /// <summary>หัวกลุ่มครูคนอื่นในระดับชั้น แตะเพื่อกางหรือพับ บอกจำนวนคนที่อยู่และไม่อยู่</summary>
        VisualElement OthersHead(List<StaffDesk> others, bool unfolded, Action toggle)
        {
            var head = Box("pl-fold");
            head.name = "pl-fold-others";
            var info = Box("pl-occ-info");
            info.Add(Text(StaffText("others"), "pl-occ-name", "bold"));
            int here = others.Count(d => d.Present);
            info.Add(Text(StaffText("others_count", here, others.Count - here), "pl-occ-doing"));
            head.Add(info);
            var chev = Icon(LineIconKind.ChevronDown, "pl-fold-chev");
            if (unfolded) chev.style.rotate = new Rotate(180f);
            head.Add(chev);
            Tap(head, toggle, SfxId.Select);
            return head;
        }

        void AddAwayDesks(VisualElement list, bool others, Action<string> toggle, bool animate)
        {
            var away = StaffRoomSystem.Desks(_state).Where(d => !d.Present && d.Other == others).ToList();
            if (away.Count == 0) return;
            list.Add(Text(StaffText("away"), "ri-sec-head", "bold"));
            foreach (var desk in away)
            {
                var d = desk;
                string key = "away:" + d.Teacher.id;
                bool open = _openMateKey == key, noted = StaffRoomSystem.Noted(_state, d.Teacher);
                int next = _state.clock.Turn + 1;
                while (!noted && next % School.SchoolProfile.TurnsPerWeek != d.NextDay) next++;
                var card = Box("pl-mate");
                card.EnableInClassList("open", open);
                var row = Box("pl-mate-row");
                var person = Box("pl-mate-person");
                var info = Box("pl-occ-info");
                var nameLine = Box("pl-occ-name-row");
                nameLine.Add(Text(GameText.TeacherName(d.Teacher), "pl-occ-name", "bold"));
                var badge = Box("pl-occ-tag");
                badge.Add(Text(d.Subject >= 0 ? SubjectText(d.Subject) : PeopleSystem.TeacherRoleText(d.Teacher), "pl-occ-tag-txt", "bold"));
                nameLine.Add(badge);
                info.Add(nameLine);
                info.Add(Text(noted || StaffRoomSystem.ScheduleReadable(_state) ? StaffText("away_back", When(next)) : StaffText("away_unknown"), "pl-occ-doing"));
                person.Add(info);
                Tap(person, () => _inspectTeacher?.Invoke(d.Teacher), SfxId.Select);
                row.Add(person);
                row.Add(ActivityButton(open, () => toggle(key)));
                card.Add(row);
                if (open) card.Add(OpenMenu(animate, menu => FillAwayMenu(menu, d)));
                list.Add(card);
            }
        }

        void FillAwayMenu(VisualElement menu, StaffDesk d)
        {
            var t = d.Teacher;
            string name = GameText.TeacherName(t);
            AddDeskNotes(menu, t);
            Option(menu, StaffText("note.do"), StaffText("note.sub"), WhyLib(StaffRoomSystem.NoteBlocker(_state, t)), () =>
            {
                if (!StaffRoomSystem.LeaveNote(_state, t)) return;
                AfterLibrary();
                SfxPlayer.Play(SfxId.Positive);
                ShowResult(StaffText("note.do"), StaffText("res.note", name, When(_state.clock.Turn + 1)), null, ShowLibraryNotice);
            });
            int gift = StaffRoomSystem.GiftOf(_state, t);
            var badges = Box("ri-chip-row");
            badges.Add(CostBadge(LineIconKind.Coin, "-฿" + StaffRoomCatalog.GiftPrices[gift], "money"));
            badges.Add(FxBadge(LineIconKind.Heart, "mint"));
            string title = StaffText("gift.do", StaffText("gift." + gift));
            Option(menu, title, null, WhyLib(StaffRoomSystem.GiftBlocker(_state, t)), () =>
            {
                var before = LibSnap();
                int close = StaffRoomSystem.LeaveGift(_state, t);
                if (close < 0) return;
                AfterLibrary();
                var tiles = LibDeltas(before);
                AddDelta(tiles, LineIconKind.Heart, RoomText("fx.mate_close", name), close);
                SfxPlayer.Play(SfxId.Positive);
                ShowResult(title, StaffText("res.gift", name), tiles, ShowLibraryNotice);
            }, badges);
        }

        // ---------- ฝ่ายวิชาการ ----------

        static string PaperName(PaperKind kind) => StaffText("paper." + kind);
        string PaperTitle(StaffPaper p)
            => p.subject >= 0 ? StaffText("paper_of", PaperName((PaperKind)p.kind), SubjectText(p.subject)) : PaperName((PaperKind)p.kind);

        void FillOffice(VisualElement body)
        {
            var st = StaffRoomSystem.Get(_state);
            var ready = st.papers.Where(p => StaffRoomSystem.Ready(_state, p)).ToList();
            var waiting = st.papers.Where(p => !StaffRoomSystem.Ready(_state, p)).ToList();
            if (ready.Count > 0) body.Add(Text(StaffText("sec.ready"), "ri-sec-head", "bold"));
            foreach (var p in ready)
            {
                var paper = p;
                Option(body, PaperTitle(p), StaffText("pick_sub"), null, () => PickPaper(paper));
            }
            FillFixes(body);
            if (waiting.Count > 0) body.Add(Text(StaffText("sec.wait"), "ri-sec-head", "bold"));
            foreach (var p in waiting)
            {
                var box = Box("ri-cause");
                box.Add(Text(PaperTitle(p), "ri-cause-name", "bold"));
                box.Add(Text(StaffText("wait_when", When(p.readyTurn)), "ri-opt-sub", "lib-gap"));
                body.Add(box);
            }
            if (StaffRoomSystem.HoldsCert(_state))
            {
                body.Add(Text(StaffText("sec.scholar"), "ri-sec-head", "bold"));
                Option(body, StaffText("scholar.do", StaffRoomCatalog.ScholarMoney), StaffText("scholar.sub"), WhyLib(StaffRoomSystem.ScholarBlocker(_state)), () =>
                {
                    var before = LibSnap();
                    if (!StaffRoomSystem.ApplyScholar(_state)) return;
                    AfterLibrary();
                    SfxPlayer.Play(SfxId.Sparkle);
                    ShowResult(StaffText("sec.scholar"), StaffText("res.scholar"), LibDeltas(before), ShowLibraryNotice);
                });
            }
            body.Add(Text(StaffText("sec.new"), "ri-sec-head", "bold"));
            foreach (PaperKind kind in Enum.GetValues(typeof(PaperKind))) body.Add(PaperRow(kind));
        }

        /// <summary>แถวที่กดแล้วกางเมนูใต้แถว เปิดได้ทีละแถว</summary>
        VisualElement PaperCard(string key, string title, string sub, Action<VisualElement> fill)
        {
            bool open = _paperOpen == key;
            var card = Box("pl-mate");
            card.EnableInClassList("open", open);
            var row = Box("lib-book");
            var txt = Box("ri-opt-txt");
            txt.Add(Text(title, "ri-opt-label", "bold"));
            txt.Add(Text(sub, "ri-opt-sub"));
            row.Add(txt);
            var chev = Icon(LineIconKind.ChevronDown, "ri-opt-chev");
            if (open) chev.style.rotate = new Rotate(180f);
            row.Add(chev);
            Tap(row, () => { _paperOpen = open ? null : key; _renderLib?.Invoke(); }, SfxId.Select);
            card.Add(row);
            if (!open) return card;
            var menu = Box("pl-mate-menu");
            card.Add(menu);
            fill(menu);
            return card;
        }

        VisualElement PaperRow(PaperKind kind)
            => PaperCard(kind.ToString(), PaperName(kind), StaffText("paper." + kind + ".sub"), menu => FillPaper(menu, kind));

        void FillPaper(VisualElement menu, PaperKind kind)
        {
            string why = StaffRoomSystem.PaperBlocker(_state, kind);
            if (why != null)
            {
                menu.Add(Text(Loc.Get(why), "lib-note", "warn", "medium"));
                return;
            }
            if (kind != PaperKind.Extend || StaffRoomSystem.Extendable(_state).Any(t => !StaffRoomSystem.SignsNow(_state, t)))
                menu.Add(Text(StaffText("ready_when", When(_state.clock.Turn + StaffRoomSystem.Wait(_state, kind))), "lib-note"));
            switch (kind)
            {
                case PaperKind.Cert:
                    PaperOption(menu, kind, StaffText("file"), -1, -1, null);
                    break;
                case PaperKind.Extend:
                    foreach (var t in StaffRoomSystem.Extendable(_state))
                        if (StaffRoomSystem.SignsNow(_state, t)) SignOption(menu, t);
                        else PaperOption(menu, kind, LabText("project", SubjectText(t.subject)), t.subject, t.id, StaffRoomSystem.PaperBlocker(_state, kind, t));
                    break;
                default:
                    for (int i = 0; i < GameCatalog.Subjects.Length; i++)
                    {
                        int score = StaffRoomSystem.ExamScore(_state, i);
                        PaperOption(menu, kind, score >= 0 ? StaffText("score", SubjectText(i), score) : SubjectText(i), i, -1, null);
                    }
                    break;
            }
        }

        /// <summary>ครูที่สนิทเซ็นเลื่อนส่งให้ทันที</summary>
        void SignOption(VisualElement menu, StudyTask t)
        {
            var badges = EnergyBadge(StaffRoomSystem.PaperEnergy(_state, PaperKind.Extend));
            badges.Add(CostBadge(LineIconKind.Check, StaffText("sign_now"), "free"));
            string title = LabText("project", SubjectText(t.subject));
            Option(menu, title, null, WhyLib(StaffRoomSystem.PaperBlocker(_state, PaperKind.Extend, t)), () =>
            {
                var before = LibSnap();
                if (!StaffRoomSystem.ExtendNow(_state, t)) return;
                _paperOpen = null;
                AfterLibrary();
                SfxPlayer.Play(SfxId.Positive);
                ShowResult(title, StaffText("res.Extend"), LibDeltas(before), ShowLibraryNotice);
            }, badges);
        }

        void PaperOption(VisualElement menu, PaperKind kind, string label, int subject, int target, string why)
        {
            var badges = EnergyBadge(StaffRoomSystem.PaperEnergy(_state, kind));
            if (StaffRoomCatalog.PaperMoney(kind) > 0) badges.Add(CostBadge(LineIconKind.Coin, "-฿" + StaffRoomCatalog.PaperMoney(kind), "money"));
            Option(menu, label, null, WhyLib(why), () =>
            {
                var before = LibSnap();
                var paper = StaffRoomSystem.File(_state, kind, subject, target);
                if (paper == null) return;
                _paperOpen = null;
                AfterLibrary();
                SfxPlayer.Play(SfxId.Positive);
                ShowResult(PaperTitle(paper), StaffText("res.filed", When(paper.readyTurn)), LibDeltas(before), ShowLibraryNotice);
            }, badges);
        }

        void PickPaper(StaffPaper paper)
        {
            var before = LibSnap();
            string title = PaperTitle(paper);
            var o = StaffRoomSystem.PickUp(_state, paper);
            if (!o.Ok) return;
            AfterLibrary();
            var tiles = LibDeltas(before);
            if (o.Points > 0) tiles.Insert(0, SocialModals.StatTile(LineIconKind.ExamPaper, SubjectText(o.Subject), "+" + o.Points, true));
            SfxPlayer.Play(o.Approved ? SfxId.Positive : SfxId.None);
            ShowResult(title, StaffText("res." + o.Kind + (o.Approved ? "" : ".no")), tiles, ShowLibraryNotice);
        }

        // ---------- เรื่องที่ครูคุยกัน ----------

        void FillTopic(VisualElement body)
        {
            var topic = StaffRoomSystem.TopicNow(_state);
            if (topic == null) return;
            var box = Box("ri-cause");
            box.Add(Text(StaffText("topic." + topic.Id), "ri-cause-name", "bold"));
            for (int side = 0; side < 2; side++)
                box.Add(Text(StaffText("topic_side." + side, StaffText("topic." + topic.Id + "." + side)), "ri-opt-sub", "lib-gap"));
            body.Add(box);
            for (int g = 0; g < 2; g++)
            {
                int standing = StaffRoomSystem.Standing(_state, g);
                if (Math.Abs(standing) >= StaffRoomCatalog.StandingAt) body.Add(Text(StaffText("stand." + g + (standing > 0 ? ".good" : ".bad")), "lib-note"));
            }
            var here = StaffRoomSystem.Desks(_state).Where(d => d.Present).Select(d => d.Teacher).ToList();
            if (StaffRoomSystem.TopicDone(_state))
            {
                body.Add(Text(StaffText("topic_done"), "lib-note"));
                foreach (var t in here.Where(t => StaffRoomSystem.Knows(_state, t, topic.Axis))) AddStance(body, t, topic.Axis);
                return;
            }
            Option(body, StaffText("choice.Listen"), StaffText("choice.Listen.sub"), null, () => ChooseTopic(topic, TopicChoice.Listen));
            var ask = Option(body, StaffText("choice.Ask"), StaffText("choice.Ask.sub"), null, () => { _askOpen = !_askOpen; _renderLib?.Invoke(); });
            if (_askOpen)
            {
                ask.Q<LineIcon>(className: "ri-opt-chev").style.rotate = new Rotate(90f);
                var menu = Box("pl-mate-menu");
                foreach (var t in here)
                {
                    var teacher = t;
                    WithFace(Option(menu, GameText.TeacherName(t), PeopleSystem.TeacherRoleText(t), null, () => ChooseTopic(topic, TopicChoice.Ask, teacher)), null, teacher);
                }
                body.Add(menu);
            }
            for (int side = 0; side < 2; side++)
            {
                int pick = side;
                Option(body, StaffText("choice.Support", StaffText("topic." + topic.Id + "." + side)), StaffText("choice.Support." + side), null,
                    () => ChooseTopic(topic, TopicChoice.Support, null, pick));
            }
            Option(body, StaffText("choice.Tell"), StaffText("choice.Tell.sub"), null, () => ChooseTopic(topic, TopicChoice.Tell));
        }

        void AddStance(VisualElement body, Teacher t, int axis)
        {
            var box = Box("ri-cause");
            box.Add(Text(GameText.TeacherName(t), "ri-cause-name", "bold"));
            box.Add(Text(StanceText(t, axis), "ri-opt-sub", "lib-gap"));
            body.Add(box);
        }

        void ChooseTopic(StaffTopic topic, TopicChoice choice, Teacher t = null, int side = 0)
        {
            var before = LibSnap();
            int respect = t == null ? 0 : PeopleSystem.FindOrCreateTeacherRelation(_state, t).respect;
            bool caught = StaffRoomSystem.Choose(_state, choice, t, side);
            AfterLibrary();
            var tiles = LibDeltas(before);
            string headline = t != null ? StanceText(t, topic.Axis)
                : StaffText("res.topic." + choice + (choice == TopicChoice.Support ? "." + side : caught ? ".caught" : ""));
            if (t != null)
                AddDelta(tiles, LineIconKind.Star, RoomText("fx.mate_resp", GameText.TeacherName(t)), PeopleSystem.FindOrCreateTeacherRelation(_state, t).respect - respect);
            SfxPlayer.Play(caught ? SfxId.None : SfxId.Positive);
            ShowResult(StaffText("topic." + topic.Id), headline, tiles);
        }

        // ---------- เรื่องที่เกิดระหว่างอยู่ในห้อง ----------

        /// <summary>ครูถามว่ามาหาใคร หรือได้ยินครูคุยกัน · คืน false = ไม่มีเรื่องใหม่</summary>
        bool ShowStaffNotice()
        {
            var notices = StaffRoomSystem.TakeNotices(_state);
            if (notices.Count == 0) return false;
            void Show(int i)
            {
                if (i >= notices.Count) return;
                bool asked = notices[i] == "game.staff.note.asked";
                var teacher = StaffRoomSystem.Desks(_state).FirstOrDefault(d => d.Present)?.Teacher;
                var topic = StaffRoomSystem.TopicNow(_state);
                string text = asked ? Loc.Format(notices[i], teacher != null ? GameText.TeacherName(teacher) : "")
                    : Loc.Format(notices[i], topic != null ? StaffText("topic." + topic.Id) : "");
                SocialModals.OpenResultCard(_overlayHost, _state, asked && teacher != null ? GameText.TeacherName(teacher) : StaffText("card.topic"), null, null,
                    body => body.Add(Text(text, "soc-fx-headline", "bold")), () => Show(i + 1), teacher: asked ? teacher : null, tone: asked ? -1 : 0);
            }
            Show(0);
            return true;
        }
    }
}
