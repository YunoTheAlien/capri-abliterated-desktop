using System;

namespace CapriDesktop
{
    internal sealed class DiveChat
    {
        internal readonly string Question;
        internal readonly string[] Answers, Reactions, FollowUp;

        internal DiveChat(string question, string a, string replyA, string b, string replyB,
            string nextA=null, string nextB=null)
        {
            Question=question;
            Answers=new[]{a,b};
            Reactions=new[]{replyA,replyB};
            if (nextA!=null) FollowUp=new[]{nextA,nextB};
        }
    }

    internal sealed partial class DiveWorld
    {
        private sealed class Visitor
        {
            internal readonly int Corner;
            internal readonly string Role, Hello;
            internal readonly DiveChat[] Topics;
            internal Visitor(int corner,string role,string hello,params DiveChat[] topics)
            {
                Corner=corner; Role=role; Hello=hello; Topics=topics;
            }
        }

        private static readonly Visitor[] Visitors={
            new Visitor(32133,"Tide watcher","Got a minute before the tide turns?",
                new DiveChat("I found a bottle with a map inside. Where do we start?",
                    "At the ink stain.", "It's shaped like the island!",
                    "At the big red kiss.", "Bold. I was hoping you'd pick that.",
                    "That island was a sleeping seal.", "The kiss led straight to the bakery."),
                new DiveChat("A shell or a shark tooth for my necklace?",
                    "The shell.", "Listen closely. You can hear the pier.",
                    "The tooth.", "Now my grin has competition.")),
            new Visitor(31216,"Trail runner","You caught me. I was taking a shortcut.",
                new DiveChat("Race you to the corner. What's at stake?",
                    "Winner gets an ice cream.", "I'll have mango. Feeling confident.",
                    "Loser carries the shopping.", "Suddenly I regret buying a melon.",
                    "Two scoops and a rematch tonight?", "My arms still hurt from that melon."),
                new DiveChat("Which trail should I mark today?",
                    "The orchard loop.", "I'll put a little apple on each sign.",
                    "The climb by the mine.", "Last one up gets the view.")),
            new Visitor(31017,"Street performer","I need a volunteer with a straight face.",
                new DiveChat("What should I pull out of this hat?",
                    "A second hat.", "Then I'll need a second head.",
                    "My missing coin.", "Check behind your ear first.",
                    "The hats have their own fan club.", "I found six more coins under the stage."),
                new DiveChat("Pick a closer for tonight's show.",
                    "A shower of paper stars.", "I'll save you a front row seat.",
                    "A disappearing act.", "Keep an eye on my shoes.")),
            new Visitor(31140,"Ferry hand","I could use a second pair of eyes.",
                new DiveChat("What colour should I paint the ferry?",
                    "Sunrise orange.", "Good. Fog won't hide that.",
                    "Deep blue.", "I'll add a white stripe like a wave.",
                    "You can spot the ferry from the hill.", "The blue paint matches my jacket."),
                new DiveChat("I have room for one more crossing today.",
                    "Take the long way.", "We might see the otters.",
                    "Beat the rain.", "Grab a seat near the bow.")),
            new Visitor(31516,"Kite maker","Mind holding this string?",
                new DiveChat("The wind's picking up. Which kite goes first?",
                    "The little red devil.", "Try to keep up with it.",
                    "The silver fish.", "Watch it swim above the roofs.",
                    "The devil landed on the tea shop.", "The fish had a flock of gulls following it."),
                new DiveChat("What does this kite need?",
                    "A longer tail.", "Good excuse to borrow a ribbon.",
                    "A tiny bell.", "We'll hear it coming down.")),
            new Visitor(31409,"Flower seller","I've got petals in both pockets.",
                new DiveChat("I'm making a bouquet for someone shy. Any ideas?",
                    "Tiny violets.", "They can tuck one behind an ear.",
                    "One giant sunflower.", "So they can hide behind it. Clever.",
                    "They wore a violet all afternoon.", "I saw a sunflower walking home."),
                new DiveChat("Pick a colour for tomorrow's ribbons.",
                    "Soft pink.", "Matching my hair again?",
                    "Bright gold.", "I have just the spool.")),
            new Visitor(31522,"Radio host","You're just in time for a sound check.",
                new DiveChat("What should open the morning broadcast?",
                    "Birdsong from the garden.", "I'll put the mic by the cherry tree.",
                    "Your sleepiest yawn.", "A live performance, then.",
                    "A very loud duck stole the show.", "Three listeners yawned back."),
                new DiveChat("What's our last song tonight?",
                    "A slow one.", "Save me the last dance.",
                    "Something loud.", "The night shift will love you.")),
            new Visitor(32631,"Timber worker","Don't mind the sawdust.",
                new DiveChat("There's one good plank left. What can we make?",
                    "A swing for the old tree.", "I'll round off the corners.",
                    "A bench by the water.", "Enough room for two, then.",
                    "The swing held up even when I tried it.", "Our bench has a pair of regulars already."),
                new DiveChat("Pick a little carving for this post.",
                    "A bear paw.", "I can sign it myself.",
                    "A crescent moon.", "Good choice for a midnight walk.")),
            new Visitor(31629,"Diving guide","See that little flash in the water?",
                new DiveChat("I found something shining under the bridge. Guess what.",
                    "A pearl?", "Close. A button from a very fancy coat.",
                    "Your reflection.", "Flatterer. Keep going.",
                    "The button's back on its coat.", "I caught myself smiling at the river today."),
                new DiveChat("What should we look for on the next dive?",
                    "A cave full of blue light.", "I know one with a skylight.",
                    "A sunken treasure chest.", "You bring the map. I'll bring the fins.")),
            new Visitor(31025,"Clockmaker","Hear that tick? It's a little fast.",
                new DiveChat("I've built a clock that chimes with a voice. Which one?",
                    "A very polite rooster.", "Good morning, if it's convenient.",
                    "A grumpy little frog.", "One croak for every hour.",
                    "That rooster apologises after every chime.", "The frog has a following at noon."),
                new DiveChat("Where should I hang the spare clock?",
                    "Above the workshop door.", "Lee might finally take a lunch break.",
                    "By the tea counter.", "Vas can time the perfect brew.")),
            new Visitor(31921,"Lantern maker","Come see the patterns on this paper.",
                new DiveChat("Which shape shall I cut into the lantern?",
                    "A wolf in the snow.", "I'll give it a big fluffy tail.",
                    "Two little stars.", "One for each of us.",
                    "The wolf shadow stretches across the whole wall.", "The stars spin when the breeze picks up."),
                new DiveChat("How should I light the path tonight?",
                    "Warm gold.", "Like a trail of fireflies.",
                    "Soft white.", "A little moonlight at every step."))
        };

