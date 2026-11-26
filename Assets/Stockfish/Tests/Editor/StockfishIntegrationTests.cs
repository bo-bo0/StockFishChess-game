using System;
using System.Collections;
using UnityEditor;
using UnityEngine.TestTools;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace StockFishChess.Stockfish.Tests
{
    public sealed class StockfishIntegrationTests
    {
        private static async Task ExpectAsync<T>(Func<Task> action) where T : Exception
        {
            try { await action(); }
            catch (T) { return; }
            Assert.Fail("Expected " + typeof(T).Name);
        }

        [Test]
        public void ParsesReorderedAndPartialInfo()
        {
            Assert.That(UciParser.TryParseInfo("info pv e2e4 e7e5 nps 1024 score cp -32 multipv 2 depth 10 nodes 12345 seldepth 14 time 80", out UciInfo info), Is.True);
            Assert.That(info.Depth, Is.EqualTo(10)); Assert.That(info.SelectiveDepth, Is.EqualTo(14));
            Assert.That(info.Centipawns, Is.EqualTo(-32)); Assert.That(info.MultiPv, Is.EqualTo(2));
            Assert.That(info.Nodes, Is.EqualTo(12345)); Assert.That(info.NodesPerSecond, Is.EqualTo(1024));
            Assert.That(info.TimeMilliseconds, Is.EqualTo(80)); Assert.That(info.PrincipalVariation, Is.EqualTo("e2e4 e7e5"));
            Assert.That(UciParser.TryParseInfo("info score mate -2 depth broken", out info), Is.True);
            Assert.That(info.Mate, Is.EqualTo(-2)); Assert.That(info.Depth, Is.Null);
            Assert.That(UciParser.TryParseBestMove("bestmove (none)", out SearchResult result), Is.True);
            Assert.That(result.HasLegalMove, Is.False);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator RepeatedPlaySessionsWithoutDomainReload()
        {
            bool wasEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            EnterPlayModeOptions oldOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            try
            {
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    yield return new EnterPlayMode(false);
                    using (var engine = new StockfishEngine())
                    {
                        Task initialization = engine.InitializeAsync();
                        while (!initialization.IsCompleted) yield return null;
                        Assert.That(initialization.IsFaulted, Is.False, initialization.Exception?.ToString());
                        Task<SearchResult> search = engine.SearchInfiniteAsync();
                        yield return null;
                        yield return new ExitPlayMode();
                        Assert.That(engine.IsInitialized, Is.False, "Play Mode exit did not release native ownership.");
                        while (!search.IsCompleted) yield return null;
                        if (search.IsFaulted) _ = search.Exception;
                    }
                }
            }
            finally
            {
                EditorSettings.enterPlayModeOptionsEnabled = wasEnabled;
                EditorSettings.enterPlayModeOptions = oldOptions;
            }
        }

        [Test, Timeout(90000)]
        public async Task ActualEngineLifecycleSearchAndSimulation()
        {
            using (var engine = new StockfishEngine())
            {
                bool networkSeen = false;
                engine.RawResponse += line => { if (line.Contains("NNUE evaluation using")) networkSeen = true; };
                await engine.InitializeAsync();
                Assert.That(engine.Version, Does.StartWith("Stockfish 19"));
                await engine.SetThreadsAsync(2); await engine.SetHashAsync(32);
                await engine.SetStartingPositionAsync(new[] { "e2e4", "e7e5" });
                var result = await engine.SearchDepthAsync(10);
                Assert.That(result.HasLegalMove, Is.True); Assert.That(result.Analysis.Depth, Is.EqualTo(10));
                Assert.That(networkSeen, Is.True);
                await engine.SetPositionAsync("7k/8/5K2/6Q1/8/8/8/8 b - - 0 1");
                Assert.That((await engine.GetBestMoveAsync(50)).BestMove, Is.EqualTo("h8h7"));
                await engine.SetPositionAsync("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1");
                Assert.That((await engine.SearchDepthAsync(2)).HasLegalMove, Is.False);
                await engine.SetStartingPositionAsync();
                using (var cancellation = new CancellationTokenSource(50))
                    await ExpectAsync<OperationCanceledException>(async () => await engine.SearchInfiniteAsync(cancellation.Token));
                engine.SearchTimeout = TimeSpan.FromMilliseconds(20);
                await ExpectAsync<TimeoutException>(async () => await engine.SearchDepthAsync(100));
                engine.SearchTimeout = TimeSpan.FromSeconds(30);
                await ExpectAsync<InvalidOperationException>(() => engine.SendCommandAsync("unknown_command"));
                var simulator = new StockfishSimulator(engine);
                var summary = await simulator.RunAsync(new SimulationSettings { Depth = 3, MaxHalfMoves = 20, Simulations = 2 });
                Assert.That(summary.TotalHalfMoves, Is.EqualTo(40));
                await engine.ShutdownAsync(); await engine.InitializeAsync();
                Assert.That((await engine.GetBestMoveAsync(20)).HasLegalMove, Is.True);
            }
        }
    }
}
