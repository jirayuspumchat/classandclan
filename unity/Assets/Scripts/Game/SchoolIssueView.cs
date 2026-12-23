using System;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>แถวประเด็นในโรงเรียน ใช้ร่วมกันทั้งหน้าสภาและหน้าห้อง</summary>
    public static class SchoolIssueWidgets
    {
        public static VisualElement Row(GameState s, SchoolIssueRuntime x, Action open)
        {
            var row = Box("cv-opt");
            var col = Box("cv-col");
            col.Add(Text(SchoolIssueSystem.Name(x.id), "cv-name", "bold"));
            col.Add(Text(Loc.Get("game.issue.heat." + SchoolIssueSystem.HeatTier(x.heat)), "cv-sub"));
            row.Add(col);
            row.Add(Icon(LineIconKind.ChevronRight, "ri-opt-chev"));
            Tap(row, open, SfxId.Select);
            return row;
        }
    }
}
