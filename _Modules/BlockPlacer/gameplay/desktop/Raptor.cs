namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Carver
    {
        // The haunch bears the weight. The ankle folds back under it, keeping
        // the heel off the ground. +Z is forward, Y is the sole of each box.
        public void Hunter(bool machine){
            string mantle=machine?"#D7DCE0":night?"#49477E":"#425C65",
                flank=machine?"#798998":night?"#265378":"#638182",
                edge=machine?"#F5F3DD":night?"#6299AD":"#A3AC92",
                under=machine?"#384351":night?"#7395BD":"#D7BB86",
                ridge=machine?"#315278":night?"#50358A":"#183849",
                shadow=machine?"#142334":night?"#231B48":"#253341",
                seam=machine?"#0D1423":night?"#16132F":"#172630",
                flash=machine?"!36CDFF":night?"!66FBF5":"#E28D3B",
                vane=machine?"#328FA9":night?"#BA67BD":"#317282";
            void Bearing(Batch b,int s,double x,double y,double z,double r){
                if(!machine)return;
                for(int i=0;i<4;i++){
                    double d=r*(1-i*.22);
                    b.C(i switch{0=>seam,1=>flank,2=>flash,_=>edge},s*(x+i*.41),y-d/2,z,1.5,d,d,45*i);
                }
            }
            int body=Joint("Spine",-1,0,28,0,b=>{
                b.C(under,0,19,5,12,11,24,-5);
                b.C(mantle,0,22,3,16,13,30,-4);
                b.C(flank,0,24,13,14,12,14,-8);
                b.C(shadow,0,30,3,12,7,27,-4);
                foreach(int s in sides){
                    for(int i=0;i<6;i++){
                        double y=26.6+i*.4,z=-8+4.3*i;
                        b.C(i%2==0?flank:mantle,s*7.35,y-3,z,2.9,10.4,5.5,-21);
                        b.C(machine?seam:ridge,s*8.63,y+.66,z-.1,1.14,6,2.15,-21);
                        b.C(i%2==0?flash:edge,s*8.67,y-1.3,z+.8,1.14,1.28,1.67,-22);
                        b.C(mantle,s*5.9,y+4,z-1,5.2,5.7,5.2,-13,-s*28);
                    }
                }
                for(int j=0;j<10;j++){
                    double h=3+Math.Max(0,5-Math.Abs(j-6))*(night?1.33:.74);
                    b.C(j%2==0?ridge:shadow,0,33+j*.26,-11+3.2*j,3,h,3.8,-36);
                    b.C(j%3==0?flash:vane,0,32.12+j*.26+h,-11.65+3.2*j-h*.26,2.36,1.9,2.7,-36);
                }
            });
            int neck=Joint("Neck",body,0,31,15,b=>{
                b.C(under,0,24,22,9,10,19,-24);
                b.C(mantle,0,28,22,11,11,19,-21);
                if(!machine)foreach(int s in sides){
                    b.C(flank,s*4.72,27,21,4.4,9.6,16,-29,s*17,s*5);
                    b.C(under,s*3.4,24,23,3.7,5.7,16,-24,s*22);
                }
                for(int j=0;j<4;j++){
                    b.C(j%2==0?ridge:flank,0,33+j*1.6,16+3.3*j,9.5,6,4.7,-30);
                    foreach(int s in sides)b.C(j==1?flash:edge,s*5.26,29+j*1.7,19+j*3.5,1.66,1.85,4.28,-22);
                }
            });
            int head=Joint("Head",neck,0,36,30,b=>{
                b.C(shadow,0,31.2,34,12,11,13,7);
                b.C(mantle,0,38,35,11,6,13,10);
                b.C(flank,0,32,43,9,7,12,8);
                b.C(mantle,0,31.8,49,8,4.9,6,10);
                b.C(shadow,0,31.7,51,6.5,3.3,3.5,7);
                b.C(edge,0,37.9,43,6.3,2.3,13,18);
                for(int s=-1;s<=1;s+=2){
                    if(!machine){
                        b.C(flank,s*4.8,32,40,2.8,4.5,10,11,-s*13,-s*9);
                        b.C(edge,s*5.54,32.8,37,2.1,1.35,8,-11,0,-s*11);
                        b.C(vane,s*5.99,39,32,3.4,3.8,10,22,s*19,-s*8);
                    }
                    b.C(mantle,s*5.97,31.1,31.3,2.86,7.7,7.6,35);
                    b.C(shadow,s*5.35,35.1,36.7,2.7,5,8,11);
                    b.C(flash,s*6.72,36.1,37.32,.56,2.54,3.58,16);
                    b.C(machine?edge:ink,s*7.02,36.05,37.93,.35,2.17,.93,4);
                    b.C("#FFFAD8",s*7.23,37.77,37.54,.3,.72,.74);
                    b.C(mantle,s*5.64,39.1,36.18,3.66,3.5,13,16);
                    b.C(edge,s*6.94,38.41,37.24,1.2,1.2,8.51,16);
                    b.C(ink,s*3.95,34.08,49.73,1,1.42,2.06,19);
                    b.C(mantle,s*4.34,32.7,42.88,1.2,2.8,7,-11);
                    b.C(machine?flash:vane,s*6.64,33.6,31,1.9,1.35,7.2,28);
                    for(int i=0;i<4;i++)
                        b.C(i==3?vane:ridge,s*(4+i*.59),39-i*1.14,28-i,2.52,2.5,10-i,24-9*i);
                    for(int j=0;j<8;j++){
                        double d=j%3==0?1.8:1.02;
                        b.C(ivory,s*(4.03-j*.13),32-d,36+j*2,1,d+.52,1.14,-15);
                    }
                }
            });
            Joint("Jaw",head,0,32,31,b=>{
                b.C(seam,0,29.38,40.5,7.3,2.13,21);
                b.C(under,0,28,40.66,7.7,2.51,21.4,-3);
                foreach(int s in sides){
                    b.C(flank,s*4,28,34.2,2.8,3.43,9);
                    for(int j=0;j<5;j++)b.C(ivory,s*3.5,30.12,40.9+j*2.05,.63,1.36,.91,13);
                }
            });
            foreach(int s in sides){
                int arm=Joint("Front"+Side(s),body,s*7,28,16,b=>{
                    b.C(flank,s*8.5,18.7,14,5.1,12.7,5.7,22);
                    b.C(mantle,s*9.5,22.4,15.3,4.1,8.4,7.24,27);
                    b.C(shadow,s*9.6,17,17,4.15,4.28,12,11);
                    b.C(edge,s*10.17,17.74,18,3.63,3.52,8,11);
                    Bearing(b,s,11.26,27.1,16,4.77);
                    for(int j=0;j<3;j++){
                        b.C(under,s*(8+j*1.52),13+j*.45,22,1.51,5.74,2.4,21);
                        b.C(seam,s*(8+j*1.52),11.5+j*.45,20.54,1.34,3,1.64,36);
                    }
                });
                if(!machine)Wing(arm,s,10.2,22,16,night?10:5,ridge);
                double x=s*7.7;
                int leg=Joint("Hind"+Side(s),body,x,29,-3,b=>{
                    b.C(shadow,x,14,1,8.8,19,11.7,-33);
                    b.C(flank,x,20.8,-2,9.53,13.4,13.45,-14);
                    b.C(mantle,x*1.24,17.65,1.9,6.3,14.3,10.71,-34);
                    for(int j=0;j<3;j++)
                        b.C(j==1?flash:ridge,s*12.52,23.6-j*2.19,-3.2+j*1.31,1.45,1.33,5.6,9);
                    b.C(edge,x,14.35,7,7.5,6.3,6.45,-32);
                    Bearing(b,s,12.8,28,-3,8.44);
                });
                int shin=Joint("Knee"+Side(s),leg,x,17,6,b=>{
                    b.C(shadow,x,6.16,.3,5.22,15.67,5.8,55);
                    b.C(mantle,x*1.13,7.1,1.14,4.2,12.8,4.85,55);
                    b.C(edge,x*1.22,7.65,.2,2.4,10.3,1.82,55);
                    Bearing(b,s,11.4,16,6,4.2);
                });
                Joint("Hock"+Side(s),shin,x,9,-6,b=>{
                    b.C(shadow,x,6.91,-5.8,5.3,4.62,6.6,22);
                    b.C(flank,x,1.36,-4.05,3.76,8.2,4.2,-23);
                    b.C(under,x,1.82,-2.75,3.04,6.43,3.41,-23);
                    Bearing(b,s,10.21,9,-5.8,3.7);
                    for(int j=-1;j<=1;j++){
                        double u=x+s*j*2.41,t=j<0?3.22:0;
                        b.C(mantle,u,t+.3,1.04,2.4,2.43,8.4,j<0?-38:0);
                        b.C(seam,u,t*1.53,5.74,1.76,1.81,4,j<0?41:6);
                    }
                });
            }
            int parent=body;
            for(int j=0;j<12;j++){
                double u=11.8-j*.9,y=30-3.2*Math.Sin(j*Math.PI/9),z=-10-5.47*j;
                parent=Joint("Plume "+j,parent,0,y,z,b=>{
                    b.C(flank,0,y-u*.5,z-2.7,u,u,6.7);
                    b.C(j%3==0?shadow:mantle,0,y+.15*u,z-2.57,u*1.1,u*.54,6.34);
                    b.C(j%3==0?flash:ridge,0,y+.49*u,z-3.1,1+u*.28,u*.42+1,3.24,-48);
                    foreach(int s in sides){
                        b.C(machine?flash:under,s*u*.475,y-u*.22,z-2.96,u*.13+.2,.72,4.66);
                        if(night && j>=7)b.C(j==11?flash:vane,s*(j-6)*1.46,y-1,z-2.7,2.32,2.33,6.54,0,0,-14*s);
                    }
                });
            }
        }
    }
}
