namespace CircuitLab
{
    internal partial class Bench
    {
        readonly Surface boardSheet=new Surface();
        readonly Panel boardBar=new Panel();
        Board board { get { return design.Pcb; } }
        string ActiveLayer { get { return (string)layers.SelectedItem??design.Layers[0]; } }
        readonly HashSet<string> hidden=new HashSet<string>();
        bool boardOpen,photo,bottom,showAir=true,showGrid=true,showChecks,boardPan,boardDragged,moveLabel;
        Point boardOrigin,here,grab,prior,downAt;
        float ratio=.1f;
        Part picked,dragging;
        CopperRoute draft,selected;
        Leg knot;
        string notice="";
        BoardCheck report;
        int issueIndex;
        Point BoardPoint(Point p)
        {
            return new Point((int)Math.Round((p.X-boardOrigin.X)/(bottom?-ratio:ratio)),(int)Math.Round((p.Y-boardOrigin.Y)/ratio));
        }
        Point Pixel(Point p) { return new Point(boardOrigin.X+(int)(p.X*(bottom?-ratio:ratio)),boardOrigin.Y+(int)(p.Y*ratio)); }
        Point Grid(Point p)
        {
            int step=board.Grid;
            return new Point(Math.Max(-100000,Math.Min(100000,(int)Math.Round(p.X/(double)step)*step)),
                Math.Max(-100000,Math.Min(100000,(int)Math.Round(p.Y/(double)step)*step)));
        }
        void SetupBoard()
        {
            workspace.Controls.AddRange(new Control[]{boardSheet,boardBar});
            boardSheet.Visible=boardBar.Visible=false;
            boardSheet.AllowDrop=true;
            boardSheet.DragEnter+=delegate(object s,DragEventArgs e){if(pending!=null)e.Effect=DragDropEffects.Copy;};
            boardSheet.DragDrop+=delegate(object s,DragEventArgs e){BoardPlace(BoardPoint(boardSheet.PointToClient(new Point(e.X,e.Y))));};
            boardSheet.Paint+=PaintBoard;boardSheet.MouseDown+=BoardDown;
            boardSheet.MouseMove+=BoardMove;boardSheet.MouseUp+=BoardUp;
            boardSheet.MouseWheel+=delegate(object s,MouseEventArgs e){
                var point=BoardPoint(e.Location);
                ratio=Math.Max(.006f,Math.Min(3,ratio*(e.Delta>0?1.2f:1/1.2f)));
                var next=Pixel(point);boardOrigin.Offset(e.X-next.X,e.Y-next.Y);boardSheet.Invalidate();
            };
            boardSheet.Resize+=delegate { if(boardOpen)FitBoard(); };
            InitTools();
        }
        void ArrangeBoard(int w,int h)
        {
            boardBar.SetBounds(0,0,workspace.ClientSize.Width,60);
            boardSheet.SetBounds(220,62,w,h-3);
            LayoutTools();
        }
        void BoardMode(bool open)
        {
            CloseTools();CommitField();timer.Stop();CancelTool();boardOpen=open;
            boardSheet.Visible=boardBar.Visible=open;sheet.Visible=dock.Visible=bar.Visible=!open;
            simple.Text=open?"Checks":"Simple";simple.ForeColor=ink.Text;complex.Text=open?"Quick tools":"Complex";complex.Enabled=open;
            tips.SetToolTip(complex,open?"Edit toolbar or add a panel":"Optional compiler package unavailable");
            ResetBoardSelection();
            if(open)
            {
                boardBar.BringToFront();boardSheet.Focus();FitBoard();
            }
            else { sheet.Focus();Fit(); }
            Catalogue();Inspect();RefreshTools();ResetSim();
        }
        void ResetBoardSelection()
        {
            picked=dragging=null;selected=null;draft=null;knot=null;showChecks=false;notice="";
            hidden.Clear();report=null;issueIndex=0;
            if(boardOpen)
            {
                bool clean=design.Save()==saved;
                design.ArrangeNew();report=new BoardCheck(design);
                if(clean)saved=design.Save();
            }
        }
        void FitBoard()
        {
            ratio=Math.Max(.001f,Math.Min((boardSheet.Width-90)/(float)board.Width,(boardSheet.Height-90)/(float)board.Height));
            boardOrigin=new Point((int)((boardSheet.Width+22+(bottom?1:-1)*board.Width*ratio)/2),
                (int)((boardSheet.Height+22-board.Height*ratio)/2));boardSheet.Invalidate();
        }
        void BoardChanged(string message="")
        {
            notice=message;issueIndex=0;report=new BoardCheck(design);
            RefreshView();RefreshTools();
        }
        void BoardStatus()
        {
            if(report==null)return;
            boardSheet.Invalidate();
            string what=notice!=""?notice:draft!=null?draft.A+"   →   "+ActiveLayer:pending!=null?pending.Name:
                design.Packages.Count()+" footprints    "+board.Routes.Count+" tracks    "+report.Air.Count+" unrouted";
            status.Text=what+"      "+report.Issues.Count+" checks flagged";
            status.ForeColor=report.Issues.Count>0||notice!=""?ink.Warn:ink.Live;
            simple.Text="Checks   "+report.Issues.Count;
            simple.ForeColor=report.Issues.Count==0?ink.Live:ink.Warn;
            string hint=report.Issues.Count==0?what:report.Issues[0].Text;
            if(tips.GetToolTip(status)!=hint)tips.SetToolTip(status,hint);
            scale.Text=ActiveLayer+"    "+Board.Mm(here.X)+", "+Board.Mm(here.Y)+" mm";
        }
        void SelectCopper()
        {
            if(draft!=null && draft.LastLayer!=ActiveLayer)
            {
                if(draft.Steps.Count>0&&draft.Steps.Last().At==here)draft.Steps.Last().Layer=ActiveLayer;
                else draft.Steps.Add(new Leg(here,ActiveLayer));
            }
            hidden.Remove(ActiveLayer);
            BoardStatus();RefreshTools();if(boardOpen&&report!=null)Inspect();
        }
        void AbortRoute()
        {
            draft=null;knot=null;boardPan=false;dragging=null;notice="";filling=false;
            if(boardOpen) { boardSheet.Cursor=Cursors.Default;BoardStatus(); }
        }
        void BeginPart(Part template)
        {
            CancelTool();pending=template;
            if(!boardOpen||template==null)return;
            CloseTools();pending=template.Copy();
            if(!tray)pending.Land.Back=photo?bottom:design.Layers.Count>1&&ActiveLayer==design.Layers.Last();
            photo=false;showChecks=false;picked=null;selected=null;RefreshTools();Inspect();
        }
        void BoardPlace(Point p)
        {
            if(pending==null||pending.Kind=="J")return;
            Remember();
            picked=design.Place(pending,design.Parts.Count%5*260,design.Parts.Count/5*340);
            picked.Land.At=Grid(p);picked.Land.Placed=true;
            selected=null;CancelTool();boardSheet.Focus();BoardChanged();Inspect();
        }
        Pad HitPad(Point p)
        {
            if(report==null)return null;
            return report.Pads.Values.Where(a=>a.Drill>0||(photo?a.Owner.Land.Back==bottom:!hidden.Contains(a.Side)))
                .Where(a=>Math.Abs(a.At.X-p.X)<=a.W/2+3/ratio&&Math.Abs(a.At.Y-p.Y)<=a.H/2+3/ratio)
                .OrderBy(a=>a.On(ActiveLayer)?0:1).ThenBy(a=>Distance(a.At,p)).FirstOrDefault();
        }
        void StartTrack(Pad pad)
        {
            if(!pad.On(ActiveLayer))layers.SelectedIndex=design.Layers.IndexOf(pad.Side);
            hidden.Remove(ActiveLayer);photo=false;showChecks=false;
            draft=board.Begin(pad.Key,ActiveLayer);selected=null;picked=null;here=pad.At;
            boardSheet.Cursor=Cursors.Cross;notice="";BoardStatus();RefreshTools();Inspect();
        }
        void EndTrack(Pad pad)
        {
            if(draft.A==pad.Key){AbortRoute();Inspect();return;}
            if(!pad.On(draft.LastLayer)) { notice="Change layer with V before this pad";BoardStatus();return; }
            var a=draft.A;var b=pad.Key;
            bool join=report.Nets[a]!=report.Nets[b];
            if(join && design.Wires.Any(w=>w.A==a||w.B==a) && design.Wires.Any(w=>w.A==b||w.B==b))
            {
                notice="Separate schematic nets · connect them in Symbols first";BoardStatus();return;
            }
            Remember();
            if(join)design.Join(a,b,"").Layer=draft.Layer;
            draft.B=b;board.Routes.Add(draft);selected=draft;
            AbortRoute();BoardChanged();Inspect();
        }
        void NextLayer()
        {
            if(design.Layers.Count<2) { notice="Add a second copper layer";BoardStatus();return; }
            layers.SelectedIndex=(layers.SelectedIndex+1)%design.Layers.Count;
        }
        void BoardDown(object sender,MouseEventArgs e)
        {
            CloseTools();boardSheet.Focus();downAt=e.Location;boardDragged=false;
            Point at=BoardPoint(e.Location);here=Grid(at);
            if(e.Button==MouseButtons.Right){CancelTool();RefreshTools();Inspect();return;}
            if(e.Button==MouseButtons.Middle){boardPan=true;prior=boardOrigin;return;}
            if(pending!=null){BoardPlace(at);return;}
            var pad=HitPad(at);
            if(filling) { if(pad!=null)SetFill(pad.Key);return; }
            if(draft!=null)
            {
                if(pad!=null)EndTrack(pad);
                else { draft.Steps.Add(new Leg(here,draft.LastLayer));notice="";BoardStatus(); }
                return;
            }
            if(pad!=null&&!photo&&!ModifierKeys.HasFlag(Keys.Shift)){StartTrack(pad);return;}
            notice="";showChecks=false;RefreshTools();
            if(selected!=null&&!photo)
            {
                knot=selected.Steps.FirstOrDefault(s=>Distance(at,s.At)<10/ratio);
                if(knot!=null)return;
            }
            picked=pad!=null?pad.Owner:design.Packages.Where(p=>p.Land.Bounds(p.Pins.Length).Contains(at))
                .OrderBy(p=>p.Land.Back==bottom?0:1).FirstOrDefault();
            moveLabel=false;
            if(picked==null)
            {
                picked=design.Packages.LastOrDefault(p=>board.Silk&&p.Land.Back==bottom&&Distance(LabelPoint(p),at)<Math.Max(120,13/ratio));
                moveLabel=picked!=null;
            }
            selected=null;
            if(picked!=null)
            {
                dragging=picked;grab=at;prior=moveLabel?new Point(picked.Land.LabelX,picked.Land.LabelY):picked.Land.At;
            }
            else
            {
                var line=report.Lines.Where(l=>!hidden.Contains(l.Layer)&&BoardCheck.Gap(at,l.A,l.B)<l.Track.Width/2+5/ratio)
                    .OrderBy(l=>l.Layer==ActiveLayer?0:1).ThenBy(l=>BoardCheck.Gap(at,l.A,l.B)).FirstOrDefault();
                if(line!=null)
                {
                    selected=line.Track;
                    if(e.Clicks>=2&&!photo)
                    {
                        Remember();
                        selected.Steps.Insert(line.LegIndex,new Leg(here,line.Layer));BoardChanged();
                    }
                }
                else { boardPan=true;prior=boardOrigin; }
            }
            Inspect();BoardStatus();
        }
        void BoardMove(object sender,MouseEventArgs e)
        {
            Point at=BoardPoint(e.Location);here=Grid(at);
            if(boardPan)
            {
                boardOrigin=new Point(prior.X+e.X-downAt.X,prior.Y+e.Y-downAt.Y);boardSheet.Invalidate();return;
            }
            if((dragging!=null||knot!=null)&&e.Button==MouseButtons.Left)
            {
                if(!boardDragged && Distance(e.Location,downAt)<4)return;
                if(!boardDragged){Remember();boardDragged=true;}
                if(knot!=null)knot.At=here;
                else
                {
                    var pos=Grid(new Point(prior.X+at.X-grab.X,prior.Y+at.Y-grab.Y));
                    if(moveLabel){dragging.Land.LabelX=pos.X;dragging.Land.LabelY=pos.Y;}
                    else dragging.Land.At=pos;
                }
                report=new BoardCheck(design,false);
            }
            var pad=HitPad(at);
            if(pad!=null&&draft!=null)here=pad.At;
            var hint=pad==null?"":pad.Key+"  ·  Pad "+pad.Number+"  ·  Shift to move";
            if(tips.GetToolTip(boardSheet)!=hint)tips.SetToolTip(boardSheet,hint);
            boardSheet.Cursor=draft!=null||pending!=null?Cursors.Cross:pad!=null?Cursors.Hand:Cursors.Default;
            if(boardDragged||draft!=null||pending!=null)BoardStatus();
            else scale.Text=ActiveLayer+"    "+Board.Mm(here.X)+", "+Board.Mm(here.Y)+" mm";
        }
        void BoardUp(object sender,MouseEventArgs e)
        {
            boardPan=false;knot=null;dragging=null;
            if(boardDragged){boardDragged=false;BoardChanged();Inspect();}
            else if(draft!=null&&e.Button==MouseButtons.Left&&Distance(downAt,e.Location)>8)
            {
                var pad=HitPad(BoardPoint(e.Location));if(pad!=null)EndTrack(pad);
            }
        }
        void BoardDelete()
        {
            if(draft!=null){AbortRoute();Inspect();return;}
            if(picked!=null){part=picked;wire=null;picked=null;DeleteSelection();BoardChanged();Inspect();}
            else if(selected!=null){Remember();board.Routes.Remove(selected);selected=null;BoardChanged();Inspect();}
        }
        void TurnBoardPart(bool flip)
        {
            var p=pending??picked;
            if(p==null)return;
            if(pending!=null)p=pending=pending.Copy();else Remember();
            if(flip)p.Land.Back=!p.Land.Back;else p.Land.Turn=(p.Land.Turn+1)%4;
            BoardChanged();Inspect();
        }
        bool BoardKey(Keys key)
        {
            if(key==Keys.Escape) { CloseTools();CancelTool();boardSheet.Focus();RefreshTools();Inspect();return true; }
            if(search.Focused||right.Controls.OfType<TextBox>().Any(t=>t.Focused))return false;
            switch(key)
            {
                case Keys.Control|Keys.Z:if(draft!=null)Retract();else History(undo,redo);break;
                case Keys.Control|Keys.Y:History(redo,undo);break;
                case Keys.Home:FitBoard();break;
                case Keys.Delete:BoardDelete();break;
                case Keys.R:TurnBoardPart(false);break;
                case Keys.F:TurnBoardPart(true);break;
                case Keys.V:NextLayer();break;
                case Keys.P:Execute("Preview");break;
                case Keys.G:Execute("Grid");break;
                case Keys.D:Execute("Check");break;
                case Keys.Back:Retract();break;
                case Keys.Space:Execute("Angle");break;
                case Keys.M:Execute("Side");break;
                default:return false;
            }
            return true;
        }
        void Retract()
        {
            if(draft==null)return;
            if(draft.Steps.Count==0)AbortRoute();
            else
            {
                draft.Steps.RemoveAt(draft.Steps.Count-1);
                layers.SelectedIndex=design.Layers.IndexOf(draft.LastLayer);
            }
            BoardStatus();Inspect();
        }
    }
}
