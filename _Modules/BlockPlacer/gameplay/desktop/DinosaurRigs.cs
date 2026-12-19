using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Carver
    {
        public void Strider(){
            bool small=k==Compy,crest=k==CrestGrazer;
            string skin=k==CrestRunner?night?"#127181":"#3A9278":night?"#375484":small?"#819949":crest?"#B5723E":"#95513B";
            string rust=night?"#C35298":small?"#E5C454":"#D77834";
            double length=small?17:25,wide=small?8:crest?16:13;
            double baseZ=length*.5,chin=crest?30:small?24:22;
            int body=Joint("Spine",-1,0,18,-2,b=>{
                b.C(skin,0,13,-1,wide,11,length);
                b.C(belly,0,12,1,wide-2,3,length-2);
                b.C(skin,0,18,-2,wide-1,8,length-4);
                b.C(dark,0,25,-3,wide*.6,1.6,length*.75);
                // The side bands are coat art. Keep a single luminous shoulder
                // feather where the Basin form actually catches the light.
                if(night)foreach(int s in sides)
                    b.C(fire,s*wide*.5,20,baseZ-4,.83,1.36,5,-27);
            });
            int neck=Joint("Neck",body,0,20,baseZ-4,b=>{
                for(int i=0;i<4;i++){
                    double y=18+(chin-17)*i/3;
                    b.C(skin,0,y,baseZ-3+i*2.4,9-i,8,6,crest?32:19);
                    b.C(belly,0,y-.7,baseZ-.5+i*2.4,6-i*.45,4.4,2.5,crest?32:19);
                    b.C(rust,0,y+5,baseZ-5+i*2,5,4,3);
                }
            });
            double nose=baseZ+7,snout=crest?10:small?6:10;
            int head=Joint("Head",neck,0,chin+3,nose-2,b=>{
                b.C(skin,0,chin,nose,11,9,11,9);
                b.C(dark,0,chin+8,nose-.5,9,1.4,9);
                b.C(skin,0,chin+1,nose+snout*.5+3,7,4,snout+2,7);
                b.C(crest?ink:dark,0,chin+1,nose+snout+3,crest?10:6,3.5,3);
                foreach(int s in sides){
                    Eye(b,s,5.48,chin+4.5,nose+2,2.4);
                    b.C(rust,5.1*s,chin+6.9,nose+1,2.9,1.9,8);
                    b.C(ink,s*2.5,chin+4.5,nose+snout+1,1,1,1.7);
                    if(!crest)for(int i=0;i<3;i++)
                        b.C(ivory,s*3.25,chin-.23,nose+5+i*2.7,1,1.5,1.2);
                    if(crest || night || k==CrestRunner)for(int i=0;i<(crest?7:4);i++){
                        double x=s*((night?2:1)+i*(night?.83:.16));
                        b.C(crest?dark:rust,x,chin+6+i*.91,nose-3-i*2.3,3.2,4,4,22);
                        b.C(fire,x,chin+9.5+i*.91,nose-3-i*2.3,2.5,1.2,3.5,22);
                    }
                }
            });
            Joint("Jaw",head,0,chin+1,nose,b=>{
                b.C(ink,0,chin-.8,nose+snout*.5+2,6.6,1.45,snout+5);
                b.C(belly,0,chin-2.35,nose+snout*.5+2,6.4,1.8,snout+5.5);
            });
            foreach(int s in sides){
                if(k==CrestRunner && night)Paw(body,"Mid",s,wide*.45,16,5,3.85,skin);
                if(night)Wing(body,s,wide*.45,21,baseZ-3,7,rust);
                Joint("Front"+Side(s),body,s*wide*.4,20,baseZ-2,b=>{
                    b.C(skin,s*wide*.48,13,baseZ-2,3.4,8,4.1,16);
                    b.C(rust,s*wide*.48,11.2,baseZ+1,3.3,3.4,8,crest?47:14);
                    for(int i=0;i<2;i++)b.C(ivory,s*(wide*.47+i*1.44),crest?6:9,baseZ+4,1.14,4,1.9,-16);
                });
                double x=s*wide*.44;
                int leg=Joint("Hind"+Side(s),body,x,19,-5,b=>{
                    b.C(skin,x,10,-4,wide*.52,13,9,-24);
                    b.C(rust,x*1.18,13,-4,wide*.35,9,7.3,-22);
                    b.C(dark,x*1.29,16,-5,wide*.26,3.3,6,13);
                    b.C(rust,x,9,-1,wide*.41,5,5);
                    b.C(dark,x,4,-4,3.8,10,5,46);
                    b.C(skin,x,5,-7,3.6,3.7,5);
                    b.C(belly,x,1,-8,3.2,6,3.1);
                });
                Joint("Sole Hind"+Side(s),leg,x,2,-8,b=>{
                    b.C(dark,x,.14,-6,5,2.36,6);
                    for(int j=-1;j<=1;j++){
                        b.C(rust,x+j*1.8,0,-2,1.74,2.1,6-Math.Abs(j));
                        b.C(ink,x+j*1.8,.09,1-Math.Abs(j),1.6,1.31,2.65);
                    }
                });
            }
            Tail(body,19,-baseZ,wide*.74,small?.68:-.6,skin,crest?8:6);
        }

        public void Grazer(){
            bool shield=k==ClubTail,frill=k==ThreeHorn;
            string skin=night?"#365C83":frill?"#A54D36":shield?"#61564A":"#567458";
            string ridge=night?"#A0599D":shield?"#967B56":"#C96333";
            int body=Joint("Spine",-1,0,15,0,b=>{
                b.C(belly,0,8,0,16,8,27);
                b.C(skin,0,10,0,21,12,31);
                b.C(skin,0,17,-1,19,8,27);
                b.C(dark,0,23,-2,15,3,22);
                b.C(skin,0,19,12,18,6,9,26);
                b.C(skin,0,15,-15,17,8,10,-34);
                foreach(int s in sides)for(int i=0;i<5;i++){
                    b.C(i%2==0?ridge:dark,s*10.3,18-i%3,10-i*5,1,4+i%3,3.3);
                    b.C(light,s*10.65,16-i%3,10-i*5,.95,1.6,2);
                }
                if(k==PlateBack)for(int i=-3;i<=3;i++){
                    double h=15-Math.Abs(i)*2.9,z=i*4.6,x=(i%2==0?1:-1)*(night?5:2);
                    double angle=18-i*3;
                    b.C(dark,x,22,z,4,h,4.2,angle);
                    b.C(ridge,x,24,z,4.37,h-2,4.1,angle);
                    b.C(fire,x,21+h,z+h*.14,2.74,2,2.68,angle);
                    b.C(light,x,23+h*.46,z+.44,4.42,1.63,2.92,angle);
                    if(night)b.C(fire,-x,22,z,1.8,h*.67,4);
                }
                if(shield || night)foreach(int s in sides)for(int i=-3;i<=3;i++){
                    b.C(ridge,s*6,22,i*4.22,6,4,4,0,-s*23);
                    b.C(night?fire:belly,s*11,20,i*4.22,6,2.8,3,0,s*21,-s*19);
                    if(shield){
                        b.C(ridge,s*2.82,24,i*4.52,5,5-Math.Abs(i)*.7,4,37,s*11);
                        b.C(light,s*7,24,i*4.52,2,3.67,2.5,0,-s*37);
                    }
                }
            });
            double y=frill?15:shield?10:7,z=frill?24:25;
            int neck=Joint("Neck",body,0,17,11,b=>{
                for(int j=0;j<5;j++){
                    double cy=15+(y-15)*j/4,cz=12+j*2.67;
                    b.C(skin,0,cy,cz,11-j*.73,8,7,frill?0:24);
                    b.C(belly,0,cy-.7,cz+2.7,7,5,2.8,frill?0:24);
                }
            });
            Joint("Head",neck,0,y+3,z-2,b=>{
                b.C(skin,0,y,z,frill?15:10,9,12,11);
                b.C(belly,0,y-1,z+4,10,3,11);
                b.C(skin,0,y+2,z+6,9,4,7,13);
                b.C(dark,0,y+1,z+9,8,4,3,19);
                foreach(int s in sides){
                    Eye(b,s,frill?7.2:5.25,y+4,z+2,1.78);
                    b.C(ridge,s*(frill?7.3:5.1),y+6,z+1,2.76,2,6.43,19);
                    b.C(ink,s*2,y+4,z+10,1.3,1.55,1.4);
                    if(frill){
                        for(int j=0;j<5;j++){
                            double r=s*(2+2.5*j),h=19-j*j*.52;
                            b.C(dark,r,y+1,z-6,4,h,5);
                            b.C(ridge,r,y+5,z-3.5,3,h-5,1.5);
                            b.C(fire,r,y+h-2,z-2.5,2,2.2,1);
                            b.C(ivory,r,y+h,z-6,2,2.4,2.2);
                        }
                        for(int j=0;j<6;j++)
                            b.C(night?fire:ivory,s*(5+j*(night?1:.19)),y+7+j*1.4,z+2+j*2,3.8-j*.51,3.6-j*.38,3.7,-33);
                    }
                    if(shield)b.C(ridge,s*6,y+6,z-2,5,3,8,26,0,-23*s);
                }
                if(frill)b.C(ivory,0,y+5,z+8,2.8,5,3,26);
            });
            foreach(int s in sides)foreach(int dir in sides){
                double x=s*8.56,along=dir*10.33-s*1.37,w=dir==1?6.4:7.9;
                string leg=(dir==1?"Front":"Hind")+Side(s);
                int limb=Joint(leg,body,x,18,along,b=>{
                    b.C(skin,x,8,along,w,13,w+1,dir*16);
                    b.C(ridge,x*1.22,12,along,w*.62,6,w-1,dir*19);
                    b.C(skin,x,2,along-dir,w*.74,9,w*.76,-dir*18);
                });
                Joint("Sole "+leg,limb,x,3,along+dir*.55,b=>{
                    b.C(dark,x,0,along+1,w,3.47,w+1);
                    for(int j=-1;j<=1;j++)b.C(belly,x+j*1.92,0,along+w*.5+1.28,1.51,1.63,1.62,11);
                });
            }
            Tail(body,16,-14,12,shield?-.87:-1.12,skin,6);
        }
    }
}
