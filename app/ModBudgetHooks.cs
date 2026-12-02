using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    // A mod's report of her own budget, for the Budget window's Hers tab. The last mod to report is the one shown; a
    // mod that stops takes its report with it.
    internal static class HerBudget
    {
        private static readonly object gate = new object();
        private static string from;
        private static Func<CapriBudget> read;

        internal static void Set(string mod, Func<CapriBudget> reader)
        {
            lock (gate) { from = mod; read = reader; }
        }

        internal static void Drop(string mod)
        {
            lock (gate) if (from == mod) { from = null; read = null; }
        }

        // Her budget now, or null when no running mod keeps one or its report failed.
        internal static CapriBudget Now()
        {
            Func<CapriBudget> asked;
            lock (gate) asked = read;
            if (asked == null) return null;
            try
            {
                CapriBudget got = asked();
                if (got == null) return null;
                if (got.Bills == null) got.Bills = new List<CapriBudgetLine>();
                if (got.Bought == null) got.Bought = new List<CapriBudgetLine>();
                got.Bills.RemoveAll(one => one == null);
                got.Bought.RemoveAll(one => one == null);
                return got;
            }
            catch (Exception caughtOne) { Brain.Log("budget", -1, "Her budget from " + from + " couldn't be read: " + caughtOne.Message); return null; }
        }
    }

    internal sealed partial class Companion
    {
        private sealed partial class ModHost : ICapriBudget
        {
            ICapriBudget ICapriHost.Budget { get { return this; } }

            void ICapriBudget.Report(Func<CapriBudget> read)
            {
                if (read == null) { HerBudget.Drop(id); return; }
                HerBudget.Set(id, read);
            }
        }
    }
}
