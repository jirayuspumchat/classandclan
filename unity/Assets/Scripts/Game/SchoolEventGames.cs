using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// มินิเกมของงานโรงเรียนประจำปี: จับจังหวะ · รัวแตะ · จำลำดับ · จับคู่ภาพ
    /// ผู้เล่นลงมือเล่นเองและคะแนน 0-100 ที่ได้เป็นตัวกำหนดผลของงาน (ทักษะช่วยให้เกมง่ายขึ้น)
    /// </summary>
    public static class SchoolEventGames
    {
        public const string KTiming = "timing", KTap = "tap", KSeq = "seq", KPairs = "pairs";

        /// <summary>บทบาทแต่ละแบบในแต่ละงานใช้มินิเกมอะไร</summary>
        public static string KindOf(string stageId, string optionId)
        {
            switch (stageId + "." + optionId)
            {
                case "scout.cook": return KTiming;
                case "scout.sing": return KSeq;
                case "scout.tent": return KTap;
                case "sports1.athlete": return KTap;
                case "sports1.cheer": return KSeq;
                case "sports1.fund": return KPairs;
                case "sports2.race": return KTap;
                case "sports2.parade": return KSeq;
                case "sports2.stand": return KTiming;
                case "trip.guide": return KPairs;
                case "trip.photo": return KTiming;
                case "trip.lead": return KSeq;
                case "children.booth": return KPairs;
                case "children.magic": return KSeq;
                case "children.care": return KTiming;
                case "concert.sing": return KTiming;
                case "concert.band": return KSeq;
                case "concert.crew": return KTap;
                case "meet_academic.quiz": return KPairs;
                case "meet_academic.debate": return KTiming;
                case "meet_academic.project": return KSeq;
                case "meet_sports.relay": return KTap;
                case "meet_sports.kick": return KTiming;
                case "meet_sports.team": return KSeq;
                case "meet_music.solo": return KTiming;
                case "meet_music.band": return KSeq;
                case "meet_music.crew": return KTap;
                default: return KTiming;
            }
        }

        /// <summary>power = ทักษะ/2 + โบนัสซ้อมมา (ยิ่งสูงเกมยิ่งง่าย)</summary>
        public static VisualElement Build(string kind, int power, Action<int> onDone)
        {
            switch (kind)
            {
                case KTap: return BuildTap(power, onDone);
                case KSeq: return BuildSeq(power, onDone);
                case KPairs: return BuildPairs(power, onDone);
                default: return BuildTiming(power, onDone);
            }
        }

        public static string Grade(int score) => score >= 85 ? "S" : score >= 65 ? "A" : score >= 45 ? "B" : "C";

        static void Loop(VisualElement host, Func<float, bool> step)
        {
            float last = Time.realtimeSinceStartup;
            IVisualElementScheduledItem item = null;
            item = host.schedule.Execute(() =>
            {
                float now = Time.realtimeSinceStartup;
                float dt = Mathf.Min(0.1f, now - last);
                last = now;
                if (host.panel == null || !step(dt)) item.Pause();
            }).Every(16);
        }

        static VisualElement Root(string hintKey)
        {
            var root = Box("mg-root");
            root.Add(Text(Loc.Get(hintKey), "mg-hint"));
            return root;
        }

        // ---------- จับจังหวะ ----------

        static VisualElement BuildTiming(int power, Action<int> onDone)
        {
            var root = Root("game.sev.mg.timing.hint");
            var round = Text("", "mg-round", "bold");
            root.Add(round);
            var track = Box("mg-track");
            var zone = Box("mg-zone");
            var marker = Box("mg-marker");
            track.Add(zone);
            track.Add(marker);
            root.Add(track);
            var fb = Text(" ", "mg-fb", "bold");
            root.Add(fb);
            var btn = Box("mg-btn");
            btn.Add(Text(Loc.Get("game.sev.mg.stop"), "mg-btn-txt", "bold"));
            root.Add(btn);

            const int rounds = 4;
            int r = 0;
            float pos = 0f, dir = 1f, speed = 0f, center = 0f, zw = 0f, total = 0f;
            bool running = false, finished = false;

            void Begin()
            {
                zw = 14f + power / 6f;
                center = UnityEngine.Random.Range(zw / 2f + 6f, 94f - zw / 2f);
                speed = 75f + r * 20f - power / 4f;
                pos = UnityEngine.Random.Range(0f, 100f);
                dir = UnityEngine.Random.value < 0.5f ? 1f : -1f;
                zone.style.left = Length.Percent(center - zw / 2f);
                zone.style.width = Length.Percent(zw);
                round.text = Loc.Format("game.sev.mg.round", r + 1, rounds);
                fb.text = " ";
                running = true;
            }

            Tap(btn, () =>
            {
                if (!running) return;
                running = false;
                float dist = Mathf.Abs(pos - center), half = zw / 2f;
                float sc = dist <= half ? 100f - dist / half * 18f : Mathf.Max(0f, 82f - (dist - half) * 3.4f);
                total += sc;
                fb.text = Loc.Get(sc >= 88f ? "game.sev.mg.perfect" : sc >= 60f ? "game.sev.mg.near" : "game.sev.mg.miss");
                fb.EnableInClassList("good", sc >= 60f);
                fb.EnableInClassList("bad", sc < 60f);
                SfxPlayer.Play(sc >= 60f ? SfxId.Positive : SfxId.ConflictHit);
                root.schedule.Execute(() =>
                {
                    r++;
                    if (r >= rounds) { finished = true; onDone?.Invoke(Mathf.RoundToInt(total / rounds)); }
                    else Begin();
                }).StartingIn(700);
            }, SfxId.None);

            Loop(root, dt =>
            {
                if (running)
                {
                    pos += dir * speed * dt;
                    if (pos >= 100f) { pos = 100f; dir = -1f; }
                    if (pos <= 0f) { pos = 0f; dir = 1f; }
                    marker.style.left = Length.Percent(pos * 0.96f);
                }
                return !finished;
            });
            root.schedule.Execute(Begin).StartingIn(500);
            return root;
        }

        // ---------- รัวแตะ ----------

        static VisualElement BuildTap(int power, Action<int> onDone)
        {
            var root = Root("game.sev.mg.tap.hint");
            var time = Text(Loc.Get("game.sev.mg.ready"), "mg-round", "bold");
            root.Add(time);
            var track = Box("mg-bar");
            var fill = Box("mg-bar-fill");
            track.Add(fill);
            root.Add(track);
            var big = Box("mg-tapbtn");
            big.Add(Text(Loc.Get("game.sev.mg.tap"), "mg-tapbtn-txt", "bold"));
            root.Add(big);

            int target = Mathf.Max(18, 38 - power / 5), taps = 0;
            float left = 6f;
            bool started = false, finished = false;

            void Finish()
            {
                if (finished) return;
                finished = true;
                SfxPlayer.Play(SfxId.Victory);
                int score = Mathf.Min(100, taps * 100 / target);
                root.schedule.Execute(() => onDone?.Invoke(score)).StartingIn(500);
            }

            Tap(big, () =>
            {
                if (finished) return;
                started = true;
                taps++;
                fill.style.width = Length.Percent(Mathf.Min(100f, taps * 100f / target));
                big.style.scale = new Scale(new Vector3(0.94f, 0.94f, 1f));
                big.schedule.Execute(() => big.style.scale = StyleKeyword.Null).StartingIn(60);
                if (taps >= target) Finish();
            }, SfxId.Select);

            Loop(root, dt =>
            {
                if (started && !finished)
                {
                    left -= dt;
                    time.text = Loc.Format("game.sev.mg.time", Mathf.Max(0f, left).ToString("0.0"));
                    if (left <= 0f) Finish();
                }
                return !finished;
            });
            return root;
        }

        // ---------- จำลำดับ ----------

        static readonly string[] PadEmoji = { "🎵", "🎸", "🎺", "🎤" };

        static VisualElement BuildSeq(int power, Action<int> onDone)
        {
            var root = Root("game.sev.mg.seq.hint");
            var status = Text(" ", "mg-round", "bold");
            root.Add(status);
            var pads = new VisualElement[4];

            int[] lens = power >= 40 ? new[] { 3, 3, 4 } : new[] { 3, 4, 5 };
            int round = 0, idx = 0, cleared = 0;
            var seq = new List<int>();
            bool input = false, over = false;

            void Flash(int i, int ms)
            {
                pads[i].AddToClassList("lit");
                root.schedule.Execute(() => pads[i].RemoveFromClassList("lit")).StartingIn(ms);
            }

            void End(float partial)
            {
                if (over) return;
                over = true;
                input = false;
                int score = Mathf.RoundToInt((cleared + partial) / lens.Length * 100f);
                root.schedule.Execute(() => onDone?.Invoke(score)).StartingIn(650);
            }

            void StartRound()
            {
                seq.Clear();
                for (int i = 0; i < lens[round]; i++) seq.Add(UnityEngine.Random.Range(0, 4));
                idx = 0;
                input = false;
                status.text = Loc.Get("game.sev.mg.watch");
                int t = 500;
                foreach (int p in seq)
                {
                    int pp = p;
                    root.schedule.Execute(() => { Flash(pp, 380); SfxPlayer.Play(SfxId.Select); }).StartingIn(t);
                    t += 620;
                }
                root.schedule.Execute(() => { input = true; status.text = Loc.Get("game.sev.mg.your_turn"); }).StartingIn(t);
            }

            void Press(int i)
            {
                if (!input || over) return;
                Flash(i, 200);
                if (seq[idx] == i)
                {
                    idx++;
                    if (idx >= seq.Count)
                    {
                        input = false;
                        cleared++;
                        round++;
                        SfxPlayer.Play(SfxId.Positive);
                        if (round >= lens.Length) End(0f);
                        else root.schedule.Execute(StartRound).StartingIn(800);
                    }
                }
                else
                {
                    SfxPlayer.Play(SfxId.ConflictHit);
                    status.text = Loc.Get("game.sev.mg.miss");
                    End(idx / (float)seq.Count);
                }
            }

            var grid = Box("mg-pads");
            for (int i = 0; i < 4; i++)
            {
                int pi = i;
                var pad = Box("mg-pad", "mg-p" + i);
                pad.Add(EmojiGlyph(PadEmoji[i], "mg-pad-emoji"));
                pads[i] = pad;
                Tap(pad, () => Press(pi), SfxId.None);
                grid.Add(pad);
            }
            root.Add(grid);
            root.schedule.Execute(StartRound).StartingIn(600);
            return root;
        }

        // ---------- จับคู่ภาพ ----------

        static readonly string[] PairEmoji = { "⛺", "🚌", "🎈", "🎽", "🎂", "🎁", "🧁", "⚽", "🎸", "🎨" };

        static VisualElement BuildPairs(int power, Action<int> onDone)
        {
            var root = Root("game.sev.mg.pairs.hint");
            var info = Text(" ", "mg-round", "bold");
            root.Add(info);
            var grid = Box("mg-cards");
            root.Add(grid);

            var pick = PairEmoji.OrderBy(_ => UnityEngine.Random.value).Take(6).ToList();
            var deck = pick.Concat(pick).OrderBy(_ => UnityEngine.Random.value).ToArray();
            var cards = new VisualElement[12];
            var faces = new VisualElement[12];
            var backs = new VisualElement[12];
            var up = new bool[12];
            var done = new bool[12];
            int attempts = 12 + power / 10, matched = 0, first = -1;
            bool locked = true, over = false;

            void Show(int i, bool on)
            {
                up[i] = on;
                faces[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                backs[i].style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            }

            void Refresh() => info.text = Loc.Format("game.sev.mg.moves", attempts);

            void End()
            {
                if (over) return;
                over = true;
                int score = matched >= 6 ? Mathf.Min(100, 70 + attempts * 5) : matched * 11;
                SfxPlayer.Play(matched >= 6 ? SfxId.Victory : SfxId.ConflictHit);
                root.schedule.Execute(() => onDone?.Invoke(score)).StartingIn(650);
            }

            void Flip(int i)
            {
                if (locked || over || up[i] || done[i]) return;
                Show(i, true);
                if (first < 0) { first = i; return; }
                attempts--;
                int a = first;
                first = -1;
                if (deck[a] == deck[i])
                {
                    done[a] = done[i] = true;
                    matched++;
                    cards[a].AddToClassList("ok");
                    cards[i].AddToClassList("ok");
                    SfxPlayer.Play(SfxId.Positive);
                    Refresh();
                    if (matched >= 6 || attempts <= 0) End();
                }
                else
                {
                    locked = true;
                    Refresh();
                    root.schedule.Execute(() =>
                    {
                        Show(a, false);
                        Show(i, false);
                        locked = false;
                        if (attempts <= 0) End();
                    }).StartingIn(650);
                }
            }

            for (int i = 0; i < 12; i++)
            {
                int ci = i;
                var card = Box("mg-card");
                faces[i] = EmojiGlyph(deck[i], "mg-card-emoji");
                backs[i] = Text("?", "mg-card-back", "bold");
                card.Add(faces[i]);
                card.Add(backs[i]);
                Tap(card, () => Flip(ci), SfxId.Select);
                cards[i] = card;
                grid.Add(card);
                Show(i, true);
            }
            Refresh();
            info.text = Loc.Get("game.sev.mg.memorize");
            root.schedule.Execute(() =>
            {
                for (int i = 0; i < 12; i++) Show(i, false);
                locked = false;
                Refresh();
            }).StartingIn(1900);
            return root;
        }
    }
}
