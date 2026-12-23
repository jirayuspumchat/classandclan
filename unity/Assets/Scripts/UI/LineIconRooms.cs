using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.UI
{
    /// <summary>
    /// ไอคอนของห้องโซน 2 กับโซน 3 (docs/zone2-3-rooms.md) สไตล์ Duolingo Cozy Flat Solid เหมือนใน LineIcon.cs
    /// รูปทรงอวบมน สีทึบล้วน ไม่มีเส้นกรอบบาง วาดผ่าน Pen ให้หนึ่งไอคอนจบในไม่กี่บรรทัด
    /// </summary>
    public partial class LineIcon
    {
        /// <summary>เครื่องมือวาดบนตาราง 24x24 ใช้ตัวช่วย Fill* ชุดเดียวกับไอคอนเดิม</summary>
        readonly struct Pen
        {
            readonly Painter2D _p;
            readonly Func<float, float, Vector2> _at;
            readonly float _k;
            public Pen(Painter2D p, Func<float, float, Vector2> at, float k) { _p = p; _at = at; _k = k; }

            public void Box(float x0, float y0, float x1, float y1, float r, Color c) => FillRoundRect(_p, _at, x0, y0, x1, y1, r, c);
            public void Dot(float x, float y, float r, Color c) => FillCircle(_p, _at(x, y), r * _k, c);
            public void Oval(float x, float y, float rx, float ry, Color c) => FillEllipse(_p, _at(x, y), rx * _k, ry * _k, c);
            public void Bar(float x0, float y0, float x1, float y1, float w, Color c) => FillPill(_p, _at(x0, y0), _at(x1, y1), w * _k, c);
            public void Shape(float r, Color c, params float[] xy)
            {
                var pts = new Vector2[xy.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = _at(xy[i * 2], xy[i * 2 + 1]);
                FillPlumpPoly(_p, pts, r * _k, c);
            }
        }

        static void DrawRoomIcon(LineIconKind kind, Painter2D p, Func<float, float, Vector2> at, float k, DuoTone t)
        {
            var d = new Pen(p, at, k);
            Color main = t.Main, light = t.Light, soft = t.Soft, deep = t.Deep;
            switch (kind)
            {
                // ---------- สถานที่ ----------
                case LineIconKind.PlaceCafeteria:
                    d.Bar(8.4f, 2.6f, 8.4f, 5.2f, 1.9f, light);
                    d.Bar(12f, 1.9f, 12f, 5.2f, 1.9f, light);
                    d.Bar(15.6f, 2.6f, 15.6f, 5.2f, 1.9f, light);
                    d.Oval(12f, 10.8f, 7.6f, 3.8f, light);
                    d.Shape(3.2f, main, 2.4f, 11.6f, 21.6f, 11.6f, 18.2f, 20.4f, 5.8f, 20.4f);
                    d.Box(1.6f, 10.2f, 22.4f, 13.2f, 1.5f, deep);
                    d.Box(7.8f, 19.2f, 16.2f, 22.2f, 1.3f, deep);
                    d.Bar(8.6f, 16.4f, 15.4f, 16.4f, 1.8f, soft);
                    break;
                case LineIconKind.PlaceCoop:
                    d.Box(3.2f, 8f, 20.8f, 21.8f, 2f, main);
                    d.Box(5.6f, 13f, 11f, 18f, 1.3f, soft);
                    d.Box(13.2f, 13f, 18.2f, 21.8f, 1.3f, light);
                    d.Box(1.8f, 2.4f, 22.2f, 8f, 2f, deep);
                    d.Dot(4.8f, 8.4f, 2.7f, deep);
                    d.Dot(9.6f, 8.4f, 2.7f, light);
                    d.Dot(14.4f, 8.4f, 2.7f, deep);
                    d.Dot(19.2f, 8.4f, 2.7f, light);
                    break;
                case LineIconKind.PlaceInfirmary:
                    d.Box(7.4f, 2f, 16.6f, 8.4f, 2.6f, deep);
                    d.Box(9.6f, 4.2f, 14.4f, 8.4f, 1.3f, light);
                    d.Box(1.8f, 5.8f, 22.2f, 21.6f, 3.8f, main);
                    d.Shape(1.1f, soft, 10.2f, 8.4f, 13.8f, 8.4f, 13.8f, 11.9f, 17.3f, 11.9f, 17.3f, 15.5f, 13.8f, 15.5f,
                        13.8f, 19f, 10.2f, 19f, 10.2f, 15.5f, 6.7f, 15.5f, 6.7f, 11.9f, 10.2f, 11.9f);
                    break;
                case LineIconKind.PlaceToilets:
                    d.Box(5.6f, 1.6f, 18.4f, 11.6f, 4.2f, light);
                    d.Bar(8.9f, 7.4f, 11.9f, 4.4f, 1.8f, main);
                    d.Bar(12f, 11.4f, 12f, 14.4f, 2.6f, deep);
                    d.Shape(3f, main, 3.4f, 16f, 20.6f, 16f, 17f, 22.4f, 7f, 22.4f);
                    d.Box(1.8f, 13.6f, 22.2f, 17f, 1.7f, deep);
                    d.Bar(9f, 19.4f, 13f, 19.4f, 1.7f, soft);
                    break;
                case LineIconKind.PlaceSports:
                    d.Dot(12f, 12f, 10.2f, main);
                    d.Shape(1.2f, deep, 12f, 7.2f, 16.6f, 10.6f, 14.8f, 16f, 9.2f, 16f, 7.4f, 10.6f);
                    d.Bar(12f, 3.4f, 12f, 5f, 2.2f, soft);
                    d.Bar(19.4f, 8.6f, 18.8f, 9.4f, 2.2f, soft);
                    d.Bar(4.6f, 8.6f, 5.2f, 9.4f, 2.2f, soft);
                    d.Bar(16.8f, 18.4f, 16.4f, 17.8f, 2.2f, soft);
                    d.Bar(7.2f, 18.4f, 7.6f, 17.8f, 2.2f, soft);
                    break;
                case LineIconKind.PlaceClubZone:
                    d.Box(1.8f, 19.4f, 9.4f, 22.2f, 1.3f, light);
                    d.Bar(5.6f, 3.2f, 5.6f, 20f, 2.8f, deep);
                    d.Shape(2.2f, main, 6f, 2.4f, 22.6f, 9f, 6f, 15.8f);
                    d.Dot(11f, 9f, 2.6f, soft);
                    break;
                case LineIconKind.PlaceAuditorium:
                    d.Shape(1.2f, light, 10.4f, 5.6f, 13.6f, 5.6f, 17f, 18f, 7f, 18f);
                    d.Box(2f, 4.4f, 7.2f, 18.6f, 2f, main);
                    d.Box(16.8f, 4.4f, 22f, 18.6f, 2f, main);
                    d.Box(1.6f, 2f, 22.4f, 6.4f, 1.9f, deep);
                    d.Dot(12f, 11.2f, 2.1f, deep);
                    d.Box(9.6f, 13.6f, 14.4f, 18.8f, 2f, deep);
                    d.Box(1.4f, 17.4f, 22.6f, 22f, 1.9f, main);
                    d.Bar(5.4f, 19.8f, 11f, 19.8f, 1.7f, soft);
                    break;

                // ---------- ช่วงเวลาและกระเป๋า ----------
                case LineIconKind.SlotLunch:
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        d.Bar(12f + c * 8.4f, 12f + s * 8.4f, 12f + c * 9.6f, 12f + s * 9.6f, 2.5f, light);
                    }
                    d.Dot(12f, 12f, 5.9f, main);
                    d.Bar(9.6f, 11.4f, 11.2f, 9.8f, 1.6f, soft);
                    break;
                case LineIconKind.SlotAfter:
                    d.Bar(12f, 2.2f, 12f, 4f, 2.4f, light);
                    d.Bar(4.6f, 5.6f, 5.8f, 6.8f, 2.4f, light);
                    d.Bar(19.4f, 5.6f, 18.2f, 6.8f, 2.4f, light);
                    d.Box(5.6f, 7.4f, 18.4f, 19.6f, 6.4f, main);
                    d.Box(1.6f, 13.8f, 22.4f, 17f, 1.6f, deep);
                    d.Box(4.6f, 18.4f, 19.4f, 21.4f, 1.5f, deep);
                    break;
                case LineIconKind.ItemBag:
                    d.Box(7.6f, 1.6f, 16.4f, 8f, 3f, deep);
                    d.Box(9.8f, 3.6f, 14.2f, 8f, 1.5f, light);
                    d.Box(1.6f, 11f, 6f, 19f, 1.7f, deep);
                    d.Box(18f, 11f, 22.4f, 19f, 1.7f, deep);
                    d.Box(3.6f, 5f, 20.4f, 22f, 5f, main);
                    d.Bar(8f, 9.6f, 16f, 9.6f, 1.8f, soft);
                    d.Box(6.6f, 13f, 17.4f, 19.4f, 2f, light);
                    break;

                // ---------- โรงอาหาร ----------
                case LineIconKind.ItemFoodStall:
                    d.Bar(4.4f, 7f, 4.4f, 18f, 2f, deep);
                    d.Bar(19.6f, 7f, 19.6f, 18f, 2f, deep);
                    d.Box(8f, 11.2f, 16f, 17f, 1.6f, light);
                    d.Dot(12f, 10.8f, 1.3f, deep);
                    d.Box(2f, 15.4f, 22f, 21.8f, 2f, main);
                    d.Bar(6f, 18.6f, 12f, 18.6f, 1.7f, soft);
                    d.Box(2.2f, 2.2f, 21.8f, 7f, 1.8f, main);
                    d.Dot(4.9f, 7.2f, 2.5f, main);
                    d.Dot(9.6f, 7.2f, 2.5f, light);
                    d.Dot(14.4f, 7.2f, 2.5f, main);
                    d.Dot(19.1f, 7.2f, 2.5f, light);
                    break;
                case LineIconKind.ItemNoodle:
                    d.Bar(12.6f, 2f, 9.4f, 11f, 1.8f, light);
                    d.Bar(18.6f, 2.8f, 13.4f, 11f, 1.8f, light);
                    d.Shape(3.2f, main, 2.4f, 11.6f, 21.6f, 11.6f, 18f, 20.6f, 6f, 20.6f);
                    d.Box(1.6f, 10f, 22.4f, 13f, 1.5f, deep);
                    d.Box(8f, 19.4f, 16f, 22.2f, 1.2f, deep);
                    d.Dot(8.6f, 16.4f, 1.1f, soft);
                    d.Dot(12f, 16.4f, 1.1f, soft);
                    d.Dot(15.4f, 16.4f, 1.1f, soft);
                    break;
                case LineIconKind.ItemDrink:
                    d.Bar(12.6f, 7f, 15.6f, 2.2f, 2.1f, light);
                    d.Shape(1.8f, main, 5.4f, 8f, 18.6f, 8f, 16.8f, 22f, 7.2f, 22f);
                    d.Box(4f, 6f, 20f, 9.4f, 1.6f, deep);
                    d.Shape(1f, soft, 7.4f, 12.4f, 16.6f, 12.4f, 16f, 17.2f, 8f, 17.2f);
                    break;
                case LineIconKind.ItemFruit:
                    d.Bar(12f, 8f, 12.8f, 4f, 2f, deep);
                    d.Shape(1.6f, light, 13.4f, 5.8f, 20f, 1.8f, 19f, 7.4f);
                    d.Dot(8.4f, 13.4f, 6.2f, main);
                    d.Dot(15.6f, 13.4f, 6.2f, main);
                    d.Oval(12f, 17f, 6.4f, 5.2f, main);
                    d.Bar(5.8f, 12f, 5.8f, 14.2f, 1.8f, soft);
                    break;
                case LineIconKind.ItemIceCream:
                    d.Shape(1.6f, deep, 5.8f, 12.4f, 18.2f, 12.4f, 12.8f, 22.6f, 11.2f, 22.6f);
                    d.Dot(12f, 8.4f, 6.5f, main);
                    d.Box(4.6f, 10.6f, 19.4f, 14f, 1.7f, light);
                    d.Dot(9.8f, 6.8f, 1.1f, soft);
                    d.Dot(13.4f, 5.4f, 1.1f, soft);
                    d.Dot(14.4f, 8.8f, 1.1f, soft);
                    break;
                case LineIconKind.ItemPlate:
                    d.Oval(12f, 16f, 10.6f, 5.4f, deep);
                    d.Oval(12f, 15f, 8.4f, 3.7f, light);
                    d.Dot(12f, 10.4f, 5.4f, main);
                    d.Box(6.6f, 10f, 17.4f, 15.4f, 2.4f, main);
                    d.Bar(9.6f, 9.6f, 11.2f, 8f, 1.7f, soft);
                    d.Dot(17.8f, 13.6f, 1.6f, deep);
                    break;
                case LineIconKind.ItemDiningTable:
                    d.Oval(12f, 6f, 4f, 1.9f, light);
                    d.Bar(5.2f, 11f, 5.2f, 20.6f, 2.6f, deep);
                    d.Bar(18.8f, 11f, 18.8f, 20.6f, 2.6f, deep);
                    d.Box(7.6f, 15f, 16.4f, 18f, 1.4f, light);
                    d.Box(1.4f, 7.2f, 22.6f, 11.8f, 2f, main);
                    d.Bar(5f, 9.5f, 9f, 9.5f, 1.6f, soft);
                    break;
                case LineIconKind.ItemTray:
                    d.Box(3f, 3.8f, 21f, 7.4f, 1.6f, light);
                    d.Box(3f, 9.6f, 21f, 13.2f, 1.6f, main);
                    d.Box(3f, 15.4f, 21f, 19f, 1.6f, light);
                    d.Bar(3.4f, 3f, 3.4f, 21.2f, 2.5f, deep);
                    d.Bar(20.6f, 3f, 20.6f, 21.2f, 2.5f, deep);
                    d.Bar(8.4f, 11.4f, 13f, 11.4f, 1.6f, soft);
                    break;
                case LineIconKind.ItemWaterTap:
                    d.Box(7.2f, 4f, 10.2f, 8f, 1f, deep);
                    d.Box(4.4f, 2f, 13f, 5f, 1.4f, deep);
                    d.Box(2f, 6.8f, 15.4f, 12f, 2.2f, main);
                    d.Box(11f, 6.8f, 17.2f, 15.6f, 2.8f, main);
                    d.Bar(5.6f, 9.4f, 9f, 9.4f, 1.7f, soft);
                    d.Shape(1f, light, 14.1f, 16.4f, 16.7f, 20f, 11.5f, 20f);
                    d.Dot(14.1f, 20f, 2.5f, light);
                    break;

                // ---------- สหกรณ์ ----------
                case LineIconKind.ItemCashier:
                    d.Box(5f, 2f, 16f, 9f, 1.8f, deep);
                    d.Bar(8f, 5.5f, 12.6f, 5.5f, 1.8f, soft);
                    d.Shape(1.9f, main, 3.8f, 8.8f, 20.2f, 8.8f, 22.2f, 17f, 1.8f, 17f);
                    d.Dot(8f, 12.6f, 1.2f, soft);
                    d.Dot(12f, 12.6f, 1.2f, soft);
                    d.Dot(16f, 12.6f, 1.2f, soft);
                    d.Box(1.8f, 15.8f, 22.2f, 22f, 1.8f, deep);
                    d.Bar(10f, 18.9f, 14f, 18.9f, 1.8f, light);
                    break;
                case LineIconKind.ItemUniform:
                    d.Shape(1.7f, light, 7f, 3.6f, 1.2f, 8.8f, 4.6f, 13f, 9f, 9.8f);
                    d.Shape(1.7f, light, 17f, 3.6f, 22.8f, 8.8f, 19.4f, 13f, 15f, 9.8f);
                    d.Box(5.8f, 3f, 18.2f, 21.8f, 2.6f, main);
                    d.Shape(1f, soft, 8.8f, 3f, 15.2f, 3f, 12f, 8.4f);
                    d.Dot(12f, 11.8f, 1f, soft);
                    d.Dot(12f, 15.4f, 1f, soft);
                    d.Box(13.6f, 10.8f, 16.6f, 14f, 0.8f, deep);
                    break;
                case LineIconKind.ItemKeychain:
                    d.Dot(8f, 7.8f, 6f, deep);
                    d.Dot(8f, 7.8f, 3.2f, soft);
                    d.Bar(12f, 11.8f, 14.4f, 14.2f, 2.2f, light);
                    d.Box(11.6f, 12.4f, 22.2f, 22.2f, 3.6f, main);
                    d.Dot(15.2f, 16.6f, 1.1f, soft);
                    d.Dot(18.6f, 16.6f, 1.1f, soft);
                    d.Bar(15.8f, 19.2f, 18f, 19.2f, 1.5f, soft);
                    break;
                case LineIconKind.ItemPoster:
                    d.Box(3f, 2f, 21f, 22f, 2.6f, main);
                    d.Box(5.8f, 4.8f, 18.2f, 13.4f, 1.5f, soft);
                    d.Dot(9.4f, 8f, 1.5f, deep);
                    d.Shape(1f, deep, 6.8f, 12.4f, 11.4f, 8.8f, 13.4f, 10.8f, 15f, 9.4f, 17.2f, 12.4f);
                    d.Bar(7f, 16.4f, 17f, 16.4f, 1.9f, light);
                    d.Bar(7f, 19.2f, 12.6f, 19.2f, 1.9f, light);
                    break;
                case LineIconKind.ItemCrate:
                    d.Box(2.6f, 6.6f, 21.4f, 21.6f, 2.2f, main);
                    d.Box(1.6f, 3.4f, 22.4f, 8.8f, 1.8f, deep);
                    d.Box(9.4f, 3.4f, 14.6f, 12.8f, 1f, light);
                    d.Bar(5.8f, 17.8f, 10.2f, 17.8f, 1.8f, soft);
                    break;

                // ---------- ห้องพยาบาล ----------
                case LineIconKind.ItemHeightScale:
                    d.Dot(8f, 10.6f, 2.7f, light);
                    d.Box(4.8f, 13.4f, 11.2f, 20f, 2.4f, light);
                    d.Box(14.4f, 1.6f, 18.8f, 20f, 1.6f, main);
                    d.Bar(15.8f, 9.6f, 17.4f, 9.6f, 1.4f, soft);
                    d.Bar(15.8f, 12.8f, 17.4f, 12.8f, 1.4f, soft);
                    d.Bar(15.8f, 16f, 17.4f, 16f, 1.4f, soft);
                    d.Box(5f, 4.4f, 18.2f, 7.4f, 1.3f, deep);
                    d.Box(2.4f, 18.8f, 21.6f, 22.2f, 1.6f, deep);
                    break;
                case LineIconKind.ItemBed:
                    d.Bar(2.8f, 5.6f, 2.8f, 20.6f, 2.8f, deep);
                    d.Bar(21.2f, 13f, 21.2f, 20.6f, 2.8f, deep);
                    d.Box(4.6f, 8.2f, 11f, 13.6f, 2f, light);
                    d.Box(9f, 9.6f, 21.6f, 15.8f, 2.8f, main);
                    d.Box(2.4f, 13.4f, 21.8f, 18f, 1.6f, deep);
                    d.Bar(12.8f, 12f, 17.4f, 12f, 1.7f, soft);
                    break;
                case LineIconKind.ItemPillow:
                    d.Box(3f, 2.8f, 21f, 13.6f, 4.4f, light);
                    d.Bar(7.2f, 6.6f, 10.6f, 6.6f, 1.8f, main);
                    d.Box(1.8f, 10.6f, 22.2f, 21.6f, 3.2f, main);
                    d.Box(1.8f, 10.6f, 22.2f, 14.4f, 1.9f, deep);
                    d.Bar(6.2f, 18f, 11.4f, 18f, 1.8f, soft);
                    break;
                case LineIconKind.ItemPlaster:
                    d.Bar(6.4f, 17.6f, 17.6f, 6.4f, 8.8f, main);
                    d.Shape(1.2f, soft, 12f, 5.8f, 18.2f, 12f, 12f, 18.2f, 5.8f, 12f);
                    d.Dot(12f, 9.4f, 1.1f, deep);
                    d.Dot(9.4f, 12f, 1.1f, deep);
                    d.Dot(14.6f, 12f, 1.1f, deep);
                    d.Dot(12f, 14.6f, 1.1f, deep);
                    break;
                case LineIconKind.ItemPurifier:
                    d.Box(4.4f, 2f, 19.6f, 21f, 3.4f, main);
                    d.Box(6.4f, 19.6f, 9.6f, 22.2f, 1f, deep);
                    d.Box(14.4f, 19.6f, 17.6f, 22.2f, 1f, deep);
                    d.Bar(8f, 5.6f, 16f, 5.6f, 1.7f, soft);
                    d.Bar(8f, 8.6f, 16f, 8.6f, 1.7f, soft);
                    d.Dot(12f, 14.6f, 3.6f, light);
                    d.Dot(12f, 14.6f, 1.6f, deep);
                    break;

                // ---------- ห้องน้ำ ----------
                case LineIconKind.ItemMirror:
                    d.Bar(12f, 16f, 12f, 20f, 2.8f, deep);
                    d.Box(6.4f, 19f, 17.6f, 22.2f, 1.5f, deep);
                    d.Dot(12f, 9.6f, 8.2f, main);
                    d.Dot(12f, 9.6f, 5.8f, soft);
                    d.Bar(9.4f, 10f, 12.4f, 7f, 1.8f, light);
                    break;
                case LineIconKind.ItemToilet:
                    d.Box(7.8f, 16f, 16.2f, 22.2f, 1.8f, light);
                    d.Box(3.4f, 2f, 11f, 13f, 2f, main);
                    d.Shape(3f, main, 3.6f, 11.6f, 21f, 11.6f, 17.4f, 19f, 7.4f, 19f);
                    d.Box(3f, 9.8f, 22f, 13.4f, 1.7f, deep);
                    d.Bar(6f, 5.4f, 8.2f, 5.4f, 1.8f, soft);
                    break;
                case LineIconKind.ItemPipe:
                    d.Box(2.4f, 4.6f, 15.8f, 10.8f, 2f, main);
                    d.Box(9.6f, 4.6f, 15.8f, 20f, 3f, main);
                    d.Box(1.6f, 3f, 5.4f, 12.4f, 1.4f, deep);
                    d.Box(8f, 17.8f, 17.4f, 21.8f, 1.4f, deep);
                    d.Bar(7.6f, 7.7f, 10.4f, 7.7f, 1.7f, soft);
                    d.Shape(0.9f, light, 20.2f, 10.4f, 22.4f, 13.8f, 18f, 13.8f);
                    d.Dot(20.2f, 13.8f, 2.1f, light);
                    break;
                case LineIconKind.ItemPaperRoll:
                    d.Box(13f, 8f, 21.6f, 22f, 1.7f, light);
                    d.Bar(15.6f, 18.4f, 19f, 18.4f, 1.6f, deep);
                    d.Dot(10f, 9.8f, 8f, main);
                    d.Dot(10f, 9.8f, 3f, soft);
                    d.Dot(10f, 9.8f, 1.3f, deep);
                    break;

                // ---------- สนามกีฬา ----------
                case LineIconKind.ItemPitch:
                    d.Box(1.6f, 4.2f, 22.4f, 19.8f, 2.8f, main);
                    d.Box(1.6f, 8.6f, 5.6f, 15.4f, 1.2f, light);
                    d.Box(18.4f, 8.6f, 22.4f, 15.4f, 1.2f, light);
                    d.Bar(12f, 6f, 12f, 18f, 1.7f, soft);
                    d.Dot(12f, 12f, 3.5f, soft);
                    d.Dot(12f, 12f, 1.8f, deep);
                    break;
                case LineIconKind.ItemNet:
                    foreach (float x in new[] { 7.6f, 12f, 16.4f }) d.Bar(x, 6f, x, 19f, 1.6f, light);
                    foreach (float y in new[] { 10.4f, 15f }) d.Bar(4f, y, 20f, y, 1.6f, light);
                    d.Bar(3f, 4.6f, 3f, 20.6f, 2.8f, deep);
                    d.Bar(21f, 4.6f, 21f, 20.6f, 2.8f, deep);
                    d.Bar(3f, 4.6f, 21f, 4.6f, 2.8f, main);
                    break;
                case LineIconKind.ItemHoop:
                    d.Shape(1.4f, light, 7.2f, 14f, 16.8f, 14f, 14.8f, 22.4f, 9.2f, 22.4f);
                    d.Box(2.4f, 2f, 21.6f, 13f, 2.4f, main);
                    d.Box(8.2f, 5f, 15.8f, 10.8f, 1.2f, soft);
                    d.Bar(6.4f, 14.2f, 17.6f, 14.2f, 2.7f, deep);
                    break;
                case LineIconKind.ItemBall:
                    d.Dot(12f, 12f, 10.2f, main);
                    d.Bar(12f, 3.6f, 12f, 20.4f, 1.7f, soft);
                    d.Bar(3.6f, 12f, 20.4f, 12f, 1.7f, soft);
                    d.Bar(5.8f, 6.2f, 7.6f, 9.2f, 1.7f, soft);
                    d.Bar(5.8f, 17.8f, 7.6f, 14.8f, 1.7f, soft);
                    d.Bar(18.2f, 6.2f, 16.4f, 9.2f, 1.7f, soft);
                    d.Bar(18.2f, 17.8f, 16.4f, 14.8f, 1.7f, soft);
                    break;
                case LineIconKind.ItemRacket:
                    d.Bar(12f, 13.6f, 12f, 17f, 2.6f, light);
                    d.Bar(12f, 17.6f, 12f, 21f, 3.4f, deep);
                    d.Oval(12f, 8.2f, 7f, 6.9f, main);
                    d.Oval(12f, 8.2f, 4.7f, 4.6f, soft);
                    d.Bar(12f, 5.4f, 12f, 11f, 1.3f, light);
                    d.Bar(9.2f, 8.2f, 14.8f, 8.2f, 1.3f, light);
                    break;
                case LineIconKind.ItemDumbbell:
                    d.Bar(5f, 12f, 19f, 12f, 2.9f, light);
                    d.Box(1f, 8.4f, 4.6f, 15.6f, 1.4f, deep);
                    d.Box(19.4f, 8.4f, 23f, 15.6f, 1.4f, deep);
                    d.Box(3.8f, 5.6f, 8.4f, 18.4f, 1.9f, main);
                    d.Box(15.6f, 5.6f, 20.2f, 18.4f, 1.9f, main);
                    d.Bar(6.1f, 8.6f, 6.1f, 11f, 1.5f, soft);
                    break;
                case LineIconKind.ItemMat:
                    d.Box(5f, 13.4f, 22.4f, 19.6f, 1.7f, light);
                    d.Bar(16.4f, 14.6f, 16.4f, 18.4f, 1.9f, deep);
                    d.Dot(7.6f, 12.6f, 6.4f, main);
                    d.Dot(7.6f, 12.6f, 3.6f, soft);
                    d.Dot(7.6f, 12.6f, 1.7f, deep);
                    break;
                case LineIconKind.ItemUmbrella:
                    d.Bar(12f, 10f, 12f, 21f, 2.5f, deep);
                    d.Box(7f, 19.6f, 17f, 22.4f, 1.3f, light);
                    d.Shape(3.4f, main, 1.4f, 13f, 12f, 1.6f, 22.6f, 13f);
                    d.Shape(1.4f, soft, 9.4f, 12.4f, 12f, 4.8f, 14.6f, 12.4f);
                    break;
                case LineIconKind.ItemShower:
                    d.Bar(4.2f, 21f, 4.2f, 4f, 2.6f, deep);
                    d.Bar(4.2f, 3.8f, 13.4f, 3.8f, 2.6f, deep);
                    d.Shape(1.8f, main, 9f, 5f, 17.8f, 5f, 21.4f, 11.8f, 5.4f, 11.8f);
                    d.Bar(9f, 15f, 8.4f, 17.4f, 1.9f, light);
                    d.Bar(13.4f, 15f, 13.4f, 17.4f, 1.9f, light);
                    d.Bar(17.8f, 15f, 18.4f, 17.4f, 1.9f, light);
                    d.Bar(11f, 20f, 10.8f, 21.2f, 1.9f, light);
                    d.Bar(15.8f, 20f, 16f, 21.2f, 1.9f, light);
                    break;

                // ---------- อาคารชมรม ----------
                case LineIconKind.ItemDrum:
                    d.Bar(4.2f, 1.8f, 10.8f, 6.6f, 2f, light);
                    d.Bar(19.8f, 1.8f, 13.2f, 6.6f, 2f, light);
                    d.Box(2.4f, 7.6f, 21.6f, 21.4f, 4f, main);
                    d.Oval(12f, 9f, 9.6f, 3.6f, deep);
                    d.Oval(12f, 8.7f, 7.2f, 2.2f, soft);
                    d.Bar(6f, 15f, 8.4f, 18.6f, 1.6f, soft);
                    d.Bar(12f, 15.6f, 12f, 19f, 1.6f, soft);
                    d.Bar(18f, 15f, 15.6f, 18.6f, 1.6f, soft);
                    break;

                // ---------- หอประชุม ----------
                case LineIconKind.ItemStage:
                    d.Box(2f, 3.4f, 7.4f, 16.6f, 2f, main);
                    d.Box(16.6f, 3.4f, 22f, 16.6f, 2f, main);
                    d.Box(1.6f, 1.8f, 22.4f, 5.8f, 1.7f, deep);
                    d.Shape(1f, light, 12f, 7.4f, 13.4f, 10.2f, 16f, 10.6f, 14.1f, 12.6f, 14.6f, 15.4f, 12f, 14f, 9.4f, 15.4f, 9.9f, 12.6f, 8f, 10.6f, 10.6f, 10.2f);
                    d.Box(1.4f, 15.8f, 22.6f, 21.8f, 2f, deep);
                    d.Bar(5f, 18.8f, 10f, 18.8f, 1.8f, light);
                    break;
                case LineIconKind.ItemPodium:
                    d.Bar(12f, 7f, 15f, 3.4f, 1.9f, light);
                    d.Dot(15.4f, 3f, 2f, light);
                    d.Shape(1.6f, main, 5.8f, 10f, 18.2f, 10f, 16.8f, 21f, 7.2f, 21f);
                    d.Shape(1.5f, deep, 2.8f, 7f, 21.2f, 7f, 19.2f, 11.8f, 4.8f, 11.8f);
                    d.Box(4.6f, 19.4f, 19.4f, 22.4f, 1.4f, deep);
                    d.Dot(12f, 15.6f, 2.2f, soft);
                    break;
                case LineIconKind.ItemMixer:
                    d.Box(1.8f, 3f, 22.2f, 21f, 3f, main);
                    foreach (float x in new[] { 6.6f, 12f, 17.4f }) d.Bar(x, 6.8f, x, 17.2f, 1.7f, soft);
                    d.Box(4.6f, 8.6f, 8.6f, 11.6f, 1.2f, deep);
                    d.Box(10f, 13f, 14f, 16f, 1.2f, deep);
                    d.Box(15.4f, 7f, 19.4f, 10f, 1.2f, deep);
                    break;
                case LineIconKind.ItemTheaterSeat:
                    d.Bar(7f, 18f, 7f, 21.2f, 2.4f, deep);
                    d.Bar(17f, 18f, 17f, 21.2f, 2.4f, deep);
                    d.Box(4.8f, 1.8f, 19.2f, 15f, 3.8f, main);
                    d.Bar(8.6f, 5.6f, 12.4f, 5.6f, 1.8f, soft);
                    d.Box(4.4f, 12.2f, 19.6f, 18.4f, 2.6f, light);
                    d.Box(1.6f, 9.4f, 5.8f, 19f, 1.9f, deep);
                    d.Box(18.2f, 9.4f, 22.4f, 19f, 1.9f, deep);
                    break;
                case LineIconKind.ItemSpotlight:
                    d.Shape(1.6f, light, 5.4f, 11f, 13.2f, 13.8f, 13.6f, 22.4f, 1.4f, 22.4f);
                    d.Bar(16f, 1.8f, 12.6f, 7f, 2.4f, deep);
                    d.Shape(2.2f, main, 8.2f, 2.4f, 18.4f, 6.2f, 14.8f, 15f, 4.6f, 11.2f);
                    d.Dot(11.6f, 8.6f, 2.2f, soft);
                    break;
                case LineIconKind.ItemPhotoArch:
                    d.Box(2.4f, 3f, 21.6f, 22.2f, 9f, main);
                    d.Box(7f, 8f, 17f, 22.2f, 4.8f, soft);
                    d.Dot(4.4f, 9f, 2.5f, light);
                    d.Dot(8.6f, 4.4f, 2.5f, light);
                    d.Dot(15.4f, 4.4f, 2.5f, light);
                    d.Dot(19.6f, 9f, 2.5f, light);
                    d.Dot(12f, 3.2f, 1.8f, deep);
                    d.Dot(4.4f, 15f, 1.8f, deep);
                    d.Dot(19.6f, 15f, 1.8f, deep);
                    break;
            }
        }
    }
}
