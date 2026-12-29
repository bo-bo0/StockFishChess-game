using System;
using System.Diagnostics;

namespace StockFishChess.Chess
{
    public readonly struct ClockSnapshot
    {
        public readonly double White, Black;
        public readonly Side Active;
        public ClockSnapshot(double white, double black, Side active) { White = white; Black = black; Active = active; }
    }

    public sealed class ChessClock
    {
        private readonly Func<double> now;
        private readonly double increment;
        private readonly double[] remaining;
        private double lastTime;
        public bool Unlimited { get; }
        public bool Running { get; private set; }
        public Side Active { get; private set; }
        public double IncrementSeconds => increment;
        public ClockSnapshot TurnStart { get; private set; }

        public ChessClock(double seconds, double incrementSeconds = 0, Func<double> timeSource = null)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0 || seconds > 86400
                || double.IsNaN(incrementSeconds) || double.IsInfinity(incrementSeconds) || incrementSeconds < 0 || incrementSeconds > 600)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            now = timeSource ?? (() => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency);
            Unlimited = seconds == 0; increment = incrementSeconds; remaining = new[] { seconds, seconds };
        }

        public void Start(Side side)
        {
            Active = side; lastTime = now(); Running = true; TurnStart = Snapshot();
        }
        public void Tick()
        {
            double current = now();
            if (Running && !Unlimited) remaining[(int)Active] = Math.Max(0, remaining[(int)Active] - Math.Max(0, current - lastTime));
            lastTime = current;
        }
        public double Remaining(Side side) { Tick(); return remaining[(int)side]; }
        public bool Flagged { get { Tick(); return !Unlimited && remaining[(int)Active] <= 0; } }
        public bool CompleteMove(Side mover)
        {
            if (!Running || Active != mover) return false;
            Tick();
            if (Flagged) return false;
            if (!Unlimited) remaining[(int)mover] += increment;
            Active = mover.Opposite(); lastTime = now(); TurnStart = Snapshot();
            return true;
        }
        public void Pause() { Tick(); Running = false; }
        public void Resume() { lastTime = now(); Running = true; }
        public ClockSnapshot Snapshot() { Tick(); return new ClockSnapshot(remaining[0], remaining[1], Active); }
        public void Restore(ClockSnapshot snapshot)
        {
            remaining[0] = snapshot.White; remaining[1] = snapshot.Black; Active = snapshot.Active;
            lastTime = now(); TurnStart = snapshot;
        }
    }
}
