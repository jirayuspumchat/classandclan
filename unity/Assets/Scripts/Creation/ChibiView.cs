using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// ตัวละครชิบิครึ่งตัว วาดด้วยเวกเตอร์ (Painter2D) แยกชั้น บนตาราง 200 x 200
    /// เป็นภาพชั่วคราวจนกว่าจะมีภาพวาดจริง (#222) · HeadOnly = ครอปเฉพาะหัว ใช้ในวงกลมรูปตัวละคร
    /// </summary>
    public class ChibiView : VisualElement
    {
        CharacterData _data;
        bool _blink;
        float _nextBlink;
        float _breathStart;

        public bool HeadOnly { get; set; }
        /// <summary>ภาพตัวอย่างทรงผมในช่องเลือก: ครอปกว้างพอเห็นทั้งทรง (จุกเหนือหัว เปียข้างหัว) ไม่ขยับ ไม่กะพริบ</summary>
        public bool HairTile { get; set; }
        /// <summary>ภาพตัวอย่างส่วนใบหน้าในช่องเลือก: ซูมเข้าพื้นที่นี้ในตาราง 200 x 200 (ไม่ย่อตามส่วนสูง) · null = ไม่ซูม</summary>
        public Rect? Crop { get; set; }
        public bool Animate { get; set; } = true;

        // เส้นขอบบางเท่ากันทุกชิ้น สีมาจากสีของชิ้นนั้นเอง (ไม่ใช้เส้นดำ)
        const float LineW = 1.1f;

        static Color LineOf(Color fill)
        {
            Color.RGBToHSV(fill, out float h, out float s, out float v);
            // ขาวและเทา: เส้นเทาอมฟ้าอ่อน
            if (s < 0.08f) return Color.HSVToRGB(0.6f, 0.14f, Mathf.Max(0.22f, v * 0.74f));
            return Color.HSVToRGB(Mathf.Repeat(h - 0.015f, 1f), Mathf.Clamp01(s + 0.18f), v * 0.62f);
        }

        public ChibiView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            _nextBlink = Time.realtimeSinceStartup + 4f;
            _breathStart = Time.realtimeSinceStartup;
            schedule.Execute(Tick).Every(33);
        }

        public CharacterData Data
        {
            get => _data;
            set
            {
                _data = value;
                MarkDirtyRepaint();
            }
        }

        public void Redraw() => MarkDirtyRepaint();

        // กะพริบตาทุก 3–5 วินาที และหายใจเบา ๆ
        void Tick()
        {
            if (!Animate || panel == null) return;
            float now = Time.realtimeSinceStartup;
            if (!_blink && now >= _nextBlink)
            {
                _blink = true;
                MarkDirtyRepaint();
            }
            else if (_blink && now >= _nextBlink + 0.12f)
            {
                _blink = false;
                _nextBlink = now + Random.Range(3f, 5f);
                MarkDirtyRepaint();
            }
            if (!HeadOnly)
            {
                float y = Mathf.Sin((now - _breathStart) * 1.6f) * 1.2f;
                style.translate = new Translate(0, y);
            }
        }

        // ---------- วาด ----------

        Painter2D _p;
        Vector2 _o;
        float _k;
        float _heightScale = 1f;

        // Keep one camera and a fixed lower anchor: shorter characters no longer auto-fit
        // back to the same apparent height. Portraits retain their own framing.
        Vector2 P(float x, float y) => _o + new Vector2(100f + (x - 100f) * _heightScale,
            206f + (y - 206f) * _heightScale) * _k;
        float S(float v) => v * _k * _heightScale;

        void Draw(MeshGenerationContext ctx)
        {
            if (_data == null) return;
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            _heightScale = HeadOnly || Crop.HasValue ? 1f : _data.HeightCm / (float)C.HeightMaxCm;

            // พื้นที่ที่จะแสดงในตาราง 200 x 200
            Rect view = Crop.HasValue
                ? Crop.Value
                : HairTile
                ? new Rect(22, 0, 156, 156)
                : HeadOnly
                    ? (C.ShortStudentHair.Contains(_data.hair) ? new Rect(26, 0, 148, 148) : new Rect(34, 14, 132, 132))
                    : new Rect(0, 0, 200, 200);
            _k = Mathf.Min(r.width / view.width, r.height / view.height);
            _o = new Vector2(r.x + (r.width - view.width * _k) / 2f, r.y + (r.height - view.height * _k) / 2f) - view.position * _k;
            _p = ctx.painter2D;
            _p.lineJoin = LineJoin.Round;
            _p.lineCap = LineCap.Round;

            var d = _data;
            var L = d.looks;
            bool hijab = d.head == "hijab";
            bool patka = d.head == "patka";
            bool hideHair = hijab || patka;

            float cx = 100f, cy = 84f;
            float hw = 50f + L.Get("faceWidth") * 12f;
            float top = cy - 64f;
            float chinY = cy + 50f + L.Get("chin") * 8f;

            Color skin = SkinColor(L.Get("skinTone"), L.Get("skinWarm"));
            Color hair = HairColor(d.hairColor);
            Color browBase = hideHair ? Hex("#3B2A20") : hair;
            // เปลือกตาโทนเดียวกับผม
            Color lid = Color.Lerp(browBase, Hex("#3A2620"), 0.5f);
            // ครึ่งความกว้างคอ ตามรูปหน้าและรูปร่าง ปกเสื้อกับสร้อยยึดตามนี้
            float nw = 9f + L.Get("chubby") * 5.5f + L.Get("faceWidth") * 1.5f;

            ReadHairTune(d);
            if (!hideHair) HairBack(d.hair, hair, cx, cy, hw, top);

            // คอ
            Fill(skin, () => RoundRect(cx - nw, chinY - 12, nw * 2, 170 - chinY + 12, 6));
            Body(d, skin, cx, nw);
            Necklace(d.neck, cx, nw, FitUniform(d, cx, nw).top);
            if (hijab) HijabDrape(cx, cy, hw, top);

            // หู
            if (!hijab)
            {
                foreach (int side in new[] { -1, 1 })
                    Fill(skin, () => Ellipse(cx + side * (hw - 1), cy + 12, 8, 10, 0));
                Earrings(d.ears, cx, cy, hw);
            }

            // หน้า
            Fill(skin, () => FacePath(cx, cy, hw, top, chinY, L.Get("chin"), L.Get("cheek")));
            if (hijab) HijabFrame(cx, cy, hw, top, chinY);

            Marks(L, cx, cy, hw);
            Eyes(L, skin, lid, Hex(C.EyeHex(d.eyeColor)), cx, cy);
            Brows(L, hideHair ? browBase : Darken(hair, 0.15f), cx, cy);
            Nose(L, skin, cx, cy);
            Mouth(L, skin, PaletteColor(C.LipColors, d.lipColor, "#D9777F"), cx, cy);
            Glasses(d.glasses, L, cx, cy);

            if (!hideHair) HairFront(d.hair, hair, cx, cy, hw, top);
            Headwear(d.head, cx, cy, hw, top);
        }

        // ---------- ผิวและผม ----------

        static readonly Color[] SkinRamp =
            { Hex("#FFE4D3"), Hex("#F7CBAA"), Hex("#E5AA83"), Hex("#C98B62"), Hex("#9A6443"), Hex("#6E452E") };

        static Color SkinColor(float tone, float warm)
        {
            float t = tone * (SkinRamp.Length - 1);
            int i = Mathf.Min(SkinRamp.Length - 2, (int)t);
            Color c = Color.Lerp(SkinRamp[i], SkinRamp[i + 1], t - i);
            float w = (warm - 0.5f) * 0.3f;
            return w >= 0 ? Color.Lerp(c, Hex("#F2C46B"), w) : Color.Lerp(c, Hex("#F4A3A8"), -w);
        }

        // id ในตารางสีผม หรือรหัสสี "#RRGGBB" ที่ผู้เล่นกำหนดเอง
        static Color HairColor(string id)
        {
            if (!string.IsNullOrEmpty(id) && id[0] == '#' && ColorUtility.TryParseHtmlString(id, out var custom)) return custom;
            var h = C.HairColors.FirstOrDefault(x => x.id == id);
            return Hex(h.hex ?? "#1F1A17");
        }

        // สีกับขนาดของเครื่องประดับและเสื้อกันหนาวที่ผู้เล่นปรับ (#257) · ขนาด 0.5 = เท่าเดิม ช่วง 0.7–1.3 เท่า
        Color ItemCol(string slot, string id) => Hex(C.ItemHex(_data.ItemColor(slot, id)));
        float ItemK(string slot, string id) => 0.7f + _data.ItemSize(slot, id) * 0.6f;

        // สีจากรายการสีใน CreationCatalog (สีตา สีริมฝีปาก) · ไม่เจอ id ใช้สีสำรอง
        static Color PaletteColor((string id, string hex, bool breaksRule)[] items, string id, string fallback)
        {
            var c = items.FirstOrDefault(x => x.id == id);
            return Hex(c.hex ?? fallback);
        }

        // ---------- ตัว ----------

        // All garment pieces share these anchors: changing the build cannot detach cuffs or arms.
        struct UniformFit
        {
            public float cx, neck, chest, shoulder, hem, top, bottom, arm, puff;
        }

        UniformFit FitUniform(CharacterData d, float cx, float nw)
        {
            bool blouse = d.shirt.StartsWith("sailor");
            float weight = d.looks.Get("chubby"), shoulders = d.looks.Get("shoulders");
            float chest = 24f + shoulders * 14f + weight * 24f + (blouse ? 1.5f : 0);
            float top = 152f + d.looks.Get("chin") * 8f;
            return new UniformFit
            {
                cx = cx, neck = nw, chest = chest, shoulder = chest + 8f,
                hem = chest - 3f + weight * 11f, top = top,
                bottom = top + 53f + d.looks.Get("height") * 5f,
                // Enough upper-arm volume at preview scale; muscular shoulders also
                // contribute independently of body fat. Cuffs use this same width.
                arm = 11f + weight * 10f + shoulders * 3f, puff = blouse ? 3.5f : 0.5f,
            };
        }

        void Body(CharacterData d, Color skin, float cx, float nw)
        {
            UniformFit f = FitUniform(d, cx, nw);
            bool blouse = d.shirt.StartsWith("sailor");
            bool longSleeve = d.shirt.EndsWith("_long");
            bool outerwear = d.sweater != "none";
            Color cloth = Hex("#FEFEFF"), seam = Hex("#9DAABC"), navy = Hex("#243958");

            // Arms begin inside the final cuff. The torso never covers the whole arm width.
            float cuff = f.top + (longSleeve || outerwear ? 48f : 29f);
            foreach (int side in new[] { -1, 1 })
            {
                int s = side;
                Fill(skin, () => ArmPath(f, s, cuff));
            }
            Fill(cloth, () => UniformTorso(f, longSleeve));

            // Only the folded cuff is outlined; the shoulder and sleeve share one silhouette.
            foreach (int side in new[] { -1, 1 })
            {
                int s = side;
                SleeveCuff(f, s, longSleeve, seam, 0);
            }

            if (blouse)
            {
                // Loose school blouse: broad sailor collar, rounded sleeves and a navy neck ribbon.
                foreach (int side in new[] { -1, 1 })
                {
                    int s = side;
                    float edge = Mathf.Min(f.shoulder - 6, nw + 18);
                    Fill(cloth, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx + s * nw, f.top - 3));
                        _p.QuadraticCurveTo(P(cx + s * (nw + 9), f.top - 1), P(cx + s * edge, f.top + 7));
                        _p.LineTo(P(cx + s * (edge - 3), f.top + 18));
                        _p.LineTo(P(cx + s * 3, f.top + 24));
                        _p.QuadraticCurveTo(P(cx + s * 7, f.top + 10), P(cx + s * nw, f.top - 3));
                    });
                    Line(navy, 0.9f, P(cx + s * (edge - 4), f.top + 9), P(cx + s * (edge - 6), f.top + 15));
                    Line(navy, 0.9f, P(cx + s * (edge - 6), f.top + 15), P(cx + s * 6, f.top + 21));
                    Fill(navy, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx, f.top + 24));
                        _p.QuadraticCurveTo(P(cx + s * 7, f.top + 18), P(cx + s * 12, f.top + 22));
                        _p.QuadraticCurveTo(P(cx + s * 13, f.top + 28), P(cx + s * 10, f.top + 30));
                        _p.QuadraticCurveTo(P(cx + s * 4, f.top + 29), P(cx, f.top + 24));
                    });
                }
                Fill(navy, () => RoundRect(cx - 2.5f, f.top + 22, 5, 6, 2));
                Line(navy, 2f, P(cx - 1, f.top + 28), P(cx - 4, f.top + 36));
                Line(navy, 2f, P(cx + 1, f.top + 28), P(cx + 4, f.top + 36));
            }
            else
            {
                // Straight school shirt: pointed collar, button placket and a separate chest pocket.
                Line(seam, 0.8f, P(cx - 1.6f, f.top + 16), P(cx - 1.6f, f.bottom));
                Line(seam, 0.55f, P(cx + 2.2f, f.top + 16), P(cx + 2.2f, f.bottom));
                for (int i = 0; i < 3; i++)
                    Fill(seam, () => Ellipse(cx + 0.3f, f.top + 23 + i * 11, 0.85f, 0.85f, 0), false);
                foreach (int side in new[] { -1, 1 })
                {
                    int s = side;
                    Fill(cloth, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx + s * nw, f.top - 3));
                        _p.LineTo(P(cx + s * (nw + 8), f.top + 5));
                        _p.LineTo(P(cx + s * 7, f.top + 17));
                        _p.LineTo(P(cx + s * 2, f.top + 9));
                        _p.LineTo(P(cx + s * nw, f.top - 3));
                    });
                }
                float pocketX = cx + Mathf.Lerp(nw + 10, f.chest - 9, 0.5f);
                _p.strokeColor = seam;
                _p.lineWidth = S(0.7f);
                _p.BeginPath();
                _p.MoveTo(P(pocketX - 6, f.top + 24));
                _p.LineTo(P(pocketX - 5, f.top + 35));
                _p.QuadraticCurveTo(P(pocketX, f.top + 39), P(pocketX + 5, f.top + 35));
                _p.LineTo(P(pocketX + 6, f.top + 24));
                _p.Stroke();
                Line(seam, 0.8f, P(pocketX - 6, f.top + 24), P(pocketX + 6, f.top + 24));
                Line(Hex("#3E63DD"), 1.2f, P(pocketX - 4, f.top + 20), P(pocketX - 1, f.top + 20));
                Line(Hex("#3E63DD"), 1.2f, P(pocketX + 1, f.top + 20), P(pocketX + 4, f.top + 20));
            }
            Sweater(d.sweater, f);
        }

        void ArmPath(UniformFit f, int side, float cuff)
        {
            Vector2 A(float x, float y) => P(f.cx + side * x, y);
            float center = f.chest + 3.5f + f.arm * 0.5f, half = f.arm * 0.5f;
            _p.BeginPath();
            _p.MoveTo(A(center - half, cuff - 4));
            _p.LineTo(A(center + half, cuff - 4));
            // Relaxed arms descend slightly inward, rather than flaring out past the sleeves.
            _p.BezierCurveTo(A(center + half, cuff + 8), A(center + half - 1, f.bottom + 4), A(center + half - 2, f.bottom + 12));
            _p.QuadraticCurveTo(A(center - 1, f.bottom + 17), A(center - half - 1, f.bottom + 12));
            _p.BezierCurveTo(A(center - half - 2, f.bottom + 4), A(center - half, cuff + 8), A(center - half, cuff - 4));
        }

        void SleeveCuff(UniformFit f, int side, bool longSleeve, Color seam, float ease)
        {
            float y = f.top + (longSleeve ? 48 : 29);
            _p.strokeColor = seam;
            _p.lineWidth = S(0.6f);
            _p.BeginPath();
            float outer = f.chest + f.arm + 6 + ease;
            _p.MoveTo(P(f.cx + side * (f.chest + 1 + ease), y + 0.5f));
            _p.QuadraticCurveTo(P(f.cx + side * ((f.chest + 1 + ease + outer) * 0.5f), y - 0.5f), P(f.cx + side * outer, y - 2.5f));
            _p.Stroke();
        }

        // Walk from the underarm around the cuff and shoulder to the neckline.
        // Reversing this exact path gives the other half without layering closed sleeve shapes.
        void UniformSide(UniformFit f, int side, bool longSleeve, bool toNeck)
        {
            Vector2 A(float x, float y) => P(f.cx + side * x, y);
            float cuff = f.top + (longSleeve ? 48 : 29);
            float outer = f.chest + f.arm + 6;
            if (toNeck)
            {
                _p.QuadraticCurveTo(A(f.chest, cuff - 6), A(f.chest + 1, cuff + 3));
                _p.QuadraticCurveTo(A((f.chest + 1 + outer) * 0.5f, cuff + 2), A(outer, cuff));
                _p.BezierCurveTo(A(outer + f.puff * 0.35f, f.top + 16), A(f.shoulder + f.puff, f.top + 9), A(f.shoulder, f.top + 7));
                _p.QuadraticCurveTo(A(f.neck + 10, f.top), A(f.neck, f.top - 3));
            }
            else
            {
                _p.QuadraticCurveTo(A(f.neck + 10, f.top), A(f.shoulder, f.top + 7));
                _p.BezierCurveTo(A(f.shoulder + f.puff, f.top + 9), A(outer + f.puff * 0.35f, f.top + 16), A(outer, cuff));
                _p.QuadraticCurveTo(A((f.chest + 1 + outer) * 0.5f, cuff + 2), A(f.chest + 1, cuff + 3));
                _p.QuadraticCurveTo(A(f.chest, cuff - 6), A(f.chest - 1, f.top + 27));
            }
        }

        void UniformTorso(UniformFit f, bool longSleeve)
        {
            _p.BeginPath();
            _p.MoveTo(P(f.cx - f.hem, f.bottom));
            _p.BezierCurveTo(P(f.cx - f.chest - 1, f.top + 42), P(f.cx - f.chest + 1, f.top + 35), P(f.cx - f.chest + 1, f.top + 27));
            UniformSide(f, -1, longSleeve, true);
            _p.QuadraticCurveTo(P(f.cx, f.top + 11), P(f.cx + f.neck, f.top - 3));
            UniformSide(f, 1, longSleeve, false);
            _p.BezierCurveTo(P(f.cx + f.chest - 1, f.top + 35), P(f.cx + f.chest + 1, f.top + 42), P(f.cx + f.hem, f.bottom));
            _p.QuadraticCurveTo(P(f.cx, f.bottom + 3), P(f.cx - f.hem, f.bottom));
        }

        void Sweater(string id, UniformFit fit)
        {
            if (id == "none") return;
            Color c = ItemCol("sweater", id);
            // ขนาด = ความหลวมของเสื้อ: ค่ากลางห่างจากเสื้อนักเรียน 2.5 เท่าเดิม
            float loose = 2.5f + (_data.ItemSize("sweater", id) - 0.5f) * 6f;
            UniformFit f = fit;
            f.chest += loose; f.shoulder += loose; f.hem += loose; f.puff = 1;
            if (id == "hoodie") Fill(c, () => Ellipse(f.cx, f.top + 1, f.neck + 17, 13, 0));
            if (id == "cardigan" || id == "track_jacket")
            {
                foreach (int side in new[] { -1, 1 })
                {
                    int s = side;
                    Vector2 A(float x, float y) => P(f.cx + s * x, y);
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(A(f.neck, f.top - 3));
                        UniformSide(f, s, true, false);
                        _p.BezierCurveTo(A(f.chest - 1, f.top + 35), A(f.chest + 1, f.top + 42), A(f.hem, f.bottom));
                        _p.LineTo(A(3, f.bottom));
                        _p.LineTo(A(3, f.top + (id == "cardigan" ? 32 : 22)));
                        _p.LineTo(A(f.neck, f.top - 3));
                    });
                }
                if (id == "cardigan")
                    for (int i = 0; i < 3; i++) Fill(Hex("#C9CED6"), () => Ellipse(f.cx + 5, f.top + 36 + i * 9, 1.2f, 1.2f, 0), false);
                else
                    foreach (int side in new[] { -1, 1 })
                        Line(Color.white, 1.8f, P(f.cx + side * (f.chest + 8), f.top + 15), P(f.cx + side * (f.chest + 10), f.top + 43));
            }
            else
            {
                Fill(c, () => UniformTorso(f, true));
                _p.strokeColor = Darken(c, 0.16f);
                _p.lineWidth = S(3);
                _p.BeginPath();
                _p.MoveTo(P(f.cx - f.neck, f.top - 1));
                _p.QuadraticCurveTo(P(f.cx, f.top + 12), P(f.cx + f.neck, f.top - 1));
                _p.Stroke();
                if (id == "hoodie")
                {
                    foreach (int side in new[] { -1, 1 })
                        Line(Hex("#E5E7EB"), 1.2f, P(f.cx + side * (f.neck - 2), f.top + 8), P(f.cx + side * (f.neck - 1), f.top + 25));
                    Fill(Darken(c, 0.1f), () => RoundRect(f.cx - f.chest * 0.52f, f.top + 34, f.chest * 1.04f, 17, 6));
                }
            }
            foreach (int side in new[] { -1, 1 }) SleeveCuff(f, side, true, LineOf(c), 0);
        }

        void Necklace(string id, float cx, float nw, float shirtTop)
        {
            if (id == "none") return;
            float dy = shirtTop - 156f;
            Color chain = ItemCol("neck", id);
            float k = ItemK("neck", id);   // ขนาดจี้ (ลูกประคำ: ขนาดเม็ด)
            if (id == "mala")
            {
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f;
                    float x = Mathf.Lerp(cx - nw - 3, cx + nw + 3, t);
                    float y = 156 + dy + Mathf.Sin(t * Mathf.PI) * 18;
                    Fill(chain, () => Ellipse(x, y, 2.2f * k, 2.2f * k, 0), false);
                }
                return;
            }
            _p.strokeColor = chain;
            _p.lineWidth = S(1.2f);
            _p.BeginPath();
            _p.MoveTo(P(cx - nw - 2, 154 + dy));
            _p.QuadraticCurveTo(P(cx, 180 + dy), P(cx + nw + 2, 154 + dy));
            _p.Stroke();
            if (id == "amulet")
                Fill(Color.Lerp(chain, Color.white, 0.15f), () => RoundRect(cx - 4 * k, 168 + dy, 8 * k, 11 * k, 2));
            else
            {
                Line(chain, 2.4f * k, P(cx, 167 + dy), P(cx, 167 + 14 * k + dy));
                Line(chain, 2.4f * k, P(cx - 4.5f * k, 167 + 4 * k + dy), P(cx + 4.5f * k, 167 + 4 * k + dy));
            }
        }

        void Earrings(string id, float cx, float cy, float hw)
        {
            if (id == "none") return;
            Color col = ItemCol("ears", id);
            float k = ItemK("ears", id);
            foreach (int s in new[] { -1, 1 })
            {
                float x = cx + s * (hw - 1), y = cy + 21;
                if (id == "studs") Fill(col, () => Ellipse(x, y, 2.2f * k, 2.2f * k, 0));
                else
                {
                    _p.strokeColor = col;
                    _p.lineWidth = S(1.8f);
                    _p.BeginPath();
                    _p.Arc(P(x, y + 5 * k), S(5f * k), 0f, 360f);
                    _p.Stroke();
                }
            }
        }

        // ---------- หน้า ----------

        void FacePath(float cx, float cy, float hw, float top, float chinY, float chin, float cheek)
        {
            float jawX = hw * (0.84f + 0.1f * cheek);
            _p.BeginPath();
            _p.MoveTo(P(cx, top));
            foreach (int s in new[] { 1 })
            {
                _p.BezierCurveTo(P(cx + hw * 0.62f, top), P(cx + hw, top + 24), P(cx + hw, cy + 2));
                _p.BezierCurveTo(P(cx + hw * 1.01f, cy + 16), P(cx + jawX + 2, cy + 26), P(cx + jawX, cy + 32));
                _p.BezierCurveTo(P(cx + Mathf.Lerp(hw * 0.68f, hw * 0.5f, chin), Mathf.Lerp(chinY + 2, cy + 46, chin)),
                    P(cx + Mathf.Lerp(hw * 0.34f, hw * 0.14f, chin), chinY), P(cx, chinY));
            }
            _p.BezierCurveTo(P(cx - Mathf.Lerp(hw * 0.34f, hw * 0.14f, chin), chinY),
                P(cx - Mathf.Lerp(hw * 0.68f, hw * 0.5f, chin), Mathf.Lerp(chinY + 2, cy + 46, chin)), P(cx - jawX, cy + 32));
            _p.BezierCurveTo(P(cx - jawX - 2, cy + 26), P(cx - hw * 1.01f, cy + 16), P(cx - hw, cy + 2));
            _p.BezierCurveTo(P(cx - hw, top + 24), P(cx - hw * 0.62f, top), P(cx, top));
            _p.ClosePath();
        }

        float EyeGap(Looks L) => 19f + L.Get("eyeGap") * 9f;

        void Marks(Looks L, float cx, float cy, float hw)
        {
            float gap = EyeGap(L);
            float blush = L.Get("blush");
            if (blush > 0.02f)
                foreach (int s in new[] { -1, 1 })
                {
                    var c = Hex("#FF7F96");
                    c.a = blush * 0.55f;
                    Fill(c, () => Ellipse(cx + s * (gap + 7), cy + 29, 9, 5, 0), false);
                }

            float fr = L.Get("freckles");
            if (fr > 0.05f)
            {
                var c = Hex("#9C5B3B");
                c.a = Mathf.Clamp01(fr) * 0.8f;
                foreach (int s in new[] { -1, 1 })
                    for (int i = 0; i < 4; i++)
                    {
                        float x = cx + s * (gap + 1 + i * 4), y = cy + 25 + (i % 2) * 3;
                        Fill(c, () => Ellipse(x, y, 1.1f, 1.1f, 0), false);
                    }
            }

            float mole = L.Get("mole");
            if (mole > 0.04f)
            {
                float t = (mole - 0.04f) / 0.96f;
                Vector2 a = new Vector2(cx + 13, cy + 42), b = new Vector2(cx + hw * 0.62f, cy + 18);
                Vector2 m = Vector2.Lerp(a, b, t);
                Fill(Hex("#3B2A20"), () => Ellipse(m.x, m.y, 1.6f, 1.6f, 0), false);
            }
        }

        void Eyes(Looks L, Color skin, Color lid, Color iris, float cx, float cy)
        {
            float gap = EyeGap(L);
            float rx = 7.5f + L.Get("eyeSize") * 4f;
            float ry = rx * (0.55f + L.Get("eyeOpen") * 0.6f);
            float tilt = (L.Get("eyeTilt") - 0.5f) * 0.5f;
            float ey = cy + 13f;

            foreach (int s in new[] { -1, 1 })
            {
                float x = cx + s * gap;
                float a = -s * tilt;
                if (_blink)
                {
                    _p.strokeColor = lid;
                    _p.lineWidth = S(2.2f);
                    _p.BeginPath();
                    _p.MoveTo(P(x - rx, ey + 1));
                    _p.QuadraticCurveTo(P(x, ey + ry * 0.5f), P(x + rx, ey + 1));
                    _p.Stroke();
                    continue;
                }
                Fill(Color.white, () => Ellipse(x, ey, rx, ry, a), true, LineW, LineOf(skin));
                Fill(iris, () => Ellipse(x, ey + ry * 0.12f, rx * 0.72f, ry * 0.86f, a), false);
                Fill(Darken(iris, 0.45f), () => Ellipse(x, ey + ry * 0.16f, rx * 0.36f, ry * 0.44f, a), false);
                Fill(Color.white, () => Ellipse(x - rx * 0.25f, ey - ry * 0.25f, rx * 0.22f, rx * 0.22f, 0), false);
                Fill(Color.white, () => Ellipse(x + rx * 0.28f, ey + ry * 0.3f, rx * 0.1f, rx * 0.1f, 0), false);
                // เปลือกตาบน
                _p.strokeColor = lid;
                _p.lineWidth = S(2.4f);
                _p.BeginPath();
                Vector2 l = Rot(new Vector2(-rx - 1, 0), a), r = Rot(new Vector2(rx + 1, 0), a), t = Rot(new Vector2(0, -ry * 1.5f), a);
                _p.MoveTo(P(x + l.x, ey + l.y));
                _p.QuadraticCurveTo(P(x + t.x, ey + t.y), P(x + r.x, ey + r.y));
                _p.Stroke();
            }
        }

        void Brows(Looks L, Color c, float cx, float cy)
        {
            float gap = EyeGap(L);
            float y = cy - 4f - (L.Get("browHeight") - 0.5f) * 8f;
            float arch = 1.5f + L.Get("browArch") * 6f;
            _p.strokeColor = c;
            _p.lineWidth = S(1.8f + L.Get("browThick") * 3.4f);
            foreach (int s in new[] { -1, 1 })
            {
                float x = cx + s * gap;
                _p.BeginPath();
                _p.MoveTo(P(x - s * 9, y + 2));
                _p.QuadraticCurveTo(P(x, y - arch), P(x + s * 9, y + 1));
                _p.Stroke();
            }
        }

        void Nose(Looks L, Color skin, float cx, float cy)
        {
            float k = 0.7f + L.Get("noseSize") * 0.7f;
            float y = cy + 24f + (L.Get("noseHeight") - 0.5f) * 8f;
            float shape = L.Get("noseShape");
            Color c = Darken(skin, 0.28f);
            if (shape < 0.33f)
                Fill(c, () => Ellipse(cx, y, 1.6f * k, 1.2f * k, 0), false);
            else if (shape < 0.66f)
            {
                _p.strokeColor = c;
                _p.lineWidth = S(1.6f);
                _p.BeginPath();
                _p.MoveTo(P(cx + 1 * k, y - 6 * k));
                _p.LineTo(P(cx + 3 * k, y));
                _p.LineTo(P(cx - 1 * k, y + 1 * k));
                _p.Stroke();
            }
            else
            {
                _p.strokeColor = c;
                _p.lineWidth = S(1.6f);
                _p.BeginPath();
                _p.MoveTo(P(cx - 3.5f * k, y));
                _p.QuadraticCurveTo(P(cx, y + 3.5f * k), P(cx + 3.5f * k, y));
                _p.Stroke();
            }
        }

        // lipColor = สีริมฝีปากที่เลือก · แถบ "lips" = สีชัดแค่ไหน (0 = ไม่มีสี)
        void Mouth(Looks L, Color skin, Color lipColor, float cx, float cy)
        {
            float w = 6f + L.Get("mouthWidth") * 8f;
            float smile = L.Get("smile");
            float y = cy + 34f;
            float lips = L.Get("lips");
            Color lineBase = Color.Lerp(LineOf(skin), Hex("#8E2C33"), 0.35f);
            Color line = Color.Lerp(lineBase, LineOf(lipColor), lips * 0.6f);

            if (smile > 0.8f)
            {
                // ยิ้มกว้าง: ขอบปากรับสีริมฝีปาก
                Color mouthEdge = Color.Lerp(LineOf(Hex("#8E2C33")), lipColor, lips * 0.8f);
                Fill(Hex("#8E2C33"), () =>
                {
                    _p.BeginPath();
                    _p.MoveTo(P(cx - w, y - 1));
                    _p.QuadraticCurveTo(P(cx, y + 2), P(cx + w, y - 1));
                    // ไม่ปิดเส้นทางซ้ำที่จุดเดิม: เส้นปิดยาวศูนย์ทำให้มุมรอยต่อพุ่งออกนอกภาพ
                    _p.BezierCurveTo(P(cx + w * 0.6f, y + 13), P(cx - w * 0.6f, y + 13), P(cx - w + 0.01f, y - 1.01f));
                }, true, LineW, mouthEdge);
                Fill(Hex("#F2788A"), () => Ellipse(cx, y + 7, w * 0.45f, 2.4f, 0), false);
                return;
            }

            float depth = (smile - 0.35f) * 12f;
            if (lips > 0.02f)
            {
                var c = lipColor;
                c.a = Mathf.Clamp01(lips) * 0.85f;
                Fill(c, () => Ellipse(cx, y + 1 + depth * 0.3f, w * 0.75f, 3.4f, 0), false);
            }
            // เส้นปากโทนผิวอมแดง ผสมสีริมฝีปากตามความชัด
            _p.strokeColor = line;
            _p.lineWidth = S(1.7f);
            _p.BeginPath();
            _p.MoveTo(P(cx - w, y));
            _p.QuadraticCurveTo(P(cx, y + depth), P(cx + w, y));
            _p.Stroke();
        }

        void Glasses(string id, Looks L, float cx, float cy)
        {
            if (id == "none") return;
            float gap = EyeGap(L);
            float rx = 7.5f + L.Get("eyeSize") * 4f;
            float ey = cy + 13f;
            var lens = new Color(1f, 1f, 1f, 0.18f);
            Color frame = ItemCol("glasses", id);
            float k = ItemK("glasses", id);   // ขนาดกรอบรอบดวงตา
            float half = (rx + 5) * k;
            _p.lineWidth = S(2.2f);
            foreach (int s in new[] { -1, 1 })
            {
                float x = cx + s * gap;
                if (id == "round") Fill(lens, () => Ellipse(x, ey, half, half, 0), true, 2.2f, frame);
                else Fill(lens, () => RoundRect(x - (rx + 6) * k, ey - (rx + 2) * k, (rx + 6) * k * 2, (rx + 2) * k * 2, 4), true, 2.2f, frame);
            }
            Line(frame, 2.2f, P(cx - gap + half, ey - 1), P(cx + gap - half, ey - 1));
        }

        // ---------- ผม ----------

        // ---------- ค่าปรับทรงผม (แถบใต้แถวทรงผม) ----------
        // ทุกค่า 0–1 กลาง 0.5 = ทรงตั้งต้น ตั้งใหม่ทุกครั้งที่วาด
        float _hLen, _hVol, _hBack, _hBang, _hPart, _hTie, _hBun, _hBraid, _hCurl;

        void ReadHairTune(CharacterData d)
        {
            _hLen = d.HairTune("length");
            _hVol = d.HairTune("volume");
            _hBack = d.HairTune("backVolume");
            _hBang = d.HairTune("bangs");
            _hPart = d.HairTune("part");
            _hTie = d.HairTune("tieHeight");
            _hBun = d.HairTune("bunSize");
            _hBraid = d.HairTune("braidSize");
            _hCurl = d.HairTune("curl");
        }

        // ฟูรอบหัว (แถบ volume): ยอดหัวกับข้างศีรษะระดับหูขึ้นไป ไม่ดันส่วนล่าง
        float VolX => (_hVol - 0.5f) * 8f;    // ผมฟูออกด้านข้าง ±4
        float VolY => (_hVol - 0.5f) * 10f;   // ผมฟูขึ้นด้านบน ±5
        // ฟูด้านหลัง (แถบ backVolume): ผมข้างล่างระดับกรามถึงหลังคอ ไม่ดันยอดหัว
        float BackX => (_hBack - 0.5f) * 18f; // ผมด้านหลังฟูออกด้านข้างส่วนล่าง ±9
        float BackY => (_hBack - 0.5f) * 22f; // ผมด้านหลังยาวลงใต้คาง ±11

        float BangY => (_hBang - 0.5f) * 16f; // หน้าม้าและไรผมเลื่อนลง ±8
        float PartX => (_hPart - 0.5f) * 36f; // แสกเลื่อนซ้ายขวา ±18

        // ขอบบนผมด้านหน้าต้องอยู่เหนือยอดหน้าเสมอ ไม่อย่างนั้นผิวกลางหัวโผล่
        float TopPad(float baseline) => Mathf.Max(2f, baseline + VolY);

        // หางม้ามัดไว้ด้านหลังศีรษะตรงกลาง มองจากด้านหน้าเห็นสองอย่าง: จุกผมโผล่เหนือหัวพร้อมยางรัดสีแดง
        // กับปลายหางห้อยหลังคอสองข้าง · ฐานจุกอยู่เหนือยอดผมด้านหน้าเล็กน้อย
        float BackTop(float cy) => cy - 6f - (66f + VolY);
        // ความสูงของจุกเหนือขอบบนผมหลัง: แถบไปทางขวา = มัดสูงขึ้น จุกโผล่มากขึ้น
        // ≤ 2 = มัดต่ำ จุกซ่อนหลังหัว ไม่วาดจุกกับยางรัด · ยอดจุกไม่เลยขอบบนภาพ
        float TieRise(float cy) => Mathf.Min(Mathf.Lerp(-6f, 20f, _hTie), BackTop(cy) - 1f);

        void HairBack(string id, Color c, float cx, float cy, float hw, float top)
        {
            // vx vy = ฟูรอบหัว (ยอดหัว ข้างศีรษะ) · bx = ฟูด้านหลัง (ส่วนล่างด้านข้าง)
            float vx = VolX, vy = VolY, bx = BackX;
            switch (id)
            {
                case "earbob":
                case "bangs_bob":
                {
                    bool ear = id == "earbob";
                    float bottom = ear ? cy + 24 + (_hLen - 0.5f) * 24f : cy + 45 + (_hLen - 0.5f) * 40f;
                    float sp = 6f + vx;
                    // ใช้ยอดหัวเดียวกับผมหน้า ขยายเฉพาะปลายผมตาม backVolume
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - sp, cy - 4));
                        HeadArc(cx, hw, top, sp, TopPad(5), cy - 4);
                        _p.BezierCurveTo(P(cx + hw + sp, bottom - 8), P(cx + hw + sp + bx, bottom), P(cx + hw + sp - 8, bottom + 2));
                        _p.QuadraticCurveTo(P(cx, bottom + 7), P(cx - hw - sp + 8, bottom + 2));
                        _p.BezierCurveTo(P(cx - hw - sp - bx, bottom), P(cx - hw - sp, bottom - 8), P(cx - hw - sp, cy - 4));
                    });
                    break;
                }
                case "long_loose":
                {
                    // ยาวตั้งแต่ระดับคางจนเลยขอบล่างภาพ · ความกว้างระดับหูตามฟูรอบหัว ปลายผมด้านล่างตามฟูด้านหลัง
                    float b = Mathf.Lerp(cy + 30, 206, Mathf.Clamp01(_hLen / 0.6f));
                    float x0 = hw + 8 + vx, x1 = hw + 12 + bx;
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - x0, cy));
                        _p.BezierCurveTo(P(cx - x1, top - 6 - vy), P(cx + x1, top - 6 - vy), P(cx + x0, cy));
                        _p.BezierCurveTo(P(cx + x0 + 6 + bx * 0.4f, cy + (b - cy) * 0.43f), P(cx + x0 + 10 + bx * 0.8f, cy + (b - cy) * 0.74f), P(cx + x1, b));
                        _p.LineTo(P(cx - x1, b));
                        // จบที่จุดเริ่มพอดี ไม่เรียก ClosePath (เส้นปิดยาวศูนย์ทำให้มุมพุ่ง)
                        _p.BezierCurveTo(P(cx - x0 - 10 - bx * 0.8f, cy + (b - cy) * 0.74f), P(cx - x0 - 6 - bx * 0.4f, cy + (b - cy) * 0.43f), P(cx - x0, cy));
                    });
                    break;
                }
                case "ponytail":
                {
                    // หางห้อยหลังศีรษะตรงกลาง ส่วนบนซ่อนหลังหัวกับคอ เห็นเฉพาะส่วนที่โผล่ข้างคอ
                    // ก้นหางต่ำกว่าไหล่ = ซ่อนหลังเสื้อ ความยาวสั้นสุดซ่อนหลังวงรีผมหมด
                    float yb = Mathf.Max(cy + 70f + (_hLen - 0.5f) * 60f, 136f);
                    float w = 21f + bx * 0.8f;   // ความหนาของหางตามฟูด้านหลัง
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - 12, 60));
                        _p.BezierCurveTo(P(cx - 13, 88), P(cx - w, 104), P(cx - w, yb - 8));
                        _p.BezierCurveTo(P(cx - w, yb - 3), P(cx - w + 3, yb), P(cx - w + 8, yb));
                        _p.QuadraticCurveTo(P(cx, yb + 10), P(cx + w - 8, yb));
                        _p.BezierCurveTo(P(cx + w - 3, yb), P(cx + w, yb - 3), P(cx + w, yb - 8));
                        _p.BezierCurveTo(P(cx + w, 104), P(cx + 13, 88), P(cx + 12, 60));
                        _p.ClosePath();
                    });
                    // จุกที่โผล่เหนือหัวเมื่อมัดสูง ฐานแคบตรงยางรัด บานออกด้านบน
                    float rise = TieRise(cy);
                    if (rise > 2f)
                    {
                        float e = BackTop(cy);
                        Fill(c, () =>
                        {
                            _p.BeginPath();
                            _p.MoveTo(P(cx - 6, e + 4));
                            _p.BezierCurveTo(P(cx - 8, e - rise * 0.3f), P(cx - 19, e - rise * 0.4f), P(cx - 15, e - rise * 0.8f));
                            _p.BezierCurveTo(P(cx - 12, e - rise * 1.1f), P(cx + 12, e - rise * 1.1f), P(cx + 15, e - rise * 0.8f));
                            _p.BezierCurveTo(P(cx + 19, e - rise * 0.4f), P(cx + 8, e - rise * 0.3f), P(cx + 6, e + 4));
                            _p.ClosePath();
                        });
                    }
                    break;
                }
                case "braids":
                {
                    int n = 4 + Mathf.RoundToInt(_hLen * 4f);
                    float r = 6f + _hBraid * 4f, step = r * 1.6f;
                    foreach (int s in new[] { -1, 1 })
                        for (int i = 0; i < n; i++)
                        {
                            float y = cy + 8 + i * step;
                            float x = cx + s * (hw + 2 + vx * 0.5f - i * 1.5f + bx * 0.6f * i / (n - 1f));
                            Fill(c, () => Ellipse(x, y, r, r, 0));
                        }
                    break;
                }
                case "curly":
                    Puff(c, cx, cy, hw, top, true);
                    break;
            }
            // ผมหลังมีเฉพาะชิ้นที่ต้องเห็นจริง ไม่วางวงรีรอบหน้าทุกทรง
            // เพราะขอบวงรีจะโผล่เป็นเส้นซ้อนบนหัวและสีผมใต้คาง
        }

        void HairFront(string id, Color c, float cx, float cy, float hw, float top)
        {
            if (C.ShortStudentHair.Contains(id))
            {
                StudentHair(id, c, cx, cy, hw, top);
                return;
            }
            // ปลายปอยผมนูนเข้าหากลางใบหน้า
            Vector2 face = V(cx, cy + 10);
            float by = BangY, px = PartX;
            switch (id)
            {
                case "buzz":
                    Cap(c, cx, cy, hw, top, 0.5f + _hLen * 3f, top + 16 + by, 0);
                    break;
                case "crew":
                {
                    float thick = Mathf.Max(2f, 3f + _hLen * 4f + VolY);
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - 1, cy - 4));
                        Locks(V(cx - hw - 1, cy - 4), V(cx - hw + 6, top + 18 + by), V(cx - 26 + px, top + 40 + by), V(cx - 18 + px, top + 36 + by), 2, 2.6f, face);
                        Locks(V(cx - 18 + px, top + 36 + by), V(cx + 4 + px, top + 24 + by), V(cx + 26 + px * 0.5f, top + 30 + by), V(cx + hw + 1, cy - 4), 3, 2.6f, face);
                        // ปิดกลับตามขอบนอกของผมทรงแนบหัว ไม่ให้มุมโผล่นอกศีรษะ
                        // จบที่จุดเริ่มพอดีและไม่เรียก ClosePath: เส้นสั้นที่หักกลับทำให้มุมรอยต่อพุ่งเป็นเส้นยาวออกนอกภาพ
                        HeadArc(cx, hw, top, 1, thick, cy - 4, false);
                    });
                    break;
                }
                case "twoblock":
                {
                    float sp = 2f + VolX * 0.5f, tp = Mathf.Max(2f, 3f + _hLen * 6f + VolY);
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - sp, cy - 10));
                        HeadArc(cx, hw, top, sp, tp, cy - 10);
                        _p.LineTo(P(cx + hw - 4, cy - 10));
                        Locks(V(cx + hw - 4, cy - 10), V(cx + 20 + px, top + 30 + by), V(cx - 6 + px, top + 40 + by), V(cx - 12 + px, top + 42 + by), 3, 3f, face);
                        Locks(V(cx - 12 + px, top + 42 + by), V(cx - 18 + px, top + 32 + by), V(cx - 30 + px * 0.5f, top + 26 + by), V(cx - hw + 4, cy - 10), 2, 2.6f, face);
                        _p.ClosePath();
                    });
                    break;
                }
                case "earbob":
                case "bangs_bob":
                {
                    bool ear = id == "earbob";
                    float bangY = (ear ? top + 30 : top + 36) + by;
                    // ปลายผมด้านข้างยาวลงตามแถบความยาว
                    float ey = ear ? cy + 18 + (_hLen - 0.5f) * 24f : cy + 30 + (_hLen - 0.5f) * 30f;
                    float sp = 6f + VolX;
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - sp, cy - 4));
                        HeadArc(cx, hw, top, sp, TopPad(5), cy - 4);
                        _p.BezierCurveTo(P(cx + hw + sp, ey - 2), P(cx + hw - 1, ey + 4), P(cx + hw - 4, ey - 2));
                        _p.BezierCurveTo(P(cx + hw - 4, bangY + 5), P(cx + hw - 10, bangY), P(cx + hw - 16, bangY));
                        // หน้าม้าแตกเป็นปอยมน
                        Vector2 r0 = V(cx + hw - 16, bangY), l0 = V(cx - hw + 16, bangY);
                        Locks(r0, Vector2.Lerp(r0, l0, 1f / 3f), Vector2.Lerp(r0, l0, 2f / 3f), l0, 4, 0.9f, face);
                        _p.BezierCurveTo(P(cx - hw + 10, bangY), P(cx - hw + 4, bangY + 5), P(cx - hw + 4, ey - 2));
                        _p.BezierCurveTo(P(cx - hw + 1, ey + 4), P(cx - hw - sp, ey - 2), P(cx - hw - sp, cy - 4));
                    });
                    break;
                }
                case "ponytail":
                case "long_loose":
                case "bun":
                {
                    float sp = 4f + VolX * 0.5f;
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - sp, cy + 6));
                        HeadArc(cx, hw, top, sp, TopPad(4), cy + 6);
                        _p.LineTo(P(cx + hw - 4, cy));
                        Locks(V(cx + hw - 4, cy), V(cx + hw - 10, top + 30 + by), V(cx + 10 + px, top + 30 + by), V(cx - 8 + px, top + 18 + by), 3, 3f, face);
                        Locks(V(cx - 8 + px, top + 18 + by), V(cx - 20 + px, top + 34 + by), V(cx - hw + 2, top + 40 + by), V(cx - hw + 2, cy), 2, 2.6f, face);
                        _p.ClosePath();
                    });
                    if (id == "bun")
                    {
                        // จุกนั่งบนหัว จุดกลางคงที่ ใหญ่สุดยังไม่หลุดขอบบนของภาพมาก
                        float k = 0.75f + _hBun * 0.45f;
                        Fill(c, () => Ellipse(cx, top - 6 - VolY * 0.5f, 17 * k, 15 * k, 0));
                    }
                    // ยางรัดคาดตรงโคนจุก อยู่ทับขอบบนผมหลัง · มัดต่ำจนจุกซ่อน = มองไม่เห็นยาง
                    if (id == "ponytail" && TieRise(cy) > 2f)
                        Fill(Hex("#E5484D"), () => RoundRect(cx - 9, BackTop(cy) - 1.5f, 18, 6, 3));
                    break;
                }
                case "braids":
                {
                    float sp = 4f + VolX * 0.5f;
                    Fill(c, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - sp, cy + 4));
                        HeadArc(cx, hw, top, sp, TopPad(4), cy + 4);
                        _p.LineTo(P(cx + hw - 4, cy));
                        Locks(V(cx + hw - 4, cy), V(cx + hw - 8, top + 24 + by), V(cx + 14, top + 24 + by), V(cx, top + 14 + by), 2, 2.6f, face);
                        Locks(V(cx, top + 14 + by), V(cx - 14, top + 24 + by), V(cx - hw + 8, top + 24 + by), V(cx - hw + 4, cy), 2, 2.6f, face);
                        _p.ClosePath();
                    });
                    break;
                }
                case "curly":
                    Puff(c, cx, cy, hw, top, false);
                    break;
            }
        }

        // ทรงนักเรียนสั้น: ขอบนอกกับไรผมเป็นชิ้นเดียว ไม่มีวงรีผมหลังซ้อนตามกรอบหน้า
        // พิกัด x เป็นสัดส่วนความกว้างหน้า จึงใช้ได้ทั้งหน้ากว้างและหน้าแคบ
        void StudentHair(string id, Color c, float cx, float cy, float hw, float top)
        {
            float Tune(string key) => _data.HairTune(key);
            float side = Tune("sideLength");
            float sp = 1.5f + side * 2f;
            float endY = cy - 15f + side * 15f;
            float pad = 2f + _hLen * 5f + _hVol * 3f;
            float bang = top + 23f + _hLen * 8f + BangY * 0.65f;
            float part = Mathf.Lerp(-0.35f, 0.35f, _hPart);
            float sweep = (Tune("sweep") - 0.5f) * 2f;
            float lift = Tune("lift");
            Vector2 H(float x, float y) => P(cx + x * hw, y);
            void B(float x1, float y1, float x2, float y2, float x3, float y3) =>
                _p.BezierCurveTo(H(x1, y1), H(x2, y2), H(x3, y3));
            void Q(float x1, float y1, float x2, float y2) => _p.QuadraticCurveTo(H(x1, y1), H(x2, y2));

            Fill(c, () =>
            {
                _p.BeginPath();
                _p.MoveTo(P(cx - hw - sp, endY));
                switch (id)
                {
                    case "short_quiff":
                        B(-1.05f, top + 14, -0.5f, top - 3, 0.1f + sweep * 0.25f, top - 8 - lift * 10);
                        B(0.56f + sweep * 0.12f, top - 10 - lift * 8, 1f, top + 3, 1f + sp / hw, endY);
                        break;
                    case "soft_spikes":
                    case "french_crop":
                    case "short_waves":
                    {
                        bool spikes = id == "soft_spikes", waves = id == "short_waves";
                        int n = spikes ? 5 + Mathf.RoundToInt(Tune("texture") * 3) : waves ? 4 + Mathf.RoundToInt(_hCurl * 3) : 7;
                        B(-1.02f, top + 20, -0.99f, top + 14, -0.9f, top + 9);
                        for (int i = 1; i <= n; i++)
                        {
                            float a = Mathf.Lerp(-0.9f, 0.9f, (i - 1f) / n);
                            float b = Mathf.Lerp(-0.9f, 0.9f, i / (float)n);
                            float mid = (a + b) * 0.5f;
                            float y = top + 9 - Mathf.Sqrt(1 - b * b) * (9 + pad);
                            float arch = top + 9 - Mathf.Sqrt(1 - mid * mid) * (9 + pad);
                            float peak = spikes ? 4 + lift * 8 : waves ? 4 + _hVol * 4 : 1 + Tune("texture") * 4;
                            if (spikes)
                            {
                                float tip = Mathf.Max(2f, arch - peak);
                                float ay = top + 9 - Mathf.Sqrt(1 - a * a) * (9 + pad);
                                B(a + 0.025f, ay - 2, mid - 0.035f, tip + 1, mid, tip);
                                Q(mid + 0.035f, tip + 1, b, y);
                            }
                            else Q(mid, arch - peak, b, y);
                        }
                        B(1f, top + 12, 1.02f, top + 20, 1f + sp / hw, endY);
                        break;
                    }
                    case "cowlick":
                    {
                        float t = part;
                        B(-1.04f, top + 14, -0.7f, top - pad, t - 0.18f, top - pad);
                        Q(t - 0.09f + sweep * 0.18f, top - 8 - lift * 10, t + 0.02f, top - 10 - lift * 8);
                        Q(t + 0.08f + sweep * 0.06f, top - 10 - lift * 8, t + 0.12f, top - pad + 1);
                        B(0.8f, top - pad, 1.04f, top + 14, 1f + sp / hw, endY);
                        break;
                    }
                    case "side_part":
                    case "ivy_league":
                        B(-1.04f, top + 12, -0.62f, top - pad - 3, part, top - pad);
                        B(0.72f, top - pad + (id == "ivy_league" ? 4 : 0), 1.04f, top + 20, 1f + sp / hw, endY);
                        break;
                    default:
                        HeadArc(cx, hw, top, sp, id == "caesar" ? 1 + _hLen * 3 : pad, endY);
                        break;
                }

                // ปลายข้างมน ไล่เข้าไรผม ไม่ใช้เส้นแนวนอนตัดเป็นแท่งที่หู
                B(1f, endY + 4, 0.91f, endY + 3, 0.9f, endY - 3);
                switch (id)
                {
                    case "side_part":
                    case "ivy_league":
                    {
                        float p = part + 0.2f;
                        B(0.9f, bang - 5, 0.7f, bang - 9, p, bang - 11);
                        B(p - 0.08f, bang - 3, -0.55f, bang + (id == "ivy_league" ? -2 : 7), -0.86f, bang + 1);
                        break;
                    }
                    case "side_fringe":
                        B(0.9f, top + 22, 0.6f, top + 21, 0.5f, bang - 5 - sweep * 5);
                        B(0.1f, bang + 8, -0.3f, bang + 19 + sweep * 5, -0.72f, bang + 13 + sweep * 5);
                        Q(-0.8f, bang + 13, -0.86f, bang + 4);
                        break;
                    case "short_curtains":
                    {
                        float gap = 0.12f + Tune("partWidth") * 0.22f;
                        float low = bang + 15;
                        B(0.93f, low - 3, 0.68f, low + 7, part + gap, low);
                        B(part + gap * 0.65f, bang + 1, part + gap * 0.3f, top + 17, part, top + 15);
                        B(part - gap * 0.3f, top + 17, part - gap * 0.65f, bang + 1, part - gap, low);
                        B(-0.68f, low + 7, -0.89f, low + 1, -0.86f, bang + 6);
                        break;
                    }
                    case "french_crop":
                    case "short_waves":
                    {
                        B(0.9f, bang - 2, 0.83f, bang, 0.76f, bang);
                        Vector2 a = V(cx + hw * 0.76f, bang), b = V(cx - hw * 0.76f, bang);
                        Locks(a, Vector2.Lerp(a, b, 1f / 3), Vector2.Lerp(a, b, 2f / 3), b,
                            id == "short_waves" ? 4 + Mathf.RoundToInt(_hCurl * 3) : 7,
                            id == "short_waves" ? 2 + _hCurl * 2 : 0.5f + Tune("texture") * 2, V(cx, cy));
                        Q(-0.84f, bang, -0.86f, bang + 2);
                        break;
                    }
                    case "caesar":
                        B(0.9f, top + 38, 0.78f, bang, 0.68f, bang);
                        Q(0, bang + 2 + Tune("fringeCurve") * 12, -0.68f, bang);
                        Q(-0.78f, bang, -0.86f, top + 38);
                        break;
                    case "short_quiff":
                        B(0.9f, bang - 7, 0.52f, bang - 10, 0.15f + sweep * 0.2f, bang - 10);
                        B(-0.3f, bang - 15, -0.72f, bang - 9, -0.86f, bang + 1);
                        break;
                    default:
                        B(0.88f, bang - 2, 0.5f, bang - 2, 0, bang);
                        B(-0.45f, bang - 5, -0.8f, bang - 4, -0.86f, bang + 1);
                        break;
                }
                B(-0.91f, Mathf.Max(bang + 5, top + 40), -0.905f, endY - 7, -0.9f, endY - 3);
                B(-0.91f, endY + 3, -1f, endY + 4, -1f - sp / hw, endY);
                // จบตรงจุดเริ่มด้วยเส้นโค้ง ไม่เพิ่ม segment ยาวศูนย์ซึ่งทำให้ Painter2D เกิดมุมพุ่ง
            });

            // เส้นแสกเปิด จบในเนื้อผม ไม่ลากเป็นวงโครงศีรษะอีกชั้น
            if (id == "side_part" || id == "ivy_league")
            {
                _p.strokeColor = LineOf(c);
                _p.lineWidth = S(LineW * 0.8f);
                _p.BeginPath();
                _p.MoveTo(H(part + 0.2f, bang - 12));
                B(part + 0.12f, top + 16, part - 0.03f, top + 7, part - 0.12f, top + 5);
                _p.Stroke();
            }
            else if (id == "short_quiff")
            {
                _p.strokeColor = LineOf(c);
                _p.lineWidth = S(LineW * 0.8f);
                _p.BeginPath();
                _p.MoveTo(H(-0.55f, bang - 8));
                B(-0.25f, top + 5, 0.2f, top + 3, 0.4f + sweep * 0.12f, top + 6);
                _p.Stroke();
            }
        }

        // ขอบนอกของผมด้านหน้าตามรูปศีรษะ คลุมกลางหัวทั้งหมด (ห่างขอบหน้าด้านข้าง sidePad และเหนือหัว topPad)
        // ปากกาต้องอยู่ที่ขอบข้างฝั่งเริ่ม (cx ∓ (hw + sidePad), sideY) แล้วจะจบที่อีกฝั่งที่ y เดียวกัน
        void HeadArc(float cx, float hw, float top, float sidePad, float topPad, float sideY, bool fromLeft = true)
        {
            float x = hw + sidePad, ty = top - topPad;
            float s = fromLeft ? -1f : 1f;
            _p.BezierCurveTo(P(cx + s * x, top + 20), P(cx + s * x * 0.6f, ty), P(cx, ty));
            _p.BezierCurveTo(P(cx - s * x * 0.6f, ty), P(cx - s * x, top + 20), P(cx - s * x, sideY));
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        static Vector2 Bez(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        // ขอบผมแบบปอยมน: เดินตามเส้นโค้ง a→d แบ่งเป็น n ปอย แต่ละปอยนูนเข้าหา face ลึก depth
        // ต้องเรียกตอนปากกาอยู่ที่ a แล้ว
        void Locks(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int n, float depth, Vector2 face)
        {
            Vector2 prev = a;
            for (int i = 1; i <= n; i++)
            {
                Vector2 q = Bez(a, b, c, d, i / (float)n);
                Vector2 mid = (prev + q) * 0.5f;
                Vector2 dir = q - prev;
                Vector2 nrm = new Vector2(-dir.y, dir.x).normalized;
                if (Vector2.Dot(nrm, face - mid) < 0) nrm = -nrm;
                // จุดคุมของเส้นโค้งกำลังสองอยู่ห่างสองเท่าของความนูนจริง
                Vector2 ctl = mid + nrm * depth * 2f;
                _p.QuadraticCurveTo(P(ctl.x, ctl.y), P(q.x, q.y));
                prev = q;
            }
        }

        // ผมทรงแนบหัว: ขอบนอกตามศีรษะ ไรผมด้านหน้าที่ระดับ hairline
        void Cap(Color c, float cx, float cy, float hw, float top, float thick, float hairline, float sideDrop)
        {
            Fill(c, () =>
            {
                _p.BeginPath();
                _p.MoveTo(P(cx - hw - 1, cy + sideDrop));
                HeadArc(cx, hw, top, 1, thick, cy + sideDrop);
                _p.LineTo(P(cx + hw - 3, cy - 4));
                _p.BezierCurveTo(P(cx + hw - 8, hairline), P(cx - hw + 8, hairline), P(cx - hw + 3, cy - 4));
                _p.ClosePath();
            });
        }

        void Puff(Color c, float cx, float cy, float hw, float top, bool back)
        {
            // ความยาว = ลอนด้านหลังห้อยลงต่ำแค่ไหน · ขนาดลอน (curl) กับความฟู = รัศมีลอน (ลอนหน้าตามฟูรอบหัว ลอนหลังตามฟูด้านหลัง)
            float low = 0.45f + (_hLen - 0.5f) * 0.9f;
            var pts = back
                // ลอนกลางเชื่อมลอนบนกับลอนล่าง ผมยาวแล้วลอนล่างไม่ลอยแยก
                ? new[] { (-1.05f, 0.0f, 16f), (1.05f, 0.0f, 16f), (-1.03f, low * 0.5f, 15f), (1.03f, low * 0.5f, 15f), (-1.0f, low, 14f), (1.0f, low, 14f) }
                : new[] { (-0.85f, -0.75f, 18f), (-0.4f, -1.0f, 19f), (0.1f, -1.05f, 19f), (0.55f, -0.95f, 18f), (0.95f, -0.6f, 16f), (-1.0f, -0.3f, 15f), (1.02f, -0.2f, 14f) };
            // ลอนเล็กสุด 0.8 เท่า ลอนด้านหน้ายังชิดกันพอ ไม่เห็นหนังหัวระหว่างลอน
            // ลอนด้านหลัง (back) ตามฟูด้านหลัง · ลอนด้านหน้าตามฟูรอบหัว
            float vol = back ? _hBack : _hVol;
            float k = Mathf.Max(0.8f, 1.2f - _hCurl * 0.4f + (vol - 0.5f) * 0.4f);
            float rx = hw + (back ? BackX : VolX) * 0.5f, ry = cy - top + (back ? BackY : VolY) * 0.5f;
            foreach (var (fx, fy, r) in pts) Fill(c, () => Ellipse(cx + fx * rx, cy + fy * ry, r * k, r * k, 0));
            foreach (var (fx, fy, r) in pts) Fill(c, () => Ellipse(cx + fx * rx, cy + fy * ry, r * k - 1.4f, r * k - 1.4f, 0), false);
        }

        // ---------- ผ้าคลุมและหมวก ----------

        // The crown follows the skull; cloth falls from the jaw onto the shoulders.
        // Size adds ease to the cloth without moving the face opening or the features.
        void HijabSilhouette(float cx, float cy, float hw, float top, float chinY)
        {
            float k = ItemK("head", "hijab");
            float edge = hw + 5f * k;
            float shoulder = Mathf.Max(hw + 1, FitUniform(_data, cx, 0).shoulder);
            _p.BeginPath();
            _p.MoveTo(P(cx, top - 6 * k));
            _p.BezierCurveTo(P(cx + edge * 0.65f, top - 6 * k), P(cx + edge, top + 18), P(cx + edge, cy + 5));
            _p.BezierCurveTo(P(cx + edge, cy + 35), P(cx + hw - 3, chinY + 5), P(cx + shoulder, 164));
            _p.QuadraticCurveTo(P(cx + shoulder + 3, 172), P(cx + shoulder - 5, 175));
            _p.BezierCurveTo(P(cx + 20, 184 + 5 * k), P(cx - 17, 181 + 5 * k), P(cx - shoulder + 5, 174));
            _p.QuadraticCurveTo(P(cx - shoulder - 3, 171), P(cx - shoulder, 163));
            _p.BezierCurveTo(P(cx - hw + 3, chinY + 5), P(cx - edge, cy + 35), P(cx - edge, cy + 5));
            _p.BezierCurveTo(P(cx - edge, top + 18), P(cx - edge * 0.65f, top - 6 * k), P(cx, top - 6 * k));
            _p.ClosePath();
        }

        void HijabDrape(float cx, float cy, float hw, float top)
        {
            Color c = ItemCol("head", "hijab");
            float chinY = cy + 50f + _data.looks.Get("chin") * 8f;
            Fill(c, () => HijabSilhouette(cx, cy, hw, top, chinY));
        }

        void HijabFrame(float cx, float cy, float hw, float top, float chinY)
        {
            Color c = ItemCol("head", "hijab");
            float opening = hw - 5;
            Fill(c, () =>
            {
                HijabSilhouette(cx, cy, hw, top, chinY);
                // Reverse winding cuts a face-shaped opening in the front layer.
                _p.MoveTo(P(cx, top + 18));
                _p.BezierCurveTo(P(cx - opening * 0.45f, top + 18), P(cx - opening, top + 28), P(cx - opening, cy + 4));
                _p.BezierCurveTo(P(cx - opening, cy + 32), P(cx - 23, chinY + 2), P(cx, chinY + 2));
                _p.BezierCurveTo(P(cx + 23, chinY + 2), P(cx + opening, cy + 32), P(cx + opening, cy + 4));
                _p.BezierCurveTo(P(cx + opening, top + 28), P(cx + opening * 0.45f, top + 18), P(cx, top + 18));
                _p.ClosePath();
            });
            Color fold = Color.Lerp(c, LineOf(c), 0.42f);
            ClothCurve(fold, 1.2f, P(cx - hw + 2, cy + 29), P(cx - 30, chinY + 25), P(cx + 20, 171));
            ClothCurve(fold, 1f, P(cx + hw - 2, cy + 29), P(cx + 34, chinY + 18), P(cx - 17, 165));
            ClothCurve(fold, 0.8f, P(cx - hw + 5, 151), P(cx - hw + 9, 162), P(cx - hw + 18, 169));
        }

        void ClothCurve(Color c, float width, Vector2 a, Vector2 b, Vector2 end)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            _p.BeginPath();
            _p.MoveTo(a);
            _p.QuadraticCurveTo(b, end);
            _p.Stroke();
        }

        // ขนาด: หมวกกะปิเยาะห์ = ความสูงหมวก · ผ้าโพกซิกข์ = ขนาดมวย · ที่คาดผม = ความหนา · กิ๊บ = ขนาดกิ๊บ
        void Headwear(string id, float cx, float cy, float hw, float top)
        {
            if (id == "none" || id == "hijab") return;
            Color col = ItemCol("head", id);
            float k = ItemK("head", id);
            switch (id)
            {
                case "kopiah":
                    float baseY = top + 24;
                    float crown = top + 2 - 10f * k;
                    float capWidth = hw * 0.92f;
                    Fill(col, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - capWidth, baseY));
                        _p.LineTo(P(cx - capWidth + 3, crown + 3));
                        _p.BezierCurveTo(P(cx - capWidth * 0.55f, crown - 6), P(cx + capWidth * 0.55f, crown - 6), P(cx + capWidth - 3, crown + 3));
                        _p.LineTo(P(cx + capWidth, baseY));
                        _p.QuadraticCurveTo(P(cx, baseY + 10), P(cx - capWidth, baseY));
                        _p.ClosePath();
                    });
                    ClothCurve(Color.Lerp(col, LineOf(col), 0.45f), 0.9f,
                        P(cx - capWidth + 2, baseY - 5), P(cx, baseY + 4), P(cx + capWidth - 2, baseY - 5));
                    break;
                case "patka":
                    // มวยผมใต้ผ้าวาดก่อน ผ้าทับฐานมวย
                    Fill(col, () => Ellipse(cx, top - 3, 11 * k, 13 * k, 0));
                    Fill(col, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - hw - 2, cy - 3));
                        // ขอบนอกตามรูปศีรษะ คลุมกลางหัวทั้งหมด
                        HeadArc(cx, hw, top, 2, 5, cy - 3);
                        _p.QuadraticCurveTo(P(cx + hw - 5, cy - 16), P(cx, top + 28));
                        _p.QuadraticCurveTo(P(cx - hw + 5, cy - 16), P(cx - hw - 2, cy - 3));
                        _p.ClosePath();
                    });
                    // รอยพับผ้า อยู่ในผืนผ้าเสมอ
                    Color weave = Color.Lerp(col, Color.white, 0.22f);
                    ClothCurve(weave, 1.2f, P(cx - hw + 8, cy - 14), P(cx - 12, top + 14), P(cx + hw - 14, top + 18));
                    ClothCurve(weave, 0.9f, P(cx + hw - 9, cy - 15), P(cx + 18, top + 21), P(cx - hw + 21, top + 15));
                    ClothCurve(weave, 0.8f, P(cx - 5 * k, top - 7), P(cx - 3 * k, top - 13 * k), P(cx + 3 * k, top - 12 * k));
                    break;
                case "headband":
                    float bandTop = top - 3 - Mathf.Max(0, VolY);
                    float bandX = hw + 2 + Mathf.Max(0, VolX);
                    Fill(col, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(P(cx - bandX, cy - 8));
                        _p.BezierCurveTo(P(cx - bandX, bandTop + 14), P(cx - bandX * 0.6f, bandTop), P(cx, bandTop));
                        _p.BezierCurveTo(P(cx + bandX * 0.6f, bandTop), P(cx + bandX, bandTop + 14), P(cx + bandX, cy - 8));
                        _p.BezierCurveTo(P(cx + bandX - 3, bandTop + 19), P(cx + bandX * 0.55f, bandTop + 5 * k), P(cx, bandTop + 5 * k));
                        _p.BezierCurveTo(P(cx - bandX * 0.55f, bandTop + 5 * k), P(cx - bandX + 3, bandTop + 19), P(cx - bandX, cy - 8));
                        _p.ClosePath();
                    });
                    break;
                case "hairclip":
                    float clipX = cx + hw * 0.64f, clipY = top + 28;
                    Vector2 Clip(float x, float y) => P(clipX + Rot(new Vector2(x * k, y * k), -0.38f).x,
                        clipY + Rot(new Vector2(x * k, y * k), -0.38f).y);
                    Fill(col, () =>
                    {
                        _p.BeginPath();
                        _p.MoveTo(Clip(-8, -3));
                        _p.BezierCurveTo(Clip(-12, -3), Clip(-12, 3), Clip(-8, 3));
                        _p.LineTo(Clip(8, 3));
                        _p.BezierCurveTo(Clip(12, 3), Clip(12, -3), Clip(8, -3));
                        _p.ClosePath();
                    });
                    Line(Color.Lerp(col, Color.white, 0.5f), 1, Clip(-6, -0.6f), Clip(6, -0.6f));
                    break;
            }
        }

        // ---------- เครื่องมือวาด ----------

        void Fill(Color c, System.Action path, bool outline = true, float width = LineW, Color? stroke = null)
        {
            path();
            _p.fillColor = c;
            _p.Fill(FillRule.NonZero);
            if (!outline) return;
            _p.strokeColor = stroke ?? LineOf(c);
            _p.lineWidth = S(width);
            _p.Stroke();
        }

        void Line(Color c, float w, Vector2 a, Vector2 b)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(w);
            _p.BeginPath();
            _p.MoveTo(a);
            _p.LineTo(b);
            _p.Stroke();
        }

        void Ellipse(float x, float y, float rx, float ry, float angle)
        {
            const float k = 0.5523f;
            Vector2 c = new Vector2(x, y);
            Vector2 Q(float dx, float dy) => P(c.x + Rot(new Vector2(dx, dy), angle).x, c.y + Rot(new Vector2(dx, dy), angle).y);
            _p.BeginPath();
            _p.MoveTo(Q(rx, 0));
            _p.BezierCurveTo(Q(rx, ry * k), Q(rx * k, ry), Q(0, ry));
            _p.BezierCurveTo(Q(-rx * k, ry), Q(-rx, ry * k), Q(-rx, 0));
            _p.BezierCurveTo(Q(-rx, -ry * k), Q(-rx * k, -ry), Q(0, -ry));
            _p.BezierCurveTo(Q(rx * k, -ry), Q(rx, -ry * k), Q(rx, 0));
            _p.ClosePath();
        }

        void RoundRect(float x, float y, float w, float h, float r)
        {
            r = Mathf.Min(r, w / 2f, h / 2f);
            _p.BeginPath();
            _p.MoveTo(P(x + r, y));
            _p.LineTo(P(x + w - r, y));
            _p.ArcTo(P(x + w, y), P(x + w, y + r), S(r));
            _p.LineTo(P(x + w, y + h - r));
            _p.ArcTo(P(x + w, y + h), P(x + w - r, y + h), S(r));
            _p.LineTo(P(x + r, y + h));
            _p.ArcTo(P(x, y + h), P(x, y + h - r), S(r));
            _p.LineTo(P(x, y + r));
            _p.ArcTo(P(x, y), P(x + r, y), S(r));
            _p.ClosePath();
        }

        static Vector2 Rot(Vector2 v, float a) =>
            new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));

        static Color Darken(Color c, float amount) => Color.Lerp(c, Color.black, amount);

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
