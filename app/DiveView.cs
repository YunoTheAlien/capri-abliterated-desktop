using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession : IDisposable
    {
        internal readonly DiveWorld World;
        private readonly Func<Bitmap> walking;
        private readonly Dictionary<string, Bitmap> pictures = new Dictionary<string, Bitmap>();
        private readonly HashSet<string> missing = new HashSet<string>();
        internal Companion.DiveWindow Window;
        internal Func<string, Bitmap> FoodPicture;
        private readonly DiveTraveller traveller = new DiveTraveller();
        private Bitmap ground;
        private int drawn = -1, floor = -1;
        private readonly System.Diagnostics.Stopwatch houseClock=System.Diagnostics.Stopwatch.StartNew();
        private long idleAt=-1, lastHouseSave;
        private int houseFrame;
        private DiveSession homeView;
        private bool BuildFloor { get { return floor<=2 || floor>=7; } }
        private bool CaveView { get { return floor>=4 && floor<=6; } }
        private const int Unit = 64;
        internal bool Opened { get { return Window != null && !Window.IsDisposed; } }

        internal DiveSession(DiveWorld world, Func<Bitmap> sheet)
        {
            if (!DiveTraveller.Valid(world.S.Outfit)) throw new InvalidDataException("Unknown traveller appearance");
            World = world;
            walking = sheet;
        }

        internal void Open(Companion owner)
        {
            if (!Opened)
            {
                Window = new Companion.DiveWindow(owner, this);
                Window.FormClosed += delegate { World.Shop = World.Job = -1; World.Active = null; Window = null; idleAt=-1; };
                Window.Show();
            }
            else if (Window.WindowState == FormWindowState.Minimized) Window.WindowState = FormWindowState.Normal;
            Window.Activate();
        }

        public void Dispose()
        {
            if (Opened) Window.Close();
            if (lastHouseSave!=0)
            {
                try { World.Save(); }
                catch (Exception error) { Brain.Log("Neoni House",-1,error.ToString()); }
            }
            ClearScale(null);
            if (townTerrain!=null && townTerrain!=terrain) townTerrain.Dispose();
            if (terrain!=null) terrain.Dispose();
            if (ground != null) ground.Dispose();
            if (lampGlow!=null) lampGlow.Dispose();
            if (paperGlow!=null) paperGlow.Dispose();
            if (shadowFrame!=null) shadowFrame.Dispose();
            if (wallFaces!=null) wallFaces.Dispose();
            if (homeView!=null) homeView.Dispose();
            foreach (Bitmap pet in pets) if (pet!=null) pet.Dispose();
            ClearHerd();
            traveller.Dispose();
            foreach (DiveTraveller person in neighbours) person.Dispose();
            foreach (Bitmap part in floorParts.Values) part.Dispose();
            floorParts.Clear();
            ClearPonds();
            foreach (Bitmap picture in pictures.Values) picture.Dispose();
            pictures.Clear();
        }

        private Bitmap Picture(string key)
        {
            Bitmap found;
            if (pictures.TryGetValue(key, out found)) return found;
            if (missing.Contains(key)) return null;
            try
            {
                using (MemoryStream data = new MemoryStream(ModWeb.Read(World.Art, "dive-" + key + ".png")))
                using (Image loaded = Image.FromStream(data))
                    pictures.Add(key, found = new Bitmap(loaded));
                return found;
            }
            catch (Exception error)
            {
                missing.Add(key);
                Brain.Log("Neoni Dive", -1, key + "   " + error.Message);
                return null;
            }
        }

        internal static void Box(Graphics g, Color color, int x, int y, int w, int h)
        {
            using (Brush brush = new SolidBrush(color)) g.FillRectangle(brush, x, y, w, h);
        }

        internal static void Oval(Graphics g, Color color, int x, int y, int w, int h)
        {
            using (Brush brush = new SolidBrush(color)) g.FillEllipse(brush, x, y, w, h);
        }

        internal static void Label(Graphics g, string text, Color color, int x, int y, int w, int h, int size = 15, bool center = true)
        {
            using (Brush brush = new SolidBrush(color))
            using (StringFormat style = new StringFormat())
            {
                style.Alignment = center ? StringAlignment.Center : StringAlignment.Near;
                style.LineAlignment = StringAlignment.Center;
                style.FormatFlags = StringFormatFlags.NoWrap;
                style.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, Neon.Type(size, true, GraphicsUnit.Pixel), brush, new Rectangle(x, y, w, h), style);
            }
        }

        private void Ground(Graphics g, int p, int x, int y,bool baseOnly=false)
        {
            string tile;
            int col = DiveWorld.X(p), row = DiveWorld.Y(p);
            if (baseOnly || !World.S.Floors.TryGetValue(p, out tile))
            {
                if (floor == 1 || floor == 2)
                {
                    Box(g, Neon.Deep, x, y, Unit, Unit);
                    return;
                }
                tile = floor == 9 ? "flagstone" : floor == 11 ? "floor-slate-tile" : floor >= 7 ? "wood-planks" : CaveView ? "floor-slate-tile" :
                    "grass";
            }
            if (FloorSurface(g,tile,col*Unit,row*Unit,new Rectangle(x,y,Unit,Unit))) return;
            Bitmap image = Picture(tile);
            if (image == null) return;
            int span = World.Layout[tile][2], size = image.Width / span;
            g.DrawImage(image, new Rectangle(x, y, Unit, Unit), new Rectangle(col % span * size, row % span * size, size, size), GraphicsUnit.Pixel);
        }

        private string Wall(int at)
        {
            string mask = "";
            for (int i = 0; i < 4; i++)
            {
                string next = World.Kind(at + DiveWorld.Steps[i]);
                if (next == "wall" || next == "open-oak-door" || next == "cavern") mask += "NESW"[i];
            }
            return (World.Kind(at) == "cavern" ? "rock-" : "wall-") + (mask.Length == 0 ? "none" : mask);
        }

        private static readonly int[] SheetX = { 0, 310, 620, 941, 1254 };
        private static readonly int[] SheetY = { 0, 313, 633, 932, 1254 };
        private static readonly string[] FieldNames = { "tree", "stone", "ore", "slime", "up", "down", "mouth", "lane", "carrot", "iron", "board", "site", "slice", "hammer", "saw", "lantern" };

        internal void Sprite(Graphics g, int index, Rectangle box)
        {
            Bitmap sheet = Picture("field");
            if (sheet == null) return;
            int x = index % 4, y = index / 4;
            g.DrawImage(sheet, box, Rectangle.FromLTRB(SheetX[x], SheetY[y], SheetX[x + 1], SheetY[y + 1]), GraphicsUnit.Pixel);
        }

        internal void DrawPiece(Graphics g, string kind, Rectangle box)
        {
            if (kind==DiveWorld.Greenhouse) { GlassHouse(g,box); return; }
            if (DiveWorld.FloorTile(kind) && FloorSurface(g,kind,0,0,box)) return;
            if (FurnishingPart(g,kind,box)) return;
            if (kind=="neoni-clinic-reception" || kind=="neoni-cafe-service-counter")
            {
                GraphicsState state=g.Save();
                g.TranslateTransform(box.X,box.Y);
                g.ScaleTransform(box.Width/128f,box.Height/64f);
                Worktop(g,kind,Picture(kind),128,false,false);
                g.Restore(state);
                return;
            }
            if (DiveWorld.Basin(kind)) { WaterTile(g,kind,0,box,0); return; }
            if (kind==DiveWorld.CounterTile) kind="neoni-straight-counter";
            int x = box.X, y = box.Y, n = box.Width;
            if (kind=="stairs up" || kind=="stairs down") { HouseStairs(g,box,kind=="stairs up"); return; }
            if (kind=="move")
            {
                int cx=x+box.Width/2,cy=y+box.Height/2,r=Math.Min(box.Width,box.Height)/3;
                using (Pen arrows=new Pen(Neon.Cyan,3))
                {
                    arrows.StartCap=arrows.EndCap=LineCap.ArrowAnchor;
                    g.DrawLine(arrows,cx-r,cy,cx+r,cy);
                    g.DrawLine(arrows,cx,cy-r,cx,cy+r);
                }
                return;
            }
            if (kind == "remove")
            {
                Label(g, "×", Neon.Cyan, x, y, n, box.Height, 26);
                return;
            }
            if (kind=="cherry" || kind=="tree" || kind=="shrub")
            {
                GraphicsState save=g.Save();
                g.TranslateTransform(box.X,box.Y);
                g.ScaleTransform(box.Width/64f,box.Height/64f);
                Grove(g,kind=="cherry" ? 3 : kind=="shrub" ? 8 : 0,.5f,1,1);
                g.Restore(save);
                return;
            }
            int house=kind==DiveWorld.Cottage ? 3 : kind=="home" ? 5 : Array.IndexOf(DiveWorld.Buildings,kind);
            if (house>=0)
            {
                Bitmap sheet=Picture("lantern");
                if (sheet!=null) g.DrawImage(sheet,box,Fronts[house],GraphicsUnit.Pixel);
                return;
            }
            if (kind=="picket")
            {
                GraphicsState save=g.Save();
                g.TranslateTransform(box.X,box.Y);
                g.ScaleTransform(box.Width/64f,box.Height/64f);
                Picket(g,0,0,false);
                g.Restore(save);
                return;
            }
            int icon=Array.IndexOf(DiveWorld.Landmarks,kind);
            if (icon>=0)
            {
                VillageIcon(g,icon==0 ? 0 : icon+1,box.X+box.Width/2,box.Bottom,box.Width,box.Height);
                return;
            }
            if (kind == "wall") kind = "wall-EW";
            if (kind=="apartment" || kind=="apartment-outer") kind+="-EW";
            if (kind == "work-table") kind = "neoni-repair-workbench";
            if (kind == DiveWorld.Chest) { DrawChest(g, box); return; }
            if (kind == "exit") kind = "lane";
            int index = Array.IndexOf(FieldNames, kind);
            if (index >= 0)
            {
                Sprite(g, index, box);
                return;
            }
            Bitmap image = Picture(kind);
            if (image==null) return;
            Rectangle source;
            if (Trim.TryGetValue(kind,out source)) DrawTrimmed(g,kind,image,box,source);
            else g.DrawImage(image,box);
        }

        private static readonly int[] HarvestTrees = { 0, 2, 7, 4, 5, 6 };

        private int Depth(KeyValuePair<int,string> piece)
        {
            string kind = piece.Value;
            if (kind == "site") kind = DiveWorld.Buildings[Array.IndexOf(World.S.Lots,piece.Key)];
            return (DiveWorld.Y(piece.Key)+World.Foot(kind,World.Turn(piece.Key)).Height)*100 + DiveWorld.X(piece.Key);
        }

        // The terrain is immutable while the view stays on this floor. Track
        // each editable layer independently so moving a piece repaints both
        // footprints, including connected neighbours and projecting artwork.
        private Bitmap terrain, townTerrain;
        private struct Stamp
        {
            internal string State;
            internal Rectangle Area;
        }
        private Dictionary<int,Stamp> stamps=new Dictionary<int,Stamp>();
        private int resourcesDrawn=-1;

        private Rectangle ArtBounds(int at,string kind,Rectangle b)
        {
            int x=(DiveWorld.X(at)-b.X)*Unit, y=(DiveWorld.Y(at)-b.Y)*Unit;
            if (kind=="cherry") return new Rectangle(x-2*Unit,y-3*Unit,6*Unit,6*Unit);
            if (DiveWorld.Tree(kind)) return new Rectangle(x-Unit,y-3*Unit,3*Unit,5*Unit);
            if (DiveWorld.CropTile(kind)) return new Rectangle(x-Unit,y-Unit,3*Unit,3*Unit);
            if (DiveWorld.Resource(kind)) return new Rectangle(x-Unit,y-Unit,3*Unit,3*Unit);
            Size size=World.Foot(kind=="site" ? World.TownShape(kind,at) : kind,World.Turn(at));
            int margin=(kind=="picket" || kind=="lantern") ? 3*Unit : 2*Unit;
            return new Rectangle(x-margin,y-margin,size.Width*Unit+2*margin,size.Height*Unit+2*margin);
        }

        private void Track(Dictionary<int,Stamp> next,Region dirty,int key,string state,Rectangle area)
        {
            Stamp old;
            if (!stamps.TryGetValue(key,out old) || old.State!=state || old.Area!=area)
            {
                if (!old.Area.IsEmpty) dirty.Union(old.Area);
                dirty.Union(area);
            }
            next.Add(key,new Stamp {State=state,Area=area});
        }

        private void ChangedTiles(Rectangle bounds,Region dirty)
        {
            var next=new Dictionary<int,Stamp>();
            gardenWater.Clear();
            foreach (var piece in World.S.Pieces)
            {
                int at=piece.Key;
                string kind=piece.Value;
                if (DiveWorld.Z(at)!=floor || kind=="canopy" || kind=="pond") continue;
                if (kind==DiveWorld.PondTile && World.WaterMask(at,kind)!=0) gardenWater.Add(at);
                string state=kind;
                if (kind=="neoni-grow-bed-seedlings" || kind=="neoni-grow-bed-mature")
                    state+=World.Plant(at)+"/"+World.CropStage(at,DiveWorld.Now)+"/"+World.S.Watered.ContainsKey(at);
                if (kind=="site") state+=World.Stage(Array.IndexOf(World.S.Lots,at));
                if (World.Turn(at)!=0) state+="/"+World.Turn(at);
                Track(next,dirty,at,state,ArtBounds(at,kind,bounds));
            }
            foreach (var tile in World.S.Floors)
                if (DiveWorld.Z(tile.Key)==floor)
                    Track(next,dirty,-tile.Key,tile.Value,CellArea(tile.Key,bounds));
            foreach (var edge in World.S.Edges)
                if (DiveWorld.Z(edge.Key/2)==floor)
                    Track(next,dirty,400000+edge.Key,edge.Value,CellArea(edge.Key/2,bounds));
            foreach (var top in World.S.Tops)
                if (DiveWorld.Z(top.Key)==floor)
                    Track(next,dirty,800000+top.Key,top.Value.Kind+top.Value.Turn,CellArea(top.Key,bounds));
            foreach (var old in stamps)
                if (!next.ContainsKey(old.Key)) dirty.Union(old.Value.Area);
            stamps=next;
        }

        private static Rectangle CellArea(int p,Rectangle bounds)
        {
            return new Rectangle((DiveWorld.X(p)-bounds.X-1)*Unit,(DiveWorld.Y(p)-bounds.Y-1)*Unit,3*Unit,3*Unit);
        }

        private void DrawResource(Graphics g,int at,Rectangle bounds)
        {
            string kind=World.Kind(at);
            if (kind.StartsWith("spent-")) return;
            int x=(DiveWorld.X(at)-bounds.X)*Unit,y=(DiveWorld.Y(at)-bounds.Y)*Unit;
            if ((floor==0 || floor==3) && StreetProp(g,at,kind,new Rectangle(x,y,Unit,Unit),0)) return;
            if (kind=="tree")
            {
                int hash=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),74);
                bool forest=floor==3 && DiveWorld.Y(at)>=31;
                float scale=forest ? 2.42f+(hash/17)%54/100f : 2.10f+(hash/17)%27/100f;
                int tree=forest && (hash/311)%4==0 ? (DiveWorld.X(at)<36 ? 1 : 7) : HarvestTrees[hash%HarvestTrees.Length];
                Oval(g,Color.FromArgb(95,36,43,16),x+4,y+42,56,19);
                Grove(g,tree,x/(float)Unit+.5f,y/(float)Unit+1.02f,scale);
                return;
            }
            if (kind=="apple") { RiversidePiece(g,Array.IndexOf(DiveWorld.Landmarks,kind),x,y); return; }
            if (kind=="cherry") { Blossom(g,new Rectangle(x,y,128,128)); return; }
            if (!kind.StartsWith("neoni-grow-bed-")) { DrawPiece(g,kind,new Rectangle(x,y,Unit,Unit)); return; }
            Bitmap bed=Picture(DiveWorld.Soil);
            Rectangle square=new Rectangle(x,y,Unit,Unit);
            if (bed!=null) g.DrawImage(bed,square,new Rectangle(41,43,168,168),GraphicsUnit.Pixel);
            else Box(g,Color.SaddleBrown,x,y,Unit,Unit);
            if (World.S.Watered.ContainsKey(at)) Box(g,Color.FromArgb(84,13,32,48),x,y,Unit,Unit);
            for (int i=0;i<4;i++)
            {
                int side=i==0 ? -100 : i==1 ? 1 : i==2 ? 100 : -1;
                if (DiveWorld.CropTile(World.Kind(at+side))) continue;
                GraphicsState state=g.Save();
                g.TranslateTransform(x+Unit/2,y+Unit/2);
                g.RotateTransform(i*90);
                if (bed!=null) g.DrawImage(bed,new Rectangle(-32,-32,64,7),new Rectangle(44,17,163,20),GraphicsUnit.Pixel);
                else Box(g,Color.Peru,-32,-32,64,6);
                g.Restore(state);
            }
            if (kind==DiveWorld.Soil) return;
            int stage=World.CropStage(at,DiveWorld.Now);
            Oval(g,Color.FromArgb(105,40,24,15),x+12,y+48,40,10);
            PlantSprite(g,World.Plant(at),stage,x+32,y+59,56,DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),83));
        }

        private void Cache(int level)
        {
            bool entering=ground==null || floor!=level || drawn<0;
            if (!entering && drawn==World.Revision && resourcesDrawn==World.ResourceRevision) return;
            Rectangle bounds=DiveWorld.Bounds(level);
            if (entering)
            {
                ClearScale(null);
                floor=level;
                drawn=-1;
                stamps.Clear();
                ClearPonds();
                if (wallFaces!=null) { wallFaces.Dispose(); wallFaces=null; }
                if (terrain!=null && terrain!=townTerrain) terrain.Dispose();
                if (ground!=null) ground.Dispose();
                // Hold one immutable town backdrop across trips underground.
                // The mutable layer and tile stamps are rebuilt from the save.
                terrain=level==3 ? townTerrain : null;
                if (terrain==null)
                {
                    terrain=new Bitmap(bounds.Width*Unit,bounds.Height*Unit,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (Graphics g=Graphics.FromImage(terrain))
                    {
                        g.Clear(Neon.Ground);
                        g.PixelOffsetMode=PixelOffsetMode.Half;
                        g.InterpolationMode=InterpolationMode.Bilinear;
                        if (!CaveView)
                        {
                            for (int y=bounds.Top;y<bounds.Bottom;y++)
                                for (int x=bounds.Left;x<bounds.Right;x++)
                                    Ground(g,DiveWorld.Cell(floor,x,y),(x-bounds.Left)*Unit,(y-bounds.Top)*Unit,true);
                        }
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        if (CaveView) Cavern(g,bounds);
                        else Landscape(g,bounds);
                    }
                    if (level==3) townTerrain=terrain;
                }
                ground=(Bitmap)terrain.Clone();
            }
            using (var dirty=new Region())
            {
                dirty.MakeEmpty();
                ChangedTiles(bounds,dirty);
                if (entering) dirty.Union(new Rectangle(Point.Empty,ground.Size));
                using (Graphics g=Graphics.FromImage(ground))
                {
                    if (!dirty.IsEmpty(g))
                    {
                        ClearScale(dirty);
                        g.Clip=dirty;
                        if (!entering)
                        {
                            g.CompositingMode=CompositingMode.SourceCopy;
                            using (var identity=new Matrix())
                                foreach (RectangleF area in dirty.GetRegionScans(identity))
                                {
                                    Rectangle rect=Rectangle.Intersect(Rectangle.Round(area),new Rectangle(Point.Empty,ground.Size));
                                    if (rect.Width>0 && rect.Height>0) g.DrawImage(terrain,rect,rect,GraphicsUnit.Pixel);
                                }
                            g.CompositingMode=CompositingMode.SourceOver;
                        }
                        g.PixelOffsetMode=PixelOffsetMode.Half;
                        g.InterpolationMode=CaveView ? InterpolationMode.HighQualityBicubic : InterpolationMode.Bilinear;
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        DrawTiles(g,bounds,dirty);
                        if (BuildFloor) RaiseWalls(bounds,dirty);
                    }
                }
            }
            resourcesDrawn=World.ResourceRevision;
            drawn=World.Revision;
        }

        private void DrawTiles(Graphics g,Rectangle bounds,Region dirty)
        {
            foreach (var tile in World.S.Floors)
            {
                if (DiveWorld.Z(tile.Key)!=floor) continue;
                int x=(DiveWorld.X(tile.Key)-bounds.X)*Unit, y=(DiveWorld.Y(tile.Key)-bounds.Y)*Unit;
                if (g.IsVisible(x,y,Unit,Unit)) Ground(g,tile.Key,x,y);
            }
            if (BuildFloor) ApartmentFloor(g,bounds);
            List<KeyValuePair<int,string>> pieces = new List<KeyValuePair<int,string>>();
            foreach (var piece in World.S.Pieces)
            {
                Stamp stamp;
                if (!stamps.TryGetValue(piece.Key,out stamp) || !dirty.IsVisible(stamp.Area)) continue;
                if (piece.Value==DiveWorld.PondTile)
                {
                    int px=(DiveWorld.X(piece.Key)-bounds.X)*Unit,py=(DiveWorld.Y(piece.Key)-bounds.Y)*Unit;
                    WaterTile(g,piece.Value,piece.Key,new Rectangle(px,py,Unit,Unit),0);
                    continue;
                }
                if (floor==3) Frontage(g,piece.Key,piece.Value,bounds);
                pieces.Add(piece);
            }
            // Lay thresholds over all doorstep paving, regardless of the order in the save.
            if (floor==3)
                foreach (var piece in pieces)
                    if (piece.Value=="picket" || piece.Value=="lantern")
                        GateSills(g,piece.Key,(DiveWorld.X(piece.Key)-bounds.X)*Unit,(DiveWorld.Y(piece.Key)-bounds.Y)*Unit);
            if (floor == 0 || floor == 3) pieces.Sort((a,b) => Depth(a).CompareTo(Depth(b)));
            foreach (var piece in pieces)
            {
                string kind = piece.Value;
                int x = (DiveWorld.X(piece.Key) - bounds.Left) * Unit, y = (DiveWorld.Y(piece.Key) - bounds.Top) * Unit;
                if (CaveView) { DrawCavePiece(g,kind,x,y); continue; }
                if (DiveWorld.Resource(kind)) { DrawResource(g,piece.Key,bounds); continue; }
                int turn=World.Turn(piece.Key);
                Size size = World.Foot(kind,turn);
                if (StreetArt(floor,kind) && StreetProp(g,piece.Key,kind,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),turn)) continue;
                int landmark = Array.IndexOf(DiveWorld.Landmarks,kind);
                if (landmark >= 0) { RiversidePiece(g,landmark,x,y); continue; }
                if (floor<=2 && (kind=="up" || kind=="down"))
                {
                    HouseStairs(g,new Rectangle(x,y,Unit,Unit),kind=="up");
                    continue;
                }
                if (floor>=7 && kind=="wall" && DiveWorld.Perimeter(piece.Key)) continue;
                if (DiveWorld.Basin(kind))
                {
                    WaterTile(g,kind,piece.Key,new Rectangle(x,y,Unit,Unit),0);
                    continue;
                }
                if ((BuildFloor || (floor==3 && Array.IndexOf(DiveWorld.TownKit,kind)>=0)) && (kind=="work-table" || kind.StartsWith("neoni-")) && !kind.StartsWith("neoni-grow-bed-"))
                {
                    RoomPiece(g,piece.Key,kind,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),turn);
                    continue;
                }
                if (kind == DiveWorld.Cottage)
                {
                    Shopfront(g,6,new Rectangle(x,y,size.Width*Unit,size.Height*Unit));
                    continue;
                }
                if (floor==3 && kind=="lantern")
                {
                    Shine(g,x+32,y+50,Color.FromArgb(116,255,175,36),106);
                    Sprite(g,15,new Rectangle(x,y,Unit,Unit));
                    Shine(g,x+32,y+20,Color.FromArgb(134,255,207,73),33);
                    continue;
                }
                if (kind == "picket")
                {
                    bool side=(turn&1)!=0 || (World.Kind(piece.Key+1)!="picket" && World.Kind(piece.Key-1)!="picket" &&
                        (World.Kind(piece.Key+100)=="picket" || World.Kind(piece.Key-100)=="picket"));
                    Picket(g,x,y,side);
                    continue;
                }
                if (kind == "counter" || kind == "hutch") { Cabinet(g,x,y,kind == "counter"); continue; }
                if (kind == "keeper")
                {
                    Resident(g, floor - 7, x + 32, y + 63, 80);
                    continue;
                }
                if (kind == "courier" || kind == "barista")
                {
                    Actor(g, kind == "courier" ? 0 : 1, 2, 0, x + 32, y + 61, 64);
                    continue;
                }
                if (kind == "wall" || kind == "cavern") kind = Wall(piece.Key);
                int site = Array.IndexOf(World.S.Lots, piece.Key);
                if (site >= 0 || kind == "home")
                {
                    if (site >= 0) size = World.Foot(DiveWorld.Buildings[site]);
                    Shopfront(g, site < 0 ? 5 : site, new Rectangle(x, y, size.Width * Unit, size.Height * Unit));
                }
                else if (floor == 1 && kind == "fueled-smithy")
                {
                    Bitmap art = Picture("interiors");
                    if (art != null) g.DrawImage(art, new Rectangle(x-3,y-13,198,79),new Rectangle(0,505,619,245),GraphicsUnit.Pixel);
                }
                else if (kind == "mouth") Sprite(g,6,new Rectangle(x-44,y-55,152,124));
                else OrientedPiece(g,kind,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),turn);
            }
            if (floor >= 7)
                foreach (int col in new[] { 1, 7 }) Sprite(g,15,new Rectangle(col*Unit-6,3,76,76));
            if ((floor == 0 && !World.S.Modular) || floor == 2) Windows(g,bounds);
            foreach (var top in World.S.Tops)
            {
                if (DiveWorld.Z(top.Key)!=floor || !dirty.IsVisible(CellArea(top.Key,bounds))) continue;
                int x=(DiveWorld.X(top.Key)-bounds.Left)*Unit,y=(DiveWorld.Y(top.Key)-bounds.Top)*Unit;
                DrawTop(g,top.Value.Kind,new Rectangle(x,y,Unit,Unit),top.Value.Turn,top.Key);
            }
            if (BuildFloor) ApartmentWalls(g,bounds);
        }

        internal void Harvest(Graphics g, int id, int cx, int bottom, int size)
        {
            Bitmap sheet = Picture("harvest");
            if (sheet == null) return;
            int col = id%4, row = id/4;
            int[] x = {0,312,627,941,1254}, y = {0,315,624,935,1254};
            Rectangle src = id == 9 ? new Rectangle(384,742,165,134) :
                Rectangle.FromLTRB(x[col],y[row],x[col+1],y[row+1]);
            g.DrawImage(sheet,new Rectangle(cx-size/2,bottom-size,size,size),src,GraphicsUnit.Pixel);
        }

        internal void Ingredient(Graphics g, int item, Rectangle box)
        {
            Bitmap icon = FoodPicture == null ? null : FoodPicture(item == DiveWorld.Meal ? "meal: Lentil soup" : DiveWorld.Food[item]);
            if (icon != null) g.DrawImage(icon, box);
            else DrawPiece(g, item == DiveWorld.Meal ? "neoni-starter-stove" : DiveWorld.PlantArt(item), box);
        }

        internal void Actor(Graphics g, int look, int face, int phase, int x, int y, int height, int[] choices = null)
        {
            if (look < 0) return;
            if (look == 3)
            {
                traveller.Draw(g, choices ?? World.S.Outfit, face, phase, x, y, height);
                return;
            }
            string id = DiveWorld.Looks[look];
            Bitmap frame = Picture(id + "-" + DiveWorld.Faces[face] + "-" + phase);
            if (frame == null) return;
            int[] anchor = World.Layout[id];
            g.DrawImage(frame, x - anchor[0] * height / frame.Height, y - anchor[1] * height / frame.Height, frame.Width * height / frame.Height, height);
        }

        internal Point Shift(int current, int previous, int cell)
        {
            if (World.StepLeft <= 0 || DiveWorld.Distance(current, previous) != 1) return Point.Empty;
            int pixels = (int)Math.Round(cell * World.StepLeft / World.StepSpan);
            return new Point((DiveWorld.X(previous) - DiveWorld.X(current)) * pixels,
                (DiveWorld.Y(previous) - DiveWorld.Y(current)) * pixels);
        }

        private void FishingLine(Graphics g,int cell,int tick)
        {
            int p=World.S.Player, x=DiveWorld.X(p)*cell+cell/2, y=DiveWorld.Y(p)*cell;
            if (World.CastTicks>0)
            {
                int dock=DiveWorld.Docks[World.FishingDock], dir=DiveWorld.X(dock)==36 ? -1 : 1;
                int fx=(DiveWorld.X(dock)+1)*cell+dir*cell*8/5;
                int fy=y+cell*2/3+(int)(Math.Sin(tick*.24)*3);
                int grip=x+dir*cell/4,tip=x+dir*cell, top=y-cell/5;
                using (var pole=new Pen(Color.SaddleBrown,4))
                using (var line=new Pen(Color.FromArgb(202,Color.Ivory),1.5f))
                {
                    g.DrawLine(pole,grip,y+cell*3/5,tip,top);
                    g.DrawLine(line,grip,y+cell*3/5-2,tip,top-2);
                    g.DrawBezier(line,tip,top,fx,top,fx,y,fx,fy);
                    int r=World.Hooked ? 12+tick%14 : 9+tick%6;
                    g.DrawEllipse(line,fx-r,fy-r/2,2*r,r);
                }
                Oval(g,Color.Ivory,fx-6,fy-9,12,11);
                Oval(g,Color.OrangeRed,fx-5,fy-10,10,7);
                if (World.Hooked) Label(g,"!",Color.Gold,fx-16,fy-55,32,40,30);
            }
            if (World.StepLeft>0 || (World.CastTicks>0 && !World.Hooked)) return;
            x+=DiveWorld.X(DiveWorld.Docks[World.FishingDock])==36 ? -15 : 15;
            Box(g,Color.FromArgb(208,24,28,24),x-47,y-42,94,26);
            Label(g,World.RodHint,World.Hooked ? Color.Gold : Color.White,x-47,y-42,94,26,17);
        }

        private static readonly Rectangle[] RelicArt={
            Rectangle.FromLTRB(109,7,299,346),Rectangle.FromLTRB(480,3,672,346),
            Rectangle.FromLTRB(860,4,1052,346),Rectangle.FromLTRB(1244,6,1419,346)
        };
        private static readonly Color[] Magic={Color.Aqua,Color.Violet,Color.Orange,Color.SpringGreen};

        internal void RelicIcon(Graphics g,int index,Rectangle box)
        {
            Bitmap sheet=Picture("relics");
            if (sheet!=null) g.DrawImage(sheet,box,RelicArt[index],GraphicsUnit.Pixel);
        }

        private void DrawRelic(Graphics g,int x,int y,int cell,int tick)
        {
            int index=World.S.Relic,side=World.S.Facing==3 ? -1 : 1;
            Color colour=Magic[index];
            float t=1-Math.Max(0,World.Swing-World.LifeFraction)/(World.Wand ? 11f : 6f);
            var state=g.Save();
            g.TranslateTransform(x+side*cell*.23f,y-cell*.38f);
            g.RotateTransform(side*(World.Swing==0 ? 24 : World.Wand ? 50 : -28+158*t));
            RelicIcon(g,index,new Rectangle(-cell/4,-cell*7/10,cell/2,cell*9/10));
            g.Restore(state);
            if (World.Swing==0) return;
            if (World.Wand && World.SpellPath.Count>0)
            {
                using (var glow=new Pen(Color.FromArgb((int)(130*(1-t)),colour),8))
                using (var core=new Pen(Color.FromArgb((int)(245*(1-t)),Color.White),2))
                {
                    Point from=new Point(x+side*cell*2/3,y-cell*3/4);
                    for (int i=World.SpellPath.Count-2;i>=0;i--)
                    {
                        int p=World.SpellPath[i];
                        Point to=new Point(DiveWorld.X(p)*cell+cell/2,DiveWorld.Y(p)*cell+cell/2);
                        g.DrawLine(glow,from,to);
                        g.DrawLine(core,from,to);
                        from=to;
                    }
                    int r=4+(int)(cell*t/3);
                    g.DrawEllipse(glow,from.X-r,from.Y-r,r*2,r*2);
                }
            }
            else
            {
                int radius=(int)(cell*(.32f+t*(World.Wand ? .46f : 1.94f)));
                using (var ring=new Pen(Color.FromArgb((int)(218*(1-t)),colour),4))
                    g.DrawArc(ring,x-radius,y-cell/2-radius*2/3,radius*2,radius*4/3,tick*17,312);
            }
        }

        private void Actors(Graphics g, int cell, int tick, bool compact)
        {
            DiveSave s = World.S;
            int x = DiveWorld.X(s.Player) * cell + cell / 2, y = (DiveWorld.Y(s.Player) + 1) * cell;
            Point step = Shift(s.Player, World.Previous, cell);
            x += step.X; y += step.Y;
            if (World.Seated!=0)
            {
                x=DiveWorld.X(World.Seated)*cell+cell/2;
                y=DiveWorld.Y(World.Seated)*cell+cell*4/5;
            }
            if (floor==0) Farm(g,cell,tick,compact);
            if (CaveView) CaveCreatures(g,cell,tick,true);
            if ((!compact || Opened) && World.Level==floor)
            {
                float depth=World.Seated==0 ? Immersion(s.Player,World.Previous) : 0;
                bool moving=World.StepLeft>0;
                int line,bob;
                if (depth<1) Oval(g,Color.FromArgb((int)(110*(1-depth)),Neon.Ground),x-cell/3,y-cell/6,cell*2/3,cell/5);
                if (depth==0) CastShadow(g,x,y,cell,false,null);
                GraphicsState swimmer=Waterline(g,x,y,cell,depth,tick,moving,out line,out bob);
                if (World.Damage % 4 < 3) Actor(g,s.Look,s.Facing,World.Walk,x,y+bob,World.Seated!=0 ? cell : cell*5/4);
                Wake(g,swimmer,x,line,cell,depth,tick,s.Facing,moving);
                if (World.Damage > 0)
                {
                    int hit = y - cell*3/2 - (20-World.Damage)*cell/28;
                    Box(g,Neon.Ground,x-32,hit-9,64,20);
                    Label(g,"-2 HP",Neon.Rose,x-32,hit-9,64,20,15);
                }
                if (CaveView) DrawRelic(g,x,y,cell,tick);
            }
            if (DiveWorld.Z(s.Her)==floor) DrawCompanion(g,s,cell,tick,compact);
            if (CaveView) CaveCreatures(g,cell,tick,false);
        }

        private void CompanionPose(Graphics g,Bitmap sheet,int hx,int hy,int cell)
        {
            if (sheet != null)
            {
                int across = sheet.Height >= sheet.Width * 2 ? 1 : 4;
                int unit = sheet.Width / across;
                int row = new[] { 1, 3, 0, 2 }[World.HerFacing];
                int h = cell * 3 / 2;
                g.DrawImage(sheet, new Rectangle(hx + (cell - h) / 2, hy + cell - h * 88 / 100, h, h),
                    new Rectangle(World.HerWalk % across * unit, row * unit, unit, unit), GraphicsUnit.Pixel);
            }
            else Actor(g, 1, World.HerFacing, World.HerWalk, hx + cell / 2, hy + cell, cell);
        }

        private void DrawCompanion(Graphics g,DiveSave s,int cell,int tick,bool compact)
        {
            int hx = DiveWorld.X(s.Her) * cell, hy = DiveWorld.Y(s.Her) * cell;
            Point herStep = HerShift(cell);
            hx += herStep.X; hy += herStep.Y;
            float herDepth=Immersion(s.Her,World.PreviousHer);
            int herLine,herBob;
            bool paddling=World.Together && World.StepLeft>0 && s.Her!=World.PreviousHer;
            Bitmap sheet=walking();
            if (herDepth==0) CastShadow(g,hx+cell/2,hy+cell,cell,true,sheet);
            GraphicsState companion=Waterline(g,hx+cell/2,hy+cell,cell,herDepth,tick+9,paddling,out herLine,out herBob);
            CompanionPose(g,sheet,hx,hy+herBob,cell);
            Wake(g,companion,hx+cell/2,herLine,cell,herDepth,tick+9,World.HerFacing,paddling);
            if (!compact)
            {
                int badge = hy - cell / 3 - 21;
                if (floor==World.Level)
                {
                    Point step=Shift(s.Player,World.Previous,cell);
                    int dx=hx-DiveWorld.X(s.Player)*cell-step.X;
                    int dy=hy-DiveWorld.Y(s.Player)*cell-step.Y;
                    // Keep the badge off the player's face in the second walking row.
                    if (Math.Abs(dx)<cell/3+42 && dy>cell/3 && dy<cell*4/3+21)
                        badge=hy+cell+2;
                }
                Box(g, Neon.Deep, hx + cell / 2 - 42, badge, 84, 19);
                Label(g, Brain.HerName, World.HerHurt>0 ? Neon.Rose : Neon.Cyan, hx + cell / 2 - 42, badge, 84, 19, 13);
            }
            if (World.HerStrike>6)
            {
                int radius=cell*(15-World.HerStrike)/4;
                using (Pen ring=new Pen(Neon.Amber,3))
                    g.DrawEllipse(ring,hx+cell/2-radius,hy+cell/2-radius,2*radius,2*radius);
            }
        }

        internal Point HerShift(int cell)
        {
            if (World.Together) return Shift(World.S.Her,World.PreviousHer,cell);
            if (World.HerMotion<=0 || DiveWorld.Distance(World.PreviousHer,World.S.Her)!=1) return Point.Empty;
            int pixels=(int)Math.Round(cell*(World.HerMotion-World.LifeFraction)/World.HerSpan);
            return new Point((DiveWorld.X(World.PreviousHer)-DiveWorld.X(World.S.Her))*pixels,
                (DiveWorld.Y(World.PreviousHer)-DiveWorld.Y(World.S.Her))*pixels);
        }

        // Resample each visible block once at the chosen zoom. Panning then
        // copies whole pixels and a tile edit drops only intersecting blocks.
        private const int BlockSide=5;
        private sealed class TileScale
        {
            internal int Cell;
            internal readonly Dictionary<int,Bitmap> Blocks=new Dictionary<int,Bitmap>();
        }
        private readonly TileScale playScale=new TileScale(), houseScale=new TileScale();
        private readonly List<int> expired=new List<int>();

        private void ClearScale(Region changed)
        {
            ClearBlocks(playScale.Blocks,changed);
            ClearBlocks(houseScale.Blocks,changed);
        }

        private void ClearBlocks(Dictionary<int,Bitmap> scaledBlocks,Region changed)
        {
            expired.Clear();
            foreach (var block in scaledBlocks)
            {
                int start=block.Key%10000;
                if (changed==null || changed.IsVisible(DiveWorld.X(start)*Unit-1,DiveWorld.Y(start)*Unit-1,
                    BlockSide*Unit+2,BlockSide*Unit+2)) expired.Add(block.Key);
            }
            foreach (int key in expired) { scaledBlocks[key].Dispose(); scaledBlocks.Remove(key); }
        }

        private void DrawLayer(Graphics g,Bitmap layer,Rectangle bounds,Rectangle visible,int cell,bool compact)
        {
            if (cell==Unit || cell>128)
            {
                g.DrawImage(layer,new Rectangle(visible.X*cell,visible.Y*cell,visible.Width*cell,visible.Height*cell),
                    new Rectangle((visible.X-bounds.X)*Unit,(visible.Y-bounds.Y)*Unit,visible.Width*Unit,visible.Height*Unit),GraphicsUnit.Pixel);
                return;
            }
            // The panel and the game can show the same floor at different zooms.
            TileScale scale=compact ? houseScale : playScale;
            var scaledBlocks=scale.Blocks;
            if (cell!=scale.Cell) { ClearBlocks(scaledBlocks,null); scale.Cell=cell; }
            visible.Offset(-bounds.X,-bounds.Y);
            if (layer==ground)
            {
                // Retain one extra block so reversing near a boundary is cheap.
                expired.Clear();
                Rectangle keep=Rectangle.Inflate(visible,BlockSide,BlockSide);
                foreach (var pair in scaledBlocks)
                {
                    int start=pair.Key%10000;
                    if (!keep.IntersectsWith(new Rectangle(DiveWorld.X(start),DiveWorld.Y(start),BlockSide,BlockSide)))
                        expired.Add(pair.Key);
                }
                foreach (int key in expired) { scaledBlocks[key].Dispose(); scaledBlocks.Remove(key); }
            }
            for (int j=visible.Top/BlockSide*BlockSide;j<visible.Bottom;j+=BlockSide)
                for (int i=visible.Left/BlockSide*BlockSide;i<visible.Right;i+=BlockSide)
                {
                    int key=(layer==ground ? 0 : 10000)+j*100+i;
                    Bitmap block;
                    if (!scaledBlocks.TryGetValue(key,out block))
                    {
                        int w=Math.Min(bounds.Width-i,BlockSide),h=Math.Min(bounds.Height-j,BlockSide);
                        block=new Bitmap(w*cell,h*cell,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics paint=Graphics.FromImage(block))
                        {
                            paint.CompositingMode=CompositingMode.SourceCopy;
                            paint.PixelOffsetMode=PixelOffsetMode.Half;
                            paint.InterpolationMode=cell>Unit ? InterpolationMode.NearestNeighbor :
                                cell<40 ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear;
                            paint.DrawImage(layer,new Rectangle(Point.Empty,block.Size),new Rectangle(i*Unit,j*Unit,w*Unit,h*Unit),GraphicsUnit.Pixel);
                        }
                        scaledBlocks.Add(key,block);
                    }
                    g.DrawImageUnscaled(block,(bounds.X+i)*cell,(bounds.Y+j)*cell);
                }
        }

        internal void Scene(Graphics g, Point origin, int cell, int tick, bool compact, bool building=false)
        {
            Cache(compact ? DiveWorld.Z(World.S.Her) : World.Level);
            Rectangle bounds = DiveWorld.Bounds(floor);
            GraphicsState state = g.Save();
            g.TranslateTransform(origin.X, origin.Y);
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            RectangleF clip = g.VisibleClipBounds;
            Rectangle visible = Rectangle.Intersect(bounds,Rectangle.FromLTRB(
                (int)Math.Floor(clip.Left/cell)-1,(int)Math.Floor(clip.Top/cell)-1,
                (int)Math.Ceiling(clip.Right/cell)+1,(int)Math.Ceiling(clip.Bottom/cell)+1));
            if (!visible.IsEmpty)
                DrawLayer(g,ground,bounds,visible,cell,compact);
            if (!building && wallFaces!=null && !visible.IsEmpty) ShowWalls(g,bounds,visible,cell,compact);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (floor==3) Reflections(g,visible,cell,tick);
            else PondGlints(g,visible,cell,tick);
            if (floor==3 && (building || cell<64)) TownSigns(g,visible,cell);
            DrawLights(g,visible,cell);
            if (floor==0) PastureGates(g,visible,cell,compact);
            if (!building) Weather(g,visible,cell,tick);
            Actors(g, cell, tick, compact);
            if (floor==3 && !compact && !building && World.FishingDock>=0) FishingLine(g,cell,tick);
            if (floor==3) BridgeFront(g,bounds,cell);
            if (floor == 3 || floor == 0)
            {
                if ((!compact || Opened) && floor==World.Level) Foreground(g,bounds,World.S.Player,cell);
                if (floor==DiveWorld.Z(World.S.Her)) Foreground(g,bounds,World.S.Her,cell);
            }
            g.Restore(state);
        }

        internal Rectangle RoomView(bool compact=false)
        {
            int focus=compact ? World.S.Her : World.S.Player;
            int z=DiveWorld.Z(focus);
            Rectangle view = z == 0 ? new Rectangle(13,10,15,9) :
                new Rectangle(DiveWorld.X(focus), DiveWorld.Y(focus), 1, 1);
            foreach (var piece in World.S.Pieces)
            {
                if (DiveWorld.Z(piece.Key) != z) continue;
                string kind = piece.Value;
                if (kind == "canopy" || kind == "tree" || kind == "stone" || kind.StartsWith("spent-")) continue;
                view = Rectangle.Union(view, new Rectangle(new Point(DiveWorld.X(piece.Key), DiveWorld.Y(piece.Key)), World.Foot(kind,World.Turn(piece.Key))));
            }
            foreach (int edge in World.S.Edges.Keys)
                if (DiveWorld.Z(edge/2)==z) view=Rectangle.Union(view,new Rectangle(DiveWorld.X(edge/2),DiveWorld.Y(edge/2),1,1));
            foreach (int at in World.S.Floors.Keys)
                if (DiveWorld.Z(at) == z) view = Rectangle.Union(view, new Rectangle(DiveWorld.X(at), DiveWorld.Y(at), 1, 1));
            if (z==0)
                foreach (var animal in World.Life.Animals)
                    view=Rectangle.Union(view,new Rectangle(DiveWorld.X(animal.At),DiveWorld.Y(animal.At),1,1));
            if (z==DiveWorld.Z(World.S.Her)) view = Rectangle.Union(view, new Rectangle(DiveWorld.X(World.S.Her), DiveWorld.Y(World.S.Her), 1, 1));
            view.Inflate(1,1);
            return Rectangle.Intersect(view, DiveWorld.Bounds(z));
        }

        internal void Compact(Graphics g, Size size, float zoom, ref PointF offset, bool follow)
        {
            if (!Opened) AdvanceHouse(houseClock.ElapsedMilliseconds);
            int z=DiveWorld.Z(World.S.Her);
            if (Opened && World.Level!=z)
            {
                // Keep a separate terrain cache when both windows show different maps.
                if (homeView==null) homeView=new DiveSession(World,walking);
                homeView.PaintCompact(g,size,zoom,ref offset,follow,z);
                return;
            }
            PaintCompact(g,size,zoom,ref offset,follow,z);
        }

        // A household decision still takes one second. Only advance the
        // animation between decisions, and skip time spent off screen.
        internal void AdvanceHouse(long milliseconds)
        {
            if (idleAt<0) idleAt=milliseconds-1000;
            long elapsed=milliseconds-idleAt;
            if (elapsed>=1000)
            {
                while (houseFrame<10) { World.AnimateLife(); houseFrame++; }
                elapsed=elapsed>=2000 ? 0 : elapsed-1000;
                idleAt=milliseconds-elapsed;
                houseFrame=0;
                long now=DiveWorld.Now;
                try { World.PollSave(); }
                catch (Exception error) { Brain.Log("Neoni House",-1,error.ToString()); }
                World.Grow(now);
                if (!World.Life.Follow)
                {
                    World.LifeStep();
                    if (World.Dirty && now-lastHouseSave>=15)
                    {
                        lastHouseSave=now;
                        try { World.QueueSave(); }
                        catch (Exception error) { Brain.Log("Neoni House",-1,error.ToString()); }
                    }
                }
            }
            while (houseFrame<elapsed/100) { World.AnimateLife(); houseFrame++; }
            World.LifeFraction=(elapsed%100)/100f;
        }

        private void PaintCompact(Graphics g,Size size,float zoom,ref PointF offset,bool follow,int z)
        {
            Rectangle view=z<=2 ? RoomView(true) : DiveWorld.Bounds(z);
            int cell = Math.Max(1, (int)(zoom * Math.Min(size.Width / (float)view.Width, size.Height / (float)view.Height)));
            int w = view.Width * cell, h = view.Height * cell;
            if (follow)
            {
                Point step=HerShift(cell);
                offset = new PointF(size.Width/2 - (DiveWorld.X(World.S.Her)-view.X)*cell - cell/2 - step.X,
                    size.Height/2 - (DiveWorld.Y(World.S.Her)-view.Y)*cell - cell/2 - step.Y);
            }
            else
                offset = new PointF(w < size.Width ? (size.Width - w) / 2 : Math.Max(size.Width - w, Math.Min(0, offset.X)),
                    h < size.Height ? (size.Height - h) / 2 : Math.Max(size.Height - h, Math.Min(0, offset.Y)));
            Scene(g, new Point((int)offset.X - view.X * cell, (int)offset.Y - view.Y * cell), cell, Environment.TickCount/32, true);
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private static void TextAt(Graphics g, string text, Color color, int x, int y, int w, int h, int size = 15, bool center = true)
            {
                DiveSession.Label(g, text, color, x, y, w, h, size, center);
            }

            private static void PanelAt(Graphics g, Color color, int x, int y, int w, int h)
            {
                DiveSession.Box(g, color, x, y, w, h);
            }

            protected override void PaintBody(Graphics g)
            {
                int w = Body.Width, h = Body.Height;
                if (atlas!=null) { PaintMap(g,w,h); return; }
                int cell = ViewZoom;
                origin = new Point((w - cell) / 2 - DiveWorld.X(s.Player) * cell, (h + TopBar - BottomBar - cell) / 2 - DiveWorld.Y(s.Player) * cell);
                Point shift = session.Shift(s.Player, world.Previous, cell);
                origin.Offset(-shift.X, -shift.Y);
                Rectangle room = !building && (world.Level == 1 || world.Level == 2) ?
                    session.RoomView() : DiveWorld.Bounds(world.Level);
                int inner = h - TopBar - BottomBar;
                // Include more of the tall north-side frontage above the
                // traveller. Hit testing and build previews use this same origin.
                if (world.Level==3) origin.Y+=Math.Min(inner/12,cell*2/3);
                origin.X = room.Width * cell < w ? (w - room.Width * cell) / 2 - room.Left * cell :
                    Math.Max(w - room.Right * cell, Math.Min(-room.Left * cell, origin.X));
                origin.Y = room.Height * cell < inner ? TopBar + (inner - room.Height * cell) / 2 - room.Top * cell :
                    Math.Max(h - BottomBar - room.Bottom * cell, Math.Min(TopBar - room.Top * cell, origin.Y));
                session.Scene(g, origin, cell, tick, false, building);
                HarvestHint(g,cell);
                DrawGather(g,cell);
                if (building)
                {
                    using (Pen grid = new Pen(Color.FromArgb(78, Neon.White)))
                    {
                        for (int x = origin.X % cell; x < w; x += cell) g.DrawLine(grid, x, 0, x, h);
                        for (int y = origin.Y % cell; y < h; y += cell) g.DrawLine(grid, 0, y, w, y);
                    }
                    BuildPreview(g,cell);
                }
                PanelAt(g, Neon.Band, 0, 0, w, TopBar);
                PanelAt(g, Neon.Rule, 0, TopBar - 2, w, 2);
                TextAt(g, world.RegionName, Neon.Cyan, 18, 0, 175, TopBar, 19, false);
                for (int i = 0; i < 10; i++) PanelAt(g, i < s.Health ? Neon.Rose : Neon.Hover, 200 + i * 12, 19, 9, 14);
                TextAt(g, s.Health + "/10", Neon.White, 324, 0, 50, TopBar);
                TextAt(g, s.Coins + " coins", Neon.Amber, 382, 0, 80, TopBar);
                if (w >= 1144 || (w>=840 && w<965)) TextAt(g, s.Meals + (s.Meals == 1 ? " meal   Q" : " meals   Q"), Neon.White, 464, 0, 110, TopBar);
                if (w >= 1060)
                {
                    PanelAt(g, Neon.Deep, w - 480, 9, 88, 34);
                    TextAt(g, "J   Town", Neon.Cyan, w - 480, 9, 88, 34);
                }
                if (w > 1300) TextAt(g, "R   Return to bed", Neon.SheetDim, 580, 0, 140, TopBar);
                if (w >= 965)
                {
                    int mapButton=w-(w>=1060 ? 566 : 472);
                    PanelAt(g,Neon.Deep,mapButton,9,80,34);
                    TextAt(g,"M   Map",Neon.Cyan,mapButton,9,80,34);
                    PanelAt(g, Neon.Deep, w - 386, 9, 118, 34);
                    TextAt(g, "K   Materials", Neon.Cyan, w - 386, 9, 118, 34);
                }
                PanelAt(g, Neon.Deep, w - 262, 9, 72, 34);
                TextAt(g, "I   Bag", Neon.Cyan, w - 262, 9, 72, 34);
                PanelAt(g, building ? Neon.Rule : Neon.Deep, w - 184, 9, 91, 34);
                PanelAt(g, Neon.Deep, w - 87, 9, 76, 34);
                TextAt(g, "B   Build", Neon.Cyan, w - 184, 9, 91, 34);
                TextAt(g, "H   Help", Neon.Cyan, w - 87, 9, 76, 34);
                int y0 = h - BottomBar;
                PanelAt(g, Neon.Band, 0, y0, w, BottomBar);
                PanelAt(g, Neon.Rule, 0, y0, w, 2);
                if (!building && !Busy)
                    for(int i=0;i<4;i++)
                    {
                        int left=12+48*i;
                        PanelAt(g,s.Relic==i ? Neon.Cyan : Neon.Rule,left,y0+11,46,54);
                        PanelAt(g,Neon.Ground,left+2,y0+13,42,50);
                        session.RelicIcon(g,i,new Rectangle(left+11,y0+14,26,47));
                        if (!world.HasRelic(i)) PanelAt(g,Color.FromArgb(177,Neon.Ground),left+2,y0+13,42,50);
                        TextAt(g,(i+1).ToString(),world.HasRelic(i) ? Neon.White : Neon.SheetDim,left+2,y0+12,13,16,13);
                    }
                if (building) Palette(g, y0, w);
                else
                {
                    TextAt(g, "Wood  " + s.Timber + "      Stone  " + s.Stone + "      Ore  " + s.Ore + "      Boards  " + s.Boards +
                        "      Iron  " + s.Bars + "      Seeds  " + s.Seeds + "      " + DiveWorld.Food[s.Crop] + "  " + world.Count(s.Crop), Neon.White, 210, y0 + 4, w - 220, 32, w<900 ? 14 : 16);
                    int near = world.Nearby();
                    string hint = near == 0 ? (world.Cave ? "Space   "+DiveWorld.Relics[s.Relic] : "WASD   Walk      Wheel   Zoom      Z   Close / wide") : "F   " + world.Hint(near);
                    if (world.FishingDock>=0) hint=world.RodHint;
                    if (world.InWater(s.Player) && world.Seated==0) hint=near==0 ? "Swimming    WASD to swim or climb out" : "Swimming    "+hint;
                    string regrowth = RegrowthHint();
                    if (gathering != 0) hint = "Working    •    Move or Esc to cancel";
                    else if (regrowth.Length > 0) hint = near == 0 ? regrowth : hint + "     " + regrowth;
                    if (DiveWorld.Distance(s.Player, s.Her) == 1) hint += "        Hold E   Talk to " + Brain.HerName;
                    TextAt(g, hint, Neon.Cyan, 210, y0 + 34, w - 220, 32, w<900 ? 14 : 16);
                }
                LifeBar(g);
                if (adopting>=0 && !Busy)
                {
                    int p=PointAt(buildCursor);
                    if (p>0)
                    {
                        int x=origin.X+DiveWorld.X(p)*cell,y=origin.Y+DiveWorld.Y(p)*cell;
                        session.AnimalPreview(g,adopting,world.NextCoat(adopting),x,y,cell);
                        using (Pen line=new Pen(world.Pasture(adopting,p) ? Neon.Cyan : Neon.Rose,3)) g.DrawRectangle(line,x,y,cell,cell);
                    }
                }
                if (Busy) Overlay(g, w, h);
                string note = saveFailed ? "Save failed   /   Keep this window open and check disk access" : owner.diveMic == this ? "Listening    •    Release E to send" :
                    tick < messageUntil && world.Job < 0 && counter == 0 && !Busy ? world.Message : "";
                if (!string.IsNullOrEmpty(note))
                {
                    PanelAt(g, Neon.Ground, w / 2 - 290, y0 - 48, 580, 36);
                    TextAt(g, note, saveFailed ? Neon.Rose : Neon.Amber, w / 2 - 284, y0 - 48, 568, 36, 16);
                }
            }

            private static readonly string[] TownTools = {"Move","Cottage","Fence","Craft","Smithy","Produce","Café","Bench","Lamp","Remove"};
            private string[] BuildTools { get { return world.Level==3 ? TownTools : HomeTools; } }
            private static readonly string[] HomeTools = {"Move","Wall","Door","Window","Exterior","Floor","Pool","Pond","Counter","Tops"};
            private static readonly string[] SurfaceTools={"Monitor","Biscuits","Sink","Plant","Coffee","Books","Desk","Chair"};
            private bool SurfaceBar { get { return world.Level!=3 && selection>=9 && selection<9+SurfaceTools.Length; } }
            private int ToolBottom { get { return TopBar+(SurfaceBar ? 64 : 32); } }
            private int ToolWidth { get { return Math.Min(100,(Body.Width-24)/BuildTools.Length); } }

            private void BuildPreview(Graphics g,int cell)
            {
                hovered=PointAt(buildCursor);
                string kind=BuildKind;
                if (hovered>0 && buildCursor.Y>=ToolBottom)
                {
                    if (MovingAnimal!=null)
                    {
                        int x=origin.X+DiveWorld.X(hovered)*cell,y=origin.Y+DiveWorld.Y(hovered)*cell;
                        session.AnimalPreview(g,MovingAnimal.Type,MovingAnimal.Coat,x,y,cell);
                        using (Pen line=new Pen(world.Pasture(MovingAnimal.Type,hovered) ? Neon.Cyan : Neon.Rose,3))
                            g.DrawRectangle(line,x,y,cell,cell);
                    }
                    else if (DiveWorld.EdgeTool(kind))
                    {
                        if (wallStart==0)
                        {
                            wallEdges.Clear();
                            wallEdges.Add(DiveWorld.Edge(hovered,Neighbour(hovered)));
                        }
                        bool lift=wallStart!=0 && erasing;
                        int units=world.WallCost(wallEdges,lift);
                        using (Pen line=new Pen(lift ? Neon.Amber : units>s.Boards ? Neon.Rose : Neon.Cyan,6))
                        {
                            line.StartCap=line.EndCap=LineCap.Round;
                            foreach (int edge in wallEdges)
                            {
                                int x=origin.X+DiveWorld.X(edge/2)*cell,y=origin.Y+DiveWorld.Y(edge/2)*cell;
                                bool vertical=(edge&1)!=0;
                                g.DrawLine(line,x,y,x+(vertical ? 0 : cell),y+(vertical ? cell : 0));
                            }
                        }
                        if (wallStart!=0)
                        {
                            PanelAt(g,Neon.Deep,12,TopBar+35,250,29);
                            string cost=lift ? "+"+(-units)+" boards" : units+" / "+s.Boards+" boards";
                            TextAt(g,wallEdges.Count+" edges    "+cost,units>s.Boards ? Neon.Rose : Neon.White,12,TopBar+35,250,29,14);
                        }
                    }
                    else if (DiveWorld.TopItem(kind) || moving==0 && kind=="move" && s.Tops.ContainsKey(hovered) && !ModifierKeys.HasFlag(Keys.Shift))
                    {
                        Rectangle tile=new Rectangle(origin.X+DiveWorld.X(hovered)*cell,origin.Y+DiveWorld.Y(hovered)*cell,cell,cell);
                        bool fits=kind=="move" || world.FitsTop(hovered,kind,moving);
                        if (kind!="move" && fits) session.DrawTop(g,kind,tile,turns,hovered);
                        using (Pen edge=new Pen(fits ? Neon.Cyan : Neon.Rose,3)) g.DrawRectangle(edge,tile);
                    }
                    else if (moving==0 && DiveWorld.AreaTool(kind))
                    {
                        bool lift=areaStart!=0 && erasing;
                        var plan=world.PlanArea(areaStart==0 ? hovered : areaStart,hovered,kind,turns,lift);
                        Rectangle b=plan.Bounds;
                        Color ink=plan.Error!=null ? Neon.Rose : lift ? Neon.Amber : Neon.Cyan;
                        foreach (int p in plan.Tiles)
                        {
                            Rectangle box=new Rectangle(origin.X+DiveWorld.X(p)*cell,origin.Y+DiveWorld.Y(p)*cell,cell,cell);
                            if (!lift && plan.Error==null && DiveWorld.Basin(kind))
                                session.WaterTile(g,kind,p,box,0,plan.Tiles);
                            if (!lift && plan.Error==null && kind==DiveWorld.Soil)
                                session.DrawPiece(g,kind,box);
                            if (!lift && plan.Error==null && kind==DiveWorld.CounterTile)
                                session.RoomPiece(g,p,kind,box,plan.Turn);
                            PanelAt(g,Color.FromArgb(64,ink),box.X,box.Y,cell,cell);
                        }
                        using (Pen line=new Pen(ink,3))
                            g.DrawRectangle(line,origin.X+b.X*cell,origin.Y+b.Y*cell,b.Width*cell,b.Height*cell);
                        if (areaStart!=0)
                        {
                            string cost=plan.Cost<0 ? "+"+(-plan.Cost) : plan.Cost+" / "+s.Boards;
                            PanelAt(g,Neon.Deep,12,TopBar+35,396,30);
                            TextAt(g,b.Width+" × "+b.Height+"      "+(plan.Error ?? cost+" boards"),ink,12,TopBar+35,396,30,15);
                        }
                    }
                    else
                    {
                        int at=hovered;
                        bool grab=moving==0 && kind=="move" && world.Movable(world.At(at));
                        if (grab) at=world.At(at);
                        string shape=world.TownShape(grab ? world.Kind(at) : kind,grab ? at : moving);
                        Size size=world.Foot(shape,grab ? world.Turn(at) : turns);
                        Rectangle box=new Rectangle(origin.X+DiveWorld.X(at)*cell,origin.Y+DiveWorld.Y(at)*cell,size.Width*cell,size.Height*cell);
                        bool show=!grab && kind!="move" && kind!="remove" && !DiveWorld.FloorTile(kind);
                        bool fits=show ? world.CanFit(at,kind,turns,moving) : world.Level!=3 || grab || Array.IndexOf(DiveWorld.TownKit,world.Kind(at))>=0;
                        if (DiveSession.StreetArt(world.Level,shape) && show && fits && session.StreetProp(g,at,shape,box,turns))
                            PanelAt(g,Color.FromArgb(50,Neon.Cyan),box.X,box.Y,box.Width,box.Height);
                        else if (world.Level==3 && show && !(kind.StartsWith("neoni-") || kind=="fueled-smithy"))
                        {
                            int facade=shape==DiveWorld.Cottage ? 6 : shape=="home" ? 5 : Array.IndexOf(DiveWorld.Buildings,shape);
                            if (fits && facade>=0) session.PreviewFront(g,facade,box,cell);
                            else if (fits) session.OrientedPiece(g,shape,box,turns);
                            PanelAt(g,Color.FromArgb(65,fits ? Neon.Cyan : Neon.Rose),box.X,box.Y,box.Width,box.Height);
                            if (facade>=0)
                                PanelAt(g,fits ? Neon.Cyan : Neon.Rose,box.X+size.Width/2*cell,box.Bottom,cell,5);
                        }
                        else if (show && fits && DiveWorld.Basin(kind)) session.WaterTile(g,kind,at,box,moving);
                        else if (show && fits && (kind=="work-table" || kind.StartsWith("neoni-")) && !kind.StartsWith("neoni-grow-bed-"))
                            session.RoomPiece(g,at,kind,box,turns,moving);
                        else if (show && fits) session.OrientedPiece(g,kind,box,turns);
                        using (Pen outline=new Pen(fits ? Neon.Cyan : Neon.Rose,3)) g.DrawRectangle(outline,box);
                    }
                }
                for (int i=0;i<BuildTools.Length;i++)
                {
                    int x=12+i*ToolWidth;
                    bool active=selection==i || i==9 && SurfaceBar;
                    PanelAt(g,active ? Neon.Hover : Neon.Deep,x,TopBar,ToolWidth-1,31);
                    TextAt(g,((i+1)%10)+"  "+BuildTools[i],active ? Neon.Cyan : Neon.White,x,TopBar,ToolWidth-1,31,14);
                }
                if (!SurfaceBar) return;
                for (int i=0;i<SurfaceTools.Length;i++)
                {
                    int x=12+i*ToolWidth;
                    PanelAt(g,selection==i+9 ? Neon.Hover : Neon.Deep,x,TopBar+32,ToolWidth-1,31);
                    TextAt(g,SurfaceTools[i],selection==i+9 ? Neon.Cyan : Neon.White,x,TopBar+32,ToolWidth-1,31,14);
                }
            }

            private void Palette(Graphics g, int y, int width)
            {
                for (int i = -4; i <= 4; i++)
                {
                    int slot = (selection + ActiveKit.Length + i) % ActiveKit.Length;
                    string kind = ActiveKit[slot];
                    int x = 12 + (i + 4) * 54;
                    PanelAt(g, i == 0 ? Neon.Cyan : Neon.Hover, x, y + 12, 50, 50);
                    PanelAt(g, Neon.Ground, x + 2, y + 14, 46, 46);
                    int angle=i==0 ? turns : 0;
                    if (DiveSession.StreetArt(world.Level,kind) && session.StreetIcon(g,kind,new Rectangle(x+3,y+15,44,44),angle)) continue;
                    Size size = world.Foot(kind,angle);
                    int n = 44 / Math.Max(size.Width, size.Height);
                    session.OrientedPiece(g,kind,new Rectangle(x+25-size.Width*n/2,y+37-size.Height*n/2,size.Width*n,size.Height*n),angle);
                }
                string selected = BuildKind;
                string title=MovingAnimal!=null ? "Moving   "+DiveWorld.Breeds[MovingAnimal.Type] : moving!=0 ? "Moving   "+selected.Replace("neoni-","").Replace('-',' ') :
                    selected=="move" && world.Level==3 ? "Move    •    Click a building or item" :
                    selected=="move" ? "Move    •    Shift-click to carry items too" : world.BuildLabel(selected);
                TextAt(g,title,Neon.Cyan,506,y+8,width-516,28,15,false);
                string help=MovingAnimal!=null ? "Click grass to place    Esc cancel" : moving!=0 ? "Click to place    R rotate    Esc cancel" :
                    DiveWorld.TopItem(selected) ? "Click a surface    R rotate    Right lift" :
                    DiveWorld.EdgeTool(selected) ? "Drag around corners    Right drag to lift" :
                    DiveWorld.AreaTool(selected) ? "Drag to build    Right drag to lift" : "Wheel pick    R rotate    Right lift";
                TextAt(g,help,Neon.White,506,y+35,width-516,26,14,false);
            }

            private void Overlay(Graphics g, int w, int h)
            {
                PanelAt(g, Color.FromArgb(160, Neon.Ground), 0, 0, w, h);
                GraphicsState state = g.Save();
                g.TranslateTransform(w / 2, h / 2);
                PanelAt(g, Neon.Rule, -322, -182, 644, 364);
                PanelAt(g, Neon.Band, -320, -180, 640, 360);
                if (household) Household(g);
                else if (choosing) Wardrobe(g);
                else if (counter != 0) Counter(g);
                else if (basket) Basket(g);
                else if (guide)
                {
                    TextAt(g, "Lantern Lane    /    Field guide", Neon.Cyan, -290, -164, 580, 34, 23, false);
                    string[] lines = {
                        "WASD or arrows to walk and swim. V changes your look. B then 0 for tops.",
                        "Hold E to talk. C asks her to follow or go home. P opens pets and farm.",
                        "Tap F once to gather. Moving cancels. A crafted tool saves one swing.",
                        "Drag beds in Build. I picks a crop. Stand on a square and press F to tend it.",
                        "Use the fridge to share fresh food or meals. Cook your crop at the stove.",
                        "M opens the map. K shows materials. Z switches between close and wide.",
                        "B builds. 1 moves. R rotates. In town, 2 builds a cottage and 3 a fence.",
                        "Use the down stairs for the smithy and the up stairs for the upper room.",
                        "J shows town projects and requests. F at a plot builds or invites a resident.",
                        "1–4 gear. Space fights in caves. Press F to cast and reel at a dock.",
                        "Q eats a meal. Rest at any house bed to set your return point. R goes home.",
                        "G stores and T takes. Shift moves a stack. Esc leaves. Click to return."
                    };
                    for (int i = 0; i < lines.Length; i++) TextAt(g, lines[i], i == lines.Length - 1 ? Neon.Amber : Neon.White, -290, -120 + i * 23, 580, 25, 15, false);
                }
                else if (journal || world.Shop >= 0) TownPanel(g);
                else Workpiece(g);
                g.Restore(state);
            }

            private void Basket(Graphics g)
            {
                bool home = world.AtFridge;
                TextAt(g, home ? "Household fridge" : "Harvest bag", Neon.White, -288, -167, 310, 38, 24, false);
                TextAt(g, home ? "Bag   /   Fridge" : s.Seeds + " seeds   •   " + s.Meals + " meals", Neon.Cyan, 64, -163, 220, 30, 16);
                for (int i = 0; i < DiveWorld.Food.Length; i++)
                {
                    int x = -290 + i % 5 * 116, y = -111 + i / 5 * 88;
                    PanelAt(g, i == food ? Neon.Rule : Neon.Field, x, y, 110, 82);
                    session.Ingredient(g, i, new Rectangle(x + 35, y + 1, 40, 40));
                    TextAt(g, DiveWorld.Food[i], Neon.White, x, y + 39, 110, 20);
                    TextAt(g, world.Count(i) + (home ? "   /   " + stock[i] : ""), Neon.Amber, x, y + 58, 110, 20);
                }
                string note = food == DiveWorld.Meal ? "Eat a meal with Q to restore five health." :
                    "Plant, cook or sell    •    " + DiveWorld.Food[food] + "     /     " + DiveWorld.Dishes[food];
                TextAt(g, tick < messageUntil ? world.Message : note, Neon.White, -300, 68, 600, 34);
                if (home)
                {
                    PanelAt(g, Neon.Deep, -290, 111, 193, 43);
                    TextAt(g, "G   Store one", Neon.Cyan, -290, 111, 193, 43);
                    PanelAt(g, Neon.Deep, -89, 111, 193, 43);
                    TextAt(g, "T   Take one", Neon.Cyan, -89, 111, 193, 43);
                }
                else TextAt(g, "Stand by the kitchen fridge to share food.", Neon.SheetDim, -290, 111, 384, 43, 15, false);
                PanelAt(g, Neon.Deep, 112, 111, 172, 43);
                TextAt(g, "Enter   Done", Neon.Cyan, 112, 111, 172, 43);
            }

            private void ChangeFeature(int row, int by)
            {
                feature = row;
                if (row == 0) { look = (look + 4 + by) % 4; return; }
                look = 3;
                int n = DiveTraveller.Options[row - 1].Length;
                outfit[row - 1] = (outfit[row - 1] + n + by) % n;
            }

            private void Wardrobe(Graphics g)
            {
                TextAt(g, "Your traveller", Neon.White, -293, -160, 238, 36, 25);
                PanelAt(g, Neon.Field, -286, -112, 224, 174);
                int face = new[] { 2, 1, 0, 3 }[tick / 55 % 4];
                session.Actor(g, look, face, tick / 5 % 4, -174, 53, 158, outfit);
                TextAt(g, "Arrows to change   •   V to revisit", Neon.Cyan, -301, 66, 254, 31, 14);
                PanelAt(g, Neon.Deep, -286, 106, 224, 47);
                TextAt(g, "Enter    •    Join her", Neon.Cyan, -286, 106, 224, 47, 18);
                for (int row = 0; row < 10; row++)
                {
                    int y = -150 + row * 30;
                    string value = row == 0 ? DiveWorld.Looks[look].Replace('-', ' ') :
                        look == 3 ? DiveTraveller.Options[row - 1][outfit[row - 1]] : "customise";
                    PanelAt(g, feature == row ? Neon.Rule : Neon.Field, -32, y, 328, 28);
                    TextAt(g, DiveTraveller.Labels[row], Neon.White, -22, y, 98, 28, 15, false);
                    TextAt(g, "‹", Neon.Cyan, 84, y, 26, 26, 21);
                    TextAt(g, value, feature == row ? Neon.White : Neon.Cyan, 110, y, 151, 28);
                    TextAt(g, "›", Neon.Cyan, 262, y, 26, 26, 21);
                }
            }

            private void Workpiece(Graphics g)
            {
                DivePlan plan = world.Active;
                int job = plan.Motion == "Slice" ? 0 : plan.Motion == "Hammer" ? 1 : 2;
                TextAt(g, plan.Title, Neon.Cyan, -280, -164, 560, 36, 25);
                TextAt(g, (stirring ? "Stir" : plan.Motion) + "   •   " + progress + " of 3     /     " + plan.Result, Neon.White, -250, -128, 500, 28, 17);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (stirring) { Stir(g); return; }
                if (plan.Motion == "Fit") { Assemble(g); return; }
                PanelAt(g, Neon.Ground, -235, -48, 470, 110);
                int crop = Array.IndexOf(DiveWorld.Food, plan.Id);
                if (job == 0 && crop > 0)
                    foreach (int center in new[] { -104, 96, -8 }) session.Ingredient(g, crop, new Rectangle(center - 47, -40, 94, 94));
                else session.Sprite(g, 8 + job, new Rectangle(-200, -114, 400, 228));
                for (int i = 0; i < progress; i++)
                {
                    int cut = i == 0 ? -104 : 96;
                    if (job == 1) DiveSession.Oval(g, Neon.Ground, cut - 16, -9, 32, 25);
                    else PanelAt(g, Neon.Ground, cut - 4, -22, 8, 61);
                }
                int at = target * 4 - 200;
                PanelAt(g, Color.FromArgb(90, Neon.Cyan), at - Tolerance * 4, -43, Tolerance * 8, 96);
                PanelAt(g, Neon.Cyan, at - 2, -43, 4, 96);
                int tool = flash > 0 ? at : Needle * 4 - 200;
                int drop = flash > 0 ? 40 : 0;
                if (plan.Motion == "Chop") Hatchet(g, tool, drop);
                else session.Sprite(g, 12 + job, new Rectangle(tool - 48, -95 + drop, 96, 96));
                TextAt(g, "Click the cyan mark or press Space as the tool crosses it.", Neon.White, -300, 80, 600, 35, 17);
                TextAt(g, "Esc    Cancel and keep the materials", Neon.Cyan, -270, 124, 540, 24);
            }
        }
    }
}
