using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace StockFishChess.Stockfish
{
    public sealed class StockfishEngine : IDisposable
    {
        private sealed class ResponseWaiter
        {
            internal Func<string, bool> Predicate;
            internal readonly TaskCompletionSource<string> Completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static readonly object OwnerLock = new object();
        private static StockfishEngine owner;
        private readonly SemaphoreSlim lifecycle = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim operations = new SemaphoreSlim(1, 1);
        private readonly object responses = new object();
        private readonly List<ResponseWaiter> waiters = new List<ResponseWaiter>();
        private CancellationTokenSource session;
        private Task reader;
        private volatile bool ready;
        private volatile bool disposed;
        private volatile bool searching;
        private bool nativeAvailable;
        private UciInfo latestInfo;
        private string commandError;

        public bool IsInitialized => ready;
        public bool IsSearching => searching;
        public string Version { get; private set; } = "Not initialized";
        public string LastError { get; private set; }
        public TimeSpan ResponseTimeout { get; set; } = TimeSpan.FromSeconds(10);
        public TimeSpan SearchTimeout { get; set; } = TimeSpan.FromSeconds(30);
        public int DroppedNativeInfoLines => ready ? StockfishNative.sf_output_dropped() : 0;

        // Events are delivered on the reader thread. Unity consumers must enqueue work for Update.
        public event Action<string> RawResponse;
        public event Action<UciInfo> AnalysisReceived;

        public async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            await lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                if (ready) return;
                await operations.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    if (session != null) await ShutdownCoreAsync().ConfigureAwait(false);
                    lock (OwnerLock)
                    {
                        if (owner != null && owner != this) throw new InvalidOperationException("Only one StockfishEngine may own the native engine.");
                        owner = this;
                    }
                    session = new CancellationTokenSource();
                    try
                    {
                        await Task.Run(() =>
                        {
                            if (StockfishNative.sf_abi_version() != 1) throw new InvalidOperationException("Unsupported Stockfish bridge ABI.");
                            nativeAvailable = true;
                            StockfishNative.Check(StockfishNative.sf_initialize());
                        }).ConfigureAwait(false);
                        ready = true;
                        CancellationToken readerToken = session.Token;
                        reader = Task.Factory.StartNew(() => ReadLoop(readerToken), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                        await ExchangeAsync("uci", "uciok", cancellationToken).ConfigureAwait(false);
                        await CommandReadyAsync("setoption name Threads value 1", cancellationToken).ConfigureAwait(false);
                        await CommandReadyAsync("setoption name Hash value 16", cancellationToken).ConfigureAwait(false);
                        LastError = null;
                    }
                    catch
                    {
                        await ShutdownCoreAsync().ConfigureAwait(false);
                        throw;
                    }
                }
                finally { operations.Release(); }
            }
            finally { lifecycle.Release(); }
        }

        public Task SetThreadsAsync(int threads, CancellationToken cancellationToken = default)
            => SetOptionAsync("Threads", threads.ToString(System.Globalization.CultureInfo.InvariantCulture), cancellationToken);
        public Task SetHashAsync(int megabytes, CancellationToken cancellationToken = default)
            => SetOptionAsync("Hash", megabytes.ToString(System.Globalization.CultureInfo.InvariantCulture), cancellationToken);

        public Task SetOptionAsync(string name, string value, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An option name is required.", nameof(name));
            return SendCommandAsync("setoption name " + name + (value == null ? "" : " value " + value), cancellationToken);
        }

        public Task SetPositionAsync(string fen, CancellationToken cancellationToken = default)
            => SetPositionAsync(fen, Array.Empty<string>(), cancellationToken);

        public Task SetPositionAsync(string fen, IEnumerable<string> moves, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(fen)) throw new ArgumentException("A FEN is required.", nameof(fen));
            return SendCommandAsync(PositionCommand("position fen " + fen, moves), cancellationToken);
        }

        public Task SetStartingPositionAsync(IEnumerable<string> moves = null, CancellationToken cancellationToken = default)
            => SendCommandAsync(PositionCommand("position startpos", moves), cancellationToken);

        public Task NewGameAsync(CancellationToken cancellationToken = default)
            => SendCommandAsync("ucinewgame", cancellationToken);

        public Task<SearchResult> GetBestMoveAsync(int moveTimeMilliseconds = 500, CancellationToken cancellationToken = default)
        {
            if (moveTimeMilliseconds < 1 || moveTimeMilliseconds > 86400000) throw new ArgumentOutOfRangeException(nameof(moveTimeMilliseconds));
            return SearchAsync("go movetime " + moveTimeMilliseconds, SearchTimeout, cancellationToken);
        }

        public Task<SearchResult> GetBestMoveAsync(SearchLimits limits, CancellationToken cancellationToken = default)
        {
            if (limits == null) throw new ArgumentNullException(nameof(limits));
            return SearchAsync(limits.Command(), SearchTimeout, cancellationToken);
        }

        public Task<SearchResult> SearchDepthAsync(int depth, CancellationToken cancellationToken = default)
        {
            if (depth < 1 || depth > 128) throw new ArgumentOutOfRangeException(nameof(depth));
            return SearchAsync("go depth " + depth, SearchTimeout, cancellationToken);
        }

        public Task<SearchResult> SearchInfiniteAsync(CancellationToken cancellationToken = default)
            => SearchAsync("go infinite", Timeout.InfiniteTimeSpan, cancellationToken);

        public void Stop()
        {
            if (ready) StockfishNative.Send("stop");
        }

        public async Task SendCommandAsync(string command, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(command)) throw new ArgumentException("A command is required.", nameof(command));
            command = command.Trim();
            if (command == "quit") { await ShutdownAsync().ConfigureAwait(false); return; }
            if (command == "stop") { Stop(); return; }
            if (command.StartsWith("go ", StringComparison.Ordinal))
            {
                await SearchAsync(command, command.Contains("infinite") ? Timeout.InfiniteTimeSpan : SearchTimeout, cancellationToken).ConfigureAwait(false);
                return;
            }
            await operations.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureReady();
                if (command == "uci") await ExchangeAsync(command, "uciok", cancellationToken).ConfigureAwait(false);
                else await CommandReadyAsync(command, cancellationToken).ConfigureAwait(false);
            }
            finally { operations.Release(); }
        }

        public async Task<string> WaitForResponseAsync(Func<string, bool> predicate, TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            EnsureReady();
            var waiter = AddWaiter(predicate);
            try { return await AwaitAsync(waiter.Completion.Task, timeout, cancellationToken).ConfigureAwait(false); }
            finally { RemoveWaiter(waiter); }
        }

        private async Task<SearchResult> SearchAsync(string command, TimeSpan timeout, CancellationToken cancellationToken)
        {
            await operations.WaitAsync(cancellationToken).ConfigureAwait(false);
            ResponseWaiter waiter = null;
            try
            {
                EnsureReady();
                cancellationToken.ThrowIfCancellationRequested();
                lock (responses) { latestInfo = null; commandError = null; }
                waiter = AddWaiter(line => line.StartsWith("bestmove ", StringComparison.Ordinal) || IsError(line));
                searching = true;
                var timer = Stopwatch.StartNew();
                StockfishNative.Send(command);
                string response;
                try { response = await AwaitAsync(waiter.Completion.Task, timeout, cancellationToken).ConfigureAwait(false); }
                catch (Exception ex) when (ex is OperationCanceledException || ex is TimeoutException)
                {
                    if (ready)
                    {
                        Stop();
                        try { await AwaitAsync(waiter.Completion.Task, TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(false); }
                        catch
                        {
                            ready = false;
                            await Task.Run(() => StockfishNative.Check(StockfishNative.sf_shutdown())).ConfigureAwait(false);
                        }
                    }
                    throw;
                }
                if (!UciParser.TryParseBestMove(response, out SearchResult result))
                    throw new InvalidOperationException(response);
                lock (responses) result.Analysis = latestInfo;
                result.Elapsed = timer.Elapsed;
                return result;
            }
            finally
            {
                searching = false;
                if (waiter != null) RemoveWaiter(waiter);
                operations.Release();
            }
        }

        private async Task CommandReadyAsync(string command, CancellationToken cancellationToken)
        {
            lock (responses) commandError = null;
            // An isready fence is always drained, including rejected commands, before the next operation.
            await ExchangeAsync(command == "isready" ? "isready" : command + "\nisready", "readyok", cancellationToken).ConfigureAwait(false);
            string failure;
            lock (responses) failure = commandError;
            if (failure != null) throw new InvalidOperationException(failure);
        }

        private async Task<string> ExchangeAsync(string commands, string expected, CancellationToken cancellationToken)
        {
            var waiter = AddWaiter(line => line == expected);
            try
            {
                foreach (string command in commands.Split('\n')) StockfishNative.Send(command);
                // Drain protocol fences even if a caller cancels. This prevents stale readyok/uciok reuse.
                string result = await AwaitAsync(waiter.Completion.Task, ResponseTimeout, CancellationToken.None).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
            catch (TimeoutException)
            {
                ready = false;
                session?.Cancel();
                throw;
            }
            finally { RemoveWaiter(waiter); }
        }

        private async Task<T> AwaitAsync<T>(Task<T> task, TimeSpan timeout, CancellationToken cancellationToken)
        {
            if (timeout != Timeout.InfiniteTimeSpan && timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
            CancellationToken sessionToken = session?.Token ?? new CancellationToken(true);
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, sessionToken))
            {
                Task delay = Task.Delay(timeout, linked.Token);
                Task finished = await Task.WhenAny(task, delay).ConfigureAwait(false);
                if (finished == task)
                {
                    linked.Cancel();
                    return await task.ConfigureAwait(false);
                }
                cancellationToken.ThrowIfCancellationRequested();
                sessionToken.ThrowIfCancellationRequested();
                throw new TimeoutException("Timed out waiting for Stockfish.");
            }
        }

        private ResponseWaiter AddWaiter(Func<string, bool> predicate)
        {
            var waiter = new ResponseWaiter { Predicate = predicate };
            lock (responses) waiters.Add(waiter);
            return waiter;
        }

        private void RemoveWaiter(ResponseWaiter waiter)
        {
            lock (responses) waiters.Remove(waiter);
        }

        private void ReadLoop(CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[8192];
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    int status = StockfishNative.sf_read_line(buffer, buffer.Length, out int required, 250);
                    if (status == 0) continue;
                    if (status == -2) { buffer = new byte[required]; continue; }
                    if (status < 0) break;
                    string line = Encoding.UTF8.GetString(buffer, 0, required - 1);
                    if (line.StartsWith("id name ", StringComparison.Ordinal)) Version = line.Substring(8);
                    UciParser.TryParseInfo(line, out UciInfo info);
                    lock (responses)
                    {
                        if (IsError(line)) { LastError = line; commandError = line; }
                        if (searching && info != null && (!info.MultiPv.HasValue || info.MultiPv == 1)
                            && (info.Centipawns.HasValue || info.Mate.HasValue)) latestInfo = info;
                        for (int i = waiters.Count - 1; i >= 0; i--)
                        {
                            var waiter = waiters[i];
                            try
                            {
                                if (!waiter.Predicate(line)) continue;
                                waiters.RemoveAt(i);
                                waiter.Completion.TrySetResult(line);
                            }
                            catch (Exception ex) { waiters.RemoveAt(i); waiter.Completion.TrySetException(ex); }
                        }
                    }
                    Publish(RawResponse, line);
                    if (info != null) Publish(AnalysisReceived, info);
                }
            }
            catch (Exception ex) { LastError = ex.Message; }
            finally
            {
                ready = false;
                FailWaiters(new InvalidOperationException(LastError ?? "Stockfish reader stopped."));
            }
        }

        private static void Publish<T>(Action<T> handlers, T value)
        {
            if (handlers == null) return;
            foreach (Action<T> handler in handlers.GetInvocationList())
                try { handler(value); } catch { /* A diagnostic subscriber cannot terminate the transport. */ }
        }

        private static bool IsError(string line) => line.StartsWith("info string error", StringComparison.Ordinal)
            || line.Contains("CRITICAL ERROR") || line.StartsWith("No such option:", StringComparison.Ordinal);

        private void FailWaiters(Exception exception)
        {
            lock (responses)
            {
                foreach (var waiter in waiters) waiter.Completion.TrySetException(exception);
                waiters.Clear();
            }
        }

        private static string PositionCommand(string prefix, IEnumerable<string> moves)
        {
            if (moves == null) return prefix;
            var result = new StringBuilder(prefix);
            bool first = true;
            foreach (string move in moves)
            {
                if (!UciParser.IsMove(move)) throw new ArgumentException("Invalid UCI move: " + move, nameof(moves));
                if (first) { result.Append(" moves"); first = false; }
                result.Append(' ').Append(move);
            }
            return result.ToString();
        }

        private void EnsureReady()
        {
            ThrowIfDisposed();
            if (!ready || session == null || session.IsCancellationRequested) throw new InvalidOperationException("Stockfish is not initialized.");
        }

        private void ThrowIfDisposed()
        {
            if (disposed) throw new ObjectDisposedException(nameof(StockfishEngine));
        }

        public async Task ShutdownAsync()
        {
            await lifecycle.WaitAsync().ConfigureAwait(false);
            try { await ShutdownCoreAsync().ConfigureAwait(false); }
            finally { lifecycle.Release(); }
        }

        private async Task ShutdownCoreAsync()
        {
            ready = false;
            session?.Cancel();
            bool owns;
            lock (OwnerLock) owns = owner == this;
            try
            {
                if (owns)
                {
                    if (nativeAvailable) await Task.Run(() => StockfishNative.Check(StockfishNative.sf_shutdown())).ConfigureAwait(false);
                    if (reader != null) await reader.ConfigureAwait(false);
                }
            }
            finally
            {
                lock (OwnerLock) if (owner == this) owner = null;
                nativeAvailable = false;
                FailWaiters(new OperationCanceledException("Stockfish shut down."));
                reader = null;
                searching = false;
                session?.Dispose();
                session = null;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ShutdownAsync().GetAwaiter().GetResult();
        }

        public static void ShutdownActiveEngine()
        {
            StockfishEngine current;
            lock (OwnerLock) current = owner;
            current?.ShutdownAsync().GetAwaiter().GetResult();
        }
    }
}
