using System;
using System.Collections.Generic;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace ClassAndClan.Creation
{
    /// <summary>ชิ้นส่วนเล็ก ๆ ที่หน้าสร้างตัวละครใช้ร่วมกัน · สไตล์อยู่ใน Resources/UI/CharacterCreation.uss</summary>
    public static class Ui
    {
        public static string T(string key) => Loc.Get(key);
        public static string F(string key, params object[] args) => Loc.Format(key, args);

        /// <summary>
        /// ผูกการแตะ: ทำงานของปุ่มก่อน แล้วเล่นเสียงตอบรับ (sfx หรือเสียงคลิกถ้าไม่ระบุ)
        /// ถ้างานของปุ่มเล่นเสียงของตัวเองแล้ว เช่น เปิดแผ่นงาน จะไม่เล่นเสียงตอบรับซ้อน
        /// </summary>
        public static void Tap(VisualElement el, Action action, SfxId sfx = SfxId.None)
        {
            el.focusable = true;
            el.AddManipulator(new Clickable(() =>
            {
                action?.Invoke();
                SfxPlayer.PlayTapFeedback(sfx);
            }));
            // ปุ่มจับเมาส์ไว้ตั้งแต่กด หน้าเลยไม่เห็นการลาก ส่งต่อให้หน้าตัดสินว่าเป็นการเลื่อนหรือไม่
            el.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (el.HasPointerCapture(e.pointerId)) ScrollGestures.Forward(el, e);
            });
            // ตอนปล่อย หน้าไม่เห็นเหตุการณ์ (ปุ่มจับเมาส์อยู่) จึงต้องบอกหน้าเองว่าการลากจบแล้ว
            el.RegisterCallback<PointerUpEvent>(e => ScrollGestures.ForwardUp(el, e.pointerId));
        }

        /// <summary>
        /// จริงระหว่างที่ชิ้นนี้ (หรือแม่ของมัน) กำลังถูกถอดออกจากจอ คือช่วงที่ DetachFromPanelEvent ทำงาน
        /// ห้ามใส่ Label ใหม่ลงในหน้าตอนนั้น: Unity จะลงทะเบียนข้อความกับจอแต่ไม่ถอนชื่อออก
        /// แล้วขึ้น "get_pixelsPerPoint can only be called from the main thread" ทุกครั้งที่จัดหน้าใหม่
        /// </summary>
        public static bool IsDetaching(VisualElement el)
        {
            if (el?.panel == null) return false;
            var top = el;
            while (top.hierarchy.parent != null) top = top.hierarchy.parent;
            return top != el.panel.visualTree;
        }

        public static VisualElement Box(params string[] classes)
        {
            var v = new VisualElement();
            foreach (var c in classes) v.AddToClassList(c);
            return v;
        }

        public static Label Text(string text, params string[] classes)
        {
            var l = new Label(ThaiWordWrap.Wrap(text));
            foreach (var c in classes) l.AddToClassList(c);
            ThaiWordWrap.Attach(l);
            return l;
        }

        /// <summary>
        /// แสดงไอคอนเวกเตอร์สไตล์ Duolingo Cozy Flat Solid แทนระบบ Emoji เดิมทั้งหมด
        /// คมชัดเหมือนกันทุกแพลตฟอร์ม (Windows/macOS/Android/iOS) โดยไม่พึ่งฟอนต์ Emoji ของระบบ
        /// </summary>
        public static Label EmojiGlyph(string emoji, params string[] classes)
        {
            var lb = new Label();
            foreach (var c in classes)
                if (!string.IsNullOrEmpty(c)) lb.AddToClassList(c);
            lb.pickingMode = PickingMode.Ignore;
            if (string.IsNullOrEmpty(emoji)) return lb;
            LineIcon.AttachEmoji(lb, emoji);
            return lb;
        }

        public static LineIcon Icon(LineIconKind kind, string cls)
        {
            var i = new LineIcon { kind = kind };
            i.AddToClassList(cls);
            return i;
        }

        /// <summary>ปุ่มเลือกแบบแคปซูลเรียงในกล่องเทา ตัวที่เลือกเป็นพื้นขาวตัวหนา (#247)</summary>
        public static VisualElement Segmented(IList<(string id, string label)> options, string selected, Action<string> onPick)
        {
            var row = Box("cc-seg");
            foreach (var (id, label) in options)
            {
                var b = Box("cc-seg-item");
                b.Add(Text(label, "cc-seg-label", id == selected ? "bold" : "medium"));
                b.EnableInClassList("selected", id == selected);
                var pick = id;
                Tap(b, () => onPick(pick), SfxId.Select);
                row.Add(b);
            }
            return row;
        }

        /// <summary>ชิป เลือกได้ จางได้ (ใช้ไม่ได้)</summary>
        public static VisualElement Chip(string label, bool selected, Action onTap, bool disabled = false)
        {
            var c = Box("cc-chip");
            c.EnableInClassList("selected", selected);
            c.EnableInClassList("disabled", disabled);
            c.Add(Text(label, "cc-chip-label", selected ? "bold" : "medium"));
            if (onTap != null) Tap(c, onTap, disabled ? SfxId.None : SfxId.Select);
            return c;
        }

        /// <summary>
        /// ช่องสี่เหลี่ยมมุมโค้งในตาราง 4 คอลัมน์: ไอคอนเส้นด้านบน ชื่อด้านล่าง (ยาวได้ 2 บรรทัด)
        /// ช่องที่เลือกเป็นพื้นน้ำเงินดำ ไอคอนกับชื่อสีขาว · ใส่ในกล่อง cc-tiles
        /// </summary>
        public static VisualElement Tile(LineIconKind icon, string label, bool selected, Action onTap, string selectedHex = null)
        {
            var cell = Box("cc-tile-cell");
            var t = Box("cc-tile");
            t.EnableInClassList("selected", selected);
            var ic = Icon(icon, "cc-tile-icon");
            var lb = Text(label, "cc-tile-label", selected ? "bold" : "medium");
            t.Add(ic);
            t.Add(lb);
            // ช่องที่เลือกใช้สีประจำของตัวเลือกนั้น ตัวอักษรกับไอคอนเปลี่ยนสีให้อ่านออก
            if (selected && selectedHex != null)
            {
                t.style.backgroundColor = ChibiView.Hex(selectedHex);
                var ink = InkOn(selectedHex);
                ic.style.color = ink;
                lb.style.color = ink;
            }
            Tap(t, onTap, SfxId.Select);
            cell.Add(t);
            return cell;
        }

        /// <summary>แถวเลือกแบบลูกศร: ชื่อส่วน · ลูกศรซ้าย · ชื่อแบบ · ลูกศรขวา (#222)</summary>
        public static VisualElement ArrowRow(string name, string value, string note, Action<int> onStep)
        {
            var row = Box("cc-arrow-row");
            row.Add(Text(name, "cc-arrow-name", "medium"));
            var left = Box("cc-arrow-btn");
            left.Add(Icon(LineIconKind.ChevronLeft, "cc-arrow-icon"));
            Tap(left, () => onStep(-1));
            var mid = Box("cc-arrow-mid");
            mid.Add(Text(value, "cc-arrow-value", "bold"));
            if (!string.IsNullOrEmpty(note)) mid.Add(Text(note, "cc-warn-text"));
            var right = Box("cc-arrow-btn");
            right.Add(Icon(LineIconKind.ChevronRight, "cc-arrow-icon"));
            Tap(right, () => onStep(1));
            row.Add(left);
            row.Add(mid);
            row.Add(right);
            return row;
        }

        /// <summary>ปุ่มเปิดหน้าต่างเลือก: ค่าที่เลือกกับลูกศร</summary>
        public static VisualElement Picker(string value, Action onTap, bool placeholder = false)
        {
            var b = Box("cc-picker");
            b.Add(Text(value, "cc-picker-value", placeholder ? "placeholder" : "medium"));
            b.Add(Icon(LineIconKind.ChevronDown, "cc-picker-icon"));
            Tap(b, onTap);
            return b;
        }

        public static TextField Field(string value, string placeholder, Action<string> onChange)
        {
            var f = new TextField { value = value ?? "" };
            f.AddToClassList("cc-input");
            f.maxLength = 30;
            f.textEdition.placeholder = placeholder;
            // แตะแล้วเคอร์เซอร์ไปอยู่ท้ายข้อความเหมือนแอปมือถือ ไม่เลือกทั้งหมด (แถบเลือกบังตัวอักษร)
            f.textSelection.selectAllOnFocus = false;
            f.textSelection.selectAllOnMouseUp = false;
            f.RegisterValueChangedCallback(e => onChange(e.newValue));
            f.RegisterCallback<FocusInEvent>(_ => f.AddToClassList("focused"));
            f.RegisterCallback<FocusOutEvent>(_ => f.RemoveFromClassList("focused"));
            return f;
        }

        /// <summary>ธงสามสีแบ่งด้วยเส้นเฉียงจากซ้ายไปขวา</summary>
        public static VisualElement Flag(IList<string> hex, params string[] classes)
        {
            var f = Box("cc-flag");
            foreach (var c in classes) f.AddToClassList(c);
            f.pickingMode = PickingMode.Ignore;
            f.generateVisualContent += ctx =>
            {
                var r = f.contentRect;
                if (r.width <= 0 || r.height <= 0 || hex.Count == 0) return;
                var painter = ctx.painter2D;
                float slant = Mathf.Min(r.height * 0.7f, r.width / hex.Count * 0.5f);
                for (int i = 0; i < hex.Count; i++)
                {
                    // Keep the centre colour wide enough for the centred label.
                    float start = hex.Count == 3 ? (i == 0 ? 0f : i == 1 ? 0.14f : 0.86f) : (float)i / hex.Count;
                    float end = hex.Count == 3 ? (i == 0 ? 0.14f : i == 1 ? 0.86f : 1f) : (float)(i + 1) / hex.Count;
                    float left = r.x + r.width * start;
                    float right = r.x + r.width * end;
                    float topLeft = i == 0 ? r.x : left + slant / 2;
                    float bottomLeft = i == 0 ? r.x : left - slant / 2;
                    float topRight = i == hex.Count - 1 ? r.xMax : right + slant / 2;
                    float bottomRight = i == hex.Count - 1 ? r.xMax : right - slant / 2;
                    painter.fillColor = ChibiView.Hex(hex[i]);
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(topLeft, r.y));
                    painter.LineTo(new Vector2(topRight, r.y));
                    painter.LineTo(new Vector2(bottomRight, r.yMax));
                    painter.LineTo(new Vector2(bottomLeft, r.yMax));
                    painter.ClosePath();
                    painter.Fill();
                }
            };
            return f;
        }

        /// <summary>สีตัวอักษรที่อ่านออกบนสีนี้: พื้นสว่างใช้น้ำเงินดำ พื้นเข้มใช้ขาว</summary>
        public static Color InkOn(string hex)
        {
            var c = ChibiView.Hex(hex);
            float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            return l > 0.55f ? ChibiView.Hex("#0F172A") : Color.white;
        }

        public static VisualElement Labeled(string label, VisualElement control, string cls = null)
        {
            var col = Box("cc-field");
            if (cls != null) col.AddToClassList(cls);
            col.Add(Text(label, "cc-field-label"));
            col.Add(control);
            return col;
        }
    }

    /// <summary>ชิ้นที่ลากแนวนอนได้ (แถบเลื่อน) ScrollGestures จะส่งตำแหน่งนิ้วให้ตรงๆ เมื่อผู้เล่นลากแนวนอน</summary>
    public interface IHorizontalDrag
    {
        void DragTo(Vector2 worldPos);
    }

    /// <summary>
    /// จัดการท่าลากใน ScrollView แนวตั้งให้เหมือนแอปมือถือ:
    /// ① ลากแนวนอนบนแถบเลื่อน หน้าไม่แย่งนิ้วไป (เดิม Unity แย่งไปเลื่อนหน้า ค่าแถบเลยไม่ขยับ)
    /// ② ลากด้วยเมาส์เลื่อนหน้าได้ แม้เริ่มลากบนปุ่ม (เดิมลากบนปุ่มแล้วหน้าไม่เลื่อน ส่วนที่มีปุ่มเต็มจอจึงเลื่อนกลับไม่ได้)
    /// การปัดด้วยนิ้วแนวตั้งยังให้ ScrollView ของ Unity ทำเหมือนเดิม (มีแรงเหวี่ยง)
    /// เรียกหลังจากใส่ ScrollView ลงในหน้าแล้ว
    /// </summary>
    public static class ScrollGestures
    {
        const float Decide = 8f;

        public static void Attach(ScrollView sv)
        {
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            var host = sv.parent ?? sv;
            int id = -1;
            Vector2 start = default;
            Vector2 last = default;
            float lastTime = 0f;
            float velY = 0f;
            int axis = 0;               // 0 ยังไม่รู้ · 1 แนวนอน · 2 แนวตั้ง
            bool mouse = false;
            IHorizontalDrag drag = null;
            IVisualElementScheduledItem inertia = null;

            void StopInertia()
            {
                inertia?.Pause();
                inertia = null;
            }

            sv.RegisterCallback<DetachFromPanelEvent>(_ => StopInertia());

            host.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!sv.worldBound.Contains(e.position)) return;
                // A parent scroll host must not also drive a nested scroll view.
                var owner = e.target as VisualElement;
                while (owner != null && !(owner is ScrollView)) owner = owner.parent;
                if (owner != sv || id >= 0) return;
                StopInertia();
                id = e.pointerId;
                start = e.position;
                last = start;
                lastTime = Time.realtimeSinceStartup;
                velY = 0f;
                axis = 0;
                mouse = e.pointerType == UnityEngine.UIElements.PointerType.mouse;
                drag = null;
                for (var v = e.target as VisualElement; v != null && v != sv; v = v.parent)
                    if (v is IHorizontalDrag h)
                    {
                        drag = h;
                        break;
                    }
            }, TrickleDown.TrickleDown);

            // จบการลาก ล้างแถบเลื่อนที่จำไว้ ไม่ให้เมาส์ที่แค่ขยับผ่าน (ไม่ได้กด) ไปลากแถบเดิมต่อ
            void End(int pointerId)
            {
                if (pointerId != id) return;
                id = -1;
                drag = null;
                axis = 0;
                if (host.HasPointerCapture(pointerId)) host.ReleasePointer(pointerId);
            }

            void Move(PointerMoveEvent e)
            {
                if (e.pointerId != id) return;
                // กันพลาด: ถ้าหน้าไม่เห็นตอนปล่อยเมาส์ ให้นับว่าปล่อยแล้วเมื่อไม่มีปุ่มไหนกดอยู่
                if (mouse && e.pressedButtons == 0)
                {
                    End(e.pointerId);
                    return;
                }
                var d = (Vector2)e.position - start;
                if (axis == 0)
                {
                    if (d.magnitude < Decide)
                    {
                        // ยังไม่รู้ทิศ: กันไม่ให้หน้าเริ่มแย่งนิ้วจากแถบเลื่อน
                        if (drag != null) e.StopPropagation();
                        return;
                    }
                    axis = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? 1 : 2;
                    // ลากแนวตั้งทั้งเมาส์และจอสัมผัส: host จับ pointer ไว้เองเพื่อยกเลิก Clickable บนปุ่ม/การ์ด ไม่ให้ค้างหรือชนกับ ScrollView
                    if (axis == 2)
                    {
                        last = e.position;
                        lastTime = Time.realtimeSinceStartup;
                        velY = 0f;
                        host.CapturePointer(id);
                    }
                }
                if (axis == 1 && drag != null)
                {
                    drag.DragTo(e.position);
                    e.StopPropagation();
                }
                else if (axis == 2)
                {
                    // Apply only new movement and consume it even at an edge. An absolute
                    // offset from pointer-down accumulates overshoot, making reverse drags
                    // feel stuck; it also fights any legitimate layout/offset changes.
                    float now = Time.realtimeSinceStartup;
                    float dt = now - lastTime;
                    float dy = e.position.y - last.y;
                    last = e.position;
                    lastTime = now;
                    if (dt > 0.001f) velY = Mathf.Lerp(velY, -dy / dt, 0.45f);
                    float max = Mathf.Max(0f, sv.verticalScroller.highValue);
                    float y = Mathf.Clamp(sv.scrollOffset.y - dy, 0f, max);
                    sv.scrollOffset = new Vector2(sv.scrollOffset.x, y);
                    e.StopPropagation();
                }
            }

            void StartInertia(float initialVel)
            {
                if (Mathf.Abs(initialVel) < 80f) return;
                float v = Mathf.Clamp(initialVel, -2400f, 2400f);
                float prev = Time.realtimeSinceStartup;
                inertia = sv.schedule.Execute(() =>
                {
                    float now = Time.realtimeSinceStartup;
                    float dt = Mathf.Min(0.05f, now - prev);
                    prev = now;
                    if (dt <= 0f) return;
                    float max = Mathf.Max(0f, sv.verticalScroller.highValue);
                    float cur = sv.scrollOffset.y;
                    float next = Mathf.Clamp(cur + v * dt, 0f, max);
                    sv.scrollOffset = new Vector2(sv.scrollOffset.x, next);
                    v *= Mathf.Exp(-7.5f * dt);
                    if (Mathf.Abs(v) < 18f || Mathf.Approximately(next, cur)) StopInertia();
                }).Every(16);
            }

            void Up(PointerUpEvent e)
            {
                if (e.pointerId != id) return;
                bool hostHad = host.HasPointerCapture(e.pointerId);
                bool wasVerticalTouch = !mouse && axis == 2 && (Time.realtimeSinceStartup - lastTime) < 0.09f;
                float releaseVel = velY;
                End(e.pointerId);
                if (hostHad) e.StopPropagation();
                if (wasVerticalTouch) StartInertia(releaseVel);
            }

            // ชิ้นข้างในที่จับเมาส์ไว้ (ปุ่ม แถบเลื่อน) ส่งการลากมาทาง Forward และการปล่อยมาทาง ForwardUp
            sv.userData = new Hooks { move = Move, end = End };

            // ตอน host จับเมาส์ไว้ เหตุการณ์ส่งมาที่ host ตรงๆ จึงรับทั้งสองแบบ แต่ทำงานแบบเดียวต่อเหตุการณ์
            host.RegisterCallback<PointerMoveEvent>(e => { if (!host.HasPointerCapture(e.pointerId)) Move(e); }, TrickleDown.TrickleDown);
            host.RegisterCallback<PointerMoveEvent>(e => { if (host.HasPointerCapture(e.pointerId)) Move(e); });
            host.RegisterCallback<PointerUpEvent>(e => { if (!host.HasPointerCapture(e.pointerId)) Up(e); }, TrickleDown.TrickleDown);
            host.RegisterCallback<PointerUpEvent>(e => { if (host.HasPointerCapture(e.pointerId)) Up(e); });
            host.RegisterCallback<PointerCancelEvent>(e => End(e.pointerId), TrickleDown.TrickleDown);
            host.RegisterCallback<PointerCaptureOutEvent>(e =>
            {
                if (e.target == host) End(e.pointerId);
            });
        }

        /// <summary>รองรับการลากแนวนอนทั้งเมาส์และจอสัมผัสบน ScrollView แนวนอนที่มีปุ่มข้างใน</summary>
        public static void AttachHorizontal(ScrollView sv)
        {
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            int id = -1;
            Vector2 start = default, last = default;
            bool dragging = false;
            bool mouse = false;

            void End(int pointerId)
            {
                if (pointerId != id) return;
                id = -1;
                dragging = false;
                if (sv.HasPointerCapture(pointerId)) sv.ReleasePointer(pointerId);
            }

            void Move(PointerMoveEvent e)
            {
                if (e.pointerId != id) return;
                if (mouse && e.pressedButtons == 0)
                {
                    End(e.pointerId);
                    return;
                }
                if (!dragging)
                {
                    var d = (Vector2)e.position - start;
                    if (Mathf.Abs(d.x) < Decide) return;
                    if (Mathf.Abs(d.y) > Mathf.Abs(d.x)) { id = -1; return; }
                    dragging = true;
                    last = e.position;
                    sv.CapturePointer(id);
                }
                float dx = e.position.x - last.x;
                last = e.position;
                float max = Mathf.Max(0f, sv.horizontalScroller.highValue);
                sv.scrollOffset = new Vector2(Mathf.Clamp(sv.scrollOffset.x - dx, 0f, max), sv.scrollOffset.y);
                e.StopPropagation();
            }

            void Up(PointerUpEvent e)
            {
                if (e.pointerId != id) return;
                bool had = sv.HasPointerCapture(e.pointerId);
                End(e.pointerId);
                if (had) e.StopPropagation();
            }

            sv.userData = new Hooks { move = Move, end = End };

            sv.RegisterCallback<PointerDownEvent>(e =>
            {
                if (id >= 0) return;
                id = e.pointerId;
                start = last = e.position;
                dragging = false;
                mouse = e.pointerType == UnityEngine.UIElements.PointerType.mouse;
            }, TrickleDown.TrickleDown);
            sv.RegisterCallback<PointerMoveEvent>(e => { if (!sv.HasPointerCapture(e.pointerId)) Move(e); }, TrickleDown.TrickleDown);
            sv.RegisterCallback<PointerMoveEvent>(e => { if (sv.HasPointerCapture(e.pointerId)) Move(e); });
            sv.RegisterCallback<PointerUpEvent>(e => { if (!sv.HasPointerCapture(e.pointerId)) Up(e); }, TrickleDown.TrickleDown);
            sv.RegisterCallback<PointerUpEvent>(e => { if (sv.HasPointerCapture(e.pointerId)) Up(e); });
            sv.RegisterCallback<PointerCancelEvent>(e => End(e.pointerId), TrickleDown.TrickleDown);
            sv.RegisterCallback<PointerCaptureOutEvent>(e => { if (e.target == sv) End(e.pointerId); });
        }

        /// <summary>
        /// ชิ้นที่จับเมาส์ไว้เองส่งการลากต่อมาที่นี่ (Unity ส่งเหตุการณ์ให้ชิ้นที่จับไว้ตัวเดียว หน้าจึงไม่เห็น)
        /// ถ้าลากแนวตั้งด้วยเมาส์ หน้าจะจับเมาส์แทนและเลื่อน ปุ่มนั้นถูกยกเลิก ไม่นับเป็นการแตะ
        /// </summary>
        public static void Forward(VisualElement from, PointerMoveEvent e) => Find(from)?.move(e);

        /// <summary>ชิ้นที่จับเมาส์ไว้เองบอกหน้าว่าปล่อยแล้ว (หน้าไม่เห็น PointerUp ของชิ้นที่จับเมาส์)</summary>
        public static void ForwardUp(VisualElement from, int pointerId) => Find(from)?.end(pointerId);

        sealed class Hooks
        {
            public Action<PointerMoveEvent> move;
            public Action<int> end;
        }

        static Hooks Find(VisualElement from)
        {
            for (var v = from.parent; v != null; v = v.parent)
                if (v is ScrollView s && s.userData is Hooks h) return h;
            return null;
        }
    }

    /// <summary>แถบเลื่อนค่า 0–1: รางเทา ส่วนที่ผ่านแล้วน้ำเงินดำ ปุ่มกลมขาว · ลากหรือแตะที่รางก็ได้</summary>
    public class CcSlider : VisualElement, IHorizontalDrag
    {
        readonly VisualElement _track;
        readonly VisualElement _fill;
        readonly VisualElement _thumb;
        float _value;
        bool _drag;

        public event Action<float> Changed;

        Gradient _gradient;

        /// <summary>
        /// แถบสี (เลือกสีผมเอง): ราง 12px ไล่สีตาม g แทนรางเทาและไม่มีส่วนที่ผ่านแล้ว · เปลี่ยนสีใน g แล้วเรียกซ้ำเพื่อวาดใหม่
        /// ตำแหน่งปุ่มกับสีที่รางตรงกันเพราะรางยาวเท่าช่วงที่ปุ่มเลื่อนได้
        /// </summary>
        public void SetGradient(Gradient g)
        {
            if (_gradient == null)
            {
                AddToClassList("cc-color-slider");
                _track.generateVisualContent += DrawGradient;
            }
            _gradient = g;
            _track.MarkDirtyRepaint();
        }

        void DrawGradient(MeshGenerationContext ctx)
        {
            var r = _track.contentRect;
            if (_gradient == null || r.width <= 0f || r.height <= 0f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineWidth = r.height;
            p.strokeGradient = _gradient;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + r.height / 2f, r.center.y));
            p.LineTo(new Vector2(r.xMax - r.height / 2f, r.center.y));
            p.Stroke();
        }

        /// <summary>ตั้งค่าจากโค้ด (ไม่ส่ง Changed)</summary>
        public void SetValue(float v)
        {
            _value = Mathf.Clamp01(v);
            Layout();
        }

        public CcSlider(float value)
        {
            AddToClassList("cc-slider");
            _track = Ui.Box("cc-slider-track");
            _fill = Ui.Box("cc-slider-fill");
            _thumb = Ui.Box("cc-slider-thumb");
            _track.Add(_fill);
            Add(_track);
            Add(_thumb);
            _value = Mathf.Clamp01(value);
            RegisterCallback<GeometryChangedEvent>(_ => Layout());
            RegisterCallback<PointerDownEvent>(e =>
            {
                _drag = true;
                this.CapturePointer(e.pointerId);
                SetFromX(e.localPosition.x);
                e.StopPropagation();
            });
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_drag) return;
                ScrollGestures.Forward(this, e);
                if (_drag) SetFromX(e.localPosition.x);
            });
            RegisterCallback<PointerUpEvent>(e =>
            {
                _drag = false;
                this.ReleasePointer(e.pointerId);
                ScrollGestures.ForwardUp(this, e.pointerId);
            });
            RegisterCallback<PointerCaptureOutEvent>(_ => _drag = false);
        }

        // รับตำแหน่งจากหน้าเฉพาะตอนกำลังลากแถบนี้อยู่ ไม่อย่างนั้นค่าที่ปรับไว้จะถูกเปลี่ยนตอนเมาส์ผ่าน
        public void DragTo(Vector2 worldPos)
        {
            if (_drag) SetFromX(this.WorldToLocal(worldPos).x);
        }

        const float ThumbR = 12f;

        void SetFromX(float x)
        {
            float w = layout.width - ThumbR * 2;
            if (w <= 0) return;
            _value = Mathf.Clamp01((x - ThumbR) / w);
            Layout();
            Changed?.Invoke(_value);
        }

        void Layout()
        {
            float w = layout.width - ThumbR * 2;
            _thumb.style.left = w * _value;
            _fill.style.width = w * _value + ThumbR;
        }
    }

    /// <summary>
    /// แถบเลือกระดับแบบมีลำดับ (#222): รางเทา ส่วนที่ผ่านแล้วน้ำเงินดำ มีจุดทุกระดับ ปุ่มกลมขาว
    /// แตะที่ไหนก็ได้บนแถบเพื่อไปจุดใกล้สุด หรือลากแล้วปล่อย ปุ่มจะดูดเข้าจุดใกล้สุด
    /// ถ้าหน้าแย่งนิ้วไปเลื่อน (ปัดแนวตั้ง) จะคืนค่าเดิม ไม่เปลี่ยนค่าโดยไม่ตั้งใจ
    /// </summary>
    public class CcLevelSlider : VisualElement, IHorizontalDrag
    {
        const float R = 12f;        // รัศมีปุ่ม
        const float DragStart = 6f; // ต้องลากแนวนอนเกินเท่านี้ถึงนับว่าลาก

        readonly int _count;
        readonly bool _bipolar;
        readonly VisualElement _fill;
        readonly VisualElement _thumb;
        readonly List<VisualElement> _stops = new List<VisualElement>();
        int _level;
        int _startLevel;
        float _pos;
        int _pointer = -1;
        float _startX;
        bool _moved;
        IVisualElementScheduledItem _snap;

        /// <summary>ระดับเปลี่ยน (0 ถึง count-1) ส่งระหว่างลากด้วย · ส่ง -1 เมื่อแถบที่ยังไม่ได้ตอบกลับไปเป็นยังไม่ได้ตอบ</summary>
        public event Action<int> Changed;

        public int Level => _level;

        /// <summary>
        /// bipolar = แถบสองขั้ว ไม่เห็นด้วย–เห็นด้วย (แบบทดสอบ 16 บุคลิก): ไม่มีส่วนที่ผ่านแล้ว จุดใหญ่ขึ้นตามระยะห่างจากกลาง
        /// เน้นเฉพาะจุดที่เลือก · ส่ง level -1 = ยังไม่ได้ตอบ ยังไม่มีปุ่มกลม ต้องแตะหรือลากก่อน
        /// แถบปกติที่ได้ level ติดลบยังปัดเป็นระดับแรกเหมือนเดิม
        /// </summary>
        public CcLevelSlider(int count, int level, bool bipolar = false)
        {
            AddToClassList("cc-level");
            _count = Mathf.Max(2, count);
            _bipolar = bipolar;
            EnableInClassList("bipolar", bipolar);
            _level = level < 0 && bipolar ? -1 : Mathf.Clamp(level, 0, _count - 1);
            _pos = _level < 0 ? 0.5f : Pos(_level);

            var track = Ui.Box("cc-level-track");
            _fill = Ui.Box("cc-level-fill");
            track.Add(_fill);
            Add(track);
            for (int i = 0; i < _count; i++)
            {
                var s = Ui.Box("cc-level-stop");
                if (bipolar)
                {
                    // ระยะจากจุดกลาง 0 ถึง 2 สำหรับแถบ 5 จุด
                    int far = Mathf.RoundToInt(Mathf.Abs(i - (_count - 1) / 2f));
                    s.AddToClassList("far-" + Mathf.Min(far, 2));
                }
                s.pickingMode = PickingMode.Ignore;
                _stops.Add(s);
                Add(s);
            }
            _thumb = Ui.Box("cc-level-thumb");
            _thumb.pickingMode = PickingMode.Ignore;
            Add(_thumb);
            ShowThumb();

            RegisterCallback<GeometryChangedEvent>(_ => Layout());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        float Pos(int lv) => (float)lv / (_count - 1);
        float Usable => layout.width - R * 2f;
        float PosAt(float x) => Usable <= 0 ? _pos : Mathf.Clamp01((x - R) / Usable);
        int Nearest(float pos) => Mathf.RoundToInt(pos * (_count - 1));

        void OnDown(PointerDownEvent e)
        {
            if (_pointer >= 0) return;
            _pointer = e.pointerId;
            _startX = e.localPosition.x;
            _startLevel = _level;
            _moved = false;
            this.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointer || !this.HasPointerCapture(e.pointerId)) return;
            ScrollGestures.Forward(this, e);   // ลากแนวตั้งด้วยเมาส์ = เลื่อนหน้า (หน้าจะจับเมาส์แทน แถบคืนค่าเดิม)
            if (!this.HasPointerCapture(e.pointerId)) return;
            if (!_moved && Mathf.Abs(e.localPosition.x - _startX) < DragStart) return;
            Follow(e.localPosition.x);
        }

        public void DragTo(Vector2 worldPos)
        {
            if (_pointer < 0) return;
            Follow(this.WorldToLocal(worldPos).x);
        }

        void Follow(float x)
        {
            _moved = true;
            _snap?.Pause();
            _pos = PosAt(x);
            Layout();
            SetLevel(Nearest(_pos));
        }

        void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointer) return;
            int id = _pointer;
            _pointer = -1;
            if (this.HasPointerCapture(id)) this.ReleasePointer(id);
            ScrollGestures.ForwardUp(this, id);
            if (!_moved) SetLevel(Nearest(PosAt(e.localPosition.x)));
            SnapTo(_level);
        }

        void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (_pointer < 0) return;
            _pointer = -1;
            SetLevel(_startLevel);
            SnapTo(_level);
        }

        void SetLevel(int lv)
        {
            lv = lv < 0 ? -1 : Mathf.Min(lv, _count - 1);
            if (lv == _level) return;
            _level = lv;
            ShowThumb();
            Changed?.Invoke(_level);
        }

        void ShowThumb() => _thumb.style.display = _level < 0 ? DisplayStyle.None : DisplayStyle.Flex;

        void SnapTo(int lv)
        {
            if (lv < 0)
            {
                // คืนเป็นยังไม่ได้ตอบ: ปุ่มกลมซ่อนอยู่ วางกลับกลางแถบไว้ก่อน
                _snap?.Pause();
                _pos = 0.5f;
                Layout();
                return;
            }
            float from = _pos, to = Pos(lv);
            _snap?.Pause();
            _snap = Tween.Run(this, 0.16f, t => 1f - (1f - t) * (1f - t), t =>
            {
                _pos = Mathf.Lerp(from, to, t);
                Layout();
            });
        }

        void Layout()
        {
            float w = Usable;
            if (w <= 0) return;
            _thumb.style.left = w * _pos;
            _fill.style.width = w * _pos;
            for (int i = 0; i < _stops.Count; i++)
            {
                // จุดของแถบสองขั้วมีหลายขนาด ใช้ครึ่งความกว้างจริงของแต่ละจุด (ยังไม่จัดวางใช้ 5px ตามจุดปกติ)
                float half = _stops[i].resolvedStyle.width / 2f;
                if (float.IsNaN(half) || half <= 0f) half = 5f;
                _stops[i].style.left = R + w * Pos(i) - half;
                _stops[i].EnableInClassList("on", _bipolar ? i == _level : Pos(i) <= _pos + 0.001f);
            }
        }
    }

    /// <summary>
    /// แถวเลื่อนแนวนอนที่วางใน ScrollView แนวตั้งได้ (ตัวอย่างทรงผม) · ลากแนวนอนผ่าน ScrollGestures (IHorizontalDrag)
    /// ไม่ใช้ ScrollView ซ้อน เพราะ Unity แย่งนิ้วไปเลื่อนหน้าและลากด้วยเมาส์ไม่ได้ · ลากแล้วปล่อยไม่ถือเป็นการแตะ
    /// ใส่ชิ้นลงใน Row · ช่องของ strip ยื่นเต็มกว้างการ์ด (margin ติดลบ + padding) ชิ้นที่เลื่อนอยู่ชิดขอบการ์ดจึงถูกตัดที่ขอบการ์ด
    /// showScrollHint แสดงรางบางที่ขยับตามระยะเลื่อน เฉพาะแถวที่กว้างเกินพื้นที่
    /// </summary>
    public class CcHStrip : VisualElement, IHorizontalDrag
    {
        public readonly VisualElement Row;
        readonly VisualElement _scrollHint, _scrollThumb;
        const float HintWidth = 42f;
        float _offset;
        float _lastX;
        bool _dragged;

        /// <summary>ระยะที่เลื่อนไป (พิกเซล) เปลี่ยนเมื่อผู้เล่นลาก</summary>
        public event Action<float> OffsetChanged;

        /// <summary>ท่าลากล่าสุดเป็นการเลื่อนแถว ตัวที่กดอยู่ต้องไม่นับว่าเป็นการแตะ</summary>
        public bool Dragged => _dragged;

        /// <summary>ระยะที่เลื่อนอยู่ตอนนี้ (พิกเซล)</summary>
        public float Offset => _offset;

        public CcHStrip(float offset, bool showScrollHint = false)
        {
            AddToClassList("cc-hstrip");
            Row = Ui.Box("cc-hstrip-row");
            Add(Row);
            if (showScrollHint)
            {
                _scrollHint = Ui.Box("cc-hstrip-hint");
                _scrollThumb = Ui.Box("cc-hstrip-thumb");
                _scrollHint.pickingMode = _scrollThumb.pickingMode = PickingMode.Ignore;
                _scrollHint.Add(_scrollThumb);
                Add(_scrollHint);
            }
            _offset = Mathf.Max(0f, offset);
            RegisterCallback<GeometryChangedEvent>(_ => Apply());
            Row.RegisterCallback<GeometryChangedEvent>(_ => Apply());
            RegisterCallback<PointerDownEvent>(e =>
            {
                _lastX = this.WorldToLocal(e.position).x;
                _dragged = false;
            }, TrickleDown.TrickleDown);
        }

        float Max
        {
            get
            {
                float pad = resolvedStyle.paddingLeft + resolvedStyle.paddingRight;
                return Mathf.Max(0f, Row.layout.width + pad - layout.width);
            }
        }

        // ยังวัดขนาดไม่เสร็จ ห้ามบีบค่าเริ่มต้นให้เป็น 0
        void Apply()
        {
            if (Row.layout.width <= 0f || layout.width <= 0f) return;
            _offset = Mathf.Clamp(_offset, 0f, Max);
            Row.style.translate = new Translate(-_offset, 0f);
            if (_scrollHint != null)
            {
                bool scrollable = Max > 0.5f;
                EnableInClassList("scrollable", scrollable);
                _scrollHint.style.display = scrollable ? DisplayStyle.Flex : DisplayStyle.None;
                if (scrollable)
                {
                    float width = Mathf.Clamp(HintWidth * layout.width / (layout.width + Max), 10f, HintWidth);
                    _scrollThumb.style.width = width;
                    _scrollThumb.style.left = (HintWidth - width) * _offset / Max;
                }
            }
        }

        public void DragTo(Vector2 worldPos)
        {
            float x = this.WorldToLocal(worldPos).x;
            float d = _lastX - x;
            _lastX = x;
            _dragged = true;
            if (Mathf.Abs(d) < 0.01f) return;
            _offset = Mathf.Clamp(_offset + d, 0f, Max);
            Apply();
            OffsetChanged?.Invoke(_offset);
        }
    }

    /// <summary>
    /// ตัวเลือกสีผมเอง (#255): แถบ 3 แกน เฉดสี ความสดของสี ความสว่าง (HSV) ราง 3 แถบไล่สีให้เห็นผลก่อนลาก
    /// กับช่องกรอกรหัสสี #RRGGBB · ทั้งสองทางแก้สีเดียวกัน (พิมพ์รหัสแล้วแถบขยับตาม) · onChange ส่งรหัสสี "#RRGGBB"
    /// เก็บเฉดสีไว้เอง ไม่คำนวณใหม่จากรหัสสีทุกครั้ง เฉดสีเลยไม่กระโดดตอนความสดหรือความสว่างลงถึง 0
    /// </summary>
    public class CcColorPicker : VisualElement
    {
        float _h, _s, _v;
        readonly Action<string> _onChange;
        readonly CcSlider _sliderH, _sliderS, _sliderV;
        readonly Label _valH, _valS, _valV;
        readonly TextField _hex;
        readonly Gradient _gradH = new Gradient(), _gradS = new Gradient(), _gradV = new Gradient();

        public CcColorPicker(string hex, Action<string> onChange)
        {
            AddToClassList("cc-color-picker");
            _onChange = onChange;
            Color.RGBToHSV(ChibiView.Hex(hex), out _h, out _s, out _v);

            // เฉดสีไล่ครบวงที่ความสดและความสว่างสูงสุด (ถ้าไล่ตามสีปัจจุบัน ผมสีเข้มจะเห็นรางดำทั้งแถบ)
            var hues = new Color[7];
            for (int i = 0; i < hues.Length; i++) hues[i] = Color.HSVToRGB(i / 6f, 1f, 1f);
            SetKeys(_gradH, hues);

            _sliderH = Axis("cc.hair.hue", _gradH, _h, out _valH, x => { _h = x; Apply(true); });
            _sliderS = Axis("cc.hair.sat", _gradS, _s, out _valS, x => { _s = x; Apply(true); });
            _sliderV = Axis("cc.hair.val", _gradV, _v, out _valV, x => { _v = x; Apply(true); });

            var hexRow = Ui.Box("cc-hex-row");
            hexRow.Add(Ui.Text(Ui.T("cc.hair.hex"), "cc-slider-name", "medium"));
            _hex = Ui.Field("", "#RRGGBB", OnHexTyped);
            _hex.maxLength = 7;
            _hex.AddToClassList("cc-hex-input");
            // ออกจากช่องแล้วแสดงรหัสสีที่ใช้อยู่จริง (พิมพ์ไม่ครบหรือผิดจะกลับเป็นค่าเดิม)
            _hex.RegisterCallback<FocusOutEvent>(_ => _hex.SetValueWithoutNotify(HexText()));
            hexRow.Add(_hex);
            Add(hexRow);

            Apply(false);
        }

        CcSlider Axis(string labelKey, Gradient g, float initial, out Label val, Action<float> onChange)
        {
            var row = Ui.Box("cc-slider-row");
            var head = Ui.Box("cc-slider-head");
            head.Add(Ui.Text(Ui.T(labelKey), "cc-slider-name", "medium"));
            val = Ui.Text("", "cc-slider-value");
            head.Add(val);
            row.Add(head);
            var s = new CcSlider(initial);
            s.SetGradient(g);
            s.Changed += onChange;
            row.Add(s);
            Add(row);
            return s;
        }

        static void SetKeys(Gradient g, params Color[] colors)
        {
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], i / (float)(colors.Length - 1));
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }

        string HexText() => "#" + ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(_h, _s, _v));

        void Apply(bool notify, bool writeHex = true)
        {
            _valH.text = (Mathf.RoundToInt(_h * 360f) % 360) + "°";
            _valS.text = Mathf.RoundToInt(_s * 100f).ToString();
            _valV.text = Mathf.RoundToInt(_v * 100f).ToString();
            // ความสดไล่จากเทาไปสีเต็ม ความสว่างไล่จากดำไปสีเต็ม ที่เฉดและค่าอีกแกนตอนนี้
            SetKeys(_gradS, Color.HSVToRGB(_h, 0f, _v), Color.HSVToRGB(_h, 1f, _v));
            SetKeys(_gradV, Color.HSVToRGB(_h, _s, 0f), Color.HSVToRGB(_h, _s, 1f));
            _sliderS.SetGradient(_gradS);
            _sliderV.SetGradient(_gradV);
            if (writeHex) _hex.SetValueWithoutNotify(HexText());
            if (notify) _onChange(HexText());
        }

        // รับ #RGB หรือ #RRGGBB (จะมี # หรือไม่ก็ได้) พิมพ์ยังไม่ครบหรือผิดก็ไม่เปลี่ยนสี
        void OnHexTyped(string text)
        {
            string t = (text ?? "").Trim().TrimStart('#');
            if (t.Length == 3) t = "" + t[0] + t[0] + t[1] + t[1] + t[2] + t[2];
            if (t.Length != 6 || !ColorUtility.TryParseHtmlString("#" + t, out var c)) return;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s > 0.001f && v > 0.001f) _h = h;
            _s = s;
            _v = v;
            _sliderH.SetValue(_h);
            _sliderS.SetValue(_s);
            _sliderV.SetValue(_v);
            Apply(true, false);
        }
    }

    /// <summary>
    /// วงล้อเลือกค่าแบบ iOS: เห็น 5 แถว แถวกลางคือค่าที่เลือก แถวที่ห่างกลางค่อยๆ จาง
    /// ปัดแล้วไหลต่อตามแรงแล้วดูดเข้าแถวใกล้สุด · ล้อเมาส์ขยับทีละแถว · แตะแถวบนหรือล่างเพื่อไปที่แถวนั้น
    /// ไม่วนรอบ · วางนอก ScrollView (เช่น Sheet.Top) ไม่อย่างนั้นหน้าจะแย่งนิ้วตอนปัดแนวตั้ง
    /// </summary>
    public class CcWheel : VisualElement
    {
        public const float RowH = 44f;
        public const int Rows = 5;
        const float DragStart = 4f;

        readonly List<Label> _labels = new List<Label>();
        IList<string> _items;
        float _offset;              // ตำแหน่งต่อเนื่อง 0 = แถวแรกอยู่กลาง
        int _index;
        int _pointer = -1;
        float _startY, _startOffset, _lastY, _lastT, _vel;
        bool _moved;
        IVisualElementScheduledItem _anim;

        /// <summary>ค่าที่เลือกเปลี่ยน (ส่งตอนปล่อยนิ้วแล้วดูดเข้าแถว)</summary>
        public event Action<int> Changed;

        public int Index => _index;

        public CcWheel(IList<string> items, int index)
        {
            AddToClassList("cc-wheel");
            _index = Mathf.Clamp(index, 0, items.Count - 1);
            _offset = _index;
            SetItems(items);
            RegisterCallback<GeometryChangedEvent>(_ => Layout());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (_pointer < 0) return;
                _pointer = -1;
                SnapTo(Mathf.RoundToInt(_offset));
            });
            RegisterCallback<WheelEvent>(e =>
            {
                if (Mathf.Abs(e.delta.y) < 0.01f) return;
                SnapTo(_index + (e.delta.y > 0 ? 1 : -1));
                e.StopPropagation();
            });
        }

        /// <summary>เปลี่ยนรายการ (เช่น จำนวนวันตามเดือน) ถ้าค่าที่เลือกเกินรายการใหม่ จะเลื่อนลงมาเอง</summary>
        public void SetItems(IList<string> items)
        {
            _items = items;
            while (_labels.Count < items.Count)
            {
                var l = Ui.Text("", "cc-wheel-row", "medium");
                l.pickingMode = PickingMode.Ignore;
                _labels.Add(l);
                Add(l);
            }
            for (int i = 0; i < _labels.Count; i++)
            {
                bool on = i < items.Count;
                _labels[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (on) _labels[i].text = items[i];
            }
            if (_index > items.Count - 1) SnapTo(items.Count - 1);
            else Layout();
        }

        void OnDown(PointerDownEvent e)
        {
            if (_pointer >= 0) return;
            _pointer = e.pointerId;
            _anim?.Pause();
            _startY = _lastY = e.localPosition.y;
            _startOffset = _offset;
            _lastT = Time.realtimeSinceStartup;
            _vel = 0f;
            _moved = false;
            this.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointer || !this.HasPointerCapture(e.pointerId)) return;
            float y = e.localPosition.y;
            if (!_moved && Mathf.Abs(y - _startY) < DragStart) return;
            _moved = true;
            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Max(0.001f, now - _lastT);
            float inst = -(y - _lastY) / RowH / dt;      // แถวต่อวินาที
            _vel = Mathf.Lerp(_vel, inst, 0.6f);
            _lastY = y;
            _lastT = now;

            // เกินขอบแล้วหนืดขึ้น
            float o = _startOffset - (y - _startY) / RowH;
            float max = _items.Count - 1;
            if (o < 0) o *= 0.35f;
            else if (o > max) o = max + (o - max) * 0.35f;
            _offset = o;
            Layout();
        }

        void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointer) return;
            int id = _pointer;
            _pointer = -1;
            if (this.HasPointerCapture(id)) this.ReleasePointer(id);
            ScrollGestures.ForwardUp(this, id);
            if (!_moved)
            {
                // แตะ: แถวที่แตะห่างจากแถวกลางกี่แถว
                int rows = Mathf.RoundToInt((e.localPosition.y - layout.height * 0.5f) / RowH);
                SnapTo(_index + rows);
                return;
            }
            // ไหลต่อตามแรงปัด ถ้านิ้วหยุดก่อนปล่อยก็ไม่ไหล
            if (Time.realtimeSinceStartup - _lastT > 0.08f) _vel = 0f;
            SnapTo(Mathf.RoundToInt(_offset + _vel * 0.22f));
        }

        void SnapTo(int target)
        {
            target = Mathf.Clamp(target, 0, _items.Count - 1);
            float from = _offset;
            float dist = Mathf.Abs(target - from);
            float secs = Mathf.Clamp(0.18f + dist * 0.04f, 0.18f, 0.6f);
            _anim?.Pause();
            _anim = Tween.Run(this, secs, t => 1f - Mathf.Pow(1f - t, 3f), t =>
            {
                _offset = Mathf.Lerp(from, target, t);
                Layout();
            });
            if (target == _index) return;
            _index = target;
            Changed?.Invoke(_index);
        }

        void Layout()
        {
            if (_items == null) return;
            float h = layout.height > 0 ? layout.height : RowH * Rows;
            int center = Mathf.RoundToInt(_offset);
            for (int i = 0; i < _items.Count; i++)
            {
                var l = _labels[i];
                float d = i - _offset;
                float a = Mathf.Abs(d);
                if (a > 3.2f)
                {
                    l.style.visibility = Visibility.Hidden;
                    continue;
                }
                l.style.visibility = Visibility.Visible;
                l.style.top = h * 0.5f - RowH * 0.5f + d * RowH;
                l.style.opacity = 1f - Mathf.Clamp01(a / 2.6f) * 0.8f;
                bool c = i == center;
                l.EnableInClassList("center", c);
                l.EnableInClassList("bold", c);
                l.EnableInClassList("medium", !c);
            }
        }
    }

    /// <summary>
    /// หน้าต่างที่เด้งขึ้น (มุม 28px · พื้นหลังมืด 50%) ใช้เลือกจังหวัด อาชีพ เพศ ศาสนา ของชอบ ฯลฯ
    /// ปิดด้วยปุ่ม × พื้นหลัง หรือปุ่มตกลงด้านล่าง
    /// </summary>
    public class Sheet
    {
        public readonly VisualElement Root;
        public readonly ScrollView Body;
        public readonly VisualElement Top;
        readonly VisualElement _wrap;

        /// <summary>กล่องขาวของหน้าต่าง ใช้เติมปุ่มท้ายหน้าต่างเองเมื่อปุ่มไม่ได้ปิดหน้าต่าง (แบบทดสอบ 16 บุคลิก)</summary>
        public VisualElement Panel => _wrap;
        readonly VisualElement _scrim;
        Action _onClose;
        bool _closing;

        public Sheet(VisualElement host, string title, string okText = null, Action onClose = null, Action onConfirm = null)
        {
            _onClose = onClose;
            Root = Ui.Box("cc-sheet-root");
            _scrim = Ui.Box("cc-sheet-scrim");
            Ui.Tap(_scrim, Close, SfxId.None);
            Root.Add(_scrim);

            var area = Ui.Box("cc-sheet-area");
            area.pickingMode = PickingMode.Ignore;
            _wrap = Ui.Box("cc-sheet");
            var head = Ui.Box("cc-sheet-head");
            head.Add(Ui.Text(title, "cc-sheet-title", "bold"));
            var close = Ui.Box("cc-sheet-close");
            close.Add(Ui.Icon(LineIconKind.Close, "cc-sheet-close-icon"));
            Ui.Tap(close, Close, SfxId.None);
            head.Add(close);
            _wrap.Add(head);

            Top = Ui.Box("cc-sheet-top");
            _wrap.Add(Top);

            Body = new ScrollView(ScrollViewMode.Vertical);
            Body.AddToClassList("cc-sheet-body");
            Body.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            Body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _wrap.Add(Body);
            ScrollGestures.Attach(Body);

            if (okText != null)
            {
                var ok = Ui.Box("cc-btn-primary", "cc-sheet-ok");
                ok.Add(Ui.Text(okText, "cc-btn-primary-label", "bold"));
                Ui.Tap(ok, () =>
                {
                    if (_closing) return;
                    onConfirm?.Invoke();
                    Close();
                });
                _wrap.Add(ok);
            }

            area.Add(_wrap);
            Root.Add(area);
            host.Add(Root);
            SfxPlayer.Play(SfxId.SheetOpen);

            Tween.Run(Root, 0.36f, t => t, t =>
            {
                _scrim.style.opacity = Easing.OutCubic(t);
                _wrap.style.opacity = Easing.OutCubic(Mathf.Clamp01(t / 0.45f));
                _wrap.style.translate = new Translate(0, 220f * (1f - Easing.OutBack(t)));
            });
        }

        /// <summary>ช่องค้นหาด้านบนรายการ</summary>
        public TextField AddSearch(string placeholder, Action<string> onChange)
        {
            var f = Ui.Field("", placeholder, onChange);
            f.AddToClassList("cc-sheet-search");
            Top.Add(f);
            return f;
        }

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            SfxPlayer.Play(SfxId.SheetClose);
            Tween.Run(Root, 0.18f, Easing.InCubic, t =>
            {
                _scrim.style.opacity = 1f - t;
                _wrap.style.opacity = 1f - t;
                _wrap.style.translate = new Translate(0, 120f * t);
            }, () =>
            {
                Root.RemoveFromHierarchy();
                _onClose?.Invoke();
            });
        }

        /// <summary>แถวรายการแตะเพื่อเลือก ตัวที่เลือกเป็นพื้นน้ำเงินดำพร้อมติ๊ก</summary>
        public static VisualElement Row(string label, string sub, bool selected, Action onTap, VisualElement lead = null)
        {
            var r = Ui.Box("cc-list-row");
            r.EnableInClassList("selected", selected);
            if (lead != null) r.Add(lead);
            var col = Ui.Box("cc-list-text");
            col.Add(Ui.Text(label, "cc-list-label", "medium"));
            if (!string.IsNullOrEmpty(sub)) col.Add(Ui.Text(sub, "cc-list-sub"));
            r.Add(col);
            if (selected) r.Add(Ui.Icon(LineIconKind.Check, "cc-list-check"));
            Ui.Tap(r, onTap, SfxId.Select);
            return r;
        }

        public static Label Header(string text) => Ui.Text(text, "cc-list-header", "bold");
    }

    /// <summary>
    /// เมนูลอย (#227): การ์ดขาวโผล่ใต้ปุ่มที่กด ตัวเลือกมีชื่อและคำอธิบาย ตัวที่เลือกมีติ๊กเขียว แตะที่อื่นเพื่อปิด
    /// </summary>
    public static class FloatMenu
    {
        public static void Open(VisualElement host, VisualElement anchor, IList<(string label, string sub, bool selected, Action act)> items)
        {
            var root = Ui.Box("cc-float-root");
            Ui.Tap(root, () => { SfxPlayer.Play(SfxId.SheetClose); root.RemoveFromHierarchy(); }, SfxId.None);
            var card = Ui.Box("cc-float-card");
            float y = anchor.worldBound.yMax - host.worldBound.yMin + 6f;
            card.style.top = y;
            foreach (var (label, sub, selected, act) in items)
            {
                var row = Ui.Box("cc-float-row");
                var col = Ui.Box("cc-float-text");
                col.Add(Ui.Text(label, "cc-float-label", selected ? "bold" : "medium"));
                if (!string.IsNullOrEmpty(sub)) col.Add(Ui.Text(sub, "cc-float-sub"));
                row.Add(col);
                if (selected) row.Add(Ui.Icon(LineIconKind.Check, "cc-float-check"));
                Ui.Tap(row, () =>
                {
                    root.RemoveFromHierarchy();
                    act();
                });
                card.Add(row);
            }
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            root.Add(card);
            host.Add(root);
            SfxPlayer.Play(SfxId.SheetOpen);
            card.style.opacity = 0;
            Tween.Run(card, 0.2f, Easing.OutCubic, t =>
            {
                card.style.opacity = t;
                card.style.translate = new Translate(0, -8f * (1f - t));
            });
        }

        /// <summary>
        /// เมนูลอยแบบมีไอคอน (R17 การ์ดคน): ไอคอนเส้นขาวในวงกลมสีสด + ชื่อ + ได้อะไร
        /// โผล่ใต้ปุ่ม ถ้าที่ด้านล่างไม่พอจะเด้งขึ้นเหนือปุ่มแทน และหยุดก่อนขอบจอ 12px
        /// </summary>
        public static void OpenWithIcons(VisualElement host, VisualElement anchor,
            IList<(LineIconKind icon, string tone, string label, string sub, Action act)> items)
        {
            var root = Ui.Box("cc-float-root");
            Ui.Tap(root, () => { SfxPlayer.Play(SfxId.SheetClose); root.RemoveFromHierarchy(); }, SfxId.None);
            var card = Ui.Box("cc-float-card");
            foreach (var (icon, tone, label, sub, act) in items)
            {
                var row = Ui.Box("cc-float-row");
                var circ = Ui.Box("cc-float-circ");
                if (!string.IsNullOrEmpty(tone)) circ.AddToClassList(tone);
                circ.Add(Ui.Icon(icon, "cc-float-circ-icon"));
                row.Add(circ);
                var col = Ui.Box("cc-float-text");
                col.Add(Ui.Text(label, "cc-float-label", "medium"));
                if (!string.IsNullOrEmpty(sub)) col.Add(Ui.Text(sub, "cc-float-sub"));
                row.Add(col);
                Ui.Tap(row, () =>
                {
                    root.RemoveFromHierarchy();
                    act();
                });
                card.Add(row);
            }
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            root.Add(card);
            host.Add(root);
            SfxPlayer.Play(SfxId.SheetOpen);

            float below = anchor.worldBound.yMax - host.worldBound.yMin + 6f;
            card.style.top = below;
            card.style.opacity = 0;
            // วัดความสูงจริงหลังจัดวางแล้วค่อยตัดสินว่าจะวางใต้หรือเหนือปุ่ม
            card.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float h = card.resolvedStyle.height;
                float hostH = host.worldBound.height;
                if (below + h > hostH - 12f)
                    card.style.top = Mathf.Max(12f, anchor.worldBound.yMin - host.worldBound.yMin - h - 6f);
            });
            Tween.Run(card, 0.2f, Easing.OutCubic, t =>
            {
                card.style.opacity = t;
                card.style.translate = new Translate(0, 8f * (1f - t));
            });
        }
    }
}
