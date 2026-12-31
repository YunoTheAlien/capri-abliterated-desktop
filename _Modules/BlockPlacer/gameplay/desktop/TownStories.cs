using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    sealed record Story(string Place,string Opening,string Reply,string Answer,string Date,string Keepsake);
    // Neoni Town's DiveFestival.Outings 5, 8 and 7 in Riverside order.
    // Reply order is persisted. Keep each line paired with its original answer.
    sealed record SharedStory(string Question,(string Line,string Answer)[] Options);
    static readonly SharedStory[] sharedStories=[
        new("What should we try in our next pot of tea?",[
            ("Mint from the windowsill.","That smell takes me straight back to summer."),
            ("A little peach jam.","That sounds dangerously good. Save me a seat for tomorrow."),
            ("Share one cup from the pot.","You can taste the berries at the end. I’m glad we saved a cup for this.")]),
        new("See the little rings by the reeds? If we’ve got a rod, a hook and some bait, we can try a cast.",[
            ("Help me watch the ripples.","Look how the little ones double back. I nearly missed them."),
            ("Let’s watch the reeds.","There! Did you see the silver flash under that leaf?"),
            ("Cast with one wheat seed.","A perch! It’s yours. I’ll show you that knot again next time.")]),
        new("It's quiet enough to hear the cave breathe. Want to try an echo?",[
            ("Whistle a duet.","Three notes came back. Who sang the third?"),
            ("Call our names.","Even the rocks know us now. Let's head back together.")])
    ];
    // DiveFestival.Outings 0–4, 6 and 9. Riverside shares baked bread at tables.
    static (string Label,SharedStory Story) ActivityStory(TownActivity kind)=>kind switch{
        TownActivity.Birds=>("Fold paper birds",new("Let’s fold a bird. What should we write under its wing?",[
            ("Meet me here next spring.","I'll mark the branch. Even if every flower falls, I'll find it."),
            ("You owe me one dance.","One dance? I’ll take that little bird at its word.")])),
        TownActivity.Kite=>("Fly a kite",new("The wheel's turning again. Shall we race its shadow with our kite?",[
            ("Give it all the string.","Look up! For a second I thought we'd caught the moon."),
            ("I'll run. You steer.","Wrong way! Oh, that was close. You can steer next time.")])),
        TownActivity.Cups=>("Play the cup game",new("Two cups, one pebble. Which cup did I hide it under?",[
            ("The one by your elbow.","You caught the little clink. My best trick, ruined by a cup."),
            ("It's still in your hand.","You were watching me the whole time? Now I'm blushing.")])),
        TownActivity.Lantern=>("Cut a lantern shade",new("We have room for one shape on the shade. Which shall we cut?",[
            ("A moth with wide wings.","There. Look how the wings open when we turn it."),
            ("Two hands almost touching.","Hold your hand there. See? The shadow closes the gap.")])),
        TownActivity.Fireworks=>("Count fireworks",new("Next burst, eyes up or eyes on the water?",[
            ("Watch the sky with me.","I lost count after the gold one. Did you hear that cheer?"),
            ("Let's watch the reflection.","Every ripple makes another star. Good call.")])),
        TownActivity.Blend=>("Taste a new blend",new("Let’s taste the tea together. What would you try in the next pot?",[
            ("A twist of orange.","Bright enough to wake the whole lane. I’ll remember that for the next batch."),
            ("A pinch of toasted rice.","That would smell like a warm kitchen. I’m keeping your recipe.")])),
        TownActivity.Lunch=>("Join for lunch",new("A fresh loaf is set aside for sharing. Want some for the road?",[
            ("Yes, wrap it for the road.","Here you go. Best eaten while the crust is still crisp."),
            ("Keep it for the next traveller.","Good call. I'll keep it warm.")])),
        _=>throw new ArgumentOutOfRangeException(nameof(kind))
    };
    static (string Line,string Cue) ActivityPrompt(ActivityOffer offer,string question){
        if(offer.Source==ActivitySource.Full)return ("Make room for a "+Label(offer.Product).ToLowerInvariant()+
            " in your bag, then come back.","Bag full");
        if(!offer.Ready)return (offer.Kind switch{
            TownActivity.Cups=>"We need a cup game. Fire two clay cups with a pebble in the oven, then bring the set here.",
            TownActivity.Kite=>"Bring a river kite. You can make one with bark paper, sticks and fibre at a work table.",
            TownActivity.Blend when offer.Tea is {Cups:>0}=>"The tea’s still steeping. Let’s wait until it’s ready.",
            TownActivity.Blend=>"We’re out of tea. Ask Kira to brew a pot with berries when she’s serving.",
            _=>"We need a sheet of bark paper. Press bark and fibre at a stone crafting spot."},"Before we start");
        if(offer.Product!=Tile.Air){
            string where=offer.Source==ActivitySource.Pack?"your bag":"the chest";
            return (question,"1 bark paper from "+where+" → "+Label(offer.Product));
        }
        return (question,offer.Kind switch{
            TownActivity.Blend=>"Share 1 cup from the village pot",
            TownActivity.Cups or TownActivity.Kite=>Label(offer.Need)+"   ·   Reusable",
            TownActivity.Lunch=>"There's room for one more.",
            _=>"Just us for a minute?"});
    }

    static readonly Story[] stories=[
        new("Clinic garden","That mint took over the entire bed while I was away. It smells wonderful, though.","Let's make tea","Grab two cups. I'll pretend this was the plan.","Come back when the fireflies are out. I have a blanket and an excellent excuse to leave the weeding.","a sprig of mint pressed between two pages"),
        new("Tide pools","See the silver flash under that ledge? It's been following my shadow.","Hold still together","There! A whole school of tiny fish. They think we're a reef.","The tide will strand us here for an hour. Want to watch the moon come up with me?","a tiny shell with a silver stripe"),
        new("Ridge trail","First one to the ridge picks our next trail. Ready?","Race to the ridge","You almost had me at the bend. Let’s take the long way back.","I've packed breakfast for two. Sunrise at the summit, just us?","a ribbon tied around a peach stone"),
        new("Kitchen garden","The sunflowers keep leaning over the path to greet people.","Tie them an arch","An entrance! Now we need a little bell for visitors.","I saved a spot among the flowers for a picnic. Will you be my date?","a packet of sunflower seeds"),
        new("Market stage","I need a second voice for the chorus. How brave are you feeling?","Sing along","The front row is dancing. Let's go round again!","The square is empty after closing. I could teach you that last dance.","a hand-written chorus"),
        new("Ferry landing","The last boat just left. Funny how quiet a dock can get.","Listen to the water","Hear the ropes tapping? That's how I learned to keep time.","I can row us out to the island tonight. You bring the lantern?","a sailor's knot in blue cord"),
        new("Windy hill","This kite turns left every time I let go. I think it has plans.","Follow the string","Straight for the bakery. I respect its judgement.","I made a second kite. Want to see how high we can fly them together?","a lightning bolt cut from kite paper"),
        new("Flower stall","Someone keeps ordering bouquets and forgetting to pick them up.","Deliver them together","I'll do the knocking if you do the smiling.","Pick a flower for me and I'll pick one for you. Then let's walk by the river.","a folded blossom"),
        new("Radio loft","We're live in ten seconds. Give me a sound that means home.","Hum a familiar tune","Keep going. I can put a harmony under that.","I have the studio all to myself tonight. Fancy recording a duet?","a dedication written in the broadcast log"),
        new("Repair shop","This little clockwork bird can flap, but it refuses to sing.","Try a gentler spring","Listen to that whistle! You have a good ear for machines.","Meet me on the roof at dusk? The bird knows a love song now.","a tiny brass feather"),
        new("Timber yard","Knock on these two boards. Hear how different they sound?","Tap out a rhythm","The oak makes a decent drum. Don't tell the sawyer.","How about a slow dance on the new floor before the hall opens?","a polished oak pick"),
        new("Produce stall","Three baskets of strawberries and exactly one hour before they get too soft.","Make jam","I'll stir. You can be in charge of very serious taste testing.","I've hidden two warm tarts from the market crowd. Share them with me by the water?","a jar with two initials on the lid"),
        new("Blue spring","There's an air pocket past the first arch. Even the echoes sound blue.","Dive together","Easy, follow the bubbles. See that band of light?","The water glows at midnight. Want to take a moonlit swim with me?","a smooth piece of sea glass"),
        new("Clock tower","Every clock in the square is a minute fast. Just the way I like it.","Steal a minute","Now we've got a whole minute nobody else knows about.","Shall we let the last bell ring and take the long way home together?","a watch hand on a fine chain"),
        new("Lantern walk","I'm down to one sheet of paper. One lantern or two little ones?","Fold a pair","They look like two stars that forgot to go home.","Light yours beside mine tonight? There's a quiet spot under the bridge.","two paper stars"),
        new("Tea house","I brewed this blend by accident. If it's awful, we never speak of it again.","Try the first cup","Plum and smoke. That deserves a second pot.","I'm closing early. Would you join me upstairs for tea and the sunset?","a hand-painted porcelain cup")
    ];
    bool GreetNeighbour(){
        if(CraftRunning || !State.Focused || State.Page!=Page.Play)return false;
        Walker.Trace(Land,out float reach);
        if(TerrainView.Speaker(Walker,reach,Seat) is not {} neighbour){
            if(!AimAtCompanion(reach))return false;
            CancelOutdoorTasks();Partner.WaitHere=!Partner.WaitHere;Changed();OutdoorAim();
            Notice(CompanionName+(Partner.WaitHere?" is waiting here":" is following you"));
            return true;
        }
        Navigate(ActionId.Home);
        void Return()=>Navigate(ActionId.Resume);
        if(neighbour.Town is {} town && ReferenceEquals(town.Arrival,neighbour.Person))HouseOffer(town,neighbour.Person,Return);
        else Talk(neighbour.Home,neighbour.Person,Return);
        return true;
    }
    void HouseOffer(Settlement town,Tenant guest,Action? leave=null){
        void Back(){CloseScene();if(leave!=null)leave();else VillageRoster();}
        void Accept(){
            if(!Land.TakeHouse(town,journey!.Players,Seat,guest)){Back();return;}
            Changed();Navigate(ActionId.Resume);Notice("Right-click ground to deploy the letterbox");
        }
        var design=Land.GuestHome(town,guest);
        dialogue.Begin(Back);
        ResidentScene(guest,town.Name,ArrivalLine(design),
            Back,null,false,"I've come to stay, if there's room.",new("Take home plan",Accept),new("Later",Back));
    }

    static string BreakLine(string task,string companion){
        var friend=companion.Split(' ')[0];
        return task switch{
            "Walking to the wharf"=>$"I'm meeting {friend} at the wharf. We should have the pier to ourselves.",
            "Fishing together"=>$"{friend} spotted a ripple under the deck. Keep an eye on my line, will you?",
            "Returning from fishing"=>$"{friend} and I landed a perch! We left it in the wharf chest.",
            "Walking to the table"=>$"I'm on my way to meet {friend}.",
            "Sharing bread"=>$"{friend} saved me the crust. It's my favourite part.",
            "Talking at the table"=>$"{friend} and I are catching up. Pull up a chair.",
            "Lantern night"=>$"I'm at the lantern market with {friend}.",
            _=>$"I needed that time with {friend}. I'm on my way back now."
        };
    }
    static string OffDuty(SocialBreak? visit)=>visit==null?"I have no shift today. Let's take a walk while the weather holds.":
        BreakLine(visit.Task,visit.Friend);

    // The roster keeps its compact task labels. In conversation describe
    // that same forecast without advancing a shift or promising a delivery.
    static string ShiftReply(ShiftReport shift){
        if(shift.Stalls is {} market)return $"I'm running the stalls for {market.Name}. Come see what we've got before dawn.";
        var task=shift.Task;var item=shift.Item;
        if(task=="Idle" && shift.Special is {} special)return SpecialLine(special);
        if(task=="Idle" && shift.Tea is {} tea)return tea switch{
            {Empty:true}=>"The kettle's still warm. Got a berry for the next pot?",
            {Seconds:>0}=>"I'm letting the tea steep. Give it a moment.",
            {Pot.Cups:1}=>"There's one cup left in the pot. Would you like it?",
            _=>"I just lifted the lid. Can you smell the tea from there?"
        };
        string goods=Label(item).ToLowerInvariant();
        if(shift.Friend is {} companion)return BreakLine(task,companion);
        if(task.StartsWith("Needs ",StringComparison.Ordinal) && item!=Tile.Air && !shift.Receive)
            return $"I'm short of {goods}, but we're closed for deliveries.";
        if(shift.Trip is {} kind)
            return shift.Returning?"I'm heading home from our outing.":"I've got plans today. We're meeting for "+(kind switch{
                OutingKind.Tea=>"tea.",OutingKind.Fishing=>"a little fishing.",_=>"a walk by the crystals."
            });
        if(shift.Parcel is {} stop){
            string parcel=$"{shift.ParcelCount} × {Label(item)}";
            if(task=="Going to pickup")return $"I'm collecting {parcel} from the {stop}.";
            if(task=="Delivery route")return $"I'm taking {parcel} to the {stop}.";
            return $"I dropped off {parcel} at the {stop}. I'm heading back.";
        }
        return task switch{
            "Needs wheat"=>"I've run out of wheat. Could you bring some for the mill?",
            "Needs flour"=>"I need flour before I can start the next batch.",
            "Needs filling"=>$"I'm short of {goods} for the filling.",
            "Needs meat"=>"Can you bring me some raw meat for the roast?",
            "Needs stew meat"=>"The stew needs some raw meat. Have you got any to spare?",
            "Needs vegetables"=>item==Tile.Carrot?"Could you bring me some carrots for the pot?":"I could use a few potatoes. Have you got any?",
            "Needs oven fuel"=>"The oven's gone cold. I could use some fuel.",
            "Forge off"=>"The hearth is cold. I'm waiting for a smelting order.",
            "Needs fuel"=>"The forge needs fuel. Charcoal, coal or coke will do.",
            "Needs ore"=>$"I can use {goods} or the same metal ground into grit. Have you got any?",
            "Needs glass materials"=>"Three measures make a batch. I can mix sand with broken glass.",
            "Making glass"=>"I'm melting the glass batch. See how the edges are starting to soften?",
            "Smelting"=>$"I'm casting the next {goods}. I'll put it in the chest when it cools.",
            "Needs planting stock"=>$"I've got a bed ready for {goods}. Have you got any?",
            "Needs tilled soil"=>"I need a patch of tilled soil in the front row.",
            "Field blocked"=>"I can't reach the next bed. Could you check the path?",
            "Occupied bed"=>"Something's in the way of my next planting.",
            "Growing"=>"I'm waiting for the next crop to ripen.",
            "Planting"=>$"I'm putting in {goods} today.",
            "Harvesting"=>$"I'm bringing in the {goods} harvest.",
            "Growing wheat"=>"I'm tending the wheat today.",
            "Milling flour"=>"I've got wheat for the mill. I'll grind it into flour.",
            "Baking bread"=>"I've got enough flour for another loaf.",
            "Baking"=>$"I've got a {goods} in the oven.",
            "Roasting"=>"The roast is in the oven. Smells good already, doesn't it?",
            "Simmering"=>item==Tile.MeatStew?"I'm letting the meat stew simmer until the meat falls apart.":
                "The carrots give the vegetable soup a little sweetness. It'll be ready soon.",
            "Quarrying stone"=>"I'm cutting stone for the village.",
            "Gathering"=>"I'm bringing in wood and pebbles.",
            "Making a market shelf"=>"I’m fitting the joints for Lucy’s new shelf.",
            "Storage full"=>"There's no room for my next batch. Could you clear some space?",
            "Ward blocked"=>"A ward is keeping me from my work.",
            "Bench blocked"=>"I can't get to my bench. Could you check it for me?",
            "Going to pickup"=>"I'm on my way to pick up a delivery.",
            "Delivery route"=>"I'm taking supplies across the village.",
            "Returning"=>"I've made my delivery. I'm on the way back.",
            "Awaiting delivery"=>"I'm waiting for the next delivery request.",
            "Serving customers" when shift.Counter?.Crops is {First:>=0} && !shift.Receive=>
                "We're closed to couriers today. I can still buy your crops here.",
            "Serving customers" when shift.Counter?.Crops is {Second:>=0}=>
                "The courier brings potatoes for lunch and berries for tea. I'll buy yours too.",
            "Serving customers" when shift.Counter?.Crops is {First:>=0}=>
                "I trade the farm's spare carrots for seed packs. Got any crops to sell?",
            "Serving customers"=>"I'm taking orders at the counter. How can I help?",
            "Checking plans"=>"I'm checking the building plans. I'll collect timber and stone from stores that allow pickup when a site or a home needs them.",
            "On guard" or "Guarding"=>"I'm keeping watch. I'll let you know if I see anything.",
            "Sword drill"=>$"I'm working on my sword guard. I can cover {shift.Range} blocks from my post.",
            "Spell practice"=>$"I'm practising a warding spell. I can cover {shift.Range} blocks from here.",
            "Training lane blocked"=>"I need a clear path to the targets and room to practise.",
            "Sheltering"=>"I'm staying inside until it's safe.",
            "Walking home"=>"My shift just ended. I'm heading home for a little while.",
            "Evening plans"=>"I have a little errand of my own tonight. Walk with me?",
            "Personal time"=>"I wanted to spend a little time here before I go back.",
            "At home"=>"I like sitting on the front step when the light starts to fade.",
            "Back to work"=>"I'm heading back to work. Walk with me for a bit?",
            "Walking to the table"=>"I'm on my way to meet a friend.",
            "Sharing bread"=>"We're sharing a loaf at the table.",
            "Talking at the table"=>"We're catching up over at the table.",
            "Lantern night"=>"I'm spending the evening at the lantern market.",
            "Returning home"=>"I'm on my way home from the table.",
            "On the way"=>"I'm on my way to the meeting point.",
            "Arrived" or "At meeting point"=>"Here I am. What did you need?",
            _=>"I've got a little time free. What did you have in mind?"
        };
    }

    static string DeliveryLabel(ShiftReport shift)=>shift.Count>0?$"Bring {shift.Count} × {Label(shift.Needed)}":
        !shift.Receive?"Deliveries closed":shift.Item!=Tile.Air && shift.Task.StartsWith("Needs ",StringComparison.Ordinal)?
        "No supplies to give":"No delivery needed";
    static Response ShiftChoice(ShiftReport shift,Action supply,Action sell)=>
        shift is {Task:"Serving customers",Counter:not null,Stalls:null,Count:0}?
            new("Sell crops",sell):new(DeliveryLabel(shift),shift.Count>0?supply:null);

    // Both versions of Ask about today show the exact same quote. The
    // numbered delivery action still supplies the workplace as before.
    static SocialKeys? ServiceKeys(ShiftReport shift,Action back,Action<ServiceOffer> order,
        Action<string,string,Response[]> present){
        if(shift.Service is not {} offer || offer.Recipe() is not {} recipe)return null;
        var product=offer.Product;
        string title=product switch{
            Tile.IronIngot or Tile.CopperIngot or Tile.GoldIngot or >=Tile.TinIngot and <=Tile.NickelIngot=>"Smelt an ingot",Tile.Glass=>"Make glass",
            >=Tile.Bronze and <=Tile.RoseGold=>"Cast "+Label(product).ToLowerInvariant(),
            Tile.Planks=>"Cut planks",Tile.Flour=>"Mill flour",Tile.Cobble=>"Shape cobble",_=>"Cook a meal"
        };
        string cost=string.Join("   ·   ",recipe.Parts.Select(p=>$"{p.Count}\u00a0×\u00a0{Label(p.Choices[0])}"));
        if(recipe.Parts.FirstOrDefault(p=>p.Heat) is {} firing && Fuel.Value(firing.Choices[0])>1)
            cost+=$"   ·   {Fuel.Value(firing.Choices[0])-1} fuel portions back";
        string question=product switch{
            Tile.IronIngot or Tile.CopperIngot or Tile.GoldIngot or >=Tile.TinIngot and <=Tile.NickelIngot=>
                $"Shall I smelt your {Label(offer.Material).ToLowerInvariant()}? You'll get one {Label(product).ToLowerInvariant()}.",
            >=Tile.Bronze and <=Tile.RoseGold=>$"Shall I cast {recipe.Output} bars of {Label(product).ToLowerInvariant()}? You'll keep your clay crucible.",
            Tile.Glass=>"I can melt that down into a block of glass. Shall I fire up the forge?",
            Tile.Planks=>"Shall I cut that log into two planks for you?",
            Tile.Flour=>"That'll give you two bags of flour. Shall I grind the wheat?",
            Tile.Cobble=>"I can fit those pebbles together into one block of cobble. Want me to?",
            Tile.MeatStew or Tile.VegetableSoup=>$"How about a bowl of {Label(product).ToLowerInvariant()}? I can put a pot on now.",
            Tile.Roast=>"I can make you a roast. Shall I put it in the oven?",
            Tile.Bread=>"Shall I bake you a loaf of bread?",
            Tile.ApplePie=>"Shall I bake you an apple pie?",
            _=>$"Shall I bake you a {Label(product).ToLowerInvariant()}?"
        };
        string tools=recipe.Tools.Length==0?"":" Bring your "+string.Join(" and ",recipe.Tools.Select(t=>Label(t).ToLowerInvariant()))+" to use again.";
        void Quote()=>present("From your pack   /   "+cost,
            offer.Ready?question:$"For {recipe.Output} × {Label(product)}, bring these supplies and leave room in your pack.{tools}",
            offer.Ready?[new("Yes, please",()=>order(offer)),new("Another time",back)]:[new("Back",back)]);
        return new(null,Service:new(title,Quote));
    }
    static string ServiceReply(Tile product)=>product switch{
        Tile.IronIngot or Tile.CopperIngot or Tile.GoldIngot or >=Tile.TinIngot and <=Tile.NickelIngot=>"That came out nicely. It's cool enough to carry now.",
        >=Tile.Bronze and <=Tile.RoseGold=>"Here are your bars. I've put the crucible back in your pack.",
        Tile.Glass=>"Hold it up to the light. Clear all the way through.",
        Tile.Planks=>"Here you go. Watch that rough edge on the last board.",
        Tile.Flour=>"Fresh from the mill. Keep it dry until you're ready to bake.",
        Tile.Cobble=>"There. That should sit nicely in the first course of a wall.",
        _=>"Here you go. Best eat it while it's hot!"
    };
    static string ServiceReceipt(ServiceOffer offer)=>$"You received   ·   {offer.Recipe()!.Output} × {Label(offer.Product)}";

    static string Introduction(Story story,bool date,bool seen)=>date?
        seen?"I’d like to see you again. "+story.Date:story.Date:story.Opening;
    static string ReplyLine(Story story,string first,TownReply reply,Tile received)=>reply switch{
        TownReply.Date when received!=Tile.Air=>"It's a date. Here, I saved something for you.\n\n"+first+" gave you "+story.Keepsake+".",
        TownReply.Date=>"It's a date. I’m looking forward to it.",
        TownReply.Friends=>"Friends it is. We can still take a break together.",
        TownReply.Talk=>"Stay a bit, then. Tell me what you've been building.",
        _=>story.Answer
    };
    static int Reaction(TownReply reply)=>reply is TownReply.Friends or TownReply.Talk?1:0;

    // The Town cast is in save order. Riverside keeps a different portrait order.
    internal static string ResidentPassage(int look,int level)=>
        TownLife.FriendshipStory(Array.IndexOf(TownLife.Names,Valley.TownNames[look%16]),level);
    static void TellStory(Tenant person,int seat,Action back,Action<string,string,Response[]> present){
        int last=person.Hearts[seat];
        void Read(int level){
            var line=ResidentPassage(person.Look,level);
            string title=level==0?"Introduction":$"Chapter {level} of {person.HeartLimit}";
            if(last==0){
                present(line+"\n\nThe next part opens at one heart.",title,[new("Back to choices",back)]);
                return;
            }
            Response previous=level==0?new("Back to choices",back):
                new(level==1?"Introduction":"Previous chapter",()=>Read(level-1));
            Response next=level==last?new("Back to choices",back):new("Next chapter",()=>Read(level+1));
            present(line,title,[previous,next]);
        }
        Read(last);
    }

    static Response? RelationshipChoice(bool married,bool available,int hearts,Action confirm,Action cancel,Action<string,Response[]> ask){
        if(!married && (!available || hearts<Tenant.ProposalHearts))return null;
        return new(married?"Separate":"Propose",()=>ask(
            married?"Are you sure you want to separate?":"You wanted to ask me something?",
            [new(married?"Confirm":"Will you marry me?",confirm),new("Not now",cancel)]));
    }
    static string CommitmentReply(bool separated)=>separated?
        "I'll always be glad we met. We can still be neighbours.":"Yes! Let's tell the others when we're ready.";
    static string CommitmentCue(bool separated)=>separated?"You  /  I think we should separate.":"You  /  Will you marry me?";

    void Talk(VillageLot? lot,Tenant person,Action refresh,string? decision=null){
        var story=stories[person.Look%16];
        string first=Valley.TownNames[person.Look%16];
        bool CanDate()=>Valley.CanDate(person,journey!.Players,Seat);
        void Back(){CloseScene();DrawBelt();refresh();}
        void End(string line,string cue,string? location=null,int reaction=0,OutingKind? outing=null,Response? offer=null,Tile received=Tile.Air){
            Changed();
            PresentResident(person,location??story.Place,line,Back,Social,false,cue,reaction,outing,
                offer==null?null:new(null,Offer:offer),new Response("Continue",Back,Item:received));
        }
        void Answer(bool yes,bool date){
            var reply=date?(yes?TownReply.Date:TownReply.Friends):(yes?TownReply.Accept:TownReply.Talk);
            if(!Land.AnswerVisit(lot,person,journey!.Players,Seat,reply,out var received)){Back();return;}
            End(ReplyLine(story,first,reply,received),"You  /  "+(yes?date?"Let's go":story.Reply:date?"As friends":"Just talk"),
                reaction:Reaction(reply),offer:reply==TownReply.Date?null:Activity(Chat),received:received);
        }
        var favourite=Valley.Favourite(person);
        string gift=Label(favourite);
        bool CanGive()=>person.GiftDay[Seat]<Land.MarketDay && Walker.Bag.GetValueOrDefault(favourite)>0;
        void Give(){
            if(Land.GiveFavourite(lot,person,journey!.Players,Seat)){Changed();Chat();}
            else Social();
        }
        void Personal(){
            if(person.NextVisit[Seat]>0){Chat();return;}
            bool date=CanDate(),seen=person.Dates[Seat]>0;
            string intro=Introduction(story,date,seen);
            PresentResident(person,story.Place,intro,Social,Social,false,seen?"I was hoping you'd come by.":"Have a moment?",
                -1,null,null,new(date?"Let's go":story.Reply,()=>Answer(true,date)),new(date?"As friends":"Just talk",()=>Answer(false,date)));
        }
        Response? Evening()=>Together(person.Look,Land.CompanyAt(lot,person,journey!.Players,Seat),offer=>{
            if(!Land.JoinCompany(lot,person,journey.Players,Seat,offer)){Chat();return;}
            if(offer.Recall){
                Changed();
                Yesterday(offer,offer.Retelling(),(line,cue,rows)=>ResidentScene(person,TownRole(first),line,Back,Social,false,cue,rows),
                    (line,cue)=>End(line,cue));
            }
            else{Back();OutingHint();}
        },Chat,(line,rows)=>ResidentScene(person,TownRole(first),line,Chat,null,false,"After work",rows));
        void Chat(){
            var previous=person.DailyChats?[Seat];
            var prompt=DailyQuestion.Next(person.Look,Seat,Land.MarketDay,previous);
            void Daily(DailyQuestion question,int reply){
                if(Land.AnswerDaily(lot,person,Seat,question,reply))Changed();
                Chat();
            }
            TownChat(person.Look,prompt,previous,Land.GreetingAt(lot,person,Walker),Back,CanGive()?Give:null,Daily,
                Activity(Chat),(line,cue,reaction,keys,rows)=>PresentResident(person,TownRole(first),line,Back,Social,false,
                    cue,reaction,null,keys with{Company=Evening()},rows));
        }
        Cell? PracticeFacing()=>Land.PracticeFacing(lot,person,journey!.Players,Seat);
        void Demonstrate(bool magic){
            if(PracticeFacing() is not {} direction){
                ResidentScene(person,"Glowpool mine","I need a little more room. Let's find a clear spot beside the crystals.",
                    Plans,null,false,"Practice",new Response("Back to plans",Plans));
                return;
            }
            TerrainView.BeginPractice(lot,person,journey!.Players,Seat,direction,magic,AnimalSeconds);
            CloseScene();Navigate(ActionId.Resume);
        }
        void Practice(){
            PresentResident(person,TownRole(first),"Ask for a demonstration",Social,Chat,true,
                "",-1,null,new(null,Service:new("Ask about today",Work)),
                new("Sword",()=>Demonstrate(false)),new("Magic",()=>Demonstrate(true)),
                new("",null),new("Back",Social));
        }
        void StoryBook()=>TellStory(person,Seat,Social,(line,title,rows)=>
            ResidentScene(person,"My story",line,Social,null,false,title,rows));
        void Friends()=>TalkAboutFriends(Land.FriendsOf(lot,person),Land.MarketDay,Social,
            (line,title,back,rows)=>ResidentScene(person,"Friends",line,back,null,false,title,rows));
        void Project(){
            void Show(string line,string title,Response[] rows)=>
                ResidentScene(person,"Lantern night",line,Social,null,false,title,rows);
            void Choose(LanternTalk quote,int choice){
                if(!Land.AnswerLantern(lot,person,journey!.Players,Seat,quote,choice)){
                    Show("Let's check the plans and make sure there's room in your bag.","Try again",[new("Back to choices",Social)]);
                    return;
                }
                Changed();Project();
            }
            LanternStory(Land.LanternQuestion(lot,person,journey!.Players,Seat),Social,Choose,Show);
        }
        Response? Relationship(Action cancel){
            bool together=Walker.Spouse==person.Identity;
            void Confirm(){
                if(together){
                    if(Walker.Spouse!=person.Identity){Back();return;}
                    Walker.Separate();
                }else if(!Land.Marry(lot,person,journey!.Players,Seat)){Back();return;}
                End(CommitmentReply(together),CommitmentCue(together),reaction:together?-1:0);
            }
            return RelationshipChoice(together,Valley.CanDate(person,journey!.Players,Seat),person.Hearts[Seat],Confirm,cancel,
                (line,rows)=>ResidentScene(person,story.Place,line,cancel,null,false,"Just the two of us.",rows));
        }
        void Requests()=>OpenCounter(null);
        void OpenCounter(Action? sellBack){
            if(lot==null || Land.CounterAt(lot,person,Walker,Seat) is not {} counter){Social();return;}
            void Choose(CounterChoice choice){
                if(!Land.AtCounter(lot,person,journey!.Players,Seat,choice)){
                    ResidentScene(person,story.Place,"Let's check that again. I haven't taken anything.",Social,null,false,
                        "Request changed",new Response("Check requests",Requests));return;
                }
                Changed();
                PresentResident(person,story.Place,CounterReceipt(choice),Social,null,false,
                    $"{Walker.FestivalCoins} festival coins",0,null,null,new Response("Back to requests",Requests));
            }
            RequestMenu(counter,Social,Choose,(line,cue,menu,back,keys,rows)=>
                PresentResident(person,story.Place,line,back,null,menu,cue,-1,null,keys,rows),sellBack);
        }
        void SmallTalk(SocialRequest request){
            if(Land.RespondSocial(lot,person,Seat,request,Walker) is not {} words){Social();return;}
            Changed();
            SocialReplies(person.Look,Land.SocialStatus(lot,person,Seat,Walker),person.Hearts[Seat],request,words,SmallTalk,
                StoryBook,Social,(line,cue,back,rows)=>ResidentScene(person,TownRole(first),line,back,null,false,cue,rows));
        }
        void Social(){
            bool given=person.GiftDay[Seat]>=Land.MarketDay;
            bool available=CanGive();
            bool remembered=Enum.GetValues<OutingKind>().Any(kind=>person.Memory(Seat,kind)!=null) || Moments().Length>0;
            var view=Land.SocialStatus(lot,person,Seat,Walker);
            PresentResident(person,TownRole(first),SocialOpening(first,person.Look,person.Hearts[Seat],view),Chat,Chat,true,
                "",-1,null,new(available?Give:null,remembered?Memories:null,
                    Topic:FirstTopic(view,person.Hearts[Seat],SmallTalk),
                    Company:Evening(),
                    Advice:AdviceOption(person.Look,view,SmallTalk,Social,(line,cue,back,rows)=>
                        ResidentScene(person,TownRole(first),line,back,null,false,cue,rows)),
                    House:Land.HomeOf(lot,person)!=null || Land.HomeRequest(lot,person,Seat)!=null?House:null,
                    Story:StoryBook,Relationship:Relationship(Social),Friends:Friends,Project:Project,
                    Listen:person.Hearts[Seat]<4 || view.Rapport<0?null:()=>ListenTo(first,Social,(line,cue,rows)=>
                        PresentResident(person,TownRole(first),line,Social,null,false,cue,-1,null,new(null,Listening:true),rows)),
                    Requests:lot!=null && Land.CounterAt(lot,person,Walker,Seat)!=null?Requests:null,
                    Personal:person.NextVisit[Seat]==0?new(CanDate()?"Ask on a date":"Just talk",Personal):null),
                new(Land.Plans(Walker)==null?"Make plans":"View plans",Plans),
                new(given?"Gift given":available?"Give "+gift:"No favourite in bag",available?Give:null,Item:available?favourite:Tile.Air),
                PracticeFacing()!=null?new("Practice",Practice):new("Ask about today",Work),new("Back",Chat));
        }
        void House(){
            if(Land.DescribeHome(lot,person,journey!.Players,Seat) is not {} home){Social();return;}
            void Take(){
                bool ok=home.Stage==HomeStage.Carried?Land.SelectResidentPlan(lot,person,Walker,Seat):
                    Land.TakeResidentPlan(lot,person,journey.Players,Seat);
                if(!ok){
                    if(Walker.Bag.GetValueOrDefault(Tile.Letterbox)>=100000000)Notice("Make room for a letterbox");
                    House();return;
                }
                Changed();CloseScene();Navigate(ActionId.Resume);
                Notice("Right-click ground near "+home.Town+" to place the letterbox");
            }
            void Help(PackCount offer){
                if(Land.HomeOf(lot,person) is {} site && site.Front==home.At &&
                    Land.HelpHome(lot,person,site,journey.Players,Seat,offer.Item,offer.Count,home.Bill))
                    End("Thank you! I'll put that towards the house.",$"Home supplies   ·   {offer.Count} × {Label(offer.Item)}",VillagePlan.Names[home.Design]);
                else House();
            }
            Housing(home,lot!=null,(place,line,back,more,menu,cue,rows)=>ResidentScene(person,place,line,back,more,menu,cue,rows),
                Social,Chat,new(Land.Plans(Walker)==null?"Make plans":"View plans",Plans),Take,Help);
        }
        void Memories(){
            if(!Enum.GetValues<OutingKind>().Any(kind=>person.Memory(Seat,kind)!=null)){Recall(0);return;}
            Response Visit(OutingKind kind){
                var where=Valley.OutingName(kind);
                if(person.Memory(Seat,kind) is not {} memory)return new(where,null);
                var choice=sharedStories[(int)kind].Options[memory.Reply];
                return new(where,()=>PresentResident(person,where,choice.Answer,Memories,Social,false,
                    "You  /  "+choice.Line,memory.Reply,kind,null,new Response("Back to memories",Memories)));
            }
            ResidentScene(person,"Our memories","Remember when we went out together?",Social,Chat,true,
                "Revisit your last conversation at each place.",Visit(OutingKind.Tea),Visit(OutingKind.Fishing),
                Visit(OutingKind.Glowpool),Moments().Length>0?new("More memories",()=>Recall(0)):new("Back",Social));
        }
        TownActivity[] Moments()=>Enum.GetValues<TownActivity>().Where(k=>person.Moment(Seat,k)!=null)
            .OrderByDescending(k=>person.Moment(Seat,k)!.Day).ToArray();
        void Recall(int offset){
            var all=Moments();
            var rows=new List<Response>();
            foreach(var kind in all.Skip(offset).Take(3)){
                var memory=person.Moment(Seat,kind)!;
                var (label,lines)=ActivityStory(kind);
                var reply=lines.Options[memory.Reply];
                void Return()=>Recall(offset);
                rows.Add(new(label,()=>PresentResident(person,label,reply.Answer,Return,Social,false,
                    "You  /  "+reply.Line,memory.Reply,null,new(null,Activity:kind),new Response("Back to memories",Return))));
            }
            rows.Add(offset+3<all.Length?new("More memories",()=>Recall(offset+3)):new("Back",Social));
            ResidentScene(person,"Our memories","Remember when we spent the afternoon together?",offset>0?()=>Recall(offset-3):Social,
                Chat,true,"Revisit your last reply to each activity.",[..rows]);
        }
        Response? Activity(Action back){
            if(Land.OfferActivity(lot,person,journey!.Players,Seat) is not {} offer)return null;
            var (title,lines)=ActivityStory(offer.Kind);
            var keys=new SocialKeys(null,Activity:offer.Kind);
            Response Option(int i){
                var choice=lines.Options[i];
                return new(choice.Line,()=>{
                    if(!Land.JoinActivity(lot,person,journey.Players,Seat,offer,i)){
                        ResidentScene(person,title,"Let's come back to this when we have a moment.",back,Social,false,
                            "Plans changed",new Response("Back",back));
                        return;
                    }
                    Changed();
                    PresentResident(person,title,choice.Answer,Back,Social,false,"You  /  "+choice.Line,i,null,keys,
                        new Response("Back",Back,Item:offer.Product));
                });
            }
            var prompt=ActivityPrompt(offer,lines.Question);
            return new(title,()=>PresentResident(person,title,prompt.Line,back,null,false,prompt.Cue,
                -1,null,keys,offer.Ready?[Option(0),Option(1)]:[new Response("Back",back)]),Item:offer.Need);
        }
        void Work(){
            if(lot==null){
                var pause=Land.FreeTime(person);
                ResidentScene(person,pause?.Place??TownRole(first),OffDuty(pause),
                    Social,Chat,true,pause?.Task??"Between jobs",new("",null),
                    new(Land.Plans(Walker)==null?"Make plans":"View plans",Plans),Activity(Work)??new("Keep talking",Chat),new("Back",Social));
                return;
            }
            var shift=Land.Report(lot,person,Walker,Seat,Partner);
            var (need,n)=(shift.Needed,shift.Count);
            var place=shift.Place;
            void Help(){
                if(Land.HelpResident(lot,person,journey!.Players,Seat,need,n))
                    End("That's just what I needed. I'll use it on my next shift.",$"You delivered {n} × {Label(need)}",place);
                else Work();
            }
            void Order(ServiceOffer offer){
                if(Land.RequestService(lot,person,journey!.Players,Seat,offer))
                    End(ServiceReply(offer.Product),ServiceReceipt(offer),place);
                else ResidentScene(person,place,"Let's check the order again. I haven't taken anything.",Work,null,false,
                    "Order changed",new Response("Back",Work));
            }
            void Trade(FestivalOrder order){
                if(!Land.FestivalTrade(lot,person,journey!.Players,Seat,order)){Work();return;}
                Changed();
                ResidentScene(person,shift.Stalls!.Name,FestivalReceipt(shift.Stalls,order.Slot),Work,null,false,
                    $"{Walker.FestivalCoins} festival coins",new Response("Back to trader",Work));
            }
            var service=shift.Stalls is {} board?FestivalKeys(board,Work,Trade,(line,title,menu,back,rows)=>
                ResidentScene(person,board.Name,line,back,null,menu,title,rows)):
                ServiceKeys(shift,Work,Order,(cue,line,rows)=>
                ResidentScene(person,place,line,Work,null,false,cue,rows));
            if(shift.Counter!=null)service=(service??new SocialKeys(null)) with{Requests=Requests};
            void Tea(){
                if(Land.BrewAt(lot,person,Walker,Seat) is not {} tea){Work();return;}
                GardenBrew(tea,Work,Tea,order=>{
                    if(!Land.ServeBrew(lot,person,journey!.Players,Seat,order)){Tea();return;}
                    End(BrewReply(order),BrewReceipt(order),place);
                },(line,cue,rows)=>ResidentScene(person,place,line,Work,null,false,cue,rows));
            }
            void Special(){
                if(Land.SpecialAt(lot,person,Walker,Seat,Partner) is not {} offer){Work();return;}
                ShowSpecial(offer,Work,Special,order=>{
                    if(!Land.TakeSpecial(lot,person,journey!.Players,Seat,false,order)){Special();return;}
                    End(SpecialReply(order),SpecialReceipt(order),place);
                },(line,cue,rows)=>ResidentScene(person,place,line,Work,null,false,cue,rows));
            }
            if(shift.Tea!=null)service=(service??new SocialKeys(null)) with{Special=new("Garden brew",Tea)};
            if(shift.Special is {} offer)service=(service??new SocialKeys(null)) with{Special=new(SpecialLabel(offer),Special)};
            if(shift.Pets is {} pets)service=(service??new SocialKeys(null)) with{Special=new("Trained creatures",()=>
                ShowPets(pets,Work,quote=>{
                    if(!Land.BuyPet(lot,person,Walker,Seat,quote)){Work();return;}
                    Changed();End("Take good care of "+quote.Name+".","Added to Tames",place);
                },(line,cue,rows)=>ResidentScene(person,place,line,Work,null,false,cue,rows)))};
            if(shift.Joinery is {} news)service=(service??new SocialKeys(null)) with{
                Topic=new("How’s the market shelf coming along?",()=>ResidentScene(person,place,news.Words,Work,null,false,
                    news.Title,new Response("Back to work",Work,Item:news.Cargo)))};
            PresentResident(person,place,ShiftReply(shift),Social,Chat,true,
                VillagePlan.Roles[person.Job]+"   ·   "+shift.Town,-1,null,service,
                ShiftChoice(shift,Help,()=>OpenCounter(Work)),
                new(Land.Plans(Walker)==null?"Make plans":"View plans",Plans),Activity(Work)??new("Keep talking",Chat),new("Back",Social));
        }
        void Plans(){
            void Invite(OutingKind kind){
                if(Land.Invite(lot,person,journey!.Players,Seat,kind))Changed();
                Plans();
            }
            if(Land.Plans(Walker) is not {} plan){
                ResidentScene(person,TownRole(first),"Let's meet tomorrow. Where shall we go?",Social,Chat,true,
                    "Come back during the next village day.",
                    new("Tea at home",()=>Invite(OutingKind.Tea)),new("Fishing pier",()=>Invite(OutingKind.Fishing)),
                    new("Glowpool mine",()=>Invite(OutingKind.Glowpool)),new("Another time",Social));
                return;
            }
            bool today=plan.Day==Land.MarketDay,here=plan.Who==person.Identity;
            string who=Land.ResidentsAndFormer().FirstOrDefault(p=>p.Identity==plan.Who)?.Name??"Travelling neighbour";
            string where=Valley.OutingName(plan.Kind);
            if(!today || !here){
                ResidentScene(person,TownRole(first),where+"   ·   "+who+"   ·   "+(today?"Today":"Tomorrow"),Social,Chat,true,
                    "Talk to "+who+" on the day.",new("Keep plans",Social),new("Cancel plans",Cancel),
                    new("",null),new("Back",Social));
                return;
            }
            void Cancel(){
                if(Land.ResolveOuting(lot,person,journey!.Players,Seat,false))Changed();
                Social();
            }
            void Meet(){
                if(person.Call?.Trip is not {Returning:false} trip || trip.Seat!=Seat){
                    if(Land.StartOuting(lot,person,journey!.Players,Seat) is {} reason){
                        PresentResident(person,where,reason,Plans,Chat,false,"Your invitation is still open.",-1,plan.Kind,null,
                            new("Keep plans",Back),new("Cancel plans",Cancel));
                        return;
                    }
                    Changed();CloseScene();Navigate(ActionId.Resume);return;
                }
                if(!trip.Ready){CloseScene();Navigate(ActionId.Resume);return;}
                var visit=sharedStories[(int)plan.Kind];
                var tea=Land.OutingTea(lot,person);
                Response Offer(int reply){
                    var option=visit.Options[reply];
                    return new(option.Line,()=>{
                        if(Land.Plans(Walker)!=plan || !Land.ResolveOuting(lot,person,journey!.Players,Seat,true,reply,tea)){
                            Plans();return;
                        }
                        End(option.Answer,"You  /  "+option.Line,where,reply,plan.Kind);
                    });
                }
                PresentResident(person,where,visit.Question,Plans,null,false,"A moment together",-1,plan.Kind,null,
                    tea!=null || Land.CanCastTogether(person,Walker)?[Offer(0),Offer(1),Offer(2)]:[Offer(0),Offer(1)]);
            }
            var walk=person.Call?.Trip is {Returning:false} current && current.Seat==Seat?current:null;
            string prompt=walk==null?"Ready to go together?":walk.Ready?"I'm glad you came.":"Stay beside me for a little while.";
            string action=walk==null?"Join outing":walk.Ready?"Spend time together":"Keep walking";
            bool practice=PracticeFacing()!=null;
            PresentResident(person,where,who+"   ·   "+(today?"Today":"Tomorrow"),Social,practice?Social:Chat,false,
                prompt,-1,plan.Kind,practice?new(null,Practice:Demonstrate):null,
                new(action,Meet),new("Cancel plans",Cancel));
        }
        dialogue.Begin(Back);
        if(decision!=null){
            var choice=Relationship(Back);
            if(choice?.Label==decision)choice.Select!();
            else Back();
        }else if(Land.Plans(Walker) is {} plan && plan.Who==person.Identity && plan.Day==Land.MarketDay)Plans();
        else Chat();
    }
}
