using System;
using System.Collections.Generic;
using System.Threading;

// American checkers (English draughts) rules and Mel-Low's AI.
// Pure C# with no Unity calls, so the AI can run on a worker thread.
//
// Board: sbyte[64], index = row * 8 + col, row 0 at the top.
// You play from the bottom (moving up), Mel-Low from the top.
//    1 your man     2 your king
//   -1 Mel's man   -2 Mel's king    0 empty
public static class CheckersRules
{
    public const int You = 1;
    public const int Mel = -1;

    public sealed class Move
    {
        public readonly int[] Path;      // squares visited, starting square first
        public readonly int[] Captured;  // squares of jumped pieces, in order
        public Move(int[] path, int[] captured) { Path = path; Captured = captured; }
        public int  From   => Path[0];
        public int  To     => Path[Path.Length - 1];
        public bool IsJump => Captured.Length > 0;
    }

    public static int  Side(sbyte p)   => p > 0 ? You : p < 0 ? Mel : 0;
    public static bool IsKing(sbyte p) => p == 2 || p == -2;
    public static bool IsDark(int sq)  => ((sq / 8 + sq % 8) & 1) == 1;

    public static sbyte[] NewBoard()
    {
        var b = new sbyte[64];
        for (int sq = 0; sq < 64; sq++)
        {
            if (!IsDark(sq)) continue;
            int r = sq / 8;
            if (r <= 2) b[sq] = -1;
            if (r >= 5) b[sq] =  1;
        }
        return b;
    }

    public static int Count(sbyte[] b, int side)
    {
        int n = 0;
        foreach (var p in b) if (Side(p) == side) n++;
        return n;
    }

    // ── Move generation ───────────────────────────────────────────────────────

    static readonly int[] Dr = { -1, -1, 1, 1 };
    static readonly int[] Dc = { -1, 1, -1, 1 };

    static bool CanGo(sbyte piece, int dir)
    {
        if (IsKing(piece)) return true;
        return piece > 0 ? Dr[dir] < 0 : Dr[dir] > 0;   // men only move forward
    }

    // Jumps are mandatory: if any exist, only jumps are returned.
    public static List<Move> LegalMoves(sbyte[] b, int side)
    {
        var jumps = new List<Move>();
        for (int sq = 0; sq < 64; sq++)
            if (Side(b[sq]) == side) AddJumps(b, sq, jumps);
        if (jumps.Count > 0) return jumps;

        var steps = new List<Move>();
        for (int sq = 0; sq < 64; sq++)
        {
            sbyte p = b[sq];
            if (Side(p) != side) continue;
            int r = sq / 8, c = sq % 8;
            for (int d = 0; d < 4; d++)
            {
                if (!CanGo(p, d)) continue;
                int nr = r + Dr[d], nc = c + Dc[d];
                if (nr < 0 || nr > 7 || nc < 0 || nc > 7) continue;
                int to = nr * 8 + nc;
                if (b[to] == 0) steps.Add(new Move(new[] { sq, to }, Array.Empty<int>()));
            }
        }
        return steps;
    }

    static void AddJumps(sbyte[] b, int from, List<Move> output)
    {
        sbyte piece = b[from];
        b[from] = 0;   // the moving piece's square counts as empty while it travels
        var path = new List<int> { from };
        var caps = new List<int>();
        Jump(b, from, piece, path, caps, output);
        b[from] = piece;
    }

    static void Jump(sbyte[] b, int at, sbyte piece, List<int> path, List<int> caps, List<Move> output)
    {
        bool extended = false;
        int r = at / 8, c = at % 8;
        for (int d = 0; d < 4; d++)
        {
            if (!CanGo(piece, d)) continue;
            int lr = r + 2 * Dr[d], lc = c + 2 * Dc[d];
            if (lr < 0 || lr > 7 || lc < 0 || lc > 7) continue;
            int mid  = (r + Dr[d]) * 8 + (c + Dc[d]);
            int land = lr * 8 + lc;
            if (Side(b[mid]) != -Side(piece) || caps.Contains(mid) || b[land] != 0) continue;

            extended = true;
            path.Add(land);
            caps.Add(mid);
            // A man that reaches the far row is crowned and the move ends there.
            bool crowns = !IsKing(piece) && lr == (piece > 0 ? 0 : 7);
            if (crowns) output.Add(new Move(path.ToArray(), caps.ToArray()));
            else        Jump(b, land, piece, path, caps, output);
            path.RemoveAt(path.Count - 1);
            caps.RemoveAt(caps.Count - 1);
        }
        if (!extended && caps.Count > 0) output.Add(new Move(path.ToArray(), caps.ToArray()));
    }

    // Applies a move in place. Returns true if the piece was crowned.
    public static bool Apply(sbyte[] b, Move m)
    {
        sbyte piece = b[m.From];
        b[m.From] = 0;
        foreach (int cap in m.Captured) b[cap] = 0;
        int row = m.To / 8;
        bool crowned = !IsKing(piece) && row == (piece > 0 ? 0 : 7);
        if (crowned) piece = (sbyte)(piece * 2);
        b[m.To] = piece;
        return crowned;
    }

