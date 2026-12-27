using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DesktopNeon
{
    // TOOLS, the Mainframe's front page: one section at a time from its dropdown, its tools as square tiles three to a
    // row like a phone's home screen, in the one order Toggles sets; MAIN under them.
    internal sealed partial class Mainframe
    {
        // Her own tools, each a fold in Toggles: its id and full name. The pet game is a mod, switched on Mods.
        internal static readonly string[,] OwnTools =
        {
            { "planner", "Game planner" }, { "circuit", "Circuit designer" }, { "coding", "Coding teacher" }, { "music", "Music" },
            { "chess", "Chess" }, { "connect_four", "Connect four" }, { "tic_tac_toe", "Tic-tac-toe" }, { "rock_paper_scissors", "Rock, paper, scissors" },
            { "toggles", "Toggles" }, { "colours", "Custom colours" }, { "personality", "Personality settings" }, { "security", "Security" }, { "md_editor", "MD editor" },
            { "memory", "Her memory" }, { "growth", "Growth" }, { "modding", "Modding" }, { "streaming", "Streaming" }, { "workspace", "Workspace" },
            { "budget", "Budget" }, { "project_planner", "Project planner" }, { "languages", "Languages" }
        };
        // Her windows as tiles, from OwnTools' "toggles" on: the tile's name, its section and its icon.
        private const int FirstWindow = 8, BudgetTool = 18, ProjectPlannerTool = 19, LearnTool = 20;
        private static readonly string[,] WindowTiles =
        {
            { "Toggles", "capri", "toggles" }, { "Colours", "capri", "colours" }, { "Personality", "capri", "personality" }, { "Security", "capri", "security" },
            { "MD editor", "capri", "md" }, { "Memory", "capri", "memory" }, { "Growth", "capri", "growth" }, { "Modding", "utility", "modding" }, { "Streaming", "utility", "streaming" },
            { "Workspace", "productivity", "workspace" }
        };
        private const int ToolsTop = 58, TileTop = ToolsTop + 72, Tile = 98, TileGap = 17, TileColumns = 3, MostTileRows = 6;
        private readonly List<KeyValuePair<Control, int>> toolLeft = new List<KeyValuePair<Control, int>>();
        private readonly Dictionary<Control, int> toolTop = new Dictionary<Control, int>();
        private Key toolSectionKey, toolBack, toolNext;
        private ContextMenuStrip toolSectionMenu;
        private Label toolPage;
        private readonly ToolTile[] toolTiles = new ToolTile[TileColumns * MostTileRows];
        private int toolFirst;

        // A tool on TOOLS: one of hers or a plug-in. Soon ones show greyed and open nothing yet.
        // Tiles mods added (INeonMainframe.AddTile), by mod id, in that mod's section.
        private readonly Dictionary<string, List<Tool>> modTiles = new Dictionary<string, List<Tool>>();

        // Whether a mod has put tiles of its own in TOOLS.
        internal bool AddsTiles(string id) { List<Tool> tiles; return id != null && modTiles.TryGetValue(id, out tiles) && tiles.Count > 0; }

        internal void AddModTile(string mod, string name, string icon, Action open)
        {
            List<Tool> tiles;
            if (!modTiles.TryGetValue(mod, out tiles)) modTiles[mod] = tiles = new List<Tool>();
            string id = "tile:" + mod + ":" + name.ToLowerInvariant();
            // Published MapMaker packs request the house icon. Keep their existing tile and saved order.
            if (id == "tile:mapmaker:mapmaker" && icon == "house") icon = "mapmaker";
            tiles.RemoveAll(one => one.Id == id);
            tiles.Add(new Tool { Id = id, Short = name, Full = name, Icon = icon, On = delegate { return true; }, Open = open });
            neonApp.SectionsChanged();
            FillTools();
        }

        internal void DropModTiles(string mod)
        {
            if (!modTiles.Remove(mod)) return;
            neonApp.SectionsChanged();
            FillTools();
        }

        // The section a mod's tiles sit in: its own // section:, or Fun.
        private string SectionOfMod(string mod)
        {
            Mod found = neonApp.ModList == null ? null : neonApp.ModList.All.Find(one => one.File.Id == mod);
            string asked = found == null ? null : found.File.Section;
            return string.IsNullOrWhiteSpace(asked) ? "fun" : asked;
        }

        internal sealed class Tool
        {
            internal string Id, Short, Full, Section, Icon;
            internal bool Soon;
            internal Mod Plugin;
            internal Func<bool> On;
            internal Action Open;
        }

        // The starters' tiles from one plug-in list read kept here, as the tiles are filled on every sync of hers: read again
        // after a plug-in write, and kept current off her window by her clock's brain hub look.
        private Mods.StarterTiles startersRead;

        private Mods.StarterTiles Starters
        {
            get
            {
                Mods mods = neonApp.ModList;
                Mods.StarterTiles kept = startersRead;
                if (kept != null && kept.Of == mods && kept.Writes == mods.PluginWrites) return kept;
                // A failed read, or one off her window, is used once and not kept.
                kept = mods.TilesRead();
                if (!kept.Failed && !InvokeRequired) startersRead = kept;
                return kept;
            }
        }

#if CHECKS
        internal Mods.StarterTiles StartersKept { get { return startersRead; } }
        internal int ToolFills;
#endif

        // A read from off her window, kept unless a plug-in was written since; the tiles are filled again when it differs.
        internal void StartersLooked(Mods.StarterTiles read)
        {
            Mods.StarterTiles kept = startersRead;
            if (read == null || read.Failed || read.Of != neonApp.ModList || read.Writes != read.Of.PluginWrites) return;
            startersRead = read;
            if (kept == null || kept.Of != read.Of || kept.Planner != read.Planner || kept.Budget != read.Budget || kept.Learn != read.Learn || kept.Hub != read.Hub) FillTools();
        }

        // Every tool in the one order dragging sets: the order saved, then any new one last.
        internal List<Tool> Tools()
        {
            List<Tool> all = new List<Tool>();
            // The Planner is a plug-in: its tile shows while its plug-in is on.
            all.Add(new Tool { Id = "planner", Short = "Game planner", Full = OwnTools[0, 1], Section = "productivity", Icon = "planner", On = delegate { return neonApp.ToolOn("planner") && Starters.Planner; }, Open = delegate { OpenPlanner(false); } });
            all.Add(new Tool
            {
                Id = "project_planner", Short = "Project planner", Full = OwnTools[ProjectPlannerTool, 1], Section = "productivity", Icon = "project_planner",
                On = delegate { return neonApp.ToolOn("project_planner") && Starters.Planner; }, Open = delegate { OpenPlanner(true); }
            });
            all.Add(new Tool { Id = "budget", Short = "Budget", Full = OwnTools[BudgetTool, 1], Section = "productivity", Icon = "budget", On = delegate { return neonApp.ToolOn("budget") && Starters.Budget; }, Open = delegate { OpenBudget(); } });
            all.Add(new Tool { Id = "languages", Short = "Languages", Full = OwnTools[LearnTool, 1], Section = "learning", Icon = "languages", On = delegate { return neonApp.ToolOn("languages") && Starters.Learn; }, Open = delegate { OpenLearn(); } });
            List<Tool> circuits;
            Tool designer = modTiles.TryGetValue("circuit-designer", out circuits) ? circuits.Find(t => t.Id == "tile:circuit-designer:circuit designer") : null;
            all.Add(new Tool { Id = "circuit", Short = "Circuit designer", Full = OwnTools[1, 1], Section = "learning", Icon = "chip", Soon = designer == null, Open = designer == null ? null : designer.Open, On = delegate { return neonApp.ToolOn("circuit"); } });
            all.Add(new Tool { Id = "coding", Short = "Coding teacher", Full = OwnTools[2, 1], Section = "learning", Icon = "code", Soon = true, On = delegate { return neonApp.ToolOn("coding"); } });
            // Fun: the pet game's window while its mod runs, then what her Play menu opens.
            all.Add(new Tool
            {
                Id = "pet", Short = "Tamagotchi", Full = "Tamagotchi", Section = neonApp.ModList != null && neonApp.ModList.PetId != null ? SectionOfMod(neonApp.ModList.PetId) : "fun", Icon = "pet",
                On = delegate { return neonApp.ModList != null && neonApp.ModList.PetId != null; }, Open = delegate { if (neonApp.ModList.PetId != null) ShowPetMode(true); }
            });
            all.Add(new Tool { Id = "music", Short = "Music", Full = OwnTools[3, 1], Section = "fun", Icon = "music", On = delegate { return neonApp.ToolOn("music"); }, Open = delegate { neonApp.PlayMyMusic(); } });
            string[] boards = { "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors" };
            for (int i = 0; i < boards.Length; i++)
            {
                string board = boards[i];
                all.Add(new Tool { Id = board, Short = OwnTools[4 + i, 1], Full = OwnTools[4 + i, 1], Section = "fun", Icon = board, On = delegate { return neonApp.ToolOn(board); }, Open = delegate { neonApp.PlayMini(board); } });
            }
            // Her windows: Memory opens on Her memory and Modding on Make a mod, the first part of each.
            Action[] opens =
            {
                delegate { OpenToggles(); }, delegate { OpenColours(); }, delegate { OpenPersonalitySettings(); }, delegate { OpenSecurity(); },
                delegate { EditNotes(false); }, delegate { OpenMemory(); }, delegate { OpenGrowth(); }, delegate { MakeMod(); }, delegate { neonApp.OpenStreamingWindow(); },
                delegate { neonApp.OpenWorkspace(); }
            };
            for (int i = 0; i < opens.Length; i++)
            {
                string id = OwnTools[FirstWindow + i, 0];
                all.Add(new Tool { Id = id, Short = WindowTiles[i, 0], Full = OwnTools[FirstWindow + i, 1], Section = WindowTiles[i, 1], Icon = WindowTiles[i, 2], On = delegate { return neonApp.ToolOn(id); }, Open = opens[i] });
            }
            // The brain hub, first in Homelab while its plug-in is on.
            all.Add(new Tool { Id = "brainhub", Short = "Brain hub", Full = "Brain hub", Section = "homelab", Icon = "plugin", On = delegate { return Starters.Hub; }, Open = delegate { neonApp.OpenBrainHub(); } });
            // Cognition engine' plug-in is a setting of hers, switched in Toggles, not a tool; a plug-in naming no
            // section of hers shows in none, Email in Productivity.
            foreach (Mod mod in neonApp.ModList == null ? new List<Mod>() : neonApp.ModList.All)
            {
                if (mod.Plugin == null || mod.Plugin.Id == Keyless.PluginId || mod.Plugin.Id == Mods.PlannerStarter || mod.Plugin.Id == Mods.BudgetStarter || mod.Plugin.Id == Mods.HubStarter) continue;
                Mod each = mod;
                bool mail = Array.Exists(mod.Plugin.Servers, server => server.BuiltIn == "mail");
                all.Add(new Tool
                {
                    Id = "plugin:" + mod.Plugin.Id, Short = mod.Plugin.Name, Full = mod.Plugin.Name, Section = string.IsNullOrWhiteSpace(mod.Plugin.Section) && mail ? "productivity" : mod.Plugin.Section, Plugin = mod,
                    Icon = mail ? "mail" : "plugin",
                    On = delegate { return each.On; }, Open = delegate { OpenCogFor(each); }
                });
            }
            // Hide the default app shortcut when a mod already supplies its own tool tiles.
            foreach (Mod mod in neonApp.ModList == null ? new List<Mod>() : neonApp.ModList.All)
            {
                if (!mod.Code || !mod.File.App || mod.Plugin != null || Array.IndexOf(mod.File.Permissions, "pet") >= 0) continue;
                Mod each = mod;
                string id = mod.File.Id;
                all.Add(new Tool
                {
                    Id = "mod:" + id, Short = mod.File.Name ?? id, Full = mod.File.Name ?? id, Section = mod.File.Section, Icon = id == "mapmaker" ? "mapmaker" : "plugin",
                    On = delegate { return each.On && !AddsTiles(id); },
                    Open = delegate
                    {
                        List<Tool> own;
                        if (neonApp.HasModOptions(id)) OpenModOptions(id);
                        else if (modTiles.TryGetValue(id, out own) && own.Count > 0 && own[0].Open != null) own[0].Open();
                        else OpenCogFor(each);
                    }
                });
            }
            foreach (KeyValuePair<string, List<Tool>> mod in modTiles)
                foreach (Tool tile in mod.Value)
                {
                    if (tile == designer) continue;
                    tile.Section = SectionOfMod(mod.Key);
                    all.Add(tile);
                }
#if CHECKS
            all.AddRange(ExtraTools);
#endif
            List<string> order = neonApp.ToolOrder;
            Dictionary<Tool, int> registration = new Dictionary<Tool, int>();
            for (int i = 0; i < all.Count; i++) registration[all[i]] = i;
            all.Sort(delegate(Tool x, Tool y)
            {
                long a = OrderAt(order, x.Id), b = OrderAt(order, y.Id);
                return a != b ? a.CompareTo(b) : registration[x].CompareTo(registration[y]);
            });
            return all;
        }

        // Where a tool sits in the order dragging saved; one not in it goes last, except the project planner, new beside an
        // order saved before it, which goes after the game planner, and Neoni House, which takes the place of her old tile.
        internal static long OrderAt(List<string> order, string id)
        {
            int at = order.IndexOf(id);
            if (at < 0 && id == "project_planner" && order.IndexOf("planner") >= 0) return order.IndexOf("planner") * 2L + 1;
            if (at < 0 && id == "tile:neoni:neoni house")
                foreach (string was in new[] { "tile:neoni:neoni", "tile:neoni-house:house desk" })
                    if (order.Contains(was)) return order.IndexOf(was) * 2L;
            if (at >= 0) return at * 2L;
            return Array.IndexOf(Boards, id) >= 0 ? long.MaxValue : long.MaxValue - 1;
        }

        // Her four boards sit after every mod's tile in Fun until dragged.
        private static readonly string[] Boards = { "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors" };

        // The section showing, by id: the one picked last, else their first.
        private string Showing()
        {
            string id = neonApp.SectionId(neonApp.ToolSection);
            if (id != null && (id != Companion.Uncategorised || ToolsAt(Tools(), id).Count > 0)) return id;
            List<KeyValuePair<string, string>> sections = neonApp.Sections;
            return sections.Count > 0 ? sections[0].Key : Companion.Uncategorised;
        }

        // Every tool that sits in a section, on or off.
        private List<Tool> ToolsAt(List<Tool> all, string section) { return all.FindAll(tool => neonApp.PlaceOf(tool.Id, tool.Section) == section); }

        // The section's tools that are on: one turned off in Toggles, or a plug-in off on Mods, is hidden while installed.
        private List<Tool> ToolsShowing() { return ToolsIn(Tools()); }

        private List<Tool> ToolsIn(List<Tool> all) { return ShownIn(all, Showing()); }

        private List<Tool> ShownIn(List<Tool> all, string section)
        {
            List<Tool> shown = ToolsAt(all, section).FindAll(tool => tool.On == null || tool.On());
            // The slot for placeholder tiles, empty sections' and the planned modules', when their art comes.
#if CHECKS
            if (HomelabStandIns && section == "homelab") shown.AddRange(HomelabTiles());
#endif
            return shown;
        }

        // Their sections in their order, and Uncategorised while a tool sits there: the dropdown's list.
        private List<KeyValuePair<string, string>> ToolSectionsListed(List<Tool> all)
        {
            List<KeyValuePair<string, string>> sections = neonApp.Sections;
            if (ToolsAt(all, Companion.Uncategorised).Count > 0) sections.Add(new KeyValuePair<string, string>(Companion.Uncategorised, Companion.UncategorisedName));
            return sections;
        }

        // TOOLS has its own grid. Hidden setup rows (a mic warning, an install or a key)
        // must never resize the launcher or move the needs strip away from the pager.
        private int NeonTop { get { return PagerAt + PagerRoom - RowGap + (RingStripShown ? StripRoom : 0); } }

        private int NeonBlock
        {
            get
            {
                bool ownBuilds = false;
                try { ownBuilds = Brain.SenpaiOn; } catch (Exception caughtOne) { DesktopNeon.Brain.Caught(caughtOne); }
                return Tall - 184 - VoiceHeight - (ownBuilds ? 0 : AbliteratedRow);
            }
        }

        // The pager's keys sit one row gap above the band under TOOLS (TAMAGOTCHI's, or MAIN's taller one), and the tiles end
        // one row gap above the pager.
        private int PagerAt { get { return TileTop + TilesShown / TileColumns * (Tile + TileGap) - TileGap + RowGap; } }
        private int PagerRoom { get { return RowGap + (22 - KeyFoot) + RowGap + (RingStripShown ? 3 : 3 + MainBandTaller); } }

        private int TilesShown { get { return TileColumns * (RingStripShown ? 3 : 4); } }

        private void BuildTools()
        {
            int from = Controls.Count;
            Section("TOOLS", 0, ToolsTop);
            toolSectionMenu = Dropdown();
            toolSectionMenu.AccessibleName = "Tool sections";
            toolSectionKey = Make("", 28, ToolsTop + 30, 328, 26, delegate { toolSectionMenu.Show(toolSectionKey, new Point(0, toolSectionKey.Height)); });
            toolSectionKey.Chevron = true;
            toolSectionKey.AccessibleName = "Tool section";
            for (int i = 0; i < toolTiles.Length; i++)
            {
                int at = i;
                toolTiles[i] = new ToolTile { Bounds = new Rectangle(28 + i % TileColumns * (Tile + TileGap), TileTop + i / TileColumns * (Tile + TileGap), Tile, Tile), Font = Font, Seated = true, Filled = true };
                toolTiles[i].Opened += delegate { OpenTool(toolTiles[at].Shown); };
                toolTiles[i].Pressed = delegate(Point screen) { SwipePress(screen, Environment.TickCount); };
                toolTiles[i].Dragged = SwipeDragged;
                toolTiles[i].Lost = delegate { SwipeLost(toolTiles[at]); };
                toolTiles[i].LetGo = delegate(Point screen) { return SwipeLetGo(screen, Environment.TickCount); };
                Controls.Add(toolTiles[i]);
            }
            toolBack = Make("Back", 28, TileTop, 60, 22, delegate { toolFirst = Math.Max(0, toolFirst - TilesShown); FillTools(); });
            toolPage = Caption("", 96, TileTop + 3, Font, Faint);
            toolPage.AutoSize = false;
            toolPage.Size = new Size(192, 18);
            toolPage.TextAlign = ContentAlignment.MiddleCenter;
            toolNext = Make("Next", 296, TileTop, 60, 22, delegate { toolFirst += TilesShown; FillTools(); });
            for (int i = from; i < Controls.Count; i++)
            {
                Control control = Controls[i];
                toolLeft.Add(new KeyValuePair<Control, int>(control, control.Left));
                toolTop[control] = control.Top;
                control.Left += Far;
            }
            BuildSideTiles();
            BuildRingStrip();
        }

        // TOOLS' tips, with her others.
        private void ExplainTools()
        {
            foreach (Control hinted in new Control[] { toolSectionKey, toolBack, toolNext })
                Explain(hinted, "Tools", "Mainframe.cs", null, hinted.Text);
            foreach (ToolTile tile in toolTiles) Explain(tile, "Tools", "Mainframe.cs", null, "Tool");
            Explain(petBack, "Tamagotchi mode", "Mainframe.cs", null, "Back");
            foreach (ToolTile tile in petTiles) Explain(tile, "Tamagotchi mode", "Mainframe.cs", null, tile.Text);
            ExplainRings();
        }

        private void OpenTool(Tool tool)
        {
#if CHECKS
            ToolOpens++;
#endif
            if (tool != null && !tool.Soon && tool.Open != null) tool.Open();
        }

#if CHECKS
        // Tiles clicked open, and a tool's place among those showing in its section from 1, for the checks.
        internal int ToolOpens;

        internal int PositionOf(string id) { return ToolsShowing().FindIndex(tool => tool.Id == id) + 1; }
#endif

        // The tiles of the section showing, a page at a time; Back | Page N of M | Next only when they don't all fit.
        internal void FillTools()
        {
            if (toolSectionKey == null) return;
            SwipeEnd();
#if CHECKS
            ToolFills++;
#endif
            List<Tool> all = Tools(), showing = ToolsIn(all);
            string section = Showing();
            int room = TilesShown;
            toolSectionKey.Text = neonApp.SectionName(section);
            toolSectionMenu.Items.Clear();
            foreach (KeyValuePair<string, string> one in ToolSectionsListed(all))
            {
                string id = one.Key;
                toolSectionMenu.Items.Add(Choice(one.Value, one.Key == section, delegate { neonApp.ToolSection = id; toolFirst = 0; FillTools(); }));
            }
            if (toolFirst >= showing.Count) toolFirst = Math.Max(0, (showing.Count - 1) / room * room);
            for (int i = 0; i < toolTiles.Length; i++)
            {
                Tool tool = i < room && toolFirst + i < showing.Count ? showing[toolFirst + i] : null;
                toolTiles[i].Shown = tool;
                toolTiles[i].Visible = tool != null;
                if (tool == null) continue;
                toolTiles[i].Text = tool.Short;
                toolTiles[i].AccessibleName = tool.Full + (tool.Soon ? ": coming soon, it opens nothing yet" : "");
                toolTiles[i].Invalidate();
            }
            bool paging = showing.Count > room;
            toolBack.Visible = toolNext.Visible = toolPage.Visible = paging;
            int pagerAt = PagerAt;
            toolTop[toolBack] = toolTop[toolNext] = pagerAt;
            toolTop[toolPage] = pagerAt + 3;
            foreach (Control pager in new Control[] { toolBack, toolNext, toolPage }) pager.Top = Scaled(toolTop[pager]);
            FillRingStrip();
            toolBack.Dimmed = toolFirst == 0;
            toolNext.Dimmed = toolFirst + room >= showing.Count;
            toolPage.Text = PageText(toolFirst, showing.Count, room);
            if (Loading) HideToolsForLoading();
            Place();
            ReachMain();
            Invalidate();
        }

        // A tool's tile: clipped corners with her hot strokes, its icon large over its name; greyed with SOON when not out
        // yet. Enter or a click opens it; a press that moves is TOOLS' swipe, the tile itself never dragged.
        internal sealed class ToolTile : Control
        {
            internal Tool Shown;
            internal event Action Opened;
            // The swipe's press, move and let go, on screen; let go says whether it swiped.
            internal Action<Point> Pressed, Dragged;
            internal Func<Point, bool> LetGo;
            internal Action Lost;
            // Beside: the next page's tile while a swipe slides it in, drawn only; the mouse goes through it to the swipe.
            internal bool Beside;
            // Still: the tile as drawn when a slide began, painted as it is while the slide moves it, so a step repaints none.
            internal Bitmap Still;
            // The part left showing at the tiles' room's edges while sliding, the whole tile when uncut.
            internal Rectangle Kept;
            private bool pressed, hovered;

            // Seated: the icon as big as the tile allows, set by its own drawing over its name on a box hugging the word.
            internal bool Seated;

            // Filled: one icon size on every tile, the biggest that leaves each icon's drawing inside the frame.
            internal bool Filled;

            internal ToolTile()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
                TabStop = true;
                Cursor = Cursors.Hand;
                AccessibleRole = AccessibleRole.PushButton;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                pressed = true;
                Focus();
                if (Pressed != null) Pressed(PointToScreen(e.Location));
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (pressed && Dragged != null) Dragged(PointToScreen(e.Location));
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button != MouseButtons.Left || !pressed) return;
                pressed = false;
                bool swiped = LetGo != null && LetGo(PointToScreen(e.Location));
                if (!swiped && ClientRectangle.Contains(e.Location)) Open();
            }

            // Capture lost with the button still down: once the message that lost it is done, the press is over unless
            // the swipe took the capture back.
            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if (Lost != null) Lost();
                if (pressed && IsHandleCreated) BeginInvoke(new Action(delegate { if (!Capture) pressed = false; }));
            }

            internal void Open() { if (Opened != null) Opened(); }

            protected override void WndProc(ref Message m)
            {
                if (Beside && m.Msg == 0x0084) { m.Result = new IntPtr(-1); return; }
                base.WndProc(ref m);
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }

            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }

            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = e.SuppressKeyPress = true; Open(); }
            }

            internal void Freeze()
            {
                if (Still != null || !Visible || Width <= 0 || Height <= 0 || !IsHandleCreated) return;
                Bitmap drawn = new Bitmap(Width, Height);
                DrawToBitmap(drawn, new Rectangle(Point.Empty, Size));
                Still = drawn;
            }

            internal void Thaw()
            {
                if (Still == null) return;
                Still.Dispose();
                Still = null;
                Invalidate();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && Still != null) { Still.Dispose(); Still = null; }
                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Still != null) { e.Graphics.DrawImageUnscaled(Still, 0, 0); return; }
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Neon.Ground);
                if (Shown == null) return;
                float s = Width / (float)Tile, line = Math.Max(1f, s), cut = 10 * s;
                bool soon = Shown.Soon, lit = !soon && (hovered || Focused);
                Color under = lit ? Neon.Hover : Neon.Field;
                RectangleF box = new RectangleF(line / 2, line / 2, Width - line, Height - line);
                using (GraphicsPath edge = Neon.Cut(box, cut, 0, cut, 0))
                using (Brush fill = new SolidBrush(under))
                using (Pen rim = new Pen(lit ? Neon.Cyan : Neon.Edge, line))
                {
                    g.FillPath(fill, edge);
                    if (Armour.On) Armour.Surface(g, edge, under, true, s);
                    g.DrawPath(rim, edge);
                }
                // A TOOLS tile: its picture and name first, so a wide name box takes the cut corner, then the corners and SOON.
                if (Filled)
                {
                    using (Font small = soon ? Type(Font.SizeInPoints * 0.75f, true) : null)
                    {
                        Rectangle word = soon ? SoonBox(g, s, small) : Rectangle.Empty;
                        Fill(g, line, soon, under, word);
                        Corners(g, box, cut, line, soon);
                        if (soon) TextRenderer.DrawText(g, "SOON", small, word, Neon.Faint, TextFormatFlags.NoPrefix);
                    }
                    return;
                }
                Corners(g, box, cut, line, soon);
                if (Seated) { Seat(g, line, soon, under); return; }
                float icon = 56 * s;
                GraphicsState state = g.Save();
                g.TranslateTransform((Width - icon) / 2, 4 * s);
                ToolIcon.Draw(g, Shown.Icon, icon, soon, under);
                g.Restore(state);
                Rectangle words = new Rectangle((int)(6 * s), (int)(60 * s), Width - (int)(12 * s), Height - (int)(64 * s));
                TextRenderer.DrawText(g, Text, Font, words, soon ? Neon.Faint : Neon.Rose, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                if (soon)
                    using (Font small = Type(Font.SizeInPoints * 0.75f, true))
                        TextRenderer.DrawText(g, "SOON", small, new Rectangle(0, (int)(3 * s), Width - (int)(6 * s), (int)(14 * s)), Neon.Faint, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            // The two hot strokes across its cut corners.
            private static void Corners(Graphics g, RectangleF box, float cut, float line, bool soon)
            {
                using (Pen hot = new Pen(soon ? Neon.Edge : Neon.Hot, 2 * line))
                {
                    g.DrawLine(hot, box.Left, box.Top + cut, box.Left + cut, box.Top);
                    g.DrawLine(hot, box.Right - cut, box.Bottom, box.Right, box.Bottom - cut);
                }
            }

            // Where SOON is drawn on a greyed tile: right of its top edge, in the small type.
            private Rectangle SoonBox(Graphics g, float s, Font small)
            {
                Size said = TextRenderer.MeasureText(g, "SOON", small);
                int right = Width - (int)(6 * s), top = (int)(3 * s);
                return new Rectangle(right - said.Width, top, said.Width, Math.Min((int)(14 * s), said.Height));
            }

            // A pet tile's name on a box 2 a side of the word and 13 high at its foot; the icon drawn 72 on a 74 high tile,
            // centred on its drawing, its lowest drawn row 3 over the box, kept inside the frame.
            private void Seat(Graphics g, float line, bool soon, Color under)
            {
                float u = Height / 74f, icon = 72 * u;
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                Size said = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags);
                int high = Math.Max((int)Math.Round(14 * u), said.Height + 1), wide = Math.Min(Width - (int)(4 * line), said.Width + (int)Math.Round(5 * u));
                Rectangle name = new Rectangle((Width - wide) / 2, Height - (int)Math.Round(4 * u) - high, wide, high);
                RectangleF ink = ToolIcon.Ink(Shown.Icon);
                GraphicsState state = g.Save();
                g.SetClip(new RectangleF(2 * line, 2 * line, Width - 4 * line, Height - 4 * line));
                g.TranslateTransform(Width / 2f - (ink.X + ink.Width / 2) * icon, name.Top - 3 * u - ink.Bottom * icon);
                ToolIcon.Draw(g, Shown.Icon, icon, soon, under);
                g.Restore(state);
                using (Brush fill = new SolidBrush(under)) g.FillRectangle(fill, name);
                using (Pen rim = new Pen(Neon.Edge, 1)) g.DrawRectangle(rim, name);
                TextRenderer.DrawText(g, Text, Font, name, soon ? Neon.Faint : Neon.Rose, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

#if CHECKS
            // What the checks read after a paint: the name as drawn a line each, the icon's size, where its drawing went,
            // its name box, and whether SOON stayed off the drawing.
            internal string[] NameShown = new string[0];
            internal float IconShown;
            internal RectangleF InkShown;
            internal Rectangle NameBox;
            internal bool SoonClear = true;
#endif

            // A TOOLS tile: its drawing as big as one box inside the frame allows, set by its own drawing 3 over its name;
            // the name on a box hugging the word, on two lines when one won't fit.
            private void Fill(Graphics g, float line, bool soon, Color under, Rectangle word)
            {
                float u = Height / (float)Tile;
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                Size said = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags);
                int room = Width - (int)(4 * line), pad = (int)Math.Round(5 * u), widest = said.Width;
                string[] lines = { Text };
                // Too wide for one line: split at the space that leaves the longer line shortest, if both then fit.
                if (said.Width + pad > room && Text.Length > 1)
                    for (int at = Text.IndexOf(' ', 1); at > 0; at = Text.IndexOf(' ', at + 1))
                    {
                        string first = Text.Substring(0, at).TrimEnd(), second = Text.Substring(at + 1).TrimStart();
                        int longer = Math.Max(TextRenderer.MeasureText(g, first, Font, Size.Empty, flags).Width, TextRenderer.MeasureText(g, second, Font, Size.Empty, flags).Width);
                        if (longer + pad <= room && (lines.Length == 1 || longer < widest)) { lines = new[] { first, second }; widest = longer; }
                    }
                int high = Math.Max((int)Math.Round(14 * u), lines.Length * said.Height + 1), wide = Math.Min(room, widest + pad);
                Rectangle name = new Rectangle((Width - wide) / 2, Height - (int)Math.Round(4 * u) - high, wide, high);
                RectangleF ink = ToolIcon.Ink(Shown.Icon);
                // Sized by its own drawing: every drawing fills one box, 6 in from each side and 4 under the top, whatever
                // room its art leaves round it.
                float icon = Math.Min((name.Top - 7 * u) / ink.Height, (Width - 12 * u) / ink.Width);
                // SOON keeps 2 clear of the drawing: where they'd meet, the icon is drawn smaller until its top clears it.
                if (soon && Width / 2f + ink.Width / 2 * icon > word.Left - 2 * u && name.Top - 3 * u - ink.Height * icon < word.Bottom + 2 * u)
                    icon = Math.Max(0, Math.Min(icon, (name.Top - 3 * u - word.Bottom - 2 * u) / ink.Height));
                float x = Width / 2f - (ink.X + ink.Width / 2) * icon, y = name.Top - 3 * u - ink.Bottom * icon;
                GraphicsState state = g.Save();
                g.SetClip(new RectangleF(2 * line, 2 * line, Width - 4 * line, Height - 4 * line));
                g.TranslateTransform(x, y);
                ToolIcon.Draw(g, Shown.Icon, icon, soon, under);
                g.Restore(state);
                float cut = 10 * Width / (float)Tile;
                using (GraphicsPath edge = Neon.Cut(new RectangleF(line / 2, line / 2, Width - line, Height - line), cut, 0, cut, 0))
                using (Brush fill = new SolidBrush(under))
                using (Pen rim = new Pen(Neon.Edge, 1))
                {
                    g.SetClip(edge);
                    g.FillRectangle(fill, name);
                    g.DrawRectangle(rim, name);
                    g.ResetClip();
                }
                Color words = soon ? Neon.Faint : Neon.Rose;
                string[] drawn = lines;
                if (lines.Length == 2)
                {
                    int top = name.Top + (high - 2 * said.Height) / 2;
                    for (int k = 0; k < 2; k++)
                        TextRenderer.DrawText(g, lines[k], Font, new Rectangle(name.Left, top + k * said.Height, name.Width, said.Height), words, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else
                {
                    // A name too wide even on two lines loses letters until it and its "..." fit inside the box.
                    string shown = Text;
                    for (int keep = Text.Length - 1; keep > 0 && TextRenderer.MeasureText(g, shown, Font, Size.Empty, flags).Width > name.Width - pad; keep--)
                        shown = Text.Substring(0, keep).TrimEnd() + "...";
                    TextRenderer.DrawText(g, shown, Font, name, words, flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    drawn = new[] { shown };
                }
#if CHECKS
                NameShown = drawn;
                IconShown = icon;
                InkShown = new RectangleF(x + ink.X * icon, y + ink.Y * icon, ink.Width * icon, ink.Height * icon);
                NameBox = name;
                SoonClear = !soon || icon > 0 && (InkShown.Right <= word.Left || InkShown.Top >= word.Bottom);
#endif
            }
        }

#if CHECKS
        // Stand-in tools, for the checks' paging.
        internal readonly List<Tool> ExtraTools = new List<Tool>();

        // TOOLS on the front page: today's width, its tiles, SOON greyed, swiping and the wheel, paging; Toggles' folds
        // hiding a tool; pictures at 100 and 150%.
        internal void CheckTools(List<string> checks, string output)
        {
            string sectionWas = neonApp.ToolSection;
            List<string> orderWas = neonApp.ToolOrder;
            bool[] onWas = new bool[OwnTools.GetLength(0)];
            for (int i = 0; i < onWas.Length; i++) onWas[i] = neonApp.ToolOn(OwnTools[i, 0]);
            FormWindowState stateWas = WindowState;
            bool shownWas = Visible;
            List<string> wrong = new List<string>();
            try
            {
                WindowState = FormWindowState.Normal;
                Show();
                ShowSetupPage(false);
                ShowSettings(false);
                neonApp.ToolSection = "Productivity";
                neonApp.ToolOrder = new List<string>();
                for (int i = 0; i < onWas.Length; i++) neonApp.SetToolOn(OwnTools[i, 0], true);
                toolFirst = 0;
                FillTools();
                if (ClientSize.Width != Scaled(Wide)) wrong.Add("the front page is " + ClientSize.Width + " px wide, not today's " + Scaled(Wide));
                if (!toolTiles[0].Visible || toolTiles[0].Shown.Id != "planner" || toolTiles[0].Text != "Game planner" || toolTiles[0].Shown.Soon
                    || !toolTiles[1].Visible || toolTiles[1].Shown.Id != "project_planner" || toolTiles[1].Text != "Project planner")
                    wrong.Add("Productivity doesn't start with the Game planner and the Project planner");
                if (OrderAt(new List<string> { "budget", "planner", "workspace" }, "project_planner") != 3) wrong.Add("the Project planner doesn't follow the Game planner in an order saved before it");
                if (OrderAt(new List<string> { "budget", "tile:neoni:neoni", "workspace" }, "tile:neoni:neoni house") != 2
                    || OrderAt(new List<string> { "tile:neoni-house:house desk", "budget" }, "tile:neoni:neoni house") != 0)
                    wrong.Add("Neoni House doesn't take the saved place of her old Neoni or House desk tile");
                using (Bitmap picture = new Bitmap(Width, Height))
                {
                    DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                    Rectangle tiles = Rectangle.Union(toolTiles[0].Bounds, toolTiles[1].Bounds);
                    tiles.Inflate(Scaled(12), Scaled(12));
                    tiles.Intersect(new Rectangle(Point.Empty, picture.Size));
                    using (Bitmap cut = picture.Clone(tiles, picture.PixelFormat)) cut.Save(System.IO.Path.Combine(output, "tools-planners.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                PickSection("learning");
                // The two SOON tiles side by side, wherever they fall: with Languages on, its tile comes first.
                int circuitAt = Array.FindIndex(toolTiles, one => one != null && one.Visible && one.Shown != null && one.Shown.Id == "circuit");
                ToolTile soonFirst = circuitAt >= 0 ? toolTiles[circuitAt] : toolTiles[0], soonSecond = circuitAt >= 0 && circuitAt + 1 < toolTiles.Length ? toolTiles[circuitAt + 1] : toolTiles[1];
                bool soon = circuitAt >= 0 && soonFirst.Shown.Soon && soonSecond.Visible && soonSecond.Shown != null && soonSecond.Shown.Id == "coding" && soonSecond.Shown.Soon;
                // Within a pixel: at 125% and the like an edge and a width round apart, so a 98 tile can come out 123 against 122.
                bool row = soonSecond.Top == soonFirst.Top && Math.Abs(soonSecond.Left - soonFirst.Right - Scaled(TileGap)) <= 1
                    && Math.Abs(soonFirst.Width - Scaled(Tile)) <= 1 && Math.Abs(soonFirst.Height - Scaled(Tile)) <= 1;
                if (!soon || !row) wrong.Add("Learning: the two SOON tiles " + soon + ", in a row " + row + " (" + soonFirst.Bounds + ", " + soonSecond.Bounds + ", tile " + Scaled(Tile) + ", gap " + Scaled(TileGap) + ")");
                if (toolTiles[TilesShown - 1].Bottom > Scaled(NeonTop)) wrong.Add("the tiles reach the MAIN band");
                foreach (string bunched in Bunched()) wrong.Add("the main page's keys bunch up: " + bunched);
                toolTiles[0].Focus();
                // No reorder on TOOLS: the first tile pressed, held, moved onto the second and let go leaves the order and
                // opens nothing.
                string orderBefore = string.Join(",", neonApp.ToolOrder.ToArray()), firstBefore = toolTiles[0].Shown.Id;
                int opensBefore = ToolOpens, firstLeft = toolTiles[0].Left;
                Point onFirst = new Point(toolTiles[0].Width / 2, toolTiles[0].Height / 2), onSecond = new Point(onFirst.X + toolTiles[1].Left - toolTiles[0].Left, onFirst.Y);
                SwipeFor(new[] { onFirst, new Point(onFirst.X + 12, onFirst.Y), onSecond, onSecond }, new[] { 0, 150, 400, 700 }, toolTiles[0]);
                if (string.Join(",", neonApp.ToolOrder.ToArray()) != orderBefore || toolTiles[0].Shown.Id != firstBefore || ToolOpens != opensBefore || toolTiles[0].Left != firstLeft)
                    wrong.Add("a tile dragged onto the next moved or opened: first " + toolTiles[0].Shown.Id + " (was " + firstBefore + "), opens " + (ToolOpens - opensBefore));
                for (int i = 0; i < 30; i++) ExtraTools.Add(new Tool { Id = "stand-in-" + i, Short = "Stand-in " + i, Full = "Stand-in " + i, Section = "Learning", Icon = "plugin" });
                FillTools();
                int count = ToolsShowing().Count, room = TilesShown;
                bool paged = toolNext.Visible && toolPage.Text == PageText(0, count, room) && toolBack.Dimmed && !toolNext.Dimmed && toolBack.Top > toolTiles[room - 1].Bottom && toolBack.Bottom < Scaled(NeonTop);
                toolNext.PerformClick();
                bool second = toolFirst == room && toolPage.Text.StartsWith("Page 2 of", StringComparison.Ordinal) && toolTiles[0].Visible;
                if (!paged || !second) wrong.Add("paging: " + paged + ", page 2 " + second + " (" + toolPage.Text + ")");
                // Swiping, as a phone: a quick click opens; a slow drag short of half the width settles back; a fast flick
                // left turns the page, from a tile or the gap between; past half the width to the right turns it back.
                toolFirst = 0;
                FillTools();
                int turnsBefore = SwipeTurns, leftBefore = toolTiles[0].Left, tileWas = toolFirst;
                opensBefore = ToolOpens;
                SwipeFor(new[] { onFirst, onFirst }, new[] { 0, 40 }, toolTiles[0]);
                bool clicks = ToolOpens == opensBefore + 1 && toolFirst == 0 && SwipeTurns == turnsBefore;
                opensBefore = ToolOpens;
                SwipeFor(new[] { onFirst, new Point(onFirst.X - 10, onFirst.Y), new Point(onFirst.X - 30, onFirst.Y), new Point(onFirst.X - 60, onFirst.Y), new Point(onFirst.X - 60, onFirst.Y) },
                    new[] { 0, 150, 400, 650, 900 }, toolTiles[0]);
                bool settles = toolFirst == 0 && SwipeTurns == turnsBefore && ToolOpens == opensBefore && toolTiles[0].Left == leftBefore;
                SwipeFor(new[] { onFirst, new Point(onFirst.X - 6, onFirst.Y), new Point(onFirst.X - 40, onFirst.Y), new Point(onFirst.X - 80, onFirst.Y), new Point(onFirst.X - 100, onFirst.Y) },
                    new[] { 0, 100, 120, 140, 150 }, toolTiles[0]);
                bool flicked = toolFirst == room && SwipeTurns == turnsBefore + 1 && ToolOpens == opensBefore && toolTiles[0].Left == leftBefore;
                Point gap = new Point(Scaled(28 + Tile + TileGap / 2), Scaled(TileTop + Tile / 2));
                SwipeFor(new[] { gap, new Point(gap.X + 10, gap.Y), new Point(gap.X + Scaled(200), gap.Y), new Point(gap.X + Scaled(200), gap.Y) }, new[] { 0, 150, 500, 800 }, null);
                bool back = toolFirst == 0 && SwipeTurns == turnsBefore + 2 && SwipesAt(PointToScreen(gap));
                if (!clicks || !settles || !flicked || !back)
                    wrong.Add("swiping: a click opens " + clicks + ", a slow short drag settles back " + settles + ", a flick turns the page " + flicked + ", a long drag from the gap turns it back " + back + " (page from " + tileWas + " now " + toolFirst + ", turns " + (SwipeTurns - turnsBefore) + ")");
                // A flick several drag widths long inside the hold turns the page; a swipe whose button came up elsewhere, or
                // whose capture went, puts the tiles back and turns nothing.
                int far = 4 * SystemInformation.DragSize.Width;
                SwipeFor(new[] { onFirst, new Point(onFirst.X - far, onFirst.Y), new Point(onFirst.X - 3 * far, onFirst.Y), new Point(onFirst.X - 3 * far, onFirst.Y) }, new[] { 0, 30, 60, 70 }, toolTiles[0]);
                bool quick = toolFirst == room && ToolOpens == opensBefore;
                toolFirst = 0;
                FillTools();
                Point mid = toolTiles[0].PointToScreen(onFirst);
                SwipePress(mid, 0);
                SwipeMove(new Point(mid.X - Scaled(60), mid.Y), 200);
                bool followed = toolTiles[0].Left != leftBefore;
                // A release outside the tile. The user's real mouse may be down on another desktop.
                SwipeDragged(new Point(mid.X - Scaled(80), mid.Y), false);
                bool upElsewhere = !swipePressed && toolTiles[0].Left == leftBefore && toolFirst == 0;
                // Windows' own press on a tile: its capture taken by another control mid-swipe, then the button up, opens
                // nothing and leaves the tiles in place; the right button let go mid-press ends nothing, the left then clicks.
                IntPtr onTile = new IntPtr((onFirst.Y << 16) | (onFirst.X & 0xFFFF));
                Native.SendMessage(toolTiles[0].Handle, 0x0201, new IntPtr(1), onTile);
                if (!toolTiles[0].Capture) toolTiles[0].Capture = true;
                SwipeMove(new Point(mid.X - Scaled(60), mid.Y), Environment.TickCount + 200);
                bool followedReal = swiping && toolTiles[0].Left != leftBefore;
                toolSectionKey.Capture = true;
                Application.DoEvents();
                Native.SendMessage(toolTiles[0].Handle, 0x0202, IntPtr.Zero, onTile);
                toolSectionKey.Capture = false;
                bool lost = followedReal && !swipePressed && toolTiles[0].Left == leftBefore && toolFirst == 0 && ToolOpens == opensBefore;
                Native.SendMessage(toolTiles[0].Handle, 0x0201, new IntPtr(1), onTile);
                Native.SendMessage(toolTiles[0].Handle, 0x0205, new IntPtr(1), onTile);
                bool rightKept = swipePressed && ToolOpens == opensBefore;
                Native.SendMessage(toolTiles[0].Handle, 0x0202, IntPtr.Zero, onTile);
                bool leftClicks = !swipePressed && ToolOpens == opensBefore + 1;
                if (!quick || !followed || !upElsewhere || !lost || !rightKept || !leftClicks)
                    wrong.Add("swiping: a quick far flick turns " + quick + ", the tiles follow " + followed + ", back with the button up " + upElsewhere + ", back with capture lost and nothing opened " + lost + " (followed " + followedReal + ", opens " + (ToolOpens - opensBefore) + "), the right button ends nothing " + rightKept + ", the left then clicks " + leftClicks);
                opensBefore = ToolOpens;
                // Up or down the tiles stay inside their room, under the dropdown, above the pager.
                SwipePress(mid, 0);
                SwipeMove(new Point(mid.X, mid.Y + Scaled(600)), 200);
                int lowest = 0, highest = int.MaxValue;
                foreach (ToolTile tile in toolTiles) if (tile.Visible) { lowest = Math.Max(lowest, tile.Bottom); highest = Math.Min(highest, tile.Top); }
                SwipeMove(new Point(mid.X, mid.Y - Scaled(600)), 300);
                foreach (ToolTile tile in toolTiles) if (tile.Visible) highest = Math.Min(highest, tile.Top);
                SwipeCancel();
                if (lowest > SwipeArea.Bottom || highest < toolSectionKey.Bottom || toolTiles[0].Left != leftBefore)
                    wrong.Add("swiping up and down: the tiles left their room, " + highest + " to " + lowest + " against " + toolSectionKey.Bottom + " to " + SwipeArea.Bottom);
                // Up or down on the tiles moves the section as the wheel does: up the next, down back.
                string swipedFrom = Showing();
                SwipeFor(new[] { onFirst, new Point(onFirst.X, onFirst.Y - 12), new Point(onFirst.X, onFirst.Y - Scaled(Tile) - 10), new Point(onFirst.X, onFirst.Y - Scaled(Tile) - 10) }, new[] { 0, 150, 400, 700 }, toolTiles[0]);
                string sectionUp = Showing();
                SwipeFor(new[] { onFirst, new Point(onFirst.X, onFirst.Y + 12), new Point(onFirst.X, onFirst.Y + Scaled(Tile) + 10), new Point(onFirst.X, onFirst.Y + Scaled(Tile) + 10) }, new[] { 0, 150, 400, 700 }, toolTiles[0]);
                if (sectionUp == swipedFrom || Showing() != swipedFrom || toolFirst != 0 || ToolOpens != opensBefore || toolTiles[0].Left != leftBefore)
                    wrong.Add("swiping up and down: from " + swipedFrom + " up to " + sectionUp + ", down back to " + Showing() + ", page from " + toolFirst);
                PickSection(swipedFrom);
                // Windows' own messages: the gap is the swipe's (HTCLIENT), one page or many, the ground outside the tiles and
                // the Mods page move the window (HTCAPTION); the wheel and the tilt through the message filter, a box keeping its own.
                Func<Point, int> hit = delegate(Point client)
                {
                    Point on = PointToScreen(client);
                    return Native.SendMessage(Handle, 0x0084, IntPtr.Zero, new IntPtr(unchecked((int)(((uint)(ushort)on.Y << 16) | (ushort)on.X)))).ToInt32();
                };
                Point ground = new Point(Scaled(10), Scaled(TileTop + Tile / 2));
                int gapHit = hit(gap), groundHit = hit(ground);
                ShowMods(true);
                int modsHit = hit(gap);
                bool modsFront = ToolsFront;
                ShowMods(false);
                // A section of one page: its gap swipes too, up or down moving the section.
                string onePage = null;
                foreach (KeyValuePair<string, string> one in ToolSectionsListed(Tools()))
                {
                    PickSection(one.Key);
                    if (toolTiles[0].Visible && !toolNext.Visible) { onePage = one.Key; break; }
                }
                int oneHit = onePage == null ? 0 : hit(gap);
                bool oneSwiped = false;
                if (onePage != null)
                    foreach (int way in new[] { -1, 1 })
                    {
                        PickSection(onePage);
                        int by = way * (Scaled(Tile) + 10);
                        SwipeFor(new[] { gap, new Point(gap.X, gap.Y + 12 * way), new Point(gap.X, gap.Y + by), new Point(gap.X, gap.Y + by) }, new[] { 0, 150, 400, 700 }, null);
                        if (Showing() != onePage) { oneSwiped = true; break; }
                    }
                PickSection(swipedFrom);
                Func<int, int, bool> wheel = delegate(int kind, int delta)
                {
                    Message turned = Message.Create(toolTiles[0].Handle, kind, new IntPtr(delta << 16), IntPtr.Zero);
                    return PreFilterMessage(ref turned);
                };
                bool tilted = wheel(0x020E, 120) && toolFirst == room;
                System.Threading.Thread.Sleep(WheelRest + 20);
                tilted &= wheel(0x020E, -120) && toolFirst == 0;
                System.Threading.Thread.Sleep(WheelRest + 20);
                bool wheeled1 = wheel(0x020A, -120) && Showing() != swipedFrom;
                PickSection(swipedFrom);
                TextBox own = new TextBox { Multiline = true, Bounds = new Rectangle(gap, new Size(40, 40)) };
                Controls.Add(own);
                Message boxTurned = Message.Create(own.Handle, 0x020A, new IntPtr(-120 << 16), IntPtr.Zero);
                System.Threading.Thread.Sleep(WheelRest + 20);
                bool kept = !PreFilterMessage(ref boxTurned) && Showing() == swipedFrom;
                Controls.Remove(own);
                own.Dispose();
                if (gapHit != 1 || groundHit != 2 || modsHit != 2 || modsFront || oneHit != 1 || !oneSwiped || !tilted || !wheeled1 || !kept)
                    wrong.Add("Windows' messages: the gap hits " + gapHit + ", the ground " + groundHit + ", the gap on Mods " + modsHit + " (front " + modsFront + "), the gap in one page " + (onePage ?? "none") + " " + oneHit + " (swiped " + oneSwiped + "), tilt turns " + tilted + ", the wheel moves " + wheeled1 + ", a box keeps its wheel " + kept);
                toolFirst = 0;
                FillTools();
                // The swipe as it looks: page 1, the tiles following a swipe part way, page 2 after (tools-swipe-*.png).
                Action<string> look = delegate(string named)
                {
                    Application.DoEvents();
                    using (Bitmap picture = SwipePicture()) picture.Save(System.IO.Path.Combine(output, named + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                };
                toolFirst = 0;
                FillTools();
                look("tools-swipe-1-rest");
                // Following, the next page slides in a page's width beside them, both cut at the tiles' room; let go, the
                // new page glides home and the old goes out; let go short, the page glides back.
                Func<bool> glideEnds = delegate
                {
                    int since = Environment.TickCount;
                    while (tilesGliding && Environment.TickCount - since < 2000) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                    return !tilesGliding;
                };
                Func<bool> home = delegate
                {
                    foreach (ToolTile tile in sideTiles) if (tile.Visible || tile.Region != null) return false;
                    foreach (ToolTile tile in toolTiles) if (tile.Region != null) return false;
                    return toolTiles[0].Left == leftBefore;
                };
                List<Tool> pageTools = ToolsShowing();
                Point held = PointToScreen(new Point(Scaled(200), Scaled(TileTop + Tile / 2)));
                SwipePress(held, 0);
                SwipeMove(new Point(held.X - 6, held.Y), 100);
                SwipeMove(new Point(held.X - Scaled(60), held.Y), 120);
                bool beside = sideTiles[0].Visible && sideTiles[0].Shown != null && sideTiles[0].Shown.Id == pageTools[room].Id && sideTiles[0].Left == toolTiles[0].Left + SlideWidth && toolTiles[0].Region != null;
                look("tools-swipe-2-following");
                SwipeMove(new Point(held.X - Scaled(120), held.Y), 140);
                SwipeLetGo(new Point(held.X - Scaled(120), held.Y), 150);
                bool glides = tilesGliding && toolFirst == room && toolTiles[0].Left > leftBefore && sideTiles[0].Visible && sideTiles[0].Shown != null && sideTiles[0].Shown.Id == pageTools[0].Id;
                while (tilesGliding && tileGlideClock.ElapsedMilliseconds < TileGlideMs / 3) { Application.DoEvents(); System.Threading.Thread.Sleep(2); }
                look("tools-swipe-3-gliding");
                bool turnedHome = glideEnds() && home() && toolFirst == room && toolTiles[0].Shown != null && toolTiles[0].Shown.Id == pageTools[room].Id;
                look("tools-swipe-4-turned");
                SwipePress(held, 0);
                SwipeMove(new Point(held.X + 6, held.Y), 300);
                SwipeMove(new Point(held.X + Scaled(40), held.Y), 600);
                SwipeLetGo(new Point(held.X + Scaled(40), held.Y), 900);
                bool glidesBack = tilesGliding && toolFirst == room && toolTiles[0].Left > leftBefore && sideTiles[0].Visible && sideTiles[0].Shown != null && sideTiles[0].Shown.Id == pageTools[0].Id;
                bool backHome = glideEnds() && home() && toolFirst == room;
                if (!beside || !glides || !turnedHome || !glidesBack || !backHome)
                    wrong.Add("sliding: the next page beside " + beside + ", gliding in " + glides + ", home after " + turnedHome + ", a short swipe gliding back " + glidesBack + ", home after " + backHome + " (side " + sideTiles[0].Left + " against " + toolTiles[0].Left + " and " + SlideWidth + ")");
                // A glide cut short by a press (its release opening nothing), the wheel, a fill, the Mods page or Tamagotchi mode;
                // a held swipe cut short by a fill: each leaves the tiles home and whole, the side page gone, none on another page.
                Func<bool> offPage = delegate
                {
                    foreach (ToolTile tile in toolTiles) if (tile.Visible && ClientRectangle.IntersectsWith(tile.Bounds)) return false;
                    foreach (ToolTile tile in sideTiles) if (tile.Visible) return false;
                    return true;
                };
                Action glideNow = delegate { GlideTiles(-Scaled(80), SlideWidth, ToolsAhead ? toolFirst + TilesShown : -1); };
                List<string> cutShort = new List<string>();
                toolFirst = 0;
                FillTools();
                // A short glide, so the tile gone home is still under the press.
                GlideTiles(-Scaled(30), SlideWidth, ToolsAhead ? toolFirst + TilesShown : -1);
                int opensWas = ToolOpens;
                IntPtr onTileNow = new IntPtr((onFirst.Y << 16) | (onFirst.X & 0xFFFF));
                bool wasGliding = tilesGliding;
                // Let go where it was pressed on the screen: the tile under it has gone home meanwhile.
                Point pressedAt = toolTiles[0].PointToScreen(onFirst);
                Native.SendMessage(toolTiles[0].Handle, 0x0201, new IntPtr(1), onTileNow);
                Point upAt = toolTiles[0].PointToClient(pressedAt);
                Native.SendMessage(toolTiles[0].Handle, 0x0202, IntPtr.Zero, new IntPtr((upAt.Y << 16) | (upAt.X & 0xFFFF)));
                Application.DoEvents();
                if (!wasGliding || tilesGliding || !home() || ToolOpens != opensWas || !toolTiles[0].ClientRectangle.Contains(upAt)) cutShort.Add("a press (glided " + wasGliding + ", still " + tilesGliding + ", opens " + (ToolOpens - opensWas) + ", side " + sideTiles[0].Visible + ", cut " + (toolTiles[0].Region != null) + ", left " + toolTiles[0].Left + " against " + leftBefore + ", pressed " + swipePressed + ")");
                glideNow();
                WheelFor(-120, false, 900000);
                if (tilesGliding || !home()) cutShort.Add("the wheel");
                PickSection("learning");
                glideNow();
                FillTools();
                if (tilesGliding || !home()) cutShort.Add("a fill");
                glideNow();
                ShowMods(true);
                for (int i = 0; i < 5; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(Clock.PanelMs); }
                if (tilesGliding || !offPage()) cutShort.Add("the Mods page");
                ShowMods(false);
                PickSection("learning");
                glideNow();
                ShowPetMode(true);
                bool petCame = petShown;
                for (int i = 0; i < 5; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(Clock.PanelMs); }
                if (petCame && (tilesGliding || !offPage())) cutShort.Add("Tamagotchi mode");
                if (petCame) ShowPetMode(false);
                TileGlideStop();
                PickSection("learning");
                Point midNow = toolTiles[0].PointToScreen(onFirst);
                SwipePress(midNow, 0);
                SwipeMove(new Point(midNow.X - Scaled(60), midNow.Y), 200);
                bool heldBeside = sideTiles[0].Visible;
                FillTools();
                bool heldEnded = !swipePressed && home() && SwipeLetGo(midNow, 300);
                if (!heldBeside || !heldEnded) cutShort.Add("a held swipe by a fill (beside " + heldBeside + ")");
                // Nothing slides in toward no page: right on the first page, left on the last, either way in a one-page section.
                Func<int, bool> nothingBeside = delegate(int way)
                {
                    Point from = toolTiles[0].PointToScreen(onFirst);
                    SwipePress(from, 0);
                    SwipeMove(new Point(from.X + way * Scaled(60), from.Y), 200);
                    bool none = swiping;
                    foreach (ToolTile tile in sideTiles) if (tile.Visible) none = false;
                    SwipeCancel();
                    return none;
                };
                bool firstRight = nothingBeside(1);
                toolFirst = (ToolsShowing().Count - 1) / room * room;
                FillTools();
                bool lastLeft = nothingBeside(-1);
                bool onePageNone = true;
                if (onePage != null) { PickSection(onePage); onePageNone = nothingBeside(-1) && nothingBeside(1); }
                PickSection("learning");
                if (!firstRight || !lastLeft || !onePageNone) cutShort.Add("a page slid in toward none (first page right " + firstRight + ", last page left " + lastLeft + ", one page " + onePageNone + ")");
                // The frame's cost: the slide drawn at a step's place, timed over 20 steps (tools-slide-frame.txt).
                Point timedFrom = toolTiles[0].PointToScreen(onFirst);
                SwipePress(timedFrom, 0);
                SwipeMove(new Point(timedFrom.X - Scaled(20), timedFrom.Y), 200);
                System.Diagnostics.Stopwatch frames = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) { SwipeMove(new Point(timedFrom.X - Scaled(20 + 8 * i), timedFrom.Y), 210 + i); Update(); }
                frames.Stop();
                SwipeCancel();
                System.IO.File.WriteAllText(System.IO.Path.Combine(output, "tools-slide-frame.txt"), "slide frame: " + (frames.Elapsed.TotalMilliseconds / 20).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms a step, " + room + " tiles and their neighbours, drawn\r\n");
                if (cutShort.Count > 0) wrong.Add("sliding cut short wrong: " + string.Join("; ", cutShort.ToArray()));
                toolFirst = 0;
                FillTools();
                // Many tiles, with the Tamagotchi strip on and off, at 100 and 150%: the tiles and the pager stop at the strip's
                // divider while it shows, the rings sit between it and MAIN, and every page is reached; off, they reach MAIN.
                Func<bool> stripWas = RingStripFor;
                try
                {
                    foreach (int percent in new[] { 100, 125, 150 })
                        foreach (bool strip in new[] { false, true })
                        {
                            RingStripFor = delegate { return strip; };
                            LayoutScale((int)Math.Round(96 * percent / 100f), 100);
                            toolFirst = 0;
                            FillTools();
                            Place();
                            Application.DoEvents();
                            int shownCount = ToolsShowing().Count, perPage = TilesShown, pages = (shownCount + perPage - 1) / perPage;
                            if (strip && percent == 125)
                                using (Bitmap full = new Bitmap(Width, Height))
                                {
                                    DrawToBitmap(full, new Rectangle(Point.Empty, full.Size));
                                    full.Save(System.IO.Path.Combine(output, "tools-full-125.png"), System.Drawing.Imaging.ImageFormat.Png);
                                }
                            string at = (strip ? "strip on" : "strip off") + " at " + percent + "%";
                            // The slide at this size: the next page a page's width beside, its tiles the size of these.
                            if (pages > 1)
                            {
                                Point scaledFrom = toolTiles[0].PointToScreen(new Point(toolTiles[0].Width / 2, toolTiles[0].Height / 2));
                                SwipePress(scaledFrom, 0);
                                SwipeMove(new Point(scaledFrom.X - Scaled(60), scaledFrom.Y), 200);
                                bool slid = sideTiles[0].Visible && sideTiles[0].Size == toolTiles[0].Size && sideTiles[0].Left == toolTiles[0].Left + SlideWidth && sideTiles[0].Top == toolTiles[0].Top;
                                SwipeCancel();
                                if (!slid) wrong.Add(at + ": the next page didn't slide in beside (" + sideTiles[0].Bounds + " against " + toolTiles[0].Bounds + ", " + SlideWidth + ")");
                            }
                            int lastShown = -1;
                            for (int i = 0; i < toolTiles.Length; i++) if (toolTiles[i].Visible) lastShown = i;
                            if (lastShown < 0 || toolTiles[lastShown].Bottom > Scaled(ToolsBottom) || toolBack.Bottom > Scaled(ToolsBottom)) wrong.Add(at + ": the tiles or the pager run past " + (strip ? "the strip" : "CAPRI"));
                            if (lastShown == perPage - 1 && Math.Abs(toolBack.Top - toolTiles[lastShown].Bottom - Scaled(RowGap)) > 2)
                                wrong.Add(at + ": a gap opened below the tools");
                            int launcherHeight = NeonTall();
                            float installWas = voiceFilled;
                            try
                            {
                                voiceFilled = installWas < 0 ? 0 : -1;
                                if (NeonTall() != launcherHeight) wrong.Add(at + ": hidden voice setup resized the launcher");
                            }
                            finally { voiceFilled = installWas; }
                            string rings = RingStripText;
                            if (strip != (rings != null)) wrong.Add(at + ": the strip " + (strip ? "isn't" : "is") + " shown");
                            if (strip && (stripRings[0].Top < Scaled(StripTop) || stripRings[0].Bottom > Scaled(NeonTop) || stripRings[stripRings.Count - 1].Right > Scaled(Wide))) wrong.Add(at + ": the rings sit outside the strip (" + stripRings[0].Bounds + ")");
                            // A lay-out alone, with the strip last filled for a MAIN lower down (her interests note, a hearing note):
                            // the strip comes back above MAIN where it is now.
                            if (strip)
                            {
                                toolTop[stripHead] = NeonTop - 20;
                                foreach (PetRingControl ring in stripRings) toolTop[ring] = NeonTop + 10;
                                Arrange(expanded);
                                if (stripHead.Top != Scaled(StripTop) || stripRings[0].Top != Scaled(StripTop + StripRingsBelow)) wrong.Add(at + ": a lay-out left the strip where CAPRI was before (" + stripRings[0].Bounds + ")");
                            }
                            int reached = 1;
                            while (!toolNext.Dimmed && reached < pages + 2) { toolNext.PerformClick(); reached++; }
                            if (reached != pages || !toolPage.Text.StartsWith("Page " + pages + " of " + pages, StringComparison.Ordinal)) wrong.Add(at + ": " + reached + " of " + pages + " pages reached (" + toolPage.Text + ")");
                            using (Bitmap picture = new Bitmap(Width, Height))
                            {
                                DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                                picture.Save(System.IO.Path.Combine(output, "tools-paging-" + (strip ? "strip" : "plain") + "-" + percent + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                }
                finally
                {
                    RingStripFor = stripWas;
                    LayoutScale(0, 0);
                    toolFirst = 0;
                    FillTools();
                    Place();
                }
                ExtraTools.Clear();
                neonApp.ToolOrder = new List<string>();
                PickSection("homelab");
                if (neonApp.ToolSection != "homelab" || toolSectionKey.Text != "Homelab" || toolTiles[0].Visible) wrong.Add("sections: " + neonApp.ToolSection);
                // The wheel: down to the next section in the dropdown's order, up back, past those with nothing showing; the
                // dropdown names the one it reaches.
                List<Tool> allNow = Tools();
                List<KeyValuePair<string, string>> listed = ToolSectionsListed(allNow);
                List<string> filled = new List<string>(), wheeled = new List<string>();
                foreach (KeyValuePair<string, string> one in listed) if (ShownIn(allNow, one.Key).Count > 0) filled.Add(one.Key);
                if (filled.Count > 1 && filled.Count < listed.Count)
                {
                    PickSection(filled[0]);
                    wheeled.Add(Showing());
                    int when = 1000;
                    for (int i = 0; i < listed.Count; i++) { WheelFor(-120, false, when += 200); if (Showing() != wheeled[wheeled.Count - 1]) wheeled.Add(Showing()); }
                    string atEnd = Showing();
                    // A spun wheel, many notches in one turn or notches close together, moves one section, then rests.
                    WheelFor(120 * filled.Count, false, when += 200);
                    string spun = Showing();
                    WheelFor(120, false, when += 50);
                    string rested = Showing();
                    for (int i = 0; i < filled.Count; i++) WheelFor(120, false, when += 200);
                    string backUp = Showing();
                    // Most of a notch up, then a whole notch down: the turn back starts afresh and moves.
                    WheelFor(100, false, when += 200);
                    WheelFor(-120, false, when += 200);
                    string flipped = Showing();
                    WheelFor(120, false, when += 200);
                    if (string.Join(",", wheeled.ToArray()) != string.Join(",", filled.ToArray()) || atEnd != filled[filled.Count - 1] || spun != filled[filled.Count - 2] || rested != spun || backUp != filled[0] || flipped != filled[1] || Showing() != filled[0] || toolSectionKey.Text != neonApp.SectionName(filled[0]))
                        wrong.Add("the wheel went " + string.Join(", ", wheeled.ToArray()) + ", not the sections with tiles " + string.Join(", ", filled.ToArray()) + "; spun to " + spun + ", then " + rested + "; back up at " + backUp + ", turned back to " + flipped + ", then " + Showing());
                }
                else wrong.Add("the wheel's check wants an empty section among filled ones: " + filled.Count + " filled of " + listed.Count);
                // Homelab with the test build's stand-ins, as run by hand (tools-homelab-standins.png).
                bool standInsWas = HomelabStandIns;
                try
                {
                    HomelabStandIns = true;
                    PickSection("homelab");
                    look("tools-homelab-standins");
                    if (!toolNext.Visible || !toolTiles[0].Visible || toolTiles[0].Shown.Id != "homelab-test-0") wrong.Add("Homelab's stand-ins don't show: " + toolPage.Text);
                }
                finally { HomelabStandIns = standInsWas; FillTools(); }
                // Fun: the pet game while its mod runs, then Music and her four boards, as her Play menu has them, then any
                // tiles a running mod added there (Neoni's house).
                PickSection("fun");
                List<string> fun = new List<string>();
                foreach (ToolTile tile in toolTiles) if (tile.Visible) fun.Add(tile.Shown.Id);
                string funWanted = (neonApp.ModList.PetId != null ? "pet " : "") + "music chess connect_four tic_tac_toe rock_paper_scissors";
                foreach (string added in fun) if (added.StartsWith("tile:", StringComparison.Ordinal)) funWanted += " " + added;
                if (string.Join(" ", fun.ToArray()) != funWanted) wrong.Add("Fun: " + string.Join(" ", fun.ToArray()));
                PickSection("productivity");
                // Each of her tools a fold in Toggles whose switch hides its tile.
                string folds = ToolFolds();
                if (folds != null) wrong.Add(folds);
                ToolStripMenuItem plannerRow = RowOf("planner");
                if (plannerRow != null) plannerRow.PerformClick();
                if (neonApp.ToolOn("planner") || PositionOf("planner") != 0 || toolTiles[0].Visible && toolTiles[0].Shown.Id == "planner") wrong.Add("the planner turned off in Toggles still shows");
                neonApp.SetToolOn("planner", true);
                if (PositionOf("planner") != 1) wrong.Add("the planner turned back on isn't first");
                // Her windows' tiles: CAPRI's six, Utility's two, and Workspace after the Planner.
                foreach (string[] wanted in new[] { new[] { "capri", "toggles colours personality security md_editor memory growth" }, new[] { "utility", "modding streaming" }, new[] { "productivity", "planner project_planner budget workspace" } })
                {
                    PickSection(wanted[0]);
                    List<string> shown = new List<string>();
                    foreach (ToolTile tile in toolTiles) if (tile.Visible) shown.Add(tile.Shown.Id);
                    if (string.Join(" ", shown.ToArray()) != wanted[1]) wrong.Add(wanted[0] + ": " + string.Join(" ", shown.ToArray()));
                }
                Preferences older = new Preferences { ToolSectionList = new[] { "fun|Games", "productivity|Productivity" } }, gone = new Preferences { ToolSectionList = new[] { "fun|Fun" }, WindowSectionsAdded = true };
                Companion.AddWindowSections(older);
                Companion.AddWindowSections(gone);
                if (string.Join(" ", older.ToolSectionList) != "capri|Main fun|Games productivity|Productivity utility|Utility" || !older.WindowSectionsAdded || gone.ToolSectionList.Length != 1)
                    wrong.Add("their own sections didn't get Main and Utility once: " + string.Join(" ", older.ToolSectionList) + " / " + string.Join(" ", gone.ToolSectionList));
                // Her own section is Main on the dropdown and MAIN on the band under TOOLS; a list saved with its old stock name
                // is renamed once, so CAPRI given later stays, as does any other name they gave it; its id stays capri.
                PickSection("capri");
                string stockName = toolSectionKey.Text;
                Preferences savedOld = new Preferences { ToolSectionList = new[] { "capri|CAPRI", "fun|Fun" } }, savedTheirs = new Preferences { ToolSectionList = new[] { "capri|Hers", "fun|Fun" } };
                Companion.NameMainSection(savedOld);
                string renamed = savedOld.ToolSectionList[0];
                savedOld.ToolSectionList = new[] { "capri|CAPRI", "fun|Fun" };
                Companion.NameMainSection(savedOld);
                Companion.NameMainSection(savedTheirs);
                string band = mainBand != null ? mainBand.Shown : "none";
                if (stockName != "Main" || renamed != "capri|Main" || savedOld.ToolSectionList[0] != "capri|CAPRI" || savedTheirs.ToolSectionList[0] != "capri|Hers" || neonApp.SectionId("Main") != "capri" || band != "MAIN")
                    wrong.Add("her own section's name: dropdown " + stockName + ", saved as CAPRI " + renamed + ", CAPRI given later " + savedOld.ToolSectionList[0] + ", saved as theirs " + savedTheirs.ToolSectionList[0] + ", Main finds " + neonApp.SectionId("Main") + ", the band " + band);
                // Two mods' own tiles in Fun, as the block placer and Neoni add theirs: one asks for an icon she hasn't got.
                AddModTile("standin-blocks", "Block placer", "cube", delegate { });
                AddModTile("standin-neoni", "Neoni", "house", delegate { });
                AddModTile("standin-map", "MapMaker", "mapmaker", delegate { });
                foreach (string section in new[] { "capri", "learning", "productivity", "fun", "utility" })
                {
                    PickSection(section);
                    foreach (int percent in new[] { 100, 150 })
                    {
                        LayoutScale(96, percent, false);
                        FillTools();
                        Application.DoEvents();
                        string crowded = Overlap();
                        if (crowded != null) wrong.Add(section + " at " + percent + "%: " + crowded);
                        using (Bitmap picture = new Bitmap(Width, Height))
                        {
                            DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
                            picture.Save(Path.Combine(output, "tools-" + section + "-" + percent + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        // Every tile as painted, mods' too: no name cut while two lines hold it, SOON off the drawing, the
                        // drawing inside the frame, 3 over its name box, filling its box on one side unless SOON shrank it.
                        foreach (ToolTile tile in toolTiles)
                        {
                            if (!tile.Visible || tile.Shown == null) continue;
                            string said = string.Join(" / ", tile.NameShown);
                            if (said.Contains("...")) wrong.Add(section + " at " + percent + "%: " + tile.Text + " was cut to " + said);
                            if (!tile.SoonClear) wrong.Add(section + " at " + percent + "%: SOON touches " + tile.Text + "'s drawing (" + tile.InkShown + ")");
                            if (tile.Text == "Rock, paper, scissors" && tile.NameShown.Length != 2) wrong.Add(section + " at " + percent + "%: " + tile.Text + " isn't on two lines (" + said + ")");
                            float u = tile.Height / (float)Tile, frame = 2 * Math.Max(1f, u);
                            RectangleF drawn = tile.InkShown;
                            if (drawn.Left < frame - 0.5f || drawn.Top < frame - 0.5f || drawn.Right > tile.Width - frame + 0.5f || drawn.Bottom > tile.Height - frame + 0.5f)
                                wrong.Add(section + " at " + percent + "%: " + tile.Text + "'s drawing leaves its frame (" + drawn + " in " + tile.Size + ")");
                            if (Math.Abs(tile.NameBox.Top - 3 * u - drawn.Bottom) > 0.5f) wrong.Add(section + " at " + percent + "%: " + tile.Text + "'s drawing ends " + (tile.NameBox.Top - drawn.Bottom) + " over its name, not 3");
                            if (tile.Shown.Soon) continue;
                            float boxWide = tile.Width - 12 * u, boxTall = tile.NameBox.Top - 7 * u;
                            if (drawn.Width > boxWide + 0.5f || drawn.Height > boxTall + 0.5f || drawn.Width < boxWide - 0.5f && drawn.Height < boxTall - 0.5f)
                                wrong.Add(section + " at " + percent + "%: " + tile.Text + "'s drawing is " + drawn.Size + ", not filling its " + boxWide + " x " + boxTall + " box on one side");
                        }
                    }
                }
                // One deterministic proof sheet for the complete icon vocabulary. Each cell shows the active mark at
                // tile size and its smaller greyed/SOON state. A missing drawing or one touching its bitmap edge fails.
                const int iconColumns = 5, iconCellWide = 138, iconCellHigh = 82;
                int iconRows = (ToolIcon.Kinds.Length + iconColumns - 1) / iconColumns;
                Color iconUnder = Neon.Field;
                using (Bitmap gallery = new Bitmap(iconColumns * iconCellWide, iconRows * iconCellHigh))
                using (Graphics sheet = Graphics.FromImage(gallery))
                using (Font label = Type(7f))
                {
                    sheet.Clear(iconUnder);
                    sheet.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    HashSet<string> seenKinds = new HashSet<string>(StringComparer.Ordinal);
                    HashSet<string> clearKinds = new HashSet<string>(new[]
                    {
                        "mail", "pet", "music", "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors"
                    }, StringComparer.Ordinal);
                    for (int i = 0; i < ToolIcon.Kinds.Length; i++)
                    {
                        string kind = ToolIcon.Kinds[i];
                        if (!seenKinds.Add(kind)) wrong.Add("the icon inventory names " + kind + " twice");
                        if (!ToolIcon.HasTexture(kind)) wrong.Add(kind + " has no embedded textured icon");
                        if (clearKinds.Contains(kind) && ToolIcon.OpaqueDarkPixels(kind) > 0)
                            wrong.Add(kind + " still has an opaque black matte");
                        if (kind == "store" && ToolIcon.FilledTopCornerPixels(kind) > 0)
                            wrong.Add("store still has a rectangular background filling its transparent top corners");
                        List<Rectangle> floats = ToolIcon.Floating(kind);
                        if (floats.Count > 0) wrong.Add(kind + " has " + floats.Count + " part(s) floating apart from its drawing, the first at " + floats[0]);
                        int left = i % iconColumns * iconCellWide, top = i / iconColumns * iconCellHigh;
                        GraphicsState active = sheet.Save();
                        sheet.TranslateTransform(left + 5, top + 1);
                        ToolIcon.Draw(sheet, kind, 56, false, iconUnder);
                        sheet.Restore(active);
                        GraphicsState soonState = sheet.Save();
                        sheet.TranslateTransform(left + 82, top + 13);
                        ToolIcon.Draw(sheet, kind, 32, true, iconUnder);
                        sheet.Restore(soonState);
                        TextRenderer.DrawText(sheet, kind.Replace('_', ' '), label,
                            new Rectangle(left + 3, top + 56, iconCellWide - 6, 22), Neon.Rose,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                        using (Bitmap probe = new Bitmap(64, 64))
                        using (Graphics probeGraphics = Graphics.FromImage(probe))
                        {
                            bool petNeed = Array.IndexOf(Array.ConvertAll(PetStats.Names, PetRingControl.Picture), kind) >= 0;
                            float probeSize = 44;
                            probeGraphics.Clear(iconUnder);
                            probeGraphics.TranslateTransform((64 - probeSize) / 2, (64 - probeSize) / 2);
                            ToolIcon.Draw(probeGraphics, kind, probeSize, false, iconUnder);
                            int ink = 0; bool edgeInk = false;
                            for (int y = 0; y < probe.Height; y++) for (int x = 0; x < probe.Width; x++)
                            {
                                Color pixel = probe.GetPixel(x, y);
                                bool changed = pixel.ToArgb() != iconUnder.ToArgb();
                                if (changed) ink++;
                                if (changed && (x < 3 || y < 3 || x >= probe.Width - 3 || y >= probe.Height - 3)) edgeInk = true;
                            }
                            if (ink < 90) wrong.Add(kind + " is blank or too slight (" + ink + " pixels)");
                            if (edgeInk) wrong.Add(kind + " is clipped at its icon edge");
                            // A need's picture drawn 68 across its 58 column, 3 over its 8 high boxes in a 64 high cell.
                            RectangleF drawn = ToolIcon.Ink(kind);
                            if (petNeed && (5 - drawn.Left * 68 > 0 || drawn.Right * 68 - 5 > 58 || drawn.Height * 68 + 11 > 64))
                                wrong.Add(kind + " doesn't fit its Tamagotchi need column (" + drawn + ")");
                        }
                    }

                    // A stand-in square with a speck far off and a dot near: only the speck floats.
                    using (Bitmap standIn = new Bitmap(256, 256, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics paint = Graphics.FromImage(standIn))
                        {
                            paint.Clear(Color.Transparent);
                            paint.FillRectangle(Brushes.White, 40, 40, 160, 160);
                            paint.FillRectangle(Brushes.White, 240, 120, 6, 6);
                            paint.FillRectangle(Brushes.White, 204, 100, 4, 4);
                        }
                        List<Rectangle> standFloats = ToolIcon.Floating(standIn);
                        if (standFloats.Count != 1 || standFloats[0] != new Rectangle(240, 120, 6, 6))
                            wrong.Add("a stand-in's far speck: " + standFloats.Count + " floating, " + (standFloats.Count > 0 ? standFloats[0].ToString() : "none"));
                    }
                    // The recut icons on their tiles at 100%, and the designer's Store as a mod's tile draws it, pictured (tools-icon-tiles.png).
                    string[,] recut = { { "Budget", "budget" }, { "Workspace", "workspace" }, { "Block placer", "plugin" }, { "Streaming", "streaming" }, { "Growth", "growth" }, { "Languages", "languages" }, { "Store", "store" } };
                    LayoutScale(96, 100, false);
                    using (Bitmap tiles = new Bitmap(recut.GetLength(0) * (Tile + TileGap) + TileGap, Tile + 2 * TileGap))
                    {
                        using (Graphics paper = Graphics.FromImage(tiles)) paper.Clear(Neon.Ground);
                        for (int i = 0; i < recut.GetLength(0); i++)
                            using (ToolTile shown = new ToolTile { Font = toolTiles[0].Font, Seated = true, Filled = true, Size = new Size(Tile, Tile), Text = recut[i, 0] })
                            {
                                shown.Shown = new Tool { Id = "look-" + recut[i, 1], Short = recut[i, 0], Full = recut[i, 0], Icon = recut[i, 1] };
                                shown.DrawToBitmap(tiles, new Rectangle(TileGap + i * (Tile + TileGap), TileGap, Tile, Tile));
                            }
                        tiles.Save(Path.Combine(output, "tools-icon-tiles.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    LayoutScale(96, 150, false);
                    gallery.Save(Path.Combine(output, "mainframe-tool-icons.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                // A pet tile's picture drawn 72 on its 58 by 74 tile: inside the frame, 3 over its 18 of name box and foot.
                foreach (string seated in new[] { "feed", "gift", "pat", "play", "cleanliness" })
                {
                    RectangleF drawn = ToolIcon.Ink(seated);
                    if (drawn.Height * 72 + 3 + 18 > 72 || drawn.Width * 72 > 54) wrong.Add(seated + " doesn't fit its Tamagotchi tile (" + drawn + ")");
                }
                // The strip above MAIN draws the same need cells at its own width: each picture, 3 over its boxes, fits its cell.
                foreach (PetRingControl stripCell in stripRings)
                {
                    float stripScale = stripCell.Width / (float)PetNeedWide;
                    RectangleF drawn = ToolIcon.Ink(PetRingControl.Picture(stripCell.Need));
                    if ((drawn.Height * 68 + 11) * stripScale > stripCell.Height + 0.5f) wrong.Add("the " + stripCell.Need + " need in the strip above MAIN cuts its picture's top (" + stripCell.Size + ")");
                }
                if (stripRings.Count != PetStats.Names.Length) wrong.Add("the strip above MAIN has " + stripRings.Count + " needs, not " + PetStats.Names.Length);
                if (PetRingControl.Picture("fullness") != "feed") wrong.Add("the food need ring draws " + PetRingControl.Picture("fullness") + ", not the feed bowl");
            }
            finally
            {
                ExtraTools.Clear();
                DropModTiles("standin-blocks");
                DropModTiles("standin-neoni");
                DropModTiles("standin-map");
                for (int i = 0; i < onWas.Length; i++) neonApp.SetToolOn(OwnTools[i, 0], onWas[i]);
                neonApp.ToolSection = sectionWas;
                neonApp.ToolOrder = orderWas;
                LayoutScale(0, 0);
                FillTools();
                WindowState = stateWas;
                if (!shownWas) Hide();
            }
            if (wrong.Count > 0) throw new Exception("TOOLS went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS tool icons: no part of any drawing floats apart from it (its art recut: budget, workspace, languages, plugin, streaming, growth; store the designer's, clean of black and its corners clear), a stand-in's far speck found; the recut icons on their tiles in tools-icon-tiles.png");
            checks.Add("PASS Each of her tools has a switch row in its section's Sec: fold in Toggles that hides its tile while installed (the circuit designer's with its package line)");
            checks.Add("PASS Every built-in Mainframe tool icon renders from the shared textured cyberpunk family, stays inside its box and has an active and greyed/SOON proof in mainframe-tool-icons.png; the food need draws the feed bowl, and every need picture fits its 58 px column over its boxes and its cell in the strip above MAIN, and every pet tile picture fits its tile over its name");
            checks.Add("PASS TOOLS on the front page at today's width: tiles three to a row, Productivity with the Planner, Learning with Circuit designer and Coding teacher greyed with SOON, Fun with Music and her four boards (the pet game while it runs), Main (once CAPRI, renamed once, its id still capri, a name they give it later kept) with Toggles, Colours, Personality, Security, MD editor, Memory and Growth, Utility with Modding and Streaming, Workspace after the Planner, Main and Utility added once to sections they set before, no tile dragged or moved there (Toggles orders them), a quick click opening, a press held past 100 ms and moved swiping the page with the tiles following, the next or the previous page sliding in beside the tiles a page's width off, both cut at the tiles' room, the new page gliding home on a turn and the page gliding back when let go short, at 100 and 150%, nothing sliding in toward no page, a glide stopped by a press (opening nothing), the wheel, a fill or another page with no tile left on it, a fast flick or past half the width turning it from a tile or the gap, a flick several drag widths long turning it at once and a slow short drag settling back, the tiles back when the button comes up elsewhere or the capture goes, up and down on the tiles or between them moving the section with the tiles kept in their room, a real press losing its capture opening nothing, the right button let go mid-press ending nothing, the wheel moving one section a notch with a rest between in the dropdown's order past empty ones, a turn back starting afresh, the tilt turning the page, a box keeping its own wheel, the gap the swipe's on one page or many, never on Mods, the ground outside the tiles moving the window, paged Back | Page N of M | Next above MAIN only when they don't fit, a new section starting at page 1; no overlaps at 100 or 150%; every tile's drawing, mods' tiles too, inside its frame, 3 over its name and filling its box on one side (tools-<section>-*.png)");
        }

        // A section picked from TOOLS' dropdown, by its id.
        private void PickSection(string id)
        {
            string named = neonApp.SectionName(id);
            foreach (ToolStripItem item in toolSectionMenu.Items) if (item.Text == named) { item.PerformClick(); return; }
        }

        // Her tool's row in its Sec: fold in her Toggles menu.
        private ToolStripMenuItem RowOf(string id)
        {
            neonApp.SectionsChanged();
            foreach (ToolStripItem one in neonApp.TogglesMenu.DropDownItems)
            {
                ToolStripMenuItem fold = one as ToolStripMenuItem;
                if (fold == null || !(fold.Tag is string) || !((string)fold.Tag).StartsWith(SecTag, StringComparison.Ordinal)) continue;
                foreach (ToolStripItem row in fold.DropDownItems) if (Equals(row.Tag, "tool:" + id)) return row as ToolStripMenuItem;
            }
            return null;
        }

        // Each of her tools a switch row in its section's Sec: fold, ticked as it is; the circuit designer's with its package line.
        private string ToolFolds()
        {
            List<string> wrong = new List<string>();
            for (int i = 0; i < OwnTools.GetLength(0); i++)
            {
                ToolStripMenuItem row = RowOf(OwnTools[i, 0]);
                if (row == null) { wrong.Add("no row for " + OwnTools[i, 1]); continue; }
                typeof(ToolStripDropDownItem).GetMethod("OnDropDownShow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(row.OwnerItem, new object[] { EventArgs.Empty });
                if (row.Checked != neonApp.ToolOn(OwnTools[i, 0])) wrong.Add(OwnTools[i, 1] + "'s switch isn't ticked as it is");
            }
            ToolStripMenuItem circuit = RowOf("circuit");
            if (circuit == null || circuit.DropDownItems.Count < 1 || !Equals(circuit.DropDownItems[0].Tag, TextTag)) wrong.Add("the circuit designer's row has no package line");
            return wrong.Count == 0 ? null : string.Join("; ", wrong.ToArray());
        }
#endif

        // "Page N of M", one wording for TOOLS and the Mods list.
        internal static string PageText(int first, int total, int size)
        {
            return "Page " + (first / Math.Max(1, size) + 1) + " of " + Math.Max(1, (total - 1) / Math.Max(1, size) + 1);
        }

        // A tool's icon in her palette, from the planner's notes with a joystick to a plug; her windows' too: switches, a
        // palette, a brain, a shield, an .md page, a memory stick, a cog, a screen going live and a terminal.
        internal static class ToolIcon
        {
            // One inventory for the built-in family. A plug-in may ask for another word; that deliberately gets the
            // plug mark rather than an empty tile.
            internal static readonly string[] Kinds =
            {
                "planner", "project_planner", "mapmaker", "house", "store", "coop", "books", "chip", "mail", "code", "pet",
                "feed", "fullness", "gift", "pat", "play", "energy", "stimulation", "social", "comfort", "cleanliness",
                "music", "chess", "connect_four", "tic_tac_toe", "rock_paper_scissors", "toggles", "colours", "personality",
                "growth", "security", "md", "memory", "modding", "streaming", "budget", "languages", "workspace", "plugin"
            };

            private static readonly object TextureGate = new object();
            private static readonly Dictionary<string, Bitmap> Textures = new Dictionary<string, Bitmap>(StringComparer.Ordinal);

            private static Bitmap Texture(string kind)
            {
                lock (TextureGate)
                {
                    Bitmap found;
                    if (Textures.TryGetValue(kind, out found)) return found;
                    using (Stream source = OwnFiles.Both.GetManifestResourceStream("Neon.ToolIcon." + kind + ".png"))
                    {
                        if (source == null) return null;
                        using (Bitmap loaded = new Bitmap(source)) found = new Bitmap(loaded);
                    }
                    Textures[kind] = found;
                    return found;
                }
            }

            internal static bool HasTexture(string kind) { return Texture(kind) != null; }

#if CHECKS
            // Parts of an icon's drawing floating apart from it, by their boxes: the 8-connected parts of alpha over 24 under
            // 3% of its ink, more than 8 of 256 from the box of the rest. A built-in icon has none; its art is recut.
            internal static List<Rectangle> Floating(string kind) { Bitmap texture = Texture(kind); return texture == null ? new List<Rectangle>() : Floating(texture); }

            internal static List<Rectangle> Floating(Bitmap texture)
            {
                int w = texture.Width, h = texture.Height, ink = 0;
                int[] pixels = new int[w * h], part = new int[w * h], stack = new int[w * h];
                Rectangle all = new Rectangle(0, 0, w, h);
                System.Drawing.Imaging.BitmapData bits = texture.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try { for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), pixels, y * w, w); }
                finally { texture.UnlockBits(bits); }
                List<int> sizes = new List<int> { 0 };
                List<Rectangle> boxes = new List<Rectangle> { Rectangle.Empty };
                for (int start = 0; start < pixels.Length; start++)
                {
                    if (part[start] != 0 || ((pixels[start] >> 24) & 0xff) <= 24) continue;
                    int id = sizes.Count, count = 0, top = 0, left = w, right = -1, upper = h, lower = -1;
                    part[start] = id;
                    stack[top++] = start;
                    while (top > 0)
                    {
                        int at = stack[--top], x = at % w, y = at / w;
                        count++;
                        left = Math.Min(left, x); right = Math.Max(right, x); upper = Math.Min(upper, y); lower = Math.Max(lower, y);
                        for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int next = ny * w + nx;
                            if (part[next] != 0 || ((pixels[next] >> 24) & 0xff) <= 24) continue;
                            part[next] = id;
                            stack[top++] = next;
                        }
                    }
                    sizes.Add(count);
                    boxes.Add(Rectangle.FromLTRB(left, upper, right + 1, lower + 1));
                    ink += count;
                }
                // The big parts, then any small one within the gap of them, until none more joins; the rest float.
                bool[] keep = new bool[sizes.Count];
                Rectangle box = Rectangle.Empty;
                for (int id = 1; id < sizes.Count; id++)
                    if (sizes[id] >= 0.03f * ink) { keep[id] = true; box = box.IsEmpty ? boxes[id] : Rectangle.Union(box, boxes[id]); }
                List<Rectangle> floating = new List<Rectangle>();
                if (box.IsEmpty) return floating;
                for (bool joined = true; joined; )
                {
                    joined = false;
                    Rectangle near = Rectangle.Inflate(box, 8 * w / 256, 8 * h / 256);
                    for (int id = 1; id < sizes.Count; id++)
                        if (!keep[id] && near.IntersectsWith(boxes[id])) { keep[id] = true; box = Rectangle.Union(box, boxes[id]); joined = true; }
                }
                for (int id = 1; id < sizes.Count; id++) if (!keep[id]) floating.Add(boxes[id]);
                return floating;
            }
#endif

            internal static int OpaqueDarkPixels(string kind)
            {
                Bitmap texture = Texture(kind);
                if (texture == null) return 0;
                int count = 0;
                for (int y = 0; y < texture.Height; y++) for (int x = 0; x < texture.Width; x++)
                {
                    Color pixel = texture.GetPixel(x, y);
                    if (pixel.A >= 16 && Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) <= 8) count++;
                }
                return count;
            }

            // Store contains legitimate graphite-black portal parts. Its rejected asset instead had an inset square
            // behind the drawing, so test the two top corners of the alpha bounds where this arch must be transparent.
            internal static int FilledTopCornerPixels(string kind)
            {
                Bitmap texture = Texture(kind);
                if (texture == null) return 0;
                int left = texture.Width, top = texture.Height, right = -1, bottom = -1;
                for (int y = 0; y < texture.Height; y++) for (int x = 0; x < texture.Width; x++)
                {
                    if (texture.GetPixel(x, y).A < 16) continue;
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
                if (right < left || bottom < top) return 0;
                int side = Math.Max(2, Math.Min(right - left + 1, bottom - top + 1) / 8), count = 0;
                for (int y = top; y < Math.Min(top + side, texture.Height); y++)
                    for (int x = left; x < Math.Min(left + side, texture.Width); x++)
                        if (texture.GetPixel(x, y).A >= 16) count++;
                for (int y = top; y < Math.Min(top + side, texture.Height); y++)
                    for (int x = Math.Max(left, right - side + 1); x <= right; x++)
                        if (texture.GetPixel(x, y).A >= 16) count++;
                return count;
            }

            private static readonly Dictionary<string, RectangleF> Inks = new Dictionary<string, RectangleF>(StringComparer.Ordinal);

            // Where an icon's drawing is within its square, 0 to 1 each way: its art leaves its own room round it, so a
            // picture set by this sits as tightly as any other. A drawn mark without a texture takes its whole square.
            internal static RectangleF Ink(string kind)
            {
                if (kind == "brain") kind = "personality";
                else if (kind == "shield") kind = "security";
                else if (kind == "radar") kind = "growth";
                if (Array.IndexOf(Kinds, kind ?? "") < 0) kind = "plugin";
                lock (TextureGate)
                {
                    RectangleF found;
                    if (Inks.TryGetValue(kind, out found)) return found;
                    found = new RectangleF(0, 0, 1, 1);
                    Bitmap texture = Texture(kind);
                    if (texture != null)
                    {
                        Rectangle all = new Rectangle(0, 0, texture.Width, texture.Height);
                        System.Drawing.Imaging.BitmapData bits = texture.LockBits(all, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        int[] row = new int[texture.Width];
                        int left = texture.Width, top = texture.Height, right = -1, bottom = -1;
                        try
                        {
                            for (int y = 0; y < texture.Height; y++)
                            {
                                System.Runtime.InteropServices.Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row, 0, row.Length);
                                for (int x = 0; x < row.Length; x++)
                                    if (((row[x] >> 24) & 0xff) > 24) { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = y; }
                            }
                        }
                        finally { texture.UnlockBits(bits); }
                        if (right >= 0) found = RectangleF.FromLTRB(left / (float)all.Width, top / (float)all.Height, (right + 1) / (float)all.Width, (bottom + 1) / (float)all.Height);
                    }
                    Inks[kind] = found;
                    return found;
                }
            }

            private static bool DrawTexture(Graphics g, string kind, float size, bool greyed)
            {
                Bitmap texture = Texture(kind);
                if (texture == null) return false;
                GraphicsState state = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                RectangleF target = new RectangleF(0, 0, size, size);
                if (!greyed) g.DrawImage(texture, target);
                else
                {
                    float[][] values =
                    {
                        new[] { .30f, .30f, .30f, 0f, 0f },
                        new[] { .59f, .59f, .59f, 0f, 0f },
                        new[] { .11f, .11f, .11f, 0f, 0f },
                        new[] { 0f, 0f, 0f, .42f, 0f },
                        new[] { 0f, 0f, 0f, 0f, 1f }
                    };
                    using (System.Drawing.Imaging.ImageAttributes faded = new System.Drawing.Imaging.ImageAttributes())
                    {
                        faded.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(values));
                        g.DrawImage(texture, Rectangle.Round(target), 0, 0, texture.Width, texture.Height, GraphicsUnit.Pixel, faded);
                    }
                }
                g.Restore(state);
                return true;
            }

            // An opaque blend keeps custom themes exact even on a layered window and gives every mark the same quiet,
            // filled token behind its stronger cyan and hot details.
            private static Color Blend(Color under, Color over, int overPart)
            {
                int back = 255 - overPart;
                return Color.FromArgb((under.R * back + over.R * overPart) / 255,
                    (under.G * back + over.G * overPart) / 255, (under.B * back + over.B * overPart) / 255);
            }

            // Drawn s across at the origin, greyed for a tool not out yet; under is what it sits on.
            internal static void Draw(Graphics g, string Kind, float s, bool greyed, Color under)
            {
                // Old saved plug-ins may still ask for the former implementation words. Built-in tiles are authored
                // from their displayed names, so the current inventory and gallery never design through these aliases.
                if (Kind == "brain") Kind = "personality";
                else if (Kind == "shield") Kind = "security";
                else if (Kind == "radar") Kind = "growth";
                if (Array.IndexOf(Kinds, Kind) < 0) Kind = "plugin";
                if (DrawTexture(g, Kind, s, greyed)) return;
                GraphicsState iconState = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float w = Math.Max(1.5f, s / 20f);
                Color cyanColour = greyed ? Neon.Faint : Neon.Cyan, redColour = greyed ? Neon.Edge : Neon.Hot;
                using (Pen cyan = new Pen(cyanColour, w))
                using (Pen red = new Pen(redColour, w))
                using (Pen etch = new Pen(Blend(under, cyanColour, greyed ? 38 : 72), Math.Max(1f, w * 0.6f)))
                using (Brush dot = new SolidBrush(redColour))
                using (Brush soft = new SolidBrush(Blend(under, cyanColour, greyed ? 22 : 42)))
                using (Brush hotSoft = new SolidBrush(Blend(under, redColour, greyed ? 22 : 64)))
                {
                    cyan.StartCap = cyan.EndCap = red.StartCap = red.EndCap = LineCap.Square;
                    cyan.LineJoin = red.LineJoin = LineJoin.Miter;
                    if (Kind == "planner" || Kind == "project_planner")
                    {
                        bool game = Kind == "planner";
                        if (game)
                        {
                            // GAME PLANNER: a branching mission route whose hot beacon marks the chosen decision.
                            g.DrawLines(cyan, new[] { new PointF(s*.08f,s*.76f), new PointF(s*.25f,s*.76f), new PointF(s*.39f,s*.60f), new PointF(s*.56f,s*.60f), new PointF(s*.72f,s*.40f), new PointF(s*.92f,s*.40f) });
                            g.DrawLines(cyan, new[] { new PointF(s*.39f,s*.60f), new PointF(s*.55f,s*.82f), new PointF(s*.82f,s*.82f) });
                            g.DrawLines(etch, new[] { new PointF(s*.25f,s*.76f), new PointF(s*.25f,s*.28f), new PointF(s*.53f,s*.28f) });
                            foreach (PointF p in new[] { new PointF(.25f,.76f), new PointF(.39f,.60f), new PointF(.72f,.40f), new PointF(.55f,.82f) })
                            { g.DrawPolygon(p.X == .39f ? red : cyan, new[] { new PointF(s*p.X,s*(p.Y-.055f)), new PointF(s*(p.X+.055f),s*p.Y), new PointF(s*p.X,s*(p.Y+.055f)), new PointF(s*(p.X-.055f),s*p.Y) }); }
                            g.FillPolygon(hotSoft, new[] { new PointF(s*.53f,s*.12f), new PointF(s*.63f,s*.28f), new PointF(s*.53f,s*.44f), new PointF(s*.43f,s*.28f) });
                            g.DrawPolygon(red, new[] { new PointF(s*.53f,s*.12f), new PointF(s*.63f,s*.28f), new PointF(s*.53f,s*.44f), new PointF(s*.43f,s*.28f) });
                        }
                        else
                        {
                            // PROJECT PLANNER: parallel workstreams pass milestone gantries and merge at delivery.
                            foreach (float y in new[] { .28f,.50f,.72f }) g.DrawLine(cyan, s*.08f,s*y,s*.90f,s*y);
                            foreach (float x in new[] { .28f,.53f,.76f })
                            { g.DrawLine(etch,s*x,s*.18f,s*x,s*.82f); g.DrawPolygon(x == .53f ? red : cyan, new[] { new PointF(s*x,s*.20f), new PointF(s*(x+.07f),s*.28f), new PointF(s*x,s*.36f), new PointF(s*(x-.07f),s*.28f) }); }
                            g.DrawLines(red, new[] { new PointF(s*.53f,s*.50f), new PointF(s*.68f,s*.50f), new PointF(s*.76f,s*.61f), new PointF(s*.90f,s*.61f) });
                            g.FillRectangle(dot,s*.87f,s*.58f,s*.07f,s*.07f);
                        }
                    }
                    else if (Kind == "house")
                    {
                        // HOME: Neoni's inhabitable digital house, shown as a little holographic cutaway on its grid.
                        PointF[] baseRoom = { new PointF(s*.50f,s*.94f), new PointF(s*.92f,s*.72f), new PointF(s*.50f,s*.50f), new PointF(s*.08f,s*.72f) };
                        g.FillPolygon(soft, baseRoom); g.DrawPolygon(cyan, baseRoom);
                        g.DrawLines(cyan, new[] { new PointF(s*.16f,s*.69f), new PointF(s*.16f,s*.34f), new PointF(s*.50f,s*.12f), new PointF(s*.84f,s*.34f), new PointF(s*.84f,s*.69f) });
                        g.DrawLines(cyan, new[] { new PointF(s*.16f,s*.34f), new PointF(s*.50f,s*.54f), new PointF(s*.84f,s*.34f) });
                        g.DrawLine(etch,s*.50f,s*.54f,s*.50f,s*.94f);
                        g.DrawPolygon(red,new[] { new PointF(s*.57f,s*.60f), new PointF(s*.72f,s*.52f), new PointF(s*.72f,s*.73f), new PointF(s*.57f,s*.81f) });
                        g.FillRectangle(dot,s*.28f,s*.50f,s*.08f,s*.08f);
                        g.DrawLines(red,new[] { new PointF(s*.07f,s*.83f), new PointF(s*.19f,s*.89f), new PointF(s*.31f,s*.83f) });
                    }
                    else if (Kind == "store")
                    {
                        // One cube moves between the store and the player.
                        g.DrawLines(cyan,new[] { new PointF(s*.14f,s*.88f), new PointF(s*.14f,s*.28f), new PointF(s*.31f,s*.12f), new PointF(s*.69f,s*.12f), new PointF(s*.86f,s*.28f), new PointF(s*.86f,s*.88f) });
                        g.DrawLine(cyan,s*.14f,s*.66f,s*.86f,s*.66f);
                        g.DrawPolygon(cyan,new[] { new PointF(s*.50f,s*.34f),new PointF(s*.65f,s*.42f),new PointF(s*.50f,s*.50f),new PointF(s*.35f,s*.42f) });
                        g.DrawLines(cyan,new[] { new PointF(s*.35f,s*.42f),new PointF(s*.35f,s*.57f),new PointF(s*.50f,s*.65f),new PointF(s*.65f,s*.57f),new PointF(s*.65f,s*.42f) });
                        g.DrawArc(red,s*.27f,s*.22f,s*.46f,s*.50f,202,82); g.DrawArc(red,s*.27f,s*.22f,s*.46f,s*.50f,22,82);
                        g.FillRectangle(dot,s*.47f,s*.79f,s*.06f,s*.06f);
                    }
                    else if (Kind == "coop")
                    {
                        // COOP: a monitored habitat pod with a live core and environmental telemetry.
                        g.DrawPolygon(cyan,new[] { new PointF(s*.26f,s*.18f),new PointF(s*.74f,s*.18f),new PointF(s*.88f,s*.34f),new PointF(s*.82f,s*.82f),new PointF(s*.18f,s*.82f),new PointF(s*.12f,s*.34f) });
                        g.DrawArc(cyan,s*.29f,s*.32f,s*.42f,s*.40f,180,180); g.DrawLine(cyan,s*.29f,s*.52f,s*.71f,s*.52f);
                        g.FillEllipse(hotSoft,s*.41f,s*.38f,s*.18f,s*.25f); g.DrawEllipse(red,s*.41f,s*.38f,s*.18f,s*.25f);
                        g.DrawLines(etch,new[] { new PointF(s*.23f,s*.25f),new PointF(s*.35f,s*.25f),new PointF(s*.41f,s*.31f) });
                        foreach(float x in new[] {.31f,.50f,.69f}) g.FillRectangle(dot,s*(x-.025f),s*.73f,s*.05f,s*.05f);
                    }
                    else if (Kind == "books")
                    {
                        // BOOKS: indexed archive wafers under a search beacon, not physical volumes on a shelf.
                        foreach(float y in new[] {.34f,.50f,.66f}) g.DrawPolygon(y == .50f ? red : cyan,new[] { new PointF(s*.17f,s*y),new PointF(s*.67f,s*(y-.10f)),new PointF(s*.83f,s*y),new PointF(s*.33f,s*(y+.10f)) });
                        g.DrawLine(etch,s*.33f,s*.76f,s*.33f,s*.88f); g.DrawLine(etch,s*.83f,s*.66f,s*.83f,s*.78f);
                        g.DrawLine(red,s*.70f,s*.18f,s*.52f,s*.38f); g.DrawEllipse(red,s*.66f,s*.09f,s*.18f,s*.18f);
                        g.FillRectangle(dot,s*.49f,s*.36f,s*.06f,s*.06f);
                    }
                    else if (Kind == "chip")
                    {
                        // CIRCUIT DESIGNER: an editable open-route PCB maze, not a chip package.
                        g.DrawLines(cyan,new[] { new PointF(s*.08f,s*.18f),new PointF(s*.31f,s*.18f),new PointF(s*.31f,s*.39f),new PointF(s*.57f,s*.39f),new PointF(s*.57f,s*.18f),new PointF(s*.90f,s*.18f) });
                        g.DrawLines(cyan,new[] { new PointF(s*.08f,s*.82f),new PointF(s*.22f,s*.82f),new PointF(s*.22f,s*.57f),new PointF(s*.43f,s*.57f),new PointF(s*.43f,s*.76f),new PointF(s*.76f,s*.76f),new PointF(s*.90f,s*.63f) });
                        g.DrawLines(red,new[] { new PointF(s*.70f,s*.39f),new PointF(s*.82f,s*.51f),new PointF(s*.70f,s*.63f) });
                        foreach(PointF p in new[] { new PointF(.08f,.18f),new PointF(.57f,.18f),new PointF(.22f,.82f),new PointF(.90f,.63f) }) g.DrawEllipse(p.X>.8f?red:cyan,s*(p.X-.035f),s*(p.Y-.035f),s*.07f,s*.07f);
                    }
                    else if (Kind == "mail")
                    {
                        // EMAIL: an encrypted packet in flight between two secured network nodes.
                        foreach(float x in new[] {.14f,.86f}) { g.DrawPolygon(cyan,new[] { new PointF(s*x,s*.26f),new PointF(s*(x+.10f),s*.34f),new PointF(s*x,s*.42f),new PointF(s*(x-.10f),s*.34f) }); g.FillRectangle(dot,s*(x-.025f),s*.315f,s*.05f,s*.05f); }
                        g.DrawLines(cyan,new[] { new PointF(s*.24f,s*.34f),new PointF(s*.40f,s*.34f),new PointF(s*.47f,s*.43f),new PointF(s*.61f,s*.43f),new PointF(s*.70f,s*.34f),new PointF(s*.76f,s*.34f) });
                        g.DrawPolygon(red,new[] { new PointF(s*.42f,s*.58f),new PointF(s*.62f,s*.58f),new PointF(s*.72f,s*.68f),new PointF(s*.52f,s*.68f) });
                        g.DrawLines(etch,new[] { new PointF(s*.08f,s*.74f),new PointF(s*.28f,s*.74f),new PointF(s*.34f,s*.68f) });
                    }
                    else if (Kind == "code")
                    {
                        // CODING TEACHER: a guided learning route with mentor beacon, checkpoints and an error branch.
                        g.DrawLines(cyan,new[] { new PointF(s*.10f,s*.80f),new PointF(s*.29f,s*.80f),new PointF(s*.39f,s*.63f),new PointF(s*.58f,s*.63f),new PointF(s*.70f,s*.43f),new PointF(s*.88f,s*.43f) });
                        g.DrawLines(etch,new[] { new PointF(s*.39f,s*.63f),new PointF(s*.50f,s*.30f),new PointF(s*.66f,s*.30f) });
                        foreach(PointF p in new[] { new PointF(.29f,.80f),new PointF(.58f,.63f),new PointF(.70f,.43f) }) g.DrawEllipse(cyan,s*(p.X-.035f),s*(p.Y-.035f),s*.07f,s*.07f);
                        g.FillPolygon(hotSoft,new[] { new PointF(s*.50f,s*.08f),new PointF(s*.60f,s*.20f),new PointF(s*.50f,s*.32f),new PointF(s*.40f,s*.20f) }); g.DrawPolygon(red,new[] { new PointF(s*.50f,s*.08f),new PointF(s*.60f,s*.20f),new PointF(s*.50f,s*.32f),new PointF(s*.40f,s*.20f) });
                        g.DrawLine(red,s*.78f,s*.68f,s*.90f,s*.80f); g.DrawLine(red,s*.90f,s*.68f,s*.78f,s*.80f);
                    }
                    else if (Kind == "pet")
                    {
                        // TAMAGOTCHI: a synthetic little life emerging from its data cradle.
                        g.DrawArc(cyan,s*.17f,s*.50f,s*.66f,s*.31f,0,180); g.DrawArc(red,s*.23f,s*.55f,s*.54f,s*.23f,180,180);
                        g.FillPolygon(soft,new[] { new PointF(s*.31f,s*.50f),new PointF(s*.25f,s*.28f),new PointF(s*.39f,s*.36f),new PointF(s*.50f,s*.25f),new PointF(s*.61f,s*.36f),new PointF(s*.75f,s*.28f),new PointF(s*.69f,s*.50f) });
                        g.DrawLines(cyan,new[] { new PointF(s*.31f,s*.50f),new PointF(s*.25f,s*.28f),new PointF(s*.39f,s*.36f),new PointF(s*.50f,s*.25f),new PointF(s*.61f,s*.36f),new PointF(s*.75f,s*.28f),new PointF(s*.69f,s*.50f) });
                        g.DrawArc(cyan,s*.31f,s*.34f,s*.38f,s*.31f,0,180);
                        g.FillRectangle(dot,s*.38f,s*.43f,s*.07f,s*.07f); g.FillRectangle(dot,s*.55f,s*.43f,s*.07f,s*.07f);
                        g.DrawLines(red,new[] { new PointF(s*.43f,s*.57f),new PointF(s*.50f,s*.61f),new PointF(s*.57f,s*.57f) });
                    }
                    else if (Kind == "feed")
                    {
                        // FEED: a nutrient packet streams into the life core; all marks remain inside the pet ring.
                        g.DrawPolygon(cyan,new[] { new PointF(s*.26f,s*.25f),new PointF(s*.49f,s*.25f),new PointF(s*.55f,s*.39f),new PointF(s*.32f,s*.39f) });
                        g.DrawLines(red,new[] { new PointF(s*.43f,s*.42f),new PointF(s*.50f,s*.50f),new PointF(s*.50f,s*.61f) });
                        g.FillEllipse(soft,s*.36f,s*.56f,s*.28f,s*.23f); g.DrawEllipse(cyan,s*.36f,s*.56f,s*.28f,s*.23f);
                        foreach(float x in new[] {.43f,.50f,.57f}) g.FillRectangle(dot,s*(x-.018f),s*.49f,s*.036f,s*.036f);
                    }
                    else if (Kind == "fullness")
                    {
                        // FULLNESS: saturation segments fill around one calm centre, not a food bowl.
                        g.FillEllipse(soft,s*.35f,s*.35f,s*.30f,s*.30f); g.DrawEllipse(cyan,s*.35f,s*.35f,s*.30f,s*.30f);
                        for(int i=0;i<8;i++) { double a=-Math.PI/2+i*Math.PI/4; float x=(float)Math.Cos(a),y=(float)Math.Sin(a); g.DrawLine(i<5?cyan:red,s*(.50f+x*.23f),s*(.50f+y*.23f),s*(.50f+x*.31f),s*(.50f+y*.31f)); }
                        g.FillRectangle(dot,s*.46f,s*.46f,s*.08f,s*.08f);
                    }
                    else if (Kind == "gift")
                    {
                        // GIFT: an encrypted reward capsule opens and resolves into particles.
                        g.DrawArc(cyan,s*.22f,s*.20f,s*.56f,s*.38f,180,180); g.DrawArc(red,s*.22f,s*.46f,s*.56f,s*.34f,0,180);
                        g.DrawLine(cyan,s*.22f,s*.39f,s*.40f,s*.50f); g.DrawLine(cyan,s*.78f,s*.39f,s*.60f,s*.50f);
                        foreach(PointF p in new[] { new PointF(.42f,.46f),new PointF(.50f,.35f),new PointF(.58f,.45f),new PointF(.50f,.58f) }) g.FillRectangle(dot,s*(p.X-.025f),s*(p.Y-.025f),s*.05f,s*.05f);
                    }
                    else if (Kind == "pat")
                    {
                        // PAT: a touch field reaches the pet core and returns a warm response pulse.
                        g.FillEllipse(soft,s*.39f,s*.39f,s*.22f,s*.22f); g.DrawEllipse(cyan,s*.39f,s*.39f,s*.22f,s*.22f);
                        g.DrawArc(red,s*.29f,s*.29f,s*.42f,s*.42f,210,120); g.DrawArc(cyan,s*.20f,s*.20f,s*.60f,s*.60f,210,120);
                        g.DrawLines(cyan,new[] { new PointF(s*.23f,s*.29f),new PointF(s*.31f,s*.21f),new PointF(s*.39f,s*.21f) });
                        g.FillRectangle(dot,s*.47f,s*.47f,s*.06f,s*.06f);
                    }
                    else if (Kind == "play")
                    {
                        // PLAY: the life core chases a moving beacon around a compact kinetic orbit.
                        g.DrawArc(cyan,s*.22f,s*.29f,s*.56f,s*.42f,18,304); g.DrawArc(red,s*.27f,s*.20f,s*.46f,s*.60f,138,86);
                        g.FillEllipse(soft,s*.40f,s*.40f,s*.20f,s*.20f); g.DrawEllipse(cyan,s*.40f,s*.40f,s*.20f,s*.20f);
                        g.FillPolygon(dot,new[] { new PointF(s*.71f,s*.26f),new PointF(s*.80f,s*.30f),new PointF(s*.72f,s*.36f) });
                    }
                    else if (Kind == "energy")
                    {
                        // ENERGY: a contained power-cell reactor, kept clear of the Tamagotchi ring.
                        g.DrawPolygon(cyan,new[] { new PointF(s*.34f,s*.24f),new PointF(s*.66f,s*.24f),new PointF(s*.72f,s*.34f),new PointF(s*.66f,s*.76f),new PointF(s*.34f,s*.76f),new PointF(s*.28f,s*.66f) });
                        foreach(float y in new[] {.38f,.50f,.62f}) g.FillRectangle(y==.62f?dot:soft,s*.39f,s*y,s*.22f,s*.07f);
                        g.DrawArc(red,s*.22f,s*.18f,s*.56f,s*.64f,205,130);
                    }
                    else if (Kind == "stimulation")
                    {
                        // STIMULATION: one impulse jumps through three activity nodes inside the circular safe area.
                        foreach(PointF p in new[] { new PointF(.28f,.34f),new PointF(.50f,.62f),new PointF(.72f,.34f) }) { g.DrawEllipse(cyan,s*(p.X-.07f),s*(p.Y-.07f),s*.14f,s*.14f); }
                        g.DrawLines(red,new[] { new PointF(s*.34f,s*.38f),new PointF(s*.42f,s*.46f),new PointF(s*.38f,s*.53f),new PointF(s*.50f,s*.62f),new PointF(s*.61f,s*.50f),new PointF(s*.66f,s*.38f) });
                        g.FillRectangle(dot,s*.47f,s*.59f,s*.06f,s*.06f);
                    }
                    else if (Kind == "social")
                    {
                        // SOCIAL: three conversation nodes make one mesh; not a pair of person silhouettes.
                        PointF[] nodes = { new PointF(.50f,.27f),new PointF(.30f,.66f),new PointF(.70f,.66f) };
                        g.DrawPolygon(etch,Array.ConvertAll(nodes,p=>new PointF(s*p.X,s*p.Y)));
                        foreach(PointF p in nodes) { g.FillEllipse(p.Y<.4f?hotSoft:soft,s*(p.X-.09f),s*(p.Y-.09f),s*.18f,s*.18f); g.DrawEllipse(p.Y<.4f?red:cyan,s*(p.X-.09f),s*(p.Y-.09f),s*.18f,s*.18f); }
                        g.FillRectangle(dot,s*.47f,s*.24f,s*.06f,s*.06f);
                    }
                    else if (Kind == "comfort")
                    {
                        // COMFORT: a calm centre enclosed by two soft thermal fields, not a heart.
                        g.FillEllipse(soft,s*.42f,s*.42f,s*.16f,s*.16f); g.DrawEllipse(cyan,s*.42f,s*.42f,s*.16f,s*.16f);
                        g.DrawBezier(cyan,new PointF(s*.20f,s*.31f),new PointF(s*.30f,s*.18f),new PointF(s*.70f,s*.18f),new PointF(s*.80f,s*.31f));
                        g.DrawBezier(cyan,new PointF(s*.20f,s*.69f),new PointF(s*.30f,s*.82f),new PointF(s*.70f,s*.82f),new PointF(s*.80f,s*.69f));
                        g.DrawArc(red,s*.29f,s*.29f,s*.42f,s*.42f,210,120);
                    }
                    else if (Kind == "cleanliness")
                    {
                        // CLEANLINESS: a decontamination plane scans across the subject core inside its ring.
                        g.FillEllipse(soft,s*.36f,s*.36f,s*.28f,s*.28f); g.DrawEllipse(cyan,s*.36f,s*.36f,s*.28f,s*.28f);
                        g.DrawLine(red,s*.24f,s*.28f,s*.76f,s*.72f); g.DrawLine(red,s*.21f,s*.34f,s*.70f,s*.75f);
                        g.DrawLine(cyan,s*.25f,s*.22f,s*.25f,s*.78f);
                        foreach(float y in new[] {.30f,.50f,.70f}) g.FillRectangle(dot,s*.22f,s*(y-.025f),s*.06f,s*.05f);
                    }
                    else if (Kind == "music")
                    {
                        // MUSIC: an audio reactor whose equaliser pulse bends through a signal orbit.
                        for(int i=0;i<7;i++) { float x=.20f+i*.10f,h=.10f+(.24f-Math.Abs(3-i)*.045f); g.DrawLine(i==3?red:cyan,s*x,s*(.50f-h),s*x,s*(.50f+h)); }
                        g.DrawArc(cyan,s*.10f,s*.20f,s*.80f,s*.60f,205,125); g.DrawArc(red,s*.10f,s*.20f,s*.80f,s*.60f,25,105);
                        g.FillRectangle(dot,s*.47f,s*.47f,s*.06f,s*.06f);
                    }
                    else if (Kind == "chess")
                    {
                        // CHESS: a tactical command crown projected above its strategy-node lattice.
                        g.FillPolygon(soft,new[] { new PointF(s*.22f,s*.31f),new PointF(s*.35f,s*.48f),new PointF(s*.50f,s*.24f),new PointF(s*.65f,s*.48f),new PointF(s*.80f,s*.31f),new PointF(s*.72f,s*.61f),new PointF(s*.28f,s*.61f) });
                        g.DrawPolygon(cyan,new[] { new PointF(s*.22f,s*.31f),new PointF(s*.35f,s*.48f),new PointF(s*.50f,s*.24f),new PointF(s*.65f,s*.48f),new PointF(s*.80f,s*.31f),new PointF(s*.72f,s*.61f),new PointF(s*.28f,s*.61f) });
                        g.DrawLine(red,s*.28f,s*.67f,s*.72f,s*.67f);
                        foreach(PointF p in new[] { new PointF(.20f,.82f),new PointF(.50f,.76f),new PointF(.80f,.82f) }) { g.DrawLine(etch,s*.50f,s*.61f,s*p.X,s*p.Y); g.FillRectangle(dot,s*(p.X-.025f),s*(p.Y-.025f),s*.05f,s*.05f); }
                    }
                    else if (Kind == "connect_four")
                    {
                        // CONNECT FOUR: four charged nodes complete one linked signal path.
                        PointF[] four={new PointF(.17f,.70f),new PointF(.38f,.55f),new PointF(.60f,.40f),new PointF(.82f,.25f)};
                        g.DrawLines(red,Array.ConvertAll(four,p=>new PointF(s*p.X,s*p.Y)));
                        foreach(PointF p in four) { g.FillEllipse(soft,s*(p.X-.09f),s*(p.Y-.09f),s*.18f,s*.18f); g.DrawEllipse(cyan,s*(p.X-.09f),s*(p.Y-.09f),s*.18f,s*.18f); g.FillEllipse(dot,s*(p.X-.03f),s*(p.Y-.03f),s*.06f,s*.06f); }
                        g.DrawLines(etch,new[] { new PointF(s*.12f,s*.28f),new PointF(s*.26f,s*.28f),new PointF(s*.32f,s*.36f) });
                    }
                    else if (Kind == "tic_tac_toe")
                    {
                        // TIC-TAC-TOE: competing signals claim three tactical routes rather than a plain hash board.
                        g.DrawLines(cyan,new[] { new PointF(s*.16f,s*.27f),new PointF(s*.75f,s*.27f),new PointF(s*.86f,s*.16f) });
                        g.DrawLines(cyan,new[] { new PointF(s*.12f,s*.52f),new PointF(s*.66f,s*.52f),new PointF(s*.78f,s*.40f) });
                        g.DrawLines(cyan,new[] { new PointF(s*.20f,s*.77f),new PointF(s*.79f,s*.77f) });
                        foreach(PointF p in new[] {new PointF(.30f,.27f),new PointF(.58f,.52f),new PointF(.72f,.77f)}) { g.DrawLine(red,s*(p.X-.06f),s*(p.Y-.06f),s*(p.X+.06f),s*(p.Y+.06f)); g.DrawLine(red,s*(p.X+.06f),s*(p.Y-.06f),s*(p.X-.06f),s*(p.Y+.06f)); }
                        foreach(PointF p in new[] {new PointF(.73f,.27f),new PointF(.28f,.52f)}) g.DrawEllipse(cyan,s*(p.X-.06f),s*(p.Y-.06f),s*.12f,s*.12f);
                    }
                    else if (Kind == "rock_paper_scissors")
                    {
                        // ROCK PAPER SCISSORS: a three-choice combat selector, each action an abstract material wedge.
                        PointF centre=new PointF(s*.50f,s*.52f);
                        PointF[][] wedges={new[] {new PointF(s*.50f,s*.12f),new PointF(s*.63f,s*.36f),centre,new PointF(s*.37f,s*.36f)},new[] {new PointF(s*.13f,s*.72f),new PointF(s*.22f,s*.43f),centre,new PointF(s*.38f,s*.78f)},new[] {new PointF(s*.87f,s*.72f),new PointF(s*.62f,s*.78f),centre,new PointF(s*.78f,s*.43f)}};
                        for(int i=0;i<3;i++) { if(i==0) g.FillPolygon(hotSoft,wedges[i]); g.DrawPolygon(i==0?red:cyan,wedges[i]); }
                        g.FillEllipse(dot,s*.46f,s*.48f,s*.08f,s*.08f);
                        g.DrawLine(etch,s*.39f,s*.26f,s*.61f,s*.26f); g.DrawLine(etch,s*.23f,s*.61f,s*.36f,s*.69f); g.DrawLine(etch,s*.77f,s*.61f,s*.64f,s*.69f);
                    }
                    else if (Kind == "toggles")
                    {
                        // TOGGLES, freshly treated as a switchboard matrix: signals cross diamond gates rather than
                        // borrowing the old slider silhouette.
                        foreach (float y in new[] { .25f, .50f, .75f }) g.DrawLine(cyan, s * .08f, s * y, s * .92f, s * y);
                        foreach (float x in new[] { .23f, .50f, .77f }) g.DrawLine(etch, s * x, s * .10f, s * x, s * .90f);
                        foreach (PointF p in new[] { new PointF(.23f,.25f), new PointF(.50f,.50f), new PointF(.77f,.75f) })
                        {
                            PointF[] gate = { new PointF(s*p.X, s*(p.Y-.11f)), new PointF(s*(p.X+.11f), s*p.Y), new PointF(s*p.X, s*(p.Y+.11f)), new PointF(s*(p.X-.11f), s*p.Y) };
                            g.FillPolygon(hotSoft, gate); g.DrawPolygon(red, gate);
                        }
                        g.FillRectangle(dot, s*.055f, s*.225f, s*.055f, s*.055f);
                        g.FillRectangle(dot, s*.89f, s*.725f, s*.055f, s*.055f);
                    }
                    else if (Kind == "colours")
                    {
                        // CUSTOM COLOURS as a calibration prism which separates one input into editable light bands.
                        PointF[] prism = { new PointF(s*.48f,s*.13f), new PointF(s*.20f,s*.78f), new PointF(s*.68f,s*.72f) };
                        g.FillPolygon(soft, prism); g.DrawPolygon(cyan, prism);
                        g.DrawLine(cyan, s*.05f, s*.58f, s*.31f, s*.52f);
                        foreach (float y in new[] { .43f, .55f, .67f }) g.DrawLine(y == .55f ? red : cyan, s*.56f, s*.52f, s*.94f, s*y);
                        g.DrawArc(etch, s*.08f, s*.07f, s*.80f, s*.82f, 196, 132);
                        g.FillRectangle(dot, s*.45f, s*.095f, s*.06f, s*.06f);
                    }
                    else if (Kind == "personality")
                    {
                        // PERSONALITY as a synthetic identity mask and a behaviour trace, not an anatomical brain.
                        PointF[] mask = { new PointF(s*.50f,s*.08f), new PointF(s*.79f,s*.20f), new PointF(s*.84f,s*.57f), new PointF(s*.63f,s*.87f), new PointF(s*.39f,s*.92f), new PointF(s*.16f,s*.60f), new PointF(s*.20f,s*.22f) };
                        g.FillPolygon(soft, mask); g.DrawPolygon(cyan, mask);
                        g.DrawLines(cyan, new[] { new PointF(s*.50f,s*.09f), new PointF(s*.48f,s*.78f), new PointF(s*.39f,s*.92f) });
                        g.FillPolygon(hotSoft, new[] { new PointF(s*.27f,s*.38f), new PointF(s*.43f,s*.34f), new PointF(s*.38f,s*.49f) });
                        g.DrawPolygon(red, new[] { new PointF(s*.27f,s*.38f), new PointF(s*.43f,s*.34f), new PointF(s*.38f,s*.49f) });
                        g.DrawLines(red, new[] { new PointF(s*.58f,s*.58f), new PointF(s*.66f,s*.58f), new PointF(s*.70f,s*.47f), new PointF(s*.76f,s*.69f), new PointF(s*.90f,s*.69f) });
                        g.DrawLine(etch, s*.22f, s*.71f, s*.39f, s*.76f);
                    }
                    else if (Kind == "growth")
                    {
                        // GROWTH as an ascending upgrade circuit: every branch adds a capability node.
                        g.DrawLines(cyan, new[] { new PointF(s*.22f,s*.90f), new PointF(s*.43f,s*.69f), new PointF(s*.43f,s*.47f), new PointF(s*.58f,s*.32f), new PointF(s*.58f,s*.12f) });
                        g.DrawLines(cyan, new[] { new PointF(s*.43f,s*.58f), new PointF(s*.22f,s*.43f), new PointF(s*.22f,s*.25f) });
                        g.DrawLines(cyan, new[] { new PointF(s*.52f,s*.38f), new PointF(s*.75f,s*.55f), new PointF(s*.75f,s*.73f), new PointF(s*.91f,s*.83f) });
                        foreach (PointF p in new[] { new PointF(.22f,.25f), new PointF(.58f,.12f), new PointF(.75f,.73f) })
                        {
                            PointF[] node = { new PointF(s*p.X,s*(p.Y-.07f)), new PointF(s*(p.X+.07f),s*p.Y), new PointF(s*p.X,s*(p.Y+.07f)), new PointF(s*(p.X-.07f),s*p.Y) };
                            g.FillPolygon(p.Y < .2f ? hotSoft : soft, node); g.DrawPolygon(p.Y < .2f ? red : cyan, node);
                        }
                        g.DrawLine(red, s*.09f, s*.90f, s*.36f, s*.90f);
                    }
                    else if (Kind == "security")
                    {
                        // SECURITY as a biometric firewall gate: retinal scan, crosshair and interrupted perimeter.
                        g.DrawArc(cyan, s*.10f, s*.25f, s*.80f, s*.50f, 198, 144);
                        g.DrawArc(cyan, s*.10f, s*.25f, s*.80f, s*.50f, 18, 144);
                        g.FillEllipse(soft, s*.35f, s*.29f, s*.30f, s*.42f);
                        g.DrawEllipse(red, s*.35f, s*.29f, s*.30f, s*.42f);
                        g.DrawEllipse(cyan, s*.43f, s*.40f, s*.14f, s*.20f);
                        g.DrawLine(red, s*.04f, s*.50f, s*.32f, s*.50f); g.DrawLine(red, s*.68f, s*.50f, s*.96f, s*.50f);
                        g.DrawLine(cyan, s*.50f, s*.08f, s*.50f, s*.31f); g.DrawLine(cyan, s*.50f, s*.69f, s*.50f, s*.92f);
                        g.DrawLines(etch, new[] { new PointF(s*.12f,s*.27f), new PointF(s*.12f,s*.12f), new PointF(s*.30f,s*.12f) });
                        g.DrawLines(etch, new[] { new PointF(s*.70f,s*.88f), new PointF(s*.88f,s*.88f), new PointF(s*.88f,s*.73f) });
                    }
                    else if (Kind == "md")
                    {
                        // MD EDITOR as a live markup console, not a folded paper/document icon.
                        PointF[] console = { new PointF(s*.11f,s*.16f), new PointF(s*.72f,s*.16f), new PointF(s*.88f,s*.31f), new PointF(s*.88f,s*.84f), new PointF(s*.25f,s*.84f), new PointF(s*.11f,s*.70f) };
                        g.FillPolygon(soft, console); g.DrawPolygon(cyan, console);
                        g.DrawLines(red, new[] { new PointF(s*.34f,s*.32f), new PointF(s*.23f,s*.43f), new PointF(s*.34f,s*.54f) });
                        g.DrawLines(red, new[] { new PointF(s*.52f,s*.32f), new PointF(s*.63f,s*.43f), new PointF(s*.52f,s*.54f) });
                        g.DrawLine(cyan, s*.47f,s*.29f,s*.40f,s*.58f);
                        foreach (float y in new[] { .65f,.74f }) g.DrawLine(y == .74f ? red : cyan, s*.25f,s*y,s*(y == .74f ? .58f : .75f),s*y);
                        g.FillRectangle(dot, s*.82f,s*.22f,s*.07f,s*.07f);
                    }
                    else if (Kind == "memory")
                    {
                        // MEMORY as a mnemonic crystal with orbiting recall nodes, never a RAM stick.
                        PointF[] crystal = { new PointF(s*.50f,s*.07f), new PointF(s*.72f,s*.35f), new PointF(s*.62f,s*.82f), new PointF(s*.50f,s*.94f), new PointF(s*.35f,s*.73f), new PointF(s*.27f,s*.35f) };
                        g.FillPolygon(soft, crystal); g.DrawPolygon(cyan, crystal);
                        g.DrawLines(cyan, new[] { crystal[0], crystal[2], crystal[4], crystal[0] });
                        g.DrawLines(red, new[] { crystal[1], new PointF(s*.48f,s*.50f), crystal[3] });
                        g.DrawArc(etch, s*.07f,s*.26f,s*.86f,s*.49f,200,140); g.DrawArc(red,s*.07f,s*.26f,s*.86f,s*.49f,20,80);
                        foreach (PointF p in new[] { new PointF(.14f,.55f), new PointF(.83f,.32f), new PointF(.87f,.68f) })
                        { g.FillRectangle(dot, s*(p.X-.035f),s*(p.Y-.035f),s*.07f,s*.07f); }
                    }
                    else if (Kind == "modding")
                    {
                        // MODDING: four independent modules dock into a newly assembled centre core, not a cog.
                        PointF[] core={new PointF(s*.50f,s*.32f),new PointF(s*.67f,s*.42f),new PointF(s*.62f,s*.63f),new PointF(s*.43f,s*.72f),new PointF(s*.28f,s*.57f),new PointF(s*.33f,s*.40f)};
                        g.FillPolygon(hotSoft,core); g.DrawPolygon(red,core);
                        foreach(PointF p in new[] {new PointF(.20f,.20f),new PointF(.80f,.20f),new PointF(.18f,.82f),new PointF(.82f,.82f)}) { g.DrawPolygon(cyan,new[] {new PointF(s*p.X,s*(p.Y-.08f)),new PointF(s*(p.X+.08f),s*p.Y),new PointF(s*p.X,s*(p.Y+.08f)),new PointF(s*(p.X-.08f),s*p.Y)}); g.DrawLine(etch,s*p.X,s*p.Y,s*.48f,s*.50f); }
                        g.FillRectangle(dot,s*.47f,s*.48f,s*.06f,s*.06f);
                    }
                    else if (Kind == "streaming")
                    {
                        // STREAMING: a data beam passes through a broadcast portal and exits as live signal arcs.
                        g.DrawLines(cyan,new[] {new PointF(s*.06f,s*.42f),new PointF(s*.34f,s*.42f),new PointF(s*.45f,s*.50f),new PointF(s*.34f,s*.58f),new PointF(s*.06f,s*.58f)});
                        g.DrawArc(cyan,s*.32f,s*.13f,s*.42f,s*.74f,90,180); g.DrawArc(red,s*.38f,s*.20f,s*.30f,s*.60f,270,180);
                        g.DrawLines(red,new[] {new PointF(s*.66f,s*.50f),new PointF(s*.78f,s*.43f),new PointF(s*.90f,s*.43f)});
                        g.DrawArc(cyan,s*.73f,s*.30f,s*.20f,s*.40f,290,140); g.FillRectangle(dot,s*.62f,s*.47f,s*.06f,s*.06f);
                    }
                    else if (Kind == "budget")
                    {
                        // BUDGET: balanced resource flows pass through one regulator; no chart bars or coin.
                        PointF[] regulator={new PointF(s*.50f,s*.27f),new PointF(s*.67f,s*.40f),new PointF(s*.60f,s*.61f),new PointF(s*.40f,s*.61f),new PointF(s*.33f,s*.40f)};
                        g.FillPolygon(hotSoft,regulator); g.DrawPolygon(red,regulator);
                        foreach(float y in new[] {.25f,.50f,.75f}) { g.DrawLines(cyan,new[] {new PointF(s*.08f,s*y),new PointF(s*.28f,s*y),new PointF(s*.39f,s*(.44f+y*.12f))}); g.DrawLines(cyan,new[] {new PointF(s*.61f,s*(.44f+y*.12f)),new PointF(s*.72f,s*y),new PointF(s*.92f,s*y)}); }
                        g.DrawLine(red,s*.44f,s*.45f,s*.56f,s*.45f); g.FillRectangle(dot,s*.47f,s*.42f,s*.06f,s*.06f);
                    }
                    else if (Kind == "languages")
                    {
                        // LANGUAGES: one waveform transforms through a translation core into another cadence.
                        g.DrawLines(cyan,new[] {new PointF(s*.06f,s*.48f),new PointF(s*.16f,s*.48f),new PointF(s*.22f,s*.33f),new PointF(s*.28f,s*.63f),new PointF(s*.35f,s*.48f)});
                        PointF[] core={new PointF(s*.50f,s*.28f),new PointF(s*.67f,s*.50f),new PointF(s*.50f,s*.72f),new PointF(s*.33f,s*.50f)}; g.FillPolygon(soft,core); g.DrawPolygon(cyan,core);
                        g.DrawLines(red,new[] {new PointF(s*.65f,s*.50f),new PointF(s*.72f,s*.50f),new PointF(s*.77f,s*.38f),new PointF(s*.82f,s*.62f),new PointF(s*.88f,s*.43f),new PointF(s*.94f,s*.43f)});
                        g.DrawLine(etch,s*.45f,s*.42f,s*.55f,s*.58f); g.DrawLine(etch,s*.55f,s*.42f,s*.45f,s*.58f);
                    }
                    else if (Kind == "workspace")
                    {
                        // WORKSPACE: four spatial work surfaces dock around a shared navigation hub.
                        PointF hub=new PointF(s*.50f,s*.50f); g.FillPolygon(hotSoft,new[] {new PointF(s*.50f,s*.42f),new PointF(s*.58f,s*.50f),new PointF(s*.50f,s*.58f),new PointF(s*.42f,s*.50f)});
                        PointF[][] panes={new[]{new PointF(s*.13f,s*.16f),new PointF(s*.42f,s*.20f),new PointF(s*.38f,s*.38f),new PointF(s*.10f,s*.34f)},new[]{new PointF(s*.58f,s*.20f),new PointF(s*.87f,s*.16f),new PointF(s*.90f,s*.34f),new PointF(s*.62f,s*.38f)},new[]{new PointF(s*.10f,s*.66f),new PointF(s*.38f,s*.62f),new PointF(s*.42f,s*.80f),new PointF(s*.13f,s*.84f)},new[]{new PointF(s*.62f,s*.62f),new PointF(s*.90f,s*.66f),new PointF(s*.87f,s*.84f),new PointF(s*.58f,s*.80f)}};
                        foreach(PointF[] pane in panes) { g.DrawPolygon(cyan,pane); PointF p=pane[2]; g.DrawLine(etch,hub.X,hub.Y,p.X,p.Y); }
                        g.DrawLine(red,s*.18f,s*.28f,s*.31f,s*.30f); g.DrawLine(red,s*.69f,s*.70f,s*.82f,s*.72f);
                    }
                    else if (Kind == "plugin")
                    {
                        // BRAIN HUB / PLUG-IN: a cognition nexus routes to independent satellite modules.
                        g.FillPolygon(hotSoft,new[] {new PointF(s*.50f,s*.34f),new PointF(s*.64f,s*.42f),new PointF(s*.62f,s*.60f),new PointF(s*.50f,s*.68f),new PointF(s*.38f,s*.60f),new PointF(s*.36f,s*.42f)});
                        g.DrawPolygon(red,new[] {new PointF(s*.50f,s*.34f),new PointF(s*.64f,s*.42f),new PointF(s*.62f,s*.60f),new PointF(s*.50f,s*.68f),new PointF(s*.38f,s*.60f),new PointF(s*.36f,s*.42f)});
                        foreach(PointF p in new[] {new PointF(.20f,.20f),new PointF(.80f,.20f),new PointF(.18f,.78f),new PointF(.82f,.78f)}) { g.DrawLine(etch,s*.50f,s*.50f,s*p.X,s*p.Y); g.DrawPolygon(cyan,new[] {new PointF(s*p.X,s*(p.Y-.07f)),new PointF(s*(p.X+.07f),s*p.Y),new PointF(s*p.X,s*(p.Y+.07f)),new PointF(s*(p.X-.07f),s*p.Y)}); }
                        g.FillRectangle(dot,s*.47f,s*.47f,s*.06f,s*.06f);
                    }
                }
                g.Restore(iconState);
            }
        }
    }
}
