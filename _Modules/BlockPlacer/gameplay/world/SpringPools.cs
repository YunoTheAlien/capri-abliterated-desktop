using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public sealed class Spring(int x,int distance,int bend){
        public int X=>x;
        public int Distance=>distance;
        public int Bend=>bend;
        public int Mouth {get;internal set;}
        public int Tiers {get;internal set;}
        public int Crest {get;internal set;}
        // Each group fits a small patch. Cache the outline so terrain,
        // lighting and maps all see the same lips across chunk seams.
        internal readonly int[,] Levels=new int[40,43];
        internal readonly bool[,] Channels=new bool[40,43];
        readonly bool[,] connected=new bool[40,43];
        internal int Level(int u,int v)=>u is >0 and <40 && Math.Abs(v)<=21?Levels[u,v+21]:0;
        internal bool Channel(int u,int v)=>u<40 && Math.Abs(v)<=21 && Channels[Math.Max(u,0),v+21];
        internal bool Wet(int u,int v)=>u<40 && Math.Abs(v)<=21 && connected[Math.Max(u,0),v+21];

        // Trace upstream once. Rock islands cut off by a scalloped rim
        // stay dry, even if one column would fit a pocket of water.
        internal void Fill(int start=0){
            var pending=new Queue<(int,int)>();
            void Visit(int a,int b,int source,bool spill){
                if(a<0 || a>=40 || Math.Abs(b)>21 || Wet(a,b))return;
                int h=Level(a,b);
                if(h<source || h>source && !(spill && Channel(a,b)))return;
                if(!Channel(a,b) && (h==0 || Level(a-1,b)<h || Level(a+1,b)<h ||
                    Level(a,b-1)<h || Level(a,b+1)<h))return;
                connected[a,b+21]=true;
                pending.Enqueue((a,b));
            }
            Visit(start,Mouth,Level(start,Mouth),false);
            while(pending.TryDequeue(out var point)){
                var (a,b)=point;
                int h=Level(a,b);
                Visit(a+1,b,h,Channel(a,b));Visit(a-1,b,h,false);
                Visit(a,b+1,h,false);Visit(a,b-1,h,false);
            }
        }
    }

    void ShapeSpring(Spring spring,int? reach){
        // Stamp warped lobes into the mineral shelf. An outlet runs from
        // the receiving pool to the centre of the higher pool, cutting a
        // local notch wherever it crosses that pool's irregular front.
        void Lobe(int u,int v,double width,double span,int rise){
            for(int a=1;a<=36;a++)
            for(int b=-19;b<=19;b++){
                double drift=Profile.GroveNoise(a/6d,b/8d,spring.Distance);
                double grain=Profile.GroveNoise(a/3d,b/4d,spring.Distance+17);
                double dx=(a-u+1.55*drift)/width,dz=(b-v+1.1*grain)/span;
                if(dx*dx+dz*dz<1+.15*grain)
                    spring.Levels[a,21+b*spring.Bend]=rise;
            }
        }
        void Feed(int from,int centre,int row,int width,int lower,int upper){
            for(int b=row;b<row+width;b++){
                int z=21+b*spring.Bend;
                int h=lower;
                // Stamp one continuous sill. A warped outline can otherwise
                // dip back below the lip and strand the upper bowl.
                for(int a=from;a<=centre;a++){
                    if(a==centre || a>from && spring.Levels[a,z]>=upper)h=upper;
                    spring.Levels[a,z]=h;
                    spring.Channels[a,z]=true;
                }
            }
            if(from==0)spring.Mouth=row*spring.Bend;
            spring.Tiers++;
        }
        if(reach==null){
            // A volcanic spring ends in a closed lower bowl. Keep its
            // outlet inside the mineral rim, facing the lava shore.
            double size=Profile.Hash(spring.X,0,spring.Distance,2951);
            int rise=size<.5?3:4;
            Lobe(6,0,4.8,4.5+size*2,1);
            Lobe(9,3,3.8,3.5,1);
            Lobe(12,-2,4.6,3.5+size,rise);
            Feed(6,12,-1,2,1,rise);
            if(size<.5){
                Lobe(16,1,3.5,3,4);
                Feed(11,16,0,1,3,4);
            }
        }else if(reach==2){
            // A shallow apron wraps around one shoulder of a higher basin.
            Lobe(8,1,9,14,1);Lobe(15,8,8,6,1);
            Lobe(19,-5,8,8,4);Lobe(24,-2,6,5,4);
            Feed(0,8,3,4,0,1);Feed(7,19,-5,2,1,4);
            spring.Crest=19;
        }else if(reach==4){
            // A winding run with a long middle shelf and a narrow crown.
            Lobe(5,5,6,7,2);Lobe(11,1,6,10,3);
            Lobe(19,-6,8,7,6);Lobe(23,-4,5,9,6);
            Lobe(29,1,5,6,8);
            Feed(0,5,6,2,0,2);Feed(4,11,2,3,2,3);Feed(10,19,-4,1,3,6);Feed(21,29,0,2,6,8);
            spring.Crest=29;
        }else{
            // Two springs at different heights feed opposite ends of a
            // common low pool. Leave a dry rock tongue between the heads.
            Lobe(7,0,8,14,1);Lobe(12,-3,6,8,1);
            Lobe(17,9,7,6,3);Lobe(22,10,6,4,3);
            Lobe(20,-7,9,9,5);
            Feed(0,7,-1,3,0,1);Feed(6,17,8,2,1,3);Feed(8,20,-7,3,1,5);
            spring.Crest=20;
        }
    }

    // Fit a bank of rimstone pools into a long reach, past the previous
    // plunge and before the next lip. X is fixed in world space so both
    // sides of a region boundary agree on the same curved rim.
    void PlaceSprings(Passage[] route,Fall[] falls){
        for(int n=1;n<falls.Length;n++){
            int i=falls[n].Reach;
            if(i is not (2 or 4 or 6))continue;
            int length=falls[n].Lip-falls[n-1].Lip;
            int mid=falls[n-1].Lip+length/2;
            int edge=int.MinValue;
            for(int d=mid-19;d<=mid+19;d++)edge=Math.Max(edge,route[d].X+route[d].Bank);
            var spring=new Spring(edge+2,mid,Profile.Hash(i,0,0,2861)<.5?-1:1);
            ShapeSpring(spring,i);
            spring.Fill();
            for(int d=mid-30;d<=mid+30;d++){
                var p=route[d];
                double open=Math.Clamp((30-Math.Abs(d-mid))/10d,0,1);
                int extra=Math.Max(0,spring.X+42-p.X-p.Radius);
                route[d]=p with {Pools=spring,Radius=p.Radius+(int)(extra*open)};
            }
        }
    }

    Shelf SpringShelf(Passage p,Spring spring,int x,int d,int ground,double grain){
        int u=x-spring.X,v=d-spring.Distance;
        int y=p.Stream;
        int level=spring.Level(u,v);
        bool notch=spring.Channel(u,v);
        int upstream=notch && spring.Wet(u+1,v)?spring.Level(u+1,v):level;
        int surface=y+level;
        bool wet=spring.Wet(u,v);
        int bed;
        if(wet)bed=surface-(level>0 && grain>.05?2:1);
        else if(level>0)bed=surface;
        else{
            // Feather the surrounding rock back into the regional profile.
            double apron=Math.Clamp(Math.Min(26-Math.Abs(v),Math.Min(u+9,41-u))/6d,0,1);
            double terrace=y+Math.Clamp(u,0,spring.Crest)*.21+grain*1.3;
            bed=ground+(int)Math.Round((terrace-ground)*apron);
            if(u<3 && Math.Abs(v-spring.Mouth)<=5)bed=Math.Max(y,bed);
        }
        int roof=Math.Max(bed+8,y+17+(int)(10*Math.Clamp((25-Math.Abs(v))/10d,0,1)+5*grain));
        bool mineral=level>0 || notch;
        Tile soil=mineral?GrottoStone:GlowingBank(x,p.Z,d)?GlowSoil:Grass;
        return new(bed,roof,bed-y,wet,soil){Surface=surface,WaterTop=y+Math.Max(level,upstream),Mineral=mineral};
    }
}
