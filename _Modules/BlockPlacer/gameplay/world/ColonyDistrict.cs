using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class ColonyLayout
{
    // All local plans face south. The builder adds the service strip at +Z.
    // Loose furnishings are real Joiner's Bench items, free to move or replace.
    void Fit(int x,int y,int z,Tile oak,int turns=0){
        var kind=(Tile)((int)oak+family);
        var at=At(x,y,z);
        if(cells.TryGetValue(at,out var old) && old.Tile!=Air)
            throw new InvalidDataException($"Occupied {at} for {kind} by {old.Tile}");
        cells[at]=new(kind,ColonyBlocks.Shape(kind,turns));
    }
    void Open(int x,int y,int z){
        for(int k=y;k<y+3;k++)cells.Remove(At(x,k,z));
    }
    void Kitchen(int x,int z){
        // Tall pantry, hob, two prep surfaces and a real stock chest.
        Fit(x,0,z,DecorOakCabinet);Fit(x,1,z,DecorOakCabinet);
        Fit(x+1,0,z,DecorOakCabinet);Fit(x+1,1,z,DecorOakDresser);
        Native(x+2,0,z,Oven);Put(x+2,2,z,"underL");
        Fit(x+3,0,z,DecorOakCabinet);Fit(x+3,1,z,DecorOakDresser);
        Native(x+4,0,z,Chest);
    }
    void Bed(int x,int z,int y=4){
        for(int u=0;u<2;u++){
            Fit(x+u,y,z,DecorOakBed);Fit(x+u,y,z+1,DecorOakBed,2);
        }
        Fit(x+2,y,z,DecorOakCabinet);Put(x+2,y+2,z,"light");
    }
    void Supper(int x,int z){
        Fit(x,0,z,DecorOakTable);Fit(x,0,z-1,DecorOakTable);
        foreach(int s in new[]{-1,1})Fit(x+s,0,z-1,DecorOakSeat);
        Put(x,2,z,"light");
    }
    void Dwelling(int id){
        // The public spine stays three cells wide. Two parallel treads
        // lead off the sitting room, with clear landings on both floors.
        int back=id==2?-17:-16;
        House(0,6,back,-5,2,roof:false,gallery:family==1);
        for(int x=-1;x<=1;x++){
            Open(x,0,-5);Open(x,0,-4);
            if(family==1)Open(x,4,-5);
        }
        Band(-1,1,-1,-4,0,"B");
        for(int i=0;i<4;i++){
            int z=back+5-i;
            cells.Remove(At(-4,3,z));Put(-4,i,z,"step");
            Put(-3,4,z,"railZ");
        }
        // Across the back wall of the main room, next to the dining table.
        Kitchen(1,back+1);Supper(3,-10);
        for(int x=-5;x<=-3;x++)Fit(x,0,-7,DecorOakSofa,2);
        Fit(-4,0,-9,DecorOakTable);Fit(-3,0,-9,DecorOakRunner);
        Post(-2,back+1,0,1,"bookcase");Post(-1,back+1,0,1,"bookcase");
        Bed(2,back+2);
        for(int z=back+1;z<=-7;z++)if(z!=back+5 && z!=back+6){
            Put(1,4,z,"E");Post(1,z,5,6,"lattice");
        }
        Fit(-2,4,-7,DecorOakTable);Fit(-3,4,-7,DecorOakSeat);
        Post(-2,-6,4,5,"bookcase");
        Native(5,4,-7,Chest);
        foreach(int side in new[]{-1,1})for(int y=1;y<=2;y++)
            Put(side*4,y,-4,"lattice");
        if(family==0){
            LongRoof(0,6,back,-5,8);Porch(0,3,-5,3,false);Gable(0,2,-5,-2,4);
            Stack(0,back+1,11);
        }else if(family==1){
            Gable(0,6,back,-5,8);Porch(0,5,-5,4,true);
            Dormer(0,6,-11,8);
        }else{
            Hipped(0,-11,7,8);Porch(0,4,-5,3,false);
            foreach(int s in new[]{-1,1}){
                Put(s*7,9,-4,"ridge");Put(s*7,10,-4,"pole");
            }
            Band(-1,1,4,-2,-2,"cloth");
        }
        if(id==4){
            Garden(9,-5);Garden(-9,-5);
            for(int x=7;x<=11;x++)Put(x,0,-12,"rail");
            return;
        }
        // Shared wall with a projecting studio or a recessed courtyard wing.
        int front=id==2?-2:-7;
        House(9,3,-15,front,1,roof:false);LongRoof(9,3,-15,front,4);
        for(int z=-12;z<=-10;z++)Open(6,0,z);
        if(id==2){
            Native(8,0,-14,JoinerBench);Native(11,0,-14,Chest);
            Fit(9,0,-14,DecorOakCabinet);Fit(10,0,-14,DecorOakCabinet);
            Band(8,10,1,-14,-14,"bookcase");
            Fit(11,0,-7,DecorOakTable,1);Fit(11,0,-8,DecorOakTable,1);
            Band(8,10,-1,-1,0,"B");
        }else{
            Post(8,-14,0,1,"bookcase");Post(9,-14,0,1,"bookcase");
            Fit(10,0,-14,DecorOakCabinet);Fit(10,1,-14,DecorOakDresser);
            Fit(9,0,-10,DecorOakTable);Fit(10,0,-10,DecorOakSeat);
            Garden(11,-2);Band(8,9,-1,-6,-1,"B");
        }
    }

    void PowerForge(){
        // Forging and customer service share an apron. The wheel sits
        // parallel to the rear wall, never in the public approach.
        House(-4,4,-14,-5,2);Porch(-4,3,-5,3,false);
        House(5,4,-13,-4,1,true,roof:false);LongRoof(5,4,-13,-4,4);
        Band(-5,6,-1,-3,0,"B");
        for(int z=-9;z<=-8;z++){Open(0,0,z);Open(1,0,z);Band(0,1,3,z,z,"D");}
        Bed(-5,-12);
        Fit(-6,0,-12,DecorOakCabinet);Fit(-5,0,-12,DecorOakCabinet);
        Native(-3,0,-12,Chest);Native(-2,0,-12,Table);
        Fit(-2,0,-7,DecorOakTable);Fit(-2,0,-8,DecorOakTable);
        Stack(3,-11,11);Native(3,0,-10,Forge);
        foreach(int x in new[]{2,4})Post(x,-10,0,2,"brick");
        Band(2,4,3,-10,-10,"C");Put(3,2,-10,"M");
        Native(4,0,-6,Anvil);Native(7,0,-6,HandStone);
        Fit(8,0,-9,DecorOakCabinet,1);Fit(8,0,-8,DecorOakCabinet,1);
        Native(8,0,-10,Chest);
        Basin(3,9,-16,-14);
        Native(6,1,-14,Wheel3);
        Native(6,1,-13,Axle);Native(6,1,-12,Axle);
        Native(6,1,-11,TripHammer);Put(6,0,-11,"C");
        Band(5,7,3,-11,-11,"D");Post(7,-11,0,2,"pole");
        Put(6,2,-5,"light");
    }
    void StoneYard(){
        // Everything above the existing surface. This is a dressing yard,
        // with a separate hoist and intact haul lane, not an excavation.
        House(-6,3,-13,-6,1,true,roof:false);LongRoof(-6,3,-13,-6,4);
        Native(-7,0,-11,Stonecutter);Native(-4,0,-12,Chest);
        Fit(-6,0,-12,DecorOakCabinet);Fit(-5,0,-12,DecorOakCabinet);
        Band(-8,-6,0,-8,-8,"cap");Put(-5,0,-8,"crate");
        Hoist(5,-6,6);
        for(int z=-15;z<=-10;z++)for(int x=-2;x<=9;x++){
            int rise=(-z-10)/2+(x>5?1:0)+(x+z*3+39)%3/2;
            if((x==0 || x==1) && z>=-12)continue;
            Post(x,z,0,rise,(x+z)%3==0?"A":"B");
            if(z==-15 && x%3!=1)Put(x,rise+1,z,"O");
        }
        for(int z=-11;z<=-3;z+=2){
            foreach(int x in new[]{-1,2})Put(x,0,z,"cap");
        }
        Band(4,7,0,-4,-3,"cap");Band(5,7,1,-4,-4,"cap");
        for(int x=-9;x<=-5;x++)Put(x,0,-2,"peg");
    }

    void Drift(){
        // Head room follows the rake. After the eighth tread the drift
        // continues under the rear wall, with a flat turning bay at its end.
        for(int z=-17;z<=-14;z++){
            for(int x=-2;x<=2;x++){
                Put(x,-9,z,"B");
                for(int y=-8;y<=-5;y++)Native(x,y,z,Air);
                if(Math.Abs(x)==2)Post(x,z,-8,-5,z%2==0?"D":"brick");
            }
            Band(-2,2,-5,z,z,"D");
        }
        foreach(int z in new[]{-6,-9,-12,-15}){
            int y=-Math.Min(8,-z-2);
            Band(-2,2,y+5,z,z,"D");Put(2,y+3,z,"light");
        }
        Band(-1,1,-3,-13,-12,"G");
        Band(-1,1,-1,-13,-10,"G");
        Band(-6,-4,0,-4,-3,"crate");Put(-5,1,-4,"crate");
        Hoist(-7,-8,6);
    }
    void Counter(int x,int z,int n){
        for(int i=0;i<n;i++)Fit(x+i,0,z,DecorOakCabinet);
        Fit(x,1,z,DecorOakDresser);
    }
    void DistrictPlot(int id){
        switch(id){
            case 30:TrainingCourt();return;
            case 31:TrainerYard();return;
            case 0:case 2:case 4:Dwelling(id);return;
            case 6:PowerForge();return;
            case 8:
                StoneYard();
                foreach(var p in cells.Keys.Where(k=>k.Y<0).ToArray())cells.Remove(p);
                return;
        }
        StylePlot(id);
        switch(id){
            case 1:Counter(-2,-12,5);Bed(1,-11);break;
            case 3:Counter(-2,-14,4);Native(4,0,-14,Chest);break;
            case 5:Counter(-5,-13,4);Native(-7,0,-10,JoinerBench);break;
            case 7:Band(-3,3,-1,-8,-7,"B");StreetLight(-5,-5);break;
            case 9:Counter(-4,-12,4);Fit(5,0,-5,DecorOakSeat);break;
            case 10:Bed(0,-13);Counter(0,-13,3);break;
            case 11:
                // Open all three stalls to the square. Leave a through
                // route on either side of the shared table.
                Open(-2,0,-5);Open(2,0,-5);Open(2,0,-11);
                Open(0,0,-7);Open(0,3,-7);Open(1,3,-7);
                StreetLight(-4,-1);Supper(0,-6);break;
            case 12:
                Kitchen(-5,-13);Supper(-2,-9);Bed(4,-12);Bed(-4,-12);
                foreach(int x in new[]{-2,-1}){Open(x,0,-6);Open(x,0,-5);}
                // Cross the east wing in front of its stair. A guest entering
                // through the side door can join the table without crossing the host.
                foreach(int h in new[]{0,4})foreach(int z in new[]{-8,-7})Open(2,h,z);
                break;
            case 13:Drift();break;
            case 14:Counter(0,-14,4);Bed(1,-12);break;
            case 15:Counter(-3,-11,4);Bed(-3,-7,0);break;
            case 16:Counter(-3,-15,5);Native(3,0,-13,JoinerBench);break;
            case 17:Bed(0,-12);Counter(-1,-13,4);break;
            case 18:Bed(-4,-11);Counter(-4,-12,4);break;
            case 19:Counter(-2,-13,4);Fit(2,0,-9,DecorOakTable);break;
            case 20:
                foreach(int x in new[]{-7,7})Counter(x-1,-9,3);
                for(int z=-12;z<=-8;z++)foreach(int x in new[]{-2,2})Fit(x,0,z,DecorOakSeat,x<0?3:1);
                break;
            case 21:Counter(-4,-12,5);Native(1,0,-10,Chest);Open(3,0,-4);break;
            case 22:Counter(-2,-13,5);Bed(-2,-11);Bed(1,-11);break;
            case 23:Counter(-1,-10,3);break;
            case 24:
                foreach(int x in new[]{-2,2})for(int z=-14;z<=-9;z++)cells.Remove(At(x,4,z));
                Bed(-2,-14);Bed(1,-14);break;
            case 25:Bed(-3,-14);Counter(-3,-15,5);break;
            case 26:Counter(-6,-13,4);Open(0,0,-8);break;
            case 27:Counter(-2,-14,4);break;
            case 28:
                foreach(int x in new[]{-2,2})foreach(int z in new[]{-7,-9})Fit(x,0,z,DecorOakSeat,z==-7?2:0);
                break;
            case 29:Counter(-1,-13,4);Bed(-1,-11);break;
        }
    }
}
