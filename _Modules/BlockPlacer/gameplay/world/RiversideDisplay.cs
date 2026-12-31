using System.Numerics;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// A render-only world. It has no Expedition, disk path or simulation clock.
// Generate the horizon locally. The host replays edits on return.
public sealed partial class RiversideDisplay(PlayRegion region)
{
    public Valley Land {get;}=new(region.Seed,region.Crystal,region.Relief){
        AllowDiscovery=false,Flat=region.Flat,VariedForest=region.VariedForest,ForestEdges=region.ForestEdges,
        Wetlands=region.Wetlands,JungleGrowth=region.JungleGrowth,RegionalTerrain=region.RegionalTerrain,VolcanicBiome=region.VolcanicBiome,ErodedCliffs=region.ErodedCliffs,MountainWindows=region.MountainWindows,CoastalSpires=region.CoastalSpires,WaterfallValleys=region.WaterfallValleys,StackedSpans=region.StackedSpans,WeatheredRanges=region.WeatheredRanges,CliffWeathering=region.CliffWeathering,RegionalSites=region.RegionalSites,SurfaceLandmarks=region.SurfaceLandmarks,SiteSupplies=region.SiteSupplies
    };
    public ExplorerState Self {get;}=new();
    public ExplorerState Other {get;}=new();
    PlayView? previous;
    readonly RiversideParts parts=new();
    readonly RiversideTrackView tracks=new();
    public IReadOnlyCollection<Valley.Route> Tracks=>tracks.Visible;
    readonly Dictionary<Valley.Belt,byte> nearbyBelts=[];

    void ShowBelts(PlayView view){
        if(view.Belts==null && !Land.HasBelts)return;
        if(previous?.Origin==view.Origin && view.Edits.Length==0 &&
            view.Belts.AsSpan().SequenceEqual(previous.Belts) && previous.Blocks.AsSpan().SequenceEqual(view.Blocks))return;
        nearbyBelts.Clear();
        ReadOnlySpan<byte> data=view.Belts;
        if(data.Length>Valley.BeltLimit || data.Length%4!=0)throw new InvalidDataException("Invalid drive belt list");
        var here=Cell.At(Self.Feet);
        for(;data.Length>0;data=data[4..]){
            int n=data[3]&15;
            if(n is <1 or >8 || data[3]>=128 || data[0] is <17 or >111 ||
                data[1] is <17 or >111 || data[2] is <17 or >111)throw new InvalidDataException("Invalid drive belt span");
            var start=here+new Cell(data[0]-64,data[1]-64,data[2]-64);
            var end=start+((data[3]&16)!=0?new Cell(0,n,0):new Cell(n,0,0));
            if(!Valley.Inside(start) || !Valley.Inside(end))throw new InvalidDataException("Belt outside world");
            nearbyBelts[new(start,end)]=data[3];
        }
        foreach(var old in Land.Belts.ToArray())if(!nearbyBelts.ContainsKey(old))Land.UnfitBelt(old);
        foreach(var (belt,flags) in nearbyBelts){
            // Endpoints can arrive on separate edit pages. Replica belts
            // have no stock of their own and never advance the host queue.
            if(Land.Pulley(belt.Start)!=belt && Land.FitBelt(belt.Start,belt.End,true)!=null)continue;
            var line=Land.Line(belt);
            line.Closed=(flags&32)!=0;line.Direction((flags&64)!=0);
        }
    }

