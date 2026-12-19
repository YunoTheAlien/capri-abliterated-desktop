using System;
using System.Collections.Generic;
using System.Drawing;

namespace CapriDesktop
{
    internal sealed partial class DiveWorld
    {
        internal static readonly string[] Landmarks = { "mill", "arbour", "cart", "well", "apple", "crates", "roses", "guidepost" };
        internal static readonly Size[] GardenSizes = { new Size(5,5), new Size(4,3), new Size(2,2), new Size(2,2),
            new Size(1,1), new Size(2,1), new Size(2,1), new Size(1,1) };

        internal static double RiverX(double y)
        {
            // Straight banks under the full deck, including the lower row.
            // Keep the meanders outside the abutments.
            foreach (int top in Crossings)
                if (y>=top-1 && y<=top+BridgeRows+1) return BridgeLeft+BridgeWidth/2.0;
            return 36.1 + .82 * Math.Sin((y-11.5)*Math.PI/10) + .24 * Math.Sin((y-11.5)*Math.PI/5);
        }

        internal const int BridgeLeft=34, BridgeWidth=4, BridgeRows=2;
        internal static readonly int[] Crossings={11,21,46};

        internal static readonly string[] ForestNames={"Ember Maples","Jade Bamboo","Mist Cedars","Wisteria Vale"};
        internal static int Forest(int x,int y)
        {
            return (x<36 ? 0 : 2)+(y>=42 ? 1 : 0);
        }
        internal string RegionName
        {
            get
            {
                if (Level==3 && X(S.Player)>60) return Y(S.Player)<29 ? "Mulberry Green" : "Mulberry Orchard";
                if (Level!=3 || Y(S.Player)<31) return Areas[Level];
                int tile=FishingDock<0 ? S.Player : Docks[FishingDock];
                return ForestNames[Forest(X(tile),Y(tile))];
            }
        }

        // Northwest corners. Each landing covers two rows and two columns.
        internal static readonly int[] Docks={33535,35134};
        // Point from the bank towards the channel, using the deck centre.
        internal static int CastDirection(int dock)
        {
            if (dock==Jetty) return -1;
            return X(dock)+1 < RiverX(Y(dock)+1) ? 1 : -1;
        }
        internal static readonly string[][] FishNames={new[] {"Copper trout","Silver dace"},new[] {"Moon carp"}};
        internal static int Dock(int x,int y)
        {
            for(int i=0;i<Docks.Length;i++)
                if ((uint)(y-Y(Docks[i]))<2 && (uint)(x-X(Docks[i]))<2) return i;
            return -1;
        }
        // Only town piers cut openings in river collision.
        internal const int Harbour=17, Jetty=171615, Trail=170215;
        private static readonly string[] SeaFish={"Lantern bream","Blue mackerel"};
        internal static bool CoastGround(int p)
        {
            int x=X(p),y=Y(p);
            if (x==15 || x==16) return y>=1 && y<=17;
            return y==5 ? x>=5 && x<=26 : y>=6 && y<=9 && x>=2 && x<=29;
        }
        internal bool Crossing
        {
            get
            {
                if (CastTicks!=0) return false;
                if (Level==3) return S.Facing==2 && (S.Player==Docks[1]+100 || S.Player==Docks[1]+101);
                return Level==Harbour && ((S.Facing==0 && Y(S.Player)<=2) || Boarding);
            }
        }
        internal bool Boarding
        {
            get { return Level==Harbour && X(S.Player)==16 && Y(S.Player)>=12 && Y(S.Player)<=15 && S.Facing==1; }
        }
        private void CrossBay()
        {
            bool outbound=Level==3;
            Visit(outbound ? Trail+X(S.Player)-X(Docks[1]) : Docks[1]+X(S.Player)-X(Trail));
            S.Facing=outbound ? 2 : 0;
        }
        internal int FishingDock
        {
            get
            {
                if (Crossing) return -1;
                if (Level==Harbour) return Y(S.Player)>=16 ? 2 : -1;
                return Level==3 ? Dock(X(S.Player),Y(S.Player)) : -1;
            }
        }
        internal int FishingSpot { get { return Level==Harbour ? Jetty : Docks[FishingDock]; } }
        internal int CastTicks, Bite;
        internal bool Hooked { get { return CastTicks>0 && CastTicks>=Bite; } }
        internal string RodHint { get { return CastTicks==0 ? "F   Cast" : Hooked ? "F   Reel!" : "Watch the float"; } }

