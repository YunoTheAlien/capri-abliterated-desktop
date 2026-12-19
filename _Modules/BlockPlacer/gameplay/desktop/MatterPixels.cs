using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

internal sealed partial class InventoryPixels
{
    // The removable glass core gets the same copper collars and bright arc
    // in both views. The charge is a smaller, partly filled refill.
    void MatterArt(Tile item){
        int[] teal=[0x092339,0x064452,0x007484,0x09aab2,0x15e1d6,0x70ffed,0xedffff];
        if(item==MatterCharge){
            Face(steel[0],(15,6),(20,3),(29,3),(34,6),(34,40),(30,44),(18,44),(14,40),(14,7));
            for(int y=12;y<37;y++){
                var p=y>=21?teal:steel;
                Line(p[1],16,y,31,y);Line(p[3],17,y,28,y);Line(p[4],18,y,23,y);
                Dot(19,y,p[6]);Dot(31,y,p[4]);
            }
            Face(teal[2],(17,21),(20,19),(27,19),(31,21),(27,23),(20,23));
            Line(teal[5],16,21,31,21);Line(teal[6],18,22,26,22);
            Line(teal[2],17,35,28,35);Dot(27,31,teal[5]);Dot(24,28,teal[6]);
            Line(iron[5],20,15,22,13);Line(iron[5],20,18,24,14);
            for(int i=0;i<2;i++){
                int y=6+31*i;
                Face(steel[1],(13,y),(35,y),(35,y+4),(29,y+7),(18,y+7),(13,y+4));
                Face(steel[3],(14,y),(28,y+1),(28,y+6),(18,y+6),(14,y+4));
                Line(steel[5],15,y,30,y+1);Line(copper[4],14,y+2,28,y+3);
                Line(copper[2],29,y+3,33,y+1);Line(iron[6],18,y+1,18,y+4);
                Line(steel[5],19,y+1,19,y+5);Line(copper[6],18,y+3,21,y+3);
                Line(steel[2],25,y+2,25,y+5);Line(steel[2],32,y+2,32,y+4);
            }
            Face(steel[4],(14,6),(19,3),(29,3),(34,6),(29,8),(18,8));
            Line(steel[1],19,5,29,5);Line(steel[2],20,6,28,6);
            Line(steel[6],17,6,20,7);Flecks();
            return;
        }
        bool fitted=item==MatterSpewer;
        (int,int) Pt(int u,int v)=>fitted?(5+u-v/3,10+v+u*2/5):(24+(u-21)*2-v/2,23+v*2+(u-21)*3/4);
        void Strip(int x,int y,int w,int h,int ink)=>Face(ink,Pt(x,y),Pt(x+w,y),Pt(x+w,y+h),Pt(x,y+h));
        if(fitted){
            // A stepped leather grip below the receiver, not a second barrel.
            for(int y=4;y<19;y++){
                int u=30+(y-4)/3;
                Strip(u,y,8,2,oak[0]);Strip(u+1,y,6,1,y%3==0?oak[1]:oak[3]);
                Strip(u+1,y,2,1,y%3==0?oak[3]:oak[5]);
            }
            Strip(33,17,10,3,steel[0]);Strip(33,17,9,2,steel[4]);Strip(33,17,4,1,steel[6]);
            foreach(int y in new[]{-6,3}){
                Strip(0,y,11,4,steel[0]);Strip(0,y,10,2,steel[4]);Strip(1,y,5,1,steel[6]);
                Strip(3,y+1,1,3,copper[4]);Strip(5,y+1,3,1,teal[5]);
            }
            Strip(7,-6,32,14,steel[0]);Strip(8,-5,30,11,steel[2]);
            Strip(8,-6,30,3,steel[4]);Strip(8,-6,29,1,steel[6]);
            Strip(8,5,30,1,steel[3]);Strip(36,-5,2,11,copper[3]);
            for(int x=29;x<36;x+=2){
                Strip(x,-5,1,2,steel[1]);Strip(x,-2,1,6,steel[0]);Strip(x,-1,1,3,teal[4]);
            }
            for(int y=-2;y<=2;y+=2)Strip(9,y,4,1,teal[5]);
        }
        Strip(13,-7,15,16,steel[0]);
        Strip(14,-6,13,14,teal[1]);Strip(14,-4,13,9,teal[3]);
        Strip(14,-2,13,5,teal[4]);Strip(14,-4,13,1,teal[5]);
        Strip(14,5,13,1,teal[2]);
        Face(teal[6],Pt(16,2),Pt(19,-2),Pt(22,1),Pt(25,-2),Pt(22,3),Pt(19,0));
        Strip(16,-7,9,2,steel[3]);Strip(16,-7,9,1,steel[5]);
        Strip(16,7,9,1,copper[3]);
        foreach(int x in new[]{13,25}){
            Strip(x,-7,3,15,steel[1]);Strip(x,-7,2,14,copper[2]);
            Strip(x,-6,2,10,copper[4]);Strip(x,-5,2,3,copper[6]);
            Strip(x,1,1,3,copper[5]);Strip(x,6,3,1,steel[4]);
        }
        if(!fitted){
            Face(steel[0],Pt(27,-7),Pt(30,-4),Pt(30,4),Pt(27,9),Pt(26,7),Pt(26,-5));
            Strip(27,-4,2,8,steel[3]);Strip(27,-2,1,5,teal[4]);
            Strip(27,-2,1,1,teal[6]);Strip(27,4,1,1,steel[5]);
            Strip(17,-7,2,1,steel[6]);Strip(22,-7,1,1,steel[6]);
        }
        Flecks();
    }
}
