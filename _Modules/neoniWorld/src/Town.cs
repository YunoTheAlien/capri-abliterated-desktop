namespace NeoniWorld;
partial class Scene {
    const int Cedar=0x663c2d,Plum=0xae4237,Slate=0x46576a,Indigo=0x2d475b,Leaf=0x799d52;
    public Scene(List<Vertex> vertices,bool portrait,bool fins=true,Looks? look=null,Yards? yards=null,Lot? selected=null,Stance? kora=null){
        Triangles=vertices;Triangles.Clear();
        plan=new Plan();
        if(portrait){
            Pot(13,-.062f,37.7f,.99f,.072f,0x335250,.99f,80);
            Pot(13,.01f,37.7f,.99f,.024f,0xf2e5ce,.974f,80,Stone);
            Loop(new(13,.034f,37.7f),.915f,.003f,Brass,false,80);
        }else{
            Landscape();
            foreach(var lot in District.Lots)Building(lot);
            Gardens();
            yards??=Yards.Start();
            foreach(var h in District.Homes)Property(h,yards,h==selected);
        }
        if(kora is Stance pose)KoraRig.Shared.Value.Draw(Triangles,pose);
        else Cherry(fins,look??new Looks());
    }
    void Landscape(){
        Box(5,-1.7f,25,1100,2.4f,650,0x65b7b6,0,11);
        void Bank(int start,int end,Func<float,float> left,Func<float,float> right){
            V drop=new(0,-.8f,0);
            for(int z=start;z<end;z++){
                V a=new(left(z),0,z),b=new(left(z+1),0,z+1),c=new(right(z+1),0,z+1),d=new(right(z),0,z);
                Quad(a,b,c,d,0x9ebb6b,V.UnitY,12);
                Shore(a,b,-1);Shore(d,c,1);
                Quad(a,b,b+drop,a+drop,0x997345,-V.UnitX,Stone);
                Quad(c,d,d+drop,c+drop,0x997345,V.UnitX,Stone);
                if(z==start)Quad(a,d,d+drop,a+drop,0x997345,-V.UnitZ,Stone);
                if(z==end-1)Quad(b,c,c+drop,b+drop,0x997345,V.UnitZ,Stone);
            }
        }
        Bank(District.North,District.South,District.WestEdge,District.West);
        Bank(District.EastNorth,District.EastSouth,District.FarBank,District.EastEdge);
        // Sand shelves slope into the water. Keep the navigable channel open under bridges.
        void Shore(V a,V b,int sign){
            V Offset(V p,float distance,float y){
                float reach=Min(1,Min(p.Z-District.North,District.South-p.Z)/11);
                float width=3.95f+1.6f*Sin(.102f*p.Z)+.85f*Cos(.27f*p.Z);
                if(p.X>36&&p.X<125){
                    float straight=Math.Clamp(Min(p.Z+48,88-p.Z)/16,0,1);
                    width*=1-.68f*straight;
                }
                if(sign>0&&p.X>43&&p.X<48&&p.Z>76&&p.Z<86)width*=Math.Clamp((Abs(p.Z-District.Stream(46))-2.3f)/1.8f,0,1);
                if(p.X>36&&p.X<121&&p.Z< -30||p.X>36&&p.X<123&&p.Z>79)
                    width=Min(width,Max(.06f,(District.FarBank(p.Z)-District.West(p.Z))*.218f));
                return new(p.X+sign*width*reach*distance,y,p.Z);
            }
            void Band(float from,float to,float y,float end,int color,int mat)=>
                Quad(Offset(a,from,y),Offset(b,from,y),Offset(b,to,end),Offset(a,to,end),color,V.UnitY,mat);
            Band(0,.84f,-.04f,-.29f,0xf1d49b,13);
            Band(.84f,1,-.29f,-.47f,0xd4bc82,13);
            Band(1,1.08f,-.47f,-.474f,0xc0ebe0,11);
            Band(1.08f,1.85f,-.474f,-.495f,0x82cfc1,11);
        }
        foreach(var path in Roads.Paths){
            P[] points=path.Points;
            V a=default,b=default;
            for(int i=0;i<points.Length;i++){
                var d=P.Normalize(points[Math.Min(i+1,points.Length-1)]-points[Math.Max(0,i-1)]);
                V n=new V(-d.Y,0,d.X)*(path.Width/2);
                V at=new(points[i].X,.024f,points[i].Y);
                if(i>0)Quad(a,b,at+n,at-n,0xdab889,V.UnitY,13);
                a=at-n;b=at+n;
            }
        }
        for(int x=-95;x<46;x++){
            void Brook(float a,float b,float w){
                Quad(new(x,.035f,a-w),new(x,.035f,a+w),new(x+1,.035f,b+w),new(x+1,.035f,b-w),0x6ab7b1,V.UnitY,11);
                foreach(int j in Signs)Tube(new(x,.029f,a+j*w),new(x+1,.029f,b+j*w),.082f,0xc3b488,-1,5);
            }
            Brook(District.Stream(x),District.Stream(x+1),2.3f);
            if(x>=-6)Brook(District.Canal(x),District.Canal(x+1),1.37f);
        }
        foreach(var lake in District.Lakes){
            for(int j=0;j<64;j++){
                V Edge(int i,float scale,float y){
                    float a=Tau*i/64,r=(.88f+.065f*Sin(3*a+lake.x)+.05f*Cos(5*a+lake.z))*scale;
                    return new(lake.x+Cos(a)*r*lake.w,y,lake.z+Sin(a)*r*lake.d);
                }
                Quad(Edge(j,0,.03f),Edge(j,1,.03f),Edge(j+1,1,.03f),Edge(j+1,0,.03f),0x6ab7b1,V.UnitY,11);
                Quad(Edge(j,1,.03f),Edge(j,1.05f,.018f),Edge(j+1,1.05f,.018f),Edge(j+1,1,.03f),0xc7bc83,V.UnitY,13);
            }
        }
        foreach(int z in new[]{-4,14,30})Bridge(55,z,19,4,0);
        foreach(int x in new[]{-70,-16,26})Bridge(x,District.Stream(x),9,4,PI/2);
        foreach(int x in new[]{16,25,44})Bridge(x,District.Canal(x),5.6f,3.55f,PI/2);
        foreach(int z in new[]{20,39}){
            for(int j=0;j<17;j++)Box(46.1f+j*.4f,.02f,z,.384f,.22f,2.9f,Oak,0,Wood);
            foreach(int i in Signs)for(int j=0;j<3;j++)Pot(46.4f+j*3,-.67f,z+i*1.35f,.14f,1.1f,Walnut,-1,8);
        }
        var rng=new Random(3048);
        for(int i=0;i<5900;i++){
            float x=rng.Next(-166,169),z=rng.Next(District.North,District.South),height=2.9f+rng.NextSingle()*3.5f;
            if(!District.Clear(x,z,.44f*height)||Abs(z-81)<7&&x<20||Abs(x+65)<12&&Abs(z+32)<9)continue;
            Tree(x,z,height,i);
        }
        for(int i=0;i<38;i++){
            float x=-35+27*Noise(i*73),z=-39+14*Noise(i*39);
            if(!Roads.Near(x,z,2))Tree(x,z,3+Noise(i)*3,i);
        }
        foreach(var p in Roads.Paths.Where(t=>t.Width>=3.4f)){
            for(int i=5;i<p.Points.Length;i+=21){
                var pt=p.Points[i];
                float z=pt.Y+(i%2==0?1:-1)*(p.Width/2+.63f);
                if(District.Dry(pt.X,z,.5f)&&!Roads.Near(pt.X,z,.32f)&&!District.Lots.Any(t=>t.Reserved(pt.X,z,.4f)))Lantern(pt.X,z);
            }
        }
        for(int i=0;i<210;i++){
            float z=-35+Noise(351+i)*98,x=i%2==0?45.7f:64.52f;
            if(z< -6||z>40||Abs(z-20)<2||Abs(z-39)<2||Abs(z+4)<3||Abs(z-14)<3||Abs(z-30)<3)continue;
            if(x<50&&Abs(z-24.6f)<2)continue;
            Ball(x,-.116f,z,.425f,.312f,.363f,i%4==0?0x859279:0xafa781,6,Stone);
            for(int j=0;j<3;j++)Tube(new(x,0,z),new(x+.11f*j,.35f+Noise(65+i)*.37f,z+.22f*(j-1)),.069f,Moss,.008f,4);
        }
    }
    void Bridge(float x,float z,float w,float d,float yaw){
        Local(x,0,z,yaw,()=>{
            int n=(int)(w*2);
            for(int i=0;i<n;i++){
                float u=(i+.5f)/n-.5f,h=.06f+.54f*(1-4*u*u);
                Box(u*w,h-.116f,0,w/n-.01f,.26f,d,Shade(Oak,.95f+Noise(i)*.08f),0,Wood);
                foreach(int j in Signs){
                    float t=(d/2-.09f)*j;
                    Box(u*w,h+.86f,t,w/n+.012f,.136f,.15f,Plum);
                    Box(u*w,h+.45f,t,w/n+.012f,.079f,.08f,Cedar);
                    if(i%2==0||i==n-1){
                        Box(u*w,h+.5f,t,.13f,1.18f,.15f,Plum);
                        Box(u*w,h+1.09f,t,.16f,.1f,.18f,Brass);
                    }
                }
            }
        });
    }
    void Tree(float x,float z,float h,int seed,bool fruit=false){
        int c=fruit?Leaf:seed%13==0?0xf2a8ad:seed%7==0?0xd89d4c:seed%3==0?0x56834e:seed%3==1?0x43715c:0x769743;
        Pot(x,0,z,.044f*h,h*.64f,Cedar,.026f*h,6,Wood);
        if(seed%4==0&&!fruit){
            for(int i=0;i<3;i++)Pot(x,(.24f+i*.183f)*h,z,(.303f-.044f*i)*h,.424f*h,Shade(c,.91f+i*.09f),.03f,8);
        }else{
            for(int j=0;j<4;j++){
                float a=j*2.08f+seed;
                float px=x+(j==3?0:Sin(a)*h*.185f),pz=z+(j==3?0:Cos(a)*h*.185f);
                float y=h*(j==3?.817f:.53f+.05f*j);
                Ball(px,y,pz,h*.233f,h*.253f,h*.242f,Shade(c,.89f+.064f*j),8);
                if(fruit)for(int k=0;k<4;k++)Ball(px+h*.188f*Cos(k*1.6f),y,pz+h*.188f*Sin(k*1.6f),.136f,.136f,.136f,0xf97b32,6);
            }
        }
    }
    void Lantern(float x,float z){
        Box(x,1.4f,z,.13f,2.8f,.14f,Cedar);
        Box(x,.25f,z,.31f,.52f,.31f,Iron);
        Box(x,2.91f,z,.45f,.68f,.45f,0xffcf78,0,Glow);
        Pot(x,3.23f,z,.49f,.31f,Indigo,.094f,4);
        foreach(int i in Signs)Box(x,2.91f+i*.29f,z,.52f,.053f,.52f,Cedar);
    }
    void Gardens(){
        foreach(var lot in District.Lots){
            float side=lot.North?-1:1;
            for(int k=0;k<2;k++){
                float x=lot.X+lot.W*k+(k==0?.33f:-.33f);
                float z=lot.MidZ+side*(lot.D/2+1.26f);
                if(lot.Name=="Cedar mill"||lot.Name.Contains("joinery")||lot.Name.Contains("market"))continue;
                Ball(x,.38f,z,.69f,.5f,.64f,Moss,8);
                for(int j=0;j<6;j++){
                    float a=Tau*j/6;
                    Ball(x+.47f*Sin(a),.78f,z+.422f*Cos(a),.142f,.149f,.142f,k==0?0xe98775:0xffe6a1,6);
                }
            }
        }
        for(int x=0;x<5;x++)for(int z=0;z<4;z++)Tree(95+x*4,-1+z*4,3.8f+Noise(x+5*z),z,true);
        Local(District.Stage.X,0,District.Stage.Y,0,()=>{
            Pot(0,.01f,0,8.36f,.063f,0xd6c197,8.36f,12,Stone);
            Pot(0,.073f,0,7.8f,.014f,0xe4cfa8,7.8f,12,Stone);
            for(int i=0;i<3;i++)Box(0,.17f+i*.21f,3.68f-i*.39f,3.15f,.23f,.58f,Honey,0,Wood);
            for(int j=0;j<3;j++){
                float z=-4+j*4;
                foreach(int s in Signs){
                    Box(s*6.6f,2.32f,z,.18f,4.52f,.18f,Cedar);
                    Box(s*6.6f,4.68f,z,.33f,.34f,.33f,Brass);
                }
                for(int i=-7;i<=7;i++){
                    float y=3.35f+.018f*i*i;
                    Ball(i*.83f,y,z,.238f,.341f,.238f,(i+j)%2==0?0xff6548:0xffdc87,8,Glow);
                    Tube(new(i*.83f-.42f,y+.274f-.018f*i,z),new(i*.83f+.42f,y+.274f+.018f*i,z),.032f,Cedar,-1,5);
                }
            }
            Pot(0,.087f,0,2.92f,.555f,Plum,2.99f,8);
            Pot(0,.642f,0,3.05f,.159f,Honey,3.15f,8,Wood);
        });
        foreach(var at in new[]{new P(-53,29),new P(77,-19)}){
            for(int i=0;i<10;i++)Tree(at.X+6*Sin(i*.52f-PI*.75f),at.Y-5*Cos(i*.52f-PI*.75f),5.37f,13+i*3);
            for(int i=0;i<3;i++)Lantern(at.X-2+2*i,at.Y);
        }
        Highlands();
    }
}
