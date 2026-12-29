using System;
using System.Collections.Generic;
using System.Linq;

namespace StockFishChess.Chess.Tests
{
    public static class RulesChecks
    {
        public static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }
        public static void Equal<T>(T actual, T expected, string message) => Require(EqualityComparer<T>.Default.Equals(actual, expected), message + ": expected " + expected + ", got " + actual);
        private static Move M(string text) { Require(Move.TryParse(text, out Move move), "parse " + text); return move; }
        private static bool Legal(Position p, string move) => p.LegalMoves().Contains(M(move));
        private static ChessGame Play(string fen, params string[] moves)
        {
            var game = new ChessGame(fen);
            foreach (string move in moves) Require(game.TryPlay(move), "play " + move + " in " + game.Position.ToFen());
            return game;
        }

        public static void Movement()
        {
            Position p = Position.FromFen(Position.StartingFen);
            Equal(p.LegalMoves().Count, 20, "starting moves"); Equal(p[4], 6, "white king"); Equal(p[60], -6, "black king");
            Require(Legal(p, "e2e4") && Legal(p, "e2e3") && Legal(p, "b1c3"), "pawn double/knight");
            Require(!Legal(p, "a1a3") && !Legal(p, "c1h6") && !Legal(p, "e2e5") && !Legal(p, "d1d2"), "blocked/illegal/friendly capture");
            p = Position.FromFen("4k3/8/8/3p4/2P5/8/8/R2QKBN1 w - - 0 1");
            foreach (string move in new[] { "c4d5", "a1a8", "d1d5", "f1h3", "g1f3", "e1e2" }) Require(Legal(p, move), "piece movement " + move);
            Require(!Legal(p, "c4c6") && !Legal(p, "c4b5") && !Legal(p, "a1e1"), "pawn/capture restrictions");
            var game = Play(Position.StartingFen, "e2e4", "d7d5", "e4d5");
            Equal(game.History[2].Captured, -1, "capture recorded"); Equal(game.Position.HalfmoveClock, 0, "capture counter");
            Require(!game.TryPlay("e1e8"), "illegal does not change history"); Equal(game.History.Count, 3, "history stable");
        }

        public static void ChecksAndPins()
        {
            Position p = Position.FromFen("k3r3/8/8/8/8/8/4R3/4K3 w - - 0 1");
            Require(!Legal(p, "e2d2") && Legal(p, "e2e8"), "pin");
            p = Position.FromFen("k3r3/8/8/8/1b6/8/6R1/4K3 w - - 0 1");
            Require(p.IsInCheck(Side.White), "double check detected");
            Require(p.LegalMoves().All(move => move.From == 4), "double check requires king");
            p = Position.FromFen("8/8/8/8/8/4k3/8/4K2R w - - 0 1");
            Require(!Legal(p, "e1e2") && !Legal(p, "e1d2"), "adjacent kings forbidden");
            var game = Play("4k3/8/8/8/8/8/4B3/4R1K1 w - - 0 1", "e2b5");
            Require(game.Position.IsInCheck(Side.Black), "discovered check"); Equal(game.History[0].San, "Bb5+", "discovered SAN");
            p = Position.FromFen("4k3/8/8/8/8/8/4r3/4K3 w - - 0 1");
            Require(p.IsInCheck(Side.White) && Legal(p, "e1e2"), "king legal capture");
            p = Position.FromFen("k3r3/8/8/8/8/8/4r3/4K3 w - - 0 1");
            Require(!Legal(p, "e1e2"), "king cannot capture defended piece");
        }

        public static void Castling()
        {
            const string fen = "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1";
            Position p = Position.FromFen(fen);
            Require(Legal(p, "e1g1") && Legal(p, "e1c1"), "both castles");
            var game = Play(fen, "e1c1", "e8g8");
            Equal(game.Position[3], 4, "queen castle rook"); Equal(game.Position[61], -4, "king castle rook");
            Equal(game.History[0].San, "O-O-O", "castle SAN"); Equal(game.History[1].San, "O-O", "castle SAN black");
            Require(game.Undo() && game.Undo(), "undo castles"); Equal(game.Position.ToFen(), fen, "castle rights restored");
            game = Play(fen, "h1h2", "h8h7", "h2h1", "h7h8");
            Require(!Legal(game.Position, "e1g1") && Legal(game.Position, "e1c1"), "rook return does not restore rights");
            p = Position.FromFen("r3k2r/8/8/8/8/5r2/8/R3K2R w KQkq - 0 1");
            Require(!Legal(p, "e1g1") && Legal(p, "e1c1"), "cannot castle through attacked square");
            p = Position.FromFen("r3k2r/8/8/8/8/4r3/8/R3K2R w KQkq - 0 1"); Require(!Legal(p, "e1c1"), "cannot castle in check");
            p = Position.FromFen("r3k2r/8/8/8/8/6r1/8/R3K2R w KQkq - 0 1"); Require(!Legal(p, "e1g1"), "cannot castle into check");
            game = Play(fen, "a1a8"); Require((game.Position.Castling & CastlingRights.BlackQueen) == 0, "captured rook loses right");
        }

