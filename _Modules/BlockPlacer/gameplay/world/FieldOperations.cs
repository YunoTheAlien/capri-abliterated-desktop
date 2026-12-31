using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public sealed record Site(Tile Plan,Dictionary<Tile,int> Paid);
    readonly Dictionary<Cell,Site> sites=[];
    public Site? SiteAt(Cell at)=>sites.GetValueOrDefault(at);
    internal void BeginBuild(Cell at,Site site,bool shaftX=false){
        // Existing pedestal sites can finish. New devices are made at a work table.
        if((site.Plan!=Pedestal && !ExplorerState.Plans.Contains(site.Plan)) || site.Paid==null)
            throw new InvalidDataException("Invalid building plan");
        var parts=ExplorerState.Recipes[site.Plan].Parts;
        if(site.Paid.Any(x=>x.Value<=0 || x.Value>1000 || !parts.Any(p=>p.Choices.Contains(x.Key))) ||
           parts.Any(p=>p.Choices.Sum(t=>site.Paid.GetValueOrDefault(t))>p.Count))
            throw new InvalidDataException("Invalid construction materials");
        sites[at]=site;Set(at,BuildSite,shaftX:shaftX);
    }

    // Elapsed play time only. One timestamp per pumped forge, no block scan.
    readonly Dictionary<Cell,long> fire=[];
    long playTime;
    public void AdvanceForges(int ms){
        if(ms<=0)return;
        if(devices.Count!=0 || routes.Count!=0){AdvanceFactory(ms);return;}
        playTime+=ms;
        if(mills.Count>0)RunMachines(ms);
    }
    public int ForgeHeat(Cell at)=>(int)Math.Clamp((fire.GetValueOrDefault(at)-playTime+999)/1000,0,100);
    public const int PourHeat=60;
    public void PumpBellows(Cell at){
        if(Block(at)!=Forge)return;
        fire[at]=Math.Min(playTime+100000,Math.Max(playTime,fire.GetValueOrDefault(at))+35000);
    }
    internal void RestoreHeat(Cell at,int heat){
        if(heat is <1 or >100 || Block(at)!=Forge)throw new InvalidDataException("Invalid forge heat");
        fire[at]=playTime+heat*1000L;
    }
}

