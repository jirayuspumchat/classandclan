using System;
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
    /// <summary>หน้าต่างอันดับโรงเรียนคู่แข่ง: ตารางอันดับปีนี้แยกตามด้าน และประวัติอันดับรายปี (เปิดจากแท็บชีวิต)</summary>
    public sealed class RivalView
    {
        readonly GameState _state;
        readonly Action _onBack;
        readonly VisualElement _page;
        int _cat = 3;
        int _school = -1;

        public RivalView(GameState state, Action onBack)
        {
            _state = state;
            _onBack = onBack;
            _page = Box("gm-page", "cv-page");
        }

        public VisualElement Build()
        {
            Refresh();
            return _page;
        }

        static readonly string[] CatHex = { "#16A34A", "#2563EB", "#DB2777", "#F59E0B" };
        static readonly string[] CatEmoji = { "🏟", "📚", "🎺", "🏆" };
        static readonly string[] CatId = { "sports", "academic", "music", "overall" };
        static readonly string[] SchoolHex = { "#3B82F6", "#EF4444", "#22C55E", "#F59E0B", "#8B5CF6", "#EC4899", "#14B8A6", "#F97316", "#6366F1", "#84CC16" };
        static readonly string[] MedalHex = { "#F59E0B", "#94A3B8", "#B45309" };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : new Color(0.58f, 0.64f, 0.72f);

        void Refresh()
        {
            RivalSchoolSystem.Ensure(_state);
            _page.Clear();

            var top = Box("cv-top");
            var back = Box("cv-back");
            back.Add(Icon(LineIconKind.ChevronLeft, "cv-back-icon"));
            Tap(back, () => { if (_school >= 0) { _school = -1; Refresh(); } else _onBack?.Invoke(); });
            top.Add(back);
            top.Add(Text(_school >= 0 ? RivalSchoolSystem.SchoolName(_state, _school) : Loc.Get("game.rival.title"), "cv-top-title", "bold"));
            _page.Add(top);

            if (_school >= 0)
            {
                var sbody = new ScrollView(ScrollViewMode.Vertical);
                sbody.AddToClassList("cv-scroll");
                sbody.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                sbody.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                ScrollGestures.Attach(sbody);
                _page.Add(sbody);
                BuildSchool(sbody, _school);
                sbody.Add(Box("st-end"));
                return;
            }

            var segs = Box("cv-segs");
            for (int i = 0; i < 4; i++)
            {
                int ci = i;
                var chip = Box("cv-seg");
                chip.EnableInClassList("selected", _cat == ci);
                var label = Text(Loc.Get("game.rival.cat." + CatId[i]), "cv-seg-txt", "bold");
                if (_cat == ci)
                {
                    chip.style.backgroundColor = Hex(CatHex[ci]);
                    label.style.color = Color.white;
                }
                chip.Add(label);
                Tap(chip, () => { _cat = ci; Refresh(); }, SfxId.Tab);
                segs.Add(chip);
            }
            _page.Add(segs);

            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("cv-scroll");
            body.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(body);
            _page.Add(body);
            Fill(body);
            body.Add(Box("st-end"));
        }

        VisualElement Kv(string label, string value)
        {
            var row = Box("cv-kv");
            row.Add(Text(label, "cv-k"));
            row.Add(Text(value, "cv-v", "bold"));
            return row;
        }

        /// <summary>หน้าข้อมูลโรงเรียน: ที่ตั้ง ก่อตั้ง ประเภท จำนวนนักเรียน จุดเด่น พลังแต่ละด้าน ผลปีนี้ และอันดับรวมย้อนหลัง</summary>
        void BuildSchool(VisualElement body, int s)
        {
            var r = RivalSchoolSystem.Ensure(_state);
            string type = RivalSchoolSystem.Types[s];

            var banner = Box("rv-banner");
            banner.style.backgroundColor = Hex(SchoolHex[s]);
            banner.Add(EmojiGlyph("🏫", "rv-banner-emoji"));
            var bc = Box("rv-mid");
            bc.Add(Text(RivalSchoolSystem.SchoolName(_state, s), "rv-banner-txt", "bold"));
            bc.Add(Text(s == 0 ? Loc.Get("game.rival.own_motto") : "“" + Loc.Get("game.rival.motto." + s) + "”", "rv-banner-sub"));
            banner.Add(bc);
            body.Add(banner);

            body.Add(Text(s == 0 ? Loc.Get("game.rival.own_desc") : Loc.Get("game.rival.desc." + s), "cv-sub"));

            var info = Box("cv-card");
            if (s > 0) info.Add(Kv(Loc.Get("game.rival.f.area"), Loc.Get("game.rival.area." + s)));
            int ce = RivalSchoolSystem.Founded(_state, s);
            info.Add(Kv(Loc.Get("game.rival.f.founded"), Loc.Format("game.rival.f.founded_n", ce, ce + 543)));
            info.Add(Kv(Loc.Get("game.rival.f.type"), Loc.Get("game.rival.type." + type)));
            info.Add(Kv(Loc.Get("game.rival.f.students"), Loc.Format("game.rival.f.students_n", RivalSchoolSystem.Students(_state, s).ToString("N0"))));
            int best = 0;
            for (int c = 1; c < 3; c++) if (RivalSchoolSystem.Power(_state, s, c) > RivalSchoolSystem.Power(_state, s, best)) best = c;
            info.Add(Kv(Loc.Get("game.rival.f.best"), Loc.Get("game.rival.cat." + CatId[best])));
            body.Add(info);

            if (s == 0)
            {
                var pop = RivalSchoolSystem.Population(_state);
                var pc = Box("cv-card");
                pc.Add(Text(Loc.Get("game.rival.pop_title"), "cv-h3", "bold"));
                pc.Add(Text(Loc.Get("game.rival.pop_note"), "cv-sub"));
                pc.Add(Kv(Loc.Get("game.rival.pop_sports"), Mathf.RoundToInt(pop.Jock * 100f) + "%"));
                pc.Add(Kv(Loc.Get("game.rival.pop_academic"), Mathf.RoundToInt(pop.AvgStudy).ToString()));
                pc.Add(Kv(Loc.Get("game.rival.pop_music"), Mathf.RoundToInt(pop.Artist * 100f) + "%"));
                body.Add(pc);
            }

            // พลังแต่ละด้าน
            var power = Box("cv-card");
            power.Add(Text(Loc.Get("game.rival.f.power"), "cv-h3", "bold"));
            for (int c = 0; c < 3; c++)
            {
                int v = RivalSchoolSystem.Power(_state, s, c);
                var row = Box("rv-prow");
                row.Add(Text(Loc.Get("game.rival.cat." + CatId[c]), "rv-plabel", "bold"));
                var bar = Box("rv-bar", "rv-pbar");
                var fill = Box("rv-barfill");
                fill.style.backgroundColor = Hex(CatHex[c]);
                fill.style.width = Length.Percent(Mathf.Clamp(v, 4, 100));
                bar.Add(fill);
                row.Add(bar);
                row.Add(Text(v.ToString(), "rv-pnum", "bold"));
                power.Add(row);
            }
            body.Add(power);

            // ผลปีนี้
            var year = Box("cv-card");
            year.Add(Text(Loc.Get("game.rival.f.this_year"), "cv-h3", "bold"));
            bool any = false;
            for (int c = 0; c < 3; c++)
            {
                if (!r.played[c]) continue;
                any = true;
                var st = RivalSchoolSystem.Standings(_state, c);
                int rank = st.FindIndex(x => x.school == s) + 1;
                year.Add(Kv(Loc.Get("game.rival.cat." + CatId[c]), Loc.Format("game.rival.rank_score", rank, r.score[c * 10 + s])));
            }
            if (!any) year.Add(Text(Loc.Get("game.rival.none"), "cv-sub"));
            body.Add(year);

            // อันดับรวมย้อนหลัง
            var hist = r.history.Where(h => h.schoolRank != null && h.schoolRank.Length > s && h.schoolRank[s] > 0).OrderByDescending(h => h.year).ToList();
            if (hist.Count > 0)
            {
                var hc = Box("cv-card");
                hc.Add(Text(Loc.Get("game.rival.f.hist"), "cv-h3", "bold"));
                foreach (var h in hist)
                    hc.Add(Kv(Loc.Format("game.council.year", h.year + 1), Loc.Format("game.rival.rank", h.schoolRank[s])));
                body.Add(hc);
            }
        }

        VisualElement ScoreChip(int cat, string text)
        {
            var chip = Text(Loc.Get("game.rival.cat." + CatId[cat]) + " " + text, "rv-chip", "bold");
            chip.style.backgroundColor = Hex(CatHex[cat]);
            return chip;
        }

        void Fill(VisualElement body)
        {
            var r = RivalSchoolSystem.Ensure(_state);
            var list = RivalSchoolSystem.Standings(_state, _cat);
            int ownRank = list.FindIndex(x => x.school == 0) + 1;
            int ownScore = list.First(x => x.school == 0).score;

            // แบนเนอร์สีตามหมวด
            var banner = Box("rv-banner");
            banner.style.backgroundColor = Hex(CatHex[_cat]);
            banner.Add(EmojiGlyph(CatEmoji[_cat], "rv-banner-emoji"));
            var bc = Box("rv-mid");
            bc.Add(Text(Loc.Format("game.rival.table", Loc.Get("game.rival.cat." + CatId[_cat])), "rv-banner-txt", "bold"));
            bc.Add(RivalSchoolSystem.AnyPlayed(_state, _cat)
                ? Text(Loc.Format("game.rival.your_line", ownRank, ownScore), "rv-banner-sub")
                : Text(Loc.Get("game.rival.none"), "rv-banner-sub"));
            banner.Add(bc);
            body.Add(banner);

            if (RivalSchoolSystem.AnyPlayed(_state, _cat))
            {
                int max = Math.Max(1, list.Max(l => l.score));
                for (int i = 0; i < list.Count; i++)
                {
                    var (school, score) = list[i];
                    var row = Box("rv-row");
                    row.EnableInClassList("mine", school == 0);
                    var badge = Box("rv-badge");
                    badge.style.backgroundColor = Hex(i < 3 ? MedalHex[i] : "#CBD5E1");
                    badge.Add(Text((i + 1).ToString(), "rv-badge-txt", "bold"));
                    row.Add(badge);

                    var mid = Box("rv-mid");
                    mid.Add(Text(RivalSchoolSystem.SchoolName(_state, school), "rv-name", school == 0 ? "bold" : "medium"));
                    if (_cat == 3)
                    {
                        var chips = Box("rv-chips");
                        for (int c = 0; c < 3; c++)
                            chips.Add(ScoreChip(c, r.played[c] ? r.score[c * 10 + school].ToString() : "-"));
                        mid.Add(chips);
                    }
                    else
                    {
                        var bar = Box("rv-bar");
                        var fill = Box("rv-barfill");
                        fill.style.backgroundColor = Hex(school == 0 ? SchoolHex[0] : CatHex[_cat]);
                        fill.style.width = Length.Percent(Mathf.Max(4f, score * 100f / max));
                        bar.Add(fill);
                        mid.Add(bar);
                    }
                    row.Add(mid);

                    var num = Box("rv-numcol");
                    num.Add(Text(score.ToString(), "rv-total", "bold"));
                    num.Add(Text(Loc.Get("game.rival.pts_unit"), "rv-unit"));
                    row.Add(num);
                    int tapSchool = school;
                    Tap(row, () => { _school = tapSchool; Refresh(); }, SfxId.Select);
                    body.Add(row);
                }
            }

            var hist = RivalSchoolSystem.Ensure(_state).history;
            if (hist.Count > 0)
            {
                body.Add(Text(Loc.Get("game.rival.history"), "cv-h3", "bold"));
                foreach (var h in hist.OrderByDescending(v => v.year))
                {
                    var card = Box("cv-card");
                    card.Add(Text(Loc.Format("game.council.year", h.year + 1) + "  " + Loc.Format("game.rival.overall_line", h.rank[3]), "cv-name", "bold"));
                    card.Add(Text(
                        Loc.Get("game.rival.cat.sports") + " " + h.rank[0] + "   " +
                        Loc.Get("game.rival.cat.academic") + " " + h.rank[1] + "   " +
                        Loc.Get("game.rival.cat.music") + " " + h.rank[2], "cv-sub"));
                    card.Add(Text(Loc.Format("game.rival.top", RivalSchoolSystem.SchoolName(_state, h.winner[3])), "cv-sub"));
                    body.Add(card);
                }
            }
        }
    }
}
