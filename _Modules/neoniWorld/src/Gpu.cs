using System.Runtime.InteropServices;
using System.Text;
using System.Reflection;
using System.Drawing.Imaging;
namespace NeoniWorld;

sealed unsafe class Gpu : IDisposable {
    const string GL="opengl32.dll";
    [DllImport("user32.dll")]static extern nint GetDC(nint h);
    [DllImport("user32.dll")]static extern int ReleaseDC(nint h,nint dc);
    [DllImport("gdi32.dll")]static extern int ChoosePixelFormat(nint dc,byte* desc);
    [DllImport("gdi32.dll")]static extern bool SetPixelFormat(nint dc,int fmt,byte* desc);
    [DllImport("gdi32.dll")]static extern bool SwapBuffers(nint dc);
    [DllImport(GL)]static extern nint wglCreateContext(nint dc);
    [DllImport(GL)]static extern bool wglMakeCurrent(nint dc,nint rc);
    [DllImport(GL)]static extern bool wglDeleteContext(nint rc);
    [DllImport(GL)]static extern nint wglGetProcAddress(string name);
    [DllImport(GL)]static extern void glEnable(uint n);
    [DllImport(GL)]static extern void glDisable(uint n);
    [DllImport(GL)]static extern void glClear(uint mask);
    [DllImport(GL)]static extern void glClearColor(float r,float g,float b,float a);
    [DllImport(GL)]static extern void glViewport(int x,int y,int w,int h);
    [DllImport(GL)]static extern void glDrawBuffer(uint target);
    [DllImport(GL)]static extern void glReadBuffer(uint target);
    [DllImport(GL)]static extern void glBindTexture(uint target,uint tex);
    [DllImport(GL)]static extern void glGenTextures(int n,out uint tex);
    [DllImport(GL)]static extern void glTexParameteri(uint t,uint name,int value);
    [DllImport(GL)]static extern void glTexImage2D(uint target,int level,int format,int w,int h,int border,uint color,uint type,void* data);
    [DllImport(GL)]static extern void glVertexPointer(int count,uint type,int stride,nint ptr);
    [DllImport(GL)]static extern void glColorPointer(int count,uint type,int stride,nint ptr);
    [DllImport(GL)]static extern void glNormalPointer(uint type,int stride,nint ptr);
    [DllImport(GL)]static extern void glEnableClientState(uint array);
    [DllImport(GL)]static extern void glDrawArrays(uint mode,int first,int count);
    [DllImport(GL)]static extern void glReadPixels(int x,int y,int w,int h,uint fmt,uint type,void* data);
    [DllImport(GL)]static extern nint glGetString(uint name);
    [DllImport(GL)]static extern void glBegin(uint mode);
    [DllImport(GL)]static extern void glVertex2f(float x,float y);
    [DllImport(GL)]static extern void glEnd();
    static T Load<T>(string name) where T:Delegate {
        nint p=wglGetProcAddress("gl"+name);
        if(p<=3)throw new NotSupportedException("OpenGL 3.3 required. Missing "+name);
        return Marshal.GetDelegateForFunctionPointer<T>(p);
    }
    delegate uint DCreateShader(uint type); readonly DCreateShader CreateShader;
    delegate void DShaderSource(uint shader,int count,byte** text,int* length); readonly DShaderSource ShaderSource;
    delegate void DCompileShader(uint shader); readonly DCompileShader CompileShader;
    delegate void DGetShaderiv(uint s,uint name,out int status); readonly DGetShaderiv GetShaderiv;
    delegate void DGetShaderInfoLog(uint s,int max,out int len,byte* buffer); readonly DGetShaderInfoLog GetShaderInfoLog;
    delegate uint DCreateProgram(); readonly DCreateProgram CreateProgram;
    delegate void DAttachShader(uint program,uint shader); readonly DAttachShader AttachShader;
    delegate void DLinkProgram(uint program); readonly DLinkProgram LinkProgram;
    delegate void DGetProgramiv(uint p,uint name,out int status); readonly DGetProgramiv GetProgramiv;
    delegate void DGetProgramInfoLog(uint p,int max,out int len,byte* buffer); readonly DGetProgramInfoLog GetProgramInfoLog;
    delegate void DDeleteShader(uint shader); readonly DDeleteShader DeleteShader;
    delegate void DUseProgram(uint program); readonly DUseProgram UseProgram;
    delegate int DGetUniformLocation(uint p,string name); readonly DGetUniformLocation GetUniformLocation;
    delegate void DUniformMatrix4fv(int loc,int count,byte trans,M* value); readonly DUniformMatrix4fv UniformMatrix4fv;
    delegate void DUniform1i(int loc,int value); readonly DUniform1i Uniform1i;
    delegate void DUniform1f(int loc,float value); readonly DUniform1f Uniform1f;
    delegate void DUniform2f(int loc,float x,float y); readonly DUniform2f Uniform2f;
    delegate void DUniform3f(int loc,float x,float y,float z); readonly DUniform3f Uniform3f;
    delegate void DActiveTexture(uint unit); readonly DActiveTexture ActiveTexture;
    delegate void DGenFramebuffers(int count,out uint id); readonly DGenFramebuffers GenFramebuffers;
    delegate void DBindFramebuffer(uint target,uint id); readonly DBindFramebuffer BindFramebuffer;
    delegate void DFramebufferTexture2D(uint fb,uint attachment,uint target,uint texture,int level); readonly DFramebufferTexture2D FramebufferTexture2D;
    delegate uint DCheckFramebufferStatus(uint fb); readonly DCheckFramebufferStatus CheckFramebufferStatus;
    delegate void DGenBuffers(int n,out uint id); readonly DGenBuffers GenBuffers;
    delegate void DBindBuffer(uint target,uint id); readonly DBindBuffer BindBuffer;
    delegate void DBufferData(uint target,nint size,void* data,uint usage); readonly DBufferData BufferData;
    readonly nint window,dc,rc;
    readonly uint mesh,sceneProgram,sunProgram,finalProgram;
    const uint Tex=3553,Float=5126,Fbo=0x8D40,Buffer=0x8892;
    const int Resolution=2048;
    uint shadow,light,frame,rgb,depth;
    int width,height,count;
    public P PlotMin,PlotMax,AccessTile;
    public float PlotTint;
    bool shadowDirty=true;
    public string Driver=>Marshal.PtrToStringAnsi(glGetString(0x1F01))??"Unknown";
    public Gpu(nint handle){
        window=handle;dc=GetDC(handle);
        byte* desc=stackalloc byte[40];
        new Span<byte>(desc,40).Clear();
        desc[0]=40;desc[2]=1;desc[4]=37;desc[9]=32;desc[23]=24;desc[24]=8;
        int fmt=ChoosePixelFormat(dc,desc);
        if(fmt==0||!SetPixelFormat(dc,fmt,desc)||!wglMakeCurrent(dc,rc=wglCreateContext(dc)))
            throw new InvalidOperationException("No compatible Windows OpenGL device.");
        CreateShader=Load<DCreateShader>("CreateShader");
        ShaderSource=Load<DShaderSource>("ShaderSource");
        CompileShader=Load<DCompileShader>("CompileShader");
        GetShaderiv=Load<DGetShaderiv>("GetShaderiv");
        GetShaderInfoLog=Load<DGetShaderInfoLog>("GetShaderInfoLog");
        CreateProgram=Load<DCreateProgram>("CreateProgram");
        AttachShader=Load<DAttachShader>("AttachShader");
        LinkProgram=Load<DLinkProgram>("LinkProgram");
        GetProgramiv=Load<DGetProgramiv>("GetProgramiv");
        GetProgramInfoLog=Load<DGetProgramInfoLog>("GetProgramInfoLog");
        DeleteShader=Load<DDeleteShader>("DeleteShader");
        UseProgram=Load<DUseProgram>("UseProgram");
        GetUniformLocation=Load<DGetUniformLocation>("GetUniformLocation");
        UniformMatrix4fv=Load<DUniformMatrix4fv>("UniformMatrix4fv");
        Uniform1i=Load<DUniform1i>("Uniform1i");
        Uniform1f=Load<DUniform1f>("Uniform1f");
        Uniform2f=Load<DUniform2f>("Uniform2f");
        Uniform3f=Load<DUniform3f>("Uniform3f");
        ActiveTexture=Load<DActiveTexture>("ActiveTexture");
        GenFramebuffers=Load<DGenFramebuffers>("GenFramebuffers");
        BindFramebuffer=Load<DBindFramebuffer>("BindFramebuffer");
        FramebufferTexture2D=Load<DFramebufferTexture2D>("FramebufferTexture2D");
        CheckFramebufferStatus=Load<DCheckFramebufferStatus>("CheckFramebufferStatus");
        GenBuffers=Load<DGenBuffers>("GenBuffers");
        BindBuffer=Load<DBindBuffer>("BindBuffer");
        BufferData=Load<DBufferData>("BufferData");
        sceneProgram=Link("Room","Paint");
        sunProgram=Link("Room","Shadow");
        finalProgram=Link("Screen","Finish");
        GenBuffers(1,out mesh);
        BindBuffer(Buffer,mesh);
        glVertexPointer(3,Float,sizeof(Vertex),0);
        glNormalPointer(Float,sizeof(Vertex),12);
        glColorPointer(4,Float,sizeof(Vertex),24);
        glEnableClientState(0x8074);glEnableClientState(0x8075);glEnableClientState(0x8076);
        GenFramebuffers(1,out shadow);
        GenFramebuffers(1,out frame);
        BindFramebuffer(Fbo,shadow);
        glDrawBuffer(0);glReadBuffer(0);
        Target(ref light,Resolution,Resolution,true);
        Check();
        BindFramebuffer(Fbo,0);
    }
    void Check(){
        if(CheckFramebufferStatus(Fbo)!=0x8CD5)throw new InvalidOperationException("Framebuffer incomplete");
    }
    uint Link(string vert,string frag){
        uint p=CreateProgram();
        int ok=0,len=0;
        byte* log=stackalloc byte[4096];
        foreach(var file in new[]{vert,frag}){
            using var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("NeoniWorld."+file+".glsl")!;
            using var reader=new StreamReader(input);
            var source=Encoding.UTF8.GetBytes(reader.ReadToEnd());
            uint shader=CreateShader(file==vert?0x8B31u:0x8B30u);
            fixed(byte* ptr=source){byte* code=ptr;int length=source.Length; ShaderSource(shader,1,&code,&length);}
            CompileShader(shader);GetShaderiv(shader,0x8B81,out ok);
            if(ok==0){GetShaderInfoLog(shader,4096,out len,log);throw new InvalidOperationException(file+" "+Encoding.UTF8.GetString(log,len));}
            AttachShader(p,shader);DeleteShader(shader);
        }
        LinkProgram(p);GetProgramiv(p,0x8B82,out ok);
        if(ok==0){GetProgramInfoLog(p,4096,out len,log);throw new InvalidOperationException(Encoding.UTF8.GetString(log,len));}
        return p;
    }
    void Target(ref uint tex,int w,int h,bool z){
        if(tex==0)glGenTextures(1,out tex);
        glBindTexture(Tex,tex);
        glTexParameteri(Tex,0x2801,z?9728:9729);glTexParameteri(Tex,0x2800,z?9728:9729);
        glTexParameteri(Tex,0x2802,33071); glTexParameteri(Tex,0x2803,33071);
        glTexImage2D(Tex,0,z?0x81A6:0x8058,w,h,0,z?6402u:6408u,z?5125u:5121u,null);
        FramebufferTexture2D(Fbo,z?0x8D00u:0x8CE0u,Tex,tex,0);
    }
    public void Upload(Scene scene){
        var data=CollectionsMarshal.AsSpan(scene.Triangles);
        count=data.Length;
        fixed(Vertex* ptr=data)BufferData(Buffer,count*sizeof(Vertex),ptr,0x88E4);
        shadowDirty=true;
    }
    void Matrix(uint p,string key,M value)=>UniformMatrix4fv(GetUniformLocation(p,key),1,0,&value);
    void Sampler(uint program,string name,int unit,uint tex){
        ActiveTexture((uint)(0x84C0+unit));glBindTexture(Tex,tex);Uniform1i(GetUniformLocation(program,name),unit);
    }
    public void Draw(int w,int h,Camera cam,Plan plan,bool night,bool grid,int snap){
        if(w<2||h<2)return;
        if(w!=width||h!=height){
            width=w;height=h;
            BindFramebuffer(Fbo,frame);Target(ref rgb,w,h,false);Target(ref depth,w,h,true);Check();
        }
        glEnable(0xB71);
        V target=cam.Town?cam.At:new(plan.Width/2f,0,plan.Depth/2f);
        float reach=cam.Town?Max(10,cam.Span*(1.3f+w/(float)h)):22;
        M sun=Camera.Look(target+new V(-10,16,-7)*(cam.Town?13:1),target,reach,reach,cam.Town?580:60);
        if(shadowDirty||cam.Town){
            BindFramebuffer(Fbo,shadow);glViewport(0,0,Resolution,Resolution);glClear(256);
            UseProgram(sunProgram);Matrix(sunProgram,"vp",sun);
            glDrawArrays(4,0,count);
            shadowDirty=false;
        }
        BindFramebuffer(Fbo,frame);glViewport(0,0,w,h);
        glClearColor(0,0,0,0);glClear(0x4100);
        UseProgram(sceneProgram);
        Matrix(sceneProgram,"vp",cam.Transform);Matrix(sceneProgram,"sun",sun);
        Sampler(sceneProgram,"map",0,light);
        V dir=cam.Direction;
        Uniform3f(GetUniformLocation(sceneProgram,"eye"),dir.X,dir.Y,dir.Z);
        Uniform1f(GetUniformLocation(sceneProgram,"night"),night?1:0);
        Uniform1f(GetUniformLocation(sceneProgram,"town"),cam.Town?1:0);
        Uniform1f(GetUniformLocation(sceneProgram,"plotTint"),PlotTint);
        if(PlotTint!=0){
            Uniform2f(GetUniformLocation(sceneProgram,"plotMin"),PlotMin.X,PlotMin.Y);
            Uniform2f(GetUniformLocation(sceneProgram,"plotMax"),PlotMax.X,PlotMax.Y);
            Uniform2f(GetUniformLocation(sceneProgram,"accessTile"),AccessTile.X,AccessTile.Y);
        }
        if(night){
            var lights=plan.Items.Where(i=>i.K is Kind.Sconce or Kind.Pendant or Kind.Lamp or Kind.FloorLamp or Kind.Hood).Take(8).ToArray();
            for(int j=0;j<8;j++){
                Item? lamp=j<lights.Length?lights[j]:null;
                Uniform3f(GetUniformLocation(sceneProgram,$"lamps[{j}]"),lamp?.X??500,
                    lamp==null?500:lamp.Y+(lamp.K==Kind.Hood?0:lamp.S.H*.8f),lamp?.Z??500);
            }
        }
        Uniform1f(GetUniformLocation(sceneProgram,"grid"),grid?snap==1?2:snap==2?4:1:0);
        glDrawArrays(4,0,count);
        BindFramebuffer(Fbo,0);glDisable(0xB71);
        UseProgram(finalProgram);
        Sampler(finalProgram,"paint",0,rgb);Sampler(finalProgram,"depth",1,depth);
        Uniform2f(GetUniformLocation(finalProgram,"pixel"),1f/w,1f/h);
        Uniform1f(GetUniformLocation(finalProgram,"units"),cam.Span/h);
        Uniform1f(GetUniformLocation(finalProgram,"range"),cam.Town?580:60);
        Uniform1f(GetUniformLocation(finalProgram,"night"),night?1:0);
        glBegin(4);glVertex2f(-1,-1);glVertex2f(3,-1);glVertex2f(-1,3);glEnd();
        UseProgram(0);
    }
    public void Present()=>SwapBuffers(dc);
    public Bitmap Capture(){
        var b=new Bitmap(width,height,PixelFormat.Format32bppArgb);
        var data=b.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,b.PixelFormat);
        glReadPixels(0,0,width,height,0x80E1,5121,data.Scan0.ToPointer());
        b.UnlockBits(data);
        b.RotateFlip(RotateFlipType.RotateNoneFlipY);
        return b;
    }
    public void Dispose(){wglMakeCurrent(0,0);wglDeleteContext(rc);ReleaseDC(window,dc);}
}
