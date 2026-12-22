using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using UnityEngine;

namespace ClassAndClan.Game
{
    public enum BookKind { Text, Fiction, Skill }
    /// <summary>แบบที่นั่งในห้องสมุด · Big = โต๊ะอ่านรวม นั่งได้เสมอ</summary>
    public enum LibrarySeat { Big, Window, Carrel, Sofa, Tutor }

    public sealed class BookDef
    {
        public string Id;
        public BookKind Kind;
        /// <summary>วิชาของหนังสือเรียน (index ใน GameCatalog.Subjects) · -1 = ไม่ใช่หนังสือเรียน</summary>
        public int Subject = -1;
        /// <summary>ทักษะของหนังสือเสริม: sk0–4 ทักษะผู้เล่น · cr0–3 สายช่าง · pol กลยุทธ์การเมือง</summary>
        public string Topic = "";
        public bool Senior;
        public int Pages;
        /// <summary>เข้าใหม่ทีละเทอม ไม่ได้มีตั้งแต่เปิดเกม</summary>
        public bool Arrives;
        public string Title => Kind == BookKind.Text
            ? Loc.Format(Senior ? "game.lib.book.text_high" : "game.lib.book.text_low", Loc.Get("game.subject." + GameCatalog.Subjects[Subject]))
            : Loc.Get("game.lib.book." + Id);
    }

    /// <summary>หนังสือและค่าคงที่ของห้องสมุดกลาง (docs/zone1-rooms.md ส่วนที่ 3) ข้อมูลหนังสือ: Resources/Data/Library/books.txt</summary>
    public static class LibraryCatalog
    {
        public const int ReadsPerTurn = 2, ReadEnergy = 2, PagesElsewhere = 15;
        public const int LoanTurns = 6, HoldTurns = 3, FinePerTurn = 5, FineCap = 50, LateReportAt = 4, LostAt = 12, LostPrice = 120;
        public const int QuietGood = 70, QuietBad = 40;

        /// <summary>แบบที่นั่ง: จำนวนที่ (0 = ไม่จำกัด) · หน้าต่อครั้ง · คุยไม่ได้</summary>
        public static int SeatCount(LibrarySeat seat) => seat == LibrarySeat.Window ? 4 : seat == LibrarySeat.Carrel ? 6 : seat == LibrarySeat.Sofa ? 3 : seat == LibrarySeat.Tutor ? 1 : 0;
        public static int SeatPages(LibrarySeat seat) => seat == LibrarySeat.Carrel ? 30 : seat == LibrarySeat.Tutor ? 0 : seat == LibrarySeat.Big ? 20 : 25;
        public static bool NoTalk(LibrarySeat seat) => seat == LibrarySeat.Window || seat == LibrarySeat.Carrel;

        /// <summary>การใช้ของที่มีเสียงดัง (รวมการกระทำเสี่ยง) ครูบรรณารักษ์ได้ยินทุกครั้ง</summary>
        static readonly HashSet<string> Loud = new HashSet<string>
        {
            "lchair_drag", "lcomic_giggle", "lcart_ride", "ltut_party", "lsofa_jump", "lprint_face", "ldoor_slam", "lfloor_slide", "ltrash_shot",
        };
        public static bool IsLoud(string actionId) => actionId != null && Loud.Contains(actionId);
        public static IEnumerable<string> LoudIds => Loud;

        /// <summary>เหตุการณ์ในสถานที่ที่หนังสือเสริมช่วยเปิดทางเลือกเพิ่มได้ (ข้อตัดสินใจ 181) คู่กับหัวข้อของหนังสือ</summary>
        static readonly Dictionary<string, string[]> EventTopics = new Dictionary<string, string[]>
        {
            { "ev_chalk_markers", new[] { "cr3" } },
            { "ev_brooms", new[] { "cr0", "sk2" } },
            { "ev_student_chairs", new[] { "cr0" } },
            { "ev_class_ac_broken", new[] { "cr2", "cr1" } },
            { "ev_class_inspection", new[] { "sk1" } },
            { "ev_lib_same_book", new[] { "sk0" } },
            { "ev_lib_rare_book", new[] { "sk3" } },
            { "ev_lab_glitch", new[] { "cr1", "cr2" } },
            { "ev_lab_showcase", new[] { "sk0", "sk3" } },
            { "ev_teacher_overhear", new[] { "sk4", "pol" } },
            { "ev_teacher_suspicion", new[] { "pol", "sk0" } },
        };
        public static string[] TopicsFor(string eventId) => eventId != null && EventTopics.TryGetValue(eventId, out var t) ? t : Array.Empty<string>();
        public static IEnumerable<string> EventIds => EventTopics.Keys;

        static List<BookDef> _books;
        static Dictionary<string, BookDef> _byId;

        public static IReadOnlyList<BookDef> Books { get { Load(); return _books; } }
        public static BookDef Find(string id) { Load(); return id != null && _byId.TryGetValue(id, out var b) ? b : null; }

        static void Load()
        {
            if (_books != null) return;
            var asset = Resources.Load<TextAsset>("Data/Library/books");
            LoadFromText(asset != null ? asset.text : "");
        }

        /// <summary>รูปแบบแถว: id|kind|วิชาหรือทักษะ|level|pages|arrival</summary>
        public static void LoadFromText(string text)
        {
            _books = new List<BookDef>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//")) continue;
                var p = line.Split('|');
                if (p.Length < 6) continue;
                var kind = p[1] == "text" ? BookKind.Text : p[1] == "fiction" ? BookKind.Fiction : BookKind.Skill;
                _books.Add(new BookDef
                {
                    Id = p[0],
                    Kind = kind,
                    Subject = kind == BookKind.Text ? Array.IndexOf(GameCatalog.Subjects, p[2]) : -1,
                    Topic = kind == BookKind.Skill ? p[2] : "",
                    Senior = p[3] == "high",
                    Pages = int.Parse(p[4]),
                    Arrives = p[5] == "1",
                });
            }
            _byId = _books.ToDictionary(b => b.Id);
        }
    }
}
