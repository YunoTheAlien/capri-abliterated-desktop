using System.Numerics;
using System.Text.Json.Serialization;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum Injury { None,Fall,Lava,Drowning,Hunger }
public readonly record struct HealthChange(Injury Cause,bool Rescued=false,bool Healed=false);
public readonly record struct RecentFood(Tile Item,int Remaining);

public sealed class SurvivalState
{
    // Store wounds, not the equipment bonus. Each explorer owns a separate
    // clock and only time spent controlling that explorer counts.
    public int Wounds {get;set;}
    public int UnderwaterMs {get;set;}
    public int HeatMs {get;set;}
    public int RecoveryMs {get;set;}
    public int HungerMs {get;set;}
    public int EffortMs {get;set;}
    public float Descent {get;set;}
    public List<RecentFood> Meals {get;init;}=[];
    [JsonIgnore] public int Breath=>Math.Max(0,10-UnderwaterMs/1000);
    internal bool Valid()=>Wounds is >=0 and <19 && UnderwaterMs is >=0 and <11000 &&
        HeatMs is >=0 and <=500 && RecoveryMs is >=0 and <4000 && HungerMs is >=0 and <4000 &&
        EffortMs is >=0 and <30000 && Descent is >=0 and <=64 &&
        Meals is {Count:<=8} && Meals.All(m=>m.Remaining is >0 and <=600000 && ExplorerState.Nourishment(m.Item)>0);
    internal double Nutrition(Tile item,int amount){
        int repeats=Meals.Count(m=>m.Item==item);
        bool varied=repeats==0 && Meals.Select(m=>m.Item).Distinct().Take(3).Count()==3;
        if(Meals.Count==8)Meals.RemoveAt(0);
        Meals.Add(new(item,600000));
        return amount*Math.Max(.25,1-.3*repeats)+(varied?1:0);
    }
    internal void AgeMeals(int ms){
        for(int i=Meals.Count-1;i>=0;i--){
            var meal=Meals[i];
            if(meal.Remaining<=ms)Meals.RemoveAt(i);
            else Meals[i]=meal with{Remaining=meal.Remaining-ms};
        }
    }
}

public sealed partial class ExplorerState
{
    public SurvivalState Survival {get;init;}=new();
    public int Health(int maximum)=>Math.Max(1,maximum-Survival.Wounds);
    int landing;
    void Landed(){
        landing=Math.Max(landing,(int)MathF.Floor(Survival.Descent+.001f)-3);
        Survival.Descent=0;
    }
    static bool InLava(Valley land,Vector3 pos){
        var a=Cell.At(pos+low);var b=Cell.At(pos+high-new Vector3(.0001f));
        for(int x=a.X;x<=b.X;x++)for(int z=a.Z;z<=b.Z;z++)
            for(int y=a.Y;y<=b.Y;y++)if(land.Block(x,y,z)==Lava)return true;
        return false;
    }
    void Rescue(Valley land){
        var origin=Cell.At(land.Start());
        bool Safe(Cell at){
            var baseTile=land.Block(at+new Cell(0,-1,0));
            return Valley.Solid(baseTile) && !Valley.Model(baseTile) &&
                land.Block(at) is Air or Litter or Tuft or Flower && land.Block(at+new Cell(0,1,0))==Air &&
                !land.OnTrack(at) && !land.InBelt(at) && !land.Animals.Occupied(at);
        }
        // An edited spawn can now be a pool or a building. Search the dry
        // perimeter first and never clear the player's work.
        Cell? safe=null;
        for(int r=0;r<=12 && safe==null;r++)
            for(int x=-r;x<=r && safe==null;x++)for(int z=-r;z<=r && safe==null;z++){
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
                for(int y=0;y<=8;y++){
                    var c=origin+new Cell(x,(y%2==0?1:-1)*((y+1)/2),z);
                    if(Safe(c)){safe=c;break;}
                }
            }
        // A large pit or flooded spawn can cover the entire local search.
        // Look along the four cardinal directions for an exposed landing.
        for(int radius=13;safe==null && radius<=256;radius=radius*2+1){
            foreach(var direction in steps){
                int x=origin.X+radius*direction.X,z=origin.Z+radius*direction.Z;
                var surface=new Cell(x,land.Top(x,z)+1,z);
                if(Valley.Inside(surface) && Safe(surface)){safe=surface;break;}
            }
        }
        Feet=(safe??origin).Centre-Vector3.UnitY*.5f;
        vertical=0;landing=0;
        Survival.Wounds=Survival.HeatMs=Survival.UnderwaterMs=Survival.HungerMs=Survival.RecoveryMs=Survival.EffortMs=0;
        Survival.Descent=0;Food=Full;
    }
    public HealthChange AdvanceSurvival(Valley land,int ms,int maximum,bool mining=false){
        if(ms<=0 || Creative)return default;
        ms=Math.Min(ms,1000);
        var s=Survival;
        s.AgeMeals(ms);
        var eye=Eye();
        var c=Cell.At(eye);
        bool submerged=land.Block(c)==Water && (eye.Y-c.Y<Valley.WaterSurface || land.Block(c+new Cell(0,1,0))==Water);
        s.EffortMs+=ms*(1+(mining?2:0)+(submerged?2:0));
        if(s.EffortMs>=30000){s.EffortMs-=30000;Food=Math.Max(0,Food-.25);}
        var cause=Injury.None;
        int amount=landing;
        if(amount>0)cause=Injury.Fall;
        landing=0;
        s.UnderwaterMs=submerged?s.UnderwaterMs+ms:0;
        if(s.UnderwaterMs>=11000){
            s.UnderwaterMs-=1000;amount++;cause=Injury.Drowning;
        }
        bool lava=InLava(land,Feet);
        if(lava && s.HeatMs==0){amount+=2;cause=Injury.Lava;s.HeatMs=500;}
        int heat=s.HeatMs-ms;
        while(lava && heat<=0){amount+=2;cause=Injury.Lava;heat+=500;}
        s.HeatMs=Math.Max(0,heat);
        s.HungerMs=Food<=0?s.HungerMs+ms:0;
        if(s.HungerMs>=4000){
            s.HungerMs-=4000;
            if(Health(maximum)>1 && amount==0){amount=1;cause=Injury.Hunger;}
        }
        if(amount>0){
            s.RecoveryMs=0;
            if(amount>=Health(maximum)){Rescue(land);return new(cause,true);}
            s.Wounds+=amount;
            return new(cause);
        }
        s.RecoveryMs=!lava && !submerged && Food>=16 && s.Wounds>0?s.RecoveryMs+ms:0;
        if(s.RecoveryMs>=4000){
            s.RecoveryMs-=4000;s.Wounds--;Food-=.5;
            return new(Injury.None,Healed:true);
        }
        return default;
    }
}
