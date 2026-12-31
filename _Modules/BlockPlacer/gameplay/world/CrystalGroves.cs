using System.Numerics;
using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public static bool CosmicFood(Tile t)=>t is >=CrystalApple and <=CrystalCarrot or CosmicMushroom;
    public static bool CosmicStarter(Tile t)=>t is >=StarPip and <=StarSpores;
    public static bool CosmicPlant(Tile t)=>CosmicFood(t) || t is >=Starcap and <=PrismCluster or BareStarAppleBush or BareStarBerryBush;
    public const int GroveDepth=500;
    public const int GroveRoof=RiverProfile.Sea-GroveDepth;
    public const int GroveLake=GroveRoof-46;
    // Independent horizontal and vertical noise scales for the Basin.
    // A broad density field opens halls. A winding river keeps a route
    // between them even where the field pinches down to a tunnel.
    const double Width=200,Height=100,Cutoff=.62;
    const int BottomOfGrove=GroveLake-9;
    double RiverAxis(int z)=>28*Profile.GroveNoise(z/168d,0,3191);
    (int Bed,int Roof) Chamber(int x,int z)=>Chamber(x,z,out _,out _);
    (int Bed,int Roof) Chamber(int x,int z,out double heat,out TerrainRegion region){
        heat=0;region=default;
        double moss=Profile.Glow(x,z),stone=Profile.Glow(z+351,x-713);
        double warp=Profile.GroveNoise(x/59d,z/59d,92);
        double a=(x+16*warp)/Width,b=(z+12*stone)/Width;
        double density=.55+.46*Profile.GroveNoise(a,b,6281)+.18*Profile.GroveNoise(a*2.6,b*2.6,1023);
        double river=Math.Abs(x-RiverAxis(z));
        double bank=Math.Max(0,1-river/28);
        double stream=Math.Abs(Profile.GroveNoise(a*1.25,b*1.25,852));
        double link=Math.Max(0,1-stream*6);
        double lookout=Math.Max(0,1-Math.Sqrt((double)x*x+(double)z*z)/84);
        double open=Math.Max(density-Cutoff,Math.Max(.25*bank,.19*link));
        open=Math.Max(open,lookout*.9-.07);
        double well=CrystalZone?WellDistance(x,z):double.PositiveInfinity;
        open=Math.Max(open,.91-well/80);
        // Wide vaults give way to halls and low, folded shelves.
        // Keep both the river and the cross-links open under the shelves.
        double blend=1-Gallery(x,z);
        double rock=blend*Profile.GroveNoise(a*.84,b*.84,7314);
        double shelf=Math.Max(0,-rock);
        open=Math.Max(open,.13*blend+.29*rock+.52*(density-Cutoff));
        if(open<=0)return (0,0);
        int bed=GroveLake+2+(int)Math.Round(3*moss+2*warp+2*stone);
        double ridge=Math.Max(0,1-Math.Sqrt((double)x*x+((double)z-24)*(z-24))/16);
        bed+=(int)Math.Round(9*ridge);
        // Ease the rock into marsh basins and dry ridges before the biome
        // changes its cover. A sharp step at a climate threshold reads tiled.
        double moisture=Profile.Wet(x,z);
        double marsh=Math.Clamp((moisture-.16)*1.8,0,1);
        double dune=Math.Clamp((Profile.Heat(x,z)-.1)*2,0,1)*Math.Clamp(-moisture*3,0,1);
        bed+=(int)Math.Round((shelf*5+blend*(dune*(2+warp*2)-marsh*4))*(1-bank));
        if(river<2.7 && ridge<.25)bed=Math.Min(bed,GroveLake-1);
        if(well<24)bed=Math.Min(bed,GroveLake-1-(int)((24-well)*.22));
        region=RegionAt(x,z);
        heat=Thermal(x,z,region);
        // A projected mountain can meet the ceiling. Necks split around
        // freestanding columns, but the river and low passes stay connected.
        double pillar=Math.Max(0,Profile.GroveNoise(x/70d,z/70d,6104)-.52);
        double divide=blend*(1-bank)*(1-link)*Math.Max(region.Uplift,pillar*2.15);
        if(divide>.84)return (0,0);
        bed+=(int)Math.Round(16*divide*divide);
        if(region.Ocean && heat<=CoolEdge)bed-=(int)Math.Round(3*blend*(1-bank));
        if(heat>CoolEdge){
            double rim=Math.Clamp((heat-CoolEdge)/(HotEdge-CoolEdge),0,1);
            int lip=GroveLake+(int)Math.Round(2*Math.Sin(rim*Math.PI));
            int hollow=(int)Math.Round(6*(heat-HotEdge)/(1-HotEdge));
            bed=heat<HotEdge?Math.Max(bed,lip):bed-hollow-(region.Ocean?3:0);
        }
        bed=Math.Clamp(bed,BottomOfGrove,GroveLake+16);
        double span=Math.Min(.43,open*1.05)*(1-.68*shelf)*(1-divide*divide);
        int roof=Math.Clamp(bed+6+(int)(span*Height+stone*3),bed+4,GroveRoof);
        return (bed,roof);
    }

    void CarveGroves(ChunkData data,int x0,int y0,int z0){
        bool Own(int x,int z)=>x>=x0 && x<x0+16 && z>=z0 && z<z0+16;
        for(int z=z0;z<z0+16;z++)for(int x=x0;x<x0+16;x++){
            var (bed,roof)=Chamber(x,z,out double heat,out var region);
            if(GroveSpring(x,z) is {Mineral:true} spring){
                int start=Math.Min(bed-1,spring.Bed-2);
                for(int y=Math.Max(y0,start);y<=Math.Min(y0+15,roof+1);y++)
                    data.Put(x,y,z,y<=spring.Bed || y>=roof?GrottoStone:
                        spring.Wet && y<=spring.WaterTop?Water:Air);
                continue;
            }
            if(roof==0 || bed>y0+16 || roof+2<y0)continue;
            double r=Profile.Hash(x,bed,z,81471);
            bool hot=heat>=HotEdge;
            var site=hot?default:Understory(x,z,region.Surface,heat);
            Tile ground=hot?GrottoStone:site.Ground;
            Tile pool=hot?Lava:Water;
            Tile plant=hot || bed<GroveLake?Air:GroundCover(site,r,Profile.Glow(x+715,z+225));
            for(int y=Math.Max(y0,bed-1);y<=Math.Min(y0+15,roof+1);y++){
                Tile t=y==bed?ground:y<bed || y>=roof?GrottoStone:y<=GroveLake?pool:y==bed+1?plant:Air;
                data.Put(x,y,z,t);
            }
            double fall=Profile.Hash(x,roof,z,9458);
            double hanging=Profile.Glow(x-214,z+806);
            // Only pay for the wall probes at sparse, damp ceiling sites.
            bool Wall(int u,int v){
                var (floor,ceiling)=Chamber(u,v);
                return ceiling==0 || ceiling<roof-6 || floor>bed+6;
            }
            if(hanging>.19 && fall<.105*site.Light && roof-bed>11 &&
               (Wall(x-9,z) || Wall(x+9,z) || Wall(x,z-9) || Wall(x,z+9))){
                int n=Math.Min(roof-bed-4,3+(int)(hanging*10+fall*22));
                for(int i=1;i<=n;i++)data.Put(x,roof-i,z,Lightvine);
            }else if(fall<.02){
                int length=Math.Min(roof-bed-4,1+(int)(fall*85));
                for(int i=1;i<=length;i++)data.Put(x,roof-i,z,i==length && fall<.004?StarLeaves:GrottoStone);
            }
        }
        // Reach across borders without generating another chunk or scheduling
        // growth. A saved cut or placed block is applied after this pass.
        void Put(int x,int y,int z,Tile t){
            if(Own(x,z) && y>=y0 && y<y0+16 && !GroveSpring(x,z).Mineral)data.Put(x,y,z,t);
        }
        // Each jittered candidate belongs to the terrain, not to a room or a
        // loaded chunk. Regenerate the same shape on either side of a seam.
        const int step=12,reach=15;
        int sx=(int)Math.Floor((x0-reach)/(double)step),sz=(int)Math.Floor((z0-reach)/(double)step);
        for(int j=sz;j*step<z0+16+reach;j++)
        for(int i=sx;i*step<x0+16+reach;i++){
            int x=i*step+(int)(step*Profile.Hash(i,0,j,72));
            int z=j*step+(int)(step*Profile.Hash(i,0,j,930));
            if(x<x0-reach || z<z0-reach || x>=x0+16+reach || z>=z0+16+reach)continue;
            var (ground,roof)=Chamber(x,z,out double heat,out var region);
            if(heat>CoolEdge || GroveSpring(x,z).Mineral)continue;
            if((CrystalZone && WellDistance(x,z)<31) || roof-ground<12 || ground-9>=y0+16 || ground+30<y0 || ground<GroveLake)continue;
            // Leave the watercourse, the lookout and a path to the next gallery open.
            double axis=Math.Abs(x-RiverAxis(z));
            if(axis<5 || Math.Abs(x)<9 && Math.Abs(z-24)<10)continue;
            var rng=new Random(unchecked(x*374761393^z*668265263^Seed));
            double habitat=Profile.Glow(x/2+712,z/2-620);
            double wet=Profile.Glow(x-725,z+229);
            var site=Understory(x,z,region.Surface,heat);
            double chance=site.Kind switch{
                TerrainKind.Grove=>.62+.28*habitat,
                TerrainKind.Woodland=>.42+.5*site.Light,
                TerrainKind.Wetland=>.27+.54*site.Light,
                TerrainKind.Meadow=>.04+.24*site.Light,
                _=>.11+.44*site.Light
            };
            if(rng.NextDouble()>chance)continue;
            int h=roof-ground;
            if(h<18 || site.Kind is TerrainKind.Desert or TerrainKind.Snow ||
               site.Kind==TerrainKind.Grove && (habitat<-.28 || wet<-.53)){
                int n=rng.Next(3,7);
                for(int k=0;k<n;k++){
                    int a=x+rng.Next(-3,4),b=z+rng.Next(-3,4);
                    var (baseY,ceiling)=Chamber(a,b);
                    int height=Math.Min(ceiling-baseY-2,k==0?rng.Next(5,10):rng.Next(1,5));
                    if(ceiling==0 || height<1)continue;
                    for(int y=1;y<=height;y++)Put(a,baseY+y,b,y==height?PrismTip:PrismBase);
                }
                continue;
            }
            // On banks grow broad shelf caps in families at several ages.
            if(site.Kind is TerrainKind.Wetland or TerrainKind.Meadow || h<24 ||
               site.Kind==TerrainKind.Grove && (ground<=GroveLake+1 || wet>.24 || rng.Next(5)==0)){
                void Mushroom(int a,int b,int height,int radius){
                    var (baseY,ceiling)=Chamber(a,b);
                    int top=baseY+height;
                    if(baseY<GroveLake || ceiling==0 || top+radius>ceiling)return;
                    int lean=rng.Next(-1,2);
                    double width=.77+rng.NextDouble()*.4,curve=.27+rng.NextDouble()*.5;
                    for(int k=1;k<=height;k++){
                        int root=a+(k>height/2?lean:0);
                        Put(root,baseY+k,b,GlowStem);
                        if(k==height/2+1)Put(a,baseY+k,b,GlowStem);
                        if(radius>4 && k<height-1){
                            Put(root,baseY+k,b+1,GlowStem);Put(root+1,baseY+k,b,GlowStem);
                        }
                    }
                    for(int dx=-radius;dx<=radius;dx++)for(int dz=-radius;dz<=radius;dz++){
                        double d=Math.Sqrt(dx*dx+dz*dz/(width*width))+.55*Profile.Glow(a+dx,b+dz);
                        if(d>radius+.1)continue;
                        int lift=(int)Math.Round(curve*(radius-d*d/radius));
                        int u=a+dx+lean,v=b+dz;
                        if(d<=1)for(int k=top-1;k<top+lift;k++)Put(u,k,v,GlowStem);
                        Put(u,top+lift-1,v,d>radius-.86?GlowRim:GlowGills);
                        Put(u,top+lift,v,Profile.Hash(u,top,v,276)<.05?GlowRim:GlowCap);
                    }
                }
                int main=rng.Next(7,Math.Min(15,h-5));
                Mushroom(x,z,main,rng.Next(4,7));
                if(main>8)Mushroom(x-4,z+3,rng.Next(3,6),2);
                if(wet>.1)Mushroom(x+5,z-3,rng.Next(4,7),3);
                continue;
            }
            // The spine bends toward an opening. Branches fork at different
            // heights, with offset leaf fans and hanging growth at their edges.
            int high=Math.Min(h-6,rng.Next(12,23));
            bool trailing=Trailing(x,z,chance);
            double heading=rng.NextDouble()*Math.Tau;
            int trunkX=x,trunkZ=z;
            void Join(int a,int y,int b,int u,int v){
                Put(a,y,b,Starwood);Put(u,y,b,Starwood);Put(u,y,v,Starwood);
            }
            void Fan(int a,int y,int b,int radius){
                for(int dx=-radius;dx<=radius;dx++)for(int dz=-radius;dz<=radius;dz++){
                    int u=a+dx,v=b+dz;
                    if(!Own(u,v))continue;
                    double distance=Math.Sqrt(dx*dx+dz*dz)+Profile.Hash(u,y,v,813)*1.4+1.12*Profile.Glow(u+31,v);
                    if(distance>radius+.75)continue;
                    int top=y+(int)((radius+1-distance)*.64);
                    Put(u,top,v,StarLeaves);
                    if(distance>radius+.1 && Profile.Hash(u,y,v,731)<.52)continue;
                    Put(u,top-1,v,StarLeaves);
                    if(trailing && distance>radius-.55 && Profile.Hash(u,y,v,941)<.18){
                        int drop=2+(int)(Profile.Hash(v,y,u,611)*6);
                        for(int n=2;n<=drop;n++)Put(u,top-n,v,Lightvine);
                    }
                }
            }
            for(int k=1;k<=high;k++){
                int a=x+(int)Math.Round(Math.Cos(heading)*k*.19+1.35*Math.Sin(k*.32));
                int b=z+(int)Math.Round(Math.Sin(heading)*k*.16);
                Join(trunkX,ground+k,trunkZ,a,b);
                if(k<high*.76){
                    Join(trunkX+1,ground+k,trunkZ,a+1,b);Join(trunkX,ground+k,trunkZ+1,a,b+1);
                }
                trunkX=a;trunkZ=b;
                if(k>high*.34 && k<high-1 && (k%3==0 || k==high-2)){
                    double angle=heading+k*.82;
                    int len=rng.Next(3,6),u=a,v=b;
                    for(int n=1;n<=len;n++){
                        int ax=a+(int)Math.Round(n*Math.Cos(angle)),bz=b+(int)Math.Round(n*Math.Sin(angle));
                        int y=ground+k+n/2;
                        Join(u,y,v,ax,bz);
                        if(n%2==0)Put(u,y-1,v,Starwood);
                        u=ax;v=bz;
                    }
                    Fan(u,ground+k+len/2+1,v,rng.Next(2,5));
                }
            }
            Fan(trunkX,ground+high,trunkZ,rng.Next(3,6));
            for(int n=0;n<5;n++){
                double angle=heading+n*1.257;
                int a=x,b=z;
                for(int k=0;k<5;k++){
                    int u=x+(int)Math.Round(k*Math.Cos(angle)),v=z+(int)Math.Round(k*Math.Sin(angle));
                    int y=ground+Math.Max(1,4-k);
                    Join(a,y,b,u,v);
                    int low=Chamber(u,v).Bed;
                    for(int t=Math.Max(ground-4,low+1);t<y;t++)Put(u,t,v,Starwood);
                    a=u;b=v;
                }
            }
        }
    }

    // The shortcut visits the same editable terrain as digging. No new world
    // or inventory. Never clear a player's blocks to force a landing.
    public Vector3? GroveLanding(bool surface,ExplorerState other){
        var start=surface?Cell.At(Start()):new Cell(0,0,20);
        for(int r=0;r<=6;r++)for(int i=-r;i<=r;i++)for(int j=-r;j<=r;j++){
            if(Math.Max(Math.Abs(i),Math.Abs(j))!=r)continue;
            int x=start.X+i,z=start.Z+j;
            int y=surface?Profile.Surface(x,z):Chamber(x,z).Bed;
            var feet=new Cell(x,y+1,z);var head=new Cell(x,y+2,z);
            if(Block(x,y,z) is not (Grass or Dirt or GlowSoil) || Block(feet)!=Air || Block(head)!=Air ||
                other.Touches(feet) || other.Touches(head) || Animals.Occupied(feet) || Animals.Occupied(head))continue;
            return new Vector3(x+.5f,y+1,z+.5f);
        }
        return null;
    }
}

public sealed partial class ExplorerState
{
    public bool VisitGroves(Valley land,ExplorerState other){
        if(!land.CrystalZone || land.GroveLanding(Feet.Y<0,other) is not Vector3 at)return false;
        Feet=at;vertical=0;Yaw=Feet.Y<0?1.84f:0;Pitch=Feet.Y<0?-.14f:-.28f;
        return true;
    }
}
