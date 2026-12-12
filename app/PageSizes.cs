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

        internal void SetPageSize(string mod, string page, float more) { SetPageSize(mod, page, null, more); }

        // With a size group (API 27) kept for the group, else by title; a size kept by title before goes into its group
        // the first time that page opens with one, the larger kept.
        internal float PageSize(string mod, string page, string group)
        {
            if (string.IsNullOrWhiteSpace(group)) return PageSize(mod, page);
            Dictionary<string, float> sizes = PageSizesRead();
            float own, had;
            string key = GroupKey(mod, group);
            if (sizes.TryGetValue(PageKey(mod, page), out own))
            {
                sizes.Remove(PageKey(mod, page));
                float merged = Math.Max(1f, Math.Min(3f, sizes.TryGetValue(key, out had) ? Math.Max(had, own) : own));
                if (Math.Abs(merged - 1f) < 0.01f) sizes.Remove(key);
                else sizes[key] = merged;
                PageSizesWrite(sizes);
            }
            return sizes.TryGetValue(key, out had) ? had : 1f;
        }

        internal void SetPageSize(string mod, string page, string group, float more)
        {
            Dictionary<string, float> sizes = PageSizesRead();
            string key = string.IsNullOrWhiteSpace(group) ? PageKey(mod, page) : GroupKey(mod, group);
            more = Math.Max(1f, Math.Min(3f, more));
            if (Math.Abs(more - 1f) < 0.01f) sizes.Remove(key);
            else sizes[key] = more;
            PageSizesWrite(sizes);
        }

        private void PageSizesWrite(Dictionary<string, float> sizes)
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, float> one in sizes) lines.Add(one.Key + "=" + one.Value.ToString("0.###", CultureInfo.InvariantCulture));
            preferences.PageSizes = lines.Count == 0 ? null : string.Join("\n", lines.ToArray());
            SavePreferences();
        }

        private static string GroupKey(string mod, string group) { return PageKey(mod, "group: " + group.Trim()); }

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
