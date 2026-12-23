using System.Runtime.InteropServices;
using System.Text.Json;

namespace NeoniWorld;

enum Stance { T, Stand, Reach, Step, Bend }

// Reads the one indexed primitive and translation-only skeleton built by tools/kora.py.
// Keep the original game asset as an embedded GLB. No external resource resolution.
sealed class KoraRig {
    public static bool Available=>typeof(KoraRig).Assembly.GetManifestResourceInfo("Kora.glb")!=null;
    public static readonly Lazy<KoraRig> Shared=new(()=>new());
    readonly V[] point,normal,color;
    readonly byte[] bone;
    readonly float[] weight;
    readonly int[] index;
    readonly V[] pivot=new V[13];
    readonly int[] parent=Enumerable.Repeat(-1,13).ToArray();
    readonly Vertex[] posed;

    KoraRig(){
        using var r=new BinaryReader(typeof(KoraRig).Assembly.GetManifestResourceStream("Kora.glb")!);
        if(r.ReadUInt32()!=0x46546c67||r.ReadInt32()!=2||r.ReadInt32()!=r.BaseStream.Length)
            throw new InvalidDataException("Kora GLB header");
        int length=r.ReadInt32();
        if(r.ReadUInt32()!=0x4e4f534a)throw new InvalidDataException("Missing JSON");
        using var doc=JsonDocument.Parse(r.ReadBytes(length));
        var root=doc.RootElement;
        var primitive=root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var attr=primitive.GetProperty("attributes");
        length=r.ReadInt32();
        if(r.ReadUInt32()!=0x004e4942)throw new InvalidDataException("Missing BIN");
        var data=r.ReadBytes(length);
        T[] Read<T>(JsonElement id,int kind,string type) where T:unmanaged{
            var accessor=root.GetProperty("accessors")[id.GetInt32()];
            var view=root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
            if(accessor.GetProperty("type").GetString()!=type||accessor.GetProperty("componentType").GetInt32()!=kind||
                view.TryGetProperty("byteStride",out _)||accessor.TryGetProperty("byteOffset",out _))
                throw new InvalidDataException("Unexpected Kora accessor");
            return MemoryMarshal.Cast<byte,T>(data.AsSpan(view.GetProperty("byteOffset").GetInt32(),
                view.GetProperty("byteLength").GetInt32())).ToArray();
        }
        point=Read<V>(attr.GetProperty("POSITION"),5126,"VEC3");
        normal=Read<V>(attr.GetProperty("NORMAL"),5126,"VEC3");
        bone=Read<byte>(attr.GetProperty("JOINTS_0"),5121,"VEC4");
        weight=Read<float>(attr.GetProperty("WEIGHTS_0"),5126,"VEC4");
        index=Read<int>(primitive.GetProperty("indices"),5125,"SCALAR");
        ushort[] paint=Read<ushort>(attr.GetProperty("COLOR_0"),5123,"VEC4");
        if(normal.Length!=point.Length||bone.Length!=4*point.Length||paint.Length!=bone.Length||
            weight.Length!=bone.Length||index.Length%3!=0||index.Any(i=>(uint)i>=point.Length))
            throw new InvalidDataException("Incomplete Kora mesh");
        var nodes=root.GetProperty("nodes");
        var skin=root.GetProperty("skins")[0];
        var bind=Read<M>(skin.GetProperty("inverseBindMatrices"),5126,"MAT4");
        for(int i=0;i<13;i++){
            if(skin.GetProperty("joints")[i].GetInt32()!=i||(i>0&&parent[i]<0))throw new InvalidDataException("Bone order");
            var t=nodes[i].GetProperty("translation");
            pivot[i]=new V(t[0].GetSingle(),t[1].GetSingle(),t[2].GetSingle())+(i==0?V.Zero:pivot[parent[i]]);
            if((pivot[i]+bind[i].Translation).Length()>.0001f)throw new InvalidDataException("Rest pose");
            if(nodes[i].TryGetProperty("children",out var list))
                foreach(var child in list.EnumerateArray())parent[child.GetInt32()]=i;
        }
        color=new V[point.Length];posed=new Vertex[point.Length];
        static float Channel(float c){
            c/=65535;
            return c<=.0031308f?12.92f*c:1.055f*Pow(c,1/2.4f)-.055f;
        }
        for(int i=0;i<point.Length;i++){
            int k=i*4;
            color[i]=new(Channel(paint[k]),Channel(paint[k+1]),Channel(paint[k+2]));
            float sum=0;
            for(int j=k;j<k+4;j++){
                if(bone[j]>=13||!(weight[j]>=0))throw new InvalidDataException("Bone weight");
                sum+=weight[j];
            }
            if(Abs(1-sum)>.0001f)throw new InvalidDataException("Missing weights");
        }
    }

