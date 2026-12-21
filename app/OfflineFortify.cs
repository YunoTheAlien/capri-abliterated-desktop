using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    internal sealed partial class OfflineGame
    {
        private static bool BasePractice(string intent)
        {
            return Regex.IsMatch(intent,@"(?i)\boffline single-player story campaign\b") &&
                Regex.IsMatch(intent,@"(?i)\bpractise building and defence\b") &&
                !Regex.IsMatch(intent,@"(?i)\b(prologue|multiplayer|co-op|attack and explore only)\b");
        }

        private static bool BasePause(Screen s)
        {
            return Has(s,@"(?m)^\d+ pause\s*$") && Has(s,@"\bquick save\b") &&
                Has(s,@"\bmain menu\b") && !Has(s,@"\b(confirm|replace|overwrite|server|multiplayer|join|restart|purchase)\b") &&
                s.Items.Count(x=>Label(x)=="resume game")==1;
        }

        private static bool BasePracticeHud(Screen s)
        {
            return !Unsafe(s) && !Defeat(s) && !Dropped(s) && !Saving(s) &&
                !Has(s,@"\b(confirm|replace|cancel mission|quick save|resume game|sell building|refund|pause|inventory|equipment screen)\b") &&
                s.Jpeg!=null && (PracticeBar(s) || CombatSlots(s)) &&
                ReadExample(1,s.Text).capacity>0;
        }

        private Screen ResumeBase(Screen view)
        {
            if (!BasePause(view)) return view;
            var word=view.Items.Single(x=>Label(x)=="resume game");
            var point=new Point(word.Box.Right+view.Width/24,word.Box.Top+word.Box.Height/2);
            if (point.Y<view.Height/6 || point.Y>view.Height/2 || point.X<view.Width/3 || point.X>view.Width*2/3)
                throw new InvalidOperationException("Unexpected resume location");
            return HoverBuild(point,"Resume offline story",s=>s.Items.Any(x=>Label(x)=="resume game" &&
                x.Box.IntersectsWith(word.Box) && Math.Abs(x.Box.Top+x.Box.Height/2-point.Y)<view.Height/80),false,BasePause);
        }

        private bool PauseBinding()
        {
            string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                @"The Riftbreaker\user_config\pauseActionMapv2.am");
            return File.Exists(file) && Regex.Split(File.ReadAllText(file),"Pair_int_Vector_KeyActionInfo").Skip(1)
                .Any(x=>x.Contains("key \"80\"") && x.Contains("action_name \"pause_menu\""));
        }

        // Research progress moves the whole resource stack down. Anchor the
        // four rows to the repeated storage limit, not fixed screen heights.
        private static Example BaseMeters(Screen view,int sample)
        {
            var e=ReadExample(sample,view.Text);
            e.supply=e.demand=e.cores=e.coreCapacity=e.stock=e.ironStock=-1;
            var rows=view.Items.Where(x=>x.Box.Left>=view.Width*84/100 && x.Box.Top<view.Height/4 &&
                !Label(x).StartsWith("ironium stock") && !Label(x).StartsWith("available cores"))
                .Select(x=>new {y=(x.Box.Top+x.Box.Height/2)*1152/view.Width,
                    X=(x.Box.Left+x.Box.Width/2)*1152/view.Width,
                    pair=Regex.Match(Label(x),@"^(\d{1,5})\s*/\s*(\d{1,5})$")})
                .Where(x=>x.pair.Success).Select(x=>new {x.y,x.X,n=int.Parse(x.pair.Groups[1].Value),
                    d=int.Parse(x.pair.Groups[2].Value)}).ToList();
            var stocks=rows.Where(x=>x.X>1060 && x.d==e.capacity && x.n<=x.d).OrderBy(x=>x.y).ToList();
            if (stocks.Count<2) return e;
            int y=stocks[0].y;
            if (Math.Abs(stocks.Last().y-y-21)>5) return e;
            var carbon=stocks.Where(x=>Math.Abs(x.y-y)<6).Select(x=>x.n).Distinct().ToList();
            var iron=stocks.Where(x=>Math.Abs(x.y-y-21)<6).Select(x=>x.n).Distinct().ToList();
            if (carbon.Count==1) e.stock=carbon[0];
            if (iron.Count==1) e.ironStock=iron[0];
            var power=rows.Where(x=>x.X<1060 && Math.Abs(x.y-y+21)<6)
                .Select(x=>new {x.n,x.d}).Distinct().ToList();
            if (power.Count==1) { e.supply=power[0].n; e.demand=power[0].d; }
            var cores=rows.Where(x=>x.X>1060 && Math.Abs(x.y-y+42)<6 && x.n<=x.d && x.d>0)
                .Select(x=>new {x.n,x.d}).Distinct().ToList();
            if (cores.Count==1) { e.cores=cores[0].n; e.coreCapacity=cores[0].d; }
            return e;
        }

        private static bool PracticeBar(Screen view)
        {
            if (ConstructionBar(view)) return true;
            if (!ShieldGold(view)) return false;
            using (var stream=new MemoryStream(view.Jpeg))
            using (var b=new Bitmap(stream))
            {
                int icons=0;
                foreach (int centre in new[] {465,509,552,638,681})
                {
                    int glow=0;
                    for (int x=centre-16;x<=centre+16;x++)
                    for (int y=b.Height-38;y<b.Height-5;y++)
                    {
                        Color c=b.GetPixel(x,y);
                        if (c.G>185 && c.B>231) glow++;
                    }
                    if (glow>=50) icons++;
                }
                return icons>=3;
            }
        }

        private static bool DefenceMenu(Screen view)
        {
            if (!ShieldGold(view)) return false;
            using (var stream=new MemoryStream(view.Jpeg))
            using (var b=new Bitmap(stream))
            {
                int ink=0;
                for (int x=585;x<605;x++)
                for (int y=b.Height-34;y<b.Height-15;y++)
                {
                    Color c=b.GetPixel(x,y);
                    if (c.R<64 && c.G<90 && c.B<99) ink++;
                }
                return ink>150;
            }
        }

        private static bool ShieldGold(Screen view)
        {
            using (var stream=new MemoryStream(view.Jpeg))
            using (var b=new Bitmap(stream))
            {
                if (!SurveyLayout(b)) return false;
                int gold=0;
                for (int x=579;x<=611;x++)
                for (int y=b.Height-38;y<=b.Height-6;y++)
                {
                    Color c=b.GetPixel(x,y);
                    if (c.R>195 && c.G>110 && c.B<96) gold++;
                }
                return gold>200;
            }
        }

        private static Point BasePixel(Screen view,int x,int up)
        {
            return new Point(x*view.Width/1152,view.Height-up*view.Width/1152);
        }

        private static bool BuildingView(Screen view)
        {
            return BasePracticeHud(view) && PracticeBar(view) && !Has(view,@"\b(attack incoming|under attack)\b");
        }

        private void InspectPerimeter(Screen view)
        {
            if (!BuildingView(view)) { Log("unclear","No building menu"); return; }
            if (!DefenceMenu(view) && (ShieldTab(view.Jpeg) || ShieldGold(view)))
                view=HoverBuild(BasePixel(view,595,22),"Defence category",s=>{
                    Point? marker=CategoryPrompt(s.Jpeg);
                    return ShieldGold(s) || marker.HasValue && Math.Abs(marker.Value.X-595)<6;
                },false,BuildingView);
            File.WriteAllBytes(FileAt("perimeter.jpg"),view.Jpeg);
            if (!BuildingView(view) || !DefenceMenu(view)) { Log("unclear","Check defence tab"); return; }
            foreach (var x in new[] {678,704,653,627})
            {
                var selected=HoverBuild(BasePixel(view,x,73),"Inspect sentinel",s=>
                    DefenceMenu(s) && s.Items.Any(i=>Label(i)=="sentinel tower") &&
                    Has(s,@"\bbuild cost\b") && Has(s,@"\btower stats\b"),true,BuildingView);
                if (selected==null) continue;
                File.WriteAllBytes(FileAt("perimeter-preview.jpg"),selected.Jpeg);
                Log("tower-preview",new {x, observed=selected.Text});
                if (!BuildingView(selected) || !DefenceMenu(selected)) return;
                HoverBuild(BasePixel(selected,800,400),"Check open flank",s=>{
                    var metrics=LinkedSite(s.Jpeg,new Point(800,720-400));
                    Log("site-probe",new { metrics, observed=s.Text });
                    File.WriteAllBytes(FileAt("flank.jpg"),s.Jpeg);
                    return false;
                },true,BuildingView);
                return;
            }
            Log("unclear","No confirmed sentinel tool");
        }

        // Keep one replacement emplacement, one link and one generator in
        // reserve. Read the local installation's prices rather than literals.
        private static string ReserveCheck(Example a,Example b,Recipe target,List<Recipe> recipes)
        {
            var tower=recipes.FirstOrDefault(x=>x.tool=="sentinel tower");
            var link=recipes.FirstOrDefault(x=>x.tool=="energy connector");
            var supply=recipes.FirstOrDefault(x=>x.tool=="wind turbine");
            if (tower==null || link==null || supply==null || target==null) return "Check local prices";
            if (a.warning || b.warning || a.defeat || b.defeat) return "Check immediate threat first";
            var keep=new[] {tower,link,supply};
            if (Math.Min(a.cores,b.cores)<target.cores+keep.Sum(x=>x.cores)) return "Keep spare AI cores";
            if (a.demand<0 || b.demand<0 || Math.Min(a.supply-a.demand,b.supply-b.demand)<target.upkeep+keep.Sum(x=>x.upkeep))
                return "Check spare power";
            if (Math.Min(a.ironStock,b.ironStock)<target.ironium+keep.Sum(x=>x.ironium)) return "Keep spare Ironium";
            if (Math.Min(a.stock,b.stock)<target.carbonium+keep.Sum(x=>x.carbonium)) return "Keep spare Carbonium";
            return "";
        }

        private bool TurtleStyle()
        {
            string path=FileAt("rts-style.txt");
            return File.Exists(path) && new FileInfo(path).Length<64 && File.ReadAllText(path).Trim()=="turtle";
        }

        private static string TurtleAdvice()
        {
            return "The player prefers a turtle strategy. Build out early, protect production and approaches, "+
                "repair after attacks and keep resources for replacement defences before committing to a push. "+
                "Check urgency and current permissions first.";
        }

        private void Fortify(int count)
        {
            if (!PauseBinding() || !bindings.ContainsKey(162) || bindings[162]!="enter_build_mode")
                throw new InvalidOperationException("Check pause and build bindings");
            var recipes=InstalledRecipes();
            var first=ResumeBase(ReadNow());
            try
            {
                for (turn=1;turn<=count;turn++)
                {
                    Guard(true);
                    var next=ReadNow();
                    Log("base-view",new { observed=next.Text });
                    File.WriteAllBytes(FileAt("base-"+run+"-"+turn+".jpg"),next.Jpeg);
                    if (Defeat(next)) { ReviewDefeat(next); return; }
                    if (!BasePracticeHud(first) || !BasePracticeHud(next))
                    {
                        if (Unsafe(next)) return;
                        first=next;
                        continue;
                    }
                    var a=BaseMeters(first,1);
                    var b=BaseMeters(next,2);
                    var hint=InspectNext(a,b,recipes,"");
                    Log("base-budget",new { b.stock,b.ironStock,b.cores,b.supply,b.demand,b.targets,hint.tool,hint.reason });
                    if (a.warning || b.warning) return;
                    string reserve=ReserveCheck(a,b,recipes.FirstOrDefault(x=>x.tool=="sentinel tower"),recipes);
                    Log("reserves",new {ready=reserve=="",reserve});
                    if (reserve!="") { first=next; continue; }
                    if (!PracticeBar(first) && !PracticeBar(next) && CombatSlots(first) && CombatSlots(next))
                    {
                        MapKey("ctrl",100,"Inspect construction options and reserve capacity");
                        next=ReadNow();
                    }
                    File.WriteAllBytes(FileAt("base-menu.jpg"),next.Jpeg);
                    Log("base-menu",new { toolbar=PracticeBar(next), observed=next.Text });
                    InspectPerimeter(next);
                    return;
                }
            }
            finally
            {
                if (!lostFocus && !Computer.Interrupted && !File.Exists(FileAt("STOP")))
                {
                    Guard(true);
                    var view=ReadNow();
                    if (BasePracticeHud(view))
                    {
                        MapKey("p",90,"Pause the story at the end of building practice");
                        view=ReadNow();
                    }
                    Log("practice-end",new {paused=BasePause(view), observed=view.Text});
                }
            }
        }
    }
}
