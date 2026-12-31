using static BlockPlacer.Gameplay.Tile;
namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    readonly List<VillageLot> lots=[];
    readonly Dictionary<(int X,int Z),VillageLot> plots=[];
    public IReadOnlyList<VillageLot> Lots=>lots;
    public VillageLot? Lot(Cell at)=>plots.GetValueOrDefault((at.X,at.Z));
    public bool ConstructionAt(Cell at)=>Lot(at) is {} l && l.Phase!=BuildPhase.Open &&
        l.Parcel.Plan.Contains(Relative(at,l.Front));
    static Cell Relative(Cell at,Cell origin)=>new(at.X-origin.X,at.Y-origin.Y,at.Z-origin.Z);
    static IEnumerable<Cell> Ground(Cell at,VillagePlan plan){
        for(int x=-plan.Radius;x<=plan.Radius;x++)for(int z=-plan.Depth;z<=0;z++)yield return at+new Cell(x,0,z);
    }
    public bool Reserved(Cell at){
        if(Lot(at) is not {} lot)return false;
        var local=Relative(at,lot.Front);
        var plan=lot.Parcel.Plan;
        if(lot.Parcel.Design==VillagePlan.Mine && local.Z< -6 && local.Y>=-1)return false;
        // An open building's own blocks can be broken: each one is damage the residents repair.
        return local.Y==-1 || plan.Contains(local) && (lot.Phase!=BuildPhase.Open ||
            at==lot.Mail || at==lot.Sign || at==lot.Store);
    }
    static bool Fits(VillagePlan plan,Cell c)=>c.Y>=0 && plan.Contains(c) && c!=VillagePlan.Mail && c!=VillagePlan.Sign &&
        !plan.Blocks.ContainsKey(c) && !plan.Sweep.Contains(c) && !(c.X==0 && c.Z>=-1 && c.Y<2);
    public string? Survey(Cell at,Parcel parcel,ExplorerState[] players)=>SurveyGround(at,parcel,players,[],false);
    void RegisterLot(VillageLot lot){
        foreach(var cell in Ground(lot.Front,lot.Parcel.Plan)){
            if(!plots.TryAdd((cell.X,cell.Z),lot))throw new InvalidDataException("Overlapping village lots");
        }
        lots.Add(lot);
    }
    void RemoveLot(VillageLot lot){
        foreach(var cell in Ground(lot.Front,lot.Parcel.Plan))plots.Remove((cell.X,cell.Z));
        lots.Remove(lot);Depart(lot);
    }
    public string? StartLot(Cell at,Parcel parcel,ExplorerState[] players,bool free=false,bool autonomous=false,VillageLot? parent=null,int? builder=null){
        if(!parcel.Valid())return "Invalid building";
        if((parcel.MoveIn || parcel.HomeOwner!=null) && !VillagePlan.Residential(parcel.Design))return "Choose a residential design";
        Settlement? homeTown=null;
        if(parcel.HomeOwner is {} owner){
            if(lots.Any(l=>l.Parcel.HomeOwner==owner))return "This resident already has a home";
            if(ResidentTown(owner) is {} town){
                if(builder is {} seat && !town.ManagedBy(seat))return "Only the village manager can place this home";
                homeTown=town;
            }else if(!parcel.Previous.Any(t=>t.Identity==owner))return "Recall the owner from their packed workplace first";
        }
        var lot=new VillageLot{Front=at,Parcel=parcel};
        if(!free && parcel.Level>1 && !parcel.Relocating){
            var target=Destination(at,parent,builder,homeTown);
            int limit=target==null?1:HallLevel(target.Id);
            if(parcel.Level>limit)return VillagePlan.Hall(parcel.Design)?
                "Start at hall level 1":$"Hall level {parcel.Level} required";
        }
        if(SurveyGround(at,parcel,players,lot.Grade,autonomous) is string issue)return issue;
        var plan=parcel.Plan;
        if(MoveInBlocked(lot))return "Protected home site";
        if(plan.Styled && !parcel.Furnished){
            var extra=plan.Furniture.Where(f=>!parcel.Contents.Any(b=>b.Offset==f.Key)).ToArray();
            if(extra.Length+parcel.Contents.Count>512)return "Reduce furniture before moving";
            foreach(var (p,t) in extra)parcel.Contents.Add(new(p,t,StorageBlock(t)?[]:null,Pose:plan.FurniturePose.GetValueOrDefault(p)));
            parcel.Furnished=true;
        }
        if(free){parcel.PaidWood=plan.Timber;parcel.PaidStone=lot.StoneNeeded;parcel.PaidDirt=Math.Max(0,lot.DirtNeeded-DirtHeld(lot));}
        PullFlattenDirt(lot);
        lot.Phase=Paid(lot)?BuildPhase.Building:BuildPhase.Supplies;
        JoinVillage(lot,parent,builder,homeTown);RegisterLot(lot);lot.Awake=true;Set(lot.Mail,Letterbox);
        TrackTravellers(parcel,false);return null;
    }
    static bool Paid(VillageLot l)=>l.Parcel.PaidWood>=l.Parcel.Plan.Timber && l.Parcel.PaidStone>=l.StoneNeeded && DirtHeld(l)>=l.DirtNeeded;
    bool SiteWarded(VillageLot lot,int id)=>wards.Count!=0 &&
        Ground(lot.Front,lot.Parcel.Plan).Any(c=>Warded(c+new Cell(0,-1,0),lot.Parcel.Plan.Height+1,id));
    static void CreditSite(VillageLot lot,bool timber,int count,bool dirt=false){
        if(dirt)lot.Parcel.PaidDirt+=count;
        else if(timber)lot.Parcel.PaidWood+=count;
        else lot.Parcel.PaidStone+=count;
        if(Paid(lot))lot.Phase=BuildPhase.Building;
    }
    public void ShowMail(VillageLot lot,bool visible){
        if(lot.Phase!=BuildPhase.Open || lot.Hidden!=visible)return;
        lot.Hidden=!visible;Set(lot.Mail,visible?Letterbox:Air);
    }
    public bool Deposit(VillageLot lot,ExplorerState p){
        if(lot.Phase!=BuildPhase.Supplies)return false;
        var bundle=lot.Parcel;
        int Pay(int need,params Tile[] types){
            int used=0;
            foreach(var t in types){
                int n=Math.Min(need-used,p.Bag.GetValueOrDefault(t));
                if(n>0){p.Spend(t,n);used+=n;}
            }
            return used;
        }
        bundle.PaidWood+=Pay(bundle.Plan.Timber-bundle.PaidWood,TimberStock);
        bundle.PaidStone+=Pay(lot.StoneNeeded-bundle.PaidStone,RockStock);
        bundle.PaidDirt+=Pay(lot.DirtNeeded-DirtHeld(lot),DirtStock);
        if(Paid(lot))lot.Phase=BuildPhase.Building;
        return lot.Phase==BuildPhase.Building;
    }
    public string? Pack(VillageLot lot){
        if(lot.Phase==BuildPhase.Supplies){lot.Phase=BuildPhase.Packed;return null;}
        if(lot.Phase!=BuildPhase.Open)return "Wait for construction";
        if(lot.Editing)return "Save edits on the sign first";
        var bundle=lot.Parcel;var plan=bundle.Plan;
        if(lot.Staff.Concat(bundle.Previous).DistinctBy(t=>t.Identity).Skip(bundle.Capacity).Any(t=>t.Named))
            return "Reassign a worker before packing so the previous resident keeps their place";
        var contents=new List<PackedBlock>();
        foreach(var foot in Ground(lot.Front,plan))for(int y=0;y<plan.Height;y++){
            if(bundle.Design==VillagePlan.Mine && foot.Z<lot.Front.Z-6)continue;
            var at=foot+new Cell(0,y,0);var offset=Relative(at,lot.Front);
            if(ChestRack(at)!=Air)return "Remove the chest rack before packing";
            if(InBelt(at) || OnTrack(at) || TransportBusy(at))return "Disconnect transport first";
            if(plan.Blocks.GetValueOrDefault(offset)==TripHammer && OrderAt(at)!=null)
                return "Collect or cancel the hammer order first";
            if(OrderAt(at)!=null || RestingPart(at)!=null)return "Collect or cancel the work first";
            if(plan.Blocks.ContainsKey(offset) || plan.Sweep.Contains(offset) || at==lot.Sign || at==lot.Mail)continue;
            var kind=Block(at);
            if(kind==Air)continue;
            if(!VillagePlan.Portable(kind) || ForgeHeat(at)>0)
                return "Remove active equipment and unsupported fixtures first";
            if(Contents(at)?.ContainsKey(Letterbox)==true)return "Take out stored letterboxes first";
            if(contents.Count>=512 || !Fits(plan,offset))return "Clear the doorway or reduce furniture";
            var stock=Contents(at);
            contents.Add(new(offset,kind,stock==null?null:new(stock),FittedStock.Save(stock),ChestName(at),
                ColonyBlocks.Decor(kind)?ColonyBlocks.Pose(kind,DesignAt(at)!):0));
        }
        // A player's block in a gap would be lost in the teardown; each gap is owed again when the building is placed.
        int woodGaps=0,stoneGaps=0;
        foreach(var step in plan.Steps){
            var now=Block(lot.Front+step.Key);
            if(now==Air){if(GapIsStone(plan,step.Key))stoneGaps++;else woodGaps++;}
            else if(now!=step.Value)return "Take your blocks out of the building first";
        }
        bundle.PaidWood=Math.Max(0,bundle.PaidWood-woodGaps);bundle.PaidStone=Math.Max(0,bundle.PaidStone-stoneGaps);
        lot.Damage.Clear();lot.Openings.Clear();
        // Detach every chest before teardown. Its contents have exactly one owner
        // during the transition, even if saved between two construction ticks.
        bundle.Contents=contents;
        var village=VillageOf(lot);
        if(village.Visit is {} v && (Lot(v.Table)==lot || Lot(v.Left[0])==lot || Lot(v.Right[0])==lot))EndVisit(village);
        if(village.Lantern?.Front==lot.Front)ClearMarket(village);
        foreach(var resident in lot.Staff)resident.Call=null;
        if(lot.Staff.Count!=0)bundle.Previous=lot.Staff.Concat(bundle.Previous).DistinctBy(t=>t.Identity).Take(bundle.Capacity).ToArray();
        lot.Staff.Clear();lot.Grow=false;lot.Progress=0;lot.FlourMisses=0;
        lot.Deliveries=null;lot.From=lot.To=null;lot.LegacyRun=null;lot.ShopChest=false;
        ShowMail(lot,true);Set(lot.Sign,Air);
        foreach(var b in contents)Contents(lot.Front+b.Offset)?.Clear();
        lot.Installed=contents.Count;
        lot.Phase=BuildPhase.Packing;
        return null;
    }
    public bool PickUp(VillageLot lot,ExplorerState p){
        if(!lots.Contains(lot) || lot.Phase!=BuildPhase.Packed || p.Bag.GetValueOrDefault(Letterbox)>=100000000)return false;
        FittedStock.Append(p.Bag,Letterbox,[new(new(Letterbox){Building=lot.Parcel},1)]);
        TrackTravellers(lot.Parcel,true);
        FittedStock.SelectPlan(p.Bag,lot.Parcel);
        p.Give(Letterbox);Set(lot.Mail,Air);RemoveLot(lot);return true;
    }
    bool MoveInBlocked(VillageLot lot){
        if(wards.Count==0)return false;
        var parcel=lot.Parcel;
        var resident=parcel.MoveIn?parcel.Previous[0]:parcel.HomeOwner is {} id?
            ResidentsAndFormer().FirstOrDefault(t=>t.Identity==id):null;
        return resident!=null && Ground(lot.Front,parcel.Plan).Any(c=>Warded(c,parcel.Plan.Height,resident.Look+1));
    }
    void FinishBuilding(VillageLot lot){
        foreach(var b in lot.Parcel.Contents){
            var cell=lot.Front+b.Offset;
            if(b.Stock==null)continue;
            var store=chests[cell];
            foreach(var pair in b.Stock)store.Add(pair.Key,pair.Value);
            FittedStock.Load(store,b.Parts);NameChest(cell,b.Name);
        }
        if(Block(lot.Store)==Air)Set(lot.Store,Chest);
        lot.Parcel.Contents.Clear();lot.Installed=0;
        lot.Phase=BuildPhase.Open;Set(lot.Sign,VillageSign);
        if(lot.Parcel.MoveIn){
            var guest=lot.Parcel.Previous[0];lot.Parcel.MoveIn=false;
            lot.Parcel.HomeOwner=guest.Identity;
            lot.Parcel.HomeImprovements=true;
            Recruit(lot,guest);
            CompletedHouse(guest);
            // The chosen home may be across the valley from the original invitation.
            foreach(var town in Villages)if(town.MovingGuest==guest.Identity){
                town.MovingGuest=null;town.NextArrivalDay=MarketDay+1;
            }
        }else if(lot.Parcel.HomeOwner is {} owner){
            CompletedHouse(ResidentsAndFormer().FirstOrDefault(t=>t.Identity==owner));
        }
    }
    int buildingDebt,roundRobin;
    bool scheduled;
    bool nearbyWork;
    public long VillagePulse {get;private set;}
    int interval,catchIndex;
    Cell? lastVisit,secondVisit;
    const int maxCatch=600000;
    // Sample residency once a second. A fast flyover leaves the saved clock
    // untouched. One outstanding six-second job shares each live pulse.
    public bool UpdateVillage(int ms,ExplorerState player,ExplorerState[] players,long utc,ExplorerState? second=null){
        if(lots.Count==0 || ms<=0)return false;
        scheduled=true;
        try{
            bool changed=AdvanceOutings(ms,players,second==null?player:null);
            bool Enter(ExplorerState visitor){
                int seat=Array.IndexOf(players,visitor);
                if(seat is <0 or >1 || Lot(Cell.At(visitor.Feet)) is not {} plot || (plot.SeenBy & (1<<seat))!=0)return false;
                plot.SeenBy|=1<<seat;return true;
            }
            changed|=Enter(player);
            if(second!=null)changed|=Enter(second);
            interval+=Math.Min(ms,1000);
            if(interval>=1000){
                interval-=1000;VillagePulse++;
                var here=Cell.At(player.Feet);
                bool settled=lastVisit is Cell old && InRange(old,here,6);
                lastVisit=here;
                int range=16*Math.Max(1,player.HorizontalRegions);
                var there=second==null?default:Cell.At(second.Feet);
                bool settledThere=second!=null && secondVisit is Cell prior && InRange(prior,there,6);
                secondVisit=second==null?null:there;
                nearbyWork=false;
                foreach(var lot in lots){
                    bool near=(settled || lot.Awake) && InRange(lot.Front,here,range);
                    if(!near && second!=null && (settledThere || lot.Awake))
                        near=InRange(lot.Front,there,16*Math.Max(1,second.HorizontalRegions));
                    if(!near){lot.Awake=false;continue;}
                    if(!lot.Awake && lot.Epoch>0 && utc>lot.Epoch){
                        lot.Owed=(int)Math.Min(maxCatch,lot.Owed+Math.Min(maxCatch,utc-lot.Epoch));
                    }
                    lot.Awake=true;lot.Epoch=utc;nearbyWork=true;
                }
                if(!nearbyWork)return VillageLife(1000) | changed;
                changed|=VillageLife(1000) | GrowVillages(1000,players) | VillageWork(1000,players);
                for(int i=0;i<lots.Count;i++){
                    catchIndex%=lots.Count;
                    var site=lots[catchIndex++];
                    if(!site.Awake || site.Owed<=0)continue;
                    int slice=Math.Min(6000,site.Owed);site.Owed-=slice;
                    GrowVillages(slice,players,site);VillageWork(slice,players,site);changed=true;break;
                }
            }
            return nearbyWork && AdvanceVillage(ms,players) || changed;
        }finally{scheduled=false;}
    }
    public bool AdvanceVillage(int ms,ExplorerState[] players){
        if(lots.Count==0 || ms<=0)return false;
        bool changed=!scheduled && (AdvanceOutings(ms,players) | VillageLife(ms) | GrowVillages(ms,players) | VillageWork(ms,players));
        buildingDebt=Math.Min(300,buildingDebt+Math.Min(ms,300));
        if(buildingDebt<100)return changed;
        buildingDebt-=100;
        if(wards.Values.Any(w=>w.Flatten))foreach(var l in lots)if(l.Phase==BuildPhase.Supplies && l.DirtNeeded>0){
            PullFlattenDirt(l);
            if(Paid(l)){l.Phase=BuildPhase.Building;changed=true;}
        }
        // A shared budget caps chunk invalidations even when many sites are active.
        int budget=8;
        for(int i=0;i<lots.Count && budget>0;i++){
            roundRobin%=lots.Count;
            var lot=lots[roundRobin++];
            if(scheduled && !lot.Awake)continue;
            if(lot.Phase==BuildPhase.Open){changed|=Repair(lot,players,ref budget);continue;}
            if(lot.Phase is not (BuildPhase.Packing or BuildPhase.Building))continue;
            var steps=lot.Parcel.Plan.Steps;
            if(lot.Phase==BuildPhase.Packing){
                while(budget>0 && lot.Installed>0){
                    Set(lot.Front+lot.Parcel.Contents[--lot.Installed].Offset,Air);budget--;changed=true;
                }
                while(budget>0 && lot.Completed>0){
                    Set(lot.Front+steps[--lot.Completed].Key,Air);budget--;changed=true;
                }
                // Lift temporary foundations and mill basins in the same budget as the frame.
                if(lot.Completed==0 && lot.Parcel.Plan.RestoreGround){
                    while(lot.Graded>0 && budget>0){
                        var cut=lot.Grade[lot.Graded-1];
                        if(cut.Offset.Y<0 && cut.After==Air){
                            var cell=lot.Front+cut.Offset;
                            if(players.Any(p=>p.Touches(cell)) || Animals.Occupied(cell))break;
                            Set(cell,cut.Before);
                            // The survey accepted only unmodified terrain at these coordinates.
                            changes[cell.Region].Remove(cell);
                        }
                        lot.Graded--;budget--;changed=true;
                    }
                    if(lot.Graded>0)continue;
                }
                if(lot.Completed==0)lot.Phase=BuildPhase.Packed;
            }else if(lot.Phase==BuildPhase.Building){
                if(MoveInBlocked(lot))continue;
                if(lot.Community is Cell centre && wards.Count!=0 &&
                    Ground(lot.Front,lot.Parcel.Plan).Any(c=>Warded(c+new Cell(0,-1,0),lot.Parcel.Plan.Height+1,
                        (Lot(centre)?.Staff.FirstOrDefault()?.Look??-1)+1)))continue;
                if(lot.Graded<lot.Grade.Count){
                    changed|=PrepareGround(lot,players,ref budget);
                    if(lot.Graded<lot.Grade.Count)continue;
                }
                while(budget>0 && lot.Completed<steps.Length){
                    var step=steps[lot.Completed];var cell=lot.Front+step.Key;
                    if(players.Any(p=>p.Touches(cell)) || Animals.Occupied(cell) || Block(cell)!=Air)break;
                    var plan=lot.Parcel.Plan;
                    if(plan.Shapes.TryGetValue(step.Key,out var shape))SetDesign(cell,shape);
                    else{
                        if(Wheel(step.Value) && !WheelSpaceFree(cell,step.Value,plan.Across.Contains(step.Key),players))break;
                        Set(cell,step.Value,shaftX:plan.Across.Contains(step.Key));
                        if(Wheel(step.Value))ColonyLayout.FitWheel(DriveAt(cell)!);
                    }
                    lot.Completed++;budget--;changed=true;
                }
                if(lot.Completed!=steps.Length)continue;
                while(budget>0 && lot.Installed<lot.Parcel.Contents.Count){
                    var fixture=lot.Parcel.Contents[lot.Installed];var cell=lot.Front+fixture.Offset;
                    if(players.Any(p=>p.Touches(cell)) || Animals.Occupied(cell) || Block(cell)!=Air)break;
                    if(ColonyBlocks.Decor(fixture.Kind))SetDesign(cell,ColonyBlocks.Shape(fixture.Kind,fixture.Pose),fixture.Kind);
                    else Set(cell,fixture.Kind);
                    lot.Installed++;budget--;changed=true;
                }
                if(budget>=2 && lot.Installed==lot.Parcel.Contents.Count &&
                    !Animals.Occupied(lot.Sign) && !Animals.Occupied(lot.Store) &&
                    !players.Any(p=>p.Touches(lot.Sign) || p.Touches(lot.Store))){
                    FinishBuilding(lot);budget-=2;changed=true;
                }
            }
        }
        return changed;
    }
    internal void RestoreLots(VillageLot[]? saved){
        foreach(var lot in saved??[]){
            if(lot?.Parcel==null || !lot.Parcel.Valid() || !Inside(lot.Front) || !Enum.IsDefined(lot.Phase) ||
               lot.Openings==null || lot.Phase!=BuildPhase.Open && (lot.Editing || lot.Openings.Count!=0) ||
               lot.Openings.Any(c=>!lot.Parcel.Plan.Blocks.ContainsKey(c)) ||
               lot.SeenBy is <0 or >3 || !ValidGrade(lot) || lot.RaidClock is <0 or >=300000 || lot.Recovery is <0 or >30000 ||
               !FieldChoices.Contains(lot.FieldSeed) || !KitchenChoices.Contains(lot.Bake) || !SmithChoices.Contains(lot.Smelt) ||
               lot.Bed is <0 or >=6 || lot.FishingBreaks && !lot.CanFish ||
               lot.WorkTime is <0 or >=6000 || lot.FlourMisses is <0 or >VillageLot.FlourThreshold ||
               !Enum.IsDefined(lot.Training) || lot.Training!=DrillOrder.Mixed && lot.Parcel.Design!=VillagePlan.TrainingGround ||
               lot.NextStop<0 || lot.Progress is <0 or >=60000 || lot.HomeTime is <0 or >=30000 ||
               lot.UpgradeTicks<0 || lot.UpgradeTicks>lot.UpgradeDuration || lot.UpgradeSample is <0 or >long.MaxValue/2 ||
               lot.Epoch<0 || lot.Owed is <0 or >maxCatch || lot.Installed<0 || lot.Installed>lot.Parcel.Contents.Count ||
               lot.From is Cell a && !Inside(a) || lot.To is Cell bEnd && !Inside(bEnd) ||
               lot.Deliveries is {} runs && (runs.Count>lot.Parcel.Capacity || runs.Any(pair=>pair.Key==Guid.Empty ||
                   pair.Value is not {Count:>=1 and <=8} run || !CourierItem(run.Item) ||
                   run.From==run.To || !Inside(run.From) || !Inside(run.To) ||
                   run.Legs is {} legs && (legs.Length!=3 || legs.Any(ms=>ms is <2000 or >600000)) || run.Done<0 || run.Done>=run.Cycles)) ||
               lot.Staff==null || lot.Staff.Count>lot.Parcel.Capacity || lot.Staff.Any(t=>!VillagePlan.ValidTenant(t)) ||
               lot.ShopChest && (!lot.HasShop || lot.Phase!=BuildPhase.Open) ||
               lot.Hidden && lot.Phase!=BuildPhase.Open || lot.Completed<0 || lot.Completed>lot.Parcel.Plan.Steps.Length ||
               Block(lot.Mail)!=(lot.Hidden?Air:Letterbox) || lot.Phase==BuildPhase.Open!=(Block(lot.Sign)==VillageSign) ||
               lot.Phase==BuildPhase.Open && (lot.Completed!=lot.Parcel.Plan.Steps.Length || Block(lot.Store)!=Chest) ||
               lot.Phase is BuildPhase.Packed or BuildPhase.Supplies && lot.Completed!=0)
                throw new InvalidDataException("Invalid village lot");
            RegisterLot(lot);
            foreach(var b in lot.Parcel.Contents.Take(lot.Installed))
                if(Block(lot.Front+b.Offset)!=b.Kind)throw new InvalidDataException("Missing furnishing");
            // An open building may have gaps or player blocks in it: that is damage, repaired later.
            if(lot.Phase!=BuildPhase.Open)foreach(var b in lot.Parcel.Plan.Steps.Take(lot.Completed))
                if(Block(lot.Front+b.Key)!=b.Value || lot.Parcel.Plan.Shapes.TryGetValue(b.Key,out var expected) && !expected.Equals(DesignAt(lot.Front+b.Key)))throw new InvalidDataException("Missing structure part");
        }
    }
}

