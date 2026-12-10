using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CapriDesktop
{
    // Pool text as a resource, not C# literals, whose one 16 MB string heap her pools filled. Each app\pools file is
    // gzipped by the build as Capri.Pool.<file>.gz. A pool starts on a line "=== <name>"; text before the first is a note.
    internal static class PoolText
    {
        internal const string Mark = "=== ";

        // The pools of one carried file by name, in the file's order; null when this build carries no such file.
        internal static Dictionary<string, string> Read(string file, IEqualityComparer<string> names)
        {
            string text = Carried(file);
            return text == null ? null : Parse(text, names);
        }

        // A carried file's whole text, null when this build has none by that name.
        internal static string Carried(string file)
        {
            using (Stream packed = typeof(PoolText).Assembly.GetManifestResourceStream("Capri.Pool." + file + ".gz"))
            {
                if (packed == null) return null;
                using (GZipStream plain = new GZipStream(packed, CompressionMode.Decompress))
                using (StreamReader reader = new StreamReader(plain, new UTF8Encoding(false)))
                    return reader.ReadToEnd();
            }
        }

        internal static Dictionary<string, string> Parse(string text, IEqualityComparer<string> names)
        {
            Dictionary<string, string> pools = new Dictionary<string, string>(names ?? StringComparer.Ordinal);
            text = (text ?? "").Replace("\r\n", "\n");
            int start = text.StartsWith(Mark, StringComparison.Ordinal) ? 0 : After(text, 0);
            while (start >= 0)
            {
                int eol = text.IndexOf('\n', start);
                if (eol < 0)
                {
                    pools[text.Substring(start + Mark.Length)] = "";
                    break;
                }
                string name = text.Substring(start + Mark.Length, eol - start - Mark.Length);
                int next = text.IndexOf("\n" + Mark, eol, StringComparison.Ordinal);
                int end = next >= 0 ? next : (text.EndsWith("\n", StringComparison.Ordinal) ? text.Length - 1 : text.Length);
                pools[name] = end > eol ? text.Substring(eol + 1, end - eol - 1) : "";
                start = next >= 0 ? next + 1 : -1;
            }
            return pools;
        }

        // Where the first pool line after from starts, -1 when there is none.
        private static int After(string text, int from)
        {
            int found = text.IndexOf("\n" + Mark, from, StringComparison.Ordinal);
            return found < 0 ? -1 : found + 1;
        }
    }
}
