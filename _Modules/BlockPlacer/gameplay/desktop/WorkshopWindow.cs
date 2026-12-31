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
    static readonly int Mainline=Environment.GetCommandLineArgs().Contains("--mainline-30")?30:
        Environment.GetCommandLineArgs().Contains("--mainline-12")?12:0;
    static readonly bool RailTrial=Environment.GetCommandLineArgs().Contains("--rail-world");
    string WindowTitle=>Mainline!=0?$"BlockPlacer · Mainline {Mainline} · M → Train map":RailTrial?"BlockPlacer · Freight valley · Map → Train map":KyotoKitchen.Joinery?"BlockPlacer · Mulberry joinery · PgUp / PgDn views · F6 entry · F7 flight":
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
    // Item mods before any world opens; what each said is kept beside them in load.txt.
    internal static IReadOnlyList<string> LoadMods(string folder){
        var said=Mods.LoadFolder(folder);
        try{if(Directory.Exists(folder))File.WriteAllLines(Path.Combine(folder,"load.txt"),said);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        return said;
    }
    [STAThread]
    public static void Main()
    {
        var invitation=TakeCompanionSession();
        var app=new Application();
        var args=Environment.GetCommandLineArgs();
        bool check=Guid.TryParseExact(Environment.GetEnvironmentVariable("DESKTOPNEON_STORE_CHECK"),"N",out var test);
        string Storage(string profile)=>Path.Combine(check?Path.Combine(Path.GetTempPath(),"DesktopNeon"):DataHome.Folder,
            "BlockPlacer",check?"Check-"+test.ToString("N"):profile);
        if(!check)LoadMods(Path.Combine(DataHome.Folder,"mods","blockplacer"));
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
        if(RailTrial)profile="FreightValleyFuel";
        if(Mainline!=0)profile="FreightMainlineFuel"+Mainline;
        if(check)profile="Check-"+test.ToString("N");
        using var focus=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DesktopNeon.BlockPlacer.Focus."+profile);
        using var single=new Mutex(true,"Local\\DesktopNeon.BlockPlacer."+profile,out bool first);
        if(!first){focus.Set();return;}
        try{
            var storage=Storage(profile);
            var window=new WorkshopWindow(storage,true,yard,practice,stations,mill,belts,cargo,factory,village);
            if(invitation is {} link)window.AttachCompanion(link);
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
        timedSave=LoadLocal<TimedSaving>(TimedSaving.File) is {} kept?kept.Fixed():new();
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
        down.Clear();sneak=default;StopWork();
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
        down.Clear();sneak=default;StopWork();
        noticePanel.Visibility=Visibility.Collapsed;
        candidate=null;gearPage=GearPage.Gear;
        ClearCompany();
        ChangeController();
        Changed();Rebuild();
    }

    internal void Navigate(ActionId action)
    {
        CancelProgramming();
        down.Clear();sneak=default;StopWork();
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
    void Changed(){SaveLater(clock.ElapsedMilliseconds);Animate();}
    // Settled 962 and 966: a change waits for the timed world save, every five minutes, never
    // straight away; closing, losing focus and Save still write at once.
    // Settled 962: settable 5 to 10 minutes, with a switch, in Save & load (there is no Gameplay page).
    internal const long SaveEvery=5*60_000;
    internal sealed record TimedSaving(bool On=true,int Minutes=5){
        internal const string File="timed-save.json";
        internal TimedSaving Fixed()=>this with{Minutes=Math.Clamp(Minutes,5,10)};
        internal long Every=>Minutes*60_000L;
    }
    internal TimedSaving timedSave=new();
    long lastSave;
    DispatcherTimer? saveTimer;
    internal bool Unsaved=>dirty || spreading!=null;
    // Settled 1001 A: a timed save writes the world's region files a few a frame, its world file last.
    Expedition.SavePlan? spreading;
    internal static readonly long SpreadBudget=System.Diagnostics.Stopwatch.Frequency*2/1000;
    internal long SaveDueAt=>saveAt;
    internal long LastSave=>lastSave;
    void SaveLater(long now){
        if(dirty && saveAt!=long.MaxValue)return;
        // Switched off: closing, losing focus and Save world still write it.
        dirty=true;saveAt=timedSave.On?Math.Max(now,lastSave+timedSave.Every):long.MaxValue;
        if(!timedSave.On){saveTimer?.Stop();return;}
        saveTimer??=new DispatcherTimer();
        saveTimer.Stop();
        saveTimer.Tick-=SaveDue;saveTimer.Tick+=SaveDue;
        saveTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,saveAt-now));saveTimer.Start();
    }
    void SaveDue(object? sender,EventArgs e){
        saveTimer!.Stop();
        if(dirty && clock.ElapsedMilliseconds>=saveAt){TimedSave();Animate();}
    }
    // Closing, losing focus and Save world: everything at once.
    internal bool Save()
    {
        try{
            spreading=null;
            if(reviewYard || practice){dirty=false;return true;}
            long probe=Probe.Begin();
            RecordTime();journey?.Save(saveDirectory);
            Probe.End("save",probe);
            dirty=false;lastSave=clock.ElapsedMilliseconds;saveTimer?.Stop();return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){SaveFailed();return false;}
    }
    // The timer's save: begun here, carried on a little each frame until the world file is written.
    void TimedSave(){
        if(reviewYard || practice || journey==null){Save();return;}
        try{
            if(spreading==null){
                RecordTime();
                spreading=journey.BeginSave(saveDirectory);
                // A change from here on waits for the next timed save.
                dirty=false;saveTimer?.Stop();lastSave=clock.ElapsedMilliseconds;
            }
            long probe=Probe.Begin();
            bool done=spreading.Step(SpreadBudget);
            Probe.End("save",probe);
            if(done)spreading=null;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){spreading=null;SaveFailed();}
    }
    // Tried again at the next timed save once something changes.
    void SaveFailed(){lastSave=clock.ElapsedMilliseconds;saveAt=long.MaxValue;Notice("Save failed. Check available space and folder access.");}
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
        if(spreading!=null || dirty && now>=saveAt)TimedSave();
        if(frames && !FieldActive){
            StopFrames();
            if(dirty || spreading!=null || now<noticeUntil || fitting!=null)Animate();
        }
        if(!FieldActive && !CraftRunning && (fitting==null || !State.Focused || !(studio?.Active??fitting.Active(walking))) && down.Count==0 && now>=noticeUntil)
            timer.Stop();
    }
}
