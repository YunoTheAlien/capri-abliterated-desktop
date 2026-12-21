using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession : IDisposable
    {
        internal readonly DiveWorld World;
        private readonly Func<Bitmap> walking;
        internal Func<bool> StockCompanion;
        private static readonly string[] PartySheets={"walk-player-wolf","walk-player-cat","walk-player-dragon","walk-capri"};
        private readonly Dictionary<string, Bitmap> pictures = new Dictionary<string, Bitmap>();
        private readonly HashSet<string> missing = new HashSet<string>();
        internal Companion.DiveWindow Window;
        internal Func<string, Bitmap> FoodPicture;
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
            World = world;
            walking = sheet;
        }

        internal void Open(Companion owner)
        {
            if (!Opened)
            {
                Window = new Companion.DiveWindow(owner, this);
                Window.FormClosed += delegate {
                    World.Shop = World.Job = -1;
                    World.Active = null;
                    Window = null;
                    idleAt=-1;
                    ReleasePlayMaps();
                };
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
            foreach (var saved in parked.Values) saved.Dispose();
            parked.Clear();
            StopPreparingMap();
            if (terrain!=null) terrain.Dispose();
            if (ground != null) ground.Dispose();
            if (lampGlow!=null) lampGlow.Dispose();
            if (paperGlow!=null) paperGlow.Dispose();
            if (shadowFrame!=null) shadowFrame.Dispose();
            if (wallFaces!=null) wallFaces.Dispose();
            if (homeView!=null) homeView.Dispose();
            foreach (Bitmap pet in pets) if (pet!=null) pet.Dispose();
            ClearHerd();
            ClearCrowns();
            foreach (Bitmap part in floorParts.Values) part.Dispose();
            floorParts.Clear();
            ClearPonds();
            foreach (Bitmap picture in pictures.Values) picture.Dispose();
            foreach (var patch in cliffSnow) patch.Value.Dispose();
            foreach (Bitmap icon in workshopPictures) if (icon!=null) icon.Dispose();
            pictures.Clear();
        }

        // The border repeats these sheets hundreds of times. Prepare their
        // alpha once, after the same PNG conversion as the other artwork.
        // Keep straight colour channels for snow masks and tinted sprites.
        private static readonly HashSet<string> borderSheets=new HashSet<string> {
            "grass","scree","crowns","boughs","groves","verge","woodland","wilds","crag"
        };

        private static Bitmap ReadSheet(string art,string key)
        {
            using (var data=new MemoryStream(ModWeb.Read(art,key=="house-dishes" ? "dishes.png" : "dive-"+key+".png")))
            using (Image loaded=Image.FromStream(data))
            {
                Bitmap source=new Bitmap(loaded);
                if (key.StartsWith("walk-",StringComparison.Ordinal) && source.Height>source.Width)
                {
                    // Suppress faint background haze between poses when sampling the
                    // transparent sheet. Keep soft contours and the full source on disk.
                    using (source)
                    using (var ink=new System.Drawing.Imaging.ImageAttributes())
                    {
                        var alpha=new System.Drawing.Imaging.ColorMatrix();
                        alpha.Matrix33=1.25f;
                        alpha.Matrix43=-.25f;
                        ink.SetColorMatrix(alpha);
                        var cache=new Bitmap(512,512*source.Height/source.Width);
                        try
                        {
                            using (var g=Graphics.FromImage(cache))
                            {
                                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                                g.DrawImage(source,new Rectangle(0,0,cache.Width,cache.Height),0,0,source.Width,source.Height,GraphicsUnit.Pixel,ink);
                            }
                            return cache;
                        }
                        catch { cache.Dispose(); throw; }
                    }
                }
                if (key.StartsWith("walk-",StringComparison.Ordinal) && source.Width>512)
                {
                    // Cache one compact atlas per person. Keep the high-resolution source on disk.
                    using (source) return new Bitmap(source,512,512);
                }
                // Filter the fine paper and fabric patterns once. Sampling the
                // full atlas at walking scale makes the moving patterns shimmer.
                if (key=="gatherings" || key=="wall-decor" || key=="tabletop" || key=="kitchen-tops")
                {
                    using (source)
                    {
                        int divisor=key=="kitchen-tops" ? 2 : key=="tabletop" ? 3 : 4;
                        Size expected=key=="kitchen-tops" ? new Size(1024,1536) :
                            key=="tabletop" ? new Size(1254,1254) : new Size(1536,1024);
                        if (source.Size!=expected)
                            throw new InvalidOperationException("Unexpected sheet size for "+key);
                        var cache=new Bitmap(source.Width/divisor,source.Height/divisor,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        try
                        {
                            using (var g=Graphics.FromImage(cache))
                            {
                                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                                g.DrawImage(source,0,0,cache.Width,cache.Height);
                            }
                            return cache;
                        }
                        catch { cache.Dispose(); throw; }
                    }
                }
                if (!borderSheets.Contains(key)) return source;
                using (source)
                {
                    var sheet=new Bitmap(source.Width,source.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    try
                    {
                        using (var brush=Graphics.FromImage(sheet)) brush.DrawImageUnscaled(source,0,0);
                        return sheet;
                    }
                    catch { sheet.Dispose(); throw; }
                }
            }
        }

        // Prepare only the common town sheets on first entry. Each decoder
        // owns its image until the join. The game thread owns the cache.
        private void PrepareTownArt()
        {
            long lap=Mark();
            var keys=new List<string>(borderSheets);
            keys.AddRange(new[] { "banks","crossings","valley","rooftops","orchard","trades","waterworks" });
            keys.RemoveAll(key=>pictures.ContainsKey(key) || missing.Contains(key));
            var sheets=new Bitmap[keys.Count];
            var errors=new Exception[keys.Count];
            string art=World.Art;
            var options=new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism=4 };
            System.Threading.Tasks.Parallel.For(0,keys.Count,options,i=>
            {
                try { sheets[i]=ReadSheet(art,keys[i]); }
                catch (Exception error) { errors[i]=error; }
            });
            for (int i=0;i<keys.Count;i++)
                if (errors[i]==null) pictures.Add(keys[i],sheets[i]);
                else MissingSheet(keys[i],errors[i]);
            Took(StageSheets,lap);
        }

        private Task<DiveSession> preparing;
        private int preparingLevel;

        // The worker owns all decoded sheets and drawing surfaces until the
        // game thread takes them. Never give it a Form, a live bitmap or a save path.
        internal void PrepareDestination()
        {
            int level=World.Level==3 ? 0 : 3;
            if (preparing!=null || floor==level || parked.ContainsKey(level)) return;
            try
            {
                DiveWorld copy=World.RenderCopy();
                preparingLevel=level;
                preparing=Task.Run(delegate {
                    var renderer=new DiveSession(copy,delegate { return null; });
                    try
                    {
                        Rectangle bounds=DiveWorld.Bounds(level);
                        renderer.Cache(level,bounds,bounds);
                        return renderer;
                    }
                    catch { renderer.Dispose(); throw; }
                });
            }
            catch (Exception error) { Brain.Log("Neoni Dive",-1,error.Message); }
        }

        internal bool LoadingDoor(int at)
        {
            int destination;
            return preparing!=null && !preparing.IsCompleted && World.S.Travel.TryGetValue(at,out destination) &&
                DiveWorld.Z(destination)==preparingLevel;
        }

        internal void FinishPreparation()
        {
            if (preparing!=null && preparing.IsCompleted) TakePreparedMap(preparingLevel);
        }

        // Keep only the companion's current view when the game window closes.
        // The compact panel can still use the shared texture catalogue.
        private void ReleasePicture(string key)
        {
            Bitmap picture;
            if (pictures.TryGetValue(key,out picture)) { pictures.Remove(key); picture.Dispose(); }
        }

        internal void ReleasePlayMaps()
        {
            StopPreparingMap();
            foreach (string key in PartySheets) ReleasePicture(key);
            for (int i=0;i<DiveWorld.NamesInTown.Length;i++)
            {
                ReleaseCard(i);
                ReleasePicture(WalkKey(i));
                ReleasePicture(WalkKey(i)+"-first");
                if (worn[i]!=null) { ReleasePicture(worn[i]); worn[i]=null; }
            }
            if (homeView!=null) { homeView.Dispose(); homeView=null; }
            int keep=DiveWorld.Z(World.S.Her);
            if (floor!=keep) SwitchMap(keep);
            foreach (var map in parked.Values) map.Dispose();
            parked.Clear();
            recentRoom=-1;
            ClearBlocks(playScale.Blocks,null);
            if (keep!=0) homeTrees.Clear();
            if (keep!=3)
            {
                townTrees.Clear();
                foreach (var patch in cliffSnow) patch.Value.Dispose();
                cliffSnow.Clear();
            }
        }

        private void StopPreparingMap()
        {
            if (preparing==null) return;
            preparing.ContinueWith(task=>{
                if (task.IsFaulted) Brain.Log("Neoni Dive",-1,task.Exception.GetBaseException().Message);
                else if (!task.IsCanceled) task.Result.Dispose();
            },TaskScheduler.Default);
            preparing=null;
        }

        private void TakePreparedMap(int level)
        {
            if (preparing==null || preparingLevel!=level) return;
            var job=preparing;
            preparing=null;
            if (job.IsFaulted)
            {
                Brain.Log("Neoni Dive",-1,job.Exception.GetBaseException().Message);
                return;
            }
            using (var prepared=job.GetAwaiter().GetResult())
            {
                foreach (var pair in prepared.pictures)
                {
                    if (pictures.ContainsKey(pair.Key)) pair.Value.Dispose();
                    else pictures.Add(pair.Key,pair.Value);
                }
                prepared.pictures.Clear();
                if (level==3)
                {
                    townTrees.AddRange(prepared.townTrees);
                    cliffSnow.AddRange(prepared.cliffSnow);
                    prepared.cliffSnow.Clear();
                }
                else homeTrees.AddRange(prepared.homeTrees);
                parked.Add(level,prepared.DetachMap());
            }
        }

        private void MissingSheet(string key,Exception error)
        {
            missing.Add(key);
            Brain.Log("Neoni Dive", -1, key + "   " + error.Message);
        }

        private Bitmap Picture(string key)
        {
            Bitmap found;
            if (pictures.TryGetValue(key, out found)) return found;
            if (missing.Contains(key)) return null;
            try
            {
                long lap=Mark();
                pictures.Add(key, found=ReadSheet(World.Art,key));
                Took(StageSheets,lap);
                return found;
            }
            catch (Exception error)
            {
                MissingSheet(key,error);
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

        // The grass atlas repeats on its world grid. Scale one period with
        // the original per-tile sampling, then copy it at native resolution.
        private void GrassBase(Graphics g,Rectangle bounds)
        {
            Bitmap grass=KyotoGround(0);
            if (grass!=null)
            {
                using (var brush=new TextureBrush(grass,WrapMode.Tile))
                {
                    brush.TranslateTransform(-bounds.X*Unit,-bounds.Y*Unit);
                    g.FillRectangle(brush,0,0,bounds.Width*Unit,bounds.Height*Unit);
                }
                return;
            }
            if (Picture("grass")==null) return;
            int span=World.Layout["grass"][2];
            int w=Math.Min(span,bounds.Width),h=Math.Min(span,bounds.Height);
            using (var patch=new Bitmap(w*Unit,h*Unit,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var brush=Graphics.FromImage(patch))
                {
                    brush.PixelOffsetMode=g.PixelOffsetMode;
                    brush.InterpolationMode=g.InterpolationMode;
                    for (int y=0;y<h;y++)
                        for (int x=0;x<w;x++)
                            Ground(brush,DiveWorld.Cell(floor,bounds.X+x,bounds.Y+y),x*Unit,y*Unit,true);
                }
                for (int y=0;y<bounds.Height;y+=h)
                    for (int x=0;x<bounds.Width;x+=w)
                        g.DrawImageUnscaled(patch,x*Unit,y*Unit);
            }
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
            Bitmap sheet = index==1 ? SnowSheet("field") : Picture("field");
            if (sheet == null) return;
            int x = index % 4, y = index / 4;
            g.DrawImage(sheet, box, Rectangle.FromLTRB(SheetX[x], SheetY[y], SheetX[x + 1], SheetY[y + 1]), GraphicsUnit.Pixel);
        }

        internal void DrawPiece(Graphics g, string kind, Rectangle box)
        {
            if (kind=="neoni-books-and-mug" && TablePicture(g,kind,box,0)) return;
            if (kind=="open-oak-door" && Detail(g,14,box)) return;
            if (kind=="neoni-dining-set" && DiningGroup(g,box,0,false)) return;
            if (KyotoPiece(g,kind,box,0,0,0,0)) return;
            if (DiveWorld.Hanging(kind)) { DrawHanging(g,kind,box); return; }
            if (CafeFitting(g,kind,box,0,0,0)) return;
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
            if (kind=="picket" || kind==DiveWorld.DeckRail)
            {
                GraphicsState save=g.Save();
                g.TranslateTransform(box.X,box.Y);
                g.ScaleTransform(box.Width/64f,box.Height/64f);
                if (kind==DiveWorld.DeckRail)
                {
                    RailSpan(g,4,50,false);
                    RailPost(g,4,50);
                    RailPost(g,60,50);
                }
                else Picket(g,0,0,false);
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

        private int Depth(KeyValuePair<int,string> piece)
        {
            string kind = piece.Value;
            if (kind == "site") kind = DiveWorld.Buildings[Array.IndexOf(World.S.Lots,piece.Key)];
            return (DiveWorld.Y(piece.Key)+World.Foot(kind,World.Turn(piece.Key)).Height)*100 + DiveWorld.X(piece.Key);
        }

        // The terrain is immutable while the view stays on this floor. Track
        // each editable layer independently so moving a piece repaints both
        // footprints, including connected neighbours and projecting artwork.
        private Bitmap terrain;
        private struct Stamp
        {
            internal string State;
            internal Rectangle Area;
        }
        private Dictionary<int,Stamp> stamps=new Dictionary<int,Stamp>();
        private int resourcesDrawn=-1, seasonDrawn=-1;

        private Rectangle ArtBounds(int at,string kind,Rectangle b)
        {
            int x=(DiveWorld.X(at)-b.X)*Unit, y=(DiveWorld.Y(at)-b.Y)*Unit;
            if (kind=="cherry") return new Rectangle(x-2*Unit,y-3*Unit,6*Unit,6*Unit);
            if (DiveWorld.Tree(kind) || kind==DiveWorld.TreeWall) return new Rectangle(x-Unit-20,y-3*Unit,3*Unit+40,5*Unit);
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

        private void ChangedTiles(Rectangle bounds,Region dirty,int season)
        {
            var next=new Dictionary<int,Stamp>();
            gardenWater.Clear();
            foreach (var piece in World.S.Pieces)
            {
                int at=piece.Key;
                string kind=piece.Value;
                if (DiveWorld.Z(at)!=floor || kind=="canopy" || kind=="pond" || kind==DiveWorld.Ridge) continue;
                if (kind==DiveWorld.PondTile && World.WaterMask(at,kind)!=0) gardenWater.Add(at);
                string state=kind;
                if (season==3 && (kind=="mouth" || kind=="stone" || kind=="home" || kind==DiveWorld.Cottage || kind==DiveWorld.TeaTable ||
                    kind==DiveWorld.Coop || kind==DiveWorld.Byre || kind=="neoni-henhouse-closed" ||
                    kind=="mill" || kind=="well" || kind=="arbour" || kind=="cart" ||
                    kind==DiveWorld.Greenhouse || kind==DiveWorld.TownBoard || Array.IndexOf(World.S.Lots,at)>=0))
                    state+="/snow";
                if (season>=0 && (kind=="cherry" || kind=="apple" || kind=="roses"))
                    state+="/"+season;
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
            foreach (var item in World.S.Hangings)
                if (DiveWorld.Z(item.Key)==floor)
                    Track(next,dirty,1000000+item.Key,item.Value,CellArea(item.Key,bounds));
            foreach (var top in World.S.Tops)
                if (DiveWorld.Z(top.Key)==floor)
                    Track(next,dirty,800000+top.Key,top.Value.Kind+top.Value.Turn,CellArea(top.Key,bounds));
            if (floor==0)
                foreach (int at in FlowerSpots)
                    if (FlowerSpot(at,season))
                        Track(next,dirty,-10000-at,"flower/"+season,CellArea(at,bounds));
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
            int span=kind=="cherry" ? Unit*2 : Unit;
            if ((floor==0 || floor==3 || kind=="tree") && StreetProp(g,at,kind,new Rectangle(x,y,span,span),0)) return;
            if (kind=="apple") { RiversidePiece(g,Array.IndexOf(DiveWorld.Landmarks,kind),x,y); return; }
            if (!kind.StartsWith("neoni-grow-bed-")) { DrawPiece(g,kind,new Rectangle(x,y,Unit,Unit)); return; }
            Bitmap bed=Picture(DiveWorld.Soil);
            Rectangle square=new Rectangle(x,y,Unit,Unit);
            Bitmap soil=KyotoGround(4);
            if (soil!=null) g.DrawImage(soil,square,new Rectangle((DiveWorld.X(at)&3)*Unit,(DiveWorld.Y(at)&3)*Unit,Unit,Unit),GraphicsUnit.Pixel);
            else if (bed!=null) g.DrawImage(bed,square,new Rectangle(41,43,168,168),GraphicsUnit.Pixel);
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

        // Schedule seasonal crowns by the same blocks as DrawLayer. Normal
        // movement, light changes and harvesting never queue a forest redraw.
        private HashSet<int> seasonalBlocks=new HashSet<int>();

        private void QueueTrees(Rectangle box)
        {
            const int span=Unit*BlockSide;
            for (int j=Math.Max(0,box.Top)/span;j*span<Math.Min(ground.Height,box.Bottom);j++)
                for (int i=Math.Max(0,box.Left)/span;i*span<Math.Min(ground.Width,box.Right);i++)
                    seasonalBlocks.Add(j*100+i);
        }

        // Keep the two sides of the main route and one recent interior.
        // Large zoom blocks belong to the active view only. A parked floor
        // remembers its own revisions, pending season work and water glints.
        private sealed class MapLayers : IDisposable
        {
            internal Bitmap Terrain, Ground, Walls;
            internal int Revision, Resources, Season;
            internal Dictionary<int,Stamp> Tiles;
            internal HashSet<int> Pending, Water;
            public void Dispose()
            {
                Terrain.Dispose();
                Ground.Dispose();
                if (Walls!=null) Walls.Dispose();
            }
        }

        private readonly Dictionary<int,MapLayers> parked=new Dictionary<int,MapLayers>();
        private int recentRoom=-1;

        private MapLayers DetachMap()
        {
            var map=new MapLayers {
                Terrain=terrain, Ground=ground, Walls=wallFaces, Tiles=stamps,
                Revision=drawn, Resources=resourcesDrawn, Season=seasonDrawn,
                Pending=seasonalBlocks, Water=new HashSet<int>(gardenWater)
            };
            terrain=ground=wallFaces=null;
            return map;
        }

        private void SwitchMap(int level)
        {
            ClearScale(null);
            if (ground!=null && drawn>=0)
            {
                if (floor!=0 && floor!=3)
                {
                    MapLayers previous;
                    if (recentRoom!=level && parked.TryGetValue(recentRoom,out previous))
                    {
                        parked.Remove(recentRoom);
                        previous.Dispose();
                    }
                    recentRoom=floor;
                }
                parked.Add(floor,DetachMap());
            }
            ClearPonds();
            floor=level;
            MapLayers saved;
            if (parked.TryGetValue(level,out saved))
            {
                parked.Remove(level);
                terrain=saved.Terrain; ground=saved.Ground; wallFaces=saved.Walls;
                stamps=saved.Tiles; seasonalBlocks=saved.Pending;
                gardenWater.UnionWith(saved.Water);
                drawn=saved.Revision; resourcesDrawn=saved.Resources; seasonDrawn=saved.Season;
            }
            else
            {
                drawn=resourcesDrawn=seasonDrawn=-1;
                stamps=new Dictionary<int,Stamp>();
                seasonalBlocks=new HashSet<int>();
            }
        }

        // Clock ticks each stage of this session's last cold map build took, written
        // by the thread building it. A stage inside another is taken out of the outer.
        internal const int StageSheets=0,StageBase=1,StageCave=2,StageRoom=3,StageMeadow=4,StageScatter=5,
            StageStreets=6,StageRiver=7,StagePiers=8,StagePool=9,StageWoods=10,StageCliffs=11,StagePaths=12,
            StageCopy=13,StageList=14,StageTiles=15,StageWalls=16,StageCount=17;
        internal readonly long[] BuildTicks=new long[StageCount];
        private bool timing;
        private long counted;

        private long Mark()
        {
            return timing ? System.Diagnostics.Stopwatch.GetTimestamp()-counted : 0;
        }

        // Add the time since a mark to its stage. Return the mark for the next one.
        private long Took(int stage,long from)
        {
            if (!timing) return 0;
            long now=System.Diagnostics.Stopwatch.GetTimestamp(),ticks=now-counted-from;
            BuildTicks[stage]+=ticks;
            counted+=ticks;
            return now-counted;
        }

        private void Cache(int level,Rectangle bounds,Rectangle visible)
        {
            if (level!=floor)
            {
                TakePreparedMap(level);
                SwitchMap(level);
            }
            bool entering=ground==null || drawn<0;
            int season=level==0 || level==3 ? World.GrowingSeason : -1;
            bool edit=entering || drawn!=World.Revision || resourcesDrawn!=World.ResourceRevision || seasonDrawn!=season;
            Rectangle pending=Rectangle.Empty;
            if (entering) seasonalBlocks.Clear();
            else if (season>=0 && seasonDrawn!=season) RefreshWoods(bounds);
            if (seasonalBlocks.Count!=0 && !visible.IsEmpty)
            {
                visible.Offset(-bounds.X,-bounds.Y);
                const int span=Unit*BlockSide;
                for (int j=visible.Top/BlockSide;j*BlockSide<visible.Bottom;j++)
                    for (int i=visible.Left/BlockSide;i*BlockSide<visible.Right;i++)
                        if (seasonalBlocks.Remove(j*100+i))
                        {
                            var block=new Rectangle(i*span,j*span,span,span);
                            pending=pending.IsEmpty ? block : Rectangle.Union(pending,block);
                        }
            }
            if (!edit && pending.IsEmpty) return;
            if (entering)
            {
                Array.Clear(BuildTicks,0,StageCount);
                counted=0;
                timing=true;
                long lap=Mark();
                if (terrain==null)
                {
                    if (level==3) PrepareTownArt();
                    terrain=new Bitmap(bounds.Width*Unit,bounds.Height*Unit,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (Graphics g=Graphics.FromImage(terrain))
                    {
                        g.Clear(Neon.Ground);
                        g.PixelOffsetMode=PixelOffsetMode.Half;
                        g.InterpolationMode=InterpolationMode.Bilinear;
                        if (level==0 || level==3) GrassBase(g,bounds);
                        else if (!CaveView)
                        {
                            for (int y=bounds.Top;y<bounds.Bottom;y++)
                                for (int x=bounds.Left;x<bounds.Right;x++)
                                    Ground(g,DiveWorld.Cell(floor,x,y),(x-bounds.Left)*Unit,(y-bounds.Top)*Unit,true);
                        }
                        Took(StageBase,lap);
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        if (CaveView) Cavern(g,bounds);
                        else Landscape(g,bounds);
                    }
                }
                lap=Mark();
                ground=(Bitmap)terrain.Clone();
                Took(StageCopy,lap);
            }
            using (var dirty=new Region())
            {
                dirty.MakeEmpty();
                long lap=Mark();
                if (edit) ChangedTiles(bounds,dirty,season);
                Took(StageList,lap);
                if (entering) dirty.Union(new Rectangle(Point.Empty,ground.Size));
                else if (!pending.IsEmpty) dirty.Union(pending);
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
                        if (BuildFloor) RaiseWalls(bounds,dirty);
                        lap=Mark();
                        DrawTiles(g,bounds,dirty);
                        Took(StageTiles,lap);
                    }
                }
            }
            resourcesDrawn=World.ResourceRevision;
            seasonDrawn=season;
            drawn=World.Revision;
            timing=false;
        }

        private void DrawTiles(Graphics g,Rectangle bounds,Region dirty)
        {
            if (floor==3 && World.GrowingSeason==3)
                foreach (var patch in cliffSnow)
                    if (dirty.IsVisible(patch.Key)) g.DrawImageUnscaled(patch.Value,patch.Key.Location);
            if (floor==0 || floor==3) DrawWoods(g,bounds,dirty);
            foreach (var tile in World.S.Floors)
            {
                if (DiveWorld.Z(tile.Key)!=floor) continue;
                int x=(DiveWorld.X(tile.Key)-bounds.X)*Unit, y=(DiveWorld.Y(tile.Key)-bounds.Y)*Unit;
                if (g.IsVisible(x,y,Unit,Unit)) Ground(g,tile.Key,x,y);
            }
            if (BuildFloor) ApartmentFloor(g,bounds);
            if (floor>=7) RoomShell(g,bounds);
            if (floor==0) GardenWalls(g,bounds);
            if (floor==0) GardenFlowers(g,bounds,dirty);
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
                if (piece.Value==DiveWorld.TreeWall) RootStrip(g,piece.Key,bounds);
                pieces.Add(piece);
            }
            // Lay thresholds over all doorstep paving, regardless of the order in the save.
            if (floor==3)
                foreach (var piece in pieces)
                    if (piece.Value=="picket" || piece.Value=="lantern")
                        GateSills(g,piece.Key,(DiveWorld.X(piece.Key)-bounds.X)*Unit,(DiveWorld.Y(piece.Key)-bounds.Y)*Unit);
            // Back to front by last occupied row. Render the contents with
            // their support so a nearer row also occludes the tabletop.
            if (BuildFloor || floor==3) pieces.Sort((a,b) => Depth(a).CompareTo(Depth(b)));
            foreach (var piece in pieces)
            {
                string kind = piece.Value;
                int x = (DiveWorld.X(piece.Key) - bounds.Left) * Unit, y = (DiveWorld.Y(piece.Key) - bounds.Top) * Unit;
                if (CaveView) { DrawCavePiece(g,kind,x,y); continue; }
                if (DiveWorld.Resource(kind)) { DrawResource(g,piece.Key,bounds); continue; }
                int turn=World.Turn(piece.Key);
                Size size = World.Foot(kind,turn);
                if (kind=="exit" || kind=="lane")
                {
                    // The shop wall already has jambs. In the garden frame
                    // the path with timber uprights and leave its centre open.
                    if (!Flagstones(g,x,y-3,Unit,42))
                        for (int i=0;i<3;i++) Stone(g,x+1,y+i*12,Unit-2,11,145-i*7);
                    if (kind=="lane")
                    {
                        Bitmap posts=Picture("crossings");
                        if (posts!=null) { Post(g,posts,x-3,y-15); Post(g,posts,x+Unit+3,y-15); }
                    }
                    continue;
                }
                if (StreetArt(floor,kind) && StreetProp(g,piece.Key,kind,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),turn)) continue;
                int landmark = Array.IndexOf(DiveWorld.Landmarks,kind);
                if (landmark >= 0) { RiversidePiece(g,landmark,x,y); continue; }
                if (floor<=2 && (kind=="up" || kind=="down"))
                {
                    Rectangle steps=new Rectangle(x,y,Unit,Unit);
                    if (!Detail(g,kind=="up" ? 12 : 13,steps)) HouseStairs(g,steps,kind=="up");
                    continue;
                }
                if (floor>=7 && kind=="wall" && DiveWorld.Perimeter(piece.Key)) continue;
                if ((floor==1 || floor==2) && kind=="open-oak-door" && !World.S.Floors.ContainsKey(piece.Key+100))
                {
                    var threshold=g.Save();
                    g.SetClip(new Rectangle(x,y,Unit,Unit),CombineMode.Intersect);
                    DrawPiece(g,kind,new Rectangle(x,y-Unit/2+8,Unit,Unit));
                    g.Restore(threshold);
                    continue;
                }
                if (BuildFloor && kind=="wall")
                {
                    SolidWall(g,piece.Key,x,y);
                    continue;
                }
                if (DiveWorld.Basin(kind))
                {
                    WaterTile(g,kind,piece.Key,new Rectangle(x,y,Unit,Unit),0);
                    continue;
                }
                if ((BuildFloor || (floor==3 && Array.IndexOf(DiveWorld.TownKit,kind)>=0)) && RoomFitting(kind))
                {
                    RoomPiece(g,piece.Key,kind,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),turn);
                    if (World.S.Tops.Count!=0)
                        for(int dy=0;dy<size.Height;dy++)
                            for(int dx=0;dx<size.Width;dx++)
                            {
                                int support=piece.Key+100*dy+dx;
                                DiveTop top;
                                if (World.S.Tops.TryGetValue(support,out top) && World.At(support)==piece.Key)
                                    DrawTop(g,top.Kind,new Rectangle(x+dx*Unit,y+dy*Unit,Unit,Unit),top.Turn,support);
                            }
                    continue;
                }
                if (kind == DiveWorld.Cottage)
                {
                    Shopfront(g,6,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),piece.Key);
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
                if (kind == "keeper") continue; // Live shopkeeper or order sign in DrawResidents.
                if (kind == "wall" || kind == "cavern") kind = Wall(piece.Key);
                int site = Array.IndexOf(World.S.Lots, piece.Key);
                if (site >= 0 || kind == "home")
                {
                    if (site >= 0) size = World.Foot(DiveWorld.Buildings[site]);
                    Shopfront(g, site < 0 ? 5 : site, new Rectangle(x, y, size.Width * Unit, size.Height * Unit));
                }
                else if (kind == "mouth")
                {
                    // Centre the opening on the travel square, behind the lamp and clear of the path.
                    int mid=x+Unit/2, sill=y+Unit;
                    const int width=DoorHeight*5/2;
                    // Keep the recess with the movable doorway. The town's
                    // cached rock face must survive moving it elsewhere.
                    if (World.RockEdge(piece.Key-100))
                    {
                        // Bed the posts in the cliff toe. The landing still
                        // spans the travel square, including after a move.
                        sill-=Unit*3/4;
                        Shine(g,mid,sill-Unit/2,Color.FromArgb(245,18,14,11),Unit*3/2);
                        EdgePatch(g,2,mid-Unit,sill+2,112);
                        EdgePatch(g,0,mid+Unit-4,sill+8,92);
                        if (!Flagstones(g,mid-36,sill-4,72,53))
                            for (int step=0;step<3;step++) Stone(g,mid-29,sill+step*15,58,13,116+step*5);
                    }
                    Shine(g,mid,sill-14,Color.FromArgb(155,26,19,12),width/2);
                    Bitmap gate=SnowSheet("adit");
                    if (gate==null) Formation(g,14,mid,sill,91,89);
                    else
                    {
                        // Match the houses from the underside of the beam to the last sleeper.
                        // The stone cap and the feet of the posts sit outside that measurement.
                        var face=new Rectangle(mid-width/2,sill-Opening-DoorHeight,width,Opening+DoorHeight+6);
                        DoorScale(g,gate,new Rectangle(0,0,gate.Width,gate.Height),
                            gate.Height*400/1024,gate.Height*958/1024,6,face);
                    }
                }
                else OrientedPiece(g,kind,new Rectangle(x,y,size.Width*Unit,size.Height*Unit),turn);
            }
            if ((floor == 0 && !World.S.Modular) || floor == 2) Windows(g,bounds);
            if (BuildFloor) Railings(g,bounds);
            if (BuildFloor && floor!=0)
            {
                GraphicsState rails=g.Save();
                if (floor>=7) g.ExcludeClip(new Rectangle(0,0,ground.Width,2*Unit+10));
                ApartmentWalls(g,bounds);
                g.Restore(rails);
            }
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

        // Pass through the relaxed pose as the feet meet between strides.
        private int WalkPose(bool companion)
        {
            double left=World.StepLeft, span=World.StepSpan;
            if (companion)
            {
                if (World.Together && World.PreviousHer==World.S.Her) return 0;
                if (!World.Together) { left=World.HerMotion; span=World.HerSpan; }
            }
            if (left<=span*.15 || left>span*.85) return 0;
            return companion ? World.HerWalk : World.Walk;
        }

        internal void Actor(Graphics g, int look, int face, int phase, int x, int y, int height, bool seated=false)
        {
            if (look < 0) return;
            int pose=seated ? 3 : phase==3 ? 0 : phase;
            int preset=DiveWorld.Preset(look);
            if (!DrawFrame(g,PartySheets[preset],face,pose,x,y,height) && preset!=0)
                DrawFrame(g,PartySheets[0],face,pose,x,y,height);
        }

        internal Point Shift(int current, int previous, int cell)
        {
            if (World.StepLeft <= 0 || DiveWorld.Distance(current, previous) != 1) return Point.Empty;
            int pixels = (int)Math.Round(cell * World.StepLeft / World.StepSpan);
            return new Point((DiveWorld.X(previous) - DiveWorld.X(current)) * pixels,
                (DiveWorld.Y(previous) - DiveWorld.Y(current)) * pixels);
        }

        // Offset from the centre of a standing traveller's tile. In profile
        // the near hand hangs at the belt, not at the leading edge of the face.
        // Measured from the centred feet of the upright and extended-arm frames.
        internal static Point GripOffset(int facing,int cell,bool reaching)
        {
            int side=facing>=2 ? -1 : 1;
            int dx=(facing&1)==0 ? 12 : reaching ? 21 : 2;
            int dy=reaching ? (facing==2 ? 54 : 52) : 42;
            return new Point(side*cell*dx/64,-cell*dy/64);
        }

        // Common tool coordinates: shaft on x=0, wrapped grip on y=0, tip up.
        private static readonly int[] Shafts={225,577,955,1322,190,575,932,1322};
        private static readonly int[] ToolWidths={170,208,200,194,270,298,226,170};
        internal void HandTool(Graphics g,int index,float x,float y,float angle,float length,int side)
        {
            Bitmap sheet=Picture("hand-tools");
            if (sheet==null) return;
            int width=ToolWidths[index];
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.RotateTransform(angle);
            float scale=length/386f;
            g.ScaleTransform(side*scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(sheet,new Rectangle(-width/2,-400,width,488),
                new Rectangle(Shafts[index]-width/2,index<4 ? 9 : 521,width,488),GraphicsUnit.Pixel);
            g.Restore(state);
        }

        private void CastLine(Graphics g,int cell,int tick,int grip,int hand,int dir,float angle,int fx,int fy,int water,bool hooked)
        {
            float length=cell*1.18f;
            int tip=grip+(int)(Math.Sin(angle*Math.PI/180)*length);
            int top=hand-(int)(Math.Cos(angle*Math.PI/180)*length);
            HandTool(g,7,grip,hand,angle,length,dir);
            using (var line=new Pen(Color.FromArgb(202,Color.Ivory),Math.Max(1,cell/44f)))
            {
                g.DrawBezier(line,tip,top,fx,top,fx,water,fx,fy);
                int r=Math.Max(3,(hooked ? 12+tick%14 : 9+tick%6)*cell/Unit);
                g.DrawEllipse(line,fx-r,fy-r/2,2*r,r);
            }
            int half=Math.Max(2,cell*6/Unit);
            Oval(g,Color.Ivory,fx-half,fy-half*3/2,2*half,2*half-1);
            Oval(g,Color.OrangeRed,fx-half+1,fy-half*5/3,2*half-2,half+1);
        }

        private void FishingLine(Graphics g,int cell,int tick)
        {
            int p=World.S.Player, x=DiveWorld.X(p)*cell+cell/2, y=DiveWorld.Y(p)*cell;
            int dock=World.FishingSpot, dir=DiveWorld.CastDirection(dock);
            if (World.CastTicks>0)
            {
                Point step=Shift(p,World.Previous,cell);
                x+=step.X;
                int fx=(DiveWorld.X(dock)+1)*cell+dir*cell*8/5;
                int fy=y+cell*2/3+(int)(Math.Sin(tick*.24)*3);
                y+=step.Y;
                Point offset=GripOffset(World.S.Facing,cell,true);
                int grip=x+offset.X,hand=y+cell+offset.Y;
                float cast=Math.Min(1,(World.CastTicks+World.LifeFraction)/9f);
                float angle=dir*(World.Hooked ? 22 : -20+70*cast);
                CastLine(g,cell,tick,grip,hand,dir,angle,fx,fy,y,World.Hooked);
                if (World.Hooked) Label(g,"!",Color.Gold,fx-16,fy-55,32,40,30);
            }
            if (World.StepLeft>0 || (World.CastTicks>0 && !World.Hooked)) return;
            x+=dir*15;
            Box(g,Color.FromArgb(208,24,28,24),x-47,y-42,94,26);
            Label(g,World.RodHint,World.Hooked ? Color.Gold : Color.White,x-47,y-42,94,26,17);
        }

        private static readonly Color[] Magic={Color.Aqua,Color.Violet,Color.Orange,Color.SpringGreen};

        internal void RelicIcon(Graphics g,int index,Rectangle box)
        {
            HandTool(g,index,box.X+box.Width/2,box.Y+box.Height*.82f,0,box.Height*.8f,1);
        }

        // A carry pose has a socket even if no prop is supplied. Actors
        // retain their own outfit, colours and walking legs. The upper
        // body stays in the reaching frame while the feet change stride.
        internal enum Hold { Free, Single, Both }
        private void CarryBody(Graphics g,int actor,int x,int y,int cell,int face,int frame)
        {
            if (actor<PartySheets.Length) DrawFrame(g,PartySheets[actor],face,frame,x,y,cell*3/2);
            else DrawPerson(g,actor-PartySheets.Length,face,frame,x,y,cell*3/2);
        }

        private void CarryPart(Graphics g,int prop,Point grip,int cell,int face,int phase)
        {
            if (prop<0) return;
            int side=face>=2 ? -1 : 1;
            int x=grip.X,y=grip.Y;
            int sway=phase==1 ? 4 : phase==2 ? -4 : 0;
            if (prop<8)
            {
                int tilt=prop==7 ? 14 : prop>=4 ? ((face&1)==0 ? 28 : 12) : face==2 ? 48 : 28;
                HandTool(g,prop,x,y,side*(tilt+sway),cell*(prop==7 ? 1.14f : prop>=4 ? .78f : .9f),side);
                return;
            }
            int width=cell*3/5;
            if (prop==8)
            {
                Bitmap plate=Picture("gatherings");
                if (plate==null) return;
                FestivalPiece(g,plate,Tray,x,y-cell/18,width);
                FestivalPiece(g,plate,JadeCup,x-cell/10,y-cell/7,cell/6);
                FestivalPiece(g,plate,RedCup,x+cell/10,y-cell/7,cell/6);
            }
            else if (prop==9) StreetIcon(g,"neoni-parcel",new Rectangle(x-width/2,y-width*4/5,width,width),0);
            else if (prop==10)
            {
                Bitmap dishes=Picture("house-dishes");
                if (dishes!=null && dishes.Width>=1232 && dishes.Height>=112)
                    g.DrawImage(dishes,new Rectangle(x-width/2,y-width/2,width,width*3/5),
                        new Rectangle(1120,0,112,112),GraphicsUnit.Pixel);
                else CarryPart(g,8,grip,cell,face,phase);
            }
        }

        internal static Point CarryGrip(int x,int y,int cell,int face,int phase,Hold pose)
        {
            Point grip=GripOffset(face,cell,true);
            if (pose==Hold.Both && (face&1)==0) grip.X=0;
            return new Point(x+grip.X,y+grip.Y+(phase==0 ? 0 : cell/42));
        }

        private void Carry(Graphics g,int actor,int x,int y,int cell,int face,int phase,Hold pose,int prop=-1)
        {
            if (pose==Hold.Free) { CarryBody(g,actor,x,y,cell,face,phase); return; }
            Point grip=CarryGrip(x,y,cell,face,phase,pose);
            if (face==0) CarryPart(g,prop,grip,cell,face,phase);
            int waist=y-cell*5/8,top=y-2*cell;
            var legs=g.Save();
            g.SetClip(Rectangle.FromLTRB(x-cell,waist,x+cell,y+1),CombineMode.Intersect);
            CarryBody(g,actor,x,y,cell,face,phase);
            g.Restore(legs);
            int sections=pose==Hold.Both && (face&1)==0 ? 2 : 1;
            for(int half=0;half<sections;half++)
            {
                var state=g.Save();
                int left=half==0 ? x-cell : x;
                int right=x+cell;
                int shoulder=y-cell*17/16;
                if (half==0)
                {
                    g.SetClip(Rectangle.FromLTRB(left,top,right,waist),CombineMode.Intersect);
                    if (sections==2) g.ExcludeClip(Rectangle.FromLTRB(x,shoulder,right,waist));
                }
                else g.SetClip(Rectangle.FromLTRB(left,shoulder,right,waist),CombineMode.Intersect);
                int arm=(face&1)!=0 ? 2 : sections==2 && face==0 ? 2-half : half+1;
                CarryBody(g,actor,x,y+(phase==0 ? 0 : cell/42),cell,face,arm);
                g.Restore(state);
            }
            if (face!=0) CarryPart(g,prop,grip,cell,face,phase);
        }

        // Combat shares the same registered hands and feet across the three
        // presets, Capri and the outfit sheets. Time is local to the attacker.
        private static float Ease(float t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        private void Attack(Graphics g,int actor,int x,int y,int cell,int face,int weapon,float t,int target)
        {
            bool magic=(weapon&1)!=0;
            float load=Ease(t/.28f),cut=Ease((t-.25f)/.34f),recover=Ease((t-.64f)/.36f);
            float reach=cut-recover;
            int side=face>=2 ? -1 : 1;
            int dx=face==1 ? 1 : face==3 ? -1 : 0,dy=face==0 ? -1 : face==2 ? 1 : 0;
            int travel=(int)(cell*(.16f*reach-.045f*(load-cut)));
            x+=dx*travel;
            y+=dy*travel+(int)(cell*.035f*(load-cut));
            bool extended=t>=.26f && t<.84f;
            int pose=extended ? ((face&1)==0 ? 1 : 2) : 0;
            Point hand=GripOffset(face,cell,extended);
            float gx=x+hand.X,gy=y+hand.Y;
            float ready=face==0 ? 24 : face==2 ? 32 : -side*42;
            float wind=face==0 || face==2 ? side : -side;
            float arc=magic ? 62*(load-cut) : 62*load-116*cut+54*recover;
            float angle=face*90+ready*(1-load+recover)+wind*arc;
            float size=cell*(magic ? .84f : .98f);
            double radians=angle*Math.PI/180;
            float tipX=gx+(float)Math.Sin(radians)*size,tipY=gy-(float)Math.Cos(radians)*size;
            if (face==0) HandTool(g,weapon,gx,gy,angle,size,side);
            if (actor<PartySheets.Length) DrawFrame(g,PartySheets[actor],face,pose,x,y,cell*3/2);
            else DrawPerson(g,actor-PartySheets.Length,face,pose,x,y,cell*3/2);
            if (face!=0) HandTool(g,weapon,gx,gy,angle,size,side);
            Color ink=Magic[weapon];
            if (magic)
            {
                float flight=Ease((t-.46f)/.42f);
                float tx=target==0 ? tipX+dx*cell : (DiveWorld.X(target)+.5f)*cell;
                float ty=target==0 ? tipY+dy*cell : (DiveWorld.Y(target)+.5f)*cell;
                float px=tipX+(tx-tipX)*flight,py=tipY+(ty-tipY)*flight;
                float r=cell*(.035f+.12f*load+.12f*Ease((t-.8f)/.2f));
                int alpha=(int)(235*(1-Ease((t-.86f)/.14f)));
                if (flight>0)
                {
                    float trail=Math.Max(0,flight-.28f);
                    using (var ray=new Pen(Color.FromArgb(alpha/2,ink),Math.Max(1,cell*.07f)))
                        g.DrawLine(ray,tipX+(tx-tipX)*trail,tipY+(ty-tipY)*trail,px,py);
                }
                using (var haze=new SolidBrush(Color.FromArgb(alpha/3,ink)))
                using (var core=new SolidBrush(Color.FromArgb(alpha,Color.White)))
                using (var ring=new Pen(Color.FromArgb(alpha,ink),Math.Max(1,cell/32)))
                {
                    g.FillEllipse(haze,px-r*1.6f,py-r*1.6f,r*3.2f,r*3.2f);
                    g.DrawEllipse(ring,px-r,py-r,2*r,2*r);
                    g.FillEllipse(core,px-r*.44f,py-r*.44f,r*.88f,r*.88f);
                    for(int i=0;i<4;i++)
                    {
                        double a=t*5+i*Math.PI/2;
                        g.DrawLine(ring,px+(float)Math.Sin(a)*r,py+(float)Math.Cos(a)*r,
                            px+(float)Math.Sin(a)*2*r,py+(float)Math.Cos(a)*2*r);
                    }
                }
            }
            else if (cut>0 && t<.84f)
            {
                // A short taper follows the cutting edge. It ends inside
                // the same forward quadrant as the hit test.
                for(int i=0;i<6;i++)
                {
                    float start=Math.Max(0,cut-(i+1)*.085f),end=Math.Max(0,cut-i*.085f);
                    if (end<=start) continue;
                    float radius=size*(.94f-.018f*i);
                    int alpha=(int)((205-30*i)*(1-Ease((t-.57f)/.27f)));
                    using (var pen=new Pen(Color.FromArgb(alpha,i==0 ? Color.White : ink),Math.Max(1,cell*(.085f-i*.012f))))
                        g.DrawArc(pen,gx-radius,gy-radius,2*radius,2*radius,face*90-90+wind*(62-116*start),-wind*116*(end-start));
                }
            }
        }

        private void Actors(Graphics g, int cell, int tick, bool compact)
        {
            DiveSave s = World.S;
            int x = DiveWorld.X(s.Player) * cell + cell / 2, y = (DiveWorld.Y(s.Player) + 1) * cell;
            Point step = Shift(s.Player, World.Previous, cell);
            x += step.X; y += step.Y;
            bool chairBack=false;
            if (World.Seated!=0)
            {
                x=DiveWorld.X(World.Seated)*cell+cell/2;
                y=DiveWorld.Y(World.Seated)*cell+cell*4/5;
                if (World.Kind(World.Seated)=="neoni-public-bench")
                {
                    x+=BenchOffset(s.Facing,cell);
                    y=(DiveWorld.Y(World.Seated)+1)*cell;
                }
                chairBack=TeaSeat(cell,ref x,ref y);
                DiningPosition(cell,ref x,ref y);
            }
            if (floor==0) Farm(g,cell,tick,compact);
            if (floor==3 || floor==DiveWorld.Harbour || (floor>=7 && floor<12)) DrawResidents(g,cell,tick);
            if (CaveView) CaveCreatures(g,cell,tick,true);
            bool companionHere=DiveWorld.Z(s.Her)==floor;
            bool behind=companionHere && (DiveWorld.Y(s.Her)+1)*cell+HerShift(cell).Y<y;
            if (behind) DrawCompanion(g,s,cell,tick,compact);
            if ((!compact || Opened) && World.Level==floor)
            {
                float depth=World.Seated==0 ? Immersion(s.Player,World.Previous) : 0;
                bool moving=World.StepLeft>0;
                int line,bob;
                if (depth<1) Oval(g,Color.FromArgb((int)(110*(1-depth)),Neon.Ground),x-cell/3,y-cell/6,cell*2/3,cell/5);
                if (depth==0) CastShadow(g,x,y,cell,false,null);
                GraphicsState swimmer=Waterline(g,x,y,cell,depth,tick,moving,out line,out bob);
                bool working=Opened && Window.Gathering && !moving;
                bool armed=CaveView && !working;
                int facing=armed ? World.SpellFacing : s.Facing;
                bool reach=working ? Window.Reaching : World.CastTicks>0;
                int pose=reach ? ((facing&1)==0 ? 1 : 2) : WalkPose(false);
                if (working && facing==0) Window.WorkTool(g,x,y,cell);
                if (armed && s.Look>=0 && World.Swing>0)
                    Attack(g,DiveWorld.Preset(s.Look),x,y,cell,facing,s.Relic,
                        1-(World.Swing-World.LifeFraction)/World.SwingSpan,World.SpellPath.Count>0 ? World.SpellPath[0] : 0);
                else if (World.Damage%4<3)
                {
                    int prop=working || depth>0 || World.Seated!=0 || World.CastTicks>0 || (Opened && Window.BuildingNow) ?
                        -1 : World.Carried;
                    if (prop>=0 && s.Look>=0)
                        Carry(g,DiveWorld.Preset(s.Look),x,y,cell,facing,pose,prop>=8 ? Hold.Both : Hold.Single,prop);
                    else if (World.Seated!=0 && facing==2 && World.Kind(World.Seated)=="neoni-dining-set")
                    {
                        var clipped=g.Save();
                        ClipDiningFront(g,cell);
                        Actor(g,s.Look,facing,pose,x,y+bob,cell*3/2,true);
                        g.Restore(clipped);
                    }
                    else Actor(g,s.Look,facing,pose,x,y+bob,cell*3/2,World.Seated!=0);
                }
                if (working && facing!=0) Window.WorkTool(g,x,y,cell);
                Wake(g,swimmer,x,line,cell,depth,tick,s.Facing,moving);
                if (chairBack) TeaChairBack(g,cell);
                if (World.Seated!=0) DiningOverlap(g,cell);
                if (World.Seated!=0 && s.Facing==0 && World.Kind(World.Seated)==DiveWorld.OfficeChair)
                    OfficeSeat(g,new Rectangle(DiveWorld.X(World.Seated)*cell,DiveWorld.Y(World.Seated)*cell,cell,cell),0,true);
                if (World.Damage > 0)
                {
                    int hit = y - cell*3/2 - (20-World.Damage)*cell/28;
                    Box(g,Neon.Ground,x-32,hit-9,64,20);
                    Label(g,"-2 HP",Neon.Rose,x-32,hit-9,64,20,15);
                }
            }
            if (companionHere && !behind) DrawCompanion(g,s,cell,tick,compact);
            if (CaveView) CaveCreatures(g,cell,tick,false);
        }

        private void CompanionPose(Graphics g,Bitmap sheet,int hx,int hy,int cell)
        {
            if (sheet == null)
            {
                DrawFrame(g,PartySheets[3],World.HerFacing,WalkPose(true),hx+cell/2,hy+cell,cell*3/2);
                return;
            }
            int across = sheet.Height >= sheet.Width * 2 ? 1 : 4;
            int unit = sheet.Width / across;
            int row = new[] { 1, 3, 0, 2 }[World.HerFacing];
            int h = cell * 3 / 2;
            g.DrawImage(sheet, new Rectangle(hx + (cell - h) / 2, hy + cell - h * 88 / 100, h, h),
                new Rectangle(World.HerWalk % across * unit, row * unit, unit, unit), GraphicsUnit.Pixel);
        }

        private void DrawCompanion(Graphics g,DiveSave s,int cell,int tick,bool compact)
        {
            int hx = DiveWorld.X(s.Her) * cell, hy = DiveWorld.Y(s.Her) * cell;
            Point herStep = HerShift(cell);
            hx += herStep.X; hy += herStep.Y;
            float herDepth=Immersion(s.Her,World.PreviousHer);
            int herLine,herBob;
            bool paddling=World.Together && World.StepLeft>0 && s.Her!=World.PreviousHer;
            Bitmap sheet=StockCompanion!=null && !StockCompanion() ? walking() : null;
            if (herDepth==0) CastShadow(g,hx+cell/2,hy+cell,cell,true,sheet);
            GraphicsState companion=Waterline(g,hx+cell/2,hy+cell,cell,herDepth,tick+9,paddling,out herLine,out herBob);
            if (World.HerStrike>0 && CaveView && sheet==null)
                Attack(g,3,hx+cell/2,hy+cell,cell,World.DefendFace,World.DefendWeapon,
                    1-(World.HerStrike-World.LifeFraction)/14f,World.DefendTarget);
            else CompanionPose(g,sheet,hx,hy+herBob,cell);
            Wake(g,companion,hx+cell/2,herLine,cell,herDepth,tick+9,World.HerFacing,paddling);
            if (!compact)
            {
                int badge = hy - cell / 2 - 21;
                if (floor==World.Level)
                {
                    Point step=Shift(s.Player,World.Previous,cell);
                    int dx=hx-DiveWorld.X(s.Player)*cell-step.X;
                    int dy=hy-DiveWorld.Y(s.Player)*cell-step.Y;
                    // Keep the badge off the player's face in the second walking row.
                    if (Math.Abs(dx)<cell/3+42 && dy>cell/3 && dy<cell*4/3+21)
                        badge=hy+cell+2;
                }
                if (floor==3)
                    for (int person=0;person<DiveWorld.NamesInTown.Length;person++)
                    {
                        var resident=World.Speaker(person);
                        if (DiveWorld.Z(resident.Outside)!=floor) continue;
                        int gap=hy-DiveWorld.Y(resident.Outside)*cell;
                        if (Math.Abs(hx-DiveWorld.X(resident.Outside)*cell)<cell/3+42 && gap>cell/3 && gap<cell*4/3+21)
                            badge=hy+cell+2;
                    }
                Box(g, Neon.Deep, hx + cell / 2 - 42, badge, 84, 19);
                Label(g, Brain.HerName, World.HerHurt>0 ? Neon.Rose : Neon.Cyan, hx + cell / 2 - 42, badge, 84, 19, 13);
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
            internal int Season=-1;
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
            int season=floor==0 || floor==3 ? World.GrowingSeason : -1;
            if (season<0 && (cell==Unit || cell>128))
            {
                g.DrawImage(layer,new Rectangle(visible.X*cell,visible.Y*cell,visible.Width*cell,visible.Height*cell),
                    new Rectangle((visible.X-bounds.X)*Unit,(visible.Y-bounds.Y)*Unit,visible.Width*Unit,visible.Height*Unit),GraphicsUnit.Pixel);
                return;
            }
            // The panel and the game can show the same floor at different zooms.
            TileScale scale=compact ? houseScale : playScale;
            var scaledBlocks=scale.Blocks;
            int size=Math.Min(cell,128);
            if (size!=scale.Cell || season!=scale.Season)
            {
                ClearBlocks(scaledBlocks,null);
                scale.Cell=size;
                scale.Season=season;
            }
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
                        block=new Bitmap(w*size,h*size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics paint=Graphics.FromImage(block))
                        {
                            paint.CompositingMode=CompositingMode.SourceCopy;
                            paint.PixelOffsetMode=PixelOffsetMode.Half;
                            paint.InterpolationMode=size>=Unit ? InterpolationMode.NearestNeighbor :
                                cell<40 ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear;
                            paint.DrawImage(layer,new Rectangle(Point.Empty,block.Size),new Rectangle(i*Unit,j*Unit,w*Unit,h*Unit),GraphicsUnit.Pixel);
                        }
                        if (season>=0 && layer==ground) SeasonGround(block,bounds.X+i,bounds.Y+j,size,season);
                        scaledBlocks.Add(key,block);
                    }
                    if (cell==size) g.DrawImageUnscaled(block,(bounds.X+i)*cell,(bounds.Y+j)*cell);
                    else g.DrawImage(block,(bounds.X+i)*cell,(bounds.Y+j)*cell,block.Width/size*cell,block.Height/size*cell);
                }
        }

        internal void Scene(Graphics g, Point origin, int cell, int tick, bool compact, bool building=false)
        {
            DrawScene(g,origin,cell,tick,compact,building,false);
        }

        // Reserve one row of drawing space above shop walls. Travel, navigation
        // and hit testing still use the original room coordinates.
        internal static Rectangle SceneBounds(int level)
        {
            Rectangle room=DiveWorld.Bounds(level);
            if (level>=7 && level!=DiveWorld.Harbour) { room.Y--; room.Height++; }
            return room;
        }

        internal void DrawScene(Graphics g,Point origin,int cell,int tick,bool compact,bool building,bool hanging)
        {
            int level=compact ? DiveWorld.Z(World.S.Her) : World.Level;
            Rectangle bounds = SceneBounds(level);
            GraphicsState state = g.Save();
            g.TranslateTransform(origin.X, origin.Y);
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            RectangleF clip = g.VisibleClipBounds;
            Rectangle visible = Rectangle.Intersect(bounds,Rectangle.FromLTRB(
                (int)Math.Floor(clip.Left/cell)-1,(int)Math.Floor(clip.Top/cell)-1,
                (int)Math.Ceiling(clip.Right/cell)+1,(int)Math.Ceiling(clip.Bottom/cell)+1));
            if (level==DiveWorld.Harbour)
            {
                int previous=floor;
                floor=level;
                try
                {
                    Bitmap shore=Picture("coast"),ship=Picture("ferry");
                    if (shore!=null) g.DrawImage(shore,cell,cell,bounds.Width*cell,bounds.Height*cell);
                    KyotoShore(g,cell);
                    int w=9*cell,x=17*cell+cell/2,y=16*cell+(int)(Math.Sin(tick*.04)*cell/24);
                    if (ship!=null)
                    {
                        int h=w*ship.Height/ship.Width;
                        Oval(g,Color.FromArgb(85,Neon.Ground),x+cell/3,y-cell/2,w-cell,cell*2/3);
                        g.DrawImage(ship,x,y-h,w,h);
                    }
                    Daylight(g,visible,cell);
                    Actors(g,cell,tick,compact);
                    if (!compact && World.FishingDock>=0) FishingLine(g,cell,tick);
                }
                finally { floor=previous; g.Restore(state); }
                return;
            }
            Cache(level,bounds,visible);
            if (!visible.IsEmpty)
                DrawLayer(g,ground,bounds,visible,cell,compact);
            if ((!building || hanging) && wallFaces!=null && !visible.IsEmpty) ShowWalls(g,bounds,visible,cell,compact);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (floor==3) Reflections(g,visible,cell,tick);
            else PondGlints(g,visible,cell,tick);
            if (floor==3 && (building || cell<64)) TownSigns(g,visible,cell);
            if ((floor==0 || floor==3) && !building) Daylight(g,visible,cell);
            DrawLights(g,visible,cell);
            if (floor==0) PastureGates(g,visible,cell,compact);
            if (!building) Weather(g,visible,cell,tick);
            if (floor==3 && !building && World.MarketOpen) FestivalLights(g,visible,cell,tick);
            if (floor==3 && !building && World.Fireworks) FireworkDisplay(g,visible,cell,tick);
            if (floor==3 && !building) MeetingProps(g,visible,cell,tick);
            if (!building) DrawBreak(g,cell);
            Actors(g, cell, tick, compact);
            if (!building && floor!=3) DrawGuest(g,cell);
            if (floor==3 && !compact && !building && World.FishingDock>=0) FishingLine(g,cell,tick);
            if (floor==3) BridgeFront(g,bounds,cell);
            if (floor == 3 || floor == 0)
            {
                if ((!compact || Opened) && floor==World.Level)
                    Foreground(g,bounds,World.S.Player,cell,Shift(World.S.Player,World.Previous,cell));
                if (floor==DiveWorld.Z(World.S.Her)) Foreground(g,bounds,World.S.Her,cell,HerShift(cell));
                if (floor==0 && World.Level==0 && World.GuestIndex>=0 && !building)
                    Foreground(g,bounds,World.Guest.Outside,cell,ResidentShift(World.Guest,cell));
                if (floor==3)
                {
                    var nearby=Rectangle.Inflate(visible,1,1);
                    for (int person=0;person<DiveWorld.NamesInTown.Length;person++)
                    {
                        var n=World.Speaker(person);
                        if (DiveWorld.Z(n.Outside)==3 && n.Outside!=World.S.Player && n.Outside!=World.S.Her &&
                            nearby.Contains(DiveWorld.X(n.Outside),DiveWorld.Y(n.Outside)))
                            Foreground(g,bounds,n.Outside,cell,ResidentShift(n,cell));
                    }
                }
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
                if (kind == "canopy" || kind==DiveWorld.Ridge || kind == "tree" || kind == "stone" || kind.StartsWith("spent-")) continue;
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
                if (homeView==null) homeView=new DiveSession(World,walking) { StockCompanion=StockCompanion };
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
            Rectangle view=z<=2 ? RoomView(true) : SceneBounds(z);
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
                int mapTop=building && SurfaceBar ? ToolBottom : TopBar;
                origin = new Point((w - cell) / 2 - DiveWorld.X(s.Player) * cell, (h + mapTop - BottomBar - cell) / 2 - DiveWorld.Y(s.Player) * cell);
                Point shift = session.Shift(s.Player, world.Previous, cell);
                origin.Offset(-shift.X, -shift.Y);
                Rectangle room = !building && (world.Level == 1 || world.Level == 2) ?
                    session.RoomView() : DiveSession.SceneBounds(world.Level);
                int inner = h - mapTop - BottomBar;
                // Include more of the tall north-side frontage above the
                // traveller. Hit testing and build previews use this same origin.
                if (world.Level==3) origin.Y+=Math.Min(inner/12,cell*2/3);
                origin.X = room.Width * cell < w ? (w - room.Width * cell) / 2 - room.Left * cell :
                    Math.Max(w - room.Right * cell, Math.Min(-room.Left * cell, origin.X));
                origin.Y = room.Height * cell < inner ? mapTop + (inner - room.Height * cell) / 2 - room.Top * cell :
                    Math.Max(h - BottomBar - room.Bottom * cell, Math.Min(mapTop - room.Top * cell, origin.Y));
                if (talking>=0)
                {
                    ChatPanel(g,w,h,cell);
                    if (saveFailed) SaveWarning(g,w,h-42);
                    return;
                }
                // Both opaque bars replace the entire strip. Cull the world beneath them.
                var mapClip=g.Save();
                g.SetClip(new Rectangle(0,TopBar,w,h-TopBar-BottomBar),CombineMode.Intersect);
                session.DrawScene(g,origin,cell,tick,false,building,building && DiveWorld.Hanging(BuildKind));
                g.Restore(mapClip);
                InteractionHint(g,cell);
                DrawGather(g,cell);
                if (building)
                {
                    PlacementGrid(g,cell,w,h);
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
                    int near = ActionTarget();
                    string hint = near == 0 ? (world.Cave ? "F / Space   "+DiveWorld.Relics[s.Relic] : "Tap to turn    Hold to walk    Wheel   Zoom    Z   Close / wide") : "F   " + world.Hint(near);
                    if (near==0 && world.Level==3 && !Busy && (world.MarketOpen || world.Fireworks) && world.MeetingOpen)
                        hint="M   "+DiveWorld.OutingNames[world.Meeting]+"    ·    "+DiveWorld.Activities[world.OutdoorActivity]+"    ·    Chat, then invite";
                    if (world.Doorway(near)) hint="Walk through   "+DiveWorld.Areas[DiveWorld.Z(s.Travel[near])];
                    if (world.FishingDock>=0) hint=world.RodHint;
                    if (world.FishingDock==1) hint+="     South edge   Face down + F for Tidebell Beach";
                    if (world.Level==DiveWorld.Harbour && near==0 && world.FishingDock<0)
                        hint="North trail   Lantern Lane      /      Face ferry + F   Return      /      Dock tip   Fish";
                    if (!Busy && near!=0 && world.ChatTarget(near)>=0) hint+="      T   Chat";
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
                if (saveFailed) { SaveWarning(g,w,y0-48); return; }
                string note = owner.diveMic == this ? "Listening    •    Release E to send" :
                    tick < messageUntil && world.Job < 0 && counter == 0 && !Busy ? world.Message : "";
                if (!string.IsNullOrEmpty(note))
                {
                    PanelAt(g, Neon.Ground, w / 2 - 290, y0 - 48, 580, 36);
                    TextAt(g, note, Neon.Amber, w / 2 - 284, y0 - 48, 568, 36, 16);
                }
            }

            private static void SaveWarning(Graphics g,int w,int y)
            {
                PanelAt(g,Neon.Ground,w/2-290,y,580,36);
                TextAt(g,"Save failed   /   Keep this window open and check disk access",Neon.Rose,w/2-284,y,568,36,16);
            }

            private static readonly string[] TownTools = {"Move","Cottage","Fence","Craft","Smithy","Produce","Café","Bench","Lamp","Remove","Trees"};
            private int ToolSlot(int i) { return i==11 ? Array.IndexOf(ActiveKit,DiveWorld.WallShelf) :
                i==10 ? Array.IndexOf(ActiveKit,DiveWorld.TreeWall) : i; }
            private string[] BuildTools { get { return world.Level==3 ? TownTools : HomeTools; } }
            private static readonly string[] HomeTools = {"Move","Wall","Door","Window","Exterior","Floor","Pool","Pond","Counter","Tops","Trees","Hang"};
            private static readonly string[] SurfaceTools={"Monitor","Biscuits","Sink","Plant","Coffee","Books","Desk","Chair",
                "Bread","Fruit","Sewing","Brushes",
                "Teapot","Jug","Honey","Cake","Mortar","Board"};
            private bool SurfaceBar { get { return world.Level!=3 && selection>=9 && selection<9+SurfaceTools.Length; } }
            private int SurfaceColumns { get { return Body.Width-24>=62*SurfaceTools.Length ? SurfaceTools.Length : HomeTools.Length; } }
            private int ToolBottom { get { return SurfaceBar ? SurfaceButton(SurfaceTools.Length-1).Bottom : TopBar+32; } }
            private Rectangle SurfaceButton(int i)
            {
                int columns=SurfaceColumns, width=Math.Min(100,(Body.Width-24)/columns);
                return new Rectangle(12+i%columns*width,TopBar+32*(1+i/columns),width,32);
            }
            private int ToolWidth { get { return Math.Min(100,(Body.Width-24)/BuildTools.Length); } }

            private void PlacementGrid(Graphics g,int cell,int w,int h)
            {
                Rectangle tiles=DiveWorld.Bounds(world.Level);
                if (world.Level>=7) tiles.Inflate(-1,-1);
                Rectangle map=new Rectangle(origin.X+tiles.X*cell,origin.Y+tiles.Y*cell,tiles.Width*cell,tiles.Height*cell);
                Rectangle view=Rectangle.Intersect(Rectangle.Inflate(map,1,1),Rectangle.FromLTRB(0,ToolBottom,w,h-BottomBar));
                if (view.Width<=0 || view.Height<=0) return;
                var state=g.Save();
                g.SetClip(view,CombineMode.Intersect);
                using(var dark=new Pen(Color.FromArgb(114,12,19,22),3))
                using(var grid=new Pen(Color.FromArgb(128,Neon.White)))
                {
                    for(int x=map.Left;x<=map.Right;x+=cell)
                    {
                        g.DrawLine(dark,x,view.Top,x,view.Bottom);
                        g.DrawLine(grid,x,view.Top,x,view.Bottom);
                    }
                    for(int y=map.Top;y<=map.Bottom;y+=cell)
                    {
                        g.DrawLine(dark,view.Left,y,view.Right,y);
                        g.DrawLine(grid,view.Left,y,view.Right,y);
                    }
                }
                g.Restore(state);
            }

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
                    else if (DiveWorld.Hanging(kind))
                    {
                        var face=new Rectangle(origin.X+DiveWorld.X(hovered)*cell,origin.Y+DiveWorld.Y(hovered)*cell,cell,cell);
                        bool fits=world.CanHang(hovered);
                        if (fits)
                        {
                            var projected=face;
                            projected.Y-=session.HangingLift(hovered,cell);
                            session.DrawHanging(g,kind,projected);
                        }
                        using (var pen=new Pen(fits ? Neon.Cyan : s.Hangings.ContainsKey(hovered) ? Neon.White : Neon.Rose,2))
                            g.DrawRectangle(pen,face);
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
                        bool blocked=!lift && kind!=DiveWorld.Door && !world.ClearApproaches(0,"",0,0,null,wallEdges);
                        using (Pen line=new Pen(lift ? Neon.Amber : blocked || units>s.Boards ? Neon.Rose : Neon.Cyan,6))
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
                            TextAt(g,blocked ? "Keep furniture access clear" : wallEdges.Count+" edges    "+cost,blocked || units>s.Boards ? Neon.Rose : Neon.White,12,TopBar+35,250,29,14);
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
                        bool trees=kind==DiveWorld.TreeWall;
                        var plan=world.PlanArea(areaStart==0 ? hovered : areaStart,hovered,kind,turns,lift,areaStart==0 ? null : wallPath);
                        Rectangle b=plan.Bounds;
                        Color ink=plan.Error!=null ? Neon.Rose : lift ? Neon.Amber : Neon.Cyan;
                        if (trees && !lift && plan.Error==null)
                        {
                            var crowns=new List<int>(plan.Tiles);
                            crowns.Sort();
                            foreach (int p in crowns)
                                session.StreetProp(g,p,kind,new Rectangle(origin.X+DiveWorld.X(p)*cell,
                                    origin.Y+DiveWorld.Y(p)*cell,cell,cell),0);
                        }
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
                        if (!trees)
                            using (Pen line=new Pen(ink,3))
                                g.DrawRectangle(line,origin.X+b.X*cell,origin.Y+b.Y*cell,b.Width*cell,b.Height*cell);
                        if (areaStart!=0)
                        {
                            string cost=plan.Cost<0 ? "+"+(-plan.Cost) : plan.Cost+" / "+s.Boards;
                            PanelAt(g,Neon.Deep,12,TopBar+35,396,30);
                            string extent=trees ? plan.Tiles.Count+" trees" : b.Width+" × "+b.Height;
                            TextAt(g,extent+"      "+(plan.Error ?? cost+" boards"),ink,12,TopBar+35,396,30,15);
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
                        if (DiveSession.StreetArt(world.Level,shape) && show && fits && session.StreetProp(g,at,shape,box,turns,moving))
                            PanelAt(g,Color.FromArgb(50,Neon.Cyan),box.X,box.Y,box.Width,box.Height);
                        else if (world.Level==3 && show && !(kind.StartsWith("neoni-") || kind=="fueled-smithy"))
                        {
                            int facade=shape==DiveWorld.Cottage ? 6 : shape=="home" ? 5 : Array.IndexOf(DiveWorld.Buildings,shape);
                            if (fits && facade>=0) session.PreviewFront(g,facade,box,cell,moving);
                            else if (fits) session.OrientedPiece(g,shape,box,turns);
                            PanelAt(g,Color.FromArgb(65,fits ? Neon.Cyan : Neon.Rose),box.X,box.Y,box.Width,box.Height);
                            if (facade>=0)
                                PanelAt(g,fits ? Neon.Cyan : Neon.Rose,box.X+size.Width/2*cell,box.Bottom,cell,5);
                        }
                        else if (show && fits && DiveWorld.Basin(kind)) session.WaterTile(g,kind,at,box,moving);
                        else if (show && fits && DiveSession.RoomFitting(kind))
                            session.RoomPiece(g,at,kind,box,turns,moving);
                        else if (show && fits) session.OrientedPiece(g,kind,box,turns);
                        using (Pen outline=new Pen(fits ? Neon.Cyan : Neon.Rose,3))
                        {
                            g.DrawRectangle(outline,box);
                            outline.Width=6;
                            g.DrawLine(outline,box.Left,box.Bottom,box.Right,box.Bottom);
                        }
                    }
                }
                for (int i=0;i<BuildTools.Length;i++)
                {
                    int x=12+i*ToolWidth;
                    bool active=selection==ToolSlot(i) || i==9 && SurfaceBar || i==11 && DiveWorld.Hanging(kind);
                    PanelAt(g,active ? Neon.Hover : Neon.Deep,x,TopBar,ToolWidth-1,31);
                    TextAt(g,(i>=10 ? "" : ((i+1)%10)+"  ")+BuildTools[i],active ? Neon.Cyan : Neon.White,x,TopBar,ToolWidth-1,31,14);
                }
                if (!SurfaceBar) return;
                for (int i=0;i<SurfaceTools.Length;i++)
                {
                    Rectangle b=SurfaceButton(i);
                    PanelAt(g,selection==i+9 ? Neon.Hover : Neon.Deep,b.X,b.Y,b.Width-1,b.Height-1);
                    TextAt(g,SurfaceTools[i],selection==i+9 ? Neon.Cyan : Neon.White,b.X,b.Y,b.Width-1,b.Height-1,14);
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
                    DiveWorld.Hanging(selected) ? "Wheel pick    Click wall    Right lift" :
                    DiveWorld.TopItem(selected) ? "Click a surface    R rotate    Right lift" :
                    DiveWorld.EdgeTool(selected) || selected==DiveWorld.TreeWall ? "Drag around corners    Right drag to lift" :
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
                if (calendar) TownCalendar(g);
                else if (festival) FestivalPanel(g);
                else if (household) Household(g);
                else if (choosing) Wardrobe(g);
                else if (counter != 0) Counter(g);
                else if (basket) Basket(g);
                else if (guide)
                {
                    TextAt(g, "Lantern Lane    /    Field guide", Neon.Cyan, -290, -164, 580, 34, 23, false);
                    string[] lines = {
                        "Tap WASD or arrows to turn. Hold to walk or swim. V changes your look.",
                        "Hold E to talk. C asks her to follow or go home. P opens pets and farm.",
                        "Tap F once to gather. Moving cancels. A crafted tool saves one swing.",
                        "Drag beds in Build. I picks a crop. Stand on a square and press F to tend it.",
                        "Use the fridge to share fresh food or meals. Cook your crop at the stove.",
                        "M opens the map. K shows materials. Z switches between close and wide.",
                        "B builds. 1 moves. R rotates. In town, 2 builds a cottage and 3 a fence.",
                        "Use the down stairs for the smithy and the up stairs for the upper room.",
                        "J shows requests. F builds or invites at a plot. T chats with a resident.",
                        "1–4 gear. X changes carry. F or Space attacks. F fishes at a dock.",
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
                    if (!home && world.InSeason(i)) TextAt(g,"+1",Neon.Amber,x+77,y+5,30,20,15);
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
                else TextAt(g, world.SeasonName+"   •   +1 crops grow faster outdoors", Neon.Amber, -290, 111, 384, 43, 15, false);
                PanelAt(g, Neon.Deep, 112, 111, 172, 43);
                TextAt(g, "Enter   Done", Neon.Cyan, 112, 111, 172, 43);
            }

            private void ChangePreset(int by)
            {
                int count=DiveWorld.Looks.Length;
                look=(look+count+by)%count;
            }

            private void Wardrobe(Graphics g)
            {
                TextAt(g, "Your traveller", Neon.White, -293, -160, 238, 36, 25);
                PanelAt(g, Neon.Field, -286, -112, 224, 174);
                int face = new[] { 2, 1, 0, 3 }[tick / 55 % 4];
                session.Actor(g,look,face,tick/5%4,-174,53,158);
                TextAt(g, "Arrows to change   \u00b7   V to revisit", Neon.Cyan, -301, 66, 254, 31, 14);
                PanelAt(g, Neon.Deep, -286, 106, 224, 47);
                TextAt(g, "Enter    \u00b7    Join her", Neon.Cyan, -286, 106, 224, 47, 18);
                for (int row=0;row<DiveWorld.Looks.Length;row++)
                {
                    int y=-112+row*60;
                    PanelAt(g,look==row ? Neon.Rule : Neon.Field,-32,y,328,54);
                    session.Actor(g,row,2,0,4,y+50,46);
                    TextAt(g,DiveWorld.Looks[row],look==row ? Neon.White : Neon.Cyan,36,y,250,54,18,false);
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
