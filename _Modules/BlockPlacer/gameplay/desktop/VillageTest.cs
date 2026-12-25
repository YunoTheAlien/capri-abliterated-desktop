using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    static readonly bool TownTames=Environment.GetCommandLineArgs().Contains("--town-tames");
    void PrepareVillage(Cell start){
        Cell At(int x,int z,int y=0)=>start+new Cell(x,y,z);
        var players=journey!.Players;
        Walker.Feet=At(0,11).Centre-new System.Numerics.Vector3(0,.5f,0);
        Walker.Yaw=0;Walker.Pitch=.23f;
        Walker.Slots=[BuilderHammer,Ward,Log,Pebble,Tile.Chest,Hatchet,Planks,Brick,Tile.Air];
        for(int x=-21;x<=21;x++)for(int z=-26;z<=11;z++){
            if(z<-11 && Math.Abs(x) is 7 or 8)continue;
            for(int y=0;y<14;y++)if(Land.Block(At(x,z,y))!=Air)Land.Set(At(x,z,y),Air);
            var floor=z is 2 or 3 || Math.Abs(x)%15==0 && z>0?Flagstone:Grass;
            if(floor!=Land.Block(At(x,z,-1)))Land.Set(At(x,z,-1),floor);
            if(z is 1 or 4 && Math.Abs(x)%15 is 4 or 5 or 6)Land.Set(At(x,z),x%2==0?Flower:Tuft);
        }
        // Keep the second player outside the work area on a fresh two-seat save.
        foreach(var p in players)if(p!=Walker)p.Feet=At(1,8).Centre-new System.Numerics.Vector3(0,.5f,0);
        VillageLot Build(int x,int plan,int style,int level){
            if(Land.StartLot(At(x,0),new(){Design=plan,Style=style,Level=level},players,true) is string issue)
                throw new InvalidOperationException(issue);
            var lot=Land.Lots.Last();
            for(int i=0;i<200 && lot.Phase!=BuildPhase.Open;i++)Land.AdvanceVillage(100,players);
            if(lot.Phase!=BuildPhase.Open)throw new InvalidOperationException("Village site blocked");
            lot.Pickup=true;return lot;
        }
        var hall=Build(0,5,0,2);var barn=Build(-15,1,0,1);var cottage=Build(15,0,0,2);
        // Keep the original single-village trial unchanged.
        if(TownTames || Environment.GetCommandLineArgs().Contains("--village-claims")){
            // Past the cottage's 50-block village area, so the farm founds a village of its own.
            for(int x=89;x<=103;x++)for(int z=-11;z<=3;z++){
                for(int y=0;y<14;y++)if(Land.Block(At(x,z,y))!=Air)Land.Set(At(x,z,y),Air);
                Land.Set(At(x,z,-1),Grass);
            }
            var farm=Build(96,1,2,1);
            Land.Recruit(farm,Land.Visitor(farm,1));
        }
        foreach(var (site,job) in new[]{(hall,10),(hall,7),(barn,1),(cottage,4),(cottage,2)})
            Land.Recruit(site,Land.Visitor(site,job));
        hall.Grow=true;
        var store=Land.Contents(hall.Store)!;store[Log]=40;store[Pebble]=32;
        Land.NameChest(hall.Store,"Town stock");
        Land.Contents(barn.Store)![Wheat]=16;
        Land.Set(At(7,4),Ward);Land.WardAt(At(7,4))!.Radius=2;
        if(!TownTames)return;
        Walker.Pitch=-.06f;
        Walker.Selected=9;
        void Pet(Species kind,string name,CoatPalette coat,Cell? spot=null)=>
            Land.Animals.AddStarterTame(Seat,kind,name,coat,spot??Cell.At(Walker.Feet),stored:spot==null);
        Pet(Species.Fox,"Rusty",CoatPalette.Warm,At(-1,7));
        Pet(Species.Ferret,"Bean",CoatPalette.Pearl,At(2,6));
        Pet(Species.Duck,"Puddle",CoatPalette.Original,At(-3,5));
        Pet(Species.Rabbit,"Willow",CoatPalette.Muted,At(0,5));
        Pet(Species.Fox,"Slate",CoatPalette.Cool);
        Pet(Species.Squirrel,"Hazel",CoatPalette.Warm);
        Pet(Species.Chicken,"Pip",CoatPalette.Original);
        Pet(Species.Crab,"Pebble",CoatPalette.Pearl);
        Pet(Species.Raptor,"Ash",CoatPalette.Muted);
        foreach(var food in Land.Animals.Tames(Seat).SelectMany(a=>new[]{
            AnimalFood.Meal(a.Kind,false),AnimalFood.Treat(a.Kind,false)}).Distinct())Walker.Give(food,6);
    }
}
