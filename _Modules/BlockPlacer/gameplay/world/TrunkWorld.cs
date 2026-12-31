using static BlockPlacer.Gameplay.Tile;

namespace BlockPlacer.Gameplay;

public sealed partial class Valley
{
    public int TrunkFleet {get;private set;}
    public static IReadOnlyList<string> Terminals {get;}=Array.AsReadOnly(new[]{
        "Foundry","Shipyard","Glassworks","High Mill","Mason Yard","Sawmill","Kilns","Port"});
    static readonly Tile[] consignments=[RawIron,RawCopper,Sand,CoalPiece,Cobble,Log,Stone,RawIron];
    static Cell Hub(int i,int along,int side){
        int sign=i<4?1:-1;
        return DockAt(sign*(-1050+568*(i%4)+along),sign*(-64+side));
    }
    static IEnumerable<(int Origin,int Slot,int Target)> Services(int size){
        int[] lanes=new int[8];
        for(int n=0;n<size;n++){
            int origin=n%8,slot=lanes[origin]++;
            int target=(origin+1+slot)%8;
            if(size==12 && n>=8)target=n==8?2:0;
            yield return(origin,slot,target);
        }
    }
    static Cell Loader(int origin,int slot)=>Hub(origin,290,14*(slot+1));
    static Cell WaitingRoad(int i,int lane)=>Hub(i,27+14*lane,-156);
    static Cell Platform(int i)=>Hub(i,48,-244);
    static readonly HashSet<Cell> platforms=Enumerable.Range(0,8).Select(Platform).ToHashSet();
    static readonly HashSet<Cell> waitingRoads=Enumerable.Range(0,8)
        .SelectMany(i=>Enumerable.Range(0,4).Select(lane=>WaitingRoad(i,lane))).ToHashSet();
    HashSet<Cell>? loaders;
    bool PrivateDock(Cell at)=>platforms.Contains(at) ||
        (loaders??=Services(TrunkFleet).Select(s=>Loader(s.Origin,s.Slot)).ToHashSet()).Contains(at);
    public IEnumerable<Route> FreightEngines=>TrunkFleet==0?[]:
        Services(TrunkFleet).Select(s=>Outbound(Loader(s.Origin,s.Slot))).OfType<Route>().Where(r=>!r.Vacant);
    void LoadTrunk(){
        foreach(var (origin,slot,target) in Services(TrunkFleet))
            Feed(Loader(origin,slot),consignments[target]);
    }

