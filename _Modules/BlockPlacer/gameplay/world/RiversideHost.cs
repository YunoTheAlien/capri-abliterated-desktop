using System.IO.Pipes;
using System.Text.Json;
using static BlockPlacer.Gameplay.MessageFrames;
namespace BlockPlacer.Gameplay;

// Invitations are ephemeral. Never serialize them into the expedition.
public sealed class RiversideInvite
{
    // In-process identity only. Replace before the named pipe accepts its next
    // client. A rejoined player may have exactly the same room and cursor.
    internal volatile object Connection=new();
    internal Guid Pipe {get;}
    internal Guid Ticket {get;}
    internal string Address=>"BlockPlacer.Riverside."+Pipe.ToString("N");
    internal RiversideInvite(Guid pipe,Guid ticket){Pipe=pipe;Ticket=ticket;}
    internal LanTicket? Network {get;}
    internal RiversideInvite(LanTicket network){Network=network;}
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsLan=>Network!=null;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Code=>Network?.Code??Pipe.ToString("N")+"."+Ticket.ToString("N");
    public static RiversideInvite Parse(string code){
        if(code.StartsWith(LanTicket.Prefix,StringComparison.Ordinal))return new(LanTicket.Parse(code));
        if(code.Length!=65 || code[32]!='.' || !Guid.TryParseExact(code[..32],"N",out var pipe) ||
            !Guid.TryParseExact(code[33..],"N",out var ticket))throw new FormatException("Invalid Riverside invitation");
        return new(pipe,ticket);
    }
}

public sealed partial class RiversideHost : IAsyncDisposable
{
    readonly StockRoom room;
    readonly CancellationTokenSource stop=new();
    readonly RiversideInvite[] invites=[new(Guid.NewGuid(),Guid.NewGuid()),new(Guid.NewGuid(),Guid.NewGuid())];
    public RiversideInvite Invite(int seat)=>invites[seat];
    public void Save(string folder)=>room.Save(folder);
    public bool SaveStep(string folder,long budget)=>room.SaveStep(folder,budget);
    public Task Completion {get;}
    public RiversideHost(Expedition world,int explorerHealth=10,int neonHealth=10){
        room=new StockRoom(world,explorerHealth,neonHealth);
        Completion=Task.WhenAll(Task.Run(()=>Listen(0)),Task.Run(()=>Listen(1)),Task.Run(Simulate));
    }
    async Task Simulate(){
        using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        var clock=System.Diagnostics.Stopwatch.StartNew();
        long last=0;
        try{
            while(await timer.WaitForNextTickAsync(stop.Token)){
                long now=clock.ElapsedMilliseconds;
                room.Advance((int)Math.Min(250,now-last));last=now;
            }
        }catch(OperationCanceledException) when(stop.IsCancellationRequested){}
        finally{stop.Cancel();}
    }
    async Task Listen(int seat){
        var invite=invites[seat];
        var cancel=stop.Token;
        try{
            using var pipe=new NamedPipeServerStream(invite.Address,PipeDirection.InOut,1,
                PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            while(!cancel.IsCancellationRequested){
                await pipe.WaitForConnectionAsync(cancel);
                try{
                    using(var hello=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
                        hello.CancelAfter(TimeSpan.FromSeconds(4));
                        if(await Receive<Guid>(pipe,hello.Token)!=invite.Ticket)continue;
                    }
                    if(seat==0)await room.ServePlay(pipe,seat,cancel,invite.Connection);
                    else await ServeGuest(pipe,cancel,invite.Connection);
                }catch(Exception e) when(e is IOException or InvalidDataException or JsonException or OperationCanceledException){
                    // A broken or malformed connection only releases its own seat.
                }finally{invite.Connection=new();pipe.Disconnect();}
            }
        }catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
        finally{stop.Cancel();}
    }
    public async ValueTask DisposeAsync(){
        await stop.CancelAsync();
        try{await Task.WhenAll(Completion,CloseLan());}
        finally{guestSeat.Dispose();stop.Dispose();}
    }
}

public sealed class RiversideClient(RiversideInvite invite) : IAsyncDisposable
{
    readonly SemaphoreSlim busy=new(1,1);
    Stream? pipe;
    Guid room;
    long next;
    PlayRequest? pending;
    bool closed;
    public PlayReply? Latest {get;private set;}
    public bool Connected=>pipe is NamedPipeClientStream local?local.IsConnected:pipe!=null;
    public bool IsLan=>invite.IsLan;
    public bool Unconfirmed=>pending!=null;

