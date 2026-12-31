using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // The field includes the adjacent air sampled by each exposed face.
    // Only flood empty space reachable from an actual fixture. A dark
    // chunk keeps a null entry and never loads neighbouring terrain.
    const int LampReach=14,LampHue=1536,Edge=18,Pad=LampReach,Stride=16+2*Pad;
    readonly Dictionary<(int X,int Y,int Z),byte[]?> lamps=[];
    readonly Queue<Cell> openLight=[];
    byte[]? lampScratch;
    const int HandReach=12;
    Cell? handLight;
    void FollowTorch(ExplorerState player,bool? sharedTorch){
        bool carrying=sharedTorch ?? (player.Held()==Torch && (player.Creative || player.Bag.GetValueOrDefault(Torch)>0));
        Cell? next=carrying?Cell.At(player.Eye()):null;
        if(next==handLight && !handDirty)return;
        handLight=next;
        RefreshHand();
    }

    // Flood once per movement, independent of the fixed lights. Only rebuild
    // regions where a reachable surface actually gets brighter or darker.
    readonly Dictionary<(int X,int Y,int Z),byte[]> carried=[];
    readonly Stack<byte[]> spareLight=[];
    readonly byte[] handWork=new byte[HandReach*HandReach*HandReach*8];
    bool handDirty;
    void RefreshHand(){
        handDirty=false;
        foreach(var (key,field) in carried){
            if(cache.ContainsKey(key))invalid.Add(key);
            spareLight.Push(field);
        }
        carried.Clear();
        if(handLight is not {} source || !PassesLight(source))return;
        int Index(Cell p)=>((p.Y-source.Y+HandReach)*2*HandReach+p.Z-source.Z+HandReach)*2*HandReach+p.X-source.X+HandReach;
        Array.Clear(handWork);
        handWork[Index(source)]=HandReach;
        var queue=handQueue;
        queue.Enqueue(source);
        while(queue.TryDequeue(out var p)){
            byte value=handWork[Index(p)];
            Apply(p.Region,p,value);
            foreach(var d in sides){
                var q=p+d;
                if(q.Region!=p.Region)Apply(q.Region,p,value);
                if(value<=1 || handWork[Index(q)]!=0 || !PassesLight(q))continue;
                handWork[Index(q)]=(byte)(value-1);
                queue.Enqueue(q);
            }
        }
        void Apply((int X,int Y,int Z) key,Cell p,byte value){
            int index=LampIndex(p.X-key.X*16+1,p.Y-key.Y*16+1,p.Z-key.Z*16+1);
            if(!carried.TryGetValue(key,out var field)){
                var fixedLight=FixedField(key.X,key.Y,key.Z);
                if(fixedLight!=null && fixedLight[index]>=value)return;
                if(!spareLight.TryPop(out field))field=new byte[Edge*Edge*Edge];
                if(fixedLight==null)Array.Clear(field);
                else fixedLight.CopyTo(field,0);
                carried[key]=field;
                if(cache.ContainsKey(key))invalid.Add(key);
            }
            if(field[index]<value)field[index]=value;
        }
    }
    readonly Queue<Cell> handQueue=[];
    bool PassesLight(Cell p){
        Tile t=land.Block(p);
        return !Valley.Solid(t) || t==Glass || Foliage(t) || BoundaryParts.Supports(t) ||
            ColonyBlocks.Shaped(t) && !land.DesignAt(p)!.FillsCell;
    }
    static int LampIndex(int x,int y,int z)=>(y*Edge+z)*Edge+x;
    static int LampCode(byte[]? field,int x,int y,int z){
        if(field==null)return 0;
        int strength=field[LampIndex(x+1,y+1,z+1)];
        return strength==0?0:LampHue+strength;
    }
    byte[]? LampField(int cx,int cy,int cz){
        if(handDirty)RefreshHand();
        return carried.GetValueOrDefault((cx,cy,cz))??FixedField(cx,cy,cz);
    }
    byte[]? FixedField(int cx,int cy,int cz){
        var key=(cx,cy,cz);
        if(lamps.TryGetValue(key,out var cached))return cached;
        int left=cx*16,bottom=cy*16,back=cz*16;
        for(int i=cx-1;i<=cx+1;i++)for(int j=cy-1;j<=cy+1;j++)for(int k=cz-1;k<=cz+1;k++)
            foreach(var p in land.LampsIn(i,j,k))
                if(Gap(p.X,left-1,Edge)+Gap(p.Y,bottom-1,Edge)+Gap(p.Z,back-1,Edge)<LampReach)
                    openLight.Enqueue(p);
        if(openLight.Count==0)return lamps[key]=null;
        var work=lampScratch??=new byte[Stride*Stride*Stride];
        Array.Clear(work);
        int Index(Cell p)=>((p.Y-bottom+Pad)*Stride+p.Z-back+Pad)*Stride+p.X-left+Pad;
        foreach(var p in openLight)work[Index(p)]=LampReach;
        while(openLight.TryDequeue(out var p)){
            int next=work[Index(p)]-1;
            if(next<1)continue;
            foreach(var d in sides){
                var q=p+d;
                if(Gap(q.X,left-1,Edge)+Gap(q.Y,bottom-1,Edge)+Gap(q.Z,back-1,Edge)>=next)continue;
                int n=Index(q);
                if(work[n]!=0 || !PassesLight(q))continue;
                work[n]=(byte)next;
                openLight.Enqueue(q);
            }
        }
        var field=new byte[Edge*Edge*Edge];
        for(int y=0;y<Edge;y++)for(int z=0;z<Edge;z++)
            Array.Copy(work,Index(new(left-1,bottom+y-1,back+z-1)),field,LampIndex(0,y,z),Edge);
        return lamps[key]=field;
    }

    int LocalLight(int x,int y,int z){
        int lamp=LampCode(LampField(x>>4,y>>4,z>>4),x&15,y&15,z&15);
        return InCave(y)?Stronger(lamp,Radiance(x,y,z)):lamp;
    }
    static int Stronger(int a,int b)=>(a&255)>(b&255)?a:b;

    void Relight(Cell p){
        if(handLight is {} h && Math.Abs(h.X-p.X)+Math.Abs(h.Y-p.Y)+Math.Abs(h.Z-p.Z)<HandReach)handDirty=true;
        if(lamps.Count==0)return;
        bool added=land.Block(p) is DecorLantern or Torch;
        foreach(var (k,field) in lamps){
            if(field==null && !added)continue;
            if(Gap(p.X,k.X*16-1,Edge)+Gap(p.Y,k.Y*16-1,Edge)+Gap(p.Z,k.Z*16-1,Edge)>=LampReach)continue;
            if(carried.ContainsKey(k))handDirty=true;
            lamps.Remove(k);
            if(cache.ContainsKey(k))invalid.Add(k);
        }
    }
}
