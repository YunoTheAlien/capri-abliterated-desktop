namespace NeoniWorld;
sealed class Camera {
    public V At;
    public float Angle,Elevation,Span;
    public M Transform,Inverse;
    public V Direction=>new(Sin(Angle)*Cos(Elevation),Sin(Elevation),Cos(Angle)*Cos(Elevation));
    public int Width,Height;
    public bool Town;
    public static M Look(V origin,V focus,float w,float h,float depth=60)=>M.CreateLookAt(origin,focus,V.UnitY)*
        M.CreateOrthographic(w,h,.01f,depth+.01f)*M.CreateScale(1,1,2)*M.CreateTranslation(0,0,-1);
    public void Set(int width,int height){
        Width=Math.Max(1,width);Height=Math.Max(1,height);
        Transform=Look(At+Direction*(Town?290:27),At,Span*Width/Height,Span,Town?580:60);
        M.Invert(Transform,out Inverse);
    }
    public void Preset(Plan p,int index,float ratio){
        Town=false;
        Angle=.42f;Elevation=.626f;At=new(p.Width*.5f,1.1f,p.Depth*.5f);
        Span=Max(p.Width*.28f+p.Depth*.53f+4.25f,(p.Width+.44f*p.Depth+1.3f)/ratio);
        if(p.Width<10){Angle=.21f;Span=Max(p.Depth==3?6.7f:8.6f,(p.Width+2.25f)/ratio);}
        if(index==1){At=p.Width<10?new(1.86f,1.32f,.92f):new(3.57f,1.25f,1.71f);Angle=.36f;Elevation=.43f;Span=Max(5.85f,(p.Width<10?5.8f:9.55f)/ratio);}
        if(index==2){At=p.Width<10?new(5.09f,1,.97f):new(4.12f,.88f,8.07f);Angle=.65f;Elevation=.51f;Span=Max(4.7f,6.45f/ratio);}
        if(index==3){At=p.Width<10?new(6.45f,1,1.43f):new(11.53f,1.05f,2.88f);Angle=-.52f;Elevation=.51f;Span=Max(6.8f,9f/ratio);}
        if(p.Width==7&&index==2){At=new(4.5f,1,3.8f);Angle=-.45f;Span=Max(5.3f,7/ratio);}
        if(p.Width==7&&index==3){At=new(3.5f,1.3f,3.1f);Angle=-.38f;Span=Max(8.7f,10/ratio);}
        if(index==4){At=new(p.Width*.5f,0,p.Depth*.5f);Angle=0;Elevation=PI*.5f-.0001f;Span=Max(p.Depth+1,(p.Width+1)/ratio);}
    }
    public V World(Point p,float depth)=>V.Transform(new V(2f*p.X/Width-1,1-2f*p.Y/Height,depth),Inverse);
    public P Plane(Point p,float y){
        var start=World(p,-1);V q=start+Direction*((y-start.Y)/Direction.Y);
        return new(q.X,q.Z);
    }
    public Point Screen(V p){
        V q=V.Transform(p,Transform);
        return new((int)Round((q.X+1)*Width*.5f),(int)Round((1-q.Y)*Height*.5f));
    }
}
