namespace BlockPlacer.Gameplay;

public enum CompanyOrder { Invite,Call,Wait,Follow,Leave,AskWait,AskFollow,WaterPatch,CancelWater }
public sealed record CompanionView(ExplorerPose Pose,bool Waiting,bool InReach,int Wounds=0,GardenProgress? Garden=null,int Water=0);
public sealed record HandDetail(Tile Head,SwordHilt Hilt,BoundaryChoice? Finish);

public sealed partial class StockRoom
{
    bool CompanionActive=>seats[0].Input!=null && seats[1].Input==null && world.Players[1].Joined;
    static ExplorerPose Pose(ExplorerState player){
        var held=player.Held();
        HandDetail? fitting=null;
        if(held==Tile.ChestTrolley && player.CarriedChest!=null)fitting=new(Tile.Chest,default,null);
        else if(!player.Creative && ToolStats.Modular(held) && player.Fitted(held)?.Tool is {} stats)
            fitting=new(stats.Head,stats.Hilt,null);
        else if(BoundaryParts.Supports(held)){
            var finish=player.Creative?player.Yard:player.Fitted(held)?.Finish;
            if(finish!=null)fitting=new(Tile.Air,default,finish.For(held));
        }
        var p=player.Feet;
        return new(p.X,p.Y,p.Z,player.Yaw,player.Pitch,held,fitting);
    }

    GardenHelp? gardenHelp;
    string? gardenNote;
    void StopGarden(){
        if(gardenHelp!=null)world.Players[1].ResetPath();
        gardenHelp=null;gardenNote=null;
    }
    bool AdvanceGarden(int ms){
        if(gardenHelp==null)return false;
        if(gardenHelp.Advance(world.Land,world.Players,ms,out var note)){
            StopGarden();gardenNote=note;
        }
        return true;
    }
    PlayResult Company(int seat,CompanyOrder? order,Cell at){
        if(order==null || !Enum.IsDefined(order.Value))return new(PlayStatus.Invalid);
        var leader=world.Players[0];var friend=world.Players[1];
        static PlayResult Refuse(string message)=>new(PlayStatus.Blocked,Message:message);
        if(seat!=0 || seats[1].Input!=null)return Refuse("The guest controls this explorer.");
        if(order==CompanyOrder.WaterPatch){
            if(gardenHelp!=null)return Refuse("Already watering");
            if(seats[0].Input!.Build.Help!=null)return Refuse("Finish construction first");
            if(GardenHelp.Request(world.Land,world.Players,at,out gardenHelp) is {} problem)return Refuse(problem);
            return new(PlayStatus.Applied);
        }
        if(order==CompanyOrder.CancelWater){
            if(gardenHelp==null)return Refuse("No watering in progress");
            StopGarden();
            return new(PlayStatus.Applied,Message:"Watering cancelled");
        }
        if(order==CompanyOrder.Invite || order==CompanyOrder.Call){
            if(friend.Joined!=(order==CompanyOrder.Call))return Refuse("The invitation has changed.");
            if(!friend.JoinBeside(world.Land,leader))return Refuse("Find clear ground beside you with room to stand.");
            StopGarden();
            return new(PlayStatus.Applied);
        }
        if(!friend.Joined)return Refuse("Invite your companion first.");
        if(order==CompanyOrder.Leave){
            friend.Joined=friend.WaitHere=false;
        }else{
            if(order is CompanyOrder.AskWait or CompanyOrder.AskFollow){
                leader.Trace(world.Land,out var reach);
                if(!leader.FacingCompanion(friend,reach))return Refuse("Move closer and face your companion.");
            }
            bool wait=order is CompanyOrder.Wait or CompanyOrder.AskWait;
            if(friend.WaitHere==wait)return Refuse("That order is already active.");
            friend.WaitHere=wait;
        }
        StopGarden();friend.ResetPath();
        return new(PlayStatus.Applied);
    }
}
