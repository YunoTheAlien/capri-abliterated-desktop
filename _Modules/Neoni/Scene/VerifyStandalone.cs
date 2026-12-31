using System.Numerics;

namespace BlockPlacer.Workshop;

internal sealed partial class ForestWalk
{
    internal void BeginAtHouse()
    {
        int entry = Array.FindIndex(ForestDistrict.Stops, point => point.Label == "Neoni House");
        if (entry < 0) throw new InvalidDataException("House entry missing.");
        FocusStop(entry);
        var lot = world.Lots.Single(l => l.Home);
        // The fast-travel marker is in the yard. Start on the interior side of the porch.
        world.Player.Feet = new(lot.X + 5.5f, KyotoKitchen.RaisedFloor + .015f, lot.Z + 8.5f);
        world.Player.Walk(world.Land, .12f, default);
        if (Life.Furniture.Any(p => p.Contains(world.Player.Feet))) world.Jump(entry);
        yaw = 0;
        Zoom(.43);
        EnablePractice();
    }

    void VerifyHearts()
    {
        var life=new TownLife(Life.Roads);
        life.Advance(270);
        var all=new HashSet<string>();
        foreach(var p in life.People){
            life.PlayerArea=p.Area;
            life.Player=life.Position(p);
            life.Ask(p);
            life.Ask(p);
            if(p.Friendship!=1)throw new InvalidDataException("Daily chat "+p.Name);
            for(int i=0;i<=10;i++){
                p.Friendship=i*16;
                if(!all.Add(life.Story(p)))throw new InvalidDataException("Duplicate story "+p.Name);
            }
            life.Flowers++;
            life.Answer(p,'G');
            if(p.Friendship!=160)throw new InvalidDataException("Over ten hearts.");
        }
        var test=new TownLife(Life.Roads){HeartSeed=7,Time=749};
        foreach(var p in test.People)p.Friendship=80;
        var legacy=System.Text.Json.Nodes.JsonNode.Parse(test.Snapshot())!;
        foreach(var p in legacy["People"]!.AsArray()){
            p!.AsObject().Remove("Spoke");
            p["Friendship"]=4;
        }
        if(TownLife.Parse(legacy.ToJsonString(),test.Roads).People.Any(p=>p.Hearts!=4))
            throw new InvalidDataException("Lost earlier friendships.");
        var replay=TownLife.Parse(test.Snapshot(),test.Roads);
        test.Advance(1);replay.Advance(1);
        if(!replay.People.Select(p=>p.Friendship).SequenceEqual(test.People.Select(p=>p.Friendship)))
            throw new InvalidDataException("Reload changed a daily roll.");
        int lost=0;
        for(int day=3;day<1003;day++){
            test.Day=day;
            foreach(var p in test.People)p.Friendship=80;
            test.People[0].Spoke=test.People[1].LastHelp=test.People[2].LastGift=test.People[3].LastOuting=day-1;
            test.People[4].LastVisit=day-1;
            test.People[5].Friendship=0;
            test.CloseDay();
            if(test.People.Take(4).Any(p=>p.Friendship!=80) || test.People[5].Friendship!=0)
                throw new InvalidDataException("Contact protection or zero floor.");
            foreach(var p in test.People.Skip(4).Where(p=>p.Id!=5)){
                if(p.Friendship==76)lost++;
                else if(p.Friendship!=80)throw new InvalidDataException("Wrong loss.");
            }
        }
        if(lost<1900 || lost>2500)throw new InvalidDataException("Daily frequency "+lost);
        Console.Error.WriteLine($"PASS {all.Count} stories, daily contact, earlier saves, replay, {lost}/11000 quarter-heart losses");
    }

