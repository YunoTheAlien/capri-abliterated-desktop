namespace BlockPlacer.Gameplay;

public sealed partial class RiverProfile
{
    public bool Relief=>relief;
    public bool CliffWeathering {get;internal set;}=true;
    public bool WeatherCliffs=>Eroded && MountainWindows && CoastalSpires && WaterfallValleys &&
        StackedSpans && WeatheredRanges && CliffWeathering;
    public bool LimestoneBed(int x,int y,int z){
        if(!Eroded)return (int)Math.Floor(y+GroveNoise(x/60d,z/60d,6190)*4)%11 is 0 or 1;
        // Intersect a broad deposit with shorter, dipping lenses. Vary both
        // axes with height so neither face of a cliff gets horizontal stripes.
        double bed=GroveNoise(x/38d+y/21d,z/44d-y/19d,6190);
        if(bed<.08)return false;
        double lens=GroveNoise(x/14d-y/8d,z/17d+y/11d,6191);
        if(!WeatherCliffs)return bed+.72*lens>.82;
        // Mineral-rich pockets retain their outcrops. Thin the repetitive
        // pale seams between them without changing the rock or its drops.
        double deposit=GroveNoise(x/111d+y/73d,z/97d-y/89d,6510);
        return bed+.72*lens>1.04-.19*deposit;
    }
    public readonly record struct SurfaceColumn(int Top,int Lava=0,bool Bare=false,bool Volcanic=false,int Bed=0,int Roof=0,bool Verge=false,int WaterY=0,int CoveRoof=0,
        int SpanBase=0,int SpanTop=0);

    // The same ridges and vent sites drive the deeper chambers. Keep the
    // established river and its entire floodplain, including the spawn.
    public SurfaceColumn Landform(int x,int z){
        var rock=Uncut(x,z);
        if(!Eroded || !MountainWindows)return rock;
        if(CoastalSpires)rock=ShoreRock(x,z,rock);
        rock=CarveFalls(x,z,OpenPass(x,z,rock));
        if(!WeatheredRanges || !StackedSpans || !WaterfallValleys || !CoastalSpires ||
            rock.Volcanic || rock.Top<Sea+9 || rock.Roof>0 || rock.WaterY>0 || rock.CoveRoof>0)return rock;
        return Fracture(x,z,rock);
    }

