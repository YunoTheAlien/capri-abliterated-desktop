#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        internal Bitmap FrontageSheet(string key) { return Picture(key); }

        internal void CheckResidentLooks(string output)
        {
            using (var sheet=new Bitmap(1536,120*DiveWorld.NamesInTown.Length))
            using (var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(67,76,54));
                for (int i=0;i<DiveWorld.NamesInTown.Length;i++)
                {
                    if (Picture(WalkKey(i))==null) throw new Exception("Resident directions "+i);
                    for (int face=0;face<4;face++)
                        for (int phase=0;phase<4;phase++)
                            DrawPerson(g,i,face,phase,48+96*phase+384*face,114+120*i,111);
                }
                sheet.Save(Path.Combine(output,"dive-resident-steps.png"));
            }
        }

        internal void CheckMarketArt(int index,Action fallback)
        {
            string day=PortraitKey(index),market=MarketKey(index);
            string reaction=day+"-react";
            ReleaseCard(index);
            missing.Add(reaction);
            missing.Add(day);
            missing.Add(market);
            try
            {
                if (Portrait(index)!=null) throw new Exception("Expected walking sprite");
                fallback();
                missing.Remove(day);
                Bitmap basic=Portrait(index);
                if (basic==null) throw new Exception("Expected regular portrait");
                missing.Remove(market);
                if (Portrait(index)==basic) throw new Exception("Expected night market portrait");
            }
            finally { missing.Remove(day); missing.Remove(market); missing.Remove(reaction); }
        }

        internal void CheckParty(string output)
        {
            if (World.S.Pieces.ContainsValue("courier") || World.S.Pieces.ContainsValue("barista"))
                throw new Exception("Street characters still in scenery");
            if (DiveWorld.Looks.Length!=3 || DiveWorld.Preset(DiveWorld.LegacyLook)!=0)
                throw new Exception("Unexpected traveller preset");
            using (var sheet=new Bitmap(1280,4*112))
            using (var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(44,57,79));
                for (int i=0;i<PartySheets.Length;i++)
                    for (int view=0;view<4;view++)
                        for (int pose=0;pose<4;pose++)
                        {
                            int face=(view+2)%4,x=40+80*(view*4+pose),y=105+112*i;
                            if (!DrawFrame(g,PartySheets[i],face,pose,x,y,96)) throw new Exception(PartySheets[i]);
                        }
                sheet.Save(Path.Combine(output,"dive-party.png"));
            }
            using (var sheet=new Bitmap(8*152,6*164))
            using (var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(83,108,66));
                for (int row=0;row<6;row++)
                    for (int turn=0;turn<4;turn++)
                        for (int end=0;end<2;end++)
                        {
                            bool side=(turn&1)!=0;
                            int left=152*(2*turn+end)+(side ? 44 : 12),top=164*row+(side ? 30 : 62);
                            var plot=new Rectangle(left,top,side ? 64 : 128,side ? 128 : 64);
                            if (!StreetFurniture(g,plot,turn,false,true)) throw new Exception("Public bench art");
                            int x=left+32+(side ? 0 : end*64), y=top+64+(side ? end*64 : 0), face=DiveWorld.BenchFacing(turn);
                            if (face!=new[]{2,3,2,1}[turn]) throw new Exception("Backwards public bench");
                            x+=BenchOffset(face,64);
                            if (row<3) DrawPerson(g,new[]{13,8,15}[row],face,3,x,y,96);
                            else Actor(g,row-3,face,0,x,y,96,true);
                        }
                sheet.Save(Path.Combine(output,"dive-bench-fit.png"));
            }
        }

        internal void CheckWalkingOutfits(string output)
        {
            var walker=new DiveNeighbour { Motion=6 };
            if (StepPose(walker)!=1) throw new Exception("First stride");
            walker.Stride=2;
            if (StepPose(walker)!=2) throw new Exception("Second stride");
            walker.Motion=0;
            if (StepPose(walker)!=0) throw new Exception("Standing position");
            for (int style=0;style<WalkStyles.Length;style++)
            using (var sheet=new Bitmap(16*80,16*116))
            using (var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(44,57,79));
                for (int i=0;i<DiveWorld.NamesInTown.Length;i++)
                {
                    for (int facing=0;facing<4;facing++)
                        for (int pose=0;pose<4;pose++)
                        {
                            int x=40+80*(facing*4+pose),y=112+116*i;
                            if (!DrawMotion(g,i,style,facing,pose,x,y,106))
                                throw new Exception("Walking art "+i+" "+WalkStyles[style]+" "+facing+" "+pose);
                        }
                    ReleasePicture(worn[i]);
                    worn[i]=null;
                }
                sheet.Save(Path.Combine(output,"dive-walking-"+WalkStyles[style]+".png"));
            }
        }

        internal void CheckWardrobes()
        {
            int clock=World.Life.Clock;
            for (int i=0;i<Wardrobe.Length;i++)
            {
                var speaker=World.Speaker(i);
                int chatted=speaker.ChatDay,reply=speaker.Reply;
                try
                {
                    if (Reactions[i].Length!=Wardrobe[i].Length) throw new Exception("Wardrobe mismatch "+i);
                    foreach (var group in Wardrobe[i])
                        foreach (var pose in group)
                            if (Picture(OutfitKey(i,pose))==null) throw new Exception("Missing outfit "+i+" "+pose);
                    if (Picture(PortraitKey(i)+"-react")==null || Picture(PortraitKey(i)+"-looks-react")==null)
                        throw new Exception("Missing reactions "+i);
                    int last=-1;
                    for (int day=0;day<30;day++)
                    {
                        World.Life.Clock=day*750;
                        if (OutfitIndex(i)==last) throw new Exception("Repeated outfit "+i);
                        last=OutfitIndex(i);
                        speaker.ChatDay=0;
                        int before,after;
                        Bitmap greeting=ChatPortrait(i,out before);
                        speaker.ChatDay=World.Life.Day;
                        speaker.Reply=day%2;
                        Bitmap response=ChatPortrait(i,out after);
                        if (response==null || greeting==null || (greeting==response && before==after))
                            throw new Exception("Unchanged reaction "+i+" day "+day);
                    }
                    for (int eventIndex=0;eventIndex<2;eventIndex++)
                    {
                        World.Life.Clock=(eventIndex+1)*750+DiveWorld.MarketStart;
                        int panel;
                        speaker.ChatDay=0;
                        Bitmap art=ChatPortrait(i,out panel);
                        if (panel!=eventIndex || art==null) throw new Exception("Festival art "+i);
                        speaker.ChatDay=World.Life.Day;
                        if (ChatPortrait(i,out panel)==art || panel!=eventIndex) throw new Exception("Festival reply "+i);
                    }
                }
                finally
                {
                    speaker.ChatDay=chatted;
                    speaker.Reply=reply;
                    World.Life.Clock=clock;
                    ReleaseCard(i);
                }
            }
        }

        internal void CheckPetSteps(string output)
        {
            using (var sheet=new Bitmap(1200,840))
            using (var g=Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(77,89,52));
                int[] moments={0,9,7,5};
                for (int type=0;type<3;type++)
                {
                    var animal=new DiveAnimal {Type=type,At=2219};
                    for (int direction=0;direction<4;direction++)
                    {
                        animal.From=animal.At-DiveWorld.Steps[direction];
                        animal.Left=direction==3;
                        for (int i=0;i<moments.Length;i++)
                        {
                            animal.Motion=moments[i];
                            int x=type*400+50+i*100;
                            WalkingPet(g,animal,x,60+115*direction,88,0,true);
                            if (PetPose(type,AnimalWidth(type,88),direction==0 ? 2 : direction==2 ? 1 : 0,
                                Stride[animal.Motion],animal.Left)==null) throw new Exception("Missing "+PetSheets[type]);
                        }
                    }
                    AnimalPreview(g,type,0,155+400*type,525,88);
                    Actor(g,0,2,0,275+400*type,613,110);
                    AnimalPreview(g,type,0,168+400*type,705,64);
                    Actor(g,0,2,0,270+400*type,769,80);
                }
                sheet.Save(Path.Combine(output,"dive-pet-steps.png"));
            }
        }

        internal void CheckOfficeSeats(string output)
        {
            World.Life.Follow=false;
            World.Visit(181719);
            if (World.CanFit(181319,DiveWorld.OfficeChair,1,181319))
                throw new Exception("Turned chair blocks the desk");
            int chair=181521;
            if (!World.Relocate(181319,chair,DiveWorld.OfficeChair,0))
                throw new Exception("Move chair into open floor "+World.Message);
            using(var result=new Bitmap(4*256,2*288))
            using(var g=Graphics.FromImage(result))
            {
                for(int face=0;face<4;face++)
                {
                    if (face!=0 && !World.Relocate(chair,chair,DiveWorld.OfficeChair,face))
                        throw new Exception("Chair turn "+face+" "+World.Message);
                    World.Visit(chair+100);
                    using (var sprite=new Bitmap(64,64))
                    using (var expected=new Bitmap(64,64))
                    using (var actual=Graphics.FromImage(sprite))
                    using (var upright=Graphics.FromImage(expected))
                    {
                        var tile=new Rectangle(0,0,64,64);
                        RoomPiece(actual,chair,DiveWorld.OfficeChair,tile,face);
                        OfficeSeat(upright,tile,face);
                        if (sprite.GetPixel(32,26).A<128) throw new Exception("Missing office seat");
                        for (int y=0;y<64;y++)
                            for (int x=0;x<64;x++)
                                if (sprite.GetPixel(x,y)!=expected.GetPixel(x,y)) throw new Exception("Rotated office sprite "+face);
                    }
                    for(int row=0;row<2;row++)
                    {
                        if (row==1)
                        {
                            World.Use(chair);
                            if (World.Seated!=chair || World.S.Facing!=face) throw new Exception("Office seat direction");
                        }
                        var state=g.Save();
                        g.SetClip(new Rectangle(face*256,row*288,256,288));
                        Scene(g,new Point(face*256+128-21*104-52,row*288+120-15*104),104,120,false);
                        g.Restore(state);
                    }
                    World.Use(chair);
                }
                result.Save(Path.Combine(output,"dive-office-turns.png"));
            }
            const int table=916;
            using(var views=new Bitmap(1280,384))
            using(var g=Graphics.FromImage(views))
            {
                int[] approaches={1116,915,816,918};
                for(int face=0;face<4;face++)
                {
                    int stand=approaches[face];
                    World.Visit(stand);
                    World.Use(table);
                    if (World.S.Facing!=face || World.Seated==0 || World.At(World.Seated)!=table)
                        throw new Exception("Dining chair direction "+face+" from "+stand);
                    var state=g.Save();
                    g.SetClip(new Rectangle(320*face,0,320,384));
                    Scene(g,new Point(320*face+160-17*104,192-10*104),104,120,false);
                    g.Restore(state);
                    World.Use(table);
                    if (World.S.Player!=stand || World.Seated!=0) throw new Exception("Dining stand-up");
                }
                views.Save(Path.Combine(output,"dive-dining-turns.png"));
            }
        }

        internal void CheckHarbour(string output)
        {
            var s=World.S;
            var life=World.Life;
            if (DiveWorld.Jobs.Length!=DiveWorld.NamesInTown.Length) throw new Exception("Missing profession");
            life.Follow=true;
            life.Clock=209;
            life.MeetDay=0;
            life.BreakAt=0;
            life.DateSlot=1; life.Host=1; life.Invitee=2;
            life.HarvestDay=life.Day;
            life.FarmStock[1]=2;
            World.Speaker(5).CatchDay=0;
            World.Visit(DiveWorld.Docks[1]+100);
            if (!World.Crossing || World.FishingDock>=0) throw new Exception("South pier travel");
            World.Use(World.Nearby());
            if (!World.Together || World.Level!=DiveWorld.Harbour || World.CanBuild ||
                World.Free(DiveWorld.Jetty+2) || !World.Free(DiveWorld.Jetty)) throw new Exception("Beach arrival");
            World.Visit(DiveWorld.Jetty+1);
            World.Fish();
            if (World.CastTicks==0 || s.Facing!=3) throw new Exception("Sea rod");
            World.CastTicks=World.Bite;
            int meals=s.Meals;
            World.Fish();
            if (s.Meals!=meals+1) throw new Exception("Sea catch");
            for (int j=0;j<190;j++)
            {
                for (int frame=0;frame<DiveWorld.DayTick;frame++) World.AnimateLife();
                World.TownStep();
            }
            if (Picture("coast")==null || Picture("ferry")==null) throw new Exception("Missing coast art");
            using(var frame=new Bitmap(1440,960))
            using(var g=Graphics.FromImage(frame))
            {
                Scene(g,new Point(-48,-48),48,120,false);
                frame.Save(Path.Combine(output,"dive-tidebell.png"));
            }
            if (World.SpeakerAt(DiveWorld.Jetty-300)!=5 || World.SpeakerAt(DiveWorld.Jetty-199)!=8 ||
                life.FarmStock[1]!=3) throw new Exception("Harbour shifts "+World.Speaker(5).Outside+" "+World.Speaker(8).Outside+" "+life.FarmStock[1]);
            World.Visit(DiveWorld.Jetty-200);
            if (!World.CanChat(5)) throw new Exception("Chat at work");
            if (World.AskToday(5)=="" || World.AskToday(11)!="" || World.WorkOffer(12)!="")
                throw new Exception("Ask only the nearby speaker");
            World.Visit(DiveWorld.Jetty-99);
            s.Facing=1;
            if (!World.Boarding) throw new Exception("Ferry board");
            World.Use(World.Nearby());
            if (s.Player!=DiveWorld.Docks[1]+1) throw new Exception("Ferry landing");
            World.Visit(DiveWorld.Docks[1]+101);
            World.Use(World.Nearby());
            if (s.Player!=DiveWorld.Trail+1) throw new Exception("Second lane");
            World.Visit(DiveWorld.Trail);
            if (!World.Move(0) || World.Level!=3 || !World.Together || World.FishingDock!=1)
                throw new Exception("Return trail");
            foreach (int p in World.Occupied.Keys)
                if (DiveWorld.Z(p)==3 && DiveWorld.X(p)>60 && DiveWorld.OnStreet(p))
                    throw new Exception("Obstructed east road "+World.Kind(p)+" "+p);
            foreach (int z in new[]{DiveWorld.TownHall,DiveWorld.Joinery,DiveWorld.OrchardKitchen})
            {
                int step=s.Travel[DiveWorld.Cell(z,20,18)];
                World.Visit(step);
                if (!World.Free(step) || !World.Move(0) || World.Level!=z || !World.CanBuild)
                    throw new Exception("East entry "+z);
                using(var frame=new Bitmap(648,648))
                using(var g=Graphics.FromImage(frame))
                {
                    Scene(g,new Point(-16*72,-10*72),72,120,false);
                    frame.Save(Path.Combine(output,"dive-east-"+z+".png"));
                }
                if (!World.Move(2) || s.Player!=step) throw new Exception("East threshold "+z);
            }
            World.Visit(31969);
            using(var frame=new Bitmap(1200,2688))
            using(var g=Graphics.FromImage(frame))
            {
                Scene(g,new Point(-60*48,-48),48,120,false);
                frame.Save(Path.Combine(output,"dive-green.png"));
            }
            foreach (int p in new[]{31165,30975,32877,171415})
            {
                World.Visit(p);
                if (World.Level==DiveWorld.Harbour) s.Facing=1;
                using(var frame=new Bitmap(1040,672))
                using(var g=Graphics.FromImage(frame))
                {
                    int x=DiveWorld.X(p),y=DiveWorld.Y(p);
                    Scene(g,new Point(480-80*x,416-80*y),80,160,false);
                    frame.Save(Path.Combine(output,"dive-post-"+p+".png"));
                }
            }
            const int tap=DiveWorld.BrewStand;
            life.BrewCups=0;
            World.Give("fresh herbs",1);
            int herbs=World.Held("fresh herbs");
            World.Use(tap);
            if (life.BrewCups!=0) throw new Exception("Remote brewing");
            World.Visit(tap+100);
            s.Facing=0;
            if (World.Nearby()!=tap || World.TapAction!="Brew") throw new Exception("Kitchen tap access");
            World.Use(tap);
            World.Use(tap);
            if (life.BrewCups!=3 || World.Held("fresh herbs")!=herbs-1 || World.TapAction!="Check")
                throw new Exception("Herb batch started twice");
            life.Clock+=50;
            s.Health=10;
            World.Use(tap);
            if (life.BrewCups!=3 || World.TapAction!="Drink") throw new Exception("Wasted full health drink");
            s.Health=1;
            for(int i=0;i<3;i++) World.Use(tap);
            if (s.Health!=10 || life.BrewCups!=0 || World.TapAction!="Brew") throw new Exception("Finite drinks");
        }

        internal void CheckBreak(string output)
        {
            var s=World.S;
            var life=World.Life;
            if (!World.Open(1)) throw new Exception("Test needs a furnished tea house");
            life.Follow=false;
            life.FarmStock[1]=4;
            life.MeetWho=5;
            life.MeetDay=life.Day+1;
            life.Clock=life.Day*750+99;
            life.HarvestDay=life.Day;
            World.Visit(81520);
            foreach(var v in s.Visitors) { v.Stress=4; v.LastMeet=life.Clock/250; }
            Action step=delegate {
                for (int frame=0;frame<DiveWorld.DayTick;frame++) World.AnimateLife();
                World.TownStep();
            };
            step();
            int host=life.BreakHost,friend=life.BreakFriend,table=life.BreakAt;
            if (host==friend || host==0 || friend==0 || DiveWorld.Z(table)!=8 ||
                World.Kind(table)!=DiveWorld.TeaTable || World.OnBreak(World.GuestIndex))
                throw new Exception("Free pair and table "+table+" "+host+" "+friend);
            var a=s.Visitors[host];
            var b=s.Visitors[friend];
            int before=0;
            if (a.Friends!=null) a.Friends.TryGetValue(friend,out before);
            for (int t=0;t<230 && life.SharedDay!=life.Day;t++) step();
            if (life.SharedDay!=life.Day || !life.Lunch || life.FarmStock[1]!=3 ||
                a.Outside!=table || b.Outside!=table+1 || a.Stress!=2 || b.Stress!=2 ||
                a.Friends[friend]!=Math.Min(10,before+1) || World.SpeakerAt(table)!=s.Town.Length+host)
                throw new Exception("Lunch at "+table+" from "+a.Outside+" and "+b.Outside+" time "+life.Clock%750);
            using(var frame=new Bitmap(864,624))
            using(var g=Graphics.FromImage(frame))
            {
                Scene(g,new Point(432-20*82,312-15*82),82,120,false);
                frame.Save(Path.Combine(output,"dive-lunch.png"));
            }
            World.Visit(table-100);
            int i=host+s.Town.Length,meals=s.Meals;
            if (!World.CanChat(i) || !World.Answer(i,0) || !World.JoinOuting(i,9,0) ||
                World.JoinOuting(i,9,0) || s.Meals!=meals+1 || life.FarmStock[1]!=2)
                throw new Exception("Seat conversation and shared lunch");
            World.Visit(table-99);
            i=friend+s.Town.Length;
            if (!World.Answer(i,0) || !World.JoinOuting(i,9,1) || s.Meals!=meals+1 || life.FarmStock[1]!=2)
                throw new Exception("Decline lunch");
            World.Visit(81520);
            while(life.Clock%750<440) step();
            if (life.BreakAt!=0 || DiveWorld.Z(a.Outside)!=3 || DiveWorld.Z(b.Outside)!=3 || life.FarmStock[1]!=2)
                throw new Exception("Return from lunch");
            life.Clock=life.Day*750+175;
            life.BreakDay=life.Day;
            life.HarvestDay=life.Day;
            life.BreakAt=DiveWorld.Docks[1];
            life.TogetherSince=0;
            life.Lunch=false;
            World.Visit(35032);
            while (life.Clock%750<330) step();
            if (life.SharedDay!=life.Day || life.FarmStock[1]!=3 ||
                DiveWorld.Dock(DiveWorld.X(a.Outside),DiveWorld.Y(a.Outside))!=1 ||
                DiveWorld.Dock(DiveWorld.X(b.Outside),DiveWorld.Y(b.Outside))!=1 || a.Outside==b.Outside)
                throw new Exception("Pier trip and delivery "+a.Outside+" "+b.Outside);
            using(var frame=new Bitmap(896,576))
            using(var g=Graphics.FromImage(frame))
            {
                Scene(g,new Point(-1792,-3008),64,120,false);
                frame.Save(Path.Combine(output,"dive-south-pier.png"));
            }
        }

        internal void CheckLantern(string output)
        {
            var s=World.S;
            World.Life.Follow=false;
            Action<int> find=delegate(int i) {
                int p=World.Speaker(i).Outside;
                foreach(int d in DiveWorld.Steps)
                    if (World.Free(p+d) && World.Passage(p,p+d))
                    {
                        World.Visit(p+d);
                        if (World.CanChat(i)) return;
                    }
                throw new Exception("Could not meet "+i);
            };
            World.Life.Clock=3*750;
            World.Life.FarmStock[0]=0;
            s.Coins=8;
            World.Visit(71419);
            World.Use(71319);
            int cash=s.Coins;
            if (cash<2 || World.Shop!=0) throw new Exception("Grocer counter");
            World.Trade(false);
            if (s.Coins!=cash) throw new Exception("Charged for empty shelf");
            World.Grow(DiveWorld.Now+180);
            World.CollectFarmDelivery();
            World.CollectFarmDelivery();
            if (World.Life.FarmStock[0]!=1) throw new Exception("Garden delivery");
            World.Trade(false);
            if (World.Life.FarmStock[0]!=0 || s.Coins!=cash-2) throw new Exception("Garden stock");
            World.Shop=-1;
            World.VisitLane(true);
            find(5);
            var cherry=World.Speaker(5);
            cherry.Chats=2; cherry.ChatDay=2;
            World.Give("lamp",1);
            int lamps=World.Held("lamp");
            if (!World.GivePresent(5) || World.GivePresent(5) || World.Held("lamp")!=lamps-1)
                throw new Exception("Gift inventory");
            if (!World.Answer(5,1) || cherry.Project!=0 || World.Answer(5,0))
                throw new Exception("Declined invitation");
            World.Life.Clock+=750;
            find(5);
            if (!World.Answer(5,0) || cherry.Project!=1) throw new Exception("Lantern request");
            string request=World.Conversation(5).Question;
            find(13);
            if (!World.Answer(13,0) || cherry.Project!=2 || World.Conversation(5).Question!=request)
                throw new Exception("Luna's willow frame");
            World.Life.Clock+=750;
            find(5);
            if (!World.Answer(5,1) || cherry.Project!=3 || cherry.Pattern!=1)
                throw new Exception("Lantern pattern");
            World.Visit(32925);
            if (World.ReleaseLanterns()!=0) throw new Exception("Early lantern release");
            World.Life.Clock=6*750+DiveWorld.MarketStart;
            World.LifeStep();
            if (cherry.Project!=4 || World.ReleaseLanterns()!=0) throw new Exception("Lantern release");
            using (var frame=new Bitmap(960,544))
            using (Graphics g=Graphics.FromImage(frame))
            {
                Scene(g,new Point(480-25*52,416-29*52),52,120,false);
                frame.Save(Path.Combine(output,"dive-lantern-release.png"));
            }
            World.Life.Clock+=750;
            find(5);
            int meals=s.Meals;
            if (!World.Greeting(5).Contains("curling wave") || !World.Answer(5,0) ||
                World.Answer(5,0) || s.Meals!=meals+1) throw new Exception("Lantern callback");
            if (!World.Open(2))
            {
                World.Visit(World.ShopStep(2));
                World.Give("rocks",3); World.Give("planks",4); World.Give("iron_ingot",1);
                for(int step=0;step<4 && !World.Open(2);step++) World.BuildSite(2);
            }
            World.Visit(91419);
            World.Give("planks",2); World.Give("iron_ingot",2); World.Give("gear",1);
            for(int step=0;step<3 && !World.RiverRod;step++) World.Commission();
            if (!World.RiverRod || World.Kind(91517)!=DiveWorld.Desk || World.Kind(91518)!=DiveWorld.OfficeChair)
                throw new Exception("Smithy fitting and rod");
            World.Save();
            find(5);
            if (!World.Invite(5,0) || World.Invite(5,1)) throw new Exception("Double booking");
            World.Life.Clock=(World.Life.MeetDay-1)*750+314;
            World.Visit(2120);
            World.Speaker(5).Outside=0;
            for(int n=0;n<70;n++) World.TownStep();
            if (!World.BookedNow(5) || World.GuestIndex!=5) throw new Exception("Tea appointment");
            World.Life.Clock+=750;
            World.Life.MeetDay=World.Life.Day;
            World.Life.MeetKind=1;
            World.Visit(DiveWorld.Docks[0]+1);
            for (int step=0;step<90;step++)
            {
                foreach (var walker in s.Visitors) walker.Motion=0;
                World.TownStep();
                if (World.OutingFor(5)==8) break;
            }
            if (World.OutingFor(5)!=8) throw new Exception("Fishing appointment at "+World.Speaker(5).Outside);
            find(5);
            if (!World.Answer(5,0) || !World.JoinOuting(5,8,1)) throw new Exception("Fishing choice");
            World.Visit(DiveWorld.Docks[0]+1);
            int stock=World.Life.FarmStock[1];
            World.Fish();
            World.CastTicks=World.Bite;
            World.Fish();
            if (World.Life.FarmStock[1]!=stock+1) throw new Exception("Shared catch");
            int time=World.Life.Clock;
            World.HouseholdStep();
            if (time!=World.Life.Clock || DiveWorld.TownTime(375)!="15:00" || DiveWorld.TownTime(750)!="06:00")
                throw new Exception("Independent town time");
        }

        internal void CheckAttackFrames(string output)
        {
            World.Visit(42121);
            // Keep the pose proofs independent of their prop layer. All
            // carried items in the viewer use the same two blank holds.
            for(int face=0;face<4;face++)
            {
                const int tile=168,cell=48;
                int[] props={0,1,4,5,7,8,9,10};
                using(var sheet=new Bitmap(tile*4,tile*props.Length))
                using(var g=Graphics.FromImage(sheet))
                {
                    for(int row=0;row<props.Length;row++)
                        for(int f=0;f<4;f++)
                        {
                            int phase=f==3 ? 2 : f%2;
                            var grip=CarryGrip(f*tile+84,row*tile+120,cell,face,phase,props[row]<8 ? Hold.Single : Hold.Both);
                            CarryPart(g,props[row],grip,cell,face,phase);
                        }
                    sheet.Save(Path.Combine(output,"dive-props-"+face+".png"));
                }
                for(int hands=1;hands<=2;hands++)
                    using(var sheet=new Bitmap(tile*4,tile*(PartySheets.Length+DiveWorld.NamesInTown.Length)))
                    using(var g=Graphics.FromImage(sheet))
                    {
                        for(int actor=0;actor<PartySheets.Length+DiveWorld.NamesInTown.Length;actor++)
                            for(int f=0;f<4;f++)
                                Carry(g,actor,f*tile+84,actor*tile+120,cell,face,f==3 ? 2 : f%2,(Hold)hands);
                        sheet.Save(Path.Combine(output,"dive-hold-"+hands+"-"+face+".png"));
                    }
            }
            for(int weapon=0;weapon<2;weapon++)
                for(int face=0;face<4;face++)
                {
                    const int w=168,h=168,cell=48,frames=12;
                    using (var sheet=new Bitmap(w*frames,h*(PartySheets.Length+DiveWorld.NamesInTown.Length)))
                    using (var g=Graphics.FromImage(sheet))
                    {
                        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        for(int actor=0;actor<PartySheets.Length+DiveWorld.NamesInTown.Length;actor++)
                        {
                            int y=h*actor+h/2+cell*3/4;
                            for(int f=0;f<frames;f++)
                            {
                                int x=w*f+w/2;
                                g.SetClip(new Rectangle(w*f,h*actor,w,h));
                                Attack(g,actor,x,y,cell,face,weapon,(float)f/frames,0);
                                bool drawn=false;
                                for(int dx=-cell/4;dx<=cell/4;dx+=3)
                                    if (sheet.GetPixel(x+dx,y-cell).A>0) { drawn=true; break; }
                                if (!drawn) throw new Exception("Attack body missing "+actor+"/"+face+"/"+f);
                            }
                        }
                        sheet.Save(Path.Combine(output,"dive-attack-"+weapon+"-"+face+".png"));
                    }
                }
        }

        internal void CheckLeaps(string output)
        {
            CheckAttackFrames(output);
            World.Life.Follow=false;
            World.Visit(42121);
            var save=World.S;
            save.Monsters.Clear();
            int origin=0;
            for(int p=41010;p<42435 && origin==0;p++)
            {
                if (!World.Free(p)) continue;
                bool clear=true;
                foreach (int d in DiveWorld.Steps) if (!World.Free(p+d)) clear=false;
                if (clear) origin=p;
            }
            if (origin==0) throw new Exception("No clear square for strike test");
            World.Visit(origin);
            for(int weapon=0;weapon<2;weapon++)
                for(int face=0;face<4;face++)
                {
                    save.Relic=weapon;
                    save.Facing=face;
                    foreach (int d in DiveWorld.Steps) save.Monsters[origin+d]=3;
                    World.Swing=0;
                    World.Strike();
                    for(int side=0;side<4;side++)
                        if (save.Monsters[origin+DiveWorld.Steps[side]]!=(face==side ? 2 : 3))
                            throw new Exception("Forward strike "+weapon+" facing "+face);
                }
            World.Swing=0;
            save.Relic=0;
            save.Monsters.Clear();
            save.Monsters[origin+1]=3;
            World.Chase();
            if (World.Hops[origin+1].Windup<32) throw new Exception("Short warning");
            save.Player=origin-1;
            save.Health=10;
            for(int frame=0;frame<44;frame++) World.Chase();
            if (save.Health!=10) throw new Exception("Hit after sidestep");
            foreach (int start in new[]{42121,51519,61327})
            {
                World.Visit(start);
                World.Hurt=0;
                World.S.Health=10;
                World.S.Monsters.Clear();
                int at=start==42121 ? 42020 : start==51519 ? 51520 : 61326;
                World.S.Monsters[at]=World.Level-2;
                World.Chase();
                var jump=World.Hops[at];
                if (!jump.Attack || jump.Target!=start) throw new Exception("Missing cave warning");
                using (var frame=new Bitmap(800,480))
                using (Graphics canvas=Graphics.FromImage(frame))
                {
                    Point camera=new Point(356-DiveWorld.X(start)*88,196-DiveWorld.Y(start)*88);
                    for (int i=1;i<=jump.Windup+DiveWorld.Hop.Flight+3;i++)
                    {
                        World.Chase();
                        if (i<jump.Windup+DiveWorld.Hop.Flight && World.S.Health!=10)
                            throw new Exception("Early cave damage");
                        if (i!=8 && i!=jump.Windup+4 && i!=jump.Windup+DiveWorld.Hop.Flight+3) continue;
                        World.LifeFraction=.5f;
                        canvas.Clear(Neon.Ground);
                        Scene(canvas,camera,88,i,false);
                        string phase=i==8 ? "warn" : i==jump.Windup+4 ? "leap" : "recover";
                        frame.Save(Path.Combine(output,"dive-"+phase+"-"+World.Level+".png"));
                    }
                }
                if (World.S.Health!=8 || !World.S.Monsters.ContainsKey(at))
                    throw new Exception("Cave impact or recovery");
            }
        }

        internal void CheckDoorTrips(string output)
        {
            using (var frame=new Bitmap(960,544))
            using (Graphics g=Graphics.FromImage(frame))
            {
                Action draw=delegate {
                    int p=World.S.Player;
                    Scene(g,new Point(436-88*DiveWorld.X(p),272-88*DiveWorld.Y(p)),88,120,false);
                };
                World.Visit(2120);
                draw();
                frame.Save(Path.Combine(output,"dive-garden-gate.png"));
                Bitmap home=ground;
                PrepareDestination();
                if (preparing!=null) preparing.Wait();
                FinishPreparation();
                if (!World.Move(2)) throw new Exception("Garden gate");
                draw();
                Bitmap street=ground;
                if (!World.Move(0)) throw new Exception("Home doorstep");
                draw();
                if (ground!=home || !World.Move(2)) throw new Exception("Rebuilt house");
                World.Visit(World.ShopStep(0));
                if (!World.Move(0)) throw new Exception("Market doorstep");
                draw();
                frame.Save(Path.Combine(output,"dive-market-door.png"));
                Bitmap shop=ground;
                var timer=System.Diagnostics.Stopwatch.StartNew();
                for (int i=0;i<5;i++)
                {
                    if (!World.Move(2)) throw new Exception("Market exit");
                    draw();
                    if (ground!=street || !World.Move(0)) throw new Exception("Rebuilt town");
                    draw();
                    if (ground!=shop || parked.Count>2) throw new Exception("Rebuilt shop or unbounded map cache");
                }
                timer.Stop();
                File.WriteAllText(Path.Combine(output,"dive-doors.txt"),timer.ElapsedMilliseconds+" ms for ten warm market crossings at 88 px");
            }
        }

        private void CheckGardenKit(string output)
        {
            Bitmap art=Picture("garden-kit"),backdrop=terrain,layer=ground;
            if (art==null || art.Width!=1024 || art.Height!=1536 || art.GetPixel(1,1).A>8)
                throw new Exception("Missing or opaque garden sheet");
            if (FlowerSpot(SackBackup,0) || !FlowerSpot(SackSpot,0) || !FlowerSpot(CanSpot,0) ||
                !FlowerSpot(BasketSpot,0)) throw new Exception("Starter bed decorations");
            var origin=new Point(-8*Unit,-17*Unit);
            using (var image=new Bitmap(12*Unit,6*Unit))
            using (Graphics g=Graphics.FromImage(image))
            {
                for (int season=0;season<4;season++)
                {
                    World.Life.Clock=season*1500+20;
                    Scene(g,origin,Unit,0,false);
                    image.Save(Path.Combine(output,"dive-bedside-"+season+".png"));
                }
                foreach (int at in new[]{BasketSpot,CanSpot,SackSpot})
                {
                    World.S.Floors.Add(at,"wood-planks");
                    World.Revision++;
                    try
                    {
                        Scene(g,origin,Unit,0,true);
                        if (stamps.ContainsKey(-10000-at)) throw new Exception("Garden item over floor");
                        if (stamps.ContainsKey(-10000-SackBackup)!=(at==SackSpot))
                            throw new Exception("Garden sacks did not follow the clear side of the plot");
                    }
                    finally { World.S.Floors.Remove(at); World.Revision++; }
                    Scene(g,origin,Unit,0,true);
                    if (!stamps.ContainsKey(-10000-at) || stamps.ContainsKey(-10000-SackBackup) ||
                        terrain!=backdrop || ground!=layer)
                        throw new Exception("Garden edit lost item or rebuilt terrain");
                }
            }
        }

        internal void CheckSeasonViews(string output)
        {
            for (int y=1;y<=56;y++)
                for (int x=1;x<=60;x++)
                {
                    int at=y*100+x;
                    foreach (byte[] forms in LocalBrush)
                        if (forms[at]==forms[at-1] || forms[at]==forms[at-100])
                            throw new Exception("Neighbouring tree brush squares repeated a silhouette");
                    int kind=LocalTree(DiveWorld.Cell(3,x,y));
                    if (LocalTree(DiveWorld.Cell(0,x,y))<4 ||
                        (y<31 ? kind<4 : kind!=DiveWorld.Forest(x,y)))
                        throw new Exception("A forest species escaped its region");
                }
            if (CaveFaceHeight!=98) throw new Exception("Cave wall height changed");
            int clock=World.Life.Clock;
            using (var sheet=new Bitmap(1100,760))
            using (Graphics g=Graphics.FromImage(sheet))
            {
                int[] sites={1205,33510,34925,33545,34952};
                g.Clear(Color.FromArgb(32,42,39));
                for (int i=0;i<4;i++)
                {
                    World.Life.Clock=i*1500+20;
                    for (int j=0;j<sites.Length;j++)
                    {
                        int left=j*220,top=i*190;
                        var clip=g.Save();
                        g.SetClip(new Rectangle(left,top,220,190));
                        for (int k=0;k<3;k++)
                            TreeWall(g,sites[j]+k,new Rectangle(left+20+k*60,top+120,60,60),false);
                        g.Restore(clip);
                        Label(g,(j==0 ? World.SeasonName+" garden" : DiveWorld.ForestNames[j-1]),Color.White,left,top+161,220,27);
                    }
                }
                sheet.Save(Path.Combine(output,"dive-local-trees.png"));
            }
            using (var rows=new Bitmap(1120,420))
            using (Graphics g=Graphics.FromImage(rows))
            {
                g.Clear(Color.FromArgb(32,42,39));
                for (int row=0;row<2;row++)
                {
                    World.Life.Clock=row*4500+20;
                    int forms=0;
                    for (int y=42;y<=55;y++)
                        for (int x=36;x<60;x++)
                            forms|=1<<CrownForm(3,y*100+x);
                    if (forms!=(row==0 ? 1023 : 255)) throw new Exception("Missing tree wall silhouette");
                    var visible=new HashSet<int>();
                    for (int k=0;k<16;k++)
                    {
                        int at=34936+k;
                        visible.Add(CrownForm(3,at));
                        TreeWall(g,at,new Rectangle(48+k*64,144+row*210,64,64),false);
                    }
                    if (visible.Count<(row==0 ? 8 : 7)) throw new Exception("Too few shapes in a long tree wall");
                }
                rows.Save(Path.Combine(output,"dive-crown-rows.png"));
            }
            Bitmap backdrop=terrain, layer=ground;
            CheckGardenKit(output);
            using (var image=new Bitmap(640,320))
            using (Graphics g=Graphics.FromImage(image))
            {
                for (int i=0;i<4;i++)
                {
                    World.Life.Clock=i*1500+20;
                    Scene(g,new Point(-8*Unit,-17*Unit),Unit,0,true);
                    if (terrain!=backdrop || ground!=layer || houseScale.Season!=i || seasonDrawn!=i)
                        throw new Exception("Changing seasons rebuilt the house terrain or left a stale compact view");
                    image.Save(Path.Combine(output,"dive-compact-garden-"+i+".png"));
                }
            }
            World.Life.Clock=clock;
            using (var image=new Bitmap(640,320))
            using (Graphics g=Graphics.FromImage(image))
            {
                g.Clear(Color.FromArgb(64,77,46));
                for (int i=0;i<4;i++)
                {
                    World.Life.Clock=i*1500+20;
                    int x=160*i;
                    StreetProp(g,DiveWorld.Cherry,"cherry",new Rectangle(x+40,96,80,80),i);
                    Rectangle box=(i&1)==0 ? new Rectangle(x+16,221,128,64) : new Rectangle(x+48,187,64,128);
                    g.DrawRectangle(Pens.Wheat,box);
                    if (!StreetProp(g,31718,"roses",box,i)) throw new Exception("Missing planter view");
                }
                image.Save(Path.Combine(output,"dive-season-props.png"));
                World.Life.Clock=20;
                g.Clear(Color.FromArgb(66,81,43));
                for (int i=0;i<4;i++)
                    StreetProp(g,DiveWorld.Cherry+2*i,"cherry",new Rectangle(40+160*i,134,80,80),0);
                image.Save(Path.Combine(output,"dive-cherry-sites.png"));
            }
            World.Life.Clock=clock;
        }

        internal void CheckHouseWalk()
        {
            // Use the reopened copy in memory without replacing the save under test.
            World.S.Look=-1;
            World.Life.Follow=false;
            int clock=World.Life.Clock;
            AdvanceHouse(0);
            World.S.Her=1419;
            World.PreviousHer=1418;
            World.HerMotion=World.HerSpan=10;
            AdvanceHouse(450);
            if (World.Life.Clock!=clock+1 || HerShift(80)!=new Point(-44,0))
                throw new Exception("House skipped the middle of a step");
            using (var image=new Bitmap(558,312))
            using (Graphics g=Graphics.FromImage(image))
            {
                Rectangle room=RoomView(true);
                PointF offset=PointF.Empty;
                foreach (float zoom in new[]{1f,4f})
                {
                    int cell=(int)(zoom*Math.Min(558f/room.Width,312f/room.Height));
                    PaintCompact(g,image.Size,zoom,ref offset,true,0);
                    if (offset.X+(19-room.X)*cell+cell/2+HerShift(cell).X!=279 ||
                        offset.Y+(14-room.Y)*cell+cell/2!=156)
                        throw new Exception("Follow pin missed the walking position");
                }
                Scene(g,Point.Empty,32,0,false);
                if (playScale.Blocks.Count==0 || houseScale.Blocks.Count==0)
                    throw new Exception("House and Dive displaced each other's terrain");
                using (var edit=new Region(new Rectangle(2,2,8,8)))
                {
                    int blocks=playScale.Blocks.Count;
                    ClearScale(edit);
                    if (playScale.Blocks.Count>=blocks || playScale.Blocks.Count==0)
                        throw new Exception("Wide zoom edit invalidation");
                }
            }
            AdvanceHouse(999);
            if (World.Life.Clock!=clock+1 || HerShift(80)!=Point.Empty) throw new Exception("House step timing");
            AdvanceHouse(1000);
            AdvanceHouse(60000);
            if (World.Life.Clock!=clock+3) throw new Exception("House replayed hidden time");
        }
    }

    internal sealed partial class Companion
    {
        // Neoni's pictures laid again when her data folder lost them, never over one of hers; a door's deleted art stays
        // deleted; and her house's plan drawn on her painted house, not the bare floor of her walk boxes.
        private void SmokeNeoniHouse(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-house");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try
            {
                Mods.Stock(fresh);
                string art = Path.Combine(Mods.DoorFolder(fresh, "neoni"), "art");
                if (!File.Exists(Path.Combine(art, "house.jpg"))) { checks.Add("LIMIT Neoni's house: this build doesn't carry her pictures"); return; }
                using (var tops=new Bitmap(Path.Combine(art,"dive-tabletop.png")))
                {
                    if (tops.Size!=new Size(1254,1254)) wrong.Add("Invalid tabletop sheet size");
                    else for (int i=0;i<16;i++)
                    {
                        int x=i%4*314+157, y=i/4*314+157;
                        if (tops.GetPixel(x,y).A<180 || tops.GetPixel(x,i/4*303).A>20)
                            wrong.Add("Missing or merged tabletop view "+i);
                    }
                }
                using (var kitchen=new Bitmap(Path.Combine(art,"dive-kitchen-tops.png")))
                {
                    if (kitchen.Size!=new Size(1024,1536)) wrong.Add("Invalid kitchen sheet size");
                    else for (int i=0;i<24;i++)
                    {
                        int x=i%4*256, y=i/4*256;
                        if (kitchen.GetPixel(x+128,y+128).A<180 || kitchen.GetPixel(x+128,y).A>20 ||
                            kitchen.GetPixel(x,y).A>20) wrong.Add("Missing or merged kitchen view "+i);
                    }
                }
                using (var decor=new Bitmap(Path.Combine(art,"dive-wall-decor.png")))
                {
                    if (decor.Size!=new Size(1536,1024)) wrong.Add("Invalid wall decoration sheet size");
                    else
                    {
                        foreach (int x in new[]{256,768,1280})
                            if (decor.GetPixel(x,256).A<200 || decor.GetPixel(x,665).A<200 ||
                                decor.GetPixel(x,512).A>10) wrong.Add("Missing or merged wall decoration");
                    }
                }
                using (var artSheet=new Bitmap(Path.Combine(art,"dive-outings.png")))
                {
                    if (artSheet.Size!=new Size(1254,1254)) wrong.Add("Invalid outing sheet size");
                    else
                    {
                        foreach (int x in new[]{313,940})
                            if (artSheet.GetPixel(x,313).A<200 || artSheet.GetPixel(x,940).A<200 ||
                                artSheet.GetPixel(x,627).A>10 || artSheet.GetPixel(627,x).A>10)
                                wrong.Add("Missing or merged outing artwork");
                    }
                }
                using (var props=new Bitmap(Path.Combine(art,"dive-gatherings.png")))
                {
                    if (props.Size!=new Size(1536,1024)) wrong.Add("Invalid gathering sheet size");
                    else
                    {
                        foreach (int x in new[]{256,768,1280})
                            if (props.GetPixel(x,256).A<200 || props.GetPixel(x,810).A<200 ||
                                props.GetPixel(x,575).A>10) wrong.Add("Missing or opaque gathering cutouts");
                        foreach (int x in new[]{512,1024})
                            if (props.GetPixel(x,300).A>10 || props.GetPixel(x,800).A>10)
                                wrong.Add("Gathering cutouts touch across columns");
                    }
                }
                using (var cliff=new Bitmap(Path.Combine(art,"dive-crag.png")))
                    if (cliff.Size!=new Size(1536,1024) || cliff.GetPixel(0,0).A!=255) wrong.Add("Invalid mine cliff texture");
                foreach (string sheet in new[] {"verge","machiya","valley","garden","vegetables","trades","crossings","renovation","banks","rooftops","waterworks","orchard","livestock","pasture","flock","groves","crowns","boughs","scree","wilds","critters","relics"})
                    using (var picture=new Bitmap(Path.Combine(art,"dive-"+sheet+".png")))
                    {
                        Size expected=sheet=="valley" || sheet=="garden" || sheet=="vegetables" || sheet=="waterworks" || sheet=="crowns" || sheet=="boughs" ? new Size(1254,1254) : new Size(1536,1024);
                        if (picture.Size!=expected || picture.GetPixel(0,0).A>1) wrong.Add("Invalid town sheet "+sheet);
                    }
                string[] paneIcons = {
                    "ui-house-fridge.png", "ui-house-computer.png", "ui-house-ink-ember.png", "ui-house-craft-corner.png", "ui-house-coop.png", "ui-house-garden.png", "ui-house-upgrades.png",
                    "ui-computer-groceries.png", "ui-computer-jobs.png", "ui-computer-workbook.png", "ui-computer-odd-jobs.png", "ui-computer-circuits.png", "ui-computer-budget.png",
                    "ui-ink-cookbooks.png", "ui-ink-writing.png", "ui-ink-journal.png", "ui-ink-dreams.png", "ui-craft-crafts.png", "ui-craft-block-placer.png",
                    "ui-coop-hens.png", "ui-coop-feed.png", "ui-coop-eggs.png", "ui-coop-treats.png", "ui-hen-brown.png", "ui-hen-cream.png", "ui-hen-speckled.png", "ui-hen-charcoal.png",
                    "ui-garden-empty.png", "ui-garden-workshop.png", "ui-wants.png", "ui-wants-shelf.png"
                };
                foreach (string name in paneIcons)
                {
                    string path = Path.Combine(art, name);
                    if (!File.Exists(path)) { wrong.Add(name + " not laid"); continue; }
                    try
                    {
                        using (Bitmap picture = new Bitmap(path))
                        {
                            bool clearEdge = Image.IsAlphaPixelFormat(picture.PixelFormat);
                            int clear = 0;
                            for (int y = 0; y < picture.Height; y++)
                                for (int x = 0; x < picture.Width; x++)
                                {
                                    int alpha = picture.GetPixel(x, y).A;
                                    if (alpha == 0) clear++;
                                    if ((x == 0 || y == 0 || x == picture.Width - 1 || y == picture.Height - 1) && alpha != 0) clearEdge = false;
                                }
                            if (!clearEdge || clear * 10 < picture.Width * picture.Height) wrong.Add(name + " has an opaque background or edge");
                        }
                    }
                    catch (Exception error) { wrong.Add(name + " didn't open: " + error.Message); }
                }
                string doorArt = Path.Combine(Mods.DoorFolder(fresh, Mods.DoorId), "art");
                string[] doorFiles = Directory.Exists(doorArt) ? Directory.GetFiles(doorArt) : new string[0];
                string dishes = Path.Combine(art, "dishes.png");
                foreach (string gone in new[] { "house.jpg", "house-parts.png", "house-her.png", "ui-house-fridge.png" }) File.Delete(Path.Combine(art, gone));
                File.WriteAllBytes(dishes, new byte[] { 1, 2, 3 });
                if (doorFiles.Length > 0) File.Delete(doorFiles[0]);
                Mods.Stock(fresh);
                foreach (string back in new[] { "house.jpg", "house-parts.png", "house-her.png", "ui-house-fridge.png" })
                    if (!File.Exists(Path.Combine(art, back))) wrong.Add(back + " not laid again");
                if (new FileInfo(dishes).Length != 3) wrong.Add("dishes.png laid over the one there");
                if (doorFiles.Length > 0 && File.Exists(doorFiles[0])) wrong.Add("a door's deleted " + Path.GetFileName(doorFiles[0]) + " laid again");
            }
            finally { Mods.LayAsShipped = false; }
            // Her own Neoni with its pictures gone, as after her data was cleared: stocked again at start, then her plan.
            Mods mods = ModList;
            string root = Path.GetDirectoryName(mods.Folder);
            string hers = Path.Combine(Mods.DoorFolder(root, "neoni"), "art");
            if (Directory.Exists(hers)) Directory.Delete(hers, true);
            Mods.Stock(root);
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                mods.Clear();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                string data = Path.Combine(mods.HomeOf("neoni"), "neoni-data");
                if (!string.Equals(Path.GetFullPath(data), Path.GetFullPath(Mods.DoorFolder(root, "neoni")), StringComparison.OrdinalIgnoreCase))
                    wrong.Add("her Neoni's data folder " + data + " isn't where her pictures are laid");
                string painted = Path.Combine(Path.Combine(data, "art"), "house.jpg");
                CheckKitchenArt(pet,output);
                checks.Add("PASS Neoni grocery, cookbook and kept meal pictures");
                CheckDive(checks, output, data);
                if (!File.Exists(painted)) wrong.Add("her house.jpg not laid again at start");
                else
                {
                    System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    using (Bitmap plan = (Bitmap)pet.GetType().GetMethod("Plan", hidden).Invoke(pet, null))
                    using (Bitmap house = new Bitmap(painted))
                    using (Bitmap sized = new Bitmap(plan.Width, plan.Height))
                    {
                        using (Graphics g = Graphics.FromImage(sized)) g.DrawImage(house, new Rectangle(0, 0, plan.Width, plan.Height));
                        // Points on a grid over the whole plan: her things and hens cover a few, the painted house the rest.
                        int same = 0, all = 0;
                        for (int y = 8; y < plan.Height; y += plan.Height / 12)
                            for (int x = 8; x < plan.Width; x += plan.Width / 16)
                            {
                                Color a = plan.GetPixel(x, y), b = sized.GetPixel(x, y);
                                all++;
                                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= 24) same++;
                            }
                        plan.Save(Path.Combine(output, "neoni-house.png"), System.Drawing.Imaging.ImageFormat.Png);
                        if (same * 10 < all * 8) wrong.Add("her plan's base isn't her painted house: " + same + " of " + all + " points match house.jpg (neoni-house.png)");
                    }
                }
            }
            finally { mainframe.ModAsk = askWas; }
            if (wrong.Count > 0) throw new Exception("Neoni's house pictures went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS Neoni's house and 31 transparent pane icons missing from her data are laid again at start, every pane icon has a clear background and edge, a picture there is kept and a door's deleted art left deleted, and her house's plan is drawn on house.jpg, not the bare floor");
        }

        private static void CheckKitchenArt(object pet,string output)
        {
            var hidden=System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Type type=pet.GetType();
            var icon=type.GetMethod("Icon",hidden);
            var recipeIcon=type.GetMethod("RecipeIcon",hidden);
            var constants=System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var starters=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string list in new[]{"RecipesStock","MoreRecipesStock"})
                foreach (string line in ((string)type.GetField(list,constants).GetRawConstantValue()).Split('\n'))
                    if (line.StartsWith("## ")) starters.Add("meal: "+line.Substring(3).Trim());
            var stock=(System.Collections.IDictionary)type.GetField("groceries",hidden).GetValue(pet);
            var recipes=(System.Collections.IList)type.GetField("recipes",hidden).GetValue(pet);
            if (stock.Count<107 || recipes.Count<29) throw new Exception("Missing starter groceries or recipes");
            var names=new List<string>();
            foreach (string key in stock.Keys) names.Add(key);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            var plates=(System.Collections.IDictionary)type.GetField("bookPlates",hidden).GetValue(pet);
            foreach (object recipe in recipes)
                names.Add("meal: "+recipe.GetType().GetField("Title").GetValue(recipe));
            using (var panel=new Bitmap(960,((names.Count+7)/8)*76))
            using (var g=Graphics.FromImage(panel))
            {
                g.Clear(Neon.Ground);
                for(int i=0;i<names.Count;i++)
                {
                    string name=names[i];
                    // SmokeNeoniMod also inserts a discovered recipe. Exercise the same fallback as the book.
                    Bitmap picture=i<stock.Count ? (Bitmap)icon.Invoke(pet,new object[]{name}) :
                        (Bitmap)recipeIcon.Invoke(pet,new object[]{recipes[i-stock.Count]});
                    if (picture==null || picture.Width!=48 || picture.Height!=48 ||
                        (starters.Contains(name) && !plates.Contains(name))) throw new Exception("Missing picture for "+name);
                    int pixels=0;
                    for(int y=0;y<48;y+=2) for(int x=0;x<48;x+=2)
                        if (picture.GetPixel(x,y).A>128) pixels++;
                    if (pixels<36) throw new Exception("Empty picture for "+name);
                    int left=i%8*120,top=i/8*76;
                    g.DrawImageUnscaled(picture,left+36,top);
                    DiveSession.Label(g,name.Replace("meal: ",""),Neon.White,left,top+48,120,25,12);
                }
                panel.Save(Path.Combine(output,"neoni-pantry.png"));
                if(starters.Count<29 || !starters.IsSubsetOf(names)) throw new Exception("Missing starter dishes");
            }
            foreach (string page in new[]{"CookbooksPage","Store"})
            {
                object[] args=page=="Store" ? new object[]{SystemFonts.MessageBoxFont} :
                    new object[]{SystemFonts.MessageBoxFont,recipes.Count-1};
                using (Control view=(Control)type.GetMethod(page,hidden).Invoke(pet,args))
                using (Bitmap image=new Bitmap(view.Width,view.Height))
                {
                    view.BackColor=Neon.Ground;
                    view.DrawToBitmap(image,view.ClientRectangle);
                    image.Save(Path.Combine(output,"neoni-"+page+".png"));
                }
            }
        }

        // Neoni's Dive opened as its old tile did, with her walking sheet: Neoni House gives it no tile.
        private void OpenDive()
        {
            object pet = ModList.Pet;
            ModHost host = Array.Find(LiveHosts(), one => one.Id == "neoni");
            if (pet == null || host == null) throw new Exception("Neoni isn't running for the Dive");
            System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            System.Reflection.MethodInfo art = pet.GetType().GetMethod("HouseArt", hidden);
            System.Reflection.PropertyInfo sheet = pet.GetType().GetProperty("HerSheet", hidden);
            host.OpenDiveChecked(delegate { art.Invoke(pet, null); return (Bitmap)sheet.GetValue(pet, null); });
        }

        private void CheckDive(List<string> checks, string output, string data)
        {
            List<Mainframe.Tool> tools = mainframe.Tools();
            if (tools.FindIndex(t => t.Id == "tile:neoni:neoni house") < 0 || tools.Exists(t => t.Short == "Neoni Dive"))
                throw new Exception("Neoni House isn't in TOOLS alone, without a Dive tile");
            OpenDive();
            Application.DoEvents();
            DiveWindow form = null;
            foreach (Form f in Application.OpenForms) if (f is DiveWindow) form = (DiveWindow)f;
            if (form == null) throw new Exception("No native Dive window");
            try
            {
                OpenDive();
                int count = 0;
                foreach (Form f in Application.OpenForms) if (f is DiveWindow) count++;
                if (count != 1 || form.Owner != null) throw new Exception("Duplicate or dependent Dive window");
                Action<string> caption = form.CheckCaption;
                Size normal = form.Size;
                caption("Maximize");
                if (form.WindowState != FormWindowState.Maximized) throw new Exception("Maximize Dive");
                caption("Restore");
                if (form.WindowState != FormWindowState.Normal || form.Size != normal) throw new Exception("Restore Dive");
                caption("Minimize");
                if (form.WindowState != FormWindowState.Minimized) throw new Exception("Minimize Dive");
                OpenDive();
                Application.DoEvents();
                if (form.WindowState != FormWindowState.Normal) throw new Exception("Reopen Dive");
                form.CheckTown(output);
                caption("Close");
                if (!form.IsDisposed) throw new Exception("Close Dive");
            }
            finally { if (!form.IsDisposed) form.Close(); }
            DiveWorld restored = new DiveWorld(data);
            for (int i=restored.S.Town.Length;i<DiveWorld.NamesInTown.Length;i++)
                if (restored.Speaker(i).Chats!=1 || restored.Speaker(i).Reply!=i%2)
                    throw new Exception("Lost visitor reply "+i);
            if (restored.S.Look != 1 || restored.S.Outfit[3] != 1 || restored.Kind(1211) != "wall" || restored.S.Health != 10 ||
                restored.S.Bed != 1112 || restored.Kind(30613) != "inn" || restored.S.Meals != 4 ||
                restored.Stored(1228, "log") < 1 || !restored.S.Lights.ContainsKey(1229) ||
                restored.At(1517)!=1417 || restored.Turn(1417)!=1 || restored.S.Edges[DiveWorld.Edge(1619,1719)]!=DiveWorld.Door ||
                restored.WaterMask(21204,DiveWorld.PoolTile)!=15 || restored.Kind(21111)!=DiveWorld.PondTile ||
                !restored.Joined(20906,-1,0,DiveWorld.CounterTile))
                throw new Exception("Town save missed a change");
            using (var panel=new DiveSession(restored,delegate { return null; }))
                panel.CheckHouseWalk();
            using (var cave=new DiveSession(new DiveWorld(data),delegate { return null; }))
                cave.CheckLeaps(output);
            using (var lane=new DiveSession(new DiveWorld(data),delegate { return null; }))
                lane.CheckLantern(output);
            var after=new DiveWorld(data);
            if (after.Speaker(5).Project!=5 || after.Speaker(5).Pattern!=1 || after.Speaker(13).Helping!=6 || !after.RiverRod)
                throw new Exception("Lantern story after reload");
            checks.Add("PASS Forward strikes, dodge, gifts, decline, helper, lantern release, next-day return and reload");
            using (var visits=new DiveSession(after,delegate { return null; })) visits.CheckBreak(output);
            using (var beach=new DiveSession(new DiveWorld(data),delegate { return null; })) beach.CheckHarbour(output);
            using (var office=new DiveSession(new DiveWorld(data),delegate { return null; })) office.CheckOfficeSeats(output);
            checks.Add("PASS Town jobs, harbour commute, fishing, stock, conversation and return trail");
            checks.Add("PASS Neighbours share lunch, remember the visit, fish and supply the tea house");
            checks.Add("PASS Slime, bat and crystal crab warnings, impact timing and recovery");
            checks.Add("PASS House follows between squares at two zooms and keeps one household decision per second");
            checks.Add("PASS Neoni Dive fishing and saved meal, no tile beside Neoni House, one independent window, house and camera, crops, three workshops, building, shop, stair travel, cave and bed return, save reload");
            checks.Add("PASS Neoni Dive anime walking frames, wardrobe, watered crops and household fridge transfers including full-stack refusal");
            checks.Add("PASS Lantern Lane projects, invitations, journal, resident requests and stocked specials");
            checks.Add("PASS Neoni Dive recipe pages, slicing and stirring, cutting sticks, assembling a chest, blocked placement, stack transfer and saved lighting");
        }

        internal sealed partial class DiveWindow
        {
            private void CheckFloors()
            {
                // A redraw of any selection must match the same pixels in a
                // continuous floor, including partial boards and grout lines.
                const int w=512,h=128;
                using (Bitmap full=new Bitmap(w,h))
                using (Bitmap cells=new Bitmap(w,h))
                using (Graphics a=Graphics.FromImage(full))
                using (Graphics b=Graphics.FromImage(cells))
                {
                    a.PixelOffsetMode=b.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    a.InterpolationMode=b.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                    foreach (string kind in new[]{"wood-planks","floor-wood-floor","floor-slate-tile","floor-steel-tile","floor-sterile-tile","cobblestone","flagstone"})
                    {
                        a.Clear(Color.Black);
                        b.Clear(Color.White);
                        if (!session.FloorSurface(a,kind,64,640,new Rectangle(0,0,w,h))) throw new Exception("Missing "+kind);
                        for (int y=0;y<h;y+=64)
                            for (int x=w-64;x>=0;x-=64)
                                session.FloorSurface(b,kind,x+64,y+640,new Rectangle(x,y,64,64));
                        int changed=0;
                        for (int y=0;y<h;y++)
                            for (int x=0;x<w;x++)
                            {
                                Color pixel=full.GetPixel(x,y);
                                if (pixel!=cells.GetPixel(x,y)) throw new Exception("Floor seam "+kind);
                                if (x<192 && pixel!=full.GetPixel(x+192,y)) changed++;
                            }
                        if (changed<w*h/4) throw new Exception("Repeated three-cell floor "+kind);
                    }
                }
            }

            // Keep a ruler for later artwork passes. Use real lot sizes,
            // the walking sprite and the same 64 px projection as the terrain.
            private void CheckStreetScale(string output)
            {
                foreach (string key in new[]{"kyoto-homes","kyoto-trades"})
                {
                    Bitmap sheet=session.FrontageSheet(key);
                    if (sheet==null || sheet.Width!=1536 || sheet.Height!=1024)
                        throw new Exception("Missing frontage sheet "+key);
                    for (int i=0;i<6;i++)
                    {
                        int x=i%3*512,y=i/3*512;
                        if (sheet.GetPixel(x+256,y+350).A<230 || sheet.GetPixel(x+1,y+1).A>20)
                            throw new Exception("Check frontage and clear border "+key+" "+i);
                    }
                }
                const int cell=64;
                using (var image=new Bitmap(1296,856))
                using (Graphics g=Graphics.FromImage(image))
                {
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                    g.Clear(Color.FromArgb(72,81,49));
                    for (int i=0;i<6;i++)
                    {
                        var size=world.Foot(i==5 ? "home" : DiveWorld.Buildings[i]);
                        int x=i%3*432+216,feet=i/3*428+368;
                        var plot=new Rectangle(x-size.Width*cell/2,feet-size.Height*cell,size.Width*cell,size.Height*cell);
                        session.PreviewFront(g,i,plot,cell,0);
                        session.Actor(g,0,2,0,x+cell,feet+cell/2,cell*5/4);
                    }
                    image.Save(Path.Combine(output,"dive-street-scale.png"));
                }
                if (session.CafeSheet()==null) throw new Exception("Missing café fittings");
                string[] fittings={"neoni-public-bench","roses","neoni-grocery-produce-display","neoni-craft-workbench",DiveWorld.TeaTable,DiveSession.Booth,DiveSession.TeaCounter};
                using (var image=new Bitmap(960,208*fittings.Length))
                using (Graphics g=Graphics.FromImage(image))
                {
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                    g.Clear(Color.FromArgb(72,81,49));
                    for (int row=0;row<fittings.Length;row++)
                        for (int turn=0;turn<4;turn++)
                        {
                            string kind=fittings[row];
                            var size=world.Foot(kind,turn);
                            int w=size.Width*cell,h=size.Height*cell;
                            var plot=new Rectangle(turn*240+120-w/2,row*208+104-h/2,w,h);
                            bool street=session.StreetProp(g,31020,kind,plot,turn);
                            if (kind==DiveWorld.TeaTable && (!street || !session.StreetIcon(g,kind,
                                new Rectangle(turn*240+190,row*208+4,44,44),turn)))
                                throw new Exception("Missing tea table or preview");
                            if (!street)
                                session.RoomPiece(g,31020,kind,plot,turn);
                        }
                    image.Save(Path.Combine(output,"dive-furniture-turns.png"));
                }
                int clock=s.Life.Clock;
                try
                {
                    using (var image=new Bitmap(1000,832))
                    using (Graphics g=Graphics.FromImage(image))
                    {
                        g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                        for (int season=0;season<4;season++)
                        {
                            s.Life.Clock=season*1500+20;
                            int y=season*208;
                            using (var grass=new SolidBrush(season==3 ? Color.LightSlateGray : Color.FromArgb(72,81,49)))
                                g.FillRectangle(grass,0,y,1000,208);
                            for (int angle=0;angle<4;angle++)
                            {
                                int x=angle*250+10;
                                session.StreetProp(g,30905,"cart",new Rectangle(x,y+8,128,128),angle);
                                if ((angle&1)==0)
                                    session.StreetProp(g,30907,"roses",new Rectangle(x,y+137,128,64),angle);
                                else
                                    session.StreetProp(g,30907,"roses",new Rectangle(x+150,y+72,64,128),angle);
                                session.Actor(g,0,2,0,x+182,y+80,80);
                            }
                        }
                        image.Save(Path.Combine(output,"dive-cart-seasons.png"));
                    }
                }
                finally { s.Life.Clock=clock; }
            }

            internal void CheckTown(string output)
            {
                Action<string> shot = delegate(string name)
                {
                    using (Bitmap image = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(image, new Rectangle(0, 0, Width, Height));
                        image.Save(Path.Combine(output, "dive-" + name + ".png"));
                    }
                };
                Action<bool, string> check = delegate(bool ok, string label) { if (!ok) throw new Exception("Neoni Dive   " + label); };
                check(FormBorderStyle == FormBorderStyle.None && Region != null && FrameHit(new Point(80,20)) == 2 &&
                    FrameHit(Body.Location + new Size(30,20)) == 1 && FrameHit(new Point(Width-10,Height-10)) == 17,
                    "Master frame, title drag, playable area and resize grip");
                Func<MouseButtons,int,int,int,int,MouseEventArgs> mouse = (button,clicks,x,y,delta) =>
                    new MouseEventArgs(button,clicks,x+Body.X,y+Body.Y,delta);
                shot("welcome");
                // Picking a preset must preserve the dormant custom settings.
                s.Outfit[3]=1;
                look=0;
                ChangePreset(-1);
                check(look==2,"wardrobe wraps to dragonkin");
                ChangePreset(1);
                ChangePreset(1);
                check(look==1,"wardrobe selects cat");
                shot("wardrobe");
                using (Bitmap sheet = new Bitmap(4 * 128, 12 * 160))
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    for (int body = 0; body < DiveWorld.Looks.Length; body++)
                    {
                        for (int face = 0; face < 4; face++)
                            for (int phase = 0; phase < 4; phase++)
                            {
                                int left = phase * 128, top = (body * 4 + face) * 160;
                                session.Actor(g, body, face, phase, left + 64, top + 154, 148, phase==3);
                                int count = 0;
                                for (int x = 0; x < 128; x++)
                                    for (int y = 0; y < 160; y++)
                                        if (sheet.GetPixel(left + x, top + y).A > 0)
                                        {
                                            check(x > 0 && x < 127 && y > 0 && y < 159, "clipped traveller");
                                            count++;
                                        }
                                check(count > 1100, "empty walking frame");
                            }
                    }
                    sheet.Save(Path.Combine(output, "dive-travellers.png"));
                }
                Choose();
                shot("house");
                Func<int, bool> keyWas = KeyHeld;
                try
                {
                    KeyHeld = vk => vk == (int)Keys.E;
                    // A hidden desktop cannot hold foreground focus. Model activation along with the physical key.
                    testFocused = true;
                    OnKeyDown(new KeyEventArgs(Keys.E));
                    check(owner.diveMic == this && owner.pushing, "nearby E   picking=" + owner.mainframe.Picking + "   transcribing=" + owner.transcribing + "   pushing=" + owner.pushing);
                    OnKeyUp(new KeyEventArgs(Keys.E));
                    check(owner.diveMic == null && !owner.pushing, "release E");
                    OnKeyDown(new KeyEventArgs(Keys.E));
                    check(owner.diveMic == this, "second press");
                    OnDeactivate(EventArgs.Empty);
                    check(owner.diveMic == null && !owner.pushing, "focus loss");
                }
                finally { testFocused = false; KeyHeld = keyWas; Release(); }
                check(!world.Life.Follow,"Independent by default");
                object companion=owner.ModList.Pet;
                companion.GetType().GetMethod("GoTo",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(companion,new object[]{"fridge"});
                for (int i=0;i<80 && world.Activity!="At the fridge";i++)
                {
                    world.LifeStep();
                    for(int j=0;j<10;j++) world.AnimateLife();
                }
                check(world.Activity=="At the fridge" && world.At(s.Her+DiveWorld.Steps[world.HerFacing])==DiveWorld.HomeFridge,
                    "Household destination "+world.Activity+" at "+s.Her);
                shot("find-fridge");
                OnKeyDown(new KeyEventArgs(Keys.C)); OnKeyUp(new KeyEventArgs(Keys.C));
                check(world.Life.Follow && world.Move(0) && DiveWorld.Distance(s.Player, s.Her) == 1, "walking by request");
                session.CheckDoorTrips(output);
                world.Visit(31620);
                foreach (var key in new[]{Keys.W,Keys.D,Keys.S,Keys.A,Keys.Up,Keys.Right,Keys.Down,Keys.Left})
                {
                    OnKeyDown(new KeyEventArgs(key));
                    WalkFrame(TurnDelay-1);
                    OnKeyUp(new KeyEventArgs(key));
                    WalkFrame(300);
                    check(s.Facing==Face(key) && s.Player==31620 && world.StepLeft==0,"tap turns without a step "+key);
                }
                OnKeyDown(new KeyEventArgs(Keys.W));
                WalkFrame(TurnDelay);
                WalkFrame(46);
                check(world.StepLeft > 0 && world.StepLeft < DiveWorld.StepDuration, "smooth step");
                OnKeyDown(new KeyEventArgs(Keys.A));
                WalkFrame(DiveWorld.StepDuration-46);
                check(s.Player == 31519, "newest held key wins");
                OnKeyUp(new KeyEventArgs(Keys.A));
                WalkFrame(DiveWorld.StepDuration);
                check(s.Player == 31519 && s.Facing == 0 && world.StepLeft == 0, "back to held key at blocked tile");
                OnKeyDown(new KeyEventArgs(Keys.S));
                check(s.Player == 31619, "no delay after blocked move");
                Release();
                check(directions.Count == 0 && world.StepLeft == 0, "release movement");
                world.Visit(31620);
                OnKeyDown(new KeyEventArgs(Keys.D));
                WalkFrame(TurnDelay);
                WalkFrame(40);
                OnKeyDown(new KeyEventArgs(Keys.A));
                check(s.Player == 31620 && world.StepLeft == 40 && s.Facing == 3, "reverse a partial step");
                OnKeyUp(new KeyEventArgs(Keys.A));
                WalkFrame(40);
                check(s.Player == 31621 && s.Facing == 1, "resume after reversal");
                Release();
                world.Visit(31620);
                OnKeyDown(new KeyEventArgs(Keys.D));
                WalkFrame(TurnDelay);
                WalkFrame(32);
                OnKeyDown(new KeyEventArgs(Keys.W));
                OnKeyUp(new KeyEventArgs(Keys.W));
                WalkFrame(DiveWorld.StepDuration-32);
                check(s.Facing==1,"Released turn overrode the held direction");
                Release();
                s.Zoom = 32; world.Visit(1512); shot("garden-wide");
                // Test on the grass west of the house, at the same scale
                // as the spring walk. Keep the rest of the run unchanged.
                int gardenBoards=s.Boards;
                s.Boards=100;
                world.Visit(1609); world.MoveHer(1610);
                world.BuildArea(1105,1411,DiveWorld.PondTile,0,false);
                world.BuildArea(1506,1510,DiveWorld.PondTile,0,false);
                check(s.Boards==67 && world.WaterMask(1309,DiveWorld.PondTile)==15,"Joined garden pond");
                world.Visit(1308); world.MoveHer(1309);
                s.Zoom=80; messageUntil=0; shot("garden-pond");
                world.BuildArea(1210,1210,DiveWorld.PondTile,0,true);
                check(world.Free(1210) && !world.InWater(1210) && world.WaterMask(1310,DiveWorld.PondTile)==14,"Pond island");
                shot("garden-island");
                world.Visit(1609); world.MoveHer(1610);
                world.BuildArea(1105,1511,DiveWorld.PondTile,0,true);
                check(s.Boards==100 && world.Free(1309),"Lift joined pond");
                s.Zoom=58;
                world.Visit(1408); world.MoveHer(1409);
                ToggleBuild();
                OnMouseDown(mouse(MouseButtons.Left,1,12+10*ToolWidth+12,TopBar+16,0));
                check(BuildKind==DiveWorld.TreeWall,"Select Trees");
                shot("tree-palette");
                Func<MouseButtons,int,MouseEventArgs> treeEvent=(button,tile)=>mouse(button,1,
                    origin.X+DiveWorld.X(tile)*s.Zoom+s.Zoom/2,origin.Y+DiveWorld.Y(tile)*s.Zoom+s.Zoom/2,0);
                OnMouseDown(treeEvent(MouseButtons.Left,1205));
                OnMouseMove(treeEvent(MouseButtons.Left,1211));
                OnMouseMove(treeEvent(MouseButtons.Left,1411));
                shot("tree-stroke");
                OnMouseUp(treeEvent(MouseButtons.Left,1411));
                check(s.Boards==91 && world.Free(1309) && !world.Free(1311),"Turn the tree brush at a corner");
                ToggleBuild(); shot("tree-wall");
                var gap=new List<int> {1208,1209};
                world.BuildArea(1208,1209,DiveWorld.TreeWall,0,true,gap);
                check(s.Boards==93 && world.Free(1208) && world.Free(1209) && !world.Free(1207) && !world.Free(1210),"Clear a two-square break in the tree wall");
                shot("tree-gap");
                world.BuildArea(1208,1209,DiveWorld.TreeWall,0,false,gap);
                check(s.Boards==91 && !world.Free(1208) && !world.Free(1209),"Rejoin both ends of the tree wall");
                ToggleBuild();
                OnMouseDown(treeEvent(MouseButtons.Right,1205));
                OnMouseMove(treeEvent(MouseButtons.Right,1211));
                OnMouseUp(treeEvent(MouseButtons.Right,1411));
                ToggleBuild(); selection=0;
                check(s.Boards==100 && world.Free(1311),"Lift the tree run");
                s.Zoom=80;
                world.Visit(1609); world.MoveHer(1610);
                world.Build(1205,DiveWorld.Greenhouse);
                world.Build(1109,DiveWorld.Greenhouse,1);
                check(world.At(1307)==1205 && world.At(1310)==1109,"Greenhouse footprints");
                world.Visit(1408); world.MoveHer(1409); messageUntil=0; shot("greenhouse-turn");
                world.Build(1205,"remove"); world.Build(1109,"remove");
                check(s.Boards==100 && world.Free(1307) && world.Free(1310),"Lift both greenhouses");
                s.Boards=gardenBoards;
                s.Zoom = 88; world.Visit(1019); messageUntil = 0; shot("fitted-kitchen");
                world.Visit(1319); world.MoveHer(1323); messageUntil=0; shot("sofa");
                world.Visit(1415); Interact(1414);
                check(world.Seated==1414,"usable chair");
                shot("seated"); Interact(1414);
                world.Visit(1622); messageUntil=0; shot("cutaway");
                world.Visit(1019); world.MoveHer(1018); messageUntil=0; shot("doorways");
                world.Visit(923); world.MoveHer(924); messageUntil=0; shot("bathroom");
                world.Visit(1228); world.MoveHer(1229); messageUntil=0; shot("workshop");
                world.Visit(1328); messageUntil=0; shot("side-door");
                s.Zoom = 44; world.Visit(1119); world.MoveHer(1120); messageUntil = 0; shot("original-home");
                world.Visit(1223); messageUntil=0; shot("hall");
                ToggleBuild();
                Action<int,int> place = delegate(int tile,int dy)
                {
                    int px=origin.X+DiveWorld.X(tile)*s.Zoom+s.Zoom/2;
                    int py=origin.Y+DiveWorld.Y(tile)*s.Zoom+dy;
                    OnMouseDown(mouse(MouseButtons.Left,1,px,py,0));
                    OnMouseUp(mouse(MouseButtons.Left,1,px,py,0));
                };
                place(1416,22);
                check(moving==1416,"pick up coffee table");
                OnKeyDown(new KeyEventArgs(Keys.R)); OnKeyUp(new KeyEventArgs(Keys.R));
                place(1417,22);
                check(moving==0 && world.At(1517)==1417 && world.Free(1416),"turn and move table");
                shot("rearrange");
                OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                int startX=origin.X+17*s.Zoom+22, startY=origin.Y+11*s.Zoom+43;
                foreach (MouseButtons button in new[] { MouseButtons.Left,MouseButtons.Right })
                {
                    OnMouseDown(mouse(button,1,startX,startY,0));
                    OnMouseMove(mouse(button,0,startX+s.Zoom,startY,0));
                    if (button==MouseButtons.Left) shot("wall-run");
                    OnMouseUp(mouse(button,1,startX+s.Zoom,startY,0));
                    check(world.Passage(1117,1217)==(button==MouseButtons.Right) &&
                        world.Passage(1118,1218)==(button==MouseButtons.Right),"wall drag");
                }
                place(1619,43);
                check(!world.Passage(1619,1719),"close front wall");
                OnKeyDown(new KeyEventArgs(Keys.D3)); OnKeyUp(new KeyEventArgs(Keys.D3));
                place(1619,43);
                check(world.Passage(1619,1719) && s.Boards==2,"restore doorway");
                shot("edges");
                int stockBeforeHang=s.Boards;
                int previousTool=selection;
                OnMouseDown(mouse(MouseButtons.Left,1,12+11*ToolWidth+ToolWidth/2,TopBar+14,0));
                check(BuildKind==DiveWorld.WallShelf,"select Hang from the build bar");
                BuildClick(616,false);
                BuildClick(620,false);
                check(s.Boards==stockBeforeHang,"protect kitchen window and fridge");
                BuildClick(617,false);
                SelectPiece(1);
                BuildClick(617,false);
                world.BuildEdge(617,717,"remove",0);
                check(s.Boards==stockBeforeHang-1 && s.Hangings[617]==DiveWorld.WallShelf &&
                    !world.Passage(617,717) && world.At(717)==716,"wall fitting over kitchen counter");
                shot("hang");
                BuildClick(617,true);
                SelectPiece(Array.IndexOf(ActiveKit,DiveWorld.WallCabinet)-selection);
                foreach (string fitting in DiveWorld.WallDecor)
                {
                    SelectPiece(1);
                    check(BuildKind==fitting && DiveWorld.Hanging(fitting),"select "+fitting);
                    BuildClick(616,false);
                    BuildClick(620,false);
                    check(s.Boards==stockBeforeHang,"protect window and fridge from "+fitting);
                    BuildClick(617,false);
                    BuildClick(617,false);
                    check(s.Boards==stockBeforeHang-1 && s.Hangings[617]==fitting &&
                        !world.CanHang(617) && world.At(717)==716,"one fitting above the counter "+fitting);
                    if (fitting=="copper-cookware") shot("kitchen-rail");
                    BuildClick(617,true);
                    check(s.Boards==stockBeforeHang && !s.Hangings.ContainsKey(617),"lift "+fitting);
                }
                SelectPiece(previousTool-selection);
                check(s.Boards==stockBeforeHang && !s.Hangings.ContainsKey(617),"reclaim wall fitting");
                ToggleBuild();
                world.Build(916,"remove"); shot("lift-table");
                world.Build(916,"neoni-dining-set");
                check(world.Kind(916) == "neoni-dining-set" && s.Boards == 2, "restore original furniture");
                s.Zoom = 56;
                const int westBed=DiveWorld.WestPlot, secondBed=westBed+2;
                check(world.Free(1919) && world.Free(1920) && world.Free(1922) &&
                    world.Passage(1819,1919) && world.Passage(1820,1920) &&
                    !world.Passage(1717,1817) && !world.Passage(1713,1714) &&
                    !world.Covered(1717) && world.Covered(1617),"side plots and open porch steps");
                world.Visit(westBed);
                world.Use(westBed);
                world.Use(westBed);
                check(s.Roots == 3 && s.Due.ContainsKey(westBed), "harvest and plant");
                world.Grow(DiveWorld.Now + 60);
                check(world.Kind(westBed) == "neoni-grow-bed-mature", "plant growth");
                int tree=0;
                foreach (var item in s.Pieces)
                    if (item.Value=="tree" && DiveWorld.Distance(item.Key,1806)<=3) { tree=item.Key; break; }
                check(tree!=0,"Home forest pocket");
                world.Visit(tree+100);
                s.Facing=0;
                Interact(tree); GatherFrame(310);
                OnKeyDown(new KeyEventArgs(Keys.S));
                check(gathering == 0 && s.Timber == 6, "walk cancels gathering");
                Release();
                world.Visit(tree+100); s.Facing=0;
                shot("chop-hint");
                Interact(tree); GatherFrame(50); shot("chop-lift"); GatherFrame(156); shot("chop-contact");
                GatherFrame(219); shot("chopping");
                Interact(tree); GatherFrame(430);
                check(world.At(tree)==0, "Tree still occupies tile");
                check(s.Timber == 9 && world.Free(tree) && world.Move(0), "wood and free path");
                WalkFrame(DiveWorld.StepDuration); shot("cleared");
                check(s.Cleared.Contains(tree), "Keep the trail clear");
                world.Visit(1527);
                world.Use(DiveWorld.Downstairs);
                check(world.Level == 1, "basement");
                world.Use(11615);
                check(world.Level == 0, "upstairs");
                world.Visit(2120);
                world.Use(2220);
                check(world.Level == 3, "town");
                Action<string> mapShot = delegate(string name)
                {
                    Rectangle bounds = DiveSession.SceneBounds(world.Level);
                    int scale = world.Level == 3 ? 30 : world.Level == 0 ? 32 : world.Level >= 7 ? 84 : 48;
                    using (Bitmap map = new Bitmap(bounds.Width * scale, bounds.Height * scale))
                    using (Graphics graphics = Graphics.FromImage(map))
                    {
                        session.Scene(graphics, new Point(-bounds.Left * scale,-bounds.Top * scale),scale,0,false);
                        map.Save(Path.Combine(output, name + ".png"));
                    }
                };
                mapShot("lane-start");
                world.Visit(31013); world.MoveHer(31113); messageUntil=0; shot("market-front");
                world.Visit(30931); world.MoveHer(30930); messageUntil=0; shot("outside-workbench");
                world.Visit(31620);
                shot("lane");
                world.Visit(31411); world.Use(31109);
                check(world.Level == 7, "market");
                check(world.Kind(11515)=="neoni-armchair" && world.Turn(11515)==2 &&
                    world.Kind(11322)=="neoni-armchair" && world.Free(11415) && world.Free(11422),
                    "basement seats face tables across clear floor");
                check(world.Free(11219) && world.Free(11220) && world.Kind(11115)=="fueled-smithy","basement work aisle");
                mapShot("market");
                ToggleBuild();
                check(building,"Town build mode");
                ToggleBuild();
                world.Visit(71419); world.Use(71319);
                world.Trade(false);
                check(s.Coins == 6, "trade");
                Cancel();
                world.Visit(71720); world.Use(71820);
                check(s.Player == 31411, "market door");
                world.Visit(30720); shot("mine-entrance");
                world.Visit(30620); shot("mine-threshold"); world.Use(30520);
                check(s.Player==DiveWorld.GlowExit+100 && world.Free(s.Player),"Glowpool landing");
                foreach (int door in new[] {DiveWorld.GlowExit,40829,52110,50829,62110})
                    check(DiveWorld.Terrain(door-100)=='#' && !world.Free(door) && world.Free(door+100)
                        && s.Travel.ContainsKey(door),"rock doorway with clear approach "+door);
                world.Use(DiveWorld.GlowExit);
                check(s.Player==30620,"return to the lane");
                world.Use(30520);
                check(world.Level==4,"re-enter Glowpool");
                mapShot("glowpool");
                world.Visit(41211); Interact(41111); GatherFrame(495); shot("mining"); GatherFrame(500);
                shot("cave");
                check(ActionWord(ActionTarget())=="Swing","forward action after ore");
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(s.Ore == 2 && world.Swing > 0, "ore and pulse");
                world.Visit(40929); world.Use(40829);
                check(world.Level == 5, "cave stair");
                mapShot("railway");
                world.Visit(51519); messageUntil=0; shot("railway-wall");
                world.Visit(51512); messageUntil=0; shot("bat");
                OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                s.Facing=2;
                world.Strike();
                check(world.Wand && world.SpellPath.Count>1,"Lotus wand");
                check(world.SpellPath[world.SpellPath.Count-2]==s.Player+DiveWorld.Steps[s.Facing],"wand points along cast");
                messageUntil=0; shot("wand");
                world.Visit(50929); world.Use(50829);
                check(world.Level == 6 && world.Free(s.Player), "crystal chamber");
                mapShot("crystals");
                world.Visit(61720); messageUntil=0; shot("crystal-seam");
                world.Equip(0); world.Visit(61327); messageUntil=0; shot("crab");
                world.Visit(62210);
                world.Use(62110);
                check(world.Level == 5, "crystal return");
                int[] work = { DiveWorld.HomeStove, 11115, DiveWorld.HomeBench };
                for (int j = 0; j < 3; j++)
                {
                    world.Visit(work[j] + 100);
                    Interact(work[j]);
                    check(counter == work[j], "recipe list");
                    foreach (DivePlan recipe in plans)
                    {
                        if (recipe.Station==0) check(session.FoodPicture("meal: "+recipe.Title)!=null,"No dish for "+recipe.Title);
                        using (var thumb=new Bitmap(48,48))
                        using (var g=Graphics.FromImage(thumb))
                        {
                            session.ItemIcon(g,recipe.Output,new Rectangle(0,0,48,48),recipe);
                            int pixels=0;
                            for(int y=0;y<48;y+=2) for(int x=0;x<48;x+=2)
                                if (thumb.GetPixel(x,y).A>128) pixels++;
                            check(pixels>20,"No recipe icon for "+recipe.Title);
                        }
                    }
                    shot("recipes-" + j);
                    if (plans.Count>Page) { row=Page; shot("recipes-more-"+j); row=0; }
                    CounterKey(Keys.Enter, false);
                    check(world.Job == j, "station " + j);
                    shot("job-" + j);
                    Work(0);
                    check(progress == 0, "miss");
                    for (int i = 0; i < 3; i++) { flash = 0; Work(target); }
                    if (j == 0)
                    {
                        check(stirring && s.Meals == 1, "stir before serving");
                        shot("stir");
                        for (int i = 0; i < 3; i++) { flash = 0; Work(target); }
                    }
                    check(world.Job < 0, "work incomplete");
                }
                check(s.Meals == 3 && s.Bars == 2 && s.Boards == 6, "work outputs");
                world.Visit(secondBed);
                s.Crop = 5;
                world.Use(secondBed);
                world.Use(secondBed);
                check(s.Watered.ContainsKey(secondBed) && world.Plant(secondBed) == 5, "bed variety");
                shot("sprouts");
                world.Grow(DiveWorld.Now + 90);
                shot("garden");
                world.Use(secondBed);
                check(world.Count(5) == 4, "tomatoes");
                world.Visit(820);
                Interact(DiveWorld.HomeFridge);
                check(basket && world.AtFridge, "fridge open");
                int before = int.Parse(world.Stock(5));
                world.Share(5, true);
                check(world.Count(5) == 3 && int.Parse(world.Stock(5)) == before + 1, "fridge deposit");
                RefreshStock();
                shot("fridge");
                world.Share(5, false);
                check(world.Count(5) == 4 && int.Parse(world.Stock(5)) == before, "fridge withdrawal");
                int portions = int.Parse(world.Stock(DiveWorld.Meal));
                world.Share(DiveWorld.Meal, true);
                check(s.Meals == 2 && int.Parse(world.Stock(DiveWorld.Meal)) == portions + 1, "stored lunch");
                world.Share(DiveWorld.Meal, false);
                check(s.Meals == 3, "packed lunch");
                // The household garden check may already have filled this stack.
                bool stocked = world.Stock(1) == "1";
                s.Produce[0] = stocked ? 1 : 2;
                if (!stocked) world.Share(1, true);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    check(world.Count(1) == 1 && world.Stock(1) == "1", "lettuce deposit");
                    world.Share(1, true);
                    check(world.Count(1) == 1 && world.Stock(1) == "1", "lettuce cap");
                    world.Share(1, false);
                    check(world.Count(1) == 2 && world.Stock(1) == "0", "whole lettuce");
                    if (attempt == 0 || stocked) world.Share(1, true);
                }
                Cancel();
                s.Crop = 0;
                world.Visit(31015); Interact(30613);
                check(journal && lot == 1, "tea house project");
                shot("project");
                TownKey(Keys.M);
                check(atlas!=null && places.Exists(pin=>pin.At==s.Lots[1]),"selected project on map");
                shot("project-map");
                Cancel();
                check(atlas==null && journal && lot==1,"return to selected project");
                TownKey(Keys.Down);
                TownClick(-20,-148);
                check(atlas!=null && lot==2,"map button opens the new selection");
                shot("repair-map");
                Cancel();
                shot("repair-bearing");
                TownKey(Keys.Up);
                check(world.At(81319)==0 && world.At(81617)==0,"unfurnished tea house");
                TownKey(Keys.Enter);
                check(world.At(81319)!=0 && world.At(81617)==0,"tea house foundation");
                TownClick(40,91);
                check(world.Kind(81617)==DiveWorld.TeaTable,"tea room furnished from boards");
                TownKey(Keys.F);
                mapShot("tea-room");
                check(world.Level == 8 && s.Boards == 2, "construction");
                world.Visit(1419);
                world.Build(1212, "wall");
                world.Build(1212, "wall");
                check(s.Boards == 1 && !world.Free(1212), "collision");
                world.Build(1212, "remove");
                world.Build(1112, "neoni-single-bed");
                world.Visit(1312);
                world.Use(1112);
                check(s.Bed == 1112, "bed");
                world.Build(1514, "remove");
                world.Build(1211, "wall");
                world.Visit(42220);
                check(!s.Monsters.ContainsKey(42220) && !s.Monsters.ContainsKey(42120), "safe cave return");
                world.Visit(41211);
                world.Hurt = 0; s.Health = 2;
                world.Chase();
                check(s.Health==2 && world.Hops.Count>0,"slime alert before damage");
                for(int i=0;i<9;i++) world.Chase();
                messageUntil=0; shot("slime-alert");
                for(int i=0;i<28;i++) world.Chase();
                shot("slime-hop");
                for(int i=0;i<6;i++) world.Chase();
                check(world.Level == 0 && world.Adjacent(s.Bed) && s.Health == 10, "respawn");
                ToggleBuild();
                shot("build");
                ToggleBuild();
                world.Visit(1128);
                Action<string> make = delegate(string id)
                {
                    Interact(DiveWorld.HomeBench);
                    int pick = plans.FindIndex(plan => plan.Id == id);
                    check(pick >= 0, "recipe " + id);
                    PickRow(pick);
                    CounterKey(Keys.Enter, false);
                    check(world.Job == 2, "start " + id);
                    shot(id);
                    for (int i = 0; i < 3; i++) { flash = 0; Work(target); }
                    check(world.Job < 0, "complete " + id);
                };
                make("batch");
                make("cut-sticks");
                make("chest");
                check(DiveWorld.Kit[selection] == DiveWorld.Chest, "select chest");
                world.Build(916, DiveWorld.Chest);
                check(world.Held("chest") == 1 && world.Kind(916) == "neoni-dining-set", "occupied tile");
                world.Build(1127, DiveWorld.Chest);
                check(world.Held("chest")==1 && world.Free(1127),"keep the workbench approach clear");
                world.Build(1228, DiveWorld.Chest);
                Interact(1228);
                check(counter == 1228, "open chest");
                int wood = s.Timber;
                CounterKey(Keys.G, true);
                check(s.Timber == 0 && world.Stored(1228, "log") == wood, "store wood");
                shot("chest-open");
                CounterKey(Keys.T, false);
                check(s.Timber == 1, "take one");
                Cancel();
                world.Give("lamp", 1);
                world.Visit(1129);
                world.Build(1229, DiveWorld.Lamp);
                Interact(1229);
                check(s.Lights.ContainsKey(1229), "switch");
                shot("lit");
                OpenCounter(-1);
                CounterKey(Keys.Right, false);
                shot("tools");
                Cancel();
                Interact(DiveWorld.HomeBench);
                CounterKey(Keys.Right, false);
                shot("bench-page-two");
                Cancel();
                Interact(DiveWorld.HomeBench);
                PickRow(plans.FindIndex(plan => plan.Id == "split-boards"));
                CounterKey(Keys.Enter, false);
                check(world.Job == 2, "start before cancellation");
                Work(target);
                Cancel();
                check(s.Timber == 1 && world.Job == -1, "cancelled work");
                using (Bitmap image = new Bitmap(558, 312))
                using (Graphics g = Graphics.FromImage(image))
                {
                    PointF offset = PointF.Empty;
                    session.Compact(g, image.Size, 2, ref offset, true);
                    image.Save(Path.Combine(output, "dive-follow.png"));
                }
                mapShot("garden");
                world.Visit(11715); shot("basement");
                world.Visit(21725); shot("upstairs");
                world.Visit(71419);
                Interact(71319);
                check(world.Shop == 0, "market counter");
                world.Give("carrot", 2);
                TownKey(Keys.D5);
                TownClick(0,93);
                check(s.Town[0].Done == 1, "deliver to Lucy");
                shot("trading");
                TownKey(Keys.D4);
                check(s.Town[0].Specials == 1, "special");
                Cancel();
                s.Boards = 12; s.Stone = 9; s.Bars = 3;
                for (int i = 2; i < 5; i++)
                {
                    world.Visit(DiveWorld.Doorsteps[i]);
                    Interact(DiveWorld.Sites[i]);
                    for (int stage = 0; stage < 4; stage++)
                    {
                        if (i==2)
                        {
                            check(world.Stage(i)==stage,"Construction sequence");
                            Cancel(); messageUntil=0; shot("repair-"+stage);
                            Interact(DiveWorld.Sites[i]);
                        }
                        TownKey(Keys.Enter);
                    }
                    check(world.Level == i+7 && !journal, "resident moved in");
                    mapShot("inside-" + i);
                }
                foreach (int loungeAisle in new[]{21616,101622,161522})
                    check(world.Free(loungeAisle) && world.Free(loungeAisle+1) && world.Kind(loungeAisle+100)=="neoni-coffee-table",
                        "walkable lounge aisle "+loungeAisle);
                check(world.Turn(101422)==1 && world.Free(101521) && world.Free(101519) &&
                    world.Free(101318) && world.Free(101617) && world.Kind(101717)=="neoni-low-bookshelf",
                    "garden lounge opens onto rug with one bookcase");
                check(world.Turn(111717)==2 && world.Turn(111722)==2 && world.Free(111617) &&
                    world.Free(111618) && world.Free(111622) && world.Free(111623),"clinic seats face clear floor");
                world.Visit(31620);
                mapShot("lane-full");
                CheckStreetScale(output);
                foreach (string kind in new[]{"cart","roses"})
                {
                    foreach (var piece in s.Pieces)
                        if (piece.Value==kind && world.TownMovable(piece.Key)) { moving=piece.Key; break; }
                    check(moving!=0 && BuildKind==kind,"Move "+kind);
                    for (int step=1;step<=4;step++)
                    {
                        RotateBuild();
                        check(turns==step%4,"Rotate "+kind);
                    }
                    moving=0;
                }
                OnKeyDown(new KeyEventArgs(Keys.M)); OnKeyUp(new KeyEventArgs(Keys.M));
                check(atlas!=null,"open map");
                shot("map");
                var clinic=places.Find(m=>m.At==s.Lots[4]);
                Point targetIcon=Project(new Point(clinic.Icon.X+clinic.Icon.Width/2,clinic.Icon.Y+clinic.Icon.Height/2));
                OnMouseMove(new MouseEventArgs(MouseButtons.None,0,targetIcon.X+Body.X,targetIcon.Y+Body.Y,0));
                check(MapHover()!=null && MapHover().Name=="Clinic","map hover");
                shot("map-hover");
                OnKeyDown(new KeyEventArgs(Keys.M)); OnKeyUp(new KeyEventArgs(Keys.M));
                check(atlas==null,"close map");
                int savedClock=s.Life.Clock;
                for (int laneTick=1;laneTick<=160;laneTick++)
                {
                    s.Life.Clock=laneTick;
                    world.ResidentStep();
                    for(int frame=0;frame<10;frame++) world.AnimateLife();
                    if (laneTick==25)
                    {
                        world.Visit(71419);
                        mapShot("market-orders");
                        Interact(71319);
                        check(world.Shop==0 && s.Town[0].Outside!=0,"unattended market");
                        TownKey(Keys.T);
                        check(talking<0,"chat at empty counter");
                        Cancel();
                    }
                    if (laneTick==119)
                    {
                        int ren=s.Town[2].Outside;
                        check(ren!=0,"Lee left for the mill");
                        foreach (int step in DiveWorld.Steps)
                            if (world.Free(ren+step) && world.Passage(ren,ren+step)) { world.Visit(ren+step); break; }
                        messageUntil=0;
                        shot("resident-walk");
                        Interact(ren);
                        check(journal && lot==2,"street request");
                        shot("resident-request");
                        TownClick(240,72);
                        check(talking==2,"start street conversation");
                        shot("chat-ren");
                        Cancel();
                        check(journal && s.Town[2].Chats==0,"chat cancellation");
                        TownKey(Keys.T);
                        OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                        check(s.Town[2].Reply==1 && s.Town[2].Hearts==1,"chat keyboard");
                        shot("chat-ren-reply");
                        Cancel();
                        TownKey(Keys.M); shot("resident-map");
                        Cancel(); Cancel();
                    }
                }
                check(s.Town[2].Arrived,"Lee reached the mill");
                world.Visit(31139);
                messageUntil=0;
                shot("mill-visit");
                for (int laneTick=161;laneTick<=750;laneTick++)
                {
                    s.Life.Clock=laneTick;
                    world.ResidentStep();
                    if (laneTick!=500 && laneTick!=680) continue;
                    for (int frame=0;frame<10;frame++) world.AnimateLife();
                    world.Visit(32925);
                    s.Facing=0;
                    messageUntil=0;
                    check(world.Free(s.Player) && world.Nearby()==world.Pavilion,"pavilion approach");
                    if (laneTick==500)
                    {
                        Interact(world.Nearby());
                        check(festival && !world.MarketOpen,"festival calendar");
                        shot("festival-calendar");
                        Cancel();
                        continue;
                    }
                    shot("festival-street");
                    for (int season=1;season<4;season++)
                    {
                        s.Life.Clock=laneTick+1500*season;
                        shot("festival-"+world.Season);
                    }
                    s.Life.Clock=laneTick;
                    for (int index=0;index<5;index++)
                    {
                        int at=s.Town[index].Outside;
                        check(world.AtStall(index),"market portrait at stall "+index);
                        foreach (int step in DiveWorld.Steps)
                        {
                            if (!world.Free(at+step)) continue;
                            world.Visit(at+step);
                            if (world.CanChat(index)) break;
                        }
                        StartChat(index);
                        check(talking==index,"market conversation "+index);
                        session.CheckMarketArt(index,delegate {
                            if (index==0) shot("chat-fallback");
                        });
                        Cancel();
                        StartChat(index);
                        shot("chat-market-"+index);
                        Cancel();
                    }
                    world.Visit(32925);
                    s.Facing=0;
                    OpenMap(); shot("festival-map"); Cancel();
                    OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                    check(festival && world.MarketOpen,"open night market");
                    shot("festival-stalls");
                    int money=s.Coins, seeds=s.Seeds;
                    FestivalClick(10,-70);
                    check(s.Seeds==seeds+8 && s.Coins==money-2,"spring seeds");
                    FestivalKey(Keys.D1);
                    check(s.Seeds==seeds+8 && s.Coins==money-2,"market stock limit");
                    world.Give("carrot",2);
                    FestivalKey(Keys.D6);
                    check(s.Coins==money+7,"festival crop");
                    shot("festival-trade");
                    Cancel();
                }
                check(s.Town[0].ParcelReady && !s.Town[2].ParcelReady,"daily supply unlock");
                world.Visit(91419);
                s.Facing=0;
                OnKeyDown(new KeyEventArgs(Keys.T)); OnKeyUp(new KeyEventArgs(Keys.T));
                check(talking==2 && world.Greeting(2).Contains("Axle"),"remembered reply at the counter");
                shot("chat-memory");
                Cancel();
                for (int index=0;index<5;index++)
                {
                    world.Visit(71419+10000*index);
                    StartChat(index);
                    check(talking==index && session.Portrait(index)!=null,"resident portrait "+index);
                    shot("chat-cast-"+index);
                    Cancel();
                    check(chatBackdrop==null,"release chat backdrop");
                }
                // Finish the simulated festivals before recording any more daily choices.
                s.Life.Clock=savedClock;
                for (int index=s.Town.Length;index<DiveWorld.NamesInTown.Length;index++)
                {
                    var guest=world.Speaker(index);
                    int at=guest.Outside;
                    check(at!=0 && world.SpeakerAt(at)==index,"street visitor "+index);
                    for(int face=0;face<4;face++)
                    {
                        int next=at-DiveWorld.Steps[face];
                        if (!world.Free(next) || !world.Passage(next,at) || world.SpeakerAt(next)>=0) continue;
                        world.Visit(next);
                        s.Facing=face;
                        break;
                    }
                    if (index==13) shot("street-luna");
                    OnKeyDown(new KeyEventArgs(Keys.T)); OnKeyUp(new KeyEventArgs(Keys.T));
                    check(talking==index && session.Portrait(index)!=null,"visitor card "+index);
                    shot("chat-cast-"+index);
                    ChatKey(index%2==0 ? Keys.D1 : Keys.D2);
                    check(world.Chatted(index) && guest.Hearts==1 && !world.Answer(index,0),"daily visitor heart "+index);
                    if (index==13) shot("chat-luna-reply");
                    Cancel();
                }
                world.Visit(91419);
                OpenJournal(0);
                shot("parcel-journal");
                Cancel();
                world.Visit(71419);
                Interact(71319);
                messageUntil=0;
                shot("parcel-counter");
                TownKey(Keys.T);
                check(talking==0,"chat through shop");
                shot("chat-pip");
                Cancel();
                check(world.Shop==0,"shop kept after conversation");
                int tomatoes=world.Held("tomato");
                TownClick(0,118);
                check(world.Held("tomato")==tomatoes+1 && !s.Town[0].ParcelReady,"counter pickup");
                TownKey(Keys.D6);
                check(world.Held("tomato")==tomatoes+1,"duplicate pickup");
                shot("parcel-collected");
                Cancel();
                world.Visit(71419);
                StartChat(0);
                var beforeChatSize=Size;
                Size=MinimumSize;
                shot("chat-small");
                OnMouseDown(mouse(MouseButtons.Left,1,Body.Width/4,Body.Height/2,0));
                check(talking==0 && !world.Chatted(0),"portrait click ignored");
                OnMouseDown(mouse(MouseButtons.Left,1,Body.Width*7/10,Body.Height/2+(int)(93*ChatScale(Body.Width,Body.Height)),0));
                check(s.Town[0].Hearts==2 && s.Town[0].Reply==0,"chat mouse and delivery hearts");
                Size=beforeChatSize;
                shot("chat-resized");
                OnMouseDown(mouse(MouseButtons.Left,1,Body.Width*7/10,Body.Height/2+(int)(173*ChatScale(Body.Width,Body.Height)),0));
                check(talking<0,"return from chat");
                OnKeyDown(new KeyEventArgs(Keys.K)); OnKeyUp(new KeyEventArgs(Keys.K));
                check(counter<0,"materials shortcut");
                Cancel();
                world.Visit(32757);
                shot("mill-farm");
                Interact(32556);
                check(counter==32556 && world.Kind(counter)==DiveWorld.Greenhouse,"greenhouse counter");
                int seedsBefore=s.Seeds;
                s.Seeds=3;
                CounterClick(-200,-60);
                CounterKey(Keys.I,false);
                CounterKey(Keys.Right,false);
                CounterKey(Keys.F,false);
                check(s.Seeds==1 && world.Tray(counter,0).Crop!=world.Tray(counter,1).Crop,"separate crops");
                world.Tray(counter,0).Due=DiveWorld.Now;
                messageUntil=0;
                shot("greenhouse");
                CounterClick(-200,-60);
                check(world.Used(counter)==1 && s.Seeds==3,"pick one slot");
                Cancel();
                s.Seeds=seedsBefore;
                world.Visit(31620);
                using (Bitmap frame = new Bitmap(ClientSize.Width,ClientSize.Height))
                using (Graphics canvas = Graphics.FromImage(frame))
                {
                    System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int i=0; i<60; i++) session.Scene(canvas,new Point(-580-i,-560),56,i,false);
                    File.WriteAllText(Path.Combine(output,"dive-render.txt"),watch.ElapsedMilliseconds + " ms for 60 cached town frames");
                    watch.Restart();
                    for (int i=0;i<60;i++) session.Scene(canvas,new Point(-900-i*9,-1050),88,i,false);
                    File.AppendAllText(Path.Combine(output,"dive-render.txt"),Environment.NewLine+watch.ElapsedMilliseconds+" ms for 60 panning frames at 88 px");
                }
                world.Visit(31020); messageUntil=0; shot("market-street");
                ToggleBuild();
                SelectPiece(3);
                int funds=s.Boards;
                s.Boards+=10;
                BuildClick(30821,false);
                check(world.Kind(30821)==DiveWorld.Stations[2],"Town placement "+world.Message);
                messageUntil=0;
                shot("town-build");
                BuildClick(30821,true);
                check(world.At(30821)==0 && s.Boards==funds+10,"Town placement refund");
                s.Boards=funds;
                ToggleBuild();
                world.Visit(33715); messageUntil=0; shot("woods");
                world.Visit(33748); messageUntil=0; shot("east-woods");
                world.Visit(31315); world.MoveHer(31416);
                int revision=world.Revision;
                check(world.Kind(31316)=="lantern" && s.Lights.ContainsKey(31316),"Public lantern");
                world.Use(31316); messageUntil=0; shot("lamp-off");
                check(!s.Lights.ContainsKey(31316) && world.Revision==revision,"Extinguish lantern");
                world.Use(31316); messageUntil=0; shot("lamp");
                check(s.Lights.ContainsKey(31316) && world.Revision==revision,"real-time street light");
                check(world.Relocate(31316,31216,"lantern",0) && s.Lights.ContainsKey(31216) &&
                    !s.Lights.ContainsKey(31316),"move lit lamp");
                shot("lamp-moved");
                check(world.Relocate(31216,31316,"lantern",0),"restore lamp");
                check(ViewZoom==80,"close camera");
                world.Visit(31729); world.MoveHer(31629); messageUntil=0; shot("clinic-walk");
                world.Visit(31123); world.MoveHer(31023); messageUntil=0; shot("cross-street");
                world.Visit(32425); world.MoveHer(32426); messageUntil=0; shot("home-walk");
                world.Visit(32449); world.MoveHer(32450); messageUntil=0; shot("garden-gates");
                world.Visit(32149); world.MoveHer(32150); messageUntil=0; shot("farm-track");
                world.Visit(31921); world.MoveHer(32021); messageUntil=0; shot("garden-fence");
                world.Visit(31136); world.MoveHer(31236); messageUntil=0; shot("mill-bridge");
                world.Visit(31116); world.MoveHer(31117); messageUntil=0; shot("tea-walk");
                world.Visit(31417); world.MoveHer(31419);
                world.Use(31317);
                check(world.Seated==31317 && s.Facing==DiveWorld.BenchFacing(world.Turn(world.At(world.Seated))),"Market bench");
                messageUntil=0; shot("park-seat");
                world.Use(31317);
                world.Visit(31709); world.MoveHer(31708); messageUntil=0; shot("board-scale");
                world.Visit(32856); world.MoveHer(32855); messageUntil=0; shot("farm-storage");
                world.Visit(30647); world.MoveHer(30646); messageUntil=0; shot("apple-grove");
                world.Visit(33510); world.MoveHer(33511); messageUntil=0; shot("maples");
                world.Visit(34925); world.MoveHer(34926); shot("bamboo");
                world.Visit(35111); world.MoveHer(35112); shot("bamboo-bend");
                world.Visit(33545); world.MoveHer(33546); shot("cedars");
                world.Visit(34952); world.MoveHer(34953); shot("wisteria");
                world.Visit(33919); world.MoveHer(33918); shot("maple-rest");
                world.Visit(34041); world.MoveHer(34042); shot("cedar-rest");
                world.Visit(34551); world.MoveHer(34550); shot("wisteria-rest");
                world.Visit(34636); world.MoveHer(34736); shot("wood-bridge");
                world.Visit(33536); world.MoveHer(33535);
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(world.CastTicks>0 && DiveWorld.Steps[s.Facing]==DiveWorld.CastDirection(33535),"cast from jetty");
                while(!world.Hooked) world.FishingStep();
                shot("fishing");
                int catchMeals=s.Meals;
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(world.CastTicks==0 && s.Meals==catchMeals+1,"reel in catch");
                check(DiveWorld.Docks.Length==2 && DiveWorld.Dock(36,40)<0 && DiveWorld.Water(36,40),
                    "open river between piers");
                foreach (int dock in DiveWorld.Docks)
                {
                    int outer=dock+(DiveWorld.CastDirection(dock)>0 ? 1 : 0);
                    world.Visit(outer); world.MoveHer(dock+1-(outer-dock));
                    messageUntil=0;
                    world.Fish();
                    check(DiveWorld.Steps[s.Facing]==DiveWorld.CastDirection(dock),"cast toward channel");
                    shot("pier-"+dock);
                }
                world.Visit(32714); world.MoveHer(32814); messageUntil=0; shot("well-scale");
                world.Visit(32326); world.MoveHer(32327); messageUntil=0; shot("door-scale");
                check(world.CottageRoom(30751)==16 && world.CottageRoom(0)==12,"mill and first cottage facades");
                world.Visit(31053); world.MoveHer(31152); messageUntil=0; shot("cottage-scale");
                world.Visit(32511); world.MoveHer(32510); messageUntil=0; shot("lotus-bank");
                world.Visit(32514); world.MoveHer(32513); messageUntil=0; shot("spring-walk");
                ToggleCloseView();
                check(ViewZoom==56 && s.Zoom==56,"return camera");
                world.Visit(33114); messageUntil=0; shot("glade");
                world.Visit(31136); messageUntil=0; shot("bridge");
                world.Visit(32235); world.MoveHer(32236); messageUntil=0; shot("south-bridge");
                world.Visit(32249); messageUntil=0; shot("fields");
                world.Visit(31053); messageUntil=0; shot("mill-cottage");
                world.Use(30751);
                check(world.Level==16,"Enter mill cottage");
                shot("inside-mill-cottage");
                world.Use(161820);
                check(world.Level==3 && s.Player==31053,"Return to farm gate");
                world.Visit(32825); shot("pavilion");
                world.Visit(31219); shot("canopy");
                shot("square");
                world.Visit(DiveWorld.HomeStep);
                shot("front-gate");
                // An open test terrace on the upper floor, outside the starter room.
                world.Visit(21208);
                world.MoveHer(21209);
                int boards=s.Boards, zoom=s.Zoom;
                s.Zoom=72;
                s.Boards=100;
                for (int y=7;y<=17;y++)
                    for (int x=1;x<=14;x++) s.Floors[20000+y*100+x]="wood-planks";
                world.Build(20903,"neoni-cafe-service-counter");
                world.Build(20906,DiveWorld.CounterTile);
                world.Build(20907,"neoni-straight-counter");
                world.Build(20909,"neoni-clinic-reception");
                world.Build(20911,"neoni-straight-counter");
                world.Build(21503,"neoni-cafe-booth");
                world.Build(21505,"neoni-cafe-booth");
                world.Build(21510,"neoni-public-bench");
                world.Build(21512,"neoni-public-bench");
                ToggleBuild();
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                world.Build(21107,DiveWorld.Desk);
                world.Build(21207,DiveWorld.OfficeChair);
                check(s.Tops.Count==0,"Blank surfaces at generation");
                check(world.Kind(21207)==DiveWorld.OfficeChair && world.CanFit(21207,DiveWorld.OfficeChair,0,21207),
                    "desk accepts a facing office chair");
                check(!world.CanFit(21003,"wall",0,0) && !world.CanFit(21003,"neoni-armchair",0,0) &&
                    world.CanFit(21003,"neoni-armchair",2,0),"counter requires clear floor or a facing seat");
                check(!world.CanFit(21610,"neoni-starter-refrigerator",0,0) &&
                    world.CanFit(21610,"neoni-coffee-table",0,0),"bench faces a table but not an appliance");
                int aisleBoards=s.Boards;
                world.BuildEdge(21207,21107,"apartment");
                check(s.Boards==aisleBoards && world.Passage(21207,21107),"do not wall off an existing seat");
                check(!world.CanFit(20108,"neoni-armchair",2,0) && world.CanFit(20108,"neoni-armchair",0,0),
                    "chairs face into the map");
                messageUntil=0;
                shot("clear-tops");
                ToggleBuild();
                CheckFloors();
                foreach (int scale in new[]{32,56,96})
                {
                    s.Zoom=scale;
                    shot("floor-"+scale);
                }
                s.Zoom=72;
                ToggleBuild();
                shot("floor-build");
                OnKeyDown(new KeyEventArgs(Keys.D0)); OnKeyUp(new KeyEventArgs(Keys.D0));
                Action<int> tool=delegate(int i)
                {
                    Rectangle button=SurfaceButton(i);
                    check(button.Right<=Body.Width && button.Bottom<=ToolBottom,"visible surface button "+i);
                    OnMouseDown(mouse(MouseButtons.Left,1,button.X+button.Width/2,button.Y+15,0));
                    check(selection==9+i,"Surface tool "+i);
                };
                place(21107,32);
                check(s.Tops.ContainsKey(21107) && s.Tops[21107].Kind==DiveWorld.Monitor && world.Kind(21207)==DiveWorld.OfficeChair,"Place monitor on desk");
                int beforeDecor=s.Boards;
                for (int k=0;k<4;k++)
                {
                    tool(k+8);
                    for (int r=0;r<k;r++) RotateBuild();
                    int spot=20903+k;
                    BuildClick(spot,false);
                    BuildClick(spot,false);
                    check(s.Tops[spot].Kind==DiveWorld.TableDecor[k] && s.Tops[spot].Turn==k &&
                        s.Boards==beforeDecor-k-1,"one upright decoration per surface");
                }
                messageUntil=0;
                shot("tabletop");
                for (int p=20903;p<=20906;p++) BuildClick(p,true);
                check(s.Tops.Count==1 && s.Boards==beforeDecor,"reclaim four tabletop pieces");
                for (int turn=0;turn<4;turn++)
                {
                    for (int k=0;k<6;k++)
                    {
                        tool(12+k);
                        for (int r=0;r<turn;r++) RotateBuild();
                        int spot=20903+k;
                        BuildClick(spot,false);
                        BuildClick(spot,false);
                        check(s.Tops[spot].Kind==DiveWorld.TableDecor[k+4] && s.Tops[spot].Turn==turn &&
                            s.Boards==beforeDecor-k-1,"one kitchen piece per surface");
                    }
                    messageUntil=0;
                    shot("kitchen-"+turn);
                    for (int p=20903;p<=20908;p++) BuildClick(p,true);
                    check(s.Tops.Count==1 && s.Boards==beforeDecor,"reclaim kitchen pieces");
                }
                tool(1); place(20905,30);
                tool(2); place(20907,30);
                tool(3); place(20903,30);
                tool(4); place(20904,30);
                tool(5); place(21108,30);
                tool(0); place(20909,30);
                check(s.Tops.Count==7 && world.Free(21009),"Monitor does not create chair");
                messageUntil=0;
                shot("surface-tools");
                OnKeyDown(new KeyEventArgs(Keys.D1)); OnKeyUp(new KeyEventArgs(Keys.D1));
                place(20909,30); place(20910,30);
                check(s.Tops.ContainsKey(20910) && !s.Tops.ContainsKey(20909),"Lift just monitor");
                place(21207,30); place(21210,30);
                check(world.Free(21207) && world.Kind(21210)==DiveWorld.OfficeChair && s.Tops.ContainsKey(21107),"Move just chair");
                ToggleBuild();
                messageUntil=0;
                shot("tops");
                world.Build(21210,"remove");
                world.Build(21107,"remove");
                world.Build(21108,"remove");
                world.Build(21107,"remove");
                ToggleBuild();
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                shot("terrace");
                OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                int wallStock=s.Boards;
                Func<MouseButtons,int,int,MouseEventArgs> vertex=(button,col,row)=>mouse(button,1,
                    origin.X+col*s.Zoom,origin.Y+row*s.Zoom,0);
                OnMouseDown(vertex(MouseButtons.Left,10,11));
                OnMouseUp(vertex(MouseButtons.Left,13,11));
                OnMouseDown(vertex(MouseButtons.Left,13,11));
                OnMouseUp(vertex(MouseButtons.Left,13,14));
                check(s.Boards==wallStock-6 && !world.Passage(21012,21112) && !world.Passage(21312,21313) &&
                    world.Passage(21412,21413) && world.Passage(21013,21113),"L corner snaps exactly");
                OnMouseDown(vertex(MouseButtons.Left,13,14));
                OnMouseUp(vertex(MouseButtons.Left,10,14));
                check(s.Boards==wallStock-9 && !world.Passage(21310,21410),"C corner reverse");
                shot("wall-corner");
                foreach (var button in new[] {MouseButtons.Right,MouseButtons.Left,MouseButtons.Right})
                {
                    OnMouseDown(vertex(button,10,11));
                    OnMouseMove(vertex(button,13,11));
                    OnMouseMove(vertex(button,13,14));
                    OnMouseUp(vertex(button,10,14));
                    check(s.Boards==wallStock-(button==MouseButtons.Left ? 9 : 0) &&
                        world.Passage(21112,21113)==(button==MouseButtons.Right),"Bent wall drag and refund");
                }
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                Func<MouseButtons,int,MouseEventArgs> tileEvent=(button,tile)=>mouse(button,1,
                    origin.X+DiveWorld.X(tile)*s.Zoom+36,origin.Y+DiveWorld.Y(tile)*s.Zoom+36,0);
                OnMouseDown(tileEvent(MouseButtons.Left,21103));
                OnMouseMove(tileEvent(MouseButtons.Left,21305));
                shot("area-drag");
                check(world.Free(21204),"Dry preview");
                OnMouseUp(tileEvent(MouseButtons.Left,21305));
                place(21106,36);
                OnKeyDown(new KeyEventArgs(Keys.D8)); OnKeyUp(new KeyEventArgs(Keys.D8));
                OnMouseDown(tileEvent(MouseButtons.Left,21313));
                OnMouseUp(tileEvent(MouseButtons.Left,21110));
                OnMouseDown(tileEvent(MouseButtons.Right,21211));
                OnMouseUp(tileEvent(MouseButtons.Right,21211));
                ToggleBuild();
                check(world.WaterMask(21204,DiveWorld.PoolTile)==15 && world.Free(21211),"Water and dry island");
                messageUntil=0;
                shot("connections");
                ToggleBuild();
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                shot("pool-tool");
                place(21206,32);
                check(world.Kind(21206)==DiveWorld.PoolTile,"Pool placement");
                ToggleBuild();
                world.Visit(21207);
                OnKeyDown(new KeyEventArgs(Keys.A));
                WalkFrame(TurnDelay);
                WalkFrame(52);
                float entry=session.Immersion(s.Player,world.Previous);
                OnKeyDown(new KeyEventArgs(Keys.D));
                check(entry>0 && entry<1 && world.StepLeft==52 &&
                    Math.Abs(entry-session.Immersion(s.Player,world.Previous))<.001,"Reverse shoreline crossing");
                Release();
                world.Visit(21207);
                OnKeyDown(new KeyEventArgs(Keys.A));
                WalkFrame(TurnDelay);
                WalkFrame(DiveWorld.SwimDuration);
                WalkFrame(DiveWorld.SwimDuration);
                OnKeyUp(new KeyEventArgs(Keys.A));
                WalkFrame(DiveWorld.SwimDuration);
                check(s.Player==21204 && s.Her==21205 && world.InWater(s.Her),"Swim together");
                messageUntil=0;
                shot("swim");
                world.Visit(21009);
                check(world.Move(2) && world.Move(1) && world.Move(1),"Pond entry");
                Release();
                shot("pond-swim");
                OnKeyDown(new KeyEventArgs(Keys.C)); OnKeyUp(new KeyEventArgs(Keys.C));
                check(!world.Life.Follow && DiveWorld.Z(s.Her)==0 && world.Level==2,"Send home alone");
                using (Bitmap image=new Bitmap(558,312))
                using (Graphics g=Graphics.FromImage(image))
                {
                    PointF offset=PointF.Empty;
                    session.Compact(g,image.Size,2,ref offset,true);
                    image.Save(Path.Combine(output,"dive-apart.png"));
                }
                int[] henRun={2227,2326,2225,2226,2327,2325,2127,2126};
                world.Visit(Array.Find(henRun,p=>world.Pasture(DiveWorld.Hen,p)));
                s.Zoom=64; messageUntil=0;
                check(world.Kind(1925)==DiveWorld.Coop && world.Owned(6)==1,"Starter pens");
                shot("pens");
                ToggleBuild();
                SelectPiece(-selection);
                var bird=s.Life.Animals.Find(a=>a.Type==DiveWorld.Rooster);
                BuildClick(bird.At,false);
                check(MovingAnimal!=null && MovingAnimal.Type==DiveWorld.Rooster,"Pick up rooster");
                int grass=Array.Find(henRun,p=>world.Pasture(DiveWorld.Rooster,p));
                BuildClick(grass,false);
                check(grass!=0 && world.AnimalAt(grass)==bird && bird.Home==grass,"Move rooster");
                selection=Array.IndexOf(ActiveKit,DiveWorld.Coop);
                RotateBuild();
                check(turns==1,"Turn coop");
                ToggleBuild();
                int time=s.Life.Clock;
                world.Visit(2326);
                s.Life.Clock=315; shot("rain");
                world.Visit(31517); shot("market-rain");
                messageUntil=0;
                for (int season=0;season<4;season++)
                {
                    s.Life.Clock=season*1500+20;
                    shot("season-"+season);
                }
                world.Visit(30647); shot("orchard-winter");
                world.Visit(30620); shot("mine-winter");
                world.Visit(31040); shot("mill-winter");
                world.Visit(33510); shot("cliff-winter");
                world.Visit(30620); s.Life.Clock=20; shot("mine-thaw");
                s.Life.Clock=4520;
                world.Visit(westBed+3); shot("garden-winter");
                session.CheckSeasonViews(output);
                world.Visit(2326);
                while (!world.Snowing && s.Life.Clock<5250) s.Life.Clock++;
                check(world.Snowing && !world.Raining,"Winter weather");
                shot("snow");
                OpenBasket(); shot("season-bag"); Cancel();
                s.Life.Clock=time;
                world.Visit(2219);
                s.Coins=16;
                shot("garden-care");
                int[] spots={2119,2217,2221,2316,2223,2317,2318};
                for (int i=0;i<spots.Length;i++)
                {
                    int previous=world.Owned(i);
                    OnKeyDown(new KeyEventArgs(Keys.P)); OnKeyUp(new KeyEventArgs(Keys.P));
                    check(household,"Open household");
                    OnMouseDown(mouse(MouseButtons.Left,1,Body.Width/2-252+i*84,Body.Height/2+39,0));
                    OnMouseDown(tileEvent(MouseButtons.Left,spots[i]));
                    check(world.Owned(i)==previous+1,"Place "+DiveWorld.Breeds[i]+" "+world.Message);
                }
                OnMouseDown(tileEvent(MouseButtons.Left,2119));
                check(world.AnimalAt(2119).Loved>0 && world.AnimalAt(2119).Attention==s.Player,"Pet the cat");
                messageUntil=0;
                shot("farm");
                session.CheckPetSteps(output);
                session.CheckResidentLooks(output);
                OnKeyDown(new KeyEventArgs(Keys.P)); OnKeyUp(new KeyEventArgs(Keys.P));
                var hen=s.Life.Animals.Find(a=>a.Type==DiveWorld.Hen);
                var cow=s.Life.Animals.Find(a=>a.Type==3);
                s.Life.Clock=Math.Max(1,s.Life.Clock);
                hen.Ready=cow.Ready=s.Life.Clock;
                int eggs=s.Life.Eggs, milk=s.Life.Milk;
                shot("household");
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(s.Life.Eggs==eggs+1 && s.Life.Milk==milk+1 && world.ProduceReady==0,"Farm basket");
                Cancel();
                session.CheckWardrobes();
                session.CheckWalkingOutfits(output);
                session.CheckParty(output);
                int visitClock=s.Life.Clock;
                var previousMonsters=s.Monsters;
                try
                {
                    // Stage a short rest on an existing public bench. The saved
                    // position stays on the walkable approach, never inside furniture.
                    bool triedBench=false;
                    foreach (var piece in s.Pieces)
                    {
                        if (piece.Value!="neoni-public-bench" || DiveWorld.Z(piece.Key)!=3) continue;
                        int seat=piece.Key;
                        foreach (int d in DiveWorld.Steps)
                        {
                            int approach=seat+d, watcher=seat+2*d;
                            if (!world.Free(approach) || !world.Free(watcher) ||
                                !world.Passage(approach,seat) || !world.Passage(approach,watcher) ||
                                world.SpeakerAt(approach)>=0 || world.SpeakerAt(watcher)>=0) continue;
                            const int sitter=13;
                            var seated=world.Speaker(sitter);
                            int oldSpot=seated.Outside,oldMotion=seated.Motion,oldBench=seated.Bench;
                            try
                            {
                                world.Visit(watcher);
                                s.Life.Clock=31;
                                seated.Outside=approach;
                                seated.Motion=0;
                                if (!world.RestOnBench(seated,sitter,false)) continue;
                                int actual=world.BenchSeat(seated);
                                check(actual!=0 && world.SpeakerAt(actual)==sitter && world.CanChat(sitter),"seated neighbour");
                                s.Facing=Array.IndexOf(DiveWorld.Steps,-d);
                                messageUntil=0;
                                shot("bench-rest");
                                Interact(actual);
                                check(talking==sitter,"chat on bench");
                                Cancel();
                                Interact(world.Nearby());
                                check(talking==sitter,"chat from bench approach");
                                Cancel();
                                s.Life.Clock=85;
                                check(!world.RestOnBench(seated,sitter,false) && world.BenchSeat(seated)==0,"leave the bench");
                                triedBench=true;
                            }
                            finally
                            {
                                seated.Bench=oldBench;
                                seated.Outside=oldSpot;
                                seated.Motion=oldMotion;
                            }
                            if (triedBench) break;
                        }
                        if (triedBench) break;
                    }
                    check(triedBench,"usable public bench");
                    s.Life.Clock=315;
                    check(world.Raining && session.WalkStyle()==2,"rain outfit");
                    s.Life.Clock=6*750;
                    while (!world.Snowing && s.Life.Clock<6*750+550) s.Life.Clock++;
                    check(world.Snowing && session.WalkStyle()==2,"snow outfit");
                    s.Life.Clock=2*750;
                    check(session.WalkStyle()==1,"summer daylight outfit");
                    s.Life.Clock=750+DiveWorld.MarketStart+8;
                    world.Visit(32925);
                    check(world.Fireworks && !world.MarketOpen,"fireworks between markets");
                    check(session.WalkStyle()==0,"walking at fireworks");
                    messageUntil=0;
                    shot("fireworks");
                    // Walk both visitors to the river on the live street graph.
                    for (int step=0;step<80;step++)
                    {
                        s.Life.Clock=750+DiveWorld.MarketStart+8+step;
                        foreach (var walker in s.Visitors) walker.Motion=0;
                        world.VisitLane(false);
                    }
                    int host=world.SpeakerAt(world.MeetingPoint(0));
                    check(host>=s.Town.Length && world.AtMeeting(host),"reachable fireworks meeting");
                    var hostData=world.Speaker(host);
                    int oldReply=hostData.Reply, priorCount=hostData.Chats, priorDay=hostData.ChatDay;
                    world.Visit(world.MeetingPoint(0)+1);
                    messageUntil=0;
                    shot("river-gathering");
                    calendar=true; shot("calendar");
                    roster=true; shot("jobs"); roster=calendar=false;
                    OpenMap(); shot("gathering-map"); Cancel();
                    StartChat(host);
                    check(talking==host,"gathering conversation");
                    int dress=chatDress;
                    ChatKey(Keys.Y); shot("social");
                    ChatKey(Keys.D3);
                    check(social==5 && workReply!="" && dress==chatDress,"ask today's plans");
                    ChatKey(Keys.D4);
                    ChatKey(Keys.D1); shot("plans");
                    ChatKey(Keys.D4); ChatKey(Keys.Y);
                    check(social==0,"return from plans");
                    if (!world.Chatted(host)) ChatKey(Keys.D1);
                    int reply=hostData.Reply;
                    shot("invite");
                    ChatKey(Keys.Y); ChatKey(Keys.D3); shot("ask-today");
                    ChatKey(Keys.D3);
                    check(outing==4 && dress==chatDress && hostData.Dress==dress,"invite to fireworks in same outfit");
                    var fireworksChat=DiveWorld.Outings[outing];
                    check(fireworksChat.Answers[0]=="Watch the sky with me." &&
                        fireworksChat.Reactions[0].StartsWith("I lost count") &&
                        fireworksChat.Answers[1]=="Let's watch the reflection." &&
                        fireworksChat.Reactions[1].StartsWith("Every ripple"),"fireworks dialogue order");
                    // Preview every heading against one stable backdrop. No chat actions
                    // or rewards during the preview. Restore the real outing before input.
                    int activeOuting=outing;
                    try
                    {
                        for (int preview=0;preview<DiveWorld.Outings.Length;preview++)
                        {
                            outing=preview;
                            RefreshConversation();
                            using (var sample=new Bitmap(800,480))
                            using (var draw=Graphics.FromImage(sample))
                            {
                                ChatPanel(draw,800,480,48);
                                sample.Save(Path.Combine(output,"dive-outing-preview-"+preview+".png"));
                            }
                        }
                    }
                    finally { outing=activeOuting; RefreshConversation(); }
                    shot("outing");
                    ChatKey(Keys.D2);
                    check(hostData.OutingReply==1 && hostData.OutingDay==world.Life.Day &&
                        hostData.Reply==reply && hostData.Memories==16 && !world.JoinOuting(host,4,0),
                        "separate outing reply, only once");
                    shot("outing-reply");
                    Cancel();
                    hostData.Reply=oldReply;
                    hostData.Chats=priorCount;
                    hostData.ChatDay=priorDay;
                    hostData.OutingDay=hostData.Outing=hostData.OutingReply=hostData.Memories=0;
                    for (int night=1;night<=2;night++)
                    {
                        s.Life.Clock=night*750+DiveWorld.MarketStart+8;
                        check(session.WalkStyle()==night-1,"pavilion outfit");
                        int id=13;
                        int location=world.Speaker(id).Outside;
                        foreach (int d in DiveWorld.Steps)
                            if (world.Free(location+d) && world.Passage(location,location+d))
                            { world.Visit(location+d); break; }
                        var person=world.Speaker(id);
                        int oldDay=person.ChatDay,oldCount=person.Chats,oldChoice=person.Reply;
                        person.ChatDay=0;
                        StartChat(id);
                        check(talking==id,"event visitor");
                        string name=night==1 ? "fireworks" : "summer";
                        shot(name+"-hello");
                        ChatKey(night==1 ? Keys.D1 : Keys.D2);
                        check(world.Chatted(id) && person.Reply==night-1,"answer during "+name);
                        shot(name+"-reply");
                        Cancel();
                        StartChat(id);
                        check(talking==id && world.Chatted(id) && world.Conversation(id)!=null,"reopen during "+name);
                        Cancel();
                        person.ChatDay=oldDay;
                        person.Chats=oldCount;
                        person.Reply=oldChoice;
                    }
                    s.Life.Clock=0;
                    s.Monsters=new Dictionary<int,int>();
                    world.Visit(42220);
                    s.Monsters.Add(42221,1);
                    world.RoomVisit();
                    check(world.GuestIndex<0 && world.Guest.Outside==0,"no visitors near live slimes");
                    s.Monsters.Clear();
                    s.Monsters.Add(52211,1);
                    world.RoomVisit();
                    foreach (int visitEntry in new[]{42220,2120,71720,11715,21725})
                    {
                        world.Visit(visitEntry);
                        int id=world.GuestIndex,at=world.Guest.Outside;
                        if (world.Cave) check(session.WalkStyle()==2,"walking in cave");
                        if (world.Level==7) check(session.WalkStyle()==3,"casual inside shop");
                        check(id>=0 && DiveWorld.Z(at)==world.Level && world.SpeakerAt(at)==id &&
                            !s.Travel.ContainsValue(at),"available guest at "+visitEntry);
                        foreach (int step in DiveWorld.Steps)
                        {
                            if (!world.Free(at+step) || !world.Passage(at,at+step)) continue;
                            world.Visit(at+step);
                            if (world.CanChat(id)) break;
                        }
                        check(world.CanChat(id),"approach guest at "+visitEntry);
                        messageUntil=0;
                        shot("visit-"+world.Level);
                        var guest=world.Speaker(id);
                        int previousDay=guest.ChatDay;
                        guest.ChatDay=0;
                        Interact(world.Guest.Outside);
                        check(talking==id,"talk to visitor at "+visitEntry);
                        int frame;
                        check(session.ChatPortrait(id,out frame)!=null && (!world.Cave || frame==2),"cave outfit");
                        shot("visit-chat-"+world.Level);
                        if (world.Cave)
                        {
                            int oldCount=guest.Chats,oldChoice=guest.Reply;
                            ChatKey(Keys.D1);
                            check(world.Chatted(id) && session.ChatPortrait(id,out frame)!=null && frame==2,"reply in cave");
                            shot("visit-reply-"+world.Level);
                            ChatKey(Keys.D3);
                            check(talking<0 && world.DrillTicks>0 && world.DrillWeapon==0,"sword demonstration");
                            for(int beat=0;beat<24;beat++) world.AnimateLife();
                            StartChat(id);
                            ChatKey(Keys.D4);
                            check(talking<0 && world.DrillTicks>0 && world.DrillWeapon==1,"magic demonstration");
                            for(int beat=0;beat<24;beat++) world.AnimateLife();
                            guest.Chats=oldCount;
                            guest.Reply=oldChoice;
                        }
                        if (talking>=0) Cancel();
                        guest.ChatDay=previousDay;
                    }
                }
                finally
                {
                    s.Life.Clock=visitClock;
                    s.Monsters=previousMonsters;
                }
                s.Boards=boards;
                s.Zoom=zoom;
                world.ReturnHome();
                SaveTown();
                check(!saveFailed, "saving");
            }
        }
    }
}
#endif
