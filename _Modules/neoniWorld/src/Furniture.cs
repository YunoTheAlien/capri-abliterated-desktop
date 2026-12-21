namespace NeoniWorld;
partial class Scene {
    void Living(Item a,int c){
        float w=a.S.W,d=a.S.D,h=a.S.H;
        void Legs(float x,float z,float y,float r,float splay=0,int col=Walnut){
            foreach(int i in Signs)foreach(int j in Signs)Tube(new(i*(x+splay),.014f,j*(z+splay)),new(i*x,y,j*z),r*.69f,col,r,10,Wood);
        }
        switch(a.K){
        case Kind.Table:
            Legs(1,.416f,.89f,.066f,.085f);
            Box(0,.808f,0,2.1f,.14f,.94f,Walnut,.025f,Wood);
            Box(0,.907f,0,w,.106f,d,Oak,.051f,Wood);
            for(int i=-2;i<=2;i++)Box(i*.465f,.962f,0,.006f,.002f,1.14f,Walnut);
            Box(0,.964f,0,.414f,.008f,d+.025f,cabinet,0,Linen);
            foreach(int i in Signs){
                Box(0,.875f,i*(d/2+.011f),.414f,.191f,.016f,cabinet,0,Linen);
                for(int j=0;j<13;j++)Box(-.18f+.03f*j,.758f,i*(d/2+.011f),.013f,.05f,.015f,White);
                Box(i*.158f,.969f,0,.017f,.003f,d,White);
            }
            break;
        case Kind.Bistro:
        case Kind.EndTable:
            Pot(0,.017f,0,w*.31f,.079f,Walnut,.09f,24,Wood);
            Pot(0,.085f,0,.081f,h-.11f,Walnut,.061f);
            Pot(0,h-.09f,0,w*.47f,.09f,Honey,w*.499f,36,Wood);
            break;
        case Kind.CoffeeTable:
            Legs(.72f,.271f,.49f,.048f,.047f);
            Box(0,.175f,0,1.58f,.054f,.666f,Walnut,.02f,Wood);
            Box(0,.479f,0,w,.102f,d,Oak,.051f,Wood);
            break;
        case Kind.Bench:
            Legs(.73f,.167f,.52f,.055f,.042f);
            Box(0,.53f,0,w,.122f,d,Oak,.05f,Wood);
            break;
        case Kind.Stool:
        case Kind.Chair:
            bool bar=a.K==Kind.Stool;
            float seat=bar?.8f:.545f;
            Legs(.19f,.184f,seat,.042f,.066f,bar?Dark:Walnut);
            if(bar){
                Pot(0,seat-.026f,0,.29f,.078f,Walnut,.298f,24,Wood);
                Pot(0,seat+.047f,0,.287f,.052f,c,.262f,24,Linen);
                Box(0,.306f,.221f,.469f,.033f,.036f,Brass);
                foreach(int i in Signs)Box(i*.21f,.865f,-.155f,.03f,.293f,.035f,Dark);
                Box(0,1.005f,-.19f,.55f,.101f,.081f,Oak,.04f,Wood);
            }else{
                Box(0,seat-.053f,0,.652f,.092f,.64f,Walnut,.037f,Wood);
                Box(0,seat+.015f,.018f,.615f,.094f,.58f,a.Tint==0?cabinet:c,.045f,Linen);
                foreach(int i in Signs)Tube(new(i*.255f,.48f,-.25f),new(i*.274f,1.096f,-.3f),.036f,Walnut);
                for(int i=-2;i<=2;i++)Tube(new(.085f*i,.58f,-.25f),new(.095f*i,1.04f,-.321f),.014f,Oak);
                Box(0,1.046f,-.295f,.68f,.162f,.088f,Oak,.042f,Wood);
            }
            break;
        case Kind.Sofa:
        case Kind.Loveseat:
        case Kind.Armchair:
            int n=a.K==Kind.Sofa?3:a.K==Kind.Armchair?1:2;
            if(n==1&&a.Tint==0)c=cabinet;
            Legs(w*.5f-.16f,d*.5f-.16f,.24f,.064f,.028f);
            Box(0,.262f,0,w-.025f,.3f,d-.04f,Shade(c,.86f),.119f,Linen);
            Box(0,.672f,-d/2+.153f,w-.048f,.768f,.316f,c,.138f,Linen);
            foreach(int i in Signs)Box(i*(w/2-.133f),.531f,.027f,.268f,.584f,d-.089f,c,.121f,Linen);
            float width=(w-.49f)/n;
            for(int j=0;j<n;j++){
                float x=(j-(n-1)*.5f)*width;
                Box(x,.465f,.14f,width-.012f,.254f,d-.29f,Shade(c,1.065f),.12f,Linen);
                Local(x,.832f,-d*.5f+.344f,0,()=>Box(0,0,0,width-.015f,.652f,.276f,Shade(c,1.04f),.132f,Linen),-.17f);
            }
            if(n>1){
                foreach(int i in Signs){
                    Local(i*(w*.5f-.524f),.806f,-.055f,i*-.18f,()=>{
                        Box(0,0,0,.55f,.551f,.26f,i==1?accent:White,.123f,Linen);
                        Ball(0,0,.13f,.043f,.043f,.014f,i==1?White:accent,8);
                    },-.23f,i*-.21f);
                }
                if(n==3){
                    Box(.44f,.614f,.367f,.491f,.061f,.664f,cabinet,.022f,Linen);
                    Box(.44f,.44f,.697f,.491f,.361f,.05f,cabinet,.019f,Linen);
                    for(int j=0;j<12;j++)Box(.224f+.039f*j,.235f,.696f,.013f,.076f,.017f,White);
                }
            }
            break;
        case Kind.Rug:
            Box(0,.009f,0,w,.018f,d,0xf6e3c2,0,Linen);
            for(int j=0;j<3;j++)foreach(int i in Signs){
                float k=.09f+j*.05f;
                Box(0,.019f,i*(d*.5f-k),w-k*2,.002f,.025f,j==1?accent:cabinet);
                Box(i*(w*.5f-k),.019f,0,.025f,.002f,d-k*2,j==1?accent:cabinet);
            }
            for(int j=-3;j<=3;j++)for(int i=-2;i<=2;i++){
                Local(j*.624f,.022f,i*.597f,PI*.25f,()=>{
                    Box(0,0,0,.315f,.003f,.315f,(j+i)%2==0?0xd4a17d:0x9eb2a2,0,Linen);
                    Box(0,.003f,0,.204f,.003f,.204f,0xffebcc);
                    Box(0,.006f,0,.069f,.003f,.069f,cabinet);
                });
            }
            break;
        case Kind.Television:
            Legs(1.34f,.204f,.162f,.046f);
            Box(0,.407f,0,w,.563f,d,Walnut,.034f,Wood);
            foreach(int i in Signs){
                Front(i*1.066f,.401f,.3f,.952f,.457f,Oak,Wood);
                Pull(1.064f*i,.47f,.377f);
                Tube(new(.82f*i,.688f,.178f),new(.742f*i,.902f,-.038f),.027f,Dark);
            }
            Box(0,.408f,.303f,1.08f,.457f,.017f,Dark);
            Box(0,.384f,.322f,1.08f,.029f,.034f,Oak);
            Box(0,.286f,.324f,.88f,.12f,.039f,Iron);
            Box(0,1.455f,-.072f,2.408f,1.367f,.101f,0x151f26,.033f,Steel);
            Box(0,1.455f,-.014f,2.297f,1.265f,.028f,0x243b4c,.012f,Steel);
            Box(.968f,.798f,-.006f,.033f,.014f,.011f,0x76ded8,0,Glow);
            foreach(int i in Signs){
                Box(i*1.411f,.905f,0,.216f,.437f,.26f,Dark,.03f);
                Tube(new(i*1.411f,.87f,.13f),new(i*1.411f,.87f,.14f),.077f,Iron);
                Tube(new(i*1.411f,1.039f,.13f),new(i*1.411f,1.039f,.14f),.035f,Brass);
            }
            break;
        case Kind.Bookshelf:
            Box(0,1.362f,-.215f,w,2.7f,.043f,Walnut);
            foreach(int i in Signs)Box(i*.709f,1.356f,0,.081f,2.71f,d,Oak,.013f,Wood);
            for(int j=0;j<=5;j++){
                float y=.095f+j*.516f;
                Box(0,y,0,w,.073f,d,Oak,.012f,Wood);
                if(j==5)break;
                for(int i=0;i<11;i++){
                    if((j==3&&i>=7)||(j==1&&i<5))continue;
                    float m=.262f+Noise(7*i+j*4)*.154f;
                    int col=new[]{Clay,White,cabinet,Honey,0x55819b,0xdbc7a7}[(i+2*j)%6];
                    float x=(i-5)*.117f;
                    Box(x,y+.036f+m/2,0,.103f,m,.371f,col,.005f);
                    Box(x,y+.089f,.187f,.101f,.017f,.008f,Brass);
                }
                if(j==1)Pot(-.387f,y+.038f,0,.11f,.316f,White,.154f);
                if(j==3)Ball(.41f,y+.183f,0,.139f,.139f,.139f,accent);
            }
            break;
        case Kind.Sideboard:
            Legs(.86f,.24f,.213f,.04f);
            Box(0,.6f,0,w,.887f,d,Oak,.03f,Wood);
            for(int j=-1;j<2;j++){Front(.65f*j,.588f,.349f,.635f,.782f,Walnut,Wood);Pull(.65f*j,.792f,.435f);}
            break;
        case Kind.Plant:Leaves(1);break;
        case Kind.Pendant:
            Pot(0,.331f,0,.012f,.738f,Dark);
            Pot(0,.061f,0,.35f,.312f,cabinet,.079f,32);
            Pot(0,.059f,0,.353f,.027f,Brass,.346f,32);
            Pot(0,.048f,0,.31f,.02f,0xffdfa3,-1,24,Glow);
            Ball(0,.054f,0,.082f,.069f,.082f,0xffdea6,12,Glow);
            Pot(0,.36f,0,.056f,.071f,Brass);
            break;
        case Kind.FloorLamp: Light(1);break;
        }
    }
    void Light(float size){
        Pot(0,0,0,.287f*size,.064f,Dark,.235f*size);
        Pot(0,.06f,0,.026f,1.94f*size,Brass);
        Pot(0,1.59f*size,0,.362f*size,.57f*size,0xffdb9c,.291f*size,32,Glow);
        Pot(0,1.577f*size,0,.363f*size,.027f*size,Oak);
        Pot(0,2.15f*size,0,.296f*size,.024f*size,Oak);
    }
    void Leaves(float scale){
        M old=Model;Model=M.CreateScale(scale)*Model;
        Pot(0,0,0,.265f,.563f,Clay,.367f,26);
        Pot(0,.49f,0,.38f,.085f,0xe49568,.39f,26);
        Pot(0,.572f,0,.345f,.018f,Walnut);
        for(int i=0;i<19;i++){
            float a=i*2.399f,l=.35f+.24f*Noise(i+12),y=.73f+1.062f*Noise(i+1);
            V q=new(.52f*l*Cos(a),y,.52f*l*Sin(a));
            Tube(new(0,.56f,0),q,.014f,Moss,.008f,6);
            Local(q.X,q.Y,q.Z,-a,()=>{
                float tilt=.26f+Noise(i)*.93f;
                int col=new[]{0x467c4b,0x7eaa54,0x2d6851,0x9cb962}[i%4];
                Local(.135f,.132f,0,0,()=>Ball(0,0,0,l*.64f,.038f,l*.249f,col,10),0,tilt);
            });
        }
        Model=old;
    }
    void Cup(float x,float y,float z,int color){
        Pot(x,y,z,.075f,.164f,color,.089f);
        Pot(x,y+.162f,z,.078f,.006f,Walnut);
        Loop(new(x+.084f,y+.089f,z),.049f,.012f,color,true,12);
    }
    void Decor(Kind k){
        switch(k){
        case Kind.Herbs:Leaves(.24f);break;
        case Kind.Books:
            for(int j=0;j<3;j++)Local(0,.026f+j*.059f,0,j*.22f,()=>{
                Box(0,0,0,.427f,.055f,.29f,j==1?Clay:cabinet,.008f);Box(0,0,.006f,.409f,.038f,.29f,White);
            });break;
        case Kind.Lamp:Light(.316f);break;
        case Kind.Plates:
            Pot(0,.006f,0,.144f,.031f,0xeee4cc,.19f,28);Pot(0,.034f,0,.161f,.009f,White);
            Loop(new(0,.042f,0),.157f,.006f,cabinet);
            Box(0,.003f,0,.508f,.006f,.399f,0xd39861,.003f,Linen);
            foreach(int i in Signs)Box(i*.221f,.024f,0,.019f,.021f,.317f,0xb7b8ac,.009f,Steel);
            Box(.221f,.024f,-.084f,.037f,.021f,.164f,Iron,.008f,Steel);
            Box(-.221f,.024f,-.085f,.044f,.021f,.048f,Iron,.008f,Steel);
            for(int j=-1;j<=1;j++)Box(-.221f+.018f*j,.024f,-.127f,.007f,.02f,.06f,Iron,0,Steel);
            Box(0,.053f,0,.104f,.019f,.207f,White,.008f,Linen);
            Box(0,.065f,0,.111f,.012f,.04f,Brass,.005f,Steel);
            break;
        case Kind.Radio:
            Box(0,.163f,0,.54f,.326f,.27f,Oak,.042f,Wood);
            Tube(new(-.109f,.153f,.131f),new(-.109f,.153f,.158f),.116f,Dark,-1,20);
            Box(.127f,.18f,.144f,.174f,.123f,.019f,0xffd393);
            break;
        case Kind.Vase:
            Ball(0,.12f,0,.128f,.143f,.125f,0xe8c283,16);
            Pot(0,.16f,0,.093f,.116f,White,.064f);
            for(int i=0;i<9;i++){
                float a=i*2.39f; V pt=new(.131f*Cos(a),.455f+.135f*Noise(i),.13f*Sin(a));
                Tube(new(0,.245f,0),pt,.006f,Moss,-1,6);
                for(int j=0;j<5;j++)Ball(pt.X+.045f*Cos(j*1.257f),pt.Y,pt.Z+.045f*Sin(j*1.257f),.046f,.043f,.044f,i%2==0?0xffb5a5:White,8);
                Ball(pt.X,pt.Y+.026f,pt.Z,.03f,.03f,.03f,Honey,8);
            }
            break;
        case Kind.Fruit:
            Pot(0,.006f,0,.138f,.152f,0x558a81,.26f,26);
            for(int i=0;i<7;i++){
                float x=.152f*Cos(i*PI/3),z=.152f*Sin(i*PI/3),y=.177f;
                if(i==6){x=z=0;y=.209f;}
                Ball(x,y,z,.082f,.081f,.082f,new[]{0xe56632,0xc8482c,0xe4c348,0x98b447}[i%4]);
                Tube(new(x,y+.06f,z),new(x+.017f,y+.096f,z),.006f,Moss);
            }
            break;
        case Kind.CuttingBoard:
            Box(0,.023f,0,.66f,.046f,.423f,Honey,.022f,Wood);
            Local(0,.062f,0,.35f,()=>{Box(.106f,0,0,.243f,.022f,.075f,0xb9c9c4,.009f,Steel);Box(-.121f,0,0,.21f,.033f,.046f,Walnut,.011f);});
            break;
        case Kind.Microwave:
            Box(0,.24f,0,.8f,.48f,.6f,Dark,.03f,Steel);
            Box(-.061f,.24f,.298f,.61f,.38f,.021f,Iron,.01f);
            Box(-.068f,.239f,.31f,.527f,.294f,.014f,Glass,.005f,Steel);
            Box(.312f,.33f,.304f,.099f,.061f,.014f,0x83dbc7,0,Glow);
            for(int j=0;j<4;j++)Box(.312f,.126f+j*.043f,.304f,.094f,.019f,.014f,White);
            break;
        case Kind.Espresso:
            Box(0,.265f,-.076f,.467f,.515f,.347f,Dark,.039f);
            Box(0,.452f,.093f,.495f,.174f,.304f,cabinet,.05f);
            Box(0,.04f,.035f,.461f,.078f,.459f,Iron,.027f);
            Pot(0,.31f,.141f,.062f,.068f,Brass);
            foreach(int i in Signs)Ball(i*.123f,.462f,.247f,.029f,.029f,.014f,White,8);
            Cup(0,.081f,.157f,White);
            break;
        case Kind.Kettle:
            Pot(0,.017f,0,.18f,.281f,accent,.122f,26);
            Pot(0,.301f,0,.129f,.022f,Dark);Loop(new(.152f,.171f,0),.105f,.023f,Dark,true);
            Tube(new(-.095f,.133f,0),new(-.222f,.28f,0),.066f,Iron,.039f);
            break;
        case Kind.Toaster:
            Box(0,.153f,0,.464f,.294f,.328f,0xb6cbbe,.078f,Steel);
            foreach(int i in Signs)Box(0,.299f,i*.052f,.33f,.014f,.037f,Dark,.006f);
            break;
        }
    }
}
