using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.UI
{
    public enum LineIconKind
    {
        Gear,
        Folder,
        Users,
        Globe,
        Trophy,
        ChevronRight,
        Close,
        Check,
        ChevronLeft,
        ChevronDown,
        ArrowRight,
        ArrowUp,
        ArrowDown,
        Dice,
        Plus,
        Minus,
        Search,
        // ศาสนา (หน้าสร้างตัวละคร)
        Dharma,
        Cross,
        CrescentStar,
        Khanda,
        Om,
        Bacon,
        NoReligion,
        More,
        Pencil,
        Sliders,
        // คำเตือนเบาของระบบจับคู่ตัวเลือก (#259): วงกลมตัว i
        Info,
        YouTube,
        Instagram,
        SocialX,
        // หน้าหลักในเกม (R13-Main): แท็บ 5 แท็บ ค่าสถานะ 4 ค่า เงิน พลังงาน และไอคอนเรื่องราว
        Phone,
        User,
        School,
        Calendar,
        Book,
        Smile,
        Star,
        Heart,
        Bolt,
        Coin,
        Flag,
        Lock,
        // ศาสนาอื่น (หน้าสร้างตัวละคร)
        Pastafarian,
        Jedi,
        Dudeism,
        Kopimism,
        Caodaism,
        Bahai,
        Tenrikyo,
        Rastafari,
        Zoroastrianism,
        Jainism,
        // อาชีพ (หน้าสร้างตัวละคร)
        Briefcase,
        Store,
        Shield,
        MedicalCross,
        Code,
        Calculator,
        Scale,
        Wrench,
        Sprout,
        Fish,
        Car,
        Bike,
        Utensils,
        Scissors,
        Palette,
        MusicNote,
        Mic,
        Plane,
        Flask,
        Home,
        GraduationCap,
        Clock,
        ExamPaper,
        // ไอคอน 4 สถานะหลักเมื่อค่าต่ำ (เตือน < 35 และวิกฤต < 20)
        BookWarn,
        BookCrit,
        FaceWarn,
        FaceCrit,
        StarWarn,
        StarCrit,
        HeartWarn,
        HeartCrit,
        // กิจกรรมระหว่างคาบในแผนห้องเรียน (#226 #227)
        Chat,
        Moon,
        Megaphone,
        DoorOut,
        // ปุ่มที่นั่งในแท็บการเรียน (R17)
        Seat,
        // ปุ่มการกระทำในการ์ดคน (R17): ทำกิจกรรม ให้ของ ซื้อของ
        Gamepad, Gift, Cart,
    }

    /// <summary>
    /// ไอคอนเวกเตอร์สไตล์ Duolingo Cozy Flat Solid บนตาราง 24x24
    /// เน้นรูปทรงโค้งมนอวบ สี Solid Color ซ้อนชิ้นชัดเจน ไร้ Gradient และไร้เส้นกรอบบาง
    /// </summary>
    [UxmlElement]
    public partial class LineIcon : VisualElement
    {
        const float Grid = 24f;

        LineIconKind _kind;
        bool _emphasized;

        [UxmlAttribute]
        public LineIconKind kind
        {
            get => _kind;
            set { _kind = value; MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public bool emphasized
        {
            get => _emphasized;
            set { if (_emphasized == value) return; _emphasized = value; MarkDirtyRepaint(); }
        }

        public LineIcon()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        void Draw(MeshGenerationContext ctx)
        {
            var rect = contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            float k = Mathf.Min(rect.width, rect.height) / Grid;
            Vector2 o = new Vector2(rect.x + (rect.width - Grid * k) * 0.5f, rect.y + (rect.height - Grid * k) * 0.5f);
            Vector2 P(float x, float y) => o + new Vector2(x, y) * k;

            var p = ctx.painter2D;
            var duo = MakeDuoTone(resolvedStyle.color, _emphasized);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            switch (_kind)
            {
                case LineIconKind.YouTube:
                    DrawDuoYouTube(p, P, k, duo);
                    break;
                case LineIconKind.Instagram:
                    DrawDuoInstagram(p, P, k, duo);
                    break;
                case LineIconKind.SocialX:
                    DrawDuoSocialX(p, P, k, duo);
                    break;
                case LineIconKind.Gear:
                    DrawDuoGear(p, P, k, duo);
                    break;
                case LineIconKind.Folder:
                    DrawDuoFolder(p, P, k, duo);
                    break;
                case LineIconKind.Users:
                    DrawDuoUsers(p, P, k, duo);
                    break;
                case LineIconKind.Globe:
                    DrawDuoGlobe(p, P, k, duo);
                    break;
                case LineIconKind.Trophy:
                    DrawDuoTrophy(p, P, k, duo);
                    break;
                case LineIconKind.Close:
                    DrawDuoClose(p, P, k, duo);
                    break;
                case LineIconKind.Check:
                    DrawDuoCheck(p, P, k, duo);
                    break;
                case LineIconKind.ChevronLeft:
                    DrawDuoChevron(p, P, k, duo, -1, 0);
                    break;
                case LineIconKind.ChevronDown:
                    DrawDuoChevron(p, P, k, duo, 0, 1);
                    break;
                case LineIconKind.ArrowRight:
                    DrawDuoArrow(p, P, k, duo, 1, 0);
                    break;
                case LineIconKind.ArrowUp:
                    DrawDuoArrow(p, P, k, duo, 0, -1);
                    break;
                case LineIconKind.ArrowDown:
                    DrawDuoArrow(p, P, k, duo, 0, 1);
                    break;
                case LineIconKind.Dice:
                    DrawDuoDice(p, P, k, duo);
                    break;
                case LineIconKind.Plus:
                    DrawDuoPlus(p, P, k, duo);
                    break;
                case LineIconKind.Minus:
                    DrawDuoMinus(p, P, k, duo);
                    break;
                case LineIconKind.Search:
                    DrawDuoSearch(p, P, k, duo);
                    break;
                case LineIconKind.ChevronRight:
                    DrawDuoChevron(p, P, k, duo, 1, 0);
                    break;

                case LineIconKind.Dharma:
                    DrawDuoDharma(p, P, k, duo);
                    break;
                case LineIconKind.Cross:
                    DrawDuoCross(p, P, k, duo);
                    break;
                case LineIconKind.CrescentStar:
                    DrawDuoCrescentStar(p, P, k, duo);
                    break;
                case LineIconKind.Khanda:
                    DrawDuoKhanda(p, P, k, duo);
                    break;
                case LineIconKind.Om:
                    DrawDuoOm(p, P, k, duo);
                    break;
                case LineIconKind.Bacon:
                    DrawDuoBacon(p, P, k, duo);
                    break;
                case LineIconKind.NoReligion:
                    DrawDuoNoReligion(p, P, k, duo);
                    break;
                case LineIconKind.More:
                    DrawDuoMore(p, P, k, duo);
                    break;
                case LineIconKind.Pastafarian:
                    DrawDuoPastafarian(p, P, k, duo);
                    break;
                case LineIconKind.Jedi:
                    DrawDuoJedi(p, P, k, duo);
                    break;
                case LineIconKind.Dudeism:
                    DrawDuoDudeism(p, P, k, duo);
                    break;
                case LineIconKind.Kopimism:
                    DrawDuoKopimism(p, P, k, duo);
                    break;
                case LineIconKind.Caodaism:
                    DrawDuoCaodaism(p, P, k, duo);
                    break;
                case LineIconKind.Bahai:
                    DrawDuoBahai(p, P, k, duo);
                    break;
                case LineIconKind.Tenrikyo:
                    DrawDuoTenrikyo(p, P, k, duo);
                    break;
                case LineIconKind.Rastafari:
                    DrawDuoRastafari(p, P, k, duo);
                    break;
                case LineIconKind.Zoroastrianism:
                    DrawDuoZoroastrianism(p, P, k, duo);
                    break;
                case LineIconKind.Jainism:
                    DrawDuoJainism(p, P, k, duo);
                    break;

                case LineIconKind.Pencil:
                    DrawDuoPencil(p, P, k, duo);
                    break;

                case LineIconKind.Sliders:
                    DrawDuoSliders(p, P, k, duo);
                    break;

                case LineIconKind.Phone:
                    DrawDuoPhone(p, P, k, duo);
                    break;
                case LineIconKind.User:
                    DrawDuoUser(p, P, k, duo);
                    break;
                case LineIconKind.School:
                    DrawDuoSchool(p, P, k, duo);
                    break;
                case LineIconKind.Calendar:
                    DrawDuoCalendar(p, P, k, duo);
                    break;
                case LineIconKind.Book:
                    DrawDuoBook(p, P, k, duo);
                    break;
                case LineIconKind.Smile:
                    DrawDuoSmile(p, P, k, duo);
                    break;
                case LineIconKind.Star:
                    DrawDuoStar(p, P, k, duo);
                    break;
                case LineIconKind.Heart:
                    DrawDuoHeart(p, P, k, duo);
                    break;
                case LineIconKind.BookWarn:
                    DrawDuoBookWarn(p, P, k, duo);
                    break;
                case LineIconKind.BookCrit:
                    DrawDuoBookCrit(p, P, k, duo);
                    break;
                case LineIconKind.FaceWarn:
                    DrawDuoFaceWarn(p, P, k, duo);
                    break;
                case LineIconKind.FaceCrit:
                    DrawDuoFaceCrit(p, P, k, duo);
                    break;
                case LineIconKind.StarWarn:
                    DrawDuoStarWarn(p, P, k, duo);
                    break;
                case LineIconKind.StarCrit:
                    DrawDuoStarCrit(p, P, k, duo);
                    break;
                case LineIconKind.HeartWarn:
                    DrawDuoHeartWarn(p, P, k, duo);
                    break;
                case LineIconKind.HeartCrit:
                    DrawDuoHeartCrit(p, P, k, duo);
                    break;
                case LineIconKind.Bolt:
                    DrawDuoBolt(p, P, k, duo);
                    break;
                case LineIconKind.Coin:
                    DrawDuoCoin(p, P, k, duo);
                    break;
                case LineIconKind.Flag:
                    DrawDuoFlag(p, P, k, duo);
                    break;
                case LineIconKind.Lock:
                    DrawDuoLock(p, P, k, duo);
                    break;
                case LineIconKind.Info:
                    DrawDuoInfo(p, P, k, duo);
                    break;

                case LineIconKind.Briefcase:
                    DrawDuoBriefcase(p, P, k, duo);
                    break;
                case LineIconKind.Store:
                    DrawDuoStore(p, P, k, duo);
                    break;
                case LineIconKind.Shield:
                    DrawDuoShield(p, P, k, duo);
                    break;
                case LineIconKind.MedicalCross:
                    DrawDuoMedicalCross(p, P, k, duo);
                    break;
                case LineIconKind.Code:
                    DrawDuoCode(p, P, k, duo);
                    break;
                case LineIconKind.Calculator:
                    DrawDuoCalculator(p, P, k, duo);
                    break;
                case LineIconKind.Scale:
                    DrawDuoScale(p, P, k, duo);
                    break;
                case LineIconKind.Wrench:
                    DrawDuoWrench(p, P, k, duo);
                    break;
                case LineIconKind.Sprout:
                    DrawDuoSprout(p, P, k, duo);
                    break;
                case LineIconKind.Fish:
                    DrawDuoFish(p, P, k, duo);
                    break;
                case LineIconKind.Car:
                    DrawDuoCar(p, P, k, duo);
                    break;
                case LineIconKind.Bike:
                    DrawDuoBike(p, P, k, duo);
                    break;
                case LineIconKind.Utensils:
                    DrawDuoUtensils(p, P, k, duo);
                    break;
                case LineIconKind.Scissors:
                    DrawDuoScissors(p, P, k, duo);
                    break;
                case LineIconKind.Palette:
                    DrawDuoPalette(p, P, k, duo);
                    break;
                case LineIconKind.MusicNote:
                    DrawDuoMusicNote(p, P, k, duo);
                    break;
                case LineIconKind.Mic:
                    DrawDuoMic(p, P, k, duo);
                    break;
                case LineIconKind.Plane:
                    DrawDuoPlane(p, P, k, duo);
                    break;
                case LineIconKind.Flask:
                    DrawDuoFlask(p, P, k, duo);
                    break;
                case LineIconKind.Home:
                    DrawDuoHome(p, P, k, duo);
                    break;
                case LineIconKind.GraduationCap:
                    DrawDuoGraduationCap(p, P, k, duo);
                    break;
                case LineIconKind.Clock:
                    DrawDuoClock(p, P, k, duo);
                    break;
                case LineIconKind.ExamPaper:
                    DrawDuoExamPaper(p, P, k, duo);
                    break;

                case LineIconKind.Chat:
                    DrawDuoChat(p, P, k, duo);
                    break;
                case LineIconKind.Moon:
                    DrawDuoMoon(p, P, k, duo);
                    break;
                case LineIconKind.Megaphone:
                    DrawDuoMegaphone(p, P, k, duo);
                    break;
                case LineIconKind.DoorOut:
                    DrawDuoDoorOut(p, P, k, duo);
                    break;
                case LineIconKind.Seat:
                    DrawDuoSeat(p, P, k, duo);
                    break;
                case LineIconKind.Gamepad:
                    DrawDuoGamepad(p, P, k, duo);
                    break;
                case LineIconKind.Gift:
                    DrawDuoGift(p, P, k, duo);
                    break;
                case LineIconKind.Cart:
                    DrawDuoCart(p, P, k, duo);
                    break;
            }
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        // =====================================================================
        // Duolingo-Style Cozy Flat Solid Icons (All Icons)
        // ทรงโค้งมนอวบ สี Solid Color ซ้อนชิ้นชัดเจน ไร้ Gradient และไร้เส้นกรอบบาง
        // =====================================================================

        readonly struct DuoTone
        {
            public readonly Color Main;
            public readonly Color Light;
            public readonly Color Soft;
            public readonly Color Deep;

            public DuoTone(Color main, Color light, Color soft, Color deep)
            {
                Main = main;
                Light = light;
                Soft = soft;
                Deep = deep;
            }
        }

        static DuoTone MakeDuoTone(Color c, bool emphasized)
        {
            float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            if (lum >= 0.72f)
            {
                // ไอคอนสีขาว/สว่างบนปุ่มสีเข้ม: ใช้สีพื้นตัดเป็นรายละเอียดด้านในให้อ่านชัดเสมอ
                return new DuoTone(
                    c,
                    new Color(c.r, c.g, c.b, c.a * 0.68f),
                    new Color(0.08f, 0.12f, 0.20f, c.a * 0.74f),
                    new Color(c.r, c.g, c.b, c.a * 0.86f)
                );
            }

            return new DuoTone(
                c,
                SolidMix(c, Color.white, emphasized ? 0.42f : 0.36f),
                SolidMix(c, Color.white, 0.85f),
                SolidMix(c, new Color(0.03f, 0.06f, 0.12f, 1f), 0.28f)
            );
        }

        static Color SolidMix(Color a, Color b, float t) =>
            new Color(Mathf.Lerp(a.r, b.r, t), Mathf.Lerp(a.g, b.g, t), Mathf.Lerp(a.b, b.b, t), a.a);

        static void FillCircle(Painter2D p, Vector2 c, float r, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        static void FillEllipse(Painter2D p, Vector2 c, float rx, float ry, Color fill)
        {
            const float K = 0.55228475f;
            float ox = rx * K, oy = ry * K;
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - ry));
            p.BezierCurveTo(new Vector2(c.x + ox, c.y - ry), new Vector2(c.x + rx, c.y - oy), new Vector2(c.x + rx, c.y));
            p.BezierCurveTo(new Vector2(c.x + rx, c.y + oy), new Vector2(c.x + ox, c.y + ry), new Vector2(c.x, c.y + ry));
            p.BezierCurveTo(new Vector2(c.x - ox, c.y + ry), new Vector2(c.x - rx, c.y + oy), new Vector2(c.x - rx, c.y));
            p.BezierCurveTo(new Vector2(c.x - rx, c.y - oy), new Vector2(c.x - ox, c.y - ry), new Vector2(c.x, c.y - ry));
            p.ClosePath();
            p.Fill();
        }

        static void FillRoundRect(Painter2D p, System.Func<float, float, Vector2> P, float x0, float y0, float x1, float y1, float r, Color fill)
        {
            const float K = 0.55228475f;
            float rr = Mathf.Min(r, (x1 - x0) * 0.5f, (y1 - y0) * 0.5f);
            float c = rr * (1f - K);
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(P(x0 + rr, y0));
            p.LineTo(P(x1 - rr, y0));
            p.BezierCurveTo(P(x1 - c, y0), P(x1, y0 + c), P(x1, y0 + rr));
            p.LineTo(P(x1, y1 - rr));
            p.BezierCurveTo(P(x1, y1 - c), P(x1 - c, y1), P(x1 - rr, y1));
            p.LineTo(P(x0 + rr, y1));
            p.BezierCurveTo(P(x0 + c, y1), P(x0, y1 - c), P(x0, y1 - rr));
            p.LineTo(P(x0, y0 + rr));
            p.BezierCurveTo(P(x0, y0 + c), P(x0 + c, y0), P(x0 + rr, y0));
            p.ClosePath();
            p.Fill();
        }

        static void FillPill(Painter2D p, Vector2 a, Vector2 b, float width, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void FillPlumpPoly(Painter2D p, Vector2[] points, float radius, Color fill, float maxFrac = 0.40f)
        {
            p.fillColor = fill;
            p.BeginPath();
            for (int i = 0; i < points.Length; i++)
            {
                var prev = points[(i + points.Length - 1) % points.Length];
                var curr = points[i];
                var next = points[(i + 1) % points.Length];
                var before = Vector2.MoveTowards(curr, prev, Mathf.Min(radius, Vector2.Distance(curr, prev) * maxFrac));
                var after = Vector2.MoveTowards(curr, next, Mathf.Min(radius, Vector2.Distance(curr, next) * maxFrac));
                if (i == 0) p.MoveTo(before); else p.LineTo(before);
                p.BezierCurveTo(Vector2.Lerp(before, curr, 2f / 3f), Vector2.Lerp(after, curr, 2f / 3f), after);
            }
            p.ClosePath();
            p.Fill();
        }

        static void FillTorso(Painter2D p, System.Func<float, float, Vector2> P, float x0, float x1, float topY, float botY, Color fill)
        {
            float cx = (x0 + x1) * 0.5f;
            float w = x1 - x0;
            float r = Mathf.Min(2.4f, w * 0.22f, (botY - topY) * 0.42f);
            float midY = Mathf.Lerp(topY, botY, 0.62f);
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(P(x0 + r, botY));
            p.BezierCurveTo(P(x0 + r * 0.3f, botY), P(x0, botY - r * 0.3f), P(x0, botY - r));
            p.LineTo(P(x0, midY));
            p.BezierCurveTo(P(x0, topY + (midY - topY) * 0.12f), P(cx - w * 0.30f, topY), P(cx, topY));
            p.BezierCurveTo(P(cx + w * 0.30f, topY), P(x1, topY + (midY - topY) * 0.12f), P(x1, midY));
            p.LineTo(P(x1, botY - r));
            p.BezierCurveTo(P(x1, botY - r * 0.3f), P(x1 - r * 0.3f, botY), P(x1 - r, botY));
            p.ClosePath();
            p.Fill();
        }

        static void DrawDuoPhone(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 4.8f, 2f, 19.2f, 22f, 3.8f, t.Main);
            FillRoundRect(p, P, 6.8f, 5.2f, 17.2f, 17.6f, 1.9f, t.Soft);
            FillPill(p, P(10.2f, 3.6f), P(13.8f, 3.6f), 1.3f * k, t.Soft);
            FillCircle(p, P(12f, 19.8f), 1.2f * k, t.Soft);
            // บล็อกแชตมุมมนบนหน้าจอแบบ Duolingo
            FillRoundRect(p, P, 8.2f, 7.2f, 13.8f, 10.2f, 1.2f, t.Light);
            FillRoundRect(p, P, 10.2f, 11.8f, 15.8f, 14.8f, 1.2f, t.Main);
        }

        static void DrawDuoUser(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillTorso(p, P, 3.6f, 20.4f, 13.0f, 21.5f, t.Main);
            // แถบไฮไลต์ไหล่แบบสีทึบ (Solid)
            FillEllipse(p, P(8.6f, 15.8f), 2.2f * k, 1.0f * k, t.Light);
            FillCircle(p, P(12f, 7.2f), 4.5f * k, t.Main);
            FillEllipse(p, P(10.3f, 5.6f), 1.2f * k, 0.75f * k, t.Light);
        }

        static void DrawDuoUsers(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // เพื่อนด้านหลัง (โทนอ่อนกว่าเป็นชิ้นสีทึบซ้อนหลัง)
            FillTorso(p, P, 11.4f, 22.0f, 13.4f, 20.4f, t.Light);
            FillCircle(p, P(16.6f, 8.2f), 3.35f * k, t.Light);
            // เพื่อนด้านหน้า (สีหลักอวบเด่น)
            FillTorso(p, P, 2.0f, 16.0f, 13.0f, 21.2f, t.Main);
            FillCircle(p, P(9.0f, 7.6f), 4.0f * k, t.Main);
            FillEllipse(p, P(7.6f, 6.2f), 1.05f * k, 0.65f * k, t.Light);
        }

        static void DrawDuoSchool(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ปีกอาคารซ้าย-ขวาโค้งมน
            FillRoundRect(p, P, 2.0f, 11.2f, 22.0f, 21.4f, 2.4f, t.Light);
            // ตัวอาคารกลาง
            FillRoundRect(p, P, 6.6f, 8.4f, 17.4f, 21.4f, 1.5f, t.Main);
            // หลังคาจั่วมุมมนอวบ
            FillPlumpPoly(p, new[] { P(5.2f, 9.4f), P(12f, 2.6f), P(18.8f, 9.4f) }, 1.8f * k, t.Deep, 0.38f);
            // นาฬิกากลม
            FillCircle(p, P(12f, 11.0f), 2.1f * k, t.Soft);
            FillCircle(p, P(12f, 11.0f), 0.75f * k, t.Main);
            // ประตูโค้งด้านล่าง
            p.fillColor = t.Soft;
            p.BeginPath();
            p.MoveTo(P(9.8f, 21.4f));
            p.LineTo(P(9.8f, 17.4f));
            p.BezierCurveTo(P(9.8f, 15.2f), P(14.2f, 15.2f), P(14.2f, 17.4f));
            p.LineTo(P(14.2f, 21.4f));
            p.ClosePath();
            p.Fill();
            // หน้าต่างปีกซ้าย-ขวา
            FillRoundRect(p, P, 3.8f, 14.0f, 5.6f, 17.8f, 0.9f, t.Soft);
            FillRoundRect(p, P, 18.4f, 14.0f, 20.2f, 17.8f, 0.9f, t.Soft);
        }

        static void DrawDuoGear(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            const int teeth = 6;
            float rOuter = 10.2f * k;
            float rInner = 7.4f * k;
            float step = Mathf.PI * 2f / teeth;
            var pts = new Vector2[teeth * 4];
            for (int i = 0; i < teeth; i++)
            {
                float a = i * step - Mathf.PI / 2f;
                Vector2 Pt(float ang, float r) => c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                pts[i * 4] = Pt(a - step * 0.34f, rInner);
                pts[i * 4 + 1] = Pt(a - step * 0.19f, rOuter);
                pts[i * 4 + 2] = Pt(a + step * 0.19f, rOuter);
                pts[i * 4 + 3] = Pt(a + step * 0.34f, rInner);
            }
            FillPlumpPoly(p, pts, 1.35f * k, t.Main, 0.42f);
            FillCircle(p, c, 5.1f * k, t.Light);
            FillCircle(p, c, 2.9f * k, t.Soft);
        }

        static void DrawDuoCoin(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            FillCircle(p, c, 9.8f * k, t.Main);
            // แสงสะท้อนขอบเหรียญด้านบนซ้ายแบบทึบ
            p.strokeColor = t.Light;
            p.lineWidth = 1.6f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(c, 7.6f * k, 195f, 255f);
            p.Stroke();
            // สัญลักษณ์บาทอวบมนสีตัดชัด
            p.strokeColor = t.Soft;
            p.lineWidth = 1.85f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            Line(p, P(11.3f, 6.2f), P(11.3f, 17.8f));
            p.BeginPath();
            p.MoveTo(P(8.6f, 8.0f)); p.LineTo(P(13.0f, 8.0f));
            p.BezierCurveTo(P(16.2f, 8.0f), P(16.2f, 11.8f), P(13.0f, 11.8f));
            p.LineTo(P(10.2f, 11.8f));
            p.MoveTo(P(13.0f, 11.8f));
            p.BezierCurveTo(P(16.8f, 11.8f), P(16.8f, 16.0f), P(13.0f, 16.0f));
            p.LineTo(P(8.6f, 16.0f));
            p.Stroke();
        }

        static void DrawDuoBolt(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPlumpPoly(p, new[]
            {
                P(14.0f, 2.0f), P(4.4f, 13.4f), P(10.8f, 13.4f),
                P(9.6f, 22.0f), P(19.6f, 10.4f), P(13.2f, 10.4f)
            }, 1.4f * k, t.Main, 0.36f);
            // เหลี่ยมแสงสีทึบด้านบนซ้าย
            FillPlumpPoly(p, new[]
            {
                P(13.0f, 4.4f), P(7.5f, 11.4f), P(11.6f, 11.4f)
            }, 0.8f * k, t.Light, 0.32f);
        }

        static void DrawDuoShield(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // โล่เต็มใบมุมมนอวบ
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(12f, 2.4f));
            p.BezierCurveTo(P(14.8f, 2.4f), P(17.8f, 3.8f), P(19.6f, 5.2f));
            p.BezierCurveTo(P(20.2f, 5.7f), P(20.4f, 6.4f), P(20.4f, 7.4f));
            p.LineTo(P(20.4f, 12.2f));
            p.BezierCurveTo(P(20.4f, 16.9f), P(16.6f, 20.1f), P(12.8f, 21.4f));
            p.BezierCurveTo(P(12.3f, 21.6f), P(11.7f, 21.6f), P(11.2f, 21.4f));
            p.BezierCurveTo(P(7.4f, 20.1f), P(3.6f, 16.9f), P(3.6f, 12.2f));
            p.LineTo(P(3.6f, 7.4f));
            p.BezierCurveTo(P(3.6f, 6.4f), P(3.8f, 5.7f), P(4.4f, 5.2f));
            p.BezierCurveTo(P(6.2f, 3.8f), P(9.2f, 2.4f), P(12f, 2.4f));
            p.ClosePath();
            p.Fill();
            // ซีกขวาตัดสีทึบสว่างกว่าสไตล์ Duolingo
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(12f, 2.4f));
            p.BezierCurveTo(P(14.8f, 2.4f), P(17.8f, 3.8f), P(19.6f, 5.2f));
            p.BezierCurveTo(P(20.2f, 5.7f), P(20.4f, 6.4f), P(20.4f, 7.4f));
            p.LineTo(P(20.4f, 12.2f));
            p.BezierCurveTo(P(20.4f, 16.9f), P(16.6f, 20.1f), P(12.8f, 21.4f));
            p.BezierCurveTo(P(12.4f, 21.55f), P(12.1f, 21.6f), P(12f, 21.6f));
            p.ClosePath();
            p.Fill();
        }

        static void DrawDuoInfo(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            FillCircle(p, c, 9.8f * k, t.Main);
            FillEllipse(p, P(8.2f, 6.8f), 2.1f * k, 1.15f * k, t.Light);
            FillCircle(p, P(12f, 7.6f), 1.65f * k, t.Soft);
            FillPill(p, P(12f, 11.6f), P(12f, 16.8f), 2.9f * k, t.Soft);
        }

        static void DrawDuoFlag(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ผืนธงโค้งมนพลิ้ว
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(6.0f, 4.4f));
            p.BezierCurveTo(P(10.5f, 3.2f), P(15.0f, 5.4f), P(19.4f, 4.4f));
            p.BezierCurveTo(P(20.4f, 4.2f), P(20.8f, 5.1f), P(20.1f, 5.9f));
            p.LineTo(P(17.9f, 8.6f));
            p.BezierCurveTo(P(17.4f, 9.0f), P(17.4f, 9.4f), P(17.9f, 9.8f));
            p.LineTo(P(20.1f, 12.5f));
            p.BezierCurveTo(P(20.8f, 13.3f), P(20.3f, 14.2f), P(19.3f, 14.0f));
            p.BezierCurveTo(P(15.0f, 15.0f), P(10.5f, 12.8f), P(6.0f, 14.0f));
            p.ClosePath();
            p.Fill();
            // แถบไฮไลต์สีทึบบนผืนธง
            FillPill(p, P(8.6f, 7.2f), P(14.4f, 7.6f), 1.8f * k, t.Light);
            // เสาธงอวบมนกับหัวกลม
            FillPill(p, P(5.6f, 4.2f), P(5.6f, 20.6f), 2.6f * k, t.Deep);
            FillCircle(p, P(5.6f, 3.8f), 1.75f * k, t.Main);
        }

        static void DrawDuoBook(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ปกหนังสือรองพื้น
            FillRoundRect(p, P, 1.8f, 6.4f, 22.2f, 20.4f, 2.8f, t.Deep);
            // หน้าซ้ายโค้งอวบ
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(11.6f, 6.2f));
            p.BezierCurveTo(P(9.0f, 4.2f), P(5.6f, 3.8f), P(3.0f, 4.5f));
            p.BezierCurveTo(P(2.4f, 4.7f), P(2.2f, 5.2f), P(2.2f, 6.0f));
            p.LineTo(P(2.2f, 17.6f));
            p.BezierCurveTo(P(2.2f, 18.4f), P(2.7f, 18.9f), P(3.5f, 18.8f));
            p.BezierCurveTo(P(6.0f, 18.2f), P(9.2f, 18.4f), P(11.6f, 19.6f));
            p.ClosePath();
            p.Fill();
            // หน้าขวาโทนสว่างกว่าเป็นชิ้นทึบ
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(12.4f, 6.2f));
            p.BezierCurveTo(P(15.0f, 4.2f), P(18.4f, 3.8f), P(21.0f, 4.5f));
            p.BezierCurveTo(P(21.6f, 4.7f), P(21.8f, 5.2f), P(21.8f, 6.0f));
            p.LineTo(P(21.8f, 17.6f));
            p.BezierCurveTo(P(21.8f, 18.4f), P(21.3f, 18.9f), P(20.5f, 18.8f));
            p.BezierCurveTo(P(18.0f, 18.2f), P(14.8f, 18.4f), P(12.4f, 19.6f));
            p.ClosePath();
            p.Fill();
            // แถบข้อความมน ๆ บนหน้ากระดาษ
            FillPill(p, P(4.8f, 9.2f), P(9.2f, 9.6f), 1.6f * k, t.Soft);
            FillPill(p, P(4.8f, 13.0f), P(8.6f, 13.3f), 1.6f * k, t.Soft);
            FillPill(p, P(14.8f, 9.6f), P(19.2f, 9.2f), 1.6f * k, t.Soft);
            FillPill(p, P(15.4f, 13.3f), P(19.2f, 13.0f), 1.6f * k, t.Soft);
        }

        static void DrawDuoBookWarn(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // หน้าซ้าย
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(11.8f, 6.0f));
            p.BezierCurveTo(P(9.0f, 4.1f), P(5.6f, 3.8f), P(2.8f, 4.6f));
            p.BezierCurveTo(P(2.2f, 4.8f), P(2.0f, 5.3f), P(2.0f, 6.1f));
            p.LineTo(P(2.0f, 17.8f));
            p.BezierCurveTo(P(2.0f, 18.6f), P(2.6f, 19.0f), P(3.4f, 18.9f));
            p.BezierCurveTo(P(6.0f, 18.2f), P(9.2f, 18.5f), P(11.8f, 19.8f));
            p.ClosePath();
            p.Fill();
            // หน้าขวาตกเอียง
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(12.2f, 6.4f));
            p.BezierCurveTo(P(15.0f, 5.2f), P(18.4f, 5.6f), P(21.2f, 6.8f));
            p.BezierCurveTo(P(21.8f, 7.1f), P(22.0f, 7.6f), P(22.0f, 8.4f));
            p.LineTo(P(22.0f, 19.4f));
            p.BezierCurveTo(P(22.0f, 20.2f), P(21.4f, 20.6f), P(20.6f, 20.4f));
            p.BezierCurveTo(P(18.0f, 19.4f), P(14.8f, 19.0f), P(12.2f, 20.0f));
            p.ClosePath();
            p.Fill();
            // รอยร้าวสันหนังสือชัดเจน
            p.strokeColor = t.Soft;
            p.lineWidth = 2.0f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(12.2f, 5.8f));
            p.LineTo(P(10.3f, 10.6f));
            p.LineTo(P(13.6f, 14.0f));
            p.LineTo(P(11.8f, 19.6f));
            p.Stroke();
        }

        static void DrawDuoBookCrit(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ซีกซ้ายขาดเอียง
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(10.4f, 5.8f));
            p.BezierCurveTo(P(8.0f, 4.0f), P(4.8f, 3.8f), P(2.4f, 4.6f));
            p.BezierCurveTo(P(1.8f, 4.8f), P(1.6f, 5.3f), P(1.6f, 6.1f));
            p.LineTo(P(1.6f, 17.6f));
            p.BezierCurveTo(P(1.6f, 18.4f), P(2.2f, 18.8f), P(3.0f, 18.7f));
            p.BezierCurveTo(P(5.4f, 18.0f), P(8.0f, 18.2f), P(10.2f, 19.5f));
            p.LineTo(P(9.0f, 14.8f));
            p.LineTo(P(10.8f, 10.8f));
            p.ClosePath();
            p.Fill();
            // ซีกขวาหลุดตก
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(13.6f, 6.8f));
            p.BezierCurveTo(P(16.2f, 5.4f), P(19.2f, 5.5f), P(21.6f, 6.6f));
            p.BezierCurveTo(P(22.2f, 6.9f), P(22.4f, 7.4f), P(22.4f, 8.2f));
            p.LineTo(P(22.4f, 19.4f));
            p.BezierCurveTo(P(22.4f, 20.2f), P(21.8f, 20.6f), P(21.0f, 20.4f));
            p.BezierCurveTo(P(18.6f, 19.4f), P(15.8f, 19.4f), P(13.4f, 20.6f));
            p.LineTo(P(12.4f, 15.8f));
            p.LineTo(P(14.2f, 11.8f));
            p.ClosePath();
            p.Fill();
            FillPill(p, P(4.4f, 9.6f), P(7.6f, 10.0f), 1.5f * k, t.Soft);
            FillPill(p, P(16.4f, 11.2f), P(19.6f, 10.8f), 1.5f * k, t.Soft);
        }

        static void DrawDuoSmile(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillCircle(p, P(12f, 12f), 9.8f * k, t.Main);
            // แก้มป่องสีทึบ
            FillEllipse(p, P(6.3f, 13.0f), 1.7f * k, 1.05f * k, t.Light);
            FillEllipse(p, P(17.7f, 13.0f), 1.7f * k, 1.05f * k, t.Light);
            // ตากลมและรอยยิ้มกว้างโค้งมน
            FillCircle(p, P(8.6f, 9.8f), 1.55f * k, t.Soft);
            FillCircle(p, P(15.4f, 9.8f), 1.55f * k, t.Soft);
            p.strokeColor = t.Soft;
            p.lineWidth = 2.15f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(8.0f, 13.8f));
            p.BezierCurveTo(P(9.6f, 17.3f), P(14.4f, 17.3f), P(16.0f, 13.8f));
            p.Stroke();
        }

        static void DrawDuoFaceWarn(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillCircle(p, P(12f, 12f), 9.8f * k, t.Main);
            FillEllipse(p, P(8.4f, 6.2f), 2.0f * k, 1.0f * k, t.Light);
            // คิ้วตกกังวล
            FillPill(p, P(6.6f, 9.3f), P(9.8f, 7.6f), 1.7f * k, t.Soft);
            FillPill(p, P(17.4f, 9.3f), P(14.2f, 7.6f), 1.7f * k, t.Soft);
            // ตาและปากเอียงกังวล
            FillCircle(p, P(8.6f, 11.4f), 1.4f * k, t.Soft);
            FillCircle(p, P(15.4f, 11.4f), 1.4f * k, t.Soft);
            FillPill(p, P(8.2f, 16.0f), P(15.8f, 14.6f), 2.0f * k, t.Soft);
        }

        static void DrawDuoFaceCrit(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillCircle(p, P(12f, 12f), 9.8f * k, t.Main);
            // ตาหยี > < และปากคว่ำโค้งมน
            p.strokeColor = t.Soft;
            p.lineWidth = 2.1f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(6.8f, 8.4f)); p.LineTo(P(10.0f, 10.3f)); p.LineTo(P(6.8f, 12.2f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(17.2f, 8.4f)); p.LineTo(P(14.0f, 10.3f)); p.LineTo(P(17.2f, 12.2f)); p.Stroke();
            p.BeginPath();
            p.MoveTo(P(7.8f, 16.8f));
            p.BezierCurveTo(P(9.7f, 13.4f), P(14.3f, 13.4f), P(16.2f, 16.8f));
            p.Stroke();
        }

        static Vector2[] PlumpStarPoints(System.Func<float, float, Vector2> P)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (-90f + i * 36f) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 10.4f : 5.5f;
                pts[i] = P(12f + Mathf.Cos(a) * r, 12.6f + Mathf.Sin(a) * r);
            }
            return pts;
        }

        static void DrawDuoStar(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPlumpPoly(p, PlumpStarPoints(P), 1.9f * k, t.Main, 0.44f);
            FillPill(p, P(10.8f, 7.2f), P(9.3f, 10.2f), 1.65f * k, t.Light);
        }

        static void DrawDuoStarWarn(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPlumpPoly(p, PlumpStarPoints(P), 1.9f * k, t.Main, 0.44f);
            p.strokeColor = t.Soft;
            p.lineWidth = 2.0f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(14.6f, 7.6f));
            p.LineTo(P(10.5f, 11.4f));
            p.LineTo(P(13.5f, 14.0f));
            p.LineTo(P(11.6f, 18.2f));
            p.Stroke();
        }

        static void DrawDuoStarCrit(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPlumpPoly(p, new[]
            {
                P(10.6f, 2.4f), P(9.5f, 10.2f), P(11.5f, 13.6f), P(10.5f, 17.8f),
                P(4.5f, 20.9f), P(5.8f, 14.2f), P(1.2f, 9.5f), P(7.7f, 8.6f)
            }, 1.3f * k, t.Main, 0.36f);
            FillPlumpPoly(p, new[]
            {
                P(13.3f, 3.2f), P(16.2f, 9.2f), P(22.8f, 10.2f), P(18.0f, 14.9f),
                P(19.2f, 21.5f), P(13.2f, 18.4f), P(14.2f, 14.2f), P(12.2f, 10.8f)
            }, 1.3f * k, t.Light, 0.36f);
        }

        static void TraceDuoHeart(Painter2D p, System.Func<float, float, Vector2> P)
        {
            // หัวใจอวบมน ปลายล่างกลมละมุนไม่แหลมแข็ง
            p.BeginPath();
            p.MoveTo(P(12f, 20.8f));
            p.BezierCurveTo(P(10.4f, 20.8f), P(2.2f, 15.2f), P(2.2f, 9.0f));
            p.BezierCurveTo(P(2.2f, 5.5f), P(4.8f, 3.6f), P(7.7f, 3.6f));
            p.BezierCurveTo(P(9.7f, 3.6f), P(11.2f, 4.9f), P(12f, 6.6f));
            p.BezierCurveTo(P(12.8f, 4.9f), P(14.3f, 3.6f), P(16.3f, 3.6f));
            p.BezierCurveTo(P(19.2f, 3.6f), P(21.8f, 5.5f), P(21.8f, 9.0f));
            p.BezierCurveTo(P(21.8f, 15.2f), P(13.6f, 20.8f), P(12f, 20.8f));
            p.ClosePath();
        }

        static void DrawDuoHeart(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.fillColor = t.Main;
            TraceDuoHeart(p, P);
            p.Fill();
            // แสงวิบวับทรงแคปซูลโค้งมนบนกลีบซ้ายสไตล์ Duolingo
            p.strokeColor = t.Light;
            p.lineWidth = 2.0f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(5.8f, 9.8f));
            p.BezierCurveTo(P(5.8f, 7.6f), P(7.2f, 6.4f), P(9.0f, 6.6f));
            p.Stroke();
        }

        static void DrawDuoHeartWarn(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.fillColor = t.Main;
            TraceDuoHeart(p, P);
            p.Fill();
            p.strokeColor = t.Soft;
            p.lineWidth = 2.05f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(12.2f, 6.6f));
            p.LineTo(P(10.0f, 10.8f));
            p.LineTo(P(13.6f, 13.6f));
            p.LineTo(P(11.4f, 17.8f));
            p.Stroke();
        }

        static void DrawDuoHeartCrit(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ซีกซ้าย
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(11.0f, 6.8f));
            p.BezierCurveTo(P(10.1f, 5.0f), P(8.4f, 3.6f), P(6.4f, 3.6f));
            p.BezierCurveTo(P(3.6f, 3.6f), P(1.4f, 5.6f), P(1.4f, 9.0f));
            p.BezierCurveTo(P(1.4f, 13.4f), P(5.2f, 17.4f), P(10.8f, 20.6f));
            p.LineTo(P(11.7f, 15.8f));
            p.LineTo(P(9.5f, 12.6f));
            p.LineTo(P(11.3f, 9.5f));
            p.ClosePath();
            p.Fill();
            // ซีกขวาแยกเอียงลงเล็กน้อย
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(13.2f, 7.5f));
            p.LineTo(P(13.6f, 10.2f));
            p.LineTo(P(11.8f, 13.3f));
            p.LineTo(P(14.0f, 16.5f));
            p.LineTo(P(13.2f, 21.2f));
            p.BezierCurveTo(P(18.8f, 18.0f), P(22.6f, 14.0f), P(22.6f, 9.6f));
            p.BezierCurveTo(P(22.6f, 6.2f), P(20.4f, 4.2f), P(17.6f, 4.2f));
            p.BezierCurveTo(P(15.6f, 4.2f), P(14.0f, 5.6f), P(13.2f, 7.5f));
            p.ClosePath();
            p.Fill();
        }

        // =====================================================================
        // UI Controls, Social & Activities (Duolingo Cozy Flat Solid)
        // =====================================================================

        static void DrawDuoYouTube(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 2.0f, 4.6f, 22.0f, 19.4f, 4.8f, t.Main);
            FillPill(p, P(6.6f, 7.2f), P(10.6f, 7.2f), 1.5f * k, t.Light);
            FillPlumpPoly(p, new[] { P(9.6f, 8.2f), P(16.6f, 12.0f), P(9.6f, 15.8f) }, 1.1f * k, t.Soft, 0.34f);
        }

        static void DrawDuoInstagram(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 2.4f, 2.4f, 21.6f, 21.6f, 5.8f, t.Main);
            FillCircle(p, P(12.0f, 12.0f), 5.0f * k, t.Soft);
            FillCircle(p, P(12.0f, 12.0f), 2.8f * k, t.Main);
            FillCircle(p, P(11.1f, 11.0f), 0.9f * k, t.Light);
            FillCircle(p, P(17.3f, 6.7f), 1.45f * k, t.Soft);
        }

        static void DrawDuoSocialX(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(19.2f, 4.2f), P(4.8f, 19.8f), 3.0f * k, t.Light);
            FillPlumpPoly(p, new[] { P(4.0f, 3.6f), P(8.6f, 3.6f), P(20.0f, 20.4f), P(15.4f, 20.4f) }, 1.3f * k, t.Main, 0.35f);
        }

        static void DrawDuoFolder(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // แท็บแฟ้มด้านหลัง
            FillRoundRect(p, P, 2.2f, 4.4f, 11.4f, 12.0f, 2.4f, t.Deep);
            FillRoundRect(p, P, 2.2f, 6.6f, 21.8f, 19.8f, 3.0f, t.Deep);
            // ปกหน้าอวบโค้งมน
            FillRoundRect(p, P, 2.2f, 8.6f, 21.8f, 20.0f, 3.0f, t.Main);
            FillPill(p, P(5.8f, 11.4f), P(11.6f, 11.4f), 1.7f * k, t.Light);
        }

        static void DrawDuoGlobe(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            FillCircle(p, c, 9.8f * k, t.Main);
            // เส้นแวงและเส้นศูนย์สูตรโค้งมนทึบสีตัดชัด
            p.strokeColor = t.Soft;
            p.lineWidth = 1.75f * k;
            p.lineCap = LineCap.Round;
            Line(p, P(3.2f, 12f), P(20.8f, 12f));
            p.BeginPath();
            p.MoveTo(P(12f, 3.0f));
            p.BezierCurveTo(P(16.2f, 6.8f), P(16.2f, 17.2f), P(12f, 21.0f));
            p.BezierCurveTo(P(7.8f, 17.2f), P(7.8f, 6.8f), P(12f, 3.0f));
            p.Stroke();
            p.strokeColor = t.Light;
            p.lineWidth = 1.5f * k;
            p.BeginPath();
            p.MoveTo(P(5.2f, 7.6f));
            p.BezierCurveTo(P(9.0f, 9.0f), P(15.0f, 9.0f), P(18.8f, 7.6f));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(5.2f, 16.4f));
            p.BezierCurveTo(P(9.0f, 15.0f), P(15.0f, 15.0f), P(18.8f, 16.4f));
            p.Stroke();
        }

        static void DrawDuoTrophy(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // หูถ้วยโค้งอวบสองข้าง
            p.strokeColor = t.Light;
            p.lineWidth = 2.4f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(7.4f, 5.8f));
            p.BezierCurveTo(P(2.4f, 5.6f), P(2.4f, 11.4f), P(7.6f, 11.4f));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(16.6f, 5.8f));
            p.BezierCurveTo(P(21.6f, 5.6f), P(21.6f, 11.4f), P(16.4f, 11.4f));
            p.Stroke();
            // ขาและฐานถ้วย
            FillRoundRect(p, P, 10.3f, 13.6f, 13.7f, 19.2f, 1.4f, t.Deep);
            FillRoundRect(p, P, 6.8f, 18.2f, 17.2f, 21.4f, 1.6f, t.Main);
            // ตัวถ้วยโค้งมน
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(6.6f, 4.8f));
            p.BezierCurveTo(P(6.6f, 3.6f), P(7.4f, 3.0f), P(8.6f, 3.0f));
            p.LineTo(P(15.4f, 3.0f));
            p.BezierCurveTo(P(16.6f, 3.0f), P(17.4f, 3.6f), P(17.4f, 4.8f));
            p.LineTo(P(17.4f, 9.2f));
            p.BezierCurveTo(P(17.4f, 12.9f), P(14.9f, 15.2f), P(12.0f, 15.2f));
            p.BezierCurveTo(P(9.1f, 15.2f), P(6.6f, 12.9f), P(6.6f, 9.2f));
            p.ClosePath();
            p.Fill();
            // แสงวิบวับบนตัวถ้วย
            FillPill(p, P(9.4f, 6.2f), P(9.4f, 10.2f), 1.8f * k, t.Light);
            FillCircle(p, P(12.8f, 8.6f), 1.35f * k, t.Soft);
        }

        static void DrawDuoClose(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(6.2f, 6.2f), P(17.8f, 17.8f), 3.3f * k, t.Main);
            FillPill(p, P(17.8f, 6.2f), P(6.2f, 17.8f), 3.3f * k, t.Main);
        }

        static void DrawDuoCheck(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.strokeColor = t.Main;
            p.lineWidth = 3.4f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(4.6f, 12.6f));
            p.LineTo(P(9.6f, 17.6f));
            p.LineTo(P(19.4f, 6.6f));
            p.Stroke();
        }

        static void DrawDuoChevron(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t, int dx, int dy)
        {
            p.strokeColor = t.Main;
            p.lineWidth = 3.2f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            if (dx < 0)
            {
                p.MoveTo(P(15.2f, 5.4f)); p.LineTo(P(8.6f, 12.0f)); p.LineTo(P(15.2f, 18.6f));
            }
            else if (dx > 0)
            {
                p.MoveTo(P(8.8f, 5.4f)); p.LineTo(P(15.4f, 12.0f)); p.LineTo(P(8.8f, 18.6f));
            }
            else
            {
                p.MoveTo(P(5.4f, 8.8f)); p.LineTo(P(12.0f, 15.4f)); p.LineTo(P(18.6f, 8.8f));
            }
            p.Stroke();
        }

        static void DrawDuoArrow(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t, int dx, int dy)
        {
            if (dx > 0)
            {
                FillPill(p, P(4.4f, 12f), P(14.5f, 12f), 3.1f * k, t.Main);
                FillPlumpPoly(p, new[] { P(12.4f, 5.4f), P(20.2f, 12.0f), P(12.4f, 18.6f) }, 1.4f * k, t.Main, 0.34f);
            }
            else if (dy < 0)
            {
                FillPill(p, P(12f, 19.6f), P(12f, 9.5f), 3.1f * k, t.Main);
                FillPlumpPoly(p, new[] { P(5.4f, 11.6f), P(12.0f, 3.8f), P(18.6f, 11.6f) }, 1.4f * k, t.Main, 0.34f);
            }
            else
            {
                FillPill(p, P(12f, 4.4f), P(12f, 14.5f), 3.1f * k, t.Main);
                FillPlumpPoly(p, new[] { P(5.4f, 12.4f), P(12.0f, 20.2f), P(18.6f, 12.4f) }, 1.4f * k, t.Main, 0.34f);
            }
        }

        static void DrawDuoDice(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 2.8f, 2.8f, 21.2f, 21.2f, 4.6f, t.Main);
            FillPill(p, P(6.6f, 5.2f), P(11.4f, 5.2f), 1.3f * k, t.Light);
            foreach (var d in new[] { new Vector2(8.0f, 8.2f), new Vector2(16.0f, 8.2f), new Vector2(12.0f, 12.0f), new Vector2(8.0f, 15.8f), new Vector2(16.0f, 15.8f) })
                FillCircle(p, P(d.x, d.y), 1.65f * k, t.Soft);
        }

        static void DrawDuoPlus(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(12f, 5.0f), P(12f, 19.0f), 3.3f * k, t.Main);
            FillPill(p, P(5.0f, 12f), P(19.0f, 12f), 3.3f * k, t.Main);
        }

        static void DrawDuoMinus(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(5.0f, 12f), P(19.0f, 12f), 3.3f * k, t.Main);
        }

        static void DrawDuoSearch(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(15.2f, 15.2f), P(20.2f, 20.2f), 3.5f * k, t.Deep);
            FillCircle(p, P(10.4f, 10.4f), 7.3f * k, t.Main);
            FillCircle(p, P(10.4f, 10.4f), 4.5f * k, t.Soft);
            p.strokeColor = t.Light;
            p.lineWidth = 1.6f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(P(10.4f, 10.4f), 2.7f * k, 195f, 265f);
            p.Stroke();
        }

        static void DrawDuoMore(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillCircle(p, P(5.4f, 12f), 2.35f * k, t.Main);
            FillCircle(p, P(12.0f, 12f), 2.35f * k, t.Main);
            FillCircle(p, P(18.6f, 12f), 2.35f * k, t.Main);
        }

        static void DrawDuoPencil(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ยางลบมุมมนบนขวา
            FillPlumpPoly(p, new[] { P(14.8f, 4.0f), P(17.6f, 3.2f), P(20.8f, 6.4f), P(20.0f, 9.2f), P(16.0f, 13.2f), P(10.8f, 8.0f) }, 1.6f * k, t.Light, 0.36f);
            // ตัวดินสอสีหลัก
            FillPlumpPoly(p, new[] { P(5.4f, 14.0f), P(14.4f, 5.0f), P(19.0f, 9.6f), P(10.0f, 18.6f) }, 1.0f * k, t.Main, 0.25f);
            // โคนไม้และปลายไส้ดินสอ
            FillPlumpPoly(p, new[] { P(5.4f, 14.0f), P(10.0f, 18.6f), P(3.6f, 20.4f) }, 0.9f * k, t.Soft, 0.30f);
            FillCircle(p, P(4.4f, 19.6f), 1.3f * k, t.Deep);
            FillPill(p, P(9.4f, 12.6f), P(13.8f, 8.2f), 1.4f * k, t.Light);
        }

        static void DrawDuoSliders(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(3.6f, 7.8f), P(20.4f, 7.8f), 2.8f * k, t.Light);
            FillCircle(p, P(8.8f, 7.8f), 3.2f * k, t.Main);
            FillCircle(p, P(8.8f, 7.8f), 1.35f * k, t.Soft);

            FillPill(p, P(3.6f, 16.2f), P(20.4f, 16.2f), 2.8f * k, t.Light);
            FillCircle(p, P(15.2f, 16.2f), 3.2f * k, t.Main);
            FillCircle(p, P(15.2f, 16.2f), 1.35f * k, t.Soft);
        }

        static void DrawDuoCalendar(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 2.4f, 5.2f, 21.6f, 21.4f, 3.4f, t.Light);
            // หัวปฏิทินสีหลักโค้งด้านบน
            FillRoundRect(p, P, 2.4f, 5.2f, 21.6f, 10.8f, 3.2f, t.Main);
            FillRoundRect(p, P, 2.4f, 8.2f, 21.6f, 11.2f, 0.6f, t.Main);
            // ห่วงคล้องสองข้าง
            FillPill(p, P(8.0f, 3.0f), P(8.0f, 6.6f), 2.5f * k, t.Deep);
            FillPill(p, P(16.0f, 3.0f), P(16.0f, 6.6f), 2.5f * k, t.Deep);
            // ช่องวันที่แบบเม็ดกลมมน
            foreach (float x in new[] { 7.4f, 12.0f, 16.6f })
            {
                FillCircle(p, P(x, 14.4f), 1.35f * k, t.Soft);
                FillCircle(p, P(x, 18.2f), 1.35f * k, x < 15f ? t.Main : t.Soft);
            }
        }

        static void DrawDuoLock(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.strokeColor = t.Light;
            p.lineWidth = 2.8f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(7.8f, 11.4f));
            p.LineTo(P(7.8f, 7.6f));
            p.BezierCurveTo(P(7.8f, 2.6f), P(16.2f, 2.6f), P(16.2f, 7.6f));
            p.LineTo(P(16.2f, 11.4f));
            p.Stroke();
            FillRoundRect(p, P, 4.0f, 10.2f, 20.0f, 21.4f, 3.4f, t.Main);
            FillCircle(p, P(12.0f, 14.6f), 1.85f * k, t.Soft);
            FillPill(p, P(12.0f, 15.6f), P(12.0f, 18.2f), 1.9f * k, t.Soft);
        }

        static void DrawDuoChat(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // หางกล่องคำพูดมน ๆ
            FillPlumpPoly(p, new[] { P(4.8f, 14.4f), P(9.8f, 17.2f), P(3.0f, 20.8f) }, 1.2f * k, t.Main, 0.35f);
            // ตัวกล่องคำพูดกลมอวบ
            FillEllipse(p, P(12.2f, 11.4f), 9.4f * k, 7.8f * k, t.Main);
            // จุดข้อความ 3 จุด
            FillCircle(p, P(8.2f, 11.4f), 1.45f * k, t.Soft);
            FillCircle(p, P(12.2f, 11.4f), 1.45f * k, t.Soft);
            FillCircle(p, P(16.2f, 11.4f), 1.45f * k, t.Soft);
        }

        static void DrawDuoMoon(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(20.0f, 14.4f));
            p.BezierCurveTo(P(20.6f, 15.0f), P(20.4f, 16.0f), P(19.6f, 16.8f));
            p.BezierCurveTo(P(17.4f, 19.6f), P(13.8f, 21.4f), P(10.0f, 20.8f));
            p.BezierCurveTo(P(5.2f, 20.1f), P(2.2f, 15.6f), P(2.9f, 10.8f));
            p.BezierCurveTo(P(3.5f, 6.8f), P(6.4f, 3.8f), P(10.0f, 3.2f));
            p.BezierCurveTo(P(11.1f, 3.0f), P(11.8f, 4.0f), P(11.2f, 5.0f));
            p.BezierCurveTo(P(9.2f, 8.6f), P(10.6f, 13.0f), P(14.4f, 14.4f));
            p.BezierCurveTo(P(16.2f, 15.0f), P(18.0f, 14.6f), P(19.2f, 14.1f));
            p.BezierCurveTo(P(19.6f, 13.9f), P(19.8f, 14.1f), P(20.0f, 14.4f));
            p.ClosePath();
            p.Fill();
            // ดาวเล็กคู่จันทร์เสี้ยว
            FillPlumpPoly(p, new[] { P(17.8f, 4.4f), P(18.7f, 6.3f), P(20.6f, 7.2f), P(18.7f, 8.1f), P(17.8f, 10.0f), P(16.9f, 8.1f), P(15.0f, 7.2f), P(16.9f, 6.3f) }, 0.6f * k, t.Light, 0.35f);
        }

        static void DrawDuoMegaphone(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(7.6f, 13.6f), P(9.2f, 19.4f), 2.8f * k, t.Deep);
            FillPlumpPoly(p, new[] { P(3.0f, 9.2f), P(7.4f, 9.2f), P(14.8f, 4.6f), P(14.8f, 19.4f), P(7.4f, 14.8f), P(3.0f, 14.8f) }, 1.6f * k, t.Main, 0.36f);
            FillPill(p, P(14.8f, 6.0f), P(14.8f, 18.0f), 2.2f * k, t.Light);
            p.strokeColor = t.Light;
            p.lineWidth = 2.2f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath(); p.Arc(P(15.2f, 12.0f), 4.6f * k, -42f, 42f); p.Stroke();
        }

        static void DrawDuoDoorOut(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 3.2f, 2.8f, 14.6f, 21.2f, 2.8f, t.Light);
            FillRoundRect(p, P, 5.8f, 5.4f, 12.2f, 18.6f, 1.5f, t.Soft);
            FillPill(p, P(9.2f, 12.0f), P(16.8f, 12.0f), 2.9f * k, t.Main);
            FillPlumpPoly(p, new[] { P(15.0f, 7.4f), P(21.4f, 12.0f), P(15.0f, 16.6f) }, 1.2f * k, t.Main, 0.34f);
        }

        static void DrawDuoSeat(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(7.0f, 14.2f), P(7.0f, 20.6f), 2.5f * k, t.Deep);
            FillPill(p, P(17.0f, 14.2f), P(17.0f, 20.6f), 2.5f * k, t.Deep);
            FillRoundRect(p, P, 6.2f, 3.4f, 17.8f, 11.8f, 2.8f, t.Light);
            FillRoundRect(p, P, 4.2f, 10.8f, 19.8f, 15.4f, 2.2f, t.Main);
            FillPill(p, P(7.6f, 12.6f), P(12.2f, 12.6f), 1.3f * k, t.Soft);
        }

        static void DrawDuoGamepad(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(7.2f, 6.8f)); p.LineTo(P(16.8f, 6.8f));
            p.BezierCurveTo(P(20.2f, 6.8f), P(22.0f, 9.6f), P(21.8f, 13.4f));
            p.BezierCurveTo(P(21.6f, 17.4f), P(17.8f, 18.8f), P(15.4f, 16.4f));
            p.LineTo(P(14.4f, 15.2f)); p.LineTo(P(9.6f, 15.2f)); p.LineTo(P(8.6f, 16.4f));
            p.BezierCurveTo(P(6.2f, 18.8f), P(2.4f, 17.4f), P(2.2f, 13.4f));
            p.BezierCurveTo(P(2.0f, 9.6f), P(3.8f, 6.8f), P(7.2f, 6.8f));
            p.ClosePath();
            p.Fill();
            // ปุ่มทิศทางซ้าย
            FillPill(p, P(7.8f, 9.5f), P(7.8f, 13.1f), 1.85f * k, t.Soft);
            FillPill(p, P(6.0f, 11.3f), P(9.6f, 11.3f), 1.85f * k, t.Soft);
            // ปุ่มกดขวา
            FillCircle(p, P(15.2f, 10.4f), 1.35f * k, t.Soft);
            FillCircle(p, P(17.6f, 12.6f), 1.35f * k, t.Light);
        }

        static void DrawDuoGift(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // โบว์ด้านบน
            FillEllipse(p, P(9.0f, 6.4f), 2.8f * k, 1.8f * k, t.Deep);
            FillEllipse(p, P(15.0f, 6.4f), 2.8f * k, 1.8f * k, t.Deep);
            // ตัวกล่องและฝา
            FillRoundRect(p, P, 4.4f, 11.4f, 19.6f, 21.0f, 2.4f, t.Main);
            FillRoundRect(p, P, 3.0f, 7.6f, 21.0f, 12.2f, 2.0f, t.Light);
            // ริบบิ้นกลาง
            FillRoundRect(p, P, 10.6f, 7.6f, 13.4f, 21.0f, 0.8f, t.Soft);
        }

        static void DrawDuoCart(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPlumpPoly(p, new[] { P(6.2f, 6.8f), P(20.6f, 6.8f), P(18.6f, 15.2f), P(7.8f, 15.2f) }, 1.6f * k, t.Main, 0.34f);
            FillPill(p, P(9.4f, 10.8f), P(17.2f, 10.8f), 1.7f * k, t.Light);
            p.strokeColor = t.Deep;
            p.lineWidth = 2.4f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(3.0f, 4.2f)); p.LineTo(P(5.8f, 4.2f)); p.LineTo(P(7.8f, 15.2f)); p.LineTo(P(18.4f, 15.2f));
            p.Stroke();
            FillCircle(p, P(9.4f, 19.2f), 2.15f * k, t.Main);
            FillCircle(p, P(9.4f, 19.2f), 0.85f * k, t.Soft);
            FillCircle(p, P(17.0f, 19.2f), 2.15f * k, t.Main);
            FillCircle(p, P(17.0f, 19.2f), 0.85f * k, t.Soft);
        }

        // =====================================================================
        // Religions (17 icons — Duolingo Cozy Flat Solid)
        // =====================================================================

        static void DrawDuoDharma(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                FillPill(p, c + d * 2.2f * k, c + d * 9.8f * k, 1.9f * k, t.Light);
                FillCircle(p, c + d * 10.2f * k, 1.3f * k, t.Main);
            }
            p.strokeColor = t.Main;
            p.lineWidth = 2.7f * k;
            p.BeginPath(); p.Arc(c, 7.2f * k, 0f, 360f); p.ClosePath(); p.Stroke();
            FillCircle(p, c, 3.0f * k, t.Main);
            FillCircle(p, c, 1.3f * k, t.Soft);
        }

        static void DrawDuoCross(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 9.6f, 2.4f, 14.4f, 21.6f, 2.2f, t.Main);
            FillRoundRect(p, P, 5.2f, 6.6f, 18.8f, 11.4f, 2.2f, t.Main);
            FillPill(p, P(12.0f, 4.8f), P(12.0f, 8.6f), 1.4f * k, t.Light);
        }

        static void DrawDuoCrescentStar(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // จันทร์เสี้ยวอวบปลายมน
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(14.8f, 4.4f));
            p.BezierCurveTo(P(15.6f, 4.9f), P(15.2f, 6.0f), P(14.3f, 6.2f));
            p.BezierCurveTo(P(10.6f, 6.8f), P(8.6f, 9.4f), P(8.6f, 12.0f));
            p.BezierCurveTo(P(8.6f, 14.6f), P(10.6f, 17.2f), P(14.3f, 17.8f));
            p.BezierCurveTo(P(15.2f, 18.0f), P(15.6f, 19.1f), P(14.8f, 19.6f));
            p.BezierCurveTo(P(13.2f, 20.6f), P(11.2f, 21.0f), P(9.2f, 20.6f));
            p.BezierCurveTo(P(4.8f, 19.6f), P(2.2f, 16.0f), P(2.2f, 12.0f));
            p.BezierCurveTo(P(2.2f, 8.0f), P(4.8f, 4.4f), P(9.2f, 3.4f));
            p.BezierCurveTo(P(11.2f, 3.0f), P(13.2f, 3.4f), P(14.8f, 4.4f));
            p.ClosePath();
            p.Fill();
            // ดาว 5 แฉกอวบด้านขวา
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (-90f + i * 36f) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 4.2f : 2.1f;
                pts[i] = P(17.8f + Mathf.Cos(a) * r, 12.0f + Mathf.Sin(a) * r);
            }
            FillPlumpPoly(p, pts, 0.9f * k, t.Light, 0.40f);
        }

        static void DrawDuoKhanda(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.strokeColor = t.Light;
            p.lineWidth = 2.6f * k;
            p.BeginPath(); p.Arc(P(12f, 12.4f), 5.2f * k, 0f, 360f); p.ClosePath(); p.Stroke();
            // ดาบโค้งสองข้าง
            p.strokeColor = t.Main;
            p.lineWidth = 2.5f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(14.4f, 20.8f)); p.BezierCurveTo(P(6.6f, 19.4f), P(3.4f, 14.4f), P(5.0f, 7.0f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(9.6f, 20.8f)); p.BezierCurveTo(P(17.4f, 19.4f), P(20.6f, 14.4f), P(19.0f, 7.0f)); p.Stroke();
            // ดาบตรงกลางอวบมน
            FillPlumpPoly(p, new[] { P(12f, 2.2f), P(13.8f, 6.2f), P(13.4f, 17.8f), P(10.6f, 17.8f), P(10.2f, 6.2f) }, 0.9f * k, t.Main, 0.35f);
            FillPill(p, P(9.4f, 18.2f), P(14.6f, 18.2f), 2.0f * k, t.Deep);
        }

        static void DrawDuoOm(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.strokeColor = t.Main;
            p.lineWidth = 2.7f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(4.4f, 7.8f));
            p.BezierCurveTo(P(7.5f, 4.6f), P(12.2f, 6.6f), P(10.2f, 10.1f));
            p.BezierCurveTo(P(9.5f, 11.4f), P(8.5f, 12.0f), P(7.4f, 12.2f));
            p.BezierCurveTo(P(11.6f, 12.0f), P(12.8f, 15.6f), P(11.2f, 18.2f));
            p.BezierCurveTo(P(9.5f, 21.0f), P(5.5f, 20.8f), P(3.8f, 18.0f));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(10.5f, 12.4f));
            p.BezierCurveTo(P(13.8f, 9.8f), P(19.8f, 10.2f), P(19.8f, 14.8f));
            p.BezierCurveTo(P(19.8f, 18.2f), P(17.0f, 20.4f), P(14.5f, 19.4f));
            p.Stroke();
            p.strokeColor = t.Light;
            p.lineWidth = 2.4f * k;
            p.BeginPath();
            p.MoveTo(P(13.0f, 4.6f));
            p.BezierCurveTo(P(14.4f, 6.8f), P(17.8f, 6.8f), P(19.2f, 4.6f));
            p.Stroke();
            FillCircle(p, P(16.1f, 2.5f), 1.55f * k, t.Light);
        }

        static void DrawDuoBacon(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(2.8f, 9.0f));
            p.BezierCurveTo(P(6.5f, 5.2f), P(8.5f, 12.2f), P(12.0f, 8.6f));
            p.BezierCurveTo(P(15.5f, 5.0f), P(17.5f, 11.8f), P(21.2f, 8.2f));
            p.BezierCurveTo(P(22.0f, 8.8f), P(22.0f, 14.4f), P(21.2f, 15.2f));
            p.BezierCurveTo(P(17.5f, 19.0f), P(15.5f, 12.0f), P(12.0f, 15.6f));
            p.BezierCurveTo(P(8.5f, 19.2f), P(6.5f, 12.4f), P(2.8f, 16.0f));
            p.BezierCurveTo(P(2.0f, 15.2f), P(2.0f, 9.8f), P(2.8f, 9.0f));
            p.ClosePath();
            p.Fill();
            // ลายมันคลื่นสีทึบด้านใน
            p.strokeColor = t.Soft;
            p.lineWidth = 2.2f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(5.2f, 12.6f));
            p.BezierCurveTo(P(8.0f, 10.4f), P(9.6f, 14.2f), P(12.0f, 12.1f));
            p.BezierCurveTo(P(14.4f, 10.0f), P(16.0f, 13.8f), P(18.8f, 11.6f));
            p.Stroke();
        }

        static void DrawDuoNoReligion(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, t.Light);
            FillCircle(p, P(12f, 12f), 6.2f * k, t.Soft);
            p.strokeColor = t.Main;
            p.lineWidth = 2.8f * k;
            p.BeginPath(); p.Arc(P(12f, 12f), 8.2f * k, 0f, 360f); p.ClosePath(); p.Stroke();
            FillPill(p, P(6.4f, 17.6f), P(17.6f, 6.4f), 2.8f * k, t.Main);
        }

        static void DrawDuoPastafarian(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // เส้นพาสต้าด้านล่างอวบมน
            p.strokeColor = t.Light;
            p.lineWidth = 2.2f * k;
            p.lineCap = LineCap.Round;
            foreach (float nx in new[] { 5.4f, 9.8f, 14.2f, 18.6f })
            {
                p.BeginPath();
                p.MoveTo(P(nx, 14.6f));
                p.BezierCurveTo(P(nx - 1.5f, 16.8f), P(nx + 1.5f, 18.8f), P(nx, 20.8f));
                p.Stroke();
            }
            // ก้านตาและตัวพาสต้า
            FillPill(p, P(9.0f, 6.6f), P(10.6f, 11.0f), 2.1f * k, t.Main);
            FillPill(p, P(15.0f, 6.6f), P(13.4f, 11.0f), 2.1f * k, t.Main);
            FillRoundRect(p, P, 6.6f, 9.8f, 17.4f, 14.8f, 2.4f, t.Main);
            // ลูกชิ้นกลมสองข้าง
            FillCircle(p, P(6.4f, 12.6f), 3.0f * k, t.Deep);
            FillCircle(p, P(17.6f, 12.6f), 3.0f * k, t.Deep);
            // ตากลมโต
            FillCircle(p, P(8.4f, 5.2f), 2.6f * k, t.Main);
            FillCircle(p, P(8.4f, 5.2f), 1.4f * k, t.Soft);
            FillCircle(p, P(15.6f, 5.2f), 2.6f * k, t.Main);
            FillCircle(p, P(15.6f, 5.2f), 1.4f * k, t.Soft);
        }

        static void DrawDuoJedi(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ปีกโค้งสองข้างสีทึบ
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(10.4f, 18.4f));
            p.BezierCurveTo(P(3.6f, 15.8f), P(1.8f, 9.4f), P(6.6f, 4.6f));
            p.BezierCurveTo(P(7.8f, 4.2f), P(8.6f, 5.4f), P(7.8f, 6.6f));
            p.BezierCurveTo(P(6.2f, 9.6f), P(7.4f, 12.6f), P(10.4f, 14.2f));
            p.ClosePath();
            p.Fill();
            p.BeginPath();
            p.MoveTo(P(13.6f, 18.4f));
            p.BezierCurveTo(P(20.4f, 15.8f), P(22.2f, 9.4f), P(17.4f, 4.6f));
            p.BezierCurveTo(P(16.2f, 4.2f), P(15.4f, 5.4f), P(16.2f, 6.6f));
            p.BezierCurveTo(P(17.8f, 9.6f), P(16.6f, 12.6f), P(13.6f, 14.2f));
            p.ClosePath();
            p.Fill();
            // แกนดาบกลางอวบมน
            FillPlumpPoly(p, new[] { P(12f, 2.2f), P(14.2f, 11.4f), P(12f, 21.6f), P(9.8f, 11.4f) }, 1.0f * k, t.Main, 0.30f);
            FillCircle(p, P(12f, 11.6f), 1.25f * k, t.Soft);
        }

        static void DrawDuoDudeism(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            FillCircle(p, c, 9.6f * k, t.Main);
            // ซีกหยินหยางฝั่งขวาโทนสว่าง
            p.fillColor = t.Light;
            p.BeginPath();
            p.Arc(c, 9.6f * k, -90f, 90f, ArcDirection.Clockwise);
            p.Arc(P(12f, 16.8f), 4.8f * k, 90f, 270f, ArcDirection.Clockwise);
            p.Arc(P(12f, 7.2f), 4.8f * k, 90f, -90f, ArcDirection.CounterClockwise);
            p.ClosePath();
            p.Fill();
            // รูลูกโบว์ลิ่ง 3 รู + จุดสมดุลอีกฝั่ง
            FillCircle(p, P(7.4f, 8.2f), 1.25f * k, t.Soft);
            FillCircle(p, P(10.3f, 7.2f), 1.25f * k, t.Soft);
            FillCircle(p, P(9.0f, 10.6f), 1.25f * k, t.Soft);
            FillCircle(p, P(14.6f, 16.2f), 2.0f * k, t.Main);
        }

        static void DrawDuoKopimism(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPlumpPoly(p, new[] { P(12f, 2.6f), P(21.8f, 20.4f), P(2.2f, 20.4f) }, 2.2f * k, t.Main, 0.36f);
            FillPill(p, P(9.4f, 10.8f), P(9.4f, 17.4f), 2.2f * k, t.Soft);
            FillPill(p, P(14.6f, 10.8f), P(9.8f, 14.4f), 2.1f * k, t.Soft);
            FillPill(p, P(11.4f, 13.4f), P(14.8f, 17.4f), 2.1f * k, t.Soft);
        }

        static void DrawDuoCaodaism(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(12f, 2.2f), P(12f, 3.6f), 2.0f * k, t.Light);
            FillPill(p, P(7.2f, 3.6f), P(8.4f, 4.9f), 2.0f * k, t.Light);
            FillPill(p, P(16.8f, 3.6f), P(15.6f, 4.9f), 2.0f * k, t.Light);
            FillPlumpPoly(p, new[] { P(12f, 5.2f), P(21.4f, 20.6f), P(2.6f, 20.6f) }, 2.2f * k, t.Main, 0.36f);
            // ดวงตาศักดิ์สิทธิ์อวบมน
            p.fillColor = t.Soft;
            p.BeginPath();
            p.MoveTo(P(7.2f, 15.2f));
            p.BezierCurveTo(P(9.8f, 11.8f), P(14.2f, 11.8f), P(16.8f, 15.2f));
            p.BezierCurveTo(P(14.2f, 18.6f), P(9.8f, 18.6f), P(7.2f, 15.2f));
            p.ClosePath();
            p.Fill();
            FillCircle(p, P(12f, 15.2f), 2.0f * k, t.Deep);
        }

        static void DrawDuoBahai(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var pts = new Vector2[18];
            for (int i = 0; i < 18; i++)
            {
                float a = (-90f + i * 20f) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 10.2f : 5.8f;
                pts[i] = P(12f + Mathf.Cos(a) * r, 12f + Mathf.Sin(a) * r);
            }
            FillPlumpPoly(p, pts, 0.9f * k, t.Main, 0.38f);
            FillCircle(p, P(12f, 12f), 2.6f * k, t.Soft);
        }

        static void DrawDuoTenrikyo(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillCircle(p, P(12f, 12f), 9.8f * k, t.Main);
            for (int i = 0; i < 5; i++)
            {
                float a = (-90f + i * 72f) * Mathf.Deg2Rad;
                FillCircle(p, P(12f + Mathf.Cos(a) * 5.0f, 12f + Mathf.Sin(a) * 5.0f), 2.6f * k, t.Light);
            }
            FillCircle(p, P(12f, 12f), 2.1f * k, t.Soft);
        }

        static void DrawDuoRastafari(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // มงกุฎมนบนหัวสิงโต
            FillPlumpPoly(p, new[] { P(7.8f, 7.2f), P(7.8f, 2.8f), P(10.2f, 4.8f), P(12f, 2.2f), P(13.8f, 4.8f), P(16.2f, 2.8f), P(16.2f, 7.2f) }, 0.9f * k, t.Light, 0.34f);
            // แผงคอดอกไม้รอบหัว
            var mane = new Vector2[16];
            for (int i = 0; i < 16; i++)
            {
                float a = (-90f + i * 22.5f) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 8.4f : 6.8f;
                mane[i] = P(12f + Mathf.Cos(a) * r, 13.8f + Mathf.Sin(a) * r);
            }
            FillPlumpPoly(p, mane, 1.0f * k, t.Deep, 0.38f);
            FillCircle(p, P(12f, 13.8f), 5.6f * k, t.Main);
            FillCircle(p, P(9.7f, 12.6f), 1.15f * k, t.Soft);
            FillCircle(p, P(14.3f, 12.6f), 1.15f * k, t.Soft);
            FillPlumpPoly(p, new[] { P(10.4f, 14.5f), P(13.6f, 14.5f), P(12f, 16.5f) }, 0.7f * k, t.Soft, 0.36f);
        }

        static void DrawDuoZoroastrianism(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ปีกสองข้างและหางสีทึบ
            FillPlumpPoly(p, new[] { P(9.8f, 11.2f), P(2.0f, 9.0f), P(3.6f, 15.2f), P(9.8f, 14.0f) }, 1.2f * k, t.Light, 0.34f);
            FillPlumpPoly(p, new[] { P(14.2f, 11.2f), P(22.0f, 9.0f), P(20.4f, 15.2f), P(14.2f, 14.0f) }, 1.2f * k, t.Light, 0.34f);
            FillPlumpPoly(p, new[] { P(10.0f, 14.8f), P(8.4f, 20.6f), P(15.6f, 20.6f), P(14.0f, 14.8f) }, 1.1f * k, t.Light, 0.34f);
            // แกนกลาง ตัว และศีรษะ
            FillPill(p, P(12f, 6.2f), P(12f, 11.0f), 2.4f * k, t.Main);
            FillPill(p, P(12f, 9.0f), P(15.8f, 7.6f), 1.9f * k, t.Main);
            FillCircle(p, P(12f, 5.4f), 2.0f * k, t.Main);
            FillCircle(p, P(12f, 13.0f), 3.1f * k, t.Main);
            FillCircle(p, P(12f, 13.0f), 1.45f * k, t.Soft);
        }

        static void DrawDuoJainism(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ฝ่ามืออหิงสาอวบโค้งมน
            FillRoundRect(p, P, 7.0f, 11.4f, 17.8f, 21.0f, 4.2f, t.Main);
            FillPill(p, P(5.2f, 12.6f), P(8.0f, 15.4f), 2.8f * k, t.Main);
            FillPill(p, P(8.3f, 5.4f), P(8.3f, 12.6f), 2.3f * k, t.Main);
            FillPill(p, P(11.0f, 3.6f), P(11.0f, 12.4f), 2.3f * k, t.Main);
            FillPill(p, P(13.7f, 4.4f), P(13.7f, 12.6f), 2.3f * k, t.Main);
            FillPill(p, P(16.3f, 6.6f), P(16.3f, 13.4f), 2.2f * k, t.Main);
            // ธรรมจักรกลางฝ่ามือ
            FillCircle(p, P(12.4f, 15.8f), 2.9f * k, t.Soft);
            FillCircle(p, P(12.4f, 15.8f), 1.25f * k, t.Main);
        }

        // =====================================================================
        // Jobs & School Items (22 icons — Duolingo Cozy Flat Solid)
        // =====================================================================

        static void DrawDuoBriefcase(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.strokeColor = t.Deep;
            p.lineWidth = 2.4f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(P(8.4f, 7.6f)); p.LineTo(P(8.4f, 5.4f));
            p.BezierCurveTo(P(8.4f, 4.0f), P(9.4f, 3.6f), P(10.6f, 3.6f));
            p.LineTo(P(13.4f, 3.6f));
            p.BezierCurveTo(P(14.6f, 3.6f), P(15.6f, 4.0f), P(15.6f, 5.4f));
            p.LineTo(P(15.6f, 7.6f));
            p.Stroke();
            FillRoundRect(p, P, 2.4f, 7.2f, 21.6f, 20.6f, 3.2f, t.Main);
            FillRoundRect(p, P, 2.4f, 7.2f, 21.6f, 13.0f, 3.0f, t.Light);
            FillRoundRect(p, P, 10.0f, 11.4f, 14.0f, 14.8f, 1.3f, t.Soft);
        }

        static void DrawDuoStore(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 4.0f, 9.4f, 20.0f, 21.0f, 2.4f, t.Light);
            FillRoundRect(p, P, 9.6f, 14.2f, 14.4f, 21.0f, 1.8f, t.Soft);
            FillPlumpPoly(p, new[] { P(2.4f, 9.6f), P(4.6f, 3.6f), P(19.4f, 3.6f), P(21.6f, 9.6f) }, 1.6f * k, t.Main, 0.34f);
            FillPill(p, P(7.6f, 5.4f), P(6.8f, 8.2f), 1.6f * k, t.Soft);
            FillPill(p, P(12.0f, 5.4f), P(12.0f, 8.2f), 1.6f * k, t.Soft);
            FillPill(p, P(16.4f, 5.4f), P(17.2f, 8.2f), 1.6f * k, t.Soft);
        }

        static void DrawDuoMedicalCross(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 8.6f, 3.0f, 15.4f, 21.0f, 2.6f, t.Main);
            FillRoundRect(p, P, 3.0f, 8.6f, 21.0f, 15.4f, 2.6f, t.Main);
            FillPill(p, P(11.0f, 5.8f), P(11.0f, 9.0f), 1.5f * k, t.Light);
        }

        static void DrawDuoCode(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.strokeColor = t.Main;
            p.lineWidth = 3.0f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(8.2f, 7.0f)); p.LineTo(P(3.4f, 12.0f)); p.LineTo(P(8.2f, 17.0f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(15.8f, 7.0f)); p.LineTo(P(20.6f, 12.0f)); p.LineTo(P(15.8f, 17.0f)); p.Stroke();
            FillPill(p, P(13.6f, 5.2f), P(10.4f, 18.8f), 2.8f * k, t.Light);
        }

        static void DrawDuoCalculator(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 4.2f, 2.4f, 19.8f, 21.6f, 3.4f, t.Main);
            FillRoundRect(p, P, 6.8f, 5.0f, 17.2f, 9.2f, 1.5f, t.Soft);
            foreach (float y in new[] { 12.4f, 15.6f, 18.6f })
                foreach (float x in new[] { 8.0f, 12.0f, 16.0f })
                    FillCircle(p, P(x, y), 1.25f * k, (x > 14f && y > 17f) ? t.Soft : t.Light);
        }

        static void DrawDuoScale(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(12f, 4.2f), P(12f, 19.8f), 2.6f * k, t.Main);
            FillPill(p, P(7.6f, 20.0f), P(16.4f, 20.0f), 2.8f * k, t.Deep);
            FillPill(p, P(4.4f, 7.2f), P(19.6f, 7.2f), 2.5f * k, t.Deep);
            FillPlumpPoly(p, new[] { P(5.2f, 7.6f), P(2.2f, 14.6f), P(8.2f, 14.6f) }, 1.1f * k, t.Light, 0.34f);
            FillPlumpPoly(p, new[] { P(18.8f, 7.6f), P(15.8f, 14.6f), P(21.8f, 14.6f) }, 1.1f * k, t.Light, 0.34f);
            FillCircle(p, P(12f, 7.2f), 1.9f * k, t.Main);
        }

        static void DrawDuoWrench(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(5.4f, 18.6f), P(14.0f, 10.0f), 4.2f * k, t.Main);
            FillCircle(p, P(15.6f, 8.4f), 5.2f * k, t.Main);
            // ช่องปากประแจ
            FillPlumpPoly(p, new[] { P(14.8f, 6.0f), P(20.6f, 2.8f), P(21.8f, 7.6f), P(17.2f, 9.6f) }, 0.9f * k, t.Soft, 0.32f);
            FillCircle(p, P(5.6f, 18.4f), 1.1f * k, t.Soft);
            FillPill(p, P(8.4f, 15.6f), P(11.6f, 12.4f), 1.3f * k, t.Light);
        }

        static void DrawDuoSprout(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(12f, 20.6f), P(12f, 10.4f), 2.6f * k, t.Deep);
            // ใบซ้ายอวบมน
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(12f, 13.4f));
            p.BezierCurveTo(P(6.0f, 13.6f), P(3.4f, 9.6f), P(4.4f, 5.2f));
            p.BezierCurveTo(P(9.0f, 4.4f), P(12.2f, 7.8f), P(12f, 13.4f));
            p.ClosePath();
            p.Fill();
            // ใบขวาอวบโทนสว่าง
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(12f, 11.4f));
            p.BezierCurveTo(P(11.8f, 6.2f), P(15.0f, 3.2f), P(19.6f, 4.0f));
            p.BezierCurveTo(P(20.4f, 8.6f), P(17.4f, 11.6f), P(12f, 11.4f));
            p.ClosePath();
            p.Fill();
            FillPill(p, P(7.0f, 7.8f), P(9.6f, 10.4f), 1.3f * k, t.Soft);
        }

        static void DrawDuoFish(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // หางปลาโค้งมน
            FillPlumpPoly(p, new[] { P(15.6f, 12.0f), P(21.6f, 6.8f), P(21.6f, 17.2f) }, 1.5f * k, t.Light, 0.36f);
            // ตัวปลาอวบป้อม
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(2.4f, 12.0f));
            p.BezierCurveTo(P(5.8f, 5.6f), P(14.2f, 5.6f), P(17.6f, 12.0f));
            p.BezierCurveTo(P(14.2f, 18.4f), P(5.8f, 18.4f), P(2.4f, 12.0f));
            p.ClosePath();
            p.Fill();
            FillCircle(p, P(7.2f, 10.8f), 1.6f * k, t.Soft);
            FillCircle(p, P(7.0f, 10.8f), 0.7f * k, t.Deep);
            FillPill(p, P(10.8f, 9.6f), P(12.2f, 12.6f), 1.6f * k, t.Light);
        }

        static void DrawDuoCar(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // หลังคารถมน ๆ
            FillPlumpPoly(p, new[] { P(4.8f, 11.6f), P(7.2f, 5.6f), P(16.8f, 5.6f), P(19.2f, 11.6f) }, 1.8f * k, t.Light, 0.36f);
            FillRoundRect(p, P, 8.0f, 7.2f, 16.0f, 10.8f, 1.4f, t.Soft);
            // ตัวถังรถอวบ
            FillRoundRect(p, P, 2.2f, 10.6f, 21.8f, 17.8f, 3.0f, t.Main);
            // ไฟหน้าและล้อกลม
            FillCircle(p, P(4.6f, 13.6f), 1.15f * k, t.Soft);
            FillCircle(p, P(19.4f, 13.6f), 1.15f * k, t.Soft);
            FillCircle(p, P(7.0f, 17.8f), 2.8f * k, t.Deep);
            FillCircle(p, P(7.0f, 17.8f), 1.25f * k, t.Soft);
            FillCircle(p, P(17.0f, 17.8f), 2.8f * k, t.Deep);
            FillCircle(p, P(17.0f, 17.8f), 1.25f * k, t.Soft);
        }

        static void DrawDuoBike(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // โครงจักรยาน
            p.strokeColor = t.Light;
            p.lineWidth = 2.3f * k;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(5.8f, 16.4f)); p.LineTo(P(10.6f, 9.8f)); p.LineTo(P(15.6f, 9.8f)); p.LineTo(P(18.2f, 16.4f)); p.Stroke();
            FillPill(p, P(14.2f, 6.8f), P(17.4f, 6.8f), 2.3f * k, t.Deep);
            FillPill(p, P(15.6f, 9.8f), P(14.6f, 6.8f), 2.3f * k, t.Deep);
            // ล้อหน้า-หลังอวบมน
            p.strokeColor = t.Main;
            p.lineWidth = 2.6f * k;
            p.BeginPath(); p.Arc(P(5.8f, 16.4f), 3.6f * k, 0f, 360f); p.ClosePath(); p.Stroke();
            p.BeginPath(); p.Arc(P(18.2f, 16.4f), 3.6f * k, 0f, 360f); p.ClosePath(); p.Stroke();
            FillCircle(p, P(5.8f, 16.4f), 1.2f * k, t.Soft);
            FillCircle(p, P(18.2f, 16.4f), 1.2f * k, t.Soft);
        }

        static void DrawDuoUtensils(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ส้อมฝั่งซ้าย
            FillPill(p, P(7.2f, 10.6f), P(7.2f, 20.4f), 2.7f * k, t.Main);
            FillRoundRect(p, P, 4.2f, 7.6f, 10.2f, 12.2f, 2.2f, t.Main);
            FillPill(p, P(5.2f, 3.8f), P(5.2f, 8.6f), 1.7f * k, t.Main);
            FillPill(p, P(7.2f, 3.8f), P(7.2f, 8.6f), 1.7f * k, t.Main);
            FillPill(p, P(9.2f, 3.8f), P(9.2f, 8.6f), 1.7f * k, t.Main);
            // มีดฝั่งขวา
            FillPill(p, P(16.2f, 12.0f), P(16.2f, 20.4f), 2.7f * k, t.Light);
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(15.0f, 3.4f));
            p.BezierCurveTo(P(19.8f, 3.4f), P(20.4f, 10.2f), P(17.4f, 13.4f));
            p.LineTo(P(15.0f, 13.4f));
            p.ClosePath();
            p.Fill();
        }

        static void DrawDuoScissors(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(15.8f, 15.2f), P(7.4f, 4.2f), 2.8f * k, t.Light);
            FillPill(p, P(8.2f, 15.2f), P(16.6f, 4.2f), 2.8f * k, t.Main);
            FillCircle(p, P(12.0f, 10.4f), 1.2f * k, t.Soft);
            FillCircle(p, P(6.6f, 17.6f), 3.4f * k, t.Main);
            FillCircle(p, P(6.6f, 17.6f), 1.6f * k, t.Soft);
            FillCircle(p, P(17.4f, 17.6f), 3.4f * k, t.Main);
            FillCircle(p, P(17.4f, 17.6f), 1.6f * k, t.Soft);
        }

        static void DrawDuoPalette(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            p.fillColor = t.Main;
            p.BeginPath();
            p.MoveTo(P(12.0f, 3.0f));
            p.BezierCurveTo(P(17.8f, 3.0f), P(21.2f, 6.8f), P(21.2f, 11.0f));
            p.BezierCurveTo(P(21.2f, 13.8f), P(19.0f, 14.8f), P(16.6f, 14.8f));
            p.LineTo(P(15.2f, 14.8f));
            p.BezierCurveTo(P(13.6f, 14.8f), P(13.6f, 16.8f), P(14.6f, 18.2f));
            p.BezierCurveTo(P(15.4f, 19.4f), P(14.0f, 21.0f), P(11.8f, 21.0f));
            p.BezierCurveTo(P(6.4f, 21.0f), P(2.8f, 17.0f), P(2.8f, 12.0f));
            p.BezierCurveTo(P(2.8f, 7.0f), P(6.4f, 3.0f), P(12.0f, 3.0f));
            p.ClosePath();
            p.Fill();
            FillCircle(p, P(7.6f, 10.2f), 1.75f * k, t.Soft);
            FillCircle(p, P(11.4f, 7.2f), 1.75f * k, t.Light);
            FillCircle(p, P(16.0f, 8.6f), 1.75f * k, t.Soft);
            FillCircle(p, P(8.6f, 15.6f), 1.9f * k, t.Soft);
        }

        static void DrawDuoMusicNote(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillPill(p, P(9.4f, 17.2f), P(9.4f, 6.0f), 2.5f * k, t.Main);
            FillPill(p, P(18.8f, 15.2f), P(18.8f, 4.0f), 2.5f * k, t.Light);
            FillPlumpPoly(p, new[] { P(8.2f, 5.2f), P(20.0f, 3.0f), P(20.0f, 7.0f), P(8.2f, 9.2f) }, 1.1f * k, t.Main, 0.34f);
            FillEllipse(p, P(7.0f, 17.6f), 3.4f * k, 2.7f * k, t.Main);
            FillEllipse(p, P(16.4f, 15.6f), 3.4f * k, 2.7f * k, t.Light);
        }

        static void DrawDuoMic(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ขาตั้งและตัวยูรองไมค์
            p.strokeColor = t.Light;
            p.lineWidth = 2.5f * k;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(6.0f, 10.6f));
            p.BezierCurveTo(P(6.0f, 15.8f), P(8.8f, 17.4f), P(12.0f, 17.4f));
            p.BezierCurveTo(P(15.2f, 17.4f), P(18.0f, 15.8f), P(18.0f, 10.6f));
            p.Stroke();
            FillPill(p, P(12f, 17.4f), P(12f, 20.6f), 2.5f * k, t.Deep);
            FillPill(p, P(8.4f, 20.8f), P(15.6f, 20.8f), 2.6f * k, t.Deep);
            // หัวไมค์แคปซูลอวบ
            FillRoundRect(p, P, 8.2f, 2.4f, 15.8f, 13.8f, 3.8f, t.Main);
            FillPill(p, P(10.2f, 6.2f), P(13.8f, 6.2f), 1.4f * k, t.Soft);
            FillPill(p, P(10.2f, 9.4f), P(13.8f, 9.4f), 1.4f * k, t.Soft);
        }

        static void DrawDuoPlane(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ปีกเครื่องบินและหางโค้งมน
            FillPlumpPoly(p, new[] { P(12f, 8.2f), P(21.6f, 13.2f), P(21.6f, 16.0f), P(12f, 13.8f), P(2.4f, 16.0f), P(2.4f, 13.2f) }, 1.2f * k, t.Light, 0.34f);
            FillPlumpPoly(p, new[] { P(12f, 17.4f), P(16.8f, 20.0f), P(16.8f, 21.8f), P(12f, 20.4f), P(7.2f, 21.8f), P(7.2f, 20.0f) }, 0.9f * k, t.Light, 0.34f);
            // ลำตัวเครื่องบินอวบมน
            FillRoundRect(p, P, 9.8f, 2.4f, 14.2f, 20.6f, 2.2f, t.Main);
            FillCircle(p, P(12f, 6.6f), 1.15f * k, t.Soft);
        }

        static void DrawDuoFlask(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // ตัวขวดแก้วทรงกลมมน
            FillPlumpPoly(p, new[] { P(9.4f, 4.0f), P(14.6f, 4.0f), P(14.6f, 9.4f), P(20.4f, 19.6f), P(18.6f, 21.2f), P(5.4f, 21.2f), P(3.6f, 19.6f), P(9.4f, 9.4f) }, 1.8f * k, t.Light, 0.38f);
            // น้ำยาด้านในสีหลัก
            FillPlumpPoly(p, new[] { P(7.4f, 14.0f), P(16.6f, 14.0f), P(19.4f, 19.2f), P(18.0f, 20.4f), P(6.0f, 20.4f), P(4.6f, 19.2f) }, 1.3f * k, t.Main, 0.36f);
            // ปากขวดและฟองอากาศ
            FillPill(p, P(8.4f, 3.6f), P(15.6f, 3.6f), 2.5f * k, t.Deep);
            FillCircle(p, P(10.2f, 17.4f), 1.2f * k, t.Soft);
            FillCircle(p, P(13.8f, 16.4f), 0.95f * k, t.Soft);
        }

        static void DrawDuoHome(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 4.6f, 10.2f, 19.4f, 21.2f, 2.6f, t.Light);
            FillPlumpPoly(p, new[] { P(2.0f, 11.8f), P(12.0f, 3.0f), P(22.0f, 11.8f) }, 2.0f * k, t.Main, 0.36f);
            // ประตูโค้งด้านล่าง
            p.fillColor = t.Soft;
            p.BeginPath();
            p.MoveTo(P(9.4f, 21.2f)); p.LineTo(P(9.4f, 16.4f));
            p.BezierCurveTo(P(9.4f, 13.8f), P(14.6f, 13.8f), P(14.6f, 16.4f));
            p.LineTo(P(14.6f, 21.2f)); p.ClosePath(); p.Fill();
            FillCircle(p, P(12.0f, 9.0f), 1.25f * k, t.Soft);
        }

        static void DrawDuoGraduationCap(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            // หมวกส่วนล่างโค้งมน
            p.fillColor = t.Light;
            p.BeginPath();
            p.MoveTo(P(6.0f, 11.2f)); p.LineTo(P(6.0f, 16.4f));
            p.BezierCurveTo(P(8.2f, 19.4f), P(15.8f, 19.4f), P(18.0f, 16.4f));
            p.LineTo(P(18.0f, 11.2f)); p.ClosePath(); p.Fill();
            // พู่ห้อยขวา
            FillPill(p, P(19.8f, 10.4f), P(19.8f, 16.8f), 2.1f * k, t.Deep);
            FillCircle(p, P(19.8f, 17.6f), 1.55f * k, t.Deep);
            // แผ่นหมวกสี่เหลี่ยมข้าวหลามตัดมุมมน
            FillPlumpPoly(p, new[] { P(1.8f, 9.6f), P(12.0f, 4.4f), P(22.2f, 9.6f), P(12.0f, 14.8f) }, 1.6f * k, t.Main, 0.34f);
            FillCircle(p, P(12.0f, 9.6f), 1.3f * k, t.Soft);
        }

        static void DrawDuoClock(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            var c = P(12f, 12f);
            FillCircle(p, c, 9.8f * k, t.Main);
            FillCircle(p, c, 7.1f * k, t.Soft);
            FillPill(p, c, P(12f, 7.4f), 2.2f * k, t.Main);
            FillPill(p, c, P(15.6f, 13.8f), 2.2f * k, t.Light);
            FillCircle(p, c, 1.45f * k, t.Deep);
        }

        static void DrawDuoExamPaper(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)
        {
            FillRoundRect(p, P, 2.8f, 2.4f, 16.6f, 21.4f, 2.8f, t.Light);
            FillPill(p, P(6.0f, 7.2f), P(13.4f, 7.2f), 2.0f * k, t.Soft);
            FillPill(p, P(6.0f, 11.2f), P(12.0f, 11.2f), 2.0f * k, t.Soft);
            FillPill(p, P(6.0f, 15.2f), P(9.8f, 15.2f), 2.0f * k, t.Soft);
            // ดินสอทึบซ้อนมุมขวาล่าง
            FillPlumpPoly(p, new[] { P(13.4f, 16.4f), P(19.0f, 10.8f), P(22.0f, 13.8f), P(16.4f, 19.4f) }, 1.1f * k, t.Main, 0.32f);
            FillCircle(p, P(13.4f, 19.4f), 1.55f * k, t.Deep);
        }

        // =====================================================================
        // DuoEmojiIcon: Replaces ALL OS Emoji Glyphs with Duolingo Cozy Flat Solid Vectors
        // 100% Solid Color (no gradients, no wireframes, no QuadraticCurveTo)
        // Auto-adapts to crisp White/Ink solid on saturated badges, Multi-color on light cards
        // =====================================================================

        public static void AttachEmoji(Label lb, string rawEmoji)
        {
            lb.text = "";
            if (string.IsNullOrEmpty(rawEmoji)) return;
            string key = NormalizeEmoji(rawEmoji);
            int starCount = CountRepeatStars(key);

            void ApplySize()
            {
                float fs = lb.resolvedStyle.fontSize;
                if (fs <= 0f) fs = 18f;
                float boxH = fs * 1.16f;
                float boxW = starCount > 1 ? fs * 0.96f * starCount : boxH;
                lb.style.width = boxW;
                lb.style.minWidth = boxW;
                lb.style.height = boxH;
                lb.style.minHeight = boxH;
            }

            lb.RegisterCallback<CustomStyleResolvedEvent>(_ => { ApplySize(); lb.MarkDirtyRepaint(); });
            lb.RegisterCallback<AttachToPanelEvent>(_ => { ApplySize(); lb.MarkDirtyRepaint(); });
            lb.generateVisualContent += ctx => DrawEmoji(ctx, lb, key, starCount);
        }

        static string NormalizeEmoji(string s) => s.Replace("\uFE0F", "").Trim();

        static int CountRepeatStars(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int n = 0;
            foreach (char ch in s)
            {
                if (ch == '★' || ch == '☆' || ch == '⭐') n++;
                else return 0;
            }
            return n;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

        static bool IsColoredBadgeHost(VisualElement host, out DuoTone badgeTone)
        {
            var bg = host.parent != null ? host.parent.resolvedStyle.backgroundColor : Color.clear;
            if (bg.a > 0.55f)
            {
                float maxC = Mathf.Max(bg.r, Mathf.Max(bg.g, bg.b));
                float minC = Mathf.Min(bg.r, Mathf.Min(bg.g, bg.b));
                float sat = maxC - minC;
                float lum = 0.299f * bg.r + 0.587f * bg.g + 0.114f * bg.b;
                if (sat > 0.28f || lum < 0.65f)
                {
                    if (lum >= 0.62f)
                    {
                        // พื้นเหลืองสว่าง (เช่น ภาษาไทย / ป้ายเหลือง): ใช้สีน้ำเงินเข้มตัดชัด
                        badgeTone = MakeDuoTone(Hex("#1E293B"), false);
                    }
                    else
                    {
                        // พื้นสีสดเข้ม (น้ำเงิน เขียว ม่วง ฟ้า ส้ม แดง ชมพู): ใช้ไอคอนขาวทึบสไตล์ Duolingo
                        var cutout = new Color(bg.r * 0.52f, bg.g * 0.52f, bg.b * 0.52f, 1f);
                        badgeTone = new DuoTone(
                            Color.white,
                            new Color(1f, 1f, 1f, 0.72f),
                            cutout,
                            new Color(1f, 1f, 1f, 0.88f)
                        );
                    }
                    return true;
                }
            }
            badgeTone = default;
            return false;
        }

        static void DrawEmoji(MeshGenerationContext ctx, VisualElement host, string key, int starCount)
        {
            var rect = host.contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            // แถวดาวความยาก (เช่น ★★☆ / ⭐⭐⭐)
            if (starCount > 1)
            {
                float slot = rect.width / starCount;
                float kStar = Mathf.Min(slot, rect.height) / Grid;
                var gold = MakeDuoTone(Hex("#F59E0B"), false);
                var empty = MakeDuoTone(Hex("#CBD5E1"), false);
                for (int i = 0; i < starCount; i++)
                {
                    Vector2 oStar = new Vector2(rect.x + i * slot + (slot - Grid * kStar) * 0.5f, rect.y + (rect.height - Grid * kStar) * 0.5f);
                    Vector2 Ps(float x, float y) => oStar + new Vector2(x, y) * kStar;
                    DrawDuoStar(p, Ps, kStar, key[i] == '☆' ? empty : gold);
                }
                return;
            }

            float k = Mathf.Min(rect.width, rect.height) / Grid;
            Vector2 o = new Vector2(rect.x + (rect.width - Grid * k) * 0.5f, rect.y + (rect.height - Grid * k) * 0.5f);
            Vector2 P(float x, float y) => o + new Vector2(x, y) * k;

            bool badge = IsColoredBadgeHost(host, out DuoTone bt);
            DuoTone Tone(string hex) => badge ? bt : MakeDuoTone(Hex(hex), false);

            switch (key)
            {
                // --- วิชาเรียน 8 วิชา & การเรียน ---
                case "✍": case "🖊": DrawDuoPencil(p, P, k, Tone("#F59E0B")); break;
                case "🧮": DrawEmojiAbacus(p, P, k, badge, bt); break;
                case "🔬": DrawEmojiMicroscope(p, P, k, badge, bt); break;
                case "🌏": case "🌍": case "🌐": DrawEmojiEarth(p, P, k, badge, bt); break;
                case "🔤": DrawEmojiAbc(p, P, k, badge, bt); break;
                case "🛠": DrawDuoWrench(p, P, k, Tone("#475569")); break;
                case "🏀": DrawEmojiBasketball(p, P, k, badge, bt); break;
                case "🎨": DrawEmojiPaletteColor(p, P, k, badge, bt); break;
                case "📘": DrawDuoBook(p, P, k, Tone("#1CB0F6")); break;
                case "📖": DrawDuoBook(p, P, k, Tone("#00B86B")); break;
                case "📚": DrawDuoBook(p, P, k, Tone("#7C3AED")); break;
                case "📓": DrawDuoBook(p, P, k, Tone("#EA580C")); break;
                case "🗂": DrawDuoFolder(p, P, k, Tone("#F59E0B")); break;
                case "📝": case "📋": case "📄": DrawDuoExamPaper(p, P, k, Tone("#2563EB")); break;
                case "🎓": DrawDuoGraduationCap(p, P, k, Tone("#1E293B")); break;
                case "🏫": DrawDuoSchool(p, P, k, Tone("#0E7490")); break;
                case "🪑": DrawDuoSeat(p, P, k, Tone("#B45309")); break;
                case "🚪": DrawDuoDoorOut(p, P, k, Tone("#EA580C")); break;
                case "🔥": DrawEmojiFlame(p, P, k, badge, bt); break;
                case "💬": DrawDuoChat(p, P, k, Tone("#00B86B")); break;
                case "💭": DrawDuoChat(p, P, k, Tone("#38BDF8")); break;
                case "🎧": DrawEmojiHeadphones(p, P, k, badge, bt); break;

                // --- อีเวนท์ & สถานะ & เหรียญรางวัล ---
                case "⚔": DrawEmojiSwords(p, P, k, badge, bt); break;
                case "😪": case "😴": DrawEmojiSleepy(p, P, k, badge, bt); break;
                case "⚡": DrawDuoBolt(p, P, k, Tone("#F59E0B")); break;
                case "🩹": DrawEmojiBandage(p, P, k, badge, bt); break;
                case "✨": case "✦": DrawEmojiSparkles(p, P, k, badge, bt); break;
                case "⭐": case "★": DrawDuoStar(p, P, k, Tone("#F59E0B")); break;
                case "🥇": DrawEmojiMedal(p, P, k, badge, bt, "#F59E0B", "#EF4444"); break;
                case "🥈": DrawEmojiMedal(p, P, k, badge, bt, "#94A3B8", "#2563EB"); break;
                case "🥉": DrawEmojiMedal(p, P, k, badge, bt, "#D97706", "#059669"); break;
                case "🏅": case "🎖": DrawEmojiMedal(p, P, k, badge, bt, "#F59E0B", "#2563EB"); break;
                case "✅": DrawEmojiCheckBadge(p, P, k, badge, bt); break;
                case "❌": case "✕": DrawEmojiCrossBadge(p, P, k, badge, bt); break;
                case "🚫": DrawDuoNoReligion(p, P, k, Tone("#EF4444")); break;
                case "🔒": DrawDuoLock(p, P, k, Tone("#D97706")); break;
                case "⏱": case "⏳": DrawDuoClock(p, P, k, Tone("#2563EB")); break;
                case "🔄": case "♻": DrawEmojiRefresh(p, P, k, badge, bt); break;
                case "💡": DrawEmojiBulb(p, P, k, badge, bt); break;
                case "🔍": DrawDuoSearch(p, P, k, Tone("#0EA5E9")); break;

                // --- กิจกรรมชวนเพื่อน & ของขวัญ & ร้านค้า ---
                case "🤸": case "🏃": DrawEmojiActiveFigure(p, P, k, badge, bt, key == "🤸"); break;
                case "✌": DrawEmojiPeaceHand(p, P, k, badge, bt); break;
                case "🎲": DrawEmojiDiceColor(p, P, k, badge, bt); break;
                case "🃏": DrawEmojiCards(p, P, k, badge, bt); break;
                case "🐺": DrawEmojiWolf(p, P, k, badge, bt); break;
                case "💌": DrawEmojiLoveLetter(p, P, k, badge, bt); break;
                case "🏁": DrawEmojiChecker(p, P, k, badge, bt); break;
                case "♟": DrawEmojiChessPawn(p, P, k, badge, bt); break;
                case "🎭": DrawEmojiMasks(p, P, k, badge, bt); break;
                case "⚽": DrawEmojiSoccer(p, P, k, badge, bt); break;
                case "🏸": case "🏓": DrawEmojiRacket(p, P, k, badge, bt); break;
                case "✈": DrawDuoPlane(p, P, k, Tone("#0284C7")); break;
                case "🎵": DrawDuoMusicNote(p, P, k, Tone("#D946EF")); break;
                case "🎮": DrawDuoGamepad(p, P, k, Tone("#7C3AED")); break;
                case "🏆": DrawDuoTrophy(p, P, k, Tone("#F59E0B")); break;
                case "🎬": DrawEmojiClapper(p, P, k, badge, bt); break;
                case "🥤": DrawEmojiDrink(p, P, k, badge, bt, false); break;
                case "☕": DrawEmojiDrink(p, P, k, badge, bt, true); break;
                case "🛍": DrawEmojiBag(p, P, k, badge, bt, "#EC4899"); break;
                case "🎒": DrawEmojiBag(p, P, k, badge, bt, "#2563EB"); break;
                case "📦": DrawEmojiParcel(p, P, k, badge, bt); break;
                case "🎤": DrawDuoMic(p, P, k, Tone("#6366F1")); break;
                case "🍢": case "🧁": case "🎂": case "🍱": DrawEmojiTreat(p, P, k, badge, bt, key); break;
                case "🧩": DrawEmojiPuzzle(p, P, k, badge, bt); break;
                case "🎸": DrawEmojiGuitar(p, P, k, badge, bt); break;
                case "🏟": DrawEmojiStadium(p, P, k, badge, bt); break;
                case "🌳": DrawEmojiTree(p, P, k, badge, bt); break;
                case "🌱": case "🌿": DrawDuoSprout(p, P, k, Tone("#58CC02")); break;
                case "👟": DrawEmojiSneaker(p, P, k, badge, bt); break;
                case "🎁": DrawEmojiGiftColor(p, P, k, badge, bt); break;
                case "🛒": DrawDuoCart(p, P, k, Tone("#2563EB")); break;
                case "🏪": DrawDuoStore(p, P, k, Tone("#059669")); break;
                case "🪙": DrawDuoCoin(p, P, k, Tone("#F59E0B")); break;
                case "💸": DrawDuoCoin(p, P, k, Tone("#16A34A")); break;
                case "🏠": DrawDuoHome(p, P, k, Tone("#EA580C")); break;
                case "👑": DrawEmojiCrown(p, P, k, badge, bt); break;
                case "🎯": DrawEmojiTarget(p, P, k, badge, bt); break;
                case "🚂": DrawEmojiTrain(p, P, k, badge, bt); break;
                case "🪞": DrawEmojiMirror(p, P, k, badge, bt); break;
                case "🧹": DrawEmojiBroom(p, P, k, badge, bt); break;
                case "🎉": DrawEmojiParty(p, P, k, badge, bt); break;
                case "🕊": DrawEmojiDove(p, P, k, badge, bt); break;
                case "🛡": DrawDuoShield(p, P, k, Tone("#2563EB")); break;
                case "⚖": DrawDuoScale(p, P, k, Tone("#D97706")); break;
                case "📣": case "🗣": DrawDuoMegaphone(p, P, k, Tone("#EF4444")); break;
                case "🕸": DrawEmojiWeb(p, P, k, badge, bt); break;

                // --- ความสัมพันธ์ อารมณ์ ผู้คน & ธรรมชาติ ---
                case "💗": case "🫶": DrawDuoHeart(p, P, k, Tone("#F43F5E")); break;
                case "💔": DrawDuoHeartCrit(p, P, k, Tone("#E11D48")); break;
                case "👥": case "👪": case "🫂": DrawDuoUsers(p, P, k, Tone("#2563EB")); break;
                case "🤝": DrawDuoUsers(p, P, k, Tone("#00B86B")); break;
                case "👩‍🏫": DrawDuoUser(p, P, k, Tone("#0E7490")); break;
                case "🙋": DrawDuoUser(p, P, k, Tone("#F59E0B")); break;
                case "🙏": DrawEmojiPeaceHand(p, P, k, badge, bt); break;
                case "👀": DrawEmojiEyes(p, P, k, badge, bt); break;
                case "🌙": DrawDuoMoon(p, P, k, Tone("#F59E0B")); break;
                case "🌧": case "🌫": DrawEmojiCloud(p, P, k, badge, bt, key == "🌧"); break;
                case "🍂": DrawEmojiAutumnLeaf(p, P, k, badge, bt); break;
                case "🥀": DrawEmojiWiltedRose(p, P, k, badge, bt); break;

                // --- สีหน้าอารมณ์สไตล์ Duolingo ---
                case "😊": case "😄": case "😌": case "🙂": DrawEmojiFace(p, P, k, badge, bt, "#FFC800", 0); break;
                case "😜": DrawEmojiFace(p, P, k, badge, bt, "#FFC800", 1); break;
                case "🤓": DrawEmojiFace(p, P, k, badge, bt, "#FFC800", 2); break;
                case "🤭": case "😏": DrawEmojiFace(p, P, k, badge, bt, "#FFC800", 3); break;
                case "🤫": DrawEmojiFace(p, P, k, badge, bt, "#FFC800", 4); break;
                case "😐": case "😒": DrawEmojiFace(p, P, k, badge, bt, "#F59E0B", 5); break;
                case "😞": case "😢": DrawEmojiFace(p, P, k, badge, bt, "#60A5FA", 6); break;
                case "😰": DrawEmojiFace(p, P, k, badge, bt, "#60A5FA", 7); break;
                case "😤": case "😠": case "🤬": DrawEmojiFace(p, P, k, badge, bt, "#EF4444", 8); break;
                case "🙈": DrawEmojiMonkey(p, P, k, badge, bt); break;

                // --- ชุมนุมเฉพาะทาง 90 ชุมนุม ---
                case "🔭": DrawEmojiTelescope(p, P, k, badge, bt); break;
                case "🤖": DrawEmojiRobot(p, P, k, badge, bt); break;
                case "🚁": DrawEmojiDrone(p, P, k, badge, bt); break;
                case "💻": DrawEmojiLaptop(p, P, k, badge, bt); break;
                case "🧪": DrawDuoFlask(p, P, k, Tone("#10B981")); break;
                case "📊": DrawEmojiBarChart(p, P, k, badge, bt); break;
                case "📐": DrawEmojiTriangleRuler(p, P, k, badge, bt); break;
                case "📷": DrawEmojiCamera(p, P, k, badge, bt); break;
                case "🍳": DrawEmojiCooking(p, P, k, badge, bt); break;
                case "🌸": DrawEmojiBlossom(p, P, k, badge, bt); break;
                case "🧵": DrawDuoScissors(p, P, k, Tone("#EC4899")); break;
                case "🎺": DrawEmojiTrumpet(p, P, k, badge, bt); break;
                case "🥁": DrawEmojiDrum(p, P, k, badge, bt); break;
                case "🏐": DrawEmojiVolleyball(p, P, k, badge, bt); break;
                case "🥋": DrawEmojiMartial(p, P, k, badge, bt); break;
                case "🩺": DrawDuoMedicalCross(p, P, k, Tone("#EF4444")); break;
                case "🧭": DrawEmojiCompass(p, P, k, badge, bt); break;
                case "🗞": DrawEmojiNewspaper(p, P, k, badge, bt); break;
                case "📻": DrawEmojiRadio(p, P, k, badge, bt); break;
                case "🏮": DrawEmojiLantern(p, P, k, badge, bt); break;
                case "🚀": DrawEmojiRocket(p, P, k, badge, bt); break;
                case "🚩": DrawDuoFlag(p, P, k, Tone("#EF4444")); break;
                case "🏺": DrawEmojiPottery(p, P, k, badge, bt); break;
                case "🗼": DrawEmojiTower(p, P, k, badge, bt); break;

                default:
                    // Fallback ปลอดภัย: ดาววิบวับสไตล์ Duolingo ไม่มีวันขึ้นกล่องสี่เหลี่ยมว่าง
                    DrawEmojiSparkles(p, P, k, badge, bt);
                    break;
            }
        }

        // --- Bespoke Duolingo Solid Emoji Renderers ---

        static void DrawEmojiSwords(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color bladeA = badge ? bt.Main : Hex("#CBD5E1");
            Color bladeB = badge ? bt.Light : Hex("#94A3B8");
            Color guard = badge ? bt.Deep : Hex("#F59E0B");
            Color hilt = badge ? bt.Main : Hex("#4F46E5");
            // ดาบซ้ายไปขวา
            FillPlumpPoly(p, new[] { P(4.2f, 4.2f), P(7.6f, 4.2f), P(16.6f, 13.2f), P(13.2f, 16.6f), P(4.2f, 7.6f) }, 1.1f * k, bladeB, 0.34f);
            FillPill(p, P(15.2f, 15.2f), P(19.6f, 19.6f), 2.8f * k, hilt);
            FillPill(p, P(12.2f, 17.6f), P(17.6f, 12.2f), 2.4f * k, guard);
            // ดาบขวาไปซ้าย (ซ้อนบน)
            FillPlumpPoly(p, new[] { P(19.8f, 4.2f), P(19.8f, 7.6f), P(10.8f, 16.6f), P(7.4f, 13.2f), P(16.4f, 4.2f) }, 1.1f * k, bladeA, 0.34f);
            FillPill(p, P(8.8f, 15.2f), P(4.4f, 19.6f), 2.8f * k, hilt);
            FillPill(p, P(6.4f, 12.2f), P(11.8f, 17.6f), 2.4f * k, guard);
        }

        static void DrawEmojiSleepy(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color face = badge ? bt.Main : Hex("#FFC800");
            Color cheek = badge ? bt.Light : Hex("#FF9600");
            Color ink = badge ? bt.Soft : Hex("#422006");
            Color bubble = badge ? bt.Light : Hex("#38BDF8");
            FillCircle(p, P(11.5f, 12.5f), 9.0f * k, face);
            FillEllipse(p, P(6.4f, 13.6f), 1.6f * k, 1.0f * k, cheek);
            FillEllipse(p, P(16.4f, 13.6f), 1.6f * k, 1.0f * k, cheek);
            // ตาหลับโค้งมน
            p.strokeColor = ink; p.lineWidth = 1.9f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(6.6f, 11.0f)); p.BezierCurveTo(P(7.6f, 12.6f), P(9.4f, 12.6f), P(10.2f, 11.0f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(12.8f, 11.0f)); p.BezierCurveTo(P(13.6f, 12.6f), P(15.4f, 12.6f), P(16.4f, 11.0f)); p.Stroke();
            FillCircle(p, P(11.5f, 15.6f), 1.5f * k, ink);
            // ฟองง่วง / ตัว Z ด้านบนขวา
            FillCircle(p, P(18.0f, 15.8f), 2.8f * k, bubble);
            FillCircle(p, P(17.2f, 15.0f), 0.9f * k, badge ? bt.Main : Color.white);
            FillPill(p, P(17.0f, 4.2f), P(20.6f, 4.2f), 1.5f * k, bubble);
            FillPill(p, P(20.6f, 4.2f), P(17.0f, 7.6f), 1.5f * k, bubble);
            FillPill(p, P(17.0f, 7.6f), P(20.6f, 7.6f), 1.5f * k, bubble);
        }

        static void DrawEmojiFlame(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color outer = badge ? bt.Main : Hex("#FF7A00");
            Color inner = badge ? bt.Soft : Hex("#FFD400");
            p.fillColor = outer;
            p.BeginPath();
            p.MoveTo(P(12.2f, 2.2f));
            p.BezierCurveTo(P(16.8f, 5.8f), P(20.2f, 10.2f), P(19.8f, 14.8f));
            p.BezierCurveTo(P(19.4f, 19.2f), P(16.0f, 21.8f), P(12.0f, 21.8f));
            p.BezierCurveTo(P(7.6f, 21.8f), P(4.2f, 18.8f), P(4.4f, 14.2f));
            p.BezierCurveTo(P(4.6f, 10.6f), P(6.6f, 8.2f), P(8.0f, 6.8f));
            p.BezierCurveTo(P(8.2f, 9.2f), P(9.4f, 10.0f), P(10.0f, 9.2f));
            p.BezierCurveTo(P(9.8f, 6.2f), P(10.8f, 3.8f), P(12.2f, 2.2f));
            p.ClosePath(); p.Fill();
            p.fillColor = inner;
            p.BeginPath();
            p.MoveTo(P(12.2f, 10.8f));
            p.BezierCurveTo(P(14.8f, 12.8f), P(16.0f, 15.4f), P(15.4f, 17.6f));
            p.BezierCurveTo(P(14.8f, 19.8f), P(13.2f, 20.6f), P(11.8f, 20.6f));
            p.BezierCurveTo(P(9.8f, 20.6f), P(8.4f, 19.0f), P(8.6f, 16.6f));
            p.BezierCurveTo(P(8.8f, 14.2f), P(10.6f, 12.4f), P(12.2f, 10.8f));
            p.ClosePath(); p.Fill();
        }

        static void DrawEmojiAbacus(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 2.6f, 3.4f, 21.4f, 20.6f, 3.2f, badge ? bt.Main : Hex("#2563EB"));
            FillRoundRect(p, P, 4.8f, 5.6f, 19.2f, 18.4f, 1.8f, badge ? bt.Soft : Hex("#DBEAFE"));
            FillPill(p, P(5.2f, 8.8f), P(18.8f, 8.8f), 1.3f * k, badge ? bt.Light : Hex("#93C5FD"));
            FillPill(p, P(5.2f, 12.0f), P(18.8f, 12.0f), 1.3f * k, badge ? bt.Light : Hex("#93C5FD"));
            FillPill(p, P(5.2f, 15.2f), P(18.8f, 15.2f), 1.3f * k, badge ? bt.Light : Hex("#93C5FD"));
            Color b1 = badge ? bt.Main : Hex("#EF4444");
            Color b2 = badge ? bt.Main : Hex("#F59E0B");
            Color b3 = badge ? bt.Main : Hex("#10B981");
            FillCircle(p, P(8.2f, 8.8f), 1.7f * k, b1); FillCircle(p, P(12.0f, 8.8f), 1.7f * k, b1);
            FillCircle(p, P(12.0f, 12.0f), 1.7f * k, b2); FillCircle(p, P(15.8f, 12.0f), 1.7f * k, b2);
            FillCircle(p, P(8.2f, 15.2f), 1.7f * k, b3); FillCircle(p, P(15.8f, 15.2f), 1.7f * k, b3);
        }

        static void DrawEmojiMicroscope(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color body = badge ? bt.Main : Hex("#059669");
            Color accent = badge ? bt.Light : Hex("#34D399");
            Color baseC = badge ? bt.Deep : Hex("#064E3B");
            // ฐานและแขนโค้ง
            FillRoundRect(p, P, 4.4f, 18.2f, 19.6f, 21.4f, 1.6f, baseC);
            p.strokeColor = body; p.lineWidth = 3.0f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(14.8f, 18.6f)); p.BezierCurveTo(P(19.2f, 16.0f), P(19.2f, 9.6f), P(14.0f, 8.2f)); p.Stroke();
            // กระบอกเลนส์เอียง
            FillPill(p, P(12.2f, 4.0f), P(8.6f, 12.4f), 4.0f * k, body);
            FillPill(p, P(10.6f, 3.4f), P(14.0f, 4.8f), 2.2f * k, accent);
            FillPill(p, P(6.6f, 15.0f), P(12.8f, 15.0f), 2.1f * k, accent);
        }

        static void DrawEmojiEarth(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#1CB0F6"));
            Color land = badge ? bt.Soft : Hex("#58CC02");
            FillEllipse(p, P(8.4f, 8.8f), 3.6f * k, 2.4f * k, land);
            FillEllipse(p, P(15.4f, 13.8f), 3.4f * k, 2.8f * k, land);
            FillEllipse(p, P(10.2f, 16.6f), 2.4f * k, 1.6f * k, land);
        }

        static void DrawEmojiAbc(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 2.6f, 3.6f, 21.4f, 20.4f, 4.2f, badge ? bt.Main : Hex("#0E7490"));
            Color ink = badge ? bt.Soft : Color.white;
            // ตัว A โค้งมนเด่นกลางป้าย
            p.strokeColor = ink; p.lineWidth = 2.6f * k; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(7.6f, 16.6f)); p.LineTo(P(12.0f, 7.2f)); p.LineTo(P(16.4f, 16.6f)); p.Stroke();
            FillPill(p, P(9.4f, 13.6f), P(14.6f, 13.6f), 2.3f * k, ink);
        }

        static void DrawEmojiBasketball(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#F97316"));
            Color seam = badge ? bt.Soft : Hex("#7C2D12");
            p.strokeColor = seam; p.lineWidth = 1.75f * k; p.lineCap = LineCap.Round;
            Line(p, P(3.0f, 12f), P(21.0f, 12f));
            Line(p, P(12f, 3.0f), P(12f, 21.0f));
            p.BeginPath(); p.MoveTo(P(6.0f, 5.4f)); p.BezierCurveTo(P(10.0f, 9.2f), P(10.0f, 14.8f), P(6.0f, 18.6f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(18.0f, 5.4f)); p.BezierCurveTo(P(14.0f, 9.2f), P(14.0f, 14.8f), P(18.0f, 18.6f)); p.Stroke();
        }

        static void DrawEmojiSoccer(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#E2E8F0"));
            Color patch = badge ? bt.Soft : Hex("#1E293B");
            var pent = new Vector2[5];
            for (int i = 0; i < 5; i++)
            {
                float a = (-90f + i * 72f) * Mathf.Deg2Rad;
                pent[i] = P(12f + Mathf.Cos(a) * 4.2f, 12f + Mathf.Sin(a) * 4.2f);
            }
            FillPlumpPoly(p, pent, 0.8f * k, patch, 0.34f);
            for (int i = 0; i < 5; i++)
            {
                float a = (-90f + i * 72f) * Mathf.Deg2Rad;
                FillCircle(p, P(12f + Mathf.Cos(a) * 8.2f, 12f + Mathf.Sin(a) * 8.2f), 1.6f * k, patch);
            }
        }

        static void DrawEmojiPaletteColor(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            if (badge) { DrawDuoPalette(p, P, k, bt); return; }
            var wood = MakeDuoTone(Hex("#D97706"), false);
            DrawDuoPalette(p, P, k, wood);
            FillCircle(p, P(7.6f, 10.2f), 1.85f * k, Hex("#EF4444"));
            FillCircle(p, P(11.4f, 7.2f), 1.85f * k, Hex("#3B82F6"));
            FillCircle(p, P(16.0f, 8.6f), 1.85f * k, Hex("#22C55E"));
        }

        static void DrawEmojiMedal(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, string metalHex, string ribbonHex)
        {
            Color rib = badge ? bt.Light : Hex(ribbonHex);
            Color metal = badge ? bt.Main : Hex(metalHex);
            Color star = badge ? bt.Soft : Color.white;
            FillPlumpPoly(p, new[] { P(6.6f, 2.2f), P(11.4f, 2.2f), P(13.2f, 10.4f), P(9.2f, 10.4f) }, 0.9f * k, rib, 0.34f);
            FillPlumpPoly(p, new[] { P(12.6f, 2.2f), P(17.4f, 2.2f), P(14.8f, 10.4f), P(10.8f, 10.4f) }, 0.9f * k, rib, 0.34f);
            FillCircle(p, P(12.0f, 14.8f), 6.8f * k, metal);
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (-90f + i * 36f) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? 3.8f : 1.9f;
                pts[i] = P(12f + Mathf.Cos(a) * r, 15.0f + Mathf.Sin(a) * r);
            }
            FillPlumpPoly(p, pts, 0.7f * k, star, 0.38f);
        }

        static void DrawEmojiCheckBadge(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#58CC02"));
            p.strokeColor = badge ? bt.Soft : Color.white;
            p.lineWidth = 2.9f * k; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(7.2f, 12.4f)); p.LineTo(P(10.6f, 15.8f)); p.LineTo(P(16.8f, 8.6f)); p.Stroke();
        }

        static void DrawEmojiCrossBadge(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#EF4444"));
            Color ink = badge ? bt.Soft : Color.white;
            FillPill(p, P(8.2f, 8.2f), P(15.8f, 15.8f), 2.9f * k, ink);
            FillPill(p, P(15.8f, 8.2f), P(8.2f, 15.8f), 2.9f * k, ink);
        }

        static void DrawEmojiSparkles(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color c1 = badge ? bt.Main : Hex("#F59E0B");
            Color c2 = badge ? bt.Light : Hex("#FBBF24");
            void Star4(float cx, float cy, float r, Color col)
            {
                FillPlumpPoly(p, new[] {
                    P(cx, cy - r), P(cx + r * 0.32f, cy - r * 0.32f),
                    P(cx + r, cy), P(cx + r * 0.32f, cy + r * 0.32f),
                    P(cx, cy + r), P(cx - r * 0.32f, cy + r * 0.32f),
                    P(cx - r, cy), P(cx - r * 0.32f, cy - r * 0.32f)
                }, r * 0.25f * k, col, 0.36f);
            }
            Star4(10.6f, 12.6f, 7.6f, c1);
            Star4(18.2f, 6.4f, 4.2f, c2);
            Star4(18.8f, 17.4f, 3.0f, c2);
        }

        static void DrawEmojiBandage(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(6.6f, 17.4f), P(17.4f, 6.6f), 8.2f * k, badge ? bt.Main : Hex("#F59E0B"));
            FillRoundRect(p, P, 9.0f, 9.0f, 15.0f, 15.0f, 1.8f, badge ? bt.Soft : Hex("#FEF3C7"));
            Color dot = badge ? bt.Main : Hex("#D97706");
            FillCircle(p, P(10.8f, 10.8f), 0.7f * k, dot); FillCircle(p, P(13.2f, 10.8f), 0.7f * k, dot);
            FillCircle(p, P(10.8f, 13.2f), 0.7f * k, dot); FillCircle(p, P(13.2f, 13.2f), 0.7f * k, dot);
        }

        static void DrawEmojiHeadphones(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            p.strokeColor = badge ? bt.Main : Hex("#334155");
            p.lineWidth = 2.8f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.Arc(P(12f, 12.8f), 8.0f * k, 180f, 360f); p.Stroke();
            Color cup = badge ? bt.Light : Hex("#1CB0F6");
            FillRoundRect(p, P, 2.4f, 12.0f, 7.2f, 20.0f, 2.4f, cup);
            FillRoundRect(p, P, 16.8f, 12.0f, 21.6f, 20.0f, 2.4f, cup);
        }

        static void DrawEmojiRefresh(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color col = badge ? bt.Main : Hex("#0EA5E9");
            p.strokeColor = col; p.lineWidth = 2.8f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.Arc(P(12f, 12f), 7.4f * k, -60f, 110f); p.Stroke();
            p.BeginPath(); p.Arc(P(12f, 12f), 7.4f * k, 120f, 290f); p.Stroke();
            FillPlumpPoly(p, new[] { P(16.8f, 3.4f), P(20.6f, 7.8f), P(15.2f, 8.6f) }, 0.8f * k, col, 0.34f);
            FillPlumpPoly(p, new[] { P(7.2f, 20.6f), P(3.4f, 16.2f), P(8.8f, 15.4f) }, 0.8f * k, col, 0.34f);
        }

        static void DrawEmojiBulb(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 9.6f), 6.8f * k, badge ? bt.Main : Hex("#FFC800"));
            FillRoundRect(p, P, 8.6f, 14.4f, 15.4f, 18.6f, 1.8f, badge ? bt.Light : Hex("#94A3B8"));
            FillPill(p, P(9.8f, 20.4f), P(14.2f, 20.4f), 2.4f * k, badge ? bt.Deep : Hex("#475569"));
            FillPill(p, P(9.4f, 8.2f), P(10.6f, 6.2f), 1.6f * k, badge ? bt.Soft : Color.white);
        }

        static void DrawEmojiActiveFigure(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, bool jump)
        {
            Color body = badge ? bt.Main : Hex("#0EA5E9");
            Color acc = badge ? bt.Light : Hex("#FF9600");
            if (jump)
            {
                p.strokeColor = acc; p.lineWidth = 2.0f * k; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(P(3.0f, 16.0f)); p.BezierCurveTo(P(7.5f, 22.0f), P(16.5f, 22.0f), P(21.0f, 16.0f)); p.Stroke();
            }
            FillCircle(p, P(12.0f, 5.2f), 2.8f * k, acc);
            FillPill(p, P(12.0f, 9.2f), P(11.4f, 14.4f), 3.2f * k, body);
            FillPill(p, P(5.6f, 8.6f), P(18.4f, 7.6f), 2.2f * k, body);
            FillPill(p, P(11.4f, 14.4f), P(7.4f, 19.2f), 2.3f * k, body);
            FillPill(p, P(11.4f, 14.4f), P(16.4f, 18.4f), 2.3f * k, body);
        }

        static void DrawEmojiPeaceHand(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color hand = badge ? bt.Main : Hex("#FFC800");
            Color shade = badge ? bt.Light : Hex("#F59E0B");
            FillPill(p, P(9.6f, 11.4f), P(7.4f, 3.8f), 3.1f * k, hand);
            FillPill(p, P(13.8f, 11.4f), P(16.4f, 3.8f), 3.1f * k, hand);
            FillRoundRect(p, P, 6.6f, 10.6f, 17.6f, 21.0f, 4.6f, hand);
            FillPill(p, P(7.8f, 14.2f), P(13.4f, 14.2f), 2.4f * k, shade);
        }

        static void DrawEmojiDiceColor(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            if (badge) { DrawDuoDice(p, P, k, bt); return; }
            FillRoundRect(p, P, 2.8f, 2.8f, 21.2f, 21.2f, 4.6f, Hex("#E2E8F0"));
            FillRoundRect(p, P, 4.2f, 4.2f, 19.8f, 19.8f, 3.4f, Color.white);
            FillCircle(p, P(8.2f, 8.2f), 1.65f * k, Hex("#1E293B"));
            FillCircle(p, P(15.8f, 8.2f), 1.65f * k, Hex("#1E293B"));
            FillCircle(p, P(12.0f, 12.0f), 1.85f * k, Hex("#EF4444"));
            FillCircle(p, P(8.2f, 15.8f), 1.65f * k, Hex("#1E293B"));
            FillCircle(p, P(15.8f, 15.8f), 1.65f * k, Hex("#1E293B"));
        }

        static void DrawEmojiCards(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.2f, 2.6f, 15.4f, 18.6f, 2.8f, badge ? bt.Light : Hex("#EF4444"));
            FillRoundRect(p, P, 8.6f, 5.2f, 20.8f, 21.4f, 2.8f, badge ? bt.Main : Hex("#1CB0F6"));
            FillRoundRect(p, P, 10.4f, 7.0f, 19.0f, 19.6f, 1.8f, badge ? bt.Soft : Color.white);
            FillPlumpPoly(p, new[] { P(14.7f, 10.0f), P(17.4f, 13.3f), P(14.7f, 16.6f), P(12.0f, 13.3f) }, 0.7f * k, badge ? bt.Main : Hex("#EF4444"), 0.34f);
        }

        static void DrawEmojiWolf(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color fur = badge ? bt.Main : Hex("#64748B");
            Color cheek = badge ? bt.Light : Hex("#CBD5E1");
            Color ink = badge ? bt.Soft : Hex("#0F172A");
            FillPlumpPoly(p, new[] { P(4.0f, 10.6f), P(5.2f, 2.8f), P(10.6f, 7.2f) }, 1.2f * k, fur, 0.34f);
            FillPlumpPoly(p, new[] { P(20.0f, 10.6f), P(18.8f, 2.8f), P(13.4f, 7.2f) }, 1.2f * k, fur, 0.34f);
            FillEllipse(p, P(12.0f, 13.0f), 8.2f * k, 7.4f * k, fur);
            FillEllipse(p, P(12.0f, 15.6f), 5.4f * k, 4.4f * k, cheek);
            FillCircle(p, P(8.6f, 11.4f), 1.4f * k, ink);
            FillCircle(p, P(15.4f, 11.4f), 1.4f * k, ink);
            FillPlumpPoly(p, new[] { P(10.2f, 14.8f), P(13.8f, 14.8f), P(12.0f, 17.2f) }, 0.7f * k, ink, 0.36f);
        }

        static void DrawEmojiLoveLetter(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 2.4f, 4.8f, 21.6f, 19.2f, 3.2f, badge ? bt.Main : Hex("#FDE68A"));
            p.strokeColor = badge ? bt.Soft : Hex("#F59E0B");
            p.lineWidth = 1.9f * k; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(4.2f, 6.8f)); p.LineTo(P(12.0f, 12.8f)); p.LineTo(P(19.8f, 6.8f)); p.Stroke();
            // หัวใจสีแดงสดตรงกลางซอง
            Color heart = badge ? bt.Soft : Hex("#EF4444");
            p.fillColor = heart;
            p.BeginPath();
            p.MoveTo(P(12.0f, 16.4f));
            p.BezierCurveTo(P(9.0f, 14.4f), P(8.2f, 12.6f), P(8.2f, 11.4f));
            p.BezierCurveTo(P(8.2f, 9.8f), P(10.6f, 9.4f), P(12.0f, 11.0f));
            p.BezierCurveTo(P(13.4f, 9.4f), P(15.8f, 9.8f), P(15.8f, 11.4f));
            p.BezierCurveTo(P(15.8f, 12.6f), P(15.0f, 14.4f), P(12.0f, 16.4f));
            p.ClosePath(); p.Fill();
        }

        static void DrawEmojiChecker(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.0f, 3.0f, 21.0f, 21.0f, 3.6f, badge ? bt.Light : Hex("#E2E8F0"));
            Color dark = badge ? bt.Main : Hex("#1E293B");
            float s = 5.0f;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    if ((r + c) % 2 == 0)
                        FillRoundRect(p, P, 4.5f + c * s, 4.5f + r * s, 4.5f + (c + 1) * s, 4.5f + (r + 1) * s, 1.0f, dark);
        }

        static void DrawEmojiChessPawn(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color col = badge ? bt.Main : Hex("#6366F1");
            Color acc = badge ? bt.Light : Hex("#A5B4FC");
            FillCircle(p, P(12.0f, 6.2f), 3.8f * k, col);
            FillPill(p, P(8.4f, 10.6f), P(15.6f, 10.6f), 2.4f * k, acc);
            FillPlumpPoly(p, new[] { P(9.4f, 11.2f), P(14.6f, 11.2f), P(17.4f, 18.6f), P(6.6f, 18.6f) }, 1.4f * k, col, 0.34f);
            FillRoundRect(p, P, 5.4f, 18.0f, 18.6f, 21.4f, 1.7f, col);
        }

        static void DrawEmojiMasks(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.0f, 3.4f, 14.6f, 16.4f, 4.8f, badge ? bt.Light : Hex("#F59E0B"));
            FillRoundRect(p, P, 9.4f, 7.6f, 21.0f, 20.6f, 4.8f, badge ? bt.Main : Hex("#8B5CF6"));
            Color ink = badge ? bt.Soft : Color.white;
            FillCircle(p, P(13.2f, 12.6f), 1.15f * k, ink);
            FillCircle(p, P(17.2f, 12.6f), 1.15f * k, ink);
            p.strokeColor = ink; p.lineWidth = 1.8f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(12.8f, 15.6f)); p.BezierCurveTo(P(14.2f, 17.6f), P(16.2f, 17.6f), P(17.6f, 15.6f)); p.Stroke();
        }

        static void DrawEmojiRacket(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(5.0f, 19.0f), P(10.6f, 13.4f), 3.0f * k, badge ? bt.Deep : Hex("#B45309"));
            FillCircle(p, P(14.0f, 9.8f), 6.2f * k, badge ? bt.Main : Hex("#EF4444"));
            FillCircle(p, P(6.4f, 7.2f), 2.4f * k, badge ? bt.Light : Hex("#FFC800"));
        }

        static void DrawEmojiClapper(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.0f, 8.4f, 21.0f, 20.6f, 2.8f, badge ? bt.Main : Hex("#1E293B"));
            FillRoundRect(p, P, 3.0f, 4.0f, 21.0f, 9.2f, 2.0f, badge ? bt.Light : Hex("#475569"));
            Color stripe = badge ? bt.Soft : Color.white;
            FillPill(p, P(7.2f, 5.2f), P(9.4f, 8.0f), 2.0f * k, stripe);
            FillPill(p, P(12.6f, 5.2f), P(14.8f, 8.0f), 2.0f * k, stripe);
            FillPlumpPoly(p, new[] { P(10.2f, 11.8f), P(15.6f, 14.6f), P(10.2f, 17.4f) }, 0.8f * k, stripe, 0.34f);
        }

        static void DrawEmojiDrink(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, bool mug)
        {
            if (mug)
            {
                p.strokeColor = badge ? bt.Light : Hex("#B45309"); p.lineWidth = 2.4f * k;
                p.BeginPath(); p.Arc(P(17.6f, 13.8f), 2.8f * k, -90f, 90f); p.Stroke();
                FillRoundRect(p, P, 4.4f, 9.0f, 17.4f, 20.6f, 3.0f, badge ? bt.Main : Hex("#92400E"));
                FillPill(p, P(9.0f, 5.8f), P(9.0f, 4.0f), 1.6f * k, badge ? bt.Light : Hex("#CBD5E1"));
                FillPill(p, P(13.0f, 5.8f), P(13.0f, 4.0f), 1.6f * k, badge ? bt.Light : Hex("#CBD5E1"));
            }
            else
            {
                FillPill(p, P(12.0f, 7.0f), P(15.4f, 2.8f), 2.2f * k, badge ? bt.Light : Hex("#EF4444"));
                FillPlumpPoly(p, new[] { P(5.8f, 8.0f), P(18.2f, 8.0f), P(16.4f, 20.8f), P(7.6f, 20.8f) }, 1.6f * k, badge ? bt.Main : Hex("#F59E0B"), 0.34f);
                FillRoundRect(p, P, 4.6f, 6.2f, 19.4f, 9.4f, 1.6f, badge ? bt.Light : Hex("#FEF3C7"));
            }
        }

        static void DrawEmojiBag(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, string hex)
        {
            p.strokeColor = badge ? bt.Light : Hex("#475569"); p.lineWidth = 2.4f * k;
            p.BeginPath(); p.Arc(P(12f, 8.6f), 3.6f * k, 180f, 360f); p.Stroke();
            FillRoundRect(p, P, 4.2f, 8.0f, 19.8f, 21.0f, 3.4f, badge ? bt.Main : Hex(hex));
            FillPill(p, P(8.6f, 12.6f), P(15.4f, 12.6f), 2.0f * k, badge ? bt.Soft : Color.white);
        }

        static void DrawEmojiParcel(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.0f, 4.0f, 21.0f, 20.4f, 3.2f, badge ? bt.Main : Hex("#D97706"));
            FillRoundRect(p, P, 9.8f, 4.0f, 14.2f, 11.4f, 1.0f, badge ? bt.Soft : Hex("#FEF3C7"));
            FillPill(p, P(3.6f, 9.8f), P(20.4f, 9.8f), 1.6f * k, badge ? bt.Light : Hex("#92400E"));
        }

        static void DrawEmojiTreat(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, string key)
        {
            if (key == "🍱")
            {
                FillRoundRect(p, P, 2.6f, 5.0f, 21.4f, 19.4f, 3.2f, badge ? bt.Main : Hex("#1E293B"));
                FillRoundRect(p, P, 4.6f, 7.0f, 11.2f, 17.4f, 1.6f, badge ? bt.Soft : Color.white);
                FillCircle(p, P(7.9f, 12.2f), 1.6f * k, badge ? bt.Main : Hex("#EF4444"));
                FillRoundRect(p, P, 12.8f, 7.0f, 19.4f, 11.6f, 1.4f, badge ? bt.Light : Hex("#F59E0B"));
                FillRoundRect(p, P, 12.8f, 13.0f, 19.4f, 17.4f, 1.4f, badge ? bt.Light : Hex("#22C55E"));
                return;
            }
            // คัพเค้ก / เค้กวันเกิด / ขนมเสียบไม้
            FillPlumpPoly(p, new[] { P(5.8f, 12.2f), P(18.2f, 12.2f), P(16.2f, 20.8f), P(7.8f, 20.8f) }, 1.4f * k, badge ? bt.Light : Hex("#F59E0B"), 0.34f);
            FillEllipse(p, P(12.0f, 10.6f), 7.4f * k, 4.4f * k, badge ? bt.Main : Hex("#EC4899"));
            FillCircle(p, P(12.0f, 5.2f), 2.2f * k, badge ? bt.Soft : Hex("#EF4444"));
        }

        static void DrawEmojiPuzzle(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color col = badge ? bt.Main : Hex("#58CC02");
            FillRoundRect(p, P, 4.4f, 6.4f, 17.6f, 19.6f, 2.8f, col);
            FillCircle(p, P(11.0f, 5.6f), 2.8f * k, col);
            FillCircle(p, P(18.4f, 13.0f), 2.8f * k, col);
            FillCircle(p, P(11.0f, 13.0f), 1.6f * k, badge ? bt.Soft : Hex("#BBF7D0"));
        }

        static void DrawEmojiGuitar(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(12.0f, 12.0f), P(19.6f, 4.4f), 2.8f * k, badge ? bt.Deep : Hex("#78350F"));
            FillCircle(p, P(8.4f, 15.6f), 5.6f * k, badge ? bt.Main : Hex("#F97316"));
            FillCircle(p, P(11.4f, 12.6f), 3.6f * k, badge ? bt.Main : Hex("#F97316"));
            FillCircle(p, P(8.8f, 15.2f), 1.8f * k, badge ? bt.Soft : Hex("#431407"));
        }

        static void DrawEmojiStadium(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillEllipse(p, P(12f, 13.4f), 9.6f * k, 6.2f * k, badge ? bt.Main : Hex("#64748B"));
            FillEllipse(p, P(12f, 11.4f), 8.0f * k, 4.2f * k, badge ? bt.Soft : Hex("#22C55E"));
            FillPill(p, P(12f, 8.2f), P(12f, 14.6f), 1.2f * k, badge ? bt.Main : Color.white);
        }

        static void DrawEmojiTree(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 10.0f, 13.6f, 14.0f, 21.2f, 1.4f, badge ? bt.Deep : Hex("#92400E"));
            Color leaf = badge ? bt.Main : Hex("#58CC02");
            FillCircle(p, P(12.0f, 7.6f), 5.2f * k, leaf);
            FillCircle(p, P(8.0f, 11.0f), 4.4f * k, leaf);
            FillCircle(p, P(16.0f, 11.0f), 4.4f * k, leaf);
            FillCircle(p, P(10.6f, 6.8f), 1.6f * k, badge ? bt.Light : Hex("#A3E635"));
        }

        static void DrawEmojiSneaker(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPlumpPoly(p, new[] { P(3.0f, 15.4f), P(4.4f, 9.2f), P(9.4f, 8.4f), P(14.8f, 12.0f), P(20.6f, 13.4f), P(21.0f, 17.6f), P(3.0f, 17.6f) }, 1.8f * k, badge ? bt.Main : Hex("#2563EB"), 0.36f);
            FillRoundRect(p, P, 2.8f, 16.4f, 21.2f, 19.6f, 1.6f, badge ? bt.Soft : Color.white);
            FillPill(p, P(10.6f, 11.4f), P(13.2f, 12.6f), 1.5f * k, badge ? bt.Light : Color.white);
        }

        static void DrawEmojiGiftColor(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            if (badge) { DrawDuoGift(p, P, k, bt); return; }
            FillEllipse(p, P(9.0f, 6.4f), 2.8f * k, 1.8f * k, Hex("#F59E0B"));
            FillEllipse(p, P(15.0f, 6.4f), 2.8f * k, 1.8f * k, Hex("#F59E0B"));
            FillRoundRect(p, P, 4.4f, 11.4f, 19.6f, 21.0f, 2.4f, Hex("#EF4444"));
            FillRoundRect(p, P, 3.0f, 7.6f, 21.0f, 12.2f, 2.0f, Hex("#F87171"));
            FillRoundRect(p, P, 10.6f, 7.6f, 13.4f, 21.0f, 0.8f, Hex("#FCD34D"));
        }

        static void DrawEmojiCrown(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPlumpPoly(p, new[] { P(3.0f, 18.6f), P(2.6f, 7.6f), P(8.0f, 11.8f), P(12.0f, 4.8f), P(16.0f, 11.8f), P(21.4f, 7.6f), P(21.0f, 18.6f) }, 1.4f * k, badge ? bt.Main : Hex("#FFC800"), 0.34f);
            FillRoundRect(p, P, 3.4f, 16.8f, 20.6f, 19.8f, 1.5f, badge ? bt.Light : Hex("#F59E0B"));
            FillCircle(p, P(12.0f, 14.2f), 1.5f * k, badge ? bt.Soft : Hex("#EF4444"));
        }

        static void DrawEmojiTarget(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#EF4444"));
            FillCircle(p, P(12f, 12f), 6.2f * k, badge ? bt.Soft : Color.white);
            FillCircle(p, P(12f, 12f), 3.0f * k, badge ? bt.Main : Hex("#EF4444"));
        }

        static void DrawEmojiTrain(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 5.2f, 4.2f, 9.0f, 10.0f, 1.4f, badge ? bt.Deep : Hex("#475569"));
            FillRoundRect(p, P, 3.4f, 9.2f, 20.6f, 17.4f, 2.8f, badge ? bt.Main : Hex("#EF4444"));
            FillRoundRect(p, P, 13.0f, 5.6f, 19.6f, 12.6f, 2.0f, badge ? bt.Light : Hex("#F59E0B"));
            FillCircle(p, P(7.4f, 18.4f), 2.4f * k, badge ? bt.Deep : Hex("#1E293B"));
            FillCircle(p, P(16.6f, 18.4f), 2.4f * k, badge ? bt.Deep : Hex("#1E293B"));
        }

        static void DrawEmojiMirror(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillEllipse(p, P(12f, 12f), 7.6f * k, 9.8f * k, badge ? bt.Main : Hex("#F59E0B"));
            FillEllipse(p, P(12f, 12f), 5.6f * k, 7.6f * k, badge ? bt.Soft : Hex("#BAE6FD"));
            FillPill(p, P(9.4f, 9.2f), P(12.2f, 6.4f), 1.6f * k, badge ? bt.Main : Color.white);
        }

        static void DrawEmojiBroom(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(11.4f, 12.6f), P(19.6f, 4.4f), 2.6f * k, badge ? bt.Deep : Hex("#B45309"));
            FillPlumpPoly(p, new[] { P(8.4f, 11.2f), P(13.2f, 16.0f), P(7.2f, 20.8f), P(3.2f, 16.8f) }, 1.6f * k, badge ? bt.Main : Hex("#F59E0B"), 0.36f);
        }

        static void DrawEmojiParty(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPlumpPoly(p, new[] { P(3.2f, 20.6f), P(7.4f, 8.6f), P(15.4f, 16.6f) }, 1.4f * k, badge ? bt.Main : Hex("#F59E0B"), 0.34f);
            FillCircle(p, P(15.0f, 6.4f), 1.8f * k, badge ? bt.Light : Hex("#EF4444"));
            FillCircle(p, P(19.2f, 10.6f), 1.6f * k, badge ? bt.Light : Hex("#1CB0F6"));
            FillCircle(p, P(19.4f, 5.6f), 1.4f * k, badge ? bt.Soft : Hex("#58CC02"));
        }

        static void DrawEmojiDove(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color col = badge ? bt.Main : Hex("#38BDF8");
            FillEllipse(p, P(12.6f, 13.6f), 6.4f * k, 4.2f * k, col);
            FillCircle(p, P(17.4f, 9.6f), 2.8f * k, col);
            FillPlumpPoly(p, new[] { P(10.0f, 12.4f), P(4.2f, 5.8f), P(13.8f, 9.2f) }, 1.6f * k, badge ? bt.Light : Hex("#7DD3FC"), 0.36f);
            FillCircle(p, P(18.0f, 9.2f), 0.7f * k, badge ? bt.Soft : Hex("#0F172A"));
        }

        static void DrawEmojiCloud(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, bool rain)
        {
            Color cl = badge ? bt.Main : Hex("#94A3B8");
            FillRoundRect(p, P, 3.6f, 9.2f, 20.4f, 15.8f, 3.3f, cl);
            FillCircle(p, P(9.4f, 9.2f), 4.4f * k, cl);
            FillCircle(p, P(14.8f, 10.2f), 3.6f * k, cl);
            if (rain)
            {
                Color drop = badge ? bt.Light : Hex("#38BDF8");
                FillPill(p, P(7.8f, 17.8f), P(6.8f, 20.4f), 2.0f * k, drop);
                FillPill(p, P(12.2f, 17.8f), P(11.2f, 20.4f), 2.0f * k, drop);
                FillPill(p, P(16.6f, 17.8f), P(15.6f, 20.4f), 2.0f * k, drop);
            }
        }

        static void DrawEmojiAutumnLeaf(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            p.fillColor = badge ? bt.Main : Hex("#EA580C");
            p.BeginPath();
            p.MoveTo(P(19.4f, 4.6f));
            p.BezierCurveTo(P(20.2f, 12.8f), P(15.6f, 18.8f), P(7.4f, 17.8f));
            p.BezierCurveTo(P(5.2f, 10.6f), P(11.2f, 4.2f), P(19.4f, 4.6f));
            p.ClosePath(); p.Fill();
            FillPill(p, P(4.6f, 19.6f), P(13.6f, 10.6f), 2.0f * k, badge ? bt.Soft : Hex("#FDBA74"));
        }

        static void DrawEmojiWiltedRose(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            p.strokeColor = badge ? bt.Light : Hex("#15803D"); p.lineWidth = 2.4f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(10.0f, 20.6f)); p.BezierCurveTo(P(9.6f, 13.0f), P(11.4f, 7.6f), P(15.6f, 8.2f)); p.Stroke();
            FillCircle(p, P(16.2f, 9.6f), 3.6f * k, badge ? bt.Main : Hex("#E11D48"));
            FillCircle(p, P(17.4f, 18.6f), 1.4f * k, badge ? bt.Main : Hex("#FB7185"));
        }

        static void DrawEmojiEyes(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color scl = badge ? bt.Main : Color.white;
            Color rim = badge ? bt.Light : Hex("#CBD5E1");
            Color pup = badge ? bt.Soft : Hex("#0F172A");
            FillEllipse(p, P(7.6f, 12f), 4.6f * k, 6.2f * k, rim);
            FillEllipse(p, P(7.6f, 12f), 3.7f * k, 5.2f * k, scl);
            FillEllipse(p, P(16.4f, 12f), 4.6f * k, 6.2f * k, rim);
            FillEllipse(p, P(16.4f, 12f), 3.7f * k, 5.2f * k, scl);
            FillCircle(p, P(9.0f, 12.2f), 2.1f * k, pup);
            FillCircle(p, P(17.8f, 12.2f), 2.1f * k, pup);
        }

        static void DrawEmojiWeb(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color col = badge ? bt.Main : Hex("#64748B");
            var c = P(12f, 12f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                FillPill(p, c, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 9.2f * k, 1.7f * k, col);
            }
            p.strokeColor = badge ? bt.Light : Hex("#94A3B8"); p.lineWidth = 1.7f * k;
            p.BeginPath(); p.Arc(c, 5.4f * k, 0f, 360f); p.ClosePath(); p.Stroke();
            FillCircle(p, c, 2.0f * k, col);
        }

        static void DrawEmojiMonkey(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color fur = badge ? bt.Main : Hex("#92400E");
            Color face = badge ? bt.Soft : Hex("#FDE68A");
            Color paw = badge ? bt.Light : Hex("#B45309");
            FillCircle(p, P(4.4f, 11.4f), 2.8f * k, fur);
            FillCircle(p, P(19.6f, 11.4f), 2.8f * k, fur);
            FillCircle(p, P(12.0f, 12.2f), 8.2f * k, fur);
            FillEllipse(p, P(12.0f, 15.0f), 5.6f * k, 4.4f * k, face);
            // อุ้งมือปิดตา 2 ข้าง
            FillEllipse(p, P(8.4f, 11.2f), 3.0f * k, 3.4f * k, paw);
            FillEllipse(p, P(15.6f, 11.2f), 3.0f * k, 3.4f * k, paw);
        }

        static void DrawEmojiFace(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt, string baseHex, int expr)
        {
            Color face = badge ? bt.Main : Hex(baseHex);
            Color cheek = badge ? bt.Light : (baseHex == "#EF4444" ? Hex("#F87171") : Hex("#FF9600"));
            Color ink = badge ? bt.Soft : (baseHex == "#EF4444" ? Color.white : Hex("#3B1D06"));
            FillCircle(p, P(12f, 12f), 9.6f * k, face);

            if (expr == 0 || expr == 1 || expr == 2 || expr == 3)
            {
                FillEllipse(p, P(6.4f, 13.4f), 1.6f * k, 1.0f * k, cheek);
                FillEllipse(p, P(17.6f, 13.4f), 1.6f * k, 1.0f * k, cheek);
            }
            if (expr == 2) // 🤓 ใส่แว่น
            {
                p.strokeColor = ink; p.lineWidth = 1.8f * k;
                p.BeginPath(); p.Arc(P(8.4f, 10.2f), 2.8f * k, 0f, 360f); p.ClosePath(); p.Stroke();
                p.BeginPath(); p.Arc(P(15.6f, 10.2f), 2.8f * k, 0f, 360f); p.ClosePath(); p.Stroke();
                Line(p, P(11.2f, 10.2f), P(12.8f, 10.2f));
            }
            else if (expr == 8) // 😠 โกรธ คิ้วขมวด
            {
                FillPill(p, P(6.6f, 7.8f), P(10.2f, 9.6f), 1.8f * k, ink);
                FillPill(p, P(17.4f, 7.8f), P(13.8f, 9.6f), 1.8f * k, ink);
                FillCircle(p, P(8.6f, 11.4f), 1.35f * k, ink);
                FillCircle(p, P(15.4f, 11.4f), 1.35f * k, ink);
            }
            else
            {
                FillCircle(p, P(8.6f, 10.0f), 1.5f * k, ink);
                FillCircle(p, P(15.4f, 10.0f), 1.5f * k, ink);
            }

            p.strokeColor = ink; p.lineWidth = 2.0f * k; p.lineCap = LineCap.Round;
            if (expr == 0 || expr == 2) // ยิ้มกว้าง
            {
                p.BeginPath(); p.MoveTo(P(8.0f, 14.2f)); p.BezierCurveTo(P(9.6f, 17.4f), P(14.4f, 17.4f), P(16.0f, 14.2f)); p.Stroke();
            }
            else if (expr == 1) // 😜 แลบลิ้น
            {
                p.BeginPath(); p.MoveTo(P(8.0f, 14.0f)); p.BezierCurveTo(P(9.8f, 16.8f), P(14.2f, 16.8f), P(16.0f, 14.0f)); p.Stroke();
                FillEllipse(p, P(13.4f, 17.4f), 2.0f * k, 2.2f * k, badge ? bt.Light : Hex("#F43F5E"));
            }
            else if (expr == 3) // 😏 ยิ้มมุมปาก
            {
                p.BeginPath(); p.MoveTo(P(8.8f, 15.2f)); p.BezierCurveTo(P(11.6f, 15.8f), P(14.4f, 15.2f), P(16.2f, 13.6f)); p.Stroke();
            }
            else if (expr == 4) // 🤫 จุ๊ๆ
            {
                FillPill(p, P(12.0f, 13.2f), P(12.0f, 19.6f), 2.8f * k, badge ? bt.Light : Hex("#F59E0B"));
            }
            else if (expr == 5) // 😐 นิ่ง
            {
                FillPill(p, P(8.4f, 15.2f), P(15.6f, 15.2f), 2.0f * k, ink);
            }
            else // 😢 😰 😠 ปากคว่ำ
            {
                p.BeginPath(); p.MoveTo(P(8.2f, 16.6f)); p.BezierCurveTo(P(10.0f, 13.8f), P(14.0f, 13.8f), P(15.8f, 16.6f)); p.Stroke();
                if (expr == 6 || expr == 7)
                    FillCircle(p, P(expr == 6 ? 16.6f : 18.2f, expr == 6 ? 13.4f : 7.8f), 1.65f * k, badge ? bt.Light : Hex("#0284C7"));
            }
        }

        // --- Bespoke Duolingo Solid Club Icons ---

        static void DrawEmojiTelescope(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color leg = badge ? bt.Deep : Hex("#475569");
            FillPill(p, P(11.4f, 13.0f), P(7.2f, 20.6f), 2.2f * k, leg);
            FillPill(p, P(11.4f, 13.0f), P(15.8f, 20.6f), 2.2f * k, leg);
            FillPill(p, P(5.2f, 14.0f), P(17.8f, 7.0f), 4.6f * k, badge ? bt.Main : Hex("#2563EB"));
            FillPill(p, P(15.6f, 8.2f), P(18.6f, 6.6f), 5.6f * k, badge ? bt.Light : Hex("#38BDF8"));
            FillCircle(p, P(19.6f, 14.2f), 1.6f * k, badge ? bt.Light : Hex("#FFC800"));
        }

        static void DrawEmojiRobot(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(12f, 4.0f), P(12f, 7.4f), 2.2f * k, badge ? bt.Deep : Hex("#64748B"));
            FillCircle(p, P(12f, 3.6f), 1.9f * k, badge ? bt.Light : Hex("#F59E0B"));
            FillRoundRect(p, P, 3.4f, 7.2f, 20.6f, 20.4f, 4.2f, badge ? bt.Main : Hex("#3B82F6"));
            FillRoundRect(p, P, 5.8f, 10.0f, 18.2f, 15.2f, 2.2f, badge ? bt.Soft : Hex("#1E293B"));
            Color eye = badge ? bt.Main : Hex("#38BDF8");
            FillCircle(p, P(9.2f, 12.6f), 1.65f * k, eye);
            FillCircle(p, P(14.8f, 12.6f), 1.65f * k, eye);
            FillPill(p, P(9.4f, 17.6f), P(14.6f, 17.6f), 1.7f * k, badge ? bt.Soft : Color.white);
        }

        static void DrawEmojiDrone(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color arm = badge ? bt.Deep : Hex("#475569");
            Color rotor = badge ? bt.Light : Hex("#38BDF8");
            FillPill(p, P(5.8f, 6.8f), P(18.2f, 17.2f), 2.4f * k, arm);
            FillPill(p, P(18.2f, 6.8f), P(5.8f, 17.2f), 2.4f * k, arm);
            FillCircle(p, P(5.6f, 6.6f), 3.2f * k, rotor);
            FillCircle(p, P(18.4f, 6.6f), 3.2f * k, rotor);
            FillCircle(p, P(5.6f, 17.4f), 3.2f * k, rotor);
            FillCircle(p, P(18.4f, 17.4f), 3.2f * k, rotor);
            FillRoundRect(p, P, 8.2f, 8.8f, 15.8f, 15.2f, 2.6f, badge ? bt.Main : Hex("#2563EB"));
            FillCircle(p, P(12f, 12f), 1.5f * k, badge ? bt.Soft : Color.white);
        }

        static void DrawEmojiLaptop(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 4.0f, 4.4f, 20.0f, 16.4f, 2.6f, badge ? bt.Main : Hex("#334155"));
            FillRoundRect(p, P, 6.0f, 6.4f, 18.0f, 14.4f, 1.4f, badge ? bt.Soft : Hex("#38BDF8"));
            FillRoundRect(p, P, 2.0f, 16.2f, 22.0f, 19.6f, 1.7f, badge ? bt.Light : Hex("#94A3B8"));
            FillPill(p, P(8.8f, 10.4f), P(12.2f, 10.4f), 1.6f * k, badge ? bt.Main : Color.white);
            FillPill(p, P(11.0f, 12.8f), P(15.4f, 12.8f), 1.6f * k, badge ? bt.Main : Color.white);
        }

        static void DrawEmojiBarChart(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.2f, 13.0f, 8.0f, 20.6f, 2.0f, badge ? bt.Light : Hex("#38BDF8"));
            FillRoundRect(p, P, 9.6f, 8.4f, 14.4f, 20.6f, 2.0f, badge ? bt.Main : Hex("#58CC02"));
            FillRoundRect(p, P, 16.0f, 3.8f, 20.8f, 20.6f, 2.0f, badge ? bt.Main : Hex("#F59E0B"));
        }

        static void DrawEmojiTriangleRuler(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPlumpPoly(p, new[] { P(3.6f, 20.4f), P(3.6f, 3.6f), P(20.4f, 20.4f) }, 2.0f * k, badge ? bt.Main : Hex("#F59E0B"), 0.34f);
            FillPlumpPoly(p, new[] { P(7.4f, 16.8f), P(7.4f, 10.8f), P(13.4f, 16.8f) }, 1.0f * k, badge ? bt.Soft : Hex("#FEF3C7"), 0.34f);
        }

        static void DrawEmojiCamera(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 7.6f, 4.4f, 16.4f, 8.8f, 1.8f, badge ? bt.Deep : Hex("#475569"));
            FillRoundRect(p, P, 2.6f, 7.0f, 21.4f, 19.6f, 3.4f, badge ? bt.Main : Hex("#1E293B"));
            FillCircle(p, P(12.0f, 13.4f), 4.4f * k, badge ? bt.Soft : Hex("#38BDF8"));
            FillCircle(p, P(12.0f, 13.4f), 2.3f * k, badge ? bt.Main : Hex("#0284C7"));
            FillCircle(p, P(17.8f, 9.8f), 1.15f * k, badge ? bt.Soft : Hex("#FFC800"));
        }

        static void DrawEmojiCooking(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(15.2f, 15.2f), P(20.6f, 20.6f), 3.0f * k, badge ? bt.Deep : Hex("#475569"));
            FillCircle(p, P(10.6f, 10.6f), 7.8f * k, badge ? bt.Main : Hex("#334155"));
            FillCircle(p, P(10.6f, 10.6f), 5.2f * k, badge ? bt.Soft : Color.white);
            FillCircle(p, P(11.0f, 10.4f), 2.6f * k, badge ? bt.Light : Hex("#FFC800"));
        }

        static void DrawEmojiBlossom(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color pet = badge ? bt.Main : Hex("#F472B6");
            for (int i = 0; i < 5; i++)
            {
                float a = (-90f + i * 72f) * Mathf.Deg2Rad;
                FillCircle(p, P(12f + Mathf.Cos(a) * 5.2f, 12f + Mathf.Sin(a) * 5.2f), 4.0f * k, pet);
            }
            FillCircle(p, P(12f, 12f), 3.2f * k, badge ? bt.Soft : Hex("#FFC800"));
        }

        static void DrawEmojiTrumpet(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color brass = badge ? bt.Main : Hex("#F59E0B");
            Color acc = badge ? bt.Light : Hex("#FCD34D");
            FillPill(p, P(3.6f, 12.6f), P(14.8f, 12.6f), 3.2f * k, brass);
            FillPlumpPoly(p, new[] { P(12.2f, 10.6f), P(20.4f, 6.0f), P(20.4f, 19.2f), P(12.2f, 14.6f) }, 1.4f * k, brass, 0.34f);
            FillPill(p, P(7.4f, 9.2f), P(7.4f, 11.4f), 1.8f * k, acc);
            FillPill(p, P(10.2f, 9.2f), P(10.2f, 11.4f), 1.8f * k, acc);
            FillRoundRect(p, P, 6.2f, 13.4f, 12.8f, 17.2f, 1.8f, acc);
        }

        static void DrawEmojiDrum(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(6.4f, 3.6f), P(11.4f, 8.6f), 2.0f * k, badge ? bt.Deep : Hex("#92400E"));
            FillPill(p, P(17.6f, 3.6f), P(12.6f, 8.6f), 2.0f * k, badge ? bt.Deep : Hex("#92400E"));
            FillRoundRect(p, P, 3.6f, 8.6f, 20.4f, 20.4f, 3.4f, badge ? bt.Main : Hex("#DC2626"));
            FillEllipse(p, P(12.0f, 9.8f), 8.2f * k, 2.8f * k, badge ? bt.Soft : Hex("#FEF3C7"));
            FillPill(p, P(6.6f, 14.8f), P(17.4f, 14.8f), 1.8f * k, badge ? bt.Light : Hex("#FCD34D"));
        }

        static void DrawEmojiVolleyball(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#FBBF24"));
            p.strokeColor = badge ? bt.Soft : Hex("#2563EB");
            p.lineWidth = 2.0f * k; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(12f, 12f)); p.BezierCurveTo(P(10f, 7.6f), P(12f, 4.6f), P(15.2f, 3.2f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(12f, 12f)); p.BezierCurveTo(P(16.4f, 11.4f), P(19.6f, 13.6f), P(20.6f, 16.4f)); p.Stroke();
            p.BeginPath(); p.MoveTo(P(12f, 12f)); p.BezierCurveTo(P(8.6f, 15.6f), P(6.2f, 16.0f), P(3.6f, 14.8f)); p.Stroke();
        }

        static void DrawEmojiMartial(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 4.4f, 4.0f, 19.6f, 20.0f, 4.0f, badge ? bt.Light : Color.white);
            FillRoundRect(p, P, 4.0f, 11.6f, 20.0f, 15.2f, 1.6f, badge ? bt.Main : Hex("#1E293B"));
            FillPill(p, P(12.0f, 13.4f), P(8.6f, 19.8f), 2.8f * k, badge ? bt.Main : Hex("#1E293B"));
            FillPill(p, P(12.0f, 13.4f), P(15.4f, 19.8f), 2.8f * k, badge ? bt.Main : Hex("#1E293B"));
            FillCircle(p, P(12.0f, 13.4f), 2.3f * k, badge ? bt.Deep : Hex("#EF4444"));
        }

        static void DrawEmojiCompass(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillCircle(p, P(12f, 12f), 9.6f * k, badge ? bt.Main : Hex("#0E7490"));
            FillCircle(p, P(12f, 12f), 7.0f * k, badge ? bt.Soft : Hex("#ECFEFF"));
            FillPlumpPoly(p, new[] { P(16.4f, 7.6f), P(13.6f, 13.6f), P(10.4f, 10.4f) }, 0.7f * k, badge ? bt.Main : Hex("#EF4444"), 0.32f);
            FillPlumpPoly(p, new[] { P(7.6f, 16.4f), P(10.4f, 10.4f), P(13.6f, 13.6f) }, 0.7f * k, badge ? bt.Light : Hex("#0284C7"), 0.32f);
        }

        static void DrawEmojiNewspaper(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillRoundRect(p, P, 3.0f, 3.6f, 21.0f, 20.4f, 3.0f, badge ? bt.Main : Hex("#64748B"));
            FillRoundRect(p, P, 5.4f, 6.2f, 18.6f, 9.4f, 1.2f, badge ? bt.Soft : Color.white);
            FillRoundRect(p, P, 5.4f, 11.4f, 11.2f, 17.6f, 1.2f, badge ? bt.Light : Hex("#38BDF8"));
            FillPill(p, P(13.4f, 12.6f), P(18.0f, 12.6f), 1.6f * k, badge ? bt.Soft : Color.white);
            FillPill(p, P(13.4f, 16.2f), P(18.0f, 16.2f), 1.6f * k, badge ? bt.Soft : Color.white);
        }

        static void DrawEmojiRadio(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(6.6f, 7.6f), P(17.4f, 3.2f), 2.0f * k, badge ? bt.Deep : Hex("#475569"));
            FillRoundRect(p, P, 2.8f, 7.4f, 21.2f, 20.2f, 3.4f, badge ? bt.Main : Hex("#0D9488"));
            FillCircle(p, P(8.4f, 14.2f), 3.4f * k, badge ? bt.Soft : Hex("#CCFBF1"));
            FillRoundRect(p, P, 13.6f, 10.8f, 18.8f, 13.4f, 1.2f, badge ? bt.Light : Hex("#FFC800"));
            FillPill(p, P(14.2f, 16.2f), P(18.2f, 16.2f), 1.7f * k, badge ? bt.Soft : Color.white);
        }

        static void DrawEmojiLantern(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPill(p, P(12f, 18.0f), P(12f, 21.4f), 2.2f * k, badge ? bt.Light : Hex("#F59E0B"));
            FillEllipse(p, P(12f, 11.8f), 7.6f * k, 6.4f * k, badge ? bt.Main : Hex("#EF4444"));
            FillRoundRect(p, P, 8.6f, 3.6f, 15.4f, 6.4f, 1.2f, badge ? bt.Deep : Hex("#F59E0B"));
            FillRoundRect(p, P, 8.6f, 17.0f, 15.4f, 19.6f, 1.2f, badge ? bt.Deep : Hex("#F59E0B"));
            FillPill(p, P(12f, 7.6f), P(12f, 15.8f), 1.8f * k, badge ? bt.Soft : Hex("#FDE68A"));
        }

        static void DrawEmojiRocket(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillPlumpPoly(p, new[] { P(7.8f, 13.2f), P(3.4f, 18.4f), P(8.6f, 18.0f) }, 1.1f * k, badge ? bt.Light : Hex("#EF4444"), 0.34f);
            FillPlumpPoly(p, new[] { P(16.2f, 13.2f), P(20.6f, 18.4f), P(15.4f, 18.0f) }, 1.1f * k, badge ? bt.Light : Hex("#EF4444"), 0.34f);
            FillEllipse(p, P(12.0f, 11.0f), 4.8f * k, 8.2f * k, badge ? bt.Main : Hex("#2563EB"));
            FillCircle(p, P(12.0f, 10.0f), 2.3f * k, badge ? bt.Soft : Hex("#BAE6FD"));
            FillCircle(p, P(12.0f, 20.2f), 2.0f * k, badge ? bt.Light : Hex("#FF9600"));
        }

        static void DrawEmojiPottery(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            FillEllipse(p, P(12f, 14.8f), 6.6f * k, 6.2f * k, badge ? bt.Main : Hex("#D97706"));
            FillRoundRect(p, P, 8.6f, 4.4f, 15.4f, 9.8f, 1.6f, badge ? bt.Main : Hex("#D97706"));
            FillRoundRect(p, P, 7.2f, 3.2f, 16.8f, 6.2f, 1.5f, badge ? bt.Light : Hex("#F59E0B"));
            FillPill(p, P(7.6f, 14.6f), P(16.4f, 14.6f), 1.9f * k, badge ? bt.Soft : Hex("#FEF3C7"));
        }

        static void DrawEmojiTower(Painter2D p, System.Func<float, float, Vector2> P, float k, bool badge, DuoTone bt)
        {
            Color col = badge ? bt.Main : Hex("#6366F1");
            FillPlumpPoly(p, new[] { P(12f, 2.4f), P(14.8f, 12.0f), P(19.6f, 21.0f), P(14.6f, 21.0f), P(12f, 16.0f), P(9.4f, 21.0f), P(4.4f, 21.0f), P(9.2f, 12.0f) }, 1.0f * k, col, 0.30f);
            FillPill(p, P(7.4f, 14.6f), P(16.6f, 14.6f), 2.2f * k, badge ? bt.Light : Hex("#A5B4FC"));
        }
    }
}
