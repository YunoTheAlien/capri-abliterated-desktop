using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    [System.Runtime.Serialization.DataContract]
    internal sealed class DiveGrowth
    {
        [System.Runtime.Serialization.DataMember] internal int Origin;
        [System.Runtime.Serialization.DataMember] internal string Kind;
        [System.Runtime.Serialization.DataMember] internal long Due;
    }

    internal sealed partial class DiveWorld
    {
        internal const string Cottage="garden-house", TownBoard="neoni-community-notice-board";
        internal static readonly string[] TownKit={"move",Cottage,"picket","neoni-craft-workbench","fueled-smithy",
            "neoni-grocery-produce-display","neoni-cafe-table-for-two","neoni-public-bench","neoni-streetlight","remove",
            "neoni-grow-bed-empty","neoni-porch-planter",Chest,"roses","apple","cherry","crates","neoni-parts-shelf","neoni-coop-fence-straight",Greenhouse,"lantern",TreeWall};

        internal bool TownMovable(int at)
        {
            if (Z(at)!=3 || At(at)!=at) return false;
            string kind=Kind(at);
            return kind!="canopy" && kind!=Ridge && kind!="pond" && !kind.StartsWith("spent-");
        }

        internal string TownShape(string kind,int from)
        {
            return kind=="site" ? Buildings[Array.IndexOf(S.Lots,from)] : kind;
        }

        // Each cottage keeps its room when it moves. The placement ghost
        // uses the same first vacant room as construction.
        internal int CottageRoom(int at)
        {
            int to;
            if (at!=0 && S.Travel.TryGetValue(at,out to)) return Z(to);
            int z=12;
            while (z<16 && S.Travel.ContainsKey(Cell(z,20,18))) z++;
            return z;
        }

        // Return travel belongs to the interior even for an unopened shop.
        private int ExitFor(int from,string kind)
        {
            if (kind=="home") return 2220;
            if (kind=="mouth") return GlowExit;
            if (kind==Cottage) return from==0 ? 0 : Cell(Z(S.Travel[from]),20,18);
            int i=Array.IndexOf(S.Lots,from);
            return i<0 ? 0 : Cell(7+i,20,18);
        }

        internal static int Landing(int at,Size size)
        {
            return at+size.Height*100+size.Width/2;
        }

        private static bool TownGround(int p)
        {
            int x=X(p),y=Y(p);
            return Z(p)==3 && Inside(p) && Math.Abs(x+.5-RiverX(y+.5))>2.2;
        }

        private bool TownFits(int at,string kind,int turns,int from)
        {
            if (kind==TreeWall && (OnStreet(at) || S.Floors.ContainsKey(at))) return false;
            if (kind=="move" || kind=="remove") return false;
            if (from==0 && Array.IndexOf(TownKit,kind)<0) return false;
            string shape=TownShape(kind,from);
            foreach (int p in Cells(at,shape,turns))
                if (!TownGround(p) || (Light(kind) && OnStreet(p)) || (At(p)!=0 && At(p)!=from) || Reserved(p) || (StepLeft>0 && p==Previous)) return false;
            if (kind==Cottage || ExitFor(from,kind)!=0)
            {
                int step=Landing(at,Foot(shape));
                if (!TownGround(step) || (At(step)!=0 && At(step)!=from) ||
                    (S.Travel.ContainsValue(step) && (from==0 || S.Travel[ExitFor(from,kind)]!=step))) return false;
            }
            return true;
        }

        // An existing inaccessible corner of a legacy map is harmless. Never
        // disconnect a previously reachable street, doorstep or interaction.
        private bool TownAccess(HashSet<int> after,HashSet<int> footprint,int at,int moving,bool planting)
        {
            if (!after.Contains(-at)) { Message="Leave room to approach"; return false; }
            foreach (int p in Accessible(null,0,0,null))
                if (p!= -moving && !after.Contains(p) && !footprint.Contains(p) &&
                    !(planting && p<0 && (Kind(-p)=="canopy" || Kind(-p)==TreeWall || Kind(-p)==Ridge)))
                { Message="Keep a walking route open"; return false; }
            return true;
        }

        private bool MoveTown(int from,int at,string kind,int turns)
        {
            if (Kind(from)!=kind || !TownFits(at,kind,turns,from))
            { Message="Leave the footprint and entrance clear"; return false; }
            string shape=TownShape(kind,from);
            if (!AccessAfter(at,shape,turns,from,null)) return false;
            int exit=ExitFor(from,kind);
            if (exit!=0)
            {
                S.Travel[exit]=Landing(at,Foot(shape));
                int to;
                if (S.Travel.TryGetValue(from,out to)) { S.Travel.Remove(from); S.Travel[at]=to; }
            }
            ShiftPiece(from,at,kind,turns);
            Dirty=true;
            Message="Moved";
            return true;
        }

        private void ShiftPiece(int from,int at,string kind,int turns)
        {
            long due;
            int crop;
            long watered;
            bool planted=S.Plantings.TryGetValue(from,out crop);
            bool seasonal=S.SeasonalBeds.Contains(from);
            bool wet=S.Watered.TryGetValue(from,out watered);
            bool timed=S.Due.TryGetValue(from,out due);
            int lot=Array.IndexOf(S.Lots,from);
            Remove(from);
            if (lot>=0) S.Lots[lot]=at;
            if (turns!=0) S.Turns[at]=turns;
            Put(at,kind);
            if (timed) S.Due[at]=due;
            if (planted) S.Plantings[at]=crop;
            if (seasonal) S.SeasonalBeds.Add(at);
            if (wet) S.Watered[at]=watered;
            MoveStorage(from,at);
            if (S.Lights.Remove(from)) S.Lights[at]=true;
        }

        private bool TownBuild(int p,string kind,int turns)
        {
            if (Z(p)!=3 || !Inside(p) || Array.IndexOf(TownKit,kind)<0) return false;
            if (kind=="remove")
            {
                int at=At(p);
                string existing=Kind(p);
                if (existing==Cottage || Array.IndexOf(TownKit,existing)<0)
                { Message="Use Move for town landmarks"; return false; }
                if (Array.IndexOf(Kit,existing)>=0) return true;
                if (Used(at)>0) { Message="Empty it before dismantling it"; return false; }
                S.Boxes.Remove(at);
                S.Lights.Remove(at);
                Remove(at);
                S.Boards+=Cost(existing);
                Message="Reclaimed";
                Dirty=true;
                return false;
            }
            if (kind!=Cottage) return true;
            int z=CottageRoom(0);
            if (z==16) { Message="Four cottages built. Use Move to relocate one"; return false; }
            if (S.Boards<Cost(kind)) { Message="Need eight boards"; return false; }
            if (!TownFits(p,kind,0,0)) { Message="Leave the front step clear"; return false; }
            if (!AccessAfter(p,kind,0,0,null)) return false;
            BuildCottage(p,z);
            S.Boards-=Cost(kind);
            Message=Areas[z]+" built";
            Dirty=true;
            return false;
        }

        private void BuildCottage(int p,int z)
        {
            Rectangle b=Bounds(z);
            for(int y=b.Top;y<b.Bottom;y++)
                for(int x=b.Left;x<b.Right;x++)
                {
                    int tile=Cell(z,x,y);
                    if (Perimeter(tile) && tile!=Cell(z,20,18)) Put(tile,"wall");
                }
            TownWalls(z);
            Portal(p,Cottage,Cell(z,20,17));
            Portal(Cell(z,20,18),"exit",Landing(p,Foot(Cottage)));
        }

        // Concave bites in the existing forest. Each mouth faces a walkable
        // side of the lane. Growth slots stay behind a grass verge.
        internal static readonly int[] Glades={
            806,1806,2610,2629,1935,935,415,
            30610,31704,32504,33113,33127,32457,31257,30529,33219,30515,33147
        };

        // Spare sites at the sides of the woods take displaced resources.
        // They don't clear border trees or add extra plants on first load.
        private static readonly List<int> GrowthGlades=new List<int>(Glades) {
            34607,35019,34430,33255,34356,35141
        };

        internal static bool InGlade(int p)
        {
            foreach (int c in GrowthGlades)
            {
                int dx=X(p)-X(c),dy=Y(p)-Y(c);
                if (Z(p)==Z(c) && dx*dx+dy*dy<=6) return true;
            }
            return false;
        }

        // Each stop is the north-west tile of a two-by-two walking space
        // (row * 100 + column). Consecutive stops form a continuous street.
        internal static readonly int[][] Cobbles={
            new[] {1013,1030,1131,1133},         // market street to north bridge
            new[] {1013,1413}, new[] {1409,1417,1518,1520},
            new[] {1023,1623,1630}, new[] {1620,1623},
            new[] {1520,2020}, new[] {2014,2016},
            new[] {2423,2425,2325}, new[] {2425,2426},
            new[] {1151,1165,1167,1369,1371,1173,975}, // joinery above the green
            new[] {1369,1666,1965,2066,2169,2171,2372,2772,2874,2877}
        };
        internal static readonly int[][] Tracks={
            new[] {620,1020},                    // cave gate
            new[] {1138,1140,1040}, new[] {1140,2140,2138},
            new[] {1140,1151,1052}, new[] {1149,2449,2849},
            new[] {2140,2340,2539,2639},         // farm turn
            new[] {1630,1831,2131,2133},         // clinic bend to south bridge
            new[] {2131,2531,2630,2729,2827,2926,2920},
            new[] {2020,2420,2920}, new[] {2420,2425},
            new[] {2016,2019,1920},
            new[] {1106,1406,2006,2306,2407,2408,2509,2512,2413,2420},
            new[] {1406,1409},                   // market and orchard
            new[] {3210,3910,4112,4612,4625,4633}, // maple bend and bamboo crossing
            new[] {3325,4625,5125,5133},
            new[] {3525,3534},                    // fishing spur
            new[] {4638,4645,4652,5052},
            new[] {3145,4045,4645}, new[] {4038,4045},
            new[] {2512,2812,2816,2717,2720},    // spring walk
            new[] {1173,1176,1478,1778,1976,2171},
            new[] {1965,2665,2867,2871,3471,3867,4667,4652},
            new[] {2875,2871},new[] {2877,3477,3779,4077,4473,4671,4667}
        };

        internal const int TownHall=18,Joinery=19,OrchardKitchen=20;
        internal const int BrewStand=201522;

        // The first east road was a square with matched pairs on each side.
        // Refit only original pieces and keep occupied or edited sites intact.
        private void FitOrchard()
        {
            int destination;
            const int old=30875, shop=30673;
            SetBack(30673,"shrub",30569);
            SetBack(30677,"stone",30679);
            SetBack(31779,"stone",31881);
            SetBack(32573,"lantern",32571);
            if (S.Travel.TryGetValue(old,out destination) && Z(destination)==Joinery &&
                Kind(old)==Cottage && TownFits(shop,Cottage,0,old))
            {
                S.Travel.Remove(old);
                S.Travel[shop]=destination;
                S.Travel[Cell(Joinery,20,18)]=Landing(shop,Foot(Cottage));
                ShiftPiece(old,shop,Cottage,0);
            }
            SetBack(31073,"lantern",30972);
            SetBack(31768,"neoni-public-bench",31462);
            SetBack(31774,"neoni-public-bench",31873);
            SetBack(31771,"roses",31576);
            SetBack(31079,"roses",31863);
            SetBack(31080,"crates",30877);
            SetBack(33779,"apple",33681);
            SetBack(34079,"apple",34280);
            SetBack(32364,"apple",31980);
            SetBack(32662,"apple",32863);
            SetBack(33064,"apple",33262);
            SetBack(33362,"apple",33465);
            SetBack(33764,"apple",33963);
            SetBack(34062,"apple",34262);
            SetBack(32379,"apple",32276);
            SetBack(32681,"apple",32281);
            SetBack(33079,"apple",33180);
            SetBack(33381,"apple",33579);
            if (At(BrewStand)==BrewStand && Kind(BrewStand)==TeaTable && Turn(BrewStand)==0 &&
                !HasTop(BrewStand) && !Reserved(BrewStand) && !Reserved(BrewStand+1))
            {
                Remove(BrewStand);
                Put(BrewStand,"crates");
            }
            S.OrchardFitted=Dirty=true;
        }

        private void ExtendGreen()
        {
            // Only open the former forest edge. All fixtures begin east of
            // the old bounds. Never seed the district again after a move.
            for(int y=5;y<=52;y++)
                for(int x=58;x<=60;x++)
                {
                    int p=Cell(3,x,y);
                    if (Kind(p)=="canopy") Remove(p);
                }
            Borders(3,1,61);
            KeepForestBorder(3);
            BuildCottage(30863,TownHall);
            BuildCottage(30875,Joinery);
            BuildCottage(32575,OrchardKitchen);
            Put(181217,"neoni-low-bookshelf");
            Put(181222,"neoni-low-bookshelf");
            Put(181219,Desk);
            Put(181319,OfficeChair);
            Put(181517,"neoni-waiting-room-chairs");
            Put(181523,"neoni-porch-planter");
            Put(191217,"neoni-craft-workbench");
            Put(191221,"neoni-repair-workbench");
            Put(191220,"neoni-pantry-cabinet");
            Put(191523,"neoni-porch-planter");
            Put(201217,CounterTile);
            Put(201218,CounterTile);
            Put(201219,"neoni-starter-stove");
            Put(201220,"neoni-pantry-cabinet");
            Put(201222,"neoni-grocery-produce-display");
            Put(201517,TeaTable);
            Put(201522,TeaTable);
            foreach(int p in new[]{31062,31073,31669,32573,33374,34466}) StreetItem(p,"lantern");
            foreach(int p in new[]{30970,31571,32362,33563,34272,35073}) StreetItem(p,"cherry");
            foreach(int p in new[]{31768,31774,33675,34570}) StreetItem(p,"neoni-public-bench");
            foreach(int p in new[]{31067,31079,31771,32779,34563,34675}) StreetItem(p,"roses");
            StreetItem(31061,"guidepost");
            StreetItem(31080,"crates");
            StreetItem(32367,Greenhouse);
            StreetItem(32769,"crates");
            StreetItem(33075,"well");
            for(int row=0;row<4;row++)
                for(int col=0;col<4;col++)
                {
                    int p=Cell(3,67+col,30+row);
                    StreetItem(p,"neoni-grow-bed-mature");
                    if (!CropTile(Kind(p))) continue;
                    S.Plantings[p]=row*2;
                    if (Life.MarketBeds==null) Life.MarketBeds=new HashSet<int>();
                    Life.MarketBeds.Add(p);
                }
            foreach(int x in new[]{62,64,79,81})
                foreach(int y in new[]{23,26,30,33,37,40})
                    StreetItem(Cell(3,x,y),"apple");
            foreach(int p in new[]{30564,30571,30578,31562,31680,32380,33762,34363,34179,35062,34968,34979})
            {
                StreetItem(p,"tree");
                StreetItem(p+102,"shrub");
                StreetItem(p+99,"stone");
            }
            Outcrop(35163,"...###....","..####..##","..###..###");
            Outcrop(33770,"..###","..####","...##");
            S.EastGreen=Dirty=true;
        }

        private static readonly HashSet<int> StreetCells=StreetLayout();
        private static HashSet<int> StreetLayout()
        {
            var cells=new HashSet<int>();
            foreach (var roads in new[] {Cobbles,Tracks})
                foreach (int[] road in roads)
                    for (int i=1;i<road.Length;i++)
                    {
                        int a=road[i-1],b=road[i];
                        int dx=X(b)-X(a),dy=Y(b)-Y(a);
                        int count=Math.Max(Math.Abs(dx),Math.Abs(dy));
                        for (int n=0;n<=count;n++)
                        {
                            int p=Cell(3,X(a)+(int)Math.Round(dx*n/(double)count),Y(a)+(int)Math.Round(dy*n/(double)count));
                            cells.Add(p); cells.Add(p+1); cells.Add(p+100); cells.Add(p+101);
                        }
                    }
            return cells;
        }

        internal static bool OnStreet(int p) { return StreetCells.Contains(p); }

        // Move only original, unturned objects. In particular, don't reset an
        // edited street or replace a player object with a lamp when loading.
        private void SetBack(int old,string kind,params int[] choices)
        {
            if (At(old)!=old || Kind(old)!=kind || Turn(old)!=0) return;
            foreach (int at in choices)
            {
                bool fits=true;
                foreach (int p in Cells(at,kind))
                    if (OnStreet(p) || !TownGround(p) || Reserved(p) || S.Floors.ContainsKey(p) ||
                        (At(p)!=old && !Free(p))) { fits=false; break; }
                if (!fits) continue;
                MoveStorage(old,at);
                Remove(old);
                Put(at,kind);
                if (S.Lights.Remove(old)) S.Lights[at]=true;
                return;
            }
        }

        private void DressSquare()
        {
            // Stock posts used the iron kit before the timber set. Leave moved
            // and rotated builds alone, including their existing switch state.
            foreach (int at in new[] {31316,31325})
                if (Kind(at)=="neoni-streetlight" && Turn(at)==0)
                    S.Pieces[at]="lantern";
            foreach (var piece in S.Pieces)
                if (Z(piece.Key)==3 && piece.Value=="lantern") S.Lights[piece.Key]=true;
            SetBack(33054,"apple",33254,33253,33354);
            S.SquareFitted=true;
            Dirty=true;
        }

        // Apply once, after the legacy roads have moved their posts.
        // A moved, turned, replaced or switched-off pair is a player edit.
        private void SinglePost(int keep,int spare)
        {
            if (Kind(keep)!="lantern" || Kind(spare)!="lantern" || Turn(keep)!=0 || Turn(spare)!=0 ||
                !S.Lights.ContainsKey(keep) || !S.Lights.ContainsKey(spare)) return;
            S.Lights.Remove(spare);
            Remove(spare);
            // At the cottage gate the lamp replaced the end of a fence.
            if (spare==31051 && Kind(spare-1)=="picket" && Kind(keep+1)=="picket")
                Put(spare,"picket");
        }

        private void FitGardenLight()
        {
            // The old garden posts were fixed decorations outside the house
            // kit. Only upgrade the original pair beside the starter beds.
            S.GardenLighting=true;
            Dirty=true;
            if (Kind(2220)!="lane" || Kind(1921)!="neoni-porch-planter" ||
                !CropTile(Kind(2018)) || !CropTile(Kind(2022))) return;
            foreach (int p in new[]{2118,2122})
                if (At(p)!=p || Kind(p)!="lantern" || Turn(p)!=0 || S.Lights.ContainsKey(p) ||
                    S.Floors.ContainsKey(p) || Covered(p)) return;
            Remove(2122);
            S.Turns[2118]=2;
            S.Lights[2118]=true;
        }

        private void SpaceLanterns()
        {
            SinglePost(30619,30622); // cave
            SinglePost(31316,31617); // square
            SinglePost(31325,31222); // clinic
            SinglePost(31042,31338); // mill bank
            SinglePost(31929,32033); // south bend
            SinglePost(32039,32338); // south bridge
            SinglePost(31054,31051); // cottage gate
            SinglePost(32051,32048); // farm track
            SinglePost(32324,32328); // Neoni House
            S.SpacedLanterns=true;
            Dirty=true;
        }

        private void ClearStreets()
        {
            SetBack(31729,"lantern",31929,31829,31830);
            SetBack(31630,"neoni-streetside-planter",31531,31431,31331);
            SetBack(31127,"neoni-streetside-planter",30929,30930,30931);
            SetBack(31523,"neoni-streetlight",31325,31525,31322);
            SetBack(31117,"neoni-streetlight",31316,31215,31321);
            SetBack(31339,"guidepost",31342,31442);
            SetBack(31214,"roses",31217,30907);
            SetBack(31013,"lantern",30811,30810);
            SetBack(30621,"lantern",30622,30623);
            SetBack(31417,"neoni-public-bench",31317,31217);
            SetBack(31510,TownBoard,Board,31709);
            SetBack(31506,"guidepost",31405,31505);
            SetBack(31939,"roses",32042,32342,32343);
            SetBack(32331,"guidepost",32430,32330,32530);
            SetBack(32414,"lantern",32315,32316);
            SetBack(32419,"guidepost",32319,32219);
            SetBack(32523,"roses",32318,32217);
            SetBack(32526,"roses",32627,32528);
            SetBack(32712,"lantern",32711,32611);
            SetBack(32814,"roses",32714,33014);
            SetBack(32718,"roses",32618,33018);
            SetBack(32821,"lantern",32822,32722);
            SetBack(32827,"lantern",32727,32728);
            SetBack(32922,"roses",33122,33222);
            SetBack(32926,"roses",33126,33226);
            // Leave a clear landing between the greenhouse and the farm supplies.
            bool clear=true;
            foreach(int p in Cells(32556,Greenhouse))
                if (S.Floors.ContainsKey(p) || S.Cleared.Contains(p)) clear=false;
            if (clear)
            {
                SetBack(32756,"crates",32956,33056);
                if (Free(32757)) StreetItem(32556,Greenhouse);
            }
            S.WideStreets=true;
            Dirty=true;
        }

        private void MillFarm()
        {
            // Leave two full cottage frontages south of Mill Road. The side
            // gardens, orchard and vegetable rows have their own access gates.
            if (!S.Travel.ContainsKey(Cell(16,20,18)))
            {
                BuildCottage(30751,16);
                Put(161217,"neoni-single-bed");
                Put(161218,"neoni-bedside-table");
                Put(161222,"neoni-low-bookshelf");
                Put(161622,"neoni-coffee-table");
                Put(161422,"neoni-armchair");
                Put(161517,CounterTile);
                Put(161518,CounterTile);
            }
            foreach (int p in new[] {31049,31050,31055,31056,31443,31444,31445,31446,31447,
                31451,31452,31453,31454,31455,32443,32444,32445,32447,32448,32451,32453,32454,
                32943,32944,32945,32946,32947,32948,32951,32952,32953,32954})
                StreetItem(p,"picket");
            foreach (int p in new[] {31051,31054,31348,32048,32051,32542,32555})
                StreetItem(p,"lantern");
            StreetItem(30949,"roses");
            StreetItem(30955,"roses");
            StreetItem(31547,"neoni-porch-planter");
            StreetItem(31551,"neoni-porch-planter");
            StreetItem(31848,"guidepost");
            int crop=0;
            foreach (int p in new[] {32544,32546,32744,32746,32551,32553,32751,32753})
            {
                foreach (int d in BedOffsets)
                {
                    StreetItem(p+d,"neoni-grow-bed-mature");
                    if (Kind(p+d)=="neoni-grow-bed-mature")
                    {
                        S.Plantings[p+d]=(crop/2)*2;
                        if (Life.MarketBeds==null) Life.MarketBeds=new HashSet<int>();
                        Life.MarketBeds.Add(p+d);
                    }
                }
                crop++;
            }
        }

        private void ForestEdges()
        {
            foreach (int p in new List<int>(S.Pieces.Keys))
            {
                if (Z(p)!=0 && Z(p)!=3) continue;
                string kind=Kind(p);
                if (kind=="tree" || kind=="stone" || (Z(p)==3 && (kind=="apple" || kind=="canopy"))) Remove(p);
                else if (kind=="spent-tree" || kind=="spent-stone")
                    ClearResource(p,kind.Substring(6),S.Due.ContainsKey(p) ? S.Due[p] : Now);
            }
            MillFarm();
            StreetItem(30918,"roses");
            StreetItem(31214,"roses");
            StreetItem(31225,"neoni-porch-planter");
            StreetItem(31425,"neoni-streetside-planter");
            StreetItem(31718,"roses");
            // The square has a single flowering tree. Roadside orchards sit
            // beyond the frontages and leave a walkable strip along each lane.
            if (At(Cherry)==0) StreetItem(Cherry,"cherry");
            foreach (int p in new[] {30806,31304,31705,31909,32405,32608,33008,32918,
                32629,32931,32940,31539,30545,30548,31856,33054})
                StreetItem(p,"apple");
            Borders(3);
            for(int x=3;x<58;x++)
                for(int y=2;y<=4;y++)
                {
                    int p=Cell(3,x,y);
                    if (x>=33 && x<=39 || !Free(p) || At(p)!=0 || Reserved(p)) continue;
                    if (y<4 || x==6 || Scatter(x,y,54)%4!=0) Put(p,"canopy");
                }
            foreach (int c in Glades)
            {
                for(int dy=-3;dy<=3;dy++)
                    for(int dx=-4;dx<=4;dx++)
                    {
                        int p=c+dy*100+dx;
                        if (!Inside(p) || Perimeter(p) || Kind(p)!="canopy") continue;
                        if (4*dx*dx+6*dy*dy<=54+Scatter(X(p),Y(p),29)%13) Remove(p);
                    }
            }
            // Narrow passages out of the pockets behind the northern shops.
            foreach (int p in new[] {30710,30712,30812,30629,30729,30829,30929})
                if (Kind(p)=="canopy") Remove(p);
            // The stone end posts replace a narrow wedge of the old bank.
            // A traveller saved there steps onto the adjacent deck.
            if (Level==3 && Water(X(S.Player),Y(S.Player)))
                foreach (int top in Crossings)
                {
                    int row=Y(S.Player);
                    if (row==top-1 || row==top+BridgeRows)
                    {
                        Visit(Cell(3,X(S.Player),row<top ? top : row-1));
                        break;
                    }
                }
            // Only connected border woodland is permanent. Remove isolated
            // legacy trees and their collision, including clumps under apples.
            foreach (var item in new List<KeyValuePair<int,string>>(S.Pieces))
                if (item.Value=="apple")
                    for(int dy=-2;dy<=2;dy++)
                        for(int dx=-1;dx<=1;dx++)
                        {
                            int p=item.Key+dy*100+dx;
                            if (Inside(p) && !Perimeter(p) && Kind(p)=="canopy") Remove(p);
                        }
            KeepForestBorder(0);
            KeepForestBorder(3);
            foreach (int c in Glades)
            {
                if (c==33219 || c==30515) continue;
                if (Z(c)==0)
                {
                    PlantWild(c,"tree",0);
                    PlantWild(c,"stone",0);
                    PlantWild(c,"shrub",0);
                }
                else
                {
                    string[] wild={"tree","stone","shrub"};
                    int index=Array.IndexOf(Glades,c)%3;
                    PlantWild(c,wild[index],0);
                    PlantWild(c,wild[(index+1)%3],0);
                }
            }
        }

        // Leave paired grass walks at the spring, pavilion and either side of
        // the farm. Extra sites let the woods recover away from a cut stump.
        private static readonly int[] WoodSites={
            33105,33208,33406,33509,33704,33907,34105,34209,34011,
            33315,33513,33517,33716,33813,34015,34212,34218,34020,
            33121,33323,33520,33623,33821,34024,34222,34227,
            33229,33431,33528,33732,33829,34031,34128,34233,
            33243,33441,33544,33740,33843,34041,34244,
            33149,33347,33450,33648,33751,33947,34050,34247,34252,
            33256,33454,33557,33755,33957,34054,34256,
            33311,33117,33219,33707,33905,33718,34117,33726,33232,34109,
            33146,33746,34142,33653,33358,34158,
            34405,34508,34410,34515,34418,34521,34423,34428,34531,34433,
            34806,35009,34811,34914,34817,34920,34823,34928,34931,34933,
            35205,35212,35117,35220,35223,35329,35332,
            34440,34543,34449,34452,34555,34457,34757,34954,35057,
            34940,34842,35045,34848,34950,35239,35242,35248,35251,35255
        };

        private static readonly int[] MeadowTrees={30744,30551,30857,31643,31654,32057,32317,32805,33011,33042,33152};
        internal static bool TreeSite(int p)
        {
            return Array.IndexOf(WoodSites,p)>=0 || Array.IndexOf(MeadowTrees,p)>=0;
        }

        private void PlantWoods()
        {
            // Retire only untouched starter props. Leave moved or rotated
            // versions and any replacement furniture where the player put them.
            var old=new Dictionary<int,string> {
                {31723,"neoni-drinking-fountain"},{31313,"neoni-cafe-table-for-two"},
                {30929,"crates"},{30943,"crates"},{31839,"crates"},{32642,"crates"},
                {31029,"neoni-parts-shelf"}
            };
            foreach (var item in old)
                if (At(item.Key)==item.Key && Kind(item.Key)==item.Value && Turn(item.Key)==0)
                    Remove(item.Key);
            if (S.Lots[2]==30624) StreetItem(30730,"neoni-craft-workbench");
            if (Kind(32553)=="neoni-grow-bed-mature") StreetItem(32756,"crates");

            // Old saves ended at row 34. Open the former edge without
            // rerunning the town generator over any of the edited lots.
            for (int y=31;y<=34;y++)
                for (int x=4;x<=57;x++)
                {
                    int p=Cell(3,x,y);
                    if (Kind(p)=="canopy") Remove(p);
                }
            Borders(3,35);
            KeepForestBorder(3);
            foreach(int p in MeadowTrees) if (WildSlot(p)) Put(p,"tree");
            for(int i=0;i<WoodSites.Length;i++)
            {
                int p=WoodSites[i];
                if (i%7!=4 && WildSlot(p)) Put(p,"tree");
            }
            S.TownWoods=true;
            Dirty=true;
        }

        private void ExtendWoods()
        {
            // Open only the former edge and clear wild trunks from the new walks.
            foreach (int p in new List<int>(S.Pieces.Keys))
            {
                if (Z(p)!=3) continue;
                if (Kind(p)=="canopy" && Y(p)>=42 && Y(p)<=45 && X(p)>=4 && X(p)<=57) Remove(p);
                else if (Kind(p)=="tree" && TreeSite(p) && OnStreet(p)) Remove(p);
            }
            Borders(3,46);
            KeepForestBorder(3);
            foreach (int p in WoodSites)
                if (Y(p)>=44 && WildSlot(p)) Put(p,"tree");
            S.DeepWoods=true;
            Dirty=true;
        }

        internal const string Ridge="woodland-ridge";

        // The permanent north boundary and the ledges behind the mine form
        // one mountain. Project only existing solid terrain, leaving the door,
        // either shoulder of the path and any player edits in their own layer.
        internal static bool MineBank(int p)
        {
            return p>=30115 && p<=30525 && Math.Abs(X(p)-20)<=(Y(p)==1 ? 4 : 5);
        }

        internal bool RockEdge(int p)
        {
            string kind=Kind(p);
            return kind==Ridge || (kind=="canopy" && MineBank(p));
        }

        // Plan in small groups. A custom plot can interrupt a bluff without
        // rerolling any other part of the player's town. Each row is read
        // west to east. Rock, treeline, bench (two cells) and lantern.
        private void ForestLandmarks()
        {
            // The mine is set into a cut between the two northern shops.
            Outcrop(30214,"..TTTTTTTTT","..##########",".###########","...#....##");
            // Maple gate and the overlook on the inside of the bend.
            Outcrop(33402,"TT.","TTT...","TTT###","TT.###","TT..##");
            Outcrop(33313,"...####..","..#######","..##..","","","....B..L");
            // Two staggered toes give the bamboo trail a southern recess.
            Outcrop(34903,".###",".T####","....##","","T....TTTT","TTTTTTTTT","......T");
            Outcrop(35214,".##....","####.##",".######TT",".TTTTTTTT");
            // A stone shelf above the trout pier faces its approach.
            Outcrop(33227,"..##",".####..","..##.L");
            // Cedar pass. Leave a north-south cut at x52.
            Outcrop(33238,".###","#####","##.");
            Outcrop(33547,"..###...##TTTT","..###..##TTTTT",".###....##TTTT","..##...####TTT",".........#TTTT");
            Outcrop(33839,"..##",".B..L");
            // The wisteria bank shelters a pocket just off the bridge and
            // another at the end of the eastern path.
            Outcrop(34248,"##...##",".#####","..B..L");
            Outcrop(34854,"..TTTTT",".###TTT",".##.TTT","..#.TTT","....TTT");
            Outcrop(35244,".###...##","####..###","TTT###TTTTTT","TTTTTTTTTTTT");
            Outcrop(34943,"..##",".#");
            Outcrop(34927,"..##",".###.L");
            S.ForestLandmarks=true;
            Dirty=true;
        }

        private bool LandscapeSpace(int p)
        {
            if (!TownGround(p) || OnStreet(p) || TreeSite(p) || At(p)!=0 || Reserved(p) ||
                S.Floors.ContainsKey(p) || S.Cleared.Contains(p) || Dock(X(p),Y(p))>=0) return false;
            foreach (int d in Steps)
                if (S.Edges.ContainsKey(Edge(p,p+d))) return false;
            return true;
        }

        // Flood from the public crossing, independent of which floor was saved.
        // Retain approaches to objects as well as every open square outside
        // the candidate. River water cannot serve as an alternate route.
        private HashSet<int> TrailAccess(HashSet<int> plan,int start)
        {
            var seen=new HashSet<int> {start};
            var open=new Queue<int>();
            open.Enqueue(start);
            while (open.Count>0)
            {
                int p=open.Dequeue();
                foreach (int d in Steps)
                {
                    int q=p+d;
                    if (seen.Contains(q) || !Inside(q) || !Passage(p,q) || plan.Contains(q)) continue;
                    if (Traversable(q)) { seen.Add(q); open.Enqueue(q); }
                    else if (At(q)!=0 && Kind(q)!="canopy" && Kind(q)!=Ridge && Kind(q)!="pond")
                        seen.Add(-At(q));
                }
            }
            return seen;
        }

        private void Outcrop(int origin,params string[] rows)
        {
            var additions=new Dictionary<int,string>();
            var plan=new HashSet<int>();
            for (int row=0;row<rows.Length;row++)
                for (int col=0;col<rows[row].Length;col++)
                {
                    char c=rows[row][col];
                    int p=origin+row*100+col;
                    if (c=='.' || !LandscapeSpace(p)) continue;
                    if (c=='B')
                    {
                        if (!LandscapeSpace(p+1)) continue;
                        plan.Add(p+1);
                    }
                    additions.Add(p,c=='#' ? Ridge : c=='T' ? "canopy" : c=='B' ? "neoni-public-bench" : "lantern");
                    plan.Add(p);
                }
            // A permanent tree must be part of the border, never an isolated
            // unharvestable trunk left behind by an edited plot.
            var fringe=new HashSet<int>();
            var pending=new Queue<int>();
            foreach (var pair in additions)
                if (pair.Value=="canopy")
                {
                    fringe.Add(pair.Key);
                    foreach (int d in Steps) if (Kind(pair.Key+d)=="canopy") pending.Enqueue(pair.Key);
                }
            while (pending.Count>0)
            {
                int p=pending.Dequeue();
                if (fringe.Remove(p)) foreach (int d in Steps) pending.Enqueue(p+d);
            }
            foreach (int p in fringe) { plan.Remove(p); additions.Remove(p); }
            const int start=34635;
            if (plan.Count==0 || !Free(start)) return;
            var after=TrailAccess(plan,start);
            foreach (int p in TrailAccess(new HashSet<int>(),start))
                if (!plan.Contains(p) && !after.Contains(p)) return;
            foreach (var pair in additions)
                if (pair.Value=="neoni-public-bench" && !after.Contains(pair.Key+100) ||
                    pair.Value=="lantern" && !after.Contains(pair.Key+100) && !after.Contains(pair.Key+1) && !after.Contains(pair.Key-1)) return;
            foreach (var pair in additions) Put(pair.Key,pair.Value);
        }

        private bool Reforest(int origin)
        {
            int first=random.Next(WoodSites.Length);
            for(int i=0;i<WoodSites.Length;i++)
            {
                int p=WoodSites[(i+first)%WoodSites.Length];
                if (Distance(p,origin)<3 || !WildSlot(p)) continue;
                Put(p,"tree");
                return true;
            }
            return false;
        }

        private void KeepForestBorder(int z)
        {
            var linked=new HashSet<int>();
            var pending=new Queue<int>();
            foreach (var item in S.Pieces)
                if (Z(item.Key)==z && item.Value=="canopy" && Perimeter(item.Key))
                    pending.Enqueue(item.Key);
            while (pending.Count>0)
            {
                int p=pending.Dequeue();
                if (!linked.Add(p)) continue;
                foreach (int d in Steps) if (Kind(p+d)=="canopy") pending.Enqueue(p+d);
            }
            foreach (int p in new List<int>(S.Pieces.Keys))
                if (Z(p)==z && Kind(p)=="canopy" && !linked.Contains(p)) Remove(p);
        }

        private void StreetItem(int at,string kind)
        {
            foreach (int p in Cells(at,kind))
                if (!Free(p) || At(p)!=0 || Reserved(p)) return;
            Put(at,kind);
        }

        private bool WildSlot(int p)
        {
            if (Z(p)==0 && X(p)>=24 && X(p)<=33 && Y(p)>=19 && Y(p)<=25) return false;
            if (OnStreet(p) || !Inside(p) || (!InGlade(p) && !TreeSite(p)) || (Z(p)==3 && !TownGround(p)) || S.Cleared.Contains(p)) return false;
            for(int dy=-1;dy<=1;dy++)
                for(int dx=-1;dx<=1;dx++)
                {
                    int q=p+100*dy+dx;
                    if (!Free(q) || At(q)!=0 || Reserved(q) || S.Floors.ContainsKey(q) ||
                        (StepLeft>0 && q==Previous) || !Passage(q,q+1) || !Passage(q,q+100)) return false;
                }
            return true;
        }

        // Keep a continuous walking strip through the middle. Forest slots
        // never extend into the road or bridge approaches, even on reload.
        private bool PlantWild(int center,string kind,int avoid)
        {
            int[] slots={-102, -2, 199, -101, 101, 98, -200, 201, 2, -199, -201, 102, -99, 1};
            int first=avoid==0 ? Scatter(X(center),Y(center),kind=="tree" ? 27 : kind=="stone" ? 53 : 11)%slots.Length : random.Next(slots.Length);
            for(int i=0;i<slots.Length;i++)
            {
                int p=center+slots[(i+first)%slots.Length];
                if (Math.Abs(avoid-p)<=1 || (avoid!=0 && Distance(avoid,p)<3) || !WildSlot(p)) continue;
                if (Z(p)==3 && X(p)>=43)
                {
                    // Keep two-tile sightlines through the gates. These are
                    // layout choices only. Building here remains possible.
                    if (X(p)<=55 && (Y(p)==11 || Y(p)==12 || Y(p)==21 || Y(p)==22)) continue;
                    if (X(p)==49 || X(p)==50) continue;
                }
                if (Z(p)==3 && ((X(p)==6 && Y(p)>10) ||
                    (X(p)>=40 && X(p)<=42) || (Y(p)>=28 && Y(p)<=30) || (Y(p)<=8 && X(p)>=13 && X(p)<=28 && Y(p)>5))) continue;
                Put(p,kind);
                return true;
            }
            return false;
        }

        // Nothing occupies the harvested tile while a replacement waits.
        private void ClearResource(int at,string kind,long due)
        {
            Remove(at);
            S.Cleared.Remove(at);
            S.Cleared.Add(at);
            if (S.Cleared.Count>5) S.Cleared.RemoveAt(0);
            S.Regrowth.Add(new DiveGrowth {Origin=at,Kind=kind,Due=due});
            Dirty=true;
        }

        private void GrowResources(long now)
        {
            for (int i=S.Regrowth.Count-1;i>=0;i--)
            {
                DiveGrowth entry=S.Regrowth[i];
                if (entry.Due>now) continue;
                int first=random.Next(GrowthGlades.Count);
                bool grew=Z(entry.Origin)==3 && entry.Kind=="tree" && Reforest(entry.Origin);
                for (int j=0;j<GrowthGlades.Count && !grew;j++)
                {
                    int center=GrowthGlades[(first+j)%GrowthGlades.Count];
                    if (Z(center)==Z(entry.Origin)) grew=PlantWild(center,entry.Kind,entry.Origin);
                }
                if (grew) S.Regrowth.RemoveAt(i);
                else entry.Due=now+120;
                Dirty=true;
            }
        }
    }
}
