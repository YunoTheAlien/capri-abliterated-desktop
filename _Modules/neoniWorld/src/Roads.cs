namespace NeoniWorld;

record Track(P[] Points,float Width);
static class Roads {
    public static readonly Track[] Paths=Build();
    // Sample the centre lines once. Landscape planting respects the very same bends as the road mesh.
    static Track[] Build(){
        List<Track> paths=[];
        void Road(float width,params P[] p){
            List<P> curve=[];
            for(int i=1;i<p.Length;i++){
                P a=p[Math.Max(0,i-2)],b=p[i-1],c=p[i],d=p[Math.Min(i+1,p.Length-1)];
                int n=(int)Ceiling(P.Distance(b,c)*1.5f);
                for(int j=0;j<n;j++){
                    float t=(float)j/n;
                    curve.Add(.5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*(b-c)+d-a)*t*t*t));
                }
            }
            curve.Add(p[^1]);paths.Add(new([..curve],width));
        }
        foreach(bool south in new[]{true,false}){
            paths.Add(new(Enumerable.Range(-100,139).Select(x=>new P(x,District.Lane(x,south))).ToArray(),4));
        }
        Road(4,new(-98,14),new(-82,16),new(-68,18),new(-54,19),new(-41,19),new(-31,15),new(-14,16),new(9,15),new(27,14),new(46,14));
        Road(4,new(-65,42),new(-49,39),new(-32,40),new(-13,43),new(13,40),new(25,41),new(36,41),new(44,40));
        Road(3,new(-115,-8),new(-105,-8),new(-89,-14));
        Road(3,new(-53,-23),new(-31,-22),new(-23,-10),new(-4,-9),new(14,-12),new(30,-13),new(46,-4));
        Road(3,new(-33,District.Lane(-33,false)),new(-44,-47),new(-55,-35),new(-53,-23));
        Road(3,new(27,District.Lane(27,false)),new(25,-43),new(27,-22),new(25,-12),new(23,-2),new(22,9),new(26,15),new(25,24),new(24,41),new(25,52),new(25,70),new(26,81),new(25,District.Lane(25,true)));
        Road(3.4f,new(-16,-9),new(-13,3),new(-14,16),new(-11,30),new(-13,43),new(-18,55),new(-15,69),new(-16,81),new(-15,District.Lane(-15,true)));
        Road(3,new(-83,District.Lane(-83,false)),new(-101,-32),new(-89,-14),new(-82,16));
        Road(3,new(-68,15),new(-69,27),new(-65,42),new(-68,60),new(-70,83),new(-76,District.Lane(-76,true)));
        Road(2.8f,new(44,-5),new(42,5),new(43,14),new(44,26),new(44,40));
        Road(2.6f,new(44,30),new(46,30));
        Road(2.8f,new(16,14),new(16,23.5f));
        Road(3.4f,new(64,-4),new(71,-7),new(80,-7),new(91,-8),new(99,-7));
        Road(3,new(64,-4),new(67,4),new(67,16),new(67,30),new(68,40),new(81,41),new(92,39),new(108,40));
        Road(3.5f,new(64,14),new(72,16),new(81,16),new(92,16),new(109,16));
        Road(3,new(64,30),new(67,30));
        Road(3,new(91,-8),new(90,4),new(92,16),new(92,28),new(92,39));
        Road(3,new(80,35),new(80,41));
        float[] entrances=[15,14,14,40,41,40,40,-10,-11,42,40,41,16,16,40,41,19,-7];
        for(int i=0;i<District.Lots.Length;i++){
            Lot lot=District.Lots[i];
            float x=lot.MidX,z=i<entrances.Length?entrances[i]:District.Lane(x,lot.North);
            Road(2.6f,new(x,lot.DoorZ),new(x,z));
        }
        return [..paths];
    }
    public static bool Near(float x,float z,float r){
        foreach(var path in Paths){
            float d=path.Width/2+r+.1f;
            foreach(var p in path.Points)if(P.DistanceSquared(p,new(x,z))<d*d)return true;
        }
        return false;
    }
}
