using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Pre-built trials use the same side sockets as a player's freight stop.
    // Leave resource reserves opposite the crane and out of the rail bed.
    void TrialBay(Cell at,bool upgrade=false){
        bool main=TrunkFleet!=0;
        bool vertical=main?platforms.Contains(at):at.X==0;
        bool source=main?!platforms.Contains(at):depots.Any(d=>DockAt(d.X,d.Z)==at);
        int side=vertical?0:1;
        var stop=new FreightStop(at,side,source?CargoFlow.Load:CargoFlow.Unload);
        if(upgrade){
            // Keep the complete inventory object, including rack and fitted items.
            // Leave modified yards intact if the original clear shoulder was built on.
            if(TransportBusy(at) || !chests.TryGetValue(at,out var old))return;
            if(!Clear(stop)){
                stop=stop with{Side=side+2};
                if(!Clear(stop))return;
            }
            chests.Remove(at);Set(stop.Cargo,Chest);chests[stop.Cargo]=old;
            if(labels.Remove(at,out var name))labels[stop.Cargo]=name;
        }else{
            Set(stop.Cargo,Chest);NameChest(stop.Cargo,"Station cargo");
        }
        foreach(var p in stop.Base())Set(p,Flagstone);
        Set(stop.Fuel,Chest);NameChest(stop.Fuel,"Train fuel");
        if(!upgrade && !main && (at.X==-90 || at==DockAt(-40,-64) || at==DockAt(90,0) || at==DockAt(40,-64)))
            Contents(stop.Fuel)![Charcoal]=16;
        RegisterStop(stop);
        bool Clear(FreightStop bay)=>bay.Base().Skip(1).Append(bay.Fuel).Append(bay.Cargo)
            .All(p=>Inside(p) && Block(p)==Air && !Reserved(p) && !TransportBusy(p) && !OnTrack(p));
    }

    void UpgradeTrialDocks(RouteSave[] lines){
        foreach(var at in lines.Where(l=>l is {Rail:true}).SelectMany(l=>new[]{l.From,l.To}).Distinct()){
            if(!Inside(at) || at.Y!=16 || Block(at)!=Chest || StopAt(at)!=null)continue;
            if(TrunkFleet!=0?PrivateDock(at):depots.Any(d=>DockAt(d.X,d.Z)==at) ||
                at==DockAt(90,0) || at==DockAt(40,-64) || at==DockAt(0,-24) ||
                at==DockAt(78,98) || at==DockAt(-78,70) || at==DockAt(182,-72) || at==DockAt(196,-92))
                TrialBay(at,true);
        }
    }
}
