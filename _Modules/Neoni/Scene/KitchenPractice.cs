using System.Numerics;
using System.Windows.Input;
using BlockPlacer.Gameplay;
using DesktopNeon.Choices;

namespace BlockPlacer.Gameplay
{
    public sealed partial class ExplorerState
    {
        internal static bool CanStand(Valley land,Vector3 feet)=>
            !Collides(land,feet) && Collides(land,feet-Vector3.UnitY*.06f);
    }
}

namespace BlockPlacer.Workshop
{
    internal sealed partial class ForestWalk
    {
        // House alone arms L. Never take the keyboard or run in the background.
        bool learning,practising;
        float dwell,stalled;
        int target;
        readonly Queue<Vector2> steps=[];
        readonly HashSet<Vector2> excluded=[];
        readonly Dictionary<int,KyotoKitchen.Site> fittings=KyotoKitchen.Layout();
        Vector2 start,goal;
        ForestDistrict.Lot HomeLot=>world.Lots.Single(l=>l.Home);
        Vector2 Local=>new(world.Player.Feet.X-HomeLot.X,world.Player.Feet.Z-HomeLot.Z);
        Vector3 FeetAt(Vector2 at)=>new(at.X+HomeLot.X,KyotoKitchen.RaisedFloor+.012f,at.Y+HomeLot.Z);

        void EnablePractice(){
            learning=true;
            PreviewKeyDown+=(_,e)=>{
                if(e.Key!=Key.L || e.IsRepeat || talking!=null || ledger.IsVisible)return;
                e.Handled=true;
                if(practising)PausePractice();
                else BeginPractice();
            };
            Deactivated+=(_,_)=>PausePractice();
            if(checkpoint!=null || linked)Say("L  ·  Kitchen practice");
        }
        bool InKitchenFloor()=>Route==null && !map && !Life.Seated &&
            Math.Abs(world.Player.Feet.Y-KyotoKitchen.RaisedFloor)<.14f &&
            Local.X is >=0 and <7 && Local.Y is >=0 and <10;
        void PausePractice(){
            practising=false;
            target=0;
            dwell=stalled=0;
            steps.Clear();
            excluded.Clear();
        }
        void BeginPractice(){
            if(!learning || paused || !InKitchenFloor()){Say("Start on the kitchen floor.");return;}
            PausePractice();
            if(Life.Practice==null || Life.Practice.Day<Life.Day && Life.Practice is {Dirty:0,Plate:0,Fetched:false,Prepared:0})
                Life.Practice=new(Life.Day);
            if(Next(Life.Practice)==0){Say("Both meals finished today.");return;}
            practising=true;
        }
        static int Next(TownLife.Kitchen meal)=>meal.Dirty>0?716:meal.Plate>0?916:
            meal.Fetched?719:meal.Prepared>0 || meal.Rice>0?720:0;

