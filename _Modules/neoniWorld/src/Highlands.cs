namespace NeoniWorld;

partial class Scene {
    // Surface coordinates follow the winding eastern foot of the ridge. Z runs north to south.
    internal static float Foot(float z){
        float k=Abs(z-District.Mine.Y);
        if(k<21)return District.Mine.X+19*(1-Sqrt(1-k*k/441));
        return -113+Min(1,(k-21)/12)*(3.45f*Sin(.143f*z)+2.5f*Cos(.33f*z));
    }
    static float HeightAt(float back,float z){
        float Ridge(float center,float spread)=>Exp(-Pow((back-center)/spread,2));
        float Fold(float scale)=>Sin(z*scale+back*scale*.72f)*Cos(z*scale*.42f-back*scale);
        float valley=1-.93f*Math.Clamp((Abs(z-22)-145)/32,0,1);
        float cliffs=6.2f*Exp(-Pow((z-District.Mine.Y)/19,4));
        float foothills=Ridge(18+6*Sin(z*.16f),12)*(10+4*Fold(.103f));
        float peak=23*Ridge(25,12)*Exp(-Pow((z+11)/18,2));
        float middle=Ridge(57+8*Sin(z*.085f),22)*(32+13*Fold(.072f)+6*Fold(.173f));
        float inland=Ridge(104+11*Cos(z*.07f),28)*(37+16*Fold(.089f)+7*Fold(.15f));
        float detail=5*Fold(.22f)+2*Fold(.56f)+1.15f*Fold(.78f);
        return valley*Max(0,cliffs*Ridge(0,10)+(foothills+peak+middle+inland+detail)*Min(1,back/8));
    }
    void Highlands(){
        void Rock(V a,V b,V c,int seed){
            V n=V.Cross(b-a,c-a);
            if(n.LengthSquared()<.00001f)return;
            n=V.Normalize(n);
            if(n.Y<0)n=-n;
            float y=(a.Y+b.Y+c.Y)/3;
            bool meadow=n.Y>.61f+.07f*Noise(seed);
            int colour=y>38+Noise(seed)*3&&n.Y>.46f?0xe2e1cd:meadow?y>26?0x688471:y>12?0x608453:0x84a45d:
                y>27?0x76777a:y>14?0x827974:0x93806b;
            int m=meadow?12:Stone;
            colour=Shade(colour,.91f+Noise(seed)*.14f);
            Put(a,n,colour,m);Put(b,n,colour,m);Put(c,n,colour,m);
        }
        V PointAt(float z,int k){
            float d=k<14?k*1.35f:18.9f+(k-14)*3.25f;
            if(k>0)d+=(Noise(k*38+(int)z*737)-.5f)*(k<14?.85f:2);
            float y=HeightAt(d,z);
            return new(Foot(z)-d,y,z);
        }
        var rng=new Random(739);
        for(int j=-169;j<206;j++){
            float z=j;
            V a=PointAt(z,0),b=PointAt(z+1,0);
            float dz=z-District.Mine.Y;
            if(dz is >=-3 and <3){
                Quad(a,b,new(b.X,4.35f,z+1),new(a.X,4.35f,z),0x72685e,V.UnitX,Stone);
            }else if(a.Y>0||b.Y>0){
                Quad(a,b,new(b.X,0,z+1),new(a.X,0,z),0x8c7967,V.UnitX,Stone);
                if(Abs(dz)<23&&j%2==0){
                    float size=1.12f+Noise(j);
                    Ball(a.X+.22f,.54f,z,size*.68f,size*1.15f,size,0x897761,7,Stone);
                }
            }
            for(int k=1;k<=71;k++){
                V c=PointAt(z+1,k),d=PointAt(z,k);
                Rock(a,b,c,k*87+j);Rock(a,c,d,k*87+j+351);
                float y=(a.Y+b.Y+c.Y+d.Y)/4;
                if(k<45&&k>1&&y<28&&y>1&&Abs(a.Y-c.Y)<2.1f&&rng.NextDouble()<(k<20?.18:.125)){
                    V p=(a+b+c+d)*.25f;
                    float h=3.4f+rng.NextSingle()*4.6f;
                    Local(p.X,p.Y-1.08f,p.Z,0,()=>Tree(0,0,h,4*(1+(k*59+j+211)%6)));
                }
                a=d;b=c;
            }
        }
        Local(District.Mine.X,0,District.Mine.Y,PI/2,MinePortal);
    }
    void MinePortal(){
        Pot(0,.002f,12,11.8f,.019f,0xc0ad83,11.8f,36,13);
        Box(0,2.2f,-10.9f,6.1f,4.6f,.2f,Dark);
        Box(0,4.47f,-5.27f,6.1f,.26f,11.16f,Dark);
        Box(0,.028f,-5.27f,6.1f,.05f,11.16f,0x53463c,0,Stone);
        foreach(int s in Signs){
            Box(s*3,2.21f,-5.26f,.25f,4.46f,11.2f,0x60564e,0,Stone);
            Lantern(s*3.86f,1.8f);
            Box(s*.82f,.185f,3.8f,.14f,.13f,28.6f,Iron,0,Steel);
            for(int j=0;j<7;j++){
                float x=(5+Noise(82+j)*2.5f)*s,z=2.8f+.64f*j;
                Tube(new(x,0,z),new(x+.57f*s,1.41f*Noise(j+57)+.38f,z),.32f,0x78beb9,.01f,5,Glow);
            }
        }
        for(int k=0;k<4;k++){
            float z=.45f-k*3.15f;
            Box(0,4.25f,z,6.59f,.57f,.68f,Cedar,.04f,Wood);
            foreach(int s in Signs){
                Box(s*2.675f,2.15f,z,.48f,4.33f,.56f,Walnut,.028f,Wood);
                Tube(new(s*2.62f,2.75f,z),new(s*1.49f,4.16f,z),.205f,Oak,-1,6,Wood);
                foreach(float h in new[]{.42f,3.58f})Box(s*2.675f,h,z,.534f,.22f,.601f,Iron);
            }
            if(k>0)Box(0,3.89f,z,.53f,.21f,.31f,0xffbc64,.04f,Glow);
        }
        for(int i=0;i<42;i++)Box(0,.111f,-10.4f+.68f*i,2.56f,.103f,.286f,Walnut,0,Wood);
    }
}
