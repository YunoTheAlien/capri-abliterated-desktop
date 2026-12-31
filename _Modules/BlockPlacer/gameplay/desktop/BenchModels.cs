using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    readonly Dictionary<Cell,ModelVisual3D> restingParts=[];
    internal void HideRestingPart(Cell at){
        if(restingParts.Remove(at,out var old))View.Children.Remove(old);
    }
    internal void ShowRestingPart(Cell at){
        HideRestingPart(at);
        if(land.RestingPart(at) is not {} work || work.Complete)return;
        var shape=WorkModel(work);
        var child=new ModelVisual3D{Content=shape,Transform=OnAnvil(at,shape)};
        restingParts[at]=child;View.Children.Add(child);
    }
    internal static Transform3D OnAnvil(Cell pos,Model3D shape){
        // Leave clearance inside the 16 by 14 face, away from the horn.
        var bounds=shape.Bounds;
        double scale=Math.Min(.46,Math.Min(14d/32/bounds.SizeX,12d/32/bounds.SizeZ));
        var move=new Transform3DGroup();
        move.Children.Add(new ScaleTransform3D(scale,scale,scale));
        move.Children.Add(new TranslateTransform3D(pos.X+18d/32-scale*(bounds.X+bounds.SizeX/2),
            pos.Y+26d/32+.001-scale*bounds.Y,pos.Z+.5-scale*(bounds.Z+bounds.SizeZ/2)));
        return move;
    }
    static readonly Dictionary<Tile,Model3D> partIcons=[];
    static Model3D? PartShape(Tile tile){
        if(!partIcons.TryGetValue(tile,out var shape)){
            var b=new Batch();
            switch(tile){
                case EtchingTank:case EtchedBoard:case Etchant:case WoodWheel:case SandMould:case GearMould:case PouredGear:case HotCrucible:case BuildSite:
                    b.CastArt(tile,0,tile is EtchingTank or BuildSite or Etchant or HotCrucible?-11:-3,0);break;
                case FlintAxeHead:case FlintPickHead:b.FlintHead(tile);break;
                case IronPickHead:b.PickHead();break;
                case IronBlade:case SwordGuard:case Pommel:case SwordGrip:b.SwordPart(tile);break;
                case ComputerCase:b.Case();break;
                case CustomBlock:
                    b.C("#935931",0,-8,0,22,8,22);b.C("#DFA459",0,0,-5.5,22,8,11);break;
                case CpuCard:
                    b.C("#166762",0,0,0,20,2,20);
                    b.C("#B88643",0,1.4,0,16,.8,16);b.C("#CCD3D2",0,2.4,0,14,1.2,14);
                    for(int i=-8;i<=8;i+=2)foreach(int sign in new[]{-1,1}){
                        b.C("#F8CA66",i,1.2,sign*9,1,.4,1);b.C("#F8CA66",sign*9,1.2,i,1,.4,1);
                    }
                    b.C("#6D777E",-5,3.2,-5,2,.4,2);break;
                case MemoryCard:
                    b.C("#25695A",0,0,0,29,1.6,11);
                    for(int i=-12;i<=12;i+=5)b.C("#202935",i,1.8,-1,4,2,6);
                    for(int i=-13;i<=13;i+=2)if(i!=-3)b.C("#E7AD51",i,0,6,1.4,1,1.2);
                    break;
                case MagiDrive:
                    b.C("#404856",0,0,0,24,6,17);b.C("#C6C2AB",0,3.6,0,23,1.2,16);
                    b.C("#31364D",-3,4.6,0,11,1,10);b.C("#85DEF3",-3,5.5,0,6,1,6);
                    for(int i=-4;i<=4;i+=2)b.C("#CCA254",12.5,0,i,1,2,1);
                    break;
                case GraphicsCard:case Motherboard:
                    b.Circuit(tile,[new(-8,-4),new(4,2),new(9,-4)]);break;
                case SolderIron:
                    b.C("#885029",-7,0,0,14,6,6);b.C("#D78A46",-8,1,0,8,5.5,5.8);
                    b.C("#262D36",0,-1,0,3,8,8);b.C("#ADB6BE",6,1,0,10,3.5,3.5);
                    b.C("#DF8C4B",13,2,0,6,1.8,1.8);break;

                case ChipCore:
                    b.C("#433463",0,-2,0,18,4,17);b.C("#866BDD",0,2,0,14,.6,13);
                    b.C("#D2ADF8",0,2.6,0,8,.6,8);break;
                case GearCasting:b.Gear("#90624C");break;
                case ChiselBlank:b.C("#636B79",0,-2,0,29,4,6);b.C("#A6B2B9",0,2,0,29,.3,1);break;

                default:return null;
            }
            partIcons[tile]=shape=b.Build().Terrain;
        }
        return shape;
    }
    internal static Viewport3D PartIcon(Tile tile,int size){
        var shape=PartShape(tile)??throw new ArgumentOutOfRangeException(nameof(tile));
        var v=new Viewport3D{Width=size,Height=size,IsHitTestVisible=false};
        var dir=new Vector3D(-1,-4,-2);
        v.Camera=new OrthographicCamera(new Point3D(0,tile==ComputerCase?-.15:0,0)-dir,dir,new(0,1,0),1.22);
        Light(v);v.Children.Add(new ModelVisual3D{Content=shape});
        return v;
    }

    internal static double ContactHeight(CraftWork w,int i)=>w.Task switch{
        Operation.Chip when w.Product is FlintAxeHead or FlintPickHead=>2.92,
        Operation.Solder=>2.34,Operation.Rivet=>w.Left(i)>0?1.36:.77,
        Operation.Hammer=>w.Left(i)==0?.06:.23+.39*w.Left(i),
        Operation.Join when w.Product==IronSword=>.88,
        Operation.Trim or Operation.Grind or Operation.File=>.66,
        Operation.Sand=>.24,Operation.Bind=>.33,Operation.Mix=>.32,_=>.12
    };
    // The large wooden pattern and both metal finishes share a 14-tooth rim.
    // One gesture may form adjacent teeth. The number of gestures is unchanged.
    internal const int GearTeeth=CraftWork.GearTeeth;
    internal static int CutSlots(CraftWork w)=>GearTeeth*(w.Required-w.Remaining)/w.Required;
    internal static Model3D WorkModel(CraftWork work){
        var b=new Batch();
        b.Piece(work);
        b.FinishSurface(work);
        return b.Build().Terrain;
    }
    internal static Model3D WorkTool(CraftWork w){
        var kind=w.RequiredTool;
        var shape=w.Task==Operation.File && w.Product!=CastGear?StationImplement("File"):
            IsTool(kind)?Tool(kind):StationImplement(w.Task switch{
            Operation.File=>"File",Operation.Grind=>"Shaping stone",
            Operation.Sand=>"Hammerstone",_=>w.StationTool});
        var m=Matrix3D.Identity;
        m.Translate(new(-shape.Tip.X,-shape.Tip.Y,-shape.Tip.Z));
        bool hammer=shape.Tip.X<0;
        bool cutting=w.StationTool=="Saw" || w.Task==Operation.File || kind is IronChisel or StoneChisel;
        double size=hammer?.55:w.Task==Operation.Chip?.68:cutting?.55:.48;
        m.Scale(new(size,size,size));
        m.Rotate(new Quaternion(new Vector3D(0,0,1),hammer?84:w.Task==Operation.Chip?137:cutting?119:151));
        m.Rotate(new Quaternion(new Vector3D(0,1,0),hammer?-49:cutting?22:-32));
        return new Model3DGroup{Children={shape.Body},Transform=new MatrixTransform3D(m)};
    }
    sealed partial class Batch
    {
        const string ironBody="#555E6A",ironRim="#97A5B3",copperPath="#E59B59",oakBoard="#985A30";
        public void Circuit(Tile kind,IReadOnlyList<CraftWork.Site> sites){
            if(kind==MagiChip){
                foreach(var p in sites){
                    C("#151C27",p.X,0,p.Z,4.7,1.8,4.5);
                    C("#65528A",p.X,1.8,p.Z,3.6,.24,3.5);
                    foreach(int side in new[]{-1,1})for(int i=-1;i<=1;i++)
                        C(copperPath,p.X+side*2.8,.08,p.Z+1.25*i,2,.28,.66);
                }
                return;
            }
            bool gpu=kind==GraphicsCard;
            double w=gpu?32:26,d=gpu?15:23;
            C("#142F2B",0,-2,0,w,1.4,d);
            C(gpu?"#184965":"#216451",0,-.6,0,w,.6,d);
            // Fixed connector rails leave a recognisable outline. Trace routes
            // terminate at the actual generated packages, including their legs.
            for(int i=0;i<18;i++)C("#E8BC55",-10+i*.94,0,d/2-.6,.64,.29,1.5);
            if(gpu){
                C(ironRim,-16,-3,0,1,7,17);
                foreach(int z in new[]{-4,2})C("#242535",-16.5,1,z,2,2.4,4.5);
                for(int i=0;i<9;i++)C("#232934",14,0,i*1.45-6,1.7,1.15,1);
            }else{
                C(ironRim,-12,0,-4,2.4,3,13);
                for(int i=0;i<3;i++)C(i==1?"#334E58":"#DACAA0",9+i*1.42,0,0,.95,1.6,17);
                C("#D1BF94",-1,0,9,15,1,1);
            }
            int index=0;
            foreach(var p in sites){
                double rail=gpu?13:8.4;
                for(int i=-1;i<=1;i++){
                    double end=p.X+i*.7,turn=p.Z+(p.Z<0?2.8:-2.8)+i*.35;
                    C(copperPath,(end+rail)/2,.01,turn,Math.Abs(rail-end)+.2,.14,.2);
                    C(copperPath,end,.01,(p.Z+turn)/2,.21,.14,Math.Abs(p.Z-turn));
                }
                double width=index++==0?5.7:4.6;
                C("#142327",p.X,.16,p.Z,width,1.7,4.35);
                C("#404959",p.X,1.86,p.Z,width-.5,.22,3.96);
                foreach(int side in new[]{-1,1})for(int i=-2;i<=2;i++)
                    C(ironRim,p.X+side*width*.5,.2,p.Z+i*.76,1,.6,.4);
            }
        }
        public void Case(){
            C("#252E37",0,-11,0,25,10,19);
            C(ironBody,0,-1,0,26,1,20);
            foreach(int z in new[]{-8,8})C(ironRim,0,0,z,26,.2,3);
            foreach(int x in new[]{-12,12})C(ironRim,x,-11,0,1.6,11,20);
            for(int i=0;i<10;i++)C("#242B33",i*1.42-8,.01,0,.86,.2,7);
            for(int i=0;i<3;i++)C("#121C27",-4,-9+i*2.45,9.5,12,1.7,1);
            C("#49D3BC",8,-5,9.5,2,1,1);
        }
        public void Gear(string body){
            for(int i=0;i<GearTeeth;i++){
                double a=i*Math.Tau/GearTeeth;
                C(body,Math.Cos(a)*7,-2.8,Math.Sin(a)*7,8,2.8,5.7,yaw:-360d*i/GearTeeth);
                C(body,Math.Cos(a)*12,-2.7,Math.Sin(a)*12,4.4,2.65,3,yaw:-360d*i/GearTeeth);
            }
        }
        public void Piece(CraftWork work){
            var item=work.Product;
            if(item==GearCasting && work.Complete){WheelBlank(work);return;}
            if(item is FlintAxeHead or FlintPickHead){FlintHead(item,work);return;}
            if(item is IronPick or Tile.Pick or Hatchet){
                // Lay the held tool on its side. The binding guides sit at the neck.
                var pose=Matrix3D.Identity;
                pose.Rotate(new Quaternion(new(1,0,0),-90));
                pose.Translate(new(0,-2.4/32,9d/32));
                (produce??=[]).Add(new Model3DGroup{Children={Tool(item,!work.Complete && item is (Tile.Pick or Hatchet)).Body},Transform=new MatrixTransform3D(pose)});
                return;
            }
            if(item is IronSword or SwordGrip){SwordPart(item,work);return;}
            switch(work.Task){
                case Operation.Solder:Circuit(item,work.Sites);return;
                case Operation.Rivet:
                    if(item==ComputerCase)Case();
                    else{
                        Gear(ironBody);
                        foreach(int z in new[]{-8,8})C(ironRim,0,0,z,26,.2,3);
                        C(ironRim,0,-5,0,6,7,6);
                    }
                    return;
                case Operation.Sand:
                    C("#CD9D5D",0,-4,0,29,3.5,29);
                    var sand=new Random(work.Seed);
                    for(int k=0;k<140;k++)
                        C(k%3==0?"#AE7C4A":"#DFB573",sand.NextDouble()*27-13.5,-.5,
                            sand.NextDouble()*27-13.5,.12+sand.NextDouble()*.46,.15,.23,yaw:k*47);
                    foreach(int i in new[]{-1,1}){
                        C(oakBoard,15*i,-5,0,2,5,32);C(oakBoard,0,-5,15*i,28,5,2);
                    }
                    if(item==GearCasting)Gear("#966336");
                    else C(oakBoard,0,0,0,23,.15,5);
                    return;
                case Operation.Hammer:
                    if(item==IronGear)WheelBlank(work);
                    else Billet(work);
                    return;
                case Operation.Trim:case Operation.File:case Operation.Cut:case Operation.Grind:
                    if(item==IronChisel){
                        // Same wrapped tool as in hand. Register the cutting edge, not the
                        // centre of the grip, against the three grinding contacts.
                        var tool=Tool(IronChisel);
                        var pose=Matrix3D.Identity;
                        pose.Translate(new(0,-tool.Tip.Y,0));
                        pose.Rotate(new Quaternion(new(1,0,0),-90));
                        pose.Scale(new(1.5,1.5,1));
                        pose.Translate(new(0,0,work.Sites[0].Z/32));
                        (produce??=[]).Add(new Model3DGroup{Children={tool.Body},Transform=new MatrixTransform3D(pose)});
                        for(int i=0;i<work.Sites.Count;i++){
                            var p=work.Sites[i];
                            if(work.Left(i)>0)C("#6D625A",p.X*.9,-.51,p.Z+.3,2.7,1.02,.6);
                        }
                        return;
                    }
                    WheelBlank(work);return;
                case Operation.Mix:
                    for(int i=0;i<12;i++){
                        double a=i*Math.PI/6;
                        C("#744321",Math.Cos(a)*10,-4,Math.Sin(a)*10,2,4.3,5.7,yaw:-30*i);
                        C(i%2==0?"#B19752":"#9D723C",Math.Cos(a)*5,-3,Math.Sin(a)*5,9,3,6,yaw:-30*i);
                    }
                    return;
                case Operation.Bind:
                    C(oakBoard,0,-3,0,28,3,4);C(ironBody,10,-5,0,6,5,15);
                    for(int i=0;i<work.Sites.Count;i++){
                        var p=work.Sites[i];
                        if(work.Left(i)>0)C("#663B20",p.X,0,0,1.55,.08,4);
                        else for(int j=-1;j<=1;j++)C(j==0?"#AF753F":"#DFB574",p.X+j*.58,-3,0,.58,3.24,5,yaw:10);
                    }
                    return;
                case Operation.Split:
                    for(int i=0;i<work.Sites.Count;i++){
                        double x=29*((i+.5)/work.Sites.Count-.5);
                        double width=29d/work.Sites.Count;
                        bool split=work.Left(i)==0;
                        for(int j=-1;j<=1;j++){
                            C(j==0?"#CB8546":oakBoard,x,-4,(split?4.6:4)*j,width,4,split?3.85:4);
                            for(int k=0;k<3;k++)
                                C(j==0?"#AC6330":"#844321",x+.7,.01,(split?4.6:4)*j+k-1,width*.66,.03,.08,yaw:(k-1)*3);
                        }
                    }
                    return;
                case Operation.Join:
                    for(int i=-1;i<=1;i++)C(oakBoard,i*9,-3,0,8.7,2,18);
                    foreach(int z in new[]{-5,5})C("#CF924D",0,-1,z,28,1,4);return;
                case Operation.Stoke:
                    C("#481F17",0,-4,0,29,3,17);
                    for(int i=-4;i<=4;i++)C(i%2==0?"#DB501F":"#75351C",i*3,-1,0,2.7,1,15);
                    return;
                default:
                    for(int i=-1;i<=1;i++)C(work.Task==Operation.Chip?"#7A7770":"#926445",i*8,-4,0,8,4,14-i*2);
                    return;
            }
        }
    }
}
