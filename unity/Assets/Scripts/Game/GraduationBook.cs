using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สมุดรุ่นวันจบ ม.6: เล่าเรื่องเป็นหน้าๆ อดีต (6 ปีที่ผ่านมา) · ปัจจุบัน (วันจบ + ผล TCAS) · อนาคต 10 ปีข้างหน้า · ฉากจบ
    /// ข้อมูลทั้งหมดดึงจากสิ่งที่ผู้เล่นทำจริงตลอดเกม ตรรกะเส้นเรื่องอยู่ใน FutureSystem
    /// </summary>
    public sealed class GraduationBook
    {
        readonly GameState _state;
        readonly VisualElement _card;
        readonly VisualElement _overlayHost;
        readonly Action _onExit;
        sealed class Pg
        {
            public string Id, Title, Emoji;
            public int Chapter;                 // 0 ปก/สารบัญ · 1-3 บท · 4 บทส่งท้าย
            public bool Divider;
            public Func<VisualElement> Build;
        }

        readonly List<Pg> _pages = new List<Pg>();
        int _i;

        public GraduationBook(GameState state, VisualElement card, VisualElement overlayHost, Action onExit)
        {
            _state = state;
            _card = card;
            _overlayHost = overlayHost;
            _onExit = onExit;
        }

        void Add(string id, int chapter, string title, string emoji, Func<VisualElement> build, bool divider = false) =>
            _pages.Add(new Pg { Id = id, Chapter = chapter, Title = title, Emoji = emoji, Build = build, Divider = divider });

        public void Start()
        {
            FutureSystem.Finalize(_state);
            _pages.Clear();
            Add("cover", 0, Loc.Get("game.book.title"), "🎓", PageCover);
            Add("toc", 0, Loc.Get("game.book.toc"), "📖", PageToc);
            Add("ch1", 1, Loc.Get("game.book.ch.1"), "⏪", () => PageDivider(1), true);
            Add("me", 1, Loc.Get("game.book.p.me"), "📚", PageMe);
            Add("past", 1, Loc.Get("game.book.p.six"), "🏫", PagePast);
            Add("ch2", 2, Loc.Get("game.book.ch.2"), "🎓", () => PageDivider(2), true);
            Add("senior", 2, Loc.Get("game.book.p.senior"), "🏫", PageSenior);
            Add("people", 2, Loc.Get("game.book.p.people"), "👑", PagePeople);
            Add("present", 2, Loc.Get("game.book.p.day"), "📝", PagePresent);
            Add("photos", 2, Loc.Get("game.book.p.photos"), "🎬", PagePhotos);
            Add("ch3", 3, Loc.Get("game.book.ch.3"), "🔭", () => PageDivider(3), true);
            foreach (var ch in FutureSystem.Timeline(_state))
            {
                var c = ch;
                Add("fut" + c.Years, 3, Fmt("game.fut.after_title", c.Years, 18 + c.Years), c.Emoji, () => PageFuture(c));
            }
            Add("end", 4, Loc.Get("game.book.p.end"), "🌟", PageEnding);
            _i = 0;
            Show();
        }

        int IndexOf(string id) => _pages.FindIndex(x => x.Id == id);

        void GoTo(string id)
        {
            int k = IndexOf(id);
            if (k < 0) return;
            _i = k;
            Show();
        }

        // ---------- โครงหน้า ----------

        void Show()
        {
            _card.Clear();
            SfxPlayer.Play(SfxId.PageFlip);
            _card.Add(Box("gb-spine"));
            var stack = Box("gb-stack");
            var paper = Box("gb-paper");
            if (_i == 0)
            {
                stack.AddToClassList("cover");
                paper.AddToClassList("cover");
                paper.Add(_pages[0].Build());
            }
            else
            {
                var sc = new ScrollView(ScrollViewMode.Vertical);
                sc.AddToClassList("gb-scroll");
                sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                sc.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                ScrollGestures.Attach(sc);
                sc.Add(_pages[_i].Build());
                sc.Add(Box("st-end"));
                paper.Add(sc);
                paper.Add(Box("gb-gutter"));
                paper.Add(Box("gb-ribbon"));
            }
            paper.Add(Text(_i == 0 ? "" : "- " + _i + " -", "gb-pageno", "medium"));
            stack.Add(paper);
            _card.Add(stack);
            paper.style.opacity = 0;
            Tween.Run(paper, 0.28f, Easing.OutCubic, t =>
            {
                paper.style.opacity = t;
                paper.style.translate = new Translate(36f * (1f - t), 0);
            });

            var nav = Box("gb-nav");
            var prev = Box("gb-nav-btn");
            prev.Add(Icon(LineIconKind.ChevronLeft, "cv-back-icon"));
            if (_i == 0) prev.AddToClassList("off");
            else Tap(prev, () => { _i--; Show(); }, SfxId.Select);
            nav.Add(prev);
            var dots = Box("gb-dots");
            for (int d = 0; d < _pages.Count; d++)
            {
                var dot = Box("gb-dot");
                dot.EnableInClassList("on", d == _i);
                dots.Add(dot);
            }
            nav.Add(dots);
            bool last = _i == _pages.Count - 1;
            var next = Box("gb-nav-btn", "go");
            if (last) next.Add(Text(Loc.Get("game.book.exit"), "gb-nav-txt", "bold"));
            else next.Add(Icon(LineIconKind.ChevronRight, "cv-back-icon"));
            Tap(next, () =>
            {
                if (last) _onExit?.Invoke();
                else { _i++; Show(); }
            }, SfxId.Positive);
            nav.Add(next);
            _card.Add(nav);
        }

        public static VisualElement Face(GameState state, Student s)
        {
            var wrap = Box("gb-face");
            var chibi = new ChibiView { HeadOnly = true, Animate = false };
            chibi.AddToClassList("gm-avatar-chibi");
            chibi.pickingMode = PickingMode.Ignore;
            try { chibi.Data = PeopleSystem.BuildStudentAppearance(state, s); } catch (Exception) { }
            wrap.Add(chibi);
            return wrap;
        }

        static string Arg(string a) => a != null && a.StartsWith("k:") ? Loc.Get(a.Substring(2)) : a;

        VisualElement Head(string eyebrowKey, string title, string emoji)
        {
            var head = Box("gb-head");
            head.Add(EmojiGlyph(emoji, "gb-head-emoji"));
            var col = Box("gb-head-col");
            int ch = _pages[_i].Chapter;
            string eyebrow = ch == 0 ? Loc.Get("game.book.title") : ch <= 3 ? Fmt("game.book.chap", ch) + "  " + Loc.Get("game.book.ch." + ch) : Loc.Get("game.book.ch.4");
            col.Add(Text(eyebrow, "gb-eyebrow", "medium"));
            col.Add(Text(title, "gb-title", "bold"));
            head.Add(col);
            return head;
        }

        /// <summary>แถบโยงเรื่อง: แตะแล้วกระโดดไปหน้าที่เกี่ยวข้อง</summary>
        VisualElement Link(string pageId, string text)
        {
            int k = IndexOf(pageId);
            var row = Box("gb-link");
            row.Add(Icon(LineIconKind.ChevronRight, "gb-link-icon"));
            row.Add(Text(text, "gb-link-txt", "medium"));
            if (k >= 0) row.Add(Text(Fmt("game.book.goto", k), "gb-link-pg", "bold"));
            Tap(row, () => GoTo(pageId), SfxId.Select);
            return row;
        }

        string DreamName() => string.IsNullOrEmpty(_state.future.dream) ? "-" : Loc.Get("game.fut.career." + _state.future.dream + ".name");

        // ---------- สารบัญ และหน้าเปิดบท ----------

        VisualElement PageToc()
        {
            var p = Box("gb-page");
            p.Add(Head("", Loc.Get("game.book.toc"), "📖"));
            p.Add(Text(Fmt("game.book.cover.tag", DreamName()), "gb-note"));
            for (int ch = 1; ch <= 4; ch++)
            {
                var box = Box("gb-toc-ch");
                box.Add(Text(ch <= 3 ? Fmt("game.book.chap", ch) + "  " + Loc.Get("game.book.ch." + ch) : Loc.Get("game.book.ch.4"), "gb-toc-title", "bold"));
                for (int k = 0; k < _pages.Count; k++)
                {
                    var pg = _pages[k];
                    if (pg.Chapter != ch || pg.Divider) continue;
                    var line = Box("gb-toc-row");
                    line.Add(EmojiGlyph(pg.Emoji, "gb-toc-emoji"));
                    line.Add(Text(pg.Title, "gb-toc-name", "medium"));
                    line.Add(Text(k.ToString(), "gb-toc-pg", "bold"));
                    string id = pg.Id;
                    Tap(line, () => GoTo(id), SfxId.Select);
                    box.Add(line);
                }
                p.Add(box);
            }
            return p;
        }

        VisualElement PageDivider(int ch)
        {
            var p = Box("gb-page", "divider");
            var badge = Box("gb-div-badge");
            badge.Add(Text(ch.ToString(), "gb-div-num", "bold"));
            p.Add(badge);
            p.Add(Text(Fmt("game.book.chap", ch), "gb-div-eyebrow", "medium"));
            p.Add(Text(Loc.Get("game.book.ch." + ch), "gb-div-title", "bold"));
            p.Add(Box("gb-div-rule"));
            p.Add(Text(Fmt("game.book.ch." + ch + ".intro", DreamName()), "gb-div-intro"));
            p.Add(Text(Loc.Get("game.book.inchapter"), "gb-div-in", "bold"));
            for (int k = 0; k < _pages.Count; k++)
            {
                var pg = _pages[k];
                if (pg.Chapter != ch || pg.Divider) continue;
                var line = Box("gb-toc-row");
                line.Add(EmojiGlyph(pg.Emoji, "gb-toc-emoji"));
                line.Add(Text(pg.Title, "gb-toc-name", "medium"));
                line.Add(Text(k.ToString(), "gb-toc-pg", "bold"));
                string id = pg.Id;
                Tap(line, () => GoTo(id), SfxId.Select);
                p.Add(line);
            }
            return p;
        }

        /// <summary>เส้นทางเวลาในบทอนาคต: จุด 4 จุด (+1 +4 +7 +10) จุดปัจจุบันเด่น</summary>
        VisualElement FutureTrack(int years)
        {
            var track = Box("gb-track");
            int[] ys = { 1, 4, 7, 10 };
            for (int k = 0; k < ys.Length; k++)
            {
                if (k > 0) track.Add(Box("gb-track-bar"));
                var dot = Box("gb-track-dot");
                dot.EnableInClassList("on", ys[k] == years);
                dot.EnableInClassList("past", ys[k] < years);
                dot.Add(Text(ys[k].ToString(), "gb-track-txt", "bold"));
                string id = "fut" + ys[k];
                Tap(dot, () => GoTo(id), SfxId.Select);
                track.Add(dot);
            }
            return track;
        }

        static VisualElement Chip(string text, string tone = null)
        {
            var c = Text(text, "cv-chip", "medium");
            if (tone != null) c.AddToClassList(tone);
            return c;
        }

        static string Fmt(string key, params object[] a) => Loc.Format(key, a);

        // ---------- ปก ----------

        VisualElement PageCover()
        {
            var p = Box("gb-cover-fill");
            var frame = Box("gb-cover-frame");
            frame.Add(Box("gb-cover-flex"));
            var badge = Box("gb-cover-badge");
            badge.Add(Icon(LineIconKind.GraduationCap, "gb-cover-icon"));
            frame.Add(badge);
            frame.Add(Text(Loc.Get("game.book.title"), "gb-cover-title", "bold"));
            frame.Add(Box("gb-cover-rule"));
            string school = string.IsNullOrEmpty(_state.world.schoolName) ? Loc.Get("game.rival.own") : _state.world.schoolName;
            frame.Add(Text(school, "gb-cover-school", "bold"));
            frame.Add(Text(Loc.Get("game.book.cover.class"), "gb-cover-sub"));
            frame.Add(Text(Fmt("game.book.cover.tag", DreamName()), "gb-cover-tag"));
            var plate = Box("gb-cover-plate");
            plate.Add(Text(GameText.Nick(_state.Me), "gb-cover-name", "bold"));
            frame.Add(plate);
            var chips = Box("gb-cover-chips");
            chips.Add(Text(Loc.Get("game.book.p.past"), "gb-cover-chip", "medium"));
            chips.Add(Text(Loc.Get("game.book.p.present"), "gb-cover-chip", "medium"));
            chips.Add(Text(Loc.Get("game.book.p.future"), "gb-cover-chip", "medium"));
            frame.Add(chips);
            frame.Add(Box("gb-cover-flex"));
            frame.Add(Text(Loc.Get("game.book.cover.hint"), "gb-cover-hint"));
            p.Add(frame);
            return p;
        }

        VisualElement PageMe()
        {
            var p = Box("gb-page");
            p.Add(Head("game.book.p.past", Loc.Get("game.book.p.me"), "📚"));
            p.Add(YearbookView.Entry(_overlayHost, _state, _state.Me));
            p.Add(Link("past", Fmt("game.book.link.me_past", GameText.Nick(_state.Me))));
            return p;
        }

        // ---------- อดีต ----------

        VisualElement PagePast()
        {
            var p = Box("gb-page");
            p.Add(Head("game.book.p.past", Loc.Get("game.book.p.six"), "🏫"));
            var reports = _state.study.reports ?? new List<TermReport>();
            int me = _state.player.studentId;
            var tl = Box("gb-tl");
            tl.Add(Box("gb-tl-line"));
            p.Add(tl);
            for (int g = 1; g <= GameCatalog.Grades; g++)
            {
                var r = reports.FindLast(x => x.grade == g);
                if (r == null) continue;
                var row = Box("gb-year");
                var badge = Box("gb-year-badge");
                badge.Add(Text(Fmt("game.book.grade_m", g), "gb-year-badge-txt", "bold"));
                row.Add(badge);
                var col = Box("gb-year-col");
                col.Add(Text(Loc.Get("game.book.yl." + g), "gb-year-line", "bold"));
                col.Add(Text(Fmt("game.book.gpa", StudyPlan.FormatGpa(r.gpaX100)) + "  " + Loc.Get(r.gpaX100 >= 350 ? "game.book.yb.hi" : r.gpaX100 >= 250 ? "game.book.yb.mid" : "game.book.yb.lo"), "gb-year-gpa"));
                var bar = Box("rv-bar");
                var fill = Box("rv-barfill");
                fill.style.width = Length.Percent(Mathf.Clamp(r.gpaX100 / 4f, 4, 100));
                fill.style.backgroundColor = new Color(0.15f, 0.39f, 0.92f);
                bar.Add(fill);
                col.Add(bar);
                var chips = Box("cv-chips");
                if (r.top5 != null && r.top5.Any(t => t.studentId == me)) chips.Add(Chip(Loc.Get("game.book.honor"), "good"));
                if (_state.council?.hall != null && _state.council.hall.Any(h => h.isPlayer && h.year == g - 1)) chips.Add(Chip(Loc.Get("game.book.pres"), "accent"));
                var rh = _state.schoolEvents?.rival?.history?.FirstOrDefault(y => y != null && y.year == g - 1);
                if (rh != null && rh.rank != null && rh.rank.Length > 3 && rh.rank[3] > 0 && rh.rank[3] <= 3)
                    chips.Add(Chip(Fmt("game.book.rival", rh.rank[3]), "accent"));
                if (chips.childCount > 0) col.Add(chips);
                row.Add(col);
                tl.Add(row);
            }
            var mem = _state.yearbookArchive;
            if (mem != null && mem.Count > 0)
            {
                p.Add(Text(Loc.Get("game.book.memories"), "cv-h3", "bold"));
                foreach (var m in mem.Skip(Math.Max(0, mem.Count - 4)))
                {
                    string line = m.Describe(_state);
                    if (!string.IsNullOrEmpty(line)) p.Add(Text("• " + line, "gb-note"));
                }
            }
            p.Add(Link("present", Loc.Get("game.book.link.past_present")));
            return p;
        }

        // ---------- เพื่อนร่วมรุ่น ----------

        VisualElement PersonRow(string emoji, string role, Student s, string line)
        {
            var row = Box("gb-person");
            row.Add(EmojiGlyph(emoji, "gb-person-emoji"));
            var col = Box("gb-year-col");
            col.Add(Text(role + "  " + (s != null ? GameText.Nick(s) : "-"), "gb-person-name", "bold"));
            if (!string.IsNullOrEmpty(line)) col.Add(Text(line, "gb-note"));
            row.Add(col);
            return row;
        }

        string NpcCareerLine(Student s) => Fmt("game.book.npc_dream", NpcCareerName(s));

        VisualElement PageSenior()
        {
            var p = Box("gb-page");
            p.Add(Head("", Loc.Get("game.book.p.senior"), "🏫"));
            var moments = _state.future.moments;
            if (moments == null || moments.Count == 0) p.Add(Text(Loc.Get("game.book.senior.empty"), "gb-note"));
            else
            {
                var tl = Box("gb-tl");
                tl.Add(Box("gb-tl-line"));
                p.Add(tl);
                // เรียงตามลำดับเวลาของด่าน
                foreach (var st in FutureSystem.Stages)
                {
                    if (!SeniorSystem.IsSenior(st.Id)) continue;
                    string m = moments.Find(x => x.StartsWith(st.Id + ":"));
                    if (m == null) continue;
                    int c = int.Parse(m.Substring(m.IndexOf(':') + 1));
                    var row = Box("gb-year");
                    var badge = Box("gb-year-badge");
                    badge.Add(EmojiGlyph(st.Emoji, "gb-toc-emoji"));
                    row.Add(badge);
                    var col = Box("gb-year-col");
                    col.Add(Text(Loc.Get("game.fut.stage." + st.Id), "gb-year-line", "bold"));
                    col.Add(Text(Loc.Get("game.sn." + st.Id + ".r" + c), "gb-note"));
                    row.Add(col);
                    tl.Add(row);
                }
            }
            p.Add(Link("people", Loc.Get("game.book.link.senior_people")));
            return p;
        }

        VisualElement PagePeople()
        {
            var p = Box("gb-page");
            p.Add(Head("game.book.p.present", Loc.Get("game.book.p.people"), "👑"));
            string myNick = GameText.Nick(_state.Me);

            var bf = FutureSystem.BestFriend(_state);
            if (bf != null)
            {
                p.Add(PersonRow("🎁", Loc.Get("game.book.friend"), bf, Fmt("game.book.wish." + (bf.id % 4), myNick)));
            }
            foreach (var fate in _state.future.fates)
            {
                if (fate.id < 0 || fate.id >= _state.world.students.Count) continue;
                var fs = _state.world.students[fate.id];
                string uniName = fate.uni >= 0 ? Loc.Get("game.fut.uni." + fate.uni) : Loc.Get("game.fut.fr.nowhere");
                p.Add(PersonRow("🎁", Loc.Get("game.book.friend"), fs, Fmt("game.fut.fr.res", uniName)));
            }
            var love = FutureSystem.Partner(_state);
            if (love != null) p.Add(PersonRow("💌", Loc.Get("game.book.partner"), love, Fmt("game.book.love_note", myNick)));

            var reports = _state.study.reports;
            var last = reports != null && reports.Count > 0 ? reports[reports.Count - 1] : null;
            var top = last?.top5 != null && last.top5.Count > 0 ? last.top5[0] : null;
            if (top != null && top.studentId >= 0 && top.studentId < _state.world.students.Count && top.studentId != _state.player.studentId)
            {
                var ts = _state.world.students[top.studentId];
                p.Add(PersonRow("🏅", Loc.Get("game.book.topper"), ts, NpcCareerLine(ts)));
            }
            var pres = _state.council?.presidentId ?? -1;
            if (pres >= 0 && pres < _state.world.students.Count && pres != _state.player.studentId)
            {
                var ps = _state.world.students[pres];
                p.Add(PersonRow("🏛️", Loc.Get("game.book.president"), ps, NpcCareerLine(ps)));
            }

            // เพื่อนร่วมรุ่นอีก 3 คนที่สนิทที่สุด
            var close = _state.relations
                .Where(r => r != null && r.student >= 0 && r.student != _state.player.studentId && r.student < _state.world.students.Count && (bf == null || r.student != bf.id))
                .OrderByDescending(r => r.close).Take(3).ToList();
            if (close.Count > 0)
            {
                p.Add(Text(Loc.Get("game.book.signs"), "cv-h3", "bold"));
                foreach (var r in close)
                {
                    var s = _state.world.students[r.student];
                    p.Add(PersonRow("✍", "", s, Fmt("game.book.wish." + ((s.id + 1) % 4), myNick)));
                }
            }
            p.Add(Link("present", bf != null ? Fmt("game.book.link.people_present", GameText.Nick(bf)) : Loc.Get("game.book.link.people_present0")));
            return p;
        }

        // ---------- ปัจจุบัน ----------

        VisualElement PagePresent()
        {
            var f = _state.future;
            var p = Box("gb-page");
            p.Add(Head("game.book.p.present", Loc.Get("game.book.p.day"), "🎓"));
            var reports = _state.study.reports;
            var last = reports != null && reports.Count > 0 ? reports[reports.Count - 1] : null;
            var stats = Box("cv-chips");
            stats.Add(Chip(Fmt("game.book.gpax", StudyPlan.FormatGpa(last?.gpaxX100 ?? 0)), "accent"));
            if (last != null && last.totalStudents > 0) stats.Add(Chip(Fmt("game.book.rank", last.playerRank, last.totalStudents)));
            stats.Add(Chip(Fmt("game.fut.you.port", FutureSystem.Portfolio(_state))));
            if (f.interview >= 0) stats.Add(Chip(Fmt("game.fut.iv.score", f.interview)));
            if (f.aid.Length > 0) stats.Add(Chip(Loc.Get("game.fut.aid." + f.aid), f.aid == "scholar" ? "good" : "warn"));
            p.Add(stats);

            p.Add(Text(Loc.Get("game.fut.tcas"), "cv-h3", "bold"));
            for (int r = 0; r < 4; r++)
            {
                string key = f.result[r] == 3 ? "confirmed" : f.result[r] == 2 ? "failed" : f.result[r] == 1 ? "passed" : f.result[r] == 4 ? "declined" : (r == 2 ? f.pick3[0] >= 0 : f.pick[r] >= 0) ? "applied" : "none";
                var row = Box("fu-road");
                var dot = Box("fu-road-dot");
                if (key == "confirmed" || key == "passed") dot.AddToClassList("good");
                else if (key == "failed") dot.AddToClassList("bad");
                dot.Add(Text((r + 1).ToString(), "fu-tier-txt", "bold"));
                row.Add(dot);
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.round." + (r + 1)), "fu-career-name", "bold"));
                string sub = Loc.Get("game.fut.status." + key);
                int u = r == 2 && f.pick3[0] >= 0 ? f.pick3[0] : f.pick[r];
                if (f.offer[r] >= 0) sub += "  " + Loc.Get("game.fut.uni." + f.offer[r]);
                else if (u >= 0) sub += "  " + Loc.Get("game.fut.uni." + u);
                col.Add(Text(sub, "fu-career-desc"));
                row.Add(col);
                p.Add(row);
            }
            var final = Box("fu-offer");
            final.Add(EmojiGlyph(f.placed >= 0 ? "🎓" : FutureArena.PathEmoji(f.path), "fu-offer-emoji"));
            final.Add(Text(f.placed >= 0 ? Loc.Get("game.fut.uni." + f.placed) : Loc.Get("game.fut.path." + f.path), "fu-offer-name", "bold"));
            final.Add(Text(f.placed >= 0 ? Fmt("game.fut.offer.sub", Loc.Get("game.fut.career." + f.dream + ".fac")) : Loc.Get("game.fut.path." + f.path + ".done"), "fu-offer-sub"));
            p.Add(final);

            p.Add(Text(Loc.Get("game.book.awards"), "cv-h3", "bold"));
            foreach (var a in FutureSystem.Awards(_state))
            {
                var row = Box("gb-person");
                row.Add(EmojiGlyph("⭐", "gb-person-emoji"));
                var col = Box("gb-year-col");
                col.Add(Text(Loc.Get("game.book.award." + a), "gb-person-name", "bold"));
                col.Add(Text(Loc.Get("game.book.award." + a + ".desc"), "gb-note"));
                row.Add(col);
                p.Add(row);
            }
            p.Add(Link("photos", Loc.Get("game.book.link.present_photos")));
            return p;
        }


        // ---------- ภาพวันสุดท้าย ----------

        VisualElement PagePhotos()
        {
            var f = _state.future;
            var p = Box("gb-page");
            p.Add(Head("game.book.p.present", Loc.Get("game.book.p.photos"), "🎬"));
            if (f.acts.Count == 0)
            {
                p.Add(Text(Loc.Get("game.book.noacts"), "gb-note"));
                p.Add(Link("fut1", Fmt("game.book.link.photos_future", DreamName())));
                return p;
            }
            string myNick = GameText.Nick(_state.Me);
            foreach (var act in f.acts)
            {
                var card = Box("gb-future-card");
                card.Add(Text(Loc.Get("game.fut.act." + act), "gb-future-title", "bold"));
                if (act == "shirt" || act == "photo")
                {
                    var faces = Box("gb-faces");
                    var list = act == "shirt" ? FutureSystem.Friends(_state) : FutureSystem.Classmates(_state, 6);
                    faces.Add(Face(_state, _state.Me));
                    foreach (var s in list) faces.Add(Face(_state, s));
                    card.Add(faces);
                }
                else card.Add(EmojiGlyph(act == "teacher" ? "🏫" : "💌", "gb-future-emoji"));
                string career = Loc.Get("game.fut.career." + f.dream + ".name");
                card.Add(Text(Fmt("game.book.cap." + act, myNick, career), "gb-future-body"));
                p.Add(card);
            }
            p.Add(Link("fut1", Fmt("game.book.link.photos_future", DreamName())));
            return p;
        }

        // ---------- อนาคต ----------

        VisualElement PageFuture(FutureSystem.Chapter ch)
        {
            var f = _state.future;
            var p = Box("gb-page", "future");
            p.Add(Head("game.book.p.future", Fmt("game.fut.after_title", ch.Years, 18 + ch.Years), ch.Emoji));
            p.Add(FutureTrack(ch.Years));
            var big = Box("gb-future-card");
            big.Add(EmojiGlyph(FutureSystem.FindCareer(f.dream)?.Emoji ?? "🎓", "gb-future-emoji"));
            big.Add(Text(Loc.Get(ch.TitleKey), "gb-future-title", "bold"));
            big.Add(Text(Fmt(ch.BodyKey, ch.Args.Select(Arg).Cast<object>().ToArray()), "gb-future-body"));
            big.Add(Text(Fmt(ch.TailKey, ch.Args.Select(Arg).Cast<object>().ToArray()), "gb-future-body"));
            p.Add(big);

            if (ch.Years == 4)
            {
                var bf = FutureSystem.BestFriend(_state);
                if (bf != null) p.Add(PersonRow("🎁", Loc.Get("game.book.friend"), bf, Fmt("game.book.friend_future", NpcCareerName(bf))));
            }
            if (ch.Years == 7)
            {
                int fate = FutureSystem.LoveFate(_state, out var partner);
                if (fate > 0) p.Add(PersonRow("💌", Loc.Get("game.book.partner"), partner, Fmt("game.fut.love." + fate, GameText.Nick(partner))));
                else p.Add(Text(Loc.Get("game.fut.love.0"), "gb-note"));
            }
            if (ch.Years == 10) p.Add(Text(Loc.Get("game.fut.career." + f.dream + ".epi"), "gb-quote"));
            p.Add(ch.Years == 10 ? Link("end", Loc.Get("game.book.link.future_end")) : Link("fut" + (ch.Years == 1 ? 4 : ch.Years == 4 ? 7 : 10), Loc.Get("game.book.link.future_next")));
            return p;
        }

        /// <summary>
        /// อาชีพของ NPC ในสมุดรุ่น: เริ่มจากสิ่งที่เขาสนใจ (ชมรม กลุ่ม) แล้วเทียบกับความสามารถจริงและผลสมัครเรียน
        /// สายที่ต้องจบปริญญาแต่คะแนนไม่ถึงหรือเพื่อนสนิทไม่ได้ที่เรียน จะเปลี่ยนไปเป็นเส้นทางที่เป็นจริงกว่า
        /// </summary>
        string NpcCareerName(Student s)
        {
            string id;
            switch (s.club)
            {
                case "football": case "basketball": case "swimming": id = "athlete"; break;
                case "singing": case "instrument": case "dancing": id = "musician"; break;
                case "drawing": case "photography": case "making_clips": case "movies": case "manga": id = "designer"; break;
                case "coding": case "gaming": id = "programmer"; break;
                case "cooking": id = "business"; break;
                case "volunteering": case "temple": id = "teacher"; break;
                case "gardening": case "pets": id = "scientist"; break;
                default:
                    switch (CreationCatalog.Groups[Mathf.Clamp(s.group, 0, CreationCatalog.Groups.Length - 1)])
                    {
                        case "nerd": id = s.study >= 80 ? "doctor" : "engineer"; break;
                        case "jock": id = "athlete"; break;
                        case "artist": id = "designer"; break;
                        case "activist": id = "lawyer"; break;
                        case "troll": id = "business"; break;
                        default:
                            id = s.study >= 85 ? "doctor" : s.study >= 70 ? "engineer" : s.study >= 50 ? "teacher" : "business";
                            break;
                    }
                    break;
            }
            if (s.study >= 90 && id != "athlete" && id != "musician") id = "doctor";

            // ความสามารถต้องถึงเกณฑ์ของสายนั้น ไม่งั้นลดเป็นสายใกล้เคียง
            switch (id)
            {
                case "doctor": if (s.study < 85) id = s.study >= 65 ? "scientist" : "teacher"; break;
                case "engineer": if (s.study < 65) id = "programmer"; break;
                case "lawyer": if (s.study < 60) id = "business"; break;
                case "scientist": if (s.study < 60) id = "teacher"; break;
                case "teacher": if (s.study < 40) id = "business"; break;
            }
            // เพื่อนสนิทที่ไม่ได้ที่เรียนในผลประกาศ ไม่ควรไปจบสายที่ต้องใช้ปริญญาเฉยๆ
            var fate = _state.future?.fates?.Find(x => x.id == s.id);
            if (fate != null && fate.uni < 0 && (id == "doctor" || id == "engineer" || id == "lawyer" || id == "scientist"))
                id = s.club == "coding" || s.club == "gaming" ? "programmer" : "business";
            return Loc.Get("game.fut.career." + id + ".name");
        }

        /// <summary>ข้อความการ์ดตอนต่อไป: ตามที่เรียนหรือเส้นทางที่ผู้เล่นได้จริงในเซฟนี้</summary>
        string SequelSub()
        {
            var f = _state.future;
            if (f.placed >= 0) return Fmt("game.book.next.sub.uni", Loc.Get("game.fut.uni." + f.placed));
            switch (f.path)
            {
                case "gap": case "work": case "biz": case "abroad": return Loc.Get("game.book.next.sub." + f.path);
            }
            return Loc.Get("game.book.next.sub");
        }

        // ---------- ฉากจบ ----------

        VisualElement PageEnding()
        {
            var f = _state.future;
            var p = Box("gb-page", "ending");
            p.Add(Text(Loc.Get("game.book.p.end"), "gb-eyebrow", "medium"));
            p.Add(EmojiGlyph(FutureSystem.FindCareer(f.dream)?.Emoji ?? "🎓", "gb-end-emoji"));
            p.Add(Text(Loc.Get("game.fut.band." + f.band), "gb-end-title", "bold"));
            p.Add(Text(Loc.Get("game.fut.career." + f.dream + ".name"), "gb-end-job", "bold"));
            var stars = Box("gb-stars");
            for (int i = 0; i <= f.level; i++) stars.Add(EmojiGlyph("⭐", "gb-star"));
            p.Add(stars);
            p.Add(Text(Loc.Get("game.fut.band." + f.band + ".desc"), "gb-note"));
            p.Add(Text(Loc.Get("game.fut.lv." + FutureSystem.Level(f)), "gb-quote"));
            var chips = Box("cv-chips");
            chips.Add(Chip(Fmt("game.book.life_score", f.lifeScore), "accent"));
            chips.Add(Chip(Fmt("game.book.collect", FutureSystem.Collected().Count, FutureSystem.EndingTotal)));
            p.Add(chips);
            p.Add(Text(Fmt("game.book.end.callback", DreamName()), "gb-callback"));
            p.Add(Link("cover", Loc.Get("game.book.link.end_restart")));
            var seq = Box("gb-sequel");
            var sb = Box("gb-sequel-badge");
            sb.Add(Icon(LineIconKind.GraduationCap, "gb-sequel-icon"));
            seq.Add(sb);
            seq.Add(Text(Loc.Get("game.book.next.eyebrow"), "gb-sequel-eyebrow", "medium"));
            seq.Add(Text(Loc.Get("game.book.next.title"), "gb-sequel-title", "bold"));
            seq.Add(Box("gb-sequel-rule"));
            seq.Add(Text(SequelSub(), "gb-sequel-sub"));
            var tbc = Box("gb-sequel-tbc");
            tbc.Add(Text(Loc.Get("game.book.next.tbc"), "gb-sequel-tbc-txt", "bold"));
            seq.Add(tbc);
            p.Add(seq);
            return p;
        }
    }
}
