using System;
using System.Collections.Generic;

namespace DesktopNeon.Choices
{
    // Each caller owns the meaning of IDs and reason bits. Only offer permitted ideas.
    internal struct Idea
    {
        internal readonly int Id, Weight, Reasons;

        internal Idea(int id, int weight, int reasons)
        {
            if (id <= 0 || weight < 0 || weight > 10000) throw new ArgumentOutOfRangeException();
            Id = id;
            Weight = weight;
            Reasons = reasons;
        }
    }

    internal static class Choice
    {
        // Supply one independent draw in [0, Int32.MaxValue). Replaying it consumes no state.
        internal static Idea? Pick(IEnumerable<Idea> ideas, int draw)
        {
            if (draw < 0 || draw == int.MaxValue) throw new ArgumentOutOfRangeException("draw");
            var ordered = new SortedDictionary<int, Idea>();
            long total = 0;
            foreach (Idea idea in ideas)
            {
                if (idea.Weight == 0) continue;
                ordered.Add(idea.Id, idea);
                total += idea.Weight;
            }
            if (total == 0) return null;
            // Decimal keeps the multiplication exact even for a large caller-supplied set.
            decimal ticket = (decimal)draw * total;
            foreach (Idea idea in ordered.Values)
            {
                ticket -= (long)idea.Weight * int.MaxValue;
                if (ticket < 0) return idea;
            }
            throw new InvalidOperationException("Choice draw outside its range.");
        }
    }
}
