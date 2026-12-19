using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // Tight bounds keep the bottom of each object planted on its tile.
        private static readonly Rectangle[] MineFrames = {
            Rectangle.FromLTRB(0,6,310,310), Rectangle.FromLTRB(316,8,628,310),
            Rectangle.FromLTRB(632,0,939,310), Rectangle.FromLTRB(943,0,1254,310),
            Rectangle.FromLTRB(2,318,312,615), Rectangle.FromLTRB(317,325,628,615),
            Rectangle.FromLTRB(630,319,938,615), Rectangle.FromLTRB(945,317,1253,615),
            Rectangle.FromLTRB(1,632,309,922), Rectangle.FromLTRB(313,625,630,929),
            Rectangle.FromLTRB(632,676,936,913), Rectangle.FromLTRB(956,628,1244,930),
            Rectangle.FromLTRB(5,977,309,1243), Rectangle.FromLTRB(349,941,539,1249),
            Rectangle.FromLTRB(623,934,940,1248), Rectangle.FromLTRB(944,957,1254,1246)
        };

        private void Formation(Graphics g,int id,int x,int y,int width,int height)
        {
            Bitmap art=Picture("mine");
            if (art!=null)
                g.DrawImage(art,new Rectangle(x-width/2,y-height,width,height),MineFrames[id],GraphicsUnit.Pixel);
            else
            {
                // Older local art packs still need visible solid obstacles.
                Bitmap old=Picture("grotto");
                if (old==null) return;
                int frame=id==7 ? 10 : id==15 ? 14 : id;
                g.DrawImage(old,new Rectangle(x-width/2,y-height,width,height),
                    new Rectangle(frame%4*313+12,frame/4*313+10,285,280),GraphicsUnit.Pixel);
            }
        }

        private static void Shine(Graphics g, int x, int y, Color light, int radius)
        {
            using (GraphicsPath circle = new GraphicsPath())
            {
                circle.AddEllipse(x-radius,y-radius,radius*2,radius*2);
                using (PathGradientBrush glow = new PathGradientBrush(circle))
                {
                    glow.CenterColor = light;
                    glow.SurroundColors = new[] { Color.FromArgb(0,light) };
                    g.FillPath(glow,circle);
                }
            }
        }

        // Bake the town's dirt grain and broken gravel into the room once on entry.
        private void MineFloor(Graphics g,Rectangle b)
        {
            int width=b.Width*Unit,height=b.Height*Unit;
            int[] gritMap=KyotoSamples(1);
            Color dust=floor==4 ? Color.FromArgb(77,81,67) :
                floor==5 ? Color.FromArgb(96,71,52) : Color.FromArgb(75,65,72);
            using (var bed=new Bitmap(width,height))
            {
                int[] row=new int[width];
                var data=bed.LockBits(new Rectangle(0,0,width,height),System.Drawing.Imaging.ImageLockMode.WriteOnly,bed.PixelFormat);
                try
                {
                    for (int y=0;y<height;y++)
                    {
                        int v=y+floor*531;
                        for (int x=0;x<width;x++)
                        {
                            int grain=(DiveWorld.Scatter(x,v,96)&31)-15;
                            int patch=Noise(x,v,6)-128,grit=Noise(x+31,v,3)-128;
                            int wet=Math.Max(0,(grit-patch-54)/5);
                            int value=patch/6+grit/9+grain*2/3+Gravel(x,v,53+grit/3);
                            if (gritMap!=null) value+=(((gritMap[(v&255)*256+(x&255)]>>8)&255)-134)/2;
                            int red=Math.Max(0,dust.R+value-wet);
                            int green=Math.Max(0,dust.G+value-wet/3);
                            int blue=Math.Max(0,dust.B+value+wet/3);
                            row[x]=unchecked((int)0xff000000)|(red<<16)|(green<<8)|blue;
                        }
                        System.Runtime.InteropServices.Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),width);
                    }
                }
                finally { bed.UnlockBits(data); }
                g.DrawImageUnscaled(bed,0,0);
            }
        }

        private static void Rail(Graphics g,int x,int y)
        {
            for (int i=0;i<Unit;i+=32)
            {
                int seed=DiveWorld.Scatter(x+i,y,14);
                int a=x+i+8+seed%4,b=y+10+(seed>>6&3);
                Box(g,Color.FromArgb(128,19,13,11),a-2,b+3,16,48);
                Box(g,Color.FromArgb(87+seed%23,56+seed%17,39),a,b,12,47);
                Box(g,Color.FromArgb(136,164,122,76),a,b,2,46);
                for (int k=0;k<13;k++)
                {
                    int fleck=DiveWorld.Scatter(a,b,k);
                    Box(g,Color.FromArgb(70,32,22,15),a+fleck%12,b+(fleck>>6)%32,1,3+(fleck>>13)%12);
                }
            }
            for (int i=16;i<=46;i+=30)
            {
                // Shadow, foot, web and polished running surface.
                Box(g,Color.FromArgb(145,22,15,11),x,y+i+5,Unit,9);
                Box(g,Color.FromArgb(51,37,31),x,y+i,Unit,11);
                Box(g,Color.FromArgb(122,89,65),x,y+i+8,Unit,2);
                Box(g,Color.FromArgb(94,71,55),x,y+i+3,Unit,4);
                Box(g,Color.FromArgb(149,136,111),x,y+i,Unit,4);
                Box(g,Color.FromArgb(214,198,168),x,y+i,Unit,1);
                for (int j=0;j<Unit;j+=4)
                {
                    int seed=DiveWorld.Scatter(x+j,y+i,97);
                    Box(g,Color.FromArgb(seed%100,74,39,20),x+j,y+i,4,6);
                    if (j%32==12)
                    {
                        Box(g,Color.FromArgb(48,33,26),x+j,y+i+7,5,5);
                        Box(g,Color.FromArgb(156,124,86),x+j,y+i+7,3,2);
                    }
                }
            }
        }

        private static readonly Rectangle[] CreatureFrames={
            Rectangle.FromLTRB(142,43,409,310),Rectangle.FromLTRB(592,71,900,326),Rectangle.FromLTRB(1071,12,1444,288),
            Rectangle.FromLTRB(100,397,430,622),Rectangle.FromLTRB(583,377,896,639),Rectangle.FromLTRB(1000,351,1505,627),
            Rectangle.FromLTRB(151,713,386,962),Rectangle.FromLTRB(583,750,865,964),Rectangle.FromLTRB(1094,696,1401,957)
        };

        // The warning belongs to the square, even after the player moves.
        // Keep the outer marks visible on both sides of a standing character.
        private void LandingWarning(Graphics g,DiveWorld.Hop hop,int cell)
        {
            int x=DiveWorld.X(hop.Target)*cell,y=DiveWorld.Y(hop.Target)*cell;
            float age=hop.Age+World.LifeFraction;
            float progress=Math.Min(1,age/(hop.Windup+DiveWorld.Hop.Flight));
            Color ink=age<hop.Windup ? Neon.Amber : Neon.Rose;
            int weight=Math.Max(2,cell/22);
            var rim=new Rectangle(x+1,y+cell/2,cell-2,cell/2);
            Oval(g,Color.FromArgb(45,Neon.Rose),rim.X,rim.Y,rim.Width,rim.Height);
            using (var outline=new Pen(Color.FromArgb(205,Neon.Ground),weight+2))
            using (var bright=new Pen(ink,weight))
            {
                g.DrawEllipse(outline,rim);
                g.DrawArc(bright,rim,-90,Math.Max(2,progress*360));
                int arm=cell/6;
                for (int side=0;side<2;side++)
                {
                    int a=x+(side==0 ? 2 : cell-2),b=a+(side==0 ? arm : -arm);
                    g.DrawLine(outline,a,y+arm,a,y+2);
                    g.DrawLine(outline,a,y+2,b,y+2);
                    g.DrawLine(bright,a,y+arm,a,y+2);
                    g.DrawLine(bright,a,y+2,b,y+2);
                }
            }
        }

        // Paint the ground pass under both travellers. Only the body lifts.
        private void CaveCreatures(Graphics g,int cell,int tick,bool groundPass)
        {
            foreach (var pair in World.S.Monsters)
            {
                int at=pair.Key;
                if (DiveWorld.Z(at)!=floor) continue;
                DiveWorld.Hop hop;
                World.Hops.TryGetValue(at,out hop);
                int x=DiveWorld.X(at)*cell,y=DiveWorld.Y(at)*cell;
                bool active=hop!=null && hop.Target!=0;
                float travel=hop==null ? 0 : hop.Travel(World.LifeFraction);
                if (travel>0)
                {
                    int to=active ? hop.Target : hop.Rebound;
                    x+=(int)Math.Round((DiveWorld.X(to)-DiveWorld.X(at))*cell*travel);
                    y+=(int)Math.Round((DiveWorld.Y(to)-DiveWorld.Y(at))*cell*travel);
                }
                float arc=4*travel*(1-travel);
                int feet=y+cell;
                if (groundPass)
                {
                    int shade=(int)(cell*(.74f-.26f*arc));
                    Oval(g,Color.FromArgb((int)(115-50*arc),10,10,22),x+(cell-shade)/2,feet-cell/6,shade,cell/5);
                    if (active && hop.Attack) LandingWarning(g,hop,cell);
                    continue;
                }
                float rise=!active ? .14f : floor==6 ? .10f : floor==5 ? .29f : .58f;
                int lift=(int)Math.Round(cell*rise*arc);
                int pose=travel>0 ? 2 : active ? 1 : 0;
                float wind=active ? Math.Min(1,(hop.Age+World.LifeFraction)/hop.Windup) : 0;
                int top=Monster(g,x,feet-lift,cell,pose,tick+at,wind,hop!=null && hop.Left);
                if (hop==null && pair.Value>=floor-2) continue;
                // Never sweep a bar across a traveller's face during contact.
                if (travel>0 && (hop.Attack || hop.Rebound!=0)) continue;
                int width=cell*2/3,barX=x+(cell-width)/2,barY=top-7;
                Box(g,Neon.Ground,barX-1,barY-1,width+2,6);
                Box(g,Neon.Rose,barX,barY,width*Math.Min(pair.Value,floor-2)/(floor-2),4);
                if (active && travel==0 && (hop.Attack || hop.Alert))
                {
                    int cx=x+cell/2;
                    Color alert=hop.Attack ? Neon.Rose : Neon.Amber;
                    Oval(g,Neon.Ground,cx-10,barY-23,20,20);
                    Box(g,alert,cx-2,barY-20,4,9);
                    Box(g,alert,cx-2,barY-9,4,3);
                }
            }
        }

        private int Monster(Graphics g,int x,int feet,int cell,int pose,int tick,float wind,bool left)
        {
            Bitmap sheet=Picture("critters");
            if (sheet==null) { Sprite(g,3,new Rectangle(x,feet-cell,cell,cell)); return feet-cell; }
            float sway=(float)Math.Sin((tick+World.LifeFraction)*.18)*cell*.055f;
            bool waiting=pose==1;
            if (floor==5)
            {
                if (pose==0 && tick%12<5) pose=1;
                feet-=cell/9+(int)(waiting ? cell*.13f*(1-wind) : sway);
            }
            Rectangle src=CreatureFrames[(6-floor)*3+pose];
            int width=floor==5 ? cell*(pose==2 ? 15 : 12)/10 : floor==6 ? cell*11/10 : cell*9/10;
            int height=Math.Min(cell,width*src.Height/src.Width);
            if (waiting) height-=(int)(wind*height*.12f);
            else if (pose==0 && floor==4) height-=(int)sway;
            int top=feet-height;
            GraphicsState saved=g.Save();
            g.TranslateTransform(x+cell/2,top);
            if (left) g.ScaleTransform(-1,1);
            g.DrawImage(sheet,new Rectangle(-width/2,0,width,height),src,GraphicsUnit.Pixel);
            g.Restore(saved);
            return top;
        }

        private void GlowPool(Graphics g, Random rng)
        {
            // Follow the water footprint with a continuous shoreline, independent of tile seams.
            PointF[] rim = {
                new PointF(8.1f,8.3f), new PointF(9.6f,7.74f), new PointF(10.4f,7.09f),
                new PointF(11.73f,6.91f), new PointF(12.24f,6.06f), new PointF(15.7f,6.03f),
                new PointF(16.2f,6.97f), new PointF(17.72f,7.05f), new PointF(18.83f,8.2f),
                new PointF(18.91f,9.84f), new PointF(17.92f,10.42f), new PointF(16.7f,11.84f),
                new PointF(15.3f,12.1f), new PointF(14.82f,12.85f), new PointF(13.2f,12.86f),
                new PointF(12.87f,12.04f), new PointF(11.09f,11.83f), new PointF(10.53f,11.1f),
                new PointF(8.2f,10.8f)
            };
            for (int i = 0; i < rim.Length; i++) rim[i] = new PointF(rim[i].X*Unit,rim[i].Y*Unit);
            using (GraphicsPath shore = new GraphicsPath())
            {
                shore.AddClosedCurve(rim,.38f);
                using (Pen bank = new Pen(Color.FromArgb(134,25,24,20),12))
                using (Pen light = new Pen(Color.FromArgb(92,104,176,155),3))
                using (PathGradientBrush water = new PathGradientBrush(shore))
                {
                    water.CenterColor = Color.FromArgb(12,35,51);
                    water.SurroundColors = new[] { Color.FromArgb(28,93,92) };
                    g.DrawPath(bank,shore);
                    g.FillPath(water,shore);
                    g.DrawPath(light,shore);
                }
                GraphicsState state = g.Save();
                g.SetClip(shore,CombineMode.Intersect);
                Bitmap surface=Picture("shallow-water");
                if (surface!=null)
                {
                    using(var tint=new System.Drawing.Imaging.ImageAttributes())
                    {
                        var matrix=new System.Drawing.Imaging.ColorMatrix();
                        matrix.Matrix33=.21f;
                        tint.SetColorMatrix(matrix);
                        g.DrawImage(surface,new Rectangle(7*Unit,5*Unit,13*Unit,9*Unit),0,0,surface.Width,surface.Height,GraphicsUnit.Pixel,tint);
                    }
                }
                for (int i = 0; i < 140; i++)
                {
                    int x = rng.Next(8*Unit,19*Unit), y = rng.Next(6*Unit,13*Unit);
                    Box(g,Color.FromArgb(rng.Next(25,91),Color.Aquamarine),x,y,rng.Next(3,17),1);
                    if (i%7 == 0) Box(g,Color.FromArgb(98,Color.LightCyan),x+6,y+6,9,1);
                }
                g.Restore(state);
                for (int i = 0; i < rim.Length; i++)
                {
                    PointF a = rim[i], b = rim[(i+1)%rim.Length];
                    int count=1+(int)(Math.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Y-a.Y)*(b.Y-a.Y))/11);
                    for (int k = 0; k < count; k++)
                    {
                        float t = k/(float)count;
                        int x = (int)(a.X+(b.X-a.X)*t)+rng.Next(-4,5);
                        int y = (int)(a.Y+(b.Y-a.Y)*t)+rng.Next(-6,7);
                        int n = rng.Next(6,20);
                        if (k%4==0) Waterside(g,2,x,y+7,n+12,k==0);
                        else Formation(g,rng.Next(4),x,y+n/2,n+9,n);
                    }
                }
            }
        }

        // A single mask for the whole connected border. Smooth only a short
        // distance across tile corners so narrow entrances stay the same width.
        private sealed class BorderField
        {
            internal readonly int Width,Height;
            internal readonly byte[] Depth;

            internal BorderField(Rectangle b,int pitch,Func<int,int,bool> solid)
            {
                int n=Unit/pitch;
                Width=b.Width*n;
                Height=b.Height*n;
                Depth=new byte[Width*Height];
                var tiles=new int[b.Width+2,b.Height+2];
                for (int y=0;y<b.Height+2;y++)
                    for (int x=0;x<b.Width+2;x++)
                        tiles[x,y]=solid(b.Left+x-1,b.Top+y-1) ? 1 : 0;

                for (int y=0;y<Height;y++)
                    for (int x=0;x<Width;x++)
                    {
                        int i=(x+n/2)/n,j=(y+n/2)/n;
                        int u=(x+n/2)%n,v=(y+n/2)%n;
                        u=Math.Max(0,Math.Min(n,(u-n/2)*3/2+n/2));
                        v=Math.Max(0,Math.Min(n,(v-n/2)*3/2+n/2));
                        int top=tiles[i,j]*(n-u)+tiles[i+1,j]*u;
                        int bottom=tiles[i,j+1]*(n-u)+tiles[i+1,j+1]*u;
                        if (top*(n-v)+bottom*v<n*n/2) continue;
                        int k=y*Width+x;
                        int d=255;
                        if (x>0) d=Math.Min(d,Depth[k-1]+pitch);
                        if (y>0) d=Math.Min(d,Depth[k-Width]+pitch);
                        Depth[k]=(byte)d;
                    }
                for (int y=Height-1;y>=0;y--)
                    for (int x=Width-1;x>=0;x--)
                    {
                        int k=y*Width+x,d=Depth[k];
                        if (x+1<Width) d=Math.Min(d,Depth[k+1]+pitch);
                        if (y+1<Height) d=Math.Min(d,Depth[k+Width]+pitch);
                        Depth[k]=(byte)d;
                    }
            }
        }

        // Fracture planes are shared across tiles. The two nearest centres
        // define the joint, and the light catches one side of each break.
        private static int RockFace(int x,int y,int salt)
        {
            int first=int.MaxValue,second=int.MaxValue,dx=0,dy=0,stone=0;
            int col=x>>4,row=y>>4;
            for (int j=row-1;j<=row+1;j++)
                for (int i=col-1;i<=col+1;i++)
                {
                    int h=DiveWorld.Scatter(i,j,salt);
                    int a=x-i*16-2-h%13,b=y-j*16-2-(h>>8)%13;
                    int distance=a*a+b*b+(h>>16)%64;
                    if (distance<first)
                    {
                        second=first; first=distance; dx=a; dy=b; stone=h;
                    }
                    else if (distance<second) second=distance;
                }
            int seam=second-first;
            int bevel=seam<19 ? -61 : seam<44 ? (dx+dy<0 ? 29 : -30) : 0;
            int cut=dx*3+dy+(stone>>9)%13-6;
            int plane=cut<0 ? 10 : -13;
            if (dy*2-dx< -6) plane+=19;
            return (stone>>14)%30-15+bevel+plane-dx-dy-Math.Abs(dx-dy)/2;
        }

        // Isolated crystals stay separate. Join touching deposits on one bed.
        private static bool CrystalSeam(int p)
        {
            char tile=DiveWorld.Terrain(p);
            if (tile!='c' && tile!='v') return false;
            foreach (int step in DiveWorld.Steps)
            {
                char neighbour=DiveWorld.Terrain(p+step);
                if (neighbour=='c' || neighbour=='v') return true;
            }
            return false;
        }

        private const int CaveFaceHeight=98;

        // Sample one continuous exposure in room coordinates. The margins
        // overlap so the edge of the art never makes a straight cut in a run.
        private sealed class CliffStone
        {
            private const int Width=1536,Height=1024,Overlap=32;
            private readonly int[] pixels=new int[Width*Height];

            internal CliffStone(Bitmap sheet)
            {
                var data=sheet.LockBits(new Rectangle(0,0,Width,Height),
                    System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    for (int y=0;y<Height;y++)
                        System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),pixels,y*Width,Width);
                }
                finally { sheet.UnlockBits(data); }
            }

            private static int Mix(int a,int b,int t)
            {
                int rb=((a&0xff00ff)*t+(b&0xff00ff)*(Overlap-t))>>5;
                int g=((a&0xff00)*t+(b&0xff00)*(Overlap-t))>>5;
                return (rb&0xff00ff)|(g&0xff00);
            }

            private int SampleRow(int x,int y)
            {
                int i=y*Width+x;
                return x<Overlap ? Mix(pixels[i],pixels[i+Width-Overlap],x) : pixels[i];
            }

            internal int At(int x,int y)
            {
                x=(x+Width-Overlap)%(Width-Overlap);
                y=(y+Height-Overlap)%(Height-Overlap);
                int c=SampleRow(x,y);
                return y<Overlap ? Mix(c,SampleRow(x,y+Height-Overlap),y) : c;
            }
        }

        private int CliffPixel(CliffStone stone,int x,int v,int depth,int rise,int lip,int distance,int grit,int grain)
        {
            // Shorter, broken planes along the crown and toe meet long
            // upright splits. The ground line and upper edge share one mask.
            bool face=lip<=0;
            int scale=floor==4 ? 16 : floor==5 ? 19 : 14;
            int tx=x*scale/10+floor*389+(Noise(x,v,6)-128)/8;
            int ty=v*scale/10;
            int rock=stone.At(tx,ty);
            int red=(rock>>16)&255,green=(rock>>8)&255,blue=rock&255;
            int light=(red+2*green+blue)/4;
            int value=light+grain/3+grit/12;
            if (face)
            {
                value=value*(83+Math.Min(29,rise/3))/100;
                if (rise<15) value-=32-rise*2;
                if (lip>=-4) value+=19;
                if (depth<9) value=value*(depth+5)/14;
            }
            else
            {
                if (lip<7) value+=26-lip*3;
                if (depth<5) value-=21;
            }
            int fade=Math.Min(100,Math.Max(0,124-distance*4+grit/9));
            int tone=Math.Min(217,Math.Max(0,value))*fade/100;
            // Wet slate, oxidised railway cut and deep violet crystal rock.
            int r=11+tone*(floor==4 ? 87 : floor==5 ? 101 : 92)/100;
            int g=10+tone*(floor==4 ? 99 : floor==5 ? 89 : 83)/100;
            int b=16+tone*(floor==4 ? 94 : floor==5 ? 73 : 102)/100;
            int iron=(red-blue)*tone/1150;
            return unchecked((int)0xff000000)|((r+iron)<<16)|(g<<8)|(b-iron);
        }

        private readonly List<KeyValuePair<Rectangle,Bitmap>> cliffSnow=new List<KeyValuePair<Rectangle,Bitmap>>();

        // The upper rim collects a drift. Below it, only exposed shelves
        // (a lit plane breaking into shadow below) catch smaller pockets.
        private unsafe void SnowLedges(Bitmap surface,int ox,int oy,int capDepth,Rectangle bounds)
        {
            int w=surface.Width,h=surface.Height;
            var cover=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var rect=new Rectangle(0,0,w,h);
            var source=surface.LockBits(rect,System.Drawing.Imaging.ImageLockMode.ReadOnly,surface.PixelFormat);
            try
            {
                var data=cover.LockBits(rect,System.Drawing.Imaging.ImageLockMode.WriteOnly,cover.PixelFormat);
                try
                {
                    var run=new int[w];
                    for (int j=0;j<h;j++)
                    {
                        byte* line=(byte*)source.Scan0+j*source.Stride;
                        int* output=(int*)((byte*)data.Scan0+j*data.Stride);
                        for (int i=0;i<w;i++)
                        {
                            byte* p=line+4*i;
                            if (p[3]<90) { run[i]=0; continue; }
                            int x=ox+i,y=oy+j,light=p[1],d=run[i]++;
                            int grain=DiveWorld.Scatter(x,y,491)&15;
                            int drift=(Noise(x,y,5)-128)/5+(Noise(x,y,3)-128)/12+grain/3;
                            int cap=capDepth<21 ? (capDepth+drift/5-d)*42 : (capDepth+drift-d)*12;
                            int step=0;
                            if (j+9<h && p[9*source.Stride+3]!=0)
                                step=(light-p[9*source.Stride+1]-20)*5+light-72+drift*2;
                            int alpha=Math.Min(242,Math.Max(cap,Math.Min(210,step)))*p[3]/255;
                            if (alpha<=0) continue;
                            int tone=Math.Min(229,137+light/3+grain+Math.Min(14,Math.Max(0,cap/8)));
                            output[i]=(alpha<<24)|(tone<<16)|((tone+12)<<8)|(tone+23);
                        }
                    }
                }
                finally { cover.UnlockBits(data); }
                cliffSnow.Add(new KeyValuePair<Rectangle,Bitmap>(
                    new Rectangle(ox-bounds.Left*Unit,oy-bounds.Top*Unit,w,h),cover));
            }
            catch { cover.Dispose(); throw; }
            finally { surface.UnlockBits(source); }
        }

        // Outdoors the top is sunlit turf. Group the actual saved squares
        // so a player's build can break the ridge in two without a seam.
        private void Headlands(Graphics g,Rectangle bounds)
        {
            long lap=Mark();
            var cells=new HashSet<int>();
            foreach (var pair in World.S.Pieces)
                if (World.RockEdge(pair.Key)) cells.Add(pair.Key);
            if (cells.Count==0) return;
            Bitmap sheet=Picture("crag");
            var stone=sheet!=null && sheet.Width==1536 && sheet.Height==1024 ? new CliffStone(sheet) : null;
            var queue=new Queue<int>();
            foreach (var pair in World.S.Pieces)
            {
                if (!cells.Remove(pair.Key)) continue;
                var group=new HashSet<int>();
                Rectangle b=Rectangle.Empty;
                queue.Enqueue(pair.Key);
                while (queue.Count>0)
                {
                    int p=queue.Dequeue();
                    group.Add(p);
                    var rect=new Rectangle(DiveWorld.X(p),DiveWorld.Y(p),1,1);
                    b=b.IsEmpty ? rect : Rectangle.Union(b,rect);
                    foreach (int d in DiveWorld.Steps) if (cells.Remove(p+d)) queue.Enqueue(p+d);
                    int x=rect.X*Unit,y=rect.Y*Unit;
                    Oval(g,Color.FromArgb(95,31,23,12),x-7,y+8,Unit+18,Unit+5);
                }
                b.Inflate(1,1);
                DrawBluff(g,b,group,stone,DiveWorld.MineBank(pair.Key),bounds);
            }
            Took(StageCliffs,lap);
        }

        private void DrawBluff(Graphics g,Rectangle b,HashSet<int> group,CliffStone stone,bool mountain,Rectangle bounds)
        {
            var field=new BorderField(b,1,(x,y)=>group.Contains(DiveWorld.Cell(3,x,y)));
            int w=field.Width,h=field.Height,ox=b.Left*Unit,oy=b.Top*Unit;
            int[] down=new int[w],row=new int[w];
            var tufts=new List<Point>();
            using (var brush=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var data=brush.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.WriteOnly,brush.PixelFormat);
                try
                {
                    for (int j=h-1;j>=0;j--)
                    {
                        int y=oy+j;
                        for (int i=0;i<w;i++)
                        {
                            int x=ox+i;
                            int grit=Noise(x,y,3)-128;
                            int u=i+(Noise(x,y,5)-128)/17+grit/48;
                            int v=j+(Noise(x,y,4)-128)/19+grit/45;
                            int depth=u<0 || u>=w || v<0 || v>=h ? 0 : field.Depth[v*w+u];
                            if (depth==0) { row[i]=down[i]=0; continue; }
                            int rise=++down[i],seed=DiveWorld.Scatter(x,y,726);
                            if (mountain)
                            {
                                row[i]=MountainStone(stone,x,y,depth,rise,grit,seed);
                                if (rise==12 && depth>=9 && x%53==8+DiveWorld.Scatter(x/53,b.Top,126)%32)
                                    tufts.Add(new Point(x,y+20));
                                continue;
                            }
                            int lip=rise-CaveFaceHeight-(Noise(x,y,6)-128)/10-grit/20;
                            int face=stone==null ? 86+RockFace(x,y/3,143) :
                                (stone.At(x*7/4+grit/43,y*3/2+grit/35)>>8)&255;
                            int shade=Math.Min(0,Math.Min(rise-14,depth-8))*3;
                            int light=Math.Max(0,Math.Min(183,face+grit/12+shade+(seed&15)-7+(lip>=-4 ? 17 : 0)));
                            int r=39+light,gc=32+light*88/100,blue=28+light*65/100;
                            int turf=Math.Min(16,Math.Max(0,Math.Min(depth-1,lip+grit/6+(seed&7))));
                            if (turf>0)
                            {
                                int leaf=Noise(x,y,5)/4+grit/6+seed%27;
                                r+=(55+leaf-r)*turf/16;
                                gc+=(68+leaf-gc)*turf/16;
                                blue+=(19+leaf/2-blue)*turf/16;
                            }
                            // Let the actual meadow show through the moss on the crown.
                            row[i]=((255-turf*10)<<24)|(r<<16)|(gc<<8)|blue;
                            if (rise==15 && depth>=10 && x%65==12+DiveWorld.Scatter(x/65,b.Top,125)%41)
                                tufts.Add(new Point(x,y+21));
                        }
                        System.Runtime.InteropServices.Marshal.Copy(row,0,IntPtr.Add(data.Scan0,j*data.Stride),w);
                    }
                }
                finally { brush.UnlockBits(data); }
                g.DrawImageUnscaled(brush,ox,oy);
                SnowLedges(brush,ox,oy,mountain ? 58 : 21,bounds);
            }
            foreach (Point p in tufts)
            {
                int seed=DiveWorld.Scatter(p.X,p.Y,903);
                EdgePatch(g,seed%(mountain ? 3 : 9),p.X,p.Y,46+(seed>>7)%50);
            }
        }

        // Lift the rock crown above the timber lintel and let broken slabs
        // continue up the slope. Only the forest bluffs carry a grass cap.
        private static int MountainStone(CliffStone stone,int x,int y,int depth,int rise,int grit,int seed)
        {
            int crown=rise-2*CaveFaceHeight+(Noise(x,y,6)-128)/4+grit/12;
            // Sample on a continuous plane. The undulating crest changes
            // the lighting, never the direction of the texture.
            int rock=stone==null ? 0 : stone.At(x*2+(Noise(x,y,5)-128)/12,y*2+grit/41);
            int light=stone==null ? 86+RockFace(x,y/3,143) : ((rock>>8)&255);
            int shadow=Math.Max(0,28-rise)*2+Math.Max(0,9-depth)*3;
            int tone=Math.Max(0,Math.Min(202,light+grit/14+(seed&7)-shadow+
                Math.Min(8,rise/10)+Math.Min(12,Math.Max(0,crown/3))));
            tone=tone*(80+Math.Min(20,rise/6))/100;
            int moss=Math.Max(0,Noise(x,y,5)-146)*Math.Min(20,Math.Max(0,crown))/150;
            int r=26+tone*94/100-moss,g=22+tone*89/100,b=21+tone*76/100-moss;
            return unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
        }

        // A back wall presents a tall face. The opposite lip drops into
        // shadow, clear of the actor's feet. Mineral beds have a solid top.
        private void CaveBrush(Graphics g,Rectangle bounds,bool mineral=false)
        {
            var mask=new BorderField(bounds,1,(x,y)=>{
                int p=DiveWorld.Cell(floor,x,y);
                char tile=DiveWorld.Terrain(p);
                return mineral ? CrystalSeam(p) : tile=='#' || tile=='U' || tile=='D';
            });
            int w=mask.Width,h=mask.Height;
            Bitmap sheet=mineral ? null : Picture("crag");
            var stone=sheet!=null && sheet.Width==1536 && sheet.Height==1024 ? new CliffStone(sheet) : null;
            var ledges=new System.Collections.Generic.List<Point>();
            var down=new int[w];
            var row=new int[w];
            var rim=new int[w];
            var lips=new int[w];
            var depths=new int[w];
            var rough=new int[w];
            var sample=new Point[w];
            using (var brush=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var data=brush.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.WriteOnly,brush.PixelFormat);
                try
                {
                    for (int y=h-1;y>=0;y--)
                    {
                        int v=y+floor*786;
                        for (int x=0;x<w;x++)
                        {
                            depths[x]=rim[x]=0;
                            if (!mineral && mask.Depth[y*w+x]>CaveFaceHeight+64)
                            {
                                down[x]=1000;
                                rim[x]=42;
                                row[x]=unchecked((int)0xff0b0a10);
                                continue;
                            }
                            int grit=Noise(x,v,3)-128;
                            int drift=Noise(x,v,5)-128, bend=Noise(x,v,4)-128;
                            int u=Math.Max(0,Math.Min(w-1,x+drift/16+grit/43));
                            int j=Math.Max(0,Math.Min(h-1,y+bend/17+grit/40));
                            int depth=mask.Depth[j*w+u];
                            if (depth==0) { row[x]=0; down[x]=0; continue; }
                            int vertical=down[x]=y==h-1 ? 1000 : down[x]+1;
                            // Grow upwards from the collision line. A narrow rib
                            // ends at its far edge before it can hide a walkway.
                            int height=(mineral ? 30 : CaveFaceHeight)+(Noise(x,v,6)-128)/9+grit/30;
                            int lip=vertical-height;
                            int distance=mineral ? 0 : Math.Min(depth,Math.Max(0,lip));
                            bool face=lip<=0;
                            int a=x+grit/50+drift/15;
                            int b=v+bend/23;
                            if (stone!=null)
                            {
                                // An inside corner can have a tall exposed column
                                // immediately beside a deep roof. Save both edges
                                // before shading so the lip can turn the corner.
                                rim[x]=distance;
                                lips[x]=lip;
                                depths[x]=depth;
                                rough[x]=grit;
                                sample[x]=new Point(a,b);
                                if (vertical==18 && depth>=13 && x>34 && x<w-34 &&
                                    x%96==24+DiveWorld.Scatter(x/96,floor,326)%48 &&
                                    DiveWorld.Scatter(x,y,floor)%3==0)
                                    ledges.Add(new Point(x,y+18));
                                continue;
                            }
                            if (distance>41) { row[x]=unchecked((int)0xff0b0a10); continue; }
                            int grain=(DiveWorld.Scatter(x,v,71)&31)-16;
                            int tilt=(Noise(x,v,6)-128)/7;
                            int facet=RockFace(a+b/9+tilt,face ? (mineral ? b*2/5 : b*2/7) : b+a/4,floor*61);
                            int tone=(face ? 57+vertical*30/height : 79)+facet+grain+grit/9;
                            if (face)
                            {
                                tone+=(Noise(a,v/4,2)-128)/6;
                                if (vertical<10) tone-=32-vertical*3;
                                if (lip>=-3) tone+=25;
                                tone=tone*Math.Min(12,depth+6)/12;
                            }
                            else if (lip<6) tone+=26;
                            else if (depth<6) tone-=20;
                            int fade=Math.Min(100,Math.Max(0,132-distance*4+grit/9));
                            tone=Math.Min(240,Math.Max(0,tone))*fade/100;
                            int r=11+tone,green=10+tone*(floor==4 ? 99 : 85)/100,blue=16+tone*(floor==6 ? 94 : 66)/100;
                            if (mineral)
                            {
                                int vein=Math.Max(0,18-Math.Abs(Noise(a+b/2,v,5)-126))*4;
                                r=19+tone*6/10;
                                green=15+tone*7/10+vein;
                                blue=27+tone*7/10+vein*3/4;
                            }
                            row[x]=unchecked((int)0xff000000)|(r<<16)|(green<<8)|blue;
                        }
                        if (stone!=null)
                        {
                            for (int x=1;x<w;x++) rim[x]=Math.Min(rim[x],rim[x-1]+1);
                            for (int x=w-2;x>=0;x--) rim[x]=Math.Min(rim[x],rim[x+1]+1);
                            for (int x=0;x<w;x++)
                            {
                                if (depths[x]==0) continue;
                                if (rim[x]>41) { row[x]=unchecked((int)0xff0b0a10); continue; }
                                int grain=(DiveWorld.Scatter(x,v,71)&31)-16;
                                row[x]=CliffPixel(stone,sample[x].X,sample[x].Y,depths[x],down[x],
                                    lips[x],rim[x],rough[x],grain);
                            }
                        }
                        System.Runtime.InteropServices.Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),w);
                    }
                }
                finally { brush.UnlockBits(data); }
                Rectangle room=DiveWorld.Bounds(floor);
                g.DrawImageUnscaled(brush,(bounds.X-room.X)*Unit,(bounds.Y-room.Y)*Unit);
                foreach (var foot in ledges)
                {
                    int seed=DiveWorld.Scatter(foot.X,foot.Y,floor+875);
                    EdgePatch(g,seed%3,foot.X,foot.Y+5,52+(seed>>5)%34);
                }
            }
        }

        private void Cavern(Graphics g, Rectangle b)
        {
            long lap=Mark();
            MineFloor(g,b);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if (floor==4) GlowPool(g,new Random(4127+floor));

            for (int y=b.Top;y<b.Bottom;y++)
                for (int x=b.Left;x<b.Right;x++)
                {
                    int p=DiveWorld.Cell(floor,x,y);
                    int u=(x-b.Left)*Unit,v=(y-b.Top)*Unit;
                    char tile=DiveWorld.Terrain(p);
                    if (tile=='#')
                    {
                        Shine(g,u+32,v+48,Color.FromArgb(178,11,10,13),78);
                    }
                    if (tile=='=' || tile=='t')
                        Rail(g,u,v);
                }

            CaveBrush(g,b);
            Rectangle seam=Rectangle.Empty;
            if (floor==6)
                for (int y=b.Top;y<b.Bottom;y++)
                    for (int x=b.Left;x<b.Right;x++)
                        if (CrystalSeam(DiveWorld.Cell(floor,x,y)))
                        {
                            var cell=new Rectangle(x-1,y-1,3,3);
                            seam=seam.IsEmpty ? cell : Rectangle.Union(seam,cell);
                        }
            if (!seam.IsEmpty) CaveBrush(g,seam,true);
            for (int y=b.Top;y<b.Bottom;y++)
                for (int x=b.Left;x<b.Right;x++)
                {
                    int p=DiveWorld.Cell(floor,x,y);
                    int u=(x-b.Left)*Unit+32,v=(y-b.Top+1)*Unit;
                    char tile=DiveWorld.Terrain(p);
                    int hash=DiveWorld.Scatter(x,y,floor);
                    if (tile=='#')
                    {
                        bool edge=false;
                        foreach (int step in DiveWorld.Steps)
                            if (DiveWorld.Terrain(p+step)!='#') { edge=true; break; }
                        if (!edge) continue;
                        bool foot=DiveWorld.Terrain(p+100)!='#';
                        if (foot && hash%3!=0)
                        {
                            int span=17+(hash>>8)%22;
                            Formation(g,hash%3==1 ? 2 : 8,u+(hash>>4)%28-14,v+4,span,span/2+3);
                        }
                        if (floor==4 && foot && hash%4==0)
                        {
                            Shine(g,u,v-12,Color.FromArgb(82,37,180,167),63);
                            Formation(g,hash%8==0 ? 4 : 5,u,v+7,47,40);
                        }
                        else if (floor==6 && foot && hash%5==0)
                        {
                            Shine(g,u,v-19,Color.FromArgb(88,142,88,206),76);
                            Formation(g,7,u,v+4,51,51);
                        }
                        continue;
                    }
                    if (tile=='U' || tile=='D')
                    {
                        // Set both frames into the continuous cliff. Only the
                        // threshold extends onto the walkable approach.
                        Shine(g,u,v-49,Color.FromArgb(230,12,9,10),81);
                        EdgePatch(g,0,u-45,v-2,66);
                        EdgePatch(g,2,u+46,v-3,60);
                        Flagstones(g,u-33,v-24,66,33);
                        Formation(g,tile=='U' ? 14 : 15,u,v-16,96,94);
                        Shine(g,u,v-36,Color.FromArgb(tile=='U' ? 92 : 35,248,158,55),72);
                    }
                    else if ("mpvctl".IndexOf(tile)>=0)
                    {
                        if (seam.Contains(x,y) && CrystalSeam(p))
                        {
                            bool peak=x==20 && y==14;
                            if (!peak && hash%4!=0 && tile!='v') continue;
                            int size=peak ? 124 : 29+(hash>>7)%35;
                            int cx=u+(hash>>13)%23-11, foot=v-10-(hash>>16)%16;
                            Shine(g,cx,foot-20,Color.FromArgb(120,peak ? Color.Turquoise : Color.MediumPurple),size);
                            var placement=g.Save();
                            g.TranslateTransform(cx,foot);
                            if ((hash&8)!=0) g.ScaleTransform(-1,1);
                            Formation(g,peak || (hash&16)!=0 ? 6 : 7,0,0,size,size*9/10);
                            g.Restore(placement);
                            continue;
                        }
                        Shine(g,u,v-15,Color.FromArgb(180,13,9,11),47);
                        if (tile=='l')
                        {
                            Shine(g,u,v-32,Color.FromArgb(168,255,149,42),122);
                            Formation(g,13,u,v,53,90);
                            Shine(g,u+16,v-55,Color.FromArgb(146,255,197,85),32);
                        }
                        else if (tile=='t')
                        {
                            Oval(g,Color.FromArgb(152,19,12,9),u-36,v-23,72,16);
                            Formation(g,12,u,v-14,78,71);
                        }
                        else
                        {
                            int sprite=tile=='m' ? 4 : tile=='p' ? 5 : tile=='v' || hash%3==0 ? 7 : 6;
                            if (sprite!=5) Shine(g,u,v-23,Color.FromArgb(93,sprite==7 ? Color.MediumPurple : Color.Turquoise),86);
                            int size=tile=='c' ? 73+hash%15 : 50+(hash>>6)%21;
                            var saved=g.Save();
                            g.TranslateTransform(u+hash%13-6,v+1);
                            if ((hash&1)!=0) g.ScaleTransform(-1,1);
                            Formation(g,sprite,0,0,size,size-5);
                            if (tile=='m' && hash%3==0) Formation(g,5,18,1,32,28);
                            g.Restore(saved);
                        }
                    }
                }
            Took(StageCave,lap);
        }

        private void DrawCavePiece(Graphics g, string kind, int x, int y)
        {
            if (kind=="up" || kind=="down" || kind.StartsWith("spent-")) return;
            if (Picture("mine")==null)
            {
                var square=new Rectangle(x,y,Unit,Unit);
                if (kind=="supplies" || kind=="empty-cache") DrawChest(g,square);
                else DrawPiece(g,kind,square);
                return;
            }
            int u=x+Unit/2,v=y+Unit-3;
            bool ore=kind=="ore",chest=kind=="supplies";
            Shine(g,u,v-9,Color.FromArgb(175,14,10,10),38);
            Oval(g,Color.FromArgb(107,19,13,11),u-26,v-11,52,13);
            if (ore || chest) Shine(g,u,v-24,Color.FromArgb(chest ? 117 : 66,255,164,44),chest ? 71 : 45);
            if (kind=="stone" || ore)
            {
                int hash=DiveWorld.Scatter(x/Unit,y/Unit,floor+87);
                var saved=g.Save();
                g.TranslateTransform(u,v);
                if ((hash&1)!=0) g.ScaleTransform(-1,1);
                int primary=ore ? 9 : (hash>>5)%3==0 ? 1 : 8;
                int w=43+(hash>>3)%14;
                Formation(g,primary,-2,0,w,36+(hash>>10)%14);
                if ((hash&6)!=0) Formation(g,hash%3,18,1,19+(hash>>15)%9,14+(hash>>18)%8);
                g.Restore(saved);
            }
            else if (chest || kind=="empty-cache") Formation(g,chest ? 10 : 11,u,v,56,chest ? 42 : 56);
            else DrawPiece(g,kind,new Rectangle(x,y,Unit,Unit));
        }
    }
}
