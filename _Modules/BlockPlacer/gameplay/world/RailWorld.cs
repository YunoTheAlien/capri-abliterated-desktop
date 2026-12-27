using static BlockPlacer.Gameplay.Tile;
using static BlockPlacer.Gameplay.Valley.FittingKind;

namespace BlockPlacer.Gameplay;

// The freight trial has its own profile. Only that world's factory saves a timetable.
public sealed partial class Valley
{
    // Unstaffed junctions are masonry, without an inventory or chest mesh.
    void RailBase(Cell at)=>Set(at,Flagstone);
    bool RailPort(Cell at)=>freightStops.ContainsKey(at) || !sockets.Contains(at) && Contents(at)!=null ||
        !stopPads.ContainsKey(at) && Block(at)==Flagstone;
    const int FreightPeriod=60000/PulseMs;
    int? freightPulses;
    public int? NextFreightSeconds=>freightPulses is int n?(n*PulseMs+999)/1000:null;
    static readonly (int X,int Z,Tile Cargo,Tile Source,string Name)[] depots=[
        (-90,0,RawIron,Iron,"Iron mine"),(-90,26,RawCopper,Copper,"Copper mine"),
        (-40,-64,CoalPiece,Coal,"Coal pit"),(0,-104,Log,Log,"Timber camp"),
        (-78,84,Cobble,Stone,"Quarry"),(78,84,Sand,Sand,"Sand bank"),
        (110,-72,RawIron,Iron,"East mine"),(100,-92,CoalPiece,Coal,"East pit")];
    static Cell DockAt(int x,int z)=>new(x,16,z);
    static Cell Reserve(Cell p)=>p+(p.X==0?new Cell(3,0,0):new Cell(0,0,3));

    // One small batch per minute from a real, finite reserve. A blocked loading chest
    // keeps its previous batch. A player can refill a mine or remove a stop.
    void LoadDepots(){
        if(TrunkFleet!=0){LoadTrunk();return;}
        foreach(var (x,z,item,_,_) in depots)Feed(DockAt(x,z),item);
    }
    void Feed(Cell at,Tile item){
        if(Outbound(at) is not {Rail:true} || Contents(CargoAt(at)) is not {} load || load.Count!=0 ||
            Contents(Reserve(at)) is not {} supply || !supply.TryGetValue(item,out int left) || left<=0)return;
        int n=Math.Min(4,left);
        if(n==left)supply.Remove(item);else supply[item]=left-n;
        load[item]=n;CargoRevision++;
    }
    static void PrepareRailTrial(ExplorerState player,IEnumerable<Route> engines){
        player.Give(CoalPiece,16);player.Give(Charcoal,16);player.Give(Coke,16);
        foreach(var engine in engines)engine.FuelRange=24*FuelDistance(Coke);
    }

