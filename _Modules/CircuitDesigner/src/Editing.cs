namespace CircuitLab
{
    internal partial class Bench
    {
        void Remember()
        {
            string state=design.Save();
            if(undo.Count==0||undo.Last()!=state)undo.Add(state);
            if(undo.Count>80)undo.RemoveAt(0);
            redo.Clear();
        }
        void History(List<string> from,List<string> to)
        {
            if(from.Count==0)return;
            var d=Design.Load(from.Last());
            to.Add(design.Save()); from.RemoveAt(from.Count-1);
            float scaleBefore=ratio;var offsetBefore=boardOrigin;string layer=ActiveLayer;
            design=d;Bind();
            if(boardOpen){ratio=scaleBefore;boardOrigin=offsetBefore;if(design.Layers.Contains(layer))layers.SelectedIndex=design.Layers.IndexOf(layer);RefreshTools();}
        }
        void CancelTool()
        {
            AbortRoute();
            start=null;pending=moving=null;pan=false;shaping=null;initial=null;bends.Clear();sheet.Cursor=Cursors.Default;sheet.Invalidate();
        }
        void EditPart(Action<Part> edit)
        {
            if(pending!=null) { pending=pending.Copy();edit(pending);return; }
            if(part==null)return;
            Remember();edit(part);Inspect();RefreshView();
        }
        void ToggleSwitch()
        {
            Remember();part.Closed=!part.Closed;Solve(0);Inspect();RefreshView();
        }
        void PlaceAt(Point pos)
        {
            if(pending==null)return;
            Remember();Point snapped=Snap(pos);
            part=design.Place(pending,snapped.X,snapped.Y);wire=null;
            CancelTool();Inspect();ResetSim();sheet.Focus();
        }
        void DeleteSelection()
        {
            if(part==null && wire==null)return;
            Remember();CancelTool();
            if(part!=null)
            {
                string prefix=part.Ref+".";
                var ends=design.Wires.Where(w=>w.A.StartsWith(prefix)||w.B.StartsWith(prefix)).ToList();
                design.Wires.RemoveAll(w=>ends.Contains(w));
                if(part.Kind=="J" && ends.Count==2)
                {
                    var a=ends[0];var b=ends[1];
                    string first=a.A.StartsWith(prefix)?a.B:a.A,last=b.A.StartsWith(prefix)?b.B:b.A;
                    if(first!=last)
                    {
                        var w=design.Join(first,last,a.Label!=""?a.Label:b.Label);
                        w.Layer=a.Layer;w.Resistance=Math.Min(1000,a.Resistance+b.Resistance);
                        w.Bends.AddRange(a.A==first?a.Bends:a.Bends.AsEnumerable().Reverse());
                        w.Bends.Add(new Point(part.X,part.Y));
                        w.Bends.AddRange(b.B==last?b.Bends:b.Bends.AsEnumerable().Reverse());
                    }
                }
                design.Pcb.Remove(part);design.Parts.Remove(part);
            }
            else design.Wires.Remove(wire);
            wire=null;part=null;Inspect();ResetSim();
        }
        string PinAt(Point pos)
        {
            return design.Pins().Where(k=>Distance(pos,k.Value)<Math.Max(12,10/zoom)).OrderBy(k=>Distance(pos,k.Value)).Select(k=>k.Key).FirstOrDefault();
        }
        Trace Hit(Point pos,out int index,out Point point)
        {
            index=-1;point=pos;
            var pins=design.Pins();int best=8;Trace choice=null;
            foreach(var w in design.Wires)
            {
                var path=Route(w,pins);
                for(int i=1;i<path.Count;i++)
                {
                    var p=Nearest(pos,path[i-1],path[i]);int distance=Distance(pos,p);
                    if(distance>=best)continue;
                    index=i;point=p;best=distance;choice=w;
                }
            }
            return choice;
        }
        internal string Split(Trace w,int index,Point pt)
        {
            var route=Route(w,design.Pins());
            var junction=design.Place(stock.First(p=>p.Kind=="J"),pt.X,pt.Y);
            string key=junction.Key(0);
            var other=design.Join(key,w.B,w.Label);other.Layer=w.Layer;
            w.B=key;
            w.Bends=route.Skip(1).Take(index-1).ToList();
            other.Bends=route.Skip(index).Take(route.Count-index-1).ToList();
            double total=0,first=0;
            for(int i=1;i<route.Count;i++)
            {
                double len=Distance(route[i-1],route[i]);
                total+=len;
                if(i<index)first+=len;
            }
            first+=Distance(route[index-1],pt);
            other.Resistance=Math.Max(.0001,w.Resistance*(1-first/Math.Max(1,total)));
            w.Resistance=Math.Max(.0001,w.Resistance-other.Resistance);
            return key;
        }
        void Connect(string pin)
        {
            if(pin==null||pin==start) { CancelTool();RefreshView();return; }
            wire=design.Join(start,pin,"");wire.Layer=(string)layers.SelectedItem;
            wire.Bends.AddRange(bends);part=null;CancelTool();Inspect();ResetSim();
        }
        void Press(object sender,MouseEventArgs e)
        {
            sheet.Focus();mouse=World(e.Location);dragStart=e.Location;
            if(e.Button==MouseButtons.Right) { CancelTool();RefreshView();return; }
            if(e.Button==MouseButtons.Middle) { pan=true;offset=new Point(origin.X-e.X,origin.Y-e.Y);return; }
            if(pending!=null) { PlaceAt(mouse);return; }
            string pin=PinAt(mouse);int i;Point atPoint;
            var hit=Hit(mouse,out i,out atPoint);
            if(start!=null)
            {
                if(pin!=null||hit!=null) { Remember(); Connect(pin??Split(hit,i,atPoint)); }
                else { bends.Add(Snap(mouse));sheet.Invalidate(); }
                return;
            }
            if(pin!=null && !(ModifierKeys.HasFlag(Keys.Shift)))
            {
                start=pin;sheet.Cursor=Cursors.Cross;RefreshView();return;
            }
            part=design.Parts.LastOrDefault(p=>Rectangle.Inflate(Body(p),5,5).Contains(mouse));
            wire=null;
            if(part!=null)
            {
                moving=part;offset=new Point(part.X-mouse.X,part.Y-mouse.Y);
            }
            else
            {
                wire=hit??labels.Where(k=>k.Value.Contains(mouse)).Select(k=>k.Key).FirstOrDefault();
                if(hit!=null) { shaping=hit;segment=i; }
                if(wire==null) { pan=true;offset=new Point(origin.X-e.X,origin.Y-e.Y); }
            }
            Inspect();RefreshView();
        }
        List<Point> initial;
        void MoveTool(object sender,MouseEventArgs e)
        {
            mouse=World(e.Location);
            if(pan) { origin=new Point(e.X+offset.X,e.Y+offset.Y);sheet.Invalidate();return; }
            if(moving!=null || shaping!=null)
            {
                if(initial==null)
                {
                    if(Distance(e.Location,dragStart)<4)return;
                    Remember();initial=shaping!=null?Route(shaping,design.Pins()):new List<Point>();
                }
                if(moving!=null)
                {
                    var p=Snap(new Point(mouse.X+offset.X,mouse.Y+offset.Y));moving.X=p.X;moving.Y=p.Y;
                }
                else
                {
                    var a=initial[segment-1];var b=initial[segment];var p=Snap(mouse);
                    if(a.X==b.X)a.X=b.X=p.X;else a.Y=b.Y=p.Y;
                    shaping.Bends=initial.Skip(1).Take(Math.Max(0,segment-2)).Concat(new[]{a,b})
                        .Concat(initial.Skip(segment+1).Take(Math.Max(0,initial.Count-segment-2))).ToList();
                }
            }
            else
            {
                string pin=PinAt(mouse);
                string hint=pin==null?"":pin+(valid&&!meter.Floating.Contains(pin)?"   "+Voltage(meter.Volts[pin]):"")+"   ·   Drag or click to wire";
                if(pin==null)
                {
                    var hovered=design.Parts.LastOrDefault(p=>Body(p).Contains(mouse));
                    if(hovered!=null)hint=hovered.Hint;
                }
                if(tips.GetToolTip(sheet)!=hint)tips.SetToolTip(sheet,hint);
                sheet.Cursor=pin!=null||start!=null||pending!=null?Cursors.Cross:Cursors.Default;
            }
            sheet.Invalidate();
        }
        void Release(object sender,MouseEventArgs e)
        {
            initial=null;moving=null;shaping=null;pan=false;
            if(start!=null&&e.Button==MouseButtons.Left&&Distance(e.Location,dragStart)>8)
            {
                var p=World(e.Location);string pin=PinAt(p);Point atPoint;int i;
                var hit=Hit(p,out i,out atPoint);
                if(pin!=null||hit!=null) { Remember();Connect(pin??Split(hit,i,atPoint)); }
            }
            RefreshView();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
            if(key==Keys.B&&!editor.Focused&&!search.Focused&&!right.Controls.OfType<TextBox>().Any(t=>t.Focused))
            { BoardMode(!boardOpen);return true; }
            if(boardOpen && BoardKey(key))return true;
            if(boardOpen && (key==Keys.F5||key==Keys.F10))return true;
            if(key==Keys.Escape) { CancelTool();sheet.Focus();RefreshView();return true; }
            if(key==Keys.F5) { Run();return true; }
            if(key==Keys.F10) { timer.Stop();Step();return true; }
            if(key==(Keys.Control|Keys.S)||key==(Keys.Control|Keys.Shift|Keys.S)) { SaveDesign((key&Keys.Shift)!=0);return true; }
            if(key==(Keys.Control|Keys.O)) { OpenDesign();return true; }
            if(key==(Keys.Control|Keys.N)) { NewDesign("Blank");return true; }
            if(!editor.Focused&&!search.Focused&&!right.Controls.OfType<TextBox>().Any(t=>t.Focused))
            {
                switch(key)
                {
                    case Keys.Control|Keys.Z: History(undo,redo);return true;
                    case Keys.Control|Keys.Y: History(redo,undo);return true;
                    case Keys.Home: Fit();return true;
                    case Keys.Delete: DeleteSelection();return true;
                    case Keys.R: EditPart(p=>p.Turn=(p.Turn+1)%4);return true;
                    case Keys.F: EditPart(p=>p.Flip=!p.Flip);return true;
                    case Keys.P: SetPictures(!pictures);return true;
                    case Keys.M: probes=!probes;RefreshView();return true;
                }
            }
            return base.ProcessCmdKey(ref msg,key);
        }
    }
}
