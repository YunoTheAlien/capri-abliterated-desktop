#if CHECKS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        internal void CheckLeaps(string output)
        {
            World.Life.Follow=false;
            foreach (int start in new[]{42121,51519,61327})
            {
                World.Visit(start);
                World.Hurt=0;
                World.S.Health=10;
                World.S.Monsters.Clear();
                int at=start==42121 ? 42020 : start==51519 ? 51520 : 61326;
                World.S.Monsters[at]=World.Level-2;
                World.Chase();
                var jump=World.Hops[at];
                if (!jump.Attack || jump.Target!=start) throw new Exception("Missing cave warning");
                using (var frame=new Bitmap(800,480))
                using (Graphics canvas=Graphics.FromImage(frame))
                {
                    Point camera=new Point(356-DiveWorld.X(start)*88,196-DiveWorld.Y(start)*88);
                    for (int i=1;i<=jump.Windup+DiveWorld.Hop.Flight+3;i++)
                    {
                        World.Chase();
                        if (i<jump.Windup+DiveWorld.Hop.Flight && World.S.Health!=10)
                            throw new Exception("Early cave damage");
                        if (i!=8 && i!=jump.Windup+4 && i!=jump.Windup+DiveWorld.Hop.Flight+3) continue;
                        World.LifeFraction=.5f;
                        canvas.Clear(Neon.Ground);
                        Scene(canvas,camera,88,i,false);
                        string phase=i==8 ? "warn" : i==jump.Windup+4 ? "leap" : "recover";
                        frame.Save(Path.Combine(output,"dive-"+phase+"-"+World.Level+".png"));
                    }
                }
                if (World.S.Health!=8 || !World.S.Monsters.ContainsKey(at))
                    throw new Exception("Cave impact or recovery");
            }
        }

        internal void CheckHouseWalk()
        {
            // Use the reopened copy in memory without replacing the save under test.
            World.S.Look=-1;
            World.Life.Follow=false;
            int clock=World.Life.Clock;
            AdvanceHouse(0);
            World.S.Her=1419;
            World.PreviousHer=1418;
            World.HerMotion=World.HerSpan=10;
            AdvanceHouse(450);
            if (World.Life.Clock!=clock+1 || HerShift(80)!=new Point(-44,0))
                throw new Exception("House skipped the middle of a step");
            using (var image=new Bitmap(558,312))
            using (Graphics g=Graphics.FromImage(image))
            {
                Rectangle room=RoomView(true);
                PointF offset=PointF.Empty;
                foreach (float zoom in new[]{1f,4f})
                {
                    int cell=(int)(zoom*Math.Min(558f/room.Width,312f/room.Height));
                    PaintCompact(g,image.Size,zoom,ref offset,true,0);
                    if (offset.X+(19-room.X)*cell+cell/2+HerShift(cell).X!=279 ||
                        offset.Y+(14-room.Y)*cell+cell/2!=156)
                        throw new Exception("Follow pin missed the walking position");
                }
                Scene(g,Point.Empty,32,0,false);
                if (playScale.Blocks.Count==0 || houseScale.Blocks.Count==0)
                    throw new Exception("House and Dive displaced each other's terrain");
                using (var edit=new Region(new Rectangle(2,2,8,8)))
                {
                    int blocks=playScale.Blocks.Count;
                    ClearScale(edit);
                    if (playScale.Blocks.Count>=blocks || playScale.Blocks.Count==0)
                        throw new Exception("Wide zoom edit invalidation");
                }
            }
            AdvanceHouse(999);
            if (World.Life.Clock!=clock+1 || HerShift(80)!=Point.Empty) throw new Exception("House step timing");
            AdvanceHouse(1000);
            AdvanceHouse(60000);
            if (World.Life.Clock!=clock+3) throw new Exception("House replayed hidden time");
        }
    }

    internal sealed partial class Companion
    {
        // Neoni's pictures laid again when her data folder lost them, never over one of hers; a door's deleted art stays
        // deleted; and her house's plan drawn on her painted house, not the bare floor of her walk boxes.
        private void SmokeNeoniHouse(List<string> checks, string output)
        {
            List<string> wrong = new List<string>();
            string fresh = Path.Combine(output, "laid-house");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            Mods.LayAsShipped = true;
            try
            {
                Mods.Stock(fresh);
                string art = Path.Combine(Mods.DoorFolder(fresh, "neoni"), "art");
                if (!File.Exists(Path.Combine(art, "house.jpg"))) { checks.Add("LIMIT Neoni's house: this build doesn't carry her pictures"); return; }
                foreach (string sheet in new[] {"verge","machiya","valley","garden","vegetables","trades","crossings","renovation","banks","rooftops","waterworks","orchard","livestock","pasture","flock","groves","wilds","critters","relics"})
                    using (var picture=new Bitmap(Path.Combine(art,"dive-"+sheet+".png")))
                    {
                        Size expected=sheet=="valley" || sheet=="garden" || sheet=="vegetables" || sheet=="waterworks" ? new Size(1254,1254) : new Size(1536,1024);
                        if (picture.Size!=expected || picture.GetPixel(0,0).A>1) wrong.Add("Invalid town sheet "+sheet);
                    }
                string[] paneIcons = {
                    "ui-house-fridge.png", "ui-house-computer.png", "ui-house-ink-ember.png", "ui-house-craft-corner.png", "ui-house-coop.png", "ui-house-garden.png", "ui-house-upgrades.png",
                    "ui-computer-groceries.png", "ui-computer-jobs.png", "ui-computer-workbook.png", "ui-computer-odd-jobs.png", "ui-computer-circuits.png", "ui-computer-budget.png",
                    "ui-ink-cookbooks.png", "ui-ink-writing.png", "ui-ink-journal.png", "ui-ink-dreams.png", "ui-craft-crafts.png", "ui-craft-block-placer.png",
                    "ui-coop-hens.png", "ui-coop-feed.png", "ui-coop-eggs.png", "ui-coop-treats.png", "ui-hen-brown.png", "ui-hen-cream.png", "ui-hen-speckled.png", "ui-hen-charcoal.png",
                    "ui-garden-empty.png", "ui-garden-workshop.png", "ui-wants.png", "ui-wants-shelf.png"
                };
                foreach (string name in paneIcons)
                {
                    string path = Path.Combine(art, name);
                    if (!File.Exists(path)) { wrong.Add(name + " not laid"); continue; }
                    try
                    {
                        using (Bitmap picture = new Bitmap(path))
                        {
                            bool clearEdge = Image.IsAlphaPixelFormat(picture.PixelFormat);
                            int clear = 0;
                            for (int y = 0; y < picture.Height; y++)
                                for (int x = 0; x < picture.Width; x++)
                                {
                                    int alpha = picture.GetPixel(x, y).A;
                                    if (alpha == 0) clear++;
                                    if ((x == 0 || y == 0 || x == picture.Width - 1 || y == picture.Height - 1) && alpha != 0) clearEdge = false;
                                }
                            if (!clearEdge || clear * 10 < picture.Width * picture.Height) wrong.Add(name + " has an opaque background or edge");
                        }
                    }
                    catch (Exception error) { wrong.Add(name + " didn't open: " + error.Message); }
                }
                string doorArt = Path.Combine(Mods.DoorFolder(fresh, Mods.DoorId), "art");
                string[] doorFiles = Directory.Exists(doorArt) ? Directory.GetFiles(doorArt) : new string[0];
                string dishes = Path.Combine(art, "dishes.png");
                foreach (string gone in new[] { "house.jpg", "house-parts.png", "house-her.png", "ui-house-fridge.png" }) File.Delete(Path.Combine(art, gone));
                File.WriteAllBytes(dishes, new byte[] { 1, 2, 3 });
                if (doorFiles.Length > 0) File.Delete(doorFiles[0]);
                Mods.Stock(fresh);
                foreach (string back in new[] { "house.jpg", "house-parts.png", "house-her.png", "ui-house-fridge.png" })
                    if (!File.Exists(Path.Combine(art, back))) wrong.Add(back + " not laid again");
                if (new FileInfo(dishes).Length != 3) wrong.Add("dishes.png laid over the one there");
                if (doorFiles.Length > 0 && File.Exists(doorFiles[0])) wrong.Add("a door's deleted " + Path.GetFileName(doorFiles[0]) + " laid again");
            }
            finally { Mods.LayAsShipped = false; }
            // Her own Neoni with its pictures gone, as after her data was cleared: stocked again at start, then her plan.
            Mods mods = ModList;
            string root = Path.GetDirectoryName(mods.Folder);
            string hers = Path.Combine(Mods.DoorFolder(root, "neoni"), "art");
            if (Directory.Exists(hers)) Directory.Delete(hers, true);
            Mods.Stock(root);
            string town = Path.Combine(Mods.HomeIn(Path.Combine(fresh, "mods"), "neoni"), "neoni" + Mods.CodeExtension);
            Func<ModFile, string, bool> askWas = mainframe.ModAsk;
            mainframe.ModAsk = delegate { return true; };
            try
            {
                mods.Clear();
                if (!mainframe.ImportMod(town)) throw new Exception("Neoni was refused: " + mainframe.ModStatusText);
                for (int i = 0; i < 200 && mods.PetId != "neoni"; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(25); }
                object pet = mods.Pet;
                if (pet == null) throw new Exception("Neoni didn't start");
                string data = Path.Combine(mods.HomeOf("neoni"), "neoni-data");
                if (!string.Equals(Path.GetFullPath(data), Path.GetFullPath(Mods.DoorFolder(root, "neoni")), StringComparison.OrdinalIgnoreCase))
                    wrong.Add("her Neoni's data folder " + data + " isn't where her pictures are laid");
                string painted = Path.Combine(Path.Combine(data, "art"), "house.jpg");
                CheckDive(checks, output, data);
                if (!File.Exists(painted)) wrong.Add("her house.jpg not laid again at start");
                else
                {
                    System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    using (Bitmap plan = (Bitmap)pet.GetType().GetMethod("Plan", hidden).Invoke(pet, null))
                    using (Bitmap house = new Bitmap(painted))
                    using (Bitmap sized = new Bitmap(plan.Width, plan.Height))
                    {
                        using (Graphics g = Graphics.FromImage(sized)) g.DrawImage(house, new Rectangle(0, 0, plan.Width, plan.Height));
                        // Points on a grid over the whole plan: her things and hens cover a few, the painted house the rest.
                        int same = 0, all = 0;
                        for (int y = 8; y < plan.Height; y += plan.Height / 12)
                            for (int x = 8; x < plan.Width; x += plan.Width / 16)
                            {
                                Color a = plan.GetPixel(x, y), b = sized.GetPixel(x, y);
                                all++;
                                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) <= 24) same++;
                            }
                        plan.Save(Path.Combine(output, "neoni-house.png"), System.Drawing.Imaging.ImageFormat.Png);
                        if (same * 10 < all * 8) wrong.Add("her plan's base isn't her painted house: " + same + " of " + all + " points match house.jpg (neoni-house.png)");
                    }
                }
            }
            finally { mainframe.ModAsk = askWas; }
            if (wrong.Count > 0) throw new Exception("Neoni's house pictures went wrong: " + string.Join("; ", wrong.ToArray()));
            checks.Add("PASS Neoni's house and 31 transparent pane icons missing from her data are laid again at start, every pane icon has a clear background and edge, a picture there is kept and a door's deleted art left deleted, and her house's plan is drawn on house.jpg, not the bare floor");
        }

        private void CheckDive(List<string> checks, string output, string data)
        {
            List<Mainframe.Tool> tools = mainframe.Tools();
            int house = tools.FindIndex(t => t.Id == "tile:neoni:neoni");
            if (house < 0 || tools.Count <= house + 1 || tools[house + 1].Short != "Neoni Dive" ||
                tools[house + 1].Section != "fun" || tools[house + 1].Icon != "neoni_dive")
                throw new Exception("Dive isn't beside Neoni in Fun");
            tools[house + 1].Open();
            Application.DoEvents();
            DiveWindow form = null;
            foreach (Form f in Application.OpenForms) if (f is DiveWindow) form = (DiveWindow)f;
            if (form == null) throw new Exception("No native Dive window");
            try
            {
                tools[house + 1].Open();
                int count = 0;
                foreach (Form f in Application.OpenForms) if (f is DiveWindow) count++;
                if (count != 1 || form.Owner != null) throw new Exception("Duplicate or dependent Dive window");
                Action<string> caption = form.CheckCaption;
                Size normal = form.Size;
                caption("Maximize");
                if (form.WindowState != FormWindowState.Maximized) throw new Exception("Maximize Dive");
                caption("Restore");
                if (form.WindowState != FormWindowState.Normal || form.Size != normal) throw new Exception("Restore Dive");
                caption("Minimize");
                if (form.WindowState != FormWindowState.Minimized) throw new Exception("Minimize Dive");
                tools[house + 1].Open();
                Application.DoEvents();
                if (form.WindowState != FormWindowState.Normal) throw new Exception("Reopen Dive");
                form.CheckTown(output);
                caption("Close");
                if (!form.IsDisposed) throw new Exception("Close Dive");
            }
            finally { if (!form.IsDisposed) form.Close(); }
            DiveWorld restored = new DiveWorld(data);
            if (restored.S.Look != 3 || restored.S.Outfit[3] != 1 || restored.Kind(1211) != "wall" || restored.S.Health != 10 ||
                restored.S.Bed != 1112 || restored.Kind(30613) != "inn" || restored.S.Meals != 4 ||
                restored.Stored(1127, "log") < 1 || !restored.S.Lights.ContainsKey(1128) ||
                restored.At(1517)!=1417 || restored.Turn(1417)!=1 || restored.S.Edges[DiveWorld.Edge(1619,1719)]!=DiveWorld.Door ||
                restored.WaterMask(21204,DiveWorld.PoolTile)!=15 || restored.Kind(21111)!=DiveWorld.PondTile ||
                !restored.Joined(20906,-1,0,DiveWorld.CounterTile))
                throw new Exception("Town save missed a change");
            using (var panel=new DiveSession(restored,delegate { return null; }))
                panel.CheckHouseWalk();
            using (var cave=new DiveSession(new DiveWorld(data),delegate { return null; }))
                cave.CheckLeaps(output);
            checks.Add("PASS Slime, bat and crystal crab warnings, impact timing and recovery");
            checks.Add("PASS House follows between squares at two zooms and keeps one household decision per second");
            checks.Add("PASS Neoni Dive fishing and saved meal, launch from Fun, one independent window, house and camera, crops, three workshops, building, shop, stair travel, cave and bed return, save reload");
            checks.Add("PASS Neoni Dive custom walking frames, wardrobe, watered crops and household fridge transfers including full-stack refusal");
            checks.Add("PASS Lantern Lane projects, invitations, journal, resident requests and stocked specials");
            checks.Add("PASS Neoni Dive recipe pages, slicing and stirring, cutting sticks, assembling a chest, blocked placement, stack transfer and saved lighting");
        }

        internal sealed partial class DiveWindow
        {
            private void CheckFloors()
            {
                // A redraw of any selection must match the same pixels in a
                // continuous floor, including partial boards and grout lines.
                const int w=512,h=128;
                using (Bitmap full=new Bitmap(w,h))
                using (Bitmap cells=new Bitmap(w,h))
                using (Graphics a=Graphics.FromImage(full))
                using (Graphics b=Graphics.FromImage(cells))
                {
                    a.PixelOffsetMode=b.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    a.InterpolationMode=b.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                    foreach (string kind in new[]{"wood-planks","floor-wood-floor","floor-slate-tile","floor-steel-tile","floor-sterile-tile","cobblestone","flagstone"})
                    {
                        a.Clear(Color.Black);
                        b.Clear(Color.White);
                        if (!session.FloorSurface(a,kind,64,640,new Rectangle(0,0,w,h))) throw new Exception("Missing "+kind);
                        for (int y=0;y<h;y+=64)
                            for (int x=w-64;x>=0;x-=64)
                                session.FloorSurface(b,kind,x+64,y+640,new Rectangle(x,y,64,64));
                        int changed=0;
                        for (int y=0;y<h;y++)
                            for (int x=0;x<w;x++)
                            {
                                Color pixel=full.GetPixel(x,y);
                                if (pixel!=cells.GetPixel(x,y)) throw new Exception("Floor seam "+kind);
                                if (x<192 && pixel!=full.GetPixel(x+192,y)) changed++;
                            }
                        if (changed<w*h/4) throw new Exception("Repeated three-cell floor "+kind);
                    }
                }
            }

            internal void CheckTown(string output)
            {
                Action<string> shot = delegate(string name)
                {
                    using (Bitmap image = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(image, new Rectangle(0, 0, Width, Height));
                        image.Save(Path.Combine(output, "dive-" + name + ".png"));
                    }
                };
                Action<bool, string> check = delegate(bool ok, string label) { if (!ok) throw new Exception("Neoni Dive   " + label); };
                check(FormBorderStyle == FormBorderStyle.None && Region != null && FrameHit(new Point(80,20)) == 2 &&
                    FrameHit(Body.Location + new Size(30,20)) == 1 && FrameHit(new Point(Width-10,Height-10)) == 17,
                    "Master frame, title drag, playable area and resize grip");
                Func<MouseButtons,int,int,int,int,MouseEventArgs> mouse = (button,clicks,x,y,delta) =>
                    new MouseEventArgs(button,clicks,x+Body.X,y+Body.Y,delta);
                shot("welcome");
                ChangeFeature(4, 1);
                shot("wardrobe");
                using (Bitmap sheet = new Bitmap(4 * 128, 8 * 160))
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    for (int body = 0; body < 2; body++)
                    {
                        int[] appearance = body == 0 ? outfit : new[] { 1, 2, 1, 4, 1, 2, 3, 1, 2 };
                        for (int face = 0; face < 4; face++)
                            for (int phase = 0; phase < 4; phase++)
                            {
                                int left = phase * 128, top = (body * 4 + face) * 160;
                                session.Actor(g, 3, face, phase, left + 64, top + 154, 160, appearance);
                                int count = 0;
                                for (int x = 0; x < 128; x++)
                                    for (int y = 0; y < 160; y++)
                                        if (sheet.GetPixel(left + x, top + y).A > 0)
                                        {
                                            check(x > 0 && x < 127 && y > 0 && y < 159, "clipped traveller");
                                            count++;
                                        }
                                check(count > 2200, "empty walking frame");
                            }
                    }
                    sheet.Save(Path.Combine(output, "dive-travellers.png"));
                }
                Choose();
                shot("house");
                Func<int, bool> keyWas = KeyHeld;
                try
                {
                    KeyHeld = vk => vk == (int)Keys.E;
                    // A hidden desktop cannot hold foreground focus. Model activation along with the physical key.
                    testFocused = true;
                    OnKeyDown(new KeyEventArgs(Keys.E));
                    check(owner.diveMic == this && owner.pushing, "nearby E   picking=" + owner.mainframe.Picking + "   transcribing=" + owner.transcribing + "   pushing=" + owner.pushing);
                    OnKeyUp(new KeyEventArgs(Keys.E));
                    check(owner.diveMic == null && !owner.pushing, "release E");
                    OnKeyDown(new KeyEventArgs(Keys.E));
                    check(owner.diveMic == this, "second press");
                    OnDeactivate(EventArgs.Empty);
                    check(owner.diveMic == null && !owner.pushing, "focus loss");
                }
                finally { testFocused = false; KeyHeld = keyWas; Release(); }
                check(!world.Life.Follow,"Independent by default");
                object companion=owner.ModList.Pet;
                companion.GetType().GetMethod("GoTo",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                    .Invoke(companion,new object[]{"fridge"});
                for (int i=0;i<80 && world.Activity!="At the fridge";i++)
                {
                    world.LifeStep();
                    for(int j=0;j<10;j++) world.AnimateLife();
                }
                check(world.Activity=="At the fridge" && world.At(s.Her+DiveWorld.Steps[world.HerFacing])==DiveWorld.HomeFridge,
                    "Household destination "+world.Activity+" at "+s.Her);
                shot("find-fridge");
                OnKeyDown(new KeyEventArgs(Keys.C)); OnKeyUp(new KeyEventArgs(Keys.C));
                check(world.Life.Follow && world.Move(0) && DiveWorld.Distance(s.Player, s.Her) == 1, "walking by request");
                world.Visit(31620);
                OnKeyDown(new KeyEventArgs(Keys.W));
                WalkFrame(46);
                check(world.StepLeft > 0 && world.StepLeft < DiveWorld.StepDuration, "smooth step");
                OnKeyDown(new KeyEventArgs(Keys.A));
                WalkFrame(80);
                check(s.Player == 31519, "newest held key wins");
                OnKeyUp(new KeyEventArgs(Keys.A));
                WalkFrame(126);
                check(s.Player == 31519 && s.Facing == 0 && world.StepLeft == 0, "back to held key at blocked tile");
                OnKeyDown(new KeyEventArgs(Keys.S));
                check(s.Player == 31619, "no delay after blocked move");
                Release();
                check(directions.Count == 0 && world.StepLeft == 0, "release movement");
                world.Visit(31620);
                OnKeyDown(new KeyEventArgs(Keys.D));
                WalkFrame(40);
                OnKeyDown(new KeyEventArgs(Keys.A));
                check(s.Player == 31620 && world.StepLeft == 40 && s.Facing == 3, "reverse a partial step");
                OnKeyUp(new KeyEventArgs(Keys.A));
                WalkFrame(40);
                check(s.Player == 31621 && s.Facing == 1, "resume after reversal");
                Release();
                world.Visit(31620);
                OnKeyDown(new KeyEventArgs(Keys.D));
                WalkFrame(32);
                OnKeyDown(new KeyEventArgs(Keys.W));
                OnKeyUp(new KeyEventArgs(Keys.W));
                WalkFrame(DiveWorld.StepDuration-32);
                check(s.Facing==1,"Released turn overrode the held direction");
                Release();
                s.Zoom = 32; world.Visit(1512); shot("garden-wide");
                // Test on the grass west of the house, at the same scale
                // as the spring walk. Keep the rest of the run unchanged.
                int gardenBoards=s.Boards;
                s.Boards=100;
                world.Visit(1609); world.MoveHer(1610);
                world.BuildArea(1105,1411,DiveWorld.PondTile,0,false);
                world.BuildArea(1506,1510,DiveWorld.PondTile,0,false);
                check(s.Boards==67 && world.WaterMask(1309,DiveWorld.PondTile)==15,"Joined garden pond");
                world.Visit(1308); world.MoveHer(1309);
                s.Zoom=80; messageUntil=0; shot("garden-pond");
                world.BuildArea(1210,1210,DiveWorld.PondTile,0,true);
                check(world.Free(1210) && !world.InWater(1210) && world.WaterMask(1310,DiveWorld.PondTile)==14,"Pond island");
                shot("garden-island");
                world.Visit(1609); world.MoveHer(1610);
                world.BuildArea(1105,1511,DiveWorld.PondTile,0,true);
                check(s.Boards==100 && world.Free(1309),"Lift joined pond");
                world.Build(1205,DiveWorld.Greenhouse);
                world.Build(1109,DiveWorld.Greenhouse,1);
                check(world.At(1307)==1205 && world.At(1310)==1109,"Greenhouse footprints");
                world.Visit(1408); world.MoveHer(1409); messageUntil=0; shot("greenhouse-turn");
                world.Build(1205,"remove"); world.Build(1109,"remove");
                check(s.Boards==100 && world.Free(1307) && world.Free(1310),"Lift both greenhouses");
                s.Boards=gardenBoards;
                s.Zoom = 88; world.Visit(1019); messageUntil = 0; shot("fitted-kitchen");
                world.Visit(1319); world.MoveHer(1323); messageUntil=0; shot("sofa");
                world.Visit(1415); Interact(1414);
                check(world.Seated==1414,"usable chair");
                shot("seated"); Interact(1414);
                world.Visit(1622); messageUntil=0; shot("cutaway");
                world.Visit(1019); world.MoveHer(1018); messageUntil=0; shot("doorways");
                world.Visit(923); world.MoveHer(924); messageUntil=0; shot("bathroom");
                world.Visit(1228); world.MoveHer(1229); messageUntil=0; shot("workshop");
                world.Visit(1328); messageUntil=0; shot("side-door");
                s.Zoom = 44; world.Visit(1119); world.MoveHer(1120); messageUntil = 0; shot("original-home");
                world.Visit(1223); messageUntil=0; shot("hall");
                ToggleBuild();
                Action<int,int> place = delegate(int tile,int dy)
                {
                    int px=origin.X+DiveWorld.X(tile)*s.Zoom+s.Zoom/2;
                    int py=origin.Y+DiveWorld.Y(tile)*s.Zoom+dy;
                    OnMouseDown(mouse(MouseButtons.Left,1,px,py,0));
                    OnMouseUp(mouse(MouseButtons.Left,1,px,py,0));
                };
                place(1416,22);
                check(moving==1416,"pick up coffee table");
                OnKeyDown(new KeyEventArgs(Keys.R)); OnKeyUp(new KeyEventArgs(Keys.R));
                place(1417,22);
                check(moving==0 && world.At(1517)==1417 && world.Free(1416),"turn and move table");
                shot("rearrange");
                OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                int startX=origin.X+17*s.Zoom+22, startY=origin.Y+11*s.Zoom+43;
                foreach (MouseButtons button in new[] { MouseButtons.Left,MouseButtons.Right })
                {
                    OnMouseDown(mouse(button,1,startX,startY,0));
                    OnMouseMove(mouse(button,0,startX+s.Zoom,startY,0));
                    if (button==MouseButtons.Left) shot("wall-run");
                    OnMouseUp(mouse(button,1,startX+s.Zoom,startY,0));
                    check(world.Passage(1117,1217)==(button==MouseButtons.Right) &&
                        world.Passage(1118,1218)==(button==MouseButtons.Right),"wall drag");
                }
                place(1619,43);
                check(!world.Passage(1619,1719),"close front wall");
                OnKeyDown(new KeyEventArgs(Keys.D3)); OnKeyUp(new KeyEventArgs(Keys.D3));
                place(1619,43);
                check(world.Passage(1619,1719) && s.Boards==2,"restore doorway");
                shot("edges");
                ToggleBuild();
                world.Build(916,"remove"); shot("lift-table");
                world.Build(916,"neoni-dining-set");
                check(world.Kind(916) == "neoni-dining-set" && s.Boards == 2, "restore original furniture");
                s.Zoom = 56;
                world.Visit(1916);
                world.Use(1916);
                world.Use(1916);
                check(s.Roots == 3 && s.Due.ContainsKey(1916), "harvest and plant");
                world.Grow(DiveWorld.Now + 60);
                check(world.Kind(1916) == "neoni-grow-bed-mature", "plant growth");
                int tree=0;
                foreach (var item in s.Pieces)
                    if (item.Value=="tree" && DiveWorld.Distance(item.Key,1806)<=3) { tree=item.Key; break; }
                check(tree!=0,"Home forest pocket");
                world.Visit(tree+100);
                s.Facing=0;
                Interact(tree); GatherFrame(310);
                OnKeyDown(new KeyEventArgs(Keys.S));
                check(gathering == 0 && s.Timber == 6, "walk cancels gathering");
                Release();
                world.Visit(tree+100); s.Facing=0;
                shot("chop-hint");
                Interact(tree); GatherFrame(425); shot("chopping");
                Interact(tree); GatherFrame(430);
                check(world.At(tree)==0, "Tree still occupies tile");
                check(s.Timber == 9 && world.Free(tree) && world.Move(0), "wood and free path");
                WalkFrame(126); shot("cleared");
                check(s.Cleared.Contains(tree), "Keep the trail clear");
                world.Visit(1527);
                world.Use(DiveWorld.Downstairs);
                check(world.Level == 1, "basement");
                world.Use(11615);
                check(world.Level == 0, "upstairs");
                world.Visit(2120);
                world.Use(2220);
                check(world.Level == 3, "town");
                Action<string> mapShot = delegate(string name)
                {
                    Rectangle bounds = DiveWorld.Bounds(world.Level);
                    int scale = world.Level == 3 ? 30 : world.Level == 0 ? 32 : world.Level >= 7 ? 84 : 48;
                    using (Bitmap map = new Bitmap(bounds.Width * scale, bounds.Height * scale))
                    using (Graphics graphics = Graphics.FromImage(map))
                    {
                        session.Scene(graphics, new Point(-bounds.Left * scale,-bounds.Top * scale),scale,0,false);
                        map.Save(Path.Combine(output, name + ".png"));
                    }
                };
                mapShot("lane-start");
                world.Visit(31013); world.MoveHer(31113); messageUntil=0; shot("market-front");
                world.Visit(30931); world.MoveHer(30930); messageUntil=0; shot("outside-workbench");
                world.Visit(31620);
                shot("lane");
                world.Visit(31411); world.Use(31109);
                check(world.Level == 7, "market");
                mapShot("market");
                ToggleBuild();
                check(building,"Town build mode");
                ToggleBuild();
                world.Visit(71419); world.Use(71319);
                world.Trade(false);
                check(s.Coins == 6, "trade");
                Cancel();
                world.Visit(71720); world.Use(71820);
                check(s.Player == 31411, "market door");
                world.Visit(30620); world.Use(30520);
                check(world.Level == 4, "cave");
                mapShot("glowpool");
                world.Visit(41211); Interact(41111); GatherFrame(495); shot("mining"); GatherFrame(500);
                shot("cave");
                world.Strike();
                check(s.Ore == 2 && world.Swing > 0, "ore and pulse");
                world.Visit(40929); world.Use(40829);
                check(world.Level == 5, "cave stair");
                mapShot("railway");
                world.Visit(51512); messageUntil=0; shot("bat");
                OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                world.Strike();
                check(world.Wand && world.SpellPath.Count>1,"Lotus wand");
                messageUntil=0; shot("wand");
                world.Visit(50929); world.Use(50829);
                check(world.Level == 6 && world.Free(s.Player), "crystal chamber");
                mapShot("crystals");
                world.Equip(0); world.Visit(61327); messageUntil=0; shot("crab");
                world.Visit(62210);
                world.Use(62110);
                check(world.Level == 5, "crystal return");
                int[] work = { DiveWorld.HomeStove, 11219, DiveWorld.HomeBench };
                for (int j = 0; j < 3; j++)
                {
                    world.Visit(work[j] + 100);
                    Interact(work[j]);
                    check(counter == work[j], "recipe list");
                    shot("recipes-" + j);
                    CounterKey(Keys.Enter, false);
                    check(world.Job == j, "station " + j);
                    shot("job-" + j);
                    Work(0);
                    check(progress == 0, "miss");
                    for (int i = 0; i < 3; i++) { flash = 0; Work(target); }
                    if (j == 0)
                    {
                        check(stirring && s.Meals == 1, "stir before serving");
                        shot("stir");
                        for (int i = 0; i < 3; i++) { flash = 0; Work(target); }
                    }
                    check(world.Job < 0, "work incomplete");
                }
                check(s.Meals == 3 && s.Bars == 2 && s.Boards == 6, "work outputs");
                world.Visit(1918);
                s.Crop = 5;
                world.Use(1918);
                world.Use(1918);
                check(s.Watered.ContainsKey(1918) && world.Plant(1918) == 5, "bed variety");
                shot("sprouts");
                world.Grow(DiveWorld.Now + 90);
                shot("garden");
                world.Use(1918);
                check(world.Count(5) == 4, "tomatoes");
                world.Visit(820);
                Interact(DiveWorld.HomeFridge);
                check(basket && world.AtFridge, "fridge open");
                int before = int.Parse(world.Stock(5));
                world.Share(5, true);
                check(world.Count(5) == 3 && int.Parse(world.Stock(5)) == before + 1, "fridge deposit");
                RefreshStock();
                shot("fridge");
                world.Share(5, false);
                check(world.Count(5) == 4 && int.Parse(world.Stock(5)) == before, "fridge withdrawal");
                int portions = int.Parse(world.Stock(DiveWorld.Meal));
                world.Share(DiveWorld.Meal, true);
                check(s.Meals == 2 && int.Parse(world.Stock(DiveWorld.Meal)) == portions + 1, "stored lunch");
                world.Share(DiveWorld.Meal, false);
                check(s.Meals == 3, "packed lunch");
                // The household garden check may already have filled this stack.
                bool stocked = world.Stock(1) == "1";
                s.Produce[0] = stocked ? 1 : 2;
                if (!stocked) world.Share(1, true);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    check(world.Count(1) == 1 && world.Stock(1) == "1", "lettuce deposit");
                    world.Share(1, true);
                    check(world.Count(1) == 1 && world.Stock(1) == "1", "lettuce cap");
                    world.Share(1, false);
                    check(world.Count(1) == 2 && world.Stock(1) == "0", "whole lettuce");
                    if (attempt == 0 || stocked) world.Share(1, true);
                }
                Cancel();
                s.Crop = 0;
                world.Visit(31015); Interact(30613);
                check(journal && lot == 1, "tea house project");
                shot("project");
                TownKey(Keys.Enter);
                TownClick(40,91);
                TownKey(Keys.F);
                mapShot("tea-room");
                check(world.Level == 8 && s.Boards == 2, "construction");
                world.Visit(1419);
                world.Build(1212, "wall");
                world.Build(1212, "wall");
                check(s.Boards == 1 && !world.Free(1212), "collision");
                world.Build(1212, "remove");
                world.Build(1112, "neoni-single-bed");
                world.Visit(1312);
                world.Use(1112);
                check(s.Bed == 1112, "bed");
                world.Build(1514, "remove");
                world.Build(1211, "wall");
                world.Visit(42220);
                check(!s.Monsters.ContainsKey(42220) && !s.Monsters.ContainsKey(42120), "safe cave return");
                world.Visit(41211);
                world.Hurt = 0; s.Health = 2;
                world.Chase();
                check(s.Health==2 && world.Hops.Count>0,"slime alert before damage");
                for(int i=0;i<9;i++) world.Chase();
                messageUntil=0; shot("slime-alert");
                for(int i=0;i<10;i++) world.Chase();
                shot("slime-hop");
                for(int i=0;i<4;i++) world.Chase();
                check(world.Level == 0 && world.Adjacent(s.Bed) && s.Health == 10, "respawn");
                ToggleBuild();
                shot("build");
                ToggleBuild();
                world.Visit(1128);
                Action<string> make = delegate(string id)
                {
                    Interact(DiveWorld.HomeBench);
                    int pick = plans.FindIndex(plan => plan.Id == id);
                    check(pick >= 0, "recipe " + id);
                    PickRow(pick);
                    CounterKey(Keys.Enter, false);
                    check(world.Job == 2, "start " + id);
                    shot(id);
                    for (int i = 0; i < 3; i++) { flash = 0; Work(target); }
                    check(world.Job < 0, "complete " + id);
                };
                make("batch");
                make("cut-sticks");
                make("chest");
                check(DiveWorld.Kit[selection] == DiveWorld.Chest, "select chest");
                world.Build(916, DiveWorld.Chest);
                check(world.Held("chest") == 1 && world.Kind(916) == "neoni-dining-set", "occupied tile");
                world.Build(1127, DiveWorld.Chest);
                Interact(1127);
                check(counter == 1127, "open chest");
                int wood = s.Timber;
                CounterKey(Keys.G, true);
                check(s.Timber == 0 && world.Stored(1127, "log") == wood, "store wood");
                shot("chest-open");
                CounterKey(Keys.T, false);
                check(s.Timber == 1, "take one");
                Cancel();
                world.Give("lamp", 1);
                world.Visit(1129);
                world.Build(1128, DiveWorld.Lamp);
                Interact(1128);
                check(s.Lights.ContainsKey(1128), "switch");
                shot("lit");
                OpenCounter(-1);
                CounterKey(Keys.Right, false);
                shot("tools");
                Cancel();
                Interact(DiveWorld.HomeBench);
                CounterKey(Keys.Right, false);
                shot("bench-page-two");
                Cancel();
                Interact(DiveWorld.HomeBench);
                PickRow(plans.FindIndex(plan => plan.Id == "split-boards"));
                CounterKey(Keys.Enter, false);
                check(world.Job == 2, "start before cancellation");
                Work(target);
                Cancel();
                check(s.Timber == 1 && world.Job == -1, "cancelled work");
                using (Bitmap image = new Bitmap(558, 312))
                using (Graphics g = Graphics.FromImage(image))
                {
                    PointF offset = PointF.Empty;
                    session.Compact(g, image.Size, 2, ref offset, true);
                    image.Save(Path.Combine(output, "dive-follow.png"));
                }
                mapShot("garden");
                world.Visit(11715); shot("basement");
                world.Visit(21725); shot("upstairs");
                world.Visit(71419);
                Interact(71319);
                check(world.Shop == 0, "market counter");
                world.Give("carrot", 2);
                TownKey(Keys.D5);
                TownClick(0,93);
                check(s.Town[0].Done == 1, "deliver to Pip");
                shot("trading");
                TownKey(Keys.D4);
                check(s.Town[0].Specials == 1, "special");
                Cancel();
                s.Boards = 12; s.Stone = 9; s.Bars = 3;
                for (int i = 2; i < 5; i++)
                {
                    world.Visit(DiveWorld.Doorsteps[i]);
                    Interact(DiveWorld.Sites[i]);
                    for (int stage = 0; stage < 4; stage++)
                    {
                        if (i==2)
                        {
                            check(world.Stage(i)==stage,"Construction sequence");
                            Cancel(); messageUntil=0; shot("repair-"+stage);
                            Interact(DiveWorld.Sites[i]);
                        }
                        TownKey(Keys.Enter);
                    }
                    check(world.Level == i+7 && !journal, "resident moved in");
                    mapShot("inside-" + i);
                }
                world.Visit(31620);
                mapShot("lane-full");
                OnKeyDown(new KeyEventArgs(Keys.M)); OnKeyUp(new KeyEventArgs(Keys.M));
                check(atlas!=null,"open map");
                shot("map");
                var clinic=places.Find(m=>m.At==s.Lots[4]);
                Point targetIcon=Project(new Point(clinic.Icon.X+clinic.Icon.Width/2,clinic.Icon.Y+clinic.Icon.Height/2));
                OnMouseMove(new MouseEventArgs(MouseButtons.None,0,targetIcon.X+Body.X,targetIcon.Y+Body.Y,0));
                check(MapHover()!=null && MapHover().Name=="Clinic","map hover");
                shot("map-hover");
                OnKeyDown(new KeyEventArgs(Keys.M)); OnKeyUp(new KeyEventArgs(Keys.M));
                check(atlas==null,"close map");
                OnKeyDown(new KeyEventArgs(Keys.K)); OnKeyUp(new KeyEventArgs(Keys.K));
                check(counter<0,"materials shortcut");
                Cancel();
                world.Visit(32757);
                shot("mill-farm");
                Interact(32556);
                check(counter==32556 && world.Kind(counter)==DiveWorld.Greenhouse,"greenhouse counter");
                int seedsBefore=s.Seeds;
                s.Seeds=3;
                CounterClick(-200,-60);
                CounterKey(Keys.I,false);
                CounterKey(Keys.Right,false);
                CounterKey(Keys.F,false);
                check(s.Seeds==1 && world.Tray(counter,0).Crop!=world.Tray(counter,1).Crop,"separate crops");
                world.Tray(counter,0).Due=DiveWorld.Now;
                messageUntil=0;
                shot("greenhouse");
                CounterClick(-200,-60);
                check(world.Used(counter)==1 && s.Seeds==3,"pick one slot");
                Cancel();
                s.Seeds=seedsBefore;
                world.Visit(31620);
                using (Bitmap frame = new Bitmap(ClientSize.Width,ClientSize.Height))
                using (Graphics canvas = Graphics.FromImage(frame))
                {
                    System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int i=0; i<60; i++) session.Scene(canvas,new Point(-580-i,-560),56,i,false);
                    File.WriteAllText(Path.Combine(output,"dive-render.txt"),watch.ElapsedMilliseconds + " ms for 60 cached town frames");
                    watch.Restart();
                    for (int i=0;i<60;i++) session.Scene(canvas,new Point(-900-i*9,-1050),88,i,false);
                    File.AppendAllText(Path.Combine(output,"dive-render.txt"),Environment.NewLine+watch.ElapsedMilliseconds+" ms for 60 panning frames at 88 px");
                }
                world.Visit(31020); messageUntil=0; shot("market-street");
                ToggleBuild();
                SelectPiece(3);
                int funds=s.Boards;
                s.Boards+=10;
                BuildClick(30821,false);
                check(world.Kind(30821)==DiveWorld.Stations[2],"Town placement "+world.Message);
                messageUntil=0;
                shot("town-build");
                BuildClick(30821,true);
                check(world.At(30821)==0 && s.Boards==funds+10,"Town placement refund");
                s.Boards=funds;
                ToggleBuild();
                world.Visit(33715); messageUntil=0; shot("woods");
                world.Visit(33748); messageUntil=0; shot("east-woods");
                world.Visit(31315); world.MoveHer(31416);
                int revision=world.Revision;
                check(world.Kind(31316)=="lantern" && s.Lights.ContainsKey(31316),"Public lantern");
                world.Use(31316); messageUntil=0; shot("lamp-off");
                check(!s.Lights.ContainsKey(31316) && world.Revision==revision,"Extinguish lantern");
                world.Use(31316); messageUntil=0; shot("lamp");
                check(s.Lights.ContainsKey(31316) && world.Revision==revision,"real-time street light");
                check(world.Relocate(31316,31216,"lantern",0) && s.Lights.ContainsKey(31216) &&
                    !s.Lights.ContainsKey(31316),"move lit lamp");
                shot("lamp-moved");
                check(world.Relocate(31216,31316,"lantern",0),"restore lamp");
                check(ViewZoom==80,"close camera");
                world.Visit(31729); world.MoveHer(31629); messageUntil=0; shot("clinic-walk");
                world.Visit(31123); world.MoveHer(31023); messageUntil=0; shot("cross-street");
                world.Visit(32425); world.MoveHer(32426); messageUntil=0; shot("home-walk");
                world.Visit(32449); world.MoveHer(32450); messageUntil=0; shot("garden-gates");
                world.Visit(32149); world.MoveHer(32150); messageUntil=0; shot("farm-track");
                world.Visit(31921); world.MoveHer(32021); messageUntil=0; shot("garden-fence");
                world.Visit(31136); world.MoveHer(31236); messageUntil=0; shot("mill-bridge");
                world.Visit(31116); world.MoveHer(31117); messageUntil=0; shot("tea-walk");
                world.Visit(31417); world.MoveHer(31419);
                world.Use(31317);
                check(world.Seated==31317,"Market bench");
                messageUntil=0; shot("park-seat");
                world.Use(31317);
                world.Visit(31709); world.MoveHer(31708); messageUntil=0; shot("board-scale");
                world.Visit(32856); world.MoveHer(32855); messageUntil=0; shot("farm-storage");
                world.Visit(30647); world.MoveHer(30646); messageUntil=0; shot("apple-grove");
                world.Visit(33510); world.MoveHer(33511); messageUntil=0; shot("maples");
                world.Visit(34925); world.MoveHer(34926); shot("bamboo");
                world.Visit(33545); world.MoveHer(33546); shot("cedars");
                world.Visit(34952); world.MoveHer(34953); shot("wisteria");
                world.Visit(34636); world.MoveHer(34736); shot("wood-bridge");
                world.Visit(33536); world.MoveHer(33535);
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(world.CastTicks>0,"cast from jetty");
                while(!world.Hooked) world.FishingStep();
                shot("fishing");
                int catchMeals=s.Meals;
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(world.CastTicks==0 && s.Meals==catchMeals+1,"reel in catch");
                world.Visit(32714); world.MoveHer(32814); messageUntil=0; shot("well-scale");
                world.Visit(32326); world.MoveHer(32327); messageUntil=0; shot("door-scale");
                world.Visit(31053); world.MoveHer(31152); messageUntil=0; shot("cottage-scale");
                world.Visit(32511); world.MoveHer(32510); messageUntil=0; shot("lotus-bank");
                world.Visit(32514); world.MoveHer(32513); messageUntil=0; shot("spring-walk");
                ToggleCloseView();
                check(ViewZoom==56 && s.Zoom==56,"return camera");
                world.Visit(33114); messageUntil=0; shot("glade");
                world.Visit(31136); messageUntil=0; shot("bridge");
                world.Visit(32235); world.MoveHer(32236); messageUntil=0; shot("south-bridge");
                world.Visit(32249); messageUntil=0; shot("fields");
                world.Visit(31053); messageUntil=0; shot("mill-cottage");
                world.Use(30751);
                check(world.Level==16,"Enter mill cottage");
                shot("inside-mill-cottage");
                world.Use(161820);
                check(world.Level==3 && s.Player==31053,"Return to farm gate");
                world.Visit(32825); shot("pavilion");
                world.Visit(31219); shot("canopy");
                shot("square");
                world.Visit(DiveWorld.HomeStep);
                shot("front-gate");
                // An open test terrace on the upper floor, outside the starter room.
                world.Visit(21208);
                world.MoveHer(21209);
                int boards=s.Boards, zoom=s.Zoom;
                s.Zoom=72;
                s.Boards=100;
                for (int y=7;y<=17;y++)
                    for (int x=1;x<=14;x++) s.Floors[20000+y*100+x]="wood-planks";
                world.Build(20903,"neoni-cafe-service-counter");
                world.Build(20906,DiveWorld.CounterTile);
                world.Build(20907,"neoni-straight-counter");
                world.Build(20909,"neoni-clinic-reception");
                world.Build(20911,"neoni-straight-counter");
                world.Build(21503,"neoni-cafe-booth");
                world.Build(21505,"neoni-cafe-booth");
                world.Build(21510,"neoni-public-bench");
                world.Build(21512,"neoni-public-bench");
                ToggleBuild();
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                world.Build(21107,DiveWorld.Desk);
                world.Build(21207,DiveWorld.OfficeChair);
                check(s.Tops.Count==0,"Blank surfaces at generation");
                messageUntil=0;
                shot("clear-tops");
                ToggleBuild();
                CheckFloors();
                foreach (int scale in new[]{32,56,96})
                {
                    s.Zoom=scale;
                    shot("floor-"+scale);
                }
                s.Zoom=72;
                ToggleBuild();
                shot("floor-build");
                OnKeyDown(new KeyEventArgs(Keys.D0)); OnKeyUp(new KeyEventArgs(Keys.D0));
                Action<int> tool=delegate(int i)
                {
                    OnMouseDown(mouse(MouseButtons.Left,1,12+i*ToolWidth+20,TopBar+47,0));
                    check(selection==9+i,"Surface tool "+i);
                };
                place(21107,32);
                check(s.Tops.ContainsKey(21107) && s.Tops[21107].Kind==DiveWorld.Monitor && world.Kind(21207)==DiveWorld.OfficeChair,"Place monitor on desk");
                tool(1); place(20905,30);
                tool(2); place(20907,30);
                tool(3); place(20903,30);
                tool(4); place(20904,30);
                tool(5); place(21108,30);
                tool(0); place(20909,30);
                check(s.Tops.Count==7 && world.Free(21009),"Monitor does not create chair");
                messageUntil=0;
                shot("surface-tools");
                OnKeyDown(new KeyEventArgs(Keys.D1)); OnKeyUp(new KeyEventArgs(Keys.D1));
                place(20909,30); place(20910,30);
                check(s.Tops.ContainsKey(20910) && !s.Tops.ContainsKey(20909),"Lift just monitor");
                place(21207,30); place(21210,30);
                check(world.Free(21207) && world.Kind(21210)==DiveWorld.OfficeChair && s.Tops.ContainsKey(21107),"Move just chair");
                ToggleBuild();
                messageUntil=0;
                shot("tops");
                world.Build(21210,"remove");
                world.Build(21107,"remove");
                world.Build(21108,"remove");
                world.Build(21107,"remove");
                ToggleBuild();
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                shot("terrace");
                OnKeyDown(new KeyEventArgs(Keys.D2)); OnKeyUp(new KeyEventArgs(Keys.D2));
                int wallStock=s.Boards;
                Func<MouseButtons,int,int,MouseEventArgs> vertex=(button,col,row)=>mouse(button,1,
                    origin.X+col*s.Zoom,origin.Y+row*s.Zoom,0);
                OnMouseDown(vertex(MouseButtons.Left,10,11));
                OnMouseUp(vertex(MouseButtons.Left,13,11));
                OnMouseDown(vertex(MouseButtons.Left,13,11));
                OnMouseUp(vertex(MouseButtons.Left,13,14));
                check(s.Boards==wallStock-6 && !world.Passage(21012,21112) && !world.Passage(21312,21313) &&
                    world.Passage(21412,21413) && world.Passage(21013,21113),"L corner snaps exactly");
                OnMouseDown(vertex(MouseButtons.Left,13,14));
                OnMouseUp(vertex(MouseButtons.Left,10,14));
                check(s.Boards==wallStock-9 && !world.Passage(21310,21410),"C corner reverse");
                shot("wall-corner");
                foreach (var button in new[] {MouseButtons.Right,MouseButtons.Left,MouseButtons.Right})
                {
                    OnMouseDown(vertex(button,10,11));
                    OnMouseMove(vertex(button,13,11));
                    OnMouseMove(vertex(button,13,14));
                    OnMouseUp(vertex(button,10,14));
                    check(s.Boards==wallStock-(button==MouseButtons.Left ? 9 : 0) &&
                        world.Passage(21112,21113)==(button==MouseButtons.Right),"Bent wall drag and refund");
                }
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                Func<MouseButtons,int,MouseEventArgs> tileEvent=(button,tile)=>mouse(button,1,
                    origin.X+DiveWorld.X(tile)*s.Zoom+36,origin.Y+DiveWorld.Y(tile)*s.Zoom+36,0);
                OnMouseDown(tileEvent(MouseButtons.Left,21103));
                OnMouseMove(tileEvent(MouseButtons.Left,21305));
                shot("area-drag");
                check(world.Free(21204),"Dry preview");
                OnMouseUp(tileEvent(MouseButtons.Left,21305));
                place(21106,36);
                OnKeyDown(new KeyEventArgs(Keys.D8)); OnKeyUp(new KeyEventArgs(Keys.D8));
                OnMouseDown(tileEvent(MouseButtons.Left,21313));
                OnMouseUp(tileEvent(MouseButtons.Left,21110));
                OnMouseDown(tileEvent(MouseButtons.Right,21211));
                OnMouseUp(tileEvent(MouseButtons.Right,21211));
                ToggleBuild();
                check(world.WaterMask(21204,DiveWorld.PoolTile)==15 && world.Free(21211),"Water and dry island");
                messageUntil=0;
                shot("connections");
                ToggleBuild();
                OnKeyDown(new KeyEventArgs(Keys.D7)); OnKeyUp(new KeyEventArgs(Keys.D7));
                shot("pool-tool");
                place(21206,32);
                check(world.Kind(21206)==DiveWorld.PoolTile,"Pool placement");
                ToggleBuild();
                world.Visit(21207);
                OnKeyDown(new KeyEventArgs(Keys.A));
                WalkFrame(52);
                float entry=session.Immersion(s.Player,world.Previous);
                OnKeyDown(new KeyEventArgs(Keys.D));
                check(entry>0 && entry<1 && world.StepLeft==52 &&
                    Math.Abs(entry-session.Immersion(s.Player,world.Previous))<.001,"Reverse shoreline crossing");
                Release();
                world.Visit(21207);
                OnKeyDown(new KeyEventArgs(Keys.A));
                WalkFrame(DiveWorld.SwimDuration);
                WalkFrame(DiveWorld.SwimDuration);
                OnKeyUp(new KeyEventArgs(Keys.A));
                WalkFrame(DiveWorld.SwimDuration);
                check(s.Player==21204 && s.Her==21205 && world.InWater(s.Her),"Swim together");
                messageUntil=0;
                shot("swim");
                world.Visit(21009);
                check(world.Move(2) && world.Move(1) && world.Move(1),"Pond entry");
                Release();
                shot("pond-swim");
                OnKeyDown(new KeyEventArgs(Keys.C)); OnKeyUp(new KeyEventArgs(Keys.C));
                check(!world.Life.Follow && DiveWorld.Z(s.Her)==0 && world.Level==2,"Send home alone");
                using (Bitmap image=new Bitmap(558,312))
                using (Graphics g=Graphics.FromImage(image))
                {
                    PointF offset=PointF.Empty;
                    session.Compact(g,image.Size,2,ref offset,true);
                    image.Save(Path.Combine(output,"dive-apart.png"));
                }
                int[] henRun={2227,2326,2225,2226,2327,2325,2127,2126};
                world.Visit(Array.Find(henRun,p=>world.Pasture(DiveWorld.Hen,p)));
                s.Zoom=64; messageUntil=0;
                check(world.Kind(1925)==DiveWorld.Coop && world.Owned(6)==1,"Starter pens");
                shot("pens");
                ToggleBuild();
                SelectPiece(-selection);
                var bird=s.Life.Animals.Find(a=>a.Type==DiveWorld.Rooster);
                BuildClick(bird.At,false);
                check(MovingAnimal!=null && MovingAnimal.Type==DiveWorld.Rooster,"Pick up rooster");
                int grass=Array.Find(henRun,p=>world.Pasture(DiveWorld.Rooster,p));
                BuildClick(grass,false);
                check(grass!=0 && world.AnimalAt(grass)==bird && bird.Home==grass,"Move rooster");
                selection=Array.IndexOf(ActiveKit,DiveWorld.Coop);
                RotateBuild();
                check(turns==1,"Turn coop");
                ToggleBuild();
                int time=s.Life.Clock;
                world.Visit(2326);
                s.Life.Clock=315; shot("rain");
                world.Visit(31517); shot("market-rain");
                s.Life.Clock=time;
                world.Visit(2219);
                s.Coins=16;
                shot("garden-care");
                int[] spots={2119,2217,2221,2316,2223,2317,2318};
                for (int i=0;i<spots.Length;i++)
                {
                    int previous=world.Owned(i);
                    OnKeyDown(new KeyEventArgs(Keys.P)); OnKeyUp(new KeyEventArgs(Keys.P));
                    check(household,"Open household");
                    OnMouseDown(mouse(MouseButtons.Left,1,Body.Width/2-252+i*84,Body.Height/2+39,0));
                    OnMouseDown(tileEvent(MouseButtons.Left,spots[i]));
                    check(world.Owned(i)==previous+1,"Place "+DiveWorld.Breeds[i]+" "+world.Message);
                }
                OnMouseDown(tileEvent(MouseButtons.Left,2119));
                check(world.AnimalAt(2119).Loved>0,"Pet the cat");
                messageUntil=0;
                shot("farm");
                OnKeyDown(new KeyEventArgs(Keys.P)); OnKeyUp(new KeyEventArgs(Keys.P));
                var hen=s.Life.Animals.Find(a=>a.Type==DiveWorld.Hen);
                var cow=s.Life.Animals.Find(a=>a.Type==3);
                s.Life.Clock=Math.Max(1,s.Life.Clock);
                hen.Ready=cow.Ready=s.Life.Clock;
                int eggs=s.Life.Eggs, milk=s.Life.Milk;
                shot("household");
                OnKeyDown(new KeyEventArgs(Keys.F)); OnKeyUp(new KeyEventArgs(Keys.F));
                check(s.Life.Eggs==eggs+1 && s.Life.Milk==milk+1 && world.ProduceReady==0,"Farm basket");
                Cancel();
                s.Boards=boards;
                s.Zoom=zoom;
                world.ReturnHome();
                SaveTown();
                check(!saveFailed, "saving");
            }
        }
    }
}
#endif
