using System;
using System.Threading;
using System.Threading.Tasks;
using StockFishChess.Chess;
using StockFishChess.Chess.Tests;

internal static class EngineChecks
{
    public static async Task Run(Action<string> log)
    {
        var ai = new StockfishOpponent(new EngineResources());
        var session = new GameSession(ai);
        try
        {
            foreach (DifficultyPreset preset in DifficultyPreset.Defaults())
            {
                var game = new ChessGame(); var clock = new ChessClock(0); clock.Start(Side.White);
                await ai.PrepareAsync(preset, CancellationToken.None);
                string text = await ai.GetMoveAsync(new OpponentRequest(game, clock), CancellationToken.None);
                RulesChecks.Require(game.TryPlay(text), "legal actual move at " + preset.Name);
                log("PASS actual difficulty " + preset.Name + ": " + text);
            }
            var fast = new DifficultyPreset { Name = "Test", Mode = StrengthMode.Skill, Skill = 20, ThinkMilliseconds = 20, DepthLimit = 5 };
            bool rejected = false;
            try { await ai.PrepareAsync(new DifficultyPreset { Mode = StrengthMode.Elo, Elo = 1000 }, CancellationToken.None); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            RulesChecks.Require(rejected, "runtime advertised Elo range enforced");
            await ai.Engine.SetStartingPositionAsync();
            var timed = await ai.Engine.GetBestMoveAsync(new StockFishChess.Stockfish.SearchLimits
            {
                WhiteTimeMilliseconds = 5000, BlackTimeMilliseconds = 5000, WhiteIncrementMilliseconds = 100,
                BlackIncrementMilliseconds = 100, MoveTimeMilliseconds = 30
            });
            RulesChecks.Require(new ChessGame().TryPlay(timed.BestMove), "typed clock-aware engine search");
            log("PASS actual advertised strength range/typed time-control search");
            await session.StartAsync(new MatchSettings(Side.Black, fast, 60, 1, true));
            await session.PendingWork; RulesChecks.Equal(session.Game.History.Count, 1, "real white AI opens");
            RulesChecks.Equal(session.State, SessionState.PlayerTurn, "black human turn");
            await session.StartAsync(new MatchSettings(Side.Black, fast, 0, 0, true, "7k/5K2/6B1/8/8/8/p7/8 b - - 0 1"));
            RulesChecks.Require(session.TryHumanMove(8, 0, true), "black human auto promotion");
            await session.PendingWork; RulesChecks.Require(session.Game.History[0].Move.Promotion == PieceType.Queen, "promotion pipeline");
            await session.StartAsync(new MatchSettings(Side.White, fast, 0, 0, true, "7k/5K2/6B1/8/8/8/p7/8 b - - 0 1"));
            await session.PendingWork; RulesChecks.Require(session.Game.History[0].Move.Promotion != PieceType.None, "real engine promotion");

            var slow = new DifficultyPreset { Name = "Cancel test", Mode = StrengthMode.Skill, Skill = 20, ThinkMilliseconds = 1500 };
            await session.StartAsync(new MatchSettings(Side.White, slow, 0, 0, true));
            session.TryHumanMove(12, 28, false); await Task.Delay(30); await session.UndoAsync();
            RulesChecks.Equal(session.Game.History.Count, 0, "real undo during search");
            session.TryHumanMove(11, 27, false); await Task.Delay(30);
            await session.StartAsync(new MatchSettings(Side.White, fast, 0, 0, true));
            RulesChecks.Equal(session.Game.History.Count, 0, "real restart during search");
            session.TryHumanMove(12, 28, false); await Task.Delay(2); await session.MenuAsync();
            RulesChecks.Equal(session.State, SessionState.Configuration, "real menu during search");
            log("PASS actual white/black/promotion/cancellation/undo/restart/menu");

            await session.StartAsync(new MatchSettings(Side.White, fast, 0, 0, true));
            for (int ply = 0; ply < 800 && !session.Game.Result.IsOver; ply++)
            {
                if (session.State == SessionState.OpponentThinking) { await session.PendingWork; continue; }
                RulesChecks.Require(session.CanInteract, "selfplay session active: " + session.State + " " + session.LastError);
                if (session.Game.ClaimAvailable() != EndReason.None) { session.ClaimDraw(); break; }
                string move = await ai.GetMoveAsync(new OpponentRequest(session.Game, session.Clock), CancellationToken.None);
                RulesChecks.Require(Move.TryParse(move, out Move parsed) && session.Game.Position.LegalMoves().Contains(parsed), "selfplay human legal");
                RulesChecks.Require(session.TryHumanMove(parsed.From, parsed.To, parsed.Promotion == PieceType.Queen), "selfplay human pipeline");
                if (session.State == SessionState.PromotionSelection) RulesChecks.Require(session.Promote(parsed.Promotion), "selfplay underpromotion");
            }
            RulesChecks.Require(session.Game.Result.IsOver, "selfplay must reach actual termination");
            log("PASS complete authoritative session selfplay: " + session.Game.History.Count + " plies; " + session.Game.Result.Reason);
        }
        finally { await session.CloseAsync(); }
    }
}

