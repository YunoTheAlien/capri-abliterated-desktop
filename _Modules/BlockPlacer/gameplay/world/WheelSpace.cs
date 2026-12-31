using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Original one-cell drives remain valid in old worlds. New construction
    // starts at the bottom centre. The drive always connects at the hub.
    public static int WheelRadius(Tile t)=>t switch{Wheel3=>1,Wheel5=>2,Wheel7 or WindRotor=>3,MillRotor=>8,TowerRotor=>10,_=>0};
    public static bool Wind(Tile t)=>t is WindRotor or MillRotor or TowerRotor;
    public static bool Wheel(Tile t)=>Wind(t) || t is Watermill or Wheel3 or Wheel5 or Wheel7;
    readonly Dictionary<Cell,Cell> wheelCells=[];
    readonly Dictionary<Cell,Tile> wheelSizes=[];
    public Cell Hub(Cell p)=>wheelCells.GetValueOrDefault(p,p);
    readonly HashSet<Cell> eastWestShafts=[];
    public bool ShaftAlongX(Cell at)=>eastWestShafts.Contains(at);
    public static IEnumerable<Cell> Sweep(Cell hub,Tile kind,bool shaftX=false){
        int r=WheelRadius(kind);
        for(int z=0;z<=(r>1?1:0);z++)
        for(int y=-r;y<=r;y++)
        for(int x=-r;x<=r;x++){
            double dx=Math.Max(0,Math.Abs(x)-.5),dy=Math.Max(0,Math.Abs(y)-.5);
            if(dx*dx+dy*dy<=(r+.5)*(r+.5))yield return hub+(shaftX?new Cell(z,y,-x):new Cell(x,y,z));
        }
    }
    public bool WheelClear(Cell hub,Tile kind,ExplorerState? owner=null,ExplorerState? other=null,bool shaftX=false){
        return WheelSpaceFree(hub,kind,shaftX,[],owner,other);
    }
    bool WheelSpaceFree(Cell hub,Tile kind,bool shaftX,ExplorerState[] crew,ExplorerState? owner=null,ExplorerState? other=null){
        var plot=Lot(hub);
        bool assigned=plot?.Phase==BuildPhase.Building && plot.Parcel.Plan.Blocks.GetValueOrDefault(Relative(hub,plot.Front))==kind;
        foreach(var cell in Sweep(hub,kind,shaftX)){
            if(!Inside(cell) || InBelt(cell) || (Reserved(cell) && !(assigned && Lot(cell)==plot)) || OnTrack(cell) || Block(cell)!=Air || owner?.Touches(cell)==true ||
               other?.Touches(cell)==true || crew.Any(p=>p.Touches(cell)) || Animals.Occupied(cell))return false;
        }
        return true;
    }
    void ReserveWheel(Cell hub,Tile kind,bool shaftX){
        if(wheelSizes.TryGetValue(hub,out var old)){
            if(old==kind){
                if(shaftX!=ShaftAlongX(hub))throw new InvalidOperationException("Remove the wheel before turning it");
                return;
            }
            foreach(var cell in Sweep(hub,old,ShaftAlongX(hub)))wheelCells.Remove(cell);
            wheelSizes.Remove(hub);
        }
        if(WheelRadius(kind)==0)return;
        if(!WheelClear(hub,kind,shaftX:shaftX))throw new InvalidDataException("Blocked waterwheel");
        wheelSizes.Add(hub,kind);
        foreach(var cell in Sweep(hub,kind,shaftX))if(cell!=hub)wheelCells.Add(cell,hub);
    }
    public bool Wet(Cell wheel){
        int radius=WheelRadius(Block(wheel));
        bool alongX=ShaftAlongX(wheel);
        var bottom=wheel+new Cell(0,-radius,0);
        for(int z=0;z<=(radius>1?1:0);z++){
            var edge=bottom+(alongX?new Cell(z,0,0):new Cell(0,0,z));
            if(Block(edge+new Cell(0,-1,0))==Water)return true;
        }
        return alongX
            ?Block(wheel+new Cell(0,0,radius+1))==Water || Block(wheel+new Cell(0,0,-radius-1))==Water
            :Block(wheel+new Cell(radius+1,0,0))==Water || Block(wheel+new Cell(-radius-1,0,0))==Water;
    }
}
