namespace CircuitLab
{
    // Board coordinates are hundredths of a millimetre. Schematic pixels stay independent.
    internal sealed class Land
    {
        public Point At;
        public string Style;
        public int Turn, Pitch, Span, W,H,Hole, LabelX,LabelY;
        public bool Back,Placed;
        public Land Copy() { return (Land)MemberwiseClone(); }
        public static string Default(Part p)
        {
            if(p.Kind=="R")return "Axial";
            if(p.Kind=="U"||p.Kind=="IC")return p.Pins.Length>16?"QFP":"DIP";
            if(p.Kind=="Q")return "SIP";
            if(p.Board)return "Adapter";
            if(p.Kind=="LED"||p.Kind=="C")return "Radial";
            if(p.Kind=="D")return "Axial";
            return "Header";
        }
        public static string[] Options(Part p)
        {
            if(p.Kind=="J")return new[]{"Header"};
            if(p.Pins.Length==2)return new[]{"Axial","Radial","Header","0603","0805","1206","SMD"};
            if(p.Pins.Length%4==0)return new[]{"DIP","SOIC","QFP","Header","Adapter"};
            if(p.Pins.Length%2==0)return new[]{"DIP","SOIC","Header","Adapter"};
            return new[]{"Header","SIP","SMD"};
        }
        public void Pattern(string style)
        {
            Style=style;Pitch=254;Span=762;W=H=165;Hole=85;
            switch(style)
            {
                case "Adapter":Span=2540;Hole=100;break;
                case "Header":Hole=100;W=H=175;break;
                case "Axial":Pitch=1016;break;
                case "SOIC":Pitch=127;Span=540;W=150;H=65;Hole=0;break;
                case "QFP":Pitch=80;Span=900;W=150;H=45;Hole=0;break;
                case "0603":Pitch=160;W=90;H=95;Hole=0;break;
                case "0805":Pitch=200;W=115;H=140;Hole=0;break;
                case "1206":Pitch=300;W=130;H=180;Hole=0;break;
                case "SMD":Pitch=200;W=120;H=140;Hole=0;break;
            }
        }
        public bool Dual { get { return Style=="DIP"||Style=="SOIC"||Style=="Adapter"; } }
        public static Point Rotate(Point p,int turn)
        {
            for(int i=0;i<turn;i++)p=new Point(-p.Y,p.X);
            return p;
        }
        public Point Local(int i,int count)
        {
            if(Style=="QFP")
            {
                int side=count/4;
                return Rotate(new Point(-Span/2,(2*(i%side)-side+1)*Pitch/2),(4-i/side)%4);
            }
            if(Dual)
            {
                int row=count/2;
                return new Point(i<row?-Span/2:Span/2, (2*(i<row?i:count-i-1)-row+1)*Pitch/2);
            }
            return new Point((2*i-count+1)*Pitch/2,0);
        }
        public Point World(Point local)
        {
            if(Back)local.X=-local.X;
            var d=Rotate(local,Turn);
            return new Point(At.X+d.X,At.Y+d.Y);
        }
        public Size Body(int count)
        {
            if(Style=="QFP")return new Size(Math.Max(100,Span-W-70),Math.Max(100,Span-W-70));
            if(Dual)return new Size(Math.Max(100,Span-W-70),count/2*Pitch);
            if(Style=="Radial")return new Size(Math.Max(520,Pitch+W+50),Math.Max(520,Pitch+W+50));
            if(Style=="Axial")return new Size(Math.Max(100,Pitch-350),260);
            return new Size((count-1)*Pitch+W+65,H+75);
        }
        public Rectangle Bounds(int count)
        {
            Size size=Body(count);
            int w=Turn%2==0?size.Width:size.Height,h=Turn%2==0?size.Height:size.Width;
            return new Rectangle(At.X-w/2,At.Y-h/2,w,h);
        }
        public string Pack()
        {
            return String.Join(",",Style,At.X,At.Y,Turn,Back?1:0,Placed?1:0,Pitch,Span,W,H,Hole,LabelX,LabelY);
        }
        public static Land Read(string text,Part p)
        {
            var a=text.Split(',');
            if(a.Length!=13||!Options(p).Contains(a[0]))throw new FormatException("Unknown footprint");
            var v=a.Skip(1).Select(s=>(int)Design.Number(s,-100000,100000)).ToArray();
            if(v[2]<0||v[2]>3||v.Skip(5).Take(4).Any(n=>n<10||n>10000)||v[9]<0||v[9]>5000)
                throw new FormatException("Invalid footprint size");
            return new Land{Style=a[0],At=new Point(v[0],v[1]),Turn=v[2],Back=v[3]==1,Placed=v[4]==1,
                Pitch=v[5],Span=v[6],W=v[7],H=v[8],Hole=v[9],LabelX=v[10],LabelY=v[11]};
        }
    }

