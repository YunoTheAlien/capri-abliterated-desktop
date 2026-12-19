using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed partial class DiveSession
    {
        internal sealed class MapPlace
        {
            internal int At;
            internal string Name;
            internal Rectangle Icon;
        }

        // A separate illustration in map coordinates. Don't change the
        // active floor, camera or the walking view's terrain cache.
        internal const int MapX=20,MapY=16;
        internal static Point MapPoint(int p)
        {
            return new Point((DiveWorld.X(p)-1)*MapX+MapX/2,(DiveWorld.Y(p)-1)*MapY+MapY/2);
        }

        internal int OnMap(int p)
        {
            int z=DiveWorld.Z(p);
            if (z==3) return p;
            if (z==DiveWorld.Harbour) return DiveWorld.Docks[1];
            if (z>=7 && z<12) return World.S.Lots[z-7];
            foreach (var gate in World.S.Travel)
            {
                if (DiveWorld.Z(gate.Key)!=3) continue;
                int door=DiveWorld.Z(gate.Value);
                if (door==(z<=2 ? 0 : z<=6 ? 4 : z)) return gate.Key;
            }
            return 0;
        }

        private static readonly Color Ink=Color.FromArgb(82,48,27);
        private static void Parchment(Bitmap page)
        {
            var area=new Rectangle(Point.Empty,page.Size);
            var data=page.LockBits(area,System.Drawing.Imaging.ImageLockMode.WriteOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                var row=new int[page.Width];
                for (int y=0;y<page.Height;y++)
                {
                    int border=Math.Min(y,page.Height-y-1);
                    for (int x=0;x<page.Width;x++)
                    {
                        int edge=Math.Min(border,Math.Min(x,page.Width-x-1));
                        int tone=(Noise(x,y,7)-128)/9+(Noise(x,y,4)-128)/15+
                            (DiveWorld.Scatter(x,y,384)&15)-8-Math.Max(0,58-edge)/2;
                        row[x]=unchecked((int)0xff000000)|((214+tone)<<16)|((178+tone)<<8)|(117+tone);
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),row.Length);
                }
            }
            finally { page.UnlockBits(data); }
        }

        private static void SketchTree(Graphics g,Pen ink,int x,int y,int n,bool pine)
        {
            g.DrawLine(ink,x,y,x+1,y-n/2);
            g.DrawLine(ink,x,y-3,x-n/5,y-n/3);
            if (pine)
            {
                for (int i=0;i<3;i++)
                {
                    int tip=y-n+i*n/5,r=(i+2)*n/12;
                    g.DrawLines(ink,new[] {new Point(x-r,tip+n/3),new Point(x,tip),new Point(x+r,tip+n/3)});
                }
            }
            else
            {
                var crown=new List<Point>();
                for(int i=0;i<18;i++)
                {
                    double a=i*Math.PI/9;
                    double r=n*(.31+(DiveWorld.Scatter(x,y,i)%12)*.01);
                    crown.Add(new Point(x+(int)(r*Math.Cos(a)),y-n*2/3+(int)(r*Math.Sin(a))));
                }
                g.DrawClosedCurve(ink,crown.ToArray(),.21f,FillMode.Winding);
                for(int i=0;i<3;i++) g.DrawLine(ink,x+2+i*3,y-n/2,x+4+i*3,y-n*2/3);
            }
            g.DrawLine(ink,x-n/4,y+1,x+n/6,y+1);
        }

        private static void SketchWater(Graphics g,GraphicsPath path,Random rng)
        {
            using (var wash=new SolidBrush(Color.FromArgb(133,85,121,119))) g.FillPath(wash,path);
            using (var coast=new Pen(Ink,2)) g.DrawPath(coast,path);
            var state=g.Save();
            g.SetClip(path);
            Rectangle area=Rectangle.Ceiling(path.GetBounds());
            using (var ripple=new Pen(Color.FromArgb(142,255,231,176),1.7f))
                for (int i=0;i<area.Height/2;i++)
                    g.DrawArc(ripple,rng.Next(area.Left,area.Right),rng.Next(area.Top,area.Bottom),rng.Next(9,25),5,10,160);
            g.Restore(state);
        }

        private void SketchStamp(Graphics g,int index,Rectangle box)
        {
            Bitmap art=Picture("relics");
            if (art==null) { g.DrawRectangle(Pens.SaddleBrown,box); return; }
            var src=new Rectangle(index%4*384,index<8 ? 353 : 690,384,index<8 ? 318 : 324);
            g.DrawImage(art,box,src,GraphicsUnit.Pixel);
        }

        internal void DrawMap(Bitmap map,List<MapPlace> places)
        {
            Parchment(map);
            using (Graphics g=Graphics.FromImage(map))
            using (var ink=new Pen(Ink,2))
            using (var faded=new Pen(Color.FromArgb(135,Ink),1.45f))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                var rng=new Random(155);
                var icons=new List<int>();
                foreach (var pair in World.S.Pieces)
                {
                    int p=pair.Key;
                    if (DiveWorld.Z(p)!=3) continue;
                    string kind=pair.Value;
                    Point c=MapPoint(p);
                    int hash=DiveWorld.Scatter(p,21,44);
                    if (World.RockEdge(p))
                    {
                        int x=c.X-MapX/2,y=c.Y+MapY/2;
                        Box(g,Color.FromArgb(45,Ink),x,y-MapY,MapX,MapY);
                        if (!World.RockEdge(p+100))
                        {
                            g.DrawLine(ink,x,y,x+MapX,y);
                            for (int j=2;j<MapX;j+=6)
                                g.DrawLine(faded,x+j,y,x+j+4,y-6-(hash>>j)%6);
                        }
                        if (!World.RockEdge(p-1)) g.DrawLine(faded,x,y-MapY,x,y);
                        if (!World.RockEdge(p+1)) g.DrawLine(faded,x+MapX,y-MapY,x+MapX,y);
                    }
                    else if (kind=="canopy" || DiveWorld.Tree(kind))
                    {
                        if (kind=="canopy" && hash%3!=0) continue;
                        int count=kind=="canopy" ? 1 : DiveWorld.Y(p)<31 ? 1 : 3;
                        for (int j=0;j<count;j++)
                        {
                            int x=c.X+(j==0 ? 0 : j==1 ? -14 : 13), y=c.Y+8+(j==0 ? 0 : 5);
                            if (x<18 || y<36 || x>map.Width-18 || y>map.Height-14) continue;
                            SketchTree(g,kind=="canopy" ? faded : ink,x,y,18+hash%9-j*3,
                                kind=="canopy" || DiveWorld.Forest(DiveWorld.X(p),DiveWorld.Y(p))==2);
                        }
                    }
                    else if (DiveWorld.CropTile(kind))
                    {
                        for(int j=-6;j<=6;j+=6) g.DrawLine(faded,c.X+j-3,c.Y+5,c.X+j+3,c.Y-5);
                    }
                    else if (kind=="picket")
                    {
                        g.DrawLine(faded,c.X-10,c.Y,c.X+10,c.Y);
                        g.DrawLine(faded,c.X,c.Y-4,c.X,c.Y+4);
                    }
                    else if (kind=="well" || kind=="arbour" || kind=="mill" || kind=="cart" || kind=="mouth" ||
                        kind==DiveWorld.Greenhouse || kind==DiveWorld.TownBoard || kind=="home" ||
                        kind==DiveWorld.Cottage || Array.IndexOf(World.S.Lots,p)>=0) icons.Add(p);
                }

                using (var trail=new Pen(Color.FromArgb(112,Ink),13))
                using (var wash=new Pen(Color.FromArgb(235,203,157,91),9))
                using (var scratch=new Pen(Color.FromArgb(145,Ink),1.6f))
                {
                    wash.LineJoin=trail.LineJoin=LineJoin.Round;
                    wash.StartCap=wash.EndCap=LineCap.Round;
                    trail.StartCap=trail.EndCap=LineCap.Round;
                    scratch.DashPattern=new float[] {3,3};
                    foreach(var roads in new[] {DiveWorld.Tracks,DiveWorld.Cobbles})
                        foreach(int[] road in roads)
                        {
                            Point[] path=Array.ConvertAll(road,p=>new Point(DiveWorld.X(p)*MapX,DiveWorld.Y(p)*MapY));
                            var marks=new List<Point>();
                            marks.Add(path[0]);
                            for(int i=1;i<path.Length;i++)
                            {
                                Point a=path[i-1],b=path[i];
                                int n=Math.Max(Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y))/14;
                                for(int j=1;j<n;j++)
                                    marks.Add(new Point(a.X+(b.X-a.X)*j/n+rng.Next(-1,2),a.Y+(b.Y-a.Y)*j/n+rng.Next(-1,2)));
                                marks.Add(b);
                            }
                            Point[] walk=marks.ToArray();
                            g.DrawLines(trail,walk);
                            g.DrawLines(wash,walk);
                            g.DrawLines(scratch,walk);
                        }
                }
                using (var river=new GraphicsPath())
                using (var lake=new GraphicsPath())
                {
                    var shore=new List<Point>();
                    for(int sign=-1;sign<=1;sign+=2)
                        for (int i=0;i<=map.Height;i+=4)
                        {
                            int y=sign<0 ? i : map.Height-i;
                            int x=(int)((DiveWorld.RiverX(1+y/(float)MapY)-1)*MapX);
                            shore.Add(new Point(x+sign*33+rng.Next(-2,3),y));
                        }
                    river.AddPolygon(shore.ToArray());
                    SketchWater(g,river,rng);
                    lake.AddClosedCurve(new[] {new Point(143,351),new Point(163,322),new Point(201,310),
                        new Point(231,321),new Point(260,325),new Point(272,352),new Point(249,376),
                        new Point(199,380),new Point(171,372)});
                    SketchWater(g,lake,rng);
                }
                foreach(int row in DiveWorld.Crossings)
                {
                    int x=(DiveWorld.BridgeLeft-1)*MapX,y=(row-1)*MapY;
                    Box(g,Color.BurlyWood,x,y,80,29);
                    g.DrawRectangle(ink,x,y,80,29);
                    for(int i=0;i<10;i++) g.DrawLine(faded,x+i*8,y,x+i*8+1,y+29);
                }
                int[] centres={34117,34818,33352,34848,31571,35072};
                using(var font=new Font("Georgia",21,FontStyle.Italic|FontStyle.Bold,GraphicsUnit.Pixel))
                using(var brush=new SolidBrush(Ink))
                using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                    for (int i=0;i<centres.Length;i++)
                    {
                        Point c=MapPoint(centres[i]);
                        Oval(g,Color.FromArgb(218,222,186,129),c.X-111,c.Y-20,222,40);
                        g.DrawString(i<4 ? DiveWorld.ForestNames[i] : i==4 ? "Mulberry Green" : "Mulberry Orchard",font,brush,c,format);
                    }
                foreach (var pair in World.S.Pieces)
                {
                    int p=pair.Key;
                    if (DiveWorld.Z(p)!=3 || DiveWorld.Y(p)<31 || pair.Value!="neoni-public-bench") continue;
                    Point c=MapPoint(p);
                    Size size=World.Foot(pair.Value,World.Turn(p));
                    int x=c.X+(size.Width-1)*MapX/2,y=c.Y+(size.Height-1)*MapY/2;
                    Box(g,Color.BurlyWood,x-14,y-7,28,10);
                    g.DrawRectangle(ink,x-14,y-7,28,10);
                    g.DrawLine(faded,x-14,y-2,x+14,y-2);
                    for (int j=-10;j<=10;j+=20) g.DrawLine(ink,x+j,y+3,x+j,y+9);
                    places.Add(new MapPlace {At=p,Name="Trail bench",Icon=new Rectangle(x-18,y-13,36,26)});
                }
                for (int i=0;i<DiveWorld.Docks.Length;i++)
                {
                    int p=DiveWorld.Docks[i];
                    Point c=MapPoint(p);
                    Rectangle box=new Rectangle(c.X-11,c.Y-12,42,40);
                    Box(g,Color.BurlyWood,box.X,box.Y+6,42,28);
                    g.DrawRectangle(ink,box.X,box.Y+6,42,28);
                    for (int j=1;j<7;j++) g.DrawLine(faded,box.X+j*6,box.Y+6,box.X+j*6,box.Y+34);
                    int tip=DiveWorld.CastDirection(p)>0 ? box.Right : box.X;
                    g.FillEllipse(ink.Brush,tip-3,box.Y+3,6,6);
                    g.FillEllipse(ink.Brush,tip-3,box.Y+31,6,6);
                    places.Add(new MapPlace {At=p,Name=i==1 ? "Moon carp  /  Face south + F for Tidebell Beach" : "Fishing  ·  "+String.Join(" / ",DiveWorld.FishNames[i]),Icon=box});
                }
                g.DrawRectangle(ink,7,7,map.Width-15,map.Height-15);
                g.DrawRectangle(faded,11,11,map.Width-23,map.Height-23);
                icons.Sort();
                foreach(int p in icons)
                {
                    string kind=World.Kind(p);
                    Size size=World.Foot(World.TownShape(kind,p),World.Turn(p));
                    int site=Array.IndexOf(World.S.Lots,p);
                    Point c=MapPoint(p);
                    int width=Math.Max(46,size.Width*MapX+6),height=Math.Max(40,size.Height*MapY+14);
                    var box=new Rectangle(c.X+(size.Width-1)*MapX/2-width/2,c.Y+size.Height*MapY-height-6,width,height);
                    string name=kind=="mouth" ? "Glowpool caves" : kind=="home" ? "Neoni House" :
                        kind==DiveWorld.Cottage ? DiveWorld.Areas[DiveWorld.Z(World.S.Travel[p])] :
                        kind==DiveWorld.TownBoard ? "Notice board" : kind=="well" ? "Spring well" :
                        kind=="arbour" ? "Blossom pavilion" : kind=="cart" ? "Market cart" : kind=="mill" ? "Watermill" :
                        kind==DiveWorld.Greenhouse ? "Greenhouse" : DiveWorld.Areas[7+site];
                    if (kind=="site") name+="  ·  "+World.Stage(site)+"/3";
                    int stamp=kind=="mouth" ? 8 : kind=="mill" ? 7 : kind=="cart" ? 10 :
                        kind=="arbour" || kind=="well" ? 11 : kind==DiveWorld.TownBoard ? 9 :
                        kind=="home" || site==1 ? 5 : kind==DiveWorld.Cottage || site==3 ? 4 : 6;
                    SketchStamp(g,stamp,box);
                    if (kind=="site") g.DrawLine(faded,box.Left+5,box.Bottom-4,box.Right-5,box.Bottom-4);
                    places.Add(new MapPlace {At=p,Name=name,Icon=box});
                }
            }
        }
    }

    internal sealed partial class Companion
    {
        internal sealed partial class DiveWindow
        {
            private Bitmap atlas;
            private readonly List<DiveSession.MapPlace> places=new List<DiveSession.MapPlace>();
            private Rectangle mapRect;
            private Point mapMouse;

            private void CloseMap()
            {
                if (atlas!=null) atlas.Dispose();
                atlas=null;
                places.Clear();
                Invalidate();
            }

            private void OpenMap()
            {
                ClearWalk();
                hovered=gathering=areaStart=wallStart=messageUntil=0;
                mapMouse=new Point(-1,-1);
                var bounds=DiveWorld.Bounds(3);
                atlas=new Bitmap(bounds.Width*DiveSession.MapX,bounds.Height*DiveSession.MapY);
                session.DrawMap(atlas,places);
                Invalidate();
            }

            private Point Project(Point p)
            {
                return new Point(mapRect.X+p.X*mapRect.Width/atlas.Width,mapRect.Y+p.Y*mapRect.Height/atlas.Height);
            }

            private DiveSession.MapPlace MapHover()
            {
                if (!mapRect.Contains(mapMouse)) return null;
                Point p=new Point((mapMouse.X-mapRect.Left)*atlas.Width/mapRect.Width,(mapMouse.Y-mapRect.Top)*atlas.Height/mapRect.Height);
                for(int i=places.Count-1;i>=0;i--)
                    if (places[i].Icon.Contains(p)) return places[i];
                return null;
            }

            private void MapMarker(Graphics g,int p,Color color,int offset)
            {
                if (p==0) return;
                Point anchor=DiveSession.MapPoint(p);
                foreach(var place in places)
                    if (place.At==p) anchor=new Point(place.Icon.X+place.Icon.Width/2,place.Icon.Bottom-4);
                Point v=Project(anchor);
                int x=v.X+offset,y=v.Y;
                DiveSession.Oval(g,Neon.Ground,x-9,y-9,18,18);
                DiveSession.Oval(g,Color.White,x-7,y-7,14,14);
                DiveSession.Oval(g,color,x-5,y-5,10,10);
            }

            private void PaintMap(Graphics g,int w,int h)
            {
                PanelAt(g,Neon.Ground,0,0,w,h);
                TextAt(g,"Lantern Lane",Neon.Cyan,22,6,220,38,23,false);
                TextAt(g,"M   Close",Neon.White,w-136,6,115,38,18);
                float scale=Math.Min((w-32f)/atlas.Width,(h-100f)/atlas.Height);
                int width=(int)(scale*atlas.Width),height=(int)(scale*atlas.Height);
                mapRect=new Rectangle((w-width)/2,(h-height)/2,width,height);
                PanelAt(g,Color.FromArgb(179,135,75),mapRect.Left-3,mapRect.Top-3,width+6,height+6);
                g.DrawImage(atlas,mapRect);
                int selected=journal ? lot : world.Shop;
                if (selected<0 && world.Pavilion!=0)
                {
                    MapMarker(g,world.Pavilion,Color.Gold,0);
                    TextAt(g,world.FestivalName+"   ·   "+world.MarketTime,Neon.Amber,w/2-204,6,408,38,17);
                }
                if (selected>=0)
                {
                    var shop=places.Find(place=>place.At==s.Lots[selected]);
                    if (shop!=null)
                    {
                        Point corner=Project(shop.Icon.Location);
                        Point end=Project(new Point(shop.Icon.Right,shop.Icon.Bottom));
                        var outline=new Rectangle(corner.X-3,corner.Y-3,end.X-corner.X+6,end.Y-corner.Y+6);
                        using (var edge=new Pen(Neon.Ground,5))
                        using (var highlight=new Pen(Color.Gold,2))
                        {
                            g.DrawRectangle(edge,outline);
                            g.DrawRectangle(highlight,outline);
                        }
                        int step=world.ShopStep(selected);
                        Point door=Project(DiveSession.MapPoint(step));
                        if (s.Player==step || s.Her==step) door.Y+=10;
                        TextAt(g,shop.Name,Neon.Amber,w/2-160,6,320,38,19);
                        Point[] arrow={new Point(door.X,door.Y),new Point(door.X-8,door.Y+12),new Point(door.X+8,door.Y+12)};
                        g.FillPolygon(Brushes.Gold,arrow);
                        g.DrawPolygon(Pens.Black,arrow);
                    }
                }
                bool meeting=selected<0 && (world.MarketOpen || world.Fireworks) && world.MeetingOpen;
                if (meeting)
                {
                    int spot=world.MeetingPoint(0)+1;
                    Point pin=Project(DiveSession.MapPoint(spot));
                    MapMarker(g,spot,Neon.Lit,0);
                    int pinLeft=Math.Max(4,Math.Min(w-184,pin.X-90)), topY=pin.Y<95 ? pin.Y+12 : pin.Y-44;
                    PanelAt(g,Neon.Deep,pinLeft,topY,180,30);
                    TextAt(g,DiveWorld.OutingNames[world.Meeting],Neon.Lit,pinLeft,topY,180,30,16);
                }
                int player=session.OnMap(s.Player),her=session.OnMap(s.Her);
                Point pier=Project(DiveSession.MapPoint(DiveWorld.Docks[1]));
                if (pier.Y>=50 && pier.Y<h-46 && pier.X>=0 && pier.X+158<w)
                {
                    PanelAt(g,Neon.Deep,pier.X+22,pier.Y-21,136,25);
                    TextAt(g,"Tidebell Beach",Neon.Cyan,pier.X+22,pier.Y-21,136,25,15);
                }
                MapMarker(g,player,Color.DeepSkyBlue,player==her ? -7 : 0);
                MapMarker(g,her,Color.HotPink,player==her ? 7 : 0);
                TextAt(g,"●  You",Color.DeepSkyBlue,20,h-44,76,36,17,false);
                TextAt(g,"●  "+Brain.HerName,Color.HotPink,106,h-44,190,36,17,false);
                TextAt(g,world.RegionName,Neon.White,w-244,h-44,226,36,16);
                var hover=MapHover();
                if (hover==null)
                {
                    TextAt(g,meeting ? DiveWorld.Activities[world.OutdoorActivity] : selected<0 && world.Pavilion!=0 ? "Gold   ·   Pavilion night market" : "Hover over a building or dock",Neon.SheetDim,w/2-119,h-44,238,36,16);
                    return;
                }
                Point a=Project(hover.Icon.Location),b=Project(new Point(hover.Icon.Right,hover.Icon.Bottom));
                using(var pen=new Pen(Color.Gold,2)) g.DrawRectangle(pen,a.X-2,a.Y-2,b.X-a.X+4,b.Y-a.Y+4);
                int left=Math.Max(4,Math.Min(w-236,(a.X+b.X)/2-116)),top=a.Y<90 ? b.Y+5 : a.Y-41;
                PanelAt(g,Neon.Deep,left,top,232,35);
                TextAt(g,hover.Name,Neon.Amber,left,top,232,35,18);
            }
        }
    }
}
