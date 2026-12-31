using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum Precipitation { None,Rain,Snow }

public sealed partial class Wildlife
{
    public long ActiveTicks=>activeTicks;
}

public sealed partial class Valley
{
    // Shared ten-Hz play clock, already stored in the expedition. Each front
    // crosses all regions together. Only the type of precipitation is local.
    public bool Storm=>StormAt(Animals.ActiveTicks);
    public bool StormAt(long ticks){
        long period=ticks/3000;
        int onset=500+(int)(Profile.Hash((int)period,7,0,9401)*1000);
        long age=ticks%3000-onset;
        return age>=0 && age<550+Profile.Hash((int)period,9,0,9402)*650;
    }
    readonly Dictionary<(int X,int Z),Precipitation> climate=[];
    public Precipitation Climate(int x,int z){
        if(climate.TryGetValue((x,z),out var kind))return kind;
        int height=Flat?FlatGround:Profile.Surface(x,z);
        double heat=Profile.Heat(x,z);
        if(Profile.Fields && ConeAt(x,z))return climate[(x,z)]=Precipitation.Rain;
        if(Relief && RegionalTerrain)
            return climate[(x,z)]=height>=Profile.SnowLine(x,z,heat)-8?Precipitation.Snow:Precipitation.Rain;
        return climate[(x,z)]=height>=RiverProfile.Snow || heat-.04*(height-RiverProfile.Sea)<-.84
            ?Precipitation.Snow:Precipitation.Rain;
    }
    // Highest shelter per active column. A standing player and every particle
    // in the column share this result, including under overhangs and in caves.
    readonly Dictionary<(int X,int Z),int> weatherStops=[];
    public int RainStop(int x,int z){
        if(weatherStops.TryGetValue((x,z),out int top))return top;
        return weatherStops[(x,z)]=FindStop(x,z);
    }
    public bool Sheltered(Cell p)=>p.Y<=GroveRoof || p.Y<RainStop(p.X,p.Z);
    int FindStop(int x,int z){
        if(raised.TryGetValue((x,z),out var roofs))
            foreach(int y in roofs.Reverse()){
                if(WeatherCover(new(x,y,z)))return y+1;
            }
        for(int cy=(SurfaceCap(x,z)>>4)-1;cy>=GroveRoof>>4;cy--){
            var chunk=Get(x>>4,cy,z>>4);
            for(int y=chunk.Top;y>=cy*16 && y>GroveRoof;y--)
                if(WeatherCover(new(x,y,z)))return y+1;
        }
        return GroveRoof+1;
    }
    public bool WeatherCover(Cell at){
        var t=Block(at);
        if(TimberAt(at,t)!=null)return false;
        return t==CustomBlock?DesignAt(at)!.WeatherCover:WeatherFlags.Closed[(int)t];
    }
    static class WeatherFlags
    {
        internal static readonly bool[] Closed=Create();
        static bool[] Create(){
            var tiles=Enum.GetValues<Tile>();
            var flags=new bool[(int)tiles.Max()+1];
            foreach(var t in tiles)flags[(int)t]=StandardCover(t);
            return flags;
        }
    }
    static bool StandardCover(Tile t){
        if(Carvings.Includes(t))return Carvings.Solid(t);
        if(ColonyBlocks.Decor(t))return ColonyBlocks.Items[t].Key is "D" or "E" or "F" or "G" or "wall" or "H"
            or "step" or "deck" or "slateL" or "slateR" or "roofF" or "nw" or "ridge" or "tile" or "K"
            or "brick" or "brickSlab" or "brickStep" or "A" or "B" or "C" or "cap" or "stoneStep" or "crate" or "bookcase"
            or "shingles" or "cupboard" or "dining" or "bed" or "runner";
        if(BoundaryParts.Supports(t))return t is TimberBoards or TimberLog or LargeBricks or BuildingStairs or BuildingSlab;
        return Pool(t) || Solid(t) && !Model(t) || t is Table or JoinerBench or Oven or Forge or MatterForge;
    }
    public bool RainReaches(Cell at)=>Storm && at.Y>GroveRoof && Climate(at.X,at.Z)==Precipitation.Rain &&
        RainStop(at.X,at.Z)<=at.Y+1;
    public static bool Crop(Tile t)=>t is Sprout or GreenWheat or RipeWheat or CarrotTop or PotatoEye or RipePotatoes or RipeCarrots
        or StarTop or StarEye or StarCarrots or StarPotatoes;
    public bool Cultivated(Cell at,Tile soil,Tile above)=>soil is Farmland or UnderworldFarmland ||
        soil is Grass or Dirt or GlowSoil && Crop(above) && Touched(at+new Cell(0,1,0));
    public bool Edited(Cell at)=>Touched(at);
    public bool WetPlot(Cell at){
        if(!Cultivated(at,Block(at),Block(at+new Cell(0,1,0))))return false;
        return displayedWet?.Contains(at)==true || plants.GetValueOrDefault(at+new Cell(0,1,0))?.WateredAt!=null ||
            RainReaches(at) || Block(at.X-1,at.Y,at.Z)==Water || Block(at.X+1,at.Y,at.Z)==Water ||
            Block(at.X,at.Y,at.Z-1)==Water || Block(at.X,at.Y,at.Z+1)==Water;
    }

    // Only placed open vessels have capacity. No inventory or chest can fill.
    public readonly record struct RainStore(Cell At,int Amount);
    readonly Dictionary<Cell,int> rainStores=[];
    public static int RainCapacity(Tile t)=>t switch{RainBarrel=>12,Cauldron=>8,StandingBucket=>4,_=>0};
    public int RainWater(Cell at)=>rainStores.GetValueOrDefault(at);
    public int RainRevision {get;private set;}
    void TrackReceiver(Cell at,Tile t){
        if(RainCapacity(t)>0)rainStores[at]=0;
        else rainStores.Remove(at);
    }
    internal void CollectRain(){
        if(rainStores.Count==0 || !Storm)return;
        foreach(var (at,level) in rainStores){
            if(level>=RainCapacity(Block(at)) || !RainReaches(at))continue;
            rainStores[at]=level+1;
            RainRevision++;
            Changed?.Invoke(at);
        }
    }
    internal RainStore[]? SaveRain()=>rainStores.Count==0?null:rainStores.Where(p=>p.Value>0).Select(p=>new RainStore(p.Key,p.Value)).ToArray();
    internal void RestoreRain(RainStore[]? records){
        if(records==null)return;
        foreach(var item in records){
            if(!rainStores.TryGetValue(item.At,out var previous) || previous!=0 || item.Amount<=0 || item.Amount>RainCapacity(Block(item.At)))
                throw new InvalidDataException("Invalid rain collector");
            rainStores[item.At]=item.Amount;
        }
    }
}
