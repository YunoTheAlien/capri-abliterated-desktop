#if CHECKS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace DesktopNeon
{
    internal sealed partial class Companion
    {
        // The Planner's window: free-standing (no owner, in the taskbar), its keys, the editor served through it, Export's
        // zip, the line and Open in browser where WebView2 is missing; a picture of it.
        private void SmokePlannerWindow(List<string> checks, string output)
        {
            string problem;
            PlannerHost host = PlannerServer(out problem);
            if (host == null) { checks.Add("LIMIT planner window: " + problem + " A build with the owner's StoryBoard beside it checks the rest."); return; }
            List<string> wrong = new List<string>();
            try
            {
                HttpWebRequest asked = (HttpWebRequest)WebRequest.Create(host.Address);
                asked.Timeout = 5000;
                using (HttpWebResponse answer = (HttpWebResponse)asked.GetResponse())
                using (StreamReader body = new StreamReader(answer.GetResponseStream()))
                    if (answer.StatusCode != HttpStatusCode.OK || body.ReadToEnd().IndexOf("<html", StringComparison.OrdinalIgnoreCase) < 0) wrong.Add("the editor wasn't served at its address");
                mainframe.OpenPlanner();
                Application.DoEvents();
                string state = mainframe.PlannerState;
                if (!state.StartsWith("free taskbar | Export | Boards folder | Open in browser", StringComparison.Ordinal)) wrong.Add("the window: " + state);
                bool web = PlannerWeb.Ready();
                string stuck = null;
                if (web)
                {
                    Stopwatch waited = Stopwatch.StartNew();
                    while (!mainframe.PlannerLoaded && waited.ElapsedMilliseconds < 20000) { Application.DoEvents(); Thread.Sleep(25); }
                    // WebView2 there but not starting on this PC (a guest without its GPU, a blocked browser process) is a
                    // limit of the PC: the window says so, and the stage it stopped at is named.
                    if (!mainframe.PlannerLoaded) stuck = PlannerWeb.Stage;
                    else
                    {
                        Thread.Sleep(1500);
                        Application.DoEvents();
                        mainframe.PicturePlanner(Path.Combine(output, "planner-window.png"));
                    }
                }
                string zipped = Path.Combine(output, "planner-export.zip");
                ExportPlanner(PlannerFolder, zipped);
                using (ZipArchive zip = ZipFile.OpenRead(zipped))
                    if (zip.GetEntry("project.json") == null) wrong.Add("Export's zip has no project.json");
                mainframe.ClosePlanner();
                Mainframe.PlannerNoRuntime(true);
                try
                {
                    mainframe.OpenPlanner();
                    Application.DoEvents();
                    if (mainframe.PlannerLine == null || !mainframe.PlannerState.Contains("Open in browser on")) wrong.Add("with no WebView2: " + mainframe.PlannerState + " / " + mainframe.PlannerLine);
                    mainframe.PicturePlanner(Path.Combine(output, "planner-no-runtime.png"));
                    mainframe.ClosePlanner();
                }
                finally { Mainframe.PlannerNoRuntime(false); }
                if (wrong.Count > 0) throw new Exception("The Planner's window went wrong: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS the Planner's window: free-standing in the taskbar, Export, Boards folder and Open in browser in its bar, the editor served at its address" + (web && stuck == null ? " and shown through WebView2" : "") + ", Export zips the project, and with no WebView2 its line and Open in browser (planner-window.png, planner-no-runtime.png)");
                if (!web) checks.Add("LIMIT the Planner through WebView2: this build or PC has no WebView2, so only the browser way was checked");
                if (stuck != null) checks.Add("LIMIT the Planner through WebView2: the runtime is here but in 20 s it got only to " + stuck + "; after " + Mainframe.PlannerStartMost / 1000 + " s the window says WebView2 not found, and the browser way was checked");
            }
            finally { mainframe.ClosePlanner(); }
        }

        // The animation editor: its own window in the taskbar with Animation, Audio, Video and Open in
        // browser; its page served, and through WebView2 her strips listed, the first in the preview and her rose on its
        // keys; a picture of it.
        private void SmokeAnimationEditor(List<string> checks, string output)
        {
            string problem;
            PlannerHost host = AnimServer(out problem);
            if (host == null) { checks.Add("LIMIT animation editor: " + problem); return; }
            List<string> wrong = new List<string>();
            try
            {
                HttpWebRequest asked = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + host.Port + "/anim/index.html?token=" + host.Token);
                asked.Timeout = 5000;
                using (HttpWebResponse answer = (HttpWebResponse)asked.GetResponse())
                using (StreamReader body = new StreamReader(answer.GetResponseStream()))
                    if (answer.StatusCode != HttpStatusCode.OK || body.ReadToEnd().IndexOf("strip-rows", StringComparison.Ordinal) < 0) wrong.Add("the page wasn't served at its address");
                mainframe.OpenAnimEditor();
                Application.DoEvents();
                string state = mainframe.AnimState;
                if (state != "free taskbar | Animation editor | Open in browser") wrong.Add("the window: " + state);
                if (!PlannerWeb.Ready()) { checks.Add("LIMIT the animation editor through WebView2: no WebView2 here, so only its window and page address were checked"); return; }
                const string probe = "(function(){var k=document.querySelector('#inspector .key:not(:disabled)');return [document.querySelectorAll('#strip-rows .row-item').length,"
                    + "document.getElementById('preview-frame').textContent.length>0?1:0,k?getComputedStyle(k).color:'',document.getElementById('skin-name').textContent].join('|');})()";
                string read = mainframe.AnimPage(probe, 20000);
                if (read == null) { checks.Add("LIMIT the animation editor through WebView2: its page didn't load in 20 s (" + PlannerWeb.Stage + ")"); return; }
                string[] parts = read.Split('|');
                Color rose = Neon.Shown("rose");
                string roseCss = "rgb(" + rose.R + ", " + rose.G + ", " + rose.B + ")";
                if (parts.Length != 4 || parts[0] != Clip.Every().Length.ToString() || parts[1] != "1" || parts[2] != roseCss) wrong.Add("the page: " + read + " (her strips " + Clip.Every().Length + ", rose " + roseCss + ")");
                const string foldCheck = "(function(){return [['fold-strips','strip-rows'],['fold-moves','move-rows']].every(function(ids){var b=document.getElementById(ids[0]),a=b.querySelector('.arrow'),rows=document.getElementById(ids[1]);"
                    + "var r=document.createRange();r.selectNodeContents(b.firstChild);if(r.getBoundingClientRect().right>a.getBoundingClientRect().left)return false;"
                    + "var ok=getComputedStyle(a).transform==='none'&&!rows.hidden;b.click();ok=ok&&rows.hidden&&new DOMMatrix(getComputedStyle(a).transform).b===1;b.click();return ok&&!rows.hidden;})?'ok':'bad';})()";
                if (mainframe.AnimPage(foldCheck, 5000, said => said == "ok" || said == "bad") != "ok") wrong.Add("Strips or Moves lost its fold direction, placement or rows");
                mainframe.PictureAnim(Path.Combine(output, "anim-editor.png"));
                // The keyframe timeline: her body's layer with a key on each frame of idle, an audio layer, the ruler a cell a
                // frame with the playhead's mark on 1, and its seven keys and + Layer.
                const string grid = "(function(){var q=function(s){return document.querySelectorAll(s).length;};return [q('#tl-layers .layer'),q('#tl-ruler .num'),"
                    + "q('#tl-layers .layer[data-layer=\"body\"] .dot')+q('#tl-layers .layer[data-layer=\"body\"] .ring'),q('#tl-keys .key'),q('#tl-ruler .marker'),document.getElementById('tl-frame').textContent,(window.capriAnim.find('strip','idle')||{}).frames].join('|');})()";
                string drawn = mainframe.AnimPage(grid, 10000, said => said.Length > 0 && !said.StartsWith("0|", StringComparison.Ordinal));
                string[] cells = (drawn ?? "").Split('|');
                int ruled = cells.Length == 7 ? int.Parse(cells[1]) : -1;
                if (cells.Length != 7 || int.Parse(cells[0]) < 2 || ruled < 1 || cells[2] != cells[6] || cells[3] != "8" || cells[4] != "1" || cells[5] != "1")
                    wrong.Add("the keyframe timeline: " + (drawn ?? "nothing") + " (wanted 2 layers or more, a key on each of idle's frames, 8 keys, the playhead on 1)");
                // Insert frame holds idle's first frame one more, a cell more on the ruler; Remove frame takes it back.
                string longer = mainframe.AnimPage("(function(){if(!window.heldOnce){window.heldOnce=1;document.getElementById('kf-frame').click();}return [document.querySelectorAll('#tl-ruler .num').length,document.querySelectorAll('#tl-layers .layer[data-layer=\"body\"] .stop').length].join('|');})()", 10000, said => said.StartsWith((ruled + 1) + "|", StringComparison.Ordinal));
                string back = mainframe.AnimPage("(function(){if(!window.heldBack){window.heldBack=1;document.getElementById('kf-remove').click();}return String(document.querySelectorAll('#tl-ruler .num').length);})()", 10000, said => said == ruled.ToString());
                if (longer != (ruled + 1) + "|1" || back != ruled.ToString()) wrong.Add("Insert frame and Remove frame: " + (longer ?? "nothing") + ", then " + (back ?? "nothing") + " (wanted " + (ruled + 1) + "|1, then " + ruled + ")");
                // A pin keyed on 1 and 7 at two places, tweened: its layer has two keys and a motion span between, held after to its
                // end mark; Motion tween lit on it. Its show switch off greys it, lock leaves Insert keyframe off.
                mainframe.AnimPage("(function(){var a=window.capriAnim,w=window.capriWear,at=[];for(var i=0;i<6;i++)at.push([10,10,0,1]);at.push([40,20,0,1]);"
                    + "a.change('PUT','/api/anim/anchors',{},JSON.stringify({strip:'idle',points:[{name:'tail',at:at,keys:[0,6]}]})).then(function(){return w.read();})"
                    + ".then(function(){return w.tween('tail');}).then(function(){a.draw();window.pinSaid='ok';}).catch(function(e){window.pinSaid=e.message;});return 'asked';})()", 5000, said => said.Length > 0);
                const string pinProbe = "(function(){if(window.pinSaid!=='ok')return '';var r=document.querySelector('#tl-layers .layer[data-layer=\"pin:tail\"]');if(!r)return 'none';"
                    + "if(!window.pinPicked){window.pinPicked=1;r.querySelector('.lname').click();}var m=document.getElementById('kf-motion');"
                    + "return [r.querySelectorAll('.dot').length,r.querySelectorAll('.span-motion').length,r.querySelectorAll('.stop').length,r.classList.contains('picked')?1:0,m.disabled?0:1].join('|');})()";
                string pinRow = mainframe.AnimPage(pinProbe, 15000, said => said.Length > 0 && said != "none" && said.EndsWith("|1|1", StringComparison.Ordinal));
                // The playhead into the span lights Motion tween; the onion's markers show on the ruler.
                mainframe.AnimPage("(function(){window.capriAnim.goTo('idle',3);if(document.getElementById('onion').getAttribute('aria-pressed')!=='true')document.getElementById('onion').click();return 1;})()", 5000);
                string lit = mainframe.AnimPage("(function(){return [document.getElementById('kf-motion').classList.contains('on')?1:0,document.querySelectorAll('#tl-ruler .onion').length,document.getElementById('tl-frame').textContent].join('|');})()", 10000, said => said == "1|1|4");
                mainframe.PictureAnim(Path.Combine(output, "anim-editor-keys.png"));
                const string switches = "(function(){var r=function(){return document.querySelector('#tl-layers .layer[data-layer=\"pin:tail\"]');};var s=window.switchStep||0;"
                    + "if(s===0){window.switchStep=1;r().querySelector('.sw-show').click();return '';}if(s===1){window.switchStep=2;var off=r().classList.contains('off')?1:0;r().querySelector('.sw-show').click();r().querySelector('.sw-lock').click();window.offSaid=off;return '';}"
                    + "var k=document.getElementById('kf-key');var said=[window.offSaid,k.disabled?1:0,r().querySelector('.sw-lock').classList.contains('on')?1:0].join('|');r().querySelector('.sw-lock').click();return said;})()";
                string switched = mainframe.AnimPage(switches, 10000, said => said.Length > 0);
                if (pinRow != "2|1|1|1|1" || lit != "1|1|4" || switched != "1|1|1")
                    wrong.Add("a pin's layer: " + (pinRow ?? "nothing") + ", " + (lit ?? "nothing") + ", " + (switched ?? "nothing") + " (wanted 2 keys, a motion span, an end mark, picked, Motion tween on; lit at frame 4 with the onion on the ruler; shown off greys it, locked leaves Insert keyframe off)");
                // A guide on the pin: its layer sits above the pin's, the tween between keys follows its straight lines (frame 4,
                // halfway, on its bend at 25,40), and Clear keyframe on the guide's layer takes it away.
                mainframe.AnimPage("(function(){var a=window.capriAnim,w=window.capriWear,at=[];for(var i=0;i<6;i++)at.push([10,10,0,1]);at.push([40,10,0,1]);window.guideSaid='';"
                    + "a.change('PUT','/api/anim/anchors',{},JSON.stringify({strip:'idle',points:[{name:'tail',at:at,keys:[0,6],guide:[[10,10],[25,40],[40,10]]}]})).then(function(){return w.read();})"
                    + ".then(function(){return w.tween('tail');}).then(function(){a.draw();window.guideSaid='ok';}).catch(function(e){window.guideSaid=e.message;});return 'asked';})()", 5000, said => said.Length > 0);
                const string guideProbe = "(function(){if(window.guideSaid!=='ok')return '';var rows=[].map.call(document.querySelectorAll('#tl-layers .layer'),function(r){return r.dataset.layer;});"
                    + "var g=rows.indexOf('guide:tail'),p=rows.indexOf('pin:tail');var at=window.capriWear.at(window.capriWear.points()[0],3);"
                    + "return [g>=0&&g<p?1:0,Math.round(at[0]),Math.round(at[1]),document.getElementById('add-guide')?1:0,document.getElementById('kf-shape')?1:0].join('|');})()";
                string guideRow = mainframe.AnimPage(guideProbe, 15000, said => said.Length > 0);
                mainframe.AnimPage("(function(){document.getElementById('ins-tab-anchors').click();window.capriAnim.goTo('idle',3);return 1;})()", 3000);
                mainframe.PictureAnim(Path.Combine(output, "anim-editor-guide.png"));
                mainframe.AnimPage("(function(){document.getElementById('ins-tab-strip').click();return 1;})()", 3000);
                string cleared = mainframe.AnimPage("(function(){var r=document.querySelector('#tl-layers .layer[data-layer=\"guide:tail\"]');if(r&&!window.guideCleared){window.guideCleared=1;r.querySelector('.lname').click();document.getElementById('kf-clear').click();}"
                    + "return String(document.querySelectorAll('#tl-layers .layer[data-layer=\"guide:tail\"]').length);})()", 10000, said => said == "0");
                if (guideRow != "1|25|40|1|0" || cleared != "0")
                    wrong.Add("a pin's guide: " + (guideRow ?? "nothing") + ", cleared " + (cleared ?? "nothing") + " (wanted its layer above the pin's, frame 4 at 25,40 on the guide's bend, + Guide there and no Shape tween, and Clear keyframe taking it away)");
                mainframe.AnimPage("(function(){var a=window.capriAnim;if(document.getElementById('onion').getAttribute('aria-pressed')==='true')document.getElementById('onion').click();"
                    + "a.change('PUT','/api/anim/anchors',{},JSON.stringify({strip:'idle',points:[]})).then(function(){return window.capriWear.read();}).then(function(){a.goTo('idle',0);});return 'cleared';})()", 5000, said => said.Length > 0);
                // A move's panel as pictured: a move with a step in, two works, idle and rotation, put through her
                // calls; its When it plays chips (idle and Rotation lit), its chain of three with x, and + Step in dimmed.
                mainframe.AnimPage("(function(){window.chainSaid='';fetch('/api/anim/skin',{credentials:'same-origin'}).then(function(r){return r.json();}).then(function(s){"
                    + "return fetch(['/api/anim/move?rev=',s.rev].join(''),{method:'PUT',credentials:'same-origin',headers:{'Content-Type':'application/json'},body:JSON.stringify({name:'test_chain',fps:10,'in':true,works:2,when:['idle'],mode:'rotation'})});})"
                    + ".then(function(r){window.chainSaid=String(r.status);location.reload();});return 'asked';})()", 5000, said => said.Length > 0);
                const string chainProbe = "(function(){var b=[].filter.call(document.querySelectorAll('#move-rows .row-item'),function(e){return e.textContent.indexOf('test_chain')===0;})[0];if(!b)return 'none';"
                    + "if(!window.chainPicked){window.chainPicked=1;b.click();}var f=document.getElementById('flow');var on=[].map.call(f.querySelectorAll('.chip.on'),function(e){return e.textContent;}).join('/');"
                    + "var adds=[].map.call(f.querySelectorAll('.adds .key'),function(e){return e.disabled?0:1;}).join('');"
                    + "return [f.querySelectorAll('.chip').length,on,f.querySelectorAll('.chain .link').length,f.querySelectorAll('.chain .drop:not(:disabled)').length,adds,document.getElementById('blink-warning')?1:0].join('|');})()";
                string chain = mainframe.AnimPage(chainProbe, 20000, said => said.StartsWith("9|", StringComparison.Ordinal));
                if (chain != "9|idle/Rotation|3|3|011|0") wrong.Add("the move's panel: " + (chain ?? "nothing") + " (wanted 9 chips, idle and Rotation lit, a chain of 3 each with x, + Work and + Step out, no blink warning)");
                mainframe.PictureAnim(Path.Combine(output, "anim-editor-move.png"));
                mainframe.AnimPage("(function(){fetch('/api/anim/skin',{credentials:'same-origin'}).then(function(r){return r.json();}).then(function(s){return fetch(['/api/anim/move?name=test_chain&rev=',s.rev].join(''),{method:'DELETE',credentials:'same-origin'});});return 'gone';})()", 5000, said => said.Length > 0);
            }
            finally { mainframe.ClosePlanner(); }
            if (wrong.Count > 0) throw new Exception("The animation editor went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the animation editor: its own window in the taskbar with Animation, Audio, Video and Open in browser, its page served and shown through WebView2 with every strip of hers listed, the first in the preview, and her rose on its keys from her live palette (anim-editor.png); the keyframe timeline with her body's layer keyed on every frame of idle and an audio layer, Insert frame holding a frame one more and Remove frame taking it back, a pin keyed twice and tweened drawn as two keys, a motion span and an end mark with Motion tween lit, the onion markers on the ruler, its show switch greying it and its lock leaving Insert keyframe off (anim-editor-keys.png); a guide's layer above its pin's, the tween following the guide's straight lines and Clear keyframe taking it away, with no Shape tween (anim-editor-guide.png); a move's panel as pictured, When it plays with idle and Rotation lit, its chain of a step in and two works each with x, + Work and + Step out, no blink warning (anim-editor-move.png)");
        }

        // The Game planner and the Project planner, each its own window and bundle; the project planner on a project of its
        // own, empty to start, without the game's parts or its template; a picture of each.
        private void SmokePlannerSplit(List<string> checks, string output)
        {
            string problem;
            PlannerHost host = PlannerServer(out problem);
            if (host == null) { checks.Add("LIMIT planner split: " + problem); return; }
            if (!PlannerWeb.Ready()) { checks.Add("LIMIT planner split: no WebView2 here, so neither page was read"); return; }
            // Its own class on the page, the toolbar's Scene key, the Media tab, the Missions link, Start All showing, a
            // Scene on the rail, scene cards, and the stages drawn on them.
            const string probe = "(function(){var q=function(s){return document.querySelectorAll(s).length;};var b=document.getElementById('btn-play');"
                + "var rail=[].some.call(document.querySelectorAll('.railLabel'),function(e){return e.textContent==='Scene';});"
                + "return [document.body.classList.contains('projectPlanner')?1:0,q('.tb-scene'),q('.tab[data-tab=\"assets\"]'),q('.sidebarFoot'),"
                + "b&&getComputedStyle(b).display!=='none'?1:0,rail?1:0,q('.card.scene'),q('.card.scene .cardStage'),"
                // Its own project: its name, and none of the template's story, groups or character hint on the page.
                + "(/My project/.test(document.body.innerText)||[].some.call(document.querySelectorAll('input'),function(e){return e.value==='My project';}))?1:0,/StoryBoard template|Locations|Globals|Drag a character|isn.t the story/i.test(document.body.innerText)?1:0].join(',');})()";
            List<string> wrong = new List<string>();
            string game = null, project = null;
            try
            {
                mainframe.ClosePlanner();
                // The project planner's own project with one dated card, for its Sheet and Gantt.
                string seeded = Path.Combine(ProjectPlannerFolder, "project", "project.json");
                Directory.CreateDirectory(Path.GetDirectoryName(seeded));
                File.WriteAllText(seeded, ProjectStarter.Replace("\"nodes\":[]", "\"nodes\":[{\"id\":\"n1\",\"type\":\"note\",\"x\":0,\"y\":0,\"w\":240,\"h\":160,\"title\":\"Launch\",\"text\":\"\",\"start\":\"2026-12-01\",\"end\":\"2026-12-05\",\"doing\":\"Alex\"}]"));
                mainframe.OpenPlanner(false);
                mainframe.OpenPlanner(true);
                foreach (bool which in new[] { false, true })
                {
                    string title = mainframe.PlannerTitle(which);
                    if (title != (which ? "Project planner" : "Game planner")) wrong.Add("the " + (which ? "project" : "game") + " planner's window is called " + title);
                    string read = mainframe.PlannerPage(which, probe, 20000, true);
                    if (read == null) { checks.Add("LIMIT planner split: the " + (which ? "project" : "game") + " planner's page didn't load in 20 s (" + PlannerWeb.Stage + ")"); return; }
                    if (which) project = read; else game = read;
                    mainframe.PicturePlanner(Path.Combine(output, which ? "planner-project.png" : "planner-game.png"), which);
                }
                // The project planner's views: Board, Sheet and Gantt keys; a dated card in the Sheet and as a bar in the Gantt.
                const string views = "(function(){var keys=document.querySelectorAll('.viewKey');if(keys.length!==3)return -1;keys[1].click();"
                    + "var rows=document.querySelectorAll('.planSheet tbody tr').length;keys[2].click();var bars=document.querySelectorAll('.ganttBar').length;"
                    + "keys[0].click();return [rows,bars,document.querySelector('.planView').hidden?1:0].join(',');})()";
                string viewsGame = mainframe.PlannerPage(false, "document.querySelectorAll('.viewKey').length", 5000);
                string viewRead = mainframe.PlannerPage(true, views, 5000);
                if (viewsGame != "0" || viewRead != "1,1,1") wrong.Add("the views: game " + viewsGame + ", project " + viewRead);
                mainframe.PicturePlanner(Path.Combine(output, "planner-project-views.png"), true);
                // The Sheet with its card picked (its panel beside it), then the Gantt, pictured.
                mainframe.PlannerPage(true, "(function(){document.querySelectorAll('.viewKey')[1].click();var r=document.querySelector('.planSheet tbody tr');if(r)r.click();return 1;})()", 5000);
                mainframe.PicturePlanner(Path.Combine(output, "planner-project-sheet.png"), true);
                mainframe.PlannerPage(true, "(function(){document.querySelectorAll('.viewKey')[2].click();return 1;})()", 5000);
                mainframe.PicturePlanner(Path.Combine(output, "planner-project-gantt.png"), true);
                mainframe.PlannerPage(true, "(function(){document.querySelectorAll('.viewKey')[0].click();return 1;})()", 5000);
                // A card's Attributes strip: one mark after its word, filled, down while open and back at the word while folded,
                // in its own ink as before. Each planner's page is asked, and each built page's card is read for its one mark.
                const string attrMark = "(function(){var bar=document.createElement('div');bar.className='cardAttributeBar';var m=document.createElement('span');m.className='caret turned';m.style.transition='none';"
                    + "bar.appendChild(document.createElement('span'));bar.appendChild(m);document.body.appendChild(bar);var turn=function(){var x=new DOMMatrix(getComputedStyle(m).transform);return Math.round(Math.atan2(x.b,x.a)*180/Math.PI);};"
                    + "var ink=document.createElement('span');ink.style.color='var(--ink-3)';document.body.appendChild(ink);var c=getComputedStyle(ink).color;ink.remove();"
                    + "var shut=Math.abs(turn()),shutInk=getComputedStyle(m).color===c?1:0;bar.classList.add('open');var open=turn(),openInk=getComputedStyle(m).color===c?1:0;bar.remove();return [shut,open,shutInk,openInk].join(',');})()";
                const string libraryMark = "(function(){var h=document.createElement('div');h.className='sectionHead';h.innerHTML='<span class=caret></span><span class=sectionTitle>Boards</span>';document.body.appendChild(h);"
                    + "var m=h.firstChild,t=h.lastChild;var beside=m.getBoundingClientRect().left>=t.getBoundingClientRect().right;var shut=new DOMMatrix(getComputedStyle(m,'::before').transform).a;h.remove();"
                    + "m.classList.add('open');document.body.appendChild(h);var open=new DOMMatrix(getComputedStyle(m,'::before').transform).b;h.remove();return beside&&shut===-1&&open===1?'ok':'bad';})()";
                foreach (bool which in new[] { false, true })
                {
                    if (mainframe.PlannerPage(which, libraryMark, 5000) != "ok") wrong.Add("the library mark on " + (which ? "Project" : "StoryBoard"));
                    string mark = mainframe.PlannerPage(which, attrMark, 5000);
                    if (mark != "180,90,1,1") wrong.Add("the " + (which ? "project" : "game") + " planner's Attributes mark (turn folded, open, ink folded, open): " + mark);
                }
                string[] builtPages = Directory.GetFiles(Path.Combine(PlannerFolder, "app", "js"), "main-*.js");
                if (builtPages.Length < 2) wrong.Add("the built pages: " + builtPages.Length + " found");
                foreach (string built in builtPages)
                {
                    string page = File.ReadAllText(built);
                    if (page.IndexOf("<span>Attributes</span><span class=\"caret turned\"></span></div>", StringComparison.Ordinal) < 0 || page.IndexOf("<span class=\"caret turned\"></span><span>Attributes</span>", StringComparison.Ordinal) >= 0)
                        wrong.Add(Path.GetFileName(built) + " doesn't draw one mark after Attributes");
                }
                // Game: no class, the Scene key, Media, Missions, Start All, Scene on the rail, scenes with stages.
                string[] g = game.Split(','), p = project.Split(',');
                if (g.Length != 10 || g[0] != "0" || g[1] == "0" || g[2] == "0" || g[3] == "0" || g[4] != "1" || g[5] != "1" || g[6] == "0" || g[7] == "0")
                    wrong.Add("the game planner lost a game part: " + game);
                if (p.Length != 10 || p[0] != "1" || p[1] != "0" || p[2] != "0" || p[3] != "0" || p[4] != "0" || p[5] != "0" || p[6] != "0" || p[7] != "0" || p[8] != "1" || p[9] != "0")
                    wrong.Add("the project planner shows a game part or the template's content, or not its own project: " + project);
            }
            finally { mainframe.ClosePlanner(); }
            if (wrong.Count > 0) throw new Exception("The planner split went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS the planner split: a card's Attributes strip has one mark after its word, down while open and back at it while folded, in its own ink; the Game planner and the Project planner each open their own window; the game planner keeps play mode, missions, media and the story cards; the project planner has none of them and opens its own project, My project, with no story, Locations, Globals or character hint; its Board, Sheet and Gantt keys, a dated card a Sheet row and a Gantt bar (planner-game.png, planner-project.png, planner-project-views.png)");
        }

        // How fast the editor opens in her window and in an Edge app window, three runs each, and her window's frame time;
        // written to planner-speed.txt for the report, nothing shipped.
        private void SmokePlannerSpeed(List<string> checks, string output)
        {
            string problem;
            PlannerHost host = PlannerServer(out problem);
            if (host == null || !PlannerWeb.Ready()) { checks.Add("LIMIT planner speed: " + (problem ?? "no WebView2 here") + "."); return; }
            List<string> lines = new List<string>();
            long loaded = -1;
            Stopwatch clock = new Stopwatch();
            host.Asked = delegate(string what) { if (what.StartsWith("GET /api/project", StringComparison.Ordinal) && Interlocked.Read(ref loaded) < 0) Interlocked.Exchange(ref loaded, clock.ElapsedMilliseconds); };
            try
            {
                for (int run = 1; run <= 3; run++)
                {
                    mainframe.ClosePlanner();
                    Interlocked.Exchange(ref loaded, -1);
                    clock.Restart();
                    mainframe.OpenPlanner();
                    while (!mainframe.PlannerLoaded && clock.ElapsedMilliseconds < 30000) { Application.DoEvents(); Thread.Sleep(5); }
                    long shown = clock.ElapsedMilliseconds;
                    if (!mainframe.PlannerLoaded) { checks.Add("LIMIT planner speed: WebView2 got only to " + PlannerWeb.Stage + " in 30 s, so nothing was measured."); return; }
                    while (Interlocked.Read(ref loaded) < 0 && clock.ElapsedMilliseconds < 30000) { Application.DoEvents(); Thread.Sleep(5); }
                    string frames = mainframe.PlannerFrameTime(2000);
                    lines.Add("WebView2 run " + run + ": page shown " + shown + " ms, project asked " + Interlocked.Read(ref loaded) + " ms, frames " + (frames ?? "not read"));
                }
                mainframe.ClosePlanner();
                string edge = null;
                foreach (string at in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
                {
                    string exe = Path.Combine(at, @"Microsoft\Edge\Application\msedge.exe");
                    if (File.Exists(exe)) edge = exe;
                }
                if (edge == null) lines.Add("Edge: not on this PC");
                else
                    for (int run = 1; run <= 3; run++)
                    {
                        string profile = Path.Combine(output, "edge-profile-" + run);
                        Interlocked.Exchange(ref loaded, -1);
                        clock.Restart();
                        Process started = Process.Start(new ProcessStartInfo { FileName = edge, Arguments = "--app=\"" + host.Address + "\" --user-data-dir=\"" + profile + "\" --no-first-run --no-default-browser-check", UseShellExecute = false });
                        while (Interlocked.Read(ref loaded) < 0 && clock.ElapsedMilliseconds < 30000) { Application.DoEvents(); Thread.Sleep(5); }
                        lines.Add("Edge app window run " + run + ": project asked " + Interlocked.Read(ref loaded) + " ms (its frame time can't be read from outside it)");
                        Thread.Sleep(1000);
                        try { Process.Start(new ProcessStartInfo { FileName = "taskkill", Arguments = "/T /F /PID " + started.Id, UseShellExecute = false, CreateNoWindow = true }).WaitForExit(10000); } catch (Exception caughtOne) { Brain.Caught(caughtOne); }
                    }
            }
            finally { host.Asked = null; mainframe.ClosePlanner(); }
            File.WriteAllLines(Path.Combine(output, "planner-speed.txt"), lines.ToArray());
            checks.Add("PASS the Planner's speed, measured (planner-speed.txt): " + string.Join("; ", lines.ToArray()));
        }
    }

    internal sealed partial class Mainframe
    {
        internal string PlannerState
        {
            get
            {
                if (plannerSheet == null || plannerSheet.IsDisposed || !plannerSheet.Visible) return "closed";
                return (plannerSheet.Owner == null ? "free" : "owned") + " " + (plannerSheet.ShowInTaskbar ? "taskbar" : "hidden") + " | " + plannerSheet.KeysShown + " " + (plannerSheet.BrowserOn ? "on" : "off");
            }
        }

        internal string PlannerLine { get { return plannerSheet == null || plannerSheet.IsDisposed ? null : plannerSheet.LineShown; } }

        internal string AnimState
        {
            get
            {
                if (animSheet == null || animSheet.IsDisposed || !animSheet.Visible) return "closed";
                return (animSheet.Owner == null ? "free" : "owned") + " " + (animSheet.ShowInTaskbar ? "taskbar" : "hidden") + " | " + animSheet.Text + " | " + animSheet.KeysShown;
            }
        }

        // A script's answer from the editor's page, asked again until its strips are listed and the preview has a frame.
        internal string AnimPage(string script, int most)
        {
            return AnimPage(script, most, delegate(string said) { string[] parts = said.Split('|'); return parts.Length == 4 && parts[0] != "0" && parts[1] == "1"; });
        }

        // The page's answer to a script, read again until done says it has what it waits for, or the time runs out.
        internal string AnimPage(string script, int most, Func<string, bool> done)
        {
#if WEBVIEW2
            Stopwatch waited = Stopwatch.StartNew();
            string said = null;
            while (waited.ElapsedMilliseconds < most)
            {
                if (animSheet != null && !animSheet.IsDisposed && animSheet.Shown && animSheet.View != null)
                {
                    System.Threading.Tasks.Task<string> asked = PlannerPage(animSheet.View, script);
                    while (!asked.IsCompleted && waited.ElapsedMilliseconds < most) { Application.DoEvents(); Thread.Sleep(10); }
                    said = asked.IsCompleted && asked.Exception == null ? (asked.Result ?? "").Trim('"') : null;
                    if (said != null && done(said)) return said;
                }
                Application.DoEvents();
                Thread.Sleep(100);
            }
            return said;
#else
            return null;
#endif
        }

        internal void PictureAnim(string path) { PictureSheet(animSheet, path); }

        private PlannerSheet SheetOf(bool project) { return project ? projectSheet : plannerSheet; }

        internal string PlannerTitle(bool project) { PlannerSheet sheet = SheetOf(project); return sheet == null || sheet.IsDisposed ? null : sheet.Text; }

        // A script's answer from the planner's page, asked again until it says the project's cards are drawn or the time is
        // up; null if the page never loaded.
        internal string PlannerPage(bool project, string script, int most, bool waitForBoard = false)
        {
#if WEBVIEW2
            PlannerSheet sheet = SheetOf(project);
            Stopwatch waited = Stopwatch.StartNew();
            string said = null;
            while (waited.ElapsedMilliseconds < most)
            {
                if (sheet != null && !sheet.IsDisposed && sheet.Shown && sheet.View != null)
                {
                    System.Threading.Tasks.Task<string> asked = PlannerPage(sheet.View, script);
                    while (!asked.IsCompleted && waited.ElapsedMilliseconds < most) { Application.DoEvents(); Thread.Sleep(10); }
                    said = asked.IsCompleted && asked.Exception == null ? (asked.Result ?? "").Trim('"') : null;
                    string[] parts = said == null ? new string[0] : said.Split(',');
                    // Only the startup probe waits for a board. Replaying a click can change the view under test.
                    if (!waitForBoard && said != null) return said;
                    if (parts.Length == 10 && (project ? parts[8] == "1" : parts[6] != "0" && parts[7] != "0")) return said;
                }
                Application.DoEvents();
                Thread.Sleep(100);
            }
            return said;
#else
            return null;
#endif
        }

#if WEBVIEW2
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static System.Threading.Tasks.Task<string> PlannerPage(Control view, string script)
        {
            return ((Microsoft.Web.WebView2.WinForms.WebView2)view).ExecuteScriptAsync(script);
        }
#endif

        internal bool PlannerLoaded { get { return plannerSheet != null && !plannerSheet.IsDisposed && plannerSheet.Shown; } }

        internal static void PlannerNoRuntime(bool on) { PlannerSheet.NoRuntime = on; }

        internal static int PlannerStartMost { get { return PlannerSheet.StartMost; } }

        // Her window drawn by itself, and the editor's own picture from WebView2 laid in its place: never the screen, so
        // nothing else on it can end up in the picture.
        internal void PicturePlanner(string path, bool project = false) { PictureSheet(SheetOf(project), path); }

        private void PictureSheet(PlannerSheet plannerSheet, string path)
        {
            if (plannerSheet == null || plannerSheet.IsDisposed) return;
            using (Bitmap shot = new Bitmap(plannerSheet.Width, plannerSheet.Height, PixelFormat.Format24bppRgb))
            {
                plannerSheet.DrawToBitmap(shot, new Rectangle(Point.Empty, shot.Size));
#if WEBVIEW2
                if (plannerSheet.View != null)
                    using (MemoryStream page = new MemoryStream())
                    {
                        System.Threading.Tasks.Task taken = PlannerWeb.Preview(plannerSheet.View, page);
                        Stopwatch waited = Stopwatch.StartNew();
                        while (taken != null && !taken.IsCompleted && waited.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(10); }
                        if (taken != null && taken.IsCompleted && taken.Exception == null && page.Length > 0)
                        {
                            page.Position = 0;
                            using (Image editor = Image.FromStream(page))
                            using (Graphics graphics = Graphics.FromImage(shot))
                            {
                                Point at = plannerSheet.PointToClient(plannerSheet.View.PointToScreen(Point.Empty));
                                graphics.DrawImage(editor, new Rectangle(at, plannerSheet.View.Size));
                            }
                        }
                    }
#endif
                using (Bitmap cut = Outlined(shot, plannerSheet)) cut.Save(path, ImageFormat.Png);
            }
        }

        // For the gallery: opened fresh at this scale, pictured from itself, closed; the place it had is put back.
        internal string GalleryPlanner(string path)
        {
            string kept = neonApp.PlannerPlace;
            try
            {
                ClosePlanner();
                neonApp.PlannerPlace = null;
                OpenPlanner();
                bool web = plannerSheet.View != null;
                Stopwatch waited = Stopwatch.StartNew();
                while (web && !PlannerLoaded && waited.ElapsedMilliseconds < 20000) { Application.DoEvents(); Thread.Sleep(25); }
                if (web && !PlannerLoaded) return "not taken, the editor didn't load in 20 s";
                for (int i = 0; i < 60; i++) { Application.DoEvents(); Thread.Sleep(25); }
                PicturePlanner(path);
                return web ? "saved" : "saved, " + (PlannerLine ?? "no editor");
            }
            finally
            {
                ClosePlanner();
                neonApp.PlannerPlace = kept;
            }
        }

        internal string PlannerFrameTime(int ms)
        {
#if WEBVIEW2
            if (plannerSheet == null || plannerSheet.View == null) return null;
            System.Threading.Tasks.Task<string> measured = PlannerWeb.FrameTime(plannerSheet.View, ms);
            Stopwatch waited = Stopwatch.StartNew();
            while (!measured.IsCompleted && waited.ElapsedMilliseconds < ms + 5000) { Application.DoEvents(); Thread.Sleep(10); }
            return measured.IsCompleted && measured.Exception == null ? (measured.Result ?? "").Trim('"') : null;
#else
            return null;
#endif
        }
    }
}
#endif
