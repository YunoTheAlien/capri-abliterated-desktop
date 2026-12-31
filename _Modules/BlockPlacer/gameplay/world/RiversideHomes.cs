using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public enum HomeStage { Arrival,Request,Carried,Stored,Supplies,Building,Sheltering,Finished,Settled,Ready,Closed,Improving,AwaitingHall }
public sealed record ConstructionBill(int Design,int Style,int Level,int Wood,int Rock){
    public static ConstructionBill At(VillageLot site){
        var plan=site.Parcel;
        return new(plan.Design,plan.Style,plan.Level,Math.Max(0,plan.Plan.Timber-plan.PaidWood),
            Math.Max(0,site.StoneNeeded-plan.PaidStone));
    }
}
public sealed record HomeReport(HomeStage Stage,string Town,int Design,Cell At,int Level=1,
    int Wood=0,int Rock=0,PackCount? Timber=null,PackCount? Stone=null,ConstructionBill? Bill=null);

public sealed partial class Valley
{
    // Plans and fitted inventory remain on the host. A visitor carries their
    // resident record into the letterbox. A worker only lends it their address.
    public HomeReport? DescribeHome(VillageLot? post,Tenant person,ExplorerState[] players,int seat,Settlement? arrival=null){
        if(arrival!=null && ReferenceEquals(person,arrival.Arrival) && arrival.ManagedBy(seat))
            return new(HomeStage.Arrival,arrival.Name,GuestHome(arrival,person),arrival.Centre);
        if(HomeOf(post,person) is not {} home){
            if(HomeRequest(post,person,seat) is not {} town)return null;
            var stage=players[seat].CarriesHome(person)?HomeStage.Carried:
                HomePacked(person,players)?HomeStage.Stored:HomeStage.Request;
            return new(stage,town.Name,GuestHome(town,person),town.Centre);
        }
        var parcel=home.Parcel;
        var bill=home.Phase==BuildPhase.Supplies?ConstructionBill.At(home):null;
        var (wood,rock)=bill!=null?(bill.Wood,bill.Rock):HomeNeeds(home);
        var step=bill!=null?home.Receive?HomeStage.Supplies:HomeStage.Closed:
            home.Phase!=BuildPhase.Open?HomeStage.Building:
            Sheltering(home)?HomeStage.Sheltering:
            parcel.Level==3?HomeStage.Finished:
            !parcel.HomeImprovements?HomeStage.Settled:
            !HallReady(home)?HomeStage.AwaitingHall:
            wood+rock==0?HomeStage.Ready:
            !home.Receive?HomeStage.Closed:HomeStage.Improving;
        PackCount? Offer(bool timber){
            if(step==HomeStage.Supplies)return SiteOffer(home,post,person,players[seat],bill!,timber);
            if(step!=HomeStage.Improving)return null;
            var (kind,n)=HomeOffer(home,players[seat],timber);
            return n>0?new(kind,n):null;
        }
        return new(step,VillageOf(home).Name,parcel.Design,home.Front,parcel.Level,wood,rock,Offer(true),Offer(false),bill);
    }
}

public sealed record SiteChoice(Cell Front,Guid? Owner,int Design,int Style,int Level);
public sealed record SiteView(SiteChoice Plan,BuildPhase? Phase,string? Resident,bool MovingIn,
    int PaidWood,int PaidStone,int Fixtures,int StoneNeeded,int Completed,int Grading,Guid? Village,MarketBoard? Market=null,
    bool Connectable=false,bool TierPlan=false,bool AccessPlan=false,string? VillageName=null,
    string? Products=null,int Tenants=0,bool Disconnectable=false,bool FinishPlan=false,bool Editable=false,bool Editing=false,bool WindPlan=false);

