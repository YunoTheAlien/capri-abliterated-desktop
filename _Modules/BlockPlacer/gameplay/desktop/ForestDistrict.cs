using System.Windows.Media.Media3D;
using System.Numerics;
using BlockPlacer.Rendering;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

// Metres in a continuous review world. Save IDs stay in the live Town map.
// A lot owns its render layers and its complete collision geometry separately.
internal sealed class ForestDistrict
{
    internal enum Face { Solid,North,East,South,West,Roof,OfficeWest,OfficeSouth,Bath,ScreenX,ScreenZ,FlightUp,FlightDown,LowerRoof }
    internal sealed class Lot(string name,int x,int z,KyotoKitchen kit,double left,double top,double right,double bottom,bool home=false){
        internal readonly string Name=name;
        internal readonly int X=x,Z=z;
        internal readonly KyotoKitchen Kit=kit;
        internal readonly List<(Face face,int storey,Model3D model)> Layers=[];
        internal readonly bool Home=home;
        internal bool Inside(double px,double pz)=>px>=X+left && px<X+right && pz>=Z+top && pz<Z+bottom &&
            (!Home || (px>=X+11.8 || pz<Z+10.25) && (px>=X+6.7 || pz>=Z-.25));
        static (Face,int,int) HouseLayer(KyotoKitchen.Part p){
            string g=p.Group;
            if(g is "kawara" or "flashing" && p.Y<5500)return (Face.LowerRoof,0,0);
            if(g is "kawara" or "ceiling" or "flashing")return (Face.Roof,0,0);
            if(g=="stair-up")return (Face.FlightUp,0,0);
            if(g=="stair-down")return (Face.FlightDown,-1,0);
            int floor=(int)Math.Floor((p.Y+76)/3000d);
            bool post=g.StartsWith("post:");
            if(post || g.StartsWith("wall") || g is "hall-lantern" or "street-lattice" or "street-entry" or "kitchen-upper"
                or "kitchen-tiles" or "range-hood" or "condiments" or "tongs" or "workshop-clamps" or "bedside-art"){
                bool alongZ=g.StartsWith("wall1") || g.StartsWith("wall3") || g is "wall-hall-side" or "wall-study"
                    || post && p.X is <100 or >17800;
                return (alongZ?Face.ScreenX:Face.ScreenZ,floor,(int)Math.Round((alongZ?p.X+p.W*.5:p.Z+p.D*.5)/1000));
            }
            return (Face.Solid,floor,0);
        }
        static Face Layer(KyotoKitchen.Part p)=>p.Group switch{
            "kawara" or "rafters" or "tiles" or "drain" or "roof" or "stack" or "canopy"=>Face.Roof,
            "north" or "rear" or "back" or "order-tags" or "mill-tools" or "rack" or "hanging"=>Face.North,
            "west" or "left-side" or "apron"=>Face.West,
            "east" or "right-side"=>Face.East,
            "south" or "front" or "street" when p.Y+p.H>20=>Face.South,
            "office-west"=>Face.OfficeWest,"office-south" or "divider"=>Face.OfficeSouth,
            "bath-screen"=>Face.Bath,
            _=>Face.Solid};
        internal void Install(Valley land,HashSet<Cell> occupied){
            if(Home)Kit.ClearCellar(land,X,Z);
            foreach(var (local,block) in Kit.Blocks()){
                var at=new Cell(X+local.X,local.Y,Z+local.Z);
                if(!occupied.Add(at))throw new InvalidOperationException($"Lot collision at {Name} {at}");
                land.SetDesign(at,block);
            }
            foreach(var batch in Kit.Parts.GroupBy(p=>Home?HouseLayer(p):(Layer(p),0,0))){
                var model=new Model3DGroup{Children={Paint(batch)},Transform=new TranslateTransform3D(X,Kit.Lift/1000d,Z)};
                model.Freeze();
                Layers.Add((batch.Key.Item1,batch.Key.Item2,model));
            }
        }
        internal static bool Visible(Face f,bool cut,double yaw,Vector3 feet,Rect3D bounds){
            if(!cut || f==Face.Solid)return true;
            return f switch{
                Face.FlightUp or Face.FlightDown=>true,
                Face.ScreenX=>(bounds.X+bounds.SizeX/2-feet.X)*Math.Sin(yaw)<=.005,
                Face.ScreenZ or Face.OfficeSouth=>(bounds.Z+bounds.SizeZ/2-feet.Z)*Math.Cos(yaw)<=.005,
                Face.OfficeWest or Face.Bath=>(bounds.X+bounds.SizeX/2-feet.X)*Math.Sin(yaw)<=.005 ||
                    feet.Z>bounds.Z+bounds.SizeZ && Math.Cos(yaw)>=0 ||
                    feet.Z<bounds.Z && Math.Cos(yaw)<=0,
                Face.South=>Math.Cos(yaw)<=.005,
                Face.North=>Math.Cos(yaw)>=-.005,
                Face.East=>Math.Sin(yaw)<=.005,
                Face.West=>Math.Sin(yaw)>=-.005,
                _=>false};
        }
    }
    // Bake neighbouring painted parts in small atlas pages. Keep a long beam
    // whole here. Only the collision representation needs cuts at metre lines.
    internal static Model3DGroup Paint(IEnumerable<KyotoKitchen.Part> parts,bool leaves=false){
        var group=new Model3DGroup();
        foreach(var batch in parts.Chunk(64)){
            var boxes=batch.Select(p=>new Explorer.Box("base","block",
                Matrix4x4.CreateTranslation((p.X+p.W*.5f)/1000,(p.Y+p.H*.5f)/1000,(p.Z+p.D*.5f)/1000),
                new Vector3(p.W,p.H,p.D)/1000,p.Paint,(BlockShape)p.Form));
            group.Children.Add(ExplorerModel.Bake(boxes,false,small:leaves || batch.All(p=>p.Y+p.H<=3))[""]);
        }
        group.Freeze();
        return group;
    }
    internal readonly Valley Land=new(417){Flat=true};
    internal readonly List<Lot> Lots=[];
    internal readonly Model3D Landscape;
    internal readonly List<(int x,int z)> Outline=[];
    internal readonly ExplorerState Player=new(){Creative=true};
    internal readonly ValleyRoute[] Areas=[new(0),new(1),new(2),new(3)];
    // Keep the original stop numbers, lot indices and save junctions stable.
    internal static readonly (int Id,int X,int Z,bool North,string Name)[] Lanes=[
        (14,25,-69,false,"Kora"),(16,3,-78,false,"Lex"),(12,-15,-64,false,"Fiona"),
        (10,-39,-74,false,"Kira"),(15,-70,-67,false,"Justin"),
        (13,25,91,true,"Chesa"),(10,4,101,true,"Laura"),(16,-19,88,true,"Ren"),
        (15,-43,99,true,"Sophie"),(12,-68,86,true,"Luna")];
    internal static readonly (string Label,float X,float Z)[] Stops=[
        ("Cedar mill",6.7f,12.1f),("Log carriage",5.6f,7.77f),("Tally room",15.74f,4.07f),
        ("Mulberry joinery",35.5f,12.84f),("Lee’s smithy",-16.5f,12.93f),("Glowpool quarry",-18.5f,-12.1f),
        ("Lucy’s market",13,37.54f),("River tackle",35.5f,37.8f),("North pier",50.4f,20),
        ("Vas’s tea house",-18,37.45f),("Anna’s clinic",-18,43.33f),
        ("Clover’s garden",32,-9.6f),("Mill cottage",6,-10.58f),
        ("Cottage I",1,43.5f),("Cottage II",18,44.5f),("Cottage III",38,43.5f),("Cottage IV",-38,38.5f),
        ("Town hall",76,16.5f),("Orchard kitchen",95,37.5f),("Lantern brewery",76,43.5f),
        ("Festival court",77,33),("Cedar bridge",55,14),
        ("Neoni House",-49.5f,8.5f),("Crop beds",-56,14),
        ("Glowpool",-18.5f,-22.5f),("Lost railway",-18.5f,-22.5f),("Crystal heart",-18.5f,-22.5f),
        ("Tidebell Beach",51,39),("South pier",51,39),("Mine mouth",-18.5f,-22.5f),
        ("Cedar hollow",-57,29),("Moss lantern",76,-8),("River lights",66,26),("Fruit grove",89.5f,10),
        ("Orchard glasshouse",88,-7),
        ..Lanes.Select(h=>($"{h.Name} · "+(h.North?"Willow lane":"Pine lane"),h.X+7f,h.Z+(h.North?-3.5f:15.5f))),
        ("Laying barn",-41,14),("Quarry cutting yard",-17.5f,-19.5f)];
    internal static readonly (int Id,int X,int Z,bool North)[] Homes=[
        (10,25,-25,false),(16,-1,-26,false),(12,-6,47,true),(13,11,49,true),
        (14,31,47,true),(15,-45,23,false)];
    internal ForestDistrict(){
        Lots.Add(new("Cedar mill",0,0,KyotoKitchen.Sawmill(),-.4,-.4,18.4,10.55));
        Lots.Add(new("Mulberry joinery",31,5,KyotoKitchen.WoodShop(),.56,.56,8.44,7.47));
        Lots.Add(new("Lee’s smithy",-21,5,KyotoKitchen.Smithy(),.56,.56,8.44,7.47));
        Lots.Add(new("Glowpool quarry",-27,-26,KyotoKitchen.GlowpoolCut(),-16,-3,17,15));
        Lots.Add(new("Lucy’s market",8,25,KyotoKitchen.Market().ShopFoundation(3200,true),-.3,-.3,10.3,10.4));
        Lots.Add(new("River tackle",31,27,KyotoKitchen.TackleShop().ShopFoundation(3200),-.3,-.3,9.3,8.4));
        Lots.Add(new("River landings",46,18,KyotoKitchen.RiverPiers(),0,0,7,23));
        Lots.Add(new("Vas’s tea house",-24,25,KyotoKitchen.TeaHouse().ShopFoundation(3360),-.3,-.3,12.3,10.4));
        Lots.Add(new("Anna’s clinic",-24,47,KyotoKitchen.Clinic().ShopFoundation(3360).NorthFacing(12000,12000),-.3,-.3,12.3,12.4));
        int stop=11;
        foreach(var (id,x,z,north) in Homes){
            var house=KyotoKitchen.Cottage(id).ShopFoundation(3360);
            Lots.Add(new(Stops[stop++].Label,x,z,north?house.NorthFacing(14000,12000):house,-.3,-.3,14.3,12.4));
        }
        Lots.Add(new("Town hall",69,1,KyotoKitchen.AssemblyHall().ShopFoundation(3960),-.3,-.3,14.3,12.4));
        Lots.Add(new("Orchard kitchen",89,23,KyotoKitchen.OrchardKitchen().ShopFoundation(3360),-.3,-.3,12.3,11.4));
        Lots.Add(new("Lantern brewery",70,47,KyotoKitchen.Brewery().ShopFoundation(3360).NorthFacing(12000,12000),-.3,-.4,12.3,12.3));
        Lots.Add(new("Festival court",70,22,KyotoKitchen.Festival(),0,0,14,14));
        Lots.Add(new("River bridges",46,0,KyotoKitchen.Bridges(),0,0,0,0));
        Lots.Add(new("Neoni House",-55,-5,KyotoKitchen.Home(),-.25,-1.25,18.25,15.25,true));
        Lots.Add(new("Garden",-59,11,KyotoKitchen.Farm(),0,0,6,2));
        Lots.Add(new("Cedar hollow",-53,29,KyotoKitchen.Clearing(false),-8,-7,2,4));
        Lots.Add(new("Moss lantern",77,-12,KyotoKitchen.Clearing(true),-5,-2,4,5));
        Lots.Add(new("Orchard glasshouse",85,-15,KyotoKitchen.HerbHouse(),0,0,6,6));
        foreach(var (id,x,z,north,name) in Lanes){
            var house=KyotoKitchen.Cottage(id).ShopFoundation(3360);
            Lots.Add(new(name+"’s house",x,z,north?house.NorthFacing(14000,12000):house,-.3,-.3,14.3,12.4));
        }
        Lots.Add(new("Tributary crossings",0,0,KyotoKitchen.Footbridges(),0,0,0,0));
        HashSet<Cell> occupied=[];
        KyotoKitchen.Excavate(Land);
        foreach(var lot in Lots)lot.Install(Land,occupied);
        Landscape=TownLandscape.Make(Land,occupied,Outline);
        Jump(0);
    }
    internal void Jump(int index){
        var s=Stops[index];
        Player.Feet=new(s.X,KyotoKitchen.RaisedFloor+.015f,s.Z);
        Player.Walk(Land,.25f,default);
        Player.Walk(Land,.12f,default);
    }
    internal int AtLot()=>Lots.FindIndex(l=>l.Inside(Player.Feet.X,Player.Feet.Z));
    internal void Step(float dt,float yaw,System.Numerics.Vector2 input){
        var before=Player.Feet;
        Player.Yaw=yaw;
        Player.Walk(Land,dt,input);
        var p=Player.Feet;
        if(!OnLand(p))Player.Feet=before;
    }
    internal static bool OnLand(Vector3 p){
        bool deck=p.Z is >=18.31f and <=21.69f or >=37.31f and <=40.69f;
        bool crossing=TownLandscape.Crossings.Any(mid=>Math.Abs(p.Z-mid)<=1.69f);
        int row=(int)Math.Floor(p.Z);
        return TownLandscape.Inland(p.X,p.Z)>=3 && TownLandscape.Dry(p.X,p.Z) &&
            (crossing || p.X<=(deck?52.69:TownLandscape.WestBank(row)-.31) || p.X>=TownLandscape.Bank(row)+.31);
    }
}
