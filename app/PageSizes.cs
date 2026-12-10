using System;
using System.Collections.Generic;
using System.Globalization;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // How many times its own size a mod's page is, kept from its corner grip: 1 until it is dragged.
        internal float PageSize(string mod, string page)
        {
            float more;
            return PageSizesRead().TryGetValue(PageKey(mod, page), out more) ? more : 1f;
        }

        internal void SetPageSize(string mod, string page, float more)
        {
            Dictionary<string, float> sizes = PageSizesRead();
            more = Math.Max(1f, Math.Min(3f, more));
            if (Math.Abs(more - 1f) < 0.01f) sizes.Remove(PageKey(mod, page));
            else sizes[PageKey(mod, page)] = more;
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, float> one in sizes) lines.Add(one.Key + "=" + one.Value.ToString("0.###", CultureInfo.InvariantCulture));
            preferences.PageSizes = lines.Count == 0 ? null : string.Join("\n", lines.ToArray());
            SavePreferences();
        }

        private static string PageKey(string mod, string page) { return (mod ?? "") + "|" + (page ?? "").Replace("\n", " ").Replace("=", " ").Trim(); }

        private Dictionary<string, float> PageSizesRead()
        {
            Dictionary<string, float> sizes = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (string line in (preferences.PageSizes ?? "").Split('\n'))
            {
                int at = line.LastIndexOf('=');
                float more;
                if (at > 0 && float.TryParse(line.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out more)) sizes[line.Substring(0, at)] = more;
            }
            return sizes;
        }
    }
}