        public static void EnPassantAndPromotion()
        {
            var game = Play(Position.StartingFen, "e2e4", "a7a6", "e4e5", "d7d5", "e5d6");
            Equal(game.Position[35], 0, "en passant removes pawn"); Equal(game.History[4].San, "exd6", "EP SAN");
            Require(game.Undo(), "undo EP"); Equal(game.Position.EnPassant, 43, "EP target restored"); Equal(game.Position[35], -1, "captured pawn restored");
            Position p = Position.FromFen("k7/8/8/r4pPK/8/8/8/8 w - f6 0 1"); Require(!Legal(p, "g5f6"), "EP cannot expose king");
            p = Position.FromFen("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1"); Require(Legal(p, "e5d6"), "EP legal");
            foreach (string promotion in new[] { "q", "r", "b", "n" })
            {
                game = Play("4k3/P7/8/8/8/8/8/4K3 w - - 0 1", "a7a8" + promotion);
                Equal(game.Position[56], (int)M("a7a8" + promotion).Promotion, "all promotion types");
                Require(game.History[0].San.StartsWith("a8="), "promotion SAN");
                Require(game.Undo() && game.Position[48] == 1, "undo promotion");
            }
            game = Play("1r2k3/P7/8/8/8/8/8/4K3 w - - 0 1", "a7b8q");
            Equal(game.History[0].San, "axb8=Q+", "capture promotion/check"); Equal(game.History[0].Captured, -4, "promotion captured rook");
            Require(!Move.TryParse("a7a8k", out _) && !Move.TryParse("a9a1", out _) && !Move.TryParse("a1a1", out _), "invalid UCI");
        }

