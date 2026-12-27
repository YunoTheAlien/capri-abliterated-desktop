namespace CircuitLab
{
    internal partial class Bench : Form
    {
        Ink ink;
        internal Design design=Design.Example("Blink");
        internal Part part,pending,chip;
        internal Trace wire;
        internal Solver meter=new Solver();
        readonly Dictionary<string,Sketch> chips=new Dictionary<string,Sketch>();
        readonly Timer timer=new Timer{Interval=40};
        readonly ToolTip tips=new ToolTip{InitialDelay=400,ReshowDelay=100};
        readonly Font small=new Font("Segoe UI",9),bold=new Font("Segoe UI",10,FontStyle.Bold),
            glyph=new Font("Segoe MDL2 Assets",13), mono=new Font("Consolas",10);
        readonly Panel bar=new Panel(),left=new Panel(),dock=new Panel(),footer=new Panel();
        readonly InspectorPane inspector=new InspectorPane();
        Panel right { get { return inspector.Content; } }
        readonly Surface sheet=new Surface();
        readonly Surface scope=new Surface();
        readonly List<double> historyV=new List<double>(),historyI=new List<double>();
        readonly Rows library=new Rows(),layers=new Rows();
        readonly TextBox search=new TextBox();
        readonly CodeArea editor=new CodeArea(),serial=new CodeArea();
        readonly Label status=new Label(),scale=new Label(),meterText=new Label(),sketchLabel=new Label();
        readonly List<Part> stock=Part.Library();
        readonly List<string> undo=new List<string>(),redo=new List<string>();
        readonly string folder;
        string file, saved, start,problem;
        Point origin,mouse,offset,dragStart;
        Part moving;
        Trace shaping;
        int segment;
        bool pictures,valid,pan,loading,probes=true,tray,shutting;
        double tolerance;
        int ticks;
        float zoom=1;
        List<Point> bends=new List<Point>();
        Button run,stop,symbolsKey,picturesKey,probe,stockKey,trayKey,sketchKey;
        Button simple,complex;
        public Bench(Ink palette,string path)
        {
            ink=palette; folder=path;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            SetupFrame();
            Font=small;KeyPreview=true;
            workspace.Controls.AddRange(new Control[]{bar,left,inspector,sheet,dock,footer});
            bar.Height=60;bar.Dock=DockStyle.Top;
            footer.Height=32;footer.Dock=DockStyle.Bottom;
            var pcb=TextKey(bar,"PCB  ↗",12,12,82,()=>BoardMode(true));
            pcb.Font=bold;tips.SetToolTip(pcb,"Physical layout   B");
            SetupBoard();
            int x=108;
            Key(bar,0xe710,"New design   Ctrl+N",x,12,()=>NewDesign("Blank")); x+=38;
            Key(bar,0xe8e5,"Open design   Ctrl+O",x,12,OpenDesign); x+=38;
            Key(bar,0xe74e,"Save design   Ctrl+S",x,12,()=>SaveDesign(false)); x+=38;
            Key(bar,0xe78c,"Save a copy   Ctrl+Shift+S",x,12,()=>SaveDesign(true)); x+=38;
            ArtKey(bar,ToolArt.Parts,"Export parts list (CSV)",x,12,Export);x+=38;
            ArtKey(bar,ToolArt.Nets,"Export draft KiCad netlist",x,12,ExportNets);x+=48;
            Key(bar,0xe7a7,"Undo   Ctrl+Z",x,12,()=>History(undo,redo)); x+=38;
            Key(bar,0xe7a6,"Redo   Ctrl+Y",x,12,()=>History(redo,undo)); x+=48;
            ArtKey(bar,ToolArt.Rotate,"Rotate 90°   R",x,12,()=>EditPart(p=>p.Turn=(p.Turn+1)%4));x+=38;
            ArtKey(bar,ToolArt.Flip,"Flip   F",x,12,()=>EditPart(p=>p.Flip=!p.Flip));x+=38;
            Key(bar,0xe74d,"Delete selection   Del",x,12,DeleteSelection);x+=48;
            symbolsKey=ViewKey("Symbols",x,false);x+=36;
            picturesKey=ViewKey("Pictures",x,true);x+=45;
            probe=ArtKey(bar,ToolArt.Meter,"Live voltage and current   M",x,12,()=>{ probes=!probes; RefreshView(); });x+=38;
            ArtKey(bar,ToolArt.Fit,"Fit circuit   Home",x,12,Fit);x+=48;
            stop=ArtKey(bar,ToolArt.Stop,"Stop and reset",x,12,ResetSim);x+=38;
            Key(bar,0xe893,"Step 40 ms   F10",x,12,()=>{ timer.Stop(); Step(); });x+=38;
            run=Key(bar,0xe768,"Run / pause   F5",x,12,Run);x+=48;
            Choices(bar,"Examples",x,12,94,new[]{"Blink","ESP32","Button","Dimmer","Blue DIP","LED bank","QFP 32"},s=>{
                if(s=="Blue DIP"||s=="LED bank"||s=="QFP 32")BoardExample(s);else NewDesign(s);
            });
            stockKey=TextKey(left,"Parts",12,12,94,()=>{ tray=false; Catalogue(); });
            trayKey=TextKey(left,"My tray",111,12,94,()=>{ tray=true; Catalogue(); });
            var find=LabelAt(left,new Label(),"\ue721",14,56,30,26);find.Font=glyph;find.ForeColor=ink.Active;
            Field(left,search,45,58,159);search.AccessibleName="Find parts";tips.SetToolTip(search,"Filter by part, value or model");
            search.TextChanged+=delegate { Catalogue(); };
            library.ItemHeight=49; library.DrawItem+=DrawEntry;
            library.MouseMove+=delegate(object sender,MouseEventArgs e){
                int index=library.IndexFromPoint(e.Location);
                var entry=index<0?null:library.Items[index] as Part;
                string hint=entry==null?"":entry.Hint+(tray?"  Right-click to remove.":"");
                if(tips.GetToolTip(library)!=hint)tips.SetToolTip(library,hint);
            };
            tips.SetToolTip(trayKey,"Save a selected part with + My tray");
            left.Controls.Add(library);
            library.MouseDown+=delegate(object s,MouseEventArgs e) {
                int i=library.IndexFromPoint(e.Location);
                if(i<0)return;
                if(e.Button==MouseButtons.Right && tray)
                {
                    var entry=(Part)library.Items[i];
                    if(MessageBox.Show(this,"Remove "+entry.Name+" from My tray?","Parts",MessageBoxButtons.YesNo)==DialogResult.Yes)
                    { Remember();design.Tray.Remove(entry);Catalogue();RefreshView(); }
                    return;
                }
                BeginPart((Part)library.Items[i]);sheet.Cursor=Cursors.Cross;sheet.Invalidate();
                if(e.Button==MouseButtons.Left)library.DoDragDrop(pending,DragDropEffects.Copy);
            };
            library.KeyDown+=delegate(object s,KeyEventArgs e){ if(e.KeyCode==Keys.Enter) { BeginPart(library.SelectedItem as Part);(boardOpen?boardSheet:sheet).Focus();RefreshView(); } };
            sheet.AllowDrop=true;
            sheet.DragEnter+=delegate(object s,DragEventArgs e){ if(pending!=null)e.Effect=DragDropEffects.Copy; };
            sheet.DragDrop+=delegate(object s,DragEventArgs e){ PlaceAt(World(sheet.PointToClient(new Point(e.X,e.Y)))); };
            layers.ItemHeight=25;
            layers.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                if(e.Index<0)return;
                bool on=e.Index==layers.SelectedIndex;
                Box(e.Graphics,on?ink.Well:ink.Panel,0,e.Bounds.Y,layers.Width,25);
                string layer=(string)layers.Items[e.Index];
                Color copper=boardOpen?LayerInk(layer):e.Index==0?ink.Active:ink.Blue;
                Box(e.Graphics,boardOpen&&hidden.Contains(layer)?ink.Rule:copper,6,e.Bounds.Y+7,12,12);
                TextRenderer.DrawText(e.Graphics,layer,small,new Rectangle(23,e.Bounds.Y+4,128,20),on?ink.Active:ink.Dim,TextFormatFlags.EndEllipsis);
                int count=boardOpen?board.Routes.Count(t=>t.Uses(layer)):design.Wires.Count(w=>w.Layer==layer);
                TextRenderer.DrawText(e.Graphics,count.ToString(),small,new Point(155,e.Bounds.Y+4),ink.Dim);
            };
            left.Controls.Add(layers);
            layers.SelectedIndexChanged+=delegate { sheet.Invalidate();if(boardOpen&&!loading)SelectCopper(); };
            layers.HandleRow=delegate(int i,MouseEventArgs e) {
                if(!boardOpen||e.X>21)return false;
                string layer=(string)layers.Items[i];
                if(!hidden.Add(layer))hidden.Remove(layer);
                layers.Invalidate();boardSheet.Invalidate();return true;
            };
            tips.SetToolTip(layers,"Select layer · click colour to toggle visibility on PCB");
            Key(left,0xe710,"Add layer",10,0,()=>Layer("add"));
            Key(left,0xe70f,"Rename layer",50,0,()=>Layer("rename"));
            Key(left,0xe74a,"Move layer up",90,0,()=>Layer("up"));
            Key(left,0xe74b,"Move layer down",130,0,()=>Layer("down"));
            Key(left,0xe74d,"Remove unused layer",170,0,()=>Layer("delete"));
            var layerTitle=LabelAt(left,new Label(),"LAYERS",14,0,186,26);
            simple=TextKey(left,"Simple",12,0,94,()=>{if(boardOpen)Execute("Check");});
            complex=TextKey(left,"Complex",111,0,94,()=>{if(boardOpen)EditTools(strips[0]);}); complex.Enabled=false;
            tips.SetToolTip(complex,"Optional compiler package unavailable");
            left.Resize+=delegate {
                int y=left.Height-220;
                library.SetBounds(6,94,206,Math.Max(50,y-98));layerTitle.Top=y;
                layers.SetBounds(14,y+30,190,80);
                foreach(Button b in left.Controls.OfType<Button>().Where(b=>b.Font==glyph))b.Top=y+118;
                simple.Top=complex.Top=y+169;
            };
            LabelAt(dock,sketchLabel,"SKETCH",14,3,180,32);
            scope.Paint+=PaintScope;
            tips.SetToolTip(scope,"Last 4 s · independent scales for voltage and current");
            sketchKey=ArtKey(dock,ToolArt.Sketch,"Open .ino for this board",193,2,LoadCode);
            Key(dock,0xe74e,"Save board sketch as .ino",234,2,SaveCode);
            var serialLabel=LabelAt(dock,new Label(),"SERIAL",0,3,100,32);
            Field(dock,editor,12,40,200);Field(dock,serial,0,40,100);
            foreach(var field in new[]{editor,serial})
            {
                field.Font=mono;field.Multiline=true;field.AcceptsReturn=true;field.AcceptsTab=true;
                field.BorderStyle=BorderStyle.None;
            }
            editor.MaxLength=16000;serial.ReadOnly=true;
            editor.TextChanged+=delegate {
                if(loading||chip==null)return;
                if(chip.Code==editor.Text)return;
                Remember(); chip.Code=editor.Text; ResetSim();
            };
            dock.Resize+=delegate {
                int split=dock.Width*2/3;
                editor.Put(dock,12,40,split-20,dock.Height-52);serialLabel.Left=split+6;
                serial.Put(dock,split+6,40,dock.Width-split-18,dock.Height-52);
            };
            LabelAt(footer,status,"",16,0,750,32);
            LabelAt(footer,scale,"",0,0,220,32); scale.TextAlign=ContentAlignment.MiddleRight;
            sheet.Paint+=PaintSheet;
            sheet.MouseDown+=Press;sheet.MouseMove+=MoveTool;sheet.MouseUp+=Release;
            sheet.MouseDoubleClick+=delegate { if(part!=null&&part.Kind=="SW")ToggleSwitch(); };
            sheet.MouseWheel+=delegate(object s,MouseEventArgs e) {
                var p=World(e.Location);zoom=Math.Max(.3f,Math.Min(3,zoom*(e.Delta>0?1.15f:1/1.15f)));
                origin=new Point(e.X-(int)(p.X*zoom),e.Y-(int)(p.Y*zoom));RefreshView();
            };
            timer.Tick+=delegate { Step(); };
            workspace.Resize+=delegate { Arrange(); };
            FormClosing+=delegate(object s,FormClosingEventArgs e){ if(!shutting&&!MayLeave())e.Cancel=true; };
            FormClosed+=delegate { timer.Stop(); };
            Arrange();
            Recolour(ink);
            Bind();saved=design.Save();
            Shown+=delegate { Fit();Step();Step(); };
        }
        void Arrange()
        {
            int h=workspace.ClientSize.Height-92,w=workspace.ClientSize.Width-222-256;
            left.SetBounds(0,60,218,h);inspector.SetBounds(workspace.ClientSize.Width-254,60,254,h);
            int dh=Math.Min(234,h/3);
            sheet.SetBounds(220,62,w,h-dh-5);
            dock.SetBounds(220,60+h-dh,w,dh);
            ArrangeBoard(w,h);
            scale.Left=workspace.ClientSize.Width-236;status.Width=scale.Left-25;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { timer.Dispose(); tips.Dispose();scope.Dispose();meterText.Dispose(); }
            base.Dispose(disposing);
            if(disposing) { captionFont.Dispose();resistorArt.Dispose();glyph.Dispose();small.Dispose();bold.Dispose();mono.Dispose(); }
        }
        internal void Shutdown()
        {
            CommitField();
            if(design.Save()!=saved)
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"Recovery-"+Guid.NewGuid().ToString("N")+".circuit"),design.Save());
            }
            shutting=true;Close();
        }
        public void Recolour(Ink value)
        {
            ink=value;workspace.BackColor=ink.Rule;RefreshFrame();
            foreach(var rail in new[]{library.Bar,layers.Bar,inspector.Bar,editor.Down,editor.Across,serial.Down,serial.Across})rail.Palette=value;
            foreach(Control root in workspace.Controls)
            {
                root.BackColor=ink.Panel;root.ForeColor=ink.Text;
                var popup=root as Rows;
                if(popup!=null)popup.Bar.Palette=value;
                foreach(Control c in root.Controls)
                {
                    c.BackColor=c is Label?ink.Panel:ink.Well;c.ForeColor=ink.Text;
                }
            }
            right.BackColor=ink.Panel;
            foreach(Control c in right.Controls)
            {
                c.BackColor=c is Label?ink.Panel:ink.Well;c.ForeColor=ink.Text;
            }
            sheet.BackColor=ink.Ground;
            bar.Controls[0].ForeColor=ink.Active;
            RefreshTools();
            SetPictures(pictures);
            RefreshView(); Invalidate(true);
        }
        Label LabelAt(Control root,Label label,string text,int x,int y,int width,int height)
        {
            label.Text=text;label.TextAlign=ContentAlignment.MiddleLeft;label.AutoEllipsis=true;
            label.ForeColor=ink.Dim;label.SetBounds(x,y,width,height);root.Controls.Add(label);return label;
        }
        void Field(Control root,TextBox field,int x,int y,int w)
        {
            field.BorderStyle=BorderStyle.FixedSingle;field.Font=bold;field.BackColor=ink.Well;field.ForeColor=ink.Text;
            root.Controls.Add(field);field.SetBounds(x,y,w,26);
        }
        Button TextKey(Control root,string name,int x,int y,int width,Action click)
        {
            var b=new Button{Text=name,BackColor=ink.Well,ForeColor=ink.Text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,AccessibleName=name};
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,width,35);
            b.Click+=delegate { click(); };root.Controls.Add(b);return b;
        }
        Button Key(Control root,int code,string hint,int x,int y,Action click)
        {
            var b=TextKey(root,((char)code).ToString(),x,y,35,click);
            b.AccessibleName=hint;b.Font=glyph;tips.SetToolTip(b,hint);return b;
        }
        void DrawEntry(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0)return;
            var p=(Part)library.Items[e.Index];int y=e.Bounds.Y;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            bool active=(e.State&DrawItemState.Selected)!=0;
            Box(g,active?ink.Well:ink.Panel,0,y,library.Width,48);
            var state=g.Save();g.TranslateTransform(29,y+24);
            if(boardOpen)FootprintIcon(g,p);
            else {float k=p.Board||p.PassivePackage?.22f:.34f;g.ScaleTransform(k,k);Symbol(g,p,false,false,true);}
            g.Restore(state);
            TextRenderer.DrawText(g,p.Name,small,new Rectangle(57,y+4,132,20),active?ink.Active:ink.Text,TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,boardOpen?p.Land.Style:p.Info==""?p.Kind:p.Info,small,new Point(57,y+24),ink.Dim);
        }
        void Catalogue()
        {
            library.Items.Clear();
            string q=search.Text.Trim();
            var items=(tray?design.Tray:stock).AsEnumerable();
            if(boardOpen)items=items.Where(p=>p.Kind!="J").OrderByDescending(p=>p.PassivePackage||p.Land.Hole==0);
            foreach(var p in items)
                if((p.Name+" "+p.Info+" "+p.Kind+" "+p.Sheet+" "+p.Mpn+" "+p.Footprint+" "+p.Land.Style).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)library.Items.Add(p);
            library.SelectedIndex=-1;library.ScrollTo(0);
            stockKey.ForeColor=tray?ink.Dim:ink.Active;trayKey.ForeColor=tray?ink.Active:ink.Dim;
        }
        void Bind()
        {
            CancelTool(); part=design.Parts.FirstOrDefault(p=>p.Board)??design.Parts.FirstOrDefault();
            wire=null;chip=null;ResetBoardSelection();Catalogue();LayerList(0);Inspect();ResetSim();Fit();
            if(boardOpen){FitBoard();RefreshTools();}
        }
        void Fit()
        {
            if(design.Parts.Count==0) { zoom=1;origin=new Point(sheet.Width/2,sheet.Height/2); }
            else
            {
                var pts=design.Pins().Values.Concat(design.Wires.SelectMany(w=>w.Bends)).ToList();
                int l=pts.Min(p=>p.X),r=pts.Max(p=>p.X)+65,t=pts.Min(p=>p.Y),b=pts.Max(p=>p.Y);
                zoom=Math.Max(.1f,Math.Min(1.65f,Math.Min(sheet.Width/(float)(r-l+220),sheet.Height/(float)(b-t+134))));
                origin=new Point((int)((sheet.Width-(r+l)*zoom)/2),(int)((sheet.Height-(b+t)*zoom)/2));
            }
            RefreshView();
        }
        void ResetSim()
        {
            historyV.Clear();historyI.Clear();
            timer.Stop();chips.Clear();ticks=0;serial.Clear();meter=new Solver();problem=null;Solve(0);RefreshView();
        }
        void Run()
        {
            CommitField();
            if(timer.Enabled)timer.Stop();
            else { if(problem!=null)ResetSim();Step(); if(problem==null)timer.Start(); }
            RefreshView();
        }
        internal void Step()
        {
            try
            {
                if(problem!=null)ResetSim();
                foreach(var p in design.Parts.Where(p=>p.Board))
                    if(!chips.ContainsKey(p.Ref))chips[p.Ref]=new Sketch(p,meter,()=>meter.Solve(design,chips,0,tolerance));
                foreach(var c in chips.Values)c.Tick(40);
                ticks+=40;Solve(.04);
                if(valid && wire!=null && !meter.Floating.Contains(wire.A))
                {
                    historyV.Add(meter.Volts[wire.A]);historyI.Add(meter.Current(wire));
                    if(historyV.Count>100) { historyV.RemoveAt(0);historyI.RemoveAt(0); }
                }
            }
            catch(Exception ex) { Fail(ex); }
            RefreshView();
        }
        void Fail(Exception ex) { valid=false;timer.Stop();problem=ex.Message;chips.Clear(); }
        void Solve(double seconds)
        {
            try { meter.Solve(design,chips,seconds,tolerance); valid=true; }
            catch(Exception ex) { Fail(ex); }
        }
        void SetPictures(bool show)
        {
            pictures=show;
            symbolsKey.BackColor=pictures?ink.Well:ink.Active;
            symbolsKey.ForeColor=pictures?ink.Text:ink.Ground;
            picturesKey.BackColor=pictures?ink.Active:ink.Well;
            picturesKey.ForeColor=pictures?ink.Ground:ink.Text;
            sheet.Invalidate();
        }
        void RefreshView()
        {
            if(run==null)return;
            run.Text=timer.Enabled?"\ue769":"\ue768";run.ForeColor=ink.Live;
            probe.ForeColor=probes?ink.Active:ink.Text;
            sheet.Invalidate();layers.Invalidate();scope.Invalidate();
            string warning=problem??String.Join("   •   ",meter.Warnings);
            status.Text=(timer.Enabled?"RUN":ticks==0?"DC":"PAUSED")+"     "+(ticks/1000.0).ToString("0.00")+" s      "+(warning!=""?warning:start!=null?start+"   →":design.Parts.Count+" parts     "+design.Wires.Count+" traces");
            status.ForeColor=warning!=""?ink.Warn:ink.Live;
            if(tips.GetToolTip(status)!=status.Text)tips.SetToolTip(status,status.Text);
            scale.Text=(layers.SelectedItem??"")+"      "+(int)(zoom*100)+"%";
            string s="";
            if(valid && wire!=null && design.Wires.Contains(wire))
            {
                double a=meter.Current(wire);
                s=(meter.Floating.Contains(wire.A)?"Floating":Voltage(meter.Volts[wire.A]))+"    "+Current(a)+"\r\n"+Part.Num(a*wire.Resistance*1000)+" mV drop    "+Part.Num(a*a*wire.Resistance*1000)+" mW";
            }
            if(valid && part!=null && design.Parts.Contains(part) && part.Kind!="J")
            {
                double a;meter.Amps.TryGetValue(part.Ref,out a);
                double dv=meter.Volts[part.Key(0)]-meter.Volts[part.Key(1)];
                s=part.Board?Voltage(dv)+"    "+part.Pins.Length+" pins":Voltage(dv)+"    "+Current(a)+"\r\n"+Part.Num(Math.Abs(dv*a)*1000)+" mW";
            }
            meterText.Text=s;meterText.ForeColor=ink.Live;
            Sketch active;
            string log=chip!=null&&chips.TryGetValue(chip.Ref,out active)?active.Serial:"";
            if(serial.Text!=log) { serial.Text=log;serial.SelectionStart=log.Length;serial.ScrollToCaret();serial.UpdateBars(); }
            if(!timer.Enabled)Text="Circuit designer   /   "+(file==null?"Untitled":Path.GetFileName(file))+(design.Save()==saved?"":"  *");
            if(boardOpen)BoardStatus();
        }
        void PaintScope(object sender,PaintEventArgs e)
        {
            var g=e.Graphics;g.Clear(ink.Ground);g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int x=5;x<210;x+=25)Line(g,ink.Rule,1,x,4,x,113);
            for(int y=8;y<=108;y+=25)Line(g,ink.Rule,1,5,y,205,y);
            foreach(var data in new[]{historyV,historyI})
            {
                bool volts=data==historyV;
                var colour=volts?ink.Active:ink.Live;
                double peak=data.Count==0?0:data.Max(v=>Math.Abs(v));
                double range=Math.Max(peak,volts?.001:.000001);
                int center=volts?31:85;
                for(int i=1;i<data.Count;i++)
                    Line(g,colour,2,5+(i-1)*2,center-(int)(22*data[i-1]/range),5+i*2,center-(int)(22*data[i]/range));
                Caption(g,data.Count==0?"—":volts?Voltage(peak):Current(peak),small,colour,volts?53:158,131);
            }
        }
    }
}