public sealed partial class ExplorerState
{
    public static bool IsTongs(Tile t)=>t is Tongs or CrucibleTongs or PouringTongs;
    public static Tile LoadOf(Tile t)=>t switch{CrucibleTongs=>Crucible,PouringTongs=>HotCrucible,_=>Air};
    // The loaded tool is a distinct inventory entry. Moving, dropping or
    // saving it cannot leave the crucible in a second invisible inventory.
    bool SwapTongs(Tile next){
        if(Bag.GetValueOrDefault(Held())<1 || Bag.GetValueOrDefault(next)>=100000000)return false;
        Spend(Held());Give(next);Equip(next);return true;
    }
    public bool CancelSite(Valley land){
        if(Trace(land) is not Contact h || land.SiteAt(h.Target) is not {} site ||
           site.Paid.Any(p=>Bag.GetValueOrDefault(p.Key)>100000000-p.Value))return false;
        foreach(var (kind,n) in site.Paid)Give(kind,n);
        land.Set(h.Target,Air);return true;
    }
    public bool BellowsFace(Contact h)=>h.Kind==Forge && h.Before.X!=h.Target.X;
    public bool ExtendShaft(Valley land,Contact h)=>Held()==Axle && h.Target.Y==h.Before.Y &&
        (Valley.Wheel(h.Kind) || h.Kind is DoubleBellows or TripHammer) &&
        (land.ShaftAlongX(h.Target)?h.Target.Z==h.Before.Z && h.Target.X!=h.Before.X:
            h.Target.X==h.Before.X && h.Target.Z!=h.Before.Z);
    public bool FieldTarget(Contact h)=>h.Kind==Axle && Held() is WoodGear or IronGear or CastGear or DriveBelt || Valley.Wheel(h.Kind) || h.Kind is BuildSite or DoubleBellows || Valley.CastingProp(h.Kind) ||
        h.Kind==Forge && Held()==Air && BellowsFace(h) ||
        !Valley.Station(h.Kind) && !Valley.StorageBlock(h.Kind) && h.Kind is not (Pedestal or SoulConverter) && LoadOf(Held())!=Air;
    bool HandleSite(Valley land,Contact h,out string? note){
        note=null;
        if(h.Kind==Axle && (Held()==DriveBelt || land.Pulley(h.Target)!=null && Held() is Air or WoodGear or IronGear or CastGear)){
            note=UseBelt(land,h.Target);return true;
        }
        if(!FieldTarget(h))return false;
        var at=h.Target;var hand=Held();
        if(h.Kind==Axle){
            if(!Creative && Bag.GetValueOrDefault(hand)<1){note="Bring a gear";return true;}
            land.Set(at,hand);
            if(!Creative)Spend(hand);
            return true;
        }
        if(Valley.Wheel(h.Kind)){note=UseWheel(land,at,false);return true;}
        if(h.Kind==DoubleBellows){note=land.BlowerHint(at);return true;}
        if(h.Kind==BuildSite){
            var site=land.SiteAt(at)!;
            if(hand!=BuilderHammer){note="Use the builder hammer";return true;}
            var r=Recipes[site.Plan];
            var stock=Supplies(land);
            if(r.Tools.Any(t=>!stock.HasTool(t))){note="Missing required tool";return true;}
            int Need(Ingredient part)=>part.Count-part.Choices.Sum(t=>site.Paid.GetValueOrDefault(t));
            var next=r.Parts.FirstOrDefault(p=>Need(p)>0 && stock.Available(p)>0);
            if(next!=null){
                int n=Math.Min(Need(next),stock.Available(next));
                foreach(var (_,kind,count) in stock.Take(next,n))
                    site.Paid[kind]=site.Paid.GetValueOrDefault(kind)+count;
                stock.Pay(new Formula(Air,1,0,new Ingredient(n,next.Choices)),1);
            }
            if(r.Parts.All(p=>Need(p)==0)){land.Set(at,site.Plan,shaftX:land.ShaftAlongX(at));Built++;}
            else if(next==null)note="Bring the remaining materials";
            return true;
        }
        if(h.Kind==Forge){
            land.PumpBellows(at);
            if(land.OrderAt(at) is {} order)note=WorkOrder(land,h,order,false);
            return true;
        }
        if(h.Kind==SandMould){
            if(hand!=WoodGear || !Bag.ContainsKey(WoodGear))note="Press a wooden gear into the sand";
            else land.Set(at,GearMould);
            return true;
        }
        if(h.Kind==GearMould){
            if(hand!=PouringTongs || !SwapTongs(CrucibleTongs))note="Pour with a filled crucible in tongs";
            else land.Set(at,PouredGear);
            return true;
        }
        if(h.Kind==MillCasting){
            if(Bag.GetValueOrDefault(GearCasting)>=100000000 || Bag.GetValueOrDefault(Crucible)>=100000000)note="Pack full";
            else{land.Set(at,Air);Give(Crucible);Give(GearCasting);}
            return true;
        }
        if(h.Kind==PouredGear){
            if(Bag.GetValueOrDefault(GearCasting)>=100000000)note="Pack full";
            else{land.Set(at,Air);Give(GearCasting);}
            return true;
        }
        if(h.Kind is Crucible or HotCrucible){
            if(hand!=Tongs || !SwapTongs(h.Kind==Crucible?CrucibleTongs:PouringTongs))note="Use empty tongs";
            else land.Set(at,Air);
            return true;
        }
        if(h.Before.Y<=at.Y || !Valley.Inside(h.Before) || land.Reserved(h.Before) || land.OnTrack(h.Before) || land.Block(h.Before)!=Air ||
           !Valley.Solid(h.Kind)){note="Set down on a clear surface";return true;}
        if(SwapTongs(Tongs))land.Set(h.Before,LoadOf(hand));
        return true;
    }
}
