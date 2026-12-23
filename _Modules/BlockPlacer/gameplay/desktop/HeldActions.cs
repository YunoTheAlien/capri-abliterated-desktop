using System.Windows.Input;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    // Repeat the specific work, never the whole click dispatcher. Throws, manual
    // shots, casts, toggles and menus can only run on a fresh press.
    enum WorkAction { Break, Melee, Gather, Tend, Place, Construct, Fit }
    sealed class HeldAction(WorkAction work,Tile item,int delay){
        public readonly WorkAction Work=work;
        public readonly Tile Item=item;
        public MouseButton Button=>Work is WorkAction.Break or WorkAction.Melee?MouseButton.Left:MouseButton.Right;
        public int Wait=delay;
    }
    HeldAction? heldAction;

    void Hold(WorkAction work,int delay){
        heldAction=new(work,Walker.Held(),delay);
        Animate();
    }
    int UseDelay()=>Walker.Held() switch{
        Hoe=>Walker.Fitted(Hoe) is {StrikeMs:>0} hoe?hoe.StrikeMs:460,
        WateringCan=>550,Clippers=>260,BuilderHammer=>340,_=>200
    };
    void HoldUse(Contact? hit){
        var item=Walker.Held();
        if(hit is {Kind:Gate} && item is not (Fence or StoneWall))return;
        if(item is Hoe or WateringCan)Hold(WorkAction.Tend,hit==null?0:UseDelay());
        else if(item is Air or Clippers || hit is Contact h && Valley.Loose(h.Kind))
            Hold(WorkAction.Gather,hit==null?0:UseDelay());
        else if(Valley.CanPlace(item) || item==BuilderHammer)Hold(WorkAction.Place,hit==null?0:Math.Max(300,UseDelay()));
    }

    void ContinueAction(int ms){
        if(heldAction is not {} action)return;
        if(action.Item!=Walker.Held() || ActiveWork!=null || throwing!=null){
            heldAction=null;return;
        }
        if((action.Wait-=ms)>0)return;
        // Poll across gaps and blocked targets without retrying every render frame.
        action.Wait=50;
        if(action.Work==WorkAction.Fit){
            if(workingGuide==null || !PrintActive()){heldAction=null;return;}
            action.Wait=UseDelay();FitNext(true);return;
        }
        if(action.Work==WorkAction.Melee){
            if(Walker.ReadyToStrike() && LookingAt() is {Owner:<0})AnimalInput(MouseButton.Left);
            return;
        }
        if(LookingAt()!=null)return;
        if(action.Work==WorkAction.Break){
            if(Walker.Trace(Land) is Contact block)BeginMining(block);
            return;
        }
        if(Walker.PlacementTarget(Land) is not Contact h || Land.AimBelt(Walker)!=null)return;
        if(action.Work==WorkAction.Construct || action.Item==BuilderHammer && h.Kind==BuildSite){
            if(h.Kind==BuildSite && !down.Contains(keys["sneak"])){
                InteractField(h);action.Wait=UseDelay();
            }
            return;
        }
        if(h.Kind is Pedestal or Gate || Valley.StorageBlock(h.Kind) || Valley.Station(h.Kind) ||
            Valley.Device(h.Kind) || Walker.FieldTarget(h) || Land.OrderAt(h.Target)!=null ||
            Land.Pulley(h.Target)!=null)return;
        if(action.Work==WorkAction.Gather && !Valley.Loose(h.Kind) && !(action.Item==Clippers && Land.VineAt(h)) ||
            action.Work==WorkAction.Place && Valley.Loose(h.Kind))return;
        action.Wait=UseDelay();
        if(UseAt(h,false)!=null)action.Wait=80;
    }

    string? UseAt(Contact h,bool build){
        var item=Walker.Held();
        int duration=UseDelay();
        // What this right-click gathers lands on the ground as its drop, to pick up with Pick up.
        string? message;
        Walker.HandToGround=true;
        try{message=Walker.Place(Land,build,journey!.Players[NeonSeat?0:1],SavedDesign);}
        finally{Walker.HandToGround=false;}
        if(message!=null)return message;
        if(item is Hoe or WateringCan or BuilderHammer || item==Clippers && (Valley.Loose(h.Kind) || h.Kind==JungleTrunk)){
            toolHand.Start(duration);Animate();
            if(item==WateringCan)Notice(CarriedName(WateringCan));
        }
        if(practice && item==SandMould && Walker.Bag.ContainsKey(WoodGear))Walker.Equip(WoodGear);
        mapKey=null;Changed();DrawBelt();OutdoorAim();WatchPlants();
        return null;
    }

    string? BeginMining(Contact h){
        if(Land.TransportBusy(h.Target))return "Collect output or disconnect the route first";
        if(Land.Pulley(h.Target) is {} line && Land.Line(line).Loaded)return "Take the items off first";
        if(Land.OrderAt(h.Target)!=null || Land.SiteAt(h.Target)!=null)return "Cancel the order first";
        if(Land.Animals.Displayed(h.Target)!=null)return "Take the crystal first";
        if(Land.Contents(h.Target)?.Count>0)return Valley.Cabinet(h.Kind)?"Empty the cabinet first":"Empty the chest first";
        var source=Land.Original(h.Target);
        if(Walker.Held()==MatterSpewer && !Walker.Creative && !Walker.Bag.ContainsKey(MatterCharge))
            return "Needs a matter charge";
        int duration=Walker.Milliseconds(source);
        if(duration==0)return source is Starwood or Log or Birch or Planks or Table or Tile.Chest or Shingle?"Needs a hatchet":"Needs a pick";
        worked=(int)Math.Round(Walker.Progress(Land,h)*duration);
        mining=h;toolHand.Start(duration);Animate();
        if(Walker.Held()==MatterSpewer){StopStream();BeamAtBlock(h);}
        else if(!Walker.Creative && TerrainView.DigFace(h.Target,source,0))TerrainView.Look(Walker);
        return null;
    }
}
