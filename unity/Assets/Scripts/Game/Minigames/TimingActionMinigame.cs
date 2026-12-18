using System;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// แกนเกมจับจังหวะ 6 กิจกรรม: กระโดดยาง · ดีดปากกา · จรวดกระดาษ · แบดมินตัน · ปิงปอง · บาสพักเที่ยง
    ///
    /// จังหวะของแต่ละรอบ (แก้ 2026-12-11 เพราะ NPC ตอบเร็วจนผู้เล่นไม่รู้ว่าอีกฝั่งเล่นแล้ว):
    /// ตาของผู้เล่น → ภาพเล่นจนจบ → ค่อยขึ้นผลและแต้ม → "ตาของ {NPC}" → NPC เล่นให้เห็นบนเวที → ผลและแต้มของ NPC → รอบถัดไป
    /// แต้มบนสกอร์บอร์ดขยับตอนภาพจบเท่านั้น ไม่ขยับตอนกดปุ่ม
    /// </summary>
    public sealed class TimingActionMinigame : IMinigameView
    {
        // ระยะเวลาของแต่ละช่วง (มิลลิวินาที)
        const int ShowResultMs = 900;   // ค้างผลให้อ่านก่อนถึงตาอีกฝั่ง
        const int NpcThinkMs = 650;     // NPC เตรียมตัวหลังขึ้น "ตาของ ..." ก่อนลงมือ
        const int NextRoundMs = 1100;   // ค้างผลของ NPC ก่อนเริ่มรอบใหม่

        readonly MinigameHost _host;
        readonly MinigameKind _kind;
        readonly VisualElement _root;
        readonly VisualElement _stage;
        readonly Label _infoLabel;
        readonly Button _actionBtn;

        IVisualElementScheduledItem _tick;
        bool _disposed;
        bool _paused;
        bool _dilemmaShown;
        int _extraClose, _extraTrust, _extraRespect, _extraHappy;

        int _pScore, _nScore;
        int _round;
        int _maxRounds;
        float _animTime;
        bool _npcTurn;      // กำลังเป็นตาของ NPC (ปุ่มปิด เวทีไฮไลต์ฝั่ง NPC)

        // เกจจับจังหวะ 0..1
        float _cursor;
        float _cursorDir = 1f;
        float _cursorSpeed = 1.15f;
        float _zoneCenter = 0.5f;
        float _zoneHalf = 0.16f;
        float _goldHalf = 0.055f;
        bool _inputActive;
        bool _showBar;      // วาดเกจเฉพาะตอนผู้เล่นต้องกะจังหวะ

        // ---- กระโดดยาง ----
        float _pJumpT, _nJumpT;   // 0 = ยืนพื้น, 0..1 = กำลังกระโดด
        bool _pJumpOk, _nJumpOk;
        bool _ropeLowered;        // สายใจดีแอบถือยางต่ำลงตั้งแต่ระดับ 3

        // ---- ดีดปากกา ----
        int _subStep;             // 0 เล็ง · 1 แรงดีด · 2 ปากกาเราวิ่ง · 3 ตาของ NPC
        float _lockedAngleNorm;
        Vector2 _pPenPos = new Vector2(0.24f, 0.52f);
        Vector2 _nPenPos = new Vector2(0.76f, 0.48f);
        Vector2 _pPenVel, _nPenVel;
        float _penSimTimer;
        bool _pHitAllowed, _nHitAllowed; // ชนได้เฉพาะฝั่งที่ได้แต้มจริง ภาพจึงตรงกับผล
        float _npcAimY = -1f;              // เส้นเล็งของ NPC ตอนเตรียมดีด (-1 = ไม่วาด)

        // ---- จรวดกระดาษ ----
        float _wind;              // -0.8..+0.8 (ลมต้าน/ลมส่ง)
        float _pFlightT, _nFlightT;
        float _pDistM, _nDistM;
        float _pBestDist, _nBestDist;

        // ---- แบดมินตัน / ปิงปอง ----
        float _ballT;             // 0 = ฝั่ง NPC, 1 = ฝั่งผู้เล่น (นอกช่วงนี้ = ลูกหลุดสนาม)
        int _ballDir = 1;         // +1 วิ่งมาหาผู้เล่น, -1 วิ่งไปหา NPC
        float _ballSpeed = 0.72f;
        bool _serving;            // NPC ถือลูกรอเสิร์ฟ ลูกยังไม่วิ่ง
        int _pendingWinner;       // ลูกนี้จบแล้ว ปล่อยให้ลูกวิ่งหลุดสนามก่อนค่อยให้แต้ม (+1 ผู้เล่น, -1 NPC)
        float _pSwingT, _nSwingT; // แร็กเก็ตเหวี่ยง (1 = เพิ่งตี ค่อย ๆ ลดลง)
        bool _smashIncoming;      // ลูกที่วิ่งอยู่เร็วกว่าปกติ (ผู้เล่นตีเป๊ะ หรือ NPC ตีลูกยาก)
        int _exchanges;           // จำนวนครั้งที่ NPC ตีกลับได้ในแต้มนี้
        float _zoneMul = 1f;      // ลูกยากของ NPC ทำให้โซนรับของลูกนั้นแคบลง
        bool _lastHitPerfect, _lastHitEdge;

        // ค่าความยากของแบด/ปิงปอง จูนด้วยการจำลองเทียบผู้เล่นมือใหม่/ทั่วไป/เก่ง กับ NPC Reflex 40/60/85
        // (2026-12-11) เป้า: ผู้เล่นทั่วไปเจอ NPC ระดับกลางชนะราว 3 ใน 4 เจอ NPC เก่งมากชนะราว 1 ใน 3
        const float RallyMinHalf = 0.07f;
        const float RallyShrink = 0.92f;
        const float RallyGoldK = 0.30f;
        const float RallyHardSpeed = 1.28f;
        const float RallyHardZone = 0.75f;

        // ---- บาสพักเที่ยง ----
        float _hoopOffset;
        float _shotT;
        bool _shotActive;
        bool _shotMade;
        bool _shooterNpc;
        float _shotArcH;

        public VisualElement Root => _root;

        public TimingActionMinigame(MinigameHost host, MinigameKind kind)
        {
            _host = host;
            _kind = kind;
            _root = new VisualElement();
            _root.AddToClassList("mg-game-body");

            _stage = MinigameVisuals.CreateCanvas("mg-stage-action", DrawStage);
            _root.Add(_stage);

            _infoLabel = new Label();
            _infoLabel.AddToClassList("mg-substatus");
            _root.Add(_infoLabel);

            _actionBtn = new Button(OnActionPressed) { text = ActionButtonText() };
            _actionBtn.AddToClassList("mg-primary-btn");
            _root.Add(_actionBtn);
        }

        string Nick => GameText.Nick(_host.Npc);
        bool IsRally => _kind == MinigameKind.Badminton || _kind == MinigameKind.MarblePingPong;

        string ActionButtonText()
        {
            switch (_kind)
            {
                case MinigameKind.RubberJump: return Loc.Get("game.mg.act.jump");
                case MinigameKind.PenBattle: return _subStep == 0 ? Loc.Get("game.mg.act.lock_aim") : Loc.Get("game.mg.act.flick");
                case MinigameKind.PaperPlane: return _subStep == 0 ? Loc.Get("game.mg.act.lock_angle") : Loc.Get("game.mg.act.throw");
                case MinigameKind.Badminton: return Loc.Get("game.mg.act.swing");
                case MinigameKind.MarblePingPong: return Loc.Get("game.mg.act.hit");
                case MinigameKind.LunchHoops: return Loc.Get("game.mg.act.shoot");
                default: return Loc.Get("game.mg.act.go");
            }
        }

        public void Start()
        {
            switch (_kind)
            {
                case MinigameKind.RubberJump: _maxRounds = 4; break;
                case MinigameKind.PenBattle: _maxRounds = 3; break;
                case MinigameKind.PaperPlane: _maxRounds = 2; break;
                case MinigameKind.Badminton:
                case MinigameKind.MarblePingPong:
                case MinigameKind.LunchHoops: _maxRounds = 5; break;
            }

            _host.Say(MinigameNpcBrain.Line(_host.Profile, "intro", Nick), NpcMoodFx.Cheering);

            _tick = _stage.schedule.Execute(UpdateTick).Every(24);
            StartRound();
        }

        public void Dispose()
        {
            _disposed = true;
            _tick?.Pause();
            _tick = null;
        }

        /// <summary>หน่วงเวลาแล้วทำต่อ (ไม่ทำถ้าปิดหน้าต่างไปแล้ว)</summary>
        void Later(int ms, Action a)
        {
            _stage.schedule.Execute(() =>
            {
                if (_disposed) return;
                a();
            }).ExecuteLater(ms);
        }

        /// <summary>เปลี่ยนเป็นตาของ NPC: ปิดปุ่ม ซ่อนเกจ บอกชัด ๆ ว่าตาใคร</summary>
        void BeginNpcTurn()
        {
            _npcTurn = true;
            _inputActive = false;
            _showBar = false;
            _actionBtn.SetEnabled(false);
            _infoLabel.text = Loc.Format("game.mg.turn.npc", Nick);
        }

        void StartRound()
        {
            if (_disposed) return;
            _round++;
            _paused = false;
            _npcTurn = false;
            _subStep = 0;
            _cursor = 0.08f;
            _cursorDir = 1f;
            _inputActive = true;
            _showBar = !IsRally;
            _actionBtn.SetEnabled(true);

            var prof = _host.Profile;
            float skillFactor = prof.DomainSkill / 100f; // 0.15..0.98
            float gentleHelp = (prof.Playstyle == NpcPlaystyle.Gentle || prof.IsRomanticOrWarm) ? 0.04f : 0f;
            float compBoost = prof.Playstyle == NpcPlaystyle.Competitive ? 0.20f : 0f;

            switch (_kind)
            {
                case MinigameKind.RubberJump:
                    _pJumpT = 0f;
                    _nJumpT = 0f;
                    _ropeLowered = _round >= 3 && gentleHelp > 0f;
                    _zoneCenter = 0.50f;
                    _zoneHalf = Mathf.Clamp(0.20f - (_round - 1) * 0.028f + gentleHelp - skillFactor * 0.03f, 0.085f, 0.24f);
                    _goldHalf = _zoneHalf * 0.36f;
                    _cursorSpeed = 1.05f + (_round - 1) * 0.24f + skillFactor * 0.35f + compBoost;
                    _infoLabel.text = Loc.Format("game.mg.rj.level", _round, _maxRounds);
                    if (_round == 3 && gentleHelp > 0f)
                        _host.Say(Loc.Get("game.mg.rj.gentle_lower"), NpcMoodFx.Happy);
                    break;

                case MinigameKind.PenBattle:
                    _pPenPos = new Vector2(0.24f, 0.50f);
                    _nPenPos = new Vector2(0.74f, 0.30f + (float)_host.Rng.NextDouble() * 0.40f);
                    _pPenVel = Vector2.zero;
                    _nPenVel = Vector2.zero;
                    _penSimTimer = 0f;
                    _pHitAllowed = false;
                    _nHitAllowed = false;
                    _npcAimY = -1f;
                    _showBar = false; // ขั้นเล็งใช้เส้นเล็งบนโต๊ะแทนเกจ
                    _zoneCenter = _nPenPos.y;
                    _zoneHalf = Mathf.Clamp(0.15f + gentleHelp - skillFactor * 0.03f, 0.09f, 0.20f);
                    _goldHalf = _zoneHalf * 0.4f;
                    _cursorSpeed = 1.15f + skillFactor * 0.35f + compBoost;
                    _infoLabel.text = Loc.Format("game.mg.pen.aim_hint", _round, _maxRounds);
                    if (prof.Playstyle == NpcPlaystyle.Bluffer && _round == 2)
                        _host.Say(Loc.Get("game.mg.pen.tease"), NpcMoodFx.Smug);
                    break;

                case MinigameKind.PaperPlane:
                    _wind = (float)(_host.Rng.NextDouble() * 1.6 - 0.8);
                    _pFlightT = 0f;
                    _nFlightT = 0f;
                    _zoneCenter = Mathf.Clamp(0.50f - _wind * 0.16f, 0.25f, 0.75f);
                    _zoneHalf = Mathf.Clamp(0.16f + gentleHelp - skillFactor * 0.025f, 0.09f, 0.21f);
                    _goldHalf = _zoneHalf * 0.38f;
                    _cursorSpeed = 1.10f + skillFactor * 0.30f;
                    _infoLabel.text = Loc.Format("game.mg.plane.wind", _wind >= 0 ? Loc.Get("game.mg.plane.tailwind") : Loc.Get("game.mg.plane.headwind"));
                    break;

                case MinigameKind.Badminton:
                case MinigameKind.MarblePingPong:
                    bool ping = _kind == MinigameKind.MarblePingPong;
                    _ballT = 0.08f;
                    _ballDir = 1;
                    _exchanges = 0;
                    _zoneMul = 1f;
                    _smashIncoming = false;
                    _pendingWinner = 0;
                    _pSwingT = 0f;
                    _nSwingT = 0f;
                    _ballSpeed = (ping ? 0.92f : 0.68f) + skillFactor * 0.34f + compBoost * 0.5f;
                    _zoneCenter = 0.84f;
                    // เริ่มกว้างพอให้รับลูกแรกได้ แล้วแคบลงเรื่อย ๆ ตามจำนวนครั้งที่โต้ (ดู RallyShrink)
                    _zoneHalf = Mathf.Clamp((ping ? 0.21f : 0.19f) + gentleHelp - skillFactor * 0.025f, 0.075f, 0.20f);
                    _goldHalf = _zoneHalf * RallyGoldK;
                    // NPC ถือลูกรอเสิร์ฟให้เห็นก่อน แล้วค่อยตีมา
                    _serving = true;
                    _infoLabel.text = Loc.Format("game.mg.rally.serve", Nick);
                    Later(800, () =>
                    {
                        _serving = false;
                        _nSwingT = 1f;
                        _infoLabel.text = Loc.Get(ping ? "game.mg.pp.hint" : "game.mg.bad.hint");
                    });
                    break;

                case MinigameKind.LunchHoops:
                    _shotActive = false;
                    _shooterNpc = false;
                    _zoneCenter = 0.50f;
                    _zoneHalf = Mathf.Clamp(0.16f + gentleHelp - skillFactor * 0.03f, 0.085f, 0.21f);
                    _goldHalf = _zoneHalf * 0.38f;
                    _cursorSpeed = 1.15f + (_round - 1) * 0.14f + skillFactor * 0.32f + compBoost;
                    _infoLabel.text = Loc.Format("game.mg.hoops.shot", _round, _maxRounds);
                    break;
            }

            _actionBtn.text = ActionButtonText();
            UpdateScoreHeader();
            _stage.MarkDirtyRepaint();
        }

        void UpdateScoreHeader()
        {
            // แบด/ปิงปองแข่งถึง 5 แต้ม จำนวนลูกที่เล่นเกิน 5 ได้ จึงบอกเป้าแต้มแทน "รอบ x/5"
            string label = _kind == MinigameKind.PaperPlane
                ? Loc.Format("game.mg.plane.best", Mathf.RoundToInt(_pBestDist), Mathf.RoundToInt(_nBestDist))
                : IsRally
                    ? Loc.Format("game.mg.rps.race", _maxRounds)
                    : Loc.Format("game.mg.score_race", _round, _maxRounds);
            _host.SetScore(_pScore, _nScore, label);
        }

        // =================== เดินเวลา ===================

        void UpdateTick()
        {
            if (_disposed) return;
            const float dt = 0.024f;
            _animTime += dt;
            if (_paused)
            {
                _stage.MarkDirtyRepaint();
                return;
            }

            if (IsRally)
            {
                UpdateRally(dt);
                _pSwingT = Math.Max(0f, _pSwingT - dt * 4f);
                _nSwingT = Math.Max(0f, _nSwingT - dt * 4f);
            }
            else if (_inputActive)
            {
                _cursor += _cursorDir * _cursorSpeed * dt;
                if (_cursor >= 0.96f) { _cursor = 0.96f; _cursorDir = -1f; }
                else if (_cursor <= 0.04f) { _cursor = 0.04f; _cursorDir = 1f; }
            }

            if (_kind == MinigameKind.RubberJump)
            {
                if (_pJumpT > 0f && _pJumpT < 1f) _pJumpT = Math.Min(1f, _pJumpT + dt * 1.9f);
                if (_nJumpT > 0f && _nJumpT < 1f) _nJumpT = Math.Min(1f, _nJumpT + dt * 1.9f);
            }
            if (_kind == MinigameKind.PenBattle && _penSimTimer > 0f) StepPens(dt);
            if (_kind == MinigameKind.PaperPlane)
            {
                if (_pFlightT > 0f && _pFlightT < 1f) _pFlightT = Math.Min(1f, _pFlightT + dt * 1.15f);
                if (_nFlightT > 0f && _nFlightT < 1f) _nFlightT = Math.Min(1f, _nFlightT + dt * 1.15f);
            }
            if (_kind == MinigameKind.LunchHoops)
            {
                _hoopOffset = Mathf.Sin(_animTime * (1.8f + _host.Profile.DomainSkill * 0.015f)) * 0.08f;
                if (_shotActive && _shotT < 1f) _shotT = Math.Min(1f, _shotT + dt * 1.6f);
            }

            _stage.MarkDirtyRepaint();
        }

        void StepPens(float dt)
        {
            _penSimTimer = Math.Max(0f, _penSimTimer - dt);
            _pPenPos += _pPenVel * dt;
            _nPenPos += _nPenVel * dt;
            _pPenVel *= 0.92f;
            _nPenVel *= 0.92f;
            if (Vector2.Distance(_pPenPos, _nPenPos) >= 0.11f) return;
            // ชนแล้วกระเด็นแรงพอจะหลุดขอบโต๊ะ (ส่วนที่เลยขอบเวทีถูกตัดด้วย overflow: hidden)
            if (_pHitAllowed && _pPenVel.magnitude > 0.08f)
            {
                _pHitAllowed = false;
                Vector2 push = (_nPenPos - _pPenPos).normalized;
                if (push.sqrMagnitude < 0.01f) push = Vector2.right;
                _nPenVel = push * Mathf.Max(2.6f, _pPenVel.magnitude * 1.35f);
                _pPenVel *= 0.25f;
            }
            else if (_nHitAllowed && _nPenVel.magnitude > 0.08f)
            {
                _nHitAllowed = false;
                Vector2 push = (_pPenPos - _nPenPos).normalized;
                if (push.sqrMagnitude < 0.01f) push = Vector2.left;
                _pPenVel = push * Mathf.Max(2.6f, _nPenVel.magnitude * 1.35f);
                _nPenVel *= 0.25f;
            }
        }

        void UpdateRally(float dt)
        {
            if (_serving) return;
            if (!_inputActive && _pendingWinner == 0) return;
            float speed = _ballSpeed * (_smashIncoming ? RallyHardSpeed : 1.0f);
            _ballT += _ballDir * speed * dt;

            // ลูกที่จบแล้ว: ปล่อยวิ่งหลุดสนามให้เห็นก่อนค่อยให้แต้ม
            if (_pendingWinner != 0)
            {
                if (_ballT > 1.14f || _ballT < -0.14f)
                {
                    int w = _pendingWinner;
                    _pendingWinner = 0;
                    AwardRallyPoint(w > 0);
                }
                return;
            }

            if (_ballDir > 0 && _ballT >= 1.02f)
            {
                // ผู้เล่นรับไม่ทัน: ลูกเลยแร็กเก็ตออกไปแล้ว NPC ได้แต้ม
                EndRallyBall(-1);
            }
            else if (_ballDir < 0 && _ballT <= 0.08f)
            {
                // ลูกถึงฝั่ง NPC: โอกาสตีกลับขึ้นกับ Reflex ลดลงทีละน้อยตามจำนวนการโต้
                // ผู้เล่นตีเป๊ะทำให้รับยากขึ้น ตีเฉียดขอบโซนทำให้รับง่ายขึ้น
                var prof = _host.Profile;
                bool ping = _kind == MinigameKind.MarblePingPong;
                float npcSaveChance = Mathf.Clamp((ping ? 0.76f : 0.80f) + prof.Reflex * 0.0025f - _exchanges * 0.02f
                    - (_lastHitPerfect ? 0.10f : 0f) + (_lastHitEdge ? 0.08f : 0f), 0.30f, 0.95f);
                if (prof.Playstyle == NpcPlaystyle.Chaotic && _host.Rng.NextDouble() < 0.15) npcSaveChance -= 0.25f;

                if (_host.Rng.NextDouble() < npcSaveChance)
                {
                    _ballDir = 1;
                    _exchanges++;
                    _nSwingT = 1f;
                    // NPC ทุกคนตีลูกยากได้ตามฝีมือ (เร็วขึ้น โซนรับของลูกนั้นแคบลง) สายแข่งขันกับสายปั่นตีบ่อยกว่า
                    double hardChance = 0.10 + prof.Reflex * 0.002
                        + (prof.Playstyle == NpcPlaystyle.Competitive || prof.Playstyle == NpcPlaystyle.Bluffer ? 0.12 : 0.0);
                    _smashIncoming = _host.Rng.NextDouble() < hardChance;
                    _zoneMul = _smashIncoming ? RallyHardZone : 1f;
                    AccelerateRally();
                    if (_smashIncoming)
                        _host.Say(Loc.Get(ping ? "game.mg.pp.spin" : "game.mg.bad.smash"), NpcMoodFx.Smug);
                }
                else
                {
                    // NPC รับไม่ได้: ลูกเลยแร็กเก็ต NPC ออกไป ผู้เล่นได้แต้ม
                    _nSwingT = 0.6f;
                    EndRallyBall(1);
                }
            }
        }

        /// <summary>ลูกนี้ตัดสินแล้ว ปิดปุ่มแล้วรอให้ลูกหลุดสนามก่อนให้แต้ม</summary>
        void EndRallyBall(int winner)
        {
            _inputActive = false;
            _actionBtn.SetEnabled(false);
            _pendingWinner = winner;
        }

        void AwardRallyPoint(bool playerWon)
        {
            if (playerWon)
            {
                _pScore++;
                _infoLabel.text = Loc.Get("game.mg.rally.player_pt");
                _host.Say(MinigameNpcBrain.Line(_host.Profile, "behind", Nick), NpcMoodFx.Shocked);
            }
            else
            {
                _nScore++;
                _infoLabel.text = Loc.Get("game.mg.rally.npc_pt");
                _host.Say(MinigameNpcBrain.Line(_host.Profile, "lead", Nick), NpcMoodFx.Smug);
            }
            UpdateScoreHeader();
            Later(NextRoundMs, () =>
            {
                if (_pScore >= _maxRounds || _nScore >= _maxRounds)
                {
                    FinishGame();
                    return;
                }
                if (!_dilemmaShown && (_pScore + _nScore) >= 4)
                {
                    TriggerDilemma(StartRound);
                    return;
                }
                StartRound();
            });
        }

        /// <summary>โซนรับของลูกที่กำลังวิ่งมา (แคบลงตามการโต้ และแคบลงอีกถ้าเป็นลูกยากของ NPC)</summary>
        float RallyHalf() => Mathf.Max(RallyMinHalf, _zoneHalf) * _zoneMul;

        /// <summary>ลูกเร็วขึ้นทุกครั้งที่มีคนตี ทั้งผู้เล่นและ NPC</summary>
        void AccelerateRally()
        {
            bool ping = _kind == MinigameKind.MarblePingPong;
            _ballSpeed = Mathf.Min(ping ? 1.7f : 1.45f, _ballSpeed + (ping ? 0.05f : 0.04f));
        }

        // =================== ปุ่มของผู้เล่น ===================

        void OnActionPressed()
        {
            if (!_inputActive || _paused || _disposed || _npcTurn) return;

            switch (_kind)
            {
                case MinigameKind.RubberJump: HandleRubberJump(); break;
                case MinigameKind.PenBattle: HandlePenBattle(); break;
                case MinigameKind.PaperPlane: HandlePaperPlane(); break;
                case MinigameKind.Badminton:
                case MinigameKind.MarblePingPong: HandleRallyHit(); break;
                case MinigameKind.LunchHoops: HandleHoopsShot(); break;
            }
        }

        // ---- กระโดดยาง: เรากระโดด → ผล → NPC กระโดด → ผล ----
        void HandleRubberJump()
        {
            _inputActive = false;
            _showBar = false;
            _actionBtn.SetEnabled(false);
            float dist = Mathf.Abs(_cursor - _zoneCenter);
            bool gold = dist <= _goldHalf;
            bool ok = dist <= _zoneHalf;
            _pJumpOk = ok;
            _pJumpT = 0.01f;

            Later(650, () =>
            {
                if (ok) _pScore++;
                _infoLabel.text = Loc.Get(gold ? "game.mg.rj.you_perfect" : ok ? "game.mg.rj.you_ok" : "game.mg.rj.you_fail");
                _host.Say(MinigameNpcBrain.Line(_host.Profile, ok ? "behind" : "lead", Nick), ok ? NpcMoodFx.Shocked : NpcMoodFx.Happy);
                UpdateScoreHeader();

                Later(ShowResultMs, () =>
                {
                    BeginNpcTurn();
                    Later(NpcThinkMs, () =>
                    {
                        bool npcOk = _host.Rng.NextDouble() < Mathf.Clamp(0.45f + _host.Profile.Reflex * 0.0055f - (_round - 1) * 0.08f, 0.20f, 0.92f);
                        _nJumpOk = npcOk;
                        _nJumpT = 0.01f;
                        Later(650, () =>
                        {
                            if (npcOk) _nScore++;
                            _infoLabel.text = Loc.Format(npcOk ? "game.mg.rj.npc_ok" : "game.mg.rj.npc_fail", Nick);
                            _host.Say(MinigameNpcBrain.Line(_host.Profile, npcOk ? "lead" : "behind", Nick), npcOk ? NpcMoodFx.Smug : NpcMoodFx.Flustered);
                            UpdateScoreHeader();
                            ScheduleNextRound(NextRoundMs);
                        });
                    });
                });
            });
        }

        // ---- ดีดปากกา: เล็ง → แรง → ปากกาเราวิ่ง → ถ้าไม่โดน ถึงตา NPC ดีดบ้าง ----
        void HandlePenBattle()
        {
            if (_subStep == 0)
            {
                _lockedAngleNorm = _cursor;
                _subStep = 1;
                _cursor = 0.1f;
                _cursorDir = 1f;
                _zoneCenter = 0.72f;
                _zoneHalf = 0.18f;
                _goldHalf = 0.07f;
                _showBar = true; // ขั้นแรงดีดใช้เกจ
                _infoLabel.text = Loc.Get("game.mg.pen.power_hint");
                _actionBtn.text = ActionButtonText();
                return;
            }

            _inputActive = false;
            _showBar = false;
            _actionBtn.SetEnabled(false);
            _subStep = 2;

            float aimErr = Mathf.Abs(_lockedAngleNorm - _nPenPos.y);
            float aimTol = Mathf.Clamp(0.15f - _host.Profile.DomainSkill / 100f * 0.03f, 0.09f, 0.20f)
                + ((_host.Profile.Playstyle == NpcPlaystyle.Gentle || _host.Profile.IsRomanticOrWarm) ? 0.04f : 0f);
            float powerQuality = 1f - Mathf.Clamp01(Mathf.Abs(_cursor - 0.72f) / 0.55f);
            bool playerKnock = aimErr <= aimTol && powerQuality >= 0.45f;

            // ดีดโดน: พุ่งเข้าหาปากกา NPC แรงพอชน · ดีดพลาด: พุ่งไปตามทิศที่เล็งแต่หยุดก่อนถึง
            float spd = 0.75f + _cursor * 1.15f;
            Vector2 dir;
            if (playerKnock)
            {
                dir = (_nPenPos - _pPenPos).normalized;
                spd = Mathf.Max(spd, 1.6f);
            }
            else
            {
                dir = (new Vector2(0.74f, _lockedAngleNorm) - _pPenPos).normalized;
                spd = Mathf.Min(spd, 1.0f);
            }
            _pPenVel = dir * spd;
            _pHitAllowed = playerKnock;
            _penSimTimer = 1.0f;

            Later(1000, () =>
            {
                if (playerKnock)
                {
                    _pScore++;
                    _infoLabel.text = Loc.Get("game.mg.pen.player_ko");
                    _host.Say(MinigameNpcBrain.Line(_host.Profile, "behind", Nick), NpcMoodFx.Shocked);
                    UpdateScoreHeader();
                    ScheduleNextRound(NextRoundMs);
                    return;
                }

                _infoLabel.text = Loc.Get("game.mg.pen.miss");
                Later(ShowResultMs, () =>
                {
                    BeginNpcTurn();
                    _subStep = 3;
                    bool npcKnock = _host.Rng.NextDouble() < Mathf.Clamp(0.30f + _host.Profile.DomainSkill * 0.0055f, 0.20f, 0.85f);
                    // NPC เล็งให้เห็นก่อน: โดนเล็งตรงปากกาเรา พลาดเล็งเฉ
                    float off = npcKnock ? 0f : (_host.Rng.NextDouble() < 0.5 ? -0.26f : 0.26f);
                    _npcAimY = Mathf.Clamp(_pPenPos.y + off, 0.05f, 0.95f);
                    Later(NpcThinkMs + 200, () =>
                    {
                        Vector2 target = new Vector2(_pPenPos.x, _npcAimY);
                        Vector2 d = target - _nPenPos;
                        _nPenVel = (d.sqrMagnitude < 0.0001f ? Vector2.left : d.normalized) * (npcKnock ? 1.9f : 0.9f);
                        _nHitAllowed = npcKnock;
                        _npcAimY = -1f;
                        _penSimTimer = 1.0f;
                        Later(1000, () =>
                        {
                            if (npcKnock)
                            {
                                _nScore++;
                                _infoLabel.text = Loc.Format("game.mg.pen.npc_ko", Nick);
                                _host.Say(MinigameNpcBrain.Line(_host.Profile, "lead", Nick), NpcMoodFx.Smug);
                            }
                            else
                            {
                                _infoLabel.text = Loc.Format("game.mg.pen.npc_miss", Nick);
                                _host.Say(Loc.Get("game.mg.pen.draw_line"), NpcMoodFx.Flustered);
                            }
                            UpdateScoreHeader();
                            ScheduleNextRound(NextRoundMs);
                        });
                    });
                });
            });
        }

        // ---- จรวดกระดาษ: เล็งองศา → แรง → จรวดเราร่อน → ระยะ → จรวด NPC ร่อน → เทียบระยะ ----
        void HandlePaperPlane()
        {
            if (_subStep == 0)
            {
                _lockedAngleNorm = _cursor;
                _subStep = 1;
                _cursor = 0.1f;
                _cursorDir = 1f;
                _zoneCenter = 0.70f;
                _zoneHalf = 0.16f;
                _goldHalf = 0.06f;
                _infoLabel.text = Loc.Get("game.mg.plane.power_hint");
                _actionBtn.text = ActionButtonText();
                return;
            }

            _inputActive = false;
            _showBar = false;
            _actionBtn.SetEnabled(false);
            _subStep = 2;

            float idealAngle = Mathf.Clamp(0.50f - _wind * 0.16f, 0.25f, 0.75f);
            float angleAcc = 1f - Mathf.Clamp01(Mathf.Abs(_lockedAngleNorm - idealAngle) / 0.48f);
            float powerAcc = 1f - Mathf.Clamp01(Mathf.Abs(_cursor - 0.70f) / 0.55f);
            _pDistM = Mathf.Clamp(6f + (angleAcc * 0.55f + powerAcc * 0.45f) * 18f + _wind * 3.2f, 4f, 28f);
            _pFlightT = 0.01f;

            Later(1000, () =>
            {
                _infoLabel.text = Loc.Format("game.mg.plane.you_dist", Mathf.RoundToInt(_pDistM));
                Later(ShowResultMs, () =>
                {
                    BeginNpcTurn();
                    Later(NpcThinkMs, () =>
                    {
                        float npcSkill = _host.Profile.DomainSkill / 100f;
                        float npcNoise = (float)(_host.Rng.NextDouble() * 6.0 - 3.0);
                        _nDistM = Mathf.Clamp(9f + npcSkill * 13.5f + _wind * 2.5f + npcNoise, 5f, 27f);
                        _nFlightT = 0.01f;
                        Later(1000, () =>
                        {
                            if (_pDistM > _pBestDist) _pBestDist = _pDistM;
                            if (_nDistM > _nBestDist) _nBestDist = _nDistM;
                            bool pWin = _pDistM >= _nDistM;
                            if (pWin) _pScore++; else _nScore++;
                            _infoLabel.text = Loc.Format("game.mg.plane.result", Mathf.RoundToInt(_pDistM), Mathf.RoundToInt(_nDistM));
                            _host.Say(MinigameNpcBrain.Line(_host.Profile, pWin ? "behind" : "lead", Nick), pWin ? NpcMoodFx.Shocked : NpcMoodFx.Smug);
                            UpdateScoreHeader();
                            ScheduleNextRound(NextRoundMs + 300);
                        });
                    });
                });
            });
        }

        // ---- แบด/ปิงปอง: ตีตอนลูกเข้าโซน ----
        void HandleRallyHit()
        {
            if (_serving || _pendingWinner != 0) return;
            if (_ballDir < 0) return; // รอลูกวิ่งกลับมาหาเราก่อน
            // แตะซ้ำตอนลูกยังอยู่ครึ่งสนามฝั่ง NPC ไม่นับเป็นตีวืด (กันนิ้วเบิ้ลบนมือถือ)
            if (_ballT < 0.45f) return;
            _pSwingT = 1f;
            float half = RallyHalf();
            float err = Mathf.Abs(_ballT - _zoneCenter);
            if (err <= half)
            {
                bool perfect = err <= half * RallyGoldK;
                _lastHitPerfect = perfect;
                _lastHitEdge = err > half * 0.7f;
                _ballDir = -1;
                _smashIncoming = perfect;
                _zoneMul = 1f;
                _zoneHalf = Mathf.Max(RallyMinHalf, _zoneHalf * RallyShrink);
                AccelerateRally();
                _infoLabel.text = perfect ? Loc.Get("game.mg.hit.smash") : Loc.Get("game.mg.hit.return");
                if (perfect) _host.Say(Loc.Get("game.mg.rally.whoa"), NpcMoodFx.Shocked);
            }
            else
            {
                // ตีวืด: แร็กเก็ตเหวี่ยงลม ลูกวิ่งเลยไป
                _infoLabel.text = Loc.Get("game.mg.hit.miss");
                EndRallyBall(-1);
            }
        }

        // ---- บาส: เราชู้ต → ผล → NPC ชู้ต → ผล ----
        void HandleHoopsShot()
        {
            _inputActive = false;
            _showBar = false;
            _actionBtn.SetEnabled(false);
            float err = Mathf.Abs(_cursor - EffectiveZoneCenter());
            bool made = err <= _zoneHalf;
            bool swish = err <= _goldHalf;

            _shooterNpc = false;
            _shotMade = made;
            _shotActive = true;
            _shotT = 0.02f;
            _shotArcH = swish ? 0.34f : 0.28f;

            Later(750, () =>
            {
                if (made) _pScore++;
                _infoLabel.text = swish ? Loc.Get("game.mg.hoops.swish") : made ? Loc.Get("game.mg.hoops.in") : Loc.Get("game.mg.hoops.miss");
                _host.Say(MinigameNpcBrain.Line(_host.Profile, made ? "behind" : "lead", Nick), made ? NpcMoodFx.Shocked : NpcMoodFx.Happy);
                UpdateScoreHeader();

                Later(ShowResultMs, () =>
                {
                    BeginNpcTurn();
                    _shotActive = false;
                    _shooterNpc = true;
                    Later(NpcThinkMs, () =>
                    {
                        bool npcMade = _host.Rng.NextDouble() < Mathf.Clamp(0.32f + _host.Profile.Reflex * 0.0056f, 0.22f, 0.88f);
                        _shotMade = npcMade;
                        _shotActive = true;
                        _shotT = 0.02f;
                        _shotArcH = 0.30f;
                        Later(750, () =>
                        {
                            if (npcMade) _nScore++;
                            _infoLabel.text = Loc.Format(npcMade ? "game.mg.hoops.npc_in" : "game.mg.hoops.npc_miss", Nick);
                            _host.Say(MinigameNpcBrain.Line(_host.Profile, npcMade ? "lead" : "behind", Nick), npcMade ? NpcMoodFx.Smug : NpcMoodFx.Flustered);
                            UpdateScoreHeader();
                            ScheduleNextRound(NextRoundMs);
                        });
                    });
                });
            });
        }

        void ScheduleNextRound(int delayMs)
        {
            Later(delayMs, () =>
            {
                if (_round >= _maxRounds)
                {
                    FinishGame();
                    return;
                }
                if (!_dilemmaShown && _round == Math.Max(1, _maxRounds / 2))
                {
                    TriggerDilemma(StartRound);
                    return;
                }
                StartRound();
            });
        }

        void TriggerDilemma(Action onResume)
        {
            _dilemmaShown = true;
            _paused = true;
            var dil = MinigameNpcBrain.BuildMidGameDilemma(_host.Profile, _kind, Nick);
            _host.ShowDilemma(dil, idx =>
            {
                if (_disposed) return;
                _extraClose += dil.CloseDelta[idx];
                _extraTrust += dil.TrustDelta[idx];
                _extraRespect += dil.RespectDelta[idx];
                _extraHappy += dil.HappyDelta[idx];
                onResume();
            });
        }

        void FinishGame()
        {
            bool win = _pScore > _nScore;
            bool draw = _pScore == _nScore;
            _host.Complete(new MinigameResult
            {
                Kind = _kind,
                NpcMercy = _kind == MinigameKind.RubberJump && _ropeLowered,
                Outcome = win ? MinigameOutcome.Win : draw ? MinigameOutcome.Draw : MinigameOutcome.Loss,
                PlayerScore = _pScore,
                NpcScore = _nScore,
                RollBonus = win ? 24 : draw ? 14 : 7,
                ExtraClose = _extraClose + (win ? 2 : 1),
                ExtraTrust = _extraTrust + 1,
                ExtraRespect = _extraRespect + (win ? 2 : 0),
                ExtraHappy = _extraHappy + (win ? 3 : 1),
                HighlightText = Loc.Format(win ? "game.mg.act.hi_win" : draw ? "game.mg.act.hi_draw" : "game.mg.act.hi_lose",
                    Nick, Loc.Get("game.soc.act." + _host.Activity.Id), _pScore, _nScore),
            });
        }

        // =================== วาดเวที ===================

        void DrawStage(Painter2D p, Rect r)
        {
            switch (_kind)
            {
                case MinigameKind.RubberJump: DrawRubberJump(p, r); break;
                case MinigameKind.PenBattle: DrawPenBattle(p, r); break;
                case MinigameKind.PaperPlane: DrawPaperPlaneScene(p, r); break;
                case MinigameKind.Badminton: DrawRallyCourt(p, r, isPingPong: false); break;
                case MinigameKind.MarblePingPong: DrawRallyCourt(p, r, isPingPong: true); break;
                case MinigameKind.LunchHoops: DrawHoopsScene(p, r); break;
            }
        }

        /// <summary>จุดกึ่งกลางโซนที่ใช้ตัดสินจริง (บาส: เลื่อนตามห่วงที่ขยับ) ใช้ทั้งตอนวาดและตอนตัดสินให้ตรงกัน</summary>
        float EffectiveZoneCenter() => _kind == MinigameKind.LunchHoops
            ? Mathf.Clamp(_zoneCenter + _hoopOffset * 0.6f, 0.25f, 0.75f)
            : _zoneCenter;

        void DrawTimingBar(Painter2D p, Rect r, float y)
        {
            if (!_showBar) return;
            float zc = EffectiveZoneCenter();
            float bx = 18f, bw = r.width - 36f, bh = 16f;
            MinigameVisuals.FillRoundRect(p, bx, y, bw, bh, 8f, MinigameVisuals.Track);

            float gx = bx + Mathf.Clamp01(zc - _zoneHalf) * bw;
            float gw = (Mathf.Clamp01(zc + _zoneHalf) - Mathf.Clamp01(zc - _zoneHalf)) * bw;
            MinigameVisuals.FillRoundRect(p, gx, y, gw, bh, 6f, MinigameVisuals.Green);

            float px = bx + Mathf.Clamp01(zc - _goldHalf) * bw;
            float pw = (Mathf.Clamp01(zc + _goldHalf) - Mathf.Clamp01(zc - _goldHalf)) * bw;
            MinigameVisuals.FillRoundRect(p, px, y, pw, bh, 5f, MinigameVisuals.GreenDark);

            float cx = bx + Mathf.Clamp01(_cursor) * bw;
            MinigameVisuals.FillRoundRect(p, cx - 4.5f, y - 4f, 9f, bh + 8f, 4.5f, MinigameVisuals.Ink);
        }

        /// <summary>จุดบอกตาเหนือหัวคนที่กำลังเล่น (สีประจำฝั่ง)</summary>
        static void DrawTurnDot(Painter2D p, Vector2 at, bool npc)
        {
            MinigameVisuals.FillCircle(p, at, 6f, npc ? MinigameVisuals.NpcCoral : MinigameVisuals.PlayerBlue);
        }

        void DrawRubberJump(Painter2D p, Rect r)
        {
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.SkyBg);
            float groundY = r.height * 0.70f;
            MinigameVisuals.FillRoundRect(p, 0f, groundY, r.width, r.height - groundY, 12f, MinigameVisuals.GrassLight);

            float ropeHeight = 14f + (_round - 1) * 14f - (_ropeLowered ? 10f : 0f);
            float ropeY = groundY - ropeHeight;
            float sway = Mathf.Sin(_animTime * 5f) * 5f;

            // เสาซ้ายขวา + ยางเส้นเดียวพาดกลาง (ทั้งสองคนกระโดดข้ามเส้นเดียวกัน)
            MinigameVisuals.FillRoundRect(p, 20f, groundY - 64f, 8f, 66f, 4f, MinigameVisuals.WoodDark);
            MinigameVisuals.FillRoundRect(p, r.width - 28f, groundY - 64f, 8f, 66f, 4f, MinigameVisuals.WoodDark);
            var leftP = new Vector2(24f, ropeY);
            var midP = new Vector2(r.width * 0.5f, ropeY + sway);
            var rightP = new Vector2(r.width - 24f, ropeY);
            MinigameVisuals.FillPill(p, leftP, midP, 5f, MinigameVisuals.Hex(0x525866));
            MinigameVisuals.FillPill(p, midP, rightP, 5f, MinigameVisuals.Hex(0x525866));

            // ผู้เล่น (ซ้าย) กับ NPC (ขวา) กระโดดทีละคน
            float Arc(float t, bool ok) => t > 0f && t < 1f ? Mathf.Sin(t * Mathf.PI) * (ok ? ropeHeight + 26f : ropeHeight * 0.45f) : 0f;
            var pFeet = new Vector2(r.width * 0.36f, groundY - Arc(_pJumpT, _pJumpOk));
            var nFeet = new Vector2(r.width * 0.64f, groundY - Arc(_nJumpT, _nJumpOk));
            MinigameVisuals.DrawMiniChibi(p, pFeet, 0.95f, MinigameVisuals.PlayerBlue, MinigameVisuals.Ink, _pJumpT > 0.1f && _pJumpT < 0.9f);
            MinigameVisuals.DrawMiniChibi(p, nFeet, 0.95f, MinigameVisuals.NpcCoral, MinigameVisuals.Ink, _nJumpT > 0.1f && _nJumpT < 0.9f);
            DrawTurnDot(p, (_npcTurn ? nFeet : pFeet) + new Vector2(0f, -70f), _npcTurn);

            DrawTimingBar(p, r, r.height - 26f);
        }

        void DrawPenBattle(Painter2D p, Rect r)
        {
            // โต๊ะเรียนมองจากด้านบน (เวทีทั้งหมด ไม่มีเกจด้านล่างตอนเล็ง)
            float deskBottom = _showBar ? r.height - 40f : r.height - 12f;
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.WoodBorder);
            MinigameVisuals.FillRoundRect(p, 12f, 12f, r.width - 24f, deskBottom - 12f, 12f, MinigameVisuals.WoodLight);
            float deskH = deskBottom - 12f;
            Vector2 ToPx(Vector2 n) => new Vector2(12f + n.x * (r.width - 24f), 12f + n.y * deskH);

            var pPos = ToPx(_pPenPos);
            var nPos = ToPx(_nPenPos);

            if (_subStep <= 1)
            {
                // ช่องเป้าที่ต้องเล็งให้ถึง (แถบมิ้นต์จาง ๆ รอบปากกา NPC) + เส้นเล็งที่กวาดขึ้นลง
                float tolPx = _zoneHalf * deskH;
                if (_subStep == 0)
                {
                    float aimTol = Mathf.Clamp(0.15f - _host.Profile.DomainSkill / 100f * 0.03f, 0.09f, 0.20f)
                        + ((_host.Profile.Playstyle == NpcPlaystyle.Gentle || _host.Profile.IsRomanticOrWarm) ? 0.04f : 0f);
                    tolPx = aimTol * deskH;
                }
                if (_subStep == 0)
                    MinigameVisuals.FillRoundRect(p, nPos.x - 22f, nPos.y - tolPx, 44f, tolPx * 2f, 12f, MinigameVisuals.Hex(0x00DB66, 0.25f));
                float aimY = 12f + (_subStep == 0 ? _cursor : _lockedAngleNorm) * deskH;
                var aimEnd = new Vector2(nPos.x, aimY);
                MinigameVisuals.FillPill(p, pPos, aimEnd, 4f, MinigameVisuals.Hex(0x00803C, 0.45f));
                MinigameVisuals.FillCircle(p, aimEnd, 7f, MinigameVisuals.PlayerBlue);
            }
            if (_npcAimY >= 0f)
            {
                var aimEnd = ToPx(new Vector2(_pPenPos.x, _npcAimY));
                MinigameVisuals.FillPill(p, nPos, aimEnd, 4f, MinigameVisuals.Hex(0x0F172A, 0.35f));
                MinigameVisuals.FillCircle(p, aimEnd, 7f, MinigameVisuals.NpcCoral);
            }

            MinigameVisuals.DrawPen(p, pPos, 0f, 60f, MinigameVisuals.PlayerBlue, MinigameVisuals.PlayerBlueDark);
            MinigameVisuals.DrawPen(p, nPos, Mathf.PI, 60f, MinigameVisuals.NpcCoral, MinigameVisuals.NpcCoralDark);
            DrawTurnDot(p, (_npcTurn ? nPos : pPos) + new Vector2(0f, -18f), _npcTurn);

            DrawTimingBar(p, r, r.height - 28f);
        }

        void DrawPaperPlaneScene(Painter2D p, Rect r)
        {
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.SkyBg);
            float groundY = r.height * 0.70f;
            MinigameVisuals.FillRoundRect(p, 0f, groundY, r.width, r.height - groundY, 12f, MinigameVisuals.GrassLight);

            // ลูกศรลมด้านบน: ชี้ขวา = ลมส่ง ชี้ซ้าย = ลมต้าน ยาวตามความแรง
            float wx = r.width * 0.5f;
            float wLen = Mathf.Clamp(Mathf.Abs(_wind) * 50f, 14f, 50f) * (_wind >= 0 ? 1f : -1f);
            var wA = new Vector2(wx - wLen * 0.5f, 20f);
            var wB = new Vector2(wx + wLen * 0.5f, 20f);
            MinigameVisuals.FillPill(p, wA, wB, 5f, MinigameVisuals.Hex(0x525866));
            float hd = _wind >= 0 ? 1f : -1f;
            MinigameVisuals.FillPoly(p, MinigameVisuals.Hex(0x525866), wB + new Vector2(6f * hd, 0f), wB + new Vector2(-4f * hd, -7f), wB + new Vector2(-4f * hd, 7f));

            float startX = 28f, maxSpan = r.width - 56f;
            float pEndX = startX + Mathf.Clamp01(_pDistM / 28f) * maxSpan;
            float nEndX = startX + Mathf.Clamp01(_nDistM / 28f) * maxSpan;

            void Plane(float t, float endX, bool npc, float lift)
            {
                Color body = npc ? MinigameVisuals.NpcCoral : MinigameVisuals.PlayerBlue;
                Color wing = npc ? MinigameVisuals.NpcCoralDark : MinigameVisuals.PlayerBlueDark;
                if (t >= 0.98f)
                {
                    // ลงแล้ว: ธงปักจุดที่ร่อนถึง
                    MinigameVisuals.FillPill(p, new Vector2(endX, groundY), new Vector2(endX, groundY - 22f), 3.5f, wing);
                    MinigameVisuals.FillPoly(p, body, new Vector2(endX, groundY - 22f), new Vector2(endX + 14f, groundY - 17f), new Vector2(endX, groundY - 12f));
                    return;
                }
                float x = Mathf.Lerp(startX, endX, t);
                float y = groundY - 24f - Mathf.Sin(t * Mathf.PI) * lift;
                MinigameVisuals.DrawPaperPlane(p, new Vector2(x, y), -0.35f + t * 0.7f, 16f, body, wing);
            }

            // จรวดผู้เล่น: รอปล่อย (เอียงตามองศาที่กำลังเล็ง) หรือกำลังร่อน/ลงแล้ว
            if (_pFlightT > 0f) Plane(_pFlightT, pEndX, false, 58f);
            else
            {
                float previewAng = -0.15f - (_subStep == 0 ? _cursor : _lockedAngleNorm) * 0.75f;
                MinigameVisuals.DrawPaperPlane(p, new Vector2(startX + 10f, groundY - 28f), previewAng, 18f, MinigameVisuals.PlayerBlue, MinigameVisuals.PlayerBlueDark);
            }
            // จรวด NPC: โผล่ตอนถึงตา NPC
            if (_nFlightT > 0f) Plane(_nFlightT, nEndX, true, 50f);
            else if (_npcTurn)
                MinigameVisuals.DrawPaperPlane(p, new Vector2(startX + 10f, groundY - 28f), -0.4f, 18f, MinigameVisuals.NpcCoral, MinigameVisuals.NpcCoralDark);

            DrawTimingBar(p, r, r.height - 24f);
        }

        void DrawRallyCourt(Painter2D p, Rect r, bool isPingPong)
        {
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.SkyBg);
            float floorY = r.height * 0.74f;
            MinigameVisuals.FillRoundRect(p, 0f, floorY, r.width, r.height - floorY, 12f, MinigameVisuals.Track);

            // เน็ตตรงกลาง
            float netH = isPingPong ? 22f : 44f;
            MinigameVisuals.FillRoundRect(p, r.width * 0.5f - 3f, floorY - netH, 6f, netH, 3f, MinigameVisuals.CourtLine);

            float xL = r.width * 0.12f, xR = r.width * 0.88f;
            float BallX(float t) => Mathf.LerpUnclamped(xL, xR, t);

            // โซนรับฝั่งขวา: แถบบนพื้นใต้ทางลูก บอกว่าต้องกดตอนลูกอยู่ช่วงไหน
            float half = RallyHalf();
            float zx0 = BallX(_zoneCenter - half), zx1 = BallX(Mathf.Min(1.02f, _zoneCenter + half));
            MinigameVisuals.FillRoundRect(p, zx0, floorY + 6f, zx1 - zx0, 12f, 6f, MinigameVisuals.Green);
            float gx0 = BallX(_zoneCenter - half * RallyGoldK), gx1 = BallX(_zoneCenter + half * RallyGoldK);
            MinigameVisuals.FillRoundRect(p, gx0, floorY + 6f, gx1 - gx0, 12f, 6f, MinigameVisuals.GreenDark);

            // แร็กเก็ต: เหวี่ยงเข้าหาลูกตอนตี
            void Racket(float x, float swing, bool npc)
            {
                float dir = npc ? 1f : -1f;
                var c = new Vector2(x + dir * swing * 14f, floorY - 34f - swing * 8f);
                Color col = npc ? MinigameVisuals.NpcCoral : MinigameVisuals.PlayerBlue;
                MinigameVisuals.FillPill(p, c + new Vector2(0f, 12f), c + new Vector2(-dir * 6f, 28f), 6f, MinigameVisuals.Ink);
                MinigameVisuals.FillCircle(p, c, 15f + swing * 3f, col);
            }
            Racket(xL, _nSwingT, true);
            Racket(xR, _pSwingT, false);

            // ลูก: ตอนเสิร์ฟค้างอยู่ที่แร็กเก็ต NPC
            float bt = _ballT;
            float bx = BallX(bt);
            float arcH = isPingPong ? 34f : 60f;
            float by = floorY - 30f - Mathf.Sin(Mathf.Clamp01(bt) * Mathf.PI) * arcH;
            if (_serving) { bx = xL + 20f; by = floorY - 46f + Mathf.Sin(_animTime * 6f) * 3f; }
            if (_smashIncoming && !_serving)
                MinigameVisuals.FillCircle(p, new Vector2(bx, by), 13f, MinigameVisuals.Hex(0xB3261E, 0.30f));
            MinigameVisuals.FillCircle(p, new Vector2(bx, by), isPingPong ? 7.5f : 9f, isPingPong ? MinigameVisuals.Hex(0xF97316) : MinigameVisuals.Ink);
        }

        void DrawHoopsScene(Painter2D p, Rect r)
        {
            MinigameVisuals.FillRoundRect(p, 0f, 0f, r.width, r.height, 18f, MinigameVisuals.SkyBg);
            float floorY = r.height * 0.74f;
            MinigameVisuals.FillRoundRect(p, 0f, floorY, r.width, r.height - floorY, 12f, MinigameVisuals.Track);

            // แป้นและห่วง (ขยับซ้ายขวาเบา ๆ)
            float hoopX = r.width * (0.78f + _hoopOffset * 0.5f);
            float hoopY = r.height * 0.30f;
            MinigameVisuals.FillRoundRect(p, hoopX + 16f, hoopY - 22f, 8f, 42f, 4f, MinigameVisuals.WoodDark);
            MinigameVisuals.FillRoundRect(p, hoopX + 22f, hoopY, 6f, floorY - hoopY, 3f, MinigameVisuals.Ink);
            MinigameVisuals.FillPill(p, new Vector2(hoopX - 16f, hoopY + 4f), new Vector2(hoopX + 16f, hoopY + 4f), 6f, MinigameVisuals.Ink);

            // ผู้เล่นกับ NPC ยืนเข้าแถว คนที่ถึงตาถือบอล
            var pFeet = new Vector2(r.width * 0.16f, floorY);
            var nFeet = new Vector2(r.width * 0.36f, floorY);
            var shooter = _shooterNpc ? nFeet : pFeet;
            MinigameVisuals.DrawMiniChibi(p, pFeet, 0.9f, MinigameVisuals.PlayerBlue, MinigameVisuals.Ink, !_shooterNpc && _shotActive);
            MinigameVisuals.DrawMiniChibi(p, nFeet, 0.9f, MinigameVisuals.NpcCoral, MinigameVisuals.Ink, _shooterNpc && _shotActive);
            DrawTurnDot(p, shooter + new Vector2(0f, -70f), _shooterNpc);

            Color ball = MinigameVisuals.Hex(0xF97316);
            if (_shotActive)
            {
                float endX = _shotMade ? hoopX : hoopX - 30f;
                float endY = _shotMade ? hoopY + 16f : hoopY - 10f;
                float bx = Mathf.Lerp(shooter.x + 14f, endX, _shotT);
                float by = Mathf.Lerp(shooter.y - 36f, endY, _shotT) - Mathf.Sin(_shotT * Mathf.PI) * (r.height * _shotArcH);
                MinigameVisuals.FillCircle(p, new Vector2(bx, by), 10f, ball);
            }
            else
            {
                MinigameVisuals.FillCircle(p, shooter + new Vector2(16f, -26f), 9f, ball);
            }

            DrawTimingBar(p, r, r.height - 24f);
        }
    }
}
