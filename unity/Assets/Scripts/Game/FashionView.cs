using System;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.School;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    static class FashionView
    {
        public static void Open(VisualElement host, GameState state, Action<string> apply)
        {
            var sheet = new Sheet(host, T("game.fashion.title"));
            var body = sheet.Body;
            var trends = state.fashion?.trends;
            int week = state.fashion?.lastWeek ?? 0;
            if (trends == null || trends.Count == 0) trends = FashionSystem.Survey(state, null);
            body.Add(Text(week > 0 ? F("game.fashion.report", week) : T("game.fashion.start"), "cc-group-title", "bold"));
            foreach (var trend in trends.Take(5))
            {
                var row = Box("fashion-row");
                row.Add(Text(T(FashionTrend.Key(trend.slot, trend.item)), "fashion-item", "medium"));
                row.Add(Text(F("game.fashion.count", GameText.Number(trend.count)), "fashion-count", "bold"));
                if (trend.change != 0)
                    row.Add(Text(trend.change.ToString("+0;-0"), "fashion-delta", trend.change > 0 ? "up" : "down", "bold"));
                body.Add(row);
            }
            body.Add(Text(T("game.fashion.hint"), "fashion-note"));
            var policy = Box("cc-group");
            body.Add(policy);
            string active = FashionSystem.Policy(state);
            var options = SchoolSettingsCatalog.Find("dress").Options;
            int selected = Array.FindIndex(options, x => x.Id == active);
            void DrawPolicy()
            {
                string code = options[selected].Id;
                policy.Clear();
                policy.Add(Text(F("game.fashion.active", T("school.option.dress." + active)), "cc-group-title", "bold"));
                policy.Add(ArrowRow(T("school.point.dress"), T("school.option.dress." + code), null, step =>
                {
                    selected = (selected + step + options.Length) % options.Length;
                    DrawPolicy();
                }));
                policy.Add(Text(T("school.effect.dress." + code + ".good") + " " +
                    T("school.effect.dress." + code + ".bad"), "fashion-note"));
                if (code == active || !FashionSystem.CanSetPolicyDirectly(state)) return;
                var confirm = Box("cc-btn-primary");
                confirm.Add(Text(T("game.fashion.apply"), "cc-btn-primary-label", "bold"));
                Tap(confirm, () => apply(code));
                policy.Add(confirm);
            }
            DrawPolicy();
        }
    }
}
