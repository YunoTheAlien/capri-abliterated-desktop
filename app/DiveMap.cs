using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        internal const int HomeLot = 31823, HomeStep = 32326, Cherry = 31319;
        internal static readonly int[] OldLots = { 30909, 30715, 30724, 31512, 31524 };
        internal static readonly int[] Doorsteps = { 31411, 31015, 31026, 32014, 31628 };
        // Stagger the tree line around clearings. There is always an unbroken outer canopy.
        internal static int Scatter(int x, int y, int salt)
        {
            unchecked
            {
                uint bits = (uint)(x * 374761393 + y * 668265263 + salt * 1274126177);
                bits = (bits ^ (bits >> 13)) * 1274126177;
                return (int)((bits ^ (bits >> 16)) & 0x7fffffff);
            }
        }

        private void Borders(int z, int firstRow = 1)
        {
            Rectangle b = Bounds(z);
            for (int y = Math.Max(firstRow,b.Top); y < b.Bottom; y++)
                for (int x = b.Left; x < b.Right; x++)
                {
                    int at = Cell(z, x, y);
                    int dx = Math.Min(x - b.Left, b.Right - 1 - x), dy = Math.Min(y - b.Top, b.Bottom - 1 - y);
                    double depth = Math.Min(dx, dy) + Scatter(x, y, 31) % 75 / 100.0;
                    double line = (z == 0 ? 3.25 : 1.64) + .66 * Math.Sin(x * .81 + y * .41)
                        + .54 * Math.Cos(y * .96 - x * .25) + (dx + dy < (z == 0 ? 10 : 6) ? 1.35 : 0);
                    if (z == 3)
                    {
                        if (x >= 18 && x <= 22 && y < 10) line = 1;
                        if (x >= 33 && x <= 39 && Water(x,y)) continue;
                    }
                    if (depth > line && Math.Min(dx, dy) > 0) continue;
                    if (At(at) != 0 || S.Floors.ContainsKey(at) || Reserved(at)) continue;
                    Put(at, "canopy");
                }
        }

        private void GardenEdges()
        {
            Borders(0);
        }

        private void Settle(bool[] opened)
        {
            S.Travel[2220] = HomeStep;
            Portal(HomeLot, "home", 2120);
            Portal(30520, "mouth", 42220);
            for (int i = 0; i < Sites.Length; i++)
            {
                int at = Sites[i], z = i + 7;
                if (opened[i]) Portal(at, Buildings[i], Cell(z, 20, 17));
                else Put(at, "site");
                Portal(Cell(z, 20, 18), "exit", Doorsteps[i]);
                Put(Cell(z, 19, 13), "keeper");
                Put(Cell(z, 20, 13), "counter");
                Furnish(z);
            }
            Put(Board, "neoni-community-notice-board");
            Put(31216, "courier");
            Put(31522, "barista");
            Put(30910, "neoni-grocery-produce-display");
            Put(31012, "neoni-parcel");
            Put(31711, "neoni-porch-planter");
            Put(31817, "neoni-porch-planter");
            Put(32012, "neoni-porch-planter");
            Put(31127, "neoni-streetside-planter");
            Put(31630, "neoni-streetside-planter");
            Put(30818, "neoni-porch-planter");
            // Both sides of the picket fence stop at the opening in front of the door.
            foreach (int p in new[] { 32323,32330,32222,32122,32022,31922,31822 }) Put(p, "picket");
            Put(31417, "neoni-public-bench");
            Put(32322, "neoni-porch-planter");
            Put(32329, "neoni-porch-planter");
            foreach (int lamp in new[] { 31013, 31222, 31617, 31729, 32324, 32328, 30619, 30621 }) Put(lamp, "lantern");
            foreach (int p in new[] { 31117, 31523 }) Put(p, "neoni-streetlight");
            for (int y = 20; y <= 24; y++)
                for (int x = 8; x <= 15; x++)
                    if (Pond(x + .5, y + .5)) Put(Cell(3, x, y), "pond");
            Riverside();
        }

        internal static bool Pond(double x, double y)
        {
            return Math.Pow((x - 11.4) / 3.6, 2) + Math.Pow((y - 22.65) / 1.98, 2) < 1;
        }

        private void Furnish(int z)
        {
            Rectangle room = Bounds(z);
            for (int y = room.Top; y < room.Bottom; y++)
                for (int x = room.Left; x < room.Right; x++)
                    if ((x == room.Left || x == room.Right-1 || y == room.Top || y == room.Bottom-1) && At(Cell(z,x,y)) == 0)
                        Put(Cell(z,x,y), "wall");
            Action<int, int, string> place = (x, y, item) => Put(Cell(z, x, y), "neoni-" + item);
            Put(Cell(z,18,12), "hutch");
            place(17,12,"trailing-houseplant");
            place(23,12,"trailing-houseplant");
            place(17,13,"porch-planter");
            place(22,12,z == 9 ? "3d-printer" : z == 11 ? "medical-cabinet" : "pantry-cabinet");
            place(23,13,z == 9 ? "soldering-station" : "porch-planter");
            place(18,13,z == 7 ? "parcel" : "bedside-table");
            place(19,17,"porch-planter");
            if (z == 7) place(17,15,"trailing-houseplant");
            if (z == 7)
            {
                place(17,14,"grocery-pantry-shelf"); place(22,14,"grocery-pantry-shelf");
                place(17,16,"grocery-produce-display"); place(22,16,"grocery-produce-display");
                place(17,17,"parcel"); place(22,17,"grocery-produce-display");
            }
            if (z == 8)
            {
                place(17,14,"cafe-booth"); place(22,14,"cafe-booth");
                place(17,15,"cafe-table-for-two"); place(22,15,"cafe-table-for-two");
                place(17,17,"low-bookshelf"); place(22,17,"coffee-table");
            }
            if (z == 9)
            {
                place(17,14,"parts-shelf"); place(23,14,"parcel");
                place(17,15,"workstation-east"); place(22,15,"workstation-west");
                place(17,17,"parts-shelf"); place(22,17,"parts-shelf");
            }
            if (z == 10)
            {
                place(17,14,"queen-bed"); place(22,14,"corner-sofa");
                place(22,16,"coffee-table"); place(17,16,"bedside-table");
                place(17,17,"low-bookshelf"); place(22,17,"low-bookshelf");
            }
            if (z == 11)
            {
                place(17,14,"clinic-examination-bed"); place(18,14,"medical-cabinet");
                place(22,14,"clinic-examination-bed"); place(23,14,"medical-cabinet");
                place(17,17,"waiting-room-chairs"); place(22,17,"waiting-room-chairs");
                place(23,16,"trailing-houseplant");
            }
        }

        private void StarterFloor(int z)
        {
            if (z == 1)
            {
                Room(1, 14, 10, 23, 18);
                Put(11219, Stations[1]);
                Put(11115, "neoni-low-bookshelf"); Put(11117, "neoni-bedside-table");
                Put(11119, "neoni-sink-counter"); Put(11122, "neoni-trailing-houseplant");
                Put(11315, "neoni-coffee-table"); Put(11415, "neoni-armchair");
                Put(11621, "neoni-low-bookshelf"); Put(11722, "neoni-porch-planter");
                Put(11521, "neoni-coffee-table"); Put(11422, "neoni-armchair");
            }
            else
            {
                Room(2, 15, 10, 26, 18);
                Put(21216, "neoni-workstation-south");
                Put(21116, "neoni-low-bookshelf"); Put(21118, "neoni-trailing-houseplant");
                Put(21122, "neoni-low-bookshelf"); Put(21125, "neoni-porch-planter");
                Put(21322, "neoni-queen-bed"); Put(21324, "neoni-bedside-table");
                Put(21516, "neoni-three-seat-sofa"); Put(21616, "neoni-coffee-table");
                Put(21622, "neoni-armchair"); Put(21723, "neoni-porch-planter");
            }
        }

        // Compare the complete floor, including the perimeter, before replacing an untouched starter room.
        private void UpgradeStarterFloor(int z)
        {
            int stair = z == 1 ? 11615 : 21625;
            Dictionary<int,string> old = new Dictionary<int,string>();
            old[stair] = z == 1 ? "up" : "down";
            old[z == 1 ? 11219 : 21216] = z == 1 ? Stations[1] : "neoni-workstation-south";
            List<int> tiles = new List<int>();
            foreach (int key in S.Floors.Keys) if (Z(key) == z) tiles.Add(key);
            if (tiles.Count != 130) return;
            for (int y = 10; y <= 19; y++)
                for (int x = 14; x <= 26; x++)
                {
                    int key = Cell(z,x,y);
                    string tile;
                    if (!S.Floors.TryGetValue(key,out tile) || tile != "wood-planks") return;
                    if (x == 14 || x == 26 || y == 10 || y == 19)
                        old[key] = y == 19 && x == 20 ? "open-oak-door" : "wall";
                }
            int count = 0;
            foreach (var pair in S.Pieces)
                if (Z(pair.Key) == z)
                {
                    string expected;
                    if (!old.TryGetValue(pair.Key,out expected) || pair.Value != expected) return;
                    count++;
                }
            if (count != old.Count) return;
            foreach (int key in tiles) S.Floors.Remove(key);
            foreach (int key in old.Keys) if (key != stair) Remove(key);
            StarterFloor(z);
            if (Level == z) Visit(stair + 100);
        }

        private void RedrawLegacyLane()
        {
            bool[] opened = new bool[5];
            for (int i = 0; i < opened.Length; i++) opened[i] = S.Travel.ContainsKey(OldLots[i]) || S.Travel.ContainsKey(Sites[i]);
            // Only the house floors are player-built. Rebuild the fixed town around its original open businesses.
            foreach (int p in new List<int>(S.Pieces.Keys))
            {
                int z = Z(p);
                if (z == 3 || z >= 7)
                {
                    S.Travel.Remove(p);
                    S.Pieces.Remove(p);
                    S.Lights.Remove(p);
                    S.Due.Remove(p);
                }
                else if (z == 0 && (S.Pieces[p] == "tree" || S.Pieces[p] == "stone")) S.Pieces.Remove(p);
            }
            foreach (int p in new List<int>(S.Floors.Keys)) if (Z(p) == 3) S.Floors.Remove(p);
            foreach (var piece in S.Pieces) Index(piece.Key, piece.Value);
            UpgradeStarterFloor(1);
            UpgradeStarterFloor(2);
            GardenEdges();
            Settle(opened);
            if (Z(S.Bed) == 10) { S.Bed = Cell(10,17,14); S.Wake = Cell(10,19,14); }
            if (Level == 3) Visit(HomeStep);
            else if (Level >= 7) Visit(Cell(Level, 20, 17));
        }
    }
}
