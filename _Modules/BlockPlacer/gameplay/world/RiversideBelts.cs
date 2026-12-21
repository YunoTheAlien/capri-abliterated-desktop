using static BlockPlacer.Gameplay.Tile;
using Region=(int X,int Y,int Z);
namespace BlockPlacer.Gameplay;

public enum BeltOperation { Load,Take,Move,Cover,Remove,Fit }
public sealed record BeltOrder(BeltOperation Operation,long Revision=0,int Port=-1,int From=-1,int To=-1);

// Slots are physical indices. Reverse changes their display order only.
// Floor marks an occupied, inaccessible slot without exposing its contents.
public sealed record BeltPack(Cell Start,long Revision,int Port,bool Closed,bool Reverse,bool Ready,Tile[] Slots,
    HandDetail?[]? Fittings=null){
    internal int Input=>Reverse?Slots.Length-1:0;
    internal int Output=>Reverse?0:Slots.Length-1;
    public bool CanLoad(int slot)=>slot>=0 && slot<Slots.Length && Slots[slot]==Air &&
        (!Closed || Port==(Reverse?1:0) && slot==Input);
    public bool CanTake(int slot)=>slot>=0 && slot<Slots.Length && Slots[slot] is not (Air or Floor) &&
        (!Closed || Port==(Reverse?0:1) && slot==Output && Ready);
    internal bool Valid()=>Valley.Inside(Start) && Port is >=-1 and <=1 && Revision>0 &&
        Slots is {Length:>=1 and <=8} && Slots.All(t=>Enum.IsDefined(t)) &&
        (Fittings==null || Fittings.Length==Slots.Length && Fittings.Select((part,i)=>part==null ||
            CanTake(i) && part.Finish==null && ToolStats.Modular(Slots[i]) && ToolStats.Edge(part.Head).Life>0).All(ok=>ok));
}

public sealed partial class StockRoom
{
    static int PortOf(Valley.BeltContact hit)=>hit.Port==null?-1:hit.Port==hit.Belt.Start?0:1;
    BeltPack? BeltStorage(ExplorerState player){
        var land=world.Land;
        if(land.AimBelt(player) is not {} hit)return null;
        var line=land.Line(hit.Belt);
        var slots=new Tile[line.Capacity];
        HandDetail?[]? fittings=null;
        for(int i=0;i<slots.Length;i++){
            if(line.At(i) is not {} part)continue;
            if(line.Closed && (hit.Port!=line.Export || i!=line.Output || !line.Ready)){slots[i]=Floor;continue;}
            slots[i]=part.Item;
            if(part.Tool is {} tool)(fittings??=new HandDetail?[slots.Length])[i]=new(tool.Head,tool.Hilt,null);
        }
        return new(hit.Belt.Start,line.Revision,PortOf(hit),line.Closed,line.Reverse,line.Ready,slots,fittings);
    }
    PlayResult Conveyor(ExplorerState player,PlayCommand cmd){
        var land=world.Land;
        if(cmd.Belt is not {} order || !Enum.IsDefined(order.Operation))return new(PlayStatus.Invalid);
        var contact=land.AimBelt(player);
        if(order.Operation==BeltOperation.Fit){
            if(contact!=null || player.Held()!=DriveBelt || player.Trace(land) is not {Kind:Axle} axle ||
                axle.Target!=cmd.At || land.InBelt(axle.Target))return new(PlayStatus.Blocked);
            var before=player.BeltAnchor;
            var note=player.UseBelt(land,axle.Target);
            return new(before!=player.BeltAnchor?PlayStatus.Applied:PlayStatus.Blocked,Message:note);
        }
        if(contact is not {} hit || cmd.At!=hit.Belt.Start || order.Port!=PortOf(hit))
            return new(PlayStatus.Blocked,Message:"Aim at the same belt");
        var line=land.Line(hit.Belt);
        if(line.Revision!=order.Revision)return new(PlayStatus.Blocked,Message:"Belt changed. Choose the slot again.");
        if(order.Operation==BeltOperation.Remove && hit.Port is Cell at && !line.Loaded && player.Held()==Air){
            string note=player.UseBelt(land,at);
            return new(land.Pulley(at)==null?PlayStatus.Applied:PlayStatus.Blocked,Message:note);
        }
        bool done=order.Operation switch{
            BeltOperation.Load=>cmd.Item is not (Air or Floor) && player.LoadBelt(land,hit,cmd.Item,order.To),
            BeltOperation.Take=>line.At(order.From)?.Item==cmd.Item && player.TakeBelt(land,hit,order.From),
            BeltOperation.Move=>line.At(order.From)?.Item==cmd.Item && player.MoveBeltItem(land,hit,order.From,order.To),
            BeltOperation.Cover=>player.ChangeCover(land,hit),
            _=>false
        };
        return done?new(PlayStatus.Applied):new(PlayStatus.Blocked,Message:"Check the port, cargo and available space");
    }
}

public sealed partial class Valley
{
    Dictionary<Region,List<Belt>>? beltRegions;
    internal const int BeltLimit=1024;
    internal byte[]? NearbyBelts(Cell here,Cell? focus){
        if(!HasBelts)return null;
        if(beltRegions==null){
            beltRegions=[];
            foreach(var belt in Belts){
                if(!beltRegions.TryGetValue(belt.Start.Region,out var list))beltRegions[belt.Start.Region]=list=[];
                list.Add(belt);
            }
        }
        var centre=here.Region;
        Span<byte> data=stackalloc byte[BeltLimit];
        int n=0;
        // A crowded region must never hide the belt under the crosshair.
        if(lines.Count>BeltLimit/4 && focus is Cell start && Pulley(start) is Belt selected){
            WriteSpan(data,here,selected);n=4;
        }else focus=null;
        foreach(var d in RiversideEdits.Regions){
            if(!beltRegions.TryGetValue((centre.X+d.X,centre.Y+d.Y,centre.Z+d.Z),out var local))continue;
            foreach(var belt in local){
                if(belt.Start==focus)continue;
                WriteSpan(data[n..],here,belt);n+=4;
                if(n==data.Length)return data.ToArray();
            }
        }
        return n==0?null:data[..n].ToArray();
    }
    void WriteSpan(Span<byte> data,Cell here,Belt belt){
        var p=belt.Start;
        data[0]=(byte)(64+p.X-here.X);
        data[1]=(byte)(64+p.Y-here.Y);
        data[2]=(byte)(64+p.Z-here.Z);
        var line=Line(belt);
        data[3]=(byte)(belt.Length|(belt.Vertical?16:0)|(line.Closed?32:0)|(line.Reverse?64:0));
    }
}
