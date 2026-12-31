using System.Windows.Media;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // High byte is hue, low byte is remaining light. An opaque cell can
    // emit, but never forwards another source's light through its back.
    const int Reach=25,Core=32,Margin=Reach+2,Width=Core+2*Margin,Slice=Width*Width;
    const int Cool=256,FireHue=512,Rose=768,Mint=1024,Violet=1280,Wall=32768;
    readonly Dictionary<(int X,int Y,int Z),ushort[]> fields=[];
    readonly Dictionary<(int X,int Y,int Z),ushort[]> emitters=[];
    ushort[]? buffer;
    readonly Queue<int>[] levels=Enumerable.Range(0,Reach+1).Select(_=>new Queue<int>()).ToArray();

    static bool InCave(int y)=>y>=Valley.GroveLake-10 && y<=Valley.GroveRoof+1;
    bool Buried(Cell at){
        foreach(var d in sides)if(!Valley.Solid(land.Block(at+d)))return false;
        return true;
    }
    ushort[] Emitters(int cx,int cy,int cz){
        var key=(cx,cy,cz);
        if(emitters.TryGetValue(key,out var saved))return saved;
        var data=land.Get(cx,cy,cz);
        var values=new ushort[4096];
        for(int z=cz*16;z<cz*16+16;z++)for(int x=cx*16;x<cx*16+16;x++){
            int water=0;
            CaveHabitat? habitat=null;
            for(int y=cy*16;y<cy*16+16;y++){
                int i=Valley.ChunkData.Index(x,y,z);
                var t=data[i];
                if(t==Air)continue;
                var at=new Cell(x,y,z);
                bool solid=Valley.Solid(t) && t!=Glass && !Foliage(t) &&
                    !BoundaryParts.Supports(t) && (!ColonyBlocks.Shaped(t) || land.DesignAt(at)!.FillsCell);
                int light=0;
                if(InCave(y)){
                    light=t switch{
                        Lava=>FireHue+Reach,
                        PrismTip or PrismBase or PrismCluster or StarQuartz=>Cool+23,
                        GlowReed or Lightvine or GlowFern=>Mint+16,
                        GlowingSeaCucumber=>Cool+18,
                        Starcap or Bellcap=>Rose+19,
                        _=>0
                    };
                    if(t==Water){
                        if(water==0)water=land.WaterColour(x,z) switch{
                            PoolColour.Amber=>FireHue+24,PoolColour.Purple=>Violet+24,
                            PoolColour.Turquoise=>Mint+24,_=>Cool+21
                        };
                        light=water;
                    }
                    if(t is GlowGills or GlowCap or GlowRim or GlowSoil or StarLeaves or Starwood or GrottoStone or ClayBank){
                        // Skip buried rock before querying the procedural patch.
                        if(solid && Buried(at)){values[i]=Wall;continue;}
                        habitat??=land.CaveLight(x,z);
                        if(land.Edited(at) || habitat==CaveHabitat.Volcanic ||
                           land.Profile.GlowPatch(x,y,z)>=(habitat==CaveHabitat.Dark?.36:.17)){
                            light=t switch{
                                GlowGills=>Rose+24,GlowCap or GlowRim=>Rose+18,
                                StarLeaves=>Mint+21,Starwood=>Mint+12,GlowSoil=>Violet+15,
                                _ when habitat==CaveHabitat.Volcanic=>FireHue+8,
                                _=>Cool+7
                            };
                        }
                    }
                }
                values[i]=(ushort)(light|(solid?Wall:0));
            }
        }
        return emitters[key]=values;
    }

    // Solve eight mesh regions together. A complete margin, independent of
    // which meshes are attached, gives adjacent solves identical edge values.
    ushort[] LightField(int ax,int ay,int az){
        var key=(ax,ay,az);
        if(fields.TryGetValue(key,out var ready))return ready;
        var flood=buffer??=new ushort[Slice*Width];
        int x0=ax*Core-Margin,y0=ay*Core-Margin,z0=az*Core-Margin;
        for(int cy=y0>>4;cy<=(y0+Width-1)>>4;cy++)
        for(int cz=z0>>4;cz<=(z0+Width-1)>>4;cz++)
        for(int cx=x0>>4;cx<=(x0+Width-1)>>4;cx++){
            var cells=Emitters(cx,cy,cz);
            int left=Math.Max(cx*16,x0),n=Math.Min(cx*16+16,x0+Width)-left;
            for(int y=Math.Max(cy*16,y0);y<Math.Min(cy*16+16,y0+Width);y++)
            for(int z=Math.Max(cz*16,z0);z<Math.Min(cz*16+16,z0+Width);z++){
                int at=(y-y0)*Slice+(z-z0)*Width+left-x0;
                Array.Copy(cells,Valley.ChunkData.Index(left,y,z),flood,at,n);
            }
        }
        for(int i=0;i<flood.Length;i++){
            int level=flood[i]&255;
            if(level>1)levels[level].Enqueue(i);
        }
        // Descending buckets provide a maximum, never an additive wash.
        for(int l=Reach;l>1;l--){
            while(levels[l].TryDequeue(out int i)){
                if((flood[i]&255)!=l)continue;
                int next=(flood[i]&~Wall)-1;
                void Visit(int j){
                    int old=flood[j];
                    if((old&Wall)!=0 || (old&255)>=l-1)return;
                    flood[j]=(ushort)next;
                    if(l>2)levels[l-1].Enqueue(j);
                }
                if(i%Width!=0)Visit(i-1);
                if(i%Width!=Width-1)Visit(i+1);
                if(i/Slice!=0)Visit(i-Slice);
                if(i/Slice!=Width-1)Visit(i+Slice);
                if(i/Width%Width!=0)Visit(i-Width);
                if(i/Width%Width!=Width-1)Visit(i+Width);
            }
        }
        var result=new ushort[Core*Core*Core];
        for(int y=0;y<Core;y++)for(int z=0;z<Core;z++)
            Array.Copy(flood,(y+Margin)*Slice+(z+Margin)*Width+Margin,result,(y*Core+z)*Core,Core);
        return fields[key]=result;
    }
    int Radiance(int x,int y,int z)=>LightField(x>>5,y>>5,z>>5)[((y&31)*Core+(z&31))*Core+(x&31)]&~Wall;
    internal int LightAt(Cell c)=>LocalLight(c.X,c.Y,c.Z)&255;
    static int Gap(int v,int a,int size)=>Math.Max(0,Math.Max(a-v,v-(a+size-1)));
    void LightChanged(Cell p){
        Relight(p);
        if(buffer==null || p.Y<Valley.GroveLake-10-Margin || p.Y>Valley.GroveRoof+1+Margin)return;
        foreach(var d in sides)emitters.Remove((p+d).Region);
        emitters.Remove(p.Region);
        foreach(var k in fields.Keys)
            if(Gap(p.X,k.X*Core,Core)+Gap(p.Y,k.Y*Core,Core)+Gap(p.Z,k.Z*Core,Core)<=Reach+1)fields.Remove(k);
        foreach(var k in cache.Keys)
            if(Gap(p.X,k.X*16,16)+Gap(p.Y,k.Y*16,16)+Gap(p.Z,k.Z*16,16)<=Reach+1)invalid.Add(k);
    }
    void TrimLight((int X,int Y,int Z) here){
        foreach(var k in lamps.Keys)
            if(Math.Abs(k.X-here.X)>horizontal+1 || Math.Abs(k.Y-here.Y)>vertical+1 ||
                Math.Abs(k.Z-here.Z)>horizontal+1)lamps.Remove(k);
        foreach(var k in fields.Keys)
            if(Math.Abs(k.X*2-here.X)>horizontal+3 || Math.Abs(k.Y*2-here.Y)>vertical+3 ||
                Math.Abs(k.Z*2-here.Z)>horizontal+3)fields.Remove(k);
        foreach(var k in emitters.Keys)
            if(Math.Abs(k.X-here.X)>horizontal+5 || Math.Abs(k.Y-here.Y)>vertical+5 ||
                Math.Abs(k.Z-here.Z)>horizontal+5)emitters.Remove(k);
    }
    // Share each texture between nearby brightness steps. Preserve its
    // authored emissive pixels while lifting only the diffuse surface.
    static readonly Dictionary<(string,int),Material> litMaterials=[];
    static Material Lit(string name,Material basis,int code){
        if(code==0 || name=="palette" || !basis.IsFrozen)return basis;
        if(litMaterials.TryGetValue((name,code),out var cached))return cached;
        var diffuse=basis as DiffuseMaterial ?? (basis as MaterialGroup)?.Children.OfType<DiffuseMaterial>().FirstOrDefault();
        if(diffuse==null)return basis;
        // Negative codes are contact shade on outdoor cliff faces.
        // Reuse the original pixel brush and leave cave emissions alone.
        if(code<0){
            byte level=(byte)(255+code*15);
            var tone=Color.FromRgb(level,level,level);
            var shade=new DiffuseMaterial(diffuse.Brush){Color=tone,AmbientColor=tone};
            shade.Freeze();return litMaterials[(name,code)]=shade;
        }
        var tint=LightTint(code);
        var group=new MaterialGroup{Children={basis,new EmissiveMaterial(diffuse.Brush){Color=tint}}};
        group.Freeze();return litMaterials[(name,code)]=group;
    }
    static Color LightTint(int code){
        (int r,int g,int b)=(code&~255) switch{
            LampHue=>(255,160,68),FireHue=>(219,128,64),Rose=>(187,108,162),Mint=>(82,176,166),Violet=>(146,113,199),_=>(97,151,197)
        };
        double f=(code&255)/(double)((code&~255)==LampHue?LampReach:Reach);
        if((code&~255)==LampHue)f*=.18+.65*f;
        return Color.FromRgb((byte)(r*f),(byte)(g*f),(byte)(b*f));
    }
}
