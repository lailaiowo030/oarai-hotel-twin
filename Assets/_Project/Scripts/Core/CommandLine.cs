using System;

namespace Oarai.Core
{
    /// <summary>Reads the "-oarai..." options used for automated runs (screenshots, benchmark, start scene).</summary>
    public static class CommandLine
    {
        static string[] s_Args;
        static string[] Args => s_Args ??= System.Environment.GetCommandLineArgs();

        public static bool Has(string name)
        {
            foreach (var a in Args) if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string Get(string name, string fallback = null)
        {
            var a = Args;
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], name, StringComparison.OrdinalIgnoreCase)) return a[i + 1];
            return fallback;
        }

        public static float GetFloat(string name, float fallback)
        {
            var s = Get(name);
            return s != null && float.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
        }

        public static int GetInt(string name, int fallback)
        {
            var s = Get(name);
            return s != null && int.TryParse(s, out var v) ? v : fallback;
        }

        /// <summary>For tests.</summary>
        public static void Override(string[] args) => s_Args = args;
    }
}
