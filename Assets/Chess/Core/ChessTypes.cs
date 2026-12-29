using System;

namespace StockFishChess.Chess
{
    public enum Side { White, Black }
    public enum PieceType { None, Pawn, Knight, Bishop, Rook, Queen, King }
    [Flags] public enum CastlingRights { None = 0, WhiteKing = 1, WhiteQueen = 2, BlackKing = 4, BlackQueen = 8 }
    public enum EndReason { None, Checkmate, Stalemate, DeadPosition, FivefoldRepetition, SeventyFiveMoves, ThreefoldClaim, FiftyMoveClaim, Agreement, Resignation, Time, TimeWithoutMatingMaterial, ResignationWithoutMatingMaterial }

    public static class ChessMath
    {
        public static Side Opposite(this Side side) => side == Side.White ? Side.Black : Side.White;
        public static int Sign(this Side side) => side == Side.White ? 1 : -1;
        public static Side Color(int piece) => piece > 0 ? Side.White : Side.Black;
        public static PieceType Type(int piece) => (PieceType)Math.Abs(piece);
        public static string SquareName(int square)
        {
            if (square < 0 || square > 63) throw new ArgumentOutOfRangeException(nameof(square));
            return new string(new[] { (char)('a' + square % 8), (char)('1' + square / 8) });
        }
        public static int Square(string name)
        {
            if (name == null || name.Length != 2 || name[0] < 'a' || name[0] > 'h' || name[1] < '1' || name[1] > '8')
                throw new FormatException("Invalid square.");
            return name[0] - 'a' + (name[1] - '1') * 8;
        }
        public static char Letter(PieceType type) => " PNBRQK"[(int)type];
    }

    public readonly struct Move : IEquatable<Move>
    {
        public readonly int From, To;
        public readonly PieceType Promotion;
        public Move(int from, int to, PieceType promotion = PieceType.None)
        {
            if (from < 0 || from > 63 || to < 0 || to > 63 || from == to
                || (promotion != PieceType.None && promotion != PieceType.Queen && promotion != PieceType.Rook && promotion != PieceType.Bishop && promotion != PieceType.Knight))
                throw new ArgumentException("Invalid move coordinates or promotion.");
            From = from; To = to; Promotion = promotion;
        }
        public static bool TryParse(string uci, out Move move)
        {
            move = default;
            if (uci == null || (uci.Length != 4 && uci.Length != 5)) return false;
            try
            {
                PieceType promotion = PieceType.None;
                if (uci.Length == 5)
                {
                    int index = "nbrq".IndexOf(uci[4]);
                    if (index < 0) return false;
                    promotion = new[] { PieceType.Knight, PieceType.Bishop, PieceType.Rook, PieceType.Queen }[index];
                }
                move = new Move(ChessMath.Square(uci.Substring(0, 2)), ChessMath.Square(uci.Substring(2, 2)), promotion);
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (FormatException) { return false; }
        }
        public override string ToString() => ChessMath.SquareName(From) + ChessMath.SquareName(To)
            + (Promotion == PieceType.None ? "" : char.ToLowerInvariant(ChessMath.Letter(Promotion)).ToString());
        public bool Equals(Move other) => From == other.From && To == other.To && Promotion == other.Promotion;
        public override bool Equals(object obj) => obj is Move other && Equals(other);
        public override int GetHashCode() => From | (To << 6) | ((int)Promotion << 12);
        public static bool operator ==(Move a, Move b) => a.Equals(b);
        public static bool operator !=(Move a, Move b) => !a.Equals(b);
    }

    public sealed class GameResult
    {
        public EndReason Reason { get; }
        public Side? Winner { get; }
        public bool IsOver => Reason != EndReason.None;
        public string Pgn => !IsOver ? "*" : !Winner.HasValue ? "1/2-1/2" : Winner == Side.White ? "1-0" : "0-1";
        public GameResult(EndReason reason = EndReason.None, Side? winner = null) { Reason = reason; Winner = winner; }
    }
}
