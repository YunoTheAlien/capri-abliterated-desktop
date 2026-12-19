using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // The same two-tile swept footprint is used for walks, regrowth
        // and rendering. A broad verge and narrower wheel ruts are drawn
        // across all roads at once so junctions don't collect end caps.
        private static void StreetPlan(Graphics mask,bool stone)
        {
            float[] widths=stone ? new[] {1.98f,1.68f,1.37f} : new[] {2.52f,2.13f,1.59f,.74f};
            int[] tones=stone ? new[] {80,174,255} : new[] {74,173,246,184};
            for(int i=0;i<widths.Length;i++)
            {
                int c=tones[i];
                using (var line=new Pen(Color.FromArgb(c,c,c),widths[i]*16))
                {
                    line.StartCap=line.EndCap=LineCap.Round;
                    line.LineJoin=LineJoin.Round;
                    foreach(var roads in new[] {DiveWorld.Cobbles,DiveWorld.Tracks})
                    {
                        if (stone && roads==DiveWorld.Tracks) continue;
                        foreach(int[] road in roads)
                        {
                            var points=new PointF[road.Length];
                            for(int j=0;j<road.Length;j++)
                                points[j]=new PointF((DiveWorld.X(road[j])+1)*16,(DiveWorld.Y(road[j])+1)*16);
                            mask.DrawLines(line,points);
                        }
                    }
                }
            }
        }

        // Jittered stone centres give each cobble a separate face, bevel
        // and earth joint. Cache one seamless sample for paths and steps.
        private const int PavingSize=480;
        private int[] cobbles;
        private int[] Paving()
        {
            if (cobbles!=null) return cobbles;
            return cobbles=CutStones(15,10);
        }

        private static int[] CutStones(int w,int h)
        {
            int[] stones=new int[PavingSize*PavingSize];
            var sites=new Point[PavingSize/h+2,PavingSize/w+2];
            for (int j=0;j<sites.GetLength(0);j++)
                for(int i=0;i<sites.GetLength(1);i++)
                {
                    int hash=DiveWorld.Scatter(i%(PavingSize/w),j%(PavingSize/h),54);
                    sites[j,i]=new Point((i-1)*w+2+hash%(w-3),(j-1)*h+1+(hash/17)%(h-2));
                }
            // Sites are fixed before the independent rows of the sample.
            var options=new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism=4 };
            System.Threading.Tasks.Parallel.For(0,PavingSize,options,y=>
            {
                for(int x=0;x<PavingSize;x++)
                {
                    int first=9999,second=9999,dx=0,dy=0;
                    int u=x+(Noise(x,y,2)-128)/67,v=y+(Noise(y,x+41,2)-128)/72;
                    int keyX=0,keyY=0;
                    for(int j=y/h;j<=y/h+2;j++)
                        for(int i=x/w;i<=x/w+2;i++)
                        {
                            Point p=sites[j,i];
                            int a=u-p.X,b=v-p.Y,d=a*a+b*b;
                            if (d<first) { second=first; first=d; dx=a; dy=b; keyX=p.X; keyY=p.Y; }
                            else if (d<second) second=d;
                        }
                    int hash=DiveWorld.Scatter((keyX+PavingSize)%PavingSize,(keyY+PavingSize)%PavingSize,87);
                    int grain=DiveWorld.Scatter(x,y,71)%12;
                    double gap=Math.Sqrt(second)-Math.Sqrt(first)-first*.19/h;
                    int tone=91+hash%40+grain-(dx+dy)/2;
                    if (gap<1.0) tone=55+grain;
                    else if (gap<2.8) tone+=dy+dx/2<0 ? 30 : -26;
                    else if (first>w*h*.7) tone-=10;
                    stones[y*PavingSize+x]=(tone<<16)|((hash/41)%64<<8)|((hash/19)%13);
                }
            });
            return stones;
        }

        private void Frontage(Graphics g,int at,string kind,Rectangle bounds)
        {
            if (kind!=DiveWorld.Greenhouse && kind!="site" && kind!="mill" && kind!="arbour" && kind!=DiveWorld.Cottage && kind!="neoni-craft-workbench" &&
                kind!="home" && Array.IndexOf(World.S.Lots,at)<0) return;
            Size size=World.Foot(World.TownShape(kind,at));
            var area=new Rectangle(DiveWorld.X(at)-1,DiveWorld.Y(at)+size.Height-2,size.Width+2,4);
            var state=g.Save();
            g.TranslateTransform(-bounds.X*Unit,-bounds.Y*Unit);
            if (g.IsVisible(area.X*Unit,area.Y*Unit,area.Width*Unit,area.Height*Unit))
                Streets(g,area,true);
            g.Restore(state);
        }

        // Sample inside the water atlas gutters.
        private static int[] WaterSample(Bitmap source,Color fallback)
        {
            using (Bitmap tile=new Bitmap(184,184,PixelFormat.Format32bppArgb))
            {
                using (Graphics g=Graphics.FromImage(tile))
                {
                    g.Clear(fallback);
                    if (source!=null) g.DrawImage(source,new Rectangle(0,0,184,184),new Rectangle(4,4,184,184),GraphicsUnit.Pixel);
                }
                return ReadPixels(tile);
            }
        }

        private static int[] ReadPixels(Bitmap tile)
        {
            var data=tile.LockBits(new Rectangle(Point.Empty,tile.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            int[] pixels=new int[tile.Width*tile.Height];
            try { Marshal.Copy(data.Scan0,pixels,0,pixels.Length); }
            finally { tile.UnlockBits(data); }
            return pixels;
        }

        private static int[] Verge(Bitmap mask,int radius)
        {
            int w=mask.Width,h=mask.Height;
            int[] raw=ReadPixels(mask), sums=new int[w*h];
            for(int y=1;y<h;y++)
                for(int x=1,i=y*w+1;x<w;x++,i++)
                    sums[i]=(raw[i]&255)+sums[i-1]+sums[i-w]-sums[i-w-1];
            int n=radius*w;
            Array.Clear(raw,0,raw.Length);
            for(int y=radius;y<h-radius;y++)
                for(int x=radius,i=y*w+x;x<w-radius;x++,i++)
                    raw[i]=(sums[i+n+radius]+sums[i-n-radius]-sums[i+n-radius]-sums[i-n+radius])/(4*radius*radius);
            return raw;
        }

        // Read the narrow path mask between samples. Dirt, wheel marks and
        // cobble edges use the same coordinates, including diagonal turns.
        private static int RoadCoverage(int[] mask,int i,int stride,int x,int y)
        {
            int a=x&3,b=y&3;
            return ((mask[i]*(4-a)+mask[i+1]*a)*(4-b)+
                (mask[i+stride]*(4-a)+mask[i+stride+1]*a)*b)>>4;
        }

        // Each little patch of gravel has a broken rim on its sunlit side.
        // The hash is fixed in world space, including under moved doorsteps.
        private static int Gravel(int x,int y,int amount)
        {
            int hash=DiveWorld.Scatter(x>>3,y>>3,151);
            if ((hash&255)>=amount) return 0;
            int dx=(x&7)-2-(hash>>9&3),dy=(y&7)-2-(hash>>13&3);
            int d=dx*dx+dy*dy*2;
            int size=2+(hash>>17&7);
            if (d>size+4) return 0;
            if (d>size) return -17;
            return dy<0 || dy==0 && dx<0 ? 35 : dy>0 ? -13 : 10;
        }

        private void Streets(Graphics g,Rectangle b,bool doorstep=false)
        {
            using (Bitmap mask=new Bitmap((b.Width+2)*16,(b.Height+2)*16,PixelFormat.Format32bppArgb))
            using (Bitmap layer=new Bitmap(b.Width*Unit,b.Height*Unit,PixelFormat.Format32bppArgb))
            {
                bool garden=floor==0;
                int[] stone=garden ? null : Paving();
                foreach (bool paved in garden ? new[] {false} : doorstep ? new[] {true} : new[] {false,true})
                {
                    using (Graphics plan=Graphics.FromImage(mask))
                    {
                        plan.Clear(Color.Black);
                        plan.SmoothingMode=SmoothingMode.AntiAlias;
                        if (doorstep)
                        {
                            int span=(b.Width-2)*16;
                            plan.FillRectangle(Brushes.White,31,32,span+2,21);
                            plan.FillRectangle(Brushes.White,24+span/2,49,16,15);
                        }
                        else
                        {
                            plan.TranslateTransform((1-b.X)*16,(1-b.Y)*16);
                            if (garden)
                            {
                                GardenWalk(plan,1.16f,20.5f,18.65f,20.43f,20.65f,20.54f,22.47f,18.7f,24,16.5f,24.54f);
                                GardenWalk(plan,1.04f,20.47f,21.65f,22.53f,22.18f,23.46f,24.55f,25.13f,25.41f,30.55f,25.41f);
                                GardenWalk(plan,.85f,26.5f,25.48f,26.5f,24.47f);
                                GardenWalk(plan,.85f,30.5f,25.48f,30.5f,24.47f);
                            }
                            else StreetPlan(plan,paved);
                        }
                    }
                    int[] coverage=Verge(mask,paved ? 3 : 4);
                    // Bitmap dimensions call into GDI+. Read them once,
                    // outside the full-resolution road raster.
                    int stride=mask.Width;
                    int[] grainMap=KyotoSamples(paved ? 2 : 1);
                    TerrainRows(layer,(y,row)=>
                    {
                        int v=y+b.Top*Unit;
                        int course=(v%PavingSize)*PavingSize;
                        int start=(y/4+16)*stride+16;
                        Array.Clear(row,0,row.Length);
                        for(int x=0;x<row.Length;x++)
                        {
                            int k=start+x/4;
                            // Four consecutive pixels interpolate the same
                            // four samples. An empty quad has no edge.
                            if ((x&3)==0 && (coverage[k]|coverage[k+1]|coverage[k+stride]|coverage[k+stride+1])==0)
                            { x+=3; continue; }
                            int u=x+b.Left*Unit;
                            int edge=RoadCoverage(coverage,k,stride,x,y);
                            if (edge<6) continue;
                            int fleck=(DiveWorld.Scatter(u,v,7)&31)-15;
                            int patch=Noise(u,v,5)-128, grit=Noise(u,v,2)-128;
                            // Independent world-space scales avoid mirrored joins
                            // and keep the dirt under a repaired tile identical.
                            int grain=(Noise(u+37,v+59,3)-128)/2;
                            int a,r,gc,blue;
                            if (paved)
                            {
                                int rock=stone[course+u%PavingSize];
                                int wear=(rock>>8)&63;
                                int moss=Math.Max(0,grit/4+patch/4+(207-edge)/6);
                                a=(edge-104-wear+grain/5+fleck+patch/4)*4;
                                if (wear>=57) a=a*2/3;
                                if (wear<=8 && edge>57) a=Math.Max(a,edge*2-48);
                                int face=(rock>>16)+grain/10+fleck/2+grit/11+patch/12;
                                r=face+7-moss/2;
                                gc=face-3;
                                blue=face-16-(rock&15)-moss/2;
                            }
                            else
                            {
                                int wet=Noise(u+700,v,6)-128;
                                int shoulder=Math.Max(0,182-edge);
                                int rut=garden ? 0 : Math.Max(0,edge-199);
                                int gravel=Gravel(u,v,edge<178 ? 79 : edge<207 ? 38 : 13);
                                int scuff=grit/7+fleck*2/3+grain/6+patch/7;
                                int mud=Math.Max(0,wet+patch/2-18);
                                a=edge>178 ? 255 : (edge-74+grit/3+patch/4+fleck)*3;
                                int shade=scuff+gravel-mud/4-rut*2/3-shoulder/4;
                                r=151+shade;
                                gc=107+shade+shoulder/9;
                                blue=60+shade+mud/8+(gravel>0 ? 12 : 0);
                            }
                            if (a>0 && grainMap!=null)
                            {
                                int tone=grainMap[(v&255)*256+(u&255)];
                                r=(r+2*((tone>>16)&255))/3;
                                gc=(gc+2*((tone>>8)&255))/3;
                                blue=(blue+2*(tone&255))/3;
                            }
                            if (a>0) row[x]=(Math.Min(255,a)<<24)|(Math.Max(0,Math.Min(255,r))<<16)|
                                (Math.Max(0,Math.Min(255,gc))<<8)|Math.Max(0,Math.Min(255,blue));
                        }
                    });
                    g.DrawImageUnscaled(layer,b.Left*Unit,b.Top*Unit);
                }
            }
        }

        private static void Stone(Graphics g,int x,int y,int w,int h,int tone)
        {
            Box(g,Color.FromArgb(120,52,39,30),x-1,y+2,w+2,h+3);
            Point[] cut={new Point(x+3,y),new Point(x+w-3,y),new Point(x+w,y+3),new Point(x+w-1,y+h-2),
                new Point(x+w-4,y+h),new Point(x+2,y+h),new Point(x,y+h-3),new Point(x,y+2)};
            using (var face=new LinearGradientBrush(new Rectangle(x,y,w,h),Color.FromArgb(tone+27,tone+8,tone-17),
                Color.FromArgb(tone-11,tone-26,tone-42),90)) g.FillPolygon(face,cut);
            Box(g,Color.FromArgb(96,242,214,164),x+4,y+1,w-8,1);
            for(int i=0;i<w;i++)
            {
                int bits=DiveWorld.Scatter(x+i,y,32);
                Box(g,Color.FromArgb(42,(bits&1)==0 ? Color.Wheat : Color.Black),
                    x+2+bits%(w-5),y+2+(bits/73)%(h-4),2,1);
            }
        }

        private void Threshold(Graphics g,Rectangle plot)
        {
            int x=plot.X,y=plot.Bottom,w=plot.Width;
            if (Flagstones(g,x+w/2-50,y-13,100,33)) return;
            Random rng=new Random(x+y);
            for (int row=0;row<2;row++)
                for(int u=x-8+row%2*13;u<x+w;)
                {
                    int width=rng.Next(22,37);
                    if (row==0 || rng.Next(5)!=0)
                        Stone(g,u,y-21+row*14,width-1,12,rng.Next(106,147));
                    u+=width;
                }
            for(int i=0;i<3;i++) Stone(g,x+w/2-45+i*29,y+5,28,14,147-i*3);
        }

        // Names belong to the overview. At walking scale the roofline and
        // the nearby interaction hint identify a building without masking a lane.
        private void TownSigns(Graphics g,Rectangle visible,int cell)
        {
            foreach (var piece in World.S.Pieces)
            {
                int p=piece.Key;
                if (DiveWorld.Z(p)!=3) continue;
                string kind=piece.Value;
                int site=Array.IndexOf(World.S.Lots,p);
                string title;
                if (site>=0) title=(kind=="site" ? "+ " : "")+DiveWorld.Areas[7+site];
                else if (kind=="home") title="Neoni House";
                else if (kind==DiveWorld.Cottage) title=DiveWorld.Areas[DiveWorld.Z(World.S.Travel[p])];
                else if (kind=="mill") title="Watermill";
                else if (kind==DiveWorld.Greenhouse) title="Greenhouse";
                else if (kind=="well") title="Spring well";
                else if (kind=="arbour") title="Blossom pavilion";
                else continue;
                Size size=World.Foot(World.TownShape(kind,p));
                int x=DiveWorld.X(p),y=DiveWorld.Y(p);
                if (!visible.IntersectsWith(new Rectangle(x,y-1,size.Width,size.Height+1))) continue;
                int mid=x*cell+size.Width*cell/2;
                var saved=g.Save();
                g.TranslateTransform(mid,y*cell);
                float scale=Math.Min(1,cell/52f);
                g.ScaleTransform(scale,scale);
                Sign(g,title,0,-21,146,kind=="site");
                g.Restore(saved);
            }
        }

        // Rebuild the sill when either post moves. Crop the centre stones to fit a single tile.
        private bool Flagstones(Graphics g,int x,int y,int width,int height)
        {
            Bitmap art=Picture("crossings");
            if (art==null) return false;
            Rectangle src=width<=Unit+2 ? new Rectangle(965,650,365,246) : new Rectangle(798,650,710,246);
            GraphicsState state=g.Save();
            g.TranslateTransform(x,y);
            if ((DiveWorld.Scatter(x,y,16)&1)!=0) { g.TranslateTransform(width,0); g.ScaleTransform(-1,1); }
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            Oval(g,Color.FromArgb(105,59,42,21),-4,2,width+8,height+5);
            g.DrawImage(art,new Rectangle(0,0,width,height),src,GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        private void GateSills(Graphics g,int at,int x,int y)
        {
            string end=World.Kind(at);
            if (end!="picket" && end!="lantern") return;
            for (int n=1;n<=2;n++)
            {
                if (!World.Free(at+n)) return;
                string other=World.Kind(at+n+1);
                if (other!="picket" && other!="lantern") continue;
                if ((end=="lantern" || other=="lantern") &&
                    (World.Kind(at-1)!="picket" || World.Kind(at+n+2)!="picket")) return;
                if (Flagstones(g,x+Unit-1,y+15,n*Unit+2,42)) return;
                for (int i=1;i<=n;i++)
                {
                    int u=x+i*Unit;
                    Box(g,Color.FromArgb(98,64,44,22),u,y+22,Unit,37);
                    Stone(g,u+1,y+23,Unit-2,15,131);
                    Stone(g,u+1,y+39,Unit-2,15,144);
                }
                return;
            }
        }

        private static void Sign(Graphics g,string title,int x,int y,int w,bool closed)
        {
            Box(g,Color.FromArgb(155,32,22,21),x-w/2-1,y+3,w+2,27);
            Box(g,Color.FromArgb(60,38,29),x-w/2,y,w,27);
            Box(g,Color.FromArgb(172,122,65),x-w/2+2,y+2,w-4,23);
            Box(g,Color.FromArgb(64,45,35),x-w/2+3,y+3,w-6,21);
            Label(g,title,closed ? Neon.Amber : Color.Wheat,x-w/2,y,w,26,16);
        }

        private void CherryTree(Graphics g,int at,Rectangle box,bool icon)
        {
            int season=World.GrowingSeason;
            int seed=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),173);
            var saved=g.Save();
            float scale=box.Width/(float)(icon ? 4*Unit : 2*Unit);
            g.TranslateTransform(box.X+box.Width/2f,icon ? box.Bottom-56*scale : box.Y+box.Height/2f);
            g.ScaleTransform(scale,scale);
            // Let the actual grass, earth or snow show through the roots.
            var shade=g.Save();
            g.ScaleTransform(1,.54f);
            Shine(g,5,25,Color.FromArgb(140,30,22,16),82);
            Shine(g,-27,40,Color.FromArgb(81,35,27,18),41);
            g.Restore(shade);
            int side=(seed&1)==0 ? -1 : 1;
            int width=34+(seed>>4)%12;
            int stoneX=side*(62-width/2), stoneY=13+(seed>>9)%15;
            // A single outcrop to one side, then scattered chips at its foot.
            // Its position stays fixed through winter and changes with the site.
            if ((seed&2)==0) Waterside(g,0,stoneX,stoneY,width,side<0);
            else
            {
                Oval(g,Color.FromArgb(83,30,24,18),stoneX-width/2,stoneY-7,width,9);
                VergeSprite(g,8,new Rectangle(stoneX-width/2,stoneY-width*2/3,width,width*2/3));
            }
            int height=DoorHeight*4;
            Bitmap art=Picture("woodland");
            if (season==3 && Picture("valley")!=null)
                WinterTree(g,Picture("valley"),new Rectangle(-100,32-height,200,height));
            else if (art!=null)
            {
                int id=season==0 ? 3 : season==2 ? 4 : 0;
                int crown=height*15/16;
                int col=id%4,row=id/4;
                Rectangle src=Rectangle.FromLTRB(GroveX[row][col],GroveY[row],GroveX[row][col+1],GroveY[row+1]);
                GroundTree(g,art,src,new Rectangle(-crown/2,32-height,crown,height),seed,6);
            }
            int foot=31+(seed>>14)%12;
            Waterside(g,2,side*(28+(seed>>6)%14),foot,15+(seed>>11)%12,side>0);
            if ((seed&4)!=0) Waterside(g,2,-side*49,19+(seed>>8)%14,14,side<0);
            if (season!=3)
                Grove(g,season==2 ? 14 : (seed&8)==0 ? 13 : 10,-side*.68f,foot/(float)Unit,.47f+(seed>>12)%15/100f);
            if (!icon && (season==0 || season==2))
            {
                var rng=new Random(seed);
                for (int i=0;i<24;i++)
                    Oval(g,season==0 ? Color.FromArgb(176,255,179,192) : Color.FromArgb(182,188,88,28),
                        rng.Next(-111,111),rng.Next(-22,84),season==0 ? 5 : 7,3);
            }
            g.Restore(saved);
        }

        // The path shows through the crowns where two trunks leave a narrow gap.
        private void Footpaths(Graphics g,Rectangle b)
        {
            foreach (int center in DiveWorld.Glades)
            {
                if (DiveWorld.Z(center)!=floor) continue;
                var edge=new Random(center);
                for(int i=0;i<110;i++)
                {
                    double a=edge.NextDouble()*Math.PI*2,r=edge.NextDouble();
                    int px=(int)((DiveWorld.X(center)+.5+Math.Cos(a)*r*3.4)*Unit);
                    int py=(int)((DiveWorld.Y(center)+.5+Math.Sin(a)*r*2.5)*Unit);
                    if (floor==3 && DiveWorld.MineBank(DiveWorld.Cell(3,px/Unit,py/Unit))) continue;
                    if (World.S.Floors.ContainsKey(DiveWorld.Cell(floor,px/Unit,py/Unit))) continue;
                    Oval(g,Color.FromArgb(38,182,134,57),px-16,py-8,32,16);
                    if (i%4==0) Oval(g,Color.FromArgb(103,237,206,124),px,py,6,3);
                }
            }
            for (int y=b.Top+1;y<b.Bottom-1;y++)
                for (int x=b.Left+1;x<b.Right-1;x++)
                {
                    int p=DiveWorld.Cell(floor,x,y);
                    if (!World.Free(p) || World.S.Floors.ContainsKey(p)) continue;
                    bool vertical=!World.Free(p-1) && !World.Free(p+1);
                    // Short worn approaches from the main walks into the two
                    // recessed rest stops. Keep cleared and edited plots intact.
                    bool approach=floor==3 && (y==39 && x>=12 && x<=24 || y==45 && x>=48 && x<=53);
                    if (!approach && !vertical && (World.Free(p-100) || World.Free(p+100))) continue;
                    Random rng=new Random(p);
                    if (floor==3 && (y>=31 || (y<=6 && x>=15 && x<=26)))
                    {
                        if (DiveWorld.OnStreet(p) || World.S.Cleared.Contains(p)) continue;
                        for (int i=0;i<(approach ? 88 : 28);i++)
                        {
                            int u=rng.Next(-13,14)+rng.Next(-11,12),v=rng.Next(-32,32);
                            int px=x*Unit+32+(vertical && !approach ? u : v);
                            int py=y*Unit+32+(vertical && !approach ? v : u);
                            int r=rng.Next(3,13);
                            Oval(g,Color.FromArgb(20,164,112,57),px-r,py-r/2,2*r,r);
                            if (i%7==0) Oval(g,Color.FromArgb(85,189,150,97),px,py,r/2,2);
                        }
                        continue;
                    }
                    for(int i=0;i<5;i++)
                    {
                        int u=rng.Next(-16,17), v=i*12-24;
                        int left=x*Unit+32+(vertical ? u : v),top=y*Unit+32+(vertical ? v : u);
                        Oval(g,Color.FromArgb(100,65,47,34),left-5,top-1,10,5);
                        Oval(g,Color.FromArgb(167,218,188,136),left-5,top-3,9,4);
                    }
                }
        }
    }
}
