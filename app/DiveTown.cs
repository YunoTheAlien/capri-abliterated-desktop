using System;
using System.IO;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class DiveNeighbour
    {
        [DataMember] public int Paid, Done, Specials;
        [DataMember] public bool Accepted;
    }

    internal sealed class DiveOffer
    {
        internal readonly string Item, Label;
        internal readonly int Count, Price;
        internal DiveOffer(string item, string label, int count, int price)
        {
            Item = item; Label = label; Count = count; Price = price;
        }
    }

    internal sealed class DiveOrder
    {
        internal readonly string Item, Line;
        internal readonly int Count, Pay;
        internal DiveOrder(string item, int count, int pay, string line)
        {
            Item = item; Count = count; Pay = pay; Line = line;
        }
    }

    internal sealed partial class DiveWorld
    {
        internal const int Board = 31609;
        internal static readonly string[] NamesInTown = { "Pip", "Mallow", "Ren", "Clover", "Aster" };
        internal static readonly string[] Directions = { "West • beside the town board", "Northwest • left of the cave",
            "Northeast • right of the cave", "Southwest • near the pond", "East • above Neoni House" };
        internal static readonly string[] Invitations = { "The stall opens early for growers.",
            "I'll brew a pot for the morning crowd.", "I can fix the whole lane's tools here.",
            "I'd love a garden with room for beans.", "I'll keep a bed ready for cave explorers." };
        internal static readonly string[] Prizes = { "chest", "cupboard", "table", "fence_wood", "lamp" };
        internal static readonly DiveOffer[][] Stockrooms = {
            new[] { new DiveOffer("seeds", "4 seeds", 4, 2), new DiveOffer("rocks", "3 stone", 3, 4), new DiveOffer("raw_iron", "2 ore", 2, 3) },
            new[] { new DiveOffer("meal", "3 meals", 3, 4), new DiveOffer("fresh herbs", "Fresh herbs", 1, 4), new DiveOffer("meal", "5 meals", 5, 3) },
            new[] { new DiveOffer("iron_ingot", "Iron bar", 1, 6), new DiveOffer("charcoal", "3 charcoal", 3, 4), new DiveOffer("gear", "Iron gear", 1, 4) },
            new[] { new DiveOffer("planks", "4 boards", 4, 4), new DiveOffer("bark", "4 bark", 4, 3), new DiveOffer("small_gear", "2 wood gears", 2, 2) },
            new[] { new DiveOffer("heal", "Full recovery", 1, 2), new DiveOffer("meal", "2 meals", 2, 3), new DiveOffer("seeds", "10 seeds", 10, 2) }
        };
        private static readonly DiveOrder[][] Orders = {
            new[] { new DiveOrder("carrot", 2, 9, "Two carrots for the lunch baskets."),
                new DiveOrder("stick", 4, 6, "My price signs need new stakes."),
                new DiveOrder("tomato", 3, 14, "Can you fill my last tomato crate?") },
            new[] { new DiveOrder("fresh herbs", 2, 10, "I'm testing a fresh garden tea."),
                new DiveOrder("meal", 3, 8, "The courier crew is staying for lunch."),
                new DiveOrder("chilli", 2, 12, "A pinch of heat for the winter menu.") },
            new[] { new DiveOrder("charcoal", 3, 8, "The hearth is down to embers."),
                new DiveOrder("flint", 2, 10, "I need new edges for my chisels."),
                new DiveOrder("gear", 1, 13, "One gear will get the clock ticking.") },
            new[] { new DiveOrder("bark", 4, 8, "The garden paths need fresh mulch."),
                new DiveOrder("lettuce", 3, 12, "I promised salad for the picnic."),
                new DiveOrder("small_gear", 2, 12, "Can we fix my watering wheel?") },
            new[] { new DiveOrder("garlic", 2, 11, "I'm cooking a big pot of broth."),
                new DiveOrder("potato", 3, 13, "The volunteers asked for baked potatoes."),
                new DiveOrder("meal", 4, 12, "Will you pack food for the night shift?") }
        };

        internal bool Open(int i) { return S.Travel.ContainsKey(S.Lots[i]); }
        internal static int TotalCost(int i) { return i == 0 ? 0 : i == 1 ? 7 : 8; }
        internal int Stage(int i)
        {
            int n = S.Town[i].Paid;
            return Open(i) ? 4 : n < 3 ? 0 : n < 7 ? 1 : n < TotalCost(i) ? 2 : 3;
        }
        internal string StageName(int i)
        {
            switch (Stage(i))
            {
                case 0: return "Foundation";
                case 1: return "Timber frame";
                case 2: return "Iron fittings";
                case 3: return "Invite " + NamesInTown[i];
                default: return NamesInTown[i];
            }
        }
        internal static readonly string[] BuildingParts = { "rocks", "planks", "iron_ingot" };
        internal static readonly int[] Thresholds = { 3, 7, 8 };
        internal int Remaining(int i) { return Stage(i) >= 3 ? 0 : Thresholds[Stage(i)] - S.Town[i].Paid; }

        internal void ReadTown()
        {
            bool legacy = S.Version < 3;
            if (legacy)
            {
                S.Town = NewTown();
                for (int i = 0; i < Sites.Length; i++) if (Open(i)) S.Town[i].Paid = TotalCost(i);
                Dirty = true;
            }
            if (S.Town == null || S.Town.Length != Sites.Length || !Open(0)) throw new InvalidDataException("Unknown lane");
            for (int i = 0; i < Sites.Length; i++)
            {
                DiveNeighbour n = S.Town[i];
                if (n == null || n.Paid < 0 || n.Paid > TotalCost(i) || n.Done < 0 || n.Specials < 0 || n.Specials > n.Done ||
                    (Open(i) ? Kind(S.Lots[i]) != Buildings[i] || n.Paid != TotalCost(i) :
                        Kind(S.Lots[i]) != "site" || n.Done > 0 || n.Accepted))
                    throw new InvalidDataException("Unknown plot");
            }
        }
        internal static DiveNeighbour[] NewTown()
        {
            DiveNeighbour[] rows = new DiveNeighbour[Sites.Length];
            for (int i = 0; i < rows.Length; i++) rows[i] = new DiveNeighbour();
            return rows;
        }

        internal void BuildSite(int i)
        {
            int at = S.Lots[i], stage = Stage(i);
            string before = StageName(i);
            if (i == 0 || stage == 4 || !Adjacent(at)) return;
            if (stage == 3)
            {
                Remove(at);
                Portal(at, Buildings[i], Cell(7 + i, 20, 17));
                Visit(S.Travel[at]);
                Message = NamesInTown[i] + " moved in!    •    Visit the counter";
                return;
            }
            string part = BuildingParts[stage];
            int amount = Math.Min(Remaining(i), Held(part));
            if (amount == 0) { Message = "Bring " + NameOf(part) + " for the " + StageName(i).ToLowerInvariant(); return; }
            Give(part, -amount);
            S.Town[i].Paid += amount;
            Revision++;
            Message = Stage(i) != stage ? "Finished the " + before.ToLowerInvariant() : "Added " + amount + " " + NameOf(part);
        }

        internal static bool IsCounter(int at)
        {
            return Z(at) >= 7 && Z(at) < 12 && Y(at) == 13 && (X(at) == 19 || X(at) == 20);
        }

        internal bool AtShop(int i)
        {
            return i >= 0 && Level == 7 + i && Open(i) &&
                (Adjacent(Cell(Level, 19, 13)) || Adjacent(Cell(Level, 20, 13)));
        }

        internal DiveOrder Request(int i) { return Orders[i][S.Town[i].Done % Orders[i].Length]; }

        internal void TakeRequest(int i)
        {
            if (!Open(i)) return;
            DiveNeighbour n = S.Town[i];
            DiveOrder order = Request(i);
            if (!n.Accepted)
            {
                n.Accepted = Dirty = true;
                Message = "Accepted    •    Deliver to " + NamesInTown[i] + " at the counter";
                return;
            }
            if (!AtShop(i)) { Message = "Deliver in person at the " + Areas[7 + i].ToLowerInvariant(); return; }
            if (Held(order.Item) < order.Count) { Message = "Bring " + order.Count + " " + NameOf(order.Item); return; }
            Give(order.Item, -order.Count);
            S.Coins += order.Pay;
            n.Accepted = false;
            n.Done++;
            Message = "Delivered    +" + order.Pay + " coins    •    Special in stock";
            if (n.Done == Orders[i].Length)
            {
                Give(Prizes[i], 1);
                Message = NamesInTown[i] + " gave you a " + NameOf(Prizes[i]) + "    •    +" + order.Pay + " coins";
            }
        }

        internal void Trade(bool sell, int slot = 0)
        {
            int i = Shop;
            if (!AtShop(i)) return;
            if (sell)
            {
                if (Count(S.Crop) < 1) { Message = "No " + Food[S.Crop] + " to sell"; return; }
                Add(S.Crop, -1);
                S.Coins += 3;
                Message = "Sold one " + Food[S.Crop] + "    +3 coins";
                return;
            }
            if (slot < 0 || slot >= Stockrooms[i].Length) return;
            DiveNeighbour n = S.Town[i];
            DiveOffer offer = Stockrooms[i][slot];
            if (slot == 2 && n.Specials >= n.Done) { Message = "Complete a request to restock this special"; return; }
            if (S.Coins < offer.Price) { Message = "Need more coins"; return; }
            if (offer.Item == "heal")
            {
                if (S.Health == 10) { Message = "Already at full health"; return; }
                S.Health = 10;
            }
            else Give(offer.Item, offer.Count);
            S.Coins -= offer.Price;
            if (slot == 2) n.Specials++;
            Dirty = true;
            Message = offer.Label + "    •    " + S.Coins + " coins left";
        }
    }
}
