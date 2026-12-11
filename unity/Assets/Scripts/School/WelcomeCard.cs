using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.School
{
    /// <summary>
    /// การ์ดต้อนรับนักเรียนใหม่ท้ายหน้าตั้งค่าโรงเรียน (💡 รอผู้ออกแบบยืนยัน)
    /// กระดาษขาวเรียบแบบทางการ ไม่มีพื้นสีรอบๆ ตัวอักษรจัดกลาง:
    /// ยินดีต้อนรับ · ชื่อจริงนามสกุล · ชั้น · สู่ · ชื่อโรงเรียน (เด่นสุด) · คำอวยพร
    /// </summary>
    public static class WelcomeCard
    {
        public static VisualElement Build(CharacterData c, SchoolProfile profile)
        {
            SfxPlayer.Play(SfxId.Sparkle);
            var paper = Box("school-welcome-paper");
            paper.name = "school-welcome";
            paper.Add(Text(Loc.Get("school.welcome.to"), "school-welcome-to"));
            string name = c.FullName.Length > 0 ? c.FullName : (c.nickname ?? "").Trim();
            if (name.Length > 0) paper.Add(Text(name, "school-welcome-name", "bold"));
            // {0} = ชั้นแบบไทย (มัธยมศึกษาปีที่ 1) · {1} = ชั้นแบบสากล (Grade 7) ให้แต่ละภาษาเลือกใช้
            paper.Add(Text(Loc.Format("school.welcome.grade", c.grade, c.grade + 6), "school-welcome-grade"));
            paper.Add(Text(Loc.Get("school.welcome.into"), "school-welcome-into"));
            paper.Add(Text(profile.Name, "school-welcome-school", "bold"));
            paper.Add(Text(Loc.Get("school.welcome.wish"), "school-welcome-wish"));

            // ปรากฏ: กระดาษเลื่อนขึ้นเบาๆ พร้อมค่อยๆ ชัด
            Tween.Run(paper, 0.5f, t => 1 - Mathf.Pow(1 - t, 3), t =>
            {
                paper.style.opacity = t;
                paper.style.translate = new Translate(0, 14 * (1 - t));
            });
            return paper;
        }
    }
}
