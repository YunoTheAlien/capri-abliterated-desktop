using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    readonly record struct GroundSite(int Top,bool Tree,bool Stone,bool Overhang,
        int CrownY=0,bool Narrow=false,float MushroomRoll=-1);

    // Evaluate crowns from their roots so shade also crosses vertical chunk seams.
    // A single canopy gives partial shade. Overlapping crowns favour dense woods.
    bool MushroomShade(int index,ReadOnlySpan<GroundSite> sites){
        var ground=sites[index];
        int shade=ground.Overhang?1:0;
        for(int dz=-2;dz<=2 && shade<2;dz++)
        for(int dx=-2;dx<=2;dx++){
            var tree=sites[index+dz*20+dx];
            if(tree.CrownY>ground.Top+1 && dx*dx+dz*dz<=(tree.Narrow?2:5))shade++;
        }
        return ground.MushroomRoll<(shade switch{0=>.0015,1=>RegionalTerrain?.024:.022,_=>RegionalTerrain?.105:.060});
    }

    // Rank potential sites independently of the old rock / branch / flint roll.
    // The lowest rank wins locally, without loading or writing neighbouring chunks.
    uint GroundRank(int x,int z){
        unchecked{
            uint h=(uint)Seed ^ (uint)x*0x9e3779b1u ^ (uint)z*0x85ebca77u;
            h=(h^(h>>16))*0x7feb352du;
            h=(h^(h>>15))*0x846ca68bu;
            return h^(h>>16);
        }
    }

    bool KeepGroundItem(int x,int z,int index,Tile item,ReadOnlySpan<GroundSite> sites){
        uint rank=GroundRank(x,z);
        if(rank>uint.MaxValue*.24)return false;
        var here=sites[index];
        bool tree=false,shore=false,rock=false,mouth=false;
        for(int dz=-2;dz<=2;dz++)
        for(int dx=-2;dx<=2;dx++){
            int a=x+dx,b=z+dz;
            var side=sites[index+dz*20+dx];
            int rise=side.Top-here.Top;
            tree|=side.Tree && Math.Abs(rise)<=2;
            shore|=side.Top<=RiverProfile.Sea;
            rock|=side.Stone || Math.Abs(rise)>=3;
            mouth|=side.Overhang!=here.Overhang || rise>=6 && Profile.Cave(a,here.Top+1,b);
            if(dx==0 && dz==0)continue;
            double loose=Profile.Hash(a,0,b,117);
            if(loose is >=.072 and <=.957)continue;
            uint rival=GroundRank(a,b);
            if(rival<rank || rival==rank && (dz<0 || dz==0 && dx<0))return false;
        }
        // Keep a few chance finds away from likely habitats. No regular grid.
        double chance=item==Branch?(tree?.14:.017):mouth?.24:shore?.16:rock?.095:.02;
        return rank<chance*uint.MaxValue;
    }

    void ThinGroundItems(ChunkData data,int x0,int y0,int z0,ReadOnlySpan<GroundSite> sites){
        for(int z=z0;z<z0+16;z++)
        for(int x=x0;x<x0+16;x++){
            int i=(z-z0+2)*20+x-x0+2,y=sites[i].Top+1;
            if((uint)(y-y0)>=16)continue;
            var item=data[ChunkData.Index(x,y,z)];
            if(item is Air or Mushrooms && sites[i].MushroomRoll>=0){
                if(MushroomShade(i,sites))data.Put(x,y,z,Mushrooms);
                else if(item==Mushrooms)data.Put(x,y,z,Air);
            }
            if(item is Rock or Branch or Flint && !KeepGroundItem(x,z,i,item,sites))
                data.Put(x,y,z,Air);
        }
    }
}
