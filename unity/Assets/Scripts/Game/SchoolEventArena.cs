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
    /// <summary>
    /// การ์ดงานโรงเรียนประจำปี: เลือกบทบาทในงาน (ใช้พลังงาน/ทักษะ) แล้วดูผลพร้อมคะแนนคณะสีทั้ง 5 สี
    /// ตรรกะอยู่ใน SchoolEventSystem ไฟล์นี้ทำหน้าจอล้วนๆ
    /// </summary>
    public sealed class SchoolEventArena
    {
        static readonly string[] HouseHex = { "#EF4444", "#3B82F6", "#22C55E", "#F59E0B", "#8B5CF6" };

        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        readonly GameState _state;
        readonly VisualElement _card;
        readonly Action _onClose;
        readonly SchoolEventSystem.Stage _stage;

        public SchoolEventArena(GameState state, VisualElement card, Action onClose)
        {
            _state = state;
            _card = card;
            _onClose = onClose;
            _stage = SchoolEventSystem.Pending(state);
        }

        public bool Start()
        {
            if (_stage == null) return false;
            if (_stage.Ranking) { ShowRanking(); return true; }
            ShowChoose();
            return true;
        }

        VisualElement Header(string titleKey)
        {
            var head = Box("sv-head");
            head.Add(EmojiLabel(_stage.Emoji, "sv-emoji"));
            var col = Box("sv-head-col");
            col.Add(Text(Loc.Get("game.sev.eyebrow"), "sv-eyebrow", "medium"));
            col.Add(Text(Loc.Get(titleKey), "sv-title", "bold"));
            head.Add(col);
            return head;
        }

        VisualElement HouseChip(int house)
        {
            var chip = Box("sv-house");
            var dot = Box("sv-dot", "sv-h" + house);
            chip.Add(dot);
            chip.Add(Text(Loc.Get("game.people.sport_color." + house), "sv-house-name", "bold"));
            return chip;
        }

        void ShowChoose()
        {
            _card.Clear();
            int house = SchoolEventSystem.PlayerHouse(_state);
            var body = Box("sv-body");
            body.Add(Header("game.sev.title." + _stage.Id));

            if (_stage.House)
            {
                var mine = Box("sv-mine");
                mine.Add(Text(Loc.Get("game.sev.your_house"), "sv-mine-label"));
                mine.Add(HouseChip(house));
                body.Add(mine);
            }

            body.Add(Text(Loc.Get("game.sev." + _stage.Id + ".intro"), "sv-intro"));
            body.Add(Text(Loc.Get("game.sev.pick"), "sv-pick", "bold"));

            foreach (var opt in _stage.Options)
            {
                var o = opt;
                bool ok = SchoolEventSystem.CanAfford(_state, o);
                var row = Box("sv-opt");
                row.EnableInClassList("rest", o.Rest);
                row.EnableInClassList("disabled", !ok);
                var left = Box("sv-opt-left");
                left.Add(Text(Loc.Get(o.Rest ? "game.sev.opt.rest" : "game.sev." + _stage.Id + ".opt." + o.Id), "sv-opt-name", "bold"));
                var meta = Box("sv-opt-meta");
                if (!o.Rest && !string.IsNullOrEmpty(o.Skill))
                    meta.Add(Text(Loc.Get("game.skill." + o.Skill), "sv-chip", "medium"));
                meta.Add(Text(o.Cost > 0 ? Loc.Format("game.sev.cost", o.Cost) : Loc.Get("game.sev.free"), "sv-chip", "medium"));
                if (!ok) meta.Add(Text(Loc.Get("game.sev.need_energy"), "sv-chip", "warn"));
                left.Add(meta);
                row.Add(left);
                if (ok)
                {
                    row.Add(Icon(LineIconKind.ChevronRight, "sv-opt-chev"));
                    Tap(row, () => Pick(o.Id), o.Rest ? SfxId.Select : SfxId.Positive);
                }
                body.Add(row);
            }

            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("sv-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.Add(body);
            _card.Add(sc);
        }

        void Pick(string optionId)
        {
            var opt = _stage.Options.FirstOrDefault(o => o.Id == optionId);
            if (opt == null) return;
            if (opt.Rest) { Finish(optionId, -1); return; }
            ShowGame(opt);
        }

        void Finish(string optionId, int perf)
        {
            var outcome = SchoolEventSystem.Choose(_state, optionId, perf);
            if (outcome == null) return;
            ShowResult(outcome);
        }

        /// <summary>ลงมือเล่นมินิเกมของบทบาทที่เลือก คะแนนที่ได้เป็นตัวกำหนดผลของงาน</summary>
        void ShowGame(SchoolEventSystem.Option opt)
        {
            _card.Clear();
            var body = Box("sv-body");
            body.Add(Header("game.sev.title." + _stage.Id));
            body.Add(Text(Loc.Get("game.sev." + _stage.Id + ".opt." + opt.Id), "sv-pick", "bold"));
            string kind = SchoolEventGames.KindOf(_stage.Id, opt.Id);
            int power = SchoolEventSystem.PowerFor(_state, _stage, opt);
            body.Add(SchoolEventGames.Build(kind, power, score => Finish(opt.Id, score)));
            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("sv-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.Add(body);
            _card.Add(sc);
        }

        void ShowResult(SchoolEventSystem.Outcome r)
        {
            _card.Clear();
            var body = Box("sv-body");
            body.Add(Header("game.sev.title." + r.Stage.Id));

            string tone = r.Option.Rest ? "rest" : (r.Good ? "good" : "bad");
            var stamp = Box("sv-stamp", tone);
            stamp.Add(Text(Loc.Get("game.sev.result." + tone), "sv-stamp-txt", "bold"));
            body.Add(stamp);
            Pop(stamp);
            if (r.Perf >= 0)
            {
                string g = SchoolEventGames.Grade(r.Perf);
                body.Add(Text(Loc.Format("game.sev.grade." + g, r.Perf), "sv-grade", "bold"));
            }
            if (!r.Option.Rest)
                body.Add(Text(Loc.Get("game.sev." + r.Stage.Id + (r.Good ? ".good" : ".bad")), "sv-story"));
            if (!r.Option.Rest) SfxPlayer.Play(r.Good ? SfxId.Victory : SfxId.ConflictHit);

            var chips = Box("sv-chips");
            if (r.Hap != 0) chips.Add(Text(Loc.Format("game.sev.chip.hap", Signed(r.Hap)), "sv-chip", r.Hap > 0 ? "good" : "warn"));
            if (r.Rec != 0) chips.Add(Text(Loc.Format("game.sev.chip.rec", Signed(r.Rec)), "sv-chip", "good"));
            if (r.Stage.House && r.Pts > 0) chips.Add(Text(Loc.Format("game.sev.chip.pts", Signed(r.Pts)), "sv-chip", "good"));
            if (chips.childCount > 0) body.Add(chips);

            if (r.Rival != null)
            {
                body.Add(Text(Loc.Format("game.rival.rank", r.Rival.Rank), "sv-grade", "bold"));
                body.Add(Text(Loc.Format("game.rival.table", Loc.Get("game.rival.cat." + RivalSchoolSystem.Cats[r.Rival.Cat])), "sv-pick", "bold"));
                var list = Enumerable.Range(0, RivalSchoolSystem.Schools).Select(s => (school: s, score: r.Rival.Scores[s]))
                    .OrderByDescending(x => x.score).ThenBy(x => x.school).ToList();
                body.Add(RankTable(list));
            }

            if (r.Stage.House) body.Add(Text(Loc.Get("game.sev.standings"), "sv-pick", "bold"));
            int max = Math.Max(1, r.Total.Max());
            var order = Enumerable.Range(0, GameCatalog.Colors).OrderByDescending(h => r.Total[h]).ToArray();
            foreach (int h in r.Stage.House ? order : new int[0])
            {
                var row = Box("sv-bar-row");
                row.EnableInClassList("mine", h == r.House);
                row.Add(Box("sv-dot", "sv-h" + h));
                row.Add(Text(Loc.Get("game.people.sport_color." + h), "sv-bar-name", "bold"));
                var track = Box("sv-track");
                var fill = Box("sv-fill", "sv-h" + h);
                track.Add(fill);
                row.Add(track);
                row.Add(Text(r.Total[h].ToString(), "sv-bar-num", "bold"));
                body.Add(row);
                float target = r.Total[h] * 100f / max;
                fill.style.width = Length.Percent(0);
                Tween.Run(fill, 0.6f, Easing.OutCubic, t => fill.style.width = Length.Percent(target * t), null);
            }

            if (r.Winner >= 0)
            {
                var banner = Box("sv-champ", "sv-h" + r.Winner);
                banner.Add(EmojiLabel("🏆", "sv-champ-emoji"));
                banner.Add(Text(Loc.Format("game.sev.champion", Loc.Get("game.people.sport_color." + r.Winner)), "sv-champ-txt", "bold"));
                body.Add(banner);
                Pop(banner, 1.4f, 0.4f);
            }

            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("sv-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.Add(body);
            _card.Add(sc);

            var go = Box("st-modal-cta");
            go.Add(Text(Loc.Get("game.sev.continue"), "st-modal-cta-label", "bold"));
            Tap(go, () => _onClose?.Invoke(), SfxId.Positive);
            _card.Add(go);
        }

        VisualElement RankTable(System.Collections.Generic.List<(int school, int score)> list)
        {
            var box = Box("sv-table");
            int max = Math.Max(1, list.Max(x => x.score));
            for (int i = 0; i < list.Count; i++)
            {
                var (school, score) = list[i];
                var row = Box("sv-bar-row");
                row.EnableInClassList("mine", school == 0);
                row.Add(Text("#" + (i + 1), "sv-rank", "bold"));
                row.Add(Text(RivalSchoolSystem.SchoolName(_state, school), "sv-school-name", school == 0 ? "bold" : "medium"));
                var track = Box("sv-track");
                var fill = Box("sv-fill", school == 0 ? "sv-h1" : "sv-fill-grey");
                track.Add(fill);
                row.Add(track);
                row.Add(Text(score.ToString(), "sv-bar-num", "bold"));
                box.Add(row);
                float target = Mathf.Max(4f, score * 100f / max);
                fill.style.width = Length.Percent(0);
                Tween.Run(fill, 0.6f, Easing.OutCubic, t => fill.style.width = Length.Percent(target * t), null);
            }
            return box;
        }

        /// <summary>ประกาศอันดับโรงเรียนประจำปี: อันดับรวมและรายด้านของโรงเรียนเรา</summary>
        void ShowRanking()
        {
            _card.Clear();
            var body = Box("sv-body");
            body.Add(Header("game.sev.title.rank"));
            body.Add(Text(Loc.Get("game.sev.rank.intro"), "sv-intro"));
            var y = RivalSchoolSystem.CloseYear(_state);
            if (y != null)
            {
                var chips = Box("sv-chips");
                for (int c = 0; c < 3; c++)
                    chips.Add(Text(Loc.Get("game.rival.cat." + RivalSchoolSystem.Cats[c]) + " " + Loc.Format("game.rival.rank", y.rank[c]), "sv-chip", y.rank[c] <= 3 ? "good" : "medium"));
                body.Add(chips);
                body.Add(Text(Loc.Format("game.rival.table", Loc.Get("game.rival.cat.overall")), "sv-pick", "bold"));
                body.Add(RankTable(RivalSchoolSystem.Standings(_state, 3)));
                if (y.rank[3] <= 3)
                {
                    var banner = Box("sv-champ", "sv-h3");
                    banner.Add(EmojiLabel("🏆", "sv-champ-emoji"));
                    banner.Add(Text(Loc.Format("game.rival.champion", y.rank[3]), "sv-champ-txt", "bold"));
                    body.Add(banner);
                    Pop(banner, 1.4f, 0.4f);
                    SfxPlayer.Play(SfxId.Victory);
                }
            }
            var sc = new ScrollView(ScrollViewMode.Vertical);
            sc.AddToClassList("sv-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.Add(body);
            _card.Add(sc);
            var go = Box("st-modal-cta");
            go.Add(Text(Loc.Get("game.sev.continue"), "st-modal-cta-label", "bold"));
            Tap(go, () => { SchoolEventSystem.Choose(_state, "rest"); _onClose?.Invoke(); }, SfxId.Positive);
            _card.Add(go);
        }

        static string Signed(int n) => n > 0 ? "+" + n : n.ToString();

        static void Pop(VisualElement el, float from = 1.7f, float seconds = 0.32f)
        {
            Tween.Run(el, seconds, Easing.OutCubic, t =>
            {
                float s = Mathf.Lerp(from, 1f, t);
                el.style.scale = new Scale(new Vector3(s, s, 1f));
                el.style.opacity = Mathf.Clamp01(t * 2.2f);
            }, () => el.style.scale = StyleKeyword.Null);
        }
    }
}
