using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using static BlockPlacer.Gameplay.MessageFrames;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum PlayAction { Observe,Input,Stop,Equip,Place,Collect,Eat,Inspect,Take,TakeStack,Store,StoreStack,Select,Converse,Deploy,Deposit,Roster,Company,Wheel,Conveyor,Rail,
    VisitWell,VisitGroves,VisitSurface,BuildGuide,Market,EditBuilding,SaveBuilding }
public enum PlayStatus { Ready,Applied,Blocked,Invalid,WrongRoom,OutOfOrder }
public sealed record PlayCommand(PlayAction Action,Tile Item=Air,Cell At=default,
    int Right=0,int Forward=0,float Yaw=0,float Pitch=0,bool Jump=false,bool Run=false,bool Sneak=false,bool Mine=false,
    int PackPage=0,int Slot=0,TownChoice? Choice=null,SiteChoice? Site=null,RosterQuery? Roster=null,CompanyOrder? Order=null,
    WheelControl? Wheel=null,BeltOrder? Belt=null,long RailToken=0,RailPlan? Plan=null,GuideOrder? Guide=null,MarketOrder? Market=null,
    PrimaryButton Primary=PrimaryButton.Up);
public sealed record PlayRequest(Guid Room,long Number,PlayCommand Command);
public sealed record PlayResult(PlayStatus Status,StockReply? Stock=null,TownVisit? Visit=null,string? Message=null,RosterPage? Roster=null,PrintShelf? Shelf=null);
public sealed record ExplorerPose(float X,float Y,float Z,float Yaw,float Pitch,Tile Held,HandDetail? Fitting=null);
public sealed record PackCount(Tile Item,int Count);
public sealed record CarriedTool(Tile Item,Tile Head,SwordHilt Hilt);
public sealed record PileHop(float X,float Y,float Z,int Age);
public sealed record NearbyPile(int X,int Y,int Z,Tile Item,int Count,PileHop? Hop=null);
public sealed record NearbyAnimal(long Id,Species Kind,float X,float Y,float Z,float Heading,bool Young,
    bool Mutated,CoatPalette Palette,CoatPalette? SecondPalette,Behaviour Mode,bool Swimming,bool Walking,
    float Stride,float FallSpeed,float Burrow,int Health=1,int Owner=-1);
public sealed record PlayRegion(int Seed,bool Crystal,bool Flat,bool Relief,bool VariedForest,bool ForestEdges,bool Wetlands,bool JungleGrowth,bool RegionalTerrain=false,bool VolcanicBiome=false,bool ErodedCliffs=false,bool MountainWindows=false,bool CoastalSpires=false,bool WaterfallValleys=false,bool StackedSpans=false,bool WeatheredRanges=false,bool CliffWeathering=false,bool RegionalSites=false,bool SurfaceLandmarks=false,bool SiteSupplies=false){
    public static PlayRegion From(Valley land)=>new(land.Seed,land.CrystalZone,land.Flat,land.Relief,
        land.VariedForest,land.ForestEdges,land.Wetlands,land.JungleGrowth,land.RegionalTerrain,
        land.VolcanicBiome,land.ErodedCliffs,land.MountainWindows,land.CoastalSpires,land.WaterfallValleys,land.StackedSpans,land.WeatheredRanges,land.CliffWeathering,land.RegionalSites,land.SurfaceLandmarks,land.SiteSupplies);
}
public sealed record PlayView(long Tick,ExplorerPose Self,ExplorerPose? Other,double Food,int Health,int Breath,
    Tile[] Bar,PackCount[] Pack,int Pages,NearbyPile[] Piles,NearbyAnimal[] Animals,Cell? Target,int WorkMs,Cell Origin,byte[] Blocks,
    PlayRegion Region,PackCount[]? Storage,int Selected,int Sun,int MaxHealth,int[] BarCounts,
    ResidentPose[] Residents,Guid? Speaker,byte[] Edits,SiteView? Site,CompanionView? Companion=null,OutingCue? Outing=null,
    MillFrame? Mills=null,WheelFocus? Wheel=null,byte[]? Belts=null,BeltPack? Conveyor=null,CarriedTool[]? Tools=null,
    byte[]? Tracks=null,RailFocus? Rail=null,GuideFrame? Guide=null,string? BuildNote=null,
    CaptureCursor? Capture=null,bool Creative=false,MarketLights[]? Markets=null,
    WildlifeImpact? Impact=null,WildlifeImpact? OtherImpact=null,bool Digging=false,byte[]? WetBeds=null,Cell? ShopShelf=null,bool AirAim=false){
    // 13 cubed covers the normal six-block reach. Send actual edits, including air.
    public const int Width=13;
    internal const int MoistureBytes=(Width*Width*Width+7)/8;
    public Tile? At(Cell cell){
        int x=cell.X-Origin.X,y=cell.Y-Origin.Y,z=cell.Z-Origin.Z;
        if((uint)x>=Width || (uint)y>=Width || (uint)z>=Width)return null;
        return (Tile)BinaryPrimitives.ReadUInt16LittleEndian(Blocks.AsSpan(2*((y*Width+z)*Width+x)));
    }
}
public sealed record PlayReply(Guid Room,long Number,long Next,PlayResult Result,PlayView View);