        public static void EndingsAndClaims()
        {
            var game = Play(Position.StartingFen, "f2f3", "e7e5", "g2g4", "d8h4");
            Equal(game.Result.Reason, EndReason.Checkmate, "fools mate"); Equal(game.History[3].San, "Qh4#", "mate SAN");
            Require(!game.TryPlay("a2a3"), "no moves after gameover"); game.Flag(Side.Black); Equal(game.Result.Reason, EndReason.Checkmate, "mate precedence");
            game = new ChessGame("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1"); Equal(game.Result.Reason, EndReason.Stalemate, "stalemate");
            foreach (string fen in new[] { "7k/8/6K1/8/8/8/8/8 w - - 0 1", "7k/8/6K1/8/8/8/8/2B5 w - - 0 1", "7k/8/6K1/8/8/8/8/2N5 w - - 0 1", "5b1k/8/6K1/8/8/8/8/2B5 w - - 0 1" })
                Equal(new ChessGame(fen).Result.Reason, EndReason.DeadPosition, "dead material " + fen);
            game = new ChessGame("7k/8/6K1/8/8/8/8/2NN4 w - - 0 1"); Require(!game.Result.IsOver, "two knights can mate cooperatively");
            game = new ChessGame("7k/8/8/p1p1p1p1/P1P1P1P1/8/8/K7 w - - 0 1"); Equal(game.Result.Reason, EndReason.DeadPosition, "sealed pawn wall");
            game = new ChessGame("7k/8/8/p1p1p3/P1P1P3/8/8/K7 w - - 0 1"); Require(!game.Result.IsOver, "king can pass a broken wall");
            Require(Position.FromFen("7k/8/6K1/8/8/8/8/2N4q w - - 0 1").HasInsufficientMaterial(Side.White), "lone knight against queen cannot mate");
            Require(!Position.FromFen("7k/8/6K1/8/8/8/8/2B4n w - - 0 1").HasInsufficientMaterial(Side.White), "opponent knight can help a bishop mate");
            Require(Position.FromFen("7k/8/6K1/8/8/8/8/2B4q w - - 0 1").HasInsufficientMaterial(Side.White), "queen cannot help a bishop mate");
            Require(Position.FromFen("7k/8/6K1/8/8/8/8/2B4r w - - 0 1").HasInsufficientMaterial(Side.White), "rook cannot help a bishop mate");
            game = new ChessGame("7k/8/6K1/8/8/8/8/2B4r b - - 0 1"); game.Flag(Side.Black);
            Equal(game.Result.Reason, EndReason.TimeWithoutMatingMaterial, "rook flags against bishop");
            game = new ChessGame(Position.StartingFen);
            string[] cycle = { "g1f3", "g8f6", "f3g1", "f6g8" };
            for (int i = 0; i < 7; i++) Require(game.TryPlay(cycle[i % 4]), "repetition move");
            Equal(game.ClaimAvailable(M("f6g8")), EndReason.ThreefoldClaim, "intended repetition claim");
            Require(game.TryPlay("f6g8"), "third repetition"); Require(!game.Result.IsOver, "threefold not automatic");
            Equal(game.ClaimAvailable(), EndReason.ThreefoldClaim, "threefold claim");
            for (int i = 0; i < 8; i++) Require(game.TryPlay(cycle[i % 4]), "fivefold moves");
            Equal(game.Result.Reason, EndReason.FivefoldRepetition, "fivefold automatic");
            Require(game.Undo() && !game.Result.IsOver, "undo result/repetition");
            game = new ChessGame("7k/8/6K1/8/8/8/8/R7 w - - 99 60");
            Equal(game.ClaimAvailable(), EndReason.None, "99 halfmoves no current claim");
            Equal(game.ClaimAvailable(M("a1a2")), EndReason.FiftyMoveClaim, "intended 50 claim");
            Require(game.ClaimDraw(M("a1a2")), "claim intended move"); Equal(game.History.Count, 0, "intended move not played");
            game = new ChessGame("7k/8/6K1/8/8/8/8/R7 w - - 100 60"); Require(!game.Result.IsOver, "50 not automatic");
            game = Play("7k/8/6K1/8/8/8/8/R7 w - - 149 80", "a1a2"); Equal(game.Result.Reason, EndReason.SeventyFiveMoves, "75 automatic");
            game = Play("7k/8/5KQ1/8/8/8/8/8 w - - 149 80", "g6g7"); Equal(game.Result.Reason, EndReason.Checkmate, "mate before 75");
            game = new ChessGame("7k/8/6K1/8/8/8/8/R7 w - - 0 1"); game.Flag(Side.White); Equal(game.Result.Reason, EndReason.TimeWithoutMatingMaterial, "bare king cannot win on time");
            game = new ChessGame(); game.Flag(Side.White); Equal(game.Result.Winner, (Side?)Side.Black, "time forfeiture");
            game = new ChessGame(); game.Resign(Side.Black); Equal(game.Result.Winner, (Side?)Side.White, "resign");
            game = new ChessGame("7k/8/6K1/8/8/8/8/R7 w - - 0 1"); game.Resign(Side.White); Equal(game.Result.Reason, EndReason.ResignationWithoutMatingMaterial, "resigning to bare king is a draw");
            game = new ChessGame(); Require(!game.AgreeDraw(), "both sides must move before agreement");
            Require(game.TryPlay("e2e4") && !game.AgreeDraw() && game.TryPlay("e7e5") && game.AgreeDraw(), "agreement after both moved");
            Equal(game.Result.Reason, EndReason.Agreement, "agreement");
        }

