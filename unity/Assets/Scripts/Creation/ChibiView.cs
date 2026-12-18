using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// ตัวละครนักเรียนสไตล์ Cozy Flat Vector (ไร้เส้นขอบ + แสงเงาซ้อนชั้น) วาดด้วย Painter2D บนตาราง 200 x 200
    /// รองรับระบบ Animated Body แยกชั้น (หายใจอก-ไหล่, หัวขยับตามมีดีเลย์, เอียงหัว, ผมแกว่ง, กะพริบตานุ่ม 3 จังหวะ, สายตา, ปากพูด)
    /// และระบบสีหน้า Emotion 14 แบบสำหรับทั้งผู้เล่นและ NPC
    /// </summary>
    public class ChibiView : VisualElement
    {
        CharacterData _data;
        bool _headOnly;
        bool _animate = true;
        IVisualElementScheduledItem _anim;

        // ---------- Emotion & Reaction State ----------
        ChibiEmotion? _emotionOverride;
        ChibiEmotion? _reactionEmotion;
        float _reactionUntil;
        ChibiEmotion _prevEmotion = ChibiEmotion.Neutral;
        ChibiEmotion _targetEmotion = ChibiEmotion.Neutral;
        float _emotionBlend = 1f;
        float _reactionImpulse; // Spring pop impulse on sudden emotion change (e.g. Surprised / Excited)

        // ---------- Living Idle Animation State ----------
        float _phaseSeed;
        float _lastTickTime;
        float _animClock;
        bool _talking;
        float _talkOpen;

        // Smooth 3-stage blink (0 = open, 1 = fully closed) + occasional natural double-blink
        float _blinkAmount;
        float _blinkTimer;
        float _nextBlinkAt;
        bool _blinking;
        bool _doubleBlinkPending;

        // Subtle idle eye glance
        Vector2 _gazeCur;
        Vector2 _gazeTarget;
        float _nextGazeAt;

        // Deterministic QA / Preview overrides (null in normal gameplay)
        public float? DebugAnimTime { get; set; }
        public float? DebugBlinkAmount { get; set; }

        public bool HeadOnly
        {
            get => _headOnly;
            set
            {
                if (_headOnly == value) return;
                _headOnly = value;
                RestartTimerIfRunning();
            }
        }

        /// <summary>ภาพตัวอย่างทรงผมในช่องเลือก: ครอปกว้างพอเห็นทั้งทรง (จุกเหนือหัว เปียข้างหัว) ไม่ขยับ ไม่กะพริบ</summary>
        public bool HairTile { get; set; }

        /// <summary>Chest-up framing for the editor, profiles and dialogue.</summary>
        public bool ScenePortrait { get; set; }

        /// <summary>ภาพตัวอย่างส่วนใบหน้าในช่องเลือก: ซูมเข้าพื้นที่นี้ในตาราง 200 x 200 (ไม่ย่อตามส่วนสูง) · null = ไม่ซูม</summary>
        public Rect? Crop { get; set; }

        public bool Animate
        {
            get => _animate;
            set
            {
                if (_animate == value) return;
                _animate = value;
                SyncAnimation();
                MarkDirtyRepaint();
            }
        }

        /// <summary>เปิดอนิเมชันขยับปากพูดสำหรับฉากสนทนาในอนาคต</summary>
        public bool Talking
        {
            get => _talking;
            set
            {
                if (_talking == value) return;
                _talking = value;
                if (!value) _talkOpen = 0f;
                MarkDirtyRepaint();
            }
        }

        /// <summary>กำหนดเฟสเริ่มต้นของแอนิเมชันเองได้ (ค่าเริ่มต้นสุ่มอัตโนมัติให้แต่ละคนหายใจไม่พร้อมกัน)</summary>
        public float AnimPhaseOffset
        {
            get => _phaseSeed;
            set => _phaseSeed = value;
        }

        /// <summary>อารมณ์ที่แสดงอยู่ (หากไม่ตั้งค่าเองจะดึงจาก Data.emotion อัตโนมัติ)</summary>
        public ChibiEmotion Emotion
        {
            get => _reactionEmotion ?? _emotionOverride ?? (_data != null ? _data.emotion : ChibiEmotion.Neutral);
            set => SetEmotion(value, instant: !_animate || panel == null);
        }

        /// <summary>เปลี่ยนอารมณ์ตัวละครแบบลื่นไหล (หรือเปลี่ยนทันทีเมื่อ instant = true)</summary>
        public void SetEmotion(ChibiEmotion emotion, bool instant = false)
        {
            _emotionOverride = emotion;
            TransitionToEmotion(emotion, instant || !_animate || panel == null);
        }

        /// <summary>ล้างค่าอารมณ์ที่กำหนดเองเพื่อกลับไปใช้ Data.emotion ตามอารมณ์ในเกม</summary>
        public void ClearEmotionOverride(bool instant = false)
        {
            _emotionOverride = null;
            TransitionToEmotion(_data != null ? _data.emotion : ChibiEmotion.Neutral, instant || !_animate || panel == null);
        }

        /// <summary>เล่นรีแอคชันสีหน้าชั่วคราว (เช่น ตอบคำถามถูก/ผิด, โดนแซว, ตกใจ) แล้วค่อย ๆ กลับสู่อารมณ์เดิมอัตโนมัติ</summary>
        public void PlayReaction(ChibiEmotion emotion, float durationSec = 2.0f)
        {
            _reactionEmotion = emotion;
            _reactionUntil = Time.realtimeSinceStartup + Mathf.Max(0.3f, durationSec);
            _reactionImpulse = 1f;
            TransitionToEmotion(emotion, instant: !_animate || panel == null);
        }

        void TransitionToEmotion(ChibiEmotion next, bool instant)
        {
            if (next == _targetEmotion && (!instant || _emotionBlend >= 0.999f))
            {
                MarkDirtyRepaint();
                return;
            }
            if (instant)
            {
                _prevEmotion = next;
                _targetEmotion = next;
                _emotionBlend = 1f;
            }
            else
            {
                _prevEmotion = _emotionBlend > 0.5f ? _targetEmotion : _prevEmotion;
                _targetEmotion = next;
                _emotionBlend = 0f;
                if (next == ChibiEmotion.Surprised || next == ChibiEmotion.Excited || next == ChibiEmotion.Angry)
                    _reactionImpulse = Mathf.Max(_reactionImpulse, 0.85f);
            }
            MarkDirtyRepaint();
        }

        // Animation must never consume the game's random stream.
        static readonly System.Random MotionRandom = new System.Random();
        static float MotionRange(float low, float high) => Mathf.Lerp(low, high, (float)MotionRandom.NextDouble());

        public ChibiView()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            _phaseSeed = MotionRange(0f, Mathf.PI * 2f);
            float now = Time.realtimeSinceStartup;
            _lastTickTime = now;
            _nextBlinkAt = now + MotionRange(2.0f, 4.8f);
            _nextGazeAt = now + MotionRange(2.5f, 5.5f);
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                _lastTickTime = Time.realtimeSinceStartup;
                SyncAnimation();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => _anim?.Pause());
        }

        void SyncAnimation()
        {
            if (!_animate || panel == null || HairTile || Crop.HasValue)
            {
                _anim?.Pause();
                return;
            }
            int ms = _headOnly ? 50 : 33;
            if (_anim == null)
                _anim = schedule.Execute(Tick).Every(ms);
            else
                _anim.Resume();
        }

        void RestartTimerIfRunning()
        {
            if (_anim == null) return;
            _anim.Pause();
            _anim = null;
            SyncAnimation();
        }

        public CharacterData Data
        {
            get => _data;
            set
            {
                _data = value;
                if (!_emotionOverride.HasValue && !_reactionEmotion.HasValue)
                {
                    ChibiEmotion dataEmo = _data != null ? _data.emotion : ChibiEmotion.Neutral;
                    TransitionToEmotion(dataEmo, instant: !_animate || panel == null);
                }
                else
                {
                    MarkDirtyRepaint();
                }
            }
        }

        public void Redraw() => MarkDirtyRepaint();

        // อัปเดตการหายใจแยกชั้น กะพริบตา 3 จังหวะ สายตา การเปลี่ยนสีหน้า และปากพูด
        void Tick()
        {
            if (!_animate || panel == null || HairTile || Crop.HasValue) return;
            if (resolvedStyle.display == DisplayStyle.None || resolvedStyle.visibility == Visibility.Hidden) return;

            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - _lastTickTime, 0.001f, 0.1f);
            _lastTickTime = now;
            _animClock += dt;

            // Expire temporary reaction smoothly
            if (_reactionEmotion.HasValue && now >= _reactionUntil)
            {
                _reactionEmotion = null;
                ChibiEmotion baseEmo = _emotionOverride ?? (_data != null ? _data.emotion : ChibiEmotion.Neutral);
                TransitionToEmotion(baseEmo, instant: false);
            }
            else if (!_emotionOverride.HasValue && !_reactionEmotion.HasValue && _data != null && _data.emotion != _targetEmotion)
            {
                TransitionToEmotion(_data.emotion, instant: false);
            }

            // Smooth emotion morph (~0.18s)
            if (_emotionBlend < 1f)
                _emotionBlend = Mathf.Min(1f, _emotionBlend + dt / 0.18f);

            // Decay reaction startle impulse
            if (_reactionImpulse > 0.001f)
                _reactionImpulse *= Mathf.Exp(-dt * 7.5f);
            else
                _reactionImpulse = 0f;

            // Smooth 3-stage blink (close -> brief hold -> open) + occasional natural double-blink
            if (!_blinking && now >= _nextBlinkAt)
            {
                _blinking = true;
                _blinkTimer = 0f;
                if (!_doubleBlinkPending && MotionRandom.NextDouble() < 0.18f)
                    _doubleBlinkPending = true;
            }
            if (_blinking)
            {
                _blinkTimer += dt;
                const float closeDur = 0.055f;
                const float holdDur = 0.035f;
                const float openDur = 0.075f;
                float total = closeDur + holdDur + openDur;
                if (_blinkTimer < closeDur)
                    _blinkAmount = SmoothStep(_blinkTimer / closeDur);
                else if (_blinkTimer < closeDur + holdDur)
                    _blinkAmount = 1f;
                else if (_blinkTimer < total)
                    _blinkAmount = 1f - SmoothStep((_blinkTimer - closeDur - holdDur) / openDur);
                else
                {
                    _blinking = false;
                    _blinkAmount = 0f;
                    if (_doubleBlinkPending)
                    {
                        _doubleBlinkPending = false;
                        _nextBlinkAt = now + 0.14f;
                    }
                    else
                    {
                        _nextBlinkAt = now + MotionRange(2.8f, 5.4f);
                    }
                }
            }

            // Subtle idle living eye glance
            if (now >= _nextGazeAt)
            {
                if (MotionRandom.NextDouble() < 0.62f)
                    _gazeTarget = Vector2.zero; // Look cleanly at viewer most of the time
                else
                    _gazeTarget = new Vector2(MotionRange(-0.85f, 0.85f), MotionRange(-0.35f, 0.35f));
                _nextGazeAt = now + MotionRange(2.2f, 5.0f);
            }
            _gazeCur = Vector2.Lerp(_gazeCur, _gazeTarget, 1f - Mathf.Exp(-dt * 6f));

            // Procedural lip-sync mouth pulse when Talking = true
            if (_talking)
            {
                float wave = Mathf.Sin(_animClock * 17f) * 0.5f + Mathf.Sin(_animClock * 29f + 0.8f) * 0.3f + 0.5f;
                _talkOpen = Mathf.Clamp01(wave * 0.85f);
            }
            else
            {
                _talkOpen = Mathf.Lerp(_talkOpen, 0f, 1f - Mathf.Exp(-dt * 18f));
            }

            MarkDirtyRepaint();
        }

        static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // =====================================================================
        // Emotion Profile & Layered Body Animation Evaluation
        // =====================================================================

        enum MouthStyle
        {
            Default,
            HappySmile,
            ExcitedGrin,
            ConfidentGrin,
            SmugSmirk,
            ThinkingPurse,
            ShySmile,
            SurprisedO,
            NervousWave,
            AnnoyedFlat,
            AngryFrown,
            SadPout,
            CryingSob,
            TiredOpen,
        }

        struct EmotionProfile
        {
            public float eyeOpenScale;
            public float upperLidCover;   // 0..0.52 (skin cover over upper sclera)
            public float upperLidAngle;   // -1 = sad /\ , 0 = flat, +1 = angry \/
            public float lowerLidLift;    // 0..0.30 (cheerful Duchenne eye smile)
            public float irisScale;
            public float sparkleBoost;    // Excited star sparkle
            public float tearPool;        // Sad/Crying wet lower-lid gleam
            public float tearDrop;        // Crying teardrops on cheeks
            public float underEyeBag;     // Tired subtle fatigue shadow
            public float gazeBiasX, gazeBiasY;

            public float browDropL, browDropR;
            public float browTiltL, browTiltR; // + = angry \/ , - = sad /\
            public float browArchDelta;

            public float blushBoost;
            public float shyHash;         // Cute diagonal blush lines
            public float sweatDrop;       // Cozy flat sweat drop

            public float breathSpeed;
            public float breathAmp;
            public float shoulderOffset;  // - = raised/tense, + = slouched/drooped
            public float headDroopY;
            public float headTiltDeg;
            public float bounceAmp;
            public float shiverAmp;
            public MouthStyle mouth;
        }

        static EmotionProfile ProfileOf(ChibiEmotion e)
        {
            var p = new EmotionProfile
            {
                eyeOpenScale = 1f,
                irisScale = 1f,
                breathSpeed = 1.75f,
                breathAmp = 1f,
                mouth = MouthStyle.Default,
            };

            switch (e)
            {
                case ChibiEmotion.Neutral:
                    break;

                case ChibiEmotion.Happy:
                    p.eyeOpenScale = 1.04f;
                    p.lowerLidLift = 0.22f;
                    p.browDropL = -1.6f; p.browDropR = -1.6f;
                    p.browArchDelta = 1.2f;
                    p.blushBoost = 0.16f;
                    p.breathSpeed = 2.1f;
                    p.breathAmp = 1.15f;
                    p.bounceAmp = 0.7f;
                    p.mouth = MouthStyle.HappySmile;
                    break;

                case ChibiEmotion.Excited:
                    p.eyeOpenScale = 1.16f;
                    p.lowerLidLift = 0.24f;
                    p.irisScale = 1.06f;
                    p.sparkleBoost = 1f;
                    p.browDropL = -3.0f; p.browDropR = -3.0f;
                    p.browArchDelta = 1.8f;
                    p.blushBoost = 0.26f;
                    p.breathSpeed = 3.1f;
                    p.breathAmp = 1.35f;
                    p.shoulderOffset = -0.8f;
                    p.headDroopY = -0.7f;
                    p.bounceAmp = 1.5f;
                    p.mouth = MouthStyle.ExcitedGrin;
                    break;

                case ChibiEmotion.Confident:
                    p.eyeOpenScale = 1.05f;
                    p.browDropL = -0.6f; p.browDropR = -0.6f;
                    p.browTiltL = 2.0f; p.browTiltR = 2.0f;
                    p.browArchDelta = 0.8f;
                    p.breathSpeed = 2.2f;
                    p.breathAmp = 1.2f;
                    p.shoulderOffset = -1.0f;
                    p.headDroopY = -0.8f;
                    p.headTiltDeg = -1.2f;
                    p.mouth = MouthStyle.ConfidentGrin;
                    break;

                case ChibiEmotion.Smug:
                    p.eyeOpenScale = 0.92f;
                    p.upperLidCover = 0.26f;
                    p.gazeBiasX = -1.1f; p.gazeBiasY = -0.15f;
                    p.browDropL = 0.6f; p.browDropR = -2.4f;
                    p.browTiltL = 1.4f; p.browTiltR = -0.8f;
                    p.browArchDelta = 0.6f;
                    p.headDroopY = -0.5f;
                    p.headTiltDeg = 2.6f;
                    p.mouth = MouthStyle.SmugSmirk;
                    break;

                case ChibiEmotion.Thinking:
                    p.eyeOpenScale = 1.02f;
                    p.upperLidCover = 0f;
                    p.gazeBiasX = 1.75f; p.gazeBiasY = -1.25f;
                    p.browDropL = 0.4f; p.browDropR = -2.4f;
                    p.browTiltL = 0.6f; p.browTiltR = -0.6f;
                    p.browArchDelta = 0.6f;
                    p.breathSpeed = 1.5f;
                    p.headTiltDeg = -3.4f;
                    p.mouth = MouthStyle.ThinkingPurse;
                    break;

                case ChibiEmotion.Shy:
                    p.eyeOpenScale = 0.98f;
                    p.gazeBiasX = 1.15f; p.gazeBiasY = 0.65f;
                    p.browDropL = -1.0f; p.browDropR = -1.0f;
                    p.browTiltL = -2.2f; p.browTiltR = -2.2f;
                    p.blushBoost = 0.52f;
                    p.shyHash = 1f;
                    p.breathSpeed = 2.0f;
                    p.shoulderOffset = -0.4f;
                    p.headDroopY = 1.1f;
                    p.headTiltDeg = 3.6f;
                    p.mouth = MouthStyle.ShySmile;
                    break;

                case ChibiEmotion.Surprised:
                    p.eyeOpenScale = 1.24f;
                    p.irisScale = 0.78f;
                    p.browDropL = -4.2f; p.browDropR = -4.2f;
                    p.browArchDelta = 2.4f;
                    p.breathSpeed = 2.6f;
                    p.shoulderOffset = -1.4f;
                    p.headDroopY = -1.0f;
                    p.mouth = MouthStyle.SurprisedO;
                    break;

                case ChibiEmotion.Nervous:
                    p.eyeOpenScale = 1.06f;
                    p.irisScale = 0.86f;
                    p.gazeBiasX = -1.1f; p.gazeBiasY = 0.25f;
                    p.browDropL = -1.4f; p.browDropR = -1.4f;
                    p.browTiltL = -3.2f; p.browTiltR = -3.2f;
                    p.sweatDrop = 1f;
                    p.breathSpeed = 2.8f;
                    p.breathAmp = 0.9f;
                    p.shoulderOffset = -1.3f;
                    p.headDroopY = 0.8f;
                    p.shiverAmp = 0.45f;
                    p.mouth = MouthStyle.NervousWave;
                    break;

                case ChibiEmotion.Annoyed:
                    p.eyeOpenScale = 0.84f;
                    p.upperLidCover = 0.36f;
                    p.gazeBiasX = -0.7f;
                    p.browDropL = 2.0f; p.browDropR = 1.4f;
                    p.browTiltL = 1.6f; p.browTiltR = 0.8f;
                    p.browArchDelta = -1.4f;
                    p.breathSpeed = 1.6f;
                    p.headTiltDeg = -1.4f;
                    p.mouth = MouthStyle.AnnoyedFlat;
                    break;

                case ChibiEmotion.Angry:
                    p.eyeOpenScale = 0.98f;
                    p.upperLidCover = 0.22f;
                    p.upperLidAngle = 1f;
                    p.irisScale = 0.90f;
                    p.browDropL = 2.4f; p.browDropR = 2.4f;
                    p.browTiltL = 4.6f; p.browTiltR = 4.6f;
                    p.browArchDelta = -1.0f;
                    p.blushBoost = 0.20f;
                    p.breathSpeed = 3.0f;
                    p.breathAmp = 1.25f;
                    p.shoulderOffset = -1.1f;
                    p.headDroopY = 0.5f;
                    p.shiverAmp = 0.30f;
                    p.mouth = MouthStyle.AngryFrown;
                    break;

                case ChibiEmotion.Sad:
                    p.eyeOpenScale = 0.92f;
                    p.upperLidCover = 0.14f;
                    p.upperLidAngle = -0.85f;
                    p.tearPool = 0.38f;
                    p.gazeBiasY = 0.9f;
                    p.browDropL = -0.6f; p.browDropR = -0.6f;
                    p.browTiltL = -3.6f; p.browTiltR = -3.6f;
                    p.blushBoost = -0.22f;
                    p.breathSpeed = 1.25f;
                    p.breathAmp = 1.15f;
                    p.shoulderOffset = 1.8f;
                    p.headDroopY = 2.1f;
                    p.headTiltDeg = -1.5f;
                    p.mouth = MouthStyle.SadPout;
                    break;

                case ChibiEmotion.Crying:
                    p.eyeOpenScale = 0.96f;
                    p.upperLidCover = 0.16f;
                    p.upperLidAngle = -1f;
                    p.tearPool = 0.95f;
                    p.tearDrop = 1f;
                    p.gazeBiasY = 0.6f;
                    p.browDropL = -1.4f; p.browDropR = -1.4f;
                    p.browTiltL = -4.2f; p.browTiltR = -4.2f;
                    p.blushBoost = 0.18f;
                    p.breathSpeed = 2.4f;
                    p.breathAmp = 1.3f;
                    p.shoulderOffset = 1.6f;
                    p.headDroopY = 2.2f;
                    p.shiverAmp = 0.42f;
                    p.mouth = MouthStyle.CryingSob;
                    break;

                case ChibiEmotion.Tired:
                    p.eyeOpenScale = 0.80f;
                    p.upperLidCover = 0.46f;
                    p.upperLidAngle = -0.3f;
                    p.underEyeBag = 1f;
                    p.gazeBiasY = 0.5f;
                    p.browDropL = 1.6f; p.browDropR = 1.6f;
                    p.browTiltL = -1.4f; p.browTiltR = -1.4f;
                    p.browArchDelta = -1.2f;
                    p.blushBoost = -0.30f;
                    p.breathSpeed = 1.15f;
                    p.breathAmp = 1.35f;
                    p.shoulderOffset = 2.0f;
                    p.headDroopY = 1.9f;
                    p.headTiltDeg = 1.8f;
                    p.mouth = MouthStyle.TiredOpen;
                    break;
            }
            return p;
        }

        static EmotionProfile LerpProfile(EmotionProfile a, EmotionProfile b, float t)
        {
            if (t <= 0.001f) return a;
            if (t >= 0.999f) return b;
            float s = SmoothStep(t);
            return new EmotionProfile
            {
                eyeOpenScale = Mathf.Lerp(a.eyeOpenScale, b.eyeOpenScale, s),
                upperLidCover = Mathf.Lerp(a.upperLidCover, b.upperLidCover, s),
                upperLidAngle = Mathf.Lerp(a.upperLidAngle, b.upperLidAngle, s),
                lowerLidLift = Mathf.Lerp(a.lowerLidLift, b.lowerLidLift, s),
                irisScale = Mathf.Lerp(a.irisScale, b.irisScale, s),
                sparkleBoost = Mathf.Lerp(a.sparkleBoost, b.sparkleBoost, s),
                tearPool = Mathf.Lerp(a.tearPool, b.tearPool, s),
                tearDrop = Mathf.Lerp(a.tearDrop, b.tearDrop, s),
                underEyeBag = Mathf.Lerp(a.underEyeBag, b.underEyeBag, s),
                gazeBiasX = Mathf.Lerp(a.gazeBiasX, b.gazeBiasX, s),
                gazeBiasY = Mathf.Lerp(a.gazeBiasY, b.gazeBiasY, s),
                browDropL = Mathf.Lerp(a.browDropL, b.browDropL, s),
                browDropR = Mathf.Lerp(a.browDropR, b.browDropR, s),
                browTiltL = Mathf.Lerp(a.browTiltL, b.browTiltL, s),
                browTiltR = Mathf.Lerp(a.browTiltR, b.browTiltR, s),
                browArchDelta = Mathf.Lerp(a.browArchDelta, b.browArchDelta, s),
                blushBoost = Mathf.Lerp(a.blushBoost, b.blushBoost, s),
                shyHash = Mathf.Lerp(a.shyHash, b.shyHash, s),
                sweatDrop = Mathf.Lerp(a.sweatDrop, b.sweatDrop, s),
                breathSpeed = Mathf.Lerp(a.breathSpeed, b.breathSpeed, s),
                breathAmp = Mathf.Lerp(a.breathAmp, b.breathAmp, s),
                shoulderOffset = Mathf.Lerp(a.shoulderOffset, b.shoulderOffset, s),
                headDroopY = Mathf.Lerp(a.headDroopY, b.headDroopY, s),
                headTiltDeg = Mathf.Lerp(a.headTiltDeg, b.headTiltDeg, s),
                bounceAmp = Mathf.Lerp(a.bounceAmp, b.bounceAmp, s),
                shiverAmp = Mathf.Lerp(a.shiverAmp, b.shiverAmp, s),
                mouth = s < 0.5f ? a.mouth : b.mouth,
            };
        }

        struct AnimFrame
        {
            public float bodyRiseY;      // Shoulder/chest vertical breathing + posture
            public float chestExpand;    // Subtle chest horizontal breathing scale
            public float bodySwayX;      // Subtle torso idle sway
            public float headOffX;       // Head horizontal sway/shiver
            public float headOffY;       // Phase-lagged breathing follow-through + posture droop
            public float headTiltRad;    // Gentle head tilt around neck pivot (100, 140)
            public float hairSwayX;      // Secondary lag sway on hanging hair tips
            public float blink;          // 0..1 smooth blink closure
            public float gazeX, gazeY;   // Living eye offset + emotion gaze bias
            public float talkOpen;       // 0..1 procedural talking pulse
        }

        AnimFrame EvaluateAnim(EmotionProfile emo)
        {
            bool liveMotion = (_animate || DebugAnimTime.HasValue) && !HairTile && !Crop.HasValue;
            float motionScale = liveMotion ? (_headOnly ? 0.62f : 1.0f) : 0f;
            float t = DebugAnimTime ?? _animClock;
            float ph = t * emo.breathSpeed + _phaseSeed;

            // Natural human breathing wave (smooth inhale rise, relaxed exhale settle)
            float breathWave = Mathf.Sin(ph);
            float breathLag = Mathf.Sin(ph - 0.55f);   // Head follows chest with subtle lag
            float hairLag = Mathf.Sin(ph - 1.10f);     // Hanging hair follows head with extra lag
            float slowSway = Mathf.Sin(t * 0.78f + _phaseSeed * 1.37f);
            float bounce = emo.bounceAmp > 0f ? -Mathf.Abs(Mathf.Sin(ph * 1.15f)) * emo.bounceAmp : 0f;
            float shiver = emo.shiverAmp > 0f ? Mathf.Sin(t * 28f + _phaseSeed) * emo.shiverAmp : 0f;
            float popY = -_reactionImpulse * 3.2f;

            // Posture offsets apply even on static Emotion previews (so Sad slumps & Shy tilts cleanly!),
            // while cyclic breathing/sway/shiver scale by motionScale (0 on Crop/HairTile/static).
            float postureScale = (HairTile || Crop.HasValue) ? 0f : (_headOnly ? 0.65f : 1.0f);

            return new AnimFrame
            {
                bodyRiseY = (-breathWave * 1.45f * emo.breathAmp + bounce * 0.65f + popY * 0.75f) * motionScale
                    + emo.shoulderOffset * postureScale,
                chestExpand = (breathWave * 0.016f * emo.breathAmp) * motionScale,
                bodySwayX = (slowSway * 0.65f + shiver * 0.5f) * motionScale,
                headOffX = (slowSway * 0.95f + shiver) * motionScale,
                headOffY = (-breathLag * 1.25f * emo.breathAmp + bounce + popY) * motionScale
                    + emo.headDroopY * postureScale,
                headTiltRad = ((slowSway * 1.15f * motionScale) + emo.headTiltDeg * postureScale) * Mathf.Deg2Rad,
                hairSwayX = (hairLag * .55f * emo.breathAmp + slowSway * .25f) * motionScale,
                blink = DebugBlinkAmount ?? (liveMotion ? _blinkAmount : 0f),
                gazeX = emo.gazeBiasX + (liveMotion ? _gazeCur.x : 0f),
                gazeY = emo.gazeBiasY + (liveMotion ? _gazeCur.y : 0f),
                talkOpen = liveMotion ? _talkOpen : 0f,
            };
        }

        // =====================================================================
        // Palette & Color Harmony System (Cozy Flat Vector — Lineless)
        // =====================================================================

        struct SkinPal
        {
            public Color Base, Shadow, Deep, Nose, EarInner, Blush, DefaultLip;
        }

        struct HairPal
        {
            public Color Base, Back, Highlight, Strand;
        }

        struct FabricPal
        {
            public Color Base, Shade, Deep, Light;
            public bool IsLight;
        }

        static readonly Color[] SkinRamp =
        {
            Hex("#FFE4D2"), Hex("#F6CEB0"), Hex("#E5AE87"),
            Hex("#CC8E66"), Hex("#A66A46"), Hex("#7B4B32"),
        };

        static Color ShiftHSV(Color c, float dH, float dS, float dV)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            Color outC = Color.HSVToRGB(Mathf.Repeat(h + dH, 1f), Mathf.Clamp01(s + dS), Mathf.Clamp01(v + dV));
            outC.a = c.a;
            return outC;
        }

        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static Color SkinColor(float tone, float warm)
        {
            float t = Mathf.Clamp01(tone) * (SkinRamp.Length - 1);
            int i = Mathf.Min(SkinRamp.Length - 2, (int)t);
            Color c = Color.Lerp(SkinRamp[i], SkinRamp[i + 1], t - i);
            float w = (warm - 0.5f) * 0.28f;
            return w >= 0f ? Color.Lerp(c, Hex("#F2C46B"), w) : Color.Lerp(c, Hex("#F2A0A8"), -w);
        }

        static SkinPal MakeSkinPal(float tone, float warm)
        {
            Color b = SkinColor(tone, warm);
            return new SkinPal
            {
                Base = b,
                Shadow = ShiftHSV(b, -0.018f, 0.13f, -0.14f),
                Deep = ShiftHSV(b, -0.025f, 0.18f, -0.24f),
                Nose = ShiftHSV(b, -0.015f, 0.12f, -0.12f),
                EarInner = ShiftHSV(b, -0.022f, 0.16f, -0.18f),
                Blush = Color.Lerp(b, Hex("#EF6F78"), 0.56f),
                DefaultLip = ShiftHSV(b, -0.032f, 0.23f, -0.27f),
            };
        }

        static Color HairColor(string id)
        {
            if (id == "black") return Hex("#272B35");
            if (!string.IsNullOrEmpty(id) && id[0] == '#' && ColorUtility.TryParseHtmlString(id, out var custom))
                return custom;
            var h = C.HairColors.FirstOrDefault(x => x.id == id);
            return Hex(h.hex ?? "#23242E");
        }

        static HairPal MakeHairPal(Color baseCol)
        {
            Color.RGBToHSV(baseCol, out _, out _, out float v);
            bool veryDark = v < 0.22f;
            Color hi = veryDark
                ? Color.Lerp(baseCol, Hex("#7687A0"), .48f)
                : ShiftHSV(baseCol, 0.01f, -0.07f, Mathf.Min(0.22f, 0.16f + (1f - v) * 0.08f));
            Color back = veryDark
                ? ShiftHSV(baseCol, 0.02f, 0.05f, -0.05f)
                : ShiftHSV(baseCol, 0.015f, 0.06f, -0.11f);
            Color strand = ShiftHSV(baseCol, 0.01f, 0.04f, -0.07f);
            return new HairPal { Base = baseCol, Back = back, Highlight = hi, Strand = strand };
        }

        static FabricPal MakeFabricPal(Color baseCol)
        {
            Color.RGBToHSV(baseCol, out _, out float s, out float v);
            if (s < 0.08f && v > 0.85f)
            {
                return new FabricPal
                {
                    Base = baseCol,
                    Shade = Color.Lerp(baseCol, Hex("#DAE5F4"), 0.70f),
                    Deep = Color.Lerp(baseCol, Hex("#B4C6DF"), 0.78f),
                    Light = Color.white,
                    IsLight = true,
                };
            }
            return new FabricPal
            {
                Base = baseCol,
                Shade = ShiftHSV(baseCol, 0.012f, 0.06f, -0.11f),
                Deep = ShiftHSV(baseCol, 0.018f, 0.09f, -0.20f),
                Light = ShiftHSV(baseCol, -0.005f, -0.05f, 0.12f),
                IsLight = false,
            };
        }

        Color ItemCol(string slot, string id) => Hex(C.ItemHex(_data.ItemColor(slot, id)));
        float ItemK(string slot, string id) => 0.7f + _data.ItemSize(slot, id) * 0.6f;

        static Color PaletteColor((string id, string hex, bool breaksRule)[] items, string id, string fallback)
        {
            var c = items.FirstOrDefault(x => x.id == id);
            return Hex(c.hex ?? fallback);
        }

        // =====================================================================
        // RigMetrics — Single Source of Truth for Proportions & Anchor Snapping
        // =====================================================================

        struct RigMetrics
        {
            public float maturity, headScale;
            public float cx;
            public float hw;
            public float headTop;
            public float chinY;
            public float chinHalfW;
            public float cheekFactor;
            public float earX, earY, earRx, earRy;
            public float earLobeX, earLobeY;
            public float eyeY, eyeGap, eyeW, eyeH, eyeTilt;
            public float browY;
            public float noseY;
            public float mouthY;
            public float neckW;
            public float collarTopY;
            public float bodyW;
            public float armW;
            public float shoulderW;
            public float torsoBottomY;
            public float domeW;
            public float frontTopY;
        }

        RigMetrics ComputeRig(CharacterData d)
        {
            var L = d.looks;
            float fw = L.Get("faceWidth");
            float chin = L.Get("chin");
            float cheek = L.Get("cheek");
            float chubby = d.body?.fullness ?? L.Get("chubby");
            float shoulders = d.body?.shoulders ?? L.Get("shoulders");
            // Keep the original sliders as the identity. The youngest school portrait
            // matches creation exactly and teachers use the unmodified rig.
            float age = d.teacherPortrait ? 0f : Mathf.Clamp01(d.body?.maturity ?? (d.grade - 1) / 6f);

            // Bust design in a 200-unit frame. Face, neck and shoulder widths are half spans.
            float hw = 37.5f + (fw - .5f) * 8f + (chubby - .5f) * 3f;
            float headTop = 37f;
            float chinY = 137f + (chin - .5f) * 7f + 6f * age;
            float chinHalfW = (Mathf.Lerp(14f, 6f, chin) + chubby * 2f) * (1f - .12f * age);
            float cheekFactor = Mathf.Lerp(.91f, 1.12f, cheek) + (chubby - .5f) * .04f - .085f * age;

            float earX = hw + .5f;
            float earY = 99f + age;
            float earRx = 6.8f;
            float earRy = 11.2f;

            float eyeSize = L.Get("eyeSize");
            float eyeOpen = L.Get("eyeOpen");
            float eyeW = 7.1f + eyeSize * 2.8f;
            float eyeH = Mathf.Lerp(3.7f, eyeW * 0.96f, Mathf.Lerp(0.28f, 1.0f, eyeOpen));
            eyeW *= 1f - .08f * age;
            eyeH *= 1f - .10f * age;
            float eyeGap = 14.7f + L.Get("eyeGap") * 4.4f;

            float neckW = 15f + (chubby - .5f) * 3f + (fw - .5f) * 1.5f + 1.1f * age;
            float collarTopY = chinY + 7f + .6f * age;

            // Set the silhouette once. The sleeve takes its share of the shoulder span.
            float shoulderW = 75f + (shoulders - .5f) * 10f + (chubby - .5f) * 9f + 5f * age;
            float armW = 24f + (chubby - .5f) * 4f + (shoulders - .5f) * 2f + 1.2f * age;
            float bodyW = shoulderW - armW;

            float frontTopY = Mathf.Max(18f, 32f - VolY * 0.72f);

            return new RigMetrics
            {
                maturity = age,
                headScale = 1f - .055f * age,
                cx = 100f,
                hw = hw,
                headTop = headTop,
                chinY = chinY,
                chinHalfW = chinHalfW,
                cheekFactor = cheekFactor,
                earX = earX,
                earY = earY,
                earRx = earRx,
                earRy = earRy,
                earLobeX = earX + 0.9f,
                earLobeY = earY + earRy - 1.4f,
                eyeY = 93.5f,
                eyeGap = eyeGap,
                eyeW = eyeW,
                eyeH = eyeH,
                eyeTilt = (L.Get("eyeTilt") - 0.5f) * 3.0f,
                browY = 81.5f - (L.Get("browHeight") - 0.5f) * 6.0f + age,
                noseY = 104.5f + (L.Get("noseHeight") - 0.5f) * 4.5f + 1.3f * age,
                mouthY = 117.8f + 3.1f * age,
                neckW = neckW,
                collarTopY = collarTopY,
                bodyW = bodyW,
                armW = armW,
                shoulderW = shoulderW,
                torsoBottomY = 268.0f,
                domeW = hw * 0.94f,
                frontTopY = frontTopY,
            };
        }

        // =====================================================================
        // Core Draw Pipeline (Strict 14-Layer Z-Order + Layered Rig Spaces)
        // =====================================================================

        enum DrawSpace { Raw, Body, Head, HairSway }

        Painter2D _p;
        Vector2 _o;
        Vector2 _cur;
        float _k;
        float _heightScale = 1f;
        float _headScale = 1f;
        DrawSpace _space = DrawSpace.Raw;
        AnimFrame _af;
        EmotionProfile _emo;

        Vector2 P0(float x, float y) => _o + new Vector2(100f + (x - 100f) * _heightScale,
            206f + (y - 206f) * _heightScale) * _k;

        // Body breathing space: anchored strictly at waist/bottom (y >= 208), shoulders rise & expand cleanly
        Vector2 PB(float x, float y)
        {
            float t = Mathf.Clamp01((208f - y) / 62f);
            float dx = (x - 100f) * (_af.chestExpand * t) + _af.bodySwayX * t;
            float dy = _af.bodyRiseY * t;
            return P0(x + dx, y + dy);
        }

        // Head rig space: pivoted cleanly at upper neck (100, 140) so face/eyes/glasses/hair stay 100% locked together
        Vector2 PH(float x, float y)
        {
            const float px = 100f, py = 140f;
            // Scale every head layer about the eye line before applying the animated tilt.
            x = px + (x - px) * _headScale;
            y = 93.5f + (y - 93.5f) * _headScale;
            float lx = x - px, ly = y - py;
            if (Mathf.Abs(_af.headTiltRad) > 0.0001f)
            {
                float ca = Mathf.Cos(_af.headTiltRad), sa = Mathf.Sin(_af.headTiltRad);
                float rx = lx * ca - ly * sa;
                float ry = lx * sa + ly * ca;
                return P0(px + rx + _af.headOffX, py + ry + _af.headOffY);
            }
            return P0(x + _af.headOffX, y + _af.headOffY);
        }

        // Hanging hair secondary sway space: crown stays locked to head, lower tips gently sway behind breath
        Vector2 PHair(float x, float y)
        {
            float flex = Mathf.Clamp01((y - 105f) / 85f);
            float swayX = _af.hairSwayX * flex;
            float swayY = Mathf.Abs(_af.hairSwayX) * 0.14f * flex;
            return PH(x + swayX, y + swayY);
        }

        Vector2 P(float x, float y) => _space switch
        {
            DrawSpace.Body => PB(x, y),
            DrawSpace.Head => PH(x, y),
            DrawSpace.HairSway => PHair(x, y),
            _ => P0(x, y),
        };

        float S(float v) => v * _k * _heightScale *
            (_space == DrawSpace.Head || _space == DrawSpace.HairSway ? _headScale : 1f);

        // Hair and accessories set the top margin. The chin and chest stay aligned across screens.
        Rect PortraitFrame()
        {
            if (Crop.HasValue) return Crop.Value;
            float top = _data.head switch
            {
                "hijab" => 6,
                "patka" => -12,
                _ when _data.hair == "bun" => -12,
                "kopiah" => 0,
                _ when _data.hair is "curly" or "short_quiff" or "soft_spikes" or "cowlick" => -3,
                _ => 9
            };
            if (HeadOnly || HairTile)
            {
                float bottom = HairTile && (_data.hair is "braids" or "long_loose") ? 195 : 157;
                float size = bottom - top;
                return new Rect(100 - size / 2, top, size, size);
            }
            // In narrow conversation columns let sleeves reach the edge before shrinking the face.
            if (ScenePortrait) return new Rect(26, top, 148, 209 - top);
            return new Rect(-6, -6, 212, 212);
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (_data == null) return;
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            _heightScale = HeadOnly || HairTile || ScenePortrait || Crop.HasValue
                ? 1f : Mathf.Min(1f, _data.HeightCm / (float)C.HeightMaxCm);
            Rect view = PortraitFrame();
            _k = Mathf.Min(r.width / view.width, r.height / view.height);
            _o = r.center - view.center * _k;
            if (ScenePortrait && !Crop.HasValue)
                _o.y = r.yMax - view.yMax * _k;
            _p = ctx.painter2D;
            _p.lineJoin = LineJoin.Round;
            _p.lineCap = LineCap.Round;

            var d = _data;
            var L = d.looks;
            bool hijab = d.head == "hijab";
            bool patka = d.head == "patka";
            bool hideHair = hijab || patka;

            // Resolve active emotion profile (pure Neutral inside HairTile; Crop honors Emotion so cropped portraits work!)
            ChibiEmotion activeEmo = HairTile ? ChibiEmotion.Neutral : Emotion;
            if (HairTile || Crop.HasValue || !_animate || DebugAnimTime.HasValue)
                _emo = ProfileOf(activeEmo);
            else
                _emo = LerpProfile(ProfileOf(_prevEmotion), ProfileOf(_targetEmotion), _emotionBlend);

            _af = EvaluateAnim(_emo);

            ReadHairTune(d);
            RigMetrics rig = ComputeRig(d);
            _headScale = rig.headScale;

            SkinPal skin = MakeSkinPal(L.Get("skinTone"), L.Get("skinWarm"));
            HairPal hair = MakeHairPal(HairColor(d.hairColor));
            Color browCol = hideHair ? Hex("#3B2A20") : ShiftHSV(hair.Base, 0f, -0.05f, 0.05f);
            Color eyeHex = Hex(C.EyeHex(d.eyeColor));
            Color lipCol = PaletteColor(C.LipColors, d.lipColor, "#D9777F");

            // Layer 1: Back Hair (with gentle secondary sway on hanging ends)
            _space = DrawSpace.HairSway;
            if (!hideHair) DrawBackHair(d.hair, hair, rig);

            // Layer 2: Hijab Back Drape
            _space = DrawSpace.Body;
            if (hijab) DrawHijabBack(rig);

            // Layer 3: Torso, Short/Long Sleeves, Thai School Shirt & Outerwear Base
            _space = DrawSpace.Body;
            DrawTorsoAndUniform(d, skin, rig);

            // Layer 4: Flexible Neck Bridge (top locked to PH, bottom locked to PB — zero gaps!)
            _space = DrawSpace.Raw;
            DrawNeck(skin, rig);

            // Layer 5: Collar & Outerwear Neckline Overlay
            _space = DrawSpace.Body;
            DrawCollarOverlay(d, rig);

            // Layer 6: Necklace (hidden cleanly under hijab)
            if (!hijab && d.neck != "none") DrawNecklace(d.neck, rig);

            // Layer 7: Ears + Earrings (locked cleanly to Head space)
            _space = DrawSpace.Head;
            if (!hijab)
            {
                DrawEars(skin, rig);
                if (d.ears != "none") DrawEarrings(d.ears, rig);
            }

            // Layer 8: Face Contour + Soft Marks (including Shy blush accents & Nervous sweat drop)
            DrawFaceBase(skin, rig);
            DrawMarks(L, skin, rig);

            // Layer 9: Expressive Facial Features (Eyes + Lids + Tears + Bags, Brows, Nose, Mouth + Talking)
            DrawEyes(L, skin, eyeHex, rig);
            DrawBrows(L, browCol, rig);
            DrawNose(L, skin, rig);
            DrawMouth(L, skin, lipCol, rig);

            // Layer 10 & 11: Forehead Cast Shadow + Front Hair + Highlight Ribbon (or Hijab Front)
            if (!hideHair)
            {
                if (C.ShortStudentHair.Contains(d.hair))
                    DrawStudentHair(d.hair, hair, rig);
                else
                    DrawFrontHair(d.hair, hair, rig);
            }
            else if (hijab)
            {
                DrawHijabFront(rig);
            }

            // Layer 12: Front-Draped Hair (Woven Braids with soft secondary sway)
            if (!hideHair && d.hair == "braids")
            {
                _space = DrawSpace.HairSway;
                DrawFrontBraids(hair, rig);
            }

            // Layer 13: Headwear (locked to Head space)
            _space = DrawSpace.Head;
            if (d.head != "none" && !hijab)
                DrawHeadwear(d.head, rig);

            // Layer 14: Glasses (locked to Head space)
            if (d.glasses != "none")
                DrawGlasses(d.glasses, rig);

            // Layer 15: Foreground Emotion FX (Nervous sweat drop over bangs/temple so hair never hides it!)
            if (_emo.sweatDrop > 0.05f && !hijab)
                DrawSweatDrop(rig, _emo.sweatDrop);

            _space = DrawSpace.Raw;
        }

        // =====================================================================
        // Hair Tune Parameters (All 15 Sliders in CreationCatalog.HairSliders)
        // =====================================================================

        float _hLen, _hVol, _hBack, _hBang, _hPart, _hTie, _hBun, _hBraid, _hCurl;

        void ReadHairTune(CharacterData d)
        {
            _hLen = d.HairTune("length");
            _hVol = d.HairTune("volume");
            _hBack = d.HairTune("backVolume");
            _hBang = d.HairTune("bangs");
            _hPart = d.HairTune("part");
            _hTie = d.HairTune("tieHeight");
            _hBun = d.HairTune("bunSize");
            _hBraid = d.HairTune("braidSize");
            _hCurl = d.HairTune("curl");
        }

        float Tune(string key) => _data.HairTune(key);
        float VolX => (_hVol - 0.5f) * 8f;
        float VolY => (_hVol - 0.5f) * 9f;
        float BackX => (_hBack - 0.5f) * 14f;
        float BangY => (_hBang - 0.5f) * 12f;
        float PartOffset => (_hPart - 0.5f) * 28f;

        // =====================================================================
        // LAYER 3–5: Student uniforms, staff clothing and neck
        // =====================================================================

        void DrawTorsoAndUniform(CharacterData d, SkinPal skin, RigMetrics r)
        {
            bool sailor = d.SailorUniform;
            bool longSleeve = d.LongSleeves;
            bool hasOuter = d.Outerwear != "none";

            float loose = hasOuter ? 2.0f + (_data.ItemSize("sweater", d.Outerwear) - 0.5f) * 5.0f : 0f;
            float bodyW = r.bodyW + loose * 0.55f;
            float armW = r.armW + loose * 0.45f;
            float shW = bodyW + armW;
            float topY = r.collarTopY;
            float botY = r.torsoBottomY;
            float cx = r.cx;
            float nw = r.neckW;

            FabricPal shirtPal = MakeFabricPal(d.teacherPortrait ? Color.white : Hex("#FDFDFF"));
            FabricPal swPal = hasOuter ? MakeFabricPal(ItemCol("sweater", d.Outerwear)) : shirtPal;

            bool blouse = d.gender == "female" && !d.teacherPortrait;
            float sleeveOutY = topY + 47f;
            float sleeveInY = sleeveOutY + 3f;
            float sleeveFlare = blouse ? 2f : 1f;
            if (!longSleeve && !hasOuter)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 Arm(float x, float y) => P(cx + side * x, y);
                    float inner = bodyW - 1, outer = shW - 1;
                    FillPath(skin.Base, () =>
                    {
                        Begin(Arm(inner, sleeveInY - 8));
                        LineTo(Arm(outer, sleeveOutY - 8));
                        QuadTo(Arm(outer + 1, sleeveOutY + 22), Arm(outer + 3, botY));
                        LineTo(Arm(inner + 2, botY));
                        Close();
                    });
                    FillPath(skin.Shadow, () =>
                    {
                        Begin(Arm(inner, sleeveInY - 5));
                        LineTo(Arm(outer, sleeveOutY - 5));
                        LineTo(Arm(outer, sleeveOutY + 3));
                        QuadTo(Arm(bodyW + armW * .5f, sleeveInY + 5), Arm(inner, sleeveInY + 3));
                        Close();
                    });
                }
            }

            Color bodyFill = hasOuter ? swPal.Base : shirtPal.Base;
            bool shortSleeves = !longSleeve && !hasOuter;
            float sleeveX = shW + (shortSleeves ? sleeveFlare : 5.5f);
            float sleeveY = shortSleeves ? sleeveOutY : botY;
            float seamX = bodyW + .8f;
            float hemX = bodyW + 1.5f;
            // The shoulder runs out from the collar to a rounded cap, then the sleeve falls away.
            Vector2 Side(int side, float x, float y) => P(cx + side * x, y);
            FillPath(bodyFill, () =>
            {
                Begin(Side(-1, nw + 2, topY));
                CubicTo(Side(-1, nw + 11, topY + 5), Side(-1, shW - 24, topY + 10), Side(-1, shW - 15, topY + 17));
                CubicTo(Side(-1, shW - 6, topY + 23), Side(-1, shW - 3, topY + (shortSleeves ? 29 : 41)), Side(-1, sleeveX, sleeveY));
                if (shortSleeves)
                {
                    QuadTo(Side(-1, (sleeveX + seamX) * .5f, sleeveInY + 1.8f), Side(-1, seamX, sleeveInY));
                    LineTo(Side(-1, hemX, botY));
                    LineTo(Side(1, hemX, botY));
                    LineTo(Side(1, seamX, sleeveInY));
                    QuadTo(Side(1, (sleeveX + seamX) * .5f, sleeveInY + 1.8f), Side(1, sleeveX, sleeveY));
                }
                else LineTo(Side(1, sleeveX, sleeveY));
                CubicTo(Side(1, shW - 3, topY + (shortSleeves ? 29 : 41)), Side(1, shW - 6, topY + 23), Side(1, shW - 15, topY + 17));
                CubicTo(Side(1, shW - 24, topY + 10), Side(1, nw + 11, topY + 5), Side(1, nw + 2, topY));
                Close();
            });
            foreach (int side in new[] { -1, 1 })
            {
                Vector2 Sleeve(float x, float y) => Side(side, x, y);
                float creaseY = topY + (shortSleeves ? 27 : 36);
                FillPath(hasOuter ? swPal.Shade : shirtPal.Deep, () =>
                {
                    Begin(Sleeve(bodyW, creaseY));
                    QuadTo(Sleeve(bodyW + 1, creaseY + 12), Sleeve(bodyW + 4, sleeveY - 1));
                    LineTo(Sleeve(bodyW - 2, sleeveY - 1));
                    Close();
                });
                if (!hasOuter)
                {
                    float x = bodyW + armW * .48f;
                    if (blouse)
                    {
                        FillPath(shirtPal.Shade, () =>
                        {
                            Begin(Sleeve(x - 4, topY + 18));
                            QuadTo(Sleeve(x + 2, topY + 24), Sleeve(x + 3, topY + 42));
                            QuadTo(Sleeve(x - 1, topY + 24), Sleeve(x - 8, topY + 17));
                            Close();
                        });
                    }
                    if (shortSleeves)
                    {
                        float cuff = blouse ? 7.5f : 4;
                        FillPath(shirtPal.Shade, () =>
                        {
                            Begin(Sleeve(seamX, sleeveInY - cuff));
                            QuadTo(Sleeve(x, sleeveInY - cuff), Sleeve(sleeveX - 1, sleeveOutY - cuff));
                            QuadTo(Sleeve(sleeveX + 1, sleeveOutY - 2), Sleeve(sleeveX, sleeveOutY));
                            QuadTo(Sleeve(x, sleeveInY + 2), Sleeve(seamX, sleeveInY));
                            Close();
                        });
                        StrokeCurve(shirtPal.Deep, 1.25f, Sleeve(seamX, sleeveInY - cuff),
                            Sleeve(x, sleeveInY - cuff), Sleeve(sleeveX - 1, sleeveOutY - cuff));
                    }
                }
            }

            bool jacket = d.Outerwear is "cardigan" or "hoodie";
            if (jacket)
            {
                bool hood = d.Outerwear == "hoodie";
                float open = hood ? 17f : 14f;
                float lapel = nw + 15f;
                FillPath(shirtPal.Base, () =>
                {
                    Begin(Side(-1, lapel, topY + 5));
                    QuadTo(P(cx, topY - 8), Side(1, lapel, topY + 5));
                    QuadTo(Side(1, open, topY + 39), Side(1, open, botY));
                    LineTo(Side(-1, open, botY));
                    QuadTo(Side(-1, open, topY + 39), Side(-1, lapel, topY + 5));
                    Close();
                });
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 J(float x, float y) => Side(side, x, topY + y);
                    StrokeCurve(swPal.Shade, 3f, J(lapel + 1, 9), J(open + 2, 39), Side(side, open + 2, botY));
                    if (!hood) continue;
                    FillPath(swPal.Deep, () =>
                    {
                        Begin(J(17, 0));
                        CubicTo(J(33, -8), J(51, -4), J(43, 16));
                        LineTo(J(22, 34));
                        QuadTo(J(34, 8), J(17, 0));
                        Close();
                    });
                    FillPath(swPal.Shade, () =>
                    {
                        Begin(J(27, -3));
                        QuadTo(J(52, -4), J(46, 14));
                        LineTo(J(22, 34));
                        CubicTo(J(28, 21), J(50, 5), J(27, -3));
                        Close();
                    });
                    StrokeCurve(Hex("#DCE2ED"), 2.4f, J(26, 27), J(23, 40), J(24, 63));
                    StrokeLine(Hex("#9BA5B8"), 2.4f, J(24, 62), J(24, 66));
                }
            }
            else if (d.Outerwear == "track_jacket")
            {
                FillPath(shirtPal.Base, () =>
                {
                    Begin(P(cx - nw - 4f, topY));
                    LineTo(P(cx, topY + 26f));
                    LineTo(P(cx + nw + 4f, topY));
                    Close();
                });
                FillRect(swPal.Deep, cx - 1.1f, topY + 25f, 2.2f, botY - (topY + 25f));
                FillRoundRect(Hex("#D8DFE8"), cx - 1.5f, topY + 25f, 3.0f, 5.2f, 1.2f);
                foreach (int s in new[] { -1, 1 })
                {
                    StrokeCurve(Alpha(Color.white, 0.88f), 2.3f,
                        P(cx + s * (nw + 12f), topY + 4f),
                        P(cx + s * (shW - 7f), topY + 16f),
                        P(cx + s * (shW - 4f), botY - 4f));
                }
            }

            if (jacket || (!hasOuter && !sailor))
            {
                float start = d.teacherPortrait ? 30f : 9f;
                FillRect(shirtPal.Shade, cx - 2.8f, topY + start, 5.6f, botY - topY - start);
                FillRect(shirtPal.Base, cx - 1.7f, topY + start, 4.1f, botY - topY - start);
                for (float y = topY + start + 6; y < botY; y += 21)
                {
                    FillEllipse(shirtPal.Deep, cx, y + .6f, 2.2f, 2.2f);
                    FillEllipse(shirtPal.Shade, cx, y, 2.1f, 2.1f);
                }
            }
            if (!hasOuter && !blouse)
            {
                float pw = Mathf.Min(27f, bodyW * .54f), px = cx + bodyW * .32f;
                float py = topY + 52f;
                FillRoundRect(Hex("#304466"), px + 3f, py - 5f, pw - 6f, 4.6f, .7f);
                FillRoundRect(shirtPal.Shade, px, py, pw, 24f, 2f);
                FillRoundRect(shirtPal.Base, px + 1.2f, py + 1.5f, pw - 2.4f, 21f, 1.5f);
            }
        }

        // Flexible neck bridge: top attaches to PH (head tilt/bob), base attaches to PB (collar breathing)
        void DrawNeck(SkinPal skin, RigMetrics r)
        {
            float cx = r.cx, nw = r.neckW, topY = r.collarTopY;
            float neckTop = r.chinY - 14f;

            FillPath(skin.Base, () =>
            {
                Begin(PH(cx - nw, neckTop));
                float opening = _data.SailorUniform ? 19 : 9;
                CubicTo(PH(cx - nw, topY - 9), PB(cx - nw + .6f, topY + 1), PB(cx - nw - 1, topY + 5));
                if (_data.teacherPortrait)
                {
                    if (_data.Outerwear == "sweater")
                        QuadTo(PB(cx, topY + 25), PB(cx + nw + 1, topY + 5));
                    else
                    {
                        LineTo(PB(cx, topY + 32));
                        LineTo(PB(cx + nw + 1, topY + 5));
                    }
                }
                else
                    QuadTo(PB(cx, topY + 2 * opening - 5), PB(cx + nw + 1, topY + 5));
                CubicTo(PB(cx + nw - .6f, topY + 1), PH(cx + nw, topY - 9), PH(cx + nw, neckTop));
                Close();
            });

            // Cast chin shadow tracks the head underside seamlessly
            FillPath(skin.Shadow, () =>
            {
                Begin(PH(cx - nw - 0.4f, r.chinY - 7f));
                CubicTo(PH(cx - nw * 0.65f, r.chinY + 12f), PH(cx + nw * 0.65f, r.chinY + 12f), PH(cx + nw + 0.4f, r.chinY - 7f));
                LineTo(PH(cx + nw + 0.4f, neckTop));
                LineTo(PH(cx - nw - 0.4f, neckTop));
                Close();
            });
        }

        void DrawStudentCollar(bool sailor, RigMetrics r, FabricPal fabric)
        {
            float cx = r.cx, y = r.collarTopY, nw = r.neckW;
            Color navy = Hex("#192039");
            foreach (int side in new[] { -1, 1 })
            {
                Vector2 Cuff(float x, float dy) => P(cx + side * x, y + dy);
                if (sailor)
                {
                    // Wide white lapels with a narrow navy ribbon tucked under the fold.
                    FillPath(fabric.Deep, () =>
                    {
                        Begin(Cuff(nw, -5));
                        QuadTo(Cuff(nw + 11, 0), Cuff(nw + 21, 13));
                        QuadTo(Cuff(20, 12), Cuff(0, 24));
                        Close();
                    });
                    FillPath(fabric.Base, () =>
                    {
                        Begin(Cuff(nw, -6));
                        QuadTo(Cuff(nw + 9, -2), Cuff(nw + 20, 11));
                        QuadTo(Cuff(20, 9), Cuff(0, 21));
                        QuadTo(Cuff(nw, 9), Cuff(nw, -6));
                        Close();
                    });
                    StrokeCurve(navy, 2.4f, Cuff(nw + 10, 9), Cuff(12, 18), Cuff(0, 21));
                }
                else
                {
                    // Closed stand collar. The two points frame the top button.
                    void Point(Color color, float edge)
                    {
                        FillPath(color, () =>
                        {
                            Begin(Cuff(nw, -6));
                            QuadTo(Cuff(nw + 7, -1), Cuff(nw + 11 + edge, 23 + edge));
                            LineTo(Cuff(5, 13 + edge));
                            LineTo(Cuff(0, 9));
                            QuadTo(Cuff(nw + 1, 6), Cuff(nw, -6));
                            Close();
                        });
                    }
                    Point(fabric.Deep, 2);
                    Point(fabric.Base, 0);
                    StrokeCurve(fabric.Shade, 1.3f, Cuff(nw, -4), Cuff(nw, 6), Cuff(0, 9));
                }
            }
            if (!sailor) return;
            float bowY = y + 22;
            FillRect(fabric.Shade, cx - .8f, bowY + 9, 1.6f, 33);
            foreach (int side in new[] { -1, 1 })
            {
                Vector2 Bow(float x, float dy) => P(cx + side * x, bowY + dy);
                FillPath(navy, () =>
                {
                    Begin(Bow(1, -1));
                    CubicTo(Bow(14, -5), Bow(18, -4), Bow(21, 7));
                    CubicTo(Bow(23, 12), Bow(14, 15), Bow(7, 15));
                    QuadTo(Bow(4, 15), Bow(1, 2));
                    Close();
                });
                FillPath(Hex("#343E5B"), () =>
                {
                    Begin(Bow(2, 0));
                    QuadTo(Bow(13, -3), Bow(17, 7));
                    QuadTo(Bow(10, 2), Bow(2, 2));
                    Close();
                });
                FillPath(Hex("#0C1227"), () =>
                {
                    Begin(Bow(3, 1));
                    QuadTo(Bow(10, 3), Bow(13, 12));
                    QuadTo(Bow(9, 10), Bow(3, 1));
                    Close();
                });
            }
            FillRoundRect(Hex("#29314B"), cx - 4, bowY - 3.5f, 8, 9, 3);
        }

        void DrawCollarOverlay(CharacterData d, RigMetrics r)
        {
            float cx = r.cx, nw = r.neckW, topY = r.collarTopY;
            FabricPal shirtPal = MakeFabricPal(d.teacherPortrait ? Color.white : Hex("#FDFDFF"));
            if (!d.teacherPortrait)
            {
                DrawStudentCollar(d.SailorUniform, r, shirtPal);
                return;
            }

            if (d.Outerwear == "sweater")
            {
                FabricPal swPal = MakeFabricPal(ItemCol("sweater", "sweater"));
                StrokeCurve(swPal.Shade, 5.2f,
                    P(cx - nw - 8f, topY + 4f),
                    P(cx, topY + 21f),
                    P(cx + nw + 8f, topY + 4f));
            }

            // Folded collar follows both the uniform and the open outer layers.
            foreach (int side in new[] { -1, 1 })
            {
                void Flap(float extra, Color color)
                {
                    FillPath(color, () =>
                    {
                        Vector2 FlapPoint(float x, float y) => P(cx + side * x, topY + y);
                        Begin(FlapPoint(nw, -5));
                        QuadTo(FlapPoint(nw + 12, 1), FlapPoint(nw + 14 + extra, 23 + extra));
                        LineTo(FlapPoint(15, 17 + extra));
                        LineTo(FlapPoint(12, 22 + extra));
                        LineTo(FlapPoint(0, 31 + extra));
                        LineTo(FlapPoint(nw + 1, 5));
                        Close();
                    });
                }
                Flap(2.1f, shirtPal.Deep);
                Flap(0, shirtPal.Base);
            }
        }

        // =====================================================================
        // LAYER 6–7: Necklace, Ears & Earrings
        // =====================================================================

        void DrawNecklace(string id, RigMetrics r)
        {
            Color col = ItemCol("neck", id);
            float k = ItemK("neck", id);
            float cx = r.cx, nw = r.neckW, topY = r.collarTopY;
            bool aboveBow = _data.SailorUniform;

            switch (id)
            {
                case "amulet":
                {
                    float drop = (aboveBow ? 4f : 26f) + 5f * k;
                    StrokeCurve(col, 1.7f,
                        P(cx - nw - 1.5f, topY - 1f),
                        P(cx, topY + 2 * drop - 4f),
                        P(cx + nw + 1.5f, topY - 1f));
                    float pw = 7.4f * k, ph = 9.8f * k;
                    float py = topY + drop - 2.5f;
                    FillRoundRect(col, cx - pw * 0.5f, py, pw, ph, 3.0f * k);
                    FillRoundRect(ShiftHSV(col, -0.015f, 0.1f, -0.32f),
                        cx - pw * 0.34f, py + ph * 0.15f, pw * 0.68f, ph * 0.70f, 1.8f * k);
                    FillEllipse(Color.Lerp(col, Color.white, 0.65f),
                        cx - pw * 0.14f, py + ph * 0.30f, 1.0f * k, 1.0f * k);
                    break;
                }
                case "cross":
                {
                    float drop = (aboveBow ? 3f : 24f) + 5f * k;
                    StrokeCurve(col, 1.5f,
                        P(cx - nw - 1.5f, topY - 1f),
                        P(cx, topY + 2 * drop - 2f),
                        P(cx + nw + 1.5f, topY - 1f));
                    float py = topY + drop - 1.5f;
                    StrokeLine(col, 2.3f * k, P(cx, py), P(cx, py + 12f * k));
                    StrokeLine(col, 2.3f * k, P(cx - 4.2f * k, py + 4.2f * k), P(cx + 4.2f * k, py + 4.2f * k));
                    break;
                }
                case "mala":
                {
                    int n = 9;
                    float beadR = 2.9f * k;
                    Color hi = Color.Lerp(col, Color.white, 0.36f);
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)(n - 1);
                        float bx = Mathf.Lerp(cx - nw - 1.5f, cx + nw + 1.5f, t);
                        float by = topY + Mathf.Sin(t * Mathf.PI) * (15.5f + 2f * k);
                        FillEllipse(col, bx, by, beadR, beadR);
                        FillEllipse(hi, bx - beadR * 0.3f, by - beadR * 0.3f, beadR * 0.32f, beadR * 0.32f);
                    }
                    break;
                }
            }
        }

        void DrawEars(SkinPal skin, RigMetrics r)
        {
            foreach (int s in new[] { -1, 1 })
            {
                float ex = r.cx + s * r.earX;
                FillEllipse(skin.Base, ex, r.earY, r.earRx, r.earRy, s * 0.09f);
                FillEllipse(skin.EarInner, ex - s * 0.9f, r.earY + 0.6f, r.earRx * 0.56f, r.earRy * 0.58f, s * 0.09f);
                FillEllipse(skin.Base, ex - s * 1.9f, r.earY + 1.0f, r.earRx * 0.30f, r.earRy * 0.36f, s * 0.09f);
            }
        }

        void DrawEarrings(string id, RigMetrics r)
        {
            Color col = ItemCol("ears", id);
            float k = ItemK("ears", id);
            Color hi = Color.Lerp(col, Color.white, 0.6f);

            foreach (int s in new[] { -1, 1 })
            {
                float ex = r.cx + s * r.earLobeX;
                float ey = r.earLobeY;
                if (id == "studs")
                {
                    FillEllipse(col, ex, ey, 2.5f * k, 2.5f * k);
                    FillEllipse(hi, ex - 0.7f * k, ey - 0.7f * k, 0.85f * k, 0.85f * k);
                }
                else if (id == "hoops")
                {
                    float rad = 4.6f * k;
                    StrokeEllipse(col, 2.0f * Mathf.Clamp(k, 0.8f, 1.25f), ex + s * 0.4f, ey + rad - 0.5f, rad, rad);
                }
            }
        }

        // =====================================================================
        // LAYER 8–9: Face Contour, Marks, Expressive Eyes, Brows, Nose, Mouth
        // =====================================================================

        void DrawFaceBase(SkinPal skin, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, top = r.headTop, chinY = r.chinY;
            float cw = r.chinHalfW + 7.5f;
            float cf = r.cheekFactor;

            FillPath(skin.Base, () =>
            {
                Begin(P(cx, top));
                CubicTo(P(cx + hw * 0.74f, top), P(cx + hw * 1.03f, top + 20f), P(cx + hw, 92f));
                CubicTo(P(cx + hw * cf, 119f), P(cx + cw, chinY), P(cx, chinY));
                CubicTo(P(cx - cw, chinY), P(cx - hw * cf, 119f), P(cx - hw, 92f));
                CubicTo(P(cx - hw * 1.03f, top + 20f), P(cx - hw * 0.74f, top), P(cx, top));
                Close();
            });
        }

        void DrawMarks(Looks L, SkinPal skin, RigMetrics r)
        {
            float blush = Mathf.Clamp01(L.Get("blush") + _emo.blushBoost);
            if (blush > 0.02f)
            {
                float a = Mathf.Lerp(0.15f, 0.47f, blush);
                float radScale = 1f + Mathf.Max(0f, _emo.blushBoost) * 0.25f;
                foreach (int s in new[] { -1, 1 })
                {
                    float bx = r.cx + s * (r.hw * 0.56f);
                    float by = 105.8f + 1.3f * r.maturity;
                    FillEllipse(Color.Lerp(skin.Base, skin.Blush, a), bx, by, 7.5f * radScale, 5f * radScale);
                }
            }

            // Cute shy blush hash marks (Shy emotion)
            if (_emo.shyHash > 0.05f)
            {
                Color hashCol = Alpha(Hex("#E56B7A"), 0.55f * _emo.shyHash);
                foreach (int s in new[] { -1, 1 })
                {
                    float bx = r.cx + s * (r.hw * 0.55f);
                    float by = 105.2f + 1.3f * r.maturity;
                    for (int i = -1; i <= 1; i++)
                    {
                        float ox = bx + i * 3.1f;
                        StrokeLine(hashCol, 1.15f, P(ox - 1.1f, by + 1.8f), P(ox + 1.1f, by - 1.8f));
                    }
                }
            }

            float freckles = L.Get("freckles");
            if (freckles > 0.05f)
            {
                Color fc = Alpha(skin.Deep, Mathf.Lerp(0.12f, 0.54f, freckles));
                float scale = r.hw / 40f;
                float[,] pts =
                {
                    { -21f, 102.5f }, { -17f, 105.0f }, { -19.5f, 107.6f }, { -13.5f, 103.0f },
                    {  21f, 102.5f }, {  17f, 105.0f }, {  19.5f, 107.6f }, {  13.5f, 103.0f },
                    {  -3.5f, 103.2f }, { 3.5f, 103.6f },
                };
                for (int i = 0; i < pts.GetLength(0); i++)
                    FillEllipse(fc, r.cx + pts[i, 0] * scale, pts[i, 1] + 1.3f * r.maturity, 0.9f, 0.9f);
            }

            float mole = L.Get("mole");
            if (mole > 0.3f)
            {
                float mx = r.cx + r.hw * 0.44f;
                float my = (mole < 0.65f ? 109.5f : 115.5f) + 2f * r.maturity;
                FillEllipse(ShiftHSV(skin.Deep, 0f, 0.05f, -0.22f), mx, my, 1.15f, 1.15f);
            }
        }

        void DrawEyes(Looks L, SkinPal skin, Color irisCol, RigMetrics r)
        {
            Color lashCol = Color.Lerp(irisCol, Hex("#2C1E20"), .78f);
            Color irisTopShade = Color.Lerp(irisCol, Hex("#251922"), 0.25f);
            Color scleraShade = Alpha(Hex("#B4C5E0"), 0.26f);

            float ew = r.eyeW;
            float eh = Mathf.Clamp(r.eyeH * _emo.eyeOpenScale, 3.4f, ew * 1.08f);
            float ey = r.eyeY, tilt = r.eyeTilt;
            float irisR = Mathf.Min(ew * 0.60f, Mathf.Max(3.0f, eh * 0.98f)) * _emo.irisScale;

            // Combine emotion upper-lid cover with smooth 3-stage blink
            float lidCover = Mathf.Clamp01(Mathf.Max(_emo.upperLidCover, _af.blink));

            foreach (int s in new[] { -1, 1 })
            {
                float ex = r.cx + s * r.eyeGap;

                // Subtle under-eye fatigue bag crescent (Tired emotion)
                if (_emo.underEyeBag > 0.05f)
                {
                    StrokeCurve(Alpha(skin.Shadow, 0.72f * _emo.underEyeBag), 1.55f,
                        P(ex - ew * 0.68f, ey + eh + 2.2f),
                        P(ex, ey + eh + 4.2f),
                        P(ex + ew * 0.68f, ey + eh + 2.0f));
                }

                // Fully blinked state -> smooth joyful/relaxed closed lash arc
                if (lidCover >= 0.88f)
                {
                    StrokeCurve(lashCol, 2.4f,
                        P(ex - ew * 0.86f, ey + 0.6f),
                        P(ex, ey + 4.3f),
                        P(ex + ew * 0.86f, ey + 0.6f));
                    continue;
                }

                // Taper the corners but keep the iris visible through changes in expression.
                Vector2 Eye(float x, float y) => P(ex + s * ew * x, ey + eh * y - x * tilt * .45f);
                FillPath(Color.white, () =>
                {
                    Begin(Eye(-1, .04f));
                    CubicTo(Eye(-.78f, -1.18f), Eye(.62f, -1.26f), Eye(1, -.12f));
                    CubicTo(Eye(.96f, 1.22f), Eye(-.86f, 1.32f), Eye(-1, .04f));
                    Close();
                });

                // Upper sclera shadow crescent
                FillPath(scleraShade, () =>
                {
                    Begin(P(ex - ew * 0.86f, ey - eh * 0.28f));
                    QuadTo(P(ex, ey - eh * 1.05f), P(ex + ew * 0.86f, ey - eh * 0.28f));
                    QuadTo(P(ex, ey - eh * 0.52f), P(ex - ew * 0.86f, ey - eh * 0.28f));
                    Close();
                });

                // 2-Layer Iris + Pupil + Catchlight(s) with living gaze offset
                float maxGazeX = Mathf.Max(.4f, ew - irisR - 1.3f);
                float maxGazeY = Mathf.Max(.15f, eh * .89f - irisR);
                float ix = ex - s * 0.20f + Mathf.Clamp(_af.gazeX, -maxGazeX, maxGazeX);
                float iy = ey + Mathf.Min(.2f, eh * .04f) + Mathf.Clamp(_af.gazeY, -maxGazeY, maxGazeY);
                float irY = Mathf.Min(irisR, eh * .88f);

                FillEllipse(irisTopShade, ix, iy, irisR, irY);
                FillEllipse(irisCol, ix, iy + irY * .22f, irisR * .88f, irY * .77f);

                // Crisp primary glossy catchlight
                FillEllipse(Color.white, ix - irisR * 0.32f, iy - irY * 0.32f,
                    Mathf.Max(1.0f, irisR * 0.27f), Mathf.Max(1.0f, irY * 0.27f));

                // Excited extra sparkle dot + tiny star glint
                if (_emo.sparkleBoost > 0.15f)
                {
                    float sp = _emo.sparkleBoost;
                    FillEllipse(Alpha(Color.white, 0.92f * sp), ix + irisR * 0.32f, iy + irY * 0.28f,
                        irisR * 0.16f * sp, irY * 0.16f * sp);
                    FillEllipse(Alpha(Hex("#FFF6C4"), 0.85f * sp), ix + irisR * 0.34f, iy - irY * 0.34f,
                        irisR * 0.13f * sp, irY * 0.13f * sp);
                }

                // Tear pool glistening on lower eyelid (Sad / Crying)
                if (_emo.tearPool > 0.05f)
                {
                    Color tearCol = Alpha(Hex("#9FD7FF"), 0.78f * _emo.tearPool);
                    FillPath(tearCol, () =>
                    {
                        Begin(P(ex - ew * 0.80f, ey + eh * 0.46f));
                        QuadTo(P(ex, ey + eh * 1.08f), P(ex + ew * 0.80f, ey + eh * 0.46f));
                        QuadTo(P(ex, ey + eh * 0.62f), P(ex - ew * 0.80f, ey + eh * 0.46f));
                        Close();
                    });
                    FillEllipse(Alpha(Color.white, 0.85f * _emo.tearPool), ex - ew * 0.26f, ey + eh * 0.74f, 1.25f, 0.75f);
                }

                // A lifted cheek follows the eye corners, with a soft smile arc at the centre.
                if (_emo.lowerLidLift > .02f)
                {
                    float lift = _emo.lowerLidLift;
                    FillPath(skin.Base, () =>
                    {
                        Begin(Eye(-1.03f, .32f));
                        CubicTo(Eye(-.67f, 1.2f - lift), Eye(.62f, 1.2f - lift), Eye(1.03f, .27f));
                        LineTo(Eye(1.03f, 1.25f));
                        LineTo(Eye(-1.03f, 1.25f));
                        Close();
                    });
                }

                // Follow the expression angle while the upper lid blinks.
                if (lidCover > 0.01f)
                {
                    float coverY = Mathf.Lerp(ey - eh - 0.5f, ey + eh * 0.68f, lidCover);
                    // Angle lid inner/outer edges for Angry (\/) or Sad (/\)
                    float angSpan = _emo.upperLidAngle * eh * 0.38f;
                    float yIn = coverY + angSpan;
                    float yOut = coverY - angSpan * .65f;
                    float yLeft = s < 0 ? yOut : yIn;
                    float yRight = s < 0 ? yIn : yOut;

                    FillPath(skin.Base, () =>
                    {
                        Begin(P(ex - ew * 1.12f, ey - eh - 3.0f));
                        LineTo(P(ex + ew * 1.12f, ey - eh - 3.0f));
                        LineTo(P(ex + ew * 1.12f, yRight));
                        QuadTo(P(ex, (yLeft + yRight) * 0.5f - eh * 0.16f * (1f - lidCover)), P(ex - ew * 1.12f, yLeft));
                        Close();
                    });

                    // Crisp upper lash line right along the lowered eyelid edge
                    _p.strokeColor = lashCol;
                    _p.lineWidth = S(1.8f);
                    Begin(P(ex - s * ew * 0.94f, yIn));
                    QuadTo(P(ex, (yIn + yOut) * 0.5f - eh * 0.18f * (1f - lidCover)), P(ex + s * ew * 1.02f, yOut));
                    _p.Stroke();
                }
                else
                {
                    float flick = _data.gender == "female" ? 1.26f : 1.04f;
                    FillPath(lashCol, () =>
                    {
                        Begin(Eye(-1.04f, .1f));
                        CubicTo(Eye(-.82f, -1.18f), Eye(.42f, -1.5f), Eye(.9f, -.59f));
                        QuadTo(Eye(1, -.46f), Eye(flick, -.55f));
                        QuadTo(Eye(1.1f, -.26f), Eye(.96f, .12f));
                        CubicTo(Eye(.58f, -1.07f), Eye(-.56f, -.99f), Eye(-1.04f, .1f));
                        Close();
                    });
                }

                // Rolling Cozy Flat Vector teardrops on cheeks (Crying emotion)
                if (_emo.tearDrop > 0.05f)
                {
                    float tx = ex + s * (ew * 0.42f);
                    float ty = ey + eh + 3.2f + (s > 0 ? 3.2f : 0.8f);
                    float sc = _emo.tearDrop;
                    FillPath(Alpha(Hex("#82CCFF"), 0.88f * sc), () =>
                    {
                        Begin(P(tx, ty - 3.4f * sc));
                        CubicTo(P(tx + 2.6f * sc, ty + 0.5f), P(tx + 2.5f * sc, ty + 3.4f * sc), P(tx, ty + 3.6f * sc));
                        CubicTo(P(tx - 2.5f * sc, ty + 3.4f * sc), P(tx - 2.6f * sc, ty + 0.5f), P(tx, ty - 3.4f * sc));
                        Close();
                    });
                    FillEllipse(Alpha(Color.white, 0.88f * sc), tx - 0.7f * sc, ty + 0.8f * sc, 0.75f * sc, 1.05f * sc);
                }
            }
        }

        void DrawBrows(Looks L, Color browCol, RigMetrics r)
        {
            float thick = Mathf.Lerp(1.8f, 3.9f, L.Get("browThick")) * (1f + .15f * r.maturity);
            float arch = Mathf.Clamp(Mathf.Lerp(0.8f, 4.2f, L.Get("browArch")) + _emo.browArchDelta, -0.5f, 6.2f);
            float by = r.browY - (_data.glasses == "none" ? 0 : 2.2f);

            foreach (int s in new[] { -1, 1 })
            {
                float bx = r.cx + s * r.eyeGap;
                float drop = s < 0 ? _emo.browDropL : _emo.browDropR;
                float emoTilt = s < 0 ? _emo.browTiltL : _emo.browTiltR; // + = angry \/ , - = sad /\

                // Inner end (near nose) vs outer end (near temple)
                float yIn = by + 0.9f + drop + emoTilt * 0.65f;
                float yOut = by + 1.2f + drop - emoTilt * 0.55f;
                float yMid = (yIn + yOut) * 0.5f - arch;

                Vector2 B(float x, float y) => P(bx + s * x * (1f + .07f * r.maturity), y);
                FillPath(browCol, () =>
                {
                    Begin(B(-8, yIn + thick * .4f));
                    CubicTo(B(-9, yIn - thick), B(4, yMid - thick), B(10, yOut));
                    QuadTo(B(9.5f, yOut + .6f), B(8, yOut + .5f));
                    QuadTo(B(1, yMid + thick * .6f), B(-6, yIn + thick * .55f));
                    QuadTo(B(-8, yIn + thick * .9f), B(-8, yIn + thick * .4f));
                    Close();
                });
            }
        }

        void DrawNose(Looks L, SkinPal skin, RigMetrics r)
        {
            float sz = Mathf.Lerp(.82f, 1.25f, L.Get("noseSize"));
            float shape = L.Get("noseShape");
            float cx = r.cx, ny = r.noseY;

            float bend = (2.1f + shape * 2.4f) * sz;
            StrokeCurve(skin.Nose, 1.55f * sz, P(cx + .5f, ny - 6.0f * sz),
                P(cx, ny - 2.2f * sz), P(cx - bend * .62f, ny + .7f * sz));
            StrokeCurve(skin.Nose, 1.55f * sz, P(cx - bend * .62f, ny + .7f * sz),
                P(cx - bend, ny + 3.1f * sz), P(cx + bend * .44f, ny + 4.6f * sz));
        }

        void DrawMouth(Looks L, SkinPal skin, Color lipColor, RigMetrics r)
        {
            float cx = r.cx, my = r.mouthY;
            float mw = Mathf.Lerp(8.6f, 13.6f, L.Get("mouthWidth"));
            float smile = L.Get("smile");
            float lipStrength = L.Get("lips");
            Color lineCol = Color.Lerp(skin.DefaultLip, ShiftHSV(lipColor, 0f, 0.05f, -0.15f), lipStrength * 0.85f);

            // Procedural talking override when Talking = true
            if (_af.talkOpen > 0.16f)
            {
                float openH = Mathf.Lerp(2.4f, 6.8f, _af.talkOpen);
                float tw = mw * Mathf.Lerp(0.65f, 0.92f, _af.talkOpen);
                FillEllipse(Hex("#9A3D4B"), cx, my + 1.2f, tw * 0.78f, openH * 0.55f);
                FillEllipse(Hex("#E97280"), cx, my + 1.2f + openH * 0.26f, tw * 0.42f, openH * 0.22f);
                return;
            }

            switch (_emo.mouth)
            {
                case MouthStyle.HappySmile:
                    DrawOpenDSmile(cx, my - 0.2f, Mathf.Max(mw * 1.08f, 10.5f), 9.6f, lipStrength, lipColor);
                    return;

                case MouthStyle.ExcitedGrin:
                    DrawOpenDSmile(cx, my - 0.6f, Mathf.Max(mw * 1.18f, 11.2f), 11f, lipStrength, lipColor);
                    return;

                case MouthStyle.ConfidentGrin:
                {
                    // Energetic confident slight-asymmetric grin (distinct from pure warm Happy)
                    float cw = Mathf.Max(mw * 1.05f, 10.2f);
                    FillPath(Hex("#9A3D4B"), () =>
                    {
                        Begin(P(cx - cw * 0.85f, my + 0.4f));
                        QuadTo(P(cx + 1.0f, my + 0.2f), P(cx + cw * 1.05f, my - 2.2f));
                        CubicTo(P(cx + cw * 0.80f, my + 6.4f), P(cx - cw * 0.65f, my + 6.2f), P(cx - cw * 0.85f, my + 0.4f));
                        Close();
                    });
                    FillPath(Color.white, () =>
                    {
                        Begin(P(cx - cw * 0.70f, my + 0.6f));
                        QuadTo(P(cx + 0.8f, my + 0.3f), P(cx + cw * 0.85f, my - 1.4f));
                        LineTo(P(cx + cw * 0.74f, my + 1.4f));
                        QuadTo(P(cx + 0.4f, my + 2.6f), P(cx - cw * 0.62f, my + 2.4f));
                        Close();
                    });
                    FillEllipse(Hex("#E97280"), cx + 0.4f, my + 4.0f, cw * 0.36f, 1.35f);
                    return;
                }

                case MouthStyle.SmugSmirk:
                    StrokeCurve(lineCol, 2.25f,
                        P(cx - mw * 0.65f, my + 0.8f),
                        P(cx + mw * 0.15f, my + 1.8f),
                        P(cx + mw * 0.95f, my - 2.6f));
                    FillEllipse(Alpha(skin.Shadow, 0.45f), cx + 0.6f, my + 3.6f, mw * 0.26f, 0.95f);
                    return;

                case MouthStyle.ThinkingPurse:
                    StrokeCurve(lineCol, 1.8f,
                        P(cx - 2.2f, my + 0.8f),
                        P(cx + 2.4f, my - 0.5f),
                        P(cx + 5.8f, my + 0.6f));
                    FillEllipse(Alpha(skin.Shadow, 0.42f), cx + 1.8f, my + 3.2f, 2.4f, 0.9f);
                    return;

                case MouthStyle.ShySmile:
                    StrokeCurve(lineCol, 2.0f,
                        P(cx - 5.0f, my + 0.3f),
                        P(cx, my + 2.8f),
                        P(cx + 5.0f, my + 0.3f));
                    FillEllipse(Alpha(skin.Shadow, 0.40f), cx, my + 3.9f, 2.3f, 0.85f);
                    return;

                case MouthStyle.SurprisedO:
                    FillEllipse(Hex("#9A3D4B"), cx, my + 1.6f, 4.4f, 5.2f);
                    FillEllipse(Hex("#E97280"), cx, my + 4.0f, 2.6f, 1.7f);
                    return;

                case MouthStyle.NervousWave:
                    // Clean smooth tense S-wave squiggle
                    _p.strokeColor = lineCol;
                    _p.lineWidth = S(2.15f);
                    Begin(P(cx - mw * 0.82f, my + 1.2f));
                    CubicTo(P(cx - mw * 0.40f, my - 2.2f), P(cx - mw * 0.12f, my + 3.2f), P(cx, my + 0.6f));
                    CubicTo(P(cx + mw * 0.14f, my - 2.0f), P(cx + mw * 0.44f, my + 3.2f), P(cx + mw * 0.82f, my + 0.6f));
                    _p.Stroke();
                    return;

                case MouthStyle.AnnoyedFlat:
                    StrokeCurve(lineCol, 2.2f,
                        P(cx - mw * 0.72f, my + 1.4f),
                        P(cx, my + 0.4f),
                        P(cx + mw * 0.78f, my + 1.9f));
                    FillEllipse(Alpha(skin.Shadow, 0.42f), cx, my + 3.6f, mw * 0.25f, 0.9f);
                    return;

                case MouthStyle.AngryFrown:
                {
                    // Bold crisp inverted-D open scowl with clenched upper teeth (reads unmistakably even in tiny circles!)
                    float aw = Mathf.Max(mw * 0.92f, 8.8f);
                    FillPath(Hex("#8F3242"), () =>
                    {
                        Begin(P(cx - aw, my + 4.4f));
                        QuadTo(P(cx, my - 2.6f), P(cx + aw, my + 4.4f));
                        QuadTo(P(cx, my + 5.8f), P(cx - aw, my + 4.4f));
                        Close();
                    });
                    FillPath(Color.white, () =>
                    {
                        float tw = aw * 0.78f;
                        Begin(P(cx - tw, my + 3.2f));
                        QuadTo(P(cx, my - 1.4f), P(cx + tw, my + 3.2f));
                        QuadTo(P(cx, my + 2.2f), P(cx - tw, my + 3.2f));
                        Close();
                    });
                    return;
                }

                case MouthStyle.SadPout:
                    StrokeCurve(lineCol, 2.2f,
                        P(cx - mw * 0.72f, my + 2.6f),
                        P(cx, my - 1.4f),
                        P(cx + mw * 0.72f, my + 2.6f));
                    FillEllipse(Alpha(skin.Shadow, 0.46f), cx, my + 4.0f, mw * 0.28f, 0.95f);
                    return;

                case MouthStyle.CryingSob:
                    FillPath(Hex("#9A3D4B"), () =>
                    {
                        Begin(P(cx - mw * 0.78f, my + 3.8f));
                        QuadTo(P(cx, my - 2.6f), P(cx + mw * 0.78f, my + 3.8f));
                        CubicTo(P(cx + mw * 0.52f, my + 6.8f), P(cx - mw * 0.52f, my + 6.8f), P(cx - mw * 0.78f, my + 3.8f));
                        Close();
                    });
                    FillEllipse(Hex("#E97280"), cx, my + 4.3f, mw * 0.36f, 1.4f);
                    return;

                case MouthStyle.TiredOpen:
                    FillEllipse(Hex("#9A3D4B"), cx, my + 1.4f, 3.8f, 2.5f);
                    FillEllipse(Alpha(skin.Shadow, 0.45f), cx, my + 5.2f, 2.4f, 0.9f);
                    return;

                default: // Neutral — exact CharacterData.looks sliders
                    if (smile > 0.72f)
                    {
                        float openH = Mathf.Lerp(4.8f, 8.2f, (smile - 0.72f) / 0.28f);
                        DrawOpenDSmile(cx, my, mw, openH, lipStrength, lipColor);
                    }
                    else
                    {
                        float curveDip = Mathf.Lerp(-1.4f, 4.8f, smile / 0.72f);
                        if (lipStrength > 0.12f)
                            FillEllipse(Alpha(lipColor, lipStrength * 0.55f), cx, my + curveDip * 0.45f + 0.6f, mw * 0.76f, 2.3f + lipStrength * 1.1f);

                        StrokeCurve(lineCol, 1.8f,
                            P(cx - mw * .96f, my),
                            P(cx, my + curveDip),
                            P(cx + mw * .96f, my));
                        if (lipStrength > .3f)
                            FillEllipse(Alpha(skin.Shadow, .3f * lipStrength), cx, my + curveDip * .5f + 3, mw * .35f, .9f);
                    }
                    return;
            }
        }

        void DrawOpenDSmile(float cx, float my, float mw, float openH, float lipStrength, Color lipColor)
        {
            if (lipStrength > 0.15f)
                FillEllipse(Alpha(lipColor, lipStrength * 0.48f), cx, my + openH * 0.45f, mw * 1.02f, openH * 0.65f);

            FillPath(Hex("#9A3D4B"), () =>
            {
                Begin(P(cx - mw, my - 1.0f));
                QuadTo(P(cx, my + 0.4f), P(cx + mw, my - 1.0f));
                CubicTo(P(cx + mw * 0.84f, my + openH + 1.0f), P(cx - mw * 0.84f, my + openH + 1.0f), P(cx - mw, my - 1.0f));
                Close();
            });

            float tw = mw * 0.82f;
            FillPath(Color.white, () =>
            {
                Begin(P(cx - tw, my - 0.5f));
                QuadTo(P(cx, my + 0.3f), P(cx + tw, my - 0.5f));
                LineTo(P(cx + tw * 0.92f, my + 2.0f));
                QuadTo(P(cx, my + 2.5f), P(cx - tw * 0.92f, my + 2.0f));
                Close();
            });

            if (openH > 4)
                FillEllipse(Hex("#DD7572"), cx, my + openH * .64f, mw * .48f, openH * .17f);
        }

        // Cozy Flat Vector sky-blue sweat drop near right temple (Nervous emotion)
        void DrawSweatDrop(RigMetrics r, float amount)
        {
            float sx = r.cx + r.hw * 0.78f;
            float sy = 76.5f;
            float sc = Mathf.Lerp(0.6f, 1.0f, amount);
            FillPath(Alpha(Hex("#74C2FA"), 0.92f * amount), () =>
            {
                Begin(P(sx, sy - 6.2f * sc));
                CubicTo(P(sx + 4.4f * sc, sy + 0.6f), P(sx + 4.2f * sc, sy + 5.8f * sc), P(sx, sy + 6.0f * sc));
                CubicTo(P(sx - 4.2f * sc, sy + 5.8f * sc), P(sx - 4.4f * sc, sy + 0.6f), P(sx, sy - 6.2f * sc));
                Close();
            });
            FillEllipse(Alpha(Color.white, 0.88f * amount), sx - 1.2f * sc, sy + 1.5f * sc, 1.1f * sc, 1.6f * sc, 0.2f);
        }

        // =====================================================================
        // LAYER 1, 10–12: Hairstyles (All 20 Styles + 15 Hair Sliders)
        // =====================================================================

        void DrawBackHair(string id, HairPal hair, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, domeW = r.domeW;
            float crownY = r.frontTopY + 2.5f;
            float vx = VolX * 0.7f;
            float bx = BackX * 0.75f;

            switch (id)
            {
                case "earbob":
                case "bangs_bob":
                {
                    bool ear = id == "earbob";
                    float bot = ear
                        ? 128f + (_hLen - 0.5f) * 20f
                        : 138f + (_hLen - 0.5f) * 26f;
                    float sideOut = hw + (ear ? 9.5f : 11.8f) + vx + Mathf.Max(0f, bx * 0.35f);
                    float lowerOut = sideOut + (ear ? 0.5f : 2.5f) + bx * 0.45f;

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW, crownY), P(cx + sideOut + 2f, 56f), P(cx + sideOut, 96f));
                        CubicTo(P(cx + lowerOut + 2f, bot - 16f), P(cx + hw + (ear ? 4f : 7f) + bx * 0.3f, bot), P(cx + hw - 7f, bot + 3f));
                        QuadTo(P(cx, bot + 7f), P(cx - hw + 7f, bot + 3f));
                        CubicTo(P(cx - hw - (ear ? 4f : 7f) - bx * 0.3f, bot), P(cx - lowerOut - 2f, bot - 16f), P(cx - sideOut, 96f));
                        CubicTo(P(cx - sideOut - 2f, 56f), P(cx - domeW, crownY), P(cx, crownY));
                        Close();
                    });
                    break;
                }
                case "long_loose":
                {
                    float bot = 188f + (_hLen - 0.5f) * 24f;
                    float sideOut = hw + 11.5f + vx;
                    float lowerOut = sideOut + 5f + bx * 0.55f;

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW + 1f, crownY), P(cx + sideOut + 3f, 58f), P(cx + sideOut + 2f, 112f));
                        CubicTo(P(cx + lowerOut + 4f, 152f), P(cx + lowerOut + 1f, bot), P(cx + hw - 2f, bot + 7f));
                        QuadTo(P(cx, bot + 10f), P(cx - hw + 2f, bot + 7f));
                        CubicTo(P(cx - lowerOut - 1f, bot), P(cx - lowerOut - 4f, 152f), P(cx - sideOut - 2f, 112f));
                        CubicTo(P(cx - sideOut - 3f, 58f), P(cx - domeW - 1f, crownY), P(cx, crownY));
                        Close();
                    });
                    break;
                }
                case "ponytail":
                {
                    float tailLen = 144f + (_hLen - 0.5f) * 32f;
                    float tieLift = Mathf.Lerp(-8f, 16f, _hTie);
                    float anchorY = Mathf.Max(14f, 44f - tieLift);
                    float anchorX = cx + hw * 0.58f + vx * 0.3f;
                    float tailWide = 16f + bx * 0.35f;

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW, crownY), P(cx + hw + 6f, 58f), P(cx + hw + 3f, 102f));
                        CubicTo(P(cx + hw - 2f, 124f), P(cx + 14f, 132f), P(cx, 132f));
                        CubicTo(P(cx - 14f, 132f), P(cx - hw + 2f, 124f), P(cx - hw - 3f, 102f));
                        CubicTo(P(cx - hw - 6f, 58f), P(cx - domeW, crownY), P(cx, crownY));
                        Close();
                    });

                    FillPath(hair.Back, () =>
                    {
                        Begin(P(anchorX - 8f, anchorY - 4f));
                        CubicTo(
                            P(anchorX + 26f + tailWide * 0.5f, Mathf.Max(6f, anchorY - 14f)),
                            P(anchorX + 34f + tailWide, anchorY + 38f),
                            P(anchorX + 24f + tailWide * 0.6f, tailLen - 16f));
                        CubicTo(
                            P(anchorX + 20f + tailWide * 0.3f, tailLen),
                            P(anchorX + 8f, tailLen + 4f),
                            P(anchorX + 2f, tailLen));
                        CubicTo(
                            P(anchorX + 12f, tailLen - 14f),
                            P(anchorX + 12f, anchorY + 42f),
                            P(anchorX - 2f, anchorY + 14f));
                        Close();
                    });

                    FillPath(hair.Base, () =>
                    {
                        Begin(P(anchorX, anchorY + 2));
                        CubicTo(P(anchorX + 38, anchorY - 14), P(anchorX + 22, tailLen - 64), P(anchorX + tailWide + 22, tailLen - 43));
                        CubicTo(P(anchorX + tailWide + 31, tailLen - 21), P(anchorX + 26, tailLen - 5), P(anchorX + 17, tailLen + 2));
                        QuadTo(P(anchorX + 25, tailLen - 10), P(anchorX + 24, tailLen - 24));
                        QuadTo(P(anchorX + 21, tailLen - 12), P(anchorX + 12, tailLen - 10));
                        CubicTo(P(anchorX + 26, tailLen - 39), P(anchorX + 4, tailLen - 49), P(anchorX, anchorY + 2));
                        Close();
                    });

                    FillEllipse(Hex("#2A3D6E"), anchorX + 2f, anchorY + 2f, 6.2f, 3.8f, 0.55f);
                    break;
                }
                case "braids":
                {
                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx, crownY));
                        CubicTo(P(cx + domeW, crownY), P(cx + hw + 8f, 58f), P(cx + hw + 4f, 108f));
                        CubicTo(P(cx + hw + 1f, 126f), P(cx + hw - 10f, 134f), P(cx, 134f));
                        CubicTo(P(cx - hw + 10f, 134f), P(cx - hw - 1f, 126f), P(cx - hw - 4f, 108f));
                        CubicTo(P(cx - hw - 8f, 58f), P(cx - domeW, crownY), P(cx, crownY));
                        Close();
                    });
                    break;
                }
                case "bun":
                {
                    float bunR = 14f + _hBun * 8f;
                    float bunY = Mathf.Max(bunR + 2.5f, r.frontTopY - bunR * .46f);
                    Vector2 Bun(float x, float y) => P(cx + x * bunR, bunY + y * bunR);
                    FillPath(hair.Back, () =>
                    {
                        Begin(Bun(-.76f, .85f));
                        CubicTo(Bun(-1.82f, -.06f), Bun(-.62f, -1.24f), Bun(.17f, -1));
                        CubicTo(Bun(1.33f, -.89f), Bun(1.54f, .44f), Bun(.58f, .86f));
                        Close();
                    });
                    FillPath(hair.Base, () =>
                    {
                        Begin(Bun(-1.08f, .12f));
                        CubicTo(Bun(-1, -1.18f), Bun(.83f, -1.32f), Bun(1.03f, .1f));
                        QuadTo(Bun(.5f, -.54f), Bun(-.7f, .62f));
                        QuadTo(Bun(-.6f, .17f), Bun(-.12f, -.25f));
                        QuadTo(Bun(-.54f, -.22f), Bun(-1.08f, .12f));
                        Close();
                    });
                    FillPath(hair.Highlight, () =>
                    {
                        Begin(Bun(-.71f, -.21f));
                        QuadTo(Bun(-.36f, -.99f), Bun(.43f, -.68f));
                        QuadTo(Bun(-.04f, -.67f), Bun(-.21f, -.4f));
                        QuadTo(Bun(-.33f, -.54f), Bun(-.71f, -.21f));
                        Close();
                    });
                    FillEllipse(Hex("#2A3D6E"), cx, bunY + bunR * .73f, bunR * .78f, 3.2f);
                    break;
                }
                case "curly":
                {
                    float curlScale = 0.86f + _hCurl * 0.26f;
                    float sc = hw / 41f;
                    float[,] puffs =
                    {
                        { -42f, 62f, 15.2f }, { -46f, 84f, 16.2f }, { -43f, 108f, 15.2f }, { -35f, 128f, 14.2f },
                        {  42f, 62f, 15.2f }, {  46f, 84f, 16.2f }, {  43f, 108f, 15.2f }, {  35f, 128f, 14.2f },
                        { -26f, 39f, 17.0f }, {   0f, 34f, 18.8f }, {  26f, 39f, 17.0f },
                    };
                    float extraY = (_hLen - 0.5f) * 14f;
                    for (int i = 0; i < puffs.GetLength(0); i++)
                    {
                        float px = cx + puffs[i, 0] * sc + Mathf.Sign(puffs[i, 0]) * (vx * 0.4f + bx * 0.25f);
                        float py = puffs[i, 1] + (puffs[i, 1] > 100f ? extraY : -VolY * 0.32f);
                        float pr = (puffs[i, 2] + vx * 0.28f) * curlScale;
                        FillEllipse(hair.Back, px, py, pr, pr);
                    }
                    break;
                }
            }
        }

        void DrawFrontHair(string id, HairPal hair, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, domeW = r.domeW;
            float topY = r.frontTopY;
            float vx = VolX * 0.55f;
            float lenOff = (_hLen - 0.5f) * 10f;
            float bangBase = 68.5f + BangY * 0.65f + lenOff * 0.35f;
            float partX = cx + PartOffset * 0.55f;

            switch (id)
            {
                case "buzz":
                {
                    float bTop = 36f - _hLen * 3f;
                    float hairline = 59f + BangY * 0.4f;
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw + 1f, 82f));
                        CubicTo(P(cx - hw - 2f, 50f), P(cx - domeW * 0.88f, bTop), P(cx, bTop));
                        CubicTo(P(cx + domeW * 0.88f, bTop), P(cx + hw + 2f, 50f), P(cx + hw - 1f, 82f));
                        QuadTo(P(cx + hw - 5f, hairline + 3f), P(cx, hairline));
                        QuadTo(P(cx - hw + 5f, hairline + 3f), P(cx - hw + 1f, 82f));
                        Close();
                    });
                    return;
                }
                case "crew":
                {
                    float bY = Mathf.Clamp(64f + BangY * 0.55f + lenOff * 0.4f, 56f, 75f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw + 1f, 92f));
                        CubicTo(P(cx - hw - 6f - vx, 53f), P(cx - domeW, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW, topY + 1f), P(cx + hw + 6f + vx, 53f), P(cx + hw - 1f, 92f));
                        CubicTo(P(cx + hw - 2f, 78f), P(cx + hw - 4f, 67f), P(cx + hw - 7f, bY - 2f));
                        QuadTo(P(partX + 6f, bY - 5f), P(partX, bY - 8f));
                        QuadTo(P(cx - 14f, bY + 3f), P(cx - hw + 7f, bY));
                        CubicTo(P(cx - hw + 3f, 70f), P(cx - hw + 1f, 80f), P(cx - hw + 1f, 92f));
                        Close();
                    });
                    break;
                }
                case "twoblock":
                {
                    float bY = Mathf.Clamp(71 + BangY * .65f + lenOff * .5f, 62, 78);
                    float split = Mathf.Min(partX + 14, cx + hw - 18);
                    // Close-cut temples under a swept, layered fringe.
                    FillPath(hair.Back, () =>
                    {
                        Begin(P(cx - hw + 2, 96));
                        CubicTo(P(cx - hw - 9, 55), P(cx - 19, 44), P(cx, 45));
                        CubicTo(P(cx + 23, 44), P(cx + hw + 9, 54), P(cx + hw - 2, 96));
                        LineTo(P(cx + hw - 5, 69));
                        QuadTo(P(split, 41), P(cx - hw + 5, 71));
                        Close();
                    });
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 6 - vx, 72));
                        QuadTo(P(cx - hw - 7, 61), P(cx - hw + 1, 50));
                        QuadTo(P(cx - hw - 3, 51), P(cx - hw - 6, 47));
                        CubicTo(P(cx - 26, topY + 15), P(cx - 16, topY - 8), P(cx + 8, topY));
                        QuadTo(P(cx + 18, topY + 3), P(split + 6, topY + 10));
                        CubicTo(P(cx + hw + 5, topY + 10), P(cx + hw + 8 + vx, 64), P(cx + hw + 5, 74));
                        LineTo(P(cx + hw + 2, 70));
                        LineTo(P(cx + hw + 2, 76));
                        QuadTo(P(split + 11, bY + 4), P(split + 3, bY - 13));
                        QuadTo(P(split - 8, bY), P(split - 20, bY));
                        QuadTo(P(split - 14, bY - 6), P(split - 10, bY - 12));
                        QuadTo(P(split - 21, bY + 1), P(cx - 22, bY + 1));
                        LineTo(P(cx - 17, bY - 6));
                        QuadTo(P(cx - hw + 6, bY + 4), P(cx - hw - 3, bY + 3));
                        LineTo(P(cx - hw - 2, bY - 1));
                        Close();
                    });
                    break;
                }
                case "earbob":
                {
                    float bY = Mathf.Clamp(bangBase - 1f, 57f, 77f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 3f, 102f));
                        CubicTo(P(cx - hw - 9f - vx, 56f), P(cx - domeW - 1f, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW + 1f, topY + 1f), P(cx + hw + 9f + vx, 56f), P(cx + hw + 3f, 102f));
                        CubicTo(P(cx + hw - 1f, 88f), P(cx + hw - 3f, 76f), P(cx + hw - 6f, 67f));
                        QuadTo(P(cx + 20f, bY + 1f), P(cx + 12f, bY - 6f));
                        CubicTo(P(cx + 4f, bY + 3f), P(cx - 16f, bY + 4f), P(cx - hw + 6f, 69f));
                        CubicTo(P(cx - hw + 3f, 78f), P(cx - hw + 1f, 88f), P(cx - hw - 3f, 102f));
                        Close();
                    });
                    break;
                }
                case "bangs_bob":
                case "long_loose":
                {
                    float bY = Mathf.Clamp(bangBase, 58f, 79f);
                    float dropY = id == "long_loose" ? 124f : 114f;
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 4f, dropY));
                        CubicTo(P(cx - hw - 10f - vx, 56f), P(cx - domeW - 2f, topY), P(cx, topY));
                        CubicTo(P(cx + domeW + 2f, topY), P(cx + hw + 10f + vx, 56f), P(cx + hw + 4f, dropY));
                        CubicTo(P(cx + hw + 1f, 100f), P(cx + hw - 1f, 82f), P(cx + hw - 6.5f, 68f));
                        QuadTo(P(cx + 21f, bY + 2f), P(cx + 13f, bY));
                        QuadTo(P(cx + 8, bY - 5), P(cx + 6, bY - 15));
                        QuadTo(P(cx + 6, bY - 5), P(cx + 10, bY + 1));
                        QuadTo(P(cx - 2, bY + 2), P(cx - 7, bY));
                        QuadTo(P(cx - 12, bY - 7), P(cx - 12, bY - 18));
                        QuadTo(P(cx - 16, bY - 5), P(cx - 13, bY + 1));
                        QuadTo(P(cx - 24f, bY + 1f), P(cx - hw + 6.5f, 68f));
                        CubicTo(P(cx - hw + 1f, 82f), P(cx - hw - 1f, 100f), P(cx - hw - 4f, dropY));
                        Close();
                    });
                    break;
                }
                case "braids":
                {
                    float bDrop = Mathf.Clamp(51f + BangY * .55f, 47f, 66f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 2f, 98f));
                        CubicTo(P(cx - hw - 8f - vx, 56f), P(cx - domeW, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW, topY + 1f), P(cx + hw + 8f + vx, 56f), P(cx + hw + 2f, 98f));
                        CubicTo(P(cx + hw - 2f, 78f), P(partX + 6f, bDrop + 23f), P(partX, bDrop));
                        CubicTo(P(partX - 6f, bDrop + 23f), P(cx - hw + 2f, 78f), P(cx - hw - 2f, 98f));
                        Close();
                    });
                    break;
                }
                case "ponytail":
                case "bun":
                {
                    float bY = Mathf.Clamp(72f + BangY * 0.55f, 61f, 79f);
                    float px = Mathf.Clamp(partX + 5f, cx - 8f, cx + 18f);
                    FillPath(hair.Base, () =>
                    {
                        Begin(P(cx - hw - 2f, 95f));
                        CubicTo(P(cx - hw - 7f - vx, 54f), P(cx - domeW, topY + 1f), P(cx, topY + 1f));
                        CubicTo(P(cx + domeW, topY + 1f), P(cx + hw + 7f + vx, 54f), P(cx + hw + 2f, 95f));
                        CubicTo(P(cx + hw - 3f, 72f), P(cx + hw - 10f, 81f), P(px + 7f, bY - 4f));
                        QuadTo(P(px + 1f, bY - 11f), P(px - 1f, bY - 19f));
                        QuadTo(P(px - 5, bY - 4), P(cx - 14, bY + 1));
                        QuadTo(P(cx - 10, bY - 3), P(px - 10, bY - 11));
                        QuadTo(P(cx - 16, bY + 1), P(cx - hw + 5, 77));
                        QuadTo(P(cx - hw + 1f, 84f), P(cx - hw - 2f, 95f));
                        Close();
                    });
                    break;
                }
                case "curly":
                {
                    float curlScale = 0.86f + _hCurl * 0.24f;
                    float sc = hw / 41f;
                    float[,] frontPuffs =
                    {
                        { -32f, 54f, 14.0f }, { -16f, 47f, 15.0f }, {  2f, 45f, 16.0f }, { 18f, 48f, 15.0f }, { 33f, 55f, 14.0f },
                        { -25f, 64f, 10.0f }, {  -8f, 61f, 10.0f }, { 10f, 61f, 10.0f }, { 26f, 64f, 10.0f },
                    };
                    for (int i = 0; i < frontPuffs.GetLength(0); i++)
                    {
                        float px = cx + frontPuffs[i, 0] * sc;
                        float py = frontPuffs[i, 1] - VolY * 0.28f;
                        float pr = (frontPuffs[i, 2] + vx * 0.28f) * curlScale;
                        FillEllipse(hair.Base, px, py, pr, pr);
                    }
                    StrokeArc(hair.Highlight, 2.7f, cx - 16f * sc, 47f - VolY * 0.28f, 8.2f, 205f, 285f);
                    StrokeArc(hair.Highlight, 2.7f, cx + 3f * sc, 44f - VolY * 0.28f, 9.2f, 215f, 295f);
                    return;
                }
            }

            if (id is "bangs_bob" or "earbob" or "long_loose" or "ponytail" or "bun")
            {
                foreach (int side in new[] { -1, 1 })
                {
                    float end = id == "long_loose" ? 173 : id == "bangs_bob" ? 141 : 128;
                    end += lenOff;
                    bool tied = id is "ponytail" or "bun";
                    Vector2 Lock(float x, float y) => P(cx + side * (hw + x), y);
                    FillPath(hair.Base, () =>
                    {
                        Begin(Lock(-8, 59));
                        if (tied)
                        {
                            CubicTo(Lock(4, 77), Lock(-8, end - 21), Lock(4, end));
                            CubicTo(Lock(-13, end - 14), Lock(-1, 86), Lock(-8, 59));
                        }
                        else
                        {
                            CubicTo(Lock(17, 57), Lock(21, end - 12), Lock(6, end - 4));
                            QuadTo(Lock(11, end - 12), Lock(8, end - 25));
                            QuadTo(Lock(7, end - 5), Lock(-4, end));
                            LineTo(Lock(-3, end - 6));
                            QuadTo(Lock(-9, end), Lock(-14, end));
                            CubicTo(Lock(-2, end - 16), Lock(-3, 84), Lock(-8, 59));
                        }
                        Close();
                    });
                    if (!tied)
                        FillPath(hair.Strand, () =>
                        {
                            Begin(Lock(2, 84));
                            QuadTo(Lock(8, end - 16), Lock(-6, end - 3));
                            QuadTo(Lock(1, end - 18), Lock(2, 84));
                            Close();
                        });
                }
            }
            DrawHairHighlightRibbon(hair, cx, hw, topY);
        }

        void DrawFrontBraids(HairPal hair, RigMetrics r)
        {
            float lenOff = (_hLen - 0.5f) * 16f;
            float sizeK = Mathf.Lerp(0.76f, 1.22f, _hBraid);
            int segs = 5;
            float stepY = 12f + lenOff * .24f;

            foreach (int s in new[] { -1, 1 })
            {
                float startX = r.cx + s * (r.hw - 1f);
                float startY = 112f;

                FillEllipse(hair.Back, startX, startY + 4f, 6.2f * sizeK, 9.2f, s * 0.15f);

                float lastX = startX, lastY = startY;
                for (int i = 0; i < segs; i++)
                {
                    float bx = startX - s * (i * .65f);
                    float by = startY + 9f + i * stepY;
                    float w = (5.8f - i * .30f) * sizeK;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 Weave(float x, float y) => P(bx + side * w * x, by + y * stepY + side * 2);
                        FillPath(side == 1 ? hair.Back : hair.Base, () =>
                        {
                            Begin(Weave(1, -1));
                            CubicTo(Weave(2, -.4f), Weave(1.5f, .2f), Weave(-.45f, .84f));
                            CubicTo(Weave(-1, .1f), Weave(-.6f, -.4f), Weave(1, -1));
                            Close();
                        });
                    }

                    lastX = bx;
                    lastY = by + 5.8f * sizeK;
                }

                FillRoundRect(Hex("#F2C94C"), lastX - 4.6f * sizeK, lastY - 1.5f, 9.2f * sizeK, 3.0f, 1.5f);
                FillPath(hair.Base, () =>
                {
                    Begin(P(lastX - 3.4f * sizeK, lastY + 1.2f));
                    CubicTo(P(lastX - 4.5f * sizeK, lastY + 10f), P(lastX, lastY + 14.5f), P(lastX + s * 1.4f, lastY + 16.5f));
                    CubicTo(P(lastX + 4.5f * sizeK, lastY + 10f), P(lastX + 3.8f * sizeK, lastY + 5f), P(lastX + 3.4f * sizeK, lastY + 1.2f));
                    Close();
                });
            }
        }

        void DrawStudentHair(string id, HairPal hair, RigMetrics r)
        {
            float cx = r.cx, hw = r.hw, domeW = r.domeW;
            float sideLen = Tune("sideLength");
            float sweep = (Tune("sweep") - 0.5f) * 2f;
            float lift = Tune("lift");
            float texture = Tune("texture");
            float fringeCurve = Tune("fringeCurve");
            float partWidth = Tune("partWidth");

            float sp = 2.0f + sideLen * 3.5f + VolX * 0.35f;
            // Keep both temples inside the face contour down to the ear, even at minimum side length.
            float endY = r.earY - r.earRy + 3f + sideLen * 7f;
            float temple = r.earX - r.earRx * .35f;
            float topY = Mathf.Max(18f, 33f - _hLen * 3.5f - _hVol * 4.5f);
            float bangY = Mathf.Clamp(64f + _hLen * 6.5f + BangY * 0.55f, 55f, 78f);
            float partX = cx + Mathf.Lerp(-16f, 16f, _hPart);

            FillPath(hair.Base, () =>
            {
                Begin(P(cx - temple, endY));

                switch (id)
                {
                    case "short_quiff":
                    {
                        float qTop = Mathf.Max(13f, topY - 4f - lift * 8f);
                        float sx = sweep * 12f;
                        CubicTo(P(cx - hw - sp, 52f), P(cx - domeW * 0.92f, topY + 2f), P(cx - 10f + sx * 0.4f, qTop + 2f));
                        CubicTo(P(cx + 8f + sx, qTop - 5f), P(cx + domeW * 0.85f + sx * 0.3f, qTop + 2f), P(cx + hw + sp * 0.8f, 54f));
                        LineTo(P(cx + temple, endY));
                        break;
                    }
                    case "soft_spikes":
                    {
                        float[] weights = { 0.45f, 0.85f, 1.12f, 0.95f, 0.55f };
                        int n = weights.Length;
                        CubicTo(P(cx - hw - sp, 56f), P(cx - hw - sp * 0.6f, topY + 14f), P(cx - hw * 0.86f, topY + 10f));
                        for (int i = 0; i < n; i++)
                        {
                            float t1 = (i + 1) / (float)n;
                            float tm = (i + 0.48f + (i % 2 == 0 ? 0.04f : -0.04f)) / n;
                            float x1 = Mathf.Lerp(cx - hw * 0.86f, cx + hw * 0.86f, t1);
                            float xm = Mathf.Lerp(cx - hw * 0.86f, cx + hw * 0.86f, tm);
                            float y1 = topY + 10f - Mathf.Sin(t1 * Mathf.PI) * 11f;
                            float peak = (3.5f + lift * 6.5f + texture * 2.5f) * weights[i];
                            float ym = topY + 10f - Mathf.Sin(tm * Mathf.PI) * 11f - peak;
                            QuadTo(P(xm, Mathf.Max(10f, ym)), P(x1, y1));
                        }
                        CubicTo(P(cx + hw + sp * 0.6f, topY + 14f), P(cx + hw + sp, 56f), P(cx + temple, endY));
                        break;
                    }
                    case "short_waves":
                    {
                        float wave = _hCurl * 5;
                        CubicTo(P(cx - hw - sp, 64), P(cx - hw - sp, 52), P(cx - hw + 2, 44));
                        QuadTo(P(cx - hw - 2, 45), P(cx - hw - 7, 39));
                        CubicTo(P(cx - 24, 44), P(cx - 22, topY - 12 - wave), P(cx + 6, topY));
                        CubicTo(P(cx + 28, topY - 9), P(cx + hw, 49 - wave), P(cx + hw + 8, 48));
                        QuadTo(P(cx + hw + 7, 51), P(cx + hw + 2, 52));
                        QuadTo(P(cx + hw + 9, 65), P(cx + temple, endY));
                        break;
                    }
                    default:
                    {
                        CubicTo(P(cx - hw - sp, 54f), P(cx - domeW, topY), P(cx, topY));
                        CubicTo(P(cx + domeW, topY), P(cx + hw + sp, 54f), P(cx + temple, endY));
                        break;
                    }
                }

                CubicTo(P(cx + hw - 3f, endY - 8f), P(cx + hw - 4f, bangY + 2f), P(cx + hw - 6f, bangY - 3f));

                switch (id)
                {
                    case "side_part":
                    case "ivy_league":
                    {
                        float px = Mathf.Clamp(partX + 6f, cx - 12f, cx + 22f);
                        float dip = id == "ivy_league" ? -2.5f : 5.5f;
                        QuadTo(P(px + 9f, bangY - 6f), P(px, bangY - 10f));
                        CubicTo(P(px - 5f, bangY + dip), P(cx - 16f, bangY + dip + 2f), P(cx - hw + 6f, bangY));
                        break;
                    }
                    case "side_fringe":
                    {
                        float dir = sweep >= 0f ? 1f : -1f;
                        CubicTo(
                            P(cx + 16f, bangY - 2f - dir * 4f),
                            P(cx - 10f, bangY + 8f + dir * 4f),
                            P(cx - hw + 6f, bangY + 4f + dir * 3f));
                        break;
                    }
                    case "french_crop":
                    {
                        float[] stops = { 0f, 0.22f, 0.48f, 0.72f, 1f };
                        float depth = 2.2f + texture * 4.2f;
                        for (int i = 0; i < stops.Length - 1; i++)
                        {
                            float xm = Mathf.Lerp(cx + hw - 8f, cx - hw + 8f, (stops[i] + stops[i + 1]) * 0.5f);
                            float xe = Mathf.Lerp(cx + hw - 8f, cx - hw + 8f, stops[i + 1]);
                            float d = depth * (i % 2 == 0 ? 1.0f : 0.72f);
                            QuadTo(P(xm, bangY + d), P(xe, bangY - 1.5f));
                        }
                        break;
                    }
                    case "caesar":
                    {
                        float drop = 2f + fringeCurve * 10f;
                        QuadTo(P(cx, bangY + drop), P(cx - hw + 6f, bangY - 2f));
                        break;
                    }
                    case "short_quiff":
                    {
                        CubicTo(
                            P(cx + 18f, bangY - 7f),
                            P(cx - 14f, bangY - 11f),
                            P(cx - hw + 6f, bangY - 2f));
                        break;
                    }
                    case "short_curtains":
                    {
                        float gap = 4 + partWidth * 8;
                        float part = Mathf.Clamp(partX, cx - 10, cx + 10);
                        CubicTo(P(cx + 24, bangY + 10), P(part + gap, bangY + 7), P(part + gap * .5f, bangY - 7));
                        QuadTo(P(part + gap * .65f, bangY + 1), P(part + gap, bangY + 6));
                        QuadTo(P(part + 1, bangY + 1), P(part, bangY - 13));
                        CubicTo(P(part - gap * .6f, bangY + 4), P(cx - 17, bangY + 13), P(cx - hw + 6, bangY + 2));
                        break;
                    }
                    case "short_waves":
                    {
                        float curl = 9 + 7 * _hCurl;
                        float part = Mathf.Clamp(partX, cx - 10, cx + 10);
                        CubicTo(P(cx + 18, bangY - 2), P(part + 20, bangY - 8), P(part + 16, bangY - curl));
                        QuadTo(P(part + 20, bangY - 4), P(part + 12, bangY + 4));
                        CubicTo(P(part + 14, bangY - curl), P(part + 3, bangY - curl - 5),
                            P(part, bangY - curl));
                        CubicTo(P(part - 9, bangY - curl - 4), P(part - 12, bangY - 3), P(part - 7, bangY + 5));
                        QuadTo(P(part - 15, bangY + 2), P(part - 16, bangY - 8));
                        QuadTo(P(cx - 22, bangY + 1), P(cx - hw + 7, bangY));
                        break;
                    }
                    default:
                    {
                        QuadTo(P(cx + 12f, bangY - 2f), P(cx, bangY + 1f));
                        QuadTo(P(cx - 16f, bangY - 3f), P(cx - hw + 6f, bangY));
                        break;
                    }
                }

                CubicTo(P(cx - hw + 4f, bangY + 3f), P(cx - hw + 3f, endY - 8f), P(cx - temple, endY));
                Close();
            });

            if (id == "cowlick")
            {
                float tx = Mathf.Clamp(partX, cx - 14f, cx + 14f);
                float dir = sweep >= 0f ? 1f : -1f;
                float curlH = 7f + lift * 7.5f;
                float wag = _af.hairSwayX * 0.65f;
                FillPath(hair.Base, () =>
                {
                    Begin(P(tx - dir * 5.5f, topY + 4.5f));
                    CubicTo(P(tx - dir * 2.5f + wag * 0.4f, topY - curlH), P(tx + dir * 10f + wag, topY - curlH - 2f), P(tx + dir * 14f + wag, topY - curlH * 0.35f));
                    CubicTo(P(tx + dir * 7.5f + wag * 0.5f, topY - curlH * 0.50f), P(tx + dir * 3.5f, topY - curlH * 0.05f), P(tx + dir * 5.0f, topY + 4.5f));
                    Close();
                });
            }


            DrawHairHighlightRibbon(hair, cx, hw, topY);
        }

        void DrawHairHighlightRibbon(HairPal hair, float cx, float hw, float topY)
        {
            string style = _data.hair;
            if (style == "buzz") return;
            // Follow each parting instead of stamping a matching highlight on both sides.
            Color light = Color.Lerp(hair.Base, hair.Highlight, .78f);
            Color low = hair.Strand;
            float lift = style switch
            {
                "short_quiff" => -7,
                "soft_spikes" or "short_waves" => -3,
                "bangs_bob" or "long_loose" => 3,
                _ => 0
            };
            Vector2 H(float x, float y) => P(cx + hw * x, topY + lift + y);
            if (style is "side_part" or "side_fringe" or "twoblock" or "short_quiff" or "ivy_league" or "cowlick")
            {
                FillPath(light, () =>
                {
                    Begin(H(-.91f, 24));
                    CubicTo(H(-.78f, 15), H(-.53f, 6), H(-.24f, 5));
                    QuadTo(H(-.58f, 17), H(.09f, 16));
                    CubicTo(H(-.38f, 31), H(-.44f, 12), H(-.91f, 24));
                    Close();
                });
                FillPath(light, () =>
                {
                    Begin(H(-.18f, 26));
                    QuadTo(H(.08f, 18), H(.17f, 16));
                    QuadTo(H(.10f, 22), H(-.18f, 26));
                    Close();
                });
                if (style is "twoblock" or "side_part")
                    FillPath(light, () =>
                    {
                        Begin(H(.67f, 15));
                        QuadTo(H(.91f, 19), H(.94f, 30));
                        QuadTo(H(.82f, 25), H(.76f, 27));
                        LineTo(H(.64f, 21));
                        QuadTo(H(.82f, 25), H(.67f, 15));
                        Close();
                    });
                return;
            }

            bool straight = style is "crew" or "caesar" or "french_crop" or "soft_spikes";
            bool tied = style is "ponytail" or "bun" or "braids";
            float split = Mathf.Clamp(PartOffset / hw, -.28f, .28f);
            if (tied || style is "short_curtains" or "short_waves")
            {
                FillPath(low, () =>
                {
                    Begin(H(split - .09f, 3));
                    QuadTo(H(split, 10), H(split, 20));
                    QuadTo(H(split + .01f, 10), H(split + .11f, 4));
                    QuadTo(H(split, 8), H(split - .09f, 3));
                    Close();
                });
            }
            foreach (int side in new[] { -1, 1 })
            {
                if (side == 1 && (_data.head == "hairclip" || straight)) continue;
                float offset = (side > 0 ? 4 : 0) - (tied ? 3 : 0);
                float sweep = straight ? -.12f : Mathf.Clamp(.24f + split * side, .14f, .38f);
                Vector2 W(float x, float y) => H(side * x, y + offset);
                FillPath(light, () =>
                {
                    Begin(W(.88f, 26));
                    CubicTo(W(.79f, 17), W(.66f, 10), W(.41f, 8));
                    QuadTo(W(.58f, 18), W(sweep, 15));
                    CubicTo(W(.51f, 28), W(.58f, 15), W(.88f, 26));
                    Close();
                });
            }
        }

        // =====================================================================
        // LAYER 2, 11, 13: Hijab & Headwear (kopiah, patka, headband, hairclip)
        // =====================================================================

        void DrawHijabBack(RigMetrics r)
        {
            FabricPal hj = MakeFabricPal(ItemCol("head", "hijab"));
            float cx = r.cx, hw = r.hw, shW = r.shoulderW;

            FillPath(hj.Shade, () =>
            {
                Begin(PH(cx - hw - 10f, 76f));
                CubicTo(PH(cx - hw - 13f, 118f), PB(cx - shW + 4f, 152f), PB(cx - shW + 6f, 186f));
                QuadTo(PB(cx, 202f), PB(cx + shW - 6f, 186f));
                CubicTo(PB(cx + shW - 4f, 152f), PH(cx + hw + 13f, 118f), PH(cx + hw + 10f, 76f));
                CubicTo(PH(cx + hw + 6f, 25f), PH(cx - hw - 6f, 25f), PH(cx - hw - 10f, 76f));
                Close();
            });
        }

        void DrawHijabFront(RigMetrics r)
        {
            FabricPal hj = MakeFabricPal(ItemCol("head", "hijab"));
            float cx = r.cx, hw = r.hw, chinY = r.chinY, shW = r.shoulderW;
            float k = ItemK("head", "hijab");
            float pad = 9f * Mathf.Clamp(k, 0.85f, 1.2f);

            // Crown & face frame stay locked to Head space (PH), while chest drape blends smoothly to Body space (PB)
            FillPath(hj.Deep, () =>
            {
                Begin(PH(cx - hw + 1, 79));
                CubicTo(PH(cx - hw + 7, 54), PH(cx + hw - 7, 54), PH(cx + hw - 1, 79));
                LineTo(PH(cx + hw + 3, 50));
                QuadTo(PH(cx, 28), PH(cx - hw - 3, 50));
                Close();
            });

            FillPath(hj.Base, () =>
            {
                Begin(PH(cx - hw - pad, 78));
                CubicTo(PH(cx - hw - pad, 34), PH(cx - hw * .65f, 26), PH(cx, 26));
                CubicTo(PH(cx + hw * .65f, 26), PH(cx + hw + pad, 34), PH(cx + hw + pad, 78));
                LineTo(PH(cx + hw - 2, 77));
                CubicTo(PH(cx + hw - 7, 56), PH(cx + 12, 44), PH(cx, 44));
                CubicTo(PH(cx - 12, 44), PH(cx - hw + 7, 56), PH(cx - hw + 2, 77));
                Close();
            });

            if (hj.IsLight)
            {
                _p.strokeColor = Alpha(hj.Shade, 0.85f);
                _p.lineWidth = S(1.8f);
                Begin(PH(cx - hw - pad + 1f, 76f));
                CubicTo(PH(cx - hw - pad + 1f, 35f), PH(cx - hw * 0.65f, 27f), PH(cx, 27f));
                CubicTo(PH(cx + hw * 0.65f, 27f), PH(cx + hw + pad - 1f, 35f), PH(cx + hw + pad - 1f, 76f));
                _p.Stroke();
            }

            foreach (int s in new[] { -1, 1 })
            {
                FillPath(hj.Base, () =>
                {
                    Begin(PH(cx + s * (hw + pad), 74f));
                    CubicTo(PH(cx + s * (hw + pad + 3f), 116f), PB(cx + s * (shW - 10f), 146f), PB(cx + s * (shW - 12f), 166f));
                    LineTo(PB(cx + s * 10f, chinY + 14f));
                    CubicTo(PH(cx + s * (hw - 4f), chinY - 12f), PH(cx + s * (hw - 1f), 104f), PH(cx + s * (hw - 2f), 72f));
                    Close();
                });
            }

            FillPath(hj.Base, () =>
            {
                Begin(PH(cx - hw - pad * .6f, 128));
                LineTo(PH(cx - hw + 3, 99));
                CubicTo(PH(cx - hw + 5, 122), PH(cx - 13, chinY), PH(cx, chinY));
                CubicTo(PH(cx + 13, chinY), PH(cx + hw - 5, 122), PH(cx + hw - 3, 99));
                LineTo(PH(cx + hw + pad * .6f, 128));
                CubicTo(PB(cx + shW - 8f, 152f), PB(cx + shW - 10f, 168f), PB(cx + shW - 16f, 174f));
                CubicTo(PB(cx + 9, 198), PB(cx - 14, 193), PB(cx - shW + 16, 174));
                CubicTo(PB(cx - shW + 10f, 168f), PB(cx - shW + 8f, 152f), PH(cx - hw - pad * 0.6f, 128f));
                Close();
            });

            FillPath(hj.Deep, () =>
            {
                Begin(PH(cx - hw - 2, 77));
                CubicTo(PH(cx - hw, 118), PB(cx - 16, chinY + 12), PB(cx + 26, chinY + 17));
                CubicTo(PB(cx - 13, chinY + 18), PH(cx - hw - 9, 124), PH(cx - hw - 2, 77));
                Close();
            });
            FillPath(hj.Shade, () =>
            {
                Begin(PB(cx - 44, chinY + 4));
                QuadTo(PB(cx - 19, chinY + 32), PB(cx + 7, chinY + 29));
                QuadTo(PB(cx - 25, chinY + 38), PB(cx - 44, chinY + 4));
                Close();
            });
            FillPath(hj.Deep, () =>
            {
                Begin(PB(cx - 18, chinY + 39));
                CubicTo(PB(cx + 15, chinY + 42), PB(cx + 21, chinY + 9), PB(cx + 51, chinY + 12));
                CubicTo(PB(cx + 28, chinY + 17), PB(cx + 13, chinY + 51), PB(cx - 18, chinY + 39));
                Close();
            });
        }

        void DrawHeadwear(string id, RigMetrics r)
        {
            FabricPal pal = MakeFabricPal(ItemCol("head", id));
            float k = ItemK("head", id);
            float cx = r.cx, hw = r.hw, domeW = r.domeW;

            switch (id)
            {
                case "kopiah":
                {
                    float baseY = 55f;
                    float crown = Mathf.Max(12f, 34f - 10f * k);
                    float capW = hw * 0.90f;
                    FillPath(pal.Base, () =>
                    {
                        Begin(P(cx - capW, baseY));
                        LineTo(P(cx - capW + 3f, crown + 4f));
                        CubicTo(P(cx - capW * 0.58f, crown - 4f), P(cx + capW * 0.58f, crown - 4f), P(cx + capW - 3f, crown + 4f));
                        LineTo(P(cx + capW, baseY));
                        QuadTo(P(cx, baseY + 8f), P(cx - capW, baseY));
                        Close();
                    });
                    if (pal.IsLight)
                    {
                        FillPath(Alpha(pal.Shade, 0.72f), () =>
                        {
                            Begin(P(cx + capW - 10f, crown + 3f));
                            LineTo(P(cx + capW - 3f, crown + 4f));
                            LineTo(P(cx + capW, baseY));
                            LineTo(P(cx + capW - 9f, baseY + 1f));
                            Close();
                        });
                        _p.strokeColor = Alpha(pal.Deep, 0.45f);
                        _p.lineWidth = S(1.4f);
                        Begin(P(cx - capW + 3f, crown + 4f));
                        CubicTo(P(cx - capW * 0.58f, crown - 4f), P(cx + capW * 0.58f, crown - 4f), P(cx + capW - 3f, crown + 4f));
                        _p.Stroke();
                    }
                    StrokeCurve(pal.Shade, 3.6f,
                        P(cx - capW + 2f, baseY - 2f),
                        P(cx, baseY + 5.5f),
                        P(cx + capW - 2f, baseY - 2f));
                    StrokeCurve(Alpha(pal.Light, 0.55f), 2.4f,
                        P(cx - capW * 0.45f, crown + 6f),
                        P(cx, crown + 3.5f),
                        P(cx + capW * 0.35f, crown + 5.5f));
                    break;
                }
                case "patka":
                {
                    float knotR = 11f * k;
                    float knotY = Mathf.Max(knotR + 2f, 26f - knotR * 0.35f);
                    FillEllipse(pal.Shade, cx, knotY, knotR * 1.02f, knotR * 1.10f);
                    FillEllipse(pal.Base, cx - 0.8f, knotY - 0.8f, knotR * 0.88f, knotR * 0.96f);
                    StrokeArc(Alpha(pal.Light, 0.55f), 2.2f, cx, knotY, knotR * 0.6f, 210f, 290f);

                    FillPath(pal.Base, () =>
                    {
                        Begin(P(cx - hw - 1.5f, 84f));
                        CubicTo(P(cx - hw - 4f, 48f), P(cx - domeW, 30f), P(cx, 30f));
                        CubicTo(P(cx + domeW, 30f), P(cx + hw + 4f, 48f), P(cx + hw + 1.5f, 84f));
                        QuadTo(P(cx + hw - 5f, 67f), P(cx, 62f));
                        QuadTo(P(cx - hw + 5f, 67f), P(cx - hw - 1.5f, 84f));
                        Close();
                    });
                    StrokeCurve(pal.Shade, 2.4f,
                        P(cx - hw + 6f, 66f),
                        P(cx - 8f, 48f),
                        P(cx + hw - 10f, 54f));
                    StrokeCurve(Alpha(pal.Light, 0.42f), 2.0f,
                        P(cx + hw - 7f, 65f),
                        P(cx + 12f, 52f),
                        P(cx - hw + 14f, 48f));
                    break;
                }
                case "headband":
                {
                    float bandTop = Mathf.Max(18f, r.frontTopY + 3f);
                    float bandW = hw + 2.5f + Mathf.Max(0f, VolX * 0.5f);
                    _p.strokeColor = pal.Base;
                    _p.lineWidth = S(6.4f * k);
                    Begin(P(cx - bandW, 71f));
                    CubicTo(P(cx - bandW * 0.88f, bandTop + 5f), P(cx + bandW * 0.88f, bandTop + 5f), P(cx + bandW, 71f));
                    _p.Stroke();
                    StrokeCurve(Alpha(Color.white, 0.45f), 2.2f * k,
                        P(cx - bandW * 0.48f, bandTop + 14f),
                        P(cx - 2f, bandTop + 7f),
                        P(cx + bandW * 0.25f, bandTop + 10f));
                    break;
                }
                case "hairclip":
                {
                    float clipX = cx + hw * .69f;
                    float clipY = 62f;
                    float ang = -.73f;
                    Vector2 Cl(float x, float y)
                    {
                        Vector2 rot = Rot(new Vector2(x * k, y * k), ang);
                        return P(clipX + rot.x, clipY + rot.y);
                    }
                    // Rounded triangular snap clip, including the open inner slot.
                    _p.strokeColor = pal.Base;
                    _p.lineWidth = S(2.6f * k);
                    Begin(Cl(-6, -2.8f));
                    CubicTo(Cl(-9, -2.3f), Cl(-9, 2.3f), Cl(-6, 2.8f));
                    QuadTo(Cl(0, 3), Cl(6, 1.2f));
                    QuadTo(Cl(9, 0), Cl(6, -1.2f));
                    QuadTo(Cl(0, -3), Cl(-6, -2.8f));
                    Close();
                    _p.Stroke();
                    break;
                }
            }
        }

        // =====================================================================
        // LAYER 14: Glasses
        // =====================================================================

        void DrawGlasses(string id, RigMetrics r)
        {
            Color frame = Color.Lerp(ItemCol("glasses", id), Hex("#744234"), .2f);
            Color lensFill = new Color(0.88f, 0.94f, 1.0f, 0.045f);
            Color lensShine = new Color(1f, 1f, 1f, 0.34f);
            float k = ItemK("glasses", id);
            bool round = id == "round";

            float cx = r.cx, ey = r.eyeY, gap = r.eyeGap;
            float halfW = (round ? 12f : 13.6f) * k;
            float halfH = (round ? 11.8f : 9.5f) * k;
            float maxHalfW = Mathf.Min(gap - 2f, r.hw - gap - 1.5f);
            if (halfW > maxHalfW)
            {
                float shrink = maxHalfW / halfW;
                halfW *= shrink;
                halfH *= shrink;
            }

            StrokeLine(frame, 2.2f, P(cx - r.hw - 0.5f, ey - 1.5f), P(cx - gap - halfW, ey - 1.0f));
            StrokeLine(frame, 2.2f, P(cx + r.hw + 0.5f, ey - 1.5f), P(cx + gap + halfW, ey - 1.0f));

            StrokeCurve(frame, 2.2f,
                P(cx - gap + halfW, ey - 1.0f),
                P(cx, ey - 3.4f),
                P(cx + gap - halfW, ey - 1.0f));

            foreach (int s in new[] { -1, 1 })
            {
                float gx = cx + s * gap;

                if (round)
                    FillEllipse(lensFill, gx, ey, halfW, halfH);
                else
                    FillRoundRect(lensFill, gx - halfW, ey - halfH, halfW * 2f, halfH * 2f, 4.8f * k);

                StrokeLine(lensShine, 1.8f,
                    P(gx - halfW * 0.78f, ey - halfH * 0.31f),
                    P(gx - halfW * 0.50f, ey - halfH * 0.68f));

                if (round)
                    StrokeEllipse(frame, 1.9f, gx, ey, halfW, halfH);
                else
                    StrokeRoundRect(frame, 2.1f, gx - halfW, ey - halfH, halfW * 2f, halfH * 2f, 4.8f * k);
            }
        }

        // =====================================================================
        // Low-Level Pure Painter2D Primitives
        // Exact Cubic Elevation for QuadTo eliminates Unity 6 QuadraticCurveTo (0,0) spike bug!
        // =====================================================================

        void Begin(Vector2 p)
        {
            _p.BeginPath();
            _p.MoveTo(p);
            _cur = p;
        }

        void LineTo(Vector2 p)
        {
            _p.LineTo(p);
            _cur = p;
        }

        void CubicTo(Vector2 c1, Vector2 c2, Vector2 to)
        {
            _p.BezierCurveTo(c1, c2, to);
            _cur = to;
        }

        void QuadTo(Vector2 ctrl, Vector2 to)
        {
            Vector2 c1 = _cur + (ctrl - _cur) * (2f / 3f);
            Vector2 c2 = to + (ctrl - to) * (2f / 3f);
            _p.BezierCurveTo(c1, c2, to);
            _cur = to;
        }

        void Close() => _p.ClosePath();

        void FillPath(Color c, Action trace)
        {
            _p.fillColor = c;
            trace();
            _p.Fill();
        }

        void FillRect(Color c, float x, float y, float w, float h)
        {
            FillPath(c, () =>
            {
                Begin(P(x, y));
                LineTo(P(x + w, y));
                LineTo(P(x + w, y + h));
                LineTo(P(x, y + h));
                Close();
            });
        }

        void TraceRoundRect(float x, float y, float w, float h, float r)
        {
            r = Mathf.Min(r, w * 0.5f, h * 0.5f);
            float k = r * 0.5523f;
            Begin(P(x + r, y));
            LineTo(P(x + w - r, y));
            CubicTo(P(x + w - r + k, y), P(x + w, y + r - k), P(x + w, y + r));
            LineTo(P(x + w, y + h - r));
            CubicTo(P(x + w, y + h - r + k), P(x + w - r + k, y + h), P(x + w - r, y + h));
            LineTo(P(x + r, y + h));
            CubicTo(P(x + r - k, y + h), P(x, y + h - r + k), P(x, y + h - r));
            LineTo(P(x, y + r));
            CubicTo(P(x, y + r - k), P(x + r - k, y), P(x + r, y));
            Close();
        }

        void FillRoundRect(Color c, float x, float y, float w, float h, float r)
        {
            _p.fillColor = c;
            TraceRoundRect(x, y, w, h, r);
            _p.Fill();
        }

        void StrokeRoundRect(Color c, float width, float x, float y, float w, float h, float r)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            TraceRoundRect(x, y, w, h, r);
            _p.Stroke();
        }

        void TraceEllipse(float x, float y, float rx, float ry, float angle = 0f)
        {
            const float K = 0.5522848f;
            Vector2 E(float lx, float ly)
            {
                if (Mathf.Abs(angle) > 0.0001f)
                {
                    float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                    return P(x + lx * ca - ly * sa, y + lx * sa + ly * ca);
                }
                return P(x + lx, y + ly);
            }
            Begin(E(0, -ry));
            CubicTo(E(rx * K, -ry), E(rx, -ry * K), E(rx, 0));
            CubicTo(E(rx, ry * K), E(rx * K, ry), E(0, ry));
            CubicTo(E(-rx * K, ry), E(-rx, ry * K), E(-rx, 0));
            CubicTo(E(-rx, -ry * K), E(-rx * K, -ry), E(0, -ry));
            Close();
        }

        void FillEllipse(Color c, float x, float y, float rx, float ry, float angle = 0f)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            _p.fillColor = c;
            TraceEllipse(x, y, rx, ry, angle);
            _p.Fill();
        }

        void StrokeEllipse(Color c, float width, float x, float y, float rx, float ry, float angle = 0f)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            TraceEllipse(x, y, rx, ry, angle);
            _p.Stroke();
        }

        void StrokeArc(Color c, float width, float cx, float cy, float rad, float startDeg, float endDeg)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            float a0 = startDeg * Mathf.Deg2Rad;
            float a1 = endDeg * Mathf.Deg2Rad;
            float mid = (a0 + a1) * 0.5f;
            Vector2 p0 = P(cx + Mathf.Cos(a0) * rad, cy + Mathf.Sin(a0) * rad);
            Vector2 p2 = P(cx + Mathf.Cos(a1) * rad, cy + Mathf.Sin(a1) * rad);
            // Compute exact quadratic control point for circular arc <= 120 deg
            float half = (a1 - a0) * 0.5f;
            float ctrlR = rad / Mathf.Max(0.4f, Mathf.Cos(half));
            Vector2 ctrl = P(cx + Mathf.Cos(mid) * ctrlR, cy + Mathf.Sin(mid) * ctrlR);
            Begin(p0);
            QuadTo(ctrl, p2);
            _p.Stroke();
        }

        void StrokeLine(Color c, float width, Vector2 a, Vector2 b)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            Begin(a);
            LineTo(b);
            _p.Stroke();
        }

        void StrokeCurve(Color c, float width, Vector2 a, Vector2 ctrl, Vector2 b)
        {
            _p.strokeColor = c;
            _p.lineWidth = S(width);
            Begin(a);
            QuadTo(ctrl, b);
            _p.Stroke();
        }

        static Vector2 Rot(Vector2 v, float a)
        {
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            return new Vector2(v.x * ca - v.y * sa, v.x * sa + v.y * ca);
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
