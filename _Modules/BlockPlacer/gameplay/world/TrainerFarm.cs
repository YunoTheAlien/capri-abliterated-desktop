using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ColonyLayout
{
    void TrainerYard(){
        House(0,5,-16,-10,1,true);
        Porch(0,3,-10,2,false);
        Native(-3,0,-14,Chest);Native(3,0,-14,Table);
        Band(-1,1,-1,-9,0,"G");
        foreach(int side in new[]{-1,1}){
            int x=side*5;
            Band(x-2,x+2,0,-7,-7,"rail");
            Band(x-2,x+2,0,-2,-2,"rail");
            Band(x+side*2,x+side*2,0,-6,-3,"railZ");
            foreach(int z in new[]{-6,-3})Put(x-side*2,0,z,"railZ");
            Post(x+side*2,-7,0,3);Post(x-side*2,-7,0,3);
            Band(x-2,x+2,3,-7,-7,"D");
            Band(x-2,x+2,4,-7,-6,"roofF");
            Put(x,0,-6,"Q");Put(x+side,0,-6,"P");
        }
    }
}

public sealed record PetOffer(long Id,string Name,Tile Crystal,int Health,int Armour,int Price,int Lessons){
    public bool Guard=>Armour>0;
    internal bool Valid=>Name is {Length:>0 and <=24} && !Name.Any(char.IsControl) && Wildlife.Crystals.ContainsKey(Crystal) &&
        Health>0 && Armour is >=0 and <=6 && Price==(Guard?6:2) && Lessons is >=0 and <=Animal.Trained;
}

