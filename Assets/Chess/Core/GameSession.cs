using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace StockFishChess.Chess
{
    public enum SessionState { Configuration, Initializing, PlayerTurn, OpponentThinking, PromotionSelection, Paused, GameOver, Error }

    public sealed class OpponentRequest
    {
        public string InitialFen { get; }
        public string[] Moves { get; }
        public string CurrentFen { get; }
        public ClockSnapshot Clock { get; }
        public bool Unlimited { get; }
        public double Increment { get; }
        public OpponentRequest(ChessGame game, ChessClock clock)
        {
            InitialFen = game.InitialFen; Moves = game.UciHistory(); CurrentFen = game.Position.ToFen();
            Clock = clock.Snapshot(); Unlimited = clock.Unlimited; Increment = clock.IncrementSeconds;
        }
    }

    public interface IChessOpponent
    {
        Task PrepareAsync(DifficultyPreset preset, CancellationToken cancellationToken);
        Task SynchronizeAsync(OpponentRequest request, CancellationToken cancellationToken);
        Task<string> GetMoveAsync(OpponentRequest request, CancellationToken cancellationToken);
        Task ShutdownAsync();
    }

    public sealed class GameSession
    {
        private readonly IChessOpponent opponent;
        private readonly Func<double> timeSource;
        private readonly TimeSpan minimumOpponentResponseTime;
        private readonly SemaphoreSlim transitions = new SemaphoreSlim(1, 1);
        private readonly List<ClockSnapshot> clockHistory = new List<ClockSnapshot>();
        private CancellationTokenSource cancellation = new CancellationTokenSource();
        private Task work = Task.CompletedTask;
        private long generation;
        private bool closed, prepared;
        private Move? promotion;
        public ChessGame Game { get; private set; }
        public ChessClock Clock { get; private set; }
        public MatchSettings Settings { get; private set; }
        public SessionState State { get; private set; } = SessionState.Configuration;
        public Exception LastError { get; private set; }
        public Task PendingWork => work;
        public bool CanInteract => State == SessionState.PlayerTurn && Game != null && !Game.Result.IsOver && Game.Position.Turn == Settings.HumanSide;
        public event Action Changed;
        public event Action<MoveRecord> MovePlayed;

        public GameSession(IChessOpponent opponent, Func<double> timeSource = null, int minimumOpponentResponseMilliseconds = 0)
        {
            if (minimumOpponentResponseMilliseconds < 0) throw new ArgumentOutOfRangeException(nameof(minimumOpponentResponseMilliseconds));
            this.opponent = opponent ?? throw new ArgumentNullException(nameof(opponent)); this.timeSource = timeSource;
            minimumOpponentResponseTime = TimeSpan.FromMilliseconds(minimumOpponentResponseMilliseconds);
        }
        private void SetState(SessionState state) { State = state; Changed?.Invoke(); }
        private long Interrupt(SessionState next)
        {
            generation++; cancellation.Cancel(); Clock?.Pause(); promotion = null; SetState(next); return generation;
        }
        private async Task DrainAsync()
        {
            try { await work; } catch { }
        }
        private void NewCancellation()
        {
            cancellation.Dispose(); cancellation = new CancellationTokenSource();
        }

        public async Task StartAsync(MatchSettings settings)
        {
            if (closed) return;
            long id = Interrupt(SessionState.Initializing);
            await transitions.WaitAsync();
            try
            {
                await DrainAsync();
                if (id != generation || closed) return;
                NewCancellation(); Settings = settings; LastError = null; prepared = false;
                Game = new ChessGame(settings.StartingFen);
                Clock = new ChessClock(settings.StartingSeconds, settings.IncrementSeconds, timeSource);
                Clock.Start(Game.Position.Turn); Clock.Pause();
                clockHistory.Clear();
                work = opponent.PrepareAsync(settings.Difficulty, cancellation.Token);
                await work; prepared = true;
                if (id != generation || closed) return;
                Clock.Start(Game.Position.Turn); NextTurn();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (id == generation && !closed) Fail(ex); }
            finally { transitions.Release(); }
        }

        private void NextTurn()
        {
            if (Game.Result.IsOver) { End(); return; }
            if (Game.Position.Turn == Settings.HumanSide) { SetState(SessionState.PlayerTurn); return; }
            SetState(SessionState.OpponentThinking);
            work = ThinkAsync(generation, Game, Game.Revision, cancellation.Token);
        }

        private async Task ThinkAsync(long id, ChessGame game, int revision, CancellationToken token)
        {
            var responseTimer = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // Own the complete turn even when an injected opponent completes synchronously.
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                string text = await opponent.GetMoveAsync(new OpponentRequest(game, Clock), token);
                TimeSpan remaining = minimumOpponentResponseTime - responseTimer.Elapsed;
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining, token);
                if (token.IsCancellationRequested || id != generation || closed || Game != game || revision != game.Revision || State != SessionState.OpponentThinking) return;
                Tick();
                if (State != SessionState.OpponentThinking) return;
                if (!Move.TryParse(text, out Move move) || !game.Position.LegalMoves().Contains(move))
                    throw new InvalidOperationException("Stockfish returned an invalid or unexpected move: " + (text ?? "(no move)"));
                ExecuteMove(move);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (id == generation && !closed && !token.IsCancellationRequested) Fail(ex); }
        }

        public bool TryHumanMove(int from, int to, bool autoQueen)
        {
            if (!CanInteract || from == to || from < 0 || from > 63 || to < 0 || to > 63) return false;
            Tick(); if (!CanInteract) return false;
            foreach (Move move in Game.Position.LegalMoves())
            {
                if (move.From != from || move.To != to) continue;
                if (move.Promotion != PieceType.None)
                {
                    if (autoQueen) return ExecuteMove(new Move(from, to, PieceType.Queen));
                    promotion = move; SetState(SessionState.PromotionSelection); return true;
                }
                return ExecuteMove(move);
            }
            return false;
        }

        public bool Promote(PieceType type)
        {
            if (State != SessionState.PromotionSelection || !promotion.HasValue
                || (type != PieceType.Queen && type != PieceType.Rook && type != PieceType.Bishop && type != PieceType.Knight)) return false;
            Tick(); if (State != SessionState.PromotionSelection) return false;
            Move move = new Move(promotion.Value.From, promotion.Value.To, type); promotion = null;
            return ExecuteMove(move);
        }
        public void CancelPromotion()
        {
            if (State != SessionState.PromotionSelection) return;
            promotion = null; SetState(SessionState.PlayerTurn);
        }

        private bool ExecuteMove(Move move)
        {
            Tick(); if (Game.Result.IsOver || State == SessionState.Paused || State == SessionState.Error) return false;
            if (!Game.Position.LegalMoves().Contains(move)) return false;
            Side mover = Game.Position.Turn;
            ClockSnapshot before = Clock.TurnStart;
            if (!Clock.CompleteMove(mover)) { Game.Flag(mover); End(); return false; }
            if (!Game.TryPlay(move)) throw new InvalidOperationException("A validated move could not be applied.");
            clockHistory.Add(before);
            MovePlayed?.Invoke(Game.History[Game.History.Count - 1]);
            NextTurn(); return true;
        }

        public void Tick()
        {
            if (Game == null || Game.Result.IsOver || Clock == null || !Clock.Running) return;
            if (!Clock.Flagged) return;
            Game.Flag(Clock.Active); End();
        }
        private void End()
        {
            cancellation.Cancel(); Clock.Pause(); promotion = null; SetState(SessionState.GameOver);
        }
        private void Fail(Exception ex)
        {
            LastError = ex; cancellation.Cancel(); Clock?.Pause(); promotion = null; prepared = false; SetState(SessionState.Error);
        }

        public void Resign()
        {
            if (Game == null || Game.Result.IsOver || State == SessionState.Initializing || State == SessionState.Configuration) return;
            Tick(); if (Game.Result.IsOver) return;
            Game.Resign(Settings.HumanSide); End();
        }

        public bool ClaimDraw(Move? intended = null)
        {
            if (!CanInteract) return false;
            Tick(); if (!CanInteract || !Game.ClaimDraw(intended)) return false;
            End(); return true;
        }

        public async Task UndoAsync()
        {
            if (closed || Game == null || !Settings.AllowUndo || Game.History.Count == 0
                || State == SessionState.Initializing || State == SessionState.Configuration || State == SessionState.Paused) return;
            long id = Interrupt(SessionState.Initializing);
            await transitions.WaitAsync();
            try
            {
                await DrainAsync(); if (id != generation || closed) return;
                NewCancellation(); LastError = null;
                do
                {
                    if (!Game.Undo()) break;
                    ClockSnapshot snapshot = clockHistory[clockHistory.Count - 1];
                    clockHistory.RemoveAt(clockHistory.Count - 1); Clock.Restore(snapshot);
                } while (Game.History.Count > 0 && Game.Position.Turn != Settings.HumanSide);
                work = opponent.SynchronizeAsync(new OpponentRequest(Game, Clock), cancellation.Token);
                await work; if (id != generation || closed) return;
                Clock.Resume(); NextTurn();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (id == generation && !closed) Fail(ex); }
            finally { transitions.Release(); }
        }

        public async Task MenuAsync()
        {
            long id = Interrupt(SessionState.Configuration);
            await transitions.WaitAsync();
            try { await DrainAsync(); if (id == generation) { Game = null; Clock = null; Changed?.Invoke(); } }
            finally { transitions.Release(); }
        }

        public void Pause()
        {
            if (Game == null || Game.Result.IsOver || State == SessionState.Configuration || State == SessionState.Error || State == SessionState.Paused) return;
            Tick(); if (Game.Result.IsOver) return;
            Interrupt(SessionState.Paused);
        }
        public async Task ResumeAsync()
        {
            if (closed || State != SessionState.Paused) return;
            await RecoverAsync();
        }
        public async Task RetryAsync()
        {
            if (closed || State != SessionState.Error || Game == null) return;
            Interrupt(SessionState.Paused); await RecoverAsync();
        }
        private async Task RecoverAsync()
        {
            long id = generation;
            await transitions.WaitAsync();
            try
            {
                try { await DrainAsync(); } catch { prepared = false; }
                if (id != generation || closed || State != SessionState.Paused) return;
                NewCancellation(); LastError = null;
                if (!prepared) { work = opponent.PrepareAsync(Settings.Difficulty, cancellation.Token); await work; prepared = true; }
                if (id != generation || closed) return;
                Clock.Resume(); NextTurn();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (id == generation && !closed) Fail(ex); }
            finally { transitions.Release(); }
        }

        public async Task CloseAsync()
        {
            if (closed) return;
            closed = true; Interrupt(SessionState.Configuration);
            await transitions.WaitAsync();
            try { try { await DrainAsync(); } catch { } await opponent.ShutdownAsync(); }
            finally { cancellation.Dispose(); transitions.Release(); }
        }
    }
}