        internal DiveNeighbour Speaker(int i)
        {
            return i<S.Town.Length ? S.Town[i] : S.Visitors[i-S.Town.Length];
        }

        // Keep the walk-up square as the saved position. Seats are transient,
        // like the player's, and disappear as soon as the furniture moves.
        private bool LoungeSeat(int seat)
        {
            string kind=Kind(seat);
            return (kind=="neoni-three-seat-sofa" || kind=="neoni-armchair") && Turn(At(seat))==0 &&
                (Seated==0 || At(seat)!=At(Seated));
        }

        internal int BenchSeat(DiveNeighbour n)
        {
            int p=n.Bench;
            if (p==0 || n.Motion>0 || n.Outside==0 || Distance(n.Outside,p)!=1 ||
                (Kind(p)!="neoni-public-bench" && !(n==Guest && n.Outside==p+100 && LoungeSeat(p))) || (Seated!=0 && At(p)==At(Seated)) || !Passage(n.Outside,p)) return 0;
            return p;
        }

        private int BenchSpeaker(int p)
        {
            if (Kind(p)!="neoni-public-bench" && (Z(p)==3 || !LoungeSeat(p))) return -1;
            if (Z(p)!=3 && Z(p)!=Level) return -1;
            if (Z(p)!=3) return GuestIndex>=0 && BenchSeat(Guest)==p ? GuestIndex : -1;
            for (int i=0;i<NamesInTown.Length;i++)
                if (BenchSeat(Speaker(i))==p) return i;
            return -1;
        }

        internal bool RestOnBench(DiveNeighbour n,int i,bool scheduled)
        {
            n.Bench=0;
            if (n.Outside==0 || n.Motion!=0 || (!scheduled && (Life.Clock+i*13)%100>=40)) return false;
            foreach (int d in Steps)
            {
                int p=n.Outside+d;
                if (Kind(p)!="neoni-public-bench" || !Passage(n.Outside,p) ||
                    (Seated!=0 && At(Seated)==At(p)) || BenchSpeaker(p)>=0) continue;
                if (scheduled && At(p)!=n.Stop) continue;
                n.Bench=p;
                return true;
            }
            return false;
        }

