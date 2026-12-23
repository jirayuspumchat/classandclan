using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;
using Fail = ClassAndClan.Game.StudentCouncilSystem.Fail;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าสภานักเรียน (เข้าจากแท็บชีวิต): ภาพรวม · พรรคของฉัน · ทุกพรรค · ผลเลือกตั้ง
    /// ตรรกะอยู่ใน StudentCouncilSystem ไฟล์นี้ทำหน้าจอและหน้าต่างลอย (ตั้งพรรค ชวนเพื่อน เชิญครู ลงคะแนน สรุปผล)
    /// </summary>
    public sealed class CouncilView
    {
        static readonly string[] Segs = { "overview", "mine", "parties", "results" };

        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        readonly GameState _state;
        readonly VisualElement _host;
        readonly Action<string> _toast;
        readonly Action _onChanged;
        readonly Action _onBack;
        readonly Action<Student> _inspectStudent;
        readonly Action<string, string> _goToRoom;

        readonly VisualElement _page;
        VisualElement _content;
        VisualElement _segBar;
        VisualElement _overlay;
        string _seg = "overview";
        int _resultYear = -1;

        public CouncilView(GameState state, VisualElement host, Action<string> toast, Action onChanged, Action onBack, Action<Student> inspectStudent,
            Action<string, string> goToRoom)
        {
            _goToRoom = goToRoom;
            _state = state;
            _host = host;
            _toast = toast;
            _onChanged = onChanged;
            _onBack = onBack;
            _inspectStudent = inspectStudent;
            _page = Box("gm-page", "cv-page");
        }

        public VisualElement Build()
        {
            StudentCouncilSystem.Ensure(_state);
            Refresh();
            return _page;
        }

        public bool CloseOverlay()
        {
            if (_overlay == null) return false;
            _overlay.RemoveFromHierarchy();
            _overlay = null;
            return true;
        }

        void Changed()
        {
            try { GameSave.Save(_state); } catch (Exception e) { Debug.LogException(e); }
            _onChanged?.Invoke();
        }

        public void Refresh()
        {
            StudentCouncilSystem.Ensure(_state);
            _page.Clear();

            var top = Box("cv-top");
            var back = Box("cv-back");
            back.Add(Icon(LineIconKind.ChevronLeft, "cv-back-icon"));
            Tap(back, () => { CloseOverlay(); _onBack?.Invoke(); });
            top.Add(back);
            top.Add(Text(Loc.Get("game.council.title"), "cv-top-title", "bold"));
            _page.Add(top);

            _segBar = Box("cv-segs");
            foreach (var id in Segs)
            {
                var seg = id;
                var chip = Box("cv-seg");
                chip.EnableInClassList("selected", _seg == seg);
                chip.Add(Text(Loc.Get("game.council.seg." + seg), "cv-seg-txt", "bold"));
                Tap(chip, () => { _seg = seg; Refresh(); }, SfxId.Tab);
                _segBar.Add(chip);
            }
            _page.Add(_segBar);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("cv-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            _content = scroll;
            _page.Add(scroll);

            switch (_seg)
            {
                case "mine": BuildMine(); break;
                case "parties": BuildParties(); break;
                case "results": BuildResults(); break;
                default: BuildOverview(); break;
            }
            scroll.Add(Box("st-end"));
        }

        // ================= ตัวช่วยหน้าตา =================

        static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : new Color(0.58f, 0.64f, 0.72f);
        }

        static VisualElement Dot(string hex, bool big = false)
        {
            var d = big ? Box("cv-dot", "big") : Box("cv-dot");
            d.style.backgroundColor = Hex(hex);
            return d;
        }

        VisualElement Card(string cls = null)
        {
            var c = Box("cv-card");
            if (cls != null) c.AddToClassList(cls);
            return c;
        }

        static VisualElement Chip(string text, string tone = null)
        {
            var c = Text(text, "cv-chip", "medium");
            if (tone != null) c.AddToClassList(tone);
            return c;
        }

        VisualElement Btn(string label, Action action, string tone = null, SfxId sfx = SfxId.Positive)
        {
            var b = Box("cv-btn");
            if (tone != null) b.AddToClassList(tone);
            b.Add(Text(label, "cv-btn-txt", "bold"));
            Tap(b, action, sfx);
            return b;
        }

        string Err(Fail f)
        {
            switch (f)
            {
                case Fail.Energy: return Loc.Get("game.council.err.energy");
                case Fail.Name: return Loc.Get("game.council.err.name");
                case Fail.Taken: return Loc.Get("game.council.err.taken");
                case Fail.NoSlot: return Loc.Get("game.council.err.noslot");
                case Fail.Closed: return Loc.Get("game.council.err.closed");
                case Fail.Used: return Loc.Get("game.council.err.used");
                case Fail.NeedMembers: return Loc.Format("game.council.err.members", StudentCouncilSystem.MinMembers);
                case Fail.NeedAdvisor: return Loc.Get("game.council.err.advisor");
                case Fail.NeedPresident: return Loc.Get("game.council.err.president");
                case Fail.NotFounder: return Loc.Get("game.council.err.founder");
                case Fail.Refused: return Loc.Get("game.council.err.refused");
                case Fail.AlreadyInParty: return Loc.Get("game.council.err.inparty");
                default: return Loc.Get("game.council.err.generic");
            }
        }

        string StudentLine(Student s) => GameText.Nick(s) + "  " + Loc.Format("game.council.grade", s.grade);

        // ================= ภาพรวม =================

        void BuildOverview()
        {
            var c = StudentCouncilSystem.Ensure(_state);
            int days = StudentCouncilSystem.DaysToElection(_state);
            bool done = StudentCouncilSystem.ElectionDoneThisYear(_state);
            int wk = SchoolCalendar.WeekInTerm(_state.clock.week);
            int termInYear = ((SchoolCalendar.TermOf(_state.clock.week) - 1) % 2) + 1;

            // สถานะการเลือกตั้ง
            var st = Card("hero");
            var row = Box("cv-row");
            row.Add(EmojiLabel("🗳️", "cv-big-emoji"));
            var col = Box("cv-col");
            col.Add(Text(Loc.Format("game.council.year", StudentCouncilSystem.YearOf(_state) + 1), "cv-h2", "bold"));
            string phase = done ? "done" : (termInYear == 1 && wk <= StudentCouncilSystem.RegisterDeadlineWeek) ? "register" : termInYear == 1 ? "election" : "wait";
            col.Add(Text(Loc.Get("game.council.phase." + phase), "cv-sub"));
            row.Add(col);
            st.Add(row);
            if (days >= 0)
                st.Add(Chip(days == 0 ? Loc.Get("game.council.today") : Loc.Format("game.council.countdown", days), "accent"));
            st.Add(BuildTimeline(phase));
            _content.Add(st);

            // รัฐบาลปัจจุบัน
            var gov = StudentCouncilSystem.PartyAt(_state, c.govParty);
            var g = Card();
            g.Add(Text(Loc.Get("game.council.gov"), "cv-h3", "bold"));
            if (gov == null || gov.disbanded)
            {
                g.Add(Text(Loc.Get("game.council.gov_none"), "cv-sub"));
            }
            else
            {
                var gr = Box("cv-row");
                gr.Add(Dot(StudentCouncilSystem.PartyColor(_state, c.govParty), true));
                gr.Add(Text(StudentCouncilSystem.PartyName(_state, c.govParty), "cv-h2", "bold"));
                g.Add(gr);
                if (c.presidentId >= 0) g.Add(KeyValue(Loc.Get("game.council.role.student_president"), StudentCouncilSystem.StudentName(_state, c.presidentId)));
                if (c.speakerId >= 0) g.Add(KeyValue(Loc.Get("game.council.speaker"), StudentCouncilSystem.StudentName(_state, c.speakerId)));
                g.Add(KeyValue(Loc.Get("game.council.approval"), c.approval + "%"));
                g.Add(Meter(c.approval, StudentCouncilSystem.PartyColor(_state, c.govParty)));
                var pol = Box("cv-chips");
                foreach (var p in gov.policies) pol.Add(Chip(Loc.Get("game.council.policy." + p)));
                g.Add(pol);
                foreach (var p in gov.policies) g.Add(Text(Loc.Get("game.council.policy." + p) + ": " + Loc.Get("game.council.fx." + p), "cv-sub"));
                AddPromises(g, StudentCouncilSystem.PromiseChanges(_state));
            }
            _content.Add(g);

            // เรื่องที่คนในโรงเรียนพูดถึง แตะแล้วไปห้องที่มีปัญหา
            var issues = SchoolIssueSystem.Live(_state);
            if (issues.Count > 0)
            {
                var ic = Card();
                ic.Add(Text(Loc.Get("game.issue.head"), "cv-h3", "bold"));
                foreach (var x in issues.Take(3))
                {
                    var issue = x;
                    ic.Add(SchoolIssueWidgets.Row(_state, issue, () => _goToRoom?.Invoke(SchoolIssueSystem.Def(issue.id).Place, PlaceView.SheetIssue + issue.id)));
                }
                _content.Add(ic);
            }

            // สถานะของผู้เล่น
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var me = Card();
            me.Add(Text(Loc.Get("game.council.you"), "cv-h3", "bold"));
            if (mine < 0)
            {
                me.Add(Text(Loc.Get("game.council.you_none"), "cv-sub"));
                me.Add(Btn(Loc.Get("game.council.go_mine"), () => { _seg = "mine"; Refresh(); }, null, SfxId.Select));
            }
            else
            {
                var r = Box("cv-row");
                r.Add(Dot(StudentCouncilSystem.PartyColor(_state, mine), true));
                var rc = Box("cv-col");
                rc.Add(Text(StudentCouncilSystem.PartyName(_state, mine), "cv-name", "bold"));
                rc.Add(Text(Loc.Get("game.council.role." + StudentCouncilSystem.RoleOf(_state, mine, _state.player.studentId)), "cv-sub"));
                r.Add(rc);
                me.Add(r);
                me.Add(Btn(Loc.Get("game.council.go_mine"), () => { _seg = "mine"; Refresh(); }, "soft", SfxId.Select));
            }
            _content.Add(me);

            // สิทธิพิเศษตามตำแหน่ง
            if (StudentCouncilSystem.RoleActAvailable(_state)) _content.Add(BuildRoleAct());

            // หาเสียง
            if (mine >= 0 && StudentCouncilSystem.CampaignOpen(_state)) _content.Add(BuildCampaign(mine));
        }

        VisualElement BuildTimeline(string phase)
        {
            var tl = Box("cv-timeline");
            string[] steps = { "register", "election", "done" };
            string[] emoji = { "📝", "🗳️", "🏛️" };
            int cur = phase == "register" ? 0 : phase == "election" ? 1 : 2;
            for (int i = 0; i < steps.Length; i++)
            {
                var s = Box("cv-step");
                s.EnableInClassList("on", i == cur);
                s.EnableInClassList("past", i < cur);
                s.Add(EmojiLabel(emoji[i], "cv-step-emoji"));
                s.Add(Text(Loc.Get("game.council.step." + steps[i]), "cv-step-txt", "medium"));
                tl.Add(s);
            }
            return tl;
        }

        VisualElement KeyValue(string k, string v)
        {
            var r = Box("cv-kv");
            r.Add(Text(k, "cv-k"));
            r.Add(Text(v, "cv-v", "bold"));
            return r;
        }

        VisualElement Meter(int pct, string hex)
        {
            var track = Box("cv-track");
            var fill = Box("cv-fill");
            fill.style.backgroundColor = Hex(hex);
            fill.style.width = Length.Percent(Mathf.Clamp(pct, 0, 100));
            track.Add(fill);
            return track;
        }

        VisualElement BuildCampaign(int mine)
        {
            var p = StudentCouncilSystem.PartyAt(_state, mine);
            var card = Card();
            card.Add(Text(Loc.Get("game.council.campaign"), "cv-h3", "bold"));
            card.Add(Text(Loc.Format("game.council.campaign_pts", p?.campaign ?? 0), "cv-sub"));
            // แท็บนี้เป็นที่ดู การหาเสียงแต่ละแบบไปทำที่ห้องจริง
            for (int i = 0; i < StudentCouncilSystem.CampaignActions.Length; i++)
            {
                int a = i;
                bool used = StudentCouncilSystem.UsedNow(_state, a);
                var row = Box("cv-opt");
                bool afford = CommonRoomSystem.NewRoomsOpen || _state.player.energy >= StudentCouncilSystem.CostOf(a);
                row.EnableInClassList("disabled", used || !afford);
                var left = Box("cv-col");
                left.Add(Text(Loc.Get("game.council.act." + StudentCouncilSystem.CampaignActions[a]), "cv-name", "bold"));
                if (CommonRoomSystem.NewRoomsOpen) left.Add(Text(Loc.Get("game.council.at." + StudentCouncilSystem.CampaignActions[a]), "cv-sub"));
                var meta = Box("cv-chips");
                meta.Add(Chip(Loc.Get("game.skill." + StudentCouncilSystem.SkillOf(a))));
                meta.Add(Chip(Loc.Format("game.sev.cost", StudentCouncilSystem.CostOf(a))));
                meta.Add(Chip("+" + StudentCouncilSystem.CampaignGain(_state, a), "good"));
                left.Add(meta);
                row.Add(left);
                if (used) row.Add(Chip(Loc.Get("game.council.used"), "warn"));
                else if (!CommonRoomSystem.NewRoomsOpen)
                {
                    // ห้องจริงยังไม่เปิด ทำจากแท็บนี้แบบเดิมไปก่อน
                    if (afford)
                        Tap(row, () =>
                        {
                            if (StudentCouncilSystem.IsRally(a)) { OpenRally(a, null, null); return; }
                            var f = StudentCouncilSystem.Campaign(_state, a);
                            if (f != Fail.None) _toast?.Invoke(Err(f));
                            else SfxPlayer.Play(SfxId.Positive);
                            Changed();
                            Refresh();
                        }, SfxId.None);
                }
                else
                {
                    row.Add(Icon(LineIconKind.ChevronRight, "ri-opt-chev"));
                    var (place, sheet) = a == StudentCouncilSystem.PosterAction ? (PlaceCatalog.PlaceClubZone, PlaceView.SheetPoster)
                        : a == StudentCouncilSystem.DoorAction ? (PlaceCatalog.PlaceClassroom, PlaceView.SheetCampus)
                        : (PlaceCatalog.PlaceAuditorium, PlaceView.SheetRally);
                    Tap(row, () => _goToRoom?.Invoke(place, sheet), SfxId.Select);
                }
                card.Add(row);
            }
            return card;
        }

        /// <summary>ห้องที่รัฐบาลสัญญาไว้ ดีขึ้นหรือแย่ลงเท่าไรตั้งแต่วันที่ได้เป็นรัฐบาล</summary>
        void AddPromises(VisualElement host, List<(string placeId, int change)> list)
        {
            if (list.Count == 0) return;
            host.Add(Text(Loc.Get("game.council.promise.head"), "cv-sub"));
            foreach (var (placeId, change) in list)
                host.Add(KeyValue(Loc.Get("game.place." + placeId + ".title"), change == 0 ? Loc.Get("game.council.promise.same")
                    : Loc.Format(change > 0 ? "game.council.promise.up" : "game.council.promise.down", Math.Abs(change))));
        }

        // ================= พรรคของฉัน =================

        void BuildMine()
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var party = StudentCouncilSystem.PartyAt(_state, mine);
            if (party == null)
            {
                var card = Card("hero");
                card.Add(EmojiLabel("🚩", "cv-big-emoji"));
                card.Add(Text(Loc.Get("game.council.nop.title"), "cv-h2", "bold"));
                card.Add(Text(Loc.Get("game.council.nop.sub"), "cv-sub"));
                card.Add(Btn(Loc.Get("game.council.found"), () => OpenFoundModal(false), null, SfxId.Select));
                card.Add(Btn(Loc.Get("game.council.join_list"), () => { _seg = "parties"; Refresh(); }, "soft", SfxId.Select));
                _content.Add(card);
                return;
            }

            bool founder = party.custom && party.founderId == _state.player.studentId;
            var members = StudentCouncilSystem.Members(_state, mine);

            var head = Card("hero");
            var hr = Box("cv-row");
            hr.Add(Dot(StudentCouncilSystem.PartyColor(_state, mine), true));
            var hc = Box("cv-col");
            hc.Add(Text(StudentCouncilSystem.PartyName(_state, mine), "cv-h2", "bold"));
            string motto = StudentCouncilSystem.PartyMotto(_state, mine);
            if (motto.Length > 0) hc.Add(Text("“" + motto + "”", "cv-motto"));
            hr.Add(hc);
            head.Add(hr);
            var chips = Box("cv-chips");
            chips.Add(Chip(Loc.Format("game.council.members", members.Count)));
            chips.Add(Chip(Loc.Get(party.registered ? "game.council.registered" : "game.council.not_registered"), party.registered ? "good" : "warn"));
            foreach (var pol in party.policies) chips.Add(Chip(Loc.Get("game.council.policy." + pol)));
            head.Add(chips);
            if (founder) head.Add(Btn(Loc.Get("game.council.edit"), () => OpenFoundModal(true), "soft", SfxId.Select));
            _content.Add(head);

            // ตำแหน่ง: สรุปสั้น แตะเพื่อเข้าไปจัดการ
            var adv = StudentCouncilSystem.Advisor(_state, mine);
            var pres = StudentCouncilSystem.RoleHolder(_state, mine, "president");
            var roles = Card();
            var rr = Box("cv-opt");
            var rl = Box("cv-col");
            rl.Add(Text(Loc.Get("game.council.roles"), "cv-h3", "bold"));
            rl.Add(Text(Loc.Get("game.council.role.president") + ": " + (pres != null ? StudentLine(pres) : Loc.Get("game.council.vacant")), "cv-sub"));
            rl.Add(Text(Loc.Get("game.council.advisor") + ": " + (adv != null ? GameText.TeacherName(adv) : Loc.Get("game.council.vacant")), "cv-sub"));
            rr.Add(rl);
            rr.Add(Icon(LineIconKind.ChevronRight, "cv-chev"));
            Tap(rr, OpenRolesManage, SfxId.Select);
            roles.Add(rr);
            _content.Add(roles);

            // สมาชิก: สรุปสั้น แตะเพื่อเข้าไปจัดการ
            var mem = Card();
            var mr = Box("cv-opt");
            var ml = Box("cv-col");
            ml.Add(Text(Loc.Format("game.council.members_title", members.Count), "cv-h3", "bold"));
            ml.Add(Text(string.Join(", ", members.OrderByDescending(x => x.id == _state.player.studentId).ThenByDescending(x => x.grade).Take(3).Select(x => GameText.Nick(x))) + (members.Count > 3 ? "..." : ""), "cv-sub"));
            mr.Add(ml);
            mr.Add(Icon(LineIconKind.ChevronRight, "cv-chev"));
            Tap(mr, OpenMembersManage, SfxId.Select);
            mem.Add(mr);
            _content.Add(mem);

            // สมัครลงเลือกตั้ง
            var reg = Card();
            reg.Add(Text(Loc.Get("game.council.register_title"), "cv-h3", "bold"));
            if (!party.custom)
            {
                reg.Add(Text(Loc.Get("game.council.auto_register"), "cv-sub"));
            }
            else
            {
                var blockers = StudentCouncilSystem.RegisterBlockers(_state, mine);
                reg.Add(Check(Loc.Format("game.council.req_members", StudentCouncilSystem.MinMembers), members.Count >= StudentCouncilSystem.MinMembers));
                reg.Add(Check(Loc.Get("game.council.req_advisor"), adv != null));
                reg.Add(Check(Loc.Get("game.council.req_president"), StudentCouncilSystem.RoleHolder(_state, mine, "president") != null));
                reg.Add(Check(Loc.Get("game.council.req_window"), StudentCouncilSystem.RegistrationOpen(_state)));
                if (party.registered) reg.Add(Chip(Loc.Get("game.council.registered"), "good"));
                else if (founder)
                    reg.Add(Btn(Loc.Get("game.council.register"), () =>
                    {
                        var f = StudentCouncilSystem.RegisterParty(_state);
                        _toast?.Invoke(f == Fail.None ? Loc.Get("game.council.registered_toast") : Err(f));
                        Changed();
                        Refresh();
                    }, blockers.Count > 0 ? "disabled" : null));
            }
            _content.Add(reg);

            _content.Add(Btn(Loc.Get("game.council.leave"), () =>
            {
                StudentCouncilSystem.LeaveParty(_state);
                Changed();
                Refresh();
            }, "danger", SfxId.Select));
        }

        VisualElement Check(string text, bool ok)
        {
            var r = Box("cv-check");
            r.EnableInClassList("ok", ok);
            r.Add(Text(ok ? "✓" : "○", "cv-check-mark", "bold"));
            r.Add(Text(text, "cv-check-txt"));
            return r;
        }

        // ================= ทุกพรรค =================

        void BuildParties()
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            foreach (int i in StudentCouncilSystem.ActiveParties(_state).ToList())
            {
                int idx = i;
                var p = StudentCouncilSystem.PartyAt(_state, idx);
                var card = Card();
                var r = Box("cv-row");
                r.Add(Dot(StudentCouncilSystem.PartyColor(_state, idx), true));
                var col = Box("cv-col");
                col.Add(Text(StudentCouncilSystem.PartyName(_state, idx), "cv-h3", "bold"));
                string motto = StudentCouncilSystem.PartyMotto(_state, idx);
                if (motto.Length > 0) col.Add(Text("“" + motto + "”", "cv-motto"));
                r.Add(col);
                card.Add(r);
                var pres = StudentCouncilSystem.RoleHolder(_state, idx, "president");
                if (pres != null) card.Add(KeyValue(Loc.Get("game.council.role.president"), GameText.Nick(pres)));
                var adv = StudentCouncilSystem.Advisor(_state, idx);
                if (adv != null) card.Add(KeyValue(Loc.Get("game.council.advisor"), GameText.TeacherName(adv)));
                card.Add(KeyValue(Loc.Get("game.council.seats_last"), p.lastYearSeats + "/" + StudentCouncilSystem.Seats));
                var chips = Box("cv-chips");
                chips.Add(Chip(Loc.Format("game.council.members", StudentCouncilSystem.Members(_state, idx).Count)));
                if (p.registered) chips.Add(Chip(Loc.Get("game.council.registered"), "good"));
                foreach (var pol in p.policies) chips.Add(Chip(Loc.Get("game.council.policy." + pol)));
                card.Add(chips);
                card.Add(Btn(Loc.Get("game.council.view"), () => OpenPartyModal(idx), "soft", SfxId.Select));
                if (idx == mine) card.Add(Chip(Loc.Get("game.council.your_party"), "accent"));
                else if (mine >= 0) card.Add(Chip(Loc.Get("game.council.resign_first"), "warn"));
                else card.Add(Btn(Loc.Get("game.council.join"), () =>
                {
                    StudentCouncilSystem.JoinParty(_state, idx);
                    Changed();
                    _seg = "mine";
                    Refresh();
                }, "soft", SfxId.Select));
                _content.Add(card);
            }
            if (mine >= 0) _content.Add(Text(Loc.Get("game.council.resign_first"), "cv-sub"));
            else if (StudentCouncilSystem.FreeSlot(_state) >= 0)
                _content.Add(Btn(Loc.Get("game.council.found"), () => OpenFoundModal(false), null, SfxId.Select));
            else
                _content.Add(Text(Loc.Format("game.council.full", StudentCouncilSystem.MaxParties), "cv-sub"));
        }

        // ================= ผลเลือกตั้ง =================

        VisualElement BuildHall()
        {
            var card = Card();
            card.Add(Text(Loc.Get("game.council.hall"), "cv-h3", "bold"));
            foreach (var h in StudentCouncilSystem.HallOfFame(_state).OrderByDescending(x => x.year))
            {
                var row = Box("cv-row");
                row.Add(Dot(h.color));
                var col = Box("cv-col");
                col.Add(Text(Loc.Format("game.council.year", h.year + 1) + "  " + (h.presidentName.Length > 0 ? h.presidentName : "-") + (h.isPlayer ? "  " + Loc.Get("game.council.you_tag") : ""), "cv-name", "bold"));
                col.Add(Text(h.partyName, "cv-sub"));
                row.Add(col);
                row.Add(EmojiLabel(h.isPlayer ? "🏆" : "🎖️", "cv-step-emoji"));
                card.Add(row);
            }
            return card;
        }

        void BuildResults()
        {
            var list = _state.council.results;
            if (StudentCouncilSystem.HallOfFame(_state).Count > 0) _content.Add(BuildHall());
            if (list.Count == 0)
            {
                var c = Card("hero");
                c.Add(EmojiLabel("🗳️", "cv-big-emoji"));
                c.Add(Text(Loc.Get("game.council.no_results"), "cv-sub"));
                _content.Add(c);
                return;
            }
            var res = list.FirstOrDefault(r => r.year == _resultYear) ?? list[list.Count - 1];
            if (list.Count > 1)
            {
                var tabs = Box("cv-chips");
                foreach (var r in list)
                {
                    int y = r.year;
                    var t = Chip(Loc.Format("game.council.year", y + 1), r == res ? "accent" : null);
                    Tap(t, () => { _resultYear = y; Refresh(); }, SfxId.Select);
                    tabs.Add(t);
                }
                _content.Add(tabs);
            }
            _content.Add(BuildResultBlock(res));
        }

        VisualElement BuildResultBlock(ElectionResult res)
        {
            var card = Card();
            card.Add(Text(Loc.Format("game.council.year", res.year + 1), "cv-h3", "bold"));
            if (res.winner >= 0 && res.winner < res.names.Count)
            {
                var wr = Box("cv-champ");
                wr.style.backgroundColor = Hex(res.colors[res.winner]);
                wr.Add(EmojiLabel("🏆", "cv-champ-emoji"));
                var wc = Box("cv-col");
                wc.Add(Text(Loc.Format("game.council.winner", res.names[res.winner]), "cv-champ-txt", "bold"));
                if (res.presidentName.Length > 0)
                    wc.Add(Text(Loc.Format("game.council.new_president", res.presidentName), "cv-champ-sub"));
                wr.Add(wc);
                card.Add(wr);
                card.Add(Text(Loc.Get(res.majority ? "game.council.majority" : "game.council.minority"), "cv-sub"));
            }
            card.Add(KeyValue(Loc.Get("game.council.turnout"), res.voters + "/" + res.eligible + "  (" + (res.eligible > 0 ? res.voters * 100 / res.eligible : 0) + "%)"));
            int max = Math.Max(1, res.votes.Count > 0 ? res.votes.Max() : 1);
            int total = Math.Max(1, res.votes.Sum());
            for (int i = 0; i < res.names.Count; i++)
            {
                var row = Box("cv-bar-row");
                row.EnableInClassList("mine", i == res.playerVote);
                var line = Box("cv-row");
                line.Add(Dot(res.colors[i]));
                line.Add(Text(res.names[i], "cv-name", "bold"));
                card.Add(row);
                row.Add(line);
                row.Add(Meter(res.votes[i] * 100 / max, res.colors[i]));
                row.Add(Text(Loc.Format("game.council.votes_line", res.votes[i], res.votes[i] * 100 / total, res.seats[i]), "cv-sub"));
            }
            string you = res.playerVote >= 0 && res.playerVote < res.names.Count ? Loc.Format("game.council.you_voted", res.names[res.playerVote])
                : res.playerVote == -1 ? Loc.Get("game.council.you_abstained") : "";
            if (you.Length > 0) card.Add(Text(you, "cv-sub"));
            return card;
        }

        // ================= หน้าต่างลอย =================

        (VisualElement card, ScrollView body) OpenModal(string title, bool allowScrimClose = true)
        {
            CloseOverlay();
            var scrim = Box("st-modal-scrim");
            if (allowScrimClose) Tap(scrim, () => CloseOverlay(), SfxId.SheetClose);
            var card = Box("st-modal-card", "cv-modal");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(card);
            var head = Box("cv-modal-head");
            head.Add(Text(title, "cv-h2", "bold"));
            if (allowScrimClose)
            {
                var x = Box("cv-modal-x");
                x.Add(Icon(LineIconKind.Close, "cv-back-icon"));
                Tap(x, () => CloseOverlay(), SfxId.SheetClose);
                head.Add(x);
            }
            card.Add(head);
            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("cv-modal-body");
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            body.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(body);
            card.Add(body);
            _host.Add(scrim);
            _overlay = scrim;
            SfxPlayer.Play(SfxId.SheetOpen);
            return (card, body);
        }

        void OpenFoundModal(bool edit)
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var party = edit ? StudentCouncilSystem.PartyAt(_state, mine) : null;
            var (card, body) = OpenModal(Loc.Get(edit ? "game.council.edit" : "game.council.found"));

            body.Add(Text(Loc.Get("game.council.f_name"), "cv-k"));
            var nameField = new TextField { value = party?.name ?? "", maxLength = 24 };
            nameField.AddToClassList("cv-input");
            body.Add(nameField);
            body.Add(Text(Loc.Get("game.council.f_motto"), "cv-k"));
            var mottoField = new TextField { value = party?.motto ?? "", maxLength = 40 };
            mottoField.AddToClassList("cv-input");
            body.Add(mottoField);

            body.Add(Text(Loc.Get("game.council.f_policy"), "cv-k"));
            var picked = new List<string>(party?.policies ?? new List<string>());
            var chips = Box("cv-chips");
            var chipEls = new Dictionary<string, VisualElement>();
            void Sync() { foreach (var kv in chipEls) kv.Value.EnableInClassList("accent", picked.Contains(kv.Key)); }
            foreach (var pol in StudentCouncilSystem.Policies)
            {
                string id = pol;
                var ch = Chip(Loc.Get("game.council.policy." + id));
                chipEls[id] = ch;
                Tap(ch, () =>
                {
                    if (picked.Contains(id)) picked.Remove(id);
                    else { if (picked.Count >= 2) picked.RemoveAt(0); picked.Add(id); }
                    Sync();
                }, SfxId.Select);
                chips.Add(ch);
            }
            Sync();
            body.Add(chips);
            var msg = Text("", "cv-err");
            body.Add(msg);

            body.Add(Btn(Loc.Get(edit ? "game.council.save" : "game.council.found_go"), () =>
            {
                var f = edit
                    ? StudentCouncilSystem.UpdateIdentity(_state, nameField.value, mottoField.value, picked)
                    : StudentCouncilSystem.FoundParty(_state, nameField.value, mottoField.value, picked);
                if (f != Fail.None) { msg.text = Err(f); return; }
                CloseOverlay();
                Changed();
                _seg = "mine";
                Refresh();
            }));
        }

        // ---------- หน้าจัดการ: ตำแหน่ง / สมาชิก ----------

        VisualElement PersonRow(string label, Student s, string emptyText = null)
        {
            var r = Box("cv-kv");
            r.Add(Text(label, "cv-k"));
            bool me = s != null && s.id == _state.player.studentId;
            r.Add(Text(s != null ? GameText.Nick(s) + (me ? "  " + Loc.Get("game.council.you_tag") : "") : (emptyText ?? Loc.Get("game.council.vacant")), "cv-v", "bold"));
            if (s != null && !me) Tap(r, () => _inspectStudent?.Invoke(s), SfxId.Select);
            return r;
        }

        void OpenPartyModal(int idx, bool showAll = false)
        {
            var p = StudentCouncilSystem.PartyAt(_state, idx);
            if (p == null) return;
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var members = StudentCouncilSystem.Members(_state, idx);
            var (card, body) = OpenModal(StudentCouncilSystem.PartyName(_state, idx));

            // แบนเนอร์สีพรรค
            var banner = Box("cv-champ");
            banner.style.backgroundColor = Hex(StudentCouncilSystem.PartyColor(_state, idx));
            banner.Add(EmojiLabel("🚩", "cv-champ-emoji"));
            var bc = Box("cv-col");
            string motto = StudentCouncilSystem.PartyMotto(_state, idx);
            bc.Add(Text(motto.Length > 0 ? "“" + motto + "”" : StudentCouncilSystem.PartyName(_state, idx), "cv-champ-txt", "bold"));
            bc.Add(Text(Loc.Format("game.council.members", members.Count), "cv-champ-sub"));
            banner.Add(bc);
            body.Add(banner);

            var chips = Box("cv-chips");
            if (idx == mine) chips.Add(Chip(Loc.Get("game.council.your_party"), "accent"));
            if (p.registered) chips.Add(Chip(Loc.Get("game.council.registered"), "good"));
            foreach (var pol in p.policies) chips.Add(Chip(Loc.Get("game.council.policy." + pol)));
            body.Add(chips);

            // ผู้นำพรรค
            var lead = Card();
            lead.Add(Text(Loc.Get("game.council.roles"), "cv-h3", "bold"));
            foreach (var role in StudentCouncilSystem.Roles)
                lead.Add(PersonRow(Loc.Get("game.council.role." + role), StudentCouncilSystem.RoleHolder(_state, idx, role)));
            var adv = StudentCouncilSystem.Advisor(_state, idx);
            var ar = Box("cv-kv");
            ar.Add(Text(Loc.Get("game.council.advisor"), "cv-k"));
            ar.Add(Text(adv != null ? GameText.TeacherName(adv) : Loc.Get("game.council.vacant"), "cv-v", "bold"));
            lead.Add(ar);
            lead.Add(KeyValue(Loc.Get("game.council.seats_last"), p.lastYearSeats + "/" + StudentCouncilSystem.Seats));
            body.Add(lead);

            // สมาชิก (ย่อไว้ก่อน กดดูทั้งหมดได้)
            var mem = Card();
            mem.Add(Text(Loc.Format("game.council.members_title", members.Count), "cv-h3", "bold"));
            var ordered = members.OrderByDescending(x => x.id == _state.player.studentId).ThenByDescending(x => x.grade).ToList();
            int shown = showAll ? ordered.Count : Math.Min(6, ordered.Count);
            for (int i = 0; i < shown; i++)
            {
                var s = ordered[i];
                string role = StudentCouncilSystem.RoleOf(_state, idx, s.id);
                mem.Add(PersonRow(Loc.Get("game.council.role." + role), s));
            }
            if (ordered.Count > shown)
                mem.Add(Btn(Loc.Format("game.council.more_members", ordered.Count - shown), () => OpenPartyModal(idx, true), "soft", SfxId.Select));
            body.Add(mem);
        }

        void OpenRolesManage()
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var party = StudentCouncilSystem.PartyAt(_state, mine);
            if (party == null) return;
            bool founder = party.custom && party.founderId == _state.player.studentId;
            var (card, body) = OpenModal(Loc.Get("game.council.roles"));
            foreach (var role in StudentCouncilSystem.Roles)
            {
                string r = role;
                var holder = StudentCouncilSystem.RoleHolder(_state, mine, r);
                var row = Box("cv-opt");
                var left = Box("cv-col");
                left.Add(Text(Loc.Get("game.council.role." + r), "cv-k"));
                left.Add(Text(holder != null ? StudentLine(holder) : Loc.Get("game.council.vacant"), "cv-name", "bold"));
                row.Add(left);
                if (founder) { row.Add(Icon(LineIconKind.ChevronRight, "cv-chev")); Tap(row, () => OpenRoleModal(r), SfxId.Select); }
                else if (holder != null) Tap(row, () => _inspectStudent?.Invoke(holder), SfxId.Select);
                body.Add(row);
            }
            var adv = StudentCouncilSystem.Advisor(_state, mine);
            var advRow = Box("cv-opt");
            var al = Box("cv-col");
            al.Add(Text(Loc.Get("game.council.advisor"), "cv-k"));
            al.Add(Text(adv != null ? GameText.TeacherName(adv) : Loc.Get("game.council.vacant"), "cv-name", "bold"));
            advRow.Add(al);
            if (founder) { advRow.Add(Icon(LineIconKind.ChevronRight, "cv-chev")); Tap(advRow, OpenAdvisorModal, SfxId.Select); }
            body.Add(advRow);
        }

        void OpenMembersManage()
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            if (StudentCouncilSystem.PartyAt(_state, mine) == null) return;
            var members = StudentCouncilSystem.Members(_state, mine);
            var (card, body) = OpenModal(Loc.Format("game.council.members_title", members.Count));
            body.Add(Btn(Loc.Get("game.council.invite"), OpenInviteModal, "soft", SfxId.Select));
            body.Add(Btn(Loc.Get("game.council.drive"), () =>
            {
                var f = StudentCouncilSystem.RecruitDrive(_state, out int joined);
                _toast?.Invoke(f == Fail.None ? Loc.Format("game.council.drive_ok", joined) : Err(f));
                Changed();
                Refresh();
                OpenMembersManage();
            }, StudentCouncilSystem.DriveUsedNow(_state) ? "disabled" : "soft", SfxId.Select));
            foreach (var m in members.OrderByDescending(x => x.id == _state.player.studentId).ThenByDescending(x => x.grade))
            {
                var s = m;
                var row = Box("cv-opt");
                var col = Box("cv-col");
                col.Add(Text(StudentLine(s) + (s.id == _state.player.studentId ? "  " + Loc.Get("game.council.you_tag") : ""), "cv-name", "bold"));
                col.Add(Text(Loc.Get("game.council.role." + StudentCouncilSystem.RoleOf(_state, mine, s.id)), "cv-sub"));
                row.Add(col);
                if (s.id != _state.player.studentId) Tap(row, () => _inspectStudent?.Invoke(s), SfxId.Select);
                body.Add(row);
            }
        }

        void OpenRoleModal(string role)
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var (card, body) = OpenModal(Loc.Get("game.council.role." + role));
            foreach (var m in StudentCouncilSystem.Members(_state, mine).OrderByDescending(x => x.grade).Take(40))
            {
                var s = m;
                var row = Box("cv-opt");
                var col = Box("cv-col");
                col.Add(Text(StudentLine(s), "cv-name", "bold"));
                col.Add(Text(Loc.Get("game.council.role." + StudentCouncilSystem.RoleOf(_state, mine, s.id)), "cv-sub"));
                row.Add(col);
                Tap(row, () =>
                {
                    StudentCouncilSystem.SetRole(_state, role, s.id);
                    Changed();
                    Refresh();
                    OpenRolesManage();
                }, SfxId.Positive);
                body.Add(row);
            }
        }

        void OpenInviteModal()
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var (card, body) = OpenModal(Loc.Get("game.council.invite"));
            body.Add(Text(Loc.Format("game.council.energy_left", _state.player.energy), "cv-sub"));

            var seen = new HashSet<int>();
            var list = new List<Student>();
            foreach (var rel in _state.relations.Where(r => r.student >= 0 && r.known).OrderByDescending(r => r.close).Take(30))
                if (rel.student < _state.world.students.Count && seen.Add(rel.student)) list.Add(_state.world.students[rel.student]);
            foreach (var s in SocialSystem.ActiveClassmates(_state))
                if (s != null && s.id != _state.player.studentId && seen.Add(s.id)) list.Add(s);
            list = list.Where(s => s != null && s.id != _state.player.studentId && s.party < 0 && !SocialSystem.IsGraduatedOrInactive(s)).Take(18).ToList();
            if (list.Count == 0) body.Add(Text(Loc.Get("game.council.invite_none"), "cv-sub"));

            foreach (var st in list)
            {
                var s = st;
                var row = Box("cv-opt");
                var col = Box("cv-col");
                col.Add(Text(StudentLine(s), "cv-name", "bold"));
                var meta = Box("cv-chips");
                meta.Add(Chip(Loc.Format("game.council.chance", StudentCouncilSystem.InviteChance(_state, s))));
                col.Add(meta);
                row.Add(col);
                Tap(row, () =>
                {
                    var f = StudentCouncilSystem.InviteStudent(_state, s);
                    _toast?.Invoke(f == Fail.None ? Loc.Format("game.council.invite_ok", GameText.Nick(s)) : f == Fail.Refused ? Loc.Format("game.council.invite_no", GameText.Nick(s)) : Err(f));
                    Changed();
                    Refresh();
                    OpenInviteModal();
                }, SfxId.Select);
                body.Add(row);
            }
        }

        void OpenAdvisorModal()
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var (card, body) = OpenModal(Loc.Get("game.council.advisor"));
            body.Add(Text(Loc.Get("game.council.advisor_hint"), "cv-sub"));
            var teachers = _state.world.teachers.Where(t => t != null && !StudentCouncilSystem.IsAdvisorElsewhere(_state, t, mine))
                .OrderByDescending(t => StudentCouncilSystem.AdvisorChance(_state, t)).Take(14).ToList();
            foreach (var th in teachers)
            {
                var t = th;
                var row = Box("cv-opt");
                var col = Box("cv-col");
                col.Add(Text(GameText.TeacherName(t), "cv-name", "bold"));
                var meta = Box("cv-chips");
                meta.Add(Chip(Loc.Format("game.council.chance", StudentCouncilSystem.AdvisorChance(_state, t))));
                if (StudentCouncilSystem.PartyAt(_state, mine).advisorId == t.id) meta.Add(Chip(Loc.Get("game.council.advisor"), "good"));
                col.Add(meta);
                row.Add(col);
                Tap(row, () =>
                {
                    var f = StudentCouncilSystem.InviteAdvisor(_state, t);
                    _toast?.Invoke(f == Fail.None ? Loc.Format("game.council.advisor_ok", GameText.TeacherName(t)) : f == Fail.Refused ? Loc.Format("game.council.advisor_no", GameText.TeacherName(t)) : Err(f));
                    Changed();
                    Refresh();
                    if (f == Fail.None) OpenRolesManage();
                }, SfxId.Select);
                body.Add(row);
            }
        }

        // ---------- วันเลือกตั้ง: ลงคะแนน + สรุปผล ----------

        public void OpenElectionModal(Action onDone)
        {
            StudentCouncilSystem.Ensure(_state);
            var ballot = StudentCouncilSystem.Ballot(_state);
            int mine = StudentCouncilSystem.PlayerParty(_state);
            int choice = ballot.Contains(mine) ? mine : -1;
            var (card, body) = OpenModal(Loc.Get("game.council.vote_title"), false);
            body.Add(Text(Loc.Get("game.council.vote_sub"), "cv-sub"));
            if (mine >= 0 && !ballot.Contains(mine)) body.Add(Text(Loc.Get("game.council.not_on_ballot"), "cv-err"));
            var rows = new Dictionary<int, VisualElement>();
            void Sync() { foreach (var kv in rows) kv.Value.EnableInClassList("selected", kv.Key == choice); }

            foreach (int i in ballot)
            {
                int idx = i;
                var p = StudentCouncilSystem.PartyAt(_state, idx);
                var row = Box("cv-vote");
                var r = Box("cv-row");
                r.Add(Dot(StudentCouncilSystem.PartyColor(_state, idx), true));
                var col = Box("cv-col");
                col.Add(Text(StudentCouncilSystem.PartyName(_state, idx), "cv-h3", "bold"));
                string motto = StudentCouncilSystem.PartyMotto(_state, idx);
                if (motto.Length > 0) col.Add(Text("“" + motto + "”", "cv-motto"));
                r.Add(col);
                row.Add(r);
                var pres = StudentCouncilSystem.RoleHolder(_state, idx, "president");
                if (pres != null) row.Add(KeyValue(Loc.Get("game.council.role.president"), GameText.Nick(pres)));
                var chips = Box("cv-chips");
                foreach (var pol in p.policies) chips.Add(Chip(Loc.Get("game.council.policy." + pol)));
                row.Add(chips);
                rows[idx] = row;
                Tap(row, () => { choice = idx; Sync(); }, SfxId.Select);
                body.Add(row);
            }
            var abst = Box("cv-vote");
            abst.Add(Text(Loc.Get("game.council.abstain"), "cv-h3", "bold"));
            rows[-1] = abst;
            Tap(abst, () => { choice = -1; Sync(); }, SfxId.Select);
            body.Add(abst);
            Sync();

            body.Add(Btn(Loc.Get("game.council.vote_go"), () =>
            {
                var res = StudentCouncilSystem.CastVote(_state, choice);
                Changed();
                if (res == null) { CloseOverlay(); onDone?.Invoke(); return; }
                OpenResultModal(res, onDone);
            }));
        }

        VisualElement BuildRoleAct()
        {
            var card = Card();
            string role = StudentCouncilSystem.PlayerRole(_state);
            card.Add(Text(Loc.Get("game.council.ract.title"), "cv-h3", "bold"));
            card.Add(Text(Loc.Format("game.council.ract.sub", Loc.Get("game.council.role." + role), StudentCouncilSystem.RoleActCost), "cv-sub"));
            bool used = StudentCouncilSystem.RoleActUsedThisYear(_state);
            bool afford = _state.player.energy >= StudentCouncilSystem.RoleActCost;
            foreach (var ch in StudentCouncilSystem.RoleActChoices(role))
            {
                string choice = ch;
                var row = Box("cv-opt");
                row.EnableInClassList("disabled", used || !afford);
                var col = Box("cv-col");
                col.Add(Text(Loc.Get("game.council.ract." + choice), "cv-name", "bold"));
                col.Add(Text(Loc.Get("game.council.ract." + choice + ".sub"), "cv-sub"));
                row.Add(col);
                if (used) row.Add(Chip(Loc.Get("game.council.used"), "warn"));
                else if (afford)
                    Tap(row, () =>
                    {
                        var f = StudentCouncilSystem.RoleAct(_state, choice);
                        _toast?.Invoke(f == Fail.None ? Loc.Get("game.council.ract.done") : Err(f));
                        Changed();
                        Refresh();
                    }, SfxId.Positive);
                card.Add(row);
            }
            return card;
        }

        // ---------- มินิเกมปราศรัย / ดีเบต ----------

        Action _afterRally;

        /// <summary>เริ่มจากห้องที่ใช้จริง: ปราศรัยที่หอประชุมหรือโรงอาหาร ดีเบตที่หอประชุม · จบแล้วเรียก onDone ให้หน้าห้องวาดใหม่</summary>
        public void OpenRally(int action, string placeId, Action onDone)
        {
            if (placeId == null)
            {
                var f = StudentCouncilSystem.RallyBegin(_state, action);
                if (f != Fail.None) { _toast?.Invoke(Err(f)); return; }
                _afterRally = onDone;
                Changed();
                RallyRound(action, 0, 0);
                return;
            }
            string why = AuditoriumSystem.RallyBlocker(_state, action, placeId);
            if (why != null || !AuditoriumSystem.BeginRally(_state, action, placeId))
            {
                _toast?.Invoke(DaySlotSystem.WhyText(_state, why ?? RoomActs.WhyUsed));
                return;
            }
            _afterRally = onDone;
            Changed();
            RallyRound(action, 0, 0);
        }

        /// <summary>ไมค์ดับกลางเวที เกิดแทนคำถามของรอบนั้น</summary>
        void RallyMic(int action, int round, int total)
        {
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var (_, body) = OpenModal(Loc.Get("game.council.act." + StudentCouncilSystem.CampaignActions[action]), false);
            body.Add(Text(Loc.Format("game.council.rally.round", round + 1, StudentCouncilSystem.RallyRounds(action)), "cv-sub"));
            var q = Box("cv-champ");
            q.style.backgroundColor = Hex(StudentCouncilSystem.PartyColor(_state, mine));
            q.Add(EmojiLabel("🎤", "cv-champ-emoji"));
            var col = Box("cv-col");
            col.Add(Text(Loc.Get("game.aud.mic.title"), "cv-champ-txt", "bold"));
            q.Add(col);
            body.Add(q);
            body.Add(Text(Loc.Get("game.aud.mic.body"), "cv-sub"));
            foreach (var ch in new[] { "voice", "clap", "wait" })
            {
                string choice = ch, why = AuditoriumSystem.MicBlocker(_state, ch);
                var btn = SocialModals.ChoiceButton(Loc.Get("game.aud.mic.c." + choice), "mint", null, choice == "clap" ? new[] { "leadership" } : null,
                    why != null ? Loc.Get(why) : null);
                body.Add(btn);
                if (why != null) continue;
                Tap(btn, () =>
                {
                    int pts = AuditoriumSystem.MicPoints(_state, choice);
                    RallyFeedback(action, round, total + pts, pts, Loc.Get("game.aud.mic.r." + choice), null);
                }, SfxId.Select);
            }
        }

        void RallyRound(int action, int round, int total)
        {
            if (AuditoriumSystem.MicFails(_state, action, round)) { RallyMic(action, round, total); return; }
            int mine = StudentCouncilSystem.PlayerParty(_state);
            var party = StudentCouncilSystem.PartyAt(_state, mine);
            int rounds = StudentCouncilSystem.RallyRounds(action);
            var (card, body) = OpenModal(Loc.Get("game.council.act." + StudentCouncilSystem.CampaignActions[action]), false);
            body.Add(Text(Loc.Format("game.council.rally.round", round + 1, rounds), "cv-sub"));
            string asked = StudentCouncilSystem.RallyAsk(_state, action, round);
            var q = Box("cv-champ");
            q.style.backgroundColor = Hex(StudentCouncilSystem.PartyColor(_state, mine));
            q.Add(EmojiLabel("🎤", "cv-champ-emoji"));
            var qc = Box("cv-col");
            qc.Add(Text(Loc.Get("game.council.rally.q." + asked), "cv-champ-txt", "bold"));
            q.Add(qc);
            body.Add(q);
            if (party != null)
            {
                var chips = Box("cv-chips");
                chips.Add(Text(Loc.Get("game.council.rally.yours"), "cv-sub"));
                foreach (var pol in party.policies) chips.Add(Chip(Loc.Get("game.council.policy." + pol)));
                body.Add(chips);
            }
            foreach (var o in StudentCouncilSystem.RallyOptions(_state, action, round))
            {
                string opt = o;
                var btn = SocialModals.ChoiceButton(Loc.Get("game.council.rally.a." + opt), "mint");
                Tap(btn, () =>
                {
                    int pts = StudentCouncilSystem.RallyPick(_state, action, round, opt);
                    bool proof = StudentCouncilSystem.RallyProof(_state, action, round, opt);
                    RallyFeedback(action, round, total + pts, pts, Loc.Get("game.council.rally.a." + opt), proof ? Loc.Get("game.council.rally.proof") : null);
                }, SfxId.Select);
                body.Add(btn);
            }
        }

        void RallyFeedback(int action, int round, int total, int pts, string answered, string note)
        {
            int rounds = StudentCouncilSystem.RallyRounds(action);
            var (card, body) = OpenModal(Loc.Get("game.council.act." + StudentCouncilSystem.CampaignActions[action]), false);
            string tone = pts >= 3 ? "good" : pts >= 1 ? "ok" : "poor";
            var stamp = Box("cv-champ");
            stamp.style.backgroundColor = Hex(pts >= 3 ? "#16A34A" : pts >= 1 ? "#F59E0B" : "#DC2626");
            var col = Box("cv-col");
            col.Add(Text(Loc.Get("game.council.rally.fb." + tone), "cv-champ-txt", "bold"));
            col.Add(Text(Loc.Format("game.council.rally.pts", pts, StudentCouncilSystem.RallyMaxPerRound), "cv-champ-sub"));
            stamp.Add(col);
            body.Add(stamp);
            body.Add(Text(answered, "cv-sub"));
            if (note != null) body.Add(Text(note, "cv-sub"));
            bool last = round + 1 >= rounds;
            body.Add(Btn(Loc.Get(last ? "game.council.rally.finish" : "game.sev.continue"), () =>
            {
                if (!last) { RallyRound(action, round + 1, total); return; }
                int gain = StudentCouncilSystem.RallyFinish(_state, action, total);
                Changed();
                OpenRallyDone(action, total, gain);
            }));
        }

        void OpenRallyDone(int action, int total, int gain)
        {
            var (card, body) = OpenModal(Loc.Get("game.council.rally.done"), false);
            SfxPlayer.Play(SfxId.Victory);
            int max = StudentCouncilSystem.RallyRounds(action) * StudentCouncilSystem.RallyMaxPerRound;
            body.Add(KeyValue(Loc.Get("game.council.rally.score"), total + "/" + max));
            body.Add(KeyValue(Loc.Get("game.council.campaign"), "+" + gain));
            body.Add(Btn(Loc.Get("game.sev.continue"), () =>
            {
                CloseOverlay();
                Changed();
                Refresh();
                var done = _afterRally;
                _afterRally = null;
                done?.Invoke();
            }));
        }

        // ---------- ข่าวและดราม่าช่วงหาเสียง ----------

        public void OpenDramaModal(Action onDone)
        {
            string id = StudentCouncilSystem.PendingDrama(_state);
            if (id.Length == 0) { onDone?.Invoke(); return; }
            var (card, body) = OpenModal(Loc.Get("game.council.drama." + id + ".title"), false);
            var news = Box("cv-champ");
            news.style.backgroundColor = Hex("#EF4444");
            news.Add(EmojiLabel("📣", "cv-champ-emoji"));
            var nc = Box("cv-col");
            nc.Add(Text(Loc.Get("game.council.drama." + id + ".title"), "cv-champ-txt", "bold"));
            nc.Add(Text(Loc.Get("game.council.drama." + id + ".intro"), "cv-champ-sub"));
            news.Add(nc);
            body.Add(news);
            body.Add(Text(Loc.Format("game.council.energy_left", _state.player.energy), "cv-sub"));
            foreach (var ch in StudentCouncilSystem.DramaChoices(id))
            {
                string choice = ch;
                int cost = StudentCouncilSystem.DramaCost(choice);
                bool afford = _state.player.energy >= cost;
                var row = Box("cv-opt");
                row.EnableInClassList("disabled", !afford);
                var col = Box("cv-col");
                col.Add(Text(Loc.Get("game.council.dch." + choice), "cv-name", "bold"));
                col.Add(Text(Loc.Get("game.council.dch." + choice + ".sub"), "cv-sub"));
                if (cost > 0) { var m = Box("cv-chips"); m.Add(Chip(Loc.Format("game.sev.cost", cost))); col.Add(m); }
                row.Add(col);
                if (afford)
                    Tap(row, () =>
                    {
                        var o = StudentCouncilSystem.ChooseDrama(_state, choice);
                        Changed();
                        if (o == null) { CloseOverlay(); onDone?.Invoke(); return; }
                        OpenDramaResult(o, onDone);
                    }, SfxId.Select);
                body.Add(row);
            }
        }

        void OpenDramaResult(StudentCouncilSystem.DramaOutcome o, Action onDone)
        {
            var (card, body) = OpenModal(Loc.Get("game.council.drama." + o.Id + ".title"), false);
            var stamp = Box("cv-champ");
            stamp.style.backgroundColor = Hex(o.Good ? "#16A34A" : "#DC2626");
            var col = Box("cv-col");
            col.Add(Text(Loc.Get(o.Good ? "game.council.drama.good" : "game.council.drama.bad"), "cv-champ-txt", "bold"));
            col.Add(Text(Loc.Get("game.council.dch." + o.Choice + (o.Good ? ".ok" : ".fail")), "cv-champ-sub"));
            stamp.Add(col);
            body.Add(stamp);
            body.Add(KeyValue(Loc.Get("game.council.campaign"), (o.Delta >= 0 ? "+" : "") + o.Delta));
            body.Add(Btn(Loc.Get("game.sev.continue"), () => { CloseOverlay(); Changed(); onDone?.Invoke(); }));
        }

        public void OpenSessionModal(Action onDone)
        {
            var c = StudentCouncilSystem.Ensure(_state);
            string id = c.pendingSession;
            if (string.IsNullOrEmpty(id)) { onDone?.Invoke(); return; }
            int mine = StudentCouncilSystem.PlayerParty(_state);
            bool inGov = mine == c.govParty;
            var (card, body) = OpenModal(Loc.Get("game.council.sess." + id + ".title"), false);
            body.Add(Text(Loc.Get("game.council.sess." + id + ".intro"), "cv-sub"));
            body.Add(Text(Loc.Format("game.council.sess_side", Loc.Get(inGov ? "game.council.side.gov" : "game.council.side.opp"), c.approval), "cv-sub"));
            body.Add(Text(Loc.Format("game.council.energy_left", _state.player.energy), "cv-sub"));
            if (id == "review") AddPromises(body, StudentCouncilSystem.PromiseChanges(_state));
            string[] choices = { "support", "debate", "abstain" };
            foreach (var ch in choices)
            {
                string choice = ch;
                bool afford = choice != "debate" || _state.player.energy >= 1;
                var row = Box("cv-opt");
                row.EnableInClassList("disabled", !afford);
                var col = Box("cv-col");
                col.Add(Text(Loc.Get("game.council.choice." + choice + (inGov ? ".gov" : ".opp")), "cv-name", "bold"));
                col.Add(Text(Loc.Get("game.council.choice." + choice + ".sub"), "cv-sub"));
                row.Add(col);
                if (afford)
                    Tap(row, () =>
                    {
                        var o = StudentCouncilSystem.ChooseSession(_state, choice);
                        Changed();
                        if (o == null) { CloseOverlay(); onDone?.Invoke(); return; }
                        OpenSessionResult(o, onDone);
                    }, SfxId.Select);
                body.Add(row);
            }
        }

        void OpenSessionResult(StudentCouncilSystem.SessionOutcome o, Action onDone)
        {
            var (card, body) = OpenModal(Loc.Get("game.council.sess." + o.Id + ".title"), false);
            var stamp = Box("cv-champ");
            stamp.style.backgroundColor = Hex(o.Passed ? "#16A34A" : "#DC2626");
            var col = Box("cv-col");
            col.Add(Text(Loc.Get(o.Passed ? "game.council.sess.passed" : "game.council.sess.failed"), "cv-champ-txt", "bold"));
            col.Add(Text(Loc.Format("game.council.sess.seats", o.SupportSeats, StudentCouncilSystem.MajoritySeats), "cv-champ-sub"));
            stamp.Add(col);
            body.Add(stamp);
            body.Add(KeyValue(Loc.Get("game.council.approval"), (o.ApprovalDelta >= 0 ? "+" : "") + o.ApprovalDelta));
            AddPromises(body, o.Promises);
            if (o.Fell) body.Add(Text(Loc.Format("game.council.sess.fell", o.NewPresident), "cv-err"));
            body.Add(Btn(Loc.Get("game.sev.continue"), () => { CloseOverlay(); Changed(); onDone?.Invoke(); }));
        }

        void OpenResultModal(ElectionResult res, Action onDone)
        {
            var (card, body) = OpenModal(Loc.Get("game.council.result_title"), false);
            SfxPlayer.Play(SfxId.Victory);
            body.Add(BuildResultBlock(res));
            var pc = StudentCouncilSystem.PlayerParty(_state);
            if (pc >= 0)
                body.Add(Text(Loc.Format("game.council.you_role_now", Loc.Get("game.council.role." + StudentCouncilSystem.RoleOf(_state, pc, _state.player.studentId))), "cv-sub"));
            body.Add(Btn(Loc.Get("game.sev.continue"), () =>
            {
                CloseOverlay();
                Changed();
                onDone?.Invoke();
            }));
        }
    }
}
