using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using static ClassAndClan.Game.LibraryCatalog;

namespace ClassAndClan.Game
{
    /// <summary>แผนการอ่าน 1 ครั้ง: ได้กี่หน้า ใช้อะไร และทำไมยังอ่านไม่ได้ (null = อ่านได้)</summary>
    public struct ReadPlan
    {
        public int Pages, Energy, StudyEnergy;
        public string Why;
    }

    public sealed class ReadOutcome
    {
        public bool Ok, Finished, FocusBuff;
        public int Pages, Mastery, Happiness, Fatigue, TeacherRespect, SkillDelta;
        public Teacher Teacher;
        public BookDef Book;
    }

    public enum BorrowResult { Blocked, Done, NotFound }
    public enum ShiftJob { Shelve, Mend, Desk }

    public sealed class ShiftOutcome
    {
        public bool Ok, RankUp;
        public ShiftJob Job;
        public int Rank, CraftDelta, TrustDelta, ConditionDelta;
        /// <summary>ชั้นที่จัด (รหัสสิ่งของ) หรือเล่มที่ซ่อม (รหัสหนังสือ)</summary>
        public string Target = "";
        public List<(Student student, BookDef book)> Seen = new List<(Student, BookDef)>();
    }

    /// <summary>
    /// ห้องสมุดกลาง (docs/zone1-rooms.md ส่วนที่ 3 · ข้อตัดสินใจ 316): ยืมคืน อ่านสะสมหน้า ที่นั่งและความเงียบ อาสาบรรณารักษ์
    /// </summary>
    public static class LibrarySystem
    {
        const string Place = PlaceCatalog.PlaceLibrary;
        const int MaxNpcLoans = 60, NewNpcLoansPerTurn = 10, MaxHistory = 160, MaxDamaged = 10, ArrivalsPerTerm = 2;
        public const int ShiftEnergy = 4, ApplyConduct = 60, ShiftDamageCut = 20, WaiveCaughtChance = 25;
        static readonly int[] RankShifts = { 0, 6, 15 };
        /// <summary>ผลงานในแฟ้มเมื่อขึ้นเป็นหัวหน้าบรรณารักษ์อาสา (FutureSystem นับในหมวดนิสัยและความรับผิดชอบ)</summary>
        public const string PortfolioTag = "library:head";

