namespace NeoniWorld;

static class Checks {
    static void Check(bool success,string task){
        if(!success)throw new InvalidOperationException(task);
    }
    static void CheckTown(){
        if(KoraRig.Available)KoraRig.Shared.Value.Check();
        Check(District.Homes.Length==17&&District.Homes.DistinctBy(h=>h.Owner).Count()==17,"Households");
        var plots=Yards.Start();
        Check(plots.Valid(),"Invalid starter plots");
        var copy=Yards.Decode(System.Text.Json.JsonSerializer.Serialize(plots));
        Check(copy.Items.SequenceEqual(plots.Items),"Plot save");
        foreach(var h in District.Homes){
            for(int x=0;x<=12;x++)for(int z=0;z<=8;z++){
                P p=new(h.YardX+x,h.YardZ+z);
                Check(District.Dry(p.X,p.Y),h.Owner+" water "+p);
                Check(!Roads.Near(p.X,p.Y,0),h.Owner+" road "+p);
                Check(!District.Lots.Any(other=>other!=h&&other.Reserved(p.X,p.Y)),h.Owner+" overlap "+p);
                Check(p.X>Scene.Foot(p.Y),h.Owner+" ridge");
            }
            Check(Roads.Near(h.MidX,h.GateZ,0),h.Owner+" gate");
            foreach(var p in plots.Items.Where(p=>p.Owner==h.Owner&&p.Kind is GardenKind.Seat or GardenKind.Coop)){
                var plant=new Planting(h.Owner!,(int)p.Approach.X,(int)p.Approach.Y,GardenKind.Tree);
                Check(plots.TryEdit(plant)==null,h.Owner+" access");
            }
        }
        foreach(var lot in District.Lots){
            Check(!lot.Near(District.Stage.X,District.Stage.Y,9),lot.Name+" stage");
            for(int x=lot.X;x<=lot.X+lot.W;x++)for(int z=lot.Z;z<=lot.Z+lot.D;z++)
                Check(District.Dry(x,z),lot.Name+" water");
            foreach(var path in Roads.Paths)foreach(var p in path.Points){
                if(Abs(p.X-lot.MidX)<.01f&&Abs(p.Y-lot.DoorZ)<1.9f)continue;
                Check(!lot.Near(p.X,p.Y,path.Width/2-.05f),lot.Name+" road "+p);
            }
        }
        for(int r=0;r<4;r++){
            var empty=new Yards();
            Planting coop=new("Cherry",5,4,GardenKind.Coop,r);
            var test=empty.TryEdit(coop)!;
            Check(test!=null&&coop.Cells().Count()==4,"Coop rotation");
            P a=coop.Approach;
            Check(test!.TryEdit(new("Cherry",(int)a.X,(int)a.Y,GardenKind.Light))==null,"Coop door");
            var move=test.TryEdit(coop with {X=8},coop);
            Check(move?.Items.Single().X==8,"Move coop");
            Check(test.TryEdit(coop with {Kind=GardenKind.Crops})==null,"Crop overlap");
            Check(empty.TryEdit(coop with {X=r<2?11:0,Z=r<2?0:7,Kind=GardenKind.Crops})==null,"Crop bounds");
        }
        Console.WriteLine("17 households, 1,632 garden tiles, entrances, stage, crops and coop rotations checked");
    }
    public static void Run(string? output){
        foreach(var p in new[]{Plan.Start(),Plan.Start(true),Plan.Compact(),Plan.Start(false,true)}){
            var route=FloorAccess.Reachable(p);
            var zones=Access.Zones(p).ToList();
            foreach(var zone in zones){
                Check(!zone.Blocked(p),"Obstructed "+zone);
                Check(route.Any(t=>P.Distance(t,zone.Center)<.45f),"Cannot reach "+zone);
            }
            Console.WriteLine($"{p.Width} x {p.Depth}    {p.Items.Count} pieces, {zones.Count} accessible zones, {route.Count} path samples");
        }
        CheckTown();
        Plan open=Plan.Start();
        Check(District.Lots.Length==28&&District.Lots.DistinctBy(l=>l.Name).Count()==28,"Town buildings");
        foreach(var lot in District.Lots)foreach(var other in District.Lots.Where(l=>l!=lot))
            Check(Abs(lot.MidX-other.MidX)>=(lot.W+other.W)*.5f||Abs(lot.MidZ-other.MidZ)>=(lot.D+other.D)*.5f,"Overlapping lots");
        foreach(var p in new[]{open,Plan.Start(true),Plan.Compact()}){
            var use=p.Copy();
            foreach(var seat in p.Items.Where(i=>i.K is Kind.Stool or Kind.Chair)){
                var dir=Library.Face(seat.R);
                var bay=Access.Zones(p).Single(a=>a.Owner==seat.Id);
                Check(P.Dot(dir,seat.Pos-bay.Center)>0,"Chair faces away from table");
                var at=seat.Pos-dir*.81f;
                var pulled=seat with {X=at.X,Z=at.Y};
                use.Put(pulled);
                Check(use.Valid(pulled),"Cannot pull out "+seat);
            }
        }
        foreach(var a in Access.Zones(open)){
            var test=open.Copy();
            test.Put(new(test.Next,Kind.Bin,a.Center.X,a.Center.Y));
            Check(!test.Sound(),$"Bypassed {a.Label} clearance");
        }
        foreach(int r in Enumerable.Range(0,4)){
            var test=Plan.Start(false,true);
            P d=Library.Face(r),at=new(5.5f,4.5f);
            test.Put(new(1,Kind.Sofa,at.X,at.Y,r));
            var slot=Access.Zones(test).Single(v=>v.Owner==1);
            Check(P.Distance(slot.Center,at+d*1.19f)<.001f&&test.Sound(),"Sofa direction");
            P front=at+d*1.85f;
            test.Put(new(2,Kind.Bin,front.X,front.Y));
            Check(!test.Sound(),"Partial intrusion");
            test.Drop(2);
            P n=at+d*1.5f;
            test.Line(new((int)n.X,(int)n.Y,d.X!=0),1,false);
            Check(!test.Sound(),"Sofa facing wall");
        }
        var plan=Plan.Start(false,true);
        plan.Line(new(3,3,true,WallType.Door),1,false);
        Check(plan.Sound(),"Interior door");
        foreach(float x in new[]{2.5f,3.5f}){
            plan.Put(new(1,Kind.Bin,x,3.5f));Check(!plan.Sound(),"Door face");plan.Drop(1);
        }
        Item elbow=new(1,Kind.Counter,.5f,.5f);
        plan.Put(elbow);plan.Put(new(2,Kind.Counter,1.5f,.5f));plan.Put(new(3,Kind.Counter,.5f,1.5f,1));
        Check(plan.Elbow(elbow)&&plan.Join(elbow,P.UnitY)?.Id==3&&plan.Join(elbow,P.UnitX)?.Id==2&&plan.Sound(),"Counter return");
        plan.Line(new(1,0,true),1,false);
        Check(plan.Join(elbow,P.UnitX)==null,"Counter crosses wall");
        plan.Line(new(1,0,true),1,true);
        Check(plan.Join(elbow,P.UnitX)!=null,"Return restored");
        Item table=new(4,Kind.Table,8,7);
        plan.Put(table);
        var vase=plan.Attach(new(5,Kind.Vase,8.5f,7));
        plan.Put(vase);plan.Put(table with {X=10,R=1});
        Check(plan.Sound()&&plan.Items[^1] is {X:10,Z:6.5f,R:1,Parent:4},"Surface rotation");
        Check(!plan.Valid(vase with {X=10.6f}),"Surface overhang");
        plan.Drop(4);Check(plan.Items.Count==3,"Surface removal");
        var studio=new Studio{Home=plan};var cam=studio.Cam;
        cam.Preset(plan,4,1.6f);cam.Set(1600,1000);
        studio.Choose(Kind.Table);studio.Position(cam.Screen(new(6,0,6)),true);
        Check(studio.Place(),"Free placement");
        studio.Choose(Kind.Chair);studio.Position(cam.Screen(new(6.5f,0,7)));
        Check(studio.Held!.R==2&&studio.Place(),"Chair docking");
        Check(studio.History(true)&&studio.History(false)&&studio.Home.Items.Count==5,"Undo and redo");
        foreach(int mode in new[]{0,1,2}){
            studio.Mode=mode;studio.Choose(Kind.Oven);studio.Position(cam.Screen(new(11.13f,0,4.12f)));
            float ticks=(studio.Held!.X-.5f)/studio.Spacing;
            Check(studio.Okay&&Abs(ticks-Round(ticks))<.001f,"Grid snap");
        }
        if(output!=null){
            string dest=Path.Combine(output,"save-test");
            studio.Save(dest);studio.History(true);
            var restored=Plan.Decode(File.ReadAllText(studio.Save(dest)));
            Check(restored.Encode()==studio.Home.Encode()&&Directory.GetFiles(Path.Combine(dest,"history")).Length>0,"Save history");
        }
    }
}
