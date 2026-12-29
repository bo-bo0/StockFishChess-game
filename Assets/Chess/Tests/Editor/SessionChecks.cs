using System;
using System.Threading;
using System.Threading.Tasks;

namespace StockFishChess.Chess.Tests
{
    public static class SessionChecks
    {
        private sealed class ControlledOpponent : IChessOpponent
        {
            internal TaskCompletionSource<string> Completion;
            internal int Calls;
            internal bool IgnoreCancellation;
            internal string ImmediateMove;
            public Task PrepareAsync(DifficultyPreset preset, CancellationToken token) => Task.CompletedTask;
            public Task SynchronizeAsync(OpponentRequest request, CancellationToken token) => Task.CompletedTask;
            public Task ShutdownAsync() => Task.CompletedTask;
            public Task<string> GetMoveAsync(OpponentRequest request, CancellationToken token)
            {
                var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (!IgnoreCancellation) token.Register(() => completion.TrySetCanceled());
                Volatile.Write(ref Completion, completion); Interlocked.Increment(ref Calls);
                if (ImmediateMove != null) completion.TrySetResult(ImmediateMove);
                return completion.Task;
            }
        }
        private static MatchSettings Settings(Side side, string fen = Position.StartingFen) => new MatchSettings(side, DifficultyPreset.Defaults()[0], 60, 2, true, fen);
        private static async Task WaitFor(Func<bool> predicate)
        {
            for (int i = 0; i < 1000; i++) { if (predicate()) return; await Task.Delay(1); }
            throw new TimeoutException("Test opponent was not called.");
        }
        public static async Task Run(Action<string> log)
        {
            double time = 0;
            var ai = new ControlledOpponent(); var session = new GameSession(ai, () => time);
            await session.StartAsync(Settings(Side.White));
            RulesChecks.Equal(session.State, SessionState.PlayerTurn, "white human starts");
            RulesChecks.Require(!session.TryHumanMove(52, 36, false), "cannot move enemy");
            time += 3; RulesChecks.Require(session.TryHumanMove(12, 28, false), "human e4");
            await WaitFor(() => ai.Completion != null);
            RulesChecks.Equal(session.State, SessionState.OpponentThinking, "AI state");
            RulesChecks.Require(!session.TryHumanMove(11, 27, false), "cannot move during AI");
            await session.UndoAsync();
            RulesChecks.Equal(session.Game.Position.ToFen(), Position.StartingFen, "undo search");
            RulesChecks.Equal(session.Clock.Remaining(Side.White), 60d, "undo restores turn start clock");
            int calls = Volatile.Read(ref ai.Calls);
            RulesChecks.Require(session.TryHumanMove(12, 28, false), "e4 again");
            await WaitFor(() => Volatile.Read(ref ai.Calls) > calls);
            ai.Completion.SetResult("e7e5"); await session.PendingWork;
            RulesChecks.Equal(session.Game.History.Count, 2, "AI response");
            await session.UndoAsync(); RulesChecks.Equal(session.Game.History.Count, 0, "undo human and AI");
            calls = Volatile.Read(ref ai.Calls); await session.StartAsync(Settings(Side.Black));
            await WaitFor(() => Volatile.Read(ref ai.Calls) > calls);
            ai.Completion.SetResult("e2e4"); await session.PendingWork;
            RulesChecks.Equal(session.State, SessionState.PlayerTurn, "AI automatically opens for black human");
            await session.StartAsync(Settings(Side.White, "4k3/P7/8/8/8/8/8/4K3 w - - 0 1"));
            RulesChecks.Require(session.TryHumanMove(48, 56, false), "promotion pending");
            RulesChecks.Equal(session.State, SessionState.PromotionSelection, "promotion state");
            RulesChecks.Equal(session.Game.History.Count, 0, "promotion not committed");
            time += 5; RulesChecks.Equal(session.Clock.Remaining(Side.White), 55d, "promotion clock runs");
            RulesChecks.Require(!session.Promote(PieceType.King), "reject invalid promotion");
            RulesChecks.Require(session.Promote(PieceType.Knight), "underpromotion");
            RulesChecks.Equal(session.Game.Position[56], 2, "underpromotion authoritative");
            calls = Volatile.Read(ref ai.Calls); await session.StartAsync(Settings(Side.Black));
            await WaitFor(() => Volatile.Read(ref ai.Calls) > calls);
            session.Pause(); double paused = session.Clock.Remaining(Side.White); time += 120;
            RulesChecks.Equal(session.Clock.Remaining(Side.White), paused, "paused AI clock");
            calls = Volatile.Read(ref ai.Calls); await session.ResumeAsync(); await WaitFor(() => Volatile.Read(ref ai.Calls) > calls);
            ai.Completion.SetResult("e2e5"); await session.PendingWork;
            RulesChecks.Equal(session.State, SessionState.Error, "invalid response rejected");
            RulesChecks.Equal(session.Game.History.Count, 0, "invalid response leaves board");
            calls = Volatile.Read(ref ai.Calls); await session.RetryAsync(); await WaitFor(() => Volatile.Read(ref ai.Calls) > calls);
            ai.Completion.SetResult("e2e4"); await session.PendingWork;
            RulesChecks.Equal(session.State, SessionState.PlayerTurn, "retry preserves position");
            await session.MenuAsync(); RulesChecks.Equal(session.State, SessionState.Configuration, "menu cancels");
            await session.StartAsync(Settings(Side.White)); time += 61; session.Pause();
            RulesChecks.Equal(session.Game.Result.Reason, EndReason.Time, "pause observes a fallen flag");
            await session.CloseAsync();
            log("PASS session turns/promotion/clocks/undo/pause/invalid response/retry/menu");

            ai = new ControlledOpponent { IgnoreCancellation = true }; session = new GameSession(ai);
            await session.StartAsync(new MatchSettings(Side.Black, DifficultyPreset.Defaults()[1], 0, 0, true));
            await WaitFor(() => ai.Completion != null);
            Task restart = session.StartAsync(new MatchSettings(Side.White, DifficultyPreset.Defaults()[1], 0, 0, true));
            ai.Completion.SetResult("e2e4"); await restart;
            RulesChecks.Equal(session.Game.History.Count, 0, "late response cannot affect restarted game");
            RulesChecks.Equal(session.State, SessionState.PlayerTurn, "restart waits for old search");
            await session.CloseAsync(); log("PASS stale response/restart serialization");
            await ResponseTiming(log);
        }

