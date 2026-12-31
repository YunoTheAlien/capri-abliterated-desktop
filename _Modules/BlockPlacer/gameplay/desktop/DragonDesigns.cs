using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    internal enum DragonShape { River, Bell, Kite }

    internal static DragonShape ShapeOf(Species kind)=>kind switch{
        Cinderbell=>DragonShape.Bell,Ribbonkite=>DragonShape.Kite,_=>DragonShape.River
    };
    internal static bool IsDragon(Species kind)=>kind is Drake or Cinderbell or Ribbonkite;

    sealed partial class Carver
    {
        public void RidgeDragon(DragonShape shape){
            // The bell has a hinged chin shield, rounded cheek scales and a
            // pinecone tail. The kite has a low neck, a single sail crest and split pennants.
            bool bell=shape==DragonShape.Bell;
            var (rock,hide,top,trim,throat,edge,web,glint)= (bell,night) switch{
                (true,false)=>("#402530","#9F3830","#D96337","#FFB14D","#F5D298","#FF8F32","#CB4936","#FFEB9D"),
                (true,true)=>("#242347","#503664","#9E508A","!FF9E66","#F6C5BC","!FF6B91","#8B3066","!FFE4A0"),
                (false,false)=>("#1E3444","#22665E","#4CA78A","#AAF0BE","#F4EDC4","#FD9D83","#C45866","#FFEAB5"),
                _=>("#1F1C4A","#254880","#328BBA","!7BFDF3","#CCF6FF","!AC91FE","#60478B","!D6FEFF")
            };
            double high=bell?0:5,reach=bell?0:5;
            int trunk=Joint("Spine",-1,0,17,0,b=>{
                b.C(throat,0,9,2,bell?17:11,11,29,-4);
                b.C(hide,0,12,-2,bell?23:14,14,35,-6);
                b.C(top,0,11,10,bell?24:15,16,14,-12);
                for(int n=0;n<6;n++){
                    double z=13-5.6*n;
                    b.C(rock,0,22-.68*n,z,bell?17:9,6,7,-16);
                    b.C(night?edge:top,0,26-.68*n,z,bell?11:2.2,bell?2:6,5.4,-35);
                    foreach(int s in sides){
                        double x=s*(bell?10:6);
                        b.C(n%2==0?top:hide,x,15-.47*n,z,3.3,9,6.1,-19,15*s);
                        b.C(n%3==0?trim:rock,x*1.11,17-.47*n,z,1.7,2.3,5.3,-21);
                    }
                }
            });
            int neck=Joint("Neck",trunk,0,21,11,b=>{
                DrakeBeam(b,hide,0,21,11,0,10+high,12+reach,bell?15:13,bell?16:14);
                for(int i=0;i<6;i++){
                    double u=i/5.0,y=21+(10+high)*u,z=12+(11+reach)*u;
                    b.C(i%2==0?throat:trim,0,y-7,z+4.4,bell?11:7.9,6,7,-35);
                    b.C(top,0,y+2,z-3,6,7,7,-38);
                    b.C(i==5?edge:rock,0,y+5,z-5,2.4,7,4,-38);
                    foreach(int s in sides)b.C(i%2==0?hide:top,s*(bell?7:5),y-4,z,2.7,6,6,-27,12*s);
                }
            });
            double h=31+high,z0=23+reach,w=bell?10:7;
            int head=Joint("Head",neck,0,h,z0,b=>{
                b.C(hide,0,h-4,z0+4,w*2,13,15,6);
                b.C(top,0,h+1,z0+6,w*1.93,9,11,11);
                b.C(rock,0,h-4,z0+13,w*1.57,5,bell?11:17,4);
                b.C(top,0,h-2,z0+14,w*1.6,6,bell?11:17,6);
                b.C(throat,0,h-4,z0+(bell?17:20),w*1.57,2.2,6);
                b.C(trim,0,h+2,z0+12,w*.64,3.7,13,17);
                if(bell)b.C(trim,0,h+6,z0+11,5,6,5,-23);
                else{
                    DrakeBeam(b,rock,0,h+8,z0+6,0,5,-17,5.3,6.1);
                    DrakeBeam(b,web,0,h+11,z0+3,0,6,-17,3.7,5.1);
                    DrakeBeam(b,edge,0,h+12,z0+4,0,7,-20,1.81,2.73);
                    DrakeBeam(b,glint,0,h+18,z0-13,0,2,-6,1.1,1.6);
                }
                foreach(int s in sides){
                    b.C(rock,s*w*.56,h+1,z0+(bell?18:21),1.9,2.1,2.4,7,-s*12);
                    b.C(top,s*w*.91,h-3,z0+4,4.7,8,9,20,12*s);
                    Eye(b,s,w*1.06,h+1.7,z0+8.65,bell?4.8:3.93);
                    b.C(rock,s*w,h+6,z0+7,4.1,2.14,10,14,s*(bell?7:21));
                    b.C(trim,s*w,h+7,z0+7,4.14,1.1,8,14,s*12);
                    for(int j=0;j<3;j++)
                        b.C(j==1?glint:edge,s*(w+2.22),h-1+j*.64,z0+6-j*2.4,.7,1.1,1.4);
                    if(bell){
                        // Horns curl outside the cheek, leaving the eyes and jaw clear.
                        double x=s*w*.69;
                        DrakeBeam(b,rock,x,h+6,z0,s*6,6,-3,7.2,7.4);
                        DrakeBeam(b,throat,x+s*6,h+12,z0-3,s*6,-2,-2,6.3,6.4);
                        DrakeBeam(b,edge,x+s*12,h+10,z0-5,s*2,-8,3,5.2,5);
                        DrakeBeam(b,throat,x+s*14,h+2,z0-2,-s*2,-3,5,4.1,4.1);
                        DrakeBeam(b,glint,x+s*12,h-1,z0+3,-s*2,3,2,2.3,2.4);
                    }
                }
            });
            Joint("Jaw",head,0,h-4,z0+6,b=>{
                b.C(rock,0,h-6,z0+11,w*1.57,2.3,bell?15:21);
                b.C(throat,0,h-8,z0+10,w*1.39,3,bell?15:21,-4);
                if(bell){
                    b.C(rock,0,h-12,z0+10,8,6,7,-14);
                    b.C(edge,0,h-11,z0+13,5,3,3,-14);
                }
                foreach(int s in sides)
                    b.C(glint,s*w*.67,h-5,z0+15,1.56,bell?5.1:3,2,-15,s*11);
            });
            foreach(int s in sides){
                Joint("Fin"+Side(s),head,w*s,h+3,z0+2,b=>{
                    for(int j=0;j<(bell?3:2);j++){
                        double lift=(bell?3:1)-j*3;
                        DrakeBeam(b,j==0?edge:top,s*w,h+3,z0+1,s*(bell?5:4),lift,-(bell?8:10)+j,1.9,3.3);
                        DrakeBeam(b,j==0?glint:trim,s*w,h+4,z0+1,s*(bell?6:5),lift,-(bell?9:11)+j,1.12,1.16);
                    }
                });
                foreach(bool hind in new[]{true,false}){
                    double z=hind?-11:11,x=(bell?10:7)*s,width=bell?8.2:5.7;
                    string part=(hind?"Hind":"Front")+Side(s);
                    int root=Joint(part,trunk,x,18,z,b=>{
                        b.C(hide,x,10,z,width,13,width+2,hind?-24:24);
                        b.C(top,x+1.2*s,11,z,width*.82,10,width+1,hind?-24:24);
                        b.C(rock,x,3,z,width*.76,11,width*.83,hind?18:-18);
                        b.C(edge,x,6,z,width*.85,1.72,width*.88);
                    });
                    Joint("Sole "+part,root,x,4,z,b=>{
                        b.C(hide,x,0,z+1,width,4,8);
                        for(int j=-1;j<=1;j++)b.C(throat,x+j*width*.31,0,z+5.4-Math.Abs(j),width*.24,2,4,7);
                    });
                }
                DragonWing(trunk,s,shape,rock,hide,top,trim,throat,edge,web,glint,bell?"#632536":"#492D54",glint);
            }
            int parent=trunk,links=bell?7:9;
            for(int n=0;n<links;n++){
                double z=-14-6*n,y=17-1.9*n+(bell?.31:.17)*n*n,x=.088*n*n,width=(bell?13:9)*(1-.76*n/links);
                parent=Joint("Plume "+n,parent,x,y,z,b=>{
                    b.C(hide,x,y-width*.5,z-3,width,width,8,-16+n*(bell?5:3),0,-n*1.6);
                    b.C(rock,x,y+width*.22,z-3,width*.82,width*.38,8,-16+n*(bell?5:3));
                    if(bell && n>=links-3){
                        b.C(rock,x,y-5,z-3,11,11,8,0,45);
                        foreach(int s in sides)b.C(trim,x+s*5,y-2,z-3,4,6,6,0,30*s);
                    }else if(!bell && n>=links-4){
                        foreach(int s in sides)
                            DrakeBeam(b,n==links-1?glint:edge,x,y,z,s*5,3,-12,2,2);
                    }else b.C(n%3==0?glint:trim,x,y+width*.4,z-3,1.6,4,4,-28);
                });
            }
        }
    }
}
