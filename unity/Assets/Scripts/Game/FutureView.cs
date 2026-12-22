using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>หน้าเส้นทางอนาคต (เข้าจากแท็บชีวิต): อาชีพในฝัน · พอร์ตโฟลิโอ · แผนที่ TCAS 4 รอบ · เคล็ดลับเพิ่มพอร์ต</summary>
    public sealed class FutureView
    {
        readonly GameState _state;
        readonly Action _onBack;
        readonly VisualElement _page;
        bool _picking;

        static readonly string[] PartHex = { "#2563EB", "#DB2777", "#16A34A", "#F59E0B", "#8B5CF6" };

        public FutureView(GameState state, Action onBack)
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

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : new Color(0.58f, 0.64f, 0.72f);

        static VisualElement Chip(string text, string tone = null)
        {
            var c = Text(text, "cv-chip", "medium");
            if (tone != null) c.AddToClassList(tone);
            return c;
        }

        void Refresh()
        {
            var f = FutureSystem.Ensure(_state);
            _page.Clear();
            var top = Box("cv-top");
            var back = Box("cv-back");
            back.Add(Icon(LineIconKind.ChevronLeft, "cv-back-icon"));
            Tap(back, () => { if (_picking) { _picking = false; Refresh(); } else _onBack?.Invoke(); });
            top.Add(back);
            top.Add(Text(Loc.Get("game.fut.title"), "cv-top-title", "bold"));
            _page.Add(top);

            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("cv-scroll");
            sc.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(sc);
            _page.Add(sc);

            if (_picking) { BuildPicker(sc); sc.Add(Box("st-end")); return; }

            // ความฝัน
            var career = f.dream.Length > 0 ? FutureSystem.FindCareer(f.dream) : null;
            var banner = Box("rv-banner");
            banner.style.backgroundColor = Hex("#7C3AED");
            banner.Add(EmojiGlyph(career?.Emoji ?? "🎯", "rv-banner-emoji"));
            var bc = Box("rv-mid");
            bc.Add(Text(career != null ? Loc.Get("game.fut.career." + career.Id + ".name") : Loc.Get("game.fut.tile_none"), "rv-banner-txt", "bold"));
            bc.Add(Text(career != null ? Loc.Get("game.fut.career." + career.Id + ".fac") : Loc.Get("game.fut.stage.dream.intro"), "rv-banner-sub"));
            banner.Add(bc);
            sc.Add(banner);
            if (f.placed < 0)
                sc.Add(Btn(Loc.Get(career != null ? "game.fut.change" : "game.fut.pick_dream"), () => { _picking = true; Refresh(); }, "soft"));

            // พอร์ต
            var pcard = Box("cv-card");
            var parts = FutureSystem.PortfolioParts(_state);
            int total = FutureSystem.Portfolio(_state);
            var ph = Box("cv-row");
            ph.Add(Text(Loc.Get("game.fut.port"), "cv-h3", "bold"));
            ph.Add(Chip(total + "/100", "accent"));
            pcard.Add(ph);
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var line = Box("fu-bar-row");
                line.Add(Text(Loc.Get("game.fut.port." + p.Key), "fu-bar-label"));
                var bar = Box("rv-bar");
                bar.style.flexGrow = 1;
                var fill = Box("rv-barfill");
                fill.style.width = Length.Percent(Mathf.Clamp(100f * p.Value / Mathf.Max(1, p.Max), 3, 100));
                fill.style.backgroundColor = Hex(PartHex[i % PartHex.Length]);
                bar.Add(fill);
                line.Add(bar);
                line.Add(Text(p.Value + "/" + p.Max, "fu-bar-num", "bold"));
                pcard.Add(line);
            }
            pcard.Add(Text(Loc.Format("game.fut.gpax_line", FutureSystem.GpaxScore(_state)), "cv-sub"));
            sc.Add(pcard);

            // แผนที่ TCAS
            var road = Box("cv-card");
            road.Add(Text(Loc.Get("game.fut.tcas"), "cv-h3", "bold"));
            for (int r = 0; r < 4; r++)
            {
                var row = Box("fu-road");
                var dot = Box("fu-road-dot");
                dot.Add(Text((r + 1).ToString(), "fu-tier-txt", "bold"));
                string status = RoundStatus(f, r, out string tone);
                if (tone.Length > 0) dot.AddToClassList(tone);
                row.Add(dot);
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.round." + (r + 1)), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.round." + (r + 1) + ".desc"), "fu-career-desc"));
                row.Add(col);
                row.Add(Chip(status, tone == "good" ? "good" : tone == "bad" ? "warn" : null));
                road.Add(row);
            }
            if (f.exam >= 0) road.Add(Text(Loc.Format("game.fut.you.exam", f.exam), "cv-sub"));
            if (f.placed >= 0) road.Add(Chip(Loc.Format("game.fut.placed_line", Loc.Get("game.fut.uni." + f.placed)), "good"));
            else if (f.path.Length > 0) road.Add(Chip(Loc.Get("game.fut.path." + f.path), "accent"));
            sc.Add(road);

            var next = FutureSystem.NextStage(_state);
            if (next != null)
            {
                int weeks = Mathf.Max(0, FutureSystem.AbsWeek(next) - _state.clock.week);
                var nx = Box("cv-card");
                nx.Add(Text(Loc.Get("game.fut.next"), "cv-k"));
                nx.Add(Text(Loc.Get("game.fut.stage." + next.Id), "cv-name", "bold"));
                nx.Add(Text(weeks <= 0 ? Loc.Get("game.cal.today") : Loc.Format("game.cal.in_weeks", weeks), "cv-sub"));
                sc.Add(nx);
            }

            // เคล็ดลับ
            var tips = Box("cv-card");
            tips.Add(Text(Loc.Get("game.fut.tips"), "cv-h3", "bold"));
            for (int i = 1; i <= 4; i++) tips.Add(Text("• " + Loc.Get("game.fut.tip." + i), "cv-sub"));
            sc.Add(tips);
            sc.Add(Box("st-end"));
        }

        string RoundStatus(FutureState f, int r, out string tone)
        {
            tone = "";
            switch (f.result[r])
            {
                case 1: tone = "good"; return Loc.Get("game.fut.status.passed");
                case 2: tone = "bad"; return Loc.Get("game.fut.status.failed");
                case 3: tone = "good"; return Loc.Get("game.fut.status.confirmed");
                case 4: return Loc.Get("game.fut.status.declined");
            }
            bool applied = r == 2 ? f.pick3[0] >= 0 : f.pick[r] >= 0;
            return applied ? Loc.Get("game.fut.status.applied") : Loc.Get("game.fut.status.none");
        }

        VisualElement Btn(string label, Action action, string tone = null)
        {
            var b = Box("cv-btn");
            if (tone != null) b.AddToClassList(tone);
            b.Add(Text(label, "cv-btn-txt", "bold"));
            Tap(b, action, SfxId.Select);
            return b;
        }

        void BuildPicker(ScrollView sc)
        {
            var f = _state.future;
            sc.Add(Text(Loc.Get("game.fut.stage.dream.intro"), "cv-sub"));
            foreach (var c in FutureSystem.Careers)
            {
                string id = c.Id;
                var row = Box("fu-career");
                row.EnableInClassList("sel", f.dream == id);
                row.Add(EmojiGlyph(c.Emoji, "fu-career-emoji"));
                var col = Box("fu-mid");
                col.Add(Text(Loc.Get("game.fut.career." + id + ".name"), "fu-career-name", "bold"));
                col.Add(Text(Loc.Get("game.fut.career." + id + ".desc"), "fu-career-desc"));
                row.Add(col);
                Tap(row, () => { FutureSystem.SetDream(_state, id); _picking = false; Refresh(); }, SfxId.Select);
                sc.Add(row);
            }
        }
    }
}
