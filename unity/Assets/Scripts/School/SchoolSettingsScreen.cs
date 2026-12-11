using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.School
{
    /// <summary>A scrollable notebook checkpoint line with a fixed selection ring and choice tray.</summary>
    public sealed class SchoolSettingsScreen
    {
        readonly CharacterData _character;
        readonly Action _onBack;
        readonly Action<SchoolSettings> _onDone;
        readonly System.Random _rng = new System.Random();
        readonly HashSet<string> _confirmed = new HashSet<string>();
        readonly List<VisualElement> _rows = new List<VisualElement>();
        readonly List<Label> _values = new List<Label>();
        readonly List<VisualElement> _dots = new List<VisualElement>();
        readonly List<VisualElement> _cards = new List<VisualElement>();
        ScrollView _timeline, _choices;
        VisualElement _stage, _topSpace, _bottomSpace, _next, _diceMenu;
        Label _nextLabel, _progress, _context;
        IVisualElementScheduledItem _scrollTween;
        int _current;
        int _furthest;
        bool _moving, _finished, _reachedEnd;

        public VisualElement Root { get; }
        public SchoolSettings Settings { get; } = new SchoolSettings();
        public int CurrentIndex => _current;
        public bool AtEnd => _current == SchoolSettingsCatalog.Points.Length;

        static string S(string key) => Loc.Get("school." + key);
        static string PointName(string id) => S("point." + id);
        static string OptionName(string id, string value) => id == "name" ? value : S("option." + id + "." + value);
        SchoolSettingsCatalog.Point Current => AtEnd ? null : SchoolSettingsCatalog.Points[_current];

        public SchoolSettingsScreen(VisualElement host, CharacterData character, Action onBack, Action<SchoolSettings> onDone)
        {
            _character = character;
            _onBack = onBack;
            _onDone = onDone;
            Root = Box("school-screen");
            Root.name = "school-settings";
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/CharacterCreation"));
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/SchoolSettings"));
            host.Add(Root);
            Build();
            Loc.Changed += Build;
            Root.RegisterCallback<DetachFromPanelEvent>(_ => { Loc.Changed -= Build; _scrollTween?.Pause(); });
            Root.RegisterCallback<GeometryChangedEvent>(_ => SafeArea());
            Root.style.opacity = 0;
            Tween.Run(Root, 0.6f, Ease, t =>
            {
                Root.style.opacity = t;
                _stage.style.opacity = t;
                Root.style.translate = new Translate(0, 32 * (1 - t));
            });
        }

        static float Ease(float t) => 1 - Mathf.Pow(1 - t, 3);

        static VisualElement Button(string text, string name, Action action, params string[] classes)
        {
            var button = Box(classes);
            button.name = name;
            button.tooltip = text;
            button.Add(Text(text, "school-button-label", "bold"));
            Tap(button, action, SfxId.None);
            button.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.Space) return;
                action();
                e.StopPropagation();
            });
            return button;
        }

        void Build()
        {
            _scrollTween?.Pause();
            _moving = false;
            Root.Clear();
            var paper = new NotebookBackground();
            paper.AddToClassList("school-paper");
            Root.Add(paper); // StartDrawing is intentionally never called: no animated doodles.

            var header = Box("school-header");
            var back = Button("", "school-back", Back, "school-icon-button");
            back.tooltip = S("back");
            back.Clear();
            back.Add(Icon(LineIconKind.ChevronLeft, "cc-icon"));
            header.Add(back);
            header.Add(Text(S("title"), "school-title", "bold"));
            _progress = Text("", "school-progress");
            header.Add(_progress);
            Root.Add(header);

            var tools = Box("school-tools");
            tools.Add(Button(S("defaults"), "school-defaults", UseDefaults, "school-secondary"));
            var dice = Button(S("random"), "school-dice", ToggleDice, "school-secondary", "school-dice-button");
            dice.Insert(0, Icon(LineIconKind.Dice, "school-small-icon"));
            tools.Add(dice);
            Root.Add(tools);

            _stage = Box("school-stage");
            _timeline = Scroll("school-timeline");
            _timeline.name = "school-timeline";
            // Enforce the same boundary for wheel, touch inertia, keyboard and ScrollGestures.
            _timeline.verticalScroller.valueChanged += _ => ClampTimeline();
            _topSpace = Box("school-timeline-space");
            _bottomSpace = Box("school-timeline-space");
            _timeline.Add(_topSpace);
            _rows.Clear(); _values.Clear(); _dots.Clear();
            for (int i = 0; i <= SchoolSettingsCatalog.Points.Length; i++) BuildRow(i);
            _timeline.Add(_bottomSpace);
            _stage.Add(_timeline);
            var ring = Box("school-selection-ring");
            ring.pickingMode = PickingMode.Ignore;
            _stage.Add(ring);
            _stage.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float pad = Mathf.Max(0, _stage.resolvedStyle.height / 2 - 48);
                _topSpace.style.height = pad;
                _bottomSpace.style.height = pad;
                _timeline.schedule.Execute(() => Align(false));
            });
            Root.Add(_stage);

            _choices = Scroll("school-choices");
            _choices.name = "school-choices";
            Root.Add(_choices);
            var footer = Box("school-footer");
            _next = Button("", "school-next", Advance, "school-primary");
            _nextLabel = _next.Q<Label>();
            footer.Add(_next);
            Root.Add(footer);
            RefreshRows();
            BuildChoices();
            SafeArea();
        }

        static ScrollView Scroll(string style)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList(style);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            return scroll;
        }

        void BuildRow(int index)
        {
            var row = Box("school-checkpoint");
            row.name = "school-checkpoint-" + index;
            var line = Box("school-line");
            row.Add(line);
            var dot = Box("school-dot");
            var label = Box("school-checkpoint-label");
            bool end = index == SchoolSettingsCatalog.Points.Length;
            var point = end ? null : SchoolSettingsCatalog.Points[index];
            if (point != null && (index == 0 || SchoolSettingsCatalog.Points[index - 1].Group != point.Group))
                label.Add(Text(S("group." + point.Group), "school-group"));
            label.Add(Text(end ? S("ready") : PointName(point.Id), "school-point-name"));
            var value = Text("", "school-point-value", "bold");
            label.Add(value);
            row.Add(dot);
            row.Add(label);
            if (point != null && point.Locked)
            {
                row.AddToClassList("locked");
                label.Add(Text(S("locked." + point.Id), "school-lock-reason"));
            }
            else
            {
                Tap(row, () =>
                {
                    if (_moving || end && !_reachedEnd || !end && !_confirmed.Contains(point.Id) && index != _current) return;
                    GoTo(index);
                });
                row.RegisterCallback<KeyDownEvent>(e =>
                {
                    if (e.keyCode == KeyCode.Return && (end ? _reachedEnd : _confirmed.Contains(point.Id))) GoTo(index);
                });
            }
            _rows.Add(row); _values.Add(value); _dots.Add(dot);
            _timeline.Add(row);
        }

        void RefreshRows()
        {
            int count = 0;
            for (int i = 0; i < SchoolSettingsCatalog.Points.Length; i++)
            {
                var point = SchoolSettingsCatalog.Points[i];
                bool done = _confirmed.Contains(point.Id);
                if (done) count++;
                _rows[i].EnableInClassList("done", done || point.Locked && i < _current);
                _rows[i].EnableInClassList("current", i == _current);
                _values[i].text = point.Id == "extra" ? S("not_open") :
                    Settings.Has(point.Id) ? OptionName(point.Id, Settings.Get(point.Id)) : S("unchosen");
                _dots[i].Clear();
                if (point.Locked) _dots[i].Add(new CheckpointLock());
                else if (done) _dots[i].Add(Icon(LineIconKind.Check, "school-dot-icon"));
            }
            _values[_values.Count - 1].text = S("ready_value");
            _progress.text = Loc.Format("school.progress", count, SchoolSettingsCatalog.Points.Count(p => !p.Locked));
        }

        void BuildChoices()
        {
            _choices.Clear();
            _choices.scrollOffset = Vector2.zero;
            _cards.Clear();
            _context = null;
            if (AtEnd)
            {
                _choices.Add(Text(S("ready"), "school-tray-title", "bold"));
                _choices.Add(WelcomeCard.Build(_character, SchoolProfile.Build(Settings, _character.province)));
            }
            else
            {
                _choices.Add(Text(PointName(Current.Id), "school-tray-title", "bold"));
                if (Current.Id == "name")
                {
                    _choices.Add(Text(S("name_hint"), "school-choice-copy"));
                    var field = Field(Settings.schoolName, S("name_placeholder"), value => Select(value));
                    field.name = "school-name";
                    field.maxLength = 50;
                    field.AddToClassList("school-name-input");
                    _choices.Add(field);
                    _choices.Add(Button(S("random_name"), "school-random-name", () => Randomize(false), "school-secondary"));
                    _choices.Add(Text(Loc.Format("school.name_default", SchoolSettings.DefaultName), "school-choice-copy"));
                }
                else
                {
                    foreach (var option in Current.Options)
                    {
                        string id = option.Id;
                        var card = Button("", "school-option-" + id, () => Select(id), "school-choice");
                        card.Clear();
                        var top = Box("school-choice-top");
                        top.Add(Box("school-radio"));
                        top.Add(Text(OptionName(Current.Id, id), "school-choice-title", "bold"));
                        if (id == Current.Default) top.Add(Text(S("default_badge"), "school-default-badge"));
                        card.tooltip = OptionName(Current.Id, id);
                        card.Add(top);
                        card.Add(Text(S("benefit") + S("effect." + Current.Id + "." + id + ".good"), "school-choice-copy"));
                        card.Add(Text(S("cost") + S("effect." + Current.Id + "." + id + ".bad"), "school-choice-copy"));
                        _cards.Add(card);
                        _choices.Add(card);
                    }
                    _context = Text("", "school-context");
                    _choices.Add(_context);
                }
            }
            RefreshSelection();
        }

        public void Select(string value)
        {
            if (_moving || AtEnd || Current.Locked) return;
            if (Current.Id != "name" && !Current.Valid(value)) return;
            Settings.Set(Current.Id, value);
            RefreshRows();
            RefreshSelection();
        }

        void RefreshSelection()
        {
            if (!AtEnd)
            {
                for (int i = 0; i < _cards.Count; i++)
                    _cards[i].EnableInClassList("selected", Settings.Get(Current.Id) == Current.Options[i].Id);
                if (_context != null)
                {
                    string message = "";
                    if (Current.Id == "location" && Settings.Has("location"))
                    {
                        string province = SchoolProfile.Build(Settings, _character.province).Province;
                        message = province == "" ? S("province_unspecified") : Loc.Format("school.province", T("cc.prov." + province));
                    }
                    if (Current.Id == "affiliation" && Settings.affiliation == "private" && CreationRules.Wealth(_character) <= 2)
                        message = S("context.private");
                    _context.text = message;
                    _context.style.display = message.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                }
            }
            _nextLabel.text = AtEnd ? S("start") : S("next");
            _next.SetEnabled(!_moving && (AtEnd ? Settings.Complete : Current.Valid(Settings.Get(Current.Id))));
        }

        public void Advance()
        {
            if (_moving || _finished) return;
            if (AtEnd)
            {
                if (!Settings.Complete) return;
                _finished = true;
                _onDone(Settings.Normalized());
                return;
            }
            if (!Current.Valid(Settings.Get(Current.Id))) return;
            SfxPlayer.Play(SfxId.PageFlip);
            _confirmed.Add(Current.Id);
            int next = _reachedEnd ? SchoolSettingsCatalog.Points.Length : _current + 1;
            while (next < SchoolSettingsCatalog.Points.Length && SchoolSettingsCatalog.Points[next].Locked) next++;
            GoTo(next);
        }

        public void UseDefaults()
        {
            if (_moving) return;
            SfxPlayer.Play(SfxId.PageFlip);
            Settings.FillDefaults();
            ConfirmAll();
            GoTo(SchoolSettingsCatalog.Points.Length, 1.4f);
        }

        void ConfirmAll()
        {
            foreach (var point in SchoolSettingsCatalog.Points)
                if (!point.Locked) _confirmed.Add(point.Id);
        }

        void Randomize(bool all)
        {
            if (_moving || !all && AtEnd) return;
            SfxPlayer.Play(SfxId.PageShuffle);
            foreach (var point in SchoolSettingsCatalog.Points)
            {
                if (point.Locked || !all && point.Id != Current.Id) continue;
                Settings.Set(point.Id, point.Id == "name" ? SchoolSettingsCatalog.RandomNames[_rng.Next(SchoolSettingsCatalog.RandomNames.Length)] :
                    point.Options[_rng.Next(point.Options.Length)].Id);
            }
            if (all) { ConfirmAll(); GoTo(SchoolSettingsCatalog.Points.Length, 1.4f); }
            else { RefreshRows(); BuildChoices(); }
        }

        void ToggleDice()
        {
            if (_moving) return;
            if (_diceMenu != null && _diceMenu.parent != null) { SfxPlayer.Play(SfxId.SheetClose); _diceMenu.RemoveFromHierarchy(); return; }
            SfxPlayer.Play(SfxId.SheetOpen);
            var overlay = Box("school-menu-overlay");
            overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == overlay) { SfxPlayer.Play(SfxId.SheetClose); overlay.RemoveFromHierarchy(); } });
            var menu = Box("school-dice-menu");
            menu.Add(Button(S("random_all"), "school-random-all", () => { overlay.RemoveFromHierarchy(); Randomize(true); }, "school-menu-item"));
            var current = Button(S("random_current"), "school-random-current", () => { overlay.RemoveFromHierarchy(); Randomize(false); }, "school-menu-item");
            current.SetEnabled(!AtEnd);
            menu.Add(current);
            overlay.Add(menu);
            Root.Add(overlay);
            _diceMenu = overlay;
        }

        void GoTo(int index, float seconds = 0.45f)
        {
            if (index < 0 || index > SchoolSettingsCatalog.Points.Length) return;
            _current = index;
            _furthest = Math.Max(_furthest, index);
            if (AtEnd) _reachedEnd = true;
            RefreshRows();
            BuildChoices();
            Align(true, seconds);
        }

        void Align(bool animate, float seconds = 0.45f)
        {
            _scrollTween?.Pause();
            float target = _rows[_current].layout.center.y - _timeline.contentViewport.layout.height / 2;
            if (float.IsNaN(target)) return;
            target = Mathf.Max(0, target);
            if (!animate) { _timeline.scrollOffset = new Vector2(0, target); _moving = false; RefreshSelection(); return; }
            float start = _timeline.scrollOffset.y;
            _moving = true;
            RefreshSelection();
            _scrollTween = Tween.Run(Root, seconds, Ease, t => _timeline.scrollOffset = new Vector2(0, Mathf.Lerp(start, target, t)), () =>
            {
                _moving = false;
                RefreshSelection();
            });
        }

        void ClampTimeline()
        {
            if (_rows.Count <= _furthest || _timeline.contentViewport.layout.height <= 0) return;
            float limit = _rows[_furthest].layout.center.y - _timeline.contentViewport.layout.height / 2;
            if (float.IsNaN(limit)) return;
            limit = Mathf.Max(0, limit);
            if (_timeline.scrollOffset.y > limit)
                _timeline.scrollOffset = new Vector2(0, limit);
        }

        void Back()
        {
            _scrollTween?.Pause();
            _moving = false;
            Root.style.display = DisplayStyle.None;
            _onBack();
        }

        public void Show()
        {
            Root.style.display = DisplayStyle.Flex;
            BuildChoices();
            Root.schedule.Execute(() => Align(false));
        }

        void SafeArea()
        {
            if (Screen.width <= 0 || Root.panel == null) return;
            float scale = Root.panel.visualTree.layout.width / Screen.width;
            Root.style.paddingTop = Mathf.Max(12, (Screen.height - Screen.safeArea.yMax) * scale);
            Root.style.paddingBottom = Mathf.Max(8, Screen.safeArea.yMin * scale);
        }

        sealed class CheckpointLock : VisualElement
        {
            public CheckpointLock()
            {
                AddToClassList("school-lock-icon");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += ctx =>
                {
                    var p = ctx.painter2D;
                    p.strokeColor = resolvedStyle.color; p.lineWidth = 1.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(3, 7)); p.LineTo(new Vector2(11, 7));
                    p.LineTo(new Vector2(11, 13)); p.LineTo(new Vector2(3, 13)); p.ClosePath();
                    p.MoveTo(new Vector2(5, 7)); p.LineTo(new Vector2(5, 4));
                    p.BezierCurveTo(new Vector2(5, 1), new Vector2(9, 1), new Vector2(9, 4));
                    p.LineTo(new Vector2(9, 7)); p.Stroke();
                };
            }
        }
    }
}
