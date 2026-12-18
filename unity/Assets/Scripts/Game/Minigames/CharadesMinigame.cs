using System;
using System.Collections.Generic;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// มินิเกม 2: ทายคำใบ้จับเวลา (charades)
    /// เล่น 3 รอบ: NPC ใบ้ทีละขั้น (3 ขั้น) โดยสไตล์คำใบ้และจังหวะขึ้นอยู่กับ MBTI และ WordSense ของ NPC
    /// </summary>
    public sealed class CharadesMinigame : IMinigameView
    {
        const int TotalRounds = 3;
        const float RoundSeconds = 12f;

        sealed class PromptItem
        {
            public readonly string Id;
            public readonly string Category; // food, animal, sport, school, drama
            public PromptItem(string id, string cat) { Id = id; Category = cat; }
        }

        static readonly PromptItem[] Bank =
        {
            new PromptItem("ramen", "food"),
            new PromptItem("somtam", "food"),
            new PromptItem("boba", "food"),
            new PromptItem("cat", "animal"),
            new PromptItem("penguin", "animal"),
            new PromptItem("elephant", "animal"),
            new PromptItem("badminton", "sport"),
            new PromptItem("soccer", "sport"),
            new PromptItem("swim", "sport"),
            new PromptItem("exam", "school"),
            new PromptItem("nap", "school"),
            new PromptItem("flag", "school"),
            new PromptItem("karaoke", "drama"),
            new PromptItem("ghost", "drama"),
            new PromptItem("detective", "drama"),
        };

        readonly MinigameHost _host;
        readonly VisualElement _root;
        readonly VisualElement _stage;
        readonly Label _hintBox;
        readonly VisualElement _optionGrid;
        readonly Button[] _optBtns = new Button[4];

        readonly List<PromptItem> _picked = new List<PromptItem>();
        PromptItem _cur;
        int _correctIdx;
        int _round;
        int _score;
        int _npcAssistScore;
        int _misses;
        float _timeLeft;
        float _roundTotal = RoundSeconds;
        int _hintTier; // 1..3
        bool _locked;
        bool _paused;
        bool _dilemmaShown;
        bool _disposed;
        int _extraClose, _extraTrust, _extraRespect, _extraHappy;
        float _animTime;
        IVisualElementScheduledItem _tick;

        public VisualElement Root => _root;

        public CharadesMinigame(MinigameHost host)
        {
            _host = host;
            _root = new VisualElement();
            _root.AddToClassList("mg-game-body");

            _stage = MinigameVisuals.CreateCanvas("mg-stage-charades", DrawStage);
            _root.Add(_stage);

            _hintBox = new Label();
            _hintBox.AddToClassList("mg-hint-box");
            _root.Add(_hintBox);

            _optionGrid = new VisualElement();
            _optionGrid.AddToClassList("mg-opt-grid");
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = new Button(() => OnPickOption(idx));
                b.AddToClassList("mg-opt-btn");
                _optBtns[i] = b;
                _optionGrid.Add(b);
            }
            _root.Add(_optionGrid);
        }

        public void Start()
        {
            // สุ่ม 3 คำไม่ซ้ำ
            var pool = new List<PromptItem>(Bank);
            for (int i = 0; i < TotalRounds && pool.Count > 0; i++)
            {
                int idx = _host.Rng.Next(pool.Count);
                _picked.Add(pool[idx]);
                pool.RemoveAt(idx);
            }

            _host.Say(MinigameNpcBrain.Line(_host.Profile, "intro", GameText.Nick(_host.Npc)), NpcMoodFx.Cheering);

            _tick = _stage.schedule.Execute(() =>
            {
                if (_disposed) return;
                _animTime += 0.05f;
                if (!_locked && !_paused)
                {
                    _timeLeft = Math.Max(0f, _timeLeft - 0.05f);
                    UpdateHintTier();
                    if (_timeLeft <= 0f) OnTimeout();
                }
                _stage.MarkDirtyRepaint();
            }).Every(50);

            BeginRound();
        }

        public void Dispose()
        {
            _disposed = true;
            _tick?.Pause();
            _tick = null;
        }

        void BeginRound()
        {
            if (_disposed) return;
            _cur = _picked[_round];
            _roundTotal = RoundSeconds + (_host.Profile.WordSense >= 70 ? 2f : 0f);
            _timeLeft = _roundTotal;
            _hintTier = 0;
            _locked = false;
            _paused = false;

            // สุ่มตัวลวง 3 ตัว (เน้นหมวดเดียวกันบ้างให้ท้าทาย)
            var distractors = new List<PromptItem>();
            foreach (var item in Bank)
                if (item.Id != _cur.Id) distractors.Add(item);

            var choices = new List<PromptItem> { _cur };
            while (choices.Count < 4 && distractors.Count > 0)
            {
                int pick = _host.Rng.Next(distractors.Count);
                choices.Add(distractors[pick]);
                distractors.RemoveAt(pick);
            }
            // สลับลำดับ
            for (int i = choices.Count - 1; i > 0; i--)
            {
                int j = _host.Rng.Next(i + 1);
                var tmp = choices[i]; choices[i] = choices[j]; choices[j] = tmp;
            }
            for (int i = 0; i < 4; i++)
            {
                if (choices[i].Id == _cur.Id) _correctIdx = i;
                _optBtns[i].text = Loc.Get("game.mg.ch.w." + choices[i].Id);
                _optBtns[i].RemoveFromClassList("correct");
                _optBtns[i].RemoveFromClassList("wrong");
                _optBtns[i].SetEnabled(true);
            }

            _host.SetScore(_score, _misses, Loc.Format("game.mg.ch.round", _round + 1, TotalRounds));
            UpdateHintTier(force: true);
            _stage.MarkDirtyRepaint();
        }

        void UpdateHintTier(bool force = false)
        {
            float ratio = _timeLeft / _roundTotal;
            // NPC ทักษะภาษาสูงจะใบ้เร็วขึ้น (เปิดใบ้ขั้น 2-3 ไวกว่า)
            float t2 = _host.Profile.WordSense >= 68 ? 0.72f : 0.62f;
            float t3 = _host.Profile.WordSense >= 68 ? 0.42f : 0.32f;
            int targetTier = ratio <= t3 ? 3 : ratio <= t2 ? 2 : 1;
            if (!force && targetTier <= _hintTier) return;

            _hintTier = targetTier;
            var prof = _host.Profile;

            // MBTI N ใบ้แบบนามธรรมก่อน, S ใบ้ตรงตัวก่อน, Introvert ขี้อายใบ้สั้นขึ้น
            string h1 = Loc.Get("game.mg.ch.h1." + _cur.Id);
            string h2 = Loc.Get("game.mg.ch.h2." + _cur.Id);
            string h3 = Loc.Get("game.mg.ch.h3." + _cur.Id);

            string stylePrefix = prof.PrefersAbstractHints
                ? Loc.Get("game.mg.ch.style_n")
                : prof.IsTerseIntrovert
                    ? Loc.Get("game.mg.ch.style_i")
                    : Loc.Get("game.mg.ch.style_s");

            string body = _hintTier == 1
                ? (prof.PrefersAbstractHints ? h2 : h1)
                : _hintTier == 2
                    ? $"{(prof.PrefersAbstractHints ? h2 : h1)}\n{Loc.Get("game.mg.ch.more_hint")} {(prof.PrefersAbstractHints ? h1 : h2)}"
                    : $"{h1}\n{h2}\n{Loc.Get("game.mg.ch.final_hint")} {h3}";

            _hintBox.text = $"{stylePrefix}\n{body}";
            if (_hintTier == 3)
                _host.Say(Loc.Get("game.mg.ch.hurry"), NpcMoodFx.Flustered);
        }

        void OnPickOption(int idx)
        {
            if (_locked || _paused || _disposed) return;
            _locked = true;
            for (int i = 0; i < 4; i++) _optBtns[i].SetEnabled(false);

            bool ok = idx == _correctIdx;
            _optBtns[_correctIdx].AddToClassList("correct");
            if (!ok) _optBtns[idx].AddToClassList("wrong");

            string nick = GameText.Nick(_host.Npc);
            if (ok)
            {
                _score++;
                if (_hintTier == 1) _npcAssistScore++;
                _host.Say(Loc.Get(_hintTier == 1 ? "game.mg.ch.fast_ok" : "game.mg.ch.ok"), NpcMoodFx.Cheering);
            }
            else
            {
                _misses++;
                _host.Say(Loc.Format("game.mg.ch.miss", Loc.Get("game.mg.ch.w." + _cur.Id)), NpcMoodFx.Shocked);
            }

            _host.SetScore(_score, _misses, Loc.Format("game.mg.ch.round", _round + 1, TotalRounds));
            AdvanceAfterDelay();
        }

        void OnTimeout()
        {
            _locked = true;
            for (int i = 0; i < 4; i++) _optBtns[i].SetEnabled(false);
            _optBtns[_correctIdx].AddToClassList("correct");
            _misses++;
            _host.SetScore(_score, _misses, Loc.Format("game.mg.ch.round", _round + 1, TotalRounds));
            _host.Say(Loc.Format("game.mg.ch.timeout", Loc.Get("game.mg.ch.w." + _cur.Id)), NpcMoodFx.Tilted);
            AdvanceAfterDelay();
        }

        void AdvanceAfterDelay()
        {
            _stage.schedule.Execute(() =>
            {
                if (_disposed) return;
                _round++;
                if (_round >= TotalRounds)
                {
                    FinishGame();
                    return;
                }
                if (!_dilemmaShown && _round == 2)
                {
                    _dilemmaShown = true;
                    _paused = true;
                    var dil = MinigameNpcBrain.BuildMidGameDilemma(_host.Profile, MinigameKind.Charades, GameText.Nick(_host.Npc));
                    _host.ShowDilemma(dil, idx =>
                    {
                        if (_disposed) return;
                        _extraClose += dil.CloseDelta[idx];
                        _extraTrust += dil.TrustDelta[idx];
                        _extraRespect += dil.RespectDelta[idx];
                        _extraHappy += dil.HappyDelta[idx];
                        BeginRound();
                    });
                    return;
                }
                BeginRound();
            }).ExecuteLater(950);
        }

        void FinishGame()
        {
            bool win = _score >= 2;
            string nick = GameText.Nick(_host.Npc);
            _host.Complete(new MinigameResult
            {
                Kind = MinigameKind.Charades,
                Outcome = _score == TotalRounds ? MinigameOutcome.Win : (win ? MinigameOutcome.Win : (_score == 1 ? MinigameOutcome.Draw : MinigameOutcome.Loss)),
                PlayerScore = _score,
                NpcScore = TotalRounds - _score,
                RollBonus = _score == TotalRounds ? 26 : (win ? 18 : 6),
                ExtraClose = _extraClose + (win ? 2 : 1) + _npcAssistScore,
                ExtraTrust = _extraTrust + (win ? 2 : 0),
                ExtraRespect = _extraRespect + (_score == TotalRounds ? 2 : 0),
                ExtraHappy = _extraHappy + (win ? 3 : 1),
                HighlightText = Loc.Format("game.mg.ch.hi", nick, _score, TotalRounds),
            });
        }

        void DrawStage(Painter2D p, Rect r)
        {
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.SkyBg);

            // ไอคอนหมวดหมู่ขยับเบา ๆ ตรงกลาง
            float bob = Mathf.Sin(_animTime * 4f) * 4f;
            float iconSize = Mathf.Min(r.width * 0.42f, r.height * 0.66f);
            var center = new Vector2(r.width * 0.5f, r.height * 0.44f + bob);
            MinigameVisuals.DrawCharadesIcon(p, center, iconSize, _cur != null ? _cur.Category : "drama");

            // แถบเวลาด้านล่างเวที
            float barX = 16f, barW = r.width - 32f, barH = 12f, barY = r.height - 22f;
            MinigameVisuals.FillRoundRect(p, barX, barY, barW, barH, 6f, MinigameVisuals.Track);
            float ratio = Mathf.Clamp01(_timeLeft / _roundTotal);
            Color barCol = ratio > 0.45f ? MinigameVisuals.Green : ratio > 0.22f ? MinigameVisuals.Warn : MinigameVisuals.Down;
            if (ratio > 0.01f)
                MinigameVisuals.FillRoundRect(p, barX, barY, barW * ratio, barH, 6f, barCol);

        }
    }
}
