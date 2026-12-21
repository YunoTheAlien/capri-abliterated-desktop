using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed record SiteCut(Cell Offset,Tile Before,Tile After);

public sealed partial class Valley
{
    internal static bool SoilCut(Tile t)=>t is Grass or Dirt or Sand or Gravel or Snow;
    static bool Brush(Tile t)=>t is Litter or Flower or Tuft or Rock or Branch or Flint;
    bool Touched(Cell at)=>changes.TryGetValue(at.Region,out var edits) && edits.ContainsKey(at);
    static Tile Recovered(Tile t)=>t switch{
        Grass=>Dirt,Stone=>Cobble,Gravel=>LooseGravel,Snow=>Snowball,Rock=>Pebble,Branch=>Stick,Tuft=>Fibre,_=>t
    };
    public static bool ValidSpoil(Tile t)=>t is Dirt or Sand or LooseGravel or Snowball or Pebble or Stick or Litter or Fibre or Flower or Flint or Cobble;
    static bool Base(Tile t)=>t is Grass or Dirt or Sand or Stone or Cobble or Planks or Brick or Flagstone or Gravel or Snow;
    // Plan in local coordinates. Only untouched natural cover and shallow
    // soil can be cut. Never mine a vein, cut a tree or overwrite an edit.
    string? SurveyGround(Cell at,Parcel parcel,ExplorerState[] players,List<SiteCut> grade,bool autonomous){
        var plan=parcel.Plan;
        bool quarry=parcel.Design is VillagePlan.Quarry or VillagePlan.District+8;
        if(!Inside(at) || !Inside(at+new Cell(plan.Radius,plan.Height,0)) ||
           !Inside(at+new Cell(-plan.Radius,-2,-plan.Depth)))return "Outside the valley";
        if(parcel.Contents.Any(b=>!Fits(plan,b.Offset) || b.Offset==VillagePlan.Store && b.Kind!=Chest))
            return "Saved furnishings need a different layout";
        foreach(var foot in Ground(at,plan)){
            if(Lot(foot)!=null)return "Overlaps another building";
            if(parcel.Design==VillagePlan.Mine && foot.Z<at.Z-6)continue;
            var baseCell=foot+new Cell(0,-1,0);
            var ground=Block(baseCell);
            if(!Base(ground)){
                if(plan.Tunnel.Contains(Relative(baseCell,at)) || quarry)return "Choose a level entrance";
                if(ground!=Air && !Brush(ground) || !Base(Block(baseCell+new Cell(0,-1,0))) ||
                   Touched(baseCell) || InBelt(baseCell) || OnTrack(baseCell) ||
                   Animals.Occupied(baseCell) || players.Any(p=>p.Touches(baseCell)))return "Find shallower, dry ground";
                grade.Add(new(Relative(baseCell,at),ground,Cobble));
            }else if(autonomous && ground is Cobble or Planks or Brick or Flagstone)return "Existing foundation";
            for(int y=plan.Height-1;y>=0;y--){
                var cell=foot+new Cell(0,y,0);
                if(InBelt(cell) || OnTrack(cell))return "Clear routes above the plot";
                if(players.Any(p=>p.Touches(cell)) || Animals.Occupied(cell))return "Someone is on the site";
                var kind=Block(cell);
                if(kind==Air)continue;
                if(quarry && !Brush(kind))return "Choose a level entrance";
                if(cell==at+VillagePlan.Mail || Touched(cell) || !(y<=1 && SoilCut(kind) || y<=2 && Brush(kind)))
                    return "Clear the mailbox, trees and placed blocks";
                grade.Add(new(Relative(cell,at),kind,Air));
            }
        }
        foreach(var offset in plan.Tunnel){
            var cell=at+offset;
            var kind=Block(cell);
            if(!Inside(cell) || Warded(cell) || InBelt(cell) || OnTrack(cell) || Animals.Occupied(cell) ||
                players.Any(p=>p.Touches(cell)) || Touched(cell) && kind!=Air ||
                kind is not (Air or Stone) && !SoilCut(kind))return "Blocked shaft · choose another site";
            var floor=offset+new Cell(0,-1,0);
            if(!plan.Tunnel.Contains(floor) && !Base(Block(at+floor)))return "Unstable shaft floor";
            if(kind!=Air)grade.Add(new(offset,kind,Air));
        }
        return grade.Count>GradeLimit(plan)?"Choose flatter ground":null;
    }
    static int GradeLimit(VillagePlan plan)=>plan.Styled?(plan.Radius*2+1)*(plan.Depth+1)*4+plan.Tunnel.Count:600;
    static bool ValidGrade(VillageLot lot){
        if(lot.Grade==null || lot.Graded<0 || lot.Graded>lot.Grade.Count || lot.Grade.Count>GradeLimit(lot.Parcel.Plan))return false;
        var seen=new HashSet<Cell>();
        foreach(var cut in lot.Grade){
            if(cut==null || !seen.Add(cut.Offset))return false;
            var p=cut.Offset;
            if(!(lot.Parcel.Plan.Contains(p with{Y=0}) || lot.Parcel.Plan.Tunnel.Contains(p)) || p==VillagePlan.Mail)return false;
            if(cut.After==Cobble){
                if(p.Y!=-1 || !(cut.Before==Air || Brush(cut.Before)))return false;
            }else if(p.Y<0){
                if(!lot.Parcel.Plan.Tunnel.Contains(p) || cut.After!=Air || !(SoilCut(cut.Before) || cut.Before==Stone))return false;
            }else if(cut.After!=Air || !(p.Y<=1 && SoilCut(cut.Before) || p.Y<=2 && Brush(cut.Before)))return false;
        }
        return true;
    }
    bool PrepareGround(VillageLot lot,ExplorerState[] players,ref int budget){
        bool changed=false;
        while(budget>0 && lot.Graded<lot.Grade.Count){
            var cut=lot.Grade[lot.Graded];var at=lot.Front+cut.Offset;
            if(Block(at)!=cut.Before || cut.Offset.Y<0 && Warded(at) || Animals.Occupied(at) || players.Any(p=>p.Touches(at)))break;
            if(cut.Before!=Air && !(lot.Parcel.Plan.RestoreGround && cut.Offset.Y<0)){
                var spoil=lot.Parcel.Spoil;var t=Recovered(cut.Before);
                spoil[t]=spoil.GetValueOrDefault(t)+1;
            }
            if(cut.After==Cobble)lot.Parcel.PaidStone--;
            Set(at,cut.After);lot.Graded++;budget--;changed=true;
        }
        return changed;
    }
    public bool TakeSpoil(VillageLot lot,ExplorerState player){
        var stock=lot.Parcel.Spoil;
        if(lot.Phase!=BuildPhase.Open || !lots.Contains(lot) || stock.Count==0 ||
            stock.Any(e=>player.Bag.GetValueOrDefault(e.Key)>100000000-e.Value))return false;
        foreach(var (kind,n) in stock)player.Give(kind,n);
        stock.Clear();return true;
    }
}
