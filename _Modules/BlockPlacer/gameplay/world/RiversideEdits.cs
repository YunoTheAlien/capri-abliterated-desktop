using System.Buffers.Binary;
using Region=(int X,int Y,int Z);

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    internal IReadOnlyDictionary<Cell,Tile>? EditedRegion(Region key)=>changes.GetValueOrDefault(key);
}

// The terrain generator supplies the horizon. Stream only changes, including air.
// The snapshot centre is within 47 blocks of any cell in the five-region cube.
internal sealed class RiversideEdits
{
    internal static readonly Region[] Regions=(from x in Enumerable.Range(-2,5)
                                    from y in Enumerable.Range(-2,5)
                                    from z in Enumerable.Range(-2,5)
                                    orderby x*x+y*y+z*z select (x,y,z)).ToArray();
    readonly Dictionary<Region,int> sent=[];
    readonly HashSet<Cell> dirty=[];
    Region? centre;
    const int Width=5;
    internal const int Limit=5000;
    readonly RiversideParts parts=new();
    internal void Changed(Cell at){
        if(parts.Pending==at)parts.Cancel();
        if(sent.ContainsKey(at.Region))dirty.Add(at);
    }
    static bool Near(Region a,Region b)=>Math.Abs(a.X-b.X)<=2 && Math.Abs(a.Y-b.Y)<=2 && Math.Abs(a.Z-b.Z)<=2;
    public byte[] Read(Valley land,Cell here,int motionBytes){
        int budget=Limit-motionBytes;
        var middle=here.Region;
        if(centre!=middle){
            centre=middle;
            foreach(var key in sent.Keys.Where(k=>!Near(k,middle)).ToArray())sent.Remove(key);
            dirty.RemoveWhere(p=>!Near(p.Region,middle));
        }
        byte[]? bytes=null;
        int n=0;
        bool Add(Cell p,Tile kind){
            bytes??=new byte[budget];
            int begin=n;
            bytes[n++]=(byte)(64+p.X-here.X);
            bytes[n++]=(byte)(64+p.Y-here.Y);
            bytes[n++]=(byte)(64+p.Z-here.Z);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(n),(ushort)ModArt.Shared(kind));
            n+=2;
            // Each coordinate uses seven bits. The spare bits select a plan
            // shape, fitted detail and east-west shaft respectively.
            if(land.ShaftAlongX(p))bytes[begin+2]|=128;
            if(kind==Tile.CustomBlock && land.DesignAt(p) is {} design){
                var site=land.Lot(p);
                var d=site==null?default:new Cell(p.X-site.Front.X,p.Y-site.Front.Y,p.Z-site.Front.Z);
                if(parts.Pending==null && site?.Parcel is {Design:<=255} parcel &&
                    parcel.Plan.Shapes.TryGetValue(d,out var shape) && shape.Equals(design)){
                    bytes[begin]|=128;
                    bytes[n++]=(byte)parcel.Design;
                    // Keep the original 0..8 codes for pre-upgrade layouts.
                    bool tiered=parcel.TierPlan && VillagePlan.Workplace(parcel.Design);
                    bytes[n++]=(byte)(parcel.Style+3*(parcel.Level-1)+(tiered?128:0)+(parcel.TierPlan && parcel.AccessPlan?64:0)+
                        (parcel.TierPlan && parcel.AccessPlan && parcel.FinishPlan && parcel.Design<VillagePlan.Colony?32:0)+
                        (parcel.Design==VillagePlan.Windmill && parcel.WindPlan?16:0));
                    bytes[n++]=(byte)(64+d.X);bytes[n++]=(byte)(64+d.Y);bytes[n++]=(byte)(64+d.Z);
                }else{
                    bytes[begin+1]|=128;
                    n+=parts.Write(p,design,bytes.AsSpan(n));
                }
            }else if(BoundaryParts.Supports(kind)){
                bytes[begin+1]|=128;
                RiversideBoundary.Write(bytes.AsSpan(n),p,land.BoundaryAt(p)!);
                n+=RiversideBoundary.Size;
            }else if(ColonyBlocks.Decor(kind)){
                bytes[begin+1]|=128;
                bytes[n++]=(byte)ColonyBlocks.Pose(kind,land.DesignAt(p)!);
            }else if(kind==Tile.BuildSite){
                bytes[begin+1]|=128;
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(n),(ushort)land.SiteAt(p)!.Plan);n+=2;
            }
            return budget-n<Width+RiversideParts.Minimum;
        }
        if(parts.Pending is {} at){
            if(!Near(at.Region,middle))parts.Cancel();
            else if(Add(at,Tile.CustomBlock))return bytes![..n];
        }
        // Coalesce repeated changes. A revision during a multi-page transfer
        // must not restart that region and starve the rest of the village.
        foreach(var p in dirty){
            dirty.Remove(p);
            if(Add(p,land.Hub(p)==p?land.Block(p):Tile.Air))return bytes![..n];
        }
        foreach(var d in Regions){
            Region key=(middle.X+d.X,middle.Y+d.Y,middle.Z+d.Z);
            if(land.EditedRegion(key) is not {} edits)continue;
            int offset=sent.GetValueOrDefault(key);
            if(offset==edits.Count)continue;
            foreach(var (cell,tile) in edits.Skip(offset)){
                sent[key]=++offset;
                if(Add(cell,tile))return bytes![..n];
            }
        }
        return bytes==null?[]:bytes[..n];
    }

    public static void Apply(PlayView view,RiversideParts parts,RiversideDisplay display){
        ReadOnlySpan<byte> data=view.Edits;
        if(data.Length>Limit)throw new InvalidDataException("Invalid edit list");
        var here=view.Origin+new Cell(6,5,6);
        while(!data.IsEmpty){
            var record=RiversideParts.Take(ref data,Width);
            var cell=here+new Cell((record[0]&127)-64,(record[1]&127)-64,(record[2]&127)-64);
            if(!Valley.Inside(cell) || !Near(here.Region,cell.Region))throw new InvalidDataException("Invalid edit position");
            var tile=(Tile)BinaryPrimitives.ReadUInt16LittleEndian(record[3..]);
            bool plan=record[0]>=128,detail=record[1]>=128,shaft=record[2]>=128;
            BlockDesign? shape=null;
            Tile? build=null;
            if(plan){
                var fields=RiversideParts.Take(ref data,Width);
                bool tiered=(fields[1]&128)!=0;
                bool access=(fields[1]&64)!=0;
                bool finish=(fields[1]&32)!=0;
                bool wind=fields[0]==VillagePlan.Windmill && (fields[1]&16)!=0;
                int code=fields[1]&(wind?15:31);
                if(detail || tile!=Tile.CustomBlock || fields[0]>=VillagePlan.Names.Length || finish && (!access || fields[0]>=VillagePlan.Colony) ||
                    (tiered || access) && tiered!=VillagePlan.Workplace(fields[0]) || code>=3*(tiered?VillagePlan.MaxLevel(fields[0]):3))
                    throw new InvalidDataException("Invalid building part");
                var layout=VillagePlan.For(fields[0],code%3,1+code/3,tiered || access,access,finish,wind);
                if(!layout.Shapes.TryGetValue(new(fields[2]-64,fields[3]-64,fields[4]-64),out shape))
                    throw new InvalidDataException("Unknown building part");
            }else if(detail){
                if(tile==Tile.CustomBlock){
                    shape=parts.Read(cell,ref data);
                    if(shape==null)continue;
                }else if(BoundaryParts.Supports(tile)){
                    var item=RiversideBoundary.Read(RiversideParts.Take(ref data,RiversideBoundary.Size),cell,tile);
                    display.ShowBoundary(cell,item);continue;
                }else if(ColonyBlocks.Decor(tile)){
                    int pose=RiversideParts.Take(ref data,1)[0];
                    if(pose>7)throw new InvalidDataException("Invalid decor pose");
                    shape=ColonyBlocks.Shape(tile,pose);
                }else if(tile==Tile.BuildSite)build=(Tile)RiversideParts.Word(ref data);
                else throw new InvalidDataException("Unexpected fitted detail");
            }else if(ColonyBlocks.Shaped(tile) || tile==Tile.BuildSite)throw new InvalidDataException("Missing fitted detail");
            display.ShowBlock(cell,tile,shape,shaft,build);
        }
    }
}
