using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class VillagePlan
{
    static Tile Boards(int style)=>style switch{1=>DecorBirchBoards,2=>DecorStarBoards,_=>DecorOakBoards};

    // Resolve the old footprints after stair openings, stacks and chimneys have
    // been cut. Wall continuity determines whether the glass runs along X or Z.
    void FinishTimber(Dictionary<Cell,Tile> blocks,int style){
        var boards=Boards(style);
        foreach(var (at,tile) in blocks.ToArray()){
            if(tile!=boards && tile is not (Planks or Shingle or ShopWindow or TimberFrame))continue;
            int Along(Cell d)=>(blocks.ContainsKey(at+d)?1:0)+(blocks.ContainsKey(at+new Cell(-d.X,0,-d.Z))?1:0);
            bool side=Along(new(0,0,1))>Along(new(1,0,0));
            var choice=tile switch{
                // Ground-level porch seats and stock racks are joinery, not walkable decks.
                Planks=>new ColonyChoice(at.Y==0?"E":"G",style),
                Shingle=>new(at.X<0?"slateL":"slateR",style),
                ShopWindow=>new(side?"side":"pane",style),
                TimberFrame when !side && at.X!=0 && at.Y>=3 && Math.Abs(at.X)%2==1 && at.Y%2==0 =>
                    new(at.X<0?"braceL":"braceR",style,at.Z < -Depth/2?2:0),
                TimberFrame=>new("H",style),
                _=>new("E",style)
            };
            blocks[at]=CustomBlock;
            Shapes[at]=ColonyBlocks.Design(choice);
        }
    }

    void StraightFlight(Dictionary<Cell,Tile> blocks,int style,int x,int z,int rise)=>
        Flight(blocks,style,rise,Enumerable.Range(x,rise).Select(i=>(i,z,1)));

    void CottageStair(Dictionary<Cell,Tile> blocks,int style)=>
        Flight(blocks,style,4,[(1,-3,0),(1,-4,-1),(0,-4,3),(-1,-4,3),(-2,-4,-1),(-2,-3,2)]);

    // One block of rise per pair of half steps. A negative turn is a level landing.
    void Flight(Dictionary<Cell,Tile> blocks,int style,int rise,IEnumerable<(int X,int Z,int Turn)> path){
        int y=0;
        foreach(var (x,z,turn) in path){
            if(y==rise)break;
            if(y+3>=rise-1)blocks.Remove(new(x,rise-1,z));
            if(turn<0)blocks[new(x,y-1,z)]=Planks;
            else{
                Cell step=new(x,y++,z);
                blocks[step]=CustomBlock;
                Shapes[step]=ColonyBlocks.Design(new("step",style,turn));
            }
        }
        if(y!=rise)throw new InvalidDataException("Incomplete stair flight");
    }

    // All plans look south. Keep the two worker lanes, centre aisle, service
    // chest and work table clear. The common constructor adds the table last.
    (int Radius,int Depth) ColonyHouse(int design,int level,Tile beam,Tile roof,Dictionary<Cell,Tile> blocks,bool access,int style,bool finish){
        int extra=level==3?1:0;
        Tile wall=level==1?(finish?Boards(style):Planks):TimberFrame;
        Tile foot=level==1?Cobble:Flagstone;
        void Set(int x,int y,int z,Tile t,string? slope=null){
            Cell at=new(x,y,z);
            if(finish && (t==roof || slope is "ridge" or "crossRidge")){
                blocks[at]=CustomBlock;
                Shapes[at]=ColonyBlocks.Design(slope=="crossRidge"?new("ridge",style,1):
                    ColonyBlocks.ForPlot(slope??"roofF",style));
            }else{
                blocks[at]=t;
                Shapes.Remove(at);
            }
        }
        void Pillar(int x,int z,int height){
            for(int y=0;y<height;y++)Set(x,y,z,y==0?foot:beam);
        }
        void Deck(int x1,int x2,int z1,int z2,int y,Tile t,string? slope=null){
            for(int x=x1;x<=x2;x++)for(int z=z1;z<=z2;z++)Set(x,y,z,t,slope);
        }
        void Room(int w,int d,int h,int front=-1){
            for(int x=-w;x<=w;x++)for(int z=-d;z<=front;z++){
                bool side=Math.Abs(x)==w,end=z==-d || z==front;
                if(!side && !end)continue;
                bool frame=side?end || z%3==0:Math.Abs(x)==2;
                for(int y=0;y<h;y++){
                    if(z==front && Math.Abs(x)<=1 && y<3)continue;
                    Tile t=y==0?foot:frame || y==h-1?beam:
                        (y==1 || y==2 && level>1) && (end || z%2==0)?ShopWindow:wall;
                    Set(x,y,z,t);
                }
            }
        }
        // Hipped roof with a short ridge, used on the hall, wings and towers.
        void Hip(int x1,int x2,int z1,int z2,int y){
            while(x1<=x2 && z1<=z2){
                bool ridge=x2-x1<2 || z2-z1<2;
                for(int x=x1;x<=x2;x++)for(int z=z1;z<=z2;z++)
                    if(x==x1 || x==x2 || z==z1 || z==z2){
                        string slope=x==x1?(z==z1?"nw":z==z2?"sw":"roofL"):
                            x==x2?(z==z1?"ne":z==z2?"se":"roofR"):z==z1?"roofB":"roofF";
                        Set(x,y,z,ridge?beam:roof,ridge?(x2-x1>z2-z1?"crossRidge":"ridge"):slope);
                    }
                x1++;x2--;z1++;z2--;y++;
            }
        }
        void Gable(int centre,int half,int back,int front,int y){
            for(int dx=-half;dx<=half;dx++){
                int top=y+half-Math.Abs(dx);
                int x=centre+dx;
                Deck(x,x,back,front,top,dx==0?beam:roof,dx==0?"ridge":dx<0?"slateL":"slateR");
                foreach(int z in new[]{back+1,front-1})for(int row=y;row<top;row++)
                    Set(x,row,z,dx==0 && row==y+1?ShopWindow:dx==0 || row==top-1?beam:wall);
            }
        }
        void Flue(int x,int z,int top){
            for(int y=0;y<top;y++)Set(x,y,z,y==top-2?foot:Brick);
            Set(x,top,z,Flagstone);
        }
        void Awning(int left,int right,int y){
            Pillar(left,0,y);Pillar(right,0,y);
            Deck(left,right,0,0,y,level>1?MarketShade:roof);
        }
        void Stack(int x,int z,int length){
            for(int k=0;k<length;k++){
                Set(x,0,z-k,beam);
                if(k>0 && k<length-1)Set(x,1,z-k,beam);
            }
        }

        // A walkable flight starts clear of the service chest. Turn at the
        // rear wall, opening the floor only where the player needs headroom.
        void Stairs(int deck){
            if(access){
                // Start beside the chest. Flat corners allow a turn in either direction.
                Flight(blocks,style,deck+1,[(2,-4,0),(2,-5,-1),(1,-5,3),(0,-5,3),(-1,-5,3),
                    (-2,-5,-1),(-2,-4,2),(-2,-3,2),(-2,-2,-1),(-1,-2,1),(0,-2,1)]);
                return;
            }
            (int x,int z)[] route=[(2,-3),(2,-4),(2,-5),(1,-5),(0,-5),(-1,-5),(-2,-5),(-2,-4),(-2,-3)];
            for(int y=0;y<=deck;y++){
                var (x,z)=route[y];
                if(y+3>=deck)blocks.Remove(new(x,deck,z));
                Set(x,y,z,Planks);
            }
        }
        int h=4+extra;
        switch(design){
            case PorchHouse:
                // Low, wide house with a recessed porch and a stone chimney.
                Room(4,6,h,-2);
                Hip(-5,5,-7,-1,h);
                foreach(int x in new[]{-4,-2,2,4})Pillar(x,-1,3);
                Deck(-4,4,-1,-1,3,beam);Deck(-4,4,0,0,3,roof);
                foreach(int x in new[]{-3,3})Set(x,0,-1,Planks);
                Flue(3,-5,h+4);
                if(level>1)Gable(0,2,-3,0,h);
                return (5,7);
            case LoftHouse:
                // Narrow lower storey, projecting upper room on exposed joists.
                Room(3,6,h);
                Deck(-4,4,-7,-1,h,beam);
                for(int x=-4;x<=4;x++)for(int z=-7;z<=-1;z++){
                    if(Math.Abs(x)!=4 && z!=-7 && z!=-1)continue;
                    Set(x,h+1,z,x%2==0 && z%2!=0?beam:ShopWindow);
                    Set(x,h+2,z,Math.Abs(x)==4 || Math.Abs(x)==2?beam:wall);
                }
                Hip(-5,5,-8,0,h+3);
                if(level>1)Awning(-3,3,3);
                Flue(-3,-5,h+7);
                Stairs(h);
                return (5,8);
            case WoodLodge:
                Room(3,7,h);
                Gable(0,4,-8,0,h);
                // Open timber racks sit under asymmetric lean-to roofs.
                foreach(int s in new[]{-1,1}){
                    Pillar(s*5,-2,3);Pillar(s*5,-6,3);
                    Deck(s*5,s*5,-7,-1,3,roof,s<0?"slateL":"slateR");
                    Deck(s*4,s*4,-7,-1,4,roof,s<0?"slateL":"slateR");
                    Stack(s*4,-2,5);
                    if(level>1)Stack(s*5,-3,3);
                }
                return (5,8);
            case WayStation:
                // A drive-through dispatch shelter with a narrow enclosed rear room.
                Room(4,7,h,-4);
                foreach(int s in new[]{-1,1}){
                    Pillar(s*4,-1,h);Deck(s*4,s*4,-4,-1,h-1,beam);
                    Deck(s*4,s*4,-4,-1,0,Planks);
                }
                Deck(-4,4,-1,-1,h-1,beam);
                Hip(-5,5,-8,0,h);
                if(level>1)Awning(-4,4,3);
                else Deck(-1,1,0,0,3,MarketShade);
                return (5,8);
            case Warehouse:
                // Sawtooth loading hall with twin gables and a sheltered hoist.
                Room(5,8,h+1);
                foreach(int s in new[]{-1,1}){
                    Gable(s*3,3,-9,0,h+1);
                    Pillar(s*3,0,h);
                    Deck(s*4,s*4,-7,-3,0,Planks);
                    if(level>1)Deck(s*4,s*4,-7,-3,1,beam);
                }
                Deck(-3,3,0,0,h,beam);Set(0,h-1,0,Flagstone);
                return (6,9);
            case PostOffice:
                Room(4,6,h);
                Hip(-5,5,-7,0,h);
                Awning(-4,4,3);
                // Glazed lantern over the public counter.
                for(int y=h;y<=h+3;y++)for(int x=-1;x<=1;x++)for(int z=-3;z<=-1;z++){
                    if(x==0 && z==-2)continue;
                    Set(x,y,z,x!=0 && z!=-2?beam:y==h+2?ShopWindow:wall);
                }
                Hip(-2,2,-4,0,h+4);
                Set(0,h+7,-2,Flagstone);
                return (5,7);
            case BuilderYard:
                // High workshop ridge, open work bays and stocked stone racks.
                foreach(int x in new[]{-4,4}){
                    foreach(int z in new[]{-7,-4,-1})Pillar(x,z,h);
                    Deck(x,x,-7,-1,h-1,beam);
                    Deck(x,x,-6,-5,0,foot);
                }
                Deck(-4,4,-7,-7,0,foot);
                for(int y=1;y<h;y++)Deck(-3,3,-7,-7,y,y==h-1?beam:wall);
                Deck(-4,4,-1,-1,h-1,beam);
                Gable(0,5,-8,0,h);
                Stack(-3,-2,5);Deck(3,3,-6,-3,0,Brick);
                if(level>1)Deck(3,3,-6,-5,1,Flagstone);
                return (5,8);
            case Watchtower:
                // Keep the landing aligned with the parapet stairs at every tier.
                h=4;
                Room(3,6,h);
                for(int x=-3;x<=3;x++)for(int z=-6;z<=-1;z++){
                    if(Math.Abs(x)!=3 && z!=-1 && z!=-6)continue;
                    for(int y=h;y<h+3;y++)Set(x,y,z,Math.Abs(x)==3 && (z==-1 || z==-6)?beam:y==h+1?ShopWindow:wall);
                }
                Deck(-3,3,-6,0,h+3,beam);
                Stairs(h+3);
                foreach(int x in new[]{-3,3})foreach(int z in new[]{-6,0})
                    for(int y=h+4;y<=h+6;y++)Set(x,y,z,beam);
                for(int x=-2;x<=2;x++)foreach(int z in new[]{-6,0})Set(x,h+4,z,foot);
                for(int z=-5;z<0;z++)foreach(int x in new[]{-3,3})Set(x,h+4,z,foot);
                Hip(-4,4,-7,0,h+7);
                if(level==3)Awning(-3,3,3);
                return (4,7);
            default:throw new ArgumentOutOfRangeException(nameof(design));
        }
    }
}
