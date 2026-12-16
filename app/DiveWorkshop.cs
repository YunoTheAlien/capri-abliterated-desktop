using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    internal sealed class Need
    {
        internal readonly string Item;
        internal readonly int Amount;
        internal Need(string item, int amount) { Item = item; Amount = amount; }
    }

    internal sealed class DivePlan
    {
        internal readonly string Id, Title, Motion, Output;
        internal readonly int Station, Amount;
        internal readonly Need[] Inputs;
        internal DivePlan(string id, string title, int station, string motion, string output, int amount, params Need[] inputs)
        {
            Id = id; Title = title; Station = station; Motion = motion;
            Output = output; Amount = amount; Inputs = inputs;
        }

        internal string Result
        {
            get
            {
                string name = DiveWorld.NameOf(Output);
                return Amount + " " + name + (Amount > 1 && (Output == "meal" || Output == "stick") ? "s" : "");
            }
        }
    }

    [System.Runtime.Serialization.DataContract]
    internal sealed class DiveTray
    {
        [System.Runtime.Serialization.DataMember] internal int Crop;
        [System.Runtime.Serialization.DataMember] internal long Due;
    }

    internal sealed partial class DiveWorld
    {
        internal const string Chest = "tool-chest", Pantry = "neoni-pantry-cabinet", Lamp = "neoni-desk-lamp";
        internal static readonly string[] Materials = { "log", "rocks", "raw_iron", "planks", "iron_ingot", "bark",
            "stick", "flint", "charcoal", "small_gear", "gear", "stone_hatchet", "stone_pick", "cross_peen_hammer" };
        internal static readonly string[] Provisions = { "seeds", "carrot", "lettuce", "fresh herbs", "garlic", "zucchini",
            "tomato", "potato", "capsicum", "chilli", "meal" };
        private static readonly Dictionary<string, string> Furnishings = new Dictionary<string, string> {
            { Chest, "chest" }, { Pantry, "cupboard" }, { Lamp, "lamp" },
            { "work-table", "table" }, { "neoni-coop-fence-straight", "fence_wood" }
        };
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string> {
            { "log", "wood" }, { "rocks", "stone" }, { "raw_iron", "ore" }, { "planks", "boards" },
            { "iron_ingot", "iron" }, { "cross_peen_hammer", "smith hammer" }, { "table", "work table" },
            { "fence_wood", "fence" }, { "gear", "iron gear" }, { "small_gear", "wood gear" }
        };
        internal static string NameOf(string item)
        {
            string name;
            return Names.TryGetValue(item, out name) ? name : item.Replace('_', ' ');
        }
        internal static string Fixture(string output)
        {
            foreach (var entry in Furnishings) if (entry.Value == output) return entry.Key;
            return null;
        }
        internal const int TrayCount=6;

        internal DiveTray Tray(int at,int slot)
        {
            DiveTray[] trays;
            return S.Trays.TryGetValue(at,out trays) ? trays[slot] : null;
        }

        internal void TendTray(int at,int slot)
        {
            if (slot<0 || slot>=TrayCount || At(at)!=at || Kind(at)!=Greenhouse || !Adjacent(at)) return;
            DiveTray tray=Tray(at,slot);
            if (tray==null)
            {
                if (S.Seeds==0) { Message="Bring seeds"; return; }
                if (!S.Trays.ContainsKey(at)) S.Trays.Add(at,new DiveTray[TrayCount]);
                S.Trays[at][slot]=new DiveTray { Crop=S.Crop, Due=Now+GrowSeconds[S.Crop] };
                S.Seeds--;
                Message="Planted "+Food[S.Crop];
            }
            else
            {
                if (tray.Due>Now) { Message="Still growing"; return; }
                Add(tray.Crop,3);
                S.Seeds+=2;
                S.Trays[at][slot]=null;
                if (Used(at)==0) S.Trays.Remove(at);
                Message="+3 "+Food[tray.Crop]+"   +2 seeds";
            }
            Dirty=true;
        }

        private void MoveStorage(int from,int at)
        {
            if (from==at) return;
            if (S.Boxes.ContainsKey(from)) { S.Boxes[at]=S.Boxes[from]; S.Boxes.Remove(from); }
            if (S.Trays.ContainsKey(from)) { S.Trays[at]=S.Trays[from]; S.Trays.Remove(from); }
        }

        internal static string[] Stock(string kind)
        {
            switch (kind)
            {
                case Pantry: case "mill": case "neoni-henhouse-closed": case Coop: case Byre:
                case "neoni-grocery-pantry-shelf": case "neoni-grocery-produce-display":
                    return Provisions;
                case Chest: case "crates": case "hutch": case "neoni-parcel": case "empty-cache":
                case "neoni-medical-cabinet": case "neoni-parts-shelf": case "neoni-bedside-table":
                case "neoni-washing-machine": case "neoni-clothes-dryer": case "neoni-laundry-basket":
                case "neoni-bathroom-vanity": case "neoni-kitchen-bin": case "neoni-bathroom-bin":
                    return Materials;
                default: return null;
            }
        }

        internal static bool Storage(string kind) { return kind==Greenhouse || Stock(kind)!=null; }
        internal static string StorageName(string kind)
        {
            switch (kind)
            {
                case Chest: return "Materials chest";
                case Pantry: return "Food cupboard";
                case "mill": return "Watermill";
                case "empty-cache": return "Miners’ chest";
                case "neoni-henhouse-closed": case Coop: return "Henhouse";
                case Byre: return "Livestock shelter";
                default:
                    string name=kind.Replace("neoni-","").Replace('-',' ');
                    return char.ToUpperInvariant(name[0])+name.Substring(1);
            }
        }
        internal static bool Light(string kind) { return kind == Lamp || kind == "lantern" || kind == "neoni-streetlight"; }
        internal static int Station(string kind) { return kind == "work-table" ? 2 : Array.IndexOf(Stations, kind); }
        internal string BuildLabel(string kind)
        {
            string item;
            if (Furnishings.TryGetValue(kind, out item)) return NameOf(item) + "   /   " + Held(item) + " in bag";
            return kind.Replace("neoni-", "").Replace('-', ' ') + "   •   " + Cost(kind) + "/" + S.Boards + " boards";
        }

        internal int Held(string item)
        {
            switch (item)
            {
                case "log": return S.Timber;
                case "rocks": return S.Stone;
                case "planks": return S.Boards;
                case "raw_iron": return S.Ore;
                case "iron_ingot": return S.Bars;
                case "seeds": return S.Seeds;
            }
            int index = Array.IndexOf(Food, item), n;
            if (index >= 0) return Count(index);
            return S.Supplies.TryGetValue(item, out n) ? n : 0;
        }

        internal void Give(string item, int by)
        {
            switch (item)
            {
                case "log": S.Timber += by; break;
                case "rocks": S.Stone += by; break;
                case "planks": S.Boards += by; break;
                case "raw_iron": S.Ore += by; break;
                case "iron_ingot": S.Bars += by; break;
                case "seeds": S.Seeds += by; break;
                default:
                    int i = Array.IndexOf(Food, item);
                    if (i >= 0) Add(i, by);
                    else S.Supplies[item] = Held(item) + by;
                    break;
            }
            Dirty = true;
        }

        internal DivePlan Active;
        internal List<DivePlan> Plans(int station)
        {
            List<DivePlan> list = new List<DivePlan>();
            if (station == 0)
            {
                for (int n = 0; n < Meal; n++)
                {
                    int i = (S.Crop + n) % Meal;
                    list.Add(new DivePlan(Food[i], Dishes[i], 0, "Slice", "meal", 2, new Need(Food[i], 1)));
                }
            }
            if (station == 1) list.Add(new DivePlan("beat", "Hammer iron", 1, "Hammer", "iron_ingot", 2, new Need("raw_iron", 2)));
            if (station == 2)
            {
                DivePlan saw = Array.Find(DiveRecipes.Shared, r => r.Id == "split-boards");
                list.Add(new DivePlan("batch", "Saw boards", 2, "Saw", saw.Output, 2 * saw.Amount,
                    new Need(saw.Inputs[0].Item, 2 * saw.Inputs[0].Amount)));
                list.Add(new DivePlan("chest", "Build a chest", 2, "Fit", "chest", 1, new Need("planks", 3), new Need("stick", 2)));
                list.Add(new DivePlan("cupboard", "Build a cupboard", 2, "Fit", "cupboard", 1, new Need("planks", 4), new Need("small_gear", 1)));
                list.Add(new DivePlan("lamp", "Wire a desk lamp", 2, "Fit", "lamp", 1, new Need("gear", 1), new Need("stick", 2), new Need("charcoal", 1)));
            }
            foreach (DivePlan recipe in DiveRecipes.Shared) if (recipe.Station == station) list.Add(recipe);
            return list;
        }

        internal bool Ready(DivePlan plan)
        {
            foreach (Need cost in plan.Inputs) if (Held(cost.Item) < cost.Amount) return false;
            return true;
        }

        internal bool Begin(int at, DivePlan plan)
        {
            if (Job >= 0 || !Adjacent(at) || Station(Kind(at)) != plan.Station || !Ready(plan)) return false;
            Active = plan;
            Job = plan.Station;
            return true;
        }

        internal void FinishJob()
        {
            if (Job < 0) return;
            DivePlan plan = Active;
            Job = -1;
            Active = null;
            if (!Ready(plan)) { Message = "Missing materials"; return; }
            foreach (Need cost in plan.Inputs) Give(cost.Item, -cost.Amount);
            Give(plan.Output, plan.Amount);
            Message = "Made    " + plan.Result + (Fixture(plan.Output) == null ? "" : "    •    B to place");
        }

        internal int Stored(int at, string item)
        {
            Dictionary<string, int> box;
            int count;
            return S.Boxes.TryGetValue(at, out box) && box.TryGetValue(item, out count) ? count : 0;
        }

        internal int Used(int at)
        {
            Dictionary<string, int> box;
            int total = 0;
            DiveTray[] trays;
            if (S.Trays.TryGetValue(at,out trays)) foreach (var tray in trays) if (tray!=null) total++;
            if (S.Boxes.TryGetValue(at, out box)) foreach (int count in box.Values) total += count;
            return total;
        }

        internal const int Capacity = 60;
        internal void Store(int at, string item, bool deposit, bool stack)
        {
            string kind = Kind(at);
            if (Stock(kind)==null || At(at)!=at || !Adjacent(at) || Array.IndexOf(Stock(kind),item)<0) return;
            int before = Stored(at, item);
            int n = deposit ? Math.Min(Held(item), Capacity - Used(at)) : before;
            if (n < 1) { Message = deposit && Used(at) == Capacity ? "Storage full" : "Nothing to move"; return; }
            if (!stack) n = 1;
            if (!S.Boxes.ContainsKey(at)) S.Boxes.Add(at, new Dictionary<string, int>());
            int by = deposit ? n : -n;
            S.Boxes[at][item] = before + by;
            Give(item, -by);
            Message = (deposit ? "Stored " : "Took ") + n + " " + NameOf(item);
        }
    }
}
