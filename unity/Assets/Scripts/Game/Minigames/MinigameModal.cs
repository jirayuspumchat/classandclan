using System;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// หน้าต่าง Modal กลางสำหรับมินิเกมกิจกรรมร่วมกับ NPC ทั้ง 10 เกม
    /// รวมส่วนหัว, Chibi NPC + บับเบิ้ลโต้ตอบสด, ดาวความยาก, ป้ายนิสัย, สกอร์บอร์ด, พื้นที่เกม และจังหวะวัดใจ
    /// </summary>
    public static class MinigameModal
    {
        static StyleSheet _cachedSheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _cachedSheet = null;

        public static void Open(
            VisualElement host,
            GameState state,
            Student npc,
            SocialCatalog.ActivityDef act,
            Action<MinigameResult> onFinished)
        {
            if (host == null || state == null || npc == null || act == null)
            {
                onFinished?.Invoke(MinigameResult.Skipped(MinigameKind.None));
                return;
            }

            var kind = MinigameRegistry.KindOf(act.Id);
            if (kind == MinigameKind.None)
            {
                onFinished?.Invoke(MinigameResult.Skipped(kind));
                return;
            }

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, npc);
            var profile = MinigameNpcBrain.BuildProfile(state, npc, rel, act, kind);
            // string.GetHashCode ไม่คงที่ข้ามแพลตฟอร์ม ใช้แฮชคงที่แทนเพื่อให้ seed เดิมได้เกมเดิม
            int seed = unchecked(state.seed ^ (state.clock.Turn * 7919) ^ (npc.id * 997) ^ StableHash(act.Id));
            var rng = new System.Random(seed);

            // โหลด USS เฉพาะมินิเกม
            if (_cachedSheet == null) _cachedSheet = Resources.Load<StyleSheet>("UI/ActivityMinigame");

            var scrim = new VisualElement();
            scrim.name = "mg-scrim";
            scrim.AddToClassList("mg-scrim");
            if (_cachedSheet != null) scrim.styleSheets.Add(_cachedSheet);

            var card = new VisualElement();
            card.AddToClassList("mg-card");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(card);

            bool closed = false;
            IMinigameView activeGame = null;

            void CloseWith(MinigameResult res)
            {
                if (closed) return;
                closed = true;
                try { activeGame?.Dispose(); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
                scrim.RemoveFromHierarchy();
                onFinished?.Invoke(res);
            }

            // ===== 1. หัว: ชื่อเกม + ปุ่มข้าม =====
            var header = new VisualElement();
            header.AddToClassList("mg-header");
            var titleLbl = new Label($"{act.Emoji} {Loc.Get("game.soc.act." + act.Id)}");
            titleLbl.AddToClassList("mg-title");
            header.Add(titleLbl);

            var skipBtn = new Button(() => CloseWith(MinigameResult.Skipped(kind)))
            {
                text = Loc.Get("game.mg.skip")
            };
            skipBtn.AddToClassList("mg-skip-btn");
            header.Add(skipBtn);
            card.Add(header);

            // ===== 2. แถบ NPC: รูปหัว + ชื่อ + คำพูดสด (ไม่มีป้ายนิสัย ผู้ออกแบบตัดออก) =====
            var npcRow = new VisualElement();
            npcRow.AddToClassList("mg-npc-row");

            var avWrap = new VisualElement();
            avWrap.AddToClassList("mg-npc-av");
            // รูปหัวแบบเดียวกับการ์ดคน: กล่องตัดขอบกลม + ChibiView เต็มกล่อง (gm-avatar-chibi) ป้ายอารมณ์อยู่นอกกล่องตัดขอบ
            var avClip = new VisualElement();
            avClip.AddToClassList("mg-npc-av-clip");
            var chibi = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(state, npc) };
            chibi.AddToClassList("gm-avatar-chibi");
            avClip.Add(chibi);
            avWrap.Add(avClip);

            var moodBadge = new Label("🙂");
            moodBadge.AddToClassList("mg-mood-badge");
            avWrap.Add(moodBadge);
            npcRow.Add(avWrap);

            var npcInfo = new VisualElement();
            npcInfo.AddToClassList("mg-npc-info");
            var nameRow = new VisualElement();
            nameRow.AddToClassList("mg-npc-name-row");
            var nameLbl = new Label(GameText.Nick(npc));
            nameLbl.AddToClassList("mg-npc-name");
            nameRow.Add(nameLbl);
            // แพ้ผู้เล่นติดกันแล้วไปซุ่มซ้อมมา: ป้ายเดียวที่โชว์บนแถบ NPC เพราะบอกว่ารอบนี้ยากขึ้นจริง
            if (profile.Trained)
            {
                var trained = new Label(Loc.Get("game.mg.tag.trained"));
                trained.AddToClassList("mg-npc-badge");
                nameRow.Add(trained);
            }
            npcInfo.Add(nameRow);
            var speechBubble = new Label();
            speechBubble.AddToClassList("mg-speech");
            npcInfo.Add(speechBubble);
            npcRow.Add(npcInfo);
            card.Add(npcRow);

            // ===== 3. สกอร์: ตัวเลขใหญ่ซ้ายขวา ชื่อเล็กกำกับ กลางเป็นเป้าหมายของเกม =====
            var scoreRow = new VisualElement();
            scoreRow.AddToClassList("mg-score-row");

            Label ScoreSide(string name, bool right, out Label num)
            {
                var side = new VisualElement();
                side.AddToClassList("mg-score-side");
                if (right) side.AddToClassList("right");
                var nameL = new Label(name);
                nameL.AddToClassList("mg-score-name");
                num = new Label("0");
                num.AddToClassList("mg-score-num");
                if (right) { side.Add(num); side.Add(nameL); }
                else { side.Add(nameL); side.Add(num); }
                scoreRow.Add(side);
                return nameL;
            }

            ScoreSide(Loc.Get("game.mg.you"), false, out var pScoreLbl);
            var midScoreLbl = new Label("");
            midScoreLbl.AddToClassList("mg-score-mid");
            scoreRow.Add(midScoreLbl);
            ScoreSide(GameText.Nick(npc), true, out var nScoreLbl);
            card.Add(scoreRow);

            // ===== 4. พื้นที่เกม + ชั้นวัดใจ/จบเกม =====
            // เนื้อหาเกมเลื่อนได้เมื่อสูงเกินการ์ด (เช่น ไพ่บนมือหลายแถว หรือจอเตี้ย)
            var gameContainer = new ScrollView(ScrollViewMode.Vertical);
            gameContainer.AddToClassList("mg-content");
            gameContainer.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            card.Add(gameContainer);

            var overlay = new VisualElement();
            overlay.AddToClassList("mg-overlay");
            overlay.style.display = DisplayStyle.None;
            card.Add(overlay);

            var mgHost = new MinigameHost(state, npc, rel, act, profile, rng);
            mgHost.SetScore = (ps, ns, label) =>
            {
                pScoreLbl.text = ps.ToString();
                nScoreLbl.text = ns.ToString();
                midScoreLbl.text = label ?? "";
            };
            mgHost.Say = (line, mood) =>
            {
                speechBubble.text = line ?? "";
                moodBadge.text = MoodEmoji(mood);
            };
            // จังหวะวัดใจ: คำพูดของ NPC + ปุ่มตัวเลือกแบบเดียวกับการ์ดตัดสินใจทั้งเกม (ChoiceButton พื้นมิ้นต์เข้ม)
            string dilemmaTag = "";
            int dilemmaPick = -1;
            mgHost.ShowDilemma = (prompt, onPick) =>
            {
                dilemmaTag = prompt.Tag ?? "";
                overlay.Clear();
                overlay.style.display = DisplayStyle.Flex;

                var box = new VisualElement();
                box.AddToClassList("mg-sheet");
                var qLbl = new Label(prompt.Question);
                qLbl.AddToClassList("mg-sheet-q");
                box.Add(qLbl);

                bool picked = false;
                for (int i = 0; i < prompt.Options.Length; i++)
                {
                    int idx = i;
                    var btn = SocialModals.ChoiceButton(prompt.Options[i], "mint");
                    btn.AddToClassList("mg-choice");
                    Ui.Tap(btn, () =>
                    {
                        if (picked || closed) return;
                        picked = true;
                        dilemmaPick = idx;
                        overlay.style.display = DisplayStyle.None;
                        overlay.Clear();
                        if (prompt.ReplyLines != null && idx < prompt.ReplyLines.Length)
                            mgHost.Say(prompt.ReplyLines[idx], prompt.ReplyMoods != null && idx < prompt.ReplyMoods.Length ? prompt.ReplyMoods[idx] : NpcMoodFx.Happy);
                        onPick?.Invoke(idx);
                    });
                    box.Add(btn);
                }
                overlay.Add(box);
            };
            // จบเกม: บอกผลสั้น ๆ แล้วไปการ์ดผลลัพธ์ (สรุปเกมกับค่าที่เปลี่ยนอยู่ในการ์ดผลลัพธ์ที่เดียว ไม่ซ้ำตรงนี้)
            mgHost.Complete = res =>
            {
                res.DilemmaTag = dilemmaTag;
                res.DilemmaPick = dilemmaPick;
                overlay.Clear();
                overlay.style.display = DisplayStyle.Flex;

                var box = new VisualElement();
                box.AddToClassList("mg-sheet");
                string bannerKey = res.Outcome == MinigameOutcome.Win
                    ? "game.mg.res.win"
                    : res.Outcome == MinigameOutcome.Draw
                        ? "game.mg.res.draw"
                        : "game.mg.res.lose";
                var banner = new Label(Loc.Get(bannerKey));
                banner.AddToClassList("mg-result-title");
                box.Add(banner);
                var score = new Label($"{res.PlayerScore} - {res.NpcScore}");
                score.AddToClassList("mg-result-score");
                if (res.Kind != MinigameKind.MiniUno) box.Add(score);

                var doneBtn = SocialModals.ChoiceButton(Loc.Get("game.mg.res.continue"), res.Outcome == MinigameOutcome.Win ? "mint" : "ink");
                doneBtn.AddToClassList("mg-choice");
                Ui.Tap(doneBtn, () => CloseWith(res));
                box.Add(doneBtn);
                overlay.Add(box);
            };

            // สร้าง instance ของมินิเกมตามชนิด
            activeGame = CreateGame(mgHost, kind);
            gameContainer.Add(activeGame.Root);

            // ปุ่มย้อนกลับ (Android/Esc) เรียกตัวนี้ = กดข้าม ผลกิจกรรมยังสรุปตามปกติ
            scrim.userData = (Action)(() => CloseWith(MinigameResult.Skipped(kind)));

            // ถูกถอดออกจากจอโดยไม่ได้ปิดเอง (ออกจากหน้าเกม ล้างหน้าจอ): พลังงานถูกหักไปแล้ว ต้องสรุปผลแบบข้ามเสมอ
            // ไม่ให้กิจกรรมหายฟรี ๆ แต่ติดธง Aborted ให้ผู้เรียกไม่ต้องเปิดการ์ดผลลัพธ์บนหน้าที่กำลังถูกล้าง
            scrim.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (closed) return;
                closed = true;
                try { activeGame?.Dispose(); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
                var aborted = MinigameResult.Skipped(kind);
                aborted.Aborted = true;
                onFinished?.Invoke(aborted);
            });

            host.Add(scrim);
            ScrollGestures.Attach(gameContainer);
            activeGame.Start();
        }

        static IMinigameView CreateGame(MinigameHost host, MinigameKind kind)
        {
            switch (kind)
            {
                case MinigameKind.RpsFlick: return new RpsFlickMinigame(host);
                case MinigameKind.Charades: return new CharadesMinigame(host);
                case MinigameKind.MiniUno: return new MiniUnoMinigame(host);
                case MinigameKind.MiniCheckers: return new MiniCheckersMinigame(host);
                default: return new TimingActionMinigame(host, kind);
            }
        }

        /// <summary>หน้าต่างมินิเกมที่เปิดอยู่ (ถ้ามี) ปิดแบบกดข้าม คืนค่า true ถ้าปิดได้ ใช้กับปุ่มย้อนกลับ</summary>
        public static bool TrySkipOpen(VisualElement root)
        {
            var open = root?.Q("mg-scrim");
            if (open?.userData is Action skip)
            {
                skip();
                return true;
            }
            return false;
        }

        static int StableHash(string text)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in text ?? "") h = (h ^ c) * 16777619;
                return h;
            }
        }

        static string MoodEmoji(NpcMoodFx mood)
        {
            switch (mood)
            {
                case NpcMoodFx.Happy: return "😄";
                case NpcMoodFx.Smug: return "😏";
                case NpcMoodFx.Shocked: return "😲";
                case NpcMoodFx.Flustered: return "😳";
                case NpcMoodFx.Tilted: return "😤";
                case NpcMoodFx.Cheering: return "🤩";
                default: return "🙂";
            }
        }
    }
}
