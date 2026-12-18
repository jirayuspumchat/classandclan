using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ผังตึกเรียนและการเดินเข้าห้องคนอื่น (SchoolRoomsSystem)
    /// ผังตึก: แถบเลือกชั้น ม.1 ถึง ม.6 แล้ว Grid ห้อง 1 ถึง 15 บอกนิสัยห้องและสภาพห้อง แตะห้องเพื่อเดินเข้าไป
    /// หน้าห้อง: ภาพห้อง สภาพห้องเทียบกับห้องตัวเอง ครูประจำชั้น เงินกองกลาง ท่าทีของห้องต่อผู้เล่น
    /// ของประจำห้อง คนที่อยู่ในห้องตอนนี้ เรื่องล่าสุดในห้อง และปุ่มดูของในห้อง (ใช้หน้าสิ่งของเดียวกับห้องตัวเอง)
    /// </summary>
    public sealed partial class PlaceView
    {
        VisualElement _campusOverlay, _visitOverlay;
        int _campusGrade = -1, _visitIndex = -1;
        /// <summary>ชื่อหัวหน้าสิ่งของเมื่อเปิดจากห้องคนอื่น (null = ห้องของคุณ)</summary>
        string _itemsTitle;
        Action _renderVisit;

        static string RoomsText(string key, params object[] args) => Loc.Format("game.rooms." + key, args);

        static string TileTier(int score) => score >= 70 ? "" : score >= 50 ? "mid" : score >= 35 ? "warn" : "bad";

        // ---------- การ์ดทางเข้าในหน้าโรงเรียน ----------

        VisualElement BuildCampusCard()
        {
            var card = Box("pl-card", "pl-accent-classroom");
            card.name = "pl-card-campus";
            var body = Box("pl-card-body");
            var titleRow = Box("pl-card-title-row");
            var iconDot = Box("pl-card-icon-dot");
            var ic = Icon(LineIconKind.School, "pl-card-icon");
            ic.emphasized = true;
            iconDot.Add(ic);
            titleRow.Add(iconDot);
            var nameCol = Box("pl-card-name-col");
            nameCol.Add(Text(RoomsText("map.title"), "pl-card-title", "bold"));
            titleRow.Add(nameCol);
            var go = Box("pl-card-go");
            go.Add(Icon(LineIconKind.ChevronRight, "pl-card-go-icon"));
            titleRow.Add(go);
            body.Add(titleRow);
            body.Add(Text(RoomsText("map.desc", Math.Max(0, (_state.world?.rooms?.Count ?? 1) - 1)), "pl-card-desc"));
            card.Add(body);
            Tap(card, OpenCampusMap, SfxId.SheetOpen);
            return card;
        }

        // ---------- ผังตึก ----------

        void CloseCampus()
        {
            CloseVisit();
            _campusOverlay?.RemoveFromHierarchy();
            _campusOverlay = null;
        }

        void OpenCampusMap()
        {
            if (_overlayHost == null || _state?.world?.rooms == null) return;
            CloseCampus();
            SchoolRoomsSystem.EnsureAll(_state);
            var myRoom = PlaceSystem.SafeMyRoom(_state);
            if (_campusGrade < 1) _campusGrade = myRoom?.grade ?? 1;

            var scrim = _campusOverlay = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-campus-map";
            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "pl-place-sheet");
            var head = Box("soc-page-head");
            var title = Box("soc-page-title");
            title.Add(Text(RoomsText("map.title"), "soc-page-title-txt", "bold"));
            head.Add(title);
            var close = Box("gm-sheet-icon-btn");
            close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(close, () => { SfxPlayer.Play(SfxId.SheetClose); CloseCampus(); });
            head.Add(close);
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) CloseCampus(); });
            sheet.Add(head);
            sheet.Add(Text(RoomsText("map.hint", SchoolRoomsSystem.EnterEnergy), "ri-summary", "bold"));

            // แถบเลือกชั้น 6 ปุ่มกว้างเท่ากัน อยู่กึ่งกลาง ไม่ต้องเลื่อน
            var pills = Box("cm-grade-row");
            sheet.Add(pills);
            var body = VerticalScroll("soc-page-body");
            sheet.Add(body);
            scrim.Add(sheet);
            _overlayHost.Add(scrim);

            var grades = _state.world.rooms.Where(r => r != null).Select(r => r.grade).Distinct().OrderBy(g => g).ToList();
            void Render()
            {
                for (int i = 0; i < pills.childCount; i++)
                    pills[i].EnableInClassList("primary", i < grades.Count && grades[i] == _campusGrade);
                body.Clear();
                body.Add(BuildResourceBar(compact: true));
                var tiles = new List<VisualElement>();
                var rooms = _state.world.rooms;
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (rooms[i] == null || rooms[i].grade != _campusGrade) continue;
                    tiles.Add(RoomTile(i));
                }
                AddGrid(body, tiles);
            }
            foreach (int g in grades)
            {
                int grade = g;
                var pill = Box("ri-button", "cm-grade");
                pill.Add(Text(Loc.Format("game.people.grade_short", grade, grade + 6), "ri-label", "bold"));
                Tap(pill, () => { _campusGrade = grade; Render(); }, SfxId.Tab);
                pills.Add(pill);
            }
            Render();
        }

        VisualElement RoomTile(int index)
        {
            var room = _state.world.rooms[index];
            var inv = SchoolRoomsSystem.Get(_state, index);
            bool mine = index == _state.world.playerRoom;
            var own = RoomItemSystem.EnsureOwn(_state);
            bool rival = !mine && (own?.rivalRoom == index || inv?.rivalRoom == _state.world.playerRoom);
            int score = SchoolRoomsSystem.Score(_state, index);
            var vibe = SchoolRoomsCatalog.Vibe(inv?.vibe);

            var tile = Box("ri-tile", "cm-tile");
            tile.name = "cm-room-" + index;
            tile.EnableInClassList("mine", mine);
            if (mine || rival)
            {
                var tag = Box("cm-tag", mine ? "mine" : "rival");
                tag.pickingMode = PickingMode.Ignore;
                tag.Add(Text(RoomsText(mine ? "map.mine" : "map.rival"), "cm-tag-txt", "bold"));
                tile.Add(tag);
            }
            // หน้าครูประจำชั้นในวงกลม (ห้องที่ไม่มีครูที่มีชื่อใช้ไอคอนนิสัยห้องแทน) ห้ามใส่ opacity บนช่องที่มี ChibiView
            var teacher = SchoolRoomsSystem.Homeroom(_state, room);
            var circle = Box("ri-tile-circle", "cm-face");
            if (teacher != null)
            {
                var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, teacher) };
                chibi.pickingMode = PickingMode.Ignore;
                chibi.AddToClassList("cm-face-chibi");
                circle.Add(chibi);
            }
            else
            {
                var ic = Icon(vibe.Icon, "ri-tile-icon");
                ic.emphasized = true;
                circle.Add(ic);
            }
            tile.Add(circle);
            tile.Add(Text(GameText.RoomLabel(room), "ri-tile-name", "bold"));
            if (teacher != null) tile.Add(Text(GameText.TeacherName(teacher), "cm-teacher", "medium"));
            var word = Text(RoomsText("map.tile", RoomsText("vibe." + vibe.Id), score), "ri-tile-word", "medium");
            word.EnableInClassList("warn", score < 35);
            tile.Add(word);
            var bar = Box("ri-tile-bar");
            var tier = TileTier(score);
            var fill = string.IsNullOrEmpty(tier) ? Box("ri-tile-fill") : Box("ri-tile-fill", tier);
            fill.style.width = Length.Percent(Math.Max(0, Math.Min(100, score)));
            bar.Add(fill);
            tile.Add(bar);
            Tap(tile, () =>
            {
                if (mine)
                {
                    CloseCampus();
                    var place = PlaceCatalog.FindPlace(PlaceCatalog.PlaceClassroom);
                    if (place != null) OpenPlaceModal(place);
                    return;
                }
                TryEnterRoom(index);
            });
            return tile;
        }

        void TryEnterRoom(int index)
        {
            var enc = SchoolRoomsSystem.Enter(_state, index, out string err);
            if (err != null)
            {
                _toast?.Invoke(Loc.Format(err, SchoolRoomsSystem.EnterEnergy));
                return;
            }
            SfxPlayer.Play(SfxId.SheetOpen);
            _onStateChanged?.Invoke();
            OpenVisit(index);
            if (enc != null)
                SocialModals.OpenRoomEncounter(_overlayHost, _state, enc, () =>
                {
                    _onStateChanged?.Invoke();
                    _renderVisit?.Invoke();
                });
        }

        // ---------- หน้าห้อง ----------

        void CloseVisit()
        {
            CloseAllRoomItems();
            SchoolRoomsSystem.Leave(_state);
            _renderVisit = null;
            _visitIndex = -1;
            _visitOverlay?.RemoveFromHierarchy();
            _visitOverlay = null;
        }

        /// <summary>หน้าสิ่งของปิดแล้ว: ถ้าเปิดจากห้องคนอื่น กลับไปหน้าห้องนั้นพร้อมข้อมูลใหม่</summary>
        void AfterItemsClosed()
        {
            bool fromVisit = RoomItemSystem.Visiting(_state);
            SchoolRoomsSystem.Leave(_state);
            _itemsTitle = null;
            if (fromVisit) _renderVisit?.Invoke();
        }

        void OpenVisit(int index)
        {
            CloseVisit();
            _visitIndex = index;
            var room = _state.world.rooms[index];
            string label = GameText.RoomLabel(room);

            var scrim = _visitOverlay = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-room-visit";
            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "pl-place-sheet", "pl-accent-classroom");
            var head = Box("soc-page-head");
            var back = Box("gm-sheet-icon-btn", "back");
            back.Add(Icon(LineIconKind.ChevronLeft, "gm-sheet-icon"));
            Tap(back, () => { SfxPlayer.Play(SfxId.SheetClose); CloseVisit(); });
            head.Add(back);
            var title = Box("soc-page-title");
            title.Add(Text(label, "soc-page-title-txt", "bold"));
            head.Add(title);
            var close = Box("gm-sheet-icon-btn");
            close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(close, () => { SfxPlayer.Play(SfxId.SheetClose); CloseCampus(); });
            head.Add(close);
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) CloseVisit(); });
            sheet.Add(head);
            var body = VerticalScroll("soc-page-body");
            sheet.Add(body);
            scrim.Add(sheet);
            _overlayHost.Add(scrim);

            void Render()
            {
                if (_visitOverlay == null) return;
                var offset = body.scrollOffset;
                body.Clear();
                var inv = SchoolRoomsSystem.Get(_state, index);
                if (inv == null) return;
                int score = SchoolRoomsSystem.Score(_state, index);
                var tier = PlaceCatalog.TierOf(score);
                var vibe = SchoolRoomsCatalog.Vibe(inv.vibe);
                body.Add(BuildResourceBar(compact: true));

                var hero = Box("pl-sheet-hero");
                hero.Add(new PlaceBackdropView(PlaceCatalog.PlaceClassroom, score, room.kind, inv));
                var topRow = Box("pl-card-overlay-top");
                var condPill = Box("pl-cond-pill", TierClass(tier));
                condPill.Add(Text(Loc.Format("game.place.cond_short", score), "pl-cond-pill-txt", "bold"));
                topRow.Add(condPill);
                hero.Add(topRow);
                body.Add(hero);

                // นิสัยห้อง (ประโยคเดียว ไม่มีป้ายชื่อ)
                var perk = Box("pl-perk-banner");
                perk.Add(Text(RoomsText("vibe." + vibe.Id + ".desc"), "pl-perk-txt", "medium"));
                body.Add(perk);

                // สภาพห้องกับปุ่มดูของในห้อง (ของประจำห้องอยู่ในหน้าดูของ)
                var box = Box("pl-cond-box", TierClass(tier));
                var top = Box("pl-cond-box-top");
                top.Add(Text(Loc.Get("game.room.condition"), "pl-cond-box-lbl", "bold"));
                top.Add(Text(Loc.Format("game.place.cond_full", score, TierLabel(tier)), "pl-cond-box-val", "bold"));
                box.Add(top);
                var track = Box("pl-cond-track");
                var fill = Box("pl-cond-fill", TierClass(tier));
                fill.style.width = Length.Percent(Math.Max(0, Math.Min(100, score)));
                track.Add(fill);
                box.Add(track);
                var open = Box("ri-button", "primary");
                open.Add(Text(RoomsText("visit.open", inv.items.Count + (inv.decor?.Count ?? 0)), "ri-label", "bold"));
                Tap(open, () =>
                {
                    SchoolRoomsSystem.Focus(_state, index);
                    _itemsTitle = RoomsText("items.title", label);
                    OpenRoomItems(inv);
                });
                box.Add(open);
                body.Add(box);

                // คนที่อยู่ในห้องตอนนี้
                var present = SchoolRoomsSystem.Present(_state, index);
                if (present.Count > 0)
                {
                    var occHead = Box("pl-occ-head");
                    occHead.Add(Text(RoomsText("visit.occ_head"), "pl-occ-title", "bold"));
                    occHead.Add(Text(RoomsText("visit.occ_hint"), "pl-occ-hint"));
                    body.Add(occHead);
                    foreach (var st in present)
                    {
                        var rel = PeopleSystem.FindStudentRelation(_state, st.id);
                        var occ = new PlaceOccupant(st, null, -1, false, false, rel != null && rel.starred, false,
                            rel != null && rel.known && rel.close >= 58,
                            "game.rooms.doing." + SchoolRoomsSystem.ActivityOf(_state, st, inv));
                        var row = Box("pl-occ-card");
                        var avWrap = Box("pl-occ-av");
                        if (occ.IsStarred) avWrap.AddToClassList("starred");
                        var chibi = MakeHeadChibi(occ);
                        chibi.AddToClassList("pl-occ-chibi");
                        avWrap.Add(chibi);
                        row.Add(avWrap);
                        var info = Box("pl-occ-info");
                        var nameLine = Box("pl-occ-name-row");
                        nameLine.Add(Text(OccupantDisplayName(occ), "pl-occ-name", "bold"));
                        if (room.head == st.id)
                        {
                            var badge = Box("pl-occ-tag", "accent");
                            badge.Add(Text(RoomsText("visit.head"), "pl-occ-tag-txt", "bold"));
                            nameLine.Add(badge);
                        }
                        info.Add(nameLine);
                        info.Add(Text(Loc.Get(occ.DoingKey), "pl-occ-doing"));
                        row.Add(info);
                        row.Add(Icon(LineIconKind.ChevronRight, "ri-opt-chev"));
                        var who = st;
                        Tap(row, () => _inspectStudent?.Invoke(who), SfxId.Select);
                        body.Add(row);
                    }
                }

                // เรื่องล่าสุดในห้อง
                body.Add(Text(RoomsText("notes.head"), "ri-sec-head", "bold"));
                var notes = Box("ri-note", "cm-notes");
                if (inv.notes == null || inv.notes.Count == 0)
                    notes.Add(Text(RoomsText("notes.none"), "ri-note-txt"));
                else
                    foreach (var n in inv.notes)
                    {
                        var line = Box("ri-dmg-row");
                        line.Add(Icon(LineIconKind.Info, "ri-dmg-icon"));
                        line.Add(Text(SchoolRoomsSystem.NoteText(_state, n), "ri-dmg-txt", "medium"));
                        notes.Add(line);
                    }
                body.Add(notes);
                body.schedule.Execute(() => body.scrollOffset = offset);
            }
            _renderVisit = Render;
            Render();
        }

        // ---------- ของประจำห้อง: ช่องหนึ่งในหน้าสิ่งของ (ทั้งห้องตัวเองและห้องคนอื่น) ----------

        /// <summary>index ของห้องใน World.rooms จากของในห้อง</summary>
        int RoomIndexOf(RoomInventory inv) => inv == null ? -1 : _state.world.rooms.FindIndex(r => r != null && r.id == inv.roomId);

        static string DecorTier(int c) => c < 15 ? "bad" : c < 35 ? "warn" : c >= 60 ? "good" : "mid";
        string DecorWord(int c) => RoomsText("decor.state." + (c >= 70 ? 0 : c >= 35 ? 1 : 2));

        VisualElement DecorTile(int index, RoomDecorRuntime d, Action rerender)
        {
            var def = SchoolRoomsCatalog.DecorOf(d.id);
            var tile = Box("ri-tile");
            var circle = Box("ri-tile-circle");
            var ic = Icon(def.Icon, "ri-tile-icon");
            ic.emphasized = true;
            circle.Add(ic);
            tile.Add(circle);
            tile.Add(Text(RoomsText("decor." + d.id), "ri-tile-name", "bold"));
            var w = Text(RoomText("cond.tile", DecorWord(d.condition), d.condition), "ri-tile-word", "medium");
            w.EnableInClassList("warn", d.condition < 35);
            tile.Add(w);
            var bar = Box("ri-tile-bar");
            var tier = DecorTier(d.condition);
            var fill = tier == "good" ? Box("ri-tile-fill") : Box("ri-tile-fill", tier);
            fill.style.width = Length.Percent(Math.Max(0, Math.Min(100, d.condition)));
            bar.Add(fill);
            tile.Add(bar);
            string id = d.id;
            Tap(tile, () => OpenDecorCard(index, id, rerender));
            return tile;
        }

        /// <summary>การ์ดของประจำห้อง หน้าตาเดียวกับการ์ดสิ่งของ: รูป ชื่อ แถบสภาพ แล้วแถวใช้ของ</summary>
        void OpenDecorCard(int index, string decorId, Action rerender)
        {
            var inv = SchoolRoomsSystem.Get(_state, index);
            var d = inv?.decor?.Find(z => z.id == decorId);
            var def = SchoolRoomsCatalog.DecorOf(decorId);
            if (d == null || def == null) return;
            _itemCard?.RemoveFromHierarchy();
            _shownTrace = null;
            _walkAway = null;
            string name = RoomsText("decor." + decorId);

            var scrim = _itemCard = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-room-item-card";
            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "ri-item-sheet");
            sheet.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) CloseItemCard(); });
            var head = Box("soc-page-head");
            head.Add(Box("soc-page-title"));
            var close = Box("gm-sheet-icon-btn");
            close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(close, CloseItemCard);
            head.Add(close);
            sheet.Add(head);
            var body = VerticalScroll("ri-item-body");
            sheet.Add(body);

            var hero = Box("ri-hero");
            var circle = Box("ri-hero-circle");
            var ic = Icon(def.Icon, "ri-hero-icon");
            ic.emphasized = true;
            circle.Add(ic);
            hero.Add(circle);
            hero.Add(Text(name, "ri-hero-name", "bold"));
            string tier = DecorTier(d.condition);
            var condWrap = Box("ri-cond-wrap");
            var condHead = Box("ri-cond-row");
            var word = Text(DecorWord(d.condition), "ri-cond-word", "bold");
            word.AddToClassList(tier);
            condHead.Add(word);
            var num = Text(RoomText("cond.num", d.condition), "ri-cond-num", "bold");
            num.AddToClassList(tier);
            condHead.Add(num);
            condWrap.Add(condHead);
            var condBar = Box("ri-cond-bar");
            var condFill = Box("ri-cond-fill", tier);
            condFill.style.width = Length.Percent(Math.Max(0, Math.Min(100, d.condition)));
            condBar.Add(condFill);
            condWrap.Add(condBar);
            hero.Add(condWrap);
            body.Add(hero);

            string why = SchoolRoomsSystem.DecorBlocker(_state, index, decorId);
            var badges = Box("ri-chip-row");
            badges.Add(CostBadge(LineIconKind.Bolt, def.Energy > 0 ? "-" + def.Energy : "0", def.Energy > 0 ? "energy" : "free"));
            if (def.Happiness > 0) badges.Add(FxBadge(LineIconKind.Smile, "lime"));
            if (def.Fatigue < 0) badges.Add(FxBadge(LineIconKind.Moon, "sea"));
            if (def.Conduct > 0) badges.Add(FxBadge(LineIconKind.Shield, "mint"));
            if (def.Popularity > 0) badges.Add(FxBadge(LineIconKind.Star, "money"));
            if (def.Care > 0) badges.Add(FxBadge(LineIconKind.Check, "mint"));
            Option(body, RoomsText("decor.act." + decorId), null, why != null ? Loc.Get(why) : null,
                () => RunDecor(index, decorId, name, rerender), badges);

            scrim.Add(sheet);
            _overlayHost.Add(scrim);
        }

        void RunDecor(int index, string decorId, string name, Action rerender)
        {
            var o = SchoolRoomsSystem.UseDecor(_state, index, decorId);
            if (!o.Ok)
            {
                _toast?.Invoke(Loc.Get(SchoolRoomsSystem.DecorBlocker(_state, index, decorId) ?? "game.room.why.none"));
                return;
            }
            SfxPlayer.Play(SfxId.Positive);
            var tiles = new List<VisualElement>();
            void Delta(LineIconKind icon, string label, int delta, bool lowerIsGood = false)
            {
                if (delta == 0) return;
                tiles.Add(SocialModals.StatTile(icon, label, (delta > 0 ? "+" : "-") + Math.Abs(delta), lowerIsGood ? delta < 0 : delta > 0));
            }
            Delta(LineIconKind.Smile, Loc.Get("game.stat.happiness"), o.Happiness);
            Delta(LineIconKind.Star, Loc.Get("game.stat.popularity"), o.Popularity);
            Delta(LineIconKind.Shield, Loc.Get("game.stat.conduct"), o.Conduct);
            Delta(LineIconKind.Bolt, Loc.Get("game.stat.energy"), o.Energy);
            if (o.Condition > 0) Delta(LineIconKind.Wrench, RoomText("fx.condition"), o.Condition);
            string headline = RoomsText("decor.res." + decorId);
            string note = o.Worn ? RoomsText("decor.worn", name)
                : o.Attitude > 0 ? RoomsText("decor.liked") : o.Attitude < 0 ? RoomsText("decor.disliked") : null;
            ShowResult(name, headline, tiles, () => AfterAction(rerender), note: note);
        }
    }
}