        internal void Fish()
        {
            int i=FishingDock;
            if (i<0) return;
            if (CastTicks==0)
            {
                S.Facing=CastDirection(FishingSpot)>0 ? 1 : 3;
                Dirty=true;
                CastTicks=1;
                Bite=random.Next(38,85);
                return;
            }
            if (Hooked)
            {
                S.Meals++;
                S.Coins+=3;
                Dirty=true;
                string[] catchPool=i==2 ? SeaFish : FishNames[i];
                string catchName=catchPool[random.Next(catchPool.Length)];
                bool share=FishingPartner(1);
                if (share) Life.FarmStock[1]++;
                Message=catchName+"    +1 meal    +3 coins"+(share ? "    +1 for the inn" : "");
            }
            else Message="Too early";
            CastTicks=0;
        }

        private bool FishingPartner(int choice)
        {
            int i=Life.MeetWho;
            if (FishingDock!=0 || !BookedNow(i) || OutingFor(i)!=8) return false;
            var n=Speaker(i);
            return n.OutingDay==Life.Day && n.Outing==8 && n.OutingReply==choice;
        }

        internal bool FishingStep()
        {
            if (CastTicks==0 || ++CastTicks<Bite+(RiverRod ? 58 : 38)+(FishingPartner(0) ? 18 : 0)) return false;
            CastTicks=0;
            Message="It got away";
            return true;
        }

        internal static bool Water(int x, int y)
        {
            if (Dock(x,y)>=0) return false;
            foreach (int top in Crossings)
            {
                if (y>=top && y<top+BridgeRows) return false;
                if (y==top-1 || y==top+BridgeRows) return x>=BridgeLeft && x<BridgeLeft+BridgeWidth;
            }
            return Math.Abs(x + .5 - RiverX(y + .5)) < 1.82;
        }

        private void Riverside()
        {
            // Keep the original shop entrances and the progress on both sides of them.
            foreach (int p in new List<int>(S.Pieces.Keys))
                if (Z(p) == 3 && Kind(p) == "canopy") Remove(p);
            Put(30538, "mill"); Put(32623,"arbour"); Put(30905,"cart");
            Put(32615, "well");
            foreach (int p in new[] { 31032,32331,32419,31506,31339 }) Put(p,"guidepost");
            foreach (int p in new[] { 32523,32526,32922,32926,32718,32814,31038,31939,32708,32004 }) Put(p,"roses");
            foreach (int p in new[] { 31033,31042,31338,32033,32039,32338,32821,32827,32414,32712 }) Put(p,"lantern");
            if (Level == 3 && (!Free(S.Player) || !Free(S.Her))) Visit(HomeStep);
            Dirty = true;
        }

        private void Landmark(int at, string kind)
        {
            if (kind=="guidepost" && X(at)>60)
            {
                Message="Mulberry Green    Town hall and joinery east    Orchard south";
                return;
            }
            if (kind == "mill")
            {
                if (Count(S.Crop) == 0) { Message = "Choose a crop in your bag to trade for seeds"; return; }
                Add(S.Crop,-1);
                S.Seeds += 3;
                Message = "Watermill    •    Traded one " + Food[S.Crop] + " for 3 seeds";
                Dirty = true;
            }
            else if (kind == "well" && !S.Due.ContainsKey(at) && S.Health < 10)
            {
                S.Health = Math.Min(10,S.Health+2);
                S.Due[at] = Now+60;
                Message = "Spring water    •    " + S.Health + "/10 health";
                Dirty = true;
            }
            else if (kind == "cart") Message = "Lucy sells seeds just south of here. Press J for today's requests.";
            else if (kind == "arbour") Message = "Blossom pavilion    •    Hold E beside her to talk";
            else if (kind == "guidepost") Message = "Cave north   •   Market west   •   Mill east   •   Spring south";
        }
    }
}
