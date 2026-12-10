using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // Her public stock lines carried as pool text (app\pools\<file>.txt), read through PoolText once a file and kept:
    // as C# literals they filled the exe's one string heap.
    internal static class LinePools
    {
        private static readonly Dictionary<string, Dictionary<string, string>> read = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        internal static string Get(string file, string pool)
        {
            Dictionary<string, string> pools;
            lock (read)
            {
                if (!read.TryGetValue(file, out pools))
                {
                    pools = PoolText.Read(file + ".txt", StringComparer.Ordinal);
                    if (pools == null) throw new InvalidOperationException("This build carries no " + file + ".txt pool text.");
                    read[file] = pools;
                }
            }
            string text;
            if (!pools.TryGetValue(pool, out text)) throw new InvalidOperationException(file + ".txt carries no pool named " + pool + ".");
            return text;
        }
    }
}
