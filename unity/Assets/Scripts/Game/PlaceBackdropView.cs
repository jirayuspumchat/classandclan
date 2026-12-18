using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ภาพพื้นหลังเวกเตอร์บรรยากาศประจำแต่ละสถานที่ (Duolingo Cozy Flat Solid Vector)
    /// 100% Solid Color (ไร้ Gradient, ไร้เส้นบาง, ไร้ QuadraticCurveTo) และปรับอารมณ์แสงสีตามสภาพอาคาร (Building.condition)
    /// </summary>
    public sealed class PlaceBackdropView : VisualElement
    {
        const float VirtualW = 340f;
        const float VirtualH = 128f;

        string _sceneId = PlaceCatalog.PlaceClassroom;
        int _condition = 70;
        string _roomKind = "regular";

        readonly RoomInventory _room;
        RoomItemRuntime Item(string id) => _room?.items.Find(x => x.id == id);

        public PlaceBackdropView(string sceneId, int condition = -1, string roomKind = "regular", RoomInventory room = null)
        {
            _room = room;
            _sceneId = sceneId ?? PlaceCatalog.PlaceClassroom;
            _condition = condition;
            _roomKind = roomKind ?? "regular";
            pickingMode = PickingMode.Ignore;
            AddToClassList("pl-backdrop");
            generateVisualContent += OnDraw;
        }

        public void Configure(string sceneId, int condition = -1, string roomKind = "regular")
        {
            _sceneId = sceneId ?? PlaceCatalog.PlaceClassroom;
            _condition = condition;
            _roomKind = roomKind ?? "regular";
            MarkDirtyRepaint();
        }

        void OnDraw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 1f || r.height <= 1f) return;

            var p = ctx.painter2D;
            // สเกลแบบ Cover ตรงกลาง เพื่อให้ภาพเต็มกรอบทุกอัตราส่วนโดยไม่ยืดเบี้ยว
            float scale = Mathf.Max(r.width / VirtualW, r.height / VirtualH);
            float ox = r.x + (r.width - VirtualW * scale) * 0.5f;
            float oy = r.y + (r.height - VirtualH * scale) * 0.5f;
            Func<float, float, Vector2> P = (x, y) => new Vector2(ox + x * scale, oy + y * scale);

            bool worn = _condition >= 0 && _condition < 50;
            bool critical = _condition >= 0 && _condition < 25;

            switch (_sceneId)
            {
                case PlaceCatalog.PlaceClassroom:
                    DrawClassroom(p, P, scale, worn, critical);
                    break;
                case PlaceCatalog.PlaceLibrary:
                    DrawLibrary(p, P, scale, worn, critical);
                    break;
                case PlaceCatalog.PlaceLab:
                    DrawLab(p, P, scale, _roomKind);
                    break;
                case PlaceCatalog.PlaceTeachersRoom:
                    DrawTeachersRoom(p, P, scale);
                    break;
                default:
                    DrawOutsidePreview(p, P, scale);
                    break;
            }
        }

        // ================= 1. ห้องเรียนของเรา (Classroom) =================
        void DrawClassroom(Painter2D p, Func<float, float, Vector2> P, float k, bool worn, bool critical)
        {
            bool white = Item("board")?.tier >= 3;
            bool wilted = Item("window_plants")?.condition < 35;
            bool stopped = Item("wall_clock")?.condition < 25;
            if (Item("ceiling_lights")?.condition < 30 || Item("ac_unit")?.condition < 35)
                worn = critical = true;
            // ผนังห้องและแถบผนังล่าง
            Color wall = critical ? Hex(0xE2E6EC) : worn ? Hex(0xEFECE4) : Hex(0xFFF6E3);
            Color dado = critical ? Hex(0xCBD3DE) : worn ? Hex(0xDFD8C8) : Hex(0xF6E5C0);
            Color floor = critical ? Hex(0xB49F8A) : Hex(0xD9B589);
            Color sky = critical ? Hex(0xB8C7D9) : worn ? Hex(0xCFE4F5) : Hex(0x9CE0FF);
            Color beam = critical ? new Color(1f, 1f, 1f, 0.14f) : new Color(1f, 0.98f, 0.86f, 0.38f);

            FillRect(p, P, -20, -20, 360, 148, wall);
            FillRect(p, P, -20, 86, 360, 112, dado);
            FillRect(p, P, -20, 108, 360, 148, floor);

            // หน้าต่างบานใหญ่ฝั่งขวา มองเห็นท้องฟ้า เมฆ และยอดไม้
            FillRoundRect(p, P, 224, 14, 324, 82, 8, Hex(0xFFFFFF));
            FillRoundRect(p, P, 230, 20, 318, 76, 5, sky);
            // ยอดไม้สีเขียวด้านนอก
            FillCircle(p, P(248, 72), 16 * k, worn ? Hex(0x7EA888) : Hex(0x52C974));
            FillCircle(p, P(274, 74), 14 * k, worn ? Hex(0x6E9A7A) : Hex(0x3DB562));
            FillCircle(p, P(306, 70), 18 * k, worn ? Hex(0x7EA888) : Hex(0x62D682));
            // เมฆกลมปุย
            FillCircle(p, P(256, 35), 8 * k, Hex(0xFFFFFF));
            FillCircle(p, P(266, 33), 10 * k, Hex(0xFFFFFF));
            FillCircle(p, P(276, 36), 7 * k, Hex(0xFFFFFF));
            // กรอบลูกฟักหน้าต่างสีทึบ
            FillRect(p, P, 272, 18, 276, 78, Hex(0xFFFFFF));
            FillRect(p, P, 228, 48, 320, 52, Hex(0xFFFFFF));
            FillRoundRect(p, P, 220, 78, 328, 86, 4, Hex(0xE8C89E));

            // ลำแสงแดดทึบโปร่งพาดเฉียงเข้ามาในห้อง
            if (!critical)
            {
                FillPoly(p, new[] { P(230, 20), P(292, 20), P(236, 128), P(162, 128) }, beam);
            }

            // กระดานดำสีเขียวคลาสสิก + ขอบไม้ + ชอล์ก
            FillRoundRect(p, P, 48, 18, 196, 80, 9, white ? Hex(0xA4B3C2) : Hex(0xC98D52));
            FillRoundRect(p, P, 55, 24, 191, 74, 6, white ? Hex(0xFFFFFF) : worn ? Hex(0x2F5E4B) : Hex(0x1E6B4C));
            // ตัวหนังสือชอล์กบนกระดาน
            FillPill(p, P(70, 38), P(116, 38), 3.4f * k, white ? Hex(0x2274C4) : Hex(0xE9FBF2));
            FillPill(p, P(70, 48), P(104, 48), 2.8f * k, white ? Hex(0xDA5353) : Hex(0xB8E6D2));
            FillPill(p, P(70, 58), P(96, 58), 2.8f * k, white ? Hex(0xDA5353) : Hex(0xB8E6D2));
            // กราฟวงกลมเล็ก ๆ บนกระดานฝั่งขวา
            FillCircle(p, P(158, 48), 11 * k, Hex(0x2E8562));
            FillCircle(p, P(158, 48), 6.5f * k, Hex(0xFFD166));
            // รางวางแปรงลบกระดาน
            FillRoundRect(p, P, 66, 73, 180, 79, 3, Hex(0xA66E38));
            FillRoundRect(p, P, 144, 69, 162, 75, 2.5f, Hex(0xF5F7FA));

            if (white)
            {
                FillPill(p, P(75, 71), P(89, 71), 4 * k, Hex(0x2274C4));
                FillPill(p, P(96, 71), P(111, 71), 4 * k, Hex(0xDA5353));
            }
            // นาฬิกาอยู่ระหว่างกระดานกับหน้าต่าง
            FillCircle(p, P(208, 26), 11.5f * k, Hex(0xFFFFFF));
            FillCircle(p, P(208, 26), 9.2f * k, stopped ? Hex(0xFF957F) : Hex(0xF1F5F9));
            FillPill(p, P(208, 26), P(208, 20), 2.0f * k, Hex(0x334155));
            FillPill(p, P(208, 26), P(213, 28), 2.0f * k, Hex(0x00B85A));

            // กระถางต้นไม้เล็กบนขอบหน้าต่าง
            FillRoundRect(p, P, 286, 67, 300, 79, 3.5f, Hex(0xE07A5F));
            FillCircle(p, P(290, 62), 5.5f * k, wilted ? Hex(0xC09E44) : worn ? Hex(0x88A382) : Hex(0x22C55E));
            FillCircle(p, P(296, 61), 6.0f * k, wilted ? Hex(0xA6873B) : worn ? Hex(0x759170) : Hex(0x16A34A));
            FillCircle(p, P(293, wilted ? 66 : 56), 5.0f * k, wilted ? Hex(0xD6B858) : worn ? Hex(0x98B290) : Hex(0x4ADE80));

            // แถวโต๊ะนักเรียนด้านหน้า (สร้างมิติความลึก)
            DrawDesk(p, P, 18, 96, 86, 126, Hex(0xD99B58), Hex(0xB4783A));
            DrawDesk(p, P, 118, 96, 192, 126, Hex(0xE3A967), Hex(0xBC8040));
            DrawDesk(p, P, 224, 98, 298, 126, Hex(0xD99B58), Hex(0xB4783A));
            // สมุดและดินสอวางอยู่บนโต๊ะกลาง
            FillRoundRect(p, P, 134, 90, 160, 97, 2.5f, Hex(0xFFFFFF));
            FillRoundRect(p, P, 136, 91, 146, 96, 1.5f, Hex(0x00D1A3));
            FillPill(p, P(166, 93), P(180, 93), 2.6f * k, Hex(0xF59E0B));

            // ร่องรอยสภาพอาคารเมื่อทรุดโทรม/วิกฤต
            if (worn)
            {
                FillRoundRect(p, P, 10, 64, 36, 76, 4, Hex(0xC9C2B3));
                FillPill(p, P(203, 42), P(211, 52), 2.2f * k, Hex(0x94A3B8));
                FillPill(p, P(211, 52), P(207, 61), 2.0f * k, Hex(0x94A3B8));
            }
        }

        static void DrawDesk(Painter2D p, Func<float, float, Vector2> P, float x0, float y0, float x1, float y1, Color top, Color leg)
        {
            FillRoundRect(p, P, x0 + 6, y0 + 8, x0 + 13, y1 + 4, 2.5f, leg);
            FillRoundRect(p, P, x1 - 13, y0 + 8, x1 - 6, y1 + 4, 2.5f, leg);
            FillRoundRect(p, P, x0, y0, x1, y0 + 11, 4.5f, top);
            FillRoundRect(p, P, x0 + 8, y0 + 11, x1 - 8, y0 + 19, 3f, Hex(0x8C5A2B));
        }

        // ================= 2. ห้องสมุดกลาง (Library) =================
        static void DrawLibrary(Painter2D p, Func<float, float, Vector2> P, float k, bool worn, bool critical)
        {
            Color wall = critical ? Hex(0xDFDBD4) : worn ? Hex(0xF0E6D8) : Hex(0xFDF3E1);
            Color shelfWood = critical ? Hex(0x7C6A5B) : Hex(0x9C6644);
            Color shelfBack = critical ? Hex(0x5B4D42) : Hex(0x6F462C);
            Color floor = critical ? Hex(0xA6927E) : Hex(0xC89F72);

            FillRect(p, P, -20, -20, 360, 148, wall);
            FillRect(p, P, -20, 104, 360, 148, floor);

            // หน้าต่างโค้งใหญ่กลางห้องสมุด
            FillRoundRect(p, P, 132, 10, 210, 96, 36, Hex(0xFFFFFF));
            FillRoundRect(p, P, 138, 16, 204, 90, 31, critical ? Hex(0xB8C7D9) : Hex(0xBAE6FD));
            FillCircle(p, P(160, 40), 9 * k, Hex(0xFFFFFF));
            FillCircle(p, P(172, 37), 11 * k, Hex(0xFFFFFF));
            FillCircle(p, P(184, 41), 8 * k, Hex(0xFFFFFF));
            FillRect(p, P, 169, 16, 173, 90, Hex(0xFFFFFF));
            FillRect(p, P, 138, 54, 204, 58, Hex(0xFFFFFF));

            // ชั้นหนังสือซ้ายและขวาอัดแน่นด้วยหนังสือหลากสีทึบ
            DrawBookshelf(p, P, 12, 14, 118, 106, shelfWood, shelfBack, worn);
            DrawBookshelf(p, P, 224, 14, 330, 106, shelfWood, shelfBack, worn);

            // โคมไฟห้อยเพดานอุ่น ๆ ซ้าย-ขวา
            Color lampShade = worn ? Hex(0x64748B) : Hex(0x0F766E);
            Color lampGlow = critical ? new Color(1f, 0.96f, 0.80f, 0.10f) : new Color(1f, 0.92f, 0.58f, 0.28f);
            DrawHangingLamp(p, P, k, 112, 24, lampShade, lampGlow);
            DrawHangingLamp(p, P, k, 230, 24, lampShade, lampGlow);

            // โต๊ะอ่านหนังสือกลางด้านหน้าพร้อมกองหนังสือและหนังสือเปิด
            FillRoundRect(p, P, 98, 96, 244, 112, 6, Hex(0xB07D50));
            FillRoundRect(p, P, 108, 112, 120, 132, 3, Hex(0x7F5539));
            FillRoundRect(p, P, 222, 112, 234, 132, 3, Hex(0x7F5539));
            // หนังสือเปิดอยู่กลางโต๊ะ
            FillRoundRect(p, P, 150, 88, 171, 98, 3, Hex(0xFFFFFF));
            FillRoundRect(p, P, 171, 88, 192, 98, 3, Hex(0xF1F5F9));
            FillRect(p, P, 170, 89, 172, 98, Hex(0xCBD5E1));
            // กองหนังสือข้าง ๆ
            FillRoundRect(p, P, 114, 88, 138, 96, 2.5f, Hex(0x2563EB));
            FillRoundRect(p, P, 117, 81, 136, 88, 2.5f, Hex(0xF59E0B));
            // แก้ว/โคมอ่านหนังสือเล็กฝั่งขวา
            FillRoundRect(p, P, 208, 86, 222, 96, 3, Hex(0x10B981));
        }

        static void DrawBookshelf(Painter2D p, Func<float, float, Vector2> P, float x0, float y0, float x1, float y1, Color wood, Color back, bool muted)
        {
            FillRoundRect(p, P, x0, y0, x1, y1, 7, wood);
            FillRoundRect(p, P, x0 + 6, y0 + 6, x1 - 6, y1 - 6, 4, back);

            Color[] palette = muted
                ? new[] { Hex(0xC28B70), Hex(0x7B9E97), Hex(0x94A3B8), Hex(0xC9B07A), Hex(0x8D7B9B) }
                : new[] { Hex(0xF97316), Hex(0x00B894), Hex(0x3B82F6), Hex(0xF59E0B), Hex(0xEC4899), Hex(0x8B5CF6) };

            float rowH = (y1 - y0 - 12f) / 3f;
            for (int r = 0; r < 3; r++)
            {
                float sy = y0 + 6 + (r + 1) * rowH;
                float bx = x0 + 9;
                int idx = r * 3;
                while (bx < x1 - 16)
                {
                    float bw = 8f + ((idx * 5) % 6);
                    float bh = rowH - 7f - ((idx * 3) % 5);
                    if (bx + bw > x1 - 9) break;
                    FillRoundRect(p, P, bx, sy - 4 - bh, bx + bw, sy - 4, 2f, palette[idx % palette.Length]);
                    bx += bw + 2.2f;
                    idx++;
                }
                if (r < 2) FillRect(p, P, x0 + 5, sy - 4, x1 - 5, sy + 1, wood);
            }
        }

        static void DrawHangingLamp(Painter2D p, Func<float, float, Vector2> P, float k, float cx, float y, Color shade, Color glow)
        {
            FillPoly(p, new[] { P(cx - 10, y + 6), P(cx + 10, y + 6), P(cx + 34, 118), P(cx - 34, 118) }, glow);
            FillRect(p, P, cx - 1.5f, -4, cx + 1.5f, y, Hex(0x475569));
            FillCircle(p, P(cx, y + 7), 4.2f * k, Hex(0xFEF08A));
            FillRoundRect(p, P, cx - 12, y - 2, cx + 12, y + 8, 6, shade);
        }

        // ================= 3. ศูนย์แล็บวิทย์-คอม STEM/EP (Lab) =================
        static void DrawLab(Painter2D p, Func<float, float, Vector2> P, float k, string roomKind)
        {
            bool isEp = roomKind == "ep";
            Color wall = isEp ? Hex(0xECFEFF) : Hex(0xE8FBF5);
            Color panel = isEp ? Hex(0xCFFAFE) : Hex(0xCCF5E7);
            Color accent = isEp ? Hex(0x06B6D4) : Hex(0x00B894);
            Color accentDeep = isEp ? Hex(0x0E7490) : Hex(0x047857);

            FillRect(p, P, -20, -20, 360, 148, wall);
            // แผงผนังกระจกสมัยใหม่ด้านหลัง
            FillRoundRect(p, P, 14, 14, 108, 86, 10, panel);
            FillRoundRect(p, P, 118, 14, 224, 86, 10, Hex(0xFFFFFF));
            FillRoundRect(p, P, 234, 14, 326, 86, 10, panel);

            // แถบไฟเพดาน LED แนวนอน
            FillRoundRect(p, P, 54, 4, 134, 9, 3, Hex(0xFFFFFF));
            FillRoundRect(p, P, 206, 4, 286, 9, 3, Hex(0xFFFFFF));

            // จอไวท์บอร์ดสูตรวิทย์/ตารางธาตุตรงกลาง
            FillRoundRect(p, P, 126, 22, 216, 74, 7, Hex(0x0F172A));
            // กราฟ/บล็อกสีสดบนจอ
            FillRoundRect(p, P, 136, 32, 152, 46, 3, Hex(0x38BDF8));
            FillRoundRect(p, P, 156, 32, 172, 46, 3, Hex(0x00DB66));
            FillRoundRect(p, P, 176, 32, 192, 46, 3, Hex(0xF59E0B));
            FillRoundRect(p, P, 196, 32, 208, 46, 3, Hex(0xF43F5E));
            FillPill(p, P(138, 56), P(178, 56), 3.2f * k, Hex(0x94A3B8));
            FillPill(p, P(138, 65), P(202, 65), 3.2f * k, accent);

            // โต๊ะปฏิบัติการสีขาว-สเลตยาวเต็มหน้าจอ
            FillRoundRect(p, P, -8, 92, 348, 104, 5, Hex(0xFFFFFF));
            FillRect(p, P, -8, 104, 348, 148, Hex(0xE2E8F0));
            FillRoundRect(p, P, 16, 108, 106, 126, 5, Hex(0xCBD5E1));
            FillRoundRect(p, P, 234, 108, 324, 126, 5, Hex(0xCBD5E1));

            // จอคอมพิวเตอร์ฝั่งซ้ายบนโต๊ะ
            FillRoundRect(p, P, 30, 50, 90, 86, 7, Hex(0x1E293B));
            FillRoundRect(p, P, 35, 55, 85, 81, 4, Hex(0x0EA5E9));
            FillPill(p, P(43, 64), P(66, 64), 3.0f * k, Hex(0xE0F2FE));
            FillPill(p, P(43, 72), P(76, 72), 2.8f * k, Hex(0xBAE6FD));
            FillRoundRect(p, P, 54, 86, 66, 94, 2, Hex(0x475569));
            FillRoundRect(p, P, 44, 92, 76, 96, 2, Hex(0x64748B));

            // ขวดทดลองรูปกรวยอวบมน (มุมโค้งตาม icon-style.md) + น้ำยามิ้นต์
            FillRoundRect(p, P, 250, 52, 268, 59, 3.5f, Hex(0xCBD5E1));
            FillRoundRect(p, P, 253, 56, 265, 70, 2.5f, Hex(0xFFFFFF));
            FillPlumpPoly(p, new[]
            {
                P(253, 66), P(265, 66), P(279, 89), P(275, 94), P(243, 94), P(239, 89)
            }, 4.5f * k, Hex(0xFFFFFF));
            FillPlumpPoly(p, new[]
            {
                P(247, 76), P(271, 76), P(277, 89), P(273, 93), P(245, 93), P(241, 89)
            }, 3.6f * k, accent);
            FillCircle(p, P(256, 85), 3.2f * k, Hex(0xFFFFFF));
            FillCircle(p, P(264, 81), 2.2f * k, Hex(0xFFFFFF));
            FillCircle(p, P(259, 44), 3.5f * k, accent);
            FillCircle(p, P(266, 36), 2.4f * k, Hex(0x38BDF8));

            // แท่นหลอดทดลอง 3 หลอด
            FillRoundRect(p, P, 286, 60, 294, 90, 4, Hex(0xF43F5E));
            FillRoundRect(p, P, 298, 56, 306, 90, 4, Hex(0xF59E0B));
            FillRoundRect(p, P, 310, 64, 318, 90, 4, Hex(0x8B5CF6));
            FillRoundRect(p, P, 280, 84, 324, 94, 4, accentDeep);
        }

        // ================= 4. ห้องพักครู & ฝ่ายวิชาการ (Teachers' Room) =================
        static void DrawTeachersRoom(Painter2D p, Func<float, float, Vector2> P, float k)
        {
            FillRect(p, P, -20, -20, 360, 148, Hex(0xF4F7F2));
            FillRect(p, P, -20, 98, 360, 148, Hex(0xE2E8DF));

            // หน้าต่างมู่ลี่แดดอุ่นฝั่งซ้าย
            FillRoundRect(p, P, 18, 14, 98, 84, 8, Hex(0xFFFFFF));
            FillRoundRect(p, P, 23, 19, 93, 79, 5, Hex(0xE0F2FE));
            for (float y = 24; y <= 62; y += 9f)
                FillRoundRect(p, P, 24, y, 92, y + 4.5f, 2, Hex(0xFEF3C7));

            // บอร์ดไม้ก๊อกติดประกาศตรงกลางพร้อมกระดาษโน้ตหลากสี
            FillRoundRect(p, P, 114, 16, 224, 78, 8, Hex(0xB07D50));
            FillRoundRect(p, P, 120, 22, 218, 72, 5, Hex(0xDFB78C));
            FillRoundRect(p, P, 128, 28, 156, 52, 3, Hex(0xFEF08A));
            FillRoundRect(p, P, 162, 30, 194, 62, 3, Hex(0xFFFFFF));
            FillRoundRect(p, P, 198, 28, 212, 48, 3, Hex(0xA7F3D0));
            FillCircle(p, P(142, 30), 2.6f * k, Hex(0xEF4444));
            FillCircle(p, P(178, 32), 2.6f * k, Hex(0x2563EB));
            FillCircle(p, P(205, 30), 2.6f * k, Hex(0xF59E0B));
            FillPill(p, P(167, 42), P(188, 42), 2.4f * k, Hex(0x94A3B8));
            FillPill(p, P(167, 50), P(184, 50), 2.4f * k, Hex(0xCBD5E1));

            // ตู้เอกสารเหล็กสีเขียวเสจฝั่งขวา
            FillRoundRect(p, P, 244, 18, 320, 102, 8, Hex(0x64748B));
            FillRoundRect(p, P, 250, 24, 314, 46, 4, Hex(0x94A3B8));
            FillRoundRect(p, P, 250, 50, 314, 72, 4, Hex(0x94A3B8));
            FillRoundRect(p, P, 250, 76, 314, 96, 4, Hex(0x94A3B8));
            FillPill(p, P(276, 35), P(288, 35), 2.8f * k, Hex(0xF8FAFC));
            FillPill(p, P(276, 61), P(288, 61), 2.8f * k, Hex(0xF8FAFC));
            FillPill(p, P(276, 86), P(288, 86), 2.8f * k, Hex(0xF8FAFC));

            // โต๊ะครูด้านหน้า + กองสมุดการบ้าน + แก้วกาแฟมีไอร้อน + โคมไฟตั้งโต๊ะ
            FillRoundRect(p, P, 34, 92, 238, 108, 6, Hex(0xC68B59));
            FillRoundRect(p, P, 46, 108, 226, 132, 4, Hex(0x9C6644));
            // กองแฟ้มสมุดนักเรียน
            FillRoundRect(p, P, 56, 84, 98, 92, 2.5f, Hex(0x3B82F6));
            FillRoundRect(p, P, 60, 77, 94, 84, 2.5f, Hex(0xFFFFFF));
            FillRoundRect(p, P, 58, 70, 92, 77, 2.5f, Hex(0x10B981));
            // แก้วกาแฟ
            FillRoundRect(p, P, 134, 76, 152, 92, 4, Hex(0xFFFFFF));
            FillCircle(p, P(153, 84), 4.2f * k, Hex(0xFFFFFF));
            FillCircle(p, P(153, 84), 2.0f * k, Hex(0xDFB78C));
            FillPill(p, P(140, 68), P(140, 62), 2.2f * k, Hex(0xFFFFFF));
            FillPill(p, P(146, 66), P(146, 60), 2.2f * k, Hex(0xFFFFFF));
            // โคมไฟตั้งโต๊ะฝั่งขวา
            FillRoundRect(p, P, 192, 86, 214, 92, 3, Hex(0x334155));
            FillPill(p, P(204, 86), P(210, 68), 3.0f * k, Hex(0x475569));
            FillRoundRect(p, P, 194, 58, 216, 70, 6, Hex(0x0D9488));
        }

        // ================= 5. Section นอกโรงเรียน (Outside Preview) =================
        static void DrawOutsidePreview(Painter2D p, Func<float, float, Vector2> P, float k)
        {
            FillRect(p, P, -20, -20, 360, 148, Hex(0xC7EEFF));
            // พระอาทิตย์และก้อนเมฆ
            FillCircle(p, P(286, 30), 16 * k, Hex(0xFDE047));
            FillCircle(p, P(66, 28), 11 * k, Hex(0xFFFFFF));
            FillCircle(p, P(80, 25), 14 * k, Hex(0xFFFFFF));
            FillCircle(p, P(94, 29), 10 * k, Hex(0xFFFFFF));
            FillCircle(p, P(212, 24), 9 * k, Hex(0xFFFFFF));
            FillCircle(p, P(224, 22), 11 * k, Hex(0xFFFFFF));

            // กลุ่มอาคารร้านค้านอกโรงเรียนด้านหลัง
            FillRoundRect(p, P, 16, 44, 78, 102, 8, Hex(0xFDBA74));
            FillRoundRect(p, P, 84, 30, 152, 102, 8, Hex(0x93C5FD));
            FillRoundRect(p, P, 158, 48, 226, 102, 8, Hex(0xF9A8D4));
            FillRoundRect(p, P, 232, 38, 308, 102, 8, Hex(0x86EFAC));

            // กันสาดคาเฟ่ลายสลับ
            for (int i = 0; i < 4; i++)
            {
                float ax = 160 + i * 16;
                FillRoundRect(p, P, ax, 62, ax + 16, 73, 4, i % 2 == 0 ? Hex(0xEF4444) : Hex(0xFFFFFF));
            }
            // หน้าต่างอาคาร
            FillRoundRect(p, P, 98, 42, 114, 58, 3, Hex(0xEFF6FF));
            FillRoundRect(p, P, 122, 42, 138, 58, 3, Hex(0xEFF6FF));
            FillRoundRect(p, P, 98, 66, 114, 82, 3, Hex(0xEFF6FF));
            FillRoundRect(p, P, 122, 66, 138, 82, 3, Hex(0xEFF6FF));
            FillRoundRect(p, P, 248, 52, 292, 76, 5, Hex(0xECFDF5));

            // ต้นไม้ริมทาง
            FillCircle(p, P(14, 82), 16 * k, Hex(0x22C55E));
            FillCircle(p, P(322, 80), 18 * k, Hex(0x16A34A));
            FillCircle(p, P(304, 86), 14 * k, Hex(0x4ADE80));

            // ทางเท้าและถนนหน้าโรงเรียน
            FillRect(p, P, -20, 96, 360, 108, Hex(0xF1F5F9));
            FillRect(p, P, -20, 108, 360, 148, Hex(0x475569));
            for (float dx = 8; dx < 330; dx += 44)
                FillRoundRect(p, P, dx, 118, dx + 22, 123, 2.5f, Hex(0xFDE047));
        }

        // ================= Solid Primitives (Zero Gradients, Zero QuadraticCurveTo) =================

        static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        static void FillRect(Painter2D p, Func<float, float, Vector2> P, float x0, float y0, float x1, float y1, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(P(x0, y0));
            p.LineTo(P(x1, y0));
            p.LineTo(P(x1, y1));
            p.LineTo(P(x0, y1));
            p.ClosePath();
            p.Fill();
        }

        static void FillRoundRect(Painter2D p, Func<float, float, Vector2> P, float x0, float y0, float x1, float y1, float r, Color fill)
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

        static void FillCircle(Painter2D p, Vector2 center, float radius, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        static void FillPill(Painter2D p, Vector2 a, Vector2 b, float width, Color color)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static void FillPoly(Painter2D p, Vector2[] pts, Color fill)
        {
            if (pts == null || pts.Length < 3) return;
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Fill();
        }

        static void FillPlumpPoly(Painter2D p, Vector2[] points, float radius, Color fill)
        {
            if (points == null || points.Length < 3) return;
            p.fillColor = fill;
            p.BeginPath();
            for (int i = 0; i < points.Length; i++)
            {
                var prev = points[(i + points.Length - 1) % points.Length];
                var curr = points[i];
                var next = points[(i + 1) % points.Length];
                var before = Vector2.MoveTowards(curr, prev, Mathf.Min(radius, Vector2.Distance(curr, prev) * 0.36f));
                var after = Vector2.MoveTowards(curr, next, Mathf.Min(radius, Vector2.Distance(curr, next) * 0.36f));
                if (i == 0) p.MoveTo(before); else p.LineTo(before);
                p.BezierCurveTo(Vector2.Lerp(before, curr, 2f / 3f), Vector2.Lerp(after, curr, 2f / 3f), after);
            }
            p.ClosePath();
            p.Fill();
        }
    }
}
