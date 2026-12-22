using System;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>แท็บ "ชีวิต": หน้ารวมระบบต่างๆ ของชีวิตในโรงเรียน กดแต่ละใบเข้าไปเป็นระบบของมันเอง (ตอนนี้มีสภานักเรียน)</summary>
    public sealed class LifeView
    {
        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        readonly GameState _state;
        readonly VisualElement _host;
        readonly Action<string> _toast;
        readonly Action _onChanged;
        readonly Action<Student> _inspectStudent;
        readonly VisualElement _page;
        CouncilView _council;
        RivalView _rival;
        FutureView _future;
        bool _inCouncil;
        bool _inRival;
        bool _inFuture;

        public LifeView(GameState state, VisualElement host, Action<string> toast, Action onChanged, Action<Student> inspectStudent)
        {
            _state = state;
            _host = host;
            _toast = toast;
            _onChanged = onChanged;
            _inspectStudent = inspectStudent;
            _page = Box("gm-page", "lf-page");
        }

        CouncilView EnsureCouncil() => _council ?? (_council = new CouncilView(_state, _host, _toast, _onChanged, () => { _inCouncil = false; Refresh(); }, _inspectStudent));

        public VisualElement Build()
        {
            Refresh();
            return _page;
        }

        public bool CloseOverlay() => _council != null && _council.CloseOverlay();

        public void OpenElectionModal(Action onDone) => EnsureCouncil().OpenElectionModal(onDone);
        public void OpenSessionModal(Action onDone) => EnsureCouncil().OpenSessionModal(onDone);
        public void OpenDramaModal(Action onDone) => EnsureCouncil().OpenDramaModal(onDone);

        public void Refresh()
        {
            _page.Clear();
            if (_inCouncil)
            {
                var council = EnsureCouncil();
                _page.Add(council.Build());
                return;
            }
            if (_inFuture)
            {
                _page.Add((_future ?? (_future = new FutureView(_state, () => { _inFuture = false; Refresh(); }))).Build());
                return;
            }
            if (_inRival)
            {
                _page.Add((_rival ?? (_rival = new RivalView(_state, () => { _inRival = false; Refresh(); }))).Build());
                return;
            }
            StudentCouncilSystem.Ensure(_state);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("st-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            _page.Add(scroll);

            scroll.Add(Text(Loc.Get("game.tab.life"), "lf-title", "bold"));

            // สภานักเรียน
            var card = Box("lf-card");
            var row = Box("lf-row");
            var tile = Box("lf-tile", "council");
            tile.Add(EmojiLabel("🏛️", "lf-emoji"));
            row.Add(tile);
            var col = Box("lf-col");
            col.Add(Text(Loc.Get("game.council.title"), "lf-name", "bold"));
            int mine = StudentCouncilSystem.PlayerParty(_state);
            string line = mine >= 0
                ? StudentCouncilSystem.PartyName(_state, mine) + "  " + Loc.Get("game.council.role." + StudentCouncilSystem.RoleOf(_state, mine, _state.player.studentId))
                : Loc.Get("game.council.you_none_short");
            col.Add(Text(line, "lf-sub"));
            int days = StudentCouncilSystem.DaysToElection(_state);
            if (days >= 0)
                col.Add(Text(days == 0 ? Loc.Get("game.council.today") : Loc.Format("game.council.countdown", days), "lf-chip", "bold"));
            row.Add(col);
            row.Add(Icon(LineIconKind.ChevronRight, "lf-chev"));
            card.Add(row);
            Tap(card, () => { _inCouncil = true; Refresh(); }, SfxId.Select);
            scroll.Add(card);

            // โรงเรียนคู่แข่ง: อันดับ 1-10 ทุกด้าน
            var rv = RivalSchoolSystem.Ensure(_state);
            var cardR = Box("lf-card");
            var rowR = Box("lf-row");
            var tileR = Box("lf-tile", "rival");
            tileR.Add(EmojiLabel("🏟", "lf-emoji"));
            rowR.Add(tileR);
            var colR = Box("lf-col");
            colR.Add(Text(Loc.Get("game.rival.title"), "lf-name", "bold"));
            var last = rv.history.Count > 0 ? rv.history[rv.history.Count - 1] : null;
            colR.Add(Text(last != null ? Loc.Format("game.rival.card_last", last.rank[3]) : Loc.Get("game.rival.sub"), "lf-sub"));
            rowR.Add(colR);
            rowR.Add(Icon(LineIconKind.ChevronRight, "lf-chev"));
            cardR.Add(rowR);
            Tap(cardR, () => { _inRival = true; Refresh(); }, SfxId.Select);
            scroll.Add(cardR);

            // เส้นทางอนาคต: อาชีพในฝัน พอร์ต TCAS
            var fut = FutureSystem.Ensure(_state);
            var cardF = Box("lf-card");
            var rowF = Box("lf-row");
            var tileF = Box("lf-tile", "future");
            tileF.Add(EmojiLabel(FutureSystem.FindCareer(fut.dream)?.Emoji ?? "🎯", "lf-emoji"));
            rowF.Add(tileF);
            var colF = Box("lf-col");
            colF.Add(Text(Loc.Get("game.fut.title"), "lf-name", "bold"));
            colF.Add(Text(fut.dream.Length > 0 ? Loc.Format("game.fut.tile_dream", Loc.Get("game.fut.career." + fut.dream + ".name"), FutureSystem.Portfolio(_state)) : Loc.Get("game.fut.tile_none"), "lf-sub"));
            var nextF = FutureSystem.NextStage(_state);
            if (nextF != null) colF.Add(Text(Loc.Get("game.fut.stage." + nextF.Id), "lf-chip", "bold"));
            rowF.Add(colF);
            rowF.Add(Icon(LineIconKind.ChevronRight, "lf-chev"));
            cardF.Add(rowF);
            Tap(cardF, () => { _inFuture = true; Refresh(); }, SfxId.Select);
            scroll.Add(cardF);

            scroll.Add(Box("st-end"));
        }
    }
}
