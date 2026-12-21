using System.IO;
using System.Numerics;
using System.Windows.Input;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

// A separate Creative save. The exhibits use normal world edits and the existing
// block editor's immutable pieces, with no colony simulation or claim side effects.
internal sealed partial class ColonyYard
{
    internal static readonly bool Styles=Environment.GetCommandLineArgs().Contains("--colony-styles");
    internal static readonly string[] Names=Styles?StyleNames():[
        "Post hall","Hearth cottage","Loft cottage","Storehouse","Timber yard","Grain barn",
        "Blacksmith","Guard tower","Quarry","Fishing port","Windmill","Covered market",
        "Crossroads inn","Mineshaft","Porch house","Quarry lodge","Builder yard","Way station",
        "River mill","Orchard farm","Town hall","Bakery","Infirmary","Stables"
    ];
    internal const int Y=Valley.FlatGround+1;
    internal static Cell Front(int i)=>new((i%6-2)*28,Y,-(i/6)*34);
    internal static readonly Cell Samples=new(0,Y,31);
    internal static int Nearest(Vector3 feet){
        var at=Cell.At(feet);
        if(at.Z>23)return -1;
        return Math.Clamp((int)MathF.Round(at.X/28f)+2,0,5)+6*Math.Clamp((int)MathF.Floor((21-at.Z)/34f),0,Names.Length/6-1);
    }
    readonly Valley land;
    Cell start;
    readonly Dictionary<string,BlockDesign> pieces=[];
    static readonly Dictionary<char,uint> paint=[];
    static readonly string[] source;
    internal static readonly Dictionary<uint,string> Materials=[];
    static readonly string[] labels=["Stone","Fieldstone","Footing","Oak frame","Oak boards","End grain",
        "Floor planks","Plaster","Shingles","Roof steps","Ridge cap","Window","Lantern","Iron",
        "Foliage","Grain","Straw","Letterbox","Sign","Crate","Bench"];
    // Model coordinates in Alderford.blocks use X Y Z followed by a solid
    // colour or eight half-block cells in X, Z, Y bit order. Dot is empty.
    static ColonyYard(){
        using var reader=new StreamReader(typeof(ColonyYard).Assembly.GetManifestResourceStream("Alderford.blocks")!);
        var colours=reader.ReadLine()!.Split(' ');
        source=reader.ReadToEnd().Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i<colours.Length;i++){
            uint rgb=Convert.ToUInt32(colours[i].Split('=')[1],16);
            paint[(char)('A'+i)]=rgb;
            Materials[rgb]=labels[i];
        }
        foreach(var (rgb,family,c) in ColonyBlocks.TimberColours())
            Materials[rgb]=VillagePlan.Styles[family]+" "+(c=='R'?"Banner":labels[c-'A']);
    }
    ColonyYard(Valley valley){
        land=valley;
        if(Styles)return;
        int index=-1;
        foreach(var line in source){
            if(line.StartsWith('[')){
                start=Front(++index);
                if(line[1..^1]!=Names[index])throw new InvalidDataException("Alderford plan order");
                continue;
            }
            var part=line.Split(' ');
            Put(int.Parse(part[0]),int.Parse(part[1]),int.Parse(part[2]),part[3]);
        }
    }
    BlockDesign Piece(string key){
        if(pieces.TryGetValue(key,out var result))return result;
        List<DesignPart> parts=[];
        if(key.Length==1)parts.Add(new(new(.5f),Vector3.One,Quaternion.Identity,paint[key[0]],0));
        else{
            // Combine matching halves into cuboids. This keeps most stairs at two parts.
            var cells=key.ToCharArray();
            for(int i=0;i<8;i++){
                char c=cells[i];if(c=='.')continue;
                int mask=0;
                foreach(int axis in new[]{1,2,4}){
                    if((i&axis)!=0)continue;
                    bool match=true;
                    for(int j=0;j<8;j++)if((j&~mask)==i && cells[j|axis]!=c)match=false;
                    if(match)mask|=axis;
                }
                for(int j=0;j<8;j++)if((j&~mask)==i)cells[j]='.';
                Vector3 Half(int bits)=>new((bits&1)*.5f,((bits>>2)&1)*.5f,((bits>>1)&1)*.5f);
                var size=new Vector3(.5f)+Half(mask);
                parts.Add(new(Half(i)+size*.5f,size,Quaternion.Identity,paint[c],0));
            }
        }
        return pieces[key]=new BlockDesign(parts.ToArray());
    }
    Cell At(int x,int y,int z)=>start+new Cell(x,y,z);
    void Put(int x,int y,int z,string key)=>land.SetDesign(At(x,y,z),Piece(key));
    void Native(int x,int y,int z,Tile tile)=>land.Set(At(x,y,z),tile);
    void Band(int x,int x2,int y,int z,int z2,string key){
        for(int a=x;a<=x2;a++)for(int b=z;b<=z2;b++)Put(a,y,b,key);
    }
    void Post(int x,int z,int bottom,int top,string key="D"){
        for(int y=bottom;y<=top;y++)Put(x,y,z,key);
    }
    void Pillar(int x,int z,int height){
        Post(x,z,0,height);Put(x,0,z,"C");Put(x,height,z,"F");
    }
    void Lamp(int x,int z){
        Post(x,z,0,2,"D..DD..D");Put(x,3,z,"M");Put(x,4,z,"KKKK....");
    }
    void Roof(int cx,int w,int rear,int front,int eave){
        for(int x=-w;x<=w;x++){
            int top=eave+w-Math.Abs(x);
            string step=x<0?"IIII.J.J":"IIIIJ.J.";
            Band(cx+x,cx+x,top,rear,front,x==0?"KKKK....":step);
            if(x!=0)Band(cx+x,cx+x,top-1,rear,front,x<0?".K.KKKKK":"K.K.KKKK");
            foreach(int z in new[]{rear+1,front-1})
                for(int y=eave-1;y<top;y++)
                    Put(cx+x,y,z,x==0 && y==eave+1?"L":y==top-1 || Math.Abs(x)==1?"D":"H");
        }
    }
    void Hip(int x,int z,int w,int y){
        for(int i=0;i<=w;i++){
            int r=w-i;
            for(int a=-r;a<=r;a++)foreach(int s in new[]{-1,1}){
                Put(x+a,y+i,z+s*r,r==0?"K":s==1?"IIIIJJ..":"IIII..JJ");
                Put(x+s*r,y+i,z+a,r==0?"K":s==1?"IIIIJ.J.":"IIII.J.J");
            }
        }
    }
    void Hall(int cx,int w,int rear,int front,int height,bool open=false,bool loft=false){
        Band(cx-w,cx+w,-1,rear,front,"G");
        for(int x=-w;x<=w;x++)for(int z=rear;z<=front;z++){
            bool side=Math.Abs(x)==w,end=z==rear||z==front;
            if(!side && !end)continue;
            bool post=side&&(end || (front-z)%4==0)||end&&Math.Abs(x)==2;
            if(post){Pillar(cx+x,z,height-1);continue;}
            if(!open)for(int y=0;y<height-1;y++){
                if(z==front && Math.Abs(x)<2 && y<3)continue;
                bool window=(side?(front-z)%4==2:Math.Abs(x)==w-1) && (y==1||y==2||y==5);
                Put(cx+x,y,z,y==0?"B":y==3?"D":window?"L":y>3?"H":"E");
                if(window && z==front && (y==1||y==5))Put(cx+x,y,z+1,"EEEE....");
            }
            Put(cx+x,height-1,z,"D");
        }
        // Bring the lintel and beam ends forward one half-cell. A low
        // planter under each casement leaves the three-block door clear.
        Band(cx-w,cx+w,height-1,front+1,front+1,"DD..DD..");
        foreach(int s in new[]{-1,1}){
            Put(cx+s*w,height-1,front+1,"FF..FF..");
            if(!open && w>=4){
                Put(cx+s*(w-1),1,front+1,"EE..OO..");
                Put(cx+s*(w-1),2,front+1,"..MM....");
            }
            if(loft){
                for(int x=1;x<=w;x++)Put(cx+s*x,3,front+1,x==w?"FF..FF..":"DD..DD..");
                Post(cx+s*2,front+1,4,height-2,"DD..DD..");
            }
        }
        if(loft){
            Band(cx-w+1,cx+w-1,3,rear+1,front-1,"G");
            for(int j=0;j<4;j++){
                Native(cx-w+1,3,front-2-j,Air);
                Put(cx-w+1,j,front-2-j,"GGGGGG..");
            }
        }
        Roof(cx,w+1,rear-1,front+1,height);
    }
    void Flue(int x,int z,int height){
        for(int y=0;y<=height;y++)Put(x,y,z,y%3==0?"B":"A");
        Put(x,height+1,z,"CCCC....");
    }
    void Awning(int left,int right,int z,int height){
        Pillar(left,z,height);Pillar(right,z,height);
        Band(left,right,height,z,z,"D");
        for(int j=0;j<3;j++)Band(left,right,height+1+j/2,z-j,z-j,j%2==0?"IIII....":"IIIIJJ..");
    }
    void Basin(int x,int x2,int z,int z2){
        for(int i=x;i<=x2;i++)for(int j=z;j<=z2;j++){
            Native(i,-1,j,Water);Native(i,-2,j,Water);
        }
    }
    void Crates(int x,int z){
        Native(x,0,z,Chest);Put(x,0,z-1,"T");Put(x,1,z-1,"E");
    }
    void Frame(int cx,int z,int w,int h){
        foreach(int s in new[]{-1,1})Pillar(cx+s*w,z,h);
        Band(cx-w-1,cx+w+1,h,z,z,"D");
        Post(cx,z,3,h-1,"N...N...");
        Put(cx,2,z,"T");Put(cx,h,z+1,"F");
    }
    void Build(int id){
        switch(id){
            case 6: // Hearth and smith's open-sided work bay.
                Hall(-2,4,-10,-3,4);Awning(-6,2,0,3);
                Native(-4,0,-5,Forge);Native(1,0,-1,Anvil);
                Crates(5,-8);
                Flue(-5,-6,12);Flue(-4,-6,11);
                for(int y=0;y<4;y++)foreach(int x in new[]{-5,-3})Put(x,y,-5,"B");
                Band(-5,-3,3,-5,-5,"C");Put(-4,1,-5,"M");
                foreach(int x in new[]{-5,1})Put(x,2,0,"M");
                for(int z=-7;z<=-4;z++)if(z!=-5)Put(4,0,z,"B");
                Native(4,0,-5,Table);
                for(int x=3;x<=6;x++){Put(x,0,-3,"N");Put(x,1,-3,"NNNN....");}
                break;
            case 7: // Alternating stair flights, stone stem and overhung gallery.
                for(int y=0;y<13;y++)for(int x=-3;x<=3;x++)for(int z=-9;z<=-3;z++){
                    if(Math.Abs(x)!=3 && z!=-3 && z!=-9 || z==-3 && Math.Abs(x)<=1 && y<3)continue;
                    bool corner=Math.Abs(x)==3&&(z==-3||z==-9);
                    Put(x,y,z,corner?"C":y%4==0?"B":y%4==2&&(x==0||z==-6)?"L":"A");
                }
                for(int floor=0;floor<3;floor++){
                    int y=floor*4;
                    Band(-2,2,y+3,-8,-4,"G");
                    int side=floor%2==0?1:-1;
                    for(int i=0;i<4;i++){
                        int z=-6+side*(2-i);
                        Native(side*2,y+3,z,Air);
                        Put(side*2,y+i,z,side>0?"GGGGGG..":"GGGG..GG");
                    }
                }
                for(int x=-4;x<=4;x++)for(int z=-10;z<=-2;z++){
                    if(Math.Abs(x)<=2&&z>=-8&&z<=-4)continue;
                    Put(x,12,z,"D");
                    if(Math.Abs(x)==4||z==-2||z==-10)Put(x,13,z,"EEEE....");
                }
                // Open the top of the shaft onto the walking deck.
                for(int x=-2;x<=2;x++)for(int z=-8;z<=-4;z++){
                    if(x==2&&z>=-7)continue;
                    Put(x,12,z,"G");
                }
                for(int x=-1;x<=1;x++){Native(x,12,-3,Air);Put(x,11,-3,"G");}
                foreach(int z in new[]{-8,-7})Put(1,12,z,"GGGG.G.G");
                foreach(int s in new[]{-1,1})foreach(int z in new[]{-10,-2})Pillar(s*4,z,16);
                foreach(int s in new[]{-1,1}){
                    Post(s*2,-2,0,3,"D");Put(s*2,4,-2,"F");
                    foreach(int h in new[]{4,8,11}){
                        Band(-3,3,h,-2,-2,"BBBB....");
                        Band(4*s,4*s,h,-9,-3,"BBBB....");
                    }
                    for(int n=-2;n<=2;n+=2){
                        Put(n,13,-6+4*s,"D");Put(s*4,13,n-6,"D");
                    }
                    Put(s*3,3,-2,"M");
                }
                Hip(0,-6,5,17);Post(0,-6,22,24);Band(1,3,24,-6,-6,"R");Band(1,2,23,-6,-6,"R");
                break;
            case 8: // Quarry keeps the original ground intact.
                Hall(-5,3,-11,-5,4,true);Frame(3,-5,4,8);
                for(int x=1;x<=6;x++)for(int z=-12;z<=-8;z++)
                    Post(x,z,0,(-z-8)/2+(x+z)%2+1,(x+z)%3==0?"B":"A");
                Native(-5,0,-8,Table);Crates(-7,-3);Band(-2,6,0,-2,-2,"BBBB....");
                break;
            case 9:
                Basin(-10,10,-16,-2);
                for(int x=-5;x<=5;x++)for(int z=-12;z<=-1;z++)Put(x,-1,z,"G");
                Hall(-1,3,-10,-5,4);Awning(-4,2,-2,3);
                foreach(int x in new[]{-8,7}){
                    Band(x,x+1,-1,-11,0,"E");
                    foreach(int z in new[]{-11,-6,-2})Post(x,z,-2,0);
                }
                Frame(5,-9,2,5);Crates(3,-3);Native(-3,0,-3,Table);
                // Mooring piles, low dinghy and a canopy over the pier.
                for(int z=-10;z<=-6;z++){
                    Put(9,-1,z,"E");Put(8,0,z,"EEEE....");Put(10,0,z,"EEEE....");
                }
                foreach(int z in new[]{-10,-8,-6})Put(9,0,z,"GGGG....");
                foreach(int x in new[]{-8,7}){Post(x,-2,0,2);Put(x,3,-2,"M");}
                Band(-5,-3,0,0,0,"TTTT....");
                break;
            case 10:
                for(int y=0;y<12;y++){
                    int w=y<5?4:3;
                    for(int x=-w;x<=w;x++)for(int z=-w;z<=w;z++){
                        if(Math.Max(Math.Abs(x),Math.Abs(z))!=w||z==w&&Math.Abs(x)<2&&y<3)continue;
                        Put(x,y,z-8,y%4==0||Math.Abs(x)==w&&Math.Abs(z)==w?"D":y<4?"B":"H");
                    }
                }
                Hip(0,-8,5,12);Post(0,-3,10,10,"F");Band(0,0,10,-5,-2,"D");
                for(int i=1;i<=7;i++)foreach(int s in new[]{-1,1}){
                    Put(s*i,10,-2,"D");Put(0,10+s*i,-2,"D");
                    if(i>=3)for(int j=1;j<=2;j++){
                        Put(s*i,10+s*j,-2,"H");Put(-s*j,10+s*i,-2,"H");
                    }
                }
                Crates(-3,-2);Native(2,0,-7,HandStone);
                break;
            case 11:
                Hall(0,5,-12,-2,5,true);
                foreach(int s in new[]{-1,1})for(int z=-10;z<=-4;z+=3){
                    Band(s*3-1,s*3+1,0,z,z,"E");
                    for(int x=-1;x<=1;x++){
                        Put(s*3+x,1,z,z==-4?"PPPP....":z==-7?"OOOO....":"QQQQ....");
                        Put(s*3+x,3,z+1,x==0?"HHHH....":"RRRR....");
                    }
                }
                break;
            case 12:
                Hall(-2,5,-12,-3,7,false,true);Hall(6,2,-10,-5,4);
                Awning(-7,3,0,3);Flue(-6,-9,11);Native(0,0,-6,Oven);
                Band(-6,2,4,-2,-1,"GGGG....");
                foreach(int x in new[]{-6,-3,0,2})Put(x,5,-1,"D.D.D.D.");
                break;
            case 13:
                // Shored, walkable stairs into a sealed gallery.
                Hall(0,4,-14,-2,5,true);
                for(int i=0;i<=11;i++){
                    int z=-2-i,depth=Math.Min(i,8);
                    for(int x=-2;x<=2;x++){
                        for(int y=-depth;y<0;y++)Native(x,y,z,Air);
                        Put(x,-depth-1,z,"B");
                        if(Math.Abs(x)==2)Post(x,z,-depth,2,i%3==0?"D":"A");
                    }
                    if(i%3==0){Band(-2,2,3,z,z,"D");Put(1,2,z,"M");}
                    if(i>0&&i<=8)Band(-1,1,-depth,z,z,"GGGG..GG");
                }
                Frame(0,-1,3,5);Crates(5,-3);
                foreach(int x in new[]{-3,3})Post(x,-2,0,3,"B");
                Band(-3,3,4,-2,-2,"D");
                break;
            case 14:
                Hall(0,4,-9,-3,4);Awning(-4,4,0,3);
                foreach(int x in new[]{-3,3}){Put(x,0,-1,"EEEE....");Put(x,0,-2,"O");}
                Flue(3,-7,7);
                break;
            case 15:
                Hall(0,4,-11,-2,5);Flue(3,-7,8);
                foreach(int s in new[]{-1,1}){
                    for(int j=0;j<4;j++)Band(5*s,5*s,j,-9+j,-4,j%2==0?"B":"A");
                    Pillar(s*6,-3,3);
                }
                Native(2,0,-5,Table);
                break;
            case 16:
                Hall(-4,3,-11,-3,4,true);Frame(4,-8,3,6);
                Native(-5,0,-4,Table);Native(-3,0,-5,SolderBench);
                for(int x=1;x<=6;x++){Band(x,x,0,-5,-3,"G");if(x%2==0)Band(x,x,1,-5,-3,"D");}
                break;
            case 17:
                Hall(3,3,-10,-4,4);Awning(-6,6,-1,4);
                for(int x=-5;x<0;x+=2){Pillar(x,-9,4);Band(x,x,4,-9,-3,"D");}
                Band(-6,-1,4,-9,-4,"IIII....");Crates(5,-2);Lamp(-6,1);
                Band(-5,5,4,0,0,"RRRR....");Band(-5,5,5,0,0,"HHHH....");
                foreach(int x in new[]{-4,-2,0,2,4})Put(x,4,0,"HHHH....");
                break;
            case 18:
                Basin(2,8,-16,1);
                Hall(-3,4,-10,-2,6,false,true);
                // Face the static wheel toward the approach.
                for(int x=-3;x<=3;x++)for(int y=-3;y<=3;y++){
                    int r=x*x+y*y;
                    if(r>=8 && r<=13)Put(5+x,3+y,-4,"E");
                    else if(x==0||y==0||Math.Abs(x)==Math.Abs(y))Put(5+x,3+y,-4,"D");
                }
                for(int x=-4;x<=4;x++)for(int y=-3;y<=3;y++){
                    int radius=x*x+y*y;
                    if(radius>=13&&radius<=17)Put(5+x,3+y,-4,"EEEE....");
                    if(radius>=8&&radius<=13)Put(5+x,3+y,-5,"D");
                }
                Band(1,5,3,-5,-5,"D");Put(5,3,-3,"F");Native(-1,0,-4,HandStone);
                break;
            case 19:
                Hall(0,3,-11,-2,5);
                foreach(int x in new[]{-7,7})foreach(int z in new[]{-10,-4}){
                    Post(x,z,0,3);
                    for(int y=3;y<=5;y++)for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)
                        if(i*i+j*j+(y-3)*(y-3)<6)Put(x+i,y,z+j,"O");
                    Put(x,3,z+2,"P");
                }
                Band(-2,2,0,0,0,"PPPP....");Native(0,0,0,Air);
                for(int x=-5;x<=5;x++)for(int z=2;z<=4;z++)
                    if(Math.Abs(x)>1 && Math.Abs(x)!=4)Put(x,0,z,"PPPP....");
                break;
            case 20:
                Hall(0,5,-12,-4,8,false,true);
                foreach(int x in new[]{-8,8}){Hall(x,2,-11,-5,5);Hip(x,-8,3,8);}
                Awning(-4,4,-1,4);foreach(int x in new[]{-4,-2,2,4})Pillar(x,-1,4);
                Band(-1,1,6,-3,-3,"R");Put(0,6,-3,"M");
                for(int x=-2;x<=2;x++)for(int y=8;y<=11-Math.Abs(x);y++)
                    Put(x,y,-3,Math.Abs(x)==2?"D":y==9?"L":"H");
                Roof(0,3,-5,-2,10);
                foreach(int x in new[]{-8,8}){Post(x,-8,11,14);Band(x,x+2,14,-8,-8,"R");}
                break;
            case 21:
                Hall(-1,4,-9,-3,4);Awning(-5,3,-1,3);
                foreach(int x in new[]{-4,-3}){Flue(x,-6,8);Native(x,0,-5,Oven);}
                Band(-4,2,0,-2,-2,"E");Band(-4,2,1,-2,-2,"PPPP....");
                Native(-1,0,-2,Air);Native(-1,1,-2,Air);Crates(5,-5);
                for(int i=-4;i<=2;i++)Put(i,3,0,i%2==0?"HHHH....":"EEEE....");
                break;
            case 22:
                Hall(0,4,-12,-2,5);
                for(int i=-1;i<=1;i++){Put(i,5,-1,"R");Put(0,5+i,-1,"R");}
                foreach(int x in new[]{-3,2})foreach(int z in new[]{-10,-7,-4}){
                    Band(x,x+1,0,z,z+1,"HHHH....");Put(x,0,z,"H");
                }
                foreach(int x in new[]{-6,5}){
                    Band(x,x+1,0,-10,-4,"BBBB....");
                    for(int z=-10;z<=-4;z+=2)Put(x,0,z,"BBBBOOOO");
                }
                break;
            case 23:
                Hall(0,6,-10,-2,5,true);
                foreach(int x in new[]{-6,-2,2,6}){
                    Pillar(x,-2,4);Band(x,x,0,-10,-2,"D");Band(x,x,1,-10,-3,"EEEE....");
                }
                Band(-6,6,1,-10,-10,"E");Band(-6,6,0,-10,-10,"B");
                foreach(int x in new[]{-5,-1,3})Band(x,x+1,0,-9,-7,"Q");
                break;
        }
    }
    internal static void Seed(Expedition save){
        var land=save.Land;
        var yard=new ColonyYard(land);
        for(int i=0;i<Names.Length;i++){
            yard.start=Front(i);
            if(Styles)yard.StylePlot(i);
            else if(i>=6)yard.Build(i);
            else yard.Band(-3,3,-1,-5,0,"G");
            for(int x=-14;x<14;x++)for(int z=6;z<=8;z++)yard.Native(x,-1,z,Flagstone);
            for(int z=-24;z<=9;z++)for(int x=11;x<=12;x++)yard.Native(x,-1,z,Flagstone);
            for(int z=1;z<6;z++)for(int x=-1;x<=1;x++)yard.Native(x,-1,z,Flagstone);
            if(!Styles)yard.Lamp(-9,4);
            var box=yard.At(-4,0,3);
            land.Set(box,Chest);land.NameChest(box,Names[i]);
        }
        // Every distinct snapshot actually present on a plot, including half
        // steps and composite blocks, gets its own reachable place in the racks.
        var seen=land.Edits.Where(e=>e.Value==CustomBlock).Select(e=>land.DesignAt(e.Key)!).ToHashSet();
        var swatches=Styles?seen.ToArray():paint.Keys.Select(k=>yard.Piece(k.ToString())).Concat(seen).Distinct().ToArray();
        for(int i=0;i<swatches.Length;i++){
            var p=Samples+new Cell(i%22*2-21,0,i/22*5);
            land.Set(p,Flagstone);land.SetDesign(p+new Cell(0,1,0),swatches[i]);
        }
        for(int x=-1;x<=1;x++)for(int z=9;z<31+swatches.Length/22*5+5;z++)
            land.Set(new(x,Y-1,z),Flagstone);
        Tile[] tools=[Table,Anvil,Forge,Oven,HandStone,SolderBench,Chest,Flagstone];
        for(int j=0;j<tools.Length;j++)land.Set(Samples+new Cell(23,0,2*j),tools[j]);
        if(Styles){
            land.Set(Samples+new Cell(2,0,2),JoinerBench);
            land.Set(Samples+new Cell(3,0,2),Stonecutter);
        }
        for(int i=0;i<save.Players.Length;i++){
            var p=save.Players[i];
            p.Creative=true;p.Palette=[Log,Planks,Cobble,Flagstone,Shingle,Glass,Chest,Hatchet,BuilderHammer];
            p.Give(FishingRod);
            p.Selected=9;p.HorizontalRegions=Styles?3:2;
            Move(land,p,6+i);
        }
    }
    internal static void Move(Valley land,ExplorerState player,int index,bool aerial=false){
        var at=index<0?Samples:Front(index);
        int distance=index<0?3:index is 7 or 10 || Styles && index is 4 or 29?21:Styles || index is 0 or 20?18:15;
        for(int s=0;s<12;s++){
            bool sideView=Styles && index is 18 or 25;
            var feet=at+new Cell(index<0?0:sideView?10:8+s%4,0,(sideView?7:distance)+s/4);
            if(aerial && index>=0){
                var above=feet+new Cell(Styles && index==7?5:3,index==7?17:12,0);
                if(land.Block(above)!=Air || land.Block(above+new Cell(0,1,0))!=Air)continue;
                player.Feet=above.Centre-new Vector3(0,.5f,0);
                player.Yaw=sideView?-.74f:Styles && index!=7?-.42f:-.48f;
                player.Pitch=Styles?index switch{
                    7=>-.155f,4 or 10 or 29=>-.135f,20 or 24 or 28=>-.24f,18 or 25=>-.39f,
                    8 or 9 or 11 or 13 or 16 or 19 or 23=>-.38f,_=>-.295f
                }:index==7?-.25f:-.39f;
                return;
            }
            if(land.Block(feet)!=Air || land.Block(feet+new Cell(0,1,0))!=Air ||
                !Valley.Solid(land.Block(feet+new Cell(0,-1,0))))continue;
            player.Feet=feet.Centre-new Vector3(0,.5f,0);
            player.Yaw=index<0?0:sideView?-.61f:-.38f;
            player.Pitch=index<0?-.18f:index==7?.39f:index==10?.32f:index is 0 or 20?.23f:.15f;
            return;
        }
    }
}

