namespace BlockPlacer.Gameplay;

public enum DeliverySetting { Pickup,Receive,Bread,Fishing,Shop }
public sealed record DeliveryQuery(Cell? Front=null,int Page=0,int Nearby=0);
public sealed record SupplyStop(Cell Front,string Address,bool Pickup,bool Receive,PackCount[] Needs);
public sealed record ParcelNote(string Name,string Stage,Tile Item,int Count,Cell From,Cell To);
public sealed record DeliveryPage(int Page,int Pages,Workplace[] Buildings,Cell? Front,int Nearby,int NearbyPages,
    SupplyStop[] Stops,bool Pickup,bool Receive,bool? Bread,string LastTrip,ParcelNote[] Couriers,string Field,
    bool? Fishing=null,string? BreakStatus=null,bool? ShopChest=null){
    public const int Size=5;
    internal bool Valid()=>Buildings is {Length:<=Size} && Buildings.All(p=>p!=null && p.Valid) &&
        (Front==null?Buildings.Length==0:Buildings.Any(p=>p.Front==Front)) &&
        Stops is {Length:<=Size} && Stops.All(s=>s!=null && s.Address!=null && s.Needs is {Length:<=16} &&
            s.Needs.All(n=>n!=null && Enum.IsDefined(n.Item) && n.Item!=Tile.Air && n.Count>0)) &&
        Couriers is {Length:<=2} && Couriers.All(c=>c!=null && c.Name!=null && c.Stage!=null && Enum.IsDefined(c.Item)) &&
        LastTrip!=null && Field!=null && Page>=0 && Page<Pages && Nearby>=0 && Nearby<NearbyPages;
    public bool Matches(DeliveryPage other){
        if(this!=(other with{Buildings=Buildings,Stops=Stops,Couriers=Couriers}) ||
            !Buildings.SequenceEqual(other.Buildings) || !Couriers.SequenceEqual(other.Couriers) ||
            Stops.Length!=other.Stops.Length)return false;
        for(int i=0;i<Stops.Length;i++){
            var stop=Stops[i];var seen=other.Stops[i];
            if(stop!=(seen with{Needs=stop.Needs}) || !stop.Needs.SequenceEqual(seen.Needs))return false;
        }
        return true;
    }
}

public sealed partial class StockRoom
{
    // Stock moves once, in Valley.Dispatch. This view only changes the policy for future trips.
    PlayResult Deliveries(Settlement town,VillageEntry summary,RosterQuery q,DeliveryQuery request,int seat){
        if(request.Page<0 || request.Nearby<0 || q.Action is not (RosterAction.Read or RosterAction.Delivery))
            return new(PlayStatus.Invalid);
        const int size=DeliveryPage.Size;
        static int Pages(int n)=>Math.Max(1,(n+size-1)/size);
        var land=world.Land;
        var posts=land.Members(town).Where(l=>l.Phase==BuildPhase.Open).ToArray();
        int pages=Pages(posts.Length),page=Math.Min(request.Page,pages-1);
        int index=Array.FindIndex(posts,l=>l.Front==request.Front);
        if(index>=0)page=index/size;
        var home=index>=0?posts[index]:posts.ElementAtOrDefault(page*size);
        bool applied=q.Action==RosterAction.Read;
        if(!applied && index>=0 && home!=null && land.Manages(home,seat) && q.Value is 0 or 1){
            bool previous=q.Value==1;
            switch((DeliverySetting)q.Slot){
                case DeliverySetting.Shop when home.ShopChest==previous:
                    applied=land.SetShopChest(home,seat,!previous);break;
                case DeliverySetting.Fishing when home.FishingBreaks==previous:
                    applied=land.SetFishingBreaks(home,seat,!previous);break;
                case DeliverySetting.Pickup when home.Pickup==previous:home.Pickup=!previous;applied=true;break;
                case DeliverySetting.Receive when home.Receive==previous:home.Receive=!previous;applied=true;break;
                case DeliverySetting.Bread when home.CanShareBread && home.ShareBread==previous:
                    home.ShareBread=!previous;applied=true;break;
            }
        }
        var stops=home==null?[]:land.Directory(home).ToArray();
        int stopPages=Pages(stops.Length),nearby=Math.Min(request.Nearby,stopPages-1);
        var visible=stops.Skip(nearby*size).Take(size).Select(l=>new SupplyStop(l.Front,land.Address(l),l.Pickup,l.Receive,
            land.Requests(l).Select(r=>new PackCount(r.Types[0],r.Need)).ToArray())).ToArray();
        var runs=new List<ParcelNote>();
        string field="";
        if(home!=null)foreach(var worker in home.Staff){
            if(land.DeliveryFor(home,worker) is {} trip)
                runs.Add(new(worker.Name,land.TenantTask(home,worker).Task,trip.Item,trip.Count,trip.From,trip.To));
            if(worker.Job==1 && field=="")field=land.FieldStatus(home,worker);
        }
        var routes=new DeliveryPage(page,pages,posts.Skip(page*size).Take(size).Select(Workplace.At).ToArray(),
            home?.Front,nearby,stopPages,visible,home?.Pickup??false,home?.Receive??false,
            home?.CanShareBread==true?home.ShareBread:null,home?.LastTrip??"",[..runs],field,
            home?.CanFish==true?home.FishingBreaks:null,home?.CanFish==true?land.FishingStatus(home):null,
            home?.HasShop==true?home.ShopChest:null);
        return new(applied?PlayStatus.Applied:PlayStatus.Blocked,
            Message:applied?null:"That delivery setting changed or is unavailable.",
            Roster:new(0,1,[],summary,[],0,1,[],Routes:routes));
    }
}
