using System.Buffers.Binary;
using System.IO.Compression;
using static BlockPlacer.Gameplay.Tile;
using Region=(int X,int Y,int Z);
namespace BlockPlacer.Gameplay;

public sealed record WheelControl(int State,bool Clutch,Tile Held);
public sealed record WheelFocus(Tile Kind,int State,bool Extend,string Hint){
    internal bool Valid()=>Valley.Wheel(Kind) && State is >=0 and <32 && Hint is {Length:<=120};
    internal static int Flags(WaterwheelDrive d)=>(d.Braked?1:0)|(d.Engaged?2:0)|
        (d.WoodLeft>TimeSpan.Zero?4:0)|(d.IronLeft>TimeSpan.Zero?8:0)|(d.Cast?16:0);
}

// A complete pose sample is independent of the edit stream. Nothing here
// advances a drive, spends gear life or commits a second item transfer.
public sealed record MillFrame(int Pulse,byte[] Poses,int Expanded=0){
    internal const int Width=7,Limit=256*Width,Maximum=1024*Width;
    internal bool Valid()=>Pulse is >=0 and <500 && Poses is {Length:>0 and <=Limit} &&
        (Expanded==0?Poses.Length%Width==0:Expanded is >Limit and <=Maximum && Expanded%Width==0);
    internal static MillFrame Pack(int pulse,ReadOnlySpan<byte> data){
        if(data.Length<=Limit)return new(pulse,data.ToArray());
        // Long, connected gear and axle runs share most of their bytes.
        // Keep the nearest regions even when a very busy yard won't fit.
        Span<byte> packed=stackalloc byte[Limit];
        if(BrotliEncoder.TryCompress(data,packed,out int used,quality:1,window:13))
            return new(pulse,packed[..used].ToArray(),data.Length);
        return new(pulse,data[..Limit].ToArray());
    }
}

public sealed partial class Valley
{
    Dictionary<Region,List<Cell>>? machineRegions;
    Dictionary<Cell,short>? displayedMotors;

    internal MillFrame? MillSample(Cell here){
        if(machines.Count==0)return null;
        if(machineRegions==null){
            machineRegions=[];
            foreach(var at in machines.Keys){
                if(!machineRegions.TryGetValue(at.Region,out var list))machineRegions[at.Region]=list=[];
                list.Add(at);
            }
        }
        var centre=here.Region;
        Span<byte> data=stackalloc byte[Math.Min(machines.Count,1024)*MillFrame.Width];
        int n=0;
        foreach(var d in RiversideEdits.Regions){
            if(!machineRegions.TryGetValue((centre.X+d.X,centre.Y+d.Y,centre.Z+d.Z),out var cells))continue;
            foreach(var at in cells){
                var kind=machines[at];
                double value=kind==MechanicalArm?ArmHeading(at)*100:ShaftTurns(at)*CycleMs;
                if(value==0)continue;
                data[n++]=(byte)(64+at.X-here.X);
                data[n++]=(byte)(64+at.Y-here.Y);
                data[n++]=(byte)(64+at.Z-here.Z);
                BinaryPrimitives.WriteUInt16LittleEndian(data[n..],(ushort)kind);
                BinaryPrimitives.WriteInt16LittleEndian(data[(n+2)..],(short)Math.Round(value));
                n+=4;
                if(n==data.Length)return MillFrame.Pack(pulse,data);
            }
        }
        return n==0?null:MillFrame.Pack(pulse,data[..n]);
    }
    internal void ShowMills(MillFrame? frame,Cell here){
        displayedMotors??=[];
        displayedMotors.Clear();
        if(frame==null)return;
        if(!frame.Valid())throw new InvalidDataException("Invalid machine sample");
        pulse=frame.Pulse;
        Span<byte> expanded=stackalloc byte[frame.Expanded];
        if(frame.Expanded>0 && (!BrotliDecoder.TryDecompress(frame.Poses,expanded,out int used) || used!=frame.Expanded))
            throw new InvalidDataException("Invalid compressed machine poses");
        ReadOnlySpan<byte> data=frame.Expanded==0?frame.Poses:expanded;
        for(;data.Length>0;data=data[MillFrame.Width..]){
            var at=here+new Cell(data[0]-64,data[1]-64,data[2]-64);
            var kind=(Tile)BinaryPrimitives.ReadUInt16LittleEndian(data[3..]);
            short value=BinaryPrimitives.ReadInt16LittleEndian(data[5..]);
            if(data[0] is <17 or >111 || data[1] is <17 or >111 || data[2] is <17 or >111 ||
                Math.Abs((int)value)>(kind==MechanicalArm?18000:CycleMs-1))
                throw new InvalidDataException("Invalid machine pose");
            if(machines.TryGetValue(at,out var actual) && kind==actual)displayedMotors[at]=value;
        }
    }

    public double ArmHeading(Cell pivot){
        if(displayedMotors!=null)return displayedMotors.GetValueOrDefault(pivot)/100d;
        if(DeviceAt(pivot) is not {} state)return 0;
        double Heading(Cell target)=>Math.Atan2(pivot.Z-target.Z,target.X-pivot.X)*180/Math.PI;
        if(state.Stroke is not {} link)return state.PreviousDrop is Cell stop?Heading(stop):0;
        double progress=PulseFraction;
        bool pickup=progress<.4;
        double start=Heading(pickup?state.PreviousDrop??link.From:link.From);
        double end=Heading(pickup?link.From:link.To);
        double t=pickup?progress/.4:(progress-.4)/.6;
        return Math.IEEERemainder(start+Math.IEEERemainder(end-start,360)*t*t*(3-2*t),360);
    }
}

public sealed partial class StockRoom
{
    WheelFocus? FocusWheel(ExplorerState player,Contact? contact){
        var land=world.Land;
        if(contact is not {} h || land.DriveAt(h.Target) is not {} d)return null;
        return new(h.Kind,WheelFocus.Flags(d),player.ExtendShaft(land,h),land.WheelHint(h.Target));
    }

    PlayResult TurnWheel(ExplorerState player,PlayCommand cmd){
        var land=world.Land;
        if(cmd.Wheel is not {} order || !Valley.Wheel(cmd.Item))return new(PlayStatus.Invalid);
        if(player.Held()!=order.Held || player.Trace(land) is not {} h || h.Target!=cmd.At || h.Kind!=cmd.Item ||
            land.DriveAt(h.Target) is not {} drive || WheelFocus.Flags(drive)!=order.State ||
            !order.Clutch && player.ExtendShaft(land,h))
            return new(PlayStatus.Blocked,Message:"Check the wheel again");
        var message=player.UseWheel(land,h.Target,order.Clutch);
        return new(WheelFocus.Flags(drive)==order.State?PlayStatus.Blocked:PlayStatus.Applied,Message:message);
    }
}
