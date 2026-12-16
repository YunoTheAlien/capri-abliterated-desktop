using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        internal const string PlanFloor = "neoni-house-plan";
        internal const int HomeStove = 719, HomeFridge = 720, HomeBench = 1027, HomeBed = 1324,
            Downstairs = 1427, Upstairs = 1429;
        internal static readonly Rectangle[] Rooms = {
            new Rectangle(14,7,7,10), new Rectangle(21,7,5,4), new Rectangle(21,11,5,1),
            new Rectangle(21,12,5,5), new Rectangle(26,10,5,6), new Rectangle(14,17,7,1),
            new Rectangle(19,18,2,1)
        };

        // The format 6 starter is also the baseline for detecting moved furnishings.
        internal static readonly Dictionary<int,string> OriginalFurniture = new Dictionary<int,string> {
            {714,"neoni-straight-counter"}, {716,"neoni-sink-counter"}, {718,"neoni-pantry-cabinet"},
            {HomeStove,Stations[0]}, {HomeFridge,"neoni-starter-refrigerator"},
            {814,"neoni-kitchen-bin"}, {914,"neoni-pantry-cabinet"}, {1014,"neoni-pantry-cabinet"},
            {1114,"neoni-trailing-houseplant"}, {916,"neoni-dining-set"},
            {1214,"neoni-armchair"}, {1215,"neoni-three-seat-sofa"}, {1314,"neoni-armchair"},
            {1414,"neoni-armchair"}, {1514,"neoni-trailing-houseplant"}, {1315,"neoni-coffee-table"},
            {1320,"neoni-television-west"}, {1614,"neoni-low-bookshelf"}, {1616,"neoni-low-bookshelf"},
            {721,"neoni-bathroom-bin"}, {722,"neoni-toilet"}, {724,"neoni-bathtub"},
            {821,"neoni-bathroom-vanity"}, {1024,"neoni-washing-machine"}, {1025,"neoni-clothes-dryer"},
            {1221,"neoni-straight-counter"}, {1225,"neoni-bedside-table"}, {HomeBed,"neoni-queen-bed"},
            {1525,"neoni-bedside-table"}, {1421,"neoni-workstation-east"}
        };

        // Only refit the original group once. Leave edited rooms and occupied landings alone.
        private void FitStarterBathroom()
        {
            if (!S.Modular) return;
            foreach (int p in new[] {721,821,722,724,1024,1025})
                if (At(p)!=p || Kind(p)!=OriginalFurniture[p] || Turn(p)!=0) return;
            string finish;
            foreach (int p in new[] {721,821,921,822,922,1022})
                if (!S.Floors.TryGetValue(p,out finish) || finish!="floor-sterile-tile") return;
            if (!S.Edges.TryGetValue(Edge(721,621),out finish) || finish!="apartment-outer" ||
                !S.Edges.TryGetValue(Edge(921,920),out finish) || finish!="apartment" ||
                !Passage(721,821) || !Passage(821,822) || !Passage(822,922) || !Passage(922,1022) ||
                At(921)!=0 || Reserved(921) || !Free(822) || !Free(922) || !Free(1022)) return;
            Remove(721);
            Remove(821);
            Put(721,"neoni-bathroom-vanity");
            Put(921,"neoni-bathroom-bin");
        }

        private static int RoomAt(int p)
        {
            for (int i=0; i<Rooms.Length; i++) if (Rooms[i].Contains(X(p),Y(p))) return i;
            return -1;
        }

        // Keep the trees out of the eaves and carry any pending harvest time with them.
        private void ShiftTree(int from, int to)
        {
            string kind = Kind(from);
            if ((kind != "tree" && kind != "spent-tree") || !Free(to) || Reserved(to) || S.Floors.ContainsKey(to)) return;
            long when;
            if (S.Due.TryGetValue(from,out when)) S.Due[to] = when;
            Remove(from);
            Put(to,kind);
        }

        private void OriginalHome()
        {
            ShiftTree(618,518);
            ShiftTree(726,729);
            ShiftTree(828,930);
            ShiftTree(1131,1032);
            if (At(828)==0 && !Reserved(828) && !S.Floors.ContainsKey(828)) Put(828,"neoni-fire-pit");
            foreach (Rectangle room in Rooms)
                for (int y=room.Top; y<room.Bottom; y++)
                    for (int x=room.Left; x<room.Right; x++) S.Floors[Cell(0,x,y)] = PlanFloor;
            foreach (var piece in OriginalFurniture) Put(piece.Key,piece.Value);
            Put(HomeBench,Stations[2]);
            Portal(Downstairs,"down",11715);
            Portal(Upstairs,"up",21725);
            S.Travel[11615] = Downstairs+100;
            S.Travel[21625] = Upstairs+100;
            if (S.Bed == 1315 || S.Bed == HomeBed) { S.Bed = HomeBed; S.Wake = 1423; }
            Dirty = true;
        }

        // Compare the full original footprint before moving anything, including new space
        // occupied by the bath, workshop and porch. Keep custom homes on their existing layout.
        private void UpgradeHome()
        {
            Dictionary<int,string> old = new Dictionary<int,string> {
                {1114,"neoni-low-bookshelf"}, {1117,"neoni-trailing-houseplant"},
                {1119,"neoni-starter-refrigerator"}, {1120,Stations[0]}, {1121,"neoni-sink-counter"},
                {1123,Stations[2]}, {1314,"neoni-trailing-houseplant"}, {1315,"neoni-queen-bed"},
                {1317,"neoni-bedside-table"}, {1322,"neoni-dining-set"}, {1326,"neoni-trailing-houseplant"},
                {1424,"neoni-three-seat-sofa"}, {1518,"neoni-armchair"}, {1524,"neoni-coffee-table"},
                {1614,"down"}, {1626,"up"}, {1717,"neoni-porch-planter"}, {1723,"neoni-porch-planter"}
            };
            for (int row=12; row<=15; row++) old[row*100+19] = row == 14 ? "open-oak-door" : "wall";
            Rectangle before = new Rectangle(13,10,15,9);
            for (int y=10; y<=18; y++)
                for (int x=13; x<=27; x++)
                    if (y==10 || y==18 || x==13 || x==27)
                        old[y*100+x] = y==18 && x==20 ? "open-oak-door" : "wall";
            foreach (var piece in old)
                if (Kind(piece.Key) != piece.Value || At(piece.Key) != piece.Key) return;
            foreach (int p in new[] { 1614,1626,11615,21625 }) if (!S.Travel.ContainsKey(p)) return;
            if (S.Travel[1614] != 11715 || S.Travel[1626] != 21725 ||
                S.Travel[11615] != 1714 || S.Travel[21625] != 1726) return;
            for (int y=7; y<=18; y++)
                for (int x=13; x<=30; x++)
                {
                    int p = y*100+x;
                    string tile;
                    if (before.Contains(x,y))
                    {
                        if (!S.Floors.TryGetValue(p,out tile) || tile != "wood-planks") return;
                        if (At(p) != 0 && !old.ContainsKey(At(p))) return;
                    }
                    else if (RoomAt(p) >= 0)
                    {
                        if (S.Floors.ContainsKey(p) || S.Travel.ContainsValue(p) || p == S.Wake) return;
                        if (At(p) != 0 && !(p==814 && (Kind(p)=="tree" || Kind(p)=="spent-tree")) &&
                            !(p==1129 && (Kind(p)=="stone" || Kind(p)=="spent-stone"))) return;
                    }
                }
            foreach (int p in old.Keys) Remove(p);
            S.Travel.Remove(1614); S.Travel.Remove(1626);
            for (int y=10; y<=18; y++) for (int x=13; x<=27; x++) S.Floors.Remove(y*100+x);
            foreach (int p in new[] {814,1129}) if (At(p) != 0) Remove(p);
            OriginalHome();
            if (Level == 0 && (!Free(S.Player) || !Free(S.Her) || !Passage(S.Player,S.Her))) Visit(1419);
        }
    }
}