public sealed partial class Animal
{
    public const int Trained=3;
    // The same wildlife record moves from a trainer's stock to one buyer.
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Handler {get;internal set;}
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool ForSale {get;internal set;}
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Lessons {get;internal set;}
    [JsonInclude,JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long LessonAt {get;internal set;}
    [JsonIgnore] public int GuardArmour=>!Young && Form.Mass>=2 && Form.Health>=8 && Form.Height>=.7f
        ?Math.Clamp(Form.Mass+Form.Resistance-1,1,6):0;
    internal PetOffer Offer()=>new(Id,Name,Soul,Health,GuardArmour,GuardArmour>0?6:2,Lessons);
    internal bool ValidTraining(long now)=>Handler==null?!ForSale && Lessons==0 && LessonAt==0:
        Handler!=Guid.Empty && Owner==-1 && Mode==Behaviour.Stored && !Young && Lessons is >=0 and <=Trained &&
        (ForSale || Lessons==Trained) && LessonAt>=0 && LessonAt<=now+Wildlife.CycleSeconds*10;
}

public sealed partial class Wildlife
{
    internal IEnumerable<Animal> Handling(Tenant person)=>kept.Values.Where(a=>a.Handler==person.Identity);
    internal void CatchFor(Tenant person,Animal a,Tile crystal){
        Remember(a);a.StopTrip();a.StopStep();a.Forget();
        a.Handler=person.Identity;a.ForSale=true;a.Soul=crystal;a.Mode=Behaviour.Stored;
        a.Walking=false;a.LessonAt=ActiveTicks+600;
    }
}

public sealed partial class Valley
{
    static bool TrainerAt(VillageLot lot,Tenant person)=>lot.Parcel.Design==VillagePlan.TrainerFarm && person.Job==VillagePlan.Trainer;
    bool Selling(VillageLot lot,Tenant trainer)=>TrainerAt(lot,trainer) && Lot(lot.Front)==lot &&
        lot.Phase==BuildPhase.Open && lot.Staff.Contains(trainer) && !Sheltering(lot) && trainer.Call==null &&
        Visiting(lot,trainer)==null && !Warded(lot.Store,1,trainer.Look+1);
    public PetOffer[]? PetStock(VillageLot lot,Tenant trainer)=>!Selling(lot,trainer)?null:
        Animals.Handling(trainer).Where(a=>a.ForSale).Select(a=>a.Offer()).ToArray();
    public bool BuyPet(VillageLot lot,Tenant trainer,ExplorerState buyer,int seat,PetOffer quote){
        if(seat is <0 or >1 || !Selling(lot,trainer) || !CanVisit(lot,trainer,seat) ||
            Animals.Handling(trainer).FirstOrDefault(a=>a.Id==quote.Id && a.ForSale) is not {} pet ||
            pet.Lessons!=Animal.Trained || pet.Offer()!=quote || buyer.FestivalCoins<quote.Price ||
            trainer.Till>int.MaxValue-quote.Price)return false;
        buyer.FestivalCoins-=quote.Price;Sale(lot,quote.Price,trainer);
        pet.StopTrip();pet.Owner=seat;pet.Handler=null;pet.ForSale=false;pet.Lessons=0;pet.LessonAt=0;
        return true;
    }
    bool TrainAnimal(VillageLot lot,Tenant trainer,Dictionary<Tile,int> stock){
        if(!BenchClear(lot) || WorkWarded(lot,trainer.Look+1))return false;
        var pets=Animals.Handling(trainer).Where(a=>a.ForSale).ToArray();
        long now=Animals.ActiveTicks;
        foreach(var pet in pets){
            if(now<pet.LessonAt)continue;
            if(pet.Lessons<Animal.Trained){
                var meal=AnimalFood.Meal(pet.Kind,pet.Mutated);
                if(stock.GetValueOrDefault(meal)<1)continue;
                Debit(stock,meal,1);pet.Lessons++;pet.Health=pet.MaxHealth;
                // Let the player see a trained creature before another resident can buy it.
                pet.LessonAt=now+(pet.Lessons==Animal.Trained?Wildlife.CycleSeconds*10:600);
                return true;
            }
            int price=pet.Offer().Price;
            if(trainer.Till>int.MaxValue-price)continue;
            foreach(var home in Members(VillageOf(lot))){
                if(home.Phase!=BuildPhase.Open || Sheltering(home))continue;
                foreach(var buyer in home.Staff){
                    if(buyer==trainer || buyer.Till<price || buyer.Job==VillagePlan.Trainer ||
                       buyer.Call!=null || Visiting(home,buyer)!=null || Animals.Handling(buyer).Any() ||
                       !SafeTrip(home.Front,lot.Front,buyer.Look+1))continue;
                    buyer.Till-=price;Sale(lot,price,trainer);
                    pet.Handler=buyer.Identity;pet.ForSale=false;pet.LessonAt=0;return true;
                }
            }
        }
        if(pets.Length>=Math.Min(3,lot.Parcel.Level+1))return false;
        foreach(var a in Animals.Nearby){
            if(!a.Out || a.Mode!=Behaviour.Wild || a.Young || a.Health<1 || a.Handler!=null)continue;
            var at=Cell.At(a.Feet);
            if(!InRange(at,lot.Front,24) || Math.Abs(at.Y-lot.Front.Y)>6 || Warded(at,2,trainer.Look+1) ||
                !SafeTrip(lot.Front,at,trainer.Look+1))continue;
            foreach(var (item,crystal) in Wildlife.Crystals){
                if(crystal.Power<a.Form.Mass+a.Form.Resistance || stock.GetValueOrDefault(item)<1)continue;
                Debit(stock,item,1);Animals.CatchFor(trainer,a,item);return true;
            }
        }
        return false;
    }
    Animal? DefendWithPet(VillageLot site){
        foreach(var person in site.Staff)foreach(var pet in Animals.Handling(person)){
            if(pet.ForSale || pet.GuardArmour==0 || pet.Health<=1)continue;
            int harm=Math.Max(1,7-pet.GuardArmour);
            if(pet.Health<=harm)continue;
            pet.Health-=harm;return pet;
        }
        return null;
    }
}