        private bool BesideSpeaker(DiveNeighbour n)
        {
            int seat=BenchSeat(n);
            return Adjacent(n.Outside) || (seat!=0 && Adjacent(seat));
        }

        internal int SpeakerAt(int at)
        {
            if (at==0) return -1;
            if (S.Visitors!=null && At(at)!=0)
            {
                int seated=BenchSpeaker(at);
                if (seated>=0) return seated;
            }
            if (Z(at)!=3) return at==Guest.Outside && Z(at)==Level ? GuestIndex : -1;
            int local=ResidentAt(at);
            if (local>=0) return local;
            if (S.Visitors!=null)
                for(int j=0;j<S.Visitors.Length;j++)
                    if (S.Visitors[j].Outside==at) return S.Town.Length+j;
            return -1;
        }

        private bool VisitorSpace(int p)
        {
            return OnStreet(p) && Free(p) && At(p)==0 && !S.Travel.ContainsValue(p);
        }

        // Older towns have just the shop array. Keep that contract intact for deliveries and festivals.
        private void ReadVisitors()
        {
            if (S.Visitors==null) S.Visitors=new DiveNeighbour[Visitors.Length];
            if (S.Visitors.Length!=Visitors.Length) throw new System.IO.InvalidDataException("Unknown visitors");
            for(int j=0;j<Visitors.Length;j++)
            {
                var n=S.Visitors[j];
                if (n==null) S.Visitors[j]=n=new DiveNeighbour();
                if (n.Chats<0 || n.Chats>n.ChatDay || n.ChatDay>Life.Day || (n.Chats==0)!=(n.ChatDay==0) ||
                    n.Reply<0 || n.Reply>1) throw new System.IO.InvalidDataException("Invalid visitor conversation");
                n.Facing=2;
            }
            VisitLane(true);
            RoomVisit();
        }

        // A visit is a local appearance of a saved speaker. Keep their home route and
        // delivery state intact. Reconstruct the same rota on load and on room entry.
        internal readonly DiveNeighbour Guest=new DiveNeighbour();
        internal int GuestIndex=-1;
        private int guestSlot=-1,guestDoor;

        private bool ClearForVisit()
        {
            if (Level==3) return false;
            if (Cave)
                foreach (int monster in S.Monsters.Keys)
                    if (Z(monster)==Level) return false;
            return true;
        }

        private bool GuestSpace(int p)
        {
            if (Z(p)!=Level || p==S.Player || p==S.Her || p==S.Wake || !Free(p) || At(p)!=0 ||
                S.Travel.ContainsValue(p) || (Level==0 && AnimalAt(p)!=null)) return false;
            // Leave room on both sides of doors and at the shop counter.
            if (Level>=7 && Level<12 && Y(p)<=14) return false;
            foreach (int step in Steps) if (S.Travel.ContainsKey(p+step)) return false;
            return true;
        }

        private int GuestDoor()
        {
            // Prefer the lane entrance at home and the stairs from the previous cave.
            int entry=0;
            foreach (var portal in S.Travel)
            {
                if (Z(portal.Value)!=Level) continue;
                if (entry==0 || portal.Value<entry) entry=portal.Value;
                if (Level==0 && Z(portal.Key)==3 || Cave && Z(portal.Key)==Level-1) return portal.Value;
            }
            return entry;
        }

        // Look for a free place at a home or cafe table. Keep doors,
        // chair fronts, beds and working sides open for the player.
        private bool TeaPlace(int p)
        {
            if (LoungeSeat(p-100) && Passage(p,p-100) &&
                Kind(p+100)=="neoni-coffee-table" && Passage(p,p+100) &&
                ((Free(p-1) && Passage(p,p-1)) || (Free(p+1) && Passage(p,p+1)))) return true;
            bool table=false;
            int ways=0;
            foreach (int d in Steps)
            {
                int q=p+d;
                if (!Passage(p,q)) continue;
                if (Free(q)) { ways++; continue; }
                string kind=Kind(q);
                if (kind=="neoni-coffee-table" || kind=="neoni-dining-set" || kind==TeaTable) table=true;
                else if (BedAccess(kind) || NeedsFront(kind)) return false;
            }
            return table && ways>=2;
        }

