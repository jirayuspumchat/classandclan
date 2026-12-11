using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace ClassAndClan.UI
{
    /// <summary>
    /// หน้าต่างตั้งค่า (SettingsPopup.uxml): มีแถบปรับเสียงเพลงและเสียงเอฟเฟกต์ (SFX)
    /// ลากหรือแตะตรงไหนก็ได้บนแถบ เสียงเปลี่ยนทันที เปิดปิดแบบเดียวกับหน้าต่างภาษา
    /// </summary>
    public class SettingsPopup
    {
        const float OpenSeconds = 0.42f;
        const float CloseSeconds = 0.2f;
        const float SlideDistance = 260f;

        readonly VisualElement _host;
        readonly VisualElement _scrim;
        readonly VisualElement _wrap;
        readonly VolumeTrack _music;
        readonly VolumeTrack _sfx;
        IVisualElementScheduledItem _anim;

        public bool IsOpen { get; private set; }

        /// <param name="host">ตัวที่ครอบหน้าต่างทั้งหมด (Instance ของ SettingsPopup.uxml)</param>
        public SettingsPopup(VisualElement host)
        {
            _host = host;
            _scrim = host.Q("settings-scrim");
            _wrap = host.Q("settings-sheet-wrap");

            Tap(_scrim, Close);
            Tap(host.Q("settings-close"), Close);

            _music = new VolumeTrack(
                host.Q("music-slider"),
                host.Q("music-fill"),
                host.Q("music-knob"),
                host.Q<Label>("music-value"),
                () => MusicPlayer.SavedVolume,
                v => MusicPlayer.SavedVolume = v,
                previewOnRelease: false);

            _sfx = new VolumeTrack(
                host.Q("sfx-slider"),
                host.Q("sfx-fill"),
                host.Q("sfx-knob"),
                host.Q<Label>("sfx-value"),
                () => SfxPlayer.SavedVolume,
                v => SfxPlayer.SavedVolume = v,
                previewOnRelease: true);

            _host.style.display = DisplayStyle.None;
        }

        static void Tap(VisualElement el, Action action) => el.AddManipulator(new Clickable(() =>
        {
            action?.Invoke();
            SfxPlayer.PlayTapFeedback();
        }));

        // ---------- เปิด ปิด ----------

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _music.Refresh();
            _sfx.Refresh();
            _host.style.display = DisplayStyle.Flex;
            SfxPlayer.Play(SfxId.SheetOpen);

            _anim?.Pause();
            _anim = Tween.Run(_host, OpenSeconds, t => t, t =>
            {
                _scrim.style.opacity = Easing.OutCubic(t);
                _wrap.style.opacity = Easing.OutCubic(Mathf.Clamp01(t / 0.45f));
                SetSlide(1f - Easing.OutBack(t));
            });
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _music.EndDrag();
            _sfx.EndDrag();
            PlayerPrefs.Save();
            SfxPlayer.Play(SfxId.SheetClose);

            _anim?.Pause();
            _anim = Tween.Run(_host, CloseSeconds, Easing.InCubic, t =>
            {
                _scrim.style.opacity = 1f - t;
                _wrap.style.opacity = 1f - t;
                SetSlide(t * 0.6f);
            }, () => _host.style.display = DisplayStyle.None);
        }

        void SetSlide(float amount)
        {
            _wrap.style.translate = new Translate(new Length(0f), new Length(SlideDistance * amount));
        }

        // ---------- แถบเลื่อนระดับเสียง ----------

        sealed class VolumeTrack
        {
            readonly VisualElement _slider;
            readonly VisualElement _fill;
            readonly VisualElement _knob;
            readonly Label _value;
            readonly Func<float> _get;
            readonly Action<float> _set;
            readonly bool _previewOnRelease;
            int _pointerId = -1;

            public VolumeTrack(
                VisualElement slider, VisualElement fill, VisualElement knob, Label value,
                Func<float> get, Action<float> set, bool previewOnRelease)
            {
                _slider = slider;
                _fill = fill;
                _knob = knob;
                _value = value;
                _get = get;
                _set = set;
                _previewOnRelease = previewOnRelease;

                if (_slider == null) return;
                _slider.RegisterCallback<PointerDownEvent>(OnPointerDown);
                _slider.RegisterCallback<PointerMoveEvent>(OnPointerMove);
                _slider.RegisterCallback<PointerUpEvent>(OnPointerUp);
                _slider.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());
                _slider.RegisterCallback<KeyDownEvent>(OnKey);
            }

            public void Refresh() => Show(_get());

            void OnPointerDown(PointerDownEvent e)
            {
                if (_pointerId >= 0) return;
                _pointerId = e.pointerId;
                _slider.CapturePointer(e.pointerId);
                _slider.AddToClassList("dragging");
                SetFromPointer(e.localPosition.x);
                e.StopPropagation();
            }

            void OnPointerMove(PointerMoveEvent e)
            {
                if (e.pointerId != _pointerId) return;
                SetFromPointer(e.localPosition.x);
            }

            void OnPointerUp(PointerUpEvent e)
            {
                if (e.pointerId != _pointerId) return;
                SetFromPointer(e.localPosition.x);
                if (_slider.HasPointerCapture(e.pointerId)) _slider.ReleasePointer(e.pointerId);
                EndDrag();
                if (_previewOnRelease) SfxPlayer.Play(SfxId.Positive, 0.7f);
            }

            public void EndDrag()
            {
                if (_slider == null) return;
                if (_pointerId >= 0 && _slider.HasPointerCapture(_pointerId)) _slider.ReleasePointer(_pointerId);
                _pointerId = -1;
                _slider.RemoveFromClassList("dragging");
            }

            // ลูกศรซ้ายขวาปรับทีละ 5%
            void OnKey(KeyDownEvent e)
            {
                float step = e.keyCode == KeyCode.RightArrow ? 0.05f : e.keyCode == KeyCode.LeftArrow ? -0.05f : 0f;
                if (step == 0f) return;
                Set(_get() + step);
                if (_previewOnRelease) SfxPlayer.Play(SfxId.Positive, 0.7f);
                e.StopPropagation();
            }

            void SetFromPointer(float x)
            {
                float w = _slider.resolvedStyle.width;
                if (w <= 0f || float.IsNaN(w)) return;
                Set(x / w);
            }

            void Set(float v)
            {
                v = Mathf.Round(Mathf.Clamp01(v) * 100f) / 100f;
                _set(v);
                Show(v);
            }

            void Show(float v)
            {
                if (_fill == null || _knob == null || _value == null) return;
                var pct = new Length(v * 100f, LengthUnit.Percent);
                _fill.style.width = pct;
                _knob.style.left = pct;
                _value.text = Mathf.RoundToInt(v * 100f) + "%";
            }
        }
    }
}
