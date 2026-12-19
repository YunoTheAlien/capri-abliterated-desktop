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

        private void Borders(int z, int firstRow = 1,int firstColumn=1)
        {
            Rectangle b = Bounds(z);
            for (int y = Math.Max(firstRow,b.Top); y < b.Bottom; y++)
                for (int x = Math.Max(firstColumn,b.Left); x < b.Right; x++)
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

        internal const int WestPlot=1910;

        // The three starter beds each have four independent growth records.
        // Move only a complete group and never pave over a custom garden.
        private void SideGarden()
        {
            int[] old={1916,1918,1922};
            for (int i=0;i<old.Length;i++)
                foreach (int d in BedOffsets)
                {
                    int from=old[i]+d,to=WestPlot+2*i+d;
                    if (At(from)!=from || !CropTile(Kind(from)) || Turn(from)!=0 ||
                        !Free(to) || Reserved(to) || S.Floors.ContainsKey(to) || S.Hangings.ContainsKey(to)) return;
                    foreach (int step in Steps)
                        if (S.Edges.ContainsKey(Edge(to,to+step)) || S.Edges.ContainsKey(Edge(from,from+step))) return;
                }
            for (int i=0;i<old.Length;i++)
                foreach (int d in BedOffsets)
                    ShiftPiece(old[i]+d,WestPlot+2*i+d,Kind(old[i]+d),0);
        }

        private void BasementBorder()
        {
            const string pot="neoni-porch-planter", plant="neoni-trailing-houseplant", chair="neoni-armchair";
            // Keep the seat opposite the table, with a walkable approach.
            // These starter pieces each occupy one square and hold no items.
            if (OriginalPiece(11515,plant) && Kind(11516)==chair && Turn(11516)==2 &&
                OriginalPiece(11315,"neoni-coffee-table") && Free(11415) && Free(11416) &&
                Passage(11515,11415) && Passage(11415,11416) && Passage(11415,11315) &&
                !Reserved(11515) && !Reserved(11516) && !HasTop(11516) && Used(11515)==0 && Used(11516)==0)
            {
                Remove(11515);
                ShiftPiece(11516,11515,chair,2);
                Put(11516,plant);
            }
            if (OriginalPiece(11619,pot) && VacantForMove(11717,pot) && Free(11716) && Free(11617))
                ShiftPiece(11619,11717,pot,0);
        }

        private void GardenEdges()
        {
            Borders(0);
        }

        private void Settle(bool[] opened)
        {
            S.Travel[2220] = HomeStep;
            Portal(HomeLot, "home", 2120);
            Portal(30520, "mouth", GlowExit+100);
            for (int i = 0; i < Sites.Length; i++)
            {
                int at = Sites[i], z = i + 7;
                if (opened[i]) Portal(at, Buildings[i], Cell(z, 20, 17));
                else Put(at, "site");
                Portal(Cell(z, 20, 18), "exit", Doorsteps[i]);
                ShopShell(z);
                if (opened[i]) FitShop(i,3);
            }
            Put(Board, "neoni-community-notice-board");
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

        private void ShopShell(int z)
        {
            Rectangle room = Bounds(z);
            for (int y = room.Top; y < room.Bottom; y++)
                for (int x = room.Left; x < room.Right; x++)
                    if ((x == room.Left || x == room.Right-1 || y == room.Top || y == room.Bottom-1) && At(Cell(z,x,y)) == 0)
                        Put(Cell(z,x,y), "wall");
        }

        // Foundations support the counter. Finish the workroom with the
        // final fittings. Older sites already carry their original layout.
        private void FitShop(int i,int stage)
        {
            int z=i+7;
            if (stage>=1 && At(Cell(z,19,13))==0 && At(Cell(z,20,13))==0)
            {
                Put(Cell(z,19,13),"keeper");
                Put(Cell(z,20,13),"counter");
            }
            if (stage<3 || At(Cell(z,18,12))!=0) return;
            Action<int, int, string> place = (x, y, item) => Put(Cell(z, x, y), "neoni-" + item);
            Put(Cell(z,18,12), "hutch");
            place(17,12,"trailing-houseplant");
            place(23,12,"trailing-houseplant");
            place(17,13,"porch-planter");
            place(22,12,z == 9 ? "3d-printer" : z == 11 ? "medical-cabinet" : "pantry-cabinet");
            place(23,13,z == 9 ? "soldering-station" : "porch-planter");
            if (z!=10) place(18,13,z == 7 ? "parcel" : "bedside-table");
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
                place(17,16,"cafe-table-for-two"); place(22,16,"cafe-table-for-two");
            }
            if (z == 9)
            {
                place(17,14,"parts-shelf"); place(23,14,"parcel");
                place(17,15,"workstation-west"); place(22,15,"workstation-east");
                place(17,17,"parts-shelf"); place(22,17,"parts-shelf");
            }
            if (z == 10)
            {
                S.Turns[101422]=1;
                place(17,14,"queen-bed"); place(22,14,"corner-sofa");
                place(17,17,"low-bookshelf"); place(22,17,"coffee-table");
            }
            if (z == 11)
            {
                place(17,14,"clinic-examination-bed"); place(18,14,"medical-cabinet");
                place(22,14,"clinic-examination-bed"); place(23,14,"medical-cabinet");
                S.Turns[111717]=S.Turns[111722]=2;
                place(17,17,"waiting-room-chairs"); place(22,17,"waiting-room-chairs");
                place(23,15,"trailing-houseplant");
            }
        }

        // Only adjust the original groups. Leave custom rotations, occupied
        // destinations, storage contents and objects on the tabletop alone.
        private bool OriginalPiece(int at,string kind)
        {
            return At(at)==at && Kind(at)==kind && Turn(at)==0 && !HasTop(at);
        }

        private bool VacantForMove(int at,string kind)
        {
            foreach (int p in Cells(at,kind,0))
                if (At(p)!=0 || !Free(p) || Reserved(p) ||
                    (p!=at && !Passage(p-1,p))) return false;
            return true;
        }

        // Revision 2 left a spare reading lamp on the rug and a double
        // bookcase at the foot of the bed. Never discard contents or edits.
        private void RemoveStarterExtra(int at,string kind)
        {
            if (!OriginalPiece(at,kind) || Used(at)!=0 || S.Lights.ContainsKey(at)) return;
            S.Boxes.Remove(at);
            S.Trays.Remove(at);
            Remove(at);
        }

        private void ClearRoomFronts()
        {
            const string corner="neoni-corner-sofa", chairs="neoni-waiting-room-chairs";
            const string plant="neoni-trailing-houseplant", lamp="neoni-bedside-table", shelf="neoni-low-bookshelf";
            // Keep the forge and sink along the rear wall with one shared
            // aisle. Do not disturb the counter or any detachable sink.
            if (OriginalPiece(11219,Stations[1]) && Kind(11119)=="neoni-straight-counter" &&
                OriginalPiece(11115,shelf) && OriginalPiece(11117,lamp) && OriginalPiece(11122,plant) &&
                VacantForMove(11515,plant) && VacantForMove(11118,lamp) && VacantForMove(11121,plant) &&
                Passage(11121,11122) && Passage(11116,11117) && Free(11215) && Free(11216) && Free(11217) &&
                Passage(11115,11215) && Passage(11116,11216) && Passage(11117,11217))
            {
                ShiftPiece(11122,11515,plant,0);
                ShiftPiece(11115,11121,shelf,0);
                ShiftPiece(11117,11118,lamp,0);
                ShiftPiece(11219,11115,Stations[1],0);
            }
            if (OriginalPiece(101417,"neoni-queen-bed") && OriginalPiece(101722,"neoni-coffee-table"))
            {
                if (OriginalPiece(101717,shelf)) RemoveStarterExtra(101617,shelf);
                RemoveStarterExtra(101519,lamp);
                RemoveStarterExtra(101318,lamp);
            }
            if (OriginalPiece(101422,corner) && Free(101622) && Free(101623) && Free(101521))
                S.Turns[101422]=1;
            if (OriginalPiece(111722,chairs) && OriginalPiece(111623,plant) && VacantForMove(111523,plant))
                ShiftPiece(111623,111523,plant,0);
            foreach (int at in new[]{111717,111722})
                if (OriginalPiece(at,chairs) && Free(at-100) && Free(at-99) &&
                    Passage(at,at-100) && Passage(at+1,at-99)) S.Turns[at]=2;
            Revision++;
        }

        private void SeatingAisles()
        {
            const string chair="neoni-armchair",table="neoni-coffee-table",shelf="neoni-low-bookshelf";
            if (OriginalPiece(11315,table) && OriginalPiece(11415,chair) && VacantForMove(11516,chair))
                ShiftPiece(11415,11516,chair,2);
            if (OriginalPiece(11521,table) && OriginalPiece(11422,chair) && VacantForMove(11322,chair))
                ShiftPiece(11422,11322,chair,0);
            const string plant="neoni-porch-planter",lamp="neoni-bedside-table";
            if (OriginalPiece(11521,table) && OriginalPiece(11621,shelf) && OriginalPiece(11722,plant) &&
                VacantForMove(11619,plant) && VacantForMove(11721,plant) && Passage(11721,11722))
            {
                ShiftPiece(11722,11619,plant,0);
                ShiftPiece(11621,11721,shelf,0);
            }
            if (OriginalPiece(21516,"neoni-three-seat-sofa") && OriginalPiece(21616,table) && VacantForMove(21716,table))
            {
                ShiftPiece(21616,21716,table,0);
                if (OriginalPiece(21622,chair) && VacantForMove(21719,chair) && Free(21718))
                    ShiftPiece(21622,21719,chair,1);
            }
            if (OriginalPiece(161422,chair) && OriginalPiece(161522,table) && VacantForMove(161622,table))
                ShiftPiece(161522,161622,table,0);
            if (OriginalPiece(101422,"neoni-corner-sofa") && OriginalPiece(101622,table) &&
                OriginalPiece(101722,shelf) && OriginalPiece(101617,lamp) &&
                VacantForMove(101519,lamp) && VacantForMove(101618,lamp) && Passage(101617,101618))
            {
                ShiftPiece(101617,101519,lamp,0);
                ShiftPiece(101722,101617,shelf,0);
                ShiftPiece(101622,101722,table,0);
            }
        }

        private void StarterFloor(int z)
        {
            if (z == 1)
            {
                Room(1, 14, 10, 23, 18);
                Put(11115, Stations[1]);
                Put(11121, "neoni-low-bookshelf"); Put(11118, "neoni-bedside-table");
                Put(11119, "neoni-sink-counter"); Put(11515, "neoni-trailing-houseplant");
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
