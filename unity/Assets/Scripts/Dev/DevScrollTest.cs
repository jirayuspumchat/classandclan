using System;
using System.Collections;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ClassAndClan.Dev
{
    /// <summary>
    /// ตรวจการเลื่อนหน้าสร้างตัวละครด้วยนิ้วและล้อเมาส์จำลอง: เปิดเกมด้วย -cc-scrolltest
    /// ส่งการปัดผ่าน Input System เหมือนผู้เล่นจริง แล้วพิมพ์ระยะที่เลื่อนได้ลง log ([CCTEST]) และปิดตัวเอง
    /// </summary>
    public class DevScrollTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cc-scrolltest") < 0) return;
            Application.runInBackground = true;
            var go = new GameObject("DevScrollTest");
            DontDestroyOnLoad(go);
            go.AddComponent<DevScrollTest>();
        }

        Touchscreen _touch;
        VisualElement _root;
        int _fails;

        static void Log(string msg) => Debug.Log("[CCTEST] " + msg);

        IEnumerator Start()
        {
            var menu = FindAnyObjectByType<MainMenuController>();
            _root = FindAnyObjectByType<UIDocument>().rootVisualElement;
            _touch = InputSystem.AddDevice<Touchscreen>();
            yield return new WaitForSecondsRealtime(0.5f);
            menu.OpenCreation();
            var cc = menu.Creation;
            yield return new WaitForSecondsRealtime(0.6f);
            var sv = cc.DevContent;

            // เลื่อนลงจนสุดด้วยนิ้ว (เริ่มจากป้ายหัวข้อ ซึ่งกดไม่ได้)
            for (int i = 0; i < 6; i++)
                yield return Drag(Mid(sv), new Vector2(0, -260));
            float bottom = sv.scrollOffset.y;
            Log($"after 6 drags up: offset {bottom:0} / max {Max(sv):0}");

            // ปัดลง (เลื่อนกลับขึ้น) โดยเริ่มบนสิ่งที่กดได้แต่ละแบบ
            foreach (var cls in new[] { "cc-family-tile", "cc-picker", "cc-level", "cc-group-title", "cc-money", "cc-tile" })
            {
                var el = LastVisible(sv, cls);
                if (el == null) { Log($"skip {cls}: none visible"); continue; }
                float before = sv.scrollOffset.y;
                yield return Drag(el.worldBound.center, new Vector2(0, 160));
                yield return new WaitForSecondsRealtime(0.4f);
                float moved = before - sv.scrollOffset.y;
                bool ok = moved > 40f;
                if (!ok) _fails++;
                Log($"{(ok ? "ok  " : "FAIL")} drag down starting on .{cls}: moved {moved:0}px");
                // กลับลงไปล่างสุดก่อนทดสอบตัวถัดไป
                sv.scrollOffset = new Vector2(0, bottom);
                yield return new WaitForSecondsRealtime(0.4f);
            }

            // ลากแถบรายได้แนวนอน: ค่าต้องเปลี่ยน และหน้าต้องไม่เลื่อน
            {
                var slider = sv.contentContainer.Q<Creation.CcLevelSlider>();
                if (slider == null) Log("skip level drag: none");
                else
                {
                    // รอให้หน้าหยุดไหลก่อน (แตะตอนหน้ากำลังไหล Unity นับเป็นการหยุดหน้า ไม่ส่งต่อให้แถบ)
                    yield return new WaitForSecondsRealtime(1.5f);
                    var b = slider.worldBound;
                    int lv0 = slider.Level;
                    float off0 = sv.scrollOffset.y;
                    yield return Drag(new Vector2(b.xMin + 14f, b.center.y), new Vector2(b.width - 28f, 0));
                    yield return new WaitForSecondsRealtime(0.3f);
                    bool ok = slider.Level == 4 && Mathf.Abs(sv.scrollOffset.y - off0) < 2f;
                    if (!ok) _fails++;
                    Log($"{(ok ? "ok  " : "FAIL")} touch drag level slider sideways: level {lv0} -> {slider.Level}, scroll moved {off0 - sv.scrollOffset.y:0}px");
                    yield return Tap(new Vector2(b.xMin + 14f, b.center.y));
                    yield return new WaitForSecondsRealtime(0.3f);
                    ok = slider.Level == 0;
                    if (!ok) _fails++;
                    Log($"{(ok ? "ok  " : "FAIL")} tap level slider at left end: level {slider.Level}");
                }
            }

            // แตะช่องสมาชิก (เพิ่มคน) แล้วปัดกลับขึ้น
            {
                sv.scrollOffset = new Vector2(0, Max(sv));
                yield return new WaitForSecondsRealtime(0.4f);
                var tile = LastVisible(sv, "cc-family-tile");
                if (tile != null)
                {
                    yield return Tap(tile.worldBound.center);
                    yield return new WaitForSecondsRealtime(0.6f);
                    var el = LastVisible(sv, "cc-group-title") ?? sv;
                    float before = sv.scrollOffset.y;
                    yield return Drag(el.worldBound.center, new Vector2(0, 160));
                    yield return new WaitForSecondsRealtime(0.4f);
                    float moved = before - sv.scrollOffset.y;
                    bool ok = moved > 40f;
                    if (!ok) _fails++;
                    Log($"{(ok ? "ok  " : "FAIL")} after tapping a family tile, drag down: moved {moved:0}px (family {cc.Data.family.Count})");
                }
            }

            // เปิดหน้าต่างอาชีพ เลือกอาชีพ แล้วปัดกลับขึ้น
            {
                var picker = LastVisible(sv, "cc-picker");
                if (picker != null)
                {
                    yield return Tap(picker.worldBound.center);
                    yield return new WaitForSecondsRealtime(0.6f);
                    var row = _root.Q(className: "cc-list-row");
                    if (row != null) yield return Tap(row.worldBound.center);
                    yield return new WaitForSecondsRealtime(0.6f);
                    bool sheetGone = _root.Q(className: "cc-sheet-root") == null;
                    var el = LastVisible(sv, "cc-group-title") ?? sv;
                    float before = sv.scrollOffset.y;
                    yield return Drag(el.worldBound.center, new Vector2(0, 160));
                    yield return new WaitForSecondsRealtime(0.4f);
                    float moved = before - sv.scrollOffset.y;
                    bool ok = moved > 40f && sheetGone;
                    if (!ok) _fails++;
                    Log($"{(ok ? "ok  " : "FAIL")} after picking a job, drag down: moved {moved:0}px, sheet closed {sheetGone}");
                }
            }

            // ลากด้วยเมาส์ (แบบที่ใช้ใน Game view ของ Editor): ต้องเลื่อนได้แม้เริ่มบนปุ่ม และปุ่มต้องไม่ถูกกด
            {
                sv.scrollOffset = new Vector2(0, Max(sv) * 0.6f);
                yield return new WaitForSecondsRealtime(0.4f);
                foreach (var cls in new[] { "cc-field-label", "cc-tile", "cc-family-tile", "cc-picker" })
                {
                    var el = LastVisible(sv, cls);
                    if (el == null) { Log($"skip mouse {cls}: none visible"); continue; }
                    string religion = cc.Data.religion;
                    int family = cc.Data.family.Count;
                    float before = sv.scrollOffset.y;
                    yield return MouseDrag(el.worldBound.center, new Vector2(0, 120));
                    yield return new WaitForSecondsRealtime(0.4f);
                    float moved = before - sv.scrollOffset.y;
                    bool untouched = religion == cc.Data.religion && family == cc.Data.family.Count && _root.Q(className: "cc-sheet-root") == null;
                    bool ok = moved > 100f && untouched;
                    if (!ok) _fails++;
                    Log($"{(ok ? "ok  " : "FAIL")} mouse drag down starting on .{cls}: moved {moved:0}px, nothing tapped {untouched}");
                    sv.scrollOffset = new Vector2(0, Max(sv) * 0.6f);
                    yield return new WaitForSecondsRealtime(0.8f);
                }
                // เมาส์ลากแถบรายได้แนวนอน
                var slider = sv.contentContainer.Q<Creation.CcLevelSlider>();
                if (slider != null)
                {
                    sv.scrollOffset = new Vector2(0, Max(sv));
                    yield return new WaitForSecondsRealtime(0.4f);
                    var b = slider.worldBound;
                    yield return MouseDrag(new Vector2(b.xMin + 14f, b.center.y), new Vector2(b.width - 28f, 0));
                    yield return new WaitForSecondsRealtime(0.3f);
                    bool ok = slider.Level == 4;
                    if (!ok) _fails++;
                    Log($"{(ok ? "ok  " : "FAIL")} mouse drag level slider sideways: level {slider.Level}");
                }
            }

            // ล้อเมาส์เลื่อนขึ้น เหนือกล่องครอบครัว
            sv.scrollOffset = new Vector2(0, bottom);
            yield return new WaitForSecondsRealtime(0.4f);
            {
                var el = LastVisible(sv, "cc-group") ?? sv;
                float before = sv.scrollOffset.y;
                for (int i = 0; i < 4; i++) yield return Wheel(el.worldBound.center, 1f);
                yield return new WaitForSecondsRealtime(0.3f);
                float moved = before - sv.scrollOffset.y;
                bool ok = moved > 20f;
                if (!ok) _fails++;
                Log($"{(ok ? "ok  " : "FAIL")} mouse wheel up over family: moved {moved:0}px");
            }

            // วงล้อวันเกิด: ปัด แตะ ล้อเมาส์ และเดือนที่วันน้อยกว่า
            {
                cc.DevShowTab(3);
                yield return new WaitForSecondsRealtime(0.4f);
                cc.Data.birthDay = 31;
                cc.Data.birthMonth = 1;
                cc.DevOpenSheet("birthday");
                yield return new WaitForSecondsRealtime(0.7f);
                var mw = _root.Q(className: "cc-wheel-month");
                var dw = _root.Q(className: "cc-wheel-day");
                // ปัดวงล้อเดือนขึ้น 1 แถว (นิ้วขึ้น 44px) → กุมภาพันธ์ วันต้องลดเหลือ 29
                yield return Drag(mw.worldBound.center, new Vector2(0, -44), 12, 0.2f);
                yield return new WaitForSecondsRealtime(0.8f);
                bool ok = cc.Data.birthMonth == 2 && cc.Data.birthDay == 29;
                if (!ok) _fails++;
                Log($"{(ok ? "ok  " : "FAIL")} wheel: swipe month up one row -> {cc.Data.birthDay}/{cc.Data.birthMonth} (expect 29/2)");
                // แตะแถวเหนือแถวกลาง 2 แถวในวงล้อวัน → 27
                var db = dw.worldBound;
                yield return Tap(new Vector2(db.center.x, db.center.y - 2 * 44f));
                yield return new WaitForSecondsRealtime(0.6f);
                ok = cc.Data.birthDay == 27;
                if (!ok) _fails++;
                Log($"{(ok ? "ok  " : "FAIL")} wheel: tap two rows above -> day {cc.Data.birthDay} (expect 27)");
                // ล้อเมาส์ขึ้น 1 ครั้งบนวงล้อวัน → 26
                yield return Wheel(db.center, 1f);
                yield return new WaitForSecondsRealtime(0.5f);
                ok = cc.Data.birthDay == 26;
                if (!ok) _fails++;
                Log($"{(ok ? "ok  " : "FAIL")} wheel: mouse wheel up -> day {cc.Data.birthDay} (expect 26)");
                // ปัดแรงๆ วงล้อเดือนลง → ไหลไปหลายแถว
                yield return Drag(mw.worldBound.center, new Vector2(0, -150), 4);
                yield return new WaitForSecondsRealtime(1.0f);
                ok = cc.Data.birthMonth >= 6;
                if (!ok) _fails++;
                Log($"{(ok ? "ok  " : "FAIL")} wheel: fast flick -> month {cc.Data.birthMonth} (expect 6 or more)");
            }

            Log(_fails == 0 ? "PASS" : $"FAIL ({_fails})");
            yield return new WaitForSecondsRealtime(0.2f);
            Application.Quit();
        }

        static float Max(ScrollView sv) => Mathf.Max(0, sv.contentContainer.layout.height - sv.contentViewport.layout.height);

        static Vector2 Mid(ScrollView sv)
        {
            var r = sv.worldBound;
            return new Vector2(r.xMin + 10f, r.center.y);
        }

        // ชิ้นล่างสุดที่ยังเห็นบนจอ
        static VisualElement LastVisible(ScrollView sv, string cls)
        {
            VisualElement found = null;
            var view = sv.contentViewport.worldBound;
            sv.contentContainer.Query(className: cls).ForEach(e =>
            {
                var b = e.worldBound;
                if (b.center.y > view.yMin + 20f && b.center.y < view.yMax - 20f) found = e;
            });
            return found;
        }

        Vector2 ToScreen(Vector2 panel)
        {
            float k = Screen.width / _root.worldBound.width;
            return new Vector2(panel.x * k, Screen.height - panel.y * k);
        }

        // ปัดด้วยนิ้ว: panel delta บวก = นิ้วเลื่อนลง
        // holdSecs: ค้างนิ้วไว้ก่อนปล่อย (ไม่มีแรงเหวี่ยง)
        IEnumerator Drag(Vector2 from, Vector2 delta, int steps = 12, float holdSecs = 0f)
        {
            var start = ToScreen(from);
            InputSystem.QueueStateEvent(_touch, new TouchState { touchId = 1, phase = TouchPhase.Began, position = start, pressure = 1f });
            yield return null;
            for (int i = 1; i <= steps; i++)
            {
                var p = ToScreen(from + delta * i / steps);
                InputSystem.QueueStateEvent(_touch, new TouchState { touchId = 1, phase = TouchPhase.Moved, position = p, pressure = 1f });
                yield return null;
            }
            if (holdSecs > 0f) yield return new WaitForSecondsRealtime(holdSecs);
            InputSystem.QueueStateEvent(_touch, new TouchState { touchId = 1, phase = TouchPhase.Ended, position = ToScreen(from + delta) });
            yield return null;
            yield return null;
        }

        IEnumerator Tap(Vector2 at)
        {
            var p = ToScreen(at);
            InputSystem.QueueStateEvent(_touch, new TouchState { touchId = 2, phase = TouchPhase.Began, position = p, pressure = 1f });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_touch, new TouchState { touchId = 2, phase = TouchPhase.Ended, position = p });
            yield return null;
            yield return null;
        }

        // ลากเมาส์: ส่งเหตุการณ์เข้า UI Toolkit ตรงๆ (เมาส์จำลองผ่าน Input System ตีกับเมาส์จริงของเครื่อง ส่งไม่ครบ)
        IEnumerator MouseDrag(Vector2 from, Vector2 delta)
        {
            const int steps = 12;
            SendMouse(EventType.MouseDown, from, Vector2.zero);
            yield return null;
            var last = from;
            for (int i = 1; i <= steps; i++)
            {
                var p = from + delta * i / steps;
                SendMouse(EventType.MouseDrag, p, p - last);
                last = p;
                yield return null;
            }
            SendMouse(EventType.MouseUp, from + delta, Vector2.zero);
            yield return null;
            yield return null;
        }

        void SendMouse(EventType type, Vector2 panelPos, Vector2 delta)
        {
            var ev = new Event { type = type, mousePosition = panelPos, delta = delta, button = 0, clickCount = 1 };
            EventBase pe = type == EventType.MouseDown ? PointerDownEvent.GetPooled(ev)
                : type == EventType.MouseDrag ? PointerMoveEvent.GetPooled(ev)
                : (EventBase)PointerUpEvent.GetPooled(ev);
            _root.panel.visualTree.SendEvent(pe);
            pe.Dispose();
        }

        IEnumerator Wheel(Vector2 at, float notchesUp)
        {
            var mouse = Mouse.current;
            if (mouse == null) yield break;
            var p = ToScreen(at);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = p, scroll = new Vector2(0, 120f * notchesUp) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = p });
            yield return null;
        }
    }
}
