using System.Numerics;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    internal int Booked=-1,Joined,PlayerArea=-1,Flowers=2,Carvings,Tokens=4,Snacks,Blades,Rods;
    internal string Plan="",Booking="",Notice="";
    internal Vector3 Player;
    internal bool Seated;
    internal static readonly Vector3 GuestSeat=new(-15.52f,KyotoKitchen.RaisedFloor,33.846f);
    internal Vector3 Position(Resident p)=>p.Arrived && Roads.Chairs.TryGetValue(p.At,out var seat)?seat.Seat:p.Feet;
    bool Beside(Resident p,float limit)=>!p.Sleeping && p.Area==PlayerArea &&
        Vector3.DistanceSquared(Position(p),Player)<limit && Roads.Visible(Player,Position(p),PlayerArea);
    internal Resident? Near()=>People.Where(p=>Beside(p,4))
        .OrderBy(p=>Vector3.DistanceSquared(Position(p),Player)).FirstOrDefault();
    internal bool CanJoin(Resident p)=>p.Free && Booked<0 && Time is >=60 and <409 &&
        (Time>=345 || p.Id!=Host && p.Id!=Guest);
    internal string Offer(Resident p)=>(Interests[p.Id]&2)!=0 && Day%6!=0?"Fish at north pier":"Tea at Vas’s";
    internal string Ask(Resident p){
        if(Near()!=p)return "Come a little closer.";
        ChatWith(p);
        if(CanJoin(p))return $"I’ve got today free. {Offer(p)}?    [Enter] Yes    [N] Another time"+
            (MineOffer(p)?"    [J] Visit Glowpool":"");
        if(p.Id==Booked)return Joined>=12?"That was lovely. Thank you for coming.":Plan+" · Come join me.";
        if(p.Id==Host || p.Id==Guest){
            if(Time<345)return "I’ve promised a friend some time this morning.";
            if(Shared && Time<490)return "I took a long break with a friend today. I needed that.";
        }
        if(p.Activity=="Cover")return $"I’m covering for {Names[p.Duty]} today.";
        if(p.Activity=="Work" && p.Worked){
            if(p.Id==0)return $"I’ve got {Produce} from the beds. Give me a hand sorting them?";
            if(p.Id==1 || p.Id==7)return $"We have {Meals} servings left. Could you set a tray?";
            if(p.Id==9)return BrewAt>0?"I’m waiting for the orchard leaves to steep.":$"There are {Cups} cups in this batch.";
        }
        if(p.Stress>=4)return "I’ve had a long week. A quiet walk would help.";
        if(p.LastGift>0)return "That gift made my day. I keep it by the window.";
        return p.Activity switch{
            "Work"=>"I’m here until late afternoon. Can I help you with anything?",
            "Morning errand"=>"Just picking something up before I start.",
            "Festival"=>"Find a place by the drum. You can see above the stalls there.",
            "Fireworks"=>"Look at the water when the lights go up!",
            _=>p.Free?"I’m taking today for myself.":"I’m taking a moment to breathe."};
    }
    internal string Answer(Resident p,char answer){
        if(Near()!=p)return "They’ve moved on.";
        if(answer=='N')return "Another day, then.";
        if(answer is 'A' or 'J'){
            if(!CanJoin(p) || answer=='J' && !MineOffer(p))return "Let’s find another time.";
            Booked=p.Id;Plan=answer=='J'?"Explore Glowpool · first ore seam":Offer(p);
            Booking=answer=='J'?"seam0/0":Plan.StartsWith("Fish")?"pier":"guest";
            Schedule(p);return Plan+(Booking=="guest"?" · Press F to sit opposite me.":" · Stay together for a little while.");
        }
        if(answer=='G'){
            if(p.LastGift==Day)return "One gift today is plenty.";
            if(Carvings+Flowers==0)return "Gather flowers on the moss trail or carve cedar at the joinery.";
            bool wood=Carvings>0;
            if(wood)Carvings--;else Flowers--;
            bool favourite=(Interests[p.Id]&(wood?8:4))!=0;
            Remember(p,wood?1:0);
            p.LastGift=Day;ChangeHearts(p,favourite?3:1);p.Stress=Math.Max(0,p.Stress-1);
            return favourite?"How did you know? I’ll keep this by my window.":"You thought of me. Thank you.";
        }
        if(answer!='H')return Ask(p);
        if(!p.Arrived || !p.Worked || p.Activity is not ("Work" or "Cover") || Time>=490)
            return "Catch me at my post during my shift.";
        if(p.LastHelp==Day)return "Thanks for helping earlier.";
        string line;
        switch(p.Duty){
            case 0:
                if(Produce==0)return "We need ripe vegetables first.";
                Produce--;Snacks++;line="Thanks for sorting. Take this tomato from the morning crop.";break;
            case 1:case 7:
                if(Meals==0)return "The kitchen is waiting for today’s catch.";
                Meals--;Snacks++;line="Thanks for setting the trays. I packed a rice ball for you.";break;
            case 2:
                if(Blades>0)return "Forge upgrades here with iron and cedar.";
                Goods.Blade=1;
                Blades++;line="I learned to grind an edge on this pattern. This one’s yours.";break;
            case 5:case 8:
                if(Rods>0)return "Take your rod to Lee for the next upgrade.";
                Goods.Rod=1;
                Rods++;line="My first cast caught a boot. Try your luck with this spare rod.";break;
            case 9:
                if(Cups==0)return "Come back once the pot is ready.";
                Cups--;Snacks++;line="I steeped these orchard leaves myself. Take a cup.";break;
            case 12:
                if(Boards==0)return "We need cedar from the hollow.";
                Boards--;Carvings++;line="I saved an offcut. A few strokes and you’ve got a little bird.";break;
            default:Tokens++;line="That saved me a second trip. Take a market token for tonight.";break;
        }
        Remember(p,2);
        p.LastHelp=Day;ChangeHearts(p,1);p.Stress=Math.Max(0,p.Stress-1);return line;
    }
    void ServeTea(){
        if(Cups>0)Cups--;
        if(Meals>0)Meals--;
    }
    void MeetPlayer(){
        if(Booked<0 || Time>=490 || Joined>=12)return;
        var p=People[Booked];
        if(!p.Arrived || !Beside(p,5) || Booking=="guest" && !Seated){Joined=0;return;}
        if(++Joined<12)return;
        Remember(p,Booking=="pier"?3:Booking=="guest"?4:5);
        ChangeHearts(p,2);p.LastOuting=Day;p.LastVisit=Day;p.Stress=Math.Max(0,p.Stress-2);
        if(Booking=="pier" && Meals<6)Meals++;
        if(Booking=="guest")ServeTea();
        if(Booking=="seam0/0")GatherOre(p);
        Notice=p.Name+" · Thanks for making time for me.";
    }
    int picked,cut,festivalGift;
    internal string LocalAction(){
        if(PlayerArea!=-1)return "";
        if(Seated)return "Stand";
        if(Booked>=0 && Booking=="guest" && Time<490 && Vector3.DistanceSquared(Player,GuestSeat)<3.24f &&
            Roads.Visible(Player,GuestSeat,-1))return "Sit";
        bool Close(string key)=>Vector3.DistanceSquared(Player,Roads.Points[key].Feet)<6.25f;
        if(Close("moss") && picked!=Day)return "Gather";
        if(Close("lumber") && cut!=Day)return "Collect";
        if(Close("bench") && Boards>0)return "Carve";
        if(EventOpen && Festival>=0 && (Close("court0") || Close("court7")) && festivalGift!=Day)return "Trade";
        return "";
    }
    internal string UsePlace(){
        switch(LocalAction()){
            case "Sit":Seated=true;return "Seated at Vas’s · F to stand.";
            case "Stand":Seated=false;return "You stand up.";
            case "Gather":picked=Day;Flowers++;return "Woodland flowers for a neighbour.";
            case "Collect":cut=Day;Goods.Timber++;return "A fallen cedar limb. Saw it at the mill carriage.";
            case "Carve":Boards--;Carvings++;return "A carved cedar bird to give away.";
            case "Trade":
                if(Tokens<1)return "Help a neighbour for a market token.";
                Tokens--;festivalGift=Day;Snacks++;return "A festival sweet wrapped in paper.";
            default:return "";
        }
    }
}
