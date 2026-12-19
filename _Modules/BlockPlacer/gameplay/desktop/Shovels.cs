using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // A square-shouldered spade, with a hollow D handle and a stepped cutting lip.
    static ToolShape Spade(Tile head){
        var (dark,face,bevel,edge)=head switch{
            CopperShovelHead=>("#6B3223","#BF663A","#E89B59","#FFD395"),
            SteelShovelHead=>("#293341","#4F6576","#869AAB","#D9EEF2"),
            RunedShovelHead=>("#212139","#46416A","#857AB3","!6BFFF3"),
            _=>("#525E72","#9FAEBD","#CBD9E6","#EEF7FE")
        };
        var b=new Batch();
        const string brass="#DA9546",hide="#552B1B";
        b.C("#894B25",0,-2,0,3,18,3);
        b.C("#BB7336",-.85,4,1.53,.58,7,.08);
        b.C(hide,0,-2,0,3.4,6,3.4);
        for(int i=0;i<4;i++)b.C("#7F4528",0,-1.8+1.4*i,0,3.6,1.05,3.6);
        foreach(int y in new[]{-2,4,12})b.C(brass,0,y,0,3.8,.65,3.8);
        b.C(dark,0,-3,0,7,1.2,2.6);
        b.C(hide,0,-9,0,10,2.5,2.5);
        b.C("#AC6332",0,-8.6,1.3,7,1.1,.15);
        foreach(int side in new[]{-1,1}){
            b.C(face,side*4,-9,0,1.6,6,2.6);
            b.C(bevel,side*4,-8,1.34,.8,4,.2);
            b.C(brass,side*4,-8.6,1.5,1,1,.25);
        }

        // Raised outer rails keep the centre hollow even in a three-quarter view.
        b.C(face,0,16,0,13,9,1.5);
        b.C(dark,0,16,-.83,10,7,.26);
        foreach(int side in new[]{-1,1}){
            b.C(bevel,side*5.75,16,1.25,1.5,9,1.35);
            b.C(dark,side*4.7,16,.81,.6,8,.18);
            b.C(dark,side*4.35,15,0,5.3,1,4);
            b.C(bevel,side*4.35,15,2.1,5.3,.6,.3);
            b.C(bevel,side*2.2,17,.84,.7,5,.28);
        }
        b.C(edge,0,24.25,.78,12,1,.35);
        b.C(bevel,0,25,0,10,1.5,1.5);
        b.C(edge,0,26.5,0,7,1,1.5);
        b.C(edge,0,27.5,0,4,1,1.5);
        b.C(dark,0,12.6,0,4,5,3.6);
        b.C(bevel,0,13.4,0,4.4,1,4);
        b.C(dark,0,17.6,0,2.6,4.5,2.45);
        b.C(bevel,0,18,1.25,1,3.8,.25);
        b.C(head==RunedShovelHead?edge:brass,0,15.5,1.85,1.7,1.7,.55,roll:45);
        return new(b.Build().Terrain,null,new(0,28.5f/32,0));
    }
}

internal sealed partial class InventoryPixels
{
    internal static readonly Tile[] ShovelHeads=[CopperShovelHead,SteelShovelHead,RunedShovelHead];

    void SpadeArt(Tile head,bool fitted){
        int[] p=head switch{CopperShovelHead=>copper,SteelShovelHead=>steel,RunedShovelHead=>rune,_=>iron};
        int x=fitted?26:18,y=fitted?21:29;
        int[] trim=p==rune?rune:gold;
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        if(fitted){
            Bar(-2,-13,4,16,oak[1]);Bar(-2,-13,3,16,oak[3]);Bar(-2,-13,1,16,oak[5]);
            Grip(x,y,-12,-6,gold);
            Bar(-4,-14,8,2,p[1]);Bar(-4,-13,7,1,p[4]);
            Bar(-5,-19,10,3,oak[1]);Bar(-4,-18,8,1,oak[5]);
            foreach(int u in new[]{-5,3}){
                Bar(u,-19,2,6,p[1]);Bar(u,-18,1,5,p[4]);Bar(u,-18,1,1,trim[5]);
            }
        }
        int w=fitted?7:10, length=fitted?11:14;
        Bar(-w,0,2*w,length,p[1]);
        Bar(1-w,1,2*w-2,length-1,p[3]);
        Bar(2-w,1,2*w-6,length-1,p[4]);
        Bar(3-w,1,1,length-2,p[5]);
        foreach(int u in new[]{-w,w-2}){
            Bar(u,1,2,length-1,p[2]);Bar(u,1,1,length-1,p[5]);
            Bar(u,2,1,4,p[6]);
        }
        Bar(-w-1,-1,2*w+2,2,p[0]);Bar(-w-1,0,2*w+1,1,p[4]);
        for(int step=0;step<4;step++){
            int half=w-step*(fitted?1:2);
            Bar(-half,length+step-1,2*half,1,p[step<2?4:5]);
            Bar(-half,length+step-1,Math.Max(1,half-1),1,p[6]);
        }
        Bar(-2,0,4,length-3,p[2]);Bar(-1,1,1,length-4,p[5]);
        Bar(-3,-4,6,7,p[0]);Bar(-3,-3,5,6,p[2]);Bar(-3,-2,1,5,p[4]);
        Bar(-3,-3,6,1,trim[4]);Bar(-2,-3,2,1,trim[6]);
        Bar(-1,0,2,2,trim[4]);Bar(-1,1,1,1,trim[6]);
        if(!fitted)Bar(-2,-4,4,1,p[0]);
    }
}
