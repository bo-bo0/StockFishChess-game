using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace StockFishChess.Chess
{
    public sealed class MoveRecord
    {
        public Move Move { get; internal set; }
        public string San { get; internal set; }
        public string BeforeFen { get; internal set; }
        public string AfterFen { get; internal set; }
        public Side Side { get; internal set; }
        public int Number { get; internal set; }
        public int Piece { get; internal set; }
        public int Captured { get; internal set; }
    }

    public sealed class ChessGame
    {
        private readonly List<MoveRecord> history = new List<MoveRecord>();
        private readonly List<Position> positions = new List<Position>();
        private readonly List<string> keys = new List<string>();
        private readonly Dictionary<string, int> repetitions = new Dictionary<string, int>();
        public ReadOnlyCollection<MoveRecord> History { get; }
        public Position Position { get; private set; }
        public string InitialFen { get; }
        public GameResult Result { get; private set; } = new GameResult();
        public int Revision { get; private set; }
        public int RepetitionCount => repetitions[keys[keys.Count - 1]];
        public DateTime StartedUtc { get; } = DateTime.UtcNow;

        public ChessGame(string fen = Position.StartingFen)
        {
            Position = Position.FromFen(fen); InitialFen = Position.ToFen();
            History = history.AsReadOnly();
            RememberPosition(); Evaluate();
        }

        private void RememberPosition()
        {
            string key = Position.RepetitionKey();
            positions.Add(Position.Clone()); keys.Add(key);
            repetitions.TryGetValue(key, out int count); repetitions[key] = count + 1;
        }

        public bool TryPlay(Move move)
        {
            if (Result.IsOver) return false;
            List<Move> legal = Position.LegalMoves();
            if (!legal.Contains(move)) return false;
            string san = SanPrefix(Position, move, legal);
            int piece = Position[move.From], captured = Position[move.To];
            if (ChessMath.Type(piece) == PieceType.Pawn && move.To == Position.EnPassant && captured == 0)
                captured = -Position.Turn.Sign();
            var record = new MoveRecord
            {
                Move = move, BeforeFen = Position.ToFen(), Side = Position.Turn,
                Number = Position.FullmoveNumber, Piece = piece, Captured = captured
            };
            Position = Position.Clone(); Position.Make(move);
            if (Position.IsInCheck(Position.Turn)) san += Position.LegalMoves().Count == 0 ? "#" : "+";
            record.San = san; record.AfterFen = Position.ToFen();
            history.Add(record); RememberPosition(); Revision++; Evaluate();
            return true;
        }

        public bool TryPlay(string uci) => Move.TryParse(uci, out Move move) && TryPlay(move);

        public bool Undo()
        {
            if (history.Count == 0) return false;
            string key = keys[keys.Count - 1];
            if (--repetitions[key] == 0) repetitions.Remove(key);
            keys.RemoveAt(keys.Count - 1); positions.RemoveAt(positions.Count - 1); history.RemoveAt(history.Count - 1);
            Position = positions[positions.Count - 1].Clone(); Revision++; Result = new GameResult(); Evaluate();
            return true;
        }

        private void Evaluate()
        {
            List<Move> legal = Position.LegalMoves();
            if (legal.Count == 0)
                Result = Position.IsInCheck(Position.Turn) ? new GameResult(EndReason.Checkmate, Position.Turn.Opposite()) : new GameResult(EndReason.Stalemate);
            else if (Position.IsDeadPosition) Result = new GameResult(EndReason.DeadPosition);
            else if (RepetitionCount >= 5) Result = new GameResult(EndReason.FivefoldRepetition);
            else if (Position.HalfmoveClock >= 150) Result = new GameResult(EndReason.SeventyFiveMoves);
        }

        public EndReason ClaimAvailable(Move? intendedMove = null)
        {
            if (Result.IsOver) return EndReason.None;
            Position position = Position;
            int count = RepetitionCount;
            if (intendedMove.HasValue)
            {
                if (!position.LegalMoves().Contains(intendedMove.Value)) return EndReason.None;
                position = position.After(intendedMove.Value);
                if (position.IsInCheck(position.Turn) && position.LegalMoves().Count == 0) return EndReason.None;
                repetitions.TryGetValue(position.RepetitionKey(), out count); count++;
            }
            if (count >= 3) return EndReason.ThreefoldClaim;
            if (position.HalfmoveClock >= 100) return EndReason.FiftyMoveClaim;
            return EndReason.None;
        }

        public bool ClaimDraw(Move? intendedMove = null)
        {
            EndReason reason = ClaimAvailable(intendedMove);
            if (reason == EndReason.None) return false;
            Finish(new GameResult(reason)); return true;
        }

        public void Resign(Side side)
        {
            bool cannotMate = Position.HasInsufficientMaterial(side.Opposite()) || Position.IsDeadPosition;
            Finish(new GameResult(cannotMate ? EndReason.ResignationWithoutMatingMaterial : EndReason.Resignation, cannotMate ? (Side?)null : side.Opposite()));
        }
        public bool AgreeDraw()
        {
            if (Result.IsOver || Position.FullmoveNumber < 2) return false;
            Finish(new GameResult(EndReason.Agreement)); return true;
        }
        public void Flag(Side side)
        {
            if (Result.IsOver) return;
            bool cannotMate = Position.HasInsufficientMaterial(side.Opposite()) || Position.IsDeadPosition;
            Finish(new GameResult(cannotMate ? EndReason.TimeWithoutMatingMaterial : EndReason.Time, cannotMate ? (Side?)null : side.Opposite()));
        }
        private void Finish(GameResult result)
        {
            if (Result.IsOver) return;
            Result = result; Revision++;
        }

        public string[] UciHistory()
        {
            var moves = new string[history.Count];
            for (int i = 0; i < moves.Length; i++) moves[i] = history[i].Move.ToString();
            return moves;
        }

        public static string SanPrefix(Position position, Move move, List<Move> legal)
        {
            PieceType type = ChessMath.Type(position[move.From]);
            if (type == PieceType.King && Math.Abs(move.To - move.From) == 2) return move.To > move.From ? "O-O" : "O-O-O";
            bool capture = position[move.To] != 0 || (type == PieceType.Pawn && move.From % 8 != move.To % 8);
            var san = new StringBuilder();
            if (type != PieceType.Pawn)
            {
                san.Append(ChessMath.Letter(type));
                bool alternative = false, sameFile = false, sameRank = false;
                foreach (Move other in legal)
                    if (other.From != move.From && other.To == move.To && position[other.From] == position[move.From])
                    {
                        alternative = true;
                        if (other.From % 8 == move.From % 8) sameFile = true;
                        if (other.From / 8 == move.From / 8) sameRank = true;
                    }
                if (alternative)
                {
                    if (!sameFile) san.Append((char)('a' + move.From % 8));
                    else if (!sameRank) san.Append((char)('1' + move.From / 8));
                    else san.Append(ChessMath.SquareName(move.From));
                }
            }
            else if (capture) san.Append((char)('a' + move.From % 8));
            if (capture) san.Append('x');
            san.Append(ChessMath.SquareName(move.To));
            if (move.Promotion != PieceType.None) san.Append('=').Append(ChessMath.Letter(move.Promotion));
            return san.ToString();
        }

        public string MoveText()
        {
            var text = new StringBuilder();
            for (int i = 0; i < history.Count; i++)
            {
                MoveRecord record = history[i];
                if (record.Side == Side.White)
                {
                    if (i > 0) text.Append('\n');
                    text.Append(record.Number).Append(".  ");
                }
                else if (i == 0) text.Append(record.Number).Append("... ");
                else text.Append("    ");
                text.Append(record.San);
            }
            return text.ToString();
        }

        public string ExportPgn(string white = "Player", string black = "Stockfish", string timeControl = "-")
        {
            var pgn = new StringBuilder();
            void Tag(string key, string value) => pgn.Append('[').Append(key).Append(" \"").Append(Escape(value)).Append("\"]\n");
            Tag("Event", "Offline chess"); Tag("Site", "Local"); Tag("Date", StartedUtc.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture));
            Tag("Round", "-"); Tag("White", white); Tag("Black", black); Tag("Result", Result.Pgn); Tag("TimeControl", timeControl);
            if (InitialFen != Position.StartingFen) { Tag("SetUp", "1"); Tag("FEN", InitialFen); }
            if (Result.IsOver) Tag("Termination", Result.Reason.ToString());
            pgn.Append('\n').Append(MoveText().Replace('\n', ' ')).Append(' ').Append(Result.Pgn).Append('\n');
            return pgn.ToString();
        }
        private static string Escape(string value) => (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace('\n', ' ').Replace('\r', ' ');
    }
}
