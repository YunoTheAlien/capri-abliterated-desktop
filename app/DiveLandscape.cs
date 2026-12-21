using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        private static readonly Rectangle[] Fronts = {
            new Rectangle(66,105,416,340), new Rectangle(540,96,450,353), new Rectangle(1038,88,453,365),
            new Rectangle(45,602,453,320), new Rectangle(532,583,460,340), new Rectangle(1019,545,479,412)
        };
        private static readonly int[][] GroveX = { new[] { 0,340,595,957,1254 }, new[] { 0,319,601,903,1254 },
            new[] { 0,312,627,947,1254 }, new[] { 0,313,605,938,1254 } };
        private static readonly int[] GroveY = { 0,316,639,926,1254 };

        private void Grove(Graphics g, int id, float x, float y, float size)
        {
            if (floor==3 && id<8 && id!=3 && id!=1 && id!=7)
            {
                Bitmap trees=Picture("valley");
                if (trees!=null)
                {
                    int w=(int)(size*Unit);
                    GroundTree(g,trees,ValleyArt[id%3==0 ? 8 : 6],
                        new Rectangle((int)(x*Unit)-w/2,(int)(y*Unit)-w,w,w),(int)(x*Unit+y),11);
                    return;
                }
            }
            Bitmap art = Picture("woodland");
            if (art == null) return;
            int col = id % 4, row = id / 4, n = (int)(size * Unit);
            int[] edges = GroveX[row];
            g.DrawImage(art, new Rectangle((int)(x * Unit) - n / 2, (int)(y * Unit) - n, n, n),
                Rectangle.FromLTRB(edges[col], GroveY[row], edges[col + 1], GroveY[row + 1]), GraphicsUnit.Pixel);
        }

        internal void PreviewFront(Graphics g,int index,Rectangle box,int cell,int moving)
        {
            var state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            Shopfront(g,index,new Rectangle(0,0,box.Width/cell*Unit,box.Height/cell*Unit),moving);
            g.Restore(state);
        }

        private static Rectangle FrontBox(int index,Rectangle plot)
        {
            return Rectangle.FromLTRB(plot.Left-14,plot.Top-(index==1 || index==3 ? 44 : 28),plot.Right+14,plot.Bottom+4);
        }

        private void Shopfront(Graphics g, int i, Rectangle plot,int at=0)
        {
            int x = plot.X, y = plot.Y, w = plot.Width, h = plot.Height;
            Oval(g, Color.FromArgb(111, 33, 54, 27), x - 20, y + h - 38, w + 40, 52);
            Threshold(g,plot);
            int index=i==6 ? 3 : i;
            Rectangle face=FrontBox(index,plot);
            bool kyoto=KyotoFront(g,i,at,face);
            if (!kyoto)
            {
                if (i==6 && CottageFront(g,at,face)) return;
                Bitmap roofs=StreetRoof(i);
                Bitmap houses=roofs ?? Picture("machiya");
                if (roofs!=null) DoorScale(g,roofs,index,face);
                else if (houses!=null) g.DrawImage(houses,face,Exteriors[index],GraphicsUnit.Pixel);
                else DrawPiece(g,i==5 ? "home" : DiveWorld.Buildings[index],face);
            }
            if (i!=6 && (i==5 || World.Open(i))) ShopSign(g,i,face);
            if (i==5 || i==6 || World.Open(i)) return;
            int stage = World.Stage(i);
            if (stage >= 3 || Scaffold(g,plot,stage)) return;
            // The old storefront stays visible behind the timber during renovation.
            Color beam = Color.FromArgb(96, 50, 28);
            for (int post = 0; post <= 3; post++)
            {
                int left = x + 9 + post * (w - 30) / 3;
                Box(g, beam, left, y + h / 2, 13, h / 2);
                Box(g, Color.Peru, left + 2, y + h / 2, 6, h / 2);
            }
            for (int rail = 0; rail < 3 - stage; rail++)
            {
                int top = y + h - 32 - rail * 38;
                Box(g, beam, x, top, w, 18);
                Box(g, Color.SandyBrown, x + 1, top + 2, w - 2, 6);
                Box(g, Color.Peru, x + 1, top + 8, w - 2, 7);
            }
            Sprite(g, 11, new Rectangle(x + w / 2 - 36, y + h - 60, 72, 72));
        }

        private void Cabinet(Graphics g, int x, int y, bool counter)
        {
            if (KyotoDisplay(g,x,y,counter)) return;
            Bitmap tea=counter && floor==8 ? CafeSheet() : null;
            if (tea!=null)
            {
                GraphicsState state=g.Save();
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(tea,new Rectangle(x,y-18,Unit*3,82),new Rectangle(541,1159,454,260),GraphicsUnit.Pixel);
                g.Restore(state);
                return;
            }
            int[] cuts = { 0, 246, 505, 750, 996, 1254 };
            int row = floor - 7;
            Rectangle source = Rectangle.FromLTRB(counter ? 625 : 0, cuts[row], counter ? 1254 : 619, cuts[row+1]);
            Rectangle box = counter ? new Rectangle(x-4,y-8,Unit*3+8,74) : new Rectangle(x,y-29,Unit*4,93);
            Bitmap art = Picture("interiors");
            if (art != null) g.DrawImage(art, box, source, GraphicsUnit.Pixel);
        }

        // Open balusters and a short handrail follow the shared collision
        // edges. Paint the corner posts last so perpendicular spans join.
        private void Railings(Graphics g,Rectangle bounds)
        {
            HashSet<int> posts=null;
            foreach (var edge in World.S.Edges)
            {
                int p=edge.Key/2;
                if (edge.Value!=DiveWorld.DeckRail || DiveWorld.Z(p)!=floor) continue;
                if (posts==null) posts=new HashSet<int>();
                bool side=(edge.Key&1)!=0;
                posts.Add(p);
                posts.Add(p+(side ? 100 : 1));
                RailSpan(g,(DiveWorld.X(p)-bounds.X)*Unit,(DiveWorld.Y(p)-bounds.Y)*Unit,side);
            }
            if (posts!=null)
                foreach (int p in posts) RailPost(g,(DiveWorld.X(p)-bounds.X)*Unit,(DiveWorld.Y(p)-bounds.Y)*Unit);
        }

        private void RailSpan(Graphics g,int x,int y,bool side)
        {
            Color dark=Color.FromArgb(53,30,20), face=Color.FromArgb(146,83,44), light=Color.FromArgb(218,156,82);
            if (side)
            {
                Box(g,Color.FromArgb(91,26,13,9),x-5,y,14,Unit);
                Box(g,dark,x-5,y-25,10,Unit+25);
                Box(g,face,x-3,y-25,6,Unit+23);
                Box(g,light,x-3,y-25,2,Unit);
                return;
            }
            Box(g,Color.FromArgb(86,28,17,9),x,y-3,Unit,9);
            Box(g,dark,x,y-9,Unit,7);
            Box(g,face,x,y-8,Unit,3);
            for (int i=1;i<4;i++)
            {
                int mid=x+i*Unit/4;
                Box(g,dark,mid-3,y-25,7,21);
                Box(g,face,mid-2,y-24,4,18);
                Box(g,light,mid-2,y-23,1,16);
            }
            Bitmap trim=Picture("wall-EW");
            if (trim!=null) g.DrawImage(trim,new Rectangle(x,y-29,Unit,10),new Rectangle(0,48,128,32),GraphicsUnit.Pixel);
            Box(g,light,x,y-28,Unit,2);
        }

        private static void RailPost(Graphics g,int x,int y)
        {
            Box(g,Color.FromArgb(51,29,25),x-6,y-33,12,36);
            Box(g,Color.FromArgb(115,63,36),x-4,y-29,8,29);
            Box(g,Color.FromArgb(189,117,57),x-4,y-27,3,25);
            Box(g,Color.FromArgb(55,31,20),x-8,y-35,16,9);
            Box(g,Color.FromArgb(177,111,59),x-7,y-34,14,5);
            Box(g,Color.FromArgb(236,175,96),x-6,y-34,12,2);
        }

        private static void Picket(Graphics g, int x, int y, bool side)
        {
            Color bark = Color.FromArgb(60,36,27);
            Color wood = Color.FromArgb(136,84,46);
            Color sun = Color.FromArgb(198,140,76);
            Oval(g,Color.FromArgb(86,39,34,21),side ? x+16 : x,side ? y : y+43,side ? 36 : 68,side ? 64 : 16);
            if (side)
            {
                Box(g,bark,x+24,y,16,64);
                Box(g,wood,x+28,y,9,64);
            }
            else for (int bar = 0; bar < 2; bar++)
            {
                int top = y+21+bar*21;
                Box(g,bark,x,top,64,13);
                Box(g,wood,x,top+2,64,7);
                Box(g,sun,x,top+2,64,2);
            }
            for (int i = 0; i < 2; i++)
            {
                int u = side ? x+22 : x+5+i*32, v = side ? y-9+i*32 : y+6;
                Box(g,bark,u,v,20,52);
                Box(g,Color.FromArgb(93,54,30),u+2,v+3,16,46);
                Box(g,wood,u+4,v+3,9,46);
                Box(g,sun,u+2,v+2,16,7);
                Box(g,bark,u+7,v+19,4,4);
                Box(g,bark,u+7,v+37,4,4);
            }
        }

        private static void GardenWalk(Graphics plan,float width,params float[] xy)
        {
            var points=new PointF[xy.Length/2];
            for (int i=0;i<points.Length;i++) points[i]=new PointF(xy[i*2]*16,xy[i*2+1]*16);
            using (var curve=new GraphicsPath())
            {
                curve.AddCurve(points,.43f);
                using (var verge=new Pen(Color.FromArgb(103,103,103),width*16+5))
                using (var road=new Pen(Color.FromArgb(209,209,209),width*16))
                {
                    verge.StartCap=verge.EndCap=road.StartCap=road.EndCap=LineCap.Round;
                    plan.DrawPath(verge,curve);
                    plan.DrawPath(road,curve);
                }
            }
        }

        private void Pool(Graphics g)
        {
            Watercourse(g,true);
            // Keep an open patch of shallows by the well. Group the shore
            // plants into three uneven pockets, with bare stones in between.
            int x=SpringX,y=SpringY;
            Waterside(g,0,x-118,y-88,74);
            Waterside(g,1,x-85,y-97,55);
            Waterside(g,2,x-45,y-107,37);
            Waterside(g,2,x+89,y-103,42);
            Waterside(g,5,x+116,y-92,60,true);
            Waterside(g,0,x+176,y-58,68,true);
            Waterside(g,2,x-218,y-21,42);
            Waterside(g,1,x-201,y-13,40,true);
            Waterside(g,4,x+102,y-5,67,true);
            Waterside(g,3,x-70,y+46,88);
            Waterside(g,4,x-120,y+5,44);
            Waterside(g,2,x+213,y+51,48);
            Waterside(g,1,x+186,y+77,50);
            Waterside(g,2,x+150,y+101,29,true);
            Waterside(g,0,x-163,y+97,66);
            Waterside(g,5,x-119,y+118,73);
            Waterside(g,1,x-70,y+127,44,true);
            Waterside(g,2,x-42,y+135,42);
            Waterside(g,2,x+40,y+129,26,true);
        }

        // Resolve neighbours once in map order so painting backwards, lifting
        // a gap or coming back in another season leaves both ends unchanged.
        // Maple, bamboo and cedar share a count but use different source art.
        private static readonly byte[][] LocalBrush={TreeChoices(6),TreeChoices(7),TreeChoices(10),TreeChoices(8)};
        private static byte[] TreeChoices(int count)
        {
            var choices=new byte[10000];
            for (int p=0;p<choices.Length;p++)
            {
                int seed=DiveWorld.Scatter(p%100,p/100,502);
                int pick=seed%count, step=(seed&256)==0 ? 1 : count-1;
                // Exclude matching neighbours. Also avoid A-B-A stripes in
                // long runs when there is another suitable shape available.
                int best=-1,score=int.MaxValue;
                for (int i=0;i<count;i++,pick=(pick+step)%count)
                {
                    if ((p%100>0 && pick==choices[p-1]) || (p>=100 && pick==choices[p-100])) continue;
                    // The wild trees in clearings are several tiles apart.
                    // Give close matches more weight than distant ones.
                    // A small independent bias breaks repeating 1-2-3-4 cycles.
                    int repeat=(seed>>(pick*3))&3;
                    for (int d=2;d<=4;d++)
                    {
                        if (p%100>=d && pick==choices[p-d]) repeat+=5-d;
                        if (p>=100*d && pick==choices[p-100*d]) repeat+=5-d;
                    }
                    if (repeat<score) { best=pick; score=repeat; }
                    if (score==0) break;
                }
                choices[p]=(byte)best;
            }
            return choices;
        }

        // Home and the northern town share a broadleaf palette. South of
        // the shops the ground coordinate, not the camera, owns the species.
        private static int LocalTree(int at)
        {
            int x=DiveWorld.X(at),y=DiveWorld.Y(at);
            if (DiveWorld.Z(at)==3 && y>=31) return DiveWorld.Forest(x,y);
            return 4;
        }

        private bool Bare(int type) { return World.GrowingSeason==3 && type!=1 && type!=2; }

        private int CrownForm(int type,int site)
        {
            int group=Bare(type) ? 3 : type==3 ? 2 : type==4 ? 1 : 0;
            return LocalBrush[group][site%10000];
        }

        private void Crown(Graphics g,int seed,int x,int bottom,int height,int type,int form)
        {
            if (World.GrowingSeason!=3 && type!=1 && type!=2 && seed%4==0 &&
                KyotoGarden(g,World.GrowingSeason==2 ? 1 : 0,x,bottom,height)) return;
            if (ExtraTree(g,type,form,seed,x,bottom,height)) return;
            Bitmap trees=Picture("valley");
            int width=height*(74+(seed>>5)%24)/100;
            if (Bare(type) && trees!=null)
            {
                var snow=g.Save();
                g.TranslateTransform(x,bottom);
                if ((seed&8)!=0) g.ScaleTransform(-1,1);
                WinterTree(g,trees,new Rectangle(-width/2,-height,width,height));
                g.Restore(snow);
                return;
            }
            if (type<4 && ForestTree(g,type,form,seed,x,bottom,height)) return;
            if (trees==null) { Grove(g,2,x/(float)Unit,bottom/(float)Unit,height/(float)Unit); return; }
            var state=g.Save();
            g.TranslateTransform(x,bottom);
            if ((seed&8)!=0) g.ScaleTransform(-1,1);
            if (form%3!=0 && Picture("woodland")!=null)
            {
                int id=form%3==1 ? 5 : 2,col=id%4,row=id/4;
                Rectangle src=Rectangle.FromLTRB(GroveX[row][col],GroveY[row],GroveX[row][col+1],GroveY[row+1]);
                GroundTree(g,Picture("woodland"),src,new Rectangle(-width/2,-height,width,height),seed,8);
            }
            else GroundTree(g,trees,ValleyArt[6],new Rectangle(-width/2,-height,width,height),seed,18);
            g.Restore(state);
        }

        // Broken stone, ferns, bamboo grass and leaf litter. Anchor the foot
        // of each patch to the ground rather than its transparent padding.
        private static readonly int[] PatchTop={98,308,562,815};
        private static readonly int[] PatchBottom={221,479,735,972};
        private void EdgePatch(Graphics g,int id,int x,int bottom,int width)
        {
            Bitmap art=Picture("scree");
            if (art==null || art.Width!=1536 || art.Height!=1024) return;
            int row=id/3;
            int height=width*(PatchBottom[row]-PatchTop[row])/431;
            g.DrawImage(art,new Rectangle(x-width/2,bottom-height,width,height),
                new Rectangle(id%3*512+22,PatchTop[row],468,PatchBottom[row]-PatchTop[row]),GraphicsUnit.Pixel);
        }

        private int CoverArt(int type,int seed)
        {
            if (World.GrowingSeason==3 || World.GrowingSeason==2 && type==0 && (seed&4)!=0) return 9+seed%3;
            return (type==1 || (seed&8)!=0 ? 6 : 3)+seed%3;
        }

        // Draw each shared strip once behind the trunks, from its west or
        // north square. Both endpoints lie inside the tile redraw margin.
        private void RootStrip(Graphics g,int at,Rectangle b)
        {
            int x=(DiveWorld.X(at)-b.X)*Unit+Unit/2,y=(DiveWorld.Y(at)-b.Y)*Unit+Unit/2;
            bool east=World.Kind(at+1)==DiveWorld.TreeWall;
            bool south=World.Kind(at+100)==DiveWorld.TreeWall;
            bool winter=World.GrowingSeason==3;
            for (int i=3;i>=0;i--)
            {
                int r=19+i*6;
                Color dirt=Color.FromArgb((winter ? 36 : 72)-i*8,winter ? 40 : 26,winter ? 45 : 32,30);
                Oval(g,dirt,x-r,y-r*2/3,2*r+(east ? Unit : 0),r*4/3);
                if (south) Oval(g,dirt,x-r*3/4,y-r/2,r*3/2,Unit+r);
            }
            int seed=DiveWorld.Scatter(x,y,719);
            if (east) EdgePatch(g,CoverArt(LocalTree(at),seed),x+Unit/2,y+16,68+seed%28);
            if (south) EdgePatch(g,CoverArt(LocalTree(at),seed>>4),x,y+Unit/2,51+seed%17);
        }

        private void TreeWall(Graphics g,int at,Rectangle box,bool icon)
        {
            if (icon) at=World.S.Player;
            int seed=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),501);
            int h=133+seed%39;
            var state=g.Save();
            g.TranslateTransform(box.X+box.Width/2f,box.Bottom);
            float scale=box.Width/(float)(icon ? 181 : Unit);
            g.ScaleTransform(scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            int x=(seed>>8)%17-8,y=(seed>>17)%13-13;
            int type=LocalTree(at);
            if (icon) Crown(g,13601,-36,0,126,type,CrownForm(type,at+1));
            Crown(g,seed,icon ? 25 : x,y,h,type,CrownForm(type,at));
            if (!icon)
            {
                EdgePatch(g,CoverArt(type,seed>>6),x+(seed>>13)%23-11,y-3,49+(seed>>2)%30);
                if (type==4 && seed%7==0 && World.GrowingSeason==0)
                    Grove(g,13,(x+((seed&4)==0 ? -17 : 17))/(float)Unit,(y-4)/(float)Unit,.47f);
            }
            g.Restore(state);
        }

        // Keep the planting plan with its backdrop, including the cached
        // town. Repaint only overlapping crowns when a prop underneath moves.
        private struct Planting
        {
            internal int X,Y,Height,Type,Seed,Site;
            internal bool Fringe;
            internal Rectangle Area
            {
                get { return new Rectangle(X-Height/2-16,Y-(Type<0 ? Height/2 : Height)-16,Height+32,Height+40); }
            }
        }
        private readonly List<Planting> townTrees=new List<Planting>(),homeTrees=new List<Planting>();
        private List<Planting> BorderTrees { get { return floor==3 ? townTrees : homeTrees; } }

        private static bool ChangesCrown(int type,int before,int after)
        {
            if (type==1 || type==2) return false;
            if (before==3 || after==3) return true;
            return type==0 && (before==2 || after==2) || type==3 && (before==0 || after==0);
        }

        private void RefreshWoods(Rectangle b)
        {
            if (floor==3 && (seasonDrawn==3 || World.GrowingSeason==3))
                foreach (var patch in cliffSnow) QueueTrees(patch.Key);
            foreach (var plant in BorderTrees)
            {
                if (seasonDrawn!=3 && World.GrowingSeason!=3 &&
                    (plant.Type<0 ? seasonDrawn!=2 && World.GrowingSeason!=2
                    : !ChangesCrown(plant.Type,seasonDrawn,World.GrowingSeason))) continue;
                Rectangle box=plant.Area;
                box.Offset(-b.Left*Unit,-b.Top*Unit);
                QueueTrees(box);
            }
            foreach (var piece in World.S.Pieces)
                if (DiveWorld.Z(piece.Key)==floor && (piece.Value==DiveWorld.TreeWall ||
                    piece.Value=="tree" && ChangesCrown(LocalTree(piece.Key),seasonDrawn,World.GrowingSeason)))
                    QueueTrees(ArtBounds(piece.Key,piece.Value,b));
        }

        // The outer woods contain hundreds of overlapping crowns. Rasterise
        // a small set once per season, keeping trunks on their precise anchors.
        private readonly Dictionary<int,Bitmap> crowns=new Dictionary<int,Bitmap>();
        private int crownSeason=-1;
        private void ClearCrowns()
        {
            foreach (Bitmap tree in crowns.Values) tree.Dispose();
            crowns.Clear();
        }

        private void CachedCrown(Graphics g,Planting plant)
        {
            int h=(plant.Height+8)/16*16;
            int form=CrownForm(plant.Type,plant.Site);
            // Four bits for the shape and one for the horizontal flip.
            int key=h*256+plant.Type*32+form*2+((plant.Seed>>3)&1);
            Bitmap tree;
            if (!crowns.TryGetValue(key,out tree))
            {
                tree=new Bitmap(h+24,h+32,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics brush=Graphics.FromImage(tree))
                {
                    brush.PixelOffsetMode=PixelOffsetMode.Half;
                    brush.InterpolationMode=InterpolationMode.Bilinear;
                    // A partial repaint must give the same variant even if a
                    // different tree filled this cache entry on first load.
                    int variant=(DiveWorld.Scatter(key,plant.Type,827)&~8) | (plant.Seed&8);
                    Crown(brush,variant,tree.Width/2,h+16,h,plant.Type,form);
                }
                crowns.Add(key,tree);
            }
            g.DrawImageUnscaled(tree,plant.X-tree.Width/2,plant.Y-h-16);
        }

        private void DrawWoods(Graphics g,Rectangle b,Region dirty)
        {
            if (crownSeason!=World.GrowingSeason)
            {
                ClearCrowns();
                crownSeason=World.GrowingSeason;
            }
            var state=g.Save();
            g.TranslateTransform(-b.Left*Unit,-b.Top*Unit);
            foreach (var plant in BorderTrees)
            {
                Rectangle box=plant.Area;
                box.Offset(-b.Left*Unit,-b.Top*Unit);
                if (!dirty.IsVisible(box)) continue;
                int x=plant.X,y=plant.Y;
                if (plant.Type>=0)
                {
                    CachedCrown(g,plant);
                    if (plant.Fringe) EdgePatch(g,CoverArt(plant.Type,plant.Seed),x,y-3,64+plant.Seed%29);
                }
                else
                {
                    int type=LocalTree(DiveWorld.Cell(floor,x/Unit,y/Unit));
                    if (World.GrowingSeason!=3 && (plant.Seed&3)!=0)
                    {
                        if (plant.Type==-1) VergeSprite(g,9,new Rectangle(x-46,y-38,92,74));
                        else Grove(g,plant.Type==-2 && World.GrowingSeason==2 ? 14 : 8,
                            x/(float)Unit,(y+plant.Height*.54f)/Unit,plant.Height/(float)Unit);
                    }
                    EdgePatch(g,CoverArt(type,plant.Seed),x,y+15,plant.Height);
                }
            }
            g.Restore(state);
        }

        // Run the brush through adjoining canopy cells. Crown spacing is
        // measured in pixels so crossing a tile seam never restarts a row.
        private void Woods(Graphics g,Rectangle b)
        {
            const int pitch=4;
            var field=new BorderField(b,pitch,(x,y)=>World.Kind(DiveWorld.Cell(floor,
                Math.Min(b.Right-1,Math.Max(x,b.Left)),Math.Min(b.Bottom-1,Math.Max(y,b.Top))))=="canopy");
            int w=field.Width,h=field.Height;
            using (var shade=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                TerrainRows(shade,(y,row)=>
                {
                    for (int x=0;x<w;x++)
                    {
                        int d=field.Depth[y*w+x];
                        if (d==0) { row[x]=0; continue; }
                        int n=Noise(x,y,3)/8;
                        row[x]=(Math.Min(255,128+d*4)<<24)|((20+n)<<16)|((37+n)<<8)|26;
                    }
                });
                g.DrawImage(shade,b.X*Unit,b.Y*Unit,w*pitch,h*pitch);
            }

            BorderTrees.Clear();
            var rng=new Random(619+floor);
            for (int j=2;j<h;j+=rng.Next(10,16))
            {
                int i=0;
                while (i<w)
                {
                    while (i<w && field.Depth[j*w+i]==0) i++;
                    int start=i;
                    while (i<w && field.Depth[j*w+i]!=0) i++;
                    if (i<=start) break;
                    for (int k=start+Math.Min((i-start)/2,rng.Next(1,9));k<i;k+=rng.Next(10,21))
                    {
                        int x=b.Left*Unit+k*pitch, y=b.Top*Unit+j*pitch;
                        int depth=field.Depth[j*w+k];
                        bool nearPath=depth<=12 || DiveWorld.InGlade(DiveWorld.Cell(floor,x/Unit,y/Unit)-100);
                        int seed=DiveWorld.Scatter(x,y,83);
                        if (!nearPath || seed%4==0)
                        {
                            int height=(nearPath ? 97 : 148)+seed%63;
                            int type=LocalTree(DiveWorld.Cell(floor,x/Unit,y/Unit));
                            int foot=y+height*2/3+(seed>>6)%29-14;
                            // Keep the root inside the first bend of the boundary.
                            int limit=Math.Min(h-1,(foot-b.Top*Unit-12)/pitch);
                            for (int q=j+1;q<=limit;q++)
                                if (field.Depth[q*w+k]==0) { foot=b.Top*Unit+q*pitch+6; break; }
                            BorderTrees.Add(new Planting { X=x,Y=foot,Fringe=depth<40 || foot<y+height/2,
                                Height=height,Seed=seed,Type=type,Site=(k/10)%100+100*((j/10)%100) });
                        }
                        else
                        {
                            BorderTrees.Add(new Planting { X=x,Y=y,Height=rng.Next(72,116),Type=-1-seed%3,Seed=seed });
                        }
                    }
                }
            }
            // Filter after spacing the crowns. Skipping RNG calls inside the
            // brush would rearrange every other woodland on the map.
            if (floor==3) BorderTrees.RemoveAll(plant=>
                DiveWorld.MineBank(DiveWorld.Cell(3,plant.X/Unit,Math.Max(1,plant.Y/Unit))));
        }

        private void HomeDetails(Graphics g)
        {
            // Player flooring always takes priority over the starter mats.
            foreach (Rectangle rug in new[] { new Rectangle(15,13,4,3), new Rectangle(21,13,3,3), new Rectangle(24,14,3,3) })
            {
                GraphicsState state = g.Save();
                for (int y = rug.Top; y < rug.Bottom; y++)
                    for (int x = rug.Left; x < rug.Right; x++)
                    {
                        string tile;
                        if (!World.S.Floors.TryGetValue(y*100+x,out tile) || tile != "wood-planks")
                            g.ExcludeClip(new Rectangle(x*Unit,y*Unit,Unit,Unit));
                    }
                Color color = rug.Left == 15 ? Color.DarkSlateBlue : rug.Left == 21 ? Color.DarkRed : Color.Teal;
                int left = rug.Left*Unit, top = rug.Top*Unit, width = rug.Width*Unit, height = rug.Height*Unit;
                Box(g,Color.FromArgb(148,color),left,top,width,height);
                using (Pen trim = new Pen(Color.FromArgb(198,Color.BurlyWood),2))
                    for (int edge = 5; edge < 15; edge+=8)
                        g.DrawRectangle(trim,left+edge,top+edge,width-edge*2,height-edge*2);
                g.Restore(state);
            }
            foreach (int at in new[] { 1114,1119,1123,1322,1315 })
                if (World.Kind(at) != "") Shine(g,(at%100+1)*Unit,(at/100)*Unit+34,Color.FromArgb(75,255,190,84),139);
        }

        // These are planted accents alongside the beds. Keep them off new
        // floors and occupied squares, even when the house is edited in place.
        private const int BasketSpot=DiveWorld.WestPlot-1,CanSpot=BasketSpot+100,
            SackSpot=DiveWorld.WestPlot+6,SackBackup=SackSpot-101;
        private static readonly int[] FlowerSpots={1712,1812,1813,1828,1811,1728,2114,2115,2116,2117,2223,
            BasketSpot,CanSpot,SackSpot,SackBackup};

        private bool ClearGardenSpot(int at)
        {
            return World.At(at)==0 && !World.S.Floors.ContainsKey(at) && !World.Covered(at);
        }

        private bool FlowerSpot(int at,int season)
        {
            if (!ClearGardenSpot(at)) return false;
            if (at==BasketSpot || at==CanSpot) return DiveWorld.CropTile(World.Kind(at+1));
            // Fall back to the north side of the same plot if the end is occupied.
            if (at==SackSpot || at==SackBackup)
                return DiveWorld.CropTile(World.Kind(SackSpot-1)) && (at==SackSpot || !ClearGardenSpot(SackSpot));
            return season!=3 && !DiveWorld.InGlade(at);
        }

        // Each pair shares a baseline. Trim the transparent gutters so the
        // bases rather than the margins meet the contact shadows.
        private static readonly Rectangle[] GardenArt={
            Rectangle.FromLTRB(14,52,319,363),Rectangle.FromLTRB(331,86,674,342),Rectangle.FromLTRB(680,47,1016,372),
            Rectangle.FromLTRB(14,415,319,743),Rectangle.FromLTRB(331,451,674,720),Rectangle.FromLTRB(680,410,1016,748),
            Rectangle.FromLTRB(7,825,329,1115),Rectangle.FromLTRB(345,777,669,1140),Rectangle.FromLTRB(676,794,1018,1125),
            Rectangle.FromLTRB(7,1206,329,1497),Rectangle.FromLTRB(345,1171,669,1496),Rectangle.FromLTRB(676,1166,1018,1496)
        };

        private static void GardenDetail(Graphics g,Bitmap art,int at,int x,int y,int season,int item)
        {
            int variation=DiveWorld.Scatter(at%100,at/100,256);
            int index=item>=0 ? item+(season==3 ? 3 : 0) : 6+season+3*((variation>>12)&1);
            Rectangle src=GardenArt[index];
            int width=item==0 ? DoorHeight*3/4 : item==1 ? DoorHeight*13/14 : item==2 ? DoorHeight*6/7 :
                (season==1 ? 41 : 32)+variation%9;
            int height=width*src.Height/src.Width;
            // Keep the foot inside this tile so a single dirty cell clears it.
            if (item<0)
            {
                x+=variation/16%9-4;
                y-=Math.Min(variation/256%6*2,Unit-10-height);
            }
            int baseWidth=item==1 ? width/2 : item==2 ? width*9/10 : width*3/4;
            int centre=item==1 ? x-width/16 : x;
            Oval(g,Color.FromArgb(91,40,33,17),centre-baseWidth/2,y-9,baseWidth,11);
            var state=g.Save();
            g.TranslateTransform(x,y);
            if (item==1 || (item<0 && (variation&16)!=0)) g.ScaleTransform(-1,1);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(art,new Rectangle(-width/2,-height,width,height),src,GraphicsUnit.Pixel);
            g.Restore(state);
        }

        private void GardenFlowers(Graphics g,Rectangle bounds,Region dirty)
        {
            Bitmap kit=Picture("garden-kit");
            if (kit!=null && (kit.Width!=1024 || kit.Height!=1536)) kit=null;
            foreach (int at in FlowerSpots)
            {
                Stamp stamp;
                if (!stamps.TryGetValue(-10000-at,out stamp) || !dirty.IsVisible(stamp.Area)) continue;
                int x=(DiveWorld.X(at)-bounds.Left)*Unit+Unit/2;
                int y=(DiveWorld.Y(at)-bounds.Top+1)*Unit-9;
                int item=at==BasketSpot ? 0 : at==CanSpot ? 1 : at==SackSpot || at==SackBackup ? 2 : -1;
                if (kit!=null)
                {
                    GardenDetail(g,kit,at,x,y,World.GrowingSeason,item);
                    continue;
                }
                int height=at%2==0 ? DoorHeight*3/4 : DoorHeight;
                Oval(g,Color.FromArgb(78,40,33,17),x-17,y-8,34,10);
                if (item>=0) Harvest(g,12+item,x,y,DoorHeight*3/4);
                else if (World.GrowingSeason==0) Grove(g,at%2==0 ? 10 : 13,x/(float)Unit,y/(float)Unit,height/(float)Unit);
                else if (World.GrowingSeason==1) Harvest(g,15,x,y,height);
                else Grove(g,14,x/(float)Unit,y/(float)Unit,height/(float)Unit);
            }
        }

        private void Landscape(Graphics g, Rectangle b)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(-b.Left*Unit, -b.Top*Unit);
            long lap=Mark();
            if (floor == 0 || floor == 3)
            {
                if (floor == 0 && !World.S.Modular) HomeDetails(g);
                if (floor == 0)
                    foreach (int p in World.S.Floors.Keys)
                        if (DiveWorld.Z(p) == 0) g.ExcludeClip(new Rectangle(DiveWorld.X(p)*Unit,DiveWorld.Y(p)*Unit,Unit,Unit));
                if (floor==3) Meadow(g,b);
                else Box(g, Color.FromArgb(45,149,196,79),b.Left*Unit,b.Top*Unit,b.Width*Unit,b.Height*Unit);
                lap=Took(StageMeadow,lap);
                Random rng = new Random(1911);
                for (int i = 0; i < b.Width*b.Height; i++)
                {
                    int x = rng.Next(b.Left*Unit,b.Right*Unit), y = rng.Next(b.Top*Unit,b.Bottom*Unit);
                    if (floor!=3) Oval(g, Color.FromArgb(21, i % 2 == 0 ? Color.ForestGreen : Color.Gold), x-52,y-27,104,54);
                    if (rng.Next(6)==0 && floor!=3 && !DiveWorld.InGlade(DiveWorld.Cell(floor,x/Unit,y/Unit)))
                        Grove(g,8,x/(float)Unit,y/(float)Unit,rng.Next(30,70)/100f);
                }
                if (floor == 3)
                {
                    Color[] shadeByArea={Color.FromArgb(64,81,27),Color.FromArgb(19,65,32),
                        Color.FromArgb(18,58,38),Color.FromArgb(47,72,37)};
                    Color[] petals={Color.Olive,Color.YellowGreen,Color.DarkOliveGreen,Color.SeaGreen};
                    for (int y=31;y<b.Bottom;y++)
                        for (int x=b.Left;x<b.Right;x++)
                        {
                            if (Math.Abs(x-DiveWorld.RiverX(y))<2.3) continue;
                            int hash=DiveWorld.Scatter(x,y,82);
                            int area=DiveWorld.Forest(x,y);
                            int shade=Math.Min(27,(y-30)*4);
                            Oval(g,Color.FromArgb(shade,shadeByArea[area]),x*Unit-78+hash%42,y*Unit-57,181,157);
                            for (int i=0;i<hash%15;i++)
                            {
                                int k=DiveWorld.Scatter(x,y,i);
                                Oval(g,Color.FromArgb(80+k%94,petals[area]),x*Unit+(k>>12)%65,y*Unit+(k>>6)%65,3+k%6,2+k%3);
                            }
                            int p=DiveWorld.Cell(3,x,y);
                            if (!DiveWorld.OnStreet(p) && hash%5==1 && Noise(x*11,y*11,5)>105)
                                EdgePatch(g,6+hash%3,x*Unit+14+(hash>>9)%40,y*Unit+21+(hash>>18)%37,29+hash%30);
                        }
                    lap=Took(StageScatter,lap);
                    Streets(g,b);
                    lap=Took(StageStreets,lap);
                    Outskirts(g);
                    lap=Took(StageRiver,lap);
                    Landings(g);
                    lap=Took(StagePiers,lap);
                    Pool(g);
                    lap=Took(StagePool,lap);

                }
                else
                {
                    lap=Took(StageScatter,lap);
                    // Both branches share a mask, including the junction.
                    Streets(g,new Rectangle(15,16,17,10));
                    lap=Took(StageStreets,lap);
                }
                Woods(g,b);
                lap=Took(StageWoods,lap);
                if (floor==3) Headlands(g,b);
                Footpaths(g,b);
                Took(StagePaths,lap);
            }
            else if (floor == 1 || floor == 2)
            {
                // Keep the rug on the original planks, even after the player starts changing the room.
                int left = floor == 1 ? 17 : 19;
                int top = floor == 1 ? 13 : 12;
                int width = floor == 1 ? 4 : 3;
                for (int y = top; y < top+4; y++)
                    for (int x = left; x < left+width; x++)
                    {
                        string tile;
                        if (!World.S.Floors.TryGetValue(DiveWorld.Cell(floor,x,y),out tile) || tile != "wood-planks")
                            g.ExcludeClip(new Rectangle(x*Unit,y*Unit,Unit,Unit));
                    }
                if (!KyotoRug(g,new Rectangle(left*Unit,top*Unit,width*Unit,4*Unit),floor==1 ? 3 : 0))
                {
                    Box(g,Color.FromArgb(176, floor == 1 ? Color.Maroon : Color.DarkSlateBlue),left*Unit,top*Unit,width*Unit,4*Unit);
                    using (Pen trim = new Pen(Color.BurlyWood, 3))
                        for (int i = 7; i < 20; i+=9) g.DrawRectangle(trim,left*Unit+i,top*Unit+i,width*Unit-2*i,4*Unit-2*i);
                }
                Took(StageRoom,lap);
            }
            else if (floor >= 7 && floor<12)
            {
                Color rug = new[] { Color.DarkOliveGreen, Color.Maroon, Color.SaddleBrown, Color.Teal, Color.DarkSlateBlue }[floor-7];
                if (!KyotoRug(g,new Rectangle(19*Unit,14*Unit,3*Unit,4*Unit),
                    new[]{4,2,3,1,5}[floor-7]))
                {
                    Box(g, Color.FromArgb(178,rug), 19*Unit,14*Unit,3*Unit,4*Unit);
                    using (Pen trim = new Pen(Color.BurlyWood, 3))
                        for (int i = 7; i < 20; i+=9) g.DrawRectangle(trim,19*Unit+i,14*Unit+i,3*Unit-2*i,4*Unit-2*i);
                }
                Took(StageRoom,lap);
            }
            g.Restore(state);
        }
    }
}