        private void PlanTeaVisit()
        {
            Guest.Route=null;
            Guest.Stop=0;
            if (Cave || (Level!=8 && Level>2)) return;
            var queue=new System.Collections.Generic.Queue<int>();
            var parent=new System.Collections.Generic.Dictionary<int,int>();
            queue.Enqueue(Guest.Outside);
            parent.Add(Guest.Outside,0);
            while (queue.Count!=0)
            {
                int at=queue.Dequeue();
                if (TeaPlace(at))
                {
                    var path=new System.Collections.Generic.Stack<int>();
                    for (int q=at;q!=Guest.Outside;q=parent[q]) path.Push(q);
                    Guest.Stop=at;
                    Guest.Route=new System.Collections.Generic.Queue<int>(path);
                    return;
                }
                foreach (int d in Steps)
                {
                    int next=at+d;
                    if (parent.ContainsKey(next) || Distance(next,guestDoor)>15 ||
                        !Passage(at,next) || !GuestSpace(next)) continue;
                    parent.Add(next,at);
                    queue.Enqueue(next);
                }
            }
        }

        private int VisitSpot(int door)
        {
            // Follow only connected floor, even if the player has remodelled the house.
            var queue=new System.Collections.Generic.Queue<int>();
            var seen=new System.Collections.Generic.HashSet<int>();
            queue.Enqueue(door);
            seen.Add(door);
            while (queue.Count>0)
            {
                int at=queue.Dequeue();
                if (GuestSpace(at))
                    foreach (int d in Steps)
                        if (GuestSpace(at+d) && Passage(at,at+d)) return at;
                foreach (int step in Steps)
                {
                    int next=at+step;
                    if (Distance(door,next)<=5 && seen.Add(next) && Free(next) && Passage(at,next))
                        queue.Enqueue(next);
                }
            }
            return 0;
        }

        internal void RoomVisit()
        {
            if (!ClearForVisit())
            {
                GuestIndex=guestSlot=-1;
                Guest.Bench=Guest.Outside=Guest.Motion=0;
                return;
            }
            int slot=Life.Clock/250;
            if (slot!=guestSlot || Z(Guest.Outside)!=Level || GuestIndex<0 || !GuestSpace(Guest.Outside) ||
                (GuestIndex<S.Town.Length ? Speaker(GuestIndex).Outside!=0 || MarketOpen :
                    MeetingSlot(GuestIndex-S.Town.Length)>=0))
            {
                guestSlot=slot;
                GuestIndex=-1;
                Guest.Bench=Guest.Motion=Guest.Outside=0;
                guestDoor=GuestDoor();
                if (guestDoor==0) return;
                int spot=VisitSpot(guestDoor);
                if (spot==0) return;
                for (int j=0;j<NamesInTown.Length;j++)
                {
                    int i=(5+Life.Day-1+Level*5+slot%3*7+j)%NamesInTown.Length;
                    if (i<S.Town.Length && (Level==7+i || !Open(i) || MarketOpen || Speaker(i).Outside!=0)) continue;
                    if (i>=S.Town.Length && MeetingSlot(i-S.Town.Length)>=0) continue;
                    GuestIndex=i;
                    Guest.Outside=spot;
                    Guest.Facing=2;
                    PlanTeaVisit();
                    break;
                }
                return;
            }
            if (Guest.Motion>0) return;
            if (Guest.Stop==Guest.Outside && TeaPlace(Guest.Stop) && LoungeSeat(Guest.Stop-100) &&
                Passage(Guest.Stop,Guest.Stop-100))
            {
                Guest.Bench=Guest.Stop-100;
                return;
            }
            if (RestOnBench(Guest,GuestIndex,false)) return;
            int toward=Array.IndexOf(Steps,S.Player-Guest.Outside);
            if (toward>=0) { Guest.Facing=toward; return; }
            if (Guest.Route!=null)
            {
                if (Guest.Stop==Guest.Outside && TeaPlace(Guest.Stop)) return;
                if (Guest.Route.Count!=0 && TeaPlace(Guest.Stop) && GuestSpace(Guest.Route.Peek()) &&
                    Passage(Guest.Outside,Guest.Route.Peek()))
                {
                    Guest.From=Guest.Outside;
                    Guest.Outside=Guest.Route.Dequeue();
                    Guest.Facing=Array.IndexOf(Steps,Guest.Outside-Guest.From);
                    Guest.Stride^=2;
                    Guest.Motion=10;
                    return;
                }
                Guest.Route=null;
                Guest.Stop=0;
            }
            if (Life.Clock%12!=0) return;
            // Explore the room on foot, pausing at furnishings or beside the player.
            int best=-1,score=Int32.MinValue;
            for (int k=0;k<4;k++)
            {
                int face=(Life.Clock/12+GuestIndex+k)%4, next=Guest.Outside+Steps[face];
                if (!GuestSpace(next) || !Passage(Guest.Outside,next) || Distance(guestDoor,next)>9) continue;
                int rank=-Distance(next,S.Player)-(Guest.From==next ? 4 : 0);
                if (rank>score) { best=face; score=rank; }
            }
            if (best<0) return;
            Guest.From=Guest.Outside;
            Guest.Outside+=Steps[best];
            Guest.Facing=best;
            Guest.Stride^=2;
            Guest.Motion=10;
        }

