using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        private DiveWindow diveMic;

        private bool PressDiveMic(DiveWindow source)
        {
            if (!source.InFront || !KeyHeld((int)Keys.E) || pushing || mainframe.Picking || transcribing || quitting) return false;
            diveMic = source;
            PushStart();
            if (!testing && !ears.Listening && !chatting) { ReleaseDiveMic(source); return false; }
            return true;
        }

        private void ReleaseDiveMic(DiveWindow source)
        {
            if (diveMic != source) return;
            diveMic = null;
            if (pushing) PushDone();
        }

        private sealed partial class ModHost : ICapriDive
        {
            private DiveSession dive;
            private Func<Bitmap> walking;
            private Func<string, int, string> stock;
            private Func<string, Bitmap> groceryPicture;
            byte[] ICapriDive.ReadArt(string name)
            {
                if (over || (id != "neoni" && id != "neoni-house") || string.IsNullOrEmpty(name) || ModWeb.PagePath(name) != name || name.Contains("/")) return null;
                return ModWeb.Read(Path.Combine(Folder, "art"), name);
            }

            string[] ICapriDive.FoodLists()
            {
                return over || (id != "neoni" && id != "neoni-house") ? new string[0] : ModWeb.FoodLists(Path.Combine(Folder, "art"));
            }

            void ICapriDive.Household(Func<string, int, string> read, Func<string, Bitmap> icon)
            {
                if (!over && (id == "neoni" || id == "neoni-house")) { stock = read; groceryPicture = icon; }
            }

            void ICapriDive.Prepare(Func<Bitmap> sheet)
            {
                if (id != "neoni" || over) return;
                walking = sheet;
                if (DiveWorld.SavedTown(Folder) != null) PrepareDive(false);
            }

            private void PrepareDive(bool open)
            {
                if (id != "neoni" || over || walking == null) return;
                try
                {
                    if (dive == null)
                    {
                        DiveWorld town = new DiveWorld(Folder);
                        town.BindKitchen(stock, store.CommitFridge, store.Get("dive receipt", ""));
                        dive = new DiveSession(town, walking) { FoodPicture = groceryPicture,
                            StockCompanion = delegate { return capri.ModelWorn == Mods.OwnModel; } };
                    }
                    if (open) dive.Open(capri);
                }
                catch (Exception error)
                {
                    Brain.Log("Neoni Dive", -1, error.ToString());
                    if (open) Say("I couldn't open Neoni Dive. Check the town save and Neoni's art pack.");
                }
            }

            void ICapriDive.OpenDive() { PrepareDive(true); }
#if CHECKS
            // Her Dive for its checks, with no tile to open it since Neoni House.
            internal void OpenDiveChecked(Func<Bitmap> sheet) { walking = sheet; PrepareDive(true); }
#endif
            void ICapriDive.HeadFor(string place)
            {
                if (!over && id=="neoni" && dive!=null && dive.World.S.Look>=0) dive.World.HeadFor(place);
            }
            bool ICapriDive.Visiting { get { return dive != null && dive.Opened; } }
            bool ICapriDive.HasTown { get { return dive != null && dive.World.S.Look >= 0; } }
            void ICapriDive.DrawTown(Graphics g, Size size, float zoom, ref PointF offset, bool follow)
            {
                if (dive != null) dive.Compact(g, size, zoom, ref offset, follow);
            }
        }

        internal sealed partial class DiveWindow : Mainframe.FramedWindow
        {
            private readonly DiveSession session;
            private readonly Companion owner;
            private readonly DiveWorld world;
            private readonly DiveSave s;
            private readonly Clock.Frames timer = new Clock.Frames("Neoni Dive") { Interval = 12 };
            private readonly HashSet<Keys> held = new HashSet<Keys>();
            private readonly List<Keys> directions = new List<Keys>();
            private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            private long lastFrame, lastWalk;
            private const int TurnDelay=135;
            private int pendingFace = -1, logicTime, pendingDoor, turnWait;
            private int tick, selection, look, progress, flash, target, messageUntil;
            private int hovered, moving, turns;
            private Point buildCursor;
            private int wallStart, areaStart;
            private readonly HashSet<int> wallEdges=new HashSet<int>();
            private readonly List<int> wallPath=new List<int>();
            private Point wallDown;
            private bool erasing;
            private bool building, guide, choosing, saveFailed;
            private Point origin;
            private const int TopBar = 52, BottomBar = 76;
            private bool calendar;
#if CHECKS
            private bool roster;
#endif
            private bool Busy { get { return calendar || atlas!=null || festival || talking>=0 || household || journal || choosing || guide || basket || counter != 0 || world.Job >= 0 || world.Shop >= 0; } }
            private bool basket;
            private int food;
            private readonly string[] stock = new string[DiveWorld.Meal + 1];
#if CHECKS
            private bool testFocused;
#endif
            internal bool InFront
            {
                get
                {
#if CHECKS
                    if (owner.testing && testFocused) return true;
#endif
                    return ActiveForm == this;
                }
            }

            internal DiveWindow(Companion host, DiveSession game) : base(true,true)
            {
                session = game; owner = host;
                world = game.World; s = world.S;
                Text = "Neoni Dive";
                AccessibleName = Text;
                StartPosition = FormStartPosition.CenterScreen;
                MinimumSize = new Size(800, 580);
                Rectangle screen = Screen.FromControl(host).WorkingArea;
                ClientSize = new Size(Math.Min(1160, screen.Width - 60), Math.Min(780, screen.Height - 90));
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Neon.Ground;
                KeyPreview = true;
                choosing = s.Look < 0;
                look = Math.Max(0, DiveWorld.Preset(s.Look));
                timer.Tick += delegate { Advance(); };
                Shown += delegate { timer.Start(); session.PrepareDestination(); };
                Activated += delegate { lastFrame=clock.ElapsedMilliseconds; };
                Deactivate += delegate { Release(); SaveTown(true); };
                FormClosing += delegate { Release(); SaveTown(true); };
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { if (atlas!=null) CloseMap(); ClearChat(); Release(); timer.Dispose(); }
                base.Dispose(disposing);
            }

            private void SaveTown(bool flush=false)
            {
                try
                {
                    if (flush) { world.Save(); saveFailed=false; }
                    else world.QueueSave();
                }
                catch (Exception error)
                {
                    SaveError(error);
                }
            }

            private void SaveError(Exception error)
            {
                if (!saveFailed) Brain.Log("Neoni Dive", -1, error.ToString());
                saveFailed=true;
            }

            private void Release()
            {
                owner.ReleaseDiveMic(this);
                areaStart=wallStart=0;
                held.Clear();
                ClearWalk();
            }

            private void Advance()
            {
                if (timberOpen) return;
                if (WindowState == FormWindowState.Minimized || !Visible || ActiveForm != this) return;
                Frame();
            }

            // One frame of the town: saves polled, walking, the 32 ms clocks, then a repaint asked for.
            private void Frame()
            {
                StepBegins();
                session.FinishPreparation();
                try { if (world.PollSave()) saveFailed=false; }
                catch (Exception error) { SaveError(error); }
                long now = clock.ElapsedMilliseconds;
                int elapsed = (int)Math.Min(64,now-lastFrame);
                lastFrame = now;
                if (Busy || owner.diveMic == this) ClearWalk();
                else if (pendingDoor!=0)
                {
                    int at=pendingDoor;
                    if (!session.LoadingDoor(at)) { pendingDoor=0; Interact(at); }
                }
                else { WalkFrame(elapsed); GatherFrame(elapsed); }
                // Animation follows elapsed time. The workshop, combat and crop clocks keep their original pace.
                logicTime += elapsed;
                while (logicTime >= 32)
                {
                    logicTime -= 32;
                    tick++;
                    if (tick % 30 == 0)
                    {
                        world.Grow(DiveWorld.Now);
                        if (now - lastWalk >= 350 || tick % 300 == 0) SaveTown();
                        if (basket) RefreshStock();
                    }
                    if (flash > 0) flash--;
                    if (!Busy && owner.diveMic != this)
                    {
                        world.AnimateLife();
                        if (world.FishingStep()) ShowMessage();
                        if (!building && adopting<0)
                        {
                            if (tick%DiveWorld.DayTick==0) world.TownStep();
                            if (tick%10==0) world.HouseholdStep();
                        }
                        if (world.Swing > 0) world.Swing--;
                        if (world.Hurt > 0) world.Hurt--;
                        if (world.Damage > 0) world.Damage--;
                        if (world.Cave)
                        {
                            int before = world.Level;
                            world.Chase();
                            if (before != world.Level) { ClearWalk(); ShowMessage(); }
                        }
                        if (!building && !Gathering && held.Contains(Keys.Space)) world.Strike();
                    }
                }
                if (!Busy && owner.diveMic!=this) world.LifeFraction=logicTime/32f;
                if (owner.diveMic == this && !KeyHeld((int)Keys.E)) Release();
                StepEnds();
                Invalidate();
            }

            private static int Face(Keys key)
            {
                if (key == Keys.Up || key == Keys.W) return 0;
                if (key == Keys.Right || key == Keys.D) return 1;
                if (key == Keys.Down || key == Keys.S) return 2;
                if (key == Keys.Left || key == Keys.A) return 3;
                return -1;
            }

            private void ClearWalk()
            {
                gathering = 0;
                directions.Clear();
                turnWait=0;
                pendingFace = -1;
                pendingDoor=0;
                world.StepLeft = 0;
                world.Walk=0;
                if (world.Together) world.HerWalk=0;
            }

            private void WalkFrame(int elapsed)
            {
                if (turnWait>0)
                {
                    turnWait=Math.Max(0,turnWait-elapsed);
                    if (turnWait>0) return;
                }
                double left = world.StepLeft;
                world.StepLeft = Math.Max(0,left-elapsed);
                if (world.StepLeft > 0) return;
                int face = pendingFace;
                pendingFace = -1;
                if (face < 0 && directions.Count > 0) face = Face(directions[directions.Count-1]);
                int door=face<0 ? 0 : world.ApproachDoor(face);
                if (building && world.Doorway(door)) { world.Walk=0; return; }
                if (door!=0 && session.LoadingDoor(door) && world.AtDoorway(door,face))
                {
                    pendingFace=face;
                    Notice("Opening "+DiveWorld.Areas[DiveWorld.Z(s.Travel[door])]);
                    return;
                }
                int before=world.Level;
                if (face >= 0 && world.Move(face))
                {
                    if (world.Level!=before)
                    {
                        gathering=0;
                        ShowMessage();
                        SaveTown();
                    }
                    else if (left > 0) world.StepLeft = Math.Max(0,world.StepLeft-(elapsed-left));
                    lastWalk = clock.ElapsedMilliseconds;
                    if (world.Level==before) messageUntil = Math.Min(messageUntil,tick+16);
                }
                else { world.Walk=0; if (world.Together) world.HerWalk=0; }
            }

            private void StartWalk(Keys key)
            {
                pendingDoor=0;
                gathering = 0;
                directions.Add(key);
                pendingFace = Face(key);
                // Only the first press from rest waits. A held route can
                // still corner or reverse without a pause between tiles.
                if (world.StepLeft<=0 && (directions.Count==1 || turnWait>0))
                {
                    if (world.CastTicks==0 && world.Seated==0 && s.Facing!=pendingFace)
                    {
                        s.Facing=pendingFace;
                        world.Dirty=true;
                    }
                    turnWait=TurnDelay;
                    Invalidate();
                    return;
                }
                // A reversal retraces the unfinished part immediately, without jumping a tile.
                if (world.StepLeft > 0 && world.Previous == s.Player + DiveWorld.Steps[pendingFace])
                {
                    int companionStart = world.PreviousHer;
                    double back = world.StepSpan - world.StepLeft;
                    if (world.Move(pendingFace))
                    {
                        if (world.Together && companionStart != s.Her && DiveWorld.Distance(companionStart,s.Player) == 1 &&
                            world.Traversable(companionStart) && world.Passage(companionStart,s.Player) &&
                            !s.Monsters.ContainsKey(companionStart)) world.MoveHer(companionStart);
                        world.StepLeft = back;
                        pendingFace = -1;
                    }
                }
                else WalkFrame(0);
                Invalidate();
            }

            protected override bool IsInputKey(Keys key)
            {
                switch (key & Keys.KeyCode)
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true;
                }
                return base.IsInputKey(key);
            }

            private void ShowMessage() { messageUntil = tick + 86; }
            private void Notice(string text) { world.Message = text; ShowMessage(); }

            protected override void OnKeyUp(KeyEventArgs e)
            {
                held.Remove(e.KeyCode);
                if (directions.Remove(e.KeyCode))
                {
                    if (pendingFace==Face(e.KeyCode)) pendingFace=-1;
                    if (directions.Count==0) turnWait=0;
                    else if (world.StepLeft==0 && !Busy && owner.diveMic!=this) WalkFrame(0);
                }
                if (e.KeyCode == Keys.E) owner.ReleaseDiveMic(this);
                base.OnKeyUp(e);
            }

            private void Cancel()
            {
                if (calendar) calendar=false;
                else if (social>0) social=0;
                else if (atlas!=null) CloseMap();
                else if (festival) festival=false;
                else if (talking>=0) ClearChat();
                else if (household) household=false;
                else if (adopting>=0) { adopting=-1; messageUntil=0; }
                else if (journal) { journal = false; messageUntil = 0; }
                else if (guide) guide = false;
                else if (basket) { basket = false; messageUntil = 0; }
                else if (counter != 0) { counter = 0; messageUntil = 0; }
                else if (choosing && s.Look >= 0) choosing = false;
                else if (world.Job >= 0 || world.Shop >= 0) { world.Job = world.Shop = -1; world.Active = null; messageUntil = 0; }
                else if (gathering != 0) gathering = 0;
                else if (areaStart!=0 || wallStart!=0) areaStart=wallStart=0;
                else if (moving!=0) SelectPiece(-selection);
                else if (building) ToggleBuild();
                else Close();
            }

            private void OpenBasket()
            {
                food = s.Crop;
                basket = true;
                messageUntil = 0;
                RefreshStock();
            }

            private void RefreshStock()
            {
                if (world.AtFridge)
                    for (int i = 0; i < stock.Length; i++) stock[i] = world.Stock(i) ?? "–";
            }

            private void PickFood(int index)
            {
                food = (index + stock.Length) % stock.Length;
                if (food < DiveWorld.Meal) { s.Crop = food; world.Dirty = true; }
                messageUntil = 0;
            }

            private void TransferFood(bool give)
            {
                try { world.Share(food, give); ShowMessage(); RefreshStock(); }
                catch (Exception error)
                {
                    Brain.Log("Neoni Dive", -1, error.ToString());
                    Notice("Could not save both inventories. Check disk space.");
                    RefreshStock();
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                Keys key = e.KeyCode;
                if (e.Alt || e.Control) return;
                e.Handled = true;
                if (!held.Add(key)) return;
                if (key==Keys.F8 && !Busy && !building && world.CastTicks==0 && !timberOpen)
                { OpenTimberRoad(e.Shift); return; }
                if (key == Keys.F3) { counters = !counters; Invalidate(); return; }
                if (key==Keys.Escape && world.CastTicks>0) { world.CastTicks=0; return; }
                if (key == Keys.Escape) { Cancel(); return; }
#if CHECKS
                if (key==Keys.N && (calendar || (!Busy && !building)))
                { ClearWalk(); roster=!calendar || !roster; calendar=roster; return; }
                if (key==Keys.L && calendar && roster) { roster=false; return; }
                if (!calendar) roster=false;
#endif
                if (calendar) { if (key==Keys.L || key==Keys.F || key==Keys.Enter) calendar=false; return; }
                if (key==Keys.L && !Busy && !building) { ClearWalk(); calendar=true; return; }
                if (atlas!=null) { if (key==Keys.M) CloseMap(); return; }
                if (owner.diveMic == this) return;
                if (talking>=0) { ChatKey(key); return; }
                if (festival) { FestivalKey(key); return; }
                if (household)
                {
                    if (key==Keys.P) household=false;
                    if (key==Keys.F && world.ProduceReady>0) { world.CollectFarm(); SaveTown(); }
                    if (key==Keys.C) RequestCompany();
                    return;
                }
                if (choosing)
                {
                    if (key == Keys.Up || key == Keys.W || key == Keys.Left || key == Keys.A) ChangePreset(-1);
                    if (key == Keys.Down || key == Keys.S || key == Keys.Right || key == Keys.D) ChangePreset(1);
                    if (key == Keys.Enter || key == Keys.Space) Choose();
                    return;
                }
                if (basket)
                {
                    if (key == Keys.I || key == Keys.Enter || key == Keys.F) Cancel();
                    if (key == Keys.Left || key == Keys.A) PickFood(food - 1);
                    if (key == Keys.Right || key == Keys.D) PickFood(food + 1);
                    if (key == Keys.Up || key == Keys.Down || key == Keys.W || key == Keys.S) PickFood(food + 5);
                    if (key == Keys.G || key == Keys.T) TransferFood(key == Keys.G);
                    return;
                }
                if (counter != 0) { CounterKey(key, e.Shift); return; }
                if (world.Job >= 0)
                {
                    if (key == Keys.Space || key == Keys.Enter) Work(Needle);
                    return;
                }
                if (journal || world.Shop >= 0) { TownKey(key); return; }
                if (key == Keys.H || key == Keys.F1) { guide = !guide; return; }
                if (guide) return;
                if (adopting>=0 && Face(key)<0) { adopting=-1; messageUntil=0; }
                if (!building && key==Keys.P) { ClearWalk(); household=true; return; }
                if (!building && key==Keys.C) { RequestCompany(); return; }
                if (key == Keys.B) { ToggleBuild(); return; }
                if (key == Keys.M) { OpenMap(); return; }
                if (key == Keys.K) { OpenCounter(-1); return; }
                if (key == Keys.J) { OpenJournal(lot); return; }
                if (!building && key==Keys.T) { StartChat(world.ChatTarget(world.Nearby())); return; }
                if (key==Keys.Z) { ToggleCloseView(); return; }
                if (key == Keys.OemMinus || key == Keys.Subtract) Zoom(-8);
                if (key == Keys.Oemplus || key == Keys.Add) Zoom(8);
                if (!building && key==Keys.X && world.CastTicks==0 && world.Swing==0 && !Gathering)
                {
                    world.ChangeCarry();
                    ShowMessage();
                    return;
                }
                if (!building && key>=Keys.D1 && key<=Keys.D4)
                {
                    world.Equip((int)key-(int)Keys.D1);
                    ShowMessage();
                    return;
                }
                if (building && key==Keys.R) { RotateBuild(); return; }
                if (building && key==Keys.D0) { SelectPiece(9-selection); return; }
                if (building && key>=Keys.D1 && key<=Keys.D9)
                {
                    SelectPiece((int)key-(int)Keys.D1-selection);
                    return;
                }
                if (key == Keys.R) { ClearWalk(); world.ReturnHome(); building = false; ShowMessage(); }
                if (key == Keys.Q) { world.Eat(); ShowMessage(); }
                if (key == Keys.I) { OpenBasket(); return; }
                if (key == Keys.V) { look = DiveWorld.Preset(s.Look); choosing = true; return; }
                if (Face(key) >= 0) { StartWalk(key); return; }
                if (building)
                {
                    if (key == Keys.OemOpenBrackets) SelectPiece(-1);
                    if (key == Keys.OemCloseBrackets) SelectPiece(1);
                    return;
                }
                if (key == Keys.E && DiveWorld.Distance(s.Player, s.Her) == 1)
                {
                    if (!owner.PressDiveMic(this)) Notice("Mic unavailable   /   Check Voice settings");
                    return;
                }
                if (key==Keys.F && world.FishingDock>=0)
                {
                    world.Fish();
                    messageUntil=0;
                    if (world.CastTicks==0) { ShowMessage(); SaveTown(); }
                    return;
                }
                if (key == Keys.F || key == Keys.E)
                {
                    int at=ActionTarget();
                    if (key==Keys.F && world.Cave && at==0 && !Gathering) world.Strike();
                    else if (at!=0 && world.ChatTarget(at)>=0 && world.SpeakerAt(at)>=0) StartChat(world.ChatTarget(at));
                    else Interact(at);
                }
                if (key == Keys.Space && !Gathering) world.Strike();
            }

            private void Choose()
            {
                bool first = s.Look < 0;
                s.Look = look; choosing = false; world.Dirty = true;
                SaveTown();
                if (first) Notice("Lee left a Tide blade and Justin's spare rod for you    •    H for help");
            }

            private void Interact(int at)
            {
                if (at == 0 || !world.Adjacent(at)) { Notice("Stand beside the object first"); return; }
                if (session.LoadingDoor(at))
                {
                    ClearWalk();
                    pendingDoor=at;
                    Notice("Opening "+DiveWorld.Areas[DiveWorld.Z(s.Travel[at])]);
                    return;
                }
                if (gathering == at) return;
                gathering = 0;
                int resident=world.SpeakerAt(at);
                if (resident>=s.Town.Length || (resident>=0 && resident==world.GuestIndex)) { StartChat(resident); return; }
                if (resident>=0) { OpenJournal(resident); return; }
                string kind = world.Kind(at);
                if (at==world.Pavilion) { ClearWalk(); festival=true; messageUntil=0; return; }
                if (DiveWorld.Tree(kind) || kind=="shrub" || kind == "stone" || kind == "ore") { Gather(at,kind); return; }
                if (world.Kind(at)==DiveWorld.TownBoard) { OpenJournal(0); return; }
                if (world.Kind(at) == "site") { OpenJournal(Array.IndexOf(s.Lots, at)); return; }
                if (DiveWorld.IsCounter(at)) { world.Use(at); messageUntil = 0; return; }
                if (world.Kind(at) == "neoni-starter-refrigerator") { OpenBasket(); return; }
                if (DiveWorld.FarmPickup(kind) && world.ProduceReady>0)
                {
                    world.Use(at); ShowMessage(); SaveTown(); return;
                }
                if (DiveWorld.Storage(world.Kind(at)) || DiveWorld.Station(world.Kind(at)) >= 0) { OpenCounter(at); return; }
                int before = world.Level;
                world.Use(at);
                if (before != world.Level) ClearWalk();
                ShowMessage();
                // Lights and crops use the regular idle save, as gathering does.
                if (!DiveWorld.Light(kind) && !DiveWorld.Resource(kind)) SaveTown();
            }

            private string[] ActiveKit { get { return world.Level==3 ? DiveWorld.TownKit : DiveWorld.Kit; } }

            private DiveAnimal MovingAnimal { get { return moving!=0 && selection==0 ? world.AnimalAt(moving) : null; } }
            private string BuildKind { get { return moving!=0 && (world.Level==3 || DiveWorld.CropTile(world.Kind(moving))) ? world.Kind(moving) : ActiveKit[selection]; } }

            private void ToggleBuild()
            {
                world.CastTicks=0;
                if (!world.CanBuild && world.Level!=3) { Notice("Build at home or in town"); return; }
                if (world.Level==3 || selection<0 || selection>=ActiveKit.Length) selection=0;
                world.Seated=0;
                gathering = 0;
                building = !building;
                moving = turns = areaStart = wallStart = 0;
                hovered = 0;
                messageUntil = 0;
            }

            private void SelectPiece(int by)
            {
                moving = turns = areaStart = wallStart = 0;
                selection = (selection + by + ActiveKit.Length) % ActiveKit.Length;
                messageUntil = 0;
            }

            private void RotateBuild()
            {
                string kind = BuildKind, next = DiveWorld.NextFacing(kind);
                if (next!=kind) selection = Array.IndexOf(ActiveKit,next);
                else if ((DiveWorld.FarmPiece(kind) || kind==DiveWorld.Greenhouse || kind=="cart" || kind=="roses" ||
                    kind=="crates" || kind=="picket" || kind=="work-table" || kind.StartsWith("neoni-")) && !kind.StartsWith("neoni-grow-bed-"))
                    turns = (turns+1)%4;
                Invalidate();
            }

            private int Neighbour(int p)
            {
                int dx=buildCursor.X-origin.X-DiveWorld.X(p)*ViewZoom-ViewZoom/2;
                int dy=buildCursor.Y-origin.Y-DiveWorld.Y(p)*ViewZoom-ViewZoom/2;
                return p + (Math.Abs(dx)>Math.Abs(dy) ? Math.Sign(dx) : dy<0 ? -100 : 100);
            }

            private void BuildClick(int p, bool right)
            {
                string kind=BuildKind;
                if (moving!=0)
                {
                    if (right) { SelectPiece(-selection); return; }
                    bool placed=MovingAnimal!=null ? world.MoveAnimal(moving,p) :
                        DiveWorld.TopItem(kind) ? world.PlaceTop(p,kind,turns,moving) : world.Relocate(moving,p,kind,turns);
                    if (placed) SelectPiece(-selection);
                }
                else if (!right && kind=="move" && world.AnimalAt(p)!=null)
                {
                    moving=p;
                    messageUntil=0;
                    return;
                }
                else if (DiveWorld.Hanging(kind)) world.Hang(p,right ? "remove" : kind);
                else if (DiveWorld.EdgeTool(kind))
                {
                    wallStart=p;
                    wallDown=buildCursor;
                    wallPath.Clear();
                    wallEdges.Clear();
                    wallEdges.Add(DiveWorld.Edge(p,Neighbour(p)));
                    erasing=right;
                    messageUntil=0;
                    return;
                }
                else if (DiveWorld.AreaTool(kind))
                {
                    wallPath.Clear();
                    if (kind==DiveWorld.TreeWall) wallPath.Add(p);
                    areaStart=p;
                    erasing=right;
                    messageUntil=0;
                    return;
                }
                else if (!right && kind=="move" && s.Tops.ContainsKey(p) && !ModifierKeys.HasFlag(Keys.Shift))
                {
                    moving=p;
                    selection=Array.IndexOf(ActiveKit,s.Tops[p].Kind);
                    turns=s.Tops[p].Turn;
                    messageUntil=0;
                    return;
                }
                else if (!right && kind=="move" && world.Movable(world.At(p)))
                {
                    moving=world.At(p);
                    selection=Math.Max(0,Array.IndexOf(ActiveKit,DiveWorld.CropTile(world.Kind(p)) ? DiveWorld.Soil : world.Kind(p)));
                    turns=world.Turn(moving);
                    messageUntil=0;
                    return;
                }
                else if (kind=="move" && !right) { Notice("Click a furnishing, then click its new spot"); return; }
                else world.Build(p,right ? "remove" : kind,turns);
                ShowMessage();
            }

            // A click selects one edge. For a drag, snap to grid vertices
            // so the same post can end one leg and start another in any direction.
            private void TraceWall(Point cursor)
            {
                int n=ViewZoom;
                if (wallPath.Count==0)
                {
                    int dx=cursor.X-wallDown.X,dy=cursor.Y-wallDown.Y;
                    if (Math.Max(Math.Abs(dx),Math.Abs(dy))<n/4) return;
                    int x=wallDown.X-origin.X,y=wallDown.Y-origin.Y;
                    int vx=(x+n/2)/n,vy=(y+n/2)/n;
                    // A start midway along a panel includes that panel.
                    if (Math.Abs(x-vx*n)>n/4) vx=x/n+(dx<0 ? 1 : 0);
                    if (Math.Abs(y-vy*n)>n/4) vy=y/n+(dy<0 ? 1 : 0);
                    wallPath.Add(DiveWorld.Cell(world.Level,vx,vy));
                }
                int end=wallPath[wallPath.Count-1];
                int u=cursor.X-origin.X-DiveWorld.X(end)*n;
                int v=cursor.Y-origin.Y-DiveWorld.Y(end)*n;
                // Ignore small cross-axis jitter while tracing a straight line.
                bool vertical=Math.Abs(v)>Math.Abs(u);
                int delta=vertical ? v : u;
                int last=wallPath.Count;
                bool continuing=last==1 || end-wallPath[last-2]==(vertical ? 100 : 1)*Math.Sign(delta);
                int steps=(Math.Abs(delta)+n*(continuing ? 55 : 37)/100)/n;
                if (steps==0) return;
                int stride=(vertical ? 100 : 1)*Math.Sign(delta);
                for (int i=0;i<steps;i++)
                {
                    end+=stride;
                    if (wallPath.Count>1 && end==wallPath[wallPath.Count-2]) wallPath.RemoveAt(wallPath.Count-1);
                    else wallPath.Add(end);
                }
                wallEdges.Clear();
                for (int i=1;i<wallPath.Count;i++)
                {
                    int a=wallPath[i-1],b=wallPath[i];
                    wallEdges.Add(2*Math.Min(a,b)+(Math.Abs(a-b)==100 ? 1 : 0));
                }
            }

            private MouseEventArgs InGame(MouseEventArgs e)
            {
                return new MouseEventArgs(e.Button,e.Clicks,e.X-Body.X,e.Y-Body.Y,e.Delta);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                e=InGame(e);
                int p=PointAt(e.Location);
                if (areaStart!=0)
                {
                    if (e.Button!=(erasing ? MouseButtons.Right : MouseButtons.Left)) return;
                    if (building && !Busy && p!=0 && e.Y>=TopBar+32 && e.X>=0 && e.X<Body.Width)
                    {
                        world.BuildArea(areaStart,p,ActiveKit[selection],turns,erasing,wallPath);
                        ShowMessage();
                    }
                    areaStart=0;
                    return;
                }
                if (wallStart!=0 && e.Button!=(erasing ? MouseButtons.Right : MouseButtons.Left)) return;
                if (wallStart!=0 && building && !Busy && p!=0 && DiveWorld.Z(wallStart)==world.Level &&
                    e.Y>=ToolBottom && e.X>=0 && e.X<Body.Width)
                {
                    TraceWall(e.Location);
                    if (wallEdges.Count!=0)
                    {
                        world.BuildEdges(wallEdges,erasing ? "remove" : ActiveKit[selection]);
                        ShowMessage();
                    }
                }
                wallStart=0;
            }

            private int ViewZoom { get { return world.Level==3 ? s.TownZoom : s.Zoom; } }
            private int wideZoom;
            private void ToggleCloseView()
            {
                if (ViewZoom>=80) Zoom((wideZoom!=0 ? wideZoom : world.Level==3 && s.Zoom<80 ? s.Zoom : 56)-ViewZoom);
                else { wideZoom=ViewZoom; Zoom(80-ViewZoom); }
            }

            private void Zoom(int by)
            {
                int value=Math.Max(32,Math.Min(96,ViewZoom+by));
                if (world.Level==3) s.TownZoom=value;
                else s.Zoom=value;
                world.Dirty = true;
            }

            private int Needle { get { return stirring ? (tick * 2) % 100 : Math.Abs((tick * (world.Active.Motion == "Hammer" ? 4 : 3)) % 200 - 100); } }
            private void Work(int position)
            {
                if (world.Job < 0 || flash > 0) return;
                flash = 5;
                int miss = Math.Abs(position - target);
                if (stirring) miss = Math.Min(miss, 100 - miss);
                if (miss > Tolerance) { flash = 9; return; }
                progress++;
                if (progress == 3 && world.Job == 0 && !stirring)
                {
                    stirring = true; progress = 0; target = 15; flash = 0;
                    return;
                }
                if (progress == 3)
                {
                    string fixture = DiveWorld.Fixture(world.Active.Output);
                    world.FinishJob();
                    if (fixture != null) selection = Math.Max(0,Array.IndexOf(ActiveKit, fixture));
                    SaveTown();
                    ShowMessage();
                }
                else target = stirring ? (progress == 1 ? 45 : 78) : (progress == 1 ? 74 : 48);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (counter != 0) { PickRow(e.Delta > 0 ? -1 : 1); return; }
                if (Busy) return;
                if (building && !ModifierKeys.HasFlag(Keys.Control)) SelectPiece(e.Delta > 0 ? -1 : 1);
                else Zoom(e.Delta > 0 ? 8 : -8);
            }

            private int PointAt(Point at)
            {
                if (at.Y < TopBar || at.Y >= Body.Height - BottomBar) return 0;
                int x = (int)Math.Floor((at.X - origin.X) / (double)ViewZoom);
                int y = (int)Math.Floor((at.Y - origin.Y) / (double)ViewZoom);
                return DiveWorld.Bounds(world.Level).Contains(x, y) ? DiveWorld.Cell(world.Level, x, y) : 0;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                e=InGame(e);
                if (atlas!=null) { mapMouse=e.Location; Invalidate(); return; }
                buildCursor=e.Location;
                hovered=PointAt(e.Location);
                if (areaStart!=0 && BuildKind==DiveWorld.TreeWall && hovered!=0 && !Busy && e.Y>=ToolBottom)
                    DiveWorld.TraceTrees(wallPath,hovered);
                if (wallStart!=0 && hovered!=0 && !Busy && e.Y>=ToolBottom && e.X>=0 && e.X<Body.Width)
                    TraceWall(e.Location);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (!Body.Contains(e.Location)) return;
                e=InGame(e);
                if (owner.diveMic == this) return;
                if (calendar)
                {
#if CHECKS
                    if (roster && new Rectangle(Body.Width/2+45,Body.Height/2-166,142,35).Contains(e.Location))
                    { roster=false; return; }
#endif
                    calendar=false;
                    return;
                }
                if (!Busy && !building && e.Y>=TopBar+8 && e.Y<TopBar+39 && e.X>=322 && e.X<590)
                {
#if CHECKS
                    roster=false;
#endif
                    ClearWalk(); calendar=true; return;
                }
                if (atlas!=null)
                {
                    if (e.Button==MouseButtons.Right || (e.Y<50 && e.X>Body.Width-140)) CloseMap();
                    return;
                }
                int x = e.X - Body.Width / 2, y = e.Y - Body.Height / 2;
                if (talking>=0) { if (e.Button==MouseButtons.Left) ChatClick(e.Location); return; }
                if (festival) { if (e.Button==MouseButtons.Left) FestivalClick(x,y); return; }
                if (household) { FarmClick(x,y); return; }
                if (adopting>=0)
                {
                    int plot=PointAt(e.Location);
                    if (e.Button==MouseButtons.Right) { Cancel(); return; }
                    if (plot>0 && world.Adopt(adopting,plot)) { adopting=-1; SaveTown(); }
                    ShowMessage();
                    return;
                }
                if (choosing)
                {
                    if (x>=-32 && x<296 && y>=-112 && y<68 && (y+112)%60<54)
                        look=(y+112)/60;
                    if (x >= -286 && x < -62 && y >= 106 && y < 153) Choose();
                    return;
                }
                if (basket)
                {
                    if (x >= -290 && x < 290 && y >= -111 && y < 65) PickFood((x + 290) / 116 + (y + 111) / 88 * 5);
                    if (y >= 111 && y < 154)
                    {
                        if (x >= 112 && x < 284) Cancel();
                        else if (world.AtFridge && x >= -290 && x < -97) TransferFood(true);
                        else if (world.AtFridge && x >= -89 && x < 104) TransferFood(false);
                    }
                    return;
                }
                if (counter != 0) { CounterClick(x, y); return; }
                if (world.Job >= 0)
                {
                    if (stirring)
                    {
                        double radius = Math.Sqrt(x * x + (y + 8) * (y + 8));
                        if (radius >= 41 && radius <= 88) Work((int)Math.Round(Angle(x, y + 8)));
                    }
                    else if (Math.Abs(x) <= 200 && y >= -44 && y <= 58) Work((x + 200) / 4);
                    return;
                }
                if (journal || world.Shop >= 0) { TownClick(x, y); return; }
                if (guide) { guide = false; return; }
                if (e.Y < TopBar)
                {
                    if (e.X >= Body.Width - 88) guide = true;
                    else if (e.X >= Body.Width - 184) ToggleBuild();
                    else if (e.X >= Body.Width - 262) OpenBasket();
                    else if (Body.Width >= 965 && e.X >= Body.Width - 386) OpenCounter(-1);
                    else if (Body.Width >= 1060 && e.X >= Body.Width - 480) OpenJournal(lot);
                    else if (Body.Width>=965 && e.X>=Body.Width-(Body.Width>=1060 ? 566 : 472)) OpenMap();
                    return;
                }
                if (!building && e.X>=12 && e.X<318 && e.Y>=TopBar+8 && e.Y<TopBar+39)
                { ClearWalk(); household=true; return; }
                if (!building && e.X>=12 && e.X<204 && e.Y>=Body.Height-BottomBar+11 && e.Y<Body.Height-BottomBar+65)
                {
                    world.Equip((e.X-12)/48);
                    ShowMessage();
                    return;
                }
                if (areaStart!=0 || wallStart!=0) return;
                if (building && e.Y>=TopBar && e.Y<TopBar+32 && e.X>=12 && e.X<12+BuildTools.Length*ToolWidth)
                {
                    SelectPiece(ToolSlot((e.X-12)/ToolWidth)-selection);
                    return;
                }
                if (building && SurfaceBar && e.Y>=TopBar+32 && e.Y<ToolBottom)
                {
                    for (int i=0;i<SurfaceTools.Length;i++)
                        if (SurfaceButton(i).Contains(e.Location)) { SelectPiece(9+i-selection); break; }
                    return;
                }
                if (building && e.Y >= Body.Height - BottomBar)
                {
                    int slot = (e.X - 12) / 54;
                    if (slot >= 0 && slot < 9) SelectPiece(slot - 4);
                    return;
                }
                if (building && e.Y<TopBar+32) return;
                int p = PointAt(e.Location);
                if (p == 0) return;
                if (building)
                {
                    buildCursor=e.Location;
                    BuildClick(p,e.Button==MouseButtons.Right);
                }
                else if (world.AnimalAt(p)!=null) { world.Tend(world.AnimalAt(p)); ShowMessage(); SaveTown(); }
                else Interact(world.SpeakerAt(p)>=0 ? p : world.At(p));
            }
        }
    }
}
