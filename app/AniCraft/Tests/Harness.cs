#if CHECKS
using System;
using System.Collections.Generic;
using System.Reflection;

namespace CapriDesktop.AniCraft.Tests
{
    // AniCraft's tests as ported (ours): each upstream #[test] a static method marked [Test], run by name; an assert that
    // fails throws with Rust's words for it.
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class TestAttribute : Attribute { }

    internal sealed class AssertFailed : Exception
    {
        internal AssertFailed(string said) : base(said) { }
    }

    internal static class T
    {
        internal static void True(bool ok) { if (!ok) throw new AssertFailed("assertion failed"); }
        internal static void True(bool ok, string said) { if (!ok) throw new AssertFailed("assertion failed: " + said); }
        internal static void Eq<V>(V left, V right) { if (!EqualityComparer<V>.Default.Equals(left, right)) throw new AssertFailed("assertion `left == right` failed\n  left: " + left + "\n right: " + right); }
        internal static void Eq<V>(V left, V right, string said) { if (!EqualityComparer<V>.Default.Equals(left, right)) throw new AssertFailed("assertion `left == right` failed: " + said + "\n  left: " + left + "\n right: " + right); }
        // Floats compared as Rust's == does: NaN never equal.
        internal static void Eq(float left, float right) { if (!(left == right)) throw new AssertFailed("assertion `left == right` failed\n  left: " + left.ToString("R") + "\n right: " + right.ToString("R")); }
        internal static void Eq(float left, float right, string said) { if (!(left == right)) throw new AssertFailed("assertion `left == right` failed: " + said + "\n  left: " + left.ToString("R") + "\n right: " + right.ToString("R")); }
        internal static void Eq(double left, double right) { if (!(left == right)) throw new AssertFailed("assertion `left == right` failed\n  left: " + left.ToString("R") + "\n right: " + right.ToString("R")); }
        internal static void Ne<V>(V left, V right) { if (EqualityComparer<V>.Default.Equals(left, right)) throw new AssertFailed("assertion `left != right` failed\n  left: " + left + "\n right: " + right); }
        internal static void Ne<V>(V left, V right, string said) { if (EqualityComparer<V>.Default.Equals(left, right)) throw new AssertFailed("assertion `left != right` failed: " + said + "\n  left: " + left + "\n right: " + right); }
        internal static void Fail(string said) { throw new AssertFailed(said); }
        internal static void SeqEq<V>(IList<V> left, IList<V> right) { SeqEq(left, right, ""); }
        internal static void SeqEq<V>(IList<V> left, IList<V> right, string said)
        {
            bool same = left.Count == right.Count;
            for (int i = 0; same && i < left.Count; i++) same = EqualityComparer<V>.Default.Equals(left[i], right[i]);
            if (!same) throw new AssertFailed("assertion `left == right` failed: " + said + "\n  left: [" + Join(left) + "]\n right: [" + Join(right) + "]");
        }
        internal static string Join<V>(IEnumerable<V> all) { List<string> s = new List<string>(); foreach (V one in all) s.Add(one == null ? "null" : one.ToString()); return string.Join(", ", s.ToArray()); }
    }

    internal static class Runner
    {
        // How long each test took, in milliseconds, from the last run.
        internal static readonly Dictionary<string, long> Took = new Dictionary<string, long>();

        // Every [Test] in this assembly's AniCraft.Tests classes whose class name starts with `prefix`, each run alone.
        internal static List<string> Run(string prefix, out int passed)
        {
            List<string> failed = new List<string>();
            passed = 0;
            Type[] types;
            // In the whole app some types don't load (a library it only reaches for when there); the tests' own do.
            try { types = typeof(Runner).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException partial) { types = partial.Types; }
            foreach (Type type in types)
            {
                if (type == null) continue;
                if (type.Namespace != "CapriDesktop.AniCraft.Tests" || !type.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                foreach (MethodInfo test in type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                {
                    if (test.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) continue;
                    System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                    try { test.Invoke(null, null); passed++; }
                    catch (TargetInvocationException thrown) { failed.Add(type.Name + "." + test.Name + ": " + (thrown.InnerException ?? thrown).Message.Replace("\n", " | ")); }
                    Took[type.Name + "." + test.Name] = took.ElapsedMilliseconds;
                }
            }
            return failed;
        }
    }
}
#endif