        // Visitors stay on the public paths near their own corners. They never reserve a shop route.
        internal void VisitLane(bool loading)
        {
            for(int j=0;j<Visitors.Length;j++)
            {
                var n=S.Visitors[j];
                int home=Visitors[j].Corner, at=n.Outside;
                if (VisitMeeting(j,n,loading)) continue;
                if (at==0 || at==S.Player || at==S.Her || Distance(at,home)>3 || !VisitorSpace(at) ||
                    SpeakerAt(at)!=j+S.Town.Length)
                {
                    n.Bench=n.Outside=n.Motion=0;
                    for(int radius=0;radius<=3 && n.Outside==0;radius++)
                        foreach(int step in Steps)
                        {
                            int p=home+radius*step;
                            if (VisitorSpace(p) && SpeakerAt(p)<0 && p!=S.Player && p!=S.Her)
                            { n.Outside=p; break; }
                        }
                    continue;
                }
                if (loading || n.Motion>0) continue;
                if (RestOnBench(n,j+S.Town.Length,false)) continue;
                int toward=Array.IndexOf(Steps,S.Player-at);
                if (toward>=0) { n.Facing=toward; continue; }
                if ((Life.Clock+j*7)%21!=0) continue;
                int first=(Life.Clock/21+j)%4;
                for(int k=0;k<4;k++)
                {
                    int face=(first+k)%4, next=at+Steps[face];
                    if (Distance(next,home)>2 || next==S.Player || next==S.Her || SpeakerAt(next)>=0 ||
                        !VisitorSpace(next) || !Passage(at,next)) continue;
                    n.From=at; n.Outside=next; n.Facing=face;
                    n.Stride^=2; n.Motion=10;
                    break;
                }
            }
        }

        internal bool CanChat(int i)
        {
            if (i>=0 && i==GuestIndex && Level!=3)
                return ClearForVisit() && BesideSpeaker(Guest);
            if (i>=S.Town.Length)
                return i<NamesInTown.Length && Level==3 && Speaker(i).Outside!=0 && BesideSpeaker(Speaker(i));
            if (i<0 || i>=S.Town.Length || !Open(i)) return false;
            int outside=S.Town[i].Outside;
            return outside==0 ? AtShop(i) : Level==3 && BesideSpeaker(S.Town[i]);
        }

        internal int ChatTarget(int square)
        {
            int i=IsCounter(square) ? Level-7 : SpeakerAt(square);
            return CanChat(i) ? i : -1;
        }

        internal bool Chatted(int i) { return Speaker(i).ChatDay==Life.Day; }

        // Keep the five story conversations in order. Afterwards rotate the everyday topics.
        internal DiveChat Conversation(int i)
        {
            int index=Speaker(i).Chats-(Chatted(i) ? 1 : 0);
            if (i>=S.Town.Length)
            {
                var rounds=Visitors[i-S.Town.Length].Topics;
                return rounds[index%rounds.Length];
            }
            var topics=Stories[i];
            return topics[index<5 ? index : 5+(index-5)%(topics.Length-5)];
        }

        internal string VisitorTip(int i)
        {
            switch (Visitors[i-S.Town.Length].Corner)
            {
                case 31216: return "The cave is north. Iron ore glints among the rocks.";
                case 31522: return Open(1) ? "The tea house is taking orders." :
                    "Open J to see what the tea house still needs.";
                default: return "";
            }
        }

