using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้า loading ระหว่างสร้างโรงเรียน (💡 Claude ออกแบบเอง) ชื่อโรงเรียนตัวใหญ่ แถบความคืบหน้า และบอกว่ากำลังทำขั้นไหน
    /// ทำงานขั้นละเฟรม แต่ค้างข้อความแต่ละขั้นไว้อย่างน้อย StepSeconds ให้อ่านทัน · ขั้นสุดท้ายบันทึกเกม
    /// </summary>
    public sealed class LoadingScreen
    {
        const float StepSeconds = 0.3f;

        readonly CharacterData _character;
        readonly Action<GameState> _onDone;
        readonly Action _onFail;
        VisualElement _fill;
        Label _step;
        IEnumerator<WorldGenerator.Step> _steps;
        WorldGenerator _generator;
        IVisualElementScheduledItem _tick;
        int _done;
        float _shownAt;
        bool _saving, _finished;

        public VisualElement Root { get; }

        public LoadingScreen(VisualElement host, CharacterData character, Action<GameState> onDone, Action onFail)
        {
            _character = character;
            _onDone = onDone;
            _onFail = onFail;
            Root = Box("gm-loading");
            Root.name = "game-loading";
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Game"));
            string school = SchoolProfileName(character);
            Root.Add(Text(school, "gm-loading-school", "bold"));
            var track = Box("gm-loading-track");
            _fill = Box("gm-loading-fill");
            track.Add(_fill);
            Root.Add(track);
            _step = Text("", "gm-loading-step");
            Root.Add(_step);
            host.Add(Root);
            Root.RegisterCallback<DetachFromPanelEvent>(_ => _tick?.Pause());

            _generator = new WorldGenerator(character, WorldGenerator.NewUniqueSeed(character));
            _steps = _generator.Steps().GetEnumerator();
            _tick = Root.schedule.Execute(Tick).Every(16);
        }

        static string SchoolProfileName(CharacterData c) => School.SchoolProfile.Build(c.school, c.province).Name;

        void Tick()
        {
            if (_finished || Time.realtimeSinceStartup - _shownAt < StepSeconds && _done > 0) return;
            try
            {
                if (_saving)
                {
                    GameSave.Save(_generator.State);
                    Finish();
                    return;
                }
                if (_steps.MoveNext())
                {
                    var step = _steps.Current;
                    Show(Loc.Format("game.loading." + step.Key, GameText.Number(step.Count)));
                }
                else
                {
                    _saving = true;
                    Show(Loc.Get("game.loading.save"));
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail();
            }
        }

        void Show(string text)
        {
            _step.text = text;
            _shownAt = Time.realtimeSinceStartup;
            _done++;
            float target = Mathf.Clamp01((float)_done / (WorldGenerator.StepCount + 1));
            float from = _fill.resolvedStyle.width / Mathf.Max(1f, _fill.parent.resolvedStyle.width);
            if (float.IsNaN(from)) from = 0;
            Tween.Run(_fill, StepSeconds, t => 1 - (1 - t) * (1 - t), t => _fill.style.width = Length.Percent(100 * Mathf.Lerp(from, target, t)));
        }

        void Finish()
        {
            _finished = true;
            _tick?.Pause();
            Tween.Run(Root, 0.25f, t => t, t => Root.style.opacity = 1 - t, () =>
            {
                Root.RemoveFromHierarchy();
                _onDone(_generator.State);
            });
        }

        void Fail()
        {
            _finished = true;
            _tick?.Pause();
            _step.text = Loc.Get("game.loading.failed");
            var back = Box("gm-loading-retry");
            back.Add(Text(Loc.Get("game.loading.back"), "gm-loading-retry-label", "bold"));
            Tap(back, () =>
            {
                Root.RemoveFromHierarchy();
                _onFail();
            });
            Root.Add(back);
        }
    }
}
