using System.IO.Compression;
namespace NeoniWorld;

partial class Scene {
    internal static bool HasCherry=>typeof(Scene).Assembly.GetManifestResourceInfo("Cherry.studio.gz")!=null;
    internal static bool HasOriginal=>typeof(Scene).Assembly.GetManifestResourceInfo("Cherry.mesh.gz")!=null;
    private readonly record struct PointData(V Pos,V Normal,int Paint);
    sealed record Piece(int Tag,PointData[] Points);
    static readonly Lazy<Piece[]> revised=new(()=>ReadMesh("Cherry.studio.gz"));
    static readonly Lazy<Piece[]> earlier=new(()=>ReadMesh("Cherry.mesh.gz"));
    static Piece[] ReadMesh(string key){
        using var source=typeof(Scene).Assembly.GetManifestResourceStream(key);
        if(source==null)return [];
        using var reader=new BinaryReader(new GZipStream(source,CompressionMode.Decompress));
        var parts=new Piece[reader.ReadInt32()];
        for(int p=0;p<parts.Length;p++){
            byte tag=reader.ReadByte();
            var data=new PointData[reader.ReadInt32()];
            for(int j=0;j<data.Length;j++){
                var pos=new V(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                var normal=new V(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                data[j]=new(pos,normal,reader.ReadInt32());
            }
            parts[p]=new(tag,data);
        }
        return parts;
    }
    public static V AtMarket(V pos)=>pos*1.17f+new V(13,.034f,37.7f);
    void Cherry(bool fins,Looks look){
        var mesh=(look.Before&&HasOriginal?earlier:revised).Value;
        foreach(var part in mesh){
            int tag=part.Tag;
            if(tag==1&&!fins||tag==2&&!look.Hair)continue;
            bool iris=tag==8;
            foreach(var p in part.Points){
                V pos=look.Apply(p.Pos,tag,iris);
                Triangles.Add(new(AtMarket(pos),p.Normal,RGB(look.Tint(p.Paint,tag)),15));
            }
        }
    }
}
