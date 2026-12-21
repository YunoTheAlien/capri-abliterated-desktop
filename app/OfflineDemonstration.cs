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
        // Demonstrations are observations. They never enter the input path,
        // contribute successful automation trials or store keyboard events.
        private void Demonstrate(int count)
        {
            string dir=FileAt("demonstration-"+run);
            Directory.CreateDirectory(dir);
            File.AppendAllText(FileAt("demonstrations.txt"),run+"\n",Utf8);
            int samples=0;
            for (turn=1;turn<=count;turn++)
            {
                if (File.Exists(FileAt("STOP")) || File.Exists(Path.Combine(dir,"END"))) break;
                Screen view=ReadNow();
                File.WriteAllBytes(Path.Combine(dir,turn.ToString("D5")+".jpg"),view.Jpeg);
                Log("demonstration",new { sample=turn, observed=view.Text });
                samples=turn;
                if (Defeat(view)) break;
                if (turn<count) Thread.Sleep(1000);
            }
            if (!File.Exists(FileAt("STOP"))) Imitate();
            Log("observed-end",new { samples });
        }

        private sealed class Example
        {
            public int sample, stock=-1, capacity=-1, cost=-1, available=-1, magazine=-1;
            public int supply=-1,demand=-1,ironCost=-1,ironAvailable=-1,towers=-1;
            public int ironStock=-1, cores=-1, coreCapacity=-1;
            public bool ironOre, armoryReady, upgradeRisk, clear, repair;
            public int damaged=-1;
            public string selection="", cue="", pending="";
            public string[] targets=new string[0];
            public bool ore, excavation, shortage, construction, defeat, warning, fighting, bothInfinite, square;
            public int timers;
        }

        // Separate the upper stock counter, the cost/available pair in the
        // tooltip and the objective progress counter. Their numerators differ.
        private static Example ReadExample(int sample,string text)
        {
            var e=new Example { sample=sample };
            string clean=Regex.Replace(text,@"(?m)^\d+ ","").Replace("\r","");
            var stock=Regex.Match(clean,@"(?m)^(\d{1,4})\s*/\s*(300|350|850|1350|1850|2350|2850|3350|3850|4350|4850)\b");
            if (stock.Success && int.Parse(stock.Groups[1].Value)<=int.Parse(stock.Groups[2].Value))
            {
                e.stock=int.Parse(stock.Groups[1].Value);
                e.capacity=int.Parse(stock.Groups[2].Value);
            }
            var panel=Regex.Match(clean,@"(?im)^build cost\b");
            string field=panel.Success ? clean.Substring(0,panel.Index) : clean;
            e.ironOre=Regex.IsMatch(field,@"(?im)^(?:excavate )?ironium ore\s*$");
            if (e.capacity>0)
            {
                var supplies=Regex.Matches(clean,@"(?m)^(\d{1,4})/"+e.capacity+@"\b");
                if (supplies.Count>=2 && int.Parse(supplies[1].Groups[1].Value)<=e.capacity)
                    e.ironStock=int.Parse(supplies[1].Groups[1].Value);
            }
            if (panel.Success)
            {
                var names=Regex.Matches(clean.Substring(0,panel.Index),
                    @"(?im)^(Headquarters|(?:Carbonium|Ironium|Steel|Ammo) Factory|Carbonium Power ?plant|Wind Turbine|Energ[yu] Storage|Energ[yu] Connector|Solar Panels?|[AR][I1] Hub|Sentinel Tower|Basic Wall|Armory|Research Station|Communications? Hub|Rift Station|Repair Facility|Storage Hub|Solid Material Storage)\s*$");
                if (names.Count>0)
                {
                    e.selection=names[names.Count-1].Groups[1].Value.ToLowerInvariant().Replace("energu","energy");
                    if (Regex.IsMatch(e.selection,@"^[ar][i1] hub$")) e.selection="ai hub";
                }
                var pair=Regex.Match(clean.Substring(panel.Index),@"(?im)^carbonium\s+(\d{1,4})\s*/\s*(\d{1,4})\b");
                if (pair.Success && e.selection!="")
                {
                    e.cost=int.Parse(pair.Groups[1].Value);
                    e.available=int.Parse(pair.Groups[2].Value);
                    e.shortage=e.cost>e.available;
                }
            }
            var price=Regex.Match(clean,@"(?im)^ironium\s+(\d{1,4})\s*/\s*(\d{1,4})\b");
            if (panel.Success && price.Success && price.Index>panel.Index && e.selection!="")
            {
                e.ironCost=int.Parse(price.Groups[1].Value);
                e.ironAvailable=int.Parse(price.Groups[2].Value);
                e.shortage|=e.ironAvailable<e.ironCost;
            }
            var core=Regex.Match(field,@"(?im)^(?:Available cores )?(\d{1,2})/(4|8|12|16|20|24|28|32|36|40|44|48|52|56|60|64)[ \t]*$");
            if (core.Success && int.Parse(core.Groups[1].Value)<=int.Parse(core.Groups[2].Value))
            {
                e.cores=int.Parse(core.Groups[1].Value);
                e.coreCapacity=int.Parse(core.Groups[2].Value);
            }
            if (e.selection=="sentinel tower" && panel.Success && e.cores<0)
            {
                var slot=Regex.Match(clean.Substring(panel.Index),@"(?im)^(?:a[i1] cores\s+1/(\d{1,2})|1/(\d{1,2})\s+a[i1] cores)\s*$");
                if (slot.Success) e.cores=int.Parse(slot.Groups[1].Value+slot.Groups[2].Value);
            }
            if (e.selection=="sentinel tower" && e.cores==0) e.shortage=true;
            var towers=Regex.Match(clean,@"(?i)sentinel\s*towers?\.?\s*([0-6])\s*/\s*6\b");
            if (towers.Success) e.towers=int.Parse(towers.Groups[1].Value);
            // The power buffer and the live generation/demand readouts are distinct.
            string top=string.Join("\n",clean.Split('\n').Take(12));
            if (Regex.IsMatch(top,@"(?m)^(?:\d{1,5}/[1-9]\d{3,4}\b|\d+(?:\.\d+)?K/\d+(?:\.\d+)?K\b)") && !Regex.IsMatch(top,@"(?im)^LOCAL\b"))
            {
                if (core.Success && core.Index<top.Length && core.Index+core.Length<=top.Length)
                    top=top.Remove(core.Index,core.Length);
                var power=Regex.Match(top,@"(?m)^(\d{1,4})/(?!(?:300|350|850)\b)([1-9]\d{1,2})\s*$");
                if (power.Success)
                {
                    e.supply=int.Parse(power.Groups[1].Value);
                    e.demand=int.Parse(power.Groups[2].Value);
                }
            }
            var ammo=Regex.Match(clean,@"(?im)^magazine (\d+)\s*/\s*240\b");
            if (ammo.Success && int.Parse(ammo.Groups[1].Value)<=240) e.magazine=int.Parse(ammo.Groups[1].Value);
            e.ore=Regex.IsMatch(field,@"(?im)^(?:excavate )?carbonium ore\s*$");
            e.excavation=e.ore && Regex.IsMatch(clean,@"(?i)\bexcavate\b") && Regex.IsMatch(clean,@"(?i)\bhold\b");
            var notice=Regex.Match(clean,@"(?im)^([a-z ]{3,42}) construction (?:is )?in progress\b");
            e.pending=notice.Groups[1].Value.Trim().ToLowerInvariant().Replace("communications hub","communication hub");
            e.construction=notice.Success || Regex.IsMatch(clean,@"(?i)\bconstruction is in progress\b");
            e.defeat=Regex.IsMatch(clean,@"(?im)^defeat$");
            e.timers=Regex.Matches(clean,@"(?m)^00:\s*[01]\d\s*$").Count;
            e.armoryReady=Regex.IsMatch(clean,@"(?i)\barmory cons?truction finished\b") &&
                Regex.IsMatch(clean,@"(?i)\bautomatically manufacture\s+ammunition\b");
            e.warning=Regex.IsMatch(clean,@"(?i)\battack incoming\b");
            e.clear=Regex.IsMatch(clean,@"(?i)\bthreat (?:neu|nue)tralized\b");
            e.repair=Regex.IsMatch(clean,@"(?i)\benter building repair mode\b");
            var towerHp=Regex.Match(clean,@"(?im)^sentinel tower\s+(\d{1,3})/500\s+tower stats\b");
            if (towerHp.Success && int.Parse(towerHp.Groups[1].Value)<500) e.damaged=int.Parse(towerHp.Groups[1].Value);
            e.upgradeRisk=Regex.IsMatch(clean,@"(?i)\bheadquarters upgrade in progress\b") &&
                Regex.IsMatch(clean,@"(?i)\bstrong attack incoming\b");
            e.fighting=Regex.IsMatch(clean,@"(?i)\bLSHIFT\b") && !e.construction && e.selection=="";
            var objectives=Objectives(text);
            e.cue=objectives.FirstOrDefault()??"";
            e.targets=objectives.Select(BuildTarget).Where(x=>x!="").Distinct().ToArray();
            return e;
        }

        // Locate short countdown labels inside construction discs. Keep
        // relative rows and columns, never screen coordinates for placement.
        private static List<Point> BuildTimers(Bitmap b)
        {
            var points=new List<Point>();
            if (!SurveyLayout(b)) return points;
            var bounds=new Rectangle(0,0,b.Width,b.Height);
            var pixels=b.LockBits(bounds,System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            int stride=pixels.Stride;
            byte[] data;
            try
            {
                if (stride<=0) return points;
                data=new byte[stride*b.Height];
                System.Runtime.InteropServices.Marshal.Copy(pixels.Scan0,data,0,data.Length);
            }
            finally { b.UnlockBits(pixels); }
            for (int y=78; y<b.Height-85; y+=2)
            for (int x=185; x<1030; x+=2)
            {
                int i=y*stride+3*x;
                int dark=0;
                for (int row=-9;row<=9;row+=18)
                for (int j=i+row*stride-24;j<=i+row*stride+24;j+=12)
                    if (data[j+2]<52 && data[j+1]<100 && data[j]<120 &&
                        data[j]>data[j+2]+13 && data[j+1]>data[j+2]+7) dark++;
                if (dark<9) continue;
                int digits=0, edge=0;
                for (int row=-3;row<=3;row++)
                for (int j=i+row*stride-33;j<=i+row*stride+33;j+=3)
                    if (data[j+2]>=115 && data[j+1]>=128 && data[j]>=128) digits++;
                if (digits<32 || digits>114) continue;
                for (int side=-1;side<=1;side+=2)
                for (int row=-6;row<=6;row+=2)
                {
                    int j=i+row*stride+side*48;
                    if (data[j+2]<55 && data[j+1]<95 && data[j]<90) edge++;
                }
                if (edge<6) continue;
                var p=new Point(x,y);
                if (!points.Any(other=>D2(other,p)<24*24)) points.Add(p);
            }
            return points;
        }

        private static bool CompactSquare(List<Point> timers)
        {
            foreach (var a in timers)
            foreach (var b in timers.Where(p=>p.X-a.X>=48 && p.X-a.X<=186 && Math.Abs(p.Y-a.Y)<=12))
            foreach (var c in timers.Where(p=>p.Y-a.Y>=45 && p.Y-a.Y<=175 && Math.Abs(p.X-a.X)<=32))
            {
                if (timers.Any(p=>Math.Abs(p.Y-c.Y)<=12 && Math.Abs(p.X-b.X)<=32 &&
                    p.X-c.X>=48 && Math.Abs((p.X-c.X)-(b.X-a.X))<=27)) return true;
            }
            return false;
        }

        private void ObserveLayout(string source,List<Example> frames)
        {
            foreach (var e in frames.Where(x=>x.timers>=3 || x.warning || x.fighting))
            {
                string file=Path.Combine(FileAt("demonstration-"+source),e.sample.ToString("D5")+".jpg");
                if (!File.Exists(file) || new FileInfo(file).Length>2000000) continue;
                using (var b=new Bitmap(file))
                {
                    if (!SurveyLayout(b)) continue;
                    if (e.timers>=3 && e.timers<=16) e.square=CompactSquare(BuildTimers(b));
                    if (e.warning || e.fighting)
                        e.bothInfinite=InfiniteSlot(b,35) && InfiniteSlot(b,113);
                }
            }
        }

        private sealed class ModelStep
        {
            public int from, to, observedAt;
            public string topic, evidence, principle;
        }

        private static List<ModelStep> InferSteps(List<Example> frames)
        {
            var steps=new List<ModelStep>();
            Example last=null, mining=null, preview=null, need=null, deficit=null, generation=null, metal=null;
            int restored=0, ironVisit=0, ironGains=0;
            Example cleared=null, damage=null;
            Example exhausted=null, expansion=null, added=null, tower=null, square=null, warning=null, armory=null;
            foreach (var e in frames)
            {
                if (last!=null && (e.sample<=last.sample || e.sample-last.sample>15 || e.defeat))
                {
                    last=mining=preview=need=deficit=generation=metal=null;
                    restored=ironVisit=ironGains=0;
                    exhausted=expansion=added=tower=square=warning=armory=cleared=damage=null;
                }
                if (e.defeat) continue;
                if (e.warning && e.bothInfinite) warning=e;
                if (warning!=null && e.fighting && e.bothInfinite && !e.warning && e.sample-warning.sample<=32)
                {
                    steps.Add(new ModelStep {from=warning.sample,to=e.sample,topic="weapon slots",
                        evidence="Two active infinity marks during and after the warning. No hit or kill established.",
                        principle="Before an incoming attack, check both active weapon slots for unlimited ammo and distinguish the reserve."});
                    warning=null;
                }
                if (e.warning || e.clear) { cleared=e.clear ? e : null; damage=null; }
                if (cleared!=null && e.sample-cleared.sample<=32)
                {
                    if (e.damaged>0 && last!=null && last.damaged==e.damaged && e.sample==last.sample+1) damage=e;
                    if (damage!=null && e.repair && e.timers>=2)
                    {
                        steps.Add(new ModelStep {from=cleared.sample,to=e.sample,topic="post-wave repair",
                            evidence="Threat neutralized, tower read "+damage.damaged+"/500 twice, then repair tool and simultaneous timers.",
                            principle="After a wave inspect tower health and nearby damage. Check the repair area and recheck health after timers expire."});
                        cleared=damage=null;
                    }
                }
                if (e.upgradeRisk && last!=null && last.upgradeRisk && e.sample==last.sample+1 &&
                    !steps.Any(x=>x.topic=="headquarters warning"))
                    steps.Add(new ModelStep {from=last.sample,to=e.sample,topic="headquarters warning",
                        evidence="A strong attack warning accompanied the headquarters upgrade on consecutive views.",
                        principle="Before a headquarters upgrade check defence coverage, live power and ammunition. Watch the threat countdown during the upgrade."});
                if (e.selection=="armory") armory=e;
                if (armory!=null && last!=null && e.armoryReady && last.armoryReady &&
                    e.sample==last.sample+1 && e.sample-armory.sample<=90)
                {
                    steps.Add(new ModelStep {from=armory.sample,to=e.sample,topic="armory",
                        evidence="Armory preview followed by repeated completion and automatic ammunition manufacturing notice.",
                        principle="When ammo limits combat, check whether the armory is finished and powered. Verify the reserve rises before relying on it."});
                    armory=null;
                }
                if (e.square)
                {
                    if (square!=null && e.sample-square.sample<=4)
                    {
                        steps.Add(new ModelStep {from=square.sample,to=e.sample,topic="factory layout",
                            evidence="Four construction timers in two rows on repeated views following "+square.selection+" and nearby ore.",
                            principle="Check whether a deposit fits a compact two by two group of factories. Reserve access and nearby power space."});
                        square=null;
                    }
                    else if (e.selection=="carbonium factory" && (e.ore || last!=null && last.ore && last.sample+1==e.sample) ||
                        e.selection=="ironium factory" && (e.ironOre || last!=null && last.ironOre && last.sample+1==e.sample))
                        square=e;
                }
                if (exhausted!=null && e.sample-exhausted.sample>80) exhausted=expansion=added=null;
                if (e.cores==0 && e.towers>=0 && e.towers<6 && exhausted==null) exhausted=e;
                if (exhausted!=null && e.selection=="ai hub") expansion=e;
                if (expansion!=null && e.cores>0 && e.coreCapacity>exhausted.coreCapacity) added=e;
                if (added!=null && e.towers>exhausted.towers && e.sample-exhausted.sample<=80)
                {
                    steps.Add(new ModelStep {from=exhausted.sample,to=e.sample,topic="core capacity",
                        evidence="Zero free cores at "+exhausted.towers+" towers. Hub preview at "+expansion.sample+
                            ", capacity "+exhausted.coreCapacity+" to "+added.coreCapacity+", towers to "+e.towers,
                        principle="When tower progress stalls at zero free cores, check power, expand AI Hub capacity and confirm free cores before resuming towers."});
                    exhausted=expansion=added=null;
                }
                if (last!=null && last.towers==6 && last.selection=="sentinel tower" && e.sample==last.sample+1 &&
                    last.cores>0 && last.cores==e.cores+1 && last.coreCapacity==e.coreCapacity &&
                    last.cost>0 && last.stock>=last.cost && last.stock-e.stock>=last.cost*3/4 &&
                    last.stock-e.stock<=last.cost && e.stock>=0 && last.capacity==e.capacity)
                    steps.Add(new ModelStep {from=last.sample,to=e.sample,topic="additional defence",
                        evidence="Tower target already met. Preview, one fewer free core and stock "+last.stock+" to "+e.stock,
                        principle="Inspect coverage after the minimum. Check spare capacity and threat direction before optional reinforcement."});
                if (e.selection=="sentinel tower" && e.towers>=0 && e.towers<6) tower=e;
                else if (tower!=null && e.towers==6 && e.sample-tower.sample<=16)
                {
                    steps.Add(new ModelStep {from=tower.sample,to=e.sample,topic="tower progress",
                        evidence="Sentinel Tower preview at "+tower.towers+"/6, objective then 6/6",
                        principle="Treat the tower count as a minimum. Recheck coverage, power and spare cores before deciding whether to expand."});
                    tower=null;
                }
                if (e.excavation && e.stock>=0 && mining==null) mining=e;
                if (mining!=null && (e.sample-mining.sample>14 || e.stock>=0 && e.stock<mining.stock)) mining=null;
                if (mining!=null && e.stock>=mining.stock+3 && e.stock-mining.stock<=32*(e.sample-mining.sample) && e.capacity==mining.capacity)
                {
                    steps.Add(new ModelStep {from=mining.sample,to=e.sample,topic="excavation",
                        evidence="Ore and hold prompt, then stock "+mining.stock+" to "+e.stock,
                        principle="Approach a deposit, verify the excavation prompt and check stock for a gain before continuing."});
                    mining=null;
                }
                if (e.supply>=0 && e.supply<e.demand)
                {
                    if (deficit==null || e.sample-deficit.sample>48) { deficit=e; generation=null; }
                    restored=0;
                }
                if (deficit!=null && (e.selection=="wind turbine" || e.selection.StartsWith("solar panel") ||
                    e.selection.StartsWith("carbonium power"))) generation=e;
                if (deficit!=null && generation!=null && e.demand==deficit.demand && e.supply>=e.demand &&
                    e.sample-deficit.sample<=48 && ++restored>=2)
                {
                    steps.Add(new ModelStep {from=deficit.sample,to=e.sample,topic="power",
                        evidence="Supply "+deficit.supply+"/"+deficit.demand+", "+generation.selection+
                            " inspected, then "+e.supply+"/"+e.demand,
                        principle="When demand exceeds supply, check generation and connections. Recheck the live balance twice before adding more loads."});
                    deficit=generation=null;
                    restored=0;
                }
                if (metal!=null && (e.sample-metal.sample>110 || e.ironCost>e.ironAvailable && metal.selection!=e.selection))
                {
                    metal=null;
                    ironVisit=ironGains=0;
                }
                if (e.ironCost>e.ironAvailable && e.ironAvailable>=0 && (e.ironStock<0 || Math.Abs(e.ironStock-e.ironAvailable)<=3) && e.cost>0 && e.available>=e.cost &&
                    (metal==null || metal.selection!=e.selection))
                {
                    metal=e;
                    steps.Add(new ModelStep {from=e.sample,to=e.sample,topic=e.selection,
                        evidence="Carbonium sufficient but Ironium "+e.ironAvailable+" of "+e.ironCost,
                        principle="Check all required materials, even when the first stock counter covers the price."});
                }
                if (metal!=null && e.sample-metal.sample<=110)
                {
                    if (e.ironOre && ironVisit==0) ironVisit=e.sample;
                    if (e.ironStock>=0 && e.ironStock<metal.ironCost) ironGains=0;
                    if (ironVisit>0 && e.ironStock>=metal.ironCost && e.ironStock!=e.stock && ++ironGains>=2)
                    {
                        steps.Add(new ModelStep {from=metal.sample,to=e.sample,topic="iron supply",
                            evidence=metal.selection+" needed "+metal.ironCost+" Ironium, held "+metal.ironAvailable+
                                ". Ore visible at "+ironVisit+", then held "+e.ironStock,
                            principle="When Ironium limits a defence order, locate its ore and confirm a stock gain before resuming the order."});
                        metal=null;
                        ironVisit=ironGains=0;
                    }
                }
                if (e.available<e.cost && e.cost>0 && (need==null || need.selection!=e.selection || e.sample-need.sample>55)) need=e;
                if (need!=null && e.selection==need.selection && e.sample-need.sample<=55 &&
                    e.cost==need.cost && !e.shortage && e.available>=e.cost && e.available==e.stock && need.stock==need.available)
                {
                    steps.Add(new ModelStep {from=need.sample,to=e.sample,topic=e.selection,
                        evidence="Cost "+e.cost+", available "+need.available+" then "+e.available,
                        principle="Compare the live price with current stock. If short, replenish and check the same plan again before spending."});
                    need=null;
                }
                if (preview!=null && e.sample-preview.sample<=3 && e.stock>=0 && preview.capacity==e.capacity &&
                    preview.stock-e.stock==preview.cost)
                {
                    steps.Add(new ModelStep {from=preview.sample,to=e.sample,topic=preview.selection,
                        evidence="Preview cost "+preview.cost+", stock "+preview.stock+" to "+e.stock,
                        principle="After a matching stock deduction wait for construction or objective feedback before another order."});
                    preview=null;
                }
                if (e.selection!="") preview=e.cost>0 && e.available==e.stock && !e.shortage?e:null;
                if (last!=null && last.magazine>e.magazine && e.magazine>=0 && e.sample-last.sample<=3)
                    steps.Add(new ModelStep {from=last.sample,to=e.sample,topic="weapon",
                        evidence="Magazine "+last.magazine+" to "+e.magazine,
                        principle="Check ammo after a short attack. Expenditure alone does not establish a hit."});
                last=e;
            }
            return steps;
        }

        private static List<Example> Examples(IEnumerable<string> lines,string source)
        {
            var frames=new List<Example>();
            bool active=false;
            foreach (string line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.Length>65536) return new List<Example>();
                var row=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(line);
                if (Field(row,"run")!=source) continue;
                string kind=Field(row,"kind");
                var detail=row["detail"] as Dictionary<string,object>;
                if (kind=="attempt") return new List<Example>();
                if (detail==null) continue;
                if (kind=="start") active=Field(detail,"game")=="Riftbreaker" &&
                    (Field(detail,"mode")=="watch" || Field(detail,"mode")=="demonstrate");
                if (!active || kind!="watch" && kind!="demonstration") continue;
                int sample=Number(detail,"sample");
                if (sample<=0 || frames.Count>=1800 || frames.Count>0 && sample<=frames[frames.Count-1].sample) return new List<Example>();
                frames.Add(ReadExample(sample,Field(detail,"observed")));
            }
            return frames;
        }

        // Count distinct visits, not the number of frames a tooltip stayed open.
        // A repeated switch predicts what to inspect next, never what to click.
        private static List<ModelStep> InspectionOrder(List<Example> frames)
        {
            var links=new List<ModelStep>();
            Example previous=null, current=null;
            int last=0, observedAt=0;
            bool confirmed=false;
            foreach (var e in frames)
            {
                if (e.defeat || e.sample<=last || e.sample-last>6)
                {
                    current=previous=null;
                    confirmed=false;
                }
                if (e.defeat || e.selection=="") continue;
                int prior=last;
                last=e.sample;
                if (current==null || current.selection!=e.selection)
                {
                    previous=confirmed ? current : null;
                    observedAt=prior;
                    current=e;
                    confirmed=false;
                    continue;
                }
                if (confirmed) continue;
                confirmed=true;
                if (previous==null) continue;
                links.Add(new ModelStep {from=previous.sample,to=e.sample,observedAt=observedAt,topic=previous.selection,
                    evidence=e.selection});
            }
            return links;
        }

        private static string PredictInspection(IEnumerable<ModelStep> previous)
        {
            var groups=previous.GroupBy(x=>x.evidence).OrderByDescending(x=>x.Count()).ToArray();
            if (groups.Length==0 || groups[0].Count()<2 || groups[0].Count()*2<=groups.Sum(g=>g.Count())) return "";
            return groups[0].Key;
        }

        private static IEnumerable<string> NextInspections(List<ModelStep> visits)
        {
            foreach (var group in visits.GroupBy(x=>x.topic))
            {
                string best=PredictInspection(group);
                if (best=="") continue;
                yield return "After inspecting "+group.Key+", consider checking "+best+
                    " next ("+group.Count(x=>x.evidence==best)+" of "+group.Count()+" observed switches). Verify the need first.";
            }
        }

        // Score each prediction before updating its counts with the observed switch.
        private sealed class Prediction
        {
            public int from, to;
            public string tool, predicted, actual;
        }

        private static List<Prediction> ShadowReview(List<ModelStep> history,List<ModelStep> switches)
        {
            var predictions=new List<Prediction>();
            foreach (var next in switches)
            {
                string predicted=PredictInspection(history.Where(x=>x.topic==next.topic));
                if (predicted!="")
                    predictions.Add(new Prediction {from=next.from,to=next.to,tool=next.topic,
                        actual=next.evidence,predicted=predicted});
                history.Add(next);
            }
            return predictions;
        }

        // Import only sessions marked as demonstrations.
        // Match prices before learning spending order. A tooltip alone is a preview.
        private List<string> TeachingSources()
        {
            string index=FileAt("demonstrations.txt");
            if (!File.Exists(index)) return new List<string>();
            return File.ReadLines(index).Where(x=>Regex.IsMatch(x,@"^\d{8}-\d{9}$")).Distinct()
                .OrderByDescending(x=>x,StringComparer.Ordinal).Take(8).Reverse().ToList();
        }

        private void Imitate()
        {
            var sources=TeachingSources();
            if (sources.Count==0) { Log("unclear","No designated demonstration"); return; }
            var lessons=new List<string>();
            var visits=new List<ModelStep>();
            var recipes=InstalledRecipes();
            foreach (string source in sources)
            {
                var frames=Examples(File.ReadLines(FileAt("events.jsonl")).Where(x=>x.Contains(source)),source);
                if (frames.Count==0) continue;
                ObserveLayout(source,frames);
                var steps=InferSteps(frames).Concat(ObservedOrders(frames,recipes)).OrderBy(x=>x.to).ToList();
                var timeline=frames.Where(x=>x.cost>0 || x.excavation || x.construction || x.cue!="" || x.clear || x.damaged>=0 || x.repair || x.armoryReady || x.warning || x.square || x.bothInfinite || x.ironOre || x.supply>=0 || x.towers>=0).ToArray();
                var switches=InspectionOrder(frames);
                var predictions=ShadowReview(visits,switches);
                int correct=predictions.Count(x=>x.actual==x.predicted);
                var reviews=ReviewInspections(frames,switches,predictions,recipes);
                var result=new { source, samples=frames.Count, steps, switches, timeline, correct, predictions, reviews, recipes, verifiedReplay=false };
                File.WriteAllText(FileAt("teacher-"+source+".json"),json.Serialize(result),Utf8);
                foreach (var s in steps)
                    if (!lessons.Contains(s.principle)) lessons.Add(s.principle);
                Log("imitation",new {source, samples=frames.Count, observations=steps.Count, correct, predicted=predictions.Count, switches=switches.Count,
                    guided=reviews.Count(x=>x.predicted!=""), matched=reviews.Count(x=>x.predicted==x.actual),
                    order=steps.Take(24).Select(x=>x.topic).ToArray()});
            }
            lessons.InsertRange(0,NextInspections(visits));
            File.WriteAllLines(FileAt("teacher-rules.txt"),lessons,Utf8);
            Log("teacher-rules",new {lessons=lessons.Count, verifiedReplay=false});
        }

        private static int TeacherMatch(string rule,string focus,bool scouting)
        {
            if (rule.Length>200 || !StudyAllowed(rule)) return 0;
            if (scouting)
                return ScoutStudy(rule) && Regex.IsMatch(rule,@"(?i)\b(weapon|reserve|ammo|attack|scout|retreat)\b") &&
                    !Regex.IsMatch(rule,@"(?i)\b(armory|tower|repair|headquarters|power)\b") ? 1 : 0;
            const string prefix="After inspecting ";
            if (rule.StartsWith(prefix))
            {
                int end=rule.IndexOf(',');
                return end>prefix.Length && focus.IndexOf(rule.Substring(prefix.Length,end-prefix.Length),
                    StringComparison.OrdinalIgnoreCase)>=0 ? 1 : 0;
            }
            const string terms=@"\b(communication|factory|deposit|ore|energy|power|wave|repair|tower|armory|ammo|defence|headquarters|weapon|slot|attack|upgrade|ironium|material|core|hub|coverage|stock|excavation|threat|supply|demand|price)s?\b";
            string topic=Regex.Replace(focus.ToLowerInvariant(),@"\bfactories\b","factory");
            string lesson=Regex.Replace(rule.ToLowerInvariant(),@"\bfactories\b","factory");
            return Regex.Matches(lesson,terms).Cast<Match>().Select(m=>m.Groups[1].Value).Distinct()
                .Count(word=>Regex.IsMatch(topic,@"\b"+word+@"s?\b"));
        }

        private string TeacherContext(string focus)
        {
            string path=FileAt("teacher-rules.txt");
            if (game!="Riftbreaker" || !File.Exists(path) || new FileInfo(path).Length>8192) return "";
            var rules=File.ReadLines(path).Select(x=>new {rule=x, score=TeacherMatch(x,focus,drill)})
                .Where(x=>x.score>0).OrderByDescending(x=>x.score).Select(x=>x.rule).Take(3).ToArray();
            return rules.Length==0?"":"\nObserved owner strategy, subject to current scope and fresh evidence:\n"+string.Join("\n",rules);
        }
    }
}
