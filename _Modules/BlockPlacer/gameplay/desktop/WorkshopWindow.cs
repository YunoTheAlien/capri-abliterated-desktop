using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BlockPlacer.Gameplay;
using Page=BlockPlacer.Gameplay.Page;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("WindowChecks")]
namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow : Window
{
    string Region=>journey?.Land.CrystalZone==true?"Crystal Basin":"Riverside";
    string WindowTitle=>KyotoKitchen.Joinery?"BlockPlacer · Mulberry joinery · PgUp / PgDn views · F6 entry · F7 flight":
        KyotoKitchen.Quarry?"BlockPlacer · Glowpool quarry · PgUp / PgDn views · F6 path · F7 flight":
        KyotoKitchen.Smith?"BlockPlacer · Lee’s smithy · PgUp / PgDn views · F6 entry · F7 flight":
        KyotoKitchen.House?"BlockPlacer · Neoni House · PgUp / PgDn rooms · F6 entry · F7 flight":
        KyotoKitchen.Active?"BlockPlacer · Kyoto kitchen · PgUp / PgDn views · F6 doorway · F7 flight":
        FlatTour?"BlockPlacer · PgUp / PgDn buildings · F6 blocks · F7 flight · Middle click to copy":
        villageTest && TownTames?"BlockPlacer · Town and Tames · Esc for Home":
        villageTest?"BlockPlacer · Village · Shift + RMB with hammer · F6 restock":factoryTest?"BlockPlacer · Riverside works · RMB wheel brake · F6 restock":
        cargoTest?"BlockPlacer · Belt storage · RMB wheel brake · F6 restock":
        beltTest?"BlockPlacer · Belt workshop · RMB wheel brake · F6 restock":millTest?"BlockPlacer · Waterwheel test · F6 restock":stationTest?"BlockPlacer · Station test · F6 restock":practice?"BlockPlacer · Crafting practice":reviewYard?"BlockPlacer · Crafting and machinery review":"BlockPlacer  ·  "+Region+"  ·  "+(NeonSeat?"Neon":"You");
    readonly string saveDirectory;
    readonly HashSet<Key> down=[];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    readonly Stopwatch clock=Stopwatch.StartNew();
    long last,noticeUntil,saveAt;
    bool dirty;
    // Older installs share this lock and store their expedition saves, keys
    // and animation clips in this directory. Keep both names for compatibility.
    [STAThread]
    public static void Main()
    {
        var app=new Application();
        var args=Environment.GetCommandLineArgs();
        bool check=Guid.TryParseExact(Environment.GetEnvironmentVariable("DESKTOPNEON_STORE_CHECK"),"N",out var test);
        string Storage(string profile)=>Path.Combine(check?Path.GetTempPath():Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DesktopNeon","BlockPlacer",check?"Check-"+test.ToString("N"):profile);
        if(args.Contains("--join-local")){app.Run(new SharedWindow(null,true,directory:Storage("Workshop")));return;}
        if(args.Contains("--timber-road")){app.Run(ForestWalk.OpenTown());return;}
        int plan=args.Contains("--joinery-plan")?6:args.Contains("--quarry-plan")?5:
            args.Contains("--smith-plan")?4:args.Contains("--house-plan")?0:-1;
        if(plan>=0){
            app.Run(new HousePlan(plan));return;
        }
        bool practice=Environment.GetCommandLineArgs().Any(x=>x is "--craft-practice" or "--flint-trial");

        bool yard=!practice && Environment.GetCommandLineArgs().Contains("--model-yard");
        bool mill=!practice && !yard && Environment.GetCommandLineArgs().Contains("--mill-test");
        bool belts=!practice && !yard && Environment.GetCommandLineArgs().Contains("--belt-test");
        bool stations=mill || !practice && !yard && Environment.GetCommandLineArgs().Contains("--station-test");
        bool cargo=!practice && !yard && Environment.GetCommandLineArgs().Contains("--cargo-test");
        bool factory=!practice && !yard && Environment.GetCommandLineArgs().Contains("--factory-test");
        bool claims=TownTames || Environment.GetCommandLineArgs().Contains("--village-claims");
        bool village=!practice && !yard && (FlatTour || claims || Environment.GetCommandLineArgs().Contains("--village-test"));
        var profile=village?(TownTames?"TownTames":claims?"VillageClaims":"VillageTrial"):factory?"RiversideWorks":cargo?"BeltStorage":belts?"BeltWorkshop":mill?"MillworksTest":stations?"StationTest":practice?"CraftPractice":yard?"ModelYard":"Workshop";
        if(FlatTour)profile=KyotoKitchen.Joinery?"NeoniJoinery01":KyotoKitchen.Quarry?"NeoniQuarry01":
            KyotoKitchen.Smith?"NeoniSmithy01":KyotoKitchen.House?"NeoniHouse04":KyotoKitchen.Active?"KyotoKitchen01":
            ColonyYard.Styles?"ColonyStyles2":"ColonyFlatworld";
        if(check)profile="Check-"+test.ToString("N");
        using var focus=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DesktopNeon.BlockPlacer.Focus."+profile);
        using var single=new Mutex(true,"Local\\DesktopNeon.BlockPlacer."+profile,out bool first);
        if(!first){focus.Set();return;}
        try{
            var storage=Storage(profile);
            var window=new WorkshopWindow(storage,true,yard,practice,stations,mill,belts,cargo,factory,village);
            var watch=ThreadPool.RegisterWaitForSingleObject(focus,(_,_)=>window.Dispatcher.InvokeAsync(()=>{
                Window active=window.Shared is {} play?play:window;
                if(active.WindowState==WindowState.Minimized)active.WindowState=WindowState.Normal;
                active.Activate();
            }),null,Timeout.Infinite,false);
            try{app.Run(window);}
            finally{watch.Unregister(null);}
        }catch(Exception ex){
            MessageBox.Show("BlockPlacer could not open. "+ex.Message,"BlockPlacer");
        }
    }

    void InitializeWindow()
    {
        LoadKeys();
        menuSound=LoadLocal<bool>("menu-sound.json");
        AddHandler(Button.ClickEvent,new RoutedEventHandler((_,_)=>{
            if(menuSound)System.Media.SystemSounds.Asterisk.Play();
        }),true);
        if(Enum.TryParse<JointDisplay>(LoadLocal<string>(jointFile),out var mode) && Enum.IsDefined(mode))
            jointMode=mode;
        Width=1180;Height=760;MinWidth=760;MinHeight=540;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UseLayoutRounding=true;
        CreateLayout();
        LoadDisplay();
    }

    void ConnectInput()
    {
        Title=WindowTitle;
        Rebuild();
        ConnectSlotDrag();
        PreviewKeyDown+=(_,e)=>{
            if(dragSource==null){e.Handled=HandleKey(e.Key,e.IsRepeat);return;}
            if(e.Key==Key.Escape)CancelSlotDrag();
            e.Handled=true;
        };
        PreviewKeyUp+=(_,e)=>ReleaseKey(e.Key);
        Deactivated+=(_,_)=>LoseFocus();
        Activated+=(_,_)=>{Send(ActionId.Focus);if(reviewYard)Send(ActionId.Resume);if(State.Page==Page.Play)CaptureLook();if(fitting!=null)Animate();};
        ContentRendered+=(_,_)=>{if(State.Page==Page.Play && !terrain.IsMouseCaptured)CaptureLook();};
        timer.Tick+=(_,_)=>Tick();
        animalTimer.Tick+=(_,_)=>AnimalTick();
        IsVisibleChanged+=(_,_)=>{
            if(IsVisible && State.Focused && State.Page==Page.Play){
                ConditionTime=lastAnimalTick=clock.ElapsedMilliseconds;
                animalTimer.Start();
            }
            else animalTimer.Stop();
        };
        Closed+=(_,_)=>animalTimer.Stop();
        Closing+=(_,e)=>{
            if(Shared!=null){e.Cancel=true;Shared.Close();return;}
            if(studio!=null && !studio.CanLeave()){e.Cancel=true;return;}
            StopWork();
            if(dirty && !Save() && MessageBox.Show("Unable to save. Close and lose these changes?",
                "BlockPlacer",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)e.Cancel=true;
        };
        Closed+=(_,_)=>{StopFrames();timer.Stop();};
    }

    internal void LoseFocus()
    {
        previewHeld.Clear();UpdateDirection();
        down.Clear();StopWork();
        noticePanel.Visibility=Visibility.Collapsed;
        waitingFor=null;
        Send(ActionId.Blur);
        if(reviewYard)return;
        if(practice && panel==PanelId.Craft && overlay.IsVisible)return;
        if(dirty)Save();
        if(studio!=null){studio.Pause();return;}
        Rebuild();
    }

    void SwitchPlayer()
    {
        if(State.Page!=Page.Home || !State.Focused)return;
        down.Clear();StopWork();
        noticePanel.Visibility=Visibility.Collapsed;
        candidate=null;gearPage=GearPage.Gear;
        ClearCompany();
        ChangeController();
        Changed();Rebuild();
    }

    internal void Navigate(ActionId action)
    {
        CancelProgramming();
        down.Clear();StopWork();
        panel=PanelId.Home;waitingFor=null;ClearCraft();
        Send(action);
        Rebuild();
    }

    // Only implemented in the isolated room regression harness.
    bool frames;
    TimeSpan? frameTime;
    void RenderFrame(object? sender,EventArgs args){
        var time=((RenderingEventArgs)args).RenderingTime;
        if(time==frameTime)return;
        frameTime=time;
        Tick();
    }
    void StopFrames(){
        if(!frames)return;
        CompositionTarget.Rendering-=RenderFrame;
        frames=false;frameTime=null;
    }
    void Animate()
    {
        // Keep active world input in step with the compositor. Timer granularity
        // can turn a requested 16 ms into two 15.6 ms clock intervals.
        if(FieldActive && IsVisible){
            if(frames)return;
            timer.Stop();frames=true;last=clock.ElapsedMilliseconds;
            CompositionTarget.Rendering+=RenderFrame;
        }else if(!timer.IsEnabled && !frames){
            last=clock.ElapsedMilliseconds;timer.Start();
        }
    }
    void Changed(){dirty=true;saveAt=clock.ElapsedMilliseconds+1100;Animate();}
    internal bool Save()
    {
        try{
            if(reviewYard || practice){dirty=false;return true;}
            long probe=Probe.Begin();
            RecordTime();journey?.Save(saveDirectory);
            Probe.End("save",probe);
            dirty=false;return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            saveAt=long.MaxValue;Notice("Save failed. Check available space and folder access.");return false;
        }
    }
    void Notice(string message)
    {
        notice.Text=message;noticePanel.Visibility=Visibility.Visible;
        noticeUntil=clock.ElapsedMilliseconds+2300;Animate();
    }

    void Tick()
    {
        long now=clock.ElapsedMilliseconds;
        int ms=(int)Math.Clamp(now-last,0,80);last=now;
        long probe=Probe.Begin();
        // A real frame keeps attaching waiting regions until 3 ms is spent, so a fast walk is not held to one a frame.
        Step(ms,now,3);
        Probe.End("frame step",probe);
    }

    // A step with no budget attaches one waiting region, so pictures taken after counted steps repeat exactly.
    internal void Step(int ms,long now,double budget=0)
    {
        if(State.Focused){
            if(studio!=null)studio.Advance(ms);
            else fitting?.Advance(ms,PlayerAngle,walking);
        }
        if(State.Page==Page.Play && State.Focused)OutdoorStep(ms,budget,now);
        if(panel==PanelId.Craft && State.Focused)AdvanceCraft(ms);
        if(now>=noticeUntil)noticePanel.Visibility=Visibility.Collapsed;
        if(dirty && now>=saveAt)Save();
        if(frames && !FieldActive){
            StopFrames();
            if(dirty || now<noticeUntil || fitting!=null)Animate();
        }
        if(!FieldActive && !CraftRunning && (fitting==null || !State.Focused || !(studio?.Active??fitting.Active(walking))) && down.Count==0 && now>=noticeUntil && (!dirty || saveAt==long.MaxValue))
            timer.Stop();
    }
}
