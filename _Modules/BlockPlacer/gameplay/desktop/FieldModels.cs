using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // The same 32-unit parts feed the terrain, held object and storage portrait.
    sealed partial class Batch
    {
        // Small emissive facets share a material per colour. No individual
        // light objects and no animation timer on a plant or mineral.
        public void Grove(Tile kind,int x,int y,int z,bool submerged=false){
            void Box(string tint,double a,double b,double c,double w,double h,double d)=>
                Part(x,y,z,tint,a,b,c,w,h,d);
            int seed=Math.Abs(unchecked(x*43+z*71)%7);
            if(kind==Bellcap){
                var cap=PlantRamp("plant-bellcap");
                for(int i=0;i<3;i++){
                    double a=6+9*i,c=i==1?9:21,h=i==1?21+seed:8+seed;
                    double r=i==1?8:5;
                    Box(cap[1],a-1,0,c-1,3,h,3);
                    Box(cap[5],a-r,h-2,c-r,2*r,2,r*2);
                    Box(cap[2],a-r-1,h,c-r-1,2*r+2,3,r*2+2);
                    Box(cap[3],a-r+1,h+3,c-r+1,2*r-2,2,r*2-2);
                    Box(cap[5],a-2,h+5,c-2,4,1,4);
                    Box(cap[6],a-r,h+1,c+r+.8,2,2,.7);
                }
            }else if(kind==GlowReed){
                var reed=PlantRamp("plant-glow-reed");
                for(int i=0;i<5;i++){
                    int a=5+i*5,c=7+(i*13+seed)%17,h=8+(5*i+seed)%15;
                    Box(reed[1],a,0,c,2,h,2);
                    Box(reed[3],a-2,5,c,2,6,2);
                    Box(submerged?"opaque"+reed[5]:reed[5],a-1,h-1,c-1,4,6,4);
                    Box(submerged?"opaque"+reed[6]:reed[6],a,h+5,c,2,2,2);
                }
            }else{
                CaveDetail(kind,x,y,z);
            }
        }
        void Part(int x,int y,int z,string colour,double a,double b,double c,double w,double h,double d){
            for(int i=0;i<6;i++)Quad(colour,i,x+a/32,y+b/32,z+c/32,w/32,h/32,d/32);
        }
        void Orchard(Tile kind,int x,int y,int z){
            void Box(string colour,int a,int b,int c,int w,int h,int d)=>Part(x,y,z,colour,a,b,c,w,h,d);
            const string dark="#31562A",green="#57872D",lime="#84AF32",red="#BD3722";
            switch(kind){
                case Apple:
                    Box("#852017",10,3,10,12,3,12);
                    Box("#A42110",8,6,8,16,4,16);
                    Box("#B92815",6,10,7,20,5,18);
                    Box("#CD2911",7,10,6,18,5,20);
                    Box(red,5,15,7,22,7,18);
                    Box("#E23614",7,15,5,18,7,22);
                    Box("#F04B1F",7,22,7,18,3,18);
                    Box("#F4692A",9,25,9,5,1,13);Box(red,18,25,10,5,1,12);
                    Box("#FFAF65",10,19,27,3,3,1);Box("#FFE69B",13,18,27,1,2,1);
                    Box("bark",15,25,15,2,4,2);Box("bark",14,29,15,2,2,2);
                    Box(green,17,27,13,6,2,6);Box(lime,20,29,14,6,2,4);Box(green,26,30,15,2,1,2);
                    break;
                case CarrotTop:case PotatoEye:case RipeCarrots:case RipePotatoes:
                    bool carrot=kind is CarrotTop or RipeCarrots;
                    bool mature=kind is RipeCarrots or RipePotatoes;
                    foreach(var (a,c) in new[]{(8,8),(22,12),(12,23)}){
                        int rise=mature?5:0;
                        if(mature){
                            Box(carrot?"#D75817":"#AE702B",a-4,0,c-4,8,4,8);
                            Box(carrot?"#FF9426":"#E6AB56",a-3,4,c-3,6,2,6);
                        }
                        int height=mature?(carrot?12:7):4;
                        Box(dark,a-1,rise,c-1,2,height,2);
                        Box(carrot?lime:green,a-3,rise+height-1,c-2,5,3,4);
                        foreach(int side in new[]{-1,1}){
                            int w=carrot?3:6;
                            Box(green,a+side*2-1,rise+height/2,c-1,3,3,3);
                            Box(carrot?green:dark,a+side*4-w/2,rise+height/2+2,c-w/2,w,carrot?5:2,w);
                            if(mature && !carrot)Box("#FFF0B9",a+side*4-1,14,c,2,2,2);
                        }
                    }
                    break;
                case Sprout:case GreenWheat:case RipeWheat:
                    bool ripe=kind==RipeWheat;
                    for(int i=0;i<6;i++){
                        int a=4+9*(i%3)+i%2,c=6+15*(i/3)+(i%3)*2;
                        int h=(kind==Sprout?6:ripe?24:17)-(i*3)%5;
                        Box(ripe?"#BF882F":green,a,0,c,2,h,2);
                        Box(ripe?"#DCA946":lime,a-2,h/2,c,2,Math.Max(2,h/3),2);
                        if(!ripe)continue;
                        Box("#DCA946",a,h-1,c,2,7,2);
                        Box("#DB9A34",a+1,h-2,c-1,2,3,4);
                        Box("#EEBD59",a-1,h,c-1,2,3,4);
                        Box("#DB9A34",a+1,h+2,c-1,2,3,4);
                        Box("#FFE698",a,h+5,c,1,3,1);
                    }
                    break;
                case RipeBush:case BerryBush:
                    var bush=PlantRamp("plant-berry-bush");
                    Box("bark",13,0,13,5,4,5);
                    Box(bush[1],5,4,6,22,5,20);
                    Box(bush[3],2,9,6,11,7,14);Box(bush[2],13,9,4,16,7,15);
                    Box(bush[3],6,9,20,7,7,8);Box(bush[3],13,9,19,12,7,9);
                    Box(bush[4],9,16,5,13,4,8);
                    Box(bush[3],7,16,13,13,6,10);Box(bush[4],20,16,15,6,3,8);
                    Box(bush[5],12,22,14,6,2,6);
                    if(kind==RipeBush){
                        var berry=PlantRamp("plant-ripe-bush");
                        for(int i=0;i<4;i++){
                            int a=i==0?2:i==1?25:i==2?13:9;
                            int c=i==0?13:i==1?10:i==2?24:1;
                            Box(berry[2],a,16,c,4,2,4);Box(berry[4],a,18,c,4,2,4);
                            Box(berry[8],a+1,20,c+1,2,1,2);
                        }
                    }
                    break;
                case Mushrooms:
                    var caps=PlantRamp("plant-woodland-mushrooms");
                    for(int i=0;i<3;i++){
                        int a=4+i*9,c=i==1?7:18,h=i==1?10:i==0?7:5;
                        Box(caps[7],a,0,c,4,h,4);Box(caps[4],a-2,h-1,c-2,8,2,8);
                        Box(caps[1],a-3,h+1,c-3,10,3,10);Box(caps[3],a-2,h+4,c-2,8,2,8);
                        Box(caps[5],a,h+6,c,3,1,3);
                    }
                    break;
                case Cactus:
                    DesertCactus(x,y,z);break;
                case >=CedarSapling and <=StarSapling:{
                    string wood="yard/"+Forest.Material(kind)+"/";
                    string leaf=wood+"leaves";
                    Box(wood+"bark",14,0,14,4,17,4);
                    if(kind is PineSapling or CedarSapling){
                        // A single cruciform canopy. The two arms share a centre,
                        // with no inner walls showing through transparent leaves.
                        void Panel(int face,int a,int c,int w,int d)=>
                            Quad(leaf,face,x+a/32d,y+5/32d,z+c/32d,w/32d,5/32d,d/32d);
                        for(int face=0;face<4;face++){
                            Panel(face,6,9,20,14);
                            Panel(face,9,6,14,3);
                            Panel(face,9,23,14,3);
                        }
                        for(int face=4;face<6;face++){
                            Panel(face,9,6,14,20);
                            Panel(face,6,9,3,14);
                            Panel(face,23,9,3,14);
                        }
                        Box(leaf,10,11,10,12,5,12);Box(leaf,13,16,13,6,5,6);
                    }else{
                        int spread=kind==AspenSapling?5:7;
                        Box(leaf,12-spread,7,10,10,6,9);Box(leaf,10+spread,10,13,10,6,10);
                        Box(leaf,10,14,10,12,6,12);Box(leaf,12,19,12,6,2,6);
                    }
                    break;
                }
                case Sapling:case BirchSapling:
                    var shoot=PlantRamp(kind==Sapling?"plant-sapling":"plant-birch-sapling");
                    Box(kind==Sapling?"bark":"trunk_white_side",14,0,14,4,14,4);
                    Box(shoot[0],9,6,13,6,3,6);
                    Box(shoot[2],6,9,12,8,4,7);Box(shoot[5],17,11,13,8,4,7);
                    Box(shoot[4],12,15,12,8,5,8);
                    Box(shoot[3],17,12,14,6,5,5);Box(shoot[5],7,13,13,5,2,5);
                    Box(shoot[2],13,20,13,4,2,5);
                    break;
            }
        }
        void Masonry(Tile kind,int x,int y,int z){
            void Box(string colour,double a,double b,double c,double w,double h,double d)=>Part(x,y,z,colour,a,b,c,w,h,d);
            const string iron="#494443",edge="#807268",black="#231B19",bronze="#B97139",ash="#64463A";
            if(kind==CopperRoof){
                Box("#653424",0,0,0,32,30,32);
                for(int i=0;i<4;i++)for(int j=0;j<3;j++)
                    Box((i+j)%3==0?"#A35635":"#C57743",j*10.667,30,i*8,10.55,2,7.84);
                return;
            }
            bool forge=kind==Forge;
            if(forge)foreach(int side in new[]{0,1}){
                double face=side*29;
                Box("#734226",face,7,8,3,2,16);
                for(int fold=0;fold<4;fold++)Box(fold%2==0?"#A8663C":"#59301E",face,9+fold*2,9+fold,3,2,14-fold*2);
                Box("#CC8F50",face,17,8,3,2,18);
                Box(iron,face,17,24,3,2,5);
            }
            string stone=forge?"brick":"cobbles";
            Box("flagstone",0,0,0,32,4,32);
            Box(stone,1,4,1,30,16,30);
            Box(forge?iron:"flagstone",0,19,0,32,3,32);
            // Recessed openings on either working face with a stepped lintel.
            foreach(bool front in new[]{false,true}){
                void Face(string colour,double a,double b,double w,double h,double depth,double at=0)=>
                    Box(colour,a,b,front?30+at:2-at-depth,w,h,depth);
                Face(black,7,4,18,10,1.3);
                Face(black,9,14,14,3,1.3);
                for(int i=0;i<3;i++){
                    Face(edge,4,4+i*4,3,3.8,2);
                    Face(edge,25,4+i*4,3,3.8,2);
                }
                Face(ash,8,4,16,3,1.5);
                for(int i=0;i<5;i++){
                    Face(i%2==0?"#DC5524":"#FBA237",9+i*3,5,2.5,1+i%2,1.65);
                    Face(iron,9+i*3,4,1,5,1.95);
                }
                Face(iron,7,8,18,1,2);
                Face(edge,7,14,2,3,2);Face(edge,23,14,2,3,2);
                Face("limestone",8,17,16,2,2);
                Face(bronze,14,16,4,3.3,2);
            }
            if(forge){
                Box(black,2,22,2,28,3,28);
                Box("stone_coal",4,25,4,24,2,24);
                for(int i=0;i<4;i++){
                    double a=i*6.5+4;
                    Box(i%2==0?"#E85A26":"#FFA432",a,27,7+i%2*4,3.5,.45,12);
                }
                foreach(int b in new[]{0,28}){
                    Box(iron,b,22,0,4,7,32);Box(edge,b,29,0,4,1,32);
                    Box(iron,4,22,b,24,6,4);
                    Box(iron,b+1,3,1,2.5,16,30);
                    foreach(int c in new[]{1,28})Box(bronze,b+1,30,c,2,1,2);
                }
            }else{
                Box("clay",2,22,2,28,3,28);
                Box("clay",5,25,5,22,3,22);Box("flagstone",8,28,7,16,1,18);
                Box(iron,12,29,11,8,2,10);Box(edge,11,31,10,10,1,12);
                Box(black,13,31.6,12,6,.5,8);
            }
        }
    }
}
