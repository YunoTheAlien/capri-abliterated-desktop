using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        private static readonly string[] Furniture = { "neoni-queen-bed", "neoni-bedside-table",
            "neoni-low-bookshelf", "window", "neoni-starter-refrigerator", "neoni-starter-stove",
            "neoni-sink-counter", "neoni-craft-workbench", "neoni-dining-set", "neoni-three-seat-sofa",
            "neoni-coffee-table", "neoni-armchair", "neoni-trailing-houseplant", "neoni-porch-planter", "up", "down" };
        private static readonly Rectangle[] HomeIcons = {
            new Rectangle(26,3,279,312),new Rectangle(382,36,177,268),new Rectangle(621,0,305,311),new Rectangle(941,11,313,304),
            new Rectangle(74,318,196,312),new Rectangle(340,321,234,309),new Rectangle(607,316,322,317),new Rectangle(936,337,318,290),
            new Rectangle(12,635,289,296),new Rectangle(303,667,328,227),new Rectangle(633,648,309,254),new Rectangle(960,635,259,289),
            new Rectangle(36,943,241,311),new Rectangle(346,963,241,290),new Rectangle(633,936,295,318),new Rectangle(950,930,292,322)
        };

        private bool Furnishing(Graphics g, string kind, Rectangle box)
        {
            int i = Array.IndexOf(Furniture,kind);
            if (i < 0) return false;
            Bitmap art = Picture("hearth");
            if (art == null) return false;
            int w = box.Width, h = box.Height;
            if (i == 2 || i == 6 || i == 7) h = 99;
            else if (i == 4 || i == 5) h = 93;
            else if (i == 9) h = 89;
            else if (i == 10) h = 66;
            else if (i == 12) h = 78;
            int x = box.X, y = box.Bottom-h;
            if (i != 3) Oval(g,Color.FromArgb(82,32,19,23),x+3,box.Bottom-18,w-6,22);
            g.DrawImage(art,new Rectangle(x,y,w,h),HomeIcons[i],GraphicsUnit.Pixel);
            return true;
        }

        private static void Steel(Graphics g,int x,int y,int w,int h,bool upright=false)
        {
            Rectangle panel=new Rectangle(x,y,w,h);
            using (var brush=new LinearGradientBrush(panel,Color.FromArgb(142,152,154),Color.FromArgb(47,54,60),
                upright ? LinearGradientMode.Horizontal : LinearGradientMode.Vertical))
            {
                brush.Blend=new Blend { Positions=new[] {0f,.18f,.52f,1f}, Factors=new[] {0f,.51f,.67f,1f} };
                g.FillRectangle(brush,panel);
            }
            Box(g,Color.FromArgb(172,187,183),x,y,w,1);
            Box(g,Color.FromArgb(30,33,37),x,y+h-1,w,1);
        }

        // A recessed stairwell narrows into shadow. The raised flight has open rails.
        private static void HouseStairs(Graphics g,Rectangle box,bool up)
        {
            GraphicsState state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/64f,box.Height/64f);
            Color rim=Color.FromArgb(25,27,31), aqua=Color.FromArgb(68,209,213);
            Box(g,Color.FromArgb(80,13,15,19),4,up ? 12 : 9,56,52);
            Box(g,rim,5,up ? 7 : 5,54,53);
            Steel(g,6,up ? 8 : 6,52,50);
            Box(g,Color.FromArgb(10,14,19),10,10,44,42);
            for (int i=0;i<6;i++)
            {
                int inset=up ? 0 : (5-i)*2;
                int y=10+i*7;
                Steel(g,11+inset,y,42-2*inset,6);
                Box(g,Color.FromArgb(75,16,22,28),13+inset,y+2,38-2*inset,1);
                if (!up) Box(g,Color.FromArgb(215-38*i,5,10,16),11+inset,y,42-2*inset,6);
            }
            foreach (int side in new[] {6,51})
            {
                if (up)
                {
                    Box(g,rim,side-1,3,9,48);
                    Steel(g,side+1,4,5,44,true);
                    for (int y=3;y<=45;y+=21)
                    {
                        Box(g,rim,side-1,y,9,9);
                        Steel(g,side,y,7,7);
                        Box(g,aqua,side+2,y+2,3,1);
                    }
                }
                else
                {
                    Steel(g,side,6,7,50,true);
                    foreach (int y in new[] {8,51}) Oval(g,rim,side+2,y,3,3);
                }
            }
            if (!up)
            {
                // Raised lid with an inset underside, two hinges and a task light.
                Box(g,rim,6,0,52,17);
                Steel(g,7,1,50,15);
                Box(g,rim,11,4,42,9);
                Box(g,Color.FromArgb(52,60,65),12,5,40,7);
                Steel(g,10,14,9,4);
                Steel(g,45,14,9,4);
                Box(g,aqua,26,13,12,1);
            }
            // One clear landing stone spans one character space.
            Steel(g,2,56,60,8);
            Box(g,rim,22,50,20,8);
            using (Pen strip=new Pen(aqua,1.6f))
                g.DrawLines(strip,new[] {new Point(27,up ? 55 : 52),new Point(32,up ? 52 : 55),new Point(37,up ? 55 : 52)});
            g.Restore(state);
        }

        private void Windows(Graphics g, Rectangle b)
        {
            foreach (int col in floor == 0 ? new[] {16,25} : new[] {19})
            {
                int at = DiveWorld.Cell(floor,col,10);
                if (World.Kind(at) != "wall" || World.Kind(at+1) != "wall") continue;
                int x = (col-b.Left)*Unit, y = (10-b.Top)*Unit;
                if (floor==2 && !World.S.Floors.ContainsKey(at-100)) y-=RearLift*2/3;
                Shine(g,x+Unit,y+Unit,Color.FromArgb(104,255,213,124),165);
                Furnishing(g,"window",new Rectangle(x+7,y,114,77));
            }
        }

        private static readonly Rectangle[] VillageIcons = {
            new Rectangle(19,34,401,377), new Rectangle(430,132,392,239), new Rectangle(829,33,409,383),
            new Rectangle(20,466,388,333),new Rectangle(478,455,303,353),new Rectangle(830,423,412,389),
            new Rectangle(37,878,371,277),new Rectangle(425,930,402,206),new Rectangle(921,827,210,371)
        };
        private void VillageIcon(Graphics g, int id, int center, int bottom, int w, int h)
        {
            Bitmap art = Picture("riverside");
            if (art == null) return;
            g.DrawImage(art,new Rectangle(center-w/2,bottom-h,w,h),VillageIcons[id],GraphicsUnit.Pixel);
        }

        private void RiversidePiece(Graphics g,int i,int x,int y)
        {
            Size size = DiveWorld.GardenSizes[i];
            int mid = x+size.Width*32, bottom = y+size.Height*Unit;
            int[] widths = {385,300,163,142,183,152,144,74};
            int[] heights = {365,269,145,160,188,107,80,115};
            int w = widths[i], h = heights[i];
            Oval(g,Color.FromArgb(96,32,48,24),mid-w/2,bottom-32,w,47);
            VillageIcon(g,i==0 ? 0 : i+1,mid,bottom+3,w,h);
        }

        // The deck covers the same two rows as movement. Extend the paving
        // into the bank so travellers never step across a strip of open water.
        private void StoneBridge(Graphics g,int row)
        {
            int x=DiveWorld.BridgeLeft*Unit, y=row*Unit;
            int w=DiveWorld.BridgeWidth*Unit, h=DiveWorld.BridgeRows*Unit;
            var rng=new Random(row*113);
            Box(g,Color.FromArgb(112,10,24,37),x-3,y-21,w+6,h+59);
            Box(g,Color.FromArgb(56,46,43),x-9,y-15,w+18,h+37);
            for(int i=0;i<9;i++) Stone(g,x-8+i*30,y+h+4,29,15,94+rng.Next(13));
            Box(g,Color.FromArgb(96,81,67),x-11,y-6,w+22,h+11);
            if (!TimberDeck(g,x,y,w,h)) for(int r=0;r<6;r++)
            {
                int top=y-5+r*23;
                for(int u=x-11;u<x+w+10;)
                {
                    int n=u==x-11 && r%2==1 ? 18 : rng.Next(29,44);
                    if (x+w+11-u-n<16) n=x+w+11-u;
                    Stone(g,u,top,n-1,21,rng.Next(131,158));
                    if (rng.Next(5)==1)
                    {
                        int start=u+n/2;
                        using (var line=new Pen(Color.FromArgb(101,75,57,49)))
                            g.DrawLines(line,new[] {new Point(start,top+1),new Point(start-3,top+6),new Point(start,top+9),new Point(start-5,top+14)});
                    }
                    u+=n;
                }
            }
            Bitmap stonework=Picture("crossings");
            for(int side=0;side<2;side++)
            {
                int v=side==0 ? y-21 : y+h-10;
                Box(g,Color.FromArgb(56,47,46),x-7,v-2,w+14,23);
                Box(g,Color.FromArgb(90,80,75),x-6,v+9,w+12,9);
                for(int i=0;i<8;i++)
                {
                    int u=x+i*32;
                    if (stonework==null) Stone(g,u,v,31,12,rng.Next(112,137));
                    else
                    {
                        int cut=(i+side+row)%3;
                        int left=cut==0 ? 805 : cut==1 ? 1005 : 1282;
                        int width=cut==0 ? 201 : cut==1 ? 277 : 217;
                        g.DrawImage(stonework,new Rectangle(u,v-1,32,15),new Rectangle(left,654,width,126),GraphicsUnit.Pixel);
                    }
                    Box(g,Color.FromArgb(50,40,38),u,v+12,2,7);
                }
                for(int end=0;end<2;end++)
                {
                    int u=x+end*w-13;
                    Box(g,Color.FromArgb(49,41,41),u,v-9,26,32);
                    Box(g,Color.FromArgb(88,75,69),u+2,v-5,22,24);
                    Stone(g,u+1,v-8,24,21,113);
                    Stone(g,u+5,v-5,16,13,133);
                }
            }
            using (var shade=new LinearGradientBrush(new Rectangle(x,y-2,w,23),Color.FromArgb(107,43,31,27),Color.Transparent,90))
                g.FillRectangle(shade,x,y-2,w,23);
        }

        private void BridgeFront(Graphics g,Rectangle bounds,int cell)
        {
            foreach (int row in DiveWorld.Crossings)
            {
                int bottom=(row+DiveWorld.BridgeRows)*cell;
                int rise=Math.Max(1,10*cell/Unit);
                Rectangle dest=new Rectangle(DiveWorld.BridgeLeft*cell,bottom-rise,DiveWorld.BridgeWidth*cell,rise+2);
                if (!g.IsVisible(dest)) continue;
                g.DrawImage(ground,dest,new RectangleF((DiveWorld.BridgeLeft-bounds.Left)*Unit,
                    (row+DiveWorld.BridgeRows-bounds.Top)*Unit-rise*Unit/(float)cell,DiveWorld.BridgeWidth*Unit,
                    (rise+2)*Unit/(float)cell),GraphicsUnit.Pixel);
            }
        }

        private void Outskirts(Graphics g)
        {
            RiverBanks(g);
            foreach (int top in DiveWorld.Crossings) StoneBridge(g,top);
        }

        // Draw the portions of the cached scenery that are in front of the actor's feet.
        // Fade the overlap so the face and the interaction target stay readable.
        private void Foreground(Graphics g, Rectangle bounds, int pos, int cell,Point offset)
        {
            int cx = DiveWorld.X(pos), cy = DiveWorld.Y(pos);
            if (floor==3 && DiveWorld.Dock(cx,cy)>=0) return;
            float x = cx+.5f+offset.X/(float)cell, feet = cy+1+offset.Y/(float)cell;
            cx=(int)x;
            cy=(int)Math.Round(feet)-1;
            // Shop roofs extend into the walking row behind them. Let the ridge
            // cover the feet while keeping the traveller's head visible.
            if (floor==3)
            {
                int at=World.At(DiveWorld.Cell(3,cx,cy+1));
                if (at!=0)
                {
                    string kind=World.TownShape(World.Kind(at),at);
                    int index=kind=="home" ? 5 : kind==DiveWorld.Cottage ? 3 : Array.IndexOf(DiveWorld.Buildings,kind);
                    if (index>=0 && Picture("rooftops")!=null)
                    {
                        Size size=World.Foot(kind);
                        var plot=new Rectangle(DiveWorld.X(at)*Unit,DiveWorld.Y(at)*Unit,size.Width*Unit,size.Height*Unit);
                        var state=g.Save();
                        g.SetClip(new RectangleF((x-.5f)*cell,(feet-.64f)*cell,cell,.68f*cell),CombineMode.Intersect);
                        g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
                        Rectangle face=FrontBox(index,plot);
                        if (!KyotoFront(g,kind==DiveWorld.Cottage ? 6 : index,at,face) &&
                            (kind!=DiveWorld.Cottage || !CottageFront(g,at,face)))
                            DoorScale(g,StreetRoof(kind==DiveWorld.Cottage ? 6 : index),index,face);
                        g.Restore(state);
                        return;
                    }
                }
            }
            bool covered = false;
            for (int row = cy+1; row <= cy+3 && !covered; row++)
                for (int col = cx-1; col <= cx+1; col++)
                {
                    string kind = World.Kind(DiveWorld.Cell(floor,col,row));
                    if (kind == "apple" || kind == "canopy" || kind == "cherry" ||
                        (row <= cy+2 && (kind == "tree" || kind==DiveWorld.TreeWall)) ||
                        (row == cy+1 && (kind == "arbour" || kind == "mill" || kind == "well")))
                    { covered = true; break; }
                }
            if (!covered) return;
            int left = (int)((x-.51f)*cell), top = (int)((feet-.77f)*cell);
            Rectangle dest = new Rectangle(left,top,cell,cell*4/5);
            using (System.Drawing.Imaging.ImageAttributes fade = new System.Drawing.Imaging.ImageAttributes())
            {
                System.Drawing.Imaging.ColorMatrix colors = new System.Drawing.Imaging.ColorMatrix();
                colors.Matrix33 = floor==3 && World.MarketOpen && DiveWorld.Distance(pos,World.Pavilion)<=9 ? .15f : .36f;
                fade.SetColorMatrix(colors);
                g.DrawImage(ground,dest,(left/(float)cell-bounds.X)*Unit,(top/(float)cell-bounds.Y)*Unit,
                    dest.Width*Unit/(float)cell,dest.Height*Unit/(float)cell,GraphicsUnit.Pixel,fade);
            }
        }
    }
}
