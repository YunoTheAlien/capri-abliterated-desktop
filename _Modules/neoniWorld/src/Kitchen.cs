namespace NeoniWorld;
partial class Scene {
    int cabinet,accent,paint,fabric;
    readonly Plan plan;
    readonly bool grid;
    readonly int walls;
    readonly V eye;
    readonly bool accessPreview;
    public Scene(Kind k){
        plan=new Plan();cabinet=0x40776c;accent=0xcc6c43;paint=0xc8d7c6;fabric=0xe3b272;
        Draw(new(1,k,0,0));
    }
    public Scene(Plan p,V camera,int wallMode,bool showGrid,Item? moving=null,bool valid=true,Edge[]? preview=null,int selected=0,bool hidePendant=false,bool routes=false,List<Vertex>? scratch=null,bool previewUse=false){
        accessPreview=previewUse;
        Triangles=scratch??new(400000);
        Triangles.Clear();
        plan=p;eye=camera;walls=wallMode;grid=showGrid;
        (cabinet,accent,paint,fabric)=p.Style switch {
            1=>(0x394765,0xe29b49,0xacc5c8,0xc17a4c),
            2=>(0xa7513a,0x477b77,0xe5c2a8,0xdbbc91),
            _=>(0x40776c,0xcc6c43,0xc8d7c6,0xe3b272)
        };
        Floor();
        if(routes||moving!=null||preview!=null){
            var after=p.Copy();
            if(moving!=null)after.Put(moving);
            if(preview is {Length:>0}&& !valid)after.Line(preview[0],preview.Length,false);
            foreach(var area in Access.Zones(after)){
                bool blocked=area.Blocked(after);
                if(!blocked&&!routes&&area.Owner!=moving?.Id)continue;
                int col=blocked?0xff4841:0x14867c;
                var c=area.Center;
                foreach(int i in Signs){
                    Box(c.X,.052f,c.Y+i*(area.D-.05f)/2,area.W-.02f,.012f,.026f,col,0,Flat);
                    Box(c.X+i*(area.W-.05f)/2,.052f,c.Y,.026f,.012f,area.D-.02f,col,0,Flat);
                }
            }
        }
        if(routes)foreach(P q in FloorAccess.Reachable(p))
            Box(q.X,.038f,q.Y,.084f,.008f,.084f,0x4cae89,0,Flat);
        foreach(var wall in p.Walls) Wall(wall);
        foreach(int sx in Signs)foreach(int sz in Signs){
            int x=sx<0?0:p.Width,z=sz<0?0:p.Depth;
            var north=new Edge(x==0?0:x-1,z,false);
            var side=new Edge(x,z==0?0:z-1,true);
            if(!p.Walls.Any(e=>e.Same(north))||!p.Walls.Any(e=>e.Same(side)))continue;
            bool up=High(north)||High(side);
            float h=up?3.65f:.085f;
            Box(x+.064f*sx,h/2,z+.064f*sz,.129f,h,.129f,White,0,Wood);
            if(up)Box(x+.064f*sx,h+.007f,z+.064f*sz,.2f,.035f,.2f,Walnut,0,Wood);
        }
        foreach(var v in p.Items){
            if(hidePendant&&v.K==Kind.Pendant)continue;
            if(v.Id==moving?.Id||v.Parent==moving?.Id)continue;
            if(Library.Wall(v.K)&&!WallShown(v))continue;
            if(accessPreview&&v.K is Kind.Chair or Kind.Stool){
                var area=Access.Zones(p).First(zone=>zone.Owner==v.Id);
                var dir=Library.Face(v.R);
                if(P.Dot(area.Center-v.Pos,dir)<0){
                    Draw(v with {X=v.X-.81f*dir.X,Z=v.Z-.81f*dir.Y});
                    continue;
                }
            }
            Draw(v);
            if(selected==v.Id)Outline(v,0xffcb70);
        }
        if(moving is not null){
            if(moving.X< -2)return;
            Draw(moving);
            Outline(moving,valid?0x59efa9:0xff4841);
            foreach(var child in p.Items.Where(v=>v.Parent==moving.Id)){
                var old=p.Items.First(v=>v.Id==moving.Id);
                P q=moving.Pos+Library.Rotate(child.Pos-old.Pos,moving.R-old.R);
                Draw(child with {X=q.X,Z=q.Y,R=(child.R+moving.R-old.R)&3});
            }
        }
        if(preview!=null){
            Ink=valid?0x64cea0:0xe75a50;
            foreach(var e in preview)Wall(e,true);
            Ink=0;
        }
    }
    void Outline(Item v,int color){
        Local(v.X,v.Y+.036f,v.Z,v.R*PI/2,()=>{
            float w=v.S.W+.015f,d=v.S.D+.015f;
            foreach(int i in Signs){
                Box(i*w/2,0,0,.033f,.025f,d,color,0,Flat);
                Box(0,0,i*d/2,w,.025f,.033f,color,0,Flat);
            }
            Box(0,0,d*.5f+.09f,.26f,.038f,.1f,color,0,Flat);
        });
    }
    void Floor(){
        int w=plan.Width,d=plan.Depth;
        Box(w*.5f,-.21f,d*.5f,w+.27f,.34f,d+.27f,0x76513d,.04f,Wood);
        Box(w*.5f,-.045f,d*.5f,w+.22f,.061f,d+.22f,0x805740);
        Box(w*.5f,-.405f,d*.5f,w+.11f,.1f,d+.11f,Dark,.03f);
        int wood=new[]{0xd7a673,0xb68055,0xe1c7a6}[plan.Floor];
        for(int j=0;j<d*3;j++){
            float z=(j+.5f)/3;
            for(float q=-j%3*.98f;q<w;q+=2.94f){
                float a=Max(q,0),b=Min(q+2.94f,w);
                if(b-a>.004f)Box((a+b)*.5f,-.014f,z,b-a-.005f,.028f,.328f,Shade(wood,.948f+.095f*Noise(j*69+(int)(q*7))),0,9);
            }
        }
    }
    bool High(Edge e){
        if(walls==2)return false;
        if(walls==1)return true;
        if(e.Vertical)return e.X==0?eye.X>=-.03f:e.X==plan.Width?eye.X<-.03f:true;
        return e.Z==0?eye.Z>=0:e.Z==plan.Depth?eye.Z<0:true;
    }
    bool WallShown(Item a){
        P back=a.Pos-Library.Face(a.R)*a.S.D/2;
        return High(new((int)Round(back.X),(int)Round(back.Y),(a.R&1)!=0));
    }
    void Wall(Edge e,bool ghost=false){
        bool high=ghost||High(e);
        int r=e.Vertical?(e.X==plan.Width?3:1):(e.Z==plan.Depth?2:0);
        bool outer=e.Vertical?e.X==0||e.X==plan.Width:e.Z==0||e.Z==plan.Depth;
        P at=new P(e.X+(e.Vertical?0:.5f),e.Z+(e.Vertical?.5f:0))-Library.Face(r)*(outer?.064f:0);
        bool kitchen=e.Vertical?e.X==0&&e.Z<4:e.Z==0&&e.X<6;
        int plaster=e.Vertical?paint:0xffe6c6;
        Local(at.X,0,at.Y,r*PI/2,()=>{
            float h=high?3.65f:.085f;
            if(e.Type==WallType.Solid||!high){
                Box(0,h/2,0,1,h,.13f,plaster,0,Plaster);
                if(!high)return;
                if(kitchen){
                    for(int j=0;j<5;j++)for(int i=-1;i<3;i++){
                        float a=Max(-.5f,-.5f+i*.5f+(j%2)*.25f),b=Min(.5f,-.5f+(i+1)*.5f+(j%2)*.25f);
                        if(b>a)Box((a+b)/2,1.235f+.19f*j,.074f,b-a-.013f,.18f,.023f,Shade(0xfaf0d6,.92f+.08f*Noise(i*31+j*19)),.008f,Stone);
                    }
                }
            }else{
                float sill=e.Type==WallType.Window?1.27f:0;
                Box(0,sill/2,0,1,sill,.13f,plaster,0,Plaster);
                Box(0,3.35f,0,1,.6f,.13f,plaster,0,Plaster);
                foreach(int i in Signs)Box(.467f*i,(3.06f+sill)/2,0,.066f,3.06f-sill,.21f,White,.01f,Wood);
                Box(0,3.065f,0,1,.08f,.22f,White,.008f,Wood);
                if(e.Type==WallType.Window){
                    Box(0,1.266f,0,1,.077f,.35f,Oak,.014f,Wood);
                    Box(0,2.14f,-.032f,.94f,1.78f,.025f,0xbbe4ed,0,Daylight);
                    Box(0,1.49f,-.011f,.94f,.42f,.02f,0xa0c197,0,Daylight);
                    for(int j=0;j<6;j++){
                        float rx=-.38f+j*.15f;
                        Ball(rx,1.64f+Noise(e.X*18+j+e.Z*9)*.26f,.012f,.114f,.207f,.01f,j%2==0?0xc1d997:0x9ecaa2,8,Daylight);
                    }
                    Box(0,2.61f,.06f,1,.046f,.06f,White);
                    Box(0,2.16f,.057f,.035f,1.76f,.06f,White);
                    Box(0,3.16f,.126f,1,.078f,.09f,Walnut,0,Wood);
                    for(int j=0;j<4;j++)Box(0,3.025f-j*.07f,.123f,1,.058f,.07f,Honey,0,Wood);
                }else{
                    Local(accessPreview?-.412f:0,0,accessPreview?.448f:0,accessPreview?-PI/2:0,()=>{
                        Box(0,1.5f,-.02f,.91f,3,.066f,0x83533b,.023f,Wood);
                        for(int j=0;j<3;j++)Box(0,.53f+j*.97f,.024f,.72f,.81f,.036f,Oak,.015f,Wood);
                        Ball(.33f,1.24f,.11f,.055f,.055f,.06f,Brass);
                    });
                }
            }
            Box(0,h-.065f,0,1,.13f,.19f,White,0,Wood);
            Box(0,h+.006f,0,1,.035f,.206f,Walnut,0,Wood);
            if(e.Type!=WallType.Door)Box(0,.092f,0,1,.184f,.183f,White,0,Wood);
        });
    }
    void Draw(Item a){
        int body=a.Tint==0?cabinet:Colours[a.Tint];
        Local(a.X,a.Y,a.Z,a.R*PI/2,()=>{
            if(Library.Slab(a.K))Cabinet(a,body);
            else if(a.K<=Kind.Bin||Library.Wall(a.K))Appliance(a,body);
            else if(Library.Prop(a.K))Decor(a.K);
            else Living(a,a.Tint==0?fabric:Colours[a.Tint]);
        });
    }
    void Front(float x,float y,float z,float w,float h,int c,int type=0){
        Box(x,y,z,w,h,.052f,c,.018f,type);
        if(h>.38f){
            foreach(int i in Signs){
                Box(x+i*(w*.5f-.038f),y,z+.031f,.055f,h-.035f,.017f,Shade(c,1.05f),.006f,type);
                Box(x,y+i*(h*.5f-.039f),z+.031f,w-.11f,.057f,.017f,Shade(c,1.05f),.006f,type);
            }
        }
    }
    void Pull(float x,float y,float z,float w=.225f){
        Tube(new(x-w/2,y,z),new(x+w/2,y,z),.014f,Brass,-1,8,Steel);
        foreach(int s in Signs)Box(x+s*w*.37f,y,z-.025f,.018f,.019f,.05f,Brass);
    }
    void Cabinet(Item a,int c){
        float left=plan.Join(a,-Library.Right(a.R))==null?.025f:0;
        float right=plan.Join(a,Library.Right(a.R))==null?.025f:0;
        bool bar=a.K==Kind.Bar;
        if(bar&&a.Tint==0)c=Walnut;
        Box(0,.09f,0,1,.165f,.84f,Shade(c,.48f));
        Box(0,.616f,-.01f,1,.945f,.919f,Shade(c,.8f));
        if(bar){
            for(int j=0;j<10;j++)Box(-.45f+j*.1f,.606f,.464f,.085f,.935f,.04f,Oak,.008f,Wood);
            Box(0,.62f,-.472f,.998f,.9f,.047f,c,0,Wood);
        }else if(a.K==Kind.Dishwasher){
            Box(0,.61f,.465f,.977f,.93f,.064f,0x9ca9a9,.02f,Steel);
            Box(0,1.004f,.507f,.966f,.104f,.034f,Dark);
            Pull(0,.878f,.55f,.69f);
            for(int i=0;i<4;i++)Box(.2f+.054f*i,1.008f,.531f,.023f,.02f,.012f,i==0?0x85e1cc:White,0,Glow);
        }else if(a.K==Kind.Drawers){
            for(int j=0;j<3;j++){Front(0,.304f+.312f*j,.464f,.98f,.296f,c);Pull(0,.36f+.312f*j,.54f);}
        }else if(!plan.Elbow(a)){
            foreach(int i in Signs){
                Front(i*.246f,.613f,.464f,.477f,.908f,c);
                Ball(i*.08f,.927f,.537f,.024f,.024f,.023f,Brass);
            }
        }
        float start=-.5f-left,end=.5f+right,front=bar?.635f:.53f;
        if(plan.Elbow(a)){
            start=-.5f;end=.5f;front=.5f;
            Box(0,.625f,.46f,.98f,.908f,.049f,c);
        }
        const int slab=0xf5ebd6;
        void Top(float x1,float z1,float x2,float z2)=>Box((x1+x2)/2,1.117f,(z1+z2)/2,x2-x1,.086f,z2-z1,slab,0,Stone);
        if(a.K!=Kind.Sink)Top(start,-.5f,end,front);
        else{
            Top(start,-.5f,-.39f,front);Top(.39f,-.5f,end,front);Top(-.39f,-.5f,.39f,-.265f);Top(-.39f,.373f,.39f,front);
            Box(0,1.08f,.054f,.788f,.024f,.665f,0x657879,.01f,Steel);
            foreach(int s in Signs){
                Box(s*.38f,1.138f,.054f,.036f,.07f,.655f,0xbac8bf,.01f,Steel);
                Box(0,1.138f,.054f+.307f*s,.77f,.07f,.037f,0xbac8bf,.01f,Steel);
            }
            Pot(0,1.095f,.07f,.066f,.009f,Dark);Pot(0,1.16f,-.389f,.035f,.34f,Brass);
            V q=new(0,1.5f,-.389f);
            for(int j=1;j<=12;j++){
                float t=PI*j/12;
                V u=new(0,1.5f+.154f*Sin(t),-.235f-.154f*Cos(t));Tube(q,u,.024f,Brass,-1,10,Steel);q=u;
            }
            Pot(0,1.41f,-.081f,.03f,.1f,Brass);
            Pot(-.29f,1.16f,-.39f,.052f,.19f,0x73a9a1);Box(-.29f,1.39f,-.39f,.04f,.084f,.032f,Dark);
        }
    }
    void Appliance(Item a,int c){
        switch(a.K){
        case Kind.Fridge:
            Box(0,1.255f,-.044f,.98f,2.51f,.906f,Dark,.049f,Steel);
            Box(0,.41f,.447f,.974f,.755f,.134f,0xc0caca,.044f,Steel);
            foreach(int i in Signs){
                Box(i*.245f,1.651f,.447f,.481f,1.664f,.134f,0xcbd3cf,.037f,Steel);
                Box(i*.063f,1.54f,.557f,.032f,.87f,.054f,Dark,.015f,Steel);
            }
            Box(0,.682f,.547f,.813f,.047f,.05f,Dark,.016f);
            Box(-.272f,1.57f,.521f,.287f,.399f,.02f,Glass,.02f);
            Box(-.272f,1.689f,.535f,.156f,.026f,.014f,0xa9d7fc,0,Glow);
            Local(.25f,1.925f,.523f,0,()=>{Box(0,0,0,.24f,.28f,.012f,White);Box(0,.023f,.01f,.199f,.173f,.008f,0x699ea1);
                Ball(.06f,.116f,.023f,.024f,.024f,.02f,Clay);},0,.09f);
            break;
        case Kind.Oven:
            Box(0,.575f,0,.995f,1.15f,.967f,0x9facac,.023f,Steel);
            Box(0,.54f,.484f,.894f,.646f,.041f,Dark,.033f);
            Box(0,.532f,.507f,.742f,.423f,.02f,Glass,.02f,Steel);
            for(int j=0;j<3;j++)Box(0,.39f+.118f*j,.519f,.675f,.012f,.01f,0x526561);
            Box(0,.833f,.552f,.832f,.052f,.065f,White,.02f,Steel);
            Box(-.179f,.662f,.584f,.286f,.427f,.051f,White,.023f,Linen);
            foreach(int i in Signs)Box(-.179f,.513f+.022f*i,.611f,.28f,.015f,.005f,cabinet,0,Linen);
            Box(0,1.005f,.484f,.969f,.187f,.043f,Dark);
            foreach(int i in Signs)foreach(int j in Signs){
                Tube(new(i*(.32f+j*.07f),1,.503f),new(i*(.32f+j*.07f),1,.558f),.048f,Iron,-1,12,Steel);
                Pot(.238f*i,1.157f,.23f*j,.188f,.006f,0x667479);
                Pot(.238f*i,1.165f,.23f*j,.174f,.003f,Dark);
            }
            Box(0,1.141f,0,.997f,.032f,.997f,0x222d32,0,Steel);
            Box(0,1,.515f,.22f,.054f,.02f,0x74d3ce,0,Glow);
            Pot(-.21f,1.17f,-.17f,.17f,.194f,Clay,.203f);
            Pot(-.21f,1.366f,-.17f,.209f,.037f,0xdd814e,.181f);
            Pot(-.21f,1.401f,-.17f,.043f,.041f,Dark);
            foreach(int i in Signs)Box(-.21f+i*.205f,1.298f,-.17f,.114f,.04f,.061f,Dark,.018f);
            break;
        case Kind.Hood:
            Box(0,.85f,-.174f,.52f,1.22f,.36f,Iron,.024f,Steel);
            Box(0,.14f,0,.996f,.246f,.736f,Dark,.02f,Steel);
            Box(0,.22f,.37f,.997f,.048f,.025f,Brass);
            Box(0,.012f,.148f,.8f,.027f,.24f,0xffd68d,0,Glow);
            break;
        case Kind.Pantry:
            Box(0,1.357f,-.03f,1,2.715f,.94f,c,.02f);
            foreach(int i in Signs){
                Front(i*.245f,1.04f,.459f,.478f,1.93f,c);
                Front(i*.245f,2.36f,.459f,.478f,.674f,c);
                Box(.074f*i,1.344f,.535f,.027f,.412f,.041f,Brass,.011f);
            }
            break;
        case Kind.Bin:
            Pot(0,.04f,0,.213f,.731f,Iron,.253f,24,Steel);
            Pot(0,.767f,0,.271f,.069f,Dark,.257f);
            Box(0,.074f,.224f,.19f,.048f,.083f,Brass);
            break;
        case Kind.Cupboard:
            Box(0,.47f,-.027f,1,.94f,.475f,c);
            foreach(int i in Signs){Front(.246f*i,.47f,.224f,.479f,.93f,c);Ball(.073f*i,.15f,.298f,.023f,.023f,.023f,Brass);}
            break;
        case Kind.GlassCabinet:
        case Kind.Shelf:
            bool enclosed=a.K==Kind.GlassCabinet;
            if(enclosed){
                Box(0,.46f,-.219f,1,.95f,.055f,Dark);
                foreach(int i in Signs)Box(.47f*i,.46f,0,.061f,.93f,.482f,c,.009f);
            }
            for(int i=0;i<3;i++)Box(0,.03f+i*.437f,0,1,.061f,.46f,enclosed?c:Oak,.008f,Wood);
            for(int i=0;i<3;i++){
                float x=(i-1)*.27f;
                Pot(x,.503f,-.031f,.103f,.242f+.033f*(i%2),new[]{0xf2c583,White,0x9cbeb4}[i]);
                Pot(x,.74f+.033f*(i%2),-.031f,.11f,.039f,Walnut);
                if(i==0){for(int j=0;j<6;j++)Pot(x,.06f+j*.03f,0,.118f,.026f,White,.128f);}
                else Cup(x,.061f,0,i==1?White:accent);
            }
            if(enclosed)foreach(int i in Signs)Box(i*.405f,.46f,.242f,.049f,.921f,.032f,c);
            break;
        case Kind.Print:
            Box(0,.78f,-.01f,1.22f,1.56f,.071f,Walnut,.015f,Wood);
            Box(0,.78f,.029f,1.14f,1.47f,.012f,White);
            Box(0,.78f,.038f,.942f,1.239f,.009f,0xeccbb2);
            Ball(-.12f,1.034f,.046f,.261f,.26f,.006f,Clay,24);
            for(int j=0;j<3;j++)Ball(.17f*j-.19f,.47f+j*.061f,.054f+j*.013f,.272f,.277f,.011f,new[]{0xebb559,0x729b88,0x32594e}[j],20);
            break;
        case Kind.Clock:
            Tube(new(0,.34f,-.04f),new(0,.34f,.025f),.338f,Walnut,-1,36);
            Tube(new(0,.34f,.03f),new(0,.34f,.048f),.306f,White,-1,36);
            for(int j=0;j<12;j++)Ball(.256f*Sin(j*PI/6),.34f+.256f*Cos(j*PI/6),.052f,.012f,.012f,.01f,Dark,6);
            Tube(new(0,.34f,.062f),new(.12f,.47f,.062f),.011f,Dark);
            Tube(new(0,.34f,.062f),new(-.19f,.4f,.062f),.009f,Dark);
            break;
        case Kind.Sconce:
            Box(0,.28f,-.12f,.21f,.54f,.06f,Brass);
            Ball(0,.282f,.019f,.145f,.174f,.141f,0xffdb99,16,Glow);
            break;
        }
    }
}