        public static void NotationAndUndo()
        {
            foreach (string fen in new[] { Position.StartingFen, "r3k2r/8/8/3pP3/8/8/8/R3K2R w KQkq d6 7 24" })
                Equal(Position.FromFen(fen).ToFen(), fen, "FEN roundtrip");
            foreach (string fen in new[] { "invalid", "8/8/8/8/8/8/8/8 w - - 0 1", "4k3/8/8/8/8/8/4K3/8 w K - 0 1", "4k3/8/8/8/8/8/4K3/8 w - e3 0 1" })
            {
                bool rejected = false; try { Position.FromFen(fen); } catch (FormatException) { rejected = true; }
                Require(rejected, "reject malformed FEN");
            }
            Position p = Position.FromFen(Position.StartingFen).After(M("e2e4"));
            Equal(p.RepetitionKey().Split(' ')[3], "-", "irrelevant EP ignored for repetition");
            p = Position.FromFen("k7/8/8/r4pPK/8/8/8/8 w - f6 0 1"); Equal(p.RepetitionKey().Split(' ')[3], "-", "illegal EP ignored for repetition");
            var game = Play("4k3/8/8/8/8/8/8/1N2KN2 w - - 0 1", "b1d2"); Equal(game.History[0].San, "Nbd2", "file disambiguation");
            game = Play("4k3/8/8/8/8/R7/8/R3K3 w - - 0 1", "a1a2"); Equal(game.History[0].San, "R1a2", "rank disambiguation");
            game = Play("4k3/8/8/8/8/1N6/8/1N2KN2 w - - 0 1", "b1d2"); Equal(game.History[0].San, "Nb1d2", "both disambiguation");
            game = Play(Position.StartingFen, "e2e4", "e7e5", "g1f3", "b8c6", "f1b5");
            string pgn = game.ExportPgn(); Require(pgn.Contains("1.  e4    e5 2.  Nf3    Nc6 3.  Bb5 *"), "PGN movetext");
            Require(pgn.Contains("[Result \"*\"]"), "PGN tags");
            while (game.Undo()) { }
            Equal(game.Position.ToFen(), Position.StartingFen, "full undo"); Equal(game.RepetitionCount, 1, "undo repetition");
            game = Play("7k/8/6K1/8/8/8/8/R7 b - - 0 7", "h8g8");
            pgn = game.ExportPgn(); Require(pgn.Contains("[SetUp \"1\"]") && pgn.Contains("7... Kg8"), "PGN custom black start");
        }

        public static void Clocks()
        {
            double now = 10;
            var clock = new ChessClock(60, 2, () => now);
            clock.Start(Side.White); now += 5;
            Equal(clock.Remaining(Side.White), 55d, "white clock"); Equal(clock.Remaining(Side.Black), 60d, "inactive clock");
            ClockSnapshot before = clock.TurnStart;
            Require(clock.CompleteMove(Side.White), "complete move"); Equal(clock.Remaining(Side.White), 57d, "increment");
            now += 3; clock.Pause(); now += 100; Equal(clock.Remaining(Side.Black), 57d, "background paused");
            clock.Restore(before); clock.Resume(); Equal(clock.Remaining(Side.White), 60d, "undo turn clock");
            now += 61; Require(clock.Flagged && !clock.CompleteMove(Side.White), "flag cannot earn increment");
            clock = new ChessClock(0, 0, () => now); clock.Start(Side.Black); now += 100000; Require(!clock.Flagged && clock.CompleteMove(Side.Black), "unlimited");
        }

        public static void Perft(Action<string> log, bool full)
        {
            var cases = new[]
            {
                ("Start", Position.StartingFen, new long[] { 20, 400, 8902, 197281, 4865609 }),
                ("Kiwipete", "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1", new long[] { 48, 2039, 97862, 4085603 }),
                ("EP/endgame", "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", new long[] { 14, 191, 2812, 43238, 674624 }),
                ("Promotions/checks", "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1", new long[] { 6, 264, 9467, 422333 }),
                ("Underpromotions/pins", "rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8", new long[] { 44, 1486, 62379, 2103487 }),
                ("Tactical", "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - - 0 10", new long[] { 46, 2079, 89890, 3894594 })
            };
            foreach (var test in cases)
            {
                Position position = Position.FromFen(test.Item2);
                int depths = full ? test.Item3.Length : Math.Min(3, test.Item3.Length);
                for (int depth = 1; depth <= depths; depth++)
                {
                    long nodes = position.Perft(depth); Equal(nodes, test.Item3[depth - 1], test.Item1 + " depth " + depth);
                    log(test.Item1 + " d" + depth + " = " + nodes);
                    Equal(position.ToFen(), test.Item2, "perft restores board");
                }
            }
        }

        public static void Run(Action<string> log, bool full)
        {
            foreach (Action check in new Action[] { Movement, ChecksAndPins, Castling, EnPassantAndPromotion, EndingsAndClaims, NotationAndUndo, Clocks })
            { check(); log("PASS " + check.Method.Name); }
            Perft(log, full); log("PASS all perft references");
        }
    }
}

