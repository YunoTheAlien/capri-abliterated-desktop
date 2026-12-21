using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly Lazy<System.Windows.Media.Media3D.Model3D[]> droplets=new(()=>
        new[]{"#7BCAF5","#42A7E4","#C4F5FF"}.Select(colour=>{
            var b=new Batch();b.C(colour,0,0,0,1.05,1.55,1.05);
            return (System.Windows.Media.Media3D.Model3D)b.Build().Terrain;
        }).ToArray());
    internal static System.Windows.Media.Media3D.Model3D RainDrop(int index)=>droplets.Value[index];

    static ToolShape FarmTool(Tile form){
        var b=new Batch();
        const string band="#E8A247",oak="#924E24",leather="#49251B",grain="#D99048";
        if(form==WateringCan){
            // Fluted staves, two hoops, hollow bail and a punched copper rose.
            const string patina="#226264",edge="#66B5A2",copper="#CC6736",shadow="#603122";
            b.C(patina,-6,-6,0,14,12,10);
            b.C("#214849",-6,-5,0,12,10,12);
            foreach(int side in new[]{-1,1}){
                for(int i=0;i<6;i++){
                    b.C(i%2==0?"#307979":"#368785",-11+i*2,-5,side*6,1.85,10,.65);
                    b.C(edge,-11.65+i*2,-4,side*6.37,.28,8,.14);
                }
                b.C(shadow,-5,5,side*5,12,1.2,2);
                b.C(copper,-5,6,side*5,12,.55,2);
                b.C(shadow,1,-2,side*3,2,10,2);
                b.C(copper,1,0,side*3,2.2,7,2.2);
                b.C(shadow,-6,-2.9,side*6.5,5.2,5.2,.4,roll:45);
                b.C(band,-6,-2.4,side*6.8,4.2,4.2,.35,roll:45);
                b.C(patina,-6,-1.7,side*7.05,2.8,2.8,.3,roll:45);
                b.C(edge,-6.5,-.3,side*7.25,.85,1,.2);
                b.C(band,1,1,side*4.2,1.5,1.5,.5,roll:45);
            }
            foreach(int y in new[]{-6,4}){
                b.C(shadow,-6,y,0,14.5,1.6,12.8);
                b.C(copper,-6,y+.2,0,14.8,1.05,13);
                b.C(band,-6,y+1.2,0,14.9,.32,13.1);
            }
            b.C("#143434",-7,5.62,0,9,.6,7.8);
            foreach(int x in new[]{-12,-2})b.C(copper,x,6,0,1,.55,9);
            foreach(int x in new[]{-10,0}){
                b.C(shadow,x,6,0,1.7,6,2.2);
                b.C(copper,x,6,0,1.9,5.7,2.4);
                b.C(band,x-.5,7,1.25,.5,4,.1);
            }
            b.C(oak,-5,11,0,12,2.5,2.6);b.C(grain,-5,13.45,0,11,.3,1.8);
            // The rear grip encloses the hand pivot.
            foreach(int y in new[]{-4,3})b.C(patina,4,y,0,6,2,2);
            b.C(oak,7,-4,0,2,9,2);b.C(grain,7,-3,1,1,7,.3);
            for(int i=0;i<6;i++){
                b.C(i==0?shadow:copper,-13-i*1.55,-3+i*1.6,0,3,3.6,3);
                b.C(band,-13.2-i*1.55,-.4+i*1.6,0,2,.7,2.4);
            }
            b.C(shadow,-22,5.8,0,5,2.5,5,roll:40);
            b.C(band,-23,7.2,0,6,1.2,6,roll:40);
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                b.C(shadow,-23.4+x*1.25,8.1+x,z*1.6,.65,.6,.65,roll:40);
            return new(b.Build().Terrain,null,new(-23f/32,9f/32,0));
        }
        var (dark,face,shine,lip)=form switch{
            CopperHoeHead=>("#763523","#C16130","#F69C50","#FFDD91"),
            IronHoeHead=>("#394157","#788999","#CED6DA","#FFFDE3"),
            _=>("#352D3B","#655866","#ADA5A0","#F0DBC0")
        };
        b.C(oak,0,-5,0,2.6,29,2.6);
        b.C(grain,-.7,5,1.32,.54,12,.1);
        b.C(leather,0,-5,0,3,10,3);
        for(int i=0;i<5;i++)b.C("#894529",0,-4.8+1.92*i,0,3.2,1.5,3.2);
        foreach(int y in new[]{-5,4,17,19})b.C(band,0,y,0,3.55,.75,3.55);
        b.C(dark,0,20,0,5,4,4.5);b.C(face,0,22,0,5.4,2,4.6);
        b.C(band,0,21,2.4,1.5,1.5,.45,roll:45);
        b.C(grain,0,24,0,2.7,.75,2.7);
        // Crooked neck and a broad crosswise cutting edge, not a second pick.
        b.C(face,-4,21,0,4,3,3.5);b.C(shine,-4,23.8,0,4,.4,3.6);
        for(int i=0;i<4;i++){
            double x=-6.25-i*1.25,y=20.5-i*1.25,w=4+i*1.8;
            b.C(i==3?shine:face,x,y,0,2.5,2.5,w);
            b.C(i==3?lip:shine,x-.45,y+2.4,0,1.55,.3,w);
            b.C(dark,x+.35,y-.25,0,1.8,.35,w);
        }
        b.C(lip,-11.25,16,0,1.5,1.6,10);
        return new(b.Build().Terrain,null,new(-11f/32,16f/32,0));
    }
}

