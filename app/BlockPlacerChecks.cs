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
        // Which part of the check runs each step: "" the first, then "Play", then "Scenes".
        private static readonly Dictionary<string, string> PlacerParts = new Dictionary<string, string>
        {
            { "stand-in mods and her tint", "" }, { "her body", "" }, { "creatures walking", "" }, { "animation maker", "" },
            { "worn things", "" }, { "wearing", "" }, { "joint overrides", "" }, { "blueprinting", "" }, { "jointed pieces", "" },
            { "self-test", "Play" }, { "drawing at scale", "Play" }, { "views", "Play" }, { "ragdolls", "Play" }, { "beasts", "Play" },
            { "big beasts", "Play" }, { "named states", "Play" }, { "press zones", "Play" }, { "editor", "Play" },
            { "falling and flowing", "Scenes" }, { "hits and locks", "Scenes" }, { "herd", "Scenes" }, { "far builds", "Scenes" },
            { "breaking", "Scenes" }, { "climbing", "Scenes" }, { "felling", "Scenes" }, { "part items", "Scenes" }, { "tab window", "Scenes" },
            { "pictures and editors", "Scenes" }, { "placed block comparison", "Scenes" }, { "open and close by a mod", "Scenes" }
        };

        // The block placer from a stand-in mods directory with its web.zip, Neoni off: installed, its Fun tile opens its page,
        // then one of its three parts (the steps before the self-test, the self-test to the Editor, the scenes after). Or
        // the eyes pass.
        private void SmokeBlockPlacer(List<string> checks, string output, bool eyes = false, bool labels = false, string slice = "")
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
            // Where the Mods page puts a download: beside her data, not the temp folder.
            string under = ModDirectory.DownloadsFolder;
            // Each step's time from the check's start, kept in bp-times.txt, to see where a long run goes.
            Stopwatch clock = Stopwatch.StartNew();
            List<string> times = new List<string>();
            Action<string> mark = delegate(string step) { times.Add(clock.ElapsedMilliseconds + "\t" + step); File.WriteAllLines(Path.Combine(output, "bp-times" + (slice.Length > 0 ? "-" + slice.ToLowerInvariant() : "") + ".txt"), times.ToArray()); };
            // Split in three so each runs well inside its limit: the install and what comes before the self-test, then the
            // self-test and what follows it to the Editor, then the scenes after; each installs and opens the page itself.
            Func<string, bool> on = delegate(string step) { return PlacerParts[step] == slice; };
            string self = null;
            try
            {
                byte[] code = carried("block-placer.neon-code"), zip = carried("block-placer-web.zip");
                if (code == null || zip == null) { checks.Add("LIMIT Block placer: this build doesn't carry it and its page zipped, so it wasn't checked"); return; }
                List<string> wrong = new List<string>();
                mark("start");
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
                if (got != "installed" || !ModWeb.Has(Path.Combine(data, "web"), "index.html") || !ModWeb.Has(Path.Combine(data, "web"), "js/shared/three.module.min.js") || !until(() => mainframe.AddsTiles("block-placer"), 10000))
                    throw new Exception("The block placer from the directory: " + got + ", its page at " + data + ", tile " + mainframe.AddsTiles("block-placer"));
                // Its own tile in Fun, never the generic mod tile beside it (that one opens only its cog).
                Mainframe.Tool generic = mainframe.Tools().Find(one => one.Id == "mod:block-placer");
                if (generic != null && generic.On != null && generic.On()) wrong.Add("Fun shows the generic mod tile beside its own");
                lock (ModWeb.Refused) ModWeb.Refused.Clear();
                if (!PlannerWeb.Ready())
                {
                    if (wrong.Count > 0) throw new Exception("The block placer went wrong: " + string.Join("; ", wrong.ToArray()));
                    checks.Add("LIMIT Block placer's page: no WebView2 here, so only its install from the directory was checked");
                    return;
                }
                mark("install");
                if (!mainframe.OpenModTile("block-placer") || !until(() => mainframe.ModWebShown("block-placer"), 20000)) { checks.Add("LIMIT Block placer's page: WebView2 didn't show it in 20 s"); return; }
                if (mainframe.ModWebTitle("block-placer") != "DesktopNeon Block placer") wrong.Add("its window is titled " + mainframe.ModWebTitle("block-placer"));
                string ready = null;
                until(() => { ready = page("typeof window.placer === 'object' && typeof window.placerSelfTest === 'function' ? 'ready' : 'not yet'", 3000); return ready == "\"ready\""; }, 20000);
                if (ready != "\"ready\"") throw new Exception("The block placer's page didn't start: " + ready + " " + page("JSON.stringify(window.placerErrors || [])", 3000));
                if (eyes) { PlacerEyes(checks, output, page, until); return; }
                if (labels) { PlacerLabels(checks, output, page, until); return; }
                mark("page ready");
                // A stand-in for Neoni places a block by message and hears what the page did.
                if (on("stand-in mods and her tint"))
                {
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
                    mark("stand-in mods and her tint");
                }
                // Her body a few blocks ahead in the world as it opens, before the self-test moves the player: standing, with its skeleton, then mid-stride.
                // Her on dry ground ahead, turned three quarters on, with the bars and map hidden so all of her shows.
                if (on("her body"))
                {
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
                    mark("her body");
                }
                // The creatures in a row ahead walking across the view, held and stepped a twelfth of a second a picture: with
                // their wire over the blocks, then blocks only. The frames make the moving pictures.
                if (on("creatures walking"))
                {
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
                    mark("creatures walking");
                }
                // The animation maker in the blueprint world: her shoulder picked and turned on two axes, her anchor, a
                // spider's hip, the aim clip at its end, walk on 0 with aim on 1 together, walk's keys with a held span, an
                // eased key's options and curve, onion skin on.
                if (on("animation maker"))
                {
                    string[][] shots = {
                        new[] { "placer.animate(true,'body'), 'open'", "" },
                        new[] { "placerMaker.play(false), placerMaker.clip('walk'), placerMaker.frameAt(3), placerMaker.pickJoint('leftShoulder'), 'pick'", "anim-joint.png" },
                        new[] { "placerMaker.turnRing(0,-40), placerMaker.turnRing(2,60), 'turn'", "anim-turned.png" },
                        new[] { "placerMaker.pickJoint('anchor'), 'anchor'", "anim-anchor.png" },
                        new[] { "placer.animate(true,'spider'), 'spider'", "" },
                        new[] { "placerMaker.pickJoint('leg2Hip'), 'hip'", "anim-spider.png" },
                        new[] { "placer.animate(true,'body'), 'body'", "" },
                        new[] { "placerMaker.clip('aim'), placerMaker.play(false), placerMaker.frameAt(6), 'clip'", "anim-clip.png" },
                        new[] { "placerMaker.layer('walk',0), placerMaker.layer('aim',1), placerMaker.clip('aim'), placerMaker.tab('layers'), placerMaker.play(false), placerMaker.clockAt(0.6), 'layers'", "anim-layers.png" },
                        new[] { "placerMaker.tab('clips'), placerMaker.clip('walk'), placerMaker.play(false), placerMaker.frameAt(4), placerMaker.pickKey('leftHip',3), placerMaker.keyOptions({tween:false}), placerMaker.pickKey('rightHip',6), placerMaker.keyOptions({ease:60}), placerMaker.onion(true,2,2), placerMaker.marks([{f:3,name:'step'},{f:9,name:'step'}]), placerMaker.easeCurve(true), 'tweens'", "anim-tweens.png" },
                        new[] { "placerMaker.easeCurve(false), placerMaker.marks([]), placerMaker.onion(false), placerMaker.keyOptions({ease:'ease in-out'}), placerMaker.pickKey('leftHip',3), placerMaker.keyOptions({tween:true}), 'tidied'", "" },
                        new[] { "placerMaker.layer('walk',null), placerMaker.layer('aim',null), 'unticked'", "" },
                        new[] { "placerMaker.tab('points'), placerMaker.clip('aim'), placerMaker.play(false), placerMaker.frameAt(6), placerMaker.pickPoint('back_'), 'points'", "anim-points.png" },
                        new[] { "placerMaker.pickPoint(null), placerMaker.tab('clips'), 'clips'", "" },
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
                    mark("animation maker");
                }
                // Worn things: her figure set down ahead in a backpack, a hat and boots, a fox beside her in its pack and a ribbon.
                if (on("worn things"))
                {
                    string wornIds = page("(function(){var w=placer.where(),yaw=-w.turn*Math.PI/180;['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'});"
                        + "var at=function(d,a){return [w.x-Math.sin(yaw)*d+Math.cos(yaw)*a,w.z-Math.cos(yaw)*d-Math.sin(yaw)*a]};var b=null,f=null;"
                        + "for(var d=2;d<=8&&f==null;d+=0.5){if(b!=null)placer.creatureGone(b);var p=at(d,-0.4);b=placer.creature('body',p[0],p[1],-w.turn+150,true);if(b!=null){var q=at(d,0.7);f=placer.creature('fox',q[0],q[1],-w.turn+120,true)}}"
                        + "if(b==null||f==null)return 'null';['backpack','hat','boots'].forEach(function(k){placer.wear(b,k)});placer.wear(f,'foxpack');placer.wear(f,'ribbon');return [b,f].join(',')})()", 3000);
                    if (wornIds == null || wornIds.Contains("null")) wrong.Add("her figure and a fox not set down for the worn picture: " + wornIds);
                    else { Thread.Sleep(600); mainframe.PictureModWeb("block-placer", Path.Combine(output, "worn-things.png")); }
                    page("(function(){[" + (wornIds == null || wornIds.Contains("null") ? "" : wornIds.Trim('"')) + "].forEach(function(id){placer.creatureGone(id)});['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility=''});return 'gone'})()", 3000);
                    mark("worn things");
                }
                // WEARING on the player: a backpack, a hat and boots put on from the bag, Edit with the pack picked; then the one
                // row menu and BODY AND CLOTHING on her.
                if (on("wearing"))
                {
                    string wearSaid = page("(function(){var W=window.placerWearing;['backpack','hat','boots','stone'].forEach(function(k){placer.give(k)});placer.wearing('you');"
                        + "var ok=W.put('right:Back:0','backpack')&&W.put('left:Head:0','hat')&&W.put('left:Feet:0','boots');W.showTab('equipment');"
                        + "var r=document.getElementById('wearw');r.style.cssText='';delete r.dataset.pinned;return ok?'worn':'not worn'})()", 3000);
                    if (wearSaid == null || !wearSaid.Contains("worn") || wearSaid.Contains("not")) wrong.Add("the WEARING picture not set up: " + wearSaid);
                    else
                    {
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wearing.png"));
                        // Each worn icon fills its slot inside an inset of about 4 px, keeping its shape.
                        string icons = page("(function(){var b=window.placerWearing.iconBoxes(),bad=b.filter(function(x){var aw=x.w-2*x.inset,ah=x.h-2*x.inset;"
                            + "return !(x.inset>=3&&x.inset<=5&&x.dw>0&&x.dw<=aw+0.5&&x.dh<=ah+0.5&&Math.max(x.dw-aw,x.dh-ah)>-1)});return b.length>=3&&!bad.length?'icons ok':JSON.stringify(bad.length?bad:b)})()", 3000);
                        if (icons == null || !icons.Contains("icons ok")) wrong.Add("worn icons not filling their WEARING slots: " + icons);
                        page("(function(){var W=window.placerWearing;W.select('right:Back:0');W.edit();return W.ed.side('back')})()", 3000);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-editor.png"));
                        page("(function(){var W=window.placerWearing;W.ed.cancel();W.model();return W.ed.pickPart('rightUpperArm')})()", 3000);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-model.png"));
                        page("(function(){var E=window.placerWearing.ed,was=E.gimbal();E.gimbal(false);window.gimbalWas=was;return 'hidden'})()", 3000);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-model-nogimbal.png"));
                        // The head grown in bits: two horns up from it and a layer apart above, then Trim taking the layer.
                        string grew = page("(function(){var E=window.placerWearing.ed;E.pickPart('head');var P=E.painter();E.tool('edit');P.setColour(0xe5a93a,true);P.zoomBy(3);"
                            + "for(var i=0;i<5;i++){P.keep();P.use({bit:[-3,5+i,0],out:[0,1,0]},true);P.keep();P.use({bit:[2,5+i,0],out:[0,1,0]},true);}"
                            + "P.keep();P.lay({start:[-5,13,-2],end:[4,13,2],out:[0,1,0],more:true});return E.grown()?['grown',E.grown().total()].join(' '):'not grown'})()", 3000);
                        if (grew == null || !grew.Contains("grown") || grew.Contains("not")) wrong.Add("the head not grown for its picture: " + grew);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-grow.png"));
                        page("(function(){return ['trimmed',window.placerWearing.ed.trim()].join(' ')})()", 3000);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-trim.png"));
                        page("(function(){var E=window.placerWearing.ed;E.home();E.tool('paint');return E.pickPart('rightUpperArm')})()", 3000);
                        page("(function(){window.placerWearing.ed.gimbal(window.gimbalWas);return 'shown'})()", 3000);
                        page("(function(){return window.placerWearing.ed.hide(true)?'hidden':'not hidden'})()", 3000);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-hide.png"));
                        // Bits added on the worn hat, the figure sitting and its head turned: the bits stay on the hat.
                        string plume = page("(function(){var E=window.placerWearing.ed;E.hide(false);E.gimbal(false);E.pose('sit');E.pickPart('head');E.reset();E.turnPart(2,25);E.pick('hat');"
                            + "var P=E.painter(),N=16,top=-1,cx=0,cz=0;E.tool('edit');P.setColour(0xe5a93a,true);"
                            + "for(var y=0;y<N;y++)for(var z=0;z<N;z++)for(var x=0;x<N;x++)if(P.bits[(y*N+z)*N+x]&&y>=top&&Math.abs(x-8)+Math.abs(z-8)<4){top=y;cx=x;cz=z;}"
                            + "var n=0;for(var k=top;k>=0&&k<N-1;k++){P.keep();P.use({bit:[cx,k,cz],out:[0,1,0]},true);n++;}E.pick(null);E.pick('hat');P.zoomBy(2);return ['plume',n].join(' ')})()", 3000);
                        if (plume == null || !plume.Contains("plume") || plume.Contains("plume 0")) wrong.Add("no bits added on the hat for its picture: " + plume);
                        Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "wear-worn-grow.png"));
                    }
                    string herSaid = page("(function(){var W=window.placerWearing;if(W.ed.shown())W.ed.cancel();['right:Back:0','left:Head:0','left:Feet:0'].forEach(function(k){W.takeOff(k)});placer.wearing(null);placer.herEnter();placer.wear('her','backpack');return 'her'})()", 3000);
                    if (herSaid == null || !herSaid.Contains("her")) wrong.Add("her not set down for the BODY AND CLOTHING picture: " + herSaid);
                    Thread.Sleep(400);
                    page("(function(){var W=window.placerWearing;placer.wearing('her');W.put('left:Head:0','hat');return 'open'})()", 3000);
                    Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "body-and-clothing.png"));
                    page("(function(){var W=window.placerWearing;W.takeOff('left:Head:0');placer.wearing(null);placer.unwear('her','backpack');placer.herLeave();return 'gone'})()", 3000);
                    string tameSaid = page("String(placer.tameScene('many'))", 3000);
                    if (tameSaid == null || tameSaid.Trim('"') == "0") wrong.Add("the Tames picture not set up: " + tameSaid);
                    else { Thread.Sleep(800); mainframe.PictureModWeb("block-placer", Path.Combine(output, "tames.png")); }
                    page("placer.tameScene('clear'), 'gone'", 3000);
                    mark("wearing");
                }
                // Joint overrides, a picture a twelfth of a second: her walking in place with her left arm limp, then stopping;
                // and walking with aim, her head turned to the player on a level above it and let go again.
                if (on("joint overrides"))
                {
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
                    mark("joint overrides");
                }
                string hud = "['bars','map','her','cross','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'})";
                // Blueprinting: four foxes on the guard graph, two picked for capture, a noise ahead; the window on the first
                // as it walks to the spot, then the two picked glowing.
                if (on("blueprinting"))
                {
                    string foxes = page("(function(){var w=placer.where(),yaw=-w.turn*Math.PI/180;" + hud + ";var ids=[];"
                        + "for(var d=5;d<=10&&ids.length<4;d+=0.5)for(var s=-1.8;s<=1.8&&ids.length<4;s+=1.2){var id=placer.creature('fox',w.x-Math.sin(yaw)*d+Math.cos(yaw)*s,w.z-Math.cos(yaw)*d-Math.sin(yaw)*s,-w.turn+180,false);if(id!=null)ids.push(id)}"
                        + "if(ids.length<4){ids.forEach(function(id){placer.creatureGone(id)});return 'null'}"
                        + "var g=placerGraphs.sample('Guard','');g.pages[0].nodes[2].capture=true;g.pages[0].nodes[3].capture=true;g.pages[0].nodes[3].logFolded=true;g.pages[1].nodes[3].capture=true;placerGraphs.use(g);"
                        + "ids.forEach(function(id){placer.creatureGraph(id,'Guard')});placer.capturePick(ids[0]);placer.capturePick(ids[1]);"
                        + "placer.noise(w.x-Math.sin(yaw)*3,w.y,w.z-Math.cos(yaw)*3,1);window.bpShotIds=ids;return ids.join(',')})()", 3000);
                    if (foxes == null || foxes.Trim('"') == "null") wrong.Add("the foxes not set down for the Blueprinting pictures: " + foxes);
                    else
                    {
                        Thread.Sleep(1200);
                        string said = page("placer.blueprinting(true,'Guard'), placerGraphs.watch(bpShotIds[0]), placerGraphs.page('Investigate'), placerGraphs.st.view={x:0,y:0,z:0.9}, placerGraphs.st.open.add('Actions'), placerGraphs.tab('nodes'), placerGraphs.draw(), 'open'", 3000);
                        if (said == null || said.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the Blueprinting window: " + said);
                        Thread.Sleep(600);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "blueprinting.png"));
                        // The Nodes tab as 1894 drew it: a node's tip with its pins, a search, the right-click menu folding by group.
                        string[][] treeSteps =
                        {
                            new[] { "(r=>{const b=r.getBoundingClientRect();r.dispatchEvent(new MouseEvent('mouseover',{bubbles:true,clientX:b.left+5,clientY:b.top+5}))})(document.querySelector('#bpw .ni[data-type]')), 'tip'", "bp-nodes-tip.png" },
                            new[] { "document.querySelector('#bpw [data-a=ntip]').hidden=true, (f=>{f.value='wa';f.dispatchEvent(new Event('input',{bubbles:true}))})(document.querySelector('#bpw [data-a=nfind]')), 'search'", "bp-nodes-search.png" },
                            new[] { "(c=>{const v=c.getBoundingClientRect();c.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:v.left+120,clientY:v.top+90}))})(document.querySelector('#bpw [data-a=cv]')), document.querySelector('#bpw .menu .mg[data-mg=Values] span').click(), 'menu'", "bp-nodes-menu.png" },
                        };
                        foreach (string[] ts in treeSteps)
                        {
                            string treeSaid = page(ts[0], 3000);
                            if (treeSaid == null || treeSaid.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the Nodes tab step " + ts[1] + ": " + treeSaid);
                            Thread.Sleep(500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, ts[1]));
                        }
                        page("document.querySelector('#bpw [data-a=menu]').hidden=true, placerGraphs.st.mopen.clear(), (f=>{f.value='';f.dispatchEvent(new Event('input',{bubbles:true}))})(document.querySelector('#bpw [data-a=nfind]')), 'tidy'", 3000);
                        page("placer.blueprinting(false), " + hud + ", 'closed'", 3000);
                        Thread.Sleep(500);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "capture-glow.png"));
                        page("placer.captureDropAll(), bpShotIds.forEach(function(id){placer.creatureGone(id)}), " + hud.Replace("'hidden'", "''") + ", 'gone'", 3000);
                    }
                    mark("blueprinting");
                }
                // The Blueprinting style on every window (777, _Check/1895): its rules, the last of the page's sheet from the
                // fields rule on, taken out for a before picture and put back for an after one.
                page("(window.oldLook=function(off){var first=function(r){return r.selectorText&&r.selectorText.indexOf('.win input:not(')===0};"
                    + "var sh=window.lookSheet||[].slice.call(document.styleSheets).find(function(x){try{return [].slice.call(x.cssRules).some(first)}catch(e){return false}});if(!sh)return 'none';window.lookSheet=sh;"
                    + "if(off){var i=[].slice.call(sh.cssRules).findIndex(first);if(i<0)return 'gone';window.keptLook=[];while(sh.cssRules.length>i){window.keptLook.unshift(sh.cssRules[sh.cssRules.length-1].cssText);sh.deleteRule(sh.cssRules.length-1)}}"
                    + "else{var n=0;(window.keptLook||[]).forEach(function(t){try{sh.insertRule(t,sh.cssRules.length);n++}catch(e){window.lookErr=String(e)}});window.keptLook=[];return ['back',n].join(' ')}return ['off',window.keptLook.length].join(' ')}), 'ready'", 3000);
                var lookLog = new System.Text.StringBuilder();
                mark("blueprinting style");
                // Jointed pieces, on dry level ground, nothing dug: the sample oven set down facing the player; the door closed,
                // swinging and open with the ground whole; a pot in hand, then set on the stove top by its right click.
                if (on("jointed pieces"))
                {
                    string ovenId = page("(function(){var was=placer.where();if(!placer.standDry())return 'null';var w=placer.where(),yaw=-w.turn*Math.PI/180;" + hud + ";var bp=placer.pieceSample('Oven',true),fx=Math.sin(yaw),fz=Math.cos(yaw);"
                        + "var q=[[0,1],[1,0],[0,-1],[-1,0]].map(function(v,i){return [v[0]*fx+v[1]*fz,i]}).sort(function(a,b){return b[0]-a[0]})[0][1];"
                        + "var x=Math.floor(w.x-fx*4),z=Math.floor(w.z-fz*4),y=Math.floor(w.y),id=placer.piece(bp,x,y,z,q);if(id==null)return 'null';"
                        + "var c=placer.pieces().find(function(p){return p.id===id}).cells.map(function(k){return k.split(',').map(Number)});placer.clear(c[1][0],c[1][1]+1,c[1][2]);"
                        + "window.ovenShot={id:id,oven:c[1],was:was};placer.view(w.turn,-6);return String(id)})()", 3000);
                    if (ovenId == null || ovenId.Trim('"') == "null") wrong.Add("the oven not set down for the piece pictures: " + ovenId);
                    else
                    {
                        string[][] pieceSteps = {
                            new[] { "'closed'", "piece-closed.png", "700" },
                            new[] { "placer.interact(ovenShot.oven[0],ovenShot.oven[1],ovenShot.oven[2],'player'), 'used'", "piece-opening.png", "110" },
                            new[] { "'open'", "piece-open.png", "900" },
                            new[] { "placer.inHand('pot'), document.getElementById('bars').style.visibility='', 'held'", "piece-hold.png", "500" },
                            new[] { "placer.use(ovenShot.oven[0],ovenShot.oven[1],ovenShot.oven[2],[0,1,0]), 'pot'", "piece-pot.png", "600" },
                            new[] { "placer.itemMenu(ovenShot.oven[0],ovenShot.oven[1],ovenShot.oven[2]), placer.give('fish'), placer.itemMenuPut(2,'fish','bag'), 'menu'", "piece-menu.png", "600" },
                            new[] { "placer.creative('on',true), placer.itemMenuTab('all'), 'all'", "piece-menu-all.png", "400" },
                            new[] { "placer.creative('on',false), placer.itemMenu(null), placer.pick(0,8), placer.itemMenu(ovenShot.oven[0],ovenShot.oven[1],ovenShot.oven[2]), placer.itemMenuTab('bag'), 'editor'", "piece-menu-editor.png", "600" },
                            new[] { "placer.pick(0,0), placer.itemMenu(ovenShot.oven[0],ovenShot.oven[1],ovenShot.oven[2]), placer.give('stone',64), placer.give('stone',6), placer.give('pot',16), placer.give('pot',4), placer.itemMenuTab('bag'), 'stacks'", "piece-menu-stacks.png", "500" },
                            new[] { "placer.backpack(18), placer.clothing('Jacket',4), placer.carrying('Potion bag',4,'Potions'), (function(){var s=document.querySelector('#imenu .sl');if(s)s.scrollTop=s.scrollHeight;return 1})(), 'storage'", "piece-menu-storage.png", "500" },
                        };
                        foreach (string[] ps in pieceSteps)
                        {
                            string pieceSaid = page(ps[0], 3000);
                            if (pieceSaid == null || pieceSaid.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the piece step " + ps[0] + ": " + pieceSaid);
                            Thread.Sleep(int.Parse(ps[2]));
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, ps[1]));
                        }
                        page("placer.itemMenu(null), placer.backpack(0), placer.clothing('Jacket',0), placer.carrying('Potion bag',0), placer.pick(0,0), placer.inHand(null), placer.clear(ovenShot.oven[0],ovenShot.oven[1]+1,ovenShot.oven[2]), placer.clear(ovenShot.oven[0],ovenShot.oven[1],ovenShot.oven[2]), placer.stand(ovenShot.was.x,ovenShot.was.z), placer.view(ovenShot.was.turn,ovenShot.was.look), " + hud.Replace("'hidden'", "''") + ", 'gone'", 3000);
                        // The piece tools in its blueprint world: the door's O * as a figure's, its cells outlined, the zones painted.
                        page("(b => (b.zones[1].plays = 'open', b.zones[1].then = 'close', placer.pieceEditor(b)))(placer.pieceSample('Oven tools', true)), 'tools'", 3000);
                        until(() => page("document.getElementById('anim').hidden ? 'not yet' : 'ready'", 3000) == "\"ready\"", 10000);
                        page("placer.pieceTools(true,'Use'), 'use'", 3000);
                        Thread.Sleep(700);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "piece-tools.png"));
                        lookLog.AppendLine(page("oldLook(true)", 3000)); Thread.Sleep(400);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "look-bars-before.png"));
                        lookLog.AppendLine(page("oldLook(false)", 3000)); Thread.Sleep(400);
                        // Both kinds of item spot: a painted Place zone (no Shown or Hidden), then a hidden slot made in the Slots tab.
                        page("placer.pieceTools(true,'Place'), placerMaker.tab('zones'), 'place'", 3000);
                        Thread.Sleep(500);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "piece-place.png"));
                        string slotSaid = page("(function(){placerMaker.tab('slots');var d=placerMaker.dock,q=function(a){return d.querySelector('[data-a=\"'.concat(a,'\"]'))},s=function(a,v){var x=q(a);x.value=v;x.dispatchEvent(new Event('change',{bubbles:true}))};q('add').click();s('sname','Pocket');s('ssize','2');s('skind','Food');d.querySelector('[data-a=\"sslot\"][data-v=\"cook\"]').click();return q('slotPanel').hidden?'no panel':'slots';})()", 3000);
                        if (slotSaid != "\"slots\"") wrong.Add("the Slots tab picture step: " + slotSaid);
                        Thread.Sleep(500);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "piece-slots.png"));
                        page("placer.pieceTools(false), document.getElementById('bpLeave').click(), 'left'", 3000);
                        Thread.Sleep(500);
                    }
                    mark("jointed pieces");
                }
                // The page's own self-test: placing, 1/16 cutting and building, copying, turning, swimming, fishing, saving.
                if (on("self-test"))
                {
                    self = page("window.placerSelfTest()", 60000);
                    if (self == null || !self.StartsWith("\"SELFTEST PASS", StringComparison.Ordinal)) wrong.Add("its self-test: " + self);
                    mark("self-test");
                }
                // Drawing at scale, the old way against the new (merged faces, the worker, far ground): triangles at one view and
                // a fast flight's frame times each way, kept in bp-scale.txt; the new way must draw fewer and have both working.
                if (on("drawing at scale"))
                {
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
                    // The page opened just before, in its own part: one pass first so every piece in view is made before counting.
                    ways(oldWay);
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
                    mark("drawing at scale");
                }
                // Views: a house-sized piece given whole, drawn four ways and written beside the blueprints by the mod, each picture
                // the size its views file says; copied out as views-house for a look.
                if (on("views"))
                {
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
                    mark("views");
                }
                // Ragdolls: a spider and a fox killed on a deck, falling off it and lying; a fox knocked into a wall, lying, getting
                // up and walking on; pictured close and side on (rag-0 to rag-7), each moment's read kept in bp-ragdoll.txt.
                if (on("ragdolls"))
                {
                    List<string> ragRead = new List<string>();
                    ragRead.Add((page("(function(){var s=placer.ragScene('build');return s?[s.spider,s.fox,s.knocked].join(' '):'none';})()", 3000) ?? "none").Trim('"'));
                    Thread.Sleep(600);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "rag-0.png"));
                    string[] ragAt = { "hit", "tumbling", "lying", "knocked", "wall", "rising", "up" };
                    for (int k = 0; k < ragAt.Length; k++)
                    {
                        ragRead.Add((page("(function(){return JSON.stringify(placer.ragScene('run','" + ragAt[k] + "'));})()", 20000) ?? "null").Trim('"').Replace("\\\"", "\""));
                        Thread.Sleep(400);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "rag-" + (k + 1) + ".png"));
                    }
                    page("(function(){placer.ragScene('clear');return 'gone';})()", 3000);
                    File.WriteAllText(Path.Combine(output, "bp-ragdoll.txt"), "spider fox knocked; then hit, tumbling, lying, knocked, wall, rising, up (deep = points deep in a block)\r\n  " + string.Join("\r\n  ", ragRead) + "\r\n");
                    if (ragRead.Count != 8 || ragRead[0] == "none" || ragRead.FindIndex(1, r => !r.Contains("\"ok\":true") || !r.Contains("\"deep\":0")) >= 0)
                        wrong.Add("ragdolls: " + string.Join(" / ", ragRead));
                    mark("ragdolls");
                }
                // The crab and the cerbear (Medium 21) beside her figure and a fox for size, facing, side on and from behind
                // (beast-row-0 to 2, their sizes in bp-beasts.txt); each walking and playing its attack clips (beast-crab-0
                // to 7, beast-cerbear-0 to 7).
                if (on("beasts"))
                {
                    var beastRead = new List<string> { (page("(function(){return JSON.stringify(placer.beastScene('build'));})()", 5000) ?? "null").Trim('"').Replace("\\\"", "\"") };
                    string[] rowViews = { "front", "side", "back" };
                    for (int k = 0; k < rowViews.Length; k++)
                    {
                        page("placer.beastScene('" + rowViews[k] + "'), 'view'", 3000);
                        Thread.Sleep(400);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "beast-row-" + k + ".png"));
                    }
                    var beastSteps = new Dictionary<string, string[]>
                    {
                        { "crab", new[] { "lowcam|0", "walk|0.3", "walk|0.3", "walk|0.3", "walk|0.3", "play|snap", "step|0.25", "step|0.2", "play|lunge", "step|0.35", "step|0.25" } },
                        { "cerbear", new[] { "lowcam|0", "walk|0.3", "walk|0.3", "walk|0.3", "walk|0.3", "play|rear", "step|0.75", "play|swipe", "step|0.33", "step|0.17", "play|roar", "step|0.55" } },
                    };
                    foreach (var kv in beastSteps)
                    {
                        beastRead.Add(kv.Key + " " + (page("(function(){return JSON.stringify(placer.beastScene('stage','" + kv.Key + "'));})()", 3000) ?? "null"));
                        int shot = 0;
                        foreach (string st in kv.Value)
                        {
                            string[] p = st.Split('|');
                            string said = page("(function(){return JSON.stringify(placer.beastScene('" + p[0] + "','" + p[1] + "'));})()", 3000) ?? "null";
                            beastRead.Add(kv.Key + " " + st + " " + said);
                            if (p[0] == "play" || p[0] == "lowcam") continue;
                            Thread.Sleep(250);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "beast-" + kv.Key + "-" + shot++ + ".png"));
                        }
                    }
                    beastRead.Add((page("(function(){return placer.groundReport().join(' | ');})()", 8000) ?? "null").Trim('"'));
                    // The crab dancing with a thrown fish held past its claw (crab-rave-0, 1).
                    string danced = (page("(function(){return JSON.stringify([placer.throwScene('crab'), placer.throwScene('dance', 0.5)]);})()", 3000) ?? "null").Replace("\\\"", "\"");
                    beastRead.Add("crab rave " + danced);
                    if (!danced.Contains("rave") || !danced.Contains("\"held\":true")) wrong.Add("the crab dance picture: " + danced);
                    else for (int f = 0; f < 2; f++)
                    {
                        if (f > 0) page("placer.throwScene('dance', 0.6), 'step'", 3000);
                        Thread.Sleep(250); mainframe.PictureModWeb("block-placer", Path.Combine(output, "crab-rave-" + f + ".png"));
                    }
                    page("placer.throwScene('clear'), 'gone'", 3000);
                    File.WriteAllText(Path.Combine(output, "bp-beasts.txt"), string.Join("\n", beastRead) + "\n");
                    if (beastRead.Exists(r => r.EndsWith("null", StringComparison.Ordinal))) wrong.Add("a creature picture step: " + string.Join(" | ", beastRead));
                    page("(function(){placer.beastScene('clear');return 'gone';})()", 3000);
                    mark("beasts");
                }
                // Big beasts beside her, a fox and the cerbear, side on and three-quarters (big-<kind>-0, 1); then alone running,
                // biting, tail sweep from above and roaring (2 to 14), read into bp-big.txt; a step ending |- takes no picture.
                if (on("big beasts"))
                {
                    var bigRead = new List<string>();
                    var bigSteps = new Dictionary<string, string[]>
                    {
                        { "crystalRex", new[] { "build|crystalRex", "three|0", "stage|crystalRex|-", "walk|1.0|-", "walk|0.25", "walk|0.25", "walk|0.25", "walk|0.25",
                            "play|bite|-", "step|0.417", "step|0.333", "step|0.1", "step|0.8|-", "play|sweep|-", "cam|high|-", "step|0.5", "step|0.417", "step|0.25", "step|0.8|-",
                            "cam|0|-", "play|roar|-", "step|0.5", "step|0.5", "step|0.333", "clear|0|-" } },
                        { "trex", new[] { "build|trex", "three|0", "stage|trex|-", "walk|1.0|-", "walk|0.25", "walk|0.25", "walk|0.25", "walk|0.25",
                            "play|bite|-", "step|0.417", "step|0.333", "step|0.1", "step|0.8|-", "play|sweep|-", "cam|high|-", "step|0.5", "step|0.417", "step|0.25", "step|0.8|-",
                            "cam|0|-", "play|roar|-", "step|0.5", "step|0.5", "step|0.333", "clear|0|-" } },
                    };
                    foreach (var kv in bigSteps)
                    {
                        int shot = 0;
                        foreach (string st in kv.Value)
                        {
                            string[] p = st.Split('|');
                            string said = page("(function(){return JSON.stringify(placer.bigScene('" + p[0] + "','" + p[1] + "'));})()", 5000) ?? "null";
                            bigRead.Add(kv.Key + " " + st + " " + said);
                            if (p.Length > 2) continue;
                            Thread.Sleep(300);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "big-" + kv.Key + "-" + shot++ + ".png"));
                        }
                    }
                    File.WriteAllText(Path.Combine(output, "bp-big.txt"), string.Join("\n", bigRead) + "\n");
                    if (bigRead.Exists(r => r.EndsWith("null", StringComparison.Ordinal))) wrong.Add("a big creature picture step: " + string.Join(" | ", bigRead));

                    mark("big beasts");
                }
                // Named states (Medium 20): curtains Closed, Half and Open (state-0 to 2); a door pressed to 40 percent by its
                // panel (state-3, 4, state-graph); a gate's small door opened alone, the leaf opening with it riding, the Use
                // card on its post (state-5 to 8); read in bp-states.txt.
                if (on("named states"))
                {
                    var stateRead = new List<string>();
                    string[] stateSteps = { "build", "Half", "Open", "door", "press", "gate", "small", "reset|leaf", "reset|post" };
                    for (int k = 0; k < stateSteps.Length; k++)
                    {
                        foreach (string st in stateSteps[k].Split('|'))
                            stateRead.Add(st + " " + (page("(function(){return JSON.stringify(placer.stateScene('" + st + "'));})()", 5000) ?? "null").Trim('"').Replace("\\\"", "\""));
                        if (k == 0) { stateRead.Add("Closed " + (page("(function(){return JSON.stringify(placer.stateScene('Closed'));})()", 3000) ?? "null")); }
                        Thread.Sleep(k == 0 ? 900 : 450);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "state-" + k + ".png"));
                        if (k == 4)
                        {
                            page("placer.blueprinting(true,'Panel'), 'open'", 3000);
                            Thread.Sleep(600);
                            page("placerGraphs.st.view={x:40,y:60,z:1.1}, placerGraphs.st.sel=3, placerGraphs.draw(), 'moved'", 3000);
                            Thread.Sleep(500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "state-graph.png"));
                            page("placer.blueprinting(false), 'closed'", 3000);
                            Thread.Sleep(300);
                        }
                    }
                    File.WriteAllText(Path.Combine(output, "bp-states.txt"), string.Join("\n", stateRead) + "\n");
                    if (stateRead.Exists(r => r.EndsWith("null", StringComparison.Ordinal))) wrong.Add("a named states picture step: " + string.Join(" | ", stateRead));
                    mark("named states");
                }
                // Press zones: the console by the curtains, door and gate, whole, near, its 2mc button side on at rest and in,
                // buttons pressed and the pieces answering (press-0 to 10), its graph (press-graph), the oven right clicked open
                // and closed (press-11 to 13); read in bp-press.txt.
                if (on("press zones"))
                {
                    var pressRead = new List<string>();
                    string[] pressSteps = { "console", "near", "angle", "hold:Door 40", "release|near|hold:Curtains closed", "release|side", "hold:Door 40", "release|wide", "press:Curtains open|press:Gate", "near|hold:Curtains half", "release|wide|press:Gate|press:Door closed", "oven", "ovenuse", "ovenuse" };
                    for (int k = 0; k < pressSteps.Length; k++)
                    {
                        foreach (string st in pressSteps[k].Split('|'))
                            pressRead.Add(st + " " + (page("(function(){return JSON.stringify(placer.stateScene('" + st + "'));})()", 5000) ?? "null").Trim('"').Replace("\\\"", "\""));
                        Thread.Sleep(k == 0 ? 900 : 450);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "press-" + k + ".png"));
                        if (k == 10)
                        {
                            page("placer.blueprinting(true,'Console'), 'open'", 3000);
                            Thread.Sleep(600);
                            page("placerGraphs.st.view={x:30,y:20,z:0.62}, placerGraphs.st.sel=3, placerGraphs.draw(), 'moved'", 3000);
                            Thread.Sleep(500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "press-graph.png"));
                            page("placerGraphs.st.view={x:30,y:-470,z:0.62}, placerGraphs.st.sel=9, placerGraphs.draw(), 'moved'", 3000);
                            Thread.Sleep(500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "press-graph-2.png"));
                            // A Branch Selection of four options and Else on its own (branch-card).
                            page("placerGraphs.use({name:'Branch sample',kind:'',vars:[],events:[],pages:[{kind:'state',name:'Main',nodes:[{id:2,type:'pressed',x:40,y:40,set:{zone:''}},"
                                + "{id:3,type:'branch',x:340,y:40,set:{kind:'Selection',options:4,opt1:'Red',opt2:'Green',opt3:'Blue',opt4:'Yellow'}}],wires:[{from:[2,''],to:[3,'']},{from:[2,'zone'],to:[3,'value']}]}]}),"
                                + " placerGraphs.st.view={x:60,y:40,z:1}, placerGraphs.st.sel=3, placerGraphs.draw(), 'sample'", 3000);
                            Thread.Sleep(500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "branch-card.png"));
                            // A Branch Conditions card: opt1 an If, opt2 an And of two, opt3 an Or of two, then Else (branch-conds).
                            page("placerGraphs.use({name:'Branch sample',kind:'',vars:[{name:'a',type:'true/false',value:true},{name:'b',type:'true/false',value:false}],events:[],pages:[{kind:'state',name:'Main',nodes:[{id:2,type:'pressed',x:40,y:40,set:{zone:''}},"
                                + "{id:4,type:'get',x:40,y:300,set:{var:'a'}},{id:5,type:'get',x:40,y:430,set:{var:'b'}},{id:3,type:'branch',x:360,y:40,set:{kind:'Conditions',options:3,'opt2 joins':'And','opt3 joins':'Or'}}],"
                                + "wires:[{from:[2,''],to:[3,'']},{from:[4,''],to:[3,'opt1']},{from:[4,''],to:[3,'opt2 a']},{from:[5,''],to:[3,'opt2 b']},{from:[4,''],to:[3,'opt3 a']},{from:[5,''],to:[3,'opt3 b']}]}]}),"
                                + " placerGraphs.st.view={x:40,y:30,z:0.85}, placerGraphs.st.sel=3, placerGraphs.draw(), 'sample'", 3000);
                            Thread.Sleep(500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "branch-conds.png"));
                            page("placer.blueprinting(false), 'closed'", 3000);
                            Thread.Sleep(300);
                        }
                    }
                    File.WriteAllText(Path.Combine(output, "bp-press.txt"), string.Join("\n", pressRead) + "\n");
                    if (pressRead.Exists(r => r.EndsWith("null", StringComparison.Ordinal))) wrong.Add("a press zone picture step: " + string.Join(" | ", pressRead));
                    mark("press zones");
                }
                // The Editor: two ovens and a console, the Editor in hand; the oven's graph held and named, its name over
                // it, a connection made, its Connected list, the console opening both, exposing (nothing, the Branch's dot,
                // its toggle, Min and Max), plain Blueprinting, Play animation parts (editor-0 to 16, bp-editor.txt).
                if (on("editor"))
                {
                    var edRead = new List<string>();
                    string[] edSteps = { "edsite|edhand", "edheld", "edsaved", "ednew", "edcard", "edmenu", "edcon", "edcongraph", "edbefore", "edafter", "edexp0", "edexpdot", "edexptoggle", "edexpminmax", "edplain", "edplay", "edplayfox" };
                    for (int k = 0; k < edSteps.Length; k++)
                    {
                        foreach (string st in edSteps[k].Split('|'))
                            edRead.Add(st + " " + (page("(function(){return JSON.stringify(placer.stateScene('" + st + "'));})()", 5000) ?? "null").Trim('"').Replace("\\\"", "\""));
                        Thread.Sleep(k == 0 ? 700 : 450);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "editor-" + k + ".png"));
                    }
                    File.WriteAllText(Path.Combine(output, "bp-editor.txt"), string.Join("\n", edRead) + "\n");
                    if (edRead.Exists(r => r.EndsWith("null", StringComparison.Ordinal))) wrong.Add("an Editor picture step: " + string.Join(" | ", edRead));
                    page("(function(){placer.stateScene('clear');return 'gone';})()", 3000);
                    mark("editor");
                }
                // Falling and flowing (Medium 22): water down three steps and along a trench from above with each cell's level
                // (flow-0 to 2); sand, red sand and gravel dropped (flow-3 to 5, the last seen wide); read in bp-flow.txt.
                if (on("falling and flowing"))
                {
                    var flowRead = new List<string> { "checks ms " + (page("String(placer.flowScene('ms'))", 3000) ?? "null") };
                    string[] flowSteps = { "build|source|flow:3|top", "flow:8|top", "flow:40|top", "sand", "drop:9", "drop:60|wide" };
                    for (int k = 0; k < flowSteps.Length; k++)
                    {
                        foreach (string st in flowSteps[k].Split('|'))
                        {
                            string[] p = st.Split(':');
                            flowRead.Add(st + " " + (page("(function(){return JSON.stringify(placer.flowScene('" + p[0] + "','" + (p.Length > 1 ? p[1] : "") + "'));})()", 8000) ?? "null").Trim('"').Replace("\\\"", "\""));
                        }
                        Thread.Sleep(k == 0 ? 900 : 450);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "flow-" + k + ".png"));
                    }
                    File.WriteAllText(Path.Combine(output, "bp-flow.txt"), string.Join("\n", flowRead) + "\n");
                    if (flowRead.Exists(r => r.EndsWith("null", StringComparison.Ordinal))) wrong.Add("a falling and flowing picture step: " + string.Join(" | ", flowRead));
                    page("(function(){placer.flowScene('clear');return 'gone';})()", 3000);
                    mark("falling and flowing");
                }
                // Hits and locks (Medium 13): the oven door locked for 3 hits, hit until it breaks, swung open from behind and
                // shut from under; its Collider clip stopped by a stone, pushing a fox aside; the Damaged event (hit-0 to
                // 16, hit-graph); read in bp-hits.txt.
                if (on("hits and locks"))
                {
                    var hitRead = new List<string>();
                    string[][] hitSteps =
                    {
                        new[] { "build", "600" }, new[] { "hit", "300" }, new[] { "hit", "300" }, new[] { "hit", "300" }, new[] { "hit", "100" }, new[] { "half", "300" }, new[] { "settle", "300" },
                        new[] { "under", "100" }, new[] { "half", "300" }, new[] { "settle", "300" }, new[] { "stone", "300" }, new[] { "collider", "100" }, new[] { "settle", "300" },
                        new[] { "fox", "400" }, new[] { "collider", "100" }, new[] { "half", "300" }, new[] { "settle", "300" },
                    };
                    for (int k = 0; k < hitSteps.Length; k++)
                    {
                        hitRead.Add(hitSteps[k][0] + " " + ((page("(function(){return JSON.stringify(placer.hitScene('" + hitSteps[k][0] + "'));})()", 5000) ?? "null").Trim('"').Replace("\\\"", "\"")));
                        Thread.Sleep(int.Parse(hitSteps[k][1]));
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "hit-" + k + ".png"));
                    }
                    hitRead.Add("fox " + ((page("(function(){return JSON.stringify(placer.hitScene('foxwhere'));})()", 3000) ?? "null").Trim('"').Replace("\\\"", "\"")));
                    page("placer.blueprinting(true,'Oven'), 'open'", 3000);
                    Thread.Sleep(600);
                    page("placerGraphs.st.view={x:0,y:-420,z:0.8}, placerGraphs.st.sel=41, placerGraphs.draw(), 'moved'", 3000);
                    Thread.Sleep(500);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "hit-graph.png"));
                    page("placer.blueprinting(false), 'closed'", 3000);
                    File.WriteAllText(Path.Combine(output, "bp-hits.txt"), string.Join("\n", hitRead) + "\n");
                    if (hitRead.Exists(r => r.EndsWith(" null", StringComparison.Ordinal))) wrong.Add("a hits and locks picture step: " + string.Join(" | ", hitRead));
                    page("(function(){placer.hitScene('clear');return 'gone';})()", 3000);
                    mark("hits and locks");
                }
                // Two hundred creatures near and far: frame times over six seconds with each stepped every time, then with the
                // world's step (near ones every time, far ones by turns, unloaded ones frozen); kept in bp-herd.txt.
                if (on("herd"))
                {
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
                    mark("herd");
                }
                // Far builds: a brick tower three wide, capped with bits red outside and blue inside, built past the near
                // pieces; pictured before and after from where it shows far off, its far column read, the cost in bp-far.txt.
                if (on("far builds"))
                {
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
                    mark("far builds");
                }
                // Breaking: a stone in view worn with the pick, pictured fresh, worn, cobble, worn cobble, gravel and gravel
                // healed after its wait; kept as break-0 to break-5 with each health read in bp-break.txt.
                if (on("breaking"))
                {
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
                    mark("breaking");
                }
                // Climbing: a spider walked to a wall six high, onto it, up it, onto the ledge's underside, let go and landed,
                // pictured close at each (climb-0 to climb-7); where it was and its up kept in bp-climb.txt. Put back after.
                if (on("climbing"))
                {
                    List<string> climbRead = new List<string>();
                    climbRead.Add((page("(function(){var s=placer.climbScene('build');return s?['spider',s.spider,'fox',s.fox].join(' '):'none';})()", 3000) ?? "none").Trim('"'));
                    Thread.Sleep(1200);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "climb-0.png"));
                    string[] climbAt = { "near", "turning", "mid", "corner", "ceiling", "falling", "landed" };
                    for (int k = 0; k < climbAt.Length; k++)
                    {
                        climbRead.Add((page("(function(){return JSON.stringify(placer.climbScene('run','" + climbAt[k] + "'));})()", 20000) ?? "null").Trim('"').Replace("\\\"", "\""));
                        Thread.Sleep(800);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "climb-" + (k + 1) + ".png"));
                    }
                    page("(function(){placer.climbScene('clear');return 'gone';})()", 3000);
                    File.WriteAllText(Path.Combine(output, "bp-climb.txt"), "the spider: set down, near the wall, turning onto it, up it, at the corner, on the ledge's underside, let go and falling, landed (at from the site's corner, up)\r\n  " + string.Join("\r\n  ", climbRead) + "\r\n");
                    if (climbRead.Count != 8 || climbRead[0] == "none" || climbRead.FindIndex(1, r => !r.Contains("\"ok\":true")) >= 0)
                        wrong.Add("climbing: " + string.Join(" / ", climbRead));
                    mark("climbing");
                }
                // Felling: the nearest tree the seed grew, with leaves placed by hand beside its crown (fell-0), then its foot
                // taken with the axe (fell-1): its logs and own leaves gone, the placed ones standing. Undone after.
                if (on("felling"))
                {
                    string fellSet = (page("(function(){var t=placer.tree(48);if(!t)return 'none';var c=t.top+t.tall,s=placer.health(t.x,c,t.z+3)?-1:1;window.bpFell={t:t,mine:[]};for(var dz=3;dz<=4;dz++)for(var dy=-1;dy<=1;dy++){var z=t.z+s*dz;if(placer.place(t.x,c+dy,z,'leaves','test'))bpFell.mine.push([t.x,c+dy,z]);}placer.stand(t.x-7.5,t.z+0.5+s*1.5,90,12);return ['tree',[t.x,t.z].join(','),t.trunk,t.tall,'tall,',bpFell.mine.length,'placed'].join(' ');})()", 3000) ?? "none").Trim('"');
                    Thread.Sleep(1200);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "fell-0.png"));
                    string fellAfter = (page("(function(){var f=bpFell;if(!f)return 'none';var t=f.t,got=placer.hold(t.x,t.top+1,t.z,'axe',3,'test'),left=f.mine.filter(function(m){return placer.health(m[0],m[1],m[2]);}).length;return [got,'trunk',placer.health(t.x,t.top+2,t.z)?'standing':'down','placed',left>0&&left===f.mine.length?'all':left,'of',f.mine.length].join(' ');})()", 3000) ?? "none").Trim('"');
                    Thread.Sleep(1200);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "fell-1.png"));
                    string fellUndone = (page("(function(){var f=bpFell;if(!f)return 'none';var t=f.t,k=0,up=function(){return f.mine.some(function(m){return placer.health(m[0],m[1],m[2]);});};while(k<20&&(!placer.health(t.x,t.top+1,t.z)||up())){if(!placer.undo('test'))break;k++;}return ['undone in',k].join(' ');})()", 3000) ?? "none").Trim('"');
                    File.WriteAllText(Path.Combine(output, "bp-fell.txt"), fellSet + "\r\n" + fellAfter + "\r\n" + fellUndone + "\r\n");
                    if (fellSet == "none" || !fellAfter.StartsWith("taken trunk down placed all of")) wrong.Add("felling: " + fellSet + " / " + fellAfter + " / " + fellUndone);
                    mark("felling");
                }
                // Part items: rocks, a stick and seeds each laid as bits beside one lying in the world made thick, pictured
                // (part-<name>), with the picture each is drawn from kept beside it (part-<name>-icon).
                if (on("part items"))
                {
                    string partsFrom = (page("(function(){var w=placer.where();return [w.x,w.z].join(',');})()", 3000) ?? "").Trim('"');
                    foreach (string part in new[] { "rocks", "stick", "seeds", "leaf_litter" })
                    {
                        page("(function(){var w='" + partsFrom + "'.split(',');placer.stand(+w[0],+w[1],90,0);return 'back';})()", 3000);
                        string icon = System.Text.RegularExpressions.Regex.Unescape((page("placer.partShow('" + part + "')", 5000) ?? "none").Trim('"'));
                        Thread.Sleep(1500);
                        page("['her','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'})", 3000);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, "part-" + part + ".png"));
                        // The stick's drop held at eight steps through one turn (part-stick-spin-0 to 7), then let spin.
                        if (part == "stick")
                        {
                            for (int k = 0; k < 8; k++)
                            {
                                page("placer.partSpin(" + k + "*Math.PI/4)", 3000);
                                Thread.Sleep(400);
                                mainframe.PictureModWeb("block-placer", Path.Combine(output, "part-stick-spin-" + k + ".png"));
                            }
                            page("placer.partSpin(null)", 3000);
                            // Placed and dropped side by side from the side (part-stick-side), the drop held face on.
                            page("placer.partShow('stick','side')", 5000);
                            page("['her','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility='hidden'})", 3000);
                            Thread.Sleep(1500);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "part-stick-side.png"));
                        }
                        if (icon.StartsWith("data:image/png;base64,", StringComparison.Ordinal)) File.WriteAllBytes(Path.Combine(output, "part-" + part + "-icon.png"), Convert.FromBase64String(icon.Substring(22)));
                        else wrong.Add("part " + part + ": no picture, " + icon);
                    }
                    page("['her','paused'].forEach(function(id){var e=document.getElementById(id);if(e)e.style.visibility=''})", 3000);
                    page("(function(){placer.partShow(null);var w='" + partsFrom + "'.split(',');placer.stand(+w[0],+w[1],90,0);return 'gone';})()", 3000);
                    mark("part items");
                }
                // The Tab window moved by its title bar and sized by its corner grip with real mouse input, so anything
                // over it on screen would stop it as it stops a person.
                if (on("tab window"))
                {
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
                    mark("tab window");
                }
                // The pictures the project's page shows are taken without the Paused mark the check's own window carries.
                if (on("pictures and editors"))
                {
                    page("(function(){var e=document.getElementById('paused');if(e)e.style.visibility='hidden';return 'out';})()", 3000);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "blockplacer.png"));
                    page("(function(){var e=document.getElementById('paused');if(e)e.style.visibility='';return 'back';})()", 3000);
                    // The block editor open over the world, as it first shows, then closed again.
                    page("document.getElementById('openPainter').click(), 'open'", 5000);
                    Thread.Sleep(800);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "blockeditor.png"));
                    page("document.querySelector('#painter [data-close]').click(), 'shut'", 5000);
                    // E with the colour bits tool: the full block editor with its Minimal view box, then ticked, the small picker.
                    page("dispatchEvent(new KeyboardEvent('keydown',{code:'Escape',key:'Escape'})), placer.pick(0,8), dispatchEvent(new KeyboardEvent('keydown',{code:'KeyE'})), 'full'", 5000);
                    Thread.Sleep(800);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "bits-full.png"));
                    string bitsSaid = page("(function(){var b=document.querySelector('#painter [data-minimal]');if(!b)return 'no box';b.click();return document.getElementById('quick').hidden?'no picker':'minimal';})()", 5000);
                    if (bitsSaid != "\"minimal\"") wrong.Add("the Minimal view picture step: " + bitsSaid);
                    Thread.Sleep(600);
                    mainframe.PictureModWeb("block-placer", Path.Combine(output, "bits-minimal.png"));
                    page("document.querySelector('#quick [data-flag=minimal]').click(), document.querySelector('#painter [data-close]').click(), dispatchEvent(new KeyboardEvent('keydown',{code:'Escape',key:'Escape'})), placer.pick(0,0), 'shut'", 5000);
                    // Before and after the Blueprinting style: the Tab window on Saves, the block editor, the bit colour menu.
                    string[][] lookSteps = {
                        new[] { "dispatchEvent(new KeyboardEvent('keydown',{code:'Tab'})), document.querySelector('#blockTabs [data-tab=saves]').click(), 'tab'", "look-tab" },
                        new[] { "dispatchEvent(new KeyboardEvent('keydown',{code:'Escape',key:'Escape'})), document.getElementById('openPainter').click(), 'editor'", "look-editor" },
                        new[] { "document.querySelector('#painter [data-close]').click(), dispatchEvent(new KeyboardEvent('keydown',{code:'Escape',key:'Escape'})), placer.pick(0,8), dispatchEvent(new KeyboardEvent('keydown',{code:'KeyE'})), document.querySelector('#painter [data-minimal]').click(), 'quick'", "look-quick" },
                    };
                    foreach (string[] ls in lookSteps)
                    {
                        string lookSaid = page(ls[0], 5000);
                        if (lookSaid == null || lookSaid.IndexOf("Error", StringComparison.Ordinal) >= 0) wrong.Add("the look step " + ls[1] + ": " + lookSaid);
                        Thread.Sleep(700);
                        lookLog.AppendLine(page("oldLook(true)", 3000)); Thread.Sleep(400);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, ls[1] + "-before.png"));
                        lookLog.AppendLine(page("oldLook(false)", 3000)); Thread.Sleep(400);
                        mainframe.PictureModWeb("block-placer", Path.Combine(output, ls[1] + "-after.png"));
                    }
                    page("document.querySelector('#quick [data-flag=minimal]').click(), dispatchEvent(new KeyboardEvent('keydown',{code:'Escape',key:'Escape'})), placer.pick(0,0), 'shut'", 3000);
                    mark("pictures and editors");
                }
                // Every placeable stock block in the real world renderer, in labelled pages. Solid blocks are also
                // audited before the pictures: a transparent source pixel is only valid for a declared cutout/clear kind.
                if (on("placed block comparison"))
                {
                    page("(function(){placer.wearing(null);for(var i=0;i<6;i++)dispatchEvent(new KeyboardEvent('keydown',{code:'Escape',key:'Escape'}));return 'closed'})()", 5000);
                    string first = page("(function(){var x=placer.blockComparison(0);return [x.pages,x.solidAlphaIssues.join(',')].join('|')})()", 8000);
                    string clean = (first ?? "").Trim('"'); string[] parts = clean.Split('|'); int pages = 0;
                    if (parts.Length < 1 || !int.TryParse(parts[0], out pages) || pages < 1) wrong.Add("the placed-block comparison did not open: " + first);
                    if (parts.Length > 1 && parts[1].Length > 0) wrong.Add("solid block faces with transparent pixels: " + parts[1]);
                    using (StreamWriter list = new StreamWriter(Path.Combine(output, "blocks-3d.txt"), false))
                    {
                        for (int p = 0; p < pages; p++)
                        {
                            string names = (page("placer.blockComparison(" + p + ").names.join(' | ')", 8000) ?? "").Trim('"');
                            list.WriteLine(p.ToString("00") + ": " + names); Thread.Sleep(900);
                            mainframe.PictureModWeb("block-placer", Path.Combine(output, "blocks-3d-" + p.ToString("00") + ".png"));
                        }
                    }
                    page("placer.blockComparison(null), 'shut'", 5000);
                    mark("placed block comparison");
                }
                // A stand-in for Neoni opens it with her in, hears it opened, and hears it closed; asked only if open, once it is
                // closed, the page stays closed.
                if (on("open and close by a mod"))
                {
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
                    else if (until(() => mainframe.ModWebOpen("block-placer"), 3000)) wrong.Add("asked only if open, the closed page opened");
                    Mod openerMod = mods.All.Find(one => one.File.Id == "bp-opener");
                    if (openerMod != null) mods.Remove(openerMod);
                    mark("open and close by a mod");
                }
                if (mods.All.Exists(one => one.File.Id == "neoni" && one.On)) wrong.Add("Neoni came on during the check");
                lock (ModWeb.Refused) if (ModWeb.Refused.Exists(one => one.StartsWith("block-placer:", StringComparison.Ordinal))) wrong.Add("its page had something refused: " + string.Join("; ", ModWeb.Refused.ToArray()));
                if (lookLog.Length > 0) File.AppendAllText(Path.Combine(output, "look-log.txt"), lookLog.ToString());
                if (wrong.Count > 0) throw new Exception("The block placer went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add(slice == "Play" ? "PASS Block placer play: the page's self-test passes in WebView2 (" + self.Trim('"').Substring("SELFTEST PASS ".Length) + "); the chunk worker and far ground work and merged faces draw fewer triangles (bp-scale.txt); a house-sized piece's four views are written by the mod beside its blueprints, each the size its views file says (views-house-r0 to r3.png); nothing it loads is refused" : slice == "Scenes" ? "PASS Block placer scenes: the Tab window moved and sized by a real mouse; every placeable block is captured through the real world renderer with solid-face alpha audited (blocks-3d.txt, blocks-3d-00.png onward); a stand-in opens it with her in and hears it opened and closed, and its ask only if open leaves the closed page closed; two hundred creatures near and far draw no slower with the world's step than stepped every time (bp-herd.txt); nothing it loads is refused (blockplacer.png, blockeditor.png)" : "PASS Block placer: with Neoni off, from a stand-in mods directory with its page zipped, it installs and its Fun tile opens DesktopNeon Block placer; a stand-in mod places a block by message and hears it back; nothing it loads is refused (her-body.png, her-wire.png, her-walk.png, creatures-over-00 to 23.png, creatures-off-00 to 23.png, anim-joint.png, anim-turned.png, anim-anchor.png, anim-spider.png, anim-clip.png, anim-layers.png, anim-tweens.png, override-limp-00 to 47.png, override-look-00 to 47.png, blueprinting.png, bp-nodes-tip.png, bp-nodes-search.png, bp-nodes-menu.png, capture-glow.png, piece-closed.png, piece-opening.png, piece-open.png, piece-hold.png, piece-pot.png, piece-menu.png, piece-menu-all.png, piece-menu-editor.png, piece-tools.png)");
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
                string self = page("window.placerSelfTest()", 90000);
                errors = page("JSON.stringify(window.placerErrors || [])", 3000);
                List<string> wrong = new List<string>();
                if (self == null || !self.StartsWith("\"SELFTEST PASS", StringComparison.Ordinal)) wrong.Add("its self-test: " + self);
                if (errors != "\"[]\"") wrong.Add("it met errors: " + errors);
                // In a check the page must know it, or it takes the real mouse.
                string told = page("location.search", 3000);
                if (told != "\"?checks=1\"") wrong.Add("it wasn't told it is in a check: " + told);
                if (wrong.Count > 0) throw new Exception("The one-file page went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS Block placer one-file page: opened from its file as a double-click opens it, every script loads, nothing it meets throws, and its self-test passes");
            }
        }
    }
}
#endif
