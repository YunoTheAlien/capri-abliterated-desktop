using System.Windows.Input;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    bool InteractField(Contact hit){
        var order=Land.OrderAt(hit.Target);
        string? message=null;
        if(Walker.ExtendShaft(Land,hit))message=Walker.Place(Land,false,journey!.Players[NeonSeat?0:1]);
        else if(Valley.Wheel(hit.Kind) && down.Contains(keys["run"])){
            message=Walker.UseWheel(Land,hit.Target,true);
        }else if(down.Contains(keys["sneak"]) && (order!=null || hit.Kind==BuildSite)){
            if(!(order!=null?Walker.CancelOrder(Land):Walker.CancelSite(Land)))message="Make room in your pack";
        }else if(hit.Kind==Forge && down.Contains(keys["run"]) && (order!=null || Walker.Held()==Air || ExplorerState.IsTongs(Walker.Held()))){
            Land.PumpBellows(hit.Target);
            if(order!=null)message=Walker.WorkOrder(Land,hit,order,false);
        }else if(practice && order==null && Valley.Station(hit.Kind) && PracticeStep(hit.Kind,out var step)){
            message=step;
        }else if(Walker.FieldTarget(hit) || order!=null || Walker.Held()==Air && Land.Pulley(hit.Target)!=null){
            message=Walker.Place(Land,false,journey!.Players[NeonSeat?0:1]);
        }else return false;
        if(practice && hit.Kind==SandMould && Land.Block(hit.Target)==GearMould && Walker.Bag.ContainsKey(Crucible))
            Walker.Equip(Crucible);
        if(order!=null && message==null && Land.OrderAt(hit.Target)==null && !down.Contains(keys["sneak"])){
            message=order.Product==HotCrucible?"Pour into a gear mould":Label(order.Product)+" in pack";
            if(practice)message=PracticeNext(order.Product)??message;
        }
        if(message!=null && message!="Use the bellows")Notice(message);
        mapKey=null;Changed();DrawBelt();OutdoorAim();
        return true;
    }

    string FieldHint(Contact hit){
        var at=hit.Target;
        if(Land.VineAt(hit))return Walker.Held()==Clippers?"RMB clip vine for fibre":"Jungle trunk · Use clippers for fibre";
        int capacity=Valley.RainCapacity(hit.Kind);
        if(capacity>0)return $"{Label(hit.Kind)} · Water {Land.RainWater(at)}/{capacity} · "+
            (Land.Sheltered(at+new Cell(0,1,0))?"Covered":"Open sky");
        if(hit.Kind is Farmland or UnderworldFarmland)return Label(hit.Kind)+(Land.WetPlot(at)?" · Wet":" · Dry");
        string Heat()=>$"{Land.ForgeHeat(at)}% heat";
        string KeyName(string action)=>keys[action] switch{Key.LeftCtrl=>"Ctrl",Key.LeftShift=>"Shift",var key=>key.ToString()};
        string Bellows()=>$"{KeyName("run")} + RMB bellows";
        if(Walker.ExtendShaft(Land,hit))return "Extend shaft";
        if(hit.Kind==Axle && Walker.Held()==DriveBelt)return Walker.BeltHint(at);
        if(Valley.IsShaft(hit.Kind))return Label(hit.Kind)+" · "+Land.ShaftHint(at);
        if(hit.Kind==TripHammer){
            if(Land.OrderAt(at) is not {} work)return "Trip hammer · "+Land.ShaftHint(at);
            return work.Hits>=work.Strikes()?"Collect "+Label(work.Product):
                $"{Label(work.Product)} · {work.Hits}/{work.Strikes()} · {Land.ShaftHint(at)} · {KeyName("sneak")} + RMB cancel";
        }
        if(Valley.Wheel(hit.Kind))return Land.WheelHint(at).Replace("Shift +",KeyName("run")+" +");
        if(hit.Kind==DoubleBellows)return Land.BlowerHint(at);
        if(hit.Kind==GearMould && Land.AtSpout(at))return "Gear mould · Powered pour or tongs";
        if(hit.Kind==MillCasting)return "Collect casting and crucible";
        if(Land.SiteAt(at) is {} site){
            var recipe=ExplorerState.Recipes[site.Plan];
            var items=recipe.Parts.Select(p=>(Name:Label(p.Choices[0]),N:p.Count-p.Choices.Sum(k=>site.Paid.GetValueOrDefault(k))))
                .Where(x=>x.N>0).Select(x=>$"{x.Name} ×{x.N}");
            return $"{Label(site.Plan)} · {string.Join(", ",items)} · Builder hammer · {KeyName("sneak")} + RMB cancel";
        }
        if(Land.OrderAt(at) is {} job){
            var r=job.Recipe();
            var next=r.Parts.FirstOrDefault(p=>job.Missing(p)>0);
            var stock=Walker.Supplies(Land,false);
            var missing=r.Tools.Select(t=>stock.ToolFor(job.Product,t)).FirstOrDefault(t=>!stock.HasTool(t));
            string note=next!=null?"Right-click to return previous materials":
                hit.Kind==Forge && Land.ForgeHeat(at)<Valley.PourHeat?(Land.PowerSource(at)!=null?"Powered bellows":Bellows()):
                job.Product==HotCrucible?"Lift with empty tongs":missing!=Air?"Bring "+Label(missing):"Right-click to collect";
            return $"{Label(job.Product)} ×{job.Count} · {note}"+(hit.Kind==Forge?" · "+Heat():"")+
                $" · {KeyName("sneak")} + RMB cancel";
        }
        return hit.Kind switch{
            Forge when Walker.Held()==Tongs=>"Forge · "+Heat()+" · Select molten iron",
            Forge=>"Forge · "+Heat()+" · "+(Walker.Held()==Air?Bellows():"Select recipe"),
            SandMould=>"Press a wooden gear",GearMould=>"Pour molten iron with tongs",
            PouredGear=>"Collect gear casting",Crucible or HotCrucible=>"Pick up with tongs",
            _=>Label(hit.Kind)
        };
    }
}