    internal sealed class Pad
    {
        public Part Owner;
        public string Key,Number,Side;
        public Point At;
        public int W,H,Drill;
        public bool Square;
        public bool On(string layer) { return Drill>0 || Side==layer; }
        public int Radius { get { return Math.Max(W,H)/2; } }
    }
    // A route starts at a pad and ends at a pad. A change of layer at a vertex is a plated via.
    internal sealed class Leg
    {
        public Point At;
        public string Layer;
        public Leg(Point at,string layer) { At=at;Layer=layer; }
    }
    internal sealed class CopperRoute
    {
        public string A,B,Layer;
        public int Width,Diameter,Bore;
        public bool Diagonal=true;
        public List<Leg> Steps=new List<Leg>();
        public string LastLayer { get { return Steps.Count==0?Layer:Steps.Last().Layer; } }
        public bool Uses(string layer) { return Layer==layer||Steps.Any(s=>s.Layer==layer); }
        public IEnumerable<Leg> Vias()
        {
            string prev=Layer;
            foreach(var step in Steps) { if(prev!=step.Layer)yield return step;prev=step.Layer; }
        }
        public IEnumerable<Stroke> Lines(Point first,Point last)
        {
            var at=first;string layer=Layer;int leg=0;
            foreach(var vertex in Steps.Concat(new[]{new Leg(last,LastLayer)}))
            {
                var next=vertex.At;
                int dx=next.X-at.X,dy=next.Y-at.Y;
                int diagonal=Math.Min(Math.Abs(dx),Math.Abs(dy));
                var mid=Diagonal?new Point(at.X+Math.Sign(dx)*diagonal,at.Y+Math.Sign(dy)*diagonal):new Point(next.X,at.Y);
                if(at!=mid)yield return new Stroke(at,mid,layer,this,leg);
                if(mid!=next)yield return new Stroke(mid,next,layer,this,leg);
                at=next;layer=vertex.Layer;leg++;
            }
        }
    }
    internal sealed class Stroke
    {
        public Point A,B;
        public string Layer;
        public CopperRoute Track;
        public int LegIndex;
        public Stroke(Point a,Point b,string layer,CopperRoute track,int leg) { A=a;B=b;Layer=layer;Track=track;LegIndex=leg; }
    }
    internal sealed class Board
    {
        public int Width=8000,Height=5000,Grid=50,TraceWidth=30,Clearance=20,Edge=30,ViaSize=85,Drill=40,MinWidth=15,MinHole=30;
        public string Mask="Blue",Finish="Gold";
        public bool Silk=true,Diagonal=true;
        public List<CopperRoute> Routes=new List<CopperRoute>();
        public Dictionary<string,string> Planes=new Dictionary<string,string>();
        public bool Uses(string layer) { return Planes.ContainsKey(layer)||Routes.Any(r=>r.Uses(layer)); }
        public void Rename(string old,string name)
        {
            if(Planes.ContainsKey(old)){Planes[name]=Planes[old];Planes.Remove(old);}
            foreach(var r in Routes)
            {
                if(r.Layer==old)r.Layer=name;
                foreach(var leg in r.Steps)if(leg.Layer==old)leg.Layer=name;
            }
        }
        public void Remove(Part part)
        {
            string prefix=part.Ref+".";
            Routes.RemoveAll(r=>r.A.StartsWith(prefix)||r.B.StartsWith(prefix));
            foreach(string l in Planes.Keys.Where(l=>Planes[l].StartsWith(prefix)).ToArray())Planes.Remove(l);
        }
        public CopperRoute Begin(string key,string layer)
        {
            return new CopperRoute{A=key,Layer=layer,Width=TraceWidth,Diameter=ViaSize,Bore=Drill,Diagonal=Diagonal};
        }
        public static string Mm(int units) { return (units/100.0).ToString("0.##",CultureInfo.InvariantCulture); }
        public static int Units(string mm,double min,double max) { return (int)Math.Round(Design.Number(mm,min,max)*100); }
    }

