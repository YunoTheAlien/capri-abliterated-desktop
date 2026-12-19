using System.Numerics;
using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.Species;

namespace BlockPlacer.Gameplay;

public enum CaveHabitat { Rock, Forest, Crystal, Dark, Volcanic }

public sealed partial class Valley
{
    // Use the terrain's source fields, not player-placed lights. A torch
    // should not reroll a family, and a dry ledge is not a lava tile.
    public CaveHabitat CaveSite(int x,int z,bool slope,out int bed){
        var shelf=DescentShelf(x,z);
        if(shelf.Roof!=0 && (slope || AtGroves(shelf.Bed))){
            bed=shelf.Bed;
            return shelf.Wet?CaveHabitat.Rock:shelf.Soil==Grass?CaveHabitat.Forest:CaveHabitat.Crystal;
        }
        bed=0;
        if(slope)return CaveHabitat.Rock;
        var (floor,roof)=Chamber(x,z,out double heat,out var region);
        bed=floor;
        if(roof==0 || floor<GroveLake || roof-floor<4)return CaveHabitat.Rock;
        return CaveLight(x,z,region.Surface,heat);
    }
}

public sealed partial class Wildlife
{
    enum Band { Surface, Slope, Cavern, Rock }
    Band surveyed;
    static Band BandAt(Valley land,Cell at){
        if(at.Y>=0)return Band.Surface;
        if(at.Y>=Valley.GroveLake-16 && land.AtGroves(at.Y))return Band.Cavern;
        if(land.CrystalZone && at.Y>=Valley.GroveRoof && at.Y<=Valley.LandingPool+36 &&
           Valley.WellZ-at.Z is >=-32 and <=Valley.DescentLength && Math.Abs((long)at.X)<96)return Band.Slope;
        return at.Y>=-8?Band.Surface:Band.Rock;
    }

    static readonly Species[] crystalFamilies=[MothMouse,Drake,Prowler,Golem,Cerbear,Harpy,Arachne,
        Cinderbell,Ribbonkite,Otter,Siren,Drake,MothMouse];
    static readonly Species[] lavaFamilies=[Compy,CrestRunner,Raptor,ThreeHorn,ClubTail,PlateBack,
        CrestGrazer,Tyrannosaur,Pachy,LongNeck,SailBack,Raptor];
    static bool CaveFooting(Valley land,int x,int y,int z,Breed form){
        int r=(int)MathF.Floor(form.Radius+.5f);
        for(int u=x-r;u<=x+r;u++)for(int v=z-r;v<=z+r;v++){
            var below=land.Block(u,y,v);
            if(below is not (Grass or GlowSoil or GrottoStone or ClayBank))return false;
        }
        return true;
    }

    List<Animal> CaveFamily(Valley land,int cx,int cz,bool slope){
        List<Animal> family=[];
        double Roll(int key)=>land.Profile.Hash(cx,key,cz,slope?281071:386951);
        if(Roll(1)>(slope?.46:.34))return family;
        // The surface's 56 coordinate bits plus five slot bits stop at 2^61.
        // Leave the high end of the positive range for births and town tames.
        long idBase=(slope?1L<<61:1L<<62) | (((long)cx&0xfffffff)<<32) | (((long)cz&0xfffffff)<<4);
        int target=1;
        CaveHabitat patch=CaveHabitat.Rock;
        Species kind=default;
        bool variant=false;
        for(int n=0;n<target;n++){
            for(int i=0;i<24;i++){
                int k=120*n+i*2;
                int x=n==0?cx*16+(int)(Roll(20+k)*16):(int)MathF.Floor(family[0].Feet.X)+(int)(Roll(20+k)*9)-4;
                int z=n==0?cz*16+(int)(Roll(21+k)*16):(int)MathF.Floor(family[0].Feet.Z)+(int)(Roll(21+k)*9)-4;
                if((x>>4)!=cx || (z>>4)!=cz)continue;
                var site=land.CaveSite(x,z,slope,out int y);
                if(site==CaveHabitat.Rock || n>0 && site!=patch)continue;
                if(n==0){
                    patch=site;
                    variant=site==CaveHabitat.Crystal || site==CaveHabitat.Dark && Roll(2)<.5;
                    var pool=site==CaveHabitat.Forest?meadow:variant?crystalFamilies:lavaFamilies;
                    kind=pool[(int)(Roll(3)*pool.Length)];
                }
                var form=FormOf(kind,variant);
                var pos=new Vector3(x+.5f,y+1,z+.5f);
                if(!CaveFooting(land,x,y,z,form) || !Fits(land,pos,form) ||
                   family.Any(a=>Math.Abs(a.Feet.Y-pos.Y)>1 || Vector3.DistanceSquared(a.Feet,pos)<Math.Max(2,5*form.Radius*form.Radius)))continue;
                if(n==0){
                    var rule=landKinds.Concat(riverKinds).FirstOrDefault(r=>r.Kind==kind);
                    target=rule.High==0?2:rule.Low+(int)(Roll(4)*(rule.High-rule.Low+1));
                }
                family.Add(new(){Id=idBase+n+1,Kind=kind,Feet=pos,Home=pos,Mutated=variant,NativeCrystal=variant,
                    Health=form.Health,Name=form.Name,Palette=CoatFor(land,cx,40+n,cz),
                    Heading=(float)Roll(8+n)*MathF.Tau,Decision=(float)Roll(12+n)*3});
                break;
            }
        }
        family.RemoveAll(a=>removed.Contains(a.Id));
        return family;
    }
}