        internal string Greeting(int i)
        {
            var n=Speaker(i);
            if (i>=S.Town.Length)
            {
                var visitor=Visitors[i-S.Town.Length];
                if (n.Chats>0)
                {
                    var lastChat=visitor.Topics[(n.Chats-1)%visitor.Topics.Length];
                    if (lastChat.FollowUp!=null) return lastChat.FollowUp[n.Reply];
                }
                return visitor.Hello;
            }
            if (n.Chats>0 && n.Chats<=5)
            {
                var last=Stories[i][n.Chats-1];
                if (last.FollowUp!=null) return last.FollowUp[n.Reply];
            }
            if (AtStall(i)) return FestivalGreetings[i];
            if (Raining) return RainGreetings[i];
            if (n.Outside!=0 && n.Shift==2) return BreakGreetings[i];
            return Greetings[i];
        }

        internal bool Answer(int i,int choice)
        {
            if (choice<0 || choice>1 || !CanChat(i) || Chatted(i)) return false;
            DiveNeighbour n=Speaker(i);
            n.Reply=choice;
            n.ChatDay=Life.Day;
            n.Chats++;
            Dirty=true;
            return true;
        }

        private static readonly string[] Greetings={
            "Quick, settle a bet for me.",
            "Stay a little. The kettle's only just singing.",
            "Here. Hold this end a second.",
            "You've got a leaf in your hair. Oh, that's mine.",
            "I've got a few minutes before my next round."
        };
        private static readonly string[] FestivalGreetings={
            "First one here gets to light the lanterns. I ran.",
            "Try the rice while it's warm. I put ginger in it.",
            "Hear the little bells on the cord? I made those.",
            "Look at the moths dancing round the lanterns!",
            "The whole lane smells of tea and toasted sesame."
        };
        private static readonly string[] RainGreetings={
            "Rain's good for business. Everyone needs a hat.",
            "Listen. The rain on the tiles sounds like rice boiling.",
            "That's the third bucket under the roof today.",
            "Free watering! I could dance.",
            "Mind the wet steps. I've seen three bruised knees today."
        };
        private static readonly string[] BreakGreetings={
            "No haggling in the pavilion. House rule.",
            "There's room for two on this bench.",
            "I could watch those petals fall all day.",
            "Dip your fingers in. The spring's freezing!",
            "I come here for the roses. No one's called me in yet."
        };

