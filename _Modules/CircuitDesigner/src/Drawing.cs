namespace CircuitLab
{
    internal sealed class Surface : Panel
    {
        public Surface() { DoubleBuffered=true; ResizeRedraw=true; TabStop=true; }
    }
    internal partial class Bench : Form
    {
        static Point Snap(Point p) { return new Point((int)Math.Round(p.X/10.0)*10,(int)Math.Round(p.Y/10.0)*10); }
        Point World(Point p) { return new Point((int)Math.Round((p.X-origin.X)/zoom),(int)Math.Round((p.Y-origin.Y)/zoom)); }
        static Rectangle Body(Part p)
        {
            int w=p.Turn%2==0?p.Width:p.Height,h=p.Turn%2==0?p.Height:p.Width;
            return new Rectangle(p.X-w/2,p.Y-h/2,w,h);
        }
        static int Distance(Point a,Point b) { return Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y); }
        static Point Nearest(Point p,Point a,Point b)
        {
            return new Point(Math.Max(Math.Min(a.X,b.X),Math.Min(p.X,Math.Max(a.X,b.X))),
                Math.Max(Math.Min(a.Y,b.Y),Math.Min(p.Y,Math.Max(a.Y,b.Y))));
        }
        static List<Point> Elbows(Point a,IEnumerable<Point> bends,Point b)
        {
            var line=new List<Point>{a};
            foreach(var p in bends.Concat(new[]{b}))
            {
                var prev=line.Last();
                if(prev.X!=p.X && prev.Y!=p.Y)line.Add(new Point(p.X,prev.Y));
                if(prev!=p)line.Add(p);
            }
            if(line.Count==1)line.Add(b);
            return line;
        }
        List<Point> Route(Trace w, Dictionary<string,Point> pins)
        {
            Point a=pins[w.A],b=pins[w.B];
            if(w.Bends.Count>0)return Elbows(a,w.Bends,b);
            var paths=new List<List<Point>>{Elbows(a,new Point[0],b),Elbows(a,new[]{new Point(a.X,b.Y)},b)};
            foreach(int x in new[]{(a.X+b.X)/2,a.X-30,a.X+30,b.X-30,b.X+30})
                paths.Add(Elbows(a,new[]{new Point(x,a.Y),new Point(x,b.Y)},b));
            foreach(int y in new[]{(a.Y+b.Y)/2,a.Y-30,a.Y+30,b.Y-30,b.Y+30})
                paths.Add(Elbows(a,new[]{new Point(a.X,y),new Point(b.X,y)},b));
            var blocks=design.Parts.Where(p=>p.Kind!="J").Select(p=>Body(p)).ToList();
            return paths.OrderBy(path=>{
                int cost=0;
                for(int i=1;i<path.Count;i++)
                {
                    Point u=path[i-1],v=path[i];
                    cost+=Distance(u,v)+12;
                    var box=new Rectangle(Math.Min(u.X,v.X)-5,Math.Min(u.Y,v.Y)-5,Math.Abs(u.X-v.X)+10,Math.Abs(u.Y-v.Y)+10);
                    foreach(var r in blocks) if(r.IntersectsWith(box))cost+=10000;
                }
                return cost;
            }).First();
        }
        static void Box(Graphics g,Color c,float x,float y,float w,float h)
        {
            using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);
        }
        static void Dot(Graphics g,Color c,float x,float y,float r)
        {
            using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);
        }
        static void Line(Graphics g,Color c,float weight,params int[] xy)
        {
            using(var pen=new Pen(c,weight){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
                for(int i=2;i<xy.Length;i+=2)g.DrawLine(pen,xy[i-2],xy[i-1],xy[i],xy[i+1]);
        }
        static void Caption(Graphics g,string s,Font f,Color c,float x,float y)
        {
            using(var brush=new SolidBrush(c))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(s,f,brush,x,y,format);
        }
        void Symbol(Graphics g,Part p,bool photo,bool lit,bool mini)
        {
            Color c=ink.Text, t=ink.Active;
            if(p.Kind=="J") { Dot(g,t,0,0,mini?11:5); return; }
            if(p.Board||p.PassivePackage)
            {
                int h=mini?52:p.Height/2;
                Box(g,photo?Color.Teal:ink.Panel,-80,-h,160,h*2);
                using(var pen=new Pen(t,2))g.DrawRectangle(pen,-80,-h,160,2*h);
                if(photo||mini)
                {
                    Box(g,ink.Dim,-25,-h+5,50,25);
                    Box(g,ink.Ground,-24,-20,48,42);
                    for(int i=-16;i<=16;i+=8) foreach(int sign in new[]{-1,1})Box(g,ink.Dim,sign*26-3,i,6,3);
                    Dot(g,lit?ink.Live:ink.Dim,28,35,4);
                }
                if(!mini)
                {
                    Caption(g,p.PassivePackage?p.Kind:p.Kind=="Uno"?"UNO":"ESP32",bold,ink.Text,0,photo&&p.Board?60:-8);
                    Caption(g,p.Info,small,ink.Dim,0,photo?80:12);
                }
                for(int i=0;i<p.Pins.Length;i++)
                {
                    Point pt=p.Local(i);
                    if(mini)pt.Y=(i%5-2)*20;
                    int side=Math.Sign(pt.X);
                    Line(g,t,mini?7:2,side*80,pt.Y,side*100,pt.Y);
                    if(!mini && !p.Flip)Caption(g,p.Pins[i],small,ink.Text,side*60,pt.Y);
                }
                return;
            }
            Line(g,c,3,-60,0,-24,0);Line(g,c,3,24,0,60,0);
            switch(p.Kind)
            {
                case "Pot":case "R":
                    if(photo && p.Kind=="R" && p.Value==330 && p.Tol==5)
                    {
                        g.DrawImage(resistorArt,-38,-13,76,26);
                    }
                    else if(photo)
                    {
                        Box(g,Color.BurlyWood,-28,-10,56,20);
                        if(p.Kind=="R") Bands(g,p);
                        else { Dot(g,ink.Blue,0,0,17); Line(g,c,3,-7,7,7,-7); }
                    }
                    else Line(g,c,3,-24,0,-20,-10,-12,10,-4,-10,4,10,12,-10,20,10,24,0);
                    if(p.Kind=="Pot") { Line(g,t,2,0,40,0,12);Line(g,t,2,-6,18,0,12,6,18); }
                    break;
                case "SW":
                    Dot(g,c,-24,0,4); Dot(g,c,24,0,4);
                    Line(g,t,3,-24,0,24,p.Closed?0:-19);
                    if(photo) Box(g,t,-12,-23,24,8);
                    break;
                case "C":
                    Line(g,c,3,-24,0,-6,0); Line(g,c,3,6,0,24,0);
                    if(photo) { Box(g,ink.Blue,-17,-18,34,36);Box(g,ink.Dim,10,-18,5,36); }
                    else { Line(g,t,4,-6,-17,-6,17); Line(g,t,4,6,-17,6,17); }
                    break;
                case "V":
                    using(var pen=new Pen(c,3))g.DrawEllipse(pen,-24,-24,48,48);
                    Line(g,t,3,-16,0,-4,0);Line(g,t,3,-10,-6,-10,6);Line(g,c,3,6,0,16,0);
                    break;
                default:
                    var hue=p.Name.StartsWith("Blue")?Color.DeepSkyBlue:p.Name.StartsWith("Green")?Color.LimeGreen:Color.Tomato;
                    if(lit) for(int r=38;r>14;r-=4)Dot(g,Color.FromArgb(26,hue),0,0,r);
                    Line(g,c,3,-24,0,-14,0);Line(g,c,3,14,0,24,0);
                    if(photo&&p.Kind=="LED")
                    {
                        Dot(g,lit?hue:Color.FromArgb(155,hue),0,0,18);
                        Dot(g,Color.White,-6,-7,4); Line(g,c,3,16,-14,16,14);
                    }
                    else if(photo) { Box(g,ink.Rule,-24,-9,48,18);Box(g,c,13,-9,5,18); }
                    else
                    {
                        using(var fill=new SolidBrush(lit?hue:c))g.FillPolygon(fill,new[]{new Point(-14,-15),new Point(14,0),new Point(-14,15)});
                        Line(g,c,3,14,-16,14,16);
                        if(p.Kind=="LED")foreach(int x in new[]{-6,6})Line(g,lit?hue:t,2,x,-15,x+9,-24,x+9,-18);
                    }
                    break;
            }
        }
        static void Bands(Graphics g,Part p)
        {
            var colors=new[]{Color.Black,Color.SaddleBrown,Color.Red,Color.DarkOrange,Color.Yellow,Color.Green,Color.Blue,Color.Violet,Color.Gray,Color.White};
            int exp=(int)Math.Floor(Math.Log10(p.Value))-1;
            double scaled=p.Value/Math.Pow(10,exp);
            int digits=(int)Math.Round(scaled);
            if(exp< -2 || exp>9 || digits>99 || Math.Abs(scaled-digits)>1e-6)return;
            Color tolerance=p.Tol==5?Color.Gold:p.Tol==10?Color.Silver:p.Tol==1?colors[1]:p.Tol==2?colors[2]:Color.Transparent;
            if(tolerance==Color.Transparent && p.Tol!=20)return;
            Box(g,colors[digits/10],-21,-10,5,20);
            Box(g,colors[digits%10],-12,-10,5,20);
            Box(g,exp<0?(exp==-1?Color.Gold:Color.Silver):colors[exp],-2,-10,5,20);
            Box(g,tolerance,18,-10,5,20);
        }
        static string Voltage(double n) { return n.ToString("0.###",CultureInfo.InvariantCulture)+" V"; }
        static string Current(double n) { return (n*1000).ToString("0.###",CultureInfo.InvariantCulture)+" mA"; }
        readonly Dictionary<Trace,Rectangle> labels=new Dictionary<Trace,Rectangle>();
        void PaintSheet(object sender,PaintEventArgs e)
        {
            Graphics g=e.Graphics; g.Clear(ink.Ground); g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(origin.X,origin.Y); g.ScaleTransform(zoom,zoom);
            Point lo=World(Point.Empty),hi=World(new Point(sheet.Width,sheet.Height));
            int gap=zoom<.6?40:20;
            using(var brush=new SolidBrush(ink.Rule))
                for(int x=lo.X/gap*gap;x<hi.X;x+=gap)for(int y=lo.Y/gap*gap;y<hi.Y;y+=gap)g.FillEllipse(brush,x-1,y-1,2,2);
            var pins=design.Pins();
            labels.Clear();
            var paths=new Dictionary<Trace,List<Point>>();
            foreach(var w in design.Wires)
            {
                var path=Route(w,pins); paths.Add(w,path);
                double amps=valid?meter.Current(w):0;
                Color c=w==wire?ink.Warn:Math.Abs(amps)>.000001?ink.Live:w.Layer==design.Layers[0]?ink.Active:ink.Blue;
                using(var pen=new Pen(c,w==wire?3.5f:2){LineJoin=LineJoin.Round})g.DrawLines(pen,path.ToArray());
                if(Math.Abs(amps)>.000001)
                {
                    using(var pen=new Pen(ink.Text,2){DashPattern=new float[]{1,12},DashCap=DashCap.Round,DashOffset=-(ticks%13000)/80f*Math.Sign(amps)})
                        g.DrawLines(pen,path.ToArray());
                }
            }
            if(start!=null && pins.ContainsKey(start))
                using(var pen=new Pen(ink.Warn,2){DashStyle=DashStyle.Dash})g.DrawLines(pen,Elbows(pins[start],bends,mouse).ToArray());
            foreach(var p in design.Parts)
            {
                var box=Body(p);
                if(p==part)
                {
                    box.Inflate(9,9);
                    Box(g,Color.FromArgb(23,ink.Active),box.X,box.Y,box.Width,box.Height);
                    using(var pen=new Pen(ink.Active,1){DashStyle=DashStyle.Dash})g.DrawRectangle(pen,box);
                }
                double amps;
                bool lit=valid && meter.Amps.TryGetValue(p.Ref,out amps) && amps>.00005 && p.Kind=="LED";
                var state=g.Save();
                g.TranslateTransform(p.X,p.Y);g.RotateTransform(90*p.Turn);
                if(p.Flip)g.ScaleTransform(-1,1);
                Symbol(g,p,pictures,lit,false);
                g.Restore(state);
                if(p.Kind!="J")
                {
                    var r=Body(p);
                    string title=p.Ref+"   "+(p.Board||p.Kind=="LED"||p.Kind=="SW"?p.Name:p.Info);
                    if(p.Turn%2==1&&!p.Board)Caption(g,title,small,p==part?ink.Active:ink.Text,r.Right+65,p.Y);
                    else Caption(g,title,small,p==part?ink.Active:ink.Text,p.X,r.Top-18);
                }
                for(int i=0;i<p.Pins.Length;i++)
                {
                    Point pt=p.Pin(i);
                    if((p.Board||p.PassivePackage) && p.Flip)
                    {
                        var inner=p.Local(i);
                        inner.X=-Math.Sign(inner.X)*60;
                        for(int j=0;j<p.Turn;j++)inner=new Point(-inner.Y,inner.X);
                        Caption(g,p.Pins[i],small,ink.Text,p.X+inner.X,p.Y+inner.Y);
                    }
                    Dot(g,Distance(pt,mouse)<12?ink.Warn:ink.Active,pt.X,pt.Y,5);
                    if(p.Kind!="J")Dot(g,ink.Ground,pt.X,pt.Y,2.7f);
                }
            }
            foreach(var pair in paths)
            {
                var w=pair.Key; var path=pair.Value;
                string value=w.Label;
                if(valid && probes)
                {
                    if(value!="")value+="  ·  ";
                    value+=(meter.Floating.Contains(w.A)?"Float":Voltage(meter.Volts[w.A]))+"   "+Current(meter.Current(w));
                }
                if(value=="")continue;
                int width=(int)g.MeasureString(value,small).Width+14;
                var places=new List<Rectangle>();
                foreach(int i in Enumerable.Range(1,path.Count-1).OrderByDescending(j=>Distance(path[j-1],path[j])).Take(3))
                {
                    var a=path[i-1];var b=path[i];
                    int x=(a.X+b.X)/2,y=(a.Y+b.Y)/2;
                    foreach(int off in new[]{19,43,67,91})
                        foreach(int sign in new[]{-1,1})
                            places.Add(a.Y==b.Y?new Rectangle(x-width/2,y+sign*off-11,width,22):new Rectangle(x+(sign<0?-width-off:off),y-11,width,22));
                }
                Rectangle rect=places.OrderBy(r=>labels.Values.Count(b=>b.IntersectsWith(r))*3+design.Parts.Count(p=>{var b=Body(p); b.Inflate(18,28);return r.IntersectsWith(b);})*2+
                    paths.Values.Count(route=>Enumerable.Range(1,route.Count-1).Any(i=>r.Contains(Nearest(new Point(r.X+width/2,r.Y+11),route[i-1],route[i]))))+
                    (r.Left<lo.X||r.Top<lo.Y||r.Right>hi.X||r.Bottom>hi.Y?1:0)).First();
                var center=new Point(rect.X+width/2,rect.Y+11);
                var tie=Enumerable.Range(1,path.Count-1).Select(i=>Nearest(center,path[i-1],path[i])).OrderBy(p=>Distance(p,center)).First();
                Line(g,ink.Rule,1,tie.X,tie.Y,center.X,center.Y);
                labels[w]=rect;
                Box(g,w==wire?ink.Well:ink.Panel,rect.X,rect.Y,width,22);
                Caption(g,value,small,w==wire?ink.Warn:ink.Active,rect.X+width/2,rect.Y+11);
            }
            g.ResetTransform();
            if(pending!=null)Caption(g,pending.Name+"   +",bold,ink.Active,sheet.Width/2,20);
        }
    }
}
