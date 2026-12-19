using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal sealed partial class InventoryPixels
{
    static readonly int[] oak=[0x29171a,0x49251b,0x69381f,0x92532c,0xba7740,0xe6a85d,0xffda91];
    static readonly int[] plum=[0x1a1433,0x382352,0x69418b,0x895cb7,0xbc91ee,0xead4ff,0xfff5ff];
    internal static readonly Tile[] AxeHeads=[IronAxeHead,SteelAxeHead,RunedAxeHead];

    // Paint the exposed lower planes of the head and the grip, but leave
    // the fishing line and the cutting edge thin. Only runs on a cache miss.
    void Thickness(Tile item){
        for(int x=0;x<N;x++)for(int y=N-2;y>=0;y--){
            int i=y*N+x;
            uint c=pixels[i];
            if(c==0 || pixels[i+N]!=0 || (item==FishingRod && x>34))continue;
            int depth=item switch{
                IronSword=>x-y>0?1:2,
                SmithHammer or BuilderHammer=>x-y>0?4:2,
                Hatchet or Pick or IronPick=>x-y>0?3:2,
                FlintPickHead or IronPickHead or CopperPickHead or SteelPickHead or RunedPickHead
                    or FlintAxeHead or IronAxeHead or SteelAxeHead or RunedAxeHead=>2,
                _=>1};
            // Sample the face inside the rim for the side colour.
            if(y>1 && pixels[i-2*N]!=0)c=pixels[i-2*N];
            for(int d=1;d<=depth && y+d<N-1 && pixels[i+d*N]==0;d++){
                int shade=(d==depth?38:57)+(x/3%3)*4;
                int Channel(int shift)=>(int)(c>>shift & 255)*shade/100;
                Dot(x,y+d,Channel(16)<<16|Channel(8)<<8|Channel(0));
            }
        }
        Flecks();
    }

    // Tool coordinates: h runs up the grip, u crosses the guard. The same
    // bevels line up on the loose blades and their fitted counterparts.
    void Panel(int colour,int x,int y,int u,int h,int width,int height){
        (int,int) Corner(int a,int b)=>(x+a+b,y+a-b);
        Face(colour,Corner(u,h),Corner(u+width,h),Corner(u+width,h+height),Corner(u,h+height));
    }

    void Grip(int x,int y,int low,int high,int[] rim){
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        Bar(-2,low,5,high-low,oak[0]);
        Bar(-2,low,4,high-low,oak[3]);
        Bar(-2,low,2,high-low,oak[5]);
        for(int i=low+1;i<high-1;i+=2){
            Bar(-2,i,4,1,oak[1]);Bar(-2,i,2,1,oak[4]);
            Bar(-1,i+1,1,1,oak[6]);
            Bar(0,i+1,2,1,oak[3]);
        }
        foreach(int h in new[]{low,high-1}){
            Bar(-3,h,6,2,rim[1]);Bar(-3,h,4,2,rim[3]);
            Bar(-2,h,2,2,rim[5]);Bar(-2,h+1,1,1,rim[6]);
        }
    }

    void BladeArt(bool fitted,int[] p,SwordHilt hilt){
        bool shortBlade=p==copper, enchanted=p==rune, heavy=p==steel || enchanted;
        int[] rim=shortBlade?iron:enchanted?plum:gold;
        int x=fitted?17:10,y=47-x;
        int tip=(fitted?28:34)-(shortBlade?3:p==iron?1:0);
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        if(fitted)Grip(x,y,-10,0,rim);
        else {Bar(-2,-6,4,8,p[1]);Bar(-2,-6,2,7,p[3]);Bar(-2,-5,1,6,p[5]);}
        // Broad polished planes, dark fuller and broken glints on the edge.
        for(int j=0;j<N;j++)for(int i=0;i<N;i++){
            int u=i+j-47,h=i-j-x+y;
            if(h<1 || h>tip*2)continue;
            int w=shortBlade?8:heavy?9:7;
            if(h<13)w+=heavy?2:1;
            if(enchanted && h is >=15 and <=18)w-=2;
            int reach=tip*2-h;
            w=Math.Min(w,reach<3?reach:2+(reach-2)*2/3);
            int edge=w-Math.Abs(u);
            if(edge<0)continue;
            bool shine=(h+u/2)%26 is >=11 and <18;
            int tone=edge==0?(u<=0?5:1):edge<=2?(u<=0?6:4):
                u<0?(shine?5:4):(shine?3:2);
            if(h<9 && edge>2)tone-=1;
            if(h>7 && reach>9 && Math.Abs(u)<=1)tone=enchanted?5:1;
            if(u==2 && h>8 && reach>10)tone=shine?4:3;
            if(u==-3 && h>8 && reach>8 && !shine)tone=3;
            if(reach<3)tone=6;
            Dot(i,j,p[tone]);
        }
        if(enchanted)foreach(int h in new[]{8,15,22}){
            Bar(-2,h-2,4,4,p[1]);Bar(-1,h-2,2,4,p[5]);Bar(-2,h-1,4,2,p[5]);Bar(-1,h-1,2,2,p[6]);
        }
        if(!fitted)return;
        if(hilt.Braided){
            Bar(-2,-9,4,9,oak[0]);
            for(int h=-8;h<0;h+=3){
                int i=x+h,j=y-h;
                Line(oak[4],i-2,j-3,i+2,j+2);
                Line(oak[6],i-2,j-2,i+2,j+2);
                Line(oak[3],i-2,j+1,i+2,j-2);
                Line(oak[5],i-2,j,i+1,j-2);
            }
        }
        foreach(int sign in new[]{-1,1}){
            if(hilt.Swept){
                for(int i=2;i<=11;i++){
                    int u=sign*i-1,h=i<6?0:i<9?1:i-7;
                    Bar(u,h-2,2,4,steel[0]);Bar(u,h-1,2,3,rim[3]);
                    Bar(u,h+1,2,1,rim[5]);
                    if(i==7)Bar(u,h-1,2,3,copper[5]);
                }
                Bar(sign*11-1,4,3,4,steel[1]);
                Bar(sign*11-1,5,2,3,rim[5]);
                Bar(sign*11-1,7,2,1,rim[6]);
                continue;
            }
            int span=shortBlade?9:heavy?11:10;
            int left=sign<0?-span:0;
            Bar(left,-2,span,4,rim[0]);
            Bar(left,-1,span,3,rim[3]);
            Bar(left,1,span,1,rim[5]);
            int end=sign*span-2, bend=heavy?2:-2;
            Bar(sign*(span-3)-1,-2,2,5,rim[1]);Bar(sign*(span-3)-1,0,1,3,rim[4]);
            Bar(end,bend-2,4,5,rim[0]);
            Bar(end,bend-1,3,4,rim[3]);
            Bar(end,bend+1,3,2,rim[5]);
            Bar(end,bend+2,1,1,rim[6]);
            if(enchanted)Bar(end+1,bend+3,2,3,rune[5]);
        }
        void Jewel(int h,int r){
            int[] gem=shortBlade?copper:enchanted?rune:steel;
            Bar(-r,h-r,2*r,2*r,rim[0]);Bar(-r+1,h-r+1,2*r-2,2*r-2,rim[3]);
            Bar(-r+1,h,2*r-2,r-1,rim[5]);Bar(-2,h-2,4,4,gem[1]);
            if(r>3){
                Bar(-3,h+2,6,1,rim[6]);Bar(-3,h-3,6,1,rim[2]);
                Bar(-3,h-2,1,4,rim[4]);Bar(2,h-2,1,4,rim[2]);
            }
            Bar(-1,h-1,2,2,enchanted?0x55ffff:shortBlade?0xff7834:0x3daec7);
            Dot(x+h-1,y-h-1,0xffffff);
        }
        Jewel(1,4);
        if(hilt.Heavy){
            // Broaden the counterweight across the grip, not up the handle.
            Bar(-5,-11,10,3,steel[0]);Bar(-4,-12,8,5,steel[1]);
            Bar(-5,-10,9,2,rim[4]);Bar(-4,-11,8,1,steel[4]);
            Bar(-4,-9,8,1,rim[6]);
        }
        Jewel(-10,3);
    }

    void WorkshopTool(Tile item){
        if(item==SolderIron){
            void Band(int h,int length,int width,int[] p){
                Panel(p[0],24,23,-width,h,2*width,length);
                Panel(p[3],24,23,1-width,h,2*width-2,length);
                Panel(p[5],24,23,1-width,h,1,length);
            }
            Grip(24,23,-19,-4,steel);
            Band(-4,3,4,steel);Band(-1,2,3,gold);Band(1,12,3,iron);
            for(int i=0;i<3;i++)Panel(steel[1],24,23,0,3+i*3,2,1);
            Band(13,2,3,steel);Band(15,5,2,copper);
            Line(copper[6],42,2,44,4);
            return;
        }
        // Leave the space between the jaws transparent when empty. Draw the
        // crucible behind the pivot so the three carried states read at 43px.
        if(item!=Tongs){
            bool hot=item==PouringTongs;
            Face(0x321e21,(20,10),(44,10),(41,25),(36,28),(24,27));
            Face(0x98533b,(21,11),(34,13),(32,26),(25,25));
            Face(0x633233,(34,12),(43,10),(40,24),(32,26));
            Line(0xd48352,24,14,26,22);Line(0xbd7541,27,23,31,24);
            Face(0xe59d69,(18,8),(25,3),(38,3),(45,7),(45,12),(38,16),(24,16),(18,12));
            Face(hot?0xff7b1a:0x39212a,(20,8),(26,5),(37,5),(43,8),(43,11),(37,14),(25,14),(20,11));
            Face(hot?0xffdb38:0x673a35,(22,10),(29,7),(40,8),(42,11),(37,13),(25,13));
            if(hot){Line(0xfffec3,27,10,34,9);Line(0xfff59d,33,12,38,11);}
        }
        void Rail(int x,int y,int u,int v,int[] p,bool grip=false){
            bool across=Math.Abs(u-x)>Math.Abs(v-y);
            int size=grip?3:2;
            for(int j=-size;j<=size;j++){
                int dx=across?0:j,dy=across?j:0;
                Line(p[Math.Abs(j)==size?0:j==-1?5:j<0?4:j==0?3:2],x+dx,y+dy,u+dx,v+dy);
            }
        }
        Rail(12,43,23,19,steel);Rail(4,35,31,24,steel);
        Rail(12,43,16,35,oak,true);Rail(4,35,13,31,oak,true);
        Line(gold[4],14,34,19,36);Line(gold[5],11,28,14,34);
        Line(oak[2],12,38,16,40);Line(oak[2],7,31,9,36);
        Rail(23,20,15,14,iron);Rail(15,14,24,5,steel);
        Rail(30,25,36,32,iron);Rail(36,32,44,21,steel);
        Rail(24,5,26,7,iron);Rail(44,21,41,19,iron);
        Line(iron[6],14,13,23,4);Line(iron[5],35,31,43,20);
        Panel(steel[0],20,28,-3,-3,6,6);Panel(gold[3],20,28,-2,-2,4,4);
        Panel(gold[6],19,27,-1,-1,2,2);
    }

    void HandTool(Tile item,Tile head){
        int x=29,y=18;
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        if(item==FishingRod){
            Grip(x,y,-23,-14,gold);
            Bar(-1,-13,3,26,oak[1]);Bar(-1,-13,1,25,oak[5]);
            foreach(int h in new[]{-12,-4,4,11}){
                Bar(-1,h,3,1,gold[4]);Bar(-1,h,1,1,gold[6]);
            }
            Line(0xdbc599,41,6,41,28);
            Line(0xab997c,42,7,42,25);
            // A red and ivory float suspended clear of the reel.
            Face(0x681d20,(38,21),(41,18),(44,21),(44,26),(41,29),(38,26));
            Face(0xec4430,(39,21),(41,19),(43,21),(43,24),(39,24));
            Face(0xffe4be,(39,24),(43,24),(43,26),(41,28),(39,26));
            Line(0xffaf7a,40,21,40,22);Line(iron[4],41,29,41,34);
            Line(iron[5],41,34,38,36);Line(iron[4],38,36,36,33);
            Bar(1,-13,4,3,steel[2]);Bar(3,-15,6,6,gold[1]);
            Bar(3,-14,5,5,gold[4]);Bar(4,-14,4,4,steel[3]);
            Bar(5,-13,2,2,iron[5]);Bar(8,-12,3,1,gold[4]);Bar(10,-12,2,3,oak[3]);
            return;
        }
        bool axe=item==Hatchet,wood=item==BuilderHammer;
        int[] p=wood?oak:!axe?iron:head switch{
            IronAxeHead=>iron,SteelAxeHead=>steel,RunedAxeHead=>rune,_=>stone};
        bool flint=p==stone;
        int[] collar=flint?oak:p==rune?plum:gold;
        Bar(-2,-22,5,29,oak[0]);Bar(-2,-22,4,29,oak[3]);
        Bar(-2,-22,1,29,oak[5]);Bar(1,-22,1,29,oak[2]);
        Grip(x,y,-23,-13,collar);
        Bar(-3,-8,6,7,collar[1]);Bar(-3,-8,3,7,collar[3]);
        Bar(-2,-8,1,6,collar[5]);
        if(axe){
            // Flaring cheek and hooked beard below the haft.
            Face(p[0],(5,13),(14,10),(23,3),(28,8),(32,9),(36,14),(29,21),(23,18),(17,24),(11,21));
            Face(p[2],(6,13),(14,11),(23,4),(30,11),(26,18),(22,17),(17,23),(12,20));
            Face(p[4],(7,13),(16,10),(23,4),(26,8),(18,15),(11,16));
            Face(p[3],(12,15),(21,12),(27,9),(24,15),(17,20));
            Face(p[5],(6,13),(14,10),(23,3),(24,6),(17,12),(8,16));
            Line(p[6],7,13,14,10);Line(p[6],16,9,22,4);
            Line(p[1],17,20,23,16);Line(p[4],16,21,16,22);
            if(flint){
                Face(p[2],(15,11),(18,9),(16,15));Line(p[5],9,17,13,20);
            }else{
                Line(p[1],19,15,24,11);Line(p[5],19,16,24,12);
                Bar(2,-3,6,7,p[1]);Bar(3,0,5,4,p[3]);Bar(6,-2,2,6,p[5]);
            }
            Bar(-3,-5,6,10,collar[1]);Bar(-3,-4,5,8,collar[3]);
            Bar(-2,-4,2,8,collar[5]);
            if(flint)for(int t=-3;t<=3;t+=3){
                Bar(-3,t,6,1,oak[1]);Bar(-2,t+1,4,1,oak[6]);
            }
            else {
                Bar(-2,-2,4,4,p[1]);Bar(-1,-1,2,2,p[5]);
                if(p==rune){Line(p[5],13,14,16,17);Line(p[5],16,17,21,12);Dot(16,16,p[6]);}
            }
            return;
        }
        // Banded timber mallet or a narrower cross-peen hammer.
        int w=wood?11:10,depth=wood?6:5;
        Bar(-w,-depth,w*2,depth*2,p[0]);
        Bar(-w,-depth+1,2*w-1,depth*2-1,p[2]);
        Bar(-w,-1,2*w-1,depth,p[3]);
        Bar(-w,depth-2,2*w-1,2,p[5]);
        Bar(-w+1,depth-2,w,1,p[6]);
        if(wood){
            Bar(-9,1,9,1,p[4]);Bar(-3,-4,11,1,p[1]);Bar(2,-2,7,1,p[3]);
        }else{
            Bar(-11,-5,4,10,p[1]);Bar(-11,-4,2,9,p[4]);Bar(-11,1,2,4,p[6]);
            Bar(9,-3,4,6,steel[2]);Bar(9,0,4,3,iron[4]);Bar(10,2,3,1,iron[6]);
        }
        foreach(int a in new[]{-8,5}){
            var band=wood?steel:gold;
            Bar(a,-depth,3,depth*2,band[1]);Bar(a,-depth+1,2,depth*2,band[3]);
            Bar(a,1,2,depth,band[5]);Bar(a,depth,1,1,band[6]);
        }
        Bar(-3,-3,6,6,p[1]);Bar(-2,-2,4,4,collar[3]);Bar(-1,-1,2,2,collar[6]);
    }
}
