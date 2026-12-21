namespace NeoniWorld;
partial class Scene {
    void Building(Lot lot){
        Local(lot.MidX,.036f,lot.MidZ,lot.North?PI:0,()=>{
            float w=lot.W,d=lot.D;
            bool home=lot.Name=="Neoni House",hall=lot.Name=="Town hall",shop=w<13&&!lot.Name.Contains("glasshouse");
            bool mill=lot.Name=="Cedar mill",glass=lot.Name.Contains("glasshouse");
            float h=mill?4.7f:hall?5.15f:home?5.9f:3.64f;
            int c=lot.Tint switch {1=>Plum,2=>0x427b69,3=>0xbc8143,_=>Indigo};
            int plaster=glass?0x9bd5ca:lot.Tint==1?0xf0c9a5:lot.Tint==3?0xffebc2:0xe5d6b9;
            int roof=glass?0x77bcb2:lot.Tint==2?0x44615e:lot.Tint==3?0x935447:Slate;
            Box(0,.086f,0,w+.8f,.17f,d+.8f,0x897a67,0,Stone);
            Box(0,h/2,0,w,h,d,plaster,0,Plaster);
            Box(0,.47f,0,w+.08f,.65f,d+.08f,Cedar,0,Wood);
            foreach(int s in Signs){
                for(int j=0;j<=4;j++)Box(s*w/2,h/2,d*(j/4f-.5f),.21f,h,.19f,Cedar,0,Wood);
                for(int j=0;j<=6;j++)Box(w*(j/6f-.5f),h/2,s*d/2,.18f,h,.18f,Cedar,0,Wood);
                for(int j=0;j<4;j++)Local(s*w/2,0,d*((j+.5f)/4-.5f),s*PI/2,()=>Screen(d/4-.42f,1.95f));
                if(home||hall)for(int j=-2;j<=2;j++)Local(j*w*.183f,h-3.1f,s*d/2,s<0?PI:0,()=>Screen(w*.167f,1.72f));
                Local(s*w*.306f,0,d/2,0,()=>Screen(w*.316f,1.88f));
            }
            Box(0,3.12f,0,w+.27f,.206f,d+.24f,Cedar,0,Wood);
            Local(0,0,d/2,0,()=>{
                Box(0,.104f,.67f,3.37f,.206f,1.32f,0x9a8f7e,0,Stone);
                Box(0,.21f,.31f,2.95f,.21f,.79f,Walnut,0,Wood);
                foreach(int i in Signs){
                    Box(i*.64f,1.62f,.1f,1.26f,2.78f,.21f,Cedar,0,Wood);
                    Box(i*.64f,1.92f,.214f,1.086f,1.75f,.043f,0x674331);
                    for(int j=-3;j<=3;j++)Box(i*.64f+j*.14f,1.974f,.249f,.041f,1.81f,.046f,Oak,0,Wood);
                    Box(i*.117f,1.304f,.273f,.054f,.52f,.085f,Brass);
                    Box(i*1.35f,1.68f,.24f,.162f,3.18f,.31f,Cedar);
                    Box(i*(w/2-.17f),1.6f,.87f,.137f,3.19f,.15f,Cedar);
                }
                Local(0,3.45f,.68f,0,()=>{
                    Box(0,0,0,w+.65f,.14f,1.78f,roof);
                    for(int j=0;j<2*w+1;j++)Box(j*.5f-w/2,.074f,0,.068f,.061f,1.78f,Shade(roof,1.22f));
                    Box(0,-.074f,.84f,w+.75f,.161f,.136f,Cedar);
                },.29f);
                if(shop||hall){
                    for(int k=-2;k<=2;k++){
                        Box(k*.57f,2.607f,.538f,.544f,1.034f,.057f,c,0,Linen);
                        Box(k*.57f,2.19f,.575f,.544f,.036f,.013f,White);
                    }
                    Tube(new(0,2.64f,.575f),new(0,2.64f,.586f),.199f,White,-1,18);
                    Tube(new(0,2.64f,.586f),new(0,2.64f,.594f),.163f,c,-1,16);
                    for(int j=0;j<5;j++)Ball(.09f*Sin(j*Tau/5),2.64f+.09f*Cos(j*Tau/5),.601f,.045f,.052f,.015f,White,8);
                    foreach(int s in Signs){
                        float t=1.84f*s;
                        Tube(new(t,2.4f,.9f),new(t,3.32f,.9f),.021f,Cedar);
                        Ball(t,2.508f,.9f,.246f,.388f,.245f,0xff7844,12,Glow);
                        foreach(int j in Signs)Pot(t,2.47f+j*.336f,.9f,.138f,.08f,Cedar);
                    }
                }
                if(lot.Name.Contains("market")){
                    foreach(int side in Signs)Produce(side*3.22f,1.27f,side);
                    Awning(w);
                }else if(lot.Name.Contains("tea")||lot.Name.Contains("kitchen")){
                    foreach(int side in Signs){
                        Box(side*3,.42f,1.91f,2.67f,.14f,.74f,Plum);
                        foreach(int j in Signs)Box(side*3+j,.22f,1.91f,.12f,.4f,.57f,Walnut);
                        Pot(side*3,.517f,1.91f,.22f,.28f,White,.136f);
                    }
                }else if(mill||lot.Name.Contains("joinery")){
                    for(int i=0;i<3;i++)for(int j=0;j<4-i;j++){
                        float y=.29f+i*.41f,z=.58f+.49f*j+.234f*i;
                        Tube(new(-w*.45f,y,z),new(-2,y,z),.239f,Walnut,-1,9,Wood);
                        Tube(new(-2,y,z),new(-1.97f,y,z),.202f,Honey,-1,10);
                    }
                    if(mill)Wheel(5.1f,2.13f,1.14f);
                }else{
                    foreach(int s in Signs){
                        Pot(s*w*.39f,.014f,1.38f,.34f,.64f,Clay,.427f,8);
                        Ball(s*w*.39f,.92f,1.38f,.49f,.54f,.51f,Moss,8);
                        for(int j=-2;j<=2;j++)Ball(s*w*.39f+.16f*j,1.2f+.18f*Noise(j),1.626f,.105f,.134f,.136f,s<0?0xf0a796:White,6);
                    }
                }
            });
            if(lot.Owner!=null){
                foreach(int side in Signs)Local(side*w*.28f,0,-d/2,PI,()=>{
                    Screen(2.56f,1.92f);
                    Box(0,.866f,.314f,2.77f,.324f,.492f,c,.02f,Wood);
                    for(int i=-3;i<=3;i++){
                        float px=i*.358f;
                        Ball(px,1.057f,.36f,.225f,.162f,.2f,Leaf,6);
                        Ball(px,1.211f,.396f,.105f,.091f,.107f,(i+lot.Tint)%2==0?0xffae93:White,6);
                    }
                    foreach(int j in Signs)Box(j*1.52f,1.935f,.13f,.359f,1.925f,.121f,c,0,Wood);
                });
                if(!home&&lot.Tint!=0){
                    float chimney=lot.Tint==2?w*.305f:-w*.305f;
                    Box(chimney,h+1.29f,-1,.91f,2.76f,1.11f,0x966049,0,Stone);
                    Box(chimney,h+2.688f,-1,1.13f,.19f,1.285f,Indigo);
                    Box(chimney,h+2.796f,-1,.681f,.048f,.76f,Dark);
                }
            }
            Roof(w,d,h,roof);
            if(lot.Name.Contains("smithy")||lot.Name.Contains("brewery")){
                Box(-w*.29f,h+1,-1.2f,1.41f,4.76f,1.41f,0x7d5140);
                Box(-w*.29f,h+3.46f,-1.2f,1.71f,.24f,1.71f,Dark);
            }
            if(lot.Name.Contains("clinic")){
                Box(0,4.21f,d/2+.63f,1.31f,1.31f,.18f,White);
                Box(0,4.21f,d/2+.74f,.29f,1,.05f,Moss);
                Box(0,4.21f,d/2+.74f,1,.29f,.05f,Moss);
            }
            if(hall||home){
                float shift=home?-3.5f:0;
                Local(shift,h+1.71f,0,0,()=>{
                    Box(0,1.04f,0,7,2.08f,5.67f,White);
                    foreach(int j in Signs)Local(j*1.71f,-.5f,2.86f,0,()=>Screen(3,1.48f));
                    Roof(7,6,2.14f,roof);
                });
            }
        });
    }
    void Screen(float w,float y){
        Box(0,y,.077f,w,1.74f,.15f,0x775241);
        Box(0,y,.161f,w-.13f,1.58f,.038f,0xe2be86,0,14);
        for(int j=1;j<w*3;j++)Box(j/3f-w/2,y,.202f,.046f,1.62f,.063f,Cedar,0,Wood);
        for(int j=-1;j<=1;j++)Box(0,y+j*.54f,.213f,w,.052f,.034f,Walnut);
        Box(0,y-.887f,.107f,w+.24f,.114f,.42f,Cedar);
    }
    void Roof(float w,float d,float h,int c){
        float len=d/2+.91f,a=.401f;
        foreach(int s in Signs){
            Local(0,h+.5f*len*Tan(a),s*len*.5f,0,()=>{
                float span=len/Cos(a)+.21f;
                Box(0,-.142f,0,w+1.97f,.29f,span,Cedar);
                Box(0,.029f,0,w+2.06f,.187f,span,c);
                int n=(int)(w+2)*3;
                for(int i=0;i<=n;i++)Box((i/(float)n-.5f)*(w+2),.14f,0,.077f,.084f,span,Shade(c,.91f+Noise(i)*.27f));
                for(int j=0;j<span*2;j++)Box(0,.134f,j*.5f-span/2,w+2,.032f,.042f,Shade(c,.82f));
                foreach(int j in Signs)Box(j*(w/2+1),.072f,0,.19f,.287f,span+.11f,Shade(c,1.13f));
            },s*a);
        }
        Tube(new(-w/2-1.28f,h+len*Tan(a)+.18f,0),new(w/2+1.28f,h+len*Tan(a)+.18f,0),.216f,c,-1,8);
        foreach(int s in Signs){
            float x=s*w/2;
            V a0=new(x,h-.16f,-d/2),b0=new(x,h-.16f,d/2),tip=new(x,h+len*Tan(a),0);
            Quad(a0,b0,tip,tip,White,V.UnitX*s);
            Box(x,h+.013f,0,.255f,.228f,d,Cedar);
            Box(x,h+.19f*len,0,.25f,.38f*len,.17f,Cedar);
        }
    }
    void Wheel(float x,float y,float z){
        Loop(new(x,y,z),1.91f,.159f,Cedar,true,20);
        for(int k=0;k<16;k++){
            float a=k*Tau/16;
            Tube(new(x,y,z),new(x+1.98f*Cos(a),y+1.98f*Sin(a),z),.079f,Oak,-1,6);
            Local(x+2*Cos(a),y+2*Sin(a),z,0,()=>Box(0,0,0,.35f,.2f,.72f,Walnut),0,a);
        }
        Tube(new(x,y,z-.56f),new(x,y,z+.48f),.346f,Iron);
    }
    void Awning(float w){
        foreach(int side in Signs){
            for(int j=0;j<7;j++){
                float x=(w/2-1.59f+j*.457f-1.371f)*side;
                Local(x,2.66f,1.746f,0,()=>{
                    int colour=j%2==0?Plum:White;
                    Box(0,0,0,.46f,.082f,1.75f,colour,0,Linen);
                    Box(0,-.134f,.868f,.46f,.274f,.043f,colour);
                },.27f);
            }
        }
    }
    void Produce(float x,float z,int side){
        Local(x,0,z,0,()=>{
            Box(0,.43f,0,2.83f,.85f,1.056f,Walnut,0,Wood);
            for(int j=0;j<4;j++)Box(0,.14f+j*.215f,.542f,2.83f,.174f,.057f,Oak,0,Wood);
            for(int j=-1;j<=1;j++){
                Box(j*.91f,.92f,.52f,.89f,.212f,.085f,Honey);
                Box(j*.91f,.8f,.592f,.35f,.26f,.038f,White);
                for(int k=0;k<10;k++)Ball(j*.91f+k%3*.249f-.246f,.98f+(k==9?.18f:0),k/3*.235f-.23f,.135f,.14f,.135f,
                    j==0?0xffbc41:j==side?0x9fba55:0xd85435,8);
            }
        });
    }
}
