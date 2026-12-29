using NUnit.Framework;
using UnityEngine;
using System.Threading.Tasks;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessRulesTests
    {
        [Test] public void Movement() => RulesChecks.Movement();
        [Test] public void ChecksAndPins() => RulesChecks.ChecksAndPins();
        [Test] public void Castling() => RulesChecks.Castling();
        [Test] public void EnPassantAndPromotion() => RulesChecks.EnPassantAndPromotion();
        [Test] public void EndingsAndClaims() => RulesChecks.EndingsAndClaims();
        [Test] public void NotationAndUndo() => RulesChecks.NotationAndUndo();
        [Test] public void Clocks() => RulesChecks.Clocks();
        [Test] public async Task Sessions() => await SessionChecks.Run(Debug.Log);
        [Test, Timeout(180000)] public void PublishedPerftReferences() => RulesChecks.Perft(Debug.Log, true);
    }
}
