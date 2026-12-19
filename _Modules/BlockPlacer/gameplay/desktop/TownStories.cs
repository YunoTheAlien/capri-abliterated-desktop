using System.Windows;
using System.Windows.Controls;
using BlockPlacer.Gameplay;

namespace BlockPlacer.Workshop;

public sealed partial class WorkshopWindow
{
    sealed record Story(string Place,string Opening,string Reply,string Answer,string Date,string Keepsake);
    static readonly Story[] stories=[
        new("Clinic garden","That mint took over the entire bed while I was away. It smells wonderful, though.","Let's make tea","Grab two cups. I'll pretend this was the plan.","Come back when the fireflies are out. I have a blanket and an excellent excuse to leave the weeding.","a sprig of mint pressed between two pages"),
        new("Tide pools","See the silver flash under that ledge? It's been following my shadow.","Hold still together","There! A whole school of tiny fish. They think we're a reef.","The tide will strand us here for an hour. Want to watch the moon come up with me?","a tiny shell with a silver stripe"),
        new("Ridge trail","First one to the ridge gets the last peach. Ready?","Race to the ridge","You almost had me at the bend. Here, half a peach.","I've packed breakfast for two. Sunrise at the summit, just us?","a ribbon tied around a peach stone"),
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
    StackPanel Conversation(Tenant person,string place,string line){
        var body=SiteFrame(person.Name.ToUpperInvariant(),626);
        var columns=TableLine(224,0);body.Children.Add(columns);
        var stage=PortraitStage();stage.Height=308;stage.Children.Add(TownPicture(person.Look,296,0));
        At(columns,0,WornPanel(stage));
        var details=new DockPanel();At(columns,1,WornPanel(details));
        Docked(details,SectionBand(place.ToUpperInvariant(),new string('♥',person.Hearts[Seat])));
        var choices=new StackPanel();Docked(details,choices,Dock.Bottom);
        var speech=Text(line,17,bright);speech.TextWrapping=TextWrapping.Wrap;
        speech.Margin=new Thickness(12);speech.VerticalAlignment=VerticalAlignment.Center;details.Children.Add(speech);
        FitPanel(body,true);return choices;
    }
    void HouseOffer(Settlement town,Tenant guest){
        var design=VillagePlan.Home(guest.Look%16/3);
        var actions=Conversation(guest,town.Name,$"I brought the plans for my {VillagePlan.Names[design].ToLowerInvariant()}. Pick a spot for my letterbox and I'll do the building once the timber and stone arrive.");
        actions.Children.Add(VillageButton("Take home plan",()=>{
            if(Land.TakeHouse(town,journey!.Players,Seat)){
                Changed();Navigate(ActionId.Resume);Notice("Right-click ground to deploy the letterbox");
            }else VillageRoster();
        },true,ItemArt(Tile.Letterbox,18)));
        actions.Children.Add(VillageButton("Later",VillageRoster));
    }
    void Talk(VillageLot lot,Tenant person,Action refresh){
        var story=stories[person.Look%16];
        bool together=Walker.Spouse==person.Identity;
        bool date=person.Hearts[Seat]>=2 && (together || Walker.Spouse==null &&
            !journey!.Players.Any(p=>p.Spouse==person.Identity));
        bool seen=person.Dates[Seat]>0;
        string intro=date?seen?"I still have "+story.Keepsake+". "+story.Date:story.Date:story.Opening;
        var options=Conversation(person,story.Place,intro);
        void Answer(bool yes){
            if(!Land.VisitTenant(lot,person,Seat)){refresh();return;}
            Changed();
            if(date && yes)person.Dates[Seat]=Math.Min(5,person.Dates[Seat]+1);
            string reply=yes?date?"It's a date. Here, I saved something for you.\n\n"+person.Name.Split(' ')[0]+" offers you "+story.Keepsake+".":story.Answer:
                date?"Friends it is. We can still take a break together.":"Stay a bit, then. Tell me what you've been building.";
            var end=Conversation(person,story.Place,reply);
            end.Children.Add(VillageButton("Continue",refresh,true));
        }
        options.Children.Add(VillageButton(date?"Let's go":story.Reply,()=>Answer(true),true));
        options.Children.Add(VillageButton(date?"As friends":"Just talk",()=>Answer(false)));
        options.Children.Add(VillageButton("Back",refresh));
    }
}
