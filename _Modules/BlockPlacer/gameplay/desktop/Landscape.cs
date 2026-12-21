using BlockPlacer.Gameplay;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Workshop;

sealed partial class LandView
{
    static readonly string[] pottery=["terracotta","white-terracotta","light-gray-terracotta","gray-terracotta",
        "black-terracotta","brown-terracotta","red-terracotta","orange-terracotta","yellow-terracotta",
        "lime-terracotta","green-terracotta","cyan-terracotta","light-blue-terracotta","blue-terracotta",
        "purple-terracotta","magenta-terracotta","pink-terracotta"];
    static string Pottery(Tile t)=>pottery[(int)t-(int)Terracotta];
    internal static string TerracottaName(Tile t){
        var key=Pottery(t).Replace('-',' ');
        return char.ToUpperInvariant(key[0])+key[1..];
    }
    readonly record struct Site(int X,int Z,int Top,TerrainKind Kind,double Moisture,double Patch,double Bank,bool Steep);
    Site Sample(int x,int z){
        var profile=land.Profile;
        int top=profile.Surface(x,z);
        var section=profile.Section(z);
        double bank=Math.Abs(x-section.Centre)-section.Width;
        bool steep=Math.Abs(profile.Surface(x-1,z)-profile.Surface(x+1,z))>=2 ||
            Math.Abs(profile.Surface(x,z-1)-profile.Surface(x,z+1))>=2;
        double heat=profile.Heat(x,z),moisture=profile.Wet(x,z);
        var kind=profile.SurfaceBiome(x,z,top,heat).Kind;
        if(land.ForestEdges && land.VariedForest && !land.CrystalZone && !land.Flat && top>RiverProfile.Sea &&
            kind is TerrainKind.Woodland or TerrainKind.Wetland or TerrainKind.Meadow)
            kind=Forest.Fringe(profile,x,z,heat,moisture).Kind;
        return new(x,z,top,kind,moisture,
            profile.GroveNoise(x*.087,z*.087,9745)*.72+profile.GroveNoise(x*.23,z*.23,9746)*.28,bank,steep);
    }
    // No position relative to a mesh origin participates in the site choice.
    // Leave placed blocks and worn stone alone, even in the middle of a patch.
    string? SurfaceFace(Site site,Cell at,Tile tile,Tile above,int side){
        int depth=site.Top-at.Y;
        if(depth<0 || depth>7 || land.Edited(at))return null;
        var patch=site.Patch;
        if(tile==Stone && land.ConeAt(at.X,at.Z))
            return side==0 && patch>.18?"grove-shale":"grove-basalt";
        if(tile==Stone && land.Relief && site.Steep && at.Y>=RiverProfile.Snow){
            double seam=at.Y+land.Profile.GroveNoise(at.X/60d,at.Z/60d,6190)*4;
            return (int)Math.Floor(seam)%11 is 0 or 1?"pale-limestone":"limestone";
        }
        bool woods=site.Kind==TerrainKind.Woodland;
        bool damp=site.Kind==TerrainKind.Wetland || site.Bank is >=-2 and <=4;
        if(tile==Snow && side==0)return site.Steep || patch<-.15?"dense-snow":patch>.16?"powder-snow":null;
        if(tile==Dirt && (Forest.Trunk(above) || above is Log or Birch))return "rooted-dirt";
        if(damp && site.Top<=RiverProfile.Sea+2 && !site.Steep && site.Kind!=TerrainKind.Desert){
            if(tile==Sand && depth==0 && site.Bank>=-2 && patch>-.12)return "mud";
            if(tile==Dirt && depth<=2 && patch>-.12)return "packed-mud";
            if(tile==Grass && patch>.24)return side==0?"mud":"packed-mud";
        }
        if(woods || site.Kind==TerrainKind.Wetland){
            if(tile==Tuft && (woods || patch>.04))return "fern";
            if(tile==Grass && patch<-.12 && !site.Steep)return "moss-block";
            if(tile==Grass && woods && patch>.14)return side==0?"podzol-top":"coarse-dirt";
            if(tile==Dirt && depth<=2){
                if(depth==1 && land.Block(at.X,at.Y+1,at.Z)==Dirt && Forest.Trunk(land.Block(at.X,at.Y+2,at.Z)))return "rooted-dirt";
                if(site.Steep || patch>.14)return "coarse-dirt";
            }
        }
        if(site.Kind==TerrainKind.Desert){
            if(tile==Sand && depth>=2)return "sandstone";
            if(tile==Sand && patch>.15)return "red-sand";
            if(tile==Sand && patch<-.32 && !site.Steep)return "chalk-dust";
            if(tile==Stone)return patch>.18?"sandy-jadestone":"pale-limestone";
        }
        return null;
    }
    internal string? GroundFace(Cell at,int side){
        var tile=land.Block(at);
        return SurfaceFace(Sample(at.X,at.Z),at,tile,land.Block(at+new Cell(0,1,0)),side);
    }
    internal string? UnderFace(Cell at,Tile t,int side,bool hot,TerrainKind kind,Tile above){
        if(land.Edited(at))return null;
        var (x,y,z)=at;
        double patch=land.Profile.GroveNoise(x*.096,z*.096,9354);
        if(hot){
            if(t==Coal)return "grove-coal-crust";
            if(t==GrottoStone && y<Valley.GroveLake+10 && patch>.30)return "underworld-red-rock";
            if(t==GrottoStone && y<=Valley.GroveLake+2 && patch<-.29)return "grove-cinder-vein";
        }else if(t==ClayBank && above!=Air && !Valley.Pool(above))return "underworld-soil";
        else if(t==ClayBank && land.WaterColour(x,z)!=PoolColour.Amber && y<=Valley.GroveLake+2 ||
                t==GrottoStone && kind==TerrainKind.Desert && y<=Valley.GroveLake+1 && above==Water)
            return patch>.13?side==0?"underworld-veined-sand-top":"underworld-veined-sand-side":"underworld-sand";
        return null;
    }
    internal string PlotFace(Cell at,Tile soil,int side){
        if(soil is GlowSoil or UnderworldFarmland)
            return side switch{0=>"underworld-farmland-top",1=>"underworld-farmland-soil",_=>"underworld-farmland-side"};
        return side!=0?"loam":land.WetPlot(at)?"farmland-moist":"farmland";
    }
    (Cell At,string Name)? digging;
    internal bool DigFace(Cell at,Tile source,double progress){
        (Cell At,string Name)? next=source is Sand or Gravel && progress>=0 && progress<1
            ?(at,"suspicious-"+(source==Sand?"sand-":"gravel-")+(int)(progress*4)):null;
        if(next==digging)return false;
        if(digging is {} old)invalid.Add(old.At.Region);
        if(next!=null)invalid.Add(at.Region);
        digging=next;return true;
    }
    sealed partial class Batch
    {
        public void Fern(int x,int y,int z){
            var tones=PlantRamp("fern");
            void Box(string c,int u,int h,int v,int w,int height,int d)=>Part(x,y,z,c,u,h,v,w,height,d);
            Box(tones[0],15,0,15,2,14,2);
            for(int i=0;i<4;i++)for(int j=0;j<4;j++){
                int a=i%2==0?1:0,b=1-a,sign=i<2?-1:1;
                int n=sign*(3+3*j),y0=5+3*j-(j==3?3:0)+(i%2)*2;
                int width=4-j;
                Box(tones[Math.Min(j+1,tones.Length-1)],16+a*n-2*a-width*b,y0,
                    16+b*n-2*b-width*a,a*4+b*width*2,3,b*4+a*width*2);
            }
        }
        public void Vessel(Tile t,int x,int y,int z,int amount){
            bool iron=t==Cauldron;
            int tall=t==RainBarrel?30:iron?24:19;
            int margin=t==StandingBucket?6:2;
            string rim=iron?"#747E85":"#5E524C",wall=iron?"#474D59":"yard/oak/bark";
            void Board(string c,int u,int h,int v,int w,int height,int d)=>Part(x,y,z,c,u,h,v,w,height,d);
            int span=32-2*margin;
            Board(iron?"#292D34":"#564438",margin,0,margin,span,3,span);
            void Ring(string c,int y0,int h,int m){
                int s=32-2*m;
                foreach(int k in new[]{m,30-m}){
                    Board(c,m,y0,k,s,h,2);Board(c,k,y0,m+2,2,h,s-4);
                }
            }
            Ring(wall,3,tall-4,margin);Ring(rim,3,2,margin-1);Ring(rim,tall-2,2,margin-1);
            if(t==RainBarrel)Ring("#7B6960",14,2,margin-1);
            if(t==StandingBucket){
                foreach(int u in new[]{4,26})Board("#958F83",u,14,15,2,12,2);
                Board("#958F83",4,26,15,24,2,2);Board("#825233",11,25,14,10,4,4);
            }
            if(iron)foreach(int k in new[]{0,29}){
                Board("#697381",k,14,11,3,3,10);
                Board("#697381",11,14,k,10,3,3);
            }
            if(amount>0)Board("sky-still",margin+2,3+(tall-6)*amount/Valley.RainCapacity(t),margin+2,span-4,1,span-4);
        }
    }
}