    SurfaceColumn Fracture(int x,int z,SurfaceColumn rock){
        // Follow the existing mountain belts across district boundaries.
        // Leave the starting floodplain and already generated crossings clear.
        double lift=Uplift(x,z,Math.Clamp((Math.Abs((double)x-64)-150)/115,0,1));
        if(lift<.12)return rock;
        double stress=GroveNoise(x/410d,z/410d,6501);
        double pressure=Math.Clamp((lift-.12)*3,0,1)*Math.Clamp((stress+.16)*2,0,1);
        if(pressure<=0)return rock;
        if(MountainPass(x>>9,z>>9) is {} pass)
            pressure*=Math.Clamp((Math.Max(Math.Abs(x-pass.X),Math.Abs(z-pass.Z))-82)/22d,0,1);
        if(SpringAt(x>>9,z>>9) is {} spring)
            pressure*=Math.Clamp((Math.Max(Math.Abs(x-spring.X),Math.Abs(z-spring.Z))-94)/13d,0,1);
        if(CoastalSite(x>>9,z>>9) is {} coast)
            pressure*=Math.Clamp((Math.Max(Math.Abs(x-coast.X),Math.Abs(z-coast.Z))-50)/22d,0,1);
        if(pressure<=0 || VentAt(x,z).Strength>0)return rock;
        double fold=GroveNoise(x/75d,z/75d,6502),chip=GroveNoise(x/12d,z/12d,6503);
        double a=x+fold*8+chip,b=z-fold*6;
        double spine=GroveNoise(a/64,b/64,6504);
        double breaks=Math.Abs(GroveNoise(a/32,b/32,6505));
        double density=Math.Clamp(.53+.95*spine+.24*fold-.4*breaks,0,1);
        double rise=pressure*density*density*(3-2*density)*(66+chip*7);
        int top=rock.Top+(int)Math.Round(rise*Math.Clamp((152-rock.Top)/72d,0,1));
        // Dissolution follows a separate dipping bed. Intersections with
        // harder seams leave irregular pillars and connected upper shelves.
        double soft=GroveNoise(a/49,b/49,6506)+.18*chip-.23*breaks;
        double gap=pressure*Math.Clamp(.98+1.18*soft,0,1);
        int bed=Sea+13+(int)Math.Round(lift*12+fold*5+chip);
        int roof=bed+(int)Math.Round(gap*(49+13*fold+chip*4));
        if(roof-bed<3 || top<bed+6)return rock with{Top=top};
        if(roof>top-5){
            // When the upper bed fails, fractured material remains on the
            // lower slope, with more debris on the resistant side.
            int talus=(int)Math.Round((top-bed)*(.18+.14*fold+.08*chip)*(1-.65*gap));
            return rock with{Top=bed+Math.Max(0,talus)};
        }
        double saturation=GroveNoise(x/48d,z/48d,6508);
        if(roof>bed+9 && saturation>.62){
            double joint=GroveNoise(x/8d,z/8d,6509);
            int water=saturation+joint*.54>1.34?roof-1:bed;
            return rock with{Top=top,Bed=bed-1,Roof=roof,WaterY=water};
        }
        return rock with{Top=top,Bed=bed,Roof=roof,Verge=true};
    }
    SurfaceColumn Uncut(int x,int z){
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
        if(RegionalTerrain){
            // Retain occasional resistant beds with irregular thickness.
            double stratum=range/(8+2*fold)+.32*GroveNoise(x/42d,z/48d,6105);
            double step=stratum-Math.Floor(stratum);
            height=Math.Max(0,range-4*step*(1-step)*Math.Max(0,1.5+fold))+away*bluff*36;
        }
        int top=Math.Min(150,ground+(int)Math.Round(height));
        var vent=VentAt(x,z);
        if(vent.Strength>0){
            // Blend into the surrounding slopes, then carve the bowl out of
            // the cone. The lava level stays horizontal within a given rim.
            double rim=Sea+vent.Height*Math.Pow(1-12/vent.Radius,1.2);
            double cone=Sea+vent.Height*Math.Pow(vent.Strength,1.2);
            double lip=RegionalTerrain?12+2.1*GroveNoise(x/28d,z/28d,6118)+1.15*GroveNoise(x/9d,z/9d,6119):12;
            if(vent.Distance<lip && away>=.9){
                int floor=(int)Math.Floor(rim-12+Math.Max(0,vent.Distance)*.85*12/lip);
                return new(floor,(int)Math.Floor(rim-5),true,true);
            }
            if(RegionalTerrain)
                cone+=vent.Strength*(4*GroveNoise(x/42d,z/42d,6120)+1.5*GroveNoise(x/11d,z/11d,6121));
            if(RegionalTerrain && vent.Strength<.5){
                // Weathered shoulders below the bare summit.
                double spur=GroveNoise(x/97d,z/97d,6116)+.16*GroveNoise(x/26d,z/26d,6117);
                double ring=Math.Max(0,1-Math.Abs(vent.Strength-.22)*4);
                cone+=Math.Max(0,spur-.22)*36*ring*ring;
            }
            double blend=Math.Clamp((vent.Strength-.25)*2,0,1);
            cone=Math.Max(cone,top*(1-blend)+cone*blend);
            top=(int)Math.Round(top+(cone-top)*away);
            if(Fields?top>Sea && BurnZone(x,z,vent):vent.Strength>.28 && top>Sea+4)return new(top,0,true,true);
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
            int reachZ=p.Eroded?34:26;
            if(cx<left-34 || cx>left+49 || cz<near-reachZ || cz>near+15+reachZ)continue;
            var reach=p.Section(cz);
            if(Math.Abs(cx-reach.Centre)-reach.Width<86)continue;
            if(p.MountainPass(cx>>9,cz>>9) is {} pass &&
                Math.Abs(pass.X-cx)<116 && Math.Abs(pass.Z-cz)<116)continue;
            var centre=p.Landform(cx,cz);
            if(centre.Volcanic || centre.Top<=RiverProfile.Sea || centre.Top>=RiverProfile.Snow-2 ||
                p.SurfaceBiome(cx,cz,centre.Top,p.Heat(cx,cz)).Kind==TerrainKind.Desert)continue;
            int level=centre.Top+19+(int)(5*p.Hash(i,0,j,6253));
            if(p.Eroded){
                RidgeSpan(p,left,near,cx,cz,level,write);
                continue;
            }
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
    // A ridge with two unequal spurs joined by a saddle. The roof rises in
    // the gap while the roots flare into the floor. Keep the span inside the
    // site's 32-block halo and use world coordinates on both sides of seams.
    static void RidgeSpan(RiverProfile p,int left,int near,int cx,int cz,int level,Action<int,int,RockShelf> write){
        double Site(int salt)=>p.Hash(cx,0,cz,salt);
        var (sin,cos)=Math.SinCos(Site(6290)*Math.Tau);
        double length=21+7*Site(6291),width=10+6*Site(6292);
        double bend=Site(6293)*.52-.26,high=10+10*Site(6294);
        double shoulder=.32+.32*Site(6295);
        // A broken shoulder ends as a projecting ledge. On wider sites a
        // third spur runs out at an angle, opening a second passage.
        double form=Site(6298);
        bool ledge=form is >=.32 and <.66,fork=form>=.66;
        double spur=Site(6299)<.5?-.83:.83;
        for(int x=left-2;x<left+18;x++)for(int z=near-2;z<near+18;z++){
            int dx=x-cx,dz=z-cz;
            if(dx*dx+dz*dz>=32*32)continue;
            double seam=p.GroveNoise(x/15d,z/15d,6296),grain=p.GroveNoise(x/6d,z/6d,6297);
            double u=(dx*cos+dz*sin)/length;
            double v=(dz*cos-dx*sin)/width+bend*(1-2*u*u)+.14*seam;
            double leftRoot=Math.Sqrt((u+.49)*(u+.49)*2.6+(v-.1)*(v-.1));
            double rightRoot=Math.Sqrt((u-.52)*(u-.52)*3.7+(v+.09)*(v+.09)*1.3);
            double side=fork?.93-Math.Sqrt((u-.04)*(u-.04)*6.5+(v-spur)*(v-spur)*1.9):-2;
            double ridge=Math.Max(Math.Max(1-leftRoot,1-rightRoot),side);
            double neck=(1-u*u)*shoulder-Math.Abs(v);
            double edge=Math.Max(ridge,neck)+.14*seam+.07*grain;
            if(edge<=0)continue;
            double strength=ledge?Math.Max(1-leftRoot,.48-rightRoot):ridge;
            double rib=Math.Max(0,strength+.09*grain+.08*seam);
            double crest=Math.Max(Math.Max(0,side*.67),Math.Max(1-leftRoot*1.1,(ledge?.26:.72)-rightRoot));
            double rise=high*crest+3*seam+grain+2*edge;
            int top=level+(int)Math.Floor(rise);
            double mass=Math.Clamp((rib-.18)*1.75,0,1);
            int roof=level-3-(int)Math.Round(2*edge+mass*mass*17-2*seam+grain);
            roof=Math.Min(roof,top-3);
            int foot=(int)Math.Max(0,(rib-.29)*18+grain);
            int vines=edge<.5 && p.Hash(x,top,z,6257)<.12+.09*seam?2+(int)(p.Hash(x,0,z,6258)*6):0;
            write(x,z,new(roof,top,vines,rib>.71,foot));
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
        // Skip whole stacks below the lowest possible exposure. Only owned
        // columns use the three-block border.
        public int ExposureFloor(int x,int z){
            int n=(z-z0)*Width+x-x0,low=columns[n].Top;
            for(int d=1;d<=2;d++){
                Include(n-d);Include(n+d);Include(n-d*Width);Include(n+d*Width);
            }
            return Math.Max(RiverProfile.Snow,low+3);

            void Include(int at){
                ref readonly var col=ref columns[at];
                low=Math.Min(low,col.Roof>0?col.Bed:col.Top);
            }
        }
        // Wind and runoff expose softer seams on steep faces. Use the
        // unmodified halo so both sides of a chunk boundary agree. Leave
        // narrow columns, roofs, stream beds and the top five layers intact.
        public bool Recess(RiverProfile profile,int x,int y,int z){
            int n=(z-z0)*Width+x-x0;
            // A two-block cut must have at least three blocks behind it,
            // so opposed cuts cannot meet through a thin rib.
            int depth=3;
            ReadOnlySpan<int> offsets=[1,-1,Width,-Width];
            foreach(int step in offsets){
                for(int d=1;d<depth;d++){
                    ref readonly var side=ref columns[n+step*d];
                    if(side.Volcanic || side.WaterY>0 || side.CoveRoof>0)break;
                    if(side.Top<y-2 || side.SpanTop==0 && side.Bed<y-2 && side.Roof>y+3){
                        bool solid=true;
                        for(int j=1;j<=3;j++){
                            ref readonly var back=ref columns[n-step*j];
                            if(back.Top<y+3 || back.Roof>=y-3 || back.CoveRoof>=y-3 || back.Volcanic){solid=false;break;}
                        }
                        if(solid)depth=d;
                        break;
                    }
                    if(side.Top<y+5 || side.Roof>=y-4)break;
                }
            }
            if(depth>2)return false;
            double fracture=profile.GroveNoise(x/18d+y/23d,z/21d-y/15d,6511);
            double grain=profile.GroveNoise(x/10d-y/10d,z/12d+y/11d,6512);
            return fracture+.30*grain>.10+(depth-1)*.29;
        }
        public ReliefMap(RiverProfile profile,int left,int near,ReliefMap? west,ReliefMap? east,
            ReliefMap? north,ReliefMap? south){
            x0=left-3;z0=near-3;
            int max=0;
            for(int i=0;i<columns.Length;i++){
                // Reuse only immutable landforms. Bare is monotone and the
                // inner slope pass below completes a neighbour's outer rim.
                int dx=i%Width,dz=i/Width;
                var other=dx<6 && west!=null?west:dx>=16 && east!=null?east:
                    dz<6?north:dz>=16?south:null;
                var col=other?.At(x0+dx,z0+dz)??profile.Landform(x0+dx,z0+dz);
                columns[i]=col;
                max=Math.Max(max,Math.Max(col.Top,Math.Max(col.Lava,col.WaterY)));
            }
            Shelves(profile,left,near,(x,z,cap)=>{
                int index=(z-z0)*Width+x-x0;
                var floor=columns[index];
                if(floor.Volcanic || floor.WaterY>0 || floor.Top>=cap.Turf)return;
                if(profile.WeatheredRanges && (floor.CoveRoof>0 || floor.Roof>0))return;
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
            landforms[key]=map=new(Profile,x&~15,z&~15,
                landforms.GetValueOrDefault((key.Item1-1,key.Item2)),landforms.GetValueOrDefault((key.Item1+1,key.Item2)),
                landforms.GetValueOrDefault((key.Item1,key.Item2-1)),landforms.GetValueOrDefault((key.Item1,key.Item2+1)));
        return map;
    }
    // A mesh asks for five heights per face. Read the same immutable
    // column as generation without allocating a map for a remote lookup.
    public int NaturalHeight(int x,int z)=>landforms.TryGetValue((x>>4,z>>4),out var map)?
        map.At(x,z).Top:Profile.Surface(x,z);
    int SurfaceCap(int x,int z)=>Relief?MapAt(x,z).Cap:48;
    public bool ConeAt(int x,int z)=>Relief && MapAt(x,z).At(x,z).Volcanic;
    // The existing three-cell halo includes every neighbour needed by the
    // shoreline mask. Only natural pools count, independent of loaded chunks.
    public bool NearCraterLava(Cell at){
        if(!Relief)return false;
        var map=MapAt(at.X,at.Z);
        for(int dz=-3;dz<=3;dz++)for(int dx=-3;dx<=3;dx++){
            int horizontal=dx*dx+dz*dz;
            if(horizontal>9)continue;
            var col=map.At(at.X+dx,at.Z+dz);
            if(col.Lava<=col.Top)continue;
            int dy=at.Y-Math.Clamp(at.Y,col.Top+1,col.Lava);
            if(Math.Abs(dy)<=3 && horizontal+dy*dy<=9)return true;
        }
        return false;
    }
    public RockShelf ShelfAt(int x,int z)=>Relief?MapAt(x,z).Shelf(x,z):default;
}
