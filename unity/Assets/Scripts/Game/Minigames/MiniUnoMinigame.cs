using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// มินิเกม 9: เล่นการ์ดอูโน่ฉบับย่อ (uno_cards)
    /// 4 สี (แดง น้ำเงิน เขียว เหลือง) เลข 1-5 + การ์ดแกล้ง (+2, ข้ามตา, เปลี่ยนสี) เริ่มคนละ 5 ใบ
    /// AI ปรับสไตล์ตามนิสัย NPC (สายปั่นกัก +2 ไว้ดักตอนเหลือ 1 ใบ, สายใจดีขอโทษตอนแกล้ง, สายคำนวณคุมสี)
    /// </summary>
    public sealed class MiniUnoMinigame : IMinigameView
    {
        // Color: 0=Red, 1=Blue, 2=Green, 3=Yellow, 4=Wild
        // Value: 1..5 = ตัวเลข, 10 = +2, 11 = ข้ามตา (Skip), 12 = เปลี่ยนสี (Wild)
        public struct Card
        {
            public int Color;
            public int Value;
            public Card(int c, int v) { Color = c; Value = v; }
        }

        // สีไพ่เข้มพอให้ตัวเลขขาวอ่านออก ยกเว้นเหลืองที่ใช้ตัวเลขน้ำเงินดำ
        static readonly Color[] CardColors =
        {
            MinigameVisuals.Hex(0xDC2626), // Red
            MinigameVisuals.Hex(0x2563EB), // Blue
            MinigameVisuals.Hex(0x16A34A), // Green
            MinigameVisuals.Hex(0xEAB308), // Yellow
            MinigameVisuals.Hex(0x334155), // Wild
        };

        const float HandCardW = 56f;
        const float HandRowH = 92f;
        const float MinCardStep = 40f; // ไพ่ซ้อนกันแล้วยังเหลือที่แตะกว้างอย่างน้อย 40px ไม่พอค่อยขึ้นแถวใหม่

        // เพดานจำนวนตา (ลง/จั่วรวมทั้งสองฝั่ง) กันเกมยืดไม่จบ ครบแล้วใครเหลือไพ่น้อยกว่าชนะ
        const int MaxTurns = 80;

        readonly MinigameHost _host;
        readonly VisualElement _root;
        readonly VisualElement _npcHandRow;
        readonly VisualElement _topSlot;
        readonly Label _turnLabel;
        readonly VisualElement _wildRow;
        readonly VisualElement _handWrap;
        readonly VisualElement _actionBar;
        readonly Button _drawBtn;
        readonly Button _unoBtn;

        readonly List<Card> _deck = new List<Card>();
        readonly List<Card> _discard = new List<Card>();
        readonly List<Card> _pHand = new List<Card>();
        readonly List<Card> _nHand = new List<Card>();

        int _activeColor;
        Card _topCard;
        bool _playerTurn = true;
        bool _waitingWild;
        bool _unoCalled;
        bool _dilemmaShown;
        bool _paused;
        bool _disposed;
        int _turnsPlayed;
        int _harsh;              // ผู้เล่นลง +2 หรือข้ามตาใส่ NPC กี่ครั้ง
        string _lastAction = ""; // สิ่งที่เพิ่งเกิด (NPC ลงอะไร จั่วกี่ใบ) แสดงเหนือบรรทัดบอกตา
        bool _popTop;            // ไพ่บนกองเพิ่งเปลี่ยนเพราะ NPC ลง: เด้งให้เห็น
        const int NpcTurnDelayMs = 1100;
        int _extraClose, _extraTrust, _extraRespect, _extraHappy;

        public VisualElement Root => _root;

        public MiniUnoMinigame(MinigameHost host)
        {
            _host = host;
            _root = new VisualElement();
            _root.AddToClassList("mg-game-body");

            // โต๊ะ: หลังไพ่ของ NPC ด้านบน กองจั่ว (แตะเพื่อจั่วได้) กับไพ่ใบบนสุดตรงกลาง
            var table = new VisualElement();
            table.AddToClassList("mg-uno-table");
            _npcHandRow = new VisualElement();
            _npcHandRow.AddToClassList("mg-uno-npc-hand");
            table.Add(_npcHandRow);

            var center = new VisualElement();
            center.AddToClassList("mg-uno-center");
            var pile = new VisualElement();
            pile.AddToClassList("mg-uno-pile");
            for (int i = 0; i < 2; i++)
            {
                var back = CardBack();
                back.style.left = i * 3f;
                back.style.top = i * -3f;
                pile.Add(back);
            }
            Ui.Tap(pile, OnPlayerDraw);
            center.Add(pile);
            _topSlot = new VisualElement();
            center.Add(_topSlot);
            table.Add(center);
            _root.Add(table);

            _turnLabel = new Label();
            _turnLabel.AddToClassList("mg-substatus");
            _root.Add(_turnLabel);

            _wildRow = new VisualElement();
            _wildRow.AddToClassList("mg-wild-row");
            _wildRow.style.display = DisplayStyle.None;
            string[] cKeys = { "game.mg.uno.c_red", "game.mg.uno.c_blue", "game.mg.uno.c_green", "game.mg.uno.c_yellow" };
            for (int i = 0; i < 4; i++)
            {
                int colIdx = i;
                var cb = new Button(() => OnPickWildColor(colIdx)) { text = Loc.Get(cKeys[i]) };
                cb.AddToClassList("mg-wild-btn");
                cb.style.backgroundColor = CardColors[i];
                _wildRow.Add(cb);
            }
            _root.Add(_wildRow);

            _handWrap = new VisualElement();
            _handWrap.AddToClassList("mg-uno-hand");
            _handWrap.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (Mathf.Abs(e.oldRect.width - e.newRect.width) > 0.5f) LayoutHand();
            });
            _root.Add(_handWrap);

            _actionBar = new VisualElement();
            _actionBar.AddToClassList("mg-choice-row");
            _drawBtn = new Button(OnPlayerDraw) { text = Loc.Get("game.mg.uno.draw") };
            _drawBtn.AddToClassList("mg-act-btn");
            _unoBtn = new Button(OnCallUno) { text = Loc.Get("game.mg.uno.shout") };
            _unoBtn.AddToClassList("mg-act-btn");
            _unoBtn.AddToClassList("accent");
            _actionBar.Add(_drawBtn);
            _actionBar.Add(_unoBtn);
            _root.Add(_actionBar);
        }

        public void Start()
        {
            BuildDeck();
            for (int i = 0; i < 5; i++)
            {
                _pHand.Add(DrawOne());
                _nHand.Add(DrawOne());
            }
            // เปิดการ์ดใบแรกที่เป็นเลขปกติ
            _topCard = DrawOne();
            int safety = 0;
            while (_topCard.Color == 4 && safety++ < 10)
            {
                _deck.Insert(0, _topCard);
                _topCard = DrawOne();
            }
            if (_topCard.Color == 4) _topCard = new Card(0, 1);
            _activeColor = _topCard.Color;
            _discard.Add(_topCard);

            _host.Say(MinigameNpcBrain.Line(_host.Profile, "intro", GameText.Nick(_host.Npc)), NpcMoodFx.Happy);
            RefreshUi();
        }

        public void Dispose()
        {
            _disposed = true;
        }

        void BuildDeck()
        {
            _deck.Clear();
            for (int c = 0; c < 4; c++)
            {
                for (int v = 1; v <= 5; v++)
                {
                    _deck.Add(new Card(c, v));
                    _deck.Add(new Card(c, v));
                }
                _deck.Add(new Card(c, 10)); // +2
                _deck.Add(new Card(c, 11)); // Skip
            }
            for (int w = 0; w < 3; w++) _deck.Add(new Card(4, 12)); // Wild
            Shuffle(_deck);
        }

        void Shuffle(List<Card> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _host.Rng.Next(i + 1);
                var tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }

        Card DrawOne()
        {
            if (_deck.Count == 0)
            {
                // สลับกองทิ้งกลับมาใช้ใหม่
                for (int i = 0; i < _discard.Count - 1; i++) _deck.Add(_discard[i]);
                if (_discard.Count > 1)
                {
                    var keep = _discard[_discard.Count - 1];
                    _discard.Clear();
                    _discard.Add(keep);
                }
                if (_deck.Count == 0) BuildDeck();
                else Shuffle(_deck);
            }
            int last = _deck.Count - 1;
            var card = _deck[last];
            _deck.RemoveAt(last);
            return card;
        }

        bool CanPlay(Card c) => c.Color == 4 || c.Color == _activeColor || c.Value == _topCard.Value;

        /// <summary>ตัวอักษรบนหน้าไพ่ (เลขกับ +2) · ข้ามตากับเปลี่ยนสีวาดเป็นรูปแทน (null)</summary>
        static string CardFace(Card c)
        {
            if (c.Value == 10) return "+2";
            if (c.Value >= 11) return null;
            return c.Value.ToString();
        }

        static string ColorName(int c)
        {
            string[] keys = { "game.mg.uno.c_red", "game.mg.uno.c_blue", "game.mg.uno.c_green", "game.mg.uno.c_yellow" };
            return Loc.Get(keys[Mathf.Clamp(c, 0, 3)]);
        }

        /// <summary>ชื่อไพ่สำหรับบรรทัดบอกว่า NPC ลงอะไร เช่น "แดง 3" "น้ำเงิน +2" "เขียว ข้ามตา"</summary>
        static string CardName(Card c)
        {
            if (c.Color == 4) return Loc.Get("game.mg.uno.v_wild");
            string v = c.Value == 10 ? "+2" : c.Value == 11 ? Loc.Get("game.mg.uno.v_skip") : c.Value.ToString();
            return ColorName(c.Color) + " " + v;
        }

        static VisualElement CardBack()
        {
            var back = new VisualElement();
            back.AddToClassList("mg-uno-back");
            back.pickingMode = PickingMode.Ignore;
            var mark = new VisualElement();
            mark.AddToClassList("mg-uno-back-mark");
            mark.pickingMode = PickingMode.Ignore;
            back.Add(mark);
            return back;
        }

        /// <summary>หน้าไพ่: พื้นสีของไพ่ ขอบขาว เลขใหญ่ตรงกลางกับเลขเล็กมุมบน · ไพ่เปลี่ยนสีบนกองทิ้งใช้สีที่เลือกไว้</summary>
        static VisualElement BuildCard(Card c, bool big, int shownColor)
        {
            int col = c.Color == 4 && shownColor >= 0 && shownColor < 4 ? shownColor : c.Color;
            var el = new VisualElement();
            el.AddToClassList("mg-uno-card");
            if (big) el.AddToClassList("big");
            el.style.backgroundColor = CardColors[col];
            Color ink = col == 3 ? MinigameVisuals.Ink : Color.white;

            string face = CardFace(c);
            if (face != null)
            {
                var f = new Label(face);
                f.AddToClassList("mg-uno-face");
                f.style.color = ink;
                f.pickingMode = PickingMode.Ignore;
                el.Add(f);
                var corner = new Label(face);
                corner.AddToClassList("mg-uno-corner");
                corner.style.color = ink;
                corner.pickingMode = PickingMode.Ignore;
                el.Add(corner);
            }
            else
            {
                Color bg = CardColors[col];
                int value = c.Value;
                var glyph = MinigameVisuals.CreateCanvas("mg-uno-glyph", (p, r) =>
                {
                    var mid = new Vector2(r.width * 0.5f, r.height * 0.5f);
                    float rad = Mathf.Min(r.width, r.height) * 0.5f;
                    if (value == 11)
                    {
                        // ข้ามตา: วงแหวนขีดทับ
                        MinigameVisuals.FillCircle(p, mid, rad, ink);
                        MinigameVisuals.FillCircle(p, mid, rad * 0.66f, bg);
                        float d = rad * 0.5f;
                        MinigameVisuals.FillPill(p, mid + new Vector2(-d, d), mid + new Vector2(d, -d), rad * 0.34f, ink);
                    }
                    else
                    {
                        // เปลี่ยนสี: วงกลมแบ่ง 4 สี
                        MinigameVisuals.FillCircle(p, mid, rad, Color.white);
                        for (int q = 0; q < 4; q++)
                        {
                            p.fillColor = CardColors[q];
                            p.BeginPath();
                            p.MoveTo(mid);
                            p.Arc(mid, rad * 0.84f, Angle.Degrees(-90f + q * 90f), Angle.Degrees(q * 90f));
                            p.ClosePath();
                            p.Fill();
                        }
                    }
                });
                el.Add(glyph);
            }
            return el;
        }

        void RefreshUi()
        {
            if (_disposed) return;
            _host.SetScore(_pHand.Count, _nHand.Count, Loc.Get("game.mg.uno.cards_label"));
            string turn = _waitingWild
                ? Loc.Get("game.mg.uno.pick_color")
                : _playerTurn
                    ? Loc.Get("game.mg.uno.your_turn")
                    : Loc.Format("game.mg.uno.npc_turn", GameText.Nick(_host.Npc));
            _turnLabel.text = string.IsNullOrEmpty(_lastAction) ? turn : _lastAction + "\n" + turn;

            _wildRow.style.display = _waitingWild ? DisplayStyle.Flex : DisplayStyle.None;
            _drawBtn.SetEnabled(_playerTurn && !_waitingWild && !_paused);
            _unoBtn.SetEnabled(_playerTurn && !_waitingWild && !_paused && _pHand.Count == 2 && !_unoCalled);

            // หลังไพ่ NPC ตามจำนวนจริง (เกิน 10 ใบวาดแค่ 10 ตัวเลขจริงอยู่ที่สกอร์)
            _npcHandRow.Clear();
            int backs = Math.Min(_nHand.Count, 10);
            for (int i = 0; i < backs; i++)
            {
                var b = CardBack();
                if (i == 0) b.AddToClassList("first");
                _npcHandRow.Add(b);
            }

            _topSlot.Clear();
            var top = BuildCard(_topCard, true, _activeColor);
            _topSlot.Add(top);
            if (_popTop)
            {
                _popTop = false;
                top.style.scale = new Scale(new Vector3(1.2f, 1.2f, 1f));
                top.schedule.Execute(() => top.style.scale = StyleKeyword.Null).ExecuteLater(40);
            }

            _handWrap.Clear();
            for (int i = 0; i < _pHand.Count; i++)
            {
                int idx = i;
                var card = _pHand[i];
                bool playable = _playerTurn && !_waitingWild && !_paused && CanPlay(card);
                var el = BuildCard(card, false, -1);
                if (playable)
                {
                    el.AddToClassList("playable");
                    Ui.Tap(el, () => OnPlayerPlayCard(idx));
                }
                else
                {
                    var shade = new VisualElement();
                    shade.AddToClassList("mg-uno-shade");
                    shade.pickingMode = PickingMode.Ignore;
                    el.Add(shade);
                }
                _handWrap.Add(el);
            }
            LayoutHand();
        }

        /// <summary>
        /// เรียงไพ่บนมือเป็นพัด: ไพ่น้อยวางห่างกันตรงกลาง ไพ่เยอะซ้อนกันแต่เหลือที่แตะอย่างน้อย 40px
        /// ซ้อนแล้วยังไม่พอค่อยขึ้นแถวใหม่ ไพ่ที่ลงได้ยกสูงขึ้น 12px
        /// </summary>
        void LayoutHand()
        {
            int n = _handWrap.childCount;
            float w = _handWrap.contentRect.width;
            if (n == 0 || float.IsNaN(w) || w < HandCardW) return;
            int perRow = Math.Max(1, (int)((w - HandCardW) / MinCardStep) + 1);
            int rows = (n + perRow - 1) / perRow;
            _handWrap.style.height = rows * HandRowH + 4f;
            for (int i = 0; i < n; i++)
            {
                int row = i / perRow;
                int inRow = Math.Min(perRow, n - row * perRow);
                int col = i - row * perRow;
                float step = inRow > 1 ? Math.Min(HandCardW + 6f, (w - HandCardW) / (inRow - 1)) : 0f;
                float rowW = HandCardW + step * (inRow - 1);
                var el = _handWrap[i];
                el.style.left = (w - rowW) * 0.5f + col * step;
                el.style.top = row * HandRowH + (el.ClassListContains("playable") ? 0f : 12f);
            }
        }

        void OnCallUno()
        {
            if (!_playerTurn || _pHand.Count != 2 || _disposed) return;
            _unoCalled = true;
            _host.Say(Loc.Get("game.mg.uno.npc_react_uno"), NpcMoodFx.Shocked);
            RefreshUi();
        }

        void OnPlayerPlayCard(int idx)
        {
            if (!_playerTurn || _waitingWild || _paused || _disposed) return;
            if (idx < 0 || idx >= _pHand.Count) return;
            var card = _pHand[idx];
            if (!CanPlay(card)) return;

            bool forgotUno = _pHand.Count == 2 && !_unoCalled;
            _lastAction = "";
            _pHand.RemoveAt(idx);
            _topCard = card;
            _discard.Add(card);
            _turnsPlayed++;
            if (_pHand.Count != 1) _unoCalled = false;

            if (forgotUno && _host.Profile.DomainSkill >= 45 && _host.Rng.NextDouble() < 0.65)
            {
                // NPC จับได้ว่าลืมพูด UNO!
                _pHand.Add(DrawOne());
                _host.Say(Loc.Get("game.mg.uno.caught_uno"), NpcMoodFx.Smug);
            }

            if (_pHand.Count == 0)
            {
                FinishGame(true);
                return;
            }

            if (card.Color == 4)
            {
                _waitingWild = true;
                RefreshUi();
                return;
            }

            _activeColor = card.Color;
            ApplyPlayerCardEffects(card);
        }

        void OnPickWildColor(int col)
        {
            if (!_waitingWild || _disposed) return;
            _waitingWild = false;
            _activeColor = col;
            _playerTurn = false;
            RefreshUi();
            ScheduleNpcTurn();
        }

        void ApplyPlayerCardEffects(Card card)
        {
            string nick = GameText.Nick(_host.Npc);
            if (card.Value == 10 || card.Value == 11) _harsh++;
            if (card.Value == 10) // +2
            {
                _nHand.Add(DrawOne());
                _nHand.Add(DrawOne());
                bool tilted = _host.Profile.TiltSensitivity >= 0.45f;
                _host.Say(Loc.Get(tilted ? "game.mg.uno.npc_p2_tilt" : "game.mg.uno.npc_p2_ok"),
                    tilted ? NpcMoodFx.Tilted : NpcMoodFx.Shocked);
                // ผู้เล่นได้เล่นต่อเลย (กติกา 2 คน) บอกให้ชัดว่ายังเป็นตาเรา
                _lastAction = Loc.Format("game.mg.uno.you_p2", nick);
                RefreshUi();
                return;
            }
            if (card.Value == 11) // Skip
            {
                _host.Say(Loc.Get("game.mg.uno.npc_skipped"), NpcMoodFx.Shocked);
                _lastAction = Loc.Format("game.mg.uno.you_skip", nick);
                RefreshUi();
                return;
            }

            _playerTurn = false;
            RefreshUi();
            CheckMidGameDilemmaThen(ScheduleNpcTurn);
        }

        void OnPlayerDraw()
        {
            if (!_playerTurn || _waitingWild || _paused || _disposed) return;
            var drawn = DrawOne();
            _pHand.Add(drawn);
            _lastAction = "";
            _unoCalled = false;
            _playerTurn = false;
            _turnsPlayed++;
            RefreshUi();
            ScheduleNpcTurn();
        }

        void ScheduleNpcTurn()
        {
            _root.schedule.Execute(RunNpcTurn).ExecuteLater(NpcTurnDelayMs);
        }

        void RunNpcTurn()
        {
            if (_disposed || _paused) return;
            if (_turnsPlayed >= MaxTurns)
            {
                FinishByCount();
                return;
            }
            string nick = GameText.Nick(_host.Npc);
            var prof = _host.Profile;

            int bestIdx = ChooseNpcCardIndex(prof);
            if (bestIdx < 0)
            {
                // NPC จั่วไพ่ 1 ใบ
                _nHand.Add(DrawOne());
                _host.Say(Loc.Get("game.mg.uno.npc_draw"), NpcMoodFx.Flustered);
                _lastAction = Loc.Format("game.mg.uno.npc_drew", nick);
                _playerTurn = true;
                RefreshUi();
                return;
            }

            var card = _nHand[bestIdx];
            _nHand.RemoveAt(bestIdx);
            _topCard = card;
            _discard.Add(card);
            _turnsPlayed++;
            _popTop = true;

            if (card.Color == 4)
            {
                _activeColor = BestColorInHand(_nHand);
                _host.Say(Loc.Get("game.mg.uno.npc_wild"), NpcMoodFx.Smug);
                _lastAction = Loc.Format("game.mg.uno.npc_played_wild", nick, ColorName(_activeColor));
            }
            else
            {
                _activeColor = card.Color;
                string key = card.Value == 10 ? "game.mg.uno.npc_played_p2" : card.Value == 11 ? "game.mg.uno.npc_played_skip" : "game.mg.uno.npc_played";
                _lastAction = Loc.Format(key, nick, CardName(card));
            }

            if (_nHand.Count == 0)
            {
                FinishGame(false);
                return;
            }
            if (_nHand.Count == 1)
            {
                _host.Say(Loc.Get("game.mg.uno.npc_shout"), NpcMoodFx.Cheering);
            }

            if (card.Value == 10) // NPC ลง +2!
            {
                _pHand.Add(DrawOne());
                _pHand.Add(DrawOne());
                _unoCalled = false;
                bool gentle = prof.Playstyle == NpcPlaystyle.Gentle || prof.IsRomanticOrWarm;
                _host.Say(Loc.Get(gentle ? "game.mg.uno.npc_p2_sorry" : "game.mg.uno.npc_p2_laugh"),
                    gentle ? NpcMoodFx.Flustered : NpcMoodFx.Smug);
                RefreshUi();
                ScheduleNpcTurn(); // ได้เล่นต่อ
                return;
            }
            if (card.Value == 11) // Skip
            {
                _host.Say(Loc.Get("game.mg.uno.npc_skip_you"), NpcMoodFx.Smug);
                RefreshUi();
                ScheduleNpcTurn();
                return;
            }

            _playerTurn = true;
            RefreshUi();
        }

        int ChooseNpcCardIndex(NpcMinigameProfile prof)
        {
            var playable = new List<int>();
            for (int i = 0; i < _nHand.Count; i++)
                if (CanPlay(_nHand[i])) playable.Add(i);
            if (playable.Count == 0) return -1;

            // ให้คะแนนการ์ดแต่ละใบตามบุคลิกและ Tactics
            int best = playable[0];
            int bestScore = -999;
            int domColor = BestColorInHand(_nHand);
            bool playerDanger = _pHand.Count <= 2;

            foreach (int i in playable)
            {
                var c = _nHand[i];
                int sc = 10;
                if (c.Value == 10) // +2
                {
                    if (playerDanger) sc += 30;
                    else if (prof.Playstyle == NpcPlaystyle.Bluffer || prof.Playstyle == NpcPlaystyle.Competitive) sc -= 5; // กักไว้ดัก!
                    else if (prof.Playstyle == NpcPlaystyle.Gentle) sc -= 12; // ไม่ค่อยอยากแกล้ง
                    else sc += 8;
                }
                else if (c.Value == 11) // Skip
                {
                    sc += playerDanger ? 22 : 12;
                }
                else if (c.Color == 4) // Wild เก็บไว้ยามจำเป็นถ้าฉลาด
                {
                    sc -= prof.Tactics >= 55 ? 8 : 0;
                }
                else
                {
                    if (c.Color == domColor && prof.Tactics >= 50) sc += 10;
                }
                // สุ่มเพิ่มตามความ Chaotic หรือทักษะต่ำ
                int noise = prof.Playstyle == NpcPlaystyle.Chaotic ? 24 : Math.Max(4, (100 - prof.DomainSkill) / 4);
                sc += _host.Rng.Next(noise);
                if (sc > bestScore) { bestScore = sc; best = i; }
            }
            return best;
        }

        int BestColorInHand(List<Card> hand)
        {
            int[] cnt = new int[4];
            for (int i = 0; i < hand.Count; i++)
                if (hand[i].Color >= 0 && hand[i].Color < 4) cnt[hand[i].Color]++;
            int best = 0;
            for (int c = 1; c < 4; c++) if (cnt[c] > cnt[best]) best = c;
            return best;
        }

        void CheckMidGameDilemmaThen(Action next)
        {
            if (!_dilemmaShown && _turnsPlayed >= 4 && _pHand.Count > 1 && _nHand.Count > 1)
            {
                _dilemmaShown = true;
                _paused = true;
                RefreshUi();
                var dil = MinigameNpcBrain.BuildMidGameDilemma(_host.Profile, MinigameKind.MiniUno, GameText.Nick(_host.Npc));
                _host.ShowDilemma(dil, idx =>
                {
                    if (_disposed) return;
                    _extraClose += dil.CloseDelta[idx];
                    _extraTrust += dil.TrustDelta[idx];
                    _extraRespect += dil.RespectDelta[idx];
                    _extraHappy += dil.HappyDelta[idx];
                    _paused = false;
                    RefreshUi();
                    next();
                });
                return;
            }
            next();
        }

        void FinishByCount()
        {
            if (_pHand.Count == _nHand.Count)
            {
                _host.Complete(new MinigameResult
                {
                    Kind = MinigameKind.MiniUno,
                    PlayerHarsh = _harsh,
                    Outcome = MinigameOutcome.Draw,
                    PlayerScore = _pHand.Count,
                    NpcScore = _nHand.Count,
                    RollBonus = 14,
                    ExtraClose = _extraClose + 2,
                    ExtraTrust = _extraTrust + 1,
                    ExtraRespect = _extraRespect + 1,
                    ExtraHappy = _extraHappy + 2,
                    HighlightText = Loc.Format("game.mg.act.hi_draw", GameText.Nick(_host.Npc),
                        Loc.Get("game.soc.act." + _host.Activity.Id), _pHand.Count, _nHand.Count),
                });
                return;
            }
            FinishGame(_pHand.Count < _nHand.Count);
        }

        void FinishGame(bool playerWin)
        {
            string nick = GameText.Nick(_host.Npc);
            _host.Complete(new MinigameResult
            {
                Kind = MinigameKind.MiniUno,
                PlayerHarsh = _harsh,
                Outcome = playerWin ? MinigameOutcome.Win : MinigameOutcome.Loss,
                PlayerScore = playerWin ? 1 : 0,
                NpcScore = playerWin ? 0 : 1,
                RollBonus = playerWin ? 24 : 8,
                ExtraClose = _extraClose + 2,
                ExtraTrust = _extraTrust + 1,
                ExtraRespect = _extraRespect + (playerWin ? 2 : 0),
                ExtraHappy = _extraHappy + (playerWin ? 3 : 1),
                HighlightText = Loc.Format(playerWin ? "game.mg.uno.hi_win" : "game.mg.uno.hi_lose", nick),
            });
        }
    }
}
