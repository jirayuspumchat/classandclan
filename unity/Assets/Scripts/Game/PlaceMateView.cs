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
                bool solo = !CommonRoomSystem.IsCommon(place.Id) || place.Id == PlaceCatalog.PlaceLibrary;
                if (_state.Me != null && solo) mine.Add(MateRow(place, null, Toggle, animate));
                // ห้องพักครู: ครูในชั้นที่ไม่ได้สอนผู้เล่นรวมอยู่ในกลุ่มที่พับได้ท้ายรายชื่อ
                var others = place.Id == PlaceCatalog.PlaceTeachersRoom ? StaffRoomSystem.Desks(_state).Where(d => d.Other).ToList() : new List<StaffDesk>();
                foreach (var occ in occupants)
                {
                    if (occ.IsTeacher && others.Exists(d => d.Teacher.id == occ.Teacher.id)) continue;
                    if (occ.IsStudent) list.Add(MateRow(place, occ, Toggle, animate));
                    else if (CommonRoomSystem.IsCommon(place.Id)) list.Add(TeacherRow(place, occ, Toggle, animate));
                }
                if (place.Id != PlaceCatalog.PlaceTeachersRoom) return;
                AddAwayDesks(list, false, Toggle, animate);
                if (others.Count == 0) return;
                bool inside = others.Exists(d => _openMateKey == "t:" + d.Teacher.id || _openMateKey == "away:" + d.Teacher.id);
                bool unfolded = _othersOpen || inside;
                list.Add(OthersHead(others, unfolded, () =>
                {
                    _othersOpen = !unfolded;
                    if (inside) _openMateKey = null;
                    Render(false);
                }));
                if (!unfolded) return;
                foreach (var occ in occupants)
                    if (occ.IsTeacher && others.Exists(d => d.Teacher.id == occ.Teacher.id)) list.Add(TeacherRow(place, occ, Toggle, animate));
                AddAwayDesks(list, true, Toggle, animate);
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

        /// <summary>ป้ายหน้าที่ของครูในห้องนี้ เช่น ครูบรรณารักษ์ · ว่าง = ไม่มีหน้าที่ประจำห้อง</summary>
        static string TeacherRole(PlaceDef place)
            => place.Id == PlaceCatalog.PlaceLibrary ? Loc.Get("game.lib.role_teacher")
            : place.Id == PlaceCatalog.PlaceLab ? LabText("role_teacher") : "";

        /// <summary>แถวครูในห้องส่วนกลาง: แตะชื่อหรือปุ่มคุยเพื่อเปิดการ์ดครู · ห้องที่มีกิจกรรมกับครูมีปุ่มกางเมนูด้วย</summary>
        VisualElement TeacherRow(PlaceDef place, PlaceOccupant occ, Action<string> toggle, bool animate)
        {
            bool hasMenu = place.Actions.Any(a => PlaceNeedsPerson(a, occ));
            bool open = hasMenu && _openMateKey == occ.Key;
            var card = Box("pl-mate");
            card.name = "pl-mate-" + occ.Key.Replace(':', '-');
            card.EnableInClassList("open", open);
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
            // ห้องพักครู: บอกวิชาที่สอนหรือตำแหน่ง ห้องอื่นบอกหน้าที่ประจำห้อง
            string role = place.Id == PlaceCatalog.PlaceTeachersRoom ? DeskRole(occ) : TeacherRole(place);
            if (role.Length > 0)
            {
                var badge = Box("pl-occ-tag");
                badge.Add(Text(role, "pl-occ-tag-txt", "bold"));
                nameLine.Add(badge);
            }
            info.Add(nameLine);
            info.Add(Text(TeacherDoing(place, occ), "pl-occ-doing"));
            person.Add(info);
            Tap(person, () => _inspectTeacher?.Invoke(occ.Teacher), SfxId.Select);
            row.Add(person);
            var talk = Box("pl-mate-btn", "talk");
            talk.tooltip = Loc.Get("game.place.mate.talk");
            talk.Add(Icon(LineIconKind.MateTalk, "pl-mate-btn-icon"));
            Tap(talk, () => _inspectTeacher?.Invoke(occ.Teacher), SfxId.Select);
            row.Add(talk);
            if (hasMenu) row.Add(ActivityButton(open, () => toggle(occ.Key)));
            card.Add(row);
            if (open)
                card.Add(OpenMenu(animate, menu =>
                {
                    if (place.Id == PlaceCatalog.PlaceTeachersRoom) AddDeskNotes(menu, occ.Teacher);
                    int notes = menu.childCount;
                    FillPlaceActs(menu, place, occ);
                    if (notes > 0 && menu.childCount == notes) menu.Add(Text(Loc.Get("game.place.mate.done"), "pl-mate-note"));
                }));
            return card;
        }

        /// <summary>ปุ่ม "กิจกรรม" ท้ายแถว ลูกศรชี้ขึ้นเมื่อเมนูกางอยู่</summary>
        static VisualElement ActivityButton(bool open, Action toggle)
        {
            var act = Box("pl-mate-btn", "act");
            act.name = "pl-mate-act";
            act.tooltip = Loc.Get("game.place.mate.activity");
            act.Add(Icon(LineIconKind.MateActivity, "pl-mate-btn-icon"));
            var chev = Icon(LineIconKind.ChevronDown, "pl-mate-btn-chev");
            if (open) chev.style.rotate = new Rotate(180f);
            act.Add(chev);
            Tap(act, toggle, SfxId.Select);
            return act;
        }

        static VisualElement OpenMenu(bool animate, Action<VisualElement> fill)
        {
            var menu = Box("pl-mate-menu");
            fill(menu);
            if (menu.childCount == 0) menu.Add(Text(Loc.Get("game.place.mate.done"), "pl-mate-note"));
            if (!animate) return menu;
            menu.style.opacity = 0;
            Tween.Run(menu, 0.18f, Easing.OutCubic, t =>
            {
                menu.style.opacity = t;
                menu.style.translate = new Translate(0, -8f * (1f - t));
            });
            return menu;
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
            row.Add(ActivityButton(open, () => toggle(key)));
            card.Add(row);
            if (open) card.Add(OpenMenu(animate, menu => FillMateMenu(menu, place, occ)));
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

        /// <summary>กิจกรรมของสถานที่: แถวของคนอื่นขึ้นเฉพาะอย่างที่ทำกับคนนั้น แถวผู้เล่น (occ = null) ขึ้นเฉพาะอย่างที่ทำคนเดียว</summary>
        void FillPlaceActs(VisualElement menu, PlaceDef place, PlaceOccupant occ)
        {
            foreach (var act in place.Actions)
            {
                if (occ == null ? act.Target != PlaceActionTarget.None : !PlaceNeedsPerson(act, occ)) continue;
                if (PlaceSystem.DoneThisTurn(_state, act, occ) || (occ?.Teacher != null && HideStaffAct(act, occ))) continue;
                var captured = act;
                string why = PlaceSystem.CanRun(_state, act, occ, out string reason) ? null : Loc.Get(reason);
                if (why == null && (act.Id == PlaceCatalog.ActClassroomTutor || act.Id == PlaceCatalog.ActLibraryPeerTutor))
                    menu.Add(Text(Loc.Format("game.place.tutor_subject", SubjectText(StudyPlan.RoomTutorSubject(_state, occ.Student))), "pl-mate-note"));
                Option(menu, PlaceActTitle(act, occ), null, why,
                    () => RunPlaceAct(place, captured, occ), PlaceActBadges(captured, occ));
            }
        }

        void FillMateMenu(VisualElement menu, PlaceDef place, PlaceOccupant occ)
        {
            FillPlaceActs(menu, place, occ);
            bool library = place.Id == PlaceCatalog.PlaceLibrary, lab = place.Id == PlaceCatalog.PlaceLab;
            if (occ == null)
            {
                AddReadOptions(menu, library);
                if (menu.childCount == 0) menu.Add(Text(Loc.Get(library ? "game.lib.me_empty" : "game.place.mate.done"), "pl-mate-note"));
                return;
            }
            AddBookFriendOptions(menu, occ.Student, library);

            if (library || lab) CommonRoomSystem.Enter(_state, place.Id);
            else SchoolRoomsSystem.Leave(_state);
            var inv = RoomItemSystem.EnsureOwn(_state, place.Id);
            var options = library ? RoomMateSystem.LibraryOptions(_state, occ.Student, occ.DoingKey)
                : lab ? RoomMateSystem.LabOptions(_state, occ.Student, occ.DoingKey) : RoomMateSystem.Options(_state, occ.Student);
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
                Option(menu, Loc.Get(RoomDamageCatalog.InteractKey(opt.Def)), null, why != null ? Loc.Get(why) : null,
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
                case PlaceCatalog.ActLabPairTrain:
                    row.Add(FxBadge(LineIconKind.Book, "sea"));
                    row.Add(FxBadge(LineIconKind.Trophy, "mint"));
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
            string title = PlaceActTitle(act, occ);
            var res = PlaceSystem.Run(_state, act.Id, occ);
            if (!res.Ok) { _toast?.Invoke(res.Summary); return; }
            bool hasEvent = PlaceEventSystem.HasPendingAt(_state, place.Id);
            SfxPlayer.Play(res.NegativeNote ? SfxId.None : SfxId.Positive);
            _lastResult = null;
            _onStateChanged?.Invoke();
            Refresh();
            SocialModals.OpenResultCard(_overlayHost, _state, title, null, occ?.Student, body =>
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
                if (place.Id == PlaceCatalog.PlaceTeachersRoom) ShowLibraryNotice();
                if (!hasEvent) return;
                var ev = _overlay?.Q(className: "pl-ev-card");
                ev?.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(ev);
            }, tone: res.NegativeNote ? -1 : 1);
        }
    }
}