    public static Expedition RailWorld(){
        var game=new Expedition(48213,flat:true);
        var land=game.Land;
        var player=game.Players[0];
        player.Feet=new(-85.5f,16,4.5f);player.Yaw=-.42f;player.Pitch=-.23f;
        player.Give(BuilderHammer);player.Equip(BuilderHammer);
        player.Give(Pick);player.Give(FreightRail,64);
        void Must(string? error){if(error!=null)throw new InvalidOperationException("Rail world · "+error);}
        land.freightPulses=FreightPeriod;
        void Pad(Cell at,bool storage=true){
            for(int x=-2;x<=2;x++)for(int z=-2;z<=3;z++)land.Set(at+new Cell(x,-1,z),Flagstone);
            if(storage)land.TrialBay(at);else land.RailBase(at);
        }
        Route Track(Cell a,Cell b,bool heavy=false,params Guide[] guides){
            Must(land.BuildRoute(a,b,true,guides,50,heavy));
            return land.Routes.Last(r=>r.From==a && r.To==b);
        }
        Guide Rail(int x,int z,int dx=1,int dz=0){
            var p=Dock(DockAt(x,z));
            return new(p.X,p.Y,p.Z,dx,0,dz);
        }
        foreach(var (x,z,item,source,_) in depots){
            var at=DockAt(x,z);
            Pad(at);land.Set(Reserve(at),Chest);land.Contents(Reserve(at))![item]=960;
            for(int i=-4;i<=4;i++)for(int j=5;j<=8;j++){
                if(x==0 && Math.Abs(i)<2)continue;
                int h=(i*i+j*7+z+110)%3;
                land.Set(at+new Cell(i,-1,j),h==0?source:Stone);
                if(j>=7)for(int k=0;k<=h;k++)land.Set(at+new Cell(i,k,j),k==h?source:Stone);
            }
        }
        // Two off-line waiting berths feed one platform. Neither bay unloads.
        var iron=DockAt(-90,0);var copper=DockAt(-90,26);
        var bayA=DockAt(-28,0);var bayB=DockAt(-28,26);var furnace=DockAt(90,0);
        Pad(bayA,false);Pad(bayB,false);Pad(furnace);
        Track(iron,bayA,true);Track(copper,bayB,true);
        Track(bayA,furnace,true);
        Track(bayB,furnace,true,Rail(-8,26),Rail(66,0));
        Must(land.NameStation(bayA,"Ore queue"));Must(land.NameStation(bayB,"Ore queue"));
        Must(land.NameStation(furnace,"Smelter"));
        foreach(var from in new[]{iron,copper}){
            Must(land.SetRailStation(from,"Smelter"));Must(land.SetRailQueue(from,"Ore queue"));
            Must(land.SetTrainGroup(from,"Ore"));
        }

        // A protected diamond with full-length approaches.
        var port=DockAt(40,-64);var mill=DockAt(0,-24);Pad(port);Pad(mill);
        var coal=Track(DockAt(-40,-64),port);var logs=Track(DockAt(0,-104),mill);
        Must(land.NameStation(port,"Fuel yard"));Must(land.NameStation(mill,"Sawmill"));
        land.PlaceSignals(coal);land.PlaceSignals(logs);

        // The east and west services share the approaches and pass on separate branches.
        // Separate receiving platforms leave each loading dock clear for the other return.
        foreach(int s in new[]{1,-1}){
            var source=DockAt(-78*s,84);
            var end=DockAt(78*s,84+14*s);
            Pad(end);
            var name=s==1?"Stone yard":"Glassworks";
            // Exact common centreline between the two sets of points on each approach.
            Track(source,end,false,Rail(-48*s,84),Rail(-32*s,84),Rail(-12*s,84+6*s),
                Rail(12*s,84+6*s),Rail(32*s,84),Rail(48*s,84),Rail(76*s,84+14*s));
            Must(land.NameStation(end,name));
            var line=land.Outbound(source)!;
            Must(land.FitRail(line,new(line.Length/2-10,Signal)));
            Must(land.FitRail(line,new(line.Length/2+10,Follower)));
            var relay=DockAt(0,84+44*s);Pad(relay,false);
            var loop=Track(end,relay,false,Rail(90*s,84+14*s),Rail(101*s,84+18*s,1,1),
                Rail(105*s,84+29*s,0,1),Rail(101*s,84+40*s,-1,1),Rail(90*s,84+44*s));
            var home=Track(relay,source,false,Rail(-90*s,84+44*s),Rail(-106*s,84+38*s,-1,-1),
                Rail(-112*s,84+22*s,0,1),Rail(-106*s,84+6*s,1,-1),Rail(-90*s,84));
            Must(land.FitRail(loop,new(loop.Length/2,Signal)));
            Must(land.FitRail(home,new(home.Length/2,Signal)));
            Must(land.SetRailStation(source,name));
        }

        // Right-only outbound. After unloading continue through the yard and around to home.
        var mine=DockAt(110,-72);var works=DockAt(182,-72);var yard=DockAt(206,-72);
        Pad(works);Pad(yard,false);
        var outLine=Track(mine,works);
        Track(works,yard);
        var homeBend=DockAt(158,-112);Pad(homeBend,false);
        var eastReturn=Track(yard,homeBend,false,Rail(218,-72),Rail(232,-78,1,-1),Rail(238,-92,0,-1),
            Rail(232,-106,-1,-1),Rail(218,-112));
        Must(land.FitRail(eastReturn,new(58,Signal)));
        Track(homeBend,mine,false,Rail(100,-112),Rail(86,-106,-1,1),
            Rail(80,-92,0,1),Rail(86,-78,1,1),Rail(100,-72));
        // Coal uses the same tangent through the throat, then peels off before the iron platform.
        var kiln=DockAt(196,-92);Pad(kiln);
        var coalSpur=Track(DockAt(100,-92),kiln,false,Rail(105,-92),Rail(132,-72),Rail(158,-72),Rail(190,-92));
        Must(land.NameStation(kiln,"Kiln"));
        // A diverted iron train can leave the kiln forward and rejoin the return track.
        var relief=Track(kiln,homeBend,false,Rail(202,-92),Rail(209,-95,1,-1),Rail(212,-102,0,-1),
            Rail(209,-109,-1,-1),Rail(202,-112));
        Must(land.FitRail(relief,new(10,Signal)));
        land.PlaceSignals(coalSpur);
        Must(land.FitRail(outLine,new(8,Signal)));
        Must(land.NameStation(works,"East works"));Must(land.SetRailStation(mine,"East works"));
        foreach(var (x,z,_,_,name) in depots)Must(land.NameStation(DockAt(x,z),name));
        land.freightPulses=FreightPeriod;land.LoadDepots();
        PrepareRailTrial(player,depots.Select(d=>land.Outbound(DockAt(d.X,d.Z))!));
        // The coal shuttle starts empty and runs from the platforms' finite fuel supply.
        land.Outbound(DockAt(-40,-64))!.FuelRange=0;
        player.Give(Flagstone,10);player.Give(Chest,4);
        return game;
    }
}
