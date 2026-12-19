using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class DiveNeighbour
    {
        [DataMember] public int Paid, Done, Specials;
        [DataMember] public bool Accepted;
        // Zero means behind the counter. Rebuild the walk from the saved square after loading.
        [DataMember(EmitDefaultValue=false)] public int Outside;
        // A trip can be saved at the destination, on the walk home or after pickup.
        [DataMember(EmitDefaultValue=false)] public int ErrandDay, ParcelDay, CollectedDay;
        [DataMember(EmitDefaultValue=false)] public int Chats, ChatDay, Reply;
        [DataMember(EmitDefaultValue=false)] public int Project, ProjectDay, ProjectChat, ProjectChats, Pattern, Helping, GiftDay;
        [DataMember(EmitDefaultValue=false)] public int Stress, LastMeet;
        [DataMember(EmitDefaultValue=false)] public int CatchDay;
        [DataMember(EmitDefaultValue=false)] public int DressDay, Dress;
        [DataMember(EmitDefaultValue=false)] public Dictionary<int,int> Friends;
        [DataMember(EmitDefaultValue=false)] public int OutingDay, Outing, OutingReply, Memories;
        internal int Hearts { get { return Math.Min(5,Math.Min(5,Chats)+Math.Min(2,Done)+(Memories==0 ? 0 : 1)+(GiftDay==0 ? 0 : 1)); } }
        internal bool ParcelReady { get { return Done>0 && ParcelDay>CollectedDay; } }
        internal int From, Motion, Facing, Stride, Stop, Shift, Retry, Bench;
        internal bool Arrived;
        internal Queue<int> Route;
    }

    internal sealed class DiveOffer
    {
        internal readonly string Item, Label;
        internal readonly int Count, Price;
        internal DiveOffer(string item, string label, int count, int price)
        {
            Item = item; Label = label; Count = count; Price = price;
        }
    }

    internal sealed class DiveOrder
    {
        internal readonly string Item, Line;
        internal readonly int Count, Pay;
        internal DiveOrder(string item, int count, int pay, string line)
        {
            Item = item; Count = count; Pay = pay; Line = line;
        }
    }

    internal sealed partial class DiveWorld
    {
        internal const int Board = 31609;
        // The first five positions own shops. Append visitors without reordering saved friendships.
        internal static readonly string[] NamesInTown = { "Lucy", "Vas", "Lee", "Clover", "Anna",
            "Cherry", "Chesa", "Fiona", "Justin", "Kira", "Kora", "Laura", "Lex", "Luna", "Ren", "Sophie" };
        // Indexed by the saved friendship order. The first five already run shops.
        internal static readonly string[] Jobs={"Shopkeeper","Innkeeper","Blacksmith","Farmer","Nurse",
            "Fisher","Vet","Waitress","Ferry captain","Bartender","Farmhand","Mayor","Carpenter","Diver","Clockmaker","Lantern maker"};
        private const int WorkStart=209, WorkEnd=490;
        private bool ShiftToday(int i)
        {
            return i>=S.Town.Length && (Life.Day+i)%5!=0 &&
                !(Life.MeetDay==Life.Day && Life.MeetWho==i);
        }
        internal bool OnDuty(int i)
        {
            int t=Life.Clock%750;
            return t>=WorkStart && t<WorkEnd && ShiftToday(i) && !OnBreak(i) && MeetingSlot(i-S.Town.Length)<0;
        }

        // Follow moved lots. Keep the doorstep open and use the street for an
        // unfinished shop or a blocked approach, without touching player builds.
        private int WorkSpot(int i)
        {
            int room,side=1;
            switch (i)
            {
                case 5: return Jetty-300;
                case 6: room=11; break;
                case 7: room=8; side=-1; break;
                case 8: return Jetty-199;
                case 9: room=OrchardKitchen; break;
                case 10: return Free(32968) ? 32968 : Visitors[i-S.Town.Length].Corner;
                case 11: room=TownHall; break;
                case 12: room=Joinery; side=-1; break;
                case 13: return Cell(Harbour,12,9);
                case 14: room=Joinery; break;
                case 15: room=7; break;
                default: return Visitors[i-S.Town.Length].Corner;
            }
            int front;
            if (room<12) front=ShopStep(room-7);
            else if (!S.Travel.TryGetValue(Cell(room,20,18),out front)) return Visitors[i-S.Town.Length].Corner;
            for(int row=0;row<=2;row++)
            {
                int spot=front+side+100*row;
                if (Free(spot) && !S.Travel.ContainsValue(spot)) return spot;
            }
            return Visitors[i-S.Town.Length].Corner;
        }

#if CHECKS
        internal string RosterStatus(int i)
        {
            if (i<S.Town.Length) return !Open(i) ? "Awaiting shop" : ResidentStatus(i);
            if (OnBreak(i) || i==GuestIndex || AtMeeting(i)) return ResidentStatus(i);
            if (Z(Speaker(i).Outside)==Harbour && !OnDuty(i)) return "Leaving beach";
            if (!ShiftToday(i)) return MeetingReserved(i) ? "Meeting you" : "Day off";
            if (OnDuty(i)) return ResidentStatus(i);
            return Life.Clock%750<WorkStart ? "Starts "+TownTime(WorkStart) : "Off duty";
        }
#endif
        internal int WorkItem(int i)
        {
            if (!OnDuty(i)) return -1;
            switch(i)
            {
                case 5: return 7;
                case 7: case 9: return 8;
                case 8: case 10: case 12: case 15: return 9;
                default: return -1;
            }
        }

        private bool WorkWalk(int i,DiveNeighbour n,bool loading)
        {
            bool shift=OnDuty(i),beach=Z(n.Outside)==Harbour;
            if (!shift && !beach) return false;
            if (!loading && n.Motion==0 && (n.Outside==S.Player || n.Outside==S.Her))
            {
                foreach (int d in Steps)
                    if (Passage(n.Outside,n.Outside+d) && !S.Travel.ContainsValue(n.Outside+d) &&
                        ChangeRoom(n,n.Outside+d)) break;
                return true;
            }
            int post=WorkSpot(i);
            int pier=Docks[1]+(i==8 ? 1 : 0);
            int path=Trail+(i==8 ? 1 : 0);
            if (beach && !shift)
            {
                if (!loading && n.Motion==0)
                {
                    if (n.Outside!=path) WalkTo(n,path);
                    else if (ChangeRoom(n,pier)) n.Stop=Visitors[i-S.Town.Length].Corner;
                }
                return true;
            }
            if (n.Outside==0 || !Free(n.Outside)) return false;
            if (loading || n.Motion>0) return true;
            if (!beach && Z(post)==Harbour)
            {
                if (n.Outside==pier) ChangeRoom(n,path);
                else WalkTo(n,pier);
                return true;
            }
            if (n.Outside!=post) { WalkTo(n,post); return true; }
            n.Facing=i==5 ? 3 : i==8 ? 1 : 2;
            if (i==5 && n.CatchDay!=Life.Day && Open(1) && Life.FarmStock[1]<6)
            {
                n.CatchDay=Life.Day;
                Life.FarmStock[1]++;
                Dirty=true;
            }
            if (i==10) CollectFarmDelivery();
            if (i==9 && Life.BrewDay!=Life.Day && Life.BrewCups==0 && Life.FarmStock[2]>1 && IsTap(BrewStand))
            {
                Life.FarmStock[2]--;
                StartBrew();
            }
            return true;
        }

        // The return tile is the actual front step, even before the shop opens.
        internal int ShopStep(int i)
        {
            int step;
            if (S.Travel.TryGetValue(Cell(7+i,20,18),out step) && Z(step)==3) return step;
            return Landing(S.Lots[i],Foot(Buildings[i]));
        }

        internal string ShopBearing(int i)
        {
            if (Level==7+i) return "You’re here";
            int origin=S.Player;
            if (Level!=3)
            {
                int exit=Level<=2 ? 2220 : Level<=6 ? GlowExit : Cell(Level,20,18);
                if (!S.Travel.TryGetValue(exit,out origin) || Z(origin)!=3) return "View entrance on map";
            }
            int step=ShopStep(i);
            int dx=X(step)-X(origin),dy=Y(step)-Y(origin);
            if (dx==0 && dy==0) return "At the entrance";
            string vertical=dy==0 ? "" : Math.Abs(dy)+(dy<0 ? " north" : " south");
            string horizontal=dx==0 ? "" : Math.Abs(dx)+(dx<0 ? " west" : " east");
            return (Level==3 ? "" : "From exit   ") + vertical + (dx*dy==0 ? "" : "   ·   ") + horizontal;
        }
        internal static readonly string[] Invitations = { "The stall opens early for growers.",
            "I'll brew a pot for the morning crowd.", "I can fix the whole lane's tools here.",
            "I'd love a garden with room for beans.", "I'll keep a bed ready for cave explorers." };
        internal static readonly string[] Prizes = { "chest", "cupboard", "table", "fence_wood", "lamp" };
        internal static readonly DiveOffer[] Parcels = {
            new DiveOffer("tomato","Tomato",1,0), new DiveOffer("meal","Packed lunch",1,0),
            new DiveOffer("charcoal","Charcoal",1,0), new DiveOffer("seeds","2 seeds",2,0),
            new DiveOffer("fresh herbs","Fresh herbs",1,0)
        };

        internal string ParcelStatus(int i)
        {
            var n=S.Town[i];
            if (n.Done==0) return "Make one delivery to unlock";
            if (n.ParcelReady) return "Ready at counter";
            if (n.CollectedDay==Life.Day) return "Collected today";
            return "Awaiting delivery";
        }

        internal void CollectParcel(int i)
        {
            if (!AtShop(i)) return;
            var n=S.Town[i];
            if (!n.ParcelReady) { Message=ParcelStatus(i); return; }
            DiveOffer parcel=Parcels[i];
            n.CollectedDay=Life.Day;
            Give(parcel.Item,parcel.Count);
            Message=NamesInTown[i]+" packed "+parcel.Label.ToLowerInvariant()+" for you";
        }
        internal static readonly DiveOffer[][] Stockrooms = {
            new[] { new DiveOffer("seeds", "4 seeds", 4, 2), new DiveOffer("rocks", "3 stone", 3, 4), new DiveOffer("raw_iron", "2 ore", 2, 3) },
            new[] { new DiveOffer("meal", "3 meals", 3, 4), new DiveOffer("fresh herbs", "Fresh herbs", 1, 4), new DiveOffer("meal", "5 meals", 5, 3) },
            new[] { new DiveOffer("iron_ingot", "Iron bar", 1, 6), new DiveOffer("charcoal", "3 charcoal", 3, 4), new DiveOffer("gear", "Iron gear", 1, 4) },
            new[] { new DiveOffer("planks", "4 boards", 4, 4), new DiveOffer("bark", "4 bark", 4, 3), new DiveOffer("small_gear", "2 wood gears", 2, 2) },
            new[] { new DiveOffer("heal", "Full recovery", 1, 2), new DiveOffer("meal", "2 meals", 2, 3), new DiveOffer("seeds", "10 seeds", 10, 2) }
        };
        private static readonly DiveOrder[][] Orders = {
            new[] { new DiveOrder("carrot", 2, 9, "Two carrots for the lunch baskets."),
                new DiveOrder("stick", 4, 6, "My price signs need new stakes."),
                new DiveOrder("tomato", 3, 14, "Can you fill my last tomato crate?") },
            new[] { new DiveOrder("fresh herbs", 2, 10, "I'm testing a fresh garden tea."),
                new DiveOrder("meal", 3, 8, "The courier crew is staying for lunch."),
                new DiveOrder("chilli", 2, 12, "A pinch of heat for the winter menu.") },
            new[] { new DiveOrder("charcoal", 3, 8, "The hearth is down to embers."),
                new DiveOrder("flint", 2, 10, "I need new edges for my chisels."),
                new DiveOrder("gear", 1, 13, "One gear will get the clock ticking.") },
            new[] { new DiveOrder("bark", 4, 8, "The garden paths need fresh mulch."),
                new DiveOrder("lettuce", 3, 12, "I promised salad for the picnic."),
                new DiveOrder("small_gear", 2, 12, "Can we fix my watering wheel?") },
            new[] { new DiveOrder("garlic", 2, 11, "I'm cooking a big pot of broth."),
                new DiveOrder("potato", 3, 13, "The volunteers asked for baked potatoes."),
                new DiveOrder("meal", 4, 12, "Will you pack food for the night shift?") }
        };

        internal bool Open(int i) { return S.Travel.ContainsKey(S.Lots[i]); }

        private static readonly string[] Errands={"cart","well","mill",Greenhouse,TownBoard};
        private static readonly string[] Breaks={"arbour","neoni-public-bench","cherry","well","roses"};
        private readonly Dictionary<int,int> laneParents=new Dictionary<int,int>();
        private readonly Queue<int> laneSearch=new Queue<int>();

#if CHECKS
        private static readonly string[] ErrandNames={"Sorting produce","Filling the kettle","Checking the wheel","Tending seedlings","Posting clinic hours"};
        private static readonly string[] BreakNames={"At the pavilion","Resting on the bench","Under the blossoms","At the spring","By the roses"};
        private static readonly string[] Work={"Selling produce","Brewing tea","Repairing tools","Packing seeds","Seeing patients"};
        private string ResidentStatus(int i)
        {
            if (OnBreak(i)) return BreakStatus(i);
            if (i==GuestIndex && Level!=3)
                return Cave ? "Exploring "+Areas[Level] : Level<=2 ? "Visiting Neoni House" : "Visiting "+Areas[Level];
            if (AtMeeting(i)) return OutingNames[Meeting];
            if (OnDuty(i))
            {
                int post=WorkSpot(i);
                if (Speaker(i).Outside!=post) return Z(post)==Harbour ? "To the beach" : "To work";
                switch (i)
                {
                    case 5: return "Sea fishing";
                    case 6: return "Clinic rounds";
                    case 7: return "Serving lunch";
                    case 8: return "At the ferry";
                    case 9: return "Mixing drinks";
                    case 10: return "Market harvest";
                    case 11: return "Town notices";
                    case 12: return "Joinery";
                    case 13: return "Reef survey";
                    case 14: return "Clock repairs";
                    case 15: return "Market lanterns";
                }
            }
            if (i>=S.Town.Length) return Visitors[i-S.Town.Length].Role;
            var n=S.Town[i];
            if (n.Outside==0) return Work[i];
            if (n.Shift==0) return "Returning to shop";
            if (n.Shift==3) return n.Arrived ? "At the night market" : "Going to the pavilion";
            if (!n.Arrived) return n.Shift==1 ? "Out on an errand" : "Taking a break";
            if (n.Shift==2 && i==2 && GrowingSeason!=0) return "By the cherry tree";
            if (n.Shift==2 && i==4 && GrowingSeason==3) return "By the planter";
            return n.Shift==1 ? ErrandNames[i] : BreakNames[i];
        }
#endif

        internal int ResidentAt(int at)
        {
            if (Z(at)==3)
                for (int i=0;i<S.Town.Length;i++)
                    if (S.Town[i].Outside==at && Open(i)) return i;
            return -1;
        }

        private const int ErrandLength=112,BreakLength=94;
        private int ShiftAt(int i,int clock)
        {
            int time=clock%750, job=ErrandStart(i), rest=BreakStart(i);
            if (MarketTonight && time>=MarketDeparture(i) && time<MarketEnd) return 3;
            if (time>=job && time<job+ErrandLength) return 1;
            if (time>=rest && time<rest+BreakLength) return 2;
            return 0;
        }

        private static int ErrandStart(int i) { return 18+46*i; }
        private static int BreakStart(int i) { return 430+29*i; }
        // Only the person in this conversation can volunteer their plans.
        internal string AskToday(int i)
        {
            if (!CanChat(i)) return "";
            int time=Life.Clock%750;
            if (Life.MeetDay==Life.Day && Life.MeetWho==i && Appointment!="")
                return time<MeetEnd ? "Our plan for today? "+PlacesToMeet[Life.MeetKind]+" at 15:00." : "I'm done for today.";
            if (OnBreak(i)) return BreakGreeting(i);
            if (AtMeeting(i)) return Fireworks ? "I came to watch the fireworks from the riverbank." :
                MarketOpen ? "I'm folding lanterns at the night market." : "I'm spending some time at "+OutingNames[Meeting]+".";
            if (i>=S.Town.Length)
            {
                if (MeetingSlot(i-S.Town.Length)>=0) return "I'm meeting a friend in town today.";
                if (!ShiftToday(i)) return "I've got today off. What did you have in mind?";
                if (time>=WorkEnd) return "I'm finished for the day. It's good to see you.";
                string[] posts={"the pier","the clinic","the tea house","the ferry","the orchard kitchen","the garden",
                    "the town hall","the joinery","the reef","the joinery","the market"};
                return "I'm at "+posts[i-S.Town.Length]+" from "+TownTime(WorkStart)+" until "+TownTime(WorkEnd)+".";
            }
            int job=ErrandStart(i),rest=BreakStart(i);
            if (S.Town[i].Outside!=0)
            {
                if (ShiftAt(i,time)==1) return "I'm running errands until "+TownTime(job+ErrandLength)+".";
                if (ShiftAt(i,time)==2) return "I'm on my break until "+TownTime(rest+BreakLength)+".";
                if (ShiftAt(i,time)==3) return "I'm helping at the market until "+TownTime(MarketEnd)+".";
                return "I'm on my way back to work.";
            }
            if (time<job) return "I've got an errand to run at "+TownTime(job)+".";
            if (time<rest) return "I'll take a break at "+TownTime(rest)+".";
            if (MarketTonight && time<MarketDeparture(i)) return "I'm leaving for the market at "+TownTime(MarketDeparture(i))+".";
            return "I'll be here for the rest of today.";
        }

        internal bool IsTap(int p) { return p==BrewStand && Kind(p)=="crates"; }
        internal string TapAction { get { return Life.BrewCups==0 ? "Brew" : Life.Clock<Life.BrewReady ? "Check" : "Drink"; } }
        internal string TapHint
        {
            get
            {
                if (Life.BrewCups==0) return "Brew three cups with one fresh herb";
                if (Life.Clock<Life.BrewReady) return "Garden brew ready in "+SecondsUntil(Life.BrewReady-Life.Clock);
                return "Garden brew   ·   "+Life.BrewCups+" left   ·   +3 HP";
            }
        }
        private void StartBrew()
        {
            Life.BrewDay=Life.Day;
            Life.BrewReady=Life.Clock+50;
            Life.BrewCups=3;
            Dirty=true;
        }
        private string ServeBrew()
        {
            if (Life.BrewCups==0)
            {
                if (Held("fresh herbs")==0) return "Bring one fresh herb for the next batch.";
                Give("fresh herbs",-1);
                StartBrew();
            }
            if (Life.Clock<Life.BrewReady) return TapHint;
            if (S.Health>=10) return "Full health. Save a cup for later.";
            Life.BrewCups--;
            S.Health=Math.Min(10,S.Health+3);
            Dirty=true;
            return "A cup of garden brew. "+Life.BrewCups+" left.";
        }

        internal string WorkOffer(int i)
        {
            if (i<S.Town.Length || !CanChat(i) || !OnDuty(i) || Speaker(i).Outside!=WorkSpot(i)) return "";
            switch (i)
            {
                case 6: return Together && Life.Health<10 ? "Pet care · 2 coins" : "";
                case 7: return Life.FarmStock[1]>0 && Open(1) ? "Lunch · 2 coins" : "";
                case 9: return !IsTap(BrewStand) ? "" : Life.BrewCups==0 ? "Brew · 1 herb" : TapAction+" garden brew";
                case 12: return "1 board · 2 logs";
                default: return "";
            }
        }
        internal string AcceptWork(int i)
        {
            if (WorkOffer(i)=="") return "I can't do that just now.";
            if (i==9) return ServeBrew();
            if (i==12)
            {
                if (S.Timber<2) return "Bring me two logs and I'll cut a board.";
                S.Timber-=2;
                S.Boards++;
                Dirty=true;
                return "One board. Mind the rough edge.";
            }
            if (S.Coins<2) return "You'll need two coins.";
            S.Coins-=2;
            Dirty=true;
            if (i==6)
            {
                Life.Health=Math.Min(10,Life.Health+4);
                return "All patched up. Give your pet a little rest.";
            }
            Life.FarmStock[1]--;
            S.Meals++;
            return "I packed you a lunch from today's delivery.";
        }
        internal const int DayTick=8;
        private static string SecondsUntil(int steps) { return ((steps*DayTick*32+999)/1000)+"s"; }

        // One search per trip, or when the next step or destination changes.
        // Walk the live tile graph so both bridges, gates and player fences apply.
        private bool FindResidentRoute(DiveNeighbour n,int start,int home,string target,int meeting=0,bool outing=false)
        {
            laneParents.Clear();
            laneSearch.Clear();
            laneSearch.Enqueue(start);
            laneParents.Add(start,0);
            while (laneSearch.Count!=0)
            {
                int p=laneSearch.Dequeue();
                bool finish=meeting!=0 ? p==meeting : target==null && p==home;
                for (int j=0;!finish && j<4;j++)
                {
                    int q=p+Steps[j];
                    if (laneParents.ContainsKey(q) || !Passage(p,q)) continue;
                    if (meeting==0 && target!=null && Kind(q)==target)
                    {
                        n.Stop=At(q);
                        finish=true;
                    }
                    else if (Free(q) && (q==home || ResidentAt(q)<0) &&
                        (!outing || (q!=S.Player && q!=S.Her && SpeakerAt(q)<0)))
                    {
                        laneParents.Add(q,p);
                        laneSearch.Enqueue(q);
                    }
                }
                if (!finish) continue;
                var reverse=new Stack<int>();
                for (int q=p;q!=start;q=laneParents[q]) reverse.Push(q);
                n.Route=new Queue<int>(reverse);
                if (meeting!=0) n.Stop=Pavilion;
                else if (target==null) n.Stop=home;
                return true;
            }
            return false;
        }

        internal void ResidentStep()
        {
            for (int i=0;i<S.Town.Length;i++)
            {
                if (!Open(i)) continue;
                var n=S.Town[i];
                int shift=ShiftAt(i,Life.Clock);
                if (MeetingReserved(i)) shift=0;
                if (n.Outside==0 && MeetingReserved(i)) PrepareMeeting(i);
                if (BookedNow(i) && Life.MeetKind==1 && WalkToDock(n,ShopStep(i))) continue;
                if (n.Outside==0 && shift==3) DressAtHome(i,Season==1 ? 1 : 4);
                n.Bench=0;
                if (n.Outside==0 && shift==0) continue;
                int home=ShopStep(i);
                if (n.Outside!=0 && (Z(n.Outside)!=3 || !Free(n.Outside)))
                {
                    // A building may have been placed over a visitor during editing.
                    n.Outside=n.Motion=n.ErrandDay=0;
                    n.Route=null;
                    Dirty=true;
                }
                if (n.Shift!=shift)
                {
                    n.Shift=shift;
                    n.Route=null;
                    n.Retry=0;
                }
                if (n.Retry>Life.Clock) continue;
                string target=shift==1 ? Errands[i] : shift==2 ? Breaks[i] : shift==3 ? "arbour" : null;
                int start=n.Outside==0 ? home : n.Outside;
                if (n.Route==null || (shift==0 ? n.Stop!=home : Kind(n.Stop)!=target) ||
                    (n.Route.Count>0 && (!Free(n.Route.Peek()) || !Passage(start,n.Route.Peek()))))
                {
                    n.Arrived=false;
                    n.Route=null;
                    int meeting=shift==3 ? FestivalSpot(i) : 0;
                    bool atMarket=meeting!=0 && Free(meeting) && Free(start) &&
                        FindResidentRoute(n,start,home,target,meeting);
                    if (!Free(start) || (!atMarket && !FindResidentRoute(n,start,home,target)))
                    {
                        // Removed fixture or a fenced-off exit. Never leave a worker stranded.
                        n.Outside=n.Motion=n.ErrandDay=0;
                        n.Retry=Life.Clock+30;
                        Dirty=true;
                        continue;
                    }
                }
                if (n.Outside==0)
                {
                    if (shift==0 || ResidentAt(home)>=0) continue;
                    n.Outside=home;
                    n.Facing=2;
                    Dirty=true;
                    continue;
                }
                if (n.Route.Count==0)
                {
                    if (shift==0)
                    {
                        if (n.ErrandDay==Life.Day) n.ParcelDay=Life.Day;
                        n.ErrandDay=0;
                        n.Outside=n.Motion=0;
                        n.Route=null;
                        Dirty=true;
                    }
                    else if (!n.Arrived)
                    {
                        n.Arrived=true;
                        n.ErrandDay=shift==1 ? Life.Day : 0;
                        if (i==0 && shift==1) CollectFarmDelivery();
                        Dirty=true;
                        for(int j=0;j<4;j++) if(At(start+Steps[j])==n.Stop) n.Facing=j;
                        if (shift==3) n.Facing=i==0 || i==4 ? 1 : i==3 ? 3 : 2;
                    }
                    if (shift==2 && n.Arrived) RestOnBench(n,i,true);
                    continue;
                }
                int next=n.Route.Peek();
                if (ResidentAt(next)>=0) { n.Route=null; continue; }
                n.From=start;
                n.Outside=n.Route.Dequeue();
                n.Facing=Array.IndexOf(Steps,next-start);
                n.Motion=10;
                n.Stride^=2;
                Dirty=true;
            }
        }
        internal static int TotalCost(int i) { return i == 0 ? 0 : i == 1 ? 7 : 8; }
        internal int Stage(int i)
        {
            int n = S.Town[i].Paid;
            return Open(i) ? 4 : n < 3 ? 0 : n < 7 ? 1 : n < TotalCost(i) ? 2 : 3;
        }
        internal string StageName(int i)
        {
            switch (Stage(i))
            {
                case 0: return "Foundation";
                case 1: return "Timber frame";
                case 2: return "Iron fittings";
                case 3: return "Invite " + NamesInTown[i];
                default: return NamesInTown[i];
            }
        }
        internal static readonly string[] BuildingParts = { "rocks", "planks", "iron_ingot" };
        internal static readonly int[] Thresholds = { 3, 7, 8 };
        internal int Remaining(int i) { return Stage(i) >= 3 ? 0 : Thresholds[Stage(i)] - S.Town[i].Paid; }

        internal void ReadTown()
        {
            bool legacy = S.Version < 3;
            if (legacy)
            {
                S.Town = NewTown();
                for (int i = 0; i < Sites.Length; i++) if (Open(i)) S.Town[i].Paid = TotalCost(i);
                Dirty = true;
            }
            if (S.Town == null || S.Town.Length != Sites.Length || !Open(0)) throw new InvalidDataException("Unknown lane");
            for (int i = 0; i < Sites.Length; i++)
            {
                DiveNeighbour n = S.Town[i];
                if (n == null || n.Paid < 0 || n.Paid > TotalCost(i) || n.Done < 0 || n.Specials < 0 || n.Specials > n.Done ||
                    n.Chats<0 || n.Chats>n.ChatDay || n.ChatDay>Life.Day || (n.Chats==0)!=(n.ChatDay==0) ||
                    n.Reply<0 || n.Reply>1 || !ValidProject(n) ||
                    (Open(i) ? Kind(S.Lots[i]) != Buildings[i] || n.Paid != TotalCost(i) :
                        Kind(S.Lots[i]) != "site" || n.Done > 0 || n.Accepted || n.Chats>0))
                    throw new InvalidDataException("Unknown plot");
            }
        }
        internal static DiveNeighbour[] NewTown()
        {
            DiveNeighbour[] rows = new DiveNeighbour[Sites.Length];
            for (int i = 0; i < rows.Length; i++) rows[i] = new DiveNeighbour();
            return rows;
        }

        internal void BuildSite(int i)
        {
            int at = S.Lots[i], stage = Stage(i);
            string before = StageName(i);
            if (i == 0 || stage == 4 || !Adjacent(at)) return;
            if (stage == 3)
            {
                Remove(at);
                Portal(at, Buildings[i], Cell(7 + i, 20, 17));
                Visit(S.Travel[at]);
                Message = NamesInTown[i] + " moved in!    •    Visit the counter";
                return;
            }
            string part = BuildingParts[stage];
            int amount = Math.Min(Remaining(i), Held(part));
            if (amount == 0) { Message = "Bring " + NameOf(part) + " for the " + StageName(i).ToLowerInvariant(); return; }
            Give(part, -amount);
            S.Town[i].Paid += amount;
            if (Stage(i)!=stage)
            {
                FitShop(i,Stage(i));
                if (Stage(i)==3) SeparateFurniture(false);
            }
            Revision++;
            Message = Stage(i) != stage ? "Finished the " + before.ToLowerInvariant() : "Added " + amount + " " + NameOf(part);
        }

        internal static bool IsCounter(int at)
        {
            return Z(at) >= 7 && Z(at) < 12 && Y(at) == 13 && (X(at) == 19 || X(at) == 20);
        }

        internal bool AtShop(int i)
        {
            return i >= 0 && Level == 7 + i && Open(i) &&
                (Adjacent(Cell(Level, 19, 13)) || Adjacent(Cell(Level, 20, 13)));
        }

        internal DiveOrder Request(int i) { return Orders[i][S.Town[i].Done % Orders[i].Length]; }
        internal int DeliveryPay(int i) { return Request(i).Pay+(S.Town[i].Hearts==5 ? 1 : 0); }

        internal void TakeRequest(int i)
        {
            if (!Open(i)) return;
            DiveNeighbour n = S.Town[i];
            DiveOrder order = Request(i);
            if (!n.Accepted)
            {
                n.Accepted = Dirty = true;
                Message = "Accepted    •    Deliver to " + NamesInTown[i] + " at the counter";
                return;
            }
            if (!AtShop(i)) { Message = "Deliver in person at the " + Areas[7 + i].ToLowerInvariant(); return; }
            if (Held(order.Item) < order.Count) { Message = "Bring " + order.Count + " " + NameOf(order.Item); return; }
            Give(order.Item, -order.Count);
            int pay=DeliveryPay(i);
            S.Coins += pay;
            n.Accepted = false;
            n.Done++;
            Message = "Delivered    +" + pay + " coins    •    Special in stock";
            if (n.Done == Orders[i].Length)
            {
                Give(Prizes[i], 1);
                Message = NamesInTown[i] + " gave you a " + NameOf(Prizes[i]) + "    •    +" + pay + " coins";
            }
        }

        // Lucy collects one ripe community crop per order at the cart.
        // Only the original market beds participate. A player harvest or
        // replant takes a bed out of the rotation permanently.
        internal void CollectFarmDelivery()
        {
            if (Life.HarvestDay==Life.Day || Life.MarketBeds==null) return;
            Life.HarvestDay=Life.Day;
            for(int line=0;line<3;line++)
            {
                if (Life.FarmStock[line]>=6 || (line>0 && !Open(1))) continue;
                int selected=0;
                foreach(int p in Life.MarketBeds)
                {
                    if (Z(p)!=3 || Kind(p)!="neoni-grow-bed-mature" || !S.Plantings.ContainsKey(p) ||
                        p==S.Player || p==S.Her || S.Watered.ContainsKey(p)) continue;
                    int crop=Plant(p);
                    if ((line==2 ? crop==2 : line==1 ? crop==4 || crop==6 : crop==0) &&
                        (selected==0 || p<selected)) selected=p;
                }
                if (selected==0) continue;
                S.Pieces[selected]="neoni-grow-bed-seedlings";
                S.Due[selected]=Now+GrowthTime(selected);
                ResourceRevision++;
                Life.FarmStock[line]+=line==2 ? 3 : 1;
            }
            Dirty=true;
        }

        internal static int FarmLine(int i,int slot)
        {
            return i==0 && slot==0 ? 0 : i==1 && (slot==0 || slot==1) ? slot+1 : -1;
        }

        internal void Trade(bool sell, int slot = 0)
        {
            int i = Shop;
            if (!AtShop(i)) return;
            if (sell)
            {
                if (Count(S.Crop) < 1) { Message = "No " + Food[S.Crop] + " to sell"; return; }
                Add(S.Crop, -1);
                if (i==0) Life.FarmStock[0]++;
                if (i==1) Life.FarmStock[S.Crop==2 ? 2 : 1]++;
                S.Coins += 3;
                Message = "Sold one " + Food[S.Crop] + "    +3 coins";
                return;
            }
            if (slot < 0 || slot >= Stockrooms[i].Length) return;
            DiveNeighbour n = S.Town[i];
            DiveOffer offer = Stockrooms[i][slot];
            int supply=FarmLine(i,slot);
            if (supply>=0 && Life.FarmStock[supply]<=0)
            { Message="Sold out   ·   Bring a crop or wait for the cart"; return; }
            if (slot == 2 && n.Specials >= n.Done) { Message = "Complete a request to restock this special"; return; }
            if (S.Coins < offer.Price) { Message = "Need more coins"; return; }
            if (offer.Item == "heal")
            {
                if (S.Health == 10) { Message = "Already at full health"; return; }
                S.Health = 10;
            }
            else Give(offer.Item, offer.Count);
            S.Coins -= offer.Price;
            if (supply>=0) Life.FarmStock[supply]--;
            if (slot == 2) n.Specials++;
            Dirty = true;
            Message = offer.Label + "    •    " + S.Coins + " coins left";
        }
    }
}
