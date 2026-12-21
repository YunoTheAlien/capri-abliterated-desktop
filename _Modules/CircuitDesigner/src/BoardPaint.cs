namespace CircuitLab
{
    internal partial class Bench
    {
        // Solder mask and metal are physical finishes. Editing overlays use the active theme.
        static readonly Dictionary<string,Color> Masks=new Dictionary<string,Color> {
            {"Blue",Color.FromArgb(35,86,166)},{"Green",Color.FromArgb(17,107,77)},{"Red",Color.FromArgb(154,38,45)},
            {"Black",Color.FromArgb(42,44,52)},{"Purple",Color.FromArgb(93,57,150)} };
        Color LayerInk(string layer)
        {
            int i=design.Layers.IndexOf(layer);
            if(i<=0)return Color.FromArgb(ink.Warn.R,ink.Warn.G*2/3,ink.Warn.B*2/3);
            if(i==design.Layers.Count-1)return Color.FromArgb(ink.Blue.R/2,ink.Blue.G*3/4,ink.Blue.B);
            return i%3==1?ink.Live:i%3==2?ink.Active:ink.Text;
        }
        Color Mask { get { return Masks.ContainsKey(board.Mask)?Masks[board.Mask]:Masks["Blue"]; } }
        Color Metal { get { return board.Finish=="Silver"?Color.Silver:board.Finish=="Copper"?Color.Peru:Color.FromArgb(252,199,66); } }
        string Face { get { return bottom?design.Layers.Last():design.Layers[0]; } }
        void FootprintIcon(Graphics g,Part p)
        {
            var m=p.Land;int count=p.Pins.Length;
            var sz=m.Body(count);
            float k=Math.Min(41f/Math.Max(sz.Width,m.Dual||m.Style=="QFP"?m.Span+m.W:m.Pitch+m.W),
                35f/Math.Max(sz.Height,m.Style=="QFP"?m.Span+m.W:m.H));
            g.ScaleTransform(k,k);
            using(var pen=new Pen(ink.Dim,1.25f/k))
            {
                if(m.Style=="Radial")g.DrawEllipse(pen,-sz.Width/2,-sz.Height/2,sz.Width,sz.Height);
                else g.DrawRectangle(pen,-sz.Width/2,-sz.Height/2,sz.Width,sz.Height);
            }
            for(int i=0;i<count;i++)
            {
                var pt=m.Local(i,count);
                bool flip=m.Style=="QFP"&&i/(count/4)%2==1;
                int w=flip?m.H:m.W,h=flip?m.W:m.H;
                if(m.Hole==0||i==0)Box(g,ink.Active,pt.X-w/2,pt.Y-h/2,w,h);
                else Dot(g,ink.Active,pt.X,pt.Y,w/2f);
                if(m.Hole>0)Dot(g,ink.Ground,pt.X,pt.Y,m.Hole/2f);
            }
        }
        internal static Point LabelPoint(Part p)
        {
            var m=p.Land;var box=m.Bounds(p.Pins.Length);
            int above=m.Style=="QFP"?m.Span/2+m.W/2:box.Height/2;
            if(m.Turn%2==1&&m.Dual)above=Math.Max(above,m.Span/2+m.W/2);
            if(m.Turn%2==1&&m.Style=="Axial")above=m.Pitch/2+m.W/2;
            if(m.Turn%2==1&&m.Style=="Radial")above+=80;
            return new Point(m.At.X+m.LabelX,m.At.Y-above-116+m.LabelY);
        }
        void DrawZone(Graphics g,string layer,Color col)
        {
            string key;
            if(!board.Planes.TryGetValue(layer,out key)||!report.Nets.ContainsKey(key))return;
            int inset=board.Edge;
            if(board.Width<=2*inset||board.Height<=2*inset)return;
            using(var pour=new Region(new Rectangle(inset,inset,board.Width-2*inset,board.Height-2*inset)))
            using(var brush=new SolidBrush(col))
            {
                foreach(var pad in report.Pads.Values.Where(a=>a.On(layer)&&report.Nets[a.Key]!=report.Nets[key]))
                {
                    int w=pad.W+2*board.Clearance,h=pad.H+2*board.Clearance;
                    pour.Exclude(new Rectangle(pad.At.X-w/2,pad.At.Y-h/2,w,h));
                }
                foreach(var line in report.Lines.Where(s=>s.Layer==layer&&report.Nets[s.Track.A]!=report.Nets[key]))
                using(var path=new GraphicsPath())
                using(var pen=new Pen(ink.Text,line.Track.Width+board.Clearance*2){StartCap=LineCap.Round,EndCap=LineCap.Round})
                {
                    path.AddLine(line.A,line.B);path.Widen(pen);pour.Exclude(path);
                }
                foreach(var route in board.Routes.Where(r=>report.Nets[r.A]!=report.Nets[key]))
                foreach(var via in route.Vias())
                {
                    int r=route.Diameter/2+board.Clearance;
                    pour.Exclude(new Rectangle(via.At.X-r,via.At.Y-r,r*2,r*2));
                }
                g.FillRegion(brush,pour);
            }
        }
        void DrawCopper(Graphics g,string layer,bool active)
        {
            if(!photo && hidden.Contains(layer))return;
            Color col=photo?Color.FromArgb(Mask.R/2,Mask.G/2,Mask.B/2):LayerInk(layer);
            DrawZone(g,layer,photo?Color.FromArgb(116,col):Color.FromArgb(active?120:45,col));
            foreach(var s in report.Lines.Where(v=>v.Layer==layer))
            {
                var c=s.Track==selected&&!photo?ink.Text:Color.FromArgb(active?255:228,col);
                Line(g,c,s.Track.Width,s.A.X,s.A.Y,s.B.X,s.B.Y);
            }
        }
        void DrawSilk(Graphics g,Part p,Font legend)
        {
            var m=p.Land;
            if(m.Back!=bottom||!board.Silk)return;
            Color c=photo?Color.White:ink.Active;
            var size=m.Body(p.Pins.Length);
            if(size.Width<=0||size.Height<=0)return;
            var state=g.Save();
            g.TranslateTransform(m.At.X,m.At.Y);g.RotateTransform(m.Turn*90);
            if(m.Back)g.ScaleTransform(-1,1);
            using(var pen=new Pen(c,13))
            {
                int w=size.Width/2,h=size.Height/2;
                if(m.Style=="Radial")
                {
                    g.DrawEllipse(pen,-w,-h,2*w,2*h);
                    Line(g,c,14,-w-85,-100,-w-15,-100);Line(g,c,14,-w-50,-135,-w-50,-65);
                }
                else
                {
                    if(m.Dual||m.Style=="QFP")
                    {
                        g.DrawLines(pen,new[]{new Point(-55,-h),new Point(-w,-h),new Point(-w,h),new Point(w,h),new Point(w,-h),new Point(55,-h)});
                        Dot(g,c,-w+60,-h+60,26);
                        g.DrawArc(pen,-55,-h-55,110,110,0,180);
                    }
                    else g.DrawRectangle(pen,-w,-h,w*2,h*2);
                    if(p.Kind=="D"||p.Kind=="LED")
                    {
                        int k=Math.Max(25,w-18);Line(g,c,14,k,-h,k,h);
                        if(m.Pitch-m.W>170) { Line(g,c,14,-58,-65,-58,65,55,0,-58,-65);Line(g,c,14,55,-65,55,65); }
                    }
                }
            }
            g.Restore(state);
            var label=LabelPoint(p);
            state=g.Save();g.TranslateTransform(label.X,label.Y);if(bottom)g.ScaleTransform(-1,1);
            Caption(g,p.Ref,legend,c,0,0);g.Restore(state);
        }
        void PaintBoard(object sender,PaintEventArgs e)
        {
            var g=e.Graphics;g.Clear(ink.Ground);
            if(!boardOpen||report==null)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var state=g.Save();
            g.TranslateTransform(boardOrigin.X,boardOrigin.Y);g.ScaleTransform(bottom?-ratio:ratio,ratio);
            var edge=new Rectangle(0,0,board.Width,board.Height);
            Box(g,photo?Mask:ink.Panel,0,0,edge.Width,edge.Height);
            if(!photo&&showGrid)
            {
                int gap=board.Grid;while(gap*ratio<8)gap*=2;
                var lo=BoardPoint(Point.Empty);var hi=BoardPoint(new Point(boardSheet.Width,boardSheet.Height));
                int l=Math.Min(lo.X,hi.X),r=Math.Max(lo.X,hi.X);
                using(var pen=new Pen(Color.FromArgb(100,ink.Rule),.7f/ratio))
                {
                    for(int x=l/gap*gap;x<=r;x+=gap)g.DrawLine(pen,x,lo.Y,x,hi.Y);
                    for(int y=lo.Y/gap*gap;y<=hi.Y;y+=gap)g.DrawLine(pen,l,y,r,y);
                }
            }
            if(photo)DrawCopper(g,Face,true);
            else
            {
                foreach(string layer in design.Layers.Where(l=>l!=ActiveLayer).Reverse())DrawCopper(g,layer,false);
                DrawCopper(g,ActiveLayer,true);
                using(var pen=new Pen(ink.Active,1.6f/ratio))g.DrawRectangle(pen,edge);
            }
            using(var legend=new Font("Segoe UI",photo?117:105,FontStyle.Bold,GraphicsUnit.Pixel))
                foreach(var p in design.Packages)DrawSilk(g,p,legend);
            if(!photo && showAir)
            using(var pen=new Pen(Color.FromArgb(190,ink.Live),1.3f/ratio){DashStyle=DashStyle.Dash})
                foreach(var air in report.Air)g.DrawLine(pen,air.Item1.At,air.Item2.At);
            foreach(var pad in report.Pads.Values)
            {
                if(pad.Drill==0&&(photo?pad.Side!=Face:hidden.Contains(pad.Side)))continue;
                int x=pad.At.X,y=pad.At.Y;
                Color metal=photo?Metal:pad.Drill>0?ink.Dim:LayerInk(pad.Side);
                if(!photo&&draft!=null&&report.Nets[pad.Key]==report.Nets[draft.A])metal=ink.Live;
                if(pad.Square)Box(g,metal,x-pad.W/2,y-pad.H/2,pad.W,pad.H);
                else using(var brush=new SolidBrush(metal))g.FillEllipse(brush,x-pad.W/2,y-pad.H/2,pad.W,pad.H);
                if(pad.Drill>0)Dot(g,ink.Ground,x,y,pad.Drill/2f);
            }
            foreach(var route in board.Routes)
            foreach(var via in route.Vias())
            {
                Dot(g,photo?Metal:ink.Live,via.At.X,via.At.Y,route.Diameter/2f);
                Dot(g,ink.Ground,via.At.X,via.At.Y,route.Bore/2f);
            }
            if(!photo&&selected!=null)
                foreach(var v in selected.Steps)Dot(g,ink.Active,v.At.X,v.At.Y,4/ratio);
            if(draft!=null)
            {
                foreach(var s in draft.Lines(report.Pads[draft.A].At,here))
                    Line(g,LayerInk(s.Layer),Math.Max(s.Track.Width,2/ratio),s.A.X,s.A.Y,s.B.X,s.B.Y);
                foreach(var v in draft.Vias())Dot(g,ink.Live,v.At.X,v.At.Y,draft.Diameter/2f);
            }
            if(!photo && picked!=null)
            {
                var bounds=picked.Land.Bounds(picked.Pins.Length);bounds.Inflate(45,45);
                using(var pen=new Pen(ink.Live,1.6f/ratio){DashStyle=DashStyle.Dash})g.DrawRectangle(pen,bounds);
            }
            if(!photo&&showChecks)
                using(var pen=new Pen(ink.Warn,2/ratio))
                    foreach(var issue in report.Issues){float r=11/ratio;g.DrawEllipse(pen,issue.At.X-r,issue.At.Y-r,2*r,2*r);}
            if(pending!=null)
            {
                var m=pending.Land.Copy();m.At=here;
                using(var pen=new Pen(ink.Live,1.5f/ratio))g.DrawRectangle(pen,m.Bounds(pending.Pins.Length));
                for(int i=0;i<pending.Pins.Length;i++){var pt=m.World(m.Local(i,pending.Pins.Length));Dot(g,ink.Active,pt.X,pt.Y,Math.Max(4/ratio,m.W/2));}
            }
            g.Restore(state);
            if(!photo)
            {
                Box(g,ink.Well,0,0,boardSheet.Width,22);Box(g,ink.Well,0,0,29,boardSheet.Height);
                int interval=100;while(interval*ratio<50)interval*=2;
                for(int i=0;i<=Math.Max(board.Width,board.Height);i+=interval)
                {
                    Point t=Pixel(new Point(i,i));
                    if(i<=board.Width&&t.X>31) {Caption(g,Board.Mm(i),small,ink.Dim,t.X,9);Line(g,ink.Dim,1,t.X,17,t.X,22);}
                    if(i<=board.Height&&t.Y>27)Caption(g,Board.Mm(i),small,ink.Dim,14,t.Y);
                }
                Caption(g,"mm",small,ink.Active,14,10);
            }
        }
    }
}
