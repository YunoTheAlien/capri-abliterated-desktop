using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // Blend at the shore using the same fraction as the camera and feet.
        // This also runs backwards when a partially completed step reverses.
        internal float Immersion(int at,int previous)
        {
            float end=World.InWater(at) ? 1f : 0f;
            if (at==World.S.Her && !World.Together) return end;
            if (World.StepLeft<=0 || DiveWorld.Distance(at,previous)!=1) return end;
            float t=(float)(World.StepLeft/World.StepSpan);
            t=t*t*(3-2*t);
            return end+((World.InWater(previous) ? 1f : 0f)-end)*t;
        }

        private static float Stroke(int tick,bool moving)
        {
            return (float)Math.Sin(tick*(moving ? .36 : .15));
        }

        private static GraphicsState Waterline(Graphics g,int x,int feet,int cell,float depth,int tick,bool moving,
            out int line,out int bob)
        {
            line=feet;
            bob=0;
            if (depth<=0) return null;
            float stroke=Stroke(tick,moving);
            bob=(int)(cell*depth*(.08f+.035f*stroke));
            line=feet-(int)(cell*depth*.34f);
            int radius=Math.Max(2,(int)(cell*.39f*depth));
            Oval(g,Color.FromArgb(92,5,44,59),x-radius,line-cell/12,2*radius,cell/5);
            using (Pen rim=new Pen(Color.FromArgb((int)(170*depth),164,240,255),Math.Max(1,cell/40f)))
                g.DrawArc(rim,x-radius,line-cell*.11f,2*radius,cell*.22f,188,164);
            GraphicsState state=g.Save();
            RectangleF clip=g.VisibleClipBounds;
            clip.Height=Math.Max(0,line-clip.Top);
            g.SetClip(clip,CombineMode.Intersect);
            return state;
        }

        private static void Wake(Graphics g,GraphicsState state,int x,int line,int cell,float depth,int tick,int facing,bool moving)
        {
            if (state==null) return;
            g.Restore(state);
            float radius=cell*depth*(.37f+.035f*Stroke(tick,moving));
            using (Pen foam=new Pen(Color.FromArgb((int)(217*depth),203,252,255),Math.Max(1,cell/36f)))
            {
                g.DrawArc(foam,x-radius,line-cell*.08f,radius*2,cell*.17f,3,174);
                g.DrawLine(foam,x-radius*.65f,line,x+radius*.65f,line);
                for (int i=0;i<2;i++)
                {
                    float cycle=((tick&0x7fff)%(moving ? 18 : 46))/(moving ? 18f : 46f);
                    cycle=(cycle+i*.5f)%1f;
                    float spread=radius*(1+cycle*.72f);
                    float trail=moving ? cycle*cell*.36f : 0;
                    float cx=x+(facing==1 ? -trail : facing==3 ? trail : 0);
                    float cy=line+(facing==2 ? -trail : facing==0 ? trail : 0);
                    foam.Color=Color.FromArgb((int)(185*depth*(1-cycle)),196,247,255);
                    g.DrawArc(foam,cx-spread,cy-spread*.31f,spread*2,spread*.62f,16,134);
                    g.DrawArc(foam,cx-spread,cy-spread*.31f,spread*2,spread*.62f,203,140);
                }
            }
        }

        // Reuse the cabinet fronts while keeping the slab clear for placed items.
        private void Worktop(Graphics g,string kind,Bitmap image,int width,bool left,bool right)
        {
            Bitmap slab=Picture("neoni-straight-counter");
            if (slab==null) return;
            int start=left ? 32 : 25, end=right ? 223 : 230;
            int depth=kind=="neoni-straight-counter" || kind=="neoni-sink-counter" ? 35 : 44;
            g.DrawImage(slab,new Rectangle(0,0,width,depth),Rectangle.FromLTRB(start,8,end,83),GraphicsUnit.Pixel);
            Rectangle lip=new Rectangle(0,depth,width,Unit-depth);
            if (kind=="neoni-clinic-reception")
                g.DrawImage(image,lip,new Rectangle(31,85,193,34),GraphicsUnit.Pixel);
            else if (kind=="neoni-cafe-service-counter")
                g.DrawImage(image,lip,new Rectangle(68,99,255,21),GraphicsUnit.Pixel);
            else g.DrawImage(slab,lip,Rectangle.FromLTRB(start,83,end,119),GraphicsUnit.Pixel);
        }

        // A pond cell depends only on its immediate neighbours. Low bits are
        // open water N E S W. High bits mark a dry corner NW NE SE SW.
        private int PondShape(int at,int mask,int moving,HashSet<int> preview)
        {
            int shape=mask;
            for(int d=0;d<4;d++)
            {
                int prev=(d+3)%4;
                if ((mask&(1<<d))==0 || (mask&(1<<prev))==0) continue;
                int a=at+DiveWorld.Steps[d],b=at+DiveWorld.Steps[prev];
                if ((World.WaterMask(a,DiveWorld.PondTile,moving,preview)&(1<<prev))==0 ||
                    (World.WaterMask(b,DiveWorld.PondTile,moving,preview)&(1<<d))==0)
                    shape|=16<<d;
            }
            return shape;
        }

        // Distance to a dry edge, with a quarter-circle at the outside of
        // each bend. The opposite bank can also be a diagonal island.
        private static int PondDistance(int shape,int x,int y)
        {
            int right=Unit-1-x,bottom=Unit-1-y;
            int shore=Unit;
            if ((shape&1)==0) shore=y;
            if ((shape&2)==0) shore=Math.Min(shore,right);
            if ((shape&4)==0) shore=Math.Min(shore,bottom);
            if ((shape&8)==0) shore=Math.Min(shore,x);
            int dx=(shape&8)==0 ? x : Unit,dy=(shape&1)==0 ? y : Unit;
            if ((shape&2)==0) dx=Math.Min(dx,right);
            if ((shape&4)==0) dy=Math.Min(dy,bottom);
            int radius=(shape&10)==0 || (shape&5)==0 ? 31 : 60;
            if (dx<radius && dy<radius)
                shore=radius-(int)Math.Sqrt((radius-dx)*(radius-dx)+(radius-dy)*(radius-dy));
            if ((shape&16)!=0) shore=Math.Min(shore,(int)Math.Sqrt(x*x+y*y));
            if ((shape&32)!=0) shore=Math.Min(shore,(int)Math.Sqrt(right*right+y*y));
            if ((shape&64)!=0) shore=Math.Min(shore,(int)Math.Sqrt(right*right+bottom*bottom));
            if ((shape&128)!=0) shore=Math.Min(shore,(int)Math.Sqrt(x*x+bottom*bottom));
            return shore;
        }

        private readonly Dictionary<int,KeyValuePair<int,Bitmap>> pondParts=new Dictionary<int,KeyValuePair<int,Bitmap>>();
        private readonly HashSet<int> gardenWater=new HashSet<int>();

        private void ClearPonds()
        {
            foreach(var part in pondParts.Values) part.Value.Dispose();
            pondParts.Clear();
            gardenWater.Clear();
        }

        private static bool Lotus(int hash) { return (hash>>10)%8==0; }

        private Bitmap PondPart(int at,int shape)
        {
            KeyValuePair<int,Bitmap> old;
            if (pondParts.TryGetValue(at,out old) && old.Key==shape) return old.Value;
            int u=DiveWorld.X(at),v=DiveWorld.Y(at),hash=DiveWorld.Scatter(u,v,83);
            int[] grain=WaterGrain();
            var image=old.Value ?? new Bitmap(Unit,Unit,PixelFormat.Format32bppArgb);
            var data=image.LockBits(new Rectangle(0,0,Unit,Unit),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try
            {
                var pixels=new int[Unit*Unit];
                for(int j=0;j<Unit;j++)
                    for(int i=0;i<Unit;i++)
                    {
                        int shore=PondDistance(shape,i,j);
                        if (shore<=0) continue;
                        int x=u*Unit+i,y=v*Unit+j;
                        int depth=shore-11+(Noise(x+73,y,6)-128)/18;
                        // Narrow arms still have a dark channel. Feather the
                        // earth into the actual floor underneath this cell.
                        int color=WaterColour(x,y,depth>0 ? depth*3/2 : depth,true,grain);
                        if (shore<8) color=(color&0xffffff)|((int)((uint)color>>24)*shore/8<<24);
                        pixels[j*Unit+i]=color;
                    }
                System.Runtime.InteropServices.Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
            }
            finally { image.UnlockBits(data); }
            using (Graphics brush=Graphics.FromImage(image))
            {
                brush.PixelOffsetMode=PixelOffsetMode.Half;
                int mask=shape&15;
                bool small=mask==0;
                if (small || Lotus(hash))
                {
                    bool flower=small || (hash&8)!=0;
                    int w=small ? 31 : flower ? 46+hash%12 : 29+hash%9;
                    int cx=small ? 32 : w/2+2+(hash>>5)%(61-w);
                    int cy=small ? 43 : (mask&4)==0 ? 41 : 44+(hash>>8)%15;
                    Waterside(brush,flower ? 3 : 4,cx,cy,w,(hash&1)!=0);
                }
                // Cluster rocks and foliage on exposed banks only. Their
                // roots stay within the plot, even on a single-square pond.
                if ((mask&1)==0 && hash%3==0)
                    Waterside(brush,2,22+hash%20,21,21+(hash>>6)%11,(hash&1)!=0);
                if ((mask&4)==0 && (hash%4!=0 || small))
                {
                    bool west=(mask&8)==0 || (mask&2)!=0 && (hash&1)==0;
                    int cx=west ? 18 : 46;
                    Waterside(brush,0,cx,61,31,west);
                    if (!small && !Lotus(hash) && hash%3!=0)
                        Waterside(brush,(hash&4)==0 ? 1 : 5,west ? 25 : 39,59,31+(hash>>6)%16,!west);
                }
                else if ((mask&10)!=10 && hash%3!=0)
                {
                    bool west=(mask&8)==0;
                    Waterside(brush,(hash&2)==0 ? 0 : 2,west ? 14 : 50,39+hash%14,27,west);
                    if ((hash&4)!=0) Waterside(brush,1,west ? 17 : 47,43,31,!west);
                }
            }
            pondParts[at]=new KeyValuePair<int,Bitmap>(shape,image);
            return image;
        }

        private void PondGlints(Graphics g,Rectangle visible,int cell,int tick)
        {
            if (gardenWater.Count==0) return;
            var state=g.Save();
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            using (var pen=new Pen(Color.LightCyan,1.2f))
                foreach(int p in gardenWater)
                {
                    int x=DiveWorld.X(p),y=DiveWorld.Y(p);
                    if (!visible.Contains(x,y)) continue;
                    int hash=DiveWorld.Scatter(x,y,83);
                    if (Lotus(hash) || (hash&3)==0) continue;
                    int phase=(tick+(hash>>4))&127;
                    if (phase<86) Glint(g,pen,x*Unit+23+(hash>>12)%8,y*Unit+24+(hash>>8)%14,phase,hash);
                }
            g.Restore(state);
        }

        // Each tile draws only the exposed bank. The same path works for inside
        // corners of an L, missing squares in an island and isolated water.
        internal void WaterTile(Graphics g,string kind,int at,Rectangle box,int moving,HashSet<int> preview=null)
        {
            int mask=at==0 ? 0 : World.WaterMask(at,kind,moving,preview);
            if (kind==DiveWorld.PondTile)
            {
                Bitmap part=PondPart(at,PondShape(at,mask,moving,preview));
                if (box.Width==Unit && box.Height==Unit) g.DrawImageUnscaled(part,box.Location);
                else g.DrawImage(part,box);
                if (at!=0 && (mask&1)==0 && mask!=0)
                {
                    int seed=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),117);
                    if ((seed&7)==0 || (mask&10)!=10)
                    {
                        var state=g.Save();
                        g.TranslateTransform(box.X,box.Y);
                        g.ScaleTransform(box.Width/(float)Unit,box.Height/(float)Unit);
                        int cx=(mask&8)==0 ? 39 : (mask&2)==0 ? 25 : 30;
                        Waterside(g,0,cx,22,37+(seed>>8)%12,(seed&1)==0);
                        Waterside(g,(seed&4)==0 ? 1 : 5,cx,15,33+(seed>>6)%15,(seed&2)==0);
                        g.Restore(state);
                    }
                }
                return;
            }
            const int radius=6;
            int hash=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),71);
            GraphicsState saved=g.Save();
            g.SetClip(box,CombineMode.Intersect);
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/(float)Unit,box.Height/(float)Unit);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using (GraphicsPath fill=new GraphicsPath())
            using (GraphicsPath bank=new GraphicsPath())
            {
                // Work clockwise from the top left corner in local coordinates.
                for (int d=0;d<4;d++)
                {
                    int prev=(d+3)%4, next=(d+1)%4;
                    bool open=(mask&(1<<d))==0, before=(mask&(1<<prev))==0, after=(mask&(1<<next))==0;
                    using (GraphicsPath part=new GraphicsPath())
                    using (Matrix turn=new Matrix())
                    {
                        turn.RotateAt(d*90,new PointF(Unit/2,Unit/2));
                        if (open && before) part.AddArc(6,6,2*radius,2*radius,180,90);
                        else if (!open && !before)
                        {
                            int a=at+DiveWorld.Steps[d], b=at+DiveWorld.Steps[prev];
                            // The two neighbours must also connect across the diagonal.
                            if ((World.WaterMask(a,kind,moving,preview)&(1<<prev))==0 ||
                                (World.WaterMask(b,kind,moving,preview)&(1<<d))==0)
                                part.AddArc(-6,-6,12,12,90,-90);
                        }
                        if (open) part.AddLine(before ? 6+radius : 0,6,after ? Unit-6-radius : Unit,6);
                        if (part.PointCount!=0)
                        {
                            part.Transform(turn);
                            bank.AddPath(part,false);
                            fill.AddPath(part,true);
                        }
                        else
                        {
                            Point[] corner={new Point(before ? 6 : 0,0)};
                            turn.TransformPoints(corner);
                            fill.AddLine(corner[0],corner[0]);
                        }
                    }
                }
                fill.CloseFigure();
                GraphicsState surface=g.Save();
                g.SetClip(fill,CombineMode.Intersect);
                Box(g,Color.FromArgb(27,155,187),0,0,Unit,Unit);
                Bitmap texture=Picture("shallow-water");
                if (texture!=null)
                {
                    int x=DiveWorld.X(at)%3, y=DiveWorld.Y(at)%3;
                    g.DrawImage(texture,new Rectangle(0,0,Unit,Unit),new Rectangle(2+x*62,2+y*62,62,62),GraphicsUnit.Pixel);
                    Box(g,Color.FromArgb(191,10,164,207),0,0,Unit,Unit);
                }
                using (Pen ripple=new Pen(Color.FromArgb(121,178,250,255),1.4f))
                    for (int i=0;i<3;i++)
                    {
                        int x=10+(hash>>(i*4))%27, y=11+i*15+(hash>>(i*5))%10;
                        g.DrawBezier(ripple,x,y,x+6,y-3,x+10,y+2,x+15,y-1);
                    }
                g.Restore(surface);
                if (bank.PointCount!=0)
                {
                    using (Pen shade=new Pen(Color.FromArgb(138,9,35,36),13))
                    using (Pen rim=new Pen(Color.FromArgb(76,93,109),10))
                    using (Pen trim=new Pen(Color.FromArgb(216,219,206),7))
                    using (Pen detail=new Pen(Color.FromArgb(121,154,164),6))
                    {
                        detail.DashPattern=new float[] {.25f,3};
                        g.DrawPath(shade,bank);
                        g.DrawPath(rim,bank);
                        g.DrawPath(trim,bank);
                        g.DrawPath(detail,bank);
                    }
                }
            }
            g.Restore(saved);
        }
    }
}
