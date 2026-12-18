using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    sealed class YearbookView
    {
        readonly VisualElement _host;
        readonly GameState _state;
        readonly Sheet _book;
        Student _student;
        List<YearbookSystem.Photo> _photos;
        List<YearbookMemory> _memories;
        int _left, _right, _grade;
        string _tab = "photos";

        public static void Open(VisualElement host, GameState state, Student student) =>
            new YearbookView(host, state, student);

        public static VisualElement Entry(VisualElement host, GameState state, Student student)
        {
            var row = Box("yb-entry");
            row.Add(Icon(LineIconKind.Book, "yb-icon"));
            row.Add(Text(T("game.yearbook.title"), "yb-name", "bold"));
            row.Add(Icon(LineIconKind.ChevronRight, "yb-icon"));
            Tap(row, () => Open(host, state, student));
            return row;
        }

        YearbookView(VisualElement host, GameState state, Student student)
        {
            _host = host;
            _state = state;
            _book = new Sheet(host, T("game.yearbook.title"));
            _book.Root.name = "yearbook";
            Select(student);
        }

        static string Grade(int grade) => F("game.people.grade_short", grade, grade + 6);

        string Name(Student s)
        {
            string nick = GameText.Nick(s), full = GameText.FullName(s);
            string name = string.IsNullOrEmpty(nick) || nick == full ? full : nick + "  " + full;
            return s.id == _state.player.studentId ? T("game.people.role.me") + "  " + name : name;
        }

        void Select(Student student)
        {
            _student = student;
            _photos = YearbookSystem.Photos(_state, student);
            _memories = null;
            _left = _grade = 0;
            _right = _photos.Count - 1;
            _tab = "photos";
            Render();
        }

        void Render()
        {
            _book.Top.Clear();
            _book.Body.Clear();
            _book.Body.scrollOffset = Vector2.zero;
            var who = Picker(Name(_student), ChooseStudent);
            who.AddToClassList("yb-who");
            _book.Top.Add(who);
            _book.Top.Add(Segmented(new List<(string, string)>
            {
                ("photos", T("game.yearbook.photos")),
                ("compare", T("game.yearbook.compare")),
                ("memories", T("game.yearbook.memories"))
            }, _tab, id => { _tab = id; Render(); }));
            switch (_tab)
            {
                case "compare": Compare(); break;
                case "memories": Memories(); break;
                default: Gallery(); break;
            }
        }

        void ChooseStudent()
        {
            var picker = new Sheet(_host, T("game.yearbook.students"));
            void Search(string query)
            {
                picker.Body.Clear();
                picker.Body.scrollOffset = Vector2.zero;
                string term = (query ?? "").Trim();
                var matches = _state.world.students.Where(s => s != null &&
                    (term.Length == 0 || Name(s).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0))
                    .OrderByDescending(s => s.id == _state.player.studentId).ToList();
                if (matches.Count == 0) picker.Body.Add(Text(T("game.people.empty"), "yb-note"));
                Pages(picker.Body, matches, s =>
                {
                    var row = Box("yb-person");
                    row.Add(Text(Name(s), "yb-name", "medium"));
                    row.Add(Text(s.grade > GameCatalog.Grades ? T("game.yearbook.alumni") : Grade(s.grade), "yb-meta"));
                    Tap(row, () => { picker.Close(); Select(s); });
                    return row;
                });
            }
            picker.AddSearch(T("game.people.search"), Search);
            Search("");
        }

        // Only mount the visible batch, even in schools with thousands of alumni.
        static void Pages<TItem>(ScrollView body, List<TItem> items, Func<TItem, VisualElement> makeRow)
        {
            int shown = 0;
            void Append()
            {
                int end = Math.Min(shown + 24, items.Count);
                while (shown < end) body.Add(makeRow(items[shown++]));
                if (shown == items.Count) return;
                var more = Box("yb-more");
                more.Add(Text(F("game.yearbook.more", shown, items.Count), "yb-caption", "bold"));
                Tap(more, () => { more.RemoveFromHierarchy(); Append(); });
                body.Add(more);
            }
            Append();
        }

        VisualElement Card(int index, bool compare)
        {
            var photo = _photos[index];
            var c = photo.portrait;
            var card = Box("yb-card");
            card.EnableInClassList("latest", photo.latest);
            var portrait = new ChibiView { ScenePortrait = true, Animate = false, Data = c };
            portrait.AddToClassList("yb-portrait");
            portrait.pickingMode = PickingMode.Ignore;
            card.Add(portrait);
            card.Add(Text(Grade(photo.grade), "yb-caption", "bold"));
            card.Add(Text(photo.latest ? T("game.yearbook.latest") : F("game.week_label", photo.week), "yb-date"));
            card.Add(Text(F("cc.height.cm", photo.height) + "   " + F("cc.weight.kg", photo.weight), "yb-caption", "medium"));
            if (compare)
            {
                var parts = new List<string>();
                if (c.head != "hijab" && c.head != "patka") parts.Add(T("cc.hair." + c.hair));
                parts.Add(T("cc.shirt." + c.shirt));
                if (c.Outerwear != "none") parts.Add(T("cc.sweater." + c.Outerwear));
                foreach (var slot in CreationCatalog.AccessorySlots)
                {
                    string item = c.Item(slot.slot);
                    if (!string.IsNullOrEmpty(item) && item != "none")
                        parts.Add(T("cc.acc." + slot.slot + "." + item));
                }
                card.Add(Text(string.Join("\n", parts), "yb-details"));
            }
            return card;
        }

        void Gallery()
        {
            if (_photos.Count > 1) _book.Body.Add(Text(T("game.yearbook.hint"), "yb-note"));
            var grid = Box("yb-grid");
            for (int i = 0; i < _photos.Count; i++)
            {
                int index = i;
                var card = Card(i, false);
                if (_photos.Count > 1) Tap(card, () =>
                {
                    _left = index == _photos.Count - 1 ? 0 : index;
                    _right = _photos.Count - 1;
                    _tab = "compare";
                    Render();
                });
                grid.Add(card);
            }
            _book.Body.Add(grid);
        }

        void Compare()
        {
            if (_photos.Count < 2)
            {
                _book.Body.Add(Text(T("game.yearbook.single"), "yb-note"));
                return;
            }
            var grid = Box("yb-grid");
            void Side(bool left)
            {
                int index = left ? _left : _right;
                var card = Card(index, true);
                var controls = Box("yb-controls");
                foreach (int delta in new[] { -1, 1 })
                {
                    var btn = Box("yb-arrow");
                    btn.Add(Icon(delta < 0 ? LineIconKind.ChevronLeft : LineIconKind.ChevronRight, "yb-icon"));
                    Tap(btn, () =>
                    {
                        int Next(int at) => (at + delta + _photos.Count) % _photos.Count;
                        int next = Next(index);
                        if (_photos.Count == 2) (_left, _right) = (_right, _left);
                        else if (left) _left = next == _right ? Next(next) : next;
                        else _right = next == _left ? Next(next) : next;
                        Render();
                    });
                    controls.Add(btn);
                }
                card.Insert(0, controls);
                grid.Add(card);
            }
            Side(true);
            Side(false);
            _book.Body.Add(grid);
        }

        void Memories()
        {
            _memories ??= YearbookSystem.Memories(_state, _student);
            var grades = _memories.Select(m => YearbookSystem.GradeAt(_student, m.week))
                .Where(g => g > 0).Distinct().OrderBy(g => g).ToList();
            if (grades.Count > 1)
            {
                grades.Insert(0, 0);
                _book.Body.Add(ArrowRow(T("game.yearbook.year"), _grade == 0 ? T("game.people.grade_all") : Grade(_grade),
                    null, step =>
                    {
                        _grade = grades[(grades.IndexOf(_grade) + step + grades.Count) % grades.Count];
                        Render();
                    }));
            }
            bool hasClub = false;
            if (_student.id == _state.player.studentId && _state.clubs?.stories != null)
                foreach (var story in _state.clubs.stories)
                    if (!string.IsNullOrEmpty(story?.yearbookLine))
                    {
                        _book.Body.Add(Text(story.yearbookLine, "yb-details"));
                        hasClub = true;
                    }
            if (!hasClub && _memories.Count == 0) _book.Body.Add(Text(T("game.yearbook.empty"), "yb-note"));
            var entries = _grade == 0 ? _memories :
                _memories.Where(m => YearbookSystem.GradeAt(_student, m.week) == _grade).ToList();
            Pages(_book.Body, entries, memory =>
            {
                var row = Box("yb-event");
                int grade = YearbookSystem.GradeAt(_student, memory.week);
                var date = (grade > 0 ? Grade(grade) + "   " : "") + GameText.DayTitle(memory.week, memory.day);
                row.Add(Text(date, "yb-meta", "medium"));
                if (_student.id == _state.player.studentId)
                {
                    var peer = _state.world.students[memory.student];
                    row.Add(Text(Name(peer), "yb-peer", "bold"));
                    Tap(row, () => Select(peer));
                }
                row.Add(Text(memory.Describe(_state), "yb-description"));
                return row;
            });
        }
    }
}
