using System.Numerics;
using static BlockPlacer.Gameplay.CoatPalette;

namespace BlockPlacer.Gameplay;

// Values are save IDs. A missing first colour is Original, a missing second
// colour means both copies are alike. Pearl can enter a line through breeding.
public enum CoatPalette : byte { Original, Warm, Cool, Muted, Pearl }

public readonly record struct CoatPair
{
    public static IReadOnlyList<CoatPalette> Wild {get;}=Array.AsReadOnly(new[]{Original,Warm,Cool,Muted});
    public CoatPalette First {get;}
    public CoatPalette Second {get;}
    public CoatPair(CoatPalette a,CoatPalette b){
        (First,Second)=a<=b?(a,b):(b,a);
    }
    public static implicit operator CoatPair(CoatPalette shade)=>new(shade,shade);
    public override string ToString()=>First==Second?First.ToString():$"{First} + {Second}";

    // Four equally likely ways to take one colour from each parent.
    // Keep the genes rather than recursively averaging already mixed RGB.
    public const int PearlPercent=5;
    public const int Rolls=4*100;
    public CoatPair Offspring(CoatPair other,int roll){
        if((uint)roll>=Rolls)throw new ArgumentOutOfRangeException(nameof(roll));
        if(roll<PearlPercent*4)return Pearl;
        return new((roll&1)==0?First:Second,(roll&2)==0?other.First:other.Second);
    }
    // Merge duplicate crosses, including a Pearl inherited from two parents.
    public IReadOnlyDictionary<CoatPair,double> Outcomes(CoatPair other){
        var odds=new Dictionary<CoatPair,double>{{Pearl,PearlPercent}};
        for(int i=0;i<4;i++){
            var coat=Offspring(other,Rolls-4+i);
            odds[coat]=odds.GetValueOrDefault(coat)+(100-PearlPercent)/4d;
        }
        return odds.OrderByDescending(x=>x.Value).ToDictionary();
    }
}

public sealed partial class Wildlife
{
    public const float YoungScale=.62f;
    static class YoungForms
    {
        internal static readonly Dictionary<(Species,bool),Breed> All=Enum.GetValues<Species>()
            .SelectMany(kind=>new[]{(kind,false),(kind,true)})
            .ToDictionary(key=>key,key=>{
                var mature=FormOf(key.kind,key.Item2);
                return mature with {Height=mature.Height*YoungScale,Radius=mature.Radius*YoungScale};
            });
    }
    internal static Breed YoungForm(Species kind,bool basin)=>YoungForms.All[(kind,basin)];

    // Generated IDs occupy the low range. Removed holds IDs even after a
    // released animal dies, so a later birth cannot reuse its roll.
    long nextBirth=long.MaxValue;
    long NextAnimalId(){
        while(removed.Contains(nextBirth))nextBirth--;
        return nextBirth--;
    }
    long activeTicks;
    static bool OpenBetween(Valley land,Vector3 from,Vector3 to){
        var offset=to-from;
        float length=offset.Length();
        return length<.01f || ClearRange(land,from,offset/length,length)>=length;
    }

