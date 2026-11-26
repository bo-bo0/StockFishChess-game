using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using StockFishChess.Stockfish;

internal static class Program
{
    private static readonly List<string> Checks = new List<string>();
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pass(string name) { Checks.Add(name); Console.WriteLine("PASS " + name); }
    private static async Task Throws<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }

    private static async Task Main()
    {
        Require(UciParser.TryParseInfo("info nodes 123 pv e2e4 e7e5 score mate -3 nps 456 depth 10 time 500 multipv 2 seldepth 17", out var info), "parse info");
        Require(info.Nodes == 123 && info.PrincipalVariation == "e2e4 e7e5" && info.Mate == -3 && info.Depth == 10
            && info.TimeMilliseconds == 500 && info.MultiPv == 2 && info.SelectiveDepth == 17 && info.NodesPerSecond == 456, "unordered fields");
        Require(UciParser.TryParseInfo("info depth nope score cp 32 upperbound nps 18446744073709551615 time garbage", out info)
            && !info.Depth.HasValue && info.Centipawns == 32 && info.UpperBound && !info.TimeMilliseconds.HasValue, "partial/malformed info");
        Require(UciParser.TryParseBestMove("bestmove e2e4 ponder e7e5", out var best) && best.HasLegalMove && best.Ponder == "e7e5", "bestmove");
        Require(UciParser.TryParseBestMove("bestmove (none)", out best) && !best.HasLegalMove, "terminal bestmove");
        Require(!UciParser.TryParseInfo("info string depth 999", out info), "info string is not analysis");
        Pass("parser: reordered, partial, malformed, cp/mate, ponder, PV, terminal");

        using var engine = new StockfishEngine();
        int rawLines = 0, networkLines = 0;
        engine.RawResponse += line => { Interlocked.Increment(ref rawLines); if (line.Contains("NNUE evaluation using")) Interlocked.Increment(ref networkLines); };
        engine.RawResponse += _ => throw new Exception("diagnostic listener failure");
        await engine.InitializeAsync();
        Require(engine.IsInitialized && engine.Version.StartsWith("Stockfish 19"), "initialize/version");
        await engine.SetThreadsAsync(2);
        await engine.SetHashAsync(32);
        await engine.NewGameAsync();
        using (var other = new StockfishEngine()) await Throws<InvalidOperationException>(() => other.InitializeAsync());
        Pass("P/Invoke handshake/options/version/exclusive ownership/subscriber isolation");

        await engine.SetStartingPositionAsync(new[] { "e2e4", "e7e5" });
        var result = await engine.SearchDepthAsync(10);
        Require(result.HasLegalMove && result.Analysis?.Depth == 10, "depth search");
        await engine.SetPositionAsync("7k/8/5K2/6Q1/8/8/8/8 b - - 0 1");
        result = await engine.GetBestMoveAsync(50);
        Require(result.BestMove == "h8h7", "single move");
        await engine.SetPositionAsync("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1");
        result = await engine.SearchDepthAsync(3);
        Require(!result.HasLegalMove && result.Analysis?.Mate == 0, "checkmate");
        Pass("managed search/position moves/FEN/single move/checkmate");

        await engine.SetStartingPositionAsync();
        await Throws<TimeoutException>(() => engine.WaitForResponseAsync(line => line == "will-never-match", TimeSpan.FromMilliseconds(30)));
        using (var cancellation = new CancellationTokenSource(30))
            await Throws<OperationCanceledException>(() => engine.WaitForResponseAsync(_ => false, TimeSpan.FromSeconds(5), cancellation.Token));
        var rawWait = engine.WaitForResponseAsync(line => line == "readyok", TimeSpan.FromSeconds(5));
        await engine.SendCommandAsync("isready");
        Require(await rawWait == "readyok", "raw waiter");
        Pass("raw responses/waiter registration/timeout/cancellation");

        using (var cancellation = new CancellationTokenSource())
        {
            var search = engine.SearchInfiniteAsync(cancellation.Token);
            await Task.Delay(50);
            cancellation.Cancel();
            await Throws<OperationCanceledException>(async () => await search);
        }
        engine.SearchTimeout = TimeSpan.FromMilliseconds(30);
        await Throws<TimeoutException>(async () => await engine.SearchDepthAsync(100));
        engine.SearchTimeout = TimeSpan.FromSeconds(30);
        result = await engine.GetBestMoveAsync(50);
        Require(result.HasLegalMove, "search after cancel/timeout");
        var infinite = engine.SearchInfiniteAsync();
        await Task.Delay(50); engine.Stop();
        Require((await infinite).HasLegalMove, "stop infinite");
        Pass("search cancellation interrupts native engine/timeout drains bestmove/infinite stop/recovery");

        await Throws<InvalidOperationException>(() => engine.SendCommandAsync("unknown_command"));
        await Throws<InvalidOperationException>(() => engine.SetPositionAsync("invalid"));
        await engine.SetStartingPositionAsync();
        await Throws<InvalidOperationException>(() => engine.SetThreadsAsync(1000));
        await Throws<InvalidOperationException>(() => engine.SendCommandAsync("go depth nope"));
        var first = engine.GetBestMoveAsync(30);
        var second = engine.SearchDepthAsync(3);
        Require((await first).HasLegalMove && (await second).HasLegalMove, "serialized searches");
        Pass("invalid commands and FEN recover/queued incompatible searches serialize");

        var simulator = new StockfishSimulator(engine);
        var summary = await simulator.RunAsync(new SimulationSettings { Depth = 3, MaxHalfMoves = 40, Simulations = 2 });
        Require(summary.TotalHalfMoves == 80 && summary.CompletedSimulations == 2 && summary.HalfMoves == 40
            && summary.AverageSearchMilliseconds > 0 && summary.LatestSearch.Analysis.Nodes.HasValue, "simulation");
        using (var cancellation = new CancellationTokenSource(50))
            await Throws<OperationCanceledException>(() => simulator.RunAsync(new SimulationSettings { MaxHalfMoves = 100 }, cancellation.Token));
        summary = await simulator.RunAsync(new SimulationSettings { Depth = 2, MaxHalfMoves = 3 });
        Require(summary.HalfMoves == 3, "restart simulation");
        summary = await simulator.RunAsync(new SimulationSettings { StartingFen = "7k/6Q1/6K1/8/8/8/8/8 b - - 0 1", Depth = 2 });
        Require(summary.HalfMoves == 0 && summary.State.Contains("no legal moves"), "terminal simulation");
        Pass("simulator: 2x40 plies/statistics/cancellation/restart/terminal stop");

        infinite = engine.SearchInfiniteAsync();
        await Task.Delay(30);
        await engine.ShutdownAsync();
        try { await infinite; } catch (Exception ex) when (ex is OperationCanceledException || ex is InvalidOperationException) { }
        for (int i = 0; i < 5; i++)
        {
            await engine.InitializeAsync();
            await engine.SetStartingPositionAsync();
            Require((await engine.GetBestMoveAsync(10)).HasLegalMove, "reinitialize");
            await engine.SendCommandAsync("quit");
        }
        Require(!engine.IsInitialized && rawLines > 100 && networkLines > 0, "shutdown and NNUE");
        Pass("shutdown during search/reinitialize/5 managed lifecycle cycles/NNUE output");
        Console.WriteLine($"All {Checks.Count} managed integration groups passed; raw lines={rawLines}, NNUE lines={networkLines}.");
    }
}
