using System;
using NUnit.Framework;

namespace StockFishChess.Chess.Tests
{
    public sealed class MatchAdScheduleTests
    {
        private static bool Finish(MatchAdSchedule schedule, double seconds, ref double now)
        {
            var game = new ChessGame();
            schedule.Observe(game, SessionState.PlayerTurn, now);
            now += seconds;
            game.Resign(Side.White);
            return schedule.Observe(game, SessionState.GameOver, now);
        }

        [TestCase(0, 2)]
        [TestCase(479.999, 2)]
        [TestCase(480, 1)]
        [TestCase(899.999, 1)]
        [TestCase(900, 0)]
        [TestCase(3600, 0)]
        public void DurationThresholds(double seconds, int remaining)
        {
            var schedule = new MatchAdSchedule();
            double now = 0;
            Assert.That(Finish(schedule, seconds, ref now), Is.True);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(remaining));
        }

        [Test]
        public void ShortMatchesShowEveryThirdCompletedMatch()
        {
            var schedule = new MatchAdSchedule();
            double now = 0;
            for (int cycle = 0; cycle < 2; cycle++)
            {
                for (int match = 1; match <= 3; match++)
                {
                    Finish(schedule, 60, ref now);
                    Assert.That(schedule.AdDue, Is.EqualTo(match == 3));
                }
                schedule.AdShown();
                Assert.That(schedule.MatchesUntilAd, Is.EqualTo(3));
            }
        }

        [TestCase(0)]
        [TestCase(479)]
        [TestCase(480)]
        [TestCase(900)]
        public void MediumMatchMakesAdDueAtTheNextMatchEnd(double nextDuration)
        {
            var schedule = new MatchAdSchedule();
            double now = 0;
            Finish(schedule, 480, ref now);
            Assert.That(schedule.AdDue, Is.False);
            Finish(schedule, nextDuration, ref now);
            Assert.That(schedule.AdDue, Is.True);
        }

        [Test]
        public void MediumMatchDoesNotPostponeAnEarlierDueAd()
        {
            var schedule = new MatchAdSchedule();
            double now = 0;
            Finish(schedule, 60, ref now);
            Finish(schedule, 60, ref now);
            Finish(schedule, 480, ref now);
            Assert.That(schedule.AdDue, Is.True);
        }

        [Test]
        public void LongMatchPreemptsTheShortMatchCycle()
        {
            var schedule = new MatchAdSchedule();
            double now = 0;
            Finish(schedule, 60, ref now);
            Finish(schedule, 900, ref now);
            Assert.That(schedule.AdDue, Is.True);
        }

        [Test]
        public void UnavailableOrFailedAdRemainsDueUntilOneOpens()
        {
            var schedule = new MatchAdSchedule();
            double now = 0;
            Finish(schedule, 900, ref now);
            Finish(schedule, 30, ref now);
            Finish(schedule, 480, ref now);
            Assert.That(schedule.AdDue, Is.True);
            schedule.AdShown();
            Finish(schedule, 30, ref now);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(2));
        }

        [TestCase(SessionState.Paused)]
        [TestCase(SessionState.Error)]
        [TestCase(SessionState.Initializing)]
        public void NonPlayingTimeDoesNotIncreaseMatchDuration(SessionState inactive)
        {
            var schedule = new MatchAdSchedule();
            var game = new ChessGame();
            schedule.Observe(game, SessionState.PlayerTurn, 0);
            schedule.Observe(game, inactive, 120);
            schedule.Observe(game, SessionState.PlayerTurn, 10000);
            game.Resign(Side.White);
            schedule.Observe(game, SessionState.GameOver, 10120);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(2));
        }

        [Test]
        public void ThinkingAndPromotionTimeCountAsActivePlay()
        {
            var schedule = new MatchAdSchedule();
            var game = new ChessGame();
            schedule.Observe(game, SessionState.PlayerTurn, 0);
            schedule.Observe(game, SessionState.OpponentThinking, 100);
            schedule.Observe(game, SessionState.PromotionSelection, 500);
            game.Resign(Side.White);
            schedule.Observe(game, SessionState.GameOver, 900);
            Assert.That(schedule.AdDue, Is.True);
        }

        [Test]
        public void AbandonedMatchesDoNotCountOrCarryTheirDurationForward()
        {
            var schedule = new MatchAdSchedule();
            var abandoned = new ChessGame();
            schedule.Observe(abandoned, SessionState.PlayerTurn, 0);
            schedule.Observe(abandoned, SessionState.Configuration, 900);
            schedule.Observe(null, SessionState.Configuration, 900);
            double now = 1000;
            Finish(schedule, 60, ref now);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(2));
        }

        [Test]
        public void RestartedMatchesStartWithFreshDuration()
        {
            var schedule = new MatchAdSchedule();
            var abandoned = new ChessGame();
            schedule.Observe(abandoned, SessionState.PlayerTurn, 0);
            schedule.Observe(abandoned, SessionState.Initializing, 1000);
            double now = 1100;
            Finish(schedule, 60, ref now);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(2));
        }

        [Test]
        public void RepeatedNotificationsAndUndoCannotCountTheSameGameTwice()
        {
            var schedule = new MatchAdSchedule();
            var game = new ChessGame();
            Assert.That(game.TryPlay(new Move(12, 28)), Is.True);
            schedule.Observe(game, SessionState.PlayerTurn, 0);
            game.Resign(Side.White);
            Assert.That(schedule.Observe(game, SessionState.GameOver, 60), Is.True);
            Assert.That(schedule.Observe(game, SessionState.GameOver, 61), Is.False);
            schedule.AdShown();
            Assert.That(game.Undo(), Is.True);
            schedule.Observe(game, SessionState.PlayerTurn, 62);
            game.Resign(Side.White);
            Assert.That(schedule.Observe(game, SessionState.GameOver, 1000), Is.False);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(3));
        }

        [Test]
        public void AlreadyFinishedStartingPositionIsNotACompletedMatch()
        {
            var schedule = new MatchAdSchedule();
            var game = new ChessGame("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
            Assert.That(game.Result.IsOver, Is.True);
            Assert.That(schedule.Observe(game, SessionState.GameOver, 1000), Is.False);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(3));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RestoresPendingCountdown(int remaining)
        {
            var schedule = new MatchAdSchedule(remaining);
            Assert.That(schedule.MatchesUntilAd, Is.EqualTo(remaining));
            Assert.That(schedule.AdDue, Is.EqualTo(remaining == 0));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void RejectsInvalidCountdown(int remaining)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchAdSchedule(remaining));
        }
    }
}
