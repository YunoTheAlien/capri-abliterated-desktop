namespace CircuitLab
{
    internal partial class Bench
    {
        void Pair(string a,int x,Action<int> setX,string b,int y,Action<int> setY,
            double min=.1,double max=100,double minY=.1,double maxY=100)
        {
            int startY=row;
            var one=Input(a,Board.Mm(x),v=>setX(Board.Units(v,min,max)));
            one.Width=100;right.Controls[right.Controls.Count-2].Width=102;
            row=startY;
            var two=Input(b,Board.Mm(y),v=>setY(Board.Units(v,minY,maxY)));
            two.Width=100;two.Left=126;
            var label=right.Controls[right.Controls.Count-2];label.Left=126;label.Width=102;
        }
        void SetFill(string key)
        {
            Remember();filling=false;
            if(key==null)board.Planes.Remove(ActiveLayer);else board.Planes[ActiveLayer]=key;
            picked=null;selected=null;showChecks=false;BoardChanged();Inspect();
        }
        void BoardInspector()
        {
            if(report==null)return;
            if(showChecks)
            {
                Heading("CHECKS    /    "+report.Issues.Count);
                if(!report.Issues.Any())LabelAt(right,new Label(),"No layout issues found",16,row,220,27);
                else
                {
                    TextKey(right,"‹   Previous",16,row,100,()=>FocusIssue(issueIndex-1));
                    TextKey(right,"Next   ›",126,row,100,()=>FocusIssue(issueIndex+1));row+=44;
                    var list=new Rows{ItemHeight=29,BackColor=ink.Well,ForeColor=ink.Text};
                    list.Bar.Palette=ink;list.Items.AddRange(report.Issues.Cast<object>());
                    list.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                        var item=(BoardIssue)list.Items[e.Index];
                        bool on=e.Index==list.SelectedIndex;
                        Box(e.Graphics,on?ink.Rule:ink.Well,0,e.Bounds.Top,list.Width,29);
                        TextRenderer.DrawText(e.Graphics,item.Text,small,new Rectangle(5,e.Bounds.Top+6,198,21),on?ink.Active:ink.Text,TextFormatFlags.EndEllipsis);
                    };
                    list.SetBounds(14,row,220,Math.Min(290,29*list.Items.Count));
                    right.Controls.Add(list);list.SelectedIndex=issueIndex;
                    list.SelectedIndexChanged+=delegate {if(list.SelectedIndex>=0)FocusIssue(list.SelectedIndex);};
                    row+=list.Height;
                }
                row+=41;
                TextKey(right,"Board settings",16,row,210,()=>Execute("Check"));return;
            }
            if(picked!=null)
            {
                var p=picked;var m=p.Land;
                Heading(p.Ref+"    /    "+p.Name);
                Choices(right,m.Style,16,row,102,Land.Options(p),style=>{
                    Remember();m.Pattern(style);BoardChanged();Inspect();Catalogue();
                });
                TextKey(right,m.Back?"Bottom":"Top",126,row,100,()=>TurnBoardPart(true));row+=45;
                for(int i=0;i<4;i++)
                {
                    int turn=i;
                    TextKey(right,(i*90)+"°",16+i*54,row,48,()=>{Remember();m.Turn=turn;BoardChanged();Inspect();})
                        .ForeColor=i==m.Turn?ink.Active:ink.Text;
                }
                row+=50;
                Pair("X · mm",m.At.X,v=>m.At.X=v,"Y · mm",m.At.Y,v=>m.At.Y=v,-1000,1000,-1000,1000);
                Pair("Pitch",m.Pitch,v=>m.Pitch=v,"Row span",m.Span,v=>m.Span=v);
                Pair("Pad width",m.W,v=>m.W=v,"Pad height",m.H,v=>m.H=v);
                Input("Drill · mm   (0 = surface)",Board.Mm(m.Hole),x=>m.Hole=Board.Units(x,0,50));
                Pair("Silk X offset",m.LabelX,v=>m.LabelX=v,"Silk Y offset",m.LabelY,v=>m.LabelY=v,-1000,1000,-1000,1000);
                var pads=Input("Pads · "+String.Join(" ",p.Pins),p.Pads,x=>{
                    var copy=p.Copy();copy.Pads=x;Design.CheckPads(copy);p.Pads=x;
                });
                tips.SetToolTip(pads,"Pin order   "+String.Join(" ",p.Pins));
                Input("Part name",p.Name,x=>{if(x=="")throw new FormatException("Enter a name");p.Name=x;});
                TextKey(right,"+  My tray",16,row,102,()=>{Remember();design.Tray.Add(p.Copy());tray=true;search.Clear();Catalogue();RefreshView();});
                TextKey(right,"Circuit ↗",126,row,100,()=>{part=p;wire=null;BoardMode(false);});return;
            }
            var route=draft??selected;
            if(route!=null)
            {
                Heading(draft!=null?"ROUTING":"TRACK    /    mm");
                LabelAt(right,new Label(),route.A+"    →    "+(route.B??ActiveLayer),16,row,212,28);row+=39;
                Input("Width · mm",Board.Mm(route.Width),v=>route.Width=Board.Units(v,.05,10));
                Pair("Via diameter",route.Diameter,v=>route.Diameter=v,"Drill",route.Bore,v=>route.Bore=v,.2,20,.1,10);
                TextKey(right,route.Diagonal?"45°":"90°",16,row,100,()=>Execute("Angle"));
                if(draft!=null)TextKey(right,"Via   V",126,row,100,NextLayer);
                else if(!route.Vias().Any())Choices(right,route.Layer,126,row,100,design.Layers,l=>{
                    Remember();route.Layer=l;foreach(var step in route.Steps)step.Layer=l;BoardChanged();Inspect();
                });
                row+=48;
                if(draft==null)
                {
                    var length=report.Lines.Where(s=>s.Track==route).Sum(s=>BoardCheck.Gap(s.A,s.B,s.B));
                    Heading((length/100).ToString("0.00")+" mm   ·   "+route.Vias().Count()+" vias");
                    TextKey(right,"Clear bends",16,row,100,()=>{ Remember();route.Steps.Clear();BoardChanged();Inspect(); });
                }
                else TextKey(right,"Backspace",16,row,100,Retract);
                TextKey(right,draft==null?"Rip up":"Cancel",126,row,100,BoardDelete);row+=49;
                if(draft==null)
                {
                    var trace=design.Wires.FirstOrDefault(w=>w.A==route.A&&w.B==route.B||w.A==route.B&&w.B==route.A);
                    if(trace!=null)
                    {
                        Input("Circuit label",trace.Label,x=>trace.Label=x);
                        TextKey(right,"Circuit readings ↗",16,row,210,()=>{part=null;wire=trace;BoardMode(false);});
                    }
                }
                return;
            }
            Heading(photo?"PREVIEW":"BOARD    /    mm");
            TextKey(right,bottom?"Bottom":"Top",16,row,100,()=>Execute("Side"));
            TextKey(right,photo?"Edit copper":"Preview",126,row,100,()=>Execute("Preview"));row+=44;
            Choices(right,board.Mask,16,row,100,Masks.Keys,c=>{Remember();board.Mask=c;BoardChanged();Inspect();});
            Choices(right,board.Finish,126,row,100,new[]{"Gold","Silver","Copper"},c=>{Remember();board.Finish=c;BoardChanged();Inspect();});
            row+=44;
            Pair("Width",board.Width,v=>{board.Width=v;FitBoard();},"Height",board.Height,v=>{board.Height=v;FitBoard();},5,500,5,500);
            Pair("Snap grid",board.Grid,v=>board.Grid=v,"Track width",board.TraceWidth,v=>board.TraceWidth=v,.05,10,.05,10);
            Pair("Via diameter",board.ViaSize,v=>board.ViaSize=v,"Drill",board.Drill,v=>board.Drill=v,.2,20,.1,10);
            string pad;
            bool fill=board.Planes.TryGetValue(ActiveLayer,out pad);
            Heading("FILL    /    "+ActiveLayer);
            TextKey(right,fill?pad:filling?"Pick pad…":"Pick net",16,row,134,()=>Execute("Fill"));
            TextKey(right,"Clear",157,row,69,()=>SetFill(null)).Enabled=fill;row+=52;
            Heading("RULES    /    mm");
            Pair("Clearance",board.Clearance,v=>board.Clearance=v,"Edge",board.Edge,v=>board.Edge=v,.05,10,.05,10);
            Pair("Min width",board.MinWidth,v=>board.MinWidth=v,"Min drill",board.MinHole,v=>board.MinHole=v,.05,10,.1,10);
        }
        void FocusIssue(int i)
        {
            issueIndex=(i+report.Issues.Count)%report.Issues.Count;
            var issue=report.Issues[issueIndex];
            ratio=Math.Max(.42f,ratio);var pt=Pixel(issue.At);
            boardOrigin.Offset(boardSheet.Width/2-pt.X,boardSheet.Height/2-pt.Y);
            notice=issue.Text;BoardStatus();
            var list=right.Controls.OfType<Rows>().FirstOrDefault();
            if(list!=null&&list.SelectedIndex!=issueIndex)list.SelectedIndex=issueIndex;
        }
    }
}