    // Local observers explicitly attach between requests on their own connection.
    object? connection;
    public PlayerEffects? WatchEffects(RiversideHost host)=>
        !closed && Connected && !IsLan && !Unconfirmed && Latest is {} latest && connection is {} token &&
        token==invite.Connection?host.Watch(invite,latest,token):null;

    // Keep at most one command in doubt. A lost reply can be recovered only
    // against the same room and the exact sequence reported by that host.
    public async Task<PlayReply> Connect(CancellationToken cancel=default){
        await busy.WaitAsync(cancel);
        try{
            ObjectDisposedException.ThrowIf(closed,this);
            Drop();
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            deadline.CancelAfter(TimeSpan.FromSeconds(6));
            var ct=deadline.Token;
            if(invite.Network is {} network)pipe=await network.Connect(ct);
            else{
                var local=new NamedPipeClientStream(".",invite.Address,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                pipe=local;
                await local.ConnectAsync(ct);
                connection=invite.Connection;
                await Write(pipe,invite.Ticket,ct);
            }
            var hello=await Read(0,ct);
            if(hello.Result.Status!=PlayStatus.Ready || hello.Room==Guid.Empty || hello.Next<1)
                throw new InvalidDataException("Invalid Riverside greeting");
            if(room!=Guid.Empty && hello.Room!=room)throw new InvalidDataException("The host has changed");
            room=hello.Room;next=hello.Next;
            if(pending==null)return Latest=hello;
            if(pending.Room!=room || next!=pending.Number && next!=pending.Number+1)
                throw new InvalidDataException("Seat advanced while disconnected");
            if(next==pending.Number && pending.Command.Action==PlayAction.Input){
                pending=null;
                return Latest=hello;
            }
            return await Exchange(pending,ct);
        }catch{Drop();throw;}
        finally{busy.Release();}
    }
    public async Task<PlayReply> Send(PlayCommand command,CancellationToken cancel=default){
        await busy.WaitAsync(cancel);
        try{
            ObjectDisposedException.ThrowIf(closed,this);
            if(pipe==null || pending!=null)throw new InvalidOperationException("Reconnect first");
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            deadline.CancelAfter(TimeSpan.FromSeconds(6));
            pending=new(room,next,command);
            return await Exchange(pending,deadline.Token);
        }catch{Drop();throw;}
        finally{busy.Release();}
    }
    async Task<PlayReply> Exchange(PlayRequest request,CancellationToken ct){
        await Write(pipe!,request,ct);
        var reply=await Read(request.Number,ct);
        if(reply.Room!=room || reply.Next!=request.Number+1 ||
            reply.Result.Status is PlayStatus.OutOfOrder or PlayStatus.WrongRoom)
            throw new InvalidDataException("Unexpected Riverside sequence");
        next=reply.Next;pending=null;
        return Latest=reply;
    }
    async Task<PlayReply> Read(long number,CancellationToken ct){
        var reply=await Receive<PlayReply>(pipe!,ct);
        const int size=PlayView.Width;
        static bool ValidPose(ExplorerPose? pose){
            if(pose==null || !float.IsFinite(pose.X+pose.Y+pose.Z+pose.Pitch+pose.Yaw) || !Items.Known(pose.Held))return false;
            if(pose.Fitting is not {} fitting)return true;
            if(pose.Held==Tile.ChestTrolley)return fitting.Head==Tile.Chest && fitting.Hilt==default && fitting.Finish==null;
            return fitting.Finish is {} finish?BoundaryParts.Supports(pose.Held) && fitting.Head==Tile.Air &&
                finish.Valid && finish.For(pose.Held)==finish:ToolStats.Modular(pose.Held) && ToolStats.Edge(fitting.Head).Life>0;
        }
        if(reply.Number!=number || reply.Result==null || reply.View?.Self==null ||
            !ValidPose(reply.View.Self) || reply.View.Other is {} other && !ValidPose(other) ||
            reply.View.Companion is {} companion && (reply.View.Other!=null || companion.Wounds is <0 or >=19 || !ValidPose(companion.Pose) ||
                companion.Water is <0 or >ExplorerState.CanCapacity || companion.Garden is {} garden &&
                    (companion.Waiting || companion.Pose.Held!=Tile.WateringCan || reply.View.Self.Held!=Tile.WateringCan ||
                        garden.Total is <1 or >9 || garden.Watered<0 || garden.Watered>=garden.Total ||
                        garden.PourMs is <0 or >=GardenHelp.PourTime || garden.Pouring!=(garden.PourMs>0) ||
                        garden.Target is {} bed && (!Valley.Inside(bed) || System.Numerics.Vector3.DistanceSquared(
                            bed.Centre,new(companion.Pose.X,companion.Pose.Y,companion.Pose.Z))>16))) ||
            reply.View.Outing is {} trip && (trip.Look is <0 or >=Tenant.LookLimit || !Enum.IsDefined(trip.Kind) ||
                trip.Company is {} evening && (!evening.Valid() || evening.Recall || trip.Stop==null ||
                    trip.Together>=EveningOffer.Duration) ||
                trip.Together is <0 or >ResidentWalk.SharedTime || trip.Stop is {} at && !Valley.Inside(at)) ||
            reply.View.Guide is {} guide && (reply.View.Self.Held!=Tile.BuilderHammer || !guide.Valid()) ||
            reply.View.Capture is {} cursor && (!reply.View.Creative || reply.View.Guide!=null ||
                reply.View.Self.Held!=Tile.BuilderHammer || cursor.Token<=0 || cursor.Height is <0 or >24 ||
                cursor.First is {} pin && !Valley.Inside(pin)) ||
            reply.Result.Shelf is {} shelf && !shelf.Valid() ||
            reply.Result.Roster is {} roster && !roster.Valid() ||
            reply.View.Mills is {} mills && !mills.Valid() ||
            reply.View.Impact is {} hit && !hit.Valid(reply.View.Tick) ||
            reply.View.OtherImpact is {} strike && !strike.Valid(reply.View.Tick) ||
            reply.View.Tracks is {Length:0 or >RiversideRails.Limit} ||
            reply.View.Rail is {} focus && (!focus.Valid() || Valley.FuelDistance(reply.View.Self.Held)==0 && reply.View.Self.Held is not (Tile.FreightRail or Tile.CoveredRun or Tile.BuilderHammer)) ||
            reply.View.Belts is {} belts && (belts.Length>Valley.BeltLimit || belts.Length%4!=0) ||
            reply.View.Conveyor is {} conveyor && !conveyor.Valid() ||
            reply.View.Tools is {} tools && (tools.Length>StockRoom.ToolLookLimit ||
                tools.Any(t=>t==null || !ToolStats.Modular(t.Item) || ToolStats.Edge(t.Head).Life==0)) ||
            reply.View.Wheel is {} wheel && (!wheel.Valid() || reply.View.Target==null) ||
            reply.View.Blocks?.Length!=2*size*size*size || reply.View.Bar?.Length!=ExplorerState.BindingCount ||
            reply.View.WetBeds is {Length:not PlayView.MoistureBytes} ||
            reply.View.Pack==null || reply.View.Piles==null || reply.View.Animals==null || reply.View.Region==null ||
            reply.View.Animals.Any(a=>a==null || a.Health<1 || a.Owner is <-1 or >1) ||
            reply.View.Selected is <0 or >9 || reply.View.BarCounts?.Length!=ExplorerState.BindingCount ||
            reply.View.MaxHealth<1 || reply.View.Edits==null || reply.View.Residents==null || reply.View.Residents.Length>16 ||
            reply.View.Site is {} site && (site.Plan==null || (uint)site.Plan.Design>=VillagePlan.Names.Length ||
                site.Plan.Style is <0 or >2 || site.Plan.Level<1 || site.Plan.Level>VillagePlan.MaxLevel(site.Plan.Design) || site.Phase is {} phase && !Enum.IsDefined(phase)) ||
            reply.Result.Visit is {} visit && (visit.Look is <0 or >=Tenant.Generated || visit.Hearts is <0 or >Tenant.TownHearts ||
                visit.Social is {} social && !social.Valid() ||
                visit.Evening is {} invite && (!invite.Valid() || invite.Day!=visit.Day) ||
                visit.Offer is {} activity && (!activity.Valid() || activity.Who!=visit.Id || activity.Day!=visit.Day) ||
                visit.Tea is {} pot && (!visit.Ready || visit.Plan?.Kind!=OutingKind.Tea ||
                    pot.Cups<1 || !pot.Valid(long.MaxValue/2)) ||
                visit.Received!=Tile.Air && (visit.Last!=TownReply.Date || visit.Received!=Tenant.Memento(visit.Look)) ||
                visit.Spoken is {} spoken && (spoken.Length is 0 or >256 || spoken.Any(char.IsControl)) ||
                visit.Break is {} pause && (visit.Work!=null || string.IsNullOrWhiteSpace(pause.Friend) ||
                    string.IsNullOrWhiteSpace(pause.Task) || !VillagePlan.Names.Contains(pause.Place)) ||
                visit.Work?.Stalls is {} stalls && (!stalls.Valid() || stalls.Day!=visit.Day) ||
                visit.Work?.Pets is {} pets && (visit.Job!=VillagePlan.Trainer || pets.Length>3 || pets.Any(a=>a==null || !a.Valid)) ||
                visit.Work?.Joinery is {} shelfNews && !shelfNews.Valid() ||
                visit.Work?.Special is {} special && (!special.Valid(visit.Look) || special.Who!=visit.Id ||
                    special.Job!=visit.Job || special.Day!=visit.Day) ||
                visit.Work?.Tea is {} tea && (!tea.Valid() || tea.Who!=visit.Id || tea.Day!=visit.Day ||
                    !Valley.Bartender(visit.Look,visit.Job) || tea.Job!=visit.Job) ||
                visit.Work?.Counter is {} counter && (!counter.Valid() || counter.Who!=visit.Id || counter.Day!=visit.Day ||
                    counter.Look!=visit.Look || counter.Job!=visit.Job)) ||
            reply.Result.Visit?.Work?.Service is {} service && service.Recipe()==null ||
            reply.Result.Visit?.Lantern is {} talk && !talk.Valid() ||
            reply.View.Markets is {} markets && (markets.Length>8 || markets.Any(m=>m==null || !m.Valid())) ||
            reply.View.ShopShelf is {} fitting && !Valley.Inside(fitting) ||
            reply.Result.Visit?.Home is {} home && ((uint)home.Design>=VillagePlan.Names.Length ||
                home.Level is <1 or >3 || !Enum.IsDefined(home.Stage) || home.Wood<0 || home.Rock<0 ||
                home.Bill is {} bill && (home.Stage is not (HomeStage.Supplies or HomeStage.Closed) ||
                    bill.Style is <0 or >2 || bill.Design!=home.Design || bill.Level!=home.Level ||
                    bill.Wood!=home.Wood || bill.Rock!=home.Rock)) ||
            reply.View.Residents.Any(p=>p==null || p.Look is <0 or >=Tenant.LookLimit || p.Armour?.Length!=Tenant.SlotCount ||
                p.Motion is {} m && (!Enum.IsDefined(m.Parcel) || !Valley.ValidProduct(m.Product) ||
                    m.Trip is {} trip && !Enum.IsDefined(trip) ||
                    m.Drill is {} drill && drill is not (DrillOrder.Sword or DrillOrder.Magic) ||
                    m.Started is {} start && (start<0 || start>reply.View.Tick)) ||
                p.Armour.Any(i=>i is <-1 or >4) || !float.IsFinite(p.X+p.Y+p.Z) || !double.IsFinite(p.Angle)))
            throw new InvalidDataException("Bad Riverside snapshot");
        return reply;
    }
    void Drop(){connection=null;pipe?.Dispose();pipe=null;}
    public async ValueTask DisposeAsync(){
        await busy.WaitAsync();
        try{closed=true;Drop();}
        finally{busy.Release();}
    }
}