        bool Clear(Vector2 at){
            if(at.X is <.25f or >6.75f || at.Y is <.25f or >9.75f)return false;
            var feet=FeetAt(at);
            return !excluded.Contains(at) && ExplorerState.CanStand(world.Land,feet) &&
                !Life.Furniture.Any(p=>p.Contains(feet));
        }
        static Vector2 Centre(KyotoKitchen.Site site)=>new(site.X+site.W*.5f,site.Z+site.D*.5f);
        bool Reaches(Vector2 at,int site){
            var delta=at-Centre(fittings[site]);
            if(site==916)return Math.Abs(delta.X)<=1.65f && Math.Abs(delta.Y)<=1.65f &&
                Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))>=1;
            return delta.Y is >=.80f and <=1.42f && Math.Abs(delta.X)<=(site==716?.8f:.55f);
        }
        TownLife.Approach? Known(int site,Vector2 at)=>Life.Routes.Find(r=>r.Site==site &&
            r.X==(int)Math.Round(at.X*4) && r.Z==(int)Math.Round(at.Y*4));
        void RememberRoute(bool reached){
            var old=Known(target,goal)??new(target,(int)Math.Round(goal.X*4),(int)Math.Round(goal.Y*4),0,0);
            Life.Routes.Remove(old);
            Life.Routes.Add(old with{Wins=Math.Min(99,old.Wins+(reached?1:0)),Misses=Math.Min(99,old.Misses+(reached?0:1))});
            if(Life.Routes.Count>32)Life.Routes.RemoveAt(0);
        }

        // Reachability, the recipe and previous wins come first. Only close approaches
        // to the same fitting are interchangeable. Replanning spends no ingredients.
        bool PlanKitchen(int site){
            target=site;
            var here=Local;
            start=new(MathF.Round(here.X*4)/4,MathF.Round(here.Y*4)/4);
            var queue=new Queue<Vector2>();
            var from=new Dictionary<Vector2,Vector2>();
            var seen=new HashSet<Vector2>();
            List<(Vector2 Point,float Rank)> approaches=[];
            float best=float.PositiveInfinity;
            if(!Clear(start))return false;
            queue.Enqueue(start);
            from[start]=start;
            seen.Add(start);
            Vector2[] directions=[new(0,-.25f),new(.25f,0),new(-.25f,0),new(0,.25f)];
            for(int depth=0;queue.Count>0 && depth<=best+3;depth++){
                for(int n=queue.Count;n>0;n--){
                    var point=queue.Dequeue();
                    if(Reaches(point,site)){
                        var old=Known(site,point);
                        float rank=depth+Vector2.Distance(point,Centre(fittings[site]))-
                            Math.Clamp((old?.Wins??0)-(old?.Misses??0)*2,-2,2);
                        if(rank<best)best=rank;
                        approaches.Add((point,rank));
                    }
                    foreach(var step in directions){
                        var next=point+step;
                        if(!seen.Add(next) || !Clear(next))continue;
                        from[next]=point;
                        queue.Enqueue(next);
                    }
                }
            }
            if(float.IsPositiveInfinity(best))return false;
            approaches.RemoveAll(a=>a.Rank>best+.25f);
            var seed=new Seed();
            seed.Begin(site,Life.Day);
            List<DesktopNeon.Choices.Idea> options=[];
            for(int i=0;i<approaches.Count;i++){
                var a=approaches[i];
                var prior=Known(site,a.Point);
                options.Add(new(i+1,a.Rank==best?4:1,prior==null?1:3));
                if(prior!=null&&prior.Wins>prior.Misses)
                    seed.Note(site,Life.Day,i+1,i+1,Feedback.Confirmed);
            }
            int draw=new Random(unchecked(Life.Day*127+site*53+excluded.Count)).Next();
            int choice=seed.Pick(site,Life.Day,options,draw)?.Id??1;
            goal=approaches[choice-1].Point;
            var route=new Stack<Vector2>();
            for(var p=goal;p!=start;p=from[p])route.Push(p);
            steps.Clear();
            steps.Enqueue(start);
            foreach(var p in route)steps.Enqueue(p);
            Say(site switch{716=>"Wash up",916=>"Serve lunch",719=>"Cook rice",_=>Life.Practice!.Prepared>0?"Leftovers":"Collect ingredients"});
            return true;
        }

        void Blocked(){
            PausePractice();
            Say("Path blocked  ·  L to retry");
        }
        partial void PracticeStep(float dt,bool manual){
            if(!practising)return;
            if(manual || !InKitchenFloor()){PausePractice();return;}
            if(paused || dt<=0)return;
            var meal=Life.Practice!;
            if(target==0 && !PlanKitchen(Next(meal))){Blocked();return;}
            if(steps.TryPeek(out var point)){
                var diff=point-Local;
                float length=diff.Length();
                if(length<=.025f){steps.Dequeue();return;}
                if(Clear(point)){
                    var before=Local;
                    world.Step(Math.Min(dt,length/4.3f),0,new Vector2(diff.X,-diff.Y)/length);
                    if(Life.Furniture.Any(p=>p.Contains(world.Player.Feet))){
                        world.Player.Feet=FeetAt(before);
                    }
                    var move=Local-before;
                    if(move.Length()>.0001f){
                        heading=Math.Atan2(move.X,move.Y)*180/Math.PI;
                        distance+=move.Length();
                        UpdateView(true);
                    }
                    if(Vector2.Distance(Local,point)<length-.0001f){stalled=0;return;}
                    if((stalled+=dt)<.35f)return;
                }
                stalled=0;
                RememberRoute(false);
                excluded.Add(point);
                if(excluded.Count>=3 || !PlanKitchen(target))Blocked();
                return;
            }
            if(!Reaches(Local,target) || !Clear(goal)){Blocked();return;}
            if(dwell==0){
                var face=Centre(fittings[target])-Local;
                heading=Math.Atan2(face.X,face.Y)*180/Math.PI;
                UpdateView(false);
            }
            dwell+=dt;
            if(dwell<(target==719?2f:1f))return;
            var changed=Serve(meal,target);
            if(changed==meal || !changed.Valid(Life.Day)){Blocked();return;}
            Life.Practice=changed;
            RememberRoute(true);
            target=0;dwell=0;excluded.Clear();
            if(changed.Dirty==0 && changed.Plate==0 && !changed.Fetched){
                PausePractice();
                Say(changed.Prepared>0?"Lunch finished  ·  One serving kept":"Lunch finished  ·  Dishes clean");
            }
        }
        static TownLife.Kitchen Serve(TownLife.Kitchen meal,int site){
            if(Next(meal)!=site)return meal;
            return site switch{
                720 when meal.Prepared>0=>meal with{Prepared=meal.Prepared-1,Plate=1},
                720=>meal with{Fetched=true},
                719=>meal with{Rice=0,Fetched=false,Prepared=1,Plate=1},
                916=>meal with{Plate=0,Eaten=meal.Eaten+1,Dirty=1},
                716=>meal with{Dirty=0},
                _=>meal
            };
        }
    }
}
