using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        private static readonly string[] WorkshopIcons = {
            "log", "rocks", "raw_iron", "planks", "iron_ingot",
            "bark", "stick", "flint", "charcoal", "small_gear",
            "gear", "stone_hatchet", "stone_pick", "cross_peen_hammer", "seeds",
            "chest", "cupboard", "lamp", "table", "fence_wood"
        };

        private readonly Bitmap[] workshopPictures=new Bitmap[WorkshopIcons.Length];

        // Keep only one reduced copy per item. It shares the session picture lifetime.
        private Bitmap WorkshopIcon(int index)
        {
            Bitmap icon=workshopPictures[index];
            if (icon!=null) return icon;
            Bitmap sheet=Picture("workshop");
            if (sheet==null) return null;
            int col=index%5,row=index/5;
            Rectangle src=Rectangle.FromLTRB(col*sheet.Width/5,row*sheet.Height/4,
                (col+1)*sheet.Width/5,(row+1)*sheet.Height/4);
            icon=new Bitmap(72,72);
            using (Graphics g=Graphics.FromImage(icon))
            using (var ink=new System.Drawing.Imaging.ImageAttributes())
            {
                // Suppress the faint haze in the clear margins of the workshop sheet.
                var matrix=new System.Drawing.Imaging.ColorMatrix();
                matrix.Matrix33=1.35f;
                matrix.Matrix43=-.35f;
                ink.SetColorMatrix(matrix);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(sheet,new Rectangle(0,0,72,72),src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,ink);
            }
            workshopPictures[index]=icon;
            return icon;
        }

        internal void ItemIcon(Graphics g,string item,Rectangle box,DivePlan plan=null)
        {
            int index=Array.IndexOf(WorkshopIcons,item);
            if (index>=0)
            {
                Bitmap icon=WorkshopIcon(index);
                if (icon!=null) g.DrawImage(icon,box);
                return;
            }
            if (item=="heal")
            {
                int unit=box.Width/5;
                Box(g,Neon.Rose,box.X+unit*2,box.Y+unit,unit,unit*3);
                Box(g,Neon.Rose,box.X+unit,box.Y+unit*2,unit*3,unit);
                return;
            }
            int food=Array.IndexOf(DiveWorld.Food,item);
            if (food<0) return;
            if (food==DiveWorld.Meal && plan!=null && FoodPicture!=null)
            {
                Bitmap dish=FoodPicture("meal: "+plan.Title);
                if (dish!=null) { g.DrawImage(dish,box); return; }
            }
            Ingredient(g,food,box);
        }

        private void GlassHouse(Graphics g,Rectangle box)
        {
            if (VergeSprite(g,4,box)) return;
            GraphicsState state=g.Save();
            g.TranslateTransform(box.Left,box.Top);
            g.ScaleTransform(box.Width/192f,box.Height/128f);
            Color wood=Color.FromArgb(78,49,32), trim=Color.FromArgb(196,144,82);
            Oval(g,Color.FromArgb(110,36,29,18),1,95,190,32);
            Box(g,wood,8,48,176,74);
            using (var panes=new LinearGradientBrush(new Rectangle(0,52,192,63),Color.FromArgb(102,180,168),Color.FromArgb(24,65,54),90))
                g.FillRectangle(panes,12,56,168,59);
            for (int i=0;i<6;i++)
            {
                int x=12+i*28;
                Harvest(g,10+i%2,x+14,104,31);
                Box(g,Color.Sienna,x+3,100,22,11);
                Box(g,Color.Peru,x+2,99,24,4);
                Box(g,wood,x-2,56,4,60);
                Box(g,trim,x-1,56,1,58);
            }
            for(int i=0;i<8;i++)
            {
                Stone(g,9+i*22,113,21,8,128+i%3*6);
            }
            Box(g,wood,3,51,186,11);
            Box(g,trim,5,53,182,4);
            Point[] roof={new Point(4,51),new Point(25,8),new Point(167,8),new Point(188,51)};
            using (var sky=new LinearGradientBrush(new Rectangle(0,7,192,49),Color.FromArgb(184,230,222),Color.FromArgb(53,122,133),90))
            using (var rim=new Pen(wood,5))
            using (var glint=new Pen(Color.FromArgb(150,232,255,239),3))
            using (var gold=new Pen(trim,2))
            {
                g.FillPolygon(sky,roof);
                g.DrawPolygon(rim,roof);
                for(int i=0;i<=6;i++)
                {
                    int a=25+i*142/6,b=4+i*184/6;
                    if (i!=6) g.DrawLine(glint,a+6,12,b+7,47);
                    g.DrawLine(rim,a,8,b,51);
                    g.DrawLine(gold,a,8,b,51);
                }
                g.DrawLine(rim,15,30,177,30);
                g.DrawLine(gold,15,29,177,29);
            }
            Box(g,wood,20,4,152,9);
            Box(g,trim,21,5,150,3);
            Box(g,wood,79,55,34,62);
            Box(g,trim,82,59,28,55);
            Box(g,Color.DarkSlateGray,85,62,22,30);
            Box(g,wood,95,62,2,30);
            Box(g,wood,85,77,22,2);
            Box(g,Color.Sienna,85,95,22,16);
            Oval(g,Color.Gold,103,94,5,5);
            Stone(g,74,116,44,9,149);
            // Warm timber grain and highlights break up the broad glass panes.
            for(int j=0;j<6;j++)
                for(int i=0;i<2;i++)
                    Box(g,Color.FromArgb(48,Color.White),17+j*28+i*4,65,2,14-i*4);
            for(int i=0;i<470;i++)
            {
                int seed=DiveWorld.Scatter(i,3,32);
                int y=i<220 ? 54+seed%6 : 7+seed%42;
                int inset=Math.Max(10,31-y/2);
                Box(g,Color.FromArgb(36,seed%2==0 ? Color.Wheat : Color.Black),inset+seed/71%(188-inset*2),y,2+seed%3,1);
            }
            foreach(int x in new[] {11,180})
            {
                Box(g,wood,x-3,59,7,54);
                Box(g,trim,x-1,60,2,50);
                Stone(g,x-6,106,13,12,119);
            }
            g.Restore(state);
        }

        private static void DrawChest(Graphics g, Rectangle box)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(box.Left, box.Top);
            g.ScaleTransform(box.Width / 64f, box.Height / 64f);
            Box(g, Color.FromArgb(54, 31, 32), 4, 11, 56, 46);
            Box(g, Color.SaddleBrown, 7, 15, 50, 38);
            Box(g, Color.Peru, 7, 14, 50, 11);
            Box(g, Color.SandyBrown, 9, 15, 46, 3);
            for (int row = 0; row < 3; row++) Box(g, Color.Sienna, 8, 32 + row * 7, 48, 5);
            Box(g, Color.FromArgb(50, 34, 42), 5, 28, 54, 4);
            foreach (int left in new[] { 11, 46 })
            {
                Box(g, Color.DarkSlateGray, left, 12, 7, 43);
                Box(g, Color.Goldenrod, left + 2, 23, 3, 3);
                Box(g, Color.Goldenrod, left + 2, 45, 3, 3);
            }
            Box(g, Color.Goldenrod, 26, 26, 12, 12);
            Box(g, Color.Brown, 30, 29, 4, 6);
            g.Restore(state);
        }

        private Bitmap lampGlow, paperGlow, shadowFrame;

        private void DrawLights(Graphics g, Rectangle visible,int cell)
        {
            visible.Inflate(3,3);
            foreach (int at in World.S.Lights.Keys)
            {
                int x=DiveWorld.X(at), y=DiveWorld.Y(at);
                if (DiveWorld.Z(at)!=floor || !visible.Contains(x,y)) continue;
                if (lampGlow==null)
                {
                    lampGlow=new Bitmap(256,256,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (Graphics layer=Graphics.FromImage(lampGlow))
                    using (GraphicsPath halo=new GraphicsPath())
                    {
                        halo.AddEllipse(1,1,254,254);
                        using (PathGradientBrush glow=new PathGradientBrush(halo))
                        {
                            glow.CenterColor=Color.FromArgb(185,255,218,112);
                            glow.SurroundColors=new[] {Color.FromArgb(0,255,193,72)};
                            layer.FillPath(glow,halo);
                        }
                        paperGlow=new Bitmap(256,256,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics paper=Graphics.FromImage(paperGlow))
                        using (var glow=new PathGradientBrush(halo))
                        {
                            glow.InterpolationColors=new ColorBlend
                            {
                                Positions=new[] {0f,.7f,.84f,1f},
                                Colors=new[] {Color.FromArgb(0,255,146,45),Color.FromArgb(62,255,168,54),
                                    Color.FromArgb(129,255,185,70),Color.FromArgb(210,255,225,124)}
                            };
                            paper.FillPath(glow,halo);
                        }
                        Oval(layer,Color.LightYellow,122,124,12,8);
                    }
                }
                PointF bulb=LightSource(at,cell);
                if (!g.IsVisible(bulb.X-2*cell,bulb.Y-2*cell,4*cell,4*cell)) continue;
                GraphicsState saved=BuildFloor ? g.Save() : null;
                if (saved!=null) ClipLight(g,at,cell);
                if (World.Kind(at)=="lantern")
                {
                    g.DrawImage(paperGlow,bulb.X-cell,bulb.Y-cell,2*cell,2*cell);
                }
                else g.DrawImage(lampGlow,bulb.X-2*cell,bulb.Y-2*cell,4*cell,4*cell);
                if (saved!=null) g.Restore(saved);
            }
        }

        private PointF LightSource(int at,int cell)
        {
            if (World.Kind(at)=="lantern")
            {
                Rectangle shade=PaperShade();
                float dx=(shade.X+shade.Width/2f)/Unit;
                float dy=(shade.Y+shade.Height/2f)/Unit;
                if (MirrorLantern(at,World.Turn(at))) dx=-dx;
                return new PointF((DiveWorld.X(at)+.5f+dx)*cell,(DiveWorld.Y(at)+1+dy)*cell);
            }
            bool post=floor==3 && World.Kind(at)=="neoni-streetlight";
            float x=DiveWorld.X(at)+(post ? World.Turn(at)>=2 ? .04f : .96f : .5f);
            float y=DiveWorld.Y(at)+(post ? -.23f : 5/16f);
            return new PointF(x*cell,y*cell);
        }

        // Project the two ends of each solid wall away from the bulb.
        // Only edges within the light radius can occlude its footprint.
        private void ClipLight(Graphics g,int at,int cell)
        {
            if (!BuildFloor) return;
            int x=DiveWorld.X(at), y=DiveWorld.Y(at);
            float cx=(x+.5f)*cell,cy=(y+5/16f)*cell;
            for (int row=y-2;row<=y+3;row++)
                for (int col=x-2;col<=x+3;col++)
                    for (int side=0;side<2;side++)
                    {
                        string kind;
                        int edge=2*DiveWorld.Cell(floor,col,row)+side;
                        if (!World.S.Edges.TryGetValue(edge,out kind) || kind==DiveWorld.Door ||
                            kind==DiveWorld.Window || kind==DiveWorld.DeckRail) continue;
                        PointF a=new PointF(col*cell,row*cell),b=new PointF(a.X+(1-side)*cell,a.Y+side*cell);
                        using (var wedge=new GraphicsPath())
                        {
                            wedge.AddPolygon(new[] {a,b,new PointF(cx+10*(b.X-cx),cy+10*(b.Y-cy)),
                                new PointF(cx+10*(a.X-cx),cy+10*(a.Y-cy))});
                            g.SetClip(wedge,CombineMode.Exclude);
                        }
                    }
        }

        // Project the current walking pose away from each nearby light.
        // The same small alpha buffer serves both characters and all lamps.
        private void CastShadow(Graphics g,int x,int feet,int cell,bool companion,Bitmap sheet,int person=-1)
        {
            bool ready=false;
            foreach (int at in World.S.Lights.Keys)
            {
                // Reject distant lamps before resolving their shade, sprite and facing.
                if (DiveWorld.Z(at)!=floor || Math.Abs(feet-(DiveWorld.Y(at)+1)*cell)>3*cell ||
                    Math.Abs(x-DiveWorld.X(at)*cell)>4*cell) continue;
                PointF source=LightSource(at,cell);
                float dx=(x-source.X)/cell,dy=feet/(float)cell-DiveWorld.Y(at)-1;
                float distance=(float)Math.Sqrt(dx*dx+dy*dy);
                if (distance<.1f || distance>=2.4f) continue;
                GraphicsState saved=g.Save();
                ClipLight(g,at,cell);
                if (!g.IsVisible(x,feet-cell/2)) { g.Restore(saved); continue; }
                if (!ready)
                {
                    if (shadowFrame==null) shadowFrame=new Bitmap(128,128);
                    using (Graphics frame=Graphics.FromImage(shadowFrame))
                    {
                        frame.Clear(Color.Transparent);
                        if (person>=0)
                        {
                            var actor=person==World.GuestIndex ? World.Guest : World.Speaker(person);
                            DrawPerson(frame,person,IdleDirection(actor,person),StepPose(actor),64,128,96);
                        }
                        else if (companion) CompanionPose(frame,sheet,32,64,64);
                        else Actor(frame,World.S.Look,World.S.Facing,WalkPose(false),64,128,96,World.Seated!=0);
                    }
                    ready=true;
                }
                float u=dx/distance,v=dy/distance,length=cell*(.48f+.19f*distance);
                var head=new PointF(x+length*u,feet+length*v);
                using (var tint=new System.Drawing.Imaging.ImageAttributes())
                {
                    var color=new System.Drawing.Imaging.ColorMatrix();
                    color.Matrix00=color.Matrix11=color.Matrix22=0;
                    color.Matrix33=.52f*(1-distance/2.4f);
                    tint.SetColorMatrix(color);
                    g.DrawImage(shadowFrame,new[] {new PointF(head.X-v*cell,head.Y+u*cell),
                        new PointF(head.X+v*cell,head.Y-u*cell),new PointF(x-v*cell,feet+u*cell)},
                        new Rectangle(0,30,128,98),GraphicsUnit.Pixel,tint);
                }
                g.Restore(saved);
            }
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private int counter, row;
            private bool stirring;
            private List<DivePlan> plans;
            private string[] stockItems;
            private const int Page = 7;
            private int Rows { get { return world.Kind(counter)==DiveWorld.Greenhouse ? DiveWorld.TrayCount : plans == null ? stockItems.Length : plans.Count; } }
            private int Tolerance { get { return stirring ? 8 : world.Active.Motion == "Hammer" && world.Held("cross_peen_hammer") > 0 ? 16 : 10; } }

            private void OpenCounter(int at)
            {
                counter = at;
                row = messageUntil = 0;
                string kind = world.Kind(at);
                int station = DiveWorld.Station(kind);
                plans = station < 0 ? null : world.Plans(station);
                stockItems = DiveWorld.Stock(kind) ?? DiveWorld.Materials;
            }

            private void PickRow(int by)
            {
                row = (row + Rows + by) % Rows;
                messageUntil = 0;
            }

            private void CounterKey(Keys key, bool stack)
            {
                if (world.Kind(counter)==DiveWorld.Greenhouse)
                {
                    if (key==Keys.Left || key==Keys.A) PickRow(-1);
                    if (key==Keys.Right || key==Keys.D) PickRow(1);
                    if (key==Keys.Up || key==Keys.W || key==Keys.Down || key==Keys.S) PickRow(3);
                    if (key==Keys.I) { s.Crop=(s.Crop+1)%DiveWorld.Meal; world.Dirty=true; messageUntil=0; }
                    if (key==Keys.Enter || key==Keys.F || key==Keys.Space)
                    {
                        world.TendTray(counter,row);
                        ShowMessage();
                    }
                    return;
                }
                if (world.Kind(counter)=="mill" && key==Keys.Space)
                {
                    world.Use(counter);
                    ShowMessage();
                    return;
                }
                if (key == Keys.Up || key == Keys.W) PickRow(-1);
                if (key == Keys.Down || key == Keys.S) PickRow(1);
                if (key == Keys.Left || key == Keys.A || key == Keys.Right || key == Keys.D)
                {
                    int pages = (Rows + Page - 1) / Page;
                    int by = key == Keys.Left || key == Keys.A ? -1 : 1;
                    PickRow(((row / Page + pages + by) % pages) * Page - row);
                }
                if (plans == null)
                {
                    if (key == Keys.Enter || key == Keys.K || key == Keys.F) { Cancel(); return; }
                    if (counter > 0 && (key == Keys.G || key == Keys.T))
                    {
                        world.Store(counter, stockItems[row], key == Keys.G, stack);
                        SaveTown();
                        ShowMessage();
                    }
                    return;
                }
                if (key != Keys.Enter && key != Keys.Space && key != Keys.F) return;
                if (!world.Begin(counter, plans[row])) return;
                progress = flash = counter = messageUntil = 0;
                target = 24;
                stirring = false;
            }

            private void CounterClick(int x, int y)
            {
                if (x >= 220 && x <= 302 && y >= -168 && y < -130) { Cancel(); return; }
                if (world.Kind(counter)==DiveWorld.Greenhouse)
                {
                    if (y>=106 && y<=157 && x>=-295 && x<6) CounterKey(Keys.I,false);
                    else if (y>=-110 && y<100 && x>=-294 && x<294 && (x+294)%196<188 && (y+110)%105<97)
                    {
                        row=(y+110)/105*3+(x+294)/196;
                        CounterKey(Keys.F,false);
                    }
                    return;
                }
                if (world.Kind(counter)=="mill" && x>=12 && x<296 && y>=65 && y<103)
                { CounterKey(Keys.Space,false); return; }
                if (x >= -296 && x < -6)
                {
                    if (y >= 119 && y < 160) CounterKey(x < -151 ? Keys.Left : Keys.Right, false);
                    else if (y >= -111 && y < 113)
                    {
                        int pick = row / Page * Page + (y + 111) / 32;
                        if (pick < Rows) PickRow(pick - row);
                    }
                }
                if (x < 16 || x > 296 || y < 107 || y > 155) return;
                if (plans != null || counter < 0) CounterKey(Keys.Enter, false);
                else CounterKey(x < 156 ? Keys.G : Keys.T, ModifierKeys.HasFlag(Keys.Shift));
            }

            private static string Purpose(string item)
            {
                switch (item)
                {
                    case "stone_hatchet": return "+2 wood from trees";
                    case "stone_pick": return "+2 stone or ore";
                    case "cross_peen_hammer": return "Wider hammer targets";
                    case "bark": return "Gather from trees";
                    case "flint": case "stick": return "For binding tools";
                    case "small_gear": return "For a food cupboard";
                    case "gear": return "For a desk lamp";
                    case "charcoal": return "For iron and lamps";
                    case "chest": return "Stores tools and materials";
                    case "cupboard": return "Stores crops, seeds and meals";
                    case "lamp": return "F to switch the light";
                    case "table": return "A second crafting station";
                    case "fence_wood": return "Place a two-tile rail";
                    case "meal": return "Q restores five health";
                    case "raw_iron": return "Gather in the caves";
                    case "planks": return "For building and crafting";
                    default: return "Carry in your bag";
                }
            }

            private void GreenhousePanel(Graphics g)
            {
                TextAt(g,"Greenhouse",Neon.Cyan,-295,-166,240,38,23,false);
                TextAt(g,s.Seeds+(s.Seeds==1 ? " seed" : " seeds"),Neon.Amber,45,-166,156,38,17);
                TextAt(g,"Esc   ×",Neon.White,220,-168,82,38,16);
                PanelAt(g,Neon.Rule,-296,-123,592,2);
                long now=DiveWorld.Now;
                for(int i=0;i<DiveWorld.TrayCount;i++)
                {
                    int x=-294+i%3*196,y=-110+i/3*105;
                    DiveTray t=world.Tray(counter,i);
                    bool ready=t!=null && now>=t.Due;
                    PanelAt(g,i==row ? Neon.Cyan : Neon.Rule,x,y,188,97);
                    PanelAt(g,Neon.Field,x+2,y+2,184,93);
                    if (t==null) session.DrawPiece(g,DiveWorld.Soil,new Rectangle(x+69,y+9,50,50));
                    else session.PlantSprite(g,t.Crop,ready ? 3 : 1,x+94,y+57,50,1);
                    TextAt(g,t==null ? "Plant" : DiveWorld.Food[t.Crop]+(ready ? "   Harvest" : "   "+(t.Due-now)+"s"),
                        ready ? Neon.Amber : t==null ? Neon.SheetDim : Neon.White,x,y+60,188,30,16);
                }
                PanelAt(g,Neon.Deep,-294,109,298,46);
                TextAt(g,"I   Change seed    "+DiveWorld.Food[s.Crop],Neon.Cyan,-294,109,298,46,16);
                TextAt(g,tick<messageUntil ? world.Message : "Click or use arrows and F",Neon.White,8,109,286,46,16);
            }

            private void Counter(Graphics g)
            {
                if (world.Kind(counter)==DiveWorld.Greenhouse) { GreenhousePanel(g); return; }
                bool crafting = plans != null, bag = counter < 0;
                string kind = world.Kind(counter);
                string title = crafting ? (plans[row].Station == 0 ? "Kitchen" : plans[row].Station == 1 ? "Smithy" : "Workbench") :
                    bag ? "Materials and tools" : DiveWorld.StorageName(kind);
                TextAt(g, title, Neon.Cyan, -295, -166, 268, 38, 23, false);
                TextAt(g, crafting ? "Recipe book" : bag ? "In your bag" : world.Used(counter) + " / " + DiveWorld.Capacity + " stored",
                    Neon.SheetDim, 12, -166, 190, 38, 16, false);
                TextAt(g, "Esc   ×", Neon.White, 220, -168, 82, 38, 16);
                PanelAt(g, Neon.Rule, -296, -123, 592, 2);
                int page = row / Page;
                for (int i = 0; i < Page; i++)
                {
                    int index = page * Page + i, y = -111 + i * 32;
                    if (index >= Rows) break;
                    string name = crafting ? plans[index].Title : DiveWorld.NameOf(stockItems[index]);
                    bool ready = crafting && world.Ready(plans[index]);
                    string number = crafting ? (ready ? "✓" : "–") : world.Held(stockItems[index]) +
                        (bag ? "" : "  /  " + world.Stored(counter, stockItems[index]));
                    Color accent = index == row ? Neon.White : crafting ? (ready ? Neon.Cyan : Neon.SheetDim) : Neon.Amber;
                    PanelAt(g, index == row ? Neon.Rule : Neon.Field, -296, y, 290, 29);
                    DivePlan recipe=crafting ? plans[index] : null;
                    session.ItemIcon(g,crafting ? recipe.Output : stockItems[index],new Rectangle(-292,y+1,27,27),recipe);
                    TextAt(g, name, Neon.White, -259, y, 165, 29, 15, false);
                    TextAt(g, number, accent, -92, y, 84, 29, 15);
                }
                int pages = (Rows + Page - 1) / Page;
                if (pages > 1)
                {
                    PanelAt(g, Neon.Deep, -296, 119, 290, 36);
                    TextAt(g, "‹         Page " + (page + 1) + " of " + pages + "         ›", Neon.Cyan, -296, 119, 290, 36, 16);
                }
                else TextAt(g, "Up / down to choose", Neon.SheetDim, -296, 119, 290, 36, 15);
                if (crafting)
                {
                    DivePlan plan = plans[row];
                    session.ItemIcon(g,plan.Output,new Rectangle(14,-113,56,56),plan);
                    TextAt(g, plan.Result, Neon.Amber, 72, -112, 224, 28, 20);
                    TextAt(g, Purpose(plan.Output), Neon.White, 72, -83, 224, 24, 15);
                    TextAt(g, "Materials              Have / need", Neon.SheetDim, 12, -50, 282, 22, 14);
                    for (int i = 0; i < plan.Inputs.Length; i++)
                    {
                        Need part = plan.Inputs[i];
                        int owned = world.Held(part.Item);
                        session.ItemIcon(g,part.Item,new Rectangle(20,-25+i*26,24,24));
                        TextAt(g, DiveWorld.NameOf(part.Item), Neon.White, 48, -26 + i * 26, 131, 26, 16, false);
                        TextAt(g, owned + " / " + part.Amount, owned < part.Amount ? Neon.Rose : Neon.Cyan, 180, -26 + i * 26, 104, 26);
                    }
                    TextAt(g, plan.Station == 0 ? "Slice   •   Stir" : plan.Motion, Neon.Amber, 12, 58, 282, 33, 16);
                    bool ready = world.Ready(plan);
                    PanelAt(g, ready ? Neon.Rule : Neon.Field, 16, 107, 280, 48);
                    TextAt(g, ready ? "Enter    Start" : "More materials needed", ready ? Neon.White : Neon.SheetDim, 16, 107, 280, 48, 17);
                }
                else
                {
                    string item = stockItems[row];
                    TextAt(g, DiveWorld.NameOf(item), Neon.Amber, 12, -109, 288, 32, 21);
                    TextAt(g, Purpose(item), Neon.White, 6, -73, 300, 30, 15);
                    session.ItemIcon(g,item,new Rectangle(120,-37,72,72));
                    TextAt(g, bag ? "Tools work while carried" : "Bag   /   Stored", Neon.Cyan, 12, 40, 288, 28, 16);
                    TextAt(g, tick < messageUntil ? world.Message : bag ? "Use a chest to store them" : kind=="mill" ? "Space   "+DiveWorld.Food[s.Crop]+" for 3 seeds" : "Shift moves a stack",
                        Neon.White, 10, 70, 292, 28, 15);
                    PanelAt(g, Neon.Deep, 16, 107, 280, 48);
                    if (bag) TextAt(g, "Enter    Done", Neon.Cyan, 16, 107, 280, 48);
                    else
                    {
                        TextAt(g, "G    Store", Neon.Cyan, 16, 107, 140, 48, 17);
                        TextAt(g, "T    Take", Neon.Cyan, 156, 107, 140, 48, 17);
                    }
                }
            }

            private static double Angle(int x, int y)
            {
                return (Math.Atan2(y, x) * 50 / Math.PI + 100) % 100;
            }

            private void Stir(Graphics g)
            {
                PanelAt(g, Color.SlateGray, -115, -20, 230, 23);
                DiveSession.Oval(g, Color.FromArgb(40, 50, 66), -91, -97, 182, 182);
                DiveSession.Oval(g, Color.LightSteelBlue, -87, -95, 174, 174);
                DiveSession.Oval(g, Color.SaddleBrown, -81, -89, 162, 162);
                DiveSession.Oval(g, Color.FromArgb(226, 125, 55), -76, -84, 152, 152);
                for (int i = 0; i < 16; i++)
                {
                    double theta = tick * .045 + i * 2.4;
                    int radius = 19 + i * 3;
                    DiveSession.Oval(g, i % 3 == 0 ? Color.OliveDrab : Color.Khaki,
                        (int)(Math.Cos(theta) * radius) - 5, (int)(Math.Sin(theta) * radius) - 12, 10, 8);
                }
                using (Pen arc = new Pen(Neon.Cyan, 13))
                    g.DrawArc(arc, -69, -77, 138, 138, (target - Tolerance) * 3.6f, 2 * Tolerance * 3.6f);
                double a = Needle * Math.PI / 50;
                int x = (int)(Math.Cos(a) * 65), y = (int)(Math.Sin(a) * 65) - 8;
                using (Pen shaft = new Pen(Color.BurlyWood, 9)) g.DrawLine(shaft, x, y, x + 69, y - 32);
                DiveSession.Oval(g, Color.Sienna, x - 14, y - 11, 28, 22);
                DiveSession.Oval(g, Color.BurlyWood, x - 11, y - 9, 22, 18);
                TextAt(g, "Click the cyan arc or press Space as the spoon reaches it.", Neon.White, -300, 86, 600, 34, 17);
                TextAt(g, "Esc    Cancel and keep the ingredients", Neon.Cyan, -280, 126, 560, 28);
            }

            private void Assemble(Graphics g)
            {
                PanelAt(g, Neon.Ground, -232, -51, 464, 114);
                for (int i = 0; i < 3; i++)
                {
                    PanelAt(g, Color.SaddleBrown, -182, -38 + i * 30, 364, 28);
                    PanelAt(g, Color.Peru, -179, -35 + i * 30, 358, 19);
                    PanelAt(g, Color.BurlyWood, -175, -35 + i * 30, 350, 3);
                }
                int[] pins = { -104, 96, -8 };
                for (int i = 0; i < pins.Length; i++)
                {
                    int x = pins[i];
                    PanelAt(g, Color.FromArgb(63, 62, 68), x - 18, -40, 36, 91);
                    PanelAt(g, Color.FromArgb(98, 100, 112), x - 14, -38, 28, 86);
                    DiveSession.Oval(g, Neon.Ground, x - 11, -5, 22, 22);
                    if (i < progress)
                    {
                        DiveSession.Oval(g, Color.Goldenrod, x - 10, -4, 20, 20);
                        PanelAt(g, Color.SaddleBrown, x - 7, 4, 14, 4);
                    }
                    else if (i == progress)
                    {
                        using (Pen ring = new Pen(Neon.Cyan, 4)) g.DrawEllipse(ring, x - 17, -11, 34, 34);
                        PanelAt(g, Color.FromArgb(55, Neon.Cyan), x - 40, -43, 80, 96);
                    }
                }
                int tool = Needle * 4 - 200;
                PanelAt(g, Color.LightSteelBlue, tool - 4, -55, 8, 50);
                PanelAt(g, Neon.Cyan, tool - 12, -91, 24, 41);
                PanelAt(g, Neon.Rule, tool - 8, -87, 6, 31);
                TextAt(g, "Click each lit socket or time Space to fit a fastener.", Neon.White, -300, 84, 600, 30, 17);
                TextAt(g, "Esc    Cancel and keep the parts", Neon.Cyan, -270, 124, 540, 24);
            }

            private static void Hatchet(Graphics g, int tool, int drop)
            {
                GraphicsState state = g.Save();
                g.TranslateTransform(tool, drop - 39);
                g.RotateTransform(drop > 0 ? 0 : -18);
                PanelAt(g, Color.SaddleBrown, -6, -61, 12, 79);
                PanelAt(g, Color.Peru, -3, -58, 6, 70);
                PanelAt(g, Color.DimGray, -24, 0, 48, 16);
                PanelAt(g, Color.SlateGray, -29, 15, 58, 15);
                PanelAt(g, Color.LightSteelBlue, -31, 29, 62, 6);
                g.Restore(state);
            }
        }
    }
}
