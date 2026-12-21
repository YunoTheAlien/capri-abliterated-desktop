namespace BlockPlacer.Gameplay;

public sealed partial class RiverProfile
{
    public bool Relief=>relief;
    public readonly record struct SurfaceColumn(int Top,int Lava=0,bool Bare=false,bool Volcanic=false);

    // The same ridges and vent sites drive the deeper chambers. Keep the
    // established river and its entire floodplain, including the spawn.
    public SurfaceColumn Landform(int x,int z){
        int ground=Lowland(x,z);
        if(!relief)return new(ground);
        var reach=Section(z);
        double away=Math.Clamp((Math.Abs(x-reach.Centre)-reach.Width-40)/80,0,1);
        if(away==0)return new(ground);
        double rise=Uplift(x,z,away);
        // Softer material cuts into the flanks between resistant rock beds.
        double fold=GroveNoise(x/90d,z/90d,6103);
        double runoff=Math.Abs(GroveNoise((x+fold*15)/140d,z/140d,6107));
        double range=rise*(95+fold*14)*(.64+.36*Math.Min(1,runoff*5));
        double bench=range%9;
        double height=range-bench+bench*Math.Pow(bench/9,3);
        double bluff=Math.Max(0,GroveNoise(x/220d,z/220d,6104)-.4);
        height+=away*Math.Floor(bluff*8)*5;
        int top=Math.Min(150,ground+(int)Math.Round(height));
        var vent=VentAt(x,z);
        if(vent.Strength>0){
            // Blend into the surrounding slopes, then carve the bowl out of
            // the cone. The lava level stays horizontal within a given rim.
            double rim=Sea+vent.Height*Math.Pow(1-12/vent.Radius,1.2);
            double cone=Sea+vent.Height*Math.Pow(vent.Strength,1.2);
            if(vent.Distance<12 && away>=.9){
                int floor=(int)Math.Floor(rim-12+Math.Max(0,vent.Distance)*.85);
                return new(floor,(int)Math.Floor(rim-5),true,true);
            }
            double blend=Math.Clamp((vent.Strength-.25)*2,0,1);
            cone=Math.Max(cone,top*(1-blend)+cone*blend);
            top=(int)Math.Round(top+(cone-top)*away);
            if(vent.Strength>.28 && top>Sea+4)return new(top,0,true,true);
        }
        return new(top);
    }
}

public sealed partial class Valley
{
    public readonly record struct RockShelf(int Roof,int Turf,int Vines,bool Pillar,int Foot);
    // Each irregular cap and its buttresses share a site. Evaluate the same
    // site across region borders, including the cells used by nearby trees.
    static void Shelves(RiverProfile p,int left,int near,Action<int,int,RockShelf> write){
        const int step=160;
        for(int i=(int)Math.Floor((left-3d)/step);i<=(int)Math.Floor((left+18d)/step);i++)
        for(int j=(int)Math.Floor((near-3d)/step);j<=(int)Math.Floor((near+18d)/step);j++){
            if(p.Hash(i,0,j,6250)>.74)continue;
            int cx=(int)((long)i*step)+38+(int)(84*p.Hash(i,0,j,6251));
            int cz=(int)((long)j*step)+38+(int)(84*p.Hash(i,0,j,6252));
            if(cx<left-34 || cx>left+49 || cz<near-26 || cz>near+41)continue;
            var reach=p.Section(cz);
            if(Math.Abs(cx-reach.Centre)-reach.Width<86)continue;
            var centre=p.Landform(cx,cz);
            if(centre.Volcanic || centre.Top<=RiverProfile.Sea || centre.Top>=RiverProfile.Snow-2 ||
                p.SurfaceBiome(cx,cz,centre.Top,p.Heat(cx,cz)).Kind==TerrainKind.Desert)continue;
            int level=centre.Top+19+(int)(5*p.Hash(i,0,j,6253));
            double wide=18+9*p.Hash(i,0,j,6254),deep=13+6*p.Hash(i,0,j,6255);
            for(int x=left-2;x<left+18;x++)for(int z=near-2;z<near+18;z++){
                double dx=(x-cx)/wide,dz=(z-cz)/deep;
                double grain=p.GroveNoise(x/11d,z/11d,6256);
                double edge=1-dx*dx-dz*dz+grain*.24;
                if(edge<0)continue;
                double first=Math.Sqrt((dx+.36)*(dx+.36)+(dz-.12)*(dz-.12));
                double second=Math.Sqrt((dx-.42)*(dx-.42)+(dz+.24)*(dz+.24));
                double buttress=Math.Max(0,1-Math.Min(first,second)*2+grain*.19);
                bool post=buttress>.58;
                int top=level+(int)Math.Floor(edge*2+grain*.7);
                int roof=top-2-(int)(edge*1.8+buttress*buttress*20);
                int drop=p.Hash(x,top,z,6257)<.10+.09*grain?2+(int)(p.Hash(x,0,z,6258)*6):0;
                int foot=(int)Math.Max(0,(buttress-.24)*17+grain);
                write(x,z,new(roof,top,drop,post,foot));
            }
        }
    }
    // One horizontal map per loaded chunk column, shared by all vertical
    // slices. Two cells for trees and a third for their slope tests.
    sealed class ReliefMap
    {
        const int Width=22;
        readonly RiverProfile.SurfaceColumn[] columns=new RiverProfile.SurfaceColumn[Width*Width];
        RockShelf[]? shelves;
        readonly int x0,z0;
        public readonly int Cap;
        public RiverProfile.SurfaceColumn At(int x,int z)=>columns[(z-z0)*Width+x-x0];
        public RockShelf Shelf(int x,int z)=>shelves?[(z-z0)*Width+x-x0]??default;
        public ReliefMap(RiverProfile profile,int left,int near){
            x0=left-3;z0=near-3;
            int max=0;
            for(int i=0;i<columns.Length;i++){
                var col=profile.Landform(x0+i%Width,z0+i/Width);
                columns[i]=col;
                max=Math.Max(max,Math.Max(col.Top,col.Lava));
            }
            Shelves(profile,left,near,(x,z,cap)=>{
                int index=(z-z0)*Width+x-x0;
                var floor=columns[index];
                if(floor.Volcanic || floor.Top>=cap.Turf)return;
                (shelves??=new RockShelf[Width*Width])[index]=cap;
                max=Math.Max(max,cap.Turf);
            });
            Cap=Math.Max(48,(max+12+15)&~15);
            for(int j=1;j<Width-1;j++)for(int i=1;i<Width-1;i++){
                int n=j*Width+i;
                var c=columns[n];
                if(c.Bare || c.Top<=RiverProfile.Sea+2)continue;
                int low=Math.Min(Math.Min(columns[n-1].Top,columns[n+1].Top),
                                 Math.Min(columns[n-Width].Top,columns[n+Width].Top));
                if(c.Top-low>=2)columns[n]=c with {Bare=true};
            }
        }
    }
    readonly Dictionary<(int X,int Z),ReliefMap> landforms=[];
    ReliefMap MapAt(int x,int z){
        var key=(x>>4,z>>4);
        if(!landforms.TryGetValue(key,out var map))
            landforms[key]=map=new(Profile,x&~15,z&~15);
        return map;
    }
    int SurfaceCap(int x,int z)=>Relief?MapAt(x,z).Cap:48;
    public bool ConeAt(int x,int z)=>Relief && MapAt(x,z).At(x,z).Volcanic;
    public RockShelf ShelfAt(int x,int z)=>Relief?MapAt(x,z).Shelf(x,z):default;
}