    // A gate or wheel may span regions. Reserve the complete footprint at
    // once, including cells whose terrain edits have not arrived yet.
    void Clear(Cell at){
        if(!Valley.Inside(at))throw new InvalidDataException("Building outside world");
        var hub=Land.Hub(at);
        if(hub!=at)Land.Set(hub,Air);
        if(Land.Block(at)!=Air)Land.Set(at,Air);
    }
    internal void ShowBoundary(Cell cell,Boundary item){
        if(Land.BoundaryAt(cell)==item)return;
        if(!Valley.ValidBoundary(item))throw new InvalidDataException("Invalid boundary");
        var cells=BoundaryParts.Build(item,0);
        if(!cells.ContainsKey(cell))throw new InvalidDataException("Invalid boundary anchor");
        foreach(var at in cells.Keys)Clear(at);
        Land.RestoreBoundary(item);
    }
    internal void ShowBlock(Cell cell,Tile tile,BlockDesign? shape=null,bool shaft=false,Tile? build=null){
        if(!Valley.WorldTile(tile) || !Enum.IsDefined(tile) ||
            shaft && tile is not (Axle or RotaryQuern or BevelGear) && Valley.WheelRadius(build??tile)==0)throw new InvalidDataException("Invalid world tile");
        if(Land.Hub(cell)!=cell){
            if(tile==Air)return;
            Clear(cell);
        }
        if(Land.Block(cell)==tile && Land.ShaftAlongX(cell)==shaft && Land.SiteAt(cell)?.Plan==build &&
            (shape==null || shape.Equals(Land.DesignAt(cell))))return;
        // The new belt list is applied after the blocks. A pulley may already
        // have been removed and turned while the viewer was away.
        if(shaft && Land.Pulley(cell) is {} old)Land.UnfitBelt(old);
        if(Valley.WheelRadius(build??tile)>0){
            Clear(cell);
            foreach(var p in Valley.Sweep(cell,build??tile,shaft))Clear(p);
        }
        if(build is {} plan)Land.BeginBuild(cell,new(plan,[]),shaft);
        else if(shape!=null)Land.SetDesign(cell,shape,tile);
        else Land.Set(cell,tile,shaftX:shaft);
    }
    public void Show(PlayView view){
        if(view.Region!=region)throw new InvalidDataException("World changed during play");
        static void Pose(ExplorerState p,ExplorerPose pose){
            var at=new Vector3(pose.X,pose.Y,pose.Z);
            p.Distance+=Vector3.Distance(at,p.Feet);
            p.Feet=at;p.Yaw=pose.Yaw;p.Pitch=pose.Pitch;
        }
        Pose(Self,view.Self);
        if(previous==null || (previous.Origin+new Cell(6,5,6)).Region!=Cell.At(Self.Feet).Region)
            Land.TrimDisplay(Cell.At(Self.Feet));
        Self.Slots=view.Bar;Self.Selected=view.Selected;
        if((view.Other??view.Companion?.Pose) is {} other)Pose(Other,other);
        // Stale animal positions cannot veto a building the host accepted.
        if(view.Edits.Length>0)Land.Animals.ShowNearby([]);
        if(previous==null || previous.Origin!=view.Origin || !previous.Blocks.AsSpan().SequenceEqual(view.Blocks)){
            for(int y=0;y<PlayView.Width;y++)for(int z=0;z<PlayView.Width;z++)for(int x=0;x<PlayView.Width;x++){
                var cell=view.Origin+new Cell(x,y,z);
                if(!Valley.Inside(cell))continue;
                Tile tile=view.At(cell)!.Value;
                // The reach cube is a quick tile lookup. Full assemblies and
                // orientation changes come from the ordered edit records.
                if(previous?.At(cell)!=tile && !ColonyBlocks.Shaped(tile) && tile is not (BuildSite or Axle or RotaryQuern or BevelGear) &&
                    !Valley.Wheel(tile))ShowBlock(cell,tile);
            }
        }
        if(view.Edits.Length>0)RiversideEdits.Apply(view,parts,this);
        if((previous?.WetBeds!=null || view.WetBeds!=null) &&
            (previous?.Origin!=view.Origin || !view.WetBeds.AsSpan().SequenceEqual(previous.WetBeds)))
            Land.ShowWateredBeds(view);
        ShowBelts(view);
        tracks.Apply(view.Tracks);
        Land.ShowMills(view.Mills,Cell.At(Self.Feet));
        if(previous==null || !view.Piles.SequenceEqual(previous.Piles))Land.ShowPiles(view.Piles);
        Land.Animals.ShowNearby(view.Animals);
        ShowGuide(view.Guide);
        previous=view;
    }
}

public sealed partial class Valley
{
    // Display clients have no growth clock. The reach cube carries one bit
    // per tile only when it contains wet farmland. Refresh changed faces only.
    HashSet<Cell>? displayedWet;
    internal void ShowWateredBeds(PlayView view){
        const int n=PlayView.Width;
        var old=displayedWet;
        displayedWet=null;
        if(view.WetBeds is {} map){
            for(int i=0;i<map.Length;i++){
                uint bits=map[i];
                while(bits!=0){
                    int index=i*8+BitOperations.TrailingZeroCount(bits);
                    bits&=bits-1;
                    var at=view.Origin+new Cell(index%n,index/(n*n),index/n%n);
                    if(!Inside(at) || view.At(at) is not (Farmland or UnderworldFarmland))continue;
                    (displayedWet??=[]).Add(at);
                }
            }
        }
        if(old!=null)foreach(var at in old)if(displayedWet?.Contains(at)!=true)Changed?.Invoke(at);
        if(displayedWet!=null)foreach(var at in displayedWet)if(old?.Contains(at)!=true)Changed?.Invoke(at);
    }

    // Display worlds alone can discard edits. Leave one spare region outside
    // the streamed cube for gates and wheels straddling a region boundary.
    internal void TrimDisplay(Cell at){
        var c=at.Region;
        const int keep=3;
        foreach(var k in changes.Keys.ToArray()){
            if(Math.Abs(k.X-c.X)<=keep && Math.Abs(k.Y-c.Y)<=keep && Math.Abs(k.Z-c.Z)<=keep)continue;
            // Use the ordinary removal path to release indexed models, swept
            // cells, shafts and height records before regenerating this chunk.
            foreach(var p in changes[k].Keys.ToArray())
                if(changes[k][p]!=Air && Hub(p)==p)Set(p,Air);
            changes.Remove(k);
            terrain.Remove(k);
        }
        Trim(c.X,c.Z,keep,c.Y);
    }

    internal void ShowPiles(NearbyPile[] drops){
        piles.Clear();DropRevision++;
        long now=Environment.TickCount64;
        foreach(var d in drops){
            var pile=new GroundDrop(new(d.X,d.Y,d.Z),new(d.Item),d.Count);
            if(d.Hop is {Age:>=0 and <GroundDrop.HopMs} hop && float.IsFinite(hop.X+hop.Y+hop.Z))
                pile=pile with{Launch=new Vector3(hop.X,hop.Y,hop.Z),Started=now-hop.Age};
            StorePile(pile);
        }
    }
}

public sealed partial class Wildlife
{
    internal void ShowNearby(NearbyAnimal[] animals){
        active.Clear();
        foreach(var a in animals)active.Add(new Animal{Id=a.Id,Kind=a.Kind,Heading=a.Heading,Young=a.Young,
            Feet=new(a.X,a.Y,a.Z),Health=a.Health,Owner=a.Owner,Mutated=a.Mutated,Palette=a.Palette,SecondPalette=a.SecondPalette,
            Mode=a.Mode,Swimming=a.Swimming,Walking=a.Walking,Stride=a.Stride,FallSpeed=a.FallSpeed,Burrow=a.Burrow});
    }
}
