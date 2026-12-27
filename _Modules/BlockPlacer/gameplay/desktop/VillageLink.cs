using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static void LinkPanel(StackPanel body,Workplace source,VillagePlan plan,VillageEntry[] towns,
        Guid current,Guid? selected,Func<Cell,int> distance,Action<Guid> select,Action<Guid> add){
        towns=towns.Where(v=>v.Id!=current).ToArray();
        var village=towns.FirstOrDefault(v=>v.Id==selected)??towns.FirstOrDefault();
        var columns=TableLine(254,292,0);columns.Height=404;body.Children.Add(columns);
        var left=new DockPanel();var middle=new StackPanel();var right=new StackPanel();
        At(columns,0,WornPanel(left));At(columns,1,WornPanel(middle));At(columns,2,WornPanel(right));
        Docked(left,SectionBand("VILLAGES",towns.Length.ToString()));
        var rows=new StackPanel();left.Children.Add(VillageRows(rows));
        foreach(var v in towns){
            string owner=v.Manager==null?"Independent":v.Mine?"Yours":"Managed";
            var row=ChoiceRow(ItemArt(Tile.Letterbox,36),v.Name,$"{distance(v.Centre)} blocks · {owner}",
                v.Id==village?.Id,()=>select(v.Id),compact:true);
            if(v.Id==village?.Id)row.Loaded+=(_,_)=>row.BringIntoView();
            rows.Children.Add(row);
        }
        middle.Children.Add(SectionBand(VillagePlan.Names[source.Design].ToUpperInvariant(),"Lv "+source.Level));
        middle.Children.Add(WornPanel(LandView.HouseView(plan,250,178),2));
        middle.Children.Add(SectionBand("STRUCTURE",$"{source.Front.X}, {source.Front.Z}"));
        if(village==null){rows.Children.Add(Text("No other villages",14,muted));return;}
        var button=VillageButton("Add structure",()=>add(village.Id),true);
        button.IsEnabled=village.Mine || village.Manager==null;
        middle.Children.Add(button);
        right.Children.Add(SectionBand(village.Name.ToUpperInvariant()));
        void Count(FrameworkElement icon,string name,int count,string unit){
            var row=ChoiceRow(icon,name,$"{count} {unit}"+(count==1?"":"s"),false,()=>{},compact:true);
            row.Focusable=false;row.IsHitTestVisible=false;right.Children.Add(row);
        }
        Count(ItemArt(Tile.BuilderHammer,36),"Structures",village.Buildings,"building");
        Count(Sprite("navigation",1,36),"Residents",village.Count,"villager");
        right.Children.Add(SectionBand("UPGRADE LIMIT","Level "+village.HallLevel));
        if(!button.IsEnabled)right.Children.Add(Text("Managed elsewhere",14,muted));
    }
}
