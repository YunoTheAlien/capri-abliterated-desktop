using System.Numerics;
using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public readonly record struct BeltLoad(Cell Start,bool Closed,bool Reverse,int Phase,bool Ready,
        ulong Occupied,FittedPart[] Parts);
    public readonly record struct BeltContact(Belt Belt,Cell? Port);

    // Bits are physical slots, from Start to End. The ring stores items in
    // that order without gaps. Only manual edits in the middle move records.
    public sealed class BeltLine
    {
        public const int PitchMs=CycleMs/2;
        public const float Radius=1/MathF.PI,HalfWidth=.375f;
        public Belt Belt {get;}
        // A new installation also needs a fresh stamp. A removed belt may
        // be replaced at exactly the same pulleys before a guest clicks.
        static long serial;
        internal long Revision {get;private set;}=Interlocked.Increment(ref serial);
        void Changed()=>Revision=Interlocked.Increment(ref serial);
        public bool Closed {get;internal set{if(field!=value){field=value;Changed();}}}
        public bool Reverse {get;private set;}=true;
        public bool Ready {get;private set;}
        public int Phase {get;private set;}
        public int Count=>BitOperations.PopCount(bits);
        public bool Loaded=>bits!=0;
        public int Capacity=>Belt.Length;
        public int Input=>Reverse?Capacity-1:0;
        public int Output=>Reverse?0:Capacity-1;
        public Cell Intake=>Reverse?Belt.End:Belt.Start;
        public Cell Export=>Reverse?Belt.Start:Belt.End;
        readonly ulong mask;
        ulong bits;
        FittedPart?[]? parts;
        int head;
        public BeltLine(Belt belt){
            if(belt.Length is <1 or >64)throw new ArgumentOutOfRangeException(nameof(belt));
            Belt=belt;mask=ulong.MaxValue>>(64-Capacity);
        }
        int Index(int rank){
            int i=head+rank;
            return i<Capacity?i:i-Capacity;
        }
        int Rank(int slot)=>BitOperations.PopCount(bits&((1UL<<slot)-1));
        public FittedPart? At(int slot)=>slot>=0 && slot<Capacity && (bits&(1UL<<slot))!=0?parts![Index(Rank(slot))]:null;
        internal bool Add(FittedPart part,int slot){
            if(slot<0 || slot>=Capacity || At(slot)!=null)return false;
            parts??=new FittedPart?[Capacity];
            int rank=Rank(slot);
            if(rank==0)head=head==0?Capacity-1:head-1;
            else for(int i=Count;i>rank;i--)parts[Index(i)]=parts[Index(i-1)];
            parts[Index(rank)]=part;
            bits|=1UL<<slot;
            Changed();
            return true;
        }
        internal void Remove(int slot){
            int rank=Rank(slot),last=Count-1;
            if(rank==0){
                parts![head]=null;head=Index(1);
            }else{
                for(int i=rank;i<last;i++)parts![Index(i)]=parts[Index(i+1)];
                parts![Index(last)]=null;
            }
            bits&=~(1UL<<slot);
            Changed();
            if(slot==Output)Ready=false;
            if(!Loaded)Phase=0;
        }
        bool Packed=>Reverse?(bits&(bits+1))==0:((mask^bits)&((mask^bits)+1))==0;
        internal void Direction(bool reverse){
            if(Reverse==reverse)return;
            Reverse=reverse;Phase=0;Ready=false;
            Changed();
        }
        internal bool Advance(int ms){
            if(ms==0)return false;
            Direction(ms>0);
            if(!Loaded || Ready && Packed)return false;
            long total=Phase+Math.Abs((long)ms);
            Phase=(int)(total%PitchMs);
            for(long steps=total/PitchMs;steps>0;steps--){
                Changed();
                Ready=(bits&(1UL<<Output))!=0;
                if(Ready && Packed){Phase=0;break;}
                // Find the first gap from the outlet. The packed prefix
                // stays still while all items behind that gap move together.
                ulong gaps=mask^bits;
                ulong locked=Reverse?(gaps&(~gaps+1))-1:mask&~(ulong.MaxValue>>BitOperations.LeadingZeroCount(gaps));
                ulong moving=bits&~locked;
                bits=locked|(Reverse?moving>>1:moving<<1);
            }
            return true;
        }
        internal BeltLoad Save()=>new(Belt.Start,Closed,Reverse,Phase,Ready,bits,
            Enumerable.Range(0,Count).Select(i=>parts![Index(i)]!).ToArray());
        internal void Restore(BeltLoad data){
            Reverse=data.Reverse;Closed=data.Closed;Phase=data.Phase;Ready=data.Ready;bits=data.Occupied;
            if(Phase is <0 or >=PitchMs || (bits&~mask)!=0 || Ready && (bits&(1UL<<Output))==0 ||
                data.Parts==null || data.Parts.Length!=Count || data.Parts.Any(p=>p==null || p.Item==Floor || !p.Valid()))
                throw new InvalidDataException("Invalid belt cargo");
            if(Loaded){parts=new FittedPart?[Capacity];data.Parts.CopyTo(parts,0);}
        }
    }

    public long CargoRevision {get;private set;}
    internal BeltLoad[] SaveCargo()=>lines.Values.Where(l=>l.Loaded || l.Closed).Select(l=>l.Save()).ToArray();
    internal void RestoreCargo(BeltLoad[]? saved){
        if(saved==null)return;
        var seen=new HashSet<Cell>();
        foreach(var entry in saved){
            if(!seen.Add(entry.Start) || Pulley(entry.Start) is not {} belt || entry.Start!=belt.Start)
                throw new InvalidDataException("Missing cargo belt");
            Line(belt).Restore(entry);
        }
    }
    // The full width is selectable even between pulleys. Limit queries to
    // the six-block interaction ray and stop at solid terrain.
    public BeltContact? AimBelt(ExplorerState player){
        if(!HasBelts)return null;
        Connect();
        var hit=player.Trace(this,out float range);
        BeltContact? result=hit is {} h && Pulley(h.Target) is {} end?new(end,h.Target):null;
        var eye=player.Eye();var dir=player.Direction();
        Cell? last=null;
        for(int step=0;step<=24 && step*.25f<=range+.25f;step++){
            var cell=Cell.At(eye+dir*(step*.25f));
            if(last==cell)continue;
            last=cell;
            if(!spans.TryGetValue(cell,out var belt) || !BeltClear(belt))continue;
            var local=eye-belt.Start.Centre;var ray=dir;
            if(belt.Vertical){local=new(local.Y,-local.X,local.Z);ray=new(ray.Y,-ray.X,ray.Z);}
            float enter=0,exit=range;
            if(!Slab(local.Z,ray.Z,-BeltLine.HalfWidth,BeltLine.HalfWidth,ref enter,ref exit) ||
               !Slab(local.X,ray.X,0,belt.Length,ref enter,ref exit) ||
               !Slab(local.Y,ray.Y,-.37f,.37f,ref enter,ref exit))continue;
            result=new(belt,null);range=enter;
        }
        return result;
    }
    static bool Slab(float origin,float dir,float low,float high,ref float enter,ref float exit){
        if(Math.Abs(dir)<.00001f)return origin>=low && origin<=high;
        float a=(low-origin)/dir,b=(high-origin)/dir;
        enter=Math.Max(enter,Math.Min(a,b));exit=Math.Min(exit,Math.Max(a,b));
        return enter<=exit;
    }
}

