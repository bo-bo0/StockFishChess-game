using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using StockFishChess.Stockfish;

namespace StockFishChess.Chess
{
    [Serializable]
    public sealed class EngineResources
    {
        public int Threads = 1;
        public int HashMegabytes = 16;
        public int SafetyMilliseconds = 100;
        public int MaximumThinkMilliseconds = 2000;
        public int SearchTimeoutSeconds = 10;
    }

    public sealed class StockfishOpponent : IChessOpponent
    {
        private readonly StockfishEngine engine;
        private readonly EngineResources resources;
        private readonly SemaphoreSlim transaction = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, string> advertised = new Dictionary<string, string>();
        private readonly Random random = new Random();
        private DifficultyPreset difficulty;
        private readonly bool ownsEngine;
        public StockfishEngine Engine => engine;

        public StockfishOpponent(EngineResources resources, StockfishEngine sharedEngine = null)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            engine = sharedEngine ?? new StockfishEngine(); ownsEngine = sharedEngine == null;
            engine.RawResponse += ObserveOption;
        }

        private void ObserveOption(string line)
        {
            if (!line.StartsWith("option name ", StringComparison.Ordinal)) return;
            int type = line.IndexOf(" type ", StringComparison.Ordinal);
            if (type > 12) lock (advertised) advertised[line.Substring(12, type - 12)] = line;
        }
        private void CheckRange(string name, int value)
        {
            string line;
            lock (advertised) if (!advertised.TryGetValue(name, out line)) throw new NotSupportedException("Engine lacks " + name);
            string[] tokens = line.Split(' ');
            int minimum = Array.IndexOf(tokens, "min"), maximum = Array.IndexOf(tokens, "max");
            if (minimum < 0 || maximum < 0 || !int.TryParse(tokens[minimum + 1], out int min) || !int.TryParse(tokens[maximum + 1], out int max) || value < min || value > max)
                throw new ArgumentOutOfRangeException(name, "Difficulty value is outside the engine's advertised range.");
        }

