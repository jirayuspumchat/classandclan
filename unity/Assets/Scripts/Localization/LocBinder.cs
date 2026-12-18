using System.Collections.Generic;
using UnityEngine.UIElements;

namespace ClassAndClan.Localization
{
    /// <summary>
    /// ผูกข้อความใน UXML กับระบบภาษา: ตัวอักษรที่เขียนว่า text="@menu.start" จะถูกแทนด้วย Loc.Get("menu.start")
    /// และเขียนใหม่เองทุกครั้งที่เปลี่ยนภาษา · เรียก Bind(root) ครั้งเดียวหลังโหลดหน้าจอ
    /// </summary>
    public static class LocBinder
    {
        class Binding
        {
            public string key;
        }

        public static void Bind(VisualElement root)
        {
            var bound = new List<TextElement>();
            root.Query<TextElement>().ForEach(t =>
            {
                if (t.userData is Binding)
                {
                    bound.Add(t);
                    return;
                }
                if (string.IsNullOrEmpty(t.text) || t.text[0] != '@') return;
                t.userData = new Binding { key = t.text.Substring(1) };
                bound.Add(t);
            });

            void Apply()
            {
                foreach (var t in bound) t.text = ThaiWordWrap.Wrap(Loc.Get(((Binding)t.userData).key));
            }

            Apply();
            Loc.Changed += Apply;
            root.RegisterCallback<DetachFromPanelEvent>(_ => Loc.Changed -= Apply);
        }
    }
}
