using System;
using System.IO;

namespace BlockPlacer
{
    // Where BlockPlacer keeps its worlds: DesktopNeon's data folder, the one holding the mods folder it was laid in
    // (data\mods\...\game-...). Run from anywhere else, beside itself. Never %LOCALAPPDATA%.
    internal static class DataHome
    {
        internal static string Folder { get { return Of(AppContext.BaseDirectory); } }

        internal static string Of(string start)
        {
            string at = Path.GetFullPath(start).TrimEnd('\\', '/');
            for (string up = at; up.Length > 0; up = Path.GetDirectoryName(up) ?? "")
                if (string.Equals(Path.GetFileName(up), "mods", StringComparison.OrdinalIgnoreCase)) return Path.GetDirectoryName(up) ?? at;
            return at;
        }
    }
}
