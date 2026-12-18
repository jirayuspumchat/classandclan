using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// ตัวช่วยวาดภาพ Visual เวกเตอร์สไตล์ Duolingo Cozy Flat Solid Vector ด้วย Painter2D
    /// กฎสำคัญ:
    /// - สีทึบ 100% รูปทรงโค้งมนอวบ ไม่มี Gradient และไม่มีเส้นกรอบบางแบบ Wireframe
    /// - ห้ามใช้ QuadraticCurveTo ใน Unity 6 Painter2D (ใช้ Arc และ Polygon/Polyline แทน)
    /// </summary>
    public static class MinigameVisuals
    {
        // พาเลตสีเวที: ใช้สีเดียวกับ CI ของเกม (Tokens.uss) ให้เวทีเรียบ ไม่แย่งสายตาจากตัวเกม
        // ฝั่งผู้เล่น = มิ้นต์เข้ม · ฝั่ง NPC = น้ำเงินดำ · พื้นเวทีเทา --surface · พื้นดิน/โต๊ะเทา --track
        public static readonly Color SkyBg = Hex(0xF4F6F8);       // --surface
        public static readonly Color GrassLight = Hex(0xE2E6EB);  // --track (พื้นดินเรียบ)
        public static readonly Color GrassDark = Hex(0xC3CBD8);
        public static readonly Color WoodLight = Hex(0xF4F6F8);   // พื้นโต๊ะ
        public static readonly Color WoodDark = Hex(0xC3CBD8);    // ช่องเข้มกระดาน เสา
        public static readonly Color WoodBorder = Hex(0xE2E6EB);  // ขอบโต๊ะ ขอบกระดาน
        public static readonly Color MarbleLight = Hex(0xF4F6F8);
        public static readonly Color MarbleDark = Hex(0xE2E6EB);
        public static readonly Color CourtBlue = Hex(0xF4F6F8);
        public static readonly Color CourtLine = Hex(0xC3CBD8);
        public static readonly Color PlayerBlue = Hex(0x00803C);  // --mint-deep (ฝั่งผู้เล่น)
        public static readonly Color PlayerBlueDark = Hex(0x005F2C);
        public static readonly Color NpcCoral = Hex(0x1E293B);    // ฝั่ง NPC
        public static readonly Color NpcCoralDark = Hex(0x0F172A); // --ink
        public static readonly Color Gold = Hex(0xFFC800);        // ของในเกมเท่านั้น (มงกุฎฮอส ดาวกระจาย)
        public static readonly Color GoldDark = Hex(0xE5A100);
        public static readonly Color Green = Hex(0x00DB66);       // --mint (โซนกดได้)
        public static readonly Color GreenDark = Hex(0x00803C);   // --mint-deep (โซนเป๊ะ)
        public static readonly Color Purple = Hex(0x0F172A);
        public static readonly Color Ink = Hex(0x0F172A);         // --ink
        public static readonly Color Cream = Hex(0xFFFFFF);
        public static readonly Color SkinPeach = Hex(0xFFD2A6);
        public static readonly Color SkinShadow = Hex(0xEBB07B);
        public static readonly Color RubberPink = Hex(0x99EDBF);  // --mint-mid (เชือกยาง ดีดเบา)
        public static readonly Color Warn = Hex(0xD97706);        // --warn (เวลาใกล้หมด)
        public static readonly Color Down = Hex(0xB3261E);        // --down
        public static readonly Color Track = Hex(0xE2E6EB);       // --track

        public static Color Hex(uint rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        /// <summary>สร้าง VisualElement ที่วาดฉากเวกเตอร์ได้โดยตรง</summary>
        public static VisualElement CreateCanvas(string cls, Action<Painter2D, Rect> draw)
        {
            var el = new VisualElement();
            el.AddToClassList("mg-canvas");
            if (!string.IsNullOrEmpty(cls)) el.AddToClassList(cls);
            el.pickingMode = PickingMode.Ignore;
            el.generateVisualContent += ctx =>
            {
                var r = el.contentRect;
                if (r.width <= 2f || r.height <= 2f) return;
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                draw(p, r);
            };
            return el;
        }

        // =================== รูปทรงพื้นฐานแบบ Solid Cozy ===================

        public static void FillCircle(Painter2D p, Vector2 c, float r, Color col)
        {
            if (r <= 0.1f) return;
            p.fillColor = col;
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }

        public static void FillEllipse(Painter2D p, Vector2 c, float rx, float ry, Color col, int segs = 24)
        {
            if (rx <= 0.1f || ry <= 0.1f) return;
            p.fillColor = col;
            p.BeginPath();
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                var pt = new Vector2(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry);
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        public static void FillRoundRect(Painter2D p, float x, float y, float w, float h, float r, Color col)
        {
            if (w <= 0.5f || h <= 0.5f) return;
            r = Mathf.Clamp(r, 0f, Mathf.Min(w, h) * 0.5f);
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(new Vector2(x + r, y));
            p.LineTo(new Vector2(x + w - r, y));
            if (r > 0.1f) p.Arc(new Vector2(x + w - r, y + r), r, Angle.Degrees(-90f), Angle.Degrees(0f));
            p.LineTo(new Vector2(x + w, y + h - r));
            if (r > 0.1f) p.Arc(new Vector2(x + w - r, y + h - r), r, Angle.Degrees(0f), Angle.Degrees(90f));
            p.LineTo(new Vector2(x + r, y + h));
            if (r > 0.1f) p.Arc(new Vector2(x + r, y + h - r), r, Angle.Degrees(90f), Angle.Degrees(180f));
            p.LineTo(new Vector2(x, y + r));
            if (r > 0.1f) p.Arc(new Vector2(x + r, y + r), r, Angle.Degrees(180f), Angle.Degrees(270f));
            p.ClosePath();
            p.Fill();
        }

        public static void FillPill(Painter2D p, Vector2 a, Vector2 b, float thickness, Color col)
        {
            p.strokeColor = col;
            p.lineWidth = thickness;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        public static void FillPoly(Painter2D p, Color col, params Vector2[] pts)
        {
            if (pts == null || pts.Length < 3) return;
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Fill();
        }

        public static void DrawStarBurst(Painter2D p, Vector2 c, float outerR, float innerR, int points, Color col, float rotDeg = 0f)
        {
            p.fillColor = col;
            p.BeginPath();
            int total = points * 2;
            float baseRad = rotDeg * Mathf.Deg2Rad;
            for (int i = 0; i < total; i++)
            {
                float rad = baseRad + i * Mathf.PI / points;
                float r = (i % 2 == 0) ? outerR : innerR;
                var pt = c + new Vector2(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r);
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        /// <summary>วาดตัวละครจิ๋วแบบ Cozy Solid สำหรับฉากกระโดดยาง/กีฬา</summary>
        public static void DrawMiniChibi(Painter2D p, Vector2 feetPos, float scale, Color shirtCol, Color hairCol, bool armsUp)
        {
            float s = scale;
            // เงาพื้น
            FillEllipse(p, new Vector2(feetPos.x, feetPos.y + 2f * s), 14f * s, 4.5f * s, new Color(0f, 0f, 0f, 0.14f));
            // ขา
            FillPill(p, feetPos + new Vector2(-5f * s, -12f * s), feetPos + new Vector2(-6f * s, -2f * s), 5.5f * s, Ink);
            FillPill(p, feetPos + new Vector2(5f * s, -12f * s), feetPos + new Vector2(6f * s, -2f * s), 5.5f * s, Ink);
            // ลำตัว
            FillRoundRect(p, feetPos.x - 11f * s, feetPos.y - 30f * s, 22f * s, 20f * s, 9f * s, shirtCol);
            // แขน
            float armEndY = armsUp ? -38f * s : -18f * s;
            FillPill(p, feetPos + new Vector2(-11f * s, -24f * s), feetPos + new Vector2(-18f * s, armEndY), 5.5f * s, SkinPeach);
            FillPill(p, feetPos + new Vector2(11f * s, -24f * s), feetPos + new Vector2(18f * s, armEndY), 5.5f * s, SkinPeach);
            // หัว + ผม
            Vector2 head = feetPos + new Vector2(0f, -43f * s);
            FillCircle(p, head + new Vector2(0f, -2f * s), 14.5f * s, hairCol);
            FillCircle(p, head, 12.5f * s, SkinPeach);
            FillRoundRect(p, head.x - 12.5f * s, head.y - 14f * s, 25f * s, 9f * s, 6f * s, hairCol);
            // ตา
            FillCircle(p, head + new Vector2(-4.2f * s, 0f), 2f * s, Ink);
            FillCircle(p, head + new Vector2(4.2f * s, 0f), 2f * s, Ink);
        }

        // =================== ภาพมือเป่ายิงฉุบ (0=ค้อน, 1=กรรไกร, 2=กระดาษ, -1=กำมือรอ) ===================

        public static void DrawRpsHand(Painter2D p, Vector2 center, float size, int hand, bool mirrorX, Color badgeColor)
        {
            float dir = mirrorX ? -1f : 1f;
            // ฐานวงกลมสีสดรองรับมือ
            FillCircle(p, center + new Vector2(0f, 3f), size * 0.52f, new Color(0f, 0f, 0f, 0.08f));
            FillCircle(p, center, size * 0.50f, badgeColor);

            float s = size * 0.01f;
            if (hand == 0 || hand < 0)
            {
                // ค้อน (กำปั้นอวบ)
                FillRoundRect(p, center.x - 22f * s, center.y - 18f * s, 44f * s, 36f * s, 14f * s, SkinPeach);
                // ข้อนิ้ว 4 นิ้ว
                for (int i = 0; i < 4; i++)
                {
                    float x = center.x - 15f * s + i * 10f * s;
                    FillRoundRect(p, x - 4.5f * s, center.y - 21f * s, 9f * s, 16f * s, 4.5f * s, SkinShadow);
                }
                // นิ้วโป้งคาด
                FillPill(p, center + new Vector2(-14f * s * dir, 4f * s), center + new Vector2(8f * s * dir, 6f * s), 11f * s, SkinPeach);
                if (hand < 0)
                {
                    // เครื่องหมาย ? เบา ๆ ตรงกลาง
                    FillCircle(p, center + new Vector2(0f, -1f * s), 6f * s, Cream);
                }
            }
            else if (hand == 1)
            {
                // กรรไกร (ชู 2 นิ้วเป็นตัว V)
                FillPill(p, center + new Vector2(-5f * s * dir, 0f), center + new Vector2(-15f * s * dir, -32f * s), 11f * s, SkinPeach);
                FillPill(p, center + new Vector2(6f * s * dir, 0f), center + new Vector2(15f * s * dir, -30f * s), 11f * s, SkinPeach);
                FillRoundRect(p, center.x - 19f * s, center.y - 6f * s, 38f * s, 28f * s, 13f * s, SkinPeach);
                FillPill(p, center + new Vector2(-12f * s * dir, 8f * s), center + new Vector2(8f * s * dir, 10f * s), 10f * s, SkinShadow);
            }
            else
            {
                // กระดาษ (แบมือ 5 นิ้ว)
                for (int i = -2; i <= 2; i++)
                {
                    float x = center.x + i * 8.5f * s;
                    float top = center.y - (29f - Math.Abs(i) * 4.5f) * s;
                    FillPill(p, new Vector2(x, center.y + 4f * s), new Vector2(x, top), 8.2f * s, SkinPeach);
                }
                FillRoundRect(p, center.x - 21f * s, center.y - 5f * s, 42f * s, 27f * s, 12f * s, SkinPeach);
            }
        }

        // =================== ภาพประกอบหมวดหมู่ทายคำใบ้ ===================

        public static void DrawCharadesIcon(Painter2D p, Vector2 c, float s, string category)
        {
            FillCircle(p, c, s * 0.48f, Cream);
            float k = s * 0.01f;
            switch (category)
            {
                case "food":
                    // ชามบะหมี่/ข้าวร้อน ๆ
                    FillRoundRect(p, c.x - 24f * k, c.y - 2f * k, 48f * k, 22f * k, 11f * k, NpcCoral);
                    FillEllipse(p, c + new Vector2(0f, -2f * k), 24f * k, 8f * k, Gold);
                    FillPill(p, c + new Vector2(-10f * k, -14f * k), c + new Vector2(22f * k, -26f * k), 4.5f * k, WoodDark);
                    FillPill(p, c + new Vector2(-6f * k, -9f * k), c + new Vector2(24f * k, -18f * k), 4.5f * k, WoodDark);
                    break;
                case "animal":
                    // หน้าแมว/สัตว์อวบ
                    FillPoly(p, GoldDark, c + new Vector2(-22f * k, -4f * k), c + new Vector2(-24f * k, -28f * k), c + new Vector2(-6f * k, -16f * k));
                    FillPoly(p, GoldDark, c + new Vector2(22f * k, -4f * k), c + new Vector2(24f * k, -28f * k), c + new Vector2(6f * k, -16f * k));
                    FillCircle(p, c + new Vector2(0f, 2f * k), 22f * k, Gold);
                    FillCircle(p, c + new Vector2(-8f * k, -1f * k), 3.4f * k, Ink);
                    FillCircle(p, c + new Vector2(8f * k, -1f * k), 3.4f * k, Ink);
                    FillEllipse(p, c + new Vector2(0f, 7f * k), 5f * k, 3.5f * k, NpcCoral);
                    break;
                case "sport":
                    // ลูกบอล/ถ้วยกีฬา
                    FillCircle(p, c, 23f * k, PlayerBlue);
                    FillCircle(p, c + new Vector2(-8f * k, -7f * k), 6f * k, Cream);
                    FillCircle(p, c + new Vector2(9f * k, 6f * k), 7f * k, Cream);
                    FillCircle(p, c + new Vector2(8f * k, -10f * k), 5f * k, Gold);
                    break;
                case "school":
                    // กระดานดำ + ดินสอ
                    FillRoundRect(p, c.x - 26f * k, c.y - 18f * k, 52f * k, 34f * k, 8f * k, WoodDark);
                    FillRoundRect(p, c.x - 22f * k, c.y - 14f * k, 44f * k, 26f * k, 5f * k, GreenDark);
                    FillPill(p, c + new Vector2(-14f * k, -4f * k), c + new Vector2(12f * k, -4f * k), 4f * k, Cream);
                    FillPill(p, c + new Vector2(-14f * k, 5f * k), c + new Vector2(4f * k, 5f * k), 4f * k, Gold);
                    break;
                default:
                    // หน้ากากละคร/ทายคำ
                    FillCircle(p, c + new Vector2(-10f * k, 0f), 17f * k, Purple);
                    FillCircle(p, c + new Vector2(10f * k, 4f * k), 17f * k, Gold);
                    FillCircle(p, c + new Vector2(5f * k, 1f * k), 2.8f * k, Ink);
                    FillCircle(p, c + new Vector2(15f * k, 1f * k), 2.8f * k, Ink);
                    FillPill(p, c + new Vector2(6f * k, 10f * k), c + new Vector2(14f * k, 10f * k), 3.5f * k, Ink);
                    break;
            }
        }

        // =================== ภาพจรวดกระดาษ + ลานร่อน ===================

        public static void DrawPaperPlane(Painter2D p, Vector2 pos, float angleRad, float size, Color bodyCol, Color wingDark)
        {
            Vector2 Rot(float x, float y)
            {
                float ca = Mathf.Cos(angleRad), sa = Mathf.Sin(angleRad);
                return pos + new Vector2(x * ca - y * sa, x * sa + y * ca) * size;
            }
            FillPoly(p, bodyCol, Rot(1.3f, 0f), Rot(-1.0f, -0.65f), Rot(-0.6f, 0.05f));
            FillPoly(p, wingDark, Rot(1.3f, 0f), Rot(-0.6f, 0.05f), Rot(-0.95f, 0.55f));
        }

        // =================== ภาพปากกา (มุมบน) ===================

        public static void DrawPen(Painter2D p, Vector2 center, float angleRad, float length, Color bodyCol, Color capCol)
        {
            Vector2 dir = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad));
            Vector2 a = center - dir * (length * 0.48f);
            Vector2 b = center + dir * (length * 0.36f);
            Vector2 tip = center + dir * (length * 0.52f);
            // เงา
            FillPill(p, a + new Vector2(0f, 3f), tip + new Vector2(0f, 3f), 11f, new Color(0f, 0f, 0f, 0.16f));
            // ตัวด้าม
            FillPill(p, a, b, 11f, bodyCol);
            // ปลอกหัวปากกา
            FillPill(p, a, a + dir * (length * 0.22f), 12f, capCol);
            // หัวปลายแหลม
            Vector2 perp = new Vector2(-dir.y, dir.x) * 5.2f;
            FillPoly(p, Cream, b + perp, b - perp, tip);
            FillCircle(p, tip, 2.2f, Ink);
        }

        // =================== มงกุฎฮอส 4x4 ===================

        public static void DrawCrown(Painter2D p, Vector2 c, float r, Color col)
        {
            FillPoly(p, col,
                c + new Vector2(-r * 0.78f, r * 0.45f),
                c + new Vector2(-r * 0.85f, -r * 0.35f),
                c + new Vector2(-r * 0.35f, 0.05f * r),
                c + new Vector2(0f, -r * 0.65f),
                c + new Vector2(r * 0.35f, 0.05f * r),
                c + new Vector2(r * 0.85f, -r * 0.35f),
                c + new Vector2(r * 0.78f, r * 0.45f));
            FillRoundRect(p, c.x - r * 0.78f, c.y + r * 0.25f, r * 1.56f, r * 0.30f, r * 0.12f, col);
        }
    }
}
