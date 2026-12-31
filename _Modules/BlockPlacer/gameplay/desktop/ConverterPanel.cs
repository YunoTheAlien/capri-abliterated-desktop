using BlockPlacer.Gameplay;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    void ConverterPanel(Cell at){
        var animals=Land.Animals;
        var available=animals.Tames(Seat).Where(a=>a.Mode==Behaviour.Stored).OrderBy(a=>a.Name).ToArray();
        var inside=animals.CrystalsAt(at).ToArray();
        var current=inside.FirstOrDefault(a=>a.Id==selectedAnimal);
        var body=new StackPanel{Width=808};
        var head=new DockPanel();
        var close=CloseScreen();DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        head.Children.Add(Heading("SOUL CONVERTER","Soul converter",true));body.Children.Add(head);
        var grid=TableLine(249,305,0);grid.Height=344;body.Children.Add(grid);
        var left=new DockPanel();
        var title=SectionBand("STORED CREATURES",available.Length.ToString());
        DockPanel.SetDock(title,Dock.Top);left.Children.Add(title);
        var rows=new StackPanel();
        var scroll=new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        left.Children.Add(scroll);At(grid,0,WornPanel(left));
        void Again(string? error=null,long? select=null,bool confirm=false){
            rosterScroll=scroll.VerticalOffset;tameMessage=error??"";
            selectedAnimal=select;confirmRelease=confirm?select:null;
            RefreshAnimals();Changed();TamePanel();
        }
        foreach(var a in available){
            var button=RosterEntry(LandView.Portrait(a.Kind,48,48,32,a.Mutated,palette:a.Coat,look:LookFor(a)),
                a.Name,"",a.Form.Name,ItemArt(a.Soul,25),"Insert crystal",false,
                ()=>Again(animals.MoveCrystal(journey!,Seat,at,a.Id,true),a.Id));
            button.ToolTip="Insert crystal";rows.Children.Add(button);
        }
        scroll.ScrollToVerticalOffset(rosterScroll);
        var centre=new StackPanel();At(grid,1,WornPanel(centre));
        centre.Children.Add(SectionBand("CRYSTALS",$"{inside.Length} / {Wildlife.ConverterSlots}"));
        var slots=new UniformGrid{Rows=1,Columns=Wildlife.ConverterSlots};
        for(int i=0;i<Wildlife.ConverterSlots;i++){
            var a=inside.ElementAtOrDefault(i);
            var cell=InventoryCell(StackArt(a?.Soul??Tile.Air),()=>Again(null,a?.Id),a!=null && a==current);
            cell.ToolTip=a?.Name??"Crystal";
            AutomationProperties.SetName(cell,$"Crystal slot {i+1}");
            slots.Children.Add(cell);
        }
        centre.Children.Add(slots);
        if(current!=null){
            centre.Children.Add(Compact(current.Name,14,bright,true));
            if(current.Owner==Seat){
                if(confirmRelease==current.Id){
                    centre.Children.Add(Compact("Consumes this creature permanently",13,gold));
                    centre.Children.Add(Pick("Confirm · "+current.Name,()=>Again(animals.ConvertCrystal(journey!,Seat,at,current.Id))));
                    centre.Children.Add(Pick("Cancel",()=>Again(null,current.Id)));
                }else{
                    var actions=TableLine(0,133);
                    At(actions,0,Pick("Take",()=>Again(animals.MoveCrystal(journey!,Seat,at,current.Id,false))));
                    var convert=Pick("Convert",()=>Again(null,current.Id,true));
                    convert.IsEnabled=!current.Young && Land.PedestalCharge(at)==0;
                    if(current.Young)convert.ToolTip="Adults only";
                    At(actions,1,convert);centre.Children.Add(actions);
                }
            }
        }
        bool charged=Land.PedestalCharge(at)>0;
        centre.Children.Add(SectionBand("OUTPUT"));
        var output=InventoryCell(StackArt(charged?Tile.ChargedCrystal:Tile.Air),()=>Again(Land.TakeCrystal(Walker,at),selectedAnimal));
        output.HorizontalAlignment=HorizontalAlignment.Left;output.IsEnabled=charged;
        AutomationProperties.SetName(output,"Take charged crystal");output.ToolTip="Charged crystal";
        centre.Children.Add(output);
        centre.Children.Add(Compact(tameMessage,13,gold));
        var right=new StackPanel();At(grid,2,WornPanel(right));
        bool enabled=animals.AreaDrain(at);
        right.Children.Add(SectionBand("AREA DRAIN"));
        right.Children.Add(OptionButton(enabled?"Area drain · On":"Area drain · Off",
            ()=>Again(animals.SetAreaDrain(journey!,Seat,at,!enabled),selectedAnimal),enabled));
        RosterStat(right,"Targets","Hostiles");
        RosterStat(right,"Range","6 blocks");
        RosterStat(right,"Sight","Clear path");
        FitPanel(body,true);
    }
}
