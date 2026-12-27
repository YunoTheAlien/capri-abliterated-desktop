namespace CircuitLab
{
    internal partial class Bench
    {
        const string DefaultBar="New Open Save Undo Redo Rotate Flip Delete Angle Via Fill Air Grid Silk Preview Side Fit Check Export";
        const string Available=DefaultBar+" Parts Copy Search";
        readonly string[] toolNames=Available.Split(' ');
        readonly string[] toolTips={
            "New   Ctrl+N","Open   Ctrl+O","Save   Ctrl+S","Undo   Ctrl+Z","Redo   Ctrl+Y",
            "Rotate   R","Flip footprint   F","Delete   Del","45° / 90°   Space","Next layer / via   V",
            "Copper fill · pick pad","Unrouted connections","Grid   G","Silkscreen","Finished board   P",
            "View other side   M","Fit board   Home","Design checks   D","Export KiCad PCB",
            "Export parts list","Save copy   Ctrl+Shift+S","Find parts   Ctrl+F"};
        sealed class Strip
        {
            public Point Location;
            public List<string> Keys=new List<string>();
            public Panel Panel;
        }
        List<Strip> strips=new List<Strip>();
        Panel customize;
        bool filling;
        string ToolsFile { get { return Path.Combine(folder,"pcb-tools.txt"); } }
        string ToolHint(string command) { return toolTips[Array.IndexOf(toolNames,command)]; }
        void InitTools()
        {
            strips.Add(new Strip{Keys=DefaultBar.Split(' ').ToList()});
            try
            {
                if(File.Exists(ToolsFile)&&new FileInfo(ToolsFile).Length<8192)
                {
                    var loaded=new List<Strip>();
                    foreach(var line in File.ReadAllLines(ToolsFile).Take(9))
                    {
                        var a=line.Split(' ');int x,y;
                        if(a.Length<2||!Int32.TryParse(a[0],out x)||!Int32.TryParse(a[1],out y))return;
                        loaded.Add(new Strip{Location=new Point(x,y),Keys=a.Skip(2).Where(toolNames.Contains).Distinct().ToList()});
                    }
                    if(loaded.Count>0)strips=loaded;
                }
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
            finally { MakeTools(); }
        }
        void SaveTools()
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllLines(ToolsFile,strips.Select(t=>t.Location.X+" "+t.Location.Y+" "+String.Join(" ",t.Keys)));
            }
            catch(Exception ex) { notice=ex.Message;BoardStatus(); }
        }
        void CloseTools()
        {
            if(customize!=null){customize.Dispose();customize=null;}
        }
        void EditTools(Strip target)
        {
            CloseTools();
            var box=customize=new Panel{BackColor=ink.Panel,Width=455,Height=454};
            workspace.Controls.Add(box);box.BringToFront();
            box.Location=new Point(workspace.ClientSize.Width-box.Width-10,62);
            int index=strips.IndexOf(target);
            LabelAt(box,new Label(),index==0?"PCB TOOLBAR":"QUICK TOOLS   "+index,16,10,190,30).Font=bold;
            var plus=TextKey(box,"+  Panel",211,8,88,()=>{
                var fresh=new Strip{Location=new Point(35+strips.Count*14,40+strips.Count*45),Keys=new List<string>{"Rotate","Flip","Via"}};
                strips.Add(fresh);MakeTools();SaveTools();EditTools(fresh);
            });
            plus.Enabled=strips.Count<9;
            TextKey(box,index==0?"Default":"Remove",305,8,86,()=>{
                if(index==0)target.Keys=DefaultBar.Split(' ').ToList();
                else {target.Panel.Dispose();strips.Remove(target);}
                CloseTools();MakeTools();SaveTools();
            });
            Key(box,0xe711,"Done",406,8,CloseTools);
            int n=0;
            foreach(string name in target.Keys.Concat(toolNames.Except(target.Keys)))
            {
                string key=name;
                int x=12+219*(n/11),y=52+36*(n++%11);
                bool include=target.Keys.Contains(key);
                Action toggle=()=>{
                    if(!target.Keys.Remove(key))target.Keys.Add(key);
                    MakeTools();SaveTools();EditTools(target);
                };
                var icon=ToolButton(box,key,x,y,toggle);
                var label=TextKey(box,ToolHint(key).Split(new[]{"  "," ·"},StringSplitOptions.None)[0],x+36,y,142,toggle);
                label.TextAlign=ContentAlignment.MiddleLeft;
                label.ForeColor=include?ink.Live:ink.Dim;
                icon.BackColor=include?ink.Rule:ink.Well;
                tips.SetToolTip(label,include?"Remove from panel":"Add to panel");
                if(include)
                {
                    var up=Key(box,0xe74a,"Move earlier · right-click to move later",x+179,y,()=>{
                        int i=target.Keys.IndexOf(key);if(i<=0)return;
                        target.Keys.RemoveAt(i);target.Keys.Insert(i-1,key);
                        MakeTools();SaveTools();EditTools(target);
                    });
                    up.MouseUp+=delegate(object s,MouseEventArgs e){
                        if(e.Button!=MouseButtons.Right)return;
                        int i=target.Keys.IndexOf(key);if(i>=target.Keys.Count-1)return;
                        target.Keys.RemoveAt(i);target.Keys.Insert(i+1,key);
                        MakeTools();SaveTools();EditTools(target);
                    };
                }
            }
        }
        void MakeTools()
        {
            while(boardBar.Controls.Count>0)boardBar.Controls[0].Dispose();
            boardBar.BackColor=ink.Panel;
            var back=TextKey(boardBar,"↙  Circuit",10,12,82,()=>BoardMode(false));
            tips.SetToolTip(back,"Schematic   B");back.ForeColor=ink.Active;
            foreach(var t in strips)
            {
                var strip=t;
                bool main=strip==strips[0];
                if(strip.Panel!=null&&!main)strip.Panel.Dispose();
                var panel=strip.Panel=main?boardBar:new Panel{BackColor=ink.Rule};
                if(!main)
                {
                    boardSheet.Controls.Add(panel);
                    int cols=Math.Max(3,Math.Min(6,strip.Keys.Count));
                    panel.Size=new Size(cols*36+8,38+(strip.Keys.Count+cols-1)/cols*36);
                    var grip=LabelAt(panel,new Label(),"⠿   "+strips.IndexOf(strip),6,0,panel.Width-48,31);
                    grip.ForeColor=ink.Active;grip.Cursor=Cursors.SizeAll;
                    Point hold=Point.Empty;
                    grip.MouseDown+=delegate(object s,MouseEventArgs e){hold=e.Location;panel.BringToFront();};
                    grip.MouseMove+=delegate(object s,MouseEventArgs e){
                        if(e.Button!=MouseButtons.Left)return;
                        strip.Location=new Point(panel.Left+e.X-hold.X,panel.Top+e.Y-hold.Y);LayoutTools();
                    };
                    grip.MouseUp+=delegate{strip.Location=panel.Location;SaveTools();};
                    Key(panel,0xe70f,"Edit quick tools",panel.Width-38,0,()=>EditTools(strip)).Height=31;
                }
                int col=main?100:Math.Max(3,Math.Min(6,strip.Keys.Count));
                for(int i=0;i<strip.Keys.Count;i++)
                {
                    string name=strip.Keys[i];
                    var b=ToolButton(panel,name,(main?102:4)+i%col*(main?38:36),main?12:33+i/col*36,()=>Execute(name));
                    b.MouseUp+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Right)EditTools(strip);};
                }
            }
            Key(boardBar,0xe70f,"Edit toolbar · add floating panels",0,12,()=>EditTools(strips[0])).Name="Customize";
            Choices(boardBar,"Boards",0,12,95,new[]{"Blue DIP","LED bank","QFP 32"},BoardExample);
            boardBar.Controls[boardBar.Controls.Count-1].Name="Samples";
            LayoutTools();RefreshTools();
        }
        void LayoutTools()
        {
            if(strips.Count==0||boardBar.Controls.Count==0)return;
            int end=boardBar.Width-151;
            foreach(Button b in boardBar.Controls)
            {
                if(b.Name=="Customize")b.Left=end+103;
                else if(b.Name=="Samples")b.Left=end;
                else if(b.Tag!=null)
                {
                    int pitch=Math.Max(35,Math.Min(38,(end-102)/strips[0].Keys.Count));
                    b.Left=102+pitch*strips[0].Keys.IndexOf((string)b.Tag);
                }
            }
            foreach(var t in strips.Skip(1))
                t.Panel.Location=new Point(Math.Max(0,Math.Min(t.Location.X,boardSheet.Width-t.Panel.Width)),
                    Math.Max(0,Math.Min(t.Location.Y,boardSheet.Height-t.Panel.Height)));
            if(customize!=null)customize.Left=workspace.ClientSize.Width-customize.Width-10;
        }
        void RefreshTools()
        {
            foreach(var t in strips)
            {
                if(t.Panel==null)return;
                if(t.Panel!=boardBar)t.Panel.BackColor=ink.Rule;
                foreach(var b in t.Panel.Controls.OfType<Button>().Where(k=>k.Tag!=null))
                {
                    var name=(string)b.Tag;
                    bool active=name=="Preview"&&photo||name=="Side"&&bottom||name=="Air"&&showAir||
                        name=="Grid"&&showGrid||name=="Check"&&showChecks||name=="Fill"&&filling||name=="Silk"&&board.Silk;
                    b.BackColor=active?ink.Rule:ink.Well;b.ForeColor=active?ink.Active:ink.Text;
                    if(name=="Delete")b.ForeColor=ink.Warn;
                    b.Invalidate();
                }
            }
        }
        Button ToolButton(Panel root,string name,int x,int y,Action action)
        {
            string hint=ToolHint(name);
            int[] codes={0xe710,0xe8e5,0xe74e,0xe7a7,0xe7a6,0,0,0xe74d,0,0,0,0,0,0,0,0,0,0,0,0,0xe78c,0xe721};
            int code=codes[Array.IndexOf(toolNames,name)];
            ToolArt icon;Button b;
            if(code!=0)b=Key(root,code,hint,x,y,action);
            else if(Enum.TryParse(name,out icon))b=ArtKey(root,icon,hint,x,y,action);
            else
            {
                b=TextKey(root,"",x,y,35,action);
                tips.SetToolTip(b,hint);b.AccessibleName=hint;
                b.Paint+=delegate(object sender,PaintEventArgs e){PaintTool(e.Graphics,name,b.ForeColor);};
            }
            b.Tag=name;return b;
        }
        void PaintTool(Graphics g,string name,Color c)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            switch(name)
            {
                case "Angle":
                    bool diag=draft!=null?draft.Diagonal:selected!=null?selected.Diagonal:board.Diagonal;
                    Line(g,ink.Warn,3,6,26,6,diag?18:8,diag?16:6,8,28,8);
                    Dot(g,ink.Active,6,26,3);Dot(g,ink.Active,28,8,3);break;
                case "Via":
                    Line(g,ink.Warn,4,5,7,16,18);Line(g,ink.Blue,4,16,18,29,18);
                    Dot(g,ink.Active,16,18,7);Dot(g,ink.Ground,16,18,3);break;
                case "Fill":
                    Box(g,ink.Warn,6,7,23,21);Line(g,ink.Well,7,5,23,12,23,24,11,30,11);
                    Line(g,ink.Active,2,5,23,12,23,24,11,30,11);break;
                case "Air":
                    Dot(g,c,7,24,4);Dot(g,c,28,9,4);
                    for(int i=1;i<5;i++)Dot(g,ink.Live,7+i*4,24-i*3,1.3f);break;
                case "Grid":
                    for(int i=9;i<30;i+=8){Line(g,c,1.5f,i,5,i,29);Line(g,c,1.5f,5,i,29,i);}break;
                case "Silk":Caption(g,"R1",bold,c,17,17);Line(g,ink.Active,2,8,26,26,26);break;
                case "Side":
                    Line(g,ink.Warn,3,6,11,28,11,23,6);Line(g,ink.Blue,3,28,23,6,23,11,28);break;
                case "Check":
                    using(var pen=new Pen(c,2))g.DrawEllipse(pen,4,4,20,20);
                    Line(g,c,3,21,21,30,30);Line(g,report!=null&&report.Issues.Any()?ink.Warn:ink.Live,2,9,14,13,18,20,10);break;
                case "Preview":case "Export":
                    Box(g,Mask,4,7,27,21);Box(g,ink.Ground,13,11,9,13);
                    for(int y=12;y<=23;y+=5){Dot(g,Metal,9,y,2);Dot(g,Metal,26,y,2);}
                    if(name=="Export")ExportArrow(g,ink.Text);
                    break;
            }
        }
        void BoardExample(string name)
        {
            if(!MayLeave())return;
            Replace(name=="Blue DIP"?Design.SmallBoard():name=="LED bank"?Design.Indicators():Design.Breakout(),null);
            photo=name!="QFP 32";bottom=false;BoardMode(true);
        }
        void Execute(string name)
        {
            CloseTools();boardSheet.Focus();
            switch(name)
            {
                case "New":NewDesign("Blank");return;
                case "Open":OpenDesign();return;
                case "Save":case "Copy":SaveDesign(name=="Copy");return;
                case "Undo":if(draft!=null)Retract();else History(undo,redo);return;
                case "Redo":History(redo,undo);return;
                case "Rotate":case "Flip":TurnBoardPart(name=="Flip");return;
                case "Delete":BoardDelete();return;
                case "Search":search.Focus();search.SelectAll();return;
                case "Via":NextLayer();return;
                case "Angle":
                    if(draft!=null)draft.Diagonal=!draft.Diagonal;
                    else if(selected!=null){Remember();selected.Diagonal=!selected.Diagonal;}
                    else {Remember();board.Diagonal=!board.Diagonal;}
                    break;
                case "Fill":
                    bool enable=!filling;CancelTool();photo=false;filling=enable;
                    if(enable)notice="Pick a pad for "+ActiveLayer+" fill";
                    break;
                case "Preview":CancelTool();photo=!photo;showChecks=false;break;
                case "Side":
                    bottom=!bottom;boardOrigin.X=boardSheet.Width+22-boardOrigin.X;
                    if(!photo)layers.SelectedIndex=design.Layers.IndexOf(Face);
                    break;
                case "Fit":FitBoard();return;
                case "Grid":showGrid=!showGrid;photo=false;break;
                case "Air":showAir=!showAir;photo=false;break;
                case "Silk":Remember();board.Silk=!board.Silk;break;
                case "Check":CancelTool();photo=false;showChecks=!showChecks;selected=null;picked=null;break;
                case "Export":ExportBoard();return;
                case "Parts":Export();return;
            }
            BoardChanged(notice);Inspect();
        }
    }
}