        private static readonly DiveChat[][] Stories={
            new[] {
                new DiveChat("Would you buy a tomato shaped like a duck?",
                    "I'd give it a name.", "Then we're keeping it. You tell the other tomatoes.",
                    "Only if it quacks.", "I'll stand behind the stall and do the noise.",
                    "Our duck's called Captain now. Clover made him a hat.", "My duck impression drew a crowd. Mostly actual ducks."),
                new DiveChat("I've got a spare stall tonight. What goes on it?",
                    "A contest for odd vegetables.", "Right. No carving. It's got to grow like that.",
                    "Let the kids run the stall.", "I'll lend them my apron. And hide the till.",
                    "Lee won with a potato shaped like her own nose.", "The kids sold me my own apron. Twice."),
                new DiveChat("I need a sign people can see across the river.",
                    "Paint a great big carrot.", "One carrot, no words. Even I can spell that.",
                    "Hang a pink lantern.", "I know a glassblower who owes me a favour.",
                    "Someone left a basket of rabbits under the carrot.", "You can see that pink light in the millpond."),
                new DiveChat("My gran ran this stall. What would she make of it?",
                    "She'd be proud.", "She'd pretend to check the scales to hide her grin.",
                    "She'd ask what you made today.", "Ha! You'd have got on splendidly.",
                    "I found Gran's old scales. Still perfectly balanced.", "I checked Gran's ledger. She kept score in friends."),
                new DiveChat("There's room on the new sign for a second name.",
                    "Put your gran's name up.", "I think she'd like the view from up there.",
                    "Sign it for the whole lane.", "Our little market belongs to all of us, then.",
                    "Gran's name is up. Her old customers keep stopping by.", "Everyone in the lane signed. Even the cat."),
                new DiveChat("Which fruit goes first on market day?",
                    "The shiny ones.", "Right. Never underestimate a good polish.",
                    "Whichever you're eating.", "Ah. You've spotted my entire sales technique."),
                new DiveChat("Found a coin under the cart. Lucky, eh?",
                    "Keep it for a rainy day.", "Into the emergency dumpling fund it goes.",
                    "Flip it for your lunch.", "Heads, noodles. Tails, also noodles."),
                new DiveChat("How early is too early to ring the market bell?",
                    "Before the rooster.", "I'll let him have the first word.",
                    "Before Vas's first cup.", "That explains the note tied to the clapper.")
            },
            new[] {
                new DiveChat("I'm blending a tea for the hour the lanterns come on.",
                    "Something smoky, like cedar.", "A little roasted rice might do it.",
                    "Something sweet, like pear.", "I saved the peel from breakfast. Let's see.",
                    "The roasted rice crackles like the last fire of winter.", "The pear peel curled up like a little gold ribbon."),
                new DiveChat("Where would you take your first sip?",
                    "On the bridge.", "I'd hold the cup with both hands and watch the lights.",
                    "Somewhere quiet inside.", "I know a window where the whole lane goes still.",
                    "The bridge breeze cooled my tea just enough.", "I moved a cushion to that window. Best seat I have."),
                new DiveChat("My sister used to draw on our tea tins. What shall I draw?",
                    "A paper crane.", "She taught me the folds. I can still do them blind.",
                    "The moon in a cup.", "The trick will be leaving room for the reflection.",
                    "I folded a crane for every table. Even the wobbly one.", "I drew the moon. Lucy thought it was a poached egg."),
                new DiveChat("The first tin is ready. Send it to my sister?",
                    "Send a letter with it.", "I'll tell her who helped me choose the blend.",
                    "Invite her for tea instead.", "I'll write the invitation on the lid.",
                    "She wrote back. She remembers that old kettle too.", "She's coming by train. I've saved her the window."),
                new DiveChat("We still need a name for our tea.",
                    "Lantern Hour.", "I can hear the shutters closing when you say that.",
                    "The Long Way Home.", "For people who linger. Like us.",
                    "Someone ordered Lantern Hour at dawn. I made it anyway.", "My sister drew a winding road on The Long Way Home."),
                new DiveChat("Do you read the leaves at the bottom of the cup?",
                    "I see a little boat.", "Then there's a journey ahead. Take a warm coat.",
                    "I see more washing up.", "A practical soul. I'll fetch a towel."),
                new DiveChat("What's the best sound in a tea house?",
                    "The first pour.", "That little hollow note as the cup fills. Yes.",
                    "Two friends laughing.", "It carries right through to the kitchen."),
                new DiveChat("One last rice cake. Shall we split it?",
                    "Right down the middle.", "You cut. I'll choose.",
                    "You have it today.", "I'll save the next one for you.")
            },
            new[] {
                new DiveChat("Hear that? The mill's got a knock every third turn.",
                    "Listen from the bridge.", "Good ear. Water carries the low notes.",
                    "Check the axle.", "Pass the oil rag. I'll take a look.",
                    "Heard the knock from the bridge. More of a tune, really.", "Axle's sound. Found a loose brass tongue in the wheel."),
                new DiveChat("Turns out the mill used to play music. Shall we try it?",
                    "Start with one note.", "One note I can manage. Two's showing off.",
                    "Give it a proper tune.", "All right. You hum it. I'll mark the teeth.",
                    "Got a clean note out of it. Made the rafters shake.", "I've still got that tune of yours in my head."),
                new DiveChat("My hands shake when I play for people. Any tricks?",
                    "Play for the river.", "It won't clap. That's a relief.",
                    "I'll stand beside you.", "That'd help. Just a little to the left.",
                    "Played to the river this morning. One fish jumped.", "I kept a spot clear beside me, like you said."),
                new DiveChat("What should keep the beat?",
                    "The wheel itself.", "Simple. One peg every quarter turn.",
                    "Your little brass hammer.", "Haven't used it since my first day here.",
                    "The pegs held. Never missed a beat.", "Polished that hammer. I'd forgotten the initials on it."),
                new DiveChat("Last question. Who gets to turn the music on?",
                    "Go on, Lee. It's yours.", "Right. Deep breath. Here goes.",
                    "Let's do it together.", "On three. One, two...",
                    "I played it myself. Didn't shake once.", "We started something. People hum it on the bridge now."),
                new DiveChat("Bent nail. Worth straightening?",
                    "Of course.", "Good. I keep a whole tin for quiet afternoons.",
                    "Make a little hook.", "Clever. My apron needs somewhere to hang."),
                new DiveChat("Why do people bring me clocks that still work?",
                    "They like your company.", "Oh. I'd better put another stool out.",
                    "They want a little more time.", "I could slow the clocks. The sun's trickier."),
                new DiveChat("Pick a finish for this old bell.",
                    "Bright as a coin.", "That's an hour with a cloth. Worth it.",
                    "Leave the green on it.", "Aye. Took fifty winters to get that colour.")
            },
            new[] {
                new DiveChat("A seed turned up in my cuff. Shall we grow it?",
                    "Plant it in a teacup.", "I'll borrow one with a chip. For drainage!",
                    "Give it a patch of its own.", "I know a sunny spot by the greenhouse.",
                    "The teacup sprouted! Two green ears above the rim.", "Something's pushing up in our sunny patch."),
                new DiveChat("It's a climber. Where should I train it?",
                    "Up a bamboo pole.", "Straight up to the clouds, then!",
                    "Around a hoop.", "Oh! A tiny green doorway.",
                    "Our vine reached the top of the pole overnight.", "The hoop's covered. A snail moved in."),
                new DiveChat("There's a bud! Guess the colour.",
                    "Blue as the river.", "If you're right, I'm wearing one in my hair.",
                    "Red as the shrine gates.", "I can picture it against those dark leaves.",
                    "Blue! I've got pollen all over my fringe.", "Red! The butterflies saw it before I did."),
                new DiveChat("The flowers only open after dark. Want to stay up?",
                    "I'll bring a lantern.", "A shaded one, please. I want to see the moths.",
                    "Let's let our eyes adjust.", "A moonlit garden. Just think of it.",
                    "A moth as big as my palm landed on the lantern.", "We counted seven blooms by moonlight."),
                new DiveChat("Our vine made seeds. Who gets the first packet?",
                    "Give it to a new gardener.", "I'll draw the directions so anyone can grow one.",
                    "Keep it for next spring.", "I'll tuck it in my good coat. Different cuff this time.",
                    "A little gardener sent me a drawing of the first sprout.", "Found our seed packet safely tucked in my coat."),
                new DiveChat("Should I let the mint out of its pot?",
                    "Absolutely not.", "Right. Last time it took the path and half the fence.",
                    "Give it a chance.", "Bold. I'll warn the neighbours."),
                new DiveChat("Found a frog in the watering can.",
                    "New assistant?", "Head of pest control, starting immediately.",
                    "Take it down to the spring.", "Good idea. It could use a bigger bath."),
                new DiveChat("What's prettier than a perfect row of carrots?",
                    "A crooked row.", "Exactly! You can see where I sneezed.",
                    "A bowl of carrot soup.", "You sound just like Lucy.")
            },
            new[] {
                new DiveChat("The clinic's too quiet at night. What would help?",
                    "A little music.", "Lee has a good ear. I'll ask her.",
                    "A voice reading aloud.", "I used to read to my brother on stormy nights.",
                    "Lee lent us a music box. The latch sticks a bit.", "We read a whole chapter last night. No one fell asleep."),
                new DiveChat("One patient wants to see the night market from bed.",
                    "Bring the market to them.", "A tray of tiny stalls. I can do that.",
                    "Try a mirror by the window.", "At the right angle we could catch the whole street.",
                    "Lucy built a tiny stall. Even the price tags were legible.", "The mirror caught every lantern on the bridge."),
                new DiveChat("They asked me what I do on my nights off.",
                    "Tell them about the roses.", "I suppose I do spend a lot of time in that garden.",
                    "When did you last take one?", "That's a very fair question.",
                    "We talked roses for an hour. I learned a new variety.", "I took an evening off. No one needed me for once."),
                new DiveChat("They're going home tomorrow. I'll miss our talks.",
                    "Write down a favourite memory.", "I'll put it inside their discharge papers.",
                    "Plan a walk together.", "A short one. With a bench halfway.",
                    "They left a note for me too. I'm keeping it.", "We got as far as the bench and watched the river."),
                new DiveChat("The night shift feels long again. Will you visit?",
                    "I'll bring two cups of tea.", "Three. Someone always arrives when the kettle boils.",
                    "Save me a seat by the window.", "It's yours. I'm glad you came by.",
                    "I keep three cups ready on the night shift now.", "Your seat by the window is still yours."),
                new DiveChat("How do you unwind after a long day?",
                    "Take the long path home.", "The one past the spring? I like that one too.",
                    "Find a friend to talk to.", "Then I'm glad you found me."),
                new DiveChat("Which flowers should go by the clinic door?",
                    "The little white ones.", "They catch the lantern light beautifully.",
                    "Something with a scent.", "A pot of lavender, then. Just outside."),
                new DiveChat("What would you put in a visitor's basket?",
                    "A puzzle.", "Something to make the hours go quickly. Good.",
                    "A clean pair of socks.", "You'd be surprised how often we need those.")
            }
        };
    }
}
