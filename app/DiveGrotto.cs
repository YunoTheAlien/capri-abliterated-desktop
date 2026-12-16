using System;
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
                int a=x+i+8+seed%4,b=y+2+(seed>>6&3);
                Box(g,Color.FromArgb(128,19,13,11),a-2,b,16,59);
                Box(g,Color.FromArgb(87+seed%23,56+seed%17,39),a,b,12,56);
                Box(g,Color.FromArgb(136,164,122,76),a,b,2,55);
                for (int k=0;k<13;k++)
                {
                    int fleck=DiveWorld.Scatter(a,b,k);
                    Box(g,Color.FromArgb(70,32,22,15),a+fleck%12,b+(fleck>>6)%42,1,3+(fleck>>13)%12);
                }
            }
            for (int i=11;i<60;i+=34)
            {
                Box(g,Color.FromArgb(155,22,15,11),x,y+i,Unit,9);
                Box(g,Color.FromArgb(91,64,48),x,y+i,Unit,6);
                Box(g,Color.FromArgb(117,104,85),x,y+i,Unit,4);
                Box(g,Color.FromArgb(177,161,129),x,y+i,Unit,1);
                for (int j=0;j<Unit;j+=4)
                {
                    int seed=DiveWorld.Scatter(x+j,y+i,97);
                    Box(g,Color.FromArgb(seed%100,74,39,20),x+j,y+i,4,6);
                    if (j%32==12)
                    {
                        Box(g,Color.FromArgb(48,33,26),x+j,y+i+3,5,5);
                        Box(g,Color.FromArgb(156,124,86),x+j,y+i+3,3,2);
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

        private void Cavern(Graphics g, Rectangle b)
        {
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
                    if (tile=='=' || tile=='t' || (floor==5 && y==10 && (x==10 || x==12 || x==25 || x==27)))
                        Rail(g,u,v);
                }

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
                        int kind=floor==4 && hash%4==0 ? 3 : hash%3;
                        // Leave the near lip low enough to see feet and stair sills above it.
                        int height=DiveWorld.Terrain(p-100)=='#' ? 73+(hash>>9)%27 : 60+(hash>>9)%10;
                        Formation(g,kind,u+hash%11-5,v+5,78+(hash>>4)%23,height);
                        if (!edge) Shine(g,u,v-35,Color.FromArgb(217,8,8,15),100);
                        else if (floor==4 && hash%4==0)
                        {
                            Shine(g,u,v-12,Color.FromArgb(82,37,180,167),63);
                            Formation(g,hash%8==0 ? 4 : 5,u,v+7,47,40);
                        }
                        else if (floor==6 && hash%5==0)
                        {
                            Shine(g,u,v-19,Color.FromArgb(88,142,88,206),76);
                            Formation(g,7,u,v+4,51,51);
                        }
                        continue;
                    }
                    if (tile=='U' || tile=='D')
                    {
                        Shine(g,u,v-35,Color.FromArgb(tile=='U' ? 127 : 68,248,158,55),107);
                        Formation(g,tile=='U' ? 14 : 15,u,v,tile=='U' ? 91 : 69,tile=='U' ? 89 : 57);
                    }
                    else if ("mpvctl".IndexOf(tile)>=0)
                    {
                        Shine(g,u,v-15,Color.FromArgb(180,13,9,11),47);
                        if (tile=='l')
                        {
                            Shine(g,u,v-32,Color.FromArgb(168,255,149,42),122);
                            Formation(g,13,u,v,53,90);
                            Shine(g,u+16,v-55,Color.FromArgb(146,255,197,85),32);
                        }
                        else if (tile=='t') Formation(g,12,u,v-6,67,60);
                        else
                        {
                            int sprite=tile=='m' ? 4 : tile=='p' ? 5 : tile=='v' || hash%3==0 ? 7 : 6;
                            if (sprite!=5) Shine(g,u,v-23,Color.FromArgb(93,sprite==7 ? Color.MediumPurple : Color.Turquoise),86);
                            int size=tile=='c' ? 73+hash%15 : 62;
                            if (floor==6 && x==20 && y==14) size=120;
                            Formation(g,sprite,u+hash%9-4,v+1,size,size-5);
                        }
                    }
                }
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
            if (kind=="stone" || ore) Formation(g,ore ? 9 : 8,u,v,58,46);
            else if (chest || kind=="empty-cache") Formation(g,chest ? 10 : 11,u,v,56,chest ? 42 : 56);
            else DrawPiece(g,kind,new Rectangle(x,y,Unit,Unit));
        }
    }
}
