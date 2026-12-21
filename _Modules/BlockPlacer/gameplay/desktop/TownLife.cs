using System.Numerics;
using static BlockPlacer.Workshop.TownPaths;

namespace BlockPlacer.Workshop;

internal sealed partial class TownLife
{
    internal sealed partial class Resident(int id,Bed bed,int lodging){
        internal readonly int Id=id;
        internal string Name=>Names[Id];
        internal readonly int Address=lodging;
        internal readonly string Breakfast=$"tea{lodging}/0";
        internal readonly Bed Berth=bed;
        internal Place Home=>Berth.Approach;
        internal Place At=bed.Approach,Goal=bed.Approach;
        internal Vector3 Feet=bed.Approach.Feet;
        internal bool Sleeping=>Activity=="At home" && Arrived && At==Home;
        internal int Area=>At.Area;
        internal float Facing,Distance;
        internal int Stress,Friendship,LastVisit,LastGift,LastHelp,Duty,Spoke,LastOuting;
        internal int Hearts=>Friendship/16;
        internal string HeartLabel=>$"{Name}  ♥ {Friendship/16m:0.####}/10";
        internal string Activity="At home";
        internal bool Arrived=>At==Goal && path.Count==0;
        internal bool Free=>Duty<0;
        internal bool Worked,Gathered,Rested;
        internal int Stay;
        Queue<Leg> path=[];
        float progress;
        internal void Go(TownPaths roads,string key,string task){
            var dest=roads.Points[key];
            if(Goal!=dest){
                // Start the new route from the next junction if already moving.
                var current=progress>0?path.Peek():null;
                var rest=roads.Route(current?.To??At,dest);
                path=current==null?rest:new Queue<Leg>(rest.Prepend(current));
                Goal=dest;Stay=0;
            }
            Activity=task;
        }
        internal void Walk(float dt){
            for(float left=dt*(3.46f+.065f*(Id%5));left>0 && path.TryPeek(out var way);){
                float move=Math.Min(left,way.Length-progress);
                left-=move;progress+=move;Distance+=move;
                if(Area==way.To.Area){
                    var d=way.To.Feet-way.From.Feet;
                    Facing=MathF.Atan2(d.X,d.Z)*180/MathF.PI;
                    Feet=way.At(progress);
                }
                if(progress<way.Length)break;
                At=path.Dequeue().To;Feet=At.Feet;progress=0;
            }
            if(Arrived)Facing=Goal.Key switch{
                "fish1" or "fish2" or "pier"=>90,
                "jetty" or "ferry" or "coffee1"=>0,
                "still"=>0,
                "mint0" or "mint1" or "mint2"=>-90,
                "mint3" or "mint4" or "mint5"=>90,
                "coffee2" or "guest" or "garden" or "seed" or "lumber" or "moss" or "moss2"=>180,
                _ when Activity=="Festival"=>MathF.Atan2(77-Feet.X,27.45f-Feet.Z)*180/MathF.PI,
                _ when Activity=="Fireworks"=>-90,
                _=>Facing};
        }
    }
    internal static readonly string[] Names=["Lucy","Vas","Lee","Clover","Anna","Cherry","Chesa","Fiona",
        "Justin","Kira","Kora","Laura","Lex","Luna","Ren","Sophie"];
    internal static readonly string[] Posts=["produce","kettle","forge","garden","nurse","jetty","vet","tray",
        "ferry","kitchen","seed","mayor","bench","dive","clock","paper"];
    static readonly string[] Errands=["stock","fruit","quarry","beds","hall","tackle","clinic","delivery",
        "boat","kitchen","garden","tally","lumber","pier","carriage","stage"];
    static readonly string[] Rest=["moss","coffee1","cedar","fruit","moss2","pier","cedar2","guest",
        "tackle","brew","beds","foyer","lumber","fish2","house","fish1"];
    static readonly int[] Relief=[7,7,14,10,6];
    static readonly string[] Festivals=["Spring blossoms","Summer fireflies","Autumn harvest","Winter lanterns"];
    internal readonly TownPaths Roads;
    internal readonly Resident[] People;
    internal readonly byte[] Beds=Enumerable.Range(0,12).Select(i=>(byte)(i%4)).ToArray();
    internal readonly byte[] Mint=[3,2,1,3,2,1];
    internal int PickDay,PickSlot;
    internal int Day=1,Time,Meals=3,Produce,Herbs,Cups,Boards,Ore,HarvestDay,BrewAt;
    internal int Festival=>Day%2==0?-1:Day/2%4;
    internal string Tonight=>Festival<0?"Fireworks · east bank":Festivals[Festival]+" · festival court";
    internal bool EventOpen=>Time is >=560 and <695;
    internal string Light=>Time switch{<65=>"Dawn",<520=>"Day",<600=>"Dusk",_=>"Night"};
    internal readonly int[,] Bond=new int[16,16],LastPair=new int[16,16];
    internal int Host=-1,Guest=-1,Together,Depth=-1;
    internal string Outing="";
    internal bool Shared;
    internal TownLife(TownPaths roads){
        Roads=roads;
        int[] lodging=[3,2,1,0,5,4,11,8,10,9,6,12,7,15,13,14];
        People=Enumerable.Range(0,16).Select(i=>new Resident(i,roads.Berths[lodging[i]],lodging[i])).ToArray();
        Morning();
    }
    void Morning(){
        Host=Guest=Depth=-1;Together=0;Shared=false;Outing="";
        Booked=-1;Joined=0;
        if(Day>1)CloseDay();
        int owner=(5-Day%5)%5;
        foreach(var p in People){
            int i=p.Id;
            p.Duty=(i+Day)%5==0?-1:i==Relief[owner]?owner:i;
            p.Worked=p.Gathered=p.Rested=false;
            if(Day>1 && p.LastVisit<Day-1)p.Stress=Math.Min(6,p.Stress+1);
        }
        if(Day>1)FieldDay();
        if(Day>1)for(int i=0;i<Mint.Length;i++)if(Mint[i]<3)Mint[i]++;
        PickSlot=Enumerable.Range(0,6).Select(i=>(i+Day-1)%6).FirstOrDefault(i=>Mint[i]==3);
    }
    // Bits in saved name order. Tea, fishing, foraging and mineral collecting.
    static readonly int[] Interests=[5,3,13,7,5,6,5,13,10,3,7,5,12,14,11,13];
    void Invite(){
        int best=int.MinValue;
        foreach(var a in People.Where(p=>p.Free && p.Id!=Booked))
        foreach(var b in People.Where(p=>p.Free && p.Id!=Booked && p.Id>a.Id)){
            int i=a.Id,j=b.Id,love=Interests[i]&Interests[j];
            if(love==0 && Bond[i,j]==0)continue;
            int score=a.Stress+b.Stress+Math.Min(6,Bond[i,j]*2)+(Day*71+i*17+j*31)%9-
                (LastPair[i,j]>0 && Day-LastPair[i,j]<=5?10:0);
            if(score<=best)continue;
            Host=i;Guest=j;best=score;
        }
        if(Host<0)return;
        int both=Interests[Host]&Interests[Guest];
        bool rain=Day%6==0;
        bool worried=People[Host].Stress+People[Guest].Stress>=10;
        int limit=Enumerable.Range(0,3).Count(Roads.Safe);
        if(limit>0 && (both&8)!=0 && !worried){
            Depth=(Day/5+Host)%limit;Outing="Mine";
        }else if(worried && Meals>0 || rain)Outing="Tea";
        else if((both&2)!=0 && (Meals<3 || Day%3!=0))Outing="Fishing";
        else if((both&4)!=0 && (Day%2==1 || Meals==0))Outing=Day%4==1?"Cedar":"Moss";
        else Outing="Tea";
    }
    string Venue(int index)=>Outing switch{
        "Mine"=>$"seam{Depth}/{index}","Fishing"=>index==0?"fish1":"fish2",
        "Moss"=>index==0?"moss":"moss2","Cedar"=>index==0?"cedar":"cedar2",
        _ when Day%4==0=>$"tea{People[Host].Address}/{index}",
        _=>index==0?"coffee1":"coffee2"};
    void Schedule(Resident p){
        int i=p.Id,t=Time;
        void Go(string k,string task)=>p.Go(Roads,k,task);
        // Residents beyond the old cottage loop leave the festival earlier for the longer walk.
        if(t<28+i*2 || t>=(p.Address>=6?655:678)+i){
            Go(p.Home.Key,"At home");return;
        }
        if(t<56+i && i!=Booked){Go(p.Breakfast,"Breakfast");return;}
        if(t>=490+i*2){
            if(Festival<0)Go("watch"+i,"Fireworks");else Go("court"+i,"Festival");
            return;
        }
        if(i==Booked && t<490){Go(Booking,Plan);return;}
        if((i==Host || i==Guest) && t<345){Go(Venue(i==Host?0:1),Outing);return;}
        if(p.Free){
            string key=Rest[i];
            bool reserved=Host>=0 && t<345 && (key==Venue(0) || key==Venue(1)) ||
                Booked>=0 && t<490 && key==Booking;
            if(reserved)
                key=p.Home.Key;
            Go(key,"Day off");return;
        }
        if(p.Duty==3 && Field.Crate){Go("stock","Delivering vegetables");return;}
        if(p.Duty==12 && Goods.Hauling){Go("carriage","Hauling cedar");return;}
        if(t<145+i && !(p.Gathered && p.Duty is 3 or 12)){
            Go(p.Duty switch{3=>"beds",10=>"mint"+PickSlot,_=>Errands[i]},"Morning errand");return;
        }
        if(p.Duty==9 && (t<=209 || BrewAt>0)){Go("still","Brewing");return;}
        if(p.Duty==9 && BrewAt==-1){Go("kitchen","Delivering tea");return;}
        if(t>=490)return;
        int pause=310+4*i;
        if(t>=pause && t<pause+61){Go(p.Duty==9?"fruit":p.Duty==3?"grove":Errands[i],"Break");return;}
        Go(Posts[p.Duty],p.Duty==i?"Work":"Cover");
    }
    void Supplies(Resident p){
        if(p.Activity=="Delivering vegetables" && Field.Crate && p.At.Key=="stock"){
            Produce++;Field.Crate=false;
        }
        if(p.Activity=="Hauling cedar" && Goods.Hauling && p.At.Key=="carriage"){
            Goods.Logs++;Goods.Hauling=false;
        }
        if(p.Activity=="Break" && !p.Rested){
            p.Rested=true;
            if((Day+p.Id)%2==0)p.Stress=Math.Max(0,p.Stress-1);
        }
        if(Time==620 && p.Activity is "Festival" or "Fireworks" && (Day+2*p.Id)%3==0)
            p.Stress=Math.Max(0,p.Stress-1);
        if(p.Activity=="Morning errand" && !p.Gathered && p.Stay>=5){
            p.Gathered=true;
            Delivery(p);
            if(p.Goal.Key=="mint"+PickSlot && Mint[PickSlot]==3 && PickDay!=Day && Herbs<6){
                Mint[PickSlot]=0;PickDay=Day;Herbs++;
            }
            if(p.Goal.Key=="beds" && HarvestDay!=Day && Produce<8){
                int slot=Array.IndexOf(Beds,(byte)3);
                if(slot>=0){Beds[slot]=1;Water(slot);HarvestDay=Day;Field.Crate=true;}
            }
        }
        if(p.Activity=="Brewing" && Time==209 && Herbs>0 && Cups==0 && BrewAt==0){
            Herbs--;BrewAt=Time+50;
        }
        if(p.Activity=="Delivering tea" && BrewAt==-1 && p.At.Key=="kitchen"){
            Cups=3;BrewAt=0;
        }
        if(p.Activity is not ("Work" or "Cover") || Time<209 || p.Worked || p.Stay<5)return;
        p.Worked=true;
        Delivery(p);
        if(p.Duty==5 && Meals<6)Meals++;
    }
    bool GatherOre(Resident p){
        if(!p.Arrived || p.Area is <0 or >2 || !Roads.Safe(p.Area) || Goods.Iron>=12)return false;
        var r=Roads.Areas[p.Area];
        int k=r.Cell(p.Feet);
        int vein=new[]{k-1,k+1,k-r.Width,k+r.Width}.FirstOrDefault(
            n=>r.Tile(n)=='o' && !r.Removed.Contains(n),-1);
        if(vein<0 || !r.Removed.Add(vein))return false;
        Goods.Iron++;return true;
    }
    void Step(){
        if(++Time==750){Time=0;Day++;Morning();}
        Irrigate();
        if(Time==100)Invite();
        if(BrewAt>0 && Time>=BrewAt)BrewAt=-1;
        foreach(var p in People){
            Schedule(p);
            if(p.Arrived){p.Stay++;Supplies(p);}
        }
        if(Host>=0 && !Shared && Time<345){
            var a=People[Host];var b=People[Guest];
            if(!a.Arrived || !b.Arrived)Together=0;
            else if(++Together==12){
                Shared=true;Bond[Host,Guest]++;Bond[Guest,Host]++;
                LastPair[Host,Guest]=LastPair[Guest,Host]=Day;
                foreach(var p in new[]{a,b}){p.LastVisit=Day;p.Stress=Math.Max(0,p.Stress-3);}
                if(Outing=="Tea")ServeTea();
                if(Outing=="Fishing" && Meals<6)Meals++;
                if(Outing=="Mine" && !GatherOre(a))GatherOre(b);
                if(Outing is "Cedar" or "Moss" && Herbs<6)Herbs++;
            }
        }
        MeetPlayer();
    }
    float fraction;
    internal float Clock=>Time+fraction;
    internal void Advance(float seconds){
        while(seconds>0){
            float dt=Math.Min(1-fraction,seconds);
            foreach(var p in People)p.Walk(dt);
            fraction+=dt;seconds-=dt;
            if(fraction>=1){fraction=0;Step();}
        }
    }
}