        private static async Task CompletePromptly(Task task, string description)
        {
            RulesChecks.Require(await Task.WhenAny(task, Task.Delay(1000)) == task, description);
            await task;
        }

        private static Task WaitForChoice(ControlledOpponent ai, int previousCalls) => WaitFor(() =>
            Volatile.Read(ref ai.Calls) > previousCalls && ai.Completion.Task.IsCompleted);

        private static async Task ResponseTiming(Action<string> log)
        {
            var ai = new ControlledOpponent { ImmediateMove = "e7e5" };
            var session = new GameSession(ai, minimumOpponentResponseMilliseconds: 250);
            try
            {
                await session.StartAsync(Settings(Side.White));
                var timer = System.Diagnostics.Stopwatch.StartNew();
                RulesChecks.Require(session.TryHumanMove(12, 28, false), "paced human move");
                await session.PendingWork;
                RulesChecks.Require(timer.Elapsed.TotalMilliseconds >= 240, "instant opponent respects minimum response time");
                RulesChecks.Equal(session.Game.History.Count, 2, "paced response applied once");
                RulesChecks.Equal(session.State, SessionState.PlayerTurn, "paced response returns human turn");
            }
            finally { await session.CloseAsync(); }

            ai = new ControlledOpponent();
            session = new GameSession(ai, minimumOpponentResponseMilliseconds: 500);
            try
            {
                await session.StartAsync(Settings(Side.Black));
                await WaitFor(() => ai.Completion != null);
                await Task.Delay(600);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                ai.Completion.SetResult("e2e4"); await session.PendingWork;
                RulesChecks.Require(timer.Elapsed.TotalMilliseconds < 400, "search time counts towards minimum; no extra delay after a slow search");
            }
            finally { await session.CloseAsync(); }
            log("PASS minimum opponent response time/slow search avoids extra wait");

            double time = 0;
            ai = new ControlledOpponent { ImmediateMove = "e7e5" };
            session = new GameSession(ai, () => time, minimumOpponentResponseMilliseconds: 5000);
            try
            {
                await session.StartAsync(Settings(Side.White));
                int calls = ai.Calls;
                RulesChecks.Require(session.TryHumanMove(12, 28, false), "human move before waiting undo");
                await WaitForChoice(ai, calls);
                RulesChecks.Require(!session.PendingWork.IsCompleted && !session.CanInteract, "chosen response remains pending during minimum wait");
                await CompletePromptly(session.UndoAsync(), "undo cancels response wait promptly");
                RulesChecks.Equal(session.Game.History.Count, 0, "waiting response cannot survive undo");

                calls = ai.Calls;
                RulesChecks.Require(session.TryHumanMove(12, 28, false), "human move before waiting pause");
                await WaitForChoice(ai, calls);
                Task pending = session.PendingWork; session.Pause();
                await CompletePromptly(pending, "pause cancels response wait promptly");
                RulesChecks.Equal(session.State, SessionState.Paused, "response wait stays paused");
                RulesChecks.Equal(session.Game.History.Count, 1, "pause prevents chosen reply");
                calls = ai.Calls; await session.ResumeAsync(); await WaitForChoice(ai, calls);
                await CompletePromptly(session.MenuAsync(), "menu cancels response wait promptly");
                RulesChecks.Require(session.Game == null, "menu discards waiting response");

                ai.ImmediateMove = "e2e4"; calls = ai.Calls;
                await session.StartAsync(Settings(Side.Black)); await WaitForChoice(ai, calls);
                await CompletePromptly(session.StartAsync(Settings(Side.White)), "restart cancels response wait promptly");
                RulesChecks.Equal(session.Game.History.Count, 0, "opening response cannot affect restarted game");

                ai.ImmediateMove = "e7e5"; calls = ai.Calls;
                RulesChecks.Require(session.TryHumanMove(12, 28, false), "human move before waiting flag");
                await WaitForChoice(ai, calls); pending = session.PendingWork;
                time += 61; session.Tick();
                await CompletePromptly(pending, "flag cancels response wait promptly");
                RulesChecks.Equal(session.Game.Result.Reason, EndReason.Time, "clock continues during response wait");
                RulesChecks.Equal(session.Game.History.Count, 1, "flag prevents chosen reply");

                await session.StartAsync(Settings(Side.White)); calls = ai.Calls;
                RulesChecks.Require(session.TryHumanMove(12, 28, false), "human move before waiting close");
                await WaitForChoice(ai, calls);
                await CompletePromptly(session.CloseAsync(), "close cancels response wait promptly");
                RulesChecks.Equal(session.Game.History.Count, 1, "close prevents chosen reply");
            }
            finally { await session.CloseAsync(); }
            log("PASS response wait cancellation on undo/pause/menu/restart/flag/close");
        }
    }
}
