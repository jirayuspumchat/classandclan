using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>การ์ดเหตุการณ์ตอนทำเวร (DutyEventSystem): ภาพเพื่อน เรื่อง คำพูด และทางเลือก ปิดโดยไม่เลือกไม่ได้</summary>
    public static partial class SocialModals
    {
        static (string button, SceneTone scene, ChibiEmotion face) DutyEventLook(string id)
        {
            switch (id)
            {
                case "c_terrified": return ("hot", SceneTone.Sad, ChibiEmotion.Nervous);
                case "c_enemy": return ("hot", SceneTone.Conflict, ChibiEmotion.Angry);
                case "c_hostile": return ("hot", SceneTone.Conflict, ChibiEmotion.Annoyed);
                case "c_jealous": return ("heart", SceneTone.Heart, ChibiEmotion.Annoyed);
                case "c_dating": return ("heart", SceneTone.Heart, ChibiEmotion.Happy);
                case "c_ex": return ("heart", SceneTone.Sad, ChibiEmotion.Neutral);
                case "c_crush": return ("heart", SceneTone.Heart, ChibiEmotion.Shy);
                case "c_frenemy": case "a_race": return ("mint", SceneTone.Friend, ChibiEmotion.Smug);
                case "c_best": case "a_music": return ("mint", SceneTone.Joy, ChibiEmotion.Excited);
                case "c_rift": case "c_stranger": case "x_truce": return ("mint", SceneTone.Friend, ChibiEmotion.Neutral);
                case "a_stress": return ("mint", SceneTone.Sad, ChibiEmotion.Sad);
                case "a_broke": case "x_found": case "x_sparks": return ("mint", SceneTone.Mystery, ChibiEmotion.Nervous);
                case "b_wet_outlet": case "b_torn_bag": case "b_old_lunch": case "x_ants": return ("mint", SceneTone.Friend, ChibiEmotion.Surprised);
                case "a_redo": return ("mint", SceneTone.Friend, ChibiEmotion.Thinking);
                default: return ("mint", SceneTone.Friend, ChibiEmotion.Neutral);
            }
        }

        public static void OpenDutyEventModal(VisualElement host, GameState state, Action<DutyEventOutcome> onDone)
        {
            var def = DutyEventSystem.Pending(state);
            if (host == null || def == null || host.Q("gm-duty-event") != null) return;
            Student mate = DutyEventSystem.PendingMate(state), third = DutyEventSystem.PendingThird(state);
            string n1 = mate != null ? GameText.Nick(mate) : "", n2 = third != null ? GameText.Nick(third) : "";
            string Line(string key) => Loc.Format("game.duty.ev." + def.Id + "." + key, n1, n2);
            var look = DutyEventLook(def.Id);

            var (scrim, card, body) = OpenCenterDialog(host, Line("title"), "", mate == null ? "🧹" : null, allowScrimClose: false, forceStandalone: true,
                avatarState: state, avatar: mate);
            card.name = "gm-duty-event";
            card.AddToClassList("vn-required"); // ปุ่มย้อนกลับของเครื่องปิดไม่ได้
            InteractionDialog.Mount(body.parent, state, mate, look.scene)?.Begin(look.face);
            body.Add(Text(Line("body"), "duty-ev-story", "medium"));
            if (mate != null)
            {
                var say = Box("st-quiz-box");
                say.Add(Text(Line("say"), "st-quiz-q", "medium"));
                body.Add(say);
            }

            bool done = false;
            foreach (var choice in def.Choices)
            {
                var c = choice;
                string why = DutyEventSystem.Blocker(state, c);
                var costs = new List<(LineIconKind, string)>();
                if (c.Energy > 0) costs.Add((LineIconKind.Bolt, GameText.Number(c.Energy)));
                if (c.Fund > 0) costs.Add((LineIconKind.Coin, GameText.Number(c.Fund)));
                var btn = ChoiceButton(Line("c" + c.Index), look.button, costs, c.Skill.Length > 0 ? new[] { c.Skill } : null, why != null ? Loc.Get(why) : null);
                btn.name = "duty-ev-" + c.Index;
                body.Add(btn);
                if (why != null) continue;
                Tap(btn, () =>
                {
                    if (done) return;
                    var o = DutyEventSystem.Resolve(state, c.Index);
                    if (!o.Ok) return;
                    done = true;
                    SaveQuiet(state);
                    scrim.RemoveFromHierarchy();
                    onDone?.Invoke(o);
                });
            }
        }
    }
}