    internal partial class Design
    {
        public Board Pcb=new Board();
        public IEnumerable<Part> Packages { get { return Parts.Where(p=>p.Kind!="J"); } }
        public void ArrangeNew()
        {
            var used=Packages.Where(p=>p.Land.Placed).Select(p=>p.Land.Bounds(p.Pins.Length)).ToList();
            foreach(var p in Packages.Where(p=>!p.Land.Placed))
            {
                var m=p.Land;var body=m.Bounds(p.Pins.Length);
                int hw=Math.Max(body.Width/2,m.Dual?m.Span/2+m.W/2:m.Style=="Axial"?m.Pitch/2+m.W/2:0)+200;
                int hh=body.Height/2+250;
                int x=hw+100,y=hh+100;
                while(true)
                {
                    var area=new Rectangle(x-hw,y-hh,2*hw,2*hh);
                    var overlap=used.Find(r=>r.IntersectsWith(area));
                    if(overlap.IsEmpty){used.Add(area);break;}
                    x=overlap.Right+hw+50;
                    if(x+hw>Pcb.Width){x=hw+100;y+=2*hh+100;}
                }
                m.At=new Point(x,y);m.Placed=true;
            }
        }
        public Dictionary<string,Pad> BoardPads()
        {
            var result=new Dictionary<string,Pad>();
            foreach(var p in Packages)
            {
                var m=p.Land;var ids=p.Pads.Split(' ');
                for(int i=0;i<p.Pins.Length;i++)
                {
                    bool swap=(m.Turn+(m.Style=="QFP"?i/(p.Pins.Length/4):0))%2==1;
                    var pad=new Pad{Owner=p,At=m.World(m.Local(i,p.Pins.Length)),Key=p.Key(i),Number=ids[i],
                        W=swap?m.H:m.W,H=swap?m.W:m.H,Drill=m.Hole,Side=m.Back?Layers.Last():Layers[0],
                        Square=m.Hole==0 || (ids[i]=="1" && m.Style!="Axial")};
                    result.Add(pad.Key,pad);
                }
            }
            return result;
        }
        public Dictionary<string,string> Groups()
        {
            var groups=Pins().Keys.ToDictionary(k=>k,k=>k);
            foreach(var w in Wires)Merge(groups,w.A,w.B);
            return groups;
        }
        public static void Merge(Dictionary<string,string> groups,string a,string b)
        {
            string x=groups[a],y=groups[b];
            if(x!=y)foreach(var k in groups.Keys.Where(k=>groups[k]==y).ToList())groups[k]=x;
        }
        void SaveBoard(StringBuilder s)
        {
            var b=Pcb;
            s.Append(Row("PCB",b.Width,b.Height,b.Grid,b.TraceWidth,b.Clearance,b.Edge,b.ViaSize,b.Drill,b.MinWidth,b.MinHole,b.Mask,b.Finish,b.Silk,b.Diagonal));
            foreach(var plane in b.Planes)s.Append(Row("Fill",plane.Key,plane.Value));
            foreach(var route in b.Routes)
            {
                s.Append(Row("Cu",route.A,route.B,route.Layer,route.Width,route.Diameter,route.Bore,route.Diagonal));
                foreach(var step in route.Steps)s.Append(Row("Pt",step.At.X,step.At.Y,step.Layer));
            }
        }
        void ReadBoard(string[] a)
        {
            var b=Pcb;
            switch(a[0])
            {
                case "PCB":
                    b.Width=(int)Number(a[1],500,50000);b.Height=(int)Number(a[2],500,50000);
                    b.Grid=(int)Number(a[3],5,1000);b.TraceWidth=(int)Number(a[4],5,1000);
                    b.Clearance=(int)Number(a[5],5,1000);b.Edge=(int)Number(a[6],5,1000);
                    b.ViaSize=(int)Number(a[7],20,2000);b.Drill=(int)Number(a[8],10,1000);
                    b.MinWidth=(int)Number(a[9],5,1000);b.MinHole=(int)Number(a[10],10,1000);
                    b.Mask=a[11];b.Finish=a[12];b.Silk=bool.Parse(a[13]);b.Diagonal=bool.Parse(a[14]);break;
                case "Fill": b.Planes.Add(a[1],a[2]);break;
                case "Cu":
                    b.Routes.Add(new CopperRoute{A=a[1],B=a[2],Layer=a[3],Width=(int)Number(a[4],5,1000),
                        Diameter=(int)Number(a[5],20,2000),Bore=(int)Number(a[6],10,1000),Diagonal=bool.Parse(a[7])});break;
                case "Pt":b.Routes.Last().Steps.Add(new Leg(new Point(Coord(a[1]),Coord(a[2])),a[3]));break;
                default:throw new FormatException("Invalid record");
            }
        }
    }
}
