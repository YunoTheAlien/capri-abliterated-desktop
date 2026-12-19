using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Rendering;

// Build the surfaces once per content pack. Moving or striking changes only the instance data.
public sealed class WorkshopMeshes
{
    readonly Dictionary<string,Mesh> models=[];

    public WorkshopMeshes(JsonObject content)
    {
        var size=content["detail"]!.GetValue<int>();
        if(size is <1 or >128)throw new InvalidDataException("Invalid grid size");
        foreach(var (key,model) in content["models"]!.AsObject())
            models.Add(key,Surface(Convert.FromBase64String(model!.GetValue<string>()),size));
    }

    public Mesh this[string key]=>models[key];

    public Instance? Preview(PieceView view,Matrix4x4 station)
    {
        if(view.Pose==null || view.Preview==null || view.Hits<0 || view.RequiredHits<=view.Hits)return null;
        var p=view.Pose;
        var local=Matrix4x4.CreateScale(p.Scale)*Matrix4x4.CreateRotationX(p.Pitch)*Matrix4x4.CreateTranslation(p.X,p.Y,p.Z);
        return new(models[view.Preview],local*station,.24f+.6f*view.Hits/view.RequiredHits);
    }

    // The input contains little-endian ARGB cells, X contiguous, then Z, then Y.
    public static Mesh Surface(byte[] data,int n)
    {
        if(n is <1 or >128 || data.Length!=n*n*n*4)throw new InvalidDataException("Invalid grid");
        var vertices=new List<Vertex>();
        var indices=new List<int>();
        var mask=new uint[n*n];
        int[] step=[1,n*n,n];
        Vector3[] basis=[Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ];
        uint Colour(int i)=>BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i*4,4));
        for(int axis=0;axis<3;axis++){
            int u=(axis+1)%3,v=(axis+2)%3;
            for(int sign=-1;sign<=1;sign+=2){
                var normal=sign*basis[axis];
                for(int slice=0;slice<n;slice++){
                    bool boundary=(uint)(slice+sign)>=(uint)n;
                    for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                        int index=slice*step[axis]+x*step[u]+y*step[v];
                        uint cell=Colour(index);
                        mask[y*n+x]=(cell>>24)!=0 && (boundary || (Colour(index+sign*step[axis])>>24)==0)?cell:0;
                    }
                    // Greedily merge adjacent coplanar faces of the same material, retaining colour seams.
                    for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                        uint colour=mask[y*n+x];
                        if(colour==0)continue;
                        int width=1,height=1;
                        while(x+width<n && mask[y*n+x+width]==colour)width++;
                        while(y+height<n && mask.AsSpan((y+height)*n+x,width).IndexOfAnyExcept(colour)<0)height++;
                        for(int row=y;row<y+height;row++)mask.AsSpan(row*n+x,width).Clear();
                        var a=(basis[axis]*(slice+(sign>0?1:0))+basis[u]*x+basis[v]*y)/n-new Vector3(.5f);
                        var du=basis[u]*width/n;
                        var dv=basis[v]*height/n;
                        if(sign<0)(du,dv)=(dv,du);
                        int start=vertices.Count;
                        vertices.Add(new(a,normal,colour));
                        vertices.Add(new(a+du,normal,colour));
                        vertices.Add(new(a+du+dv,normal,colour));
                        vertices.Add(new(a+dv,normal,colour));
                        indices.Add(start);indices.Add(start+1);indices.Add(start+2);
                        indices.Add(start);indices.Add(start+2);indices.Add(start+3);
                    }
                }
            }
        }
        return new(vertices.ToArray(),indices.ToArray());
    }
}
