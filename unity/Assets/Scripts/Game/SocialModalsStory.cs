using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>การ์ดเรื่องประจำวันจากไฟล์ข้อมูล (DailyStorySystem): หน้าตาเดียวกับการ์ดเหตุการณ์หลังข้ามเทิร์น รองรับเรื่องของครู</summary>
    public static partial class SocialModals
    {
        static void OpenStoryModal(VisualElement host, GameState state, PendingSocialEvent ev, StoryDef def, Action onDone)
        {
            var students = state.world.students;
            var who = def.HasStudent && ev.primaryStudentId >= 0 && ev.primaryStudentId < students.Count ? students[ev.primaryStudentId] : null;
            var teacher = def.HasTeacher ? DailyStorySystem.TeacherOf(state, ev.teacherId) : null;
            if (who == null && teacher == null) { ev.active = false; onDone?.Invoke(); return; }
            string name = who != null ? GameText.Nick(who) : GameText.TeacherName(teacher);
            string Line(string part) => Loc.Format(def.Key(part), name);

            var (scrim, _, body) = OpenCenterDialog(host, Line("title"), "", def.Emoji, allowScrimClose: false);
            Enum.TryParse(def.Scene, out SceneTone scene);
            Enum.TryParse(def.Face, out ChibiEmotion face);
            // เจ้าของเรื่องที่ยังไม่เปิดตัวไม่ขึ้นภาพ
            if (def.Cast != "hidden") InteractionDialog.Mount(body.parent, state, who, scene, teacher: teacher)?.Begin(face);

            var box = Box("st-quiz-box");
            box.Add(Text(Line("desc"), "st-quiz-q", "medium"));
            body.Add(box);

            bool resolved = false;
            foreach (var choice in def.Choices)
            {
                var c = choice;
                string why = DailyStorySystem.Blocker(state, c);
                var costs = new List<(LineIconKind, string)>();
                if (c.Energy > 0) costs.Add((LineIconKind.Bolt, GameText.Number(c.Energy)));
                if (c.Money > 0) costs.Add((LineIconKind.Coin, GameText.Number(c.Money)));
                var btn = ChoiceButton(Line("c" + c.Index), "mint", costs, c.Skill.Length > 0 ? new[] { c.Skill } : null, why);
                body.Add(btn);
                if (why != null) continue;
                Tap(btn, () =>
                {
                    if (resolved) return;
                    resolved = true;
                    var o = SocialSystem.ResolvePostTurnEvent(state, c.Index.ToString(), 50);
                    SaveQuiet(state);
                    ShowStoryResult(scrim, state, teacher, o, onDone);
                });
            }
        }

        static void ShowStoryResult(VisualElement scrim, GameState state, Teacher teacher, SocialSystem.SocialEventOutcome o, Action onDone)
        {
            // ความเหนื่อยและความเครียดเพิ่ม = แย่ ค่าอื่นเพิ่ม = ดี
            bool Good((int who, string dim, int delta) e) => e.dim == "fatigue" || e.dim == "stress" ? e.delta < 0 : e.delta > 0;
            var effects = o.Effects ?? new List<(int who, string dim, int delta)>();
            if (effects.Any(Good)) SfxPlayer.Play(SfxId.Positive);
            Respond(scrim, o.Tone, b =>
            {
                b.Add(Text(o.Headline, "soc-fx-headline", "bold"));
                if (effects.Count > 0)
                    b.Add(EffectBox(state, effects.Select(e => (e.who, EffectLabelKey(e.dim),
                        e.dim == "energy" ? Loc.Format("game.soc.out.energy", -e.delta, state.player.energy) : EffectWord(e.dim, e.delta), e.delta > 0, Good(e))).ToList(), teacher));
            }, () =>
            {
                SaveQuiet(state);
                onDone?.Invoke();
            }, effects);
        }
    }
}
