using System;

namespace StockFishChess.Chess
{
    public sealed class MatchAdSchedule
    {
        private ChessGame game;
        private double elapsed, lastTime;
        private bool running, started, counted;
        public int MatchesUntilAd { get; private set; }
        public bool AdDue => MatchesUntilAd == 0;

        public MatchAdSchedule(int matchesUntilAd = 3)
        {
            if (matchesUntilAd < 0 || matchesUntilAd > 3) throw new ArgumentOutOfRangeException(nameof(matchesUntilAd));
            MatchesUntilAd = matchesUntilAd;
        }

        public bool Observe(ChessGame currentGame, SessionState state, double now)
        {
            if (game != currentGame)
            {
                game = currentGame; elapsed = 0; running = started = counted = false;
            }
            if (running) elapsed += Math.Max(0, now - lastTime);
            lastTime = now;
            running = game != null && (state == SessionState.PlayerTurn || state == SessionState.OpponentThinking || state == SessionState.PromotionSelection);
            started |= running;
            if (game == null || !started || counted || state != SessionState.GameOver || !game.Result.IsOver) return false;

            counted = true;
            MatchesUntilAd = Math.Max(0, MatchesUntilAd - 1);
            if (elapsed >= 15 * 60) MatchesUntilAd = 0;
            else if (elapsed >= 8 * 60) MatchesUntilAd = Math.Min(MatchesUntilAd, 1);
            return true;
        }

        public void AdShown() => MatchesUntilAd = 3;
    }
}
