namespace CircuitLab
{
    internal class BoardIssue
    {
        public Point At;
        public string Text;
        public BoardIssue(Point at,string text) { At=at;Text=text; }
    }
    internal sealed class BoardCheck
    {
        public readonly Dictionary<string,Pad> Pads;
        public readonly Dictionary<string,string> Nets;
        public readonly List<Stroke> Lines=new List<Stroke>();
        public readonly List<Tuple<Pad,Pad>> Air=new List<Tuple<Pad,Pad>>();
        public readonly List<BoardIssue> Issues=new List<BoardIssue>();
        readonly Design design;
        readonly Board board;
        public static double Gap(Point p,Point a,Point b)
        {
            double dx=b.X-a.X,dy=b.Y-a.Y;
            double t=dx==0&&dy==0?0:Math.Max(0,Math.Min(1,((p.X-a.X)*dx+(p.Y-a.Y)*dy)/(dx*dx+dy*dy)));
            double x=p.X-a.X-t*dx,y=p.Y-a.Y-t*dy;
            return Math.Sqrt(x*x+y*y);
        }
        static long Side(Point a,Point b,Point p)
        {
            return (long)(b.X-a.X)*(p.Y-a.Y)-(long)(b.Y-a.Y)*(p.X-a.X);
        }
        static double Apart(Point a,Point b,Point c,Point d)
        {
            if(Math.Sign(Side(a,b,c))*Math.Sign(Side(a,b,d))<0 && Math.Sign(Side(c,d,a))*Math.Sign(Side(c,d,b))<0)return 0;
            return Math.Min(Math.Min(Gap(a,c,d),Gap(b,c,d)),Math.Min(Gap(c,a,b),Gap(d,a,b)));
        }
        sealed class Feature
        {
            public string Name,Net,Layer;
            public Point A,B;
            public double Radius;
            public int HalfX,HalfY,Drill;
            public double Left { get { return Math.Min(A.X,B.X)-Radius-HalfX; } }
            public double Top { get { return Math.Min(A.Y,B.Y)-Radius-HalfY; } }
            public double Right { get { return Math.Max(A.X,B.X)+Radius+HalfX; } }
            public double Bottom { get { return Math.Max(A.Y,B.Y)+Radius+HalfY; } }
            public double DistanceTo(Feature other)
            {
                if(HalfX==0 && other.HalfX!=0)return other.DistanceTo(this);
                if(HalfX==0)return Apart(A,B,other.A,other.B)-Radius-other.Radius;
                if(other.HalfX!=0)
                {
                    double x=Math.Max(0,Math.Abs(A.X-other.A.X)-HalfX-other.HalfX);
                    double y=Math.Max(0,Math.Abs(A.Y-other.A.Y)-HalfY-other.HalfY);
                    return Math.Sqrt(x*x+y*y);
                }
                if(Math.Abs(A.X-other.A.X)<=HalfX&&Math.Abs(A.Y-other.A.Y)<=HalfY)return -other.Radius;
                Point tl=new Point(A.X-HalfX,A.Y-HalfY),br=new Point(A.X+HalfX,A.Y+HalfY);
                Point tr=new Point(br.X,tl.Y),bl=new Point(tl.X,br.Y);
                return Math.Min(Math.Min(Apart(tl,tr,other.A,other.B),Apart(tr,br,other.A,other.B)),
                    Math.Min(Apart(br,bl,other.A,other.B),Apart(bl,tl,other.A,other.B)))-other.Radius;
            }
        }
        readonly List<Feature> features=new List<Feature>();
        public BoardCheck(Design d,bool check=true)
        {
            design=d;board=d.Pcb;Pads=d.BoardPads();Nets=d.Groups();
            var joined=Pads.Keys.ToDictionary(k=>k,k=>k);
            foreach(var track in board.Routes)
            {
                Pad a=Pads[track.A],b=Pads[track.B];
                Lines.AddRange(track.Lines(a.At,b.At));
                if(Nets[a.Key]!=Nets[b.Key])Issue(a.At,"Different nets  "+a.Key+" / "+b.Key);
                else if(!a.On(track.Layer)||!b.On(track.LastLayer))Issue(b.At,"Wrong pad side  "+a.Key+" / "+b.Key);
                else Design.Merge(joined,a.Key,b.Key);
            }
            // Connect each physical island to the nearest remaining island on the same logical net.
            foreach(var group in Pads.Values.GroupBy(p=>Nets[p.Key]))
            {
                var all=group.ToList();
                if(all.Count<2)continue;
                var linked=new List<Pad>();var next=joined[all[0].Key];
                while(all.Count!=0)
                {
                    var batch=all.Where(p=>joined[p.Key]==next).ToArray();
                    linked.AddRange(batch);all.RemoveAll(p=>joined[p.Key]==next);
                    if(all.Count==0)break;
                    double best=Double.MaxValue;Pad from=null,to=null;
                    foreach(var a in linked)foreach(var b in all)
                    {
                        double dist=Gap(b.At,a.At,a.At);
                        if(dist<best){best=dist;from=a;to=b;}
                    }
                    Air.Add(Tuple.Create(from,to));next=joined[to.Key];
                    Issue(from.At,"Unrouted  "+from.Key+" → "+to.Key);
                }
            }
            if(check)CheckCopper();
        }
        void Issue(Point at,string text)
        {
            if(Issues.Count<500)Issues.Add(new BoardIssue(at,text));
        }
        void CheckCopper()
        {
            foreach(var p in design.Packages)
            {
                var m=p.Land;var r=m.Bounds(p.Pins.Length);
                if(m.Style=="Adapter")Issue(m.At,p.Ref+"  verify adapter pinout");
                if(!m.Placed||r.Left<0||r.Top<0||r.Right>board.Width||r.Bottom>board.Height)Issue(m.At,p.Ref+"  outside board");
                foreach(var o in design.Packages)
                    if(String.CompareOrdinal(o.Ref,p.Ref)<0 && o.Land.Back==m.Back && o.Land.Bounds(o.Pins.Length).IntersectsWith(r))
                        Issue(m.At,"Bodies overlap  "+p.Ref+" / "+o.Ref);
            }
            foreach(var pad in Pads.Values)
            {
                if(design.Layers.Count==1&&pad.Owner.Land.Back&&pad.Drill==0)Issue(pad.At,"Missing back layer  "+pad.Key);
                var f=new Feature{A=pad.At,B=pad.At,Name=pad.Key,Net=Nets[pad.Key],Layer=pad.Drill==0?pad.Side:null,Drill=pad.Drill};
                if(pad.Square||pad.W!=pad.H){f.HalfX=(pad.W+1)/2;f.HalfY=(pad.H+1)/2;}
                else f.Radius=pad.W/2.0;
                features.Add(f);
                if(pad.Drill>0)Hole(pad.At,pad.Key,pad.Drill,Math.Min(pad.W,pad.H));
            }
            if(board.Planes.Count>0&&Math.Min(board.Width,board.Height)<=2*board.Edge)Issue(Point.Empty,"No room for fill");
            foreach(var track in board.Routes)
            {
                if(track.Width<board.MinWidth)Issue(Pads[track.A].At,"Track width  "+track.A);
                foreach(var via in track.Vias())
                {
                    Hole(via.At,"Via",track.Bore,track.Diameter);
                    features.Add(new Feature{Name="Via "+track.A,Net=Nets[track.A],A=via.At,B=via.At,Radius=track.Diameter/2.0,Drill=track.Bore});
                }
            }
            foreach(var line in Lines)
                features.Add(new Feature{Name=line.Track.A+" trace",Net=Nets[line.Track.A],Layer=line.Layer,A=line.A,B=line.B,Radius=line.Track.Width/2.0});
            features.Sort((a,b)=>a.Left.CompareTo(b.Left));
            for(int i=0;i<features.Count;i++)
            {
                Feature a=features[i];
                if(a.Left<board.Edge||a.Top<board.Edge||a.Bottom>board.Height-board.Edge||a.Right>board.Width-board.Edge)Issue(a.A,"Edge clearance  "+a.Name);
                for(int j=i+1;j<features.Count;j++)
                {
                    var b=features[j];
                    if(b.Left-a.Right>=board.Clearance)break;
                    if(a.Layer!=null&&b.Layer!=null&&a.Layer!=b.Layer)continue;
                    if(a.Drill>0&&b.Drill>0&&Gap(a.A,b.A,b.A)<(a.Drill+b.Drill)/2.0+board.Clearance)
                        Issue(a.A,"Hole spacing  "+a.Name+" / "+b.Name);
                    if(a.Net==b.Net || a.Bottom+board.Clearance<=b.Top || b.Bottom+board.Clearance<=a.Top)continue;
                    double gap=a.DistanceTo(b);
                    if(gap<board.Clearance-.001)Issue(a.A,(gap<=0?"Short  ":"Clearance  ")+a.Name+" / "+b.Name);
                }
            }
        }
        void Hole(Point p,string name,int drill,int dia)
        {
            if(drill<board.MinHole)Issue(p,"Drill size  "+name);
            if(dia-drill<30)Issue(p,"Annular ring  "+name);
        }
    }
}
