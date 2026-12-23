using System;
using System.Linq;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าเกมหลักตามจอ R13-Main: การ์ดวันนี้ · เรื่องราว · ปุ่ม "ต่อไป" · แถบ 4 สถานะหลัก · แถบแท็บ 5 แท็บ
    /// เชื่อมระบบพลังงานคู่ (สุขภาพ → ⚡ พลังงานหลัก / ความสุข → 📘 พลังงานการเรียน) และเปิดดูครู/เพื่อนข้ามแท็บได้
    /// </summary>
    public sealed class GameScreen
    {
        static readonly (string id, LineIconKind icon)[] Tabs =
        {
            ("me", LineIconKind.NavHome),
            ("life", LineIconKind.NavLife),
            ("people", LineIconKind.NavRelations),
            ("study", LineIconKind.Book),
            ("places", LineIconKind.NavPlace),
        };

        readonly GameState _state;
        readonly Action _onExit;
        readonly List<VisualElement> _pageList = new List<VisualElement>();
        readonly List<VisualElement> _tabList = new List<VisualElement>();
        string _tab = "me";
        ScrollView _feed;
        VisualElement _gear;
        PeopleView _peopleView;
        StudyView _studyView;
        PlaceView _placeView;
        LifeView _lifeView;
        VisualElement _statPopup;
        bool _busy, _animateToday, _closed;
        const int InitialFeedDays = 12;
        const int FeedDaysStep = 12;

        bool _meMounted, _peopleMounted, _studyMounted, _placesMounted, _lifeMounted;
        bool _meDirty, _studyDirty, _placesDirty;
        int _clearanceShownTurn = -1;
        int _visibleFeedDays = InitialFeedDays;
        bool _loadingOlderFeed;

        public VisualElement Root { get; }
        public GameState State => _state;

        public GameScreen(VisualElement host, GameState state, Action onExit)
        {
            _state = state;
            _onExit = onExit;
            StudyPlan.Ensure(_state);
            SocialSystem.Ensure(_state);
            PlaceSystem.Ensure(_state);
            TurnEngine.TrimFeed(_state);
            Root = Box("gm-screen");
            Root.name = "game-screen";
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/CharacterCreation"));
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Game"));
            host.Add(Root);
            Build();
            Loc.Changed += Build;
            Root.RegisterCallback<DetachFromPanelEvent>(_ => Loc.Changed -= Build);
            Root.RegisterCallback<GeometryChangedEvent>(_ => SafeArea());
            Tween.Run(Root, 0.35f, t => 1 - (1 - t) * (1 - t), t =>
            {
                Root.style.opacity = t;
                Root.style.translate = new Translate(0, 16 * (1 - t));
            });
        }

        LifeView EnsureLifeView() => _lifeView ?? (_lifeView = new LifeView(
            _state,
            Root,
            Toast,
            () => SyncOtherViews("life"),
            st => EnsurePeopleView().OpenStudentProfile(st, SyncViews),
            GoToRoom));

        PeopleView EnsurePeopleView() => _peopleView ?? (_peopleView = new PeopleView(_state, Root, ShowActivityFeed, ShowPeopleTab, SyncViews));

        // ปุ่ม "ไปดูห้อง" ในการ์ดคนที่เปิดจากแท็บอื่น ต้องสลับมาแท็บผู้คนด้วย
        void ShowPeopleTab()
        {
            _studyView?.CloseOverlay();
            _placeView?.CloseOverlay();
            _lifeView?.CloseOverlay();
            SelectTab("people");
        }

        void ShowActivityFeed()
        {
            _studyView?.CloseOverlay();
            _placeView?.CloseOverlay();
            _lifeView?.CloseOverlay();
            SelectTab("me");
        }

        PlaceView EnsurePlaceView() => _placeView ?? (_placeView = new PlaceView(
            _state,
            Root,
            t => EnsurePeopleView().OpenTeacherProfile(t, SyncViews),
            s => EnsurePeopleView().OpenStudentProfile(s, SyncViews),
            Toast,
            () => SyncOtherViews("places"),
            CheckPendingExamOrReport,
            (action, placeId, done) => EnsureLifeView().OpenRally(action, placeId, done)));

        StudyView EnsureStudyView() => _studyView ?? (_studyView = new StudyView(
            _state,
            Root,
            t => EnsurePeopleView().OpenTeacherProfile(t, SyncViews),
            s => EnsurePeopleView().OpenStudentProfile(s, SyncViews),
            Toast,
            () => SyncOtherViews("study"),
            GoToRoom));

        /// <summary>ปุ่ม "ไปห้องพักครู" หรือ "ไปทำที่แล็บ" จากแท็บการเรียน และ "ยืมที่ห้องสมุด" จากแท็บชีวิต: สลับแท็บแล้วเปิดห้องรอไว้</summary>
        void GoToRoom(string placeId, string open)
        {
            _studyView?.CloseOverlay();
            _lifeView?.CloseOverlay();
            SelectTab("places");
            EnsurePlaceView().GoToRoom(placeId, open);
        }

        void SyncViews() => SyncOtherViews(null);

        void SyncOtherViews(string exceptTab)
        {
            if (IsDetaching(Root)) return;
            if (exceptTab != "study")
            {
                if (_studyMounted && _tab == "study")
                {
                    _studyView?.Refresh();
                    _studyDirty = false;
                }
                else _studyDirty = true;
            }

            if (exceptTab != "places")
            {
                if (_placesMounted && _tab == "places")
                {
                    _placeView?.Refresh();
                    _placesDirty = false;
                }
                else _placesDirty = true;
            }

            if (exceptTab != "me")
            {
                if (_meMounted && _tab == "me")
                    SyncMeIfNeeded();
                else
                    _meDirty = true;
            }
        }

        void SyncMeIfNeeded()
        {
            int meIdx = Array.FindIndex(Tabs, t => t.id == "me");
            if (meIdx < 0 || meIdx >= _pageList.Count || _pageList[meIdx].parent == null) return;
            if (_tab != "me")
            {
                _meDirty = true;
                return;
            }
            var pages = _pageList[meIdx].parent;
            int idx = pages.IndexOf(_pageList[meIdx]);
            var fresh = BuildMe();
            fresh.name = "gm-page-me";
            fresh.EnableInClassList("hidden", _tab != "me");
            pages.RemoveAt(idx);
            pages.Insert(idx, fresh);
            _pageList[meIdx] = fresh;
            _meMounted = true;
            _meDirty = false;
        }

        void Build()
        {
            // กำลังออกจากหน้าเกม หน้าต่างที่ปิดตามมาไม่ต้องสร้างหน้าใหม่
            if (IsDetaching(Root)) return;
            _statPopup = null;
            _studyView?.CloseOverlay();
            _placeView?.CloseOverlay();
            _lifeView?.CloseOverlay();
            Root.Clear();
            _pageList.Clear();
            _tabList.Clear();
            _meMounted = false;
            _peopleMounted = false;
            _studyMounted = false;
            _placesMounted = false;
            _lifeMounted = false;
            _meDirty = false;
            _studyDirty = false;
            _placesDirty = false;
            var pages = Box("gm-pages");
            foreach (var (id, _) in Tabs)
            {
                VisualElement page;
                if (id == "me" && _tab == "me")
                {
                    page = BuildMe();
                    _meMounted = true;
                }
                else if (id == "people" && _tab == "people")
                {
                    page = EnsurePeopleView().Build();
                    _peopleMounted = true;
                }
                else if (id == "study" && _tab == "study")
                {
                    page = EnsureStudyView().Build();
                    _studyMounted = true;
                }
                else if (id == "life" && _tab == "life")
                {
                    page = EnsureLifeView().Build();
                    _lifeMounted = true;
                }
                else if (id == "places" && _tab == "places")
                {
                    page = EnsurePlaceView().Build();
                    _placesMounted = true;
                }
                else if (id == "me" || id == "people" || id == "study" || id == "places" || id == "life")
                {
                    // สร้างเฉพาะแท็บที่เปิดอยู่ ลดการวาดตัวละครและจัดเลย์เอาต์ของแท็บที่ซ่อนไว้ทุกเทิร์น
                    page = Box("gm-page");
                }
                else
                {
                    page = Placeholder(id);
                }
                page.name = "gm-page-" + id;
                page.EnableInClassList("hidden", id != _tab);
                _pageList.Add(page);
                pages.Add(page);
            }
            Root.Add(pages);
            Root.Add(BuildTabs());
            SafeArea();
            CheckPendingExamOrReport();
        }

        void CheckPendingExamOrReport()
        {
            if (IsDetaching(Root)) return;
            var st = _state?.study;
            if (st == null) return;
            if (_state.player != null && _state.player.ended)
            {
                SocialModals.OpenEndingModal(Root, _state, Exit);
            }
            else if (InvestigationSystem.HasPending(_state))
            {
                SocialModals.OpenInvestigationModal(Root, _state, () => Build());
            }
            else if (st.unseenReportTerm > 0 && st.reports != null && st.reports.Count > 0)
            {
                int targetTerm = st.unseenReportTerm;
                st.unseenReportTerm = 0;
                try { GameSave.Save(_state); } catch (Exception e) { Debug.LogException(e); }
                var rep = st.reports.FindLast(r => r.term == targetTerm) ?? st.reports[st.reports.Count - 1];
                EnsureStudyView().OpenReportCardModal(rep);
            }
            else if (ClubStorySystem.HasPendingTermSummary(_state))
            {
                EnsureStudyView().OpenClubTermSummaryModal(CheckPendingExamOrReport);
            }
            else if (st.graduated)
            {
                // บทสรุปหัวใจวันจบ ม.6 (คู่ที่จับมือรอด · แฟนเก่า · ความลับในใจตลอดหลายปี) ก่อนหน้าจอจบการศึกษา
                if (RomanceSystem.HasPendingScene(_state) || RomanceSystem.TryQueueGraduationFinale(_state))
                {
                    try { GameSave.Save(_state); } catch (Exception e) { Debug.LogException(e); }
                    SocialModals.OpenRomanceSceneModal(Root, _state, CheckPendingExamOrReport);
                }
                else EnsureStudyView().OpenGraduationModal(Exit);
            }
            else if (st.pendingPromotion != null && st.pendingPromotion.active)
            {
                EnsureStudyView().OpenPromotionModal();
            }
            else if (st.clearance != null && st.clearance.active && _clearanceShownTurn != _state.clock.Turn)
            {
                _clearanceShownTurn = _state.clock.Turn;
                EnsureStudyView().OpenClearanceModal();
            }
            else if (st.pendingExamKind != StudyPlan.ExamNone)
            {
                EnsureStudyView().OpenExamSessionModal();
            }
            else if (DutyEventSystem.Pending(_state) != null)
            {
                // ปิดเกมไปก่อนตอบเหตุการณ์ตอนทำเวร
                EnsurePlaceView().ResumeDutyEvent(() => Build());
            }
            else if (ClassDutySystem.NeedsPick(_state))
            {
                // วันจันทร์แรกของปีการศึกษา: เลือกวันเวรภายใน 5 วินาที
                DutyPickModal.Open(Root, _state, () => Build());
            }
            else if (StudentCouncilSystem.PendingVote(_state))
            {
                EnsureLifeView().OpenElectionModal(() => Build());
            }
            else if (StudentCouncilSystem.PendingSession(_state).Length > 0)
            {
                EnsureLifeView().OpenSessionModal(() => Build());
            }
            else if (StudentCouncilSystem.PendingDrama(_state).Length > 0)
            {
                EnsureLifeView().OpenDramaModal(() => Build());
            }
            else if (SchoolEventSystem.Pending(_state) != null)
            {
                EnsureStudyView().OpenSchoolEventModal();
            }
            else if (FutureSystem.Pending(_state) != null)
            {
                EnsureStudyView().OpenFutureModal();
            }
            else if (ClassroomEventSystem.Pending(_state) != null)
            {
                EnsureStudyView().OpenClassEventModal(DoAdvance);
            }
            else if (RomanceSystem.HasPendingScene(_state))
            {
                // ฉากหัวใจที่เกิดตอนเดินเทิร์น (NPC สารภาพ หึง เลิก อกหัก ฯลฯ) ตอบทีละฉาก
                SocialModals.OpenRomanceSceneModal(Root, _state, () => Build());
            }
            else if (NpcInviteSystem.HasPending(_state))
            {
                // คำชวนจาก NPC ตอนเริ่มเทิร์น (การ์ดเด้ง ตอบทีละใบ แล้วค่อยต่อเหตุการณ์หลังกดเทิร์น)
                SocialModals.OpenInviteModal(Root, _state, () => Build());
            }
            else if (SocialSystem.HasPendingEvent(_state))
            {
                SocialModals.OpenPostTurnEventModal(Root, _state, () => Build());
            }
        }

        /// <summary>ปุ่มย้อนกลับของ Android และ Esc: ปิดหน้าต่างซ้อนก่อน ถ้าไม่ได้เปิดอยู่ค่อยกลับหน้าเปิดเกม</summary>
        public void Back()
        {
            // ปิดชั้นบนสุดก่อนเสมอ: เมนูลอย → หน้าต่างเลือก → หน้าย่อยในการ์ดคน → หน้าต่างสังคม → การ์ดคน
            var floatMenu = Root.Query(className: "cc-float-root").ToList().LastOrDefault();
            var pickSheet = Root.Query(className: "cc-sheet-root").ToList().LastOrDefault();
            var socialPage = Root.Query("gm-social-page").ToList().LastOrDefault();
            var resultCard = Root.Query(className: "soc-result-scrim").ToList().LastOrDefault();
            var notice = Root.Q("gm-notice");
            if (notice != null) notice.RemoveFromHierarchy();
            // มินิเกมกิจกรรมอยู่บนสุด: ย้อนกลับ = กดข้าม (รู้ผลทันที) กิจกรรมยังสรุปผลและขึ้นการ์ดผลลัพธ์ตามปกติ
            else if (Minigames.MinigameModal.TrySkipOpen(Root)) return;
            else if (_statPopup != null) CloseStatPopup();
            else if (floatMenu != null) floatMenu.RemoveFromHierarchy();
            else if (pickSheet != null) pickSheet.RemoveFromHierarchy();
            else if (Root.Q("game-wardrobe") is VisualElement wardrobe) wardrobe.RemoveFromHierarchy();
            else if (Root.Q("gm-ending-modal") != null) return;
            // การ์ดผลลัพธ์: ย้อนกลับ = กดไปต่อ ขั้นถัดไปของคิว (เหตุการณ์ คำชวน) จึงไม่หลุด
            else if (resultCard != null) { if (resultCard.userData is Action go) go(); else resultCard.RemoveFromHierarchy(); }
            else if (Root.Q(className: "vn-required") != null) return;
            else if (socialPage != null) socialPage.RemoveFromHierarchy();
            else if (Root.Q("gm-social-modal") != null && !SocialSystem.HasPendingEvent(_state) && !NpcInviteSystem.HasPending(_state) && !RomanceSystem.HasPendingScene(_state) && !InvestigationSystem.HasPending(_state)) Root.Q("gm-social-modal").RemoveFromHierarchy();
            else if (Root.Q("gm-people-modal") != null) Root.Q("gm-people-modal").RemoveFromHierarchy();
            else if (_placeView != null && _placeView.CloseRoomItems()) return;
            else if (_placeView != null && _placeView.BackOverlay()) return;
            else if (_studyView != null && _studyView.ClubRushRunning) return;
            else if (_studyView != null && _studyView.CloseOverlay()) return;
            else Exit();
        }

        // ================= แท็บฉัน =================

        VisualElement BuildMe()
        {
            var page = Box("gm-page");
            page.Add(BuildCard());

            _feed = new ScrollView(ScrollViewMode.Vertical);
            _feed.AddToClassList("gm-feed");
            _feed.name = "gm-feed";
            _feed.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _feed.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(_feed);
            FillFeed();
            page.Add(_feed);

            var required = RequiredActivitySystem.Pending(_state);
            if (required.Count > 0) page.Add(BuildRequired(required));

            var next = Box("gm-next");
            next.name = "gm-next";
            next.EnableInClassList("locked", required.Count > 0);
            next.Add(Text(Loc.Get("game.next"), "gm-next-label", "bold"));
            Tap(next, Advance, SfxId.None);
            page.Add(next);
            page.Add(BuildStatsBar());
            return page;
        }

        /// <summary>กิจกรรมภาคบังคับเหนือปุ่ม "ต่อไป": หัวข้อเล็กกับแถวการ์ดสี่เหลี่ยมจัตุรัส (แถวละ 3 ใบ)</summary>
        VisualElement BuildRequired(List<string> ids)
        {
            var box = Box("gm-req");
            box.name = "gm-required";
            box.Add(Text(Loc.Get("game.required.title"), "gm-req-title", "bold"));
            var row = Box("gm-req-row");
            foreach (string id in ids)
            {
                var card = Box("gm-req-card", id);
                card.name = "gm-req-" + id;
                card.Add(Icon(RequiredIcon(id), "gm-req-icon"));
                card.Add(Text(Loc.Get("game.required." + id), "gm-req-label", "bold"));
                Tap(card, () => OpenRequired(id));
                row.Add(card);
            }
            box.Add(row);
            return box;
        }

        static LineIconKind RequiredIcon(string id) => id switch
        {
            RequiredActivitySystem.Club => LineIconKind.Users,
            _ => LineIconKind.Star,
        };

        void OpenRequired(string id)
        {
            if (_busy || _closed) return;
            if (id == RequiredActivitySystem.Club) EnsureStudyView().OpenClubChoice();
        }

        VisualElement BuildCard()
        {
            var c = _state.character;
            var p = _state.player;
            var impact = TurnEngine.EvaluateEffects(_state);
            var card = Box("gm-card");
            card.name = "gm-today";

            var top = Box("gm-card-top");
            var ring = Box("gm-avatar-ring");
            var avatar = Box("gm-avatar");
            var chibi = new ChibiView { HeadOnly = true };
            chibi.AddToClassList("gm-avatar-chibi");
            chibi.Data = c;
            chibi.SetEmotion(PeopleSystem.EmotionOf(_state, _state.Me), instant: true);
            avatar.Add(chibi);
            ring.Add(avatar);
            ring.tooltip = Loc.Get("game.menu.wardrobe");
            Tap(ring, OpenWardrobe);
            top.Add(ring);

            var who = Box("gm-who");
            string name = c.FullName.Length > 0 ? c.FullName : GameText.Nick(_state.Me);
            who.Add(Text(name, "gm-name", "bold"));
            who.Add(Text(Loc.Format("game.status.student", GameText.RoomLabel(_state.MyRoom)), "gm-status"));
            who.Add(Text(GameText.Measurements(c), "gm-status"));
            top.Add(who);

            var saveBtn = Box("gm-round-button", "gm-save-button");
            saveBtn.name = "gm-save";
            saveBtn.tooltip = Loc.Get("game.menu.save");
            saveBtn.Add(Icon(LineIconKind.Folder, "gm-round-icon"));
            Tap(saveBtn, SaveCopy);
            top.Add(saveBtn);

            _gear = Box("gm-round-button");
            _gear.name = "gm-settings";
            _gear.tooltip = Loc.Get("game.menu.settings");
            _gear.Add(Icon(LineIconKind.Gear, "gm-round-icon"));
            Tap(_gear, OpenMenu);
            top.Add(_gear);
            card.Add(top);

            var dayRow = Box("gm-day-row");
            var day = Box("gm-day");
            day.Add(Text(Loc.Format("game.week_label", _state.clock.week), "gm-week-label", "medium"));
            day.Add(Text(Loc.Get("game.day." + _state.clock.day), "gm-day-title", "bold"));
            string countdown = GameText.Countdown(_state);
            if (countdown.Length > 0) day.Add(Text(countdown, "gm-countdown"));
            dayRow.Add(day);

            var purse = Box("gm-purse");
            var money = Box("gm-purse-row");
            money.Add(Icon(LineIconKind.Coin, "gm-money-icon"));
            money.Add(Text(GameText.Number(p.money), "gm-money", "bold"));
            money.Add(Text(Loc.Get("game.baht"), "gm-unit"));
            purse.Add(money);
            var energy = Box("gm-purse-row", "energy");
            energy.EnableInClassList("warn", impact.EnergyPenalty > 0 && impact.HealthTier <= 1);
            energy.EnableInClassList("crit", impact.EnergyPenalty > 0 && impact.HealthTier >= 2);
            energy.Add(Icon(LineIconKind.Bolt, "gm-energy-icon"));
            energy.Add(Text(p.energy.ToString(), "gm-energy", "bold"));
            energy.Add(Text(Loc.Format("game.energy_max", p.energyMax), "gm-unit"));
            Tap(energy, OpenEnergyDetail);
            purse.Add(energy);
            dayRow.Add(purse);
            card.Add(dayRow);

            // สถานะที่กำลังติดตัว (กักตัวซ่อม งดเที่ยว คำสัญญา ฯลฯ): บรรทัดละเรื่องในการ์ดวันนี้ ไม่ใช่ป้ายลอย (ผู้ออกแบบเลือก 2026-11-30)
            // เรื่องที่เป็นโทษหรือน่ากังวลใช้ส้มเข้มเตือน (#201 · #247) เรื่องอื่นใช้ตัวอักษรรอง
            var badges = SocialSystem.ActivePressureBadges(_state);
            if (badges.Count > 0)
            {
                var lines = Box("gm-status-lines");
                foreach (var b in badges)
                {
                    if (string.IsNullOrEmpty(b.Line)) continue;
                    var line = Box("gm-status-line", b.Tone == "bad" || b.Tone == "warn" ? "warn" : "plain");
                    line.Add(Icon(b.Icon, "gm-status-line-icon"));
                    line.Add(Text(b.Line, "gm-status-line-txt", "medium"));
                    lines.Add(line);
                }
                card.Add(lines);
            }
            return card;
        }

        VisualElement BuildStatsBar()
        {
            var p = _state.player;
            var bar = Box("gm-stats-bar");
            bar.name = "gm-stats-bar";
            var stats = Box("gm-stats");
            stats.Add(Stat("study", p.study));
            stats.Add(Stat("happiness", p.happiness));
            stats.Add(Stat("popularity", TurnEngine.Popularity(_state)));
            stats.Add(Stat("health", p.health));
            bar.Add(stats);
            return bar;
        }

        public static LineIconKind StatIcon(string id, int value) =>
            StatIconForTier(id, TurnEngine.TierOf(value));

        public static LineIconKind StatIconForTier(string id, int tier)
        {
            switch (id)
            {
                case "study": return tier == 0 ? LineIconKind.Book : tier == 1 ? LineIconKind.BookWarn : LineIconKind.BookCrit;
                case "happiness": return tier == 0 ? LineIconKind.Smile : tier == 1 ? LineIconKind.FaceWarn : LineIconKind.FaceCrit;
                case "popularity": return tier == 0 ? LineIconKind.Star : tier == 1 ? LineIconKind.StarWarn : LineIconKind.StarCrit;
                case "health": return tier == 0 ? LineIconKind.Heart : tier == 1 ? LineIconKind.HeartWarn : LineIconKind.HeartCrit;
                default: return LineIconKind.Info;
            }
        }

        static void AddEffectRow(VisualElement host, int tier, string statId)
        {
            if (tier <= 0) return;
            string level = tier >= 2 ? "crit" : "warn";
            var row = Box("gm-effect-row", level);
            row.Add(Icon(StatIconForTier(statId, tier), "gm-effect-icon"));
            row.Add(Text(Loc.Get("game.effect." + statId + "." + level), "gm-effect-text", "medium"));
            host.Add(row);
        }

        VisualElement Stat(string id, int value)
        {
            int tier = TurnEngine.TierOf(value);
            var item = Box("gm-stat", id);
            item.EnableInClassList("warn", tier == 1);
            item.EnableInClassList("crit", tier >= 2);
            var ring = new StatRing { Value = value };
            ring.Add(Icon(StatIconForTier(id, tier), "gm-stat-icon"));
            item.Add(ring);
            item.Add(Text(value.ToString(), "gm-stat-value", "bold"));
            string labelKey = tier == 0
                ? "game.stat." + id
                : "game.stat_state." + id + (tier >= 2 ? ".crit" : ".warn");
            var label = Text(Loc.Get(labelKey), "gm-stat-label");
            if (tier > 0) label.AddToClassList("medium");
            item.Add(label);
            Tap(item, () => OpenStatDetail(id, value));
            return item;
        }

        void CloseStatPopup()
        {
            if (_statPopup == null) return;
            _statPopup.RemoveFromHierarchy();
            _statPopup = null;
        }

        void OpenStatDetail(string id, int value)
        {
            CloseStatPopup();
            SfxPlayer.Play(SfxId.SheetOpen);
            int tier = TurnEngine.TierOf(value);
            string tierClass = tier >= 2 ? "crit" : tier == 1 ? "warn" : "ok";

            var scrim = Box("gm-stat-scrim");
            Tap(scrim, CloseStatPopup, SfxId.SheetClose);
            var popup = Box("gm-stat-popup");
            popup.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            var head = Box("gm-stat-popup-head");
            var ringWrap = Box("gm-stat", id, tierClass);
            ringWrap.AddToClassList("popup-icon");
            var ring = new StatRing { Value = value };
            ring.Add(Icon(StatIconForTier(id, tier), "gm-stat-icon"));
            ringWrap.Add(ring);
            head.Add(ringWrap);

            var titleCol = Box("gm-stat-popup-titles");
            var titleRow = Box("gm-stat-popup-title-row");
            titleRow.Add(Text(Loc.Get("game.stat." + id), "gm-stat-popup-title", "bold"));
            titleRow.Add(Text(Loc.Get("game.stat_info.tier." + tier), "gm-stat-popup-badge", tierClass, "medium"));
            titleCol.Add(titleRow);
            titleCol.Add(Text(value + "/100", "gm-stat-popup-val", "medium"));
            head.Add(titleCol);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, CloseStatPopup, SfxId.SheetClose);
            head.Add(close);
            popup.Add(head);

            var body = Box("gm-stat-popup-box", tierClass);
            string descKey = tier == 0
                ? "game.stat_info.ok." + id
                : "game.effect." + id + (tier >= 2 ? ".crit" : ".warn");
            var desc = Text(Loc.Get(descKey), "gm-stat-popup-desc");
            if (tier > 0) desc.AddToClassList("medium");
            body.Add(desc);
            popup.Add(body);

            scrim.Add(popup);
            Root.Add(scrim);
            _statPopup = scrim;
            popup.style.opacity = 0;
            Tween.Run(popup, 0.18f, t => 1 - (1 - t) * (1 - t), t =>
            {
                popup.style.opacity = t;
                popup.style.translate = new Translate(0, 8 * (1 - t));
            });
        }

        void OpenEnergyDetail()
        {
            CloseStatPopup();
            SfxPlayer.Play(SfxId.SheetOpen);
            var p = _state.player;
            var impact = TurnEngine.EvaluateEffects(_state);
            var b = TurnEngine.BreakdownMainEnergy(_state, _state.clock.day);
            string tierClass = impact.EnergyPenalty > 0 ? (impact.HealthTier >= 2 ? "crit" : "warn") : "ok";

            var scrim = Box("gm-stat-scrim");
            Tap(scrim, CloseStatPopup, SfxId.SheetClose);
            var popup = Box("gm-stat-popup");
            popup.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            var head = Box("gm-stat-popup-head");
            var boltBox = Box("gm-stat-popup-bolt", tierClass);
            boltBox.Add(Icon(LineIconKind.Bolt, "gm-stat-popup-bolt-icon"));
            head.Add(boltBox);

            var titleCol = Box("gm-stat-popup-titles");
            titleCol.Add(Text(Loc.Get("game.stat_info.energy_title"), "gm-stat-popup-title", "bold"));
            titleCol.Add(Text(p.energy + " / " + p.energyMax, "gm-stat-popup-val", "medium"));
            head.Add(titleCol);

            var close = Box("gm-stat-popup-close");
            close.Add(Icon(LineIconKind.Close, "gm-stat-popup-close-icon"));
            Tap(close, CloseStatPopup, SfxId.SheetClose);
            head.Add(close);
            popup.Add(head);

            var body = Box("gm-stat-popup-box", tierClass);
            string summary = impact.EnergyPenalty > 0
                ? Loc.Format("game.stat_info.energy_cut", impact.EnergyPenalty)
                : Loc.Get("game.stat_info.energy_ok");
            var desc = Text(summary, "gm-stat-popup-desc");
            if (impact.EnergyPenalty > 0) desc.AddToClassList("medium");
            body.Add(desc);
            popup.Add(body);

            var list = Box("st-breakdown-list");
            AddMainRow(list, Loc.Get("game.study.src.base_day"), "+" + b.Base, false);
            if (b.HealthDelta != 0)
                AddMainRow(list, Loc.Get("game.stat.health"), Signed(b.HealthDelta), b.HealthDelta < 0);
            if (b.FatigueDelta != 0)
                AddMainRow(list, Loc.Get("game.study.src.fatigue"), Signed(b.FatigueDelta), true);
            if (b.TraitDelta != 0)
                AddMainRow(list, Loc.Get("game.study.src.traits"), Signed(b.TraitDelta), b.TraitDelta < 0);
            if (b.ClassBonus > 0)
                AddMainRow(list, Loc.Get("game.study.src.class_rest"), "+" + b.ClassBonus, false);
            popup.Add(list);

            if (impact.HealthTier >= 1)
            {
                var effList = Box("gm-stat-popup-list");
                AddEffectRow(effList, impact.HealthTier, "health");
                popup.Add(effList);
            }

            scrim.Add(popup);
            Root.Add(scrim);
            _statPopup = scrim;
            popup.style.opacity = 0;
            Tween.Run(popup, 0.18f, t => 1 - (1 - t) * (1 - t), t =>
            {
                popup.style.opacity = t;
                popup.style.translate = new Translate(0, 8 * (1 - t));
            });
        }

        static void AddMainRow(VisualElement host, string label, string value, bool warn)
        {
            var row = Box("st-breakdown-row");
            row.Add(Text(label, "st-breakdown-label"));
            var val = Text(value, "st-breakdown-val", "bold");
            if (warn) val.AddToClassList("warn");
            row.Add(val);
            host.Add(row);
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        void FillFeed(bool scrollToBottom = true, float preserveDistFromBottom = -1f)
        {
            if (_feed == null) return;
            _feed.Clear();
            int lastTurn = -1, today = _state.clock.Turn;
            var entries = OrderedFeedWindow(out int hiddenDays);

            if (hiddenDays > 0)
            {
                var loadOlder = DividerButton(Loc.Format("game.feed.load_older", GameText.Number(hiddenDays)), LoadOlderFeed);
                _feed.Add(loadOlder);
            }

            // เรื่องชนิดเดียวกันในวันเดียวกันรวมเป็นก้อนเดียว (กดดูเพิ่มได้) ฟีดจะสั้นลงและอ่านง่ายขึ้น
            var seenInTurn = new Dictionary<string, List<FeedEntry>>();
            var groupOf = new Dictionary<FeedEntry, List<FeedEntry>>();
            foreach (var entry in entries)
            {
                int gt = (entry.week - 1) * 3 + entry.day;
                if (string.IsNullOrEmpty(entry.key) || entry.key == "game.feed.class.learned") continue;
                string gk = gt + "|" + entry.key;
                if (!seenInTurn.TryGetValue(gk, out var list))
                {
                    list = new List<FeedEntry>();
                    seenInTurn[gk] = list;
                }
                list.Add(entry);
                groupOf[entry] = list;
            }

            foreach (var entry in entries)
            {
                int turn = (entry.week - 1) * 3 + entry.day;
                if (groupOf.TryGetValue(entry, out var members) && members.Count > 1 && members[0] != entry)
                    continue; // อยู่ในก้อนที่แสดงไปแล้ว
                if (turn != lastTurn)
                {
                    _feed.Add(Divider(entry.week, entry.day, turn == today));
                    lastTurn = turn;
                }
                VisualElement row;
                if (entry.key == "game.feed.class.learned")
                {
                    var cardData = StudyPlan.ParseLearnedNote(_state, entry);
                    row = cardData != null ? BuildLearnedNoteEntry(cardData) : BuildPlainFeedEntry(entry);
                }
                else if (groupOf.TryGetValue(entry, out var grp) && grp.Count > 1)
                {
                    row = BuildGroupedFeedEntry(grp);
                }
                else
                {
                    row = BuildPlainFeedEntry(entry);
                }
                if (_animateToday && turn == today)
                    Tween.Run(row, 0.4f, t => 1 - (1 - t) * (1 - t), t =>
                    {
                        row.style.opacity = t;
                        row.style.translate = new Translate(0, 10 * (1 - t));
                    });
                _feed.Add(row);
            }
            if (lastTurn != today) _feed.Add(Divider(_state.clock.week, _state.clock.day, true));
            _feed.Add(Box("gm-feed-end"));

            if (scrollToBottom)
            {
                EventCallback<GeometryChangedEvent> onGeo = null;
                onGeo = _ =>
                {
                    _feed.contentContainer.UnregisterCallback(onGeo);
                    ScrollToEnd();
                };
                _feed.contentContainer.RegisterCallback(onGeo);
            }
            else if (preserveDistFromBottom >= 0f)
            {
                EventCallback<GeometryChangedEvent> onGeo = null;
                onGeo = _ =>
                {
                    _feed.contentContainer.UnregisterCallback(onGeo);
                    float max = Mathf.Max(0f, _feed.contentContainer.layout.height - _feed.contentViewport.layout.height);
                    float targetY = Mathf.Clamp(_feed.contentContainer.layout.height - preserveDistFromBottom, 0f, max);
                    _feed.scrollOffset = new Vector2(0, targetY);
                    _loadingOlderFeed = false;
                };
                _feed.contentContainer.RegisterCallback(onGeo);
            }

            // เลื่อนขึ้นชิดขอบบนแล้วโหลดวันก่อนหน้าเพิ่มอัตโนมัติ
            _feed.verticalScroller.valueChanged -= OnFeedScrollChanged;
            if (hiddenDays > 0)
                _feed.verticalScroller.valueChanged += OnFeedScrollChanged;
        }

        void OnFeedScrollChanged(float val)
        {
            if (_loadingOlderFeed || _busy || _feed == null) return;
            if (val <= 8f && _feed.contentContainer.layout.height > _feed.contentViewport.layout.height + 16f)
                LoadOlderFeed();
        }

        void LoadOlderFeed()
        {
            if (_loadingOlderFeed || _feed == null) return;
            _loadingOlderFeed = true;
            float distFromBottom = Mathf.Max(0f, _feed.contentContainer.layout.height - _feed.scrollOffset.y);
            _visibleFeedDays += FeedDaysStep;
            FillFeed(scrollToBottom: false, preserveDistFromBottom: distFromBottom);
        }

        static VisualElement DividerButton(string label, Action onTap)
        {
            var row = Box("gm-divider");
            row.Add(Box("gm-divider-line"));
            var btn = Text(label, "gm-divider-label", "bold");
            row.Add(btn);
            row.Add(Box("gm-divider-line"));
            Tap(row, onTap);
            return row;
        }

        /// <summary>
        /// ฟีดเรียงตามความสำคัญในแต่ละวัน (ผู้ออกแบบเลือก 2026-12-02): เรื่องของเพื่อนสนิทขึ้นก่อน → เรื่องของผู้เล่นเอง
        /// → เพื่อนร่วมห้องหรือคนรู้จักไม่เกินวันละ 3 เรื่อง · เรียงเฉพาะช่วงวันล่าสุดที่แสดงบนหน้าจอ ไม่เรียงประวัติเก่าทั้งหมดทุกเทิร์น
        /// </summary>
        List<FeedEntry> OrderedFeedWindow(out int hiddenDays)
        {
            hiddenDays = 0;
            var result = new List<FeedEntry>();
            var feed = _state?.feed;
            if (feed == null || feed.Count == 0) return result;

            int visibleDays = Math.Max(1, _visibleFeedDays);
            int startIdx = feed.Count;
            int seenTurns = 0;
            int prevTurn = int.MinValue;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                int turn = (feed[i].week - 1) * 3 + feed[i].day;
                if (turn != prevTurn)
                {
                    if (seenTurns >= visibleDays)
                    {
                        // นับจำนวนวันที่ถูกซ่อนอยู่ด้านบนเพื่อแจ้งผู้เล่น
                        int olderPrev = int.MinValue;
                        for (int j = i; j >= 0; j--)
                        {
                            int ot = (feed[j].week - 1) * 3 + feed[j].day;
                            if (ot != olderPrev) { hiddenDays++; olderPrev = ot; }
                        }
                        break;
                    }
                    seenTurns++;
                    prevTurn = turn;
                }
                startIdx = i;
            }

            int Rank(FeedEntry e) => e.prio == TurnEngine.FeedTierCloseFriend ? 0 : e.prio == TurnEngine.FeedTierPlayer ? 1 : 2;
            var day = new List<FeedEntry>();
            int curTurn = int.MinValue;
            void Flush()
            {
                int known = 0;
                foreach (var e in day.Select((e, idx) => (e, idx)).OrderBy(x => Rank(x.e)).ThenBy(x => x.idx).Select(x => x.e))
                {
                    if (Rank(e) == 2 && ++known > TurnEngine.FeedKnownPerDay) continue;
                    result.Add(e);
                }
            }
            for (int i = startIdx; i < feed.Count; i++)
            {
                var entry = feed[i];
                int turn = (entry.week - 1) * 3 + entry.day;
                if (turn != curTurn && day.Count > 0)
                {
                    Flush();
                    day.Clear();
                }
                curTurn = turn;
                day.Add(entry);
            }
            if (day.Count > 0) Flush();
            return result;
        }

        VisualElement BuildPlainFeedEntry(FeedEntry entry)
        {
            var row = Box("gm-entry");
            var kind = Enum.TryParse(entry.icon, out LineIconKind parsed) ? parsed : LineIconKind.Info;
            var badge = Box("gm-entry-badge", FeedTone(kind));
            badge.Add(Icon(kind, "gm-entry-icon"));
            row.Add(badge);
            row.Add(Text(GameText.Feed(_state, entry), "gm-entry-text"));
            return row;
        }

        /// <summary>สีประจำหมวดของเรื่องในฟีด ให้แยกหมวดได้ด้วยสายตา (เรียน · คน · หัวใจ · เงินและรางวัล · เตือน · ทั่วไป)</summary>
        static string FeedTone(LineIconKind kind)
        {
            switch (kind)
            {
                case LineIconKind.Book: case LineIconKind.BookCrit: case LineIconKind.BookWarn:
                case LineIconKind.GraduationCap: case LineIconKind.ExamPaper: case LineIconKind.School:
                case LineIconKind.PlaceClassroom: case LineIconKind.PlaceLibrary: case LineIconKind.PlaceLab:
                case LineIconKind.PlaceTeachersRoom: case LineIconKind.Search:
                    return "t-study";
                case LineIconKind.Users: case LineIconKind.Chat: case LineIconKind.Megaphone:
                    return "t-people";
                case LineIconKind.Heart: case LineIconKind.Smile:
                    return "t-heart";
                case LineIconKind.Coin: case LineIconKind.Trophy: case LineIconKind.Star: case LineIconKind.Flag:
                    return "t-reward";
                case LineIconKind.FaceWarn: case LineIconKind.FaceCrit: case LineIconKind.Wrench:
                case LineIconKind.MedicalCross: case LineIconKind.Clock:
                    return "t-warn";
                case LineIconKind.Check: case LineIconKind.Shield:
                    return "t-good";
                default:
                    return "t-plain";
            }
        }

        /// <summary>เรื่องชนิดเดียวกันหลายเรื่องในวันเดียว: แสดงเรื่องแรก แล้วมีปุ่มกดดูที่เหลือ</summary>
        VisualElement BuildGroupedFeedEntry(List<FeedEntry> members)
        {
            var wrap = Box("gm-entry-group");
            wrap.Add(BuildPlainFeedEntry(members[0]));
            var extra = Box("gm-entry-extra");
            extra.style.display = DisplayStyle.None;
            for (int i = 1; i < members.Count; i++) extra.Add(BuildPlainFeedEntry(members[i]));
            wrap.Add(extra);

            int more = members.Count - 1;
            var chip = Box("gm-entry-more");
            var label = Text(Loc.Format("game.feed.more_similar", more), "gm-entry-more-txt", "bold");
            chip.Add(label);
            bool open = false;
            Tap(chip, () =>
            {
                open = !open;
                extra.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                label.text = open ? Loc.Get("game.feed.less") : Loc.Format("game.feed.more_similar", more);
            }, SfxId.Tab);
            wrap.Add(chip);
            return wrap;
        }

        VisualElement BuildLearnedNoteEntry(StudyPlan.LearnedNoteCard note)
        {
            var row = Box("gm-entry");
            row.Add(Icon(LineIconKind.GraduationCap, "gm-entry-icon"));

            string nick = _state.Me != null ? GameText.Nick(_state.Me) : (_state.character?.nickname ?? "");
            string text = !string.IsNullOrEmpty(nick)
                ? Loc.Format("game.feed.class.learned_short", nick, note.SubjectName, note.Prompt)
                : Loc.Format("game.feed.class.learned", note.SubjectName, note.Prompt);

            row.Add(Text(text, "gm-entry-text"));
            return row;
        }

        void ScrollToEnd()
        {
            float max = _feed.contentContainer.layout.height - _feed.contentViewport.layout.height;
            if (float.IsNaN(max)) return;
            _feed.scrollOffset = new Vector2(0, Mathf.Max(0, max));
        }

        static VisualElement Divider(int week, int day, bool today)
        {
            var row = Box("gm-divider");
            row.EnableInClassList("today", today);
            row.Add(Box("gm-divider-line"));
            row.Add(Text(today ? Loc.Get("game.today") : GameText.DayTitle(week, day), "gm-divider-label", "bold"));
            row.Add(Box("gm-divider-line"));
            return row;
        }

        // ================= เดินวัน =================

        public void Advance()
        {
            if (_busy || _closed) return;
            if (_state?.player != null && _state.player.ended)
            {
                SocialModals.OpenEndingModal(Root, _state, Exit);
                return;
            }
            // จบ ม.6 แล้วเกมจบ ไม่เดินวันต่อ
            if (_state?.study != null && _state.study.graduated)
            {
                EnsureStudyView().OpenGraduationModal(Exit);
                return;
            }
            // กิจกรรมภาคบังคับยังไม่เสร็จ: ยังเดินวันต่อไม่ได้
            if (RequiredActivitySystem.Pending(_state).Count > 0)
            {
                Toast(Loc.Get("game.required.blocked"));
                return;
            }
            // เหตุการณ์ในห้องเรียน: ให้ผู้เล่นตัดสินใจก่อนสรุปผลเทิร์น แล้วค่อยเดินวันต่อ
            if (ClassroomEventSystem.TryRoll(_state))
            {
                try { GameSave.Save(_state); }
                catch (Exception e) { Debug.LogException(e); }
                EnsureStudyView().OpenClassEventModal(DoAdvance);
                return;
            }
            DoAdvance();
        }

        void DoAdvance()
        {
            if (_busy || _closed || (_state?.player != null && _state.player.ended) || (_state?.study != null && _state.study.graduated)) return;
            _busy = true;
            SfxPlayer.Play(SfxId.PageFlip);
            TurnEngine.Advance(_state);
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
            _visibleFeedDays = InitialFeedDays;
            _loadingOlderFeed = false;
            _animateToday = true;
            Build();
            _animateToday = false;
            Root.schedule.Execute(() => _busy = false).StartingIn(120);
        }

        // ================= ตั้งค่าและออก =================

        void OpenWardrobe()
        {
            if (_closed || _busy || Root.Q("game-wardrobe") != null) return;
            var wardrobe = new CharacterCreationScreen(Root, null, draft =>
            {
                _state.character.CopyOutfitFrom(draft);
                Build();
                try { GameSave.Save(_state); }
                catch (Exception e) { Debug.LogException(e); Toast(Loc.Get("game.save_failed")); }
            }, _state.character);
            wardrobe.Root.style.paddingTop = Root.style.paddingTop;
            wardrobe.Root.style.paddingBottom = Root.style.paddingBottom;
        }

        void OpenMenu()
        {
            FloatMenu.Open(Root, _gear, new List<(string, string, bool, Action)>
            {
                (Loc.Get("game.menu.wardrobe"), Loc.Get("game.menu.wardrobe_sub"), false, OpenWardrobe),
                (Loc.Get("game.fashion.title"), Loc.Get("game.fashion.sub"), false, () =>
                    FashionView.Open(Root, _state, code =>
                    {
                        FashionSystem.SetPolicy(_state, code);
                        Build();
                        try { GameSave.Save(_state); }
                        catch (Exception e) { Debug.LogException(e); Toast(Loc.Get("game.save_failed")); }
                    })),
                (Loc.Get("game.yearbook.title"), Loc.Get("game.yearbook.sub"), false, () => YearbookView.Open(Root, _state, _state.Me)),
                (Loc.Get("game.admin.title"), Loc.Get("game.admin.sub"), false, () =>
                    AdminPanel.Open(Root, _state, () => { Build(); CheckPendingExamOrReport(); })),
                (Loc.Get("game.menu.exit"), Loc.Get("game.menu.exit_sub"), false, Exit),
            });
        }

        public void SaveCopy()
        {
            if (_closed) return;
            bool ok = true;
            try { SaveSlots.SaveManual(_state); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            if (ok) SfxPlayer.Play(SfxId.CameraShutter);
            Toast(Loc.Get(ok ? "game.saved" : "game.save_failed"));
        }

        /// <summary>
        /// การ์ดแจ้งเตือนเล็กด้านล่าง (ผู้ออกแบบสั่ง 2026-12-11 แทนแถบดำที่จางหายเอง)
        /// ลอยเหนือขอบล่าง มุมโค้งรอบด้าน ไอคอนวงกลมสีอ่อน ข้อความ และปุ่ม "ตกลง" สีอ่อน
        /// ปิดได้ด้วยปุ่ม แตะพื้นหลัง หรือปุ่มย้อนกลับของเครื่อง · ทุกหน้าที่เคยใช้แถบดำ (การเรียน ชมรม บันทึกเกม) ใช้การ์ดนี้
        /// </summary>
        void Toast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Root.Q("gm-notice")?.RemoveFromHierarchy();
            var scrim = Box("gm-notice-scrim");
            scrim.name = "gm-notice";
            var card = Box("gm-notice-card");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            var row = Box("gm-notice-row");
            var badge = Box("gm-notice-badge");
            badge.Add(Icon(LineIconKind.Info, "gm-notice-icon"));
            row.Add(badge);
            row.Add(Text(message, "gm-notice-txt", "medium"));
            card.Add(row);
            var ok = Box("gm-notice-ok");
            ok.Add(Text(Loc.Get("game.placement.ok"), "gm-notice-ok-txt", "bold"));
            card.Add(ok);
            scrim.Add(card);
            Root.Add(scrim);

            bool closing = false;
            void Close()
            {
                if (closing) return;
                closing = true;
                Tween.Run(card, 0.18f, t => t, t =>
                {
                    scrim.style.opacity = 1f - t;
                    card.style.translate = new Translate(0, 40f * t);
                }, scrim.RemoveFromHierarchy);
            }
            Tap(ok, Close);
            Tap(scrim, Close);

            scrim.style.opacity = 0;
            Tween.Run(card, 0.26f, UnityEngine.UIElements.Experimental.Easing.OutCubic, t =>
            {
                scrim.style.opacity = Mathf.Clamp01(t * 1.6f);
                card.style.translate = new Translate(0, 60f * (1f - t));
            });
        }

        public void Exit()
        {
            if (_closed) return;
            _closed = true;
            Root.RemoveFromHierarchy();
            _onExit();
        }

        // ================= แถบแท็บ =================

        VisualElement BuildTabs()
        {
            var bar = Box("gm-tabs");
            foreach (var (id, icon) in Tabs)
            {
                var tab = Box("gm-tab");
                tab.name = "gm-tab-" + id;
                tab.EnableInClassList("selected", id == _tab);
                var tabIcon = Icon(icon, "gm-tab-icon");
                tabIcon.emphasized = id == _tab;
                tab.Add(tabIcon);
                tab.Add(Text(Loc.Get("game.tab." + id), "gm-tab-label"));
                Tap(tab, () => SelectTab(id), SfxId.Tab);
                _tabList.Add(tab);
                bar.Add(tab);
            }
            return bar;
        }

        void MountPage(string id, VisualElement fresh)
        {
            int tabIdx = Array.FindIndex(Tabs, t => t.id == id);
            if (tabIdx < 0 || tabIdx >= _pageList.Count || _pageList[tabIdx].parent == null) return;
            var pages = _pageList[tabIdx].parent;
            int idx = pages.IndexOf(_pageList[tabIdx]);
            fresh.name = "gm-page-" + id;
            pages.RemoveAt(idx);
            pages.Insert(idx, fresh);
            _pageList[tabIdx] = fresh;
        }

        public void SelectTab(string id)
        {
            _tab = id;
            if (id == "me")
            {
                if (!_meMounted || _meDirty) SyncMeIfNeeded();
            }
            else if (id == "study")
            {
                if (!_studyMounted)
                {
                    MountPage("study", EnsureStudyView().Build());
                    _studyMounted = true;
                    _studyDirty = false;
                }
                else if (_studyDirty)
                {
                    _studyView?.Refresh();
                    _studyDirty = false;
                }
                else
                {
                    _studyView?.Refresh();
                }
            }
            // แท็บผู้คนสร้างครั้งแรกเมื่อเปิด และอัปเดตเฉพาะตอนข้อมูลเปลี่ยน
            else if (id == "people")
            {
                if (!_peopleMounted)
                {
                    MountPage("people", EnsurePeopleView().Build());
                    _peopleMounted = true;
                }
                else
                {
                    _peopleView?.RefreshIfStale();
                }
            }
            else if (id == "life")
            {
                if (!_lifeMounted)
                {
                    MountPage("life", EnsureLifeView().Build());
                    _lifeMounted = true;
                }
                else _lifeView?.Refresh();
            }
            else if (id == "places")
            {
                if (!_placesMounted)
                {
                    MountPage("places", EnsurePlaceView().Build());
                    _placesMounted = true;
                    _placesDirty = false;
                }
                else if (_placesDirty)
                {
                    _placeView?.Refresh();
                    _placesDirty = false;
                }
                else
                {
                    _placeView?.Refresh();
                }
            }

            for (int i = 0; i < Tabs.Length; i++)
            {
                _pageList[i].EnableInClassList("hidden", Tabs[i].id != id);
                _tabList[i].EnableInClassList("selected", Tabs[i].id == id);
                _tabList[i].Q<LineIcon>().emphasized = Tabs[i].id == id;
            }
        }

        static VisualElement Placeholder(string id)
        {
            var page = Box("gm-page", "gm-placeholder");
            page.Add(Text(Loc.Get("game.tab." + id), "gm-placeholder-title", "bold"));
            page.Add(Text(Loc.Get("game.placeholder"), "gm-placeholder-copy"));
            return page;
        }

        void SafeArea()
        {
            if (Screen.width <= 0 || Root.panel == null) return;
            float scale = Root.panel.visualTree.layout.width / Screen.width;
            Root.style.paddingTop = Mathf.Max(12, (Screen.height - Screen.safeArea.yMax) * scale);
            Root.style.paddingBottom = Mathf.Max(8, Screen.safeArea.yMin * scale);
        }

        sealed class StatRing : VisualElement
        {
            const float Width = 4f;
            float _value;

            public float Value
            {
                get => _value;
                set { _value = value; MarkDirtyRepaint(); }
            }

            public StatRing()
            {
                AddToClassList("gm-stat-ring");
                generateVisualContent += Draw;
                RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
            }

            void Draw(MeshGenerationContext ctx)
            {
                var rect = contentRect;
                float size = Mathf.Min(rect.width, rect.height);
                if (size <= 0f) return;
                float radius = size / 2f - Width / 2f;
                var p = ctx.painter2D;
                p.lineWidth = Width;
                p.lineCap = LineCap.Round;
                p.strokeColor = resolvedStyle.borderTopColor;
                p.BeginPath();
                p.Arc(rect.center, radius, 0f, 360f);
                p.Stroke();
                float v = Mathf.Clamp01(_value / 100f);
                if (v <= 0f) return;
                p.strokeColor = resolvedStyle.color;
                p.BeginPath();
                p.Arc(rect.center, radius, -90f, -90f + 360f * v);
                p.Stroke();
            }
        }
    }
}
