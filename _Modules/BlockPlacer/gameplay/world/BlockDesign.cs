using System.Numerics;

namespace BlockPlacer.Gameplay;

// World snapshots are rigid, independent of the owner's mutable editor document.
public readonly record struct DesignPart(Vector3 Centre,Vector3 Size,Quaternion Rotation,uint Colour,byte Form);
public sealed partial class BlockDesign : IEquatable<BlockDesign>
{
    internal const int MaxParts=528;
    readonly int hash;
    public bool FillsCell {get;}
    public override int GetHashCode()=>hash;
    public override bool Equals(object? other)=>Equals(other as BlockDesign);
    public bool Equals(BlockDesign? other)=>ReferenceEquals(this,other) ||
        other!=null && hash==other.hash && Parts.SequenceEqual(other.Parts);
    readonly Hull[] hulls;
    public IReadOnlyList<DesignPart> Parts {get;}
    public BlockDesign(DesignPart[] parts){
        if(parts==null || parts.Length is <1 or >MaxParts)throw new InvalidDataException("Invalid design size");
        var pieces=new List<Hull>();
        var fingerprint=new HashCode();
        foreach(var p in parts){
            fingerprint.Add(p);
            var s=p.Size;
            if(p.Form==0 && p.Centre==new Vector3(.5f) && p.Size==Vector3.One && p.Rotation==Quaternion.Identity)
                FillsCell=true;
            if(!float.IsFinite(s.LengthSquared()+p.Centre.LengthSquared()+p.Rotation.LengthSquared()) ||
                s.X<=0 || s.Y<=0 || s.Z<=0 || Math.Abs(p.Rotation.LengthSquared()-1)>.0001 ||
                p.Colour>0xffffff || p.Form>3)throw new InvalidDataException("Invalid design part");
            // A frame has four rails. Never close its opening with a convex hull.
            if(p.Form==3){
                foreach(int sign in new[]{-1,1}){
                    Rail(new(.195f,1,1),new(sign*.4025f,0,0));
                    Rail(new(.61f,.195f,1),new(0,sign*.4025f,0));
                }
                void Rail(Vector3 scale,Vector3 offset)=>pieces.Add(new(p with{
                    Form=0,Size=s*scale,Centre=p.Centre+Vector3.Transform(s*offset,p.Rotation)}));
            }else pieces.Add(new(p));
        }
        hash=fingerprint.ToHashCode();Parts=Array.AsReadOnly(parts.ToArray());hulls=pieces.ToArray();
    }

    // Precompute separating axes once per design. At play time the same slabs
    // serve point rays and a swept player box. No render triangles are queried.
    readonly record struct Slab(Vector3 Axis,float Min,float Max);
    sealed class Hull
    {
        internal readonly Slab[] slabs;
        public Hull(DesignPart part){
            var vertices=new List<Vector3>();
            var axes=new List<Vector3>{Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ};
            void Axis(Vector3 a){
                if(a.LengthSquared()<1e-16f)return;
                a=Vector3.Normalize(a);
                if(!axes.Any(v=>Vector3.Abs(v-a).LengthSquared()<1e-11f || Vector3.Abs(v+a).LengthSquared()<1e-11f))axes.Add(a);
            }
            Vector3 Point(float x,float y,float z){
                var p=part.Centre+Vector3.Transform(new Vector3(x,y,z)*part.Size*.5f,part.Rotation);
                var d=Vector3.Min(p,Vector3.One-p);
                if(Math.Min(d.X,Math.Min(d.Y,d.Z))<-.0001f)
                    throw new InvalidDataException("Design extends outside its cell");
                vertices.Add(p);return p;
            }
            void Edge(Vector3 e){
                Axis(Vector3.Cross(e,Vector3.UnitX));Axis(Vector3.Cross(e,Vector3.UnitY));Axis(Vector3.Cross(e,Vector3.UnitZ));
            }
            void Join(Vector3[] a,Vector3[] b){
                for(int i=0;i<a.Length;i++){
                    int j=(i+1)%a.Length;
                    var u=a[j]-a[i];var v=b[i]-a[i];
                    Axis(Vector3.Cross(u,v));Edge(u);Edge(v);
                }
                Axis(Vector3.Cross(a[1]-a[0],a[2]-a[0]));
            }
            if(part.Form==1){
                Vector3[] End(float x)=>[Point(x,-1,-1),Point(x,1,-1),Point(x,-1,1)];
                Join(End(-1),End(1));
            }else if(part.Form==2){
                Vector3[] Ring(float r,float z){
                    float w=r-.23f;
                    return [Point(-w,-r,z),Point(w,-r,z),Point(r,-w,z),Point(r,w,z),
                        Point(w,r,z),Point(-w,r,z),Point(-r,w,z),Point(-r,-w,z)];
                }
                var a=Ring(.83f,-1);var b=Ring(1,-.83f);var c=Ring(1,.83f);var d=Ring(.83f,1);
                Join(a,b);Join(b,c);Join(c,d);
            }else{
                Vector3[] End(float z)=>[Point(-1,-1,z),Point(1,-1,z),Point(1,1,z),Point(-1,1,z)];
                Join(End(-1),End(1));
            }
            slabs=axes.Select(n=>new Slab(n,vertices.Min(p=>Vector3.Dot(p,n)),vertices.Max(p=>Vector3.Dot(p,n)))).ToArray();
        }
        public bool Hit(Vector3 centre,Vector3 half,Vector3 direction,ref float distance){
            float enter=0,exit=distance;
            foreach(var slab in slabs){
                float pad=Vector3.Dot(half,Vector3.Abs(slab.Axis));
                float at=Vector3.Dot(centre,slab.Axis);
                float a=slab.Min-pad-at,b=slab.Max+pad-at;
                float speed=Vector3.Dot(direction,slab.Axis);
                if(Math.Abs(speed)<1e-7f){
                    if(a>=0 || b<=0)return false;
                    continue;
                }
                a/=speed;b/=speed;
                enter=Math.Max(enter,Math.Min(a,b));exit=Math.Min(exit,Math.Max(a,b));
                if(enter>=exit)return false;
            }
            distance=enter;return true;
        }
    }
    public bool Hit(Vector3 centre,Vector3 half,Vector3 direction,ref float distance){
        bool found=false;
        foreach(var hull in hulls)if(hull.Hit(centre,half,direction,ref distance)){
            found=true;if(distance==0)break;
        }
        return found;
    }
    public bool Overlaps(Vector3 centre,Vector3 half){
        float limit=1;
        return Hit(centre,half,Vector3.Zero,ref limit);
    }
}

public sealed partial class Valley
{
    readonly Dictionary<Cell,BlockDesign> designs=[];
    public BlockDesign? DesignAt(Cell p){
        if(designs.TryGetValue(p,out var shape))return shape;
        if(districts.Count==0 || !districts.TryGetValue((p.X>>9,p.Z>>9),out var district) ||
           district.Plan==null || Touched(p))return null;
        return district.Plan.ShapeAt(p);
    }
    public bool HasDesigns=>designs.Count>0 || districts.Values.Any(d=>d.Plan!=null);
    public void SetDesign(Cell p,BlockDesign design,Tile kind=Tile.CustomBlock){
        if(kind!=Tile.CustomBlock){
            if(!ColonyBlocks.Matches(kind,design))throw new InvalidDataException("Invalid decorative block");
            Set(p,kind);designs[p]=design;return;
        }
        if(!Inside(p) || PedestalOccupied(p) || Contents(p)?.Count>0)throw new InvalidOperationException("Occupied cell");
        designs[p]=design;
        Set(p,Tile.CustomBlock);
    }
}
