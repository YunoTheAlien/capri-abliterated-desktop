using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public const int CanCapacity=8;
    public int CanWater=>Creative?CanCapacity:Fitted(WateringCan)?.WaterUnits??0;
    long nextTill;

    string? Tend(Valley land,Contact hit){
        var item=Held();
        if(!Creative && !Bag.ContainsKey(item))return "Not in pack";
        var at=hit.Target;
        if(item==Hoe){
            if(hit.Kind is not (Grass or Dirt or GlowSoil))return "Choose grass, dirt or glow soil";
            var top=at+new Cell(0,1,0);
            if(hit.Before!=top || land.Block(top)!=Air || land.Reserved(at) || land.Reserved(top) ||
                land.OnTrack(at) || land.OnTrack(top) || land.InBelt(at) || land.InBelt(top) || land.Warded(at,2))
                return "Choose clear ground";
            long now=Environment.TickCount64;
            if(!Creative && now<nextTill)return "Recovering";
            int time=StrikeTime(Hoe);
            if(!Creative && !UseEdge())return "No room for fittings";
            land.Set(at,hit.Kind==GlowSoil?UnderworldFarmland:Farmland);
            nextTill=now+time;
            return null;
        }
        var can=Fitted(WateringCan)??new(WateringCan);
        int units=CanWater;
        if(hit.Kind==Water || Valley.RainCapacity(hit.Kind)>0){
            if(units==CanCapacity)return "Can full";
            int room=CanCapacity-units;
            int drawn=hit.Kind==Water?room:land.DrawRain(at,room);
            if(drawn==0)return "No water";
            units+=drawn;
        }else{
            if(units==0)return "Fill the can at water or a rain barrel";
            var plot=hit.Kind is Farmland or UnderworldFarmland?at:at+new Cell(0,-1,0);
            return Pour(land,plot);
        }
        if(!Creative)FittedStock.UpdateFirst(Bag,can with {WaterUnits=units});
        return null;
    }
    internal string? Pour(Valley land,Cell plot){
        if(Held()!=WateringCan || !Creative && !Bag.ContainsKey(WateringCan))return "Equip the watering can";
        int units=CanWater;
        if(units==0)return "Fill the can at water or a rain barrel";
        if(land.WaterCrop(plot) is string problem)return problem;
        if(!Creative)FittedStock.UpdateFirst(Bag,Fitted(WateringCan)! with {WaterUnits=units-1});
        return null;
    }
}

public sealed partial class Valley
{
    internal int DrawRain(Cell at,int room){
        int level=RainWater(at),taken=Math.Min(level,room);
        if(taken>0){
            rainStores[at]=level-taken;
            RainRevision++;
            Changed?.Invoke(at);
        }
        return taken;
    }

    internal bool GrowingBed(Cell root)=>plants.TryGetValue(root,out var plant) && !Tree(plant.Kind) &&
        Block(root+new Cell(0,-1,0)) is Farmland or UnderworldFarmland;
    internal string? WaterCrop(Cell plot){
        if(Block(plot) is not (Farmland or UnderworldFarmland))return "Till the soil first";
        var root=plot+new Cell(0,1,0);
        if(!plants.TryGetValue(root,out var crop) || Tree(crop.Kind))return "Choose a growing crop";
        if(WetPlot(plot))return "Already watered";
        var next=crop with {WateredAt=GrowingTime};
        plants[root]=next;
        pending.Enqueue(next); // The stale reference is skipped by Grow.
        RainRevision++;
        Changed?.Invoke(plot);
        return null;
    }
}
