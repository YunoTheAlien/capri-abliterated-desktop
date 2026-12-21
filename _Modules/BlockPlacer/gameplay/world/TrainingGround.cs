using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public enum DrillOrder { Mixed,Sword,Magic }

public sealed partial class ColonyLayout
{
    // Local Z is three blocks behind the letterbox. Keep the centre lane
    // open all the way through the two firing lines into the covered hall.
    void TrainingCourt(){
        House(0,5,-16,-11,1,open:true,roof:false);
        if(family==1){
            LongRoof(0,5,-16,-11,4);
            Porch(0,5,-11,2,false);
        }else{
            Gable(0,5,-16,-11,4);
            if(family==2)Dormer(0,5,-13,4);
        }
        Band(-5,5,-1,-10,0,"A");
        Band(-1,1,-1,-10,0,"G");
        foreach(int s in new[]{-1,1}){
            int lane=s*3;
            Band(lane-1,lane+1,-1,-7,-3,"G");
            Band(lane-1,lane+1,-1,-5,-5,"B");
            // Freestanding target with a straw backstop and a shielded lamp.
            Band(lane-1,lane+1,0,-9,-9,"Q");
            Put(lane,0,-8,"pole");Put(lane,1,-8,"target");
            Put(lane,1,-9,"Q");Put(lane,2,-9,"light");
            foreach(int edge in new[]{lane-1,lane+1})Post(edge,-9,1,2,"pole");
            Band(lane-1,lane+1,3,-9,-9,"D");
            Band(s*6,s*6,0,-12,-1,"railZ");
            foreach(int z in new[]{-12,-8,-4,-1}){
                Put(s*6,0,z,"brick");Put(s*6,1,z,"cap");
            }
            // Paired pennants frame the yard from the main road.
            int gate=s*5;
            Band(Math.Min(s*2,gate),Math.Max(s*2,gate),0,0,0,"rail");
            Put(gate,0,0,"C");Post(gate,0,1,5,"pole");
            var beam=ColonyBlocks.Design(new("elbow",family)).Parts;
            var top=beam[0] with{Centre=beam[0].Centre with{Y=13.5f/16}};
            cells[At(gate,3,0)]=new(CustomBlock,new([..beam,top]));
            cells[At(gate-s,3,0)]=new(CustomBlock,ColonyBlocks.Design(new("hook",family,s>0?2:0)));
            Put(gate-s,2,0,"light");
            Put(gate,6,0,"elbow");
            // The crossarm meets the post and carries a two-block standard.
            Put(gate+s,6,0,"elbow");
            var cloth=ColonyBlocks.Design(new("cloth",family)).Parts;
            var crest=cloth[1] with{Centre=new(.5f,.54f,.59375f),Size=new(.16f,.7f,.0625f)};
            var guard=crest with{Centre=new(.5f,.3f,.6f),Size=new(.54f,.12f,.075f)};
            cells[At(gate+s,5,0)]=new(CustomBlock,new([cloth[0],crest,guard]));
            Put(gate+s,4,0,"cloth");
            Put(s*4,0,-15,"crate");Put(s*4,1,-15,"crate");
            Put(s*3,0,-15,"bookcase");
        }
        Native(-2,0,-14,Anvil);Native(2,0,-14,Chest);
    }
}

public sealed partial class Valley
{
    static bool TrainingGuard(VillageLot lot,Tenant person)=>person.Job==12 && lot.Parcel.Design==VillagePlan.TrainingGround;
    static Cell DrillSpot(VillageLot lot,Tenant person)=>lot.Front+new Cell(lot.Staff.IndexOf(person)==0?-3:3,0,-9);

    // Check the front approach, turn into the assigned lane and stop two
    // squares short of the target. Only an occupied shift earns experience.
    public DrillOrder? DrillAt(VillageLot lot,Tenant person){
        if(!TrainingGuard(lot,person) || lot.Phase!=BuildPhase.Open || Sheltering(lot) || person.Call!=null ||
           !lot.Staff.Any(t=>ReferenceEquals(t,person)) || Visiting(lot,person)!=null)return null;
        int id=person.Look+1;
        var p=DrillSpot(lot,person);
        int side=Math.Sign(p.X-lot.Front.X);
        var target=p+new Cell(0,1,-2);
        if(Animals.Occupied(p) || Animals.Occupied(p+new Cell(0,0,-1)))return null;
        if(Warded(lot.Store,1,id) || Warded(target,1,id) || !BenchClear(lot) || WorkWarded(lot,id) ||
           Block(target)!=CustomBlock || !Equals(DesignAt(target),lot.Parcel.Plan.Shapes[Relative(target,lot.Front)]))return null;
        for(int z=0;z>=-5;z--)if(!StreetLanding(lot.Front+new Cell(0,0,z),id))return null;
        for(int x=1;x<=3;x++)if(!StreetLanding(lot.Front+new Cell(side*x,0,-5),id))return null;
        for(int z=-6;z>=-10;z--)if(!StreetLanding(lot.Front+new Cell(side*3,0,z),id))return null;
        if(lot.Training!=DrillOrder.Mixed)return lot.Training;
        return person.SwordDrills==person.SpellDrills?side<0?DrillOrder.Sword:DrillOrder.Magic:
            person.SwordDrills<person.SpellDrills?DrillOrder.Sword:DrillOrder.Magic;
    }
    bool TrainGuard(VillageLot lot,Tenant person,ExplorerState[] players){
        if(ActiveDrill(lot,person,players) is not {} order)return false;
        if(order==DrillOrder.Sword){
            if(person.SwordDrills>=Tenant.DrillLimit)return false;
            person.SwordDrills++;
        }else{
            if(person.SpellDrills>=Tenant.DrillLimit)return false;
            person.SpellDrills++;
        }
        return true;
    }
}
