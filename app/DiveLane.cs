using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        internal void Resident(Graphics g, int i, int x, int y, int height)
        {
            DrawPerson(g,i,2,0,x,y,height);
        }

        // Sheet order is front, back, left, right. World directions run clockwise from north.
        private static readonly int[] PersonFrame={1,3,0,2};
        private static string WalkKey(int i) { return "walk-"+DiveWorld.NamesInTown[i].ToLowerInvariant(); }
        // Groups are outfits. Rotate poses within a group on the next visit in that outfit.
        // "off" is the fourth panel of the event sheet. Keep this table in save order.
        private static readonly string[][][] Wardrobe={
            new[] { new[] { "base" }, new[] { "rev1" }, new[] { "rev2", "rev4" }, new[] { "market", "rev5" }, new[] { "portrait-pip" }, new[] { "off" } }, // Lucy
            new[] { new[] { "base", "reply", "market" }, new[] { "off" } }, // Vas
            new[] { new[] { "base", "reply", "rev2", "rev3", "market" }, new[] { "off" } }, // Lee
            new[] { new[] { "base", "reply", "rev2", "portrait-clover" }, new[] { "off" } }, // Clover
            new[] { new[] { "base", "reply" }, new[] { "rev1" }, new[] { "off" }, new[] { "market", "rev5" } }, // Anna
            new[] { new[] { "base", "reply", "rev2", "rev0" }, new[] { "off" } }, // Cherry
            new[] { new[] { "base", "reply", "rev2" }, new[] { "off" } }, // Chesa
            new[] { new[] { "base", "reply" }, new[] { "off" }, new[] { "rev1", "rev2", "rev3", "rev0" } }, // Fiona
            new[] { new[] { "base", "reply" }, new[] { "rev2", "rev3", "rev1" }, new[] { "off" } }, // Justin
            new[] { new[] { "base", "reply" }, new[] { "rev1", "rev4" }, new[] { "rev3", "rev5" }, new[] { "off" }, new[] { "rev2" } }, // Kira
            new[] { new[] { "base", "reply" }, new[] { "rev3", "rev5" }, new[] { "rev1", "rev4" }, new[] { "rev2" }, new[] { "off" } }, // Kora
            new[] { new[] { "base", "reply" }, new[] { "off" }, new[] { "rev3", "rev5" }, new[] { "rev1" } }, // Laura
            new[] { new[] { "base", "reply", "rev3" }, new[] { "off" } }, // Lex
            new[] { new[] { "base", "reply", "turn" }, new[] { "off" } }, // Luna
            new[] { new[] { "base", "reply", "rev3" }, new[] { "off" } }, // Ren
            new[] { new[] { "base", "reply" }, new[] { "rev1", "rev2", "rev3", "rev4" }, new[] { "off" } }, // Sophie
        };

        private int OutfitDay(int i)
        {
            // Stagger the short rotations so neighbours don't all wear denim on the same day.
            return World.Life.Day-1+(Wardrobe[i].Length==2 && (i==1 || i==5 || i==12 || i==14) ? 1 : 0);
        }

        private int OutfitIndex(int i) { return OutfitDay(i)%Wardrobe[i].Length; }

        private string DailyPose(int i)
        {
            var outfits=Wardrobe[i];
            int day=OutfitDay(i);
            var poses=outfits[day%outfits.Length];
            return poses[(day/outfits.Length)%poses.Length];
        }

        // Panel digits point into each actor's reaction sheet. Multiple digits
        // are expressions in the same clothes. Lucy's aqua outfit has two full-size poses.
        private static readonly string[][] Reactions={
            new[] { "0","1","","2","3","" }, new[] { "0123","" },
            new[] { "0123","" }, new[] { "012","" }, new[] { "0","13","","2" },
            new[] { "0123","" }, new[] { "0123","" }, new[] { "02","","13" },
            new[] { "03","12","" }, new[] { "0","1","2","","3" },
            new[] { "0","1","2","3","" }, new[] { "0","","1","23" },
            new[] { "0123","" }, new[] { "0123","" }, new[] { "0123","" },
            new[] { "03","12","" }
        };
        private static readonly int[] StallReaction={2,1,3,0,2};

        private bool EarlierSheet(int i)
        {
            switch (i)
            {
                case 0: case 7: case 8: case 9: case 10: case 15:
                    return OutfitDay(i)%Wardrobe[i].Length!=0;
                default: return false;
            }
        }

        // World outfits share the four designs from the conversation sheet.
        private static readonly string[] WalkStyles={"fireworks","festival","cave","casual"};
        private readonly string[] worn=new string[DiveWorld.NamesInTown.Length];
        private readonly Dictionary<string,int[]> motionFrames=new Dictionary<string,int[]>();
        private bool motionRead;

        internal int WalkStyle()
        {
            if (World.Cave) return 2;
            if (World.Fireworks) return 0;
            if (World.SummerFestival) return 1;
            if (World.Level==3 || World.Level==0)
            {
                if (World.Raining || World.Snowing) return 2;
                if (World.MarketOpen) return 0;
                if (World.GrowingSeason==1) return 1;
            }
            return 3;
        }

        // Each frame records the clear rectangle and upper-body centre in cached pixels.
        // Tails can extend much farther to one side than the other.
        private void ReadMotionFrames()
        {
            motionRead=true;
            byte[] data=ModWeb.Read(World.Art,"dive-motion.txt");
            if (data==null) return;
            foreach (string line in System.Text.Encoding.UTF8.GetString(data).Split('\n'))
            {
                string[] fields=line.Trim().Split(' ');
                if (fields.Length!=81) continue;
                var values=new int[80];
                int j=0;
                for (;j<values.Length;j++)
                    if (!int.TryParse(fields[j+1],out values[j]) || values[j]<0) break;
                if (j==values.Length) motionFrames[fields[0]]=values;
            }
        }

        private bool DrawMotion(Graphics g,int i,int style,int facing,int phase,int x,int y,int height)
        {
            string key=WalkKey(i)+"-"+WalkStyles[style];
            if (worn[i]!=key)
            {
                if (worn[i]!=null) ReleasePicture(worn[i]);
                worn[i]=key;
            }
            return DrawFrame(g,key,facing,phase,x,y,height);
        }

        private bool DrawFrame(Graphics g,string key,int facing,int phase,int x,int y,int height)
        {
            if (!motionRead) ReadMotionFrames();
            int[] frames;
            if (!motionFrames.TryGetValue(key,out frames)) return false;
            Bitmap image=Picture(key);
            if (image==null) return false;
            int k=5*(4*PersonFrame[facing]+phase);
            int left=frames[k],top=frames[k+1],right=frames[k+2],bottom=frames[k+3];
            if (right<=left || bottom<=top || right>image.Width || bottom>image.Height) return false;
            int h=phase==3 ? height*4/5 : height;
            int width=(right-left)*h/(bottom-top);
            int pivot=(frames[k+4]-left)*h/(bottom-top);
            var mode=g.InterpolationMode;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,new Rectangle(x-pivot,y-h,width,h),left,top,right-left,bottom-top,GraphicsUnit.Pixel);
            g.InterpolationMode=mode;
            return true;
        }

        private static int StepPose(DiveNeighbour person)
        {
            if (person.Motion<2 || person.Motion>8) return 0;
            return person.Stride==0 ? 1 : 2;
        }

        internal void DrawPerson(Graphics g,int i,int facing,int phase,int x,int y,int height)
        {
            // Weather changes affect the whole town. Decode only people in view.
            if (!g.IsVisible(x-height,y-height,2*height,height)) return;
            var person=World.Speaker(i);
            int lookStyle=person.DressDay==World.Life.Day ? person.Dress : World.Cave ? 2 : -1;
            if (lookStyle<0 || lookStyle>3) lookStyle=3;
            if (DrawMotion(g,i,lookStyle,facing,phase,x,y,height)) return;
            // A standing turnaround cannot substitute for a seated pose.
            if (phase==3)
            {
                foreach (string style in WalkStyles)
                    if (DrawFrame(g,WalkKey(i)+"-"+style,facing,phase,x,y,height)) return;
                return;
            }
            string key=WalkKey(i);
            Bitmap sheet=EarlierSheet(i) ? Picture(key+"-first") ?? Picture(key) : Picture(key);
            if (sheet==null) return;
            int frame=PersonFrame[facing], w=sheet.Width/2, h=sheet.Height/2;
            int width=height*w/h;
            int lift=phase==0 ? 0 : Math.Max(1,height/35);
            int sway=phase==0 ? 0 : (phase==1 ? -1 : 1)*Math.Max(1,height/80);
            var mode=g.InterpolationMode;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(sheet,new Rectangle(x-width/2+sway,y-height-lift,width,height),
                (frame%2)*w,(frame/2)*h,w,h,GraphicsUnit.Pixel);
            g.InterpolationMode=mode;
        }

        private static string PortraitKey(int i) { return "card-"+DiveWorld.NamesInTown[i].ToLowerInvariant(); }
        private static string MarketKey(int i) { return PortraitKey(i)+(i==3 ? "-rev2" : "-market"); }
        private static string OutfitKey(int i,string pose)
        {
            if (pose=="off") return PortraitKey(i)+"-looks";
            if (pose.StartsWith("portrait-",StringComparison.Ordinal)) return pose;
            return pose=="base" ? PortraitKey(i) : PortraitKey(i)+"-"+pose;
        }

        internal void ReleaseCard(int i)
        {
            foreach (var group in Wardrobe[i])
                foreach (string pose in group) ReleasePicture(OutfitKey(i,pose));
            if (i<World.S.Town.Length) ReleasePicture(MarketKey(i));
            ReleasePicture(PortraitKey(i)+"-react");
            ReleasePicture(PortraitKey(i)+"-looks-react");
        }

        internal Bitmap Portrait(int i)
        {
            int panel;
            return ChatPortrait(i,out panel);
        }

        internal Rectangle PortraitCell(int i,Bitmap image,int panel)
        {
            int x=image.Width/2, y=image.Height/2;
            Bitmap daily;
            // These four sheets have off-centre gutters. Include the whole tail without
            // sampling the neighbour's silhouette.
            if (pictures.TryGetValue(PortraitKey(i)+"-react",out daily) && daily==image && image.Width==1024)
            {
                if (i==11) x=526;
                if (panel>=2 && i==3) x=509;
                if (panel>=2 && i==14) x=514;
                if (panel>=2 && i==15) x=525;
            }
            return Rectangle.FromLTRB(panel%2==0 ? 0 : x,panel<2 ? 0 : y,
                panel%2==0 ? x : image.Width,panel<2 ? y : image.Height);
        }

        // The illustration sits below Back, to the right of the resident's name.
        // ChatScene caches it with the portrait until an answer or resize.
        internal void OutingPicture(Graphics g,int activity)
        {
            if (activity==8) { RelicIcon(g,7,new Rectangle(938,85,124,124)); return; }
            if (activity==9) { CarryPart(g,10,new Point(1000,180),178,2,0); return; }
            Bitmap sheet=Picture(activity<4 ? "gatherings" : "outings");
            if (sheet==null) return;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            const int x=1000,y=151;
            switch (activity)
            {
                case 0: FestivalPiece(g,sheet,Crane,x,y,114); break;
                case 1: FestivalPiece(g,sheet,Kite,x,y,86); break;
                case 2:
                    FestivalPiece(g,sheet,Tray,x,y+9,132);
                    FestivalPiece(g,sheet,JadeCup,x-23,y-13,41);
                    FestivalPiece(g,sheet,RedCup,x+21,y+2,43);
                    break;
                case 3: FestivalPiece(g,sheet,Lantern,x,y,62); break;
                default:
                    // Fireworks fan, home tea, shop tasting and cave echo.
                    if (sheet.Width!=sheet.Height || activity>7) return;
                    int side=sheet.Width/2;
                    var source=new Rectangle(activity%2*side,(activity-4)/2*side,side,side);
                    FestivalPiece(g,sheet,source,x,y,128);
                    break;
            }
        }

        internal Bitmap ChatPortrait(int i,out int panel,int outing=-1,int dress=-2)
        {
            panel=-1;
            string pose=DailyPose(i);
            if (dress== -2) dress=World.Cave ? 2 : World.Fireworks ? 0 : World.SummerFestival ? 1 :
                i<World.S.Town.Length && World.AtStall(i) ? 4 : -1;
            int special=dress==4 ? -1 : dress;
            bool stall=dress==4;
            bool answered=outing<0 ? World.Chatted(i) : World.Speaker(i).OutingDay==World.Life.Day;
            if (special<0 && !stall && pose=="off") special=3;
            if (special>=0)
            {
                string key=OutfitKey(i,"off");
                Bitmap sheet=answered ? Picture(key+"-react") ?? Picture(key) : Picture(key);
                if (sheet!=null) { panel=special; return sheet; }
                return Picture(PortraitKey(i));
            }
            if (answered)
            {
                string options=Reactions[i][OutfitIndex(i)];
                // Keep Lee's goggles consistent with the greeting.
                if (i==2) options=pose=="rev3" || pose=="market" ? "13" : "02";
                if (!stall && options.Length==0)
                    return Picture(OutfitKey(i,pose=="rev2" ? "rev4" : "rev2")) ?? Picture(PortraitKey(i));
                Bitmap reaction=Picture(PortraitKey(i)+"-react");
                if (reaction!=null)
                {
                    int choice=World.Speaker(i).Reply+OutfitDay(i)/Wardrobe[i].Length;
                    panel=stall ? StallReaction[i] : options[choice%options.Length]-'0';
                    return reaction;
                }
            }
            return Picture(stall ? MarketKey(i) : OutfitKey(i,pose)) ?? Picture(PortraitKey(i));
        }

        private Point ResidentShift(DiveNeighbour n,int cell)
        {
            if (n.Motion<=0) return Point.Empty;
            int remaining=(int)Math.Round(cell*(n.Motion-World.LifeFraction)/10f);
            return new Point((DiveWorld.X(n.From)-DiveWorld.X(n.Outside))*remaining,
                (DiveWorld.Y(n.From)-DiveWorld.Y(n.Outside))*remaining);
        }

        // In profile, place the hips just forward of the centre slat so
        // the feet hang clear of the edge. Both seats use the same offset.
        private static int BenchOffset(int face,int cell)
        {
            return face==1 ? cell/12 : face==3 ? -cell/12 : 0;
        }

        private bool DrawOnBench(Graphics g,int i,DiveNeighbour person,int cell)
        {
            int seat=World.BenchSeat(person);
            if (seat==0) return false;
            int x=DiveWorld.X(seat)*cell+cell/2,y=DiveWorld.Y(seat)*cell+cell;
            int face=DiveWorld.BenchFacing(World.Turn(World.At(seat)));
            if (World.Kind(seat)!="neoni-public-bench") y-=cell/5;
            DrawPerson(g,i,face,3,x+BenchOffset(face,cell),y,cell*3/2);
            return true;
        }

        private int IdleDirection(DiveNeighbour person,int i)
        {
            if (person.Motion!=0) return person.Facing;
            int toward=Array.IndexOf(DiveWorld.Steps,World.S.Player-person.Outside);
            if (toward>=0) return toward;
            // Stagger a brief glance to either side between errands.
            int time=(World.Life.Clock+11*i)%56;
            if (time<5) return (person.Facing+1)%4;
            if (time>=28 && time<33) return (person.Facing+3)%4;
            return person.Facing;
        }

        private void DrawGuest(Graphics g,int cell)
        {
            var guest=World.Guest;
            if (World.GuestIndex<0 || floor!=World.Level || guest.Outside==0) return;
            if (DrawOnBench(g,World.GuestIndex,guest,cell)) return;
            Point offset=ResidentShift(guest,cell);
            int x=DiveWorld.X(guest.Outside)*cell+cell/2+offset.X;
            int y=(DiveWorld.Y(guest.Outside)+1)*cell+offset.Y;
            Oval(g,Color.FromArgb(100,Neon.Ground),x-cell/3,y-cell/6,cell*2/3,cell/5);
            CastShadow(g,x,y,cell,false,null,World.GuestIndex);
            if (World.DrillTicks>0 && World.GuestIndex==World.DrillActor)
            {
                Attack(g,PartySheets.Length+World.GuestIndex,x,y,cell,World.DrillFace,World.DrillWeapon,
                    1-(World.DrillTicks-World.LifeFraction)/24f,guest.Outside+DiveWorld.Steps[World.DrillFace]);
                return;
            }
            DrawPerson(g,World.GuestIndex,IdleDirection(guest,World.GuestIndex),
                StepPose(guest),x,y,cell*3/2);
        }

        // Residents are moving actors. Walking out does not invalidate any terrain.
        private void DrawResidents(Graphics g,int cell,int tick)
        {
            // Include the previous step, bench offset, tail and long shadows at the edge.
            RectangleF view=g.VisibleClipBounds;
            view.Inflate(3*cell,3*cell);
            for (int i=0;i<DiveWorld.NamesInTown.Length;i++)
            {
                bool shop=i<World.S.Town.Length;
                if (shop ? !World.Open(i) : floor!=3 && floor!=DiveWorld.Harbour) continue;
                var n=World.Speaker(i);
                if (shop && floor==7+i)
                {
                    int desk=19*cell+cell/2,baseY=14*cell;
                    if (n.Outside==0 && !World.MeetingReserved(i)) Resident(g,i,desk,baseY,cell*5/4);
                    else
                    {
                        Oval(g,Color.FromArgb(90,Neon.Ground),desk-cell/3,baseY-cell/8,cell*2/3,cell/8);
                        OrchardProp(g,0,DiveWorld.TownBoard,new Rectangle(desk-cell/2,baseY-cell*4/5,cell,cell*4/5),0,true);
                    }
                    continue;
                }
                if ((floor!=3 && floor!=DiveWorld.Harbour) || DiveWorld.Z(n.Outside)!=floor ||
                    !view.Contains(DiveWorld.X(n.Outside)*cell,DiveWorld.Y(n.Outside)*cell) ||
                    !World.Free(n.Outside)) continue;
                if (DrawOnBench(g,i,n,cell)) continue;
                int x=DiveWorld.X(n.Outside)*cell+cell/2,y=(DiveWorld.Y(n.Outside)+1)*cell;
                Point offset=ResidentShift(n,cell);
                x+=offset.X;
                y+=offset.Y;
                int face=IdleDirection(n,i);
                int prop=World.OnFishingBreak(i) || World.BookedNow(i) && World.Life.MeetKind==1 ? 7 :
                    n.Shift==1 ? (i==1 ? 8 : i==2 ? 5 : 9) :
                    n.Shift==0 && n.ErrandDay==World.Life.Day ? 9 : World.WorkItem(i);
                int dock=prop==7 ? DiveWorld.Dock(DiveWorld.X(n.Outside),DiveWorld.Y(n.Outside)) : -1;
                bool casting=dock>=0 && n.Motion==0 && (!World.OnFishingBreak(i) || World.Life.Clock%750<DiveWorld.EndBreak);
                bool sea=floor==DiveWorld.Harbour && prop==7 && n.Motion==0 && n.Outside==DiveWorld.Jetty-300;
                casting|=sea;
                int dir=sea ? -1 : casting ? DiveWorld.CastDirection(DiveWorld.Docks[dock]) : 0;
                // Stagger the two anglers so the far float never crosses the near rod.
                int stagger=casting && dock==1 ? dir*cell*(DiveWorld.Y(n.Outside)==DiveWorld.Y(DiveWorld.Docks[1]) ? 1 : -2)/5 : 0;
                x+=stagger;
                int phase=StepPose(n);
                Oval(g,Color.FromArgb(100,Neon.Ground),x-cell/3,y-cell/6,cell*2/3,cell/5);
                CastShadow(g,x,y,cell,false,null,i);
                if (casting)
                {
                    face=dir>0 ? 1 : 3;
                    Carry(g,PartySheets.Length+i,x,y,cell,face,0,Hold.Both);
                    Point hand=CarryGrip(x,y,cell,face,0,Hold.Both);
                    int bob=tick+13*i;
                    int fx=(DiveWorld.X(sea ? DiveWorld.Jetty : DiveWorld.Docks[dock])+1)*cell+dir*cell*2+stagger;
                    int fy=y-cell/4+(int)(Math.Sin(bob*.15)*cell/24);
                    CastLine(g,cell,bob,hand.X,hand.Y,dir,dir*54,fx,fy,y-cell,false);
                }
                else if (prop>=0) Carry(g,PartySheets.Length+i,x,y,cell,face,phase,prop==5 ? Hold.Single : Hold.Both,prop);
                else DrawPerson(g,i,face,phase,x,y,cell*3/2);
            }
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private bool journal;
            private int talking=-1, outing=-1;
            private int chatDress=-1, social;
            private void RefreshConversation()
            {
                if (chatBackdrop!=null) { chatBackdrop.Dispose(); chatBackdrop=null; }
                Invalidate();
            }

            private int AvailableOuting()
            {
                if (!world.Chatted(talking) || world.Speaker(talking).OutingDay==world.Life.Day) return -1;
                return world.OutingFor(talking);
            }
            private int lot;
            private void StartChat(int i)
            {
                if (!world.CanChat(i)) return;
                ClearWalk();
                ClearChat();
                talking=i;
                var person=world.Speaker(i);
                if (person.DressDay!=world.Life.Day)
                    world.DressAtHome(i,world.Cave ? 2 : i<s.Town.Length && world.AtStall(i) ? 4 : -1);
                chatDress=person.Dress;
                messageUntil=0;
            }

            private void ChatKey(Keys key)
            {
                if (key==Keys.Y && outing<0) { social=social==0 ? 1 : 0; return; }
                if (social>0 && key!=Keys.G)
                {
                    int number=key>=Keys.NumPad1 && key<=Keys.NumPad4 ? key-Keys.NumPad1 : key-Keys.D1;
                    if (social==1 && number==0 && world.Appointment!="") social=4;
                    else SocialAction(number);
                    return;
                }
                if (outing<0 && (key==Keys.D3 || key==Keys.D4 || key==Keys.NumPad3 || key==Keys.NumPad4) &&
                    world.Practice(talking,key==Keys.D4 || key==Keys.NumPad4))
                {
                    Cancel();
                    return;
                }
                if (key==Keys.G && outing<0 && world.GivePresent(talking))
                {
                    RefreshConversation();
                    SaveTown();
                    return;
                }
                int option=key==Keys.D1 || key==Keys.NumPad1 ? 0 : key==Keys.D2 || key==Keys.NumPad2 ? 1 : -1;
                if (outing<0 && world.Chatted(talking) && option==0)
                {
                    outing=AvailableOuting();
                    if (outing>=0) RefreshConversation();
                    return;
                }
                if (outing<0 ? world.Chatted(talking) : world.Speaker(talking).OutingDay==world.Life.Day)
                {
                    if (key==Keys.Enter || key==Keys.F || key==Keys.T) Cancel();
                    return;
                }
                if (outing<0 ? world.Answer(talking,option) : world.JoinOuting(talking,outing,option))
                {
                    RefreshConversation();
                    SaveTown();
                }
            }

            private Bitmap chatBackdrop;
            private static readonly Rectangle MoreButton=new Rectangle(694,35,227,42);
            private static readonly Rectangle[] Choices={
                new Rectangle(667,257,244,55),new Rectangle(508,338,248,55),
                new Rectangle(821,338,248,55),new Rectangle(667,420,244,55)
            };
            private string workReply;
            private void SocialAction(int slot)
            {
                if (slot<0 || slot>=Choices.Length) return;
                if (social==1)
                {
                    if (slot==0) { social=2; return; }
                    if (slot==1) { ChatKey(Keys.G); social=0; return; }
                    if (slot==2 && world.PracticeFacing(talking)>=0) { social=3; return; }
                    if (slot==2) { workReply=world.AskToday(talking); social=5; return; }
                    social=0;
                }
                else if (social==2)
                {
                    if (slot==3) { social=1; return; }
                    if (world.Invite(talking,slot)) SaveTown();
                    social=world.Appointment=="" ? 1 : 4;
                }
                else if (social==3)
                {
                    if (slot==0 || slot==1) { social=0; ChatKey(slot==0 ? Keys.D3 : Keys.D4); }
                    else social=1;
                }
                else if (social==5)
                {
                    if (slot==3) social=1;
                    else if (slot==1) social=world.Appointment=="" ? 2 : 4;
                    else if (slot==2)
                    {
                        social=0;
                        if (AvailableOuting()>=0) ChatKey(Keys.D1);
                    }
                    else if (slot==0 && world.WorkOffer(talking)!="")
                    {
                        workReply=world.AcceptWork(talking);
                        SaveTown();
                    }
                }
                else if (social==4)
                {
                    if (slot==1 && world.Life.MeetDay>world.Life.Day)
                    {
                        world.Life.MeetDay=0;
                        world.Dirty=true;
                        SaveTown();
                    }
                    social=0;
                }
            }

            private void SocialMenu(Graphics g,Color accent,int hit)
            {
                string title=world.Appointment;
                string[] labels;
                if (social==1)
                {
                    string gift=world.Present(talking);
                    title="Choose an action with "+DiveWorld.NamesInTown[talking];
                    labels=new[]{world.Appointment=="" ? "Make plans" : "View plans",
                        world.Speaker(talking).GiftDay==world.Life.Day ? "Gift given" : gift=="" ? "No favourite in bag" : "Give "+DiveWorld.NameOf(gift),
                        world.PracticeFacing(talking)>=0 ? "Practice" : "Ask about today","Back"};
                }
                else if (social==2)
                {
                    title="Tomorrow   ·   15:00–18:00";
                    labels=new[]{"Tea at home","North fishing pier","Glowpool mine","Another time"};
                }
                else if (social==3)
                {
                    title="Ask for a demonstration";
                    labels=new[]{"Sword","Magic","","Back"};
                }
                else if (social==5)
                {
                    title=workReply;
                    int activity=AvailableOuting();
                    labels=new[]{world.WorkOffer(talking),world.Appointment=="" ? "Make plans" : "View plans",
                        activity>=0 ? DiveWorld.Activities[activity] : "Keep talking","Back"};
                }
                else labels=new[]{"Keep plans",world.Life.MeetDay>world.Life.Day ? "Cancel plans" : "","","Back"};
                for(int k=0;k<4;k++)
                {
                    if (labels[k]=="") continue;
                    var r=Choices[k];
                    ChatButton(g,r,accent,hit==k+4);
                    ChatText(g,(k+1)+"    "+labels[k],Neon.White,18,r,true,true);
                }
                Heart(g,775,354,4,accent);
                ChatText(g,title,accent,19,new Rectangle(510,490,558,60),true,true);
                ChatText(g,"Y    Return to conversation",Neon.Faint,16,new Rectangle(510,559,558,40),false,true);
            }
            private static readonly Rectangle ChatBack=new Rectangle(941,35,127,42);
            private static readonly Rectangle[] ChatRows={new Rectangle(510,390,558,66),new Rectangle(510,470,558,66)};
            private static float ChatScale(int w,int h) { return Math.Min(w/1120f,h/660f); }

            private void ClearChat()
            {
                if (talking>=0) session.ReleaseCard(talking);
                talking=outing=-1;
                social=0;
                if (chatBackdrop!=null) { chatBackdrop.Dispose(); chatBackdrop=null; }
            }

            private int ChatHit(Point cursor)
            {
                float scale=ChatScale(Body.Width,Body.Height);
                var p=new Point((int)(560+(cursor.X-Body.Width/2f)/scale),(int)(330+(cursor.Y-Body.Height/2f)/scale));
                if (ChatBack.Contains(p)) return 2;
                if (outing<0 && MoreButton.Contains(p)) return 3;
                if (social>0)
                {
                    for(int k=0;k<Choices.Length;k++) if (Choices[k].Contains(p)) return 4+k;
                    return -1;
                }
                for (int row=0;row<2;row++)
                    if (ChatRows[row].Contains(p)) return row;
                return -1;
            }

            private void ChatClick(Point cursor)
            {
                int hit=ChatHit(cursor);
                if (hit==3) { ChatKey(Keys.Y); return; }
                if (hit>=4) { ChatKey((Keys)((int)Keys.D1+hit-4)); return; }
                bool done=outing<0 ? world.Chatted(talking) : world.Speaker(talking).OutingDay==world.Life.Day;
                if (hit==2 || (hit==1 && done)) Cancel();
                else if (hit>=0) ChatKey(hit==0 ? Keys.D1 : Keys.D2);
            }

            private static void Heart(Graphics g,int x,int y,int scale,Color colour)
            {
                using (var ink=new SolidBrush(colour))
                {
                    g.FillRectangle(ink,x+scale,y,2*scale,scale);
                    g.FillRectangle(ink,x+4*scale,y,2*scale,scale);
                    g.FillRectangle(ink,x,y+scale,7*scale,2*scale);
                    for (int row=1;row<=3;row++)
                        g.FillRectangle(ink,x+row*scale,y+(row+2)*scale,(7-2*row)*scale,scale);
                }
            }

            private static void ChatText(Graphics g,string text,Color colour,int size,Rectangle area,
                bool bold=false,bool center=false)
            {
                Font font=Fonts.Of("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
                using (var ink=new SolidBrush(colour))
                using (var format=new StringFormat { LineAlignment=StringAlignment.Center,
                    Alignment=center ? StringAlignment.Center : StringAlignment.Near })
                    g.DrawString(text,font,ink,area,format);
            }

            private static void ChatButton(Graphics g,Rectangle r,Color accent,bool hot)
            {
                var points=new[] { new Point(r.Left,r.Top+12),new Point(r.Left+12,r.Top),
                    new Point(r.Right,r.Top),new Point(r.Right,r.Bottom-12),
                    new Point(r.Right-12,r.Bottom),new Point(r.Left,r.Bottom) };
                using (var fill=new SolidBrush(hot ? Neon.Hover : Neon.Band))
                using (var edge=new Pen(Color.FromArgb(hot ? 255 : 115,accent),hot ? 2 : 1))
                {
                    g.FillPolygon(fill,points);
                    g.DrawPolygon(edge,points);
                }
            }

            private static void ChatTransform(Graphics g,int w,int h,float scale)
            {
                g.TranslateTransform(w/2f,h/2f);
                g.ScaleTransform(scale,scale);
                g.TranslateTransform(-560,-330);
                g.SmoothingMode=SmoothingMode.AntiAlias;
            }

            // The paused scene and the high-resolution portrait need scaling only on entry or resize.
            private void ChatScene(Graphics g,int w,int h,int cell,float scale,Color accent)
            {
                g.Clear(Neon.Ground);
                session.Scene(g,origin,cell,tick,false);
                using (var shade=new LinearGradientBrush(new Rectangle(0,0,w,h),
                    Color.FromArgb(108,Neon.Ground),Color.FromArgb(250,Neon.Ground),0f))
                {
                    shade.InterpolationColors=new ColorBlend {
                        Colors=new[]{Color.FromArgb(105,Neon.Ground),Color.FromArgb(222,Neon.Ground),Color.FromArgb(250,Neon.Ground)},
                        Positions=new[]{0f,.46f,1f} };
                    g.FillRectangle(shade,0,0,w,h);
                }
                ChatTransform(g,w,h,scale);
                using (var glow=new SolidBrush(Color.FromArgb(40,accent)))
                using (var ring=new Pen(Color.FromArgb(155,accent),2))
                {
                    g.FillEllipse(glow,15,90,448,448);
                    g.DrawEllipse(ring,5,80,468,468);
                    for (int row=0;row<17;row++)
                        for (int col=0;col<9;col++)
                            g.FillEllipse(glow,12+col*15,350+row*15,8-col/2,8-col/2);
                }
                int panel;
                if (outing>=0) session.OutingPicture(g,outing);
                Bitmap portrait=session.ChatPortrait(talking,out panel,outing,chatDress);
                if (portrait==null) session.Resident(g,talking,240,565,385);
                else
                {
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    int top=Math.Max(-76,(int)Math.Floor(330-h/(2*scale)));
                    int bottom=top+500*portrait.Height/portrait.Width;
                    var target=new Rectangle(-10,top,500,bottom-top);
                    if (panel<0) g.DrawImage(portrait,target);
                    else
                    {
                        Rectangle crop=session.PortraitCell(talking,portrait,panel);
                        target.Width=target.Height*crop.Width/crop.Height;
                        target.X=240-target.Width/2;
                        g.DrawImage(portrait,target,crop,GraphicsUnit.Pixel);
                    }
                    // Carry the edge fades back into the scene on wider and taller windows.
                    Color clear=Color.FromArgb(0,Neon.Ground);
                    using (var edge=new LinearGradientBrush(new Rectangle(413,top,154,bottom-top),clear,Neon.Ground,0f))
                    using (var foot=new LinearGradientBrush(new Rectangle(-10,bottom-98,500,196),clear,Neon.Ground,90f))
                    {
                        edge.WrapMode=foot.WrapMode=WrapMode.TileFlipXY;
                        var fade=new ColorBlend { Colors=new[]{clear,Neon.Ground,clear},Positions=new[]{0f,.5f,1f} };
                        edge.InterpolationColors=foot.InterpolationColors=fade;
                        g.FillRectangle(edge,413,top,154,bottom-top);
                        if (w>1120*scale+1)
                        {
                            edge.TranslateTransform(-500,0);
                            g.FillRectangle(edge,-87,top,154,bottom-top);
                        }
                        g.FillRectangle(foot,-10,bottom-98,500,196);
                    }
                }
            }

            private void ChatPanel(Graphics g,int w,int h,int cell)
            {
                int i=talking;
                float scale=ChatScale(w,h);
                Color accent=i==0 ? Neon.Amber : i==1 ? Neon.Rose : i==3 ? Neon.Lit : Neon.Cyan;
                if (chatBackdrop==null || chatBackdrop.Width!=w || chatBackdrop.Height!=h)
                {
                    if (chatBackdrop!=null) chatBackdrop.Dispose();
                    chatBackdrop=new Bitmap(w,h);
                    using (Graphics back=Graphics.FromImage(chatBackdrop)) ChatScene(back,w,h,cell,scale,accent);
                }
                g.DrawImageUnscaled(chatBackdrop,0,0);
                var state=g.Save();
                ChatTransform(g,w,h,scale);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                int hit=ChatHit(buildCursor);
                var n=world.Speaker(i);
                var chat=outing<0 ? world.Conversation(i) : DiveWorld.Outings[outing];
                bool answered=outing<0 ? world.Chatted(i) : n.OutingDay==world.Life.Day;
                int reply=outing<0 ? n.Reply : n.OutingReply;
                int offer=outing<0 ? AvailableOuting() : -1;
                ChatButton(g,ChatBack,accent,hit==2);
                ChatText(g,"Esc   Back",Neon.White,17,ChatBack,true,true);
                if (outing<0)
                {
                    ChatButton(g,MoreButton,accent,hit==3);
                    ChatText(g,social==0 ? "Y   More choices" : "Y   Conversation",Neon.White,17,MoreButton,true,true);
                }
                ChatText(g,(outing<0 ? DiveWorld.Jobs[i] : DiveWorld.Activities[outing]).ToUpperInvariant(),accent,16,new Rectangle(510,78,420,26),true);
                ChatText(g,DiveWorld.NamesInTown[i],Neon.White,58,new Rectangle(504,91,548,80),true);
                for (int index=0;index<5;index++)
                    Heart(g,515+29*index,183,3,index<n.Hearts ? Neon.Rose : Neon.Rule);
                ChatText(g,n.Hearts==5 ? "Close friend" : n.Hearts>=3 ? "Friend" : "Neighbour",
                    Neon.White,17,new Rectangle(665,174,365,32));
                DiveSession.Box(g,Color.FromArgb(94,accent),510,223,558,1);
                if (social>0) { SocialMenu(g,accent,hit); g.Restore(state); return; }
                ChatText(g,answered ? "You  /  "+chat.Answers[reply] : outing<0 ? world.Greeting(i) :
                    world.SharingTable(i) ? "There's room for one more." : "Just us for a minute?",
                    Neon.White,22,new Rectangle(508,236,564,62));
                ChatText(g,answered ? chat.Reactions[reply] : chat.Question,
                    Neon.White,24,new Rectangle(508,295,564,86),true);
                for (int row=0;row<2;row++)
                {
                    Rectangle r=ChatRows[row];
                    if (answered && row==0)
                    {
                        if (offer>=0)
                        {
                            ChatButton(g,r,accent,hit==row);
                            ChatText(g,world.SharingTable(i) ? "1    "+DiveWorld.Activities[offer] :
                                "1    Invite "+DiveWorld.NamesInTown[i]+"    /    "+DiveWorld.Activities[offer],
                                Neon.White,19,r,true,true);
                        }
                        else ChatText(g,outing>=0 ? "Shared memory    /    "+DiveWorld.Activities[outing] :
                            "Come back tomorrow for another chat.",accent,19,r);
                        continue;
                    }
                    ChatButton(g,r,accent,hit==row);
                    int label=answered ? 88 : 56;
                    ChatText(g,answered ? "Enter" : (row+1).ToString(),accent,20,
                        new Rectangle(r.X,r.Y,label,r.Height),true,true);
                    DiveSession.Box(g,Color.FromArgb(100,accent),r.X+label,r.Y+17,1,32);
                    ChatText(g,answered ? "Back" : chat.Answers[row],Neon.White,21,
                        new Rectangle(r.X+label+14,r.Y,r.Width-label-26,r.Height));
                }
                string hint=world.StoryHint(i), present=world.Present(i);
                if (world.PracticeFacing(i)>=0) hint="Ask for a demonstration    3   Sword    4   Magic";
                string gift=n.GiftDay==world.Life.Day ? "Thank you for the gift!" :
                    present!="" ? "G   Give one "+DiveWorld.NameOf(present) : "";
                ChatText(g,outing>=0 ? (answered ? "Your first outing together adds a heart, up to five." :
                    "Choose together. Your regular chat and its reply stay separate.") :
                    hint!="" || gift!="" ? hint+(hint!="" && gift!="" ? "\n" : "")+gift :
                    n.Memories!=0 && n.Outing>=0 && n.Outing<DiveWorld.Activities.Length ?
                    "Last time    /    "+DiveWorld.Outings[n.Outing].Answers[n.OutingReply==1 ? 1 : 0]+"\nM   Find today's gathering on the map." :
                    i>=s.Town.Length ? (n.Hearts==5 ? "Close friends on Lantern Lane." : "Chat on different days to earn hearts.")+
                    "\n"+world.VisitorTip(i) :
                    n.Hearts==5 ? "Close friends pay 1 extra coin per delivery." :
                    "Earn a heart each day you chat and on your first two deliveries.",
                    Neon.Faint,16,new Rectangle(509,553,562,60));
                g.Restore(state);
            }
            private void OpenJournal(int i)
            {
                lot = i;
                journal = true;
                messageUntil = 0;
            }

            private void TownKey(Keys key)
            {
                if (key==Keys.T) { StartChat(journal ? lot : world.Shop); return; }
                if (key==Keys.M) { OpenMap(); return; }
                if (journal)
                {
                    if (key == Keys.J) { Cancel(); return; }
                    int step = key == Keys.Up || key == Keys.W ? -1 : key == Keys.Down || key == Keys.S ? 1 : 0;
                    if (step != 0) { OpenJournal((lot + step + 5) % 5); return; }
                    if (key != Keys.Enter && key != Keys.F) return;
                    if (world.Open(lot)) world.TakeRequest(lot);
                    else if (world.Adjacent(world.S.Lots[lot]))
                    {
                        world.BuildSite(lot);
                        if (world.Open(lot)) journal = false;
                    }
                    else world.Message = "Stand beside the building to help";
                }
                else
                {
                    if (key == Keys.I) { OpenBasket(); return; }
                    if (world.Shop==2 && (key==Keys.D7 || key==Keys.NumPad7)) world.Commission();
                    else if (key == Keys.D6) world.CollectParcel(world.Shop);
                    else if (key == Keys.D5 || key == Keys.Enter || key == Keys.F) world.TakeRequest(world.Shop);
                    else if (key == Keys.D2) world.Trade(true);
                    else if (key == Keys.D1 || key == Keys.D3 || key == Keys.D4)
                        world.Trade(false, key == Keys.D1 ? 0 : key == Keys.D3 ? 1 : 2);
                    else return;
                }
                ShowMessage();
                SaveTown();
            }

            private void TownClick(int x, int y)
            {
                if (x >= 182 && x < 300 && y >= -166 && y < -128) { Cancel(); return; }
                if (x>=-60 && x<31 && y>=-166 && y< -128) { OpenMap(); return; }
                if (x < -298 || x > 298) return;
                if (journal && x < -84 && y >= -111 && y < 149) OpenJournal((y+111)/52);
                else if (x >= -67 && y >= 58 && y < 96)
                {
                    if (!world.CanChat(journal ? lot : world.Shop) || x<180) TownKey(Keys.Enter);
                    else if (x>=186) TownKey(Keys.T);
                }
                else if (!journal && x >= -67 && y >= 100 && y < 136) TownKey(Keys.D6);
                else if (!journal && world.Shop==2 && x>=-80 && y>=137 && y<171) TownKey(Keys.D7);
                else if (!journal && x < -84 && y >= -111 && y < 149)
                {
                    Keys[] rows = { Keys.D1, Keys.D3, Keys.D4, Keys.D2, Keys.I };
                    TownKey(rows[(y+111)/52]);
                }
            }

            private void TownPanel(Graphics g)
            {
                int i = journal ? lot : world.Shop;
                DiveNeighbour person = s.Town[i];
                string title = journal ? "Lantern Lane" : DiveWorld.Areas[world.Level];
                TextAt(g, title, Neon.White, -296,-168,230,43,24,false);
                PanelAt(g,Neon.Deep,-60,-166,91,38);
                TextAt(g,"M   Map",Neon.Cyan,-60,-166,91,38,17);
                TextAt(g, s.Coins + " coins", Neon.Amber, 38,-166,112,38,17);
                PanelAt(g, Neon.Deep, 182,-166,116,38);
                TextAt(g, "Esc   Close", Neon.Cyan, 182,-166,116,38);
                for (int row = 0; row < 5; row++)
                {
                    int y = -111 + 52*row;
                    string top, bottom;
                    if (journal)
                    {
                        top = DiveWorld.Areas[7+row];
                        bottom = world.StageName(row);
                        if (s.Town[row].Accepted) bottom += "   •   Deliver";
                    }
                    else if (row < 3)
                    {
                        DiveOffer offer = DiveWorld.Stockrooms[i][row];
                        top = (row == 0 ? 1 : row+2) + "    " + offer.Label;
                        bottom = offer.Price + " coins";
                        int supply=DiveWorld.FarmLine(i,row);
                        if (supply>=0) bottom+="   ·   "+world.Life.FarmStock[supply]+" in stock";
                        if (row == 2) bottom += "   •   " + (person.Done-person.Specials) + " in stock";
                    }
                    else
                    {
                        top = row == 3 ? "2    Sell " + DiveWorld.Food[s.Crop] : "I    Choose crop";
                        bottom = row == 3 ? "+3 coins" : world.Count(s.Crop) + " in bag";
                    }
                    PanelAt(g, journal && row == i ? Neon.Rule : Neon.Field,-298,y,214,48);
                    int offset=journal ? 0 : 37;
                    if (!journal) session.ItemIcon(g,row<3 ? DiveWorld.Stockrooms[i][row].Item : DiveWorld.Food[s.Crop],
                        new Rectangle(-294,y+4,40,40));
                    TextAt(g, top, Neon.White,-283+offset,y+2,188-offset,23,16,false);
                    TextAt(g, bottom, Neon.Cyan,-283+offset,y+24,188-offset,21,14,false);
                    if (journal && world.Open(row))
                    {
                        Heart(g,-165,y+9,2,Neon.Rose);
                        TextAt(g,s.Town[row].Hearts.ToString(),Neon.White,-149,y+3,21,24,15);
                    }
                    if (journal && s.Town[row].ParcelReady)
                        session.ItemIcon(g,DiveWorld.Parcels[row].Item,new Rectangle(-127,y+4,40,40));
                }
                session.Resident(g,i,-31,-36,80);
                TextAt(g,DiveWorld.NamesInTown[i],Neon.White,12,-109,96,36,21,false);
                if (world.Open(i)) TextAt(g,DiveWorld.Jobs[i],Neon.Cyan,110,-109,184,36,15,false);
                TextAt(g,(journal ? "Shop   " : "")+world.ShopBearing(i),Neon.SheetDim,12,-73,288,30,14,false);
                string line, need, reward, action;
                if (world.Open(i))
                {
                    DiveOrder request = world.Request(i);
                    line = request.Line;
                    need = DiveWorld.NameOf(request.Item) + "   " + world.Held(request.Item) + "/" + request.Count +
                        "      •      +" + world.DeliveryPay(i) + " coins";
                    reward = person.Done < 3 ? "Gift after 3 deliveries   •   " + DiveWorld.NameOf(DiveWorld.Prizes[i]) +
                        "   " + person.Done + "/3" : person.Done + " deliveries   •   Each restocks a special";
                    action = person.Accepted ? "Deliver at counter" : "Accept request";
                }
                else
                {
                    int stage = world.Stage(i);
                    line = DiveWorld.Invitations[i];
                    need = "Construction   •   " + person.Paid + "/" + DiveWorld.TotalCost(i) + " supplied";
                    if (stage < 3)
                    {
                        string part = DiveWorld.BuildingParts[stage];
                        reward = world.StageName(i) + "   •   " + world.Remaining(i) + " " + DiveWorld.NameOf(part) + " left";
                        action = "Contribute   •   " + world.Held(part) + " in bag";
                    }
                    else { reward = "Ready to move in"; action = world.StageName(i); }
                }
                TextAt(g,line,Neon.White,-68,-38,366,32);
                TextAt(g,need,Neon.Amber,-68,-6,366,30,17);
                TextAt(g,reward,Neon.SheetDim,-68,24,366,30,14);
                bool nearby=world.CanChat(i);
                int width=nearby ? 247 : 365;
                PanelAt(g,Neon.Deep,-67,58,width,38);
                TextAt(g,(journal ? "Enter    " : "5    ") + action,Neon.Cyan,-67,58,width,38,16);
                if (nearby)
                {
                    PanelAt(g,Neon.Deep,186,58,112,38);
                    TextAt(g,world.Chatted(i) ? "T   Recall" : "T   Chat",Neon.Cyan,186,58,112,38,16);
                }
                if (world.Open(i))
                {
                    DiveOffer parcel=DiveWorld.Parcels[i];
                    bool collect=!journal && person.ParcelReady;
                    PanelAt(g,collect ? Neon.Rule : Neon.Field,-67,100,365,36);
                    session.ItemIcon(g,parcel.Item,new Rectangle(-63,101,34,34));
                    string supply=collect ? "6    Collect "+parcel.Label : parcel.Label+"   ·   "+world.ParcelStatus(i);
                    TextAt(g,supply,person.ParcelReady ? Neon.White : Neon.SheetDim,-24,100,319,36,15);
                }
                string help = journal ? "↑ ↓   Select a place" : "Complete a request to stock a special";
                if (!journal && person.Outside!=0) help="Counter open for orders and deliveries";
                if (!journal && i==2) help=world.SmithOffer;
                TextAt(g,tick < messageUntil ? world.Message : help,Neon.Amber,-80,137,388,34,14);
            }
        }
    }
}
