using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.School;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าห้องสมุดกลาง (docs/zone1-rooms.md ส่วนที่ 2.6 กับ 3) การ์ดระบบเด่น 4 ใบ แตะแล้วเปิดแผ่นของระบบนั้น
    /// กับส่วนที่ห้องส่วนกลางทุกห้องใช้ร่วมกัน: กล่องสภาพห้องและแท็บ "ดูแล" บนการ์ดสิ่งของ
    /// </summary>
    public sealed partial class PlaceView
    {
        VisualElement _libSheet;
        Action _renderLib;
        BookKind _libKind = BookKind.Text;
        string _libOpenBook;

        internal static string LibText(string key, params object[] args) => Loc.Format("game.lib." + key, args);
        internal static string WhyLib(string key) => key == null ? null : Loc.Get(key);

        // ================= ห้องส่วนกลาง: สภาพห้อง =================

        VisualElement BuildCommonRoomOverview(PlaceDef place, int cond, PlaceConditionTier tier)
        {
            var box = Box("pl-cond-box", TierClass(tier));
            var top = Box("pl-cond-box-top");
            top.Add(Text(RoomText("common.condition"), "pl-cond-box-lbl", "bold"));
            top.Add(Text(Loc.Format("game.place.cond_full", cond, TierLabel(tier)), "pl-cond-box-val", "bold"));
            box.Add(top);
            var track = Box("pl-cond-track");
            var fill = Box("pl-cond-fill", TierClass(tier));
            fill.style.width = Length.Percent(cond);
            track.Add(fill);
            box.Add(track);

            var inv = RoomItemSystem.EnsureOwn(_state, place.Id);
            if (inv == null) return box;
            int urgent = inv.items.Count(x => Warn(x, x.condition));
            var open = Box("pl-card-cta");
            open.Add(Text(urgent > 0 ? RoomText("common.open_n", urgent) : RoomText("common.open"), "pl-card-cta-txt", "bold"));
            Tap(open, () =>
            {
                _itemsTitle = null;
                CommonRoomSystem.Enter(_state, place.Id);
                OpenRoomItems(inv);
            }, SfxId.SheetOpen);
            box.Add(open);
            return box;
        }

        /// <summary>แท็บ "ดูแล" ของห้องส่วนกลาง: แจ้งครูผู้ดูแล หรืออาสาช่วยซ่อมทีละสาเหตุ ค่าอะไหล่ใช้งบดูแลห้อง</summary>
        void FillCare(VisualElement body, RoomInventory inv, RoomItemRuntime x, string name, Action rerender)
        {
            var teacher = CommonRoomSystem.Caretaker(_state, inv.placeId);
            string who = teacher != null ? GameText.TeacherName(teacher) : RoomText("common.caretaker");
            var causes = (x.causes ?? new List<RoomCauseRuntime>()).OrderByDescending(k => k.damage).ToList();
            if (causes.Count == 0)
            {
                body.Add(Text(RoomText("nothing"), "ri-good", "ri-empty"));
                return;
            }
            int at = CommonRoomSystem.Queue(inv).Select(q => q.item.id).Distinct().ToList().IndexOf(x.id);
            body.Add(Text(at >= 0 ? RoomText("common.queue", who, at + 1) : RoomText("common.no_queue", who), "ri-pay-note"));

            string why = CommonRoomSystem.ReportBlocker(_state, x.id);
            Option(body, RoomText("common.report", who), null, WhyLib(why), () =>
            {
                int respect = CommonRoomSystem.TryReport(_state, x.id);
                AfterAction(rerender);
                SfxPlayer.Play(SfxId.Positive);
                var tiles = new List<VisualElement>();
                AddDelta(tiles, LineIconKind.Star, RoomText("fx.mate_resp", who), respect);
                ShowResult(name, RoomText("common.reported", who, name), tiles);
            });

            foreach (var k in causes)
            {
                var r = RoomDamageCatalog.RepairFor(k.id);
                if (r == null) continue;
                string causeId = k.id;
                var group = Box("ri-cause");
                group.Add(Text(Loc.Get(RoomDamageCatalog.CauseKey(causeId)), "ri-cause-name", "bold"));
                int fail = RoomRepairSystem.FailChance(_state, r);
                string sub = Join(RoomText("cost.energy", r.EnergyPerTurn),
                    r.Parts > 0 ? RoomText("common.parts", r.Parts) : "", fail > 0 ? RoomText("cost.fail_pct", fail) : "");
                Option(group, RoomText("repair." + r.Id), sub, WhyText(CommonRoomSystem.VolunteerBlocker(_state, x.id, causeId), r),
                    () => RunVolunteerRepair(inv, x, causeId, who, name, rerender));
                body.Add(group);
            }
        }

        void RunVolunteerRepair(RoomInventory inv, RoomItemRuntime x, string causeId, string who, string name, Action rerender)
        {
            var before = Take(inv, x, -1);
            var teacher = CommonRoomSystem.Caretaker(_state, inv.placeId);
            int trust = teacher == null ? 0 : PeopleSystem.FindTeacherRelation(_state, teacher.id)?.trust ?? 0;
            var o = CommonRoomSystem.TryVolunteer(_state, x.id, causeId);
            if (!o.Ok)
            {
                _toast?.Invoke(Loc.Get(CommonRoomSystem.VolunteerBlocker(_state, x.id, causeId) ?? "game.room.why.none"));
                return;
            }
            AfterAction(rerender);
            var tiles = Deltas(before, inv, x, -1);
            if (teacher != null)
                AddDelta(tiles, LineIconKind.Shield, RoomText("fx.mate_trust", who), (PeopleSystem.FindTeacherRelation(_state, teacher.id)?.trust ?? trust) - trust);
            SfxPlayer.Play(o.Failed ? SfxId.None : SfxId.Positive);
            ShowResult(name, o.Failed ? RoomText("res.failed", name) : RoomText("common.volunteered", who, name), tiles);
        }

        static void AddDelta(List<VisualElement> tiles, LineIconKind icon, string label, int delta, bool lowerIsGood = false)
        {
            if (delta != 0) tiles.Add(SocialModals.StatTile(icon, label, (delta > 0 ? "+" : "-") + Math.Abs(delta), lowerIsGood ? delta < 0 : delta > 0));
        }

        // ================= การ์ดระบบเด่น 4 ใบ =================

        VisualElement BuildLibraryCards(bool banned)
        {
            var wrap = Box("lib-cards");
            if (banned)
                wrap.Add(Text(LibText("banned", When(_state.places.library.bannedUntilTurn)), "lib-note", "warn", "bold"));
            var loans = LibrarySystem.MyLoans(_state);
            var lib = _state.places.library;

            string mine = null;
            bool mineWarn = false;
            if (loans.Count > 0)
            {
                mine = DueText(loans[0].dueTurn);
                mineWarn = loans[0].dueTurn <= _state.clock.Turn;
            }
            if (!mineWarn && lib.fines > 0) { mine = LibText("fines", lib.fines); mineWarn = true; }
            var first = Box("lib-card-row");
            first.Add(LibCard(LineIconKind.Book, "mine", mine, mineWarn, () => OpenLibSheet("mine", FillMyBooks)));
            wrap.Add(first);
            // ห้ามเข้าอยู่: เหลือแค่คืนหนังสือกับจ่ายค่าปรับ ตู้หยอดคืนอยู่หน้าห้อง
            if (banned) { first.Add(Box("lib-card", "blank")); return wrap; }

            string held = lib.holds.Any(h => h.readyUntil >= 0) ? LibText("hold_ready") : null;
            first.Add(LibCard(LineIconKind.ItemBookshelf, "search", held, false, () => { _libOpenBook = null; OpenLibSheet("search", FillSearch); }));

            var second = Box("lib-card-row");
            bool moved = lib.movedTurn == _state.clock.Turn;
            string seat = moved ? LibText("moved") : lib.seatTurn == _state.clock.Turn ? SeatName(LibrarySystem.Seat(_state)) : null;
            second.Add(LibCard(LineIconKind.ItemLibCarrel, "seat", seat, moved, () => OpenLibSheet("seat", FillSeats)));
            var v = lib.volunteer;
            string shift = !v.active ? null : ShiftOpen() ? LibText("shift_today") : LibText("shift_next", When(NextShiftTurn()));
            second.Add(LibCard(LineIconKind.ItemLibBookCart, "volunteer", shift, false, () => OpenLibSheet("volunteer", FillVolunteer)));
            wrap.Add(second);
            return wrap;
        }

        VisualElement LibCard(LineIconKind icon, string id, string status, bool warn, Action open)
            => RoomCard("pl-lib-" + id, icon, LibText("card." + id), status, warn, open);

        /// <summary>การ์ดระบบเด่นของห้องส่วนกลาง: ไอคอน ชื่อ และบรรทัดสถานะ</summary>
        VisualElement RoomCard(string name, LineIconKind icon, string label, string status, bool warn, Action open)
        {
            var card = Box("lib-card");
            card.name = name;
            var circle = Box("lib-card-circle");
            var ic = Icon(icon, "lib-card-icon");
            ic.emphasized = true;
            circle.Add(ic);
            card.Add(circle);
            card.Add(Text(label, "lib-card-title", "bold"));
            if (!string.IsNullOrEmpty(status))
            {
                var line = Text(status, "lib-card-status", "medium");
                line.EnableInClassList("warn", warn);
                card.Add(line);
            }
            Tap(card, open, SfxId.SheetOpen);
            return card;
        }

        // ---------- แผ่นของแต่ละระบบ ----------

        void OpenLibSheet(string id, Action<VisualElement> fill) => OpenRoomSheet(LibText("card." + id), fill);

        void OpenRoomSheet(string label, Action<VisualElement> fill)
        {
            CloseLibSheet();
            var scrim = _libSheet = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-library-sheet";
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) { SfxPlayer.Play(SfxId.SheetClose); CloseLibSheet(); } });
            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "pl-place-sheet");
            var head = Box("soc-page-head");
            var title = Box("soc-page-title");
            title.style.marginLeft = 0;
            title.Add(Text(label, "soc-page-title-txt", "bold"));
            head.Add(title);
            var close = Box("gm-sheet-icon-btn");
            close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(close, CloseLibSheet, SfxId.SheetClose);
            head.Add(close);
            sheet.Add(head);
            var body = VerticalScroll("soc-page-body");
            sheet.Add(body);
            scrim.Add(sheet);
            _overlayHost.Add(scrim);
            _renderLib = () =>
            {
                var offset = body.scrollOffset;
                body.Clear();
                body.Add(BuildResourceBar(compact: true));
                fill(body);
                body.schedule.Execute(() => body.scrollOffset = offset);
            };
            _renderLib();
        }

        void CloseLibSheet()
        {
            _renderLib = null;
            _libSheet?.RemoveFromHierarchy();
            _libSheet = null;
        }

        /// <summary>ทำอะไรในห้องสมุดสำเร็จแล้ว: วาดหน้าห้องกับแผ่นที่เปิดอยู่ใหม่</summary>
        void AfterLibrary()
        {
            _onStateChanged?.Invoke();
            Refresh();
            _renderLib?.Invoke();
        }

        /// <summary>ปิดการ์ดผลแล้ว ถ้ามีเหตุการณ์เกิดขึ้นในห้องที่เปิดอยู่ พากลับไปที่การ์ดเหตุการณ์</summary>
        void ShowLibraryEvent()
        {
            if (!CommonRoomSystem.IsCommon(_openPlaceId) || !PlaceEventSystem.HasPendingAt(_state, _openPlaceId)) return;
            CloseLibSheet();
            var ev = _overlay?.Q(className: "pl-ev-card");
            ev?.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(ev);
        }

        /// <summary>ครูบรรณารักษ์เดินมาเตือนหลังผู้เล่นทำเสียงดัง</summary>
        void ShowLibraryNotice()
        {
            if (ShowStaffNotice()) return;
            string notice = LibrarySystem.TakeNotice(_state);
            if (notice == null) return;
            var teacher = LibrarySystem.Librarian(_state);
            string who = teacher != null ? GameText.TeacherName(teacher) : LibText("role_teacher");
            if (notice == "banned")
            {
                CloseAllRoomItems();
                CloseLibSheet();
                Refresh();
            }
            SocialModals.OpenResultCard(_overlayHost, _state, who, null, null, body =>
            {
                body.Add(Text(LibText("notice." + notice, who), "soc-fx-headline", "bold"));
                int loss = _state.places.library.noticeLoss;
                if (notice == "banned" && loss > 0)
                    body.Add(SocialModals.StatGrid(new List<VisualElement> { SocialModals.StatTile(LineIconKind.Shield, Loc.Get("game.stat.conduct"), "-" + loss, false) }));
            }, null, teacher: teacher, tone: -1);
        }

        // ---------- วันเวลา ----------

        /// <summary>"วันศุกร์" · "วันศุกร์หน้า" · "วันศุกร์ อีก 2 สัปดาห์"</summary>
        string When(int turn) => When(_state, turn);

        internal static string When(GameState s, int turn)
        {
            int weeks = turn / SchoolProfile.TurnsPerWeek - s.clock.Turn / SchoolProfile.TurnsPerWeek;
            return LibText("when." + Math.Max(0, Math.Min(2, weeks)), Loc.Get("game.day." + turn % SchoolProfile.TurnsPerWeek), weeks);
        }

        string DueText(int dueTurn) => DueText(_state, dueTurn);

        internal static string DueText(GameState s, int dueTurn)
        {
            int left = dueTurn - s.clock.Turn;
            return left < 0 ? LibText("due_late") : left == 0 ? LibText("due_today") : LibText("due", When(s, dueTurn));
        }

        // ---------- หนังสือของฉัน ----------

        string BookProgress(BookDef b) => BookProgress(_state, b);

        internal static string BookProgress(GameState s, BookDef b)
            => LibrarySystem.Finished(s, b.Id) ? LibText("finished") : LibText("page", LibrarySystem.PagesRead(s, b.Id), b.Pages);

        internal static VisualElement ReadBadges(ReadPlan plan)
        {
            var row = Box("ri-chip-row");
            row.Add(CostBadge(LineIconKind.Bolt, "-" + plan.Energy, "energy"));
            if (plan.StudyEnergy > 0) row.Add(CostBadge(LineIconKind.Book, "-" + plan.StudyEnergy, "energy"));
            row.Add(CostBadge(LineIconKind.Check, LibText("pages", plan.Pages), "free"));
            return row;
        }

        void AddReadOption(VisualElement parent, BookDef b, bool here, string label)
        {
            var plan = LibrarySystem.Plan(_state, b, here);
            Option(parent, label, null, WhyLib(plan.Why), () => RunRead(b, here), ReadBadges(plan));
        }

        void FillMyBooks(VisualElement body)
        {
            var lib = _state.places.library;
            bool banned = LibrarySystem.Banned(_state);
            if (lib.fines > 0)
            {
                var box = Box("ri-cause");
                box.Add(Text(LibText("fines", lib.fines), "ri-cause-name", "bold"));
                Option(box, LibText("act.pay"), LibText("fines_note"), _state.player.money <= 0 ? Loc.Get("game.room.why.money") : null, RunPay);
                body.Add(box);
            }
            var loans = LibrarySystem.MyLoans(_state);
            foreach (var l in loans)
            {
                var loan = l;
                var b = LibraryCatalog.Find(l.bookId);
                if (b == null) continue;
                var box = Box("ri-cause");
                box.Add(Text(b.Title, "ri-cause-name", "bold"));
                box.Add(Text(BookProgress(b), "ri-opt-sub"));
                var due = Text(DueText(l.dueTurn), "ri-opt-sub", "medium");
                due.EnableInClassList("warn", l.dueTurn <= _state.clock.Turn);
                box.Add(due);
                if (!banned && !LibrarySystem.Finished(_state, b.Id)) AddReadOption(box, b, true, LibText("act.read_on"));
                if (!banned) Option(box, LibText("act.renew"), LibText("renew_sub"), WhyLib(LibrarySystem.RenewBlocker(_state, l)), () => RunRenew(loan, b));
                int cost = LibrarySystem.ReturnEnergy(_state);
                Option(box, LibText("act.return"), cost > 0 ? LibText("return_desk") : null, WhyLib(LibrarySystem.ReturnBlocker(_state, l)), () => RunReturn(loan, b));
                body.Add(box);
            }
            foreach (var h in lib.holds)
            {
                var b = LibraryCatalog.Find(h.bookId);
                if (b == null) continue;
                var box = Box("ri-cause");
                box.Add(Text(b.Title, "ri-cause-name", "bold"));
                box.Add(Text(h.readyUntil >= 0 ? LibText("hold_until", When(h.readyUntil)) : LibText("hold_wait"), "ri-opt-sub"));
                if (h.readyUntil >= 0 && !banned) Option(box, LibText("act.borrow"), null, WhyLib(LibrarySystem.BorrowBlocker(_state, b)), () => RunBorrow(b), EnergyBadge(LibrarySystem.BorrowEnergy(_state, b)));
                Option(box, LibText("act.unhold"), null, null, () => { LibrarySystem.CancelHold(_state, b.Id); AfterLibrary(); });
                body.Add(box);
            }
            var paused = banned ? new List<BookDef>() : StartedBooks().Where(b => LibrarySystem.MyLoan(_state, b.Id) == null).ToList();
            if (paused.Count > 0) body.Add(Text(LibText("sec.started"), "ri-sec-head", "bold"));
            foreach (var b in paused)
            {
                var box = Box("ri-cause");
                box.Add(Text(b.Title, "ri-cause-name", "bold"));
                box.Add(Text(BookProgress(b), "ri-opt-sub"));
                AddReadOption(box, b, true, LibText("act.read_on"));
                body.Add(box);
            }
            var done = lib.reads.Where(r => r.finished).Select(r => LibraryCatalog.Find(r.bookId)).Where(b => b != null).ToList();
            if (done.Count > 0)
            {
                body.Add(Text(LibText("sec.finished", done.Count), "ri-sec-head", "bold"));
                foreach (var b in done) body.Add(Text(b.Title, "lib-done", "medium"));
            }
            if (loans.Count + lib.holds.Count + paused.Count + done.Count == 0 && lib.fines <= 0)
                body.Add(Text(LibText("mine_empty"), "ri-good", "ri-empty"));
        }

        /// <summary>เล่มที่อ่านค้างไว้และยังอยู่ในห้องสมุด</summary>
        List<BookDef> StartedBooks()
            => _state.places.library.reads.Where(r => !r.finished && r.pages > 0).Select(r => LibraryCatalog.Find(r.bookId))
                .Where(b => b != null && LibrarySystem.InStock(_state, b)).ToList();

        static VisualElement EnergyBadge(int energy)
        {
            var row = Box("ri-chip-row");
            row.Add(CostBadge(LineIconKind.Bolt, energy > 0 ? "-" + energy : "0", energy > 0 ? "energy" : "free"));
            return row;
        }

        // ---------- ค้นหาหนังสือ ----------

        void FillSearch(VisualElement body)
        {
            var kinds = Box("lib-kinds");
            foreach (BookKind kind in Enum.GetValues(typeof(BookKind)))
            {
                var k = kind;
                var pill = Box("ri-button");
                pill.EnableInClassList("primary", _libKind == k);
                pill.Add(Text(LibText("kind." + k), "ri-label", "bold"));
                Tap(pill, () => { _libKind = k; _libOpenBook = null; _renderLib?.Invoke(); }, SfxId.Tab);
                kinds.Add(pill);
            }
            body.Add(kinds);
            bool catalog = LibrarySystem.CatalogWorks(_state);
            if (!catalog) body.Add(Text(LibText("catalog_down"), "lib-note", "warn", "medium"));

            bool senior = (_state.MyRoom?.grade ?? 1) >= 4;
            foreach (var b in LibrarySystem.Stock(_state).Where(b => b.Kind == _libKind).OrderBy(b => b.Kind == BookKind.Text && b.Senior != senior ? 1 : 0))
                body.Add(BookRow(b, catalog));
        }

        VisualElement BookRow(BookDef b, bool catalog)
        {
            bool open = _libOpenBook == b.Id;
            var loan = LibrarySystem.MyLoan(_state, b.Id);
            int free = LibrarySystem.Available(_state, b);
            var card = Box("pl-mate");
            card.EnableInClassList("open", open);
            var row = Box("lib-book");
            var txt = Box("ri-opt-txt");
            txt.Add(Text(b.Title, "ri-opt-label", "bold"));
            string about = b.Kind == BookKind.Skill ? TopicName(b.Topic) : null;
            string pages = LibrarySystem.PagesRead(_state, b.Id) > 0 ? BookProgress(b) : LibText("pages", b.Pages);
            txt.Add(Text(Join(about, pages), "ri-opt-sub"));
            string state = loan != null ? LibText("st.mine") : !catalog ? null
                : LibrarySystem.MyHold(_state, b.Id) is { } h ? (h.readyUntil >= 0 ? LibText("hold_until", When(h.readyUntil)) : LibText("hold_wait"))
                : free <= 0 ? (LibrarySystem.NextReturn(_state, b) is var back && back >= _state.clock.Turn ? LibText("st.out_until", When(back)) : LibText("st.out"))
                : LibrarySystem.Misplaced(_state, b) ? LibText("st.misplaced") : LibText("st.free", free);
            if (state != null)
            {
                var s = Text(state, "ri-opt-sub", "medium");
                s.EnableInClassList("free", loan == null && free > 0 && catalog);
                txt.Add(s);
            }
            row.Add(txt);
            var chev = Icon(LineIconKind.ChevronDown, "ri-opt-chev");
            if (open) chev.style.rotate = new Rotate(180f);
            row.Add(chev);
            Tap(row, () => { _libOpenBook = open ? null : b.Id; _renderLib?.Invoke(); }, SfxId.Select);
            card.Add(row);
            if (!open) return card;

            var menu = Box("pl-mate-menu");
            if (!LibrarySystem.Finished(_state, b.Id)) AddReadOption(menu, b, true, LibText("act.read_here"));
            if (loan == null)
            {
                Option(menu, LibText("act.borrow"), null, WhyLib(LibrarySystem.BorrowBlocker(_state, b)), () => RunBorrow(b), EnergyBadge(LibrarySystem.BorrowEnergy(_state, b)));
                if (catalog && free <= 0 && LibrarySystem.MyHold(_state, b.Id) == null)
                    Option(menu, LibText("act.hold"), LibText("hold_sub"), WhyLib(LibrarySystem.HoldBlocker(_state, b)), () => RunHold(b));
            }
            card.Add(menu);
            return card;
        }

        static string TopicName(string topic)
            => topic == "pol" ? LibText("topic.pol")
            : topic.StartsWith("cr") ? RoomText("skill." + topic[2]) : RoomText("gskill." + topic[2]);

        // ---------- เลือกที่นั่ง ----------

        static string SeatName(LibrarySeat seat) => LibText("seat." + seat);

        void FillSeats(VisualElement body)
        {
            var quiet = Box("ri-cause");
            quiet.Add(Text(Loc.Get(LibrarySystem.QuietKey(_state)), "ri-cause-name", "bold"));
            quiet.Add(Text(Loc.Get(LibrarySystem.QuietKey(_state) + ".fx"), "ri-opt-sub", "lib-quiet-fx"));
            body.Add(quiet);
            foreach (LibrarySeat seat in Enum.GetValues(typeof(LibrarySeat)))
            {
                var st = seat;
                bool mine = LibrarySystem.Seat(_state) == st;
                var (free, total) = LibrarySystem.Seats(_state, st);
                int pages = LibrarySystem.PagesAt(_state, st);
                string sub = Join(pages > 0 ? LibText("seat_pages", pages) : null, total > 1 && !mine ? LibText("seat_free", free, total) : null, LibText("seat." + st + ".note"));
                var row = Option(body, SeatName(st), sub, WhyLib(LibrarySystem.SeatBlocker(_state, st)), () =>
                {
                    if (LibrarySystem.Sit(_state, st)) SfxPlayer.Play(SfxId.Select);
                    AfterLibrary();
                });
                if (mine) MarkChosen(row);
            }
        }

        /// <summary>แถวที่เลือกอยู่: ขอบเขียวและติ๊กแทนลูกศร</summary>
        static void MarkChosen(VisualElement row)
        {
            row.AddToClassList("lib-on");
            row.Q<LineIcon>(className: "ri-opt-chev")?.RemoveFromHierarchy();
            var check = Icon(LineIconKind.Check, "ri-opt-chev");
            check.AddToClassList("lib-check");
            row.Add(check);
        }

        // ---------- อาสาบรรณารักษ์ ----------

        bool ShiftOpen()
        {
            var v = _state.places.library.volunteer;
            return v.active && v.day == _state.clock.day && v.lastShiftWeek != _state.clock.week;
        }

        int NextShiftTurn()
        {
            var v = _state.places.library.volunteer;
            bool thisWeek = v.day > _state.clock.day && v.lastShiftWeek != _state.clock.week;
            return (_state.clock.week - 1 + (thisWeek ? 0 : 1)) * SchoolProfile.TurnsPerWeek + v.day;
        }

        void FillVolunteer(VisualElement body)
        {
            var v = _state.places.library.volunteer;
            if (!v.active)
            {
                body.Add(Text(LibText("vol.intro"), "lib-note"));
                string why = LibrarySystem.ApplyBlocker(_state);
                if (why != null) body.Add(Text(Loc.Get(why), "lib-note", "warn", "bold"));
                body.Add(Text(LibText("vol.pick_day"), "ri-sec-head", "bold"));
                for (int d = 0; d < SchoolProfile.TurnsPerWeek; d++)
                {
                    int day = d;
                    Option(body, LibText("vol.day", Loc.Get("game.day." + d)), null, why != null ? Loc.Get(why) : null, () =>
                    {
                        if (!LibrarySystem.Apply(_state, day)) return;
                        AfterLibrary();
                        SfxPlayer.Play(SfxId.Sparkle);
                        ShowResult(LibText("card.volunteer"), LibText("vol.joined", Loc.Get("game.day." + day)), null);
                    });
                }
                return;
            }

            int rank = LibrarySystem.Rank(_state);
            var box = Box("ri-cause");
            box.Add(Text(LibText("rank." + rank), "ri-cause-name", "bold"));
            box.Add(Text(LibText("rank." + rank + ".perk"), "ri-opt-sub"));
            int left = LibrarySystem.ShiftsToNext(_state);
            box.Add(Text(left > 0 ? LibText("vol.next_rank", left, LibText("rank." + (rank + 1))) : LibText("vol.top", v.shifts), "ri-opt-sub", "lib-gap", "medium"));
            body.Add(box);

            if (ShiftOpen())
            {
                body.Add(Text(LibText("vol.choose"), "ri-sec-head", "bold"));
                foreach (ShiftJob job in Enum.GetValues(typeof(ShiftJob)))
                {
                    var j = job;
                    Option(body, LibText("job." + j), null, WhyLib(LibrarySystem.ShiftBlocker(_state, j)), () => RunShift(j), JobBadges(j));
                }
            }
            else body.Add(Text(LibText("shift_next", When(NextShiftTurn())), "ri-sec-head", "bold"));

            // เลิกเป็นอาสาต้องแตะสองครั้ง (#236)
            VisualElement quit = null;
            bool armed = false;
            quit = Option(body, LibText("vol.quit"), null, null, () =>
            {
                if (!armed)
                {
                    armed = true;
                    quit.AddToClassList("lib-armed");
                    quit.Q<Label>(className: "ri-opt-label").text = LibText("vol.quit_sure");
                    return;
                }
                LibrarySystem.Quit(_state);
                AfterLibrary();
            });
        }

        static VisualElement JobBadges(ShiftJob job)
        {
            var row = EnergyBadge(LibrarySystem.ShiftEnergy);
            row.Add(FxBadge(job == ShiftJob.Desk ? LineIconKind.Users : LineIconKind.Wrench, "mint"));
            row.Add(FxBadge(LineIconKind.Shield, "mint"));
            row.Add(FxBadge(LineIconKind.GraduationCap, "sea"));
            return row;
        }

        // ================= ทำแล้วขึ้นการ์ดผล =================

        (int energy, int study, int money, int conduct, int happy, int fatigue, int health, int known) LibSnap() => LibSnap(_state);

        static (int energy, int study, int money, int conduct, int happy, int fatigue, int health, int known) LibSnap(GameState s)
        {
            var p = s.player;
            return (p.energy, s.study?.studyEnergy ?? 0, p.money, p.conduct, p.happiness, p.fatigue, p.health, p.recognition);
        }

        List<VisualElement> LibDeltas((int energy, int study, int money, int conduct, int happy, int fatigue, int health, int known) b)
            => LibDeltas(_state, b);

        static List<VisualElement> LibDeltas(GameState s, (int energy, int study, int money, int conduct, int happy, int fatigue, int health, int known) b)
        {
            var n = LibSnap(s);
            var tiles = new List<VisualElement>();
            AddDelta(tiles, LineIconKind.Star, Loc.Get("game.stat.popularity"), n.known - b.known);
            AddDelta(tiles, LineIconKind.Smile, Loc.Get("game.stat.happiness"), n.happy - b.happy);
            AddDelta(tiles, LineIconKind.Heart, Loc.Get("game.stat.health"), n.health - b.health);
            AddDelta(tiles, LineIconKind.Moon, RoomText("effect.Fatigue.name"), n.fatigue - b.fatigue, lowerIsGood: true);
            AddDelta(tiles, LineIconKind.Shield, Loc.Get("game.stat.conduct"), n.conduct - b.conduct);
            if (n.money != b.money) tiles.Add(SocialModals.StatTile(LineIconKind.Coin, Loc.Get("game.stat.money"), "-฿" + (b.money - n.money), false));
            AddDelta(tiles, LineIconKind.Bolt, Loc.Get("game.stat.energy"), n.energy - b.energy);
            AddDelta(tiles, LineIconKind.Book, RoomText("fx.study_energy"), n.study - b.study);
            return tiles;
        }

        void RunRead(BookDef b, bool here) => RunRead(_overlayHost, _state, b, here, AfterLibrary, ShowLibraryEvent);

        /// <summary>อ่าน 1 ครั้งแล้วขึ้นการ์ดผล ใช้ร่วมกับหน้าอ่านหนังสือในแท็บชีวิต (ReadingView)</summary>
        internal static void RunRead(VisualElement host, GameState s, BookDef b, bool here, Action changed, Action onContinue)
        {
            var before = LibSnap(s);
            var o = LibrarySystem.Read(s, b, here);
            if (!o.Ok) return;
            changed?.Invoke();
            var tiles = LibDeltas(s, before);
            if (o.FocusBuff) tiles.Insert(0, SocialModals.StatTile(LineIconKind.Star, LibText("fx.focus"), LibText("fx.focus_val"), true));
            if (o.Teacher != null && o.TeacherRespect != 0)
                tiles.Insert(0, SocialModals.StatTile(LineIconKind.Star, RoomText("fx.mate_resp", GameText.TeacherName(o.Teacher)), "+" + o.TeacherRespect, true));
            if (o.SkillDelta > 0) tiles.Insert(0, SocialModals.StatTile(LineIconKind.Star, TopicName(b.Topic), "+" + o.SkillDelta, true));
            if (o.Mastery > 0)
                tiles.Insert(0, SocialModals.StatTile(LineIconKind.Book, RoomText("fx.mastery", Loc.Get("game.subject." + GameCatalog.Subjects[b.Subject])), "+" + o.Mastery, true));
            SfxPlayer.Play(o.Finished ? SfxId.Sparkle : SfxId.Positive);
            string headline = o.Finished
                ? LibText("res.finished." + b.Kind)
                : LibText("res.read", o.Pages, LibrarySystem.PagesRead(s, b.Id), b.Pages);
            SocialModals.OpenResultCard(host, s, b.Title, null, null, body =>
            {
                body.Add(Text(headline, "soc-fx-headline", "bold"));
                if (tiles.Count > 0) body.Add(SocialModals.StatGrid(tiles));
            }, onContinue);
        }

        void RunBorrow(BookDef b)
        {
            var before = LibSnap();
            var res = LibrarySystem.Borrow(_state, b);
            if (res == BorrowResult.Blocked) return;
            AfterLibrary();
            bool ok = res == BorrowResult.Done;
            SfxPlayer.Play(ok ? SfxId.Positive : SfxId.None);
            ShowResult(b.Title, ok ? LibText("res.borrowed", When(LibrarySystem.MyLoan(_state, b.Id).dueTurn)) : LibText("res.not_found"), LibDeltas(before), ShowLibraryEvent);
        }

        void RunRenew(LibraryLoan loan, BookDef b)
        {
            if (!LibrarySystem.Renew(_state, loan)) return;
            AfterLibrary();
            SfxPlayer.Play(SfxId.Positive);
            ShowResult(b.Title, LibText("res.renewed", When(loan.dueTurn)), null);
        }

        void RunReturn(LibraryLoan loan, BookDef b)
        {
            var before = LibSnap();
            int fine = LibrarySystem.Return(_state, loan);
            if (fine < 0) return;
            AfterLibrary();
            SfxPlayer.Play(SfxId.Positive);
            ShowResult(b.Title, fine > 0 ? LibText("res.returned_fine", fine) : LibText("res.returned"), LibDeltas(before));
        }

        void RunHold(BookDef b)
        {
            if (!LibrarySystem.Hold(_state, b)) return;
            AfterLibrary();
            SfxPlayer.Play(SfxId.Positive);
            ShowResult(b.Title, LibText("res.held"), null);
        }

        void RunPay()
        {
            var before = LibSnap();
            if (LibrarySystem.PayFines(_state) <= 0) return;
            AfterLibrary();
            int left = _state.places.library.fines;
            ShowResult(LibText("act.pay"), left > 0 ? LibText("res.paid_part", left) : LibText("res.paid"), LibDeltas(before));
        }

        void RunShift(ShiftJob job)
        {
            var before = LibSnap();
            var teacher = LibrarySystem.Librarian(_state);
            var o = LibrarySystem.Shift(_state, job);
            if (!o.Ok) return;
            AfterLibrary();
            var tiles = LibDeltas(before);
            if (teacher != null) AddDelta(tiles, LineIconKind.Shield, RoomText("fx.mate_trust", GameText.TeacherName(teacher)), o.TrustDelta);
            AddDelta(tiles, LineIconKind.Wrench, RoomText("skill.3"), o.CraftDelta);
            AddDelta(tiles, LineIconKind.Wrench, RoomText("fx.condition"), o.ConditionDelta);
            foreach (var (student, _) in o.Seen) AddDelta(tiles, LineIconKind.Heart, RoomText("fx.mate_close", GameText.Nick(student)), 2);

            string headline = job == ShiftJob.Shelve ? LibText("res.shift_shelve", RoomText("item." + o.Target))
                : job == ShiftJob.Mend ? LibText("res.shift_mend", LibraryCatalog.Find(o.Target)?.Title ?? "")
                : o.Seen.Count == 0 ? LibText("res.shift_desk_empty")
                : string.Join("\n", o.Seen.Select(x => LibText("res.shift_desk", GameText.Nick(x.student), x.book?.Title ?? "")));
            SfxPlayer.Play(o.RankUp ? SfxId.Sparkle : SfxId.Positive);
            ShowResult(LibText("job." + job), headline, tiles, ShowLibraryEvent, null,
                o.RankUp ? LibText("rank_up", LibText("rank." + o.Rank)) : null);
        }

        // ================= เมนูกิจกรรมของแต่ละคน =================

        /// <summary>เมนูของผู้เล่น: ห้องสมุดอ่านเล่มที่ค้างไว้ได้ทุกเล่ม · ห้องเรียนอ่านได้เฉพาะเล่มที่ยืมมา</summary>
        void AddReadOptions(VisualElement menu, bool library)
        {
            if (LibrarySystem.Get(_state) == null) return;
            var books = LibrarySystem.MyLoans(_state).Select(l => LibraryCatalog.Find(l.bookId)).Where(b => b != null && !LibrarySystem.Finished(_state, b.Id));
            if (library) books = books.Concat(StartedBooks()).GroupBy(b => b.Id).Select(g => g.First());
            foreach (var b in books.Take(3).ToList()) AddReadOption(menu, b, library, LibText("act.read", b.Title));
        }

        /// <summary>คุยเรื่องนิยายที่เคยอ่านเหมือนกัน และลบค่าปรับให้เพื่อน (หัวหน้าบรรณารักษ์อาสา)</summary>
        void AddBookFriendOptions(VisualElement menu, Student who, bool library)
        {
            var novel = LibrarySystem.SharedNovel(_state, who);
            if (novel != null)
                Option(menu, LibText("act.talk_novel", novel.Title), null, _state.player.energy < LibrarySystem.NovelTalkEnergy ? Loc.Get("game.room.why.energy") : null, () =>
                {
                    var before = LibSnap();
                    int gain = LibrarySystem.TalkNovel(_state, who, library);
                    if (gain < 0) return;
                    AfterLibrary();
                    SfxPlayer.Play(SfxId.Positive);
                    var tiles = LibDeltas(before);
                    AddDelta(tiles, LineIconKind.Heart, RoomText("fx.mate_close", GameText.Nick(who)), gain);
                    ShowResult(GameText.Nick(who), LibText("res.talk_novel", GameText.Nick(who), novel.Title), tiles, ShowLibraryNotice, who, tone: 1);
                }, EnergyBadge(LibrarySystem.NovelTalkEnergy));
            if (library && LibrarySystem.CanWaive(_state, who))
                Option(menu, LibText("act.waive"), LibText("waive_sub"), null, () =>
                {
                    var before = LibSnap();
                    int gain = LibrarySystem.Waive(_state, who, out bool caught);
                    if (gain < 0) return;
                    AfterLibrary();
                    SfxPlayer.Play(caught ? SfxId.None : SfxId.Positive);
                    var tiles = LibDeltas(before);
                    AddDelta(tiles, LineIconKind.Heart, RoomText("fx.mate_close", GameText.Nick(who)), gain);
                    ShowResult(GameText.Nick(who), LibText(caught ? "res.waive_caught" : "res.waived", GameText.Nick(who)), tiles, null, who, tone: 1);
                });
        }
    }
}
