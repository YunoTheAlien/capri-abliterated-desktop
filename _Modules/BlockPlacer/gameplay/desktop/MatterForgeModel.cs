using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal static System.Windows.Media.Media3D.Model3D MatterForgeSample()=>Icon(MatterForge).Terrain;
    sealed partial class Batch
    {
        // Recessed crucible, opposed copper coils and an etched inlay.
        // Fixed facets: no new lights, moving parts or frame callbacks.
        public void ArcKiln(int x,int y,int z){
            void Box(string c,double a,double b,double d,double w,double h,double l)=>
                Part(x,y,z,c,a,b,d,w,h,l);
            const string rim="#68747E",iron="#383A48",dark="#181726",gold="#ECB168",
                copper="#BB6336",glass="!73FCFA",core="!BC8AFA";
            Box("flagstone",1,0,1,30,3,30);
            Box(iron,0,3,0,32,2,32);
            Box("brick",2.2,5,2.2,27.6,12,27.6);
            Box(dark,0,17,0,32,2,32);
            Box(rim,1,19,1,30,1,30);
            Box(iron,2,20,2,28,2,28);
            Box(dark,7,22,6,18,1,20);
            Box(core,10,23,9,12,.5,14);
            Box(glass,12,23.5,11,8,.35,10);
            foreach(int i in new[]{0,1}){
                int side=1+24*i;
                Box(iron,side,21,5,6,9,22);
                Box(rim,side-.5,29,4,7,2,24);
                for(int n=0;n<5;n++){
                    Box(copper,side-.6,22,6+n*4,7.2,6,2.4);
                    Box(gold,side-.8,27,6+n*4,7.6,1,1);
                }
                Box(glass,side+2,31,9,2,.6,14);
                int post=1+25*i;
                foreach(int j in new[]{1,26}){
                    Box(iron,post,5,j,5,12,5);
                    Box(rim,post-.25,14,j-.25,5.5,2,5.5);
                    Box(copper,post+1,19.5,j,3,2.9,4);
                    Box(gold,post+1.6,22.4,j+.6,1.8,.5,1.8);
                }
                double front=i*29.6;
                Box(dark,7,6,front+.35,18,10,1.7);
                Box(copper,8,7,front+.2,16,8,2);
                Box(iron,9,8,front+.1,14,6,2.2);
                for(int j=0;j<3;j++)Box(j==1?glass:core,11+4*j,10,front,2,2,2.4);
                for(int j=0;j<4;j++){
                    Box(dark,.6+29*i,7,8+j*4,1.8,7,2);
                    Box(rim,.4+29*i,13,7.8+j*4,2.2,1.2,2.4);
                }
                Box(gold,8,22,3+i*24,16,.6,2);
            }
        }
    }
}