    void VerifyLearning(bool house)
    {
        if(learning!=house)throw new InvalidDataException("House mode mixed with Town.");
        if(house){
            var obstacle=new TownLife.Placement(0,0,HomeLot.X+6,HomeLot.Z+1,0);
            Life.Furniture.Add(obstacle);
            BeginPractice();
            PracticeStep(.05f,false);
            if(practising || Life.Practice?.Rice!=1 || Life.Practice.Fetched)
                throw new InvalidDataException("Practice used a blocked fridge.");
            Life.Furniture.Remove(obstacle);
            BeginPractice();
            if(!PlanKitchen(720))throw new InvalidDataException("No approach after clearing the fridge.");
            var firstGoal=goal;
            if(!PlanKitchen(720)||goal!=firstGoal||Life.Routes.Count!=0||Life.Practice is not {Rice:1,Fetched:false})
                throw new InvalidDataException("A kitchen suggestion spent food, learned an outcome or changed on replay.");
            for(int i=0;i<800 && practising && Life.Practice?.Plate!=1;i++)PracticeStep(.05f,false);
            if(Life.Practice is not {Plate:1,Rice:0,Prepared:1})
                throw new InvalidDataException($"Cooking failed at {Local} · {target} goal {goal} · {message} {Life.Practice}");
            PracticeStep(.05f,true);
            if(practising)throw new InvalidDataException("Manual movement did not take over.");
            var resume=TownLife.Parse(Life.Snapshot(),Life.Roads);
            if(resume.Practice!=Life.Practice || resume.Routes.Count!=2)throw new InvalidDataException("Recipe checkpoint lost.");
            Life.Practice=resume.Practice;
            for(int plates=1;plates<=2;plates++){
                BeginPractice();
                for(int i=0;i<800 && practising;i++)PracticeStep(.05f,false);
                if(practising || Life.Practice.Eaten!=plates || Life.Practice.Dirty!=0 ||
                    Life.Practice.Prepared!=2-plates || Life.Practice.Rice!=0)
                    throw new InvalidDataException($"Serving {plates} failed at {Local} · {target} goal {goal} · {message} {Life.Practice}");
            }
            BeginPractice();
            if(practising || Life.Routes.Sum(r=>r.Wins)!=7 || Life.Routes.Where(r=>r.Site==719).Sum(r=>r.Wins)!=1)
                throw new InvalidDataException("Replayed meal or lost an outcome.");
            Console.Error.WriteLine("PASS kitchen navigation, manual pause, reload, two meals, one cook and clean dishes");
        }else{
            VerifyHearts();
            var copy=TownLife.Parse(Life.Snapshot(),Life.Roads);
            var neighbour=copy.People[0];
            neighbour.Activity="Work";
            copy.Player=copy.Position(neighbour);
            copy.PlayerArea=neighbour.Area;
            copy.Answer(neighbour,'G');
            copy.Answer(neighbour,'G');
            var chapter=copy.Story(neighbour);
            var again=TownLife.Parse(copy.Snapshot(),copy.Roads);
            var same=again.People[0];
            again.Player=again.Position(same);
            again.PlayerArea=same.Area;
            var first=again.Story(same);
            var second=again.Story(same);
            if(again.History.Count!=1 || again.History[0].Times!=1 || again.Told[1]!=0 ||
               !first.Contains("flowers") || first==second || chapter==first || again.Practice!=null)
                throw new InvalidDataException($"Conversation failed: {chapter} / {first} / {second}");
            Console.Error.WriteLine("PASS resident-specific gift recall, duplicate refusal and save continuation");
        }
    }

    // Only available with an isolated store-check profile. No display capture or personal saves.
    internal void VerifyStandalone(bool house, bool host)
    {
        if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name?.StartsWith("BlockPlacer", StringComparison.Ordinal) == true))
            throw new InvalidDataException("Unexpected game assembly.");
        var start = world.Player.Feet;
        int at = world.AtLot();
        if (house && (at < 0 || !world.Lots[at].Home)) throw new InvalidDataException("Outside house: " + start);
        if (!house && stop != 0) throw new InvalidDataException("Outside town.");
        if (world.Lots.Count < 10 || world.Landscape.Bounds.IsEmpty || hero.Content == null)
            throw new InvalidDataException("Missing scene.");
        Rotate(Math.PI / 2);
        Rotate(-Math.PI / 2);
        for (int n = 0; n < 8; n++) Move(.03f, new Vector2(0, 1));
        if (Vector2.Distance(new(start.X, start.Z), new(world.Player.Feet.X, world.Player.Feet.Z)) < .05f)
            throw new InvalidDataException("Blocked start: " + start);
        VerifyLearning(house);
        Life.Goods.Coins++;
        Record();
        if (!host && (checkpoint == null || TownLife.Read(checkpoint, new TownPaths(world)).Goods.Coins != Life.Goods.Coins))
            throw new InvalidDataException("Save round trip failed.");
        Console.Error.WriteLine($"PASS {Title}, {world.Lots.Count} lots, entry {start}, walk {world.Player.Feet}, rotation, {(host ? "Dive link" : "local save reload")}");
    }
}
