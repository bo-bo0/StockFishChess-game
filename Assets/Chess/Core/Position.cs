using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StockFishChess.Chess
{
    public sealed class Position
    {
        public const string StartingFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
        private readonly sbyte[] board = new sbyte[64];
        private static readonly int[] KnightX = { 1, 2, 2, 1, -1, -2, -2, -1 };
        private static readonly int[] KnightY = { 2, 1, -1, -2, -2, -1, 1, 2 };
        private static readonly int[] RayX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] RayY = { 0, 0, 1, -1, 1, -1, 1, -1 };
        public int this[int square] => board[square];
        public Side Turn { get; private set; }
        public CastlingRights Castling { get; private set; }
        public int EnPassant { get; private set; } = -1;
        public int HalfmoveClock { get; private set; }
        public int FullmoveNumber { get; private set; } = 1;

        public Position Clone()
        {
            var copy = new Position { Turn = Turn, Castling = Castling, EnPassant = EnPassant, HalfmoveClock = HalfmoveClock, FullmoveNumber = FullmoveNumber };
            Array.Copy(board, copy.board, 64);
            return copy;
        }

        public static Position FromFen(string fen)
        {
            if (string.IsNullOrWhiteSpace(fen)) throw new FormatException("Enter a complete position in FEN format.");
            string[] fields = fen.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 6) throw new FormatException("FEN must contain six fields.");
            var position = new Position();
            string[] ranks = fields[0].Split('/');
            if (ranks.Length != 8) throw new FormatException("FEN must contain eight ranks.");
            int whiteKings = 0, blackKings = 0;
            for (int rank = 0; rank < 8; rank++)
            {
                int file = 0;
                foreach (char symbol in ranks[7 - rank])
                {
                    if (symbol >= '1' && symbol <= '8') { file += symbol - '0'; continue; }
                    int type = " pnbrqk".IndexOf(char.ToLowerInvariant(symbol));
                    if (type < 1 || file > 7) throw new FormatException("Invalid FEN piece placement.");
                    int piece = char.IsUpper(symbol) ? type : -type;
                    if (type == 1 && (rank == 0 || rank == 7)) throw new FormatException("A pawn cannot stand on its promotion rank.");
                    if (piece == 6) whiteKings++;
                    if (piece == -6) blackKings++;
                    position.board[rank * 8 + file++] = (sbyte)piece;
                }
                if (file != 8) throw new FormatException("Each FEN rank must contain eight squares.");
            }
            if (whiteKings != 1 || blackKings != 1) throw new FormatException("A position must contain one king of each color.");
            if (fields[1] != "w" && fields[1] != "b") throw new FormatException("Invalid active color.");
            position.Turn = fields[1] == "w" ? Side.White : Side.Black;
            if (fields[2] != "-")
                foreach (char right in fields[2])
                {
                    int index = "KQkq".IndexOf(right);
                    if (index < 0 || ((int)position.Castling & (1 << index)) != 0) throw new FormatException("Invalid castling rights.");
                    position.Castling |= (CastlingRights)(1 << index);
                }
            position.ValidateCastling(CastlingRights.WhiteKing, 4, 7, 1);
            position.ValidateCastling(CastlingRights.WhiteQueen, 4, 0, 1);
            position.ValidateCastling(CastlingRights.BlackKing, 60, 63, -1);
            position.ValidateCastling(CastlingRights.BlackQueen, 60, 56, -1);
            if (fields[3] != "-")
            {
                position.EnPassant = ChessMath.Square(fields[3]);
                int target = position.EnPassant, sign = position.Turn.Sign();
                if (target / 8 != (position.Turn == Side.White ? 5 : 2) || position[target] != 0
                    || position[target - sign * 8] != -sign || position[target + sign * 8] != 0)
                    throw new FormatException("Invalid en passant target.");
            }
            if (!int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out int halfmove) || halfmove < 0
                || !int.TryParse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture, out int fullmove) || fullmove < 1
                || halfmove > 1000000 || fullmove > 1000000) throw new FormatException("Invalid FEN move counters.");
            position.HalfmoveClock = halfmove; position.FullmoveNumber = fullmove;
            if (position.IsInCheck(position.Turn.Opposite())) throw new FormatException("The side that just moved cannot be in check.");
            return position;
        }

        private void ValidateCastling(CastlingRights right, int king, int rook, int sign)
        {
            if ((Castling & right) != 0 && (board[king] != 6 * sign || board[rook] != 4 * sign))
                throw new FormatException("Castling rights require the king and rook on their starting squares.");
        }

        public string ToFen()
        {
            var text = new StringBuilder(80);
            for (int rank = 7; rank >= 0; rank--)
            {
                int empty = 0;
                for (int file = 0; file < 8; file++)
                {
                    int piece = board[rank * 8 + file];
                    if (piece == 0) { empty++; continue; }
                    if (empty != 0) { text.Append(empty); empty = 0; }
                    char letter = ChessMath.Letter(ChessMath.Type(piece));
                    text.Append(piece > 0 ? letter : char.ToLowerInvariant(letter));
                }
                if (empty != 0) text.Append(empty);
                if (rank != 0) text.Append('/');
            }
            text.Append(Turn == Side.White ? " w " : " b ");
            if (Castling == CastlingRights.None) text.Append('-');
            else for (int i = 0; i < 4; i++) if (((int)Castling & (1 << i)) != 0) text.Append("KQkq"[i]);
            text.Append(' ').Append(EnPassant < 0 ? "-" : ChessMath.SquareName(EnPassant));
            text.Append(' ').Append(HalfmoveClock.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(FullmoveNumber.ToString(CultureInfo.InvariantCulture));
            return text.ToString();
        }

        public string RepetitionKey()
        {
            string fen = ToFen();
            string[] fields = fen.Split(' ');
            if (EnPassant >= 0)
            {
                bool legalCapture = false;
                foreach (Move move in LegalMoves())
                    if (move.To == EnPassant && ChessMath.Type(board[move.From]) == PieceType.Pawn) { legalCapture = true; break; }
                if (!legalCapture) fields[3] = "-";
            }
            return string.Join(" ", fields, 0, 4);
        }

        public int KingSquare(Side side)
        {
            int king = 6 * side.Sign();
            for (int i = 0; i < 64; i++) if (board[i] == king) return i;
            throw new InvalidOperationException("Position has no king.");
        }
        public bool IsInCheck(Side side) => IsAttacked(KingSquare(side), side.Opposite());

        public bool IsAttacked(int square, Side by)
        {
            int x = square % 8, y = square / 8, sign = by.Sign();
            for (int dx = -1; dx <= 1; dx += 2)
            {
                int px = x + dx, py = y - sign;
                if (Inside(px, py) && board[py * 8 + px] == sign) return true;
            }
            for (int i = 0; i < 8; i++)
            {
                int nx = x + KnightX[i], ny = y + KnightY[i];
                if (Inside(nx, ny) && board[ny * 8 + nx] == 2 * sign) return true;
                int rx = x + RayX[i], ry = y + RayY[i], distance = 1;
                while (Inside(rx, ry))
                {
                    int piece = board[ry * 8 + rx];
                    if (piece != 0)
                    {
                        if (ChessMath.Color(piece) == by)
                        {
                            PieceType type = ChessMath.Type(piece);
                            if (type == PieceType.Queen || type == (i < 4 ? PieceType.Rook : PieceType.Bishop)
                                || (distance == 1 && type == PieceType.King)) return true;
                        }
                        break;
                    }
                    rx += RayX[i]; ry += RayY[i]; distance++;
                }
            }
            return false;
        }

        private static bool Inside(int x, int y) => x >= 0 && x < 8 && y >= 0 && y < 8;

        public List<Move> LegalMoves()
        {
            var moves = new List<Move>(48);
            Side mover = Turn;
            foreach (Move move in PseudoLegalMoves())
            {
                UndoState undo = Make(move);
                bool legal = !IsInCheck(mover);
                Unmake(move, undo);
                if (legal) moves.Add(move);
            }
            return moves;
        }

        private List<Move> PseudoLegalMoves()
        {
            var moves = new List<Move>(64);
            int sign = Turn.Sign();
            for (int from = 0; from < 64; from++)
            {
                int piece = board[from];
                if (piece == 0 || ChessMath.Color(piece) != Turn) continue;
                int x = from % 8, y = from / 8;
                PieceType type = ChessMath.Type(piece);
                if (type == PieceType.Pawn)
                {
                    int next = from + 8 * sign;
                    if (next >= 0 && next < 64 && board[next] == 0)
                    {
                        AddPawn(moves, from, next);
                        if (y == (sign == 1 ? 1 : 6) && board[from + 16 * sign] == 0) moves.Add(new Move(from, from + 16 * sign));
                    }
                    for (int dx = -1; dx <= 1; dx += 2)
                    {
                        int px = x + dx, py = y + sign;
                        if (!Inside(px, py)) continue;
                        int to = py * 8 + px;
                        if (IsEnemy(to) || (to == EnPassant && board[to] == 0 && board[to - 8 * sign] == -sign)) AddPawn(moves, from, to);
                    }
                }
                else if (type == PieceType.Knight)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        int nx = x + KnightX[i], ny = y + KnightY[i];
                        if (Inside(nx, ny) && CanLand(ny * 8 + nx)) moves.Add(new Move(from, ny * 8 + nx));
                    }
                }
                else
                {
                    for (int i = 0; i < 8; i++)
                    {
                        if ((type == PieceType.Bishop && i < 4) || (type == PieceType.Rook && i >= 4)) continue;
                        int rx = x + RayX[i], ry = y + RayY[i];
                        while (Inside(rx, ry))
                        {
                            int to = ry * 8 + rx;
                            if (CanLand(to)) moves.Add(new Move(from, to));
                            if (board[to] != 0 || type == PieceType.King) break;
                            rx += RayX[i]; ry += RayY[i];
                        }
                    }
                    if (type == PieceType.King) AddCastles(moves, from);
                }
            }
            return moves;
        }

        private bool CanLand(int to) => board[to] == 0 || IsEnemy(to);
        private bool IsEnemy(int to) => board[to] != 0 && ChessMath.Color(board[to]) != Turn && ChessMath.Type(board[to]) != PieceType.King;
        private static void AddPawn(List<Move> moves, int from, int to)
        {
            if (to / 8 == 0 || to / 8 == 7)
                for (PieceType type = PieceType.Knight; type <= PieceType.Queen; type++) moves.Add(new Move(from, to, type));
            else moves.Add(new Move(from, to));
        }

        private void AddCastles(List<Move> moves, int from)
        {
            int home = Turn == Side.White ? 4 : 60, shift = Turn == Side.White ? 0 : 2;
            if (from != home || IsInCheck(Turn)) return;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                int bit = shift + (direction == 1 ? 0 : 1), rook = home + (direction == 1 ? 3 : -4);
                if (((int)Castling & (1 << bit)) == 0 || board[rook] != 4 * Turn.Sign()) continue;
                bool clear = true;
                for (int sq = home + direction; sq != rook; sq += direction) if (board[sq] != 0) clear = false;
                if (!clear) continue;
                var step = new Move(home, home + direction);
                UndoState undo = Make(step);
                bool attacked = IsInCheck(Turn.Opposite());
                Unmake(step, undo);
                if (!attacked) moves.Add(new Move(home, home + 2 * direction));
            }
        }

        internal readonly struct UndoState
        {
            internal readonly int Piece, Captured, CapturedSquare, EnPassant, Halfmove, Fullmove;
            internal readonly CastlingRights Castling;
            internal UndoState(Position p, int piece, int captured, int capturedSquare)
            {
                Piece = piece; Captured = captured; CapturedSquare = capturedSquare; EnPassant = p.EnPassant;
                Halfmove = p.HalfmoveClock; Fullmove = p.FullmoveNumber; Castling = p.Castling;
            }
        }

        internal UndoState Make(Move move)
        {
            int piece = board[move.From], captureSquare = move.To;
            if (ChessMath.Type(piece) == PieceType.Pawn && move.To == EnPassant && board[move.To] == 0 && move.From % 8 != move.To % 8)
                captureSquare -= Turn.Sign() * 8;
            var undo = new UndoState(this, piece, board[captureSquare], captureSquare);
            board[captureSquare] = 0;
            board[move.To] = (sbyte)(move.Promotion == PieceType.None ? piece : (int)move.Promotion * Turn.Sign());
            board[move.From] = 0;
            if (ChessMath.Type(piece) == PieceType.King)
            {
                Castling &= Turn == Side.White ? ~(CastlingRights.WhiteKing | CastlingRights.WhiteQueen) : ~(CastlingRights.BlackKing | CastlingRights.BlackQueen);
                if (Math.Abs(move.To - move.From) == 2)
                {
                    int rook = move.From + (move.To > move.From ? 3 : -4);
                    board[(move.From + move.To) / 2] = board[rook]; board[rook] = 0;
                }
            }
            RemoveRookRight(move.From); RemoveRookRight(move.To);
            EnPassant = ChessMath.Type(piece) == PieceType.Pawn && Math.Abs(move.To - move.From) == 16 ? (move.From + move.To) / 2 : -1;
            HalfmoveClock = ChessMath.Type(piece) == PieceType.Pawn || undo.Captured != 0 ? 0 : HalfmoveClock + 1;
            if (Turn == Side.Black) FullmoveNumber++;
            Turn = Turn.Opposite();
            return undo;
        }

        private void RemoveRookRight(int square)
        {
            if (square == 0) Castling &= ~CastlingRights.WhiteQueen;
            if (square == 7) Castling &= ~CastlingRights.WhiteKing;
            if (square == 56) Castling &= ~CastlingRights.BlackQueen;
            if (square == 63) Castling &= ~CastlingRights.BlackKing;
        }

        internal void Unmake(Move move, UndoState undo)
        {
            Turn = Turn.Opposite(); Castling = undo.Castling; EnPassant = undo.EnPassant; HalfmoveClock = undo.Halfmove; FullmoveNumber = undo.Fullmove;
            board[move.From] = (sbyte)undo.Piece; board[move.To] = 0; board[undo.CapturedSquare] = (sbyte)undo.Captured;
            if (ChessMath.Type(undo.Piece) == PieceType.King && Math.Abs(move.To - move.From) == 2)
            {
                int rook = move.From + (move.To > move.From ? 3 : -4), rookTo = (move.From + move.To) / 2;
                board[rook] = board[rookTo]; board[rookTo] = 0;
            }
        }

        public Position After(Move move)
        {
            if (!LegalMoves().Contains(move)) throw new ArgumentException("Illegal move.", nameof(move));
            Position copy = Clone(); copy.Make(move); return copy;
        }

        public long Perft(int depth)
        {
            if (depth < 0 || depth > 10) throw new ArgumentOutOfRangeException(nameof(depth));
            if (depth == 0) return 1;
            List<Move> moves = LegalMoves();
            if (depth == 1) return moves.Count;
            long nodes = 0;
            foreach (Move move in moves)
            {
                UndoState undo = Make(move);
                nodes += Perft(depth - 1);
                Unmake(move, undo);
            }
            return nodes;
        }

        public bool HasInsufficientMaterial(Side side)
        {
            int knights = 0, bishops = 0, bishopColor = -1;
            bool oppositeBishops = false, opponentCanHelp = false;
            for (int sq = 0; sq < 64; sq++)
            {
                int piece = board[sq];
                if (piece == 0 || ChessMath.Type(piece) == PieceType.King) continue;
                PieceType type = ChessMath.Type(piece);
                if (ChessMath.Color(piece) == side)
                {
                    if (type == PieceType.Pawn || type == PieceType.Rook || type == PieceType.Queen) return false;
                    if (type == PieceType.Knight) knights++;
                    if (type == PieceType.Bishop) bishops++;
                }
                else if (type == PieceType.Pawn || type == PieceType.Knight) opponentCanHelp = true;
                if (type == PieceType.Bishop)
                {
                    int color = (sq % 8 + sq / 8) % 2;
                    if (bishopColor >= 0 && bishopColor != color) oppositeBishops = true;
                    bishopColor = color;
                }
            }
            if (knights + bishops == 0) return true;
            if (knights != 0) return knights == 1 && bishops == 0 && OpponentOnlyKingOrQueens(side);
            return !oppositeBishops && !opponentCanHelp;
        }

        private bool OpponentOnlyKingOrQueens(Side side)
        {
            for (int sq = 0; sq < 64; sq++)
            {
                int piece = board[sq];
                if (piece != 0 && ChessMath.Color(piece) != side && ChessMath.Type(piece) != PieceType.King && ChessMath.Type(piece) != PieceType.Queen) return false;
            }
            return true;
        }

        public bool IsDeadPosition => (HasInsufficientMaterial(Side.White) && HasInsufficientMaterial(Side.Black)) || IsFrozenPawnDeadPosition();

        private bool IsFrozenPawnDeadPosition()
        {
            bool hasPawn = false;
            for (int square = 0; square < 64; square++)
            {
                int piece = board[square];
                if (piece == 0 || ChessMath.Type(piece) == PieceType.King) continue;
                if (ChessMath.Type(piece) != PieceType.Pawn) return false;
                hasPawn = true;
                int sign = piece > 0 ? 1 : -1, next = square + sign * 8;
                if (next < 0 || next > 63 || ChessMath.Type(board[next]) != PieceType.Pawn) return false;
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    int file = square % 8 + dx, rank = square / 8 + sign;
                    if (Inside(file, rank) && board[rank * 8 + file] == -sign) return false;
                }
            }
            if (!hasPawn || EnPassant >= 0) return false;
            // With permanently frozen pawns, relax the other king away. If even that
            // king cannot reach a capture, no legal sequence can ever change the wall or give check.
            return !KingCanReachPawnCapture(Side.White) && !KingCanReachPawnCapture(Side.Black);
        }

        private bool KingCanReachPawnCapture(Side side)
        {
            var visited = new bool[64]; var queue = new Queue<int>();
            int start = KingSquare(side); visited[start] = true; queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int square = queue.Dequeue();
                for (int i = 0; i < 8; i++)
                {
                    int x = square % 8 + RayX[i], y = square / 8 + RayY[i];
                    if (!Inside(x, y)) continue;
                    int target = y * 8 + x;
                    if (visited[target] || board[target] == side.Sign()) continue;
                    bool attacked = false;
                    for (int dx = -1; dx <= 1; dx += 2)
                    {
                        int px = x + dx, py = y + side.Sign();
                        if (Inside(px, py) && board[py * 8 + px] == -side.Sign()) attacked = true;
                    }
                    if (attacked) continue;
                    if (board[target] == -side.Sign()) return true;
                    visited[target] = true; queue.Enqueue(target);
                }
            }
            return false;
        }
    }
}
