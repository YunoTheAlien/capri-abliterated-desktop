using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    readonly bool stationTest,millTest,beltTest,cargoTest,factoryTest,villageTest;

    // Only seed a new StationTest profile. Orders, inventory and world input
    // then use Riverside's normal survival paths, including saving and loading.
    void PrepareStations(){
        Cell start=Cell.At(Walker.Feet);
        Walker.Feet=start.Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Pitch=-.36f;Walker.Yaw=0;
        StockStations();
        Walker.ExtraSlots[0]=[Berries,StarShard,Glass,CopperWire,MagiChip,SolderIron,SmithHammer,StoneChisel,IronChisel];
        Walker.Selected=0;
        if(villageTest){PrepareVillage(start);return;}
        if(factoryTest){PrepareFactory(start);return;}
        if(cargoTest){PrepareCargo(start);return;}
        if(beltTest){PrepareBeltWorkshop(start);return;}
        for(int x=-4;x<=4;x++)for(int z=-4;z<=4;z++){
            var at=start+new Cell(x,0,z);
            for(int y=0;y<=5;y++)Land.Set(at+new Cell(0,y,0),Air);
            Land.Set(at+new Cell(0,-1,0),Math.Abs(x)==4 || Math.Abs(z)==4?Planks:Flagstone);
        }
        Land.Set(start+new Cell(-2,0,-3),Anvil);
        Land.Set(start+new Cell(0,0,-3),Forge);
        Land.Set(start+new Cell(2,0,-3),Oven);
        Land.Set(start+new Cell(-3,0,-1),Spot);
        Land.Set(start+new Cell(-3,0,1),HandStone);
        Land.Set(start+new Cell(2,0,3),Table);
        Land.Set(start+new Cell(0,0,3),EtchingTank);
        Land.Set(start+new Cell(-2,0,3),SolderBench);
        Land.Set(start+new Cell(3,0,0),Tile.Chest);
        if(millTest){
            for(int x=-9;x<=9;x++)for(int z=-14;z<=-5;z++){
                for(int y=0;y<=7;y++)Land.Set(start+new Cell(x,y,z),Air);
                Land.Set(start+new Cell(x,-1,z),Planks);
            }
            void Install(int x,int y,int z,Tile kind)=>InstallWheel(start+new Cell(x,y,z),kind);
            Install(-4,2,-13,Wheel5);
            Install(4,3,-13,Wheel7);
            Install(-4,0,-3,Wheel3);
            Land.Set(start+new Cell(-2,0,-3),TripHammer);
            Land.Set(start+new Cell(-3,0,2),Anvil);
            foreach(int x in new[]{-4,-3,-2,-1})
                Land.Set(start+new Cell(x,0,-4),x==-3?WoodGear:IronGear);
            Land.Set(start+new Cell(-1,0,-3),DoubleBellows);
            Land.Set(start+new Cell(1,0,-3),GearMould);
            Walker.Yaw=-.39f;
            Walker.Slots=[Crucible,Tongs,SandMould,WoodGear,IronGear,BuilderHammer,Hatchet,Axle,CopperIngot];
            Walker.Equip(Crucible);
        }
    }

    void InstallWheel(Cell wheel,Tile kind){
        int r=Valley.WheelRadius(kind);
        foreach(var cell in Valley.Sweep(wheel,kind))Land.Set(cell,Air);
        for(int dx=-r;dx<=r;dx++)for(int dz=0;dz<=(r>1?1:0);dz++)
            Land.Set(wheel+new Cell(dx,-r-1,dz),Water);
        Land.Set(wheel,kind);
        var d=Land.DriveAt(wheel)!;
        d.Fit(GearWork.Wood,new(){[GearWork.Wood]=1});
        d.Fit(GearWork.Iron,new(){[GearWork.Iron]=1});
        d.Clutch(true);
    }

    // Two independent drops from the same head shaft. The first run starts
    // braked with paid orders, so all four stations can be watched together.
    void PrepareBeltWorkshop(Cell start){
        Cell At(int x,int y,int z)=>start+new Cell(x,y,z);
        for(int x=-12;x<=12;x++)for(int z=-11;z<=12;z++){
            for(int y=0;y<=8;y++)Land.Set(At(x,y,z),Air);
            Land.Set(At(x,-1,z),z is -2 or -3 or -4 && Math.Abs(x)>=3?Flagstone:Planks);
        }
        Land.Set(At(8,0,3),Table);
        Land.Set(At(9,0,3),Anvil);
        Land.Set(At(10,0,3),Tile.Chest);
        var wheel=At(0,3,-9);
        InstallWheel(wheel,Wheel7);
        void Link(Cell from,Cell to){
            Land.Set(from,Axle);Land.Set(to,Axle);
            if(Land.FitBelt(from,to) is string issue)throw new InvalidOperationException(issue);
        }
        foreach(int side in new[]{-1,1}){
            int x=5*side,z=side<0?-7:-6;
            Link(At(0,3,z),At(x,3,z));
            if(z==-7)Land.Set(At(x,3,-6),Axle);
            Link(At(x,3,-5),At(x,0,-5));
            for(int dx=side<0?-10:3;dx<=(side<0?-5:8);dx++)
                Land.Set(At(dx,0,-4),dx%2==0?IronGear:WoodGear);
            for(int y=0;y<=3;y++)Land.Set(At(x,y,-8),Log);
            if(side>0)Land.Set(At(x,3,-7),Log);
        }
        var motor=Land.DriveAt(wheel)!;
        motor.Brake(false);
        Walker.Pitch=-.55f;
        foreach(int x in new[]{-10,-6,3,7}){
            Land.Set(At(x,0,-3),TripHammer);
            Land.Set(At(x+1,0,-3),DoubleBellows);
            Land.Set(At(x+2,0,-3),Forge);
            Land.Set(At(x+3,0,-3),GearMould);
            void Load(int dx,Tile item){
                Walker.Feet=At(x+dx,0,-1).Centre-new System.Numerics.Vector3(0,.5f,0);
                if(!Walker.CraftAt(Land,item,1))throw new InvalidOperationException("Cannot start "+item);
            }
            Load(0,CopperWire);Load(2,HotCrucible);
        }
        motor.Brake(true);
        Walker.Feet=At(0,0,10).Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Pitch=.04f;
        Walker.Slots=[DriveBelt,Axle,WoodGear,IronGear,Hatchet,BuilderHammer,Tongs,SandMould,CopperIngot];
        Walker.Selected=9;
    }

    void PrepareCargo(Cell start){
        Cell At(int x,int y,int z)=>start+new Cell(x,y,z);
        for(int x=-9;x<=9;x++)for(int z=-9;z<=8;z++){
            for(int y=0;y<=6;y++)Land.Set(At(x,y,z),Air);
            Land.Set(At(x,-1,z),z is -3 or -4?Flagstone:Planks);
        }
        InstallWheel(At(0,1,-6),Wheel3);
        Land.Set(At(0,1,-5),Axle);
        foreach(int x in new[]{-6,6}){
            int z=x<0?-4:-3;
            foreach(int end in new[]{0,x}){
                Land.Set(At(end,0,z),Log);
                Land.Set(At(end,1,z),Axle);
            }
            if(Land.FitBelt(At(0,1,z),At(x,1,z)) is string error)throw new InvalidOperationException(error);
        }
        Land.Set(At(-7,0,1),Table);Land.Set(At(7,0,1),Tile.Chest);
        Walker.Slots=[CopperIngot,IronIngot,WoodGear,IronGear,Hatchet,BuilderHammer,DriveBelt,Axle,Crucible];
        Walker.Feet=At(6,0,0).Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Pitch=0;
        if(Land.AimBelt(Walker) is not {} port || !Walker.ChangeCover(Land,port))
            throw new InvalidOperationException("Missing belt input");
        Walker.Feet=At(0,0,5).Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Selected=9;
    }

    void StockStations(){
        if(villageTest){Stock(Ward,4);Stock(Log,256);Stock(Pebble,256);Stock(Tile.Chest,4);Stock(Hatchet,1);}
        if(factoryTest)foreach(var t in new[]{Funnel,Hopper,PoweredGrinder,Splitter,ItemFilter,MechanicalArm,ProgramBlock,
            CoveredRun,FreightRail,Tile.Chest,Tile.Pick})Stock(t,8);
        if(beltTest)Stock(Crucible,4);
        // Leave circuit intermediates and finished boards to the player.
        // Refill missing supplies without resetting existing hotbars.
        if(millTest)foreach(var part in new[]{Clutch,Axle,DriveBelt,Rivets,CopperIngot,IronGear,Hatchet})Stock(part,8);
        void Stock(Tile t,int target){
            int extra=target-Walker.Bag.GetValueOrDefault(t);
            if(extra>0)Walker.Give(t,extra);
        }
        foreach(var t in new[]{RawCopper,CoalPiece,Crucible,IronIngot,Tongs,WoodGear,SandMould,BuilderHammer,WoodWheel,
            Berries,StarShard,Glass,CopperWire,MagiChip,SolderIron,SmithHammer,StoneChisel,IronChisel,
            Planks,Stick,Clay,Flint,RawIron,Sand,Cobble,Flagstone,ChipCore,Log,Bark,Pebble,Brick,Gem,Steel})
            Stock(t,WorkshopRecipes.Tool(t) || t==BuilderHammer?1:64);
    }
}
