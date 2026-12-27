using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// This catalogue is also read by the offline building reviewer. Keep the first four
// screen keys, tints and upright geometry stable for existing saves.
public static class Carvings
{
    public sealed record Motif(string Key,string Name,uint Tint,Tile Input,string[] Mask);
    public static readonly Motif[] All=Read().ToArray();
    static IEnumerable<Motif> Read(){
        using var r=new StreamReader(typeof(Carvings).Assembly.GetManifestResourceStream("Carvings.txt")!);
        while(r.ReadLine() is {} line){
            if(line=="")continue;
            var h=line.Split('|');
            string[] rows=Enumerable.Range(0,16).Select(_=>r.ReadLine()!).ToArray();
            if(rows.Any(s=>s?.Length!=16 || s.Any(c=>c is not ('#' or '.'))))throw new InvalidDataException(line);
            yield return new(h[0],h[1],Convert.ToUInt32(h[2],16),Enum.Parse<Tile>(h[3]),rows);
        }
    }
    public static bool Solid(Tile t)=>t is >=CarvedWeave and <=CarvedCross;
    public static bool Includes(Tile t)=>t is >=ScreenWeave and <=ScreenSquare or >=ScreenFan and <=LatticeSlabCross;
    static readonly string[] suffix=["","-solid","-block","-slab"];
    internal static IEnumerable<(Tile Item,ColonyBlocks.Part Part)> Pieces(){
        for(int i=0;i<All.Length;i++){
            var m=All[i];
            Tile At(Tile first,int start=0)=>(Tile)((int)first+i-start);
            Tile[] items=[i<4?At(ScreenWeave):At(ScreenFan,4),At(CarvedWeave),At(LatticeWeave),At(LatticeSlabWeave)];
            string[] labels=[" screen"," relief"," open block"," open slab"];
            for(int j=0;j<4;j++)yield return (items[j],new(m.Key+suffix[j],m.Name+labels[j],m.Input));
        }
    }
    // The tint also identifies the face mask. Unique even for two stones of the same hue.
    public static Motif? Relief(uint colour){
        uint index=colour&15;
        return index<All.Length && colour==Ink((int)index)?All[index]:null;
    }
    static uint Ink(int index)=>(All[index].Tint&0xfffff0u)+(uint)index;
    internal static BlockDesign Shape(string key){
        int index=Array.FindIndex(All,m=>m.Key==key.Split('-')[0]);
        var motif=All[index];
        if(key.EndsWith("-solid",StringComparison.Ordinal))
            return new([new(new Vector3(.5f),Vector3.One,Quaternion.Identity,Ink(index),0)]);
        bool flat=key.EndsWith("-slab",StringComparison.Ordinal);
        int depth=key.EndsWith("-block",StringComparison.Ordinal)?16:8;
        var parts=new List<DesignPart>();
        var used=new bool[16,16];
        bool Cut(int x,int y)=>!used[x,y] && motif.Mask[y][x]=='#';
        for(int y=0;y<16;y++)for(int x=0;x<16;x++){
            if(!Cut(x,y))continue;
            int w=1,h=1;
            while(x+w<16 && Cut(x+w,y))w++;
            while(y+h<16 && Enumerable.Range(x,w).All(i=>Cut(i,y+h)))h++;
            for(int i=x;i<x+w;i++)for(int j=y;j<y+h;j++)used[i,j]=true;
            var centre=flat?new Vector3(x+w*.5f,4,y+h*.5f):new Vector3(x+w*.5f,y+h*.5f,8);
            var size=flat?new Vector3(w,8,h):new Vector3(w,h,depth);
            parts.Add(new(centre/16,size/16,Quaternion.Identity,motif.Tint,0));
        }
        return new(parts.ToArray());
    }
}
