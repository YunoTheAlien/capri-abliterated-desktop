namespace CircuitLab
{
    internal partial class Bench
    {
        void Warn(string message) { MessageBox.Show(this,message,"Circuit designer",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        void LayerList(int index)
        {
            layers.Items.Clear();layers.Items.AddRange(design.Layers.ToArray());layers.SelectedIndex=index;
        }
        void Layer(string action)
        {
            int i=layers.SelectedIndex;if(i<0)return;
            var list=design.Layers;string old=list[i];
            if(action=="add"||action=="rename")
            {
                using(var box=new Form{Text="Trace layer",BackColor=ink.Panel,ClientSize=new Size(310,78),StartPosition=FormStartPosition.CenterParent,
                    FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false})
                {
                    var field=new TextBox{Text=action=="add"?"Layer "+(list.Count+1):old,MaxLength=40};
                    Field(box,field,14,25,198);
                    box.AcceptButton=TextKey(box,"OK",226,20,68,()=>box.DialogResult=DialogResult.OK);
                    if(box.ShowDialog(this)!=DialogResult.OK)return;
                    string name=field.Text.Trim();
                    if(name==""||list.Contains(name))return;
                    Remember();
                    if(action=="add") { i=Math.Max(1,list.Count-1);list.Insert(i,name); }
                    else { list[i]=name;design.Pcb.Rename(old,name);foreach(var w in design.Wires.Where(w=>w.Layer==old))w.Layer=name; }
                }
            }
            else if(action=="delete")
            {
                if(list.Count==1||design.Wires.Any(w=>w.Layer==old)||board.Uses(old)) { Warn("Keep at least one layer. Move its traces and fills first.");return; }
                Remember();list.RemoveAt(i);i=Math.Min(i,list.Count-1);
            }
            else
            {
                int j=i+(action=="up"?-1:1);if(j<0||j>=list.Count)return;
                Remember();list[i]=list[j];list[j]=old;i=j;
            }
            AbortRoute();LayerList(i);if(boardOpen)BoardChanged();Inspect();RefreshView();
        }
        int row;
        void Heading(string name)
        {
            var l=LabelAt(right,new Label(),name,15,row,222,26);l.Font=bold;
            row+=34;
        }
        TextBox Input(string titleText,string value,Action<string> change)
        {
            var label=LabelAt(right,new Label(),titleText,16,row,210,20);
            var field=new TextBox{Text=value,MaxLength=180,AccessibleName=titleText};
            Field(right,field,16,row+22,210);row+=57;
            field.KeyDown+=delegate(object s,KeyEventArgs e) { if(e.KeyCode==Keys.Enter){ e.SuppressKeyPress=true;CommitField(); } };
            field.Leave+=delegate {
                if(loading || field.IsDisposed || value==field.Text.Trim())return;
                try
                {
                    Remember();change(field.Text.Trim());value=field.Text.Trim();field.Text=value;
                    if(boardOpen)BoardChanged();else ResetSim();
                    Catalogue();
                }
                catch(Exception ex) { field.Text=value; Warn(label.Text+" — "+ex.Message); }
            };
            return field;
        }
        static Uri Link(Part p)
        {
            Uri uri;
            if(p.Sheet=="" )return new Uri("https://www.digikey.com/en/products/result?keywords="+Uri.EscapeDataString(p.Mpn!=""?p.Mpn:p.Name+" "+p.Info));
            if(!Uri.TryCreate(p.Sheet,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.Host==""||uri.UserInfo!="")
                throw new FormatException("Use an HTTPS address");
            return uri;
        }
        void Inspect()
        {
            loading=true;right.SuspendLayout();
            right.Controls.Remove(meterText);right.Controls.Remove(scope);
            historyV.Clear();historyI.Clear();
            while(right.Controls.Count>0)right.Controls[0].Dispose();
            inspector.ScrollTo(0);
            row=14;
            if(boardOpen)
            {
                BoardInspector();
                right.ResumeLayout();inspector.ScrollTo(0);loading=false;
                return;
            }
            Heading(wire!=null?"TRACE":part!=null?"PART    /    "+part.Ref:"DESIGN");
            LabelAt(right,meterText,"",16,row,219,46);row+=54;
            var p=part;var w=wire;
            if(w!=null)
            {
                LabelAt(right,new Label(),w.A+"   →   "+w.B,16,row,220,22);row+=32;
                Input("Label",w.Label,x=>w.Label=x);
                Input("Trace resistance · Ω",Part.Num(w.Resistance),x=>w.Resistance=Design.Number(x,.0001,1000));
                Choices(right,w.Layer,16,row,210,design.Layers,name=>{ Remember();w.Layer=name;Inspect();RefreshView(); });
                row+=42;
                TextKey(right,"Auto route",16,row,101,()=>{ Remember();w.Bends.Clear();RefreshView(); });
                TextKey(right,"Reverse",125,row,101,()=>{ Remember();var a=w.A;w.A=w.B;w.B=a;w.Bends.Reverse();Inspect();RefreshView(); });
                row+=49;
                Heading("PEAKS    /    4 s");
                scope.SetBounds(16,row,210,148);right.Controls.Add(scope);row+=165;
            }
            if(p!=null)
            {
                Input("Part name",p.Name,x=>{ if(x=="")throw new FormatException("Enter a name");p.Name=x; });
                if(p.Unit!="" && !p.Board)
                {
                    Input((p.Kind=="D"||p.Kind=="LED"?"Forward drop":"Value")+" · "+p.Unit,Part.Num(p.Value),x=>p.Value=Design.Number(x,.000001,1e9));
                    Input("Tolerance · %",Part.Num(p.Tol),x=>p.Tol=Design.Number(x,0,100));
                }
                if(p.Kind!="J" && p.Kind!="Pot" && p.Kind!="SW" && !p.PassivePackage)
                    Input(p.Board?"GPIO limit · mA":p.Kind=="R"?"Rating · W":p.Kind=="C"?"Rating · V":"Limit · mA",Part.Num(p.Limit),x=>p.Limit=Design.Number(x,0,1e9));
                if(p.Kind=="Pot")
                {
                    var slider=new TrackBar{Minimum=0,Maximum=100,Value=(int)(100*p.Position),TickFrequency=10,Width=210,Left=16,Top=row};
                    slider.MouseDown+=delegate { Remember(); };
                    slider.ValueChanged+=delegate { p.Position=slider.Value/100.0;Solve(0);RefreshView(); };
                    right.Controls.Add(slider);row+=51;
                }
                if(p.Kind=="SW")
                {
                    TextKey(right,p.Closed?"Closed":"Open",16,row,210,ToggleSwitch);row+=45;
                }
                if(p.Kind!="J")
                {
                    var sheetUrl=Input("Datasheet · HTTPS",p.Sheet,x=>{ var copy=p.Copy();copy.Sheet=x;Link(copy);p.Sheet=x; });
                    sheetUrl.MaxLength=1024;
                    var open=TextKey(right,p.Sheet==""?"Find part ↗":"Datasheet ↗",16,row,101,()=>{
                        try
                        {
                            var link=Link(p);
                            if(MessageBox.Show(this,"Open "+link.Host+"?","Browser",MessageBoxButtons.YesNo)==DialogResult.Yes)
                                System.Diagnostics.Process.Start(link.AbsoluteUri);
                        }
                        catch(Exception ex){ Warn(ex.Message); }
                    });
                    sheetUrl.TextChanged+=delegate { open.Text=sheetUrl.Text.Trim()==""?"Find part ↗":"Datasheet ↗"; };
                    TextKey(right,"+  My tray",125,row,101,()=>{
                        Remember();design.Tray.Add(p.Copy());tray=true;search.Clear();Catalogue();RefreshView();
                    });
                    row+=53;
                }
            }
            Heading("TOLERANCE");
            foreach(int level in new[]{-1,0,1})
            {
                int pick=level;
                var key=TextKey(right,level<0?"− tol":level>0?"+ tol":"Nominal",16+(level+1)*72,row,66,()=>{
                    tolerance=pick;Inspect();ResetSim();
                });
                key.ForeColor=tolerance==level?ink.Active:ink.Text;
                tips.SetToolTip(key,"Apply this tolerance direction to every model");
            }
            row+=54;
            if(p!=null && p.Kind!="J")
            {
                Heading("ROTATION");
                for(int i=0;i<4;i++)
                {
                    int angle=i;
                    var key=TextKey(right,(90*i)+"°",16+i*42,row,40,()=>EditPart(a=>a.Turn=angle));
                    key.ForeColor=i==p.Turn?ink.Active:ink.Text;
                }
                ArtKey(right,ToolArt.Flip,"Flip   F",190,row,()=>EditPart(a=>a.Flip=!a.Flip));
                row+=50;
                Heading("BOARD");
                Input("Manufacturer part no.",p.Mpn,x=>p.Mpn=x);
                Input("Footprint",p.Footprint,x=>p.Footprint=x);
                var pins=Input("Pads · "+String.Join(" ",p.Pins),p.Pads,x=>{
                    var copy=p.Copy();copy.Pads=x;Design.CheckPads(copy);p.Pads=x;
                });
                tips.SetToolTip(pins,"Pad order for "+String.Join(" ",p.Pins));
            }
            var target=p!=null&&p.Board?p:chip!=null&&design.Parts.Contains(chip)?chip:design.Parts.FirstOrDefault(a=>a.Board);
            chip=target;sketchLabel.Text=chip==null?"SKETCH":"SKETCH    /    "+chip.Ref;
            editor.Enabled=sketchKey.Enabled=chip!=null;
            editor.Text=chip==null?"":chip.Code;
            right.ResumeLayout();inspector.ScrollTo(0);loading=false;
        }
        void Choices(Control parent,string current,int x,int y,int width,IEnumerable<string> items,Action<string> choose)
        {
            Button button=null;
            button=TextKey(parent,current+"   ▾",x,y,width,()=>{
                var rows=new Rows{BackColor=ink.Well,ForeColor=ink.Text,ItemHeight=30};
                rows.Bar.Palette=ink;
                rows.Items.AddRange(items.Cast<object>());
                var at=workspace.PointToClient(button.PointToScreen(new Point(0,button.Height+2)));
                int h=Math.Min(240,rows.Items.Count*30);
                if(at.Y+h>workspace.ClientSize.Height)at.Y-=h+button.Height+4;
                rows.SetBounds(at.X,at.Y,width,h);
                rows.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                    bool selected=e.Index==rows.SelectedIndex;
                    Box(e.Graphics,selected?ink.Rule:ink.Well,0,e.Bounds.Top,width,30);
                    TextRenderer.DrawText(e.Graphics,(string)rows.Items[e.Index],small,new Rectangle(8,e.Bounds.Y+6,width-18,22),
                        selected?ink.Active:ink.Text,TextFormatFlags.EndEllipsis);
                };
                rows.SelectedIndex=rows.Items.IndexOf(current);
                Action commit=delegate {
                    var selection=rows.SelectedItem as string;
                    rows.Dispose();if(selection!=null)choose(selection);
                };
                rows.MouseUp+=delegate { if(rows.SelectedIndex>=0)commit(); };
                rows.KeyDown+=delegate(object s,KeyEventArgs e){ if(e.KeyCode==Keys.Enter)commit(); };
                rows.LostFocus+=delegate {
                    if(!rows.IsDisposed && !rows.Disposing)BeginInvoke((Action)delegate { if(!rows.ContainsFocus)rows.Dispose(); });
                };
                workspace.Controls.Add(rows);rows.BringToFront();rows.Focus();
            });
        }
        bool MayLeave()
        {
            CommitField();
            if(design.Save()==saved)return true;
            var answer=MessageBox.Show(this,"Save changes to this design?","Circuit designer",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
            return answer==DialogResult.No || (answer==DialogResult.Yes && SaveDesign(false));
        }
        void Replace(Design d,string path)
        {
            undo.Clear();redo.Clear();tolerance=0;file=path;design=d;saved=d.Save();Bind();
            if(!boardOpen && path==null && d.Parts.Any(p=>p.Board)) { Step();Step(); }
        }
        void NewDesign(string example) { if(MayLeave())Replace(Design.Example(example),null); }
        string Pick(bool save,string type,string extension,string sub)
        {
            string path=Path.Combine(folder,sub);
            Directory.CreateDirectory(path);
            using(FileDialog dialog=save?(FileDialog)new SaveFileDialog():new OpenFileDialog())
            {
                dialog.Filter=type+" (*."+extension+")|*."+extension;dialog.DefaultExt=extension;
                dialog.InitialDirectory=path;dialog.RestoreDirectory=true;
                return dialog.ShowDialog(this)==DialogResult.OK?dialog.FileName:null;
            }
        }
        void OpenDesign()
        {
            try
            {
                var f=Pick(false,"Circuit design","circuit","Designs");
                if(f==null)return;
                if(new FileInfo(f).Length>2000000)throw new FormatException("Design exceeds 2 MB");
                var d=Design.Load(File.ReadAllText(f));
                if(MayLeave())Replace(d,f);
            }
            catch(Exception ex){ Warn(ex.Message); }
        }
        bool SaveDesign(bool copy)
        {
            CommitField();
            try
            {
                var path=copy||file==null?Pick(true,"Circuit design","circuit","Designs"):file;
                if(path==null)return false;
                string text=design.Save(),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                Design.Load(text);
                File.WriteAllText(temp,text);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                file=path;saved=text;RefreshView();return true;
            }
            catch(Exception ex){ Warn(ex.Message);return false; }
        }
        void CommitField()
        {
            if(right.Controls.OfType<TextBox>().Any(c=>c.Focused))(boardOpen?boardSheet:sheet).Focus();
        }
        void LoadCode()
        {
            if(chip==null)return;
            try
            {
                string path=Pick(false,"Board sketch","ino","Boards");
                if(path==null)return;
                if(new FileInfo(path).Length>16000)throw new FormatException("Sketch exceeds 16 KB");
                editor.Text=File.ReadAllText(path);
            }
            catch(Exception ex) { Warn(ex.Message); }
        }
        void SaveCode()
        {
            if(chip==null)return;
            try { string path=Pick(true,"Board sketch","ino","Boards");if(path!=null)File.WriteAllText(path,editor.Text); }
            catch(Exception ex){ Warn(ex.Message); }
        }
        static string Csv(string s)
        {
            if(Regex.IsMatch(s,@"^\s*[=+\-@]"))s="'"+s;
            return "\""+s.Replace("\"","\"\"")+"\"";
        }
        void Export()
        {
            try
            {
                string path=Pick(true,"Parts list","csv","Designs");if(path==null)return;
                var lines=new List<string>{"Reference,Part,Model,Value,Units,Tolerance %,Limit,Limit units,Datasheet,MPN,Footprint,Pads"};
                foreach(var p in design.Parts.Where(x=>x.Kind!="J"))
                    lines.Add(String.Join(",",new[]{p.Ref,p.Name,p.Kind,Part.Num(p.Value),p.Unit,Part.Num(p.Tol),Part.Num(p.Limit),p.Kind=="R"?"W":p.Kind=="C"?"V":"mA",p.Sheet,p.Mpn,p.Footprint,p.Pads}.Select(Csv)));
                File.WriteAllLines(path,lines,Encoding.UTF8);
            }
            catch(Exception ex){ Warn(ex.Message); }
        }
        void ExportNets()
        {
            try
            {
                int missing=design.Parts.Count(p=>p.Kind!="J" && p.Footprint=="");
                if(MessageBox.Show(this,missing+" unassigned footprints. Check pad order before layout. Export draft netlist?",
                    "KiCad legacy netlist",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                string path=Pick(true,"Legacy netlist","net","Designs");
                if(path!=null)File.WriteAllText(path,design.Netlist());
            }
            catch(Exception ex){ Warn(ex.Message); }
        }
    }
}