internal sealed partial class InventoryPixels
{
    internal static readonly Tile[] HoeHeads=[CopperHoeHead,IronHoeHead];

    void HoeArt(Tile head,bool fitted){
        var p=head switch{CopperHoeHead=>copper,IronHoeHead=>iron,_=>stone};
        int x=fitted?30:31,y=fitted?20:26;
        void B(int u,int h,int w,int l,int ink)=>Panel(ink,x,y,u,h,w,l);
        if(fitted){
            B(-2,-22,4,24,oak[1]);B(-2,-21,3,24,oak[3]);B(-2,-21,1,24,oak[5]);
            Grip(x,y,-23,-13,gold);
            B(-3,-5,6,3,oak[1]);B(-3,-4,6,1,oak[5]);
        }
        int n=fitted?4:5;
        B(-n,0,n+5,4,p[1]);B(-n,2,n+4,2,p[4]);B(-n,3,n+1,1,p[5]);
        for(int i=0;i<n;i++){
            int a=-n-i*2,b=-i;
            B(a-3,b-1,4,5,p[1]);B(a-3,b,4,4,p[3]);B(a-3,b+2,4,2,p[4]);B(a-3,b+3,3,1,p[5]);
        }
        int tip=1-3*n;
        B(tip-4,-n-3,5,n+4,p[2]);B(tip-4,-n-3,3,n+4,p[4]);
        B(tip-5,-n-3,2,n+4,p[5]);B(tip-5,-n-3,1,n,p[6]);
        B(-3,-3,6,7,p[1]);B(-3,-2,4,5,p[3]);B(-3,-1,1,5,p[5]);
        B(-1,0,2,2,gold[4]);B(-1,1,1,1,gold[6]);
    }

    void CanArt(){
        int[] patina=[0x13242b,0x164044,0x1a6164,0x328583,0x67bab0,0xbaf1da];
        void R(int x,int y,int w,int h,int ink){
            for(int row=y;row<y+h;row++)Line(ink,x,row,x+w-1,row);
        }
        R(36,19,7,4,copper[3]);R(41,20,4,13,copper[2]);R(36,31,7,4,copper[2]);
        R(41,21,2,10,copper[5]);R(36,19,6,1,copper[5]);
        for(int i=0;i<11;i++){
            R(5+i,13+i,5,6,copper[1]);R(5+i,13+i,4,4,copper[3]);R(6+i,13+i,2,2,copper[5]);
        }
        Panel(copper[1],6,14,-4,-1,8,4);Panel(copper[5],6,14,-4,0,8,3);
        for(int j=0;j<3;j++)R(5+j*2,9+j*2,2,2,copper[1]);
        R(15,15,24,24,patina[0]);R(17,14,20,26,patina[1]);
        for(int col=0;col<7;col++){
            int x=16+col*3;
            R(x,19,3,17,patina[col<4?3:2]);R(x,20,1,15,patina[col<3?4:1]);
        }
        foreach(int y in new[]{17,34}){
            R(14,y,25,4,copper[1]);R(15,y,23,2,copper[3]);R(16,y,14,1,copper[5]);R(18,y,3,1,copper[6]);
            R(18,y+2,2,1,gold[4]);R(33,y+2,2,1,gold[3]);
        }
        R(17,14,19,3,patina[0]);R(19,14,14,1,patina[4]);
        R(20,6,4,10,copper[2]);R(31,6,4,13,copper[2]);
        R(20,7,2,8,copper[5]);R(31,7,2,9,copper[4]);
        R(20,5,14,5,oak[1]);R(21,5,12,3,oak[3]);R(22,5,9,1,oak[5]);
        Panel(copper[1],26,27,-4,-4,8,8);Panel(gold[4],26,27,-3,-3,6,6);
        Panel(patina[2],26,27,-2,-2,4,4);R(25,25,2,2,patina[5]);
    }
}
