using System;
using System.Globalization;

namespace StockFishChess.Stockfish
{
    public sealed class UciInfo
    {
        public string Raw { get; internal set; }
        public int? Depth { get; internal set; }
        public int? SelectiveDepth { get; internal set; }
        public int? MultiPv { get; internal set; }
        public int? Centipawns { get; internal set; }
        public int? Mate { get; internal set; }
        public ulong? Nodes { get; internal set; }
        public ulong? NodesPerSecond { get; internal set; }
        public long? TimeMilliseconds { get; internal set; }
        public string PrincipalVariation { get; internal set; }
        public bool LowerBound { get; internal set; }
        public bool UpperBound { get; internal set; }
    }

    public sealed class SearchResult
    {
        public string BestMove { get; internal set; }
        public string Ponder { get; internal set; }
        public string Raw { get; internal set; }
        public UciInfo Analysis { get; internal set; }
        public TimeSpan Elapsed { get; internal set; }
        public bool HasLegalMove => !string.IsNullOrEmpty(BestMove) && BestMove != "(none)" && BestMove != "0000";
    }

    public static class UciParser
    {
        public static bool IsMove(string token)
        {
            return token != null && (token.Length == 4 || token.Length == 5)
                && token[0] >= 'a' && token[0] <= 'h' && token[1] >= '1' && token[1] <= '8'
                && token[2] >= 'a' && token[2] <= 'h' && token[3] >= '1' && token[3] <= '8'
                && (token.Length == 4 || "qrbn".IndexOf(token[4]) >= 0);
        }

        public static bool TryParseBestMove(string line, out SearchResult result)
        {
            result = null;
            if (line == null || !line.StartsWith("bestmove ", StringComparison.Ordinal)) return false;
            string[] tokens = Split(line);
            if (tokens.Length < 2 || (!IsMove(tokens[1]) && tokens[1] != "(none)" && tokens[1] != "0000")) return false;
            result = new SearchResult { BestMove = tokens[1], Raw = line };
            for (int i = 2; i + 1 < tokens.Length; i++)
                if (tokens[i] == "ponder" && IsMove(tokens[i + 1])) result.Ponder = tokens[++i];
            return true;
        }

        public static bool TryParseInfo(string line, out UciInfo info)
        {
            info = null;
            if (line == null || !line.StartsWith("info ", StringComparison.Ordinal)) return false;
            string[] tokens = Split(line);
            if (tokens.Length < 2 || tokens[1] == "string") return false;
            info = new UciInfo { Raw = line };
            for (int i = 1; i < tokens.Length; i++)
            {
                string field = tokens[i];
                if (field == "lowerbound") { info.LowerBound = true; continue; }
                if (field == "upperbound") { info.UpperBound = true; continue; }
                if (field == "pv")
                {
                    int start = i + 1;
                    while (i + 1 < tokens.Length && IsMove(tokens[i + 1])) i++;
                    info.PrincipalVariation = string.Join(" ", tokens, start, i - start + 1);
                    continue;
                }
                if (field == "score" && i + 2 < tokens.Length)
                {
                    if (int.TryParse(tokens[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int score))
                    {
                        if (tokens[i + 1] == "cp") info.Centipawns = score;
                        else if (tokens[i + 1] == "mate") info.Mate = score;
                    }
                    i += 2;
                    continue;
                }
                if (i + 1 >= tokens.Length) continue;
                if (field == "depth" || field == "seldepth" || field == "multipv")
                {
                    if (int.TryParse(tokens[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    {
                        if (field == "depth") info.Depth = value;
                        else if (field == "seldepth") info.SelectiveDepth = value;
                        else info.MultiPv = value;
                    }
                    i++;
                }
                else if (field == "nodes" || field == "nps")
                {
                    if (ulong.TryParse(tokens[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out ulong value))
                    {
                        if (field == "nodes") info.Nodes = value;
                        else info.NodesPerSecond = value;
                    }
                    i++;
                }
                else if (field == "time")
                {
                    if (long.TryParse(tokens[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out long value)) info.TimeMilliseconds = value;
                    i++;
                }
            }
            return true;
        }

        private static string[] Split(string line) => line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
    }
}