    void Pose(Stance stance){
        var m=new M[13];
        void Rotate(int joint,M rotation){
            V p=pivot[joint];
            m[joint]=M.CreateTranslation(-p)*rotation*M.CreateTranslation(p)*(joint==0?M.Identity:m[parent[joint]]);
        }
        bool lean=stance==Stance.Bend,step=stance==Stance.Step,reach=stance==Stance.Reach;
        Rotate(0,M.Identity);
        Rotate(1,M.CreateRotationX(lean?.32f:0));
        Rotate(2,M.CreateRotationX(lean?.20f:0)*M.CreateRotationY(step?-.15f:0));
        for(int side=1;side>=-1;side-=2){
            int i=side>0?3:8;
            float down=stance==Stance.T?0:reach?1.02f:1.31f;
            float swing=reach?1.02f:step?-.42f*side:lean?.52f:0;
            Rotate(i,M.CreateRotationZ(-side*down)*M.CreateRotationX(-swing));
            Rotate(i+1,M.CreateRotationY(-side*(stance==Stance.T?0:reach?.65f:lean?.55f:.18f)));
            float hip=lean?.43f:step&&side==1?.68f:0;
            float knee=lean?-.78f:step&&side==1?-.82f:0;
            Rotate(i+2,M.CreateRotationX(-hip));
            Rotate(i+3,M.CreateRotationX(-knee));
            Rotate(i+4,M.CreateRotationX(hip+knee));
        }
        float floor=float.MaxValue;
        for(int i=0;i<point.Length;i++){
            V p=default,n=default;
            for(int j=4*i;j<4*i+4&&weight[j]>0;j++){
                var transform=m[bone[j]];
                p+=V.Transform(point[i],transform)*weight[j];
                n+=V.TransformNormal(normal[i],transform)*weight[j];
            }
            floor=Min(floor,p.Y);
            posed[i]=new(p,V.Normalize(n),color[i],15);
        }
        for(int i=0;i<point.Length;i++)
            posed[i]=posed[i] with {Pos=Scene.AtMarket(posed[i].Pos-new V(0,floor,.06f))};
    }

    public void Draw(List<Vertex> dest,Stance stance){
        Pose(stance);
        dest.EnsureCapacity(dest.Count+index.Length);
        foreach(int i in index)dest.Add(posed[i]);
    }

    public void Check(){
        int hand=Array.FindIndex(point,p=>p.X>.82f);
        int foot=Array.FindIndex(point,p=>p.X>.12f&&p.Y<.01f);
        int head=Array.FindIndex(point,p=>p.Y>1.8f);
        foreach(var pose in Enum.GetValues<Stance>()){
            Pose(pose);
            if(posed.Any(v=>!float.IsFinite(v.Pos.LengthSquared())||!float.IsFinite(v.Normal.LengthSquared())))
                throw new InvalidDataException("Invalid pose");
            if(pose==Stance.T&&point.Where((p,i)=>V.Distance(Scene.AtMarket(p-new V(0,0,.06f)),posed[i].Pos)>.001f).Any()
                ||pose==Stance.Stand&&posed[hand].Pos.Y>1.25f||pose==Stance.Step&&posed[foot].Pos.Y<.10f||
                pose==Stance.Bend&&posed[head].Pos.Z<37.8f||pose==Stance.Reach&&posed[hand].Pos.Z<38.15f)
                throw new InvalidDataException("Kora motion "+pose);
        }
    }
}