public sealed partial class StockRoom
{
    SiteView? Site(ExplorerState player,Contact? contact){
        if(contact is not {} hit)return null;
        var land=world.Land;
        SiteView Describe(Cell front,Parcel parcel,VillageLot? site){
            var tenant=parcel.MoveIn?parcel.Previous[0]:
                parcel.HomeOwner is {} owner?land.ResidentsAndFormer().FirstOrDefault(t=>t.Identity==owner):null;
            return new(new(front,parcel.MoveIn?tenant!.Identity:parcel.HomeOwner,parcel.Design,parcel.Style,parcel.Level),
                site?.Phase,tenant?.Name,parcel.MoveIn,parcel.PaidWood,parcel.PaidStone,parcel.Contents.Count,
                site?.StoneNeeded??parcel.Plan.StoneCost,site?.Completed??0,site?.Grade.Count??0,site?.VillageId,
                site?.Phase==BuildPhase.Open && parcel.Design==Valley.MarketDesign && hit.Target==site.Sign?
                    land.MarketBoardFor(site,player==world.Players[0]?0:1):null,
                site!=null && land.CanConnect(site,player==world.Players[0]?0:1),parcel.TierPlan,parcel.AccessPlan,
                site==null?null:land.VillageOf(site).Detached?"Unlinked":land.VillageOf(site).Name,
                site?.Phase==BuildPhase.Open?land.Production(site,Items.Label):null,site?.Staff.Count??0,
                site!=null && land.CanDisconnect(site,player==world.Players[0]?0:1),parcel.FinishPlan,
                site!=null && land.CanEditBuilding(site,player==world.Players[0]?0:1),site?.Editing==true,parcel.WindPlan);
        }
        if(hit.Kind is Letterbox or VillageSign && land.Lot(hit.Target) is {} lot &&
            (hit.Target==lot.Mail || hit.Target==lot.Sign))return Describe(lot.Front,lot.Parcel,lot);
        if(player.Held()!=Letterbox || hit.Before.Y!=hit.Target.Y+1 || player.Fitted(Letterbox)?.Building is not {} plan)return null;
        return Describe(hit.Before,plan,null);
    }

    PlayResult Build(ExplorerState player,PlayCommand command){
        var land=world.Land;
        var site=Site(player,player.Trace(land));
        static PlayResult Fail(string message)=>new(PlayStatus.Blocked,Message:message);
        if(site==null || command.Site is not {} choice || choice.Front!=site.Plan.Front || choice.Owner!=site.Plan.Owner)
            return Fail("Look at the same site and try again.");
        if(command.Action is PlayAction.EditBuilding or PlayAction.SaveBuilding){
            if(!site.Editable || choice!=site.Plan || land.Lot(choice.Front) is not {} target ||
                !land.EditBuilding(target,player==world.Players[0]?0:1,command.Action==PlayAction.EditBuilding))
                return Fail("Building changed. Check the sign.");
            return new(PlayStatus.Applied,Message:target.Editing?"Repairs paused":"Edits saved");
        }
        if(command.Action==PlayAction.Deploy){
            if(site.Phase!=null)return Fail("Point at level ground.");
            string? issue=player.Deploy(land,choice.Front,world.Players,choice.Design,choice.Style,choice.Level,true);
            if(issue!=null)return Fail(issue);
            var mail=choice.Front+VillagePlan.Mail;
            return new(PlayStatus.Applied,Message:$"Letterbox at {mail.X}, {mail.Y}, {mail.Z}   ·   Right-click for building supplies");
        }
        if(site.Phase!=BuildPhase.Supplies || choice!=site.Plan || land.Lot(choice.Front) is not {} lot)
            return Fail("This site no longer needs those supplies.");
        var start=(lot.Parcel.PaidWood,lot.Parcel.PaidStone);
        if(land.Deposit(lot,player))return new(PlayStatus.Applied,Message:"All supplies delivered. Construction has started.");
        return start==(lot.Parcel.PaidWood,lot.Parcel.PaidStone)?Fail("Bring logs or stone for the remaining work."):
            new(PlayStatus.Applied,Message:"Supplies delivered.");
    }
}
