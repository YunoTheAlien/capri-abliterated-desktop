using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// A tap starts and ends between two input updates. A continuation can
// extend a live hold, but can never start a fresh attack after a timeout.
public enum PrimaryButton { Up, Down, Held, Tap }

public sealed record WildlifeImpact(long Tick,long Animal,Tile Weapon,int Duration,
    float X,float Y,float Z,bool Fell,string Notice)
{
    internal bool Valid(long now)=>Tick>=0 && Tick<=now && now-Tick<=1000 &&
        Items.Known(Weapon) && Duration is >0 and <=2000 &&
        float.IsFinite(X+Y+Z) && Notice is {Length:>0 and <=120};
}

public sealed partial class StockRoom
{
    WildlifeImpact? RecentHit(int seat)=>seats[seat].Input?.Impact is {} hit && clock-hit.Tick<=1000?hit:null;

    PlayResult Primary(ExplorerState player,Controls input,PlayCommand cmd){
        if(cmd.Primary==PrimaryButton.Held)return new(PlayStatus.Applied);
        input.Mining=null;input.Worked=0;input.Melee=null;
        // The original Mine flag is a mining-only command.
        input.Digging=cmd.Mine;input.QuickSweep=false;
        if(cmd.Primary==PrimaryButton.Up)return new(PlayStatus.Applied);
        var weapon=player.Held();
        var land=world.Land;
        var target=land.Animals.Aim(land,player.Eye(),player.Direction(),Wildlife.WeaponReach(weapon)).Target;
        if(target==null){
            input.Digging=cmd.Primary==PrimaryButton.Down;
            if(cmd.Primary is PrimaryButton.Down or PrimaryButton.Tap && player.Trace(land) is {} plant && player.QuickBreak(land,plant)){
                input.QuickSweep=true;
                player.Harvest(land,plant);
            }
            return new(PlayStatus.Applied);
        }
        if(cmd.Primary==PrimaryButton.Down && target.Owner<0 && weapon is IronSword or Spear)
            input.Melee=weapon;
        var note=StrikeWildlife(player,input,target);
        return new(PlayStatus.Applied,Message:note);
    }

    void ContinueMelee(ExplorerState player,Controls input,Tile weapon){
        if(player.Held()!=weapon){input.Melee=null;return;}
        if(!player.ReadyToStrike())return;
        var land=world.Land;
        if(land.Animals.Aim(land,player.Eye(),player.Direction(),Wildlife.WeaponReach(weapon)).Target is {Owner:<0} target)
            StrikeWildlife(player,input,target);
    }

    string? StrikeWildlife(ExplorerState player,Controls input,Animal target){
        var weapon=player.Held();
        var duration=player.Creative?340:player.Fitted(weapon)?.Tool?.StrikeMs??340;
        int before=target.Health;
        var centre=target.Centre;
        var land=world.Land;
        string result=land.Animals.Strike(land,player,target);
        if(before==target.Health)return result;
        input.Impact=new(clock,target.Id,weapon,duration,centre.X,centre.Y,centre.Z,target.Health==0,result);
        return null;
    }
}
