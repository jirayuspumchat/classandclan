using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace ClassAndClan.UI
{
    /// <summary>
    /// หน้าต่างเลือกภาษา (LanguagePopup.uxml): แตะแถวแล้วเปลี่ยนภาษาทันที ไม่ต้องกดยืนยัน
    /// ค้นได้ทั้งชื่อภาษาตัวเอง ชื่อภาษาอังกฤษ และชื่อที่แปลในทุกภาษา
    /// </summary>
    public class LanguagePopup
    {
        public const string TranslateUrl = "https://www.facebook.com/jeffdesu51";

        // เปิด: หน้าต่างสไลด์ขึ้นจากด้านล่างแล้วเด้งเข้าที่เล็กน้อย พื้นหลังค่อย ๆ มืด · ปิด: เร็วกว่าเปิด
        const float OpenSeconds = 0.42f;
        const float CloseSeconds = 0.2f;
        const float SlideDistance = 260f;

        class Row
        {
            public LanguageInfo lang;
            public VisualElement element;
            public Label translated;
            public string[] searchNames;
        }

        readonly VisualElement _host;
        readonly VisualElement _area;
        readonly VisualElement _scrim;
        readonly VisualElement _wrap;
        readonly ScrollView _list;
        readonly Label _empty;
        readonly Label _link;
        readonly TextField _search;
        readonly VisualElement _clear;
        readonly List<Row> _rows = new List<Row>();
        IVisualElementScheduledItem _anim;

        public bool IsOpen { get; private set; }

        /// <param name="host">ตัวที่ครอบหน้าต่างทั้งหมด (Instance ของ LanguagePopup.uxml)</param>
        public LanguagePopup(VisualElement host)
        {
            _host = host;
            _area = host.Q("lang-area");
            _scrim = host.Q("lang-scrim");
            _wrap = host.Q("lang-sheet-wrap");
            _list = host.Q<ScrollView>("lang-list");
            _empty = host.Q<Label>("lang-empty");
            _link = host.Q<Label>("lang-link");
            _search = host.Q<TextField>("lang-search");
            _clear = host.Q("lang-clear");

            _list.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            Tap(_scrim, Close);
            Tap(host.Q("lang-close"), Close);
            Tap(_link, () => Application.OpenURL(TranslateUrl));
            Tap(_clear, () =>
            {
                _search.value = "";
                _search.Focus();
            });

            _search.RegisterValueChangedCallback(_ => ApplyFilter());
            _search.RegisterCallback<FocusInEvent>(_ => _search.AddToClassList("focused"));
            _search.RegisterCallback<FocusOutEvent>(_ => _search.RemoveFromClassList("focused"));

            BuildRows();
            ApplyLanguage();
            Loc.Changed += ApplyLanguage;
            host.RegisterCallback<DetachFromPanelEvent>(_ => Loc.Changed -= ApplyLanguage);

            _host.style.display = DisplayStyle.None;
        }

        static void Tap(VisualElement el, Action action) => el.AddManipulator(new Clickable(() =>
        {
            action?.Invoke();
            SfxPlayer.PlayTapFeedback();
        }));

        // ---------- เปิด ปิด ----------

        public void Open(string search = null)
        {
            if (IsOpen) return;
            IsOpen = true;
            _search.SetValueWithoutNotify(search ?? "");
            ApplyFilter();
            _list.scrollOffset = Vector2.zero;
            _host.style.display = DisplayStyle.Flex;
            SfxPlayer.Play(SfxId.SheetOpen);

            _anim?.Pause();
            _anim = Tween.Run(_host, OpenSeconds, t => t, t =>
            {
                float fade = Easing.OutCubic(Mathf.Clamp01(t / 0.45f));
                _scrim.style.opacity = Easing.OutCubic(t);
                _wrap.style.opacity = fade;
                SetSlide(1f - Easing.OutBack(t));
            });
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _search.Blur();
            SfxPlayer.Play(SfxId.SheetClose);

            _anim?.Pause();
            _anim = Tween.Run(_host, CloseSeconds, Easing.InCubic, t =>
            {
                _scrim.style.opacity = 1f - t;
                _wrap.style.opacity = 1f - t;
                SetSlide(t * 0.6f);
            }, () => _host.style.display = DisplayStyle.None);
        }

        // เลื่อนแทนการย่อขยาย: ย่อขยายก้อนที่มีรายการเลื่อนอยู่ข้างในแล้ว Unity เตือน Assertion failed
        void SetSlide(float amount)
        {
            _wrap.style.translate = new Translate(new Length(0f), new Length(SlideDistance * amount));
        }

        /// <summary>ดันหน้าต่างขึ้นเหนือแป้นพิมพ์บนมือถือ (หน่วยของ panel)</summary>
        public void SetKeyboardInset(float panelUnits)
        {
            _area.style.paddingBottom = 24f + Mathf.Max(0f, panelUnits);
        }

        // ---------- แถวภาษา ----------

        void BuildRows()
        {
            _list.Clear();
            _rows.Clear();

            foreach (var lang in Loc.Languages)
            {
                var row = new VisualElement();
                row.AddToClassList("lp-row");
                row.focusable = true;

                // ธงวงกลมเป็นภาพใน Resources/Flags (ไม่ตัดขอบตอนแสดงผล เพราะซ้อนในรายการเลื่อนแล้ว Unity เตือน)
                var flag = new VisualElement();
                flag.AddToClassList("lp-flag");
                var tex = Resources.Load<Texture2D>("Flags/" + lang.flag);
                if (tex != null) flag.style.backgroundImage = new StyleBackground(tex);
                row.Add(flag);

                var names = new VisualElement();
                names.AddToClassList("lp-names");
                var native = new Label(ThaiWordWrap.Wrap(lang.native));
                native.AddToClassList("lp-native");
                native.AddToClassList("bold");
                var translated = new Label();
                translated.AddToClassList("lp-translated");
                ThaiWordWrap.Attach(translated);
                names.Add(native);
                names.Add(translated);
                row.Add(names);

                var check = new LineIcon { kind = LineIconKind.Check };
                check.AddToClassList("lp-check");
                row.Add(check);

                var code = lang.code;
                Tap(row, () => { Loc.SetLanguage(code); SfxPlayer.Play(SfxId.Select); });

                _list.Add(row);
                _rows.Add(new Row
                {
                    lang = lang,
                    element = row,
                    translated = translated,
                    searchNames = SearchNames(lang),
                });
            }
        }

        // ชื่อที่ใช้ค้น: ชื่อตัวเอง ชื่ออังกฤษ รหัส และชื่อที่แปลไว้ในทุกภาษา
        static string[] SearchNames(LanguageInfo lang)
        {
            var names = new List<string> { lang.native, lang.english, lang.code };
            foreach (var other in Loc.Languages)
                if (Loc.TryGetIn(other.code, "lang." + lang.code, out var n)) names.Add(n);
            return names.Where(n => !string.IsNullOrEmpty(n)).Select(n => n.ToLowerInvariant()).Distinct().ToArray();
        }

        void ApplyLanguage()
        {
            _link.text = "<u>" + ThaiWordWrap.Wrap(Loc.Get("lang.note.link")) + "</u>";
            _search.textEdition.placeholder = Loc.Get("lang.search.placeholder");

            foreach (var r in _rows)
            {
                string sub = Loc.TranslatedName(r.lang);
                r.translated.text = sub;
                r.translated.style.display = string.IsNullOrEmpty(sub) ? DisplayStyle.None : DisplayStyle.Flex;
                r.element.EnableInClassList("selected", r.lang.code == Loc.Current);
            }
        }

        void ApplyFilter()
        {
            string q = (_search.value ?? "").Trim().ToLowerInvariant();
            _clear.EnableInClassList("show", _search.value.Length > 0);

            int visible = 0;
            foreach (var r in _rows)
            {
                bool match = q.Length == 0 || r.searchNames.Any(n => n.Contains(q));
                r.element.EnableInClassList("hidden", !match);
                if (match) visible++;
            }
            _empty.EnableInClassList("show", visible == 0);
        }
    }
}
