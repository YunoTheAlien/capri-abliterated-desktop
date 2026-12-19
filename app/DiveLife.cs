using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CapriDesktop
{
    [DataContract]
    internal sealed class DiveAnimal
    {
        [DataMember] internal int Type, Home, At, Cared, Ready, Loved, Coat;
        internal int From, Motion, Attention;
        internal bool Left;
    }

    [DataContract]
    internal sealed class DiveLife
    {
        [DataMember] internal bool Follow, Branches, Pens;
        [DataMember] internal int Health=10, Clock, Worked, Milk, Wool, Eggs;
        [DataMember(EmitDefaultValue=false)] internal int MarketDay, MarketTrades;
        [DataMember(EmitDefaultValue=false)] internal int DateSlot, Host, Invitee, SharedSlot;
        [DataMember(EmitDefaultValue=false)] internal int[] FarmStock;
        [DataMember(EmitDefaultValue=false)] internal int BrewDay, BrewReady, BrewCups;
        [DataMember(EmitDefaultValue=false)] internal int HarvestDay;
        [DataMember(EmitDefaultValue=false)] internal int MeetDay, MeetWho, MeetKind, ReadyDay;
        [DataMember(EmitDefaultValue=false)] internal int BreakDay, BreakHost, BreakFriend, BreakAt, TogetherSince, SharedDay;
        [DataMember(EmitDefaultValue=false)] internal bool Lunch;
        [DataMember(EmitDefaultValue=false)] internal int RestSteps;
        [DataMember(EmitDefaultValue=false)] internal HashSet<int> MarketBeds;
        [DataMember] internal List<DiveAnimal> Animals=new List<DiveAnimal>();
        internal int Day { get { return Clock/750+1; } }
    }

    internal sealed partial class DiveWorld
    {
        internal static readonly string[] Breeds={"Tuxedo cat","Ginger cat","German shepherd","Cow","Sheep","Hen","Rooster"};
        internal DiveLife Life { get { return S.Life; } }
        internal string Activity="At home";
        internal int HerMotion, HerStrike, HerHurt;
        internal int DefendFace, DefendWeapon, DefendTarget;
        internal int HerSpan=10;
        internal float LifeFraction;
        private int pause, breakIndex;
        internal bool Together { get { return Life.Follow && Z(S.Her)==Level; } }

        internal const string Coop="chicken-coop", Byre="livestock-shelter", FarmGate="pasture-gate",
            Hay="hay-trough", WaterTub="water-trough";
        internal const int Hen=5, Rooster=6;

        internal static bool FarmPiece(string kind)
        {
            return kind==Coop || kind==Byre || kind==FarmGate || kind==Hay || kind==WaterTub;
        }

        // Upgrade only the starter coop on untouched grass. Stored provisions
        // stay keyed to the same anchor. Never rebuild a pen after a player edit.
        private void StarterPens()
        {
            if (Life.Pens) return;
            Life.Pens=true;
            Dirty=true;
            // Earlier saves had a single coat. Give an existing herd the
            // same alternating colours as new adoptions, once per save.
            int cattle=0,sheep=0;
            foreach (var a in Life.Animals)
            {
                if (a.Type==3) a.Coat=cattle++%2;
                if (a.Type==4) a.Coat=sheep++%2;
            }
            if (Kind(1925)!="neoni-henhouse-closed" || At(1925)!=1925 || Turn(1925)!=0) return;
            var wild=new List<int>();
            for (int y=19;y<=24;y++)
                for (int x=24;x<=33;x++)
                {
                    int p=Cell(0,x,y);
                    if (p==S.Player || p==S.Her) { Life.Pens=false; return; }
                    if (Reserved(p) || S.Floors.ContainsKey(p) || S.Tops.ContainsKey(p)) return;
                    foreach (int step in Steps)
                        if (S.Edges.ContainsKey(Edge(p,p+step))) return;
                    if (At(p)==0 || At(p)==1925) continue;
                    if (Kind(p)!="shrub" && Kind(p)!="tree" && Kind(p)!="stone") return;
                    wild.Add(p);
                }
            if (Kind(2528)=="stone" && !Reserved(2528)) wild.Add(2528);
            foreach (int p in wild)
            {
                string kind=Kind(p);
                Remove(p);
                S.Regrowth.Add(new DiveGrowth {Origin=p,Kind=kind,Due=Now+60});
            }
            Remove(1925);
            Put(1925,Coop);
            Put(1929,Byre);
            for (int y=19;y<24;y++)
                foreach (int x in new[]{24,28,33}) Put(Cell(0,x,y),"picket");
            for (int x=24;x<=33;x++) Put(2400+x,x==26 || x==30 ? FarmGate : "picket");
            Put(2125,WaterTub);
            Put(2131,Hay);
            if (Owned(Hen)==0) { SettleAnimal(Hen,2226); SettleAnimal(Hen,2327); }
            if (Owned(Rooster)==0) SettleAnimal(Rooster,2127);
            if (Owned(3)==0) { SettleAnimal(3,2129); SettleAnimal(3,2231); }
            if (Owned(4)==0) { SettleAnimal(4,2332); SettleAnimal(4,2329); }
        }

        private void SettleAnimal(int type,int p)
        {
            Life.Animals.Add(new DiveAnimal {Type=type,Home=p,At=p,Coat=NextCoat(type)});
        }

        // One weather pattern per active day. Reloading or visiting another
        // floor never rerolls the sky or speeds up a watered plant twice.
        internal int Cloud
        {
            get
            {
                int day=Life.Day;
                int middle=day==1 ? 315 : 200+Scatter(day,19,7)%340;
                int distance=Math.Abs(Life.Clock%750-middle);
                int cover=Math.Max(0,Math.Min(100,(160-distance)*2));
                return day%4==0 ? 0 : day%4==2 ? cover/2 : cover;
            }
        }
        // The festival calendar looks ahead at closing time. Fields keep the
        // current season until the end of its second full day.
        internal int GrowingSeason { get { return (Life.Day-1)/2%4; } }
        internal static readonly string[] Seasons={"Spring","Summer","Autumn","Winter"};
        internal string SeasonName { get { return Seasons[GrowingSeason]; } }
        internal bool Raining { get { return GrowingSeason!=3 && Cloud>=80; } }
        internal bool Snowing { get { return GrowingSeason==3 && Cloud>=80; } }
        internal string Sky { get { return Snowing ? "Snow" : Raining ? "Rain" : Cloud>=25 ? "Cloudy" : "Clear"; } }

        private int roofRevision=-1;
        private readonly HashSet<int> outside=new HashSet<int>();

        // Trace open sky from outside the house. Closed rooms include their
        // doorway edges, while outdoor paths and decks still receive rain.
        internal bool Covered(int p)
        {
            if (Z(p)==3) return false;
            if (Z(p)!=0) return true;
            if (roofRevision!=Revision)
            {
                outside.Clear();
                var queue=new Queue<int>();
                for (int x=1;x<=39;x++)
                {
                    queue.Enqueue(100+x);
                    outside.Add(100+x);
                }
                while (queue.Count>0)
                {
                    int a=queue.Dequeue();
                    foreach (int step in Steps)
                    {
                        int b=a+step;
                        string boundary;
                        if (!Inside(b) || outside.Contains(b) ||
                            (S.Edges.TryGetValue(Edge(a,b),out boundary) && boundary!=DeckRail)) continue;
                        if (Kind(b)=="wall" || Kind(b)=="open-oak-door") continue;
                        outside.Add(b);
                        queue.Enqueue(b);
                    }
                }
                roofRevision=Revision;
            }
            return !outside.Contains(p);
        }

        private void WaterOpenFields()
        {
            if (Life.Clock%4!=0 || Cloud<80) return;
            foreach (var plant in S.Plantings)
            {
                int at=plant.Key;
                if (Covered(at) || S.Watered.ContainsKey(at) || Kind(at)!="neoni-grow-bed-seedlings" || !S.Due.ContainsKey(at)) continue;
                WaterCrop(at);
                ResourceRevision++;
                Dirty=true;
            }
        }

        internal DiveAnimal AnimalAt(int p)
        {
            foreach (var a in Life.Animals) if (a.At==p) return a;
            return null;
        }

        internal int Owned(int type)
        {
            int n=0;
            foreach (var a in Life.Animals) if (a.Type==type) n++;
            return n;
        }

        internal int NextCoat(int type)
        {
            return type==3 || type==4 ? Owned(type)%2 : 0;
        }

        internal bool Pasture(int type,int p)
        {
            return Z(p)==0 && Free(p) && At(p)==0 && !Reserved(p) && AnimalAt(p)==null &&
                (type<3 || !S.Floors.ContainsKey(p));
        }

        internal bool MoveAnimal(int from,int to)
        {
            DiveAnimal a=AnimalAt(from);
            if (a==null || Level!=0 || !Pasture(a.Type,to))
            { Message="Choose a clear patch of grass"; return false; }
            a.At=a.From=a.Home=to;
            a.Attention=0;
            a.Motion=0;
            Dirty=true;
            Message=Breeds[a.Type]+" moved";
            return true;
        }

        internal bool Adopt(int type,int p)
        {
            if (type<0 || type>=Breeds.Length) return false;
            if (Owned(type)>=(type<3 ? 1 : 4)) { Message="Already at capacity"; return false; }
            if (Level!=0 || !Pasture(type,p))
            { Message=type<3 ? "Choose an empty spot at home" : "Choose open grass in your home garden"; return false; }
            int price=type<3 ? 0 : 4;
            if (S.Coins<price) { Message="Need four coins"; return false; }
            S.Coins-=price;
            SettleAnimal(type,p);
            Message=Breeds[type]+" settled in    •    Click nearby to give attention";
            Dirty=true;
            pause=0;
            return true;
        }

        internal int FarmValue { get { return 2*Life.Milk+3*Life.Wool+Life.Eggs; } }

        internal void SellFarm()
        {
            int value=FarmValue;
            S.Coins+=value;
            Life.Milk=Life.Wool=Life.Eggs=0;
            Dirty=true;
            Message="Farm goods sold    +"+value+" coins";
        }

        private void Care(DiveAnimal a,int visitor)
        {
            a.Loved=Life.Clock+14;
            if (a.Type<3) a.Attention=visitor;
            if (a.Type>=3 && a.Cared!=Life.Day && a.Ready==0)
            {
                a.Cared=Life.Day;
                if (a.Type!=Rooster) a.Ready=Life.Clock+95;
            }
            Dirty=true;
        }

        internal static bool FarmPickup(string kind)
        {
            return kind==Coop || kind==Byre || kind=="neoni-henhouse-closed";
        }

        internal int ProduceReady
        {
            get
            {
                int count=0;
                foreach (var animal in Life.Animals)
                    if (animal.Ready>0 && animal.Ready<=Life.Clock) count++;
                return count;
            }
        }

        internal void CollectFarm()
        {
            int eggs=0,milk=0,wool=0;
            foreach (var a in Life.Animals)
            {
                if (a.Ready<=0 || a.Ready>Life.Clock) continue;
                if (a.Type==Hen) eggs++;
                else if (a.Type==3) milk++;
                else if (a.Type==4) wool++;
                a.Ready=0;
            }
            if (eggs+milk+wool==0) { Message="No farm goods ready"; return; }
            Life.Eggs+=eggs; Life.Milk+=milk; Life.Wool+=wool;
            Dirty=true;
            Message="Collected    Eggs "+eggs+"    Milk "+milk+"    Wool "+wool+"    •    P to sell";
        }

        internal void Tend(DiveAnimal a)
        {
            if (a.At!=S.Player && (Distance(a.At,S.Player)>1 || !Passage(a.At,S.Player))) { Message="Step closer to the "+Breeds[a.Type].ToLowerInvariant(); return; }
            Care(a,S.Player);
            Message=a.Type<3 ? "Playing with the "+Breeds[a.Type].ToLowerInvariant() :
                a.Type==Rooster ? "Rooster fed" : a.Ready>0 && a.Ready<=Life.Clock ? "Farm goods ready    •    P to collect" : a.Ready>0 ? "Fed    •    Ready in "+SecondsUntil(a.Ready-Life.Clock) : "Feed again tomorrow";
        }

        private void Graze()
        {
            int n=0;
            foreach (var a in Life.Animals)
            {
                n++;
                if ((Life.Clock+n*3)%11!=0 || a.Loved>Life.Clock || Distance(a.At,S.Her)<=1 || Distance(a.At,S.Player)<=1) continue;
                int start=random.Next(4),p=a.At;
                for (int i=0;i<4;i++)
                {
                    int q=a.At+Steps[(start+i)%4];
                    if (Distance(q,a.Home)>(a.Type<3 ? 4 : 5) || !Pasture(a.Type,q) || !Passage(a.At,q)) continue;
                    p=q;
                    if (q!=a.From) break;
                }
                if (p==a.At) continue;
                a.From=a.At;
                a.At=p;
                a.Motion=9;
                if (X(p)!=X(a.From)) a.Left=p<a.From;
                Dirty=true;
            }
        }

        internal void AnimateLife()
        {
            foreach (var resident in S.Town) if (resident.Motion>0) resident.Motion--;
            foreach (var visitor in S.Visitors) if (visitor.Motion>0) visitor.Motion--;
            if (Guest.Motion>0) Guest.Motion--;
            if (HerMotion>0 && --HerMotion==0) HerWalk=0;
            if (HerStrike>0) HerStrike--;
            if (DrillTicks>0) DrillTicks--;
            if (HerHurt>0) HerHurt--;
            foreach (var a in Life.Animals) if (a.Motion>0) a.Motion--;
        }

        private void SettleNear(int target,bool exact=false)
        {
            int best=target;
            if (!exact || target==S.Player || !Free(target))
            {
                foreach (int step in Steps)
                {
                    int p=target+step;
                    if (p!=S.Player && Free(p) && Passage(target,p) && !S.Monsters.ContainsKey(p) && AnimalAt(p)==null)
                    { best=p; break; }
                }
            }
            MoveHer(best);
            HerWalk=HerMotion=0;
            PreviousHer=best;
            Dirty=true;
        }

        private void GoRest()
        {
            Life.Follow=false;
            destination=null;
            usingTile=0;
            pause=0;
            SettleNear(S.Wake,true);
            Activity=Life.Health<10 ? "Resting by the bed" : "At home";
        }

        internal void AskFollow(bool follow)
        {
            if (follow && Life.Health<10 && !Life.Follow) { Message="Still healing at home"; return; }
            if (!follow) GoRest();
            else
            {
                Life.Follow=true;
                destination=null;
                usingTile=0;
                if (Distance(S.Her,S.Player)!=1 || !Passage(S.Her,S.Player)) SettleNear(S.Player);
                Activity="Following";
                pause=0;
            }
            Dirty=true;
            Message=Activity;
        }

        // Find the nearest reachable approach, including for wide furniture.
        // Like the player, she can pass grazing animals. Otherwise a group
        // around a grow bed can pin her in place for the rest of the day.
        private bool Approach(HashSet<int> targets,string task,out int reached,bool stairs=false)
        {
            reached=0;
            if (targets.Count==0) return false;
            var first=new Dictionary<int,int>();
            var queue=new Queue<int>();
            queue.Enqueue(S.Her);
            first[S.Her]=0;
            while (queue.Count!=0)
            {
                int p=queue.Dequeue();
                foreach (int step in Steps)
                {
                    int q=p+step;
                    if (!Passage(p,q)) continue;
                    if (targets.Contains(q))
                    {
                        Activity=task;
                        if (p==S.Her)
                        {
                            HerFacing=Array.IndexOf(Steps,step);
                            reached=q;
                            pause=13;
                        }
                        else
                        {
                            PreviousHer=S.Her;
                            int next=first[p];
                            MoveHer(next);
                            HerSpan=10;
                            HerMotion=Z(PreviousHer)==Z(next) ? HerSpan : 0;
                            Dirty=true;
                        }
                        return true;
                    }
                    int landing;
                    if (stairs && S.Travel.TryGetValue(q,out landing) && Z(landing)<=2 &&
                        (Kind(q)=="up" || Kind(q)=="down")) q=landing;
                    if (first.ContainsKey(q) || q==S.Player || (!Free(q) && !CropTile(Kind(q)))) continue;
                    first[q]=p==S.Her ? q : first[p];
                    queue.Enqueue(q);
                }
            }
            return false;
        }

        private void DailyTasks()
        {
            int at;
            if (Approach(Targets("garden bed",true),"Watering crops",out at))
            {
                if (at!=0) { WaterCrop(At(at)); ResourceRevision++; Dirty=true; }
                return;
            }
            var herd=new HashSet<int>();
            foreach (var a in Life.Animals)
                if (a.Type>=3 && a.Cared!=Life.Day && a.Ready==0) herd.Add(a.At);
            if (Approach(herd,"Feeding the herd",out at))
            {
                if (at!=0) { Care(AnimalAt(at),S.Her); pause=4; }
                return;
            }
            if (Life.Worked!=Life.Day && Approach(Targets(Life.Branches ? "craft room" : "tree",true),
                Life.Branches ? "Making a board" : "Collecting branches",out at))
            {
                if (at!=0)
                {
                    if (Life.Branches) { Life.Worked=Life.Day; S.Boards++; Activity="Made a board"; }
                    Life.Branches=!Life.Branches;
                    Dirty=true;
                }
                return;
            }
            if (breakIndex<Life.Animals.Count)
            {
                var a=Life.Animals[breakIndex];
                if (Approach(new HashSet<int>{a.At},"Playing with "+Breeds[a.Type].ToLowerInvariant(),out at))
                {
                    if (at!=0) { Care(a,S.Her); pause=48; breakIndex++; }
                    return;
                }
                breakIndex++;
            }
            if (!Approach(Targets("couch",true),"Taking a break",out at) || at!=0)
            {
                Activity="Relaxing";
                breakIndex=0;
                pause=65;
            }
        }

        // One active day is four minutes. Menus and inactive windows pause it.
        internal void LifeStep()
        {
            TownStep();
            HouseholdStep();
        }

        internal void TownStep()
        {
            Life.Clock++;
            if (Level==3 && MarketOpen) ReleaseLanterns();
            ResidentStep();
            VisitLane(false);
            RoomVisit();
            if (Life.Clock%10==0) Dirty=true;
            WaterOpenFields();
        }

        internal void HouseholdStep()
        {
            ScanHouse(Now);
            Graze();
            if (Life.Follow)
            {
                Activity="Following";
                if (Cave && Together && HerStrike==0)
                {
                    foreach (int p in CaveDistances(2,S.Her).Keys)
                        if (S.Monsters.ContainsKey(p))
                        {
                            DefendTarget=p;
                            DefendWeapon=S.Relic;
                            int dx=X(p)-X(S.Her),dy=Y(p)-Y(S.Her);
                            DefendFace=Math.Abs(dx)>Math.Abs(dy) ? (dx>0 ? 1 : 3) : (dy>0 ? 2 : 0);
                            HitSlime(p);
                            HerStrike=14;
                            Activity="Defending";
                            Dirty=true;
                            break;
                        }
                }
                return;
            }
            if (Life.Health<10)
            {
                Activity="Resting by the bed";
                if (++Life.RestSteps>=8) { Life.RestSteps=0; Life.Health++; Dirty=true; }
                return;
            }
            if (pause>0) { pause--; return; }
            if (usingTile!=0) { usingTile=0; destination=null; }
            if (VisitFixture()) return;
            if (Z(S.Her)!=0)
            {
                var exits=new HashSet<int>();
                foreach (var portal in S.Travel)
                    if (Z(portal.Key)==Z(S.Her) && Z(portal.Value)==0 && Free(portal.Value) && portal.Value!=S.Player)
                        exits.Add(portal.Key);
                int stair;
                if (!Approach(exits,"Heading to the garden",out stair)) { pause=10; return; }
                if (stair!=0) { SettleNear(S.Travel[stair],true); pause=0; }
                return;
            }
            DailyTasks();
        }
    }
}
