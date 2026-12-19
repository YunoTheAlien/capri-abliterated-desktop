using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Carver
    {
        // Same load-bearing joints, different profiles. The river hunter
        // carries a webbed tail and a narrow, low jaw. The hill hunter has
        // tall cheek muscles and a broad muzzle above short forelimbs.
        public void Tyrant(){
            bool sail=k==SailBack;
            string top=night?"#29375E":sail?"#31545B":"#49322B",
                flank=night?"#446794":sail?"#608682":"#865338",
                buff=night?"#60AEBC":sail?"#97AEA0":"#BC8052",
                fold=night?"#38375D":sail?"#425E65":"#643D2D",
                trim=night?"#905DAE":sail?"#BA5437":"#8E412B";
            int body=Joint("Spine",-1,0,32,0,b=>{
                b.C(belly,0,18,6,18,15,31,-3);
                b.C(flank,0,21,3,25,18,36,-3);
                b.C(fold,0,30,0,24,13,37,-2);
                b.C(top,0,37,1,18,8,34,-1);
                b.C(top,0,42,0,12,4,25);
                foreach(int s in sides){
                    b.C(buff,s*8,18.5,8,6,8,24,-9,-s*19);
                    b.C(flank,s*12,24,1,2.54,11,36,-4);
                    b.C(top,s*10.36,38,0,4.1,5,34,0,s*26);
                    if(night){
                        b.C(fire,s*13.24,29,8,.71,1.05,9,-18);
                        b.C(fire,s*13.28,27,1,.65,.76,6,-9);
                    }
                }
                for(int i=-6;i<=6;i++){
                    double h=sail?20-.42*i*i:5-.08*i*i;
                    double z=i*3.25;
                    if(sail || night){
                        // The surface sail is one central fin. Only the crystal
                        // animal has space between two distinct fins.
                        double taper=Math.Abs(i)*.12;
                        void Fin(double x,double width){
                            b.C(fold,x,40,z,width-.4,h+3,4.88,-9);
                            b.C(trim,x,43,z,width,h,3.78,-9);
                            b.C(night?fire:sand,x,42+h,z-.85,width-.18,2.23,3.44,-9);
                            if(sail)foreach(int side in sides)
                                if(x==0 || side*x>0)b.C(i%2==0?flank:top,x+side*width*.48,41,z,1,h*.57,1.16,-9);
                        }
                        if(night)foreach(int s in sides)Fin(s*6,4.16-taper);
                        else Fin(0,6.66-taper);
                    }else b.C(top,0,42,z,6-.25*Math.Abs(i),h,3.9,-21);
                }
            });
            double sy=sail?33:43,nz=sail?34:31;
            int neck=Joint("Neck",body,0,34,14,b=>{
                double pitch=sail?11:-20;
                b.C(belly,0,sail?24:28,23,13,10,24,pitch);
                b.C(flank,0,sail?27:32,23,17,13,24,pitch);
                b.C(top,0,sail?35:39,22,16,8,23,pitch);
                foreach(int s in sides)for(int i=0;i<4;i++){
                    double y=(sail?31:35)+i*(sail?-.85:1.76);
                    b.C(fold,s*8.5,y,15+4.18*i,2.85,8.64,4.6,-19);
                    b.C(buff,s*7.5,y-5,15+4.18*i,3.94,4.61,4.66,-22);
                }
            });
            int head=Joint("Head",neck,0,sy+1,nz-2,b=>{
                double w=sail?7:10;
                b.C(fold,0,sy-4,nz,w*2,14,15,6);
                b.C(top,0,sy+6,nz+.4,w*1.88,6,14,7);
                b.C(flank,0,sy-3,nz+9,w*1.65,10,14,6);
                b.C(flank,0,sy-3.16,nz+(sail?20:14),sail?8:14,sail?6.4:8.86,sail?24:14,4);
                b.C(top,0,sy+4,nz+11,w*1.37,4,16,15);
                double tip=nz+(sail?31:20);
                b.C(fold,0,sy-4,tip,sail?10:13,8,5,10);
                b.C(top,0,sy-.44,tip+.9,sail?9:12,4,4,14);
                foreach(int s in sides){
                    if(!sail){
                        b.C(fold,s*8.84,sy-2.72,nz+8.75,3.1,7.8,12,12,s*12,-s*16);
                        b.C(buff,s*9.31,sy-2.2,nz+6.5,2.8,2.3,10,-10,s*15,-s*16);
                        b.C(top,s*7.87,sy+7.5,nz+.84,5.2,5.6,15,12,s*24,-s*7);
                        b.C(fold,s*6.07,sy+1,nz+15,3.8,5.45,11,15,s*20,-s*9);
                    }
                    b.C(top,s*w,sy+3,nz+4,2.72,5.3,9,9);
                    Eye(b,s,w+.66,sy+4.6,nz+4,2.33);
                    b.C(trim,s*(w-.17),sy+7.29,nz+3.2,4.77,3.11,10.66,16);
                    b.C(flank,s*(w+.16),sy-4,nz-2,3.68,10.68,7,24);
                    b.C(buff,s*w,sy-3.41,nz-2,4.22,2.41,7.68,23);
                    b.C(ink,s*(sail?4.39:5.88),sy+.19,tip+.6,1.38,1.86,2.58,22);
                    for(int j=0;j<(sail?13:9);j++){
                        double z=nz+5.35+j*1.91,h=j%3==0?3:2;
                        b.C(ivory,s*(sail?3.64:6.12),sy-3.4-h,z,1.18,h+1.6,1.12,-12);
                    }
                    if(night)for(int j=0;j<3;j++){
                        b.C(trim,s*(w+1+j*1.45),sy+3+j*3,nz-6-j,2.92,7,3.84,-40);
                        b.C(fire,s*(w+1+j*1.45),sy+8+j*3,nz-8-j,2.16,1.91,2.44,-40);
                    }
                }
            });
            Joint("Jaw",head,0,sy-4,nz,b=>{
                int len=sail?34:23;
                b.C(ink,0,sy-7,nz+len*.5,sail?8:13,3.1,len);
                b.C(buff,0,sy-10,nz+len*.5-1,sail?9:14,4.36,len+1,-3);
                b.C(belly,0,sy-11,nz+len*.45-1,sail?7:11,3.27,len-3,-3);
                foreach(int s in sides){
                    b.C(flank,s*(sail?5:8),sy-8,nz+1,4,8,11,13);
                    for(int j=0;j<(sail?10:7);j++)
                        b.C(ivory,s*(sail?3.87:6.58),sy-6.62,nz+6+j*2.56,.94,2.34,1.1,8);
                }
            });
            foreach(int s in sides){
                Joint("Front"+Side(s),body,s*10,27,17,b=>{
                    double x=s*(sail?11:9),y=sail?13:18;
                    b.C(flank,x,y,17,sail?6:4,29-y,6.3,19);
                    b.C(buff,x,y-1,20,4,4.36,10,-21);
                    for(int j=0;j<(sail?3:2);j++){
                        b.C(fold,x+s*j*1.48,y-2,25,1.62,5,2,12);
                        b.C(ink,x+s*j*1.48,y-3.7,24,1.22,3.4,1.4,37);
                    }
                });
                double u=s*10.6,lead=-s*4.4;
                int thigh=Joint("Hind"+Side(s),body,u,33,-5,b=>{
                    b.C(fold,u,21,-5,14,18,18,-13);
                    b.C(flank,u,14,lead*.5,13,21,14,-32-s*8);
                    b.C(flank,u*1.25,20,-2,9,14,14,-25);
                    b.C(buff,u,13,6+lead,10,10,10,-22);
                    for(int j=0;j<4;j++){
                        b.C(j%2==0?fold:top,s*17.19,27-j*2,-7+j*1.61,2.43,2.36,7,26);
                        if(night)b.C(fire,s*18.51,27-j*2,-7+j*1.61,.68,.93,4.6,26);
                    }
                });
                int knee=Joint("Knee"+Side(s),thigh,u,17,6+lead,b=>{
                    b.C(fold,u,5.37,.5+lead,8,16.16,7.6,53);
                    b.C(flank,u,8,1.36+lead,8.54,14,6.22,53);
                });
                Joint("Hock"+Side(s),knee,u,8,-5+lead,b=>{
                    b.C(top,u,7,-5+lead,7.3,5.5,7.45);
                    b.C(buff,u,1.13,-3.22+lead,5.85,8.46,5.71,-24);
                    for(int i=-1;i<=1;i++){
                        b.C(fold,u+i*3.25,.28,1+lead,3.6,3.54,10.5,8,0,i*9);
                        b.C(ink,u+i*4.28,0,7+lead-Math.Abs(i),2.85,2.42,4.34,14,0,i*9);
                    }
                });
            }
            Sweep(body,31,-13,18,sail?13:11,flank,top,buff,sail);
        }

        void Sweep(int body,double low,double start,double thickness,int count,string flank,string upper,string bib,bool fin){
            int parent=body;
            for(int j=0;j<count;j++){
                double t=(double)j/count,w=thickness*(1-.94*t),z=start-j*6,
                    y=low-5*Math.Sin(2.6*t)+Math.Pow(t,6)*6;
                parent=Joint("Plume "+j,parent,0,y,z,b=>{
                    b.C(flank,0,y-w*.48,z-3,w*.95,w,7.09);
                    b.C(upper,0,y+w*.2,z-3,w*.83,w*.46,7.15);
                    b.C(bib,0,y-w*.56,z-3,w*.74,w*.33,7);
                    if(fin){
                        b.C(upper,0,y,z-3,w*.34,w*.53+6,6.88,-12);
                        b.C(night?fire:"#BF593F",0,y+w*.51+4,z-3.75,2,3,6.7,-12);
                    }
                    // A luminous tendon follows each joint, narrowing with the tail.
                    if(night)foreach(int s in sides)b.C(fire,s*w*.47,y,z-3,.48,Math.Min(1.3,w*.16),6.32);
                });
            }
        }

        public void Sauropod(){
            string top=night?"#342C67":"#24443E",hide=night?"#415A8C":"#597F67",
                band=night?"#415491":"#3A6358",bib=night?"#75B8C4":"#BCAC71";
            int body=Joint("Spine",-1,0,31,0,b=>{
                b.C(bib,0,15,-1,22,16,45);
                b.C(hide,0,19,0,29,20,47);
                b.C(band,0,30,-3,28,13,40);
                b.C(top,0,38,-2,23,8,34);
                b.C(top,0,43,-3,16,5,24);
                foreach(int s in sides)for(int i=0;i<10;i++){
                    double z=19-i*4.2,h=7+Math.Sin(i*2.8)*3;
                    b.C(band,s*13.38,32-h,z,3.1,h+6,4.5,11);
                    b.C(night?fire:bib,s*14.73,29-h,z+1,1.3,2.11,2.72,-15);
                }
            });
            int neck=Joint("Neck",body,0,32,17,b=>{
                for(int j=0;j<9;j++){
                    double y=34+j*5.1,z=17+4.1*j-.133*j*j,w=18-j*1.31,tilt=45-j*3.23;
                    b.C(hide,0,y-6,z,w,11,w,tilt);
                    b.C(top,0,y-4,z-w*.32,w*.78,10,w*.44,tilt);
                    b.C(bib,0,y-6,z+w*.37,w*.67,10,w*.37,tilt);
                    foreach(int s in sides){
                        b.C(band,s*w*.47,y-3,z,1.64,5,5,tilt);
                        b.C(j%2==0 && night?fire:bib,s*w*.53,y-2,z+1,.76,1.51,2.81,tilt);
                        if(night)b.C(j%3==0?fire:stripe,s*w*.37,y+2,z-w*.63,1.4,3,10,25);
                    }
                }
            });
            Joint("Head",neck,0,76,42,b=>{
                b.C(hide,0,73,46,11,10,13,11);
                b.C(bib,0,71,51,9,4,14,8);
                b.C(band,0,74,54,9,6,9,16);
                b.C(top,0,81,46,9,4,10,11);
                foreach(int s in sides){
                    Eye(b,s,5.47,77,47,1.93);
                    b.C(top,s*5.29,79,47,2.21,2,6,15);
                    b.C(ink,s*3.43,77,57,1.38,1.91,2.2,19);
                }
            });
            foreach(int s in sides)foreach(int end in sides){
                bool front=end>0;
                double x=s*10.5,z=end*15-s*2.4,w=front?9.77:12;
                string leg=(front?"Front":"Hind")+Side(s);
                int limb=Joint(leg,body,x,31,z,b=>{
                    b.C(band,x,14,z,w+2,21,w+3,8*end);
                    b.C(hide,x,6,z,w,17,w+1,-5*end);
                    b.C(band,x,2,z,w-1,10,w,-5*end);
                });
                Joint("Sole "+leg,limb,x,4,z+end*w*.31,b=>{
                    b.C(top,x,.1,z+1,w+.36,4.9,w+2);
                    for(int j=-1;j<=1;j++)b.C(bib,x+j*2.77,0,z+w*.5+1,2.44,2.36,2.66);
                });
            }
            Sweep(body,31,-21,21,18,hide,top,bib,false);
        }
    }
}
