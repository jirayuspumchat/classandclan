using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.UI
{
    /// <summary>
    /// Ruled paper with occasional pen doodles. Paper is painted once; only the
    /// small doodle elements repaint while a stroke is being drawn.
    /// </summary>
    [UxmlElement]
    public partial class NotebookBackground : VisualElement
    {
        const float DrawSeconds = 1.6f;
        const float HoldSeconds = 1.25f;
        const float FadeSeconds = 0.8f;
        const float CycleSeconds = 5.2f;

        readonly Doodle[] _doodles = { new Doodle(), new Doodle() };
        readonly int[] _cycles = { -1, -1 };
        readonly IVisualElementScheduledItem _animation;
        VisualElement _brand;
        VisualElement _actions;
        float _startedAt;
        float _pausedAt;
        bool _playing;

        public NotebookBackground()
        {
            pickingMode = PickingMode.Ignore;
            foreach (var doodle in _doodles) Add(doodle);
            generateVisualContent += DrawPaper;
            RegisterCallback<GeometryChangedEvent>(_ => LayoutDoodles());
            _animation = schedule.Execute(Tick).Every(33);
            _animation.Pause();
        }

        public void StartDrawing(VisualElement brand, VisualElement actions, bool playIntro)
        {
            _brand = brand;
            _actions = actions;
            _brand.RegisterCallback<GeometryChangedEvent>(_ => LayoutDoodles());
            _actions.RegisterCallback<GeometryChangedEvent>(_ => LayoutDoodles());
            _startedAt = Time.realtimeSinceStartup + (playIntro ? 2.75f : 0.3f);
            _playing = true;
            _animation.Resume();
            LayoutDoodles();
        }

        public void SetPlaying(bool playing)
        {
            if (_playing == playing) return;
            _playing = playing;
            if (playing)
            {
                _startedAt += Time.realtimeSinceStartup - _pausedAt;
                _animation.Resume();
            }
            else
            {
                _pausedAt = Time.realtimeSinceStartup;
                _animation.Pause();
            }
        }

        void DrawPaper(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var p = context.painter2D;
            p.lineWidth = 0.75f;
            p.strokeColor = new Color(0.49f, 0.66f, 0.79f, 0.22f);
            p.BeginPath();
            for (float y = 58f; y < r.height; y += 28f)
            {
                p.MoveTo(new Vector2(0f, y));
                p.LineTo(new Vector2(r.width, y));
            }
            p.Stroke();

            // A second faint rule and a red margin give the page a notebook feel.
            p.strokeColor = new Color(0.76f, 0.43f, 0.43f, 0.25f);
            p.BeginPath();
            p.MoveTo(new Vector2(36f, 0f));
            p.LineTo(new Vector2(36f, r.height));
            p.MoveTo(new Vector2(40f, 0f));
            p.LineTo(new Vector2(40f, r.height));
            p.Stroke();
        }

        void Tick()
        {
            float elapsed = Time.realtimeSinceStartup - _startedAt;
            for (int i = 0; i < _doodles.Length; i++)
            {
                float t = elapsed - i * 2.6f;
                if (t < 0f) continue;
                int cycle = Mathf.FloorToInt(t / CycleSeconds);
                float phase = t - cycle * CycleSeconds;
                if (_cycles[i] != cycle)
                {
                    _cycles[i] = cycle;
                    _doodles[i].SetArtwork((cycle * 2 + i) % Artwork.Length);
                    LayoutDoodles();
                }
                float alpha = 1f - Mathf.SmoothStep(0f, 1f,
                    (phase - DrawSeconds - HoldSeconds) / FadeSeconds);
                _doodles[i].SetFrame(Mathf.Clamp01(phase / DrawSeconds), alpha);
            }
        }

        void LayoutDoodles()
        {
            if (_brand == null || _actions == null || contentRect.width <= 0f) return;
            var title = _brand.Q("game-logo") ?? _brand.Q("title");
            var slogan = _brand.Q("slogan-box");
            if (title == null || slogan == null) return;

            // Use layout coordinates so the title's entrance transform cannot
            // push a doodle into the space reserved for text.
            float brandTop = _brand.ChangeCoordinatesTo(this, Vector2.zero).y;
            float titleTop = brandTop + title.layout.y;
            float sloganBottom = brandTop + slogan.layout.yMax;
            float actionsTop = _actions.ChangeCoordinatesTo(this, Vector2.zero).y;
            float safeTop = Screen.width > 0
                ? (Screen.height - Screen.safeArea.yMax) * contentRect.width / Screen.width : 0f;
            Place(0, safeTop + 18f, titleTop - 16f);
            Place(1, sloganBottom + 10f, actionsTop - 14f);
        }

        void Place(int index, float top, float bottom)
        {
            var doodle = _doodles[index];
            float size = Mathf.Min(94f, bottom - top, contentRect.width - 92f);
            // On short screens there may be no free band between the text and
            // buttons. Omit that doodle instead of drawing across the menu.
            doodle.style.display = size >= 40f ? DisplayStyle.Flex : DisplayStyle.None;
            if (size < 40f) return;
            float side = (_cycles[index] + index) % 2 == 0 ? 0.78f : 0.18f;
            float left = Mathf.Lerp(52f, contentRect.width - size - 20f, side);
            doodle.style.left = left;
            doodle.style.top = top + (bottom - top - size) * 0.5f;
            doodle.style.width = size;
            doodle.style.height = size;
        }

        sealed class Doodle : VisualElement
        {
            Sketch _sketch;
            float _progress;
            float _alpha;

            public Doodle()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.opacity = 0f;
                generateVisualContent += Draw;
            }

            public void SetArtwork(int index)
            {
                _sketch = Artwork[index];
                MarkDirtyRepaint();
            }

            public void SetFrame(float progress, float alpha)
            {
                if (!Mathf.Approximately(_alpha, alpha))
                {
                    _alpha = alpha;
                    style.opacity = alpha;
                }
                if (Mathf.Approximately(_progress, progress)) return;
                _progress = progress;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                if (_sketch == null || _progress <= 0f) return;
                float scale = Mathf.Min(contentRect.width, contentRect.height) / 100f;
                if (scale <= 0f) return;
                var p = context.painter2D;
                p.strokeColor = new Color(0.35f, 0.40f, 0.49f, 0.48f);
                p.lineWidth = 1.65f;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                float remaining = _sketch.Length * _progress;
                foreach (var stroke in _sketch.Strokes)
                {
                    if (remaining <= 0f) break;
                    p.BeginPath();
                    p.MoveTo(stroke[0] * scale);
                    for (int i = 1; i < stroke.Length; i++)
                    {
                        float length = Vector2.Distance(stroke[i - 1], stroke[i]);
                        if (length <= 0f) continue;
                        p.LineTo(Vector2.Lerp(stroke[i - 1], stroke[i],
                            Mathf.Clamp01(remaining / length)) * scale);
                        remaining -= length;
                        if (remaining <= 0f) break;
                    }
                    p.Stroke();
                }
            }
        }

        // Curves are sampled once, so the pen can reveal each stroke by length
        // without allocating paths or approximating curves every frame.
        sealed class Sketch
        {
            public readonly List<Vector2[]> Strokes = new List<Vector2[]>();
            public float Length { get; private set; }

            public Sketch Line(params float[] xy)
            {
                var points = new Vector2[xy.Length / 2];
                for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
                return Add(points);
            }

            public Sketch Curve(float x, float y, float ax, float ay, float bx, float by, float ex, float ey)
            {
                var points = new Vector2[21];
                var a = new Vector2(x, y); var b = new Vector2(ax, ay);
                var c = new Vector2(bx, by); var d = new Vector2(ex, ey);
                for (int i = 0; i < points.Length; i++)
                {
                    float t = i / 20f, u = 1f - t;
                    points[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
                }
                return Add(points);
            }

            public Sketch Oval(float x, float y, float rx, float ry)
            {
                var points = new Vector2[49];
                for (int i = 0; i < points.Length; i++)
                {
                    float angle = i / 48f * Mathf.PI * 2f;
                    points[i] = new Vector2(x + Mathf.Cos(angle) * rx, y + Mathf.Sin(angle) * ry);
                }
                return Add(points);
            }

            Sketch Add(Vector2[] points)
            {
                Strokes.Add(points);
                for (int i = 1; i < points.Length; i++) Length += Vector2.Distance(points[i - 1], points[i]);
                return this;
            }
        }

        static readonly Sketch[] Artwork =
        {
            // Paper plane and a looping flight trail.
            new Sketch().Line(19, 36, 85, 15, 62, 70, 48, 49, 19, 36)
                .Line(48, 49, 85, 15).Line(48, 49, 44, 65, 54, 58)
                .Curve(37, 70, 8, 52, 6, 94, 30, 87).Curve(30, 87, 47, 80, 21, 73, 13, 92)
                .Line(77, 77, 77, 87).Line(72, 82, 82, 82),
            // An open exercise book, with little handwritten lines.
            new Sketch().Curve(49, 32, 36, 20, 21, 22, 13, 25)
                .Line(13, 25, 15, 72).Curve(15, 72, 28, 67, 40, 71, 50, 79)
                .Curve(50, 79, 60, 69, 74, 66, 87, 70).Line(87, 70, 86, 24)
                .Curve(86, 24, 72, 21, 61, 24, 49, 32).Line(49, 32, 50, 79)
                .Curve(23, 39, 30, 37, 35, 39, 41, 42).Line(23, 49, 41, 52)
                .Line(24, 59, 39, 62).Line(59, 41, 76, 37).Line(59, 51, 76, 47)
                .Line(60, 61, 75, 57).Line(71, 13, 74, 5, 77, 13, 85, 16, 77, 19),
            // A sleepy cartoon cat.
            new Sketch().Line(23, 42, 21, 14, 40, 29)
                .Curve(40, 29, 47, 26, 57, 26, 64, 30).Line(64, 30, 80, 15, 78, 44)
                .Curve(78, 44, 96, 82, 10, 88, 23, 42)
                .Curve(33, 49, 36, 44, 40, 44, 43, 49)
                .Curve(58, 49, 61, 44, 65, 44, 68, 49)
                .Line(47, 56, 53, 56, 50, 59, 47, 56)
                .Curve(50, 59, 51, 67, 40, 64, 43, 61)
                .Curve(50, 59, 50, 67, 60, 64, 58, 61)
                .Line(16, 54, 32, 57).Line(16, 64, 31, 62)
                .Line(70, 57, 86, 53).Line(71, 63, 87, 65),
            // A pencil, a scribble, and a small sparkle.
            new Sketch().Line(27, 65, 62, 18, 75, 28, 40, 75, 22, 83, 27, 65)
                .Line(27, 65, 40, 75).Line(33, 69, 68, 22).Line(22, 83, 25, 75)
                .Curve(62, 18, 71, 4, 86, 15, 75, 28).Line(58, 23, 71, 33)
                .Curve(44, 86, 58, 72, 48, 99, 67, 84).Curve(67, 84, 78, 74, 70, 90, 87, 80)
                .Line(19, 24, 22, 16, 25, 24, 33, 27, 25, 30, 22, 38, 19, 30, 11, 27, 19, 24),
            // A ringed planet and stars, doodled in the margin.
            new Sketch().Oval(50, 49, 24, 25)
                .Curve(28, 41, -7, 57, 9, 82, 60, 61)
                .Curve(60, 61, 106, 42, 94, 23, 73, 34)
                .Curve(25, 63, 39, 64, 61, 54, 74, 44)
                .Line(15, 19, 18, 11, 21, 19, 29, 22, 21, 25, 18, 33, 15, 25, 7, 22, 15, 19)
                .Line(80, 74, 80, 86).Line(74, 80, 86, 80).Oval(65, 15, 2, 2),
            // A happy flower.
            new Sketch().Curve(49, 66, 54, 78, 46, 86, 51, 95)
                .Curve(51, 85, 26, 84, 27, 70, 51, 85)
                .Curve(51, 78, 74, 62, 80, 80, 51, 85)
                .Curve(39, 27, 23, 5, 61, 1, 61, 24)
                .Curve(61, 24, 87, 8, 99, 46, 73, 46)
                .Curve(73, 46, 99, 65, 64, 89, 58, 65)
                .Curve(58, 65, 42, 89, 15, 64, 34, 52)
                .Curve(34, 52, 8, 45, 18, 16, 39, 27)
                .Oval(52, 44, 20, 21).Line(44, 40, 44, 43).Line(59, 40, 59, 43)
                .Curve(44, 51, 48, 57, 56, 57, 61, 49)
        };
    }
}
