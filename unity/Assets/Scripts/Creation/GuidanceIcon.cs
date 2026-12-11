using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Creation
{
    /// <summary>ไอคอนราศีและกรุ๊ปเลือดสไตล์ Duolingo Cozy Flat Solid (ทรงโค้งมนอวบ สี Solid Color ไร้ Gradient)</summary>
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
            var main = resolvedStyle.color;
            float lum = 0.299f * main.r + 0.587f * main.g + 0.114f * main.b;
            var light = lum >= 0.72f
                ? new Color(main.r, main.g, main.b, main.a * 0.65f)
                : new Color(Mathf.Lerp(main.r, 1f, 0.40f), Mathf.Lerp(main.g, 1f, 0.40f), Mathf.Lerp(main.b, 1f, 0.40f), main.a);
            var soft = lum >= 0.72f
                ? new Color(0.08f, 0.12f, 0.20f, main.a * 0.74f)
                : new Color(Mathf.Lerp(main.r, 1f, 0.84f), Mathf.Lerp(main.g, 1f, 0.84f), Mathf.Lerp(main.b, 1f, 0.84f), main.a);

            p.strokeColor = main;
            p.fillColor = main;
            p.lineWidth = 3.2f * scale;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            void Line(Color c, params float[] points)
            {
                p.strokeColor = c;
                p.BeginPath(); p.MoveTo(P(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2) p.LineTo(P(points[i], points[i + 1]));
                p.Stroke();
            }
            void FillRing(float x, float y, float radius)
            {
                p.fillColor = main;
                p.BeginPath(); p.Arc(P(x, y), (radius + 1.5f) * scale, 0, 360); p.ClosePath(); p.Fill();
                p.fillColor = soft;
                p.BeginPath(); p.Arc(P(x, y), Mathf.Max(1.5f, radius - 1.6f) * scale, 0, 360); p.ClosePath(); p.Fill();
            }
            void Curve(Color c, float x, float y, float a, float b, float d1, float d2, float ex, float ey)
            {
                p.strokeColor = c;
                p.BeginPath(); p.MoveTo(P(x, y)); p.BezierCurveTo(P(a, b), P(d1, d2), P(ex, ey)); p.Stroke();
            }

            switch (_symbol)
            {
                case "blood":
                    p.fillColor = main;
                    p.BeginPath(); p.MoveTo(P(16, 2.4f));
                    p.BezierCurveTo(P(13.2f, 8.2f), P(5.2f, 14.2f), P(5.2f, 20.8f));
                    p.BezierCurveTo(P(5.2f, 32.8f), P(26.8f, 32.8f), P(26.8f, 20.8f));
                    p.BezierCurveTo(P(26.8f, 14.2f), P(18.8f, 8.2f), P(16, 2.4f));
                    p.ClosePath(); p.Fill();
                    p.lineWidth = 2.6f * scale;
                    Curve(light, 10.6f, 22.8f, 9.6f, 19.6f, 10.4f, 16.4f, 12.6f, 13.8f);
                    break;
                case "aries":
                    Curve(light, 16, 27, 16, 2, 32, 2, 26, 13);
                    Curve(main, 16, 27, 16, 2, 0, 2, 6, 13);
                    break;
                case "taurus":
                    Curve(light, 6, 4.5f, 6, 15.5f, 26, 15.5f, 26, 4.5f);
                    FillRing(16, 20.5f, 7.2f);
                    break;
                case "gemini":
                    Line(light, 10.5f, 6.5f, 10.5f, 25.5f);
                    Line(light, 21.5f, 6.5f, 21.5f, 25.5f);
                    Curve(main, 5, 4.5f, 11, 8.5f, 21, 8.5f, 27, 4.5f);
                    Curve(main, 5, 27.5f, 11, 23.5f, 21, 23.5f, 27, 27.5f);
                    break;
                case "cancer":
                    Curve(main, 5.2f, 12, 5.2f, 1.8f, 22, 3.2f, 26.8f, 8.4f);
                    Curve(light, 26.8f, 20.6f, 26.8f, 30.8f, 10, 29.4f, 5.2f, 24.2f);
                    FillRing(9.2f, 12, 4.0f);
                    FillRing(22.8f, 20.6f, 4.0f);
                    break;
                case "leo":
                    Curve(main, 12, 20, 26, -5, 3, 0, 15, 14);
                    Curve(light, 15, 14, 32, 33, 22, 31, 26.8f, 23);
                    FillRing(8.2f, 22.8f, 4.8f);
                    break;
                case "virgo":
                    Line(main, 5.2f, 25, 5.2f, 8.2f);
                    Curve(main, 5.2f, 12, 5.2f, 4.5f, 12, 4.5f, 12, 12); Line(main, 12, 12, 12, 25);
                    Curve(main, 12, 12, 12, 4.5f, 18.8f, 4.5f, 18.8f, 12); Line(main, 18.8f, 12, 18.8f, 21.8f, 25.8f, 27.6f);
                    Curve(light, 18.8f, 21.8f, 32.5f, 4.5f, 18.8f, 2.5f, 22.8f, 19);
                    break;
                case "libra":
                    Line(light, 4.5f, 26, 27.5f, 26);
                    Line(main, 4.5f, 19, 10, 19);
                    Curve(main, 10, 19, 1.5f, 3.5f, 30.5f, 3.5f, 22, 19);
                    Line(main, 22, 19, 27.5f, 19);
                    break;
                case "scorpio":
                    Line(main, 4.4f, 24.8f, 4.4f, 8.2f);
                    Curve(main, 4.4f, 12, 4.4f, 4.5f, 11.2f, 4.5f, 11.2f, 12); Line(main, 11.2f, 12, 11.2f, 24.8f);
                    Curve(main, 11.2f, 12, 11.2f, 4.5f, 18, 4.5f, 18, 12);
                    Line(main, 18, 12, 18, 22, 27.5f, 22);
                    Line(light, 24.2f, 18, 27.8f, 22, 24.2f, 26);
                    break;
                case "sagittarius":
                    Line(light, 7.5f, 13.5f, 18.5f, 24.5f);
                    Line(main, 5.2f, 26.8f, 25.8f, 6.2f);
                    Line(main, 16, 6.2f, 25.8f, 6.2f, 25.8f, 16);
                    break;
                case "capricorn":
                    Line(main, 3.6f, 9.2f, 8.2f, 6.2f, 12.2f, 23, 17, 8.2f);
                    Curve(main, 17, 8.2f, 20, 2.5f, 24, 6.2f, 20, 19);
                    Curve(light, 20, 19, 31.5f, 9.5f, 31.5f, 30.5f, 21, 25);
                    break;
                case "aquarius":
                    Line(main, 3.5f, 13, 8.5f, 8.2f, 13.5f, 13, 18.5f, 8.2f, 23.5f, 13, 28.5f, 8.2f);
                    Line(light, 3.5f, 23.8f, 8.5f, 19, 13.5f, 23.8f, 18.5f, 19, 23.5f, 23.8f, 28.5f, 19);
                    break;
                case "pisces":
                    Line(light, 5.5f, 16, 26.5f, 16);
                    Curve(main, 5.5f, 4.5f, 15, 9.5f, 15, 22.5f, 5.5f, 27.5f);
                    Curve(main, 26.5f, 4.5f, 17, 9.5f, 17, 22.5f, 26.5f, 27.5f);
                    break;
            }
        }
    }
}
