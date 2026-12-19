using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Carver
    {
        public void Glimmer(){
            bool mouse=k==MothMouse,fox=k==Fox,low=k==Ferret,hare=k==Rabbit;
            string coat=mouse && !night?"#E68A30":hare?"#685DA7":low?"#384E71":fox?"#4D3863":"#176D77";
            string rim=mouse?"#FFB639":fox?"#C25770":hare?"#C68ACF":"#348BB4";
            double wide=fox?11:mouse?8:7,rear=fox?11:low?10:6,y=fox?12:low?6:8;
            int body=Joint("Spine",-1,0,y,0,b=>{
                b.C(coat,0,y-4,0,wide,9,2*rear);
                b.C(belly,0,y-4.5,2,wide*.72,3,2*rear-2);
                b.C(rim,0,y+4,0,wide*.8,1.8,rear*1.6);
                b.C(ivory,0,y-1,rear,wide+1,5,4);
                foreach(int s in sides)for(int i=0;i<4;i++){
                    b.C(dark,s*wide*.49,y+1-i%2,rear*.45-i*rear*.38,1.5,3,2);
                    b.C(fire,s*wide*.55,y+1.4-i%2,rear*.45-i*rear*.38,.76,1,1.55);
                }
            });
            double jaw=y+1,w=mouse?10:fox?12:8,nose=rear+4;
            int head=Joint("Head",body,0,jaw+2,rear-1,b=>{
                b.C(coat,0,jaw,rear,w,8,9);
                b.C(rim,0,jaw+6,rear-1,w-.5,3,7);
                b.C(ivory,0,jaw-.5,nose-1,w,3.4,4);
                b.C(belly,0,jaw,nose+1,w*.55,3,fox?6:3);
                b.C(ink,0,jaw+2,nose+(fox?3.6:2.4),2,1.2,1.2);
                foreach(int s in sides){
                    Eye(b,s,w*.35,jaw+2.5,nose,mouse?3.15:2.35);
                    for(int j=0;j<3;j++)b.C(j==2?fire:rim,s*(w*.48+j),jaw+1+j*.9,nose-2-j,2.5,1.4,5);
                }
            });
            foreach(int s in sides){
                Joint("Ear"+Side(s),head,s*w*.34,jaw+6,rear,b=>{
                    for(int j=0;j<5;j++){
                        double x=s*(w*.32+j*(hare?.62:1.18)),h=jaw+5+j*(hare?1.67:1.03);
                        b.C(dark,x,h,rear-j,3.6,3.1,3.2);
                        b.C(j==4?fire:rim,x,h+.34,rear-j+1.35,3.2,2.1,1.3);
                        b.C(fire,x,h+.71,rear-j+2.1,1.32,1.12,.6);
                    }
                });
                Paw(body,"Front",s,wide*.35,y-1,rear*.66,2.45,coat);
                Paw(body,"Hind",s,wide*.38,y,-rear*.63,hare?3.8:2.9,coat);
                if(fox || low)Paw(body,"Mid",s,wide*.42,y-2,0,2.25,coat);
                if(!fox)Wing(body,s,wide*.49,y+3,3,low?5:3,rim);
                if(fox || k==Squirrel){
                    int parent=body;
                    for(int j=0;j<4;j++){
                        int i=j;
                        double x=s*(2+i*1.95),z=-rear-i*(fox?5:1.5),h=y+(fox?-1.4:2.3)*i;
                        parent=Joint("Plume "+s+"."+i,parent,x,h,z,b=>{
                            b.C(i==3?belly:coat,x,h-3,z-2,6-i*.6,6,7);
                            b.C(i==3?fire:rim,x,h+2,z-2,5-i*.75,2.2,6);
                            b.C(fire,x+s*(2.8-i*.3),h,z-2,1,1.4,5);
                        });
                    }
                }
            }
            if(low || mouse)Tail(body,y,-rear,4,-.65,coat,low?3:2);
            if(hare)Joint("Tail",body,0,10,-rear,b=>b.C(belly,0,8,-rear-1,6,6,6));
        }

        public void Wader(){
            bool ptero=k==SkyBeak,diver=k==Duck;
            string skin=night?diver?"#10627C":"#5C4F9A":"#904736";
            double y=ptero?23:14,z=ptero?10:6;
            int body=Joint("Spine",-1,0,10,0,b=>{
                b.C(skin,0,5,0,12,ptero?12:9,18);
                b.C(belly,0,4,1,9,3,15);
                b.C(dark,0,8,-8,9,4,11);
                // One swept ridge instead of three overlapping flat badges.
                b.C(fire,0,10.45,-6,3.8,1.14,10,-18);
                b.C(skin,0,9,z-2,7,y-6,7,ptero?14:0);
                b.C(belly,0,9,z+1,5,y-7,2,ptero?14:0);
            });
            Joint("Head",body,0,y,z,b=>{
                b.C(skin,0,y,z,8,8,9);
                b.C(light,0,y+1,z+5,6,3,6);
                for(int i=0;i<(ptero?6:2);i++){
                    b.C(diver?dark:clay,0,y+1,z+6+i*3,(diver?7:6)-i,.9+1.9/(i+1),4);
                    b.C(ivory,0,y+.25,z+6+i*3,4-i*.6,.82,4);
                }
                foreach(int s in sides)Eye(b,s,3.7,y+3,z+2,2);
                // A swept central crest by day, two splayed crests in the Basin.
                int count=ptero?6:4;
                void Crest(int side){
                    double drift=side*.68;
                    double stride=Math.Sqrt(4+drift*drift);
                    double pitch=Math.Atan2(1,stride)*180/Math.PI;
                    double yaw=-Math.Atan2(drift,2)*180/Math.PI;
                    for(int j=0;j<count;j++){
                        double taper=(double)j/(count-1);
                        double width=night?3-.66*taper:5.2-2*taper;
                        b.C(skin,side*1.6+drift*j,y+4+j,z-3-2*j,width,4,4,pitch,0,yaw);
                    }
                    // A continuous inlay aligned with the sweep rather than a
                    // stack of nearly flush tiles along the top of the crest.
                    double mid=(count-1)*.5;
                    double length=(count-1)*Math.Sqrt(1+stride*stride)+3;
                    b.C(fire,side*1.6+drift*mid,y+7.86+mid,z-3-2*mid,night?1.74:2.52,1.1,length,pitch,0,yaw);
                }
                if(night)foreach(int s in sides)Crest(s);
                else Crest(0);
            });
            foreach(int s in sides){
                if(!ptero)Wing(body,s,5,12,4,6,skin);
                else Joint("Wing"+Side(s),body,s*5,16,4,b=>{
                    b.C(skin,s*10,15,3,13,4,6,0,s*12);
                    b.C(light,s*19,14,-1,14,3.41,4,0,-s*22,s*29);
                    for(int i=0;i<14;i++){
                        double u=6+i*2.33,h=15+Math.Min(2,i*.56)-Math.Max(0,i-4)*.77;
                        b.C(i%4==1?stripe:skin,s*u,h,-4-i*.59,3.6,1.85,20-i*1.04,9,-s*13);
                        b.C(i%3==0 && night?fire:light,s*u,h+1,4.46-i*1.08,3.46,2.12,3.7,5,-s*14,s*17);
                    }
                });
                Paw(body,"Front",s,3,8,-1,2.45,stripe,true);
                if(diver)Joint("Fin"+Side(s),body,4*s,9,-6,b=>b.C(fire,4*s,7,-11,4,1,11));
            }
        }

        public void Tide(){
            int body=Joint("Shell",-1,0,6,0,b=>{
                b.C(dark,0,4,0,21,7,16);
                b.C(stripe,0,10,-1,17,4,12);
                b.C(light,0,13,0,13,2,9);
                b.C(belly,0,4,6,16,3,5);
                foreach(int s in sides){
                    for(int i=0;i<4;i++){
                        b.C(dark,s*(8+i),8-i*.6,4-i*3,6,4,3.5);
                        b.C(fire,s*(9+i),11-i*.6,4-i*3,5,1.25,2);
                    }
                    b.C(stripe,s*5,9,6,2,6,2);Eye(b,s,5,13,6,3.4);
                }
            });
            foreach(int s in sides){
                for(int j=0;j<3;j++){
                    double z=4-5*j;
                    Joint((j==0?"Front":j==1?"Mid":"Hind")+Side(s),body,s*9,7,z,b=>{
                        b.C(stripe,s*13,5,z,9,3,2.7);
                        b.C(dark,s*17,0,z,2,7,2.4);
                        b.C(fire,s*17,4,z,2.65,1,2.9);
                    });
                }
                Joint("Claw"+Side(s),body,9*s,8,6,b=>{
                    double t=s==1 && night?1.4:1;
                    b.C(stripe,12*s,6,10,4,5,9);
                    b.C(dark,13*s,6,15,7*t,7,8);
                    b.C(light,13*s,7.24,15.34,7.4*t,6.21,5.72);
                    for(int j=0;j<4;j++){
                        b.C(j==3?fire:stripe,s*(13-j*.8),5.1+j*.19,18.2+2*j,5-j*.73,2.1,3.05);
                        b.C(j==3?fire:light,s*(13-j*.8),11.36-j*.52,18.3+2*j,5.14-j*.73,1.86,3.07);
                    }
                });
            }
            if(night)Tail(body,8,-7,5,2,dark,4);
        }
    }
}
