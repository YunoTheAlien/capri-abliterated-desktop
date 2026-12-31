using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

// The same shapes supply the town plans and the two finishing benches.
public sealed record ColonyChoice(string Key,int Family=0,int Turns=0,bool Inverted=false)
{
    internal bool Valid=>Family is >=0 and <3 && Turns is >=0 and <4 && Key!=null && ColonyBlocks.ByKey.ContainsKey(Key);
}

public static class ColonyBlocks
{
    public sealed record Part(string Key,string Name,Tile Raw=Air){
        public Tile Material(int family)=>Raw==Air?VillagePlan.Beam(family):Raw;
    }
    public static readonly Part[] Parts=[
        new("D","Frame"),new("E","Panel"),new("F","End grain"),new("G","Floor"),new("wall","Infill",Clay),
        new("H","Plaster",Clay),new("braceL","Left brace"),new("braceR","Right brace"),
        new("step","Stairs"),new("deck","Slab"),new("pole","Post"),new("spar","Beam"),new("peg","Beam end"),
        new("trim","Trim"),new("rail","Rail"),new("shutter","Shutter"),new("sill","Planter"),
        new("pane","Window",Sand),new("side","Casement",Sand),
        new("slateL","Left slate",Pebble),new("slateR","Right slate",Pebble),
        new("roofF","Roof stair",Pebble),new("nw","Roof corner",Pebble),new("ridge","Ridge",Pebble),
        new("tile","Roof slab",Pebble),new("K","Verge",Pebble),new("underL","Corbel"),
        new("brick","Masonry",Pebble),new("A","Cut stone",Pebble),new("B","Fieldstone",Pebble),
        new("C","Footing",Pebble),new("cap","Stone slab",Pebble),
        new("elbow","Bracket"),new("hook","Hook"),new("light","Lantern",CoalPiece),new("torch","Torch",CoalPiece),
        new("M","Firelight",CoalPiece),new("N","Iron trim",RawIron),new("rope","Rope",Fibre),
        new("canvas","Sailcloth",Fibre),new("cloth","Pennant",Fibre),new("R","Banner",Fibre),
        new("crate","Crate"),new("bookcase","Bookcase"),new("vials","Bottles",Sand),new("target","Target"),
        new("hive","Hive",Wheat),new("O","Foliage",Litter),new("frond","Flowers",Litter),
        new("P","Grain",Wheat),new("Q","Straw",Wheat),new("stoneStep","Stone stairs",Pebble),
        new("cupboard","Base cabinet"),
        new("dresser","Dish rack"),
        new("dining","Dining table"),
        new("seat","Padded stool"),
        new("sofa","Settee section"),
        new("bed","Bed section"),
        new("lattice","Lattice screen"),
        new("shingles","Shingle course"),
        new("runner","Woven rug"),
        ..Carvings.Pieces().Select(p=>p.Part),
        new("brickSlab","Masonry slab",Pebble),new("brickStep","Masonry stairs",Pebble),
    ];
    internal static readonly Dictionary<string,Part> ByKey=Parts.ToDictionary(p=>p.Key);
    public static Part Lookup(ColonyChoice choice)=>ByKey[choice.Key];
    public static readonly IReadOnlyDictionary<Tile,ColonyChoice> Items=new Dictionary<Tile,ColonyChoice>{
        [DecorOakFrame]=new("D",0),[DecorBirchFrame]=new("D",1),[DecorStarFrame]=new("D",2),
        [DecorOakBoards]=new("E",0),[DecorBirchBoards]=new("E",1),[DecorStarBoards]=new("E",2),
        [DecorOakEndGrain]=new("F",0),[DecorBirchEndGrain]=new("F",1),[DecorStarEndGrain]=new("F",2),
        [DecorOakFloor]=new("G",0),[DecorBirchFloor]=new("G",1),[DecorStarFloor]=new("G",2),
        [DecorOakInfill]=new("wall",0),[DecorBirchInfill]=new("wall",1),[DecorStarInfill]=new("wall",2),
        [DecorOakPlaster]=new("H",0),[DecorBirchPlaster]=new("H",1),[DecorStarPlaster]=new("H",2),
        [DecorOakLeftBrace]=new("braceL",0),[DecorBirchLeftBrace]=new("braceL",1),[DecorStarLeftBrace]=new("braceL",2),
        [DecorOakRightBrace]=new("braceR",0),[DecorBirchRightBrace]=new("braceR",1),[DecorStarRightBrace]=new("braceR",2),
        [DecorOakStairs]=new("step",0),[DecorBirchStairs]=new("step",1),[DecorStarStairs]=new("step",2),
        [DecorOakSlab]=new("deck",0),[DecorBirchSlab]=new("deck",1),[DecorStarSlab]=new("deck",2),
        [DecorOakPost]=new("pole",0),[DecorBirchPost]=new("pole",1),[DecorStarPost]=new("pole",2),
        [DecorOakBeam]=new("spar",0),[DecorBirchBeam]=new("spar",1),[DecorStarBeam]=new("spar",2),
        [DecorOakBeamEnd]=new("peg",0),[DecorBirchBeamEnd]=new("peg",1),[DecorStarBeamEnd]=new("peg",2),
        [DecorOakTrim]=new("trim",0),[DecorBirchTrim]=new("trim",1),[DecorStarTrim]=new("trim",2),
        [DecorOakRail]=new("rail",0),[DecorBirchRail]=new("rail",1),[DecorStarRail]=new("rail",2),
        [DecorOakShutter]=new("shutter",0),[DecorBirchShutter]=new("shutter",1),[DecorStarShutter]=new("shutter",2),
        [DecorOakPlanter]=new("sill",0),[DecorBirchPlanter]=new("sill",1),[DecorStarPlanter]=new("sill",2),
        [DecorOakWindow]=new("pane",0),[DecorBirchWindow]=new("pane",1),[DecorStarWindow]=new("pane",2),
        [DecorOakCasement]=new("side",0),[DecorBirchCasement]=new("side",1),[DecorStarCasement]=new("side",2),
        [DecorOakLeftSlate]=new("slateL",0),[DecorBirchLeftSlate]=new("slateL",1),[DecorStarLeftSlate]=new("slateL",2),
        [DecorOakRightSlate]=new("slateR",0),[DecorBirchRightSlate]=new("slateR",1),[DecorStarRightSlate]=new("slateR",2),
        [DecorOakRoofStair]=new("roofF",0),[DecorBirchRoofStair]=new("roofF",1),[DecorStarRoofStair]=new("roofF",2),
        [DecorOakRoofCorner]=new("nw",0),[DecorBirchRoofCorner]=new("nw",1),[DecorStarRoofCorner]=new("nw",2),
        [DecorOakRidge]=new("ridge",0),[DecorBirchRidge]=new("ridge",1),[DecorStarRidge]=new("ridge",2),
        [DecorOakRoofSlab]=new("tile",0),[DecorBirchRoofSlab]=new("tile",1),[DecorStarRoofSlab]=new("tile",2),
        [DecorOakVerge]=new("K",0),[DecorBirchVerge]=new("K",1),[DecorStarVerge]=new("K",2),
        [DecorOakCorbel]=new("underL",0),[DecorBirchCorbel]=new("underL",1),[DecorStarCorbel]=new("underL",2),
        [DecorMasonry]=new("brick",0),[DecorStone]=new("A",0),[DecorFieldstone]=new("B",0),
        [DecorFooting]=new("C",0),[DecorStoneSlab]=new("cap",0),[DecorOakBracket]=new("elbow",0),
        [DecorBirchBracket]=new("elbow",1),[DecorStarBracket]=new("elbow",2),[DecorOakHook]=new("hook",0),
        [DecorBirchHook]=new("hook",1),[DecorStarHook]=new("hook",2),[DecorLantern]=new("light",0),[Torch]=new("torch"),
        [DecorFirelight]=new("M",0),[DecorIronTrim]=new("N",0),[DecorRope]=new("rope",0),
        [DecorOakSailcloth]=new("canvas",0),[DecorBirchSailcloth]=new("canvas",1),[DecorStarSailcloth]=new("canvas",2),
        [DecorOakPennant]=new("cloth",0),[DecorBirchPennant]=new("cloth",1),[DecorStarPennant]=new("cloth",2),
        [DecorOakBanner]=new("R",0),[DecorBirchBanner]=new("R",1),[DecorStarBanner]=new("R",2),
        [DecorOakCrate]=new("crate",0),[DecorBirchCrate]=new("crate",1),[DecorStarCrate]=new("crate",2),
        [DecorOakBookcase]=new("bookcase",0),[DecorBirchBookcase]=new("bookcase",1),[DecorStarBookcase]=new("bookcase",2),
        [DecorOakBottles]=new("vials",0),[DecorBirchBottles]=new("vials",1),[DecorStarBottles]=new("vials",2),
        [DecorOakTarget]=new("target",0),[DecorBirchTarget]=new("target",1),[DecorStarTarget]=new("target",2),
        [DecorOakHive]=new("hive",0),[DecorBirchHive]=new("hive",1),[DecorStarHive]=new("hive",2),
        [DecorFoliage]=new("O",0),[DecorOakFlowers]=new("frond",0),[DecorBirchFlowers]=new("frond",1),
        [DecorStarFlowers]=new("frond",2),[DecorGrain]=new("P",0),[DecorStraw]=new("Q",0),[DecorStoneStairs]=new("stoneStep",0),
        [DecorOakCabinet]=new("cupboard",0),[DecorBirchCabinet]=new("cupboard",1),[DecorStarCabinet]=new("cupboard",2),
        [DecorOakDresser]=new("dresser",0),[DecorBirchDresser]=new("dresser",1),[DecorStarDresser]=new("dresser",2),
        [DecorOakTable]=new("dining",0),[DecorBirchTable]=new("dining",1),[DecorStarTable]=new("dining",2),
        [DecorOakSeat]=new("seat",0),[DecorBirchSeat]=new("seat",1),[DecorStarSeat]=new("seat",2),
        [DecorOakSofa]=new("sofa",0),[DecorBirchSofa]=new("sofa",1),[DecorStarSofa]=new("sofa",2),
        [DecorOakBed]=new("bed",0),[DecorBirchBed]=new("bed",1),[DecorStarBed]=new("bed",2),
        [DecorOakLattice]=new("lattice",0),[DecorBirchLattice]=new("lattice",1),[DecorStarLattice]=new("lattice",2),
        [DecorOakShingles]=new("shingles",0),[DecorBirchShingles]=new("shingles",1),[DecorStarShingles]=new("shingles",2),
        [DecorOakRunner]=new("runner",0),[DecorBirchRunner]=new("runner",1),[DecorStarRunner]=new("runner",2),
        [DecorMasonrySlab]=new("brickSlab"),[DecorMasonryStairs]=new("brickStep"),
    }.Concat(Carvings.Pieces().Select(p=>new KeyValuePair<Tile,ColonyChoice>(p.Item,new(p.Part.Key)))).ToDictionary();
    public static bool Decor(Tile t)=>Carvings.Includes(t) || t is >=DecorOakFrame and <=DecorStoneStairs or >=DecorOakCabinet and <=DecorStarRunner
        or DecorMasonrySlab or DecorMasonryStairs or Torch;
    static readonly Lazy<HashSet<BlockDesign>> finishes=new(()=>Items.Keys.SelectMany(t=>
        Enumerable.Range(0,8).Select(i=>Shape(t,i))).ToHashSet());
    public static bool Finished(BlockDesign d)=>finishes.Value.Contains(d) || WorkplaceStone.Finished(d);
    public static bool Stonework(BlockDesign design){
        uint c=design.Parts[0].Colour;
        return c==neutral[0] || c==neutral[1] || c==neutral[2] || c==neutral[18] || WorkplaceStone.Finished(design) || woods.Any(w=>c==w[5] || c==w[6] || c==w[7]);
    }
    public static bool Shaped(Tile t)=>t==CustomBlock || BoundaryParts.Supports(t) || Decor(t);
    public static string Label(Tile t){
        var c=Items[t];var name=Lookup(c).Name;
        return Carvings.Includes(t) || c.Key is "stoneStep" or "brickStep" or "brickSlab" or "brick" or "A" or "B" or "C" or "cap" or "torch" or "light" or "M" or "N" or "rope" or "O" or "P" or "Q"
            ?name:VillagePlan.Styles[c.Family]+" "+name.ToLowerInvariant();
    }
    public static BlockDesign Shape(Tile t,int pose=0)=>Design(Items[t] with{Turns=pose&3,Inverted=(pose&4)!=0});
    public static int Pose(Tile t,BlockDesign design){
        for(int i=0;i<8;i++)if(Shape(t,i).Equals(design))return i;
        return -1;
    }
    public static bool Matches(Tile t,BlockDesign design)=>Decor(t) && Pose(t,design)>=0;
    public static IEnumerable<KeyValuePair<Tile,ExplorerState.Formula>> Recipes(){
        foreach(var (tile,c) in Items){
            if(tile==Torch){
                yield return new(tile,new(Table,2,600,new(2,Stick),new(1,CoalPiece,Charcoal)));
                continue;
            }
            var part=Lookup(c);var station=part.Raw is Pebble or Brick?Stonecutter:JoinerBench;
            var wood=VillagePlan.Beam(c.Family);
            ExplorerState.Ingredient[] costs=part.Raw switch{
                Pebble=>[new(1,Cobble)],
                Air=>[new(1,wood)],
                Sand when c.Key=="vials"=>[new(1,Glass)],
                Sand=>[new(1,wood),new(1,Glass)],
                Clay=>[new(1,wood),new(1,Clay)],
                CoalPiece=>[new(1,CoalPiece),new(1,Stick)],
                RawIron=>[new(1,IronIngot)],
                _=>[new(1,part.Raw)]
            };
            int count=c.Key is "brickSlab" or "brickStep" or "stoneStep" or "step" or "deck" or "cap" or "tile" or "trim" or "pole" or "rail" or "spar" or "shutter" or "peg"?4:2;
            yield return new(tile,new(station,count,600,costs));
        }
    }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<ColonyChoice,BlockDesign> cache=new();
    public static BlockDesign Design(ColonyChoice choice){
        if(!choice.Valid)throw new ArgumentException("Unknown colony piece");
        return cache.GetOrAdd(choice,static c=>{
            // The high pose bit selects the wall bracket for a torch. Flames stay upright.
            var original=c.Key=="torch"?TorchShape(c.Inverted):Make(c.Key,c.Family);
            if(c.Turns==0 && !c.Inverted)return original;
            // Keep boxes axis-aligned on the sixteenth grid for exact collision and face culling.
            var result=original.Parts.Select(part=>{
                var p=part.Centre;var size=part.Size;
                for(int i=0;i<c.Turns;i++){
                    p=new(1-p.Z,p.Y,p.X);size=new(size.Z,size.Y,size.X);
                }
                if(c.Inverted && c.Key!="torch")p.Y=1-p.Y;
                return part with{Centre=p,Size=size};
            });
            return new BlockDesign(result.ToArray());
        });
    }
    static BlockDesign TorchShape(bool wall){
        List<DesignPart> parts=[];
        void Box(uint colour,float x,float y,float z,float w,float h,float d)=>
            parts.Add(new(new Vector3(x+w/2,y+h/2,z+d/2)/16,new Vector3(w,h,d)/16,Quaternion.Identity,colour,0));
        if(wall){
            Box(0x453B38,6,2,0,4,5,1);
            Box(0x826249,7,4,1,2,1,5);
        }
        int foot=wall?2:0;
        Box(0x603920,7,foot,7,2,4-foot,2);
        Box(0x433633,6.5f,4,6,3,1,3.5f);
        Box(0x945126,7,5,7,2,4,2);
        Box(0x402C26,6.5f,9,6.5f,3,1,3);
        Box(0xB47335,6,10,6,4,1,4);
        Box(0xEC661C,6.5f,11,6.5f,3,1,3);
        Box(0xFFDB65,7,12,7,2,2,2);
        Box(0xFFA125,6,12,7,1,1,2);
        Box(0xFF8618,9,12,7,1,3,1);
        Box(0xFFF2A7,7,14,8,1,2,1);
        return new(parts.ToArray());
    }
    // Screen-facing conventions used by the exhibition. Match the menu geometry exactly.
    public static ColonyChoice ForPlot(string key,int family)=>key switch{
        "backStep"=>new("step",family,2),"railZ"=>new("rail",family,1),
        "roofR"=>new("roofF",family,3),"roofB"=>new("roofF",family,2),"roofL"=>new("roofF",family,1),
        "ne"=>new("nw",family,1),"se"=>new("nw",family,2),"sw"=>new("nw",family,3),
        "underR"=>new("underL",family,2),"deck"=>new("deck",family,0,true),
        _=>new(key,family)
    };
    static readonly uint[] neutral=[0x958f83,0x77756b,0x65645f,0,0,0,0,0,0,0,0,0x45646b,0xffbf4f,
        0x4e514f,0x587635,0xd9aa47,0xe7be63,0,0x86827a];
    // Frame, boards, cut end, deck, infill, tile, lit tile edge, verge, accent.
    static readonly uint[][] woods=[
        [0x573724,0x96623b,0xc3894e,0xb27b47,0xf1dfbc,0x454451,0x646171,0x302e3a,0x963c2b],
        [0xa0784f,0xe1bd81,0xf6d692,0xd4ac70,0xb76648,0x535f68,0x78838a,0x37434b,0x336663],
        [0x383353,0x69577d,0xaa92ae,0x826b92,0xded7df,0x303955,0x505c78,0x242941,0x387983]
    ];
    public static IEnumerable<(uint Colour,int Family,char Material)> TimberColours(){
        for(int f=0;f<woods.Length;f++)
            for(int i=0;i<woods[f].Length;i++)yield return (woods[f][i],f,"DEFGHIJKR"[i]);
    }
    static BlockDesign Make(string kind,int family){
        var parts=new List<DesignPart>();
        void Box(char c,float x,float y,float z,float w,float h,float d){
            int k="DEFGHIJKR".IndexOf(c);
            uint rgb=k<0?neutral[c-'A']:woods[family][k];
            parts.Add(new(new Vector3(x+w/2,y+h/2,z+d/2)/16,new Vector3(w,h,d)/16,Quaternion.Identity,rgb,0));
        }
        void Half(char c,int y)=>Box(c,0,y,0,16,8,16);
        switch(kind){
            case "cupboard":
                Box('D',0,0,0,16,14,13);Box('F',0,14,0,16,2,16);
                foreach(int u in new[]{1,8}){
                    Box('E',u,1,13,7,9,1);Box('G',u+1,2,14,5,7,1);
                    Box('N',u==1?6:9,7,15,1,2,1);
                }
                Box('G',1,11,13,14,2,1);Box('N',6,11,14,4,1,1);break;
            case "dresser":
                Box('D',0,0,0,16,16,2);
                foreach(int x in new[]{0,15})Box('E',x,0,2,1,16,8);
                foreach(int h in new[]{0,7,15})Box('G',1,h,2,14,1,8);
                foreach(int h in new[]{1,8}){
                    Box('H',2,h,3,6,2,5);Box('F',3,h+2,3,4,1,5);
                    Box('R',10,h,4,4,4,4);Box('N',11,h+4,5,2,1,2);
                }
                break;
            case "dining":case "seat":
                foreach(int a in new[]{2,12})foreach(int b in new[]{2,12})Box('D',a,0,b,2,kind=="seat"?6:11,2);
                if(kind=="seat"){Box('G',1,6,1,14,1,14);Box('R',1,7,1,14,2,14);}
                else{Box('E',0,11,0,16,2,16);Box('F',0,13,0,16,1,16);}
                break;
            case "sofa":
                Box('D',0,0,1,16,5,14);Box('E',0,5,1,16,9,3);
                Box('R',0,5,4,16,3,12);Box('R',0,8,4,16,6,2);Box('H',0,8,6,5,4,3);break;
            case "bed":
                Box('D',0,0,0,16,4,16);Box('H',0,4,0,16,3,16);
                Box('R',0,7,0,16,1,16);Box('F',0,8,1,16,1,2);break;
            case "runner":
                Box('R',0,0,0,16,1,16);
                foreach(int i in new[]{1,13})Box('F',i,1,0,2,.25f,16);break;
            case "lattice":
                foreach(int u in new[]{0,3,6,9,12,15})Box('D',u,0,8,1,16,2);
                foreach(int v in new[]{1,7,13})Box('E',0,v,6,16,2,2);
                break;
            case "shingles":
                Half('I',0);Box('I',0,8,0,16,7,8);
                foreach(int i in new[]{0,8}){
                    int h=i==0?15:8;
                    Box('J',0,h,i,16,1,7);Box('K',0,h-1,i+7,16,1,1);
                    Box('I',i==0?5:10,h,i,1,1,7);
                }
                break;
            case "slateL":case "slateR":
                int offset=kind[^1]=='L'?8:0;
                Half('I',0);Box('I',offset,8,0,8,7,16);
                Box('J',8-offset,8,1,8,1,15);Box('J',offset,15,1,8,1,15);
                break;
            case "roofF":Half('I',0);Box('J',0,8,0,16,8,8);break;
            case "nw":Half('I',0);Box('J',8,8,8,8,8,8);break;
            case "underL":Half('D',8);Box('E',8,0,0,8,8,16);break;
            case "ridge":
                Half('K',0);Box('J',4,8,0,8,4,16);break;
            case "trim":Box('E',0,0,0,16,10,7);Box('F',0,10,0,16,3,8);break;
            case "peg":Box('D',0,0,0,16,16,10);Box('F',3,3,10,10,10,2);break;
            case "pole":Box('D',5,0,5,6,16,6);break;
            case "elbow":Box('D',5,0,5,6,5,6);Box('D',0,5,5,16,6,6);break;
            case "hook":Box('D',0,5,5,11,6,6);Box('N',7,0,7,2,5,2);break;
            case "spar":Box('D',0,5,5,16,6,6);break;
            case "rope":Box('N',7,0,7,2,16,2);break;
            case "rail":Box('D',6,0,6,4,16,4);Box('E',0,10,5,16,4,6);Box('E',0,2,6,16,2,4);break;
            case "light":
                Box('N',7,13,7,2,3,2);Box('N',2,11,2,12,2,12);
                Box('M',4,3,4,8,8,8);Box('N',3,1,3,10,2,10);break;
            case "wall":Box('H',0,0,1,16,16,10);break;
            case "shutter":
                Box('E',1,0,0,14,16,3);Box('D',0,2,3,16,2,2);Box('D',0,12,3,16,2,2);break;
            case "frond":
                Box('O',0,0,0,16,7,14);Box('O',3,7,2,10,5,10);Box('H',4,12,5,3,3,3);break;
            case "pane":case "side":
                if(kind=="side"){
                    Box('L',7,0,0,2,16,16);Box('E',5,0,7,6,16,2);Box('E',5,7,0,6,2,16);
                }else{
                    Box('L',0,0,5,16,16,2);Box('E',7,0,7,2,16,4);Box('E',0,7,7,16,2,4);
                }
                break;
            case "sill":Box('H',4,11,3,3,3,3);Box('R',10,11,2,3,3,3);Box('D',0,0,0,16,5,9);Box('O',1,5,0,14,6,8);break;
            case "braceL":case "braceR":
                Box('H',0,0,1,16,16,9);
                for(int i=0;i<4;i++)Box('D',kind[^1]=='L'?4*i:12-4*i,4*i,10,4,4,5);
                break;
            case "canvas":Box('H',0,1,7,16,14,2);Box('E',0,0,6,16,2,4);break;
            case "cloth":Box('R',0,0,7,16,16,2);Box('F',0,0,9,16,2,1);break;
            case "bookcase":
                Box('D',0,0,0,16,16,6);
                foreach(int h in new[]{0,8}){
                    Box('E',0,h,6,16,1,7);
                    for(int i=0;i<5;i++)Box("RFHOL"[i],1+3*i,h+1,6,2,6-i%2,6);
                }
                break;
            case "vials":
                foreach(int i in new[]{0,1,2}){
                    Box("LRM"[i],1+5*i,0,5,4,6+2*i,5);Box('F',2+5*i,6+2*i,6,2,3,3);
                }
                break;
            case "target":
                Box('H',0,0,4,16,16,6);Box('R',2,2,10,12,12,1);
                Box('H',4,4,11,8,8,1);Box('R',6,6,12,4,4,1);break;
            case "hive":
                Box('Q',1,0,1,14,16,14);
                foreach(int h in new[]{0,7,14})Box('D',0,h,0,16,2,16);
                Box('N',5,4,15,6,2,1);break;
            case "crate":
                Box('E',0,0,0,16,16,14);
                foreach(int v in new[]{1,13})Box('N',v,0,14,2,16,2);break;
            case var motif when Carvings.All.Any(m=>motif==m.Key || motif.StartsWith(m.Key+"-",StringComparison.Ordinal)):
                return Carvings.Shape(kind);
            case "brick":Box('S',0,0,0,16,16,16);break;
            case "brickSlab":Half('S',0);break;
            case "brickStep":Half('S',0);Box('S',0,8,0,16,8,8);break;
            case "stoneStep":Half('A',0);Box('A',0,8,0,16,8,8);break;
            case "step":Half('G',0);Box('E',0,8,0,16,8,8);break;
            case "cap":Half('A',0);break;
            case "deck":Half('G',0);break;
            case "tile":Half('I',0);break;
            default:
                if(kind.Length!=1)throw new System.ArgumentException(kind);
                Box(kind[0],0,0,0,16,16,16);break;
        }
        return new BlockDesign(parts.ToArray());
    }
}
