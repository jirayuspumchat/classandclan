using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สนามสอบ: มินิเกมห้องสอบกลางภาค/ปลายภาค ใช้ข้อสอบชุดเดิมจาก StudyPlan.DrawExamSession
    /// คะแนนสอบยังมาจากจำนวนข้อที่ถูกเท่านั้น (ส่งผ่าน submit เหมือนเดิม) ส่วนความสนุกมาจาก
    /// - นาฬิกานับถอยหลังต่อข้อ (ปิดได้ในหน้าเริ่ม) หมดเวลานับว่าพลาด
    /// - ความมั่นใจ (0-100) ขึ้นลงตามผล ต่ำเกินไปเวลาต่อข้อหดลง
    /// - คอมโบตอบถูกติดกัน 3 ข้อได้แต้มสมาธิ 🧠 เพิ่ม 1 (ใช้ตัดตัวเลือกหลอกหรือยืดเวลา)
    /// - ครูคุมสอบพูดตามจังหวะ แบนเนอร์เปลี่ยนวิชา ตราประทับหลังตอบ และสรุปผลแบบมีสถิติ
    /// </summary>
    public sealed class ExamArena
    {
        const string TimedPrefKey = "exam_arena_timed";
        const float MaxTick = 0.2f;
        const int StartConfidence = 70;
        const int ComboForToken = 3;
        const int MaxTokens = 5;
        const float ExtraSeconds = 8f;

        enum Phase { Intro, Banner, Question, Result }

        /// <summary>โหมดข้อสอบกลาง TCAS: ใช้หัวข้อและหน้าสรุปของ TCAS แทนของสอบกลางภาค/ปลายภาค</summary>
        public bool TcasMode;
        public string TitleOverride;

        readonly GameState _state;
        readonly VisualElement _card;
        readonly StudyPlan.ExamSessionChallenge _session;
        readonly Func<Dictionary<int, int>, Dictionary<int, int>, int> _submit;
        readonly Action _onClose;
        readonly string[] _letters = { "A", "B", "C", "D" };

        readonly Dictionary<int, int> _correctMap = new Dictionary<int, int>();
        readonly Dictionary<int, int> _totalMap = new Dictionary<int, int>();
        readonly int[] _results; // 0 ยังไม่ตอบ, 1 ถูก, 2 พลาด

        Phase _phase = Phase.Intro;
        int _q;
        int _tokens;
        int _tokensUsed;
        int _confidence = StartConfidence;
        int _combo;
        int _bestCombo;
        int _correctTotal;
        float _fastest = float.MaxValue;
        bool _timed = true;
        bool _revealed;
        bool _usedCutThisQ;
        bool _usedTimeThisQ;
        float _timeLeft;
        float _timeMax;
        float _lastTick;
        float _questionStart;
        int _advanceId;
        int _examAvg;

        IVisualElementScheduledItem _tick;
        VisualElement _timerFill;
        Label _timerLabel;
        Label _moodLabel;
        VisualElement _footer;
        Label _comboLabel;
        Label _tokenLabel;

        public ExamArena(GameState state, VisualElement card, StudyPlan.ExamSessionChallenge session,
            Func<Dictionary<int, int>, Dictionary<int, int>, int> submit, Action onClose)
        {
            _state = state;
            _card = card;
            _session = session;
            _submit = submit;
            _onClose = onClose;
            _tokens = session.FocusTokens;
            _results = new int[session.Challenges.Count];
            try { _timed = PlayerPrefs.GetInt(TimedPrefKey, 1) != 0; } catch (Exception) { _timed = true; }
        }

        public void Start()
        {
            _tick = _card.schedule.Execute(Tick).Every(50);
            ShowIntro();
        }

        // ================= เครื่องมือเล็ก ๆ =================

        string TitleText() => !string.IsNullOrEmpty(TitleOverride) ? TitleOverride : TcasMode
            ? Loc.Get("game.fut.exam.title")
            : Loc.Format(IsFinal ? "game.study.exam.title_final" : "game.study.exam.title_midterm", _session.Term);

        CurriculumQuestionBank.ActiveChallenge Cur => _session.Challenges[_q];
        bool IsFinal => _session.ExamKind == StudyPlan.ExamFinal;

        static ScrollView Scroll(params string[] classes)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            foreach (var c in classes)
                if (!string.IsNullOrEmpty(c)) scroll.AddToClassList(c);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            return scroll;
        }

        void Later(int ms, Action a)
        {
            _card.schedule.Execute(() =>
            {
                if (_card.panel == null) return;
                a();
            }).ExecuteLater(ms);
        }

        void Pop(VisualElement el, float from = 1.7f, float seconds = 0.32f)
        {
            Tween.Run(el, seconds, Easing.OutCubic, t =>
            {
                float s = Mathf.Lerp(from, 1f, t);
                el.style.scale = new Scale(new Vector3(s, s, 1f));
                el.style.opacity = Mathf.Clamp01(t * 2.2f);
            }, () => el.style.scale = StyleKeyword.Null);
        }

        void SlideIn(VisualElement el, int delayMs)
        {
            el.style.opacity = 0;
            Later(delayMs, () =>
                Tween.Run(el, 0.22f, Easing.OutCubic, t =>
                {
                    el.style.opacity = Mathf.Clamp01(t * 1.6f);
                    el.style.translate = new Translate(0, 14f * (1f - t));
                }, () => el.style.translate = StyleKeyword.Null));
        }

        void Shake(VisualElement el)
        {
            Tween.Run(el, 0.28f, t => t, t =>
            {
                float x = Mathf.Sin(t * Mathf.PI * 6f) * 7f * (1f - t);
                el.style.translate = new Translate(x, 0);
            }, () => el.style.translate = StyleKeyword.Null);
        }

        string Tier()
        {
            if (_confidence >= 80) return "flow";
            if (_confidence <= 25) return "shaky";
            return "steady";
        }

        float LimitFor(CurriculumQuestionBank.ActiveChallenge ch)
        {
            float t = ch.Kind == CurriculumQuestionBank.KindTrueFalse ? 12f : 22f;
            if (ch.FromClassGuide) t += 4f;
            var p = _state.player;
            if (p != null && p.fatigue >= 65) t *= 0.8f;
            if (_confidence <= 25) t *= 0.9f;
            var traits = _state.character?.traits;
            if (traits != null && traits.Contains("calm")) t += 3f;
            return Mathf.Round(t);
        }

        // ================= 1. หน้าเริ่มสอบ =================

        void ShowIntro()
        {
            _phase = Phase.Intro;
            _card.Clear();
            var head = Box("st-sheet-head");
            var badge = Box("st-sheet-subj-badge");
            badge.Add(EmojiLabel("📝"));
            head.Add(badge);
            var titles = Box("st-sheet-titles");
            titles.Add(Text(TitleText(),
                "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Format("game.exam.ea.intro_sub", _session.Challenges.Count), "st-sheet-sub"));
            head.Add(titles);
            _card.Add(head);

            var body = Scroll("st-modal-scroll");
            var rules = Box("ea-rules");
            foreach (string k in new[] { "rule1", "rule2", "rule3" })
                rules.Add(Text(Loc.Get("game.exam.ea." + k), "ea-rule", "medium"));
            body.Add(rules);

            if (_state.player != null && _state.player.fatigue >= 65)
            {
                var fog = Box("st-exam-fog");
                fog.Add(Text(Loc.Format("game.study.exam.fog_warn", _state.player.fatigue), "st-exam-fog-txt", "medium"));
                body.Add(fog);
            }

            var modes = Box("ea-modes");
            var timedBtn = Box("ea-mode");
            var relaxBtn = Box("ea-mode");
            timedBtn.Add(Text(Loc.Get("game.exam.ea.mode_timed"), "ea-mode-txt", "bold"));
            relaxBtn.Add(Text(Loc.Get("game.exam.ea.mode_relaxed"), "ea-mode-txt", "bold"));
            void SyncModes()
            {
                timedBtn.EnableInClassList("on", _timed);
                relaxBtn.EnableInClassList("on", !_timed);
            }
            SyncModes();
            Tap(timedBtn, () => SetTimed(true, SyncModes), SfxId.Select);
            Tap(relaxBtn, () => SetTimed(false, SyncModes), SfxId.Select);
            modes.Add(timedBtn);
            modes.Add(relaxBtn);
            body.Add(modes);
            _card.Add(body);

            var go = Box("st-modal-cta");
            go.Add(Text(Loc.Get("game.exam.ea.start"), "st-modal-cta-label", "bold"));
            Tap(go, BeginQuestion, SfxId.Positive);
            _card.Add(go);
        }

        void SetTimed(bool timed, Action sync)
        {
            _timed = timed;
            try { PlayerPrefs.SetInt(TimedPrefKey, timed ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { }
            sync();
        }

        static Label EmojiLabel(string emoji, string cls = "ea-emoji") => EmojiGlyph(emoji, cls);

        // ================= 2. แบนเนอร์เปลี่ยนวิชา =================

        void BeginQuestion()
        {
            bool newSubject = _q == 0 || Cur.SubjectIndex != _session.Challenges[_q - 1].SubjectIndex;
            if (newSubject) ShowBanner();
            else ShowQuestion();
        }

        void ShowBanner()
        {
            _phase = Phase.Banner;
            _revealed = true; // กันนาฬิกาเดินระหว่างแบนเนอร์
            var ch = Cur;
            int count = _session.Challenges.Count(c => c.SubjectIndex == ch.SubjectIndex);
            _card.Clear();
            var wrap = Box("ea-banner");
            var big = EmojiLabel(StudyPlan.SubjectEmoji(ch.SubjectId), "ea-banner-emoji");
            wrap.Add(big);
            wrap.Add(Text(Loc.Format("game.exam.ea.subject_banner", StudyPlan.SubjectName(_state, ch.SubjectIndex)), "ea-banner-title", "bold"));
            wrap.Add(Text(Loc.Format("game.exam.ea.subject_q", count), "ea-banner-sub", "medium"));
            _card.Add(wrap);
            Pop(wrap, 1.25f, 0.35f);
            SfxPlayer.Play(SfxId.PageFlip);
            int id = ++_advanceId;
            Later(1100, () => { if (id == _advanceId && _phase == Phase.Banner) ShowQuestion(); });
            Tap(wrap, () => { if (_phase == Phase.Banner) { _advanceId++; ShowQuestion(); } });
        }

        // ================= 3. ข้อสอบ =================

        void ShowQuestion()
        {
            _phase = Phase.Question;
            _revealed = false;
            _usedCutThisQ = false;
            _usedTimeThisQ = false;
            var ch = Cur;
            _timeMax = LimitFor(ch);
            _timeLeft = _timeMax;
            _lastTick = Time.realtimeSinceStartup;
            _questionStart = _lastTick;

            _card.Clear();
            BuildHud(ch);

            var body = Scroll("st-modal-scroll");
            body.name = "ea-body";
            _card.Add(body);

            if (ch.FromTeacherHint)
            {
                var hint = Box("st-quiz-hint");
                hint.Add(Text(Loc.Get("game.study.exam.teacher_hint_hit"), "st-quiz-hint-text", "bold"));
                body.Add(hint);
            }
            else if (ch.FromClassGuide)
            {
                var guide = Box("st-quiz-hint", "guide");
                guide.Add(Text(Loc.Get("game.study.quiz.guide_hint"), "st-quiz-hint-text", "bold"));
                body.Add(guide);
            }

            var qBox = Box("st-quiz-box");
            if (!string.IsNullOrEmpty(ch.UnitTitle)) qBox.Add(Text(ch.UnitTitle, "st-sheet-sub"));
            qBox.Add(Text(ch.Prompt, "st-quiz-q", "bold"));
            body.Add(qBox);

            BuildChoices(body, ch);
            _footer = Box("ea-footer");
            _card.Add(_footer);
            BuildPowerups();
            UpdateBars();
        }

        void BuildHud(CurriculumQuestionBank.ActiveChallenge ch)
        {
            int total = _session.Challenges.Count;
            var top = Box("ea-top");
            var subj = Box("ea-subj");
            subj.Add(EmojiLabel(StudyPlan.SubjectEmoji(ch.SubjectId), "ea-subj-emoji"));
            subj.Add(Text(StudyPlan.SubjectName(_state, ch.SubjectIndex), "ea-subj-name", "bold"));
            top.Add(subj);
            var right = Box("ea-top-right");
            _comboLabel = Text("", "ea-combo", "bold");
            right.Add(_comboLabel);
            _tokenLabel = Text("", "ea-token", "bold");
            right.Add(_tokenLabel);
            top.Add(right);
            _card.Add(top);

            var progRow = Box("ea-progrow");
            var prog = Box("ea-prog");
            var pf = Box("ea-prog-fill");
            pf.style.width = Length.Percent(100f * _q / Mathf.Max(1, total));
            prog.Add(pf);
            progRow.Add(prog);
            progRow.Add(Text(Loc.Format("game.exam.ea.qcount", _q + 1, total), "ea-prog-txt", "bold"));
            _card.Add(progRow);
            Tween.Run(pf, 0.4f, Easing.OutCubic, t => pf.style.width = Length.Percent(Mathf.Lerp(100f * _q / Mathf.Max(1, total), 100f * (_q + 1) / Mathf.Max(1, total), t)));

            var timerRow = Box("ea-timerrow");
            var timerTrack = Box("ea-timer");
            _timerFill = Box("ea-timer-fill");
            timerTrack.Add(_timerFill);
            timerRow.Add(timerTrack);
            _timerLabel = Text("", "ea-timer-txt", "bold");
            timerRow.Add(_timerLabel);
            if (!_timed) timerRow.style.display = DisplayStyle.None;
            _card.Add(timerRow);

            _moodLabel = Text("", "ea-mood", "medium");
            _card.Add(_moodLabel);
        }

        void BuildChoices(VisualElement body, CurriculumQuestionBank.ActiveChallenge ch)
        {
            string[] lset = ch.Kind == CurriculumQuestionBank.KindTrueFalse ? new[] { "✅", "❌" } : _letters;
            for (int i = 0; i < ch.Choices.Length; i++)
            {
                int idx = i;
                bool elim = ch.Eliminated != null && i < ch.Eliminated.Length && ch.Eliminated[i];
                var row = Box("st-quiz-choice");
                row.name = "ea-choice-" + i;
                if (elim) row.AddToClassList("eliminated");
                var letBox = Box("st-quiz-letter");
                letBox.Add(Text(lset[i % lset.Length], "st-quiz-letter-txt", "bold"));
                row.Add(letBox);
                row.Add(Text(ch.Choices[i], "st-quiz-choice-txt", "medium"));
                if (elim) row.Add(Text(Loc.Get("game.study.quiz.eliminated"), "st-quiz-elim-tag", "bold"));
                if (!elim) Tap(row, () => Reveal(idx), SfxId.Select);
                body.Add(row);
                SlideIn(row, 60 + i * 70);
            }
        }

        void BuildPowerups()
        {
            if (_footer == null) return;
            _footer.Clear();
            var ch = Cur;
            var bar = Box("ea-powers");

            bool canCut = _tokens > 0 && !_usedCutThisQ && ch.Kind == CurriculumQuestionBank.KindMcq && ch.EliminatedCount < 2;
            var cut = Box("ea-power");
            if (!canCut) cut.AddToClassList("disabled");
            cut.Add(Text(Loc.Get("game.exam.ea.pu_cut"), "ea-power-txt", "bold"));
            if (canCut) Tap(cut, UseCut, SfxId.Sparkle);
            bar.Add(cut);

            if (_timed)
            {
                bool canTime = _tokens > 0 && !_usedTimeThisQ;
                var more = Box("ea-power");
                if (!canTime) more.AddToClassList("disabled");
                more.Add(Text(Loc.Format("game.exam.ea.pu_time", (int)ExtraSeconds), "ea-power-txt", "bold"));
                if (canTime) Tap(more, UseTime, SfxId.Sparkle);
                bar.Add(more);
            }
            _footer.Add(bar);
        }

        void UseCut()
        {
            if (_revealed || _tokens <= 0 || _usedCutThisQ) return;
            var ch = Cur;
            var avail = Enumerable.Range(0, ch.Choices.Length).Where(k => k != ch.AnswerIndex && !ch.Eliminated[k]).ToList();
            if (avail.Count == 0) return;
            ch.Eliminated[avail[0]] = true;
            ch.EliminatedCount++;
            _tokens--;
            _tokensUsed++;
            _usedCutThisQ = true;
            var row = _card.Q<VisualElement>("ea-choice-" + avail[0]);
            if (row != null)
            {
                row.AddToClassList("eliminated");
                row.Add(Text(Loc.Get("game.study.quiz.eliminated"), "st-quiz-elim-tag", "bold"));
                row.pickingMode = PickingMode.Ignore;
                row.Children().ToList().ForEach(c => c.pickingMode = PickingMode.Ignore);
            }
            BuildPowerups();
            UpdateBars();
        }

        void UseTime()
        {
            if (_revealed || !_timed || _tokens <= 0 || _usedTimeThisQ) return;
            _tokens--;
            _tokensUsed++;
            _usedTimeThisQ = true;
            _timeLeft += ExtraSeconds;
            _timeMax += ExtraSeconds;
            BuildPowerups();
            UpdateBars();
            if (_timerFill != null) Pop(_timerFill.parent, 1.12f, 0.2f);
        }

        // ================= 4. นาฬิกาและแถบสถานะ =================

        void Tick()
        {
            if (_card.panel == null) { _tick?.Pause(); return; }
            float now = Time.realtimeSinceStartup;
            float dt = Mathf.Min(MaxTick, now - _lastTick);
            _lastTick = now;
            if (_phase != Phase.Question || _revealed || !_timed) return;
            _timeLeft -= dt;
            if (_timeLeft <= 0f)
            {
                _timeLeft = 0f;
                UpdateBars();
                Reveal(-1);
                return;
            }
            UpdateBars();
        }

        void UpdateBars()
        {
            if (_tokenLabel != null) _tokenLabel.text = "🧠 " + _tokens;
            if (_timerFill != null && _timerLabel != null)
            {
                float pct = _timeMax <= 0f ? 100f : Mathf.Clamp01(_timeLeft / _timeMax) * 100f;
                _timerFill.style.width = Length.Percent(pct);
                _timerLabel.text = Loc.Format("game.exam.ea.timeleft", Mathf.CeilToInt(_timeLeft));
                _timerFill.EnableInClassList("low", _timeLeft <= 6f);
                _timerFill.EnableInClassList("mid", _timeLeft > 6f && _timeLeft <= 12f);
                _timerLabel.EnableInClassList("low", _timeLeft <= 6f);
            }
            if (_moodLabel != null)
            {
                string tier = Tier();
                _moodLabel.text = tier == "steady" ? "" : Loc.Get("game.exam.ea.mood." + tier);
                _moodLabel.EnableInClassList("shaky", tier == "shaky");
                _moodLabel.style.display = tier == "steady" ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_comboLabel != null)
            {
                _comboLabel.text = _combo >= 2 ? "🔥 " + Loc.Format("game.exam.ea.combo", _combo) : "";
                _comboLabel.style.display = _combo >= 2 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // ================= 5. เฉลยทีละข้อ =================

        void Reveal(int picked)
        {
            if (_revealed || _phase != Phase.Question) return;
            _revealed = true;
            var ch = Cur;
            bool timeout = picked < 0;
            bool right = !timeout && picked == ch.AnswerIndex;
            float took = Time.realtimeSinceStartup - _questionStart;

            _totalMap[ch.SubjectIndex] = (_totalMap.TryGetValue(ch.SubjectIndex, out int t0) ? t0 : 0) + 1;
            _results[_q] = right ? 1 : 2;

            if (right)
            {
                _correctMap[ch.SubjectIndex] = (_correctMap.TryGetValue(ch.SubjectIndex, out int c0) ? c0 : 0) + 1;
                _correctTotal++;
                _combo++;
                _bestCombo = Math.Max(_bestCombo, _combo);
                if (took < _fastest) _fastest = took;
                int gain = 12 + (_timed && took < _timeMax / 3f ? 4 : 0);
                _confidence = Mathf.Clamp(_confidence + gain, 0, 100);
                SfxPlayer.Play(SfxId.Positive);
            }
            else
            {
                _combo = 0;
                _confidence = Mathf.Clamp(_confidence - (timeout ? 18 : 22), 0, 100);
                SfxPlayer.Play(SfxId.ConflictHit);
            }

            bool tokenGain = right && _combo > 0 && _combo % ComboForToken == 0 && _tokens < MaxTokens;
            if (tokenGain) _tokens++;

            for (int i = 0; i < ch.Choices.Length; i++)
            {
                var row = _card.Q<VisualElement>("ea-choice-" + i);
                if (row == null) continue;
                row.pickingMode = PickingMode.Ignore;
                row.Children().ToList().ForEach(c => c.pickingMode = PickingMode.Ignore);
                if (i == ch.AnswerIndex) row.AddToClassList("correct");
                else if (i == picked) { row.AddToClassList("wrong"); Shake(row); }
            }

            var body = _card.Q<VisualElement>("ea-body");
            if (!right && body != null && !string.IsNullOrEmpty(ch.Explanation))
                body.Add(Text(ch.Explanation, "ea-explain", "medium"));
            UpdateBars();

            _footer.Clear();
            string stampKey = right ? "right" : timeout ? "timeout" : "wrong";
            var fb = Box("ea-fb", right ? "right" : "wrong");
            fb.Add(Text(Loc.Get("game.exam.ea.stamp_" + stampKey), "ea-fb-title", "bold"));
            if (tokenGain) fb.Add(Text(Loc.Get("game.exam.ea.token_gain"), "ea-fb-sub", "medium"));
            _footer.Add(fb);
            Pop(fb, 1.15f, 0.25f);

            bool lastQ = _q + 1 >= _session.Challenges.Count;
            var next = Box("st-modal-cta", "ea-next");
            next.Add(Text(Loc.Get(lastQ ? "game.exam.ea.finish" : "game.exam.ea.next"), "st-modal-cta-label", "bold"));
            int id = ++_advanceId;
            Tap(next, () => { if (id == _advanceId) { _advanceId++; Advance(); } });
            _footer.Add(next);

            if (right && !lastQ)
                Later(1100, () => { if (id == _advanceId && _phase == Phase.Question) { _advanceId++; Advance(); } });
        }

        void Advance()
        {
            _q++;
            if (_q >= _session.Challenges.Count) { Finish(); return; }
            BeginQuestion();
        }

        // ================= 6. สรุปผลสอบ =================

        void Finish()
        {
            _phase = Phase.Result;
            _examAvg = _submit(_correctMap, _totalMap);
            SfxPlayer.Play(SfxId.Victory);
            ShowResult();
        }

        void ShowResult()
        {
            var st = StudyPlan.Ensure(_state);
            _card.Clear();

            var head = Box("st-sheet-head");
            var badge = Box("st-sheet-subj-badge");
            badge.Add(EmojiLabel("📝"));
            head.Add(badge);
            var titles = Box("st-sheet-titles");
            titles.Add(Text(TitleText(),
                "st-sheet-title", "bold"));
            titles.Add(Text(Loc.Get(TcasMode ? "game.fut.exam.result_sub" : "game.study.exam.result_sub"), "st-sheet-sub"));
            head.Add(titles);
            _card.Add(head);

            string verdictKey = _examAvg >= 18 ? "s" : _examAvg >= 15 ? "a" : _examAvg >= 10 ? "b" : "c";
            var hero = Box("st-rep-hero", "ea-hero");
            if (_examAvg >= 15) hero.AddToClassList("honor");
            else if (_examAvg < 10) hero.AddToClassList("defect");
            var col = Box();
            var score = Text("0", "ea-hero-score", "bold");
            col.Add(score);
            col.Add(Text(Loc.Get("game.exam.ea.verdict." + verdictKey), "ea-hero-verdict", "bold"));
            hero.Add(col);
            _card.Add(hero);
            int target = _examAvg;
            Tween.Run(score, 0.9f, Easing.OutCubic, t => score.text = Mathf.RoundToInt(target * t) + "/20");
            Pop(hero, 1.1f, 0.4f);

            int total = Mathf.Max(1, _session.Challenges.Count);
            var stats = Box("ea-stats");
            stats.Add(StatChip("🎯", Loc.Format("game.exam.ea.stat.acc", Mathf.RoundToInt(100f * _correctTotal / total))));
            stats.Add(StatChip("🔥", Loc.Format("game.exam.ea.stat.combo", Mathf.Max(1, _bestCombo))));
            if (_fastest < float.MaxValue)
                stats.Add(StatChip("⚡", Loc.Format("game.exam.ea.stat.fast", _fastest.ToString("0.0"))));
            if (_tokensUsed > 0)
                stats.Add(StatChip("🧠", Loc.Format("game.exam.ea.stat.tokens", _tokensUsed)));
            _card.Add(stats);

            var scroll = Scroll("st-modal-scroll");
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                string subj = GameCatalog.Subjects[i];
                int sc;
                if (TcasMode)
                {
                    if (!_totalMap.TryGetValue(i, out int tcTot) || tcTot <= 0) continue;
                    _correctMap.TryGetValue(i, out int tcCor);
                    sc = Mathf.RoundToInt(20f * Mathf.Clamp(tcCor, 0, tcTot) / tcTot);
                }
                else sc = IsFinal ? StudyPlan.FinalScoreInt(st, i) : StudyPlan.MidtermScoreInt(st, i);
                var r = Box("st-rep-row");
                var sCol = Box("st-rep-subj");
                sCol.Add(EmojiGlyph(StudyPlan.SubjectEmoji(subj), "st-task-subj-emoji"));
                sCol.Add(Text(StudyPlan.SubjectName(_state, i), "st-rep-subj-txt", "medium"));
                r.Add(sCol);
                var barBox = Box("ea-sbar");
                var fill = Box("ea-sbar-fill");
                if (sc >= 15) fill.AddToClassList("good");
                else if (sc < 10) fill.AddToClassList("bad");
                barBox.Add(fill);
                r.Add(barBox);
                var gPill = Box("st-rep-grade");
                if (sc >= 15) gPill.AddToClassList("good");
                else if (sc < 10) gPill.AddToClassList("bad");
                gPill.Add(Text(sc + "/20", "st-rep-grade-txt", "bold"));
                r.Add(gPill);
                scroll.Add(r);
                float pct = Mathf.Clamp01(sc / 20f) * 100f;
                int delay = 120 + i * 90;
                fill.style.width = Length.Percent(0);
                Later(delay, () => Tween.Run(fill, 0.5f, Easing.OutCubic, t => fill.style.width = Length.Percent(pct * t)));
            }
            _card.Add(scroll);

            var ok = Box("st-modal-cta");
            ok.Add(Text(Loc.Get("game.placement.ok"), "st-modal-cta-label", "bold"));
            Tap(ok, () => { _tick?.Pause(); _onClose?.Invoke(); });
            _card.Add(ok);
        }

        static VisualElement StatChip(string emoji, string text)
        {
            var chip = Box("ea-chip");
            chip.Add(EmojiLabel(emoji, "ea-chip-emoji"));
            chip.Add(Text(text, "ea-chip-txt", "bold"));
            return chip;
        }
    }
}
