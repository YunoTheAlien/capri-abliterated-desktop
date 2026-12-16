using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        internal void OrientedPiece(Graphics g, string kind, Rectangle box, int turns)
        {
            if (turns==0) { DrawPiece(g,kind,box); return; }
            GraphicsState state = g.Save();
            g.TranslateTransform(box.X+box.Width/2f,box.Y+box.Height/2f);
            g.RotateTransform(turns*90);
            int w = (turns&1)==0 ? box.Width : box.Height, h = (turns&1)==0 ? box.Height : box.Width;
            DrawPiece(g,kind,new Rectangle(-w/2,-h/2,w,h));
            g.Restore(state);
        }

        // Source pixels inside the sheet padding. Keep the appliance faces, upholstery
        // and worktops flush with the build grid at every zoom.
        private static readonly Dictionary<string,Rectangle> Trim = new Dictionary<string,Rectangle> {
            {"neoni-corner-sofa",new Rectangle(16,14,222,228)},
            {"neoni-three-seat-sofa",new Rectangle(57,7,270,113)},
            {"neoni-armchair",new Rectangle(9,7,111,113)},
            {"neoni-corner-counter",new Rectangle(30,15,196,226)},
            {"neoni-sink-counter",new Rectangle(37,8,181,111)},
            {"neoni-straight-counter",new Rectangle(25,8,205,111)},
            {"neoni-starter-stove",new Rectangle(18,7,91,112)},
            {"neoni-starter-refrigerator",new Rectangle(24,7,80,112)},
            {DiveWorld.Pantry,new Rectangle(13,7,102,113)},
            {"neoni-washing-machine",new Rectangle(15,7,98,113)},
            {"neoni-clothes-dryer",new Rectangle(14,7,99,113)},
            {"neoni-bathtub",new Rectangle(15,7,224,114)},
            {"neoni-bathroom-vanity",new Rectangle(9,7,110,113)},
            {"neoni-craft-workbench",new Rectangle(54,7,276,113)},
            {"work-table",new Rectangle(60,7,263,113)},
            {"neoni-cafe-service-counter",new Rectangle(55,7,274,113)},
            {"neoni-clinic-reception",new Rectangle(27,7,201,113)},
            {"neoni-public-bench",new Rectangle(14,14,228,100)},
            {"neoni-queen-bed",new Rectangle(14,20,228,215)},
            {"neoni-dining-set",new Rectangle(13,32,229,192)},
            {"neoni-coffee-table",new Rectangle(25,7,207,113)},
            {"neoni-parts-shelf",new Rectangle(34,6,187,114)},
            {"neoni-cafe-booth",new Rectangle(24,7,207,113)},
            {"neoni-cafe-table-for-two",new Rectangle(14,39,228,178)},
            {"neoni-grocery-pantry-shelf",new Rectangle(24,7,207,114)},
            {"neoni-grocery-produce-display",new Rectangle(14,9,229,111)},
            {"neoni-medical-cabinet",new Rectangle(12,6,103,114)},
            {"neoni-clinic-examination-bed",new Rectangle(7,28,113,200)},
            {"neoni-waiting-room-chairs",new Rectangle(14,15,229,98)},
            {"neoni-3d-printer",new Rectangle(8,6,112,114)},
            {"neoni-soldering-station",new Rectangle(7,16,113,94)},
            {"neoni-bedside-table",new Rectangle(16,7,95,113)},
            {"neoni-low-bookshelf",new Rectangle(13,18,229,93)},
            {"neoni-workstation-west",new Rectangle(46,14,163,229)},
            {"neoni-workstation-east",new Rectangle(47,15,161,227)},
            {"neoni-workstation-north",new Rectangle(14,28,228,199)},
            {"neoni-workstation-south",new Rectangle(14,29,227,197)}
        };

        // Use the same cushion pitch on both sides of a join. Only the two
        // exposed ends of a run have the armrest and throw pillow from the sheet.
        private void Cushion(Graphics g,Bitmap sheet,int x,bool openLeft,bool openRight)
        {
            int left=openLeft ? 57 : openRight ? 231 : 153;
            int width=openLeft ? 96 : openRight ? 95 : 78;
            g.DrawImage(sheet,new Rectangle(x,0,Unit,Unit),new Rectangle(left,7,width,112),GraphicsUnit.Pixel);
        }

        private void Sofa(Graphics g,int start,string kind,int turn,int moving)
        {
            Bitmap sheet=Picture("neoni-three-seat-sofa");
            if (sheet==null) return;
            int across=DiveWorld.Steps[(turn+1)%4], down=DiveWorld.Steps[(turn+2)%4];
            if (kind=="neoni-corner-sofa")
            {
                Bitmap elbow=Picture(kind);
                if (elbow==null) return;
                g.DrawImage(elbow,new Rectangle(0,0,Unit,Unit),new Rectangle(16,15,111,108),GraphicsUnit.Pixel);
                Cushion(g,sheet,Unit,false,!World.Joined(start+across,across,turn,kind,moving));
                g.TranslateTransform(0,2*Unit);
                g.RotateTransform(-90);
                Cushion(g,sheet,0,!World.Joined(start+down,down,(turn+3)%4,kind,moving),false);
                return;
            }
            int count=World.Foot(kind).Width;
            bool left=World.Joined(start,-across,turn,kind,moving);
            bool right=World.Joined(start+across*(count-1),across,turn,kind,moving);
            if (!left && !right) { DrawPiece(g,kind,new Rectangle(0,0,count*Unit,Unit)); return; }
            for (int i=0;i<count;i++) Cushion(g,sheet,i*Unit,i==0 && !left,i==count-1 && !right);
        }

        // Work in the unrotated piece's coordinates. Ends meeting another unit
        // lose their raised trim. Exposed ends retain the original finished edge.
        private void Section(Graphics g, string kind, int turn, int at, Size size, int moving)
        {
            if (kind==DiveWorld.Desk)
            {
                int step=DiveWorld.Steps[(turn+1)%4];
                int first=at-Math.Min(step,0);
                GraphicsState state=g.Save();
                g.ScaleTransform(2,1);
                Desktop(g,World.Joined(first,-step,turn,kind,moving),World.Joined(first+step,step,turn,kind,moving));
                g.Restore(state);
                return;
            }
            if (kind==DiveWorld.OfficeChair) { FurnishingPart(g,kind,new Rectangle(0,0,Unit,Unit)); return; }
            Bitmap image=Picture(kind==DiveWorld.CounterTile ? "neoni-straight-counter" : kind=="work-table" ? "neoni-repair-workbench" : kind);
            if (image==null) return;
            int w=size.Width*Unit, h=size.Height*Unit;
            int across=DiveWorld.Steps[(turn+1)%4], down=DiveWorld.Steps[(turn+2)%4];
            int start=at-Math.Min(0,across)*(size.Width-1)-Math.Min(0,down)*(size.Height-1);
            if (DiveWorld.Sofa(kind)) { Sofa(g,start,kind,turn,moving); return; }
            bool left=World.Joined(start,-across,turn,kind,moving);
            bool right=World.Joined(start+across*(size.Width-1),across,turn,kind,moving);
            if (floor==3 && (kind=="neoni-craft-workbench" || kind=="neoni-grocery-produce-display") &&
                MarketTable(g,kind=="neoni-craft-workbench",w,turn,left,right)) return;
            if (kind=="neoni-corner-counter")
            {
                // Split at the elbow so both arms are exactly one tile deep.
                bool extend=World.Joined(start+down,down,(turn+3)%4,kind,moving);
                int x=30, y=15, elbow=111, bottom=126;
                int endX=right ? 219 : 226, endY=extend ? 203 : 240;
                g.DrawImage(image,new Rectangle(0,0,Unit,Unit),Rectangle.FromLTRB(x,y,elbow,bottom),GraphicsUnit.Pixel);
                g.DrawImage(image,new Rectangle(Unit,0,Unit,Unit),Rectangle.FromLTRB(elbow,y,endX,bottom),GraphicsUnit.Pixel);
                if (extend && Picture("neoni-straight-counter")!=null)
                {
                    g.TranslateTransform(0,2*Unit);
                    g.RotateTransform(-90);
                    g.DrawImage(Picture("neoni-straight-counter"),new Rectangle(0,0,Unit,Unit),new Rectangle(31,8,193,111),GraphicsUnit.Pixel);
                }
                else g.DrawImage(image,new Rectangle(0,Unit,Unit,Unit),Rectangle.FromLTRB(x,bottom,elbow,endY),GraphicsUnit.Pixel);
                return;
            }
            Rectangle source;
            if (kind==DiveWorld.CounterTile || (kind==DiveWorld.Pantry && (left || right))) kind="neoni-straight-counter";
            if (kind=="neoni-straight-counter" || kind=="neoni-sink-counter" ||
                kind=="neoni-cafe-service-counter" || kind=="neoni-clinic-reception")
            {
                Worktop(g,kind,image,w,left,right);
                return;
            }
            if (!Trim.TryGetValue(kind,out source)) { DrawPiece(g,kind,new Rectangle(0,0,w,h)); return; }

            // Cut back only the finished sides where the neighbouring piece
            // supplies the continuation. Keep functional details on the fronts.
            int trim=0;
            switch (kind)
            {
                case "neoni-bathroom-vanity": trim=5; break;
                case "neoni-cafe-booth": trim=12; break;
                case "neoni-waiting-room-chairs": trim=17; break;
                case "neoni-public-bench": trim=36; break;
                case "neoni-craft-workbench": case "work-table": trim=17; break;
                case "neoni-low-bookshelf": case "neoni-parts-shelf":
                case "neoni-grocery-pantry-shelf": case "neoni-grocery-produce-display": trim=18; break;
            }
            if (left) { source.X+=trim; source.Width-=trim; }
            if (right) source.Width-=trim;
            DrawTrimmed(g,kind,image,new Rectangle(0,0,w,h),source);
        }

        private static void DrawTrimmed(Graphics g,string kind,Bitmap image,Rectangle box,Rectangle source)
        {
            if (kind!="neoni-craft-workbench" && kind!="work-table")
            {
                g.DrawImage(image,box,source,GraphicsUnit.Pixel);
                return;
            }
            // Cool the wood and lamp to the steel palette while retaining the tools and plans.
            using (var finish=new System.Drawing.Imaging.ImageAttributes())
            {
                finish.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix {
                    Matrix00=.27f, Matrix10=.36f, Matrix20=.11f,
                    Matrix01=.20f, Matrix11=.56f, Matrix21=.14f,
                    Matrix02=.21f, Matrix12=.49f, Matrix22=.36f,
                    Matrix41=.012f, Matrix42=.018f
                });
                g.DrawImage(image,box,source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,finish);
            }
        }

        internal void RoomPiece(Graphics g,int at,string kind,Rectangle box,int turn,int moving=0)
        {
            Size size=World.Foot(kind);
            int width=(turn&1)==0 ? size.Width : size.Height, height=(turn&1)==0 ? size.Height : size.Width;
            int right=at+width-1, bottom=at+(height-1)*100;
            int inset=DiveWorld.Sofa(kind) ? 0 : box.Width/(width*10);
            if (World.S.Edges.ContainsKey(DiveWorld.Edge(at,at-1))) { box.X+=inset; box.Width-=inset; }
            if (World.S.Edges.ContainsKey(DiveWorld.Edge(at,at-100))) { box.Y+=inset; box.Height-=inset; }
            if (World.S.Edges.ContainsKey(DiveWorld.Edge(right,right+1))) box.Width-=inset;
            if (World.S.Edges.ContainsKey(DiveWorld.Edge(bottom,bottom+100))) box.Height-=inset;
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X+box.Width/2f,box.Y+box.Height/2f);
            g.ScaleTransform(box.Width/(float)(width*Unit),box.Height/(float)(height*Unit));
            g.RotateTransform(turn*90);
            g.TranslateTransform(-size.Width*Unit/2,-size.Height*Unit/2);
            Section(g,kind,turn,at,size,moving);
            g.Restore(state);
        }

        // Use the furnishing's silhouette so open space between chairs and
        // the inside of an L stay clear. A small mask softens the outline.
        private void FurnitureShadow(Graphics g,int at,string kind,int x,int y,int w,int h)
        {
            using (var mask=new Bitmap(w/4,h/4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (var shade=new System.Drawing.Imaging.ImageAttributes())
            {
                using (Graphics layer=Graphics.FromImage(mask))
                {
                    layer.PixelOffsetMode=PixelOffsetMode.Half;
                    layer.InterpolationMode=InterpolationMode.Bilinear;
                    layer.ScaleTransform(.25f,.25f);
                    RoomPiece(layer,at,kind,new Rectangle(0,0,w,h),World.Turn(at));
                }
                shade.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix {
                    Matrix00=.14f,Matrix11=.10f,Matrix22=.09f,Matrix33=.40f
                });
                g.DrawImage(mask,new Rectangle(x,y+6,w,h),0,0,mask.Width,mask.Height,GraphicsUnit.Pixel,shade);
            }
        }

        // Light and shadows follow the actual furnishings, including when moved to a new room.
        private void ApartmentFloor(Graphics g, Rectangle bounds)
        {
            foreach (var tile in World.S.Floors)
            {
                if (DiveWorld.Z(tile.Key)!=floor) continue;
                int x = (DiveWorld.X(tile.Key)-bounds.X)*Unit, y = (DiveWorld.Y(tile.Key)-bounds.Y)*Unit;
                Color tone;
                switch (tile.Value)
                {
                    case "floor-sterile-tile": tone = Color.FromArgb(158,35,93,109); break;
                    case "floor-steel-tile": tone = Color.FromArgb(145,47,64,76); break;
                    case "floor-wood-floor": tone = Color.FromArgb(116,60,35,32); break;
                    case "floor-slate-tile": tone = Color.FromArgb(144,14,28,36); break;
                    default: continue;
                }
                Box(g,tone,x,y,Unit,Unit);
            }
            foreach (var item in World.S.Pieces)
            {
                if (DiveWorld.Z(item.Key)!=floor) continue;
                string kind = item.Value;
                if (!kind.StartsWith("neoni-")) continue;
                Size size = World.Foot(kind,World.Turn(item.Key));
                int x=(DiveWorld.X(item.Key)-bounds.X)*Unit, y=(DiveWorld.Y(item.Key)-bounds.Y)*Unit;
                int w=size.Width*Unit, h=size.Height*Unit;
                if (!g.IsVisible(x-152,y-152,w+304,h+304)) continue;
                if (kind=="neoni-coffee-table" || kind=="neoni-queen-bed")
                {
                    bool bed = kind=="neoni-queen-bed";
                    int left=x-(bed ? 29 : 36), top=y-(bed ? 14 : 42);
                    int wide=w+(bed ? 35 : 72), high=h+(bed ? 28 : 84);
                    GraphicsState rug=g.Save();
                    g.SetClip(new Rectangle(left,top,wide,high),CombineMode.Intersect);
                    for (int dy=-1;dy<=size.Height;dy++)
                        for (int dx=-1;dx<=size.Width;dx++)
                            if (!World.S.Floors.ContainsKey(item.Key+dy*100+dx))
                                g.ExcludeClip(new Rectangle(x+dx*Unit,y+dy*Unit,Unit,Unit));
                    Box(g,bed ? Color.FromArgb(90,56,40) : Color.FromArgb(49,42,48),left,top,wide,high);
                    using (HatchBrush weave = new HatchBrush(HatchStyle.Weave,Color.FromArgb(42,Color.Wheat),Color.Transparent))
                        g.FillRectangle(weave,left,top,wide,high);
                    using (Pen trim=new Pen(Color.FromArgb(153,Color.BurlyWood),2))
                        foreach (int inset in new[] {4,9}) g.DrawRectangle(trim,left+inset,top+inset,wide-inset*2,high-inset*2);
                    g.Restore(rug);
                }
                if (World.S.Floors.ContainsKey(item.Key) && !kind.StartsWith("neoni-grow-bed-")) FurnitureShadow(g,item.Key,kind,x,y,w,h);
                bool blue=kind.StartsWith("neoni-television-") || kind.StartsWith("neoni-workstation-") ||
                    kind=="neoni-bathtub" || kind=="neoni-starter-refrigerator";
                if (blue || kind=="neoni-bedside-table" || kind=="neoni-fire-pit" || kind=="neoni-dining-set" ||
                    kind=="neoni-starter-stove")
                    Shine(g,x+w/2,y+h/2,blue ? Color.FromArgb(106,27,189,202) : Color.FromArgb(170,255,155,52),blue ? 116 : 152);
            }
        }

        // Bake only the raised part. The foot of each wall stays visible in the
        // floor cache, including when Build mode lowers the walls for placement.
        private Bitmap wallFaces;
        private void RaiseWalls(Rectangle bounds,Region dirty)
        {
            if (!BuildFloor) return;
            const int rise=34;
            if (wallFaces==null)
            {
                foreach (var edge in World.S.Edges)
                    if (DiveWorld.Z(edge.Key/2)==floor)
                    {
                        wallFaces=new Bitmap(ground.Width,ground.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        break;
                    }
            }
            if (wallFaces==null) return;
            using (Graphics g=Graphics.FromImage(wallFaces))
            {
                g.Clip=dirty;
                g.CompositingMode=CompositingMode.SourceCopy;
                g.FillRegion(Brushes.Transparent,dirty);
                g.CompositingMode=CompositingMode.SourceOver;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.InterpolationMode=InterpolationMode.Bilinear;
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || edge.Value==DiveWorld.Door) continue;
                    bool vertical=(edge.Key&1)!=0;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    string family=edge.Value=="apartment-outer" ? edge.Value : "apartment";
                    if (vertical)
                    {
                        Box(g,Color.FromArgb(61,45,37),x-8,y-rise,16,Unit+rise);
                        Box(g,Color.FromArgb(192,126,72),x-7,y-rise,2,Unit+rise);
                        Box(g,Color.FromArgb(32,26,30),x+5,y-rise,3,Unit+rise);
                        continue;
                    }
                    Bitmap panel=Picture(family+"-EW");
                    Rectangle face=new Rectangle(x,y-rise+6,Unit,rise);
                    if (panel!=null) g.DrawImage(panel,face,new Rectangle(0,55,128,25),GraphicsUnit.Pixel);
                    using (LinearGradientBrush shade=new LinearGradientBrush(face,Color.FromArgb(46,15,9,8),
                        Color.FromArgb(142,18,8,4),90f)) g.FillRectangle(shade,face);
                }
                // Vertical posts tie the projecting cap back to its footprint.
                HashSet<int> posts=new HashSet<int>();
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor) continue;
                    posts.Add(p);
                    posts.Add(p+((edge.Key&1)==0 ? 1 : 100));
                }
                foreach (int p in posts)
                {
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    bool side=World.S.Edges.ContainsKey(2*p+1) || World.S.Edges.ContainsKey(2*(p-100)+1);
                    if (!side) continue;
                    Box(g,Color.FromArgb(53,34,26),x-8,y-rise,16,rise+6);
                    Box(g,Color.FromArgb(135,84,47),x-6,y-rise,4,rise+4);
                    Box(g,Color.FromArgb(230,152,69),x-6,y-3,11,2);
                }
                g.TranslateTransform(0,-rise);
                ApartmentWalls(g,bounds,true);
                g.ResetTransform();
                // A door cuts the full projected surface, including the end of a
                // neighbouring north/south run. Keep both jambs on one plane.
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || edge.Value!=DiveWorld.Door) continue;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    bool side=(edge.Key&1)!=0;
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.FillRectangle(Brushes.Transparent,side ? new Rectangle(x-13,y+7,26,Unit-14) :
                        new Rectangle(x+7,y-rise-10,Unit-14,rise+20));
                    g.CompositingMode=CompositingMode.SourceOver;
                    if (!side) DoorFrame(g,x,y,rise);
                }
                // Leave the contents of low shelves and the seats in front of
                // the south wall visible above the rail.
                g.CompositingMode=CompositingMode.SourceCopy;
                foreach (var edge in World.S.Edges)
                {
                    int p=edge.Key/2;
                    if (DiveWorld.Z(p)!=floor || (edge.Key&1)!=0 || edge.Value==DiveWorld.Door) continue;
                    string behind=World.Kind(p-100);
                    if (!behind.StartsWith("neoni-") && behind!="up" && behind!="down") continue;
                    int x=(DiveWorld.X(p)-bounds.X)*Unit, y=(DiveWorld.Y(p)-bounds.Y)*Unit;
                    g.FillRectangle(Brushes.Transparent,x,y-rise-10,Unit,rise+3);
                }
                g.CompositingMode=CompositingMode.SourceOver;
                if (floor>=7)
                    foreach (int col in new[] { 1, 7 }) Sprite(g,15,new Rectangle(col*Unit-6,3,76,76));
            }
        }

        private void DoorFrame(Graphics g,int x,int y,int rise)
        {
            Bitmap door=Picture(DiveWorld.Door);
            if (door==null) return;
            int height=rise+16;
            g.DrawImage(door,new Rectangle(x-3,y-rise-8,12,height),new Rectangle(35,61,14,50),GraphicsUnit.Pixel);
            g.DrawImage(door,new Rectangle(x+Unit-9,y-rise-8,12,height),new Rectangle(79,61,14,50),GraphicsUnit.Pixel);
        }

        // Clip only the foreground in front of each moving actor. The lower rail
        // and floor remain visible, so the opening can't be mistaken for a door.
        private void ShowWalls(Graphics g,Rectangle bounds,Rectangle visible,int cell,bool compact)
        {
            GraphicsState state=g.Save();
            if ((!compact || Opened) && floor==World.Level)
                Reveal(g,World.Seated==0 ? World.S.Player : World.Seated,World.Previous,cell);
            if (floor==DiveWorld.Z(World.S.Her)) Reveal(g,World.S.Her,World.PreviousHer,cell);
            DrawLayer(g,wallFaces,bounds,visible,cell,compact);
            g.Restore(state);
        }

        private void Reveal(Graphics g,int at,int previous,int cell)
        {
            Point shift=at==World.S.Her ? HerShift(cell) : Shift(at,previous,cell);
            int cx=DiveWorld.X(at)*cell+cell/2+shift.X, foot=(DiveWorld.Y(at)+1)*cell+shift.Y;
            using (GraphicsPath cut=new GraphicsPath())
            {
                cut.AddEllipse(cx-cell,foot-cell*4/5,cell*2,cell);
                g.SetClip(cut,CombineMode.Exclude);
            }
        }

        // MapMaker's masks are centred on grid intersections. Two neighbouring half
        // runs meet at the middle of an edge. Leave the gap under each open door clear.
        private void ApartmentWalls(Graphics g, Rectangle bounds,bool cap=false)
        {
            HashSet<int> corners = new HashSet<int>();
            GraphicsState state=g.Save();
            foreach (var edge in World.S.Edges)
            {
                int p=edge.Key/2;
                if (DiveWorld.Z(p)!=floor) continue;
                bool vertical=(edge.Key&1)!=0;
                corners.Add(p);
                corners.Add(p+(vertical ? 100 : 1));
                int x=(DiveWorld.X(p)-bounds.Left)*Unit, y=(DiveWorld.Y(p)-bounds.Top)*Unit;
                if (edge.Value==DiveWorld.Door)
                    g.ExcludeClip(vertical ? new Rectangle(x-13,y+7,26,50) : new Rectangle(x+7,y-13,50,26));
                else Box(g,Color.FromArgb(90,13,15,19),x-8,y-4,vertical ? 20 : Unit+16,vertical ? Unit+16 : 20);
            }
            foreach (int p in corners)
            {
                string mask="", family="apartment";
                int[] keys = {2*(p-100)+1,2*p,2*p+1,2*(p-1)};
                for (int i=0;i<4;i++)
                {
                    string kind;
                    if (!World.S.Edges.TryGetValue(keys[i],out kind)) continue;
                    mask+="NESW"[i];
                    if (kind=="apartment-outer") family=kind;
                }
                int x=(DiveWorld.X(p)-bounds.Left)*Unit, y=(DiveWorld.Y(p)-bounds.Top)*Unit;
                DrawPiece(g,family+"-"+mask,new Rectangle(x-32,y-32,Unit,Unit));
                if (mask.Length>=2 && mask!="NS" && mask!="EW")
                {
                    Box(g,Color.FromArgb(243,155,57),x-2,y+3,5,3);
                    Shine(g,x,y+5,Color.FromArgb(155,255,158,50),18);
                }
            }
            g.Restore(state);
            foreach (var edge in World.S.Edges)
            {
                int p=edge.Key/2;
                if (DiveWorld.Z(p)!=floor || (edge.Value!=DiveWorld.Door && edge.Value!=DiveWorld.Window)) continue;
                bool vertical=(edge.Key&1)!=0;
                int x=(DiveWorld.X(p)-bounds.Left)*Unit, y=(DiveWorld.Y(p)-bounds.Top)*Unit;
                if (cap && (vertical || edge.Value==DiveWorld.Door)) continue;
                state=g.Save();
                g.TranslateTransform(x+(vertical ? 0 : 32),y+(vertical ? 32 : 0));
                if (vertical) g.RotateTransform(90);
                if (edge.Value==DiveWorld.Door) DoorFrame(g,-32,0,0);
                else DrawPiece(g,edge.Value,new Rectangle(-32,cap ? -18 : -32,Unit,Unit));
                g.Restore(state);
            }
        }
    }
}
