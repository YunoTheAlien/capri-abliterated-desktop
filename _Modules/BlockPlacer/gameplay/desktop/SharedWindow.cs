using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BlockPlacer.Gameplay;
using BlockPlacer.Rendering;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal SharedWindow? Shared {get;private set;}
    void OpenShared(bool host){
        if(Shared!=null || host && !Save())return;
        // The solo renderer subscribes to Valley events on the UI thread.
        // Load a separate copy for the host, then hand it back only after shutdown.
        Expedition? hosted=null;
        if(host){
            try{
                hosted=Expedition.Load(saveDirectory,Land.CrystalZone);
                if(hosted.Recovered){Notice("Only the backup could be read. Hosting cancelled.");return;}
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){
                Notice("Unable to open the saved world for hosting");return;
            }
        }
        bool show=IsVisible;
        int MaxHealth(string player){
            var wear=WearSettings.Read(LoadLocal<WearSettings>(player+".parts.json"));
            var off=LoadLocal<string[]>(player+".look.json");
            var hidden=Explorer.Outfit.Where(p=>off==null?!p.Default:off.Contains(p.Id)).Select(p=>p.Id).ToHashSet();
            return OutfitTotals(hidden,wear.Coat)[0];
        }
        var shared=new SharedWindow(hosted,usePointer,keys,saveDirectory,
            host?MaxHealth("Explorer"):10,host?MaxHealth("Neon"):10);
        Shared=shared;
        shared.Closed+=(_,_)=>{
            Shared=null;
            if(hosted!=null){
                ClearCompany();InstallWorld(hosted);Changed();Save();
            }
            if(show){Show();Activate();}
            Send(ActionId.Focus);Navigate(ActionId.Home);
        };
        if(show){Hide();shared.Show();}
        shared.Start();
    }

    internal sealed partial class SharedWindow : Window
    {
        readonly RiversideHost? server;
        readonly string? folder;
        readonly bool capture;
        readonly Dictionary<string,Key> controls;
        readonly Grid stage=new(),world=new(),hud=new(){IsHitTestVisible=false};
        readonly Border shade=new(){Background=Ink("970D0907")};
        readonly PasswordBox ticket=new(){MaxLength=160,FontSize=15,Padding=new Thickness(9),Margin=new Thickness(3),
            Background=Ink("28190F"),Foreground=bright,BorderBrush=rim};
        readonly TextBlock status=Text("",14,muted);
        readonly DispatcherTimer pulse=new(){Interval=TimeSpan.FromMilliseconds(50)};
        readonly CancellationTokenSource lifetime=new();
        RiversideClient? client;
        bool busy,ending,allowClose,inPack;
        long savedAt;
        int packPage;
        internal SharedWindow? Guest {get;private set;}
        internal RiversideInvite Invitation=>server!.Invite(1);
        internal PlayView? Snapshot=>client?.Latest?.View;
        internal bool Paused=>shade.Visibility==Visibility.Visible;
        internal bool Ready=>client?.Connected==true && Snapshot!=null && !busy;
        internal SharedWindow(Expedition? host,bool usePointer,Dictionary<string,Key>? mapping=null,string? directory=null,
            int explorerHealth=10,int neonHealth=10){
            controls=mapping??bindings.ToDictionary(b=>b.Id,b=>b.Default);
            capture=usePointer;folder=directory;
            Resources=new ResourceDictionary{Source=new Uri("/BlockPlacer;component/Tiles.xaml",UriKind.Relative)};
            Content=MasterFrame.Wrap(this,stage);
            Title="BlockPlacer  ·  Play together  ·  "+(host==null?"Guest":"Host");
            Width=1180;Height=760;MinWidth=760;MinHeight=540;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
            world.Background=Ink("28190F");
            stage.Children.Add(world);stage.Children.Add(hud);stage.Children.Add(shade);
            slots=new(this,stage,ItemArt);slots.ConnectSlotDrag();
            status.TextWrapping=TextWrapping.Wrap;
            SetupControls();
            pulse.Tick+=async (_,_)=>await UpdateRoom();
            Deactivated+=(_,_)=>{if(!Paused)Pause();};
            Closing+=async (_,e)=>{
                if(allowClose)return;
                e.Cancel=true;
                if(ending)return;
                ending=true;pulse.Stop();ReleaseInput();lifetime.Cancel();
                Guest?.Close();
                await Dispatcher.Yield(DispatcherPriority.Background);
                if(client!=null)await client.DisposeAsync();
                if(server!=null){
                    try{await server.DisposeAsync();}
                    catch(Exception ex) when(ex is IOException or InvalidOperationException or UnauthorizedAccessException){
                        // The owner retains the expedition for its normal save path.
                    }
                }
                lifetime.Dispose();allowClose=true;Close();
            };
            if(host!=null){
                server=new RiversideHost(host,explorerHealth,neonHealth);
                client=new(server.Invite(0));
            }
            Menu();
        }
        internal void Start(){
            if(client!=null)_=Connect();
            else ticket.Focus();
        }
        Button ButtonFor(string label,Action use,bool selected=false){
            var b=Pick(label,use,selected);b.MinHeight=36;b.Margin=new Thickness(3);
            AutomationProperties.SetName(b,label);
            return b;
        }
        void RailMenu(){
            Pause();
            var body=new StackPanel{Width=480};
            var top=new DockPanel();
            var back=ButtonFor("Back to game",Resume);
            DockPanel.SetDock(back,Dock.Right);top.Children.Add(back);
            top.Children.Add(Text("BUILDER HAMMER",19,bright,true));body.Children.Add(top);
            body.Children.Add(ButtonFor("Saved structures",()=>Shelf(0)));
            foreach(var group in railDesigns.GroupBy(d=>d.Group)){
                body.Children.Add(SectionBand(group.Key.ToUpperInvariant()));
                var tiles=new WrapPanel{ItemWidth=160};
                void Add(RailPlan plan,string title){
                    var face=new StackPanel{Width=126};
                    face.Children.Add(LandView.RailPreview(plan==RailPlan.Return?RailPlan.Signal:plan,54));
                    var label=Text(title,13,bright,true);label.HorizontalAlignment=HorizontalAlignment.Center;
                    face.Children.Add(label);
                    var button=Pick(face,()=>{
                        Resume();Queue(new(PlayAction.Rail,Tile.BuilderHammer,Plan:plan));
                    },Snapshot?.Rail?.Plan==plan);
                    AutomationProperties.SetName(button,title);tiles.Children.Add(button);
                }
                foreach(var choice in group){
                    if(choice.Plan==RailPlan.Stop)continue;
                    Add(choice.Plan,choice.Title);
                    if(choice.Plan==RailPlan.Signal)Add(RailPlan.Return,"Return signal");
                }
                body.Children.Add(tiles);
            }
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(16)};
        }
        void Menu(string? message=null){
            draftName=null;draftNotice=null;draftVersion=0;
            ClearConversation();ClearSite();ClearRoster();
            inPack=false;shade.Visibility=Visibility.Visible;shade.Child=null;
            var body=new StackPanel{Width=390};
            var banner=Line();
            banner.Children.Add(ItemArt(Tile.GlowFern,42));
            var words=new StackPanel();
            words.Children.Add(Text("PLAY TOGETHER",19,bright,true));
            words.Children.Add(Text(server!=null?"Host  ·  Explorer":"Guest  ·  Neon",14,gold,true));
            banner.Children.Add(words);body.Children.Add(banner);
            void Hint(string text){
                var note=Text(text,14,muted);note.TextWrapping=TextWrapping.Wrap;body.Children.Add(note);
            }
            if(client==null){
                Hint("Paste a local or LAN invitation from a host you trust. Use matching game builds. You’ll play as their Neon explorer.");
                if(ticket.Parent is Panel old)old.Children.Remove(ticket);
                AutomationProperties.SetName(ticket,"Game invitation");body.Children.Add(ticket);
                body.Children.Add(ButtonFor("Join game",Join,true));
            }else if(client.Connected && Snapshot is {} state){
                Hint((state.Region.Crystal?"Crystal Basin":"Riverside")+"   ·   "+CompanyStatus(state)+
                    CareHint(state.Companion?.Wounds??0));
                body.Children.Add(ButtonFor("Continue playing",Resume,true));
                if(state.Creative && state.Self.Held!=Tile.BuilderHammer)
                    body.Children.Add(ButtonFor("Equip Builder Hammer",()=>{Resume();Queue(new(PlayAction.Equip,Tile.BuilderHammer));}));
                body.Children.Add(ButtonFor("Inventory",OpenPack));
                body.Children.Add(VillageButton("All villages",()=>OpenDirectory()));
                if(state.Region.Crystal){
                    bool below=state.Self.Y<0;
                    body.Children.Add(ButtonFor(below?"Basin surface":"Crystal Groves",
                        ()=>Queue(new(below?PlayAction.VisitSurface:PlayAction.VisitGroves))));
                    body.Children.Add(ButtonFor("Ocean well",()=>Queue(new(PlayAction.VisitWell))));
                }
                if(server!=null){
                    if(state.Other==null)CompanyButtons(body,state.Companion);
                    body.Children.Add(SectionBand("INVITE A GUEST",server.LanInvitation==null?"LAN off":"LAN on"));
                    if(state.Other==null){
                        body.Children.Add(ButtonFor("Open guest window",OpenGuest));
                        body.Children.Add(ButtonFor("Copy local invitation",()=>CopyInvite(Invitation)));
                    }
                    if(server.LanInvitation is {} lan){
                        if(state.Other==null)body.Children.Add(ButtonFor("Copy LAN invitation",()=>CopyInvite(lan)));
                        body.Children.Add(ButtonFor("Stop LAN play",StopLan));
                    }else if(state.Other==null)body.Children.Add(ButtonFor("Host on LAN",LanChoices));
                    Hint("One guest controls Neon. Both packs and positions save in your world. Local invitations work on this Windows account.");
                    body.Children.Add(ButtonFor("Save world",()=>SaveShared(true)));
                }
                Hint("Hold left to mine. Right-click to place or open a chest. Walk over drops. Use "+controls["inventory"]+" for inventory.");
            }else if(!busy){
                body.Children.Add(ButtonFor("Reconnect",()=>_=Connect(),true));
                if(server==null)body.Children.Add(ButtonFor("Use another invitation",ResetJoin));
            }
            if(status.Parent is Panel parent)parent.Children.Remove(status);
            status.Text=message??"";status.Visibility=string.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
            body.Children.Add(status);
            body.Children.Add(ButtonFor(server==null?"Leave game":"End shared game",Close));
            shade.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Plate(body,12),Margin=new Thickness(16)};
        }
        void Message(string line){
            status.Visibility=Visibility.Visible;status.Text=line;
        }
        void CopyInvite(RiversideInvite invitation){
            try{Clipboard.SetText(invitation.Code);Message("Invitation copied. Share it privately with one trusted guest.");}
            catch(System.Runtime.InteropServices.COMException){Message("Clipboard busy. Try again.");}
        }
        void OpenGuest(){
            if(Guest!=null){Guest.Activate();return;}
            var guest=new SharedWindow(null,capture,controls,folder){client=new(server!.Invite(1))};
            guest.Closed+=(_,_)=>Guest=null;
            Guest=guest;
            if(IsVisible)guest.Show();
            guest.Start();
        }
        void Join(){
            if(busy || client!=null)return;
            try{client=new(RiversideInvite.Parse(ticket.Password.Trim()));}
            catch(FormatException){Message("Paste the complete invitation from the host.");return;}
            ticket.Clear();_=Connect();
        }
        async void ResetJoin(){
            if(busy || ending)return;
            if(client!=null)await client.DisposeAsync();
            client=null;ClearView();Menu();ticket.Focus();
        }
        async Task Connect(){
            if(client==null || busy || ending)return;
            busy=true;Menu("Connecting…");
            try{
                var reply=await client.Connect(lifetime.Token);
                if(ending)return;
                yaw=reply.View.Self.Yaw;pitch=reply.View.Self.Pitch;
                if(mirror!=null)ClearView();
                Draw(reply.View);
                Menu();
                if(IsVisible)pulse.Start();
            }catch(Exception e) when(ConnectionError(e)){
                if(!ending){busy=false;Menu("Couldn’t join. Check the invitation and whether the seat is free.");}
            }finally{busy=false;}
        }
        static bool ConnectionError(Exception e)=>e is IOException or InvalidDataException or OperationCanceledException
            or UnauthorizedAccessException or System.Text.Json.JsonException or System.Net.Sockets.SocketException
            or System.Security.Authentication.AuthenticationException or System.Security.Cryptography.CryptographicException;
        string SaveConversation()=>server==null?"The host saves this world.":folder==null?
            "Saving is unavailable in this session.":SaveShared(false)?"World saved":"Couldn’t save the world.";
        // The host's timer: a few region files a reply, the world file last; Save world still writes it whole.
        bool spreadingSave;
        void SaveTimedShared(){
            if(server==null || folder==null)return;
            try{
                if(!spreadingSave){spreadingSave=true;savedAt=Snapshot?.Tick??0;}
                if(server.SaveStep(folder,WorkshopWindow.SpreadBudget))spreadingSave=false;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                spreadingSave=false;Pause();Message("Couldn’t save. Check the folder and available space.");
            }
        }
        bool SaveShared(bool show){
            if(server==null || folder==null)return false;
            try{
                spreadingSave=false;server.Save(folder);savedAt=Snapshot?.Tick??0;
                if(show)Message("World saved");
                return true;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                savedAt=Snapshot?.Tick??0;Pause();Message("Couldn’t save. Check the folder and available space.");
                return false;
            }
        }
    }
}
