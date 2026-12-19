using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public const int LandingPool=RiverProfile.Sea-64;
    public const int DescentLength=1120;
    public readonly record struct Passage(int X,int Z,int Floor,int Radius,int Height);
    Passage[]? descent;
    public Passage DescentAt(int distance)=>(descent??=MakeDescent())[distance];

    // One centreline per seed. The ground falls at most one block per row.
    // Wide, level landings interrupt different lengths of descending passage.
    Passage[] MakeDescent(){
        var route=new Passage[DescentLength+1];
        int start=0,level=LandingPool;
        int outlet=(int)Math.Round(RiverAxis(WellZ-DescentLength))-3;
        const int stages=7;
        for(int i=1;i<=stages;i++){
            int end=i==stages?DescentLength:i*DescentLength/stages+(int)(32*Profile.Hash(i,0,0,2031))-16;
            int shelf=i==1?49:20+(int)(26*Profile.Hash(i,0,0,2032));
            int target=LandingPool+(GroveLake-LandingPool)*i/stages;
            int radius=18+(int)(14*Profile.Hash(i,0,0,2033));
            for(int d=start;d<end;d++){
                double t=Math.Max(0,d-start-shelf)/(double)(end-start-shelf);
                double broad=Math.Clamp(Math.Min(d-start+24,start+shelf+28-d)/24d,0,1);
                broad=Math.Max(broad,Math.Clamp((d-end+24)/24d,0,1));
                double bend=Profile.GroveNoise(d/148d,0,7283)*38+Profile.GroveNoise(0,d/54d,7284)*7;
                double exit=Math.Clamp((d-DescentLength+100)/100d,0,1);
                int z=WellZ-d;
                int x=(int)Math.Round(bend*Math.Clamp((d-24)/86d,0,1)*(1-exit)+outlet*exit);
                if(d>0)x=Math.Clamp(x,route[d-1].X-1,route[d-1].X+1);
                int floor=level+(int)Math.Round((target-level)*t);
                int width=(int)Math.Round(11+(radius-11)*broad+3*Profile.Glow(0,d/3));
                route[d]=new(x,z,floor,width,14+(int)(17*broad+4*Profile.Glow(d/4,0)));
            }
            start=end;level=target;
        }
        route[DescentLength]=new(outlet,WellZ-DescentLength,GroveLake,12,16);
        return route;
    }

    // The map and the generator sample the same shelf, without loading
    // unvisited regions to find the water or the height of a waypoint.
    public readonly record struct Shelf(int Bed,int Roof,int Rise,bool Wet,Tile Soil);
    public Shelf DescentShelf(int x,int z){
        int d=WellZ-z;
        if(!CrystalZone || d is < -32 or >DescentLength)return default;
        var p=DescentAt(Math.Max(0,d));
        double side=Math.Abs(x-p.X);
        double noise=Profile.Glow(x,z);
        double r=side/(p.Radius+2*noise);
        double distance=WellDistance(x,z);
        if(d<32)r=Math.Min(d<0?2:r,distance/(30+2*noise));
        if(r>=1)return default;
        double rim=Math.Clamp((r-.4)/.6,0,1);
        int rise=side<=4?0:(int)Math.Round(rim*(3+3*noise+4*rim));
        int floor=p.Floor+rise;
        bool bowl=distance<=19;
        if(bowl)floor=LandingPool-1-(int)((19-distance)*.26);
        bool stream=d>=12 && x>=p.X+2 && x<=p.X+Math.Clamp(p.Radius/3,4,7);
        if(stream)floor=Math.Min(floor,p.Floor-1);
        int roof=p.Floor+(int)(p.Height*(1-.54*rim*rim)+3*noise);
        if(roof-floor<3)return default;
        bool night=GlowingBank(x,z,d);
        Tile soil=night?GlowSoil:Grass;
        return new(floor,roof,rise,bowl || stream,soil);
    }

    bool GlowingBank(int x,int z,int d){
        if(d<=94)return false;
        if(d>=819)return true;
        return (d-94)/725d>.5+.44*Profile.GroveNoise(x/19d,z/22d,213)+.22*Profile.Glow(x,z);
    }

    void CarveDescent(ChunkData data,int x0,int y0,int z0){
        if(y0>LandingPool+36 || y0+15<GroveLake-3 || x0>84 || x0+15< -84 ||
           z0>WellZ+32 || z0+15<WellZ-DescentLength)return;
        for(int z=z0;z<z0+16;z++){
            int d=WellZ-z;
            if(d is < -32 or >DescentLength)continue;
            var p=DescentAt(Math.Max(0,d));
            // A drop fills the riser too. Adjacent rows share at least two
            // wet cells, even on bends and across vertical chunk seams.
            int waterline=d>0?DescentAt(d-1).Floor:LandingPool;
            if(y0>p.Floor+40 || y0+15<p.Floor-8 || Math.Abs(x0+8-p.X)>44)continue;
            for(int x=x0;x<x0+16;x++){
                var (floor,roof,rise,wet,soil)=DescentShelf(x,z);
                if(roof==0)continue;
                double distance=WellDistance(x,z);
                bool opening=distance<=30 && Rim(x,z).Lip<0;
                bool waterfall=distance<=19 && Rim(x,z) is (>=0 and <1.4,<RiverProfile.Sea);
                bool path=Math.Abs(x-p.X)<=4 && d>=18;
                bool night=soil==GlowSoil;
                double r1=Profile.Hash(x,0,z,2134);
                Tile sprout=path || wet || rise>5?Air:night?r1 switch{
                    <.007=>StarAppleBush,<.014=>StarBerryBush,<.021=>StarPotatoes,<.028=>StarCarrots,
                    <.056=>Starcap,<.12=>GlowFern,<.15=>PrismCluster,_=>Air
                }:r1<.15?Tuft:r1<.17?Flower:Air;
                for(int y=Math.Max(y0,floor-2);y<=Math.Min(y0+15,roof+1);y++){
                    if((opening || waterfall) && y>LandingPool)continue;
                    if(y>=roof && roof<=GroveRoof)continue;
                    Tile t=y<floor?GrottoStone:y==floor?wet?GrottoStone:soil:
                        wet && y<=waterline?Water:y==floor+1?sprout:y>=roof?GrottoStone:Air;
                    data.Put(x,y,z,t);
                }
            }
        }
        DescentTrees(data,x0,y0,z0);
    }

    // Shared damp patches favour clusters, with a separate roll per trunk.
    bool Trailing(int x,int z,double density)=>Profile.Hash(x,0,z,4401)<
        Math.Clamp(.09+.45*density+.5*Profile.GroveNoise(x/48d,z/48d,4402),.06,.72);

    // Roots outside the current region can still overhang its edge.
    void DescentTrees(ChunkData data,int x0,int y0,int z0){
        for(int d=Math.Max(0,WellZ-z0-18);d<=Math.Min(DescentLength,WellZ-z0+3);d++){
            var p=DescentAt(d);
            if(p.Floor+20<y0 || p.Floor>=y0+16 || p.Radius<16)continue;
            for(int x=x0-3;x<=x0+18;x++){
                int side=Math.Abs(x-p.X);
                if(side<6 || (x>p.X && side<=7) || side>p.Radius*.61 || WellDistance(x,p.Z)<22 ||
                   Profile.Hash(x,0,p.Z,312)>.032)continue;
                var root=DescentShelf(x,p.Z);
                if(root.Roof==0 || root.Wet)continue;
                bool glow=root.Soil==GlowSoil;
                bool trailing=Trailing(x,p.Z,Math.Clamp((p.Radius-16)/20d,0,1));
                int h=5+(int)(4*Profile.Hash(x,0,p.Z,611));
                for(int u=Math.Max(x-3,x0);u<=Math.Min(x+3,x0+15);u++)
                for(int v=Math.Max(p.Z-3,z0);v<=Math.Min(p.Z+3,z0+15);v++){
                    if(Math.Abs(u-DescentAt(Math.Clamp(WellZ-v,0,DescentLength)).X)<=4)continue;
                    int dist=(x-u)*(x-u)+(v-p.Z)*(v-p.Z);
                    for(int j=1;j<=h+2;j++){
                        int y=root.Bed+j;
                        if(y<y0 || y>=y0+16)continue;
                        var old=data[ChunkData.Index(u,y,v)];
                        if(trailing && dist is >=7 and <=10 && j<h && j>=h-3 &&
                           old==Air && Profile.Hash(u,h,v,4403)<.24)
                            data.Put(u,y,v,Lightvine);
                        if(dist==0 && j<h){
                            if(old!=Water && old!=GrottoStone)data.Put(u,y,v,glow?Starwood:Log);
                        }else if(j>=h-2 && dist+(j-h)*(j-h)*2<=10 && old==Air)
                            data.Put(u,y,v,glow?StarLeaves:Leaves);
                    }
                }
            }
        }
    }
}
