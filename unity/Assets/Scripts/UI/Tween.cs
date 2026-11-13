using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.UI
{
    /// <summary>
    /// แอนิเมชันง่าย ๆ บนตัวจับเวลาของ VisualElement ใช้แทน experimental.animation
    /// (ตัวนั้นคืนอ็อบเจกต์กลับเข้าคลังเมื่อจบ แล้วถ้าไปสั่ง Stop ทีหลังจะ error "Animation object has been recycled")
    /// หยุดกลางทางด้วย handle.Pause()
    /// </summary>
    public static class Tween
    {
        public static IVisualElementScheduledItem Run(VisualElement owner, float seconds, Func<float, float> ease,
            Action<float> apply, Action done = null)
        {
            float start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem item = null;
            apply(ease(0f));
            item = owner.schedule.Execute(() =>
            {
                float t = seconds <= 0f ? 1f : Mathf.Clamp01((Time.realtimeSinceStartup - start) / seconds);
                apply(ease(t));
                if (t < 1f) return;
                item.Pause();
                done?.Invoke();
            }).Every(0);
            return item;
        }
    }
}
