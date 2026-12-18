using System;
using System.Collections.Generic;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// มินิเกม 10: หมากฮอสจิ๋ว กระดาน 4x4 (checkers)
    /// ฝั่งละ 4 ตัว (แถว 0 = NPC, แถว 3 = ผู้เล่น) เดินทแยง, กินข้าม, เข้าฮอส (👑)
    /// AI ใช้ Minimax ปรับความลึก 1-4 ขั้นตามค่า Tactics ของ NPC + จังหวะขอ "ลื่นมือ เดินใหม่ได้ปะ!"
    /// </summary>
    public sealed class MiniCheckersMinigame : IMinigameView
    {
        // ค่าบนกระดาน: 0 = ว่าง, 1 = หมากผู้เล่น, 2 = ฮอสผู้เล่น, -1 = หมาก NPC, -2 = ฮอส NPC
        const int Size = 4;
        const int MaxMoves = 36;

        struct Move
        {
            public int Fr, Fc, Tr, Tc;
            public bool IsCapture;
            public int CapR, CapC;
        }

        readonly MinigameHost _host;
        readonly VisualElement _root;
        readonly VisualElement _boardEl;
        readonly Label _statusLabel;

        readonly int[,] _board = new int[Size, Size];
        // กระดานก่อน NPC เดินตาล่าสุด + ตาที่เดิน เก็บไว้เผื่อ NPC ขอ "ลื่นมือ เดินใหม่!" (คืนตาของ NPC ไม่ใช่ของผู้เล่น)
        int[,] _prevBoardSnapshot;
        Move _lastNpcMove;
        bool _showNpcMove; // ไฮไลต์ตาที่ NPC เพิ่งเดิน (ช่องต้นทาง ปลายทาง และหมากเราที่โดนกิน) จนกว่าผู้เล่นจะเดิน
        bool _hasRedoExclude;
        Move _redoExclude;
        int _selR = -1, _selC = -1;
        readonly List<Move> _legalMoves = new List<Move>();
        bool _playerTurn = true;
        bool _paused;
        bool _dilemmaShown;
        bool _disposed;
        int _moveCount;
        int _extraClose, _extraTrust, _extraRespect, _extraHappy;

        public VisualElement Root => _root;

        public MiniCheckersMinigame(MinigameHost host)
        {
            _host = host;
            _root = new VisualElement();
            _root.AddToClassList("mg-game-body");

            _boardEl = MinigameVisuals.CreateCanvas("mg-stage-checkers", DrawBoard);
            _boardEl.pickingMode = PickingMode.Position;
            _boardEl.RegisterCallback<PointerDownEvent>(OnBoardTap);
            _root.Add(_boardEl);

            _statusLabel = new Label();
            _statusLabel.AddToClassList("mg-substatus");
            _root.Add(_statusLabel);
        }

        public void Start()
        {
            Array.Clear(_board, 0, _board.Length);
            for (int c = 0; c < Size; c++)
            {
                _board[0, c] = -1; // NPC 4 ตัวแถวบน
                _board[3, c] = 1;  // ผู้เล่น 4 ตัวแถวล่าง
            }
            _host.Say(MinigameNpcBrain.Line(_host.Profile, "intro", GameText.Nick(_host.Npc)), NpcMoodFx.Happy);
            BeginPlayerTurn();
        }

        public void Dispose()
        {
            _disposed = true;
        }

        void BeginPlayerTurn()
        {
            if (_disposed) return;
            _playerTurn = true;
            _selR = -1; _selC = -1;
            _legalMoves.Clear();
            GenerateMoves(_board, 1, _legalMoves);

            UpdateHeader();
            if (_legalMoves.Count == 0 || CountPieces(_board, 1) == 0)
            {
                FinishGame(false);
                return;
            }
            if (_moveCount >= MaxMoves)
            {
                FinishByCount();
                return;
            }
            bool mustCap = _legalMoves[0].IsCapture;
            _statusLabel.text = Loc.Get(mustCap ? "game.mg.chk.must_capture" : "game.mg.chk.your_turn");
            _boardEl.MarkDirtyRepaint();
        }

        void OnBoardTap(PointerDownEvent e)
        {
            if (!_playerTurn || _paused || _disposed) return;
            var r = _boardEl.contentRect;
            float boardPx = Mathf.Min(r.width, r.height) - 16f;
            float ox = (r.width - boardPx) * 0.5f;
            float oy = (r.height - boardPx) * 0.5f;
            float cell = boardPx / Size;

            int col = Mathf.FloorToInt((e.localPosition.x - ox) / cell);
            int row = Mathf.FloorToInt((e.localPosition.y - oy) / cell);
            if (row < 0 || row >= Size || col < 0 || col >= Size) return;

            // ถ้าแตะช่องปลายทางของตัวที่เลือกอยู่ -> เดินทันที
            if (_selR >= 0)
            {
                for (int i = 0; i < _legalMoves.Count; i++)
                {
                    var m = _legalMoves[i];
                    if (m.Fr == _selR && m.Fc == _selC && m.Tr == row && m.Tc == col)
                    {
                        ExecutePlayerMove(m);
                        return;
                    }
                }
            }

            // แตะเลือกหมากฝั่งผู้เล่นที่มีตาเดินถูกต้อง
            if (_board[row, col] > 0)
            {
                bool hasMove = false;
                for (int i = 0; i < _legalMoves.Count; i++)
                    if (_legalMoves[i].Fr == row && _legalMoves[i].Fc == col) { hasMove = true; break; }

                if (hasMove)
                {
                    _selR = row;
                    _selC = col;
                    _boardEl.MarkDirtyRepaint();
                }
            }
        }

        void ExecutePlayerMove(Move m)
        {
            _showNpcMove = false;
            bool crowned = ApplyMove(_board, m);
            _moveCount++;
            _selR = -1; _selC = -1;
            _playerTurn = false;
            UpdateHeader();
            _boardEl.MarkDirtyRepaint();

            if (crowned)
                _host.Say(Loc.Get("game.mg.chk.player_king"), NpcMoodFx.Shocked);
            else if (m.IsCapture)
                _host.Say(MinigameNpcBrain.Line(_host.Profile, "behind", GameText.Nick(_host.Npc)), NpcMoodFx.Shocked);

            if (CountPieces(_board, -1) == 0)
            {
                FinishGame(true);
                return;
            }

            // จังหวะวัดใจ: เมื่อผู้เล่นกินหมาก NPC ได้ 1-2 ตัว
            if (!_dilemmaShown && m.IsCapture && CountPieces(_board, -1) <= 3 && CountPieces(_board, -1) >= 1)
            {
                _dilemmaShown = true;
                _paused = true;
                var dil = MinigameNpcBrain.BuildMidGameDilemma(_host.Profile, MinigameKind.MiniCheckers, GameText.Nick(_host.Npc));
                _host.ShowDilemma(dil, idx =>
                {
                    if (_disposed) return;
                    _extraClose += dil.CloseDelta[idx];
                    _extraTrust += dil.TrustDelta[idx];
                    _extraRespect += dil.RespectDelta[idx];
                    _extraHappy += dil.HappyDelta[idx];
                    _paused = false;
                    // ยอมให้ NPC เดินใหม่: ย้อนกระดานไปก่อนตาที่ NPC ลื่นมือ (ยกเลิกตาที่ผู้เล่นเพิ่งกินด้วย)
                    // แล้วให้ NPC เลือกตาใหม่ที่ไม่ใช่ตาเดิม จากนั้นค่อยกลับมาเป็นตาผู้เล่นตามปกติ
                    if (dil.Tag == "undo" && idx == 0 && _prevBoardSnapshot != null)
                    {
                        Array.Copy(_prevBoardSnapshot, _board, _board.Length);
                        _prevBoardSnapshot = null;
                        _moveCount = Math.Max(0, _moveCount - 2);
                        _hasRedoExclude = true;
                        _redoExclude = _lastNpcMove;
                        _selR = -1; _selC = -1;
                        _legalMoves.Clear();
                        UpdateHeader();
                        _boardEl.MarkDirtyRepaint();
                    }
                    ScheduleNpcMove();
                });
                return;
            }

            ScheduleNpcMove();
        }

        void ScheduleNpcMove()
        {
            _statusLabel.text = Loc.Format("game.mg.chk.npc_think", GameText.Nick(_host.Npc));
            _boardEl.schedule.Execute(RunNpcMove).ExecuteLater(1000);
        }

        void RunNpcMove()
        {
            if (_disposed || _paused) return;
            var moves = new List<Move>();
            GenerateMoves(_board, -1, moves);
            if (moves.Count == 0)
            {
                FinishGame(true);
                return;
            }

            // ตาเดินใหม่หลังขอแก้ตัว: ห้ามเดินตาที่ลื่นมือซ้ำ ถ้ายังมีตาอื่นให้เลือก
            if (_hasRedoExclude)
            {
                _hasRedoExclude = false;
                if (moves.Count > 1)
                    moves.RemoveAll(mv => mv.Fr == _redoExclude.Fr && mv.Fc == _redoExclude.Fc && mv.Tr == _redoExclude.Tr && mv.Tc == _redoExclude.Tc);
            }

            var chosen = PickAiMove(moves);
            _prevBoardSnapshot = (int[,])_board.Clone();
            _lastNpcMove = chosen;
            bool crowned = ApplyMove(_board, chosen);
            _showNpcMove = true;
            _moveCount++;
            UpdateHeader();
            _boardEl.MarkDirtyRepaint();

            if (crowned)
                _host.Say(Loc.Get("game.mg.chk.npc_king"), NpcMoodFx.Smug);
            else if (chosen.IsCapture)
                _host.Say(MinigameNpcBrain.Line(_host.Profile, "lead", GameText.Nick(_host.Npc)), NpcMoodFx.Smug);

            if (CountPieces(_board, 1) == 0)
            {
                FinishGame(false);
                return;
            }
            BeginPlayerTurn();
        }

        Move PickAiMove(List<Move> moves)
        {
            var prof = _host.Profile;
            // ปรับความลึก Minimax ตาม Tactics ของ NPC:
            // < 40 -> คิด 1 ขั้น, 40-64 -> ลึก 2, 65-79 -> ลึก 3, 80+ -> ลึก 4
            int depth = prof.Tactics >= 80 ? 4 : prof.Tactics >= 65 ? 3 : prof.Tactics >= 40 ? 2 : 1;
            if (prof.Playstyle == NpcPlaystyle.Strategist) depth = Math.Min(4, depth + 1);
            if (prof.Playstyle == NpcPlaystyle.Chaotic && _host.Rng.NextDouble() < 0.30)
                return moves[_host.Rng.Next(moves.Count)];

            int bestScore = int.MinValue;
            var bestMoves = new List<Move>();
            foreach (var m in moves)
            {
                var copy = (int[,])_board.Clone();
                ApplyMove(copy, m);
                int score = -Minimax(copy, depth - 1, 1, int.MinValue / 2, int.MaxValue / 2);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMoves.Clear();
                    bestMoves.Add(m);
                }
                else if (score == bestScore)
                {
                    bestMoves.Add(m);
                }
            }
            return bestMoves[_host.Rng.Next(bestMoves.Count)];
        }

        int Minimax(int[,] b, int depth, int side, int alpha, int beta)
        {
            var moves = new List<Move>();
            GenerateMoves(b, side, moves);
            if (moves.Count == 0) return -500 - depth * 10;
            if (depth <= 0) return Evaluate(b, side);

            int best = int.MinValue / 2;
            for (int i = 0; i < moves.Count; i++)
            {
                var next = (int[,])b.Clone();
                ApplyMove(next, moves[i]);
                int val = -Minimax(next, depth - 1, -side, -beta, -alpha);
                if (val > best) best = val;
                if (val > alpha) alpha = val;
                if (alpha >= beta) break;
            }
            return best;
        }

        static int Evaluate(int[,] b, int side)
        {
            int score = 0;
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    int v = b[r, c];
                    if (v == 0) continue;
                    int val = Math.Abs(v) == 2 ? 42 : 20;
                    // โบนัสเดินหน้าเข้าใกล้ฝั่งเข้าฮอส + คุมกลางกระดาน
                    int advance = v > 0 ? (3 - r) * 3 : r * 3;
                    int center = (c == 1 || c == 2) ? 2 : 0;
                    int total = val + advance + center;
                    score += (v > 0 ? total : -total);
                }
            }
            return side > 0 ? score : -score;
        }

        static void GenerateMoves(int[,] b, int side, List<Move> outMoves)
        {
            outMoves.Clear();
            var captures = new List<Move>();
            var normals = new List<Move>();
            int[] dirs = { -1, 1 };

            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    int v = b[r, c];
                    if (side > 0 ? v <= 0 : v >= 0) continue;
                    bool king = Math.Abs(v) == 2;
                    int fwd = side > 0 ? -1 : 1;

                    foreach (int dr in dirs)
                    {
                        if (!king && dr != fwd) continue;
                        foreach (int dc in dirs)
                        {
                            int nr = r + dr, nc = c + dc;
                            if (nr < 0 || nr >= Size || nc < 0 || nc >= Size) continue;
                            if (b[nr, nc] == 0)
                            {
                                normals.Add(new Move { Fr = r, Fc = c, Tr = nr, Tc = nc });
                            }
                            else if ((side > 0 && b[nr, nc] < 0) || (side < 0 && b[nr, nc] > 0))
                            {
                                int jr = nr + dr, jc = nc + dc;
                                if (jr >= 0 && jr < Size && jc >= 0 && jc < Size && b[jr, jc] == 0)
                                {
                                    captures.Add(new Move { Fr = r, Fc = c, Tr = jr, Tc = jc, IsCapture = true, CapR = nr, CapC = nc });
                                }
                            }
                        }
                    }
                }
            }

            // กฎบังคับกินถ้ามีจังหวะกินข้าม (ช่วยให้กระดาน 4x4 จบเร็วและมันส์)
            if (captures.Count > 0) outMoves.AddRange(captures);
            else outMoves.AddRange(normals);
        }

        static bool ApplyMove(int[,] b, Move m)
        {
            int v = b[m.Fr, m.Fc];
            b[m.Fr, m.Fc] = 0;
            if (m.IsCapture) b[m.CapR, m.CapC] = 0;
            bool crowned = false;
            if (v == 1 && m.Tr == 0) { v = 2; crowned = true; }
            else if (v == -1 && m.Tr == Size - 1) { v = -2; crowned = true; }
            b[m.Tr, m.Tc] = v;
            return crowned;
        }

        static int CountPieces(int[,] b, int side)
        {
            int n = 0;
            for (int r = 0; r < Size; r++)
                for (int c = 0; c < Size; c++)
                    if (side > 0 ? b[r, c] > 0 : b[r, c] < 0) n++;
            return n;
        }

        void UpdateHeader()
        {
            int pCnt = CountPieces(_board, 1);
            int nCnt = CountPieces(_board, -1);
            _host.SetScore(pCnt, nCnt, Loc.Format("game.mg.chk.pieces", pCnt, nCnt));
        }

        void FinishByCount()
        {
            int pCnt = CountPieces(_board, 1);
            int nCnt = CountPieces(_board, -1);
            if (pCnt == nCnt)
            {
                string nick = GameText.Nick(_host.Npc);
                _host.Complete(new MinigameResult
                {
                    Kind = MinigameKind.MiniCheckers,
                    Outcome = MinigameOutcome.Draw,
                    PlayerScore = pCnt,
                    NpcScore = nCnt,
                    RollBonus = 15,
                    ExtraClose = _extraClose + 2,
                    ExtraTrust = _extraTrust + 1,
                    ExtraRespect = _extraRespect + 2,
                    ExtraHappy = _extraHappy + 2,
                    HighlightText = Loc.Format("game.mg.chk.hi_draw", nick),
                });
                return;
            }
            FinishGame(pCnt > nCnt);
        }

        void FinishGame(bool playerWin)
        {
            string nick = GameText.Nick(_host.Npc);
            int pCnt = CountPieces(_board, 1);
            int nCnt = CountPieces(_board, -1);
            _host.Complete(new MinigameResult
            {
                Kind = MinigameKind.MiniCheckers,
                Outcome = playerWin ? MinigameOutcome.Win : MinigameOutcome.Loss,
                PlayerScore = pCnt,
                NpcScore = nCnt,
                RollBonus = playerWin ? 26 : 8,
                ExtraClose = _extraClose + 1,
                ExtraTrust = _extraTrust + 1,
                ExtraRespect = _extraRespect + (playerWin ? 3 : 1),
                ExtraHappy = _extraHappy + (playerWin ? 3 : 1),
                HighlightText = Loc.Format(playerWin ? "game.mg.chk.hi_win" : "game.mg.chk.hi_lose", nick),
            });
        }

        void DrawBoard(Painter2D p, Rect r)
        {
            float boardPx = Mathf.Min(r.width, r.height) - 16f;
            float ox = (r.width - boardPx) * 0.5f;
            float oy = (r.height - boardPx) * 0.5f;
            float cell = boardPx / Size;

            // กระดาน: ทุกช่องสีเดียวกัน เพราะเกม 4x4 นี้ใช้ทุกช่อง (ลายหมากรุกทำให้เข้าใจผิดว่าเดินได้แค่ช่องเข้ม)
            MinigameVisuals.FillRoundRect(p, ox - 8f, oy - 8f, boardPx + 16f, boardPx + 16f, 16f, MinigameVisuals.WoodBorder);

            for (int row = 0; row < Size; row++)
            {
                for (int col = 0; col < Size; col++)
                {
                    float x = ox + col * cell;
                    float y = oy + row * cell;
                    Color tileCol = MinigameVisuals.Cream;
                    if (_selR == row && _selC == col) tileCol = MinigameVisuals.Hex(0x99EDBF);
                    // ตาที่ NPC เพิ่งเดิน: ช่องต้นทางกับปลายทางเป็นเทาน้ำเงิน หมากเราที่โดนกินเป็นแดงจาง
                    else if (_showNpcMove && ((row == _lastNpcMove.Fr && col == _lastNpcMove.Fc) || (row == _lastNpcMove.Tr && col == _lastNpcMove.Tc)))
                        tileCol = MinigameVisuals.Hex(0xC3CBD8);
                    else if (_showNpcMove && _lastNpcMove.IsCapture && row == _lastNpcMove.CapR && col == _lastNpcMove.CapC)
                        tileCol = MinigameVisuals.Hex(0xB3261E, 0.25f);
                    MinigameVisuals.FillRoundRect(p, x + 2f, y + 2f, cell - 4f, cell - 4f, 8f, tileCol);

                    // ไฮไลต์ช่องที่เดินไปได้
                    if (_selR >= 0 && _playerTurn)
                    {
                        for (int i = 0; i < _legalMoves.Count; i++)
                        {
                            var m = _legalMoves[i];
                            if (m.Fr == _selR && m.Fc == _selC && m.Tr == row && m.Tc == col)
                            {
                                var center = new Vector2(x + cell * 0.5f, y + cell * 0.5f);
                                MinigameVisuals.FillCircle(p, center, cell * (m.IsCapture ? 0.24f : 0.16f),
                                    m.IsCapture ? MinigameVisuals.Down : MinigameVisuals.GreenDark);
                            }
                        }
                    }

                    // วาดตัวหมาก
                    int piece = _board[row, col];
                    if (piece != 0)
                    {
                        var center = new Vector2(x + cell * 0.5f, y + cell * 0.5f);
                        float rad = cell * 0.34f;
                        bool isPlayer = piece > 0;
                        bool isKing = Math.Abs(piece) == 2;

                        // เงาใต้หมาก
                        MinigameVisuals.FillCircle(p, center + new Vector2(0f, 3.5f), rad, new Color(0f, 0f, 0f, 0.20f));
                        MinigameVisuals.FillCircle(p, center, rad, isPlayer ? MinigameVisuals.PlayerBlueDark : MinigameVisuals.NpcCoralDark);
                        MinigameVisuals.FillCircle(p, center + new Vector2(0f, -2.5f), rad * 0.86f, isPlayer ? MinigameVisuals.PlayerBlue : MinigameVisuals.NpcCoral);

                        if (isKing)
                            MinigameVisuals.DrawCrown(p, center + new Vector2(0f, -2f), rad * 0.58f, MinigameVisuals.Gold);
                        else
                            MinigameVisuals.FillCircle(p, center + new Vector2(0f, -2.5f), rad * 0.36f, new Color(1f, 1f, 1f, 0.28f));
                    }
                }
            }
        }
    }
}
