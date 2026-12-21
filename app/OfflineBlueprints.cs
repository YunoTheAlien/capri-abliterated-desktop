using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace CapriDesktop
{
    internal sealed partial class OfflineGame
    {
        // Entity names differ from the English HUD. Keep the translation here,
        // never infer an order price from the player's current stock.
        private sealed class Recipe
        {
            public string tool, requirement;
            public int carbonium, ironium, cores, upkeep, generation;
        }

        private static Recipe ReadRecipe(string tool,string data)
        {
            data=Regex.Replace(data,@"//[^\r\n]*","");
            var prices=CostTable(data);
            if (!prices.ContainsKey("carbonium") || prices["carbonium"]<=0 ||
                prices.Keys.Any(x=>x!="carbonium" && x!="steel" && x!="ai")) return null;
            var result=new Recipe {tool=tool, carbonium=prices["carbonium"]};
            prices.TryGetValue("steel",out result.ironium);
            prices.TryGetValue("ai",out result.cores);
            var needed=Regex.Match(data,@"\brequire\s+""([a-z0-9_]+)""");
            result.requirement=needed.Groups[1].Value.Replace("_"," ");
            // Only converter inputs count as demand. Ignore storage maxima.
            foreach (Match block in Regex.Matches(data,@"\b(in|out)\s*\{((?:\s*GameplayResource\s*\{[^{}]*\})*)\s*\}"))
            {
                var watts=Regex.Match(block.Groups[2].Value,@"\bresource\s+""energy""\s+value\s+""(\d{1,5})""");
                if (!watts.Success) continue;
                if (block.Groups[1].Value=="in") result.upkeep=int.Parse(watts.Groups[1].Value);
                else result.generation=int.Parse(watts.Groups[1].Value);
            }
            return result;
        }

        private List<Recipe> InstalledRecipes()
        {
            var recipes=new List<Recipe>();
            if (game!="Riftbreaker") return recipes;
            string file=Path.Combine(root,@"packs\00_win_data.zip");
            if (!File.Exists(file)) return recipes;
            var names=new Dictionary<string,string> {
                {"main/communications_hub","communication hub"}, {"main/armory","armory"},
                {"main/headquarters","headquarters"}, {"defense/ai_hub","ai hub"},
                {"defense/tower_basic","sentinel tower"}, {"energy/wind_turbine","wind turbine"},
                {"energy/energy_connector","energy connector"}, {"energy/energy_storage","energy storage"},
                {"resources/carbonium_factory","carbonium factory"}, {"resources/steel_factory","ironium factory"},
                {"resources/solid_material_storage","solid material storage"}
            };
            using (var pack=ZipFile.OpenRead(file))
            foreach (var item in names)
            {
                var entry=pack.GetEntry("entities/buildings/"+item.Key+".ent");
                if (entry==null || entry.Length>131072) continue;
                using (var reader=new StreamReader(entry.Open()))
                {
                    var spec=ReadRecipe(item.Value,reader.ReadToEnd());
                    if (spec!=null) recipes.Add(spec);
                }
            }
            return recipes;
        }

        private static string BuildTarget(string objective)
        {
            var m=Regex.Match(objective,@"(?i)^(?:build|construct|establish)\s+(?:an? |the |at least \d+ )?([a-z0-9 ]+?)(?:\.? \d+/\d+| to expand the number of [a-z0-9]+ cores)?$");
            if (!m.Success) return "";
            return m.Groups[1].Value.Trim().ToLowerInvariant().Replace("communications hub","communication hub").Replace("headquarters building","headquarters")
                .Replace("sentinel towers","sentinel tower").Replace("a1 hub","ai hub");
        }

        private sealed class Inspection
        {
            public string tool="", reason="";
            public bool objective;
        }

        // A single tooltip or deduction does not confirm construction. Match
        // installed costs, two visible prices and the named game notice.
        private static IEnumerable<ModelStep> ObservedOrders(List<Example> frames,List<Recipe> recipes)
        {
            Example preview=null, last=null;
            Recipe order=null;
            foreach (var e in frames)
            {
                if (last==null || e.defeat || e.sample!=last.sample+1) { preview=last=null; order=null; }
                if (e.defeat) continue;
                if (last!=null && e.selection!="" && e.selection==last.selection)
                {
                    var r=recipes.FirstOrDefault(x=>x.tool==e.selection);
                    if (r!=null && e.cost==r.carbonium && last.cost==r.carbonium &&
                        e.available>=e.cost && last.available>=last.cost && !e.shortage && !last.shortage &&
                        (r.ironium==0 || e.ironCost==r.ironium && last.ironCost==r.ironium) &&
                        e.targets.Contains(r.tool) && last.targets.Contains(r.tool))
                    {
                        preview=e;
                        order=r;
                    }
                }
                if (order!=null && last!=null && e.pending==order.tool && last.pending==order.tool &&
                    e.sample-preview.sample<=12 && last.stock>=0 && last.stock<preview.available &&
                    (order.ironium==0 || last.ironStock>=0 && last.ironStock<preview.ironAvailable))
                {
                    yield return new ModelStep {from=preview.sample,to=e.sample,topic=order.tool,
                        evidence="Two prices matched installed costs. Stocks fell and the game twice reported construction in progress.",
                        principle="For "+order.tool+" check "+order.carbonium+" Carbonium, "+order.ironium+
                            " Ironium and "+order.upkeep+" power. Once construction starts, wait for completion before repeating the order."};
                    order=null;
                }
                last=e;
            }
        }

        private sealed class ReviewPoint
        {
            public int sample;
            public string tool,predicted,actual,reason;
        }

        // Only use the two samples at or before the previous tool's last view.
        // The later confirmation labels the outcome, never the prediction.
        private static List<ReviewPoint> ReviewInspections(List<Example> frames,List<ModelStep> switches,
            List<Prediction> baseline,List<Recipe> recipes)
        {
            var results=new List<ReviewPoint>();
            var deferred=new HashSet<string>();
            foreach (var link in switches)
            {
                var old=baseline.FirstOrDefault(x=>x.from==link.from && x.to==link.to);
                int i=frames.FindIndex(x=>x.sample==link.observedAt);
                string prior=old==null?"":old.predicted;
                var choice=i<=0 ? new Inspection() : InspectNext(frames[i-1],frames[i],recipes,prior);
                // Affordable orders can wait. Once skipped, retain the budget
                // for planning but stop guessing this order on every visit.
                if (choice.objective && deferred.Contains(choice.tool)) choice.tool=prior;
                else if (choice.objective && choice.tool!=link.evidence) deferred.Add(choice.tool);
                results.Add(new ReviewPoint {sample=link.observedAt,tool=link.topic,
                    predicted=choice.tool,reason=choice.reason,actual=link.evidence});
            }
            return results;
        }

        // The local model only sees past choices and numeric readings from a
        // demonstration. No game process, pictures or future labels are passed.
        private void Rehearse(int count)
        {
            var recipes=InstalledRecipes();
            if (recipes.Count==0) throw new InvalidDataException("Missing installed building references");
            var history=new List<ModelStep>();
            int asked=0, matched=0, abstained=0, available=0;
            var pending=new Queue<Action>();
            foreach (string source in TeachingSources())
            {
                var frames=Examples(File.ReadLines(FileAt("events.jsonl")).Where(x=>x.Contains(source)),source);
                if (frames.Count==0) continue;
                var switches=InspectionOrder(frames);
                int start=history.Count;
                var baseline=ShadowReview(history,switches);
                var reviews=ReviewInspections(frames,switches,baseline,recipes);
                for (int j=0;j<reviews.Count;j++)
                {
                    var point=reviews[j];
                    int i=frames.FindIndex(e=>e.sample==point.sample);
                    if (i<1 || frames[i-1].sample+1!=point.sample) continue;
                    var pair=new[] {frames[i-1],frames[i]};
                    var prior=history.Take(start+j).Where(x=>x.topic==point.tool)
                        .GroupBy(x=>x.evidence).Select(g=>new {tool=g.Key,visits=g.Count()}).ToArray();
                    var allowed=recipes.Select(x=>x.tool).Where(x=>x!=point.tool).Concat(new[] {"uncertain"}).ToArray();
                    var data=new {current=point.tool,earlierSwitches=prior,
                        objectives=pair[0].targets.Intersect(pair[1].targets).Where(t=>recipes.Any(x=>x.tool==t)).ToArray(),
                        readings=pair.Select(e=>new {e.stock,e.ironStock,e.supply,e.demand,e.cores,e.towers,
                            e.warning,e.ore,e.ironOre,e.construction}).ToArray(), check=point.reason,
                        candidate=point.predicted,choices=allowed};
                    available++;
                    pending.Enqueue(delegate {
                        var schema=new {type="object",properties=new {tool=new {type="string",@enum=allowed}},required=new[] {"tool"}};
                        var reply=Ask("Predict the next distinct building tool the player will inspect from these observations. "+
                            "Use the objective, local game costs and past behaviour. An inspection does not mean placement. "+
                            "Negative readings mean unknown. Stock is Carbonium. Use uncertain if evidence is weak. "+
                            json.Serialize(data),null,schema);
                        string answer=Field(reply,"tool");
                        if (!allowed.Contains(answer)) throw new InvalidDataException("Unknown tool prediction");
                        asked++;
                        if (answer=="uncertain") abstained++;
                        else if (answer==point.actual) matched++;
                        Log("rehearsal",new {source,point.sample,point.tool,point.predicted,modelChoice=answer,
                            point.actual,point.reason,match=answer==point.actual});
                    });
                    if (pending.Count>count) pending.Dequeue();
                }
            }
            foreach (var predict in pending)
            {
                if (File.Exists(FileAt("STOP"))) break;
                turn++;
                predict();
            }
            Log("rehearsed",new {available,asked,matched,abstained,verifiedReplay=false});
        }

        private static Inspection InspectNext(Example a,Example b,List<Recipe> recipes,string history)
        {
            var none=new Inspection();
            if (a==null || b==null || a.defeat || b.defeat || a.sample+1!=b.sample) return none;
            var common=a.targets.Intersect(b.targets).ToArray();
            var job=recipes.FirstOrDefault(x=>common.Contains(x.tool) &&
                !(x.tool=="sentinel tower" && (a.towers==6 || b.towers==6)));
            bool grid=a.supply>=0 && b.supply>=0 && a.demand>0 && b.demand>0;
            int spare=grid ? Math.Min(a.supply-a.demand,b.supply-b.demand) : 0;
            int stock=Math.Min(a.stock,b.stock), metal=Math.Min(a.ironStock,b.ironStock);
            bool same=a.selection==b.selection && b.selection!="";
            var habit=new Inspection {tool=history,reason=history=="" ? "" : "Repeated tool switch in earlier observations. Check current need."};
            if (a.warning || b.warning)
            {
                if (history=="energy connector" && same && b.selection=="sentinel tower") return habit;
                return new Inspection {reason="Attack warning. Check the threatened approach before resuming the objective."};
            }
            if (a.construction || b.construction || a.armoryReady || b.armoryReady || a.upgradeRisk || b.upgradeRisk)
                return new Inspection {reason="Recheck the objective after the current construction or upgrade."};
            if (same && b.selection=="sentinel tower" && a.cores==0 && b.cores==0 && common.Contains("ai hub"))
                return new Inspection {tool="ai hub",reason="No free core on both previews. Inspect the requested AI Hub and its power cost."};
            if (job!=null && job.cores>0 && a.cores>=0 && b.cores>=0 && Math.Max(a.cores,b.cores)<job.cores)
                return new Inspection {tool="ai hub",reason="No free core for the next order. Check AI Hub capacity and power."};
            if (grid && a.supply<a.demand && b.supply<b.demand)
            {
                var source=recipes.Where(x=>x.generation>0 && x.requirement=="headquarters" && x.carbonium<=stock)
                    .OrderBy(x=>x.carbonium).FirstOrDefault();
                return new Inspection {tool=source==null?"":source.tool,
                    reason="Supply is below demand twice. Check connections and available generation before adding a load."};
            }
            if (job==null) return habit;
            string budget=job.tool+" needs "+job.carbonium+" Carbonium, "+job.ironium+" Ironium and "+job.upkeep+" power.";
            if (job.ironium>0 && metal>=0 && Math.Max(a.ironStock,b.ironStock)<job.ironium)
                return new Inspection {tool=history,reason=budget+" Check Ironium supply before ordering."};
            if (stock>=0 && Math.Max(a.stock,b.stock)<job.carbonium)
                return new Inspection {tool=history,reason=budget+" Check Carbonium supply before ordering."};
            if (job.upkeep>0 && grid && Math.Max(a.supply-a.demand,b.supply-b.demand)<job.upkeep)
                return new Inspection {tool=history,reason=budget+" Check generation and grid capacity first."};
            if (stock<job.carbonium || job.ironium>0 && metal<job.ironium ||
                job.cores>0 && Math.Min(a.cores,b.cores)<job.cores || job.upkeep>0 && (!grid || spare<job.upkeep))
                return new Inspection {tool=history,reason=budget+" Recheck missing or inconsistent HUD readings."};
            string verify=job.requirement=="" ? "Check the live price and site." :
                "Verify "+job.requirement+", price and site.";
            bool afterPower=same && recipes.Any(x=>x.tool==b.selection && (x.generation>0 || x.tool=="energy connector"));
            bool ready=afterPower && job.tool!=b.selection;
            return new Inspection {tool=ready ? job.tool : history,objective=ready,
                reason=budget+" Both readings cover these costs. "+verify};
        }
    }
}
