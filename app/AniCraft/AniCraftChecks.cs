using System;
using System.Collections.Generic;
using System.Linq;

#if CHECKS
namespace CapriDesktop
{
    internal partial class Companion
    {
        // AniCraft's crates as ported (app\AniCraft), each run by its own upstream tests.
        private static void SmokeAniCraftGeom(List<string> checks)
        {
            int passed;
            List<string> failed = AniCraft.Tests.Runner.Run("Geom", out passed);
            if (failed.Count > 0) throw new Exception(failed.Count + " of " + (passed + failed.Count) + " AniCraft geom tests failed: " + string.Join(" | ", failed.Take(5).ToArray()));
            checks.Add("PASS AniCraft geom: its " + passed + " upstream tests, ported, all pass");
        }
    }
}
#endif
