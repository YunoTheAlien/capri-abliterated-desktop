using System.Windows.Controls;
using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly Dictionary<Tile,Model3D> inventoryModels=[];
    // Use the projected extent so long tools, oversized facades and tiny finds
    // share one tile without cropping the ends or enlarging their hit areas.
    internal static Viewport3D Framed(Model3D shape,int size,Vector3D eye,double padding=1.09){
        var b=shape.Bounds;
        var mid=b.Location+new Vector3D(b.SizeX,b.SizeY,b.SizeZ)*.5;
        eye.Normalize();
        var right=Vector3D.CrossProduct(new(0,1,0),eye);right.Normalize();
        var up=Vector3D.CrossProduct(eye,right);
        double Span(Vector3D axis)=>Math.Abs(axis.X)*b.SizeX+Math.Abs(axis.Y)*b.SizeY+Math.Abs(axis.Z)*b.SizeZ;
        var view=new Viewport3D{Width=size,Height=size,ClipToBounds=true,IsHitTestVisible=false,
            Camera=new OrthographicCamera(mid+eye*10,-eye,up,Math.Max(Span(right),Span(up))*padding)};
        Light(view);view.Children.Add(new ModelVisual3D{Content=shape});return view;
    }
    internal static Model3D? InventoryShape(Tile kind){
        if(!inventoryModels.TryGetValue(kind,out var model)){
            var b=new Batch();
            if(Valley.Wind(kind) || kind is SailFrame or SailSheet)
                return inventoryModels[kind]=LandView.WindPart(Valley.Wind(kind)?WindRotor:kind);
            if(kind==BevelGear){
                var pair=new Model3DGroup{Children={driveGear.Value,drivenGear.Value}};
                pair.Freeze();
                return inventoryModels[kind]=pair;
            }
            if(kind==VerticalShaft){
                b.Spindle();
                return inventoryModels[kind]=b.Build().Terrain;
            }
            if(kind is PackedTrain or PackedCart)return inventoryModels[kind]=kind==PackedTrain?StandingStock(false,true):RailSample("cart");
            if(Valley.BatteryCapacity(kind)>0 || UpgradeItems.IsUpgrade(kind) || kind is >=TinGrit and <=NickelGrit)b.DeviceArt(kind,0,0,0,0,true);
            else if(kind==MillFront)b.VillageArt(kind,0,0,0);
            else if(kind==MillCasting){
                b.CastArt(MillCasting,0,0,0);
                b.CastArt(Crucible,-5,6.45,-3);
            }
            else if(kind is Wheel3 or Wheel5 or Wheel7)b.WheelIcon(Valley.WheelRadius(kind));
            else if(kind==ChargedCrystal || Wildlife.Crystals.ContainsKey(kind))b.SoulGem(kind);
            else if(!b.WorkshopItem(kind) && !b.Gathering(kind) && !b.FoodIcon(kind))return null;
            inventoryModels[kind]=model=b.Build().Terrain;
        }
        return model;
    }
    internal static Viewport3D InventoryModel(Tile kind,int size){
        var model=InventoryShape(kind)??throw new ArgumentOutOfRangeException(nameof(kind),kind,"Missing inventory model");
        var eye=kind switch{
            Wheel3 or Wheel5 or Wheel7 or MillFront or CastGear=>new Vector3D(1.7,1.1,5),
            BevelGear=>new(3,2.8,-4),
            SoulBattery or RadiantBattery=>new(1.6,1.5,5),
            SoulCrystal or BlueCrystal or RadiantCrystal or ChargedCrystal=>new(1,.7,5),
            DriveBelt or BerryTart or ApplePie or RawMeat or Roast or VegetableSoup or MeatStew or MetalPlate=>new(2,4,4),
            Stick or Fibre or Feather or AnimalBone or AnimalTooth or AnimalClaw=>new(1,1,5),
            _=>new(2,2.4,4)
        };
        return Framed(model,size,eye);
    }

    sealed partial class Batch
    {
        public void WheelIcon(int radius){
            int count=radius switch{1=>8,2=>12,_=>16};
            string rim=radius switch{1=>"#B4622B",2=>"#647686",_=>"#D19335"};
            string wood=radius==1?"#E69B51":radius==2?"#9F542B":"#683C29";
            double length=radius*3+5,arc=2*14*Math.Tan(Math.PI/count);
            for(int i=0;i<count;i++){
                double angle=i*360d/count,r=angle*Math.PI/180;
                double x=-Math.Sin(r),y=Math.Cos(r);
                C(i%2==0?wood:"#95512A",14*x,14*y-1.6,0,arc*.91,3.2,length,roll:angle);
                foreach(int s in new[]{-1,1}){
                    double z=s*length*.46;
                    C(rim,x*12,y*12-1.3,z,arc*.94,2.6,2,roll:angle);
                    if(i%2==0){
                        C(wood,6*x,6*y-6,z,2.2,12,1.9,roll:angle);
                        C("#FFE3A0",x*12,y*12-.7,z+s*1.1,1.4,1.4,.7);
                    }
                }
                if(radius==3)C("#A16F36",x*8,y*8-.7,length*.51,arc*.67,1.4,1.4,roll:angle);
            }
            C("#482E27",0,-4,0,8,8,length+2);
            C(rim,0,-3,length*.5+1,6,6,3);C("#FFDA86",0,-1.6,length*.5+3,3.2,3.2,2);
        }
        public void SoulGem(Tile kind){
            int tier=kind==SoulCrystal?0:kind==BlueCrystal?1:2;
            string baseColour=tier==0?"#417177":tier==1?"#1668B7":"#6145AC";
            string facet=tier==0?"#7AC6B8":tier==1?"#20CDFC":"#66FFEB";
            string metal=tier==0?"#96603B":tier==1?"#B1C6D9":"#E6AB41";
            if(kind==ChargedCrystal){baseColour="#143C69";facet="#34FFCE";metal="#D68045";}
            C("#463342",0,0,0,7,9,7);C(metal,0,1,0,9,3,9);
            C("#233650",0,7,0,14,9,13);
            C(metal,0,7,0,15,2,14);C(metal,0,14,0,16,3,15);
            C(facet,0,10,7,4,4,1,roll:45);
            C(baseColour,0,16,0,11,11,10);
            C(facet,-1,17,1,8,11,10);
            C("#CDFFFF",-3,19,6,2,7,1);
            for(int i=0;i<3;i++)C(i==2?"#DDFFFF":facet,0,27+i*2,0,9-3*i,2,9-3*i);
            if(tier>0)foreach(int s in new[]{-1,1}){
                C(metal,s*8,11,0,3,9,6,roll:-s*22);
                C(facet,s*10,17,0,4,4+tier*2,4,roll:-s*22);
                C("#DFFFFF",s*11,20+tier*2,0,2,3,2,roll:-s*22);
                if(tier==2){
                    C(metal,s*9,8,1,8,2,4,roll:s*25);
                    C("#EFFFFF",s*14,24,0,1.1,7,1);
                    C("#EFFFFF",s*14,26.9,0,5,1.2,1);
                }
            }
        }
        public bool WorkshopItem(Tile t){
            const string iron="#77828D",bright="#D8E4E6",dark="#37394B",oak="#9E582C",gold="#E8B449";
            switch(t){
                case CastGear:
                    for(int i=0;i<12;i++){
                        double a=i*Math.PI/6,x=-Math.Sin(a),y=Math.Cos(a);
                        C(iron,x*10,y*10-2.5,0,6,5,5,roll:i*30);
                        C("#A5B1BC",x*14,y*14-2,0,4,4,5,roll:i*30);
                        if(i%3==0)C(dark,x*5,y*5-5,0,4,10,4,roll:i*30);
                    }
                    C("#965531",0,-4,0,8,8,8);C(gold,0,-3,4,6,6,1);C(dark,0,-1.5,5,3,3,1);break;
                case Axle:case Clutch:
                    C(t==Axle?oak:iron,0,0,0,31,5,5);
                    foreach(int s in new[]{-1,1}){
                        C(t==Axle?"#693F2C":dark,s*9,-1,0,3,7,7);
                        C(t==Axle?"#D6A269":bright,s*10,-.5,0,1,6,6);
                        if(t==Clutch){
                            C(iron,s*4,-5,0,4,15,15);C(dark,s*4,-3,0,4.2,11,17);
                            C("#C2723D",s*2,-4,0,2,13,13);
                            C(gold,s*4,2,9,2,2,1);
                        }
                    }
                    break;
                case DriveBelt:
                    foreach(int s in new[]{-1,1}){
                        C("#583423",0,0,7*s,17,6,2);
                        for(int i=-3;i<=3;i++){
                            double a=i*Math.PI/7;
                            C("#925838",s*(8+7*Math.Cos(a)),0,7*Math.Sin(a),2.6,6,3.5,yaw:-s*i*180d/7);
                        }
                        for(int j=-2;j<=2;j++)C("#B37449",j*3.5,0,s*5.5,1.7,5,2);
                    }
                    break;
                case IronIngot:case GoldIngot:case CopperIngot:case Steel:
                    var (baseMetal,shine)=t switch{
                        GoldIngot=>("#CD7219","#FFDF5A"),CopperIngot=>("#B34A25","#F99A52"),
                        IronIngot=>("#898582","#E6DDD2"),_=>("#4E6072","#ABBDCE")};
                    C(baseMetal,0,0,0,28,5,13);C(shine,0,5,0,25,4,11);
                    C(baseMetal,0,9,0,21,1,8);C(shine,-2,10,0,16,.5,6);
                    if(t==Steel)foreach(int s in new[]{-1,1})C(dark,s*7,0,0,2,10,13.2);
                    break;
                case MetalPlate:
                    for(int i=0;i<3;i++){
                        C(iron,i-1,i*3,0,25,2.7,19);C(bright,i-1,i*3+2.7,0,25,.3,19);
                    }
                    break;
                case Rivets:
                    foreach(var (x,z) in new[]{(-7,-3),(6,-4),(1,7)}){
                        C(dark,x,0,z,5,11,5);C(iron,x,10,z,10,3,10);C(bright,x,13,z,7,2,7);
                    }
                    break;
                default:return false;
            }
            return true;
        }
    }
}
