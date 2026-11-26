using UnityEngine;

namespace StockFishChess.Stockfish.Diagnostics
{
    public static class StockfishLifetime
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            StockfishEngine.ShutdownActiveEngine();
            Application.quitting -= Shutdown;
            Application.quitting += Shutdown;
        }

        private static void Shutdown() { StockfishEngine.ShutdownActiveEngine(); }
    }
}
