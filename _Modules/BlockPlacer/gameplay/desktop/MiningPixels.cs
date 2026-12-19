using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal sealed partial class InventoryPixels
{
    internal static readonly Tile[] PickHeads=[CopperPickHead,SteelPickHead,RunedPickHead];
    static readonly int[] flintEdge=[0x201c2b,0x39323e,0x514b59,0x696474,0x908896,0xb9a894,0xdcd3c7];

    // Loose and mounted picks share the steps and the square striking caps.
    void PickArt(Tile head,bool fitted){
        int x=fitted?30:26,y=fitted?17:21;
        int[] p=head switch{
            FlintPickHead=>flintEdge,CopperPickHead=>copper,SteelPickHead=>steel,RunedPickHead=>rune,_=>iron};
        int[] band=p==flintEdge?oak:p==rune?plum:gold;
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        if(fitted){
            Bar(-2,-21,5,26,oak[0]);Bar(-2,-21,4,26,oak[3]);
            Bar(-2,-21,1,26,oak[5]);Bar(1,-21,1,26,oak[2]);
            Grip(x,y,-23,-13,band);
            for(int h=-8;h<=-4;h+=2){
                Bar(-3,h,6,2,band[1]);Bar(-3,h+1,5,1,band[4]);Bar(-2,h+1,2,1,band[6]);
            }
        }
        int span=fitted?14:17;
        foreach(int s in new[]{-1,1}){
            void Step(int start,int end,int h,bool cap){
                int u=s<0?-end:start,w=end-start;
                Bar(u,h,w,6,p[0]);Bar(u,h+1,w,5,p[2]);
                Bar(u,h+2,w,4,p[3]);Bar(u,h+4,w,2,p[4]);
                Bar(u,h+5,w,1,p==rune?plum[4]:p[5]);Bar(u,h+5,2,1,p==rune?plum[5]:p[6]);
                if(cap){Bar(u,h,w,2,p[5]);Bar(u,h,2,2,p[6]);}
                if(p==flintEdge)Bar(u+1,h+3,1,2,p[2]);
            }
            Step(2,span-7,-2,false);
            Step(span-7,span-4,-4,false);
            Step(span-4,span,-7,true);
        }
        Bar(-4,-4,8,8,p[1]);Bar(-4,-3,7,7,p[3]);Bar(-4,3,7,1,p[5]);
        Bar(-3,-2,5,5,p[0]);
        if(!fitted){
            Bar(-2,-2,4,1,p[4]);Bar(1,-1,1,3,p[2]);
        }else if(p==flintEdge){
            for(int h=-3;h<=2;h+=2){
                Bar(-4,h,8,2,oak[2]);Bar(-4,h+1,7,1,oak[5]);
            }
        }else{
            Bar(-2,-2,4,4,band[2]);Bar(-2,-1,3,3,p==steel?steel[4]:band[4]);
            Bar(-1,0,2,2,p==rune?rune[5]:band[6]);
        }
    }

    void AxeBit(Tile head){
        int[] p=head switch{IronAxeHead=>iron,SteelAxeHead=>steel,RunedAxeHead=>rune,_=>flintEdge};
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,29,26,u,h,w,l);
        // A deep beard, ground edge and exposed haft socket.
        Bar(-14,-14,7,23,p[0]);Bar(-12,-5,16,14,p[0]);Bar(4,-3,7,9,p[0]);
        Bar(-13,-13,5,9,p[2]);Bar(-13,-12,3,8,p[3]);
        Bar(-13,-8,6,16,p[2]);Bar(-12,-4,15,12,p[3]);Bar(4,-2,6,7,p[2]);
        Bar(-12,4,14,4,p[4]);Bar(-13,7,16,2,p[5]);Bar(-13,8,8,1,p[6]);
        Bar(-14,-13,3,22,p[4]);Bar(-14,-13,2,22,p[5]);Bar(-14,2,1,7,p[6]);
        Bar(8,-2,2,8,p[4]);Bar(4,4,6,2,p[5]);
        Bar(-4,-3,7,9,p[1]);Bar(-3,-2,5,7,p[0]);
        Bar(-3,-2,5,1,p[5]);Bar(1,-1,1,5,p[4]);
        if(p==flintEdge){Bar(-11,4,3,2,p[2]);Bar(-10,-4,1,4,p[4]);}
        if(p==rune){Bar(-10,-6,1,11,p[5]);Bar(-9,4,3,1,p[5]);}
    }

    void ChiselArt(Tile item){
        bool raw=item==ChiselBlank, bound=item==StoneChisel;
        int[] p=bound?flintEdge:iron;
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,24,23,u,h,w,l);
        int foot=raw?-15:-4;
        Bar(-3,foot,6,18-foot,p[0]);Bar(-3,foot,5,18-foot,p[2]);
        Bar(-2,foot,3,18-foot,p[3]);Bar(-2,foot,1,18-foot,p[5]);
        if(!raw){
            if(bound){
                Bar(-3,-18,6,19,oak[1]);Bar(-3,-17,5,18,oak[3]);
                Bar(-3,-17,2,18,oak[4]);Bar(-2,-13,1,8,oak[5]);
                for(int h=0;h<=6;h+=2){
                    Bar(-4,h,8,2,oak[2]);Bar(-4,h+1,7,1,oak[5]);Bar(-2,h+1,2,1,oak[6]);
                }
            }else{
                Grip(24,23,-18,1,steel);
                Bar(-4,0,8,4,steel[1]);Bar(-4,1,7,3,iron[3]);Bar(-3,1,2,3,iron[5]);
                Bar(-3,0,6,1,gold[4]);Bar(0,2,2,2,gold[5]);
            }
        }
        Bar(-4,10,8,8,p[1]);Bar(-4,11,7,7,p[3]);Bar(-3,11,2,7,p[4]);
        Bar(-4,16,8,2,p[raw?4:5]);Bar(-4,17,5,1,p[raw?5:6]);
    }

    void Snips(){
        void Bar(int u,int h,int w,int l,int ink)=>Panel(ink,25,22,u,h,w,l);
        foreach(int s in new[]{-1,1}){
            void Strip(int offset,int h,int w,int l,int ink)=>Bar(s<0?-offset-w:offset,h,w,l,ink);
            // Leave daylight between both blades, even in the small slot.
            for(int i=0;i<4;i++){
                int u=1+i,h=i*3;
                Strip(u,h,4,4,steel[0]);Strip(u,h,3,4,iron[3]);
                Strip(u,h,1,4,iron[6]);Strip(u+1,h+2,2,2,iron[4]);
            }
            Strip(1,-10,3,11,steel[1]);Strip(1,-10,2,11,iron[4]);
            Strip(2,-16,6,9,oak[0]);Strip(2,-15,5,8,oak[3]);
            for(int h=-15;h<=-9;h+=3){
                Strip(2,h,5,1,oak[1]);Strip(3,h+1,3,1,oak[5]);
            }
            Strip(2,-8,5,1,gold[5]);
        }
        Bar(-4,-4,8,8,steel[0]);Bar(-4,-2,7,6,iron[3]);Bar(-3,-3,6,6,gold[1]);
        Bar(-2,-1,4,4,gold[4]);Bar(-2,1,2,2,gold[6]);
    }
}
