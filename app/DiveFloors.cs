using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // The old sheets mirrored the same knot across each join. Make a small
        // library of individual boards so grain can run across build cells.
        private readonly Dictionary<int,Bitmap> floorParts=new Dictionary<int,Bitmap>();

        private static Bitmap BoardArt(int id,int width,int height,bool warm)
        {
            var rng=new Random(5017+id*157);
            int tint=rng.Next(-9,10);
            int red=(warm ? 159 : 118)+tint, green=(warm ? 85 : 88)+tint+rng.Next(-3,4);
            int blue=(warm ? 43 : 63)+tint/2+rng.Next(-3,4);
            double phase=rng.NextDouble()*6.28, bow=rng.NextDouble()*1.9-.95;
            double scale=1.35+rng.NextDouble()*1.1;
            int[] pixels=new int[width*height];
            double[] fibres=new double[height*4+40];
            for (int i=0;i<fibres.Length;i++) fibres[i]=rng.Next(-11,12);
            for (int x=0;x<width;x++)
            {
                double t=(double)x/width;
                double bend=bow*Math.Sin(t*5+phase)+.28*Math.Sin(x*.068+phase);
                double tone=3*Math.Sin(t*8+phase)+1.7*Math.Sin(x*.151+phase);
                for (int y=0;y<height;y++)
                {
                    double lane=y+bend+.66*Math.Sin(.041*x+.44*y+phase);
                    double pos=16+lane*3;
                    int i=(int)pos;
                    double fibre=fibres[i]+(fibres[i+1]-fibres[i])*(pos-i);
                    double grain=Math.Sin(lane*scale+.27*Math.Sin(.12*x+y));
                    double value=tone+.64*fibre+grain*4.4+2.8*Math.Sin(lane*.89+phase)+rng.Next(-3,4);
                    // A narrow bevel and contact line belong to the plank, never the grid.
                    if (y==0) value=value*.3-44;
                    else if (y==1) value+=14;
                    else if (y==height-1) value-=10;
                    if (x==0) value=value*.46-30;
                    else if (x==1) value+=9;
                    else if (x==width-1) value-=8;
                    int r=red+(int)value, g=green+(int)(value*.85), b=blue+(int)(value*.60);
                    pixels[y*width+x]=unchecked((int)0xff000000) | r<<16 | Math.Max(0,g)<<8 | Math.Max(0,b);
                }
            }
            Bitmap board=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            BitmapData data=board.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,board.PixelFormat);
            try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
            finally { board.UnlockBits(data); }
            return board;
        }

        // Take one tile at a time from inside the original material. Discard
        // the atlas dividers and choose the face independently of its neighbours.
        private Bitmap TileArt(string kind,int variant,int size)
        {
            Bitmap sheet=Picture(kind);
            if (sheet==null) return null;
            int across=kind=="floor-sterile-tile" ? 10 : 8;
            int col=variant%4,row=variant/4;
            int x=col*sheet.Width/across+2,y=row*sheet.Height/across+2;
            var tile=new Bitmap(size,size,PixelFormat.Format32bppPArgb);
            using (Graphics g=Graphics.FromImage(tile))
            {
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(sheet,new Rectangle(0,0,size,size),new Rectangle(x,y,sheet.Width/across-4,sheet.Height/across-4),GraphicsUnit.Pixel);
                if (kind=="floor-steel-tile") Box(g,Color.FromArgb(134,155,155,153),0,0,size,size);
                Color line=Color.FromArgb(90,26,19,21);
                Box(g,line,0,0,size,1);
                Box(g,line,0,1,1,size-1);
                Box(g,Color.FromArgb(27,255,246,224),1,1,size-1,1);
            }
            return tile;
        }

        // Sample floors in map pixels so adjacent tiles and previews line up as the room grows.
        private void StoneFloor(Graphics g,bool slabs,int u,int v,Rectangle dest)
        {
            int key=slabs ? -2 : -1;
            Bitmap sample;
            if (!floorParts.TryGetValue(key,out sample))
            {
                int[] relief=slabs ? CutStones(30,24) : Paving();
                sample=new Bitmap(PavingSize,PavingSize,PixelFormat.Format32bppArgb);
                var bits=sample.LockBits(new Rectangle(Point.Empty,sample.Size),ImageLockMode.WriteOnly,sample.PixelFormat);
                int[] row=new int[PavingSize];
                try
                {
                    for(int y=0;y<PavingSize;y++)
                    {
                        for(int x=0;x<PavingSize;x++)
                        {
                            int rock=relief[y*PavingSize+x];
                            int tone=(rock>>16)+(DiveWorld.Scatter(x,y,34)&15)-8+(Noise(x,y,2)-128)/10;
                            int r=tone+(slabs ? 0 : 7),green=tone-3,blue=tone-(slabs ? 5 : 13)-(rock&7);
                            row[x]=unchecked((int)0xff000000)|(r<<16)|(green<<8)|blue;
                        }
                        Marshal.Copy(row,0,IntPtr.Add(bits.Scan0,y*bits.Stride),row.Length);
                    }
                }
                finally { sample.UnlockBits(bits); }
                floorParts.Add(key,sample);
            }
            using (var texture=new TextureBrush(sample,WrapMode.Tile))
            {
                texture.TranslateTransform(dest.X-u,dest.Y-v);
                g.FillRectangle(texture,dest);
            }
        }

        internal bool FloorSurface(Graphics g,string kind,int u,int v,Rectangle dest)
        {
            int material;
            switch (kind)
            {
                case "cobblestone": case "flagstone":
                    StoneFloor(g,kind=="flagstone",u,v,dest);
                    return true;
                case "wood-planks": material=0; break;
                case "floor-wood-floor": material=1; break;
                case "floor-slate-tile": material=2; break;
                case "floor-steel-tile": material=3; break;
                case "floor-sterile-tile": material=4; break;
                default: return false;
            }
            bool wood=material<2;
            int height=material==0 ? 19 : material==1 ? 15 : material==4 ? 20 : 24;
            int right=u+dest.Width, bottom=v+dest.Height;
            for (int row=v/height;row*height<bottom;row++)
            {
                int top=row*height;
                int y=Math.Max(v,top),h=Math.Min(bottom,top+height)-y;
                int col=wood ? 0 : u/height;
                int left=wood ? -(DiveWorld.Scatter(row,material,105)%210) : col*height;
                while (left<right)
                {
                    int variant=DiveWorld.Scatter(col++,row,278+material)%(wood ? 64 : 16);
                    int key=material*64+variant;
                    int width=wood ? 158+DiveWorld.Scatter(variant,material,73)%132 : height;
                    if (left+width>u)
                    {
                        Bitmap part;
                        if (!floorParts.TryGetValue(key,out part))
                        {
                            part=wood ? BoardArt(key,width,height,material==1) : TileArt(kind,variant,height);
                            if (part==null) return false;
                            floorParts.Add(key,part);
                        }
                        int x=Math.Max(u,left),w=Math.Min(right,left+width)-x;
                        g.DrawImage(part,new Rectangle(dest.X+x-u,dest.Y+y-v,w,h),
                            new Rectangle(x-left,y-top,w,h),GraphicsUnit.Pixel);
                    }
                    left+=width;
                }
            }
            return true;
        }
    }
}