    public static Expedition TrunkWorld(int size){
        if(size is not (12 or 30))throw new ArgumentOutOfRangeException(nameof(size));
        var game=new Expedition(48213,flat:true);
        var land=game.Land;
        land.TrunkFleet=size;
        var player=game.Players[0];
        player.Feet=Hub(0,274,8).Centre+new System.Numerics.Vector3(0,-.5f,0);
        player.Yaw=1.7f;player.Pitch=-.15f;
        player.Give(BuilderHammer);player.Equip(BuilderHammer);player.Give(Pick);player.Give(FreightRail,64);
        player.Give(Flagstone,20);player.Give(Chest,8);
        player.Give(GoldRack,3);player.Give(DiamondRack,3);player.Give(TrainMotor);player.Give(TrainTank);
        void Must(string? error){if(error!=null)throw new InvalidOperationException("Trunk · "+error);}
        var pads=new HashSet<Cell>();
        void Pad(Cell p){
            if(!pads.Add(p))return;
            for(int x=-3;x<=3;x++)for(int z=-3;z<=3;z++)land.Set(p+new Cell(x,-1,z),Flagstone);
            if(land.PrivateDock(p))land.TrialBay(p);else land.RailBase(p);
        }
        var roads=new List<Route>();
        void Road(Cell a,Cell b,params Guide[] guides){
            Pad(a);Pad(b);
            if(land.BuildRoute(a,b,true,guides,64,true) is string problem)
                throw new InvalidOperationException($"Trunk {a} to {b} · {problem}");
            roads.Add(land.Routes.Last(r=>r.From==a && r.To==b));
        }
        // Each T has a straight bypass. Inbound traffic turns off the main,
        // fans out, unloads and turns through 180 degrees before rejoining.
        for(int i=0;i<8;i++){
            Cell P(int x,int z=0)=>Hub(i,x,z);
            Guide G(int x,int z,int dx=1,int dz=0){
                var p=Dock(P(x,z));
                return new(p.X,p.Y,p.Z,dx,0,dz);
            }
            Guide V(int x,int z)=>G(x,z,0,1);
            var fork=P(0);var throat=P(48,-58);var platform=Platform(i);
            var join=P(176);var exit=P(396);
            Road(fork,join);
            Road(fork,throat,G(10,0),G(37,-11,1,-1),V(48,-38));
            // Two successive forks feed four berths. Leave a complete approach
            // between points, including on the way back into the platform.
            for(int lane=0;lane<4;lane++){
                int x=27+14*lane,middle=lane<2?34:62;
                var berth=WaitingRoad(i,lane);
                var fork2=P(middle,-110);var join2=P(middle,-194);
                if(lane%2==0){
                    Road(throat,fork2,V(48,-61),V(middle,-107));
                    Road(join2,platform,V(middle,-197),V(48,-241));
                }
                Road(fork2,berth,V(middle,-113),V(x,-153));
                Road(berth,join2,V(x,-159),V(middle,-191));
                Must(land.NameStation(berth,Terminals[i]+" queue"));
            }
            Must(land.NameStation(platform,Terminals[i]));
            var bend=P(128,-176);
            Road(platform,bend,V(48,-252),G(60,-280,1,-1),G(88,-292),G(116,-280,1,1),V(128,-252));
            Road(bend,join,V(128,-38),G(139,-11,1,1),G(166,0));
            var slots=Services(size).Where(s=>s.Origin==i).ToArray();
            // A ladder, with the outside siding peeling away first.
            int Split(int slot)=>236-14*slot;
            int Merge(int slot)=>336+14*slot;
            var spine=new[]{176}.Concat(slots.Select(s=>Split(s.Slot)).Reverse())
                .Concat(slots.Select(s=>Merge(s.Slot))).Append(396).ToArray();
            for(int k=1;k<spine.Length;k++)Road(P(spine[k-1]),P(spine[k]));
            foreach(var (_,slot,target) in slots){
                int z=14*(slot+1);
                var home=Loader(i,slot);
                Pad(home);
                land.Set(Reserve(home),Chest);land.Contents(Reserve(home))![consignments[target]]=960;
                int a=Split(slot),b=Merge(slot);
                Road(P(a),home,G(a+2,0),G(288,z));
                Road(home,P(b),G(292,z),G(b-2,0));
            }
            var next=Hub((i+1)%8,0,0);
            if(i%4!=3)Road(exit,next);
            else Road(exit,next,G(408,0),G(453,19,1,1),V(472,64),G(453,109,-1,1),G(408,128));
        }
        foreach(var line in roads){
            if(line.Length==172){
                foreach(float signal in new[]{30,66,106,142})Must(land.FitRail(line,new(signal,FittingKind.Signal)));
                continue;
            }
            if(line.Length<16)continue; // A short throat is protected by the approach signal.
            float at=line.Length/2;
            if(!Enumerable.Range(0,(int)(line.Length*.8f)).Any(n=>
                land.FitRail(line,new(at+(n%2==0?n/2:-(n+1)/2),FittingKind.Signal))==null))
                throw new InvalidOperationException($"No clear signal on {line.From} to {line.To}");
        }
        foreach(var (origin,slot,target) in Services(size)){
            var home=Loader(origin,slot);
            Must(land.SetDelivery(home,Terminals[target],Terminals[target]+" queue",false));
        }
        PrepareRailTrial(player,land.FreightEngines);
        land.freightPulses=FreightPeriod;land.LoadTrunk();
        return game;
    }
}
