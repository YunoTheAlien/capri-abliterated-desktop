using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    sealed partial class Batch
    {
        public void Climber(RiverProfile profile,int x,int y,int z,Cell face){
            // A narrow strip on the bark leaves the adjacent walking cell free.
            void Piece(string colour,int u,int v,int width,int height,double thickness){
                if(face.X==0)Part(x,y,z,colour,u,v,face.Z>0?32:-thickness,width,height,thickness);
                else Part(x,y,z,colour,face.X>0?32:-thickness,v,u,thickness,height,width);
            }
            // Endpoints belong to the joint so the neighbouring block continues
            // the curve even when it is drawn by another region.
            int Joint(int h)=>11+(int)(profile.Hash(x,h,z,5484)*9);
            int start=Joint(y),end=Joint(y+1);
            double bend=profile.Hash(x,y,z,5485)>.5?3:-3;
            int Stem(int i)=>(int)Math.Round(start+(end-start)*i/8d+bend*Math.Sin(i*Math.PI/8));
            for(int i=0;i<8;i++){
                int a=Stem(i),b=Stem(i+1);
                Piece(i%3==0?"#67743D":"#536533",Math.Min(a,b),4*i,2+Math.Abs(a-b),4,.8);
            }
            void Leaf(int i,bool right,string shade,string mid,string tip){
                int stem=Stem(i),h=i*4;
                void Band(string tint,int offset,int rise,int w,int height,double depth=1.6)=>
                    Piece(tint,right?stem+1+offset:stem+1-offset-w,h+rise,w,height,depth);
                Band(mid,0,1,4,2);
                Band(tip,2,3,4,2);
                Band(mid,4,0,4,3);
                Band(shade,3,-2,4,2);
                Band(shade,5,-4,2,2);
                Band(tip,3,1,2,2,1.9);
            }
            bool flip=profile.Hash(x,y,z,5486)<.5;
            Leaf(1,flip,"#446A30","#6D913C","#9AAD53");
            Leaf(profile.Hash(x,y,z,5491)<.5?3:4,!flip,"#395F2E","#57823B","#819D43");
            if(profile.Hash(x,y,z,5487)<.72)Leaf(6,flip,"#507634","#749744","#8FA951");
        }

        public void FallenLeaves(int x,int y,int z){
            // Each pile uses a few broken silhouettes in the existing litter colours.
            uint bits=unchecked((uint)(x*73856093 ^ z*19349663));
            bits=unchecked((bits^(bits>>16))*0x7feb352d);
            bits^=bits>>15;
            void Leaf(int a,int c,int layer){
                int direction=(bits&1)==0?-1:1;
                a+=(int)(bits>>1&7)-3;c+=(int)(bits>>4&7)-3;
                string colour=(bits>>7&3) switch{0=>"#906035",1=>"#A67E41",2=>"#939143",_=>"#876438"};
                void Top(string tint,int u,int v,int w,int d,double lift=0){
                    if((bits&512)!=0)(u,v,w,d)=(v,u,d,w);
                    Quad(tint,0,x+(a+u-w*.5)/32,y,z+(c+v-d*.5)/32,w/32d,(.35+layer*.18+lift)/32,d/32d);
                }
                Top(colour,-2*direction,-3,3,2);
                Top(colour,0,0,(bits&1024)==0?5:7,4);
                Top(colour,2*direction,3,3,2);
                Top("#78572C",0,0,1,4,.12);
                bits=unchecked((bits^(bits>>13))*0x7feb352d);
            }
            Leaf(8,9,0);
            if((bits&64)!=0)Leaf(21,8,1);
            Leaf(22,22,2);
            if((bits&128)!=0)Leaf(11,21,3);
        }
    }
}
