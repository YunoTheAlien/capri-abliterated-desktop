using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        // The map uses Fronts. These south-facing buildings are for walking.
        private static readonly Rectangle[] Exteriors={
            new Rectangle(16,80,488,406),new Rectangle(536,25,464,461),new Rectangle(1023,3,505,483),
            new Rectangle(1,558,502,435),new Rectangle(506,576,479,418),new Rectangle(995,531,541,468)
        };

        // One adult traveller is one tile tall. Measure the opening from
        // the beam to the sill, excluding the porch, steps and curtains.
        private const int DoorHeight=Unit*7/8;
        private static readonly Rectangle[] Rooftops={
            Rectangle.FromLTRB(15,12,504,536), Rectangle.FromLTRB(519,0,1008,536),
            Rectangle.FromLTRB(1016,12,1521,536), Rectangle.FromLTRB(5,544,499,1018),
            Rectangle.FromLTRB(506,544,992,1018), Rectangle.FromLTRB(1000,538,1534,1018)
        };
        private static readonly int[] Lintels={397,414,400,864,868,865};
        private static readonly int[] Sills={485,486,485,952,953,944};
        private static readonly Rectangle[] Waterworks={
            Rectangle.FromLTRB(611,36,1184,605), Rectangle.FromLTRB(42,639,641,1225),
            Rectangle.FromLTRB(90,88,538,603), Rectangle.FromLTRB(657,640,1200,1221)
        };

        // Keep the posts vertical. Fit the roof to the lot depth and give
        // the landing its own strip so the step stays under the doorway.
        private static void DoorScale(Graphics g,Bitmap art,int index,Rectangle face)
        {
            DoorScale(g,art,Rooftops[index],Lintels[index],Sills[index],index==5 ? 42 : 32,face);
        }

        private static void DoorScale(Graphics g,Bitmap art,Rectangle src,int a,int b,int step,Rectangle face)
        {
            int sill=face.Bottom-step;
            int lintel=sill-DoorHeight;
            g.DrawImage(art,new Rectangle(face.X,face.Y,face.Width,lintel-face.Y),
                new Rectangle(src.X,src.Y,src.Width,a-src.Y),GraphicsUnit.Pixel);
            g.DrawImage(art,new Rectangle(face.X,lintel,face.Width,DoorHeight),
                new Rectangle(src.X,a,src.Width,b-a),GraphicsUnit.Pixel);
            g.DrawImage(art,new Rectangle(face.X,sill,face.Width,face.Bottom-sill),
                new Rectangle(src.X,b,src.Width,src.Bottom-b),GraphicsUnit.Pixel);
        }

        // Hang a small enamel trade sign from the left eave. Keep the
        // doorstep and all moving actors clear of the bracket.
        private void ShopSign(Graphics g,int index,Rectangle face)
        {
            Bitmap sheet=Picture("trades");
            if (sheet==null) return;
            int x=face.Left+5,y=face.Bottom-DoorHeight-(index==5 ? 43 : 33);
            int w=40,h=55;
            Box(g,Color.FromArgb(66,38,22),x-4,y-3,50,5);
            Box(g,Color.FromArgb(171,111,63),x-4,y-3,50,1);
            Box(g,Color.FromArgb(139,29,18,12),x+6,y+12,w-6,h-10);
            var src=new Rectangle(116+468*(index%3),2+515*(index/3),367,491);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(sheet,new Rectangle(x,y,w,h),src,GraphicsUnit.Pixel);
            g.Restore(state);
        }

        private static readonly Rectangle[] VergeArt={
            new Rectangle(80,6,204,335),new Rectangle(503,6,187,338),new Rectangle(778,18,371,324),new Rectangle(1249,20,198,323),
            new Rectangle(0,376,409,265),new Rectangle(426,432,310,194),new Rectangle(768,455,381,162),new Rectangle(1165,421,357,193),
            new Rectangle(6,743,365,239),new Rectangle(397,711,360,275),new Rectangle(779,716,365,272),new Rectangle(1161,673,372,336)
        };

        private static readonly Rectangle[] ValleyArt={
            new Rectangle(13,2,434,389),new Rectangle(458,0,446,394),new Rectangle(922,18,325,389),
            new Rectangle(11,421,396,325),new Rectangle(418,449,342,295),new Rectangle(772,459,477,283),
            new Rectangle(8,754,388,497),new Rectangle(401,763,394,487),new Rectangle(796,748,458,504)
        };

        private static readonly Rectangle[] GardenPlants={
            Rectangle.FromLTRB(21,16,397,400), Rectangle.FromLTRB(421,49,831,397), Rectangle.FromLTRB(843,7,1234,410),
            Rectangle.FromLTRB(3,420,410,806), Rectangle.FromLTRB(411,418,844,806), Rectangle.FromLTRB(845,413,1252,812),
            Rectangle.FromLTRB(3,813,405,1234), Rectangle.FromLTRB(410,813,833,1233), Rectangle.FromLTRB(838,814,1246,1236),
            Rectangle.FromLTRB(105,1010,284,1136), Rectangle.FromLTRB(451,911,705,1151), Rectangle.FromLTRB(829,875,1229,1160)
        };

        internal void PlantSprite(Graphics g,int plant,int stage,int cx,int bottom,int size,int seed)
        {
            Bitmap sheet=Picture(stage==3 ? "vegetables" : "garden");
            if (sheet==null) { Harvest(g,stage==3 ? plant : 9+stage,cx,bottom,size); return; }
            Rectangle src=GardenPlants[stage==3 ? plant : 9+stage];
            int span=size*(stage==0 ? 39 : stage==1 ? 56 : stage==2 ? 76 : 100)/100;
            span-=seed%4;
            int w=span*src.Width/Math.Max(src.Width,src.Height);
            int h=span*src.Height/Math.Max(src.Width,src.Height);
            GraphicsState save=g.Save();
            g.TranslateTransform(cx+seed%3-1,bottom);
            if ((seed&4)!=0) g.ScaleTransform(-1,1);
            g.DrawImage(sheet,new Rectangle(-w/2,-h,w,h),src,GraphicsUnit.Pixel);
            g.Restore(save);
        }

        private bool MirrorLantern(int at,int turn)
        {
            return turn>=2 || World.Kind(at+1)=="picket" || World.Kind(at+2)=="picket";
        }

        private bool VergeSprite(Graphics g,int index,Rectangle box)
        {
            Bitmap art=Picture("verge");
            if (art==null) return false;
            g.DrawImage(art,box,VergeArt[index],GraphicsUnit.Pixel);
            return true;
        }

        private static readonly Rectangle[] Orchard={
            Rectangle.FromLTRB(9,17,562,504), Rectangle.FromLTRB(580,44,1035,492),
            Rectangle.FromLTRB(1153,38,1432,495), Rectangle.FromLTRB(12,515,538,1007),
            Rectangle.FromLTRB(627,565,925,954), Rectangle.FromLTRB(1088,546,1474,954)
        };

        internal static bool StreetArt(int floor,string kind)
        {
            return floor==3 || kind==DiveWorld.Greenhouse || floor==0 && (kind=="neoni-coop-fence-straight" || kind=="picket" || kind=="neoni-henhouse-closed" || DiveWorld.FarmPiece(kind));
        }

        // Icons and placement ghosts use the same projection as the walking view.
        // Rotation exchanges the greenhouse lot dimensions, keeping the glass upright.
        private bool OrchardProp(Graphics g,int at,string kind,Rectangle plot,int turn,bool icon)
        {
            int id,w,h,offset=0;
            bool mirror=false;
            switch(kind)
            {
                case DiveWorld.Greenhouse:
                    id=0;
                    w=((turn&1)==0 ? 3 : 2)*Unit+12;
                    h=(turn&1)==0 ? DoorHeight*3 : Unit*3+12;
                    break;
                case DiveWorld.TownBoard: id=1; w=2*Unit; h=DoorHeight*9/5; break;
                case "guidepost": id=2; w=DoorHeight; h=DoorHeight*3/2; break;
                case "apple":
                    int hash=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),74);
                    id=3; w=DoorHeight*9/4+hash%21; h=w+26;
                    mirror=(hash&1)!=0;
                    offset=w*35/526;
                    break;
                case "neoni-porch-planter": id=4; w=DoorHeight*3/4; h=DoorHeight*7/8; break;
                case "neoni-streetside-planter": id=5; w=DoorHeight-4; h=DoorHeight*7/8; break;
                default: return false;
            }
            Bitmap art=Picture("orchard");
            if (art==null) return false;
            GraphicsState state=g.Save();
            float scale=icon ? plot.Width/(float)Math.Max(w,h) : plot.Width/(float)(World.Foot(kind,turn).Width*Unit);
            g.TranslateTransform(plot.X+plot.Width/2f,icon ? plot.Y+(plot.Height+h*scale)/2f : plot.Bottom);
            g.ScaleTransform(mirror ? -scale : scale,scale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            if (!icon)
            {
                // Centre the pots on their squares so the feet clear the bank.
                if (id==4 || id==5) g.TranslateTransform(0,-16);
                int shade=id==3 ? Unit : w*4/5;
                for(int i=0;i<3;i++)
                    Oval(g,Color.FromArgb(44,37,30,16),-shade/2-i*3,-13-i*2,shade+i*6,16+i*4);
            }
            Rectangle face=new Rectangle(-w/2+(icon ? 0 : offset),-h,w,h);
            if (id==0 && (turn&1)!=0)
            {
                // Compress only the side bays on a two-wide lot. Keep the centre
                // bay and steps the same width as on the three-wide elevation.
                Rectangle glass=Orchard[0];
                int half=20;
                DoorScale(g,art,Rectangle.FromLTRB(glass.Left,glass.Top,230,glass.Bottom),320,449,21,
                    Rectangle.FromLTRB(face.Left,face.Top,-half,0));
                DoorScale(g,art,Rectangle.FromLTRB(230,glass.Top,340,glass.Bottom),320,449,21,
                    Rectangle.FromLTRB(-half,face.Top,half,0));
                DoorScale(g,art,Rectangle.FromLTRB(340,glass.Top,glass.Right,glass.Bottom),320,449,21,
                    Rectangle.FromLTRB(half,face.Top,face.Right,0));
            }
            else if (id==0) DoorScale(g,art,Orchard[0],320,449,21,face);
            else if (id==3 && !icon) GroundTree(g,art,Orchard[id],face,at,9);
            else g.DrawImage(art,face,Orchard[id],GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        internal bool StreetIcon(Graphics g,string kind,Rectangle box,int turn)
        {
            if (PasturePiece(g,kind,box,turn,true)) return true;
            if (kind=="picket" || kind=="neoni-coop-fence-straight")
            {
                Bitmap rails=Picture("crossings");
                if (rails==null) return false;
                g.DrawImage(rails,box,new Rectangle(897,98,502,348),GraphicsUnit.Pixel);
                return true;
            }
            if (kind!="crates" && kind!="neoni-parcel") return OrchardProp(g,0,kind,box,turn,true);
            Size size=World.Foot(kind,turn);
            int n=box.Width/Math.Max(size.Width,size.Height);
            return StreetProp(g,0,kind,new Rectangle(box.X+(box.Width-size.Width*n)/2,
                box.Y+(box.Height-size.Height*n)/2,size.Width*n,size.Height*n),turn);
        }

        // Retain the original footprint under every prop. All height grows
        // upwards from the feet. The placement preview uses these same anchors.
        internal bool StreetProp(Graphics g,int at,string kind,Rectangle plot,int turn)
        {
            if (kind=="tree" && DiveWorld.Z(at)==3 && DiveWorld.Y(at)>=31)
            {
                int seed=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),74);
                int type=DiveWorld.Forest(DiveWorld.X(at),DiveWorld.Y(at));
                int height=(type==2 ? 193 : 165)+seed%29;
                if (ForestTree(g,type,seed,plot.X+plot.Width/2,plot.Bottom,height)) return true;
            }
            if (PasturePiece(g,kind,plot,turn,false) || OrchardProp(g,at,kind,plot,turn,false)) return true;
            if (kind=="picket" || kind=="neoni-coop-fence-straight" || kind=="crates" || kind=="neoni-parcel")
            {
                Bitmap timber=Picture("crossings");
                if (timber!=null)
                {
                    int scale=plot.Width/World.Foot(kind,turn).Width;
                    GraphicsState state=g.Save();
                    g.TranslateTransform(plot.X,plot.Y);
                    g.ScaleTransform(scale/(float)Unit,scale/(float)Unit);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    if (kind=="crates" || kind=="neoni-parcel") Freight(g,timber,kind=="crates",turn);
                    else TimberRail(g,timber,at,turn,kind=="picket" ? 1 : 2);
                    g.Restore(state);
                    return true;
                }
            }
            int id,w,h,shift=0;
            switch(kind)
            {
                case "lantern": id=0; w=77; h=127; shift=-10; break;
                case "neoni-streetlight": id=1; w=69; h=129; shift=12; break;
                case DiveWorld.TownBoard: id=2; w=148; h=124; break;
                case "guidepost": id=3; w=67; h=110; break;
                case DiveWorld.Greenhouse: id=4; w=221; h=158; break;
                case "neoni-public-bench": id=6; w=122; h=40; break;
                case "roses": id=7; w=134; h=76; break;
                case "stone": id=8; w=92; h=66; break;
                case "shrub": id=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),18)%3==0 ? 10 : 9; w=89; h=73; break;
                case "apple": id=11; w=174; h=219; break;
                // Mill opening is 94 of 569 source pixels. The well canopy
                // spans two doorway heights and the stone ring about one and a half.
                case "mill": id=12; w=Unit*5+28; h=DoorHeight*569/94; break;
                case "arbour": id=13; w=Unit*4+20; h=DoorHeight*4; break;
                case "well": id=14; w=DoorHeight*2; h=w*515/448; break;
                case "cart": id=15; w=Unit*2+8; h=DoorHeight*2+18; break;
                case "neoni-parcel": id=16; w=84; h=74; break;
                case "crates": id=16; w=133; h=113; break;
                case "tree":
                    int hash=DiveWorld.Scatter(DiveWorld.X(at),DiveWorld.Y(at),74);
                    id=hash%14==0 ? 19 : hash%2==0 ? 18 : 20;
                    w=146+(hash/17)%34;
                    h=w+(id==18 ? 41 : 29);
                    break;
                default: return false;
            }
            Bitmap works=id>=12 && id<=15 ? Picture("waterworks") : null;
            Bitmap art=works ?? Picture(id==6 ? "garden" : id<12 ? "verge" : "valley");
            if (art==null) return false;
            int cell=plot.Width/World.Foot(kind,turn).Width;
            GraphicsState saved=g.Save();
            g.TranslateTransform(plot.X+plot.Width/2,plot.Bottom);
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            bool lamp=id==0 || id==1;
            bool mirror=id==0 ? MirrorLantern(at,turn) : id==1 && turn>=2;
            if (mirror) g.ScaleTransform(-1,1);
            if (id==6)
            {
                g.TranslateTransform(0,-plot.Height*32/cell);
                if ((turn&1)!=0) g.RotateTransform(90*turn);
                g.TranslateTransform(0,h/2+5);
            }
            int shade=lamp ? 39 : id==11 || id>=18 ? 94 : w*4/5;
            for(int i=0;i<4;i++)
                Oval(g,Color.FromArgb(41,37,30,16),-shade/2-i*4,-14-i*2,shade+8*i,18+4*i);
            Rectangle dest=new Rectangle(-w/2+shift,-h+1,w,h);
            Rectangle src=id==6 ? new Rectangle(20,turn==2 ? 479 : 70,1210,317) :
                id<12 ? VergeArt[id] : works!=null ? Waterworks[id-12] : ValleyArt[id-12];
            if (id>=18) GroundTree(g,art,src,dest,at,11);
            else g.DrawImage(art,dest,src,GraphicsUnit.Pixel);
            // Keep the unlit paper shade in the tile cache. The live light
            // pass supplies the warm centre and glow without touching terrain.
            if (id==0) Oval(g,Color.FromArgb(157,85,66,45),-36,-82,24,30);
            g.Restore(saved);
            return true;
        }

        // Keep the grain at a much smaller scale than the player. Soil
        // showing through the turf varies continuously across tile edges.
        private static int Noise(int x,int y,int bits)
        {
            int n=1<<bits,u=x>>bits,v=y>>bits,a=x&(n-1),b=y&(n-1);
            int top=(DiveWorld.Scatter(u,v,bits)&255)*(n-a)+(DiveWorld.Scatter(u+1,v,bits)&255)*a;
            int bottom=(DiveWorld.Scatter(u,v+1,bits)&255)*(n-a)+(DiveWorld.Scatter(u+1,v+1,bits)&255)*a;
            return (top*(n-b)+bottom*b)>>(bits*2);
        }

        // A trunk ends inside its shadow. Clip the dangling roots in the
        // source, then let the grass overlap the cut at the ground plane.
        private static void GroundTree(Graphics g,Bitmap art,Rectangle src,Rectangle dest,int seed,int trim)
        {
            int cx=dest.X+dest.Width/2, y=dest.Bottom-12, r=dest.Width/5;
            int roots=src.Height*trim/100;
            src.Height-=roots;
            dest.Y-=12;
            for (int i=3;i>=0;i--)
                Oval(g,Color.FromArgb(72-i*14,32,31,12),cx-r-i*6,y-10-i*2,2*r+i*12,17+4*i);
            g.DrawImage(art,dest,src,GraphicsUnit.Pixel);
            // The first maple has a low spray of leaves beside the trunk.
            if (src.Left==GroveTrees[0].Left && src.Top==GroveTrees[0].Top)
                g.DrawImage(art,new Rectangle(dest.Left,y,dest.Width/3,roots*dest.Height/src.Height),
                    new Rectangle(src.Left,src.Bottom,src.Width/3,roots),GraphicsUnit.Pixel);
            using(var blade=new Pen(Color.Olive,1.6f))
                for (int i=0;i<64;i++)
                {
                    int a=DiveWorld.Scatter(i,seed,93);
                    int dx=a%(2*r)-r, v=y+1+(a>>10)%6-Math.Abs(dx)*4/r;
                    if (Math.Abs(dx)>r*2/3 && a%3!=0) continue;
                    blade.Color=Color.FromArgb(151,53+(a>>6)%65,73+(a>>8)%58,22+(a>>13)%29);
                    g.DrawLine(blade,cx+dx,v,cx+dx+(a>>3)%9-4,v-2-(a>>17)%8);
                }
        }

        private static readonly Rectangle[] GroveTrees={
            Rectangle.FromLTRB(2,42,433,434),Rectangle.FromLTRB(435,11,763,440),
            Rectangle.FromLTRB(765,2,1125,456),Rectangle.FromLTRB(1127,40,1534,435),
            Rectangle.FromLTRB(1,541,407,928),Rectangle.FromLTRB(408,514,755,945),
            Rectangle.FromLTRB(756,503,1116,946),Rectangle.FromLTRB(1118,538,1535,925)
        };

        private bool ForestTree(Graphics g,int type,int seed,int cx,int bottom,int h)
        {
            Bitmap art=Picture("groves");
            if (art==null) return false;
            int index=type+((seed>>7)&4);
            int w=Math.Min(h*(type==1 ? 68 : type==2 ? 79 : 96)/100,188);
            var saved=g.Save();
            g.TranslateTransform(cx,bottom);
            if ((seed&8)!=0) g.ScaleTransform(-1,1);
            GroundTree(g,art,GroveTrees[index],new Rectangle(-w/2,-h,w,h),seed,type==1 ? 12 : 14);
            g.Restore(saved);
            return true;
        }

        private static readonly Rectangle[] WildArt={
            Rectangle.FromLTRB(66,46,449,477),Rectangle.FromLTRB(512,21,1024,477),
            Rectangle.FromLTRB(1136,25,1423,484),Rectangle.FromLTRB(20,582,496,952),
            Rectangle.FromLTRB(570,519,961,997),Rectangle.FromLTRB(1127,590,1444,934)
        };

        private void WildDetail(Graphics g,int id,int cx,int bottom,int w)
        {
            Bitmap art=Picture("wilds");
            if (art==null) return;
            Rectangle src=WildArt[id];
            int h=w*src.Height/src.Width;
            Oval(g,Color.FromArgb(90,28,27,16),cx-w/2,bottom-w/4,w,w/4);
            g.DrawImage(art,new Rectangle(cx-w/2,bottom-h,w,h),src,GraphicsUnit.Pixel);
        }

        private void Landings(Graphics g)
        {
            Bitmap art=Picture("wilds");
            foreach (int p in DiveWorld.Docks)
            {
                int x=DiveWorld.X(p)*Unit,y=DiveWorld.Y(p)*Unit;
                bool east=DiveWorld.X(p)==36;
                int bank=east ? x+2*Unit : x;
                int side=east ? 1 : -1;
                Waterside(g,east ? 4 : 3,bank-side*62,y+192,74);
                Waterside(g,4,bank-side*95,y-21,49,true);
                WildDetail(g,east ? 2 : DiveWorld.Y(p)==35 ? 3 : 4,bank+side*32,y+195,east ? 50 : 71);
                Waterside(g,0,bank,y-14,85);
                Waterside(g,2,bank,y+176,64,true);
                Waterside(g,5,bank+(east ? -14 : 14),y+154,53);
                Box(g,Color.FromArgb(118,20,25,27),x-4,y+6,138,129);
                if (art!=null) g.DrawImage(art,new Rectangle(x-9,y-17,146,158),WildArt[0],GraphicsUnit.Pixel);
                else for (int i=0;i<8;i++) Box(g,Color.Peru,x,y+i*16,128,15);
            }
        }

        private void Meadow(Graphics g,Rectangle b)
        {
            int width=b.Width*Unit/3,height=b.Height*Unit/3;
            using (var turf=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            {
                var data=turf.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                var row=new int[width];
                try
                {
                    for(int y=0;y<height;y++)
                    {
                        for(int x=0;x<width;x++)
                        {
                            int detail=(DiveWorld.Scatter(x,y,174)&63)-32;
                            int soil=(Noise(x,y,6)*3+Noise(x,y,4)*2+Noise(x,y,2))/6+detail/2;
                            int a=Math.Min(188,48+Math.Abs(soil-113));
                            int tone=detail+(Noise(x,y,3)-128)/5;
                            int r=soil>153 ? 142 : soil>109 ? 108 : 54;
                            int green=soil>153 ? 98 : soil>109 ? 104 : 73;
                            row[x]=(a<<24)|((r+tone)<<16)|((green+tone)<<8)|(48+tone/2);
                        }
                        Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),width);
                    }
                }
                finally { turf.UnlockBits(data); }
                g.DrawImage(turf,b.X*Unit,b.Y*Unit,b.Width*Unit,b.Height*Unit);
            }
            var rng=new Random(307);
            using (var shadow=new Pen(Color.FromArgb(121,56,58,29),2))
            using (var sun=new Pen(Color.FromArgb(152,180,161,78)))
                for (int i=0;i<2300;i++)
                {
                    int x=rng.Next(Unit,b.Right*Unit),y=rng.Next(Unit,b.Bottom*Unit);
                    int n=rng.Next(4,12);
                    for (int j=0;j<n;j++)
                    {
                        int left=x+rng.Next(-9,10),top=y+rng.Next(-4,4);
                        int dx=rng.Next(-4,5),dy=rng.Next(3,9);
                        g.DrawLine(shadow,left,top,left+dx,top-dy);
                        g.DrawLine(sun,left+1,top-2,left+dx+1,top-dy);
                    }
                }
        }

        // Interpolate between the logical river centres at the same samples
        // as collision. Small variations only affect the bank and shallows.
        private static int RiverCentre(int y)
        {
            double row=y/(double)Unit-.5;
            int a=(int)Math.Floor(row);
            double t=row-a;
            return (int)((DiveWorld.RiverX(a+.5)*(1-t)+DiveWorld.RiverX(a+1.5)*t)*Unit);
        }

        private static readonly Rectangle[] BankSprites={
            new Rectangle(23,108,462,326), new Rectangle(548,18,431,453), new Rectangle(1055,130,451,284),
            new Rectangle(9,582,466,386), new Rectangle(568,594,402,336), new Rectangle(1043,550,479,436)
        };

        // Anchor the plants by their roots. The waterline, not the size of
        // the painted leaves, determines how much of the path stays clear.
        private void Waterside(Graphics g,int index,int cx,int bottom,int width,bool mirror=false)
        {
            Bitmap sheet=Picture("banks");
            if (sheet==null) return;
            var src=BankSprites[index];
            int height=width*src.Height/src.Width;
            bool floating=index==3 || index==4;
            if (floating) height=height*4/5;
            var save=g.Save();
            g.TranslateTransform(cx,bottom);
            if (mirror) g.ScaleTransform(-1,1);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            // Project only the opaque leaves onto the water. A round
            // blob here would show through every gap between the pads.
            if (floating)
                using (var shade=new ImageAttributes())
                {
                    var tint=new ColorMatrix();
                    tint.Matrix00=tint.Matrix11=tint.Matrix22=0;
                    tint.Matrix33=.34f;
                    shade.SetColorMatrix(tint);
                    int offset=Math.Max(2,width/18);
                    g.DrawImage(sheet,new Rectangle(-width/2+offset/2,-height+offset,width,height),
                        src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,shade);
                }
            else
                Oval(g,Color.FromArgb(72,28,31,15),-width*3/8,-height/4,width*3/4,height/4+2);
            g.DrawImage(sheet,new Rectangle(-width/2,-height,width,height),src,GraphicsUnit.Pixel);
            g.Restore(save);
        }

        private const int SpringX=(int)(11.4*Unit),SpringY=(int)(22.65*Unit);
        private const int SpringW=(int)(3.6*Unit),SpringH=(int)(1.98*Unit);

        private int[] waterGrain;
        private int[] WaterGrain()
        {
            return waterGrain ?? (waterGrain=WaterSample(Picture("shallow-water"),Color.SteelBlue));
        }

        private static int WaterColour(int x,int y,int depth,bool spring,int[] sample)
        {
            int detail=(DiveWorld.Scatter(x,y,72)&31)-16;
            depth+=(Noise(x,y,5)-128)/(spring ? 13 : 19)+(Noise(x,y,3)-128)/33;
            if (depth<0)
            {
                int shade=detail+(Noise(x,y,2)-128)/4;
                int a=Math.Max(0,224+depth*10+detail);
                int r=depth>=-4 ? 92 : 137;
                return (a<<24)|((r+shade)<<16)|((r-24+shade)<<8)|Math.Max(0,r-67+shade);
            }
            int grain=((sample[y%184*184+x%184]>>8)&255)/12;
            int shelf=Math.Max(0,40-depth);
            int light=grain+(Noise(x/3,y,4)-128)/18+(Noise(x,y*4,4)-128)/29;
            if (depth<3) light+=23+detail;
            int rWater=16+light+shelf,green=47+light+shelf+(spring ? 10 : 0);
            int blue=56+light+shelf*3/4;
            return unchecked((int)0xff000000)|(rWater<<16)|(green<<8)|blue;
        }

        private static void Glint(Graphics g,Pen pen,int x,int y,int phase,int hash)
        {
            int shine=Math.Min(phase,86-phase);
            pen.Color=Color.FromArgb(shine*2,174,226,218);
            int w=4+shine/5;
            g.DrawLine(pen,x,y,x+w,y-1);
            g.DrawLine(pen,x+w+2,y-1,x+w+6,y);
            if ((hash&1)!=0) g.DrawLine(pen,x-3,y+3,x+2,y+3);
        }

        // Both shores share this cached surface. Perturb the colour and
        // shallow shelf in world coordinates, keeping the tile centres fixed.
        private void Watercourse(Graphics g,bool spring)
        {
            int left=spring ? SpringX-SpringW-40 : 32*Unit,top=spring ? SpringY-SpringH-40 : 0;
            int width=spring ? 2*SpringW+80 : 8*Unit,height=spring ? 2*SpringH+80 : DiveWorld.Bounds(3).Bottom*Unit;
            int[] sample=WaterGrain();
            using (var water=new Bitmap(width,height,PixelFormat.Format32bppArgb))
            {
                var data=water.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                var row=new int[width];
                try
                {
                    for(int j=0;j<height;j++)
                    {
                        int y=top+j,center=spring ? SpringX : RiverCentre(y);
                        double v=(y-SpringY)/(double)SpringH;
                        for(int i=0;i<width;i++)
                        {
                            int x=i+left,d=Math.Abs(x-center);
                            double u=d/(double)SpringW;
                            int depth=spring ? (int)((1-Math.Sqrt(u*u+v*v))*SpringH) : 116-d;
                            if (depth< -34) { row[i]=0; continue; }
                            row[i]=WaterColour(x,y,depth,spring,sample);
                        }
                        Marshal.Copy(row,0,IntPtr.Add(data.Scan0,j*data.Stride),width);
                    }
                }
                finally { water.UnlockBits(data); }
                g.DrawImageUnscaled(water,left,top);
            }
        }

        private static bool UnderDeck(int y,int margin)
        {
            foreach(int top in DiveWorld.Crossings)
                if (y>=top*Unit-margin && y<=(top+DiveWorld.BridgeRows)*Unit+margin) return true;
            return false;
        }

        private void RiverBanks(Graphics g)
        {
            Watercourse(g,false);
            var rng=new Random(511);
            for(int side=-1;side<=1;side+=2)
                for(int y=22;y<DiveWorld.Bounds(3).Bottom*Unit;y+=rng.Next(36,143))
                {
                    if (UnderDeck(y,52)) continue;
                    int lip=RiverCentre(y)+side*rng.Next(108,121);
                    int group=rng.Next(6);
                    if (group!=1) Waterside(g,group==0 || group==3 ? 0 : 2,lip,y,rng.Next(24,58),side==1);
                    if (group>=3 || group==1)
                        Waterside(g,group==5 ? 5 : 1,lip-side*6,y+6,rng.Next(26,52),side<0);
                    if (group==2 || group==4)
                        Waterside(g,2,lip-side*11,y+14,rng.Next(12,24),side<0);
                }
        }

        // A few broken reflections run on the actor clock. Never repaint
        // the terrain for them or draw over the mill and bridge decks.
        private static void Reflections(Graphics g,Rectangle visible,int cell,int tick)
        {
            bool spring=visible.IntersectsWith(new Rectangle(7,20,9,6));
            bool river=visible.Left<40 && visible.Right>32;
            if (!river && !spring) return;
            var state=g.Save();
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            using (var pen=new Pen(Color.LightCyan,1.2f))
            {
                for(int i=spring ? -20 : visible.Top*4;i<(river ? visible.Bottom*4 : 0);i++)
                {
                    if (i>=0 && i<visible.Top*4) continue;
                    int hash=DiveWorld.Scatter(i+20,3,138);
                    int phase=(tick+(hash&127))&127;
                    if (phase>=86) continue;
                    int y=i<0 ? SpringY-69+hash%135 : i*16+phase/9;
                    if (i>=0 && (UnderDeck(y,40) || DiveWorld.Dock(35,y/Unit)>=0 || DiveWorld.Dock(36,y/Unit)>=0)) continue;
                    int x=i<0 ? SpringX-141+(hash>>9)%270 : RiverCentre(y)-74+(hash>>9)%130;
                    if (i<0 && ((x>SpringX-160 && x<SpringX-20 && y>SpringY-27) ||
                        (x>SpringX+62 && y<SpringY+20))) continue;
                    Glint(g,pen,x,y,phase,hash);
                }
            }
            g.Restore(state);
        }

        // Leave the footprint clear in front. The sheeting comes off once
        // the foundations are in, then only the fitter's tools remain.
        private bool Scaffold(Graphics g,Rectangle plot,int stage)
        {
            Bitmap art=Picture("renovation");
            if (art==null) return false;
            int width=plot.Width-8,height=width*9/20;
            int x=plot.Left+4,bottom=plot.Bottom+3;
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if (stage==2)
            {
                x=plot.Right-103;
                Oval(g,Color.FromArgb(133,46,25,11),x-3,bottom-14,106,20);
                g.DrawImage(art,new Rectangle(x,bottom-48,98,48),new Rectangle(1174,350,312,115),GraphicsUnit.Pixel);
                g.DrawImage(art,new Rectangle(x+14,bottom-71,54,32),new Rectangle(1188,206,181,85),GraphicsUnit.Pixel);
            }
            else
            {
                Oval(g,Color.FromArgb(120,34,24,12),x,bottom-22,width,27);
                Rectangle src=new Rectangle(stage==0 ? 11 : 780,91,747,407);
                g.DrawImage(art,new Rectangle(x,bottom-height,width,height),src,GraphicsUnit.Pixel);
            }
            g.Restore(state);
            return true;
        }

        private bool MarketTable(Graphics g,bool tools,int width,int turn,bool left,bool right)
        {
            Bitmap art=Picture("renovation");
            if (art==null) return false;
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            // Keep the front feet facing south. End-on views show the
            // working surface without rotating the legs onto their side.
            bool endOn=(turn&1)!=0;
            if (turn==2)
            {
                g.TranslateTransform(width,Unit);
                g.RotateTransform(180);
                bool swap=left; left=right; right=swap;
            }
            int a=(tools ? 780 : 11)+(left ? 55 : 0);
            int b=(tools ? 1522 : 750)-(right ? 55 : 0);
            int top=tools ? 613 : 599;
            int rise=endOn ? 0 : tools ? 15 : 8;
            var src=Rectangle.FromLTRB(a,top,b,endOn ? 858 : 959);
            Box(g,Color.FromArgb(79,39,23,9),0,Unit-19,width,19);
            g.DrawImage(art,new Rectangle(0,-rise,width,Unit+rise),src,GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        private bool TimberDeck(Graphics g,int x,int y,int w,int h)
        {
            Bitmap art=Picture("verge");
            if (art==null) return false;
            GraphicsState state=g.Save();
            g.TranslateTransform(x-8,y+h);
            g.RotateTransform(-90);
            Box(g,Color.FromArgb(64,43,31),0,0,h,w+16);
            for(int i=0;i<16;i++)
            {
                int n=DiveWorld.Scatter(i,y,12);
                int u=i*17;
                g.DrawImage(art,new Rectangle(0,u,h,16),new Rectangle(822+n%68,468+n/31%25,220,12),GraphicsUnit.Pixel);
                Box(g,Color.FromArgb(74+n%54,83,44,16),0,u,h,16);
                Box(g,Color.FromArgb(98,238,193,116),3,u,h-6,1);
                for(int j=0;j<2;j++)
                {
                    int a=j==0 ? 17 : h-17;
                    Oval(g,Color.FromArgb(81,54,36),a,u+6,4,4);
                    Box(g,Color.Tan,a+1,u+6,2,1);
                }
            }
            g.Restore(state);
            return true;
        }

        // Turn the stack by exchanging positions. The faces stay upright
        // and each lid has the same projection as the tops of the posts.
        private static void Freight(Graphics g,Bitmap art,bool pair,int turn)
        {
            bool across=(turn&1)==0;
            for(int i=0;i<(pair ? 2 : 1);i++)
            {
                int along=pair ? 9+i*46 : 0;
                int x=32+(across ? along : 0),y=56+(across ? 0 : along);
                bool barrel=pair && i==(turn>=2 ? 0 : 1);
                int width=DoorHeight*(barrel ? 5 : 6)/7;
                int height=barrel ? DoorHeight*5/6 : width;
                int front=height*3/7;
                Oval(g,Color.FromArgb(84,36,24,12),x-width/2-4,y-24,width+12,29);
                Oval(g,Color.FromArgb(85,31,19,10),x-width/2,y-27,width+2,28);
                int left=barrel ? 433 : 41,span=barrel ? 292 : 391;
                g.DrawImage(art,new Rectangle(x-width/2,y-height,width,height-front),new Rectangle(left,84,span,271),GraphicsUnit.Pixel);
                g.DrawImage(art,new Rectangle(x-width/2,y-front,width,front),new Rectangle(left,355,span,98),GraphicsUnit.Pixel);
            }
        }

        private bool RailAt(int p)
        {
            string kind=World.Kind(p);
            return kind=="picket" || kind==DiveWorld.FarmGate || kind=="neoni-coop-fence-straight";
        }

        private static void Post(Graphics g,Bitmap art,int cx,int top)
        {
            Oval(g,Color.FromArgb(103,40,26,15),cx-12,top+38,27,12);
            g.DrawImage(art,new Rectangle(cx-10,top,20,47),new Rectangle(291,567,178,417),GraphicsUnit.Pixel);
        }

        private void TimberRail(Graphics g,Bitmap art,int at,int turn,int tiles)
        {
            bool west=RailAt(at-1),east=RailAt(at+tiles);
            bool north=RailAt(at-100),south=RailAt(at+tiles*100);
            bool side=(turn&1)!=0 || (tiles==1 && !west && !east && (north || south));
            if (side || tiles==1 && (north || south))
            {
                int end=side ? tiles*Unit : Unit;
                int start=north ? 0 : side ? 9 : 18;
                int finish=south ? end : side ? end-12 : 18;
                if (finish>start)
                {
                    Box(g,Color.FromArgb(78,46,32,17),26,start,17,finish-start);
                    GraphicsState state=g.Save();
                    g.TranslateTransform(38,start);
                    g.RotateTransform(90);
                    g.DrawImage(art,new Rectangle(0,0,finish-start,12),new Rectangle(914,190,475,43),GraphicsUnit.Pixel);
                    g.Restore(state);
                }
                if (side)
                {
                    if (!north || !south || tiles==2 || DiveWorld.Y(at)%2==0) Post(g,art,32,9);
                    if (tiles==2 && !south) Post(g,art,32,end-49);
                    return;
                }
            }
            int width=tiles*Unit;
            int left=west ? 0 : 10,right=width-(east ? 0 : 10);
            Oval(g,Color.FromArgb(84,37,31,17),0,41,width,18);
            g.DrawImage(art,new Rectangle(left,18,right-left,30),new Rectangle(914,188,475,169),GraphicsUnit.Pixel);
            if (tiles==1 && (north || south)) Post(g,art,32,10);
            else
            {
                if (!west) Post(g,art,10,10);
                else if (tiles==2 || DiveWorld.X(at)%2==0 && east) Post(g,art,0,10);
                if (!east) Post(g,art,width-10,10);
            }
        }
    }
}
