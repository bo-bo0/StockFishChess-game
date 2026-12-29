using System;
using System.Globalization;
using System.Text;

namespace StockFishChess.Stockfish
{
    public sealed class SearchLimits
    {
        public int MoveTimeMilliseconds { get; set; }
        public int Depth { get; set; }
        public int WhiteTimeMilliseconds { get; set; }
        public int BlackTimeMilliseconds { get; set; }
        public int WhiteIncrementMilliseconds { get; set; }
        public int BlackIncrementMilliseconds { get; set; }

        internal string Command()
        {
            if (MoveTimeMilliseconds < 0 || MoveTimeMilliseconds > 86400000 || Depth < 0 || Depth > 128
                || WhiteTimeMilliseconds < 0 || BlackTimeMilliseconds < 0 || WhiteIncrementMilliseconds < 0 || BlackIncrementMilliseconds < 0
                || (MoveTimeMilliseconds == 0 && Depth == 0 && (WhiteTimeMilliseconds == 0 || BlackTimeMilliseconds == 0)))
                throw new ArgumentOutOfRangeException(nameof(SearchLimits));
            var command = new StringBuilder("go");
            void Add(string key, int value) => command.Append(' ').Append(key).Append(' ').Append(value.ToString(CultureInfo.InvariantCulture));
            if (WhiteTimeMilliseconds > 0 && BlackTimeMilliseconds > 0)
            {
                Add("wtime", WhiteTimeMilliseconds); Add("btime", BlackTimeMilliseconds);
                Add("winc", WhiteIncrementMilliseconds); Add("binc", BlackIncrementMilliseconds);
            }
            if (MoveTimeMilliseconds > 0) Add("movetime", MoveTimeMilliseconds);
            if (Depth > 0) Add("depth", Depth);
            return command.ToString();
        }
    }
}
