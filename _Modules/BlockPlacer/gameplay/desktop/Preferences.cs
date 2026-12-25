using System.IO;
using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    bool menuSound;
    void SoundPage(DockPanel page){
        var rows=new StackPanel();page.Children.Add(rows);
        rows.Children.Add(SectionBand("INTERFACE"));
        rows.Children.Add(ChoiceRow(Sprite("common-actions",2,34),"Menu sounds",
            menuSound?"On":"Off",menuSound,()=>{
                if(SaveLocal("menu-sound.json",!menuSound))menuSound=!menuSound;
                DrawSettings();
            }));
    }
    void CreativePage(DockPanel page){
        var rows=new StackPanel();page.Children.Add(rows);
        rows.Children.Add(SectionBand("CREATIVE"));
        var mode=ChoiceRow(ItemArt(Tile.Brick,44),"Creative mode",
            Walker.Creative?"On   ·   All blocks in Storage":"Off   ·   Using your survival inventory",Walker.Creative,()=>{
                Walker.Creative=!Walker.Creative;pending=null;Changed();DrawBelt();DrawSettings();
            },toggle:true);
        rows.Children.Add(mode);
        var flight=ChoiceRow(Sprite("directory-icons",11,40,5),"Flight",
            Walker.Creative?$"{(Walker.Flight?"On":"Off")}   ·   {keys["previewJump"]} to rise   ·   {keys["sneak"]} to descend":
            "Turn on Creative mode to fly",Walker.Creative && Walker.Flight,()=>{
                Walker.Flight=!Walker.Flight;Changed();DrawSettings();
            },toggle:true);
        flight.IsEnabled=Walker.Creative;
        rows.Children.Add(flight);
        rows.Children.Add(Text("Your Survival pack and hotbar stay separate.",14,muted));
    }
    void CheckpointPage(DockPanel page){
        var rows=new StackPanel();page.Children.Add(rows);
        rows.Children.Add(SectionBand("CURRENT WORLD"));
        var spot=Cell.At(Walker.Feet);
        rows.Children.Add(ChoiceRow(Sprite("directory-icons",11,44,5),Region,
            $"X {spot.X}    Y {spot.Y}    Z {spot.Z}    ·    {TimeSpan.FromSeconds(Walker.Seconds):hh\\:mm\\:ss}",true,()=>{}));
        var file=Path.Combine(saveDirectory,Land.CrystalZone?"CrystalBasin.v1.json":"Riverside.v1.json");
        rows.Children.Add(SectionBand("LOCAL SAVE",File.Exists(file)?File.GetLastWriteTime(file).ToString("dd MMM  HH:mm"):"No save yet"));
        var save=PictureButton(Sprite("common-actions",6,23),"Save now",()=>{
            if(Save()){DrawSettings();Notice(Region+" saved");}
        });
        var line=Line();line.Children.Add(save);line.Children.Add(Text("Save current world",15,bright,true));
        rows.Children.Add(WornPanel(line));
        var load=ChoiceRow(Sprite("directory-icons",10,40,5),"Load last save","Restore both local players",false,()=>{
            if(MessageBox.Show(this,$"Load the last {Region} save and discard unsaved changes?","Load",MessageBoxButton.YesNo,
                MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)ReloadLand();
        });
        load.IsEnabled=File.Exists(file);rows.Children.Add(load);
        rows.Children.Add(SectionBand("TIMED SAVE"));
        rows.Children.Add(ChoiceRow(Sprite("common-actions",6,34),"Timed save",
            timedSave.On?$"Every {timedSave.Minutes} minutes":"Off",timedSave.On,()=>SetTimedSave(timedSave with{On=!timedSave.On})));
        var every=TableLine(105,0,54);every.Height=34;
        At(every,0,Text("Minutes",14,bright,true));
        var minutes=Text(timedSave.Minutes.ToString(),14,gold,true);
        var slider=new Slider{Minimum=5,Maximum=10,Value=timedSave.Minutes,TickFrequency=1,IsEnabled=timedSave.On,
            VerticalAlignment=VerticalAlignment.Center,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(6)};
        System.Windows.Automation.AutomationProperties.SetName(slider,"Timed save minutes");
        slider.ValueChanged+=(_,_)=>{minutes.Text=((int)Math.Round(slider.Value)).ToString();if(!slider.IsMouseCaptureWithin)Finish();};
        slider.LostMouseCapture+=(_,_)=>Finish();
        void Finish(){if((int)Math.Round(slider.Value)!=timedSave.Minutes)SetTimedSave(timedSave with{Minutes=(int)Math.Round(slider.Value)});}
        At(every,1,slider);At(every,2,minutes);
        rows.Children.Add(WornPanel(every,2));
    }
    // A change to the timer counts from the last save, at once.
    internal void SetTimedSave(TimedSaving next){
        next=next.Fixed();
        if(!SaveLocal(TimedSaving.File,next))return;
        timedSave=next;
        if(dirty){saveAt=0;dirty=false;SaveLater(clock.ElapsedMilliseconds);}
        DrawSettings();
    }
    record Skin(int Coat,int Dye);
    string HistoryName=>NeonSeat?"Neon.skins.json":"Explorer.skins.json";
    IEnumerable<Skin> RecentSkins()=>(LoadLocal<Skin[]>(HistoryName)??[])
        .Where(s=>s is {Coat:>=0,Dye:>=0 and <4} && s.Coat<coats.Length).Distinct().Take(20);
    void RememberSkin(int coat,int dye)=>SaveLocal(HistoryName,RecentSkins().Prepend(new Skin(coat,dye)).Distinct().Take(20).ToArray());
    void SkinPage(DockPanel page){
        Appearance();
        var rows=new StackPanel();
        page.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        rows.Children.Add(SectionBand("CHEST SKINS","Most recent first"));
        string[] dyes=["Base","Leather","Iron grey","Forest"];
        var active=new Skin(settings.Coat,settings.Dye);
        foreach(var skin in RecentSkins().Prepend(active).Distinct()){
            rows.Children.Add(ChoiceRow(CoatIcon(skin.Coat,42),coats[skin.Coat].Name,dyes[skin.Dye],skin==active,()=>{
                var next=settings.Copy();next.Coat=skin.Coat;next.Dye=skin.Dye;
                if(StoreSettings(next))DrawSettings();
            }));
        }
    }
}