        static int Clamp(int n, int lo = 0, int hi = 100) => Math.Max(lo, Math.Min(hi, n));
        static int Turn(GameState s) => s.clock.Turn;

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u;
                h ^= (uint)a * 2246822519u; h = (h << 13) | (h >> 19);
                h ^= (uint)b * 3266489917u; h *= 668265263u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return h;
            }
        }
        static int Salt(string id) => id.Aggregate(23, (h, c) => unchecked(h * 31 + c));
        static int Roll100(GameState s, int a, int b) => (int)(Hash(s.seed ^ 0x51B, a, b) % 100u);

        /// <summary>เทอมนับรวมทุกปี (0 = ม.1 เทอม 1)</summary>
        static int TermIndex(GameState s) => (Math.Max(1, s.clock.week) - 1) / GameCatalog.TermWeeks;

        // ---------- สถานะ ----------

        public static LibraryState Get(GameState s)
        {
            if (s?.places == null || s.clock == null || s.world?.students == null) return null;
            var lib = s.places.library ??= new LibraryState();
            if (lib.ready) return lib;
            lib.ready = true;
            lib.arrivalTerm = TermIndex(s);
            // เซฟที่เล่นมาแล้วหลายเทอมได้หนังสือเข้าใหม่ย้อนหลังด้วย
            Arrive(lib, lib.arrivalTerm * ArrivalsPerTerm);
            NpcBorrow(s, lib, NewNpcLoansPerTurn * 3);
            return lib;
        }

        static RoomInventory Room(GameState s) => RoomItemSystem.EnsureOwn(s, Place);
        static RoomItemRuntime Item(GameState s, string id) => Room(s)?.items.Find(x => x.id == id);
        static bool Urgent(GameState s, string id)
        {
            var x = Item(s, id);
            return x != null && RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), x.condition);
        }
        static bool Broken(GameState s, string id)
        {
            var x = Item(s, id);
            return x != null && x.condition < RoomItemSystem.DefOf(x).FaultBelow;
        }

        /// <summary>ระดับโซน: 1 ดีเยี่ยม (75 ขึ้นไป) · 0 ปกติ · -1 โทรม (ต่ำกว่า 40)</summary>
        public static int ZoneLevel(GameState s, RoomSubZone zone)
        {
            int score = RoomPillarSystem.ZoneScore(s, zone);
            return score >= RoomPillarSystem.BuffAt ? 1 : score < RoomPillarSystem.WarnBelow ? -1 : 0;
        }

        public static Teacher Librarian(GameState s) => CommonRoomSystem.Caretaker(s, Place);

        // ---------- หนังสือและจำนวนฉบับ ----------

        /// <summary>เข้าชั้นแล้ว (เล่มที่เข้าใหม่ทีละเทอมยังไม่มีจนกว่าจะถึงเทอมนั้น)</summary>
        public static bool InStock(GameState s, BookDef b) => b != null && (!b.Arrives || Get(s).arrived.Contains(b.Id));
        public static List<BookDef> Stock(GameState s) => Books.Where(b => InStock(s, b)).ToList();
        public static int Copies(GameState s, BookDef b) => 1 + (int)(Hash(s.seed ^ 0x2C7, Salt(b.Id), 5) % 3u);

        /// <summary>ฉบับที่ว่างบนชั้นสำหรับผู้เล่น · ฉบับที่ห้องสมุดเก็บไว้ให้ผู้เล่นนับว่าว่าง</summary>
        public static int Available(GameState s, BookDef b)
        {
            var lib = Get(s);
            return Math.Max(0, Copies(s, b) - lib.loans.Count(l => l.bookId == b.Id) - lib.damaged.Count(d => d == b.Id));
        }

        /// <summary>ชั้นหนังสือโทรม: เล่มที่ว่างอยู่มีโอกาส 15% ที่หาไม่เจอในเทิร์นนั้น · อาสาจัดชั้นแล้วหาเจอ</summary>
        public static bool Misplaced(GameState s, BookDef b)
            => Get(s).sortedTurn != Turn(s) && ZoneLevel(s, RoomSubZone.LibShelves) < 0 && Roll100(s, Turn(s) + 1000, Salt(b.Id)) < 15;

        /// <summary>คอมสืบค้นใช้ได้ จึงรู้ก่อนเดินไปที่ชั้นว่าเล่มไหนว่าง</summary>
        public static bool CatalogWorks(GameState s) => !Broken(s, "lib_catalog_pc") && !ComputersDown(s);

        /// <summary>เทิร์นที่จะมีคนคืนเล่มนี้เร็วที่สุด · -1 = ไม่มีใครยืมอยู่</summary>
        public static int NextReturn(GameState s, BookDef b)
        {
            var due = Get(s).loans.Where(l => l.bookId == b.Id && l.borrower >= 0).Select(l => l.dueTurn).ToList();
            return due.Count == 0 ? -1 : due.Min();
        }

        // ---------- ยืมและคืน ----------

        public static List<LibraryLoan> MyLoans(GameState s) => Get(s).loans.Where(l => l.borrower < 0).OrderBy(l => l.dueTurn).ToList();
        /// <summary>เล่มที่อยู่ในมือผู้เล่น ใกล้ครบกำหนดคืนก่อน · loan = null เตรียมไว้ให้เล่มที่ซื้อเอง (ยังไม่มีร้านหนังสือ)</summary>
        public static List<(BookDef book, LibraryLoan loan)> HeldBooks(GameState s)
            => Get(s) == null ? new List<(BookDef, LibraryLoan)>()
                : MyLoans(s).Select(l => (book: Find(l.bookId), loan: l)).Where(x => x.book != null).ToList();
        public static LibraryLoan MyLoan(GameState s, string bookId) => Get(s).loans.Find(l => l.borrower < 0 && l.bookId == bookId);
        public static int LateTurns(GameState s, LibraryLoan l) => Math.Max(0, Turn(s) - l.dueTurn);
        static int FineOf(GameState s, LibraryLoan l) => Math.Min(FineCap, LateTurns(s, l) * FinePerTurn);
        public static bool HasOverdue(GameState s) => MyLoans(s).Any(l => LateTurns(s, l) > 0);

        public static int LoanLimit(GameState s)
            => Math.Max(1, (Rank(s) >= 2 ? 4 : Rank(s) == 1 ? 3 : 2) - (ZoneLevel(s, RoomSubZone.LibCounter) < 0 ? 1 : 0));
        public static int HoldLimit(GameState s) => Rank(s) >= 1 ? 2 : 1;
        static int RenewLimit(GameState s) => ZoneLevel(s, RoomSubZone.LibCounter) > 0 ? 2 : 1;

        static string ShelfOf(BookDef b) => b.Kind == BookKind.Text ? "lib_shelf_text" : b.Kind == BookKind.Fiction ? "lib_shelf_fiction" : "lib_shelf_skill";

        public static int BorrowEnergy(GameState s, BookDef b)
            => (Rank(s) >= 0 ? 0 : 1) + (Urgent(s, "lib_scanner") ? 1 : 0) + (Urgent(s, ShelfOf(b)) ? 1 : 0);

        /// <summary>เข้าห้องสมุดไม่ได้เพราะครูบรรณารักษ์เชิญออก</summary>
        public static bool Banned(GameState s) => Get(s) is { } lib && Turn(s) < lib.bannedUntilTurn;

        /// <summary>เหตุผลที่ยืมไม่ได้เป็นคีย์ข้อความ · null = ลองยืมได้ (คอมสืบค้นเสีย จะรู้ว่าเล่มว่างไหมเมื่อเดินไปดู)</summary>
        public static string BorrowBlocker(GameState s, BookDef b)
        {
            var lib = Get(s);
            if (lib == null || !InStock(s, b)) return "game.room.why.none";
            if (Banned(s)) return "game.lib.why.banned";
            if (MyLoan(s, b.Id) != null) return "game.lib.why.have";
            if (HasOverdue(s)) return "game.lib.why.overdue";
            if (lib.fines > 0) return "game.lib.why.fines";
            if (MyLoans(s).Count >= LoanLimit(s)) return "game.lib.why.limit";
            if (s.player.energy < BorrowEnergy(s, b)) return "game.room.why.energy";
            if (!CatalogWorks(s)) return null;
            if (Available(s, b) <= 0) return "game.lib.why.out";
            return Misplaced(s, b) ? "game.lib.why.misplaced" : null;
        }

        public static BorrowResult Borrow(GameState s, BookDef b)
        {
            if (BorrowBlocker(s, b) != null) return BorrowResult.Blocked;
            var lib = Get(s);
            s.player.energy -= BorrowEnergy(s, b);
            if (Available(s, b) <= 0 || Misplaced(s, b)) return BorrowResult.NotFound;
            lib.loans.Add(new LibraryLoan { bookId = b.Id, borrower = -1, dueTurn = Turn(s) + LoanTurns });
            lib.holds.RemoveAll(h => h.bookId == b.Id);
            AfterAct(s, "library_borrow");
            return BorrowResult.Done;
        }

        /// <summary>มีนักเรียนคนอื่นจองเล่มนี้ต่อ จึงต่ออายุไม่ได้</summary>
        static bool Wanted(GameState s, LibraryLoan l) => Roll100(s, l.dueTurn + 3000, Salt(l.bookId)) < 25;

        public static string RenewBlocker(GameState s, LibraryLoan l)
        {
            if (l == null || Banned(s)) return l == null ? "game.room.why.none" : "game.lib.why.banned";
            if (LateTurns(s, l) > 0) return "game.lib.why.overdue";
            if (l.renewed >= RenewLimit(s)) return "game.lib.why.renewed";
            return Wanted(s, l) ? "game.lib.why.wanted" : null;
        }

        public static bool Renew(GameState s, LibraryLoan l)
        {
            if (RenewBlocker(s, l) != null) return false;
            l.dueTurn += LoanTurns;
            l.renewed++;
            return true;
        }

        /// <summary>ตู้หยอดคืนอยู่หน้าห้อง คืนได้แม้เข้าห้องสมุดไม่ได้ · ตู้เสียต้องเดินไปคืนที่เคาน์เตอร์ ใช้พลังงาน 1</summary>
        public static int ReturnEnergy(GameState s) => Broken(s, "lib_return_box") ? 1 : 0;
        public static string ReturnBlocker(GameState s, LibraryLoan l)
            => l == null ? "game.room.why.none" : s.player.energy < ReturnEnergy(s) ? "game.room.why.energy" : null;

        /// <summary>คืนหนังสือ คืนค่าปรับที่เพิ่มเข้าบัตร · -1 = คืนไม่ได้</summary>
        public static int Return(GameState s, LibraryLoan l)
        {
            if (ReturnBlocker(s, l) != null) return -1;
            var lib = Get(s);
            int fine = FineOf(s, l);
            s.player.energy -= ReturnEnergy(s);
            lib.fines += fine;
            lib.loans.Remove(l);
            return fine;
        }

        public static int PayFines(GameState s)
        {
            var lib = Get(s);
            int paid = Math.Min(lib.fines, Math.Max(0, s.player.money));
            if (paid <= 0) return 0;
            s.player.money -= paid;
            lib.fines -= paid;
            if (Room(s) is { } inv) CommonRoomSystem.AddBudget(inv, paid);
            return paid;
        }

        public static LibraryHold MyHold(GameState s, string bookId) => Get(s).holds.Find(h => h.bookId == bookId);

        public static string HoldBlocker(GameState s, BookDef b)
        {
            var lib = Get(s);
            if (lib == null || !InStock(s, b) || MyLoan(s, b.Id) != null || Available(s, b) > 0) return "game.room.why.none";
            if (Banned(s)) return "game.lib.why.banned";
            if (MyHold(s, b.Id) != null) return "game.lib.why.held";
            return lib.holds.Count >= HoldLimit(s) ? "game.lib.why.hold_limit" : null;
        }

        public static bool Hold(GameState s, BookDef b)
        {
            if (HoldBlocker(s, b) != null) return false;
            Get(s).holds.Add(new LibraryHold { bookId = b.Id });
            return true;
        }

        public static void CancelHold(GameState s, string bookId) => Get(s).holds.RemoveAll(h => h.bookId == bookId);

        // ---------- ที่นั่งและความเงียบ ----------

        public static LibrarySeat Seat(GameState s)
        {
            var lib = Get(s);
            return lib == null || lib.seatTurn != Turn(s) ? LibrarySeat.Big : (LibrarySeat)lib.seat;
        }

        public static bool ExamCrunch(GameState s)
        {
            int w = (Math.Max(1, s.clock.week) - 1) % GameCatalog.TermWeeks + 1;
            return w == 9 || w == 10 || w == 19 || w == 20;
        }

        /// <summary>ที่นั่งแบบนี้ทั้งหมดกับที่ว่าง · โซนที่นั่งโทรมเหลือสองในสาม · โต๊ะอ่านรวมว่างเสมอ (total = 0)</summary>
        public static (int free, int total) Seats(GameState s, LibrarySeat seat)
        {
            int total = SeatCount(seat);
            if (total == 0) return (1, 0);
            if (total > 1 && ZoneLevel(s, RoomSubZone.LibSeats) < 0) total = total * 2 / 3;
            int chance = ExamCrunch(s) ? 85 : 40, taken = 0;
            for (int i = 0; i < total; i++)
                if (Roll100(s, Turn(s) + 5000, (int)seat * 16 + i) < chance) taken++;
            // คนที่ตั้งใจมาห้องสมุดวันนี้ได้ที่นั่งก่อน กระจายไปที่นั่งเดี่ยว ริมหน้าต่าง และโซฟาตามลำดับ
            var order = new[] { LibrarySeat.Carrel, LibrarySeat.Window, LibrarySeat.Sofa };
            int at = Array.IndexOf(order, seat);
            if (at >= 0)
            {
                int intent = CommonRoomSystem.StudentsHere(s, Place).Count(z => z.doing == "library");
                taken = Math.Max(taken, Math.Min(total, (intent + 2 - at) / 3));
            }
            return (total - taken, total);
        }

        public static string SeatBlocker(GameState s, LibrarySeat seat)
        {
            var lib = Get(s);
            if (lib == null) return "game.room.why.none";
            if (Banned(s)) return "game.lib.why.banned";
            if (seat == Seat(s)) return null;
            if (seat != LibrarySeat.Big && lib.movedTurn == Turn(s)) return "game.lib.why.moved";
            return Seats(s, seat).free > 0 ? null : "game.lib.why.seat_full";
        }

        public static bool Sit(GameState s, LibrarySeat seat)
        {
            if (SeatBlocker(s, seat) != null) return false;
            var lib = Get(s);
            lib.seat = (int)seat;
            lib.seatTurn = Turn(s);
            return true;
        }

        public static int Quiet(GameState s)
        {
            var lib = Get(s);
            int q = 65 + ZoneLevel(s, RoomSubZone.LibEntrance) * 10;
            if (Urgent(s, "lib_door")) q -= 10;
            if (Broken(s, "lib_fans")) q -= 10;
            q -= 8 * CommonRoomSystem.StudentsHere(s, Place).Count(z => z.bullyArchetype > 0);
            if (lib.noiseTurn == Turn(s)) q -= 15 * lib.noiseThisTurn;
            return Clamp(q);
        }

        /// <summary>คำบอกความเงียบ: game.lib.quiet.{good|ok|bad}</summary>
        public static string QuietKey(GameState s)
        {
            int q = Quiet(s);
            return "game.lib.quiet." + (q >= QuietGood ? "good" : q >= QuietBad ? "ok" : "bad");
        }

        /// <summary>ติวคู่ได้ที่โต๊ะอ่านรวมกับห้องติวเท่านั้น</summary>
        public static string TutorBlocker(GameState s)
        {
            if (Get(s) == null) return null;
            if (Banned(s)) return "game.lib.why.banned";
            var seat = Seat(s);
            return seat == LibrarySeat.Big || seat == LibrarySeat.Tutor ? null : "game.lib.why.tutor_seat";
        }

        /// <summary>คอมและเครื่องพิมพ์ใช้ไม่ได้เพราะโซนสื่อโทรม</summary>
        public static bool ComputersDown(GameState s) => ZoneLevel(s, RoomSubZone.LibMedia) < 0;

        /// <summary>ใช้คอมห้องสมุดในเทิร์นนี้แล้วและโซนสื่อดีเยี่ยม: ขั้นค้นคว้าของโครงงานได้คุณภาพเพิ่ม 1</summary>
        public static int ResearchBonus(GameState s)
            => s?.places?.library is { } lib && lib.computerTurn == Turn(s) && ZoneLevel(s, RoomSubZone.LibMedia) > 0 ? 1 : 0;

        /// <summary>ใช้ของหรือทำอะไรกับเพื่อนในห้องสมุด: มีเสียงดังไหม</summary>
        public static void OnUse(GameState s, string actionId, bool social)
        {
            if (RoomDamageCatalog.InteractAction(actionId)?.Item == "lib_pcs") Get(s).computerTurn = Turn(s);
            if (IsLoud(actionId) || (social && NoTalk(Seat(s)))) MakeNoise(s);
        }

        /// <summary>คุยหรือชวนทำกิจกรรมในห้องสมุด นั่งในที่ที่คุยไม่ได้นับเป็นเสียงดัง</summary>
        public static void OnTalk(GameState s)
        {
            if (NoTalk(Seat(s))) MakeNoise(s);
        }

        static void MakeNoise(GameState s)
        {
            var lib = Get(s);
            if (lib == null || Banned(s)) return;
            int turn = Turn(s);
            if (lib.noiseWeek != s.clock.week) { lib.noiseWeek = s.clock.week; lib.noiseCount = 0; }
            if (lib.noiseTurn != turn) { lib.noiseTurn = turn; lib.noiseThisTurn = 0; }
            lib.noiseThisTurn++;
            lib.noiseCount++;
            if (lib.noiseCount == 1) lib.notice = "warned";
            else if (lib.noiseCount == 2)
            {
                lib.notice = "moved";
                lib.movedTurn = lib.seatTurn = turn;
                lib.seat = (int)LibrarySeat.Big;
            }
            else
            {
                lib.notice = "banned";
                lib.bannedUntilTurn = turn + 3;
                int conduct = s.player.conduct;
                s.player.conduct = Clamp(conduct - StaffRoomSystem.Penalty(s, 2));
                lib.noticeLoss = conduct - s.player.conduct;
                TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.banned");
            }
        }

        /// <summary>คำเตือนของครูบรรณารักษ์ที่ยังไม่ได้แสดง เรียกแล้วล้าง</summary>
        public static string TakeNotice(GameState s)
        {
            var lib = s?.places?.library;
            string n = lib?.notice;
            if (lib != null) lib.notice = null;
            return n;
        }

        /// <summary>หลังทำอะไรในห้องสมุดสำเร็จ: นับว่ามา และลุ้นเหตุการณ์ของสถานที่</summary>
        static void AfterAct(GameState s, string actionId)
        {
            PlaceSystem.NoteVisit(s, Place);
            PlaceEventSystem.TryTriggerAfterAction(s, PlaceCatalog.FindPlace(Place), actionId);
        }

        // ---------- อ่านหนังสือ ----------

        public static LibraryRead ReadOf(GameState s, string bookId) => Get(s).reads.Find(r => r.bookId == bookId);
        public static int PagesRead(GameState s, string bookId) => ReadOf(s, bookId)?.pages ?? 0;
        public static bool Finished(GameState s, string bookId) => ReadOf(s, bookId)?.finished ?? false;

        /// <summary>หน้าต่อครั้งถ้านั่งแบบนี้ในห้องสมุดตอนนี้</summary>
        public static int PagesAt(GameState s, LibrarySeat seat)
        {
            if (seat == LibrarySeat.Tutor) return 0;
            int quiet = Quiet(s);
            return SeatPages(seat) + (ZoneLevel(s, RoomSubZone.LibSeats) > 0 ? 5 : 0) + (quiet >= QuietGood ? 5 : quiet < QuietBad ? -5 : 0);
        }

        /// <summary>here = อ่านในห้องสมุด (ไม่ต้องยืมก่อน) · ไม่ใช่ = อ่านที่อื่น ต้องยืมออกมาแล้ว</summary>
        public static ReadPlan Plan(GameState s, BookDef b, bool here)
        {
            var lib = Get(s);
            var plan = new ReadPlan { Energy = ReadEnergy, StudyEnergy = b != null && b.Kind == BookKind.Text ? 1 : 0, Why = "game.room.why.none" };
            if (lib == null || b == null || !InStock(s, b)) return plan;
            plan.Pages = Math.Min(here ? PagesAt(s, Seat(s)) : PagesElsewhere, b.Pages - PagesRead(s, b.Id));
            if (Finished(s, b.Id)) plan.Why = "game.lib.why.finished";
            else if (here && Banned(s)) plan.Why = "game.lib.why.banned";
            else if (!here && MyLoan(s, b.Id) == null) plan.Why = "game.lib.why.not_borrowed";
            else if (here && Seat(s) == LibrarySeat.Tutor) plan.Why = "game.lib.why.tutor_only";
            else if (here && Seat(s) == LibrarySeat.Sofa && b.Kind != BookKind.Fiction) plan.Why = "game.lib.why.sofa_fiction";
            else if (here && MyLoan(s, b.Id) == null && Available(s, b) <= 0) plan.Why = "game.lib.why.out";
            else if (here && MyLoan(s, b.Id) == null && Misplaced(s, b)) plan.Why = "game.lib.why.misplaced";
            else if (lib.readTurn == Turn(s) && lib.readsThisTurn >= ReadsPerTurn) plan.Why = "game.lib.why.read_enough";
            else if (s.player.energy < plan.Energy) plan.Why = "game.room.why.energy";
            else if (plan.StudyEnergy > 0 && StudyEnergyLeft(s) < plan.StudyEnergy) plan.Why = "game.place.err.study_energy";
            else plan.Why = null;
            return plan;
        }

        static int StudyEnergyLeft(GameState s)
        {
            StudyPlan.Ensure(s);
            StudyPlan.RefreshStudyEnergy(s);
            return s.study.studyEnergy;
        }

        public static ReadOutcome Read(GameState s, BookDef b, bool here)
        {
            var o = new ReadOutcome { Book = b };
            var plan = Plan(s, b, here);
            if (plan.Why != null) return o;
            var lib = Get(s);
            var p = s.player;
            int turn = Turn(s);
            p.energy -= plan.Energy;
            if (plan.StudyEnergy > 0)
            {
                s.study.studyEnergySpent = Math.Min(s.study.studyEnergyMax, s.study.studyEnergySpent + plan.StudyEnergy);
                StudyPlan.RefreshStudyEnergy(s);
            }
            if (lib.readTurn != turn) { lib.readTurn = turn; lib.readsThisTurn = 0; }
            lib.readsThisTurn++;

            var read = ReadOf(s, b.Id);
            if (read == null) lib.reads.Add(read = new LibraryRead { bookId = b.Id });
            int from = read.pages, to = Math.Min(b.Pages, from + plan.Pages);
            read.pages = to;
            o.Ok = true;
            o.Pages = to - from;
            o.Finished = read.finished = to >= b.Pages;

            int hap = 0, fat = 0;
            if (b.Kind == BookKind.Text) o.Mastery = AddMastery(s, b.Subject, to / 10 - from / 10);
            else if (b.Kind == BookKind.Fiction)
            {
                int steps = to / 20 - from / 20;
                hap += steps;
                fat -= steps;
            }
            if (here)
            {
                var seat = Seat(s);
                if (seat == LibrarySeat.Window) hap++;
                if (seat == LibrarySeat.Sofa) fat--;
                fat -= ZoneLevel(s, RoomSubZone.LibAir);
                if (Urgent(s, "lib_chairs")) fat++;
                if (b.Kind == BookKind.Text && Quiet(s) >= QuietGood)
                {
                    PlaceSystem.GrantLibraryFocusBuff(s, 2);
                    o.FocusBuff = true;
                }
            }
            if (o.Finished) hap += Finish(s, b, o);

            int hapBefore = p.happiness, fatBefore = p.fatigue;
            if (hap != 0) TurnEngine.AddHappiness(p, hap);
            p.fatigue = Clamp(p.fatigue + fat);
            o.Happiness = p.happiness - hapBefore;
            o.Fatigue = p.fatigue - fatBefore;
            if (b.Kind == BookKind.Text) p.studyActTurn = turn + 1;
            if (here) AfterAct(s, "library_read");
            return o;
        }

        static int AddMastery(GameState s, int subject, int amount)
        {
            if (amount <= 0 || subject < 0) return 0;
            var st = StudyPlan.Ensure(s);
            int before = st.understanding[subject];
            st.understanding[subject] = Clamp(before + amount);
            StudyPlan.SyncStudy(s);
            return st.understanding[subject] - before;
        }

        /// <summary>อ่านจบครั้งแรก · คืนความสุขที่ได้เพิ่ม</summary>
        static int Finish(GameState s, BookDef b, ReadOutcome o)
        {
            TurnEngine.AddFeed(s, "Book", "game.lib.feed.finished." + b.Kind.ToString().ToLowerInvariant(), BookArg(b));
            if (b.Kind == BookKind.Fiction) return 4;
            if (b.Kind == BookKind.Text)
            {
                o.Mastery += AddMastery(s, b.Subject, 6);
                o.Teacher = StudyPlan.TeacherOf(s, GameCatalog.Subjects[b.Subject]);
                o.TeacherRespect = CommonRoomSystem.AddTeacher(s, o.Teacher, respect: 3);
                return 0;
            }
            int line = b.Topic.Length == 3 ? b.Topic[2] - '0' : -1;
            if (b.Topic.StartsWith("sk") && s.player.skills != null && line < s.player.skills.Length)
            {
                int before = s.player.skills[line];
                s.player.skills[line] = Clamp(before + 2);
                o.SkillDelta = s.player.skills[line] - before;
            }
            else if (b.Topic.StartsWith("cr"))
            {
                int before = RoomRepairSystem.Skills(s)[line];
                RoomRepairSystem.AddSkill(s, line, 2);
                o.SkillDelta = RoomRepairSystem.Skills(s)[line] - before;
            }
            return 0;
        }

        /// <summary>ชื่อหนังสือในข่าวของวัน: หนังสือเรียนใช้ชื่อวิชา เล่มอื่นใช้ชื่อเล่ม</summary>
        static string BookArg(BookDef b)
            => "k:" + (b.Kind == BookKind.Text ? "game.subject." + GameCatalog.Subjects[b.Subject] : "game.lib.book." + b.Id);

        // ---------- ทางเลือกในเหตุการณ์จากหนังสือเสริม ----------

        /// <summary>หนังสือเสริมที่อ่านจบแล้วและใช้กับเหตุการณ์นี้ได้ (null = ไม่มี)</summary>
        public static BookDef BookForEvent(GameState s, string eventId)
        {
            var lib = s?.places?.library;
            if (lib?.reads == null) return null;
            foreach (string topic in TopicsFor(eventId))
                foreach (var r in lib.reads)
                    if (r.finished && Find(r.bookId) is { Kind: BookKind.Skill } b && b.Topic == topic) return b;
            return null;
        }

        // ---------- คุยเรื่องหนังสือ ----------

        /// <summary>นิยายที่ผู้เล่นอ่านจบแล้ว และนักเรียนคนนี้เคยยืม ยังไม่เคยคุยกัน</summary>
        public static BookDef SharedNovel(GameState s, Student who)
        {
            var lib = Get(s);
            if (lib == null || who == null) return null;
            return lib.history.Where(h => h.studentId == who.id && Finished(s, h.bookId) && !lib.talked.Contains(h.bookId + "@" + who.id))
                .Select(h => Find(h.bookId)).FirstOrDefault(b => b != null);
        }

        public const int NovelTalkEnergy = 1, NovelTalkClose = 3;

        public static int TalkNovel(GameState s, Student who, bool here)
        {
            var b = SharedNovel(s, who);
            if (b == null || s.player.energy < NovelTalkEnergy) return -1;
            s.player.energy -= NovelTalkEnergy;
            Get(s).talked.Add(b.Id + "@" + who.id);
            int gain = AddClose(s, who, NovelTalkClose);
            if (here) OnTalk(s);
            return gain;
        }

        static int AddClose(GameState s, Student who, int amount)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(s, who);
            int before = rel.close;
            rel.known = true;
            rel.lastTalkTurn = Turn(s);
            SocialSystem.AddClose(rel, amount);
            return rel.close - before;
        }

        // ---------- อาสาบรรณารักษ์ ----------

        /// <summary>ขั้นอาสา: -1 ไม่ได้เป็น · 0 ผู้ช่วยใหม่ · 1 บรรณารักษ์อาสา · 2 หัวหน้าบรรณารักษ์อาสา</summary>
        public static int Rank(GameState s)
        {
            var v = Get(s)?.volunteer;
            return v == null || !v.active ? -1 : RankOf(v.shifts);
        }
        static int RankOf(int shifts) => shifts >= RankShifts[2] ? 2 : shifts >= RankShifts[1] ? 1 : 0;
        /// <summary>กะที่ต้องทำอีกก่อนเลื่อนขั้น · 0 = ขั้นสูงสุดแล้ว</summary>
        public static int ShiftsToNext(GameState s)
        {
            int rank = Rank(s);
            return rank < 0 || rank >= 2 ? 0 : RankShifts[rank + 1] - Get(s).volunteer.shifts;
        }

        public static string ApplyBlocker(GameState s)
        {
            var lib = Get(s);
            if (lib == null || lib.volunteer.active) return "game.room.why.none";
            if (Banned(s)) return "game.lib.why.banned";
            if (lib.volunteer.barredTerm == TermIndex(s)) return "game.lib.why.barred";
            if (s.player.conduct < ApplyConduct) return "game.lib.why.conduct";
            return HasOverdue(s) || lib.fines > 0 ? "game.lib.why.debt" : null;
        }

        public static bool Apply(GameState s, int day)
        {
            if (ApplyBlocker(s) != null || day < 0 || day > 2) return false;
            var v = Get(s).volunteer;
            v.active = true;
            v.day = day;
            v.shifts = v.missed = 0;
            v.lastShiftWeek = -1;
            v.firstWeek = s.clock.day <= day ? s.clock.week : s.clock.week + 1;
            return true;
        }

        public static void Quit(GameState s)
        {
            var v = Get(s).volunteer;
            v.active = false;
            v.barredTerm = TermIndex(s);
        }

        public static string ShiftBlocker(GameState s, ShiftJob job)
        {
            var lib = Get(s);
            if (lib == null || !lib.volunteer.active) return "game.room.why.none";
            if (Banned(s)) return "game.lib.why.banned";
            if (lib.volunteer.lastShiftWeek == s.clock.week) return "game.lib.why.shift_done";
            if (lib.volunteer.day != s.clock.day) return "game.lib.why.shift_day";
            if (s.player.energy < ShiftEnergy) return "game.room.why.energy";
            return job == ShiftJob.Mend && lib.damaged.Count == 0 ? "game.lib.why.no_damaged" : null;
        }

        public static ShiftOutcome Shift(GameState s, ShiftJob job)
        {
            var o = new ShiftOutcome { Job = job };
            if (ShiftBlocker(s, job) != null) return o;
            var lib = Get(s);
            var v = lib.volunteer;
            int rank = Rank(s);
            s.player.energy -= ShiftEnergy;
            v.lastShiftWeek = s.clock.week;
            v.missed = 0;
            v.shifts++;
            o.Ok = true;

            switch (job)
            {
                case ShiftJob.Shelve:
                {
                    var x = Room(s)?.items.Where(i => RoomItemSystem.DefOf(i).SubZone == RoomSubZone.LibShelves).OrderBy(i => i.condition).First();
                    var k = x?.causes?.OrderByDescending(c => c.damage).FirstOrDefault();
                    if (k != null)
                    {
                        int before = x.condition;
                        RoomItemSystem.Restore(x, k.id, ShiftDamageCut);
                        RoomItemSystem.ComputeRoomCondition(s, Place);
                        o.ConditionDelta = x.condition - before;
                    }
                    if (x != null) o.Target = x.id;
                    lib.sortedTurn = Turn(s);
                    break;
                }
                case ShiftJob.Mend:
                {
                    o.Target = lib.damaged[0];
                    lib.damaged.RemoveAt(0);
                    int before = RoomRepairSystem.Skills(s)[3];
                    RoomRepairSystem.AddSkill(s, 3, 1);
                    o.CraftDelta = RoomRepairSystem.Skills(s)[3] - before;
                    break;
                }
                default:
                    foreach (var l in lib.loans.Where(l => l.borrower >= 0)
                        .OrderByDescending(l => PeopleSystem.FindStudentRelation(s, l.borrower)?.known == true ? 1 : 0)
                        .ThenBy(l => Hash(s.seed, Turn(s), l.borrower)).Take(2).ToList())
                    {
                        var who = s.world.students.Find(z => z != null && z.id == l.borrower);
                        if (who == null) continue;
                        AddClose(s, who, 2);
                        o.Seen.Add((who, Find(l.bookId)));
                    }
                    break;
            }

            s.player.conduct = Clamp(s.player.conduct + 1);
            o.TrustDelta = CommonRoomSystem.AddTeacher(s, Librarian(s), trust: 2);
            o.Rank = Rank(s);
            o.RankUp = o.Rank > rank;
            if (o.RankUp && o.Rank == 2)
            {
                var portfolio = StudyPlan.Ensure(s).portfolio;
                if (!portfolio.Contains(PortfolioTag)) portfolio.Add(PortfolioTag);
            }
            AfterAct(s, "library_shift");
            return o;
        }

        // ---------- ลบค่าปรับให้เพื่อน ----------

        /// <summary>นักเรียนคนนี้ค้างค่าปรับอยู่ และผู้เล่นเป็นหัวหน้าบรรณารักษ์อาสาที่ลบให้ได้</summary>
        public static bool CanWaive(GameState s, Student who)
        {
            var lib = Get(s);
            if (lib == null || who == null || Rank(s) < 2 || Roll100(s, s.clock.week + 7000, who.id) >= 30) return false;
            return lib.waiveWeek != s.clock.week || !lib.waived.Contains(who.id);
        }

        /// <summary>ลบค่าปรับให้เพื่อน · caught = ครูบรรณารักษ์รู้ พ้นหน้าที่ทันที · คืนความสนิทที่เพิ่ม (-1 = ทำไม่ได้)</summary>
        public static int Waive(GameState s, Student who, out bool caught)
        {
            caught = false;
            if (!CanWaive(s, who)) return -1;
            var lib = Get(s);
            if (lib.waiveWeek != s.clock.week) { lib.waiveWeek = s.clock.week; lib.waived.Clear(); }
            lib.waived.Add(who.id);
            int gain = AddClose(s, who, 4);
            caught = Roll100(s, Turn(s) + 9000, who.id) < WaiveCaughtChance;
            if (!caught) return gain;
            s.player.conduct = Clamp(s.player.conduct - StaffRoomSystem.Penalty(s, 4));
            Quit(s);
            TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.waive_caught");
            return gain;
        }

        // ---------- เวลาเดิน ----------

        public static void OnTurnStart(GameState s)
        {
            var lib = Get(s);
            if (lib == null) return;
            int turn = Turn(s);
            lib.notice = null;

            // หนังสือเข้าใหม่ทุกต้นเทอม
            int term = TermIndex(s);
            if (term > lib.arrivalTerm)
            {
                int count = (term - lib.arrivalTerm) * ArrivalsPerTerm + (ZoneLevel(s, RoomSubZone.LibShelves) > 0 ? 2 : 0);
                lib.arrivalTerm = term;
                int came = Arrive(lib, count);
                if (came > 0) TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.arrivals", "n:" + came);
            }

            // คนอื่นคืนหนังสือ บางเล่มกลับมาชำรุด
            foreach (var l in lib.loans.Where(l => l.borrower >= 0 && l.dueTurn <= turn).ToList())
            {
                lib.loans.Remove(l);
                if (lib.damaged.Count < MaxDamaged && Roll100(s, turn, l.borrower) < 5) lib.damaged.Add(l.bookId);
            }
            // ครูบรรณารักษ์ซ่อมเองได้สัปดาห์ละเล่ม
            if (s.clock.day == 0 && lib.damaged.Count > 0) lib.damaged.RemoveAt(0);

            TickMyLoans(s, lib);
            TickHolds(s, lib, turn);
            NpcBorrow(s, lib, NewNpcLoansPerTurn);
            TickVolunteer(s, lib.volunteer);
        }

        static int Arrive(LibraryState lib, int count)
        {
            var next = Books.Where(b => b.Arrives && !lib.arrived.Contains(b.Id)).ToList();
            // สลับนิยายกับหนังสือเสริม แต่ละเทอมจึงได้ทั้งสองแบบ
            var fiction = next.Where(b => b.Kind == BookKind.Fiction).ToList();
            var skill = next.Where(b => b.Kind != BookKind.Fiction).ToList();
            int came = 0;
            for (; came < count && fiction.Count + skill.Count > 0; came++)
            {
                var from = skill.Count == 0 || (came % 2 == 0 && fiction.Count > 0) ? fiction : skill;
                lib.arrived.Add(from[0].Id);
                from.RemoveAt(0);
            }
            return came;
        }

        static void TickMyLoans(GameState s, LibraryState lib)
        {
            foreach (var l in lib.loans.Where(l => l.borrower < 0).ToList())
            {
                int late = LateTurns(s, l);
                var b = Find(l.bookId);
                if (late <= 0 || b == null) continue;
                if (late >= LostAt)
                {
                    lib.loans.Remove(l);
                    lib.fines += LostPrice;
                    TurnEngine.AddFeed(s, "FaceWarn", "game.lib.feed.lost", BookArg(b), "n:" + LostPrice);
                }
                else if (late >= LateReportAt && !l.lateReported)
                {
                    l.lateReported = true;
                    s.player.conduct = Clamp(s.player.conduct - StaffRoomSystem.Penalty(s, 1));
                    TurnEngine.AddFeed(s, "FaceWarn", "game.lib.feed.late_report", BookArg(b));
                }
                else if (late == 1) TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.late", BookArg(b), "n:" + FinePerTurn);
            }
        }

        static void TickHolds(GameState s, LibraryState lib, int turn)
        {
            foreach (var h in lib.holds.ToList())
            {
                var b = Find(h.bookId);
                if (b == null || (h.readyUntil >= 0 && turn > h.readyUntil)) lib.holds.Remove(h);
                else if (h.readyUntil < 0 && Available(s, b) > 0)
                {
                    h.readyUntil = turn + HoldTurns;
                    TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.hold_ready", BookArg(b));
                }
            }
        }

        static void TickVolunteer(GameState s, LibraryVolunteer v)
        {
            if (!v.active || s.clock.day != 0) return;
            int last = s.clock.week - 1;
            if (last < v.firstWeek || v.lastShiftWeek >= last) return;
            v.missed++;
            if (v.missed >= 2)
            {
                Quit(s);
                TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.shift_out");
            }
            else TurnEngine.AddFeed(s, "PlaceLibrary", "game.lib.feed.shift_missed");
        }

        /// <summary>นักเรียนที่ตั้งใจไปห้องสมุดหรืออ่านหนังสือเทิร์นนี้ยืมคนละ 1 เล่ม เลือกประเภทตามกลุ่ม · คนที่ผู้เล่นรู้จักมาก่อน</summary>
        static void NpcBorrow(GameState s, LibraryState lib, int limit)
        {
            int turn = Turn(s), room = MaxNpcLoans - lib.loans.Count(l => l.borrower >= 0);
            limit = Math.Min(limit, room);
            if (limit <= 0) return;
            var borrowing = new HashSet<int>(lib.loans.Select(l => l.borrower));
            var readers = s.world.students
                .Where(z => z != null && z.id != s.player.studentId && (z.doing == "library" || z.doing == "reading")
                    && string.IsNullOrEmpty(z.reserveKind) && z.grade >= 1 && z.grade <= 6 && !borrowing.Contains(z.id))
                .OrderByDescending(z => (PeopleSystem.FindStudentRelation(s, z.id)?.known == true ? 60 : 0) + (int)(Hash(s.seed ^ 0x33D, turn, z.id) % 100u))
                .ThenBy(z => z.id)
                .Take(limit).ToList();
            var stock = Stock(s);
            foreach (var z in readers)
            {
                uint h = Hash(s.seed ^ 0x77A, turn, z.id);
                var kind = KindFor(z, (int)(h % 100u));
                bool senior = z.grade >= 4;
                var pool = stock.Where(b => b.Kind == kind && (kind != BookKind.Text || b.Senior == senior) && FreeForOthers(s, lib, b)).ToList();
                if (pool.Count == 0) continue;
                var book = pool[(int)((h >> 8) % (uint)pool.Count)];
                lib.loans.Add(new LibraryLoan { bookId = book.Id, borrower = z.id, dueTurn = turn + 2 + (int)((h >> 20) % 5u) });
                if (kind != BookKind.Fiction || lib.history.Exists(t => t.studentId == z.id && t.bookId == book.Id)) continue;
                lib.history.Add(new LibraryTrace { bookId = book.Id, studentId = z.id });
                if (lib.history.Count > MaxHistory) lib.history.RemoveAt(0);
            }
        }

        /// <summary>ฉบับที่เก็บไว้ให้ผู้เล่นที่จองไว้ คนอื่นยืมไม่ได้</summary>
        static bool FreeForOthers(GameState s, LibraryState lib, BookDef b)
            => Available(s, b) - (lib.holds.Exists(h => h.bookId == b.Id) ? 1 : 0) > 0;

        static BookKind KindFor(Student z, int roll)
        {
            string g = z.group >= 0 && z.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[z.group] : "ordinary";
            int text = g == "nerd" ? 60 : g == "artist" ? 10 : g == "activist" ? 25 : 35;
            int fiction = g == "nerd" ? 20 : g == "artist" ? 70 : g == "activist" ? 25 : 45;
            return roll < text ? BookKind.Text : roll < text + fiction ? BookKind.Fiction : BookKind.Skill;
        }
    }
}
