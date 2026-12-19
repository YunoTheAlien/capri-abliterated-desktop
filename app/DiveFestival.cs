using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        // Visitor indices are local to S.Visitors, just like the friendship map.
        // Keep the actual room and tile in Outside so walking survives a save.
        internal const int StartBreak=100, EndBreak=345, LastReturn=435;
        internal bool OnBreak(int i)
        {
            int j=i-S.Town.Length;
            return Life.BreakAt!=0 && Life.BreakDay==Life.Day && (uint)j<Visitors.Length &&
                (j==Life.BreakHost || j==Life.BreakFriend);
        }

        internal bool OnFishingBreak(int i) { return OnBreak(i) && Life.BreakAt==Docks[1]; }

        private bool FreeMorning(int j)
        {
            int i=j+S.Town.Length;
            var n=S.Visitors[j];
            if (i==GuestIndex || MeetingSlot(j)>=0 || n.Outside==0 || Z(n.Outside)!=3 ||
                (Life.MeetDay==Life.Day && Life.MeetWho==i)) return false;
            // A busy morning or an unresolved errand can take someone off the rota.
            if (n.ChatDay==Life.Day && n.ProjectChat==2 && n.Reply==0) return false;
            return n.Stress>=3 || Scatter(Life.Day,j,181)%4!=0;
        }

        private bool BreakTable(int at)
        {
            int room=Z(at);
            if (room==8 ? !Open(1) : room<12 || room>16) return false;
            if (!S.Travel.ContainsKey(Cell(room,20,18)) || At(at)!=at || Kind(at)!=TeaTable ||
                (Turn(at)&1)!=0 || (Seated!=0 && At(Seated)==at)) return false;
            for(int side=0;side<2;side++)
                if (!Free(at+side-100) || !Passage(at+side-100,at+side)) return false;
            return true;
        }

        private int ChooseTable(int host)
        {
            int best=0,rank=-1;
            foreach (var piece in S.Pieces)
            {
                if (piece.Value!=TeaTable || !BreakTable(piece.Key)) continue;
                int z=Z(piece.Key);
                if (z!=8 && z!=12+host%5) continue;
                int score=Scatter(Life.Day,host,piece.Key)%100+(z==8 ? 0 : 35);
                if (score>rank || (score==rank && piece.Key<best)) { best=piece.Key; rank=score; }
            }
            return best;
        }

        private void PlanBreak(bool loading)
        {
            int time=Life.Clock%750;
            if (Life.BreakAt!=0)
            {
                if (Life.BreakDay!=Life.Day || time>=LastReturn || (uint)Life.BreakHost>=Visitors.Length ||
                    (uint)Life.BreakFriend>=Visitors.Length || Life.BreakHost==Life.BreakFriend ||
                    (Life.BreakAt!=Docks[1] && !BreakTable(Life.BreakAt)))
                {
                    Life.BreakAt=0;
                    Dirty=true;
                }
                else if (!loading) ShareBreak();
            }
            if (loading || Life.BreakDay==Life.Day || time<StartBreak || time>=200) return;
            Life.BreakDay=Life.Day;
            Life.TogetherSince=0;
            Life.Lunch=false;
            Dirty=true;
            // A full day without company makes a quiet break more attractive.
            for (int j=0;j<Visitors.Length;j++)
            {
                var person=S.Visitors[j];
                if (Life.Day>1 && person.LastMeet<Life.DateSlot-3 && person.ChatDay<Life.Day-1)
                    person.Stress=Math.Min(8,person.Stress+1);
            }
            int best=int.MinValue;
            for(int j=0;j<Visitors.Length;j++)
            {
                if (!FreeMorning(j)) continue;
                int table=ChooseTable(j);
                var a=S.Visitors[j];
                for(int k=0;k<Visitors.Length;k++)
                {
                    if (k==j || !FreeMorning(k)) continue;
                    var b=S.Visitors[k];
                    int common=Interests[j]&Interests[k],bond=0;
                    if (a.Friends!=null) a.Friends.TryGetValue(k,out bond);
                    if (common==0 && bond<2) continue;
                    bool river=(common&16)!=0 && !Raining && a.Stress+b.Stress<5 &&
                        (table==0 || Life.FarmStock[1]<2 || Scatter(Life.Day,j,k)%3==0);
                    if (!river && table==0) continue;
                    int score=Scatter(Life.Day,j,k+211)%18+Math.Min(8,bond*2)+a.Stress+b.Stress+
                        (river && Life.FarmStock[1]<2 ? 12 : 0);
                    if (a.LastMeet>0 && Life.DateSlot-a.LastMeet<=3) score-=14;
                    if (b.LastMeet>0 && Life.DateSlot-b.LastMeet<=3) score-=14;
                    if (score<=best) continue;
                    best=score;
                    Life.BreakHost=j;
                    Life.BreakFriend=k;
                    Life.BreakAt=river ? Docks[1] : table;
                }
            }
        }

        private int BreakSpot(int side)
        {
            if (Life.BreakAt!=Docks[1]) return Life.BreakAt+side;
            return Docks[1]+(CastDirection(Docks[1])>0 ? 1 : 0)+100*side;
        }

        private void ShareBreak()
        {
            if (Life.SharedDay==Life.Day || Life.Clock%750>=EndBreak) return;
            var a=S.Visitors[Life.BreakHost];
            var b=S.Visitors[Life.BreakFriend];
            if (a.Outside!=BreakSpot(0) || b.Outside!=BreakSpot(1) || a.Motion>0 || b.Motion>0)
            { Life.TogetherSince=0; return; }
            if (Life.TogetherSince==0) Life.TogetherSince=Life.Clock;
            if (Life.Clock-Life.TogetherSince<12) return;
            Life.SharedDay=Life.Day;
            RememberFriends(Life.BreakHost,Life.BreakFriend);
            if (Life.BreakAt==Docks[1])
            {
                if (Open(1) && Life.FarmStock[1]<6) Life.FarmStock[1]++;
            }
            else if (Z(Life.BreakAt)==8 && Life.FarmStock[1]>0)
            {
                Life.FarmStock[1]--;
                Life.Lunch=true;
            }
        }

        private int TableVisitor(int p)
        {
            if (p==0 || S.Visitors==null || Life==null || Life.BreakAt==0 || Z(p)!=Z(Life.BreakAt) || Z(p)==3) return -1;
            for(int side=0;side<2;side++)
            {
                int j=side==0 ? Life.BreakHost : Life.BreakFriend;
                int i=j+S.Town.Length;
                if (!OnBreak(i)) continue;
                int at=S.Visitors[j].Outside;
                if (at==p || (at==Life.BreakAt+side && p==at+100)) return i;
            }
            return -1;
        }

        private bool ChangeRoom(DiveNeighbour n,int to)
        {
            if (!Free(to) || to==S.Player || to==S.Her || SpeakerAt(to)>=0) return false;
            n.Outside=to;
            n.Route=null;
            n.Motion=n.Bench=n.Stop=n.Retry=0;
            Dirty=true;
            return true;
        }

        private bool VisitBreak(int j,DiveNeighbour n,bool loading)
        {
            int side=j==Life.BreakHost ? 0 : 1,seat=BreakSpot(side),room=Z(seat);
            bool leaving=Life.Clock%750>=EndBreak;
            if (loading || n.Motion>0) return true;
            if (n.Outside==S.Player || n.Outside==S.Her)
            {
                foreach (int d in Steps)
                    if (Passage(n.Outside,n.Outside+d) && !S.Travel.ContainsKey(n.Outside+d) &&
                        ChangeRoom(n,n.Outside+d)) break;
                return true;
            }
            if (room==3)
            {
                if (!leaving)
                {
                    WalkTo(n,seat);
                    if (n.Outside==seat) n.Facing=CastDirection(Docks[1])>0 ? 1 : 3;
                }
            }
            else
            {
                int landing=Cell(room,20,17),door=S.Travel[landing+100],aisle=seat-100;
                if (Z(n.Outside)==3 && !leaving)
                {
                    if (n.Outside==door) ChangeRoom(n,landing);
                    else WalkTo(n,door);
                }
                else if (Z(n.Outside)==room)
                {
                    if (n.Outside==seat)
                    {
                        n.Facing=side==0 ? 1 : 3;
                        if (leaving) ChangeRoom(n,aisle);
                    }
                    else if (leaving)
                    {
                        if (n.Outside==landing) ChangeRoom(n,door);
                        else WalkTo(n,landing);
                    }
                    else if (n.Outside==aisle)
                    {
                        n.Outside=seat;
                        n.Facing=side==0 ? 1 : 3;
                        n.Route=null;
                        n.Stop=0;
                        Dirty=true;
                    }
                    else WalkTo(n,aisle);
                }
            }
            if (!leaving) return true;
            if (Z(n.Outside)==3 && n.Outside!=Visitors[j].Corner) WalkTo(n,Visitors[j].Corner);
            var a=S.Visitors[Life.BreakHost];
            var b=S.Visitors[Life.BreakFriend];
            if (a.Outside==Visitors[Life.BreakHost].Corner && b.Outside==Visitors[Life.BreakFriend].Corner)
            { Life.BreakAt=0; Dirty=true; }
            return true;
        }

        internal string BreakPlace { get { return Life.BreakAt==Docks[1] ? "South pier" : Areas[Z(Life.BreakAt)]; } }
        internal bool SharingTable(int i)
        {
            return OnBreak(i) && Level!=3 && Level==Z(Life.BreakAt) && Life.SharedDay==Life.Day &&
                Life.Clock%750<EndBreak && TableVisitor(Speaker(i).Outside)==i;
        }
        private string BreakPartner(int i)
        {
            return NamesInTown[S.Town.Length+(i-S.Town.Length==Life.BreakHost ? Life.BreakFriend : Life.BreakHost)];
        }

        private string BreakStatus(int i)
        {
            if (Life.Clock%750>=EndBreak) return "Heading home";
            return BreakPlace+" with "+BreakPartner(i);
        }

        private string BreakGreeting(int i)
        {
            string other=BreakPartner(i);
            if (Life.Clock%750>=EndBreak) return Life.SharedDay==Life.Day ? "I needed that time with "+other+"." : "We missed each other. I’ll try again another day.";
            if (Life.SharedDay!=Life.Day) return "I promised "+other+" a quiet morning. We're meeting at the "+BreakPlace+".";
            if (OnFishingBreak(i)) return other+" spotted the shadow under the jetty. I nearly dropped my rod!";
            if (Life.Lunch) return other+" always saves me the crisp edge of the pie.";
            return other+" hid a plum stone under one of the cups. Watch the left hand.";
        }
    }

    internal sealed partial class DiveSession
    {
        private void DrawBreak(Graphics g,int cell)
        {
            int table=World.Life.BreakAt;
            if (table==0 || floor==3 || floor!=DiveWorld.Z(table)) return;
            bool seated=false;
            for (int side=0;side<2;side++)
            {
                int i=World.S.Town.Length+(side==0 ? World.Life.BreakHost : World.Life.BreakFriend);
                if (!World.OnBreak(i)) continue;
                var n=World.Speaker(i);
                if (DiveWorld.Z(n.Outside)!=floor) continue;
                if (n.Outside==table+side)
                {
                    int x=0,y=0,face=side==0 ? 1 : 3;
                    TeaPosition(table,face,cell,ref x,ref y);
                    DrawPerson(g,i,face,3,x,y,cell*3/2);
                    seated=true;
                }
                else
                {
                    Point offset=ResidentShift(n,cell);
                    int x=DiveWorld.X(n.Outside)*cell+cell/2+offset.X;
                    int y=(DiveWorld.Y(n.Outside)+1)*cell+offset.Y;
                    Oval(g,Color.FromArgb(100,Neon.Ground),x-cell/3,y-cell/6,cell*2/3,cell/5);
                    DrawPerson(g,i,IdleDirection(n,i),StepPose(n),x,y,cell*3/2);
                }
            }
            // The tabletop hides knees and shoes on its far edge.
            if (seated && TeaSheet()!=null)
            {
                var state=g.Save();
                g.TranslateTransform((DiveWorld.X(table)+1)*cell,(DiveWorld.Y(table)+1)*cell);
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                float scale=TeaScale*cell/Unit;
                g.ScaleTransform(scale,scale);
                DrawTeaTop(g,TeaSheet(),World.Turn(table),false);
                g.Restore(state);
            }
        }
    }

    internal sealed partial class DiveWorld
    {
        // Two visitors meet on the public paths. Shopkeepers keep their shifts.
        // Entries are pairs of standing squares, leaving steps and bridge mouths clear.
        private static readonly int[] MeetingSpots={31518,31520,31140,31142,32814,32816,33021,33023,31830,31832};
        internal static readonly string[] OutingNames={
            "Blossom lawn","Mill bend","Spring court","Lantern walk","River lights",
            "House tea","Shop break","Cave echoes","North fishing pier","Lunch at the tea house"
        };
        internal static readonly string[] Activities={
            "Fold paper birds","Fly a kite","Play the cup game","Make a lantern","Count fireworks",
            "Share a pot of tea","Taste a new blend","Listen for echoes","Fish together","Join for lunch"
        };
        internal static readonly DiveChat[] Outings={
            new DiveChat("My paper bird needs a message under its wing. What should we write?",
                "Meet me here next spring.","I'll mark the branch. Even if every flower falls, I'll find it.",
                "You owe me one dance.","One dance? You folded a whole flock. We'd better start now."),
            new DiveChat("The wheel's turning again. Shall we race its shadow with our kite?",
                "Give it all the string.","Look up! For a second I thought we'd caught the moon.",
                "I'll run. You steer.","Wrong way! Oh, that was close. You can steer next time."),
            new DiveChat("Two cups, one plum stone. Which cup did I hide it under?",
                "The one by your elbow.","You caught the little clink. My best trick, ruined by a cup.",
                "It's still in your hand.","You were watching me the whole time? Now I'm blushing."),
            new DiveChat("Our lantern only has room for one cutout. Pick a shape?",
                "A moth with wide wings.","There. Look how the wings open when we turn it.",
                "Two hands almost touching.","Hold your hand there. See? The shadow closes the gap."),
            new DiveChat("Next burst, eyes up or eyes on the water?",
                "Watch the sky with me.","I lost count after the gold one. Did you hear that cheer?",
                "Let's watch the reflection.","Every ripple makes another star. Good call."),
            new DiveChat("The kettle's singing. What goes in our pot?",
                "Mint from the windowsill.","That smell takes me straight back to summer.",
                "A little peach jam.","That's dangerously good. Save me a seat for tomorrow."),
            new DiveChat("I'm testing a new tea for the stalls. What does it need?",
                "A twist of orange.","Bright enough to wake the whole lane. You get the first cup.",
                "A pinch of toasted rice.","It tastes like a warm kitchen. I'm keeping your recipe."),
            new DiveChat("It's quiet enough to hear the cave breathe. Want to try an echo?",
                "Whistle a duet.","Three notes came back. Who sang the third?",
                "Call our names.","Even the rocks know us now. Let's head back together."),
            new DiveChat("See the little rings by the reeds? I saved the last of my bait for us.",
                "Help me watch the float.","I'll tap the boards when it dips. Give the line a little slack.",
                "Let's split the catch.","I'll take my half to the inn. Vas can make a pot of chowder stretch."),
            new DiveChat("Vas just took another pie out of the oven. Can we get you a slice?",
                "Yes, wrap it for the road.","Here you go. I asked for the corner with all the crispy bits.",
                "Keep it for the next traveller.","Good call. I'll tell Vas to keep it warm.")
        };

        internal int Meeting
        {
            get
            {
                if (MarketOpen) return 3;
                if (Fireworks) return 4;
                int t=Life.Clock%750;
                // The cup game needs an indoor table. Leave the spring
                // court available as a place to meet and fold paper birds.
                return (Life.Day-1+(t<250 ? 0 : t<500 ? 1 : 2))%3;
            }
        }

        internal int OutdoorActivity { get { return Meeting==2 ? 0 : Meeting; } }

        // One invitation per window. The day seed breaks ties, while the
        // invitation itself survives a reload or a change of room.
        private static readonly int[] Interests={
            18,6,9,18,11,5,25,6,18,12,9
        }; // paper, wind, trails, lanterns, river

        private void PlanMeeting()
        {
            int slot=Life.Clock/250+1;
            if (Life.DateSlot==slot && Life.Host>=0 && Life.Host<Visitors.Length &&
                Life.Invitee>=0 && Life.Invitee<Visitors.Length && Life.Host!=Life.Invitee) return;
            Life.DateSlot=slot;
            Life.Host=Life.Invitee=-1;
            int best=int.MinValue;
            for(int j=0;j<Visitors.Length;j++)
            {
                if (OnDuty(j+S.Town.Length) || OnBreak(j+S.Town.Length) || j+S.Town.Length==GuestIndex || (Life.MeetDay==Life.Day && Life.MeetWho==j+S.Town.Length)) continue;
                var a=S.Visitors[j];
                for(int k=j+1;k<Visitors.Length;k++)
                {
                    if (OnDuty(k+S.Town.Length) || OnBreak(k+S.Town.Length) || k+S.Town.Length==GuestIndex || (Life.MeetDay==Life.Day && Life.MeetWho==k+S.Town.Length)) continue;
                    var b=S.Visitors[k];
                    int affinity=0;
                    if (a.Friends!=null) a.Friends.TryGetValue(k,out affinity);
                    int common=Interests[j]&Interests[k];
                    int score=Scatter(slot,j+3,k+19)%19+Math.Min(8,affinity*2)+
                        (common==0 ? 0 : (common&(1<<Meeting))!=0 ? 14 : 6)-
                        (a.LastMeet>0 && slot-a.LastMeet<=1 ? 24 : 0)-
                        (b.LastMeet>0 && slot-b.LastMeet<=1 ? 24 : 0);
                    score+=Meeting==4 ? -a.Stress-b.Stress : a.Stress+b.Stress;
                    if (score<=best) continue;
                    best=score;
                    Life.Host=j;
                    Life.Invitee=k;
                }
            }
            Dirty=true;
        }

        private void RememberMeeting()
        {
            if (Life.SharedSlot==Life.DateSlot || Life.Clock%750>=MarketEnd || !MeetingOpen ||
                Life.Host<0 || Life.Invitee<0) return;
            var a=S.Visitors[Life.Host];
            var b=S.Visitors[Life.Invitee];
            if (a.Outside!=MeetingPoint(0) || b.Outside!=MeetingPoint(1)) return;
            Life.SharedSlot=Life.DateSlot;
            RememberFriends(Life.Host,Life.Invitee);
        }

        private void RememberFriends(int first,int second)
        {
            foreach(int j in new[]{first,second})
            {
                var n=S.Visitors[j];
                int other=j==first ? second : first, bond;
                if (n.Friends==null) n.Friends=new System.Collections.Generic.Dictionary<int,int>();
                n.Friends.TryGetValue(other,out bond);
                n.Friends[other]=Math.Min(10,bond+1);
                n.LastMeet=Life.DateSlot;
                n.Stress=Math.Max(0,n.Stress-2);
            }
            Dirty=true;
        }

        private int MeetingSlot(int j)
        {
            int t=Life.Clock%750;
            if (t>=MarketEnd || MeetingReserved(j+S.Town.Length)) return -1;
            return j==Life.Host ? 0 : j==Life.Invitee ? 1 : -1;
        }

        internal int MeetingPoint(int slot) { return MeetingSpots[2*Meeting+slot]; }

        internal bool AtMeeting(int i)
        {
            if (i<S.Town.Length || Level!=3) return false;
            int slot=MeetingSlot(i-S.Town.Length);
            return slot>=0 && Speaker(i).Outside==MeetingPoint(slot) && MeetingOpen;
        }

        // Reuse the route until the next edge or destination changes. A missed
        // appointment must never strand a walker or move an owner's furniture.
        private bool VisitMeeting(int j,DiveNeighbour n,bool loading)
        {
            int slot=MeetingSlot(j),home=Visitors[j].Corner,at=n.Outside;
            if (at==0 || Z(at)!=3 || !Free(at)) { n.Route=null; n.Stop=0; return false; }
            int target=slot<0 ? 0 : MeetingPoint(slot);
            if (target!=0 && !MeetingOpen) target=0;
            if (target==0)
            {
                if ((n.Stop==0 && !loading) || Distance(at,home)<=2)
                { n.Route=null; n.Stop=0; return false; }
                target=home;
                if (!VisitorSpace(target)) { n.Stop=0; n.Route=null; return false; }
            }
            n.Bench=0;
            if (n.Stop!=target) { n.Stop=target; n.Route=null; n.Retry=0; }
            if (loading || n.Motion>0) return true;
            int face=Array.IndexOf(Steps,S.Player-at);
            if (at==target)
            {
                n.Facing=face>=0 ? face : slot==0 ? 1 : 3;
                return true;
            }
            if (n.Retry>Life.Clock) return true;
            if (n.Route==null || n.Route.Count==0 || !Free(n.Route.Peek()) || !Passage(at,n.Route.Peek()))
            {
                n.Route=null;
                if (!FindResidentRoute(n,at,home,null,target,true))
                {
                    n.Retry=Life.Clock+15;
                    return true;
                }
                n.Stop=target;
            }
            int next=n.Route.Peek();
            if (next==S.Player || next==S.Her || SpeakerAt(next)>=0)
            { n.Route=null; n.Retry=Life.Clock+3; return true; }
            n.From=at;
            n.Outside=n.Route.Dequeue();
            n.Facing=Array.IndexOf(Steps,next-at);
            n.Motion=10;
            n.Stride^=2;
            Dirty=true;
            return true;
        }

        internal bool MeetingOpen
        {
            get
            {
                if (Life.Clock%750>=MarketEnd) return false;
                for (int slot=0;slot<2;slot++)
                {
                    int at=MeetingPoint(slot);
                    if (!VisitorSpace(at) || !MeetingAccess(at)) return false;
                }
                return true;
            }
        }

        private bool MeetingAccess(int at)
        {
            foreach (int d in Steps)
                if (Free(at+d) && Passage(at,at+d) && !S.Travel.ContainsValue(at+d)) return true;
            return false;
        }

        internal int OutingFor(int i)
        {
            if (SharingTable(i))
                return Life.Lunch && Life.FarmStock[1]>0 ? 9 : 2;
            if (Level==3)
            {
                if (BookedNow(i) && Life.MeetKind==1 && Dock(X(Speaker(i).Outside),Y(Speaker(i).Outside))==0) return 8;
                if (AtMeeting(i) || (i<S.Town.Length && AtStall(i))) return OutdoorActivity;
                return -1;
            }
            if (GuestIndex!=i || !ClearForVisit()) return -1;
            if (Cave) return 7;
            if (!Covered(Guest.Outside) || !Covered(S.Player) || !TeaPlace(Guest.Outside)) return -1;
            if (BookedNow(i) && Life.MeetKind==0) return 5;
            return (Life.Day+i)%3==0 ? 2 : Level==8 ? 6 : 5;
        }

        internal bool JoinOuting(int i,int activity,int choice)
        {
            if (i<0 || i>=NamesInTown.Length || activity<0 || activity>=Outings.Length ||
                choice<0 || choice>1 || !Chatted(i) || !CanChat(i) || OutingFor(i)!=activity) return false;
            DiveNeighbour n=Speaker(i);
            if (n.OutingDay==Life.Day) return false;
            n.OutingDay=Life.Day;
            n.Outing=activity;
            n.OutingReply=choice;
            n.Memories|=1<<activity;
            if (activity==9 && choice==0)
            {
                Life.FarmStock[1]--;
                S.Meals++;
            }
            Dirty=true;
            return true;
        }

        internal int Pavilion;
        internal const int MarketStart=560, MarketEnd=695;
        internal static int MarketDeparture(int i) { return MarketStart-20+12*i; }
        internal bool MarketTonight { get { return Pavilion!=0 && Life.Day%2==1; } }
        internal bool MarketOpen { get { return MarketTonight && Life.Clock%750>=MarketStart && Life.Clock%750<MarketEnd; } }
        internal bool Fireworks { get { return Life.Day%2==0 && Life.Clock%750>=MarketStart && Life.Clock%750<MarketEnd; } }
        internal bool SummerFestival { get { return MarketOpen && Season==1; } }
        internal int FestivalDay { get { return Life.Day%2==0 ? Life.Day+1 : Life.Clock%750<MarketEnd ? Life.Day : Life.Day+2; } }
        internal int Season { get { return (FestivalDay/2)%4; } }
        internal static readonly string[] Festivals={"Spring blossoms","Summer fireflies","Autumn harvest","Winter lanterns"};
        internal string FestivalName { get { return Festivals[Season]; } }
        internal string MarketTime
        {
            get
            {
                if (MarketOpen) return "Closes in "+SecondsUntil(MarketEnd-Life.Clock%750);
                if (FestivalDay==Life.Day) return "Opens in "+SecondsUntil(MarketStart-Life.Clock%750);
                return "Day "+FestivalDay+" at dusk";
            }
        }

        // Leave the two middle squares open for approaching the front of the pavilion.
        internal int FestivalSpot(int i)
        {
            var size=Foot("arbour",Turn(Pavilion));
            int row=Pavilion+100*(size.Height-1);
            switch (i)
            {
                case 0: return row-2;
                case 1: return row+100;
                case 2: return row+100+size.Width;
                case 3: return row+size.Width+1;
                default: return Pavilion-2;
            }
        }

        private static readonly DiveOffer[] SeasonalStock={
            new DiveOffer("seeds","Spring seeds",8,2),new DiveOffer("tomato","Sun tomatoes",3,3),
            new DiveOffer("potato","Harvest potatoes",4,4),new DiveOffer("garlic","Winter garlic",3,3)
        };
        private static readonly DiveOffer[] Stalls={
            null,new DiveOffer("meal","Tea house supper",3,2),new DiveOffer("iron_ingot","Iron bars",2,5),
            new DiveOffer("planks","Cedar boards",6,3),new DiveOffer("fresh herbs","Fresh herbs",3,3)
        };
        internal static readonly string[] FestivalCrop={"carrot","lettuce","tomato","potato"};
        internal static readonly string[] FestivalBaskets={"2 carrots","2 lettuces","2 tomatoes","2 potatoes"};
        internal DiveOffer MarketOffer(int i) { return i==0 ? SeasonalStock[Season] : Stalls[i]; }
        internal bool TradedTonight(int slot) { return Life.MarketDay==Life.Day && (Life.MarketTrades & (1<<slot))!=0; }

        internal bool AtStall(int i)
        {
            var n=S.Town[i];
            if (!MarketOpen || !Open(i) || n.Outside==0 || Life.Clock%750<MarketDeparture(i)) return false;
            // On reload the walking route is rebuilt on the next tick.
            return n.Outside==FestivalSpot(i) || (n.Shift==3 && n.Arrived && n.Stop==Pavilion);
        }

        internal string StallStatus(int i)
        {
            if (i<5 && !Open(i)) return "Shop closed";
            if (!MarketOpen) return "At dusk";
            if (TradedTonight(i)) return i==5 ? "Delivered" : "Sold out";
            if (i==5) return "+9 coins";
            if (AtStall(i)) return MarketOffer(i).Price+" coins";
            return "Closed";
        }

        internal bool FestivalTrade(int slot)
        {
            if (slot<0 || slot>5 || !MarketOpen || Level!=3 || !Adjacent(Pavilion)) return false;
            if (TradedTonight(slot) || (slot<5 && !AtStall(slot))) { Message=StallStatus(slot); return false; }
            if (slot==5)
            {
                string crop=FestivalCrop[Season];
                if (Held(crop)<2) { Message="Bring "+FestivalBaskets[Season]+" for the festival"; return false; }
                Give(crop,-2);
                S.Coins+=9;
                Message="Festival delivery    +9 coins";
            }
            else
            {
                DiveOffer offer=MarketOffer(slot);
                if (S.Coins<offer.Price) { Message="Need more coins"; return false; }
                Give(offer.Item,offer.Count);
                S.Coins-=offer.Price;
                Message=offer.Label+"    +"+offer.Count;
            }
            if (Life.MarketDay!=Life.Day) { Life.MarketDay=Life.Day; Life.MarketTrades=0; }
            Life.MarketTrades|=1<<slot;
            return true;
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private bool festival;

            private void FestivalKey(Keys key)
            {
                if (key==Keys.M) { OpenMap(); return; }
                if (key==Keys.F) { Cancel(); return; }
                if (key<Keys.D1 || key>Keys.D6 || !world.MarketOpen) return;
                if (world.FestivalTrade(key-Keys.D1)) SaveTown();
                ShowMessage();
            }

            private void FestivalClick(int x,int y)
            {
                if (x>=182 && x<298 && y>=-166 && y< -128) { Cancel(); return; }
                if (x< -296 || x>=296 || y< -88 || y>=134) return;
                if ((y+88)%37<34) FestivalKey(Keys.D1+(y+88)/37);
            }

            private void FestivalPanel(Graphics g)
            {
                TextAt(g,world.Fireworks ? "Fireworks night" : world.MarketOpen ? "Night market" : "Blossom Pavilion",Neon.White,-296,-168,292,40,24,false);
                TextAt(g,s.Coins+" coins",Neon.Amber,46,-166,116,38,17);
                PanelAt(g,Neon.Deep,182,-166,116,38);
                TextAt(g,"Esc   Close",Neon.Cyan,182,-166,116,38);
                TextAt(g,world.FestivalName+"    ·    "+world.MarketTime,Neon.Amber,-296,-128,592,34,18,false);
                if (!world.MarketOpen)
                {
                    for (int j=0;j<4;j++)
                    {
                        int season=(world.Season+j)%4, y=-81+50*j;
                        PanelAt(g,j==0 ? Neon.Deep : Neon.Field,-296,y,592,46);
                        TextAt(g,"Day "+(world.FestivalDay+2*j),Neon.Amber,-283,y,85,46,16,false);
                        TextAt(g,DiveWorld.Festivals[season],Neon.White,-192,y,214,46,18,false);
                        string crop=DiveWorld.FestivalCrop[season];
                        session.ItemIcon(g,crop,new Rectangle(50,y+3,40,40));
                        TextAt(g,"Bring "+DiveWorld.FestivalBaskets[season],Neon.Cyan,104,y,180,46,16,false);
                    }
                    TextAt(g,"Deliver the crop at dusk for 9 coins. Close to resume time.",Neon.SheetDim,-296,112,592,32,16);
                    TextAt(g,"Fireworks over Lantern Lane at dusk on even days.",Neon.Cyan,-296,142,592,28,16);
                    return;
                }
                for (int i=0;i<6;i++)
                {
                    int y=-88+37*i;
                    bool sale=i==5, active=!world.TradedTonight(i) && (sale || world.AtStall(i));
                    var offer=sale ? null : world.MarketOffer(i);
                    string item=sale ? DiveWorld.FestivalCrop[world.Season] : offer.Item;
                    PanelAt(g,active ? Neon.Deep : Neon.Field,-296,y,592,34);
                    TextAt(g,(i+1).ToString(),active ? Neon.Cyan : Neon.SheetDim,-296,y,36,34,16);
                    if (!sale) session.Resident(g,i,-240,y+35,40);
                    TextAt(g,sale ? "Festival delivery" : DiveWorld.NamesInTown[i],Neon.White,sale ? -250 : -211,y,149,34,16,false);
                    session.ItemIcon(g,item,new Rectangle(-79,y+1,32,32));
                    string label=sale ? "Give "+DiveWorld.FestivalBaskets[world.Season]+"    ("+world.Held(item)+" in bag)" : offer.Count+" × "+offer.Label;
                    TextAt(g,label,active ? Neon.White : Neon.SheetDim,-38,y,214,34,16,false);
                    TextAt(g,world.StallStatus(i),active ? Neon.Amber : Neon.SheetDim,174,y,118,34,16);
                }
                TextAt(g,tick<messageUntil ? world.Message : "1–5   Buy once per stall      6   Deliver crop      Esc   Resume time",Neon.Cyan,-296,137,592,34,15);
            }
        }
    }

    internal sealed partial class DiveSession
    {
        private static readonly Color[] Paper={Color.FromArgb(254,112,146),Color.FromArgb(62,217,206),
            Color.FromArgb(255,119,44),Color.FromArgb(142,178,255)};

        private void Daylight(Graphics g,Rectangle visible,int cell)
        {
            if (visible.IsEmpty) return;
            int t=World.Life.Clock%750;
            int fade=Math.Max(0,Math.Min(120,Math.Max(120-2*t,t-482)));
            int amber=Math.Max(0,52-Math.Min(Math.Abs(t-42),Math.Abs(t-520)));
            if (fade>0) Box(g,Color.FromArgb(fade,20,23,64),visible.X*cell,visible.Y*cell,visible.Width*cell,visible.Height*cell);
            if (amber>0) Box(g,Color.FromArgb(amber,250,141,63),visible.X*cell,visible.Y*cell,visible.Width*cell,visible.Height*cell);
        }

        // Draw above the roofs and behind actors, anchored to the town square.
        private void FireworkDisplay(Graphics g,Rectangle visible,int cell,int tick)
        {
            if (visible.IsEmpty) return;
            int origin=World.Pavilion==0 ? DiveWorld.Board : World.Pavilion;
            FireworkBursts(g,visible,cell,tick,DiveWorld.X(origin)+2,DiveWorld.Y(origin)+1,5,cell*2);
            // The waterfront audience looks across the water. Keep the sky clear
            // above the bridge and offset the launches from the pavilion show.
            FireworkBursts(g,visible,cell,tick+19,36,17,3,cell/2);
        }

        private void FireworkBursts(Graphics g,Rectangle visible,int cell,int tick,int tx,int ty,int count,int spacing)
        {
            if (!visible.IntersectsWith(new Rectangle(tx-count-2,ty-5,count*2+4,10))) return;
            int x=tx*cell,y=ty*cell;
            using (var ember=new SolidBrush(Color.Transparent))
            {
                for (int j=0;j<count;j++)
                {
                    int age=(int)(((uint)tick+37u*(uint)j)%108);
                    if (age>80) continue;
                    int cx=x+(j-count/2)*spacing,cy=y-(j*5%3)*cell;
                    Color tone=j%2==0 ? Color.FromArgb(255,172,78) : Paper[j%4];
                    int dot=Math.Max(1,cell/32);
                    if (age<16)
                    {
                        int py=cy+cell*(16-age)/6;
                        if (paperGlow!=null) g.DrawImage(paperGlow,cx-7*dot,py-7*dot,14*dot,14*dot);
                        for (int k=0;k<8;k++)
                        {
                            ember.Color=Color.FromArgb(253-33*k,k==0 ? Color.Cornsilk : tone);
                            g.FillRectangle(ember,cx-dot+(k*7+age)%3-1,py+k*dot*2,dot,dot*2);
                        }
                        continue;
                    }

                    // Uneven trails cool and fall behind each brighter tip.
                    double t=(age-16)/64.0;
                    int halo=(int)(cell*(1-t)*1.3);
                    if (paperGlow!=null && halo>0) g.DrawImage(paperGlow,cx-halo,cy-halo,2*halo,2*halo);
                    for (int ray=0;ray<38;ray++)
                    {
                        double a=ray*2.39996+j;
                        double reach=cell*(.57+(ray*17%29)*.037);
                        double dx=reach*Math.Cos(a),dy=reach*Math.Sin(a);
                        for (int k=3;k>=0;k--)
                        {
                            double u=t-.027*k;
                            if (u<0) continue;
                            double r=u*(2-u);
                            int px=cx+(int)(dx*r),py=cy+(int)(dy*r+cell*u*u*.85);
                            int alpha=(int)((248-49*k)*(1-t*t));
                            if (k==0)
                            {
                                ember.Color=Color.FromArgb(alpha/7,tone);
                                g.FillEllipse(ember,px-2*dot,py-2*dot,5*dot,5*dot);
                                ember.Color=Color.FromArgb(alpha/3,tone);
                                g.FillEllipse(ember,px-dot,py-dot,3*dot,3*dot);
                            }
                            ember.Color=Color.FromArgb(alpha,k==0 && ray%3!=0 ? Color.Cornsilk : tone);
                            g.FillRectangle(ember,px,py,dot,dot);
                        }
                    }
                }
            }
        }

        // Bounds in the 384 x 256 cached gathering sheet. Leave a transparent gutter.
        private static readonly Rectangle Crane=Rectangle.FromLTRB(14,18,123,121);
        private static readonly Rectangle Kite=Rectangle.FromLTRB(142,2,240,138);
        private static readonly Rectangle Lantern=Rectangle.FromLTRB(282,2,352,136);
        private static readonly Rectangle Tray=Rectangle.FromLTRB(2,154,128,245);
        private static readonly Rectangle RedCup=Rectangle.FromLTRB(146,154,239,234);
        private static readonly Rectangle JadeCup=Rectangle.FromLTRB(274,153,368,234);

        private static void FestivalPiece(Graphics g,Bitmap sheet,Rectangle src,int x,int y,int width)
        {
            int height=Math.Max(1,width*src.Height/src.Width);
            g.DrawImage(sheet,new Rectangle(x-width/2,y-height/2,width,height),src,GraphicsUnit.Pixel);
        }

        // Activity props belong to the pair. They disappear if a spot is obstructed.
        internal void MeetingProps(Graphics g,Rectangle visible,int cell,int tick)
        {
            int eventId=World.Meeting;
            if (eventId==4 || World.Life.Clock%750>=DiveWorld.MarketEnd) return;
            int p=World.MeetingPoint(0),cx=DiveWorld.X(p)+1,cy=DiveWorld.Y(p);
            if (!visible.IntersectsWith(new Rectangle(cx-2,cy-4,5,6))) return;
            int a=World.SpeakerAt(p),b=World.SpeakerAt(p+2);
            if (a<0 || b<0 || !World.AtMeeting(a) || !World.AtMeeting(b)) return;
            int x=cx*cell+cell/2,y=cy*cell;
            Bitmap sheet=Picture("gatherings");
            if (sheet==null) return;
            var state=g.Save();
            g.TranslateTransform(x,y);
            float wave=(float)Math.Sin(tick*.045);
            if (eventId==1)
            {
                float wind=(float)Math.Cos(tick*.025);
                int kx=(int)(cell*(-.3f+wind*.4f)),ky=(int)(cell*(-1.56f+.2f*wave));
                using (var thread=new Pen(Color.FromArgb(176,216,195,147),Math.Max(1f,cell/72f)))
                    g.DrawBezier(thread,-cell*.84f,cell*.18f,0,cell*.1f,kx,ky+cell,kx,ky);
                g.TranslateTransform(kx,ky);
                g.RotateTransform(wave*13);
                FestivalPiece(g,sheet,Kite,0,cell/10,cell*2/3);
            }
            else if (eventId==0 || eventId==2)
            {
                g.TranslateTransform(wave*.24f*cell,(-.49f+.1f*wave)*cell);
                g.RotateTransform(wave*8);
                FestivalPiece(g,sheet,Crane,0,0,cell*5/9);
            }
            else
            {
                g.TranslateTransform(-cell*.80f,cell*(.46f+.04f*wave));
                if (paperGlow!=null) g.DrawImage(paperGlow,-cell,-cell,2*cell,2*cell);
                g.RotateTransform(wave*6);
                FestivalPiece(g,sheet,Lantern,0,0,cell*3/8);
            }
            g.Restore(state);
        }

        // Live decorations on the existing eaves. No extra pieces or occupied squares.
        private void FestivalLights(Graphics g,Rectangle visible,int cell,int tick)
        {
            int p=World.Pavilion, col=DiveWorld.X(p),row=DiveWorld.Y(p);
            var size=World.Foot("arbour",World.Turn(p));
            if (!visible.IntersectsWith(new Rectangle(col-3,row-3,size.Width+6,size.Height+6))) return;
            int middle=col*cell+size.Width*cell/2, eave=(row+size.Height)*cell-cell*7/4;
            int pitch=cell*size.Width/9, radius=Math.Max(4,cell/7), season=World.Season;
            Color accent=Paper[season];
            if (paperGlow!=null)
                g.DrawImage(paperGlow,middle-3*cell,eave-cell,6*cell,4*cell);
            Bitmap stalls=Bazaar();
            int width=cell*size.Width*3/5;
            int bottom=(row+size.Height)*cell;
            if (stalls!=null)
            {
                int height=cell*9/10;
                g.DrawImage(stalls,new Rectangle(middle-width/2,bottom-height,width,height),
                    FestivalTrays[season],GraphicsUnit.Pixel);
            }
            else
            {
                Bitmap produce=Picture("neoni-grocery-produce-display");
                if (produce!=null) g.DrawImage(produce,middle-width/2,bottom-width*9/20,width,width*9/20);
            }
            Bitmap lanterns=Picture("gatherings");
            if (lanterns!=null)
            {
                // Winter's annual release plus the lanterns the player made
                // with neighbours. Launch from the eaves, never from feet.
                int releases=season==3 ? 7 : 0;
                for(int j=0;j<DiveWorld.NamesInTown.Length;j++)
                {
                    var person=World.Speaker(j);
                    if (person.Project>=4 && person.ProjectDay==World.Life.Day) releases++;
                }
                for(int j=0;j<releases;j++)
                {
                    double lift=((uint)tick+71u*(uint)j)%248/248.0;
                    int x=middle+((j*53)%81-40)*cell/19+(int)(Math.Sin(lift*6+j)*cell*.34);
                    int y=eave-(int)(lift*cell*5);
                    int r=(int)(cell*(.22-.13*lift));
                    if (paperGlow!=null) g.DrawImage(paperGlow,x-3*r,y-3*r,6*r,6*r);
                    FestivalPiece(g,lanterns,Lantern,x,y,2*r);
                }
            }
            if (lanterns!=null)
            using (var cord=new Pen(Color.FromArgb(63,36,37),Math.Max(1,cell/28f)))
            {
                int last=eave;
                for (int i=-4;i<=4;i++)
                {
                    int x=middle+i*pitch,y=eave+(16-i*i)*cell/80;
                    if (i> -4) g.DrawLine(cord,x-pitch,last,x,y);
                    last=y;
                    if (i==4 || i== -4) continue;
                    int r=radius;
                    y+=r/2;
                    if (paperGlow!=null) g.DrawImage(paperGlow,x-4*r,y-3*r,r*8,r*8);
                    FestivalPiece(g,lanterns,Lantern,x,y+r,2*r);
                }
            }
            int dot=Math.Max(2,cell/15);
            for (int k=0;k<28;k++)
            {
                int t=(int)(((uint)tick+53u*(uint)k)%180);
                int x=middle+cell*((k*107)%277-138)/34+(int)(cell*.23*Math.Sin(t*.04+k));
                int y=eave+cell*(t-95)/33;
                Color tint=season==3 ? Color.AliceBlue : season==1 ? Color.LightGoldenrodYellow : accent;
                if (season==1)
                {
                    y=eave+(int)(cell*(1+Math.Sin(t*.05+k)));
                    Oval(g,Color.FromArgb(42,255,218,86),x-dot,y-dot,dot*3,dot*3);
                }
                Oval(g,Color.FromArgb(Math.Min(210,Math.Min(t,180-t)*6),tint),x,y,dot,season==0 ? dot/2 : dot);
            }
        }
    }
}