public sealed partial class WorkshopWindow
{
    static readonly bool FlatTour=KyotoKitchen.Active || Environment.GetCommandLineArgs().Contains("--colony-flat") ||
        Environment.GetCommandLineArgs().Contains("--colony-styles");
    string lastTourLabel="";
    void FlatCaption(Contact? h){
        if(KyotoKitchen.Active)return;
        int index=ColonyYard.Nearest(Walker.Feet);
        string label=index<0?"Block samples":ColonyYard.Names[index];
        if(h is {} hit){
            if(Land.DesignAt(hit.Target) is {} block){
                var colour=block.Parts[0].Colour;
                label+=" · "+ColonyYard.Materials.GetValueOrDefault(colour,"Block")+(block.FillsCell?"":" · Shaped");
            }else label+=" · "+Label(hit.Kind);
        }
        if(lastTourLabel!=label){Title=label+" · "+WindowTitle;lastTourLabel=label;}
    }
    int kitchenView;
    void TourKey(Key key){
        if(KyotoKitchen.Active){
            int n=KyotoKitchen.Views.Length;
            if(key==Key.F7){
                if(!Walker.Creative)return;
                Walker.Flight=!Walker.Flight;
                Notice(Walker.Flight?"Flight · jump to rise · sneak to descend":"Walking");
            }else{
                kitchenView=key==Key.F6?0:(kitchenView+n+(key==Key.PageUp?-1:1))%n;
                KyotoKitchen.Look(Walker,kitchenView);
                Notice(KyotoKitchen.Views[kitchenView].Label);
            }
            EndMining();OutdoorAim();Changed();Animate();return;
        }
        var count=ColonyYard.Names.Length;
        int previous=ColonyYard.Nearest(Walker.Feet);
        if(key==Key.F7){
            if(!Walker.Creative){Notice("Choose Creative for flight");return;}
            Walker.Flight=!Walker.Flight;
            if(Walker.Flight)ColonyYard.Move(Land,Walker,previous,true);
            EndMining();OutdoorAim();Changed();Animate();
            Notice(Walker.Flight?"Flight · jump to rise · sneak to descend":"Walking");
            return;
        }
        int currentTour=key==Key.F6?-1:key==Key.PageUp?(Math.Max(0,previous)+count-1)%count:(previous+1)%count;
        EndMining();ColonyYard.Move(Land,Walker,currentTour,Walker.Flight && Walker.Creative);
        OutdoorAim();Changed();
        Notice(currentTour<0?"Middle click a sample to copy":$"{currentTour+1}/{count} · {ColonyYard.Names[currentTour]}");
    }
    void PickSample(){
        if(Walker.Trace(Land) is not Contact hit)return;
        if(hit.Kind==Tile.CustomBlock && Land.DesignAt(hit.Target) is {} block)designs[NeonSeat]=block;
        else if(!Valley.CanPlace(hit.Kind))return;
        Walker.Equip(hit.Kind);DrawBelt();Changed();
        Notice("Copied · right click to place");
    }
}