    // Both the preview and the authority use this same site check. Never fall
    // back to the player, a crystal or a different floor if the pen is full.
    public string? PairingError(Expedition game,int seat,long first,long second,out Vector3 site){
        site=default;
        var land=game.Land;
        if(land.Animals!=this || seat is <0 or >1 || first==second ||
            !kept.TryGetValue(first,out var a) || !kept.TryGetValue(second,out var b) ||
            a.Owner!=seat || b.Owner!=seat || a.Kind!=b.Kind)return "Choose two of your tames of the same species";
        if(!a.Out || !b.Out)return "Call both parents into the world first.";
        if(a.Falling || b.Falling || a.Climb!=null || b.Climb!=null)return "Wait for both parents to settle.";
        long rest=Math.Max(a.BreedAfter,b.BreedAfter)-activeTicks;
        if(rest>0)return $"Resting   ·   {(rest+9)/10} s left";
        if(a.Young || b.Young)return "Leave enough space for both parents to grow.";
        var player=game.Players[seat];
        if(Vector3.DistanceSquared(player.Feet,a.Feet)>Reach*Reach || Vector3.DistanceSquared(player.Feet,b.Feet)>Reach*Reach)
            return "Move closer to both parents.";
        float range=4+2*a.Form.Radius;
        if(Vector3.DistanceSquared(a.Feet,b.Feet)>range*range || Math.Abs(a.Feet.Y-b.Feet.Y)>1)
            return "Bring the parents closer together.";
        Vector3 chest=Vector3.UnitY*Math.Min(.8f,a.Form.Height*.6f);
        if(!OpenBetween(land,a.Feet+chest,b.Feet+chest) ||
            !OpenBetween(land,player.Eye(),a.Feet+chest) || !OpenBetween(land,player.Eye(),b.Feet+chest))
            return "Bring both parents into view without a wall between them.";

        // Require space for the fully grown animal. Allow a smaller
        // animal to use the gap to either side of its parents.
        var middle=(a.Feet+b.Feet)*.5f;
        var centre=Cell.At(middle);
        int max=(int)Math.Ceiling(2*a.Form.Radius)+1;
        float best=float.MaxValue;
        for(int dx=-max;dx<=max;dx++)for(int dz=-max;dz<=max;dz++){
            var feet=new Vector3(centre.X+dx+.5f,centre.Y,centre.Z+dz+.5f);
            float distance=Vector3.DistanceSquared(feet,middle);
            if(distance>=best || !Walkable(land,feet,a.Form,out float y) || y>Math.Max(a.Feet.Y,b.Feet.Y) ||
                y<Math.Min(a.Feet.Y,b.Feet.Y))continue;
            feet.Y=y;
            if(!ClearFlight(land,feet,a.Form,player) || !ClearFlight(land,feet,a.Form,game.Players[1-seat]) ||
               !OpenBetween(land,a.Feet+chest,feet+chest) || !OpenBetween(land,b.Feet+chest,feet+chest))continue;
            bool occupied=false;
            foreach(var other in active){
                if(!other.Out || other.Feet.Y>=y+a.Form.Height || other.Feet.Y+other.Form.Height<=y)continue;
                float clearance=other.Form.Radius+a.Form.Radius+.08f;
                if(Math.Abs(other.Feet.X-feet.X)<clearance && Math.Abs(other.Feet.Z-feet.Z)<clearance){
                    occupied=true;break;
                }
            }
            if(occupied)continue;
            site=feet;best=distance;
        }
        if(best==float.MaxValue)return "Make space beside the parents.";
        var treat=AnimalFood.Treat(a.Kind,a.HasTreat?b.Mutated:a.Mutated);
        if(a.HasTreat && b.HasTreat)return null;
        if(player.Bag.GetValueOrDefault(treat)<1)return "Pack one "+AnimalFood.Label(treat).ToLowerInvariant()+" from the work table.";
        return a.HasTreat || b.HasTreat?null:"Give each parent a treat.";
    }

    public string? Breed(Expedition game,int seat,long first,long second,out Animal? child){
        child=null;
        if(first>second)(first,second)=(second,first);
        var error=PairingError(game,seat,first,second,out var site);
        if(error!=null)return error;
        var land=game.Land;
        var a=kept[first];var b=kept[second];
        long id=NextAnimalId();
        // Preview, parent order and pre-birth reloads cannot reroll the result.
        var random=new Random(unchecked(land.Seed*31+first.GetHashCode()*919+second.GetHashCode()*3571+id.GetHashCode()*7919));
        var coat=a.Coat.Offspring(b.Coat,random.Next(CoatPair.Rolls));
        // One species-weighted rest period, checked on demand against the
        // shared outdoor clock. No timer, scan or automatic repeat per pair.
        double restSeconds=CycleSeconds*.1*(1+a.Form.Mass*.24)*(.8+random.NextDouble()*.4);
        long ready=activeTicks+(long)Math.Ceiling(restSeconds*10);
        child=new Animal{Id=id,Kind=a.Kind,Mutated=a.Mutated,NativeCrystal=a.NativeCrystal,Palette=coat.First,
            SecondPalette=coat.First==coat.Second?null:coat.Second,
            Name=a.Form.Name,Health=a.Form.Health,Feet=site,Home=site,Heading=a.Heading,
            Mode=Behaviour.Wild,Young=true,BreedAfter=ready,Decision=2};
        if(!a.HasTreat || !b.HasTreat)game.Players[seat].Spend(AnimalFood.Treat(a.Kind,a.HasTreat?b.Mutated:a.Mutated));
        foreach(var parent in new[]{a,b}){
            parent.BreedAfter=parent.Fed?activeTicks+(ready-activeTicks+1)/2:ready;
            parent.Fed=false;parent.HasTreat=false;
        }
        Remember(child);
        active.Add(child);
        if(crystal && !Night && child.Home.Y>=0)BeginTravel(land,child,false);
        return null;
    }
}
