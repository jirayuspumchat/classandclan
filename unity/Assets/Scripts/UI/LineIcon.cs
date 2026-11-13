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
    }

    /// <summary>
    /// ไอคอนเวกเตอร์บนตาราง 24x24 ใช้สีจาก style color และปลายเส้นมน
    /// ชุดหน้าเกมใช้รูปทรงเรียบง่ายกับพื้นสีโปร่งบาง เพื่อให้อ่านชัดแม้ขนาดเล็ก
    /// </summary>
    [UxmlElement]
    public partial class LineIcon : VisualElement
    {
        const float Grid = 24f;
        const float Stroke = 2f;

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
            p.strokeColor = resolvedStyle.color;
            bool dashboard = _kind == LineIconKind.Gear || _kind == LineIconKind.Users ||
                (_kind >= LineIconKind.Phone && _kind <= LineIconKind.Flag);
            p.lineWidth = (dashboard ? (_emphasized ? 2.15f : 1.85f) : Stroke) * k;
            var tint = resolvedStyle.color;
            tint.a *= _emphasized ? 0.20f : 0.09f;
            p.fillColor = tint;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            switch (_kind)
            {
                case LineIconKind.YouTube:
                    p.BeginPath(); p.MoveTo(P(6, 5)); p.LineTo(P(18, 5));
                    p.ArcTo(P(22, 5), P(22, 9), 4 * k); p.LineTo(P(22, 15));
                    p.ArcTo(P(22, 19), P(18, 19), 4 * k); p.LineTo(P(6, 19));
                    p.ArcTo(P(2, 19), P(2, 15), 4 * k); p.LineTo(P(2, 9));
                    p.ArcTo(P(2, 5), P(6, 5), 4 * k); p.ClosePath(); p.Stroke();
                    p.fillColor = resolvedStyle.color;
                    p.BeginPath(); p.MoveTo(P(10, 8)); p.LineTo(P(16, 12));
                    p.LineTo(P(10, 16)); p.ClosePath(); p.Fill();
                    break;
                case LineIconKind.Instagram:
                    p.BeginPath(); p.MoveTo(P(7, 3)); p.LineTo(P(17, 3));
                    p.ArcTo(P(21, 3), P(21, 7), 4 * k); p.LineTo(P(21, 17));
                    p.ArcTo(P(21, 21), P(17, 21), 4 * k); p.LineTo(P(7, 21));
                    p.ArcTo(P(3, 21), P(3, 17), 4 * k); p.LineTo(P(3, 7));
                    p.ArcTo(P(3, 3), P(7, 3), 4 * k); p.ClosePath(); p.Stroke();
                    p.BeginPath(); p.Arc(P(12, 12), 4 * k, 0, 360); p.ClosePath(); p.Stroke();
                    p.fillColor = resolvedStyle.color;
                    p.BeginPath(); p.Arc(P(17.5f, 6.5f), 1.2f * k, 0, 360); p.ClosePath(); p.Fill();
                    break;
                case LineIconKind.SocialX:
                    p.lineWidth = 1.6f * k;
                    p.BeginPath(); p.MoveTo(P(4, 3)); p.LineTo(P(16.5f, 21));
                    p.LineTo(P(21, 21)); p.LineTo(P(8.5f, 3)); p.ClosePath(); p.Stroke();
                    p.BeginPath(); p.MoveTo(P(20, 3)); p.LineTo(P(4, 21)); p.Stroke();
                    break;
                case LineIconKind.Gear:
                    DrawGear(p, P(12f, 12f), k);
                    break;
                case LineIconKind.Folder:
                    p.BeginPath();
                    p.MoveTo(P(3f, 8f));
                    p.ArcTo(P(3f, 5f), P(6f, 5f), 2f * k);
                    p.LineTo(P(9f, 5f));
                    p.LineTo(P(11f, 7.5f));
                    p.LineTo(P(18f, 7.5f));
                    p.ArcTo(P(21f, 7.5f), P(21f, 10.5f), 2f * k);
                    p.LineTo(P(21f, 17f));
                    p.ArcTo(P(21f, 19.5f), P(18f, 19.5f), 2f * k);
                    p.LineTo(P(6f, 19.5f));
                    p.ArcTo(P(3f, 19.5f), P(3f, 16.5f), 2f * k);
                    p.ClosePath();
                    p.Stroke();
                    break;

                case LineIconKind.Users:
                    // เพื่อนสองคน: เว้นช่องระหว่างรูปให้แยกกันชัดที่ 24px
                    p.BeginPath(); p.MoveTo(P(15.5f, 4.2f));
                    p.BezierCurveTo(P(20.2f, 3.6f), P(21.1f, 10.2f), P(17f, 11.2f)); p.Stroke();
                    p.BeginPath(); p.MoveTo(P(18.5f, 14.5f));
                    p.BezierCurveTo(P(21.2f, 15f), P(22f, 16.6f), P(22f, 19.5f)); p.Stroke();
                    FilledCircle(p, P(9f, 7.5f), 3.6f * k);
                    p.BeginPath(); p.MoveTo(P(2.5f, 20f)); p.LineTo(P(2.5f, 18.5f));
                    p.BezierCurveTo(P(2.5f, 15.7f), P(4.8f, 14f), P(9f, 14f));
                    p.BezierCurveTo(P(13.2f, 14f), P(15.5f, 15.7f), P(15.5f, 18.5f));
                    p.LineTo(P(15.5f, 20f)); p.ClosePath(); p.Fill(); p.Stroke();
                    break;

                case LineIconKind.Globe:
                    p.BeginPath();
                    p.Arc(P(12f, 12f), 9.5f * k, 0f, 360f);
                    p.ClosePath();
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(2.5f, 12f));
                    p.LineTo(P(21.5f, 12f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(12f, 2.5f));
                    p.BezierCurveTo(P(16.2f, 6.5f), P(16.2f, 17.5f), P(12f, 21.5f));
                    p.BezierCurveTo(P(7.8f, 17.5f), P(7.8f, 6.5f), P(12f, 2.5f));
                    p.Stroke();
                    break;

                case LineIconKind.Trophy:
                    // ถ้วย
                    p.BeginPath();
                    p.MoveTo(P(7f, 3.5f));
                    p.LineTo(P(17f, 3.5f));
                    p.LineTo(P(17f, 9f));
                    p.BezierCurveTo(P(17f, 12f), P(14.8f, 14.5f), P(12f, 14.5f));
                    p.BezierCurveTo(P(9.2f, 14.5f), P(7f, 12f), P(7f, 9f));
                    p.ClosePath();
                    p.Stroke();
                    // หูถ้วย
                    p.BeginPath();
                    p.MoveTo(P(7f, 5.5f));
                    p.LineTo(P(5f, 5.5f));
                    p.BezierCurveTo(P(2.6f, 5.5f), P(3f, 10.5f), P(7.4f, 10.5f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(17f, 5.5f));
                    p.LineTo(P(19f, 5.5f));
                    p.BezierCurveTo(P(21.4f, 5.5f), P(21f, 10.5f), P(16.6f, 10.5f));
                    p.Stroke();
                    // ขาและฐาน
                    p.BeginPath();
                    p.MoveTo(P(12f, 14.5f));
                    p.LineTo(P(12f, 19.5f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(8f, 20.5f));
                    p.LineTo(P(16f, 20.5f));
                    p.Stroke();
                    break;

                case LineIconKind.Close:
                    p.BeginPath();
                    p.MoveTo(P(6f, 6f));
                    p.LineTo(P(18f, 18f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(18f, 6f));
                    p.LineTo(P(6f, 18f));
                    p.Stroke();
                    break;

                case LineIconKind.Check:
                    p.BeginPath();
                    p.MoveTo(P(4.5f, 12.5f));
                    p.LineTo(P(9.5f, 17.5f));
                    p.LineTo(P(19.5f, 6.5f));
                    p.Stroke();
                    break;

                case LineIconKind.ChevronLeft:
                    p.BeginPath();
                    p.MoveTo(P(15f, 5.5f));
                    p.LineTo(P(8.5f, 12f));
                    p.LineTo(P(15f, 18.5f));
                    p.Stroke();
                    break;

                case LineIconKind.ChevronDown:
                    p.BeginPath();
                    p.MoveTo(P(5.5f, 9f));
                    p.LineTo(P(12f, 15.5f));
                    p.LineTo(P(18.5f, 9f));
                    p.Stroke();
                    break;

                case LineIconKind.ArrowRight:
                    p.BeginPath();
                    p.MoveTo(P(4.5f, 12f));
                    p.LineTo(P(19f, 12f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(13f, 6f));
                    p.LineTo(P(19f, 12f));
                    p.LineTo(P(13f, 18f));
                    p.Stroke();
                    break;

                case LineIconKind.Dice:
                    p.BeginPath();
                    p.MoveTo(P(7f, 3.5f));
                    p.LineTo(P(17f, 3.5f));
                    p.ArcTo(P(20.5f, 3.5f), P(20.5f, 7f), 3f * k);
                    p.LineTo(P(20.5f, 17f));
                    p.ArcTo(P(20.5f, 20.5f), P(17f, 20.5f), 3f * k);
                    p.LineTo(P(7f, 20.5f));
                    p.ArcTo(P(3.5f, 20.5f), P(3.5f, 17f), 3f * k);
                    p.LineTo(P(3.5f, 7f));
                    p.ArcTo(P(3.5f, 3.5f), P(7f, 3.5f), 3f * k);
                    p.ClosePath();
                    p.Stroke();
                    p.fillColor = resolvedStyle.color;
                    foreach (var d in new[] { new Vector2(8.5f, 8.5f), new Vector2(15.5f, 8.5f), new Vector2(12f, 12f), new Vector2(8.5f, 15.5f), new Vector2(15.5f, 15.5f) })
                    {
                        p.BeginPath();
                        p.Arc(P(d.x, d.y), 1.4f * k, 0f, 360f);
                        p.ClosePath();
                        p.Fill();
                    }
                    break;

                case LineIconKind.Plus:
                    p.BeginPath();
                    p.MoveTo(P(12f, 5f));
                    p.LineTo(P(12f, 19f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(5f, 12f));
                    p.LineTo(P(19f, 12f));
                    p.Stroke();
                    break;

                case LineIconKind.Minus:
                    p.BeginPath();
                    p.MoveTo(P(5f, 12f));
                    p.LineTo(P(19f, 12f));
                    p.Stroke();
                    break;

                case LineIconKind.Search:
                    p.BeginPath();
                    p.Arc(P(10.5f, 10.5f), 6.5f * k, 0f, 360f);
                    p.ClosePath();
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(15.5f, 15.5f));
                    p.LineTo(P(20f, 20f));
                    p.Stroke();
                    break;

                case LineIconKind.ChevronRight:
                    p.BeginPath();
                    p.MoveTo(P(9f, 5.5f));
                    p.LineTo(P(15.5f, 12f));
                    p.LineTo(P(9f, 18.5f));
                    p.Stroke();
                    break;

                case LineIconKind.Dharma:
                    // ธรรมจักร: วงล้อ ดุมกลาง ซี่ 8 ซี่ และปุ่มจับยื่นออกนอกวง
                    Circle(p, P(12f, 12f), 7.5f * k);
                    Circle(p, P(12f, 12f), 1.8f * k);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Line(p, P(12f, 12f) + d * 1.8f * k, P(12f, 12f) + d * 10.5f * k);
                    }
                    break;

                case LineIconKind.Cross:
                    Line(p, P(12f, 3f), P(12f, 21f));
                    Line(p, P(6.5f, 8.5f), P(17.5f, 8.5f));
                    break;

                case LineIconKind.CrescentStar:
                    DrawCrescent(p, P, k);
                    p.fillColor = resolvedStyle.color;
                    p.BeginPath();
                    for (int i = 0; i < 10; i++)
                    {
                        float a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
                        float r = i % 2 == 0 ? 2.7f : 1.15f;
                        var pt = P(17.6f + Mathf.Cos(a) * r, 12f + Mathf.Sin(a) * r);
                        if (i == 0) p.MoveTo(pt);
                        else p.LineTo(pt);
                    }
                    p.ClosePath();
                    p.Fill();
                    break;

                case LineIconKind.Khanda:
                    // ขัณฑา: วงจักร ดาบตรงกลาง และดาบโค้ง 2 เล่มไขว้กันด้านล่าง
                    Circle(p, P(12f, 12.5f), 5f * k);
                    Line(p, P(12f, 2.5f), P(12f, 18f));
                    p.BeginPath();
                    p.MoveTo(P(14.5f, 21f));
                    p.BezierCurveTo(P(7f, 19.5f), P(3.5f, 14.5f), P(5f, 7f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(9.5f, 21f));
                    p.BezierCurveTo(P(17f, 19.5f), P(20.5f, 14.5f), P(19f, 7f));
                    p.Stroke();
                    break;

                case LineIconKind.Om:
                    // โอม: ตัวคล้ายเลข 3 หางโค้งด้านขวา และพระจันทร์เสี้ยวกับจุดด้านบน
                    p.BeginPath();
                    p.MoveTo(P(4.5f, 7.8f));
                    p.BezierCurveTo(P(7.5f, 4.6f), P(12f, 6.6f), P(10.2f, 10f));
                    p.BezierCurveTo(P(9.5f, 11.3f), P(8.5f, 11.9f), P(7.4f, 12.1f));
                    p.BezierCurveTo(P(11.4f, 11.9f), P(12.6f, 15.4f), P(11.2f, 18f));
                    p.BezierCurveTo(P(9.6f, 20.9f), P(5.6f, 20.6f), P(4f, 18f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(10.4f, 12.4f));
                    p.BezierCurveTo(P(13.5f, 10f), P(19.6f, 10.2f), P(19.6f, 14.6f));
                    p.BezierCurveTo(P(19.6f, 18f), P(17f, 20.2f), P(14.6f, 19.4f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(13.2f, 4.2f));
                    p.BezierCurveTo(P(14.4f, 6.2f), P(17.6f, 6.2f), P(18.8f, 4.2f));
                    p.Stroke();
                    Dot(p, P(16f, 1.9f), 1.1f * k);
                    break;

                case LineIconKind.Bacon:
                    // เบคอน: แถบหยักคลื่น และลายมันตรงกลาง
                    p.BeginPath();
                    p.MoveTo(P(3f, 9.5f));
                    p.BezierCurveTo(P(6.5f, 6f), P(8.5f, 12.5f), P(12f, 9f));
                    p.BezierCurveTo(P(15.5f, 5.5f), P(17.5f, 12f), P(21f, 8.5f));
                    p.LineTo(P(21f, 14.5f));
                    p.BezierCurveTo(P(17.5f, 18f), P(15.5f, 11.5f), P(12f, 15f));
                    p.BezierCurveTo(P(8.5f, 18.5f), P(6.5f, 12f), P(3f, 15.5f));
                    p.ClosePath();
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(6f, 12.6f));
                    p.BezierCurveTo(P(8.2f, 11.2f), P(9.6f, 13.6f), P(12f, 12f));
                    p.BezierCurveTo(P(14.4f, 10.4f), P(15.8f, 12.8f), P(18f, 11.4f));
                    p.Stroke();
                    break;

                case LineIconKind.NoReligion:
                    Circle(p, P(12f, 12f), 8f * k);
                    Line(p, P(5.5f, 18.5f), P(18.5f, 5.5f));
                    break;

                case LineIconKind.More:
                    Dot(p, P(6f, 12f), 1.7f * k);
                    Dot(p, P(12f, 12f), 1.7f * k);
                    Dot(p, P(18f, 12f), 1.7f * k);
                    break;

                case LineIconKind.Pencil:
                    // ดินสอเอียง: ตัวดินสอ ปลายแหลมซ้ายล่าง และเส้นแบ่งยางลบ
                    p.BeginPath();
                    p.MoveTo(P(4f, 20f));
                    p.LineTo(P(5f, 15.5f));
                    p.LineTo(P(15.5f, 5f));
                    p.LineTo(P(19f, 8.5f));
                    p.LineTo(P(8.5f, 19f));
                    p.ClosePath();
                    p.Stroke();
                    Line(p, P(13f, 7.5f), P(16.5f, 11f));
                    break;

                case LineIconKind.Sliders:
                    // แถบเลื่อน 2 เส้น มีปุ่มกลมคนละตำแหน่ง เส้นเว้นช่องตรงปุ่ม
                    Line(p, P(4f, 8f), P(6.5f, 8f));
                    Line(p, P(11.5f, 8f), P(20f, 8f));
                    Circle(p, P(9f, 8f), 2.5f * k);
                    Line(p, P(4f, 16f), P(12.5f, 16f));
                    Line(p, P(17.5f, 16f), P(20f, 16f));
                    Circle(p, P(15f, 16f), 2.5f * k);
                    break;

                case LineIconKind.Phone:
                    RoundRect(p, P, 5.5f, 2.5f, 18.5f, 21.5f, 3f, k, true);
                    Line(p, P(10f, 5.5f), P(14f, 5.5f));
                    Line(p, P(10.5f, 18.5f), P(13.5f, 18.5f));
                    break;
                case LineIconKind.User:
                    FilledCircle(p, P(12f, 7f), 3.8f * k);
                    p.BeginPath(); p.MoveTo(P(4.5f, 20.5f)); p.LineTo(P(4.5f, 19f));
                    p.BezierCurveTo(P(4.5f, 15.7f), P(7.2f, 14f), P(12f, 14f));
                    p.BezierCurveTo(P(16.8f, 14f), P(19.5f, 15.7f), P(19.5f, 19f));
                    p.LineTo(P(19.5f, 20.5f)); p.ClosePath(); p.Fill(); p.Stroke();
                    break;
                case LineIconKind.School:
                    // อาคารเรียนมีปีกสองข้างและนาฬิกา จึงไม่สับสนกับบ้าน
                    RoundRect(p, P, 2.5f, 11f, 21.5f, 21f, 1.5f, k, true);
                    p.BeginPath(); p.MoveTo(P(7f, 21f)); p.LineTo(P(7f, 8f));
                    p.LineTo(P(12f, 3.5f)); p.LineTo(P(17f, 8f)); p.LineTo(P(17f, 21f));
                    p.ClosePath(); p.Fill(); p.Stroke();
                    Circle(p, P(12f, 9.5f), 1.5f * k);
                    p.BeginPath(); p.MoveTo(P(10.5f, 21f)); p.LineTo(P(10.5f, 16f));
                    p.LineTo(P(13.5f, 16f)); p.LineTo(P(13.5f, 21f)); p.Stroke();
                    Line(p, P(4.7f, 14.5f), P(4.7f, 17f));
                    Line(p, P(19.3f, 14.5f), P(19.3f, 17f));
                    break;
                case LineIconKind.Calendar:
                    RoundRect(p, P, 3f, 5f, 21f, 21f, 3f, k, true);
                    Line(p, P(3f, 10f), P(21f, 10f));
                    Line(p, P(8f, 2.5f), P(8f, 6.5f));
                    Line(p, P(16f, 2.5f), P(16f, 6.5f));
                    Dot(p, P(8f, 14.5f), 1f * k);
                    Dot(p, P(12f, 14.5f), 1f * k);
                    Dot(p, P(16f, 14.5f), 1f * k);
                    Dot(p, P(8f, 18f), 1f * k);
                    Dot(p, P(12f, 18f), 1f * k);
                    break;
                case LineIconKind.Book:
                    // หน้ากระดาษโค้งเล็กน้อย ใช้รูปทรงใหญ่แทนรายละเอียดเล็ก
                    p.BeginPath();
                    p.MoveTo(P(12f, 6f));
                    p.BezierCurveTo(P(9.3f, 4.1f), P(5.8f, 3.7f), P(2.5f, 4.5f));
                    p.LineTo(P(2.5f, 18.5f));
                    p.BezierCurveTo(P(5.8f, 17.7f), P(9.3f, 18.1f), P(12f, 20f));
                    p.BezierCurveTo(P(14.7f, 18.1f), P(18.2f, 17.7f), P(21.5f, 18.5f));
                    p.LineTo(P(21.5f, 4.5f));
                    p.BezierCurveTo(P(18.2f, 3.7f), P(14.7f, 4.1f), P(12f, 6f));
                    p.ClosePath(); p.Fill(); p.Stroke();
                    Line(p, P(12f, 6f), P(12f, 20f));
                    break;
                case LineIconKind.Smile:
                    FilledCircle(p, P(12f, 12f), 9f * k);
                    Dot(p, P(8.5f, 9.5f), 1f * k);
                    Dot(p, P(15.5f, 9.5f), 1f * k);
                    p.BeginPath(); p.MoveTo(P(8f, 14f));
                    p.BezierCurveTo(P(9.5f, 17f), P(14.5f, 17f), P(16f, 14f)); p.Stroke();
                    break;
                case LineIconKind.Star:
                    var star = new Vector2[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (-90f + i * 36f) * Mathf.Deg2Rad;
                        float r = i % 2 == 0 ? 10f : 5f;
                        star[i] = P(12f + Mathf.Cos(a) * r, 12.7f + Mathf.Sin(a) * r);
                    }
                    RoundedPolygon(p, star, 0.8f * k);
                    p.Fill(); p.Stroke();
                    break;
                case LineIconKind.Heart:
                    // หัวใจเรียบ ไม่ซ้อนเส้นชีพจรที่จะแน่นเกินไปเมื่อแสดงในวงแหวน
                    p.BeginPath();
                    p.MoveTo(P(12f, 20.5f));
                    p.BezierCurveTo(P(5f, 15.5f), P(2.5f, 12f), P(2.5f, 8.8f));
                    p.BezierCurveTo(P(2.5f, 6f), P(4.7f, 4f), P(7.3f, 4f));
                    p.BezierCurveTo(P(9.3f, 4f), P(11f, 5.2f), P(12f, 7f));
                    p.BezierCurveTo(P(13f, 5.2f), P(14.7f, 4f), P(16.7f, 4f));
                    p.BezierCurveTo(P(19.3f, 4f), P(21.5f, 6f), P(21.5f, 8.8f));
                    p.BezierCurveTo(P(21.5f, 12f), P(19f, 15.5f), P(12f, 20.5f));
                    p.ClosePath(); p.Fill(); p.Stroke();
                    break;
                case LineIconKind.Bolt:
                    RoundedPolygon(p, new[] { P(13.5f, 2.5f), P(5f, 13.5f), P(11f, 13.5f),
                        P(10.5f, 21.5f), P(19f, 10.5f), P(13f, 10.5f) }, 0.5f * k);
                    p.Fill(); p.Stroke();
                    break;
                case LineIconKind.Coin:
                    // เหรียญกับสัญลักษณ์เงิน แทนวงกลมซ้อนที่คล้ายปุ่มเลือก
                    FilledCircle(p, P(12f, 12f), 9f * k);
                    Line(p, P(11f, 6.5f), P(11f, 17.5f));
                    p.BeginPath(); p.MoveTo(P(8.5f, 8f)); p.LineTo(P(13f, 8f));
                    p.BezierCurveTo(P(16.7f, 8f), P(16.7f, 12f), P(13f, 12f));
                    p.LineTo(P(10.8f, 12f)); p.MoveTo(P(13f, 12f));
                    p.BezierCurveTo(P(17f, 12f), P(17f, 16f), P(13f, 16f));
                    p.LineTo(P(8.5f, 16f)); p.Stroke();
                    break;
                case LineIconKind.Flag:
                    Line(p, P(5f, 21.5f), P(5f, 3f));
                    p.BeginPath();
                    p.MoveTo(P(5f, 4f)); p.LineTo(P(19f, 4f)); p.LineTo(P(15.5f, 8.5f));
                    p.LineTo(P(19f, 13f)); p.LineTo(P(5f, 13f));
                    p.Stroke();
                    break;
                case LineIconKind.Lock:
                    // กุญแจ: ตัวกุญแจสี่เหลี่ยมมุมโค้งกับห่วงด้านบน
                    RoundRect(p, P, 5f, 11f, 19f, 21f, 2f, k);
                    p.BeginPath();
                    p.MoveTo(P(8f, 11f));
                    p.LineTo(P(8f, 7.5f));
                    p.BezierCurveTo(P(8f, 2.5f), P(16f, 2.5f), P(16f, 7.5f));
                    p.LineTo(P(16f, 11f));
                    p.Stroke();
                    break;
                case LineIconKind.Info:
                    // วงกลมกับตัว i: จุดด้านบน เส้นตั้งด้านล่าง
                    Circle(p, P(12f, 12f), 9f * k);
                    Dot(p, P(12f, 7.6f), 1.3f * k);
                    Line(p, P(12f, 11f), P(12f, 16.5f));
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

        static void RoundRect(Painter2D p, System.Func<float, float, Vector2> P, float x0, float y0, float x1, float y1, float r, float k, bool fill = false)
        {
            p.BeginPath();
            p.MoveTo(P(x0 + r, y0));
            p.LineTo(P(x1 - r, y0));
            p.ArcTo(P(x1, y0), P(x1, y0 + r), r * k);
            p.LineTo(P(x1, y1 - r));
            p.ArcTo(P(x1, y1), P(x1 - r, y1), r * k);
            p.LineTo(P(x0 + r, y1));
            p.ArcTo(P(x0, y1), P(x0, y1 - r), r * k);
            p.LineTo(P(x0, y0 + r));
            p.ArcTo(P(x0, y0), P(x0 + r, y0), r * k);
            p.ClosePath();
            if (fill) p.Fill();
            p.Stroke();
        }

        static void FilledCircle(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath(); p.Arc(c, r, 0f, 360f); p.ClosePath(); p.Fill(); p.Stroke();
        }

        // Round corners in the path itself, keeping small stars and gear teeth soft at every scale.
        static void RoundedPolygon(Painter2D p, Vector2[] points, float radius)
        {
            p.BeginPath();
            for (int i = 0; i < points.Length; i++)
            {
                var previous = points[(i + points.Length - 1) % points.Length];
                var current = points[i];
                var next = points[(i + 1) % points.Length];
                var before = Vector2.MoveTowards(current, previous, Mathf.Min(radius, Vector2.Distance(current, previous) * 0.25f));
                var after = Vector2.MoveTowards(current, next, Mathf.Min(radius, Vector2.Distance(current, next) * 0.25f));
                if (i == 0) p.MoveTo(before); else p.LineTo(before);
                p.BezierCurveTo(Vector2.Lerp(before, current, 2f / 3f), Vector2.Lerp(after, current, 2f / 3f), after);
            }
            p.ClosePath();
        }

        static void Circle(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.ClosePath();
            p.Stroke();
        }

        void Dot(Painter2D p, Vector2 c, float r)
        {
            p.fillColor = resolvedStyle.color;
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        // จันทร์เสี้ยว: ขอบนอกเป็นวงใหญ่ ขอบในเป็นวงเล็กที่เลื่อนไปทางขวา ต่อกันที่จุดตัดของสองวง
        static void DrawCrescent(Painter2D p, System.Func<float, float, Vector2> P, float k)
        {
            const float c1x = 10.5f, r1 = 8.5f, c2x = 14f, r2 = 7f, cy = 12f;
            const float d = c2x - c1x;
            float a = (r1 * r1 - r2 * r2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(r1 * r1 - a * a);
            float x = c1x + a;
            float outer = Mathf.Atan2(h, a) * Mathf.Rad2Deg;          // มุมจุดตัดจากวงใหญ่
            float inner = Mathf.Atan2(h, x - c2x) * Mathf.Rad2Deg;    // มุมจุดตัดจากวงเล็ก
            p.BeginPath();
            p.MoveTo(P(x, cy - h));
            // วงใหญ่: จากปลายบน อ้อมด้านซ้าย ลงไปปลายล่าง
            p.Arc(P(c1x, cy), r1 * k, -outer, outer, ArcDirection.CounterClockwise);
            // วงเล็ก: จากปลายล่าง อ้อมด้านซ้าย กลับขึ้นปลายบน
            p.Arc(P(c2x, cy), r2 * k, inner, 360f - inner, ArcDirection.Clockwise);
            p.ClosePath();
            p.Stroke();
        }

        // เฟือง 6 ฟันมุมมน เว้นช่องว่างรอบแกนกลางให้อ่านง่ายบนมือถือ
        static void DrawGear(Painter2D p, Vector2 c, float k)
        {
            const int teeth = 6;
            float rOuter = 9.5f * k;
            float rInner = 7.2f * k;
            float step = Mathf.PI * 2f / teeth;
            var points = new Vector2[teeth * 4];
            for (int i = 0; i < teeth; i++)
            {
                float a = i * step - Mathf.PI / 2f;
                Vector2 Pt(float ang, float r) => c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;

                points[i * 4] = Pt(a - step * 0.35f, rInner);
                points[i * 4 + 1] = Pt(a - step * 0.18f, rOuter);
                points[i * 4 + 2] = Pt(a + step * 0.18f, rOuter);
                points[i * 4 + 3] = Pt(a + step * 0.35f, rInner);
            }
            RoundedPolygon(p, points, 0.6f * k);
            p.Fill(); p.Stroke();

            p.BeginPath();
            p.Arc(c, 3f * k, 0f, 360f);
            p.ClosePath();
            p.Stroke();
        }
    }
}
