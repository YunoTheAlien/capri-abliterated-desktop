using System.Numerics;
using static BlockPlacer.Gameplay.Valley;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public readonly record struct CarPose(Vector3 Point,Vector3 Axis);
    public readonly record struct TrainPose(RailLight Signal,bool Stabled,bool Loaded,float Along,CarPose Front,CarPose Wagon);
    public sealed partial class Route
    {
        public const float WagonOffset=2.9f;
        internal Guide[] Knots=>guides;
        internal TrainPose? DisplayTrain;
        public TrainPose Presentation(float pulse){
            if(DisplayTrain is {} shown)return shown;
            var signal=Stopped || Drain?RailLight.Stop:!Home?RailLight.Reserved:RailLight.Clear;
            if(!Rail || Stabled)return new(signal,true,false,0,default,default);
            float along=Manual!=null?Centre:TrainCentre(DrawnCart(pulse));
            CarPose Car(float at)=>Manual!=null?CabCar(at-Centre):new(TrainPoint(at),TrainAxis(at));
            if(Body is {} body){
                var rigid=RigidPose(along,body);
                return new(signal,false,Count>0,Manual?.Wheel??along,rigid,rigid);
            }
            // Each car can be on a different leg at a through junction.
            return new(signal,false,Count>0,Manual?.Wheel??along,Car(along+(Heavy?2:0)),Heavy?Car(along-WagonOffset):default);
        }
    }
}

// One ordered stream per seat. Send the curves and supports once, then
// only the visible roster, signal aspects and actual car transforms.
internal sealed class RiversideRails
{
    internal const int Limit=1664,MaxLayout=4096,MaxLines=64;
    const int MotionLimit=1200;
    sealed class Entry(int id,Route line)
    {
        public readonly int Id=id,Revision=line.FittingRevision;
        public readonly Section? First=line.Signals.FirstOrDefault();
        public readonly bool Relay=line.Relay;
        public readonly RailHead[] Heads=line.Rail?line.SignalHeads().ToArray():[];
        public byte[]? Bytes=Layout(line);
        public int Offset;
    }
    readonly Dictionary<Route,Entry> sent=[];
    readonly List<(float Distance,Route Line)> nearby=[];
    readonly HashSet<Route> active=[];
    int serial;
    static void Point(BinaryWriter w,Vector3 p){w.Write(p.X);w.Write(p.Y);w.Write(p.Z);}
    static void CellAt(BinaryWriter w,Cell p){w.Write(p.X);w.Write(p.Y);w.Write(p.Z);}
    static byte[] Layout(Route line){
        using var buffer=new MemoryStream();
        using var w=new BinaryWriter(buffer);
        CellAt(w,line.From);CellAt(w,line.To);
        w.Write((byte)line.Knots.Length);
        foreach(var knot in line.Knots){Point(w,knot.Point());Point(w,knot.Tangent());}
        w.Write((byte)line.Piers.Count);
        foreach(var pier in line.Piers){Point(w,pier.Top);w.Write(pier.Base);}
        w.Write((byte)line.Fittings.Count);
        foreach(var f in line.Fittings){w.Write(f.Part.Along);w.Write((byte)f.Part.Kind);w.Write(f.Floor);}
        w.Write((byte)line.Signals.Count);
        foreach(var zone in line.Signals){w.Write(zone.Start);w.Write(zone.End);}
        return buffer.ToArray();
    }
    static float Distance(Route line,Vector3 eye){
        // A through train can be close even when its entire departure track is far away.
        float d=line.Trip==null && line.Manual==null?float.PositiveInfinity:Vector3.DistanceSquared(eye,line.TrainPoint(line.Centre));
        if(Vector3.DistanceSquared(eye,line.Path[0])>336*336)return d;
        d=Math.Min(d,Vector3.DistanceSquared(eye,line.Path[^1]));
        for(int i=0;i<line.Path.Count;i+=16)d=Math.Min(d,Vector3.DistanceSquared(eye,line.Path[i]));
        return d;
    }
    public byte[]? Sample(Valley land,Vector3 eye,Route? focus){
        nearby.Clear();active.Clear();
        foreach(var line in land.Routes){
            float d=line==focus?-1:Distance(line,eye);
            if(d<=80*80)nearby.Add((d,line));
        }
        if(nearby.Count==0){sent.Clear();return null;}
        nearby.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        using var buffer=new MemoryStream(Limit);
        using var w=new BinaryWriter(buffer);
        w.Write((byte)0);
        foreach(var (_,line) in nearby){
            var train=line.Presentation(land.PulseFraction);
            if(!sent.TryGetValue(line,out var entry) || entry.Revision!=line.FittingRevision ||
                entry.First!=line.Signals.FirstOrDefault() || entry.Relay!=line.Relay)entry=new(++serial,line);
            int groups=(entry.Heads.Length+3)/4;
            int size=6+line.Signals.Count+(train.Stabled?0:line.Heavy?52:28)+(groups>0?1+groups:0);
            if(buffer.Position+size>MotionLimit || active.Count==MaxLines)break;
            active.Add(line);sent[line]=entry;
            w.Write(entry.Id);
            w.Write((byte)((line.Rail?1:0)|(line.Heavy?2:0)|(train.Stabled?4:0)|
                (train.Loaded?8:0)|((int)train.Signal<<4)|(line.Relay?64:0)|(groups>0?128:0)));
            w.Write((byte)line.Signals.Count);
            foreach(var zone in line.Signals)w.Write((byte)((int)zone.Aspect(false)|((int)zone.Aspect(true)<<2)));
            // Two bits per visible head, including relay approaches where the
            // train pose lives on a different route or outside the guest view.
            if(groups>0){
                w.Write((byte)groups);
                for(int start=0;start<entry.Heads.Length;start+=4){
                    int packed=0;
                    for(int j=0;j<4 && start+j<entry.Heads.Length;j++)
                        packed|=(int)line.HeadAspect(entry.Heads[start+j],train)<<(2*j);
                    w.Write((byte)packed);
                }
            }
            if(train.Stabled)continue;
            w.Write(train.Along);Point(w,train.Front.Point);Point(w,train.Front.Axis);
            if(line.Heavy){Point(w,train.Wagon.Point);Point(w,train.Wagon.Axis);}
        }
        buffer.GetBuffer()[0]=(byte)active.Count;
        if(sent.Count!=active.Count)foreach(var old in sent.Keys.Where(r=>!active.Contains(r)).ToArray())sent.Remove(old);
        foreach(var (_,line) in nearby){
            int room=Limit-(int)buffer.Position-10;
            if(room<=0 || !active.Contains(line))break;
            var entry=sent[line];
            if(entry.Bytes is not {} bytes)continue;
            int n=Math.Min(room,bytes.Length-entry.Offset);
            w.Write(entry.Id);w.Write((ushort)bytes.Length);w.Write((ushort)entry.Offset);w.Write((ushort)n);
            w.Write(bytes,entry.Offset,n);
            entry.Offset+=n;
            if(entry.Offset==bytes.Length)entry.Bytes=null;
        }
        return buffer.ToArray();
    }
}
