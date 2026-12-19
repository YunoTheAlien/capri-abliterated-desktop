namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        public void DesertCactus(int x,int y,int z,bool lower=false,bool upper=false){
            int seed=unchecked(x*73856093^y*19349663^z*83492791)&int.MaxValue;
            const string deep="cactus-side",green="cactus-side",lime="#95BE52",bloom="#F04D52";
            void Box(string c,double dx,double dy,double dz,double w,double h,double d)=>
                C(c,x*32+16+dx,y*32+dy,z*32+16+dz,w,h,d);
            void Stem(int a,int b,int bottom,int h,int w,bool tip,bool flower){
                Box(deep,a,bottom,b,w,h,w-2);Box(green,a,bottom,b,w-2,h,w);
                foreach(int s in new[]{-1,1}){
                    Box(lime,a+1,bottom,b+s*w*.5,1.3,h,.7);
                    Box("#6FAC48",a+s*w*.5,bottom,b-1,.7,h,1.3);
                    for(int i=3;i<h-1;i+=7)
                        Box("#EBD68B",a+1,bottom+i,b+s*(w*.5+.7),.8,1,1.4);
                }
                if(!tip)return;
                Box("cactus-crown",a,bottom+h,b,w-2,1.4,w-2);
                if(!flower)return;
                Box(bloom,a,bottom+h+1,b,5,1.5,2);Box("#B92F49",a,bottom+h+1,b,2,1.5,5);
                Box("#FFCC43",a,bottom+h+2,b,2,1.8,2);
            }
            Stem(0,0,0,upper?32:28,10,!upper,seed%3!=1);
            if(upper && !lower && seed%2!=0)return;
            int angle=seed%4;
            int arms=lower?1+seed%2:2+seed%2;
            for(int i=0;i<arms;i++){
                int dir=(angle+(i==1?2:i==2?1:0))%4;
                int a=dir==0?1:dir==2?-1:0,b=dir==1?1:dir==3?-1:0;
                int start=(i==0?7:i==1?14:4)+(seed>>(i*4+3))%5;
                int h=Math.Min(27-start,(i==0?14:8)+(seed>>(i*3+1))%5);
                Box(deep,a*8,start,b*8,a==0?5:10,5,b==0?5:10);
                Box(green,a*8,start+1,b*8,a==0?6:9,4,b==0?6:9);
                Stem(a*11,b*11,start+1,h,6,true,i==0 && seed%3==1);
            }
        }
    }
}
