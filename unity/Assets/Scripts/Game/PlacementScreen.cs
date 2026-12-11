using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// จัดห้องเรียนก่อนเริ่มเกม (💡 หน้าตา Claude ออกแบบเอง ตามไอเดียผู้ออกแบบ 2026-11-13)
    /// Pop-Up ต้อนรับ → ทำแบบทดสอบ 15 ข้อ (ผลสอบ + เลือกห้อง) หรือ สุ่มห้องเลย (ผลสุ่ม) → ตกลง → จัดที่นั่ง → หน้าเกมหลัก
    /// ผลสุ่มและผลสอบเซฟทันทีที่ได้ ออกแล้วกลับมาจะเห็นผลเดิม (กันสุ่มใหม่จนได้ห้องที่ชอบ)
    /// </summary>
    public sealed class PlacementScreen
    {
        const string UsedSetsPref = "cc.placement.used";

        readonly GameState _state;
        readonly Action _onDone;
        readonly Action _onExit;
        List<QuestionBank.Item> _items;
        int[] _answers;
        int _index;
        int _chosen;
        bool _closed;

        public VisualElement Root { get; }

        public PlacementScreen(VisualElement host, GameState state, Action onDone, Action onExit)
        {
            _state = state;
            _onDone = onDone;
            _onExit = onExit;
            Root = Box("pl-screen");
            Root.name = "placement";
            AddStyle("UI/Game");
            AddStyle("UI/Placement");
            host.Add(Root);
            Root.RegisterCallback<GeometryChangedEvent>(_ => SafeArea());
            switch (state.placement.method)
            {
                case "quiz": QuizResult(); break;
                case "random": RandomResult(false); break;
                default: Welcome(); break;
            }
        }

        static string Txt(string key) => Loc.Get("game.placement." + key);

        void AddStyle(string path)
        {
            var sheet = Resources.Load<StyleSheet>(path);
            if (sheet != null) Root.styleSheets.Add(sheet);
            else Debug.LogWarning($"[PlacementScreen] Missing StyleSheet at Resources/{path}");
        }

        // ================= Pop-Up ต้อนรับ =================

        void Welcome()
        {
            Root.Clear();
            var backdrop = Box("pl-backdrop");
            backdrop.Add(Text(_state.world.schoolName, "gm-loading-school", "bold"));
            Root.Add(backdrop);
            var scrim = Box("pl-scrim");
            var stack = Box("pl-paper-stack");
            stack.Add(Box("pl-paper-back"));
            var card = Box("pl-card");
            card.name = "placement-welcome";
            card.Add(DocBadge(LineIconKind.ExamPaper));
            card.Add(Text(_state.world.schoolName, "pl-doc-school", "medium"));
            card.Add(Text(Txt("welcome.title"), "pl-card-title", "bold"));
            card.Add(Box("pl-rule"));

            var explain = Box("pl-explain-box");
            explain.Add(Text(Loc.Format("game.placement.welcome.body", _state.world.schoolName), "pl-card-body"));
            explain.Add(Text(Txt("welcome.note"), "pl-card-note"));
            card.Add(explain);

            card.Add(Text(Txt("welcome.prompt"), "pl-method-prompt", "bold"));
            // ทั้งสองทางน้ำหนักเท่ากัน (#237) ไม่ทำให้ทางใดเด่นกว่า
            var list = Box("pl-card-buttons");
            list.Add(MethodCard(LineIconKind.Pencil, Txt("quiz"), Txt("quiz.desc"), "placement-quiz", StartQuiz));
            list.Add(MethodCard(LineIconKind.Dice, Txt("random"), Txt("random.desc"), "placement-random", StartRandom));
            card.Add(list);
            stack.Add(card);
            scrim.Add(stack);
            Root.Add(scrim);
            Tween.Run(stack, 0.35f, t => 1 - (1 - t) * (1 - t), t =>
            {
                stack.style.opacity = t;
                stack.style.translate = new Translate(0, 24 * (1 - t));
            });
        }

        static VisualElement DocBadge(LineIconKind icon)
        {
            var badge = Box("pl-doc-badge");
            badge.Add(Icon(icon, "pl-doc-icon"));
            return badge;
        }

        static VisualElement MethodCard(LineIconKind icon, string title, string desc, string name, Action action)
        {
            var button = Box("pl-method-card");
            button.name = name;
            var iconBox = Box("pl-method-icon-wrap");
            iconBox.Add(Icon(icon, "pl-method-icon"));
            button.Add(iconBox);
            var copy = Box("pl-method-copy");
            copy.Add(Text(title, "pl-button-label", "bold"));
            copy.Add(Text(desc, "pl-method-desc"));
            button.Add(copy);
            button.Add(Icon(LineIconKind.ChevronRight, "pl-method-arrow"));
            Tap(button, action);
            return button;
        }

        static VisualElement Button(string label, string name, Action action, params string[] classes)
        {
            var button = Box(classes);
            button.name = name;
            button.Add(Text(label, "pl-button-label", "bold"));
            Tap(button, action);
            return button;
        }

        // ================= ทางที่ 1: สุ่มห้อง =================

        void StartRandom()
        {
            var odds = ClassPlacement.RandomOdds(_state.character);
            int room = ClassPlacement.Roll(odds, new System.Random());
            ClassPlacement.RecordRandom(_state, room, odds);
            Save();
            RandomResult(true);
        }

        void RandomResult(bool animate)
        {
            Root.Clear();
            int room = _state.placement.room;
            _chosen = room;
            var page = Box("pl-page", "pl-center");
            var sheet = Box("pl-sheet", "pl-sheet-center");
            sheet.Add(DocBadge(LineIconKind.Dice));
            sheet.Add(Text(_state.world.schoolName, "pl-doc-school", "medium"));
            sheet.Add(Text(Txt("roll_title"), "pl-title", "bold"));
            sheet.Add(Box("pl-rule"));
            var stamp = Box("pl-roll-stamp");
            var big = Text(GameText.RoomLabel(1, room), "pl-roll", "bold");
            stamp.Add(big);
            sheet.Add(stamp);
            var detail = Box("pl-roll-detail");
            detail.Add(Text(Loc.Format("game.placement.chance", _state.placement.chance), "pl-chance"));
            detail.Add(Text(Txt("kind." + GameCatalog.RoomKind(room)), "pl-kind"));
            int cut = GameCatalog.AllowanceCut(GameCatalog.RoomKind(room));
            if (cut > 0)
                detail.Add(Text(Loc.Format("game.placement.allowance_cut",
                    GameText.Number(ClassPlacement.AllowanceAfterCut(Creation.CreationRules.Allowance(_state.character), cut))), "pl-kind"));
            sheet.Add(detail);
            page.Add(sheet);
            Root.Add(page);
            var ok = Footer(Txt("ok"), () => Confirm(_chosen));
            if (!animate) return;

            // หมุนชื่อห้องเร็วแล้วค่อยๆ ช้าลงจนหยุดที่ห้องที่ได้
            detail.style.opacity = 0;
            ok.style.opacity = 0;
            ok.SetEnabled(false);
            var rng = new System.Random();
            int ticks = 0;
            float delay = 0.05f, next = Time.realtimeSinceStartup;
            IVisualElementScheduledItem item = null;
            item = Root.schedule.Execute(() =>
            {
                if (_closed) { item.Pause(); return; }
                if (Time.realtimeSinceStartup < next) return;
                ticks++;
                if (delay > 0.28f)
                {
                    item.Pause();
                    big.text = GameText.RoomLabel(1, room);
                    Tween.Run(detail, 0.3f, t => t, t => { detail.style.opacity = t; ok.style.opacity = t; }, () => ok.SetEnabled(true));
                    return;
                }
                int pool = Creation.CreationRules.Wealth(_state.character) >= GameCatalog.SpecialRandomMinWealth
                    ? GameCatalog.RoomsPerGrade : GameCatalog.RegularRooms;
                big.text = GameText.RoomLabel(1, 1 + rng.Next(pool));
                delay *= 1.12f;
                next = Time.realtimeSinceStartup + delay;
            }).Every(16);
        }

        // ================= ทางที่ 2: แบบทดสอบ =================

        void StartQuiz()
        {
            var asset = Resources.Load<TextAsset>("Data/placement_" + Loc.Current)
                ?? Resources.Load<TextAsset>("Data/placement_th");
            var bank = QuestionBank.Parse(asset != null ? asset.text : "");
            var used = QuestionBank.ParseUsed(PlayerPrefs.GetString(UsedSetsPref, ""));
            _items = bank.Draw(GameCatalog.QuizSubjects, used, new System.Random());
            // จำชุดที่ได้ไปแล้ว เริ่มเกมใหม่ครั้งหน้าจะได้ชุดอื่น
            PlayerPrefs.SetString(UsedSetsPref, QuestionBank.FormatUsed(used));
            PlayerPrefs.Save();
            if (_items.Count == 0) { StartRandom(); return; }
            _answers = Enumerable.Repeat(-1, _items.Count).ToArray();
            _index = 0;
            ShowQuestion();
        }

        void ShowQuestion()
        {
            Root.Clear();
            var item = _items[_index];
            var page = Box("pl-page");
            var sheet = Box("pl-sheet", "pl-sheet-stretch");
            var head = Box("pl-quiz-head");
            var headLeft = Box("pl-quiz-subject-row");
            headLeft.Add(Icon(LineIconKind.ExamPaper, "pl-quiz-icon"));
            headLeft.Add(Text(Loc.Get("game.subject." + item.Subject), "pl-subject", "bold"));
            head.Add(headLeft);
            head.Add(Text(Loc.Format("game.placement.progress", _index + 1, _items.Count), "pl-progress", "medium"));
            sheet.Add(head);
            var track = Box("gm-loading-track");
            var fill = Box("gm-loading-fill");
            fill.style.width = Length.Percent(100f * _index / _items.Count);
            track.Add(fill);
            sheet.Add(track);
            sheet.Add(Box("pl-rule"));

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pl-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Creation.ScrollGestures.Attach(scroll);
            scroll.Add(Text(item.Text, "pl-question", "bold"));
            var choices = new List<VisualElement>();
            for (int i = 0; i < item.Choices.Length; i++)
            {
                var row = Box("pl-choice");
                row.name = "placement-choice-" + i;
                row.Add(Box("pl-radio"));
                row.Add(Text(item.Choices[i], "pl-choice-text"));
                row.EnableInClassList("selected", _answers[_index] == i);
                choices.Add(row);
                scroll.Add(row);
            }
            sheet.Add(scroll);
            page.Add(sheet);
            Root.Add(page);

            bool last = _index == _items.Count - 1;
            var next = Footer(last ? Txt("ok") : Txt("next"), () =>
            {
                if (_answers[_index] < 0) return;
                if (last) SubmitQuiz();
                else { _index++; ShowQuestion(); }
            });
            next.SetEnabled(_answers[_index] >= 0);
            for (int i = 0; i < choices.Count; i++)
            {
                int choice = i;
                Tap(choices[i], () =>
                {
                    _answers[_index] = choice;
                    for (int k = 0; k < choices.Count; k++) choices[k].EnableInClassList("selected", k == choice);
                    next.SetEnabled(true);
                });
            }
        }

        void SubmitQuiz()
        {
            SfxPlayer.Play(SfxId.Positive);
            var subjects = GameCatalog.QuizSubjects
                .Select(s => _items.Select((item, i) => item.Subject == s && _answers[i] == item.Answer ? 1 : 0).Sum())
                .ToArray();
            ClassPlacement.RecordQuiz(_state, subjects);
            Save();
            QuizResult();
        }

        void QuizResult()
        {
            Root.Clear();
            var p = _state.placement;
            int total = GameCatalog.QuizSubjects.Length * GameCatalog.QuizPerSubject;
            var page = Box("pl-page");
            var sheet = Box("pl-sheet", "pl-sheet-stretch");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pl-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Creation.ScrollGestures.Attach(scroll);
            var head = Box("pl-result-head");
            head.Add(DocBadge(LineIconKind.ExamPaper));
            head.Add(Text(Txt("result"), "pl-title", "bold"));
            head.Add(Text(Loc.Format("game.placement.score", p.score, total), "pl-score", "medium"));
            scroll.Add(head);
            scroll.Add(Box("pl-rule"));

            var box = Box("pl-subjects");
            for (int i = 0; i < GameCatalog.QuizSubjects.Length; i++)
            {
                var row = Box("pl-subject-row");
                row.Add(Text(Loc.Get("game.subject." + GameCatalog.QuizSubjects[i]), "pl-subject-name"));
                int got = i < p.subjects.Length ? p.subjects[i] : 0;
                row.Add(Text(got + "/" + GameCatalog.QuizPerSubject, "pl-subject-score", "bold"));
                box.Add(row);
            }
            scroll.Add(box);

            var options = ClassPlacement.Options(_state.character, p.score, p.subjects);
            scroll.Add(Text(options.Count > 1 ? Txt("choose") : Txt("your_room"), "pl-section", "bold"));
            _chosen = options.Count == 1 ? options[0].Room : 0;
            var cards = new List<(VisualElement card, ClassPlacement.Option option)>();
            VisualElement ok = null;
            foreach (var option in options)
            {
                var card = Box("pl-option");
                card.name = "placement-room-" + option.Room;
                var top = Box("pl-option-top");
                top.Add(Box("pl-radio"));
                top.Add(Text(GameText.RoomLabel(1, option.Room), "pl-option-title", "bold"));
                card.Add(top);
                card.Add(Text(Txt("kind." + option.Kind), "pl-option-copy"));
                string money = option.Kind == "regular" ? Loc.Format("game.placement.allowance", GameText.Number(option.Allowance))
                    : Loc.Format("game.placement.allowance_cut", GameText.Number(option.Allowance));
                card.Add(Text(money, "pl-option-copy"));
                if (option.LockedKey != null)
                {
                    card.AddToClassList("locked");
                    var reason = Box("pl-locked-row");
                    reason.Add(Icon(LineIconKind.Lock, "pl-lock-icon"));
                    reason.Add(Text(Loc.Get(option.LockedKey), "pl-locked"));
                    card.Add(reason);
                }
                card.EnableInClassList("selected", option.Room == _chosen);
                cards.Add((card, option));
                scroll.Add(card);
            }
            sheet.Add(scroll);
            page.Add(sheet);
            Root.Add(page);
            ok = Footer(Txt("ok"), () => { if (_chosen > 0) Confirm(_chosen); });
            ok.SetEnabled(_chosen > 0);
            foreach (var (card, option) in cards)
            {
                if (option.LockedKey != null) continue;
                Tap(card, () =>
                {
                    _chosen = option.Room;
                    foreach (var (other, o) in cards) other.EnableInClassList("selected", o.Room == _chosen);
                    ok.SetEnabled(true);
                });
            }
        }

        // ================= ตกลง =================

        VisualElement Footer(string label, Action action)
        {
            var footer = Box("pl-footer");
            var button = Button(label, "placement-ok", action, "pl-primary");
            footer.Add(button);
            Root.Add(footer);
            return button;
        }

        void Confirm(int room)
        {
            if (_closed || room < 1) return;
            _closed = true;
            WorldGenerator.Place(_state, room);
            Save();
            Tween.Run(Root, 0.25f, t => t, t => Root.style.opacity = 1 - t, () =>
            {
                Root.RemoveFromHierarchy();
                _onDone();
            });
        }

        /// <summary>กลับหน้าเปิดเกมระหว่างจัดห้อง (ปุ่ม Esc และปุ่มย้อนกลับของ Android) ผลที่ได้แล้วเซฟไว้</summary>
        public void Exit()
        {
            if (_closed) return;
            SfxPlayer.Play(SfxId.SheetClose);
            _closed = true;
            Root.RemoveFromHierarchy();
            _onExit();
        }

        void Save()
        {
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void SafeArea()
        {
            if (Screen.width <= 0 || Root.panel == null) return;
            float scale = Root.panel.visualTree.layout.width / Screen.width;
            Root.style.paddingTop = Mathf.Max(12, (Screen.height - Screen.safeArea.yMax) * scale);
            Root.style.paddingBottom = Mathf.Max(8, Screen.safeArea.yMin * scale);
        }
    }
}
