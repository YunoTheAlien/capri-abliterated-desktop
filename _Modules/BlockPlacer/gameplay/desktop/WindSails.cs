using System.Windows.Media.Media3D;
using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    const double WindBearingEnd=34.75; // Outer face of the bronze bush, in 32nds.
    static readonly Lazy<Model3D> vanes=new(()=>WindPart(WindRotor));
    static readonly Lazy<Model3D> mount=new(()=>WindPart(Axle));
    internal static Model3D WindStock(bool turning)=>turning?vanes.Value:mount.Value;
    internal static Model3D WindPart(Tile part,bool single=false){
        var b=new Batch();
        const string oak="#985127",heart="#583224",sap="#CE8441",
            iron="#33343C",steel="#64616A",bronze="#BC672F",gold="#F2AD4B",ivory="#FFF2CB";
        if(part==Axle){
            // Two oak cheeks, iron straps and paired bearing blocks.
            foreach(int z in new[]{5,29}){
                b.C(heart,16,1,z,30,4,8);
                b.C(oak,16,5,z,26,5,7);
                foreach(int s in new[]{-1,1}){
                    b.C(oak,16+s*9,10,z,6,12,7);
                    b.C(iron,16+s*9,12,z,7,3,8);
                    b.C(gold,16+s*9,13,z+4.5,1.6,1.6,1);
                }
                b.C(iron,16,9,z,14,14,9);
                b.C(bronze,16,10,z+5,12,12,1.5);
                b.C(steel,16,22,z,24,3,8);
            }
            return b.Build().Terrain;
        }
        for(int k=0;k<(part==WindRotor && !single?4:1);k++){
            double angle=k*90,rad=angle*Math.PI/180,co=Math.Cos(rad),si=Math.Sin(rad);
            // Dimensions in thirty-seconds of a block, relative to the centre of the spindle.
            void Timber(string tint,double x,double y,double z,double width,double height,double depth){
                b.C(tint,16+co*x-si*y,16+si*x+co*y-height*.5,z,width,height,depth,0,angle);
            }
            if(part!=SailSheet){
                Timber(heart,0,57,47,6,98,6);
                Timber(oak,0,57,50.5,5,98,1);
                Timber(sap,-1.75,57,51.2,1,98,.5);
                Timber(oak,22,69,47,2.5,74,3);
                Timber(heart,11,68,46,2,72,3);
                for(int j=0;j<=8;j++){
                    int y=32+9*j;
                    Timber(j%2==0?oak:sap,10,y,45,28,2.2,2);
                    Timber(heart,23,y,48,3,2.6,1);
                }
                foreach(int y in new[]{14,20,32,68,104}){
                    Timber(iron,0,y,47.5,7,3,9);
                    Timber(gold,0,y,52.4,1.65,1.6,1);
                }
            }
            if(part==SailFrame)continue;
            for(int j=0;j<8;j++){
                int y=32+9*j;
                // Each course has a hem, a sunlit fold and a pair of ties.
                bool stripe=j is 1 or 6;
                string baseTone=stripe?"#A23E24":j%3==1?"#E8C38A":"#F5D69F";
                string light=stripe?"#D45A2F":ivory;
                Timber(baseTone,12.5,y+4.5,49.3,18.5,9,1);
                Timber(light,12.5,y+6.4,50.05,18.5,4,1);
                Timber(stripe?"#782F26":"#B08353",12.5,y+.48,49.95,18.5,.95,.6);
                Timber(stripe?"#DD7840":"#FFF1C9",4,y+4.5,50.6,1.3,8.8,.45);
                foreach(double x in new[]{5.5,19.8}){
                    Timber("#936032",x,y+2,50.1,1.35,1.35,.9);
                    if(part!=SailSheet)Timber("#EDD298",x<10?3.5:21.5,y+2,51.4,4.5,1,1);
                }
            }
        }
        if(single || part!=WindRotor)return b.Build().Terrain;
        // Faceted boss with a recessed keyed iron centre and bronze dogs.
        b.C(heart,16,11,(WindBearingEnd+49)/2,10,10,49-WindBearingEnd);
        for(int j=0;j<4;j++){
            b.C(iron,16,4,47,10,24,13,0,45*j);
            b.C(bronze,16,6,54.5,8,20,2,0,45*j);
            b.C(gold,16,7,56,7,18,1,0,45*j);
            b.C(heart,16,9,57,6,14,1,0,45*j);
        }
        for(int j=0;j<8;j++){
            double a=Math.PI*j/4;
            b.C(iron,16+Math.Sin(a)*8,15+Math.Cos(a)*8,57,1.7,2,1.6);
        }
        b.C(steel,16,11,59,10,10,4,0,45);
        b.C(iron,16,12,61.5,8,8,1.5);
        b.C(gold,16,14,63,4,4,2);
        return b.Build().Terrain;
    }
}