public sealed partial class ExplorerState
{
    public bool ChangeCover(Valley land,Valley.BeltContact hit){
        if(land.AimBelt(this)!=hit || hit.Port==null || land.Line(hit.Belt).Loaded)return false;
        var line=land.Line(hit.Belt);line.Closed=!line.Closed;
        return true;
    }
    public bool LoadBelt(Valley land,Valley.BeltContact hit,Tile item,int? target=null){
        if(Creative || Bag.GetValueOrDefault(item)<1 || land.AimBelt(this)!=hit)return false;
        var line=land.Line(hit.Belt);
        int slot=target??line.Input;
        if(line.Closed && (hit.Port!=line.Intake || slot!=line.Input) || !line.Add(Fitted(item)??new(item),slot))return false;
        Spend(item);return true;
    }
    public bool MoveBeltItem(Valley land,Valley.BeltContact hit,int from,int to){
        if(Creative || land.AimBelt(this)!=hit)return false;
        var line=land.Line(hit.Belt);
        if(line.Closed || to<0 || to>=line.Capacity || line.At(to)!=null || line.At(from) is not {} part)return false;
        line.Remove(from);
        return line.Add(part,to);
    }
    public bool TakeBelt(Valley land,Valley.BeltContact hit,int slot){
        if(Creative || land.AimBelt(this)!=hit)return false;
        var line=land.Line(hit.Belt);
        if(line.Closed && (hit.Port!=line.Export || slot!=line.Output || !line.Ready))return false;
        if(line.At(slot) is not {} part || Bag.GetValueOrDefault(part.Item)>=100000000)return false;
        line.Remove(slot);
        bool empty=Held()==Air;
        FittedStock.Append(Bag,part.Item,[new(part,1)]);
        Give(part.Item);
        if(empty && Selected<BindingCount)Bar()[Selected]=Air;
        return true;
    }
}