    // ── AI ────────────────────────────────────────────────────────────────────

    public enum Level { Easy, Normal, Hard }

    // Picks Mel-Low's move. Iterative deepening with a node budget keeps it quick
    // even in wide king endgames; the best move from the last finished depth wins.
    public static Move ChooseMove(sbyte[] board, int side, Level level, int seed)
    {
        var rng   = new Random(seed);
        var moves = LegalMoves(board, side);
        if (moves.Count == 0) return null;
        if (moves.Count == 1) return moves[0];

        // Shuffle so equal moves vary from game to game.
        for (int i = moves.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            var t = moves[i]; moves[i] = moves[j]; moves[j] = t;
        }

        // How far ahead Mel-Low looks, how often it plays a random move,
        // and how often it "slips" and plays its second-best move instead.
        int    maxDepth = level == Level.Easy ? 2    : level == Level.Normal ? 3    : 8;
        double random   = level == Level.Easy ? 0.35 : 0;
        double slip     = level == Level.Easy ? 0.3  : level == Level.Normal ? 0.2 : 0;
        if (rng.NextDouble() < random) return moves[0];

        // Slipping needs a real score for every move, so those levels skip root pruning.
        bool exactRoot = slip > 0;
        var  search    = new Search { Budget = level == Level.Hard ? 250000 : 60000 };
        Move best      = moves[0];
        var  scored    = new List<KeyValuePair<Move, int>>();
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            Move bestHere = null;
            int  alpha    = -Inf;
            var  here     = new List<KeyValuePair<Move, int>>();
            try
            {
                foreach (var m in moves)
                {
                    var nb = (sbyte[])board.Clone();
                    Apply(nb, m);
                    int score = -search.Negamax(nb, -side, depth - 1, -Inf, exactRoot ? Inf : -alpha);
                    here.Add(new KeyValuePair<Move, int>(m, score));
                    if (bestHere == null || score > alpha) { alpha = score; bestHere = m; }
                }
            }
            catch (OperationCanceledException) { break; }   // out of budget: keep the last full depth

            best   = bestHere;
            scored = here;
            // Search the previous best first next time; it makes pruning much better.
            moves.Remove(best);
            moves.Insert(0, best);
            if (alpha > Win / 2) break;   // found a forced win
        }

        // A human-ish mistake: the runner-up, as long as it isn't a disaster.
        if (slip > 0 && scored.Count >= 2 && rng.NextDouble() < slip)
        {
            scored.Sort((a, b) => b.Value.CompareTo(a.Value));
            int top = scored[0].Value, second = scored[1].Value;
            if (top < Win / 2 && second > -Win / 2 && top - second <= 120) return scored[1].Key;
        }
        return best;
    }

    const int Inf = 1_000_000;
    const int Win = 100_000;

    sealed class Search
    {
        public int Budget;
        int _nodes;

        public int Negamax(sbyte[] b, int side, int depth, int alpha, int beta)
        {
            if (++_nodes > Budget) throw new OperationCanceledException();

            var moves = LegalMoves(b, side);
            if (moves.Count == 0) return -(Win + depth);   // no moves = loss; sooner is worse

            // Keep going through forced jumps so it doesn't stop mid-exchange.
            if (depth <= 0 && (!moves[0].IsJump || depth < -6)) return Evaluate(b, side);

            int best = -Inf;
            foreach (var m in moves)
            {
                var nb = (sbyte[])b.Clone();
                Apply(nb, m);
                int score = -Negamax(nb, -side, depth - 1, -beta, -alpha);
                if (score > best)  best  = score;
                if (score > alpha) alpha = score;
                if (alpha >= beta) break;
            }
            return best;
        }
    }

    // Score from `side`'s point of view.
    static int Evaluate(sbyte[] b, int side)
    {
        int score = 0, mine = 0, theirs = 0;
        for (int sq = 0; sq < 64; sq++)
        {
            sbyte p = b[sq];
            if (p == 0) continue;
            int r = sq / 8, c = sq % 8;
            int v;
            if (IsKing(p))
            {
                v = 170;
                if (r >= 2 && r <= 5 && c >= 2 && c <= 5) v += 6;   // kings like the middle
            }
            else
            {
                int advanced = p > 0 ? 7 - r : r;
                v = 100 + advanced * 4;
                if (advanced == 0) v += 8;                           // back row guards against kings
                if (c >= 2 && c <= 5) v += 3;
                if (c == 0 || c == 7) v -= 2;
            }
            if (Side(p) == side) { score += v; mine++; }
            else                 { score -= v; theirs++; }
        }
        // When ahead, trading down is good.
        if (score > 0 && mine + theirs > 0) score += (24 - (mine + theirs)) * 2;
        return score;
    }
}
