using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        public void CastArt(Tile kind,double x,double y,double z,bool carried=false){
            void Box(string c,double dx,double dy,double dz,double w,double h,double d)=>
                C(c,x+dx,y+dy,z+dz,w,h,d);
            const string iron="#38404B",rim="#8496A0",oak="#95582E",gold="#E9B56B",clay="#915240";
            if(kind==BuildSite){
                foreach(int a in new[]{-1,1}){
                    foreach(int b in new[]{-1,1}){
                        Box(oak,13*a,0,13*b,3,22,3);Box(gold,13*a,22,13*b,3,1,3);
                    }
                    Box("#C99256",0,16,a*13,24,3,1);
                    Box("#B3814B",a*13,16,0,1,3,24);
                }
                Box("#235687",0,12,14,14,10,1);
                Box("#96CDF1",0,14,14.6,10,6,.25);
                Box("#396695",0,15,14.8,8,4,.25);
                return;
            }
            if(kind==EtchingTank){
                Box(iron,0,0,0,31,4,27);Box("#385958",0,4,0,28,15,23);
                Box("#64B880",0,19,0,28,1,23);
                for(int i=-2;i<=2;i++)Box("#91D786",i*5,20,-i*2,2,.4,3);
                foreach(int a in new[]{-1,1}){
                    Box(rim,14*a,20,0,2,2,26);Box(rim,0,20,12*a,26,2,2);
                    foreach(int b in new[]{-1,1})Box(iron,14*a,4,12*b,2,16,2);
                    Box("#7EABB1",a*11,4,11.6,1,15,.3);
                    Box("#CB8648",a*6,13,0,1,14,13);
                    Box("#413931",a*6,27,0,3,2,14);
                }
                Box(iron,0,5,12,14,9,1);
                for(int i=0;i<4;i++)Box(i==3?gold:"#76DC99",i*3-4.5,7,12.7,2,5,.5);
                return;
            }
            if(kind==EtchedBoard){
                Box("#15453F",0,0,0,26,2,22);Box("#26856A",0,2,0,25,.4,21);
                for(int i=0;i<5;i++){
                    Box(gold,i*4-8,2.5,8,2,.3,5);
                    Box("#E6A45A",i*4-8,2.5,1-i,1,.3,10+i*2);
                    Box(gold,i*4-8,2.5,-4-i*2,2,.4,2);
                }
                return;
            }
            if(kind==Etchant){
                Box("#6EA8B1",0,0,0,14,14,14);Box("#77CB58",0,1,0,14.3,10,14.3);
                Box("#BFE6DA",0,14,0,8,4,8);Box(oak,0,18,0,7,3,7);
                Box("#D7F1D6",-5,3,7.3,1.4,10,.4);Box("#F3D598",1,4,7.3,7,5,.4);
                return;
            }
            if(kind is Crucible or HotCrucible){
                Box(clay,0,0,0,12,3,12);Box("#60372F",0,3,0,15,10,15);
                Box(kind==HotCrucible?"#FFAB39":"#251920",0,13,0,14,1,14);
                foreach(int a in new[]{-1,1}){
                    Box(clay,a*8,11,0,2,5,18);Box(clay,0,11,a*8,14,5,2);
                }
                Box("#B46E51",0,13,carried?-9:9,5,2,4);
                return;
            }
            if(kind!=WoodWheel){
                Box(oak,0,0,0,29,5,29);Box("#ECC17C",0,5,0,26,1,26);
                foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})Box(iron,13*a,0,13*b,3,5.5,3);
                if(kind==SandMould)return;
            }
            bool wheel=kind==WoodWheel;
            for(int i=-5;i<=5;i++)for(int j=-5;j<=5;j++){
                int r=i*i+j*j;
                if(r<2 || r>25 && (wheel || r>30 || i%2!=0 && j%2!=0))continue;
                string colour=wheel?(j%2==0?oak:"#B47A3F"):kind is PouredGear or MillCasting?(r<16?"#FDE588":"#F08737"):"#72432B";
                Box(colour,2.3*i,wheel?0:6,2.3*j,2.3,wheel?4:.45,2.3);
            }
            if(wheel)Box(gold,0,4,0,6,3,6);
        }
    }
}