public sealed partial class ExplorerState
{
    public string? Deploy(Valley land,Cell front,ExplorerState[] players,int design,int style,int level,bool packed){
        if(design<0 || design>=VillagePlan.Names.Length || style is <0 or >2 || level<1 || level>VillagePlan.MaxLevel(design))return "Choose a design";
        var original=packed?Fitted(Letterbox)?.Building:null;
        if(packed && (original==null || Bag.GetValueOrDefault(Letterbox)<1))return "Select the packed letterbox";
        if(!packed && Held()!=BuilderHammer)return "Hold the builder hammer";
        var next=new Parcel{Design=design,Style=style,Level=level,Account=original?.Account??new(),
            WindPlan=Parcel.UseWindPlan(design,original?.Design,original?.WindPlan),
            PackedTreasury=original?.PackedTreasury??0,PaidWood=original?.PaidWood??0,PaidStone=original?.PaidStone??0,
            Relocating=original!=null && original.Design==design && original.Level>=level &&
                original.PaidWood>=original.Plan.Timber && original.PaidStone>=original.Plan.StoneCost,
            HomeImprovements=original?.HomeImprovements??false,HomeOwner=original?.HomeOwner,
            Furnished=original?.Furnished??false,Contents=original?.Contents??[],Previous=original?.Previous??[],Spoil=original?.Spoil??[],MoveIn=original?.MoveIn??false};
        if(land.StartLot(front,next,players,Creative,builder:Array.IndexOf(players,this)) is string error)return error;
        if(packed)Spend(Letterbox);
        return null;
    }
}
