using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace StockFishChess.Stockfish
{
    public sealed class SimulationSettings
    {
        public int MoveTimeMilliseconds { get; set; } = 500;
        public int Depth { get; set; }
        public int MaxHalfMoves { get; set; } = 200;
        public int Simulations { get; set; } = 1;
        public string StartingFen { get; set; }
        public int Threads { get; set; } = 1;
        public int HashMegabytes { get; set; } = 16;
    }

    public sealed class SimulationStatus
    {
        public int CompletedSimulations { get; internal set; }
        public int HalfMoves { get; internal set; }
        public int TotalHalfMoves { get; internal set; }
        public string Moves { get; internal set; } = "";
        public string LatestMove { get; internal set; } = "";
        public SearchResult LatestSearch { get; internal set; }
        public double AverageSearchMilliseconds { get; internal set; }
        public string State { get; internal set; } = "Idle";
        public string Error { get; internal set; }
    }

    public sealed class StockfishSimulator
    {
        private readonly StockfishEngine engine;
        private int running;
        private SimulationStatus status = new SimulationStatus();
        public SimulationStatus Status => Volatile.Read(ref status);
        public bool IsRunning => Volatile.Read(ref running) != 0;

        public StockfishSimulator(StockfishEngine engine) { this.engine = engine ?? throw new ArgumentNullException(nameof(engine)); }

        public async Task<SimulationStatus> RunAsync(SimulationSettings settings, CancellationToken cancellationToken = default)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            int count = settings.Simulations, maxPlies = settings.MaxHalfMoves, depth = settings.Depth;
            int moveTime = settings.MoveTimeMilliseconds, threads = settings.Threads, hash = settings.HashMegabytes;
            string fen = settings.StartingFen;
            if (count < 1 || count > 10000 || maxPlies < 1 || maxPlies > 10000 || depth < 0 || depth > 128
                || moveTime < 1 || moveTime > 86400000 || threads < 1 || threads > 32 || hash < 1 || hash > 256)
                throw new ArgumentOutOfRangeException(nameof(settings));
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0) throw new InvalidOperationException("A simulation is already running.");
            var moves = new List<string>();
            int completed = 0, total = 0;
            double totalMilliseconds = 0;
            SearchResult latest = null;
            void Update(string state, string error = null)
            {
                Volatile.Write(ref status, new SimulationStatus
                {
                    CompletedSimulations = completed, HalfMoves = moves.Count, TotalHalfMoves = total,
                    Moves = string.Join(" ", moves), LatestMove = latest?.BestMove ?? "", LatestSearch = latest,
                    AverageSearchMilliseconds = total == 0 ? 0 : totalMilliseconds / total, State = state, Error = error
                });
            }
            try
            {
                Update("Initializing");
                await engine.InitializeAsync(cancellationToken).ConfigureAwait(false);
                await engine.SetThreadsAsync(threads, cancellationToken).ConfigureAwait(false);
                await engine.SetHashAsync(hash, cancellationToken).ConfigureAwait(false);
                for (int game = 0; game < count; game++)
                {
                    moves.Clear(); latest = null;
                    await engine.NewGameAsync(cancellationToken).ConfigureAwait(false);
                    for (int ply = 0; ply < maxPlies; ply++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        Update("Searching");
                        if (string.IsNullOrWhiteSpace(fen)) await engine.SetStartingPositionAsync(moves, cancellationToken).ConfigureAwait(false);
                        else await engine.SetPositionAsync(fen, moves, cancellationToken).ConfigureAwait(false);
                        latest = depth > 0 ? await engine.SearchDepthAsync(depth, cancellationToken).ConfigureAwait(false)
                            : await engine.GetBestMoveAsync(moveTime, cancellationToken).ConfigureAwait(false);
                        if (!latest.HasLegalMove) { Update("No legal moves"); break; }
                        moves.Add(latest.BestMove); total++; totalMilliseconds += latest.Elapsed.TotalMilliseconds;
                        Update(moves.Count == maxPlies ? "Move limit reached" : "Running");
                    }
                    completed++;
                }
                Update(latest != null && !latest.HasLegalMove ? "Completed: no legal moves" : "Completed: move limit reached");
                return Status;
            }
            catch (OperationCanceledException) { Update("Stopped"); throw; }
            catch (Exception ex) { Update("Error", ex.Message); throw; }
            finally { Interlocked.Exchange(ref running, 0); }
        }
    }
}
