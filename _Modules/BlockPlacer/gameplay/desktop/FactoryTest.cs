using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    internal void PrepareFactory(Cell start){
        Cell At(int x,int z,int y=1)=>start+new Cell(x,y,z);
        for(int x=-14;x<=14;x++)for(int z=-14;z<=12;z++){
            for(int y=0;y<7;y++)Land.Set(At(x,z,y),Air);
            Land.Set(At(x,z,-1),z is -2 or -4 or 3 || Math.Abs(x)==9?Flagstone:Planks);
        }
        void Place(int x,int z,Tile tile,int y=1){
            if(y==1 && Land.Block(At(x,z,0))==Air)Land.Set(At(x,z,0),Log);
            Land.Set(At(x,z,y),tile);
        }
        Cell Bin(int x,int z,string name,Tile type=Air,int amount=0,int y=1){
            Place(x,z,Tile.Chest,y);
            var p=At(x,z,y);Land.NameChest(p,name);
            if(amount>0)Land.Contents(p)![type]=amount;
            return p;
        }
        void Link(int x,int end,int z){
            Place(x,z,Axle);Place(end,z,Axle);
            if(Land.FitBelt(At(x,z),At(end,z)) is string issue)throw new InvalidOperationException(issue);
        }
        var wheel=At(2,-9);
        InstallWheel(wheel,Wheel5);
        for(int z=-7;z<=-6;z++)Place(2,z,Axle);
        Link(-2,2,-5);Place(-2,-4,Axle);
        Link(0,2,-4);Place(0,-3,Axle);Place(-2,-3,Axle);Place(2,-3,Axle);
        Link(-6,-2,-2);Link(2,6,-2);
        Place(0,-2,TripHammer);
        foreach(int x in new[]{-7,-1,1,7})Place(x,-2,Funnel);
        Bin(8,-2,"Copper feed",CopperIngot,8);Bin(-8,-2,"Finished wire");
        // Separate branches share the drive, without sharing chest stock.
        Place(-6,-3,PoweredGrinder);
        Place(-6,-3,Hopper,2);Bin(-6,-3,"Ore feed",RawCopper,4,3);
        Place(-7,-3,ItemFilter);Land.DeviceAt(At(-7,-3))!.Filter=CopperGrit;
        Bin(-8,-3,"Ground ore");
        Place(6,-3,MechanicalArm);
        var source=Bin(8,-4,"Arm feed",Wheat,8);var sort=Bin(5,-4,"Grain");
        if(!Land.Program(At(6,-3),new(source,sort,Wheat)))throw new InvalidOperationException("Arm reach");
        Place(4,-4,Splitter);Bin(3,-4,"Flour mill stock");Bin(4,-5,"Reserve");
        Place(2,-1,ProgramBlock);
        var a=Bin(-1,0,"Assembly stock",Planks,4);var b=Bin(-2,0,"Staging");var c=Bin(-3,0,"Dispatch");
        if(!Land.Program(At(2,-1),new(a,b,Planks)) || !Land.Program(At(2,-1),new(b,c,Planks)))
            throw new InvalidOperationException("Program reach");
        Place(-10,1,Table,0);
        // Only the conveyor needs shaft power.
        var left=Bin(-6,-1,"Railhead",Stone,16);var right=Bin(6,-1,"Conveyor feed",Stick,6);
        var endLeft=Bin(-10,10,"Stone depot");var endRight=Bin(10,10,"Timber depot");
        foreach(bool rail in new[]{true,false}){
            var from=rail?left:right;var to=rail?endLeft:endRight;
            var middle=Valley.Dock(from)*.5f+Valley.Dock(to)*.5f+new System.Numerics.Vector3(rail?.72f:-1.6f,0,0);
            if(Land.BuildRoute(from,to,rail,[new(middle)],8) is string issue)throw new InvalidOperationException(issue);
        }
        Walker.Give(CoalPiece);
        if(Walker.RefuelTrain(Land,Land.Outbound(left)!,CoalPiece) is {} error)throw new InvalidOperationException(error);
        Walker.Slots=[CopperIngot,Funnel,Hopper,ItemFilter,Splitter,PoweredGrinder,MechanicalArm,ProgramBlock,Hatchet];
        Walker.ExtraSlots[1]=[CoveredRun,FreightRail,Tile.Chest,Axle,DriveBelt,RawCopper,IronIngot,BuilderHammer,Tile.Pick];
        Walker.Feet=At(0,6,0).Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Yaw=0;Walker.Pitch=-.06f;Walker.Selected=9;
        Land.DriveAt(wheel)!.Brake(false);
    }
}
