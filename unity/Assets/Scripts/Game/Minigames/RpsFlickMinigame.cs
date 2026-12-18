using System;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// มินิเกม 1: เป่ายิงฉุบดีดมะกอก (rps_flick)
    /// แข่งชนะ 3 แต้ม (Best of 5) พร้อมระบบอ่านอาการ/บลัฟจาก NPC, AI ดักทางตามความฉลาด,
    /// ภาพมือเวกเตอร์เขย่าจังหวะ และเอฟเฟกต์ดีดมะกอก
    /// </summary>
    public sealed class RpsFlickMinigame : IMinigameView
    {
        const int TargetWins = 3;
        readonly MinigameHost _host;
        readonly VisualElement _root;
        readonly VisualElement _stage;
        readonly Label _statusLabel;
        readonly VisualElement _btnRow;
        readonly Button[] _choiceBtns = new Button[3];

        readonly int[] _playerHistory = new int[3]; // นับความถี่ที่ผู้เล่นออก ค้อน/กรรไกร/กระดาษ
        int _pScore, _nScore, _round;
        int _pHand = -1, _nHand = -1;
        int _plannedNpcHand = -1;
        bool _locked;
        float _chantT = -1f; // >=0 กำลังนับ "เป่า ยิ้ง ฉุบ" มือทั้งสองฝั่งเขย่ารอ
        bool _dilemmaShown;
        bool _disposed;
        int _extraClose, _extraTrust, _extraRespect, _extraHappy;
        bool _npcMercy;

        // สถานะแอนิเมชันเวที
        float _animTime;
        float _flickFx;     // >0 แสดงเอฟเฟกต์ดีดมะกอก (1 = ผู้เล่นดีด, -1 = NPC ดีด)
        int _flickDir;
        bool _softFlick;
        IVisualElementScheduledItem _tick;

        public VisualElement Root => _root;

        public RpsFlickMinigame(MinigameHost host)
        {
            _host = host;
            _root = new VisualElement();
            _root.AddToClassList("mg-game-body");

            _stage = MinigameVisuals.CreateCanvas("mg-stage-rps", DrawStage);
            _root.Add(_stage);

            _statusLabel = new Label();
            _statusLabel.AddToClassList("mg-substatus");
            _root.Add(_statusLabel);

            _btnRow = new VisualElement();
            _btnRow.AddToClassList("mg-choice-row");
            string[] keys = { "game.mg.rps.rock", "game.mg.rps.scissors", "game.mg.rps.paper" };
            string[] emojis = { "✊", "✌️", "✋" };
            for (int i = 0; i < 3; i++)
            {
                int handIdx = i;
                var b = new Button(() => OnPickHand(handIdx))
                {
                    text = $"{emojis[i]} {Loc.Get(keys[i])}"
                };
                b.AddToClassList("mg-act-btn");
                _choiceBtns[i] = b;
                _btnRow.Add(b);
            }
            _root.Add(_btnRow);
        }

        public void Start()
        {
            _tick = _stage.schedule.Execute(() =>
            {
                if (_disposed) return;
                _animTime += 0.032f;
                if (_flickFx > 0f) _flickFx = Math.Max(0f, _flickFx - 0.045f);
                _stage.MarkDirtyRepaint();
            }).Every(32);

            _host.SetScore(0, 0, Loc.Format("game.mg.rps.race", TargetWins));
            PrepareRound();
        }

        public void Dispose()
        {
            _disposed = true;
            _tick?.Pause();
            _tick = null;
        }

        void PrepareRound()
        {
            if (_disposed) return;
            _round++;
            _pHand = -1;
            _nHand = -1;
            _locked = false;
            SetButtonsEnabled(true);

            // สมอง NPC เลือกมือล่วงหน้าตามทักษะ Tactics/MindGame + ประวัติมือผู้เล่น
            _plannedNpcHand = DecideNpcHand();

            // คำใบ้อาการ / บลัฟก่อนออกมือ
            var prof = _host.Profile;
            bool willBluff = _host.Rng.NextDouble() < prof.BluffChance;
            bool willTellTruth = !willBluff && _host.Rng.NextDouble() < (0.55f - prof.MindGame * 0.003f);

            // อาการก่อนออกมือขึ้นบรรทัดเดียวใต้เวที ทั้งของจริงและของหลอกใช้ประโยคเดียวกัน
            // และ NPC ประกาศมือออกมาด้วยโอกาสเท่ากันทั้งสองแบบ ผู้เล่นจึงแยกไม่ออกจากถ้อยคำ ต้องอ่านเอาจากนิสัย
            string handKey(int h) => h == 0 ? "game.mg.rps.rock" : h == 1 ? "game.mg.rps.scissors" : "game.mg.rps.paper";
            string nick = GameText.Nick(_host.Npc);
            if (willBluff || willTellTruth)
            {
                int shown = willBluff ? (_plannedNpcHand + 1 + _host.Rng.Next(2)) % 3 : _plannedNpcHand;
                _statusLabel.text = Loc.Format("game.mg.rps.tell_hint", nick, Loc.Get(handKey(shown)));
                if (_host.Rng.NextDouble() < 0.5)
                    _host.Say(Loc.Format("game.mg.rps.bluff_line", Loc.Get(handKey(shown))), NpcMoodFx.Smug);
                else if (_round == 1)
                    _host.Say(MinigameNpcBrain.Line(prof, "intro", nick), NpcMoodFx.Happy);
            }
            else
            {
                _statusLabel.text = Loc.Format("game.mg.rps.tell_poker", nick);
                if (_round == 1) _host.Say(MinigameNpcBrain.Line(prof, "intro", nick), NpcMoodFx.Neutral);
            }
            _stage.MarkDirtyRepaint();
        }

        int DecideNpcHand()
        {
            var prof = _host.Profile;
            // ถ้ารอบ 2+ และ NPC สายคำนวณหรือ Tactics สูง จะอ่านมือที่ผู้เล่นออกบ่อยที่สุดแล้วดักทาง
            int total = _playerHistory[0] + _playerHistory[1] + _playerHistory[2];
            double readChance = (prof.Tactics + prof.MindGame) * 0.0042;
            if (prof.Playstyle == NpcPlaystyle.Strategist) readChance += 0.18;
            if (prof.Playstyle == NpcPlaystyle.Chaotic) readChance *= 0.35;

            if (total >= 1 && _host.Rng.NextDouble() < readChance)
            {
                int fav = 0;
                if (_playerHistory[1] > _playerHistory[fav]) fav = 1;
                if (_playerHistory[2] > _playerHistory[fav]) fav = 2;
                // มือที่ชนะ fav: ค้อน(0) แพ้ กระดาษ(2), กรรไกร(1) แพ้ ค้อน(0), กระดาษ(2) แพ้ กรรไกร(1)
                return (fav + 2) % 3;
            }
            return _host.Rng.Next(3);
        }

        void OnPickHand(int playerHand)
        {
            if (_locked || _disposed) return;
            _locked = true;
            SetButtonsEnabled(false);

            // นับ "เป่า… ยิ้ง… ฉุบ!" ให้เห็นว่าทั้งสองฝั่งออกมือพร้อมกัน แล้วค่อยเปิดมือและตัดสิน
            _chantT = 0f;
            _statusLabel.text = Loc.Get("game.mg.rps.chant1");
            _stage.schedule.Execute(() => { if (!_disposed) _statusLabel.text = Loc.Get("game.mg.rps.chant2"); }).ExecuteLater(380);
            _stage.schedule.Execute(() => { if (!_disposed) _statusLabel.text = Loc.Get("game.mg.rps.chant3"); }).ExecuteLater(760);
            _stage.schedule.Execute(() => { if (!_disposed) RevealHands(playerHand); }).ExecuteLater(1000);
        }

        void RevealHands(int playerHand)
        {
            _chantT = -1f;
            _playerHistory[playerHand]++;
            _pHand = playerHand;
            _nHand = _plannedNpcHand;

            // สาย Gentle มีโอกาสแอบเปลี่ยนมือยอมแพ้ให้เบา ๆ ถ้านำอยู่
            if (_nScore > _pScore && _nHand == (playerHand + 2) % 3 && _host.Rng.NextDouble() < _host.Profile.MercyChance * 0.35)
            {
                _nHand = (playerHand + 1) % 3;
            }

            // ตัดสินผล: 0=ค้อน ชนะ 1=กรรไกร, 1 ชนะ 2=กระดาษ, 2 ชนะ 0
            int res = (_pHand == _nHand) ? 0 : ((_pHand + 1) % 3 == _nHand ? 1 : -1);
            string nick = GameText.Nick(_host.Npc);

            if (res == 1)
            {
                _pScore++;
                _flickFx = 1f;
                _flickDir = 1;
                _softFlick = false;
                _statusLabel.text = Loc.Format("game.mg.rps.win_round", nick);
                _host.Say(MinigameNpcBrain.Line(_host.Profile, "behind", nick), NpcMoodFx.Shocked);
            }
            else if (res == -1)
            {
                _nScore++;
                _flickFx = 1f;
                _flickDir = -1;
                _softFlick = _host.Profile.MercyChance >= 0.40f && _host.Rng.NextDouble() < _host.Profile.MercyChance;
                _statusLabel.text = _softFlick
                    ? Loc.Format("game.mg.rps.npc_soft_flick", nick)
                    : Loc.Format("game.mg.rps.lose_round", nick);
                if (_softFlick) { _extraClose += 1; _npcMercy = true; }
                _host.Say(_softFlick
                    ? Loc.Get("game.mg.rps.soft_line")
                    : MinigameNpcBrain.Line(_host.Profile, "lead", nick),
                    _softFlick ? NpcMoodFx.Flustered : NpcMoodFx.Smug);
            }
            else
            {
                _statusLabel.text = Loc.Get("game.mg.rps.draw_round");
                _host.Say(Loc.Get("game.mg.rps.draw_line"), NpcMoodFx.Happy);
            }

            _host.SetScore(_pScore, _nScore, Loc.Format("game.mg.rps.race", TargetWins));
            _stage.MarkDirtyRepaint();

            _stage.schedule.Execute(() =>
            {
                if (_disposed) return;
                if (_pScore >= TargetWins || _nScore >= TargetWins)
                {
                    FinishGame();
                    return;
                }
                if (!_dilemmaShown && (_pScore + _nScore) >= 2)
                {
                    _dilemmaShown = true;
                    var dil = MinigameNpcBrain.BuildMidGameDilemma(_host.Profile, MinigameKind.RpsFlick, nick);
                    _host.ShowDilemma(dil, idx =>
                    {
                        if (_disposed) return;
                        _extraClose += dil.CloseDelta[idx];
                        _extraTrust += dil.TrustDelta[idx];
                        _extraRespect += dil.RespectDelta[idx];
                        _extraHappy += dil.HappyDelta[idx];
                        PrepareRound();
                    });
                    return;
                }
                PrepareRound();
            }).ExecuteLater(1500);
        }

        void FinishGame()
        {
            bool win = _pScore > _nScore;
            string nick = GameText.Nick(_host.Npc);
            _host.Say(MinigameNpcBrain.Line(_host.Profile, win ? "lose" : "win", nick), win ? NpcMoodFx.Shocked : NpcMoodFx.Happy);

            _host.Complete(new MinigameResult
            {
                Kind = MinigameKind.RpsFlick,
                NpcMercy = _npcMercy,
                Outcome = win ? MinigameOutcome.Win : MinigameOutcome.Loss,
                PlayerScore = _pScore,
                NpcScore = _nScore,
                RollBonus = win ? 22 : 6,
                ExtraClose = _extraClose + (win ? 2 : 1),
                ExtraTrust = _extraTrust + 1,
                ExtraRespect = _extraRespect + (win ? 2 : 0),
                ExtraHappy = _extraHappy + (win ? 3 : 1),
                HighlightText = Loc.Format(win ? "game.mg.rps.hi_win" : "game.mg.rps.hi_lose", nick, _pScore, _nScore),
            });
        }

        void SetButtonsEnabled(bool on)
        {
            for (int i = 0; i < _choiceBtns.Length; i++)
                _choiceBtns[i].SetEnabled(on);
        }

        void DrawStage(Painter2D p, Rect r)
        {
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.SkyBg);

            // รอเลือก: ขยับเบา ๆ · กำลังนับ: เขย่าแรงขึ้นลงตามจังหวะ · เปิดมือแล้ว: นิ่ง
            float bob = _chantT >= 0f ? Mathf.Abs(Mathf.Sin(_animTime * 8.2f)) * -16f
                : _locked ? 0f : Mathf.Sin(_animTime * 4.5f) * 4f;
            float handSize = Mathf.Min(r.width * 0.30f, r.height * 0.68f);
            var leftCenter = new Vector2(r.width * 0.27f, r.height * 0.50f + bob);
            var rightCenter = new Vector2(r.width * 0.73f, r.height * 0.50f + (_chantT >= 0f ? bob : -bob)); // นับพร้อมกันเขย่าพร้อมกัน

            // มือผู้เล่น (ซ้าย สีมิ้นต์เข้ม) และ NPC (ขวา สีน้ำเงินดำ)
            MinigameVisuals.DrawRpsHand(p, leftCenter, handSize, _pHand, false, MinigameVisuals.PlayerBlue);
            MinigameVisuals.DrawRpsHand(p, rightCenter, handSize, _nHand, true, MinigameVisuals.NpcCoral);


            // เอฟเฟกต์ดีดมะกอก (ดาวกระจายฝั่งที่โดนดีด)
            if (_flickFx > 0.01f)
            {
                var target = _flickDir > 0 ? rightCenter : leftCenter;
                float burstR = (1.25f - _flickFx * 0.4f) * (handSize * 0.55f);
                Color col = _softFlick ? MinigameVisuals.RubberPink : MinigameVisuals.Gold;
                MinigameVisuals.DrawStarBurst(p, target + new Vector2(0f, -handSize * 0.25f), burstR, burstR * 0.45f, 7, col, _animTime * 90f);
            }
        }
    }
}
