using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        public bool Gathering(Tile t){
            const string bone="#F6E1BD",shadow="#B98D65",wood="#9E582C",gold="#E4A134";
            switch(t){
                case Pebble:case LooseGravel:case Clay:case CoalPiece:case RawIron:case RawCopper:case RawGold:
                    var (rock,face)=t switch{
                        Pebble=>("#897D72","#C5BAAA"),LooseGravel=>("#665F58","#A6A39D"),Clay=>("#A74C31","#D68352"),
                        CoalPiece=>("#1D1924","#413A46"),RawIron=>("#76635B","#E3CDB7"),RawCopper=>("#694E44","#EF8749"),
                        _=>("#665054","#FFCB36")};
                    bool ore=t is RawIron or RawCopper or RawGold;
                    int count=t==LooseGravel?11:t==Clay?2:ore?4:5;
                    for(int i=0;i<count;i++){
                        int w=t==LooseGravel?5+i%3:t==Clay?15-i*5:11-i;
                        double a=i*2.39,x=Math.Sin(a)*(i==0?0:8),z=Math.Cos(a)*(i==0?0:7);
                        int y=i==0?4:0;
                        C(rock,x,y,z,w+2,w*.68,w);
                        C(face,x,y+w*.65,z,w,w*.33,w-2);
                        if(ore){
                            C(face,x+1,y+1,z+w*.49,w*.38,w*.72,2);
                            C("#FFF0BC",x-1,y+w,z,3,.6,3);
                        }
                    }
                    break;
                case Stick:
                    C(wood,0,9,0,31,4,4,roll:36);C("#DA9352",1,12,2,23,1,1,roll:36);
                    C("#794022",5,15,0,3,7,3,roll:17);C("#F9CB8B",4,22,0,3,1,3);
                    break;
                case Bark:
                    for(int i=-2;i<=2;i++){
                        C(i%2==0?wood:"#733C24",i*4,2*i*i,0,5,3,23-2*Math.Abs(i),roll:i*20);
                        C("#D78745",i*4,2*i*i+3,0,3,1,19-2*Math.Abs(i),roll:i*20);
                    }
                    break;
                case Flint:case Shard:case IceShard:case Gem:
                    var (shade,light)=t switch{
                        Flint=>("#413C42","#897B71"),Shard=>("#93B7B6","#D2EEE6"),
                        IceShard=>("#4289C2","#8CDAFA"),_=>("#549ED8","#BEEFFF")};
                    for(int i=0;i<6;i++){
                        int w=t==Gem?5+4*Math.Min(i,6-i):15-2*i;
                        C(i%2==1?shade:light,t==Gem?0:i*2,i*3,0,w,3,t==Gem?w:7);
                        C(light,t==Gem?-2:i*2-2,i*3,(t==Gem?w:7)*.5,3,3,1);
                    }
                    if(t is Shard or IceShard){
                        C(light,-8,0,4,7,9,4,roll:25);C(shade,13,0,3,6,6,5,roll:-26);
                    }
                    break;
                case LooseBrick:
                    C("#AE4930",0,0,0,24,10,12);C("#E27648",0,10,0,23,1,11);
                    for(int i=-1;i<=1;i++)C("#793224",i*6,11,0,3,.4,5);break;
                case Fibre:
                    for(int i=-2;i<=2;i++){
                        C(i%2==0?"#78913A":"#D7BA51",i*3,0,0,3,25-Math.Abs(i),5,roll:-i*8);
                        C("#A7B13F",i*2,1,3,2,20,2,roll:i*5);
                    }
                    C("#8E4E2C",0,10,0,18,5,11);C(gold,0,11,0,19,2,12);break;
                case Bone:case AnimalBone:
                    for(int s=t==Bone?-1:0;s<=(t==Bone?1:0);s++){
                        int x=s*10,h=t==Bone?11-s*3:20;
                        C(shadow,x,1,0,6,h,6);C(bone,x,1,1,5,h,5);
                        C("#FFF4DC",x-1,2,3.5,2,h-1,1);
                        foreach(int j in new[]{-1,1}){
                            C("#DBC096",x,h-1,0,9,3,7);
                            C(bone,x+j*2.7,h,0,5,5,8);
                            C("#FFF1D6",x+j*2.7,h+5,0,4,1,6);
                            if(t==AnimalBone){
                                C("#DBC096",x,0,0,9,3,7);
                                C(bone,x+j*2.7,-3,0,5,5,8);
                            }else C(shadow,x+j*1.5,0,0,2,2-j,4);
                        }
                    }
                    break;
                case AnimalClaw:case AnimalTooth:
                    bool claw=t==AnimalClaw;
                    for(int i=0;i<7;i++){
                        double x=claw?(6-i)*(6-i)*.32:(6-i)*.36,w=3.6+i*1.65;
                        C(claw?"#503132":"#D7AE82",x,i*3,0,w,3.2,w);
                        C(claw?i<2?"#F2C686":"#A46038":bone,x-.6,i*3,.7,w-1,3.2,w);
                        C(claw?"#EDAB62":"#FFF5DF",x-w*.25,i*3,w*.5+.7,1.8,3,1);
                    }
                    C(claw?"#864932":shadow,0,21,0,15,4,14);
                    C(claw?"#CA804A":"#EAC598",0,25,0,13,1,12);
                    foreach(int s in new[]{-1,1})C(shadow,s*4,26,0,4,claw?1:5,7);
                    break;
                case Shell:
                    for(int i=-3;i<=3;i++){
                        int h=19-i*i;
                        C(i%2==0?"#F19872":bone,i*3,0,0,4,h,6,roll:-i*12);
                        C("#FFF3CC",i*3,2,3,1,h-3,1,roll:-i*12);
                    }
                    C(shadow,0,0,0,11,5,8);break;
                case Fur:
                    for(int i=-4;i<=4;i++){
                        int width=Math.Abs(i),start=width==4?0:-9+width;
                        int end=width==4?12:width==3?15:width==2?10:14-width*2;
                        C("#663821",i*3,0,(start+end)*.5,3,3,end-start);
                        for(int j=start;j<end-2;j+=3){
                            int n=(j+15+i*i)%5;
                            string colour=width==4 || j>=end-5?"#F7D09E":width<2?"#8D472A":n<2?"#CB7840":"#E89650";
                            C(colour,i*3,2,j+1,3,2+n*.55,4,18);
                        }
                    }
                    break;
                case Feather:
                    for(int i=0;i<10;i++){
                        int x=i*i/12,w=9-Math.Abs(i-4);
                        foreach(int s in new[]{-1,1}){
                            int length=i==(s>0?5:3)?w-4:w;
                            C(i>7?"#684B43":i<3?shadow:s<0?"#D6B694":bone,
                                x+s*length*.5,6+i*2.8,0,length,3,2,roll:20*s);
                        }
                        C("#FFF5DA",x,5+i*2.8,1,2,3.2,2);
                    }
                    C("#DEC097",0,0,1,2,6,2);break;
                case AnimalFat:
                    C("#F2B883",0,0,0,22,6,13);C("#FFF0C3",-2,6,0,17,5,12);
                    C("#FFDAA5",2,11,-1,12,3,9);C("#DB865E",6,2,6,7,3,2);break;
                default:return false;
            }
            return true;
        }

        public bool FoodIcon(Tile t){
            const string crust="#BD6123",wheat="#E6A333",cream="#FFE3A0";
            switch(t){
                case VegetableSoup:case MeatStew:
                    bool stew=t==MeatStew;
                    C("#67351C",0,0,0,13,3,13);
                    for(int i=0;i<12;i++){
                        double a=i*Math.PI/6,x=Math.Sin(a),z=Math.Cos(a);
                        C(i%3==0?"#824421":"#985127",9*x,2,9*z,5.4,6,3,yaw:30*i);
                        C(i%2==0?"#AD6430":"#BD7238",10*x,8,10*z,5.8,3,2,yaw:30*i);
                    }
                    for(int i=-1;i<=1;i++)C(stew?"#914021":"#DB8029",0,6,i*5,i==0?18:14,3,5);
                    C("#F59627",-5,9,-2,4,2,3,yaw:-20);C("#FFB239",4,9,3,4,1.8,3,yaw:20);
                    C(cream,-1,9,5,4,1.4,3);C(stew?"#713420":"#FCC755",2,9,-4,5,2,4,yaw:15);
                    C(stew?"#A0502B":"#FBD070",-2,9,0,4,2.4,4,yaw:-18);
                    C("#779535",4,9,-1,3,1.6,2);C("#558538",-5,9,3,2,1.4,3,yaw:30);
                    break;
                case RawMeat:case Roast:
                    bool cooked=t==Roast;
                    C(cooked?"#763923":"#BD4145",0,0,0,23,6,13);
                    C(cooked?"#A6572D":"#FFC391",-3,1,0,16,6,19);
                    C(cooked?"#B9682E":"#E95A50",-3,7,0,12,1,15);
                    C(cooked?"#BE7535":"#AD2E3A",8,5,0,11,2,10);
                    if(cooked)for(int i=-1;i<=1;i++)C("#572318",i*5,8,0,2,1,14,yaw:25);
                    else{C(cream,-6,8,0,6,1,6);C("#A13A37",-6,9,0,3,.5,3);}
                    break;
                case Wheat:
                    for(int i=-2;i<=2;i++){
                        double x=i*3,h=16-Math.Abs(i)*2;
                        C("#A56826",x,0,0,2,h+6,3,roll:-i*6);
                        for(int j=0;j<4;j++)C(j%2==0?cream:wheat,x+i+(j%2-.5)*2,h+j*3,0,3.8,4,5,roll:j%2==0?25:-25);
                    }
                    C("#955123",0,6,0,16,5,8);C("#FED776",0,7,0,17,2,9);break;
                case Mushroom:
                    C("#D6A265",0,0,0,11,13,10);C(cream,0,2,3,9,10,6);
                    C("#8C4220",0,12,0,23,5,21);C(crust,0,17,0,19,4,17);
                    C("#CA8046",0,21,0,12,3,11);C("#FFB86A",-4,18,8,5,3,2);break;
                case Flour:
                    C("#AE6736",0,0,0,19,14,16);C("#D89956",0,2,0,21,8,17);
                    C("#F8CE81",0,14,0,22,4,19);C("#FFF6DF",0,18,0,18,2,15);
                    C("#FFFFFF",-1,20,0,12,2,9);C("#7A3F27",0,10,0,21,3,17);
                    C(cream,0,5,9,7,6,1);break;
                case Bread:
                    C("#96421D",0,0,0,27,6,14);C(crust,0,6,0,26,6,15);
                    C("#EA9033",0,12,0,23,3,11);
                    for(int i=-1;i<=1;i++)C(cream,i*6,15,0,2,1,10,yaw:20);break;
                case MushroomPie:
                    C(crust,0,0,0,27,5,15);C(wheat,0,5,-2,25,5,11);C("#FFCB6B",0,10,-3,19,3,7);
                    for(int i=-3;i<=3;i++)C("#F8BE5A",i*4,5,6,3,2,4);break;
                case ApplePie:case BerryTart:
                    for(int i=0;i<12;i++){
                        double a=i*Math.PI/6;
                        C(crust,10*Math.Sin(a),0,10*Math.Cos(a),6,7,4,yaw:30*i);
                        C(wheat,10*Math.Sin(a),6,10*Math.Cos(a),6,2,4,yaw:30*i);
                    }
                    C("#A53D24",0,1,0,17,5,17);
                    if(t==BerryTart){
                        for(int i=0;i<9;i++)C(i%2==0?"#BC2945":"#453876",i%3*5-5,6,i/3*5-5,5,4,5);
                    }else for(int i=-1;i<=1;i++){
                        C("#FFC471",i*5,6,0,2,2,19);C("#EF9433",0,8,i*5,19,2,2);
                    }
                    break;
                default:return false;
            }
            return true;
        }
    }
}
