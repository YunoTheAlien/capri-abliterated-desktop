namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // One firing buys 256 blocks. Store distance, so waiting at a signal is free.
    public const int MaxTrainRange=32*12*256;
    public static int FuelDistance(Tile item)=>item is Tile.FuelPortion or Tile.Charcoal or Tile.CoalPiece or Tile.Coke
        ?Fuel.Value(item)*256:0;

    public sealed partial class Route
    {
        public double FuelRange {get;internal set;}
        public bool EngineOff {get;internal set;}
        // Unsignalled locals advance in whole clock pulses. Never grant a
        // free last pulse when only a fraction of its distance remains.
        public bool CanRun=>!EngineOff && FuelRange>0 && (Home || Trip!=null || Manual!=null ||
            FuelRange+.0001>=(Heavy?Length-2*HalfLength:Length)/Travel);
        internal void Burn(float distance){
            FuelRange-=Math.Abs(distance);
            if(FuelRange<.0001)FuelRange=0;
        }
    }

    bool HasEngine(Route train)=>train.Rail && (train.Fleet || !train.Siding) && HasRoute(train);
    public bool SetEngineOff(Route train,bool off){
        if(!HasEngine(train))return false;
        train.EngineOff=off;
        TrackChanged();CargoRevision++;
        return true;
    }
    internal string? AddTrainFuel(Route train,Tile item,int count){
        if(!HasEngine(train))return "Select a train";
        int range=FuelDistance(item);
        if(range==0 || count<=0)return "Choose train fuel";
        if(count*(long)range>MaxTrainRange-train.FuelRange)return "No room for that fuel";
        train.FuelRange+=range*count;
        TrackChanged();CargoRevision++;
        return null;
    }
}

public sealed partial class ExplorerState
{
    public string? RefuelTrain(Valley land,Valley.Route train,Tile item,int count=1){
        if(count<=0 || Bag.GetValueOrDefault(item)<count)return "Missing fuel";
        if(land.AddTrainFuel(train,item,count) is {} issue)return issue;
        Spend(item,count);
        return null;
    }
}
