using System.Runtime.InteropServices;
namespace NeoniWorld;

[StructLayout(LayoutKind.Sequential)]
readonly record struct Vertex(V Pos,V Normal,V Paint,float Finish);

partial class Scene {
    internal readonly List<Vertex> Triangles=new(8192);
    internal M Model=M.Identity;
    internal int Ink;
    internal const int Wood=1, Stone=2, Linen=3, Steel=4, Glow=5, Flat=6, Daylight=7, Plaster=8, Oak=0xb87542, Honey=0xe0a766, Walnut=0x74422e, Dark=0x283336, Iron=0x485453, White=0xfff3d9, Brass=0xc9974c, Clay=0xca5d39, Moss=0x49705c, Glass=0x2b4146;
    static readonly int[] Colours=[0,0x446459,0xc66a46,0xe3b866,0x4f7089,0xebe0c5];
    static V RGB(int c)=>new((c>>16)/255f,((c>>8)&255)/255f,(c&255)/255f);
    static int Shade(int c,float s){
        V rgb=V.Clamp(RGB(c)*s,V.Zero,V.One)*255;
        return ((int)rgb.X<<16)|((int)rgb.Y<<8)|(int)rgb.Z;
    }
    void Put(V p,V n,int c,int m){
        Triangles.Add(new(V.Transform(p,Model),V.TransformNormal(n,Model),RGB(Ink==0?c:Ink),Ink==0?m:Flat));
    }
    void Quad(V a,V b,V c,V d,int color,V normal,int m=0){
        Put(a,normal,color,m);Put(b,normal,color,m);Put(c,normal,color,m);
        Put(c,normal,color,m);Put(d,normal,color,m);Put(a,normal,color,m);
    }
    static readonly V[] Axes=[V.UnitX,V.UnitY,V.UnitZ];
    void Box(float x,float y,float z,float w,float h,float d,int c,float bevel=0,int mat=0){
        if(w<=0||h<=0||d<=0)return;
        var mid=new V(x,y,z);
        var half=new V(w/2,h/2,d/2);
        float b=Min(bevel,Min(half.X,Min(half.Y,half.Z))*.98f);
        var core=half-new V(b);
        for(int k=0;k<3;k++){
            V n=Axes[k],u=Axes[(k+1)%3],v=Axes[(k+2)%3];
            for(int f=-1;f<=1;f+=2){
                V p=mid+half*n*f,du=core*u,dv=core*v;
                Quad(p-du-dv,p+du-dv,p+du+dv,p-du+dv,c,n*f,mat);
                if(b<=0)continue;
                for(int s=-1;s<=1;s+=2){
                    V a=mid+core*(n*f+u*s);
                    V na=n*f,nb=u*s;
                    for(int j=1;j<=2;j++){
                        V nc=j==1?V.Normalize(na+nb):nb;
                        V pa=a+na*b,pc=a+nc*b;
                        Put(pa-dv,na,c,mat);Put(pa+dv,na,c,mat);Put(pc+dv,nc,c,mat);
                        Put(pc+dv,nc,c,mat);Put(pc-dv,nc,c,mat);Put(pa-dv,na,c,mat);
                        na=nc;
                    }
                    for(int hsign=-1;hsign<=1;hsign+=2){
                        V q=a+dv*hsign;
                        V i=n*f,ij=V.Normalize(i+nb),ik=V.Normalize(i+v*hsign),ijk=V.Normalize(i+nb+v*hsign);
                        Put(q+i*b,i,c,mat);Put(q+ij*b,ij,c,mat);Put(q+ijk*b,ijk,c,mat);
                        Put(q+ijk*b,ijk,c,mat);Put(q+ik*b,ik,c,mat);Put(q+i*b,i,c,mat);
                    }
                }
            }
        }
    }
    void Local(float x,float y,float z,float yaw,Action draw,float pitch=0,float roll=0){
        var old=Model;
        Model=M.CreateFromYawPitchRoll(yaw,pitch,roll)*M.CreateTranslation(x,y,z)*old;
        draw();Model=old;
    }
    void Tube(V a,V b,float r,int c,float top=-1,int sides=12,int mat=0){
        if(top<0)top=r;
        float len=V.Distance(a,b);
        if(len<.00001f)return;
        var w=(b-a)/len;
        V u=V.Normalize(V.Cross(w,Abs(w.Y)>.9f?V.UnitX:V.UnitY)),v=V.Cross(w,u);
        V na=u;
        for(int i=1;i<=sides;i++){
            float t=Tau*i/sides;
            V nb=u*Cos(t)+v*Sin(t);
            V ax=a+r*na,bx=b+top*na,ay=a+r*nb,by=b+top*nb;
            V nx=V.Normalize(na+w*((r-top)/len)),ny=V.Normalize(nb+w*((r-top)/len));
            Put(ax,nx,c,mat);Put(bx,nx,c,mat);Put(by,ny,c,mat);
            Put(by,ny,c,mat);Put(ay,ny,c,mat);Put(ax,nx,c,mat);
            Put(a,-w,c,mat);Put(ax,-w,c,mat);Put(ay,-w,c,mat);
            Put(b,w,c,mat);Put(by,w,c,mat);Put(bx,w,c,mat);
            na=nb;
        }
    }
    void Pot(float x,float y,float z,float radius,float height,int c,float top=-1,int sides=20,int mat=0)=>
        Tube(new(x,y,z),new(x,y+height,z),radius,c,top,sides,mat);
    void Ball(float x,float y,float z,float w,float h,float d,int c,int segments=12,int mat=0){
        V mid=new(x,y,z),size=new(w,h,d);
        void Dot(float a,float b){
            var n=new V(Cos(a)*Cos(b),Sin(b),Sin(a)*Cos(b));
            Put(mid+size*n,V.Normalize(n/size),c,mat);
        }
        int rings=segments/2;
        for(int i=0;i<segments;i++)for(int j=0;j<rings;j++){
            float a=Tau*i/segments,b=PI*(j/(float)rings-.5f),aa=a+Tau/segments,bb=b+PI/rings;
            Dot(a,b);Dot(aa,b);Dot(aa,bb);Dot(aa,bb);Dot(a,bb);Dot(a,b);
        }
    }
    void Loop(V pos,float r,float tube,int c,bool vertical=false,int count=20){
        V Point(float a)=>pos+new V(r*Cos(a),vertical?r*Sin(a):0,vertical?0:r*Sin(a));
        for(int i=0;i<count;i++)Tube(Point(i*Tau/count),Point((i+1)*Tau/count),tube,c,-1,6,Steel);
    }
    static int[] Signs=[-1,1];
    static float Noise(int i)=>Abs(Sin(i*12.934f)*373.13f)%1;
}
