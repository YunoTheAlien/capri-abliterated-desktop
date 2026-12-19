using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class ExplorerState
{
    public bool TakePlan(int design,int style,int level){
        var plan=new Parcel{Design=design,Style=style,Level=level};
        if(!plan.Valid() ||
            Bag.GetValueOrDefault(Letterbox)>=100000000)return false;
        FittedStock.Append(Bag,Letterbox,[new(new(Letterbox){Building=plan},1)]);
        Give(Letterbox);FittedStock.SelectPlan(Bag,plan);Equip(Letterbox);return true;
    }
}

public sealed partial class Valley
{
    // One bit per original Neoni neighbour travelling inside a letterbox.
    internal ushort Travellers;
    void TrackTravellers(Parcel parcel,bool leaving){
        foreach(var t in parcel.Previous.Where(t=>t.Named)){
            int bit=1<<(t.Look%16);
            Travellers=(ushort)(leaving?Travellers|bit:Travellers&~bit);
        }
    }
    public HashSet<int> KnownCast()=>ResidentsAndFormer().Where(t=>t.Named).Select(t=>t.Look%16)
        .Concat(Enumerable.Range(0,16).Where(i=>(Travellers&(1<<i))!=0)).ToHashSet();
    internal void Welcome(Settlement town){
        if(town.Manager==null || town.Arrival!=null || Lot(town.Centre) is not {} centre)return;
        town.ReceivedVisitor=true;
        var known=KnownCast();
        if(known.Count==16)return;
        int choice=Random.Shared.GetItems(Enumerable.Range(0,16).Except(known).ToArray(),1)[0];
        town.Arrival=Visitor(centre,0,choice);
    }
    public bool TakeHouse(Settlement town,ExplorerState[] players,int seat){
        if(!Known(town) || !town.ManagedBy(seat) || town.Arrival is not {} guest ||
           players[seat].Bag.GetValueOrDefault(Letterbox)>=100000000)return false;
        int type=guest.Look%16/3;
        int design=Lot(town.Centre)?.Parcel.Design>=VillagePlan.District?VillagePlan.District+2*(type%3):VillagePlan.Home(type);
        var home=new Parcel{Design=design,Style=VillageStyle(town),MoveIn=true,Previous=[guest]};
        var player=players[seat];
        FittedStock.Append(player.Bag,Letterbox,[new(new(Letterbox){Building=home},1)]);
        player.Give(Letterbox);TrackTravellers(home,true);town.Arrival=null;
        FittedStock.SelectPlan(player.Bag,home);player.Equip(Letterbox);
        return true;
    }
    static readonly string[] First=["Arden","Kit","Sage","Marlow","Rue","Winter","Brook","Ash","Jules","Indigo","Ari","Emery","Quinn","Rowan","Finch","River",
        "Briar","Linden","Robin","Reese","Oakley","Kai","Blair","Ellis","Rio","Ember","Rory","Lark","Storm","Reed","Perry","August"];
    public static Tenant NewNeighbour(int job,ISet<int> used){
        int look=Random.Shared.Next(Tenant.Generated,Tenant.LookLimit);
        while(used.Contains(look))look=look+1==Tenant.LookLimit?Tenant.Generated:look+1;
        string[] places=["bay","field","hill","wood","well","ford","side","vale","by","brook","ley","water"];
        int n=(look-Tenant.Generated)/16;
        return new(First[n%First.Length]+" "+Family[n/32%Family.Length]+places[n/256%places.Length],job,look);
    }
    public Tenant Visitor(VillageLot lot,int job,int? appearance=null){
        var known=KnownCast();
        if(appearance==null && known.Count<16){
            int start=(int)((uint)HashCode.Combine(Seed,lot.Front,known.Count)%16);
            appearance=Enumerable.Range(0,16).Select(i=>(start+i)%16).First(n=>!known.Contains(n));
        }
        if(appearance is >=0 and <16 && !known.Contains(appearance.Value)){
            int i=appearance.Value;
            return new(TownNames[i]+" "+Family[Random.Shared.Next(Family.Length)],job,i);
        }
        return NewNeighbour(job,ResidentsAndFormer().Select(t=>t.Look).ToHashSet());
    }
}
