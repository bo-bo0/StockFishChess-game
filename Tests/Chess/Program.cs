using System;
using System.Diagnostics;
using System.Threading.Tasks;
using StockFishChess.Chess.Tests;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var timer = Stopwatch.StartNew();
            RulesChecks.Run(Console.WriteLine, Array.IndexOf(args, "--quick") < 0);
            await SessionChecks.Run(Console.WriteLine);
            if (Array.IndexOf(args, "--engine") >= 0) await EngineChecks.Run(Console.WriteLine);
            Console.WriteLine("CHESS_RULES_PASSED in " + timer.Elapsed);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
