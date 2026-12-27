using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static string Grade(Tile item)=>item switch{GoldRack=>"Gold",DiamondRack=>"Diamond",_=>"Iron"};
    void RackControls(System.Windows.Controls.Panel panel,Tile current,Func<Tile,bool> blocked,Action<Tile> fit,bool enabled=true,bool narrow=true){
        var row=new UniformGrid{Columns=narrow?1:2};
        foreach(var item in new[]{GoldRack,DiamondRack}){
            bool fitted=current==item;
            bool locked=blocked(fitted?Air:item);
            string label=fitted?(locked?"Locked":"Remove")+(narrow?" "+Grade(item):""):(narrow?"Fit ":"")+Grade(item);
            var button=VillageButton(label,()=>fit(fitted?Air:item),fitted,ItemArt(item,18));
            button.IsEnabled=enabled && !locked && (fitted || Walker.Bag.ContainsKey(item));
            button.ToolTip=locked?"In use · clear extra slots":fitted?$"Remove {Grade(item)} rack":
                $"Fit {Grade(item)} rack · {Walker.Bag.GetValueOrDefault(item)} carried";
            System.Windows.Automation.AutomationProperties.SetName(button,(fitted?"Remove ":"Fit ")+Grade(item)+" rack");
            button.Padding=new Thickness(1);
            row.Children.Add(button);
        }
        panel.Children.Add(row);
    }

    void StorageUpgrades(StackPanel panel,Cell? at){
        void Apply(string? error){
            if(error!=null){Notice(error);return;}
            pending=null;Changed();OutdoorStorage();
        }
        if(at is Cell chest){
            if(Land.Block(chest)!=Tile.Chest)return;
            var rack=Land.ChestRack(chest);
            panel.Children.Add(SectionBand("UPGRADES",Grade(rack)));
            RackControls(panel,rack,next=>Land.Contents(chest)?.Count>Valley.ChestSlots+CapacityRack.Pockets(next),item=>Apply(Walker.FitChest(Land,chest,item)));
            return;
        }
        var current=Walker.PackRack?.Item??Air;
        var slots=CapacityRack.Pockets(current);
        var used=Walker.Pockets?.Count??0;
        panel.Children.Add(SectionBand("BACKPACK",slots==0?"":$"{used}/{slots}"));
        RackControls(panel,current,next=>used>CapacityRack.Pockets(next),item=>Apply(Walker.FitPack(item)));
        if(slots==0)return;
        if(pending is Tile selected && selected!=Letterbox)
            panel.Children.Add(VillageButton("Stow stack",()=>Apply(Walker.PocketStack(selected,false)),false,ItemArt(selected,18)));
        else panel.Children.Add(Compact("Select a stack to stow",11,muted));
        var grid=new UniformGrid{Columns=3};
        foreach(var pair in Walker.Pockets??[]){
            var button=OptionButton(ItemArt(pair.Key,24),()=>Apply(Walker.PocketStack(pair.Key,true)));
            button.ToolTip=$"Take {pair.Value} {Label(pair.Key)}";grid.Children.Add(button);
        }
        for(int i=used;i<slots;i++)grid.Children.Add(new Border{Height=32,Margin=new(2),Background=earth});
        panel.Children.Add(grid);
    }

    Action TrainInventory(StackPanel panel,Valley.Route line,Action<string?,string> message){
        var kit=line.Kit;
        int level=CapacityRack.Level(kit.Grade);
        var cargo=new StackPanel();panel.Children.Add(cargo);
        panel.Children.Add(SectionBand("UPGRADES",$"{Grade(kit.Grade)} · {kit.Used}/{level}"));
        bool can=CanBind(BuilderHammer);
        void Fit(Tile socket,Tile item)=>message(Walker.FitTrain(Land,line,socket,item),"Train updated");
        var rack=new StackPanel();panel.Children.Add(rack);
        void Module(Tile item,string label,bool active,string hint){
            var button=VillageButton((active?"Remove ":"Fit ")+label,()=>Fit(item,active?Air:item),active,ItemArt(item,19));
            button.IsEnabled=can && (active || kit.Used<level && Walker.Bag.ContainsKey(item));
            button.ToolTip=hint;panel.Children.Add(button);
        }
        Module(TrainMotor,"motor",kit.Motor!=null,"+25% cruise speed · fit at home");
        Module(TrainTank,"tank",kit.Tank!=null,"Empty the loading chest. Place barrels beside both stops.");
        (int,Tile?,bool)? last=null;
        return ()=>{
            var state=(line.Count,line.CargoItem,line.Liquid);
            if(last==state)return;
            last=state;cargo.Children.Clear();rack.Children.Clear();
            RackControls(rack,kit.Grade,next=>kit.Used>CapacityRack.Level(next) || line.Count>CapacityRack.Freight(next),
                item=>Fit(GoldRack,item),can,false);
            int capacity=line.Liquid?Valley.TankSize:line.Capacity;
            cargo.Children.Add(SectionBand(line.Liquid?"WATER":"INVENTORY",$"{line.Count}/{capacity}"));
            var cells=new UniformGrid{Columns=4};
            for(int i=0;i<capacity;i+=8){
                int n=Math.Clamp(line.Count-i,0,8);
                var slot=new Grid{Height=30,Background=earth,Margin=new(1)};
                if(n>0 && line.CargoItem is Tile t){
                    slot.Children.Add(ItemArt(t,22));
                    var count=Compact(n.ToString(),11,bright,true);
                    count.HorizontalAlignment=HorizontalAlignment.Right;count.VerticalAlignment=VerticalAlignment.Bottom;
                    slot.Children.Add(count);slot.ToolTip=$"{n} {Label(t)}";
                }else slot.ToolTip="Empty";
                cells.Children.Add(slot);
            }
            cargo.Children.Add(cells);
        };
    }
}
