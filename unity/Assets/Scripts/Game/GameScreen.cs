using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าเกมหลักแบบเรียบง่ายตามจอ R13-Main (แท็บฉัน): การ์ดวันนี้ · เรื่องราว · ปุ่ม "ต่อไป" · แถบแท็บ 5 แท็บ
    /// แท็บอื่นยังเป็นหน้าว่าง · เดินวันแล้วเซฟอัตโนมัติทุกเทิร์น
    /// </summary>
    public sealed class GameScreen
    {
        const int WarnBelow = 35;   // ค่าต่ำกว่านี้ใช้สีส้มเตือน (#201)

        static readonly (string id, LineIconKind icon)[] Tabs =
        {
            ("phone", LineIconKind.Phone),
            ("me", LineIconKind.User),
            ("people", LineIconKind.Users),
            ("school", LineIconKind.School),
            ("calendar", LineIconKind.Calendar),
        };

        readonly GameState _state;
        readonly Action _onExit;
        readonly List<VisualElement> _pageList = new List<VisualElement>();
        readonly List<VisualElement> _tabList = new List<VisualElement>();
        string _tab = "me";
        ScrollView _feed;
        VisualElement _gear;
        bool _busy, _animateToday, _closed;

        public VisualElement Root { get; }
        public GameState State => _state;

        public GameScreen(VisualElement host, GameState state, Action onExit)
        {
            _state = state;
            _onExit = onExit;
            Root = Box("gm-screen");
            Root.name = "game-screen";
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/CharacterCreation"));
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Game"));
            host.Add(Root);
            Build();
            Loc.Changed += Build;
            Root.RegisterCallback<DetachFromPanelEvent>(_ => Loc.Changed -= Build);
            Root.RegisterCallback<GeometryChangedEvent>(_ => SafeArea());
            Tween.Run(Root, 0.35f, t => 1 - (1 - t) * (1 - t), t =>
            {
                Root.style.opacity = t;
                Root.style.translate = new Translate(0, 16 * (1 - t));
            });
        }

        void Build()
        {
            Root.Clear();
            _pageList.Clear();
            _tabList.Clear();
            var pages = Box("gm-pages");
            foreach (var (id, _) in Tabs)
            {
                var page = id == "me" ? BuildMe() : Placeholder(id);
                page.name = "gm-page-" + id;
                page.EnableInClassList("hidden", id != _tab);
                _pageList.Add(page);
                pages.Add(page);
            }
            Root.Add(pages);
            Root.Add(BuildTabs());
            SafeArea();
        }

        // ================= แท็บฉัน =================

        VisualElement BuildMe()
        {
            var page = Box("gm-page");
            page.Add(BuildCard());

            _feed = new ScrollView(ScrollViewMode.Vertical);
            _feed.AddToClassList("gm-feed");
            _feed.name = "gm-feed";
            _feed.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _feed.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(_feed);
            FillFeed();
            page.Add(_feed);

            var next = Box("gm-next");
            next.name = "gm-next";
            next.Add(Text(Loc.Get("game.next"), "gm-next-label", "bold"));
            Tap(next, Advance);
            page.Add(next);
            return page;
        }

        /// <summary>การ์ดวันนี้ (#204 #205 #211 #212) · ยังไม่มีปุ่มข่าว เพราะยังไม่มีฉากเปลี่ยนวัน</summary>
        VisualElement BuildCard()
        {
            var c = _state.character;
            var p = _state.player;
            var card = Box("gm-card");
            card.name = "gm-today";

            var top = Box("gm-card-top");
            var ring = Box("gm-avatar-ring");
            var avatar = Box("gm-avatar");
            var chibi = new ChibiView { HeadOnly = true };
            chibi.AddToClassList("gm-avatar-chibi");
            chibi.Data = c;
            avatar.Add(chibi);
            ring.Add(avatar);
            top.Add(ring);

            var who = Box("gm-who");
            string name = c.FullName.Length > 0 ? c.FullName : GameText.Nick(_state.Me);
            who.Add(Text(name, "gm-name", "bold"));
            who.Add(Text(Loc.Format("game.status.student", GameText.RoomLabel(_state.MyRoom)), "gm-status"));
            top.Add(who);

            var purse = Box("gm-purse");
            var money = Box("gm-purse-row");
            money.Add(Icon(LineIconKind.Coin, "gm-money-icon"));
            money.Add(Text(GameText.Number(p.money), "gm-money", "bold"));
            money.Add(Text(Loc.Get("game.baht"), "gm-unit"));
            purse.Add(money);
            var energy = Box("gm-purse-row", "energy");
            energy.Add(Icon(LineIconKind.Bolt, "gm-energy-icon"));
            energy.Add(Text(p.energy.ToString(), "gm-energy", "bold"));
            energy.Add(Text(Loc.Format("game.energy_max", p.energyMax), "gm-unit"));
            purse.Add(energy);
            top.Add(purse);
            card.Add(top);

            card.Add(Box("gm-rule"));
            var dayRow = Box("gm-day-row");
            var day = Box("gm-day");
            day.Add(Text(GameText.DayTitle(_state.clock.week, _state.clock.day), "gm-day-title", "bold"));
            string countdown = GameText.Countdown(_state.clock);
            if (countdown.Length > 0) day.Add(Text(countdown, "gm-countdown"));
            dayRow.Add(day);
            _gear = Box("gm-round-button");
            _gear.name = "gm-settings";
            _gear.tooltip = Loc.Get("game.menu.settings");
            _gear.Add(Icon(LineIconKind.Gear, "gm-round-icon"));
            Tap(_gear, OpenMenu);
            dayRow.Add(_gear);
            card.Add(dayRow);

            card.Add(Box("gm-rule"));
            var stats = Box("gm-stats");
            stats.Add(Stat("study", LineIconKind.Book, p.study));
            stats.Add(Stat("happiness", LineIconKind.Smile, p.happiness));
            stats.Add(Stat("popularity", LineIconKind.Star, TurnEngine.Popularity(_state)));
            stats.Add(Stat("health", LineIconKind.Heart, p.health));
            card.Add(stats);
            return card;
        }

        static VisualElement Stat(string id, LineIconKind icon, int value)
        {
            var item = Box("gm-stat", id);
            item.EnableInClassList("warn", value < WarnBelow);
            var ring = new StatRing { Value = value };
            ring.Add(Icon(icon, "gm-stat-icon"));
            item.Add(ring);
            var text = Box("gm-stat-text");
            text.Add(Text(value.ToString(), "gm-stat-value", "bold"));
            text.Add(Text(Loc.Get("game.stat." + id), "gm-stat-label"));
            item.Add(text);
            return item;
        }

        /// <summary>เรื่องราวเรียงจากเก่าไปใหม่ คั่นด้วยชื่อวัน · วันนี้เป็นเส้นมิ้นต์ (#206) · เปิดมาเลื่อนไปท้ายสุด</summary>
        void FillFeed()
        {
            _feed.Clear();
            int lastTurn = -1, today = _state.clock.Turn;
            foreach (var entry in _state.feed)
            {
                int turn = (entry.week - 1) * 3 + entry.day;
                if (turn != lastTurn)
                {
                    _feed.Add(Divider(entry.week, entry.day, turn == today));
                    lastTurn = turn;
                }
                var row = Box("gm-entry");
                var kind = Enum.TryParse(entry.icon, out LineIconKind parsed) ? parsed : LineIconKind.Info;
                row.Add(Icon(kind, "gm-entry-icon"));
                row.Add(Text(GameText.Feed(_state, entry), "gm-entry-text"));
                if (_animateToday && turn == today)
                    Tween.Run(row, 0.4f, t => 1 - (1 - t) * (1 - t), t =>
                    {
                        row.style.opacity = t;
                        row.style.translate = new Translate(0, 10 * (1 - t));
                    });
                _feed.Add(row);
            }
            if (lastTurn != today) _feed.Add(Divider(_state.clock.week, _state.clock.day, true));
            _feed.Add(Box("gm-feed-end"));
            _feed.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => ScrollToEnd());
        }

        void ScrollToEnd()
        {
            float max = _feed.contentContainer.layout.height - _feed.contentViewport.layout.height;
            if (float.IsNaN(max)) return;
            _feed.scrollOffset = new Vector2(0, Mathf.Max(0, max));
        }

        static VisualElement Divider(int week, int day, bool today)
        {
            var row = Box("gm-divider");
            row.EnableInClassList("today", today);
            row.Add(Box("gm-divider-line"));
            row.Add(Text(today ? Loc.Get("game.today") : GameText.DayTitle(week, day), "gm-divider-label", "bold"));
            row.Add(Box("gm-divider-line"));
            return row;
        }

        // ================= เดินวัน =================

        public void Advance()
        {
            if (_busy || _closed) return;
            _busy = true;
            TurnEngine.Advance(_state);
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
            _animateToday = true;
            Build();
            _animateToday = false;
            Root.schedule.Execute(() => _busy = false).StartingIn(350);
        }

        // ================= ตั้งค่าและออก =================

        /// <summary>💡 การ์ดตั้งค่าเต็ม (#236) ยังไม่ได้สร้าง ตอนนี้เมนูลอยมีแค่กลับหน้าเปิดเกม</summary>
        void OpenMenu()
        {
            FloatMenu.Open(Root, _gear, new List<(string, string, bool, Action)>
            {
                (Loc.Get("game.menu.exit"), Loc.Get("game.menu.exit_sub"), false, Exit),
            });
        }

        /// <summary>กลับหน้าเปิดเกม (เซฟไว้แล้วทุกเทิร์น) · ใช้กับปุ่ม Esc และปุ่มย้อนกลับของ Android ด้วย</summary>
        public void Exit()
        {
            if (_closed) return;
            _closed = true;
            Root.RemoveFromHierarchy();
            _onExit();
        }

        // ================= แถบแท็บ =================

        VisualElement BuildTabs()
        {
            var bar = Box("gm-tabs");
            foreach (var (id, icon) in Tabs)
            {
                var tab = Box("gm-tab");
                tab.name = "gm-tab-" + id;
                tab.EnableInClassList("selected", id == _tab);
                var tabIcon = Icon(icon, "gm-tab-icon");
                tabIcon.emphasized = id == _tab;
                tab.Add(tabIcon);
                tab.Add(Text(Loc.Get("game.tab." + id), "gm-tab-label"));
                Tap(tab, () => SelectTab(id));
                _tabList.Add(tab);
                bar.Add(tab);
            }
            return bar;
        }

        public void SelectTab(string id)
        {
            _tab = id;
            for (int i = 0; i < Tabs.Length; i++)
            {
                _pageList[i].EnableInClassList("hidden", Tabs[i].id != id);
                _tabList[i].EnableInClassList("selected", Tabs[i].id == id);
                _tabList[i].Q<LineIcon>().emphasized = Tabs[i].id == id;
            }
        }

        static VisualElement Placeholder(string id)
        {
            var page = Box("gm-page", "gm-placeholder");
            page.Add(Text(Loc.Get("game.tab." + id), "gm-placeholder-title", "bold"));
            page.Add(Text(Loc.Get("game.placeholder"), "gm-placeholder-copy"));
            return page;
        }

        void SafeArea()
        {
            if (Screen.width <= 0 || Root.panel == null) return;
            float scale = Root.panel.visualTree.layout.width / Screen.width;
            Root.style.paddingTop = Mathf.Max(12, (Screen.height - Screen.safeArea.yMax) * scale);
            Root.style.paddingBottom = Mathf.Max(8, Screen.safeArea.yMin * scale);
        }

        /// <summary>วงแหวนค่าสถานะ: color = ส่วนที่เต็ม · border-color = ราง (กำหนดใน Game.uss)</summary>
        sealed class StatRing : VisualElement
        {
            const float Width = 4f;
            float _value;

            public float Value
            {
                get => _value;
                set { _value = value; MarkDirtyRepaint(); }
            }

            public StatRing()
            {
                AddToClassList("gm-stat-ring");
                generateVisualContent += Draw;
                RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
            }

            void Draw(MeshGenerationContext ctx)
            {
                var rect = contentRect;
                float size = Mathf.Min(rect.width, rect.height);
                if (size <= 0f) return;
                float radius = size / 2f - Width / 2f;
                var p = ctx.painter2D;
                p.lineWidth = Width;
                p.lineCap = LineCap.Round;
                p.strokeColor = resolvedStyle.borderTopColor;
                p.BeginPath();
                p.Arc(rect.center, radius, 0f, 360f);
                p.Stroke();
                float v = Mathf.Clamp01(_value / 100f);
                if (v <= 0f) return;
                p.strokeColor = resolvedStyle.color;
                p.BeginPath();
                p.Arc(rect.center, radius, -90f, -90f + 360f * v);
                p.Stroke();
            }
        }
    }
}
