using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    // Standalone cutouts supply colour ramps for the existing solid 3D parts.
    // Preserve emission on the lit shades and keep empty pixels out of the ramp.
    static readonly Dictionary<string,string[]> ramps=[];
    internal static string[] PlantRamp(string key){
        if(ramps.TryGetValue(key,out var ramp))return ramp;
        var pixels=Pixels(Art(key));
        static int Brightness(int p)=>(p&255)+((p>>8)&255)+((p>>16)&255);
        var lit=Emission(Reviewed(key)!).ToArray().Select(i=>pixels[i]).ToHashSet();
        return ramps[key]=pixels.Where(p=>(p>>>24)>0).Distinct().OrderBy(Brightness)
            .Select(p=>(lit.Contains(p)?"!":"#")+(p&0xffffff).ToString("X6")).ToArray();
    }

    sealed partial class Batch
    {
        // Transparent pixels must not write depth in front of cave mist. Merge
        // opaque runs within each row and draw both sides of each hanging strip.
        static readonly Lazy<List<(int Row,int Start,int End)>> vineRuns=new(()=>{
            var pixels=Pixels(Art("grove-vine"));
            var rows=new List<(int,int,int)>();
            for(int y=0;y<16;y++)for(int x=0;x<16;){
                if((pixels[y*16+x]>>>24)==0){x++;continue;}
                int start=x++;
                while(x<16 && (pixels[y*16+x]>>>24)!=0)x++;
                rows.Add((y,start,x));
            }
            return rows;
        });
        void Vine(int x,int y,int z,bool jungle=false){
            for(int face=2;face<=4;face+=2){
                var normal=sides[face];
                var m=Layer(jungle || y>0?"moss-block":"grove-vine",face,x,y,z,out _,out _,out _,out _);
                foreach(var (row,start,end) in vineRuns.Value){
                    int at=m.Positions.Count;
                    void Point(int a,int b){
                        double u=a/16.0-.5;
                        m.Positions.Add(new(x+.5+normal.Z*u,y+1-(row+b)/16.0,z+.5-normal.X*u));
                        m.Normals.Add(new Vector3D(normal.X,0,normal.Z));
                        m.TextureCoordinates.Add(new((a+(a==start?.08:-.08))/16,(row+.5)/16.0));
                    }
                    Point(start,1);Point(end,1);Point(end,0);Point(start,0);
                    var ix=m.TriangleIndices;
                    ix.Add(at);ix.Add(at+1);ix.Add(at+2);ix.Add(at);ix.Add(at+2);ix.Add(at+3);
                }
            }
        }
    }
}
