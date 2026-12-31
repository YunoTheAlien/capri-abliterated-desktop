using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    // Sample the same bank in the two-cell tree halo. No neighbour chunk reads.
    Tile Marsh(int x,int z,double wet,double heat,ref int top,ref Tile skin,ref bool tree){
        const int level=RiverProfile.Sea;
        if(top<level || top>level+3 || wet<(Profile.DistrictAt(x,z)?.13:.28))return Air;
        if(Profile.DistrictAt(x,z)){
            // Let the bog recede through turf before exposing dry bank. A
            // shallow lip cannot cut a pond in otherwise dry grassland.
            double edge=wet-.28+.12*Profile.GroveNoise(x/23d,z/23d,5461);
            if(edge<-.06)return Air;
            if(edge<.07){
                if(edge>.015*(top-level)-.05){
                    skin=BogTurf;tree=false;
                    return Profile.Hash(x,0,z,5472)>.83?Tuft:Air;
                }
                return Air;
            }
        }
        double patch=Profile.GroveNoise(x/31d,z/31d,5470)+.26*Profile.GroveNoise(x/9d,z/9d,5471);
        double basin=patch+Math.Min(.2,wet-.5)-.16*(top-level);
        if(basin<-.21)return Air;
        double growth=Profile.Hash(x,0,z,5472);
        // The river supplies a common water line even where two pools join.
        if(top<=level+2 && basin>.32){
            top=basin>.76?level-2:level-1;
            skin=Mud;tree=false;
            return growth<(heat>0?.16:.045) && basin<.76?LilyPad:Air;
        }
        // Erode the lip too, so the pond grades into a strip of saturated ground.
        if(basin>.12 && top>level)top-=basin>.28 && top>level+1?2:1;
        skin=basin>.08+Math.Clamp(-heat,-.3,.3)*.5?Mud:BogTurf;
        tree=growth<(heat<0?.019:.008);
        if(tree)return Air;
        double stand=Profile.GroveNoise(x/12d,z/12d,5473);
        if(top<=level+1 && basin>-.05 && growth<.24+.23*stand)return MarshReed;
        return skin==BogTurf && growth>.82?Tuft:Air;
    }
}
