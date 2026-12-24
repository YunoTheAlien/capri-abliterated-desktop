using System;
using System.Collections.Generic;

namespace DesktopNeon
{
    // A mod's report of her own budget, for the Budget window's Hers tab. The last mod to report is the one shown; a
    // mod that stops takes its report with it.
    internal static class HerBudget
    {
        private static readonly object gate = new object();
        private static string from;
        private static Func<NeonBudget> read;

        internal static void Set(string mod, Func<NeonBudget> reader)
        {
            lock (gate) { from = mod; read = reader; }
        }

        internal static void Drop(string mod)
        {
            lock (gate) if (from == mod) { from = null; read = null; }
        }

        // Her budget now, or null when no running mod keeps one or its report failed.
        internal static NeonBudget Now()
        {
            Func<NeonBudget> asked;
            string who;
            lock (gate) { asked = read; who = from; }
            if (asked == null) return null;
            try
            {
                // A copy: the mod's own lists are never changed under it.
                NeonBudget got = asked();
                if (got == null) return null;
                return new NeonBudget
                {
                    Unit = got.Unit, Pocket = got.Pocket, PerWeek = got.PerWeek, Given = Math.Max(0, got.Given), Owing = got.Owing, RainyDay = got.RainyDay, SavingFor = got.SavingFor, SavingPrice = got.SavingPrice,
                    Bills = got.Bills == null ? new List<NeonBudgetLine>() : got.Bills.FindAll(one => one != null),
                    Bought = got.Bought == null ? new List<NeonBudgetLine>() : got.Bought.FindAll(one => one != null),
                    Earned = got.Earned == null ? new List<NeonBudgetLine>() : got.Earned.FindAll(one => one != null)
                };
            }
            catch (Exception caughtOne) { Brain.Log("budget", -1, "Her budget from " + who + " couldn't be read: " + caughtOne.Message); return null; }
        }
    }

    internal sealed partial class Companion
    {
        private sealed partial class ModHost : INeonBudget
        {
            INeonBudget INeonHost.Budget { get { return this; } }

            void INeonBudget.Report(Func<NeonBudget> read)
            {
                if (read == null) { HerBudget.Drop(id); return; }
                HerBudget.Set(id, read);
            }

            void INeonBudget.Show()
            {
                if (over) return;
                neonApp.Post(delegate { if (!over) neonApp.ShowHerBudget(); });
            }
        }
    }
}
