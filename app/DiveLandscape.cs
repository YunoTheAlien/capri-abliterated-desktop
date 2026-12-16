using System;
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

        internal void PreviewFront(Graphics g,int index,Rectangle box,int cell)
        {
            var state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(cell/(float)Unit,cell/(float)Unit);
            Shopfront(g,index,new Rectangle(0,0,box.Width/cell*Unit,box.Height/cell*Unit));
            g.Restore(state);
        }

        private void Shopfront(Graphics g, int i, Rectangle plot)
        {
            Bitmap roofs=Picture("rooftops");
            Bitmap houses=roofs ?? Picture("machiya");
            int x = plot.X, y = plot.Y, w = plot.Width, h = plot.Height;
            Oval(g, Color.FromArgb(111, 33, 54, 27), x - 20, y + h - 38, w + 40, 52);
            Threshold(g,plot);
            int index=i==6 ? 3 : i;
            Rectangle face=Rectangle.FromLTRB(x-14,y-(index==1 || index==3 ? 60 : 36),plot.Right+14,plot.Bottom+4);
            if (roofs!=null) DoorScale(g,roofs,index,face);
            else if (houses!=null) g.DrawImage(houses,face,Exteriors[index],GraphicsUnit.Pixel);
            else DrawPiece(g,i==5 ? "home" : DiveWorld.Buildings[index],face);
            if (i == 5 || i==6 || World.Open(i))
            {
                if (houses!=null && i!=6) ShopSign(g,i,face);
                return;
            }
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
            int[] cuts = { 0, 246, 505, 750, 996, 1254 };
            int row = floor - 7;
            Rectangle source = Rectangle.FromLTRB(counter ? 625 : 0, cuts[row], counter ? 1254 : 619, cuts[row+1]);
            Rectangle box = counter ? new Rectangle(x-4,y-8,Unit*3+8,74) : new Rectangle(x-7,y-12,Unit*4+14,79);
            Bitmap art = Picture("interiors");
            if (art != null) g.DrawImage(art, box, source, GraphicsUnit.Pixel);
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

        private void Woods(Graphics g, Rectangle b)
        {
            for (int y = b.Top; y < b.Bottom; y++)
                for (int x = b.Left; x < b.Right; x++)
                {
                    int p = DiveWorld.Cell(floor, x, y);
                    if (World.Kind(p) != "canopy") continue;
                    Oval(g, Color.FromArgb(106, 32, 77, 49), x*Unit-17, y*Unit-20, Unit+34, Unit+40);
                }
            int[] species = { 0, 2, 7, 1, 2, 0, 6, 7, 2, 4, 5, 6 };
            for (int y = b.Top; y < b.Bottom; y++)
                for (int x = b.Left; x < b.Right; x++)
                {
                    int p = DiveWorld.Cell(floor, x, y);
                    if (World.Kind(p) != "canopy") continue;
                    int hash = DiveWorld.Scatter(x,y,46);
                    float u = x + .17f + hash%68 / 100f, v = y + 1.07f + (hash / 100)%65 / 100f;
                    if (y >= b.Bottom-2) v += .68f;
                    if (y <= b.Top+2) v += .44f;
                    if (y == b.Bottom - 1 || x == b.Left || x == b.Right - 1)
                    {
                        int seed=DiveWorld.Scatter(x,y,83);
                        Grove(g, species[seed%species.Length], x+.23f+seed%57/100f,
                            y+1.8f+(seed/41)%89/100f, 3.1f+(seed/19)%112/100f);
                    }
                    if (floor==3 && y>=31 && hash%4!=0 &&
                        ForestTree(g,DiveWorld.Forest(x,y),hash,(int)(u*Unit),(int)(v*Unit),178+hash%65)) continue;
                    bool clearing=DiveWorld.InGlade(p-100) || DiveWorld.InGlade(p-200) || DiveWorld.InGlade(p-300);
                    if (hash % 5 != 0 || World.Kind(p+1) != "canopy")
                        Grove(g, species[(hash/23) % species.Length], u, v, clearing ? 1.88f : 2.45f + (hash/11)%144 / 100f);
                    if (!clearing && World.Kind(p-1)=="canopy" && World.Kind(p+1)=="canopy")
                        Grove(g, hash % 7 == 0 ? 14 : 8, u+.24f, v+.26f, 1.28f);
                }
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

        private void Landscape(Graphics g, Rectangle b)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(-b.Left*Unit, -b.Top*Unit);
            if (floor == 0 || floor == 3)
            {
                if (floor == 0 && !World.S.Modular) HomeDetails(g);
                if (floor == 0)
                    foreach (int p in World.S.Floors.Keys)
                        if (DiveWorld.Z(p) == 0) g.ExcludeClip(new Rectangle(DiveWorld.X(p)*Unit,DiveWorld.Y(p)*Unit,Unit,Unit));
                if (floor==3) Meadow(g,b);
                else Box(g, Color.FromArgb(45,149,196,79),b.Left*Unit,b.Top*Unit,b.Width*Unit,b.Height*Unit);
                Random rng = new Random(1911);
                for (int i = 0; i < b.Width*b.Height; i++)
                {
                    int x = rng.Next(b.Left*Unit,b.Right*Unit), y = rng.Next(b.Top*Unit,b.Bottom*Unit);
                    if (floor!=3) Oval(g, Color.FromArgb(21, i % 2 == 0 ? Color.ForestGreen : Color.Gold), x-52,y-27,104,54);
                    if (rng.Next(6)==0 && floor!=3 && !DiveWorld.InGlade(DiveWorld.Cell(floor,x/Unit,y/Unit))) Grove(g, i%4==0 ? 13 : 10, x/(float)Unit, y/(float)Unit, rng.Next(30,70)/100f);
                }
                if (floor == 3)
                {
                    Color[] shadeByArea={Color.FromArgb(116,54,16),Color.FromArgb(19,65,32),
                        Color.FromArgb(9,49,65),Color.FromArgb(71,35,86)};
                    Color[] petals={Color.OrangeRed,Color.YellowGreen,Color.Olive,Color.Plum};
                    for (int y=31;y<b.Bottom;y++)
                        for (int x=b.Left;x<b.Right;x++)
                        {
                            if (Math.Abs(x-DiveWorld.RiverX(y))<2.3) continue;
                            int hash=DiveWorld.Scatter(x,y,82);
                            int area=DiveWorld.Forest(x,y);
                            int shade=Math.Min(46,(y-30)*7);
                            Oval(g,Color.FromArgb(shade,shadeByArea[area]),x*Unit-78+hash%42,y*Unit-57,181,157);
                            for (int i=0;i<hash%15;i++)
                            {
                                int k=DiveWorld.Scatter(x,y,i);
                                Oval(g,Color.FromArgb(80+k%94,petals[area]),x*Unit+(k>>12)%65,y*Unit+(k>>6)%65,3+k%6,2+k%3);
                            }
                            if (hash%3==1) Grove(g,hash%2==0 ? 13 : 10,x+.33f,y+.43f,.28f+hash%17/100f);
                        }
                    Streets(g,b);
                    Outskirts(g);
                    Landings(g);
                    Pool(g);

                }
                else
                {
                    // Both branches share a mask, including the junction.
                    Streets(g,new Rectangle(15,16,17,10));
                    foreach (int at in new[] { 1712,1812,1813,1828,1811,1728,2114,2115,2116,2117,2223 })
                    {
                        int x = at%100, y = at/100;
                        if (World.At(at) != 0 || DiveWorld.InGlade(at)) continue;
                        Harvest(g,15,x*Unit+33,(y+1)*Unit,at%2==0 ? 52 : 74);
                    }
                    if (World.At(1915) == 0 && World.At(2015) == 0 && World.Kind(1916).StartsWith("neoni-grow-bed"))
                    {
                        Harvest(g,12,15*Unit+35,20*Unit,54);
                        Harvest(g,13,15*Unit+37,21*Unit,53);
                    }
                    if (World.At(1924) == 0 && World.Kind(1922).StartsWith("neoni-grow-bed")) Harvest(g,14,24*Unit+32,20*Unit,48);
                }
                Woods(g,b);
                Footpaths(g,b);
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
                Box(g,Color.FromArgb(176, floor == 1 ? Color.Maroon : Color.DarkSlateBlue),left*Unit,top*Unit,width*Unit,4*Unit);
                using (Pen trim = new Pen(Color.BurlyWood, 3))
                    for (int i = 7; i < 20; i+=9) g.DrawRectangle(trim,left*Unit+i,top*Unit+i,width*Unit-2*i,4*Unit-2*i);
            }
            else if (floor >= 7 && floor<12)
            {
                Color rug = new[] { Color.DarkOliveGreen, Color.Maroon, Color.SaddleBrown, Color.Teal, Color.DarkSlateBlue }[floor-7];
                int left = b.Left*Unit, top = b.Top*Unit, width = b.Width*Unit, height = b.Height*Unit;
                Box(g,Color.FromArgb(184,58,30,18),left,top,width,Unit);
                Box(g,Color.FromArgb(177,49,23,18),left,top,Unit,height);
                Box(g,Color.FromArgb(177,49,23,18),left+width-Unit,top,Unit,height);
                Box(g,Color.FromArgb(177,49,23,18),left,top+height-Unit,width,Unit);
                for (int x = 17; x <= 23; x+=6)
                {
                    using (GraphicsPath lantern = new GraphicsPath())
                    {
                        lantern.AddEllipse(x*Unit-61,top-45,186,186);
                        using (PathGradientBrush glow = new PathGradientBrush(lantern))
                        {
                            glow.CenterColor = Color.FromArgb(130,255,174,71);
                            glow.SurroundColors = new[] { Color.Transparent };
                            g.FillPath(glow,lantern);
                        }
                    }
                }
                Box(g, Color.FromArgb(178,rug), 19*Unit,14*Unit,3*Unit,4*Unit);
                using (Pen trim = new Pen(Color.BurlyWood, 3))
                    for (int i = 7; i < 20; i+=9) g.DrawRectangle(trim,19*Unit+i,14*Unit+i,3*Unit-2*i,4*Unit-2*i);
            }
            g.Restore(state);
        }
    }
}
