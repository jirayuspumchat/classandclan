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
    /// คนในห้องเรียนของผู้เล่น: แต่ละแถวมีปุ่ม "คุย" กับ "กิจกรรม" · กดกิจกรรมแล้วเมนูกางใต้แถวนั้น เปิดได้ทีละคน
    /// กิจกรรมที่ทำคนเดียว (ทบทวน งีบ จัดโต๊ะ) อยู่ในเมนูของแถวผู้เล่นเอง จึงไม่มีรายการกิจกรรมท้ายหน้าอีก
    /// </summary>
    public sealed partial class PlaceView
    {
        const string MeKey = "me";
        /// <summary>แถวที่กางเมนูกิจกรรมอยู่ (คีย์ของคน หรือ MeKey) · null = หุบหมด</summary>
        string _openMateKey;

        VisualElement BuildMateSection(PlaceDef place, List<PlaceOccupant> occupants)
        {
            var wrap = Box("pl-occ-section");
            // แถวผู้เล่นอยู่เหนือหัวข้อ ตัวเลขจำนวนคนจึงตรงกับแถวเพื่อนด้านล่าง
            var mine = Box("pl-occ-list");
            wrap.Add(mine);
            var headRow = Box("pl-occ-head");
            headRow.Add(Text(Loc.Format("game.place.occ.header", occupants.Count), "pl-occ-title", "bold"));
            headRow.Add(Text(Loc.Get(CommonRoomSystem.IsCommon(place.Id) ? "game.lib.people_hint" : "game.place.mate.hint"), "pl-occ-hint"));
            wrap.Add(headRow);

            var list = Box("pl-occ-list");
            wrap.Add(list);

            // วาดเฉพาะรายชื่อใหม่ตอนกางหรือหุบ หน้าจอจึงไม่กระโดด
            void Render(bool animate)
            {
                list.Clear();
                mine.Clear();
                if (_state.Me != null) mine.Add(MateRow(place, null, Toggle, animate));
                foreach (var occ in occupants)
                    if (occ.IsStudent) list.Add(MateRow(place, occ, Toggle, animate));
                    else if (CommonRoomSystem.IsCommon(place.Id)) list.Add(CaretakerRow(occ));
            }
            void Toggle(string key)
            {
                _openMateKey = _openMateKey == key ? null : key;
                Render(true);
                var open = wrap.Q(className: "open");
                var scroll = wrap.GetFirstAncestorOfType<ScrollView>();
                if (open != null && scroll != null)
                    open.schedule.Execute(() => { if (open.panel != null) scroll.ScrollTo(open); });
            }
            Render(false);
            return wrap;
        }

        /// <summary>แถวครูผู้ดูแลห้อง: แตะชื่อหรือปุ่มคุยเพื่อเปิดการ์ดครู</summary>
        VisualElement CaretakerRow(PlaceOccupant occ)
        {
            var card = Box("pl-mate");
            var row = Box("pl-mate-row");
            var person = Box("pl-mate-person");
            var avWrap = Box("pl-occ-av", "teacher");
            var chibi = MakeHeadChibi(occ);
            chibi.AddToClassList("pl-occ-chibi");
            avWrap.Add(chibi);
            person.Add(avWrap);
            var info = Box("pl-occ-info");
            var nameLine = Box("pl-occ-name-row");
            nameLine.Add(Text(OccupantDisplayName(occ), "pl-occ-name", "bold"));
            var badge = Box("pl-occ-tag");
            badge.Add(Text(Loc.Get("game.lib.role_teacher"), "pl-occ-tag-txt", "bold"));
            nameLine.Add(badge);
            info.Add(nameLine);
            info.Add(Text(Loc.Get(occ.DoingKey), "pl-occ-doing"));
            person.Add(info);
            Tap(person, () => _inspectTeacher?.Invoke(occ.Teacher), SfxId.Select);
            row.Add(person);
            var talk = Box("pl-mate-btn", "talk");
            talk.tooltip = Loc.Get("game.place.mate.talk");
            talk.Add(Icon(LineIconKind.MateTalk, "pl-mate-btn-icon"));
            Tap(talk, () => _inspectTeacher?.Invoke(occ.Teacher), SfxId.Select);
            row.Add(talk);
            card.Add(row);
            return card;
        }

        /// <summary>แถวของคนหนึ่งคน · occ = null คือแถวของผู้เล่นเอง (ไม่มีปุ่มคุย)</summary>
        VisualElement MateRow(PlaceDef place, PlaceOccupant occ, Action<string> toggle, bool animate)
        {
            bool isMe = occ == null;
            var who = isMe ? _state.Me : occ.Student;
            string key = isMe ? MeKey : occ.Key;
            bool open = _openMateKey == key;

            var card = Box("pl-mate");
            card.name = "pl-mate-" + key.Replace(':', '-');
            card.EnableInClassList("open", open);

            var row = Box("pl-mate-row");
            var person = Box("pl-mate-person");
            var avWrap = Box("pl-occ-av");
            if (!isMe && occ.IsRomantic) avWrap.AddToClassList("romantic");
            else if (!isMe && occ.IsStarred) avWrap.AddToClassList("starred");
            var chibi = isMe
                ? new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, who) }
                : MakeHeadChibi(occ);
            chibi.pickingMode = PickingMode.Ignore;
            chibi.AddToClassList("pl-occ-chibi");
            avWrap.Add(chibi);
            person.Add(avWrap);

            var info = Box("pl-occ-info");
            var nameLine = Box("pl-occ-name-row");
            nameLine.Add(Text(isMe ? MyNick() : OccupantDisplayName(occ), "pl-occ-name", "bold"));
            // ทุกคนในห้องนี้อยู่ห้องเดียวกันอยู่แล้ว จึงไม่ติดป้ายเลขห้อง ติดเฉพาะความสัมพันธ์พิเศษ
            string tag = isMe ? Loc.Get("game.place.mate.me")
                : occ.IsRomantic || occ.IsSeatmate || occ.IsCloseFriend ? OccupantRoleTag(occ) : "";
            if (!string.IsNullOrEmpty(tag))
            {
                var badge = Box("pl-occ-tag");
                if (!isMe && occ.IsRomantic) badge.AddToClassList("romantic");
                else if (!isMe && occ.IsSeatmate) badge.AddToClassList("accent");
                badge.Add(Text(tag, "pl-occ-tag-txt", "bold"));
                nameLine.Add(badge);
            }
            info.Add(nameLine);
            if (!isMe && !string.IsNullOrEmpty(occ.DoingKey)) info.Add(Text(Loc.Get(occ.DoingKey), "pl-occ-doing"));
            person.Add(info);
            Tap(person, () => _inspectStudent?.Invoke(who), SfxId.Select);
            row.Add(person);

            if (!isMe)
            {
                var talk = Box("pl-mate-btn", "talk");
                talk.name = "pl-mate-talk";
                talk.tooltip = Loc.Get("game.place.mate.talk");
                talk.Add(Icon(LineIconKind.MateTalk, "pl-mate-btn-icon"));
                talk.EnableInClassList("off", TalkBlocker(who) != null);
                Tap(talk, () => TalkTo(who));
                row.Add(talk);
            }
            var act = Box("pl-mate-btn", "act");
            act.name = "pl-mate-act";
            act.tooltip = Loc.Get("game.place.mate.activity");
            act.Add(Icon(LineIconKind.MateActivity, "pl-mate-btn-icon"));
            var chev = Icon(LineIconKind.ChevronDown, "pl-mate-btn-chev");
            if (open) chev.style.rotate = new Rotate(180f);
            act.Add(chev);
            Tap(act, () => toggle(key), SfxId.Select);
            row.Add(act);
            card.Add(row);

            if (open)
            {
                var menu = Box("pl-mate-menu");
                FillMateMenu(menu, place, occ);
                card.Add(menu);
                if (animate)
                {
                    menu.style.opacity = 0;
                    Tween.Run(menu, 0.18f, Easing.OutCubic, t =>
                    {
                        menu.style.opacity = t;
                        menu.style.translate = new Translate(0, -8f * (1f - t));
                    });
                }
            }
            return card;
        }

        string MyNick()
        {
            string n = _state.character?.nickname;
            return string.IsNullOrWhiteSpace(n) ? GameText.Nick(_state.Me) : n.Trim();
        }

        // ---------- คุย ----------

        string TalkBlocker(Student s)
        {
            int need = SocialSystem.EvaluateTalkEnergy(_state, s, PeopleSystem.FindStudentRelation(_state, s.id)).TalkEnergy;
            return _state.player.energy >= need ? null : Loc.Format("game.people.act.no_energy", need);
        }

        void TalkTo(Student s)
        {
            string why = TalkBlocker(s);
            if (why != null) { _toast?.Invoke(why); return; }
            SocialModals.OpenTalkModal(_overlayHost, _state, s, (acted, msg, good) =>
            {
                bool inLibrary = CommonRoomSystem.FocusPlace(_state) == PlaceCatalog.PlaceLibrary;
                if (acted)
                {
                    if (inLibrary) LibrarySystem.OnTalk(_state);
                    _onStateChanged?.Invoke();
                    Refresh();
                }
                SocialModals.OpenMessageResultCard(_overlayHost, _state, GameText.Nick(s), s, msg, ShowLibraryNotice);
            });
        }

        // ---------- เมนูกิจกรรม ----------

        void FillMateMenu(VisualElement menu, PlaceDef place, PlaceOccupant occ)
        {
            // กิจกรรมของสถานที่: แถวเพื่อนขึ้นเฉพาะอย่างที่ทำกับเพื่อน แถวผู้เล่นขึ้นเฉพาะอย่างที่ทำคนเดียว
            foreach (var act in place.Actions)
            {
                if (occ == null ? act.Target != PlaceActionTarget.None : !PlaceNeedsPerson(act, occ)) continue;
                if (PlaceSystem.DoneThisTurn(_state, act, occ)) continue;
                var captured = act;
                string why = PlaceSystem.CanRun(_state, act, occ, out string reason) ? null : Loc.Get(reason);
                Option(menu, Loc.Get("game.place.act." + act.Id + ".title"), null, why,
                    () => RunPlaceAct(place, captured, occ), PlaceActBadges(captured, occ));
            }
            bool library = place.Id == PlaceCatalog.PlaceLibrary;
            if (occ == null)
            {
                AddReadOptions(menu, library);
                if (menu.childCount == 0) menu.Add(Text(Loc.Get(library ? "game.lib.me_empty" : "game.place.mate.done"), "pl-mate-note"));
                return;
            }
            AddBookFriendOptions(menu, occ.Student, library);

            if (library) CommonRoomSystem.Enter(_state, place.Id);
            else SchoolRoomsSystem.Leave(_state);
            var inv = RoomItemSystem.EnsureOwn(_state, place.Id);
            var options = library ? RoomMateSystem.LibraryOptions(_state, occ.Student, occ.DoingKey) : RoomMateSystem.Options(_state, occ.Student);
            if (inv == null || options.Count == 0) return;
            // ใช้ของในห้องครบโควต้าแล้ว: บอกบรรทัดเดียวแทนแถวจางที่เหตุผลซ้ำกันทุกแถว
            if (RoomInteractSystem.RemainingBudget(_state) <= 0)
            {
                menu.Add(Text(Loc.Get("game.place.mate.rest"), "pl-mate-note"));
                return;
            }
            foreach (var o in options)
            {
                var opt = o;
                var item = inv.items.Find(x => x.id == opt.ItemId);
                string why = RoomInteractSystem.Blocker(_state, opt.ItemId, opt.Unit, opt.Def.Id, occ.Student);
                Option(menu, RoomText("int." + opt.Def.Id), null, why != null ? Loc.Get(why) : null,
                    () => RunInteract(inv, item, opt.Unit, opt.Def, ItemName(item), null, occ.Student), InteractBadges(opt.Def));
            }
        }

        static bool PlaceNeedsPerson(PlaceActionDef act, PlaceOccupant occ)
            => act.Target != PlaceActionTarget.None && PlaceSystem.MatchesTarget(act, occ);

        VisualElement PlaceActBadges(PlaceActionDef act, PlaceOccupant occ)
        {
            var row = Box("ri-chip-row");
            int study = PlaceSystem.EffectiveStudyCost(_state, act, occ);
            int main = PlaceSystem.EffectiveMainCost(_state, act);
            if (main > 0) row.Add(CostBadge(LineIconKind.Bolt, "-" + main, "energy"));
            if (study > 0) row.Add(CostBadge(LineIconKind.Book, "-" + study, "energy"));
            if (act.MainEnergyCost <= 0 && study <= 0) row.Add(CostBadge(LineIconKind.Bolt, "0", "free"));
            switch (act.Id)
            {
                case PlaceCatalog.ActClassroomReview: row.Add(FxBadge(LineIconKind.Book, "sea")); break;
                case PlaceCatalog.ActClassroomNap: row.Add(FxBadge(LineIconKind.Moon, "sea")); break;
                case PlaceCatalog.ActClassroomTidy:
                    row.Add(FxBadge(LineIconKind.Shield, "mint"));
                    row.Add(FxBadge(LineIconKind.Smile, "lime"));
                    break;
                case PlaceCatalog.ActClassroomTutor:
                case PlaceCatalog.ActLibraryPeerTutor:
                    row.Add(FxBadge(LineIconKind.Book, "sea"));
                    row.Add(FxBadge(LineIconKind.Users, "mint"));
                    row.Add(FxBadge(LineIconKind.Smile, "lime"));
                    break;
                case PlaceCatalog.ActClassroomNoteSweet:
                    row.Add(FxBadge(LineIconKind.Users, "mint"));
                    row.Add(FxBadge(LineIconKind.Smile, "lime"));
                    break;
                case PlaceCatalog.ActClassroomNoteTease:
                    row.Add(FxBadge(LineIconKind.Dice, "warn"));
                    row.Add(FxBadge(LineIconKind.HeartWarn, "warn"));
                    break;
            }
            return row;
        }

        /// <summary>ทำกิจกรรมของสถานที่จากเมนู ผลขึ้นเป็นการ์ดผลลัพธ์ · ถ้ามีเหตุการณ์ตามมา ปิดการ์ดแล้วเลื่อนไปที่เหตุการณ์</summary>
        void RunPlaceAct(PlaceDef place, PlaceActionDef act, PlaceOccupant occ)
        {
            var res = PlaceSystem.Run(_state, act.Id, occ);
            if (!res.Ok) { _toast?.Invoke(res.Summary); return; }
            bool hasEvent = PlaceEventSystem.HasPendingAt(_state, place.Id);
            SfxPlayer.Play(res.NegativeNote ? SfxId.None : SfxId.Positive);
            _lastResult = null;
            _onStateChanged?.Invoke();
            Refresh();
            SocialModals.OpenResultCard(_overlayHost, _state, Loc.Get("game.place.act." + act.Id + ".title"), null, occ?.Student, body =>
            {
                body.Add(Text(res.Summary, "soc-fx-headline", "bold"));
                if (res.Chips.Count == 0) return;
                var chips = Box("pl-res-chips");
                foreach (string c in res.Chips)
                {
                    var chip = Box("pl-res-chip");
                    chip.EnableInClassList("warn", res.NegativeNote);
                    chip.Add(Text(c, "pl-res-chip-txt", "bold"));
                    chips.Add(chip);
                }
                body.Add(chips);
            }, () =>
            {
                if (!hasEvent) return;
                var ev = _overlay?.Q(className: "pl-ev-card");
                ev?.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(ev);
            }, tone: res.NegativeNote ? -1 : 1);
        }
    }
}