public sealed partial class StockRoom
{
    sealed class Controls{
        public readonly RiversideEdits Edits=new();
        public readonly RiversideRails Rails=new();
        public readonly RiversideRailKit Kit=new();
        public readonly Building Build=new();
        public (Guid Town,Tenant Person)? Applicant;
        public Demonstration? Demo;
        public PlayCommand? Held;
        public long HeldNumber;
        public PlayerEffects? Effects;
        public object? Connection;
        public int Remaining,Worked;
        public Contact? Mining;
        public bool Digging,QuickSweep;
        public Tile? Melee;
        public WildlifeImpact? Impact;
        public void Release(){
            Held=null;HeldNumber=0;Remaining=0;Mining=null;Worked=0;Digging=false;QuickSweep=false;Melee=null;
        }
    }
    int animalMs,gardenMs;
    long clock;
    const int PackSize=24;
    readonly int[] maxHealth=[Math.Max(1,explorerHealth),Math.Max(1,neonHealth)];

    // Trusted host time only. Commands can replace an input but cannot buy extra ticks.
    internal void Advance(int elapsed){
        lock(gate){
            if(seats.All(s=>s.Input==null))return;
            var land=world.Land;
            var players=world.Players;
            int first=seats[0].Input!=null?0:1;
            var other=seats[1-first].Input==null?null:players[1-first];
            for(int left=Math.Clamp(elapsed,0,250);left>0;left-=50){
                int ms=Math.Min(50,left);
                clock+=ms;
                for(int seat=0;seat<2;seat++)
                    if(seats[seat].Input is {} input)Step(seat,players[seat],input,ms,maxHealth[seat]);
                if(CompanionActive && !AdvanceBuilding(ms) && !AdvanceGarden(ms))players[1].FollowExplorer(land,players[0],ms*.001f);
                land.AdvanceForges(ms);
                land.UpdateVillage(ms,players[first],players,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),other);
                animalMs+=ms;gardenMs+=ms;
                if(animalMs>=100){
                    land.Animals.Advance(land,players[first],first,other);
                    animalMs-=100;
                }
                if(gardenMs>=1000){
                    land.Grow(1,players[first].Eye(),players,other?.Eye());gardenMs-=1000;
                    land.TrimAround(Cell.At(players[first].Feet).Region,
                        other!=null || CompanionActive?Cell.At(players[1-first].Feet).Region:null,3,3);
                }
            }
        }
    }
    void Step(int seat,ExplorerState player,Controls input,int ms,int maximum){
        var land=world.Land;
        var held=input.Held;
        using var recording=player.During(input.Effects,input.HeldNumber);
        player.Seconds+=ms*.001;
        player.Walk(land,ms*.001f,held==null?default:new Vector2(held.Right,held.Forward),
            held?.Jump==true,held?.Run==true,held?.Sneak==true,collectDrops:true);
        if(player.AdvanceSurvival(land,ms,maximum,input.Digging).Rescued){
            if(seat==0)StopGarden();
            land.EndTalk(seat);input.Release();return;
        }
        if(input.Melee is {} weapon)ContinueMelee(player,input,weapon);
        if(input.Digging && player.Trace(land) is {} hit && (!input.QuickSweep || player.QuickBreak(land,hit))){
            input.QuickSweep|=player.QuickBreak(land,hit);
            int duration=input.QuickSweep?150:player.Milliseconds(land.Original(hit.Target));
            if(hit!=input.Mining)input.Worked=(int)(duration*player.Progress(land,hit));
            input.Worked+=ms;
            if(duration<=0 || input.Worked>=duration){
                if(duration>0)player.Harvest(land,hit);
                input.Mining=null;input.Worked=0;
            }else input.Mining=player.Wear(land,hit,input.Worked/(double)duration);
        }else{input.Mining=null;input.Worked=0;}
        if((input.Remaining-=ms)<=0)input.Release();
    }

    static readonly Tile[] modularTools=Enum.GetValues<Tile>().Where(ToolStats.Modular).ToArray();
    internal static int ToolLookLimit=>modularTools.Length;
    static CarriedTool[]? ToolLooks(ExplorerState player){
        if(player.Creative)return null;
        List<CarriedTool>? tools=null;
        foreach(var item in modularTools)
            if(player.Bag.ContainsKey(item) && player.Fitted(item)?.Tool is {} stats)
                (tools??=[]).Add(new(item,stats.Head,stats.Hilt));
        return tools?.ToArray();
    }
    PlayView View(int seat,int page,bool greeting=false){
        var land=world.Land;var player=world.Players[seat];
        var here=Cell.At(player.Feet);
        const int size=PlayView.Width;
        var origin=here+new Cell(-6,-5,-6);
        byte[] blocks=new byte[size*size*size*2];
        byte[]? wetBeds=null;
        int offset=0;
        for(int y=0;y<size;y++)for(int z=0;z<size;z++)for(int x=0;x<size;x++){
            var at=origin+new Cell(x,y,z);
            var kind=Valley.Inside(at)?land.Block(at):Floor;
            if(kind is Farmland or UnderworldFarmland && land.WetPlot(at)){
                wetBeds??=new byte[PlayView.MoistureBytes];
                int index=offset/2;
                wetBeds[index/8]|=(byte)(1<<(index%8));
            }
            if((kind==BuildSite || Valley.Wheel(kind)) && land.Hub(at)!=at)kind=Air;
            BinaryPrimitives.WriteUInt16LittleEndian(blocks.AsSpan(offset),(ushort)ModArt.Shared(kind));
            offset+=2;
        }
        int pages=Math.Max(1,(player.Bag.Count+PackSize-1)/PackSize);
        var pack=player.Bag.OrderBy(k=>k.Key).Skip(Math.Clamp(page,0,pages-1)*PackSize).Take(PackSize)
            .Select(k=>new PackCount(k.Key,k.Value)).ToArray();
        long dropTime=Environment.TickCount64;
        var drops=land.NearbyDrops(here,6).Take(16).Select(d=>new NearbyPile(d.At.X,d.At.Y,d.At.Z,d.Part.Item,d.Count,
            d.Launch is {} p && dropTime-d.Started is >=0 and <GroundDrop.HopMs and var age
                ?new PileHop(p.X,p.Y,p.Z,(int)age):null)).ToArray();
        // Keep the animal under the crosshair in the bounded display list,
        // even when a herd crowds closer to the player behind the camera.
        var aimed=land.Animals.Nearby.Count<=12?null:
            land.Animals.Aim(land,player.Eye(),player.Direction(),Wildlife.WeaponReach(player.Held())).Target;
        var animals=land.Animals.Nearby.Where(a=>a.Out && Vector3.DistanceSquared(a.Feet,player.Feet)<24*24)
            .OrderBy(a=>a==aimed?-1:Vector3.DistanceSquared(a.Feet,player.Feet)).Take(12)
            .Select(a=>new NearbyAnimal(a.Id,a.Kind,a.Feet.X,a.Feet.Y,a.Feet.Z,a.Heading,a.Young,
                a.Mutated,a.Palette,a.SecondPalette,a.Mode,a.Swimming,a.Walking,a.Stride,a.FallSpeed,a.Burrow,a.Health,a.Owner)).ToArray();
        var contact=player.Trace(land,out var reach);
        var target=contact?.Target;
        var nearby=neighbourhood.Scan(player);
        land.CheckTalk(seat,player,nearby);
        var mills=greeting?null:land.MillSample(here);
        var conveyor=BeltStorage(player);
        var belts=greeting?null:land.NearbyBelts(here,conveyor?.Start);
        var input=seats[seat].Input!;
        var rail=input.Kit.Focus(land,player,contact,reach);
        var tracks=greeting?null:input.Rails.Sample(land,player.Feet,input.Kit.FocusedLine);
        int motion=(mills?.Poses.Length??0)+(belts?.Length??0)+(tracks?.Length??0);
        var guide=input.Build.Frame(world.Players,seat,RiversideEdits.Limit-motion);
        var note=input.Build.Note;input.Build.Note=null;
        if(seat==0 && gardenNote!=null){note=gardenNote;gardenNote=null;}
        var tool=gardenHelp!=null?WateringCan:guide?.Assigned!=null?BuilderHammer:Air;
        var contents=conveyor==null && target is {} cell && !player.Creative?land.PreviewStock(player.Eye(),cell):null;
        return new(clock,Pose(player),seats[1-seat].Input==null?null:Pose(world.Players[1-seat]),
            player.Food,player.Health(maxHealth[seat]),player.Survival.Breath,player.Bar().ToArray(),pack,pages,drops,animals,
            target,seats[seat].Input!.Worked,origin,blocks,
            PlayRegion.From(land),
            contents,player.Selected,(int)Math.Round((land.Storm?16:20)*land.Animals.Sunlight),maxHealth[seat],
            player.Bar().Select(item=>player.Creative?0:player.Bag.GetValueOrDefault(item)).ToArray(),
            nearby.Select(PoseOf).ToArray(),Speaker(nearby,seat,reach)?.Person.Identity,
            greeting || guide?.Blocks.Length>0?[]:input.Edits.Read(land,here,motion),Site(player,contact),
            seat==0 && CompanionActive?new(tool==Air?Pose(world.Players[1]):
                Pose(world.Players[1]) with{Held=tool,Fitting=null},world.Players[1].WaitHere,
                player.FacingCompanion(world.Players[1],reach),world.Players[1].Survival.Wounds,
                gardenHelp?.Progress,player.Held()==WateringCan?player.CanWater:0):null,land.OutingFor(player,seat),
            mills,conveyor==null?FocusWheel(player,contact):null,belts,conveyor,ToolLooks(player),tracks,rail,guide,note,
            input.Build.Capture,player.Creative,land.MarketScenes(player.Feet),RecentHit(seat),RecentHit(1-seat),input.Digging,wetBeds,
            land.DisplayShelf(player.Feet),target==null && player.AirTarget(land)!=null);
    }
    PlayResult ApplyPlay(int seat,PlayRequest request){
        var cmd=request.Command;
        if(!Enum.IsDefined(cmd.Action) || !Items.Known(cmd.Item) || !Enum.IsDefined(cmd.Primary) ||
            cmd.Primary!=PrimaryButton.Up && (cmd.Mine || cmd.Action!=PlayAction.Input) ||
            cmd.Right is <-1 or >1 || cmd.Forward is <-1 or >1 ||
            !float.IsFinite(cmd.Yaw+cmd.Pitch) || Math.Abs(cmd.Pitch)>1.57 || Math.Abs(cmd.Yaw)>MathF.Tau ||
            cmd.PackPage is <0 or >4096)return new(PlayStatus.Invalid);
        var land=world.Land;var p=world.Players[seat];var input=seats[seat].Input!;
        static PlayResult Applied(bool ok)=>new(ok?PlayStatus.Applied:PlayStatus.Blocked);
        if(cmd.Action is not (PlayAction.Converse or PlayAction.Observe))land.EndTalk(seat);
        if(cmd.Action is not (PlayAction.Input or PlayAction.Observe or PlayAction.BuildGuide))
            input.Build.Close(world.Players[1]);
        switch(cmd.Action){
            case PlayAction.BuildGuide:input.Release();return BuildGuide(seat,input,cmd.Guide);
            case PlayAction.VisitWell:
            case PlayAction.VisitGroves:
            case PlayAction.VisitSurface:
                input.Release();
                if(!land.CrystalZone || cmd.At!=default ||
                   cmd.Action==PlayAction.VisitSurface && p.Feet.Y>=0 ||
                   cmd.Action==PlayAction.VisitGroves && p.Feet.Y<0)return Applied(false);
                var partner=world.Players[1-seat];
                if(!(cmd.Action==PlayAction.VisitWell?p.VisitWell(land,partner):p.VisitGroves(land,partner)))return Applied(false);
                input.Kit.Cancel();p.CancelBelt();
                return Applied(true);
            case PlayAction.Company:input.Release();return Company(seat,cmd.Order,cmd.At);
            case PlayAction.Wheel:input.Release();return TurnWheel(p,cmd);
            case PlayAction.Conveyor:input.Release();return Conveyor(p,cmd);
            case PlayAction.Rail:input.Release();return input.Kit.Click(land,p,cmd);
            case PlayAction.Converse:return Converse(seat,input,cmd.Choice);
            case PlayAction.Roster:input.Release();return Roster(seat,cmd.Roster);
            case PlayAction.Market:input.Release();return Market(seat,cmd);
            case PlayAction.Deploy:
            case PlayAction.EditBuilding:
            case PlayAction.SaveBuilding:
            case PlayAction.Deposit:
                input.Release();return Build(p,cmd);
            case PlayAction.Observe:return new(PlayStatus.Ready);
            case PlayAction.Stop:input.Release();return Applied(true);
            case PlayAction.Input:
                p.Yaw=cmd.Yaw;p.Pitch=cmd.Pitch;
                input.Held=cmd;input.HeldNumber=request.Number;input.Remaining=400;
                if(cmd.Mine && input.Digging)return Applied(true);
                return Primary(p,input,cmd);
            case PlayAction.Select:
                if(cmd.Slot is <0 or >ExplorerState.BindingCount)return new(PlayStatus.Invalid);
                input.Release();p.Selected=cmd.Slot;return Applied(true);
            case PlayAction.Equip:
                if(cmd.Item==Floor || cmd.Item!=Air && !p.Bag.ContainsKey(cmd.Item) &&
                    !(p.Creative && cmd.Item==BuilderHammer))return Applied(false);
                input.Release();
                if(cmd.Item==Air)p.Selected=ExplorerState.BindingCount;
                else p.Equip(cmd.Item);
                return Applied(p.Held()==cmd.Item);
            case PlayAction.Place:
                input.Release();
                if(p.Held() is Letterbox or DriveBelt or FreightRail or CoveredRun || land.AimBelt(p)!=null)return Applied(false);
                if(p.Trace(land) is {} h && Valley.Wheel(h.Kind) && !p.ExtendShaft(land,h))return Applied(false);
                p.HandToGround=true;
                try{return Applied(p.Place(land,false,world.Players[1-seat])==null);}
                finally{p.HandToGround=false;}
            // Keep the old wire value reserved. Only host-simulated footsteps collect piles.
            case PlayAction.Collect:return new(PlayStatus.Blocked);
            case PlayAction.Eat:return Applied(p.Eat());
            default:
                var action=cmd.Action switch{
                    PlayAction.Take=>StockAction.Take,PlayAction.TakeStack=>StockAction.TakeStack,
                    PlayAction.Store=>StockAction.Store,PlayAction.StoreStack=>StockAction.StoreStack,
                    _=>StockAction.Inspect
                };
                var stock=Move(p,new(id,request.Number,action,cmd.At,cmd.Item));
                if(stock.Result==StockResult.Moved)input.Release();
                return new(stock.Result switch{
                    StockResult.Invalid=>PlayStatus.Invalid,StockResult.Blocked=>PlayStatus.Blocked,
                    _=>PlayStatus.Applied
                },stock);
        }
    }
    PlayReply Respond(int seat,PlayRequest request){
        var cursor=seats[seat];
        PlayResult result;
        if(request.Room!=id)result=new(PlayStatus.WrongRoom);
        else if(request==cursor.LastPlay)result=cursor.Outcome!;
        else if(request.Number!=cursor.Next)result=new(PlayStatus.OutOfOrder);
        else{
            using var recording=world.Players[seat].During(cursor.Input?.Effects,request.Number);
            result=ApplyPlay(seat,request);
            if(seat==0 && gardenHelp!=null && world.Players[0].Held()!=WateringCan)StopGarden();
            cursor.Last=null;cursor.Result=null;
            cursor.LastPlay=request;cursor.Outcome=result;cursor.Next++;
        }
        return new(id,request.Number,cursor.Next,result,View(seat,request.Command.PackPage));
    }

    // Serve only on a host-authenticated stream. The seat never comes from the command.
    public Task ServePlay(Stream stream,int seat,CancellationToken cancel)=>ServePlay(stream,seat,cancel,null);
    internal async Task ServePlay(Stream stream,int seat,CancellationToken cancel,object? connection){
        if((uint)seat>=seats.Length)throw new ArgumentOutOfRangeException(nameof(seat));
        var cursor=seats[seat];
        lock(gate){
            if(cursor.Active)throw new InvalidOperationException("Seat in use");
            cursor.Active=true;cursor.Input=new(){Connection=connection};
            if(seat==1){StopGarden();seats[0].Input?.Build.Cancel(world.Players[1]);}
            // A guest takes the existing explorer. Keep their place if the
            // connection drops until the host explicitly resumes following.
            if(seat==1 && world.Players[1].Joined){
                world.Players[1].WaitHere=true;
                world.Players[1].ResetPath();
            }
            world.Land.Changed+=cursor.Input.Edits.Changed;
        }
        try{
            PlayReply reply;
            lock(gate)reply=new(id,0,cursor.Next,new(PlayStatus.Ready),View(seat,0,true));
            while(!cancel.IsCancellationRequested){
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
                deadline.CancelAfter(TimeSpan.FromSeconds(15));
                await Write(stream,reply,deadline.Token);
                var request=await Receive<PlayRequest>(stream,deadline.Token,strict);
                if(request.Command==null)throw new InvalidDataException("Missing action");
                lock(gate)reply=Respond(seat,request);
            }
        }catch(JsonException e){throw new InvalidDataException("Invalid Riverside command",e);}
        catch(EndOfStreamException){}
        finally{lock(gate){
            cursor.Input!.Effects?.Dispose();
            world.Land.Changed-=cursor.Input.Edits.Changed;
            world.Land.EndTalk(seat);
            world.Land.LeaveCompany(seat);
            cursor.Input.Build.Close(world.Players[1]);
            if(seat==0)StopGarden();
            cursor.Input=null;cursor.Active=false;
        }}
    }
}
