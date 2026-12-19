using System;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        // Two visitors meet on the public paths. Shopkeepers keep their shifts.
        // Entries are pairs of standing squares, leaving steps and bridge mouths clear.
        private static readonly int[] MeetingSpots={31518,31520,31140,31142,32814,32816,33021,33023,31830,31832};
        internal static readonly string[] OutingNames={
            "Blossom lawn","Mill bend","Spring court","Lantern walk","River lights",
            "House tea","Shop break","Cave picnic"
        };
        internal static readonly string[] Activities={
            "Fold paper birds","Fly a kite","Play the cup game","Make a lantern","Count fireworks",
            "Share a pot of tea","Taste a new blend","Listen for echoes"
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
                "Call our names.","Even the rocks know us now. Let's head back together.")
        };

        internal int Meeting
        {
            get
            {
                if (MarketOpen) return 3;
                if (Fireworks) return 4;
                int t=Life.Clock%750;
                return (Life.Day-1+(t<250 ? 0 : t<500 ? 1 : 2))%3;
            }
        }

        private int MeetingSlot(int j)
        {
            int t=Life.Clock%750;
            if (t>=MarketEnd) return -1;
            int first=((Life.Day-1)*3+(t<250 ? 0 : t<500 ? 2 : 4))%Visitors.Length;
            return j==first ? 0 : j==(first+1)%Visitors.Length ? 1 : -1;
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
            if (Level==3)
            {
                if (AtMeeting(i) || (i<S.Town.Length && AtStall(i))) return Meeting;
                return -1;
            }
            if (GuestIndex==i && ClearForVisit()) return Cave ? 7 : Level<=2 ? 5 : 6;
            return i<S.Town.Length && AtShop(i) ? 6 : -1;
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
            return Life.Clock%750<MarketDeparture(i) ? "Later tonight" : S.Town[i].Outside==0 ? "Away" : "On the way";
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

        private void FestivalDusk(Graphics g,Rectangle visible,int cell)
        {
            if (visible.IsEmpty) return;
            int t=World.Life.Clock%750;
            int fade=Math.Min(36,Math.Min(t-DiveWorld.MarketStart+36,DiveWorld.MarketEnd+36-t));
            if (fade>0) Box(g,Color.FromArgb(fade*4,20,17,63),visible.X*cell,visible.Y*cell,visible.Width*cell,visible.Height*cell);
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
            else if (eventId==0)
            {
                g.TranslateTransform(wave*.24f*cell,(-.49f+.1f*wave)*cell);
                g.RotateTransform(wave*8);
                FestivalPiece(g,sheet,Crane,0,0,cell*5/9);
            }
            else if (eventId==2)
            {
                int width=cell*11/10;
                g.TranslateTransform(0,cell*.57f);
                Oval(g,Color.FromArgb(92,29,18,14),-width/2,-width/5,width,width*3/5);
                FestivalPiece(g,sheet,Tray,0,0,width);
                int dx=(int)(cell*.26*Math.Cos(tick*.04)),dy=(int)(cell*.14*Math.Sin(tick*.04));
                // Draw the far cup first as the two swap places.
                for (int i=0;i<2;i++)
                {
                    int side=(dy>0)==(i==0) ? -1 : 1;
                    int px=side*dx,py=side*dy-cell/16;
                    Oval(g,Color.FromArgb(134,49,22,10),px-cell/7,py-cell/16,cell*2/7,cell/8);
                    FestivalPiece(g,sheet,side>0 ? RedCup : JadeCup,px,py-cell/10,cell*2/7);
                }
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
