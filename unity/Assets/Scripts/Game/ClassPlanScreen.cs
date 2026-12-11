using System;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// เก็บคลาสโครงไว้เพื่อความเข้ากันได้ของไฟล์โปรเจกต์ · การตั้งค่าวิชาเรียนรวมอยู่ใน StudyView (Grid 2×4) แล้ว
    /// </summary>
    public sealed class ClassPlanScreen
    {
        public VisualElement Root { get; } = Box("cp-screen");

        public ClassPlanScreen(GameState state, Action onDone)
        {
            onDone?.Invoke();
        }

        public void Build() { }
        public void PlayOpen() { }
        public void Back() { }
    }
}
