using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Creation
{
    /// <summary>Vector symbols stay crisp at card and hero sizes, without relying on font glyphs.</summary>
    public class GuidanceIcon : VisualElement
    {
        readonly string _symbol;
        public GuidanceIcon(string symbol)
        {
            _symbol = symbol;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            float scale = Mathf.Min(contentRect.width, contentRect.height) / 32f;
            if (scale <= 0) return;
            Vector2 origin = contentRect.center - Vector2.one * 16f * scale;
            Vector2 P(float x, float y) => origin + new Vector2(x, y) * scale;
            var p = context.painter2D;
            p.strokeColor = resolvedStyle.color;
            p.fillColor = resolvedStyle.color;
            p.lineWidth = 1.8f * scale;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            void Line(params float[] points)
            {
                p.BeginPath(); p.MoveTo(P(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2) p.LineTo(P(points[i], points[i + 1]));
                p.Stroke();
            }
            void Circle(float x, float y, float radius)
            {
                p.BeginPath(); p.Arc(P(x, y), radius * scale, 0, 360); p.ClosePath(); p.Stroke();
            }
            void Curve(float x, float y, float a, float b, float c, float d, float ex, float ey)
            {
                p.BeginPath(); p.MoveTo(P(x, y)); p.BezierCurveTo(P(a, b), P(c, d), P(ex, ey)); p.Stroke();
            }
            switch (_symbol)
            {
                case "blood":
                    p.BeginPath(); p.MoveTo(P(16, 2));
                    p.BezierCurveTo(P(13, 8), P(5, 14), P(5, 21));
                    p.BezierCurveTo(P(5, 34), P(27, 34), P(27, 21));
                    p.BezierCurveTo(P(27, 14), P(19, 8), P(16, 2));
                    p.ClosePath(); p.Fill(); break;
                case "aries":
                    Curve(16, 27, 16, 0, 0, 1, 6, 13);
                    Curve(16, 27, 16, 0, 32, 1, 26, 13); break;
                case "taurus":
                    Circle(16, 20, 8);
                    Curve(6, 4, 6, 16, 26, 16, 26, 4); break;
                case "gemini":
                    Line(10, 6, 10, 26); Line(22, 6, 22, 26);
                    Curve(5, 4, 11, 8, 21, 8, 27, 4);
                    Curve(5, 28, 11, 24, 21, 24, 27, 28); break;
                case "cancer":
                    Circle(9, 12, 4); Circle(23, 21, 4);
                    Curve(5, 12, 5, 1, 22, 3, 27, 8);
                    Curve(27, 21, 27, 32, 10, 30, 5, 25); break;
                case "leo":
                    Circle(8, 23, 5);
                    Curve(12, 20, 26, -6, 3, -1, 15, 14);
                    Curve(15, 14, 33, 34, 22, 31, 27, 23); break;
                case "virgo":
                    Line(5, 25, 5, 8);
                    Curve(5, 12, 5, 4, 12, 4, 12, 12); Line(12, 12, 12, 25);
                    Curve(12, 12, 12, 4, 19, 4, 19, 12); Line(19, 12, 19, 22, 26, 28);
                    Curve(19, 22, 33, 4, 19, 2, 23, 19); break;
                case "libra":
                    Line(4, 26, 28, 26); Line(4, 19, 10, 19);
                    Curve(10, 19, 1, 3, 31, 3, 22, 19); Line(22, 19, 28, 19); break;
                case "scorpio":
                    Line(4, 25, 4, 8);
                    Curve(4, 12, 4, 4, 11, 4, 11, 12); Line(11, 12, 11, 25);
                    Curve(11, 12, 11, 4, 18, 4, 18, 12);
                    Line(18, 12, 18, 22, 28, 22, 25, 18); Line(28, 22, 25, 26); break;
                case "sagittarius":
                    Line(5, 27, 26, 6, 16, 6); Line(26, 6, 26, 16); Line(7, 13, 19, 25); break;
                case "capricorn":
                    Line(3, 9, 8, 6, 12, 23, 17, 8);
                    Curve(17, 8, 20, 2, 24, 6, 20, 19);
                    Curve(20, 19, 32, 9, 32, 31, 21, 25); break;
                case "aquarius":
                    Line(3, 13, 8, 8, 13, 13, 18, 8, 23, 13, 28, 8);
                    Line(3, 24, 8, 19, 13, 24, 18, 19, 23, 24, 28, 19); break;
                case "pisces":
                    Curve(5, 4, 15, 9, 15, 23, 5, 28);
                    Curve(27, 4, 17, 9, 17, 23, 27, 28); Line(5, 16, 27, 16); break;
            }
        }
    }
}
