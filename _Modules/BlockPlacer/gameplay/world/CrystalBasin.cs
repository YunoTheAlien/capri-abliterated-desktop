using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Wildlife
{
    // This world opens at dusk. The player can see the first emergence
    // without having to wait a whole day. Only active play advances the clock.
    public const int CycleSeconds=600;
    public double Time {get;private set;}
    public bool Night=>crystal && Time>=10 && Time<10+CycleSeconds/2;
    public double Sunlight=>!crystal?1:Math.Clamp(.5-.5*Math.Sin((Time-10)*Math.Tau/CycleSeconds)*5,0,1);

    static bool Bank(Valley land,Cell home,out Vector3 shelter){
        for(int r=1;r<=4;r++)for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
            if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
            var at=new Cell(home.X+x,RiverProfile.Sea,home.Z+z);
            if(land.Block(at)!=Water || !Standable(land,at+above,true))continue;
            shelter=Footing(land,at+above);
            return true;
        }
        shelter=default;
        return false;
    }
    static bool Den(Valley land,Cell home,Breed form,out Vector3 shelter){
        // Use existing natural voids. Never dig an entrance through a build.
        for(int r=0;r<=3;r++)for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
            if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
            for(int y=home.Y-5;y>=home.Y-40;y--){
                var c=new Cell(home.X+x,y,home.Z+z);
                if(land.Block(c)!=Air || land.Block(c+new Cell(0,1,0))!=Air ||
                    !Valley.Solid(land.Block(c+new Cell(0,-1,0))))continue;
                shelter=new(c.X+.5f,y,c.Z+.5f);
                if(!Fits(land,shelter,form))continue;
                return true;
            }
        }
        shelter=default;
        return false;
    }
    static void Shelter(Valley land,Animal a,bool allowWater=true){
        var home=Cell.At(a.Home);
        a.Swimming=false;
        if(allowWater && ShoreAnimal(a) && Bank(land,home,out var bank) && Fits(land,bank,a.Form)){
            a.Feet=bank;a.Hidden=false;a.Swimming=true;
        }else if(Den(land,home,a.Form,out var den)){
            a.Feet=den;a.Hidden=false;
        }else a.Hidden=true;
        a.Walking=false;a.Retreat=true;
    }
    void SetHabitats(Valley land,bool transition=false){
        foreach(var a in active){
            if(a.Mode!=Behaviour.Wild || a.Home.Y<0 || a.Route!=null || a.Descending || a.Surfacing)continue;
            if(transition){
                if(Night && !a.Retreat)continue;
                if(Night && a.Hidden){
                    a.StopTrip();
                    a.Hidden=!ExitDen(land,a);a.Retreat=true;
                    a.Burrow=1;a.Surfacing=!a.Hidden;
                }else BeginTravel(land,a,Night);
            }else if(!Night && !a.Retreat)Shelter(land,a);
            else if(Night && a.Retreat){
                a.StopTrip();
                a.Hidden=!ExitDen(land,a);a.Retreat=a.Hidden;
            }
        }
    }
}
