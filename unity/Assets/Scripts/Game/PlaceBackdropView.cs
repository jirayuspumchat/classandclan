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

            // โทนผนังอุ่น ผนังไม้ล่าง และพื้นไม้โทนอบอุ่น
            Color wall = critical ? Hex(0xE3E7EE) : worn ? Hex(0xF2ECE1) : Hex(0xFFF8E7);
            Color dado = critical ? Hex(0xCED6E0) : worn ? Hex(0xE3DAC8) : Hex(0xF6E3BC);
            Color dadoPanel = critical ? Hex(0xC2CBD6) : worn ? Hex(0xD8CEBA) : Hex(0xEDD5A6);
            Color rail = critical ? Hex(0xAEBAC9) : worn ? Hex(0xCEBEA4) : Hex(0xE2BA82);
            Color floor = critical ? Hex(0xB8A592) : worn ? Hex(0xCBA984) : Hex(0xDFB784);
            Color floorStripe = critical ? Hex(0xAD9986) : worn ? Hex(0xBF9C76) : Hex(0xD4A974);
            Color floorShadow = critical ? Hex(0x9A8776) : worn ? Hex(0xAF8C68) : Hex(0xC0935E);
            Color sky = critical ? Hex(0xBAC9DB) : worn ? Hex(0xCFE4F5) : Hex(0x96DEFF);
            Color beam = critical ? HexA(0xFFFFFF, 0.10f) : worn ? HexA(0xFFF9E6, 0.24f) : HexA(0xFFF6D6, 0.42f);

            FillRect(p, P, -20, -20, 360, 148, wall);
            // แผงไม้ผนังล่างพร้อมร่องบัวเพิ่มมิติความอบอุ่น
            FillRect(p, P, -20, 79, 360, 106, dado);
            for (float vx = -4; vx < 344; vx += 26f)
                FillRoundRect(p, P, vx, 85, vx + 18, 102, 3, dadoPanel);
            FillRect(p, P, -20, 77, 360, 82, rail);
            // พื้นไม้ปาร์เกต์โทนน้ำผึ้ง
            DrawFloorPlanks(p, P, 105, 148, floor, floorStripe);

            // ธงสามเหลี่ยมน่ารักพาดเบา ๆ ช่วงกลางด้านบน (หลบป้ายมุมซ้าย-ขวา)
            if (!critical)
            {
                FillPill(p, P(112, 6), P(220, 6), 1.8f * k, worn ? Hex(0xC2B7A3) : Hex(0xD9B589));
                Color[] flags = worn
                    ? new[] { Hex(0xB5C4B1), Hex(0xD9C89E), Hex(0xC9B0A6), Hex(0xA6C0CF), Hex(0xD1BE9B) }
                    : new[] { Hex(0x4ADE80), Hex(0xFDE047), Hex(0xFDA4AF), Hex(0x7DD3FC), Hex(0xFDBA74) };
                for (int i = 0; i < 5; i++)
                {
                    float fx = 122 + i * 22f;
                    float dip = i == 2 ? 3.5f : (i == 1 || i == 3 ? 2.2f : 0.8f);
                    FillPlumpPoly(p, new[] { P(fx - 7, 6 + dip), P(fx + 7, 6 + dip), P(fx, 16 + dip) }, 2.2f * k, flags[i]);
                }
            }

            // บอร์ดโน้ตเล็กฝั่งซ้าย (วางต่ำกว่าป้ายสภาพมุมบนซ้าย)
            FillRoundRect(p, P, 8, 36, 40, 74, 6, worn ? Hex(0xAD8E6F) : Hex(0xC88E55));
            FillRoundRect(p, P, 12, 40, 36, 70, 3.5f, worn ? Hex(0xD8C6B0) : Hex(0xE8C89E));
            FillRoundRect(p, P, 15, 44, 26, 56, 2, Hex(0xFEF08A));
            FillRoundRect(p, P, 23, 52, 33, 66, 2, Hex(0xFFFFFF));
            FillCircle(p, P(20.5f, 45.5f), 1.8f * k, Hex(0xF43F5E));
            FillCircle(p, P(28.0f, 53.5f), 1.8f * k, Hex(0x0EA5E9));

            // หน้าต่างบานใหญ่ฝั่งขวา พร้อมม่านผ้าสีอ่อน วิวต้นไม้ และแสงแดดอุ่น
            FillRoundRect(p, P, 222, 13, 328, 82, 9, Hex(0xFFFFFF));
            FillRoundRect(p, P, 228, 19, 322, 76, 6, sky);
            // เนินพุ่มไม้เขียวชอุ่มด้านนอก
            FillCircle(p, P(244, 72), 16 * k, worn ? Hex(0x88AD90) : Hex(0x6EE793));
            FillCircle(p, P(274, 74), 17 * k, worn ? Hex(0x749C7E) : Hex(0x3EC46D));
            FillCircle(p, P(306, 68), 19 * k, worn ? Hex(0x88AD90) : Hex(0x52D67B));
            // เมฆกลมปุย
            DrawPuffyCloud(p, P, k, 270, 36, 1.0f, Hex(0xFFFFFF));
            // ลูกฟักหน้าต่างสีขาว
            FillRect(p, P, 273, 18, 277, 77, Hex(0xFFFFFF));
            FillRect(p, P, 227, 47, 323, 51, Hex(0xFFFFFF));
            // ผ้าม่านรวบข้างซ้าย-ขวาเพิ่มความน่าอยู่
            Color curtain = critical ? Hex(0xCBD5E1) : worn ? Hex(0xD8E2DC) : Hex(0xBCEFD9);
            Color curtainShade = critical ? Hex(0xB6C2D1) : worn ? Hex(0xC4D2C9) : Hex(0x8CE0BD);
            DrawCurtainSide(p, P, k, 224, 15, 78, true, curtain, curtainShade, Hex(0xFBBF24));
            DrawCurtainSide(p, P, k, 326, 15, 78, false, curtain, curtainShade, Hex(0xFBBF24));
            // ขอบหน้าต่างไม้อุ่น
            FillRoundRect(p, P, 218, 77, 332, 85, 4, worn ? Hex(0xD4BA98) : Hex(0xE8BD87));
            FillRoundRect(p, P, 220, 77, 330, 80, 2, worn ? Hex(0xE4CEB0) : Hex(0xF6D4A4));

            // ลำแสงแดดพาดเฉียงอุ่น ๆ ลงสู่พื้นห้อง
            if (!critical)
            {
                FillPoly(p, new[] { P(236, 20), P(304, 20), P(246, 128), P(162, 128) }, beam);
                FillPoly(p, new[] { P(250, 20), P(274, 20), P(214, 128), P(188, 128) }, HexA(0xFFFDF0, 0.22f));
            }

            // กระดานดำสีเขียวอุ่น / ไวท์บอร์ด + ขอบไม้ + ชอล์ก + โน้ตติดมุม
            Color frameMain = white ? Hex(0x94A3B8) : worn ? Hex(0xB38354) : Hex(0xC98846);
            Color frameTop = white ? Hex(0xCBD5E1) : worn ? Hex(0xC99A6B) : Hex(0xE0A362);
            Color boardBg = white ? Hex(0xFFFFFF) : worn ? Hex(0x2F5E4B) : Hex(0x1D6A4C);
            Color boardHi = white ? Hex(0xF8FAFC) : worn ? Hex(0x366B56) : Hex(0x247A58);
            FillRoundRect(p, P, 48, 18, 196, 80, 10, frameMain);
            FillRoundRect(p, P, 51, 19, 193, 25, 4, frameTop);
            FillRoundRect(p, P, 55, 24, 189, 73, 6, boardBg);
            FillRoundRect(p, P, 57, 25, 187, 38, 4, boardHi);
            // ตัวหนังสือชอล์ก + ภาพวาดกราฟบนกระดาน (เว้นมุมซ้ายบนให้พ้นป้ายสภาพ)
            FillPill(p, P(68, 40), P(116, 40), 3.4f * k, white ? Hex(0x2563EB) : Hex(0xECFEF5));
            FillPill(p, P(68, 50), P(104, 50), 2.8f * k, white ? Hex(0xEF4444) : Hex(0xB8EBD4));
            FillPill(p, P(68, 59), P(92, 59), 2.8f * k, white ? Hex(0x10B981) : Hex(0xB8EBD4));
            // วงกลมแผนภูมิบนกระดาน
            FillCircle(p, P(150, 49), 11.5f * k, white ? Hex(0xE0F2FE) : Hex(0x2B8763));
            FillCircle(p, P(150, 49), 7.0f * k, Hex(0xFFD166));
            FillCircle(p, P(153, 46), 3.0f * k, Hex(0x38BDF8));
            // โน้ตสีเหลืองแปะมุมขวาล่างกระดาน
            FillRoundRect(p, P, 171, 56, 184, 68, 2.5f, Hex(0xFEF08A));
            FillCircle(p, P(177.5f, 57.5f), 1.6f * k, Hex(0xF43F5E));
            // รางวางแปรงลบกระดาน + แปรง + ชอล์กสี
            FillRoundRect(p, P, 62, 73, 182, 80, 3.5f, white ? Hex(0x64748B) : Hex(0x9C632E));
            FillRoundRect(p, P, 138, 68, 158, 75, 2.5f, Hex(0xF8FAFC));
            FillRoundRect(p, P, 138, 68, 158, 71.5f, 2f, Hex(0x10B981));
            if (white)
            {
                FillPill(p, P(74, 71), P(88, 71), 3.6f * k, Hex(0x2563EB));
                FillPill(p, P(94, 71), P(108, 71), 3.6f * k, Hex(0xEF4444));
            }
            else
            {
                FillPill(p, P(74, 71.5f), P(85, 71.5f), 2.8f * k, Hex(0xFFFFFF));
                FillPill(p, P(91, 71.5f), P(101, 71.5f), 2.8f * k, Hex(0xFDE047));
                FillPill(p, P(107, 71.5f), P(115, 71.5f), 2.8f * k, Hex(0xFDA4AF));
            }

            // นาฬิกากลมทรงอวบน่ารักระหว่างกระดานกับหน้าต่าง
            FillCircle(p, P(209, 32), 11.8f * k, worn ? Hex(0xCBD5E1) : Hex(0x34D399));
            FillCircle(p, P(209, 32), 9.4f * k, stopped ? Hex(0xFF957F) : Hex(0xFFFFFF));
            FillCircle(p, P(209, 25.5f), 1.0f * k, Hex(0x94A3B8));
            FillCircle(p, P(215.5f, 32), 1.0f * k, Hex(0x94A3B8));
            FillCircle(p, P(209, 38.5f), 1.0f * k, Hex(0x94A3B8));
            FillCircle(p, P(202.5f, 32), 1.0f * k, Hex(0x94A3B8));
            FillPill(p, P(209, 32), P(209, 26.5f), 2.1f * k, Hex(0x1E293B));
            FillPill(p, P(209, 32), P(213.8f, 33.8f), 2.0f * k, Hex(0x00B85A));
            FillCircle(p, P(209, 32), 1.6f * k, Hex(0x1E293B));

            // ของตกแต่งขอบหน้าต่าง: กองหนังสือเล็ก + กระถางต้นไม้
            FillRoundRect(p, P, 240, 72, 262, 77, 2f, Hex(0x38BDF8));
            FillRoundRect(p, P, 243, 67.5f, 260, 72, 2f, Hex(0xFBBF24));
            DrawCozyPlant(p, P, k, 293, 77, 0.92f, Hex(0xE07A5F), Hex(0xC96248), wilted, worn);

            // กระถางต้นไม้มุมขวาบนพื้นห้อง
            DrawCozyPlant(p, P, k, 322, 114, 1.15f, Hex(0xF8FAFC), Hex(0xE2E8F0), wilted, worn);

            // แถวโต๊ะนักเรียนด้านหน้า (มีเงาพื้นทึบ + เก้าอี้ + ของใช้มีชีวิตชีวา)
            DrawCozyDesk(p, P, k, 14, 95, 86, 128, Hex(0xDE9E5A), Hex(0xF0BA7A), Hex(0xB07336), floorShadow);
            DrawCozyDesk(p, P, k, 116, 94, 198, 128, Hex(0xE6A864), Hex(0xF7C88B), Hex(0xB87A3B), floorShadow);
            DrawCozyDesk(p, P, k, 226, 96, 300, 128, Hex(0xDE9E5A), Hex(0xF0BA7A), Hex(0xB07336), floorShadow);

            // โต๊ะซ้าย: กระติกน้ำสีมิ้นต์ + สมุด
            FillRoundRect(p, P, 26, 89, 54, 95, 2.2f, Hex(0x60A5FA));
            FillRoundRect(p, P, 62, 81, 71, 95, 3.5f, Hex(0x34D399));
            FillRoundRect(p, P, 63.5f, 78, 69.5f, 82, 2f, Hex(0xFFFFFF));

            // โต๊ะกลาง (โต๊ะเรา): สมุดเปิดพร้อมที่คั่น + กล่องดินสอ + ดินสอ + กระเป๋านักเรียนแขวนข้างโต๊ะ
            DrawOpenBook(p, P, 128, 86, 162, 95, Hex(0x00C896), Hex(0xF43F5E));
            FillRoundRect(p, P, 167, 88, 189, 95, 3.5f, Hex(0xFBBF24));
            FillPill(p, P(171, 91.5f), P(185, 91.5f), 1.8f * k, Hex(0xFFFFFF));
            // กระเป๋านักเรียนทรงอวบแขวนข้างขวาโต๊ะกลาง
            FillRoundRect(p, P, 193, 102, 212, 124, 7, Hex(0x0EA5E9));
            FillRoundRect(p, P, 196, 112, 209, 121, 4, Hex(0x38BDF8));
            FillPill(p, P(199, 114), P(206, 114), 2.0f * k, Hex(0xFDE047));

            // โต๊ะขวา: กองหนังสือเรียนสีอบอุ่น
            FillRoundRect(p, P, 244, 90, 276, 96, 2.2f, Hex(0xF97316));
            FillRoundRect(p, P, 248, 84, 274, 90, 2.2f, Hex(0xA78BFA));

            // ร่องรอยสภาพอาคารเมื่อทรุดโทรม/วิกฤต
            if (worn)
            {
                FillRoundRect(p, P, 12, 82, 34, 91, 3.5f, Hex(0xC4BCB0));
                FillPill(p, P(204, 48), P(212, 57), 2.2f * k, Hex(0x94A3B8));
                FillPill(p, P(212, 57), P(208, 65), 2.0f * k, Hex(0x94A3B8));
            }
        }

        static void DrawCozyDesk(Painter2D p, Func<float, float, Vector2> P, float k, float x0, float y0, float x1, float y1,
            Color top, Color topHi, Color leg, Color floorShadow)
        {
            // เงาพื้นสีทึบใต้โต๊ะ
            FillEllipse(p, P((x0 + x1) * 0.5f, y1 - 2), (x1 - x0) * 0.48f * k, 4.2f * k, floorShadow);
            // พนักเก้าอี้นักเรียนโผล่ด้านล่าง
            FillRoundRect(p, P, x0 + 18, y0 + 18, x1 - 18, y1 - 1, 5, leg);
            FillRoundRect(p, P, x0 + 22, y0 + 21, x1 - 22, y0 + 29, 3, top);
            // ขาโต๊ะมนอวบ
            FillRoundRect(p, P, x0 + 6, y0 + 8, x0 + 14, y1, 3f, leg);
            FillRoundRect(p, P, x1 - 14, y0 + 8, x1 - 6, y1, 3f, leg);
            // ลิ้นชักใต้โต๊ะ
            FillRoundRect(p, P, x0 + 10, y0 + 10, x1 - 10, y0 + 19, 3.5f, Hex(0x8C5626));
            FillRoundRect(p, P, x0 + 16, y0 + 13, x1 - 16, y0 + 17, 2f, Hex(0x6E421C));
            // หน้าโต๊ะไม้พร้อมไฮไลต์ขอบบน
            FillRoundRect(p, P, x0, y0, x1, y0 + 11.5f, 5f, top);
            FillRoundRect(p, P, x0 + 3, y0 + 1.2f, x1 - 3, y0 + 4.8f, 2.5f, topHi);
        }

        // ================= 2. ห้องสมุดกลาง (Library) =================
        static void DrawLibrary(Painter2D p, Func<float, float, Vector2> P, float k, bool worn, bool critical)
        {
            Color wall = critical ? Hex(0xE0DCD4) : worn ? Hex(0xF1E7D8) : Hex(0xFDF3DF);
            Color wallTrim = critical ? Hex(0xD2CCC2) : worn ? Hex(0xE5D8C5) : Hex(0xF4E2BE);
            Color shelfWood = critical ? Hex(0x7E6D5E) : worn ? Hex(0x946848) : Hex(0xA66E43);
            Color shelfHi = critical ? Hex(0x948374) : worn ? Hex(0xAB7E5B) : Hex(0xC28656);
            Color shelfBack = critical ? Hex(0x5C4F44) : worn ? Hex(0x6B4932) : Hex(0x6D4327);
            Color floor = critical ? Hex(0xAA9784) : worn ? Hex(0xBE9A74) : Hex(0xCFA16E);
            Color floorStripe = critical ? Hex(0x9F8C7A) : worn ? Hex(0xB28E68) : Hex(0xC29360);

            FillRect(p, P, -20, -20, 360, 148, wall);
            // กรอบโค้งตกแต่งผนังด้านหลัง
            FillRoundRect(p, P, 122, 4, 220, 106, 46, wallTrim);
            // พื้นไม้และพรมทอวงรีแสนอบอุ่น
            DrawFloorPlanks(p, P, 103, 148, floor, floorStripe);
            FillEllipse(p, P(171, 120), 102 * k, 15 * k, worn ? Hex(0x6F8F88) : Hex(0x2B8A78));
            FillEllipse(p, P(171, 120), 86 * k, 11.5f * k, worn ? Hex(0xDFD3BE) : Hex(0xFBE9C6));
            FillEllipse(p, P(171, 120), 68 * k, 8.2f * k, worn ? Hex(0xB37D6B) : Hex(0xE07A5F));

            // หน้าต่างโค้งใหญ่กลางห้องสมุด มองเห็นท้องฟ้า เมฆ และยอดไม้เขียว
            FillRoundRect(p, P, 128, 9, 214, 98, 40, shelfHi);
            FillRoundRect(p, P, 132, 13, 210, 94, 36, Hex(0xFFFFFF));
            FillRoundRect(p, P, 137, 18, 205, 89, 31, critical ? Hex(0xBAC8D9) : Hex(0xA6E1FF));
            // พุ่มไม้ด้านนอก + เมฆปุย
            FillCircle(p, P(150, 82), 14 * k, worn ? Hex(0x7DA386) : Hex(0x5BD480));
            FillCircle(p, P(174, 86), 16 * k, worn ? Hex(0x6B9174) : Hex(0x3DB965));
            FillCircle(p, P(196, 80), 15 * k, worn ? Hex(0x7DA386) : Hex(0x6CE08F));
            DrawPuffyCloud(p, P, k, 171, 41, 0.92f, Hex(0xFFFFFF));
            // ลูกฟักหน้าต่างสีขาว
            FillRect(p, P, 169, 17, 173, 90, Hex(0xFFFFFF));
            FillRect(p, P, 136, 54, 206, 58, Hex(0xFFFFFF));
            FillRoundRect(p, P, 126, 91, 216, 98, 3.5f, shelfWood);

            // แสงอุ่นจากหน้าต่างส่องลงกลางโต๊ะ
            if (!critical)
                FillPoly(p, new[] { P(144, 58), P(198, 58), P(226, 112), P(116, 112) }, HexA(0xFFF9DE, 0.28f));

            // ชั้นหนังสือไม้ซ้าย-ขวา พร้อมหนังสือเอียง กระถางจิ๋ว และไม้เลื้อยห้อยมุมชั้น
            DrawCozyBookshelf(p, P, k, 10, 12, 118, 106, shelfWood, shelfHi, shelfBack, worn, true);
            DrawCozyBookshelf(p, P, k, 224, 12, 332, 106, shelfWood, shelfHi, shelfBack, worn, false);

            // ไม้เลื้อยอ่อน ๆ ห้อยลงตรงมุมในของชั้นหนังสือ
            Color ivyA = worn ? Hex(0x7A9C7E) : Hex(0x34D399);
            Color ivyB = worn ? Hex(0x688A6C) : Hex(0x10B981);
            DrawTrailingIvy(p, P, k, 115, 22, ivyA, ivyB);
            DrawTrailingIvy(p, P, k, 227, 22, ivyA, ivyB);

            // โคมไฟห้อยเพดานทรงโดมสีเขียวมรกต พร้อมแสงอุ่น
            Color lampShade = worn ? Hex(0x64748B) : Hex(0x0F766E);
            Color lampHi = worn ? Hex(0x94A3B8) : Hex(0x14B8A6);
            Color lampGlow = critical ? HexA(0xFFF6CC, 0.08f) : HexA(0xFDE68A, 0.26f);
            DrawHangingLamp(p, P, k, 118, 25, lampShade, lampHi, lampGlow);
            DrawHangingLamp(p, P, k, 224, 25, lampShade, lampHi, lampGlow);

            // เบาะเก้าอี้อ่านหนังสือทรงอวบนุ่มโผล่ด้านซ้าย-ขวาของโต๊ะ
            FillRoundRect(p, P, 76, 94, 104, 124, 11, worn ? Hex(0xA67867) : Hex(0xE07A5F));
            FillRoundRect(p, P, 80, 97, 100, 109, 6, worn ? Hex(0xBC8F7E) : Hex(0xF2957B));
            FillRoundRect(p, P, 238, 94, 266, 124, 11, worn ? Hex(0x6E8E85) : Hex(0x2D9D85));
            FillRoundRect(p, P, 242, 97, 262, 109, 6, worn ? Hex(0x87A69D) : Hex(0x4AB89E));

            // โต๊ะอ่านหนังสือกลางห้องพร้อมเงาพื้นทึบ
            FillEllipse(p, P(171, 125), 76 * k, 5.5f * k, HexA(0x5C3A21, 0.25f));
            FillRoundRect(p, P, 106, 109, 119, 130, 3.5f, Hex(0x7D4F2D));
            FillRoundRect(p, P, 223, 109, 236, 130, 3.5f, Hex(0x7D4F2D));
            FillRoundRect(p, P, 114, 114, 228, 120, 3f, Hex(0x8E5C38));
            FillRoundRect(p, P, 94, 96, 248, 112, 6.5f, Hex(0xB88150));
            FillRoundRect(p, P, 98, 97.5f, 244, 102, 3f, Hex(0xD39D6C));

            // หนังสือเปิดกลางโต๊ะพร้อมที่คั่นสีแดง
            DrawOpenBook(p, P, 149, 86, 193, 97, Hex(0x0F766E), Hex(0xEF4444));
            // กองหนังสือนิยายโทนพาสเทลฝั่งซ้าย
            FillRoundRect(p, P, 108, 89, 136, 96, 2.5f, Hex(0x3B82F6));
            FillPill(p, P(112, 92.5f), P(130, 92.5f), 1.8f * k, Hex(0x93C5FD));
            FillRoundRect(p, P, 112, 82, 134, 89, 2.5f, Hex(0xF59E0B));
            FillRoundRect(p, P, 115, 76, 131, 82, 2.5f, Hex(0xEC4899));
            // แก้วชาอุ่นมีควัน + โคมไฟตั้งโต๊ะจิ๋วฝั่งขวา
            DrawSteamingMug(p, P, k, 204, 84, Hex(0xFDE047), Hex(0xFEF9C3), Hex(0xFFFFFF));
            FillRoundRect(p, P, 225, 92, 241, 96, 2f, Hex(0xD97706));
            FillPill(p, P(233, 92), P(233, 83), 2.6f * k, Hex(0xF59E0B));
            FillRoundRect(p, P, 224, 76, 242, 84, 4.5f, Hex(0x10B981));
            FillCircle(p, P(233, 84.5f), 2.4f * k, Hex(0xFEF08A));
        }

        static void DrawCozyBookshelf(Painter2D p, Func<float, float, Vector2> P, float k,
            float x0, float y0, float x1, float y1, Color wood, Color woodHi, Color back, bool muted, bool isLeft)
        {
            FillRoundRect(p, P, x0 - 2, y0 - 2, x1 + 2, y0 + 6, 4, woodHi);
            FillRoundRect(p, P, x0, y0, x1, y1, 7, wood);
            FillRoundRect(p, P, x0 + 6, y0 + 6, x1 - 6, y1 - 6, 4, back);

            Color[] palette = muted
                ? new[] { Hex(0xC28B70), Hex(0x7B9E97), Hex(0x94A3B8), Hex(0xC9B07A), Hex(0x9C84A6), Hex(0xC99F8E) }
                : new[] { Hex(0xF28482), Hex(0x2EC4B6), Hex(0x60A5FA), Hex(0xF6BD60), Hex(0x84A59D), Hex(0xA78BFA), Hex(0xFB923C) };

            float rowH = (y1 - y0 - 12f) / 3f;
            for (int r = 0; r < 3; r++)
            {
                float sy = y0 + 6 + (r + 1) * rowH;
                float bx = x0 + 9;
                int idx = r * 4 + (isLeft ? 0 : 2);
                while (bx < x1 - 15)
                {
                    // เว้นช่องเล็กวางต้นไม้จิ๋วบนชั้นกลางด้านใน
                    if (r == 1 && ((isLeft && bx > x1 - 32 && bx < x1 - 18) || (!isLeft && bx < x0 + 24)))
                    {
                        DrawCozyPlant(p, P, k, bx + 6, sy - 4, 0.52f, Hex(0xE07A5F), Hex(0xC96248), false, muted);
                        bx += 16f;
                        continue;
                    }
                    float bw = 7.5f + ((idx * 5) % 5);
                    float bh = rowH - 6.5f - ((idx * 3) % 5);
                    if (bx + bw > x1 - 9) break;
                    Color bookCol = palette[idx % palette.Length];
                    // ทำหนังสือเอียงน่ารัก 1 เล่มต่อชั้น
                    if ((idx % 6) == 4 && bx + bw + 5 < x1 - 9)
                    {
                        FillPlumpPoly(p, new[]
                        {
                            P(bx + 3, sy - 4 - bh), P(bx + bw + 3, sy - 4 - bh),
                            P(bx + bw, sy - 4), P(bx, sy - 4)
                        }, 1.8f * k, bookCol);
                        bx += bw + 4.5f;
                    }
                    else
                    {
                        FillRoundRect(p, P, bx, sy - 4 - bh, bx + bw, sy - 4, 2.2f, bookCol);
                        if (idx % 2 == 0)
                            FillRect(p, P, bx + 1.2f, sy - 4 - bh + 4.5f, bx + bw - 1.2f, sy - 4 - bh + 6.8f, HexA(0xFFFDF5, 0.55f));
                        bx += bw + 2.0f;
                    }
                    idx++;
                }
                if (r < 2)
                {
                    FillRect(p, P, x0 + 5, sy - 4, x1 - 5, sy + 1.5f, wood);
                    FillRect(p, P, x0 + 6, sy - 4, x1 - 6, sy - 2.2f, woodHi);
                }
            }
        }

        static void DrawHangingLamp(Painter2D p, Func<float, float, Vector2> P, float k, float cx, float y,
            Color shade, Color shadeHi, Color glow)
        {
            FillPoly(p, new[] { P(cx - 10, y + 6), P(cx + 10, y + 6), P(cx + 36, 118), P(cx - 36, 118) }, glow);
            FillRect(p, P, cx - 1.5f, -4, cx + 1.5f, y - 1, Hex(0x475569));
            FillRoundRect(p, P, cx - 3.5f, y - 4, cx + 3.5f, y, 2, Hex(0xF59E0B));
            FillCircle(p, P(cx, y + 7.5f), 5.0f * k, HexA(0xFEF08A, 0.55f));
            FillCircle(p, P(cx, y + 7.2f), 3.4f * k, Hex(0xFEF9C3));
            FillRoundRect(p, P, cx - 13, y - 2, cx + 13, y + 8, 7, shade);
            FillPill(p, P(cx - 6, y + 1.5f), P(cx - 1, y + 1.5f), 2.2f * k, shadeHi);
        }

        // ================= 3. ศูนย์แล็บวิทย์-คอม STEM/EP (Lab) =================
        static void DrawLab(Painter2D p, Func<float, float, Vector2> P, float k, string roomKind)
        {
            bool isEp = roomKind == "ep";
            Color wall = isEp ? Hex(0xEFF9FF) : Hex(0xEEFBF5);
            Color woodWall = isEp ? Hex(0xF3E6D3) : Hex(0xF5E8D3);
            Color woodSlat = isEp ? Hex(0xE6D3B8) : Hex(0xE9D5B8);
            Color accent = isEp ? Hex(0x06B6D4) : Hex(0x00B894);
            Color accentSoft = isEp ? Hex(0x67E8F9) : Hex(0x5EEAD4);
            Color accentDeep = isEp ? Hex(0x0E7490) : Hex(0x047857);

            FillRect(p, P, -20, -20, 360, 148, wall);
            // แผงไม้เบิร์ชโทนสว่างด้านหลัง เพิ่มความอบอุ่นแบบสตูดิโอ STEM สมัยใหม่
            FillRoundRect(p, P, 10, 12, 102, 88, 10, woodWall);
            FillRoundRect(p, P, 236, 12, 330, 88, 10, woodWall);
            for (float sx = 246; sx <= 318; sx += 14f)
                FillRoundRect(p, P, sx, 18, sx + 5, 84, 2.5f, woodSlat);

            // หน้าต่างกระจกใสฝั่งซ้ายรับแสงแดดและวิวต้นไม้
            FillRoundRect(p, P, 16, 16, 96, 76, 9, Hex(0xFFFFFF));
            FillRoundRect(p, P, 21, 21, 91, 71, 6, Hex(0xA6E3FF));
            FillCircle(p, P(36, 68), 14 * k, Hex(0x5EE388));
            FillCircle(p, P(62, 70), 15 * k, Hex(0x36C068));
            FillCircle(p, P(84, 66), 13 * k, Hex(0x6EE793));
            DrawPuffyCloud(p, P, k, 56, 36, 0.85f, Hex(0xFFFFFF));
            FillRect(p, P, 54, 20, 58, 72, Hex(0xFFFFFF));
            // ลำแสงอ่อนเฉียงลงโต๊ะ
            FillPoly(p, new[] { P(24, 22), P(78, 22), P(114, 92), P(44, 92) }, HexA(0xFFFDF0, 0.24f));

            // โคมไฟรางเพดานทรงมนโทนอุ่นตรงกลาง
            FillRect(p, P, 146, -2, 148.5f, 6, Hex(0x64748B));
            FillRect(p, P, 190.5f, -2, 193, 6, Hex(0x64748B));
            FillRoundRect(p, P, 134, 5, 205, 11, 4, Hex(0xFFFFFF));
            FillRoundRect(p, P, 139, 9, 200, 11.5f, 2, Hex(0xFEF08A));

            // กระดานอัจฉริยะกรอบไม้เบิร์ชตรงกลาง แสดงโมเลกุลและกราฟสีสดใส
            FillRoundRect(p, P, 110, 17, 228, 79, 10, Hex(0xDEB482));
            FillRoundRect(p, P, 115, 22, 223, 74, 7, Hex(0x16243B));
            // ภาพโมเลกุลสีสดด้านซ้ายจอ
            FillPill(p, P(132, 40), P(146, 52), 2.8f * k, Hex(0x64748B));
            FillPill(p, P(146, 52), P(160, 38), 2.8f * k, Hex(0x64748B));
            FillPill(p, P(146, 52), P(134, 62), 2.8f * k, Hex(0x64748B));
            FillCircle(p, P(146, 52), 6.2f * k, accent);
            FillCircle(p, P(144, 50), 2.0f * k, accentSoft);
            FillCircle(p, P(132, 40), 4.4f * k, Hex(0x38BDF8));
            FillCircle(p, P(160, 38), 4.2f * k, Hex(0xFBBF24));
            FillCircle(p, P(134, 62), 3.6f * k, Hex(0xF472B6));
            // กราฟแท่งสีสดด้านขวาจอ
            FillRoundRect(p, P, 174, 48, 182, 62, 3, Hex(0x38BDF8));
            FillRoundRect(p, P, 185, 39, 193, 62, 3, Hex(0x34D399));
            FillRoundRect(p, P, 196, 44, 204, 62, 3, Hex(0xFBBF24));
            FillRoundRect(p, P, 207, 33, 215, 62, 3, Hex(0xFB7185));
            FillPill(p, P(174, 67), P(214, 67), 2.6f * k, Hex(0x475569));

            // ชั้นไม้วางของฝั่งขวา (วางใต้ป้ายมุมบนขวา) พร้อมต้นไม้จิ๋วและขวดโหล
            FillRoundRect(p, P, 242, 44, 324, 50, 3, Hex(0xD9A972));
            FillRoundRect(p, P, 248, 32, 260, 44, 3, Hex(0xFBBF24));
            FillRoundRect(p, P, 250, 30, 258, 33, 1.5f, Hex(0x92400E));
            FillRoundRect(p, P, 265, 34, 275, 44, 2.5f, Hex(0x38BDF8));
            FillRoundRect(p, P, 277, 31, 286, 44, 2.5f, Hex(0xF472B6));
            DrawCozyPlant(p, P, k, 305, 44, 0.72f, Hex(0xFFFFFF), Hex(0xE2E8F0), false, false);

            // โต๊ะปฏิบัติการท็อปไม้เบิร์ชอุ่น + ตู้สีขาวสะอาด + สตูลไม้กลม
            FillRect(p, P, -8, 101, 348, 148, Hex(0xE6ECEF));
            FillRoundRect(p, P, 14, 105, 104, 126, 6, Hex(0xF8FAFC));
            FillRoundRect(p, P, 114, 105, 224, 126, 6, Hex(0xF8FAFC));
            FillRoundRect(p, P, 234, 105, 326, 126, 6, Hex(0xF8FAFC));
            FillPill(p, P(52, 111), P(66, 111), 2.6f * k, accent);
            FillPill(p, P(162, 111), P(176, 111), 2.6f * k, accent);
            FillPill(p, P(273, 111), P(287, 111), 2.6f * k, accent);
            // สตูลกลมไม้เบิร์ชน่ารักหน้าโต๊ะ
            FillRoundRect(p, P, 84, 114, 116, 122, 4, Hex(0xD9A36A));
            FillRoundRect(p, P, 90, 121, 95, 132, 2, Hex(0x94A3B8));
            FillRoundRect(p, P, 105, 121, 110, 132, 2, Hex(0x94A3B8));
            // ท็อปโต๊ะไม้เบิร์ชอุ่นพร้อมไฮไลต์
            FillRoundRect(p, P, -8, 90, 348, 102, 5, Hex(0xE2B57E));
            FillRoundRect(p, P, -8, 90, 348, 94, 3, Hex(0xF3CE9C));

            // กล้องจุลทรรศน์ทรงอวบน่ารักฝั่งซ้าย
            FillRoundRect(p, P, 30, 86, 60, 92, 3.5f, accentDeep);
            FillPill(p, P(48, 86), P(56, 64), 5.5f * k, Hex(0xFFFFFF));
            FillPill(p, P(56, 64), P(44, 56), 5.5f * k, Hex(0xFFFFFF));
            FillRoundRect(p, P, 31, 74, 49, 78, 2, Hex(0x334155));
            FillPill(p, P(36, 73), P(44, 73), 2.4f * k, Hex(0x38BDF8));
            FillPill(p, P(44, 54), P(38, 67), 6.2f * k, accent);
            FillPill(p, P(46, 51), P(42, 56), 4.8f * k, Hex(0x1E293B));
            FillCircle(p, P(55, 65), 3.6f * k, accentSoft);

            // แล็ปท็อปพาสเทล + สมุดบันทึกบนโต๊ะกลาง
            FillRoundRect(p, P, 96, 60, 146, 89, 6, Hex(0x334155));
            FillRoundRect(p, P, 100, 64, 142, 85, 3.5f, isEp ? Hex(0x38BDF8) : Hex(0x0EA5E9));
            FillPill(p, P(107, 71), P(125, 71), 2.8f * k, Hex(0xE0F2FE));
            FillPill(p, P(107, 78), P(134, 78), 2.6f * k, Hex(0xBAE6FD));
            FillRoundRect(p, P, 90, 88, 152, 92, 2.5f, Hex(0x94A3B8));
            DrawOpenBook(p, P, 160, 83, 192, 91, Hex(0xF59E0B), Hex(0x10B981));

            // โหลแก้วเทอราเรียมต้นอ่อน (เติมชีวิตชีวาให้ห้องแล็บ)
            FillRoundRect(p, P, 203, 66, 227, 90, 12, HexA(0xFFFFFF, 0.82f));
            FillRoundRect(p, P, 205, 84, 225, 91, 3.5f, Hex(0xB87E4B));
            FillEllipse(p, P(215, 84), 8 * k, 3.2f * k, Hex(0x8C5A32));
            FillPill(p, P(215, 83), P(215, 75), 2.2f * k, Hex(0x16A34A));
            FillEllipse(p, P(211, 75), 4.2f * k, 2.6f * k, Hex(0x4ADE80));
            FillEllipse(p, P(219, 74), 4.2f * k, 2.6f * k, Hex(0x22C55E));
            FillPill(p, P(208, 72), P(208, 77), 2.0f * k, Hex(0xFFFFFF));

            // ขวดทดลองรูปกรวยอวบมน + น้ำยาฟองฟู่
            FillRoundRect(p, P, 246, 52, 264, 58, 3f, Hex(0xCBD5E1));
            FillRoundRect(p, P, 249, 56, 261, 69, 2.5f, Hex(0xFFFFFF));
            FillPlumpPoly(p, new[]
            {
                P(249, 65), P(261, 65), P(275, 87), P(271, 92), P(239, 92), P(235, 87)
            }, 4.5f * k, Hex(0xFFFFFF));
            FillPlumpPoly(p, new[]
            {
                P(243, 75), P(267, 75), P(273, 87), P(269, 91), P(241, 91), P(237, 87)
            }, 3.6f * k, accent);
            FillCircle(p, P(251, 84), 3.0f * k, Hex(0xFFFFFF));
            FillCircle(p, P(260, 80), 2.0f * k, Hex(0xFFFFFF));
            FillCircle(p, P(255, 44), 3.4f * k, accent);
            FillCircle(p, P(263, 36), 2.3f * k, Hex(0x38BDF8));

            // แท่นไม้หลอดทดลอง 3 หลอดสีสดใส
            FillRoundRect(p, P, 286, 59, 294, 89, 4, Hex(0xFB7185));
            FillRoundRect(p, P, 298, 55, 306, 89, 4, Hex(0xFBBF24));
            FillRoundRect(p, P, 310, 63, 318, 89, 4, Hex(0xA78BFA));
            FillPill(p, P(289, 66), P(289, 76), 1.8f * k, HexA(0xFFFFFF, 0.72f));
            FillPill(p, P(301, 62), P(301, 74), 1.8f * k, HexA(0xFFFFFF, 0.72f));
            FillPill(p, P(313, 69), P(313, 78), 1.8f * k, HexA(0xFFFFFF, 0.72f));
            FillRoundRect(p, P, 280, 83, 324, 92, 4, Hex(0xB87E4B));
            FillRoundRect(p, P, 282, 83, 322, 86, 2, Hex(0xD9A36A));
        }

        // ================= 4. ห้องพักครู & ฝ่ายวิชาการ (Teachers' Room) =================
        static void DrawTeachersRoom(Painter2D p, Func<float, float, Vector2> P, float k)
        {
            // ผนังสีครีมเสจอุ่น + ผนังไม้ล่าง + พื้นไม้โทนน้ำผึ้ง
            FillRect(p, P, -20, -20, 360, 148, Hex(0xF6F7EC));
            FillRect(p, P, -20, 80, 360, 104, Hex(0xE8ECD8));
            FillRect(p, P, -20, 78, 360, 83, Hex(0xDFBD8C));
            DrawFloorPlanks(p, P, 103, 148, Hex(0xD8AD7C), Hex(0xCCA06E));
            // พรมทอขอบอุ่นฝั่งซ้ายล่าง
            FillRoundRect(p, P, 16, 112, 246, 134, 12, Hex(0xE9DFCA));
            FillRoundRect(p, P, 24, 116, 238, 130, 8, Hex(0xD8E8D8));

            // หน้าต่างแดดบ่ายอุ่นฝั่งซ้าย มู่ลี่เปิดครึ่งบานเห็นวิวสวนสีเขียว
            FillRoundRect(p, P, 14, 13, 98, 82, 9, Hex(0xFFFFFF));
            FillRoundRect(p, P, 19, 18, 93, 77, 6, Hex(0xA6E1FF));
            // ต้นไม้ด้านนอก
            FillCircle(p, P(36, 72), 15 * k, Hex(0x6EE793));
            FillCircle(p, P(68, 74), 16 * k, Hex(0x3EC46D));
            // มู่ลี่ไม้อุ่นเปิดครึ่งบน
            for (float y = 20; y <= 41; y += 7f)
                FillRoundRect(p, P, 20, y, 92, y + 4.4f, 2, Hex(0xFDE6A8));
            // ม่านผ้าด้านซ้าย + ขอบหน้าต่าง
            DrawCurtainSide(p, P, k, 15, 15, 78, true, Hex(0xDCEAD6), Hex(0xC2D9B9), Hex(0xE09F5A));
            FillRoundRect(p, P, 11, 77, 101, 84, 3.5f, Hex(0xE3BA86));
            // ลำแสงแดดอุ่นส่องลงบนโต๊ะครู
            FillPoly(p, new[] { P(22, 46), P(90, 46), P(148, 118), P(44, 118) }, HexA(0xFFF6D6, 0.34f));

            // บอร์ดไม้ก๊อกอบอุ่นตรงกลาง ติดโน้ตหลากสีและใบประกาศติดดาว
            FillRoundRect(p, P, 110, 17, 224, 77, 9, Hex(0xB87E4B));
            FillRoundRect(p, P, 113, 18, 221, 23, 3.5f, Hex(0xD49B66));
            FillRoundRect(p, P, 116, 23, 218, 71, 5.5f, Hex(0xE5C195));
            // กระดาษโน้ตและรูปถ่ายห้องเรียน
            FillRoundRect(p, P, 123, 29, 150, 53, 3, Hex(0xFEF08A));
            FillPill(p, P(128, 39), P(144, 39), 2.2f * k, Hex(0xCA8A04));
            FillPill(p, P(128, 45), P(140, 45), 2.0f * k, Hex(0xEAB308));
            FillRoundRect(p, P, 156, 30, 188, 63, 3.5f, Hex(0xFFFFFF));
            FillPill(p, P(162, 42), P(182, 42), 2.4f * k, Hex(0x64748B));
            FillPill(p, P(162, 49), P(178, 49), 2.2f * k, Hex(0x94A3B8));
            FillPill(p, P(162, 56), P(174, 56), 2.2f * k, Hex(0xCBD5E1));
            // การ์ดรูปถ่ายเล็กสีมิ้นต์ด้านขวา
            FillRoundRect(p, P, 193, 29, 213, 55, 3, Hex(0xFFFFFF));
            FillRoundRect(p, P, 196, 32, 210, 47, 2, Hex(0xA7F3D0));
            FillCircle(p, P(203, 40), 3.6f * k, Hex(0xFBBF24));
            // หมุดปักกลมสีสด
            FillCircle(p, P(136.5f, 30.5f), 2.4f * k, Hex(0xEF4444));
            FillCircle(p, P(172, 31.5f), 2.4f * k, Hex(0x3B82F6));
            FillCircle(p, P(203, 30.5f), 2.4f * k, Hex(0x10B981));

            // ตู้ไม้และมุมชงชาแสนอบอุ่นฝั่งขวา (แทนตู้เหล็กสีเทา)
            FillRoundRect(p, P, 238, 46, 328, 108, 8, Hex(0xA66E43));
            FillRoundRect(p, P, 235, 44, 331, 51, 4, Hex(0xC98E5B));
            // ช่องชั้นวางแฟ้มและตะกร้าหวาย
            FillRoundRect(p, P, 245, 55, 321, 77, 4, Hex(0x6F462C));
            FillRoundRect(p, P, 249, 59, 258, 76, 2, Hex(0x3B82F6));
            FillRoundRect(p, P, 260, 61, 269, 76, 2, Hex(0x10B981));
            FillRoundRect(p, P, 271, 58, 280, 76, 2, Hex(0xF59E0B));
            FillRoundRect(p, P, 282, 62, 291, 76, 2, Hex(0xFB7185));
            FillRoundRect(p, P, 296, 64, 317, 76, 3, Hex(0xE8C89E));
            // ลิ้นชักไม้ด้านล่าง
            FillRoundRect(p, P, 245, 82, 321, 102, 4, Hex(0xC48A58));
            FillPill(p, P(277, 92), P(289, 92), 2.8f * k, Hex(0xFEF3C7));
            // กาน้ำชาเซรามิก + ต้นไม้ใบอวบบนหลังตู้
            FillCircle(p, P(264, 36), 8.2f * k, Hex(0xFFFFFF));
            FillRoundRect(p, P, 256, 34, 272, 44, 4, Hex(0xFFFFFF));
            FillRoundRect(p, P, 259, 26, 269, 30, 2.5f, Hex(0x14B8A6));
            FillPill(p, P(253, 35), P(258, 38), 3.0f * k, Hex(0xFFFFFF));
            FillCircle(p, P(273, 36), 3.8f * k, Hex(0xFFFFFF));
            FillCircle(p, P(273, 36), 1.8f * k, Hex(0xF6F7EC));
            DrawCozyPlant(p, P, k, 306, 44, 1.05f, Hex(0xE07A5F), Hex(0xC96248), false, false);

            // โต๊ะครูไม้โอ๊คด้านหน้า + แสงโคมไฟ + กองสมุดพร้อมแอปเปิล + แก้วกาแฟ
            FillEllipse(p, P(130, 126), 104 * k, 5.5f * k, HexA(0x6E4726, 0.24f));
            FillRoundRect(p, P, 36, 105, 224, 132, 5, Hex(0x9C6538));
            FillRoundRect(p, P, 46, 111, 106, 126, 4, Hex(0xB57A49));
            FillRoundRect(p, P, 154, 111, 214, 126, 4, Hex(0xB57A49));
            FillPill(p, P(70, 118), P(82, 118), 2.6f * k, Hex(0xFDE68A));
            FillPill(p, P(178, 118), P(190, 118), 2.6f * k, Hex(0xFDE68A));
            FillRoundRect(p, P, 26, 92, 234, 108, 6.5f, Hex(0xCE9058));
            FillRoundRect(p, P, 30, 93.5f, 230, 98, 3f, Hex(0xE5AD77));

            // กองสมุดการบ้าน + แอปเปิลแดงอวบวางด้านบน
            FillRoundRect(p, P, 44, 85, 88, 92, 2.5f, Hex(0x3B82F6));
            FillRoundRect(p, P, 48, 78, 84, 85, 2.5f, Hex(0xFFFFFF));
            FillRoundRect(p, P, 46, 71, 82, 78, 2.5f, Hex(0x10B981));
            FillCircle(p, P(64, 65), 6.0f * k, Hex(0xEF4444));
            FillCircle(p, P(61.5f, 63), 1.8f * k, Hex(0xFCA5A5));
            FillEllipse(p, P(67.5f, 59), 3.4f * k, 1.9f * k, Hex(0x22C55E));

            // แก้วกาแฟสีเหลืองอุ่นมีไอร้อน
            DrawSteamingMug(p, P, k, 118, 78, Hex(0xFBBF24), Hex(0xFDE68A), Hex(0xFFFFFF));

            // กระบอกดินสอหลากสี + ปฏิทินตั้งโต๊ะจิ๋ว
            FillPill(p, P(147, 79), P(145, 70), 2.4f * k, Hex(0xF43F5E));
            FillPill(p, P(152, 79), P(153, 68), 2.4f * k, Hex(0x3B82F6));
            FillPill(p, P(156, 79), P(158, 71), 2.4f * k, Hex(0x10B981));
            FillRoundRect(p, P, 143, 77, 160, 92, 3.5f, Hex(0xE8C89E));
            FillRoundRect(p, P, 168, 79, 185, 92, 3, Hex(0xFFFFFF));
            FillRoundRect(p, P, 168, 79, 185, 84, 2.5f, Hex(0xF43F5E));
            FillCircle(p, P(176.5f, 88), 1.8f * k, Hex(0x0EA5E9));

            // โคมไฟตั้งโต๊ะสีเขียวมิ้นต์ส่องแสงอุ่นลงโต๊ะ
            FillPoly(p, new[] { P(194, 70), P(214, 70), P(228, 93), P(178, 93) }, HexA(0xFEF08A, 0.34f));
            FillRoundRect(p, P, 195, 87, 219, 92, 3, Hex(0x334155));
            FillPill(p, P(207, 87), P(212, 68), 3.2f * k, Hex(0x475569));
            FillCircle(p, P(204, 70), 3.6f * k, Hex(0xFEF08A));
            FillRoundRect(p, P, 192, 58, 216, 70, 6.5f, Hex(0x0D9488));
            FillPill(p, P(198, 62), P(204, 62), 2.2f * k, Hex(0x2DD4BF));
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

        // ================= Shared Cozy Decor Helpers (Duolingo Flat Solid) =================

        static void DrawFloorPlanks(Painter2D p, Func<float, float, Vector2> P, float y0, float y1, Color baseCol, Color stripeCol)
        {
            FillRect(p, P, -20, y0, 360, y1, baseCol);
            FillRect(p, P, -20, y0, 360, y0 + 2.5f, stripeCol);
            for (float py = y0 + 9f; py < y1; py += 10f)
                FillRect(p, P, -20, py, 360, py + 2.2f, stripeCol);
        }

        static void DrawPuffyCloud(Painter2D p, Func<float, float, Vector2> P, float k, float cx, float cy, float s, Color col)
        {
            FillRoundRect(p, P, cx - 18 * s, cy - 3 * s, cx + 18 * s, cy + 7 * s, 5 * s, col);
            FillCircle(p, P(cx - 10 * s, cy - 1 * s), 7.5f * s * k, col);
            FillCircle(p, P(cx, cy - 5 * s), 10.0f * s * k, col);
            FillCircle(p, P(cx + 11 * s, cy - 1 * s), 7.2f * s * k, col);
        }

        static void DrawCurtainSide(Painter2D p, Func<float, float, Vector2> P, float k,
            float edgeX, float topY, float botY, bool isLeft, Color main, Color shade, Color tie)
        {
            float dir = isLeft ? 1f : -1f;
            float tieY = Mathf.Lerp(topY, botY, 0.56f);
            float outerX = edgeX;
            float topInner = edgeX + dir * 16f;
            float waistInner = edgeX + dir * 8.5f;
            float botInner = edgeX + dir * 13.5f;

            FillPlumpPoly(p, new[]
            {
                P(outerX, topY), P(topInner, topY),
                P(waistInner, tieY), P(botInner, botY),
                P(outerX, botY)
            }, 4.0f * k, main);
            FillPlumpPoly(p, new[]
            {
                P(outerX, topY + 2), P(edgeX + dir * 7.5f, topY + 2),
                P(edgeX + dir * 4.5f, tieY), P(edgeX + dir * 6.5f, botY - 1),
                P(outerX, botY - 1)
            }, 3.0f * k, shade);
            FillPill(p, P(outerX + dir * 1f, tieY), P(waistInner + dir * 1.2f, tieY), 3.0f * k, tie);
        }

        static void DrawCozyPlant(Painter2D p, Func<float, float, Vector2> P, float k,
            float cx, float baseY, float s, Color pot, Color potShade, bool wilted, bool muted)
        {
            Color leafA = wilted ? Hex(0xC29F44) : muted ? Hex(0x7DA383) : Hex(0x22C55E);
            Color leafB = wilted ? Hex(0xA68436) : muted ? Hex(0x698E70) : Hex(0x16A34A);
            Color leafHi = wilted ? Hex(0xD9B95B) : muted ? Hex(0x94B597) : Hex(0x4ADE80);

            float droop = wilted ? 4.5f * s : 0f;
            FillCircle(p, P(cx - 5.2f * s, baseY - 15.5f * s + droop), 5.6f * s * k, leafA);
            FillCircle(p, P(cx + 5.2f * s, baseY - 16.0f * s + droop), 5.8f * s * k, leafB);
            FillCircle(p, P(cx, baseY - 21.0f * s + droop * 1.2f), 5.6f * s * k, leafHi);
            FillCircle(p, P(cx - 1.5f * s, baseY - 13.5f * s + droop * 0.5f), 4.8f * s * k, leafA);
            // กระถางทรงอวบมนมีขอบบน
            FillPlumpPoly(p, new[]
            {
                P(cx - 7.5f * s, baseY - 11.5f * s), P(cx + 7.5f * s, baseY - 11.5f * s),
                P(cx + 5.5f * s, baseY), P(cx - 5.5f * s, baseY)
            }, 2.4f * s * k, pot);
            FillRoundRect(p, P, cx - 8.5f * s, baseY - 13.5f * s, cx + 8.5f * s, baseY - 9.5f * s, 2.2f * s, potShade);
        }

        static void DrawTrailingIvy(Painter2D p, Func<float, float, Vector2> P, float k, float x, float y, Color leafA, Color leafB)
        {
            FillPill(p, P(x, y - 4), P(x + 2, y + 18), 1.6f * k, leafB);
            FillCircle(p, P(x - 2.5f, y + 2), 3.2f * k, leafA);
            FillCircle(p, P(x + 3.2f, y + 7), 3.0f * k, leafB);
            FillCircle(p, P(x - 1.2f, y + 13), 2.8f * k, leafA);
            FillCircle(p, P(x + 2.4f, y + 18), 2.4f * k, leafB);
        }

        static void DrawOpenBook(Painter2D p, Func<float, float, Vector2> P,
            float x0, float y0, float x1, float y1, Color cover, Color ribbon)
        {
            float mid = (x0 + x1) * 0.5f;
            FillRoundRect(p, P, x0 - 2, y0 + 2, x1 + 2, y1 + 1.5f, 3, cover);
            FillRoundRect(p, P, x0, y0, mid, y1, 3, Hex(0xFFFFFF));
            FillRoundRect(p, P, mid, y0, x1, y1, 3, Hex(0xF8FAFC));
            FillRect(p, P, mid - 1f, y0 + 1, mid + 1f, y1, Hex(0xCBD5E1));
            // ที่คั่นหนังสือห้อยลงนิด ๆ
            FillRoundRect(p, P, mid + 3, y0 + 1, mid + 6.2f, y1 + 3.2f, 1.5f, ribbon);
        }

        static void DrawSteamingMug(Painter2D p, Func<float, float, Vector2> P, float k,
            float x, float y, Color cup, Color cupHi, Color steam)
        {
            FillCircle(p, P(x + 14.5f, y + 7.5f), 4.0f * k, cup);
            FillCircle(p, P(x + 14.5f, y + 7.5f), 1.8f * k, HexA(0x6E4726, 0.35f));
            FillRoundRect(p, P, x, y, x + 14.5f, y + 14, 4.2f, cup);
            FillPill(p, P(x + 4, y + 4.5f), P(x + 4, y + 9.5f), 2.0f * k, cupHi);
            FillPill(p, P(x + 4.5f, y - 4), P(x + 5.5f, y - 9), 2.0f * k, HexA(0xFFFFFF, 0.85f));
            FillPill(p, P(x + 10f, y - 5.5f), P(x + 9.2f, y - 10.5f), 2.0f * k, steam);
        }

        // ================= Solid Primitives (Zero Gradients, Zero QuadraticCurveTo) =================

        static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        static Color HexA(int rgb, float a) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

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
