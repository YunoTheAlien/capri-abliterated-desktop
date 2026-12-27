using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static Button PictureButton(FrameworkElement art,string label,Action action,bool crumb=false){
        var button=Pick(art,action);
        button.Width=button.Height=button.MinHeight=crumb?23:32;
        button.MinWidth=0;
        button.Margin=new Thickness(crumb?0:3,0,crumb?0:3,0);
        button.Padding=new Thickness(1);
        button.VerticalAlignment=VerticalAlignment.Center;
        if(crumb){
            button.BorderBrush=Brushes.Transparent;
            button.Background=Brushes.Transparent;
        }
        button.ToolTip=label;
        AutomationProperties.SetName(button,label);
        return button;
    }
    Button CloseScreen()=>PictureButton(Sprite("common-actions",7,19),"Close",()=>Navigate(ActionId.Resume));
    static Image Glyph(string label)=>label switch{
            "Home"=>Sprite("navigation",0,18),
            "Player"=>Sprite("navigation",1,18),
            "Equipment"=>Sprite("navigation",4,18),
            "Storage"=>Sprite("navigation",5,18),
            "Tames"=>Sprite("navigation",3,18),
            "Build" or "BUILDING" or "Structures" or "DEPLOY" or "VILLAGE WARD"=>Sprite("directory-icons",4,18,5),
            "All villages"=>Sprite("directory-icons",11,18,5),
            "Residents" or "Tenants"=>Sprite("navigation",1,18),
            "Craft"=>Sprite("directory-icons",5,18,5),
            "Save & load"=>Sprite("directory-icons",10,18,5),
            "Settings"=>Sprite("directory-icons",13,18,5),
            "Field guide" or "Breeding" or "Rune pedestal"=>Sprite("navigation",2,18),
            _=>Sprite("directory-icons",11,18,5)
        };
    FrameworkElement Heading(string title,string leaf,bool throughTames=false,Settlement? village=null){
        var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,4,0)};
        var caption=Text(title,17,bright,true);caption.Margin=new Thickness(1,0,0,0);
        group.Children.Add(caption);
        var row=Line();group.Children.Add(row);
        static FrameworkElement Icon(string label)=>label switch{
            "Add structure"=>ItemArt(Tile.BuilderHammer,18),
            "Connect to village"=>ItemArt(Tile.VillageSign,18),
            _=>Glyph(label)
        };
        void Parent(string label,Action go){
            row.Children.Add(PictureButton(Icon(label),label,go,true));
            var arrow=Text("›",14,muted);arrow.Margin=new Thickness(3,0,3,0);row.Children.Add(arrow);
        }
        if(leaf!="Home")Parent("Home",()=>Navigate(ActionId.Home));
        if(village==null && (throughTames || leaf is "Equipment" or "Storage" or "Tames"))
            Parent("Player",()=>OpenPanel(PanelId.Status));
        if(throughTames)Parent("Tames",()=>OpenTames(selectedAnimal));
        if(village!=null){
            Parent("All villages",OpenVillages);
            if(leaf!=village.Name){
                row.Children.Add(PictureButton(ItemArt(Tile.Letterbox,18),village.Name,()=>OpenManagement(village),true));
                var arrow=Text("›",14,muted);arrow.Margin=new Thickness(3,0,3,0);row.Children.Add(arrow);
            }
            if(leaf is "Connect to village" or "Add structure" or "Tenants" || leaf=="Equipment" && gearParent==VillageView.Tenants)Parent("Structures",()=>{
                if(connecting?.VillageId==village.Id)activeLot=connecting;
                connecting=null;linkParent=null;structureTab=StructureTab.Building;
                selectedVillage=village.Id;chosenSite=activeLot?.Front;villageView=VillageView.Structures;
                siteMessage="";OpenPanel(PanelId.Villages);
            });
            if(leaf=="Connect to village" && connecting?.VillageId!=village.Id)Parent("Add structure",()=>ChooseStructure(village));
            if(leaf=="Equipment")Parent(gearParent.ToString(),()=>ShowVillage(gearParent));
        }
        var here=new Border{Child=leaf==village?.Name?ItemArt(Tile.Letterbox,18):Icon(leaf),BorderBrush=gold,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(3),Background=chosen,Width=23,Height=23,ToolTip=leaf};
        AutomationProperties.SetName(here,leaf);
        row.Children.Add(here);
        return group;
    }
}
