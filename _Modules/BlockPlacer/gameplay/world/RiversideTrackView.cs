using System.Numerics;
using static BlockPlacer.Gameplay.Valley;
namespace BlockPlacer.Gameplay;

// Display routes are deliberately separate from the simulation's track
// reservations, chests and pathfinder. The host owns the running order.
internal sealed class RiversideTrackView
{
    sealed class Entry(bool rail,bool heavy,int sections)
    {
        public readonly bool Rail=rail,Heavy=heavy;
        public readonly byte[] Lights=new byte[sections];
        public TrainPose Train;
        public RailHead[]? Heads;
        public bool Relay;
        public byte[]? Aspects;
        public byte[]? Layout;
        public int Received;
        public Route? Line;
    }
    readonly Dictionary<int,Entry> entries=[];
    readonly HashSet<int> active=[];
    readonly HashSet<Route> visible=[];
    public IReadOnlyCollection<Route> Visible=>visible;
    static void Require(bool ok){
        if(!ok)throw new InvalidDataException("Invalid Riverside railway");
    }
    static Vector3 Point(BinaryReader r){
        var v=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        Require(float.IsFinite(v.LengthSquared()));
        return v;
    }
    static CarPose Car(BinaryReader r){
        var car=new CarPose(Point(r),Point(r));
        Require(Inside(Cell.At(car.Point)) && Math.Abs(car.Axis.LengthSquared()-1)<.001f);
        return car;
    }
    static Route Build(Entry entry){
        using var r=new BinaryReader(new MemoryStream(entry.Layout!,false));
        Cell Stop()=>new(r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
        var from=Stop();var to=Stop();
        var guides=new Guide[r.ReadByte()];
        Require(guides.Length<=32);
        for(int i=0;i<guides.Length;i++){
            var p=Point(r);var a=Point(r);
            guides[i]=new(p.X,p.Y,p.Z,a.X,a.Y,a.Z);
        }
        if(Curve(from,to,entry.Rail,guides,out var line)!=null || line==null)
            throw new InvalidDataException("Invalid shared track curve");
        line.Gauge=entry.Heavy?2:entry.Rail?1:0;
        int piers=r.ReadByte();
        Require(piers<=14 && (entry.Rail || piers==0));
        for(int i=0;i<piers;i++){
            var top=Point(r);int floor=r.ReadInt32();
            Require(Inside(Cell.At(top)) && top.Y-floor is >=0 and <=515 &&
                Vector3.DistanceSquared(top,Dock(from))<=257*257);
            line.Piers.Add(new(top,floor));
        }
        int count=r.ReadByte();
        Require(count<=128 && (entry.Rail || count==0));
        for(int i=0;i<count;i++){
            float at=r.ReadSingle();var kind=(FittingKind)r.ReadByte();int floor=r.ReadInt32();
            Require(at>=1 && at<=line.Length-1 && Enum.IsDefined(kind));
            if(kind==FittingKind.Pylon)Require(line.Along(at).Y-floor is >=0 and <=515);
            line.Extras.Add(new(new(at,kind),floor,[]));
        }
        Require(r.ReadByte()==entry.Lights.Length);
        foreach(byte _ in entry.Lights){
            float start=r.ReadSingle(),end=r.ReadSingle();
            Require(start>=-6 && start<=end && end<=line.Length+6);
            line.Sections.Add(new(line,start){End=end});
        }
        Require(r.BaseStream.Position==r.BaseStream.Length);
        return line;
    }
    public void Apply(byte[]? bytes){
        if(bytes==null){entries.Clear();visible.Clear();return;}
        Require(bytes.Length is >0 and <=RiversideRails.Limit);
        try{
            using var r=new BinaryReader(new MemoryStream(bytes,false));
            Read(r);
        }catch(EndOfStreamException ex){throw new InvalidDataException("Incomplete Riverside railway",ex);}
    }
    void Read(BinaryReader r){
        active.Clear();
        int n=r.ReadByte();
        Require(n is >0 and <=RiversideRails.MaxLines);
        for(int i=0;i<n;i++){
            int id=r.ReadInt32(),flags=r.ReadByte(),zones=r.ReadByte();
            bool rail=(flags&1)!=0,heavy=(flags&2)!=0,stabled=(flags&4)!=0,loaded=(flags&8)!=0;
            Require(id>0 && active.Add(id) && zones<=65 && (!stabled || !loaded) &&
                (rail || !heavy && stabled && zones==0 && flags<64));
            if(!entries.TryGetValue(id,out var entry))entries.Add(id,entry=new(rail,heavy,zones));
            Require(entry.Rail==rail && entry.Heavy==heavy && entry.Lights.Length==zones);
            for(int j=0;j<zones;j++)Require((entry.Lights[j]=r.ReadByte())<16);
            entry.Relay=(flags&64)!=0;
            if((flags&128)!=0){
                int groups=r.ReadByte();
                // At most one starter, 128 installed and two per section.
                Require(groups>0 && groups<=(129+2*zones+3)/4);
                entry.Aspects??=new byte[groups];
                Require(entry.Aspects.Length==groups);
                r.BaseStream.ReadExactly(entry.Aspects);
            }else Require(entry.Aspects==null);
            float along=stabled?0:r.ReadSingle();
            Require(float.IsFinite(along) && along>=0);
            entry.Train=new((RailLight)((flags>>4)&3),stabled,loaded,along,stabled?default:Car(r),
                heavy && !stabled?Car(r):default);
        }
        while(r.BaseStream.Position<r.BaseStream.Length){
            int id=r.ReadInt32(),total=r.ReadUInt16(),offset=r.ReadUInt16(),size=r.ReadUInt16();
            Require(active.Contains(id) && total is >0 and <=RiversideRails.MaxLayout && size>0 && offset+size<=total);
            var entry=entries[id];
            Require(entry.Line==null && entry.Received==offset);
            entry.Layout??=new byte[total];
            Require(entry.Layout.Length==total);
            r.BaseStream.ReadExactly(entry.Layout.AsSpan(offset,size));
            entry.Received+=size;
            if(entry.Received==total){
                entry.Line=Build(entry);
                entry.Layout=null;
            }
        }
        if(entries.Count!=active.Count)foreach(var old in entries.Keys.Where(id=>!active.Contains(id)).ToArray()){
            if(entries[old].Line is {} line)visible.Remove(line);
            entries.Remove(old);
        }
        foreach(var entry in entries.Values){
            if(entry.Line is not {} line)continue;
            line.DisplayTrain=entry.Train;
            line.Relay=entry.Relay;
            if(entry.Aspects is {} packed){
                entry.Heads??=line.SignalHeads().ToArray();
                Require((entry.Heads.Length+3)/4==packed.Length);
                line.DisplayHeads??=new();
                for(int i=0;i<entry.Heads.Length;i++)
                    line.DisplayHeads[entry.Heads[i]]=(RailLight)((packed[i/4]>>((i%4)*2))&3);
            }
            for(int j=0;j<line.Signals.Count;j++)line.Signals[j].DisplayLights=entry.Lights[j];
            visible.Add(line);
        }
    }
}
