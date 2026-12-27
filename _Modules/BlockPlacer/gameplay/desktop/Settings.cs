using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    double bindingOffset;
    void DrawSettings(){
        var body=new StackPanel{Width=660};
        var title=new DockPanel();
        var close=CloseScreen();
        DockPanel.SetDock(close,Dock.Right);title.Children.Add(close);
        if(panel is PanelId.Video or PanelId.Keys){
            var reset=panel==PanelId.Video?OptionButton("Reset display",()=>{
                ResetDisplay();Walker.HorizontalRegions=Walker.VerticalRegions=2;Walker.Particles=true;SetWingCollision(false);Walker.ThirdPerson=false;Changed();DrawSettings();
            }):OptionButton("Reset keybinds",()=>{waitingFor=null;ResetKeys();StoreKeys();Rebuild();});
            reset.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(reset,Dock.Right);title.Children.Add(reset);
        }
        title.Children.Add(panel==PanelId.Checkpoint?Heading("SAVE & LOAD","Save & load"):Heading("SETTINGS","Settings"));
        body.Children.Add(title);
        var columns=TableLine(166,0);columns.Height=406;
        var sections=new DockPanel();
        var choices=new StackPanel();
        var page=new DockPanel();
        At(columns,0,WornPanel(sections));At(columns,1,WornPanel(page));
        body.Children.Add(columns);
        foreach(var (id,label) in new[]{(PanelId.Keys,"Keybinds"),(PanelId.Video,"Display"),(PanelId.PlayerSettings,"Player"),(PanelId.Skins,"Skin history"),(PanelId.Sound,"Sound"),(PanelId.Company,"World"),(PanelId.Creative,"Creative"),(PanelId.Checkpoint,"Save & load")}){
            bool active=id==panel;
            var line=new DockPanel();
            var arrow=Compact("›",14,active?gold:muted,true);
            DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
            line.Children.Add(Text(label,15,active?gold:bright,true));
            var entry=OptionButton(line,()=>OpenPanel(id),active);
            entry.Height=34;
            entry.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            choices.Children.Add(entry);
        }
        var world=new StackPanel();
        world.Children.Add(SectionBand("WORLD"));
        var info=Line();info.Children.Add(Sprite("directory-icons",11,31,5));
        var detail=new StackPanel();
        detail.Children.Add(Compact(Region,13,bright,true));
        detail.Children.Add(Compact("Seed "+Land.Seed,12,muted));
        info.Children.Add(detail);world.Children.Add(info);
        DockPanel.SetDock(world,Dock.Bottom);sections.Children.Add(world);
        sections.Children.Add(choices);

        if(panel==PanelId.Keys)BindingPage(page);
        else if(panel==PanelId.Video)DrawVideo(page);
        else if(panel==PanelId.Checkpoint)CheckpointPage(page);
        else if(panel==PanelId.Skins)SkinPage(page);
        else if(panel==PanelId.Sound)SoundPage(page);
        else if(panel==PanelId.Creative)CreativePage(page);
        else if(panel==PanelId.Company)CompanionPage(page);
        else PlayerPage(page);
        // Hold the header and section targets still as the shorter Player page opens.
        FitPanel(body,reserveHeight:406-columns.Height);
    }

    void BindingPage(DockPanel page){
        var rows=new StackPanel();
        var scroll=new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};
        page.Children.Add(scroll);
        // Editing a key redraws the panel. Keep the scrolled group under the pointer.
        scroll.ScrollToVerticalOffset(bindingOffset);
        scroll.ScrollChanged+=(_,_)=>{if(panel==PanelId.Keys && scroll.IsVisible)bindingOffset=scroll.VerticalOffset;};
        static int Group(string id)=>id switch{
            "forward" or "back" or "left" or "right" or "previewJump" or "run" or "sneak"=>0,
            "map" or "blocks" or "inventory" or "reheat" or "drop" or "save"=>1,
            _=>2
        };
        foreach(var group in bindings.GroupBy(b=>Group(b.Id)).OrderBy(g=>g.Key)){
            var section=new StackPanel();
            section.Children.Add(SectionBand(group.Key switch{0=>"MOVE",1=>"ACTIONS",_=>"HOTBAR"},"KEY"));
            foreach(var b in group){
                var line=TableLine(0,119);line.Height=34;
                var key=keys[b.Id];
                string caption=key switch{
                    >=Key.D0 and <=Key.D9=>(key-Key.D0).ToString(),
                    Key.LeftShift=>"Left Shift",Key.RightShift=>"Right Shift",
                    Key.LeftCtrl=>"Left Ctrl",Key.RightCtrl=>"Right Ctrl",_=>key.ToString()
                };
                var pick=OptionButton(waitingFor==b.Id?"…":caption,()=>{
                    bindingOffset=scroll.VerticalOffset;waitingFor=b.Id;Rebuild();
                },waitingFor==b.Id);
                pick.ToolTip=b.Label;
                At(line,0,Text(b.Label,14,bright,true));At(line,1,pick);
                section.Children.Add(new Border{Child=line,BorderBrush=Ink("694F3B22"),
                    BorderThickness=new Thickness(0,0,0,1),Margin=new Thickness(3,0,3,0)});
            }
            rows.Children.Add(WornPanel(section,2));
        }
    }

    void PlayerPage(DockPanel page){
        var body=new StackPanel();
        page.Children.Add(body);
        body.Children.Add(SectionBand("GAME MODE"));
        foreach(bool creative in new[]{false,true})
            body.Children.Add(ChoiceRow(ItemArt(creative?Tile.Brick:Tile.Pick,44),
                creative?"Creative":"Survival",
                creative?"Build freely and keep your survival pack.":"Gather materials and craft from your pack.",
                Walker.Creative==creative,()=>{
                    Walker.Creative=creative;pending=null;Changed();DrawBelt();DrawSettings();
                }));
    }
}
