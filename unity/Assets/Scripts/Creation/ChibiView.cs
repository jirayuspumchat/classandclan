using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// ตัวละครนักเรียนสไตล์ Cozy Flat Vector (ไร้เส้นขอบ + แสงเงาซ้อนชั้น) วาดด้วย Painter2D บนตาราง 200 x 200
    /// รองรับทุกแถบปรับใบหน้า ทรงผม 20 ทรง เสื้อนักเรียน เสื้อคลุม เครื่องประดับ สี Custom Hex และกรอบครอปทุกหน้าจอ
    /// </summary>
    public class ChibiView : VisualElement
    {
        CharacterData _data;
        bool _blink;
        float _nextBlink;
        float _breathStart;
        bool _headOnly;
        bool _animate = true;
        IVisualElementScheduledItem _anim;

        public bool HeadOnly
        {
            get => _headOnly;
            set
            {
                if (_headOnly == value) return;
                _headOnly = value;
                RestartTimerIfRunning();
            }
        }

        /// <summary>ภาพตัวอย่างทรงผมในช่องเลือก: ครอปกว้างพอเห็นทั้งทรง (จุกเหนือหัว เปียข้างหัว) ไม่ขยับ ไม่กะพริบ</summary>
        public bool HairTile { get; set; }

        /// <summary>ภาพตัวอย่างส่วนใบหน้าในช่องเลือก: ซูมเข้าพื้นที่นี้ในตาราง 200 x 200 (ไม่ย่อตามส่วนสูง) · null = ไม่ซูม</summary>
        public Rect? Crop { get; set; }

        public bool Animate
        {
            get => _animate;
            set
            {
                if (_animate == value) return;
                _animate = value;
                SyncAnimation();
            }
        }

        /// <summary>ปรับความจางตัวละครแบบชั้นผ้าคลุมสีทึบ (0..1) แทน CSS opacity เพื่อไม่ให้เลเยอร์ผม/หู/คอทะลุซ้อนกัน</summary>
        public float DimFade
        {
            get => _dimFade;
            set { if (Mathf.Approximately(_dimFade, value)) return; _dimFade = value; MarkDirtyRepaint(); }
        }
        float _dimFade;

        public ChibiView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            _nextBlink = Time.realtimeSinceStartup + 4f;
            _breathStart = Time.realtimeSinceStartup;
            RegisterCallback<AttachToPanelEvent>(_ => SyncAnimation());
            RegisterCallback<DetachFromPanelEvent>(_ => _anim?.Pause());
        }

        void SyncAnimation()
        {
            if (!_animate || panel == null)
            {
                _anim?.Pause();
                return;
            }
            if (_anim == null)
                _anim = schedule.Execute(Tick).Every(_headOnly ? 120 : 33);
            else
                _anim.Resume();
        }

        void RestartTimerIfRunning()
        {
            if (_anim == null) return;
            _anim.Pause();
            _anim = null;
            SyncAnimation();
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
            if (!_animate || panel == null || resolvedStyle.display == DisplayStyle.None || resolvedStyle.visibility == Visibility.Hidden) return;
            float now = Time.realtimeSinceStartup;
            if (!_blink && now >= _nextBlink)
            {
                _blink = true;
                MarkDirtyRepaint();
            }
            else if (_blink && now >= _nextBlink + 0.13f)
            {
                _blink = false;
                _nextBlink = now + UnityEngine.Random.Range(3f, 5f);
                MarkDirtyRepaint();
            }
            if (!_headOnly)
            {
                float y = Mathf.Sin((now - _breathStart) * 1.6f) * 1.15f;
                style.translate = new Translate(0, y);
            }
        }

        // =====================================================================
        // Palette & Color Harmony System (Cozy Flat Vector — Lineless)
        // =====================================================================

        struct SkinPal
        {
            public Color Base, Shadow, Deep, Nose, EarInner, Blush, DefaultLip;
        }

        struct HairPal
        {
            public Color Base, Back, Highlight, Strand;
        }

        struct FabricPal
        {
            public Color Base, Shade, Deep, Light;
            public bool IsLight;
        }

        static readonly Color[] SkinRamp =
        {
            Hex("#FFE4D2"), Hex("#F6CEB0"), Hex("#E5AE87"),
            Hex("#CC8E66"), Hex("#A66A46"), Hex("#7B4B32"),
        };

        static Color ShiftHSV(Color c, float dH, float dS, float dV)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            Color outC = Color.HSVToRGB(Mathf.Repeat(h + dH, 1f), Mathf.Clamp01(s + dS), Mathf.Clamp01(v + dV));
            outC.a = c.a;
            return outC;
        }

        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static Color SkinColor(float tone, float warm)
        {
            float t = Mathf.Clamp01(tone) * (SkinRamp.Length - 1);
            int i = Mathf.Min(SkinRamp.Length - 2, (int)t);
            Color c = Color.Lerp(SkinRamp[i], SkinRamp[i + 1], t - i);
            float w = (warm - 0.5f) * 0.28f;
            return w >= 0f ? Color.Lerp(c, Hex("#F2C46B"), w) : Color.Lerp(c, Hex("#F2A0A8"), -w);
        }

        static SkinPal MakeSkinPal(float tone, float warm)
        {
            Color b = SkinColor(tone, warm);
            return new SkinPal
            {
                Base = b,
                // Warm terracotta-rose shadow shift so skin never looks muddy/gray
                Shadow = ShiftHSV(b, -0.018f, 0.13f, -0.14f),
                Deep = ShiftHSV(b, -0.025f, 0.18f, -0.24f),
                Nose = ShiftHSV(b, -0.015f, 0.12f, -0.12f),
                EarInner = ShiftHSV(b, -0.022f, 0.16f, -0.18f),
                Blush = Color.Lerp(b, Hex("#EF6F78"), 0.56f),
                DefaultLip = ShiftHSV(b, -0.032f, 0.23f, -0.27f),
            };
        }

        static Color HairColor(string id)
        {
            if (id == "black") return Hex("#23242E");
            if (!string.IsNullOrEmpty(id) && id[0] == '#' && ColorUtility.TryParseHtmlString(id, out var custom))
                return custom;
            var h = C.HairColors.FirstOrDefault(x => x.id == id);
            return Hex(h.hex ?? "#23242E");
        }

        static HairPal MakeHairPal(Color baseCol)
        {
            Color.RGBToHSV(baseCol, out _, out _, out float v);
            bool veryDark = v < 0.22f;
            Color hi = veryDark
                ? Color.Lerp(baseCol, Hex("#687694"), 0.35f)
                : ShiftHSV(baseCol, 0.01f, -0.07f, Mathf.Min(0.22f, 0.16f + (1f - v) * 0.08f));
            Color back = veryDark
                ? ShiftHSV(baseCol, 0.02f, 0.05f, -0.05f)
                : ShiftHSV(baseCol, 0.015f, 0.06f, -0.11f);
            Color strand = ShiftHSV(baseCol, 0.01f, 0.04f, -0.07f);
            return new HairPal { Base = baseCol, Back = back, Highlight = hi, Strand = strand };
        }

        static FabricPal MakeFabricPal(Color baseCol)
        {
            Color.RGBToHSV(baseCol, out _, out float s, out float v);
            if (s < 0.08f && v > 0.85f)
            {
                return new FabricPal
                {
                    Base = baseCol,
                    Shade = Color.Lerp(baseCol, Hex("#DAE5F4"), 0.70f),
                    Deep = Color.Lerp(baseCol, Hex("#B4C6DF"), 0.78f),
                    Light = Color.white,
                    IsLight = true,
                };
            }
            return new FabricPal
            {
                Base = baseCol,
                Shade = ShiftHSV(baseCol, 0.012f, 0.06f, -0.11f),
                Deep = ShiftHSV(baseCol, 0.018f, 0.09f, -0.20f),
                Light = ShiftHSV(baseCol, -0.005f, -0.05f, 0.12f),
                IsLight = false,
            };
        }

        Color ItemCol(string slot, string id) => Hex(C.ItemHex(_data.ItemColor(slot, id)));
        float ItemK(string slot, string id) => 0.7f + _data.ItemSize(slot, id) * 0.6f;

        static Color PaletteColor((string id, string hex, bool breaksRule)[] items, string id, string fallback)
        {
            var c = items.FirstOrDefault(x => x.id == id);
            return Hex(c.hex ?? fallback);
        }

        // =====================================================================
        // RigMetrics — Single Source of Truth for Proportions & Anchor Snapping
        // =====================================================================

        struct RigMetrics
        {
            public float cx;
            public float hw;
            public float headTop;
            public float chinY;
            public float chinHalfW;
            public float cheekFactor;
            public float earX, earY, earRx, earRy;
            public float earLobeX, earLobeY;
            public float eyeY, eyeGap, eyeW, eyeH, eyeTilt;
            public float browY;
            public float noseY;
            public float mouthY;
            public float neckW;
            public float collarTopY;
            public float bodyW;       // Half ribcage/torso width (strictly separated from arms!)
            public float armW;        // Natural upper-arm width (scales with chubby & shoulders)
            public float shoulderW;   // Total half width across shoulders + outer arms
            public float torsoBottomY;
            public float domeW;
            public float frontTopY;
        }

        RigMetrics ComputeRig(CharacterData d)
        {
            var L = d.looks;
            float fw = L.Get("faceWidth");
            float chin = L.Get("chin");
            float cheek = L.Get("cheek");
            float chubby = L.Get("chubby");
            float shoulders = L.Get("shoulders");

            float hw = 38.5f + fw * 7.5f + chubby * 3.0f;
            float headTop = 37f;
            float chinY = 132.5f + chin * 7.0f;
            float chinHalfW = Mathf.Lerp(15.5f, 8.5f, chin) + chubby * 2.2f;
            float cheekFactor = Mathf.Lerp(0.94f, 1.04f, cheek) + chubby * 0.03f;

            float earX = hw + 1.0f;
            float earY = 98.5f;
            float earRx = 5.4f;
            float earRy = 8.4f;

            float eyeSize = L.Get("eyeSize");
            float eyeOpen = L.Get("eyeOpen");
            float eyeW = 6.6f + eyeSize * 3.0f;
            float eyeH = Mathf.Lerp(3.7f, eyeW * 0.96f, Mathf.Lerp(0.28f, 1.0f, eyeOpen));
            float eyeGap = 15.2f + L.Get("eyeGap") * 5.8f;

            float neckW = 10.2f + chubby * 3.6f + fw * 1.4f;
            float collarTopY = 148.0f + chin * 4.5f;

            // Anatomical torso + upper-arm separation: slim builds stay slender with realistic arm thickness,
            // broader/chubbier builds expand both ribcage and upper arms proportionally.
            float bodyW = 29.0f + shoulders * 9.5f + chubby * 10.0f;
            float armW = 13.0f + chubby * 5.5f + shoulders * 2.2f;
            float shoulderW = bodyW + armW;

            float frontTopY = Mathf.Max(18f, 32f - VolY * 0.72f);

            return new RigMetrics
            {
                cx = 100f,
                hw = hw,
                headTop = headTop,
                chinY = chinY,
                chinHalfW = chinHalfW,
                cheekFactor = cheekFactor,
                earX = earX,
                earY = earY,
                earRx = earRx,
                earRy = earRy,
                earLobeX = earX + 0.9f,
                earLobeY = earY + earRy - 1.4f,
                eyeY = 93.5f,
                eyeGap = eyeGap,
                eyeW = eyeW,
                eyeH = eyeH,
                eyeTilt = (L.Get("eyeTilt") - 0.5f) * 3.0f,
                browY = 80.5f - (L.Get("browHeight") - 0.5f) * 6.0f,
                noseY = 104.5f + (L.Get("noseHeight") - 0.5f) * 4.5f,
                mouthY = 117.8f,
                neckW = neckW,
                collarTopY = collarTopY,
                bodyW = bodyW,
                armW = armW,
                shoulderW = shoulderW,
                torsoBottomY = 268.0f,
                domeW = hw * 0.94f,
                frontTopY = frontTopY,
            };
        }

        // =====================================================================
        // Core Draw Pipeline (Strict 14-Layer Z-Order Stack)
        // =====================================================================

        Painter2D _p;
        Vector2 _o;
        Vector2 _cur; // Track current pen point for exact cubic elevation (bypasses Unity 6 QuadraticCurveTo bug!)
        float _k;
        float _heightScale = 1f;

        Vector2 P(float x, float y) => _o + new Vector2(100f + (x - 100f) * _heightScale,
            206f + (y - 206f) * _heightScale) * _k;
        float S(float v) => v * _k * _heightScale;

        void Draw(MeshGenerationContext ctx)
        {
            if (_data == null) return;
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;

            _heightScale = HeadOnly || Crop.HasValue ? 1f : _data.HeightCm / (float)C.HeightMaxCm;

            bool tallTop = _data.head == "patka" || _data.head == "kopiah" || _data.hair == "bun" || _data.hair == "ponytail";
            Rect view = Crop.HasValue
                ? Crop.Value
                : HairTile
                ? new Rect(22, 0, 156, 156)
                : HeadOnly
                    ? (tallTop ? new Rect(22, 0, 156, 156) : new Rect(26, 4, 148, 148))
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

            ReadHairTune(d);
            RigMetrics rig = ComputeRig(d);

            SkinPal skin = MakeSkinPal(L.Get("skinTone"), L.Get("skinWarm"));
            HairPal hair = MakeHairPal(HairColor(d.hairColor));
            Color browCol = hideHair ? Hex("#3B2A20") : ShiftHSV(hair.Base, 0f, -0.05f, 0.05f);
            Color eyeHex = Hex(C.EyeHex(d.eyeColor));
            Color lipCol = PaletteColor(C.LipColors, d.lipColor, "#D9777F");

            // Layer 1: Back Hair
            if (!hideHair) DrawBackHair(d.hair, hair, rig);

            // Layer 2: Hijab Back Drape
            if (hijab) DrawHijabBack(rig);

            // Layer 3: Torso, Short/Long Sleeves, Thai School Shirt & Outerwear Base
            DrawTorsoAndUniform(d, skin, rig);

            // Layer 4: Slender Tapered Neck + Cast Chin Shadow
            DrawNeck(skin, rig);

            // Layer 5: Collar & Outerwear Neckline Overlay
            DrawCollarOverlay(d, rig);

            // Layer 6: Necklace (hidden cleanly under hijab)
            if (!hijab && d.neck != "none") DrawNecklace(d.neck, rig);

            // Layer 7: Ears + Earrings (hidden cleanly under hijab)
            if (!hijab)
            {
                DrawEars(skin, rig);
                if (d.ears != "none") DrawEarrings(d.ears, rig);
            }

            // Layer 8: Face Contour + Soft Marks
            DrawFaceBase(skin, rig);
            DrawMarks(L, skin, rig);

            // Layer 9: Facial Features (Eyes, Brows, Lineless Shaded Nose, Mouth)
            DrawEyes(L, skin, eyeHex, rig);
            DrawBrows(L, browCol, rig);
            DrawNose(L, skin, rig);
            DrawMouth(L, skin, lipCol, rig);

            // Layer 10 & 11: Forehead Cast Shadow + Front Hair + Highlight Ribbon (or Hijab Front)
            if (!hideHair)
            {
                if (C.ShortStudentHair.Contains(d.hair))
                    DrawStudentHair(d.hair, hair, skin, rig);
                else
                    DrawFrontHair(d.hair, hair, skin, rig);
            }
            else if (hijab)
            {
                DrawHijabFront(rig);
            }

            // Layer 12: Front-Draped Hair (Woven Braids / Long Collarbone Strands)
            if (!hideHair && d.hair == "braids")
                DrawFrontBraids(hair, rig);

            // Layer 13: Headwear (kopiah, patka, headband, hairclip)
            if (d.head != "none" && !hijab)
                DrawHeadwear(d.head, rig);

            // Layer 14: Glasses
            if (d.glasses != "none")
                DrawGlasses(d.glasses, rig);

            // Layer 15: Clean Surface Veil Fade (prevents UI Toolkit per-layer alpha X-ray bleed-through)
            float dim = ComputeDimFade();
            if (dim > 0.001f)
            {
                var veil = parent != null && parent.resolvedStyle.backgroundColor.a > 0.5f
                    ? parent.resolvedStyle.backgroundColor
                    : Color.white;
                veil.a = Mathf.Clamp01(dim);
                _p.fillColor = veil;
                _p.BeginPath();
                _p.MoveTo(new Vector2(r.x, r.y));
                _p.LineTo(new Vector2(r.xMax, r.y));
                _p.LineTo(new Vector2(r.xMax, r.yMax));
                _p.LineTo(new Vector2(r.x, r.yMax));
                _p.ClosePath();
                _p.Fill();
            }
        }

        float ComputeDimFade()
        {
            if (_dimFade > 0.001f) return _dimFade;
            var cur = (VisualElement)this;
            for (int depth = 0; depth < 4 && cur != null; depth++, cur = cur.parent)
            {
                if (cur.ClassListContains("disabled") || cur.ClassListContains("refused") || cur.ClassListContains("off"))
                    return 0.52f;
            }
            return 0f;
        }

        // =====================================================================
        // Hair Tune Parameters (All 15 Sliders in CreationCatalog.HairSliders)
        // =====================================================================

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

        float Tune(string key) => _data.HairTune(key);
        float VolX => (_hVol - 0.5f) * 8f;
        float VolY => (_hVol - 0.5f) * 9f;
        float BackX => (_hBack - 0.5f) * 14f;
        float BangY => (_hBang - 0.5f) * 12f;
        float PartOffset => (_hPart - 0.5f) * 28f;

        // =====================================================================
        // LAYER 3–5: Torso, Thai School Uniforms (4) & Outerwear (4) + Neck
        // =====================================================================

        void DrawTorsoAndUniform(CharacterData d, SkinPal skin, RigMetrics r)
        {
            bool sailor = d.shirt.StartsWith("sailor");
            bool longSleeve = d.shirt.EndsWith("_long");
            bool hasOuter = d.sweater != "none";

            float loose = hasOuter ? 2.0f + (_data.ItemSize("sweater", d.sweater) - 0.5f) * 5.0f : 0f;
            float bodyW = r.bodyW + loose * 0.55f;
            float armW = r.armW + loose * 0.45f;
            float shW = bodyW + armW;
            float topY = r.collarTopY;
            float botY = r.torsoBottomY;
            float cx = r.cx;
            float nw = r.neckW;

            FabricPal shirtPal = MakeFabricPal(Hex("#FFFFFF"));
            FabricPal swPal = hasOuter ? MakeFabricPal(ItemCol("sweater", d.sweater)) : shirtPal;

            // Natural angled upper arms continuing directly from shoulder cap for short-sleeve shirts
            float sleeveOutY = topY + 34f;
            float sleeveInY = topY + 36.5f;
            float sleeveFlare = sailor ? 2.6f : 1.8f;

            if (!longSleeve && !hasOuter)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    // Arm inner edge starts neatly at ribcage side (bodyW), outer edge follows natural arm slope
                    float armInTop = cx + s * (bodyW - 1.5f);
                    float armOutTop = cx + s * (shW - 0.5f);
                    float armInBot = cx + s * (bodyW + 3.0f);
                    float armOutBot = cx + s * (shW + 5.5f);

                    // Main arm limb (continuous angled drape, proportional armW — never a skinny vertical stick!)
                    FillPath(skin.Base, () =>
                    {
                        Begin(P(armInTop, sleeveInY - 6f));
                        LineTo(P(armOutTop, sleeveOutY - 6f));
                        CubicTo(P(armOutTop + s * 2.2f, sleeveOutY + 26f), P(armOutBot - s * 1.2f, botY - 30f), P(armOutBot, botY));
                        LineTo(P(armInBot, botY));
                        CubicTo(P(armInBot - s * 1.0f, botY - 30f), P(armInTop + s * 1.2f, sleeveInY + 26f), P(armInTop, sleeveInY - 6f));
                        Close();
                    });

                    // Soft cast shadow on upper arm directly under the short-sleeve opening
                    FillPath(skin.Shadow, () =>
                    {
                        Begin(P(armInTop, sleeveInY - 2f));
                        LineTo(P(armOutTop + s * 0.4f, sleeveOutY - 2f));
                        LineTo(P(armOutTop + s * 1.0f, sleeveOutY + 6.0f));
                        QuadTo(P((armInTop + armOutTop) * 0.5f, sleeveInY + 5.2f), P(armInTop + s * 0.5f, sleeveInY + 4.5f));
                        Close();
                    });

                    // Subtle inner-arm shadow separating arm cleanly from white torso side
                    StrokeCurve(Alpha(skin.Shadow, 0.50f), 1.6f,
                        P(armInTop + s * 1.4f, sleeveInY + 1f),
                        P(armInTop + s * 2.4f, sleeveInY + 32f),
                        P(armInBot + s * 0.6f, botY));
                }
            }

            // Main torso + continuous shoulder-to-sleeve silhouette
            Color bodyFill = hasOuter ? swPal.Base : shirtPal.Base;
            FillPath(bodyFill, () =>
            {
                if (!longSleeve && !hasOuter)
                {
                    float slOutX = shW + sleeveFlare;
                    float slInX = bodyW + 0.8f;
                    float hemW = bodyW + 1.5f;
                    Begin(P(cx - nw - 5f, topY));
                    // Left shoulder cap flowing smoothly into angled short sleeve
                    CubicTo(P(cx - bodyW * 0.82f, topY + 2.5f), P(cx - shW + 2f, topY + 9f), P(cx - slOutX, sleeveOutY));
                    // Curved sleeve hem wrapping organically around upper arm
                    QuadTo(P(cx - (slOutX + slInX) * 0.5f, sleeveInY + 1.8f), P(cx - slInX, sleeveInY));
                    // Natural torso side descending smoothly past ribcage
                    CubicTo(P(cx - bodyW - 0.5f, sleeveInY + 22f), P(cx - hemW, botY - 26f), P(cx - hemW, botY));
                    LineTo(P(cx + hemW, botY));
                    CubicTo(P(cx + hemW, botY - 26f), P(cx + bodyW + 0.5f, sleeveInY + 22f), P(cx + slInX, sleeveInY));
                    // Right curved sleeve hem
                    QuadTo(P(cx + (slOutX + slInX) * 0.5f, sleeveInY + 1.8f), P(cx + slOutX, sleeveOutY));
                    // Right shoulder cap back to collar
                    CubicTo(P(cx + shW - 2f, topY + 9f), P(cx + bodyW * 0.82f, topY + 2.5f), P(cx + nw + 5f, topY));
                    Close();
                }
                else
                {
                    float slBotX = shW + 5.5f;
                    Begin(P(cx - nw - 5f, topY));
                    CubicTo(P(cx - bodyW * 0.82f, topY + 2.5f), P(cx - shW + 1f, topY + 11f), P(cx - slBotX, botY));
                    LineTo(P(cx + slBotX, botY));
                    CubicTo(P(cx + shW - 1f, topY + 11f), P(cx + bodyW * 0.82f, topY + 2.5f), P(cx + nw + 5f, topY));
                    Close();
                }
            });

            // Armpit crease + sleeve hem / sleeve separation shading (strictly INSIDE silhouette!)
            if (!longSleeve && !hasOuter)
            {
                float slOutX = shW + sleeveFlare;
                float slInX = bodyW + 0.8f;
                foreach (int s in new[] { -1, 1 })
                {
                    // Soft folded sleeve cuff rim
                    StrokeCurve(shirtPal.Shade, 2.2f,
                        P(cx + s * (slOutX - 0.6f), sleeveOutY - 1.2f),
                        P(cx + s * ((slOutX + slInX) * 0.5f), sleeveInY + 0.4f),
                        P(cx + s * slInX, sleeveInY - 0.8f));
                    // Subtle armpit fold crease separating sleeve cap from chest
                    StrokeCurve(Alpha(shirtPal.Deep, 0.72f), 1.8f,
                        P(cx + s * (bodyW - 1.5f), topY + 24f),
                        P(cx + s * (bodyW + 0.6f), topY + 31f),
                        P(cx + s * slInX, sleeveInY));
                }
            }
            else
            {
                Color creaseCol = hasOuter ? swPal.Shade : shirtPal.Shade;
                foreach (int s in new[] { -1, 1 })
                {
                    // Natural ribcage-to-sleeve separation seam (same bodyW anchor as short sleeve!)
                    StrokeCurve(creaseCol, 2.6f,
                        P(cx + s * (bodyW - 0.5f), topY + 26f),
                        P(cx + s * (bodyW + 1.2f), topY + 52f),
                        P(cx + s * (bodyW + 2.5f), botY));
                }
            }

            // Outerwear details
            if (d.sweater == "cardigan")
            {
                FillPath(shirtPal.Base, () =>
                {
                    Begin(P(cx - nw - 6f, topY));
                    LineTo(P(cx, topY + 41f));
                    LineTo(P(cx + nw + 6f, topY));
                    Close();
                });
                _p.strokeColor = swPal.Shade;
                _p.lineWidth = S(4.0f);
                Begin(P(cx - nw - 5f, topY + 1f));
                LineTo(P(cx, topY + 41f));
                LineTo(P(cx + nw + 5f, topY + 1f));
                _p.Stroke();
                FillRect(swPal.Shade, cx - 1.3f, topY + 40f, 2.6f, botY - (topY + 40f));
                foreach (float dy in new[] { 46f, 56f, 66f })
                    FillEllipse(swPal.Light, cx, topY + dy, 1.7f, 1.7f);
            }
            else if (d.sweater == "track_jacket")
            {
                FillPath(shirtPal.Base, () =>
                {
                    Begin(P(cx - nw - 4f, topY));
                    LineTo(P(cx, topY + 26f));
                    LineTo(P(cx + nw + 4f, topY));
                    Close();
                });
                FillRect(swPal.Deep, cx - 1.1f, topY + 25f, 2.2f, botY - (topY + 25f));
                FillRoundRect(Hex("#D8DFE8"), cx - 1.5f, topY + 25f, 3.0f, 5.2f, 1.2f);
                foreach (int s in new[] { -1, 1 })
                {
                    StrokeCurve(Alpha(Color.white, 0.88f), 2.3f,
                        P(cx + s * (nw + 12f), topY + 4f),
                        P(cx + s * (shW - 7f), topY + 16f),
                        P(cx + s * (shW - 4f), botY - 4f));
                }
            }
            else if (d.sweater == "hoodie")
            {
                // Cozy sculpted hood sitting smoothly behind the neck/collar
                FillPath(swPal.Shade, () =>
                {
                    Begin(P(cx - nw - 15f, topY + 7f));
                    CubicTo(P(cx - nw - 15f, topY - 4f), P(cx - nw - 2f, topY - 7f), P(cx, topY - 3f));
                    CubicTo(P(cx + nw + 2f, topY - 7f), P(cx + nw + 15f, topY - 4f), P(cx + nw + 15f, topY + 7f));
                    QuadTo(P(cx, topY + 24f), P(cx - nw - 15f, topY + 7f));
                    Close();
                });
                FillPath(shirtPal.Base, () =>
                {
                    Begin(P(cx - nw - 4f, topY));
                    LineTo(P(cx, topY + 24f));
                    LineTo(P(cx + nw + 4f, topY));
                    Close();
                });
                StrokeCurve(swPal.Light, 3.0f,
                    P(cx - nw - 12f, topY + 5f),
                    P(cx, topY + 25f),
                    P(cx + nw + 12f, topY + 5f));
                foreach (int s in new[] { -1, 1 })
                {
                    float dx = cx + s * 10.8f;
                    StrokeCurve(Hex("#E8ECF4"), 2.0f,
                        P(dx, topY + 16f),
                        P(dx + s * 1.0f, topY + 30f),
                        P(dx + s * 0.4f, topY + 43f));
                    StrokeLine(Hex("#9BA5B8"), 2.2f, P(dx + s * 0.5f, topY + 40f), P(dx + s * 0.4f, topY + 45f));
                }
                FillPath(swPal.Shade, () =>
                {
                    Begin(P(cx - shW * 0.42f, topY + 74f));
                    LineTo(P(cx - shW * 0.34f, topY + 48f));
                    LineTo(P(cx + shW * 0.34f, topY + 48f));
                    LineTo(P(cx + shW * 0.42f, topY + 74f));
                    Close();
                });
            }

            // Plain Thai Student Shirt details (placket, buttons, pocket scaled smoothly to shoulderW)
            if (!hasOuter && !sailor)
            {
                FillRect(shirtPal.Shade, cx - 3.0f, topY + 12f, 6.0f, botY - (topY + 12f));
                foreach (float dy in new[] { 27f, 44f, 61f })
                    FillEllipse(shirtPal.Deep, cx, topY + dy, 1.55f, 1.55f);

                float pw = 14.8f, ph = 16.0f;
                float px = cx + Mathf.Clamp(bodyW * 0.34f, 10.5f, bodyW - pw - 3.0f);
                float py = topY + 26f;
                FillPath(shirtPal.Shade, () =>
                {
                    Begin(P(px, py));
                    LineTo(P(px + pw, py));
                    LineTo(P(px + pw, py + ph - 4f));
                    QuadTo(P(px + pw * 0.5f, py + ph + 3f), P(px, py + ph - 4f));
                    Close();
                });
                FillRect(shirtPal.Deep, px, py, pw, 2.0f);
                Color emb = Hex("#2A59B8");
                for (int i = 0; i < 3; i++)
                    FillEllipse(emb, px + 4.4f + i * 3.0f, py - 3.6f, 1.0f, 1.0f);
                FillRect(emb, px + 3.4f, py + 5.4f, 8.0f, 1.8f);
            }

            // Thai Sailor School Blouse details (all curves cubic-elevated = 0 spikes!)
            if (!hasOuter && sailor)
            {
                float edgeW = Mathf.Min(bodyW + 2f, nw + 19f);
                FillPath(shirtPal.Deep, () =>
                {
                    Begin(P(cx - edgeW, topY + 6f));
                    QuadTo(P(cx - edgeW + 4f, topY + 29f), P(cx, topY + 34f));
                    QuadTo(P(cx + edgeW - 4f, topY + 29f), P(cx + edgeW, topY + 6f));
                    Close();
                });
                FillPath(shirtPal.Base, () =>
                {
                    Begin(P(cx - edgeW + 1f, topY + 4f));
                    QuadTo(P(cx - edgeW + 6f, topY + 26f), P(cx, topY + 31f));
                    QuadTo(P(cx + edgeW - 6f, topY + 26f), P(cx + edgeW - 1f, topY + 4f));
                    Close();
                });
                Color navy = Hex("#1F3263");
                _p.strokeColor = navy;
                _p.lineWidth = S(2.0f);
                Begin(P(cx - edgeW + 4f, topY + 8f));
                QuadTo(P(cx - edgeW + 8f, topY + 23f), P(cx, topY + 27.5f));
                QuadTo(P(cx + edgeW - 8f, topY + 23f), P(cx + edgeW - 4f, topY + 8f));
                _p.Stroke();

                float bowY = topY + 27f;
                FillPath(Hex("#1A2A54"), () =>
                {
                    Begin(P(cx - 2f, bowY));
                    LineTo(P(cx - 9f, bowY + 18f));
                    LineTo(P(cx - 3f, bowY + 16f));
                    Close();
                });
                FillPath(Hex("#1A2A54"), () =>
                {
                    Begin(P(cx + 2f, bowY));
                    LineTo(P(cx + 9f, bowY + 18f));
                    LineTo(P(cx + 3f, bowY + 16f));
                    Close();
                });
                foreach (int s in new[] { -1, 1 })
                {
                    FillPath(Hex("#283F7A"), () =>
                    {
                        Begin(P(cx, bowY - 1f));
                        CubicTo(P(cx + s * 12f, bowY - 9f), P(cx + s * 14f, bowY + 7f), P(cx, bowY + 2f));
                        Close();
                    });
                }
                FillEllipse(Hex("#162347"), cx, bowY + 0.5f, 3.1f, 2.7f);
            }
        }

        void DrawNeck(SkinPal skin, RigMetrics r)
        {
            float cx = r.cx, nw = r.neckW, topY = r.collarTopY;
            float neckTop = r.chinY - 14f;

            // Neck base stays strictly tucked behind white collar flaps (0px skin peeking outside collar!)
            FillPath(skin.Base, () =>
            {
                Begin(P(cx - nw, neckTop));
                CubicTo(P(cx - nw, topY - 8f), P(cx - nw - 2.5f, topY), P(cx - nw - 5.5f, topY + 7f));
                QuadTo(P(cx, topY + 19f), P(cx + nw + 5.5f, topY + 7f));
                CubicTo(P(cx + nw + 2.5f, topY), P(cx + nw, topY - 8f), P(cx + nw, neckTop));
                Close();
            });

            // Crisp curved cast chin shadow across upper neck
            FillPath(skin.Shadow, () =>
            {
                Begin(P(cx - nw - 0.4f, r.chinY - 7f));
                CubicTo(P(cx - nw * 0.65f, r.chinY + 9.5f), P(cx + nw * 0.65f, r.chinY + 9.5f), P(cx + nw + 0.4f, r.chinY - 7f));
                LineTo(P(cx + nw + 0.4f, neckTop));
                LineTo(P(cx - nw - 0.4f, neckTop));
                Close();
            });
        }

        void DrawCollarOverlay(CharacterData d, RigMetrics r)
        {
            bool sailor = d.shirt.StartsWith("sailor");
            bool hasOuter = d.sweater != "none";
            if (sailor && !hasOuter) return;

            float cx = r.cx, nw = r.neckW, topY = r.collarTopY;
            FabricPal shirtPal = MakeFabricPal(Hex("#FFFFFF"));

            if (d.sweater == "sweater")
            {
                FabricPal swPal = MakeFabricPal(ItemCol("sweater", "sweater"));
                StrokeCurve(swPal.Shade, 5.2f,
                    P(cx - nw - 8f, topY + 4f),
                    P(cx, topY + 21f),
                    P(cx + nw + 8f, topY + 4f));
            }

            Color flapShadow = hasOuter ? Alpha(Hex("#0D1628"), 0.24f) : shirtPal.Deep;
            foreach (int s in new[] { -1, 1 })
            {
                FillPath(flapShadow, () =>
                {
                    Begin(P(cx + s * (nw + 2f), topY));
                    LineTo(P(cx + s * (nw + 11f), topY + 15f));
                    LineTo(P(cx + s * 2f, topY + 15f));
                    Close();
                });
                FillPath(shirtPal.Base, () =>
                {
                    Begin(P(cx + s * (nw + 1f), topY - 3f));
                    CubicTo(P(cx + s * (nw + 9f), topY + 1f), P(cx + s * (nw + 10f), topY + 9f), P(cx + s * (nw + 8f), topY + 13f));
                    LineTo(P(cx + s * 1.8f, topY + 11f));
                    Close();
                });
            }
        }

        // =====================================================================
        // LAYER 6–7: Necklace, Ears & Earrings
        // =====================================================================

        void DrawNecklace(string id, RigMetrics r)
        {
            Color col = ItemCol("neck", id);
            float k = ItemK("neck", id);
            float cx = r.cx, nw = r.neckW, topY = r.collarTopY;

            switch (id)
            {
                case "amulet":
                {
                    float drop = 16f + 6f * k;
                    StrokeCurve(col, 1.7f,
                        P(cx - nw - 1.5f, topY - 1f),
                        P(cx, topY + drop + 4f),
                        P(cx + nw + 1.5f, topY - 1f));
                    float pw = 7.4f * k, ph = 9.8f * k;
                    float py = topY + drop - 2.5f;
                    FillRoundRect(col, cx - pw * 0.5f, py, pw, ph, 3.0f * k);
                    FillRoundRect(ShiftHSV(col, -0.015f, 0.1f, -0.32f),
                        cx - pw * 0.34f, py + ph * 0.15f, pw * 0.68f, ph * 0.70f, 1.8f * k);
                    FillEllipse(Color.Lerp(col, Color.white, 0.65f),
                        cx - pw * 0.14f, py + ph * 0.30f, 1.0f * k, 1.0f * k);
                    break;
                }
                case "cross":
                {
                    float drop = 15f + 5f * k;
                    StrokeCurve(col, 1.5f,
                        P(cx - nw - 1.5f, topY - 1f),
                        P(cx, topY + drop + 2f),
                        P(cx + nw + 1.5f, topY - 1f));
                    float py = topY + drop - 1.5f;
                    StrokeLine(col, 2.3f * k, P(cx, py), P(cx, py + 12f * k));
                    StrokeLine(col, 2.3f * k, P(cx - 4.2f * k, py + 4.2f * k), P(cx + 4.2f * k, py + 4.2f * k));
                    break;
                }
                case "mala":
                {
                    int n = 9;
                    float beadR = 2.9f * k;
                    Color hi = Color.Lerp(col, Color.white, 0.36f);
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)(n - 1);
                        float bx = Mathf.Lerp(cx - nw - 1.5f, cx + nw + 1.5f, t);
                        float by = topY + Mathf.Sin(t * Mathf.PI) * (15.5f + 2f * k);
                        FillEllipse(col, bx, by, beadR, beadR);
                        FillEllipse(hi, bx - beadR * 0.3f, by - beadR * 0.3f, beadR * 0.32f, beadR * 0.32f);
                    }
                    break;
                }
            }
        }

        void DrawEars(SkinPal skin, RigMetrics r)
        {
            foreach (int s in new[] { -1, 1 })
            {
                float ex = r.cx + s * r.earX;
                FillEllipse(skin.Base, ex, r.earY, r.earRx, r.earRy, s * 0.09f);
                FillEllipse(skin.EarInner, ex - s * 0.9f, r.earY + 0.6f, r.earRx * 0.56f, r.earRy * 0.58f, s * 0.09f);
                FillEllipse(skin.Base, ex - s * 1.9f, r.earY + 1.0f, r.earRx * 0.30f, r.earRy * 0.36f, s * 0.09f);
            }
        }

        void DrawEarrings(string id, RigMetrics r)
        {
            Color col = ItemCol("ears", id);
            float k = ItemK("ears", id);
            Color hi = Color.Lerp(col, Color.white, 0.6f);

            foreach (int s in new[] { -1, 1 })
            {
                float ex = r.cx + s * r.earLobeX;
                float ey = r.earLobeY;
                if (id == "studs")
                {
                    FillEllipse(col, ex, ey, 2.5f * k, 2.5f * k);
                    FillEllipse(hi, ex - 0.7f * k, ey - 0.7f * k, 0.85f * k, 0.85f * k);
                }
                else if (id == "hoops")
                {
                    float rad = 4.6f * k;
                    StrokeEllipse(col, 2.0f * Mathf.Clamp(k, 0.8f, 1.25f), ex + s * 0.4f, ey + rad - 0.5f, rad, rad);
                }
            }
        }

        // =====================================================================
        // LAYER 8–9: Face Contour, Marks, Eyes, Brows, Lineless Nose, Mouth
        // =====================================================================

        void DrawFaceBase(SkinPal skin, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, top = r.headTop, chinY = r.chinY;
            float cw = r.chinHalfW + 10.5f;
            float cf = r.cheekFactor;

            FillPath(skin.Base, () =>
            {
                Begin(P(cx, top));
                CubicTo(P(cx + hw * 0.74f, top), P(cx + hw * 1.03f, top + 20f), P(cx + hw, 92f));
                CubicTo(P(cx + hw * cf, 115f), P(cx + cw, chinY - 2f), P(cx, chinY));
                CubicTo(P(cx - cw, chinY - 2f), P(cx - hw * cf, 115f), P(cx - hw, 92f));
                CubicTo(P(cx - hw * 1.03f, top + 20f), P(cx - hw * 0.74f, top), P(cx, top));
                Close();
            });
        }

        void DrawMarks(Looks L, SkinPal skin, RigMetrics r)
        {
            float blush = L.Get("blush");
            if (blush > 0.02f)
            {
                float a = Mathf.Lerp(0.05f, 0.34f, blush);
                foreach (int s in new[] { -1, 1 })
                {
                    float bx = r.cx + s * (r.hw * 0.56f);
                    float by = 105.0f;
                    FillEllipse(Alpha(skin.Blush, a * 0.52f), bx, by, 8.0f, 4.7f);
                    FillEllipse(Alpha(skin.Blush, a * 0.78f), bx, by, 5.5f, 3.1f);
                }
            }

            float freckles = L.Get("freckles");
            if (freckles > 0.05f)
            {
                Color fc = Alpha(skin.Deep, Mathf.Lerp(0.12f, 0.54f, freckles));
                float scale = r.hw / 40f;
                float[,] pts =
                {
                    { -21f, 102.5f }, { -17f, 105.0f }, { -19.5f, 107.6f }, { -13.5f, 103.0f },
                    {  21f, 102.5f }, {  17f, 105.0f }, {  19.5f, 107.6f }, {  13.5f, 103.0f },
                    {  -3.5f, 103.2f }, { 3.5f, 103.6f },
                };
                for (int i = 0; i < pts.GetLength(0); i++)
                    FillEllipse(fc, r.cx + pts[i, 0] * scale, pts[i, 1], 0.9f, 0.9f);
            }

            float mole = L.Get("mole");
            if (mole > 0.3f)
            {
                float mx = r.cx + r.hw * 0.44f;
                float my = mole < 0.65f ? 109.5f : 115.5f;
                FillEllipse(ShiftHSV(skin.Deep, 0f, 0.05f, -0.22f), mx, my, 1.15f, 1.15f);
            }
        }

        void DrawEyes(Looks L, SkinPal skin, Color irisCol, RigMetrics r)
        {
            Color lashCol = Hex("#261C1E");
            Color irisTopShade = Alpha(Hex("#14101B"), 0.25f);
            Color irisGlow = Alpha(ShiftHSV(irisCol, 0.01f, 0.08f, 0.22f), 0.55f);
            Color scleraShade = Alpha(Hex("#B4C5E0"), 0.26f);

            float ew = r.eyeW, eh = r.eyeH, ey = r.eyeY, tilt = r.eyeTilt;
            float irisR = Mathf.Min(ew * 0.64f, Mathf.Max(3.2f, eh * 0.88f));

            foreach (int s in new[] { -1, 1 })
            {
                float ex = r.cx + s * r.eyeGap;

                if (_blink)
                {
                    StrokeCurve(lashCol, 2.4f,
                        P(ex - ew * 0.85f, ey + 0.4f),
                        P(ex, ey + 4.4f),
                        P(ex + ew * 0.85f, ey + 0.4f));
                    continue;
                }

                // Subtle eyelid crease above eye
                StrokeCurve(Alpha(skin.Shadow, 0.60f), 1.15f,
                    P(ex - s * ew * 0.66f, ey - eh - 1.5f + tilt * 0.25f),
                    P(ex, ey - eh - 3.3f),
                    P(ex + s * ew * 0.66f, ey - eh - 1.3f - tilt * 0.35f));

                // Clean white sclera oval
                FillEllipse(Color.white, ex, ey, ew, eh, -s * tilt * 0.03f);

                // Upper sclera shadow crescent (cubic-elevated = 0 spikes!)
                FillPath(scleraShade, () =>
                {
                    Begin(P(ex - ew * 0.86f, ey - eh * 0.28f));
                    QuadTo(P(ex, ey - eh * 1.05f), P(ex + ew * 0.86f, ey - eh * 0.28f));
                    QuadTo(P(ex, ey - eh * 0.52f), P(ex - ew * 0.86f, ey - eh * 0.28f));
                    Close();
                });

                // 2-Layer Iris + Pupil + Crisp Catchlight
                float ix = ex - s * 0.25f;
                float iy = ey + Mathf.Min(0.45f, eh * 0.08f);
                float irY = Mathf.Min(irisR * 1.02f, eh * 0.90f);
                FillEllipse(irisCol, ix, iy, irisR, irY);

                // Upper depth crescent inside iris
                FillPath(irisTopShade, () =>
                {
                    Begin(P(ix - irisR * 0.86f, iy - irY * 0.12f));
                    QuadTo(P(ix, iy - irY * 1.04f), P(ix + irisR * 0.86f, iy - irY * 0.12f));
                    QuadTo(P(ix, iy - irY * 0.36f), P(ix - irisR * 0.86f, iy - irY * 0.12f));
                    Close();
                });

                // Lower bright iris bounce crescent
                FillEllipse(irisGlow, ix, iy + irY * 0.45f, irisR * 0.56f, irY * 0.26f);

                // Pupil
                FillEllipse(Hex("#1A141E"), ix, iy + 0.05f, irisR * 0.45f, irY * 0.46f);

                // Single crisp glossy catchlight (10:30 position)
                FillEllipse(Color.white, ix - irisR * 0.32f, iy - irY * 0.32f,
                    Mathf.Max(1.0f, irisR * 0.27f), Mathf.Max(1.0f, irY * 0.27f));

                // Smooth tapered upper lash arc with subtle outer flick
                _p.strokeColor = lashCol;
                _p.lineWidth = S(2.35f);
                Begin(P(ex - s * ew * 0.92f, ey - eh * 0.05f + tilt * 0.35f));
                CubicTo(
                    P(ex - s * ew * 0.50f, ey - eh * 1.12f + tilt * 0.15f),
                    P(ex + s * ew * 0.55f, ey - eh * 1.14f - tilt * 0.25f),
                    P(ex + s * ew * 1.03f, ey - eh * 0.22f - tilt * 0.55f));
                _p.Stroke();
            }
        }

        void DrawBrows(Looks L, Color browCol, RigMetrics r)
        {
            float thick = Mathf.Lerp(1.9f, 4.0f, L.Get("browThick"));
            float arch = Mathf.Lerp(0.8f, 4.2f, L.Get("browArch"));
            float by = r.browY;

            foreach (int s in new[] { -1, 1 })
            {
                float bx = r.cx + s * r.eyeGap;
                StrokeCurve(browCol, thick,
                    P(bx - s * 7.2f, by + 0.9f),
                    P(bx + s * 0.6f, by - arch),
                    P(bx + s * 7.8f, by + 1.2f));
            }
        }

        void DrawNose(Looks L, SkinPal skin, RigMetrics r)
        {
            float sz = Mathf.Lerp(0.75f, 1.32f, L.Get("noseSize"));
            float shape = L.Get("noseShape");
            float cx = r.cx, ny = r.noseY;

            if (shape < 0.35f)
            {
                FillEllipse(skin.Nose, cx, ny + 1.2f, 2.3f * sz, 1.7f * sz);
            }
            else if (shape < 0.7f)
            {
                FillPath(skin.Nose, () =>
                {
                    Begin(P(cx - 0.3f, ny - 3.6f * sz));
                    CubicTo(P(cx + 2.4f * sz, ny + 0.2f), P(cx + 2.9f * sz, ny + 2.4f * sz), P(cx + 0.2f, ny + 3.0f * sz));
                    CubicTo(P(cx - 2.1f * sz, ny + 3.0f * sz), P(cx - 2.3f * sz, ny + 1.1f * sz), P(cx - 0.3f, ny - 3.6f * sz));
                    Close();
                });
            }
            else
            {
                FillEllipse(skin.Nose, cx, ny + 1.0f, 3.1f * sz, 2.2f * sz);
                FillEllipse(Alpha(skin.Shadow, 0.55f), cx - 2.3f * sz, ny + 1.6f, 0.9f * sz, 0.7f * sz);
                FillEllipse(Alpha(skin.Shadow, 0.55f), cx + 2.3f * sz, ny + 1.6f, 0.9f * sz, 0.7f * sz);
            }
        }

        void DrawMouth(Looks L, SkinPal skin, Color lipColor, RigMetrics r)
        {
            float cx = r.cx, my = r.mouthY;
            float mw = Mathf.Lerp(6.2f, 12.2f, L.Get("mouthWidth"));
            float smile = L.Get("smile");
            float lipStrength = L.Get("lips");
            Color lineCol = Color.Lerp(skin.DefaultLip, ShiftHSV(lipColor, 0f, 0.05f, -0.15f), lipStrength * 0.85f);

            if (smile > 0.72f)
            {
                float openH = Mathf.Lerp(4.8f, 8.2f, (smile - 0.72f) / 0.28f);
                if (lipStrength > 0.15f)
                    FillEllipse(Alpha(lipColor, lipStrength * 0.48f), cx, my + openH * 0.45f, mw * 1.02f, openH * 0.65f);

                FillPath(Hex("#9A3D4B"), () =>
                {
                    Begin(P(cx - mw, my - 1.0f));
                    QuadTo(P(cx, my + 0.4f), P(cx + mw, my - 1.0f));
                    CubicTo(P(cx + mw * 0.84f, my + openH + 1.0f), P(cx - mw * 0.84f, my + openH + 1.0f), P(cx - mw, my - 1.0f));
                    Close();
                });

                float tw = mw * 0.82f;
                FillPath(Color.white, () =>
                {
                    Begin(P(cx - tw, my - 0.5f));
                    QuadTo(P(cx, my + 0.3f), P(cx + tw, my - 0.5f));
                    LineTo(P(cx + tw * 0.92f, my + 2.0f));
                    QuadTo(P(cx, my + 2.5f), P(cx - tw * 0.92f, my + 2.0f));
                    Close();
                });

                FillEllipse(Hex("#E97280"), cx, my + openH * 0.72f, mw * 0.44f, openH * 0.26f);
            }
            else
            {
                float curveDip = Mathf.Lerp(-1.4f, 4.8f, smile / 0.72f);
                if (lipStrength > 0.12f)
                    FillEllipse(Alpha(lipColor, lipStrength * 0.55f), cx, my + curveDip * 0.45f + 0.6f, mw * 0.76f, 2.3f + lipStrength * 1.1f);

                StrokeCurve(lineCol, 2.15f,
                    P(cx - mw * 0.84f, my),
                    P(cx, my + curveDip),
                    P(cx + mw * 0.84f, my));
                FillEllipse(Alpha(skin.Shadow, 0.48f), cx, my + curveDip * 0.5f + 3.0f, mw * 0.30f, 1.0f);
            }
        }

        // =====================================================================
        // LAYER 1, 10–12: Hairstyles (All 20 Styles + 15 Hair Sliders)
        // =====================================================================

        void DrawBackHair(string id, HairPal hair, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, domeW = r.domeW;
            float crownY = r.frontTopY + 2.5f;
            float vx = VolX * 0.7f;
            float bx = BackX * 0.75f;

            switch (id)
            {
                case "earbob":
                case "bangs_bob":
                {
                    bool ear = id == "earbob";
                    float bot = ear
                        ? 131f + (_hLen - 0.5f) * 20f
                        : 148f + (_hLen - 0.5f) * 26f;
                    float sideOut = hw + (ear ? 9.5f : 11.8f) + vx + Mathf.Max(0f, bx * 0.35f);
                    float lowerOut = sideOut + (ear ? 0.5f : 2.5f) + bx * 0.45f;

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW, crownY), P(cx + sideOut + 2f, 56f), P(cx + sideOut, 96f));
                        CubicTo(P(cx + lowerOut + 2f, bot - 16f), P(cx + hw + (ear ? 4f : 7f) + bx * 0.3f, bot), P(cx + hw - 7f, bot + 3f));
                        QuadTo(P(cx, bot + 7f), P(cx - hw + 7f, bot + 3f));
                        CubicTo(P(cx - hw - (ear ? 4f : 7f) - bx * 0.3f, bot), P(cx - lowerOut - 2f, bot - 16f), P(cx - sideOut, 96f));
                        CubicTo(P(cx - sideOut - 2f, 56f), P(cx - domeW, crownY), P(cx, crownY));
                        Close();
                    });
                    break;
                }
                case "long_loose":
                {
                    float bot = 188f + (_hLen - 0.5f) * 24f;
                    float sideOut = hw + 11.5f + vx;
                    float lowerOut = sideOut + 5f + bx * 0.55f;

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW + 1f, crownY), P(cx + sideOut + 3f, 58f), P(cx + sideOut + 2f, 112f));
                        CubicTo(P(cx + lowerOut + 4f, 152f), P(cx + lowerOut + 1f, bot), P(cx + hw - 2f, bot + 7f));
                        QuadTo(P(cx, bot + 10f), P(cx - hw + 2f, bot + 7f));
                        CubicTo(P(cx - lowerOut - 1f, bot), P(cx - lowerOut - 4f, 152f), P(cx - sideOut - 2f, 112f));
                        CubicTo(P(cx - sideOut - 3f, 58f), P(cx - domeW - 1f, crownY), P(cx, crownY));
                        Close();
                    });
                    break;
                }
                case "ponytail":
                {
                    float tailLen = 136f + (_hLen - 0.5f) * 32f;
                    float tieLift = Mathf.Lerp(-8f, 16f, _hTie);
                    float anchorY = Mathf.Max(14f, 44f - tieLift);
                    float anchorX = cx + hw * 0.58f + vx * 0.3f;
                    float tailWide = 16f + bx * 0.35f;

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW, crownY), P(cx + hw + 6f, 58f), P(cx + hw + 3f, 102f));
                        CubicTo(P(cx + hw - 2f, 124f), P(cx + 14f, 132f), P(cx, 132f));
                        CubicTo(P(cx - 14f, 132f), P(cx - hw + 2f, 124f), P(cx - hw - 3f, 102f));
                        CubicTo(P(cx - hw - 6f, 58f), P(cx - domeW, crownY), P(cx, crownY));
                        Close();
                    });

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(anchorX - 8f, anchorY - 4f));
                        CubicTo(
                            P(anchorX + 26f + tailWide * 0.5f, Mathf.Max(6f, anchorY - 14f)),
                            P(anchorX + 34f + tailWide, anchorY + 38f),
                            P(anchorX + 24f + tailWide * 0.6f, tailLen - 16f));
                        CubicTo(
                            P(anchorX + 20f + tailWide * 0.3f, tailLen),
                            P(anchorX + 8f, tailLen + 4f),
                            P(anchorX + 2f, tailLen));
                        CubicTo(
                            P(anchorX + 12f, tailLen - 14f),
                            P(anchorX + 12f, anchorY + 42f),
                            P(anchorX - 2f, anchorY + 14f));
                        Close();
                    });

                    StrokeCurve(hair.Highlight, 2.8f,
                        P(anchorX + 10f, anchorY + 2f),
                        P(anchorX + 24f + tailWide * 0.3f, anchorY + 32f),
                        P(anchorX + 18f + tailWide * 0.2f, anchorY + 64f));

                    FillEllipse(Hex("#2A3D6E"), anchorX + 2f, anchorY + 2f, 6.2f, 3.8f, 0.55f);
                    break;
                }
                case "braids":
                {
                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW, crownY), P(cx + hw + 8f, 58f), P(cx + hw + 4f, 108f));
                        CubicTo(P(cx + hw + 1f, 126f), P(cx + hw - 10f, 134f), P(cx, 134f));
                        CubicTo(P(cx - hw + 10f, 134f), P(cx - hw - 1f, 126f), P(cx - hw - 4f, 108f));
                        CubicTo(P(cx - hw - 8f, 58f), P(cx - domeW, crownY), P(cx, crownY));
                        Close();
                    });
                    break;
                }
                case "bun":
                {
                    float bunR = 14f + _hBun * 8f;
                    float bunY = Mathf.Max(bunR + 2f, r.frontTopY - bunR * 0.52f);
                    FillEllipse(hair.Back, cx, bunY, bunR * 1.05f, bunR * 0.96f);
                    StrokeArc(hair.Highlight, 2.8f, cx, bunY, bunR * 0.68f, 205f, 295f);
                    FillEllipse(Hex("#2A3D6E"), cx, bunY + bunR * 0.72f, bunR * 0.68f, 3.2f);
                    break;
                }
                case "curly":
                {
                    float curlScale = 0.86f + _hCurl * 0.26f;
                    float sc = hw / 41f;
                    float[,] puffs =
                    {
                        { -42f, 62f, 15.2f }, { -46f, 84f, 16.2f }, { -43f, 108f, 15.2f }, { -35f, 128f, 14.2f },
                        {  42f, 62f, 15.2f }, {  46f, 84f, 16.2f }, {  43f, 108f, 15.2f }, {  35f, 128f, 14.2f },
                        { -26f, 39f, 17.0f }, {   0f, 34f, 18.8f }, {  26f, 39f, 17.0f },
                    };
                    float extraY = (_hLen - 0.5f) * 14f;
                    for (int i = 0; i < puffs.GetLength(0); i++)
                    {
                        float px = cx + puffs[i, 0] * sc + Mathf.Sign(puffs[i, 0]) * (vx * 0.4f + bx * 0.25f);
                        float py = puffs[i, 1] + (puffs[i, 1] > 100f ? extraY : -VolY * 0.32f);
                        float pr = (puffs[i, 2] + vx * 0.28f) * curlScale;
                        FillEllipse(hair.Back, px, py, pr, pr);
                    }
                    break;
                }
            }
        }

        void DrawFrontHair(string id, HairPal hair, SkinPal skin, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, domeW = r.domeW;
            float topY = r.frontTopY;
            float vx = VolX * 0.55f;
            float lenOff = (_hLen - 0.5f) * 10f;
            float bangBase = 68.5f + BangY * 0.65f + lenOff * 0.35f;
            float partX = cx + PartOffset * 0.55f;

            // Layer 10: Soft forehead cast shadow directly beneath bangs (all cubic-elevated = 0 spikes!)
            if (id != "buzz")
            {
                FillPath(Alpha(skin.Shadow, 0.26f), () =>
                {
                    float sy = Mathf.Clamp(bangBase + 5.0f, 58f, 80f);
                    Begin(P(cx - hw + 2f, sy - 2f));
                    QuadTo(P(cx, sy + 2.5f), P(cx + hw - 2f, sy - 2f));
                    LineTo(P(cx + hw - 2f, 54f));
                    LineTo(P(cx - hw + 2f, 54f));
                    Close();
                });
            }

            // Layer 11: Main sculpted front hair silhouette
            switch (id)
            {
                case "buzz":
                {
                    float bTop = 36f - _hLen * 3f;
                    float hairline = 59f + BangY * 0.4f;
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw + 1f, 82f));
                        CubicTo(P(cx - hw - 2f, 50f), P(cx - domeW * 0.88f, bTop), P(cx, bTop));
                        CubicTo(P(cx + domeW * 0.88f, bTop), P(cx + hw + 2f, 50f), P(cx + hw - 1f, 82f));
                        QuadTo(P(cx + hw - 5f, hairline + 3f), P(cx, hairline));
                        QuadTo(P(cx - hw + 5f, hairline + 3f), P(cx - hw + 1f, 82f));
                        Close();
                    });
                    return;
                }
                case "crew":
                {
                    float bY = Mathf.Clamp(64f + BangY * 0.55f + lenOff * 0.4f, 56f, 75f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 1f, 88f));
                        CubicTo(P(cx - hw - 6f - vx, 53f), P(cx - domeW, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW, topY + 1f), P(cx + hw + 6f + vx, 53f), P(cx + hw + 1f, 88f));
                        CubicTo(P(cx + hw - 2f, 78f), P(cx + hw - 4f, 67f), P(cx + hw - 7f, bY - 2f));
                        QuadTo(P(partX + 6f, bY - 5f), P(partX, bY - 8f));
                        QuadTo(P(cx - 14f, bY + 3f), P(cx - hw + 7f, bY));
                        CubicTo(P(cx - hw + 3f, 70f), P(cx - hw + 1f, 80f), P(cx - hw - 1f, 88f));
                        Close();
                    });
                    break;
                }
                case "twoblock":
                {
                    // Lush modern comma-curtains two-block (smooth layered side volume, no spiky horns!)
                    float bY = Mathf.Clamp(74f + BangY * 0.6f + lenOff * 0.5f, 64f, 83f);
                    float px = Mathf.Clamp(partX, cx - 12f, cx + 12f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 3f, 95f));
                        CubicTo(P(cx - hw - 12f - vx, 56f), P(cx - domeW - 4f, topY - 1f), P(cx, topY - 1f));
                        CubicTo(P(cx + domeW + 4f, topY - 1f), P(cx + hw + 12f + vx, 56f), P(cx + hw + 3f, 95f));
                        // Right sweeping comma lock
                        CubicTo(P(cx + hw - 2f, 81f), P(cx + 28f, bY + 3f), P(px + 10f, bY + 1f));
                        CubicTo(P(px + 4f, bY - 4f), P(px + 2f, bY - 11f), P(px, bY - 17f));
                        // Left sweeping comma lock
                        CubicTo(P(px - 2f, bY - 11f), P(px - 4f, bY - 4f), P(px - 11f, bY + 2f));
                        CubicTo(P(cx - 28f, bY + 3f), P(cx - hw + 2f, 81f), P(cx - hw - 3f, 95f));
                        Close();
                    });
                    // Soft downward-curving temple locks (natural volume without upward spikes)
                    foreach (int s in new[] { -1, 1 })
                    {
                        FillPath(hair.Base, () =>
                        {
                            Begin(P(cx + s * (hw + 2f), 64f));
                            CubicTo(P(cx + s * (hw + 10f + vx * 0.4f), 74f), P(cx + s * (hw + 8f + vx * 0.3f), 88f), P(cx + s * (hw + 2f), 96f));
                            LineTo(P(cx + s * (hw - 1f), 78f));
                            Close();
                        });
                    }
                    break;
                }
                case "earbob":
                {
                    // Distinct neat short ear-length bob with gentle side-swept bangs
                    float bY = Mathf.Clamp(bangBase - 1f, 57f, 77f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 3f, 102f));
                        CubicTo(P(cx - hw - 9f - vx, 56f), P(cx - domeW - 1f, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW + 1f, topY + 1f), P(cx + hw + 9f + vx, 56f), P(cx + hw + 3f, 102f));
                        CubicTo(P(cx + hw - 1f, 88f), P(cx + hw - 3f, 76f), P(cx + hw - 6f, 67f));
                        QuadTo(P(cx + 20f, bY + 1f), P(cx + 12f, bY - 6f));
                        CubicTo(P(cx + 4f, bY + 3f), P(cx - 16f, bY + 4f), P(cx - hw + 6f, 69f));
                        CubicTo(P(cx - hw + 3f, 78f), P(cx - hw + 1f, 88f), P(cx - hw - 3f, 102f));
                        Close();
                    });
                    break;
                }
                case "bangs_bob":
                case "long_loose":
                {
                    // Airy split bangs + soft jaw-hugging side strands (Concept Sheet top-middle!)
                    float bY = Mathf.Clamp(bangBase, 58f, 79f);
                    float dropY = id == "long_loose" ? 124f : 114f;
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 4f, dropY));
                        CubicTo(P(cx - hw - 10f - vx, 56f), P(cx - domeW - 2f, topY), P(cx, topY));
                        CubicTo(P(cx + domeW + 2f, topY), P(cx + hw + 10f + vx, 56f), P(cx + hw + 4f, dropY));
                        CubicTo(P(cx + hw + 1f, 100f), P(cx + hw - 1f, 82f), P(cx + hw - 6.5f, 68f));
                        QuadTo(P(cx + 21f, bY + 2f), P(cx + 13f, bY));
                        LineTo(P(cx + 10f, bY - 7f));
                        LineTo(P(cx + 6f, bY + 1f));
                        QuadTo(P(cx - 3f, bY + 2f), P(cx - 9f, bY));
                        LineTo(P(cx - 12f, bY - 6f));
                        LineTo(P(cx - 15f, bY + 1f));
                        QuadTo(P(cx - 24f, bY + 1f), P(cx - hw + 6.5f, 68f));
                        CubicTo(P(cx - hw + 1f, 82f), P(cx - hw - 1f, 100f), P(cx - hw - 4f, dropY));
                        Close();
                    });
                    break;
                }
                case "braids":
                {
                    // Soft parted bangs hugging outer forehead into braids (Concept Sheet bottom-right!)
                    float bDrop = Mathf.Clamp(54f + BangY * 0.55f, 47f, 66f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 2f, 98f));
                        CubicTo(P(cx - hw - 8f - vx, 56f), P(cx - domeW, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW, topY + 1f), P(cx + hw + 8f + vx, 56f), P(cx + hw + 2f, 98f));
                        CubicTo(P(cx + hw - 2f, 78f), P(cx + 20f, bDrop + 16f), P(cx, bDrop));
                        CubicTo(P(cx - 20f, bDrop + 16f), P(cx - hw + 2f, 78f), P(cx - hw - 2f, 98f));
                        Close();
                    });
                    break;
                }
                case "ponytail":
                case "bun":
                {
                    // Lush soft curved side-swept bangs + delicate cheek wisps (Concept Sheet top-right!)
                    float bY = Mathf.Clamp(72f + BangY * 0.55f, 61f, 79f);
                    float px = Mathf.Clamp(partX + 10f, cx - 8f, cx + 22f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 2f, 95f));
                        CubicTo(P(cx - hw - 7f - vx, 54f), P(cx - domeW, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW, topY + 1f), P(cx + hw + 7f + vx, 54f), P(cx + hw + 2f, 95f));
                        CubicTo(P(cx + hw - 2f, 79f), P(cx + hw - 6f, 69f), P(px + 7f, bY - 2f));
                        QuadTo(P(px + 2f, bY - 8f), P(px - 1f, bY - 13f));
                        CubicTo(P(px - 6f, bY + 1f), P(cx - 18f, bY + 4f), P(cx - hw + 5f, 72f));
                        QuadTo(P(cx - hw + 1f, 84f), P(cx - hw - 2f, 95f));
                        Close();
                    });
                    foreach (int s in new[] { -1, 1 })
                    {
                        FillPath(hair.Base, () =>
                        {
                            Begin(P(cx + s * (hw - 2.5f), 91f));
                            QuadTo(P(cx + s * (hw + 0.5f), 109f), P(cx + s * (hw - 4.5f), 120f));
                            QuadTo(P(cx + s * (hw - 4.5f), 107f), P(cx + s * (hw - 5.5f), 91f));
                            Close();
                        });
                    }
                    break;
                }
                case "curly":
                {
                    float curlScale = 0.86f + _hCurl * 0.24f;
                    float sc = hw / 41f;
                    float[,] frontPuffs =
                    {
                        { -32f, 54f, 14.0f }, { -16f, 47f, 15.0f }, {  2f, 45f, 16.0f }, { 18f, 48f, 15.0f }, { 33f, 55f, 14.0f },
                        { -25f, 64f, 10.0f }, {  -8f, 61f, 10.0f }, { 10f, 61f, 10.0f }, { 26f, 64f, 10.0f },
                    };
                    for (int i = 0; i < frontPuffs.GetLength(0); i++)
                    {
                        float px = cx + frontPuffs[i, 0] * sc;
                        float py = frontPuffs[i, 1] - VolY * 0.28f;
                        float pr = (frontPuffs[i, 2] + vx * 0.28f) * curlScale;
                        FillEllipse(hair.Base, px, py, pr, pr);
                    }
                    StrokeArc(hair.Highlight, 2.7f, cx - 16f * sc, 47f - VolY * 0.28f, 8.2f, 205f, 285f);
                    StrokeArc(hair.Highlight, 2.7f, cx + 3f * sc, 44f - VolY * 0.28f, 9.2f, 215f, 295f);
                    return;
                }
            }

            DrawHairHighlightRibbon(hair, cx, hw, topY);
        }

        // Layer 12: Woven braids connected seamlessly from behind ears & draped over shoulders/collar/hoodie
        void DrawFrontBraids(HairPal hair, RigMetrics r)
        {
            float lenOff = (_hLen - 0.5f) * 16f;
            float sizeK = Mathf.Lerp(0.76f, 1.22f, _hBraid);
            int segs = 5;
            float stepY = 10.8f + lenOff * 0.14f;

            foreach (int s in new[] { -1, 1 })
            {
                float startX = r.cx + s * (r.hw - 2.5f);
                float startY = 112f;

                FillEllipse(hair.Back, startX, startY + 4f, 6.2f * sizeK, 9.2f, s * 0.15f);

                float lastX = startX, lastY = startY;
                for (int i = 0; i < segs; i++)
                {
                    float bx = startX + s * (i * 0.7f);
                    float by = startY + 9f + i * stepY;
                    float w = (5.2f - i * 0.22f) * sizeK;
                    float h = 6.4f * sizeK;

                    FillEllipse(hair.Base, bx - 2.1f * sizeK, by, w, h, -0.45f);
                    FillEllipse(hair.Back, bx + 2.1f * sizeK, by + 2.0f, w, h, 0.45f);
                    if (i % 2 == 0)
                        FillEllipse(hair.Highlight, bx - 2.4f * sizeK, by - 1.1f, 1.5f * sizeK, 2.5f * sizeK, -0.4f);

                    lastX = bx;
                    lastY = by + 5.8f * sizeK;
                }

                FillRoundRect(Hex("#F2C94C"), lastX - 4.6f * sizeK, lastY - 1.5f, 9.2f * sizeK, 3.0f, 1.5f);
                FillPath(hair.Base, () =>
                {
                    Begin(P(lastX - 3.4f * sizeK, lastY + 1.2f));
                    CubicTo(P(lastX - 4.5f * sizeK, lastY + 10f), P(lastX, lastY + 14.5f), P(lastX + s * 1.4f, lastY + 16.5f));
                    CubicTo(P(lastX + 4.5f * sizeK, lastY + 10f), P(lastX + 3.8f * sizeK, lastY + 5f), P(lastX + 3.4f * sizeK, lastY + 1.2f));
                    Close();
                });
            }
        }

        // All 10 ShortStudentHair styles — crisp, organic, Cozy Flat Vector
        void DrawStudentHair(string id, HairPal hair, SkinPal skin, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, domeW = r.domeW;
            float sideLen = Tune("sideLength");
            float sweep = (Tune("sweep") - 0.5f) * 2f;
            float lift = Tune("lift");
            float texture = Tune("texture");
            float fringeCurve = Tune("fringeCurve");
            float partWidth = Tune("partWidth");

            float sp = 2.0f + sideLen * 3.5f + VolX * 0.35f;
            float endY = 82f + sideLen * 11f;
            float topY = Mathf.Max(18f, 33f - _hLen * 3.5f - _hVol * 4.5f);
            float bangY = Mathf.Clamp(64f + _hLen * 6.5f + BangY * 0.55f, 55f, 78f);
            float partX = cx + Mathf.Lerp(-16f, 16f, _hPart);

            // Soft forehead cast shadow beneath bangs (cubic-elevated = 0 spikes!)
            FillPath(Alpha(skin.Shadow, 0.24f), () =>
            {
                float sy = Mathf.Clamp(bangY + 4.2f, 56f, 80f);
                Begin(P(cx - hw + 3f, sy - 2f));
                QuadTo(P(cx, sy + 2f), P(cx + hw - 3f, sy - 2f));
                LineTo(P(cx + hw - 3f, 52f));
                LineTo(P(cx - hw + 3f, 52f));
                Close();
            });

            // Main hair silhouette
            FillPath(hair.Base, () =>
            {
                Begin(P(cx - hw - sp * 0.4f, endY));

                switch (id)
                {
                    case "short_quiff":
                    {
                        // Sculpted brushed-up quiff crest with stylish sweep & volume
                        float qTop = Mathf.Max(13f, topY - 4f - lift * 8f);
                        float sx = sweep * 12f;
                        CubicTo(P(cx - hw - sp, 52f), P(cx - domeW * 0.92f, topY + 2f), P(cx - 10f + sx * 0.4f, qTop + 2f));
                        CubicTo(P(cx + 8f + sx, qTop - 5f), P(cx + domeW * 0.85f + sx * 0.3f, qTop + 2f), P(cx + hw + sp * 0.8f, 54f));
                        LineTo(P(cx + hw + sp * 0.4f, endY));
                        break;
                    }
                    case "soft_spikes":
                    {
                        // Organic asymmetric hair tufts (NOT uniform bottle-cap scallops!)
                        float[] weights = { 0.45f, 0.85f, 1.12f, 0.95f, 0.55f };
                        int n = weights.Length;
                        CubicTo(P(cx - hw - sp, 56f), P(cx - hw - sp * 0.6f, topY + 14f), P(cx - hw * 0.86f, topY + 10f));
                        for (int i = 0; i < n; i++)
                        {
                            float t1 = (i + 1) / (float)n;
                            float tm = (i + 0.48f + (i % 2 == 0 ? 0.04f : -0.04f)) / n;
                            float x1 = Mathf.Lerp(cx - hw * 0.86f, cx + hw * 0.86f, t1);
                            float xm = Mathf.Lerp(cx - hw * 0.86f, cx + hw * 0.86f, tm);
                            float y1 = topY + 10f - Mathf.Sin(t1 * Mathf.PI) * 11f;
                            float peak = (3.5f + lift * 6.5f + texture * 2.5f) * weights[i];
                            float ym = topY + 10f - Mathf.Sin(tm * Mathf.PI) * 11f - peak;
                            QuadTo(P(xm, Mathf.Max(10f, ym)), P(x1, y1));
                        }
                        CubicTo(P(cx + hw + sp * 0.6f, topY + 14f), P(cx + hw + sp, 56f), P(cx + hw + sp * 0.4f, endY));
                        break;
                    }
                    case "short_waves":
                    {
                        // Soft natural varied waves across crown
                        float[] wAmp = { 0.65f, 1.05f, 0.92f, 0.62f };
                        int n = wAmp.Length;
                        CubicTo(P(cx - hw - sp, 56f), P(cx - hw - sp * 0.5f, topY + 14f), P(cx - hw * 0.88f, topY + 10f));
                        for (int i = 0; i < n; i++)
                        {
                            float t1 = (i + 1) / (float)n;
                            float tm = (i + 0.5f) / n;
                            float x1 = Mathf.Lerp(cx - hw * 0.88f, cx + hw * 0.88f, t1);
                            float xm = Mathf.Lerp(cx - hw * 0.88f, cx + hw * 0.88f, tm);
                            float y1 = topY + 10f - Mathf.Sin(t1 * Mathf.PI) * 10.5f;
                            float ym = topY + 10f - Mathf.Sin(tm * Mathf.PI) * 10.5f - (3.5f + _hVol * 4.5f + _hCurl * 2.5f) * wAmp[i];
                            QuadTo(P(xm, Mathf.Max(12f, ym)), P(x1, y1));
                        }
                        CubicTo(P(cx + hw + sp * 0.5f, topY + 14f), P(cx + hw + sp, 56f), P(cx + hw + sp * 0.4f, endY));
                        break;
                    }
                    default:
                    {
                        CubicTo(P(cx - hw - sp, 54f), P(cx - domeW, topY), P(cx, topY));
                        CubicTo(P(cx + domeW, topY), P(cx + hw + sp, 54f), P(cx + hw + sp * 0.4f, endY));
                        break;
                    }
                }

                // Right temple clean taper
                CubicTo(P(cx + hw - 2f, endY - 8f), P(cx + hw - 4f, bangY + 2f), P(cx + hw - 6f, bangY - 3f));

                // Front hairline / bangs shape
                switch (id)
                {
                    case "side_part":
                    case "ivy_league":
                    {
                        float px = Mathf.Clamp(partX + 6f, cx - 12f, cx + 22f);
                        float dip = id == "ivy_league" ? -2.5f : 5.5f;
                        QuadTo(P(px + 9f, bangY - 6f), P(px, bangY - 10f));
                        CubicTo(P(px - 5f, bangY + dip), P(cx - 16f, bangY + dip + 2f), P(cx - hw + 6f, bangY));
                        break;
                    }
                    case "side_fringe":
                    {
                        float dir = sweep >= 0f ? 1f : -1f;
                        CubicTo(
                            P(cx + 16f, bangY - 2f - dir * 4f),
                            P(cx - 10f, bangY + 8f + dir * 4f),
                            P(cx - hw + 6f, bangY + 4f + dir * 3f));
                        break;
                    }
                    case "french_crop":
                    {
                        // Organic varied-width textured crop fringe
                        float[] stops = { 0f, 0.22f, 0.48f, 0.72f, 1f };
                        float depth = 2.2f + texture * 4.2f;
                        for (int i = 0; i < stops.Length - 1; i++)
                        {
                            float xm = Mathf.Lerp(cx + hw - 8f, cx - hw + 8f, (stops[i] + stops[i + 1]) * 0.5f);
                            float xe = Mathf.Lerp(cx + hw - 8f, cx - hw + 8f, stops[i + 1]);
                            float d = depth * (i % 2 == 0 ? 1.0f : 0.72f);
                            QuadTo(P(xm, bangY + d), P(xe, bangY - 1.5f));
                        }
                        break;
                    }
                    case "caesar":
                    {
                        float drop = 2f + fringeCurve * 10f;
                        QuadTo(P(cx, bangY + drop), P(cx - hw + 6f, bangY - 2f));
                        break;
                    }
                    case "short_quiff":
                    {
                        CubicTo(
                            P(cx + 18f, bangY - 7f),
                            P(cx - 14f, bangY - 11f),
                            P(cx - hw + 6f, bangY - 2f));
                        break;
                    }
                    case "short_curtains":
                    {
                        float gap = 5f + partWidth * 9f;
                        float low = bangY + 10f;
                        CubicTo(P(cx + 25f, low + 3f), P(partX + gap + 6f, low + 2f), P(partX + gap, low - 1f));
                        CubicTo(P(partX + gap * 0.45f, bangY - 5f), P(partX + gap * 0.15f, bangY - 11f), P(partX, bangY - 15f));
                        CubicTo(P(partX - gap * 0.15f, bangY - 11f), P(partX - gap * 0.45f, bangY - 5f), P(partX - gap, low - 1f));
                        CubicTo(P(partX - gap - 6f, low + 2f), P(cx - 25f, low + 3f), P(cx - hw + 6f, bangY + 2f));
                        break;
                    }
                    case "short_waves":
                    {
                        int waves = 4;
                        float amp = 2.5f + _hCurl * 3.2f;
                        for (int i = 0; i < waves; i++)
                        {
                            float xm = Mathf.Lerp(cx + hw - 8f, cx - hw + 8f, (i + 0.5f) / waves);
                            float xe = Mathf.Lerp(cx + hw - 8f, cx - hw + 8f, (i + 1f) / waves);
                            QuadTo(P(xm, bangY + amp * (i % 2 == 0 ? 1f : 0.78f)), P(xe, bangY - 1.5f));
                        }
                        break;
                    }
                    default: // soft_spikes, cowlick
                    {
                        QuadTo(P(cx + 12f, bangY - 2f), P(cx, bangY + 1f));
                        QuadTo(P(cx - 16f, bangY - 3f), P(cx - hw + 6f, bangY));
                        break;
                    }
                }

                // Left temple clean taper back to start
                CubicTo(P(cx - hw + 4f, bangY + 3f), P(cx - hw + 2f, endY - 8f), P(cx - hw - sp * 0.4f, endY));
                Close();
            });

            // Style-specific organic hair accents
            if (id == "cowlick")
            {
                // Charming curved C-shaped ahoge / cowlick curl rooted cleanly inside crown for all sweep/lift values
                float tx = Mathf.Clamp(partX, cx - 14f, cx + 14f);
                float dir = sweep >= 0f ? 1f : -1f;
                float curlH = 7f + lift * 7.5f;
                FillPath(hair.Base, () =>
                {
                    Begin(P(tx - dir * 5.5f, topY + 4.5f));
                    CubicTo(P(tx - dir * 2.5f, topY - curlH), P(tx + dir * 10f, topY - curlH - 2f), P(tx + dir * 14f, topY - curlH * 0.35f));
                    CubicTo(P(tx + dir * 7.5f, topY - curlH * 0.50f), P(tx + dir * 3.5f, topY - curlH * 0.05f), P(tx + dir * 5.0f, topY + 4.5f));
                    Close();
                });
            }
            else if (id == "short_quiff")
            {
                // Quiff swept crest highlight curve
                float qTop = Mathf.Max(13f, topY - 4f - lift * 8f);
                StrokeCurve(hair.Highlight, 3.2f,
                    P(cx - 18f, bangY - 12f),
                    P(cx + sweep * 8f, qTop + 9f),
                    P(cx + 22f, qTop + 14f));
                return;
            }

            DrawHairHighlightRibbon(hair, cx, hw, topY);
        }

        void DrawHairHighlightRibbon(HairPal hair, float cx, float hw, float topY)
        {
            StrokeCurve(hair.Highlight, 3.4f,
                P(cx - hw * 0.55f, topY + 14.5f),
                P(cx - 5f, topY + 8.0f),
                P(cx + hw * 0.22f, topY + 12.0f));
            FillEllipse(hair.Highlight, cx + hw * 0.37f, topY + 15.5f, 1.75f, 1.75f);
        }

        // =====================================================================
        // LAYER 2, 11, 13: Hijab & Headwear (kopiah, patka, headband, hairclip)
        // =====================================================================

        void DrawHijabBack(RigMetrics r)
        {
            FabricPal hj = MakeFabricPal(ItemCol("head", "hijab"));
            float cx = r.cx, hw = r.hw, shW = r.shoulderW;

            FillPath(hj.Shade, () =>
            {
                Begin(P(cx - hw - 10f, 76f));
                CubicTo(P(cx - hw - 13f, 118f), P(cx - shW + 4f, 152f), P(cx - shW + 6f, 186f));
                QuadTo(P(cx, 202f), P(cx + shW - 6f, 186f));
                CubicTo(P(cx + shW - 4f, 152f), P(cx + hw + 13f, 118f), P(cx + hw + 10f, 76f));
                CubicTo(P(cx + hw + 6f, 25f), P(cx - hw - 6f, 25f), P(cx - hw - 10f, 76f));
                Close();
            });
        }

        void DrawHijabFront(RigMetrics r)
        {
            FabricPal hj = MakeFabricPal(ItemCol("head", "hijab"));
            float cx = r.cx, hw = r.hw, chinY = r.chinY, shW = r.shoulderW;
            float k = ItemK("head", "hijab");
            float pad = 9f * Mathf.Clamp(k, 0.85f, 1.2f);

            // 1) Snug inner undercap across upper forehead (cubic-elevated = 0 spikes!)
            FillPath(hj.Deep, () =>
            {
                Begin(P(cx - hw + 2f, 70f));
                QuadTo(P(cx, 57f), P(cx + hw - 2f, 70f));
                LineTo(P(cx + hw + 3f, 52f));
                QuadTo(P(cx, 35f), P(cx - hw - 3f, 52f));
                Close();
            });

            // 2) Top crown drape curving smoothly over forehead
            FillPath(hj.Base, () =>
            {
                Begin(P(cx - hw - pad, 78f));
                CubicTo(P(cx - hw - pad, 34f), P(cx - hw * 0.65f, 26f), P(cx, 26f));
                CubicTo(P(cx + hw * 0.65f, 26f), P(cx + hw + pad, 34f), P(cx + hw + pad, 78f));
                LineTo(P(cx + hw - 2f, 74f));
                CubicTo(P(cx + hw - 4f, 56f), P(cx + 16f, 51f), P(cx, 51f));
                CubicTo(P(cx - 16f, 51f), P(cx - hw + 4f, 56f), P(cx - hw + 2f, 74f));
                Close();
            });

            // Soft upper-crown separation sheen on white/light hijab so it reads crisply on #F3F5F9 card
            if (hj.IsLight)
            {
                _p.strokeColor = Alpha(hj.Shade, 0.85f);
                _p.lineWidth = S(1.8f);
                Begin(P(cx - hw - pad + 1f, 76f));
                CubicTo(P(cx - hw - pad + 1f, 35f), P(cx - hw * 0.65f, 27f), P(cx, 27f));
                CubicTo(P(cx + hw * 0.65f, 27f), P(cx + hw + pad - 1f, 35f), P(cx + hw + pad - 1f, 76f));
                _p.Stroke();
            }

            // 3) Left & Right cheek-hugging wrap panels
            foreach (int s in new[] { -1, 1 })
            {
                FillPath(hj.Base, () =>
                {
                    Begin(P(cx + s * (hw + pad), 74f));
                    CubicTo(P(cx + s * (hw + pad + 3f), 116f), P(cx + s * (shW - 10f), 146f), P(cx + s * (shW - 12f), 166f));
                    LineTo(P(cx + s * 10f, chinY + 14f));
                    CubicTo(P(cx + s * (hw - 4f), chinY - 12f), P(cx + s * (hw - 1f), 104f), P(cx + s * (hw - 2f), 72f));
                    Close();
                });
            }

            // 4) Draped chest wrap overlapping cleanly beneath chin
            FillPath(hj.Base, () =>
            {
                Begin(P(cx - hw - pad * 0.6f, 128f));
                QuadTo(P(cx, chinY + 7f), P(cx + hw + pad * 0.6f, 128f));
                CubicTo(P(cx + shW - 8f, 152f), P(cx + shW - 10f, 168f), P(cx + shW - 16f, 174f));
                QuadTo(P(cx, 194f), P(cx - shW + 16f, 174f));
                CubicTo(P(cx - shW + 10f, 168f), P(cx - shW + 8f, 152f), P(cx - hw - pad * 0.6f, 128f));
                Close();
            });

            // 5) Graceful scarf drapery fold ribbons
            StrokeCurve(hj.Shade, 3.0f,
                P(cx - hw + 6f, chinY + 8f),
                P(cx + 4f, chinY + 26f),
                P(cx + hw + 6f, chinY + 18f));
            StrokeCurve(hj.Deep, 2.0f,
                P(cx - 18f, chinY + 25f),
                P(cx + 8f, chinY + 38f),
                P(cx + 34f, chinY + 30f));
        }

        void DrawHeadwear(string id, RigMetrics r)
        {
            FabricPal pal = MakeFabricPal(ItemCol("head", id));
            float k = ItemK("head", id);
            float cx = r.cx, hw = r.hw, domeW = r.domeW;

            switch (id)
            {
                case "kopiah":
                {
                    float baseY = 55f;
                    float crown = Mathf.Max(12f, 34f - 10f * k);
                    float capW = hw * 0.90f;
                    FillPath(pal.Base, () =>
                    {
                        Begin(P(cx - capW, baseY));
                        LineTo(P(cx - capW + 3f, crown + 4f));
                        CubicTo(P(cx - capW * 0.58f, crown - 4f), P(cx + capW * 0.58f, crown - 4f), P(cx + capW - 3f, crown + 4f));
                        LineTo(P(cx + capW, baseY));
                        QuadTo(P(cx, baseY + 8f), P(cx - capW, baseY));
                        Close();
                    });
                    // Soft side/top shading on light/white kopiah so crown reads cleanly off #F3F5F9 card
                    if (pal.IsLight)
                    {
                        FillPath(Alpha(pal.Shade, 0.72f), () =>
                        {
                            Begin(P(cx + capW - 10f, crown + 3f));
                            LineTo(P(cx + capW - 3f, crown + 4f));
                            LineTo(P(cx + capW, baseY));
                            LineTo(P(cx + capW - 9f, baseY + 1f));
                            Close();
                        });
                        _p.strokeColor = Alpha(pal.Deep, 0.45f);
                        _p.lineWidth = S(1.4f);
                        Begin(P(cx - capW + 3f, crown + 4f));
                        CubicTo(P(cx - capW * 0.58f, crown - 4f), P(cx + capW * 0.58f, crown - 4f), P(cx + capW - 3f, crown + 4f));
                        _p.Stroke();
                    }
                    StrokeCurve(pal.Shade, 3.6f,
                        P(cx - capW + 2f, baseY - 2f),
                        P(cx, baseY + 5.5f),
                        P(cx + capW - 2f, baseY - 2f));
                    StrokeCurve(Alpha(pal.Light, 0.55f), 2.4f,
                        P(cx - capW * 0.45f, crown + 6f),
                        P(cx, crown + 3.5f),
                        P(cx + capW * 0.35f, crown + 5.5f));
                    break;
                }
                case "patka":
                {
                    float knotR = 11f * k;
                    float knotY = Mathf.Max(knotR + 2f, 26f - knotR * 0.35f);
                    FillEllipse(pal.Shade, cx, knotY, knotR * 1.02f, knotR * 1.10f);
                    FillEllipse(pal.Base, cx - 0.8f, knotY - 0.8f, knotR * 0.88f, knotR * 0.96f);
                    StrokeArc(Alpha(pal.Light, 0.55f), 2.2f, cx, knotY, knotR * 0.6f, 210f, 290f);

                    FillPath(pal.Base, () =>
                    {
                        Begin(P(cx - hw - 1.5f, 84f));
                        CubicTo(P(cx - hw - 4f, 48f), P(cx - domeW, 30f), P(cx, 30f));
                        CubicTo(P(cx + domeW, 30f), P(cx + hw + 4f, 48f), P(cx + hw + 1.5f, 84f));
                        QuadTo(P(cx + hw - 5f, 67f), P(cx, 62f));
                        QuadTo(P(cx - hw + 5f, 67f), P(cx - hw - 1.5f, 84f));
                        Close();
                    });
                    StrokeCurve(pal.Shade, 2.4f,
                        P(cx - hw + 6f, 66f),
                        P(cx - 8f, 48f),
                        P(cx + hw - 10f, 54f));
                    StrokeCurve(Alpha(pal.Light, 0.42f), 2.0f,
                        P(cx + hw - 7f, 65f),
                        P(cx + 12f, 52f),
                        P(cx - hw + 14f, 48f));
                    break;
                }
                case "headband":
                {
                    float bandTop = Mathf.Max(18f, r.frontTopY + 3f);
                    float bandW = hw + 2.5f + Mathf.Max(0f, VolX * 0.5f);
                    _p.strokeColor = pal.Base;
                    _p.lineWidth = S(6.4f * k);
                    Begin(P(cx - bandW, 71f));
                    CubicTo(P(cx - bandW * 0.88f, bandTop + 5f), P(cx + bandW * 0.88f, bandTop + 5f), P(cx + bandW, 71f));
                    _p.Stroke();
                    // Bright glossy highlight arc so even dark headbands pop over black hair
                    StrokeCurve(Alpha(Color.white, 0.45f), 2.2f * k,
                        P(cx - bandW * 0.48f, bandTop + 14f),
                        P(cx - 2f, bandTop + 7f),
                        P(cx + bandW * 0.25f, bandTop + 10f));
                    break;
                }
                case "hairclip":
                {
                    float clipX = cx + hw * 0.60f;
                    float clipY = 61f;
                    float ang = 0.34f;
                    Vector2 Cl(float x, float y)
                    {
                        Vector2 rot = Rot(new Vector2(x * k, y * k), ang);
                        return P(clipX + rot.x, clipY + rot.y);
                    }
                    FillPath(pal.Base, () =>
                    {
                        Begin(Cl(-7.5f, -2.5f));
                        CubicTo(Cl(-11f, -2.5f), Cl(-11f, 2.5f), Cl(-7.5f, 2.5f));
                        LineTo(Cl(7.5f, 2.5f));
                        CubicTo(Cl(11f, 2.5f), Cl(11f, -2.5f), Cl(7.5f, -2.5f));
                        Close();
                    });
                    StrokeLine(Alpha(Color.white, 0.55f), 1.4f * k, Cl(-5.2f, -0.7f), Cl(4.8f, -0.7f));
                    break;
                }
            }
        }

        // =====================================================================
        // LAYER 14: Glasses (Explicit Separate Paths — Zero Path-Leak Bugs!)
        // =====================================================================

        void DrawGlasses(string id, RigMetrics r)
        {
            Color frame = ItemCol("glasses", id);
            Color lensFill = new Color(0.80f, 0.89f, 1.0f, 0.19f);
            Color lensShine = new Color(1f, 1f, 1f, 0.34f);
            float k = ItemK("glasses", id);
            bool round = id == "round";

            float cx = r.cx, ey = r.eyeY, gap = r.eyeGap;
            float halfW = (round ? 12.2f : 13.2f) * k;
            float halfH = (round ? 12.2f : 9.8f) * k;
            float maxHalfW = Mathf.Max(8f, gap - 2.2f);
            if (halfW > maxHalfW)
            {
                float shrink = maxHalfW / halfW;
                halfW *= shrink;
                halfH *= shrink;
            }

            StrokeLine(frame, 2.2f, P(cx - r.hw - 0.5f, ey - 1.5f), P(cx - gap - halfW, ey - 1.0f));
            StrokeLine(frame, 2.2f, P(cx + r.hw + 0.5f, ey - 1.5f), P(cx + gap + halfW, ey - 1.0f));

            StrokeCurve(frame, 2.2f,
                P(cx - gap + halfW, ey - 1.0f),
                P(cx, ey - 3.4f),
                P(cx + gap - halfW, ey - 1.0f));

            foreach (int s in new[] { -1, 1 })
            {
                float gx = cx + s * gap;

                if (round)
                    FillEllipse(lensFill, gx, ey, halfW, halfH);
                else
                    FillRoundRect(lensFill, gx - halfW, ey - halfH, halfW * 2f, halfH * 2f, 4.8f * k);

                StrokeLine(lensShine, 1.8f,
                    P(gx - halfW * 0.44f, ey + halfH * 0.44f),
                    P(gx + halfW * 0.20f, ey - halfH * 0.46f));

                if (round)
                    StrokeEllipse(frame, 2.5f, gx, ey, halfW, halfH);
                else
                    StrokeRoundRect(frame, 2.5f, gx - halfW, ey - halfH, halfW * 2f, halfH * 2f, 4.8f * k);
            }
        }

        // =====================================================================
        // Low-Level Pure Painter2D Primitives
        // Exact Cubic Elevation for QuadTo eliminates Unity 6 QuadraticCurveTo (0,0) spike bug!
        // =====================================================================

        void Begin(Vector2 p)
        {
            _p.BeginPath();
            _p.MoveTo(p);
            _cur = p;
        }

        void LineTo(Vector2 p)
        {
            _p.LineTo(p);
            _cur = p;
        }

        void CubicTo(Vector2 c1, Vector2 c2, Vector2 to)
        {
            _p.BezierCurveTo(c1, c2, to);
            _cur = to;
        }

        void QuadTo(Vector2 ctrl, Vector2 to)
        {
            // Exact degree elevation from quadratic (P0, Q, P2) to cubic Bezier
            Vector2 c1 = _cur + (ctrl - _cur) * (2f / 3f);
            Vector2 c2 = to + (ctrl - to) * (2f / 3f);
            _p.BezierCurveTo(c1, c2, to);
            _cur = to;
        }

        void Close() => _p.ClosePath();

        void FillPath(Color c, Action trace)
        {
            _p.fillColor = c;
            trace();
            _p.Fill();
        }

        void FillRect(Color c, float x, float y, float w, float h)
        {
            FillPath(c, () =>
            {
                Begin(P(x, y));
                LineTo(P(x + w, y));
                LineTo(P(x + w, y + h));
                LineTo(P(x, y + h));
                Close();
            });
        }

        void TraceRoundRect(float x, float y, float w, float h, float r)
        {
            r = Mathf.Min(r, w * 0.5f, h * 0.5f);
            float k = r * 0.5523f;
            Begin(P(x + r, y));
            LineTo(P(x + w - r, y));
            CubicTo(P(x + w - r + k, y), P(x + w, y + r - k), P(x + w, y + r));
            LineTo(P(x + w, y + h - r));
            CubicTo(P(x + w, y + h - r + k), P(x + w - r + k, y + h), P(x + w - r, y + h));
            LineTo(P(x + r, y + h));
            CubicTo(P(x + r - k, y + h), P(x, y + h - r + k), P(x, y + h - r));
            LineTo(P(x, y + r));
            CubicTo(P(x, y + r - k), P(x + r - k, y), P(x + r, y));
            Close();
        }

        void FillRoundRect(Color c, float x, float y, float w, float h, float r)
        {
            _p.fillColor = c;
            TraceRoundRect(x, y, w, h, r);
            _p.Fill();
        }

        void StrokeRoundRect(Color c, float width, float x, float y, float w, float h, float r)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            TraceRoundRect(x, y, w, h, r);
            _p.Stroke();
        }

        void TraceEllipse(float x, float y, float rx, float ry, float angle = 0f)
        {
            const float K = 0.5522848f;
            Vector2 E(float lx, float ly)
            {
                if (Mathf.Abs(angle) > 0.0001f)
                {
                    float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                    return P(x + lx * ca - ly * sa, y + lx * sa + ly * ca);
                }
                return P(x + lx, y + ly);
            }
            Begin(E(0, -ry));
            CubicTo(E(rx * K, -ry), E(rx, -ry * K), E(rx, 0));
            CubicTo(E(rx, ry * K), E(rx * K, ry), E(0, ry));
            CubicTo(E(-rx * K, ry), E(-rx, ry * K), E(-rx, 0));
            CubicTo(E(-rx, -ry * K), E(-rx * K, -ry), E(0, -ry));
            Close();
        }

        void FillEllipse(Color c, float x, float y, float rx, float ry, float angle = 0f)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            _p.fillColor = c;
            TraceEllipse(x, y, rx, ry, angle);
            _p.Fill();
        }

        void StrokeEllipse(Color c, float width, float x, float y, float rx, float ry, float angle = 0f)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            TraceEllipse(x, y, rx, ry, angle);
            _p.Stroke();
        }

        void StrokeArc(Color c, float width, float cx, float cy, float rad, float startDeg, float endDeg)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            _p.BeginPath();
            _p.Arc(P(cx, cy), S(rad), Angle.Degrees(startDeg), Angle.Degrees(endDeg));
            _p.Stroke();
        }

        void StrokeLine(Color c, float width, Vector2 a, Vector2 b)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            Begin(a);
            LineTo(b);
            _p.Stroke();
        }

        void StrokeCurve(Color c, float width, Vector2 a, Vector2 ctrl, Vector2 b)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            Begin(a);
            QuadTo(ctrl, b);
            _p.Stroke();
        }

        static Vector2 Rot(Vector2 v, float a)
        {
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            return new Vector2(v.x * ca - v.y * sa, v.x * sa + v.y * ca);
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
