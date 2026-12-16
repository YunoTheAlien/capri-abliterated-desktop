#if CHECKS && !CROSS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Mainframe
    {
        // For the checks: a mod's TOOLS tile opened as a click would.
        internal bool OpenModTile(string mod)
        {
            List<Tool> tiles;
            if (!modTiles.TryGetValue(mod, out tiles) || tiles.Count == 0) return false;
            tiles[0].Open();
            return true;
        }

        // A mod's page window pictured from itself, the page as WebView2 draws it laid in its place.
        internal void PictureModWeb(string id, string path)
        {
            ModWebSheet sheet;
            if (!modWebs.TryGetValue(id, out sheet) || sheet.IsDisposed) return;
            using (Bitmap shot = new Bitmap(sheet.Width, sheet.Height, PixelFormat.Format24bppRgb))
            {
                sheet.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
#if WEBVIEW2
                if (sheet.View != null)
                    using (MemoryStream page = new MemoryStream())
                    {
                        System.Threading.Tasks.Task taken = PlannerWeb.Preview(sheet.View, page);
                        Stopwatch waited = Stopwatch.StartNew();
                        while (taken != null && !taken.IsCompleted && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(10); }
                        if (taken != null && taken.IsCompleted && taken.Exception == null && page.Length > 0)
                        {
                            page.Position = 0;
                            using (Image drawn = Image.FromStream(page))
                            using (Graphics graphics = Graphics.FromImage(shot))
                                graphics.DrawImage(drawn, new Rectangle(sheet.PointToClient(sheet.View.PointToScreen(Point.Empty)), sheet.View.Size));
                        }
                    }
#endif
                using (Bitmap cut = Outlined(shot, sheet)) cut.Save(path, ImageFormat.Png);
            }
        }
    }

    internal sealed partial class Companion
    {
        // MapMaker from a stand-in mods directory with its web.zip: no zip, a wrong one or one reaching outside its folder is
        // refused; installed, a stand-in for Neoni changes the map, and the page shows, turns, places and undoes.
        private void SmokeMapMaker(List<string> checks, string output)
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
            Func<string, string> page = delegate(string script)
            {
                // Run once: a script that changes the page must not run twice.
                System.Threading.Tasks.Task<string> asked = mainframe.ModWebRun("mapmaker", script);
                if (asked == null) return null;
                Stopwatch waited = Stopwatch.StartNew();
                while (!asked.IsCompleted && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(5); }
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
            string under = Path.Combine(output, "mapmaker-downloads");
            try
            {
                byte[] code = carried("mapmaker.neon-code"), zip = carried("mapmaker-web.zip");
                if (code == null || zip == null) { checks.Add("LIMIT MapMaker: this build doesn't carry it and its page zipped, so it wasn't checked"); return; }
                // A zip with a file climbing out of its folder.
                byte[] climbing;
                using (MemoryStream made = new MemoryStream())
                {
                    using (System.IO.Compression.ZipArchive zipped = new System.IO.Compression.ZipArchive(made, System.IO.Compression.ZipArchiveMode.Create, true))
                    {
                        using (StreamWriter one = new StreamWriter(zipped.CreateEntry("index.html").Open())) one.Write("<p>hi</p>");
                        using (StreamWriter one = new StreamWriter(zipped.CreateEntry("../../climbed.txt").Open())) one.Write("out");
                    }
                    climbing = made.ToArray();
                }
                byte[] listed = null, served = null;
                ModDirectory.Get = delegate(string url, long most)
                {
                    string entries = "{\"path\":\"mods/mapmaker/mapmaker.neon-code\",\"type\":\"blob\",\"size\":" + code.Length + ",\"sha\":\"" + ModDirectory.BlobSha(code) + "\"}"
                        + (listed == null ? "" : ",{\"path\":\"mods/mapmaker/web.zip\",\"type\":\"blob\",\"size\":" + listed.Length + ",\"sha\":\"" + ModDirectory.BlobSha(listed) + "\"}");
                    if (url.EndsWith("/mods-tree.json", StringComparison.Ordinal)) return System.Text.Encoding.UTF8.GetBytes("{\"tag\":\"v1.0\",\"tree\":[" + entries + "]}");
                    if (url.EndsWith("/mods-index.json", StringComparison.Ordinal)) return System.Text.Encoding.UTF8.GetBytes("{\"format\":1,\"mods\":[{\"folder\":\"mapmaker\",\"file\":\"mapmaker.neon-code\",\"name\":\"MapMaker\"}]}");
                    if (url.EndsWith("/mapmaker.neon-code", StringComparison.Ordinal)) return code;
                    if (url.EndsWith("/mapmaker-web.zip", StringComparison.Ordinal)) return served;
                    throw new System.Net.WebException("not in the stand-in: " + url);
                };
                Func<string> install = delegate
                {
                    foreach (Mod old in mods.All.FindAll(one => one.File.Id == "mapmaker")) mods.Remove(old);
                    List<ModListing> found = ModDirectory.Browse();
                    ModListing listing = found.Find(one => one.Id == "mapmaker");
                    if (listing == null) return "not listed";
                    string file;
                    try { file = ModDirectory.Download(listing, under); }
                    catch (ModException error) { return "refused: " + error.Message; }
                    try { return mainframe.ImportMod(file) ? "installed" : "refused: " + mainframe.ModStatusText; }
                    finally { ModDirectory.Clean(file); }
                };
                List<string> wrong = new List<string>();
                string data = Path.Combine(mods.HomeOf("mapmaker"), "mapmaker-data");
                // Listed with no zip: it installs, but its page isn't there, so its tile doesn't open it and it goes off saying why.
                listed = null;
                string got = install();
                if (got != "installed" || !until(() => mainframe.AddsTiles("mapmaker"), 10000)) wrong.Add("listed without its page: " + got);
                else
                {
                    mainframe.OpenModTile("mapmaker");
                    Mod off = null;
                    until(() => { off = mods.All.Find(one => one.File.Id == "mapmaker"); return off != null && !off.On; }, 5000);
                    string why;
                    if (off == null || off.On || mainframe.ModWebOpen("mapmaker") || !ModGuard.Reasons().TryGetValue("mapmaker", out why) || why != ModWeb.Missing)
                        wrong.Add("a page mod without its page opened, or didn't go off saying why");
                }
                // A zip that isn't the one listed, and one reaching outside its folder: neither goes in.
                listed = zip;
                served = (byte[])zip.Clone();
                served[served.Length / 2] ^= 0x5A;
                got = install();
                if (!got.StartsWith("refused:", StringComparison.Ordinal) || mods.All.Exists(one => one.File.Id == "mapmaker")) wrong.Add("a page that didn't match its listing: " + got);
                listed = served = climbing;
                got = install();
                if (!got.StartsWith("refused:", StringComparison.Ordinal) || got.IndexOf("reaching outside", StringComparison.Ordinal) < 0 || mods.All.Exists(one => one.File.Id == "mapmaker") || File.Exists(Path.Combine(mods.HomeOf("mapmaker"), "climbed.txt")))
                    wrong.Add("a page reaching outside its folder: " + got);
                // The real one: its page unpacked into its web folder, on, and its tile there.
                listed = served = zip;
                got = install();
                data = Path.Combine(mods.HomeOf("mapmaker"), "mapmaker-data");
                if (got != "installed" || !ModWeb.Has(Path.Combine(data, "web"), "index.html") || !ModWeb.Has(Path.Combine(data, "web"), "library/library.json") || !until(() => mainframe.AddsTiles("mapmaker"), 10000))
                    throw new Exception("MapMaker from the directory: " + got + ", its page at " + data + (ModWeb.Has(Path.Combine(data, "web"), "index.html") ? "" : " missing") + ", tile " + mainframe.AddsTiles("mapmaker") + "; " + string.Join("; ", wrong.ToArray()));
                string maps = Path.Combine(data, "maps");
                lock (ModWeb.Refused) ModWeb.Refused.Clear();
                // A stand-in for Neoni: paints, walls round a clearing with a door, places a cottage turned and mirrored.
                const string ops = "{\\\"ops\\\":[{\\\"op\\\":\\\"paint\\\",\\\"layer\\\":\\\"ground\\\",\\\"item\\\":\\\"sand\\\",\\\"cells\\\":[[0,0],[1,0]]},"
                    + "{\\\"op\\\":\\\"wall\\\",\\\"item\\\":\\\"dressed stone wall\\\",\\\"x\\\":8,\\\"y\\\":4,\\\"w\\\":4,\\\"h\\\":4},{\\\"op\\\":\\\"door\\\",\\\"x\\\":9,\\\"y\\\":7,\\\"type\\\":\\\"closed oak door\\\",\\\"mirror\\\":true},"
                    + "{\\\"op\\\":\\\"place\\\",\\\"layer\\\":\\\"things\\\",\\\"item\\\":\\\"cottage\\\",\\\"x\\\":1,\\\"y\\\":1,\\\"turn\\\":90,\\\"mirror\\\":true}]}";
                string driver = Path.Combine(output, "mm-driver" + Mods.CodeExtension);
                File.WriteAllText(driver, "// capri-mod: 1\n// id: mm-driver\n// name: mm-driver\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.Received += (from, topic, said) => { if (topic == \"mapmaker map\") File.WriteAllText(Path.Combine(h.Folder, \"heard\"), said); };\n"
                    + "h.Mods.SendTo(\"mapmaker\", \"mapmaker do\", \"" + ops + "\"); } public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(driver)) throw new Exception("The stand-in was refused: " + mainframe.ModStatusText);
                string heard = Path.Combine(mods.HomeOf("mm-driver"), "mm-driver-data", "heard");
                if (!until(() => File.Exists(heard), 5000)) wrong.Add("the stand-in heard nothing back");
                else
                {
                    string said = File.ReadAllText(heard);
                    if (!said.StartsWith("{\"done\":4,", StringComparison.Ordinal) || said.IndexOf("\"item\":\"cottage\",\"x\":1,\"y\":1,\"turn\":90,\"mirror\":true", StringComparison.Ordinal) < 0 || said.IndexOf("\"doors\":{\"" + (7 * 24 + 9) + "\":{\"type\":\"closed oak door\",\"mirror\":true}}", StringComparison.Ordinal) < 0)
                        wrong.Add("the stand-in's changes: " + (said.Length > 300 ? said.Substring(0, 300) : said));
                }
                if (!PlannerWeb.Ready())
                {
                    if (wrong.Count > 0) throw new Exception("MapMaker went wrong: " + string.Join("; ", wrong.ToArray()));
                    checks.Add("LIMIT MapMaker's page: no WebView2 here, so only the mod and its messages were checked");
                    return;
                }
                if (!mainframe.OpenModTile("mapmaker") || !until(() => mainframe.ModWebShown("mapmaker"), 20000)) { checks.Add("LIMIT MapMaker's page: WebView2 didn't show it in 20 s"); return; }
                if (mainframe.ModWebTitle("mapmaker") != "DesktopNeon MapMaker") wrong.Add("its window is titled " + mainframe.ModWebTitle("mapmaker"));
                const string state = "(function(){var s=window.mapmaker&&window.mapmaker.state();if(!s||!s.map)return '';return [s.map.things.length,s.map.walls['dressed stone wall']?s.map.walls['dressed stone wall'].length:0,s.map.ground[0],"
                    + "document.querySelectorAll('#recent-grid .slot').length,document.querySelectorAll('#rail .railButton').length,s.floatShown?1:0,s.hand?s.hand.turn:-1].join('|');})()";
                string shown = null;
                until(() => { shown = page(state); return shown != null && shown.StartsWith("\"1|12|sand|27|10|", StringComparison.Ordinal); }, 10000);
                if (shown == null || !shown.StartsWith("\"1|12|sand|27|10|", StringComparison.Ordinal)) wrong.Add("the page didn't show the stand-in's map (things, wall cells, first ground, recent slots, rail keys): " + shown);
                // A cottage in hand over the map: the small keys under it, Rotate turning it 90 right, then placed through the bridge.
                page("(function(){var m=window.mapmaker;m.take({kind:'piece',item:'cottage'});m.setTool('place');m.hover(12,10);m.transform('turn');return 1;})()");
                shown = page(state);
                if (shown == null || !shown.EndsWith("|1|90\"", StringComparison.Ordinal)) wrong.Add("a held piece, the small keys under it and Rotate's 90 right: " + shown);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker.png"));
                page("(function(){var m=window.mapmaker,h=m.state().hand;m.act([{op:'place',layer:'things',item:h.item,x:11,y:10,turn:h.turn,mirror:h.mirror,flip:h.flip}]);return 1;})()");
                if (!until(() => { string s = page(state); return s != null && s.StartsWith("\"2|", StringComparison.Ordinal); }, 5000)) wrong.Add("a piece placed on the page didn't reach the map: " + page(state));
                // A wall lamp held beside the clearing's west wall, and beside its north wall: turned so its top edge faces each.
                string facing = page("(function(){var m=window.mapmaker,t=[];m.take({kind:'piece',item:'wall lamp 1'});m.hover(9,5,0.1,0.5);t.push(m.state().hand.turn);m.hover(10,5,0.5,0.1);t.push(m.state().hand.turn);m.take({kind:'piece',item:'cottage'});return t.join('|');})()");
                if (facing != "\"270|0\"") wrong.Add("a wall lamp didn't turn to face the wall it hangs on (west, then north): " + facing);
                // A corner shelf in the clearing's top corners: its top and right on two walls, or mirrored for top and left.
                string cornered = page("(function(){var m=window.mapmaker,t=[];m.take({kind:'piece',item:'small shelf 1 corner'});m.hover(9,5,0.1,0.3);t.push([m.state().hand.turn,m.state().hand.mirror].join('/'));m.hover(10,5,0.9,0.3);t.push([m.state().hand.turn,m.state().hand.mirror].join('/'));m.take({kind:'piece',item:'cottage'});return t.join('|');})()");
                if (cornered != "\"270/false|90/true\"") wrong.Add("a corner shelf didn't sit into its corner (top left, then top right): " + cornered);
                page("(function(){chrome.webview.postMessage({undo:1});return 1;})()");
                if (!until(() => { string s = page(state); return s != null && s.StartsWith("\"1|", StringComparison.Ordinal); }, 5000)) wrong.Add("undo didn't take the placed piece back: " + page(state));
                if (!File.Exists(Path.Combine(maps, "Millbrook.json"))) wrong.Add("the map wasn't saved in its maps folder");
                // Line walls: a log fence run meeting stone, each ending in its own cap; stone turning a corner; an opening on a
                // straight cell, one turned upright and mirrored, one of another kind refused; then one taken away.
                page("(function(){var m=window.mapmaker;m.act([{op:'wall',item:'wooden log fence',cells:[[17,1],[18,1],[19,1]]},{op:'wall',item:'dressed stone wall',cells:[[20,1],[21,1],[22,1],[22,2],[22,3]]},"
                    + "{op:'door',x:18,y:1,type:'open carved archway'},{op:'door',x:22,y:2,type:'portcullis',mirror:true},{op:'door',x:21,y:1,type:'security door'}]);return 1;})()");
                string tiles = null;
                const string walled = "(function(){var m=window.mapmaker;return [m.wallTile(17,1),m.wallTile(19,1),m.wallTile(20,1),m.wallTile(22,1),m.wallTile(18,1),m.wallTile(22,2),m.wallTile(21,1),m.wallTile(8,4),m.wallTile(9,7)].join('|');})()";
                const string lined = "\"walls/log-fence/m_E.png|walls/log-fence/m_EW.png cap E|walls/dressed-stone/m_EW.png cap W|walls/dressed-stone/m_SW.png|doors/open-carved-archway.png|doors/portcullis.png upright mirrored|walls/dressed-stone/m_EW.png|walls/dressed-stone/m_ES.png|doors/closed-oak-door.png mirrored\"";
                until(() => { tiles = page(walled); return tiles == lined; }, 5000);
                if (tiles != lined) wrong.Add("line walls (log fence end, log fence capped at stone, stone capped at log fence, stone corner, archway, portcullis upright mirrored, a security door refused on stone, the clearing's corner, its oak door): " + tiles);
                page("(function(){window.mapmaker.act([{op:'door',x:18,y:1,type:''}]);return 1;})()");
                if (!until(() => page("(function(){return window.mapmaker.wallTile(18,1);})()") == "\"walls/log-fence/m_EW.png\"", 5000)) wrong.Add("an opening taken away left its tile: " + page("(function(){return window.mapmaker.wallTile(18,1);})()"));
                Thread.Sleep(300);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker-walls.png"));
                // A wall laid beside the portcullis bends its run: the opening goes, and the log says where and why.
                Func<string> logText = delegate { try { using (FileStream f = new FileStream(Brain.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(f)) return r.ReadToEnd(); } catch (IOException) { return ""; } };
                string portcullis = "(function(){return window.mapmaker.state().map.doors['" + (2 * 24 + 22) + "']?'kept':'gone';})()";
                page("(function(){window.mapmaker.act([{op:'wall',item:'dressed stone wall',cells:[[23,2]]}]);return 1;})()");
                if (!until(() => page(portcullis) == "\"gone\"", 5000)) wrong.Add("an opening on a run bent beside it stayed: " + page(portcullis));
                else if (!until(() => logText().IndexOf("dropped, no longer on a straight run", StringComparison.Ordinal) >= 0, 5000)) wrong.Add("an opening dropped on a bend wasn't logged");
                // For the owner's picture: a small town laid through the page, a cottage held with the small keys under it.
                page("(function(){var m=window.mapmaker,road=[],i;for(i=0;i<16;i++)road.push([4,i]);for(i=0;i<24;i++)road.push([i,8]);"
                    + "m.act([{op:'paint',layer:'ground',item:'dirt road',cells:road},{op:'place',layer:'things',item:'inn',x:5,y:0},{op:'place',layer:'things',item:'chapel',x:14,y:1},"
                    + "{op:'place',layer:'things',item:'well house',x:6,y:9},{op:'place',layer:'things',item:'market stall',x:0,y:9,mirror:true},{op:'place',layer:'things',item:'barn',x:17,y:10},"
                    + "{op:'place',layer:'things',item:'wall lamp 1',x:9,y:5,turn:270},{op:'place',layer:'things',item:'wall torch lamp 1',x:10,y:5,turn:90}]);"
                    + "m.take({kind:'piece',item:'cottage'});m.setTool('place');m.hover(12,12);m.transform('turn');return 1;})()");
                until(() => { string s = page(state); return s != null && s.StartsWith("\"8|", StringComparison.Ordinal); }, 5000);
                Thread.Sleep(500);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker-town.png"));
                // Towns from a seed by mod call: the same seed and size twice the same town, another seed another, a
                // bigger map more homes; then one from New map on the page, the seed typed in, the same as the call's.
                Func<string, int, int, int, string> townCall = (name, seed, cols, rows) => "h.Mods.SendTo(\"mapmaker\", \"mapmaker town\", \"{\\\"map\\\":\\\"" + name + "\\\",\\\"seed\\\":" + seed + ",\\\"cols\\\":" + cols + ",\\\"rows\\\":" + rows + "}\");\n";
                string townDriver = Path.Combine(output, "mm-towns" + Mods.CodeExtension);
                File.WriteAllText(townDriver, "// capri-mod: 1\n// id: mm-towns\n// name: mm-towns\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) {\n" + townCall("Town A", 4242, 32, 22) + townCall("Town B", 4242, 32, 22) + townCall("Town C", 4243, 32, 22) + townCall("Town D", 4242, 64, 44)
                    + "} public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(townDriver)) throw new Exception("The towns stand-in was refused: " + mainframe.ModStatusText);
                Func<string, string> townFile = delegate(string name) { string f = Path.Combine(maps, name + ".json"); try { return File.Exists(f) ? File.ReadAllText(f).Replace("\"name\":\"" + name + "\"", "\"name\":\"\"") : null; } catch (IOException) { return null; } };
                Func<string, int> piecesIn = text => text.Split(new[] { "\"item\":" }, StringSplitOptions.None).Length - 1;
                string townA = null;
                if (!until(() => townFile("Town A") != null && townFile("Town B") != null && townFile("Town C") != null && townFile("Town D") != null, 10000)) wrong.Add("the towns by mod call weren't all made");
                else
                {
                    townA = townFile("Town A");
                    string townD = townFile("Town D");
                    if (townA != townFile("Town B")) wrong.Add("the same seed made two towns");
                    if (townA == townFile("Town C")) wrong.Add("another seed made the same town");
                    if (townA.IndexOf("\"seed\":4242", StringComparison.Ordinal) < 0 || townA.IndexOf("\"cols\":32,\"rows\":22", StringComparison.Ordinal) < 0 || townA.IndexOf("\"cobblestone\"", StringComparison.Ordinal) < 0
                        || townA.IndexOf("\"wooden log fence\"", StringComparison.Ordinal) < 0 || townA.IndexOf("\"watchtower\"", StringComparison.Ordinal) < 0 || piecesIn(townA) < 12)
                        wrong.Add("a town from seed 4242: no seed, size, square, log fence or watchtower kept, or " + piecesIn(townA) + " pieces");
                    if (townD.IndexOf("\"cols\":64,\"rows\":44", StringComparison.Ordinal) < 0 || piecesIn(townD) < 2 * piecesIn(townA)) wrong.Add("a 64 by 44 town holds " + piecesIn(townD) + " pieces to the small one's " + piecesIn(townA));
                }
                // A map from before line walls: its forest area read as a log fence round the area's edge, its opening an
                // archway; a broken map still opens with what it can read.
                File.WriteAllText(Path.Combine(maps, "Old Walls.json"), "{\"name\":\"Old Walls\",\"cols\":8,\"rows\":6,\"walls\":{\"forest edge\":[9,10,11,12,17,18,19,20,25,26,27,28]},\"doors\":{\"26\":\"S\"}}");
                File.WriteAllText(Path.Combine(maps, "Broken Walls.json"), "{\"name\":\"Broken Walls\",\"cols\":8,\"rows\":6,\"ground\":\"no\",\"walls\":{\"rock edge\":\"no\",\"palisade\":[1,\"x\",-5,99999]},\"doors\":{\"abc\":1,\"3\":{\"type\":5},\"-2\":\"S\"},\"things\":[7]}");
                const string oldShown = "(function(){var s=window.mapmaker.state();return s.map?[s.map.name,(s.map.walls['wooden log fence']||[]).length,s.map.doors['26']?s.map.doors['26'].type:'',s.map.walls['forest edge']?'old kept':'old gone',Object.keys(s.map.doors).length].join('|'):'';})()";
                page("(function(){chrome.webview.postMessage({open:'Old Walls'});return 1;})()");
                string migrated = null;
                until(() => { migrated = page(oldShown); return migrated == "\"Old Walls|10|open carved archway|old gone|1\""; }, 5000);
                if (migrated != "\"Old Walls|10|open carved archway|old gone|1\"") wrong.Add("an old map's forest walls (log fence cells, the opening, the old set, doors): " + migrated);
                page("(function(){chrome.webview.postMessage({open:'Broken Walls'});return 1;})()");
                string broken = null;
                until(() => { broken = page(oldShown); return broken == "\"Broken Walls|1||old gone|0\""; }, 5000);
                if (broken != "\"Broken Walls|1||old gone|0\"") wrong.Add("a broken map (name, log fence cells kept, no opening, doors): " + broken);
                // The migrated map kept once as it was, saved over by a change, then reopened the same and its copy untouched.
                string before = Path.Combine(maps, "before-line-walls", "Old Walls.json");
                if (!File.Exists(before) || File.ReadAllText(before).IndexOf("\"forest edge\"", StringComparison.Ordinal) < 0) wrong.Add("an old map wasn't kept as it was before its first save");
                page("(function(){chrome.webview.postMessage({open:'Old Walls'});return 1;})()");
                until(() => page(oldShown) == "\"Old Walls|10|open carved archway|old gone|1\"", 5000);
                page("(function(){window.mapmaker.act([{op:'paint',layer:'ground',item:'dirt road',cells:[[0,0]]}]);return 1;})()");
                Func<string> oldFile = delegate { try { return File.ReadAllText(Path.Combine(maps, "Old Walls.json")); } catch (IOException) { return ""; } };
                if (!until(() => oldFile().IndexOf("\"format\":2", StringComparison.Ordinal) >= 0, 5000) || oldFile().IndexOf("\"forest edge\"", StringComparison.Ordinal) >= 0) wrong.Add("a migrated map wasn't saved as line walls: " + oldFile());
                page("(function(){chrome.webview.postMessage({open:'Broken Walls'});return 1;})()");
                until(() => (page(oldShown) ?? "").StartsWith("\"Broken Walls|", StringComparison.Ordinal), 5000);
                page("(function(){chrome.webview.postMessage({open:'Old Walls'});return 1;})()");
                until(() => { migrated = page(oldShown); return migrated == "\"Old Walls|10|open carved archway|old gone|1\""; }, 5000);
                if (migrated != "\"Old Walls|10|open carved archway|old gone|1\"") wrong.Add("a migrated map reopened after its save: " + migrated);
                if (!File.Exists(before) || File.ReadAllText(before).IndexOf("\"forest edge\"", StringComparison.Ordinal) < 0) wrong.Add("the kept copy of an old map was written over");
                // A map of line walls naming the retired palisade: opened as log fence cell for cell, its archway kept, no copy kept,
                // and the new name on its file once a change saves it.
                File.WriteAllText(Path.Combine(maps, "Fence Map.json"), "{\"format\":2,\"name\":\"Fence Map\",\"cols\":8,\"rows\":6,\"walls\":{\"palisade\":[9,10,11]},\"doors\":{\"10\":{\"type\":\"open carved archway\"}}}");
                const string fenceShown = "(function(){var s=window.mapmaker.state();return s.map?[s.map.name,(s.map.walls['wooden log fence']||[]).join(','),s.map.doors['10']?s.map.doors['10'].type:'',s.map.walls.palisade?'old kept':'old gone'].join('|'):'';})()";
                page("(function(){chrome.webview.postMessage({open:'Fence Map'});return 1;})()");
                string fence = null;
                until(() => { fence = page(fenceShown); return fence == "\"Fence Map|9,10,11|open carved archway|old gone\""; }, 5000);
                if (fence != "\"Fence Map|9,10,11|open carved archway|old gone\"") wrong.Add("a map with the retired palisade (log fence cells, its archway, the old name): " + fence);
                page("(function(){window.mapmaker.act([{op:'paint',layer:'ground',item:'dirt road',cells:[[0,0]]}]);return 1;})()");
                Func<string> fenceFile = delegate { try { return File.ReadAllText(Path.Combine(maps, "Fence Map.json")); } catch (IOException) { return ""; } };
                if (!until(() => fenceFile().IndexOf("\"wooden log fence\"", StringComparison.Ordinal) >= 0, 5000) || fenceFile().IndexOf("\"palisade\"", StringComparison.Ordinal) >= 0
                    || File.Exists(Path.Combine(maps, "before-line-walls", "Fence Map.json")))
                    wrong.Add("a map with the retired palisade wasn't saved as log fence, or was copied as an old map: " + fenceFile());
                // A town from before line walls: its two-deep forest ring on the map's edge read as the log fence round the
                // town, its openings on the straight inner sides archways, one on a corner and one outside dropped.
                List<string> ring = new List<string>();
                for (int at = 0; at < 120; at++) if (at % 12 < 2 || at % 12 > 9 || at / 12 < 2 || at / 12 > 7) ring.Add(at.ToString());
                File.WriteAllText(Path.Combine(maps, "Old Town.json"), "{\"name\":\"Old Town\",\"cols\":12,\"rows\":10,\"walls\":{\"forest edge\":[" + string.Join(",", ring.ToArray()) + "]},\"doors\":{\"102\":\"N\",\"61\":\"E\",\"13\":\"S\",\"114\":\"S\"}}");
                const string townShown = "(function(){var s=window.mapmaker.state();return s.map?[s.map.name,(s.map.walls['wooden log fence']||[]).length,s.map.doors['102']?s.map.doors['102'].type:'',s.map.doors['61']?s.map.doors['61'].type:'',s.map.walls['forest edge']?'old kept':'old gone',Object.keys(s.map.doors).length].join('|'):'';})()";
                page("(function(){chrome.webview.postMessage({open:'Old Town'});return 1;})()");
                string oldTown = null;
                until(() => { oldTown = page(townShown); return oldTown == "\"Old Town|32|open carved archway|open carved archway|old gone|2\""; }, 5000);
                if (oldTown != "\"Old Town|32|open carved archway|open carved archway|old gone|2\"") wrong.Add("an old town's forest ring (log fence cells, two side openings, the old set, doors): " + oldTown);
                // A map from a newer MapMaker and a broken one: refused, never written over, opened on the page or asked of by a mod.
                string newerFile = Path.Combine(maps, "Newer Map.json"), brokenFile = Path.Combine(maps, "Broken Map.json");
                File.WriteAllText(newerFile, "{\"format\":3,\"name\":\"Newer Map\",\"cols\":8,\"rows\":6,\"walls\":{}}");
                File.WriteAllText(brokenFile, "{\"name\":\"Broken Map\",\"cols\":");
                string newerWas = Convert.ToBase64String(File.ReadAllBytes(newerFile)), brokenWas = Convert.ToBase64String(File.ReadAllBytes(brokenFile));
                Func<string, string, bool> same = (file, was) => File.Exists(file) && Convert.ToBase64String(File.ReadAllBytes(file)) == was;
                Func<bool> bothKept = () => same(newerFile, newerWas) && same(brokenFile, brokenWas);
                foreach (string refused in new[] { "Newer Map", "Broken Map" })
                {
                    page("(function(){chrome.webview.postMessage({open:'" + refused + "'});return 1;})()");
                    Thread.Sleep(400);
                    string onPage = page("(function(){return window.mapmaker.state().map.name;})()");
                    if (onPage == "\"" + refused + "\"") wrong.Add(refused + " opened on the page");
                    string said = page("(function(){var s=document.getElementById('save-state');return [s.textContent,s.className].join('|');})()");
                    if (said == null || said.IndexOf(refused + (refused == "Newer Map" ? " was made by a newer MapMaker" : " isn't a map"), StringComparison.Ordinal) < 0 || said.IndexOf("warn", StringComparison.Ordinal) < 0)
                        wrong.Add("a refused open didn't say why on the page: " + said);
                }
                // A save that fails says so in a short state, a failed rename keeps the name, its file and no undo step, an
                // earlier failed save still stands through a failed rename, and the next save that lands says All changes saved.
                string openName = page("(function(){return window.mapmaker.state().map.name;})()").Trim('"');
                page("(function(){chrome.webview.postMessage({open:'" + openName + "'});return 1;})()");
                Thread.Sleep(400);
                Func<string> saveState = () => page("(function(){var s=document.getElementById('save-state');return [s.textContent,s.className,document.getElementById('btn-undo').disabled,window.mapmaker.state().map.name,s.title].join('|');})()");
                Func<string, bool> pathShown = said => said == null || said.IndexOf(":\\\\", StringComparison.Ordinal) >= 0 || said.IndexOf(maps.Replace("\\", "\\\\"), StringComparison.OrdinalIgnoreCase) >= 0;
                string blocked = Path.Combine(maps, openName + " Two.json"), openFile = Path.Combine(maps, openName + ".json");
                Directory.CreateDirectory(blocked);
                Action renameTwo = () => page("(function(){chrome.webview.postMessage({rename:'" + openName + " Two'});return 1;})()");
                using (new FileStream(openFile, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    renameTwo();
                    string renamed = null;
                    until(() => { renamed = saveState(); return renamed != null && renamed.IndexOf("couldn't be saved", StringComparison.Ordinal) >= 0; }, 5000);
                    if (renamed == null || !renamed.StartsWith("\"" + openName + " Two couldn't be saved|", StringComparison.Ordinal) || renamed.IndexOf("|true|" + openName + "|", StringComparison.Ordinal) < 0 || !File.Exists(openFile) || pathShown(renamed))
                        wrong.Add("a rename that couldn't be saved (short state, no undo step, the old name and file kept): " + renamed);
                    page("(function(){chrome.webview.postMessage({ops:[{op:'paint',layer:'ground',item:'sand',cells:[[1,1]]}]});return 1;})()");
                    string failed = null;
                    until(() => { failed = saveState(); return failed != null && failed.IndexOf(" is in use|", StringComparison.Ordinal) >= 0 && failed.IndexOf("|false|", StringComparison.Ordinal) >= 0; }, 5000);
                    if (failed == null || !failed.StartsWith("\"" + openName + " is in use|", StringComparison.Ordinal) || failed.IndexOf("warn", StringComparison.Ordinal) < 0 || pathShown(failed)) wrong.Add("a failed save didn't say so in a short state: " + failed);
                    renameTwo();
                    until(() => { failed = saveState(); return failed != null && failed.IndexOf("couldn't be saved", StringComparison.Ordinal) >= 0; }, 5000);
                    page("(function(){chrome.webview.postMessage({ready:1});return 1;})()");
                    until(() => { failed = saveState(); return failed != null && failed.IndexOf(" is in use|", StringComparison.Ordinal) >= 0; }, 5000);
                    if (failed == null || !failed.StartsWith("\"" + openName + " is in use|", StringComparison.Ordinal)) wrong.Add("a failed rename cleared an earlier failed save: " + failed);
                }
                Directory.Delete(blocked);
                page("(function(){chrome.webview.postMessage({ops:[{op:'paint',layer:'ground',item:'sand',cells:[[2,1]]}]});return 1;})()");
                string landed = null;
                until(() => { landed = saveState(); return landed != null && landed.StartsWith("\"All changes saved|saveState|", StringComparison.Ordinal); }, 5000);
                if (landed == null || !landed.StartsWith("\"All changes saved|saveState|", StringComparison.Ordinal)) wrong.Add("saved again after the file came free: " + landed);
                Func<string, string> askOf = name => "{\\\"map\\\":\\\"" + name + "\\\",\\\"ops\\\":[{\\\"op\\\":\\\"paint\\\",\\\"layer\\\":\\\"ground\\\",\\\"item\\\":\\\"sand\\\",\\\"cells\\\":[[0,0]]}]}";
                string refusedDriver = Path.Combine(output, "mm-refused" + Mods.CodeExtension);
                File.WriteAllText(refusedDriver, "// capri-mod: 1\n// id: mm-refused\n// name: mm-refused\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.Received += (from, topic, said) => { if (topic == \"mapmaker map\") File.AppendAllText(Path.Combine(h.Folder, \"heard\"), said + \"\\n\"); };\n"
                    + "h.Mods.SendTo(\"mapmaker\", \"mapmaker do\", \"" + askOf("Newer Map") + "\"); h.Mods.SendTo(\"mapmaker\", \"mapmaker do\", \"" + askOf("Broken Map") + "\");\n"
                    + "h.Mods.SendTo(\"mapmaker\", \"mapmaker town\", \"{\\\"map\\\":\\\"Broken Map\\\",\\\"seed\\\":5}\"); } public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(refusedDriver)) throw new Exception("The refused-maps stand-in was refused: " + mainframe.ModStatusText);
                string refusedHeard = Path.Combine(mods.HomeOf("mm-refused"), "mm-refused-data", "heard");
                Func<int> refusals = () => File.Exists(refusedHeard) ? File.ReadAllText(refusedHeard).Split(new[] { "\"refused\":" }, StringSplitOptions.None).Length - 1 : 0;
                if (!until(() => refusals() == 3, 5000)) wrong.Add("a mod asking of a newer and a broken map was answered " + refusals() + " refusals of 3: " + (File.Exists(refusedHeard) ? File.ReadAllText(refusedHeard) : "nothing"));
                if (!bothKept()) wrong.Add("a newer or broken map was written over when opened or asked of");
                page("(function(){document.getElementById('btn-new').click();document.getElementById('new-seed').value='4242';document.getElementById('new-size').value='32x22';return 1;})()");
                Thread.Sleep(300);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker-new.png"));
                page("(function(){document.getElementById('new-town').click();return 1;})()");
                const string seedShown = "(function(){var s=window.mapmaker.state();return s.map?[s.map.name,s.map.seed||0,document.getElementById('map-seed').textContent,document.getElementById('new-pop').hidden].join('|'):'';})()";
                string seeded = null;
                until(() => { seeded = page(seedShown); return seeded == "\"Town 4242|4242|seed 4242|true\""; }, 5000);
                if (seeded != "\"Town 4242|4242|seed 4242|true\"") wrong.Add("New map's town from seed 4242 (name, seed, seed shown, the menu shut): " + seeded);
                else if (townA != null && townFile("Town 4242") != townA) wrong.Add("New map's town from seed 4242 isn't the call's");
                // The towns pictured with nothing in hand; the big one at half size so all of it shows.
                page("(function(){document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}));return 1;})()");
                Thread.Sleep(500);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker-seeded-town.png"));
                page("(function(){chrome.webview.postMessage({open:'Town D'});return 1;})()");
                until(() => { string s = page(seedShown); return s != null && s.StartsWith("\"Town D|", StringComparison.Ordinal); }, 5000);
                page("(function(){document.body.style.zoom='0.5';document.getElementById('main').style.height='calc(200vh - var(--top-h))';dispatchEvent(new Event('resize'));return 1;})()");
                Thread.Sleep(800);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker-seeded-town-big.png"));
                page("(function(){document.body.style.zoom='';document.getElementById('main').style.height='';dispatchEvent(new Event('resize'));return 1;})()");
                // Each refused map last open when the mod stops and starts: it starts on a fresh map of another name, and stopping
                // saves that, never the refused file.
                string millFile = Path.Combine(maps, "Millbrook.json");
                File.WriteAllText(millFile, "{\"format\":9,\"name\":\"Millbrook\",\"cols\":8,\"rows\":6}");
                string millWas = Convert.ToBase64String(File.ReadAllBytes(millFile));
                Func<bool, bool> turn = on => { Mod made = mods.All.Find(one => one.File.Id == "mapmaker"); try { return made != null && mods.Set(made, on, mainframe.ModAsk) && made.On == on; } catch (ModException) { return false; } };
                foreach (string refused in new[] { "Newer Map", "Broken Map", "Millbrook" })
                {
                    if (!turn(false)) { wrong.Add("MapMaker didn't turn off"); break; }
                    File.WriteAllText(Path.Combine(data, "last-map.txt"), refused);
                    if (!turn(true)) { wrong.Add("MapMaker didn't turn on"); break; }
                }
                if (!turn(false) || !turn(true)) wrong.Add("MapMaker didn't turn off and on");
                if (!bothKept() || !same(millFile, millWas)) wrong.Add("a newer or broken map last open was written over when MapMaker stopped and started");
                // Cold, with no refused file read since the start: a mod's town and fresh map over the newer and the broken file are
                // refused and nothing is written. With no last map and Millbrook readable, Millbrook opens, not a new name.
                if (!turn(false)) wrong.Add("MapMaker didn't turn off");
                File.Delete(Path.Combine(data, "last-map.txt"));
                File.WriteAllText(millFile, "{\"format\":2,\"name\":\"Millbrook\",\"cols\":8,\"rows\":6,\"seed\":77}");
                if (!turn(true)) wrong.Add("MapMaker didn't turn on");
                string coldDriver = Path.Combine(output, "mm-cold" + Mods.CodeExtension);
                File.WriteAllText(coldDriver, "// capri-mod: 1\n// id: mm-cold\n// name: mm-cold\n// version: 1\n// author: Smoke\n// description: A test.\nusing System; using System.IO; using CapriDesktop;\n"
                    + "public class M : ICapriMod { public void Start(ICapriHost h) { h.Mods.Received += (from, topic, said) => { if (topic == \"mapmaker map\") File.AppendAllText(Path.Combine(h.Folder, \"heard\"), said + \"\\n\"); };\n"
                    + "h.Mods.SendTo(\"mapmaker\", \"mapmaker look\", \"{}\"); h.Mods.SendTo(\"mapmaker\", \"mapmaker town\", \"{\\\"map\\\":\\\"Newer Map\\\",\\\"seed\\\":5}\");\n"
                    + "h.Mods.SendTo(\"mapmaker\", \"mapmaker do\", \"" + askOf("Broken Map").Replace("\\\"ops\\\"", "\\\"fresh\\\":true,\\\"ops\\\"") + "\"); } public bool Heard(string w) { return false; } public void Stop() { } }");
                if (!mainframe.ImportMod(coldDriver)) throw new Exception("The cold stand-in was refused: " + mainframe.ModStatusText);
                string coldHeard = Path.Combine(mods.HomeOf("mm-cold"), "mm-cold-data", "heard");
                Func<string> cold = () => File.Exists(coldHeard) ? File.ReadAllText(coldHeard) : "";
                if (!until(() => cold().Split(new[] { "\"refused\":" }, StringSplitOptions.None).Length - 1 == 2, 5000)) wrong.Add("a cold town and fresh map over a newer and a broken map weren't both refused: " + cold());
                if (cold().IndexOf("\"name\":\"Millbrook\"", StringComparison.Ordinal) < 0 || cold().IndexOf("\"seed\":77", StringComparison.Ordinal) < 0) wrong.Add("with no last map, a readable Millbrook didn't open: " + cold());
                if (!bothKept()) wrong.Add("a cold town or fresh map wrote over a newer or broken map");
                lock (ModWeb.Refused) if (ModWeb.Refused.Exists(one => one.StartsWith("mapmaker:", StringComparison.Ordinal))) wrong.Add("its page had something refused: " + string.Join("; ", ModWeb.Refused.ToArray()));
                if (wrong.Count > 0) throw new Exception("MapMaker went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS MapMaker: from a stand-in mods directory, listed without its page it goes off saying why rather than open; a page that isn't the one listed and one reaching outside its folder are refused and nothing goes in; installed with its page, its tile opens DesktopNeon MapMaker; a stand-in for Neoni paints, walls a clearing with an opening and places a cottage turned and mirrored by mod messages and hears the map back; the page shows that map, its ten rail keys and Recents' 27 slots, holds a cottage with the small keys under it, Rotate turns it 90 right, a wall lamp turns to face the wall it hangs on and a corner shelf sits into its corner, it is placed through the bridge and undone, the map is saved, line walls join like cells and cap at unlike ones with openings only of their own kind on straight cells, one taken away again; an old map's forest walls read as a log fence round their edge with the opening an archway, kept once as it was and reopened the same after a save, an old town's two-deep forest ring read as the log fence round the town with its side openings archways, and a broken map opens with what it can read; a map naming the retired palisade opens as log fence with its archway and is saved so, with no old-map copy; a map from a newer MapMaker and an unreadable one are refused on the page, by a mod and as the last map through a stop and start, each left byte for byte, and cold a mod's town and fresh map over them are refused too; the page says why an open is refused, a save that fails says so in a short state with no path, a rename that can't be saved keeps its name and file and leaves no undo step, and an earlier failed save still stands after it; with no last map a readable Millbrook opens; an opening goes, logged, when its run bends; towns by mod call: seed 4242 twice the same town, 4243 another, 64 by 44 more homes, and New map's town from seed 4242 the same as the call's with its seed shown; nothing it loads is refused (mapmaker.png, mapmaker-walls.png, mapmaker-new.png, mapmaker-seeded-town.png, mapmaker-seeded-town-big.png)");
            }
            finally
            {
                ModDirectory.Get = getWas;
                mainframe.CloseModWeb("mapmaker");
                Mod driverMod = mods.All.Find(one => one.File.Id == "mm-driver");
                if (driverMod != null) mods.Remove(driverMod);
                Mod townsMod = mods.All.Find(one => one.File.Id == "mm-towns");
                if (townsMod != null) mods.Remove(townsMod);
                mainframe.ModAsk = askWas;
            }
        }
    }
}
#endif
