using System.Windows;
using System.Windows.Media.Media3D;
using static System.Windows.Media.Media3D.Vector3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // The block editor, equipment, placed designs and characters bake each
    // rigid part into a separate WPF mesh. Keep picking ranges in source order.
    internal static MeshGeometry3D JoinedModel(MeshGeometry3D geometry,List<int>? stops)=>
        Batch.ResolveModel(geometry,stops);

    sealed partial class Batch
    {
        public static MeshGeometry3D ResolveModel(MeshGeometry3D geometry,List<int>? stops){
            if(geometry.TriangleIndices.Count<6)return geometry;
            var batch=new Batch();
            var f=new Faces();
            f.Positions.AddRange(geometry.Positions);
            f.Normals.AddRange(geometry.Normals);
            f.TextureCoordinates.AddRange(geometry.TextureCoordinates);
            f.TriangleIndices.AddRange(geometry.TriangleIndices);
            // ExplorerModel and DetailShapes write three or four consecutive
            // vertices per face. A quad is indexed 012,023.
            var indices=f.TriangleIndices;
            for(int i=0;i<indices.Count;){
                int first=indices[i];
                bool quad=i+5<indices.Count && indices[i+3]==first && indices[i+4]==first+2 && indices[i+5]==first+3;
                batch.surfaces.Add(new(f,first,i,quad?4:3));
                i+=quad?6:3;
            }
            return batch.ResolveSurfaces(stops)?f.Finish():geometry;
        }
        // Record the source order across materials. C() may rotate its corners
        // or paint them after Quad(), so resolve only once the object is built.
        readonly record struct SurfaceFace(Faces Mesh,int First,int Index,int Count){
            public Point3D P(int i)=>Mesh.Positions[First+i];
            public Vector3D Normal=>Mesh.Normals[First];
            public Corner Vertex(int i)=>new(P(i),Mesh.TextureCoordinates[First+i]);
        }
        readonly record struct Corner(Point3D Position,Point UV){
            public Corner To(Corner b,double t)=>new(Position+(b.Position-Position)*t,UV+(b.UV-UV)*t);
        }
        readonly List<SurfaceFace> surfaces=[];
        void Solid(Faces mesh,int start,int count,string paint){
            if(paint is "glass" or "water" or "deep-water" or "amber" or "turquoise" or "purple" or
                QuartzFaces or CrystalFoot or "grove-fall" or "grove-surf" or "grove-vine" ||
                paint.Contains("leaf",StringComparison.Ordinal) || paint.Contains("leaves",StringComparison.Ordinal))return;
            surfaces.Add(new(mesh,start,mesh.TriangleIndices.Count-(count-2)*3,count));
        }

        const double seam=1e-8;
        // Keep the later detail exactly flush. A shared edge has zero area,
        // and opposing normals describe different sides of a thin object.
        static bool Apart(in SurfaceFace a,in SurfaceFace b){
            var n=a.Normal;
            for(int i=0;i<a.Count;i++){
                var p=a.P(i);
                var inward=CrossProduct(n,a.P((i+1)%a.Count)-p);
                int j=0;
                while(j<b.Count && DotProduct(inward,b.P(j)-p)<=seam*inward.Length)j++;
                if(j==b.Count)return true;
            }
            return false;
        }
        // Split each original triangle against the boundary of a convex cover.
        // Keep the outside pieces and interpolate their original UVs, including
        // fractional block textures. No depth bias or changes to collision.
        static void Trim(List<Corner[]> pieces,SurfaceFace cover){
            for(int k=pieces.Count-1;k>=0;k--){
                var rest=pieces[k];
                var kept=new List<Corner[]>();
                for(int i=0;i<cover.Count && rest.Length>=3;i++){
                    var p=cover.P(i);
                    var inward=CrossProduct(cover.Normal,cover.P((i+1)%cover.Count)-p);
                    inward.Normalize();
                    List<Corner> inside=[],outside=[];
                    var a=rest[^1];double da=DotProduct(inward,a.Position-p);
                    foreach(var b in rest){
                        double db=DotProduct(inward,b.Position-p);
                        if(da < -seam && db>seam || da>seam && db < -seam){
                            var split=a.To(b,da/(da-db));
                            inside.Add(split);outside.Add(split);
                        }
                        if(db>=-seam)inside.Add(b);
                        if(db<=seam)outside.Add(b);
                        a=b;da=db;
                    }
                    if(outside.Count>=3)kept.Add(outside.ToArray());
                    rest=inside.ToArray();
                }
                if(rest.Length<3)continue;
                pieces.RemoveAt(k);
                pieces.AddRange(kept);
            }
        }

        bool ResolveSurfaces(List<int>? stops=null){
            if(surfaces.Count<2)return false;
            // Same plane and nearby projection only. The links keep large
            // fields of independent small objects out of a quadratic scan.
            Dictionary<(int,int,int,long,int,int),int> heads=[];
            List<(int Face,int Next)> links=[];
            var pieces=new Dictionary<int,List<Corner[]>>();
            var seen=new int[surfaces.Count];
            static int Axis(double v)=>(int)Math.Round(v*1000000);
            for(int k=0;k<surfaces.Count;k++){
                var face=surfaces[k];var n=face.Normal;
                int nx=Axis(n.X),ny=Axis(n.Y),nz=Axis(n.Z);
                // Quarter turns leave roundoff at half-bin boundaries (e.g.
                // 12.75/32). Snap that noise before assigning a plane bucket.
                double distance=DotProduct(n,(Vector3D)face.P(0));
                long plane=(long)Math.Round(Math.Round(distance,9)*1000000);
                bool omitX=Math.Abs(nx)>=Math.Max(Math.Abs(ny),Math.Abs(nz));
                bool omitZ=!omitX && Math.Abs(nz)>=Math.Abs(ny);
                double lo=double.MaxValue,hi=double.MinValue,bottom=lo,top=hi;
                for(int j=0;j<face.Count;j++){
                    var p=face.P(j);
                    double u=omitX?p.Y:p.X,v=omitZ?p.Y:p.Z;
                    lo=Math.Min(lo,u);hi=Math.Max(hi,u);bottom=Math.Min(bottom,v);top=Math.Max(top,v);
                }
                for(int u=(int)Math.Floor(lo);u<hi-seam;u++)
                for(int v=(int)Math.Floor(bottom);v<top-seam;v++){
                    var key=(nx,ny,nz,plane,u,v);
                    int head=heads.GetValueOrDefault(key,-1);
                    heads[key]=links.Count;links.Add((k,head));
                    for(int h=head;h>=0;h=links[h].Next){
                        int other=links[h].Face;
                        if(seen[other]==k+1)continue;
                        seen[other]=k+1;
                        var prior=surfaces[other];
                        if(Apart(prior,face) || Apart(face,prior))continue;
                        if(!pieces.TryGetValue(other,out var parts)){
                            pieces[other]=parts=[[prior.Vertex(0),prior.Vertex(1),prior.Vertex(2)]];
                            if(prior.Count==4)parts.Add([prior.Vertex(0),prior.Vertex(2),prior.Vertex(3)]);
                        }
                        Trim(parts,face);
                    }
                }
            }
            foreach(var group in pieces.Keys.GroupBy(k=>surfaces[k].Mesh)){
                var mesh=group.Key;
                var indices=mesh.TriangleIndices;
                var original=indices.ToArray();indices.Clear();
                int from=0;
                List<int>? owners=stops==null?null:[];
                int originalCount=mesh.Positions.Count;
                foreach(int k in group.Order()){
                    var face=surfaces[k];
                    indices.AddRange(original.AsSpan(from,face.Index-from));
                    from=face.Index+(face.Count-2)*3;
                    foreach(var part in pieces[k]){
                        int start=mesh.Positions.Count;
                        foreach(var c in part){
                            owners?.Add(face.First);
                            mesh.Positions.Add(c.Position);mesh.TextureCoordinates.Add(c.UV);mesh.Normals.Add(face.Normal);
                        }
                        for(int j=2;j<part.Length;j++){
                            indices.Add(start);indices.Add(start+j-1);indices.Add(start+j);
                        }
                    }
                }
                indices.AddRange(original.AsSpan(from));
                if(stops!=null && owners!=null){
                    // A cut may add vertices after the final part. Repack by
                    // first use so the editor still selects the original piece.
                    var packed=new Faces();
                    var mapped=new Dictionary<int,int>();
                    int part=0;
                    foreach(int i in indices){
                        int source=i<originalCount?i:owners[i-originalCount];
                        while(part<stops.Count && source>=stops[part])stops[part++]=packed.Positions.Count;
                        if(!mapped.TryGetValue(i,out int vertex)){
                            mapped.Add(i,vertex=packed.Positions.Count);
                            packed.Positions.Add(mesh.Positions[i]);packed.Normals.Add(mesh.Normals[i]);
                            packed.TextureCoordinates.Add(mesh.TextureCoordinates[i]);
                        }
                        packed.TriangleIndices.Add(vertex);
                    }
                    while(part<stops.Count)stops[part++]=packed.Positions.Count;
                    mesh.Positions.Clear();mesh.Positions.AddRange(packed.Positions);
                    mesh.Normals.Clear();mesh.Normals.AddRange(packed.Normals);
                    mesh.TextureCoordinates.Clear();mesh.TextureCoordinates.AddRange(packed.TextureCoordinates);
                    indices.Clear();indices.AddRange(packed.TriangleIndices);
                }
            }
            surfaces.Clear();
            return pieces.Count!=0;
        }
    }
}
