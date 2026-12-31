namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // One firing buys 256 blocks. Store distance, so waiting at a signal is free.
    public const int CrystalCapacity=4096;
    public static int BatteryCapacity(Tile item)=>item switch{
        Tile.SoulBattery=>4096,Tile.RadiantBattery=>8192,_=>0
    };
    // Movement uses float coordinates. Discard sub-resolution residue like conventional fuel.
    internal const double MinCharge=.0001;
    public const int MaxTrainRange=32*12*256;
    public static int FuelDistance(Tile item)=>item is Tile.FuelPortion or Tile.Charcoal or Tile.CoalPiece or Tile.Coke
        ?Fuel.Value(item)*256:0;

    // Range includes the unlit stack. Only whole, unlit items can be taken back.
    public sealed record FuelStack(Tile Item,int Count,int Unit){
        internal bool Valid(double range)=>FuelDistance(Item)>0 && Count is >0 and <=64 &&
            (Unit==FuelDistance(Item) || Unit==FuelDistance(Item)*5/4) && Count*Unit<=range;
    }
    public sealed partial class Route
    {
        // Keep the conventional reserve independent of the removable battery.
        public double FuelRange {get;internal set;}
        public double BatteryCharge=>Kit.Soul==null?0:Kit.Battery?.Charge??0;
        public double TotalRange=>FuelRange+BatteryCharge;
        public FuelStack? Reserve {get;internal set;}
        public TimeSpan FuelTime=>TimeSpan.FromSeconds(Math.Ceiling(TotalRange/(Pace*2)));
        public bool EngineOff {get;internal set;}
        public int RangePerFuel(Tile item)=>FuelDistance(item)*(Kit.Saver==null?4:5)/4;
        // Unsignalled locals advance in whole clock pulses. Never grant a
        // free last pulse when only a fraction of its distance remains.
        public bool CanRun=>!Vacant && !EngineOff && TotalRange>0 && (Home || Trip!=null || Manual!=null ||
            TotalRange+.0001>=(Heavy?Length-2*HalfLength:Length)/Travel);
        internal void Burn(float distance){
            double cost=Math.Abs(distance);
            if(Kit.Soul!=null && Kit.Battery is {Charge:>0} battery && cost>0){
                double spent=Math.Min(cost,battery.Charge);
                double left=battery.Charge-spent;
                Kit=Kit with{Battery=battery with{Charge=left<MinCharge?0:left}};
                cost-=spent;
            }
            if(cost<=0)return;
            FuelRange=Math.Max(0,FuelRange-cost);
            if(FuelRange<.0001)FuelRange=0;
            if(Reserve is {} stack && FuelRange<stack.Count*stack.Unit){
                int left=(int)(FuelRange/stack.Unit);
                Reserve=left==0?null:stack with{Count=left};
            }
        }
    }

    bool HasEngine(Route train)=>!train.Vacant && train.Rail && (train.Fleet || !train.Siding) && HasRoute(train);
    public bool SetEngineOff(Route train,bool off){
        if(!HasEngine(train))return false;
        train.EngineOff=off;
        TrackChanged();CargoRevision++;
        return true;
    }
    internal string? ChangeFuel(ExplorerState owner,Route train,Tile item){
        if(!HasEngine(train))return "Select a train";
        var old=train.Reserve;
        if(item==Tile.Air && old==null)return "No fuel";
        bool add=old?.Item==item;
        int unit=train.RangePerFuel(item);
        if(add && old!.Unit!=unit)return "Return the fuel stack first";
        int held=add?old!.Count:0;
        double remaining=train.FuelRange-(add || old==null?0:old.Count*old.Unit);
        int count=unit<=0?0:Math.Min(owner.Bag.GetValueOrDefault(item),
            Math.Min(64-held,(int)((MaxTrainRange-remaining)/unit)));
        if(item!=Tile.Air && count<=0)return unit==0?"Choose fuel":"No room for fuel";
        if(!add && old!=null && owner.Bag.GetValueOrDefault(old.Item)>100000000-old.Count)return "Inventory full";
        if(count>0)owner.Spend(item,count);
        if(!add && old!=null)owner.Give(old.Item,old.Count);
        train.Reserve=count==0?null:new(item,count+held,unit);
        train.FuelRange=remaining+count*unit;
        CargoRevision++;TrackChanged();
        return null;
    }
    internal string? AddTrainFuel(Route train,Tile item,int count){
        if(!HasEngine(train))return "Select a train";
        int range=train.RangePerFuel(item);
        if(range==0 || count<=0)return "Choose train fuel";
        if(count*(long)range>MaxTrainRange-train.FuelRange)return "No room for that fuel";
        train.FuelRange+=range*count;
        TrackChanged();CargoRevision++;
        return null;
    }
}

public sealed partial class ExplorerState
{
    public string? SlotFuel(Valley land,Valley.Route train,Tile item)=>land.ChangeFuel(this,train,item);
    public string? RefuelTrain(Valley land,Valley.Route train,Tile item,int count=1){
        if(count<=0 || Bag.GetValueOrDefault(item)<count)return "Missing fuel";
        if(land.AddTrainFuel(train,item,count) is {} issue)return issue;
        Spend(item,count);
        return null;
    }
}
