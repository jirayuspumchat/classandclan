using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ตรวจห้องส่วนกลางและห้องสมุดกลาง (docs/zone1-rooms.md ส่วนที่ 2 กับ 3) โดยไม่ต้องเปิดหน้าจอ
    /// เมนู Class and Clan/Validate Library หรือเรียก Failures จากโปรแกรมทดสอบนอก Unity
    /// </summary>
    public static class LibraryChecks
    {
        static readonly string[] Languages = { "th", "en", "id", "zh-TW", "fil" };
        const string Lib = PlaceCatalog.PlaceLibrary;

        [MenuItem("Class and Clan/Validate Library")]
        public static void Run()
        {
            var failures = Failures(Path.Combine(Application.dataPath, "Resources/Localization"), out int passed);
            foreach (var f in failures) Debug.LogError("[LibraryChecks] " + f);
            Debug.Log($"[LibraryChecks] passed {passed}, failed {failures.Count}");
        }

        static GameState NewGame(int seed)
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ทดสอบ";
            c.lastName = "ห้องสมุด";
            c.nickname = "เทส";
            c.gender = "female";
            c.lgbtq = "";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 5;
            c.groupPoints[3] = 5;
            c.school = School.SchoolSettings.CreateDefault();
            var s = WorldGenerator.Generate(c, seed);
            WorldGenerator.Place(s, 1);
            Refill(s);
            return s;
        }

        static void Refill(GameState s)
        {
            s.player.energyMax = Math.Max(s.player.energyMax, 60);
            s.player.energy = 60;
            s.player.fatigue = 30;
            s.player.happiness = 50;
            s.player.conduct = 80;
            StudyPlan.Ensure(s);
            s.study.studyEnergySpent = 0;
            StudyPlan.RefreshStudyEnergy(s);
        }

        static void SetZone(GameState s, RoomSubZone zone, int condition)
        {
            foreach (var x in RoomItemSystem.EnsureOwn(s, Lib).items)
                if (RoomItemSystem.DefOf(x).SubZone == zone) RoomItemSystem.SetCondition(x, condition);
            RoomItemSystem.ComputeRoomCondition(s, Lib);
        }

        static void SetAll(GameState s, int condition)
        {
            foreach (var x in RoomItemSystem.EnsureOwn(s, Lib).items) RoomItemSystem.SetCondition(x, condition);
            RoomItemSystem.ComputeRoomCondition(s, Lib);
        }

        public static List<string> Failures(string locDir, out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg)
            {
                count++;
                if (!ok) failures.Add(msg);
            }

            // ===== ข้อมูล =====
            var items = RoomItemCatalog.All.Where(d => d.PlaceId == Lib).ToList();
            Check(items.Count == 35, "35 library items, got " + items.Count);
            Check(CommonRoomZones.Of(Lib).Length == 6 && items.Select(d => d.SubZone).Distinct().Count() == 6
                && items.All(d => CommonRoomZones.PlaceOf(d.SubZone) == Lib), "library items use the six library zones");
            Check(items.All(d => RoomDamageCatalog.CausesOf(d.Id).FirstOrDefault()?.IsWear == true), "each library item wears out over time first");
            Check(items.SelectMany(d => RoomDamageCatalog.CausesOf(d.Id)).All(k => RoomDamageCatalog.RepairFor(k.Id) != null), "each library cause has a repair");
            Check(LibraryCatalog.LoudIds.All(id => RoomDamageCatalog.Risky.Any(r => r.Id == id && items.Any(d => d.Id == r.Item))), "loud actions exist on library items");
            var books = LibraryCatalog.Books;
            Check(books.Count == 48 && books.Select(b => b.Id).Distinct().Count() == 48, "48 unique books");
            foreach (BookKind kind in Enum.GetValues(typeof(BookKind))) Check(books.Count(b => b.Kind == kind) == 16, "16 books of " + kind);
            Check(books.Where(b => b.Kind == BookKind.Text).GroupBy(b => (b.Subject, b.Senior)).Count() == 16
                && books.Where(b => b.Kind == BookKind.Text).All(b => b.Pages == 120 && !b.Arrives), "one textbook per subject and level");
            Check(books.Where(b => b.Kind == BookKind.Fiction).All(b => b.Pages >= 80 && b.Pages <= 200), "novel lengths");
            Check(books.Where(b => b.Kind == BookKind.Skill).All(b => b.Pages >= 100 && b.Pages <= 160), "skill book lengths");
            var topics = books.Where(b => b.Kind == BookKind.Skill).GroupBy(b => b.Topic).ToDictionary(g => g.Key, g => g.Count());
            Check(Enumerable.Range(0, 5).All(i => topics.TryGetValue("sk" + i, out int n) && n == 2)
                && Enumerable.Range(0, 4).All(i => topics.TryGetValue("cr" + i, out int n) && n == 1)
                && topics.TryGetValue("pol", out int pol) && pol == 2, "skill book topics");
            Check(LibraryCatalog.EventIds.All(id => PlaceEventSystem.Find(id) != null && LibraryCatalog.TopicsFor(id).Any()), "book choices point at real events");

            // ===== ข้อความ =====
            var need = new HashSet<string>();
            foreach (var d in items) need.Add("game.room.item." + d.Id);
            foreach (var k in items.SelectMany(d => RoomDamageCatalog.CausesOf(d.Id))) need.Add("game.room.cause." + k.Id);
            foreach (var z in CommonRoomZones.Of(Lib))
            {
                need.Add("game.room.zone." + z);
                need.Add(RoomInteractSystem.ZoneImpactKey(z));
                for (int t = -1; t <= 1; t++) need.Add(RoomPillarSystem.ZoneEffectKey(z, t));
            }
            foreach (var b in books.Where(b => b.Kind != BookKind.Text)) need.Add("game.lib.book." + b.Id);
            foreach (string id in RoomMateSystem.LibraryTable) need.Add("game.room.int." + id);
            foreach (LibrarySeat seat in Enum.GetValues(typeof(LibrarySeat))) { need.Add("game.lib.seat." + seat); need.Add("game.lib.seat." + seat + ".note"); }
            foreach (BookKind kind in Enum.GetValues(typeof(BookKind)))
            {
                need.Add("game.lib.kind." + kind);
                need.Add("game.lib.res.finished." + kind);
                need.Add("game.lib.feed.finished." + kind.ToString().ToLowerInvariant());
            }
            foreach (ShiftJob job in Enum.GetValues(typeof(ShiftJob))) need.Add("game.lib.job." + job);
            for (int i = 0; i < 3; i++) { need.Add("game.lib.rank." + i); need.Add("game.lib.rank." + i + ".perk"); need.Add("game.lib.when." + i); }
            foreach (string q in new[] { "good", "ok", "bad" }) { need.Add("game.lib.quiet." + q); need.Add("game.lib.quiet." + q + ".fx"); }
            foreach (string n in new[] { "warned", "moved", "banned" }) need.Add("game.lib.notice." + n);
            foreach (string c in new[] { "mine", "search", "seat", "volunteer" }) need.Add("game.lib.card." + c);
            foreach (string k in new[] { "title", "condition", "summary_v2", "impact.broken", "impact.worn", "impact.mild", "impact.none", "int_res.care", "fx.fund",
                "tab.fix", "tab.fix_n", "trace.culprit_vandal.c1", "case", "open", "open_n" }) need.Add("game.room.common." + k);
            // คีย์ที่เขียนไว้ตรง ๆ ในโค้ด (นอก Unity ไม่มีโฟลเดอร์นี้ก็ข้าม)
            string scripts = Path.GetFullPath(Path.Combine(locDir, "../../Scripts/Game"));
            if (Directory.Exists(scripts))
                foreach (string file in Directory.GetFiles(scripts, "*.cs"))
                {
                    string code = File.ReadAllText(file);
                    foreach (Match m in Regex.Matches(code, "\"(game\\.lib\\.[A-Za-z0-9_.]*[A-Za-z0-9_])\"")) need.Add(m.Groups[1].Value);
                    foreach (Match m in Regex.Matches(code, "LibText\\((?:[a-z]+ \\? )?\"([A-Za-z0-9_.]*[A-Za-z0-9_])\"(?: : \"([A-Za-z0-9_.]+)\")?[,)]"))
                        for (int g = 1; g < 3; g++) if (m.Groups[g].Success) need.Add("game.lib." + m.Groups[g].Value);
                    foreach (Match m in Regex.Matches(code, "RoomText\\(\"(common\\.[A-Za-z0-9_.]*[A-Za-z0-9_])\"[,)]")) need.Add("game.room." + m.Groups[1].Value);
                }
            Check(need.Count > 300, "library text keys were collected, got " + need.Count);
            Dictionary<string, string> thai = null;
            foreach (string lang in Languages)
            {
                var table = FlatJson.Parse(File.ReadAllText(Path.Combine(locDir, lang, "game.json")));
                thai ??= table;
                foreach (string key in need) Check(table.TryGetValue(key, out string v) && v.Length > 0, $"[{lang}] missing {key}");
                foreach (var kv in table.Where(kv => kv.Key.StartsWith("game.lib.") || kv.Key.StartsWith("game.room.common.")))
                {
                    if (kv.Value.Contains("·")) Check(false, $"[{lang}] middle dot in {kv.Key}");
                    string args(string t) => string.Join(",", Regex.Matches(t, "\\{\\d\\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(a => a));
                    Check(thai.TryGetValue(kv.Key, out string th) && args(th) == args(kv.Value), $"[{lang}] arguments differ in {kv.Key}");
                }
            }

            // ===== ห้องส่วนกลาง: งบ คิวซ่อม แจ้งซ่อม อาสา =====
            var s = NewGame(4242);
            var room = RoomItemSystem.EnsureOwn(s, Lib);
            Check(room != null && room.items.Count == 35, "the library room is built with its 35 items");
            var keeper = CommonRoomSystem.Caretaker(s, Lib);
            Check(keeper != null && keeper.subject == "thai" && keeper == CommonRoomSystem.Caretaker(s, Lib), "a Thai teacher keeps the library");
            Check(CommonRoomSystem.WeeklyBudget(s, Lib) is var weekly && (weekly == 192 || weekly == 240 || weekly == 288), "weekly upkeep budget");
            Check(CommonRoomSystem.RepairLimit(s) == (weekly == 288 ? 3 : 2), "a rich school repairs one more thing a week");
            CommonRoomSystem.Enter(s, Lib);
            Check(CommonRoomSystem.Focused(s) && RoomItemSystem.Ensure(s).placeId == Lib, "entering the library focuses it");
            SetAll(s, 95);
            var broken = room.items.First(x => RoomDamageCatalog.CausesOf(x.id).Any(k => RoomDamageCatalog.RepairFor(k.Id).SelfRepairable && RoomDamageCatalog.RepairFor(k.Id).MinSkill <= 0));
            var cause = RoomDamageCatalog.CausesOf(broken.id).First(k => RoomDamageCatalog.RepairFor(k.Id).SelfRepairable && RoomDamageCatalog.RepairFor(k.Id).MinSkill <= 0);
            Check(CommonRoomSystem.ReportBlocker(s, broken.id) == "game.room.why.still_ok", "a healthy item can't be reported");
            broken.causes.Clear();
            RoomItemSystem.AddDamage(broken, cause.Id, 75);
            Check(CommonRoomSystem.TryReport(s, broken.id) == CommonRoomSystem.ReportRespect
                && CommonRoomSystem.ReportBlocker(s, broken.id) == "game.room.why.reported", "reporting raises respect once");
            Check(CommonRoomSystem.Queue(room)[0].item.id == broken.id, "a reported item goes first");
            room.careBudget = 1000;
            int fixBefore = broken.condition;
            var fix = CommonRoomSystem.TryVolunteer(s, broken.id, cause.Id);
            Check(fix.Ok && (fix.Failed || broken.condition > fixBefore) && s.player.conduct == 81
                && CommonRoomSystem.VolunteerBlocker(s, broken.id, cause.Id) == "game.room.why.volunteered", "volunteer repair works once a day");
            SchoolRoomsSystem.Leave(s);
            Check(!CommonRoomSystem.Focused(s) && RoomItemSystem.Ensure(s).placeId == PlaceCatalog.PlaceClassroom, "leaving goes back to the classroom");

            // ===== ยืม ต่ออายุ จอง คืน =====
            s = NewGame(77);
            var lib = LibrarySystem.Get(s);
            Check(lib != null && LibrarySystem.Stock(s).Count == 36, "36 books on day one, got " + LibrarySystem.Stock(s).Count);
            SetAll(s, 60);
            lib.loans.Clear();
            lib.damaged.Clear();
            var novels = LibrarySystem.Stock(s).Where(b => b.Kind == BookKind.Fiction).ToList();
            Refill(s);
            int turn = s.clock.Turn, energy = s.player.energy;
            Check(LibrarySystem.Borrow(s, novels[0]) == BorrowResult.Done && LibrarySystem.MyLoan(s, novels[0].Id)?.dueTurn == turn + LibraryCatalog.LoanTurns
                && s.player.energy == energy - LibrarySystem.BorrowEnergy(s, novels[1]), "borrowing takes a copy for two weeks");
            Check(LibrarySystem.BorrowBlocker(s, novels[0]) == "game.lib.why.have", "can't borrow the same book twice");
            Check(LibrarySystem.Borrow(s, novels[1]) == BorrowResult.Done && LibrarySystem.BorrowBlocker(s, novels[2]) == "game.lib.why.limit", "two books at a time");
            // บางเล่มมีคนรอต่ออยู่จึงต่ออายุไม่ได้ เลื่อนวันคืนจนเจอวันที่ไม่มีใครรอ
            var loan = LibrarySystem.MyLoan(s, novels[0].Id);
            int waited = 0;
            for (; waited < 40 && LibrarySystem.RenewBlocker(s, loan) != null; waited++)
            {
                Check(LibrarySystem.RenewBlocker(s, loan) == "game.lib.why.wanted", "only a waiting reader stops the first renewal");
                loan.dueTurn++;
            }
            int due = loan.dueTurn;
            Check(waited < 40 && LibrarySystem.Renew(s, loan) && loan.dueTurn == due + LibraryCatalog.LoanTurns && LibrarySystem.RenewBlocker(s, loan) == "game.lib.why.renewed", "one renewal");
            Check(LibrarySystem.Return(s, loan) == 0 && LibrarySystem.MyLoan(s, novels[0].Id) == null, "returning on time costs nothing");
            for (int i = 0; i < LibrarySystem.Copies(s, novels[2]); i++) lib.loans.Add(new LibraryLoan { bookId = novels[2].Id, borrower = s.world.students[i + 5].id, dueTurn = turn + 2 });
            Check(LibrarySystem.BorrowBlocker(s, novels[2]) == "game.lib.why.out" && LibrarySystem.Hold(s, novels[2])
                && LibrarySystem.HoldBlocker(s, novels[2]) != null && LibrarySystem.NextReturn(s, novels[2]) == turn + 2, "a book that is out can be reserved");
            TurnEngine.Advance(s);
            TurnEngine.Advance(s);
            Check(LibrarySystem.MyHold(s, novels[2].Id)?.readyUntil >= s.clock.Turn, "the reserved book is kept when it comes back");

            // ===== คืนช้า =====
            s = NewGame(78);
            lib = LibrarySystem.Get(s);
            SetAll(s, 60);
            lib.loans.Clear();
            novels = LibrarySystem.Stock(s).Where(b => b.Kind == BookKind.Fiction).ToList();
            LibrarySystem.Borrow(s, novels[0]);
            LibrarySystem.Borrow(s, novels[1]);
            for (int i = 0; i < LibraryCatalog.LoanTurns + LibraryCatalog.LateReportAt; i++) TurnEngine.Advance(s);
            loan = LibrarySystem.MyLoan(s, novels[0].Id);
            Check(loan != null && loan.lateReported && LibrarySystem.LateTurns(s, loan) == 4 && LibrarySystem.BorrowBlocker(s, novels[2]) == "game.lib.why.overdue", "late books block new loans and reach the homeroom teacher");
            Refill(s);
            s.player.money = 8;
            Check(LibrarySystem.Return(s, loan) == 20 && LibrarySystem.BorrowBlocker(s, novels[2]) == "game.lib.why.overdue", "the fine is 5 baht a day");
            Check(LibrarySystem.PayFines(s) == 8 && lib.fines == 12 && s.player.money == 0, "fines can be paid in part");
            for (int i = 0; i < LibraryCatalog.LostAt; i++) TurnEngine.Advance(s);
            Check(LibrarySystem.MyLoans(s).Count == 0 && lib.fines >= LibraryCatalog.LostPrice, "a book that never comes back is charged");
            s.player.money = 1000;
            LibrarySystem.PayFines(s);
            Check(lib.fines == 0 && LibrarySystem.BorrowBlocker(s, novels[2]) is var after && after != "game.lib.why.fines" && after != "game.lib.why.overdue", "paying up clears the card");

            // ===== อ่านหนังสือ =====
            s = NewGame(79);
            lib = LibrarySystem.Get(s);
            SetAll(s, 60);
            lib.loans.Clear();
            var text = books.First(b => b.Kind == BookKind.Text && b.Subject == 1);
            Check(LibrarySystem.Plan(s, text, false).Why == "game.lib.why.not_borrowed", "reading elsewhere needs a loan");
            int under = StudyPlan.Ensure(s).understanding[1] = 20, sittings = 0, spent = 0;
            while (!LibrarySystem.Finished(s, text.Id) && sittings < 30)
            {
                Refill(s);
                var plan = LibrarySystem.Plan(s, text, true);
                if (plan.Why == "game.lib.why.read_enough") { TurnEngine.Advance(s); lib.loans.RemoveAll(l => l.borrower >= 0); continue; }
                int e = s.player.energy;
                var o = LibrarySystem.Read(s, text, true);
                if (!o.Ok) break;
                sittings++;
                spent += e - s.player.energy;
                if (PlaceEventSystem.HasPendingAt(s, Lib)) PlaceEventSystem.ResolveChoice(s, 0);
            }
            Check(LibrarySystem.Finished(s, text.Id) && sittings >= 5 && sittings <= 8 && spent == sittings * LibraryCatalog.ReadEnergy, $"a textbook takes about six sittings, got {sittings}");
            Check(LibrarySystem.Plan(s, text, true).Why == "game.lib.why.finished" && LibrarySystem.PagesRead(s, text.Id) == 120, "a finished book can't be read again");
            Check(StudyPlan.Ensure(s).understanding[1] >= under + 10, "a textbook raises understanding");
            Refill(s);
            TurnEngine.Advance(s);
            Refill(s);
            lib.loans.RemoveAll(l => l.borrower >= 0);
            var novel = LibrarySystem.Stock(s).First(b => b.Kind == BookKind.Fiction && !LibrarySystem.Misplaced(s, b));
            Check(LibrarySystem.Read(s, novel, true).Ok && LibrarySystem.Read(s, novel, true).Ok && LibrarySystem.Plan(s, novel, true).Why == "game.lib.why.read_enough", "two sittings a day");

            // ===== ที่นั่งและความเงียบ =====
            s = NewGame(80);
            lib = LibrarySystem.Get(s);
            SetAll(s, 60);
            Check(LibrarySystem.Seat(s) == LibrarySeat.Big && LibrarySystem.PagesAt(s, LibrarySeat.Carrel) == LibrarySystem.PagesAt(s, LibrarySeat.Big) + 10, "the shared table is the default seat");
            foreach (LibrarySeat seat in Enum.GetValues(typeof(LibrarySeat)))
            {
                var (free, total) = LibrarySystem.Seats(s, seat);
                Check(seat == LibrarySeat.Big ? free > 0 : free >= 0 && free <= total && total <= LibraryCatalog.SeatCount(seat), "seat count " + seat);
            }
            lib.seat = (int)LibrarySeat.Tutor;
            lib.seatTurn = s.clock.Turn;
            Check(LibrarySystem.Plan(s, text, true).Why == "game.lib.why.tutor_only" && LibrarySystem.TutorBlocker(s) == null
                && PlaceSystem.EffectiveMainCost(s, PlaceCatalog.FindAction(PlaceCatalog.ActLibraryPeerTutor)) == PlaceCatalog.FindAction(PlaceCatalog.ActLibraryPeerTutor).MainEnergyCost - 1, "tutoring in the study room is cheaper");
            lib.seat = (int)LibrarySeat.Sofa;
            Check(LibrarySystem.Plan(s, text, true).Why == "game.lib.why.sofa_fiction", "the sofa is for novels");
            lib.seat = (int)LibrarySeat.Carrel;
            Check(LibrarySystem.TutorBlocker(s) == "game.lib.why.tutor_seat", "no tutoring in a silent seat");
            int quiet = LibrarySystem.Quiet(s);
            LibrarySystem.OnTalk(s);
            Check(LibrarySystem.TakeNotice(s) == "warned" && LibrarySystem.TakeNotice(s) == null && LibrarySystem.Quiet(s) == Math.Max(0, quiet - 15), "talking in a silent seat gets a warning");
            LibrarySystem.OnTalk(s);
            Check(LibrarySystem.TakeNotice(s) == "moved" && LibrarySystem.Seat(s) == LibrarySeat.Big && LibrarySystem.SeatBlocker(s, LibrarySeat.Carrel) == "game.lib.why.moved", "the second time moves you to the shared table");
            LibrarySystem.OnTalk(s);
            Check(LibrarySystem.TakeNotice(s) == null, "quiet talking is fine at the shared table");
            LibrarySystem.OnUse(s, LibraryCatalog.LoudIds.First(), false);
            Check(LibrarySystem.TakeNotice(s) == "banned" && LibrarySystem.Banned(s) && s.player.conduct == 78
                && LibrarySystem.BorrowBlocker(s, novel) == "game.lib.why.banned" && LibrarySystem.Plan(s, novel, true).Why == "game.lib.why.banned", "the third time you are asked to leave");
            for (int i = 0; i < 3; i++) TurnEngine.Advance(s);
            Check(!LibrarySystem.Banned(s), "the ban ends after a week");

            // ===== ผลของโซน =====
            s = NewGame(81);
            SetAll(s, 60);
            int okPages = LibrarySystem.PagesAt(s, LibrarySeat.Big), okLimit = LibrarySystem.LoanLimit(s);
            SetZone(s, RoomSubZone.LibSeats, 95);
            Check(LibrarySystem.PagesAt(s, LibrarySeat.Big) == okPages + 5, "good seats add pages");
            SetZone(s, RoomSubZone.LibSeats, 20);
            Check(LibrarySystem.Seats(s, LibrarySeat.Carrel).total == 4, "poor seats leave two thirds");
            SetZone(s, RoomSubZone.LibCounter, 20);
            Check(LibrarySystem.LoanLimit(s) == okLimit - 1, "a poor counter lends one book fewer");
            SetZone(s, RoomSubZone.LibMedia, 20);
            CommonRoomSystem.Enter(s, Lib);
            Check(LibrarySystem.ComputersDown(s) && !LibrarySystem.CatalogWorks(s), "poor media corner takes the computers down");
            SetZone(s, RoomSubZone.LibMedia, 95);
            LibrarySystem.OnUse(s, "lpc_research", false);
            Check(LibrarySystem.ResearchBonus(s) == 1, "a good media corner helps project research");
            SetZone(s, RoomSubZone.LibEntrance, 60);
            int calm = LibrarySystem.Quiet(s);
            SetZone(s, RoomSubZone.LibEntrance, 95);
            Check(LibrarySystem.Quiet(s) >= Math.Min(100, calm + 10), "a good entrance is quieter");
            SchoolRoomsSystem.Leave(s);

            // ===== กิจกรรมกับคนในห้องสมุด =====
            foreach (string id in RoomMateSystem.LibraryTable)
                Check(RoomDamageCatalog.InteractAction(id) is { Tone: "social" } a && items.Any(d => d.Id == a.Item), "library mate activity " + id);
            s = NewGame(82);
            SetAll(s, 80);
            var here = PlaceNpcPresence.GetOccupants(s, Lib);
            Check(here.Count > 0 && here.Count <= 6 && here[0].IsTeacher && here[0].Teacher.id == LibrarySystem.Librarian(s).id && here.Any(o => o.IsStudent), "the librarian and some students are in the library");
            var reader = here.First(o => o.IsStudent);
            Check(RoomMateSystem.LibraryOptions(s, reader.Student, reader.DoingKey) is { Count: > 0 } opts && opts.All(o => o.Def.Tone == "social"), "there is something to do with a reader");

            // ===== อาสาบรรณารักษ์ =====
            s = NewGame(83);
            lib = LibrarySystem.Get(s);
            SetAll(s, 60);
            s.player.conduct = 50;
            Check(LibrarySystem.ApplyBlocker(s) == "game.lib.why.conduct", "volunteering needs good conduct");
            Refill(s);
            Check(LibrarySystem.Apply(s, s.clock.day) && LibrarySystem.Rank(s) == 0 && LibrarySystem.BorrowEnergy(s, novel) == 0, "a new helper borrows for free");
            var ranks = new List<int>();
            for (int guard = 0; lib.volunteer.shifts < 15 && guard < 80; guard++)
            {
                Refill(s);
                if (LibrarySystem.ShiftBlocker(s, ShiftJob.Shelve) == null)
                {
                    var o = LibrarySystem.Shift(s, (ShiftJob)(lib.volunteer.shifts % 2 * 2));
                    if (o.RankUp) ranks.Add(o.Rank);
                    if (PlaceEventSystem.HasPendingAt(s, Lib)) PlaceEventSystem.ResolveChoice(s, 0);
                }
                TurnEngine.Advance(s);
            }
            Check(ranks.SequenceEqual(new[] { 1, 2 }) && LibrarySystem.Rank(s) == 2 && StudyPlan.Ensure(s).portfolio.Contains(LibrarySystem.PortfolioTag)
                && LibrarySystem.LoanLimit(s) >= 3 && LibrarySystem.HoldLimit(s) == 2, "shifts lead to head volunteer");
            var friend = s.world.students.FirstOrDefault(z => z != null && z.id != s.player.studentId && LibrarySystem.CanWaive(s, z));
            Check(friend != null && LibrarySystem.Waive(s, friend, out _) >= 0, "the head volunteer can clear a fine");
            s = NewGame(84);
            lib = LibrarySystem.Get(s);
            LibrarySystem.Apply(s, 2);
            for (int i = 0; i < 9; i++) TurnEngine.Advance(s);
            Check(!lib.volunteer.active && LibrarySystem.ApplyBlocker(s) == "game.lib.why.barred", "missing two shifts in a row ends the job");

            // ===== ทางเลือกในเหตุการณ์จากหนังสือ =====
            s = NewGame(85);
            lib = LibrarySystem.Get(s);
            foreach (string eventId in LibraryCatalog.EventIds)
            {
                lib.reads.Clear();
                Check(LibrarySystem.BookForEvent(s, eventId) == null, "no book choice before reading, " + eventId);
                string topic = LibraryCatalog.TopicsFor(eventId).First();
                lib.reads.Add(new LibraryRead { bookId = books.First(b => b.Topic == topic).Id, finished = true });
                Refill(s);
                Check(PlaceEventSystem.ForceTrigger(s, eventId), "event starts, " + eventId);
                int choice = PlaceEventSystem.Find(eventId).Choices.Length, before = s.player.energy;
                var r = PlaceEventSystem.ResolveChoice(s, choice);
                Check(r.Ok && !string.IsNullOrEmpty(r.Summary) && s.player.energy >= before && !PlaceEventSystem.HasPendingAt(s, PlaceEventSystem.Find(eventId).PlaceId), "the book choice settles " + eventId);
            }

            // ===== เซฟ =====
            lib.loans.Add(new LibraryLoan { bookId = novel.Id, borrower = -1, dueTurn = 9 });
            string json = JsonUtility.ToJson(s.places);
            var copy = JsonUtility.FromJson<PlaceState>(json);
            Check(copy.library != null && copy.library.reads.Count == lib.reads.Count && copy.library.loans.Exists(l => l.borrower < 0 && l.bookId == novel.Id), "library data survives a save");
            s.places.library = null;
            s.places.roomInventories = null;
            Check(LibrarySystem.Get(s) != null && RoomItemSystem.EnsureOwn(s, Lib).items.Count == 35, "an old save gets a library");

            // ===== เดินเวลายาว: หนังสือครบ 48 เล่มหลังผ่านไป 6 เทอม (ข้ามปฏิทินทีละเทอม) =====
            for (int i = 0; i < 30; i++) TurnEngine.Advance(s);
            lib = LibrarySystem.Get(s);
            for (int term = 0; term < 6; term++) { s.clock.week += GameCatalog.TermWeeks; LibrarySystem.OnTurnStart(s); }
            Check(lib.arrived.Count == books.Count(b => b.Arrives) && LibrarySystem.Stock(s).Count == 48, "all 48 books have arrived after three years");
            Check(lib.loans.Count(l => l.borrower >= 0) <= 60 && lib.history.Count <= 400, "library lists stay small");

            passed = count - failures.Count;
            return failures;
        }
    }
}
