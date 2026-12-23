using System;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.School;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าอ่านหนังสือ (เข้าจากแท็บชีวิต): เล่มที่ผู้เล่นถืออยู่ อ่านต่อได้จากหน้านี้ และบอกวิธีหาหนังสือเพิ่ม
    /// อ่านนอกห้องสมุดได้น้อยหน้ากว่านั่งอ่านในห้องสมุด (LibraryCatalog.PagesElsewhere)
    /// </summary>
    public sealed class ReadingView
    {
        readonly GameState _state;
        readonly VisualElement _host;
        readonly Action<string> _toast;
        readonly Action _onChanged;
        readonly Action _onBack;
        readonly Action<string, string> _goToRoom;
        readonly VisualElement _page;

        public ReadingView(GameState state, VisualElement host, Action<string> toast, Action onChanged, Action onBack, Action<string, string> goToRoom)
        {
            _state = state;
            _host = host;
            _toast = toast;
            _onChanged = onChanged;
            _onBack = onBack;
            _goToRoom = goToRoom;
            _page = Box("gm-page", "cv-page");
        }

        static string LibText(string key, params object[] args) => PlaceView.LibText(key, args);

        public VisualElement Build()
        {
            Refresh();
            return _page;
        }

        void Refresh()
        {
            _page.Clear();
            var top = Box("cv-top");
            var back = Box("cv-back");
            back.Add(Icon(LineIconKind.ChevronLeft, "cv-back-icon"));
            Tap(back, () => _onBack?.Invoke());
            top.Add(back);
            top.Add(Text(LibText("life.title"), "cv-top-title", "bold"));
            _page.Add(top);
            _page.Add(PlaceView.BuildResourceBar(_state, compact: true));

            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("cv-scroll");
            sc.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(sc);
            _page.Add(sc);

            var held = LibrarySystem.HeldBooks(_state);
            if (held.Count == 0) sc.Add(Text(LibText("life.none"), "lib-note"));
            foreach (var (book, loan) in held) sc.Add(BookCard(book, loan));

            BuildFindMore(sc);
            sc.Add(Box("st-end"));
        }

        VisualElement BookCard(BookDef b, LibraryLoan loan)
        {
            var box = Box("ri-cause");
            box.Add(Text(b.Title, "ri-cause-name", "bold"));
            box.Add(Text(PlaceView.BookProgress(_state, b), "ri-opt-sub"));
            if (loan != null)
            {
                var due = Text(PlaceView.DueText(_state, loan.dueTurn), "ri-opt-sub", "medium");
                due.EnableInClassList("warn", loan.dueTurn <= _state.clock.Turn);
                box.Add(due);
            }
            bool finished = LibrarySystem.Finished(_state, b.Id);
            if (!finished)
            {
                var plan = LibrarySystem.Plan(_state, b, here: false);
                PlaceView.OptionRow(box, LibText("act.read_on"), null, PlaceView.WhyLib(plan.Why),
                    () => PlaceView.RunRead(_host, _state, b, false, Changed, null), _toast, PlaceView.ReadBadges(plan));
            }
            // อ่านจบแล้วหรือถึงกำหนดคืนแล้ว พาไปคืนได้เลย
            if (loan != null && (finished || loan.dueTurn <= _state.clock.Turn))
                PlaceView.OptionRow(box, LibText("life.return"), null, null, () => GoToLibrary(PlaceView.SheetMyBooks), _toast);
            return box;
        }

        void BuildFindMore(VisualElement body)
        {
            body.Add(Text(LibText("life.find"), "ri-sec-head", "bold"));
            if (LibrarySystem.Get(_state) is { } lib)
            {
                int left = LibrarySystem.LoanLimit(_state) - LibrarySystem.MyLoans(_state).Count;
                string sub = LibrarySystem.Banned(_state) ? LibText("banned", PlaceView.When(_state, lib.bannedUntilTurn))
                    : left > 0 ? LibText("life.borrow_left", left, LibraryCatalog.LoanTurns / SchoolProfile.TurnsPerWeek)
                    : Loc.Get("game.lib.why.limit");
                PlaceView.OptionRow(body, LibText("life.borrow"), sub, null, () => GoToLibrary(PlaceView.SheetFindBook), _toast);
            }
            // ยังไม่มีร้านหนังสือในเกม เขียนทางไว้ก่อน พอมีร้านแล้วค่อยเปลี่ยนให้กดไปที่ร้านได้
            PlaceView.OptionRow(body, LibText("life.buy"), null, LibText("life.buy_closed"), null, _toast);
        }

        void GoToLibrary(string sheet) => _goToRoom?.Invoke(PlaceCatalog.PlaceLibrary, sheet);

        void Changed()
        {
            _onChanged?.Invoke();
            Refresh();
        }
    }
}
