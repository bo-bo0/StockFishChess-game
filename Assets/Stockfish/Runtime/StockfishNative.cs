using System;
using System.Runtime.InteropServices;
using System.Text;

namespace StockFishChess.Stockfish
{
    internal static class StockfishNative
    {
        private const string Library = "stockfish_bridge";

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sf_initialize();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sf_send_command(byte[] command);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sf_read_line([Out] byte[] buffer, int capacity, out int required, int timeoutMs);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sf_is_initialized();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sf_get_last_error([Out] byte[] buffer, int capacity);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sf_shutdown();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sf_abi_version();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sf_output_dropped();

        internal static void Send(string command)
        {
            if (string.IsNullOrWhiteSpace(command) || command.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
                throw new ArgumentException("Supply one nonempty UCI command.", nameof(command));
            Check(sf_send_command(Encoding.UTF8.GetBytes(command + "\0")));
        }

        internal static void Check(int result)
        {
            if (result < 0) throw new InvalidOperationException(LastError());
        }

        internal static string LastError()
        {
            var buffer = new byte[4096];
            int required = sf_get_last_error(buffer, buffer.Length);
            if (required > buffer.Length)
            {
                buffer = new byte[required];
                required = sf_get_last_error(buffer, buffer.Length);
            }
            return required > 1 ? Encoding.UTF8.GetString(buffer, 0, Math.Min(required, buffer.Length) - 1)
                : "Native Stockfish operation failed.";
        }
    }
}
