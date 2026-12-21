using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static ToolShape Pole(Tile point){
        var b=new Batch();
        var (dark,face,light,edge)=point switch{
            CopperPoint=>("#6A2C24","#B44D26","#EE9356","#FFE0A5"),
            IronPoint=>("#2B3549","#637B95","#AFCCDE","#FFFDF2"),
            SteelPoint=>("#1B2531","#435976","#93B6CB","#EDF8FF"),
            RunedPoint=>("#22204C","#47468D","#749BEE","!72FDF1"),
            _=>("#312B34","#584D53","#97847C","#ECD2AD")
        };
        b.C("#874828",0,-16,0,2.15,44,2.15);
        foreach(int side in new[]{-1,1}){
            b.C("#BC723A",-.5,-13,side*1.12,.63,39,.16);
            b.C("#573326",.77,10,side*1.12,.31,12,.16);
        }
        for(int k=0;k<9;k++)b.C(k%2==0?"#562F24":"#76412A",0,-5+k*1.3,0,2.9,1.24,2.9);
        foreach(int y in new[]{-16,-5,6,24,27})b.C("#D9973D",0,y,0,3.2,.84,3.2);
        b.C(dark,0,25,0,3.1,5,3.1);
        b.C("#F0B557",0,28,0,3.8,.8,3.8);
        // Paired stepped bevels with a separate central ridge, all straight cuts.
        bool winged=point is SteelPoint or RunedPoint;
        if(winged){
            // The steel socket has a pair of stops. On the etched head
            // they sweep back as two separate prongs around the shaft.
            b.C(dark,0,27,0,4,3,3.3);
            b.C("#E9B56A",0,28,0,4.4,.75,3.6);
            foreach(int side in new[]{-1,1}){
                b.C(face,side*3.1,29,0,4.2,1.8,2);
                b.C(light,side*3.1,30.5,0,4.2,.5,2.1);
                if(point!=RunedPoint)continue;
                b.C(dark,side*4.6,26,0,1.7,3,1.6);
                b.C(edge,side*5,26,0,.7,4.5,2.15);
                b.C(edge,0,27.6,side*1.83,1.3,1.3,.24,roll:45);
            }
        }
        int[] widths=point switch{
            SteelPoint=>[3,5,7,7,5,3,3,1],
            RunedPoint=>[3,7,9,7,5,5,3,1],
            _=>[5,7,7,5,5,3,3,1]
        };
        for(int i=0;i<widths.Length;i++){
            double w=widths[i],y=30+i*2;
            b.C(face,0,y,0,w,2,1.6);
            b.C(light,-w*.5+.42,y,0,.85,2,1.77);
            if(w<2)continue;
            b.C(dark,w*.5-.42,y,0,.85,2,1.78);
            b.C(light,0,y,0,1,2,2.2);
            b.C(edge,-.25,y,.01,.44,2,2.35);
            if(point==RunedPoint && i is 2 or 3)
                foreach(int side in new[]{-1,1})b.C(edge,side*(i==2?1.8:1.1),y,0,.72,2,1.9);
        }
        return new(b.Build().Terrain,null,new(0,46f/32,0));
    }
}

internal sealed partial class InventoryPixels
{
    internal static readonly Tile[] Points=[CopperPoint,IronPoint,SteelPoint,RunedPoint];
    void SpearArt(Tile point,bool fitted){
        var p=point switch{CopperPoint=>copper,IronPoint=>iron,SteelPoint=>steel,RunedPoint=>rune,_=>stone};
        int x=fitted?31:18,y=fitted?16:29;
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        if(fitted){
            Bar(-2,-26,4,26,oak[1]);Bar(-2,-26,3,26,oak[3]);Bar(-2,-26,1,26,oak[5]);
            Grip(x,y,-22,-13,gold);
            Bar(-2,-5,4,5,oak[1]);Bar(-2,-4,4,1,gold[4]);Bar(-2,-2,4,1,gold[4]);
        }
        int s=fitted?1:2;
        Bar(-2*s,-s,4*s,3*s,p[1]);Bar(-2*s,0,4*s,s,gold[4]);
        if(point is SteelPoint or RunedPoint){
            Bar(-5*s,0,10*s,2*s,p[1]);Bar(-5*s,s,10*s,s,p[4]);
            Bar(-2*s,-s,4*s,s,gold[4]);
            if(point==RunedPoint){
                foreach(int u in new[]{-5,3}){
                    Bar(u*s,-3*s,2*s,4*s,p[1]);
                    Bar((u==-5?-5:4)*s,-3*s,s,5*s,p[5]);
                }
                Bar(-s,-s,2*s,2*s,p[6]);
            }
        }
        int[] widths=point switch{SteelPoint=>[2,3,4,3,2,1],RunedPoint=>[2,5,4,3,3,1],_=>[3,4,4,3,2,1]};
        for(int i=0;i<widths.Length;i++){
            int n=widths[i]*s,h=(1+2*i)*s;
            Bar(-n,h,2*n,2*s,p[1]);Bar(-n,h,n,2*s,p[4]);Bar(-n,h,1,2*s,p[6]);
            if(n>1)Bar(0,h,n-1,2*s,p[2]);
            Bar(-1,h,1,2*s,p[5]);
            if(point==RunedPoint && i is 1 or 2){
                Bar((4-i)*s,h,s,2*s,p[5]);
                Bar((i-5)*s,h,s,2*s,p[5]);
            }
        }
    }
}
