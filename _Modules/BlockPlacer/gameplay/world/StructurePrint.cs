using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public readonly record struct PrintBlock(int X,int Y,int Z,Tile Kind);
public sealed record StructurePrint(string Name,PrintBlock[] Blocks)
{
    public const int Limit=32;
    public static bool Material(Tile kind)=>Valley.BrushMaterial(kind) || kind is Log or Birch or CopperRoof or Mud;
    public bool Valid(){
        if(Name==null || !Valley.ValidLabel(Name) || Blocks is not {Length:>0 and <=2048})return false;
        var seen=new HashSet<Cell>();
        foreach(var b in Blocks)
            if((uint)b.X>=24 || (uint)b.Y>=24 || (uint)b.Z>=24 || !Material(b.Kind) ||
                !seen.Add(new(b.X,b.Y,b.Z)))return false;
        return Blocks.Min(b=>b.X)==0 && Blocks.Min(b=>b.Y)==0 && Blocks.Min(b=>b.Z)==0;
    }
    public StructurePrint TurnRight()=>this with{Blocks=Layout(1)
        .Select(p=>new PrintBlock(p.Offset.X,p.Offset.Y,p.Offset.Z,p.Kind)).ToArray()};
    public StructurePrint Mirror(){
        int edge=Size(0).X-1;
        return this with{Blocks=Blocks.Select(p=>p with{X=edge-p.X}).ToArray()};
    }
    public StructurePrint? Replace(Tile from,Tile to){
        if(from==to || !Material(to) || !Blocks.Any(p=>p.Kind==from))return null;
        return this with{Blocks=Blocks.Select(p=>p.Kind==from?p with{Kind=to}:p).ToArray()};
    }
    public Cell Size(int turn){
        int w=Blocks.Max(b=>b.X)+1,d=Blocks.Max(b=>b.Z)+1,h=Blocks.Max(b=>b.Y)+1;
        return turn%2==0?new(w,h,d):new(d,h,w);
    }
    public IEnumerable<(Cell Offset,Tile Kind)> Layout(int turn){
        var size=Size(turn);
        foreach(var b in Blocks){
            Cell at=turn switch{
                1=>new(size.X-1-b.Z,b.Y,b.X),
                2=>new(size.X-1-b.X,b.Y,size.Z-1-b.Z),
                3=>new(b.Z,b.Y,size.Z-1-b.X),
                _=>new(b.X,b.Y,b.Z)
            };
            yield return (at,b.Kind);
        }
    }
}

public sealed partial class ExplorerState
{
    public List<StructurePrint> Prints {get;init;}=[];
    public string CopyName(string source){
        for(int i=1;;i++){
            string suffix=i==1?" copy":" copy "+i;
            int cut=Math.Min(24-suffix.Length,source.Length);
            if(char.IsHighSurrogate(source[cut-1]))cut--;
            string name=source[..cut].TrimEnd()+suffix;
            if(!Prints.Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))return name;
        }
    }
    internal bool ValidPrints()=>Prints is {Count:<=StructurePrint.Limit} && Prints.All(s=>s!=null && s.Valid()) &&
        Prints.Select(s=>s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Prints.Count;
    public string? SavePrint(StructurePrint draft){
        if(!draft.Valid())return "Choose a name up to 24 characters";
        if(Prints.Any(s=>s.Name.Equals(draft.Name,StringComparison.OrdinalIgnoreCase)))return "That name is already in use";
        if(Prints.Count>=StructurePrint.Limit)return "Blueprint library full";
        Prints.Add(draft);return null;
    }
}

public sealed partial class Valley
{
    public string? CapturePrint(ExplorerState actor,Cell a,Cell b,out StructurePrint? draft){
        draft=null;
        if(!actor.Creative || actor.Held()!=BuilderHammer)return "Equip the Creative hammer";
        if(!Inside(a) || !Inside(b) || Math.Abs((long)a.X-b.X)>=24 ||
            Math.Abs((long)a.Y-b.Y)>=24 || Math.Abs((long)a.Z-b.Z)>=24)return "Limit 24 blocks per side";
        int x0=Math.Min(a.X,b.X),y0=Math.Min(a.Y,b.Y),z0=Math.Min(a.Z,b.Z);
        var cells=new List<PrintBlock>();
        for(int x=x0;x<=Math.Max(a.X,b.X);x++)
        for(int z=z0;z<=Math.Max(a.Z,b.Z);z++)
        for(int y=y0;y<=Math.Max(a.Y,b.Y);y++){
            var c=new Cell(x,y,z);
            if(Warded(c) || Lot(c)!=null || BoundaryAt(c)!=null || SiteAt(c)!=null ||
                OnTrack(c) || InBelt(c) || TransportBusy(c) || wheelCells.ContainsKey(c))return "Keep clear of wards, sites and routes";
            var kind=Block(c);
            if(kind==Air)continue;
            if(!StructurePrint.Material(kind))return $"Cannot copy {kind} · mark plain building blocks";
            if(cells.Count==2048)return "Limit 2048 building blocks";
            cells.Add(new(x-x0,y-y0,z-z0,kind));
        }
        if(cells.Count==0)return "Choose a build first";
        int dx=cells.Min(t=>t.X),dy=cells.Min(t=>t.Y),dz=cells.Min(t=>t.Z);
        int number=actor.Prints.Count+1;
        while(actor.Prints.Any(s=>s.Name.Equals("Structure "+number,StringComparison.OrdinalIgnoreCase)))number++;
        draft=new("Structure "+number,cells.Select(t=>new PrintBlock(t.X-dx,t.Y-dy,t.Z-dz,t.Kind)).ToArray());
        return null;
    }
    public string? ProjectPrint(ExplorerState[] players,int seat,StructurePrint print,Cell origin,int turn,
        out BrushStroke? stroke,bool staged=false){
        stroke=null;
        if((uint)seat>=players.Length || players[seat].Held()!=BuilderHammer || (uint)turn>3 ||
            !players.Any(p=>p.Prints.Contains(print)) || !print.Valid())return "Choose a saved structure and equip the hammer";
        var changes=new List<BrushCell>(print.Blocks.Length);
        foreach(var (offset,kind) in print.Layout(turn)){
            var at=origin+offset;
            if(!Inside(at))return "Outside the world";
            var existing=Block(at);
            if(existing!=Air && (!staged || existing!=kind))return "Choose an empty site";
            bool edited=Touched(at);
            if(BrushSpace(at,existing,edited,players) is {} issue)return issue;
            if(existing==Air)changes.Add(new(at,Air,kind,edited));
        }
        if(changes.Count==0)return "Already built";
        stroke=new(this,players[seat],changes){Print=print,Creative=players[seat].Creative};
        return null;
    }
}