        public async Task PrepareAsync(DifficultyPreset preset, CancellationToken cancellationToken)
        {
            await transaction.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (resources.Threads < 1 || resources.Threads > 32 || resources.HashMegabytes < 1 || resources.HashMegabytes > 256
                    || resources.SafetyMilliseconds < 10 || resources.MaximumThinkMilliseconds < 1 || resources.MaximumThinkMilliseconds > 30000
                    || resources.SearchTimeoutSeconds < 1 || resources.SearchTimeoutSeconds > 120)
                    throw new ArgumentOutOfRangeException(nameof(resources));
                if (preset == null || preset.ThinkMilliseconds < 1 || preset.DepthLimit < 0 || preset.DepthLimit > 128
                    || preset.CandidateCount < 1 || preset.CandidateCount > 16 || preset.WeakerCandidateChance < 0 || preset.WeakerCandidateChance > 1)
                    throw new ArgumentOutOfRangeException(nameof(preset));
                await engine.InitializeAsync(cancellationToken).ConfigureAwait(false);
                bool needOptions; lock (advertised) needOptions = advertised.Count == 0;
                if (needOptions) await engine.SendCommandAsync("uci", cancellationToken).ConfigureAwait(false);
                CheckRange("Skill Level", preset.Mode == StrengthMode.Skill ? preset.Skill : 20);
                if (preset.Mode == StrengthMode.Elo) CheckRange("UCI_Elo", preset.Elo);
                await engine.SetThreadsAsync(resources.Threads, cancellationToken).ConfigureAwait(false);
                await engine.SetHashAsync(resources.HashMegabytes, cancellationToken).ConfigureAwait(false);
                await Option("UCI_Chess960", "false", cancellationToken).ConfigureAwait(false);
                await Option("Ponder", "false", cancellationToken).ConfigureAwait(false);
                await Option("UCI_LimitStrength", "false", cancellationToken).ConfigureAwait(false);
                await Option("Skill Level", Number(preset.Mode == StrengthMode.Skill ? preset.Skill : 20), cancellationToken).ConfigureAwait(false);
                if (preset.Mode == StrengthMode.Elo)
                {
                    await Option("UCI_Elo", Number(preset.Elo), cancellationToken).ConfigureAwait(false);
                    await Option("UCI_LimitStrength", "true", cancellationToken).ConfigureAwait(false);
                }
                await Option("MultiPV", Number(preset.Mode == StrengthMode.BeginnerCandidates ? preset.CandidateCount : 1), cancellationToken).ConfigureAwait(false);
                await Option("Move Overhead", Number(Math.Min(5000, resources.SafetyMilliseconds)), cancellationToken).ConfigureAwait(false);
                engine.SearchTimeout = TimeSpan.FromSeconds(resources.SearchTimeoutSeconds);
                await engine.NewGameAsync(cancellationToken).ConfigureAwait(false);
                difficulty = preset.Copy();
            }
            finally { transaction.Release(); }
        }

        private Task Option(string name, string value, CancellationToken token) => engine.SetOptionAsync(name, value, token);
        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        private Task SynchronizeCore(OpponentRequest request, CancellationToken token) => request.InitialFen == Position.StartingFen
            ? engine.SetStartingPositionAsync(request.Moves, token) : engine.SetPositionAsync(request.InitialFen, request.Moves, token);

        public async Task SynchronizeAsync(OpponentRequest request, CancellationToken cancellationToken)
        {
            await transaction.WaitAsync(cancellationToken).ConfigureAwait(false);
            try { await SynchronizeCore(request, cancellationToken).ConfigureAwait(false); }
            finally { transaction.Release(); }
        }

        public async Task<string> GetMoveAsync(OpponentRequest request, CancellationToken cancellationToken)
        {
            await transaction.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (difficulty == null) throw new InvalidOperationException("Prepare the opponent before playing.");
                var timer = System.Diagnostics.Stopwatch.StartNew();
                Position position = Position.FromFen(request.CurrentFen);
                List<Move> legal = position.LegalMoves();
                if (legal.Count == 0) return null;
                await SynchronizeCore(request, cancellationToken).ConfigureAwait(false);
                double elapsed = timer.Elapsed.TotalMilliseconds;
                int think = Math.Min(difficulty.ThinkMilliseconds, resources.MaximumThinkMilliseconds);
                var limits = new SearchLimits { MoveTimeMilliseconds = think, Depth = difficulty.DepthLimit };
                if (!request.Unlimited)
                {
                    int white = Milliseconds(request.Clock.White * 1000 - (position.Turn == Side.White ? elapsed : 0));
                    int black = Milliseconds(request.Clock.Black * 1000 - (position.Turn == Side.Black ? elapsed : 0));
                    int active = position.Turn == Side.White ? white : black;
                    int available = Math.Max(1, active - resources.SafetyMilliseconds);
                    limits.MoveTimeMilliseconds = Math.Max(1, Math.Min(think, Math.Min(available, (int)Math.Max(1, active / 25d + request.Increment * 500))));
                    limits.WhiteTimeMilliseconds = white; limits.BlackTimeMilliseconds = black;
                    limits.WhiteIncrementMilliseconds = limits.BlackIncrementMilliseconds = Milliseconds(request.Increment * 1000, true);
                }
                var candidates = new Dictionary<int, UciInfo>();
                void Observe(UciInfo info)
                {
                    if (!info.MultiPv.HasValue || string.IsNullOrEmpty(info.PrincipalVariation)) return;
                    lock (candidates) candidates[info.MultiPv.Value] = info;
                }
                bool beginner = difficulty.Mode == StrengthMode.BeginnerCandidates;
                if (beginner) engine.AnalysisReceived += Observe;
                SearchResult result;
                try { result = await engine.GetBestMoveAsync(limits, cancellationToken).ConfigureAwait(false); }
                finally { if (beginner) engine.AnalysisReceived -= Observe; }
                cancellationToken.ThrowIfCancellationRequested();
                string chosen = result.BestMove;
                if (beginner && random.NextDouble() < difficulty.WeakerCandidateChance)
                {
                    string[] options;
                    lock (candidates) options = candidates.OrderBy(pair => pair.Key).Select(pair => pair.Value.PrincipalVariation.Split(' ')[0])
                        .Where(text => Move.TryParse(text, out Move move) && legal.Contains(move)).Distinct().ToArray();
                    if (options.Length > 1) chosen = options[random.Next(options.Length / 2, options.Length)];
                }
                if (!Move.TryParse(chosen, out Move selected) || !legal.Contains(selected))
                    throw new InvalidOperationException("Engine returned no valid move for a playable position: " + result.Raw);
                return chosen;
            }
            finally { transaction.Release(); }
        }

        private static int Milliseconds(double value, bool allowZero = false) => (int)Math.Max(allowZero ? 0 : 1, Math.Min(int.MaxValue, value));

        public async Task ShutdownAsync()
        {
            await transaction.WaitAsync().ConfigureAwait(false);
            try
            {
                engine.RawResponse -= ObserveOption;
                if (ownsEngine) await engine.ShutdownAsync().ConfigureAwait(false);
            }
            finally { transaction.Release(); }
        }
    }
}
