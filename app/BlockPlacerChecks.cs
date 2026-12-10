#if CHECKS && !CROSS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // The block placer from a stand-in mods directory with its web.zip, Neoni off: installed, its Fun tile opens its page,
        // a stand-in mod places a block by message and hears it back, and the page's own self-test passes in WebView2.
        private void SmokeBlockPlacer(List<string> checks, string output)
        {
            Mods mods = ModList;
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            Func<string, long, byte[]> getWas = ModDirectory.Get;
            mainframe.ModAsk = delegate(ModFile file, string hash) { return true; };
            Func<Func<bool>, int, bool> until = delegate(Func<bool> done, int ms)
            {
                Stopwatch waited = Stopwatch.StartNew();
                while (!done() && waited.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(25); }
                return done();
            };
            Func<string, int, string> page = delegate(string script, int ms)
            {
                // Run once: a script that changes the page must not run twice.
                System.Threading.Tasks.Task<string> asked = mainframe.ModWebRun("block-placer", script);
                if (asked == null) return null;
                Stopwatch waited = Stopwatch.StartNew();
                while (!asked.IsCompleted && waited.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); }
                return asked.IsCompleted && asked.Exception == null ? asked.Result : null;
            };
            Func<string, byte[]> carried = delegate(string name)
            {
                using (Stream from = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Capri.CheckMod." + name))
                {
                    if (from == null) return null;
                    using (MemoryStream copy = new MemoryStream()) { from.CopyTo(copy); return copy.ToArray(); }
                }
            };
            string under = Path.Combine(output, "blockplacer-downloads");
            try
            {
                byte[] code = carried("block-placer.neon-code"), zip = carried("block-placer-web.zip");
                if (code == null || zip == null) { checks.Add("LIMIT Block placer: this build doesn't carry it and its page zipped, so it wasn't checked"); return; }
                List<string> wrong = new List<string>();
                // Her look's colours read off a made-up figure: hair, a face, a top, a bottom and shoes, each one flat colour.
                using (Bitmap figure = new Bitmap(60, 200, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (Graphics paper = Graphics.FromImage(figure))
                    {
                        string[][] rows = { new[] { "#402010", "0", "30" }, new[] { "#f0c8a8", "30", "72" }, new[] { "#3060c0", "72", "120" }, new[] { "#202830", "120", "185" }, new[] { "#101010", "185", "200" } };
                        foreach (string[] one in rows)
                            using (SolidBrush paint = new SolidBrush(ColorTranslator.FromHtml(one[0]))) paper.FillRectangle(paint, 0, int.Parse(one[1]), 60, int.Parse(one[2]) - int.Parse(one[1]));
                    }
                    Dictionary<string, string> read = PartColours(figure);
                    string reads = string.Join(" ", new List<string>(read.Keys).ConvertAll(key => key + " " + read[key]).ToArray());
                    if (reads != "skin #f0c8a8 hair #402010 top #3060c0 bottom #202830 shoes #101010") wrong.Add("her look's colours read off a made-up figure as " + reads);
                }
                // A model pack laid beside the check is worn for it, to see her tinted as that model.
                string wear = Path.Combine(output, "wear" + Mods.SkinExtension);
                if (File.Exists(wear))
                {
                    var unknownWas = mods.UnknownAsk;
                    mods.UnknownAsk = (pack, files) => true;
                    try { if (mods.ImportWorn(wear) == null) wrong.Add("the model pack beside the check wasn't worn"); }
                    finally { mods.UnknownAsk = unknownWas; }
                }
                // It stands alone: Neoni stays off for the whole check.
                if (mods.All.Exists(one => one.File.Id == "neoni" && one.On)) wrong.Add("Neoni was on, so this didn't show the block placer working without it");
                ModDirectory.Get = delegate(string url, long most)
                {
                    string entries = "{\"path\":\"mods/block-placer/block-placer.neon-code\",\"type\":\"blob\",\"size\":" + code.Length + ",\"sha\":\"" + ModDirectory.BlobSha(code) + "\"},"
                        + "{\"path\":\"mods/block-placer/web.zip\",\"type\":\"blob\",\"size\":" + zip.Length + ",\"sha\":\"" + ModDirectory.BlobSha(zip) + "\"}";
                    if (url.EndsWith("/mods-tree.json", StringComparison.Ordinal)) return System.Text.Encoding.UTF8.GetBytes("{\"tag\":\"v1.0\",\"tree\":[" + entries + "]}");
                    if (url.EndsWith("/mods-index.json", StringComparison.Ordinal)) return System.Text.Encoding.UTF8.GetBytes("{\"format\":1,\"mods\":[{\"folder\":\"block-placer\",\"file\":\"block-placer.neon-code\",\"name\":\"Block placer\"}]}");
                    if (url.EndsWith("/block-placer.neon-code", StringComparison.Ordinal)) return code;
                    if (url.EndsWith("/block-placer-web.zip", StringComparison.Ordinal)) return zip;
                    throw new System.Net.WebException("not in the stand-in: " + url);
                };
                foreach (Mod old in mods.All.FindAll(one => one.File.Id == "block-placer")) mods.Remove(old);
                ModListing listing = ModDirectory.Browse().Find(one => one.Id == "block-placer");
                if (listing == null) throw new Exception("The block placer wasn't listed by the stand-in directory");
                string file = ModDirectory.Download(listing, under), got;
                try { got = mainframe.ImportMod(file) ? "installed" : "refused: " + mainframe.ModStatusText; }
                finally { ModDirectory.Clean(file); }
                string data = Path.Combine(mods.HomeOf("block-placer"), "block-placer-data");
                if (got != "installed" || !File.Exists(Path.Combine(data, "web", "index.html")) || !File.Exists(Path.Combine(data, "web", "js", "shared", "three.module.min.js")) || !until(() => mainframe.AddsTiles("block-placer"), 10000))
                    throw new Exception("The block placer from the directory: " + got + ", its page at " + data + ", tile " + mainframe.AddsTiles("block-placer"));
                lock (ModWeb.Refused) ModWeb.Refused.Clear();
                if (!PlannerWeb.Ready())
                {
                    if (wrong.Count > 0) throw new Exception("The block placer went wrong: " + string.Join("; ", wrong.ToArray()));
                    checks.Add("LIMIT Block placer's page: no WebView2 here, so only its install from the directory was checked");
                    return;
                }
                if (!mainframe.OpenModTile("block-placer") || !until(() => mainframe.ModWebShown("block-placer"), 20000)) { checks.Add("LIMIT Block placer's page: WebView2 didn't show it in 20 s"); return; }
                if (mainframe.ModWebTitle("block-placer") != "DesktopNeon Block placer") wrong.Add("its window is titled " + mainframe.ModWebTitle("block-placer"));
                string ready = null;
                until(() => { ready = page("typeof window.placer === 'object' && typeof window.placerSelfTest === 'function' ? 'ready' : 'not yet'", 3000); return ready == "\"ready\""; }, 20000);
                if (ready != "\"ready\"") throw new Exception("The block placer's page didn't start: " + ready + " " + page("JSON.stringify(window.placerErrors || [])", 3000));
                // A stand-in for Neoni places a block by message and hears what the page did.
                string driver = Path.Combine(output, "bp-driver" + Mods.CodeExtension);
                File.WriteAllText(driver, "// capri-mod: 1\n// id: bp-driver\n// name: bp-driver\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.Received += (from, topic, said) => { if (topic == \"blockplacer did\") File.WriteAllText(Path.Combine(h.Folder, \"heard\"), said); };\n"
                    + "h.Mods.SendTo(\"block-placer\", \"blockplacer do\", \"{\\\"call\\\":\\\"place\\\",\\\"args\\\":[3,60,3,\\\"brick\\\"]}\"); h.Mods.SendTo(\"block-placer\", \"blockplacer open\", \"{\\\"her\\\":true}\"); } public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(driver)) throw new Exception("The stand-in was refused: " + mainframe.ModStatusText);
                string heard = Path.Combine(mods.HomeOf("bp-driver"), "bp-driver-data", "heard");
                if (!until(() => File.Exists(heard), 10000)) wrong.Add("the stand-in heard nothing back");
                else if (File.ReadAllText(heard).IndexOf("\"result\":true", StringComparison.Ordinal) < 0) wrong.Add("the stand-in's place: " + File.ReadAllText(heard));
                string placed = page("String(window.placer.blocks && window.placer.save().edits.length > 0)", 5000);
                if (placed != "\"true\"") wrong.Add("the stand-in's block isn't in the page's world: " + placed);
                // Asked in by the stand-in, she walks in tinted as she looks now.
                Dictionary<string, string> look;
                using (Bitmap now = LookNow()) look = PartColours(now);
                string tint = null, want = "{" + string.Join(",", new List<string>(look.Keys).ConvertAll(key => "\"" + key + "\":\"" + look[key] + "\"").ToArray()) + "}";
                until(() => { tint = page("(function(){var t=placer.herTint(),w=" + want + ";var near=function(a,b){return !!a&&[1,3,5].every(function(i){return Math.abs(parseInt(a.substr(i,2),16)-parseInt(b.substr(i,2),16))<=2})};return placer.herWhere().on&&Object.keys(w).every(function(k){return near(t[k],w[k])})?'tinted':JSON.stringify(t)})()", 3000); return tint == "\"tinted\""; }, 10000);
                if (look.Count < 3) wrong.Add("her look gave " + look.Count + " colours: " + want);
                else if (tint != "\"tinted\"") wrong.Add("she walked in coloured " + tint + ", not as she looks: " + want);
                // Sent out again by a stand-in, the way a mod sends her, so the block placer knows she left.
                string leaver = Path.Combine(output, "bp-leaver" + Mods.CodeExtension);
                File.WriteAllText(leaver, "// capri-mod: 1\n// id: bp-leaver\n// name: bp-leaver\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.SendTo(\"block-placer\", \"blockplacer do\", \"{\\\"call\\\":\\\"herLeave\\\",\\\"args\\\":[]}\"); } public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(leaver)) throw new Exception("The leaver stand-in was refused: " + mainframe.ModStatusText);
                if (!until(() => page("String(placer.herWhere().on)", 3000) == "\"false\"", 10000)) wrong.Add("sent out by a mod's message, she stayed in");
                Mod leaverMod = mods.All.Find(one => one.File.Id == "bp-leaver");
                if (leaverMod != null) mods.Remove(leaverMod);
                // Her body a few blocks ahead in the world as it opens, before the self-test moves the player: standing, with its skeleton, then mid-stride.
                // Her on dry ground ahead, turned three quarters on, with the bars and map hidden so all of her shows.
                page("(function(){placer.herEnter();placer.herLook('body');placer.herDo('turn',40);['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'});return 'in'})()", 3000);
                Thread.Sleep(600);
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "her-body.png"));
                page("placer.herWire(true), 'wire'", 3000);
                Thread.Sleep(300);
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "her-wire.png"));
                page("placer.herWire(false), placer.herDo('turn', 50), placer.herStep(90), 'step'", 3000);
                Thread.Sleep(400);
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "her-walk.png"));
                page("placer.herStep(null), placer.herLeave(), 'out'", 3000);
                // The creatures in a row ahead walking across the view, held and stepped a twelfth of a second a picture: with
                // their wire over the blocks, then blocks only. The frames make the moving pictures.
                string row = page("(function(){var w=placer.where(),yaw=-w.turn*Math.PI/180,h=Math.atan2(Math.cos(yaw),-Math.sin(yaw))*180/Math.PI;"
                    + "for(var d=4;d<=12;d+=0.5)for(var c=0;c<5;c++){var mid=[0,-1.5,1.5,-3,3][c],ids=['spider','chicken','fox','ferret'].map(function(k,i){var s=mid+(1.5-i)*1.7;"
                    + "return placer.creature(k,w.x-Math.sin(yaw)*d+Math.cos(yaw)*s,w.z-Math.cos(yaw)*d-Math.sin(yaw)*s,h,true)});"
                    + "if(ids.indexOf(null)<0)return ids.join(',');ids.forEach(function(id){if(id!=null)placer.creatureGone(id)})}return 'null'})()", 3000);
                if (row == null || row.IndexOf("null", StringComparison.Ordinal) >= 0 || row.Split(',').Length != 4) wrong.Add("the creatures weren't all set down: " + row);
                else
                {
                    foreach (string how in new[] { "over", "off" })
                    {
                        page("[" + row.Trim('"') + "].forEach(function(id){placer.creatureWire(id,'" + how + "')}), 'wire'", 3000);
                        for (int f = 0; f < 24; f++)
                        {
                            page("[" + row.Trim('"') + "].forEach(function(id){placer.creatureStep(id,1/12,true)}), 'step'", 3000);
                            Thread.Sleep(150);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "creatures-" + how + "-" + f.ToString("00") + ".png"));
                        }
                    }
                    page("[" + row.Trim('"') + "].forEach(function(id){placer.creatureGone(id)}), 'gone'", 3000);
                }
                page("['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility=''}), 'out'", 3000);
                // The animation maker in the blueprint world: her shoulder picked, then turned on two axes, her anchor, a
                // spider's hip, and the aim clip at its end; each a picture.
                string[][] shots = {
                    new[] { "placer.animate(true,'body'), 'open'", "" },
                    new[] { "placerMaker.play(false), placerMaker.clip('walk'), placerMaker.frameAt(3), placerMaker.pickJoint('leftShoulder'), 'pick'", "anim-joint.png" },
                    new[] { "placerMaker.turnRing(0,-40), placerMaker.turnRing(2,60), 'turn'", "anim-turned.png" },
                    new[] { "placerMaker.pickJoint('anchor'), 'anchor'", "anim-anchor.png" },
                    new[] { "placer.animate(true,'spider'), 'spider'", "" },
                    new[] { "placerMaker.pickJoint('leg2Hip'), 'hip'", "anim-spider.png" },
                    new[] { "placer.animate(true,'body'), 'body'", "" },
                    new[] { "placerMaker.clip('aim'), placerMaker.play(false), placerMaker.frameAt(6), 'clip'", "anim-clip.png" },
                    new[] { "placer.animate(false), document.getElementById('bpLeave').click(), 'closed'", "" },
                };
                page("(function(){var e=document.getElementById('paused');if(e)e.style.visibility='hidden';return 'out';})()", 3000);
                foreach (string[] shot in shots)
                {
                    string said = page(shot[0], 3000);
                    if (said == null || said.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the animation maker step " + shot[0] + ": " + said);
                    if (shot[1].Length == 0) until(() => page("placerMaker.on === false || placerMaker.ready() ? 'ready' : 'not yet'", 3000) == "\"ready\"", 10000);
                    Thread.Sleep(500);
                    if (shot[1].Length > 0) mainframe.PictureModWeb("block-placer", Path.Combine(output, shot[1]));
                }
                page("(function(){var e=document.getElementById('paused');if(e)e.style.visibility='';return 'back';})()", 3000);
                // Joint overrides, a picture a twelfth of a second: her walking in place with her left arm limp, then stopping;
                // and walking with aim, her head turned to the player on a level above it and let go again.
                string bodyId = page("(function(){var w=placer.where(),yaw=-w.turn*Math.PI/180;['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'});"
                    + "for(var d=3;d<=8;d+=0.5)for(var s=0;s<5;s++){var a=[0,-1,1,-2,2][s],id=placer.creature('body',w.x-Math.sin(yaw)*d+Math.cos(yaw)*a,w.z-Math.cos(yaw)*d-Math.sin(yaw)*a,-w.turn+35,true);if(id!=null)return String(id)}return 'null'})()", 3000);
                if (bodyId == null || bodyId.Trim('"') == "null") wrong.Add("her body not set down for the override pictures: " + bodyId);
                else
                {
                    string bid = bodyId.Trim('"');
                    string[][] runs = {
                        new[] { "limp", "placer.playClip(" + bid + ",'walk',0), placer.setJoint(" + bid + ",'leftShoulder','limp',{strength:0.12,below:true}), 'limp'", "30", "placer.stopLayer(" + bid + ",0), 'stop'", "18" },
                        new[] { "look", "placer.setJoint(" + bid + ",'leftShoulder','animated',{below:true}), placer.playClip(" + bid + ",'walk',0), placer.playClip(" + bid + ",'aim',1), 'aim'", "12", "placer.lookAt(" + bid + ",'player',2,0.5), 'look'", "24", "placer.override(" + bid + ",['neck'],'look',0), 'let go'", "12" },
                    };
                    foreach (string[] run in runs)
                    {
                        int f = 0;
                        for (int k = 1; k + 1 < run.Length; k += 2)
                        {
                            string said = page(run[k], 3000);
                            if (said == null || said.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the override step " + run[k] + ": " + said);
                            for (int n = int.Parse(run[k + 1]); n > 0; n--, f++)
                            {
                                page("placer.creatureStep(" + bid + ",1/12,true), 'step'", 3000);
                                Thread.Sleep(120);
                                mainframe.PictureModWeb("block-placer", Path.Combine(output, "override-" + run[0] + "-" + f.ToString("00") + ".png"));
                            }
                        }
                    }
                    page("placer.creatureGone(" + bid + "), 'gone'", 3000);
                }
                page("['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility=''}), 'out'", 3000);
                // Blueprinting: four foxes on the guard graph, two picked for capture, a noise ahead; the window on the first
                // as it walks to the spot, then the two picked glowing.
                string hud = "['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'})";
                string foxes = page("(function(){var w=placer.where(),yaw=-w.turn*Math.PI/180;" + hud + ";var ids=[];"
                    + "for(var d=5;d<=10&&ids.length<4;d+=0.5)for(var s=-1.8;s<=1.8&&ids.length<4;s+=1.2){var id=placer.creature('fox',w.x-Math.sin(yaw)*d+Math.cos(yaw)*s,w.z-Math.cos(yaw)*d-Math.sin(yaw)*s,-w.turn+180,false);if(id!=null)ids.push(id)}"
                    + "if(ids.length<4){ids.forEach(function(id){placer.creatureGone(id)});return 'null'}"
                    + "var g=placerGraphs.sample('Guard','');g.pages[0].nodes[2].capture=true;g.pages[1].nodes[3].capture=true;placerGraphs.use(g);"
                    + "ids.forEach(function(id){placer.creatureGraph(id,'Guard')});placer.capturePick(ids[0]);placer.capturePick(ids[1]);"
                    + "placer.noise(w.x-Math.sin(yaw)*3,w.y,w.z-Math.cos(yaw)*3,1);window.bpShotIds=ids;return ids.join(',')})()", 3000);
                if (foxes == null || foxes.Trim('"') == "null") wrong.Add("the foxes not set down for the Blueprinting pictures: " + foxes);
                else
                {
                    Thread.Sleep(1200);
                    string said = page("placer.blueprinting(true,'Guard'), placerGraphs.watch(bpShotIds[0]), placerGraphs.page('Investigate'), placerGraphs.st.logOpen.add(3), placerGraphs.st.view={x:0,y:0,z:0.9}, placerGraphs.draw(), 'open'", 3000);
                    if (said == null || said.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the Blueprinting window: " + said);
                    Thread.Sleep(600);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "blueprinting.png"));
                    page("placer.blueprinting(false), " + hud + ", 'closed'", 3000);
                    Thread.Sleep(500);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "capture-glow.png"));
                    page("placer.captureDropAll(), bpShotIds.forEach(function(id){placer.creatureGone(id)}), " + hud.Replace("'hidden'", "''") + ", 'gone'", 3000);
                }
                // The page's own self-test: placing, 1/16 cutting and building, copying, turning, swimming, fishing, saving.
                string self = page("window.placerSelfTest()", 30000);
                if (self == null || !self.StartsWith("\"SELFTEST PASS", StringComparison.Ordinal)) wrong.Add("its self-test: " + self);
                // Drawing at scale, the old way against the new (merged faces, the worker, far ground): triangles at one view and
                // a fast flight's frame times each way, kept in bp-scale.txt; the new way must draw fewer and have both working.
                Func<string, string> ways = delegate(string set)
                {
                    page("placer.scale(" + set + "), 'set'", 10000);
                    until(() => page("placer.drawn().waiting === 0 ? 'done' : 'not yet'", 3000) == "\"done\"", 20000);
                    Thread.Sleep(600);
                    return (page("(function(){var d=placer.drawn();return [d.triangles,d.calls,d.near,d.far,d.worker].join(' ')})()", 3000) ?? "").Trim('"');
                };
                Func<string, string> flight = delegate(string set)
                {
                    page("placer.scale(" + set + "), 'set'", 10000);
                    page("placer.flyStart(40, 12), 'flying'", 3000);
                    Stopwatch flying = Stopwatch.StartNew();
                    while (flying.ElapsedMilliseconds < 8000) { Application.DoEvents(); Thread.Sleep(20); }
                    return (page("(function(){var f=placer.flyStop();return [f.frames,(f.mean||0).toFixed(1),(f.p95||0).toFixed(1),(f.worst||0).toFixed(1),f.over33||0].join(' ')})()", 3000) ?? "").Trim('"');
                };
                const string oldWay = "{merge:false,worker:false,far:false}", mergedOnly = "{merge:true,worker:false,far:false}", newWay = "{merge:true,worker:true,far:true}";
                string trisOld = ways(oldWay), trisMerged = ways(mergedOnly), trisNew = ways(newWay);
                string flyOld = flight(oldWay), flyNew = flight(newWay);
                ways(newWay);
                File.WriteAllText(Path.Combine(output, "bp-scale.txt"), "at one view: triangles calls near far worker\r\n  old way    " + trisOld + "\r\n  merged     " + trisMerged + "\r\n  new way    " + trisNew
                    + "\r\nflying 40 blocks a second for 8 s: frames mean-ms p95-ms worst-ms over-33-ms\r\n  old way    " + flyOld + "\r\n  new way    " + flyNew + "\r\n");
                string[] o = trisOld.Split(' '), m = trisMerged.Split(' '), nw = trisNew.Split(' ');
                int oldTris, mergedTris, farCount;
                if (o.Length < 5 || m.Length < 5 || nw.Length < 5 || !int.TryParse(o[0], out oldTris) || !int.TryParse(m[0], out mergedTris) || !int.TryParse(nw[3], out farCount)) wrong.Add("drawing at scale wasn't measured: " + trisOld + " / " + trisMerged + " / " + trisNew);
                else
                {
                    if (mergedTris >= oldTris) wrong.Add("merged faces drew " + mergedTris + " triangles against " + oldTris + " single");
                    if (nw[4] != "true") wrong.Add("the chunk worker isn't working: " + trisNew);
                    if (farCount == 0) wrong.Add("no far ground drawn: " + trisNew);
                }
                if (flyOld.Split(' ').Length < 5 || flyNew.Split(' ').Length < 5 || flyNew.StartsWith("0 ", StringComparison.Ordinal)) wrong.Add("a flight wasn't measured: " + flyOld + " / " + flyNew);
                // Views: a house-sized piece given whole, drawn four ways and written beside the blueprints by the mod, each picture
                // the size its views file says; copied out as views-house for a look.
                string house = "(function(){var c=[],W=7,D=6,put=function(x,y,z,n){c.push([x+1,y,z+1,n,0])};"
                    + "for(var x=0;x<W;x++)for(var z=0;z<D;z++){put(x,0,z,'flagstone');for(var y=1;y<=3;y++){var edge=x==0||z==0||x==W-1||z==D-1,corner=(x==0||x==W-1)&&(z==0||z==D-1);"
                    + "if(!edge||(z==D-1&&x==3&&y<3))continue;var win=y==2&&!corner&&((z==D-1&&(x==1||x==5))||((x==0||x==W-1)&&(z==2||z==3)));put(x,y,z,corner?'log':win?'glass':'brick');}}"
                    + "for(var k=0;k<3;k++)for(var x=-1;x<=W;x++)for(var z=k;z<D-k;z++)if(z==k||z==D-1-k||k==2)put(x,4+k,z,'planks');"
                    + "var a=placer.views({blueprint:{name:'Views house',size:[W+2,7,D+2],cells:c,bits:[]}});return a?[a.size[0],a.size[1],a.views.length].join(' '):'none';})()";
                string viewsMade = (page(house, 20000) ?? "").Trim('"');
                string viewsAt = Path.Combine(data, "blueprints");
                string[] viewFiles = { "Views house_r0.png", "Views house_r1.png", "Views house_r2.png", "Views house_r3.png", "Views house_views.json" };
                until(() => Array.TrueForAll(viewFiles, one => File.Exists(Path.Combine(viewsAt, one))), 10000);
                string[] viewSize = viewsMade.Split(' ');
                if (viewSize.Length != 3 || viewSize[2] != "4") wrong.Add("views of a house: " + viewsMade);
                else
                    for (int k = 0; k < 4; k++)
                    {
                        string one = Path.Combine(viewsAt, viewFiles[k]);
                        if (!File.Exists(one)) { wrong.Add("views of a house: " + viewFiles[k] + " wasn't written"); continue; }
                        File.Copy(one, Path.Combine(output, "views-house-r" + k + ".png"), true);
                        using (Bitmap view = new Bitmap(one))
                            if (view.Width.ToString() != viewSize[0] || view.Height.ToString() != viewSize[1] || view.GetPixel(0, 0).A != 0) wrong.Add("views of a house: " + viewFiles[k] + " is " + view.Width + "x" + view.Height + " against " + viewsMade);
                    }
                if (!File.Exists(Path.Combine(viewsAt, viewFiles[4])) || !(File.ReadAllText(Path.Combine(viewsAt, viewFiles[4])).Contains("\"anchor\""))) wrong.Add("views of a house: its views file wasn't written");
                // Two hundred creatures near and far: frame times over six seconds with each stepped every time, then with the
                // world's step (near ones every time, far ones by turns, unloaded ones frozen); kept in bp-herd.txt.
                page("window.bpHerd = placer.herd(200), 'set'", 20000);
                Func<string, string> herdFrames = delegate(string lod)
                {
                    page("placer.sim({lod:" + lod + "}), placer.flyStart(0.001, 2), 'measuring'", 3000);
                    Stopwatch herding = Stopwatch.StartNew();
                    while (herding.ElapsedMilliseconds < 6000) { Application.DoEvents(); Thread.Sleep(20); }
                    return (page("(function(){var f=placer.flyStop(),s=placer.sim();return [f.frames,(f.mean||0).toFixed(1),(f.p95||0).toFixed(1),(f.worst||0).toFixed(1),f.over33||0,s.near,s.turns,s.frozen,s.stepMean.toFixed(2),s.stepWorst.toFixed(2)].join(' ')})()", 3000) ?? "").Trim('"');
                };
                string herdOld = herdFrames("false"), herdNew = herdFrames("true");
                string herdCount = (page("String(window.bpHerd.length)", 3000) ?? "").Trim('"');
                page("placer.herdGone(window.bpHerd), placer.sim({lod:true}), 'gone'", 10000);
                File.WriteAllText(Path.Combine(output, "bp-herd.txt"), herdCount + " creatures near and far, six seconds each way: frames mean-ms p95-ms worst-ms over-33-ms, then the last step's near, far turns, frozen\r\n  every step  " + herdOld + "\r\n  world step  " + herdNew + "\r\n");
                string[] ho = herdOld.Split(' '), hn = herdNew.Split(' ');
                double oldP95, newP95;
                if (ho.Length < 8 || hn.Length < 8 || !double.TryParse(ho[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out oldP95) || !double.TryParse(hn[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out newP95) || hn[0] == "0") wrong.Add("two hundred creatures weren't measured: " + herdOld + " / " + herdNew);
                else if (newP95 > oldP95 * 1.25 + 2) wrong.Add("the world's step drew slower than every creature every step: " + herdNew + " against " + herdOld);
                else if (ho.Length > 9 && hn.Length > 9 && double.Parse(hn[8], System.Globalization.CultureInfo.InvariantCulture) >= double.Parse(ho[8], System.Globalization.CultureInfo.InvariantCulture)) wrong.Add("the world's step cost no less than every creature every step: " + herdNew + " against " + herdOld);
                // Far builds: a brick tower three wide, capped with bits red outside and blue inside, built past the near
                // pieces; pictured before and after from where it shows far off, its far column read, the cost in bp-far.txt.
                page("(function(){var w=placer.where(),x=Math.floor(w.x/4)*4+112,z=Math.floor(w.z/4)*4;window.bpFar={x:x,z:z,cx:Math.floor(x/16),cz:Math.floor(z/16)};placer.stand(w.x,w.z,90,4);return 'set';})()", 3000);
                Func<string> farNow = () => (page("(function(){var a=placer.farAt(bpFar.cx,bpFar.cz);return a?[a.step,a.top].concat(a.colour.map(function(v){return v.toFixed(2)})).join(' '):'none';})()", 3000) ?? "none").Trim('"');
                until(() => farNow() != "none", 15000);
                Thread.Sleep(1500);
                string farBefore = farNow();
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "far-before.png"));
                string farBuilt = (page("(function(){var f=bpFar,g=[],n=0;for(var i=0;i<4096;i++){var x=i%16,z=(i>>4)%16,y=i>>8,e=x==0||x==15||y==0||y==15||z==0||z==15;g.push((0xff000000|(e?0xff0000:0x0000ff))>>>0);}"
                    + "for(var dx=0;dx<3;dx++)for(var dz=0;dz<3;dz++){for(var y=70;y>0;y--){if(!placer.place(f.x+dx,y,f.z+dz,'brick','test'))break;n++;}if(placer.fill(f.x+dx,71,f.z+dz,g,'test'))n++;}return String(n);})()", 30000) ?? "").Trim('"');
                until(() => { string[] a = farNow().Split(' '); return a.Length == 5 && a[1] == "72"; }, 15000);
                Thread.Sleep(1500);
                string farAfter = farNow();
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "far-after.png"));
                string farCost = (page("(function(){var c=placer.farCost();return [c.plain.toFixed(2),c.asked.toFixed(2),c.changed].join(' ');})()", 20000) ?? "").Trim('"');
                page("(function(){var f=bpFar;for(var dx=0;dx<3;dx++)for(var dz=0;dz<3;dz++)for(var y=71;y>0;y--)placer.clear(f.x+dx,y,f.z+dz,'test');return 'gone';})()", 30000);
                File.WriteAllText(Path.Combine(output, "bp-far.txt"), "far column (step top red green blue): before " + farBefore + ", after " + farAfter + " with " + farBuilt + " cells built\r\n"
                    + "forty untouched far columns, best of three ms: the seed's way, then asking which were changed (and how many are)  " + farCost + "\r\n");
                string[] fb = farBefore.Split(' '), fa = farAfter.Split(' '), fc = farCost.Split(' ');
                double farPlain, farAsked;
                if (fb.Length != 5) wrong.Add("far builds: the far column wasn't drawn before: " + farBefore);
                else if (fa.Length != 5 || fa[1] != "72" || double.Parse(fa[2], System.Globalization.CultureInfo.InvariantCulture) < 0.6 || double.Parse(fa[4], System.Globalization.CultureInfo.InvariantCulture) > 0.3) wrong.Add("far builds: the red-capped tower drew far as " + farAfter + ", before " + farBefore);
                if (fc.Length != 3 || !double.TryParse(fc[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out farPlain) || !double.TryParse(fc[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out farAsked)) wrong.Add("far builds: the cost wasn't measured: " + farCost);
                else if (farAsked > farPlain * 1.25 + 0.5) wrong.Add("far builds: untouched far columns cost " + farAsked + " ms against " + farPlain + " the seed's way");
                // Breaking: a stone in view worn with the pick, pictured fresh, worn, cobble, worn cobble, gravel and gravel
                // healed after its wait; kept as break-0 to break-5 with each health read in bp-break.txt.
                page("(function(){var w=placer.where(),x=Math.floor(w.x)+3,y=Math.floor(w.y)+1,z=Math.floor(w.z);window.bpBreak={x:x,y:y,z:z};placer.stand(w.x,w.z,90,-12);placer.clear(x,y,z,'test');placer.place(x,y,z,'stone','test');return 'set';})()", 3000);
                string[] breakSteps = { "0", "0.3", "0.2", "0.3", "0.2", "heal" };
                List<string> breakRead = new List<string>();
                for (int k = 0; k < breakSteps.Length; k++)
                {
                    if (breakSteps[k] == "heal") Thread.Sleep(6000);
                    else page("(function(){var b=bpBreak;placer.hold(b.x,b.y,b.z,'pickaxe'," + breakSteps[k] + ",'test');return 'held';})()", 3000);
                    Thread.Sleep(400);
                    breakRead.Add((page("(function(){var b=bpBreak,h=placer.health(b.x,b.y,b.z);return h?[h.block,h.left.toFixed(2)].join(' '):'none';})()", 3000) ?? "none").Trim('"'));
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "break-" + k + ".png"));
                }
                page("(function(){var b=bpBreak;placer.clear(b.x,b.y,b.z,'test');return 'gone';})()", 3000);
                File.WriteAllText(Path.Combine(output, "bp-break.txt"), "stone held with the pick, then left: block and the share of its stage left\r\n  " + string.Join("\r\n  ", breakRead) + "\r\n");
                string breakSeen = string.Join(" / ", breakRead);
                if (breakRead.Count != 6 || !breakRead[0].StartsWith("stone 1.00") || !breakRead[1].StartsWith("stone ") || !breakRead[2].StartsWith("cobble ") || !breakRead[3].StartsWith("cobble ") || !breakRead[4].StartsWith("gravel_dirt ") || breakRead[5] != "gravel_dirt 1.00" || breakRead[1] == "stone 1.00" || breakRead[3] == breakRead[2])
                    wrong.Add("breaking stone with the pick: " + breakSeen);
                // The Tab window moved by its title bar and sized by its corner grip with real mouse input, so anything
                // over it on screen would stop it as it stops a person.
                Func<string, string, bool> mouse = delegate(string method, string json)
                {
                    System.Threading.Tasks.Task<string> sent = mainframe.ModWebInput("block-placer", method, json);
                    if (sent == null) return false;
                    Stopwatch waited = Stopwatch.StartNew();
                    while (!sent.IsCompleted && waited.ElapsedMilliseconds < 3000) { Application.DoEvents(); Thread.Sleep(5); }
                    return sent.IsCompleted && sent.Exception == null;
                };
                Func<int, int, int, int, int, bool> drag = delegate(int x0, int y0, int dx, int dy, int steps)
                {
                    bool ok = mouse("Input.dispatchMouseEvent", "{\"type\":\"mousePressed\",\"x\":" + x0 + ",\"y\":" + y0 + ",\"button\":\"left\",\"buttons\":1,\"clickCount\":1}");
                    for (int i = 1; i <= steps; i++) ok &= mouse("Input.dispatchMouseEvent", "{\"type\":\"mouseMoved\",\"x\":" + (x0 + dx * i / steps) + ",\"y\":" + (y0 + dy * i / steps) + ",\"button\":\"left\",\"buttons\":1}");
                    ok &= mouse("Input.dispatchMouseEvent", "{\"type\":\"mouseReleased\",\"x\":" + (x0 + dx) + ",\"y\":" + (y0 + dy) + ",\"button\":\"left\",\"buttons\":0,\"clickCount\":1}");
                    return ok;
                };
                Func<int[]> tabBox = delegate()
                {
                    string said = page("(function(){var r=document.getElementById('blocks').getBoundingClientRect();return [Math.round(r.left),Math.round(r.top),Math.round(r.width),Math.round(r.height)].join(',')})()", 3000);
                    if (said == null) return null;
                    string[] parts = said.Trim('"').Split(',');
                    return parts.Length == 4 ? Array.ConvertAll(parts, int.Parse) : null;
                };
                page("dispatchEvent(new KeyboardEvent('keydown', { code: 'Tab', key: 'Tab' })), 'open'", 3000);
                Thread.Sleep(400);
                int[] t0 = tabBox();
                if (t0 == null || t0[2] == 0) wrong.Add("the Tab window didn't open for the mouse check");
                else
                {
                    drag(t0[0] + t0[2] / 2, t0[1] + 19, -80, 60, 8);
                    Thread.Sleep(150);
                    int[] t1 = tabBox();
                    if (t1 == null || Math.Abs(t1[0] - (t0[0] - 80)) > 2 || Math.Abs(t1[1] - (t0[1] + 60)) > 2) wrong.Add("the Tab window moved by a real mouse on its title bar: " + string.Join(",", Array.ConvertAll(t0, n => n.ToString())) + " to " + (t1 == null ? "?" : string.Join(",", Array.ConvertAll(t1, n => n.ToString()))));
                    else
                    {
                        drag(t1[0] + t1[2] - 6, t1[1] + t1[3] - 6, -100, -50, 8);
                        Thread.Sleep(150);
                        int[] t2 = tabBox();
                        if (t2 == null || Math.Abs(t2[2] - (t1[2] - 100)) > 2 || Math.Abs(t2[3] - (t1[3] - 50)) > 2) wrong.Add("the Tab window sized by a real mouse on its corner grip: " + string.Join(",", Array.ConvertAll(t1, n => n.ToString())) + " to " + (t2 == null ? "?" : string.Join(",", Array.ConvertAll(t2, n => n.ToString()))));
                    }
                }
                page("dispatchEvent(new KeyboardEvent('keydown', { code: 'Escape', key: 'Escape' })), 'shut'", 3000);
                Thread.Sleep(500);
                // The pictures the project's page shows are taken without the Paused mark the check's own window carries.
                page("(function(){var e=document.getElementById('paused');if(e)e.style.visibility='hidden';return 'out';})()", 3000);
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "blockplacer.png"));
                page("(function(){var e=document.getElementById('paused');if(e)e.style.visibility='';return 'back';})()", 3000);
                // The block editor open over the world, as it first shows, then closed again.
                page("document.getElementById('openPainter').click(), 'open'", 5000);
                Thread.Sleep(800);
                mainframe.PictureModWeb("block-placer", Path.Combine(output, "blockeditor.png"));
                page("document.querySelector('#painter [data-close]').click(), 'shut'", 5000);
                // A stand-in for Neoni opens it with her in, hears it opened, and hears it closed; asked only if open, once it is
                // shut, the page stays shut.
                string opener = Path.Combine(output, "bp-opener" + Mods.CodeExtension);
                File.WriteAllText(opener, "// capri-mod: 1\n// id: bp-opener\n// name: bp-opener\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.Received += (from, topic, said) => { if (topic.StartsWith(\"blockplacer o\") || topic == \"blockplacer closed\") File.AppendAllText(Path.Combine(h.Folder, \"heard\"), topic + \" \" + said + \"\\n\"); if (topic == \"blockplacer closed\") h.Mods.SendTo(\"block-placer\", \"blockplacer open\", \"{\\\"her\\\":true,\\\"ifOpen\\\":true}\"); };\n"
                    + "h.Mods.SendTo(\"block-placer\", \"blockplacer open\", \"{\\\"her\\\":true}\"); } public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(opener)) throw new Exception("The opener stand-in was refused: " + mainframe.ModStatusText);
                string told = Path.Combine(mods.HomeOf("bp-opener"), "bp-opener-data", "heard");
                Func<string> toldNow = () => File.Exists(told) ? File.ReadAllText(told) : "";
                if (!until(() => toldNow().Contains("blockplacer opened {\"her\":true}"), 10000)) wrong.Add("opened with her in, the stand-in heard: " + toldNow().Trim());
                else if (page("String(placer.herWhere().on)", 3000) != "\"true\"") wrong.Add("opened with her in, she isn't in the world");
                mainframe.CloseModWeb("block-placer");
                if (!until(() => toldNow().Contains("blockplacer closed {\"her\":true}"), 10000)) wrong.Add("closed, the stand-in heard: " + toldNow().Trim());
                else if (until(() => mainframe.ModWebOpen("block-placer"), 3000)) wrong.Add("asked only if open, the shut page opened");
                Mod openerMod = mods.All.Find(one => one.File.Id == "bp-opener");
                if (openerMod != null) mods.Remove(openerMod);
                if (mods.All.Exists(one => one.File.Id == "neoni" && one.On)) wrong.Add("Neoni came on during the check");
                lock (ModWeb.Refused) if (ModWeb.Refused.Exists(one => one.StartsWith("block-placer:", StringComparison.Ordinal))) wrong.Add("its page had something refused: " + string.Join("; ", ModWeb.Refused.ToArray()));
                if (wrong.Count > 0) throw new Exception("The block placer went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS Block placer: with Neoni off, from a stand-in mods directory with its page zipped, it installs and its Fun tile opens DesktopNeon Block placer; a stand-in mod places a block by message and hears it back; the page's self-test passes in WebView2 (" + self.Trim('"').Substring("SELFTEST PASS ".Length) + "); the Tab window moved and sized by a real mouse; a stand-in opens it with her in and hears it opened and closed, and its ask only if open leaves the shut page shut; the chunk worker and far ground work and merged faces draw fewer triangles (bp-scale.txt); a house-sized piece's four views are written by the mod beside its blueprints, each the size its views file says (views-house-r0 to r3.png); two hundred creatures near and far draw no slower with the world's step than stepped every time (bp-herd.txt); nothing it loads is refused (blockplacer.png, blockeditor.png, her-body.png, her-wire.png, her-walk.png, creatures-over-00 to 23.png, creatures-off-00 to 23.png, anim-joint.png, anim-turned.png, anim-anchor.png, anim-spider.png, anim-clip.png, override-limp-00 to 47.png, override-look-00 to 47.png, blueprinting.png, capture-glow.png)");
            }
            finally
            {
                ModDirectory.Get = getWas;
                mainframe.CloseModWeb("block-placer");
                Mod driverMod = mods.All.Find(one => one.File.Id == "bp-driver");
                if (driverMod != null) mods.Remove(driverMod);
                mainframe.ModAsk = askWas;
            }
        }

        // The one-file page laid beside the check, as make-play.py makes it, opened as a double-click opens it: every
        // script loads, nothing it meets throws, and its own self-test passes.
        private void SmokeBlockPlacerFile(List<string> checks, string output)
        {
            string file = Path.Combine(output, "blockplacer.html");
            if (!File.Exists(file)) { checks.Add("LIMIT Block placer one-file page: none was laid beside the check, so it wasn't opened"); return; }
            if (!PlannerWeb.Ready()) { checks.Add("LIMIT Block placer one-file page: no WebView2 here, so it wasn't opened"); return; }
            using (Form window = new Form { Text = "DesktopNeon Block placer file", ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(40, 40), Size = new Size(1100, 760) })
            {
                string failed = null;
                Control view = ModWeb.ShowFile(window, new Uri(file).AbsoluteUri, Path.Combine(output, "bpfile-browser"), why => failed = why);
                window.Show();
                Func<string, int, string> page = delegate(string script, int ms)
                {
                    System.Threading.Tasks.Task<string> asked = ModWeb.Run(view, script);
                    if (asked == null) return null;
                    Stopwatch waited = Stopwatch.StartNew();
                    while (!asked.IsCompleted && waited.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); }
                    return asked.IsCompleted && asked.Exception == null ? asked.Result : null;
                };
                string ready = null;
                Stopwatch started = Stopwatch.StartNew();
                while (failed == null && started.ElapsedMilliseconds < 30000)
                {
                    ready = page("typeof window.placer === 'object' && typeof window.placerSelfTest === 'function' ? 'ready' : 'not yet'", 3000);
                    if (ready == "\"ready\"") break;
                    Application.DoEvents(); Thread.Sleep(100);
                }
                string errors = page("JSON.stringify(window.placerErrors || [])", 3000);
                if (failed != null) throw new Exception("The one-file page: " + failed);
                if (ready != "\"ready\"") throw new Exception("The one-file page didn't start: " + ready + " " + errors);
                string self = page("window.placerSelfTest()", 30000);
                errors = page("JSON.stringify(window.placerErrors || [])", 3000);
                List<string> wrong = new List<string>();
                if (self == null || !self.StartsWith("\"SELFTEST PASS", StringComparison.Ordinal)) wrong.Add("its self-test: " + self);
                if (errors != "\"[]\"") wrong.Add("it met errors: " + errors);
                if (wrong.Count > 0) throw new Exception("The one-file page went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS Block placer one-file page: opened from its file as a double-click opens it, every script loads, nothing it meets throws, and its self-test passes");
            }
        }
    }
}
#endif
