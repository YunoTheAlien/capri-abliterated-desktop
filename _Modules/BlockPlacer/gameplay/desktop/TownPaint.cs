using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using static System.Math;

namespace BlockPlacer.Workshop;

// A common pixel sheet for the open ground, banks and tree crowns. Each patch
// has its own inset UVs so the mip levels cannot pick up a neighbouring colour.
internal sealed partial class TownLandscape
{
    enum Surface { Grass, Shade, Trail, Deep, Shallow, Rock, Moss, Cedar, Pine, Maple, Gold, Rust }
    const int Size=68,Across=16,Sheet=Across*Size;
    readonly List<MeshGeometry3D> painted=[];
    readonly Random flowers=new(337);
    void Undergrowth(int x,int z,bool shade){
        double patch=Sin(x*.81+z*.48)+Cos(z*1.37-x*.58);
        if(patch<.28 || flowers.Next(3)==0)return;
        for(int j=0;j<(shade?3:2);j++){
            double a=x+flowers.NextDouble(),b=z+flowers.NextDouble();
            Tuft(a,0,b,flowers.Next(11,shade?46:27)*.01,!shade && patch>1.3);
        }
    }
    void Marsh(double x,double z){
        // Lily rafts collect at the quiet edge of the western pond.
        if(x< -46 && z< -10 && Sin(x*.58+z*.73)>.46){
            for(int i=0;i<3;i++){
                double a=x+.31*Sin(i*2.3+z),b=z+.27*Cos(i*2.3+x);
                double r=.085+.014*i,y=-.444+.001*i;
                for(int k=0;k<7;k++){
                    Point3D Leaf(int j)=>new(a+r*Cos(j*PI/4),y,b+r*Sin(j*PI/4));
                    var root=new Point3D(a,y,b);
                    Panel(k%2==0?0x54753fu:0x688147u,root,Leaf(k+1),Leaf(k),root);
                }
                if(i==1 && Cos(x*7)>.56)Patch(a-.04,y+.014,b-.04,.084,.084,0xe3bfab);
            }
        }
        if(flowers.Next(4)==0){
            for(int i=0;i<4;i++){
                double a=x+flowers.NextDouble()*.31,b=z+flowers.NextDouble()*.29;
                Tuft(a,-.46,b,flowers.Next(62,121)*.01,false);
                if(i==0)Panel(0x8f6239,new(a,-.01,b),new(a+.062,-.01,b),new(a+.062,.36,b),new(a,.36,b));
            }
        }
        for(int j=0;j<3;j++)Patch(x-.21+j*.13,-.451,z+flowers.NextDouble()*.32-.12,.127,.024,0x7c9e88);
    }
    void Tuft(double x,double y,double z,double h,bool bloom){
        for(int j=0;j<5;j++){
            double u=Cos(2.51*j+x),v=Sin(2.51*j+x);
            var b=new Point3D(x+.06*u,y-.008,z+.06*v);
            var tip=b+new Vector3D(h*.38*u,h*(1-j*.09),h*.38*v);
            var side=new Vector3D(-v*.048,0,u*.048);
            uint col=j%3==0?0x81933du:j%3==1?0x64793cu:0x53642du;
            Panel(col,b-side,b+side,tip+side*.29,tip-side*.29);
            if(j==0 && bloom)Patch(tip.X-.04,tip.Y,tip.Z-.04,.084,.084,x%2>1?0xc39b46u:0xe4cfaa);
        }
    }
    static ImageBrush Colours(){
        int[] pixels=new int[Sheet*Sheet];
        uint[] bases=[0x55663c,0x39472d,0x987553,0x205157,0x406d63,0x807569,
            0x62703e,0x1e483e,0x34543a,0x586f39,0x987832,0x9c4427];
        var pen=new Random(871);
        for(int m=0;m<bases.Length;m++)for(int n=0;n<Across;n++){
            var surface=(Surface)m;
            bool leaves=surface>=Surface.Cedar;
            bool wet=surface is Surface.Deep or Surface.Shallow;
            int offset=m*Size*Sheet+n*Size,shade=leaves?(n/4)*10-14:n%4*3-5;
            if(wet)shade=0;
            void Dab(int x,int y,int w,int h,int delta,uint tone=0){
                if(tone==0)tone=bases[m];
                int C(int shift)=>Clamp((int)(tone>>shift&255)+shade+delta,0,255);
                int ink=unchecked((int)0xff000000)|(C(16)<<16)|(C(8)<<8)|C(0);
                for(int j=Max(0,y);j<Min(Size,y+h);j++)
                    for(int i=Max(0,x);i<Min(Size,x+w);i++)pixels[offset+i+j*Sheet]=ink;
            }
            Dab(0,0,Size,Size,0);
            for(int j=0;j<95;j++)Dab(pen.Next(-8,68),pen.Next(-6,68),pen.Next(4,18),wet?2:pen.Next(3,10),pen.Next(-7,8));
            if(wet){
                for(int j=0;j<22;j++){
                    int x=pen.Next(-6,65),y=pen.Next(67),r=pen.Next(5,29);
                    Dab(x,y,r,1,pen.Next(-11,15));
                    if(j%5==0)Dab(x+r/2,y-1,r/2,1,pen.Next(17,38));
                }
                if(surface==Surface.Shallow)for(int j=0;j<12;j++){
                    int x=pen.Next(64),y=pen.Next(61);
                    Dab(x,y,6,4,-15);Dab(x+1,y,4,2,9);
                }
            }else if(surface==Surface.Rock){
                for(int j=0;j<28;j++){
                    int y=pen.Next(68),x=pen.Next(-9,62);
                    for(int k=0;k<pen.Next(2,7);k++){
                        Dab(x,y,6,1,-20);Dab(x,y+1,5,1,11);
                        x+=5;y+=pen.Next(-1,2);
                    }
                }
                for(int j=0;j<2;j++){
                    int x=pen.Next(10,60),y=pen.Next(38);
                    for(int k=0;k<12;k++){Dab(x,y,2,3,-25);y+=2;x+=pen.Next(-1,2);}
                }
            }else if(surface==Surface.Trail){
                for(int j=0;j<92;j++){
                    int x=pen.Next(68),y=pen.Next(68),w=pen.Next(1,6);
                    Dab(x,y,w,2,-16);Dab(x+1,y-1,w-1,2,pen.Next(3,23));
                }
            }else{
                for(int j=0;j<(leaves?151:83);j++){
                    int x=pen.Next(68),y=pen.Next(68),w=pen.Next(2,7);
                    int c=pen.Next(-14,14);
                    if(leaves){
                        Dab(x-1,y,w+2,4,c-14);Dab(x,y-2,w,4,c+6);
                        Dab(x+1,y-3,w-1,2,c+pen.Next(10,31));
                    }else{
                        Dab(x,y,w,2,c-12);Dab(x+1,y-2,2,3,c+11);
                        Dab(x+3,y-1,1,2,c+21);
                        if(j%19==1)Dab(x-2,y,3,2,c,0x84703d);
                    }
                }
            }
            for(int j=0;j<195;j++)Dab(pen.Next(68),pen.Next(68),1,1,pen.Next(-11,12));
        }
        var image=BitmapSource.Create(Sheet,Sheet,96,96,PixelFormats.Bgra32,null,pixels,Sheet*4);
        var brush=new ImageBrush(image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
            ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,Sheet,Sheet)};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.NearestNeighbor);
        brush.Freeze();return brush;
    }
    MeshGeometry3D PaintPage(){
        if(painted.Count==0 || painted[^1].Positions.Count>=16000)painted.Add(new());
        return painted[^1];
    }
    void PaintQuad(Surface s,int n,Point3D a,Point3D b,Point3D c,Point3D d){
        var mesh=PaintPage();
        int k=mesh.Positions.Count;
        double x=(n&15)*Size+2,y=(int)s*Size+2;
        void V(Point3D p,double u,double v){
            mesh.Positions.Add(p);mesh.TextureCoordinates.Add(new((x+u)/Sheet,(y+v)/Sheet));
        }
        V(a,0,0);V(b,0,64);V(c,64,64);V(d,64,0);
        foreach(int i in new[]{0,1,2,0,2,3})mesh.TriangleIndices.Add(k+i);
    }
    void Ground(double x,double y,double z,double size,Surface s){
        int n=(int)(x*1793+z*2311+7*Sin(x*z));
        PaintQuad(s,n,new(x,y,z),new(x,y,z+size),new(x+size,y,z+size),new(x+size,y,z));
    }
    void Stones(Point3D a,Point3D b,Point3D c,Surface s){
        var mesh=PaintPage();
        int k=mesh.Positions.Count;
        double x=((int)(a.X*31+c.Z*19)&15)*Size+2,y=(int)s*Size+2;
        mesh.Positions.Add(a);mesh.Positions.Add(b);mesh.Positions.Add(c);
        mesh.TextureCoordinates.Add(new(x/Sheet,y/Sheet));mesh.TextureCoordinates.Add(new((x+64)/Sheet,y/Sheet));
        mesh.TextureCoordinates.Add(new((x+32)/Sheet,(y+64)/Sheet));
        mesh.TriangleIndices.Add(k);mesh.TriangleIndices.Add(k+1);mesh.TriangleIndices.Add(k+2);
    }
    // Retain each tree's painted profile, rounded corners and staggered
    // limbs. A shared sheet avoids a separate texture for every tiny bough.
    bool Crown(KyotoKitchen.Part p){
        if(p.Group is not ("woodland" or "cedars") || p.W<310 || p.D<310 || p.H>1120 || p.Y<170)return false;
        int red=(int)(p.Paint>>16&255),green=(int)(p.Paint>>8&255),blue=(int)(p.Paint&255);
        Surface s=red>green+45?Surface.Rust:red>green?Surface.Gold:red>blue+19?Surface.Maple:
            green>blue+16?Surface.Pine:Surface.Cedar;
        int v=Clamp((green-(s switch{Surface.Rust=>60,Surface.Gold=>113,Surface.Maple=>99,_=>63}))/9+1,0,3)*4+((p.X+p.Z)&3);
        double x=p.X*.001,z=p.Z*.001,w=p.W*.001,d=p.D*.001,y=p.Y*.001,h=p.H*.001,r=Min(w,d)*.19;
        Point3D A(double u,double t)=>new(x+u,y+h,z+t);
        Point3D[] top=[A(0,r),A(0,d-r),A(r,d),A(w-r,d),A(w,d-r),A(w,r),A(w-r,0),A(r,0)];
        PaintQuad(s,v,top[0],top[1],top[4],top[5]);
        PaintQuad(s,v,top[1],top[2],top[3],top[4]);
        PaintQuad(s,v,top[5],top[6],top[7],top[0]);
        for(int i=0;i<8;i++){
            var a=top[i];var b=top[(i+1)%8];var down=new Vector3D(0,h,0);
            PaintQuad(s,Max(0,v-4),a,a-down,b-down,b);
        }
        return true;
    }
}
