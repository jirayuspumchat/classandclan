using System;
using System.Collections.Generic;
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
    /// หน้าแท็บ "สถานที่" (2 Section: โรงเรียน / นอกโรงเรียน)
    /// Phase 1.1 + 1.2: ภาพพื้นหลังเวกเตอร์ประจำสถานที่, แถบตัวละคร Chibi ที่อยู่ในสถานที่ตอนนี้, เลือกจับคู่ทำกิจกรรม และเปิดดูโปรไฟล์ได้ทันที
    /// </summary>
    public sealed partial class PlaceView
    {
        readonly GameState _state;
        readonly VisualElement _overlayHost;
        readonly Action<Teacher> _inspectTeacher;
        readonly Action<Student> _inspectStudent;
        readonly Action<string> _toast;
        readonly Action _onStateChanged;
        readonly VisualElement _page;

        VisualElement _overlay;
        string _openPlaceId;
        string _selectedOccupantKey;
        PlaceActionResult _lastResult;
        bool _animateResult;
        bool _animateEvent;

        public PlaceView(
            GameState state,
            VisualElement overlayHost,
            Action<Teacher> inspectTeacher,
            Action<Student> inspectStudent,
            Action<string> toast,
            Action onStateChanged)
        {
            _state = state;
            _overlayHost = overlayHost;
            _inspectTeacher = inspectTeacher;
            _inspectStudent = inspectStudent;
            _toast = toast;
            _onStateChanged = onStateChanged;
            _page = Box("gm-page", "pl-page");
            _page.name = "gm-page-places";
        }

        public VisualElement Build()
        {
            Refresh();
            return _page;
        }

        public void Refresh()
        {
            PlaceSystem.Ensure(_state);
            StudyPlan.Ensure(_state);
            StudyPlan.RefreshStudyEnergy(_state);
            _page.Clear();

            string section = _state.places.activeSection;
            if (section != PlaceCatalog.SectionSchool && section != PlaceCatalog.SectionOutside)
                section = PlaceCatalog.SectionSchool;

            // 1. สวิตช์เลือก 2 Section: โรงเรียน / นอกโรงเรียน
            var modes = Box("gm-people-modes", "pl-sections");
            AddSectionBtn(modes, PlaceCatalog.SectionSchool, LineIconKind.School, Loc.Get("game.place.section.school"), section == PlaceCatalog.SectionSchool);
            AddSectionBtn(modes, PlaceCatalog.SectionOutside, LineIconKind.PlaceCity, Loc.Get("game.place.section.outside"), section == PlaceCatalog.SectionOutside);
            _page.Add(modes);

            // 2. แถบทรัพยากรด่วน (พลังงานหลัก · พลังงานการเรียน · เงิน) + แถบบัฟวิชาการที่กำลังทำงานอยู่
            _page.Add(BuildResourceBar(compact: false));
            var buffStrip = BuildActiveBuffStrip();
            if (buffStrip != null) _page.Add(buffStrip);

            // 3. เนื้อหาหลักเลื่อนแนวตั้ง
            var scroll = VerticalScroll("pl-scroll");
            _page.Add(scroll);

            if (section == PlaceCatalog.SectionSchool)
                BuildSchoolSection(scroll);
            else
                BuildOutsideSection(scroll);

            // หากเปิดหน้าต่างสถานที่ค้างอยู่ ให้รีเฟรชเนื้อหาในหน้าต่างตามด้วย
            if (_overlay != null && !string.IsNullOrEmpty(_openPlaceId))
            {
                var openDef = PlaceCatalog.FindPlace(_openPlaceId);
                if (openDef != null) RenderModalContent(openDef, animate: false);
            }
        }

        /// <summary>ปุ่มย้อนกลับ: ปิดทีละชั้น หน้าห้องคนอื่น แล้วผังตึก แล้วหน้าต่างสถานที่</summary>
        public bool BackOverlay()
        {
            if (_overlay == null && _visitOverlay != null) { CloseVisit(); return true; }
            if (_overlay == null && _campusOverlay != null) { CloseCampus(); return true; }
            return CloseOverlay();
        }

        public bool CloseOverlay()
        {
            CloseAllRoomItems();
            bool campus = _campusOverlay != null || _visitOverlay != null;
            CloseCampus();
            if (_overlay == null) return campus;
            var ov = _overlay;
            _overlay = null;
            _openPlaceId = null;
            _selectedOccupantKey = null;
            _lastResult = null;
            ov.RemoveFromHierarchy();
            return true;
        }

        void AddSectionBtn(VisualElement host, string sectionId, LineIconKind iconKind, string label, bool active)
        {
            var btn = Box("gm-people-mode-btn", "pl-section-btn");
            btn.name = "pl-sec-" + sectionId;
            btn.EnableInClassList("selected", active);
            var ic = Icon(iconKind, "gm-people-mode-icon");
            ic.emphasized = active;
            btn.Add(ic);
            btn.Add(Text(label, "gm-people-mode-label", active ? "bold" : "medium"));
            Tap(btn, () =>
            {
                if (_state.places.activeSection == sectionId) return;
                _state.places.activeSection = sectionId;
                Refresh();
            }, SfxId.Tab);
            host.Add(btn);
        }

        VisualElement BuildResourceBar(bool compact)
        {
            var p = _state.player;
            var st = _state.study;
            var bar = Box(compact ? "pl-res-bar-compact" : "pl-res-bar");

            AddResPill(bar, LineIconKind.Bolt, p.energy + "/" + p.energyMax, "pl-res-energy", sep: false);
            AddResPill(bar, LineIconKind.Book, st.studyEnergy + "/" + st.studyEnergyMax, "pl-res-study", sep: true);
            AddResPill(bar, LineIconKind.Coin, GameText.Number(p.money), "pl-res-money", sep: true);
            return bar;
        }

        static void AddResPill(VisualElement host, LineIconKind iconKind, string value, string accentClass, bool sep)
        {
            var pill = Box("pl-res-pill", accentClass);
            if (sep) pill.AddToClassList("sep");
            var ic = Icon(iconKind, "pl-res-icon");
            ic.emphasized = true;
            pill.Add(ic);
            pill.Add(Text(value, "pl-res-val", "bold"));
            host.Add(pill);
        }

        // ================= Section 1: โรงเรียน =================

        void BuildSchoolSection(VisualElement scroll)
        {
            var header = Box("pl-campus-head");
            var titleCol = Box("pl-campus-col");
            string schoolName = !string.IsNullOrEmpty(_state.world?.schoolName)
                ? _state.world.schoolName
                : Loc.Get("game.place.section.school");
            titleCol.Add(Text(schoolName, "pl-campus-name", "bold"));

            var myRoom = PlaceSystem.SafeMyRoom(_state);
            string roomTxt = myRoom != null ? GameText.RoomLabel(myRoom) : "";
            string dayTxt = _state.clock != null ? GameText.DayTitle(_state.clock.week, _state.clock.day) : "";
            string subTxt = !string.IsNullOrEmpty(roomTxt) && !string.IsNullOrEmpty(dayTxt)
                ? Loc.Format("game.place.campus_sub", roomTxt, dayTxt)
                : (!string.IsNullOrEmpty(roomTxt) ? roomTxt : dayTxt);
            titleCol.Add(Text(subTxt, "pl-campus-sub"));
            header.Add(titleCol);
            scroll.Add(header);

            foreach (var zone in PlaceCatalog.Zones)
            {
                if (!zone.Ready) continue;
                var places = PlaceCatalog.PlacesInZone(zone.Id);
                if (places.Count == 0) continue;

                var zHead = Box("pl-zone-head");
                var zIconWrap = Box("pl-zone-icon-wrap");
                var zIcon = Icon(zone.Icon, "pl-zone-icon");
                zIcon.emphasized = true;
                zIconWrap.Add(zIcon);
                zHead.Add(zIconWrap);

                var zMeta = Box("pl-zone-meta");
                zMeta.Add(Text(Loc.Get("game.place.zone." + zone.Id), "pl-zone-title", "bold"));
                zMeta.Add(Text(Loc.Get("game.place.zone." + zone.Id + ".sub"), "pl-zone-sub"));
                zHead.Add(zMeta);

                zHead.Add(Text(Loc.Format("game.place.count", places.Count), "pl-zone-count", "medium"));
                scroll.Add(zHead);

                foreach (var place in places)
                    scroll.Add(BuildPlaceCard(place));
            }

            // ส่วนพรีวิวโซนอื่น ๆ ในโรงเรียนที่กำลังจะเปิดเพิ่ม
            var upcomingWrap = Box("pl-upcoming-wrap");
            upcomingWrap.Add(Text(Loc.Get("game.place.upcoming.title"), "pl-upcoming-title", "bold"));
            upcomingWrap.Add(Text(Loc.Get("game.place.upcoming.desc"), "pl-upcoming-desc"));

            var grid = Box("pl-upcoming-grid");
            foreach (var zone in PlaceCatalog.Zones)
            {
                if (zone.Ready) continue;
                var chip = Box("pl-upcoming-chip");
                var ic = Icon(zone.Icon, "pl-upcoming-icon");
                chip.Add(ic);
                var col = Box("pl-upcoming-col");
                col.Add(Text(Loc.Get("game.place.zone." + zone.Id), "pl-upcoming-name", "bold"));
                col.Add(Text(Loc.Get("game.place.zone." + zone.Id + ".sub"), "pl-upcoming-sub"));
                chip.Add(col);
                grid.Add(chip);
            }
            upcomingWrap.Add(grid);
            scroll.Add(BuildCampusCard());
            scroll.Add(upcomingWrap);
        }

        VisualElement BuildPlaceCard(PlaceDef place)
        {
            int cond = PlaceSystem.BuildingCondition(_state, place);
            var tier = PlaceCatalog.TierOf(cond);
            var myRoom = PlaceSystem.SafeMyRoom(_state);
            string roomKind = myRoom != null ? myRoom.kind : "regular";
            var occupants = PlaceNpcPresence.GetOccupants(_state, place.Id);
            int openActs = PlaceSystem.AvailableActionsCount(_state, place);
            int visits = PlaceSystem.VisitCount(_state, place.Id);

            var card = Box("pl-card", place.AccentClass);
            card.name = "pl-card-" + place.Id;

            // ภาพพื้นหลังเวกเตอร์ประจำสถานที่ฝังมุมโค้งด้านใน
            var hero = Box("pl-card-hero");
            hero.Add(new PlaceBackdropView(place.Id, cond, roomKind, RoomItemSystem.EnsureOwn(_state, place.Id)));

            var topRow = Box("pl-card-overlay-top");
            var leftGroup = Box("pl-card-badge-group");

            if (cond >= 0)
            {
                var condPill = Box("pl-cond-pill", TierClass(tier));
                condPill.Add(Text(Loc.Format("game.place.cond_short", cond), "pl-cond-pill-txt", "bold"));
                leftGroup.Add(condPill);
            }
            else
            {
                string tagText = SpecialtyBadgeText(place);
                if (!string.IsNullOrEmpty(tagText))
                {
                    var specPill = Box("pl-spec-pill");
                    specPill.Add(Text(tagText, "pl-spec-pill-txt", "bold"));
                    leftGroup.Add(specPill);
                }
            }
            topRow.Add(leftGroup);

            bool hasEv = PlaceEventSystem.HasPendingAt(_state, place.Id);
            var actPill = Box("pl-avail-pill");
            actPill.EnableInClassList("done", !hasEv && openActs <= 0);
            actPill.EnableInClassList("event", hasEv);
            actPill.Add(Text(
                hasEv
                    ? Loc.Get("game.place.ev.badge")
                    : (openActs > 0
                        ? Loc.Format("game.place.acts_left", openActs)
                        : Loc.Get("game.place.acts_done")),
                "pl-avail-pill-txt",
                "bold"));
            topRow.Add(actPill);

            hero.Add(topRow);
            card.Add(hero);

            // เนื้อหาการ์ดด้านล่าง
            var body = Box("pl-card-body");
            var titleRow = Box("pl-card-title-row");

            var iconDot = Box("pl-card-icon-dot");
            var pIcon = Icon(place.Icon, "pl-card-icon");
            pIcon.emphasized = true;
            iconDot.Add(pIcon);
            titleRow.Add(iconDot);

            var nameCol = Box("pl-card-name-col");
            nameCol.Add(Text(PlaceDisplayName(place), "pl-card-title", "bold"));
            if (visits > 0)
                nameCol.Add(Text(Loc.Format("game.place.visits", visits), "pl-card-visits"));
            titleRow.Add(nameCol);

            var goCircle = Box("pl-card-go");
            goCircle.Add(Icon(LineIconKind.ChevronRight, "pl-card-go-icon"));
            titleRow.Add(goCircle);
            body.Add(titleRow);

            body.Add(Text(Loc.Get("game.place." + place.Id + ".desc"), "pl-card-desc"));

            // แถบแสดงตัวละคร Chibi ที่อยู่ในสถานที่นี้ตอนนี้ (ห้ามใส่ opacity < 1 บนคอนเทนเนอร์ที่มี ChibiView เด็ดขาดตาม icon-style.md)
            if (occupants.Count > 0)
                body.Add(BuildCardPresenceStrip(occupants));

            card.Add(body);
            Tap(card, () => OpenPlaceModal(place), SfxId.SheetOpen);
            return card;
        }

        VisualElement BuildCardPresenceStrip(List<PlaceOccupant> occupants)
        {
            var row = Box("pl-card-occ-row");
            var avatars = Box("pl-card-occ-avatars");
            int showAv = Math.Min(4, occupants.Count);
            bool anyRomantic = false;
            bool anyStarred = false;

            for (int i = 0; i < occupants.Count; i++)
            {
                if (occupants[i].IsRomantic) anyRomantic = true;
                if (occupants[i].IsStarred) anyStarred = true;
            }

            for (int i = 0; i < showAv; i++)
            {
                var occ = occupants[i];
                var avBox = Box("pl-mini-av");
                if (occ.IsRomantic) avBox.AddToClassList("romantic");
                else if (occ.IsStarred) avBox.AddToClassList("starred");
                else if (occ.IsTeacher) avBox.AddToClassList("teacher");

                var chibi = MakeHeadChibi(occ);
                chibi.AddToClassList("pl-mini-chibi");
                avBox.Add(chibi);
                avatars.Add(avBox);
            }
            row.Add(avatars);

            var names = new List<string>();
            int nameTake = Math.Min(2, occupants.Count);
            for (int i = 0; i < nameTake; i++)
                names.Add(OccupantDisplayName(occupants[i]));
            string summary = string.Join(", ", names);
            if (occupants.Count > nameTake)
                summary = Loc.Format("game.place.occ.more_summary", summary, occupants.Count - nameTake);
            else
                summary = Loc.Format("game.place.occ.summary", summary);

            row.Add(Text(summary, "pl-card-occ-txt", "medium"));

            if (anyRomantic || anyStarred)
            {
                var pin = Box("pl-occ-special-dot", anyRomantic ? "romantic" : "starred");
                var pinIc = Icon(anyRomantic ? LineIconKind.Heart : LineIconKind.Star, "pl-occ-special-icon");
                pinIc.emphasized = true;
                pin.Add(pinIc);
                row.Add(pin);
            }
            return row;
        }

        // ================= Section 2: นอกโรงเรียน =================

        void BuildOutsideSection(VisualElement scroll)
        {
            var card = Box("pl-outside-card");
            var hero = Box("pl-outside-hero");
            hero.Add(new PlaceBackdropView("outside_preview"));

            var badgeRow = Box("pl-card-overlay-top");
            var badge = Box("pl-spec-pill");
            badge.Add(Text(Loc.Get("game.place.outside.badge"), "pl-spec-pill-txt", "bold"));
            badgeRow.Add(badge);
            hero.Add(badgeRow);
            card.Add(hero);

            var body = Box("pl-outside-body");
            body.Add(Text(Loc.Get("game.place.outside.title"), "pl-outside-title", "bold"));
            body.Add(Text(Loc.Get("game.place.outside.desc"), "pl-outside-desc"));

            var spotList = Box("pl-outside-tags");
            string[] previewKeys =
            {
                "game.place.outside.spot_cafe",
                "game.place.outside.spot_mall",
                "game.place.outside.spot_tutor",
                "game.place.outside.spot_park",
                "game.place.outside.spot_home",
            };
            foreach (string key in previewKeys)
            {
                var tag = Box("pl-outside-tag");
                tag.Add(Text(Loc.Get(key), "pl-outside-tag-txt", "medium"));
                spotList.Add(tag);
            }
            body.Add(spotList);

            var backBtn = Box("pl-outside-btn");
            backBtn.Add(Icon(LineIconKind.School, "pl-outside-btn-icon"));
            backBtn.Add(Text(Loc.Get("game.place.outside.back_school"), "pl-outside-btn-txt", "bold"));
            Tap(backBtn, () =>
            {
                _state.places.activeSection = PlaceCatalog.SectionSchool;
                Refresh();
            }, SfxId.Tab);
            body.Add(backBtn);

            card.Add(body);
            scroll.Add(card);
        }

        // ================= หน้าต่างสถานที่ (ใช้กรอบ .gm-modal-scrim.sheet + .gm-person-sheet + .soc-page-head) =================

        void OpenPlaceModal(PlaceDef place)
        {
            if (place == null || _overlayHost == null) return;
            CloseOverlay();
            _openPlaceId = place.Id;
            _lastResult = null;

            var occupants = PlaceNpcPresence.GetOccupants(_state, place.Id);
            _selectedOccupantKey = occupants.Count > 0 ? occupants[0].Key : null;

            var scrim = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-place-modal";
            scrim.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == scrim)
                {
                    SfxPlayer.Play(SfxId.SheetClose);
                    CloseOverlay();
                }
            });
            _overlay = scrim;
            _overlayHost.Add(scrim);

            RenderModalContent(place, animate: true);
        }

        void RenderModalContent(PlaceDef place, bool animate)
        {
            if (_overlay == null || place == null) return;
            _overlay.Clear();

            PlaceSystem.Ensure(_state);
            StudyPlan.Ensure(_state);
            StudyPlan.RefreshStudyEnergy(_state);

            int cond = PlaceSystem.BuildingCondition(_state, place);
            var tier = PlaceCatalog.TierOf(cond);
            var myRoom = PlaceSystem.SafeMyRoom(_state);
            string roomKind = myRoom != null ? myRoom.kind : "regular";
            var occupants = PlaceNpcPresence.GetOccupants(_state, place.Id);

            PlaceOccupant selectedOcc = null;
            foreach (var occ in occupants)
                if (occ.Key == _selectedOccupantKey) { selectedOcc = occ; break; }
            if (selectedOcc == null && occupants.Count > 0)
            {
                selectedOcc = occupants[0];
                _selectedOccupantKey = selectedOcc.Key;
            }

            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "pl-place-sheet", place.AccentClass);

            // หัวหน้าต่างมาตรฐาน (.soc-page-head)
            var head = Box("soc-page-head");
            var titleWrap = Box("soc-page-title");
            titleWrap.style.marginLeft = 0;

            var av = Box("soc-page-av", "pl-sheet-av");
            var avIcon = Icon(place.Icon, "pl-sheet-av-icon");
            avIcon.emphasized = true;
            av.Add(avIcon);
            titleWrap.Add(av);
            titleWrap.Add(Text(PlaceDisplayName(place), "soc-page-title-txt", "bold"));
            head.Add(titleWrap);

            var closeBtn = Box("gm-sheet-icon-btn");
            closeBtn.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(closeBtn, () =>
            {
                SfxPlayer.Play(SfxId.SheetClose);
                CloseOverlay();
            }, SfxId.None);
            head.Add(closeBtn);
            sheet.Add(head);

            // เนื้อหาที่เลื่อนได้ (.soc-page-body)
            var body = VerticalScroll("soc-page-body");
            body.Add(BuildResourceBar(compact: true));
            var modalBuffs = BuildActiveBuffStrip();
            if (modalBuffs != null) body.Add(modalBuffs);

            // ภาพพื้นหลังประจำสถานที่ขนาดใหญ่
            var hero = Box("pl-sheet-hero");
            hero.Add(new PlaceBackdropView(place.Id, cond, roomKind, RoomItemSystem.EnsureOwn(_state, place.Id)));
            if (cond >= 0)
            {
                var topRow = Box("pl-card-overlay-top");
                var condPill = Box("pl-cond-pill", TierClass(tier));
                condPill.Add(Text(Loc.Format("game.place.cond_short", cond), "pl-cond-pill-txt", "bold"));
                topRow.Add(condPill);
                hero.Add(topRow);
            }
            body.Add(hero);

            body.Add(Text(Loc.Get("game.place." + place.Id + ".desc"), "pl-sheet-desc"));

            // กล่องสภาพอาคาร หรือ แบนเนอร์ความพิเศษของห้อง
            if (cond >= 0)
            {
                var condBox = Box("pl-cond-box", TierClass(tier));
                var condTop = Box("pl-cond-box-top");
                condTop.Add(Text(Loc.Get(place.Id == PlaceCatalog.PlaceClassroom ? "game.room.condition" : "game.place.cond_label"), "pl-cond-box-lbl", "bold"));
                condTop.Add(Text(Loc.Format("game.place.cond_full", cond, TierLabel(tier)), "pl-cond-box-val", "bold"));
                condBox.Add(condTop);

                var track = Box("pl-cond-track");
                var fill = Box("pl-cond-fill", TierClass(tier));
                fill.style.width = Length.Percent(cond);
                track.Add(fill);
                condBox.Add(track);

                condBox.Add(Text(TierEffectText(tier), "pl-cond-box-eff"));
                if (place.Id == PlaceCatalog.PlaceClassroom) AddRoomOverview(condBox);
                body.Add(condBox);
            }
            else if (place.Id == PlaceCatalog.PlaceLab)
            {
                int prepStep = _state.places.labPrepPoints % 3;
                var perk = Box("pl-perk-banner");
                perk.Add(Icon(LineIconKind.Trophy, "pl-perk-icon"));
                string perkMsg = (roomKind == "ep" || roomKind == "stem")
                    ? Loc.Format("game.place.lab.special_and_prep", Loc.Get("game.program." + roomKind), prepStep, 3)
                    : Loc.Format("game.place.lab.prep_status", prepStep, 3);
                perk.Add(Text(perkMsg, "pl-perk-txt", "medium"));
                body.Add(perk);
            }
            else if (place.Id == PlaceCatalog.PlaceTeachersRoom)
            {
                var hr = FindHomeroomTeacher();
                if (hr != null)
                {
                    var perk = Box("pl-perk-banner");
                    perk.Add(Icon(LineIconKind.User, "pl-perk-icon"));
                    perk.Add(Text(Loc.Format("game.place.teachers_room.homeroom", GameText.TeacherName(hr)), "pl-perk-txt", "medium"));
                    body.Add(perk);
                }
            }

            // แบนเนอร์สรุปผลลัพธ์หลังกดทำกิจกรรม
            if (_lastResult != null && _lastResult.Ok)
            {
                var resBox = Box("pl-result-banner");
                if (_lastResult.NegativeNote) resBox.AddToClassList("warn");
                resBox.Add(Text(_lastResult.Summary, "pl-result-summary", "medium"));
                if (_lastResult.Chips.Count > 0)
                {
                    var chips = Box("pl-result-chips");
                    foreach (string c in _lastResult.Chips)
                    {
                        var chip = Box("pl-result-chip");
                        chip.Add(Text(c, "pl-result-chip-txt", "bold"));
                        chips.Add(chip);
                    }
                    resBox.Add(chips);
                }
                body.Add(resBox);
                if (_animateResult)
                {
                    _animateResult = false;
                    resBox.style.opacity = 0;
                    Tween.Run(resBox, 0.22f, Easing.OutCubic, t =>
                    {
                        resBox.style.opacity = t;
                        resBox.style.translate = new Translate(0, 10f * (1f - t));
                    });
                }
            }

            // การ์ดอีเวนต์เฉพาะจุด (Phase 1.3) หากมีเหตุการณ์รอผู้เล่นตัดสินใจในสถานที่นี้
            if (PlaceEventSystem.HasPendingAt(_state, place.Id))
                body.Add(BuildPendingEventCard(place));

            // ส่วน NPC ที่อยู่ในสถานที่นี้ตอนนี้ (เลือกคู่ทำกิจกรรม + เปิดโปรไฟล์)
            if (occupants.Count > 0)
                body.Add(BuildModalOccupantsSection(place, occupants, selectedOcc));

            body.Add(Text(Loc.Get("game.place.actions_header"), "pl-actions-head", "bold"));

            foreach (var act in place.Actions)
            {
                var target = PlaceSystem.DefaultTargetFor(act, occupants, selectedOcc);
                body.Add(BuildActionCard(place, act, target));
            }

            sheet.Add(body);
            _overlay.Add(sheet);

            if (animate)
            {
                _overlay.style.opacity = 0;
                Tween.Run(sheet, 0.22f, Easing.OutCubic, t =>
                {
                    if (_overlay != null) _overlay.style.opacity = Mathf.Clamp01(t * 1.6f);
                    sheet.style.translate = new Translate(0, 48f * (1f - t));
                });
            }
        }

        VisualElement BuildModalOccupantsSection(PlaceDef place, List<PlaceOccupant> occupants, PlaceOccupant selectedOcc)
        {
            var wrap = Box("pl-occ-section");
            var headRow = Box("pl-occ-head");
            headRow.Add(Text(Loc.Format("game.place.occ.header", occupants.Count), "pl-occ-title", "bold"));
            headRow.Add(Text(Loc.Get("game.place.occ.tap_hint"), "pl-occ-hint"));
            wrap.Add(headRow);

            var list = Box("pl-occ-list");
            foreach (var occ in occupants)
            {
                bool isSel = selectedOcc != null && occ.Key == selectedOcc.Key;
                var row = Box("pl-occ-card");
                row.name = "pl-occ-" + occ.Key.Replace(':', '-');
                row.EnableInClassList("selected", isSel);

                // รูปหัว ChibiView (ห้ามมี opacity < 1 บน container นี้ตามกฎ icon-style.md)
                var avWrap = Box("pl-occ-av");
                if (occ.IsRomantic) avWrap.AddToClassList("romantic");
                else if (occ.IsStarred) avWrap.AddToClassList("starred");
                else if (occ.IsTeacher) avWrap.AddToClassList("teacher");

                var chibi = MakeHeadChibi(occ);
                chibi.AddToClassList("pl-occ-chibi");
                avWrap.Add(chibi);
                row.Add(avWrap);

                var info = Box("pl-occ-info");
                var nameLine = Box("pl-occ-name-row");
                nameLine.Add(Text(OccupantDisplayName(occ), "pl-occ-name", "bold"));

                string roleTag = OccupantRoleTag(occ);
                if (!string.IsNullOrEmpty(roleTag))
                {
                    var badge = Box("pl-occ-tag");
                    if (occ.IsRomantic) badge.AddToClassList("romantic");
                    else if (occ.IsHomeroom || occ.IsSeatmate) badge.AddToClassList("accent");
                    badge.Add(Text(roleTag, "pl-occ-tag-txt", "bold"));
                    nameLine.Add(badge);
                }
                info.Add(nameLine);

                if (!string.IsNullOrEmpty(occ.DoingKey))
                    info.Add(Text(Loc.Get(occ.DoingKey), "pl-occ-doing"));
                row.Add(info);

                // ปุ่มเปิดการ์ดโปรไฟล์เต็ม (PeopleView)
                if ((occ.IsStudent && _inspectStudent != null) || (occ.IsTeacher && _inspectTeacher != null))
                {
                    var profBtn = Box("pl-occ-profile-btn");
                    profBtn.Add(Icon(LineIconKind.User, "pl-occ-profile-icon"));
                    profBtn.RegisterCallback<ClickEvent>(evt =>
                    {
                        evt.StopPropagation();
                        SfxPlayer.Play(SfxId.Click);
                        if (occ.IsTeacher) _inspectTeacher?.Invoke(occ.Teacher);
                        else if (occ.IsStudent) _inspectStudent?.Invoke(occ.Student);
                    });
                    row.Add(profBtn);
                }

                Tap(row, () =>
                {
                    if (_selectedOccupantKey == occ.Key) return;
                    _selectedOccupantKey = occ.Key;
                    RenderModalContent(place, animate: false);
                }, SfxId.Select);

                list.Add(row);
            }
            wrap.Add(list);
            return wrap;
        }

        VisualElement BuildActionCard(PlaceDef place, PlaceActionDef act, PlaceOccupant target)
        {
            bool canRun = PlaceSystem.CanRun(_state, act, target, out string reasonKey);
            int rem = PlaceSystem.RemainingUses(_state, act);
            int max = act.MaxPerWeek > 0 ? act.MaxPerWeek : act.MaxPerTurn;
            int sCost = PlaceSystem.EffectiveStudyCost(_state, act, target);
            bool isDone = rem <= 0;

            var card = Box("pl-act-card");
            card.name = "pl-act-" + act.Id;
            card.EnableInClassList("disabled", !canRun);
            card.EnableInClassList("done", isDone);

            var icWrap = Box("pl-act-icon-wrap");
            if (act.Target != PlaceActionTarget.None) icWrap.AddToClassList("coop");
            var ic = Icon(act.Icon, "pl-act-icon");
            ic.emphasized = canRun;
            icWrap.Add(ic);
            card.Add(icWrap);

            var info = Box("pl-act-info");
            var titleRow = Box("pl-act-title-row");
            titleRow.Add(Text(Loc.Get("game.place.act." + act.Id + ".title"), "pl-act-title", "bold"));

            string quotaKey = act.MaxPerWeek > 0 ? "game.place.quota_week" : "game.place.quota_turn";
            titleRow.Add(Text(Loc.Format(quotaKey, rem, max), "pl-act-quota-txt", "medium"));
            info.Add(titleRow);

            if (act.Target != PlaceActionTarget.None && target != null)
            {
                var partnerRow = Box("pl-act-partner-row");
                var partnerChip = Box("pl-act-partner-chip");
                partnerChip.Add(Text(Loc.Format("game.place.with_person", OccupantDisplayName(target)), "pl-act-partner-txt", "bold"));
                partnerRow.Add(partnerChip);
                info.Add(partnerRow);
            }

            info.Add(Text(Loc.Get("game.place.act." + act.Id + ".desc"), "pl-act-desc"));

            var costs = Box("pl-act-costs");
            if (act.MainEnergyCost <= 0 && sCost <= 0 && act.MoneyCost <= 0)
            {
                AddCostChip(costs, LineIconKind.Check, Loc.Get("game.place.cost.free"), "pl-cost-free");
            }
            else
            {
                if (act.MainEnergyCost > 0)
                    AddCostChip(costs, LineIconKind.Bolt, "-" + act.MainEnergyCost, "pl-cost-energy");
                if (sCost > 0)
                    AddCostChip(costs, LineIconKind.Book, "-" + sCost, "pl-cost-study");
                if (act.MoneyCost > 0)
                    AddCostChip(costs, LineIconKind.Coin, "-" + GameText.Number(act.MoneyCost), "pl-cost-money");
            }
            info.Add(costs);

            if (canRun)
                info.Add(Text(Loc.Get("game.place.act." + act.Id + ".gain"), "pl-act-gain", "medium"));
            else
                info.Add(Text(Loc.Get(reasonKey), "pl-act-reason", "medium"));

            card.Add(info);

            if (isDone)
            {
                var chk = Box("pl-act-check");
                chk.Add(Icon(LineIconKind.Check, "pl-act-check-icon"));
                card.Add(chk);
            }
            else
            {
                card.Add(Icon(LineIconKind.ChevronRight, "pl-act-chevron"));
            }

            Tap(card, () =>
            {
                if (!PlaceSystem.CanRun(_state, act, target, out string err))
                {
                    _toast?.Invoke(Loc.Get(err));
                    return;
                }
                var res = PlaceSystem.Run(_state, act.Id, target);
                if (!res.Ok)
                {
                    _toast?.Invoke(res.Summary);
                    return;
                }
                bool triggeredEv = PlaceEventSystem.HasPendingAt(_state, place.Id);
                SfxPlayer.Play(triggeredEv || act.MaxPerWeek > 0 ? SfxId.Sparkle : SfxId.Positive);
                _lastResult = res;
                _animateResult = true;
                _animateEvent = triggeredEv;
                _onStateChanged?.Invoke();
                Refresh();
            }, SfxId.None);

            return card;
        }

        static void AddCostChip(VisualElement host, LineIconKind iconKind, string text, string cls)
        {
            var chip = Box("pl-cost-chip", cls);
            chip.Add(Icon(iconKind, "pl-cost-icon"));
            chip.Add(Text(text, "pl-cost-txt", "bold"));
            host.Add(chip);
        }

        // ================= แถบบัฟวิชาการ & การ์ดอีเวนต์เฉพาะจุด (Phase 1.3) =================

        VisualElement BuildActiveBuffStrip()
        {
            int libLeft = PlaceSystem.LibraryFocusTurnsLeft(_state);
            int labLeft = PlaceSystem.LabBoostTurnsLeft(_state);
            bool deskReady = PlaceSystem.HasDeskReadyBuff(_state);
            bool acLogged = _state?.places != null && _state.places.classroomIssueLogged;
            if (libLeft <= 0 && labLeft <= 0 && !deskReady && !acLogged) return null;

            var strip = Box("pl-buff-strip");
            if (libLeft > 0)
                AddBuffPill(strip, LineIconKind.Book, Loc.Format("game.place.buff.lib_focus", libLeft), "sea");
            if (labLeft > 0)
                AddBuffPill(strip, LineIconKind.Flask, Loc.Format("game.place.buff.lab_boost", labLeft), "mint");
            if (deskReady)
                AddBuffPill(strip, LineIconKind.Check, Loc.Get("game.place.buff.desk_ready"), "mint");
            if (acLogged)
                AddBuffPill(strip, LineIconKind.Flag, Loc.Get("game.place.buff.ac_logged"), "warn");
            return strip;
        }

        static void AddBuffPill(VisualElement host, LineIconKind iconKind, string label, string tone)
        {
            var pill = Box("pl-buff-pill", tone);
            var ic = Icon(iconKind, "pl-buff-icon");
            ic.emphasized = true;
            pill.Add(ic);
            pill.Add(Text(label, "pl-buff-txt", "bold"));
            host.Add(pill);
        }

        VisualElement BuildPendingEventCard(PlaceDef place)
        {
            var ev = _state.places.pendingEvent;
            var spec = PlaceEventSystem.Find(ev.eventId);
            if (spec == null) return Box();

            var card = Box("pl-ev-card");
            card.name = "pl-ev-" + spec.Id;

            var top = Box("pl-ev-top");
            var icWrap = Box("pl-ev-icon-wrap");
            var ic = Icon(spec.Icon, "pl-ev-icon");
            ic.emphasized = true;
            icWrap.Add(ic);
            top.Add(icWrap);

            var headCol = Box("pl-ev-head-col");
            headCol.Add(Text(Loc.Get("game.place.ev.kicker"), "pl-ev-kicker", "bold"));
            headCol.Add(Text(Loc.Get("game.place.ev." + spec.Id + ".title"), "pl-ev-title", "bold"));
            top.Add(headCol);

            // หากเป็นอีเวนต์ที่เจอกับนักเรียนเฉพาะคน ให้โชว์รูปหัว Chibi (ไม่มี opacity < 1)
            if (spec.Id == PlaceEventSystem.EvLibSameBook)
            {
                var st = PlaceEventSystem.EventStudent(_state, ev);
                if (st != null)
                {
                    var av = Box("pl-ev-av");
                    var chibi = new ChibiView
                    {
                        HeadOnly = true,
                        Animate = false,
                        Data = PeopleSystem.AppearanceOf(_state, st),
                    };
                    chibi.pickingMode = PickingMode.Ignore;
                    chibi.AddToClassList("pl-ev-chibi");
                    av.Add(chibi);
                    top.Add(av);
                }
            }
            card.Add(top);

            card.Add(Text(PlaceEventSystem.EventBodyText(_state, ev), "pl-ev-body"));

            var choicesBox = Box("pl-ev-choices");
            for (int i = 0; i < spec.Choices.Length; i++)
            {
                var ch = spec.Choices[i];
                int idx = ch.Index;
                bool can = PlaceEventSystem.CanChoose(_state, idx, out string errKey);

                var btn = Box("pl-ev-choice");
                btn.name = "pl-ev-choice-" + idx;
                btn.EnableInClassList("disabled", !can);

                var cCol = Box("pl-ev-choice-col");
                cCol.Add(Text(Loc.Get(ch.LabelKey), "pl-ev-choice-label", "bold"));
                cCol.Add(Text(can ? Loc.Get(ch.HintKey) : Loc.Get(errKey), "pl-ev-choice-hint"));
                btn.Add(cCol);

                if (ch.MainEnergyCost > 0)
                {
                    var cost = Box("pl-ev-cost");
                    cost.Add(Icon(LineIconKind.Bolt, "pl-ev-cost-icon"));
                    cost.Add(Text("-" + ch.MainEnergyCost, "pl-ev-cost-txt", "bold"));
                    btn.Add(cost);
                }
                btn.Add(Icon(LineIconKind.ChevronRight, "pl-ev-choice-arrow"));

                Tap(btn, () =>
                {
                    if (!PlaceEventSystem.CanChoose(_state, idx, out string reason))
                    {
                        _toast?.Invoke(Loc.Get(reason));
                        return;
                    }
                    var res = PlaceEventSystem.ResolveChoice(_state, idx);
                    if (!res.Ok)
                    {
                        _toast?.Invoke(res.Summary);
                        return;
                    }
                    SfxPlayer.Play(SfxId.Sparkle);
                    _lastResult = res;
                    _animateResult = true;
                    _onStateChanged?.Invoke();
                    Refresh();
                }, SfxId.None);

                choicesBox.Add(btn);
            }
            card.Add(choicesBox);

            if (_animateEvent)
            {
                _animateEvent = false;
                // หมายเหตุ: ไม่ใส่ opacity < 1 บน card ที่มี ChibiView ใช้แค่ translate pop-in!
                Tween.Run(card, 0.24f, Easing.OutCubic, t =>
                {
                    card.style.translate = new Translate(0, 14f * (1f - t));
                });
            }
            return card;
        }

        // ================= Chibi & Occupant Helpers =================

        ChibiView MakeHeadChibi(PlaceOccupant occ)
        {
            var data = occ.IsTeacher
                ? PeopleSystem.AppearanceOf(_state, occ.Teacher)
                : PeopleSystem.AppearanceOf(_state, occ.Student);
            var chibi = new ChibiView
            {
                HeadOnly = true,
                Animate = false,
                Data = data,
            };
            chibi.pickingMode = PickingMode.Ignore;
            return chibi;
        }

        static string OccupantDisplayName(PlaceOccupant occ)
        {
            if (occ == null) return "";
            return occ.IsTeacher ? GameText.TeacherName(occ.Teacher) : GameText.Nick(occ.Student);
        }

        string OccupantRoleTag(PlaceOccupant occ)
        {
            if (occ == null) return "";
            if (occ.IsTeacher)
            {
                int sIdx = PlaceSystem.ResolveTeacherSubject(_state, occ.Teacher, occ.SubjectIndex);
                string subj = (sIdx >= 0 && sIdx < GameCatalog.Subjects.Length)
                    ? Loc.Get("game.subject." + GameCatalog.Subjects[sIdx])
                    : "";
                if (occ.IsHomeroom && !string.IsNullOrEmpty(subj))
                    return Loc.Format("game.place.occ.role_hr_subj", subj);
                if (occ.IsHomeroom)
                    return Loc.Get("game.place.occ.role_homeroom");
                return subj;
            }

            if (occ.IsRomantic) return Loc.Get("game.place.occ.role_romantic");
            if (occ.IsSeatmate) return Loc.Get("game.place.occ.role_seatmate");
            if (occ.IsCloseFriend) return Loc.Get("game.place.occ.role_friend");

            var rooms = _state?.world?.rooms;
            if (rooms != null && occ.Student != null && occ.Student.room >= 0 && occ.Student.room < rooms.Count)
                return GameText.RoomLabel(rooms[occ.Student.room]);
            return "";
        }

        string PlaceDisplayName(PlaceDef place)
        {
            var myRoom = PlaceSystem.SafeMyRoom(_state);
            if (place.Id == PlaceCatalog.PlaceClassroom && myRoom != null)
                return Loc.Format("game.place.classroom.title_room", GameText.RoomLabel(myRoom));
            return Loc.Get("game.place." + place.Id + ".title");
        }

        string SpecialtyBadgeText(PlaceDef place)
        {
            if (place.Id == PlaceCatalog.PlaceLab)
            {
                var myRoom = PlaceSystem.SafeMyRoom(_state);
                string kind = myRoom != null ? myRoom.kind : "regular";
                if (kind == "ep" || kind == "stem")
                    return Loc.Format("game.place.lab.badge_program", Loc.Get("game.program." + kind));
                return Loc.Get("game.place.lab.badge");
            }
            if (place.Id == PlaceCatalog.PlaceTeachersRoom)
                return Loc.Get("game.place.teachers_room.badge");
            return "";
        }

        Teacher FindHomeroomTeacher() => PlaceSystem.FindHomeroomTeacher(_state, out _);

        static ScrollView VerticalScroll(params string[] classes)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            foreach (var c in classes)
                if (!string.IsNullOrEmpty(c)) scroll.AddToClassList(c);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            return scroll;
        }

        static string TierClass(PlaceConditionTier tier)
        {
            switch (tier)
            {
                case PlaceConditionTier.Excellent: return "pl-tier-excellent";
                case PlaceConditionTier.Worn: return "pl-tier-worn";
                case PlaceConditionTier.Critical: return "pl-tier-critical";
                default: return "pl-tier-normal";
            }
        }

        static string TierLabel(PlaceConditionTier tier)
        {
            switch (tier)
            {
                case PlaceConditionTier.Excellent: return Loc.Get("game.place.cond.excellent");
                case PlaceConditionTier.Worn: return Loc.Get("game.place.cond.worn");
                case PlaceConditionTier.Critical: return Loc.Get("game.place.cond.critical");
                default: return Loc.Get("game.place.cond.normal");
            }
        }

        static string TierEffectText(PlaceConditionTier tier)
        {
            switch (tier)
            {
                case PlaceConditionTier.Excellent: return Loc.Get("game.place.cond.eff_excellent");
                case PlaceConditionTier.Worn: return Loc.Get("game.place.cond.eff_worn");
                case PlaceConditionTier.Critical: return Loc.Get("game.place.cond.eff_critical");
                default: return Loc.Get("game.place.cond.eff_normal");
            }
        }
    }
}
