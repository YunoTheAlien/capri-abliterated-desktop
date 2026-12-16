using System;
using System.Collections.Generic;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        // Only anchors are cached. Rotation, footprint, doors, water, player
        // position and the active bed are read from the live world on use.
        private readonly Dictionary<string,HashSet<int>> fixtures = new Dictionary<string,HashSet<int>>();
        internal long NextHouseScan { get; private set; }
        private string destination;
        private long visitUntil;
        private int usingTile;

        private static string Purpose(string kind)
        {
            switch (kind)
            {
                case "neoni-starter-refrigerator": return "fridge";
                case "neoni-starter-stove": return "stove";
                case Desk: return "desk";
                case Monitor: return "computer";
                case Sink: case "neoni-sink-counter": return "kitchen sink";
                case "neoni-bathroom-vanity": return "bathroom sink";
                case "neoni-bathtub": case "neoni-shower-tray": return "bath";
                case "neoni-toilet": return "toilet";
                case "neoni-washing-machine": return "washer";
                case "neoni-kitchen-bin": case "neoni-bathroom-bin": return "bin";
                case "neoni-craft-workbench": case "work-table": return "craft room";
                case "neoni-low-bookshelf": return "bookshelf";
                case "neoni-dining-set": return "table";
                case "neoni-coffee-table": return "coffee table";
                case "neoni-henhouse-closed": case Coop: return "coop";
                case "neoni-porch-planter": return "porch";
                case "tree": case "spent-tree": return "tree";
            }
            if (Sofa(kind)) return "couch";
            if (IsBed(kind)) return "bed";
            if (kind.StartsWith("neoni-grow-bed-")) return "garden bed";
            if (kind.StartsWith("neoni-television-")) return "tv";
            return null;
        }

        private void IndexFixture(int at,string kind,bool add)
        {
            if (Z(at)>2) return;
            string role=Purpose(kind);
            if (role==null) return;
            HashSet<int> locations;
            if (!fixtures.TryGetValue(role,out locations))
            {
                if (!add) return;
                fixtures.Add(role,locations=new HashSet<int>());
            }
            if (add) locations.Add(at);
            else locations.Remove(at);
        }

        // UTC seconds, independent of game days, zoom and compact/full frame rates.
        // The first active step after an idle period catches up with one scan.
        internal void ScanHouse(long now)
        {
            if (now<NextHouseScan) return;
            fixtures.Clear();
            foreach (var item in S.Pieces) IndexFixture(item.Key,item.Value,true);
            foreach (var item in S.Tops) IndexFixture(item.Key,item.Value.Kind,true);
            NextHouseScan=now+3600;
        }

        private void HouseEdited(int tile)
        {
            if (Z(tile)>2 || NextHouseScan==0) return;
            // Further edits cannot push the ten-minute check farther away.
            NextHouseScan=Math.Min(NextHouseScan,Now+600);
            if (usingTile!=0) { usingTile=0; pause=0; }
        }

        private void FixtureChanged(int tile,string kind,bool add)
        {
            if (NextHouseScan==0 || Z(tile)>2) return;
            IndexFixture(tile,kind,add);
            HouseEdited(tile);
        }

        private HashSet<int> Targets(string role,bool groundOnly=false)
        {
            var result=new HashSet<int>();
            HashSet<int> locations;
            if (!fixtures.TryGetValue(role,out locations)) return result;
            foreach (int p in locations)
            {
                if (groundOnly && Z(p)!=0) continue;
                DiveTop top;
                if (S.Tops.TryGetValue(p,out top) && Purpose(top.Kind)==role)
                {
                    result.Add(p);
                    continue;
                }
                string kind;
                if (!S.Pieces.TryGetValue(p,out kind) || Purpose(kind)!=role) continue;
                if (role=="tree" && kind!="tree") continue;
                if (groundOnly && role=="garden bed" && (kind!="neoni-grow-bed-seedlings" || S.Watered.ContainsKey(p))) continue;
                if (groundOnly && role=="craft room" && kind!=Stations[2]) continue;
                result.UnionWith(Cells(p,kind));
            }
            return result;
        }

        // A household decision is a destination, never a second transaction.
        // The mod owns food, earnings and needs. Dive owns the route and pose.
        internal void HeadFor(string place)
        {
            if (Life.Follow || Life.Health<10 || Z(S.Her)>2 || String.IsNullOrEmpty(place)) return;
            switch (place)
            {
                case "bedroom desk": place="desk"; break;
                case "kitchen": place="fridge"; break;
                case "bedroom": place="bed"; break;
                case "living room": place="couch"; break;
                case "shower": place="bath"; break;
                case "garden": case "lawn": place="garden bed"; break;
            }
            ScanHouse(Now);
            destination=place;
            visitUntil=Now+600;
            usingTile=0;
            pause=0;
        }

        private bool VisitFixture()
        {
            if (destination==null) return false;
            if (Now>visitUntil) { destination=null; usingTile=0; return false; }
            string role=destination;
            int reached=0;
            string task="Heading to "+role;
            bool found=false;
            if (role=="desk") found=Approach(Targets("computer"),task,out reached,true);
            if (role=="bed" && Z(S.Bed)<=2)
                found=Approach(new HashSet<int>(Cells(S.Bed,Kind(S.Bed))),task,out reached,true);
            if (!found) found=Approach(Targets(role),task,out reached,true);
            if (!found) { destination=null; usingTile=0; return false; }
            usingTile=reached;
            if (reached!=0)
            {
                Activity=role=="desk" ? "Working at the desk" : role=="bed" ? "Resting" : "At the "+role;
                pause=20;
            }
            return true;
        }
    }
}
