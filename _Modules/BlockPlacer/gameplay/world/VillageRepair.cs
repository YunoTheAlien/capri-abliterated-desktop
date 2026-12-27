using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

// A village building is blocks, never one object: built block by block and taken
// apart block by block. A block broken out of an open building comes back whole
// and counts as damage; residents put it back once every player has walked away,
// paying the village's own stores (todo 146).
// The sign pauses repairs on one plot. Only blocks removed while editing
// become intentional openings. Prior damage still needs materials after Save.
public sealed partial class Valley
{
    public const int RepairGap=8,RepairWait=10000;
    public bool CanEditBuilding(VillageLot lot,int seat)=>seat is 0 or 1 && Lot(lot.Front)==lot &&
        lot.Phase==BuildPhase.Open && Joinable(VillageOf(lot),seat);
    public bool EditBuilding(VillageLot lot,int seat,bool edit){
        if(!CanEditBuilding(lot,seat) || lot.Editing==edit)return false;
        lot.Editing=edit;lot.Calm=0;
        if(!edit)lot.Openings.RemoveWhere(c=>Block(lot.Front+c)!=Air);
        return true;
    }
    // The piece a player gets back from an open building's cell, or null when the
    // cell is not one of its blocks. A shaped piece returns its finish block.
    public Tile? VillagePiece(Cell at){
        if(Lot(at) is not {Phase:BuildPhase.Open} lot || Block(at) is Air or Water)return null;
        var plan=lot.Parcel.Plan;var local=Relative(at,lot.Front);
        if(!plan.Blocks.TryGetValue(local,out var kind) || kind!=Block(at))return null;
        if(kind!=CustomBlock && !plan.Shapes.ContainsKey(local))return kind;
        if(designs.TryGetValue(at,out var edge) && WorkplaceStone.Finished(edge))return DecorMasonry;
        if(edge!=null && WorkplaceStone.Marked(edge))return DecorOakPennant;
        return designs.TryGetValue(at,out var shape) && Enum.GetValues<Tile>().FirstOrDefault(t=>ColonyBlocks.Matches(t,shape)) is var finish && finish!=Air?finish:null;
    }
    public void Damaged(Cell at){
        if(Lot(at) is not {Phase:BuildPhase.Open} lot)return;
        var local=Relative(at,lot.Front);
        if(!lot.Parcel.Plan.Blocks.ContainsKey(local))return;
        if(lot.Editing){lot.Openings.Add(local);lot.Damage.Remove(local);}
        else{lot.Openings.Remove(local);lot.Damage.Add(local);}
        lot.Calm=0;
    }
    public int DamageOf(VillageLot lot){FindDamage(lot);return lot.Damage.Count;}
    // Saves keep the blocks, not the damage list: an open building finds its gaps
    // again the first time it is looked at after a load.
    void FindDamage(VillageLot lot){
        if(lot.DamageChecked)return;
        lot.DamageChecked=true;
        foreach(var step in lot.Parcel.Plan.Steps)if(!lot.Openings.Contains(step.Key) && Block(lot.Front+step.Key)==Air)lot.Damage.Add(step.Key);
    }
    bool PlayerNear(VillageLot lot,ExplorerState[] players){
        var plan=lot.Parcel.Plan;
        return players.Any(p=>{
            var c=Cell.At(p.Feet);
            return Math.Abs(c.X-lot.Front.X)<=plan.Radius+RepairGap && c.Z>=lot.Front.Z-plan.Depth-RepairGap && c.Z<=lot.Front.Z+RepairGap;
        });
    }
    bool Repair(VillageLot lot,ExplorerState[] players,ref int budget){
        if(lot.Editing)return false;
        FindDamage(lot);
        if(lot.Damage.Count==0)return false;
        if(PlayerNear(lot,players)){lot.Calm=0;return false;}
        if((lot.Calm+=100)<RepairWait)return false;
        var plan=lot.Parcel.Plan;bool changed=false;
        foreach(var local in lot.Damage.OrderBy(c=>c.Y).ThenBy(c=>c.Z).ThenBy(c=>c.X).ToArray()){
            if(budget<=0)break;
            var cell=lot.Front+local;
            // Whatever a player put in the gap stays; the building no longer wants it there.
            if(Block(cell)!=Air){lot.Damage.Remove(local);continue;}
            var kind=plan.Blocks[local];
            if(Wheel(kind) || Animals.Occupied(cell))continue;
            var shape=plan.Shapes.GetValueOrDefault(local);
            // With nothing in the stores the gap waits; couriers fill the stores as for any other need.
            if(!PayRepair(lot,kind,shape))break;
            if(shape!=null)SetDesign(cell,shape);
            else Set(cell,kind,shaftX:plan.Across.Contains(local));
            lot.Damage.Remove(local);budget--;changed=true;
        }
        return changed;
    }
    static bool GapIsStone(VillagePlan plan,Cell local)=>plan.Shapes.TryGetValue(local,out var shape)?ColonyBlocks.Stonework(shape):
        Items.Id(plan.Blocks[local]).Use=="stone";
    // The exact block when a store holds one, otherwise one unit of the material.
    bool PayRepair(VillageLot lot,Tile kind,BlockDesign? shape){
        bool stone=shape!=null?ColonyBlocks.Stonework(shape):Items.Id(kind).Use=="stone";
        foreach(var member in Members(VillageOf(lot)).Where(l=>l.Phase==BuildPhase.Open).OrderBy(l=>l!=lot)){
            if(Contents(member.Store) is not {} bin)continue;
            if(shape==null && bin.GetValueOrDefault(kind)>0){Debit(bin,kind,1);return true;}
            foreach(var unit in stone?RockStock:TimberStock)
                if(bin.GetValueOrDefault(unit)>0){Debit(bin,unit,1);return true;}
        }
        return false;
    }
}
