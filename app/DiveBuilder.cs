using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        internal const string Door = "open-sliding-doorway", Window = "long-window";
        internal const string PoolTile="pool", PondTile="garden-pond", CounterTile="neoni-counter";
        internal static bool Basin(string kind) { return kind==PoolTile || kind==PondTile; }
        private bool SwimmerAt(int tile)
        {
            return S.Player==tile || S.Her==tile || (StepLeft>0 && (Previous==tile || Together && PreviousHer==tile)) || (HerMotion>0 && PreviousHer==tile);
        }

        // Test the proposed shoreline before spending anything, including a
        // wall run that might separate the companion from the player's exit.
        private bool HasShore(int start,HashSet<int> footprint,bool addingWater,int moving,HashSet<int> edges)
        {
            if (!InWater(start)) return true;
            HashSet<int> wet=new HashSet<int> {start};
            Queue<int> open=new Queue<int>();
            open.Enqueue(start);
            while (open.Count!=0)
            {
                int p=open.Dequeue();
                foreach (int step in Steps)
                {
                    int q=p+step;
                    if (wet.Contains(q) || !Inside(q) || !Passage(p,q) || (edges!=null && edges.Contains(Edge(p,q)))) continue;
                    if (footprint!=null && footprint.Contains(q))
                    {
                        if (!addingWater) continue;
                    }
                    else if (Free(q) || (moving!=0 && At(q)==moving)) return true;
                    else if (!InWater(q)) continue;
                    wet.Add(q);
                    open.Enqueue(q);
                }
            }
            return false;
        }

        // Water can join on any side, even across an irregular shoreline. Its
        // occupancy remains per cell, so lifting one square leaves the rest intact.
        internal int WaterMask(int p,string kind,int moving=0,HashSet<int> preview=null)
        {
            int mask=0;
            for (int d=0;d<4;d++)
            {
                int q=p+Steps[d];
                if (q!=moving && (Kind(q)==kind || preview!=null && preview.Contains(q)) && !S.Edges.ContainsKey(Edge(p,q))) mask|=1<<d;
            }
            return mask;
        }
        internal int Seated;
        internal bool CanBuild { get { return Level<=2 || Level>=7; } }

        internal static bool Perimeter(int tile)
        {
            Rectangle b=Bounds(Z(tile));
            return X(tile)==b.Left || X(tile)==b.Right-1 || Y(tile)==b.Top || Y(tile)==b.Bottom-1;
        }

        // The fixed town walls still own the outside row and portal. Draw their
        // inner face on the same edges as a partition added by the player.
        private void TownRooms()
        {
            for (int z=7;z<12;z++) TownWalls(z);
            // Leave a full aisle in front of both booths and turn the desk chairs
            // toward the central aisle. These rooms were fixed before format 7.
            foreach (int x in new[] {17,22})
            {
                int table=Cell(8,x,15);
                if (Kind(table)!="neoni-cafe-table-for-two" || At(table+200)!=table+200) continue;
                Remove(table); Remove(table+200);
                Put(table+100,"neoni-cafe-table-for-two");
            }
            if (Kind(91517)=="neoni-workstation-east" && Kind(91522)=="neoni-workstation-west")
            {
                S.Pieces[91517]="neoni-workstation-west";
                S.Pieces[91522]="neoni-workstation-east";
            }
        }

        private void TownWalls(int z)
        {
            Rectangle b=Bounds(z);
            for (int x=b.Left+1;x<b.Right-1;x++)
            {
                int north=Cell(z,x,b.Top+1), south=Cell(z,x,b.Bottom-2);
                S.Edges[Edge(north,north-100)]="apartment-outer";
                S.Edges[Edge(south,south+100)]=x==20 ? Door : "apartment-outer";
            }
            for (int y=b.Top+1;y<b.Bottom-1;y++)
            {
                int west=Cell(z,b.Left+1,y), east=Cell(z,b.Right-2,y);
                S.Edges[Edge(west,west-1)]=S.Edges[Edge(east,east+1)]=y==14 || y==16 ? Window : "apartment-outer";
            }
        }

        internal static bool Seat(string kind)
        {
            return kind==OfficeChair || kind=="neoni-armchair" || kind=="neoni-dining-chair" || kind=="neoni-three-seat-sofa" ||
                kind=="neoni-corner-sofa" || kind=="neoni-cafe-booth" || kind=="neoni-waiting-room-chairs" ||
                kind=="neoni-public-bench" || kind=="neoni-dining-set" || kind=="neoni-cafe-table-for-two" ||
                kind.StartsWith("neoni-workstation-");
        }

        private void Sit(int at)
        {
            if (Seated!=0) { Seated=0; Message="Standing"; return; }
            string kind=Kind(at);
            for (int i=0;i<4;i++)
            {
                int p=S.Player+Steps[i];
                if (At(p)!=at || !Passage(S.Player,p)) continue;
                // Keep the free approach square as the saved position and stand-up spot.
                Seated=p;
                S.Facing=kind==OfficeChair ? Turn(at) : kind.StartsWith("neoni-workstation-") ? Array.IndexOf(Faces,kind.Substring("neoni-workstation-".Length)) :
                    kind=="neoni-dining-set" || kind=="neoni-cafe-table-for-two" ? i : (2+Turn(at))%4;
                if (S.Facing<0) S.Facing=i;
                StepLeft=0; Walk=0;
                Message="F or walk to stand";
                return;
            }
        }

        // Test a proposed change without modifying the save or charging materials.
        // Compare reachable seats so an older blocked chair can still be repaired.
        private HashSet<int> Accessible(HashSet<int> footprint,int moving,int target,HashSet<int> edges)
        {
            HashSet<int> reached=new HashSet<int>();
            Queue<int> open=new Queue<int>();
            open.Enqueue(S.Player);
            reached.Add(S.Player);
            while (open.Count!=0)
            {
                int here=open.Dequeue();
                foreach (int step in Steps)
                {
                    int p=here+step;
                    if (!Inside(p) || reached.Contains(p) || !Passage(here,p) || (edges!=null && edges.Contains(Edge(here,p)))) continue;
                    if (footprint!=null && footprint.Contains(p)) { reached.Add(-target); continue; }
                    int at=At(p);
                    if (at!=0 && at!=moving && !Traversable(p)) { reached.Add(-at); continue; }
                    reached.Add(p);
                    open.Enqueue(p);
                }
            }
            return reached;
        }

        private bool AccessAfter(int at,string kind,int turn,int moving,HashSet<int> edges,HashSet<int> footprint=null)
        {
            if (CropTile(kind) || kind==FarmGate) return true;
            if (at!=0 && footprint==null) footprint=new HashSet<int>(Cells(at,kind,turn));
            bool water=Basin(kind);
            if (!HasShore(S.Player,footprint,water,moving,edges) || !HasShore(S.Her,footprint,water,moving,edges))
            { Message="Leave a way out of the water"; return false; }
            HashSet<int> after=Accessible(water ? null : footprint,moving,at,edges);
            if (Level>=7 && (!after.Contains(-Cell(Level,20,18)) || (Level<12 &&
                (!after.Contains(-Cell(Level,19,13)) || !after.Contains(-Cell(Level,20,13))))))
            { Message="Leave a route to the exit and shopkeeper"; return false; }
            if (Level==3 && !TownAccess(after,footprint,at,moving)) return false;
            if (Seat(kind) && !after.Contains(-at)) { Message="Leave a clear way to the seat"; return false; }
            HashSet<int> before=null;
            foreach (var item in S.Pieces)
            {
                if (Z(item.Key)!=Level || item.Key==moving || !Seat(item.Value) || after.Contains(-item.Key)) continue;
                if (before==null) before=Accessible(null,0,0,null);
                if (before.Contains(-item.Key)) { Message="Leave a clear way to the seat"; return false; }
            }
            return true;
        }
        internal static bool EdgeTool(string kind)
        {
            return kind == "apartment" || kind == "apartment-outer" || kind == Door || kind == Window;
        }

        internal static bool FloorTile(string kind)
        {
            return kind == "grass" || kind == "wood-planks" || kind == "flagstone" || kind == "cobblestone" ||
                kind == "floor-steel-tile" || kind == "floor-wood-floor" || kind == "floor-sterile-tile" || kind == "floor-slate-tile";
        }

        // Store each shared boundary once. Even keys run across the top of a tile,
        // odd keys down its left. Walking and interacting query the same edge.
        internal static int Edge(int a, int b) { return 2*Math.Max(a,b) + (Math.Abs(a-b)==1 ? 1 : 0); }
        internal bool Passage(int a, int b)
        {
            string kind;
            return !S.Edges.TryGetValue(Edge(a,b),out kind) || kind == Door;
        }

        internal static bool Sofa(string kind)
        {
            return kind=="neoni-corner-sofa" || kind=="neoni-three-seat-sofa" || kind=="neoni-armchair";
        }

        internal static bool Counter(string kind)
        {
            return kind==CounterTile || kind==Pantry || kind=="counter" || kind=="neoni-sink-counter" || kind=="neoni-straight-counter" ||
                kind=="neoni-corner-counter" || kind=="neoni-cafe-service-counter" || kind=="neoni-clinic-reception" ||
                kind=="neoni-bathroom-vanity" || kind==Stations[0] || kind=="neoni-starter-refrigerator";
        }

        // Compare the facing of the end that actually touches us. The second
        // arm of a corner points a quarter turn away from the first.
        internal bool Joined(int tile,int step,int turn,string kind,int moving=0)
        {
            int next=tile+step, at=At(next);
            if (at==0 || at==moving || S.Edges.ContainsKey(Edge(tile,next))) return false;
            string adjacent=Kind(next);
            if (kind!=adjacent && !(Sofa(kind) && Sofa(adjacent)) && !(Counter(kind) && Counter(adjacent)) &&
                !(Station(kind)==2 && Station(adjacent)==2)) return false;
            int other=Turn(at);
            if (adjacent!="neoni-corner-sofa" && adjacent!="neoni-corner-counter")
                return turn==other && Math.Abs(step)==Math.Abs(Steps[(turn+1)%4]);
            int across=Steps[(other+1)%4], down=Steps[(other+2)%4];
            int elbow=at-Math.Min(across,0)-Math.Min(down,0);
            return (next==elbow+across && step==-across && turn==other) ||
                (next==elbow+down && step==-down && turn==(other+3)%4);
        }

        internal void BuildEdge(int a,int b,string kind,int span=0)
        {
            if (Distance(a,b)!=1) return;
            int stride=Math.Sign(span)*(Math.Abs(a-b)==1 ? 100 : 1);
            var edges=new HashSet<int>();
            for (int i=0;i<=Math.Abs(span);i++) edges.Add(Edge(a+i*stride,b+i*stride));
            BuildEdges(edges,kind);
        }

        internal int WallCost(HashSet<int> edges,bool lift)
        {
            int boards=0;
            foreach (int edge in edges)
                if (S.Edges.ContainsKey(edge)==lift) boards+=lift ? -1 : 1;
            return boards;
        }

        // Validate every leg together. Backtracking, shared corners and
        // reaching an existing wall must not charge for an edge twice.
        internal void BuildEdges(HashSet<int> edges,string kind)
        {
            bool lift=kind=="remove";
            if (!CanBuild || edges.Count==0 || (!lift && !EdgeTool(kind))) return;
            int boards=WallCost(edges,lift), first=0;
            foreach (int edge in edges)
            {
                int p=edge/2,q=p-((edge&1)==0 ? 100 : 1);
                if (Z(p)!=Level || !Inside(p) || !Inside(q)) { Message="Outside the map"; return; }
                if (Level>=7 && (Perimeter(p) || Perimeter(q))) { Message="Keep the outside walls intact"; return; }
                if (!lift && At(p)!=0 && At(p)==At(q)) { Message="Move the furniture first"; return; }
                first=p;
            }
            if (lift && boards==0) { Message="No wall on that edge"; return; }
            if (boards>S.Boards) { Message="Need "+(boards-S.Boards)+" more boards"; return; }
            if (!lift && kind!=Door && !AccessAfter(0,"",0,0,edges)) return;
            S.Boards-=boards;
            foreach (int edge in edges)
                if (lift) S.Edges.Remove(edge);
                else S.Edges[edge]=kind;
            Revision++;
            Dirty=true;
            HouseEdited(first);
            Message="House updated";
        }

        private void TileHome()
        {
            HashSet<int> tiles = new HashSet<int>();
            foreach (var tile in S.Floors) if (tile.Value==PlanFloor) tiles.Add(tile.Key);
            if (tiles.Count==0) return;
            S.Modular=true;
            foreach (int p in tiles)
            {
                int room = RoomAt(p);
                S.Floors[p] = room==1 ? "floor-sterile-tile" : room==4 ? "floor-steel-tile" :
                    room==3 || room>=5 ? "floor-wood-floor" : "floor-slate-tile";
                foreach (int step in Steps)
                {
                    int next = p+step, other = RoomAt(next);
                    if (other==room || (other>=0 && !tiles.Contains(next))) continue;
                    int start = Math.Min(p,next);
                    bool across = Math.Abs(step)==1;
                    if (across && start==1120 || !across && (start==1719 || start==1720 || start==1819 || start==1820)) continue;
                    bool door = across ? start==1125 || start==1330 : start==1022 || start==1123 || start==1619;
                    bool window = across ? start==913 || start==1130 :
                        start==616 || start==622 || start==928 || start==1616 || start==1623 || start==1528;
                    S.Edges[Edge(p,next)] = door ? Door : window ? Window : other<0 ? "apartment-outer" : "apartment";
                }
            }

            // Leave any edited format 6 layout exactly where the player put it.
            foreach (var item in OriginalFurniture)
                if (At(item.Key)!=item.Key || Kind(item.Key)!=item.Value) return;
            int area=0;
            foreach (Rectangle room in Rooms) area+=room.Width*room.Height;
            if (tiles.Count!=area) return;
            if (Kind(1024)=="neoni-washing-machine" && Kind(1025)=="neoni-clothes-dryer")
            {
                S.Edges.Remove(Edge(1024,1124));
                S.Edges.Remove(Edge(1025,1125));
                S.Edges[Edge(924,1024)]=S.Edges[Edge(925,1025)]=S.Edges[Edge(1023,1024)]="apartment";
            }
            if (Kind(1225)=="neoni-bedside-table" && Kind(1525)=="neoni-bedside-table")
            {
                Remove(1225);
                Remove(1525);
            }
            if (Free(1714) && !Reserved(1714)) Put(1714,"neoni-porch-planter");
            if (Free(1226) && !Reserved(1226)) Put(1226,"neoni-3d-printer");
            if (Free(1230) && !Reserved(1230)) Put(1230,"neoni-soldering-station");
            // Replace only intact groups. A moved table or a new item in its destination stays put.
            if (Kind(714)=="neoni-straight-counter" && Kind(814)=="neoni-kitchen-bin" && Free(815) && !Reserved(815))
            {
                Remove(714); Remove(814);
                Put(714,"neoni-corner-counter");
                S.Turns[914]=S.Turns[1014]=3;
            }
            if (Kind(1214)=="neoni-armchair" && Kind(1215)=="neoni-three-seat-sofa" &&
                Kind(1314)=="neoni-armchair" && Kind(1315)=="neoni-coffee-table" &&
                Free(1218) && !Reserved(1218) && Free(1416) && Free(1417) && !Reserved(1416) && !Reserved(1417))
            {
                Remove(1214); Remove(1215); Remove(1314); Remove(1315);
                Put(1214,"neoni-corner-sofa"); Put(1216,"neoni-three-seat-sofa"); Put(1416,"neoni-coffee-table");
                S.Turns[1414]=3;
            }
            if (Kind(1421)=="neoni-workstation-east") S.Pieces[1421]="neoni-workstation-west";
            if (Kind(HomeBed)=="neoni-queen-bed") S.Turns[HomeBed]=1;
            if (Kind(1227)==Stations[2] && Free(1027) && Free(1028) && Free(1029) &&
                !Reserved(1027) && !Reserved(1028) && !Reserved(1029))
            {
                Remove(1227);
                Put(1027,Stations[2]);
            }
            Revision++;
        }

        internal int Turn(int at)
        {
            int value;
            return S.Turns.TryGetValue(at,out value) ? value : 0;
        }

        internal Size Foot(string kind, int turns)
        {
            Size size = Foot(kind);
            return (turns & 1)==0 ? size : new Size(size.Height,size.Width);
        }

        internal bool Movable(int at)
        {
            string kind = Kind(at);
            if (Level==3) return TownMovable(at);
            return at!=0 && At(at)==at && Z(at)==Level && CanBuild && (CropTile(kind) || Array.IndexOf(Kit,kind)>=0) &&
                !(Basin(kind) && SwimmerAt(at)) &&
                !S.Travel.ContainsKey(at) && kind!="wall" && kind!="open-oak-door" && (CropTile(kind) || !S.Due.ContainsKey(at));
        }

        internal bool CanFit(int at, string kind, int turns, int moving)
        {
            if (Level!=0 && FarmPiece(kind)) return false;
            if (Level==3) return TownFits(at,kind,turns,moving);
            if (Level>=7 && (kind=="stairs up" || kind=="stairs down")) return false;
            foreach (int tile in Cells(at,kind,turns))
            {
                if (Z(tile)!=Level || !Inside(tile) || (At(tile)!=0 && At(tile)!=moving) ||
                    Reserved(tile) && !(moving==S.Bed && tile==S.Wake && tile!=S.Player && tile!=S.Her)) return false;
                if (X(tile)>X(at) && S.Edges.ContainsKey(Edge(tile,tile-1))) return false;
                if (Y(tile)>Y(at) && S.Edges.ContainsKey(Edge(tile,tile-100))) return false;
            }
            return true;
        }

        internal static string NextFacing(string kind)
        {
            if (!kind.StartsWith("neoni-workstation-") && !kind.StartsWith("neoni-television-")) return kind;
            string[] facing = {"north","east","south","west"};
            int split = kind.LastIndexOf('-')+1;
            return kind.Substring(0,split)+facing[(Array.IndexOf(facing,kind.Substring(split))+1)%4];
        }

        internal bool Relocate(int from, int at, string kind, int turns)
        {
            if (!Movable(from)) return false;
            if (Level==3) return MoveTown(from,at,kind,turns);
            string expected = Kind(from);
            for (int i=0; i<3 && expected!=kind; i++) expected=NextFacing(expected);
            if (expected!=kind || !CanFit(at,kind,turns,from)) { Message="Choose a clear space"; return false; }
            if (!AccessAfter(at,kind,turns,from,null)) return false;
            int wake = 0;
            if (from==S.Bed)
            {
                HashSet<int> bed = new HashSet<int>(Cells(at,kind,turns));
                foreach (int p in bed)
                    foreach (int step in Steps)
                    {
                        int q=p+step;
                        if (wake==0 && Inside(q) && !bed.Contains(q) && (Free(q) || At(q)==from) && Passage(p,q)) wake=q;
                    }
                if (wake==0) { Message="Leave room to get out of bed"; return false; }
            }
            CarryTops(from,at,turns);
            ShiftPiece(from,at,kind,turns);
            if (from==S.Bed) { S.Bed=at; S.Wake=wake; }
            Dirty=true;
            Message="Furniture moved";
            return true;
        }
    }
}
