using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Carver
    {
        public void Stalker(){
            bool bear=k==Cerbear;
            string coat=night?"#375485":bear?"#683D32":"#4B3658";
            string trim=night?"#A35E99":bear?"#A86338":"#BF7640";
            double y=bear?21:15,w=bear?20:13,z=15;
            int root=Joint("Spine",-1,0,y,0,b=>{
                b.C(dark,0,9,0,w-1,y-6,30);
                b.C(coat,0,10,-1,w,y-4,26);
                b.C(trim,0,y+4,6,w+1,4,16);
                b.C(coat,0,12,12,w+1,y-5,10);
                b.C(belly,0,10,13,8,y-8,7);
                foreach(int s in sides)for(int j=0;j<6;j++){
                    b.C(dark,s*w*.48,y-3,10-j*4,2.6,8-j%3,3.2);
                    b.C(fire,s*w*.56,y-1+j%3,10-j*4,1.1,1.7,2.8);
                }
            });
            int head=Joint("Head",root,0,y,z-3,b=>{
                b.C(coat,0,y,z,14,10,12);
                b.C(dark,0,y+8,z-1,12,3,10);
                b.C(trim,0,y+1,z+6,10,5,8);
                b.C(ink,0,y+2,z+10,8,3,2);
                foreach(int s in sides){
                    Eye(b,s,6.6,y+4,z+4,2.6);
                    b.C(trim,6*s,y+6.5,z+3,4,2.3,8);
                    b.C(belly,s*4,y-1,z+8,1.65,4,2);
                    for(int i=0;i<4;i++){
                        double r=s*(7+i*1.1);
                        b.C(dark,r,y+2+i*1.4,z-1-i,3.8,3.8,6+i);
                        b.C(i==3?fire:trim,r,y+4+i*1.4,z-1-i,4.1,1.48,5+i);
                    }
                    if(bear)for(int i=0;i<6;i++){
                        double x=s*(4+i*1.3),cy=y+8+1.54*i,cz=z-2-i*1.9;
                        b.C(night?fire:i>3?ivory:clay,x,cy,cz,4.7-i*.59,4-i*.32,3.9);
                        if(night && i==3)b.C(belly,x,cy+1,cz,1.8,6,1.85);
                    }
                }
            });
            Joint("Jaw",head,0,y,z+3,b=>{
                b.C(ink,0,y-1,z+5,9,2,10);
                b.C(belly,0,y-2,z+5,8,1.5,10);
            });
            foreach(int s in sides){
                Paw(root,"Front",s,w*.46,y,10,bear?7:5,coat,true);
                Paw(root,"Hind",s,w*.46,y-2,-10,bear?7:5,coat,true);
                if(k==Prowler || night && bear)Paw(root,"Mid",s,w*.44,y-2,1,4.15,trim,true);
                if(night && k==Prowler)Wing(root,s,w*.42,y+7,6,5,trim);
            }
            Tail(root,y,-13,bear?6:8,bear?-1:.34,coat,bear?1:7);
        }

        // A hunched walking geode. Concentric slabs expose the core, with a
        // small recessed face and long knuckles to distinguish it at range.
        void FaultWalker(){
            const string crust="#252138",rock="#433862",slate="#5D5683",ridge="#917CB6",vein="#D4776D";
            int body=Joint("Spine",-1,0,20,0,b=>{
                b.C(crust,0,11,0,18,12,14);
                b.C(rock,0,17,-2,24,15,18,9);
                b.C(slate,0,24,-4,28,10,16,8);
                b.C(crust,0,18,6,17,14,6,0,0,0);
                b.C(vein,0,18,9,10,10,3,0,45);
                b.C(fire,0,20,10,6,6,3,0,45);
                foreach(int s in sides){
                    for(int j=0;j<3;j++){
                        b.C(j==2?slate:rock,s*(8.1+j),14+j*4,7,8,4.8,7,6,22*s,-9*s);
                        b.C(j==1?fire:ridge,s*(8+j),15+j*4,10.7,5.3,1,1,6,22*s,-9*s);
                        b.C(j==1?vein:ridge,s*(4+j*5),29,-8,4,13-j*2,5,-21,-s*(11+j*9));
                    }
                }
            });
            Joint("Head",body,0,30,4,b=>{
                b.C(crust,0,27,5,14,11,12,13);
                b.C(rock,0,28,10,10,8,4);
                b.C(slate,0,33,7,16,5,13,15);
                b.C(ridge,0,36,6,9,3,8,17);
                foreach(int s in sides){
                    b.C(fire,s*3,31.15,12.42,4.12,1.5,1,0,s*16);
                    b.C(crust,s*3,32.88,12,7.12,2,2,0,s*16);
                    b.C(slate,s*5.7,27,10,3.12,5,5,12,-s*13);
                }
            });
            foreach(int s in sides){
                Joint("Front"+Side(s),body,s*14,28,-1,b=>{
                    double x=18*s;
                    b.C(crust,x,11,1,9,18,9,-12,-s*14);
                    b.C(slate,x,24,0,14,10,15,7,-s*22);
                    b.C(rock,x,28,-1,13,9,12,8,-s*11);
                    for(int i=0;i<3;i++){
                        b.C(ridge,x+s*(i-1)*3,32,2-i*3,4,9-i*2,4,-11,-s*24);
                        b.C(fire,x+s*(i-1)*3.1,38-i*2,1-i*3,3.2,3.6,3.5,-11,-s*24);
                    }
                    b.C(vein,x+s*2,15,3,10,3,9,-15);
                    b.C(rock,x+2*s,5,5,12,11,12,-18,s*8);
                    b.C(slate,x+2*s,8,10,11,6,5,-14,s*7);
                    for(int j=-1;j<=1;j++)b.C(crust,x+2*s+j*3.66,2.7+Math.Abs(j),10,3.35,6,7,16);
                });
                Joint("Hind"+Side(s),body,s*6,14,0,b=>{
                    b.C(rock,s*7,5,-2,9,12,10,-14,s*6);
                    b.C(slate,s*7.5,6,1,9.5,5,9,-18);
                    b.C(vein,s*8,4,0,8,3,9);
                    b.C(crust,s*8,0,.5,10,5,14);
                    for(int i=-1;i<=1;i++)b.C(rock,s*8+i*3.15,0,7,3,3.61,5,12);
                });
            }
        }

        public void Upright(TameLook look){
            if(k==Golem && night){FaultWalker();return;}
            bool rock=k==Golem,fish=k==Siren;
            string skin=rock?"#544B49":night?"#7E8BA9":fish?"#62AC9C":"#D9946C";
            string garb=night?"#352D62":rock?"#38323C":fish?"#18445F":"#6D3C52";
            string trim=night?"#A568C3":rock?"#917D66":fish?"#219B8F":"#C96133";
            int root=Joint("Spine",-1,0,17,0,b=>{
                if(fish){
                    b.C(skin,0,13,0,10,17,9);
                    for(int i=-2;i<=2;i++)b.C(trim,i*2,12,4.5,2.2,5-Math.Abs(i),1.5);
                    if(look.Has(TameSlot.Neck))b.C(look.Material(TameSlot.Neck,garb),0,27,0,12,2,10);
                    if(look.Has(TameSlot.Pack))b.C(clay,0,18,-7,10,10,6);
                    if(look.Has(TameSlot.Back))b.C(look.Material(TameSlot.Back,trim),0,14,-5,12,13,2);
                    if(look.Has(TameSlot.Charm))b.C(fire,0,25,7,2,2,1);
                    if(look.Has(TameSlot.Harness))foreach(int side in sides)
                        b.C(clay,side*3,15,6,2,12,2,0,0,side*16);
                    if(look.Has(TameSlot.Collar))b.C(dark,0,29,0,12,1,10);
                    if(!look.Has(TameSlot.Body))return;
                }
                var cloth=look.Material(TameSlot.Body,garb);
                var edging=look.Material(TameSlot.Body,trim);
                b.C(cloth,0,13,0,rock?17:10,17,10);
                b.C(edging,0,20,0,rock?21:13,9,11);
                b.C(dark,0,15,0,rock?19:12,3,11);
                b.C(cloth,0,25,0,rock?22:14,6,10);
                b.C(fire,0,22,6,4,4,2);
                foreach(int s in sides)for(int i=0;i<4;i++){
                    b.C(i%2==0?edging:cloth,s*(3+i),19+i*2,5,4,5,2);
                    b.C(light,s*(3+i),19+i*2,6.1,3,1,1.1);
                    if(!rock)b.C(i%2==0?edging:cloth,s*(3+i),9+i,2-i*2,4,6,3);
                }
            });
            if(fish && !look.CoversChest)
                foreach(int s in sides)
                    Joint("Chest"+Side(s),root,s*2.5,25,4,b=>b.C(skin,s*2.5,21,4,5,5,4,10,-s*8));
            Joint("Head",root,0,30,0,b=>{
                if(fish && look.Has(TameSlot.Head))b.C(look.Material(TameSlot.Head,trim),0,36,0,15,2.3,14);
                b.C(skin,0,29,0,12,11,11);
                b.C(garb,0,35,-1,14,6,12);
                b.C(garb,0,29,-5,13,8,6);
                b.C(rock?trim:skin,0,29,4,10,7,4);
                foreach(int s in sides){
                    b.C(ink,s*3,32,6,3,3,1);
                    b.C(fire,s*2.8,32.4,6.5,1.9,2.1,.6);
                    b.C(trim,s*3,35,5.9,6,1.5,2);
                    b.C(garb,s*6,30,-1,3,8,9);
                    for(int j=0;j<4;j++){
                        b.C(j==3 && night?fire:trim,s*(5+j*1.2),35+j*2,-1-j*2,3.5-j*.36,4,4);
                        if(!rock)b.C(j%2==0?trim:garb,s*(6+j),24+j,-5-j,3,10,4);
                    }
                }
                if(rock)b.C(fire,0,35,6,1.8,5,1);
                else b.C(dark,0,30,6.1,2,.63,.6);
            });
            foreach(int s in sides){
                if(fish && night)Wing(root,s,8,29,-4,6,garb);
                double x=s*(rock?14:8);
                Joint("Front"+Side(s),root,x,26,0,b=>{
                    if(fish){
                        b.C(skin,x,10,1,4,18,5);
                        if(look.Has(TameSlot.Front))b.C(look.Material(TameSlot.Front,trim),x,14,1,5,6,6);
                        return;
                    }
                    b.C(garb,x,16,0,rock?8:4,12,6);
                    b.C(trim,x,23,0,rock?10:5,7,9);
                    b.C(skin,x,10,2,rock?9:4,8,6);
                    b.C(dark,x,12,2,rock?10:5,2,7);
                    b.C(fire,x,13,5.6,rock?5:2,1.2,1);
                    if(rock)for(int i=-1;i<=1;i++)b.C(trim,x+3*i,8,4,2.6,4,5);
                });
                if(!fish)Paw(root,"Hind",s,rock?5.8:3.2,15,0,rock?8:4.1,rock?skin:clay,!rock);
            }
            if(fish){
                Joint("Pelvis",root,0,14,0,b=>{
                    for(int i=0;i<5;i++){
                        b.C(i%2==0?trim:garb,0,12-i*3,-i,11-i,4,10);
                        b.C(fire,0,13-i*3,5-i,4-i*.48,.85,1);
                    }
                });
                Tail(root,3,-7,6,1.13,trim,5);
            }
        }
    }
}
