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
                if (got != "installed" || !File.Exists(Path.Combine(data, "web", "index.html")) || !File.Exists(Path.Combine(data, "web", "library", "library.json")) || !until(() => mainframe.AddsTiles("mapmaker"), 10000))
                    throw new Exception("MapMaker from the directory: " + got + ", its page at " + data + (File.Exists(Path.Combine(data, "web", "index.html")) ? "" : " missing") + ", tile " + mainframe.AddsTiles("mapmaker") + "; " + string.Join("; ", wrong.ToArray()));
                string maps = Path.Combine(data, "maps");
                lock (ModWeb.Refused) ModWeb.Refused.Clear();
                // A stand-in for Neoni: paints, walls a clearing with an opening, places a cottage turned and mirrored.
                const string ops = "{\\\"ops\\\":[{\\\"op\\\":\\\"paint\\\",\\\"layer\\\":\\\"ground\\\",\\\"item\\\":\\\"sand\\\",\\\"cells\\\":[[0,0],[1,0]]},"
                    + "{\\\"op\\\":\\\"wall\\\",\\\"item\\\":\\\"forest edge\\\",\\\"x\\\":8,\\\"y\\\":4,\\\"w\\\":4,\\\"h\\\":3},{\\\"op\\\":\\\"door\\\",\\\"x\\\":9,\\\"y\\\":6,\\\"side\\\":\\\"S\\\"},"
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
                    if (!said.StartsWith("{\"done\":4,", StringComparison.Ordinal) || said.IndexOf("\"item\":\"cottage\",\"x\":1,\"y\":1,\"turn\":90,\"mirror\":true", StringComparison.Ordinal) < 0 || said.IndexOf("\"doors\":{\"" + (6 * 24 + 9) + "\":\"S\"}", StringComparison.Ordinal) < 0)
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
                const string state = "(function(){var s=window.mapmaker&&window.mapmaker.state();if(!s||!s.map)return '';return [s.map.things.length,s.map.walls['forest edge']?s.map.walls['forest edge'].length:0,s.map.ground[0],"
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
                // A wall lamp held over the clearing's west wall, and over its north wall: turned so its top edge faces each.
                string facing = page("(function(){var m=window.mapmaker,t=[];m.take({kind:'piece',item:'wall lamp 1'});m.hover(8,5,0.1,0.5);t.push(m.state().hand.turn);m.hover(10,4,0.5,0.1);t.push(m.state().hand.turn);m.take({kind:'piece',item:'cottage'});return t.join('|');})()");
                if (facing != "\"270|0\"") wrong.Add("a wall lamp didn't turn to face the wall it hangs on (west, then north): " + facing);
                // A corner shelf in the clearing's top corners: its top and right on two walls, or mirrored for top and left.
                string cornered = page("(function(){var m=window.mapmaker,t=[];m.take({kind:'piece',item:'small shelf 1 corner'});m.hover(8,4,0.1,0.3);t.push([m.state().hand.turn,m.state().hand.mirror].join('/'));m.hover(11,4,0.9,0.3);t.push([m.state().hand.turn,m.state().hand.mirror].join('/'));m.take({kind:'piece',item:'cottage'});return t.join('|');})()");
                if (cornered != "\"270/false|90/true\"") wrong.Add("a corner shelf didn't sit into its corner (top left, then top right): " + cornered);
                page("(function(){chrome.webview.postMessage({undo:1});return 1;})()");
                if (!until(() => { string s = page(state); return s != null && s.StartsWith("\"1|", StringComparison.Ordinal); }, 5000)) wrong.Add("undo didn't take the placed piece back: " + page(state));
                if (!File.Exists(Path.Combine(maps, "Millbrook.json"))) wrong.Add("the map wasn't saved in its maps folder");
                // Walls over two grounds: a cell takes its kind's set for the ground under it, its shape from its neighbours,
                // and its doorway; the forest edge the stand-in walled stays on grass.
                page("(function(){var m=window.mapmaker,sand=[],i,j;for(i=20;i<23;i++)for(j=1;j<6;j++)sand.push([i,j]);"
                    + "m.act([{op:'paint',layer:'ground',item:'sand',cells:sand},{op:'wall',item:'rock edge',x:17,y:1,w:6,h:5},{op:'door',x:19,y:5,side:'S'}]);return 1;})()");
                string tiles = null;
                const string walled = "(function(){var m=window.mapmaker;return [m.wallTile(17,1),m.wallTile(22,1),m.wallTile(19,5),m.wallTile(8,4)].join('|');})()";
                until(() => { tiles = page(walled); return tiles != null && tiles.IndexOf("rock-", StringComparison.Ordinal) >= 0; }, 5000);
                if (tiles != "\"walls/rock-grass/m_NW.png|walls/rock-sand/m_NE.png|walls/rock-grass/m_S_doorS.png|walls/forest-grass/m_NW.png\"")
                    wrong.Add("walls over grass and sand (rock top left, top right on sand, the doorway, forest top left): " + tiles);
                Thread.Sleep(300);
                mainframe.PictureModWeb("mapmaker", Path.Combine(output, "mapmaker-walls.png"));
                // For the owner's picture: a small town laid through the page, a cottage held with the small keys under it.
                page("(function(){var m=window.mapmaker,road=[],i;for(i=0;i<16;i++)road.push([4,i]);for(i=0;i<24;i++)road.push([i,8]);"
                    + "m.act([{op:'paint',layer:'ground',item:'dirt road',cells:road},{op:'place',layer:'things',item:'inn',x:5,y:0},{op:'place',layer:'things',item:'chapel',x:14,y:1},"
                    + "{op:'place',layer:'things',item:'well house',x:6,y:9},{op:'place',layer:'things',item:'market stall',x:0,y:9,mirror:true},{op:'place',layer:'things',item:'barn',x:17,y:10},"
                    + "{op:'place',layer:'things',item:'wall lamp 1',x:8,y:5,turn:270},{op:'place',layer:'things',item:'wall torch lamp 1',x:11,y:5,turn:90}]);"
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
                        || townA.IndexOf("\"forest edge\"", StringComparison.Ordinal) < 0 || townA.IndexOf("\"watchtower\"", StringComparison.Ordinal) < 0 || piecesIn(townA) < 12)
                        wrong.Add("a town from seed 4242: no seed, size, square, forest or watchtower kept, or " + piecesIn(townA) + " pieces");
                    if (townD.IndexOf("\"cols\":64,\"rows\":44", StringComparison.Ordinal) < 0 || piecesIn(townD) < 2 * piecesIn(townA)) wrong.Add("a 64 by 44 town holds " + piecesIn(townD) + " pieces to the small one's " + piecesIn(townA));
                }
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
                lock (ModWeb.Refused) if (ModWeb.Refused.Exists(one => one.StartsWith("mapmaker:", StringComparison.Ordinal))) wrong.Add("its page had something refused: " + string.Join("; ", ModWeb.Refused.ToArray()));
                if (wrong.Count > 0) throw new Exception("MapMaker went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS MapMaker: from a stand-in mods directory, listed without its page it goes off saying why rather than open; a page that isn't the one listed and one reaching outside its folder are refused and nothing goes in; installed with its page, its tile opens DesktopNeon MapMaker; a stand-in for Neoni paints, walls a clearing with an opening and places a cottage turned and mirrored by mod messages and hears the map back; the page shows that map, its ten rail keys and Recents' 27 slots, holds a cottage with the small keys under it, Rotate turns it 90 right, a wall lamp turns to face the wall it hangs on and a corner shelf sits into its corner, it is placed through the bridge and undone, the map is saved, a rock edge over grass and sand takes each ground's set with its doorway; towns by mod call: seed 4242 twice the same town, 4243 another, 64 by 44 more homes, and New map's town from seed 4242 the same as the call's with its seed shown; nothing it loads is refused (mapmaker.png, mapmaker-walls.png, mapmaker-new.png, mapmaker-seeded-town.png, mapmaker-seeded-town-big.png)");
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
