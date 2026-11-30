using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    // The defaults lock: every saved setting of a new install, by name and value, against ci/defaults.txt. A default that
    // changes fails here until defaults.txt changes with it, so a changed default is always one somebody meant.
    internal sealed partial class Companion
    {
#if CHECKS
        internal static List<string> DefaultsCensus()
        {
            Preferences fresh = new Preferences();
            List<string> lines = new List<string>();
            foreach (FieldInfo field in typeof(Preferences).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object[] marks = field.GetCustomAttributes(typeof(DataMemberAttribute), false);
                if (marks.Length == 0) continue;
                string name = ((DataMemberAttribute)marks[0]).Name ?? field.Name;
                lines.Add(name + "=" + DefaultSaid(field.GetValue(fresh)));
            }
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        private static string DefaultSaid(object value)
        {
            if (value == null) return "null";
            if (value is string) return "\"" + ((string)value).Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
            if (value is bool) return (bool)value ? "true" : "false";
            if (value is IFormattable) return ((IFormattable)value).ToString(null, System.Globalization.CultureInfo.InvariantCulture);
            IEnumerable many = value as IEnumerable;
            if (many != null)
            {
                List<string> each = new List<string>();
                foreach (object one in many) each.Add(DefaultSaid(one));
                return "[" + string.Join(", ", each.ToArray()) + "]";
            }
            return value.GetType().Name;
        }

        private void SmokeDefaultsLock(List<string> checks, string output)
        {
            List<string> census = DefaultsCensus();
            File.WriteAllLines(Path.Combine(output, "defaults-census.txt"), census.ToArray());
            List<string> locked = new List<string>();
            using (Stream stream = typeof(Companion).Assembly.GetManifestResourceStream("Capri.Defaults.txt"))
            {
                if (stream == null) { checks.Add("LIMIT the defaults lock: ci/defaults.txt isn't in this build"); return; }
                using (StreamReader reader = new StreamReader(stream))
                    foreach (string line in reader.ReadToEnd().Replace("\r\n", "\n").Split('\n'))
                        if (line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal)) locked.Add(line);
            }
            List<string> changed = new List<string>();
            foreach (string line in census) if (!locked.Contains(line)) changed.Add("now " + line);
            foreach (string line in locked) if (!census.Contains(line)) changed.Add("was " + line);
            if (changed.Count > 0)
                throw new Exception("A shipped default changed without ci/defaults.txt changing with it (" + changed.Count + "): " + string.Join(" | ", changed.GetRange(0, Math.Min(12, changed.Count)).ToArray()) + ". If it was meant, copy defaults-census.txt over ci/defaults.txt and name the decision in the commit.");
            checks.Add("PASS the defaults lock: all " + census.Count + " saved settings of a new install are what ci/defaults.txt says");
        }
#endif
    }
}
