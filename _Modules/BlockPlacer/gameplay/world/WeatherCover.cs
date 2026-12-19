using System.Numerics;

namespace BlockPlacer.Gameplay;

public sealed partial class BlockDesign
{
    // Only requested for immutable block-editor snapshots. Work in true cross
    // sections, so a hole cannot be filled by projecting a different level.
    bool? cover;
    public bool WeatherCover=>cover??=FillsCell || CompleteLayer();
    const float Tolerance=1e-6f;
    static readonly Vector2[] square=[Vector2.Zero,Vector2.UnitX,Vector2.One,Vector2.UnitY];
    bool CompleteLayer(){
        // In each convex piece the vertical interval at a given corner follows
        // directly from the collision planes. Reject posts and rails early.
        var levels=new SortedSet<float>();
        var corners=new List<(float Lo,float Hi)>[4];
        for(int i=0;i<4;i++){
            var point=square[i];var ranges=corners[i]=[];
            foreach(var hull in hulls){
                float lo=0,hi=1;
                foreach(var slab in hull.slabs){
                    var n=slab.Axis;float d=n.X*point.X+n.Z*point.Y;
                    if(Math.Abs(n.Y)<Tolerance){
                        if(d<slab.Min-Tolerance || d>slab.Max+Tolerance){lo=2;break;}
                    }else{
                        float a=(slab.Min-d)/n.Y,b=(slab.Max-d)/n.Y;
                        lo=Math.Max(lo,Math.Min(a,b));hi=Math.Min(hi,Math.Max(a,b));
                    }
                }
                if(lo>hi+Tolerance)continue;
                ranges.Add((lo,hi));levels.Add(lo);levels.Add(hi);
            }
            if(ranges.Count==0)return false;
        }
        foreach(var hull in hulls){levels.Add(hull.slabs[1].Min);levels.Add(hull.slabs[1].Max);}
        // Include the editor grid and thin off-grid parts. Test the largest
        // possible sections first. Stop at the first completely closed layer.
        for(int i=0;i<=16;i++)levels.Add(i/16f);
        var candidates=levels.Concat(levels.Zip(levels.Skip(1),(a,b)=>(a+b)/2))
            .Where(y=>corners.All(list=>list.Any(r=>y>=r.Lo-Tolerance && y<=r.Hi+Tolerance)))
            .OrderByDescending(y=>hulls.Sum(h=>AreaBound(h,y)));
        return candidates.Any(Covers);
    }
    static float AreaBound(Hull h,float y){
        var s=h.slabs;
        return y<s[1].Min-Tolerance || y>s[1].Max+Tolerance?0:(s[0].Max-s[0].Min)*(s[2].Max-s[2].Min);
    }
    bool Covers(float y){
        // Subtract each convex section from the uncovered parts of the unit
        // square. A union of adjacent pieces works even with rotated edges.
        var gaps=new List<List<Vector2>>{new(square)};
        foreach(var hull in hulls.OrderByDescending(h=>AreaBound(h,y))){
            if(AreaBound(hull,y)<=0)break;
            var outside=new List<List<Vector2>>();
            foreach(var gap in gaps){
                var inside=gap;
                foreach(var slab in hull.slabs){
                    Vector2 n=new(slab.Axis.X,slab.Axis.Z);
                    if(n.LengthSquared()<1e-12f)continue;
                    float offset=slab.Axis.Y*y;
                    inside=Clip(inside,n,slab.Max-offset,outside);
                    if(inside.Count<3)break;
                    inside=Clip(inside,-n,offset-slab.Min,outside);
                    if(inside.Count<3)break;
                }
            }
            if(outside.Count==0)return true;
            gaps=outside;
        }
        return false;
    }
    static List<Vector2> Clip(List<Vector2> polygon,Vector2 normal,float limit,List<List<Vector2>> gaps){
        var kept=new List<Vector2>();var cut=new List<Vector2>();
        Vector2 a=polygon[^1];float da=Vector2.Dot(a,normal)-limit-Tolerance;
        foreach(var b in polygon){
            float db=Vector2.Dot(b,normal)-limit-Tolerance;
            if((da>0)!=(db>0)){
                var cross=Vector2.Lerp(a,b,da/(da-db));kept.Add(cross);cut.Add(cross);
            }
            (db>0?cut:kept).Add(b);a=b;da=db;
        }
        if(cut.Count>=3)gaps.Add(cut);
        return kept;
    }
}
